// [职责] 计时卡：几何、状态、指针；引擎侧的课堂接线也在这里。
// [测试] --timertest

using Vortice.Mathematics;

namespace InkEngine;

/// <summary>计时窗口上点到了哪一块（2026-10-05 重设计：独立窗口 + 本项目自己的版式）。</summary>
internal enum TimerZone
{
    None = 0,
    Body,        // 空白：拖动窗口
    Value,       // 数字/环：倒计时待机=进"改时长"；跑/暂停=暂停/继续；到点=重开
    Start,       // 开始 / 暂停 / 继续 / 到点重开
    Lap,         // 秒表：分段（只记录，不打断计时）
    Reset,       // 重置回待机
    Minimize,    // 收成 48 高·按数字算宽 小挂钟（点一下还原）
    Fullscreen,  // 全屏
    Close,       // 停止并关窗（InkClass 同款语义）
    Tab0, Tab1, Tab2, Tab3,
    Ok,          // 改时长态的 ✓
    Restore,     // 最小化态点数字：还原
}

/// <summary>秒表的一行分段统计。Number 从 1 开始；Tail = 最后一次计次到暂停之间的尾段。</summary>
internal readonly record struct TimerLapView(int Number, double LapMs, double TotalMs, bool Tail);

/// <summary>
/// 课堂窗的共同缩放：设计稿（逻辑像素）→ 物理像素。
/// 屏幕放不下时按 0.94 个工作区等比缩小；放得下就 1:1（再乘 DPI）。
/// </summary>
internal static class WinScale
{
    public static float Unit(in RectF screen, float dpi, float dw, float dh)
    {
        float availW = (screen.MaxX - screen.MinX) * 0.94f;
        float availH = (screen.MaxY - screen.MinY) * 0.94f;
        float needW = dw * dpi, needH = dh * dpi;
        float k = 1f;
        if (needW > availW) k = MathF.Min(k, availW / needW);
        if (needH > availH) k = MathF.Min(k, availH / needH);
        return k * dpi;
    }

    /// <summary>按中心摆窗并夹进工作区（cx/cy 为物理坐标；NaN = 居中）。</summary>
    public static RectF PlaceCentered(in RectF screen, float w, float h, float cx, float cy, float dpi)
    {
        float left = float.IsNaN(cx) ? (screen.MinX + screen.MaxX - w) * 0.5f : cx - w * 0.5f;
        float top = float.IsNaN(cy) ? (screen.MinY + screen.MaxY - h) * 0.5f : cy - h * 0.5f;
        float m = 8f * dpi;
        left = Math.Clamp(left, screen.MinX + m, MathF.Max(screen.MinX + m, screen.MaxX - m - w));
        top = Math.Clamp(top, screen.MinY + m, MathF.Max(screen.MinY + m, screen.MaxY - m - h));
        return new RectF { MinX = left, MinY = top, MaxX = left + w, MaxY = top + h };
    }
}

/// <summary>
/// 计时窗几何（**2026-10-05 重设计**，理由见下面那段"为什么重画"）。
///
/// 设计稿 1100×700、卡片内缩 60（卡片 980×580）；改时长态、最小化 48 高·按数字算宽、全屏。
/// 全部乘 u（= DpiScale × 适配缩放）得到物理像素。
///
/// ## 为什么重画（这一段是这次改动的全部理由，别删）
///
/// 原来的版式是**照着 InkClass 的 CountdownTimerWindow 1:1 复刻**的：顶部三个
/// 药丸页签居中、下面一个大圆环、底部一排**圆形**按钮（蓝色开始 / 白色重置 /
/// 白色收起 / 白色全屏 / **红色圆形关闭**）、浅蓝面板 + 蓝描边。功能是对的，
/// 但那套版式本身是别人的识别特征——别人一眼就认得出"这是照着谁做的"。
///
/// 这一版换成**本项目自己的语言**（和主工具带 /「更多」面板同一套）：
///   · 卡片：InkUi.Tokens 那套面板底 + 1px 描边 + 18 圆角 + 八层投影，**并且支持深色**；
///   · 模式选择：左边**贴边**的分段控件（凹槽 + 选中药丸），和工具带上
///     「整笔 ⇄ 面积」那一档同源，不再是居中的三个独立药丸；
///   · 窗口钮（收起 / 全屏 / 关闭）搬到**右上角**，方块幽灵钮，不再是底部一排圆钮；
///   · 主按钮**带文字**（开始 / 暂停 / 重置）——投影上远处要能读出来，光靠图标不够；
///   · 到点时数字与环一起变红（原来只有一个红色小药丸，隔远看不见）。
///
/// ⚠ **对外的方法名一个都没改**（`CardRect` / `TabRect` / `BtnRect` / `ValueRect` /
/// `StepRect` / `OkRect` / `ZoneAt` …）：自检与出图都按名字调它们。改版式不该顺手
/// 改 API——那会让"界面变了"和"自检失灵"两件事混在一起分不清。
/// </summary>
internal static class TimerWin
{
    public const float DW = 1100f, DH = 700f, Inset = 60f;
    /// <summary>收起后的挂钟：**高固定 48**（和 PDF 底条同高），整框可拖、单击还原。</summary>
    public const float MinDH = 48f;

    /// <summary>
    /// 收起态宽度**按数字长度算**，不再固定 206（2026-11-17 用户反馈："计时器小化以后
    /// 左右边距太大，看着不合适"）。
    ///
    /// 206 是旧版留的：那时底部还有一条拖动条，宽度是给"数字 + 拖动条"配的；
    /// 2026-11-16 把拖动条去掉、整框都能拖之后，206 就只剩数字居中的大片留白了
    /// （48 高的小窗里 27px 的 `12:34` 两侧各空出约 65px）。
    ///
    /// 现在按 `数字宽 + 两侧各 16` 算，`H:MM:SS` 这种更长的文本会自动变宽；
    /// 上不超 <see cref="MinDWMax"/>、下不低于 <see cref="MinDWMin"/>
    /// （太窄会让"点一下还原"的热区变小、也摆不下两位分钟数）。
    /// </summary>
    public const float MinDWMax = 206f, MinDWMin = 104f;
    /// <summary>收起态左右内边距（逻辑像素）。</summary>
    public const float MinPadX = 16f;
    /// <summary>收起态数字字号（逻辑像素）。</summary>
    public const float MinTextPx = 27f;

    /// <summary>
    /// 收起态的宽度（物理像素）：按当前要显示的数字估宽。
    /// **画、命中、窗口矩形都读这一份**——两处各算一套就会"看着合适、点不中"。
    /// </summary>
    public static float MinWidthFor(string text, float u)
    {
        float w = DocResumeLayout.EstimateTextWidth(text, MinTextPx) * u + 2f * MinPadX * u;
        return Math.Clamp(w, MinDWMin * u, MinDWMax * u);
    }
    /// <summary>模式数（倒计时 / 正计时 / 秒表 / 时间）——页签、运行槽、命中都读它。</summary>
    public const int ModeCount = 4;
    private const float CardDW = DW - Inset * 2f;   // 980
    private const float CardDH = DH - Inset * 2f;   // 580

    // ---- 版式常量（相对卡片左上角；数字后面那行是"凭什么这么定"）--------------
    /// <summary>卡片内边距 32：和主工具带那套"4 的倍数"节奏一致。</summary>
    public const float Pad = 32f;
    /// <summary>顶栏（分段 + 窗口钮）那一行。</summary>
    private const float TopY = 28f, TopH = 40f;
    private const float SegW = 108f, SegH = 30f, SegGap = 4f;
    /// <summary>窗口钮 34 方块、间隔 10。</summary>
    private const float WinD = 34f, WinGap = 10f;
    private const float RingY = 300f, RingR0 = 168f, RingTh0 = 10f;
    /// <summary>环下面那行：倒计时到点用“时间到”，秒表用最近一次计次。**故意不再套药丸**：
    /// 药丸是 InkClass 的签名形状，去掉以后这一行才像本项目的东西。</summary>
    private const float CapY = 478f, CapH = 26f, CapW = 700f;
    /// <summary>底部按钮行：比旧版下移 6px，和 26px 的说明行留出 8px 呼吸。</summary>
    private const float BarY = 512f, BarH = 52f;
    private const float StartW = 176f, ResetW = 108f, BarGap = 14f;
    private const float StepW = 100f, StepH = 40f, StepGapX = 12f;
    private const float StepColW = 212f, StepColGap = 32f;
    private const float OkW = 148f, OkH = 48f;

