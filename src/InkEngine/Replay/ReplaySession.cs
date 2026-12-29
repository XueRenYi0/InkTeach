// [职责] 回放会话：时间轴推进、影子文档、控制条输入。自己持有状态，只通过 IReplayHost 用引擎。
// [测试] --unittest ReplaySession；--replaytest

namespace InkEngine;

/// <summary>回放要向引擎借的东西，就这几样。</summary>
internal interface IReplayHost
{
    double NowMs { get; }
    /// <summary>逻辑像素 → 物理像素。</summary>
    float UiUnit { get; }
    /// <summary>主屏矩形（物理像素，屏幕坐标）。</summary>
    RectF ScreenRect { get; }
    /// <summary>主工具条现在占的矩形（控制条要避开它）；没有就是空。</summary>
    RectF UiRect { get; }
    /// <summary>内容层整层重铺（换成影子文档 / 换回来 / 往回拖）。</summary>
    void RebuildContent();
    /// <summary>要一帧。</summary>
    void RequestFrame();
    /// <summary>回放状态变了：要一帧并通知界面。</summary>
    void ReplayChanged();
    /// <summary>进 / 退回放：全局快捷键跟着换。</summary>
    void ReplayModeChanged();
}

/// <summary>
/// 回放会话（墨迹 C）：状态、时间轴推进、控制条输入。
///
/// 设计要点（见 计划 6.4.3）：
///   · **只读**：不碰文档 / 撤销栈 / 选中；"出一条画一条"靠一张**影子文档**
///     （**共享 Stroke 引用、不拷贝点位**）走现有的分块缓存——多窗口、DPI、板色全白拿，
///     只有"正在长的那一条"走浮动层的前缀几何；
///   · **相机锁定**：回放范围 = 开始时那一屏；编辑 / 翻页 / 开穿透 = 先 <see cref="Stop"/>；
///   · 进回放之前要收掉哪些东西，是引擎的事（<c>InkEngine.StartReplay</c>）。
/// </summary>
internal sealed class ReplaySession
{
    private readonly IReplayHost _host;
    private ReplayTimeline _timeline;                    // null = 不在回放
    private InkDocument _shadow;                         // 已出完笔画的影子文档
    private readonly List<Stroke> _strokes = new();
    private int _done;
    private float _posMs;
    private bool _playing;
    private float _anchorPos;
    private double _anchorClock;
    private float _speed = 1f;
    private int _currentIndex = -1;                      // 正在长的那一条（-1 = 没有）
    private float _currentParam;
    private ReplayBarZone _hover = ReplayBarZone.None;
    private bool _scrubbing;

    public ReplaySession(IReplayHost host) => _host = host;

    public bool Active => _timeline != null;
    public bool Playing => _playing;
    public float Speed => _speed;
    public IReadOnlyList<Stroke> Strokes => _strokes;
    /// <summary>已经完整出现的条数。</summary>
    public int DoneCount => _done;
    public int CurrentIndex => _currentIndex;
    public float CurrentParam => _currentParam;
    public float PositionMs => _posMs;
    public float TotalMs => _timeline?.Total ?? 0f;
    public ReplayBarZone Hover => _hover;
    public bool Scrubbing => _scrubbing;
    /// <summary>回放中内容层要画的那份文档；不在回放 = null。</summary>
    public InkDocument ShadowDoc => _shadow;

    /// <summary>开始放这一批笔迹。</summary>
    public void Begin(IEnumerable<Stroke> strokes)
    {
        _strokes.Clear();
        _strokes.AddRange(strokes);
        _timeline = ReplayTimeline.Build(_strokes);
        _shadow = new InkDocument();
        _shadow.InvalidateAll();
        _done = 0;
        _posMs = 0f;
        _speed = 1f;
        _playing = true;
        _anchorPos = 0f;
        _anchorClock = _host.NowMs;
        _currentIndex = -1;
        _currentParam = 0f;
        UpdateCurrent();
        _hover = ReplayBarZone.None;
        _scrubbing = false;
        _host.RebuildContent();
        _host.ReplayModeChanged();
        _host.ReplayChanged();
    }

    /// <summary>退出回放；不在回放时什么都不做，所以编辑类命令可以直接先调它。</summary>
    public void Stop(string why)
    {
        if (_timeline == null) return;
        _timeline = null;
        _shadow = null;
        _strokes.Clear();
        _playing = false;
        _currentIndex = -1;
        _scrubbing = false;
        _host.RebuildContent();
        _host.ReplayModeChanged();
        Console.WriteLine($"[回放] 结束（{why}）");
        _host.ReplayChanged();
    }

    public void TogglePause()
    {
        if (_timeline == null) return;
        if (_playing)
        {
            _posMs = ReplayTimeline.PositionAt(_anchorPos, _anchorClock, _host.NowMs, _speed);
            if (_posMs > _timeline.Total) _posMs = _timeline.Total;
            _playing = false;
        }
        else
        {
            if (_posMs >= _timeline.Total - 0.5f) Seek(0f);   // 播完再点 = 从头
            _anchorPos = _posMs;
            _anchorClock = _host.NowMs;
            _playing = true;
        }
        UpdateCurrent();
        _host.ReplayChanged();
    }

