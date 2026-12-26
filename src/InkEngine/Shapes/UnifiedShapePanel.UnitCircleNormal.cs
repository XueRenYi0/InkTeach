// [职责] 统一上下文面板的 P2 阶段 2 扩展（单位圆·三角函数线 / 正态分布曲线）：条目目录、溢出项、标签、开关映射。
// [测试] --unittest UnitCircleAndNormal / --conicpaneltest

namespace InkEngine;

internal static partial class UnifiedShapePanel
{
    // ---- 单位圆（主行：收起 / 三角函数线 / 弧度角度 / 更多；溢出：特殊角刻点 / 象限符号 / 点 P 坐标）----
    private static readonly ContextItem UnitTrigLinesItem =
        new(ContextItemId.UnitTrigLines, ContextItemKind.Toggle, "三角函数线", IconBtnLogical);
    private static readonly ContextItem UnitUseRadianItem =
        new(ContextItemId.UnitUseRadian, ContextItemKind.Toggle, "弧度/角度", IconBtnLogical);
    private static readonly ContextItem[] UnitCircleMath =
    {
        UnitTrigLinesItem,
        UnitUseRadianItem,
        MoreMathItem,
    };
    private static readonly ContextItemId[] UnitCircleOverflow =
    {
        ContextItemId.UnitSpecialAngles,
        ContextItemId.UnitQuadrantSigns,
        ContextItemId.UnitCoordLabel,
    };

    // ---- 正态分布（主行：收起 / 坐标系 / 3σ 区间 / 更多；溢出：对称轴 / 区间概率 / 切线 / 解析式 / 网格）----
    private static readonly ContextItem NormalSigma3Item =
        new(ContextItemId.NormalSigma3, ContextItemKind.Toggle, "3σ 区间", IconBtnLogical);
    private static readonly ContextItem[] NormalDistMath =
    {
        AxesItem,
        NormalSigma3Item,
        MoreMathItem,
    };
    private static readonly ContextItemId[] NormalDistOverflow =
    {
        ContextItemId.NormalAxis,
        ContextItemId.NormalInterval,
        ContextItemId.FuncTangent,
        ContextItemId.FuncFormula,
        ContextItemId.AxesGrid,
    };

    internal static bool IsUnitCircleNormalItem(ContextItemId id)
        => id >= ContextItemId.UnitTrigLines && id <= ContextItemId.NormalInterval;

    internal static string UnitCircleNormalToggleLabel(ContextItemId id) => id switch
    {
        ContextItemId.UnitTrigLines => "三角函数线",
        ContextItemId.UnitUseRadian => "弧度/角度",
        ContextItemId.UnitSpecialAngles => "特殊角刻点",
        ContextItemId.UnitQuadrantSigns => "象限符号",
        ContextItemId.UnitCoordLabel => "点 P 坐标",
        ContextItemId.NormalSigma3 => "3σ 区间",
        ContextItemId.NormalAxis => "对称轴 x=μ",
        ContextItemId.NormalInterval => "区间概率",
        _ => "",
    };

    /// <summary>单位圆 / 正态分布开关态。</summary>
    internal static bool UnitCircleNormalToggleOn(Stroke s, ContextItemId id) => id switch
    {
        ContextItemId.UnitTrigLines => s.UnitShowTrigLinesOn,
        ContextItemId.UnitUseRadian => s.UnitUseRadian,
        ContextItemId.UnitSpecialAngles => s.UnitShowSpecialAnglesOn,
        ContextItemId.UnitQuadrantSigns => s.UnitShowQuadrantSignsOn,
        ContextItemId.UnitCoordLabel => s.UnitShowCoordLabelOn,
        ContextItemId.NormalSigma3 => s.FocusTriangle,
        ContextItemId.NormalAxis => s.FuncShowAreaRect,
        ContextItemId.NormalInterval => s.FuncShowInterval,
        _ => false,
    };
}