    // ---- 暂停统计（秒表）------------------------------------------------------
    public const int StatsRowsPerPage = 9;
    private const float StatsY = 112f, StatsH = 356f;
    private const float StatsLeftW = 298f, StatsGapX = 24f;
    private const float StatsHeaderY = 12f, StatsHeaderH = 32f;
    private const float StatsRowY = 50f, StatsRowH = 28f;
    private const float StatsFooterY = 322f, StatsFooterH = 28f;

    public static float Unit(in RectF screen, float dpi)
    {
        // 正常态最多占屏幕宽 70%、高 80%；全屏态由 WindowRect 直接铺满，
        // 最小态也沿用这个上限，避免 200%+大界面档时小窗反而变巨窗。
        float u = WinScale.Unit(screen, dpi, DW, DH);
        float maxW = MathF.Max(1f, (screen.MaxX - screen.MinX) * 0.70f);
        float maxH = MathF.Max(1f, (screen.MaxY - screen.MinY) * 0.80f);
        return MathF.Min(u, MathF.Min(maxW / DW, maxH / DH));
    }

    public static RectF WindowRect(in RectF screen, float dpi, float cx, float cy, bool minimized, bool fullscreen,
                                   float minW = 0f)
    {
        if (fullscreen) return screen;
        float u = Unit(screen, dpi);
        // 收起态宽度按数字长度算（见 MinWidthFor）；调用方没给就退回旧上限 206。
        float w = minimized ? (minW > 0f ? minW : MinDWMax * u) : DW * u;
        float h = (minimized ? MinDH : DH) * u;
        return WinScale.PlaceCentered(screen, w, h, cx, cy, dpi);
    }

    /// <summary>fullscreen 时卡片 = 整屏（不再内缩，真全屏）；最小化时卡片 = 小窗。</summary>
    public static RectF CardRect(in RectF win, float u, bool minimized, bool fullscreen = false)
    {
        if (minimized || fullscreen) return win;
        float ins = Inset * u;
        return new RectF { MinX = win.MinX + ins, MinY = win.MinY + ins, MaxX = win.MaxX - ins, MaxY = win.MaxY - ins };
    }

    /// <summary>全屏时按卡片大小把布局整体放大（普通态恒为 1）。</summary>
    public static float Layout(in RectF card, float u)
    {
        float scale = MathF.Min((card.MaxX - card.MinX) / (CardDW * u), (card.MaxY - card.MinY) / (CardDH * u));
        return u * MathF.Max(1f, scale);
    }

    public static float CX(in RectF card) => (card.MinX + card.MaxX) * 0.5f;

    private static RectF Circle(float cx, float cy, float d) => new()
    {
        MinX = cx - d * 0.5f, MinY = cy - d * 0.5f, MaxX = cx + d * 0.5f, MaxY = cy + d * 0.5f,
    };

    // ---- 顶栏 ---------------------------------------------------------------

    /// <summary>四段模式控件：贴左边，不再居中（居中那三个药丸是原来最像"照搬"的地方）。</summary>
    public static RectF TabRect(in RectF card, float u, int i)
    {
        float x = card.MinX + (Pad + i * (SegW + SegGap)) * u;
        float y = card.MinY + (TopY + (TopH - SegH) * 0.5f) * u;
        return new RectF { MinX = x, MinY = y, MaxX = x + SegW * u, MaxY = y + SegH * u };
    }

    /// <summary>分段控件外面那道**凹槽**（整段内缩 4）——和工具带上那档同一套画法。
    /// 2026-11-16 起是四段（倒计时 / 正计时 / 秒表 / 时间），4×108 + 3×4 在 980 卡片里放得下。</summary>
    public static RectF SegTroughRect(in RectF card, float u)
    {
        var a = TabRect(card, u, 0);
        var b = TabRect(card, u, ModeCount - 1);
        return new RectF { MinX = a.MinX - 4f * u, MinY = card.MinY + TopY * u,
                           MaxX = b.MaxX + 4f * u, MaxY = card.MinY + (TopY + TopH) * u };
    }

    // ---- 主区（环 + 数字 + 说明）---------------------------------------------

    public static float RingCY(in RectF card, float u) => card.MinY + RingY * u;
    public static float RingR(float u) => RingR0 * u;
    public static float RingTh(float u) => RingTh0 * u;

    /// <summary>环+大字所在区域（“点数字/环”热区）。</summary>
    public static RectF ValueRect(in RectF card, float u)
    {
        float c = CX(card), cy = RingCY(card, u), r = RingR(u) + 26f * u;
        return new RectF { MinX = c - r, MinY = cy - r, MaxX = c + r, MaxY = cy + r };
    }

    /// <summary>环下面那行：倒计时到点 / 秒表最近一次计次。名字沿用旧的 <c>PillRect</c>，
    /// 但**画法已经改成纯文字**，不再有药丸底。</summary>
    public static RectF PillRect(in RectF card, float u)
        => new() { MinX = CX(card) - CapW * u * 0.5f, MinY = card.MinY + CapY * u,
                   MaxX = CX(card) + CapW * u * 0.5f, MaxY = card.MinY + (CapY + CapH) * u };

    /// <summary>「时间」档的大字区（HH:mm）：不画环、不画进度，只占中间这块。
    /// 比环略高一点，字才撑得满卡片；窗口钮 / 页签仍在顶栏。</summary>
    public static RectF ClockValueRect(in RectF card, float u)
        => new() { MinX = CX(card) - 360f * u, MinY = card.MinY + 150f * u,
                   MaxX = CX(card) + 360f * u, MaxY = card.MinY + 410f * u };

    // ---- 秒表暂停统计 --------------------------------------------------------

    public static RectF StatsLeftRect(in RectF card, float u)
        => new()
        {
            MinX = card.MinX + Pad * u,
            MinY = card.MinY + StatsY * u,
            MaxX = card.MinX + (Pad + StatsLeftW) * u,
            MaxY = card.MinY + (StatsY + StatsH) * u,
        };

    public static RectF StatsTableRect(in RectF card, float u)
    {
        var left = StatsLeftRect(card, u);
        return new()
        {
            MinX = left.MaxX + StatsGapX * u,
            MinY = card.MinY + StatsY * u,
            MaxX = card.MaxX - Pad * u,
            MaxY = card.MinY + (StatsY + StatsH) * u,
        };
    }

    public static RectF StatsHeaderRect(in RectF card, float u)
    {
        var table = StatsTableRect(card, u);
        return new()
        {
            MinX = table.MinX + 18f * u,
            MinY = table.MinY + StatsHeaderY * u,
            MaxX = table.MaxX - 18f * u,
            MaxY = table.MinY + (StatsHeaderY + StatsHeaderH) * u,
        };
    }

    public static RectF StatsRowRect(in RectF card, float u, int row)
    {
        var table = StatsTableRect(card, u);
        float y = table.MinY + (StatsRowY + row * StatsRowH) * u;
        return new()
        {
            MinX = table.MinX + 18f * u,
            MinY = y,
            MaxX = table.MaxX - 18f * u,
            MaxY = y + StatsRowH * u,
        };
    }

    public static RectF StatsPrevRect(in RectF card, float u)
    {
        var table = StatsTableRect(card, u);
        float d = StatsFooterH * u;
        float cx = CX(table) - 76f * u;
        return new() { MinX = cx - d * 0.5f, MinY = table.MinY + StatsFooterY * u,
                       MaxX = cx + d * 0.5f, MaxY = table.MinY + (StatsFooterY + StatsFooterH) * u };
    }

    public static RectF StatsNextRect(in RectF card, float u)
    {
        var table = StatsTableRect(card, u);
        float d = StatsFooterH * u;
        float cx = CX(table) + 76f * u;
        return new() { MinX = cx - d * 0.5f, MinY = table.MinY + StatsFooterY * u,
                       MaxX = cx + d * 0.5f, MaxY = table.MinY + (StatsFooterY + StatsFooterH) * u };
    }