    public void SetSpeed(float speed)
    {
        if (_timeline == null) return;
        // 切倍速前先把当前位置冻结，再从这往后按新速度走（不然会"跳一下"）
        if (_playing)
            _posMs = ReplayTimeline.PositionAt(_anchorPos, _anchorClock, _host.NowMs, _speed);
        _speed = speed;
        _anchorPos = _posMs;
        _anchorClock = _host.NowMs;
        UpdateCurrent();
        _host.ReplayChanged();
    }

    public void Seek(float t)
    {
        if (_timeline == null) return;
        t = Math.Clamp(t, 0f, _timeline.Total);
        if (t < _posMs)
        {
            // 往回：影子文档重造（共享引用，丢弃旧的不会伤到笔迹），内容层整层重铺
            _shadow = new InkDocument();
            _done = 0;
            _host.RebuildContent();
        }
        _posMs = t;
        _anchorPos = t;
        _anchorClock = _host.NowMs;
        Advance();
        UpdateCurrent();
        _host.ReplayChanged();
    }

    /// <summary>
    /// 刷新"正在长的那一条"（seek / 暂停 / 切倍速之后要**立刻**对，不能等下一帧——
    /// 自检和界面读的都是这一刻的状态）。
    /// </summary>
    private void UpdateCurrent()
    {
        if (_timeline == null) { _currentIndex = -1; _currentParam = 0f; return; }
        _currentIndex = _timeline.Current(_posMs, out float p);
        _currentParam = p;
    }

    /// <summary>按当前时刻推进"出完了哪几条"（出完的加进影子文档，走分块缓存的补画快路径）。</summary>
    private void Advance()
    {
        while (_done < _strokes.Count)
        {
            float end = _timeline.Start[_done] + _timeline.Duration[_done];
            if (_posMs < end) break;
            _shadow.AppendStroke(_strokes[_done]);
            _done++;
        }
    }

    /// <summary>每帧推一次（只算"现在在哪"，不搬像素）。多窗口下是幂等的。</summary>
    public void Tick()
    {
        if (_timeline == null) return;
        if (_playing)
        {
            float pos = ReplayTimeline.PositionAt(_anchorPos, _anchorClock, _host.NowMs, _speed);
            if (pos >= _timeline.Total)
            {
                pos = _timeline.Total;
                _playing = false;
                _anchorPos = pos;
                _host.ReplayChanged();
            }
            _posMs = pos;
        }
        Advance();
        UpdateCurrent();
    }

    public RectF BarRect()
    {
        var screen = _host.ScreenRect;
        var bar = ReplayBar.RectAt(screen, _host.UiUnit);
        // 和主条（默认也贴底部居中）真叠上了就整条抬到主条上方——**够得着优先**
        //（用户 2026-10-01："个子低的老师够不到顶上"）。主条回放期间不会动，避让稳定。
        var ui = _host.UiRect;
        if (!ui.IsEmpty && ui.MaxX > bar.MinX && ui.MinX < bar.MaxX
            && ui.MaxY > bar.MinY && ui.MinY < bar.MaxY)
        {
            float h = bar.MaxY - bar.MinY;
            float top = MathF.Max(screen.MinY + 8f * _host.UiUnit, ui.MinY - 8f * _host.UiUnit - h);
            bar = new RectF { MinX = bar.MinX, MinY = top, MaxX = bar.MaxX, MaxY = top + h };
        }
        return bar;
    }

    public bool BarContains(float x, float y) => _timeline != null && BarRect().Contains(x, y);

    /// <summary>控制条上的按下：返回 true = 这一下归它（画布上的按下由调用方处理）。</summary>
    public bool PointerDown(float x, float y)
    {
        if (_timeline == null) return false;
        var bar = BarRect();
        if (!bar.Contains(x, y)) return false;
        switch (ReplayBar.ZoneAt(bar, x, y, _host.UiUnit))
        {
            case ReplayBarZone.PlayPause:
                TogglePause();
                break;
            case ReplayBarZone.SpeedHalf:
            case ReplayBarZone.Speed1:
            case ReplayBarZone.Speed2:
            case ReplayBarZone.Speed4:
                SetSpeed(ReplayBar.SpeedOfZone(ReplayBar.ZoneAt(bar, x, y, _host.UiUnit)));
                break;
            case ReplayBarZone.Progress:
                if (_playing) TogglePause();      // 拖进度 = 先暂停（拖完停在那儿）
                _scrubbing = true;
                ScrubTo(x);
                break;
            case ReplayBarZone.Close:
                Stop("点关闭");
                break;
        }
        _host.RequestFrame();
        return true;
    }

    public void PointerMove(float x, float y)
    {
        if (_timeline == null) return;
        if (_scrubbing) { ScrubTo(x); return; }
        var zone = BarContains(x, y)
            ? ReplayBar.ZoneAt(BarRect(), x, y, _host.UiUnit)
            : ReplayBarZone.None;
        if (zone != _hover) { _hover = zone; _host.RequestFrame(); }
    }

    public void PointerUp(float x, float y)
    {
        if (_scrubbing)
        {
            ScrubTo(x);
            _scrubbing = false;      // 松手停在拖到的位置（保持暂停）
        }
        _hover = BarContains(x, y)
            ? ReplayBar.ZoneAt(BarRect(), x, y, _host.UiUnit)
            : ReplayBarZone.None;
        _host.RequestFrame();
    }

    private void ScrubTo(float x)
    {
        if (_timeline == null) return;
        float p = ReplayBar.Progress01(BarRect(), x, _host.UiUnit);
        Seek(p * _timeline.Total);
    }
}
