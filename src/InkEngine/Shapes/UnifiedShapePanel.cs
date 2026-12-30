// [职责] 三件圆锥曲线试点选中后的统一上下文面板：条目目录、数学区图标化 + 不常用项溢出收纳、布局/折行/定位/弹层几何与命中（绘制/命中/脏区同源）。
// [测试] --conicpaneltest / --unittest ConicProperties

using System.Numerics;

namespace InkEngine;

internal enum PilotKind
{
    None = 0, FocusEllipse, Hyperbola, Parabola,
    Reciprocal, Exponential, Logarithmic, PowerFunc,
    Linear, Quadratic, CubicFunc, CheckFunc,
    TrigWave, TrigTangent, SineWave,
    /// <summary>独立平面坐标系 2.0（StrokeKind.Coordinate）。</summary>
    Coordinate,
    /// <summary>智能数轴（StrokeKind.NumberLine，含区间表达）。</summary>
    NumberLine,
    /// <summary>空间直角坐标系（StrokeKind.SpaceCoordinate，P1 阶段 2）。</summary>
    SpaceCoordinate,
    // 立体几何四族（2026-12-25 P1 阶段 1）：棱柱/棱锥/棱台、长方体、旋转体、球。
    SolidPrism, SolidCuboid, SolidRevolution, SolidSphere,
    // 平面几何 2.0（2026-12-26 P2 阶段 1）：三角形、圆。
    Triangle, Circle,
    // P2 阶段 2（2026-12-26）：高中单位圆（三角函数线）、概率统计正态分布曲线。
    UnitCircle, NormalDist,
    /// <summary>收官增强 2（2026-12-26）：高三导数「自定义函数表达式」。</summary>
    CustomFunc,
}

internal enum ContextItemId
{
    None = 0,
    Collapse,
    Asymptote,
    FocusTriangle,
    Axes,
    TransverseAxis,
    Demo,
    Focus,
    Directrix,
    /// <summary>抛物线静态「定义图示」：PF / PD / 垂足 P / 直角 / PF = PD。</summary>
    Definition,
    OpenDirection,
    Separator,
    GenericColor,
    GenericCopy,
    GenericDelete,
    GenericMore,
    /// <summary>数学区尾部「展开更多」（⌄）：把不常用的辅助显示项（渐近线 / 焦点三角形 / 焦点 / 准线 / 网格）收进溢出弹层。</summary>
    MoreMath,
    /// <summary>「更多」里的「网格」：局部坐标系上叠细淡实线网格（存 <see cref="Stroke.Grid"/>，和现有「坐标系」工具同一存放位）。</summary>
    AxesGrid,
    /// <summary>初等函数：底数下拉（指数 / 对数常用底数 2,3,e,1/2,1/3）。</summary>
    FuncBasePreset,
    /// <summary>初等函数：幂函数经典 8 档下拉。</summary>
    FuncPowerPreset,
    /// <summary>初等函数反比例：面积矩形开关（溢出）。</summary>
    FuncAreaRect,
    /// <summary>初等函数指数 / 对数：反函数镜像开关（溢出）。</summary>
    FuncInverse,
    /// <summary>初等函数指数 / 对数：经典四线对比一键开关（溢出）。</summary>
    FuncFourCompare,
    /// <summary>初等函数四类共用：解析式标签开关（溢出）。</summary>
    FuncFormula,
    /// <summary>初等函数七类共用：通用定义域区间 [x₁, x₂] 高亮与最值标尺开关（溢出）。</summary>
    FuncInterval,
    /// <summary>正弦 / 余弦：五点标注开关（复用 FocusTriangle，溢出）。</summary>
    TrigKeyPoints,
    /// <summary>正弦 / 余弦：周期数下拉（1 / 2 / 3 周期）。</summary>
    TrigPeriods,
    /// <summary>坐标系 2.0：网格开关（主行图标，存 Stroke.Grid）。</summary>
    CoordGrid,
    /// <summary>坐标系 / 数轴：短刻度线开关（主行图标）。</summary>
    CoordTicks,
    NumberTicks,
    /// <summary>坐标系 / 数轴：刻度旁整数标注开关（溢出）。</summary>
    CoordTickLabels,
    NumberTickLabels,
    /// <summary>坐标系：y = x 参照线开关（溢出）。</summary>
    CoordRefYX,
    /// <summary>坐标系：象限标识 Ⅰ/Ⅱ/Ⅲ/Ⅳ 开关（溢出）。</summary>
    CoordQuadrants,
    /// <summary>坐标系：复平面 Re/Im 开关（溢出）。</summary>
    CoordComplex,
    /// <summary>数轴：区间图形开关（主行图标）。</summary>
    NumberInterval,
    /// <summary>数轴：区间左端实心（闭）/空心（开）。</summary>
    NumberLeftClosed,
    /// <summary>数轴：区间右端实心（闭）/空心（开）。</summary>
    NumberRightClosed,
    /// <summary>数轴：区间形态 有界 / 左射线 / 右射线（互斥选项）。</summary>
    NumberModeBounded,
    NumberModeLeftRay,
    NumberModeRightRay,
    /// <summary>初等 / 三角函数 12 类共用：「动切线 &amp; 斜率」开关（溢出）。</summary>
    FuncTangent,
    // 空间直角坐标系面板条目（P1 阶段 2，详见 UnifiedShapePanel.Axis2.cs）。
    SpaceLabels, SpaceXoyPlane, SpaceNegAxes, SpaceUnitTicks, SpaceStandard135,
    // 立体几何面板条目（2026-12-25 P1 阶段 1，详见 UnifiedShapePanel.Solid.cs）。
    SolidPrismSides, SolidHeight, SolidBaseDiag, SolidCircumsphere,
    SolidBodyDiagonal, SolidFaceDiagonal, SolidEdgeMidpoints, SolidAxialSection,
    SolidSectionCircle, SolidCuboidRegularize,
    SolidViewStandard, SolidViewLeft, SolidViewRight,
    /// <summary>圆柱 / 圆锥 / 圆台：侧面展开图（复用 FuncShowInverse，见 Model.Stroke.Solid2.cs）。</summary>
    SolidLateralNet,
    /// <summary>三棱锥高考 4 大构型：正三棱锥 / 侧棱垂底 / 墙角三棱锥 / 侧面垂底（动作，一步撤销）。</summary>
    SolidTriPresetRegular, SolidTriPresetLateralPerp, SolidTriPresetWallCorner, SolidTriPresetSidePerp,
    // 平面几何 2.0 面板条目（2026-12-26 P2 阶段 1，详见 UnifiedShapePanel.PlaneGeom2.cs）。
    TriangleAltitude, TriangleCircumcircle, TriangleMedian, TriangleBisector,
    TriangleIncircle, TriangleAnnotate,
    TriangleRegRight, TriangleRegIsosceles, TriangleRegEquilateral,
    CircleCenterDiameter, CircleTangent, CircleChord, CircleInscribedAngle,
    // P2 阶段 2 面板条目（2026-12-26）：单位圆（三角函数线）与正态分布曲线。
    UnitTrigLines, UnitUseRadian, UnitSpecialAngles, UnitQuadrantSigns, UnitCoordLabel,
    NormalSigma3, NormalAxis, NormalInterval,
    // P2 阶段 3 面板条目（2026-12-26）：三件圆锥曲线焦点弦 / 中点弦（溢出弹层开关）。
    ConicFocalChord,
    // 收官增强 1：顶点字母（三角形 / 长方体 / 棱锥 / 棱柱 / 棱台 / 圆 / 球，溢出弹层开关）与「更多」底部「设为默认样式」动作。
    VertexLabels,
    SaveAsDefault,
    /// <summary>收官增强 2：自定义函数主行「编辑公式」动作（弹原生轻量 Win32 对话框）。</summary>
    FuncEditExpr,
    /// <summary>阶段 2：初等 / 三角 / 自定义函数「更多」里的「图像变换 ▸」动作入口。</summary>
    FuncTransform,
    /// <summary>M4：自定义函数「导函数 f'(x)」虚线叠加开关（溢出）。</summary>
    FuncDerivative,
    /// <summary>M4：自定义函数「零点与极值」自动扫描标注开关（溢出）。</summary>
    FuncCriticalPoints,
    /// <summary>M4：自定义函数「水平穿线 y=m」开关（溢出）。</summary>
    FuncScanLine,
}

