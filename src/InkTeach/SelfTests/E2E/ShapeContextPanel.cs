// [职责] 三件圆锥曲线试点统一上下文面板专项 E2E（阶段 2：开关/下拉/撤销/锁回退/几何/命中同源）。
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
        // 2026-12-23：焦点常显无开关；「更多」里是 准线（默认开）/ 定义（默认关）/ 网格。
        Check("抛物线·默认：准线关、定义关（焦点恒显无开关）",
              !s.ParabolaShowDirectrix && !s.ParabolaShowDefinition && !UnifiedShapePanel.IsForcedByDefinition(s, ContextItemId.Directrix),
              $"directrix={s.ParabolaShowDirectrix} def={s.ParabolaShowDefinition}");
        bool moreOpen = PanelOpenMore();
        var L = UnifiedPanelLayoutNow();
        Check("抛物线·点「更多」：溢出弹层展开（准线 / 定义 / 网格三行）",
              moreOpen && L.MoreCount == 3 && L.MoreIds[0] == ContextItemId.Directrix
              && L.MoreIds[1] == ContextItemId.Definition && L.MoreIds[2] == ContextItemId.AxesGrid,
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
        Check("抛物线·焦点恒显：辅助范围始终包含焦点点",
              s.AuxLocalBounds().Contains(pf.X, pf.Y),
              $"bounds={s.AuxLocalBounds()}");
        Doc.Undo();
        SettleFrames(80);
        Check("抛物线·撤销：准线开关回关、撤销栈清空",
              !s.ParabolaShowDirectrix && Doc.UndoDepth == 0,
              $"directrix={s.ParabolaShowDirectrix} undo={Doc.UndoDepth}");

        // 「定义」静态图示：勾上后强制显示焦点/准线并多出公式行；一步撤销。
        L = UnifiedPanelLayoutNow();
        bool defTook = PanelClickMoreRow(ContextItemId.Definition);
        Check("抛物线·点溢出行「定义」：定义图示开、面板多公式行、一步撤销",
              defTook && s.ParabolaShowDefinition && UnifiedShapePanel.HasExtraRow(s) && Doc.UndoDepth == 1,
              $"took={defTook} def={s.ParabolaShowDefinition} extra={UnifiedShapePanel.HasExtraRow(s)} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(80);
        Check("抛物线·撤销定义：定义关、公式行收起、撤销栈清空",
              !s.ParabolaShowDefinition && !UnifiedShapePanel.HasExtraRow(s) && Doc.UndoDepth == 0,
              $"def={s.ParabolaShowDefinition} extra={UnifiedShapePanel.HasExtraRow(s)} undo={Doc.UndoDepth}");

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
        Check("焦点椭圆·点「更多」：溢出弹层是焦点三角形 / 网格两行",
              moreOpen && L.MoreCount == 2 && L.MoreIds[0] == ContextItemId.FocusTriangle
              && L.MoreIds[1] == ContextItemId.AxesGrid,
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
        Check("抛物线·三颗手柄 = 曲线末端 Q + 焦点 F + 动点 P",
              np == 3 && hs[0] == ShapeHandle.Rim && hs[1] == ShapeHandle.ConicFocus
              && hs[2] == ShapeHandle.FocusPoint,
              $"n={np} {hs[0]}/{hs[1]}/{hs[2]}");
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
        // 焦点也是特殊点手柄：沿对称轴外拖，p 变大、横向宽度 W 保持、一步撤销。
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
        Check("演示中·溢出弹层：准线/定义灰显为开（强制），网格不受影响",
              moreOpen && L.MoreCount == 3
              && UnifiedShapePanel.DisplayOn(p, ContextItemId.Directrix)
              && UnifiedShapePanel.DisplayOn(p, ContextItemId.Definition)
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
        // 2026-12-23 第三轮：局部坐标系同笔宽 + 网格（存 s.Grid，细淡实线）＋「更多」里勾网格。
        Shot("conic-focusellipse-grid", PanelNewPilot(PilotKind.FocusEllipse),
            () => { var s = Doc.Selected[0]; s.SetShowAxes(true); s.Grid = true; s.InvalidateMetrics(); s.SetFocusTriangle(true); ConicPanel.LayoutRevision++; }, withAux: true);
        _quit = true;
    }
}
