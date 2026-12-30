// [职责] 选择手势 / 统一上下文面板交互（开关、下拉、更多溢出、立体面板动作与撤销）。
// [测试] --conicpaneltest / --unittest Axis2 / --unittest Solid2

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using InkLocalization;
using Vortice.Direct2D1;
using Vortice.Mathematics;


namespace InkEngine;

public partial class InkEngine
{
    // =====================================================================
    //  选择手势（框选工具 = 选择工具）
    // =====================================================================

    // ---- 拖动期收装饰（方案 A）与拖动预览（方案 B）------------------------

    /// <summary>
    /// 拖动 / 旋转手势里"装饰该收起来"吗（方案 A）。
    ///
    /// 三条判据：
    ///   · 正在拖（<see cref="SelDragging"/>）；
    ///   · **真的动过**（超过 <see cref="ClickToleranceLogical"/>）——单击一下不该闪；
    ///   · 是**移动或旋转** —— 缩放手势不收：拖某个手柄时另外几个手柄是有用的参照，
    ///     而光标也已经说明抓的是哪一个。
    ///
    /// 为什么可以收：按下那一刻指针就被 SetCapture 接管了，手柄与操作条
    /// **此刻根本点不中**，画着就是"看得见、点不到"。
    /// 注意：**脏区照旧算**（见 Overlay.ComputeTransientBounds），靠两帧回溯把
    /// 消失的那一块擦干净。
    ///
    /// 2026-09-18 补：**拖端点也收**。这时候手柄停在模型里（旧位置），
    /// 而临时几何已经跟着指针走了——留着那个柄会指着一条线上根本没有的点。
    /// 收起来之后画面里只剩"临时几何 + 倾斜角读数"，恰好是此刻唯一有用的两件东西。
    /// </summary>
    internal bool SelChromeCollapsed
        => SelDragging && _selDragMoved
        && (_dragIsMove || _dragHandle == SelHandle.Rotate || _vertexDragging);

    /// <summary>拖动预览在不在：手势进行中，而且真的有一批对象被摘出来了。</summary>
    internal bool DragPreviewActive => SelDragging && !_vertexDragging && _detachOrdered.Count > 0;

    /// <summary>
    /// 拖动时给当前对象画中心十字的条件：
    /// **单选的图形/图片、真的整体移动过**。缩放手柄、旋转、手写墨迹、多选都不画。
    /// </summary>
    internal bool SelectionCenterCrossVisible
        => !PassThrough && SelDragging && _selDragMoved && _dragIsMove && !_vertexDragging
           && Doc.Selected.Count == 1 && Doc.Selected[0].IsShape;

    /// <summary>拖动预览要画的那一批（按文档顺序，用 <see cref="DragPreviewMatrix"/> 变换）。</summary>
    internal IReadOnlyList<Stroke> DragPreviewStrokes => _detachOrdered;

    /// <summary>
    /// 拖动预览的实时变换（画布坐标），乘在对象**按下那一刻**的变换之上。
    ///
    /// 内容层那条老路会把对象变换成"按下时的变换 × 这个矩阵"，这里左乘的正是它，
    /// 所以两种画法应当像素一致（自检里有一条专门盯这件事）。
    /// </summary>
    internal Matrix3x2 DragPreviewMatrix => _selDragMatrix;

    /// <summary>这一条现在被摘出内容层了吗（内容层重画一块时要跳过它）。</summary>
    internal bool IsContentDetached(Stroke s) => _detachSet.Count > 0 && _detachSet.Contains(s);

internal bool UnifiedPanelActive
        => SelectionBarShown && !_textBoxEditing
           && UnifiedShapePanel.IsActiveSelection(Doc.Selected, out _, out _);

    internal bool UnifiedPanelSelectionActive => UnifiedPanelActive;

    /// <summary>。。ǰͳһ。。。。Ӧ。。。Ե。。。。ࣨ。。ѡ。。/。。。Ե㷵??None。。??/summary>
    internal PilotKind UnifiedPanelKindNow
        => UnifiedShapePanel.IsActiveSelection(Doc.Selected, out _, out var k) ? k : PilotKind.None;

    /// <summary>。。ǰͳһ。。岼。֣。。。。ơ。。。。С。。。ͣ。。。。。。ͬһ。ݣ。??/summary>
    internal ContextPanelLayout UnifiedPanelLayoutNow()
    {
        if (!UnifiedShapePanel.IsActiveSelection(Doc.Selected, out var s, out var kind)) return null;
        var frame = LiveSelectionFrame.CanvasAabb;
        bool funcExprOpen = ConicPanel.FuncExprEditor.IsOpen
                            && ReferenceEquals(ConicPanel.FuncExprEditor.Target, s);
        int funcExprTab = funcExprOpen ? ConicPanel.FuncExprEditor.ActiveTab : 0;
        int funcExprPresets = funcExprOpen ? ConicPanel.FuncExprEditor.PresetCount : 0;
        return ConicPanel.LayoutNow(Doc, s, kind, frame, FurnitureDpi,
                                    FurnitureViewport, UnifiedShapePanel.ExtraRowCount(s), ConicPanel.LayoutRevision,
                                    ConicPanel.DropdownOpen, ConicPanel.MoreOpen, ConicPanel.FuncTransformOpen,
                                    funcExprOpen, funcExprTab, funcExprPresets,
                                    SelectionHandles.RotateHandleVisible(s), UnifiedPanelKeepOut(s, frame));
    }