internal enum ContextItemKind { Collapse, Toggle, Dropdown, Demo, Action, Separator, Generic, More }

internal readonly struct ContextItem
{
    public readonly ContextItemId Id;
    public readonly ContextItemKind Kind;
    public readonly string Label;
    public readonly float WidthLogical;
    public readonly SelBarButton GenericButton;

    public ContextItem(ContextItemId id, ContextItemKind kind, string label, float widthLogical,
                       SelBarButton generic = SelBarButton.Collapse)
    {
        Id = id; Kind = kind; Label = label; WidthLogical = widthLogical; GenericButton = generic;
    }
}

internal enum ContextHitKind { None = 0, CardItem, CardBlank, DropdownRow, DropdownBlank, MoreRow, MoreBlank, FuncTransformItem, FuncTransformBlank, FuncExprEditorItem, FuncExprEditorBlank, Outside }

internal readonly struct ContextHit
{
    public readonly ContextHitKind Kind;
    public readonly ContextItemId Item;
    public readonly int Row;
    public ContextHit(ContextHitKind kind, ContextItemId item = ContextItemId.None, int row = -1)
    { Kind = kind; Item = item; Row = row; }
}

/// <summary>
/// 统一面板的一份几何（全部画布坐标，已乘 FurnitureDpi）。固定数组，不分配小对象；
/// 绘制、命中、悬停、脏区都拿同一份。
/// </summary>
internal sealed class ContextPanelLayout
{
    public PilotKind Kind;
    public bool TwoRows;
    public bool Below;
    public int ExtraRows;
    public RectF Card;
    public RectF MainRect;
    public RectF ExtraRect;
    public RectF MathRow;
    public RectF GenericRow;
    public RectF DropdownPopup;
    /// <summary>数学区「更多」溢出弹层（从悬浮条上再展开的一层面板）。空 = 没开。</summary>
    public RectF MorePopup;
    /// <summary>「更多」弹层最底部固定动作（设为默认样式）；None = 没有。独立于 MoreIds，不挤占原有溢出项。</summary>
    public ContextItemId MoreFooterId;
    public RectF MoreFooterRect;
    /// <summary>阶段 2：「更多 → 图像变换 ▸」紧凑浮层卡片。空 = 没开。</summary>
    public RectF FuncTransformPopup;
    /// <summary>M2：自定义函数一体化公式编辑器浮层卡片。空 = 没开。</summary>
    public RectF FuncExprEditorPopup;

    public const int MaxItems = 20;
    public const int MaxDropdownRows = 8;
    public const int MaxMoreRows = 12;
    public const int FuncTransformSlotCount = 28;

    public readonly ContextItemId[] Ids = new ContextItemId[MaxItems];
    public readonly RectF[] Rects = new RectF[MaxItems];
    public readonly int[] RowsOf = new int[MaxItems];
    public int ItemCount;

    public readonly RectF[] DropdownRows = new RectF[MaxDropdownRows];
    public int DropdownCount;

    public readonly ContextItemId[] MoreIds = new ContextItemId[MaxMoreRows];
    public readonly RectF[] MoreRows = new RectF[MaxMoreRows];
    public int MoreCount;

    public readonly RectF[] FuncTransformRects = new RectF[FuncTransformSlotCount];
    public readonly RectF[] FuncExprRects = new RectF[UnifiedShapePanel.FuncExprSlotCount];

    public void Reset()
    {
        Kind = PilotKind.None; TwoRows = false; Below = true; ExtraRows = 0;
        Card = RectF.Empty; MainRect = RectF.Empty; ExtraRect = RectF.Empty;
        MathRow = RectF.Empty; GenericRow = RectF.Empty; DropdownPopup = RectF.Empty;
        MorePopup = RectF.Empty;
        MoreFooterId = ContextItemId.None;
        MoreFooterRect = RectF.Empty;
        FuncTransformPopup = RectF.Empty;
        FuncExprEditorPopup = RectF.Empty;
        for (int i = 0; i < FuncExprRects.Length; i++) FuncExprRects[i] = RectF.Empty;
        ItemCount = 0; DropdownCount = 0; MoreCount = 0;
    }
}

internal static partial class UnifiedShapePanel
{
    // ---- 尺寸 token（逻辑像素）----
    public const float RowHeightLogical = 40f;
    public const float PadLogical = 8f;
    public const float GapLogical = 12f;
    public const float MarginLogical = 10f;
    public const float SepWidthLogical = 9f;
    /// <summary>数学区图标按钮宽（与收起 / 通用按钮同宽 40：触屏一指按得下）。</summary>
    public const float IconBtnLogical = 40f;
    public const float CheckBoxLogical = 16f;
    public const float LabelCharLogical = 13f;
    public const float LabelGapLogical = 4f;
    public const float DropdownArrowLogical = 12f;
    /// <summary>方向选择按钮：方向箭头 + 小 ⌄，不带文字。</summary>
    public const float DropdownWidthLogical = 44f;
    public const float DropdownRowHeightLogical = 36f;
    public const float DropdownPadLogical = 6f;
    public const float DropdownGapLogical = 4f;
    public const float ExtraRowHeightLogical = 36f;
    public const float RotateAvoidLogical = 8f;
    /// <summary>溢出弹层（「更多」）：勾选框 + 文字行的浮动小面板。</summary>
    public const float MorePopupWidthLogical = 168f;
    public const float MoreRowHeightLogical = 40f;
    public const float MorePopupPadLogical = 6f;
    public const float MoreCheckInsetLogical = 12f;
    /// <summary>「更多」弹层底部动作行（设为默认样式）：比普通行轻巧一点，中间一条分隔缝。</summary>
    public const float MoreFooterHeightLogical = 34f;
    public const float MoreFooterGapLogical = 4f;
    /// <summary>悬停 / 命中用：ConicPanel.HoverMoreRow 取该值表示停在底部动作行（-1 无 / -2 空白 / -3 底部动作）。</summary>
    public const int MoreFooterHoverRow = -3;
    /// <summary>大屏触达带：可见工作区下方占 58%（上方 42% 以上的候选自动吸进触达带）。</summary>
    public const float ReachBandRatio = 0.58f;

