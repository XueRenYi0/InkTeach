// [职责] 点名卡：几何、名单、不重复池、滚动动画、指针。
// [测试] --rolltest

namespace InkEngine;

/// <summary>点名窗口上点到了哪一块。</summary>
internal enum RollZone
{
    None = 0,
    Body,
    CountMinus, CountPlus,
    NumMinus, NumPlus,     // 无名单时的学号范围 1–N
    Draw,        // 抽奖
    PoolReset,   // 不重复池「重置」

    Reload,      // 重读名单
    Close,
}

/// <summary>
/// 点名窗几何（**2026-10-05 重设计**，理由同 <see cref="TimerWin"/> 的说明）。
///
/// 设计稿 900×500。原来的版式是照 InkClass 的 RandWindow 1:1 复刻：左边一列大字
/// 名字、右边一竖排控件（− 5 ＋ 在最上、抽奖按钮在中下）。这一版换成上下四段：
/// **结果区（名字卡片按名换行排布）／控制行（人数步进 + 抽奖）／信息行（不重复池）／
/// 底行（名单 + 学号范围）**，并且名字不再是一列纯文字，而是**一个个圆角名牌**——
/// 投影上最后要看的是"抽到了谁"，名牌比一列文字醒目得多。
/// </summary>
internal static class RollWin
{
    public const float DW = 900f, DH = 500f;

    /// <summary>内边距 32，与计时窗同一套节奏（两个窗看起来才像一家人）。</summary>
    public const float Pad = 32f;

    private const float TopY = 24f;                       // 顶栏：只有右上角一个 ✕
    private const float CloseD = 34f;
    private const float AreaY = 92f, AreaH = 216f;        // 名牌区
    private const float CtrlY = 332f, CtrlH = 48f;        // 控制行
    private const float InfoY = 396f, InfoH = 26f;        // 不重复池那一行
    private const float BotH = 44f;                       // 底行（名单 / 学号范围）
    private const float StepD = 48f, CountW = 88f, DrawW = 220f;

    public static float Unit(in RectF screen, float dpi)
    {
        float u = WinScale.Unit(screen, dpi, DW, DH);
        float maxW = MathF.Max(1f, (screen.MaxX - screen.MinX) * 0.70f);
        float maxH = MathF.Max(1f, (screen.MaxY - screen.MinY) * 0.80f);
        return MathF.Min(u, MathF.Min(maxW / DW, maxH / DH));
    }

    public static RectF WindowRect(in RectF screen, float dpi, float cx, float cy)
    {
        float u = Unit(screen, dpi);
        return WinScale.PlaceCentered(screen, DW * u, DH * u, cx, cy, dpi);
    }

    // ---- 名牌区 -------------------------------------------------------------

    public static RectF ResultsRect(in RectF card, float u) => new()
    {
        MinX = card.MinX + Pad * u, MinY = card.MinY + AreaY * u,
        MaxX = card.MaxX - Pad * u, MaxY = card.MinY + (AreaY + AreaH) * u,
    };

