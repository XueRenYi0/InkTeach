using InkEngine;

namespace InkTeach;

/// <summary>
/// 覆盖窗口的坐标换算（OverlayCoords）：**副屏原点**下的画布 / 屏幕 / 窗口三套坐标。
///
/// 为什么要单测（2026-11-16 残影评审 P0-2）：本机只有一块屏，主屏原点恒为 (0,0)，
/// 屏幕坐标和窗口坐标混着用也全部抵消；副屏（扩展模式投影仪，OriginX = 1920）上界面
/// "只画不擦"、内容层贴不上。这里不起窗口、不碰 GPU，把 OriginX = 1920 下的换算钉住。
/// </summary>
internal static class UnitTestsOverlay
{
    private const int W = 1920, H = 1080, OX = 1920, OY = 0;

    private static void RectNear(RectF expected, RectF actual, string what)
    {
        Check.Near(expected.MinX, actual.MinX, 0.001f, file: what + ".MinX");
        Check.Near(expected.MinY, actual.MinY, 0.001f, file: what + ".MinY");
        Check.Near(expected.MaxX, actual.MaxX, 0.001f, file: what + ".MaxX");
        Check.Near(expected.MaxY, actual.MaxY, 0.001f, file: what + ".MaxY");
    }

    private static RectF R(float l, float t, float r, float b) => new() { MinX = l, MinY = t, MaxX = r, MaxY = b };

    [UnitTest]
    internal static void OverlayCoords_SecondaryScreen_CanvasWindow_RoundTrip()
    {
        // 相机 0：副屏左缘（画布 x = 1920）就是窗口 x = 0
        Check.Near(0f, OverlayCoords.CanvasToWindow(1920f, 1f, 0f, OX), file: "canvas→window 左缘");
        Check.Near(1920f, OverlayCoords.CanvasToWindow(3840f, 1f, 0f, OX), file: "canvas→window 右缘");
        Check.Near(1920f, OverlayCoords.WindowToCanvas(0f, 1f, 0f, OX), file: "window→canvas 左缘");

        // 缩放 + 平移：往返一致
        foreach (float c in new[] { -500f, 0f, 1920f, 2500.5f, 9999f })
        {
            float w = OverlayCoords.CanvasToWindow(c, 1.25f, -100f, OX);
            Check.Near(c * 1.25f - 100f - OX, w, 0.001f, file: "canvas→window 公式");
            Check.Near(c, OverlayCoords.WindowToCanvas(w, 1.25f, -100f, OX), 0.001f, file: "往返");
        }
    }

    [UnitTest]
    internal static void OverlayCoords_SecondaryScreen_VisibleCanvas_NoDoubleOrigin()
    {
        // 以前把 OriginX 当窗口坐标喂进"窗口 → 画布"，原点被加两次：可见区会是 [3840, 5760]
        RectNear(R(1920, 0, 3840, 1080),
                 OverlayCoords.VisibleCanvas(W, H, OX, OY, 1f, 0f, 0f), "副屏相机 0");
        RectNear(R(2020, 1800, 3940, 2880),
                 OverlayCoords.VisibleCanvas(W, H, OX, OY, 1f, -100f, -1800f), "副屏滚动后");
        RectNear(R(960, 0, 1920, 540),
                 OverlayCoords.VisibleCanvas(W, H, OX, OY, 2f, 0f, 0f), "副屏放大 2×");
        // 主屏（原点 0）不受影响
        RectNear(R(0, 0, 1920, 1080),
                 OverlayCoords.VisibleCanvas(W, H, 0, 0, 1f, 0f, 0f), "主屏");
    }