    // ---- 条目目录（顺序 = 从左到右；数学区在前、通用区在后）----
    // 2026-12-23 改版（用户："不要显示文字，显示就是坐标系，选择然后出现，不选择它就消失；
    // 不常用的收进来"）：数学区只留最常用的——坐标系（图标开关，按下出坐标系/再按消失）、
    // 方向选择（双曲线实轴 / 抛物线开口，方向箭头 + ⌄）、演示定义（▶）；其余辅助显示项
    // 全部进「⌄」溢出弹层（见 OverflowItemsOf）。图标按钮一律 40 逻辑宽、无文字。
    private static readonly ContextItem CollapseItem =
        new(ContextItemId.Collapse, ContextItemKind.Collapse, "收起", 40f);
    private static readonly ContextItem SepItem =
        new(ContextItemId.Separator, ContextItemKind.Separator, "", SepWidthLogical);
    private static readonly ContextItem AxesItem =
        new(ContextItemId.Axes, ContextItemKind.Toggle, "坐标系", IconBtnLogical);
    private static readonly ContextItem DemoItem =
        new(ContextItemId.Demo, ContextItemKind.Demo, "演示定义", IconBtnLogical);
    private static readonly ContextItem MoreMathItem =
        new(ContextItemId.MoreMath, ContextItemKind.More, "更多", IconBtnLogical);
    private static readonly ContextItem FuncTransformItem =
        new(ContextItemId.FuncTransform, ContextItemKind.Action, "图像变换", IconBtnLogical);

    private static readonly ContextItem[] HyperbolaMath =
    {
        AxesItem,
        new(ContextItemId.TransverseAxis, ContextItemKind.Dropdown, "实轴方向", DropdownWidthLogical),
        DemoItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] FocusEllipseMath =
    {
        AxesItem,
        DemoItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] ParabolaMath =
    {
        AxesItem,
        new(ContextItemId.OpenDirection, ContextItemKind.Dropdown, "开口方向", DropdownWidthLogical),
        DemoItem,
        MoreMathItem,
    };

    // ---- 溢出弹层（不常用的辅助显示项，按图形分）----
    private static readonly ContextItemId[] HyperbolaOverflow =
    {
        ContextItemId.Asymptote, ContextItemId.FocusTriangle, ContextItemId.AxesGrid,
        ContextItemId.ConicFocalChord,
    };
    private static readonly ContextItemId[] FocusEllipseOverflow =
    {
        ContextItemId.FocusTriangle, ContextItemId.AxesGrid, ContextItemId.ConicFocalChord,
    };
    // 2026-12-26：抛物线焦点默认隐藏，复用「焦点」开关（默认关）；
    // 「定义」是对应椭圆 / 双曲线「焦点三角形」的静态定义展示位（默认关）。
    private static readonly ContextItemId[] ParabolaOverflow =
    {
        ContextItemId.Focus, ContextItemId.Directrix, ContextItemId.Definition,
        ContextItemId.AxesGrid, ContextItemId.ConicFocalChord,
    };

    private static readonly ContextItem[] GenericItems =
    {
        new(ContextItemId.GenericColor, ContextItemKind.Generic, "颜色", 40f, SelBarButton.Color),
        new(ContextItemId.GenericCopy, ContextItemKind.Generic, "复制一份", 40f, SelBarButton.Copy),
        new(ContextItemId.GenericDelete, ContextItemKind.Generic, "删除", 40f, SelBarButton.Delete),
        new(ContextItemId.GenericMore, ContextItemKind.Generic, "更多", 40f, SelBarButton.More),
    };

    public static PilotKind KindOf(Stroke s) => s?.Kind switch
    {
        StrokeKind.ConicEllipse => PilotKind.FocusEllipse,
        StrokeKind.Hyperbola => PilotKind.Hyperbola,
        StrokeKind.Parabola => PilotKind.Parabola,
        StrokeKind.Reciprocal => PilotKind.Reciprocal,
        StrokeKind.Exponential => PilotKind.Exponential,
        StrokeKind.Logarithmic => PilotKind.Logarithmic,
        StrokeKind.PowerFunc => PilotKind.PowerFunc,
        StrokeKind.Linear => PilotKind.Linear,
        StrokeKind.Quadratic => PilotKind.Quadratic,
        StrokeKind.CubicFunc => PilotKind.CubicFunc,
        StrokeKind.CheckFunc => PilotKind.CheckFunc,
        StrokeKind.Sine or StrokeKind.Cosine => PilotKind.TrigWave,
        StrokeKind.Tangent => PilotKind.TrigTangent,
        StrokeKind.Wave => PilotKind.SineWave,
        StrokeKind.Coordinate => PilotKind.Coordinate,
        StrokeKind.NumberLine => PilotKind.NumberLine,
        StrokeKind.SpaceCoordinate => PilotKind.SpaceCoordinate,
        StrokeKind.Triangle => PilotKind.Triangle,
        StrokeKind.Circle => PilotKind.Circle,
        StrokeKind.UnitCircle => PilotKind.UnitCircle,
        StrokeKind.NormalDist => PilotKind.NormalDist,
        StrokeKind.CustomFunc => PilotKind.CustomFunc,
        _ => SolidPilotKindOf(s),
    };

    public static bool IsPilotKind(PilotKind k) => k != PilotKind.None;

    public static bool TryGetPilot(Stroke s, out PilotKind kind)
    {
        kind = KindOf(s);
        return kind != PilotKind.None;
    }

    public static bool IsActiveSelection(IReadOnlyList<Stroke> sel, out Stroke stroke, out PilotKind kind)
    {
        stroke = null; kind = PilotKind.None;
        if (sel == null || sel.Count != 1) return false;
        var s = sel[0];
        if (s == null || s.Locked) return false;
        kind = KindOf(s);
        if (kind == PilotKind.None) return false;
        stroke = s;
        return true;
    }

    public static ContextItem[] MathItemsOf(PilotKind kind) => kind switch
    {
        PilotKind.Hyperbola => HyperbolaMath,
        PilotKind.Parabola => ParabolaMath,
        PilotKind.Reciprocal => ReciprocalMath,
        PilotKind.Exponential or PilotKind.Logarithmic => ExponentialMath,
        PilotKind.PowerFunc => PowerFuncMath,
        PilotKind.Linear => LinearMath,
        PilotKind.Quadratic => QuadraticMath,
        PilotKind.CubicFunc => CubicMath,
        PilotKind.CheckFunc => CheckFuncMath,
        PilotKind.TrigWave => TrigWaveMath,
        PilotKind.TrigTangent => TrigTangentMath,
        PilotKind.SineWave => SineWaveMath,
        PilotKind.Coordinate => CoordinateMath,
        PilotKind.NumberLine => NumberLineMath,
        PilotKind.SpaceCoordinate => SpaceCoordinateMath,
        PilotKind.Triangle => TriangleMath,
        PilotKind.Circle => CircleMath,
        PilotKind.UnitCircle => UnitCircleMath,
        PilotKind.NormalDist => NormalDistMath,
        PilotKind.CustomFunc => CustomFuncMath,
        _ => SolidMathItemsOf(kind) ?? FocusEllipseMath,
    };