    /// <summary>
    /// 统一面板的"让位框"：选区框 ∪ 已点亮的辅助几何（坐标系 / 渐近线 / 演示叠加）的画布外接。
    /// 面板只按它让位，才不会盖住坐标轴、渐近线或演示三角形（2026-12-23 实机："悬浮条会把图像给覆盖住"）。
    /// 对象旋转时取变换后四角的外接（保守大框：宁可多让一点，也不压图形）。
    /// </summary>
    internal static RectF UnifiedPanelKeepOut(Stroke s, in RectF frame)
    {
        // 2026-12-23：试点曲线的让位框用 PanelKeepOutLocal——坐标系的范围恒计入（不管 ShowAxes），
        // 这样点「坐标系」开关时面板不会被往上顶 / 往下挤。
        // 2026-12-25：立体辅助几何（外接球 / 高线 / 对角线等）打开后也纳入让位框。
        var aux = ConicAuxGeometry.PanelKeepOutLocal(s);
        if (Stroke.IsSolid2Kind(s.Kind))
        {
            var solidAux = s.AuxLocalBounds();
            if (!solidAux.IsEmpty)
            {
                if (aux.IsEmpty) aux = solidAux;
                else aux.Add(solidAux);
            }
        }
        if (aux.IsEmpty) return frame;
        var r = frame;
        var m = s.Transform;
        Vector2 p0 = Vector2.Transform(new Vector2(aux.MinX, aux.MinY), m);
        Vector2 p1 = Vector2.Transform(new Vector2(aux.MaxX, aux.MinY), m);
        Vector2 p2 = Vector2.Transform(new Vector2(aux.MinX, aux.MaxY), m);
        Vector2 p3 = Vector2.Transform(new Vector2(aux.MaxX, aux.MaxY), m);
        r.Add(MathF.Min(MathF.Min(p0.X, p1.X), MathF.Min(p2.X, p3.X)),
              MathF.Min(MathF.Min(p0.Y, p1.Y), MathF.Min(p2.Y, p3.Y)));
        r.Add(MathF.Max(MathF.Max(p0.X, p1.X), MathF.Max(p2.X, p3.X)),
              MathF.Max(MathF.Max(p0.Y, p1.Y), MathF.Max(p2.Y, p3.Y)));
        return r;
    }

    /// <summary>。。ɫ。。。ȸ。。。。ê。㣺ͳһ。。弤。。ʱ。。ͳһ。。Ƭ。。。。。。。。ԭ。。。。。。??/summary>
    internal RectF SelectionPanelBarAnchor(in RectF aabb)
    {
        if (UnifiedPanelActive)
        {
            var L = UnifiedPanelLayoutNow();
            if (L != null && !L.Card.IsEmpty) return L.Card;
        }
        return SelectionHandles.BarRect(aabb, FurnitureDpi, FurnitureViewport,
                                        SelectionHandles.BarButtonCountFor(BarSurfaceNow));
    }

    /// <summary>。ص。ͳһ。。。。。。。。。。。㣨û。。。ǿղ。。。。。??/summary>
    internal bool HandleUnifiedPanelEscape()
    {
        if (ConicPanel.FuncExprEditor.IsOpen)
        {
            CloseFuncExprEditor();
            return true;
        }
        if (!(ConicPanel.MoreOpen || ConicPanel.FuncTransformOpen || ConicPanel.DropdownOpen)) return false;
        CloseUnifiedDropdown();
        return true;
    }

    internal void CloseUnifiedDropdown()
    {
        if (!ConicPanel.DropdownOpen && !ConicPanel.MoreOpen && !ConicPanel.FuncTransformOpen
            && ConicPanel.HoverDropdownRow < 0 && ConicPanel.HoverMoreRow < 0
            && ConicPanel.HoverFuncTransform < 0) return;
        ConicPanel.DropdownOpen = false;
        ConicPanel.DropdownStroke = null;
        ConicPanel.MoreOpen = false;
        ConicPanel.MoreStroke = null;
        ConicPanel.ClearFuncTransformOpen();
        ConicPanel.HoverDropdownRow = -1;
        ConicPanel.HoverMoreRow = -1;
        _dirty = true;
    }

