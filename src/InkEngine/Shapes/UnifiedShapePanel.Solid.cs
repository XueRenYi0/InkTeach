// [职责] 统一上下文面板的立体几何扩展（棱柱/棱锥/棱台、长方体、圆柱/圆锥/圆台、球）：条目目录、溢出项（三棱锥 4 高考构型动作）与 3 档视角。
// [测试] --unittest Solid2 / --conicpaneltest

using System;

namespace InkEngine;

internal static partial class UnifiedShapePanel
{
    private static readonly ContextItem SolidPrismSidesItem =
        new(ContextItemId.SolidPrismSides, ContextItemKind.Dropdown, "棱数", DropdownWidthLogical);
    private static readonly ContextItem SolidHeightItem =
        new(ContextItemId.SolidHeight, ContextItemKind.Toggle, "高线", IconBtnLogical);
    private static readonly ContextItem SolidBaseDiagItem =
        new(ContextItemId.SolidBaseDiag, ContextItemKind.Toggle, "底面中心/对角线", IconBtnLogical);
    private static readonly ContextItem SolidCircumsphereItem =
        new(ContextItemId.SolidCircumsphere, ContextItemKind.Toggle, "外接球", IconBtnLogical);
    private static readonly ContextItem SolidCuboidRegularizeItem =
        new(ContextItemId.SolidCuboidRegularize, ContextItemKind.Action, "正方体", IconBtnLogical);
    private static readonly ContextItem SolidBodyDiagonalItem =
        new(ContextItemId.SolidBodyDiagonal, ContextItemKind.Toggle, "体对角线", IconBtnLogical);
    private static readonly ContextItem SolidFaceDiagonalItem =
        new(ContextItemId.SolidFaceDiagonal, ContextItemKind.Toggle, "面对角线", IconBtnLogical);
    private static readonly ContextItem SolidEdgeMidpointsItem =
        new(ContextItemId.SolidEdgeMidpoints, ContextItemKind.Toggle, "棱中点标记", IconBtnLogical);
    private static readonly ContextItem SolidAxialSectionItem =
        new(ContextItemId.SolidAxialSection, ContextItemKind.Toggle, "轴截面", IconBtnLogical);
    private static readonly ContextItem SolidSectionCircleItem =
        new(ContextItemId.SolidSectionCircle, ContextItemKind.Toggle, "截面圆", IconBtnLogical);
    private static readonly ContextItem SolidLateralNetItem =
        new(ContextItemId.SolidLateralNet, ContextItemKind.Toggle, "侧面展开图", IconBtnLogical);
    private static readonly ContextItem SolidViewStandardItem =
        new(ContextItemId.SolidViewStandard, ContextItemKind.Toggle, "视角：标准", IconBtnLogical);
    private static readonly ContextItem SolidViewLeftItem =
        new(ContextItemId.SolidViewLeft, ContextItemKind.Toggle, "视角：偏左", IconBtnLogical);
    private static readonly ContextItem SolidViewRightItem =
        new(ContextItemId.SolidViewRight, ContextItemKind.Toggle, "视角：偏右", IconBtnLogical);

    // 主行（与需求定稿一致）：
    //   棱柱/棱锥/棱台 [收起][棱数 ▾][高线][更多 ⌄] | 通用区
    //   长方体         [收起][正方体][体对角线][更多 ⌄] | 通用区
    //   圆柱/圆锥/圆台 [收起][高线][轴截面][更多 ⌄] | 通用区
    //   球             [收起][截面圆] | 通用区（只有一项，不再放空的「更多」）
    private static readonly ContextItem[] SolidPrismMath =
    {
        SolidPrismSidesItem,
        SolidHeightItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] SolidCuboidMath =
    {
        SolidCuboidRegularizeItem,
        SolidBodyDiagonalItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] SolidRevolutionMath =
    {
        SolidHeightItem,
        SolidAxialSectionItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] SolidSphereMath =
    {
        SolidSectionCircleItem,
        MoreMathItem,
    };

    // 溢出弹层（不常用项收进来，当前值始终可见）：
    private static readonly ContextItemId[] SolidPrismOverflow =
    {
        ContextItemId.SolidBaseDiag,
        ContextItemId.SolidCircumsphere,
        ContextItemId.SolidViewStandard,
        ContextItemId.SolidViewLeft,
        ContextItemId.SolidViewRight,
        ContextItemId.VertexLabels,
    };

    private static readonly ContextItemId[] SolidCuboidOverflow =
    {
        ContextItemId.SolidFaceDiagonal,
        ContextItemId.SolidCircumsphere,
        ContextItemId.SolidEdgeMidpoints,
        ContextItemId.VertexLabels,
    };

    private static readonly ContextItemId[] SolidRevolutionOverflow =
    {
        ContextItemId.SolidCircumsphere,
        ContextItemId.SolidLateralNet,
    };

    private static readonly ContextItemId[] SolidSphereOverflow =
    {
        ContextItemId.VertexLabels,
    };