    public static RectF StatsPageTextRect(in RectF card, float u)
    {
        var prev = StatsPrevRect(card, u);
        var next = StatsNextRect(card, u);
        return new() { MinX = prev.MaxX + 8f * u, MinY = prev.MinY,
                       MaxX = next.MinX - 8f * u, MaxY = prev.MaxY };
    }

    // ---- 底部主按钮（带文字）-------------------------------------------------

    /// <summary>
    /// 底部永远只有两枚按钮：左边主按钮（开始 / 暂停 / 继续），右边副按钮。
    /// 副按钮是**上下文键**：秒表跑着 =「分段」，待机 / 暂停 =「重置」。
    /// 这样运行中不出现重置，少一枚按钮，也不会误触清空。
    /// </summary>
    public static RectF BtnRect(in RectF card, float u, TimerZone which)
    {
        switch (which)
        {
            case TimerZone.Start:
            case TimerZone.Lap:
            case TimerZone.Reset:
            {
                float total = (StartW + BarGap + ResetW) * u;
                float x = CX(card) - total * 0.5f;
                float y = card.MinY + BarY * u;
                if (which == TimerZone.Start)
                    return new RectF { MinX = x, MinY = y, MaxX = x + StartW * u, MaxY = y + BarH * u };
                x += (StartW + BarGap) * u;
                return new RectF { MinX = x, MinY = y, MaxX = x + ResetW * u, MaxY = y + BarH * u };
            }
            case TimerZone.Minimize:
            case TimerZone.Fullscreen:
            case TimerZone.Close:
            {
                // 右上角三个方块钮，从右往左排：关闭 / 全屏 / 收起。
                float d = WinD * u;
                float y = card.MinY + (TopY + (TopH - WinD) * 0.5f) * u;
                float cx = card.MaxX - Pad * u - d * 0.5f;
                int back = which == TimerZone.Close ? 0 : which == TimerZone.Fullscreen ? 1 : 2;
                cx -= back * (WinD + WinGap) * u;
                return new RectF { MinX = cx - d * 0.5f, MinY = y, MaxX = cx + d * 0.5f, MaxY = y + d };
            }
            default: return new RectF();
        }
    }

    // ---- 改时长态 -----------------------------------------------------------

    /// <summary>改时长态的大数字（`HH:MM:SS`）。</summary>
    public static RectF EditValueRect(in RectF card, float u)
        => new() { MinX = CX(card) - 320f * u, MinY = card.MinY + 150f * u,
                   MaxX = CX(card) + 320f * u, MaxY = card.MinY + 270f * u };

    /// <summary>单位标题（时 / 分 / 秒）那一行。</summary>
    public static RectF StepLabelRect(in RectF card, float u, int unit)
    {
        float colW = StepColW * u;
        float total = (colW * 3f + StepColGap * 2f * u);
        float x = CX(card) - total * 0.5f + unit * (colW + StepColGap * u);
        return new RectF { MinX = x, MinY = card.MinY + 292f * u, MaxX = x + colW, MaxY = card.MinY + 318f * u };
    }

    /// <summary>
    /// ± 步进钮：unit 0 时 / 1 分 / 2 秒；pair 0=加（+5 / +1）1=减（−5 / −1）；row 0/1。
    ///
    /// 版式是**三列 2×2 的小格**（每列一个单位，标题在上面）——原来是把 18 个钮
    /// 撒在数字上下两片，投影上根本分不清哪个是哪个单位的。
    ///
    /// ⚠ `row` 是**列**（左右），`pair` 是**行**（上下）。这两个别搞反：搞反了排出来
    /// 是斜着的一串阶梯，看着像坏掉而不是像设计（第一版就踩了这个，看图才看出来）。
    /// </summary>
    public static RectF StepRect(in RectF card, float u, int unit, int pair, int row)
    {
        var lab = StepLabelRect(card, u, unit);
        float w = StepW * u, h = StepH * u;
        float x = lab.MinX + row * (StepW + StepGapX) * u;
        float y = card.MinY + (pair == 0 ? 330f : 378f) * u;
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    /// <summary>改时长态的「确定」——整宽药丸，不是原来那个孤零零的小圆 ✓。</summary>
    public static RectF OkRect(in RectF card, float u)
        => new() { MinX = CX(card) - OkW * u * 0.5f, MinY = card.MinY + 500f * u,
                   MaxX = CX(card) + OkW * u * 0.5f, MaxY = card.MinY + (500f + OkH) * u };

    // ---- 最小化态 ------------------------------------------------------------

    /// <summary>收起态整框都是"点一下还原"的热区（2026-11-16：原来的底部拖动条去掉，
    /// 这么小再分两块只会点错）。拖动判据在移动里按 4px 阈值分开。</summary>
    public static RectF MinimalDigitsRect(in RectF card, float u)
        => new() { MinX = card.MinX, MinY = card.MinY, MaxX = card.MaxX, MaxY = card.MaxY };

    /// <summary>收起态数字**实际占的那一块**（左右各留 <see cref="MinPadX"/>，上下整高）。
    /// 只给"文字该怎么摆"用；命中仍是整框（见 <see cref="MinimalDigitsRect"/>）。</summary>
    public static RectF MinimalTextBox(in RectF card, float u)
        => new()
        {
            MinX = card.MinX + MinPadX * u, MinY = card.MinY,
            MaxX = card.MaxX - MinPadX * u, MaxY = card.MaxY,
        };

    // ---- 命中 ---------------------------------------------------------------

    public static TimerZone ZoneAt(in RectF card, float u, float x, float y, bool edit, bool countdown,
                                   bool withLap = false, bool clock = false)
    {
        if (!card.Contains(x, y)) return TimerZone.None;
        for (int i = 0; i < ModeCount; i++)
            if (TabRect(card, u, i).Contains(x, y)) return TimerZone.Tab0 + i;

        // 「时间」档没有开始 / 暂停 / 重置 / 分段 / 改时长：除了页签和三个窗口钮，
        // 其余都当空白（可拖动、双击全屏）。数字区也不再是暂停热区。
        if (clock)
        {
            if (BtnRect(card, u, TimerZone.Close).Contains(x, y)) return TimerZone.Close;
            if (BtnRect(card, u, TimerZone.Minimize).Contains(x, y)) return TimerZone.Minimize;
            if (BtnRect(card, u, TimerZone.Fullscreen).Contains(x, y)) return TimerZone.Fullscreen;
            return TimerZone.Body;
        }

        if (edit && countdown)
        {
            // 改时长态：**底排那组按钮这时不画也不响应**（否则「确定」和「开始」抢同一块，
            // 会出现"点确定却把计时开了"）。顶栏的三个窗口钮照常可用。
            if (OkRect(card, u).Contains(x, y)) return TimerZone.Ok;
            if (EditValueRect(card, u).Contains(x, y)) return TimerZone.Value;
            if (BtnRect(card, u, TimerZone.Close).Contains(x, y)) return TimerZone.Close;
            if (BtnRect(card, u, TimerZone.Minimize).Contains(x, y)) return TimerZone.Minimize;
            if (BtnRect(card, u, TimerZone.Fullscreen).Contains(x, y)) return TimerZone.Fullscreen;
            return TimerZone.Body;
        }

        if (ValueRect(card, u).Contains(x, y)) return TimerZone.Value;
        if (BtnRect(card, u, TimerZone.Start).Contains(x, y)) return TimerZone.Start;
        if (BtnRect(card, u, TimerZone.Reset).Contains(x, y))
            return withLap ? TimerZone.Lap : TimerZone.Reset;
        if (BtnRect(card, u, TimerZone.Minimize).Contains(x, y)) return TimerZone.Minimize;
        if (BtnRect(card, u, TimerZone.Fullscreen).Contains(x, y)) return TimerZone.Fullscreen;
        if (BtnRect(card, u, TimerZone.Close).Contains(x, y)) return TimerZone.Close;
        return TimerZone.Body;
    }

    // ---- 文本格式（纯函数）---------------------------------------------------

    /// <summary>毫秒 → 文本。倒计时/正计时 `MM:SS`（超一小时 `H:MM:SS`），秒表多 `.cc`。</summary>
    public static string Format(float ms, TimerMode mode)
    {
        long t = (long)MathF.Max(0f, ms);
        long cs = (t / 10) % 100;
        long s = t / 1000;
        long m = s / 60; s %= 60;
        long h = m / 60; m %= 60;
        string main = h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m:00}:{s:00}";
        return mode == TimerMode.Stopwatch ? $"{main}.{cs:00}" : main;
    }

