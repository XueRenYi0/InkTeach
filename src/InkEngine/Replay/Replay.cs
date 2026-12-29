using Vortice.Mathematics;

namespace InkEngine;

/// <summary>回放控制条上点到了哪一块。</summary>
internal enum ReplayBarZone
{
    None = 0,
    PlayPause,
    SpeedHalf,      // 0.5×
    Speed1,
    Speed2,
    Speed4,
    Progress,
    Close,
}

/// <summary>
/// 墨迹回放的控制条几何（照 `PptBar` 的写法：**这个类只有几何**，
/// 状态在 <see cref="ReplaySession"/>，绘制在 `Overlay`）。
///
/// 布局：`[▶/⏸] [0.5×][1×][2×][4×] [━━●━━] 已播/总长 [✕]`
///
/// **默认贴屏幕底部居中**：播放器的按钮就该在手边——学校大屏上个子低的老师
/// 够不到屏幕顶部（用户 2026-10-01 提的）。主条默认也贴底部居中，所以引擎侧
/// （<c>ReplaySession.BarRect</c>）会在"两者真叠上"的时候把整条**抬到主条上方**：
/// 主条在回放期间不会动（点它 = 退出回放），所以这个避让是稳定的。
/// 尺度与命中都乘 DPI（物理像素）——和 PPT 条、选中操作条同一套规矩。
/// </summary>
internal static class ReplayBar
{
    public const float BarH = 44f;
    public const float Pad = 8f;
    public const float Gap = 6f;
    public const float PlayW = 44f;
    public const float SpeedW = 50f;
    public const float TimeW = 132f;       // "02:14 / 05:41" 放得下
    public const float CloseW = 40f;
    public const float BottomMargin = 20f;    // 离屏幕下边

    public static float BarW(in RectF screen, float dpi)
    {
        float w = (screen.MaxX - screen.MinX) * 0.58f;
        return Math.Clamp(w, 520f * dpi, 760f * dpi);
    }