    [UnitTest]
    internal static void OverlayCoords_SecondaryScreen_Clip_And_ScreenToWindow()
    {
        // 界面矩形是屏幕坐标：副屏上 (2000..2500) → 窗口 (80..580)，再裁剪不变
        var ui = OverlayCoords.ScreenToWindow(R(2000, 900, 2500, 1000), OX, OY);
        RectNear(R(80, 900, 580, 1000), ui, "界面 屏幕→窗口");
        RectNear(ui, OverlayCoords.ClipToWindow(ui, W, H), "界面裁剪");
        // 没换算的屏幕坐标会被判"越出窗口"（Present 里的 Trace 校验靠它）
        Check.True(!OverlayCoords.InsideWindow(R(2000, 900, 2500, 1000), W, H), "屏幕坐标应判越界");
        Check.True(OverlayCoords.InsideWindow(ui, W, H), "窗口坐标应判在窗内");

        // 画布矩形跨副屏左缘：画布 (1900..1950) → 窗口 (-20..30) → 裁成 (0..30)
        var cw = R(OverlayCoords.CanvasToWindow(1900f, 1f, 0f, OX), 100f,
                   OverlayCoords.CanvasToWindow(1950f, 1f, 0f, OX), 200f);
        RectNear(R(0, 100, 30, 200), OverlayCoords.ClipToWindow(cw, W, H), "画布矩形跨左缘");

        // 整个落在主屏那边的画布矩形：副屏窗口里是空的
        var off = R(OverlayCoords.CanvasToWindow(100f, 1f, 0f, OX), 0f,
                    OverlayCoords.CanvasToWindow(500f, 1f, 0f, OX), 50f);
        Check.True(OverlayCoords.ClipToWindow(off, W, H).IsEmpty, "主屏那边的矩形在副屏应裁空");

        // 整屏矩形 = (0,0)..(W,H)，裁剪后不变；超出部分被夹掉
        RectNear(R(0, 0, W, H), OverlayCoords.ClipToWindow(OverlayCoords.FullWindow(W, H), W, H), "整屏");
        RectNear(R(0, 5, 100, H), OverlayCoords.ClipToWindow(R(-10, 5, 100, 2000), W, H), "越界夹取");
        Check.True(OverlayCoords.ScreenToWindow(RectF.Empty, OX, OY).IsEmpty, "空矩形换算后仍为空");
    }