    /// <summary>到点后的超时文本（`+00:27`）。</summary>
    public static string FormatOvertime(float ms)
    {
        long t = (long)MathF.Max(0f, ms);
        long s = t / 1000;
        long m = s / 60; s %= 60;
        long h = m / 60; m %= 60;
        return h > 0 ? $"+{h}:{m:00}:{s:00}" : $"+{m:00}:{s:00}";
    }

    public static string ModeName(TimerMode mode) => mode switch
    {
        TimerMode.Countdown => "倒计时",
        TimerMode.CountUp => "正计时",
        TimerMode.Clock => "时间",
        _ => "秒表",
    };

    /// <summary>「时间」档的显示串：本机 24 小时制 `HH:mm`（不显示秒）。纯函数，自检可直接断言。</summary>
    public static string ClockText(DateTime now)
        => now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>单位标题（时 / 分 / 秒）。</summary>
    public static string UnitName(int unit) => unit switch { 0 => "时", 1 => "分", _ => "秒" };
}

/// <summary>
/// 计时卡（倒计时 / 正计时 / 秒表 / 时间）：状态、每帧推进、指针、位置和偏好。
/// 自己持有状态，只通过 <see cref="IClassroomHost"/> 用引擎；几何在 <see cref="TimerWin"/>，画在 `ClassroomDraw`。
/// </summary>
internal sealed class TimerCard : IClassroomCard
{
    private readonly ClassroomTools _room;
    private readonly IClassroomHost _host;

    public TimerCard(ClassroomTools room) { _room = room; _host = room.Host; }

    /// <summary>这一次按下归这张卡片：引擎在按下那一刻立起、抬指清掉；拖动只认它。</summary>
    public bool Capturing { get; set; }
    /// <summary>系统把捕获拿走了：这次按下和拖动都不算数。</summary>
    public void CancelPress() { Capturing = false; _dragging = false; }

    /// <summary>一个模式（倒计时/正计时/秒表）自己的运行状态——切页签只换显示，不打断。
    /// 「时间」不参与运行：它的槽位恒为空。</summary>
    private struct Run
    {
        public bool Active, Paused, Finished;
        public double Accum, Anchor;
        public float Value, Overtime;
        public long ShownUnit;
    }

    private readonly Run[] _runs = new Run[TimerWin.ModeCount];

    private TimerMode _kind = TimerMode.Countdown;
    private bool _active, _paused, _finished;
    private bool _cardOpen;         // 窗口开着
    private bool _edit;             // 改时长态（仅倒计时）
    private bool _minimized;        // 收成 48 高·按数字算宽 小挂钟
    private bool _fullscreen;
    private int _setH = 0, _setM = 5, _setS = 0;   // 倒计时设定
    private bool _soundOn = true;   // 到点提示音（默认开；窗口上不再放开关）
    private float _durationMs = 300_000f;
    private float _valueMs;         // 倒计时=剩余（>=0）；正/秒=已过
    private float _overtimeMs;      // 到点后的超时（显示 +00:27）
    private double _accumMs;
    private double _anchorMs;
    private long _shownUnit = long.MinValue;
    private long _notifiedSec = long.MinValue;
    private double _pressAtMs = double.NegativeInfinity;
    private float _pressX, _pressY;
    private float _grabDX, _grabDY;
    private bool _dragging, _restoreArmed;
    private int _beepCount;
    private readonly List<double> _lapMarks = new();   // 秒表：每次计次时的累计运行毫秒
    private int _lapPage;                                  // 暂停统计表的页码（0 起）
    private float _cx = float.NaN, _cy = float.NaN;     // 窗口中心（物理）
    private bool _posLoaded;
    private double _lastBodyClickMs = double.NegativeInfinity;
    private float _lastBodyClickX, _lastBodyClickY;

    internal TimerMode Kind => _kind;
    internal bool Active => _active;
    internal bool Paused => _paused;
    internal bool Finished => _finished;
    internal bool Expanded => _fullscreen;      // 兼容旧字段名：现在是"全屏"
    internal bool Minimized => _minimized;
    internal bool CardOpen => _cardOpen;
    internal bool SettingsOpen => _edit;        // 兼容旧字段名：现在是"改时长"
    internal bool SoundOn => _soundOn;
    internal float ValueMs => _valueMs;
    internal float Overtime => _overtimeMs;
    internal int SetH => _setH;
    internal int SetM => _setM;
    internal int SetS => _setS;
    internal int LapCount => _lapMarks.Count;
    internal int LapPage => _lapPage;
    /// <summary>秒表正在跑时右侧才是「分段」；暂停/待机右侧是「重置」。</summary>
    internal bool LapButtonVisible
        => _kind == TimerMode.Stopwatch && _active && !_paused;
    /// <summary>暂停时显示统计表（只影响显示，不改暂停/继续的计时状态）。</summary>
    internal bool StatsVisible
        => _kind == TimerMode.Stopwatch && _active && _paused;

    /// <summary>
    /// 用户在「时间」档按过 ×：之后的文档（PDF）打开**不再自动挂回挂钟**。
    /// 手动打开计时窗 / 选中「时间」页签会把它清掉。
    ///
    /// 不另存字段：这条状态只在读设置、关窗、自动挂回这几处用到，存进偏好表就是唯一真相，
    /// 也避免给 Engine 再加一个永远跟着 Engine 走的私有 bool（ADR-005 D1）。
    /// </summary>
    internal bool ClockClosed => _host.GetUiPref("timerClockClosed") == "1";

    private void SetClockClosed(bool closed)
        => _host.SetUiPref("timerClockClosed", closed ? "1" : null);

    /// <summary>「时间」档的最小刷新粒度：当前分钟（本地时间）。(2026-11-16)</summary>
    private static long ClockMinuteBucket()
        => DateTime.Now.Ticks / TimeSpan.TicksPerMinute;

    /// <summary>要连续帧：**任一模式**在跑就画（切走的也在跑、也要到点；用户 2026-10-03 定）。
    /// 「时间」档只要**一分钟一帧**：分钟桶变了才要帧，平时不占 60fps（用户 2026-11-16 定）。</summary>
    internal bool WantsFrame
    {
        get
        {
            if (!_cardOpen) return false;
            if (_kind == TimerMode.Clock) return ClockMinuteBucket() != _shownUnit;
            for (int i = 0; i < TimerWin.ModeCount; i++)
            {
                var r = GetRun((TimerMode)i);
                if (r.Active && !r.Paused) return true;
            }
            return false;
        }
    }

    /// <summary>窗口这一刻的矩形（最小化/全屏都从这一处算）。</summary>
    internal RectF CardRect()
    {
        var screen = _host.ScreenRect;
        LoadPosIfNeeded();
        return TimerWin.WindowRect(screen, _host.UiUnit, _cx, _cy, _minimized, _fullscreen,
                                   _minimized ? MinWidthNow() : 0f);
    }

    /// <summary>
    /// 收起态这一刻的宽度（物理像素）：按**当前要显示的那串数字**算（2026-11-17）。
    /// 秒表收起会藏掉 `.cc`（见 <see cref="MinimalText"/>），所以要拿收起态的文案量。
    ///
    /// ⚠ 单位必须是 <see cref="Unit"/>（= Dpi × 适配缩放），**不是** `UiUnit`：
    /// `WindowRect` 的宽高都乘前者；用 `UiUnit` 时 1100×700 被屏宽 70% 压过的那一档会算错，
    /// 收起态会比预期宽一圈（自检当场抓到 220 vs 176）。
    /// </summary>
    internal float MinWidthNow()
        => TimerWin.MinWidthFor(MinimalText(), Unit());

    /// <summary>计时窗的物理缩放单位（Overlay 画字/按钮要用同一个，包含界面大小档）。</summary>
    internal float Unit() => TimerWin.Unit(_host.ScreenRect, _host.UiUnit);

    internal bool Contains(float x, float y)
        => _cardOpen && CardRect().Contains(x, y);

