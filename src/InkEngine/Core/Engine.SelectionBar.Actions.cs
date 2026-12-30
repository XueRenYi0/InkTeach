// [职责] 操作条按钮动作分发（RunBarAction / RunBarButton）。
// [测试] --seltest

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
    private void RunBarAction(int index, in SelectionFrame frame, in RectF aabb)
        => RunBarButton(SelectionHandles.BarButtonOf(index, BarSurfaceNow), frame, aabb);

    /// <summary>AI 动作统一分发（主区点击 / 下拉菜单点选共用，确保行为只写一份）。</summary>
    internal void RunAiAction(AiActionId id)
    {
        switch (id)
        {
            case AiActionId.RecognizeText:
                RecognizeToTextBoxFromUi();
                break;
            case AiActionId.RecognizeCard:
                RecognizeImageCardFromUi();
                break;
            case AiActionId.RecognizePlot:
                RecognizePlotFromUi();
                break;
            case AiActionId.VariantQuestion:
                StartAiTeachingFromUi(stepHint: false);
                break;
            case AiActionId.StepHint:
                StartAiTeachingFromUi(stepHint: true);
                break;
        }
        _dirty = true;
    }

    /// <summary>切换 AI 下拉菜单（右箭头区点击）。</summary>
    internal void ToggleAiMenu()
    {
        CloseCustomColor();
        SelPanelOpen = SelPanel.None;
        if (SelAiMenuOpen) CloseSelectionMenu();
        else OpenSelectionMenu(ai: true);
        _dirty = true;
    }

    /// <summary>点了 AI 下拉菜单某一行：记住默认动作 → 落盘 → 关菜单 → 立刻执行。</summary>
    internal void RunAiMenuRow(int row)
    {
        var kind = AiMenuKindNow;
        var items = AiRegistry.ItemsFor(kind);
        if (row < 0 || row >= items.Length) return;
        var spec = items[row];
        AiState.SetActive(kind, spec.Id);
        CloseSelectionMenu();
        RunAiAction(spec.Id);
    }

    /// <summary>「图像变换」单卡浮层开关：打开时自动收起「更多」与下拉，避免双卡并排遮挡曲线。</summary>
    private void ToggleFuncTransformPanel(Stroke s)
    {
        if (s == null || !ElemFuncTransform.Supports(s.Kind)) return;
        bool wasOpen = ConicPanel.FuncTransformOpen && ReferenceEquals(ConicPanel.FuncTransformStroke, s);
        if (!wasOpen)
        {
            ConicPanel.MoreOpen = false;
            ConicPanel.MoreStroke = null;
            ConicPanel.HoverMoreRow = -1;
            ConicPanel.DropdownOpen = false;
            ConicPanel.DropdownStroke = null;
            ConicPanel.HoverDropdownRow = -1;
        }
        ConicPanel.FuncTransformOpen = !wasOpen;
        ConicPanel.FuncTransformStroke = !wasOpen ? s : null;
        ConicPanel.HoverFuncTransform = -1;
        _dirty = true;
    }

    /// <summary>点击「图像变换」子面板槽位：立即应用并提交一步撤销动作（浮层保持打开可连点）。</summary>
    private void ApplyFuncTransformSlot(Stroke s, FuncTransformSlot slot)
    {
        if (s == null || !ElemFuncTransform.Supports(s.Kind)) return;
        if (slot == FuncTransformSlot.FormulaToggle)
        {
            var fa = new SetConicPropAction(s, SetConicPropAction.Prop.FuncShowFormula, !s.FuncShowFormula);
            if (!fa.HasChange) return;
            fa.Redo(Doc);
            Doc.CommitInteractive(fa);
            _dirty = true;
            return;
        }
        if (slot == FuncTransformSlot.StepModeToggle)
        {
            ConicPanel.FuncTransformStepMode =
                UnifiedShapePanel.NextFuncTransformStepMode(s.Kind, ConicPanel.FuncTransformStepMode);
            _dirty = true;
            return;
        }
        if (!UnifiedShapePanel.TryNextFuncTransform(s, slot,
                out float hx, out float hy, out float sx, out float sy,
                out byte mask, out bool ghost, ConicPanel.FuncTransformStepMode)) return;
        var act = new SetFuncTransformAction(s, hx, hy, sx, sy, mask, ghost);
        if (!act.HasChange) return;
        act.Redo(Doc);
        Doc.CommitInteractive(act);
        _dirty = true;
    }

    /// <summary>统一上下文面板悬停：卡片主行 / 下拉弹层 / 更多溢出 / 阶段 2 图像变换子面板 / M3 参数滑块同一份布局源。</summary>
    internal void UpdateUnifiedPanelHover(float x, float y)
    {
        if (!UnifiedPanelActive || BarDrawnCollapsed)
        {
            if (ConicPanel.HoverItem != ContextItemId.None || ConicPanel.HoverDropdownRow != -1
                || ConicPanel.HoverMoreRow != -1 || ConicPanel.HoverFuncTransform != -1
                || ConicPanel.HoverParamSlot != -1
                || ConicPanel.FuncExprEditor.HoverSlot != -1)
            {
                ConicPanel.HoverItem = ContextItemId.None;
                ConicPanel.HoverDropdownRow = -1;
                ConicPanel.HoverMoreRow = -1;
                ConicPanel.HoverFuncTransform = -1;
                ConicPanel.HoverParamSlot = -1;
                ConicPanel.FuncExprEditor.HoverSlot = -1;
                _dirty = true;
            }
            return;
        }
        var L = UnifiedPanelLayoutNow();
        var sel = Doc.Selected.Count > 0 ? Doc.Selected[0] : null;
        var item = ContextItemId.None;
        int row = -1, mrow = -1, fslot = -1, pslot = -1;
        if (ConicPanel.FuncExprEditor.IsOpen && !L.FuncExprEditorPopup.IsEmpty
            && L.FuncExprEditorPopup.Contains(x, y))
        {
            fslot = UnifiedShapePanel.FuncExprSlotAt(L, x, y);
            if (fslot < 0) fslot = -2;
        }
        else if (!L.FuncTransformPopup.IsEmpty && L.FuncTransformPopup.Contains(x, y))
        {
            fslot = UnifiedShapePanel.FuncTransformSlotAt(L, x, y);
            if (fslot < 0) fslot = -2;
        }
        else if (!L.MorePopup.IsEmpty && L.MorePopup.Contains(x, y))
        {
            if (UnifiedShapePanel.MoreFooterAt(L, x, y))
                mrow = UnifiedShapePanel.MoreFooterHoverRow;
            else
            {
                mrow = UnifiedShapePanel.MoreRowAt(L, x, y);
                if (mrow < 0) mrow = -2;
            }
        }
        else if (!L.DropdownPopup.IsEmpty && L.DropdownPopup.Contains(x, y))
        {
            row = UnifiedShapePanel.DropdownRowAt(L, x, y);
            if (row < 0) row = -2;
        }
        else
        {
            item = UnifiedShapePanel.ItemAt(L, x, y);
            if (UnifiedShapePanel.KindOf(item) == ContextItemKind.Separator) item = ContextItemId.None;
            if (UnifiedShapePanel.HasParamRow(sel) && !L.ExtraRect.IsEmpty && L.ExtraRect.Contains(x, y))
            {
                var play = UnifiedShapePanel.ParamSliderFor(sel, L, FurnitureDpi);
                var ps = UnifiedShapePanel.ParamSlotAt(play, x, y);
                if (ps != ParamSliderSlot.None && ps != ParamSliderSlot.Value) pslot = (int)ps;
            }
        }
        int newFeHover = ConicPanel.FuncExprEditor.IsOpen ? fslot : -1;
        if (item == ConicPanel.HoverItem && row == ConicPanel.HoverDropdownRow
            && mrow == ConicPanel.HoverMoreRow && fslot == ConicPanel.HoverFuncTransform
            && pslot == ConicPanel.HoverParamSlot
            && newFeHover == ConicPanel.FuncExprEditor.HoverSlot) return;
        ConicPanel.HoverItem = item;
        ConicPanel.HoverDropdownRow = row;
        ConicPanel.HoverMoreRow = mrow;
        ConicPanel.HoverFuncTransform = fslot;
        ConicPanel.HoverParamSlot = pslot;
        ConicPanel.FuncExprEditor.HoverSlot = newFeHover;
        _dirty = true;
    }

    /// <summary>
    /// 执行一个操作条语义。**渲染、命中、`⋯` 菜单行都走这一份**，
    /// 不再用下标二次映射（2026-11-08 收口：隐藏动作没有下标）。
    /// </summary>
    private void RunBarButton(SelBarButton btn, in SelectionFrame frame, in RectF aabb)
    {
        // 下标 ↔ 语义只在 SelBarButton 里写一遍（渲染、命中、动作三处共用它）。
        bool textBoxOnly = SingleTextBoxSelection;
        if (textBoxOnly)
        {
            var tb = Doc.Selected[0].TextBox;
            if (btn == SelBarButton.Color && tb?.Role == TextBoxRole.AiQuestion)
            {
                SetInkStatus("题卡颜色固定为黑题红解析");
                _dirty = true;
                return;
            }
        }
        if (btn != SelBarButton.Ai && btn != SelBarButton.More) CloseSelectionMenu();
        switch (btn)
        {
            // **收起工具条**（用户 2026-09-16 更正：条首那个 ✕ 不是"取消选择"）。
            // 收起后只剩一个小圆钮，点它展开；框和手柄照旧，收起的只是"条"。
            case SelBarButton.Collapse:
                SelBarCollapsed = true;
                CloseCustomColor();
                SelPanelOpen = SelPanel.None;
                CloseSelectionMenu();
                break;

            case SelBarButton.Beautify:
                BeautifySelection();
                break;

            case SelBarButton.Ai:
                CloseCustomColor();
                SelPanelOpen = SelPanel.None;
                if (SelAiMenuOpen) CloseSelectionMenu();
                RunAiAction(AiState.GetActive(AiMenuKindNow));
                break;

            case SelBarButton.More:
                CloseCustomColor();
                SelPanelOpen = SelPanel.None;
                if (SelMoreMenuOpen) CloseSelectionMenu();
                else OpenSelectionMenu(ai: false);
                break;

            case SelBarButton.Color:
                // AI 题卡的颜色/粗细固定（题干黑、答案红），点开面板也调不了，直接不响应。
                if (Doc.Selected.Count == 1
                    && Doc.Selected[0].TextBox?.Role == TextBoxRole.AiQuestion)
                    break;
                if (SelPanelOpen == SelPanel.Ink)
                {
                    CloseCustomColor();                         // 关面板 = 色板一起关
                    SelPanelOpen = SelPanel.None;
                }
                else
                {
                    SelPanelOpen = SelPanel.Ink;
                }
                break;

            case SelBarButton.FontSize:
                // 只有文字条有这一格：开/关常用字号下拉（10/14/18/24/48/64）。
                CloseCustomColor();
                SelPanelOpen = SelPanelOpen == SelPanel.FontSize ? SelPanel.None : SelPanel.FontSize;
                break;

            case SelBarButton.Lock:
                ToggleSelectionLock();
                break;

            case SelBarButton.Layer:
                CloseCustomColor();                             // 换面板 = 色板跟着关
                SelPanelOpen = SelPanelOpen == SelPanel.Layer ? SelPanel.None : SelPanel.Layer;
                break;

            // `⋯` 里的置顶/置底：直接执行，不再开二级“层级”弹窗。
            case SelBarButton.Top:
                ReorderSelection(toFront: true);
                break;
            case SelBarButton.Bottom:
                ReorderSelection(toFront: false);
                break;

            case SelBarButton.Export:
                // **直接弹系统"另存为"**，格式在那个对话框的类型栏里选（见 ExportFormats）。
                //
                // 早先前这里先开一层我们自己的两格面板，理由是"系统那个下拉点不开"
                // （用户报的"选不到 jpg"）。那个真因后来查清了：**覆盖层每秒抢一次置顶**，
                // 把对话框的下拉挤掉了（见 ReassertTopmost）。真因修掉之后，
                // 用户 2026-09-17 提的那句就成立了——"那下面这两个图标就没有用了吧，
                // 用户都可以自己保存图片了"：两处选格式反而绕，删掉还少一步。
                ExportSelectionPref();
                break;

            case SelBarButton.Library:
            {
                // **收藏**：把选中的对象存成一个条目（磁盘那点事在 ShapeLibrary 里）。
                // 重复内容不写新文件；图标会从“星标＋”换成“实心星＋对勾”。
                int saved = SaveSelectionToLibrary();
                if (saved > 0)
                    Console.WriteLine($"已收藏（{saved} 个对象）");
                else if (LibraryFeedback == LibraryFeedbackKind.Error)
                    Console.WriteLine("收藏失败（选中为空或者写不进去）");
                break;
            }

            // 复制按钮 = **只再制**（原件保留 + 新副本错位）；2026-11-03 起不再写剪贴板。
            // 复制到剪贴板走「选择」上带右端的「复制」（触摸屏也能用）。
            case SelBarButton.Copy:
                CopySelectionAndDuplicate();
                break;

            // 翻转绕**框自己的轴**。框现在一律轴对齐，所以它就是屏幕的左右/上下翻——
            // 和"框永远正着"同一条规则（见 SelectionFrame 的注释）。
            case SelBarButton.FlipH:
                Doc.ApplyTransform(Conjugate(frame.ToCanvas,
                    SelectionHandles.MirrorMatrix(frame.Local, horizontal: true)));
                break;
            case SelBarButton.FlipV:
                Doc.ApplyTransform(Conjugate(frame.ToCanvas,
                    SelectionHandles.MirrorMatrix(frame.Local, horizontal: false)));
                break;

            case SelBarButton.Delete:
            {
                // 编辑中直接删：先把原生 EDIT 收掉，别让它留在屏幕上当"残字"。
                if (_textBoxEditing) EndTextBoxEditFromUi(false);
                int n = Doc.Selected.Count, locked = 0;
                foreach (var s in Doc.Selected) if (s.Locked) locked++;
                Doc.DeleteSelected();
                SelBarHover = -1;
                ClearEngineTooltip();
                Console.WriteLine(locked > 0
                    ? $"删除 {n - locked} 个对象（{locked} 个锁定，没删）"
                    : $"删除 {n} 个对象");
                break;
            }

            case SelBarButton.VectorSum:
                if (VectorCompose.ApplyToDocument(Doc, DpiScale, VectorComposeAction.ParallelogramSum))
                    Console.WriteLine("向量合成：已生成平行四边形辅助边与合成向量（一步撤销）");
                break;

            case SelBarButton.VectorDiff:
                if (VectorCompose.ApplyToDocument(Doc, DpiScale, VectorComposeAction.Difference))
                    Console.WriteLine("向量减法：已生成从 B 指向 A 的差向量 BA = a - b（一步撤销）");
                break;

            case SelBarButton.VectorProjection:
                if (VectorCompose.ApplyToDocument(Doc, DpiScale, VectorComposeAction.Projection))
                    Console.WriteLine("投影向量：已生成垂线 AH 与投影向量 OH（一步撤销）");
                break;

            case SelBarButton.VectorTriangleSum:
                if (VectorCompose.ApplyToDocument(Doc, DpiScale, VectorComposeAction.TriangleSum))
                    Console.WriteLine("三角形法则：已生成从 A 指向 C 的合成向量 AC（一步撤销）");
                break;
        }
        Laser.Clear();
        _dirty = true;
    }

    /// <summary>
    /// 把"框坐标下的变换"翻译成"画布坐标下的变换"：<c>F⁻¹ · M · F</c>。
    ///
    /// 框是斜的时候，同一句"沿框的横轴放大两倍"在画布坐标里是个斜的缩放。
    /// 共轭就是在两套坐标之间翻译这件事——不用为"斜着的情况"另写一套公式。
    /// </summary>
    private static Matrix3x2 Conjugate(in Matrix3x2 frame, in Matrix3x2 localM)
    {
        if (frame.IsIdentity) return localM;
        if (!Matrix3x2.Invert(frame, out var inv)) return localM;
        return inv * localM * frame;
    }
}