    /// <summary>ÿ֡。。。ף。ѡ。ж。。。仯/。。。。。。。。ʱ。。。。。״̬。。。。ʾ̬。。。。。。ʱ。。。ƽ。。。。。??/summary>
    internal void StepConicPanel()
    {
        if (!UnifiedShapePanel.IsActiveSelection(Doc.Selected, out var s, out _))
        {
            if (ConicPanel.Owner is Stroke lost && lost.ConicDemoOn) ExitConicDemo(lost);
            if (ConicPanel.ParamAnimPlaying || ConicPanel.ParamAnimStroke != null) StopParamAnim();
            if (ConicPanel.DropdownOpen || ConicPanel.MoreOpen || ConicPanel.FuncTransformOpen
                || ConicPanel.FuncExprEditor.IsOpen
                || ConicPanel.HoverItem != ContextItemId.None
                || ConicPanel.HoverDropdownRow >= 0 || ConicPanel.HoverMoreRow >= 0
                || ConicPanel.HoverFuncTransform >= 0 || ConicPanel.HoverParamSlot >= 0
                || ConicPanel.Owner != null)
            {
                if (ConicPanel.FuncExprEditor.IsOpen) CloseFuncExprEditor();
                ConicPanel.DropdownOpen = false;
                ConicPanel.DropdownStroke = null;
                ConicPanel.MoreOpen = false;
                ConicPanel.MoreStroke = null;
                ConicPanel.ClearFuncTransformOpen();
                ConicPanel.HoverItem = ContextItemId.None;
                ConicPanel.HoverDropdownRow = -1;
                ConicPanel.HoverMoreRow = -1;
                ConicPanel.HoverParamSlot = -1;
                ConicPanel.Owner = null;
                _dirty = true;
            }
            return;
        }
        if (!ReferenceEquals(ConicPanel.Owner, s))
        {
            if (ConicPanel.Owner is Stroke prev && prev.ConicDemoOn) ExitConicDemo(prev);
            if (ConicPanel.ParamAnimStroke != null && !ReferenceEquals(ConicPanel.ParamAnimStroke, s))
                StopParamAnim();
            if (ConicPanel.FuncExprEditor.IsOpen
                && !ReferenceEquals(ConicPanel.FuncExprEditor.Target, s)) CloseFuncExprEditor();
            ConicPanel.Owner = s;
            ConicPanel.DropdownOpen = false;
            ConicPanel.DropdownStroke = null;
            ConicPanel.MoreOpen = false;
            ConicPanel.MoreStroke = null;
            ConicPanel.ClearFuncTransformOpen();
            ConicPanel.ClearFuncExprOffset();
            ConicPanel.HoverItem = ContextItemId.None;
            ConicPanel.HoverDropdownRow = -1;
            ConicPanel.HoverMoreRow = -1;
            ConicPanel.HoverParamSlot = -1;
            _dirty = true;
        }
        else if (ConicPanel.DropdownOpen && !ReferenceEquals(ConicPanel.DropdownStroke, s))
        {
            ConicPanel.DropdownOpen = false;
            ConicPanel.HoverDropdownRow = -1;
            _dirty = true;
        }
        else if (ConicPanel.MoreOpen && !ReferenceEquals(ConicPanel.MoreStroke, s))
        {
            ConicPanel.MoreOpen = false;
            ConicPanel.HoverMoreRow = -1;
            _dirty = true;
        }
        else if (ConicPanel.FuncTransformOpen && !ReferenceEquals(ConicPanel.FuncTransformStroke, s))
        {
            ConicPanel.ClearFuncTransformOpen();
            _dirty = true;
        }

        // 浮层关闭（含外部直接 Close）或换选对象后，拖拽偏移自动归零。
        ConicPanel.ResetClosedPopupOffsets();

        // 。。ʾ。。。。。。。。。。ʾ̬。Ҳ。。。ʱÿ֡。ƽ。。。。。д。ĵ。 / 。。ʷ。。ֻ。ػ。。。ʾ。。。。。。。??
        // M3：含参自定义函数参数滑块往复动画（纯运行态；取消选中 / 面板收起时自动停播）。
        if (ConicPanel.ParamAnimPlaying && ReferenceEquals(ConicPanel.ParamAnimStroke, s)
            && !BarDrawnCollapsed)
            AdvanceParamAnim(s);
        else if (ConicPanel.ParamAnimStroke != null
                 && (!ReferenceEquals(ConicPanel.ParamAnimStroke, s) || BarDrawnCollapsed))
            StopParamAnim();

        // 演示态推进：7 类初等函数 + 正弦/余弦走统一描点/五点作图演示，其余圆锥曲线走原 ConicDemo。
        if (s.ConicDemoOn)
        {
            if (s.ConicDemoPlaying)
            {
                double now = NowMs;
                if (s.ConicDemoLastMs <= 0) s.ConicDemoLastMs = now;
                float dt = (float)Math.Clamp((now - s.ConicDemoLastMs) / 1000.0, 0.0, 0.05);
                s.ConicDemoLastMs = now;
                if (dt > 0f)
                {
                    if (ElemFuncDemo.Handles(s)) ElemFuncDemo.Advance(s, dt);
                    else ConicDemo.Advance(s, dt);
                    _dirty = true;
                }
            }
            else s.ConicDemoLastMs = 0;
        }
    }