    // 三棱锥（3 棱）额外提供 4 个高考高频构型动作（原有 5 项保留在前面）。
    private static readonly ContextItemId[] SolidTriPyramidOverflow =
    {
        ContextItemId.SolidBaseDiag,
        ContextItemId.SolidCircumsphere,
        ContextItemId.SolidViewStandard,
        ContextItemId.SolidViewLeft,
        ContextItemId.SolidViewRight,
        ContextItemId.SolidTriPresetRegular,
        ContextItemId.SolidTriPresetLateralPerp,
        ContextItemId.SolidTriPresetWallCorner,
        ContextItemId.SolidTriPresetSidePerp,
        ContextItemId.VertexLabels,
    };

    internal static PilotKind SolidPilotKindOf(Stroke s) => s?.Kind switch
    {
        StrokeKind.Prism or StrokeKind.Pyramid or StrokeKind.Frustum => PilotKind.SolidPrism,
        StrokeKind.Cuboid => PilotKind.SolidCuboid,
        StrokeKind.Cylinder or StrokeKind.Cone or StrokeKind.ConeFrustum => PilotKind.SolidRevolution,
        StrokeKind.Sphere => PilotKind.SolidSphere,
        _ => PilotKind.None,
    };

    internal static ContextItem[] SolidMathItemsOf(PilotKind kind) => kind switch
    {
        PilotKind.SolidPrism => SolidPrismMath,
        PilotKind.SolidCuboid => SolidCuboidMath,
        PilotKind.SolidRevolution => SolidRevolutionMath,
        PilotKind.SolidSphere => SolidSphereMath,
        _ => null,
    };

    internal static ContextItemId[] SolidOverflowItemsOf(PilotKind kind) => kind switch
    {
        PilotKind.SolidPrism => SolidPrismOverflow,
        PilotKind.SolidCuboid => SolidCuboidOverflow,
        PilotKind.SolidRevolution => SolidRevolutionOverflow,
        PilotKind.SolidSphere => SolidSphereOverflow,
        _ => null,
    };

    /// <summary>按具体对象取立体溢出项：三棱锥（Pyramid + 3 棱）追加 4 个高考构型动作。</summary>
    internal static ContextItemId[] SolidOverflowItemsOf(PilotKind kind, Stroke s)
    {
        if (kind == PilotKind.SolidPrism && s != null
            && s.Kind == StrokeKind.Pyramid && s.PrismSidesClamped == 3)
            return SolidTriPyramidOverflow;
        return SolidOverflowItemsOf(kind);
    }

    private static string SolidToggleLabel(ContextItemId id) => id switch
    {
        ContextItemId.SolidCuboidRegularize => "正方体",
        ContextItemId.SolidHeight => "高线",
        ContextItemId.SolidBaseDiag => "底面中心/对角线",
        ContextItemId.SolidCircumsphere => "外接球",
        ContextItemId.SolidBodyDiagonal => "体对角线",
        ContextItemId.SolidFaceDiagonal => "面对角线",
        ContextItemId.SolidEdgeMidpoints => "棱中点标记",
        ContextItemId.SolidAxialSection => "轴截面",
        ContextItemId.SolidSectionCircle => "截面圆",
        ContextItemId.SolidViewStandard => "视角：标准",
        ContextItemId.SolidViewLeft => "视角：偏左",
        ContextItemId.SolidViewRight => "视角：偏右",
        ContextItemId.SolidLateralNet => "侧面展开图",
        ContextItemId.SolidTriPresetRegular => "正三棱锥",
        ContextItemId.SolidTriPresetLateralPerp => "侧棱垂底",
        ContextItemId.SolidTriPresetWallCorner => "墙角三棱锥",
        ContextItemId.SolidTriPresetSidePerp => "侧面垂底",
        _ => "",
    };

    private static bool SolidToggleOn(Stroke s, ContextItemId id)
    {
        // 旧 .inkb 立体（无 schema 标记）：历史噪音位一律视为关；视角显示为标准档。
        if (id is ContextItemId.SolidViewStandard or ContextItemId.SolidViewLeft or ContextItemId.SolidViewRight)
        {
            int view = s.Solid2Schema ? s.SolidViewIndex : 0;
            return id == ContextItemId.SolidViewStandard ? view == 0
                 : id == ContextItemId.SolidViewLeft ? view == 1 : view == 2;
        }
        if (!s.Solid2Schema) return false;
        return id switch
        {
            ContextItemId.SolidHeight or ContextItemId.SolidBodyDiagonal or ContextItemId.SolidSectionCircle
                => s.ShowAsymptotes,
            ContextItemId.SolidBaseDiag or ContextItemId.SolidFaceDiagonal or ContextItemId.SolidAxialSection
                => s.ParabolaShowDefinition,
            ContextItemId.SolidCircumsphere => s.FuncShowFormula,
            ContextItemId.SolidEdgeMidpoints => s.FuncShowInverse,
            ContextItemId.SolidLateralNet => s.SolidLateralNetOn,
            _ => false,
        };
    }

    private static string SolidSidesText(Stroke s)
        => s == null ? "" : s.PrismSidesClamped + " 条棱";

    private static int SolidSidesOpenIndex(Stroke s)
        => s == null ? -1 : s.PrismSidesClamped - Stroke.MinPrismSides;
}