    /// <summary>该图形收进溢出弹层的不常用项（顺序 = 弹层里从上到下）。</summary>
    public static ContextItemId[] OverflowItemsOf(PilotKind kind) => kind switch
    {
        PilotKind.Hyperbola => HyperbolaOverflow,
        PilotKind.Parabola => ParabolaOverflow,
        PilotKind.Reciprocal => ReciprocalOverflow,
        PilotKind.Exponential or PilotKind.Logarithmic => ExpLogOverflow,
        PilotKind.PowerFunc => PowerFuncOverflow,
        PilotKind.Linear => LinearOverflow,
        PilotKind.Quadratic or PilotKind.CheckFunc => CurveAxisOverflow,
        PilotKind.CubicFunc => CubicOverflow,
        PilotKind.TrigWave => TrigWaveOverflow,
        PilotKind.TrigTangent => TrigTangentOverflow,
        PilotKind.SineWave => SineWaveOverflow,
        PilotKind.Coordinate => CoordinateOverflow,
        PilotKind.NumberLine => NumberLineOverflow,
        PilotKind.SpaceCoordinate => SpaceCoordinateOverflow,
        PilotKind.Triangle => TriangleOverflow,
        PilotKind.Circle => CircleOverflow,
        PilotKind.UnitCircle => UnitCircleOverflow,
        PilotKind.NormalDist => NormalDistOverflow,
        PilotKind.CustomFunc => CustomFuncOverflow,
        _ => SolidOverflowItemsOf(kind) ?? FocusEllipseOverflow,
    };

    /// <summary>按具体对象取溢出项：三棱锥（3 棱）额外追加 4 个高考构型动作。</summary>
    public static ContextItemId[] OverflowItemsOf(PilotKind kind, Stroke s)
        => s == null ? OverflowItemsOf(kind) : SolidOverflowItemsOf(kind, s) ?? OverflowItemsOf(kind);

    public static string ToggleLabel(ContextItemId id) => id switch
    {
        ContextItemId.Asymptote => "渐近线",
        ContextItemId.FocusTriangle => "焦点三角形",
        ContextItemId.Axes => "坐标系",
        ContextItemId.AxesGrid => "网格",
        ContextItemId.Focus => "焦点",
        ContextItemId.Directrix => "准线",
        ContextItemId.Definition => "定义",
        ContextItemId.Demo => "演示定义",
        ContextItemId.FuncAreaRect or ContextItemId.FuncInverse or ContextItemId.FuncFourCompare
            or ContextItemId.FuncFormula or ContextItemId.FuncInterval or ContextItemId.FuncTangent
            or ContextItemId.FuncDerivative or ContextItemId.FuncCriticalPoints
            or ContextItemId.FuncScanLine
            => FuncToggleLabel(id),
        ContextItemId.TrigKeyPoints => "五点标注",
        ContextItemId.CoordGrid => "网格",
        ContextItemId.CoordTicks or ContextItemId.NumberTicks => "刻度",
        ContextItemId.CoordTickLabels or ContextItemId.NumberTickLabels => "刻度数字",
        ContextItemId.CoordRefYX => "y = x 参照线",
        ContextItemId.CoordQuadrants => "象限标识",
        ContextItemId.CoordComplex => "复平面 Re/Im",
        ContextItemId.NumberInterval => "区间",
        ContextItemId.NumberLeftClosed => "左端实心",
        ContextItemId.NumberRightClosed => "右端实心",
        ContextItemId.NumberModeBounded => "有界区间",
        ContextItemId.NumberModeLeftRay => "向左射线",
        ContextItemId.NumberModeRightRay => "向右射线",
        ContextItemId.SpaceLabels or ContextItemId.SpaceXoyPlane or ContextItemId.SpaceNegAxes
            or ContextItemId.SpaceUnitTicks or ContextItemId.SpaceStandard135 => SpaceToggleLabel(id),
        ContextItemId.TriangleAltitude or ContextItemId.TriangleCircumcircle or ContextItemId.TriangleMedian
            or ContextItemId.TriangleBisector or ContextItemId.TriangleIncircle or ContextItemId.TriangleAnnotate
            or ContextItemId.TriangleRegRight or ContextItemId.TriangleRegIsosceles or ContextItemId.TriangleRegEquilateral
            or ContextItemId.CircleCenterDiameter or ContextItemId.CircleTangent or ContextItemId.CircleChord
            or ContextItemId.CircleInscribedAngle => PlaneGeom2ToggleLabel(id),
        ContextItemId.UnitTrigLines or ContextItemId.UnitUseRadian or ContextItemId.UnitSpecialAngles
            or ContextItemId.UnitQuadrantSigns or ContextItemId.UnitCoordLabel
            or ContextItemId.NormalSigma3 or ContextItemId.NormalAxis or ContextItemId.NormalInterval
            => UnitCircleNormalToggleLabel(id),
        ContextItemId.ConicFocalChord => "焦点弦",
        ContextItemId.VertexLabels => "顶点字母",
        ContextItemId.SaveAsDefault => "设为默认样式",
        ContextItemId.FuncEditExpr => "编辑公式",
        ContextItemId.FuncTransform => "图像变换",
        _ => SolidToggleLabel(id),
    };

    /// <summary>按具体对象取开关标签：二次函数的「渐近线」槽复用为对称轴；幂函数四线槽复用为「五线对比」。</summary>
    public static string ToggleLabel(Stroke s, ContextItemId id)
    {
        if (id == ContextItemId.Asymptote && s != null && s.Kind == StrokeKind.Quadratic)
            return "对称轴";
        if (id == ContextItemId.FuncInverse && s != null && s.Kind == StrokeKind.Wave)
            return "原图 sin x";
        if (id == ContextItemId.FuncFourCompare && s != null)
            return FuncToggleLabel(s, id);
        if (id == ContextItemId.TrigKeyPoints && s != null && s.Kind == StrokeKind.CubicFunc)
            return "极值/拐点";
        return ToggleLabel(id);
    }

    public static string DropdownText(Stroke s, ContextItemId id)
    {
        if (id == ContextItemId.TransverseAxis)
            return s.EffectiveAxis == CurveAxis.TransverseY ? "实轴 纵" : "实轴 横";
        if (id == ContextItemId.OpenDirection)
        {
            return s.EffectiveAxis switch
            {
                CurveAxis.OpenDown => "开口 下",
                CurveAxis.OpenRight => "开口 右",
                CurveAxis.OpenLeft => "开口 左",
                _ => "开口 上",
            };
        }
        if (id is ContextItemId.FuncBasePreset or ContextItemId.FuncPowerPreset)
            return FuncDropdownText(s, id);
        if (id == ContextItemId.SolidPrismSides) return SolidSidesText(s);
        return "";
    }

    public static int DropdownOpenIndex(Stroke s, ContextItemId id)
    {
        if (id == ContextItemId.SolidPrismSides) return SolidSidesOpenIndex(s);
        if (id == ContextItemId.TransverseAxis)
            return s.EffectiveAxis == CurveAxis.TransverseY ? 1 : 0;
        if (id == ContextItemId.OpenDirection)
            return s.EffectiveAxis switch
            {
                CurveAxis.OpenDown => 1,
                CurveAxis.OpenRight => 2,
                CurveAxis.OpenLeft => 3,
                _ => 0,
            };
        if (id is ContextItemId.FuncBasePreset or ContextItemId.FuncPowerPreset)
            return FuncDropdownOpenIndex(s, id);
        return -1;
    }

    public static int DropdownOptionCount(PilotKind kind) => kind switch
    {
        PilotKind.Hyperbola => 2,
        PilotKind.SolidPrism => Stroke.MaxPrismSides - Stroke.MinPrismSides + 1,
        PilotKind.Exponential or PilotKind.Logarithmic => 5,
        PilotKind.PowerFunc => 8,
        PilotKind.CubicFunc => 0,
        PilotKind.TrigWave or PilotKind.TrigTangent => 0,
        _ => 4,
    };