    /// <summary>
    /// ͳһ。。尴。·。。。。。。。??true = 。。ΰ。。±。。。。。。。ѡ。。㵯。。/。。Ƭ。ⷵ??false??
    /// 。ɵ。。÷。。。。。。。ԭ。。。。。ֱ。/。϶。/。。ѡ。。。。。。رղ。。。ֵ。。??
    /// </summary>
    internal bool TryClickUnifiedPanel(float x, float y, in SelectionFrame frame, in RectF aabb)
    {
        if (!UnifiedPanelActive) return false;
        var s = Doc.Selected[0];
        var kind = UnifiedShapePanel.KindOf(s);
        var L = UnifiedPanelLayoutNow();

        // M2：自定义函数一体化公式编辑器浮层优先：浮层内点击按槽位处理；点浮层外先关闭再照常分流。
        if (ConicPanel.FuncExprEditor.IsOpen)
        {
            if (!L.FuncExprEditorPopup.IsEmpty && L.FuncExprEditorPopup.Contains(x, y))
                return HandleFuncExprEditorClick(L, x, y);
            CloseFuncExprEditor();
        }

        // 阶段 2：「更多 → 图像变换 ▸」紧凑浮层：命中槽位立即生效并一步撤销（浮层保持打开可连点）；
        // 非可点击槽位 / 顶部与区头空白按下则拖动挪位（运行态，不落盘、不进撤销）。
        if (!L.FuncTransformPopup.IsEmpty && L.FuncTransformPopup.Contains(x, y))
            return HandleFuncTransformPopupPress(s, L, x, y);

        // 1) 下拉弹层：命中某行就应用该档位（弹层保持打开或按业务关闭）。
        if (!L.DropdownPopup.IsEmpty && L.DropdownPopup.Contains(x, y))
        {
            int row = UnifiedShapePanel.DropdownRowAt(L, x, y);
            if (row >= 0) ApplyUnifiedDropdownOption(s, kind, row);
            return true;                     // 。。。。。。հ。Ҳ。。。ѣ。。。。。。??
        }

        // 1.2) 数学区「更多」溢出弹层：命中哪一行就切哪个辅助显示项（弹层保持打开，可连点）。
        //      最底部「设为默认样式」：保存后关闭弹层并提示。
        if (!L.MorePopup.IsEmpty && L.MorePopup.Contains(x, y))
        {
            if (UnifiedShapePanel.MoreFooterAt(L, x, y))
                ApplyUnifiedMoreRow(s, L, UnifiedShapePanel.MoreFooterHoverRow);
            else
            {
                int mrow = UnifiedShapePanel.MoreRowAt(L, x, y);
                if (mrow >= 0) ApplyUnifiedMoreRow(s, L, mrow);
            }
            return true;
        }

        // M3：含参自定义函数参数滑块副行（播放 / 步进 / 量程 / 轨道），优先于卡片空白命中。
        if (UnifiedShapePanel.HasParamRow(s) && !L.ExtraRect.IsEmpty && L.ExtraRect.Contains(x, y))
            return HandleParamRowClick(s, L, x, y);

        // 1.5) 演示展开第二行：播放/暂停、换支
        if (s.ConicDemoOn && !L.ExtraRect.IsEmpty && L.ExtraRect.Contains(x, y))
        {
            if (ConicDemo.PlayRect(L, FurnitureDpi).Contains(x, y))
            {
                s.ConicDemoPlaying = !s.ConicDemoPlaying;
                s.ConicDemoLastMs = 0;
            }
            else
            {
                var sr = ConicDemo.SwapRect(L, FurnitureDpi);
                if (!sr.IsEmpty && sr.Contains(x, y))
                {
                    s.ConicDemoBranch = (s.ConicDemoBranch + 1) & 1;
                    s.ConicDemoParam = 0.82f;
                }
            }
            _dirty = true;
            return true;
        }

        // 2) 。。Ƭ。。。。??/ 。հ。
        var hit = UnifiedShapePanel.HitTest(L, x, y);
        if (hit.Kind == ContextHitKind.CardItem)
        {
            bool isMoreBtn = hit.Item == ContextItemId.MoreMath;
            bool isDir = UnifiedShapePanel.KindOf(hit.Item) == ContextItemKind.Dropdown;
            if (ConicPanel.DropdownOpen && !isDir) { ConicPanel.DropdownOpen = false; ConicPanel.HoverDropdownRow = -1; }
            if (ConicPanel.MoreOpen && !isMoreBtn)
            {
                ConicPanel.MoreOpen = false;
                ConicPanel.MoreStroke = null;
                ConicPanel.HoverMoreRow = -1;
                ConicPanel.ClearFuncTransformOpen();
            }
            // 通用「⋯」自己的菜单由 RunBarButton(More) 开关（需要保留旧态才能再点收起）；
            // 点面板上其他任何按钮都把「⋯」菜单收掉，避免和数学弹层叠在一起。
            if (hit.Item != ContextItemId.GenericMore) CloseSelectionMenu();
            return RunUnifiedItemClick(s, kind, hit.Item, frame, aabb);
        }
        if (hit.Kind == ContextHitKind.CardBlank) return true;

        // 3) 。。Ƭ。뵯。。。⣺。ر。。。。。。。。。У。。。。ⲻ。。ֵ。。
        if (ConicPanel.DropdownOpen || ConicPanel.MoreOpen || ConicPanel.FuncTransformOpen) CloseUnifiedDropdown();
        return false;
    }

    /// <summary>
    /// 进入"演示定义"：先改运行态（<see cref="ConicDemo.Enter"/>），再让内容层把这条对象
    /// 压过的分块作废重烘——演示态是纯运行态（只动 <c>Revision</c>、不动 <c>Doc.Version</c>），
    /// 而内容层分块只在 <c>Doc.Version</c> 变了时才消费脏区（见 Overlay.SyncTiles）。
    /// </summary>
    internal void EnterConicDemo(Stroke s)
    {
        if (s == null) return;
        if (ElemFuncDemo.Handles(s)) ElemFuncDemo.Enter(s);
        else ConicDemo.Enter(s);
        InvalidateConicDemoContent(s);
    }

    /// <summary>退出"演示定义"：恢复持久开关（只看字段），并让内容层重烘这条对象的分块。</summary>
    internal void ExitConicDemo(Stroke s)
    {
        if (s == null) return;
        if (ElemFuncDemo.Handles(s)) ElemFuncDemo.Exit(s);
        else ConicDemo.Exit(s);
        InvalidateConicDemoContent(s);
    }

