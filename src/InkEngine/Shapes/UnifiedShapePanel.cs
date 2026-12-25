// [职责] 三件圆锥曲线试点选中后的统一上下文面板：条目目录、数学区图标化 + 不常用项溢出收纳、布局/折行/定位/弹层几何与命中（绘制/命中/脏区同源）。
// [测试] --conicpaneltest / --unittest ConicProperties

using System.Numerics;

namespace InkEngine;

internal enum PilotKind
{
    None = 0, FocusEllipse, Hyperbola, Parabola,
    Reciprocal, Exponential, Logarithmic, PowerFunc,
    Linear, Quadratic, CheckFunc,
    TrigWave, TrigTangent, SineWave,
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
}

internal enum ContextItemKind { Collapse, Toggle, Dropdown, Demo, Separator, Generic, More }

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

internal enum ContextHitKind { None = 0, CardItem, CardBlank, DropdownRow, DropdownBlank, MoreRow, MoreBlank, Outside }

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

    public const int MaxItems = 20;
    public const int MaxDropdownRows = 8;
    public const int MaxMoreRows = 6;

    public readonly ContextItemId[] Ids = new ContextItemId[MaxItems];
    public readonly RectF[] Rects = new RectF[MaxItems];
    public readonly int[] RowsOf = new int[MaxItems];
    public int ItemCount;

    public readonly RectF[] DropdownRows = new RectF[MaxDropdownRows];
    public int DropdownCount;

    public readonly ContextItemId[] MoreIds = new ContextItemId[MaxMoreRows];
    public readonly RectF[] MoreRows = new RectF[MaxMoreRows];
    public int MoreCount;

    public void Reset()
    {
        Kind = PilotKind.None; TwoRows = false; Below = true; ExtraRows = 0;
        Card = RectF.Empty; MainRect = RectF.Empty; ExtraRect = RectF.Empty;
        MathRow = RectF.Empty; GenericRow = RectF.Empty; DropdownPopup = RectF.Empty;
        MorePopup = RectF.Empty;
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
    };
    private static readonly ContextItemId[] FocusEllipseOverflow =
    {
        ContextItemId.FocusTriangle, ContextItemId.AxesGrid,
    };
    // 2026-12-23：抛物线的焦点和椭圆 / 双曲线一致恒显、不再给开关；
    // 「定义」是抛物线对应椭圆/双曲线「焦点三角形」的静态定义展示位（默认关）。
    private static readonly ContextItemId[] ParabolaOverflow =
    {
        ContextItemId.Directrix, ContextItemId.Definition, ContextItemId.AxesGrid,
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
        StrokeKind.CheckFunc => PilotKind.CheckFunc,
        StrokeKind.Sine or StrokeKind.Cosine => PilotKind.TrigWave,
        StrokeKind.Tangent => PilotKind.TrigTangent,
        StrokeKind.Wave => PilotKind.SineWave,
        _ => PilotKind.None,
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
        PilotKind.CheckFunc => CheckFuncMath,
        PilotKind.TrigWave => TrigWaveMath,
        PilotKind.TrigTangent => TrigTangentMath,
        PilotKind.SineWave => SineWaveMath,
        _ => FocusEllipseMath,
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
        PilotKind.TrigWave => TrigWaveOverflow,
        PilotKind.TrigTangent => TrigTangentOverflow,
        PilotKind.SineWave => SineWaveOverflow,
        _ => FocusEllipseOverflow,
    };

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
            or ContextItemId.FuncFormula or ContextItemId.FuncInterval => FuncToggleLabel(id),
        ContextItemId.TrigKeyPoints => "五点标注",
        _ => "",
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
        return "";
    }

    public static int DropdownOpenIndex(Stroke s, ContextItemId id)
    {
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
        PilotKind.Exponential or PilotKind.Logarithmic => 5,
        PilotKind.PowerFunc => 8,
        PilotKind.TrigWave or PilotKind.TrigTangent => 0,
        _ => 4,
    };

    public static string DropdownOptionLabel(PilotKind kind, int i)
        => kind is PilotKind.TrigWave or PilotKind.TrigTangent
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
        ContextItemId.TrigKeyPoints => s.FocusTriangle,
        _ => false,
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
    /// 统一面板是否要额外多一行公式/演示行：演示态（三件曲线）或抛物线的静态「定义」图示。
    /// 布局、绘制、缓存键都读这一份，避免几处各判一次跳来跳去。
    /// </summary>
    public static bool HasExtraRow(Stroke s)
        => s != null && (s.ConicDemoOn || (s.Kind == StrokeKind.Parabola && s.ParabolaShowDefinition));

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
                                     in RectF keepOut = default)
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
            ComputeMorePopup(L, kind, dpi, viewport, margin);
    }

    /// <summary>卡片摆放结果（左上角 + 是否按"下方"语义排主行 / 读数行）。</summary>
    private readonly struct CardSpot
    {
        public readonly float X, Y;
        public readonly bool Below;
        public CardSpot(float x, float y, bool below) { X = x; Y = y; Below = below; }
    }

    /// <summary>
    /// 在"不压住选区 / 图形"的前提下给卡片挑位置（2026-12-23 实机：演示态拖 P 时悬浮条压住图形）。
    ///
    /// 以前"低位可达优先"的吸带把上方候选无条件往下拉到 58% 线，拉下来就盖在图形上——
    /// 现在**拉进触达带的前提是拉完仍不碰让位框**（上方候选：整张卡底 ≤ 让位框上沿与旋转柄；
    /// 下方候选：整张卡顶 ≥ 让位框下沿）。上下都不行就改左右侧放；再不行才挑重叠少的一侧。
    /// </summary>
    private static CardSpot PlaceCard(in RectF avoid, in RectF viewport, float cardW, float totalH,
                                      float gap, float margin, float gripTop, float centeredX)
    {
        float vpMinY = viewport.IsEmpty ? float.MinValue : viewport.MinY + margin;
        float vpMaxY = viewport.IsEmpty ? float.MaxValue : viewport.MaxY - margin;
        bool frameLow = !viewport.IsEmpty
            && (avoid.MinY + avoid.MaxY) * 0.5f >= (viewport.MinY + viewport.MaxY) * 0.5f;
        float belowY = avoid.MaxY + gap;
        float aboveBottom = MathF.Min(avoid.MinY - gap, gripTop);
        float aboveY = aboveBottom - totalH;
        float reachTop = viewport.IsEmpty ? float.MinValue
            : viewport.MinY + (viewport.MaxY - viewport.MinY) * (1f - ReachBandRatio);
        float maxCardY = viewport.IsEmpty ? float.MaxValue : MathF.Max(vpMinY, vpMaxY - totalH);
        float minX = viewport.IsEmpty ? float.MinValue : viewport.MinX + margin;
        float maxX = viewport.IsEmpty ? float.MaxValue : viewport.MaxX - margin;

        bool noVp = viewport.IsEmpty;
        // 上方候选：拉进触达带的前提是拉完仍在让位框 + 旋转柄之上（不压图形）。
        float aboveFinal = aboveY < reachTop && reachTop + totalH <= aboveBottom + 0.01f ? reachTop : aboveY;
        // 下方候选：拉进触达带时仍须整张落在让位框下方。
        float belowFinal = belowY < reachTop && reachTop >= avoid.MaxY + gap - 0.01f ? reachTop : belowY;
        bool aboveOk = noVp || (aboveFinal >= vpMinY - 0.01f && aboveFinal + totalH <= vpMaxY + 0.01f);
        bool belowOk = noVp || (belowFinal >= vpMinY - 0.01f && belowFinal + totalH <= vpMaxY + 0.01f);
        if (aboveOk && (frameLow || !belowOk)) return new CardSpot(centeredX, aboveFinal, below: false);
        if (belowOk) return new CardSpot(centeredX, belowFinal, below: true);
        if (aboveOk) return new CardSpot(centeredX, aboveFinal, below: false);

        // 上下都放不下：改左右侧放（不与选区相交），优先空间更大的一侧。
        float leftX = avoid.MinX - gap - cardW, rightX = avoid.MaxX + gap;
        bool rightOk = rightX + cardW <= maxX + 0.01f, leftOk = leftX >= minX - 0.01f;
        if (rightOk || leftOk)
        {
            bool right = rightOk && (!leftOk || maxX - rightX >= leftX - minX);
            float sx = right ? MathF.Min(rightX, MathF.Max(minX, maxX - cardW)) : MathF.Max(leftX, minX);
            float sy = Math.Clamp((avoid.MinY + avoid.MaxY) * 0.5f - totalH * 0.5f, vpMinY, maxCardY);
            return new CardSpot(sx, sy, below: true);
        }
        // 实在放不下（对象比视口还大）：上下各夹进视口，取与让位框纵向重叠更少的那一侧。
        float cyA = Math.Clamp(aboveFinal, vpMinY, maxCardY);
        float cyB = Math.Clamp(belowFinal, vpMinY, maxCardY);
        return OverlapHeight(cyA, totalH, avoid) <= OverlapHeight(cyB, totalH, avoid)
            ? new CardSpot(centeredX, cyA, below: false)
            : new CardSpot(centeredX, cyB, below: true);
    }

    private static float OverlapHeight(float y, float h, in RectF r)
        => MathF.Max(0f, MathF.Min(y + h, r.MaxY) - MathF.Max(y, r.MinY));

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
                                         in RectF viewport, float margin)
    {
        int mi = FindItem(L, ContextItemId.MoreMath);
        if (mi < 0) return;
        var anchor = L.Rects[mi];
        var ov = OverflowItemsOf(kind);
        int n = Math.Min(ov.Length, ContextPanelLayout.MaxMoreRows);
        if (n <= 0) return;
        float pad = MorePopupPadLogical * dpi;
        float drh = MoreRowHeightLogical * dpi;
        float dw = MathF.Max(anchor.MaxX - anchor.MinX, MorePopupWidthLogical * dpi);
        float h = n * drh + pad * 2;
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
    }

    /// <summary>浮层定位：默认在锚点下方；下方放不下优先翻到上方，仍不行再夹进可见区（下拉 / 溢出弹层同一套）。</summary>
    private static void PlaceFloatingPopup(in RectF viewport, float margin, float gap, float w, float h,
                                           in RectF anchor, ref float x, ref float y)
    {
        if (viewport.IsEmpty) return;
        float minX = viewport.MinX + margin;
        x = Math.Clamp(x, minX, MathF.Max(minX, viewport.MaxX - margin - w));
        float yTop = viewport.MinY + margin;
        float yBot = viewport.MaxY - margin;
        if (y + h > yBot)
        {
            float dropAboveY = anchor.MinY - gap - h;
            if (dropAboveY >= yTop) y = dropAboveY;
            else y = MathF.Max(yTop, yBot - h);
        }
        y = Math.Clamp(y, yTop, MathF.Max(yTop, yBot - h));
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

}