    /// <summary>
    /// 把一批名字排成**一行行圆角名牌**（左对齐、按名换行）。
    ///
    /// 字号是**试出来的**：从 26 一档一档往下试，取第一个"全部装得下"的档位。
    /// 为什么不用固定字号——名单 5 个人和 60 个人都得在**同一块**区域里排完，
    /// 固定字号要么空一大片、要么溢出（60 人 × 22px 至少要 8 行，216 高放不下）。
    ///
    /// 宽度按字符估：CJK 一个字约 1 em，拉丁/数字约 0.55 em。名字表来自
    /// <c>Names.txt</c>，绝大多数是中文，这个精度足够；宁可略估宽一点，
    /// 也不要把名牌挤出区域。
    /// </summary>
    public static List<(RectF R, string Name)> Chips(in RectF area, IReadOnlyList<string> names, float u)
    {
        var outp = new List<(RectF, string)>();
        if (names == null || names.Count == 0) return outp;
        float gap = 10f * u;
        float aw = area.MaxX - area.MinX, ah = area.MaxY - area.MinY;

        foreach (float sizeLog in new[] { 26f, 22f, 19f, 16f, 14f, 12f, 11f })
        {
            float size = sizeLog * u;
            float ch = size + 16f * u;
            float x = area.MinX, y = area.MinY;
            int fit = 0;
            bool fits = true;
            foreach (var n in names)
            {
                float cw = ChipWidth(n, size) + 26f * u;
                if (x > area.MinX && x + cw > area.MaxX) { x = area.MinX; y += ch + gap; }
                if (y + ch > area.MaxY) { fits = false; break; }
                x += cw + gap;
                fit++;
            }
            if (!fits) continue;
            if (fit < names.Count) continue;      // 名字放不下（理论上不会，兜底）

            x = area.MinX; y = area.MinY;
            foreach (var n in names)
            {
                float cw = ChipWidth(n, size) + 26f * u;
                if (x > area.MinX && x + cw > area.MaxX) { x = area.MinX; y += ch + gap; }
                outp.Add((new RectF { MinX = x, MinY = y, MaxX = x + cw, MaxY = y + ch }, n));
                x += cw + gap;
            }
            // **整块名牌在结果区里垂直居中**：5 个人和 40 个人看起来都像"摆在那儿"，
            // 而不是"从顶上往下堆"——后者在只有几个名字时会显得头重脚轻。
            CenterVertically(outp, area);
            return outp;
        }

        // 极端兜底：全部按最小档平铺，超出区域的部分**不画**（宁可少几个，也不能压到控件上）。
        float s0 = 11f * u, ch0 = s0 + 16f * u;
        float x0 = area.MinX, y0 = area.MinY;
        foreach (var n in names)
        {
            float cw = ChipWidth(n, s0) + 26f * u;
            if (x0 > area.MinX && x0 + cw > area.MaxX) { x0 = area.MinX; y0 += ch0 + gap; }
            if (y0 + ch0 > area.MaxY) break;
            outp.Add((new RectF { MinX = x0, MinY = y0, MaxX = x0 + cw, MaxY = y0 + ch0 }, n));
            x0 += cw + gap;
        }
        CenterVertically(outp, area);
        return outp;
    }

    /// <summary>把整块名牌在结果区里垂直居中（原地改 List 里的矩形）。</summary>
    private static void CenterVertically(List<(RectF R, string Name)> chips, in RectF area)
    {
        if (chips.Count == 0) return;
        float top = chips[0].R.MinY, bottom = chips[0].R.MaxY;
        foreach (var c in chips)
        {
            top = MathF.Min(top, c.R.MinY);
            bottom = MathF.Max(bottom, c.R.MaxY);
        }
        float dy = (area.MinY + area.MaxY - (top + bottom)) * 0.5f;
        if (MathF.Abs(dy) < 0.5f) return;
        for (int i = 0; i < chips.Count; i++)
        {
            var r = chips[i].R;
            chips[i] = (new RectF { MinX = r.MinX, MinY = r.MinY + dy,
                                     MaxX = r.MaxX, MaxY = r.MaxY + dy }, chips[i].Name);
        }
    }

    /// <summary>名牌宽度（不含两侧留白）：CJK 约 1 em，其余约 0.55 em。</summary>
    public static float ChipWidth(string name, float size)
    {
        float w = 0f;
        foreach (char c in name) w += c >= 0x2E80 ? size : size * 0.55f;
        return w;
    }

    /// <summary>名牌里的字号（和 <see cref="Chips"/> 同一套试档逻辑，抽出来给绘制用）。</summary>
    public static float ChipFontSize(in RectF area, int n, float u)
    {
        float gap = 10f * u;
        float aw = area.MaxX - area.MinX, ah = area.MaxY - area.MinY;
        foreach (float s in new[] { 26f, 22f, 19f, 16f, 14f, 12f, 11f })
        {
            float size = s * u, ch = size + 16f * u;
            // 用最坏情况估：每个名字都按最长算，宁可字号小一档也不溢出。
            float cw = 4f * size + 26f * u;                    // 四字名字：最常见
            int perRow = Math.Max(1, (int)((aw + gap) / (cw + gap)));
            int rows = (n + perRow - 1) / perRow;
            if (rows * (ch + gap) - gap <= ah) return size;
        }
        return 11f * u;
    }

    // ---- 控制行（人数步进 + 抽奖）-------------------------------------------