    public static string DropdownOptionLabel(PilotKind kind, int i)
        => kind == PilotKind.SolidPrism
            ? (i >= 0 ? $"{i + Stroke.MinPrismSides} 条棱" : "")
            : kind is PilotKind.TrigWave or PilotKind.TrigTangent
            ? ""
            : IsElemFuncPilot(kind) ? FuncDropdownOptionLabel(kind, i)
            : kind == PilotKind.Hyperbola
                ? (i == 1 ? "纵向" : "横向")
                : i switch { 1 => "向下", 2 => "向右", 3 => "向左", _ => "向上" };

    public static CurveAxis DropdownOptionAxis(PilotKind kind, int i)
        => kind == PilotKind.Hyperbola
            ? (i == 1 ? CurveAxis.TransverseY : CurveAxis.TransverseX)
            : i switch { 1 => CurveAxis.OpenDown, 2 => CurveAxis.OpenRight, 3 => CurveAxis.OpenLeft, _ => CurveAxis.OpenUp };

    /// <summary>下拉第 i 项对应的函数参数（初等函数底数 / 幂指数档位）；三角函数无下拉。</summary>
    public static float DropdownOptionValue(PilotKind kind, int i)
        => kind is PilotKind.TrigWave or PilotKind.TrigTangent
            ? float.NaN : FuncDropdownOptionValue(kind, i);

    public static ContextItemId DropdownItemFor(PilotKind kind) => kind switch
    {
        PilotKind.Hyperbola => ContextItemId.TransverseAxis,
        PilotKind.Parabola => ContextItemId.OpenDirection,
        PilotKind.SolidPrism => ContextItemId.SolidPrismSides,
        PilotKind.Exponential or PilotKind.Logarithmic => ContextItemId.FuncBasePreset,
        PilotKind.PowerFunc => ContextItemId.FuncPowerPreset,
        _ => ContextItemId.None,
    };

    public static bool IsToggleOn(Stroke s, ContextItemId id) => id switch
    {
        ContextItemId.Asymptote => s.ShowAsymptotes,
        ContextItemId.FocusTriangle => s.Kind == StrokeKind.Hyperbola ? s.HyperbolaFocusTriangle : s.FocusTriangle,
        ContextItemId.Axes => s.ShowAxes,
        ContextItemId.AxesGrid => s.ShowAxes && s.Grid,
        ContextItemId.Focus => s.ParabolaShowFocus,
        ContextItemId.Directrix => s.ParabolaShowDirectrix,
        ContextItemId.Definition => s.ParabolaShowDefinition,
        ContextItemId.Demo => s.ConicDemoOn,
        ContextItemId.FuncAreaRect => s.FuncShowAreaRect,
        ContextItemId.FuncInverse => s.FuncShowInverse,
        ContextItemId.FuncFourCompare => s.FuncShowFourCompare,
        ContextItemId.FuncFormula => s.FuncShowFormula,
        ContextItemId.FuncInterval => s.FuncShowInterval,
        ContextItemId.FuncTangent => s.FuncShowTangent,
        ContextItemId.FuncDerivative => s.CustomFuncShowDerivative,
        ContextItemId.FuncCriticalPoints => s.CustomFuncShowCriticalPoints,
        ContextItemId.FuncScanLine => s.CustomFuncShowScanLine,
        ContextItemId.TrigKeyPoints => s.FocusTriangle,
        ContextItemId.CoordGrid => s.Grid,
        ContextItemId.CoordTicks or ContextItemId.NumberTicks => s.ShowAsymptotes,
        ContextItemId.CoordTickLabels => s.ParabolaShowDefinition,
        ContextItemId.NumberTickLabels => s.NumberShowTickLabels,
        ContextItemId.CoordRefYX => s.FuncShowFormula,
        ContextItemId.CoordQuadrants => s.FuncShowInverse,
        ContextItemId.CoordComplex => s.FuncShowAreaRect,
        ContextItemId.NumberInterval => s.FuncShowInterval,
        ContextItemId.NumberLeftClosed => !s.FuncShowInverse,
        ContextItemId.NumberRightClosed => !s.FuncShowAreaRect,
        ContextItemId.NumberModeBounded => s.NumberIntervalMode == 0,
        ContextItemId.NumberModeLeftRay => s.NumberIntervalMode == 1,
        ContextItemId.NumberModeRightRay => s.NumberIntervalMode == 2,
        ContextItemId.SpaceLabels => s.SpaceCoordShowLabels,
        ContextItemId.SpaceXoyPlane => s.SpaceCoordShowXoyPlane,
        ContextItemId.SpaceNegAxes => s.SpaceCoordShowNegAxes,
        ContextItemId.SpaceUnitTicks => s.SpaceCoordShowUnitTicks,
        ContextItemId.TriangleAltitude or ContextItemId.TriangleCircumcircle or ContextItemId.TriangleMedian
            or ContextItemId.TriangleBisector or ContextItemId.TriangleIncircle or ContextItemId.TriangleAnnotate
            or ContextItemId.TriangleRegRight or ContextItemId.TriangleRegIsosceles or ContextItemId.TriangleRegEquilateral
            or ContextItemId.CircleCenterDiameter or ContextItemId.CircleTangent or ContextItemId.CircleChord
            or ContextItemId.CircleInscribedAngle => PlaneGeom2ToggleOn(s, id),
        ContextItemId.UnitTrigLines or ContextItemId.UnitUseRadian or ContextItemId.UnitSpecialAngles
            or ContextItemId.UnitQuadrantSigns or ContextItemId.UnitCoordLabel
            or ContextItemId.NormalSigma3 or ContextItemId.NormalAxis or ContextItemId.NormalInterval
            => UnitCircleNormalToggleOn(s, id),
        ContextItemId.ConicFocalChord => s.ConicFocalChordOn,
        ContextItemId.VertexLabels => s.ShowVertexLabels,
        _ => SolidToggleOn(s, id),
    };

    /// <summary>演示态必须显示的元素（仅圆锥曲线 3 件的解析几何强制项）：演示期间几何恒显示；
    /// 自身持久字段仍可点「更多」行单独勾成常驻（演示里退出后保留），见 Engine.Selection.ApplyToggleProp。
    /// 7 类初等函数与正弦/余弦的辅助项（面积矩形/对称轴/渐近线/反函数镜像）不随演示强制显示。</summary>
    public static bool IsForcedOnByDemo(Stroke s, ContextItemId id)
    {
        if (s == null || !s.ConicDemoOn) return false;
        if (id == ContextItemId.FocusTriangle)
            return s.Kind is StrokeKind.ConicEllipse or StrokeKind.Hyperbola;
        if (id == ContextItemId.Definition)
            return s.Kind == StrokeKind.Parabola;
        if (id is ContextItemId.Focus or ContextItemId.Directrix)
            return s.Kind == StrokeKind.Parabola;
        return false;
    }

    /// <summary>
    /// 静态「定义」图示（抛物线）自己强制点亮的两项元素：焦点点与准线。
    /// 打开「定义」后无需老师先开焦点 / 准线；这两行在弹层里画成灰勾「· 定义」。
    /// </summary>
    public static bool IsForcedByDefinition(Stroke s, ContextItemId id)
    {
        if (s == null || s.Kind != StrokeKind.Parabola || !s.ParabolaShowDefinition) return false;
        return id is ContextItemId.Focus or ContextItemId.Directrix;
    }

    /// <summary>这一项此刻是否被别的层强制显示（演示 或 静态定义图示）。</summary>
    public static bool IsForcedOn(Stroke s, ContextItemId id)
        => IsForcedOnByDemo(s, id) || IsForcedByDefinition(s, id);

