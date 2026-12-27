// [职责] 圆锥曲线试点（焦点椭圆 / 双曲线 / 抛物线）阶段 3 扩展回归：默认焦点隐藏、函数隐藏坐标系四向裁剪手柄拖动与撤销。
// [测试] --unittest ConicProperties
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// 三件圆锥曲线试点（焦点椭圆 / 双曲线 / 抛物线）的纯逻辑回归：
/// 卡片合并、v37 存档兼容、实轴 / 开口方向切换的几何不变量。
/// </summary>
internal static partial class UnitTestsConicProperties
{
    private static Stroke MakeShape(Tool tool, StrokeKind kind)
        => new()
        {
            Tool = tool,
            Kind = kind,
            Color = new Color4(0f, 0f, 0f, 1f),
            Width = 2f,
        };

    private static bool Near(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;

    [UnitTest]
    internal static void ShapeCatalog_ConicCards_MergedToThree()
    {
        Check.Equal(45, ShapeCatalog.All.Length, file: "ShapeCatalog");
        Check.Equal(18, ShapeCatalog.CountFor("curve"), file: "ShapeCatalog");
        Check.Equal(9, ShapeCatalog.CountFor("solid"), file: "ShapeCatalog");

        var ellipseCards = Array.FindAll(ShapeCatalog.All, p => p.Tool == Tool.ConicEllipse);
        var hyperbolaCards = Array.FindAll(ShapeCatalog.All, p => p.Tool == Tool.Hyperbola);
        var parabolaCards = Array.FindAll(ShapeCatalog.All, p => p.Tool == Tool.Parabola);
        Check.Equal(1, ellipseCards.Length, file: "ShapeCatalog");
        Check.Equal(1, hyperbolaCards.Length, file: "ShapeCatalog");
        Check.Equal(1, parabolaCards.Length, file: "ShapeCatalog");
        Check.Equal("焦点椭圆", ellipseCards[0].Label, file: "ShapeCatalog");
        Check.Equal("双曲线", hyperbolaCards[0].Label, file: "ShapeCatalog");
        Check.Equal("抛物线", parabolaCards[0].Label, file: "ShapeCatalog");

        var ep = ShapePreview.Create(ellipseCards[0]);
        Check.True(ep.Tool == Tool.ConicEllipse && ep.Kind == StrokeKind.ConicEllipse
                   && ep.PreviewFocusDots && !ep.FocusTriangle,
            "焦点椭圆卡样应只带两颗焦点点、默认不连焦点三角形", file: "ShapePreview");

        var hp = ShapePreview.Create(hyperbolaCards[0]);
        Check.True(hp.Tool == Tool.Hyperbola && hp.Kind == StrokeKind.Hyperbola
                   && hp.ShowAsymptotes,
            "双曲线卡样默认带渐近线", file: "ShapePreview");

        var pp = ShapePreview.Create(parabolaCards[0]);
        Check.True(pp.Tool == Tool.Parabola && pp.Kind == StrokeKind.Parabola
                   && pp.EffectiveAxis == CurveAxis.OpenUp
                   && pp.CurvePointLocal(0).Y > pp.ParabolaPointAt(0.8f).Y,
            "抛物线卡样固定开口向上", file: "ShapePreview");
    }

    [UnitTest]
    internal static void Serializer_V38_RoundTrip_And_V37Defaults()
    {
        var s = MakeShape(Tool.Hyperbola, StrokeKind.Hyperbola);
        s.AddPoint(100f, 100f, 1f, 0);
        s.AddPoint(260f, 220f, 1f, 0);
        s.AddPoint(300f, 160f, 1f, 0);
        s.ShowAsymptotes = false;
        s.ShowAxes = true;
        s.HyperbolaFocusTriangle = true;
        s.HyperbolaFocusPointU = 1.25f;
        s.HyperbolaFocusPointBranch = 1;
        s.FocusTriangle = true;
        s.ParabolaShowFocus = true;
        s.ParabolaShowDirectrix = true;
        s.ParabolaShowDefinition = true;
        s.ParabolaPointU = 0.875f;

        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.ShowAxes && back.HyperbolaFocusTriangle && !back.ShowAsymptotes
                   && back.FocusTriangle && back.ParabolaShowFocus && back.ParabolaShowDirectrix
                   && back.ParabolaShowDefinition && back.HyperbolaFocusPointBranch == 1,
            "v37/v39/v40 既有字段应完整往返", file: "InkSerializer");
        Check.Near(1.25f, back.HyperbolaFocusPointU, file: "InkSerializer");
        Check.Near(0.875f, back.ParabolaPointU, file: "InkSerializer");

        // v40 在每条对象末尾多 1 字节（双曲线 P 支位）；截掉改回 39，模拟 v39 文件（截掉 v40..v45 共 37 字节）。
        byte[] v39 = blob.AsSpan(0, blob.Length - 54).ToArray();
        BitConverter.GetBytes(39).CopyTo(v39, 4);
        var old39 = InkSerializer.LoadStrokes(v39, out _)[0];
        Check.True(old39.ParabolaShowDefinition && old39.HyperbolaFocusPointBranch == 0,
            "v39 文件读 v40 追加位前字段不错位、支位默认 0（右支）", file: "InkSerializer");

        // v39 之前还有 v39 的 1 字节（ParabolaShowDefinition）；截掉改回 38，模拟 v38 文件（共 38 字节）。
        byte[] v38 = blob.AsSpan(0, blob.Length - 55).ToArray();
        BitConverter.GetBytes(38).CopyTo(v38, 4);
        var old38 = InkSerializer.LoadStrokes(v38, out _)[0];
        Check.True(!old38.ParabolaShowDefinition && old38.ParabolaShowFocus
                   && old38.HyperbolaFocusPointBranch == 0
                   && MathF.Abs(old38.ParabolaPointU - 0.875f) < 1e-4f,
            "v38 文件读 v39/v40 追加位前字段不错位、定义图示默认关", file: "InkSerializer");

        // 再截掉 v38 的 4 字节（ParabolaPointU），改回 37，模拟 v37 文件（共 42 字节）。
        byte[] v37 = blob.AsSpan(0, blob.Length - 59).ToArray();
        BitConverter.GetBytes(37).CopyTo(v37, 4);
        var old37 = InkSerializer.LoadStrokes(v37, out _)[0];
        Check.True(old37.ShowAxes && old37.HyperbolaFocusTriangle && old37.ParabolaShowDirectrix
                   && !old37.ParabolaShowDefinition && old37.HyperbolaFocusPointBranch == 0
                   && MathF.Abs(old37.HyperbolaFocusPointU - 1.25f) < 1e-4f,
            "v37 文件读 v38/v39/v40 追加位前字段不错位", file: "InkSerializer");
        Check.True(float.IsNaN(old37.ParabolaPointU),
            "v37 旧文件抛物线 P 参数默认 NaN（默认位置）", file: "InkSerializer");

        // v36 及之前字段共 50 字节（v37 8 + v38 4 + v39 1 + v40 1 + v41 9 + v42 4 + v43 8 + v44 9 + v45 6）；去掉后段改回 36。
        byte[] v36 = blob.AsSpan(0, blob.Length - 67).ToArray();
        BitConverter.GetBytes(36).CopyTo(v36, 4);
        var old = InkSerializer.LoadStrokes(v36, out _)[0];
        Check.True(old.ShowAsymptotes == false && old.FocusTriangle,
            "旧版本已有字段必须原值保留", file: "InkSerializer");
        Check.True(!old.ShowAxes && !old.HyperbolaFocusTriangle && !old.ParabolaShowFocus
                   && !old.ParabolaShowDirectrix && !old.ParabolaShowDefinition
                   && old.HyperbolaFocusPointBranch == 0,
            "旧版本读到的新字段应取新默认（准线关、定义图示关、支位 0）", file: "InkSerializer");
        Check.True(float.IsNaN(old.HyperbolaFocusPointU) && float.IsNaN(old.ParabolaPointU),
            "旧版本 P 参数均为 NaN（自动位置）", file: "InkSerializer");
    }