    [UnitTest]
    internal static void WindowZOrderPolicy_BoardPdfFollowPref_DesktopPptTopmost()
    {
        // 桌面批注：必须置顶（点 PPT 翻页不能被幻灯片盖住）
        Check.True(WindowZOrderPolicy.ShouldUseTopmost(false, false, false, false, false), "桌面批注应置顶");
        Check.True(WindowZOrderPolicy.ShouldUseTopmost(false, false, false, true, true), "桌面批注置顶与偏好无关");
        // PPT 放映（非白板）：必须置顶
        Check.True(WindowZOrderPolicy.ShouldUseTopmost(false, false, false, true, false), "PPT 放映应置顶");
        // 白板 / PDF / 展台：跟着「白板/PDF 窗口置顶」偏好走。
        // 偏好本身默认开（2026-12-20，任务栏有时盖在白板上）——这里只验"传进来什么就按什么走"；
        // 默认值由 UiProfilePreferences / 引擎启动读值那两处卡（--unittest UiProfile、--topmosttest）。
        Check.True(WindowZOrderPolicy.ShouldUseTopmost(true, false, false, false, true), "白板：偏好开 = 置顶");
        Check.True(WindowZOrderPolicy.ShouldUseTopmost(false, true, false, false, true), "PDF：偏好开 = 置顶");
        Check.True(WindowZOrderPolicy.ShouldUseTopmost(false, false, true, false, true), "展台：偏好开 = 置顶");
        Check.True(!WindowZOrderPolicy.ShouldUseTopmost(true, false, false, false, false), "白板：偏好关 = 普通窗口层");
        Check.True(!WindowZOrderPolicy.ShouldUseTopmost(false, true, false, false, false), "PDF：偏好关 = 普通窗口层");
        Check.True(!WindowZOrderPolicy.ShouldUseTopmost(false, false, true, false, false), "展台：偏好关 = 普通窗口层");

        // 方案 A：白板 / PDF / 展台且关闭「窗口置顶」时切标准全屏应用窗；桌面 / PPT / 置顶保持 TOOLWINDOW
        Check.True(!WindowZOrderPolicy.ShouldUseFullscreenAppWindow(false, false, false, false, false), "桌面不用全屏应用窗");
        Check.True(!WindowZOrderPolicy.ShouldUseFullscreenAppWindow(false, false, false, true, false), "PPT 不用全屏应用窗");
        Check.True(!WindowZOrderPolicy.ShouldUseFullscreenAppWindow(true, false, false, false, true), "白板置顶不用全屏应用窗");
        Check.True(WindowZOrderPolicy.ShouldUseFullscreenAppWindow(true, false, false, false, false), "白板关置顶 = 全屏应用窗");
        Check.True(WindowZOrderPolicy.ShouldUseFullscreenAppWindow(false, true, false, false, false), "PDF 关置顶 = 全屏应用窗");
        Check.True(WindowZOrderPolicy.ShouldUseFullscreenAppWindow(false, false, true, false, false), "展台关置顶 = 全屏应用窗");
        Check.True(!WindowZOrderPolicy.ShouldUseFullscreenAppWindow(false, true, false, false, true), "PDF 置顶不用全屏应用窗");
        Check.True(!WindowZOrderPolicy.ShouldUseFullscreenAppWindow(false, false, true, false, true), "展台置顶不用全屏应用窗");

        // PPT / WPS 放映窗类名绝不可礼让
        Check.True(WindowZOrderPolicy.IsSlideshowWindowClass("screenClass"), "screenClass 是放映窗");
        Check.True(WindowZOrderPolicy.IsSlideshowWindowClass("PP10FrameClass"), "PP10FrameClass 是放映窗");
        Check.True(WindowZOrderPolicy.IsSlideshowWindowClass("WPP123"), "WPP 开头是 WPS 放映窗");
        Check.True(WindowZOrderPolicy.IsSlideshowWindowClass("KWPP123"), "KWPP 开头是 WPS 放映窗");
        Check.True(!WindowZOrderPolicy.IsSlideshowWindowClass("Chrome_WidgetWin_1"), "普通窗口不是放映窗");
        Check.True(!WindowZOrderPolicy.IsSlideshowWindowClass("TXGuiFoundation"), "腾讯会议窗不是放映窗");
        Check.True(!WindowZOrderPolicy.IsSlideshowWindowClass(null), "空类名安全");

        // 任务栏壳层 / 穿透浮层不得当外部置顶锚点，也不对它们让路
        Check.True(WindowZOrderPolicy.IsSystemShellTopmostClass("Shell_TrayWnd"), "主任务栏");
        Check.True(WindowZOrderPolicy.IsSystemShellTopmostClass("Shell_SecondaryTrayWnd"), "副屏任务栏");
        Check.True(WindowZOrderPolicy.ShouldSkipExternalTopmostAnchor("Shell_TrayWnd", 0x8), "跳过任务栏锚点");
        Check.True(WindowZOrderPolicy.ShouldSkipExternalTopmostAnchor("NVIDIA", 0x28), "跳过 WS_EX_TRANSPARENT 穿透浮层");
        Check.True(!WindowZOrderPolicy.ShouldSkipExternalTopmostAnchor("TXGuiFoundation", 0x8), "腾讯会议窗可作锚点");

        // 放映窗识别：Qt 无 WPP 类名 / 标题含放映 / 非 PPT 进程不算
        Check.True(WindowZOrderPolicy.IsSlideshowWindow(
            "Qt5152QWindowIcon", "", isPptProcess: true, isFullscreen: true), "WPS Qt 全屏放映窗");
        Check.True(WindowZOrderPolicy.IsSlideshowWindow(
            "Qt5QWindow", "演示 - 幻灯片放映", isPptProcess: true, isFullscreen: false), "标题含放映字样");
        Check.True(!WindowZOrderPolicy.IsSlideshowWindow(
            "Qt5QWindow", "演示", isPptProcess: false, isFullscreen: true), "非 PPT 进程全屏窗不算");

        // 白板/PDF/展台且开启置顶 = 严格置顶，不向外部置顶窗让路、不用外部锚点降层。
        Check.True(WindowZOrderPolicy.ShouldEnforceStrictTopmost(true, false, false, true), "白板+置顶=严格置顶");
        Check.True(WindowZOrderPolicy.ShouldEnforceStrictTopmost(false, true, false, true), "PDF+置顶=严格置顶");
        Check.True(WindowZOrderPolicy.ShouldEnforceStrictTopmost(false, false, true, true), "展台+置顶=严格置顶");
        Check.True(!WindowZOrderPolicy.ShouldEnforceStrictTopmost(true, false, false, false), "白板+关置顶不严格");
        Check.True(!WindowZOrderPolicy.ShouldEnforceStrictTopmost(false, true, false, false), "PDF+关置顶不严格");
        Check.True(!WindowZOrderPolicy.ShouldEnforceStrictTopmost(false, false, true, false), "展台+关置顶不严格");
        Check.True(!WindowZOrderPolicy.ShouldEnforceStrictTopmost(false, false, false, true), "桌面不严格置顶");
        Check.True(!WindowZOrderPolicy.ShouldEnforceStrictTopmost(false, false, false, false), "桌面+关置顶不严格");

        // 最终策略：只有「未开启置顶的标准全屏应用窗且非穿透」才向 Shell 登记全屏属性（NonRudeHWND=1）。
        // 开启置顶全程稳坐 HWND_TOPMOST，桌面 / PPT / 白板 / PDF / 展台（无论穿透开或关）都不调用
        // MarkFullscreenWindow；未开启置顶时白板 / PDF / 展台非穿透才由标准全屏应用窗登记。
        foreach (bool passThrough in new[] { false, true })
        {
            Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, false, false, false, true, passThrough),
                $"置顶开：桌面（穿透={passThrough}）不标记全屏");
            Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, false, false, true, true, passThrough),
                $"置顶开：PPT（穿透={passThrough}）不标记全屏");
            Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(true, false, false, false, true, passThrough),
                $"置顶开：白板（穿透={passThrough}）不标记全屏");
            Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, true, false, false, true, passThrough),
                $"置顶开：PDF（穿透={passThrough}）不标记全屏");
            Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, false, true, false, true, passThrough),
                $"置顶开：展台（穿透={passThrough}）不标记全屏");

            Check.True(!WindowZOrderPolicy.ShouldHideUiInputWindow(true, passThrough),
                $"置顶开：不隐藏接输入小窗（穿透={passThrough}）");
        }

        Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, false, false, false, false, false), "关置顶：桌面非穿透不标记全屏");
        Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, false, false, true, false, false), "关置顶：PPT 非穿透不标记全屏");
        Check.True(WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(true, false, false, false, false, false), "关置顶：白板非穿透标记全屏");
        Check.True(WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, true, false, false, false, false), "关置顶：PDF 非穿透标记全屏");
        Check.True(WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, false, true, false, false, false), "关置顶：展台非穿透标记全屏");
        Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(true, false, false, false, false, true), "关置顶：白板穿透不标记全屏");
        Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, true, false, false, false, true), "关置顶：PDF 穿透不标记全屏");
        Check.True(!WindowZOrderPolicy.ShouldMarkTaskbarFullscreen(false, false, true, false, false, true), "关置顶：展台穿透不标记全屏");

        Check.True(WindowZOrderPolicy.ShouldHideUiInputWindow(false, false), "关置顶：非穿透隐藏接输入小窗");
        Check.True(!WindowZOrderPolicy.ShouldHideUiInputWindow(false, true), "关置顶：穿透不隐藏接输入小窗");
        Check.True(!WindowZOrderPolicy.ShouldHideUiInputWindow(true, false), "置顶开：非穿透不隐藏接输入小窗");
        Check.True(!WindowZOrderPolicy.ShouldHideUiInputWindow(true, true), "置顶开：穿透不隐藏接输入小窗");

        // AvoidExactMonitorBounds：铺满整屏时顶边内缩 1px、底边不变；普通工具条小矩形不动。
        int wx = 0, wy = 0, ww = 1920, wh = 1080;
        WindowZOrderPolicy.AvoidExactMonitorBounds(ref wx, ref wy, ref ww, ref wh, 0, 0, 1920, 1080);
        Check.True(wx == 0 && wy == 1 && ww == 1920 && wh == 1079 && wy + wh == 1080, "单屏整屏：顶边内缩1px、底边不变");

        wx = 1920; wy = 0; ww = 1920; wh = 1080;
        WindowZOrderPolicy.AvoidExactMonitorBounds(ref wx, ref wy, ref ww, ref wh, 1920, 0, 1920, 1080);
        Check.True(wx == 1920 && wy == 1 && ww == 1920 && wh == 1079 && wy + wh == 1080, "副屏整屏：顶边内缩1px、底边不变");

        wx = 0; wy = -1080; ww = 1920; wh = 1080;
        WindowZOrderPolicy.AvoidExactMonitorBounds(ref wx, ref wy, ref ww, ref wh, 0, -1080, 1920, 1080);
        Check.True(wx == 0 && wy == -1079 && ww == 1920 && wh == 1079 && wy + wh == 0, "负Y副屏整屏：顶边内缩1px、底边不变");

        wx = 100; wy = 900; ww = 800; wh = 60;
        WindowZOrderPolicy.AvoidExactMonitorBounds(ref wx, ref wy, ref ww, ref wh, 0, 0, 1920, 1080);
        Check.True(wx == 100 && wy == 900 && ww == 800 && wh == 60, "普通工具条小矩形不被改动");

        wx = 0; wy = 900; ww = 1920; wh = 180;
        WindowZOrderPolicy.AvoidExactMonitorBounds(ref wx, ref wy, ref ww, ref wh, 0, 0, 1920, 1080);
        Check.True(wx == 0 && wy == 900 && ww == 1920 && wh == 180, "只贴底边不贴顶边不被改动");
    }
}