    /// <summary>强制显示时的来源后缀：演示优先写「· 演示」，静态定义强制写「· 定义」。</summary>
    public static string ForcedSuffix(Stroke s, ContextItemId id)
        => IsForcedOnByDemo(s, id) ? " · 演示"
         : IsForcedByDefinition(s, id) ? " · 定义"
         : "";

    public static bool DisplayOn(Stroke s, ContextItemId id)
        => IsForcedOn(s, id) || IsToggleOn(s, id);

    /// <summary>
    /// 统一面板是否要额外多一行公式/演示行：演示态（三件曲线）、抛物线的静态「定义」图示，
    /// 或 M3 含参自定义函数的参数滑块副行。布局、绘制、缓存键都读这一份。
    /// </summary>
    public static bool HasExtraRow(Stroke s)
        => HasParamRow(s)
           || (s != null && (s.ConicDemoOn || (s.Kind == StrokeKind.Parabola && s.ParabolaShowDefinition)));

    public static int ExtraRowCount(Stroke s) => HasExtraRow(s) ? 1 : 0;

    // ---- 布局 ----

    /// <summary>
    /// 计算统一面板几何。所有尺寸乘 <paramref name="dpi"/>（调用方传 FurnitureDpi）。
    /// <paramref name="viewport"/> 是 FurnitureViewport（画布坐标；空 = 不夹取）。
    /// <paramref name="moreOpen"/> = 数学区「更多」溢出弹层是否展开。
    /// </summary>
    public static void ComputeLayout(ContextPanelLayout L, PilotKind kind, in RectF frame,
                                     float dpi, in RectF viewport, int extraRows, bool dropdownOpen,
                                     bool rotateVisible = true, bool moreOpen = false,
                                     in RectF keepOut = default, Stroke stroke = null,
                                     bool funcTransformOpen = false,
                                     bool funcExprOpen = false, int funcExprTab = 0, int funcExprPresetCount = 0,
                                     Vector2 funcTransformOffset = default, Vector2 funcExprOffset = default)
    {
        L.Reset();
        L.Kind = kind; L.ExtraRows = Math.Max(0, extraRows);
        if (kind == PilotKind.None || dpi <= 0f) return;

        var math = MathItemsOf(kind);
        float rowH = RowHeightLogical * dpi;
        float pad = PadLogical * dpi;

        // 宽度（逻辑单位先求和，再统一乘 dpi）
        float collapseW = 40f * dpi;
        float mathW = 0f;
        for (int i = 0; i < math.Length; i++) mathW += math[i].WidthLogical * dpi;
        float genericW = 0f;
        for (int i = 0; i < GenericItems.Length; i++) genericW += GenericItems[i].WidthLogical * dpi;

        float vpW = viewport.IsEmpty ? 0f : viewport.MaxX - viewport.MinX;
        float margin = MarginLogical * dpi;
        float avail = viewport.IsEmpty ? float.MaxValue : MathF.Max(1f, vpW - 2f * margin);

        float singleW = pad * 2 + collapseW + mathW + SepWidthLogical * dpi + genericW;
        bool twoRows = singleW > avail + 0.01f;
        float rowMathW = pad * 2 + collapseW + mathW;
        float rowGenericW = pad * 2 + genericW;
        float cardW = twoRows ? MathF.Max(rowMathW, rowGenericW) : singleW;
        if (stroke != null && HasParamRow(stroke))
            cardW = MathF.Max(cardW, ParamPanelMinWidthLogical * dpi);
        if (viewport.IsEmpty == false && cardW > avail) cardW = avail;

        float extraH = L.ExtraRows * ExtraRowHeightLogical * dpi;
        int mainRows = twoRows ? 2 : 1;
        float mainH = mainRows * rowH;
        float totalH = mainH + extraH;
        float gap = GapLogical * dpi;

        float gripTop = float.MaxValue;
        if (rotateVisible)
        {
            var f0 = new SelectionFrame { Local = frame, ToCanvas = Matrix3x2.Identity };
            var rot = SelectionHandles.CanvasPosition(SelHandle.Rotate, f0, dpi);
            float gripR = SelectionHandles.RotateGripLogical * 0.5f * dpi;
            gripTop = rot.Y - gripR - RotateAvoidLogical * dpi;
        }

        // 让位框 = 选区框 ∪ 已点亮的辅助几何（坐标系 / 渐近线 / 演示叠加）：卡片只按它让位，
        // 居中锚点仍用选区框。没传 keepOut（默认 default(RectF)=(0,0)-(0,0)，而 RectF.IsEmpty 只认
        // MaxX<MinX）要用退化判据认出来，否则会把卡片让到一个 (0,0) 的假框上。
        bool hasKeepOut = keepOut.MaxX > keepOut.MinX && keepOut.MaxY > keepOut.MinY;
        var avoid = hasKeepOut ? keepOut : frame;
        float centeredX = (frame.MinX + frame.MaxX) * 0.5f - cardW * 0.5f;
        if (!viewport.IsEmpty)
        {
            float minX = viewport.MinX + margin;
            float maxX = MathF.Max(minX, viewport.MaxX - margin - cardW);
            centeredX = Math.Clamp(centeredX, minX, maxX);
        }
        var place = PlaceCard(avoid, viewport, cardW, totalH, gap, margin, gripTop, centeredX);
        float cardX = place.X, cardY = place.Y;
        bool belowFinal = place.Below;

        L.TwoRows = twoRows;
        L.Below = belowFinal;
        // 主行紧贴对象：下方 [主行][Extra]，上方 [Extra][主行]（实机上方曾把读数压在按钮上）。
        float mainTop = belowFinal ? cardY : cardY + extraH;
        L.Card = new RectF { MinX = cardX, MinY = cardY, MaxX = cardX + cardW, MaxY = cardY + totalH };
        L.MainRect = new RectF { MinX = cardX, MinY = mainTop, MaxX = cardX + cardW, MaxY = mainTop + mainH };
        float extraY = belowFinal ? cardY + mainH : cardY;
        L.ExtraRect = L.ExtraRows == 0 ? RectF.Empty
            : new RectF { MinX = cardX, MinY = extraY, MaxX = cardX + cardW, MaxY = extraY + extraH };

        // 行 y（上方两行时仍是"通用行在上、数学行靠对象在下"）
        float mathY = twoRows ? (belowFinal ? mainTop : mainTop + rowH) : mainTop;
        float genericY = twoRows ? (belowFinal ? mainTop + rowH : mainTop) : mainTop;
        if (twoRows)
        {
            L.MathRow = new RectF { MinX = cardX, MinY = mathY, MaxX = cardX + cardW, MaxY = mathY + rowH };
            L.GenericRow = new RectF { MinX = cardX, MinY = genericY, MaxX = cardX + cardW, MaxY = genericY + rowH };
        }
        else
        {
            L.MathRow = L.MainRect;
            L.GenericRow = L.MainRect;
        }

        // 逐项放格 + 下拉弹层 / 溢出弹层（拆成小方法，方法 ≤120 行硬约束）
        PlaceItems(L, kind, twoRows, cardX, cardY, mathY, genericY, rowH, pad, dpi);
        if (dropdownOpen)
            ComputeDropdown(L, kind, dpi, viewport, margin);
        if (moreOpen)
            ComputeMorePopup(L, kind, dpi, viewport, margin, stroke);
        if (funcTransformOpen && ElemFuncTransform.Supports(stroke?.Kind ?? StrokeKind.Freehand))
            ComputeFuncTransform(L, stroke, dpi, viewport, margin, avoid, funcTransformOffset);
        if (funcExprOpen && stroke != null && stroke.Kind == StrokeKind.CustomFunc)
            ComputeFuncExprEditor(L, dpi, viewport, margin, funcExprTab, funcExprPresetCount, avoid, funcExprOffset);
    }