    /// <summary>
    /// 演示态下这条对象要重烘的内容层范围 = 主体 ∪ 全部辅助几何（含演示强制点亮的焦点三角形 /
    /// 准线），外扩一点余量。
    ///
    /// 2026-12-23 实机：进/退演示、拖完 P 松手都只 <c>s.InvalidateMetrics()</c>（Revision++），
    /// 内容层分块里留着旧像素——拖 P 时起手那一刻这条对象被摘出内容层、块里已没有它，松手
    /// 又不重烘，屏幕上就只剩叠加层的三角形、椭圆本体没了；再点一下空白退出演示，连三角形
    /// 也收掉，整条曲线彻底消失。走 <see cref="InkDocument.InvalidateContent"/> 才会抬
    /// <c>Doc.Version</c> 真正触发重烘。
    /// </summary>
    internal void InvalidateConicDemoContent(Stroke s)
    {
        if (s == null) return;
        var r = s.PaddedBounds;
        r.Add(ElemFuncDemo.Handles(s)
            ? ElemFuncDemo.BoundsCanvas(s, DpiScale)
            : ConicDemo.BoundsCanvas(s, DpiScale));
        Doc.InvalidateContent(r);
    }

    private bool RunUnifiedItemClick(Stroke s, PilotKind kind, ContextItemId id,
                                     in SelectionFrame frame, in RectF aabb)
    {
        switch (UnifiedShapePanel.KindOf(id))
        {
            case ContextItemKind.Collapse:
                CloseUnifiedDropdown();
                RunBarButton(SelBarButton.Collapse, frame, aabb);
                return true;
            case ContextItemKind.Separator:
                return true;
            case ContextItemKind.Generic:
                CloseUnifiedDropdown();
                RunBarButton(UnifiedShapePanel.GenericButtonOf(id), frame, aabb);
                return true;
            case ContextItemKind.Dropdown:
            {
                ContextItemId want = UnifiedShapePanel.DropdownItemFor(kind);
                if (id != want) return true;
                ConicPanel.DropdownOpen = !ConicPanel.DropdownOpen;
                ConicPanel.DropdownStroke = ConicPanel.DropdownOpen ? s : null;
                ConicPanel.HoverDropdownRow = -1;
                ConicPanel.ClearFuncTransformOpen();
                if (ConicPanel.DropdownOpen)
                {
                    ConicPanel.MoreOpen = false;
                    ConicPanel.MoreStroke = null;
                    ConicPanel.HoverMoreRow = -1;
                }
                _dirty = true;
                return true;
            }
            case ContextItemKind.More:
            {
                // 数学区「更多」：从悬浮条上再展开的一层小面板（不常用的辅助显示项收在里面）。
                ConicPanel.MoreOpen = !ConicPanel.MoreOpen;
                ConicPanel.MoreStroke = ConicPanel.MoreOpen ? s : null;
                ConicPanel.HoverMoreRow = -1;
                ConicPanel.ClearFuncTransformOpen();
                if (ConicPanel.MoreOpen)
                {
                    ConicPanel.DropdownOpen = false;
                    ConicPanel.DropdownStroke = null;
                    ConicPanel.HoverDropdownRow = -1;
                }
                _dirty = true;
                return true;
            }
            case ContextItemKind.Demo:
            {
                // 。。ʾ。。。壺。。ʱ。。ʾ̬。。。。。。。。。。。。。。。ĳ־ÿ。。أ。ֻ。。。。。。չ。。。в。。。??
                if (s.ConicDemoOn) ExitConicDemo(s); else EnterConicDemo(s);
                ConicPanel.LayoutRevision++;
                _dirty = true;
                return true;
            }
            case ContextItemKind.Toggle:
                ApplyToggleProp(s, id);
                return true;
            case ContextItemKind.Action:
                ApplySolidAction(s, id);
                return true;
            default:
                return true;
        }
    }

    /// <summary>统一面板的动作按钮（长方体「正方体」/ 空间坐标系「标准斜二测 135°」）：一步撤销 / 重做。</summary>
    private void ApplySolidAction(Stroke s, ContextItemId id)
    {
        if (s == null) return;
        if (id == ContextItemId.SaveAsDefault)
        {
            ApplySaveAsDefault(s);
            return;
        }
        if (id == ContextItemId.FuncEditExpr)
        {
            EditCustomFuncExpr(s);
            return;
        }
        if (id == ContextItemId.FuncTransform)
        {
            ToggleFuncTransformPanel(s);
            return;
        }
        if (id == ContextItemId.SpaceStandard135 && s.Kind == StrokeKind.SpaceCoordinate)
        {
            var spaceAct = new SetSpaceCoordStandard135Action(s);
            if (!spaceAct.HasChange) return;
            spaceAct.Redo(Doc);
            Doc.CommitInteractive(spaceAct);
            _dirty = true;
            return;
        }
        if (id is ContextItemId.SolidTriPresetRegular or ContextItemId.SolidTriPresetLateralPerp
                or ContextItemId.SolidTriPresetWallCorner or ContextItemId.SolidTriPresetSidePerp)
        {
            if (s.Kind != StrokeKind.Pyramid || s.PrismSidesClamped != 3) return;
            var preset = id switch
            {
                ContextItemId.SolidTriPresetLateralPerp => Stroke.TriPyramidPreset.LateralPerpendicular,
                ContextItemId.SolidTriPresetWallCorner => Stroke.TriPyramidPreset.WallCorner,
                ContextItemId.SolidTriPresetSidePerp => Stroke.TriPyramidPreset.SideFacePerpendicular,
                _ => Stroke.TriPyramidPreset.Regular,
            };
            var next = s.TriPyramidPresetPointsLocal(preset);
            if (next.Length < 3 || SameLocalPoints(s, next)) return;
            var presetAct = new SetStrokeGeometryAction(s, next);
            presetAct.Redo(Doc);
            Doc.CommitInteractive(presetAct);
            _dirty = true;
            return;
        }
        if (id is ContextItemId.TriangleRegRight or ContextItemId.TriangleRegIsosceles
                or ContextItemId.TriangleRegEquilateral)
        {
            if (s.Kind != StrokeKind.Triangle) return;
            var regKind = id switch
            {
                ContextItemId.TriangleRegIsosceles => TriangleRegularizeKind.Isosceles,
                ContextItemId.TriangleRegEquilateral => TriangleRegularizeKind.Equilateral,
                _ => TriangleRegularizeKind.Right,
            };
            var next = s.TriangleRegularizePointsLocal(regKind);
            if (next == null || next.Length < 3 || SameLocalPoints(s, next)) return;
            var regAct = new SetStrokeGeometryAction(s, next);
            regAct.Redo(Doc);
            Doc.CommitInteractive(regAct);
            _dirty = true;
            return;
        }
        if (id != ContextItemId.SolidCuboidRegularize || s.Kind != StrokeKind.Cuboid) return;
        var act = new SetCuboidRegularizeAction(s);
        if (!act.HasChange) return;
        act.Redo(Doc);
        Doc.CommitInteractive(act);
        _dirty = true;
    }

