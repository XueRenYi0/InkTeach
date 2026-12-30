// [职责] 三件圆锥曲线统一上下文面板的运行时状态（下拉/悬停/缓存/脏区记忆，不存档、不进撤销）。

using System.Numerics;

namespace InkEngine;

internal sealed class ConicPanelState
{
    /// <summary>下拉弹层是否打开（几何与当前对象绑定，选中对象变化时关闭）。</summary>
    public bool DropdownOpen;
    /// <summary>打开下拉弹层时的选中对象。</summary>
    public Stroke DropdownStroke;
    /// <summary>数学区「更多」溢出弹层是否打开（与下拉弹层互斥：开一个关另一个）。</summary>
    public bool MoreOpen;
    /// <summary>打开溢出弹层时的选中对象。</summary>
    public Stroke MoreStroke;
    /// <summary>阶段 2：「更多 → 图像变换 ▸」子面板是否打开。</summary>
    public bool FuncTransformOpen;
    /// <summary>打开图像变换子面板时的选中对象。</summary>
    public Stroke FuncTransformStroke;
    /// <summary>图像变换平移步长档位（运行期，不落盘、不进快照）：普通 0=1 / 1=0.5；三角 0=π/6 / 1=π/4 / 2=π/2。</summary>
    public int FuncTransformStepMode;
    /// <summary>M1 图像变换单卡手动拖拽偏移（画布坐标；运行期，不落盘、不进快照）。</summary>
    public Vector2 FuncTransformOffset;
    public bool FuncTransformDragging;
    /// <summary>M2 公式编辑器浮层手动拖拽偏移（画布坐标；运行期，不落盘、不进快照）。</summary>
    public Vector2 FuncExprOffset;
    public bool FuncExprDragging;
    /// <summary>浮层拖拽起点（画布坐标）与起手偏移（两个浮层互斥，共用一套拖动账）。</summary>
    public Vector2 PopupDragStartCanvas;
    public Vector2 PopupDragStartOffset;
    /// <summary>M2：自定义函数一体化公式编辑器状态（不落盘、不进快照；DirtyPrev 供脏区同步）。</summary>
    public readonly FuncExprEditorState FuncExprEditor = new();
    /// <summary>M2：公式编辑器打开期间是否借过焦点（关闭时归还）。</summary>
    public bool FuncExprEditorFocusBorrowed;
    /// <summary>双击已选中的自定义函数后，等松手未拖动再打开编辑器的待兑现状态。</summary>
    public bool FuncExprPendingEdit;
    public Stroke FuncExprPendingStroke;
    public Stroke FuncExprLastClickStroke;
    public double FuncExprLastClickMs;
    // ---- M3：含参自定义函数参数滑块运行时状态（不落盘、不进撤销）----
    /// <summary>是否正按住滑块轨道拖动参数。</summary>
    public bool ParamSliderDragging;
    /// <summary>拖动起手时的参数 a（抬笔提交一步撤销用）。</summary>
    public float ParamSliderStartA;
    /// <summary>正在拖动的对象。</summary>
    public Stroke ParamSliderStroke;
    /// <summary>参数往复动画是否播放。</summary>
    public bool ParamAnimPlaying;
    /// <summary>正在播放参数动画的对象。</summary>
    public Stroke ParamAnimStroke;
    /// <summary>动画上一帧时间戳（毫秒）。</summary>
    public long ParamAnimLastMs;
    /// <summary>动画方向：+1 向 +R，-1 向 -R。</summary>
    public int ParamAnimDir = 1;
    /// <summary>参数滑块副行悬停槽位（ParamSliderSlot，-1 = 无）。</summary>
    public int HoverParamSlot = -1;
    /// <summary>面板上悬停的条目（无 = None）。</summary>
    public ContextItemId HoverItem;
    /// <summary>下拉弹层里悬停的行（-1 = 无）。</summary>
    public int HoverDropdownRow = -1;
    /// <summary>溢出弹层里悬停的行（-1 = 无）。</summary>
    public int HoverMoreRow = -1;
    /// <summary>图像变换子面板里悬停的槽位（-1 = 无 / -2 = 空白）。</summary>
    public int HoverFuncTransform = -1;
    /// <summary>当前面板归属的选中对象（变化时自动清下拉/悬停）。</summary>
    public Stroke Owner;
    /// <summary>布局可见状态版本（演示态等改变时递增，缓存失效）。</summary>
    public int LayoutRevision;
    /// <summary>上一帧下拉弹层矩形（脏区补擦旧位置用；不给 Overlay 加私有字段）。</summary>
    public RectF DropdownDirtyPrev = RectF.Empty;
    /// <summary>上一帧溢出弹层矩形（脏区补擦旧位置用）。</summary>
    public RectF MoreDirtyPrev = RectF.Empty;
    /// <summary>上一帧图像变换子面板矩形（脏区补擦旧位置用）。</summary>
    public RectF FuncTransformDirtyPrev = RectF.Empty;
    /// <summary>上一帧演示叠加层外接（脏区补擦用）。</summary>
    public RectF DemoDirtyPrev = RectF.Empty;

