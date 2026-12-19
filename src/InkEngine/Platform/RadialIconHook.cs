// [职责] 让界面层（InkUi）把主栏统一图标绘制器（IconAtlas）注入呼出盘，确保主栏与呼出盘同源不分裂。
// [测试] --unittest RadialDot / --radialtest

using Vortice.Direct2D1;

namespace InkEngine;

public static class RadialIconHook
{
    /// <summary>
    /// 用主栏同一套 IconAtlas 绘制呼出盘动作图标。
    /// 参数：(ctx, actionId, selected, x, y, size, brush)；返回 true 表示已绘制。
    /// </summary>
    public static Func<ID2D1DeviceContext, string, bool, float, float, float, ID2D1Brush, bool> Painter;
}
