// [职责] 统一上下文面板的收官增强 2 扩展（自定义函数表达式）：主行 [坐标系][编辑公式][更多] + 溢出 [切线/解析式/网格/区间最值]。
// [测试] --unittest CustomFuncAndTemplates / --conicpaneltest

namespace InkEngine;

internal static partial class UnifiedShapePanel
{
    // ---- 自定义函数（主行：收起 / 坐标系 / 编辑公式 / 更多；溢出：切线 / 解析式 / 网格 / 区间最值；底部固定设为默认样式）----
    private static readonly ContextItem FuncEditExprItem =
        new(ContextItemId.FuncEditExpr, ContextItemKind.Action, "编辑公式", IconBtnLogical);

    private static readonly ContextItem[] CustomFuncMath =
    {
        AxesItem,
        FuncEditExprItem,
        MoreMathItem,
    };

    private static readonly ContextItemId[] CustomFuncOverflow =
    {
        ContextItemId.FuncTangent,
        ContextItemId.FuncFormula,
        ContextItemId.AxesGrid,
        ContextItemId.FuncInterval,
        ContextItemId.FuncTransform,
    };
}