    /// <summary>窗口上显示的主数字：倒计时待机=设定时长；到点=超时 `+00:27`；其余=计数；
    /// 「时间」=本机 `HH:mm`（24 小时，不带秒）。</summary>
    internal string DisplayText()
    {
        if (_kind == TimerMode.Clock) return TimerWin.ClockText(DateTime.Now);
        if (_kind == TimerMode.Countdown)
        {
            if (!_active) return TimerWin.Format(_durationMs, TimerMode.Countdown);
            if (_finished) return TimerWin.FormatOvertime(_overtimeMs);
            return TimerWin.Format(_valueMs, TimerMode.Countdown);
        }
        return TimerWin.Format(_valueMs, _kind);
    }

    /// <summary>
    /// 收起态（48 高·按数字算宽）的数字：秒表藏掉 `.cc`（那个宽度下小数只会挤成一团），
    /// 倒计时 / 正计时 / 时间用正常文本。
    /// </summary>
    internal string MinimalText()
    {
        string s = DisplayText();
        if (_kind != TimerMode.Stopwatch) return s;
        int dot = s.IndexOf('.');
        return dot > 0 ? s[..dot] : s;
    }

    /// <summary>环的填充比例：倒计时=剩余占比；正计时/秒表=当前一分钟内的进度；时间=无环。</summary>
    internal float RingFraction()
    {
        if (_kind == TimerMode.Clock) return 0f;
        if (_kind == TimerMode.Countdown)
        {
            if (!_active) return 1f;
            if (_finished) return 0f;
            return _durationMs > 0f ? Math.Clamp(_valueMs / _durationMs, 0f, 1f) : 0f;
        }
        if (!_active) return 0f;
        double elapsed = ElapsedMs();
        return (float)((elapsed % 60000.0) / 60000.0);
    }

    private void ClearLaps()
    {
        _lapMarks.Clear();
        _lapPage = 0;
    }

    /// <summary>
    /// 秒表最近一次已经按下的计次。主显示始终是总时间；这一条只给环下方那条
    /// “第 N 次 / 本段 / 累计”提示用。返回 false = 还没有计次。
    /// </summary>
    internal bool TryGetLastLap(out TimerLapView lap)
    {
        lap = default;
        if (_kind != TimerMode.Stopwatch || _lapMarks.Count == 0) return false;
        double total = _lapMarks[^1];
        double prev = _lapMarks.Count > 1 ? _lapMarks[^2] : 0;
        lap = new TimerLapView(_lapMarks.Count, total - prev, total, false);
        return true;
    }

    /// <summary>
    /// 暂停统计用：已计次的每一段 + 最后一次计次到暂停之间的尾段。
    /// 尾段只参与统计显示，不写进 _lapMarks；继续后它自然接回当前段。
    /// </summary>
    internal List<TimerLapView> LapRowsForUi()
    {
        var rows = new List<TimerLapView>();
        if (_kind != TimerMode.Stopwatch) return rows;

        double prev = 0;
        for (int i = 0; i < _lapMarks.Count; i++)
        {
            double total = _lapMarks[i];
            rows.Add(new TimerLapView(i + 1, total - prev, total, false));
            prev = total;
        }

        // 没有按过计次时不伪造“尾段”；左侧总时长已经说明一切。
        if (_lapMarks.Count > 0)
        {
            double total = ElapsedMs();
            if (total - prev > 0.5)
                rows.Add(new TimerLapView(_lapMarks.Count + 1, total - prev, total, true));
        }
        return rows;
    }

    /// <summary>暂停统计表翻页；页码由绘制侧按行数夹紧。</summary>
    internal void SetLapPage(int page)
    {
        _lapPage = Math.Max(0, page);
        _host.RequestFrame();
    }

    private Run CaptureRun() => new()
    {
        Active = _active, Paused = _paused, Finished = _finished,
        Accum = _accumMs, Anchor = _anchorMs,
        Value = _valueMs, Overtime = _overtimeMs, ShownUnit = _shownUnit,
    };

    private void ApplyRun(in Run r)
    {
        _active = r.Active; _paused = r.Paused; _finished = r.Finished;
        _accumMs = r.Accum; _anchorMs = r.Anchor;
        _valueMs = r.Value; _overtimeMs = r.Overtime; _shownUnit = r.ShownUnit;
    }

    private Run GetRun(TimerMode m) => m == _kind ? CaptureRun() : _runs[(int)m];
    private void SetRun(TimerMode m, in Run r) { if (m == _kind) ApplyRun(r); else _runs[(int)m] = r; }
    private void ParkVisibleRun() => _runs[(int)_kind] = CaptureRun();
    private void LoadRun(TimerMode m) { _kind = m; ApplyRun(_runs[(int)m]); }
    private static double RunElapsed(in Run r, double now)
        => r.Accum + (r.Active && !r.Paused ? now - r.Anchor : 0);

    /// <summary>把某个模式的数值按当前时间推一遍（切页签装载后也用它）。</summary>
    private void RefreshRun(TimerMode m)
    {
        var r = GetRun(m);
        double elapsed = RunElapsed(r, _host.NowMs);
        if (m != TimerMode.Countdown) { r.Value = (float)elapsed; r.Overtime = 0f; }
        else if (elapsed <= _durationMs) { r.Value = (float)(_durationMs - elapsed); r.Overtime = 0f; }
        else { r.Value = 0f; r.Overtime = (float)(elapsed - _durationMs); }
        SetRun(m, r);
    }

    /// <summary>页签小圆点：这个模式在跑（亮）/ 暂停（灰）。</summary>
    internal bool TabRunning(int i) { var r = GetRun((TimerMode)i); return r.Active && !r.Paused; }
    internal bool TabPaused(int i) { var r = GetRun((TimerMode)i); return r.Active && r.Paused; }

    private double ElapsedMs()
        => _accumMs + (_active && !_paused ? _host.NowMs - _anchorMs : 0);

    private void RefreshValue()
    {
        double elapsed = ElapsedMs();
        if (_kind != TimerMode.Countdown)
        {
            _valueMs = (float)elapsed;
            _overtimeMs = 0f;
            return;
        }
        if (elapsed <= _durationMs)
        {
            _valueMs = (float)(_durationMs - elapsed);
            _overtimeMs = 0f;
        }
        else
        {
            _valueMs = 0f;
            _overtimeMs = (float)(elapsed - _durationMs);   // 到点后继续正计时（超时）
        }
    }

    private void SyncDurationFromSet()
        => _durationMs = (_setH * 3600f + _setM * 60f + _setS) * 1000f;

    private long DisplayUnit()
        => (long)((_finished && _kind == TimerMode.Countdown ? _overtimeMs : _valueMs)
                  / (_kind == TimerMode.Stopwatch ? 10f : 1000f));

    /// <summary>启动器点「计时器」：开窗、回到待机态（倒计时保留上次设定）。</summary>
    internal void OpenFromUi()
    {
        _cardOpen = true;
        for (int i = 0; i < TimerWin.ModeCount; i++) _runs[i] = default;   // 开窗 = 各模式都归零
        _active = false;
        _paused = false;
        _finished = false;
        _accumMs = 0;
        _edit = false;
        _minimized = false;
        _fullscreen = false;
        _restoreArmed = false;
        _dragging = false;
        _shownUnit = long.MinValue;
        SetClockClosed(false);          // 手动打开 = 撤销"关过时间档"的抑制（2026-11-16）
        ClearLaps();
        // **文档模式里不强制穿透**（2026-11-16 用户报：PDF 开着点「更多 → 计时器」，PDF 整个消失）：
        // 穿透会让 `Overlay.Content.DrawDocPages` 整层让开——卡片还在、页面却没了。
        // 文档里卡片自己那块由 `OverlayLayerRegistration` 的 "timer" 层接输入（同自动挂钟），
        // 桌面 / 放映（没文档）照旧强制穿透，靠接输入小窗点卡片。
        // 关文档时 `CloseDocument` 会按"卡片还开着"补回穿透，桌面不会被整块浮层挡住。
        if (!(_host.InDocument)) _room.WantPassThrough(true);
        RefreshValue();
        SavePrefs();
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine($"计时器：打开窗口（{TimerWin.ModeName(_kind)}）");
    }