    private static RectF At(in RectF card, float u, float xLog, float yLog, float wLog, float hLog)
        => new() { MinX = card.MinX + xLog * u, MinY = card.MinY + yLog * u,
                   MaxX = card.MinX + (xLog + wLog) * u, MaxY = card.MinY + (yLog + hLog) * u };

    public static RectF MinusRect(in RectF card, float u) => At(card, u, Pad, CtrlY, StepD, StepD);
    public static RectF CountRect(in RectF card, float u) => At(card, u, Pad + StepD + 12f, CtrlY, CountW, StepD);
    public static RectF PlusRect(in RectF card, float u)
        => At(card, u, Pad + StepD + 12f + CountW + 12f, CtrlY, StepD, StepD);

    public static RectF DrawRect(in RectF card, float u)
    {
        float w = DrawW * u;
        float x = card.MaxX - Pad * u - w;
        float y = card.MinY + (CtrlY + (CtrlH - StepD) * 0.5f) * u;
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + StepD * u };
    }

    // ---- 信息行（不重复池）---------------------------------------------------

    public static RectF PoolTextRect(in RectF card, float u) => At(card, u, Pad, InfoY, 480f, InfoH);

    public static RectF PoolResetRect(in RectF card, float u)
    {
        float w = 96f * u;
        return new RectF { MinX = card.MaxX - Pad * u - w, MinY = card.MinY + InfoY * u,
                           MaxX = card.MaxX - Pad * u, MaxY = card.MinY + (InfoY + InfoH) * u };
    }

    // ---- 顶栏 / 底行 ---------------------------------------------------------

    public static RectF CloseRect(in RectF card, float u)
    {
        float d = CloseD * u;
        return new RectF { MinX = card.MaxX - Pad * u - d, MinY = card.MinY + TopY * u,
                           MaxX = card.MaxX - Pad * u, MaxY = card.MinY + TopY * u + d };
    }

    private static float BotY(in RectF card, float u) => card.MaxY - Pad * u - BotH * u;

    public static RectF NamesRect(in RectF card, float u) => At(card, u, Pad, DH - Pad - BotH, 244f, BotH);

    public static RectF ReloadRect(in RectF card, float u)
    {
        float d = 36f * u;
        var n = NamesRect(card, u);
        float x = n.MaxX + 12f * u;
        float y = n.MinY + (BotH * u - d) * 0.5f;
        return new RectF { MinX = x, MinY = y, MaxX = x + d, MaxY = y + d };
    }

    // ---- 无名单时的学号范围 ---------------------------------------------------

    private const float NumD = 34f;

    public static RectF NumPlusRect(in RectF card, float u)
    {
        float d = NumD * u;
        return new RectF { MinX = card.MaxX - Pad * u - d, MinY = BotY(card, u) + (BotH * u - d) * 0.5f,
                           MaxX = card.MaxX - Pad * u, MaxY = BotY(card, u) + (BotH * u - d) * 0.5f + d };
    }

    public static RectF NumMinusRect(in RectF card, float u)
    {
        var p = NumPlusRect(card, u);
        float w = p.MaxX - p.MinX;
        return new RectF { MinX = p.MinX - 12f * u - w, MinY = p.MinY, MaxX = p.MinX - 12f * u, MaxY = p.MaxY };
    }

    public static RectF NumTextRect(in RectF card, float u)
    {
        var m = NumMinusRect(card, u);
        float w = 130f * u;
        return new RectF { MinX = m.MinX - 14f * u - w, MinY = BotY(card, u),
                           MaxX = m.MinX - 14f * u, MaxY = BotY(card, u) + BotH * u };
    }

    public static RectF NumLabelRect(in RectF card, float u)
    {
        var t = NumTextRect(card, u);
        return new RectF { MinX = t.MinX, MinY = t.MinY - 26f * u, MaxX = t.MaxX, MaxY = t.MinY - 4f * u };
    }

    // ---- 命中 ---------------------------------------------------------------

    public static RollZone ZoneAt(in RectF card, float u, float x, float y)
    {
        if (!card.Contains(x, y)) return RollZone.None;
        if (CloseRect(card, u).Contains(x, y)) return RollZone.Close;
        if (MinusRect(card, u).Contains(x, y)) return RollZone.CountMinus;
        if (PlusRect(card, u).Contains(x, y)) return RollZone.CountPlus;
        if (NumMinusRect(card, u).Contains(x, y)) return RollZone.NumMinus;
        if (NumPlusRect(card, u).Contains(x, y)) return RollZone.NumPlus;
        if (DrawRect(card, u).Contains(x, y)) return RollZone.Draw;
        if (PoolResetRect(card, u).Contains(x, y)) return RollZone.PoolReset;
        if (ReloadRect(card, u).Contains(x, y)) return RollZone.Reload;
        return RollZone.Body;
    }
}