    private static bool SameLocalPoints(Stroke s, IReadOnlyList<Vector2> pts)
    {
        if (s.Points.Count != pts.Count) return false;
        for (int i = 0; i < pts.Count; i++)
        {
            var p = s.Points[i];
            if (Vector2.Distance(new Vector2(p.X, p.Y), pts[i]) > 1e-3f) return false;
        }
        return true;
    }

    /// <summary>
    /// 切一个辅助显示开关（坐标系 / 渐近线 / 焦点三角形 / 焦点 / 准线）——面板上的图标按钮
    /// 和「更多」溢出弹层的行都走这一条。演示期间被强制显示的项（椭圆/双曲线焦点三角形、
    /// 抛物线焦点/准线）在演示里几何始终显示，但点击仍切它的持久开关：点一下 = 勾成常驻，
    /// 退出演示后保留；再点一下 = 取消常驻，演示期间仍由演示强制显示（灰勾 · 演示）。
    /// </summary>
    private void ApplyToggleProp(Stroke s, ContextItemId id)
    {
        // 数轴区间形态：三个互斥选项（有界 / 左射线 / 右射线）直接切到目标档，不做布尔取反。
        if (id is ContextItemId.NumberModeBounded or ContextItemId.NumberModeLeftRay
                or ContextItemId.NumberModeRightRay)
        {
            int want = id == ContextItemId.NumberModeLeftRay ? 1
                     : id == ContextItemId.NumberModeRightRay ? 2 : 0;
            if (s.NumberIntervalMode == want) return;
            var modeAct = new SetConicPropAction(s, SetConicPropAction.Prop.NumberIntervalMode, want);
            if (modeAct.HasChange)
            {
                modeAct.Redo(Doc);
                Doc.CommitInteractive(modeAct);
                _dirty = true;
            }
            return;
        }
        if (id == ContextItemId.AxesGrid)
        {
            // 2026-12-23：网格在「更多」里；想开网格但坐标系没开时，先把坐标系打开（多一步撤销），
            // 不然勾了没反应像坏了。
            bool wantGrid = !UnifiedShapePanel.IsToggleOn(s, id);
            if (wantGrid && !s.ShowAxes)
            {
                var axesAct = new SetConicPropAction(s, SetConicPropAction.Prop.ShowAxes, true);
                if (axesAct.HasChange) { axesAct.Redo(Doc); Doc.CommitInteractive(axesAct); }
            }
            var gridAct = new SetConicPropAction(s, SetConicPropAction.Prop.AxesGrid, wantGrid);
            if (gridAct.HasChange)
            {
                gridAct.Redo(Doc);
                Doc.CommitInteractive(gridAct);
                _dirty = true;
            }
            return;
        }
        // 立体视角 3 档：互斥单选（标准 / 偏左 / 偏右），一步撤销。
        if (id is ContextItemId.SolidViewStandard or ContextItemId.SolidViewLeft or ContextItemId.SolidViewRight)
        {
            int want = id == ContextItemId.SolidViewLeft ? 1 : id == ContextItemId.SolidViewRight ? 2 : 0;
            int currentView = s.Solid2Schema ? s.SolidViewIndex : 0;
            if (currentView == want) return;
            var viewAct = new SetConicPropAction(s, SetConicPropAction.Prop.SolidView, want + 1);
            if (viewAct.HasChange)
            {
                viewAct.Redo(Doc);
                Doc.CommitInteractive(viewAct);
                _dirty = true;
            }
            return;
        }
        var prop = TogglePropOf(s, id);
        if (prop == null) return;
        bool next = !UnifiedShapePanel.IsToggleOn(s, id);
        var act = new SetConicPropAction(s, prop.Value, next);
        if (act.HasChange)
        {
            act.Redo(Doc);
            Doc.CommitInteractive(act);
            _dirty = true;
        }
    }

    /// <summary>「更多」底部「设为默认样式」：保存当前开关组合到同 StrokeKind，关闭弹层并轻提示；全关 = 清除恢复极简默认。</summary>
    private void ApplySaveAsDefault(Stroke s)
    {
        if (s == null) return;
        bool remembered = ShapeDefaultPrefs.SaveFrom(s);
        string name = ShapeDefaultPrefs.NameOf(s.Kind);
        CloseUnifiedDropdown();
        ShowToast(remembered ? $"已记住「{name}」的默认显示开关" : $"已恢复「{name}」极简默认");
        _dirty = true;
    }

