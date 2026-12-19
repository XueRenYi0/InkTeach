// [职责] 覆盖层窗口 Z 序策略（纯逻辑）：白板/PDF/展台默认降普通窗口层礼让腾讯会议头像框与录屏条，桌面/PPT 保持置顶并精准礼让外部置顶窗。
// [测试] --unittest WindowZOrder

using System;

namespace InkEngine;

internal static class WindowZOrderPolicy
{
    /// <summary>
    /// 覆盖层主窗口当前是否应处于 WS_EX_TOPMOST 层：
    /// · 桌面批注 / PPT 放映（非白板）：必须置顶，否则点击 PPT 翻页会被幻灯片盖住；
    /// · 白板 / PDF / 视频展台：默认降到普通全屏窗口层（HWND_NOTOPMOST），天然礼让
    ///   腾讯会议学生头像框、会议共享条、录屏控制条、系统/第三方截图工具，且支持 Alt+Tab 切窗；
    ///   仅当用户显式开启「白板/PDF 窗口置顶」偏好时才强制置顶。
    /// </summary>
    public static bool ShouldUseTopmost(bool boardOn, bool docOpen, bool docCamActive, bool pptMode, bool pinCanvasTopmost)
    {
        if (boardOn || docOpen || docCamActive) return pinCanvasTopmost;
        return true;
    }

    /// <summary>
    /// 判断外部置顶窗口类名是否属于 PowerPoint / WPS 放映窗（绝不可礼让到 PPT 放映窗下面，否则批注被吞）。
    /// </summary>
    public static bool IsSlideshowWindowClass(string className)
    {
        if (string.IsNullOrEmpty(className)) return false;
        return className.Equals("screenClass", StringComparison.OrdinalIgnoreCase)
            || className.Equals("PP10FrameClass", StringComparison.OrdinalIgnoreCase)
            || className.StartsWith("WPP", StringComparison.OrdinalIgnoreCase);
    }
}