    private readonly ContextPanelLayout _layout = new();
    private Stroke _layoutStroke;
    private PilotKind _layoutKind;
    private int _layoutDocVersion = int.MinValue;
    private float _layoutDpi;
    private RectF _layoutAabb = RectF.Empty;
    private RectF _layoutViewport = RectF.Empty;
    private int _layoutExtra = -1;
    private int _layoutRev = int.MinValue;
    private bool _layoutDropdown;
    private bool _layoutMore;
    private bool _layoutFuncTransform;
    private bool _layoutFuncExpr;
    private Vector2 _layoutFuncTransformOffset;
    private Vector2 _layoutFuncExprOffset;
    private int _layoutFuncExprTab;
    private int _layoutFuncExprPresetCount;
    private bool _layoutRotate;
    private RectF _layoutKeepOut = RectF.Empty;

    /// <summary>当前统一面板完整布局（缓存键含选区框/让位框/单位/视野/展开行，拖动时跟选区框）。</summary>
    public ContextPanelLayout LayoutNow(InkDocument doc, Stroke s, PilotKind kind, in RectF aabb,
                                        float dpi, in RectF viewport, int extraRows, int layoutRev,
                                        bool dropdownOpen, bool moreOpen, bool funcTransformOpen,
                                        bool funcExprOpen, int funcExprTab, int funcExprPresetCount,
                                        bool rotateVisible, in RectF keepOut)
    {
        bool same = _layoutStroke == s && _layoutKind == kind
                    && _layoutDocVersion == doc.Version
                    && MathF.Abs(_layoutDpi - dpi) < 1e-4f
                    && SameRect(_layoutAabb, aabb) && SameRect(_layoutViewport, viewport)
                    && SameRect(_layoutKeepOut, keepOut)
                    && _layoutExtra == extraRows && _layoutRev == layoutRev
                    && _layoutDropdown == dropdownOpen && _layoutMore == moreOpen
                    && _layoutFuncTransform == funcTransformOpen && _layoutRotate == rotateVisible
                    && _layoutFuncExpr == funcExprOpen && _layoutFuncExprTab == funcExprTab
                    && _layoutFuncExprPresetCount == funcExprPresetCount
                    && SamePoint(_layoutFuncTransformOffset, FuncTransformOffset)
                    && SamePoint(_layoutFuncExprOffset, FuncExprOffset);
        if (same) return _layout;
        UnifiedShapePanel.ComputeLayout(_layout, kind, aabb, dpi, viewport, extraRows, dropdownOpen,
                                        rotateVisible, moreOpen, keepOut, s, funcTransformOpen,
                                        funcExprOpen, funcExprTab, funcExprPresetCount,
                                        FuncTransformOffset, FuncExprOffset);
        _layoutStroke = s; _layoutKind = kind; _layoutDocVersion = doc.Version;
        _layoutDpi = dpi; _layoutAabb = aabb; _layoutViewport = viewport;
        _layoutKeepOut = keepOut;
        _layoutExtra = extraRows; _layoutRev = layoutRev;
        _layoutDropdown = dropdownOpen; _layoutMore = moreOpen;
        _layoutFuncTransform = funcTransformOpen; _layoutRotate = rotateVisible;
        _layoutFuncTransformOffset = FuncTransformOffset;
        _layoutFuncExpr = funcExprOpen; _layoutFuncExprTab = funcExprTab;
        _layoutFuncExprOffset = FuncExprOffset;
        _layoutFuncExprPresetCount = funcExprPresetCount;
        return _layout;
    }