/// <summary>
/// 点名卡：状态、名单、每帧推进、指针、位置和偏好。
/// 自己持有状态，只通过 <see cref="IClassroomHost"/> 用引擎；几何在 <see cref="RollWin"/>，画在 `ClassroomDraw`。
/// </summary>
internal sealed class RollCard : IClassroomCard
{
    private readonly ClassroomTools _room;
    private readonly IClassroomHost _host;

    public RollCard(ClassroomTools room) { _room = room; _host = room.Host; }

    /// <summary>这一次按下归这张卡片：引擎在按下那一刻立起、抬指清掉；拖动只认它。</summary>
    public bool Capturing { get; set; }
    /// <summary>系统把捕获拿走了：这次按下和拖动都不算数。</summary>
    public void CancelPress() { Capturing = false; _dragging = false; }

    private bool _cardOpen;
    private bool _quick;                     // 「随机一人」快捷态：抽完 1.5 秒自动关
    private int _count = 1;
    private int _maxNum = 60;                // 无名单时：学号 1..N

    private readonly List<int> _pool = new();
    private int _poolTotal = -1;
    private string[] _result = Array.Empty<string>();
    private string _face = "";
    private bool _rolling;
    private int _drawnCount;
    private double _stopAtMs, _nextTickMs, _closeAtMs;
    private Random _rng = Random.Shared;
    private float _cx = float.NaN, _cy = float.NaN;
    private bool _posLoaded;
    private bool _dragging;
    private double _pressAtMs = double.NegativeInfinity;
    private float _pressX, _pressY, _grabDX, _grabDY;
    public CardInputWindow Input { get; } = new("InkTeachRollInput", "点名");

    internal bool CardOpen => _cardOpen;
    /// <summary>兼容旧字段名：待抽态（没在滚、也还没出结果）。</summary>
    internal bool SettingsOpen => !_rolling && _result.Length == 0;
    internal bool RollingNow => _rolling;
    internal bool Quick => _quick;
    internal string FaceNow => _face;
    internal string[] ResultNow => _result;
    internal int PoolNow => _pool.Count;
    internal int DrawnNow => _drawnCount;
    internal int CountNow => _count;
    internal int TotalNow => Candidates().Length;
    internal int MaxNumNow => _maxNum;
    internal bool HasNames => Names.Length > 0;

    internal bool WantsFrame => _cardOpen && (_rolling || _closeAtMs > 0);

    internal RectF CardRect()
    {
        var screen = _host.ScreenRect;
        LoadPosIfNeeded();
        return RollWin.WindowRect(screen, _host.UiUnit, _cx, _cy);
    }

    /// <summary>点名窗的物理缩放单位（Overlay 画字/按钮要用同一个，包含界面大小档）。</summary>
    internal float Unit() => RollWin.Unit(_host.ScreenRect, _host.UiUnit);

    internal bool Contains(float x, float y)
        => _cardOpen && CardRect().Contains(x, y);

    internal void OpenFromUi()
    {
        _quick = false;
        _cardOpen = true;
        _rolling = false;
        _result = Array.Empty<string>();
        _face = "";
        _closeAtMs = 0;
        ReloadNamesFromUi();       // 开窗即重读：记事本改完再开窗就能用
        // **文档模式里不强制穿透**（同计时卡，2026-11-16）：穿透会让 `DrawDocPages` 整层让开——
        // 卡片还在、PDF 却没了。文档里卡片那块由 `OverlayLayerRegistration` 的 "roll" 层接输入。
        // 桌面 / 放映（没文档）照旧强制穿透，靠接输入小窗点卡片。
        if (!(_host.InDocument)) _room.WantPassThrough(true);
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine("点名：打开窗口");
    }