    /// <summary>自定义函数主行「编辑公式」：打开一体化公式编辑器浮层（Direct2D 软键盘 + 实体键盘直通 + 母图模板）。</summary>
    internal void EditCustomFuncExpr(Stroke s)
    {
        if (s == null || s.Kind != StrokeKind.CustomFunc) return;
        OpenFuncExprEditor(s);
    }

    /// <summary>点了「更多」溢出弹层的第 <paramref name="row"/> 行：开关项切开关、动作项执行动作（弹层保持打开，可连点）。</summary>
    private void ApplyUnifiedMoreRow(Stroke s, ContextPanelLayout L, int row)
    {
        if (row == UnifiedShapePanel.MoreFooterHoverRow)
        {
            ApplySolidAction(s, ContextItemId.SaveAsDefault);
            return;
        }
        if (row < 0 || row >= L.MoreCount) return;
        var id = L.MoreIds[row];
        var kind = UnifiedShapePanel.KindOf(id);
        if (kind == ContextItemKind.Action)
        {
            ApplySolidAction(s, id);
            return;
        }
        if (kind != ContextItemKind.Toggle) return;
        ApplyToggleProp(s, id);
    }

    private static SetConicPropAction.Prop? TogglePropOf(Stroke s, ContextItemId id) => id switch
    {
        ContextItemId.ConicFocalChord => SetConicPropAction.Prop.FuncShowInterval,
        ContextItemId.Asymptote => SetConicPropAction.Prop.ShowAsymptotes,
        ContextItemId.FocusTriangle => s.Kind == StrokeKind.Hyperbola
            ? SetConicPropAction.Prop.HyperbolaFocusTriangle : SetConicPropAction.Prop.FocusTriangle,
        ContextItemId.Axes => SetConicPropAction.Prop.ShowAxes,
        ContextItemId.AxesGrid => SetConicPropAction.Prop.AxesGrid,
        ContextItemId.Focus => SetConicPropAction.Prop.ParabolaShowFocus,
        ContextItemId.Directrix => SetConicPropAction.Prop.ParabolaShowDirectrix,
        ContextItemId.Definition => SetConicPropAction.Prop.ParabolaShowDefinition,
        ContextItemId.FuncAreaRect => SetConicPropAction.Prop.FuncShowAreaRect,
        ContextItemId.FuncInverse => SetConicPropAction.Prop.FuncShowInverse,
        ContextItemId.FuncFourCompare => SetConicPropAction.Prop.FuncShowFourCompare,
        ContextItemId.FuncFormula => SetConicPropAction.Prop.FuncShowFormula,
        ContextItemId.FuncInterval => SetConicPropAction.Prop.FuncShowInterval,
        ContextItemId.FuncTangent => SetConicPropAction.Prop.FuncShowTangent,
        ContextItemId.FuncDerivative => SetConicPropAction.Prop.CustomFuncShowDerivative,
        ContextItemId.FuncCriticalPoints => SetConicPropAction.Prop.CustomFuncShowCriticalPoints,
        ContextItemId.FuncScanLine => SetConicPropAction.Prop.CustomFuncShowScanLine,
        ContextItemId.TrigKeyPoints => SetConicPropAction.Prop.FocusTriangle,
        ContextItemId.CoordGrid => SetConicPropAction.Prop.AxesGrid,
        ContextItemId.CoordTicks or ContextItemId.NumberTicks => SetConicPropAction.Prop.AxisTicks,
        ContextItemId.CoordTickLabels => SetConicPropAction.Prop.AxisTickLabels,
        ContextItemId.NumberTickLabels => SetConicPropAction.Prop.NumberTickLabels,
        ContextItemId.CoordRefYX => SetConicPropAction.Prop.CoordRefYX,
        ContextItemId.CoordQuadrants => SetConicPropAction.Prop.CoordQuadrants,
        ContextItemId.CoordComplex => SetConicPropAction.Prop.CoordComplex,
        ContextItemId.NumberInterval => SetConicPropAction.Prop.NumberInterval,
        ContextItemId.NumberLeftClosed => SetConicPropAction.Prop.NumberLeftClosed,
        ContextItemId.NumberRightClosed => SetConicPropAction.Prop.NumberRightClosed,
        // 空间坐标系开关（复用 SpaceCoordinate 未用持久位，见 Model.Stroke.Curves.cs 映射表）。
        ContextItemId.SpaceLabels => SetConicPropAction.Prop.SpaceLabels,
        ContextItemId.SpaceXoyPlane => SetConicPropAction.Prop.SpaceXoyPlane,
        ContextItemId.SpaceNegAxes => SetConicPropAction.Prop.SpaceNegAxes,
        ContextItemId.SpaceUnitTicks => SetConicPropAction.Prop.SpaceUnitTicks,
        // 立体辅助开关：复用立体未使用持久位（见 Model.Stroke.Solid2.cs 映射表）。
        ContextItemId.SolidHeight or ContextItemId.SolidBodyDiagonal or ContextItemId.SolidSectionCircle
            => SetConicPropAction.Prop.ShowAsymptotes,
        ContextItemId.SolidBaseDiag or ContextItemId.SolidFaceDiagonal or ContextItemId.SolidAxialSection
            => SetConicPropAction.Prop.ParabolaShowDefinition,
        ContextItemId.SolidCircumsphere => SetConicPropAction.Prop.FuncShowFormula,
        ContextItemId.SolidEdgeMidpoints or ContextItemId.SolidLateralNet
            => SetConicPropAction.Prop.FuncShowInverse,
        // 平面几何 2.0（三角形 / 圆）辅助开关：复用既有持久位（见 Model.Stroke.PlaneGeom2.cs 映射表）。
        ContextItemId.TriangleAltitude or ContextItemId.CircleCenterDiameter
            => SetConicPropAction.Prop.ShowAsymptotes,
        ContextItemId.TriangleCircumcircle or ContextItemId.CircleTangent
            => SetConicPropAction.Prop.FuncShowFormula,
        ContextItemId.TriangleMedian or ContextItemId.CircleChord
            => SetConicPropAction.Prop.ParabolaShowDefinition,
        ContextItemId.TriangleBisector or ContextItemId.CircleInscribedAngle
            => SetConicPropAction.Prop.FuncShowInverse,
        ContextItemId.TriangleIncircle => SetConicPropAction.Prop.FuncShowInterval,
        ContextItemId.TriangleAnnotate => SetConicPropAction.Prop.FocusTriangle,
        // P2 阶段 2：单位圆 / 正态分布辅助开关（复用既有持久位，见 Model.Stroke.UnitCircle.cs 映射表）。
        ContextItemId.UnitTrigLines => SetConicPropAction.Prop.ShowAsymptotes,
        ContextItemId.UnitUseRadian => SetConicPropAction.Prop.ParabolaShowDefinition,
        ContextItemId.UnitSpecialAngles => SetConicPropAction.Prop.FuncShowFormula,
        ContextItemId.UnitQuadrantSigns => SetConicPropAction.Prop.FuncShowInverse,
        ContextItemId.UnitCoordLabel or ContextItemId.NormalSigma3 => SetConicPropAction.Prop.FocusTriangle,
        ContextItemId.NormalAxis => SetConicPropAction.Prop.FuncShowAreaRect,
        ContextItemId.NormalInterval => SetConicPropAction.Prop.FuncShowInterval,
        ContextItemId.VertexLabels => SetConicPropAction.Prop.ShowVertexLabels,
        _ => null,
    };