    /// <summary>
    /// 换模式页签：把当前模式"停靠"进数组（跑着的继续跑），再装载目标模式。
    /// 用户 2026-10-03：允许切、切走继续跑，页签上用小圆点表示在跑。
    /// 「时间」不参与运行，切过去不打断任何计时（2026-11-16）。
    /// </summary>
    private void SwitchMode(TimerMode target)
    {
        if (target == _kind) return;
        RefreshRun(_kind);
        ParkVisibleRun();
        LoadRun(target);
        _edit = false;
        if (target != TimerMode.Clock) RefreshRun(target);
        _shownUnit = long.MinValue;
        if (target == TimerMode.Clock) SetClockClosed(false);   // 选中「时间」= 重新启用自动挂回
        SavePrefs();
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine($"计时器：切到 {TimerWin.ModeName(target)}"
            + (target != TimerMode.Clock && TabRunning((int)target) ? "（继续跑）" : ""));
    }

    internal void StartFromUi(TimerMode mode, float seconds)
    {
        if (mode == TimerMode.Clock)
        {
            // 「时间」不是计时器：只切显示，不置 Active、不写秒数（自检里也不许"开始"它）。
            SwitchMode(mode);
            _cardOpen = true;
            _minimized = false;
            _shownUnit = long.MinValue;
            _host.RequestFrame();
            _host.NotifyUiStateChanged();
            return;
        }
        if (mode != _kind) { RefreshRun(_kind); ParkVisibleRun(); LoadRun(mode); }
        if (mode == TimerMode.Stopwatch) ClearLaps();   // 新的一轮秒表从零开始
        if (mode == TimerMode.Countdown)
        {
            int total = Math.Max(1, (int)MathF.Round(seconds));
            _setH = total / 3600;
            _setM = (total % 3600) / 60;
            _setS = total % 60;
            SyncDurationFromSet();
        }
        _accumMs = 0;
        _anchorMs = _host.NowMs;
        _active = true;
        _paused = false;
        _finished = false;
        _cardOpen = true;
        _edit = false;
        _shownUnit = long.MinValue;
        RefreshValue();
        SavePrefs();
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine($"计时器：{TimerWin.ModeName(mode)} 开始"
                          + (mode == TimerMode.Countdown ? $"（{_durationMs / 1000f:F0} 秒）" : ""));
    }

    /// <summary>用当前设定开始（倒计时全零时兜底成 1 分钟，同 InkClass）。</summary>
    private void StartFromCurrentSet()
    {
        if (_kind == TimerMode.Countdown)
        {
            if (_setH == 0 && _setM == 0 && _setS == 0)
            {
                _setM = 1;
                SyncDurationFromSet();
            }
            StartFromUi(TimerMode.Countdown, _durationMs / 1000f);
        }
        else
        {
            StartFromUi(_kind, 0f);
        }
    }

    /// <summary>
    /// 秒表分段：只记下当前累计时刻，不改变 Active/Paused/Accum/Anchor。
    /// 主显示始终是总时间，所以这个动作不会“停一下表再接着跑”。
    /// </summary>
    internal void MarkLapFromUi()
    {
        if (_kind != TimerMode.Stopwatch || !_active || _paused) return;

        double total = ElapsedMs();
        double last = _lapMarks.Count > 0 ? _lapMarks[^1] : 0;
        if (total - last <= 0.001) return;   // 同一毫秒重复按，不制造 0 分段

        _lapMarks.Add(total);
        _lapPage = 0;
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine($"计时器：秒表分段 {_lapMarks.Count}"
                          + $"（本段 {total - last:F0}ms，累计 {total:F0}ms）");
    }

    internal void PauseFromUi()
    {
        if (!_active || _paused || _finished) return;
        _accumMs += _host.NowMs - _anchorMs;
        _paused = true;
        if (_kind == TimerMode.Stopwatch) _lapPage = 0;
        RefreshValue();
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine("计时器：暂停");
    }

    internal void ResumeFromUi()
    {
        if (!_active) return;
        if (_finished) { StartFromCurrentSet(); return; }
        if (!_paused) return;
        _paused = false;
        if (_kind == TimerMode.Stopwatch) _lapPage = 0;
        _anchorMs = _host.NowMs;
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine("计时器：继续");
    }

    /// <summary>重置：停表、回待机（倒计时保留设定；正/秒归零）。</summary>
    private void ResetFromUi()
    {
        if (_kind == TimerMode.Stopwatch) ClearLaps();
        _active = false;
        _paused = false;
        _finished = false;
        _accumMs = 0;
        _shownUnit = long.MinValue;
        RefreshValue();
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine("计时器：重置回待机");
    }

    /// <summary>✕：停止并关窗（规范里唯一的 ✕ 语义；InkClass 也是关窗即停表）。
    /// 在「时间」档按 × = 以后文档打开不再自动挂回（用户 2026-11-16 定）。</summary>
    internal void StopFromUi()
    {
        bool was = _active || _cardOpen;
        for (int i = 0; i < TimerWin.ModeCount; i++) _runs[i] = default;   // ✕ = 各模式全部停止
        _active = false;
        _paused = false;
        _finished = false;
        _accumMs = 0;
        ClearLaps();
        _cardOpen = false;
        _edit = false;
        _minimized = false;
        _fullscreen = false;
        _dragging = false;
        _restoreArmed = false;
        if (_kind == TimerMode.Clock) SetClockClosed(true);
        SavePrefs();
        // `Capturing` 不在这里清：它是"这一次按下归窗口"的凭据，
        // 必须等抬指那一下由引擎统一放开（提前清 = 漏掉 ReleaseCapture，整机鼠标挂住）。
        _pressAtMs = double.NegativeInfinity;
        Input.Hide();
        _room.WantPassThrough(false);
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        if (was) Console.WriteLine("计时器：停止并关窗");
    }

    /// <summary>改时长 ±（unit 0 时 / 1 分 / 2 秒）。</summary>
    private void AdjustSet(int unit, int delta)
    {
        if (!_edit || _kind != TimerMode.Countdown) return;
        if (unit == 0) _setH = Math.Clamp(_setH + delta, 0, 99);
        else if (unit == 1) _setM = Math.Clamp(_setM + delta, 0, 59);
        else _setS = Math.Clamp(_setS + delta, 0, 59);
        SyncDurationFromSet();
        RefreshValue();
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine($"计时器：设定 {_setH:00}:{_setM:00}:{_setS:00}");
    }

    private void SavePrefs()
    {
        _host.SetUiPref("timerKind", _kind == TimerMode.Countdown ? null : ((int)_kind).ToString());
        _host.SetUiPref("timerH", _setH == 0 ? null : _setH.ToString());
        _host.SetUiPref("timerM", _setM == 5 ? null : _setM.ToString());
        _host.SetUiPref("timerS", _setS == 0 ? null : _setS.ToString());
        _host.SetUiPref("timerSound", _soundOn ? null : "0");
        // 收起/展开、窗口开着——文档打开时按这两个把挂钟挂回去（2026-11-16）。
        _host.SetUiPref("timerMinimized", _minimized ? "1" : null);
        _host.SetUiPref("timerCardOpen", _cardOpen ? "1" : null);
        // `timerClockClosed` 不在这里写：它由 SetClockClosed 单独管（打开/选时间清、× 置）。
    }

    internal void LoadPrefs()
    {
        if (int.TryParse(_host.GetUiPref("timerKind"), out int k) && k is >= 0 and <= (int)TimerMode.Clock)
            _kind = (TimerMode)k;
        if (int.TryParse(_host.GetUiPref("timerH"), out int h)) _setH = Math.Clamp(h, 0, 99);
        if (int.TryParse(_host.GetUiPref("timerM"), out int m)) _setM = Math.Clamp(m, 0, 59);
        if (int.TryParse(_host.GetUiPref("timerS"), out int s)) _setS = Math.Clamp(s, 0, 59);
        _soundOn = _host.GetUiPref("timerSound") != "0";
        // 上次收起过？只记在字段里；**窗口不在这里打开**——自动挂回只由文档入口触发。
        _minimized = _host.GetUiPref("timerMinimized") == "1";
        SyncDurationFromSet();
    }

