// [职责] 覆盖层窗口 Z 序策略（纯逻辑）：白板/PDF/展台跟着「白板/PDF 窗口置顶」偏好走（默认开 = 强制置顶；关 = 普通窗口层礼让腾讯会议头像框与录屏条），桌面/PPT 保持置顶并精准礼让外部置顶窗。
// [测试] --unittest WindowZOrder

using System;

namespace InkEngine;

internal static class WindowZOrderPolicy
{
    /// <summary>
    /// 覆盖层主窗口当前是否应处于 WS_EX_TOPMOST 层：
    /// · 桌面批注 / PPT 放映（非白板）：必须置顶，否则点击 PPT 翻页会被幻灯片盖住；
    /// · 白板 / PDF / 视频展台：跟着「白板/PDF 窗口置顶」偏好（2026-12-20 起**默认开** = 强制置顶，
    ///   免得任务栏盖在白板上）；关掉时降到普通全屏窗口层（HWND_NOTOPMOST），天然礼让
    ///   腾讯会议学生头像框、会议共享条、录屏控制条、系统/第三方截图工具，且支持 Alt+Tab 切窗。
    /// </summary>
    public static bool ShouldUseTopmost(bool boardOn, bool docOpen, bool docCamActive, bool pptMode, bool pinCanvasTopmost)
    {
        if (boardOn || docOpen || docCamActive) return pinCanvasTopmost;
        return true;
    }

    /// <summary>
    /// 主覆盖层是否应切为「标准全屏应用窗」（去 WS_EX_TOOLWINDOW、加 WS_EX_APPWINDOW 并登记全屏属性）：
    /// 仅在白板 / PDF / 展台且关闭了「窗口置顶」时生效；桌面与 PPT 始终保持 TOOLWINDOW 置顶层。
    /// </summary>
    public static bool ShouldUseFullscreenAppWindow(bool boardOn, bool docOpen, bool docCamActive, bool pptMode, bool pinCanvasTopmost)
        => !ShouldUseTopmost(boardOn, docOpen, docCamActive, pptMode, pinCanvasTopmost);

    /// <summary>
    /// 判断外部置顶窗口类名是否属于 PowerPoint / WPS 放映窗（绝不可礼让到 PPT 放映窗下面，否则批注被吞）。
    /// </summary>
    public static bool IsSlideshowWindowClass(string className)
    {
        if (string.IsNullOrEmpty(className)) return false;
        return className.Equals("screenClass", StringComparison.OrdinalIgnoreCase)
            || className.Equals("PP10FrameClass", StringComparison.OrdinalIgnoreCase)
            || className.StartsWith("WPP", StringComparison.OrdinalIgnoreCase)
            || className.StartsWith("KWPP", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Windows 任务栏 / 桌面壳层等系统置顶窗口的类名（不得当外部置顶锚点、也不对它们让路）。</summary>
    public static bool IsSystemShellTopmostClass(string className)
    {
        if (string.IsNullOrEmpty(className)) return false;
        return className.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase)
            || className.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase)
            || className.Equals("NotifyIconOverflowWindow", StringComparison.OrdinalIgnoreCase)
            || className.Equals("Progman", StringComparison.OrdinalIgnoreCase)
            || className.Equals("WorkerW", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 判断某外部窗口是否属于放映窗：类名命中，或 PptMode 下 PowerPoint/WPS 进程的全屏窗 / 标题含放映字样。
    /// </summary>
    public static bool IsSlideshowWindow(string className, string title, bool isPptProcess, bool isFullscreen)
    {
        if (IsSlideshowWindowClass(className)) return true;
        if (!isPptProcess) return false;
        if (isFullscreen) return true;
        if (string.IsNullOrEmpty(title)) return false;
        return title.Contains("幻灯片放映", StringComparison.Ordinal)
            || title.Contains("Slide Show", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 扫描外部置顶锚点时是否应跳过：系统任务栏壳层，以及 WS_EX_TRANSPARENT 穿透浮层（如显卡/护眼叠层）。
    /// </summary>
    public static bool ShouldSkipExternalTopmostAnchor(string className, long exStyle)
    {
        if (IsSystemShellTopmostClass(className)) return true;
        return (exStyle & 0x00000020L /* WS_EX_TRANSPARENT */) != 0;
    }
}