    /// <summary>「随机一人」：自动抽 1 人、出结果 1.5 秒后自动关（InkClass 同款）。</summary>
    internal void OpenOneFromUi()
    {
        _quick = true;
        _cardOpen = true;
        _rolling = false;
        _result = Array.Empty<string>();
        _face = "";
        _closeAtMs = 0;
        ReloadNamesFromUi();
        _count = 1;
        // 同上：文档模式里不强制穿透（PDF 要留在屏幕上），桌面 / 放映照旧。
        if (!(_host.InDocument)) _room.WantPassThrough(true);
        StartFromUi();
    }

    /// <summary>✕：停止滚动并关窗。</summary>
    internal void CloseFromUi()
    {
        bool was = _cardOpen;
        _cardOpen = false;
        _rolling = false;
        _quick = false;
        _closeAtMs = 0;
        _dragging = false;
        // `Capturing` 同计时窗：等抬指统一放开。
        _pressAtMs = double.NegativeInfinity;
        Input.Hide();
        _room.WantPassThrough(false);
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        if (was) Console.WriteLine("点名：关闭窗口");
    }

    /// <summary>抽奖（或再抽一次）：先滚 5 次×150ms，再定格（InkClass 原节奏）。</summary>
    internal void StartFromUi()
    {
        if (_rolling) return;
        var all = Candidates();
        if (all.Length == 0) return;
        _count = Math.Clamp(_count, 1, all.Length);
        EnsurePool(all.Length);
        if (_pool.Count == 0) { FillPool(all.Length); _drawnCount = 0; }
        _rolling = true;
        _result = Array.Empty<string>();
        _face = PreviewText();
        _stopAtMs = _host.NowMs + 5 * 150;
        _nextTickMs = _host.NowMs + 150;
        _closeAtMs = 0;
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine($"点名：一次 {_count} 人"
                          + (HasNames ? $"（名单 {Names.Length} 人）" : "（1–60 编号）"));
    }

    /// <summary>「重置」：清空不重复池（结果保留）。</summary>
    private void ResetPoolFromUi()
    {
        _pool.Clear();
        _drawnCount = 0;
        _poolTotal = -1;
        EnsurePool(Candidates().Length);
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine("点名：重置不重复池");
    }

    private string[] Candidates()
    {
        if (Names.Length > 0) return Names;
        var list = new List<string>(_maxNum);
        for (int v = 1; v <= _maxNum; v++) list.Add(v.ToString());
        return list.ToArray();
    }

    private void EnsurePool(int total)
    {
        // 池子空了 = 上一轮抽完；这里补满（"抽完自动重置"），并把"已抽"归零。
        if (_poolTotal == total && _pool.Count > 0) return;
        _poolTotal = total;
        FillPool(total);
        _drawnCount = 0;
    }

    private void FillPool(int total)
    {
        _pool.Clear();
        for (int i = 0; i < total; i++) _pool.Add(i);
    }

    /// <summary>滚动中显示的预览：本次人数个随机（预览内不重复，不动池子）。</summary>
    private string PreviewText()
    {
        var all = Candidates();
        if (all.Length == 0) return "—";
        int n = Math.Clamp(_count, 1, all.Length);
        var picks = new List<string>(n);
        var used = new HashSet<int>();
        while (picks.Count < n)
        {
            int idx = _rng.Next(all.Length);
            if (all.Length > 1 && used.Contains(idx)) continue;
            used.Add(idx);
            picks.Add(all[idx]);
        }
        return string.Join("  ", picks);
    }

    private void Finish()
    {
        _rolling = false;
        var all = Candidates();
        if (all.Length == 0) { _result = Array.Empty<string>(); return; }
        int n = Math.Clamp(_count, 1, all.Length);
        var res = new List<string>(n);
        for (int k = 0; k < n; k++)
        {
            if (_pool.Count == 0) { FillPool(all.Length); _drawnCount = 0; }   // 抽完自动重置
            int j = _rng.Next(_pool.Count);
            int idx = _pool[j];
            _pool.RemoveAt(j);
            res.Add(all[idx]);
        }
        _result = res.ToArray();
        _drawnCount += res.Count;
        Console.WriteLine("点名：" + string.Join("、", _result));
    }