    /// <summary>控制条矩形（物理像素）。x 居中、贴屏幕**下边**（避让主条由引擎那一层做）。</summary>
    public static RectF RectAt(in RectF screen, float dpi)
    {
        float w = BarW(screen, dpi);
        float maxW = MathF.Max(240f * dpi, (screen.MaxX - screen.MinX) - 16f * dpi);
        w = MathF.Min(w, maxW);
        float h = BarH * dpi;
        float x = (screen.MinX + screen.MaxX) * 0.5f - w * 0.5f;
        float y = screen.MaxY - BottomMargin * dpi - h;
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    /// <summary>进度轨道（含滑钮能走到的那一段），物理像素。</summary>
    public static RectF ProgressTrack(in RectF bar, float dpi)
    {
        float left = bar.MinX + Pad * dpi + PlayW * dpi + Gap * dpi + 4f * (SpeedW + Gap) * dpi;
        float right = bar.MaxX - Pad * dpi - CloseW * dpi - Gap * dpi - TimeW * dpi - Gap * dpi;
        float cy = (bar.MinY + bar.MaxY) * 0.5f;
        float half = 4f * dpi;                    // 轨道半高
        return new RectF { MinX = left, MinY = cy - half, MaxX = right, MaxY = cy + half };
    }

    /// <summary>某一块的矩形（画与命中同源：绘制、悬停、点击都问它）。</summary>
    public static RectF ZoneRect(in RectF bar, ReplayBarZone zone, float dpi)
    {
        float top = bar.MinY, bottom = bar.MaxY;      // 先把值拿出来：in 参数不能进本地函数
        if (zone == ReplayBarZone.PlayPause)
            return new RectF { MinX = bar.MinX + Pad * dpi, MinY = top,
                               MaxX = bar.MinX + (Pad + PlayW) * dpi, MaxY = bottom };
        if (zone == ReplayBarZone.Close)
            return new RectF { MinX = bar.MaxX - (Pad + CloseW) * dpi, MinY = top,
                               MaxX = bar.MaxX - Pad * dpi, MaxY = bottom };
        float p = bar.MinX + (Pad + PlayW + Gap) * dpi;
        for (int i = 0; i < 4; i++)
        {
            if ((ReplayBarZone)(ReplayBarZone.SpeedHalf + i) == zone)
                return new RectF { MinX = p, MinY = top, MaxX = p + SpeedW * dpi, MaxY = bottom };
            p += (SpeedW + Gap) * dpi;
        }
        // 其余都算进度区（和 ZoneAt 一致）
        var t = ProgressTrack(bar, dpi);
        return new RectF { MinX = t.MinX, MinY = top,
                           MaxX = bar.MaxX - (Pad + CloseW + Gap + TimeW + Gap) * dpi, MaxY = bottom };
    }

    public static ReplayBarZone ZoneAt(in RectF bar, float x, float y, float dpi)
    {
        if (!bar.Contains(x, y)) return ReplayBarZone.None;
        float p = bar.MinX + Pad * dpi;
        if (x < p + PlayW * dpi) return ReplayBarZone.PlayPause;
        p += PlayW * dpi + Gap * dpi;
        for (int i = 0; i < 4; i++)
        {
            if (x < p + SpeedW * dpi) return (ReplayBarZone)(ReplayBarZone.SpeedHalf + i);
            p += SpeedW * dpi + Gap * dpi;
        }
        float right = bar.MaxX - Pad * dpi - CloseW * dpi;
        if (x >= right) return ReplayBarZone.Close;
        // 时间文字那一块不响应（它和进度条同属"读"的区域）
        return ReplayBarZone.Progress;
    }

    /// <summary>进度条上的 x → 0..1。</summary>
    public static float Progress01(in RectF bar, float x, float dpi)
    {
        var t = ProgressTrack(bar, dpi);
        if (t.MaxX <= t.MinX) return 0f;
        return Math.Clamp((x - t.MinX) / (t.MaxX - t.MinX), 0f, 1f);
    }

    public static float SpeedOfZone(ReplayBarZone z) => z switch
    {
        ReplayBarZone.SpeedHalf => 0.5f,
        ReplayBarZone.Speed2 => 2f,
        ReplayBarZone.Speed4 => 4f,
        _ => 1f,
    };

    public static ReplayBarZone ZoneOfSpeed(float speed) => speed switch
    {
        < 0.75f => ReplayBarZone.SpeedHalf,
        < 1.5f => ReplayBarZone.Speed1,
        < 3f => ReplayBarZone.Speed2,
        _ => ReplayBarZone.Speed4,
    };

    public static string SpeedName(float speed) => speed switch
    {
        < 0.75f => "0.5×",
        < 1.5f => "1×",
        < 3f => "2×",
        _ => "4×",
    };

    /// <summary>"02:14" 这种读数（毫秒 → mm:ss；超过一小时给 h:mm:ss）。</summary>
    public static string TimeText(float ms)
    {
        if (ms < 0f) ms = 0f;
        int total = (int)(ms / 1000f + 0.5f);
        int h = total / 3600, m = total % 3600 / 60, s = total % 60;
        return h > 0 ? $"{h}:{m:D2}:{s:D2}" : $"{m:D2}:{s:D2}";
    }
}

/// <summary>
/// **回放时间轴**（纯数据：每条笔画的起点与时长，毫秒）。不碰渲染、不碰窗口，
/// 自检可以直接钉它。
///
/// 生成口径（用户 2026-10-01 拍板，见 计划 6.4.3）：
///   · 主顺序 = **文档顺序**（跨会话存档的时间戳可能不单调，顺序不能靠时间戳排）；
///   · 每条时长 = `clamp(末点T − 首点T, 120ms, 20s)`——**按当时速度**（这一条是回放的本意）；
///   · 笔间停顿 = `clamp(下条首点T − 本笔末点T, 0, 700ms)`：写一个字、想一会儿再写下
///     一个，**那口"想事情的气"压成一个节拍**（700ms），而不是原样播 2 秒空等
///     （2026-10-01 用户实测："字与字之间等太久，播放不用等那么长时间"）；
///     同字内笔画间的小间隔（几十到几百毫秒）原样保留，书写节奏不变。时间戳往回跳
///     （跨会话）退化成一个 120ms 的短拍；
///   · 单点笔迹（点一下）也给 120ms 的最小可播时长；
///   · **第一笔从 0ms 开始**（没有前置等待）。
/// </summary>
internal sealed class ReplayTimeline
{
    public const float MinDurMs = 120f;        // 单点/极短笔迹的最小可播时长
    public const float MaxDurMs = 20000f;
    /// <summary>笔间停顿的上限 = **一个节拍**：超过它的"想事情的气"一律压到这么多。
    /// 700 是照"说一句话的停顿"取的（≈0.7 秒）；要更快/更慢只改这一个数。</summary>
    public const float MaxGapMs = 700f;
    public const float FallbackGapMs = 120f;   // 时间戳非单调时的"短拍"

    public readonly float[] Start;
    public readonly float[] Duration;
    public readonly float Total;

    private ReplayTimeline(float[] start, float[] dur, float total)
    {
        Start = start;
        Duration = dur;
        Total = total;
    }

