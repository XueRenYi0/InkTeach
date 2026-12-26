// [职责] 统一上下文面板的平面几何 2.0 扩展（三角形 / 圆）：条目目录、溢出项、标签、开关映射。
// [测试] --unittest PlaneGeom2 / --conicpaneltest

namespace InkEngine;

internal static partial class UnifiedShapePanel
{
    // ---- 三角形（主行：收起 / 高线 / 外接圆 / 更多；溢出：中线 / 角平分线 / 内切圆 / 标注 + 3 规整动作）----
    private static readonly ContextItem TriangleAltitudeItem =
        new(ContextItemId.TriangleAltitude, ContextItemKind.Toggle, "高线", IconBtnLogical);
    private static readonly ContextItem TriangleCircumcircleItem =
        new(ContextItemId.TriangleCircumcircle, ContextItemKind.Toggle, "外接圆", IconBtnLogical);
    private static readonly ContextItem TriangleMedianItem =
        new(ContextItemId.TriangleMedian, ContextItemKind.Toggle, "中线与重心", IconBtnLogical);
    private static readonly ContextItem TriangleBisectorItem =
        new(ContextItemId.TriangleBisector, ContextItemKind.Toggle, "角平分线", IconBtnLogical);
    private static readonly ContextItem TriangleIncircleItem =
        new(ContextItemId.TriangleIncircle, ContextItemKind.Toggle, "内切圆", IconBtnLogical);
    private static readonly ContextItem TriangleAnnotateItem =
        new(ContextItemId.TriangleAnnotate, ContextItemKind.Toggle, "直角/角度标注", IconBtnLogical);
    private static readonly ContextItem TriangleRegRightItem =
        new(ContextItemId.TriangleRegRight, ContextItemKind.Action, "直角三角形", IconBtnLogical);
    private static readonly ContextItem TriangleRegIsoscelesItem =
        new(ContextItemId.TriangleRegIsosceles, ContextItemKind.Action, "等腰三角形", IconBtnLogical);
    private static readonly ContextItem TriangleRegEquilateralItem =
        new(ContextItemId.TriangleRegEquilateral, ContextItemKind.Action, "等边三角形", IconBtnLogical);

    private static readonly ContextItem[] TriangleMath =
    {
        TriangleAltitudeItem,
        TriangleCircumcircleItem,
        MoreMathItem,
    };

    private static readonly ContextItemId[] TriangleOverflow =
    {
        ContextItemId.TriangleMedian,
        ContextItemId.TriangleBisector,
        ContextItemId.TriangleIncircle,
        ContextItemId.TriangleAnnotate,
        ContextItemId.TriangleRegRight,
        ContextItemId.TriangleRegIsosceles,
        ContextItemId.TriangleRegEquilateral,
        ContextItemId.VertexLabels,
    };

    // ---- 圆（主行：收起 / 圆心与直径 / 切线 / 更多；溢出：弦与垂径 / 圆周角演示）----
    private static readonly ContextItem CircleCenterDiameterItem =
        new(ContextItemId.CircleCenterDiameter, ContextItemKind.Toggle, "圆心与直径", IconBtnLogical);
    private static readonly ContextItem CircleTangentItem =
        new(ContextItemId.CircleTangent, ContextItemKind.Toggle, "切线", IconBtnLogical);
    private static readonly ContextItem CircleChordItem =
        new(ContextItemId.CircleChord, ContextItemKind.Toggle, "弦与垂径", IconBtnLogical);
    private static readonly ContextItem CircleInscribedAngleItem =
        new(ContextItemId.CircleInscribedAngle, ContextItemKind.Toggle, "圆周角演示", IconBtnLogical);

    private static readonly ContextItem[] CircleMath =
    {
        CircleCenterDiameterItem,
        CircleTangentItem,
        MoreMathItem,
    };

    private static readonly ContextItemId[] CircleOverflow =
    {
        ContextItemId.CircleChord,
        ContextItemId.CircleInscribedAngle,
        ContextItemId.VertexLabels,
    };

    /// <summary>
    /// 平面几何 2.0 的全部面板条目（顺序与 ContextItemId 尾部枚举冻结一致）。
    /// 开关 / 动作共用一个入口，面板主行、溢出弹层、提示文案都从这里对齐。
    /// </summary>
    internal static bool IsPlaneGeom2Item(ContextItemId id)
        => id >= ContextItemId.TriangleAltitude && id <= ContextItemId.CircleInscribedAngle;

    internal static string PlaneGeom2ToggleLabel(ContextItemId id) => id switch
    {
        ContextItemId.TriangleAltitude => "高线",
        ContextItemId.TriangleCircumcircle => "外接圆",
        ContextItemId.TriangleMedian => "中线与重心",
        ContextItemId.TriangleBisector => "角平分线",
        ContextItemId.TriangleIncircle => "内切圆",
        ContextItemId.TriangleAnnotate => "直角/角度标注",
        ContextItemId.TriangleRegRight => "规整：直角三角形",
        ContextItemId.TriangleRegIsosceles => "规整：等腰三角形",
        ContextItemId.TriangleRegEquilateral => "规整：等边三角形",
        ContextItemId.CircleCenterDiameter => "圆心与直径",
        ContextItemId.CircleTangent => "切线",
        ContextItemId.CircleChord => "弦与垂径",
        ContextItemId.CircleInscribedAngle => "圆周角演示",
        _ => "",
    };

    /// <summary>平面几何 2.0 开关态（动作项恒 false，由 DrawUnifiedMathIcon 画成描边按钮）。</summary>
    internal static bool PlaneGeom2ToggleOn(Stroke s, ContextItemId id) => id switch
    {
        ContextItemId.TriangleAltitude => s.TriangleAltitudeOn,
        ContextItemId.TriangleCircumcircle => s.TriangleCircumcircleOn,
        ContextItemId.TriangleMedian => s.TriangleMedianOn,
        ContextItemId.TriangleBisector => s.TriangleBisectorOn,
        ContextItemId.TriangleIncircle => s.TriangleIncircleOn,
        ContextItemId.TriangleAnnotate => s.TriangleAnnotateOn,
        ContextItemId.CircleCenterDiameter => s.CircleCenterDiameterOn,
        ContextItemId.CircleTangent => s.CircleTangentOn,
        ContextItemId.CircleChord => s.CircleChordOn,
        ContextItemId.CircleInscribedAngle => s.CircleInscribedAngleOn,
        _ => false,
    };
}
