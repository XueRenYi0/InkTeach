// [测试] --unittest Axis2
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// P0 阶段 1 纯逻辑回归：独立平面坐标系 2.0 + 智能数轴（卡片收口 / 字段复用持久化 /
/// 刻度与 y=x 裁剪 / 数轴单位格距与区间读数 / 区间手柄 / 统一面板条目与撤销）。
/// </summary>
internal static class UnitTestsAxis2
{
    private static bool Near(float a, float b, float tol) => MathF.Abs(a - b) <= tol;

    private static Stroke MakeCoordinate(float ox = 300f, float oy = 260f, float halfW = 180f, float halfH = 140f)
    {
        var s = new Stroke
        {
            Tool = Tool.Coordinate, Kind = StrokeKind.Coordinate,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 3f,
        };
        s.AddPoint(ox, oy, 1f, 0);
        s.SetAxisBox(ox, oy, ox + halfW, oy + halfH);
        // 新画的独立坐标系：刻度默认关（与 Engine.ShapeTools 起笔一致）。
        return s;
    }

    private static Stroke MakeNumberLine(float x0 = 100f, float x1 = 700f, float y = 300f)
    {
        var s = new Stroke
        {
            Tool = Tool.NumberLine, Kind = StrokeKind.NumberLine,
            Color = new Color4(0.1f, 0.2f, 0.3f, 1f), Width = 3f,
        };
        s.AddPoint(x0, y, 1f, 0);
        s.AddPoint(x1, y, 1f, 0);
        s.SetShowAsymptotes(true);      // 刻度默认开
        // 刻度数字默认开：ParabolaShowDefinition 保持 false（反相位）。
        return s;
    }

    [UnitTest]
    internal static void Axis2_ShapeCatalog_CoordinateMergedAndNumberLineRestored()
    {
        Check.Equal(45, ShapeCatalog.All.Length, file: "ShapeCatalog");
        Check.Equal(18, ShapeCatalog.CountFor("common"), file: "ShapeCatalog");

        var coords = Array.FindAll(ShapeCatalog.All, p => p.Tool == Tool.Coordinate);
        Check.Equal(1, coords.Length, file: "ShapeCatalog");
        Check.Equal("坐标系", coords[0].Label, file: "ShapeCatalog");
        Check.Equal(1, coords[0].Variant, file: "ShapeCatalog");

        var common = ShapeCatalog.ForCategory("common");
        int ci = Array.FindIndex(common, p => p.Tool == Tool.Coordinate);
        Check.True(ci >= 0 && ci + 1 < common.Length
                   && common[ci + 1].Tool == Tool.NumberLine
                   && common[ci + 1].Label == "数轴"
                   && common[ci + 1].Variant == 0,
            "数轴卡恢复并紧跟在坐标系卡后", file: "ShapeCatalog");

        var cp = ShapePreview.Create(coords[0]);
        Check.True(cp.Kind == StrokeKind.Coordinate && !cp.Grid && !cp.ShowAsymptotes
                   && cp.PreviewNoAux,
            "坐标系卡样：默认无网格、不画刻度与轴标（极简十字轴）", file: "ShapePreview");

        var nl = common[ci + 1];
        var np = ShapePreview.Create(nl);
        Check.True(np.Kind == StrokeKind.NumberLine && np.Points.Count == 2
                   && Near(np.Points[0].Y, np.Points[1].Y, 0.01f)
                   && np.Points[1].X > np.Points[0].X
                   && !np.ShowAsymptotes && np.PreviewNoAux,
            "数轴卡样：水平带右箭头、不画常规密刻度与数字（极简 3 刻度）", file: "ShapePreview");
    }