    private readonly ContextPanelLayout _cardLayout = new();
    private int _cardDocVer = int.MinValue;
    private Stroke _cardStroke;
    private PilotKind _cardKind;
    private float _cardDpi;
    private RectF _cardAabb = RectF.Empty;
    private RectF _cardVp = RectF.Empty;
    private RectF _cardKeepOut = RectF.Empty;
    private int _cardExtra;
    private int _cardLayoutRev = int.MinValue;
    private RectF _cachedCardRect = RectF.Empty;

    /// <summary>统一面板卡片矩形的独立轻量缓存（给 SelectionBarCanvasRect 脏区/锚点用）。</summary>
    public RectF CardRectNow(int docVersion, Stroke s, PilotKind kind, in RectF aabb, float dpi,
                             in RectF viewport, int extraRows, bool rotateVisible, in RectF keepOut)
    {
        bool same = _cardStroke == s && _cardKind == kind && _cardDocVer == docVersion
                    && MathF.Abs(_cardDpi - dpi) < 1e-4f && _cardExtra == extraRows
                    && _cardLayoutRev == LayoutRevision
                    && SameRect(_cardAabb, aabb) && SameRect(_cardVp, viewport)
                    && SameRect(_cardKeepOut, keepOut);
        if (!same)
        {
            UnifiedShapePanel.ComputeLayout(_cardLayout, kind, aabb, dpi, viewport, extraRows, false,
                                            rotateVisible, false, keepOut, s, false);
            _cachedCardRect = _cardLayout.Card;
            _cardStroke = s; _cardKind = kind; _cardDocVer = docVersion;
            _cardDpi = dpi; _cardAabb = aabb; _cardVp = viewport; _cardKeepOut = keepOut;
            _cardExtra = extraRows;
            _cardLayoutRev = LayoutRevision;
        }
        return _cachedCardRect;
    }

    public void ClearFuncTransformOpen()
    {
        FuncTransformOpen = false;
        FuncTransformStroke = null;
        HoverFuncTransform = -1;
        FuncTransformOffset = Vector2.Zero;
        FuncTransformDragging = false;
    }

    /// <summary>M2 公式编辑器关闭 / 换选对象时：拖拽偏移与拖动状态归零（不落盘、不进快照）。</summary>
    public void ClearFuncExprOffset()
    {
        FuncExprOffset = Vector2.Zero;
        FuncExprDragging = false;
    }

    /// <summary>浮层已关闭（含外部直接 Close / 换选对象）时，兜底把两个浮层的手动拖拽偏移与拖动状态归零。</summary>
    public void ResetClosedPopupOffsets()
    {
        if (!FuncTransformOpen)
        {
            FuncTransformOffset = Vector2.Zero;
            FuncTransformDragging = false;
        }
        if (!FuncExprEditor.IsOpen)
        {
            FuncExprOffset = Vector2.Zero;
            FuncExprDragging = false;
        }
    }

    public void ClearHoverAndDropdown()
    {
        DropdownOpen = false;
        DropdownStroke = null;
        MoreOpen = false;
        MoreStroke = null;
        ClearFuncTransformOpen();
        HoverItem = ContextItemId.None;
        HoverDropdownRow = -1;
        HoverMoreRow = -1;
        HoverParamSlot = -1;
    }

    private static bool SameRect(in RectF a, in RectF b)
        => MathF.Abs(a.MinX - b.MinX) < 0.25f && MathF.Abs(a.MinY - b.MinY) < 0.25f
        && MathF.Abs(a.MaxX - b.MaxX) < 0.25f && MathF.Abs(a.MaxY - b.MaxY) < 0.25f;

    private static bool SamePoint(Vector2 a, Vector2 b)
        => MathF.Abs(a.X - b.X) < 0.05f && MathF.Abs(a.Y - b.Y) < 0.05f;
}