    /// <summary>
    /// 进文档（PDF）模式时把「时间」档挂回来：只在这三件事同时成立时——
    /// ① 当前模式是时间；② 用户没在时间档按过 ×（`timerClockClosed` 未置）；
    /// ③ 上次关窗/退出时窗口是开着的（`timerCardOpen` = 1）。
    /// 恢复的是**上次的收起/展开状态**（收起 = 48 高·按数字算宽 小挂钟）。每次进文档都判断，
    /// 不是"只有第一次"（用户 2026-11-16 定）。
    /// </summary>
    internal void MaybeAutoShowOnDocEntry()
    {
        if (_kind != TimerMode.Clock || ClockClosed) return;
        if (_host.GetUiPref("timerCardOpen") != "1" || _cardOpen) return;
        _cardOpen = true;
        _fullscreen = false;         // 进文档不铺全屏卡片，按收起/展开两种状态来
        _edit = false;
        _restoreArmed = false;
        _pressAtMs = double.NegativeInfinity;
        _shownUnit = long.MinValue;
        // 这里**不调 Classroom.WantPassThrough(true)**：文档模式下"穿透"会让文档页整层让开
        // （Overlay.Content.DrawDocPages 遇 PassThrough 直接 return），挂钟回来了 PDF 却没了。
        // 挂钟自己那块由 OverlayLayerRegistration 的计时层接输入，不依赖穿透。
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
        Console.WriteLine($"计时器：进文档自动挂回「时间」（{(_minimized ? "收起 48 高·按数字算宽" : "展开")}）");
    }

    private void PlayBeep()
    {
        if (!_soundOn) return;
        _beepCount++;
        try { Native.MessageBeep(0x00000040 /*MB_ICONASTERISK*/); } catch { /* 有意忽略：读取失败走默认值（ADR-005 D5） */ }
    }

    /// <summary>每帧推一次（Loop 与 RenderAll 各一处，理由同 StepPptBar）。</summary>
    internal void Step()
    {
        if (_cardOpen)
        {
            // 「时间」档：借这口 250ms 的钟算"到分钟没有"——变了才置脏并记住这一分钟
            // （下一次再等下一个分钟边界；不是 60fps，用户 2026-11-16 定）。
            if (_kind == TimerMode.Clock)
            {
                long minute = ClockMinuteBucket();
                if (minute != _shownUnit) { _shownUnit = minute; _host.RequestFrame(); }
            }
            double now = _host.NowMs;
            for (int i = 0; i < TimerWin.ModeCount; i++)
            {
                var m = (TimerMode)i;
                if (m == TimerMode.Clock) continue;      // 时间档没有运行状态
                var r = GetRun(m);
                if (!r.Active || r.Paused) continue;
                double elapsed = RunElapsed(r, now);
                if (m == TimerMode.Countdown)
                {
                    if (elapsed <= _durationMs)
                    {
                        r.Value = (float)(_durationMs - elapsed);
                        r.Overtime = 0f;
                    }
                    else
                    {
                        r.Value = 0f;
                        r.Overtime = (float)(elapsed - _durationMs);
                        if (!r.Finished)
                        {
                            r.Finished = true;
                            PlayBeep();
                            _host.NotifyUiStateChanged();
                            Console.WriteLine($"计时器：[{TimerWin.ModeName(m)}] 到点（继续显示超时）");
                        }
                    }
                }
                else
                {
                    r.Value = (float)elapsed;
                    r.Overtime = 0f;
                }
                SetRun(m, r);
                if (m == _kind)
                {
                    long unit = DisplayUnit();
                    if (unit != _shownUnit) { _shownUnit = unit; _host.RequestFrame(); }
                    long sec = (long)(now / 1000.0);
                    if (sec != _notifiedSec) { _notifiedSec = sec; _host.NotifyUiStateChanged(); }
                }
            }
        }
        SyncInputWindow();
    }

    // ---- 计时窗指针 ----------------------------------------------------------

    private void OnValueClick()
    {
        if (_kind == TimerMode.Countdown && !_active)
        {
            _edit = !_edit;               // 待机：点数字进/出"改时长"
        }
        else if (_active)
        {
            if (_paused) ResumeFromUi();
            else PauseFromUi();
            // 到点后 ResumeFromUi 会按"从头重开"处理（同旧卡）。
        }
        _host.RequestFrame();
        _host.NotifyUiStateChanged();
    }

    private void OnStartClick()
    {
        if (!_active) { StartFromCurrentSet(); return; }
        if (_paused) { ResumeFromUi(); return; }
        if (_finished) { StartFromCurrentSet(); return; }   // 到点重开
        PauseFromUi();
    }