    internal void Step()
    {
        if (_cardOpen && _rolling)
        {
            double now = _host.NowMs;
            if (now >= _stopAtMs)
            {
                Finish();
                _host.RequestFrame();
                _host.NotifyUiStateChanged();
                if (_quick) _closeAtMs = now + 1500;
            }
            else if (now >= _nextTickMs)
            {
                _nextTickMs += 150;
                _face = PreviewText();
                _host.RequestFrame();
            }
        }
        if (_cardOpen && _closeAtMs > 0 && _host.NowMs >= _closeAtMs)
            CloseFromUi();
        SyncInputWindow();
    }

    private void AdjustCount(int delta)
    {
        int total = Candidates().Length;
        _count = Math.Clamp(_count + delta, 1, Math.Max(1, total));
        SavePrefs();
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine($"点名：一次 {_count} 人");
    }

    private void SavePrefs()
    {
        _host.SetUiPref("rollCount", _count == 1 ? null : _count.ToString());
        _host.SetUiPref("rollMaxNum", _maxNum == 60 ? null : _maxNum.ToString());
    }

    internal void LoadPrefs()
    {
        if (int.TryParse(_host.GetUiPref("rollCount"), out int c)) _count = Math.Max(1, c);
        if (int.TryParse(_host.GetUiPref("rollMaxNum"), out int m)) _maxNum = Math.Clamp(m, 1, 200);
    }


    /// <summary>无名单时的学号上限（1..200）。改了清结果/重填池，避免旧号码残留。</summary>
    private void AdjustMaxNum(int delta)
    {
        if (Names.Length > 0) return;
        _maxNum = Math.Clamp(_maxNum + delta, 1, 200);
        _count = Math.Clamp(_count, 1, Math.Max(1, _maxNum));
        _poolTotal = -1;
        EnsurePool(Candidates().Length);
        _result = Array.Empty<string>();
        _face = "";
        SavePrefs();
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine($"点名：学号范围 1–{_maxNum}");
    }

    public bool PointerDown(float x, float y)
    {
        if (!_cardOpen) return false;
        var screen = _host.ScreenRect;
        float dpi = _host.UiUnit;
        var win = RollWin.WindowRect(screen, dpi, _cx, _cy);
        if (!win.Contains(x, y)) return false;
        float u = RollWin.Unit(screen, dpi);

        switch (RollWin.ZoneAt(win, u, x, y))
        {
            case RollZone.Close: CloseFromUi(); return true;
            case RollZone.CountMinus: AdjustCount(-1); return true;
            case RollZone.CountPlus: AdjustCount(+1); return true;
            case RollZone.NumMinus: AdjustMaxNum(-1); return true;
            case RollZone.NumPlus: AdjustMaxNum(+1); return true;
            case RollZone.Draw: StartFromUi(); return true;
            case RollZone.PoolReset: ResetPoolFromUi(); return true;

            case RollZone.Reload: ReloadNamesFromUi(); return true;
        }

        _grabDX = x - win.MinX;
        _grabDY = y - win.MinY;
        _pressX = x; _pressY = y;
        _pressAtMs = _host.NowMs;
        _dragging = false;
        return true;
    }

    public bool PointerMove(float x, float y)
    {
        if (!_cardOpen) return false;
        // 同计时窗：**只有真的按着才拖动**。
        if (Capturing)
        {
            if (_pressAtMs >= 0 && !_dragging)
            {
                float lim = 4f * _host.UiUnit;
                if (MathF.Abs(x - _pressX) > lim || MathF.Abs(y - _pressY) > lim)
                    _dragging = true;
            }
            if (_dragging)
            {
                var screen = _host.ScreenRect;
                float dpi = _host.UiUnit;
                var win = RollWin.WindowRect(screen, dpi, _cx, _cy);
                float w = win.MaxX - win.MinX, h = win.MaxY - win.MinY;
                float m = 8f * dpi;
                float left = Math.Clamp(x - _grabDX, screen.MinX + m,
                                        MathF.Max(screen.MinX + m, screen.MaxX - m - w));
                float top = Math.Clamp(y - _grabDY, screen.MinY + m,
                                       MathF.Max(screen.MinY + m, screen.MaxY - m - h));
                _cx = left + w * 0.5f;
                _cy = top + h * 0.5f;
                _host.RequestFrame();
                return true;
            }
        }
        return Contains(x, y);
    }

