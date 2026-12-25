// [职责] 统一上下文面板自绘图标里需要"面填充"的那几枚（24×24 路径数据，交给 SvgPath 解析；线描的走 ConicGlyphs 直接用 D2D 线段/圆画）。
// [测试] --conicpanelshow 截图人工核对

namespace InkEngine;

internal static partial class IconPaths
{
    /// <summary>自绘：演示定义（实心 ▶，圆角）——数学区「演示」图标按钮。</summary>
    public const string conicDemoPlay =
        "M8.5 5.2C8.5 4.36 9.42 3.86 10.13 4.3L19.4 11.1C20.03 11.54 20.03 12.46 19.4 12.9L10.13 19.7C9.42 20.14 8.5 19.64 8.5 18.8V5.2Z";
}