    public static ReplayTimeline Build(IReadOnlyList<Stroke> strokes)
    {
        int n = strokes.Count;
        var start = new float[n];
        var dur = new float[n];
        float cursor = 0f;
        float prevEndT = 0f;
        for (int i = 0; i < n; i++)
        {
            var s = strokes[i];
            float t0 = s.Points.Count > 0 ? (float)s.Points[0].T : 0f;
            float t1 = s.Points.Count > 0 ? (float)s.Points[^1].T : t0;
            float d = Math.Clamp(t1 - t0, MinDurMs, MaxDurMs);
            if (i > 0)
            {
                float delta = t0 - prevEndT;
                cursor += delta < 0f ? FallbackGapMs : Math.Clamp(delta, 0f, MaxGapMs);
            }
            start[i] = cursor;
            dur[i] = d;
            cursor += d;
            prevEndT = t1;
        }
        return new ReplayTimeline(start, dur, cursor);
    }

    /// <summary>t 时刻"完全出完"的条数。</summary>
    public int DoneCount(float t)
    {
        int n = Start.Length, done = 0;
        while (done < n && Start[done] + Duration[done] <= t) done++;
        return done;
    }

    /// <summary>
    /// t 时刻"正在长"的那一条：返回下标；<paramref name="param"/> = 它长了多少（0..1）。
    /// 没有正在长的（还没开始 / 全部出完）时返回 -1。
    /// </summary>
    public int Current(float t, out float param)
    {
        int i = DoneCount(t);
        param = 0f;
        if (i >= Start.Length) return -1;
        if (t < Start[i]) return -1;
        float d = MathF.Max(1f, Duration[i]);
        param = Math.Clamp((t - Start[i]) / d, 0f, 1f);
        return i;
    }

    /// <summary>
    /// 位置公式（纯函数）：锚点 ＋ 过了多少真实时间 × 倍速。
    /// 单独抽出来是为了让自检**不依赖墙上时钟**也能钉"2× 走两倍"。
    /// </summary>
    public static float PositionAt(float anchorPos, double anchorClockMs, double nowMs, float speed)
        => anchorPos + (float)((nowMs - anchorClockMs) * speed);
}

/// <summary>引擎这一侧：开始回放前收掉会打架的东西，以及借给 <see cref="ReplaySession"/> 的几样东西。</summary>
public partial class InkEngine : IReplayHost
{
    internal readonly ReplaySession Replay;

    /// <summary>内容层该渲染哪份文档：回放中是影子文档，平时就是真文档。</summary>
    internal InkDocument RenderDoc => Replay.ShadowDoc ?? Doc;

    /// <summary>
    /// 开始回放（白板 = 当前一屏；放映中 = 当前这一页）。没有可回放的笔迹就什么都不做。
    /// 会**顺手关掉穿透**（不然控制条点不到；和“换工具自动关穿透”同一条先例）。
    /// </summary>
    /// <returns>现在是不是在回放。</returns>
    internal bool StartReplay()
    {
        if (Replay.Active) return true;
        if (CaptureActive) return false;                 // 截图取景中不许开

        // 放映中：PPT 条的菜单 / 页号面板先收掉，免得它们飘在回放上面
        //（两条互不挡：回放控制条在底部居中、PPT 条在左下）。
        if (PptMode)
        {
            PptMenuOpen = false;
            PptPagePanelOpen = false;
            PptClearConfirm = false;
        }

        var vp = ViewportCanvas;
        var strokes = Doc.Strokes.Where(s => s.PaddedBounds.Intersects(vp)).ToList();
        if (strokes.Count == 0)
        {
            Console.WriteLine("[回放] 这一屏没有可回放的墨迹");
            return false;
        }

        // 回放是"看"的模式：会打架的东西先收掉（都走现成的安全路径）
        if (FreezeOn) ExitFreeze();              // 进入回放自动解锁笔迹
        if (PassThrough) SetPassThroughFromUi(false);
        if (LibraryPanelOpen) CloseLibraryPanel();
        if (RadialPaletteActive) CancelRadialPalette("回放");
        Doc.Selected.Clear();

        Replay.Begin(strokes);
        Console.WriteLine($"[回放] 开始：{(PptMode ? "当前页" : "当前一屏")} {strokes.Count} 条，"
                          + $"总长 {ReplayBar.TimeText(Replay.TotalMs)}");
        return true;
    }

    double IOverlayHost.NowMs => NowMs;
    float IOverlayHost.UiUnit => UiUnit;
    RectF IOverlayHost.ScreenRect => ScreenRectPhysical();
    RectF IReplayHost.UiRect => UiRectPhysical();
    void IReplayHost.RebuildContent() { foreach (var w in _windows) w.ForceContentRebuild(); }
    void IOverlayHost.RequestFrame() => _dirty = true;
    void IReplayHost.ReplayChanged() { _dirty = true; NotifyUiStateChanged(); }
    void IReplayHost.ReplayModeChanged() => SyncModeHotkeys();
}