    /// <summary>返回 true = 这一下归窗口。按下时调用方负责 SetCapture。</summary>
    public bool PointerDown(float x, float y)
    {
        if (!_cardOpen) return false;
        var screen = _host.ScreenRect;
        float dpi = _host.UiUnit;
        var win = TimerWin.WindowRect(screen, dpi, _cx, _cy, _minimized, _fullscreen,
                                      _minimized ? MinWidthNow() : 0f);
        if (!win.Contains(x, y)) return false;

        if (_minimized)
        {
            _grabDX = x - win.MinX;
            _grabDY = y - win.MinY;
            _pressX = x; _pressY = y;
            _pressAtMs = _host.NowMs;
            _dragging = false;
            _restoreArmed = TimerWin.MinimalDigitsRect(win, dpi).Contains(x, y);
            return true;
        }

        float u = TimerWin.Unit(screen, dpi);
        var card = TimerWin.CardRect(win, u, false, _fullscreen);
        float lu = TimerWin.Layout(card, u);

        if (_edit && _kind == TimerMode.Countdown)
        {
            for (int unit = 0; unit < 3; unit++)
                for (int pair = 0; pair < 2; pair++)
                    for (int row = 0; row < 2; row++)
                        if (TimerWin.StepRect(card, lu, unit, pair, row).Contains(x, y))
                        {
                            AdjustSet(unit, (pair == 0 ? +1 : -1) * (row == 0 ? 5 : 1));
                            return true;
                        }
        }

        if (StatsVisible)
        {
            int rows = LapRowsForUi().Count;
            int pages = Math.Max(1, (rows + TimerWin.StatsRowsPerPage - 1) / TimerWin.StatsRowsPerPage);
            if (TimerWin.StatsPrevRect(card, lu).Contains(x, y) && _lapPage > 0)
            { SetLapPage(_lapPage - 1); return true; }
            if (TimerWin.StatsNextRect(card, lu).Contains(x, y) && _lapPage + 1 < pages)
            { SetLapPage(_lapPage + 1); return true; }

            // 统计面板本身不兼任“点数字继续”；要续跑请点底部「继续」。
            if (TimerWin.StatsLeftRect(card, lu).Contains(x, y)
                || TimerWin.StatsTableRect(card, lu).Contains(x, y))
                return true;
        }

        var zone = TimerWin.ZoneAt(card, lu, x, y, _edit,
                                  _kind == TimerMode.Countdown, LapButtonVisible,
                                  _kind == TimerMode.Clock);
        switch (zone)
        {
            case TimerZone.Close: StopFromUi(); return true;
            case TimerZone.Minimize:
                _minimized = true;
                _fullscreen = false;
                _edit = false;
                SavePrefs();
                _host.RequestFrame(); _host.NotifyUiStateChanged();
                return true;
            case TimerZone.Fullscreen:
                _fullscreen = !_fullscreen;
                _edit = false;
                _host.RequestFrame(); _host.NotifyUiStateChanged();
                return true;
            case TimerZone.Tab0: case TimerZone.Tab1: case TimerZone.Tab2: case TimerZone.Tab3:
                SwitchMode((TimerMode)(zone - TimerZone.Tab0));
                return true;
            case TimerZone.Ok:
                _edit = false;
                _host.RequestFrame(); _host.NotifyUiStateChanged();
                return true;
            case TimerZone.Value: OnValueClick(); return true;
            case TimerZone.Start: OnStartClick(); return true;
            case TimerZone.Lap: MarkLapFromUi(); return true;
            case TimerZone.Reset: ResetFromUi(); return true;
        }

        // Body：记按下（双击 = 全屏开关；拖动在 Move 里按"非全屏 + 真的按着"放行）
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
        // **只有"真的按着"才进入拖动**（`Capturing` 由引擎在按下那一刻立起、抬指清掉）。
        if (Capturing && !_fullscreen)
        {
            if (_pressAtMs >= 0 && !_dragging)
            {
                float lim = 4f * _host.UiUnit;
                if (MathF.Abs(x - _pressX) > lim || MathF.Abs(y - _pressY) > lim)
                {
                    _dragging = true;
                    _restoreArmed = false;      // 从数字上拖走 = 改变主意，不还原
                }
            }
            if (_dragging)
            {
                var screen = _host.ScreenRect;
                float dpi = _host.UiUnit;
                var win = TimerWin.WindowRect(screen, dpi, _cx, _cy, _minimized, _fullscreen,
                                              _minimized ? MinWidthNow() : 0f);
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
        if (_restoreArmed)
        {
            _restoreArmed = false;
            _pressAtMs = double.NegativeInfinity;
            _minimized = false;                 // 点一下整框还原（InkClass 同款）
            SavePrefs();
            _host.RequestFrame();
            _host.NotifyUiStateChanged();
            return;
        }
        if (_pressAtMs >= 0)
        {
            _pressAtMs = double.NegativeInfinity;
            if (!_minimized)
            {
                // 双击空白 = 全屏开关（用户 2026-10-02：全屏加个"点哪里"的入口）
                double t = _host.NowMs;
                float tol = 12f * _host.UiUnit;
                if (t - _lastBodyClickMs < 350
                    && MathF.Abs(x - _lastBodyClickX) < tol
                    && MathF.Abs(y - _lastBodyClickY) < tol)
                {
                    _lastBodyClickMs = double.NegativeInfinity;
                    _fullscreen = !_fullscreen;
                    _host.NotifyUiStateChanged();
                    Console.WriteLine(_fullscreen ? "计时器：全屏" : "计时器：退出全屏");
                }
                else
                {
                    _lastBodyClickMs = t;
                    _lastBodyClickX = x;
                    _lastBodyClickY = y;
                }
            }
            _host.RequestFrame();
        }
    }

    private void LoadPosIfNeeded()
    {
        if (_posLoaded) return;
        _posLoaded = true;
        var p = _host.GetUiPref("timerPos");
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
        _host.SetUiPref("timerPos", $"{(_cx - screen.MinX) / _host.DpiScale:F0},"
                            + $"{(_cy - screen.MinY) / _host.DpiScale:F0}");
    }

    // ---- 计时窗接输入小窗（穿透时）------------------------------------------

    public CardInputWindow Input { get; } = new("InkTeachTimerInput", "计时器");
    internal bool InputWindowShown => Input.Shown;
    internal void InputWindowRect(out RectF rect) => rect = Input.Rect;

    private void SyncInputWindow()
    {
        if (!_cardOpen || !_host.PassThrough) { Input.Hide(); return; }
        if (_host.EnsureCardInputWindow(Input)) Input.ShowAt(CardRect());
    }

    // ---- 自检钩子（开发期用）------------------------------------------------

    internal void TickForTest() => Step();
    internal void PointerDownForTest(float x, float y) => PointerDown(x, y);
    internal void PointerMoveForTest(float x, float y) => PointerMove(x, y);
    internal void PointerUpForTest(float x, float y) => PointerUp(x, y);
    internal void OpenForTest() => OpenFromUi();
    internal int BeepCountForTest => _beepCount;
    internal float OvertimeForTest => _overtimeMs;

    /// <summary>模拟一次重启：计时窗状态全清，只按偏好表读回来（验证 timerKind / 收起 / 关过 落盘）。</summary>
    internal void ReloadPrefsForTest()
    {
        _cardOpen = false;
        _minimized = false;
        _fullscreen = false;
        _edit = false;
        _active = false;
        _paused = false;
        _finished = false;
        _accumMs = 0;
        for (int i = 0; i < TimerWin.ModeCount; i++) _runs[i] = default;
        _kind = TimerMode.Countdown;
        _shownUnit = long.MinValue;
        LoadPrefs();
    }
}

public partial class InkEngine : IClassroomHost
{
    internal readonly ClassroomTools Classroom;
    internal TimerCard Timer => Classroom.Timer;
    internal RollCard Roll => Classroom.Roll;

    bool IClassroomHost.PassThrough => PassThrough;
    bool IClassroomHost.InDocument => DocView.IsOpen && !PptMode;
    float IClassroomHost.DpiScale => DpiScale;
    string IClassroomHost.GetUiPref(string key) => GetUiPref(key);
    void IClassroomHost.SetUiPref(string key, string value) => SetUiPref(key, value);
    void IClassroomHost.NotifyUiStateChanged() => NotifyUiStateChanged();
    void IClassroomHost.SetPassThroughFromUi(bool on, bool force) => SetPassThroughFromUi(on, force: force);
    bool IClassroomHost.EnsureCardInputWindow(CardInputWindow input) => EnsureCardInputWindow(input);

    // ---- 两张课堂卡片共用的接输入小窗 ----------------------------------------

    /// <summary>建窗要用引擎的窗口类和实例句柄，所以留在引擎侧。</summary>
    private bool EnsureCardInputWindow(CardInputWindow input)
    {
        if (input.Hwnd != IntPtr.Zero) return true;
        long exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW
                     | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED;
        var hwnd = Native.CreateWindowEx(exStyle, _className, input.Title,
            0x80000000L /*WS_POPUP*/, 0, 0, 1, 1,
            IntPtr.Zero, IntPtr.Zero, _hInstance, IntPtr.Zero);
        if (hwnd == IntPtr.Zero)
        {
            Console.WriteLine(input.Label + "接输入小窗创建失败: "
                              + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
            return false;
        }
        Native.SetLayeredWindowAttributes(hwnd, 0, 1, Native.LWA_ALPHA);
        Native.DisableSystemPressAndHold(hwnd);
        input.Hwnd = hwnd;
        return true;
    }

    /// <summary>计时 / 点名两块小窗的消息处理：只差“这一下交给哪张卡片”。</summary>
    private IntPtr CardInputWndProc(IClassroomCard card, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        void SetPointerCanvas(float sx, float sy)
        {
            float cx = sx, cy = sy;
            ScreenToCanvas(ref cx, ref cy);
            PointerX = cx; PointerY = cy; PointerInside = true;
        }
        switch (msg)
        {
            case Native.WM_NCHITTEST: _cntNcHitTest++; _cntNcHitClient++; return new IntPtr(Native.HTCLIENT);
            case Native.WM_MOUSEACTIVATE: return new IntPtr(Native.MA_NOACTIVATE);
            case Native.WM_SETCURSOR: ApplyCursor(force: true); return new IntPtr(1);
            case Native.WM_ERASEBKGND: return new IntPtr(1);
            case Native.WM_PAINT:
                Native.BeginPaint(hWnd, out var ps); Native.EndPaint(hWnd, ref ps); return IntPtr.Zero;
            case Native.WM_POINTERDOWN:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (!ReadPointer(id, out float sx, out float sy, out _, out _, out uint ptype)) return IntPtr.Zero;
                StampInput(); _cntDown++; LastPointerType = ptype;
                SetPointerCanvas(sx, sy);
                if (card.PointerDown(sx, sy))
                {
                    _drawing = false;
                    card.Capturing = true;
                    Native.SetCapture(hWnd);
                }
                _dirty = true; ApplyCursor();
                return IntPtr.Zero;
            }
            case Native.WM_POINTERUPDATE:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (!ReadPointer(id, out float sx, out float sy, out _, out _, out uint ptype)) return IntPtr.Zero;
                StampInput(); _cntMove++; LastPointerType = ptype;
                SetPointerCanvas(sx, sy);
                card.PointerMove(sx, sy);
                _dirty = true; ApplyCursor();
                return IntPtr.Zero;
            }
            case Native.WM_POINTERUP:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (ReadPointer(id, out float sx, out float sy, out _, out _, out _))
                {
                    StampInput(); _cntUp++;
                    SetPointerCanvas(sx, sy);
                    if (card.Capturing) { card.Capturing = false; card.PointerUp(sx, sy); }
                }
                Native.ReleaseCapture();
                _drawing = false; _dirty = true; ApplyCursor();
                return IntPtr.Zero;
            }
            case Native.WM_POINTERCAPTURECHANGED:
                _cntCaptureLost++;
                card.CancelPress();
                _dirty = true;
                return IntPtr.Zero;
            default: return IntPtr.Zero;
        }
    }
}