    [UnitTest]
    internal static void Hyperbola_AxisSwitch_PreservesCenterFrameAndSize()
    {
        var s = MakeShape(Tool.Hyperbola, StrokeKind.Hyperbola);
        s.SetHyperbolaFromAsymptote(100f, 100f, 260f, 220f, 8f);
        s.SetHyperbolaThroughPoint(320f, 170f);
        Check.True(s.EffectiveAxis == CurveAxis.TransverseX, "构造后应为实轴沿 x", file: "Hyperbola");

        var center = s.CurvePointLocal(0);
        var corner = s.HyperbolaCornerLocal();
        float ax0 = s.HyperbolaCurveALocal();
        float by0 = s.HyperbolaCurveBLocal();
        float t0 = s.HyperbolaTMaxLocal();
        var (f1x, f2x) = s.HyperbolaFociLocal();

        s.SetHyperbolaAxis(CurveAxis.TransverseY);
        Check.True(s.EffectiveAxis == CurveAxis.TransverseY, "切换后应为实轴沿 y", file: "Hyperbola");
        Check.Near(center.X, s.CurvePointLocal(0).X, 1e-3f, file: "Hyperbola");
        Check.Near(center.Y, s.CurvePointLocal(0).Y, 1e-3f, file: "Hyperbola");
        Check.Near(corner.X, s.HyperbolaCornerLocal().X, 1e-3f, file: "Hyperbola");
        Check.Near(corner.Y, s.HyperbolaCornerLocal().Y, 1e-3f, file: "Hyperbola");
        Check.Near(ax0, s.HyperbolaCurveALocal(), 0.01f, file: "Hyperbola");
        Check.Near(by0, s.HyperbolaCurveBLocal(), 0.01f, file: "Hyperbola");
        Check.Near(t0, s.HyperbolaTMaxLocal(), 0.01f, file: "Hyperbola");

        var (f1y, f2y) = s.HyperbolaFociLocal();
        Check.True(f2x.X > center.X && MathF.Abs(f2x.Y - center.Y) < 1e-3f
                   && f2y.Y > center.Y && MathF.Abs(f2y.X - center.X) < 1e-3f,
            "焦点应随实轴换到另一条轴", file: "Hyperbola");
        float c = Vector2.Distance(s.CurvePointLocal(0), f2y);
        Check.Near(MathF.Sqrt(s.HyperbolaRealLocal() * s.HyperbolaRealLocal()
                              + s.HyperbolaImagLocal() * s.HyperbolaImagLocal()),
            c, 0.02f, file: "Hyperbola");
        Check.True(Vector2.Distance(f1y, f2y) > 1f, file: "Hyperbola");

        s.SetHyperbolaAxis(CurveAxis.TransverseX);
        Check.True(s.EffectiveAxis == CurveAxis.TransverseX
                   && MathF.Abs(s.HyperbolaTMaxLocal() - t0) < 0.01f,
            "切回横向后应恢复实轴朝向与可见参数范围", file: "Hyperbola");
    }

    [UnitTest]
    internal static void Parabola_DragDirection_And_AxisSwitchPreservesPAndSpan()
    {
        Vector2 v = Vector2.Zero;
        Check.Equal(CurveAxis.OpenRight, Stroke.ParabolaAxisOfDrag(v, new Vector2(100f, -10f)), file: "Parabola");
        Check.Equal(CurveAxis.OpenLeft, Stroke.ParabolaAxisOfDrag(v, new Vector2(-100f, 10f)), file: "Parabola");
        Check.Equal(CurveAxis.OpenUp, Stroke.ParabolaAxisOfDrag(v, new Vector2(10f, -100f)), file: "Parabola");
        Check.Equal(CurveAxis.OpenDown, Stroke.ParabolaAxisOfDrag(v, new Vector2(-10f, 100f)), file: "Parabola");

        var s = MakeShape(Tool.Parabola, StrokeKind.Parabola);
        s.AddPoint(100f, 100f, 1f, 0);
        s.SetParabolaVertex(100f, 100f);
        s.SetParabolaThroughPoint(180f, 20f);
        float p0 = s.ParabolaPLocal();
        float span0 = s.ParabolaSpanLocal();

        s.SetParabolaAxis(CurveAxis.OpenRight);
        Check.True(s.EffectiveAxis == CurveAxis.OpenRight, "开口方向应切到向右", file: "Parabola");
        Check.Near(p0, s.ParabolaPLocal(), 0.01f, file: "Parabola");
        Check.Near(span0, s.ParabolaSpanLocal(), 0.01f, file: "Parabola");

        s.SetParabolaP(80f);
        Check.Near(80f, s.ParabolaPLocal(), 0.01f, file: "Parabola");
        Check.Near(span0, s.ParabolaSpanLocal(), 0.01f, file: "Parabola");
        var f = s.ParabolaFocusLocal();
        Check.Near(100f + 40f, f.X, 0.01f, file: "Parabola");
        Check.Near(100f, f.Y, 0.01f, file: "Parabola");
    }