    /// <summary>
    /// 防挡图浮层智能避让定位（纯几何）：以 <paramref name="avoid"/>（函数选区让位框）为零重叠主目标，
    /// 同时避开 <paramref name="card"/>（主工具条）。优先级：右侧 → 左侧 → 正下方 → 正上方 →
    /// 四边总重叠面积最小兜底；无视口时直接落位到 avoid 右侧，同样 100% 不压图形。
    /// </summary>
    private static (float X, float Y) PlaceAvoidPopup(in RectF avoid, in RectF card, in RectF anchor,
        float w, float h, float gap, in RectF viewport, float margin)
    {
        RectF av = avoid.IsEmpty ? anchor : avoid;
        RectF cd = card;
        if (viewport.IsEmpty) return (av.MaxX + gap, av.MinY);

        float minX = viewport.MinX + margin;
        float maxX = MathF.Max(minX, viewport.MaxX - margin);
        float minY = viewport.MinY + margin;
        float maxY = MathF.Max(minY, viewport.MaxY - margin);
        float maxPopX = MathF.Max(minX, maxX - w);
        float maxPopY = MathF.Max(minY, maxY - h);

        // 1) 右侧空地（默认最高优先，贴合大屏右手操作习惯）
        float rx = av.MaxX + gap;
        if (rx + w <= maxX + 0.01f)
        {
            float ry = Math.Clamp((av.MinY + av.MaxY - h) * 0.5f, minY, maxPopY);
            ry = NudgeYToAvoidCard(ry, rx, w, h, card, minY, maxPopY);
            if (OverlapArea(rx, ry, w, h, card) <= 0.01f) return (rx, ry);
        }

        // 2) 左侧空地（右侧放不下 / 会压住主条时次优）
        float lx = av.MinX - gap - w;
        if (lx >= minX - 0.01f)
        {
            float ly = Math.Clamp((av.MinY + av.MaxY - h) * 0.5f, minY, maxPopY);
            ly = NudgeYToAvoidCard(ly, lx, w, h, card, minY, maxPopY);
            if (OverlapArea(lx, ly, w, h, card) <= 0.01f) return (lx, ly);
        }

        // 3) 正下方空地（左右都放不下时）
        float belowRef = card.IsEmpty ? av.MaxY : MathF.Max(av.MaxY, card.MaxY);
        float by = belowRef + gap;
        if (by + h <= maxY + 0.01f)
        {
            float bx = Math.Clamp((anchor.MinX + anchor.MaxX) * 0.5f - w * 0.5f, minX, maxPopX);
            return (bx, by);
        }

        // 4) 正上方空地（左右下都放不下时）
        float aboveRef = card.IsEmpty ? av.MinY : MathF.Min(av.MinY, card.MinY);
        float ty = aboveRef - gap - h;
        if (ty >= minY - 0.01f)
        {
            float tx = Math.Clamp((anchor.MinX + anchor.MaxX) * 0.5f - w * 0.5f, minX, maxPopX);
            return (tx, ty);
        }

        // 5) 极端兜底（图形几乎占满全屏，四侧全放不下）：4 个贴工作区边缘候选，取总重叠面积最小（平局优先靠右）。
        float midPopX = Math.Clamp((minX + maxX) * 0.5f - w * 0.5f, minX, maxPopX);
        float midPopY = Math.Clamp((minY + maxY) * 0.5f - h * 0.5f, minY, maxPopY);
        (float X, float Y) best = (Math.Clamp(maxX - w, minX, maxPopX), midPopY);
        float bestOverlap = OverlapArea(best.X, best.Y, w, h, av) + OverlapArea(best.X, best.Y, w, h, cd);
        void Consider((float X, float Y) c)
        {
            float area = OverlapArea(c.X, c.Y, w, h, av) + OverlapArea(c.X, c.Y, w, h, cd);
            if (area < bestOverlap - 0.01f)
            {
                best = c;
                bestOverlap = area;
            }
        }
        Consider((Math.Clamp(minX, minX, maxPopX), midPopY));
        Consider((midPopX, Math.Clamp(maxY - h, minY, maxPopY)));
        Consider((midPopX, Math.Clamp(minY, minY, maxPopY)));
        return (Math.Clamp(best.X, minX, maxPopX), Math.Clamp(best.Y, minY, maxPopY));
    }

    /// <summary>侧边落位若压到主工具条 card，尝试上下挪到不压 card 且仍在 [minY, maxPopY] 内的位置。</summary>
    private static float NudgeYToAvoidCard(float y, float x, float w, float h, in RectF card,
        float minY, float maxPopY)
    {
        if (card.IsEmpty) return y;
        if (!(x < card.MaxX && x + w > card.MinX)) return y;
        if (!(y < card.MaxY && y + h > card.MinY)) return y;
        float above = card.MinY - h;
        float below = card.MaxY;
        bool aboveOk = above >= minY - 0.01f;
        bool belowOk = below <= maxPopY + 0.01f;
        if (aboveOk && belowOk)
        {
            float pick = MathF.Abs(above - y) <= MathF.Abs(below - y) ? above : below;
            return Math.Clamp(pick, minY, maxPopY);
        }
        if (aboveOk) return Math.Clamp(above, minY, maxPopY);
        if (belowOk) return Math.Clamp(below, minY, maxPopY);
        return y;
    }

    private static float OverlapArea(float x, float y, float w, float h, in RectF r)
    {
        if (r.IsEmpty) return 0f;
        float ow = MathF.Min(x + w, r.MaxX) - MathF.Max(x, r.MinX);
        float oh = MathF.Min(y + h, r.MaxY) - MathF.Max(y, r.MinY);
        return ow > 0f && oh > 0f ? ow * oh : 0f;
    }

    private static void PlaceItems(ContextPanelLayout L, PilotKind kind, bool twoRows,
                                   float cardX, float cardY, float mathY, float genericY,
                                   float rowH, float pad, float dpi)
    {
        var math = MathItemsOf(kind);
        float placeX = 0f, placeY = 0f;
        int rowIndex = 0;
        void AddItem(ContextItem it)
        {
            if (L.ItemCount >= ContextPanelLayout.MaxItems) return;
            int n = L.ItemCount++;
            L.Ids[n] = it.Id;
            L.RowsOf[n] = rowIndex;
            L.Rects[n] = new RectF
            {
                MinX = placeX, MinY = placeY,
                MaxX = placeX + it.WidthLogical * dpi,
                MaxY = placeY + rowH,
            };
            placeX = L.Rects[n].MaxX;
        }
        if (!twoRows)
        {
            // 单行：主行起点 = mathY（= mainTop；上方且带演示读数行时已经在 Extra 下面）。
            placeX = cardX + pad; placeY = mathY; rowIndex = 0;
            AddItem(CollapseItem);
            for (int i = 0; i < math.Length; i++) AddItem(math[i]);
            AddItem(SepItem);
            for (int i = 0; i < GenericItems.Length; i++) AddItem(GenericItems[i]);
            return;
        }
        placeX = cardX + pad; placeY = mathY; rowIndex = 0;
        AddItem(CollapseItem);
        for (int i = 0; i < math.Length; i++) AddItem(math[i]);
        placeX = cardX + pad; placeY = genericY; rowIndex = 1;
        for (int i = 0; i < GenericItems.Length; i++) AddItem(GenericItems[i]);
    }