    public void PointerUp(float x, float y)
    {
        if (!_cardOpen) return;
        if (_dragging)
        {
            _dragging = false;
            _pressAtMs = double.NegativeInfinity;
            SavePos();
            _host.RequestFrame();
            return;
        }
        if (_pressAtMs >= 0)
        {
            _pressAtMs = double.NegativeInfinity;
            _host.RequestFrame();
        }
    }

    private void LoadPosIfNeeded()
    {
        if (_posLoaded) return;
        _posLoaded = true;
        var p = _host.GetUiPref("rollPos");
        if (string.IsNullOrEmpty(p)) return;
        var parts = p.Split(',');
        if (parts.Length != 2) return;
        if (!float.TryParse(parts[0], out float lx) || !float.TryParse(parts[1], out float ly)) return;
        var screen = _host.ScreenRect;
        _cx = screen.MinX + lx * _host.DpiScale;
        _cy = screen.MinY + ly * _host.DpiScale;
    }

    private void SavePos()
    {
        var screen = _host.ScreenRect;
        _host.SetUiPref("rollPos", $"{(_cx - screen.MinX) / _host.DpiScale:F0},"
                           + $"{(_cy - screen.MinY) / _host.DpiScale:F0}");
    }

    internal bool InputWindowShown => Input.Shown;
    internal void InputWindowRect(out RectF rect) => rect = Input.Rect;

    private void SyncInputWindow()
    {
        if (!_cardOpen || !_host.PassThrough) { Input.Hide(); return; }
        if (_host.EnsureCardInputWindow(Input)) Input.ShowAt(CardRect());
    }

    // ---- 点名名单（Names.txt）-----------------------------------------------

    internal string[] Names { get; private set; } = Array.Empty<string>();
    internal static string NamesPathOverride;
    internal static string NamesFilePath => NamesPathOverride ?? Path.Combine(
        UserDataPaths.RoamingRoot, "Names.txt");

    internal void LoadNames()
    {
        try
        {
            if (!File.Exists(NamesFilePath)) { Names = Array.Empty<string>(); return; }
            var list = new List<string>();
            foreach (var raw in File.ReadAllLines(NamesFilePath))
            {
                var s = raw.Trim();
                if (s.Length == 0 || s.StartsWith('#')) continue;
                list.Add(s);
            }
            Names = list.ToArray();
        }
        catch (Exception ex)
        {
            Names = Array.Empty<string>();
            Console.WriteLine("点名名单读取失败：" + ex.Message);
        }
    }

    internal void ReloadNamesFromUi()
    {
        LoadNames();
        var all = Candidates();
        _count = Math.Clamp(_count, 1, Math.Max(1, all.Length));
        EnsurePool(all.Length);
        Console.WriteLine($"点名名单：{Names.Length} 个名字（{NamesFilePath}）");
        _host.NotifyUiStateChanged();
    }

    // ---- 自检钩子（开发期用）------------------------------------------------

    internal void TickForTest() => Step();
    internal void PointerDownForTest(float x, float y) => PointerDown(x, y);
    internal void PointerMoveForTest(float x, float y) => PointerMove(x, y);
    internal void PointerUpForTest(float x, float y) => PointerUp(x, y);
    internal void OpenForTest() => OpenFromUi();
    internal void OpenOneForTest() => OpenOneFromUi();
    internal void SetSeedForTest(int seed) => _rng = new Random(seed);
    internal void SetMaxForTest(int v)
    {
        if (Names.Length > 0) return;
        _maxNum = Math.Clamp(v, 1, 200);
        _count = Math.Clamp(_count, 1, _maxNum);
        _poolTotal = -1;
        EnsurePool(Candidates().Length);
        _host.RequestFrame();
    }
    internal void FinishNowForTest() { if (_rolling) { Finish(); _host.RequestFrame(); _host.NotifyUiStateChanged(); } }
}
