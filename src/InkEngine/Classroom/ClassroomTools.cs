// [职责] 课堂工具的总成：计时卡 + 点名卡，两张卡共用的穿透开关、接输入小窗和对引擎的接口。
// [测试] --timertest / --rolltest

namespace InkEngine;

/// <summary>课堂卡片要向引擎借的东西，就这几样。</summary>
internal interface IClassroomHost : IOverlayHost
{
    float DpiScale { get; }
    bool PassThrough { get; }
    /// <summary>开着文档、又不在放映：这时不能强制穿透，否则文档页会整层让开。</summary>
    bool InDocument { get; }
    void SetPassThroughFromUi(bool on, bool force = false);
    string GetUiPref(string key);
    void SetUiPref(string key, string value);
    void NotifyUiStateChanged();
    /// <summary>接输入小窗没建就建一块；建不出来返回 false。</summary>
    bool EnsureCardInputWindow(CardInputWindow input);
}

/// <summary>接输入小窗把指针交给谁：计时卡、点名卡各实现一份。</summary>
internal interface IClassroomCard
{
    CardInputWindow Input { get; }
    bool Capturing { get; set; }
    bool PointerDown(float x, float y);
    bool PointerMove(float x, float y);
    void PointerUp(float x, float y);
    void CancelPress();
}

/// <summary>
/// 课堂工具（计时器 ＋ 点名）——2026-10-02 起按 InkClass 的用法改成
/// **点入口 → 弹出独立居中窗口**（浅色面板 + 蓝边 + 圆钮 + 环形进度 / 三列结果）。
/// 保留本项目的安全模型：捕获只在按下那一刻立起、拖动的唯一前提是 `*Capturing`、
/// 穿透时各配一块"接输入小窗"、✕ = 停止并关窗、计时用单调时钟。
/// </summary>
internal sealed class ClassroomTools
{
    public ClassroomTools(IClassroomHost host)
    {
        Host = host;
        Timer = new TimerCard(this);
        Roll = new RollCard(this);
    }

    internal IClassroomHost Host { get; }
    public TimerCard Timer { get; }
    public RollCard Roll { get; }

    // 课堂窗开着时自动切穿透（不然记事本 / 下层课件被浮层挡住）；
    // 关掉最后一个课堂窗时恢复原状态。
    private bool _forced, _before;

    /// <summary>课堂窗开着时自动切穿透（不然记事本 / 下层课件被浮层挡住）；关掉最后一个恢复。</summary>
    internal void WantPassThrough(bool on)
    {
        if (on)
        {
            if (_forced) return;
            _forced = true;
            _before = Host.PassThrough;
            // **force**：课堂窗开着就得把指针让给记事本 / 点名表——文档模式也照旧。
            // 用户入口（主条那格 / 全局热键）在文档模式里是挡着的，见 BlockUserPassThroughInDoc。
            if (!Host.PassThrough) Host.SetPassThroughFromUi(true, force: true);
        }
        else
        {
            if (!_forced) return;
            if (Timer.CardOpen || Roll.CardOpen) return;      // 另一个课堂窗还开着
            _forced = false;
            if (!_before) Host.SetPassThroughFromUi(false);
        }
    }

    /// <summary>
    /// 文档打开时穿透被产品路径主动退出（<c>PrepareAnnotateAfterOpen</c>）：课堂窗的"强制"标记
    /// 同步失效——否则关文档后 <see cref="WantPassThrough"/> 会被这条旧标记挡掉，
    /// 整块浮层留在桌面上，下层谁也点不到。文档里的卡片不靠穿透，靠计时 / 点名浮层接输入。
    /// </summary>
    internal void NotePassThroughReleasedForDoc()
    {
        if (!_forced) return;
        _forced = false;
        _before = false;
    }

    /// <summary>启动时读课堂偏好（计时设定/提示音/人数）。</summary>
    internal void LoadPrefs()
    {
        Timer.LoadPrefs();
        Roll.LoadPrefs();
        Roll.LoadNames();
    }
}

/// <summary>
/// 课堂卡片的“接输入小窗”（穿透时才在）：一块 1/255 透明的置顶窗，盖在卡片上替它收指针。
/// 建窗在引擎侧（<c>InkEngine.EnsureCardInputWindow</c>），这里只管显示、藏起、销毁。
/// </summary>
internal sealed class CardInputWindow
{
    public CardInputWindow(string title, string label) { Title = title; Label = label; }

    public string Title { get; }
    /// <summary>日志里怎么叫它。</summary>
    public string Label { get; }
    public IntPtr Hwnd;
    public RectF Rect { get; private set; }
    public bool Shown { get; private set; }

    public bool Owns(IntPtr hWnd) => Hwnd != IntPtr.Zero && hWnd == Hwnd;

    /// <summary>盖到卡片这一刻的位置上；位置没变就不动窗口。</summary>
    public void ShowAt(in RectF box)
    {
        if (Shown && box.Equals(Rect)) return;
        Native.SetWindowPos(Hwnd, Native.HWND_TOPMOST,
            (int)MathF.Floor(box.MinX), (int)MathF.Floor(box.MinY),
            Math.Max(1, (int)MathF.Ceiling(box.MaxX - box.MinX)),
            Math.Max(1, (int)MathF.Ceiling(box.MaxY - box.MinY)),
            Native.SWP_NOACTIVATE | (Shown ? 0 : Native.SWP_SHOWWINDOW));
        Rect = box;
        Shown = true;
    }

    /// <summary>⚠ 只藏窗口，**不动“按下归卡片”的标记**：捕获的放开只认抬指那一下。</summary>
    public void Hide()
    {
        if (Hwnd != IntPtr.Zero && Shown) Native.ShowWindow(Hwnd, Native.SW_HIDE);
        Shown = false;
    }

    public void Destroy()
    {
        if (Hwnd == IntPtr.Zero) return;
        Native.DestroyWindow(Hwnd);
        Hwnd = IntPtr.Zero;
        Shown = false;
    }
}