    [UnitTest]
    internal static void ConicActions_ToggleGeometry_DirtyAndUndo()
    {
        var h = MakeShape(Tool.Hyperbola, StrokeKind.Hyperbola);
        h.AddPoint(100f, 100f, 1f, 0);
        h.SetHyperbolaFromAsymptote(100f, 100f, 260f, 220f, 8f);
        h.SetHyperbolaThroughPoint(320f, 170f);
        var doc = new InkDocument();
        doc.AddStroke(h);
        var before = h.PaddedBounds;
        int rev0 = h.Revision;
        var act = new SetConicPropAction(h, SetConicPropAction.Prop.ShowAxes, true);
        Check.True(act.HasChange, "ShowAxes 由关变开应有变化", file: "ConicActions");
        act.Redo(doc);
        Check.True(h.ShowAxes && h.Revision > rev0, "Redo 应写入字段并递增 Revision", file: "ConicActions");
        Check.True(h.PaddedBounds.MaxX > before.MaxX || h.PaddedBounds.MinX < before.MinX
                   || h.PaddedBounds.MaxY > before.MaxY || h.PaddedBounds.MinY < before.MinY,
            "开启坐标系后 PaddedBounds 应覆盖辅助范围", file: "ConicActions");
        Check.True(act.AffectedAfter.MaxX >= h.PaddedBounds.MaxX - 0.01f, file: "ConicActions");
        act.Undo(doc);
        Check.True(!h.ShowAxes, "Undo 应关回 ShowAxes", file: "ConicActions");
        Check.Near(before.MaxX - before.MinX, h.PaddedBounds.MaxX - h.PaddedBounds.MinX, 0.05f, file: "ConicActions");
        Check.True(!new SetConicPropAction(h, SetConicPropAction.Prop.ShowAxes, false).HasChange,
            "目标值等于现值时应 HasChange=false", file: "ConicActions");

        var p = MakeShape(Tool.Parabola, StrokeKind.Parabola);
        p.AddPoint(10f, 10f, 1f, 0);
        p.SetParabolaVertex(10f, 10f);
        p.SetParabolaThroughPoint(90f, -70f);
        var axisAct = new SetConicGeometryAction(p, ConicAuxGeometry.ParabolaAxisSwitchPoints(p, CurveAxis.OpenRight),
            CurveAxis.OpenRight);
        var p0 = p.ParabolaPLocal();
        axisAct.Redo(doc);
        Check.True(p.EffectiveAxis == CurveAxis.OpenRight
                   && MathF.Abs(p.ParabolaPLocal() - p0) < 0.05f,
            "SetConicGeometryAction 开口换向一步生效并保持 p", file: "ConicActions");
        axisAct.Undo(doc);
        Check.True(p.EffectiveAxis == CurveAxis.OpenUp
                   && MathF.Abs(p.ParabolaPLocal() - p0) < 0.05f,
            "SetConicGeometryAction 撤销恢复开口与 p", file: "ConicActions");

        var hPts0 = ConicAuxGeometry.CopyPoints(h);
        var hAct = new SetConicGeometryAction(h, ConicAuxGeometry.HyperbolaAxisSwitchPoints(h, CurveAxis.TransverseY),
            CurveAxis.TransverseY);
        hAct.Redo(doc);
        Check.True(h.EffectiveAxis == CurveAxis.TransverseY, "双曲线换向 Redo", file: "ConicActions");
        hAct.Undo(doc);
        Check.True(h.EffectiveAxis == CurveAxis.TransverseX, "双曲线换向 Undo 轴恢复", file: "ConicActions");
        var nowPts = ConicAuxGeometry.CopyPoints(h);
        for (int i = 0; i < nowPts.Length; i++)
            Check.Near(hPts0[i].X, nowPts[i].X, 0.01f, file: "ConicActions");
    }

    [UnitTest]
    internal static void ConicAuxGeometry_BasisMeasureAndInvariants()
    {
        var e = MakeShape(Tool.ConicEllipse, StrokeKind.ConicEllipse);
        e.AddPoint(100f, 100f, 1f, 0);
        e.SetEnd(320f, 190f);
        Check.Near(100f, ConicAuxGeometry.OriginLocal(e).X, 0.01f, file: "ConicAux");
        Check.Near(220f, ConicAuxGeometry.GridUnitLocal(e), 0.01f, file: "ConicAux");
        var (ex, ey) = ConicAuxGeometry.LocalBasis(e);
        Check.Near(1f, ex.X, 0.01f, file: "ConicAux");
        Check.Near(0f, ey.X, 0.01f, file: "ConicAux");
        Check.True(ConicAuxGeometry.AxesBoundsLocal(e).IsEmpty, "未开坐标系时轴包围为空", file: "ConicAux");
        e.ShowAxes = true;
        Check.True(!ConicAuxGeometry.AxesBoundsLocal(e).IsEmpty && ConicAuxGeometry.AxesPolylines(e).Count >= 4,
            "开启坐标系后应有两条轴 + 箭头/刻度", file: "ConicAux");
        var (ef1, ef2) = e.ConicEllipseFociLocal();
        var ep = e.ConicEllipsePointLocal();
        Check.Near(440f, Vector2.Distance(ep, ef1) + Vector2.Distance(ep, ef2), 0.05f, file: "ConicAux");

        var h = MakeShape(Tool.Hyperbola, StrokeKind.Hyperbola);
        h.AddPoint(0f, 0f, 1f, 0);
        h.SetHyperbolaFromAsymptote(0f, 0f, 130f, 90f, 8f);
        h.SetHyperbolaThroughPoint(160f, 80f);
        Check.Near(h.HyperbolaRealLocal(), ConicAuxGeometry.GridUnitLocal(h), 0.01f, file: "ConicAux");

        var p = MakeShape(Tool.Parabola, StrokeKind.Parabola);
        p.AddPoint(50f, 80f, 1f, 0);
        p.SetParabolaVertex(50f, 80f);
        p.SetParabolaThroughPoint(170f, -160f);
        float pp = p.ParabolaPLocal();
        Check.Near(pp * 0.5f, ConicAuxGeometry.GridUnitLocal(p), 0.01f, file: "ConicAux");
        var f = p.ParabolaFocusLocal();
        var (da, db) = ConicAuxGeometry.ParabolaDirectrixLocal(p);
        var (pdir, _) = p.ParabolaBasisLocal();
        var mid = (da + db) * 0.5f;
        Check.Near(pp * 0.5f, Vector2.Distance(f, p.CurvePointLocal(0)), 0.02f, file: "ConicAux");
        Check.Near(pp * 0.5f, Vector2.Distance(mid, p.CurvePointLocal(0)), 0.02f, file: "ConicAux");
        Check.Near(0f, Vector2.Dot(db - da, pdir), 0.01f, file: "ConicAux");
        var q = p.ParabolaPointAt(0.7f);
        float dLine = MathF.Abs(Vector2.Dot(q - mid, pdir));
        Check.Near(Vector2.Distance(q, f), dLine, 0.05f, file: "ConicAux");
    }