    private static void ComputeDropdown(ContextPanelLayout L, PilotKind kind, float dpi,
                                        in RectF viewport, float margin)
    {
        ContextItemId ddId = DropdownItemFor(kind);
        int di = FindItem(L, ddId);
        if (di < 0) return;
        var anchor = L.Rects[di];
        int optCount = Math.Min(DropdownOptionCount(kind), ContextPanelLayout.MaxDropdownRows);
        float dw = MathF.Max(anchor.MaxX - anchor.MinX, 148f * dpi);
        float dpad = DropdownPadLogical * dpi;
        float drh = DropdownRowHeightLogical * dpi;
        float h = optCount * drh + dpad * 2;
        float gap = DropdownGapLogical * dpi;
        // 纵向贴在**卡片底边**下方（不是按钮正下方）：演示态开着时卡片多出第二行读数，
        // 贴按钮放会压住读数行。
        float x = anchor.MinX;
        float y = L.Card.MaxY + gap;
        PlaceFloatingPopup(viewport, margin, gap, dw, h, L.Card, ref x, ref y);
        L.DropdownPopup = new RectF { MinX = x, MinY = y, MaxX = x + dw, MaxY = y + h };
        L.DropdownCount = optCount;
        for (int i = 0; i < optCount; i++)
        {
            L.DropdownRows[i] = new RectF
            {
                MinX = x + dpad, MinY = y + dpad + i * drh,
                MaxX = x + dw - dpad, MaxY = y + dpad + (i + 1) * drh,
            };
        }
    }

    /// <summary>
    /// 数学区「更多」溢出弹层：贴在「⌄」按钮下方、右缘对齐按钮右缘；放不下翻到上方，再夹进可见区。
    /// 这是"从悬浮条上再展开的一层面板"的第一位住客——行数据由 <see cref="OverflowItemsOf"/> 给，
    /// 以后函数参数面板沿用同一套锚点 / 夹取 / 命中（见计划文档）。
    /// </summary>
    private static void ComputeMorePopup(ContextPanelLayout L, PilotKind kind, float dpi,
                                         in RectF viewport, float margin, Stroke stroke = null)
    {
        int mi = FindItem(L, ContextItemId.MoreMath);
        if (mi < 0) return;
        var anchor = L.Rects[mi];
        var ov = OverflowItemsOf(kind, stroke);
        int n = Math.Min(ov.Length, ContextPanelLayout.MaxMoreRows);
        if (n <= 0) return;
        float pad = MorePopupPadLogical * dpi;
        float drh = MoreRowHeightLogical * dpi;
        float footerH = MoreFooterHeightLogical * dpi;
        float footerGap = MoreFooterGapLogical * dpi;
        float dw = MathF.Max(anchor.MaxX - anchor.MinX, MorePopupWidthLogical * dpi);
        // 最底部固定一条「设为默认样式」轻动作行（独立于溢出复选框列表，不挤占原有行）。
        float h = n * drh + pad * 2 + footerGap + footerH;
        float gap = DropdownGapLogical * dpi;
        float x = anchor.MaxX - dw;                  // 右缘对齐「更多」按钮
        float y = L.Card.MaxY + gap;                 // 纵向贴卡片底边（不压住演示读数行）
        PlaceFloatingPopup(viewport, margin, gap, dw, h, L.Card, ref x, ref y);
        L.MorePopup = new RectF { MinX = x, MinY = y, MaxX = x + dw, MaxY = y + h };
        L.MoreCount = n;
        for (int i = 0; i < n; i++)
        {
            L.MoreIds[i] = ov[i];
            L.MoreRows[i] = new RectF
            {
                MinX = x + pad, MinY = y + pad + i * drh,
                MaxX = x + dw - pad, MaxY = y + pad + (i + 1) * drh,
            };
        }
        L.MoreFooterId = ContextItemId.SaveAsDefault;
        L.MoreFooterRect = new RectF
        {
            MinX = x + pad, MinY = y + pad + n * drh + footerGap,
            MaxX = x + dw - pad, MaxY = y + pad + n * drh + footerGap + footerH,
        };
    }

    public static int FindItem(in ContextPanelLayout L, ContextItemId id)
    {
        for (int i = 0; i < L.ItemCount; i++) if (L.Ids[i] == id) return i;
        return -1;
    }

    public static ContextHit HitTest(in ContextPanelLayout L, float x, float y)
    {
        if (!L.Card.IsEmpty && L.Card.Contains(x, y))
        {
            for (int i = 0; i < L.ItemCount; i++)
                if (L.Rects[i].Contains(x, y)) return new ContextHit(ContextHitKind.CardItem, L.Ids[i]);
            return new ContextHit(ContextHitKind.CardBlank);
        }
        if (!L.DropdownPopup.IsEmpty && L.DropdownPopup.Contains(x, y))
        {
            for (int i = 0; i < L.DropdownCount; i++)
                if (L.DropdownRows[i].Contains(x, y)) return new ContextHit(ContextHitKind.DropdownRow, ContextItemId.None, i);
            return new ContextHit(ContextHitKind.DropdownBlank);
        }
        if (!L.MorePopup.IsEmpty && L.MorePopup.Contains(x, y))
        {
            for (int i = 0; i < L.MoreCount; i++)
                if (L.MoreRows[i].Contains(x, y)) return new ContextHit(ContextHitKind.MoreRow, ContextItemId.None, i);
            return new ContextHit(ContextHitKind.MoreBlank);
        }
        if (!L.FuncTransformPopup.IsEmpty && L.FuncTransformPopup.Contains(x, y))
        {
            int slot = FuncTransformSlotAt(L, x, y);
            if (slot >= 0) return new ContextHit(ContextHitKind.FuncTransformItem, ContextItemId.FuncTransform, slot);
            return new ContextHit(ContextHitKind.FuncTransformBlank);
        }
        if (!L.FuncExprEditorPopup.IsEmpty && L.FuncExprEditorPopup.Contains(x, y))
        {
            int slot = FuncExprSlotAt(L, x, y);
            if (slot >= 0) return new ContextHit(ContextHitKind.FuncExprEditorItem, ContextItemId.FuncEditExpr, slot);
            return new ContextHit(ContextHitKind.FuncExprEditorBlank);
        }
        return new ContextHit(ContextHitKind.Outside);
    }

    public static ContextItemId ItemAt(in ContextPanelLayout L, float x, float y)
    {
        for (int i = 0; i < L.ItemCount; i++)
            if (L.Rects[i].Contains(x, y)) return L.Ids[i];
        return ContextItemId.None;
    }

    public static int DropdownRowAt(in ContextPanelLayout L, float x, float y)
    {
        for (int i = 0; i < L.DropdownCount; i++)
            if (L.DropdownRows[i].Contains(x, y)) return i;
        return -1;
    }

    public static int MoreRowAt(in ContextPanelLayout L, float x, float y)
    {
        for (int i = 0; i < L.MoreCount; i++)
            if (L.MoreRows[i].Contains(x, y)) return i;
        return -1;
    }

    public static bool MoreFooterAt(in ContextPanelLayout L, float x, float y)
        => L.MoreFooterId != ContextItemId.None && !L.MoreFooterRect.IsEmpty
           && L.MoreFooterRect.Contains(x, y);

}
