// [职责] 统一上下文面板专项 E2E（三件圆锥曲线试点 / 轴与数轴 / 全系立体几何与三棱锥高考构型 / 空间坐标系：开关、下拉、撤销、锁回退、几何与命中同源）。
// [测试] --conicpaneltest

using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    private void ShapeContextPanelTest()
    {
        PassMode = PassThroughMode.LayeredTransparent;
        PassThrough = false;
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        Tool = Tool.Marquee;
        Doc.Clear();
        Doc.ClearHistory();

        int pass = 0, fail = 0;
        (int pass, int fail) r;
        r = PanelLayoutTests(); pass += r.pass; fail += r.fail; r = PanelToggleTests(); pass += r.pass; fail += r.fail;
        r = PanelHyperbolaDropdownTests(); pass += r.pass; fail += r.fail;
        r = PanelParabolaDropdownTests(); pass += r.pass; fail += r.fail;
        r = PanelEllipseTests(); pass += r.pass; fail += r.fail;
        r = PanelFallbackTests(); pass += r.pass; fail += r.fail;
        r = PanelHandlesTests(); pass += r.pass; fail += r.fail;
        r = PanelDemoTests(); pass += r.pass; fail += r.fail;
        r = PanelDemoDragTests(); pass += r.pass; fail += r.fail;
        r = PanelPageFlipTests(); pass += r.pass; fail += r.fail;
        r = PanelEllipseGeometryTests(); pass += r.pass; fail += r.fail;
        r = PanelEllipseDemoContentTests(); pass += r.pass; fail += r.fail;
        r = PanelHyperbolaDragTests(); pass += r.pass; fail += r.fail;
        r = PanelEllipseDemoDragTests(); pass += r.pass; fail += r.fail;
        r = PanelEllipseFocusDragTests(); pass += r.pass; fail += r.fail;
        r = PanelAxesGridTests(); pass += r.pass; fail += r.fail; r = HighSchoolControlsTests(); pass += r.pass; fail += r.fail;
        r = PanelAxis2Tests(); pass += r.pass; fail += r.fail;
        r = PanelSolidPrismTests(); pass += r.pass; fail += r.fail;
        r = PanelSolidCuboidTests(); pass += r.pass; fail += r.fail;
        r = PanelSolidRevolutionTests(); pass += r.pass; fail += r.fail;
        r = PanelSolidSphereTests(); pass += r.pass; fail += r.fail;
        r = PanelSolidTriPyramidTests(); pass += r.pass; fail += r.fail;
        r = PanelSpaceCoordTests(); pass += r.pass; fail += r.fail;
        r = PanelTrianglePlaneTests(); pass += r.pass; fail += r.fail;
        r = PanelCirclePlaneTests(); pass += r.pass; fail += r.fail;
        r = PanelUnitCircleTests(); pass += r.pass; fail += r.fail;
        r = PanelNormalDistTests(); pass += r.pass; fail += r.fail;
        r = PanelCustomFuncTests(); pass += r.pass; fail += r.fail;
        r = PanelCustomFuncParamTests(); pass += r.pass; fail += r.fail;
        r = PanelFuncTransformTests(); pass += r.pass; fail += r.fail;
        r = PanelFocalChordTests(); pass += r.pass; fail += r.fail;
        r = PanelSaveDefaultPrefsTests(); pass += r.pass; fail += r.fail;

        Console.WriteLine($"  统一上下文面板专项：通过 {pass} 项，失败 {fail} 项");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }

    private Stroke PanelNewPilot(PilotKind kind)
    {
        var ink = new Color4(0.1f, 0.12f, 0.15f, 1f);
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        if (kind == PilotKind.FocusEllipse)
        {
            var s = new Stroke { Tool = Tool.ConicEllipse, Kind = StrokeKind.ConicEllipse, Color = ink, Width = 4f };
            s.AddPoint(cx, cy, 1f, 0);
            s.SetEnd(cx + 240f, cy + 140f);
            return s;
        }
        if (kind == PilotKind.Hyperbola)
        {
            var s = new Stroke { Tool = Tool.Hyperbola, Kind = StrokeKind.Hyperbola, Color = ink, Width = 4f };
            s.AddPoint(cx, cy, 1f, 0);
            s.SetHyperbolaFromAsymptote(cx, cy, cx + 260f, cy + 180f, 8f);
            s.SetHyperbolaThroughPoint(cx + 180f, cy + 70f);
            return s;
        }
        var p = new Stroke { Tool = Tool.Parabola, Kind = StrokeKind.Parabola, Color = ink, Width = 4f };
        p.AddPoint(cx, cy, 1f, 0);
        p.SetParabolaVertex(cx, cy);
        p.SetParabolaThroughPoint(cx + 120f, cy - 220f);
        return p;
    }

    private void PanelSelect(Stroke s)
    {
        Doc.Clear();
        Doc.ClearHistory();
        Doc.AddStroke(s);
        Doc.ClearHistory();
        Tool = Tool.Marquee;
        Doc.SelectOnly(new[] { s });
        Doc.InvalidateAll();
        SettleFrames(120);
    }

    /// <summary>点开数学区「更多」溢出弹层（点 ⌄ 按钮中心）。返回是否真的展开了。</summary>
    private bool PanelOpenMore()
    {
        var L = UnifiedPanelLayoutNow();
        int iMore = UnifiedShapePanel.FindItem(L, ContextItemId.MoreMath);
        if (iMore < 0) return false;
        var r = L.Rects[iMore];
        SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        return ConicPanel.MoreOpen;
    }

    /// <summary>点溢出弹层里 <paramref name="id"/> 那一行的中心（行不存在返回 false）。</summary>
    private bool PanelClickMoreRow(ContextItemId id)
    {
        var L = UnifiedPanelLayoutNow();
        for (int i = 0; i < L.MoreCount; i++)
        {
            if (L.MoreIds[i] != id) continue;
            var r = L.MoreRows[i];
            bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
            EndSelectionGestureForTest();
            return took;
        }
        return false;
    }

    /// <summary>点溢出弹层最底部「设为默认样式」动作行中心（不存在返回 false）。</summary>
    private bool PanelClickMoreFooter()
    {
        var L = UnifiedPanelLayoutNow();
        if (L == null || L.MoreFooterId != ContextItemId.SaveAsDefault || L.MoreFooterRect.IsEmpty) return false;
        var r = L.MoreFooterRect;
        bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        return took;
    }

    /// <summary>点开主行「图像变换」单卡浮层；返回是否已打开、浮层矩形非空且「更多」未同时展开。</summary>
    private bool PanelOpenFuncTransform()
    {
        bool took = PanelClickCardItem(ContextItemId.FuncTransform);
        var L = UnifiedPanelLayoutNow();
        return took && ConicPanel.FuncTransformOpen && L != null && !L.FuncTransformPopup.IsEmpty
               && !ConicPanel.MoreOpen && L.MorePopup.IsEmpty;
    }

    /// <summary>点「图像变换」子面板里的槽位中心（不存在返回 false）。</summary>
    private bool PanelClickFuncTransformSlot(FuncTransformSlot slot)
    {
        var L = UnifiedPanelLayoutNow();
        if (L == null || L.FuncTransformPopup.IsEmpty) return false;
        var r = L.FuncTransformRects[(int)slot];
        if (r.IsEmpty) return false;
        bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        return took;
    }

    /// <summary>点统一面板主行里的 <paramref name="id"/> 图标（不存在返回 false）。</summary>
    private bool PanelClickCardItem(ContextItemId id)
    {
        var L = UnifiedPanelLayoutNow();
        int idx = UnifiedShapePanel.FindItem(L, id);
        if (idx < 0) return false;
        var r = L.Rects[idx];
        bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        return took;
    }

    /// <summary>点开着的下拉弹层第 <paramref name="row"/> 行。</summary>
    private bool PanelClickDropdownRow(int row)
    {
        var L = UnifiedPanelLayoutNow();
        if (row < 0 || row >= L.DropdownCount) return false;
        var r = L.DropdownRows[row];
        bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        return took;
    }

    private (int pass, int fail) PanelLayoutTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        foreach (var kind in new[] { PilotKind.FocusEllipse, PilotKind.Hyperbola, PilotKind.Parabola })
        {
            var s = PanelNewPilot(kind);
            PanelSelect(s);
            Check($"{kind}：单选未锁定 → 统一面板激活", UnifiedPanelActive,
                  $"active={UnifiedPanelActive} sel={Doc.Selected.Count}");
            var L = UnifiedPanelLayoutNow();
            Check($"{kind}：布局卡片非空、条目数正确", L != null && !L.Card.IsEmpty && L.ItemCount >= 6,
                  L == null ? "layout null" : $"items={L.ItemCount} card=({L.Card.MinX:F0},{L.Card.MinY:F0})..({L.Card.MaxX:F0},{L.Card.MaxY:F0})");
            if (L == null) continue;
            int iCollapse = UnifiedShapePanel.FindItem(L, ContextItemId.Collapse);
            int iColor = UnifiedShapePanel.FindItem(L, ContextItemId.GenericColor);
            int iCopy = UnifiedShapePanel.FindItem(L, ContextItemId.GenericCopy);
            int iDelete = UnifiedShapePanel.FindItem(L, ContextItemId.GenericDelete);
            int iMore = UnifiedShapePanel.FindItem(L, ContextItemId.GenericMore);
            Check($"{kind}：结构 收起 → 数学区 → 颜色/复制/删除/更多",
                  iCollapse == 0 && iColor > 0 && iCopy == iColor + 1 && iDelete == iColor + 2 && iMore == iColor + 3,
                  $"collapse={iCollapse} color={iColor} copy={iCopy} delete={iDelete} more={iMore}");
            Check($"{kind}：数学区不含通用项串位",
                  UnifiedShapePanel.IsGenericItem(L.Ids[L.ItemCount - 1])
                  && !UnifiedShapePanel.IsGenericItem(L.Ids[iCollapse]),
                  $"last={L.Ids[L.ItemCount - 1]}");
            Check($"{kind}：卡片在可见工作区（横向不越界）",
                  FurnitureViewport.IsEmpty || (L.Card.MinX >= FurnitureViewport.MinX - 1f
                                                && L.Card.MaxX <= FurnitureViewport.MaxX + 1f),
                  $"card={L.Card.MinX:F0}..{L.Card.MaxX:F0} vp={FurnitureViewport.MinX:F0}..{FurnitureViewport.MaxX:F0}");
        }
        return (pass, fail);
    }

    private (int pass, int fail) PanelToggleTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        var s = PanelNewPilot(PilotKind.Parabola);
        PanelSelect(s);
        var beforeFrame = LiveSelectionFrame.CanvasAabb;
        // 2026-12-26：焦点默认隐藏，「焦点」开关进「更多」；溢出弹层是焦点 / 准线 / 定义 / 网格 / 焦点弦五行。
        Check("抛物线·默认：焦点关、准线关、定义关（不再恒显焦点）",
              !s.ParabolaShowFocus && !s.ParabolaShowDirectrix && !s.ParabolaShowDefinition
              && !UnifiedShapePanel.IsForcedByDefinition(s, ContextItemId.Directrix),
              $"focus={s.ParabolaShowFocus} directrix={s.ParabolaShowDirectrix} def={s.ParabolaShowDefinition}");
        bool moreOpen = PanelOpenMore();
        var L = UnifiedPanelLayoutNow();
        Check("抛物线·点「更多」：溢出弹层展开（焦点 / 准线 / 定义 / 网格 / 焦点弦五行）",
              moreOpen && L.MoreCount == 5 && L.MoreIds[0] == ContextItemId.Focus
              && L.MoreIds[1] == ContextItemId.Directrix
              && L.MoreIds[2] == ContextItemId.Definition && L.MoreIds[3] == ContextItemId.AxesGrid
              && L.MoreIds[4] == ContextItemId.ConicFocalChord,
              $"open={moreOpen} rows={L.MoreCount}");
        bool took = PanelClickMoreRow(ContextItemId.Directrix);
        Check("抛物线·点溢出行「准线」：开关置开、一步撤销、弹层保持打开",
              took && s.ParabolaShowDirectrix && Doc.UndoDepth == 1 && ConicPanel.MoreOpen,
              $"took={took} directrix={s.ParabolaShowDirectrix} undo={Doc.UndoDepth} popup={ConicPanel.MoreOpen}");
        var afterFrame = LiveSelectionFrame.CanvasAabb;
        Check("抛物线·点开关：选中框不跳",
              MathF.Abs(beforeFrame.MinX - afterFrame.MinX) < 0.01f
              && MathF.Abs(beforeFrame.MaxY - afterFrame.MaxY) < 0.01f,
              $"before=({beforeFrame.MinX:F2},{beforeFrame.MaxY:F2}) after=({afterFrame.MinX:F2},{afterFrame.MaxY:F2})");
        var pf = s.ParabolaFocusLocal();
        Check("抛物线·仅开准线：默认仍隐藏焦点黑点，辅助范围不包含焦点",
              !s.ParabolaFocusVisible && !s.AuxLocalBounds().Contains(pf.X, pf.Y),
              $"visible={s.ParabolaFocusVisible} bounds={s.AuxLocalBounds()}");
        Doc.Undo();
        SettleFrames(80);
        Check("抛物线·撤销：准线开关回关、撤销栈清空",
              !s.ParabolaShowDirectrix && Doc.UndoDepth == 0,
              $"directrix={s.ParabolaShowDirectrix} undo={Doc.UndoDepth}");

        // 「焦点」开关：默认关；点开即出现焦点黑点与焦点手柄，一步撤销恢复默认干净。
        L = UnifiedPanelLayoutNow();
        bool focusTook = PanelClickMoreRow(ContextItemId.Focus);
        var hsP = new ShapeHandle[8];
        int nFocus = SelectionHandles.ShapeHandlesOf(s, hsP);
        Check("抛物线·点溢出行「焦点」：焦点开关置开、焦点黑点与焦点手柄出现、一步撤销",
              focusTook && s.ParabolaShowFocus && s.ParabolaFocusVisible
              && s.AuxLocalBounds().Contains(pf.X, pf.Y)
              && nFocus == 2 && hsP[0] == ShapeHandle.Rim && hsP[1] == ShapeHandle.ConicFocus
              && Doc.UndoDepth == 1,
              $"took={focusTook} focus={s.ParabolaShowFocus} visible={s.ParabolaFocusVisible} n={nFocus} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(80);
        Check("抛物线·撤销焦点：焦点开关回关、退回默认干净（只留 Rim）",
              !s.ParabolaShowFocus && !s.ParabolaFocusVisible
              && SelectionHandles.ShapeHandlesOf(s, hsP) == 1 && Doc.UndoDepth == 0,
              $"focus={s.ParabolaShowFocus} visible={s.ParabolaFocusVisible} undo={Doc.UndoDepth}");

        // 「定义」静态图示：勾上后强制显示焦点/准线并多出公式行；一步撤销。
        L = UnifiedPanelLayoutNow();
        bool defTook = PanelClickMoreRow(ContextItemId.Definition);
        Check("抛物线·点溢出行「定义」：定义图示开、焦点自动显示、面板多公式行、一步撤销",
              defTook && s.ParabolaShowDefinition && s.ParabolaFocusVisible
              && s.AuxLocalBounds().Contains(pf.X, pf.Y)
              && UnifiedShapePanel.HasExtraRow(s) && Doc.UndoDepth == 1,
              $"took={defTook} def={s.ParabolaShowDefinition} visible={s.ParabolaFocusVisible} extra={UnifiedShapePanel.HasExtraRow(s)} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(80);
        Check("抛物线·撤销定义：定义关、焦点隐藏、公式行收起、撤销栈清空",
              !s.ParabolaShowDefinition && !s.ParabolaFocusVisible
              && !UnifiedShapePanel.HasExtraRow(s) && Doc.UndoDepth == 0,
              $"def={s.ParabolaShowDefinition} visible={s.ParabolaFocusVisible} extra={UnifiedShapePanel.HasExtraRow(s)} undo={Doc.UndoDepth}");

        L = UnifiedPanelLayoutNow();
        int iAxes = UnifiedShapePanel.FindItem(L, ContextItemId.Axes);
        var r = L.Rects[iAxes];
        took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        Check("抛物线·点「坐标系」图标：开关置开、仍选中、溢出弹层收起",
              took && s.ShowAxes && Doc.Selected.Count == 1 && Doc.UndoDepth == 1 && !ConicPanel.MoreOpen,
              $"took={took} axes={s.ShowAxes} sel={Doc.Selected.Count} undo={Doc.UndoDepth} more={ConicPanel.MoreOpen}");
        return (pass, fail);
    }

    private (int pass, int fail) PanelHyperbolaDropdownTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        var s = PanelNewPilot(PilotKind.Hyperbola);
        PanelSelect(s);
        var L = UnifiedPanelLayoutNow();
        int iDd = UnifiedShapePanel.FindItem(L, ContextItemId.TransverseAxis);
        var r = L.Rects[iDd];
        bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        L = UnifiedPanelLayoutNow();
        Check("双曲线·点「实轴」：下拉打开、弹层有两项", took && ConicPanel.DropdownOpen && L.DropdownCount == 2,
              $"open={ConicPanel.DropdownOpen} rows={L.DropdownCount}");
        var row1 = L.DropdownRows[1];
        took = SelectionGestureForTest((row1.MinX + row1.MaxX) * 0.5f, (row1.MinY + row1.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        L = UnifiedPanelLayoutNow();
        Check("双曲线·选「纵向」：实轴切换、弹层保持打开、一步撤销",
              took && s.EffectiveAxis == CurveAxis.TransverseY && ConicPanel.DropdownOpen && Doc.UndoDepth == 1,
              $"axis={s.EffectiveAxis} open={ConicPanel.DropdownOpen} undo={Doc.UndoDepth}");
        Check("双曲线·实轴切换：中心/渐近线框不动、文本刷新",
              MathF.Abs(s.HyperbolaALocal() - 260f) < 1f && MathF.Abs(s.HyperbolaBLocal() - 180f) < 1f
              && UnifiedShapePanel.DropdownText(s, ContextItemId.TransverseAxis).Contains("纵"),
              $"A={s.HyperbolaALocal():F1} B={s.HyperbolaBLocal():F1} label={UnifiedShapePanel.DropdownText(s, ContextItemId.TransverseAxis)}");
        bool outside = TryClickUnifiedPanel(L.Card.MinX - 60f, L.Card.MinY - 60f,
                                            SelectionHandles.FrameOf(Doc.Selected), LiveSelectionFrame.CanvasAabb);
        Check("双曲线·点弹层/卡片外：关闭弹层不改对象",
              !outside && !ConicPanel.DropdownOpen && s.EffectiveAxis == CurveAxis.TransverseY,
              $"consumed={outside} open={ConicPanel.DropdownOpen} axis={s.EffectiveAxis}");
        Doc.Undo();
        SettleFrames(80);
        Check("双曲线·撤销实轴切换：回横向", s.EffectiveAxis == CurveAxis.TransverseX, $"axis={s.EffectiveAxis}");
        return (pass, fail);
    }

    private (int pass, int fail) PanelParabolaDropdownTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        var s = PanelNewPilot(PilotKind.Parabola);
        PanelSelect(s);
        float p0 = s.ParabolaPLocal();
        float span0 = s.ParabolaSpanLocal();
        var L = UnifiedPanelLayoutNow();
        int iDd = UnifiedShapePanel.FindItem(L, ContextItemId.OpenDirection);
        var r = L.Rects[iDd];
        SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        L = UnifiedPanelLayoutNow();
        Check("抛物线·点「开口」：弹层四项", ConicPanel.DropdownOpen && L.DropdownCount == 4,
              $"open={ConicPanel.DropdownOpen} rows={L.DropdownCount}");
        var row1 = L.DropdownRows[1];
        bool took = SelectionGestureForTest((row1.MinX + row1.MaxX) * 0.5f, (row1.MinY + row1.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        L = UnifiedPanelLayoutNow();
        Check("抛物线·选「向下」：方向变、p/span 保持、弹层保持打开",
              took && s.EffectiveAxis == CurveAxis.OpenDown && ConicPanel.DropdownOpen
              && MathF.Abs(s.ParabolaPLocal() - p0) < 0.05f
              && MathF.Abs(s.ParabolaSpanLocal() - span0) < 0.02f,
              $"axis={s.EffectiveAxis} p={s.ParabolaPLocal():F2}/{p0:F2} span={s.ParabolaSpanLocal():F2}/{span0:F2}");
        Doc.Undo();
        SettleFrames(80);
        Check("抛物线·撤销开口切换：回开口上、p/span 保持",
              s.EffectiveAxis == CurveAxis.OpenUp
              && MathF.Abs(s.ParabolaPLocal() - p0) < 0.05f,
              $"axis={s.EffectiveAxis} p={s.ParabolaPLocal():F2}");
        return (pass, fail);
    }

    private (int pass, int fail) PanelEllipseTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        var s = PanelNewPilot(PilotKind.FocusEllipse);
        PanelSelect(s);
        // 2026-12-23 图标化改版：「焦点三角形」收进「更多」溢出弹层（椭圆：焦点三角形 / 网格两行）。
        bool moreOpen = PanelOpenMore();
        var L = UnifiedPanelLayoutNow();
        Check("焦点椭圆·点「更多」：溢出弹层是焦点三角形 / 网格 / 焦点弦三行",
              moreOpen && L.MoreCount == 3 && L.MoreIds[0] == ContextItemId.FocusTriangle
              && L.MoreIds[1] == ContextItemId.AxesGrid && L.MoreIds[2] == ContextItemId.ConicFocalChord,
              $"open={moreOpen} rows={L.MoreCount}");
        bool took = PanelClickMoreRow(ContextItemId.FocusTriangle);
        Check("焦点椭圆·点溢出行「焦点三角形」：开 + 一步撤销（弹层保持打开）",
              took && s.FocusTriangle && Doc.UndoDepth == 1 && ConicPanel.MoreOpen,
              $"took={took} tri={s.FocusTriangle} undo={Doc.UndoDepth} popup={ConicPanel.MoreOpen}");
        L = UnifiedPanelLayoutNow();
        int iAxes = UnifiedShapePanel.FindItem(L, ContextItemId.Axes);
        var r = L.Rects[iAxes];
        took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        Check("焦点椭圆·点「坐标系」图标：开、撤销累计两步、溢出弹层收起",
              took && s.ShowAxes && Doc.UndoDepth == 2 && !ConicPanel.MoreOpen,
              $"axes={s.ShowAxes} undo={Doc.UndoDepth} more={ConicPanel.MoreOpen}");
        return (pass, fail);
    }

    private (int pass, int fail) PanelFallbackTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        var s = PanelNewPilot(PilotKind.Hyperbola);
        PanelSelect(s);
        s.Locked = true;
        SettleFrames(80);
        Check("双曲线·锁定：统一面板不显示", !UnifiedPanelActive, $"active={UnifiedPanelActive}");
        s.Locked = false;
        SettleFrames(80);
        Check("双曲线·解锁：统一面板恢复", UnifiedPanelActive, $"active={UnifiedPanelActive}");

        var rect = new Stroke
        {
            Tool = Tool.Rectangle, Kind = StrokeKind.Rectangle,
            Color = new Color4(0.1f, 0.1f, 0.1f, 1f), Width = 4f
        };
        rect.AddPoint(200f, 200f, 1f, 0);
        rect.AddPoint(400f, 360f, 1f, 0);
        Doc.Clear(); Doc.ClearHistory(); Doc.AddStroke(rect);
        Tool = Tool.Marquee;
        Doc.SelectOnly(new[] { rect });
        SettleFrames(80);
        Check("常规矩形：仍走原条（不走统一面板）", !UnifiedPanelActive, $"active={UnifiedPanelActive}");
        return (pass, fail);
    }

    private (int pass, int fail) PanelHandlesTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        var h = PanelNewPilot(PilotKind.Hyperbola);
        PanelSelect(h);
        Span<ShapeHandle> hs = stackalloc ShapeHandle[8];
        int n0 = SelectionHandles.ShapeHandlesOf(h, hs);
        Check("双曲线·默认三颗手柄 = a/b/焦点（渐近线默认关）",
              n0 == 3 && hs[0] == ShapeHandle.AxisRight && hs[1] == ShapeHandle.AxisTop
              && hs[2] == ShapeHandle.ConicFocus,
              $"n={n0} {hs[0]}/{hs[1]}/{hs[2]}");
        h.SetShowAsymptotes(true);
        int nAsym = SelectionHandles.ShapeHandlesOf(h, hs);
        Check("双曲线·开渐近线多渐近线手柄", nAsym == 4 && hs[3] == ShapeHandle.ConicAsymptote, $"n={nAsym}");
        h.SetHyperbolaFocusTriangle(true);
        int n1 = SelectionHandles.ShapeHandlesOf(h, hs);
        Check("双曲线·开焦点三角形多 P 手柄", n1 == 5 && hs[4] == ShapeHandle.FocusPoint, $"n={n1}");
        h.SetHyperbolaFocusTriangle(false);
        float a0 = h.HyperbolaRealLocal(), b0 = h.HyperbolaImagLocal();
        var aPos = SelectionHandles.ShapeHandleCanvasPosition(h, ShapeHandle.AxisRight);
        bool took = SelectionGestureForTest(aPos.X, aPos.Y);
        UpdateSelectionGestureForTest(aPos.X + 90f, aPos.Y);
        EndSelectionGestureForTest();
        Check("双曲线·拖 a 手柄：实半轴变大、虚半轴保持、一步撤销",
              took && h.HyperbolaRealLocal() > a0 + 1f && MathF.Abs(h.HyperbolaImagLocal() - b0) < 0.5f
              && Doc.UndoDepth == 1,
              $"took={took} a={h.HyperbolaRealLocal():F1}/{a0:F1} b={h.HyperbolaImagLocal():F1}/{b0:F1} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(60);
        Check("双曲线·撤销 a 手柄恢复实半轴", MathF.Abs(h.HyperbolaRealLocal() - a0) < 0.05f, $"a={h.HyperbolaRealLocal():F1}");

        var p = PanelNewPilot(PilotKind.Parabola);
        PanelSelect(p);
        int np = SelectionHandles.ShapeHandlesOf(p, hs);
        Check("抛物线·默认只留 1 颗 Rim 手柄（焦点/动点 P 默认隐藏不发）",
              np == 1 && hs[0] == ShapeHandle.Rim,
              $"n={np} h0={hs[0]}");
        float p0 = p.ParabolaPLocal(), span0 = p.ParabolaSpanLocal();
        var (pdir, pperp) = p.ParabolaBasisLocal();
        float depth0 = Vector2.Dot(p.CurvePointLocal(1) - p.CurvePointLocal(0), pdir);
        var qh = SelectionHandles.ShapeHandleCanvasPosition(p, ShapeHandle.Rim);
        var qt = Vector2.Transform(p.CurvePointLocal(1) + new Vector2(pperp.X, pperp.Y) * 60f, p.Transform);
        took = SelectionGestureForTest(qh.X, qh.Y);
        UpdateSelectionGestureForTest(qt.X, qt.Y);
        EndSelectionGestureForTest();
        float depth1 = Vector2.Dot(p.CurvePointLocal(1) - p.CurvePointLocal(0), pdir);
        Check("抛物线·拖末端 Q 横移：p 变大、纵深保持、一步撤销",
              took && p.ParabolaPLocal() > p0 + 1f && MathF.Abs(depth1 - depth0) < 0.05f
              && Doc.UndoDepth == 1,
              $"took={took} p={p.ParabolaPLocal():F1}/{p0:F1} depth={depth1:F1}/{depth0:F1} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(60);
        Check("抛物线·撤销 Q 手柄恢复 p", MathF.Abs(p.ParabolaPLocal() - p0) < 0.05f, $"p={p.ParabolaPLocal():F1}");
        // 焦点也是特殊点手柄（需开焦点 / 定义 / 演示）：沿对称轴外拖，p 变大、横向宽度 W 保持、一步撤销。
        p.SetParabolaShowFocus(true);
        p.InvalidateMetrics();
        SettleFrames(20);
        int npF = SelectionHandles.ShapeHandlesOf(p, hs);
        Check("抛物线·开焦点后手柄 = Rim + 焦点 F",
              npF == 2 && hs[0] == ShapeHandle.Rim && hs[1] == ShapeHandle.ConicFocus,
              $"n={npF}");
        var fh = SelectionHandles.ShapeHandleCanvasPosition(p, ShapeHandle.ConicFocus);
        var ft = Vector2.Transform(SelectionHandles.ShapeHandleLocal(p, ShapeHandle.ConicFocus) + pdir * 40f, p.Transform);
        float w0 = MathF.Abs(Vector2.Dot(p.CurvePointLocal(1) - p.CurvePointLocal(0), pperp));
        bool fTook = SelectionGestureForTest(fh.X, fh.Y);
        UpdateSelectionGestureForTest(ft.X, ft.Y);
        bool fRead = VertexReadout == VertexReadoutKind.ParabolaP;
        EndSelectionGestureForTest();
        SettleFrames(60);
        float w1 = MathF.Abs(Vector2.Dot(p.CurvePointLocal(1) - p.CurvePointLocal(0), pperp));
        Check("抛物线·拖焦点 F 手柄：读数报 p、p 变大、横向宽度保持、一步撤销",
              fTook && fRead && p.ParabolaPLocal() > p0 + 1f
              && MathF.Abs(w1 - w0) < 0.05f && Doc.UndoDepth == 1,
              $"took={fTook} read={fRead} p={p.ParabolaPLocal():F1}/{p0:F1} w={w1:F1}/{w0:F1} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(60);
        return (pass, fail);
    }

    private (int pass, int fail) PanelDemoTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        var p = PanelNewPilot(PilotKind.Parabola);
        p.SetParabolaShowDirectrix(false);
        p.InvalidateMetrics();
        PanelSelect(p);
        var L = UnifiedPanelLayoutNow();
        int iDemo = UnifiedShapePanel.FindItem(L, ContextItemId.Demo);
        var r = L.Rects[iDemo];
        bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        L = UnifiedPanelLayoutNow();
        Check("演示·点「演示定义」进入 + 展开第二行 + 不产生撤销",
              took && p.ConicDemoOn && p.ConicDemoPlaying && !L.ExtraRect.IsEmpty && Doc.UndoDepth == 0,
              $"took={took} on={p.ConicDemoOn} extra={!L.ExtraRect.IsEmpty} undo={Doc.UndoDepth}");
        Check("演示·抛物线强制 准线/定义 语义不写原字段（焦点恒显）",
              UnifiedShapePanel.IsForcedOnByDemo(p, ContextItemId.Directrix)
              && UnifiedShapePanel.IsForcedOnByDemo(p, ContextItemId.Definition)
              && !p.ParabolaShowDefinition && !p.ParabolaShowDirectrix,
              $"forced directrix/definition; orig={p.ParabolaShowDirectrix}/{p.ParabolaShowDefinition}");
        // 演示中打开「更多」：准线/定义两行灰显为"演示自带"（静态字段仍关）；点它则勾成常驻（1 步撤销），演示不退出。
        bool moreOpen = PanelOpenMore();
        L = UnifiedPanelLayoutNow();
        Check("演示中·溢出弹层：焦点/准线/定义灰显为开（强制），网格与焦点弦不受影响",
              moreOpen && L.MoreCount == 5
              && UnifiedShapePanel.DisplayOn(p, ContextItemId.Focus)
              && UnifiedShapePanel.DisplayOn(p, ContextItemId.Directrix)
              && UnifiedShapePanel.DisplayOn(p, ContextItemId.Definition)
              && !UnifiedShapePanel.IsToggleOn(p, ContextItemId.Focus)
              && !UnifiedShapePanel.IsToggleOn(p, ContextItemId.Directrix)
              && !UnifiedShapePanel.IsToggleOn(p, ContextItemId.Definition)
              && !UnifiedShapePanel.DisplayOn(p, ContextItemId.AxesGrid),
              $"open={moreOpen} rows={L.MoreCount}");
        PanelClickMoreRow(ContextItemId.Directrix);
        Check("演示中·点强制行：勾成常驻（1 步撤销）、演示不退出",
              Doc.UndoDepth == 1 && p.ParabolaShowDirectrix && p.ConicDemoOn,
              $"undo={Doc.UndoDepth} directrix={p.ParabolaShowDirectrix} demo={p.ConicDemoOn}"); Doc.Undo(); SettleFrames(4);
        // 收起溢出弹层（后续断言按单行卡片算）。
        ConicPanel.MoreOpen = false;
        ConicPanel.MoreStroke = null;
        ConicPanel.HoverMoreRow = -1;
        L = UnifiedPanelLayoutNow();
        var pl = ConicDemo.PointLocal(p);
        var fp = p.ParabolaFocusLocal();
        var (da, _) = ConicAuxGeometry.ParabolaDirectrixLocal(p);
        float pd = MathF.Abs(Vector2.Dot(pl - da, p.ParabolaDirLocal()));
        Check("演示·抛物线第一定义 |PF| = d(P, l)",
              MathF.Abs(Vector2.Distance(pl, fp) - pd) < 0.05f && ConicDemo.Readout(p) == "PF = PD",
              $"PF={Vector2.Distance(pl, fp):F2} PD={pd:F2} text={ConicDemo.Readout(p)}");
        ConicDemo.Advance(p, 0.4f);
        Check("演示·播放步进动点 P（不写撤销）", Vector2.Distance(pl, ConicDemo.PointLocal(p)) > 0.1f && Doc.UndoDepth == 0,
              $"text={ConicDemo.Readout(p)}");
        var pr = ConicDemo.PlayRect(L, FurnitureDpi);
        took = SelectionGestureForTest((pr.MinX + pr.MaxX) * 0.5f, (pr.MinY + pr.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        Check("演示·点第二行播放/暂停切到暂停", took && !p.ConicDemoPlaying, $"playing={p.ConicDemoPlaying}");
        r = L.Rects[iDemo];
        SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        L = UnifiedPanelLayoutNow();
        Check("演示·再点演示定义退出并收起第二行（无撤销、原开关不变）",
              !p.ConicDemoOn && L.ExtraRect.IsEmpty && Doc.UndoDepth == 0
              && !p.ParabolaShowDefinition && !p.ParabolaShowDirectrix,
              $"on={p.ConicDemoOn} extra={!L.ExtraRect.IsEmpty} undo={Doc.UndoDepth}");

        var h = PanelNewPilot(PilotKind.Hyperbola);
        PanelSelect(h);
        L = UnifiedPanelLayoutNow();
        iDemo = UnifiedShapePanel.FindItem(L, ContextItemId.Demo);
        r = L.Rects[iDemo];
        SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        L = UnifiedPanelLayoutNow();
        var sw = ConicDemo.SwapRect(L, FurnitureDpi);
        float a1 = h.HyperbolaRealLocal();
        ConicDemo.Advance(h, 0.5f);
        var p0 = ConicDemo.PointLocal(h);
        var (hf1, hf2) = h.HyperbolaFociLocal();
        float diff0 = MathF.Abs(Vector2.Distance(p0, hf1) - Vector2.Distance(p0, hf2));
        Check("演示·双曲线 |PF₁−PF₂| = 2a 恒等（读数只写公式）",
              MathF.Abs(diff0 - 2f * a1) < 0.05f && ConicDemo.Readout(h) == "|PF₁ − PF₂| = 2a",
              $"diff={diff0:F2} 2a={2f * a1:F2} text={ConicDemo.Readout(h)}");
        int b0 = h.ConicDemoBranch;
        var pBefore = p0;
        bool swapped = SelectionGestureForTest((sw.MinX + sw.MaxX) * 0.5f, (sw.MinY + sw.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        Check("演示·双曲线点「换支」切支并回到该支另一侧", swapped && h.ConicDemoBranch != b0 && h.ConicDemoOn,
              $"branch={b0}->{h.ConicDemoBranch} text={ConicDemo.Readout(h)}");
        return (pass, fail);
    }

    /// <summary>
    /// 演示态里拖 P（bug B）：只改运行态演示参数（不写文档字段、不产生撤销步），
    /// 拖动期间暂停动画、松手恢复。椭圆没开静态「焦点三角形」时演示里也要能抓住 P。
    /// </summary>
    private (int pass, int fail) PanelDemoDragTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        foreach (var kind in new[] { PilotKind.FocusEllipse, PilotKind.Hyperbola, PilotKind.Parabola })
        {
            var s = PanelNewPilot(kind);
            PanelSelect(s);
            bool staticTri0 = kind == PilotKind.Hyperbola ? s.HyperbolaFocusTriangle : kind == PilotKind.FocusEllipse && s.FocusTriangle;
            EnterConicDemo(s);
            s.SetShowAxes(true);
            ConicPanel.LayoutRevision++;
            SettleFrames(60);
            float staticU0 = kind == PilotKind.Hyperbola ? s.HyperbolaFocusPointU : kind == PilotKind.Parabola ? s.ParabolaPointU : s.FocusPointU;
            float param0 = s.ConicDemoParam;
            var p0 = ConicDemo.PointLocal(s);
            var ph = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.FocusPoint);
            bool took = SelectionGestureForTest(ph.X, ph.Y);
            Check($"{kind}·演示中点住 P 手柄（静态三角形没开也行）",
                  took && VertexDragging && !s.ConicDemoPlaying && s.ConicDemoTracing
                  && VertexPreviewStroke == s && IsContentDetached(s),
                  $"took={took} dragging={VertexDragging} playing={s.ConicDemoPlaying} staticTri={staticTri0} trace={s.ConicDemoTracing} detached={IsContentDetached(s)}");

            UpdateSelectionGestureForTest(ph.X + 46f, ph.Y + 8f);
            var p1 = ConicDemo.PointLocal(s);
            Check($"{kind}·拖 P：动点跟着走、仍停在曲线上、无撤销、描弧区间随拖动展开",
                  Vector2.Distance(p0, p1) > 1f && s.ConicDemoOn && Doc.UndoDepth == 0
                  && s.ConicDemoParam != param0
                  && s.ConicDemoTraceHi - s.ConicDemoTraceLo > 1e-4f,
                  $"d={Vector2.Distance(p0, p1):F1} param={param0:F3}->{s.ConicDemoParam:F3} traceSpan={s.ConicDemoTraceHi - s.ConicDemoTraceLo:F3} undo={Doc.UndoDepth}");
            float param1 = s.ConicDemoParam;

            EndSelectionGestureForTest();
            float staticU1 = kind == PilotKind.Hyperbola ? s.HyperbolaFocusPointU : kind == PilotKind.Parabola ? s.ParabolaPointU : s.FocusPointU;
            bool staticTri1 = kind == PilotKind.Hyperbola ? s.HyperbolaFocusTriangle : kind == PilotKind.FocusEllipse && s.FocusTriangle;
            bool uSame = float.IsNaN(staticU0) ? float.IsNaN(staticU1) : MathF.Abs(staticU1 - staticU0) < 1e-6f;
            Check($"{kind}·松手：恢复播放、文档字段/开关原样、无撤销、描弧收起",
                  !VertexDragging && s.ConicDemoOn && s.ConicDemoPlaying && Doc.UndoDepth == 0
                  && uSame && staticTri1 == staticTri0 && s.ConicDemoParam == param1
                  && !s.ConicDemoTracing && !IsContentDetached(s),
                  $"dragging={VertexDragging} playing={s.ConicDemoPlaying} undo={Doc.UndoDepth} "
                  + $"uSame={uSame} tri={staticTri0}->{staticTri1} tracing={s.ConicDemoTracing} detached={IsContentDetached(s)}");
            Check($"{kind}·拖完选区/面板还在", UnifiedPanelActive && ReferenceEquals(ConicPanel.Owner, s),
                  $"active={UnifiedPanelActive} owner={(ConicPanel.Owner == s)}");
        }
        return (pass, fail);
    }

    /// <summary>
    /// 白板翻页 / 跳页：整屏换了上下文，上一屏的选区与统一面板必须一起收掉。
    /// 2026-12-23 实机：第 1 页选中焦点椭圆后翻到第 2 页，第 1 页的统一面板被夹进可见区、
    /// 悬空显示在新一屏上（白板是连续画布，翻页只动相机、不换页槽，Doc.Selected 没清）。
    /// </summary>
    private (int pass, int fail) PanelPageFlipTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        bool wasBoard = BoardOn;
        SetBoardFromUi(true);
        SettleFrames(120);
        BarGoto(1);
        SettleFrames(160);

        var s = PanelNewPilot(PilotKind.FocusEllipse);
        PanelSelect(s);
        EnterConicDemo(s);
        s.SetShowAxes(true);
        ConicPanel.LayoutRevision++;
        SettleFrames(80);
        Check("翻页前：第 1 页面板激活 + 演示中",
              UnifiedPanelActive && ReferenceEquals(ConicPanel.Owner, s) && s.ConicDemoOn,
              $"active={UnifiedPanelActive} owner={(ConicPanel.Owner == s)} demo={s.ConicDemoOn}");

        BarNext();
        SettleFrames(360);
        Check("白板下一页：相机到第 2 页", BoardOn && BarPageNow == 2, $"page={BarPageNow}/{BarTotal} camY={ViewOffsetY:F0}");
        Check("翻页后：选区已清、面板与演示态一起收掉",
              Doc.Selected.Count == 0 && !UnifiedPanelActive && ConicPanel.Owner == null
              && !s.ConicDemoOn && Doc.UndoDepth == 0,
              $"sel={Doc.Selected.Count} active={UnifiedPanelActive} owner={(ConicPanel.Owner != null)} "
              + $"demo={s.ConicDemoOn} undo={Doc.UndoDepth}");

        // 跳页（页号面板走 BarGoto）：回第 1 页重新选中，再跳第 2 页同样要收。
        // BarGoto 只能跳到"已有内容"的页，所以先在第 2 屏放一笔，让第 2 页存在。
        BarGoto(1);
        SettleFrames(240);
        float p2Top = _virtualY + PageHeightCanvas * ViewScaleSafe;
        var pad = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 6f
        };
        pad.AddPoint(320f, p2Top + 300f, 1f, 0);
        pad.AddPoint(420f, p2Top + 360f, 1f, 0);
        Doc.AddStroke(pad);
        Doc.SelectOnly(new[] { s });
        Doc.InvalidateAll();
        SettleFrames(120);
        bool active1 = UnifiedPanelActive && ReferenceEquals(ConicPanel.Owner, s);
        BarGoto(2);
        SettleFrames(240);
        Check("跳页（BarGoto）：同样收选区与面板",
              active1 && BarPageNow == 2 && Doc.Selected.Count == 0
              && ConicPanel.Owner == null && !UnifiedPanelActive,
              $"before={active1} page={BarPageNow} sel={Doc.Selected.Count} "
              + $"owner={(ConicPanel.Owner != null)} active={UnifiedPanelActive}");

        // 清场：回第 1 页、清空这一页，别把"板开着 + 多一页内容"留给后面的用例。
        BarGoto(1);
        SettleFrames(240);
        Doc.Clear();
        Doc.ClearHistory();
        if (!wasBoard) { SetBoardFromUi(false); SettleFrames(120); }
        return (pass, fail);
    }

    /// <summary>
    /// 2026-12-23 实机椭圆体验修复（手柄 / 读数 / 坐标系）：
    ///   ① 竖直椭圆 a/b 语义互换（长半轴恒叫 a）、焦点跟到 y 轴上、演示读数恒 2.00；
    ///   ② 坐标系一律标准数学系（x 右 / y 上），纵向双曲线实半轴手柄在上顶点。
    /// </summary>
    private (int pass, int fail) PanelEllipseGeometryTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        // ---- 竖直椭圆：把上端点往上拖，越过长半轴后读数从 b 变 a ----
        var e = PanelNewPilot(PilotKind.FocusEllipse);
        PanelSelect(e);
        float a0 = e.SemiAxisALocal;
        var top = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.AxisTop);
        SelectionGestureForTest(top.X, top.Y);
        UpdateSelectionGestureForTest(top.X, top.Y - 190f);
        bool readA = VertexReadout == VertexReadoutKind.AxisA && VertexReadoutValue > a0 + 50f;
        float readVal = VertexReadoutValue;
        EndSelectionGestureForTest();
        SettleFrames(60);
        float b1 = e.SemiAxisBLocal;
        Check("竖直椭圆：拖上端点变长后读数从 b 变 a", readA && MathF.Abs(b1 - readVal) < 0.5f,
              $"val={readVal:F1} b={b1:F1} a={a0:F1}");
        var (vf1, vf2) = e.ConicEllipseFociLocal();
        float fc = MathF.Sqrt(b1 * b1 - a0 * a0);
        Check("竖直椭圆：焦点落在 y 轴上（不再叠在中心）",
              MathF.Abs(vf1.X - vf2.X) < 0.01f && MathF.Abs(MathF.Abs(vf2.Y - vf1.Y) * 0.5f - fc) < 0.5f,
              $"F1=({vf1.X:F1},{vf1.Y:F1}) F2=({vf2.X:F1},{vf2.Y:F1}) c={fc:F1}");
        // 竖直态再拖右端点（改短轴）：读数应是 b
        var right = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.AxisRight);
        SelectionGestureForTest(right.X, right.Y);
        UpdateSelectionGestureForTest(right.X - 140f, right.Y);
        bool readB = VertexReadout == VertexReadoutKind.AxisB;
        EndSelectionGestureForTest();
        SettleFrames(60);
        Check("竖直椭圆：拖右端点（短轴）读数是 b", readB, $"readout={VertexReadout}");
        EnterConicDemo(e);
        e.ConicDemoPlaying = false;
        Check("竖直椭圆：演示读数只写 PF₁ + PF₂ = 2a（不带数值尾巴）",
              ConicDemo.Readout(e) == "PF₁ + PF₂ = 2a", ConicDemo.Readout(e));
        ExitConicDemo(e);
        SettleFrames(60);

        // ---- 坐标系朝向：一律 x 右 / y 上 ----
        var he = PanelNewPilot(PilotKind.FocusEllipse);
        he.SetShowAxes(true);
        var o = ConicAuxGeometry.OriginLocal(he);
        var ax = ConicAuxGeometry.AxesPolylines(he);
        Check("横向椭圆：坐标系 y 箭头朝上（屏幕负 y）",
              ax[3][1].Y < o.Y - 1f && MathF.Abs(ax[3][1].X - o.X) < 0.01f,
              $"tip=({ax[3][1].X:F1},{ax[3][1].Y:F1}) o=({o.X:F1},{o.Y:F1})");
        var par = PanelNewPilot(PilotKind.Parabola);
        par.SetShowAxes(true);
        var po = ConicAuxGeometry.OriginLocal(par);
        var pax = ConicAuxGeometry.AxesPolylines(par);
        Check("抛物线：坐标系同样是 x 右 / y 上",
              pax[3][1].Y < po.Y - 1f && pax[0][1].X > po.X + 1f,
              $"yTipY={pax[3][1].Y:F1} oY={po.Y:F1}");

        // ---- 纵向双曲线：实半轴手柄在**上**顶点（实轴正方向 = 屏幕上） ----
        var h = PanelNewPilot(PilotKind.Hyperbola);
        PanelSelect(h);
        h.SetHyperbolaAxis(CurveAxis.TransverseY);
        SettleFrames(80);
        var hc = h.CurvePointLocal(0);
        var ha = SelectionHandles.ShapeHandleCanvasPosition(h, ShapeHandle.AxisRight);
        Check("纵向双曲线：实半轴手柄在实轴正方向（上顶点）",
              ha.Y < hc.Y - 1f && MathF.Abs(ha.X - hc.X) < 0.5f,
              $"handle=({ha.X:F1},{ha.Y:F1}) c=({hc.X:F1},{hc.Y:F1})");
        return (pass, fail);
    }

    /// <summary>
    /// 2026-12-23 实机："拖完 P / 点空白后整条椭圆消失"——演示态是运行态（不动 Doc.Version），
    /// 进 / 退 / 拖 P 松手都必须显式让内容层分块重烘（Doc.Version 抬升），否则分块里缺这条曲线。
    /// </summary>
    private (int pass, int fail) PanelEllipseDemoContentTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        var e = PanelNewPilot(PilotKind.FocusEllipse);
        PanelSelect(e);
        int v0 = Doc.Version;
        EnterConicDemo(e);
        Check("演示·进入后内容层版本号抬升（分块重烘）",
              e.ConicDemoOn && Doc.Version > v0, $"v={v0}->{Doc.Version}");
        e.ConicDemoPlaying = false;
        SettleFrames(60);
        var ph = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.FocusPoint);
        bool took = SelectionGestureForTest(ph.X, ph.Y);
        UpdateSelectionGestureForTest(ph.X + 40f, ph.Y + 16f);
        // 2026-12-23 第三轮：椭圆演示拖 P 改走「描弧」——起手把对象摘出内容层，改由幽灵几何
        // 按拖过的弧画（起手空，越拖越长）；幽灵有效、弧区间已经张开。
        Check("演示·拖 P 期间走描弧幽灵几何（摘出内容层、弧区间张开）",
              took && VertexDragging && VertexPreviewStroke == e && e.ConicDemoTracing
              && e.ConicDemoTraceHi - e.ConicDemoTraceLo > 0.05f,
              $"took={took} dragging={VertexDragging} ghost={(VertexPreviewStroke != null)} span={e.ConicDemoTraceHi - e.ConicDemoTraceLo:F2}");
        int vBefore = Doc.Version;
        EndSelectionGestureForTest();
        SettleFrames(40);
        Check("演示·拖 P 松手后内容层重烘（曲线本体不丢）",
              Doc.Version > vBefore && e.ConicDemoOn,
              $"v={vBefore}->{Doc.Version} demo={e.ConicDemoOn}");
        int v1 = Doc.Version;
        ExitConicDemo(e);
        SettleFrames(40);
        Check("演示·退出后内容层重烘、恢复静态态",
              !e.ConicDemoOn && Doc.Version > v1,
              $"v={v1}->{Doc.Version} demo={e.ConicDemoOn}");
        // 点空白清选区（引擎 StepConicPanel 的失选分支）：同样要重烘，本体留在内容层。
        EnterConicDemo(e);
        e.ConicDemoPlaying = false;
        SettleFrames(40);
        int v2 = Doc.Version;
        Doc.SelectOnly(Array.Empty<Stroke>());
        SettleFrames(160);
        Check("演示·点空白清选区退出：本体留在内容层、不残影",
              !e.ConicDemoOn && Doc.Version > v2,
              $"v={v2}->{Doc.Version} demo={e.ConicDemoOn} sel={Doc.Selected.Count}");
        return (pass, fail);
    }

    /// <summary>
    /// P0 阶段 1 专项（2026-12-25）：独立平面坐标系 2.0 + 智能数轴统一面板
    /// （主行顺序 / 网格与刻度切换 / 溢出四项 / 数轴区间与形态 / 区间端点拖动吸附与撤销）。
    /// </summary>
    private (int pass, int fail) PanelAxis2Tests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }

        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var c = new Stroke
        {
            Tool = Tool.Coordinate, Kind = StrokeKind.Coordinate,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        c.AddPoint(cx, cy, 1f, 0);
        c.SetAxisBox(cx, cy, cx + 260f, cy + 180f);
        // 新画的独立坐标系：刻度/刻度数字/参照线/象限/复平面/网格全关（回归元老极简外观）。
        c.AxisGridStep = 0f;
        PanelSelect(c);
        Check("坐标系·选中后统一面板激活", UnifiedPanelActive, $"active={UnifiedPanelActive}");
        Check("坐标系·默认极致干净（刻度/刻度数字/参照线/象限/复平面/网格全关）",
              !c.CoordShowTicks && !c.CoordShowTickLabels && !c.CoordShowRefYX
              && !c.CoordShowQuadrants && !c.CoordComplex && !c.Grid,
              $"ticks={c.CoordShowTicks} labels={c.CoordShowTickLabels} ref={c.CoordShowRefYX} "
              + $"quad={c.CoordShowQuadrants} cpx={c.CoordComplex} grid={c.Grid}");

        bool ClickItem(ContextItemId id)
        {
            var L0 = UnifiedPanelLayoutNow();
            int idx = UnifiedShapePanel.FindItem(L0, id);
            if (idx < 0) return false;
            var r0 = L0.Rects[idx];
            bool took = SelectionGestureForTest((r0.MinX + r0.MaxX) * 0.5f, (r0.MinY + r0.MaxY) * 0.5f);
            EndSelectionGestureForTest();
            return took;
        }

        var Lc = UnifiedPanelLayoutNow();
        Check("坐标系·主行 [收起][网格][刻度][更多] + 通用区",
              Lc != null && Lc.ItemCount == 9
              && Lc.Ids[0] == ContextItemId.Collapse && Lc.Ids[1] == ContextItemId.CoordGrid
              && Lc.Ids[2] == ContextItemId.CoordTicks && Lc.Ids[3] == ContextItemId.MoreMath,
              Lc == null ? "layout null" : $"items={Lc.ItemCount}");

        bool tookGrid = ClickItem(ContextItemId.CoordGrid);
        Check("坐标系·点「网格」开关：Grid 置开且一步撤销",
              tookGrid && c.Grid && Doc.UndoDepth == 1, $"took={tookGrid} grid={c.Grid} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(40);

        bool tookTicks = ClickItem(ContextItemId.CoordTicks);
        Check("坐标系·点「刻度」开关：默认关 → 翻转为开", tookTicks && c.CoordShowTicks,
              $"took={tookTicks} ticks={c.CoordShowTicks}");
        ClickItem(ContextItemId.CoordTicks);
        SettleFrames(40);

        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("坐标系·「更多」溢出 4 行：刻度数字 / y=x / 象限 / 复平面",
              moreOpen && Lm.MoreCount == 4
              && Lm.MoreIds[0] == ContextItemId.CoordTickLabels
              && Lm.MoreIds[1] == ContextItemId.CoordRefYX
              && Lm.MoreIds[2] == ContextItemId.CoordQuadrants
              && Lm.MoreIds[3] == ContextItemId.CoordComplex,
              $"open={moreOpen} rows={Lm.MoreCount}");

        bool tookLabel = PanelClickMoreRow(ContextItemId.CoordTickLabels);
        bool tookRef = PanelClickMoreRow(ContextItemId.CoordRefYX);
        bool tookQuad = PanelClickMoreRow(ContextItemId.CoordQuadrants);
        bool tookCpx = PanelClickMoreRow(ContextItemId.CoordComplex);
        Check("坐标系·溢出四项依次点开（刻度数字 / y=x / 象限 / 复平面）",
              tookLabel && tookRef && tookQuad && tookCpx
              && c.CoordShowTickLabels && c.CoordShowRefYX && c.CoordShowQuadrants && c.CoordComplex
              && ConicPanel.MoreOpen,
              $"label={c.CoordShowTickLabels} ref={c.CoordShowRefYX} quad={c.CoordShowQuadrants} cpx={c.CoordComplex}");
        SettleFrames(80);                  // 让渲染路径真正跑过刻度 / 标签 / y=x / 象限 / Re Im
        Check("坐标系·全开状态可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
        Doc.Undo(); Doc.Undo(); Doc.Undo(); Doc.Undo();
        SettleFrames(40);

        // ---- 智能数轴 ----
        var nl = new Stroke
        {
            Tool = Tool.NumberLine, Kind = StrokeKind.NumberLine,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        nl.AddPoint(cx - 360f, cy + 40f, 1f, 0);
        nl.AddPoint(cx + 360f, cy + 40f, 1f, 0);
        nl.SetShowAsymptotes(true);
        nl.SetFuncUnitLocal(60f);
        PanelSelect(nl);
        Check("数轴·选中后统一面板激活", UnifiedPanelActive, $"active={UnifiedPanelActive}");
        var Ln = UnifiedPanelLayoutNow();
        Check("数轴·主行 [收起][刻度][区间][更多] + 通用区",
              Ln != null && Ln.ItemCount == 9
              && Ln.Ids[0] == ContextItemId.Collapse && Ln.Ids[1] == ContextItemId.NumberTicks
              && Ln.Ids[2] == ContextItemId.NumberInterval && Ln.Ids[3] == ContextItemId.MoreMath,
              Ln == null ? "layout null" : $"items={Ln.ItemCount}");
        Check("数轴·默认干净（区间关、2 颗端点手柄）",
              !nl.NumberShowInterval && CountNumberLineHandles(nl) == 2,
              $"interval={nl.NumberShowInterval} handles={CountNumberLineHandles(nl)}");

        bool tookInterval = ClickItem(ContextItemId.NumberInterval);
        Check("数轴·点「区间」开关：区间开启、追加左右端点手柄、一步撤销",
              tookInterval && nl.NumberShowInterval && CountNumberLineHandles(nl) == 4
              && Doc.UndoDepth == 1,
              $"took={tookInterval} interval={nl.NumberShowInterval} handles={CountNumberLineHandles(nl)} undo={Doc.UndoDepth}");
        SettleFrames(80);

        // 拖左端区间手柄：目标数学值 -1.4 → 自动吸附 -1.5（单位 60 → 本地 cx - 90）
        // 端点拖动前先把左端设为空心（开），读数应为 (-1.5, 2]；直接改字段（不计撤销步）。
        nl.NumberIntervalLeftClosed = false;
        int undoBefore = Doc.UndoDepth;
        var aPos = SelectionHandles.ShapeHandleCanvasPosition(nl, ShapeHandle.FuncIntervalA);
        SelectionGestureForTest(aPos.X, aPos.Y);
        UpdateSelectionGestureForTest(cx - 1.4f * 60f, aPos.Y + 17f);
        SettleFrames(40);
        string readout = VertexReadoutText ?? "";
        EndSelectionGestureForTest();
        SettleFrames(80);
        Check("数轴·拖左区间端点吸附 0.5 并实时显示规范区间胶囊",
              readout == "(-1.5, 2]" && MathF.Abs(nl.FuncIntervalA - (cx - 1.5f * 60f)) < 1.5f,
              $"readout={readout} A={nl.FuncIntervalA:F1} expect≈{cx - 90f:F1}");
        Check("数轴·区间端点拖动 = 一步撤销", Doc.UndoDepth == undoBefore + 1,
              $"undo {undoBefore}→{Doc.UndoDepth}");
        Doc.Undo();
        Check("数轴·撤销区间端点拖动回到自动档", float.IsNaN(nl.FuncIntervalA),
              $"A={nl.FuncIntervalA}");
        SettleFrames(40);

        bool moreN = PanelOpenMore();
        var Lmn = UnifiedPanelLayoutNow();
        Check("数轴·「更多」6 行：左端 / 右端 / 有界 / 左射线 / 右射线 / 刻度数字",
              moreN && Lmn.MoreCount == 6
              && Lmn.MoreIds[2] == ContextItemId.NumberModeBounded
              && Lmn.MoreIds[3] == ContextItemId.NumberModeLeftRay
              && Lmn.MoreIds[4] == ContextItemId.NumberModeRightRay,
              $"open={moreN} rows={Lmn.MoreCount}");
        bool tookLeftRay = PanelClickMoreRow(ContextItemId.NumberModeLeftRay);
        Check("数轴·切「向左射线」：形态=1、只有有限端点 A 手柄",
              tookLeftRay && nl.NumberIntervalMode == 1 && CountNumberLineHandles(nl) == 3,
              $"mode={nl.NumberIntervalMode} handles={CountNumberLineHandles(nl)}");
        bool tookRightOpen = PanelClickMoreRow(ContextItemId.NumberRightClosed);
        Check("数轴·切「右端空心」：有限端点变开（(-∞, a)）",
              tookRightOpen && !nl.NumberIntervalRightClosed
              && !nl.NumberLineFiniteEndpointClosed(true),
              $"rightClosed={nl.NumberIntervalRightClosed}");
        bool tookRightRay = PanelClickMoreRow(ContextItemId.NumberModeRightRay);
        Check("数轴·切「向右射线」：形态=2、只有有限端点 B 手柄、读数 [b,+∞) 形态",
              tookRightRay && nl.NumberIntervalMode == 2 && CountNumberLineHandles(nl) == 3
              && (nl.FormatNumberLineIntervalLocal() == "(-1, +∞)"
                  || nl.FormatNumberLineIntervalLocal() == "[1, +∞)"
                  || nl.FormatNumberLineIntervalLocal().EndsWith(", +∞)", StringComparison.Ordinal)),
              $"mode={nl.NumberIntervalMode} readout={nl.FormatNumberLineIntervalLocal()}");
        SettleFrames(80);
        Check("数轴·区间图形出帧（无异常）", UnifiedPanelActive, $"v={Doc.Version}");

        // ---- 坐标系·四向独立拉轴 + 网格步长锁定 ----
        var c2 = new Stroke
        {
            Tool = Tool.Coordinate, Kind = StrokeKind.Coordinate,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
            Grid = true,
        };
        c2.AddPoint(cx, cy, 1f, 0);
        c2.SetAxisBox(cx, cy, cx + 260f, cy + 200f);
        // 刻度保持新画默认关，只验四向拉轴与格距锁定。
        c2.AxisGridStep = 0f;                     // 自动档
        PanelSelect(c2);
        float step0 = c2.AxisGridStepLocal();
        var fr0 = c2.AxisFrameLocal();
        var rh = SelectionHandles.ShapeHandleCanvasPosition(c2, ShapeHandle.AxisRight);
        bool tookR = SelectionGestureForTest(rh.X, rh.Y);
        UpdateSelectionGestureForTest(rh.X + 120f, rh.Y + 35f);
        SettleFrames(60);
        EndSelectionGestureForTest();
        SettleFrames(120);
        var fr1 = c2.AxisFrameLocal();
        Check("坐标系·四向拉轴：拖 +x 只延展右边界，左侧/上下不动",
              tookR && MathF.Abs(fr1.MaxX - (fr0.MaxX + 120f)) < 3f
              && MathF.Abs(fr1.MinX - fr0.MinX) < 0.5f
              && MathF.Abs(fr1.MinY - fr0.MinY) < 0.5f
              && MathF.Abs(fr1.MaxY - fr0.MaxY) < 0.5f,
              $"frame {fr0.MinX:F0}..{fr0.MaxX:F0} → {fr1.MinX:F0}..{fr1.MaxX:F0}");
        Check("坐标系·拉轴时网格步长锁定（不跟框短边缩放，松手钉住）",
              MathF.Abs(c2.AxisGridStep - step0) < 0.05f && c2.AxisGridStep > 0f
              && MathF.Abs(c2.AxisGridStepLocal() - step0) < 0.05f,
              $"step {step0:F1} → {c2.AxisGridStep:F1}");
        Doc.Undo();
        SettleFrames(60);
        var fr2 = c2.AxisFrameLocal();
        Check("坐标系·撤销拉轴：外框与自动格距一起恢复",
              MathF.Abs(fr2.MaxX - fr0.MaxX) < 0.5f && MathF.Abs(c2.AxisGridStep) < 1e-4f,
              $"maxX={fr2.MaxX:F0} step={c2.AxisGridStep:F2}");
        return (pass, fail);
    }

    private static int CountNumberLineHandles(Stroke s)
    {
        Span<ShapeHandle> buf = stackalloc ShapeHandle[8];
        return SelectionHandles.ShapeHandlesOf(s, buf);
    }

    // =====================================================================
    //  P1 阶段 1：全系立体几何统一上下文面板 E2E（2026-12-25）
    // =====================================================================

    private (int pass, int fail) PanelSolidPrismTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.Prism, Kind = StrokeKind.Prism,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.SetPrismBase(cx - 180f, cy + 40f, cx + 180f, cy + 160f);
        s.SetPrismApex(cx, cy - 150f);
        s.SetPrismSides(4);
        PanelSelect(s);
        Check("棱柱·选中激活统一面板", UnifiedPanelActive, $"active={UnifiedPanelActive}");
        Check("棱柱·默认干净：高线/底心线/外接球全关、视角标准",
              !s.SolidHeightOn && !s.SolidBaseDiagOn && !s.SolidCircumsphereOn && s.SolidViewIndex == 0
              && s.PrismSidesClamped == 4,
              $"h={s.SolidHeightOn} diag={s.SolidBaseDiagOn} cs={s.SolidCircumsphereOn} v={s.SolidViewIndex} n={s.PrismSidesClamped}");
        var L = UnifiedPanelLayoutNow();
        Check("棱柱·主行 [收起][棱数▾][高线][更多⌄] + 通用区",
              L != null && L.ItemCount == 9 && L.Ids[0] == ContextItemId.Collapse
              && L.Ids[1] == ContextItemId.SolidPrismSides && L.Ids[2] == ContextItemId.SolidHeight
              && L.Ids[3] == ContextItemId.MoreMath && L.Ids[4] == ContextItemId.Separator
              && L.Ids[5] == ContextItemId.GenericColor && L.Ids[8] == ContextItemId.GenericMore,
              L == null ? "layout null" : $"items={L.ItemCount}");
        Check("棱柱·悬停提示表：棱数 / 高线均有标题与说明",
              UnifiedShapePanel.TooltipTitle(ContextItemId.SolidPrismSides) == "棱数"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.SolidHeight) == "高线"
              && UnifiedShapePanel.TooltipNote(ContextItemId.SolidHeight).Length > 0,
              UnifiedShapePanel.TooltipTitle(ContextItemId.SolidHeight));

        bool tookH = PanelClickCardItem(ContextItemId.SolidHeight);
        Check("棱柱·点「高线」：开关置开、一步撤销、出帧",
              tookH && s.SolidHeightOn && Doc.UndoDepth == 1,
              $"took={tookH} on={s.SolidHeightOn} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Doc.Undo();
        SettleFrames(40);
        Check("棱柱·撤销高线回关", !s.SolidHeightOn, $"on={s.SolidHeightOn}");

        bool tookDD = PanelClickCardItem(ContextItemId.SolidPrismSides);
        var Ldd = UnifiedPanelLayoutNow();
        Check("棱柱·点「棱数 ▾」：下拉打开、4 项（3/4/5/6）",
              tookDD && ConicPanel.DropdownOpen && Ldd.DropdownCount == 4
              && UnifiedShapePanel.DropdownOptionLabel(PilotKind.SolidPrism, 2) == "5 条棱",
              $"open={ConicPanel.DropdownOpen} rows={Ldd.DropdownCount}");
        bool tookRow = PanelClickDropdownRow(2);
        Check("棱柱·选「5 条棱」：实时重建 5 棱、一步撤销、下拉保持可见",
              tookRow && s.PrismSidesClamped == 5 && s.PrismBaseLocal().Length == 5
              && Doc.UndoDepth == 1 && ConicPanel.DropdownOpen,
              $"n={s.PrismSidesClamped} base={s.PrismBaseLocal().Length} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Doc.Undo();
        SettleFrames(40);
        Check("棱柱·撤销棱数回 4", s.PrismSidesClamped == 4, $"n={s.PrismSidesClamped}");

        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("棱柱·「更多」溢出 6 行：底面中心/对角线、外接球、视角三档、顶点字母",
              moreOpen && Lm.MoreCount == 6 && Lm.MoreIds[0] == ContextItemId.SolidBaseDiag
              && Lm.MoreIds[1] == ContextItemId.SolidCircumsphere
              && Lm.MoreIds[2] == ContextItemId.SolidViewStandard
              && Lm.MoreIds[3] == ContextItemId.SolidViewLeft && Lm.MoreIds[4] == ContextItemId.SolidViewRight
              && Lm.MoreIds[5] == ContextItemId.VertexLabels,
              $"open={moreOpen} rows={Lm.MoreCount}");
        bool tookDiag = PanelClickMoreRow(ContextItemId.SolidBaseDiag);
        bool tookCs = PanelClickMoreRow(ContextItemId.SolidCircumsphere);
        bool tookLeft = PanelClickMoreRow(ContextItemId.SolidViewLeft);
        bool tookRight = PanelClickMoreRow(ContextItemId.SolidViewRight);
        Check("棱柱·溢出：底心对角线 + 外接球 + 视角偏左→偏右全开（一步撤销/次）",
              tookDiag && tookCs && tookLeft && tookRight && s.SolidBaseDiagOn && s.SolidCircumsphereOn
              && s.SolidViewIndex == 2 && Doc.UndoDepth == 4 && ConicPanel.MoreOpen,
              $"diag={s.SolidBaseDiagOn} cs={s.SolidCircumsphereOn} view={s.SolidViewIndex} undo={Doc.UndoDepth}");
        SettleFrames(80);
        Check("棱柱·辅助全开可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
        return (pass, fail);
    }

    private (int pass, int fail) PanelSolidCuboidTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.Cuboid, Kind = StrokeKind.Cuboid,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.SetCuboidFront(cx - 200f, cy - 60f, cx + 120f, cy + 120f);
        s.SetCuboidDepth(cx + 120f, cy - 160f);
        s.SetSolidBodyDiagonal(false);
        PanelSelect(s);
        Check("长方体·选中激活统一面板且默认干净",
              UnifiedPanelActive && !s.SolidBodyDiagonalOn && !s.SolidFaceDiagonalOn
              && !s.SolidCircumsphereOn && !s.SolidEdgeMidpointsOn,
              $"active={UnifiedPanelActive} body={s.SolidBodyDiagonalOn} face={s.SolidFaceDiagonalOn}");
        var L = UnifiedPanelLayoutNow();
        Check("长方体·主行 [收起][正方体][体对角线][更多⌄] + 通用区",
              L != null && L.ItemCount == 9 && L.Ids[0] == ContextItemId.Collapse
              && L.Ids[1] == ContextItemId.SolidCuboidRegularize && L.Ids[2] == ContextItemId.SolidBodyDiagonal
              && L.Ids[3] == ContextItemId.MoreMath && L.Ids[4] == ContextItemId.Separator,
              L == null ? "layout null" : $"items={L.ItemCount}");

        bool tookReg = PanelClickCardItem(ContextItemId.SolidCuboidRegularize);
        var (x0, y0, x1, y1) = s.CuboidFrontLocal();
        float w = x1 - x0, h = y1 - y0, d = s.CuboidDepthLocal();
        Check("长方体·点「正方体」：宽=高、深度=0.35×宽、一步撤销",
              tookReg && MathF.Abs(w - h) < 0.5f && MathF.Abs(d - w * 0.35f) < 0.5f && Doc.UndoDepth == 1,
              $"w={w:F1} h={h:F1} depth={d:F1} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Doc.Undo();
        SettleFrames(40);
        var (_, uy0, _, uy1) = s.CuboidFrontLocal();
        Check("长方体·撤销正方体规整恢复原比例",
              MathF.Abs((uy1 - uy0) - 180f) < 0.5f && MathF.Abs(s.CuboidDepthLocal() - 100f) < 0.5f,
              $"h={uy1 - uy0:F1} depth={s.CuboidDepthLocal():F1}");

        bool tookBody = PanelClickCardItem(ContextItemId.SolidBodyDiagonal);
        Check("长方体·点「体对角线」：开关置开、一步撤销", tookBody && s.SolidBodyDiagonalOn && Doc.UndoDepth == 1,
              $"took={tookBody} on={s.SolidBodyDiagonalOn} undo={Doc.UndoDepth}");
        SettleFrames(60);

        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("长方体·「更多」溢出 4 行：面对角线 / 外接球 / 棱中点标记 / 顶点字母",
              moreOpen && Lm.MoreCount == 4 && Lm.MoreIds[0] == ContextItemId.SolidFaceDiagonal
              && Lm.MoreIds[1] == ContextItemId.SolidCircumsphere
              && Lm.MoreIds[2] == ContextItemId.SolidEdgeMidpoints
              && Lm.MoreIds[3] == ContextItemId.VertexLabels,
              $"open={moreOpen} rows={Lm.MoreCount}");
        bool tookFace = PanelClickMoreRow(ContextItemId.SolidFaceDiagonal);
        bool tookCs = PanelClickMoreRow(ContextItemId.SolidCircumsphere);
        bool tookEdge = PanelClickMoreRow(ContextItemId.SolidEdgeMidpoints);
        Check("长方体·溢出三项依次点开（面对角线 / 外接球 / 棱中点）",
              tookFace && tookCs && tookEdge && s.SolidFaceDiagonalOn && s.SolidCircumsphereOn
              && s.SolidEdgeMidpointsOn && Doc.UndoDepth == 4 && ConicPanel.MoreOpen,
              $"face={s.SolidFaceDiagonalOn} cs={s.SolidCircumsphereOn} edge={s.SolidEdgeMidpointsOn} undo={Doc.UndoDepth}");
        SettleFrames(80);
        Check("长方体·辅助全开可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
        return (pass, fail);
    }

    private (int pass, int fail) PanelSolidRevolutionTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var cases = new (StrokeKind Kind, Tool Tool, string Name)[]
        {
            (StrokeKind.Cylinder, Tool.Cylinder, "圆柱"),
            (StrokeKind.Cone, Tool.Cone, "圆锥"),
            (StrokeKind.ConeFrustum, Tool.ConeFrustum, "圆台"),
        };
        Span<ShapeHandle> netH = stackalloc ShapeHandle[8];
        foreach (var (kind, tool, name) in cases)
        {
            var s = new Stroke
            {
                Tool = tool, Kind = kind,
                Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
            };
            s.AddPoint(cx - 140f, cy - 140f, 1f, 0);
            s.SetSolidBox(cx - 140f, cy - 140f, cx + 140f, cy + 140f);
            s.SetSolidHeight(false);
            PanelSelect(s);
            Check($"{name}·选中激活统一面板且默认干净",
                  UnifiedPanelActive && !s.SolidHeightOn && !s.SolidAxialSectionOn
                  && !s.SolidCircumsphereOn && !s.SolidLateralNetOn,
                  $"active={UnifiedPanelActive} h={s.SolidHeightOn} axial={s.SolidAxialSectionOn} net={s.SolidLateralNetOn}");
            var L = UnifiedPanelLayoutNow();
            Check($"{name}·主行 [收起][高线][轴截面][更多⌄] + 通用区",
                  L != null && L.ItemCount == 9 && L.Ids[0] == ContextItemId.Collapse
                  && L.Ids[1] == ContextItemId.SolidHeight && L.Ids[2] == ContextItemId.SolidAxialSection
                  && L.Ids[3] == ContextItemId.MoreMath && L.Ids[4] == ContextItemId.Separator,
                  L == null ? "layout null" : $"items={L.ItemCount}");
            bool tookH = PanelClickCardItem(ContextItemId.SolidHeight);
            bool tookAxial = PanelClickCardItem(ContextItemId.SolidAxialSection);
            Check($"{name}·点「高线」「轴截面」：依次置开、两步撤销",
                  tookH && tookAxial && s.SolidHeightOn && s.SolidAxialSectionOn && Doc.UndoDepth == 2,
                  $"h={s.SolidHeightOn} axial={s.SolidAxialSectionOn} undo={Doc.UndoDepth}");
            bool moreOpen = PanelOpenMore();
            var Lm = UnifiedPanelLayoutNow();
            Check($"{name}·「更多」溢出 2 行：外接球 / 侧面展开图",
                  moreOpen && Lm.MoreCount == 2 && Lm.MoreIds[0] == ContextItemId.SolidCircumsphere
                  && Lm.MoreIds[1] == ContextItemId.SolidLateralNet
                  && UnifiedShapePanel.TooltipTitle(ContextItemId.SolidLateralNet) == "侧面展开图"
                  && UnifiedShapePanel.TooltipNote(ContextItemId.SolidLateralNet).Length > 0,
                  $"open={moreOpen} rows={Lm.MoreCount} title={UnifiedShapePanel.TooltipTitle(ContextItemId.SolidLateralNet)}");
            bool tookCs = PanelClickMoreRow(ContextItemId.SolidCircumsphere);
            Check($"{name}·点溢出行「外接球」：置开、一步撤销",
                  tookCs && s.SolidCircumsphereOn && Doc.UndoDepth == 3,
                  $"cs={s.SolidCircumsphereOn} undo={Doc.UndoDepth}");
            bool tookNet = PanelClickMoreRow(ContextItemId.SolidLateralNet);
            Check($"{name}·点溢出行「侧面展开图」：置开、一步撤销",
                  tookNet && s.SolidLateralNetOn && s.FuncShowInverse && Doc.UndoDepth == 4
                  && UnifiedShapePanel.IsToggleOn(s, ContextItemId.SolidLateralNet) && ConicPanel.MoreOpen,
                  $"net={s.SolidLateralNetOn} inverse={s.FuncShowInverse} undo={Doc.UndoDepth}");
            bool undoneNet = Doc.Undo();
            Check($"{name}·撤销「侧面展开图」回关",
                  undoneNet && !s.SolidLateralNetOn && !s.FuncShowInverse && Doc.UndoDepth == 3,
                  $"net={s.SolidLateralNetOn} inverse={s.FuncShowInverse} undo={Doc.UndoDepth}");
            bool redoneNet = Doc.Redo();
            Check($"{name}·重做「侧面展开图」回开",
                  redoneNet && s.SolidLateralNetOn && Doc.UndoDepth == 4,
                  $"net={s.SolidLateralNetOn} undo={Doc.UndoDepth}");
            if (kind is StrokeKind.Cone or StrokeKind.ConeFrustum)
            {
                int netN = SelectionHandles.ShapeHandlesOf(s, netH);
                var net0 = s.SolidLateralNetLocal();
                var hp = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.SolidNetTheta);
                float thetaRad = 120f * MathF.PI / 180f;
                float targetAng = net0.StartAngle - thetaRad;
                var target = net0.Apex + new Vector2(MathF.Cos(targetAng), MathF.Sin(targetAng)) * net0.OuterRadius;
                int uBefore = Doc.UndoDepth;
                VertexDragForTest(s, ShapeHandle.SolidNetTheta, hp.X, hp.Y, target.X, target.Y);
                var net1 = s.SolidLateralNetLocal();
                float deg1 = net1.Theta * 180f / MathF.PI;
                bool snapped120 = MathF.Abs(deg1 - 120f) < 0.5f;
                var aux1 = s.Solid2AuxBoundsLocal();
                var hp1 = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.SolidNetTheta);
                Check($"{name}·拖外弧端点手柄到 120°：吸附 120°、FuncParamB 持久化、一步撤销",
                      netN == (kind == StrokeKind.Cone ? 3 : 4) && netH[netN - 1] == ShapeHandle.SolidNetTheta
                      && snapped120 && float.IsFinite(s.FuncParamB)
                      && Doc.UndoDepth == uBefore + 1
                      && aux1.Contains(hp1.X, hp1.Y)
                      && UnifiedPanelKeepOut(s, LiveSelectionFrame.CanvasAabb).Contains(hp1.X, hp1.Y),
                      $"n={netN} θ={deg1:F1}° undo={Doc.UndoDepth}");
                bool undoneTheta = Doc.Undo();
                Check($"{name}·撤销圆心角拖动回自动公式",
                      undoneTheta && !float.IsFinite(s.FuncParamB)
                      && MathF.Abs(s.SolidLateralNetLocal().Theta - net0.Theta) < 1e-3f,
                      $"B={s.FuncParamB} θ={s.SolidLateralNetLocal().Theta:F3}");
                bool redoneTheta = Doc.Redo();
                Check($"{name}·重做圆心角拖动回 120°",
                      redoneTheta && MathF.Abs(s.SolidLateralNetLocal().Theta - thetaRad) < 0.05f,
                      $"θ={s.SolidLateralNetLocal().Theta * 180f / MathF.PI:F1}°");
                SettleFrames(60);
                Check($"{name}·圆心角调至 120° 后可正常出帧（不裁边、无异常）",
                      !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
            }
            SettleFrames(60);
            Check($"{name}·辅助全开可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
        }
        return (pass, fail);
    }

    private (int pass, int fail) PanelSolidSphereTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.Sphere, Kind = StrokeKind.Sphere,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s.AddPoint(cx - 140f, cy - 140f, 1f, 0);
        s.SetSolidBox(cx - 140f, cy - 140f, cx + 140f, cy + 140f);
        s.SetSolidSectionCircle(false);
        PanelSelect(s);
        Check("球·选中激活统一面板且默认干净",
              UnifiedPanelActive && !s.SolidSectionCircleOn,
              $"active={UnifiedPanelActive} section={s.SolidSectionCircleOn}");
        var L = UnifiedPanelLayoutNow();
        Check("球·主行 [收起][截面圆][更多⌄] + 通用区",
              L != null && L.ItemCount == 8 && L.Ids[0] == ContextItemId.Collapse
              && L.Ids[1] == ContextItemId.SolidSectionCircle && L.Ids[2] == ContextItemId.MoreMath
              && L.Ids[3] == ContextItemId.Separator && L.Ids[4] == ContextItemId.GenericColor
              && UnifiedShapePanel.FindItem(L, ContextItemId.MoreMath) >= 0,
              L == null ? "layout null" : $"items={L.ItemCount}");
        bool sphereMore = PanelOpenMore();
        var Ls = UnifiedPanelLayoutNow();
        Check("球·「更多」溢出 1 行：顶点字母 + 底部设为默认样式",
              sphereMore && Ls != null && Ls.MoreCount == 1 && Ls.MoreIds[0] == ContextItemId.VertexLabels
              && Ls.MoreFooterId == ContextItemId.SaveAsDefault && !Ls.MoreFooterRect.IsEmpty,
              $"open={sphereMore} rows={Ls?.MoreCount} footer={Ls?.MoreFooterId}");
        bool tookSphereLabels = PanelClickMoreRow(ContextItemId.VertexLabels);
        Check("球·点「顶点字母」：置开、一步撤销",
              tookSphereLabels && s.ShowVertexLabels && Doc.UndoDepth == 1,
              $"took={tookSphereLabels} labels={s.ShowVertexLabels} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Check("球·顶点字母开启可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
        Doc.Undo(); SettleFrames(30);
        Check("球·撤销顶点字母回关", !s.ShowVertexLabels, $"labels={s.ShowVertexLabels}");
        bool took = PanelClickCardItem(ContextItemId.SolidSectionCircle);
        Check("球·点「截面圆」：开关置开、一步撤销",
              took && s.SolidSectionCircleOn && Doc.UndoDepth == 1,
              $"took={took} on={s.SolidSectionCircleOn} undo={Doc.UndoDepth}");
        SettleFrames(80);
        Check("球·截面圆开启可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
        return (pass, fail);
    }

    private (int pass, int fail) PanelSolidTriPyramidTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.Pyramid, Kind = StrokeKind.Pyramid,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s.AddPoint(cx - 180f, cy - 40f, 1f, 0);
        s.SetPrismBase(cx - 180f, cy - 40f, cx + 180f, cy + 140f);
        s.SetPrismApex(cx, cy - 200f);
        s.SetPrismSides(3);
        PanelSelect(s);
        Check("三棱锥·选中后面板激活、4 颗自由顶点手柄 A/B/C/P",
              UnifiedPanelActive && SelectionHandles.ShapeHandlesOf(s, stackalloc ShapeHandle[8]) == 4,
              $"handles={SelectionHandles.ShapeHandlesOf(s, stackalloc ShapeHandle[8])}");
        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("三棱锥·「更多」溢出 10 行：原 5 项 + 4 高考构型动作 + 顶点字母",
              moreOpen && Lm != null && Lm.MoreCount == 10
              && Lm.MoreIds[5] == ContextItemId.SolidTriPresetRegular
              && Lm.MoreIds[6] == ContextItemId.SolidTriPresetLateralPerp
              && Lm.MoreIds[7] == ContextItemId.SolidTriPresetWallCorner
              && Lm.MoreIds[8] == ContextItemId.SolidTriPresetSidePerp
              && Lm.MoreIds[9] == ContextItemId.VertexLabels,
              $"open={moreOpen} rows={Lm?.MoreCount}");

        bool tookLat = PanelClickMoreRow(ContextItemId.SolidTriPresetLateralPerp);
        var latA = s.PrismBaseLocal()[0];
        var latP = s.PrismApexLocal();
        Check("三棱锥·「侧棱垂底」：4 点自由模式、PA 竖直、垂足在 A、一步撤销",
              tookLat && s.IsFreeTriPyramid && s.Points.Count == 4
              && MathF.Abs(latP.X - latA.X) < 0.5f
              && Vector2.Distance(s.PrismHeightFootLocal(), latA) < 0.5f
              && Doc.UndoDepth == 1,
              $"free={s.IsFreeTriPyramid} undo={Doc.UndoDepth}");

        bool tookWall = PanelClickMoreRow(ContextItemId.SolidTriPresetWallCorner);
        var (wc, wr) = s.PrismCircumsphereLocal();
        var wv = s.TriPyramidVerticesLocal();
        var wantCenter = (wv[1] + wv[2] + wv[3] - wv[0]) * 0.5f;
        Check("三棱锥·「墙角三棱锥」：3 条内部棱虚线、外接球心按体对角线中点、一步撤销",
              tookWall && s.PrismFamilyEdges(true).Count == 3 && s.PrismFamilyEdges(false).Count == 3
              && Vector2.Distance(wc, wantCenter) < 0.5f && wr > 1f && Doc.UndoDepth == 2,
              $"hidden={s.PrismFamilyEdges(true).Count} undo={Doc.UndoDepth}");

        bool tookSide = PanelClickMoreRow(ContextItemId.SolidTriPresetSidePerp);
        var backMid = (s.TriPyramidVerticesLocal()[1] + s.TriPyramidVerticesLocal()[2]) * 0.5f;
        Check("三棱锥·「侧面垂底」：P 在后边中点正上方、垂足=后边中点、一步撤销",
              tookSide && MathF.Abs(s.PrismApexLocal().X - backMid.X) < 0.5f
              && Vector2.Distance(s.PrismHeightFootLocal(), backMid) < 0.5f
              && Doc.UndoDepth == 3,
              $"undo={Doc.UndoDepth}");

        bool tookReg = PanelClickMoreRow(ContextItemId.SolidTriPresetRegular);
        Check("三棱锥·「正三棱锥」：还原标准 3 点模式、顶点在底心正上方、一步撤销",
              tookReg && !s.IsFreeTriPyramid && s.Points.Count == 3
              && MathF.Abs(s.PrismApexLocal().X - s.PrismBaseCenterLocal().X) < 0.5f
              && Doc.UndoDepth == 4,
              $"free={s.IsFreeTriPyramid} undo={Doc.UndoDepth}");
        SettleFrames(80);
        Check("三棱锥·四种构型切换后正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");

        bool undoReg = Doc.Undo();
        Check("三棱锥·撤销「正三棱锥」回自由四顶点（侧面垂底）",
              undoReg && s.IsFreeTriPyramid && s.Points.Count == 4, $"free={s.IsFreeTriPyramid}");
        Doc.Undo(); Doc.Undo(); Doc.Undo();
        SettleFrames(40);

        // 标准 3 点三棱锥拖底面顶点 A → 自动转入自由 4 点预览并提交。
        var s2 = new Stroke
        {
            Tool = Tool.Pyramid, Kind = StrokeKind.Pyramid,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s2.AddPoint(cx - 180f, cy - 40f, 1f, 0);
        s2.SetPrismBase(cx - 180f, cy - 40f, cx + 180f, cy + 140f);
        s2.SetPrismApex(cx, cy - 200f);
        s2.SetPrismSides(3);
        PanelSelect(s2);
        var aH = SelectionHandles.ShapeHandleCanvasPosition(s2, ShapeHandle.SolidTriA);
        VertexDragForTest(s2, ShapeHandle.SolidTriA, aH.X, aH.Y, aH.X - 35f, aH.Y + 18f);
        Check("三棱锥·拖底面顶点 A：首次拖动自动转入自由四点模式、一步撤销",
              s2.IsFreeTriPyramid && s2.Points.Count == 4 && Doc.UndoDepth == 1
              && Vector2.Distance(s2.PrismBaseLocal()[0], new Vector2(aH.X - 35f, aH.Y + 18f)) < 1f,
              $"free={s2.IsFreeTriPyramid} pts={s2.Points.Count} undo={Doc.UndoDepth}");
        SettleFrames(60);

        // 拖锥顶 P 靠近底心正上方（偏 3px 内）→ 轻微竖直吸附并提示。
        var pVertices = s2.TriPyramidVerticesLocal();
        var centroid = (pVertices[0] + pVertices[1] + pVertices[2]) / 3f;
        var pH = SelectionHandles.ShapeHandleCanvasPosition(s2, ShapeHandle.SolidTriP);
        VertexDragForTest(s2, ShapeHandle.SolidTriP, pH.X, pH.Y, centroid.X + 3f, cy - 190f);
        Check("三棱锥·拖锥顶 P 靠近底心正上方：轻微竖直吸附",
              MathF.Abs(s2.PrismApexLocal().X - centroid.X) < 0.05f && Doc.UndoDepth == 2,
              $"P.x={s2.PrismApexLocal().X:F2} centroid.x={centroid.X:F2} undo={Doc.UndoDepth}");
        SettleFrames(60);

        // 自由四顶点切 5 棱：自动折回标准 3 点，一步撤销无损恢复 4 点。
        bool tookDD = PanelClickCardItem(ContextItemId.SolidPrismSides);
        bool tookRow = PanelClickDropdownRow(2);
        Check("三棱锥·4 点自由模式切 5 棱：自动折回标准 3 点、一步撤销",
              tookDD && tookRow && s2.PrismSidesClamped == 5 && s2.Points.Count == 3
              && !s2.IsFreeTriPyramid && Doc.UndoDepth == 3,
              $"sides={s2.PrismSidesClamped} pts={s2.Points.Count} undo={Doc.UndoDepth}");
        bool undo5 = Doc.Undo();
        Check("三棱锥·撤销 5 棱恢复自由 4 点与 3 棱",
              undo5 && s2.PrismSidesClamped == 3 && s2.Points.Count == 4 && s2.IsFreeTriPyramid,
              $"sides={s2.PrismSidesClamped} pts={s2.Points.Count}");
        SettleFrames(80);
        Check("三棱锥·自由拖动后可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
        return (pass, fail);
    }

    // =====================================================================
    //  P1 阶段 2：空间直角坐标系统一上下文面板 E2E（2026-12-25）
    // =====================================================================

    private (int pass, int fail) PanelSpaceCoordTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.SpaceCoordinate, Kind = StrokeKind.SpaceCoordinate,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.SetSpaceAxisBox(cx, cy, cx + 260f, cy - 200f);
        s.PrepareSpaceCoordEdit();
        PanelSelect(s);
        Check("空间坐标系·选中激活统一面板且默认干净（只开轴标）",
              UnifiedPanelActive && s.SpaceCoordShowLabels && !s.SpaceCoordShowXoyPlane
              && !s.SpaceCoordShowNegAxes && !s.SpaceCoordShowUnitTicks,
              $"active={UnifiedPanelActive} labels={s.SpaceCoordShowLabels} plane={s.SpaceCoordShowXoyPlane} "
              + $"neg={s.SpaceCoordShowNegAxes} ticks={s.SpaceCoordShowUnitTicks}");
        var L = UnifiedPanelLayoutNow();
        Check("空间坐标系·主行 [收起][轴标 x/y/z][xOy 坐标面][更多⌄] + 通用区",
              L != null && L.ItemCount == 9
              && L.Ids[0] == ContextItemId.Collapse
              && L.Ids[1] == ContextItemId.SpaceLabels
              && L.Ids[2] == ContextItemId.SpaceXoyPlane
              && L.Ids[3] == ContextItemId.MoreMath
              && L.Ids[4] == ContextItemId.Separator
              && L.Ids[5] == ContextItemId.GenericColor
              && L.Ids[8] == ContextItemId.GenericMore,
              L == null ? "layout null" : $"items={L.ItemCount}");
        Check("空间坐标系·悬停提示表：五个条目均有标题与说明",
              UnifiedShapePanel.TooltipTitle(ContextItemId.SpaceLabels) == "轴标 x/y/z/O"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.SpaceXoyPlane) == "xOy 坐标面"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.SpaceNegAxes) == "负半轴虚线"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.SpaceUnitTicks) == "单位刻度"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.SpaceStandard135) == "标准斜二测 135°"
              && UnifiedShapePanel.TooltipNote(ContextItemId.SpaceXoyPlane).Length > 0,
              UnifiedShapePanel.TooltipTitle(ContextItemId.SpaceXoyPlane));

        bool tookLabelsOff = PanelClickCardItem(ContextItemId.SpaceLabels);
        Check("空间坐标系·点「轴标 x/y/z」：轴标关、一步撤销",
              tookLabelsOff && !s.SpaceCoordShowLabels && Doc.UndoDepth == 1,
              $"took={tookLabelsOff} labels={s.SpaceCoordShowLabels} undo={Doc.UndoDepth}");
        bool tookLabelsOn = PanelClickCardItem(ContextItemId.SpaceLabels);
        Check("空间坐标系·再点「轴标 x/y/z」：轴标开、两步撤销",
              tookLabelsOn && s.SpaceCoordShowLabels && Doc.UndoDepth == 2,
              $"took={tookLabelsOn} labels={s.SpaceCoordShowLabels} undo={Doc.UndoDepth}");
        Doc.Undo(); Doc.Undo();
        SettleFrames(40);

        bool tookPlane = PanelClickCardItem(ContextItemId.SpaceXoyPlane);
        Check("空间坐标系·点「xOy 坐标面」：坐标面开、一步撤销",
              tookPlane && s.SpaceCoordShowXoyPlane && Doc.UndoDepth == 1,
              $"took={tookPlane} plane={s.SpaceCoordShowXoyPlane} undo={Doc.UndoDepth}");
        SettleFrames(60);

        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("空间坐标系·「更多」溢出 3 行：负半轴虚线 / 单位刻度 / 标准斜二测 135°",
              moreOpen && Lm.MoreCount == 3
              && Lm.MoreIds[0] == ContextItemId.SpaceNegAxes
              && Lm.MoreIds[1] == ContextItemId.SpaceUnitTicks
              && Lm.MoreIds[2] == ContextItemId.SpaceStandard135
              && UnifiedShapePanel.KindOf(ContextItemId.SpaceStandard135) == ContextItemKind.Action,
              $"open={moreOpen} rows={Lm.MoreCount}");
        bool tookNeg = PanelClickMoreRow(ContextItemId.SpaceNegAxes);
        bool tookTicks = PanelClickMoreRow(ContextItemId.SpaceUnitTicks);
        Check("空间坐标系·溢出点开「负半轴虚线」「单位刻度」：依次置开、各一步撤销",
              tookNeg && tookTicks && s.SpaceCoordShowNegAxes && s.SpaceCoordShowUnitTicks
              && Doc.UndoDepth == 3 && ConicPanel.MoreOpen,
              $"neg={s.SpaceCoordShowNegAxes} ticks={s.SpaceCoordShowUnitTicks} undo={Doc.UndoDepth}");
        SettleFrames(60);

        var before135 = s.SpaceAxisPointsLocal();
        int undoBefore135 = Doc.UndoDepth;
        bool took135 = PanelClickMoreRow(ContextItemId.SpaceStandard135);
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        var xv = new Vector2(s.Points[1].X, s.Points[1].Y) - o;
        var yv = new Vector2(s.Points[2].X, s.Points[2].Y) - o;
        var zv = new Vector2(s.Points[3].X, s.Points[3].Y) - o;
        Check("空间坐标系·「标准斜二测 135°」：y 右 / z 上 / x 左下 135° 且约 0.65×、一步撤销",
              took135 && Doc.UndoDepth == undoBefore135 + 1
              && MathF.Abs(yv.Y) < 0.5f && yv.X > 0f
              && MathF.Abs(zv.X) < 0.5f && zv.Y < 0f
              && xv.X < 0f && xv.Y > 0f
              && MathF.Abs(MathF.Abs(xv.X) - MathF.Abs(xv.Y)) < 1f
              && MathF.Abs(xv.Length() - 0.65f * yv.Length()) < 1f,
              $"x=({xv.X:F0},{xv.Y:F0}) y=({yv.X:F0},{yv.Y:F0}) z=({zv.X:F0},{zv.Y:F0})");
        SettleFrames(80);
        Check("空间坐标系·装饰全开（轴标/坐标面/负半轴/刻度）可正常出帧（无异常）",
              !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
        Doc.Undo();
        SettleFrames(40);
        Check("空间坐标系·撤销标准斜二测恢复原四点",
              MathF.Abs(s.Points[1].X - before135[1].X) < 0.5f
              && MathF.Abs(s.Points[2].Y - before135[2].Y) < 0.5f,
              $"X=({s.Points[1].X:F0},{s.Points[1].Y:F0})");
        return (pass, fail);
    }

    // =====================================================================
    //  P2 阶段 1：平面几何 2.0 三角形 & 圆统一上下文面板 E2E（2026-12-26）
    // =====================================================================

    private (int pass, int fail) PanelTrianglePlaneTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.Triangle, Kind = StrokeKind.Triangle,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy - 170f, 1f, 0);
        s.AddPoint(cx - 240f, cy + 170f, 1f, 0);
        s.AddPoint(cx + 240f, cy + 170f, 1f, 0);
        s.PreparePlaneGeom2Edit();
        PanelSelect(s);
        Check("三角形·选中激活统一面板且默认干净（六开关全关）",
              UnifiedPanelActive && s.PlaneGeom2Schema
              && !s.TriangleAltitudeOn && !s.TriangleCircumcircleOn && !s.TriangleMedianOn
              && !s.TriangleBisectorOn && !s.TriangleIncircleOn && !s.TriangleAnnotateOn,
              $"active={UnifiedPanelActive} schema={s.PlaneGeom2Schema}");
        var L = UnifiedPanelLayoutNow();
        Check("三角形·主行 [收起][高线][外接圆][更多⌄] + 通用区",
              L != null && L.ItemCount == 9 && L.Ids[0] == ContextItemId.Collapse
              && L.Ids[1] == ContextItemId.TriangleAltitude && L.Ids[2] == ContextItemId.TriangleCircumcircle
              && L.Ids[3] == ContextItemId.MoreMath && L.Ids[4] == ContextItemId.Separator
              && L.Ids[5] == ContextItemId.GenericColor && L.Ids[8] == ContextItemId.GenericMore,
              L == null ? "layout null" : $"items={L.ItemCount}");
        Check("三角形·悬停提示表：高线/外接圆/规整动作均有标题与说明",
              UnifiedShapePanel.TooltipTitle(ContextItemId.TriangleAltitude) == "高线"
              && UnifiedShapePanel.TooltipNote(ContextItemId.TriangleAltitude).Length > 0
              && UnifiedShapePanel.TooltipTitle(ContextItemId.TriangleCircumcircle) == "外接圆"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.TriangleRegRight) == "规整：直角三角形"
              && UnifiedShapePanel.TooltipNote(ContextItemId.TriangleRegEquilateral).Length > 0,
              UnifiedShapePanel.TooltipTitle(ContextItemId.TriangleAltitude));

        bool tookAlt = PanelClickCardItem(ContextItemId.TriangleAltitude);
        Check("三角形·点「高线」：置开、一步撤销、出帧", tookAlt && s.TriangleAltitudeOn && Doc.UndoDepth == 1,
              $"took={tookAlt} on={s.TriangleAltitudeOn} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Doc.Undo(); SettleFrames(40);
        Check("三角形·撤销高线回关", !s.TriangleAltitudeOn, $"on={s.TriangleAltitudeOn}");

        bool tookCc = PanelClickCardItem(ContextItemId.TriangleCircumcircle);
        Check("三角形·点「外接圆」：置开、一步撤销", tookCc && s.TriangleCircumcircleOn && Doc.UndoDepth == 1,
              $"took={tookCc} on={s.TriangleCircumcircleOn} undo={Doc.UndoDepth}");
        var g = PlaneGeom2.TriangleGeometryOf(s);
        Check("三角形·外接圆开启：PaddedBounds 纳入圆外区域",
              s.PaddedBounds.Contains(g.Circumcenter.X + g.Circumradius, g.Circumcenter.Y),
              $"O=({g.Circumcenter.X:F0},{g.Circumcenter.Y:F0}) R={g.Circumradius:F0}");
        SettleFrames(60);
        Doc.Undo(); SettleFrames(40);

        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("三角形·「更多」溢出 8 行：中线/角平分线/内切圆/标注 + 3 规整动作 + 顶点字母",
              moreOpen && Lm.MoreCount == 8 && Lm.MoreIds[0] == ContextItemId.TriangleMedian
              && Lm.MoreIds[1] == ContextItemId.TriangleBisector && Lm.MoreIds[2] == ContextItemId.TriangleIncircle
              && Lm.MoreIds[3] == ContextItemId.TriangleAnnotate && Lm.MoreIds[4] == ContextItemId.TriangleRegRight
              && Lm.MoreIds[5] == ContextItemId.TriangleRegIsosceles && Lm.MoreIds[6] == ContextItemId.TriangleRegEquilateral
              && Lm.MoreIds[7] == ContextItemId.VertexLabels
              && UnifiedShapePanel.KindOf(ContextItemId.TriangleRegRight) == ContextItemKind.Action,
              $"open={moreOpen} rows={Lm.MoreCount}");
        bool tookLabels = PanelClickMoreRow(ContextItemId.VertexLabels);
        Check("三角形·点「顶点字母」：置开、一步撤销、弹层保持",
              tookLabels && s.ShowVertexLabels && Doc.UndoDepth == 1 && ConicPanel.MoreOpen,
              $"took={tookLabels} labels={s.ShowVertexLabels} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Check("三角形·顶点字母开启可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");
        Doc.Undo(); SettleFrames(30);
        Check("三角形·撤销顶点字母回关", !s.ShowVertexLabels, $"labels={s.ShowVertexLabels}");
        bool tookMed = PanelClickMoreRow(ContextItemId.TriangleMedian);
        bool tookBis = PanelClickMoreRow(ContextItemId.TriangleBisector);
        bool tookInc = PanelClickMoreRow(ContextItemId.TriangleIncircle);
        bool tookAnn = PanelClickMoreRow(ContextItemId.TriangleAnnotate);
        Check("三角形·溢出四项依次置开（中线/角平分线/内切圆/标注）",
              tookMed && tookBis && tookInc && tookAnn && s.TriangleMedianOn && s.TriangleBisectorOn
              && s.TriangleIncircleOn && s.TriangleAnnotateOn && Doc.UndoDepth == 4 && ConicPanel.MoreOpen,
              $"med={s.TriangleMedianOn} bis={s.TriangleBisectorOn} inc={s.TriangleIncircleOn} ann={s.TriangleAnnotateOn} undo={Doc.UndoDepth}");
        SettleFrames(80);
        Check("三角形·六项辅助全开可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");

        var beforeRight = new Vector2[3];
        for (int i = 0; i < 3; i++) beforeRight[i] = new Vector2(s.Points[i].X, s.Points[i].Y);
        int undoBeforeReg = Doc.UndoDepth;
        bool tookRight = PanelClickMoreRow(ContextItemId.TriangleRegRight);
        var gr = PlaneGeom2.TriangleGeometryOf(s);
        bool rightOk = PlaneGeom2.IsRightAngleDegrees(gr.AngleADeg) || PlaneGeom2.IsRightAngleDegrees(gr.AngleBDeg)
                       || PlaneGeom2.IsRightAngleDegrees(gr.AngleCDeg);
        Check("三角形·「规整：直角三角形」：内角恰为 90°、一步撤销、弹层保持",
              tookRight && rightOk && Doc.UndoDepth == undoBeforeReg + 1 && ConicPanel.MoreOpen,
              $"A={gr.AngleADeg:F1} B={gr.AngleBDeg:F1} C={gr.AngleCDeg:F1} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Doc.Undo(); SettleFrames(40);
        Check("三角形·撤销规整恢复原三顶点",
              MathF.Abs(s.Points[0].X - beforeRight[0].X) < 0.01f
              && MathF.Abs(s.Points[1].Y - beforeRight[1].Y) < 0.01f
              && MathF.Abs(s.Points[2].X - beforeRight[2].X) < 0.01f,
              $"A=({s.Points[0].X:F1},{s.Points[0].Y:F1})");

        bool tookIso = PanelClickMoreRow(ContextItemId.TriangleRegIsosceles);
        var gi = PlaneGeom2.TriangleGeometryOf(s);
        Check("三角形·「规整：等腰三角形」：AB = AC、底边固定",
              tookIso && MathF.Abs(Vector2.Distance(gi.A, gi.B) - Vector2.Distance(gi.A, gi.C)) < 0.05f,
              $"AB={Vector2.Distance(gi.A, gi.B):F2} AC={Vector2.Distance(gi.A, gi.C):F2}");
        Doc.Undo(); SettleFrames(30);
        bool tookEq = PanelClickMoreRow(ContextItemId.TriangleRegEquilateral);
        var ge = PlaneGeom2.TriangleGeometryOf(s);
        Check("三角形·「规整：等边三角形」：三边等长",
              tookEq && MathF.Abs(ge.SideA - ge.SideB) < 0.05f && MathF.Abs(ge.SideB - ge.SideC) < 0.05f,
              $"a={ge.SideA:F2} b={ge.SideB:F2} c={ge.SideC:F2}");
        Doc.Undo(); SettleFrames(40);
        return (pass, fail);
    }

    private (int pass, int fail) PanelCirclePlaneTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f, radius = 150f;
        var s = new Stroke
        {
            Tool = Tool.Circle, Kind = StrokeKind.Circle,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.AddPoint(cx + radius, cy, 1f, 0);
        s.PreparePlaneGeom2Edit();
        PanelSelect(s);
        Check("圆·选中激活统一面板且默认干净（四开关全关）",
              UnifiedPanelActive && s.PlaneGeom2Schema && !s.CircleCenterDiameterOn && !s.CircleTangentOn
              && !s.CircleChordOn && !s.CircleInscribedAngleOn,
              $"active={UnifiedPanelActive} schema={s.PlaneGeom2Schema}");
        var L = UnifiedPanelLayoutNow();
        Check("圆·主行 [收起][圆心与直径][切线][更多⌄] + 通用区",
              L != null && L.ItemCount == 9 && L.Ids[0] == ContextItemId.Collapse
              && L.Ids[1] == ContextItemId.CircleCenterDiameter && L.Ids[2] == ContextItemId.CircleTangent
              && L.Ids[3] == ContextItemId.MoreMath && L.Ids[4] == ContextItemId.Separator
              && L.Ids[5] == ContextItemId.GenericColor && L.Ids[8] == ContextItemId.GenericMore,
              L == null ? "layout null" : $"items={L.ItemCount}");
        Check("圆·悬停提示表：圆心与直径 / 切线 / 弦与垂径 / 圆周角演示",
              UnifiedShapePanel.TooltipTitle(ContextItemId.CircleCenterDiameter) == "圆心与直径"
              && UnifiedShapePanel.TooltipNote(ContextItemId.CircleTangent).Length > 0
              && UnifiedShapePanel.TooltipTitle(ContextItemId.CircleChord) == "弦与垂径"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.CircleInscribedAngle) == "圆周角演示",
              UnifiedShapePanel.TooltipTitle(ContextItemId.CircleTangent));

        bool tookDia = PanelClickCardItem(ContextItemId.CircleCenterDiameter);
        Check("圆·点「圆心与直径」：置开、一步撤销、出帧",
              tookDia && s.CircleCenterDiameterOn && Doc.UndoDepth == 1,
              $"took={tookDia} on={s.CircleCenterDiameterOn} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Doc.Undo(); SettleFrames(40);
        Check("圆·撤销圆心与直径回关", !s.CircleCenterDiameterOn, $"on={s.CircleCenterDiameterOn}");

        bool tookTan = PanelClickCardItem(ContextItemId.CircleTangent);
        Span<ShapeHandle> hs = stackalloc ShapeHandle[10];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check("圆·点「切线」：置开、追加切点手柄、一步撤销",
              tookTan && s.CircleTangentOn && hn == 2 && hs[1] == ShapeHandle.CircleTangentPoint
              && Doc.UndoDepth == 1,
              $"took={tookTan} on={s.CircleTangentOn} handles={hn} undo={Doc.UndoDepth}");
        SettleFrames(60);
        var tph = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.CircleTangentPoint);
        int undoBeforeTanDrag = Doc.UndoDepth;
        bool tanDrag = DragPlaneHandle(tph, new Vector2(cx + radius * MathF.Cos(31f * PlaneGeom2.Deg2Rad),
                                                        cy + radius * MathF.Sin(31f * PlaneGeom2.Deg2Rad)),
            out string tanReadout, out var tanReadoutKind);
        Check("圆·拖切点 P 沿圆周旋转并吸附 15° 倍数（31°→30°）、读数胶囊更新",
              tanDrag && MathF.Abs(s.CircleTangentAngleRad - 30f * PlaneGeom2.Deg2Rad) < 0.02f
              && tanReadout.Contains("θ") && tanReadoutKind == VertexReadoutKind.PlaneGeomText
              && Doc.UndoDepth == undoBeforeTanDrag + 1,
              $"angle={s.CircleTangentAngleRad * PlaneGeom2.Rad2Deg:F1}° readout={tanReadout} undo={Doc.UndoDepth}");
        Check("圆·切线拖点一步撤销，撤销回默认 -45°",
              Doc.Undo() && MathF.Abs(s.CircleTangentAngleRad - (-45f * PlaneGeom2.Deg2Rad)) < 1e-3f,
              $"angle={s.CircleTangentAngleRad * PlaneGeom2.Rad2Deg:F1}°");
        SettleFrames(50);

        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("圆·「更多」溢出 3 行：弦与垂径 / 圆周角演示 / 顶点字母",
              moreOpen && Lm.MoreCount == 3 && Lm.MoreIds[0] == ContextItemId.CircleChord
              && Lm.MoreIds[1] == ContextItemId.CircleInscribedAngle
              && Lm.MoreIds[2] == ContextItemId.VertexLabels,
              $"open={moreOpen} rows={Lm.MoreCount}");
        int undoBeforeMore = Doc.UndoDepth;
        bool tookChord = PanelClickMoreRow(ContextItemId.CircleChord);
        bool tookIns = PanelClickMoreRow(ContextItemId.CircleInscribedAngle);
        hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check("圆·弦与垂径 + 圆周角演示置开：手柄 4 颗、两步撤销、弹层保持",
              tookChord && tookIns && s.CircleChordOn && s.CircleInscribedAngleOn
              && hn == 4 && hs[2] == ShapeHandle.CircleChordMid && hs[3] == ShapeHandle.CircleInscribedP
              && Doc.UndoDepth == undoBeforeMore + 2 && ConicPanel.MoreOpen,
              $"handles={hn} undo={Doc.UndoDepth}");
        SettleFrames(80);
        Check("圆·四项辅助全开可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");

        // 拖弦中点 M 往上：弦心距比 0.55 → 0.30，垂径定理保持。
        int undoBeforeM = Doc.UndoDepth;
        var mh = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.CircleChordMid);
        bool mDrag = DragPlaneHandle(mh, new Vector2(cx, cy + 0.30f * radius), out string mReadout, out _);
        PlaneGeom2.CircleChord(s, out _, out _, out _, out float dNew, out float halfNew);
        Check("圆·拖弦中点 M 改弦心距 d/R=0.30：一步撤销 + R²=d²+(L/2)²",
              mDrag && MathF.Abs(s.CircleChordRatio - 0.30f) < 0.015f
              && MathF.Abs(dNew * dNew + halfNew * halfNew - radius * radius) < 1f
              && mReadout.Contains("L/2") && Doc.UndoDepth == undoBeforeM + 1,
              $"k={s.CircleChordRatio:F2} d={dNew:F1} half={halfNew:F1} undo={Doc.UndoDepth} readout={mReadout}");
        Doc.Undo(); SettleFrames(40);

        // 拖圆周角动点 P：读数显示 ∠AOB / ∠APB 且恒为一半。
        int undoBeforeP = Doc.UndoDepth;
        var ph = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.CircleInscribedP);
        bool pDrag = DragPlaneHandle(ph, new Vector2(cx + radius * MathF.Cos(-35f * PlaneGeom2.Deg2Rad),
                                                    cy + radius * MathF.Sin(-35f * PlaneGeom2.Deg2Rad)),
            out string insReadout, out _);
        PlaneGeom2.CircleInscribed(s, out _, out _, out _, out float central, out float inscribed);
        Check("圆·拖圆周角动点 P：∠APB 恒为 ½∠AOB、一步撤销、读数胶囊更新",
              pDrag && MathF.Abs(inscribed - central * 0.5f) < 0.1f && MathF.Abs(inscribed - 50f) < 0.2f
              && insReadout.Contains("AOB") && Doc.UndoDepth == undoBeforeP + 1,
              $"central={central:F1}° inscribed={inscribed:F1}° readout={insReadout}");
        SettleFrames(60);
        Doc.Undo(); SettleFrames(40);

        // 圆的四角等比缩放角柄可命中；四边中点不再有非等比拉伸。
        var frame = SelectionHandles.FrameOf(Doc.Selected);
        var tl = SelectionHandles.SolidCornerGripPosition(s, SelHandle.TopLeft, frame, DpiScale);
        var cornerHit = SelectionHandles.HitTest(tl.X, tl.Y, Doc.Selected, frame, DpiScale);
        Check("圆·保留四角等比缩放角柄（可命中），无四边非等比拉伸",
              cornerHit == SelHandle.TopLeft
              && SelectionHandles.HitTest(cx - radius - 10f, cy, Doc.Selected, frame, DpiScale) == SelHandle.None
              && SelectionHandles.HitTest(cx, cy + radius + 10f, Doc.Selected, frame, DpiScale) == SelHandle.None,
              $"cornerHit={cornerHit}");
        return (pass, fail);
    }

    // =====================================================================
    //  P2 阶段 2：高中「单位圆（三角函数线）」+ 概率统计「正态分布曲线」统一上下文面板 E2E（2026-12-26）
    // =====================================================================

    private (int pass, int fail) PanelUnitCircleTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f, radius = 150f;
        var s = new Stroke
        {
            Tool = Tool.UnitCircle, Kind = StrokeKind.UnitCircle,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.AddPoint(cx + radius, cy, 1f, 0);
        s.MarkUnitCircleDefaults();
        PanelSelect(s);
        Check("单位圆·选中激活统一面板且默认开三角函数线（其余关）",
              UnifiedPanelActive && s.UnitCircleSchema && s.UnitShowTrigLinesOn
              && !s.UnitUseRadian && !s.UnitShowSpecialAnglesOn && !s.UnitShowQuadrantSignsOn
              && !s.UnitShowCoordLabelOn,
              $"active={UnifiedPanelActive} schema={s.UnitCircleSchema} trig={s.UnitShowTrigLinesOn}");
        var L = UnifiedPanelLayoutNow();
        Check("单位圆·主行 [收起][三角函数线][弧度角度][更多⌄] + 通用区",
              L != null && L.ItemCount == 9 && L.Ids[0] == ContextItemId.Collapse
              && L.Ids[1] == ContextItemId.UnitTrigLines && L.Ids[2] == ContextItemId.UnitUseRadian
              && L.Ids[3] == ContextItemId.MoreMath && L.Ids[4] == ContextItemId.Separator
              && L.Ids[5] == ContextItemId.GenericColor && L.Ids[8] == ContextItemId.GenericMore,
              L == null ? "layout null" : $"items={L.ItemCount}");
        Check("单位圆·悬停提示：三角函数线 / 弧度角度 / 特殊角 / 象限符号 / 点 P 坐标",
              UnifiedShapePanel.TooltipTitle(ContextItemId.UnitTrigLines) == "三角函数线"
              && UnifiedShapePanel.TooltipNote(ContextItemId.UnitTrigLines).Length > 0
              && UnifiedShapePanel.TooltipTitle(ContextItemId.UnitUseRadian) == "弧度/角度"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.UnitSpecialAngles) == "特殊角刻点"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.UnitQuadrantSigns) == "象限符号"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.UnitCoordLabel) == "点 P 坐标",
              UnifiedShapePanel.TooltipTitle(ContextItemId.UnitTrigLines));

        bool tookTrig = PanelClickCardItem(ContextItemId.UnitTrigLines);
        Check("单位圆·点「三角函数线」：置关、一步撤销、出帧",
              tookTrig && !s.UnitShowTrigLinesOn && Doc.UndoDepth == 1,
              $"took={tookTrig} on={s.UnitShowTrigLinesOn} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Doc.Undo(); SettleFrames(40);
        Check("单位圆·撤销三角函数线恢复开启", s.UnitShowTrigLinesOn, $"on={s.UnitShowTrigLinesOn}");

        bool tookRad = PanelClickCardItem(ContextItemId.UnitUseRadian);
        Check("单位圆·点「弧度/角度」：切弧度模式、一步撤销",
              tookRad && s.UnitUseRadian && Doc.UndoDepth == 1,
              $"took={tookRad} rad={s.UnitUseRadian} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Doc.Undo(); SettleFrames(40);
        Check("单位圆·撤销弧度模式回角度", !s.UnitUseRadian, $"rad={s.UnitUseRadian}");

        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("单位圆·「更多」溢出 3 行：特殊角刻点 / 象限符号 / 点 P 坐标",
              moreOpen && Lm.MoreCount == 3
              && Lm.MoreIds[0] == ContextItemId.UnitSpecialAngles
              && Lm.MoreIds[1] == ContextItemId.UnitQuadrantSigns
              && Lm.MoreIds[2] == ContextItemId.UnitCoordLabel,
              $"open={moreOpen} rows={Lm.MoreCount}");
        int undoBeforeMore = Doc.UndoDepth;
        bool tookSp = PanelClickMoreRow(ContextItemId.UnitSpecialAngles);
        bool tookQuad = PanelClickMoreRow(ContextItemId.UnitQuadrantSigns);
        bool tookCoord = PanelClickMoreRow(ContextItemId.UnitCoordLabel);
        Check("单位圆·溢出三项依次置开（特殊角/象限符号/点 P 坐标）、各一步撤销、弹层保持",
              tookSp && tookQuad && tookCoord && s.UnitShowSpecialAnglesOn && s.UnitShowQuadrantSignsOn
              && s.UnitShowCoordLabelOn && Doc.UndoDepth == undoBeforeMore + 3 && ConicPanel.MoreOpen,
              $"spec={s.UnitShowSpecialAnglesOn} quad={s.UnitShowQuadrantSignsOn} coord={s.UnitShowCoordLabelOn} undo={Doc.UndoDepth}");
        SettleFrames(80);
        Check("单位圆·全部辅助开可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");

        // 拖 P 到 31° → 吸附 30° + 精确根式胶囊 + 一步撤销。
        Span<ShapeHandle> hs = stackalloc ShapeHandle[8];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check("单位圆·两颗手柄：圆周点 + 动点 P", hn == 2 && hs[0] == ShapeHandle.Rim
              && hs[1] == ShapeHandle.UnitCircleP, $"n={hn}");
        var ph = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.UnitCircleP);
        var target30 = new Vector2(cx + radius * MathF.Cos(31f * PlaneGeom2.Deg2Rad),
                                   cy - radius * MathF.Sin(31f * PlaneGeom2.Deg2Rad));
        int undoBeforeP = Doc.UndoDepth;
        bool pDrag = DragPlaneHandle(ph, target30, out string pReadout, out VertexReadoutKind pKind);
        Check("单位圆·拖 P 吸附 30°、胶囊给精确根式、一步撤销",
              pDrag && MathF.Abs(s.UnitCircleAngleRad - 30f * PlaneGeom2.Deg2Rad) < 0.02f
              && pKind == VertexReadoutKind.PlaneGeomText
              && pReadout.Contains("π/6") && pReadout.Contains("sin=1/2") && pReadout.Contains("cos=√3/2")
              && Doc.UndoDepth == undoBeforeP + 1,
              $"angle={PlaneGeom2.Rad2Deg * s.UnitCircleAngleRad:F1}° readout={pReadout} undo={Doc.UndoDepth}");
        Check("单位圆·撤销拖 P 回默认 45°",
              Doc.Undo() && MathF.Abs(s.UnitCircleAngleRad - MathF.PI * 0.25f) < 1e-3f,
              $"angle={PlaneGeom2.Rad2Deg * s.UnitCircleAngleRad:F1}°");
        SettleFrames(40);

        // 四角等比缩放角柄可命中，四边非等比拉伸隐藏。
        var frame = SelectionHandles.FrameOf(Doc.Selected);
        var tl = SelectionHandles.SolidCornerGripPosition(s, SelHandle.TopLeft, frame, DpiScale);
        var cornerHit = SelectionHandles.HitTest(tl.X, tl.Y, Doc.Selected, frame, DpiScale);
        Check("单位圆·保留四角等比缩放角柄（可命中），无四边非等比拉伸",
              cornerHit == SelHandle.TopLeft
              && SelectionHandles.HitTest(cx - radius - 6f, cy, Doc.Selected, frame, DpiScale) == SelHandle.None
              && SelectionHandles.HitTest(cx, cy + radius + 6f, Doc.Selected, frame, DpiScale) == SelHandle.None,
              $"cornerHit={cornerHit}");
        return (pass, fail);
    }

    /// <summary>
    /// P2 阶段 3 E2E：三件圆锥曲线「焦点弦」溢出开关、手柄倾角拖动吸附 90°（通径）、读数、一步撤销与撤销开关。
    /// </summary>
    private (int pass, int fail) PanelFocalChordTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        foreach (var kind in new[] { PilotKind.FocusEllipse, PilotKind.Hyperbola, PilotKind.Parabola })
        {
            var s = PanelNewPilot(kind);
            PanelSelect(s);
            Check($"{kind}·焦点弦默认关、倾角默认 60°",
                  !s.ConicFocalChordOn && MathF.Abs(ConicFocalChord.AngleDegOf(s) - 60f) < 0.01f,
                  $"on={s.ConicFocalChordOn} angle={ConicFocalChord.AngleDegOf(s):F1}");
            bool moreOpen = PanelOpenMore();
            var L = UnifiedPanelLayoutNow();
            bool hasRow = false;
            for (int i = 0; i < L.MoreCount; i++) if (L.MoreIds[i] == ContextItemId.ConicFocalChord) hasRow = true;
            Check($"{kind}·「更多」溢出弹层含焦点弦",
                  moreOpen && hasRow && UnifiedShapePanel.ToggleLabel(s, ContextItemId.ConicFocalChord) == "焦点弦"
                  && UnifiedShapePanel.TooltipNote(ContextItemId.ConicFocalChord).Length > 0,
                  $"open={moreOpen} rows={L.MoreCount} row={hasRow}");
            bool took = PanelClickMoreRow(ContextItemId.ConicFocalChord);
            Check($"{kind}·点溢出行「焦点弦」：置开、一步撤销、弹层保持打开",
                  took && s.ConicFocalChordOn && Doc.UndoDepth == 1 && ConicPanel.MoreOpen,
                  $"took={took} on={s.ConicFocalChordOn} undo={Doc.UndoDepth} popup={ConicPanel.MoreOpen}");
            ConicFocalChord.TrySolve(s, out var g0);
            int hn = SelectionHandles.ShapeHandlesOf(s, hs);
            bool hasHandle = false;
            for (int i = 0; i < hn; i++) if (hs[i] == ShapeHandle.ConicFocalChord) hasHandle = true;
            Check($"{kind}·开焦点弦：可解 + 挂出倾角手柄",
                  g0.Valid && g0.Length > 1f && hasHandle,
                  $"valid={g0.Valid} len={g0.Length:F1} handles={hn}");

            // 收起溢出弹层，拖倾角手柄到 90°（通径）。
            CloseUnifiedDropdown();
            SettleFrames(60);
            var hp = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.ConicFocalChord);
            ConicFocalChord.Frame(s, out var axis, out _, out var focus, out _);
            var d90 = ConicFocalChord.DirectionFromAngle(axis, 90f);
            var targetLocal = focus + d90 * 140f;
            var target = Vector2.Transform(targetLocal, s.Transform);
            bool down = SelectionGestureForTest(hp.X, hp.Y);
            UpdateSelectionGestureForTest(target.X, target.Y);
            bool readKind = VertexReadout == VertexReadoutKind.ConicFocalChordAngle;
            float readVal = VertexReadoutValue;
            string readText = ConicFocalChord.FormatReadout(readVal);
            EndSelectionGestureForTest();
            SettleFrames(80);
            ConicFocalChord.TrySolve(s, out var g90);
            float expectLatus = kind switch
            {
                PilotKind.FocusEllipse => 2f * MathF.Min(s.SemiAxisALocal, s.SemiAxisBLocal)
                                           * MathF.Min(s.SemiAxisALocal, s.SemiAxisBLocal)
                                           / MathF.Max(s.SemiAxisALocal, s.SemiAxisBLocal),
                PilotKind.Hyperbola => 2f * s.HyperbolaImagLocal() * s.HyperbolaImagLocal() / s.HyperbolaRealLocal(),
                _ => 2f * s.ParabolaPLocal(),
            };
            Check($"{kind}·拖倾角手柄到 90°：吸附读数/通径长/一步撤销",
                  down && readKind && MathF.Abs(readVal - 90f) < 0.05f && readText == "倾角 90° (通径)"
                  && MathF.Abs(s.ConicFocalChordAngleDeg - 90f) < 0.05f && Doc.UndoDepth == 2
                  && g90.Valid && MathF.Abs(g90.Length - expectLatus) < 0.5f,
                  $"down={down} kind={readKind} read={readVal:F1} text={readText} angle={s.ConicFocalChordAngleDeg:F1} undo={Doc.UndoDepth} len={g90.Length:F2}/{expectLatus:F2}");

            Doc.Undo();
            SettleFrames(60);
            Check($"{kind}·撤销倾角拖动：回默认 60°、焦点弦仍开",
                  MathF.Abs(ConicFocalChord.AngleDegOf(s) - 60f) < 0.05f && Doc.UndoDepth == 1
                  && s.ConicFocalChordOn,
                  $"angle={ConicFocalChord.AngleDegOf(s):F1} undo={Doc.UndoDepth} on={s.ConicFocalChordOn}");

            Doc.Undo();
            SettleFrames(60);
            Check($"{kind}·再撤销：焦点弦开关回关、撤销栈清空",
                  !s.ConicFocalChordOn && Doc.UndoDepth == 0,
                  $"on={s.ConicFocalChordOn} undo={Doc.UndoDepth}");
        }
        var (pp, pf) = PanelFocalChordPointPCoexistCheck();
        pass += pp; fail += pf;
        return (pass, fail);
    }

    /// <summary>焦点弦倾角手柄 + 焦点三角形动点 P 同时开启：两颗手柄各自命中，拖动互不干扰、字段互不串。</summary>
    private (int pass, int fail) PanelFocalChordPointPCoexistCheck()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        var e = PanelNewPilot(PilotKind.FocusEllipse);
        e.SetFocusTriangle(true);
        e.SetConicFocalChord(true);
        e.SetConicFocalChordAngleDeg(60f);
        PanelSelect(e);
        CloseUnifiedDropdown();
        SettleFrames(80);
        var frame = SelectionHandles.FrameOf(Doc.Selected);
        var pH = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.FocusPoint);
        var cH = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.ConicFocalChord);
        var hitP = SelectionHandles.HitTest(pH.X, pH.Y, Doc.Selected, frame, DpiScale);
        var hitC = SelectionHandles.HitTest(cH.X, cH.Y, Doc.Selected, frame, DpiScale);
        // 拖 P 到椭圆左下远离弦端点：倾角保持 60° 不动，只写 FocusPointU（一步撤销）。
        var cc = e.ShapeCenterLocal;
        var pTargetLocal = cc + new Vector2(-e.SemiAxisALocal * 0.65f, e.SemiAxisBLocal * 0.80f);
        var pTarget = Vector2.Transform(pTargetLocal, e.Transform);
        bool downP = SelectionGestureForTest(pH.X, pH.Y);
        UpdateSelectionGestureForTest(pTarget.X, pTarget.Y);
        EndSelectionGestureForTest();
        SettleFrames(80);
        float pU1 = e.FocusPointU;
        float angAfterP = e.ConicFocalChordAngleDeg;
        int undoAfterP = Doc.UndoDepth;
        // 再拖焦点弦倾角手柄到 90°（通径）：P 的参数角与落点保持不动。
        var pAfter = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.FocusPoint);
        ConicFocalChord.Frame(e, out var axis, out _, out var focus, out _);
        var d90 = ConicFocalChord.DirectionFromAngle(axis, 90f);
        var cTarget = Vector2.Transform(focus + d90 * 140f, e.Transform);
        bool downC = SelectionGestureForTest(cH.X, cH.Y);
        UpdateSelectionGestureForTest(cTarget.X, cTarget.Y);
        EndSelectionGestureForTest();
        SettleFrames(80);
        float pU2 = e.FocusPointU;
        var pAfter2 = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.FocusPoint);
        Check("焦点弦 + 焦点三角形 P 同开：各自命中、拖动互不干扰",
              hitP == SelHandle.FocusPoint && hitC == SelHandle.ConicFocalChord
              && downP && float.IsFinite(pU1) && MathF.Abs(angAfterP - 60f) < 0.05f
              && Doc.UndoDepth == undoAfterP + 1
              && downC && MathF.Abs(e.ConicFocalChordAngleDeg - 90f) < 0.05f
              && MathF.Abs(pU2 - pU1) < 1e-4f && Vector2.Distance(pAfter, pAfter2) < 1e-3f,
              $"hitP={hitP} hitC={hitC} angP={angAfterP:F1} pU={pU1:F2}→{pU2:F2} "
              + $"angC={e.ConicFocalChordAngleDeg:F1} undo={Doc.UndoDepth}");
        Doc.Clear();
        Doc.ClearHistory();
        return (pass, fail);
    }

    private (int pass, int fail) PanelNormalDistTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 700f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.NormalDist, Kind = StrokeKind.NormalDist,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f, ShowAxes = true,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.SetEnd(cx + 300f, cy + 120f);
        ElemFuncNormal.ApplyCreationView(s, keepUnit: false);
        PanelSelect(s);
        Check("正态分布·选中激活统一面板且默认干净（仅坐标系开）",
              UnifiedPanelActive && s.ShowAxes && NearF(ElemFuncNormal.EffectiveSigma(s), 1f)
              && NearF(ElemFuncNormal.EffectiveMu(s), 0f)
              && !s.FocusTriangle && !s.FuncShowAreaRect && !s.FuncShowInterval
              && !s.FuncShowTangent && !s.FuncShowFormula && !s.Grid,
              $"active={UnifiedPanelActive} σ={ElemFuncNormal.EffectiveSigma(s):F2} μ={ElemFuncNormal.EffectiveMu(s):F2}");
        var L = UnifiedPanelLayoutNow();
        Check("正态分布·主行 [收起][坐标系][3σ 区间][更多⌄] + 通用区",
              L != null && L.ItemCount == 9 && L.Ids[0] == ContextItemId.Collapse
              && L.Ids[1] == ContextItemId.Axes && L.Ids[2] == ContextItemId.NormalSigma3
              && L.Ids[3] == ContextItemId.MoreMath && L.Ids[4] == ContextItemId.Separator
              && L.Ids[5] == ContextItemId.GenericColor && L.Ids[8] == ContextItemId.GenericMore,
              L == null ? "layout null" : $"items={L.ItemCount}");
        Check("正态分布·悬停提示：3σ 区间 / 对称轴 x=μ / 区间概率 / 切线 / 解析式 / 网格",
              UnifiedShapePanel.TooltipTitle(ContextItemId.NormalSigma3) == "3σ 区间"
              && UnifiedShapePanel.TooltipNote(ContextItemId.NormalSigma3).Length > 0
              && UnifiedShapePanel.TooltipTitle(ContextItemId.NormalAxis) == "对称轴 x=μ"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.NormalInterval) == "区间概率"
              && UnifiedShapePanel.TooltipNote(ContextItemId.NormalInterval).Length > 0,
              UnifiedShapePanel.TooltipTitle(ContextItemId.NormalSigma3));

        bool took3s = PanelClickCardItem(ContextItemId.NormalSigma3);
        Check("正态分布·点「3σ 区间」：置开、标注可出帧、一步撤销",
              took3s && s.FocusTriangle && Doc.UndoDepth == 1,
              $"took={took3s} on={s.FocusTriangle} undo={Doc.UndoDepth}");
        SettleFrames(60);
        Doc.Undo(); SettleFrames(40);
        Check("正态分布·撤销 3σ 区间回关", !s.FocusTriangle, $"on={s.FocusTriangle}");

        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("正态分布·「更多」溢出 5 行：对称轴 / 区间概率 / 切线 / 解析式 / 网格",
              moreOpen && Lm.MoreCount == 5
              && Lm.MoreIds[0] == ContextItemId.NormalAxis
              && Lm.MoreIds[1] == ContextItemId.NormalInterval
              && Lm.MoreIds[2] == ContextItemId.FuncTangent
              && Lm.MoreIds[3] == ContextItemId.FuncFormula
              && Lm.MoreIds[4] == ContextItemId.AxesGrid,
              $"open={moreOpen} rows={Lm.MoreCount}");
        int undoBeforeMore = Doc.UndoDepth;
        bool tookAxis = PanelClickMoreRow(ContextItemId.NormalAxis);
        bool tookInt = PanelClickMoreRow(ContextItemId.NormalInterval);
        bool tookTan = PanelClickMoreRow(ContextItemId.FuncTangent);
        bool tookFor = PanelClickMoreRow(ContextItemId.FuncFormula);
        static bool NearF(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;
        bool tookGrid = PanelClickMoreRow(ContextItemId.AxesGrid);
        Check("正态分布·溢出五项依次置开、各一步撤销、弹层保持",
              tookAxis && tookInt && tookTan && tookFor && tookGrid
              && s.FuncShowAreaRect && s.FuncShowInterval && s.FuncShowTangent
              && s.FuncShowFormula && s.Grid && Doc.UndoDepth == undoBeforeMore + 5 && ConicPanel.MoreOpen,
              $"axis={s.FuncShowAreaRect} int={s.FuncShowInterval} tan={s.FuncShowTangent} "
              + $"formula={s.FuncShowFormula} grid={s.Grid} undo={Doc.UndoDepth}");
        SettleFrames(80);
        Check("正态分布·全部辅助开可正常出帧（无异常）", !PassThrough && UnifiedPanelActive, $"v={Doc.Version}");

        // 手柄：μ / σ + 四轴端 + 切线 + 区间两端 + 格距。
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check("正态分布·10 颗手柄：μ / σ / 切线 / 四轴端 / 区间两端 / 格距",
              hn == 10 && hs[0] == ShapeHandle.NormalDistMu && hs[1] == ShapeHandle.NormalDistSigma
              && hs[2] == ShapeHandle.FuncTangent && hs[3] == ShapeHandle.AxisRight
              && hs[7] == ShapeHandle.FuncIntervalA && hs[8] == ShapeHandle.FuncIntervalB
              && hs[9] == ShapeHandle.Vertex3,
              $"n={hn}");
        Check("正态分布·SelHandle 互译（FuncParam=σ / FuncParam2=μ）",
              SelectionHandles.HandleOf(s, SelHandle.FuncParam2) == ShapeHandle.NormalDistMu
              && SelectionHandles.HandleOf(s, SelHandle.FuncParam) == ShapeHandle.NormalDistSigma,
              $"mu={SelectionHandles.HandleOf(s, SelHandle.FuncParam2)} sig={SelectionHandles.HandleOf(s, SelHandle.FuncParam)}");

        // 拖 μ 手柄 → 吸附 0.5，胶囊 μ = 1.5，一步撤销。
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        var muH = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.NormalDistMu);
        int undoBeforeMu = Doc.UndoDepth;
        bool muDrag = DragPlaneHandle(muH, new Vector2(o.X + 1.26f * unit, o.Y),
            out string muReadout, out VertexReadoutKind muKind);
        Check("正态分布·拖 μ 手柄：吸附 0.5（→1.5）、胶囊读数、一步撤销",
              muDrag && NearF(ElemFuncNormal.EffectiveMu(s), 1.5f) && muReadout.Contains("μ = 1.5")
              && muKind == VertexReadoutKind.PlaneGeomText && Doc.UndoDepth == undoBeforeMu + 1,
              $"μ={ElemFuncNormal.EffectiveMu(s):F2} readout={muReadout} undo={Doc.UndoDepth}");
        Check("正态分布·撤销拖 μ 回 0",
              Doc.Undo() && NearF(ElemFuncNormal.EffectiveMu(s), 0f), $"μ={ElemFuncNormal.EffectiveMu(s):F2}");
        SettleFrames(40);

        // 拖 σ 手柄 → 吸附 0.1（→1.1），胶囊 σ = 1.1，一步撤销。
        var sigH = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.NormalDistSigma);
        int undoBeforeSig = Doc.UndoDepth;
        bool sigDrag = DragPlaneHandle(sigH, new Vector2(o.X + 1.06f * unit, o.Y),
            out string sigReadout, out VertexReadoutKind sigKind);
        Check("正态分布·拖 σ 手柄：吸附 0.1（→1.1）、胶囊读数、一步撤销",
              sigDrag && NearF(ElemFuncNormal.EffectiveSigma(s), 1.1f) && sigReadout.Contains("σ = 1.1")
              && sigKind == VertexReadoutKind.PlaneGeomText && Doc.UndoDepth == undoBeforeSig + 1,
              $"σ={ElemFuncNormal.EffectiveSigma(s):F2} readout={sigReadout} undo={Doc.UndoDepth}");
        Check("正态分布·撤销拖 σ 回 1",
              Doc.Undo() && NearF(ElemFuncNormal.EffectiveSigma(s), 1f), $"σ={ElemFuncNormal.EffectiveSigma(s):F2}");
        SettleFrames(40);

        // 拖区间左端点 → 吸附 0.1，胶囊实时给 P(a ≤ X ≤ b) = 0.5328，一步撤销。
        var ah = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.FuncIntervalA);
        int undoBeforeA = Doc.UndoDepth;
        bool aDrag = DragPlaneHandle(ah, new Vector2(o.X - 0.5f * unit, o.Y),
            out string aReadout, out VertexReadoutKind aKind);
        string wantProb = ElemFuncNormal.FormatIntervalProbability(-0.5f, 1f, 0f, 1f);
        Check("正态分布·拖区间端点：实时概率胶囊更新 + 一步撤销",
              aDrag && NearF(s.FuncIntervalA, -0.5f, 0.02f) && aReadout.Contains("P(")
              && aReadout.Contains("0.5328") && aKind == VertexReadoutKind.PlaneGeomText
              && Doc.UndoDepth == undoBeforeA + 1 && wantProb.Contains("0.5328"),
              $"x1={s.FuncIntervalA:F2} readout={aReadout} undo={Doc.UndoDepth}");
        SettleFrames(50);
        Doc.Undo(); SettleFrames(35);
        return (pass, fail);
    }

    // =====================================================================
    //  收官增强 2：高三导数「自定义函数表达式」统一面板 E2E（默认态 / 主行与溢出 / 开关撤销 / 手柄 / 几何）
    // =====================================================================

    private (int pass, int fail) PanelCustomFuncTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        static bool NearF(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;
        float cx = _virtualX + 700f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.CustomFunc, Kind = StrokeKind.CustomFunc,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f, ShowAxes = true,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.SetEnd(cx + 300f, cy - 160f);
        ElemFuncCustom.ApplyCreationView(s, keepUnit: false);
        PanelSelect(s);
        Check("自定义函数·选中激活统一面板且默认干净（仅坐标系开）",
              UnifiedPanelActive && s.ShowAxes && s.CustomFuncExpr == "x*exp(x)"
              && !s.FuncShowFormula && !s.FuncShowInterval && !s.FuncShowTangent && !s.Grid
              && NearF(s.FuncUnitLocal, 300f / ElemFuncCustom.DefaultHalfXUnits, 0.05f),
              $"active={UnifiedPanelActive} unit={s.FuncUnitLocal:F1} expr={s.CustomFuncExpr}");
        Check("自定义函数·PilotKind 与解析式格式化",
              UnifiedShapePanel.KindOf(s) == PilotKind.CustomFunc
              && ElemFuncGeometry.FormatFormula(s) == "y = x·eˣ"
              && ElemFuncGeometry.MainPolylines(s).Count == 1,
              ElemFuncGeometry.FormatFormula(s));

        var L = UnifiedPanelLayoutNow();
        Check("自定义函数·主行 [收起][坐标系][编辑公式][图像变换][更多⌄] + 通用区",
              L != null && L.ItemCount == 10 && L.Ids[0] == ContextItemId.Collapse
              && L.Ids[1] == ContextItemId.Axes && L.Ids[2] == ContextItemId.FuncEditExpr
              && L.Ids[3] == ContextItemId.FuncTransform
              && L.Ids[4] == ContextItemId.MoreMath && L.Ids[5] == ContextItemId.Separator
              && L.Ids[6] == ContextItemId.GenericColor && L.Ids[9] == ContextItemId.GenericMore,
              L == null ? "layout null" : $"items={L.ItemCount}");
        Check("自定义函数·条目语义与悬停提示（编辑公式 = Action）",
              UnifiedShapePanel.KindOf(ContextItemId.FuncEditExpr) == ContextItemKind.Action
              && UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncEditExpr) == "编辑公式"
              && UnifiedShapePanel.TooltipTitle(ContextItemId.FuncEditExpr) == "编辑公式"
              && UnifiedShapePanel.TooltipNote(ContextItemId.FuncEditExpr).Length > 0
              && UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncTangent) == "切线"
              && UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncFormula) == "解析式"
              && UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncInterval) == "区间最值"
              && UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncDerivative) == "导函数 f'(x)"
              && UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncCriticalPoints) == "零点与极值"
              && UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncScanLine) == "水平穿线 y=m"
              && UnifiedShapePanel.KindOf(ContextItemId.FuncDerivative) == ContextItemKind.Toggle
              && UnifiedShapePanel.KindOf(ContextItemId.FuncCriticalPoints) == ContextItemKind.Toggle
              && UnifiedShapePanel.KindOf(ContextItemId.FuncScanLine) == ContextItemKind.Toggle,
              $"action={UnifiedShapePanel.KindOf(ContextItemId.FuncEditExpr)}");

        bool tookAxesOff = PanelClickCardItem(ContextItemId.Axes);
        Check("自定义函数·点「坐标系」关轴、一步撤销", tookAxesOff && !s.ShowAxes && Doc.UndoDepth == 1,
              $"took={tookAxesOff} axes={s.ShowAxes} undo={Doc.UndoDepth}");
        Check("自定义函数·撤销回坐标系开", Doc.Undo() && s.ShowAxes, $"axes={s.ShowAxes}");
        SettleFrames(40);

        bool moreOpen = PanelOpenMore();
        var Lm = UnifiedPanelLayoutNow();
        Check("自定义函数·「更多」溢出 7 行：导函数/零点极值/水平穿线/切线/解析式/网格/区间最值 + 设为默认样式",
              moreOpen && Lm.MoreCount == 7
              && Lm.MoreIds[0] == ContextItemId.FuncDerivative
              && Lm.MoreIds[1] == ContextItemId.FuncCriticalPoints
              && Lm.MoreIds[2] == ContextItemId.FuncScanLine
              && Lm.MoreIds[3] == ContextItemId.FuncTangent
              && Lm.MoreIds[4] == ContextItemId.FuncFormula
              && Lm.MoreIds[5] == ContextItemId.AxesGrid
              && Lm.MoreIds[6] == ContextItemId.FuncInterval
              && Array.IndexOf(Lm.MoreIds, ContextItemId.FuncTransform) < 0
              && Lm.MoreFooterId == ContextItemId.SaveAsDefault && !Lm.MoreFooterRect.IsEmpty,
              $"open={moreOpen} rows={Lm.MoreCount}");
        int undoBeforeMore = Doc.UndoDepth;
        bool tookDeriv = PanelClickMoreRow(ContextItemId.FuncDerivative);
        bool tookCrit = PanelClickMoreRow(ContextItemId.FuncCriticalPoints);
        bool tookScan = PanelClickMoreRow(ContextItemId.FuncScanLine);
        bool tookTan = PanelClickMoreRow(ContextItemId.FuncTangent);
        bool tookFor = PanelClickMoreRow(ContextItemId.FuncFormula);
        bool tookGrid = PanelClickMoreRow(ContextItemId.AxesGrid);
        bool tookInt = PanelClickMoreRow(ContextItemId.FuncInterval);
        Check("自定义函数·溢出七项依次置开、各一步撤销、弹层保持（含 M4 三开关）",
              tookDeriv && tookCrit && tookScan && tookTan && tookFor && tookGrid && tookInt
              && s.CustomFuncShowDerivative && s.CustomFuncShowCriticalPoints && s.CustomFuncShowScanLine
              && s.CustomFuncFlags == 0x07
              && s.FuncShowTangent && s.FuncShowFormula && s.Grid && s.FuncShowInterval
              && Doc.UndoDepth == undoBeforeMore + 7 && ConicPanel.MoreOpen,
              $"deriv={s.CustomFuncShowDerivative} crit={s.CustomFuncShowCriticalPoints} scan={s.CustomFuncShowScanLine} tan={s.FuncShowTangent} formula={s.FuncShowFormula} grid={s.Grid} int={s.FuncShowInterval} undo={Doc.UndoDepth}");
        SettleFrames(100);
        Check("自定义函数·全部辅助开可正常出帧（无异常）",
              !PassThrough && UnifiedPanelActive && ElemFuncGeometry.MainPolylines(s).Count >= 1,
              $"v={Doc.Version}");

        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check("自定义函数·9 颗手柄：切线 / 穿线 / 四轴端 / 区间两端 / 格距（无函数参数手柄）",
              hn == 9 && hs[0] == ShapeHandle.FuncTangent && hs[1] == ShapeHandle.FuncScanLine
              && hs[2] == ShapeHandle.AxisRight && hs[5] == ShapeHandle.AxisBottom
              && hs[6] == ShapeHandle.FuncIntervalA && hs[7] == ShapeHandle.FuncIntervalB
              && hs[8] == ShapeHandle.Vertex3,
              $"n={hn}");
        Check("自定义函数·切线几何有效（默认切点 x=0，k=1）",
              ElemFuncTangent.TryGetGeometry(s, out var tg) && tg.Valid && NearF(tg.Slope, 1f, 0.01f),
              $"slope={tg.Slope:F3}");
        Check("自定义函数·无函数参数手柄互译 + 穿线手柄互译",
              SelectionHandles.HandleOf(s, SelHandle.FuncParam) == ShapeHandle.None
              && SelectionHandles.HandleOf(s, SelHandle.FuncTangent) == ShapeHandle.FuncTangent
              && SelectionHandles.HandleOf(s, SelHandle.FuncScanLine) == ShapeHandle.FuncScanLine,
              $"p={SelectionHandles.HandleOf(s, SelHandle.FuncParam)} tan={SelectionHandles.HandleOf(s, SelHandle.FuncTangent)} scan={SelectionHandles.HandleOf(s, SelHandle.FuncScanLine)}");

        // M4 水平穿线手柄拖动：实时预览 y=m、自动吸附极值相切临界值、松手一条撤销。
        int undoBeforeScanDrag = Doc.UndoDepth;
        ElemFuncGeometry.LocalFrame4(s, out var sfo, out float sfu, out float sfMinU, out float sfMaxU,
            out float sfMinV, out float sfMaxV);
        float snapTol = MathF.Max((sfMaxV - sfMinV) * 0.03f, 10f / sfu);
        var scanHandleC = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.FuncScanLine);
        var minLocal = ElemFuncGeometry.ToLocal(sfo, sfu, sfMinU, sfMaxU, sfMinV, sfMaxV,
            (sfMinU + sfMaxU) * 0.5f, -1f / MathF.E + snapTol * 0.3f);
        var minCanvas = Vector2.Transform(minLocal, s.Transform);
        bool scanDown = SelectionGestureForTest(scanHandleC.X, scanHandleC.Y);
        UpdateSelectionGestureForTest(minCanvas.X, minCanvas.Y);
        SettleFrames(20);
        string scanReadout = VertexReadoutText ?? "";
        float scanPreview = VertexPreviewFuncScanY;
        bool scanWasDragging = SelDragging;
        int undoDuringScanDrag = Doc.UndoDepth;
        bool scanNoUndoYet = undoDuringScanDrag == undoBeforeScanDrag;
        EndSelectionGestureForTest();
        Check("自定义函数·拖水平穿线手柄实时碰极值吸附（相切极小 / 1 个交点，不提前进撤销）",
              scanDown && scanWasDragging && NearF(scanPreview, -1f / MathF.E, 0.02f)
              && scanReadout.Contains("1 个交点") && scanReadout.Contains("相切")
              && scanNoUndoYet,
              $"down={scanDown} dragging={scanWasDragging} preview={scanPreview:F4} readout={scanReadout} undoDuring={undoDuringScanDrag} before={undoBeforeScanDrag}");
        Check("自定义函数·松手提交一条 CustomFuncScanY 撤销动作（吸附值≈-1/e）",
              NearF(s.CustomFuncScanY, -1f / MathF.E, 0.02f) && Doc.UndoDepth == undoBeforeScanDrag + 1
              && float.IsNaN(VertexPreviewFuncScanY),
              $"scanY={s.CustomFuncScanY:F4} undo={Doc.UndoDepth} preview={VertexPreviewFuncScanY}");
        bool undoScanDrag = Doc.Undo();
        Check("自定义函数·撤销穿线拖动一步回到默认档",
              undoScanDrag && float.IsNaN(s.CustomFuncScanY) && Doc.UndoDepth == undoBeforeScanDrag,
              $"scanY={s.CustomFuncScanY} undo={Doc.UndoDepth}");
        SettleFrames(40);

        // 改公式动作：一步撤销回旧公式（弹窗确认后的同一条动作）。
        var act = new SetCustomFuncExprAction(s, "abs(x^2-2*x)");
        int undoBeforeEdit = Doc.UndoDepth;
        act.Redo(Doc);
        Doc.CommitInteractive(act);
        Check("自定义函数·改公式动作：几何 / 解析式即时更新、一步撤销",
              s.CustomFuncExpr == "abs(x^2-2*x)" && ElemFuncGeometry.FormatFormula(s) == "y = |x² - 2x|"
              && Doc.UndoDepth == undoBeforeEdit + 1
              && ElemFuncGeometry.MainPolylines(s).Count >= 1,
              $"expr={s.CustomFuncExpr} undo={Doc.UndoDepth}");
        bool undoneEdit = Doc.Undo();
        Check("自定义函数·撤销改公式回旧表达式", undoneEdit && s.CustomFuncExpr == "x*exp(x)"
              && ElemFuncGeometry.FormatFormula(s) == "y = x·eˣ",
              $"expr={s.CustomFuncExpr}");

        // 公式对话框（原生 Win32）：取消 / 自动填入表达式并确认。
        CustomFuncExprDialog.AutoCancelForTest = true;
        bool cancelled = !CustomFuncExprDialog.Ask(IntPtr.Zero, "x*exp(x)", out _);
        bool cancelOpened = CustomFuncExprDialog.LastOpenedForTest;
        CustomFuncExprDialog.AutoCancelForTest = false;
        Check("自定义函数·公式对话框 Esc/取消", cancelled && cancelOpened,
              $"cancelled={cancelled} opened={cancelOpened}");
        // 自定义函数·公式对话框确认返回输入表达式
        CustomFuncExprDialog.AutoConfirmTextForTest = "ln(x)/x";
        bool confirmed = CustomFuncExprDialog.Ask(IntPtr.Zero, "x*exp(x)", out string dlgExpr);
        CustomFuncExprDialog.AutoConfirmTextForTest = null;
        Check("自定义函数·公式对话框确认返回输入表达式",
              confirmed && CustomFuncExprDialog.LastOpenedForTest && dlgExpr == "ln(x)/x",
              $"confirmed={confirmed} expr={dlgExpr}");

        // ---- M2：一体化公式编辑器浮层（主行打开 / 384 宽 / 槽位 ≥36dp / 页签母图 / 触控键盘 / 实体键盘直通 / 一步撤销）----
        SettleFrames(30);
        bool feOpened = PanelClickCardItem(ContextItemId.FuncEditExpr);
        var Lfe = UnifiedPanelLayoutNow();
        bool feSlotsOk = feOpened && ConicPanel.FuncExprEditor.IsOpen
                         && ReferenceEquals(ConicPanel.FuncExprEditor.Target, s)
                         && !ConicPanel.MoreOpen && !ConicPanel.DropdownOpen && !ConicPanel.FuncTransformOpen
                         && Lfe != null && !Lfe.FuncExprEditorPopup.IsEmpty
                         && NearF((Lfe.FuncExprEditorPopup.MaxX - Lfe.FuncExprEditorPopup.MinX) / FurnitureDpi,
                              UnifiedShapePanel.FuncExprWidthLogical, 0.5f)
                         && Lfe.FuncExprEditorPopup.MinX >= FurnitureViewport.MinX
                         && Lfe.FuncExprEditorPopup.MaxX <= FurnitureViewport.MaxX
                         && Lfe.FuncExprEditorPopup.MinY >= FurnitureViewport.MinY
                         && Lfe.FuncExprEditorPopup.MaxY <= FurnitureViewport.MaxY;
        for (int i = 0; i < UnifiedShapePanel.FuncExprSlotCount && feSlotsOk; i++)
        {
            var rr = Lfe.FuncExprRects[i];
            if (rr.IsEmpty) continue;
            float wL = (rr.MaxX - rr.MinX) / FurnitureDpi;
            float hL = (rr.MaxY - rr.MinY) / FurnitureDpi;
            if (hL < 36f - 0.01f) feSlotsOk = false;
            if (UnifiedShapePanel.IsFuncExprKeySlot(i) ? wL < 42f - 0.01f : wL < 36f - 0.01f) feSlotsOk = false;
        }
        Check("自定义函数 2.0·主行打开 384dp 公式编辑器浮层、全部槽位 ≥36dp 且不越界",
              feSlotsOk,
              $"opened={feOpened} open={(Lfe != null && ConicPanel.FuncExprEditor.IsOpen)} "
              + $"w={(Lfe == null ? 0f : (Lfe.FuncExprEditorPopup.MaxX - Lfe.FuncExprEditorPopup.MinX) / FurnitureDpi):F1} "
              + $"more={ConicPanel.MoreOpen} ft={ConicPanel.FuncTransformOpen}");

        // 按住标题栏空白拖动挪位（运行态：不改模型、不进撤销）
        var LfeDrag0 = UnifiedPanelLayoutNow();
        var fePop0 = LfeDrag0.FuncExprEditorPopup;
        var feCloseR0 = LfeDrag0.FuncExprRects[(int)FuncExprSlot.Close];
        float feDragX = fePop0.MinX + MathF.Max(8f, (feCloseR0.MinX - fePop0.MinX) * 0.5f);
        float feDragY = (feCloseR0.MinY + feCloseR0.MaxY) * 0.5f;
        int undoBeforeFeDrag = Doc.UndoDepth;
        bool feDragDown = SelectionGestureForTest(feDragX, feDragY);
        bool feDragFlagOn = ConicPanel.FuncExprDragging;
        UpdateSelectionGestureForTest(feDragX + 26f * FurnitureDpi, feDragY + 14f * FurnitureDpi);
        EndSelectionGestureForTest();
        var LfeDrag1 = UnifiedPanelLayoutNow();
        var fePop1 = LfeDrag1.FuncExprEditorPopup;
        Check("自定义函数 2.0·按住标题栏拖动挪位（不改模型/不进撤销）",
              feDragDown && feDragFlagOn && !ConicPanel.FuncExprDragging
              && NearF(fePop1.MinX - fePop0.MinX, 26f * FurnitureDpi, 1.5f)
              && NearF(fePop1.MinY - fePop0.MinY, 14f * FurnitureDpi, 1.5f)
              && Doc.UndoDepth == undoBeforeFeDrag && s.CustomFuncExpr == "x*exp(x)",
              $"down={feDragDown} on={feDragFlagOn} d=({fePop1.MinX - fePop0.MinX:F1},{fePop1.MinY - fePop0.MinY:F1}) undo={Doc.UndoDepth}");

        bool ClickFuncExprSlot(FuncExprSlot slot)
        {
            var Lc = UnifiedPanelLayoutNow();
            if (Lc == null || Lc.FuncExprEditorPopup.IsEmpty) return false;
            var rr = Lc.FuncExprRects[(int)slot];
            if (rr.IsEmpty) return false;
            bool took = SelectionGestureForTest((rr.MinX + rr.MaxX) * 0.5f, (rr.MinY + rr.MaxY) * 0.5f);
            EndSelectionGestureForTest();
            return took;
        }

        bool tookTab2 = ClickFuncExprSlot(FuncExprSlot.Tab2);
        bool tookPreset = ClickFuncExprSlot(FuncExprSlot.Preset0);
        var edNow = ConicPanel.FuncExprEditor;
        Check("自定义函数 2.0·页签切到经典综合、点母图 |x²-2x| 实时美化预览",
              tookTab2 && tookPreset && edNow.IsOpen && edNow.ActiveTab == 2
              && edNow.Text == "|x^2-2x|" && edNow.IsValid
              && edNow.PrettyPreview == "y = |x² - 2x|",
              $"tab={tookTab2} preset={tookPreset} text={edNow.Text} preview={edNow.PrettyPreview}");

        bool tookClear = ClickFuncExprSlot(FuncExprSlot.Clear);
        bool clearInvalid = tookClear && edNow.Text == "" && !edNow.IsValid && edNow.ValidationError.Length > 0;
        bool tookLnKey = ClickFuncExprSlot(FuncExprSlot.KeyLn);
        bool lnCaretInside = edNow.Text == "ln()" && edNow.Caret == 3;
        bool tookXKey = ClickFuncExprSlot(FuncExprSlot.KeyX);
        Check("自定义函数 2.0·触控键盘：清空→非法、ln 插入 ln() 光标居中、x 补全 ln(x) 合法",
              clearInvalid && tookLnKey && lnCaretInside && tookXKey
              && edNow.Text == "ln(x)" && edNow.IsValid,
              $"clear={clearInvalid} ln={tookLnKey}/{lnCaretInside} text={edNow.Text} valid={edNow.IsValid}");

        bool kbBack = HandleFuncExprEditorKeyDown(new IntPtr(0x08), IntPtr.Zero);
        bool kbChar = HandleFuncExprEditorChar(new IntPtr('x'));
        bool kbEditOk = kbBack && kbChar && edNow.Text == "ln(x)" && edNow.Caret == 4;
        int undoBeforeKb = Doc.UndoDepth;
        bool kbEnter = HandleFuncExprEditorKeyDown(new IntPtr(0x0D), IntPtr.Zero);
        var recentNow = FuncExprEditorState.RecentSnapshot();
        Check("自定义函数 2.0·实体键盘直通：退格 / WM_CHAR / 回车提交记录历史并关闭",
              kbEditOk && kbEnter && !edNow.IsOpen && s.CustomFuncExpr == "ln(x)"
              && Doc.UndoDepth == undoBeforeKb + 1
              && recentNow.Count >= 1 && recentNow[0] == "ln(x)",
              $"edit={kbEditOk} enter={kbEnter} expr={s.CustomFuncExpr} undo={Doc.UndoDepth} recent={recentNow.Count}");
        bool undoKb = Doc.Undo();
        Check("自定义函数 2.0·公式编辑器提交可一步撤销回旧公式",
              undoKb && s.CustomFuncExpr == "x*exp(x)" && ElemFuncGeometry.FormatFormula(s) == "y = x·eˣ",
              $"undo={undoKb} expr={s.CustomFuncExpr}");

        bool reopenedFe = PanelClickCardItem(ContextItemId.FuncEditExpr);
        bool escFe = HandleFuncExprEditorKeyDown(new IntPtr(0x1B), IntPtr.Zero);
        Check("自定义函数 2.0·Esc 取消关闭浮层且不改公式",
              reopenedFe && escFe && !edNow.IsOpen && s.CustomFuncExpr == "x*exp(x)"
              && Doc.UndoDepth == undoBeforeKb,
              $"reopen={reopenedFe} esc={escFe} open={edNow.IsOpen} undo={Doc.UndoDepth}");
        SettleFrames(50);
        return (pass, fail);
    }

    // =====================================================================
    //  M3：含参自定义函数 $f(x; a)$ 参数滑块副行 E2E
    //  （副行出现 / 步进 / 量程切换 / 播放切换 / 轨道拖动一步撤销 / 公式编辑器含参模板）
    // =====================================================================

    private (int pass, int fail) PanelCustomFuncParamTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        static bool NearF(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;
        float cx = _virtualX + 700f, cy = _virtualY + 520f;

        Stroke MakeParamStroke(string expr, float a = 1f, float range = 5f)
        {
            var st = new Stroke
            {
                Tool = Tool.CustomFunc, Kind = StrokeKind.CustomFunc,
                Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f, ShowAxes = true,
                CustomFuncExpr = expr,
            };
            st.AddPoint(cx, cy, 1f, 0);
            st.SetEnd(cx + 300f, cy - 160f);
            ElemFuncCustom.ApplyCreationView(st, keepUnit: false);
            st.SetCustomFuncParam(a, range);
            return st;
        }

        // ---- 1) 含参公式 → 卡片下方自动出现参数滑块副行（≥336dp、轨道 ≥110dp） ----
        var s = MakeParamStroke("exp(x)-a*x-1");
        PanelSelect(s);
        var L = UnifiedPanelLayoutNow();
        Check("含参自定义函数·选中后自动展开参数滑块副行（HasParamRow/HasExtraRow）",
              UnifiedPanelActive && UnifiedShapePanel.HasParamRow(s) && UnifiedShapePanel.HasExtraRow(s)
              && UnifiedShapePanel.ExtraRowCount(s) == 1 && L != null && !L.ExtraRect.IsEmpty,
              L == null ? "layout null" : $"extra={L.ExtraRect.MinX:F0}..{L.ExtraRect.MaxX:F0} rows={UnifiedShapePanel.ExtraRowCount(s)}");
        var lay = L == null ? default : UnifiedShapePanel.ParamSliderFor(s, L, FurnitureDpi);
        Check("含参自定义函数·参数副行布局 336dp 宽、播放/步进/轨道/量程槽位齐全",
              L != null && !lay.IsEmpty
              && (L.Card.MaxX - L.Card.MinX) / FurnitureDpi >= 335.9f
              && NearF((lay.Play.MaxX - lay.Play.MinX) / FurnitureDpi, 30f, 0.1f)
              && NearF((lay.Minus.MaxX - lay.Minus.MinX) / FurnitureDpi, 26f, 0.1f)
              && NearF((lay.Plus.MaxX - lay.Plus.MinX) / FurnitureDpi, 26f, 0.1f)
              && NearF((lay.Track.MaxY - lay.Track.MinY) / FurnitureDpi, 28f, 0.1f)
              && (lay.Track.MaxX - lay.Track.MinX) / FurnitureDpi >= 109.9f
              && NearF((lay.Range.MaxX - lay.Range.MinX) / FurnitureDpi, 38f, 0.1f),
              L == null ? "layout null" : $"card={(L.Card.MaxX - L.Card.MinX) / FurnitureDpi:F1}dp track={(lay.Track.MaxX - lay.Track.MinX) / FurnitureDpi:F1}dp");
        Check("含参自定义函数·解析式附带参数值标签",
              ElemFuncGeometry.FormatFormula(s) == "y = eˣ - ax - 1  (a = 1)",
              ElemFuncGeometry.FormatFormula(s));

        bool ClickParamSlot(ParamSliderSlot slot)
        {
            var Lc = UnifiedPanelLayoutNow();
            if (Lc == null) return false;
            var lc = UnifiedShapePanel.ParamSliderFor(s, Lc, FurnitureDpi);
            if (lc.IsEmpty) return false;
            RectF r = slot switch
            {
                ParamSliderSlot.Play => lc.Play,
                ParamSliderSlot.Minus => lc.Minus,
                ParamSliderSlot.Track => lc.Track,
                ParamSliderSlot.Plus => lc.Plus,
                ParamSliderSlot.Range => lc.Range,
                _ => lc.Value,
            };
            bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
            EndSelectionGestureForTest();
            return took;
        }

        // ---- 2) [−]/[+] 步进 ±0.1，一步撤销 ----
        bool tookPlus = ClickParamSlot(ParamSliderSlot.Plus);
        Check("含参自定义函数·点 [+] 步进 a 1→1.1、一步撤销",
              tookPlus && NearF(s.CustomFuncParamA, 1.1f) && Doc.UndoDepth == 1,
              $"took={tookPlus} a={s.CustomFuncParamA:F2} undo={Doc.UndoDepth}");
        bool tookMinus = ClickParamSlot(ParamSliderSlot.Minus);
        Check("含参自定义函数·点 [−] 步进 a 1.1→1.0、再一步撤销",
              tookMinus && NearF(s.CustomFuncParamA, 1f) && Doc.UndoDepth == 2,
              $"took={tookMinus} a={s.CustomFuncParamA:F2} undo={Doc.UndoDepth}");
        bool undo1 = Doc.Undo();
        bool undo2 = Doc.Undo();
        Check("含参自定义函数·步进各为独立一步撤销（Ctrl+Z 两次回 1）",
              undo1 && undo2 && NearF(s.CustomFuncParamA, 1f) && Doc.UndoDepth == 0,
              $"undo={undo1}/{undo2} a={s.CustomFuncParamA:F2} depth={Doc.UndoDepth}");

        // ---- 3) 量程 [±5] 循环 ±5→±10→±2，并自动夹紧当前 a ----
        s.SetCustomFuncParam(3f, 5f);
        Doc.ClearHistory();
        bool tookR1 = ClickParamSlot(ParamSliderSlot.Range);
        Check("含参自定义函数·量程循环 ±5→±10、a 保持 3、一步撤销",
              tookR1 && NearF(s.CustomFuncParamRange, 10f) && NearF(s.CustomFuncParamA, 3f)
              && Doc.UndoDepth == 1,
              $"took={tookR1} range={s.CustomFuncParamRange} a={s.CustomFuncParamA:F2} undo={Doc.UndoDepth}");
        bool tookR2 = ClickParamSlot(ParamSliderSlot.Range);
        Check("含参自定义函数·量程循环 ±10→±2、当前 a 自动夹紧 3→2、一步撤销",
              tookR2 && NearF(s.CustomFuncParamRange, 2f) && NearF(s.CustomFuncParamA, 2f)
              && Doc.UndoDepth == 2,
              $"took={tookR2} range={s.CustomFuncParamRange} a={s.CustomFuncParamA:F2} undo={Doc.UndoDepth}");
        bool tookR3 = ClickParamSlot(ParamSliderSlot.Range);
        Check("含参自定义函数·量程循环 ±2→±5、a 保持 2、一步撤销",
              tookR3 && NearF(s.CustomFuncParamRange, 5f) && NearF(s.CustomFuncParamA, 2f)
              && Doc.UndoDepth == 3,
              $"took={tookR3} range={s.CustomFuncParamRange} a={s.CustomFuncParamA:F2} undo={Doc.UndoDepth}");
        bool undoRange = Doc.Undo();
        Check("含参自定义函数·撤销量程切换恢复 ±2 / a=2",
              undoRange && NearF(s.CustomFuncParamRange, 2f) && NearF(s.CustomFuncParamA, 2f),
              $"range={s.CustomFuncParamRange} a={s.CustomFuncParamA:F2}");

        // ---- 4) [▶/⏸] 播放往复动画：不产生撤销历史；暂停后值保持 ----
        s.SetCustomFuncParam(0f, 5f);
        Doc.ClearHistory();
        SettleFrames(20);
        float aBeforePlay = s.CustomFuncParamA;
        bool tookPlay = ClickParamSlot(ParamSliderSlot.Play);
        Check("含参自定义函数·点 [▶] 启动往复动画、不产生撤销历史",
              tookPlay && ConicPanel.ParamAnimPlaying
              && ReferenceEquals(ConicPanel.ParamAnimStroke, s) && Doc.UndoDepth == 0,
              $"took={tookPlay} playing={ConicPanel.ParamAnimPlaying} undo={Doc.UndoDepth}");
        SettleFrames(180);
        float aAfterPlay = s.CustomFuncParamA;
        Check("含参自定义函数·播放中参数随帧推进（不写撤销）",
              MathF.Abs(aAfterPlay - aBeforePlay) > 0.02f && Doc.UndoDepth == 0,
              $"a {aBeforePlay:F2}→{aAfterPlay:F2} undo={Doc.UndoDepth}");
        bool tookPause = ClickParamSlot(ParamSliderSlot.Play);
        float aPaused = s.CustomFuncParamA;
        SettleFrames(120);
        Check("含参自定义函数·再点 [⏸] 暂停、保留当前值且不再推进",
              tookPause && !ConicPanel.ParamAnimPlaying
              && NearF(s.CustomFuncParamA, aPaused, 1e-4f) && Doc.UndoDepth == 0,
              $"playing={ConicPanel.ParamAnimPlaying} a={aPaused:F2}→{s.CustomFuncParamA:F2} undo={Doc.UndoDepth}");

        // ---- 5) 轨道拖动：跟手、一步撤销、绝不带动整个函数移动 ----
        s.SetCustomFuncParam(1f, 5f);
        Doc.ClearHistory();
        SettleFrames(10);
        var transform0 = s.Transform;
        var p0 = new Vector2(s.Points[0].X, s.Points[0].Y);
        var Ld = UnifiedPanelLayoutNow();
        var layd = UnifiedShapePanel.ParamSliderFor(s, Ld, FurnitureDpi);
        float trackY = (layd.Track.MinY + layd.Track.MaxY) * 0.5f;
        float startX = UnifiedShapePanel.ParamXOfValue(layd, 0f, 5f);
        float targetX = UnifiedShapePanel.ParamXOfValue(layd, MathF.E, 5f);
        bool dragDown = SelectionGestureForTest(startX, trackY);
        bool dragging = ConicPanel.ParamSliderDragging && SelDragging;
        Doc.StructureChangedSinceRender = false;
        PanelDragMoveForTest(targetX, trackY);
        Check("含参自定义函数·拖动中曲线所在的块标成要重画（不标的话曲线松手才动）",
              Doc.StructureChangedSinceRender, $"structure={Doc.StructureChangedSinceRender}");
        bool liveSnapped = NearF(s.CustomFuncParamA, MathF.E, 2e-3f);
        bool noUndoYet = Doc.UndoDepth == 0;
        bool notMoved = s.Transform.Equals(transform0)
                        && Vector2.Distance(new Vector2(s.Points[0].X, s.Points[0].Y), p0) < 1e-4f;
        Check("含参自定义函数·按住轨道拖动：实时更新 a 并强吸附经典值 ±e、不带动函数",
              dragDown && dragging && liveSnapped && noUndoYet && notMoved,
              $"down={dragDown} dragging={dragging} a={s.CustomFuncParamA:F4} undo={Doc.UndoDepth} moved={!notMoved}");
        EndPanelDragForTest(targetX, trackY);
        Check("含参自定义函数·松手提交一条 SetCustomFuncParamAction（从起手 a=1 到 e）",
              !ConicPanel.ParamSliderDragging && NearF(s.CustomFuncParamA, MathF.E, 2e-3f)
              && Doc.UndoDepth == 1,
              $"drag={ConicPanel.ParamSliderDragging} a={s.CustomFuncParamA:F4} undo={Doc.UndoDepth}");
        bool undoDrag = Doc.Undo();
        Check("含参自定义函数·撤销轨道拖动一步回起手值 a=1",
              undoDrag && NearF(s.CustomFuncParamA, 1f),
              $"a={s.CustomFuncParamA:F2} depth={Doc.UndoDepth}");
        bool redoDrag = Doc.Redo();
        Check("含参自定义函数·重做轨道拖动回 e",
              redoDrag && NearF(s.CustomFuncParamA, MathF.E, 2e-3f),
              $"a={s.CustomFuncParamA:F4}");
        SettleFrames(40);

        // ---- 6) 公式编辑器选入含参模板提交：a 非法回 1、副行自动出现 ----
        var editorStroke = MakeParamStroke("x*exp(x)");
        editorStroke.CustomFuncParamA = float.NaN;
        PanelSelect(editorStroke);
        var Le0 = UnifiedPanelLayoutNow();
        bool noRowBefore = Le0 != null && Le0.ExtraRect.IsEmpty
                           && !UnifiedShapePanel.HasParamRow(editorStroke);
        bool opened = PanelClickCardItem(ContextItemId.FuncEditExpr);
        bool tab3 = ClickFuncExprSlotForTest(FuncExprSlot.Tab3);
        var ed = ConicPanel.FuncExprEditor;
        int presetIdx = -1;
        for (int i = 0; i < ed.PresetCount; i++)
        {
            if (ElemFuncCustom.UsesParamA(ed.PresetAt(ed.ActiveTab, i).Expr)) { presetIdx = i; break; }
        }
        bool pickedPreset = presetIdx >= 0
                            && ClickFuncExprSlotForTest((FuncExprSlot)((int)FuncExprSlot.Preset0 + presetIdx));
        string pickedExpr = ed.Text;
        bool applied = ClickFuncExprSlotForTest(FuncExprSlot.Apply);
        var Le1 = UnifiedPanelLayoutNow();
        Check("含参自定义函数·公式编辑器选含参模板提交：a 非法重置 1、副行自动出现",
              noRowBefore && opened && tab3 && pickedPreset && applied
              && editorStroke.CustomFuncExpr == pickedExpr
              && ElemFuncCustom.UsesParamA(editorStroke.CustomFuncExpr)
              && NearF(editorStroke.CustomFuncParamA, 1f)
              && UnifiedShapePanel.HasParamRow(editorStroke)
              && Le1 != null && !Le1.ExtraRect.IsEmpty,
              $"open={opened} tab3={tab3} preset={presetIdx} expr={editorStroke.CustomFuncExpr} a={editorStroke.CustomFuncParamA:F2} extra={(Le1 != null && !Le1.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        SettleFrames(50);
        return (pass, fail);

        bool ClickFuncExprSlotForTest(FuncExprSlot slot)
        {
            var Lc = UnifiedPanelLayoutNow();
            if (Lc == null || Lc.FuncExprEditorPopup.IsEmpty) return false;
            var rr = Lc.FuncExprRects[(int)slot];
            if (rr.IsEmpty) return false;
            bool took = SelectionGestureForTest((rr.MinX + rr.MaxX) * 0.5f, (rr.MinY + rr.MaxY) * 0.5f);
            EndSelectionGestureForTest();
            return took;
        }
    }

    // =====================================================================
    //  图像变换 2.0：13 类函数主行直达 + 单卡独立浮层 E2E
    // =====================================================================

    private (int pass, int fail) PanelFuncTransformTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        static bool NearF(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;
        float cx = _virtualX + 720f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.Sine, Kind = StrokeKind.Sine,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f, ShowAxes = true,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.SetEnd(cx + 320f, cy - 170f);
        ElemFuncTrig.ApplyCreationView(s, keepUnit: false);
        PanelSelect(s);
        Check("图像变换·默认恒等干净、原图虚线默认开",
              !s.HasFuncTransform && s.FuncShowOrigGhost && NearF(s.FuncScaleX, 1f)
              && NearF(s.FuncScaleY, 1f) && s.FuncFlipMask == 0,
              $"has={s.HasFuncTransform} ghost={s.FuncShowOrigGhost}");
        bool open = PanelOpenFuncTransform();
        var L = UnifiedPanelLayoutNow();
        bool sizeOk = open && L != null && NearF((L.FuncTransformPopup.MaxX - L.FuncTransformPopup.MinX) / FurnitureDpi,
            288f, 1f) && !ConicPanel.MoreOpen && L.MorePopup.IsEmpty;
        bool slotsOk = open;
        if (L != null)
            for (int i = 0; i < UnifiedShapePanel.FuncTransformSlotCount && slotsOk; i++)
            {
                if (!UnifiedShapePanel.IsFuncTransformClickable((FuncTransformSlot)i)) continue;
                var r = L.FuncTransformRects[i];
                slotsOk &= (r.MaxY - r.MinY) / FurnitureDpi >= 36f - 0.01f
                           && (r.MaxX - r.MinX) / FurnitureDpi >= 36f - 0.01f;
            }
        Check("图像变换·主行直达打开 288 宽单卡浮层、所有按钮 ≥36dp、更多不同时展开",
              sizeOk && slotsOk, $"open={open} width={(L == null ? 0f : (L.FuncTransformPopup.MaxX - L.FuncTransformPopup.MinX) / FurnitureDpi):F1} slots={slotsOk} more={ConicPanel.MoreOpen}");

        // 按住单卡顶部空白拖动挪位（运行态：不改模型、不进撤销；拖出偏移后布局实时跟随）
        var Ldrag0 = UnifiedPanelLayoutNow();
        var popDrag0 = Ldrag0.FuncTransformPopup;
        float dragStartX = (popDrag0.MinX + popDrag0.MaxX) * 0.5f;
        float dragStartY = popDrag0.MinY + 3f * FurnitureDpi;
        int undoBeforeDrag = Doc.UndoDepth;
        bool dragDown = SelectionGestureForTest(dragStartX, dragStartY);
        bool dragFlagOn = ConicPanel.FuncTransformDragging;
        UpdateSelectionGestureForTest(dragStartX + 30f * FurnitureDpi, dragStartY + 18f * FurnitureDpi);
        EndSelectionGestureForTest();
        var Ldrag1 = UnifiedPanelLayoutNow();
        var popDrag1 = Ldrag1.FuncTransformPopup;
        Check("图像变换 2.0·按住顶部空白拖动挪位（不改模型/不进撤销）",
              dragDown && dragFlagOn && !ConicPanel.FuncTransformDragging
              && NearF(popDrag1.MinX - popDrag0.MinX, 30f * FurnitureDpi, 1.5f)
              && NearF(popDrag1.MinY - popDrag0.MinY, 18f * FurnitureDpi, 1.5f)
              && Doc.UndoDepth == undoBeforeDrag && !s.HasFuncTransform,
              $"down={dragDown} on={dragFlagOn} d=({popDrag1.MinX - popDrag0.MinX:F1},{popDrag1.MinY - popDrag0.MinY:F1}) undo={Doc.UndoDepth}");

        bool tookAbs = PanelClickFuncTransformSlot(FuncTransformSlot.AbsOuter);
        bool tookInner = PanelClickFuncTransformSlot(FuncTransformSlot.AbsInner);
        bool tookShiftX = PanelClickFuncTransformSlot(FuncTransformSlot.ShiftXPlus);
        bool tookShiftY = PanelClickFuncTransformSlot(FuncTransformSlot.ShiftYPlus);
        bool tookScaleX = PanelClickFuncTransformSlot(FuncTransformSlot.ScaleXTwo);
        bool tookScaleY = PanelClickFuncTransformSlot(FuncTransformSlot.ScaleYHalf);
        bool tookGhost = PanelClickFuncTransformSlot(FuncTransformSlot.GhostToggle);
        Check("图像变换·|f(x)| / f(|x|) / h+π/6 / k+1 / ω=2 / A=½ / 原图虚线 逐项立即生效并各一步撤销",
              tookAbs && tookInner && tookShiftX && tookShiftY && tookScaleX && tookScaleY && tookGhost
              && s.FuncFlipMask == 3 && NearF(s.FuncShiftX, MathF.PI / 6f)
              && NearF(s.FuncShiftY, 1f) && NearF(s.FuncScaleX, 2f) && NearF(s.FuncScaleY, 0.5f)
              && !s.FuncShowOrigGhost && Doc.UndoDepth == 7 && ConicPanel.FuncTransformOpen,
              $"mask={s.FuncFlipMask} h={s.FuncShiftX:F3} k={s.FuncShiftY} ω={s.FuncScaleX} A={s.FuncScaleY} ghost={s.FuncShowOrigGhost} undo={Doc.UndoDepth}");
        Check("图像变换·解析式自动包装、曲线/原图虚线与动切线可采样",
              ElemFuncGeometry.FormatFormula(s).StartsWith("y = |") && ElemFuncGeometry.MainPolylines(s).Count >= 1
              && ElemFuncTransform.OriginalPolylines(s).Count >= 1
              && ElemFuncTangent.TryValueAndSlope(s, MathF.PI / 6f + 0.3f, out _, out _),
              ElemFuncGeometry.FormatFormula(s));
        SettleFrames(80);

        bool tookReset = PanelClickFuncTransformSlot(FuncTransformSlot.Reset);
        Check("图像变换·一键复位回恒等变换 + 原图虚线默认开、一步撤销",
              tookReset && !s.HasFuncTransform && s.FuncShowOrigGhost && NearF(s.FuncScaleX, 1f)
              && NearF(s.FuncScaleY, 1f) && s.FuncFlipMask == 0 && Doc.UndoDepth == 8,
              $"has={s.HasFuncTransform} mask={s.FuncFlipMask} ghost={s.FuncShowOrigGhost} undo={Doc.UndoDepth}");
        bool undone = Doc.Undo();
        Check("图像变换·Ctrl+Z 撤销复位回到旧变换",
              undone && s.HasFuncTransform && s.FuncFlipMask == 3 && NearF(s.FuncShiftX, MathF.PI / 6f)
              && NearF(s.FuncScaleY, 0.5f) && !s.FuncShowOrigGhost,
              $"mask={s.FuncFlipMask} h={s.FuncShiftX:F3} A={s.FuncScaleY}");
        SettleFrames(40);

        // 点画布空白自动收起弹层
        var L2 = UnifiedPanelLayoutNow();
        bool outside = TryClickUnifiedPanel(L2.Card.MinX - 60f, L2.Card.MinY - 60f,
            SelectionHandles.FrameOf(Doc.Selected), LiveSelectionFrame.CanvasAabb);
        Check("图像变换·点画布空白收起单卡面板",
              !outside && !ConicPanel.FuncTransformOpen && !ConicPanel.MoreOpen
              && ConicPanel.FuncTransformOffset == Vector2.Zero,
              $"consumed={outside} ft={ConicPanel.FuncTransformOpen} more={ConicPanel.MoreOpen} offset={ConicPanel.FuncTransformOffset}");
        SettleFrames(40);

        // 重新打开后 Esc 自动收起
        bool reopened = PanelOpenFuncTransform();
        Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(0x1B), IntPtr.Zero);
        Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYUP, new IntPtr(0x1B), IntPtr.Zero);
        SettleFrames(60);
        Check("图像变换·Esc 自动收起单卡面板",
              reopened && !ConicPanel.FuncTransformOpen && !ConicPanel.MoreOpen,
              $"reopened={reopened} ft={ConicPanel.FuncTransformOpen} more={ConicPanel.MoreOpen}");

        // 普通函数步长 1 与翻折对称另外两位（f(-x) / -f(x)）
        var e = new Stroke
        {
            Tool = Tool.Exponential, Kind = StrokeKind.Exponential,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f, ShowAxes = true,
        };
        e.AddPoint(cx, cy, 1f, 0);
        e.SetEnd(cx + 300f, cy - 170f);
        PanelSelect(e);
        bool openE = PanelOpenFuncTransform();
        bool plusE = PanelClickFuncTransformSlot(FuncTransformSlot.ShiftXPlus);
        bool flipX = PanelClickFuncTransformSlot(FuncTransformSlot.FlipXAxis);
        bool flipY = PanelClickFuncTransformSlot(FuncTransformSlot.FlipYAxis);
        Check("图像变换·普通函数 h 步长 1、-f(x) 与 f(-x) 合成原点对称",
              openE && plusE && flipX && flipY && NearF(e.FuncShiftX, 1f)
              && e.FuncFlipMask == (ElemFuncTransform.MaskFlipXAxis | ElemFuncTransform.MaskFlipYAxis)
              && Doc.UndoDepth == 3,
              $"h={e.FuncShiftX} mask={e.FuncFlipMask} undo={Doc.UndoDepth}");

        // 新控件：贴图 / 步长胶囊 / 先平移后伸缩 / ⅓ 档位 / 去上翻下 / 复位清 Bit4
        bool tookFormula = PanelClickFuncTransformSlot(FuncTransformSlot.FormulaToggle);
        bool formulaOn = e.FuncShowFormula;
        bool stepToggle = PanelClickFuncTransformSlot(FuncTransformSlot.StepModeToggle);
        int stepAfter = ConicPanel.FuncTransformStepMode;
        bool orderShift = PanelClickFuncTransformSlot(FuncTransformSlot.OrderShiftFirst);
        bool scaleXThird = PanelClickFuncTransformSlot(FuncTransformSlot.ScaleXThird);
        bool absNeg = PanelClickFuncTransformSlot(FuncTransformSlot.AbsOuterNeg);
        Check("图像变换 2.0·贴图 / 步长胶囊 / 先平移后伸缩 / ω=⅓ / -|f(x)| 均生效",
              tookFormula && formulaOn && stepToggle && stepAfter == 1
              && orderShift && (e.FuncFlipMask & ElemFuncTransform.MaskShiftFirst) != 0
              && scaleXThird && NearF(e.FuncScaleX, 1f / 3f, 1e-4f)
              && absNeg && (e.FuncFlipMask & (ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis))
                  == (ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis),
              $"formula={formulaOn} step={stepAfter} mask={e.FuncFlipMask} ω={e.FuncScaleX:F3}");
        bool reset2 = PanelClickFuncTransformSlot(FuncTransformSlot.Reset);
        Check("图像变换 2.0·复位清零 MaskShiftFirst 并恢复原图虚线",
              reset2 && !e.HasFuncTransform && e.FuncFlipMask == 0 && e.FuncShowOrigGhost,
              $"mask={e.FuncFlipMask} has={e.HasFuncTransform} ghost={e.FuncShowOrigGhost}");

        // 从「更多」打开时自动收起图像变换单卡（切换回更多不双卡并排）
        bool moreTook = PanelOpenMore();
        Check("图像变换 2.0·点「更多」自动收起图像变换单卡",
              moreTook && ConicPanel.MoreOpen && !ConicPanel.FuncTransformOpen,
              $"moreTook={moreTook} more={ConicPanel.MoreOpen} ft={ConicPanel.FuncTransformOpen}");
        bool ftAgain = PanelClickCardItem(ContextItemId.FuncTransform);
        Check("图像变换 2.0·点主行图像变换自动收起「更多」（单卡独立）",
              ftAgain && ConicPanel.FuncTransformOpen && !ConicPanel.MoreOpen,
              $"ft={ConicPanel.FuncTransformOpen} more={ConicPanel.MoreOpen}");
        SettleFrames(60);
        return (pass, fail);
    }

    // =====================================================================
    //  收官增强 1：统一面板「更多」最底部「设为默认样式」E2E（保存偏好 / 全关恢复极简 / 关闭弹层 / Toast）
    // =====================================================================

    private (int pass, int fail) PanelSaveDefaultPrefsTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-42} {detail}");
        }
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = Tool.Triangle, Kind = StrokeKind.Triangle,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy - 170f, 1f, 0);
        s.AddPoint(cx - 220f, cy + 160f, 1f, 0);
        s.AddPoint(cx + 220f, cy + 160f, 1f, 0);
        s.PreparePlaneGeom2Edit();
        PanelSelect(s);
        ClearToast();
        bool open = PanelOpenMore();
        bool tookLabels = PanelClickMoreRow(ContextItemId.VertexLabels);
        var L = UnifiedPanelLayoutNow();
        bool footerOk = L != null && L.MoreFooterId == ContextItemId.SaveAsDefault && !L.MoreFooterRect.IsEmpty;
        int undoBefore = Doc.UndoDepth;
        bool tookSave = PanelClickMoreFooter();
        Check("设为默认样式·底部动作行存在且点击后关闭弹层、不改撤销栈",
              open && tookLabels && footerOk && tookSave && !ConicPanel.MoreOpen && Doc.UndoDepth == undoBefore,
              $"open={open} labels={tookLabels} footer={footerOk} took={tookSave} more={ConicPanel.MoreOpen}");
        Check("设为默认样式·Toast 提示已记住「三角形」的默认显示开关",
              ToastText == "已记住「三角形」的默认显示开关", ToastText);
        Check("设为默认样式·按 StrokeKind 写入偏好（含顶点字母位）",
              ShapeDefaultPrefs.TryGet(StrokeKind.Triangle, out uint savedMask) && (savedMask & (1u << 14)) != 0,
              $"mask={savedMask}");

        ClearToast();
        bool open2 = PanelOpenMore();
        bool tookOff = PanelClickMoreRow(ContextItemId.VertexLabels);
        bool tookRestore = PanelClickMoreFooter();
        Check("全关再点设为默认样式·关闭弹层并提示恢复「三角形」极简默认",
              open2 && tookOff && !s.ShowVertexLabels && tookRestore && !ConicPanel.MoreOpen
              && ToastText == "已恢复「三角形」极简默认",
              $"open={open2} off={tookOff} took={tookRestore} toast={ToastText}");
        Check("全关再点设为默认样式·清除该种类偏好",
              !ShapeDefaultPrefs.TryGet(StrokeKind.Triangle, out _), "cleared");
        ClearToast();
        return (pass, fail);
    }

    /// <summary>P2 平面几何 E2E 拖动小工具：按下 → 更新 → 读胶囊 → 抬笔（走正式定义元素手柄快路）。</summary>
    private bool DragPlaneHandle(Vector2 from, Vector2 to, out string readout, out VertexReadoutKind readoutKind)
    {
        readout = null;
        readoutKind = VertexReadoutKind.None;
        if (!SelectionGestureForTest(from.X, from.Y)) return false;
        UpdateSelectionGestureForTest(to.X, to.Y);
        SettleFrames(50);
        readout = VertexReadoutText ?? "";
        readoutKind = VertexReadout;
        EndSelectionGestureForTest();
        SettleFrames(60);
        return true;
    }

    private void ShapeConicShow(string dir)
    {
        Directory.CreateDirectory(dir);
        PassMode = PassThroughMode.LayeredTransparent;
        PassThrough = false;
        BoardOn = true;
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        Tool = Tool.Marquee;
        void Shot(string name, Stroke s, Action prep = null, bool withAux = false)
        {
            Doc.Clear(); Doc.ClearHistory();
            Tool = Tool.Marquee; CloseSelectionMenu(); ConicPanel.MoreOpen = false; ConicPanel.DropdownOpen = false;
            Doc.AddStroke(s);
            Doc.ClearHistory();
            Doc.SelectOnly(new[] { s });
            SettleFrames(120);
            prep?.Invoke();
            Doc.InvalidateAll();
            SettleFrames(100);
            var L = UnifiedPanelLayoutNow();
            var region = LiveSelectionFrame.CanvasAabb;
            if (withAux) region = UnifiedPanelKeepOut(Doc.Selected[0], region);
            if (L != null)
            {
                region.Add(L.Card);
                if (!L.DropdownPopup.IsEmpty) region.Add(L.DropdownPopup);
                if (!L.MorePopup.IsEmpty) region.Add(L.MorePopup); var sm = SelectionMenuRectNow(); if (!sm.IsEmpty) region.Add(sm);
            }
            if (region.IsEmpty) return;
            string path = Path.Combine(dir, name + ".png");
            bool ok = OffscreenFloatingShot(path, region.Inflate(46f));
            Console.WriteLine($"  {name}: {(ok ? "OK" : "失败")} {path}");
        }

        Shot("conic-focusellipse-default", PanelNewPilot(PilotKind.FocusEllipse));
        Shot("conic-focusellipse-allon", PanelNewPilot(PilotKind.FocusEllipse),
            () => { var s = Doc.Selected[0]; s.SetFocusTriangle(true); s.SetShowAxes(true); ConicPanel.LayoutRevision++; });
        Shot("conic-hyperbola-default", PanelNewPilot(PilotKind.Hyperbola));
        Shot("conic-hyperbola-allon", PanelNewPilot(PilotKind.Hyperbola),
            () => { var s = Doc.Selected[0]; s.SetShowAxes(true); s.SetShowAsymptotes(true); s.SetHyperbolaFocusTriangle(true); ConicPanel.LayoutRevision++; });
        Shot("conic-hyperbola-dropdown", PanelNewPilot(PilotKind.Hyperbola),
            () => { ConicPanel.DropdownOpen = true; ConicPanel.DropdownStroke = Doc.Selected[0]; });
        Shot("conic-hyperbola-demo", PanelNewPilot(PilotKind.Hyperbola),
            () => { var s = Doc.Selected[0]; EnterConicDemo(s); s.ConicDemoPlaying = false; s.SetShowAxes(true); ConicPanel.LayoutRevision++; });
        Shot("conic-parabola-default", PanelNewPilot(PilotKind.Parabola));
        Shot("conic-parabola-definition", PanelNewPilot(PilotKind.Parabola),
            () => { var s = Doc.Selected[0]; s.SetParabolaShowDefinition(true); ConicPanel.LayoutRevision++; });
        Shot("conic-parabola-allon-demo", PanelNewPilot(PilotKind.Parabola),
            () => { var s = Doc.Selected[0]; EnterConicDemo(s); s.ConicDemoPlaying = false; s.SetShowAxes(true); s.SetParabolaShowDirectrix(true); ConicPanel.LayoutRevision++; });
        // 2026-12-23 图标化改版：数学区只留图标按钮 + 「更多」溢出弹层（不常用项收在里面）。
        Shot("conic-hyperbola-more", PanelNewPilot(PilotKind.Hyperbola),
            () => { var s = Doc.Selected[0]; s.SetShowAxes(true); ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++; });
        Shot("conic-parabola-more", PanelNewPilot(PilotKind.Parabola),
            () => { var s = Doc.Selected[0]; s.SetShowAxes(true); ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++; });
        Shot("conic-hyperbola-demo-more", PanelNewPilot(PilotKind.Hyperbola),
            () => { var s = Doc.Selected[0]; EnterConicDemo(s); s.ConicDemoPlaying = false; s.SetShowAxes(true); ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++; }); Shot("conic-focusellipse-demo-more", PanelNewPilot(PilotKind.FocusEllipse), () => { var s = Doc.Selected[0]; EnterConicDemo(s); s.ConicDemoPlaying = false; s.SetShowAxes(true); ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++; }); Shot("conic-focusellipse-demo-more-pinned", PanelNewPilot(PilotKind.FocusEllipse), () => { var s = Doc.Selected[0]; EnterConicDemo(s); s.ConicDemoPlaying = false; s.SetShowAxes(true); s.SetFocusTriangle(true); ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++; }); Shot("conic-focusellipse-generic-more", PanelNewPilot(PilotKind.FocusEllipse), () => { OpenSelectionMenuForTest(false); });
        // 2026-12-23 椭圆体验修复出图：竖直椭圆（焦点在 y 轴上、坐标系 x 右 y 上）。
        Shot("conic-ellipse-vertical-axes", PanelVerticalEllipse(),
            () => { var s = Doc.Selected[0]; s.SetFocusTriangle(true); s.SetShowAxes(true); ConicPanel.LayoutRevision++; });
        Shot("conic-ellipse-vertical-demo", PanelVerticalEllipse(),
            () => { var s = Doc.Selected[0]; EnterConicDemo(s); s.ConicDemoPlaying = false; s.SetShowAxes(true); ConicPanel.LayoutRevision++; });
        // 2026-12-26 精修：焦点弦 + 焦点三角形 P + 坐标系同开（核对 A/B/M 白底胶囊标签与手柄避让）。
        Shot("conic-focalchord-ellipse-p", PanelNewPilot(PilotKind.FocusEllipse), () => { var s = Doc.Selected[0]; s.SetFocusTriangle(true); s.SetConicFocalChord(true); s.SetConicFocalChordAngleDeg(60f); s.SetShowAxes(true); ConicPanel.LayoutRevision++; });
        // 2026-12-26 P2 阶段 2：单位圆（三角函数线）与正态分布曲线出图。
        float ucx = _virtualX + 760f, ucy = _virtualY + 520f;
        Stroke MakeUc()
        {
            var u = new Stroke
            {
                Tool = Tool.UnitCircle, Kind = StrokeKind.UnitCircle,
                Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
            };
            u.AddPoint(ucx, ucy, 1f, 0);
            u.AddPoint(ucx + 170f, ucy, 1f, 0);
            u.MarkUnitCircleDefaults();
            return u;
        }
        Stroke MakeNd()
        {
            var n = new Stroke
            {
                Tool = Tool.NormalDist, Kind = StrokeKind.NormalDist,
                Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f, ShowAxes = true,
            };
            n.AddPoint(ucx, ucy, 1f, 0);
            n.SetEnd(ucx + 300f, ucy + 120f);
            ElemFuncNormal.ApplyCreationView(n, keepUnit: false);
            return n;
        }
        Shot("unitcircle-default", MakeUc());
        Shot("unitcircle-allon", MakeUc(), () =>
        {
            var s = Doc.Selected[0];
            s.UnitUseRadian = true; s.UnitShowSpecialAnglesOn = true;
            s.UnitShowQuadrantSignsOn = true; s.UnitShowCoordLabelOn = true;
            s.SetUnitCircleAngle(MathF.PI / 4f);
            ConicPanel.LayoutRevision++;
        });
        Shot("normal-default", MakeNd());
        Shot("normal-allon", MakeNd(), () =>
        {
            var s = Doc.Selected[0];
            s.FocusTriangle = true;            // 3σ 区间
            s.FuncShowAreaRect = true;         // 对称轴
            s.FuncShowInterval = true;         // 区间概率
            s.FuncShowFormula = true;          // 解析式
            s.FuncShowTangent = true;          // 切线
            s.SetFuncParam(1f); s.SetFuncParamB(0f);
            s.SetFuncInterval(0f, 2f);
            ConicPanel.LayoutRevision++;
        });
        // 2026-12-23 第三轮：局部坐标系同笔宽 + 网格（存 s.Grid，细淡实线）＋「更多」里勾网格。
        Shot("conic-focusellipse-grid", PanelNewPilot(PilotKind.FocusEllipse),
            () => { var s = Doc.Selected[0]; s.SetShowAxes(true); s.Grid = true; s.InvalidateMetrics(); s.SetFocusTriangle(true); ConicPanel.LayoutRevision++; }, withAux: true);
        _quit = true;
    }
}