    [UnitTest]
    internal static void UnifiedPanel_Layout_RulesAndHitTest()
    {
        var L = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 700f, MinY = 300f, MaxX = 1100f, MaxY = 500f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Hyperbola, frame, 1f, wide, 0, false, true);
        // 2026-12-23 图标化改版：数学区 = 坐标系(图标) + 实轴方向(箭头+⌄) + 演示(▶) + 更多(⌄ 溢出)；
        // 收起 1 + 数学 4 + 分隔 1 + 通用 4 = 10 条（改版前是 12 条：渐近线/焦点三角形/坐标系/演示 都是带字的开关）。
        Check.True(!L.TwoRows && L.ItemCount == 10, "宽屏单行、双曲线 10 条（数学区只留图标按钮）", file: "PanelLayout");
        Check.True(L.Ids[0] == ContextItemId.Collapse
                   && UnifiedShapePanel.IsGenericItem(L.Ids[L.ItemCount - 1]),
            "条目顺序：收起最左、通用区在最右", file: "PanelLayout");
        Check.True(UnifiedShapePanel.FindItem(L, ContextItemId.Axes) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.MoreMath) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.Asymptote) < 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.FocusTriangle) < 0,
            "常用项（坐标系/方向/演示）在面板上，不常用项（渐近线/焦点三角形）不在主面板", file: "PanelLayout");
        Check.True(L.Card.MinY >= frame.MaxY, "居中偏上对象：面板落在对象下方", file: "PanelLayout");
        Check.True(L.MorePopup.IsEmpty && L.DropdownPopup.IsEmpty, "没展开弹层时两层弹层都是空", file: "PanelLayout");

        // 溢出弹层：点「更多」展开——双曲线 渐近线 / 焦点三角形 / 网格；命中行与绘制同源。
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Hyperbola, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 4 && L.MoreIds[0] == ContextItemId.Asymptote
                   && L.MoreIds[1] == ContextItemId.FocusTriangle && L.MoreIds[2] == ContextItemId.AxesGrid
                   && L.MoreIds[3] == ContextItemId.ConicFocalChord
                   && !L.MorePopup.IsEmpty,
            "双曲线溢出弹层：渐近线、焦点三角形、网格、焦点弦四行", file: "PanelLayout");
        var mr = L.MoreRows[1];
        var mHit = UnifiedShapePanel.HitTest(L, (mr.MinX + mr.MaxX) * 0.5f, (mr.MinY + mr.MaxY) * 0.5f);
        Check.True(mHit.Kind == ContextHitKind.MoreRow && mHit.Row == 1, "溢出弹层行命中与绘制同源", file: "PanelLayout");
        Check.True(UnifiedShapePanel.KindOf(ContextItemId.MoreMath) == ContextItemKind.More
                   && UnifiedShapePanel.KindOf(ContextItemId.Axes) == ContextItemKind.Toggle,
            "条目种类：更多=More、坐标系=Toggle", file: "PanelLayout");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.FocusEllipse, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.ItemCount == 9 && L.MoreCount == 3 && L.MoreIds[0] == ContextItemId.FocusTriangle
                   && L.MoreIds[1] == ContextItemId.AxesGrid && L.MoreIds[2] == ContextItemId.ConicFocalChord,
            "椭圆：主面板 9 条（无方向选择）、溢出弹层是焦点三角形、网格、焦点弦", file: "PanelLayout");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Parabola, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.ItemCount == 10 && L.MoreCount == 5 && L.MoreIds[0] == ContextItemId.Focus
                   && L.MoreIds[1] == ContextItemId.Directrix && L.MoreIds[2] == ContextItemId.Definition
                   && L.MoreIds[3] == ContextItemId.AxesGrid && L.MoreIds[4] == ContextItemId.ConicFocalChord,
            "抛物线：溢出弹层是焦点、准线、定义、网格、焦点弦五行（焦点默认隐藏有开关）", file: "PanelLayout");

        var narrow = new RectF { MinX = 0f, MinY = 0f, MaxX = 360f, MaxY = 700f };
        var f2 = new RectF { MinX = 100f, MinY = 120f, MaxX = 260f, MaxY = 240f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Hyperbola, f2, 1f, narrow, 0, false, true);
        Check.True(L.TwoRows && L.Below && L.MathRow.MinY < L.GenericRow.MinY,
            "窄视口折两行：对象偏上放下方，数学行在上、通用行在下", file: "PanelLayout");
        Check.True(L.Card.MinX >= 9.5f && L.Card.MaxX <= 350.5f, "窄视口横向夹进可见区", file: "PanelLayout");

        var fLow = new RectF { MinX = 100f, MinY = 560f, MaxX = 260f, MaxY = 660f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Hyperbola, fLow, 1f, narrow, 0, false, true);
        Check.True(L.TwoRows && !L.Below && L.GenericRow.MinY < L.MathRow.MinY,
            "对象偏下放上方：通用行在上、数学行在下（数学靠对象）", file: "PanelLayout");

        // 窄视口里点开溢出弹层：弹层夹在可见区里（不越界）。
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Hyperbola, fLow, 1f, narrow, 0, false, true, moreOpen: true);
        Check.True(!L.MorePopup.IsEmpty && L.MorePopup.MinX >= 9.5f && L.MorePopup.MaxX <= 350.5f
                   && L.MorePopup.MinY >= 9.5f && L.MorePopup.MaxY <= 690.5f,
            "窄视口溢出弹层夹进可见区", file: "PanelLayout");

        var tall = new RectF { MinX = 0f, MinY = 0f, MaxX = 800f, MaxY = 1000f };
        var fTop = new RectF { MinX = 300f, MinY = 20f, MaxX = 500f, MaxY = 100f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Parabola, fTop, 1f, tall, 0, false, true);
        Check.True(L.Card.MinY >= 1000f * (1f - UnifiedShapePanel.ReachBandRatio) - 0.5f,
            "贴顶对象：面板吸附进下方 58% 触达带", file: "PanelLayout");

        var fNearBottom = new RectF { MinX = 300f, MinY = 850f, MaxX = 500f, MaxY = 960f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Parabola, fNearBottom, 1f, tall, 0, true, true);
        Check.True(L.Card.MaxY <= 990.5f && L.DropdownCount == 4, "底部下拉弹层夹进可见区", file: "PanelLayout");
        Check.True(L.DropdownPopup.MinY >= 9.5f && L.DropdownPopup.MaxY <= 990.5f, "弹层不越界", file: "PanelLayout");
        var rowCenter = L.DropdownRows[1];
        var hit = UnifiedShapePanel.HitTest(L, (rowCenter.MinX + rowCenter.MaxX) * 0.5f,
            (rowCenter.MinY + rowCenter.MaxY) * 0.5f);
        Check.True(hit.Kind == ContextHitKind.DropdownRow && hit.Row == 1, "弹层行命中与绘制同源", file: "PanelLayout");
        int gi = UnifiedShapePanel.FindItem(L, ContextItemId.GenericDelete);
        var gr = L.Rects[gi];
        var gHit = UnifiedShapePanel.HitTest(L, (gr.MinX + gr.MaxX) * 0.5f, (gr.MinY + gr.MaxY) * 0.5f);
        Check.True(gHit.Kind == ContextHitKind.CardItem && gHit.Item == ContextItemId.GenericDelete,
            "通用格命中不串格", file: "PanelLayout");
    }

    /// <summary>
    /// 2026-12-23 实机椭圆体验修复（纯数学部分）：
    ///   ① 竖直椭圆（ry &gt; rx）焦点落在 y 轴上、c = √(b² − a²)，只有正圆才收进中心；
    ///   ② 局部坐标系一律标准数学系：x 朝右、y 朝上（屏幕负 y），与长轴朝向无关。
    /// </summary>
    [UnitTest]
    internal static void ConicEllipse_VerticalFoci_And_StandardAxes()
    {
        var e = MakeShape(Tool.ConicEllipse, StrokeKind.ConicEllipse);
        e.AddPoint(100f, 100f, 1f, 0);
        e.SetEnd(150f, 320f);                       // rx=50, ry=220：竖直椭圆
        float rx = e.SemiAxisALocal, ry = e.SemiAxisBLocal;
        Check.True(ry > rx, $"构造应为竖直椭圆 rx={rx:F1} ry={ry:F1}", file: "ConicAux");
        var (f1, f2) = e.ConicEllipseFociLocal();
        float f = MathF.Sqrt(ry * ry - rx * rx);
        Check.Near(100f - f, f1.Y, 0.02f, file: "ConicAux");
        Check.Near(100f + f, f2.Y, 0.02f, file: "ConicAux");
        Check.Near(100f, f1.X, 0.02f, file: "ConicAux");
        Check.Near(100f, f2.X, 0.02f, file: "ConicAux");
        Check.True(Vector2.Distance(f1, f2) > 1f, "竖直椭圆两焦点不能叠在中心", file: "ConicAux");
        var p = e.ConicEllipsePointLocal();
        float sum = Vector2.Distance(p, f1) + Vector2.Distance(p, f2);
        Check.Near(2f * ry, sum, 0.05f, file: "ConicAux");
        Check.Near(2f, sum / ConicAuxGeometry.GridUnitLocal(e), 0.01f, file: "ConicAux");
        e.SetEnd(200f, 200f);                       // rx == ry：正圆
        var (c1, c2) = e.ConicEllipseFociLocal();
        Check.True(Vector2.Distance(c1, c2) < 1e-3f && Vector2.Distance(c1, new Vector2(100f, 100f)) < 1e-3f,
            "正圆焦点仍收在圆心", file: "ConicAux");

        var h = MakeShape(Tool.Hyperbola, StrokeKind.Hyperbola);
        h.AddPoint(0f, 0f, 1f, 0);
        h.SetHyperbolaFromAsymptote(0f, 0f, 130f, 90f, 8f);
        h.SetHyperbolaThroughPoint(160f, 80f);
        h.SetHyperbolaAxis(CurveAxis.TransverseY);
        var (hx, hy) = ConicAuxGeometry.LocalBasis(h);
        var pb = MakeShape(Tool.Parabola, StrokeKind.Parabola);
        pb.AddPoint(50f, 80f, 1f, 0);
        pb.SetParabolaVertex(50f, 80f);
        pb.SetParabolaThroughPoint(170f, -160f);
        var (px, py) = ConicAuxGeometry.LocalBasis(pb);
        Check.True(IsRight(hx) && IsUp(hy) && IsRight(px) && IsUp(py),
            $"纵向双曲线 / 抛物线坐标系都应是 x 右、y 上（h: {hx}/{hy}，p: {px}/{py}）", file: "ConicAux");

        static bool IsRight(Vector2 v) => MathF.Abs(v.X - 1f) < 1e-4f && MathF.Abs(v.Y) < 1e-4f;
        static bool IsUp(Vector2 v) => MathF.Abs(v.X) < 1e-4f && MathF.Abs(v.Y + 1f) < 1e-4f;
    }

    /// <summary>
    /// 2026-12-23 实机：面板翻到选区**上方**且演示展开第二行读数时，读数行压在图标按钮行上（叠字）。
    /// 上方布局应为 [读数行][主行]（主行紧贴对象），下方仍是 [主行][读数行]。
    /// </summary>
    [UnitTest]
    internal static void UnifiedPanel_Layout_AboveWithDemoRow_NoOverlap()
    {
        var L = new ContextPanelLayout();
        var tall = new RectF { MinX = 0f, MinY = 0f, MaxX = 800f, MaxY = 1000f };
        var low = new RectF { MinX = 300f, MinY = 800f, MaxX = 500f, MaxY = 920f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.FocusEllipse, low, 1f, tall, 1, false, true);
        Check.True(!L.Below && !L.ExtraRect.IsEmpty, "对象偏下：面板翻到上方且带演示读数行", file: "PanelLayout");
        Check.True(L.ExtraRect.MaxY <= L.MainRect.MinY + 0.01f,
            $"上方布局：读数行在主行上方不重叠 extra=({L.ExtraRect.MinY:F1}..{L.ExtraRect.MaxY:F1})"
            + $" main=({L.MainRect.MinY:F1}..{L.MainRect.MaxY:F1})", file: "PanelLayout");
        Check.Near(L.Card.MinY, L.ExtraRect.MinY, 0.01f, file: "PanelLayout");
        Check.Near(L.Card.MaxY, L.MainRect.MaxY, 0.01f, file: "PanelLayout");
        Check.True(L.MathRow.MinY >= L.MainRect.MinY - 0.01f && L.MathRow.MaxY <= L.MainRect.MaxY + 0.01f,
            "上方单行：按钮行在 MainRect 内", file: "PanelLayout");

        var high = new RectF { MinX = 300f, MinY = 80f, MaxX = 500f, MaxY = 200f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.FocusEllipse, high, 1f, tall, 1, false, true);
        Check.True(L.Below && L.MainRect.MaxY <= L.ExtraRect.MinY + 0.01f
                   && MathF.Abs(L.Card.MaxY - L.ExtraRect.MaxY) < 0.01f,
            "下方布局：主行在上、读数行在下不重叠", file: "PanelLayout");

        var narrow = new RectF { MinX = 0f, MinY = 0f, MaxX = 360f, MaxY = 700f };
        var lowN = new RectF { MinX = 100f, MinY = 540f, MaxX = 260f, MaxY = 640f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Hyperbola, lowN, 1f, narrow, 1, false, true);
        Check.True(L.TwoRows && !L.Below && L.ExtraRect.MaxY <= L.MainRect.MinY + 0.01f
                   && L.GenericRow.MinY < L.MathRow.MinY
                   && L.MathRow.MaxY <= L.MainRect.MaxY + 0.01f,
            "上方两行 + 读数行：Extra → 通用行 → 数学行，互不重叠", file: "PanelLayout");
    }

    /// <summary>
    /// 2026-12-23 第二轮实机："双曲线长轴、短轴一拖，图像就完全不配套"。
    /// 拖 a/b 手柄改半轴（横向 / 纵向、拖大 / 拖小）时：
    ///   ① 曲线实/虚半轴 = 目标值、朝向不变；
    ///   ② 可见参数范围 t 保持（曲线同比例伸缩，不一上手就突然变长）；
    ///   ③ 渐近线框（pts[1]）按 曲线半轴 × cosh(t) × 余量 同比例放大——斜率不变，虚线永远罩得住曲线端点。
    /// </summary>
    [UnitTest]
    internal static void ConicHyperbola_ResizeKeepsAsymptoteCoveringCurve()
    {
        static void AssertResize(CurveAxis axis, float real, float imag, string tag)
        {
            var h = MakeShape(Tool.Hyperbola, StrokeKind.Hyperbola);
            h.AddPoint(0f, 0f, 1f, 0);
            h.SetHyperbolaFromAsymptote(0f, 0f, 260f, 180f, 8f);
            h.SetHyperbolaThroughPoint(180f, 70f);
            if (axis == CurveAxis.TransverseY) h.SetHyperbolaAxis(CurveAxis.TransverseY);
            float t0 = h.HyperbolaTMaxLocal();
            var pts = ConicAuxGeometry.HyperbolaResizePoints(h, real, imag);
            var g = MakeShape(Tool.Hyperbola, StrokeKind.Hyperbola);
            g.AddPoint(pts[0].X, pts[0].Y, 1f, 0);
            for (int i = 1; i < pts.Length; i++) g.AddPoint(pts[i].X, pts[i].Y, 1f, 0);
            Check.Near(real, g.HyperbolaRealLocal(), 0.05f, file: "ConicAux");
            Check.Near(imag, g.HyperbolaImagLocal(), 0.05f, file: "ConicAux");
            Check.True(g.EffectiveAxis == axis, $"{tag}：拖完朝向不变（{g.EffectiveAxis}）", file: "ConicAux");
            float t = g.HyperbolaTMaxLocal();
            Check.Near(t0, t, 0.005f, file: "ConicAux");
            var o = g.CurvePointLocal(0);
            var p1 = g.CurvePointLocal(1);
            float fa = MathF.Abs(p1.X - o.X), fb = MathF.Abs(p1.Y - o.Y);
            float ca = g.HyperbolaCurveALocal(), cb = g.HyperbolaCurveBLocal();
            float ch = MathF.Cosh(t);
            Check.True(fa >= ca * ch && fb >= cb * ch,
                $"{tag}：渐近线框 {fa:F1}×{fb:F1} 不短于曲线端点 {ca * ch:F1}×{cb * ch:F1}", file: "ConicAux");
            Check.Near(fb / fa, cb / ca, 1e-3f, file: "ConicAux");
        }
        AssertResize(CurveAxis.TransverseX, 268.9f, 103.1f, "横向·拖实轴");
        AssertResize(CurveAxis.TransverseX, 148.9f, 173.1f, "横向·拖虚轴");
        AssertResize(CurveAxis.TransverseY, 203.1f, 148.9f, "纵向·拖实轴");
        AssertResize(CurveAxis.TransverseY, 103.1f, 228.9f, "纵向·拖虚轴");
        AssertResize(CurveAxis.TransverseX, 60f, 40f, "横向·缩到很小");
    }

    /// <summary>
    /// 2026-12-23 第二轮实机："悬浮条位置很奇怪，有时候会把图像给覆盖住"
    /// （纵向双曲线演示态里，旧「触达带」吸力把上方候选卡片拉到画面中段，正好压在图形上）。
    /// 判据：卡片不许压让位框（选区 ∪ 坐标系 / 渐近线 / 演示叠加）；上下放不下改左右侧放；
    /// 同时保留"贴顶对象吸进下方 58% 触达带"。
    /// </summary>
    [UnitTest]
    internal static void UnifiedPanel_Layout_AvoidsFrameAndKeepOut()
    {
        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 2560f, MaxY = 1323f };
        static bool Hit(in RectF a, in RectF b)
            => !(a.MaxX <= b.MinX || a.MinX >= b.MaxX || a.MaxY <= b.MinY || a.MinY >= b.MaxY);
        foreach (float top in new[] { 498f, 658f, 818f })
        {
            var frame = new RectF { MinX = 498f, MinY = top, MaxX = 1022f, MaxY = top + 364f };
            UnifiedShapePanel.ComputeLayout(L, PilotKind.Hyperbola, frame, 1.5f, vp, 1, false, true);
            Check.True(!Hit(L.Card, frame),
                $"纵向双曲线 top={top}：卡片 ({L.Card.MinX:F0},{L.Card.MinY:F0})..({L.Card.MaxX:F0},{L.Card.MaxY:F0}) 不许压住选区框",
                file: "PanelLayout");
            Check.True(L.Card.MinY >= vp.MinY && L.Card.MaxY <= vp.MaxY
                       && L.Card.MinX >= vp.MinX && L.Card.MaxX <= vp.MaxX,
                $"纵向双曲线 top={top}：卡片留在视口内", file: "PanelLayout");
        }
        var f2 = new RectF { MinX = 518f, MinY = 538f, MaxX = 1002f, MaxY = 822f };
        var ko = new RectF { MinX = 401f, MinY = 453f, MaxX = 1119f, MaxY = 907f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.FocusEllipse, f2, 1.5f, vp, 1, false, true, false, ko);
        Check.True(!Hit(L.Card, ko),
            $"带坐标系的椭圆：卡片 ({L.Card.MinX:F0},{L.Card.MinY:F0})..({L.Card.MaxX:F0},{L.Card.MaxY:F0}) 不许压住让位框",
            file: "PanelLayout");
        var tallKo = new RectF { MinX = 560f, MinY = 70f, MaxX = 1000f, MaxY = 1250f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Hyperbola, tallKo, 1.5f, vp, 1, false, true, false, tallKo);
        Check.True(!Hit(L.Card, tallKo),
            $"上下都放不下：卡片 ({L.Card.MinX:F0},{L.Card.MinY:F0})..({L.Card.MaxX:F0},{L.Card.MaxY:F0}) 应改侧放不压图形",
            file: "PanelLayout");
        Check.True(L.Card.MinX >= tallKo.MaxX || L.Card.MaxX <= tallKo.MinX, "侧放：卡片整个在让位框左侧或右侧", file: "PanelLayout");

        var tall = new RectF { MinX = 0f, MinY = 0f, MaxX = 800f, MaxY = 1000f };
        var fTop = new RectF { MinX = 300f, MinY = 20f, MaxX = 500f, MaxY = 100f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Parabola, fTop, 1f, tall, 0, false, true);
        Check.True(L.Card.MinY >= 420f - 0.5f, "贴顶对象仍吸进下方 58% 触达带", file: "PanelLayout");
    }

    /// <summary>
    /// 2026-12-25 实机：双曲线 / 焦点椭圆 / 抛物线焦点改为干净的实心圆点（FillEllipse 口径），
    /// 不再用空心多边形小圆环；熔墨保留为实心单点笔迹。
    /// </summary>
    [UnitTest]
    internal static void Conic_FocusDots_SolidSinglePointPieces_AndMelt()
    {
        var h = MakeShape(Tool.Hyperbola, StrokeKind.Hyperbola);
        h.Width = 2f;
        h.AddPoint(0f, 0f, 1f, 0);
        h.SetHyperbolaFromAsymptote(0f, 0f, 130f, 90f, 8f);
        h.SetHyperbolaThroughPoint(160f, 80f);
        var hf = h.HyperbolaFociLocal();
        var hp = h.InkPieces();
        static bool HasDot(List<Stroke.InkPiece> ps, Vector2 f)
            => ps.Exists(p => p.IsDot && p.Pts.Count == 1 && Vector2.Distance(p.Pts[0], f) < 0.01f);
        Check.True(HasDot(hp, hf.Item1) && HasDot(hp, hf.Item2),
            "双曲线两焦点应为单点实心圆片（IsDot、Pts 只有 1 点）", file: "ConicDots");
        bool ringAt(Vector2 f)
            => hp.Exists(p => !p.IsDot && p.Pts.Count >= 6 && p.Pts.Count <= 12
                              && p.Pts.TrueForAll(q => Vector2.Distance(q, f) <= Stroke.FocusDotRadius + 0.01f));
        Check.True(!ringAt(hf.Item1) && !ringAt(hf.Item2),
            "双曲线焦点不再由空心折线多边形环画出", file: "ConicDots");
        Check.Near(MathF.Max(2.6f, h.Width * 1.15f), h.ConicDotRadius(), 1e-4f, file: "ConicDots");
        var hmelt = h.MeltToInkParts();
        bool MeltDot(Vector2 f)
            => hmelt.Exists(m => m.Points.Count == 1
                && Vector2.Distance(new Vector2(m.Points[0].X, m.Points[0].Y), f) < 0.01f
                && m.Width >= h.ConicDotRadius() * 2f - 0.01f);
        Check.True(MeltDot(hf.Item1) && MeltDot(hf.Item2),
            "双曲线焦点熔墨保留为实心单点笔迹（直径与圆点协调）", file: "ConicDots");

        var e = MakeShape(Tool.ConicEllipse, StrokeKind.ConicEllipse);
        e.Width = 2f;
        e.AddPoint(100f, 100f, 1f, 0);
        e.SetEnd(320f, 190f);
        var ef = e.ConicEllipseFociLocal();
        var ep = e.InkPieces();
        Check.True(HasDot(ep, ef.F1) && HasDot(ep, ef.F2),
            "焦点椭圆两焦点应为单点实心圆片", file: "ConicDots");
        Check.True(!ep.Exists(p => !p.IsDot && p.Pts.Count == 9
                                   && Vector2.Distance(p.Pts[0], new Vector2(ef.F1.X + Stroke.FocusDotRadius, ef.F1.Y)) < 0.01f),
            "焦点椭圆焦点不再用 8 段空心环", file: "ConicDots");

        var p = MakeShape(Tool.Parabola, StrokeKind.Parabola);
        p.Width = 2f;
        p.AddPoint(50f, 80f, 1f, 0);
        p.SetParabolaVertex(50f, 80f);
        p.SetParabolaThroughPoint(170f, -160f);
        static bool HasDotAt(List<Stroke.InkPiece> ps, Vector2 f)
            => ps.Exists(x => x.IsDot && x.Pts.Count == 1 && Vector2.Distance(x.Pts[0], f) < 0.01f);
        var pp = p.InkPieces();
        Check.True(!HasDotAt(pp, p.ParabolaFocusLocal()),
            "抛物线默认隐藏焦点：默认不画焦点实心圆片", file: "ConicDots");
        p.SetParabolaShowFocus(true);
        pp = p.InkPieces();
        Check.True(HasDotAt(pp, p.ParabolaFocusLocal()), "抛物线开启焦点后应为单点实心圆片", file: "ConicDots");
        Check.True(!pp.Exists(x => !x.IsDot && x.Pts.Count == 7
                                   && Vector2.Distance(x.Pts[0], new Vector2(p.ParabolaFocusLocal().X + Stroke.FocusDotRadius, p.ParabolaFocusLocal().Y)) < 0.01f),
            "抛物线焦点不再用空心环", file: "ConicDots");
    }

    /// <summary>
    /// 2026-12-26：抛物线默认极致干净（焦点黑点隐藏、不含 FocusPoint / ConicFocus 常驻手柄）；
    /// 开启焦点 / 定义 / 演示 / 焦点弦时焦点自动显示，开启开关一步撤销。
    /// </summary>
    [UnitTest]
    internal static void Parabola_DefaultHiddenFocusAndP_ShowOnToggle_Undo()
    {
        var p = MakeShape(Tool.Parabola, StrokeKind.Parabola);
        p.Width = 2f;
        p.AddPoint(50f, 80f, 1f, 0);
        p.SetParabolaVertex(50f, 80f);
        p.SetParabolaThroughPoint(170f, -160f);
        var focus = p.ParabolaFocusLocal();

        static bool HasDotAt(List<Stroke.InkPiece> ps, Vector2 q)
            => ps.Exists(x => x.IsDot && x.Pts.Count == 1 && Vector2.Distance(x.Pts[0], q) < 0.01f);

        Check.True(!p.ParabolaFocusVisible && !p.ParabolaPointPVisible
                   && !p.InkPieces().Exists(x => x.IsDot),
            "抛物线默认不画任何黑点", file: "ParabolaClean");
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        int n = SelectionHandles.ShapeHandlesOf(p, hs);
        Check.True(n == 1 && hs[0] == ShapeHandle.Rim,
            $"抛物线默认只发 Rim 一颗手柄，实际 n={n}", file: "ParabolaClean");
        Check.True(!UnifiedShapePanel.IsToggleOn(p, ContextItemId.Focus)
                   && UnifiedShapePanel.ToggleLabel(ContextItemId.Focus) == "焦点"
                   && Array.IndexOf(UnifiedShapePanel.OverflowItemsOf(PilotKind.Parabola),
                       ContextItemId.Focus) >= 0,
            "抛物线溢出菜单含「焦点」开关且默认关", file: "ParabolaClean");

        var doc = new InkDocument();
        doc.AddStroke(p);
        doc.ClearHistory();
        var act = new SetConicPropAction(p, SetConicPropAction.Prop.ParabolaShowFocus, true);
        Check.True(act.HasChange, "焦点开关由关变开应有变化", file: "ParabolaClean");
        act.Redo(doc);
        doc.CommitInteractive(act);
        n = SelectionHandles.ShapeHandlesOf(p, hs);
        Check.True(p.ParabolaShowFocus && UnifiedShapePanel.IsToggleOn(p, ContextItemId.Focus)
                   && UnifiedShapePanel.DisplayOn(p, ContextItemId.Focus)
                   && p.ParabolaFocusVisible
                   && HasDotAt(p.InkPieces(), focus)
                   && p.AuxLocalBounds().Inflate(0.01f).Contains(focus.X, focus.Y)
                   && n == 2 && hs[0] == ShapeHandle.Rim && hs[1] == ShapeHandle.ConicFocus
                   && doc.UndoDepth == 1,
            $"开启焦点：焦点黑点/范围出现、Rim+ConicFocus 两颗手柄、一步撤销（n={n}）", file: "ParabolaClean");
        Check.True(doc.Undo() && !p.ParabolaShowFocus && !p.ParabolaFocusVisible
                   && !p.InkPieces().Exists(x => x.IsDot) && doc.UndoDepth == 0,
            "撤销焦点开关恢复默认隐藏", file: "ParabolaClean");

        // 定义图示：无需先开焦点，自动显示焦点与动点 P，发放焦点柄 + 动点 P 手柄。
        var defAct = new SetConicPropAction(p, SetConicPropAction.Prop.ParabolaShowDefinition, true);
        defAct.Redo(doc);
        doc.CommitInteractive(defAct);
        n = SelectionHandles.ShapeHandlesOf(p, hs);
        Check.True(!p.ParabolaShowFocus && p.ParabolaShowDefinition
                   && UnifiedShapePanel.IsForcedByDefinition(p, ContextItemId.Focus)
                   && UnifiedShapePanel.DisplayOn(p, ContextItemId.Focus)
                   && HasDotAt(p.InkPieces(), focus)
                   && HasDotAt(p.InkPieces(), p.ParabolaPointLocal())
                   && n == 3 && hs[0] == ShapeHandle.Rim
                   && hs[1] == ShapeHandle.ConicFocus && hs[2] == ShapeHandle.FocusPoint
                   && doc.UndoDepth == 1,
            $"定义图示自动显示焦点/P 并发焦点柄 + FocusPoint（n={n}）", file: "ParabolaClean");
        Check.True(doc.Undo() && !p.ParabolaShowDefinition && !p.ParabolaPointPVisible && doc.UndoDepth == 0,
            "撤销定义图示恢复默认干净", file: "ParabolaClean");

        // 演示 / 焦点弦：焦点自动显示，不要求常驻焦点开关。
        p.ConicDemoOn = true;
        Check.True(p.ParabolaFocusVisible && p.ParabolaPointPVisible,
            "演示态自动显示焦点与动点 P", file: "ParabolaClean");
        p.ConicDemoOn = false;
        p.SetConicFocalChord(true);
        Check.True(p.ParabolaFocusVisible && !p.ParabolaShowFocus,
            "焦点弦开启自动显示焦点实心点", file: "ParabolaClean");
        p.SetConicFocalChord(false);
    }

}