    [UnitTest]
    internal static void Axis2_FieldsMapping_RoundTrip_Clone_AndUndo()
    {
        var c = MakeCoordinate();
        Check.True(!c.CoordShowTicks && !c.CoordShowTickLabels && !c.CoordShowRefYX
                   && !c.CoordShowQuadrants && !c.CoordComplex && !c.Grid,
            "坐标系默认极致干净：刻度/刻度数字/参照线/象限/复平面/网格全关", file: "Axis2");
        c.CoordShowTicks = true;
        Check.True(c.ShowAsymptotes, "坐标系刻度开关映射到 ShowAsymptotes", file: "Axis2");
        c.CoordShowTicks = false;
        c.CoordShowTickLabels = true;
        c.CoordShowRefYX = true;
        c.CoordShowQuadrants = true;
        c.CoordComplex = true;
        c.Grid = true;
        Check.True(!c.ShowAsymptotes && c.ParabolaShowDefinition && c.FuncShowFormula
                   && c.FuncShowInverse && c.FuncShowAreaRect && c.Grid,
            "坐标系开关分别映射到复用持久位", file: "Axis2");

        var cc = c.Clone();
        Check.True(!cc.CoordShowTicks && cc.CoordShowTickLabels && cc.CoordShowRefYX
                   && cc.CoordShowQuadrants && cc.CoordComplex && cc.Grid,
            "Clone 应复制坐标系 2.0 全部复用位", file: "Axis2");

        byte[] blob = InkSerializer.SaveStrokes(new[] { c });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(!back.CoordShowTicks && back.CoordShowTickLabels && back.CoordShowRefYX
                   && back.CoordShowQuadrants && back.CoordComplex && back.Grid,
            "坐标系 2.0 开关应随既有字段完整往返（复用持久位不另升字段）", file: "InkSerializer");

        var nl = MakeNumberLine();
        Check.True(nl.NumberShowTicks && nl.NumberShowTickLabels
                   && !nl.NumberShowInterval
                   && nl.NumberIntervalLeftClosed && nl.NumberIntervalRightClosed
                   && nl.NumberIntervalMode == 0,
            "数轴默认：刻度+数字开、区间关、两端闭、有界", file: "Axis2");
        nl.NumberShowInterval = true;
        nl.NumberIntervalLeftClosed = false;
        nl.NumberIntervalRightClosed = false;
        nl.NumberIntervalMode = 2;
        nl.SetFuncUnitLocal(50f);
        nl.SetFuncInterval(180f, 420f);
        Check.True(nl.FuncShowInterval && nl.FuncShowInverse && nl.FuncShowAreaRect
                   && nl.TrigPeriods == 3,
            "数轴区间开关 / 开闭反相 / 形态映射到复用持久位", file: "Axis2");
        var nb = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { nl }), out _)[0];
        Check.True(nb.NumberShowInterval && !nb.NumberIntervalLeftClosed && !nb.NumberIntervalRightClosed
                   && nb.NumberIntervalMode == 2
                   && Near(nb.NumberLineUnitLocal(), 50f, 1e-4f)
                   && Near(nb.FuncIntervalA, 180f, 1e-4f) && Near(nb.FuncIntervalB, 420f, 1e-4f),
            "数轴区间字段应完整往返", file: "InkSerializer");

        var doc = new InkDocument();
        doc.AddStroke(nl);
        doc.ClearHistory();
        var act = new SetConicPropAction(nl, SetConicPropAction.Prop.NumberIntervalMode, 1);
        Check.True(act.HasChange, "形态 2→1 应有变更", file: "EditAction");
        act.Redo(doc);
        Check.Equal(1, nl.NumberIntervalMode, file: "EditAction");
        doc.CommitInteractive(act);
        doc.Undo();
        Check.Equal(2, nl.NumberIntervalMode, file: "EditAction");
        doc.Redo();
        Check.Equal(1, nl.NumberIntervalMode, file: "EditAction");

        var leftAct = new SetConicPropAction(nl, SetConicPropAction.Prop.NumberLeftClosed, true);
        leftAct.Redo(doc);
        doc.CommitInteractive(leftAct);
        Check.True(nl.NumberIntervalLeftClosed && !nl.FuncShowInverse, "左端实心开关应落到复用位", file: "EditAction");
        doc.Undo();
        Check.True(!nl.NumberIntervalLeftClosed && nl.FuncShowInverse, "撤销应回到左端空心", file: "EditAction");

        // 数轴刻度数字（反相复用位）的一步撤销。
        var labelAct = new SetConicPropAction(nl, SetConicPropAction.Prop.NumberTickLabels, false);
        Check.True(labelAct.HasChange, "刻度数字默认开 → 关应有变更", file: "EditAction");
        labelAct.Redo(doc);
        doc.CommitInteractive(labelAct);
        Check.True(!nl.NumberShowTickLabels && nl.ParabolaShowDefinition,
            "关闭数轴刻度数字应落到复用位（反相）", file: "EditAction");
        doc.Undo();
        Check.True(nl.NumberShowTickLabels && !nl.ParabolaShowDefinition,
            "撤销应恢复数轴刻度数字显示", file: "EditAction");
    }

    [UnitTest]
    internal static void Axis2_Coordinate_TicksAndReferenceYX_Math()
    {
        var c = MakeCoordinate(300f, 260f, 180f, 140f);
        c.AxisGridStep = 0f;
        float step = c.CoordinateTickStepLocal();
        Check.Near(70f, step, 0.01f, file: "Axis2");   // 短边 280/4 = 70
        Check.Equal(1, Stroke.AxisTickLabelStride(40f, 30f), file: "Axis2");
        Check.Equal(3, Stroke.AxisTickLabelStride(20f, 55f), file: "Axis2");
        Check.Equal(1, Stroke.AxisTickLabelStride(0f, 30f), file: "Axis2");

        Check.True(c.CoordinateReferenceYXSegmentLocal(out var a, out var b), "y=x 应能裁出线段", file: "Axis2");
        var (minX, minY, maxX, maxY) = c.AxisFrameLocal();
        var o = c.AxisOriginLocal();
        Check.True(a.X >= minX - 0.01f && a.X <= maxX + 0.01f && a.Y >= minY - 0.01f && a.Y <= maxY + 0.01f
                   && b.X >= minX - 0.01f && b.X <= maxX + 0.01f && b.Y >= minY - 0.01f && b.Y <= maxY + 0.01f,
            "y=x 裁剪段两端都在坐标系框内", file: "Axis2");
        float lenA = Vector2.Distance(a, o), lenB = Vector2.Distance(b, o);
        float cross = (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        Check.True(lenA > 1f && lenB > 1f && MathF.Abs(cross) < 1e-2f
                   && Near(o.X, (a.X + b.X) * 0.5f, 0.01f) && Near(o.Y, (a.Y + b.Y) * 0.5f, 0.01f),
            "y=x 经过原点（屏幕方向 1,-1，数学斜率 1）", file: "Axis2");
        Check.True(Near(MathF.Abs(b.X - a.X), MathF.Abs(b.Y - a.Y), 0.01f), "y=x 屏幕横纵位移等长", file: "Axis2");

        Check.Equal("x", Stroke.CoordinateAxisLabel(false, false), file: "Axis2");
        Check.Equal("y", Stroke.CoordinateAxisLabel(false, true), file: "Axis2");
        Check.Equal("Re", Stroke.CoordinateAxisLabel(true, false), file: "Axis2");
        Check.Equal("Im", Stroke.CoordinateAxisLabel(true, true), file: "Axis2");
    }

    [UnitTest]
    internal static void Axis2_NumberLine_UnitTicks_Readout_And_Bounds()
    {
        Check.Near(50f, Stroke.NumberLineAutoUnit(600f), 0.01f, file: "Axis2");
        Check.Near(10f, Stroke.NumberLineAutoUnit(120f), 0.01f, file: "Axis2");
        Check.Near(5f, Stroke.NumberLineAutoUnit(40f), 0.01f, file: "Axis2");

        var nl = MakeNumberLine(100f, 700f, 300f);
        Check.Near(50f, nl.NumberLineUnitLocal(), 0.01f, file: "Axis2");
        Check.Near(400f, nl.NumberLineOriginLocal().X, 0.01f, file: "Axis2");
        Check.Near(300f, nl.NumberLineOriginLocal().Y, 0.01f, file: "Axis2");
        nl.SetFuncUnitLocal(80f);
        Check.Near(80f, nl.NumberLineUnitLocal(), 0.01f, file: "Axis2");

        Check.Equal("2.5", Stroke.FormatNumberLineNumber(2.5f), file: "Axis2");
        Check.Equal("-1", Stroke.FormatNumberLineNumber(-1f), file: "Axis2");
        Check.Equal("0", Stroke.FormatNumberLineNumber(-0.0001f), file: "Axis2");
        Check.Near(2.5f, Stroke.SnapNumberLineHalf(2.26f), 1e-4f, file: "Axis2");
        Check.Near(1.5f, Stroke.SnapNumberLineHalf(1.3f), 1e-4f, file: "Axis2");
        Check.Near(-2f, Stroke.SnapNumberLineHalf(-2.2f), 1e-4f, file: "Axis2");

        Check.Equal("(-1, 2.5]", Stroke.FormatNumberLineInterval(0, -1f, 2.5f, false, true), file: "Axis2");
        Check.Equal("[-1, 2.5)", Stroke.FormatNumberLineInterval(0, -1f, 2.5f, true, false), file: "Axis2");
        Check.Equal("[1, +∞)", Stroke.FormatNumberLineInterval(2, -1f, 1f, true, true), file: "Axis2");
        Check.Equal("(1, +∞)", Stroke.FormatNumberLineInterval(2, -1f, 1f, false, true), file: "Axis2");
        Check.Equal("(-∞, 2)", Stroke.FormatNumberLineInterval(1, 2f, 9f, false, false), file: "Axis2");
        Check.Equal("(-∞, 2]", Stroke.FormatNumberLineInterval(1, 2f, 9f, false, true), file: "Axis2");

        nl.NumberShowInterval = false;
        var bNoInterval = nl.NumberLineDecorationLocalBounds();
        nl.NumberShowInterval = true;
        var bWithInterval = nl.NumberLineDecorationLocalBounds();
        Check.True(bWithInterval.MinY < bNoInterval.MinY - 10f,
            "开启区间后局部包围盒应向上扩出区间高度", file: "Axis2");
        Check.True(bNoInterval.MaxY > 300f + 8f,
            "开启刻度数字后局部包围盒应向下扩出数字区", file: "Axis2");

        // 拖动时半整数吸附后读数：数学 -1 → 2.5（本地 x = 原点 + 数学×单位）
        nl.SetFuncUnitLocal(50f);
        nl.NumberIntervalMode = 0;
        nl.NumberIntervalLeftClosed = false;
        nl.NumberIntervalRightClosed = true;
        float xa = 400f + (-1f) * 50f;
        float xb = 400f + 2.5f * 50f;
        nl.SetFuncInterval(xa, xb);
        Check.Equal("(-1, 2.5]", nl.FormatNumberLineIntervalLocal(), file: "Axis2");
        Check.Near(xa, nl.NumberLineIntervalXLocal(true), 0.01f, file: "Axis2");
        Check.Near(xb, nl.NumberLineIntervalXLocal(false), 0.01f, file: "Axis2");
    }

    [UnitTest]
    internal static void Axis2_NumberLine_IntervalHandles_ModesAndClosure()
    {
        var nl = MakeNumberLine(100f, 700f, 300f);
        nl.SetFuncUnitLocal(50f);
        Span<ShapeHandle> hs = stackalloc ShapeHandle[8];

        Check.Equal(2, SelectionHandles.ShapeHandlesOf(nl, hs), file: "Axis2");
        Check.True(hs[0] == ShapeHandle.Vertex0 && hs[1] == ShapeHandle.Vertex1,
            "区间关闭时数轴只有左右端点两颗手柄", file: "Axis2");

        nl.NumberShowInterval = true;
        nl.NumberIntervalMode = 0;
        Check.Equal(4, SelectionHandles.ShapeHandlesOf(nl, hs), file: "Axis2");
        Check.True(hs[2] == ShapeHandle.FuncIntervalA && hs[3] == ShapeHandle.FuncIntervalB,
            "有界区间：追加左右端点手柄", file: "Axis2");
        Check.True(SelectionHandles.HandleOf(nl, SelHandle.FuncIntervalA) == ShapeHandle.FuncIntervalA
                   && SelectionHandles.HandleOf(nl, SelHandle.FuncIntervalB) == ShapeHandle.FuncIntervalB,
            "SelHandle ↔ 区间端点双向映射", file: "Axis2");
        var ha = SelectionHandles.ShapeHandleLocal(nl, ShapeHandle.FuncIntervalA);
        Check.True(Near(ha.X, nl.NumberLineIntervalXLocal(true), 0.01f)
                   && Near(ha.Y, 300f - nl.NumberLineIntervalHeightLocal(), 0.01f),
            "区间端点手柄落在数轴上方顶部水平线端点", file: "Axis2");

        nl.NumberIntervalMode = 1;
        Check.Equal(3, SelectionHandles.ShapeHandlesOf(nl, hs), file: "Axis2");
        Check.True(hs[2] == ShapeHandle.FuncIntervalA
                   && SelectionHandles.HandleOf(nl, SelHandle.FuncIntervalB) == ShapeHandle.None,
            "向左射线只有有限端点 A 手柄", file: "Axis2");

        nl.NumberIntervalMode = 2;
        Check.Equal(3, SelectionHandles.ShapeHandlesOf(nl, hs), file: "Axis2");
        Check.True(hs[2] == ShapeHandle.FuncIntervalB
                   && SelectionHandles.HandleOf(nl, SelHandle.FuncIntervalA) == ShapeHandle.None,
            "向右射线只有有限端点 B 手柄", file: "Axis2");

        nl.NumberIntervalMode = 0;
        nl.NumberIntervalLeftClosed = true; nl.NumberIntervalRightClosed = false;
        Check.True(nl.NumberLineFiniteEndpointClosed(true) && !nl.NumberLineFiniteEndpointClosed(false),
            "有界区间左右开闭各看各的", file: "Axis2");
        nl.NumberIntervalMode = 1;
        nl.NumberIntervalRightClosed = false;
        Check.True(!nl.NumberLineFiniteEndpointClosed(true), "向左射线有限端点跟随右端闭合位", file: "Axis2");
        nl.NumberIntervalMode = 2;
        nl.NumberIntervalLeftClosed = true;
        Check.True(nl.NumberLineFiniteEndpointClosed(false), "向右射线有限端点跟随左端闭合位", file: "Axis2");
    }

    [UnitTest]
    internal static void Axis2_UnifiedPanel_LayoutRowsAndOverflow()
    {
        var L = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 600f, MinY = 300f, MaxX = 1000f, MaxY = 600f };

        var c = MakeCoordinate();
        Check.True(UnifiedShapePanel.KindOf(c) == PilotKind.Coordinate, "坐标系 → PilotKind.Coordinate", file: "Axis2");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Coordinate, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(!L.TwoRows && L.ItemCount == 9, "坐标系面板单行 9 条", file: "Axis2");
        Check.True(L.Ids[0] == ContextItemId.Collapse
                   && L.Ids[1] == ContextItemId.CoordGrid
                   && L.Ids[2] == ContextItemId.CoordTicks
                   && L.Ids[3] == ContextItemId.MoreMath
                   && UnifiedShapePanel.IsGenericItem(L.Ids[L.ItemCount - 1]),
            "坐标系主行顺序：收起 / 网格 / 刻度 / 更多 / 分隔 / 通用", file: "Axis2");
        Check.True(L.MoreCount == 4
                   && L.MoreIds[0] == ContextItemId.CoordTickLabels
                   && L.MoreIds[1] == ContextItemId.CoordRefYX
                   && L.MoreIds[2] == ContextItemId.CoordQuadrants
                   && L.MoreIds[3] == ContextItemId.CoordComplex,
            "坐标系溢出弹层：刻度数字 / y=x / 象限 / 复平面", file: "Axis2");
        Check.True(UnifiedShapePanel.IsToggleOn(c, ContextItemId.CoordGrid) == c.Grid
                   && UnifiedShapePanel.IsToggleOn(c, ContextItemId.CoordTicks) == c.CoordShowTicks
                   && UnifiedShapePanel.IsToggleOn(c, ContextItemId.CoordComplex) == c.CoordComplex,
            "坐标系开关显示与字段同源", file: "Axis2");
        Check.True(UnifiedShapePanel.ToggleLabel(ContextItemId.CoordRefYX) == "y = x 参照线"
                   && UnifiedShapePanel.TooltipTitle(ContextItemId.CoordGrid).Length > 0
                   && UnifiedShapePanel.TooltipNote(ContextItemId.CoordRefYX).Length > 0,
            "坐标系条目有规范标签与悬停提示", file: "Axis2");

        var nl = MakeNumberLine();
        Check.True(UnifiedShapePanel.KindOf(nl) == PilotKind.NumberLine, "数轴 → PilotKind.NumberLine", file: "Axis2");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.NumberLine, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(!L.TwoRows && L.ItemCount == 9, "数轴面板单行 9 条", file: "Axis2");
        Check.True(L.Ids[0] == ContextItemId.Collapse
                   && L.Ids[1] == ContextItemId.NumberTicks
                   && L.Ids[2] == ContextItemId.NumberInterval
                   && L.Ids[3] == ContextItemId.MoreMath,
            "数轴主行顺序：收起 / 刻度 / 区间 / 更多", file: "Axis2");
        Check.True(L.MoreCount == 6
                   && L.MoreIds[0] == ContextItemId.NumberLeftClosed
                   && L.MoreIds[1] == ContextItemId.NumberRightClosed
                   && L.MoreIds[2] == ContextItemId.NumberModeBounded
                   && L.MoreIds[3] == ContextItemId.NumberModeLeftRay
                   && L.MoreIds[4] == ContextItemId.NumberModeRightRay
                   && L.MoreIds[5] == ContextItemId.NumberTickLabels,
            "数轴溢出弹层：左右实心 / 三种形态 / 刻度数字", file: "Axis2");
        Check.True(L.MorePopup.MinY >= 0f && L.MorePopup.MaxY <= wide.MaxY
                   && L.MorePopup.MinX >= 0f && L.MorePopup.MaxX <= wide.MaxX,
            "数轴 6 行溢出弹层仍夹在可见区内", file: "Axis2");
        var row3 = L.MoreRows[3];
        var hit = UnifiedShapePanel.HitTest(L, (row3.MinX + row3.MaxX) * 0.5f, (row3.MinY + row3.MaxY) * 0.5f);
        Check.True(hit.Kind == ContextHitKind.MoreRow && hit.Row == 3, "数轴更多弹层命中与绘制同源", file: "Axis2");
        Check.True(UnifiedShapePanel.IsToggleOn(nl, ContextItemId.NumberInterval) == nl.NumberShowInterval
                   && UnifiedShapePanel.IsToggleOn(nl, ContextItemId.NumberModeBounded)
                   && !UnifiedShapePanel.IsToggleOn(nl, ContextItemId.NumberModeLeftRay)
                   && UnifiedShapePanel.IsToggleOn(nl, ContextItemId.NumberLeftClosed)
                   && UnifiedShapePanel.IsToggleOn(nl, ContextItemId.NumberTickLabels),
            "数轴开关显示与字段同源（形态互斥）", file: "Axis2");
        nl.NumberIntervalMode = 1;
        Check.True(!UnifiedShapePanel.IsToggleOn(nl, ContextItemId.NumberModeBounded)
                   && UnifiedShapePanel.IsToggleOn(nl, ContextItemId.NumberModeLeftRay),
            "切到向左射线后互斥项跟随", file: "Axis2");

        var narrow = new RectF { MinX = 0f, MinY = 0f, MaxX = 320f, MaxY = 700f };
        var fNarrow = new RectF { MinX = 60f, MinY = 150f, MaxX = 260f, MaxY = 320f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.NumberLine, fNarrow, 1f, narrow, 0, false, true, moreOpen: true);
        Check.True(L.TwoRows && L.Card.MinX >= 9.5f && L.Card.MaxX <= 310.5f,
            "窄视口数轴面板折两行并横向夹进可见区", file: "Axis2");
        Check.True(L.MorePopup.MinX >= 9.5f && L.MorePopup.MaxX <= 310.5f
                   && L.MorePopup.MinY >= 9.5f && L.MorePopup.MaxY <= 690.5f,
            "窄视口数轴溢出弹层夹进可见区", file: "Axis2");
    }

    [UnitTest]
    internal static void Axis2_EditActions_IntervalBoundsAndSpatialGrid()
    {
        var nl = MakeNumberLine(100f, 700f, 300f);
        nl.SetFuncUnitLocal(50f);
        var doc = new InkDocument();
        doc.AddStroke(nl);
        doc.ClearHistory();

        var before = nl.PaddedBounds;
        var onAct = new SetConicPropAction(nl, SetConicPropAction.Prop.NumberInterval, true);
        onAct.Redo(doc);
        doc.CommitInteractive(onAct);
        Check.True(nl.NumberShowInterval && nl.PaddedBounds.MinY < before.MinY - 10f,
            "开启区间应抬 Revision 并把脏区/紧框向上扩出区间高度", file: "Axis2");
        var hits = new List<Stroke>();
        var above = new RectF
        {
            MinX = nl.NumberLineOriginLocal().X - 20f,
            MaxX = nl.NumberLineOriginLocal().X + 20f,
            MinY = 300f - nl.NumberLineIntervalHeightLocal() + 2f,
            MaxY = 300f - nl.NumberLineIntervalHeightLocal() + 12f,
        };
        doc.QueryGrid(above, hits);
        Check.True(hits.Contains(nl), "区间上方区域应能通过空间索引查到数轴", file: "Axis2");
        doc.Undo();
        Check.True(!nl.NumberShowInterval && Near(nl.PaddedBounds.MinY, before.MinY, 0.1f),
            "撤销区间开关应回到关闭且紧框恢复", file: "Axis2");

        nl.NumberShowInterval = true;
        nl.NumberIntervalMode = 0;
        nl.SetFuncInterval(200f, 500f);
        var pts = new[] { new Vector2(100f, 300f), new Vector2(700f, 300f) };
        doc.ApplyGeometry(nl, pts, newFuncIntervalA: 250f);
        Check.True(Near(nl.FuncIntervalA, 250f, 1e-3f) && Near(nl.FuncIntervalB, 500f, 1e-3f),
            "拖左端区间手柄只改 A、B 保持", file: "Axis2");
        doc.Undo();
        Check.True(Near(nl.FuncIntervalA, 200f, 1e-3f) && Near(nl.FuncIntervalB, 500f, 1e-3f),
            "撤销区间端点拖动回到旧值", file: "Axis2");
        doc.ApplyGeometry(nl, pts, newFuncIntervalB: 620f);
        Check.Near(620f, nl.FuncIntervalB, 1e-3f, file: "Axis2");
        doc.Undo();
        Check.Near(500f, nl.FuncIntervalB, 1e-3f, file: "Axis2");
    }
}