    private void ApplyUnifiedDropdownOption(Stroke s, PilotKind kind, int row)
    {
        if (kind == PilotKind.None) return;
        if (UnifiedShapePanel.DropdownOptionCount(kind) <= 0) return;
        if (kind == PilotKind.SolidPrism)
        {
            int sides = Math.Clamp(row + Stroke.MinPrismSides, Stroke.MinPrismSides, Stroke.MaxPrismSides);
            if (s.PrismSidesClamped != sides)
            {
                var sideAct = new SetConicPropAction(s, SetConicPropAction.Prop.PrismSides, sides);
                if (sideAct.HasChange)
                {
                    sideAct.Redo(Doc);
                    Doc.CommitInteractive(sideAct);
                    _dirty = true;
                }
            }
            ConicPanel.DropdownOpen = true;
            _dirty = true;
            return;
        }
        if (UnifiedShapePanel.IsElemFuncPilot(kind))
        {
            int count = UnifiedShapePanel.DropdownOptionCount(kind);
            if (row < 0 || row >= count) return;
            float funcNext = UnifiedShapePanel.DropdownOptionValue(kind, row);
            float cur = ElemFuncGeometry.EffectiveParam(s);
            if (float.IsFinite(funcNext) && MathF.Abs(funcNext - cur) > 1e-4f)
            {
                var act = new SetStrokeGeometryAction(s, ConicAuxGeometry.CopyPoints(s), null, null, null, funcNext);
                act.Redo(Doc);
                Doc.CommitInteractive(act);
            }
            ConicPanel.DropdownOpen = false;
            ConicPanel.DropdownStroke = null;
            ConicPanel.HoverDropdownRow = -1;
            _dirty = true;
            return;
        }
        var axis = UnifiedShapePanel.DropdownOptionAxis(kind, row);
        var next = Stroke.NormalizeAxis(s.Kind, axis);
        if (next == s.EffectiveAxis) return;      // 。。ǰ。。。。。ֵ。。。。。㱣。ִ。
        if (kind == PilotKind.Hyperbola)
        {
            var pts = ConicAuxGeometry.HyperbolaAxisSwitchPoints(s, next);
            var act = new SetConicGeometryAction(s, pts, next);
            act.Redo(Doc);
            Doc.CommitInteractive(act);
        }
        else if (kind == PilotKind.Parabola)
        {
            var pts = ConicAuxGeometry.ParabolaAxisSwitchPoints(s, next);
            var act = new SetConicGeometryAction(s, pts, next);
            act.Redo(Doc);
            Doc.CommitInteractive(act);
        }
        ConicPanel.DropdownOpen = true;             // 。л。。󱣳ִ򿪲。ˢ。µ。ǰֵ。。。ƻ。 。。8.2??
        _dirty = true;
    }

    internal void OpenFuncExprEditor(Stroke s) => FuncExprEditorHost.Open(this, s); internal void CloseFuncExprEditor() => FuncExprEditorHost.Close(this); internal void CommitFuncExprEditor() => FuncExprEditorHost.Commit(this); internal bool HandleFuncExprEditorClick(in ContextPanelLayout L, float x, float y) => FuncExprEditorHost.HandleClick(this, in L, x, y); private Stroke HitCustomFuncFormulaLabel(float x, float y) => FuncExprEditorHost.HitFormulaLabel(this, x, y); private void ArmFuncExprEditOnDoubleClick(Stroke s) => FuncExprEditorHost.ArmDoubleClick(this, s);
}
