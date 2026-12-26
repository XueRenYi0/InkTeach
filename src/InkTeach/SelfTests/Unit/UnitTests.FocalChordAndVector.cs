// [职责] P2 阶段 3 纯逻辑回归：圆锥曲线焦点弦（椭圆 / 双曲线 / 抛物线解析求交、通径、中点、吸附、存档与撤销）＋ 平面向量（共起点识别、平行四边形合成、投影垂足、一步撤销）。
// [测试] --unittest FocalChord

using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsFocalChordAndVector
{
    private static bool Near(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;

    private static Stroke MakeEllipse(float cx, float cy, float a, float b)
    {
        var s = new Stroke
        {
            Tool = Tool.ConicEllipse, Kind = StrokeKind.ConicEllipse,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.SetEnd(cx + a, cy + b);
        return s;
    }

    private static Stroke MakeHyperbola(float cx, float cy, float A, float B, float dx, float dy)
    {
        var s = new Stroke
        {
            Tool = Tool.Hyperbola, Kind = StrokeKind.Hyperbola,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.SetHyperbolaFromAsymptote(cx, cy, cx + A, cy + B, 8f);
        s.SetHyperbolaThroughPoint(cx + dx, cy + dy);
        return s;
    }

    private static Stroke MakeParabola(float vx, float vy, float qx, float qy)
    {
        var s = new Stroke
        {
            Tool = Tool.Parabola, Kind = StrokeKind.Parabola,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(vx, vy, 1f, 0);
        s.SetParabolaVertex(vx, vy);
        s.SetParabolaThroughPoint(qx, qy);
        return s;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private static void CheckEllipsePoint(Stroke s, Vector2 p, string tag)
    {
        var c = s.ShapeCenterLocal;
        float a = s.SemiAxisALocal, b = s.SemiAxisBLocal;
        float v = ((p.X - c.X) / a) * ((p.X - c.X) / a) + ((p.Y - c.Y) / b) * ((p.Y - c.Y) / b);
        Check.Near(1f, v, 1e-3f, file: "FocalChord");
        _ = tag;
    }

    private static void CheckHyperbolaPoint(Stroke s, Vector2 p, string tag)
    {
        ConicFocalChord.Frame(s, out var axis, out var o, out _, out _);
        var imag = new Vector2(axis.Y, -axis.X);
        float a = s.HyperbolaRealLocal(), b = s.HyperbolaImagLocal();
        float r = Vector2.Dot(p - o, axis), im = Vector2.Dot(p - o, imag);
        float v = (r / a) * (r / a) - (im / b) * (im / b);
        Check.Near(1f, v, 1e-3f, file: "FocalChord");
        _ = tag;
    }

    private static void CheckParabolaPoint(Stroke s, Vector2 p, string tag)
    {
        ConicFocalChord.Frame(s, out var axis, out var v, out _, out _);
        var perp = new Vector2(axis.Y, -axis.X);
        float p0 = s.ParabolaPLocal();
        float x = Vector2.Dot(p - v, axis), y = Vector2.Dot(p - v, perp);
        Check.Near(y * y, 2f * p0 * x, 0.05f, file: "FocalChord");
        _ = tag;
    }

    private static void CheckChordCommon(Stroke s, in FocalChordGeometry g, string tag)
    {
        ConicFocalChord.Frame(s, out var axis, out _, out var focus, out _);
        Check.True(g.Valid, $"{tag}: 焦点弦有效", file: "FocalChord");
        Check.Near(0f, Cross(g.B - g.A, focus - g.A), 0.05f, file: "FocalChord");
        var mid = (g.A + g.B) * 0.5f;
        Check.True(Near(g.Mid.X, mid.X, 1e-3f) && Near(g.Mid.Y, mid.Y, 1e-3f),
            $"{tag}: 中点 M = (A+B)/2", file: "FocalChord");
        Check.Near(Vector2.Distance(g.A, g.B), g.Length, 0.01f, file: "FocalChord");
        _ = axis;
    }

    [UnitTest]
    internal static void FocalChord_Ellipse_Intersections_Latus_Persistence_And_Undo()
    {
        var s = MakeEllipse(100f, 80f, 120f, 80f);
        Check.True(!s.ConicFocalChordOn && Near(s.ConicFocalChordAngleDeg, 60f),
            "椭圆默认不显示焦点弦、倾角默认 60°", file: "FocalChord");

        foreach (float ang in new[] { 30f, 45f, 60f, 90f, 120f, 135f, 150f })
        {
            Check.True(ConicFocalChord.TrySolveAt(s, ang, out var g), $"椭圆 {ang}° 有两交点", file: "FocalChord");
            CheckChordCommon(s, g, $"椭圆 {ang}°");
            CheckEllipsePoint(s, g.A, $"椭圆 A {ang}°");
            CheckEllipsePoint(s, g.B, $"椭圆 B {ang}°");
            if (ang == 90f)
            {
                float expectLatus = 2f * 80f * 80f / 120f;
                Check.Near(expectLatus, g.Length, 0.05f, file: "FocalChord");
                Check.Near(80f, g.Mid.Y, 0.05f, file: "FocalChord");
            }
        }

        // 纵向椭圆：a 为横半轴（短）、b 为纵半轴（长）；90° 通径长 = 2·(短半轴)² / 长半轴。
        var v = MakeEllipse(60f, 70f, 80f, 120f);
        Check.True(ConicFocalChord.TrySolveAt(v, 90f, out var vg), "纵向椭圆 90° 有两交点", file: "FocalChord");
        CheckChordCommon(v, vg, "纵向椭圆 90°");
        CheckEllipsePoint(v, vg.A, "纵向椭圆 A");
        CheckEllipsePoint(v, vg.B, "纵向椭圆 B");
        Check.Near(2f * 80f * 80f / 120f, vg.Length, 0.05f, file: "FocalChord");
        // 纵向时“上焦点”是正方向焦点：F = (cx, cy − f)。
        ConicFocalChord.Frame(v, out var vAxis, out var vc, out var vFocus, out bool vHasCenter);
        Check.True(vHasCenter && vAxis.Y < -0.99f && vFocus.Y < vc.Y, "纵向椭圆主焦点在上方", file: "FocalChord");

        // 开关 / 倾角映射 + 存档往返（沿用 v47 字节布局，不升版本）。
        s.SetConicFocalChord(true);
        s.SetConicFocalChordAngleDeg(90f);
        Check.True(s.ConicFocalChordOn && s.FuncShowInterval && Near(s.FuncParam, 90f),
            "焦点弦开关与倾角映射到 FuncShowInterval / FuncParam", file: "FocalChord");
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.ConicFocalChordOn && back.FuncShowInterval && Near(back.FuncParam, 90f)
                   && Near(back.ConicFocalChordAngleDeg, 90f),
            "椭圆焦点弦开关 / 倾角存档往返", file: "InkSerializer");
        var clone = s.Clone();
        Check.True(clone.ConicFocalChordOn && Near(clone.ConicFocalChordAngleDeg, 90f),
            "克隆保留焦点弦开关 / 倾角", file: "FocalChord");

        // 辅助外接 / PaddedBounds 覆盖弦端点。
        s.SetConicFocalChordAngleDeg(60f);
        Check.True(ConicFocalChord.TrySolve(s, out var cg) && cg.Valid, "默认 60° 可解", file: "FocalChord");
        var aux = s.AuxLocalBounds();
        Check.True(aux.Contains(cg.A.X, cg.A.Y) && aux.Contains(cg.B.X, cg.B.Y) && aux.Contains(cg.Mid.X, cg.Mid.Y),
            "辅助外接覆盖焦点弦 A/B/M", file: "FocalChord");
        Check.True(s.PaddedBounds.Contains(cg.A.X, cg.A.Y) && s.PaddedBounds.Contains(cg.B.X, cg.B.Y),
            "PaddedBounds 覆盖焦点弦端点", file: "FocalChord");

        // 手柄存在、位置 = 交点 A、映射一致；拖动吸附与读数格式。
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        bool hasHandle = false;
        for (int i = 0; i < hn; i++) if (hs[i] == ShapeHandle.ConicFocalChord) hasHandle = true;
        Check.True(hasHandle, "开焦点弦后发倾角手柄", file: "FocalChord");
        var hp = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.ConicFocalChord);
        Check.True(Near(hp.X, cg.A.X, 0.05f) && Near(hp.Y, cg.A.Y, 0.05f), "倾角手柄挂在交点 A", file: "FocalChord");
        Check.True(SelectionHandles.SelHandleOf(ShapeHandle.ConicFocalChord) == SelHandle.ConicFocalChord
                   && SelectionHandles.HandleOf(s, SelHandle.ConicFocalChord) == ShapeHandle.ConicFocalChord,
            "焦点弦手柄 SelHandle ↔ ShapeHandle 往返", file: "FocalChord");
        float snap = ConicFocalChord.SnapAngle(92.5f, false, out bool snapped);
        Check.True(snapped && Near(snap, 90f), "倾角吸附 90°", file: "FocalChord");
        Check.Equal("倾角 90° (通径)", ConicFocalChord.FormatReadout(90f), file: "FocalChord");
        Check.Equal("倾角 60°", ConicFocalChord.FormatReadout(60f), file: "FocalChord");
        Check.True(Near(ConicFocalChord.AngleDegFromLocal(s, cg.Focus + (cg.Mid - cg.Focus)), 60f, 0.5f),
            "由指针局部位置反算倾角", file: "FocalChord");
        var p88 = ConicFocalChord.PreviewAngleFromLocal(s, cg.Focus + new Vector2(10f, -30f), false, out bool snp88);
        // 该指针不一定 88°；只验证返回值在 [0,180) 且吸附标记与命中档一致。
        bool isSnap = false;
        foreach (float target in ConicFocalChord.SnapAnglesDeg)
            if (Near(p88, target, 0.01f)) isSnap = true;
        Check.True(p88 >= 0f && p88 < 180f && snp88 == isSnap,
            "拖动预览倾角合法且吸附标记一致", file: "FocalChord");
        // 精确放到 88° 方向：应吸附到 90°。
        var axisDir = ConicFocalChord.TrySolve(s, out var sg) ? sg.AxisDir : Vector2.UnitX;
        var d88 = ConicFocalChord.DirectionFromAngle(axisDir, 88f);
        var p90 = ConicFocalChord.PreviewAngleFromLocal(s, sg.Focus + d88 * 150f, false, out bool snapped90);
        Check.True(snapped90 && Near(p90, 90f), "88° 吸附到 90° 通径", file: "FocalChord");

        // 一步撤销：开关动作 + 倾角改几何动作。
        var doc = new InkDocument();
        doc.AddStroke(s);
        doc.ClearHistory();
        s.SetConicFocalChord(false);
        var act = new SetConicPropAction(s, SetConicPropAction.Prop.FuncShowInterval, true);
        Check.True(act.HasChange, "焦点弦开关动作有变化", file: "FocalChord");
        act.Redo(doc);
        Check.True(s.ConicFocalChordOn, "Redo 打开焦点弦", file: "FocalChord");
        act.Undo(doc);
        Check.True(!s.ConicFocalChordOn, "Undo 关闭焦点弦", file: "FocalChord");
        act.Redo(doc);
        doc.ClearHistory();
        s.SetConicFocalChordAngleDeg(90f);
        Check.True(doc.ApplyGeometry(s, ConicAuxGeometry.CopyPoints(s), null, null, null, 120f),
            "重置倾角写入一步撤销", file: "FocalChord");
        Check.Near(120f, s.ConicFocalChordAngleDeg, file: "FocalChord");
        Check.True(doc.Undo() && Near(s.ConicFocalChordAngleDeg, 90f), "Undo 恢复倾角 90°", file: "FocalChord");
        Check.True(doc.Redo() && Near(s.ConicFocalChordAngleDeg, 120f), "Redo 恢复倾角 120°", file: "FocalChord");

        // 焦点弦倾角手柄 + 焦点三角形动点 P 同时开启：两颗手柄同时挂出、各自可命中、位置不粘连。
        CheckFocalChordAndPointPHandles(s);
    }

    private static void CheckFocalChordAndPointPHandles(Stroke s)
    {
        s.SetConicFocalChordAngleDeg(60f);
        s.SetFocusTriangle(true);
        Span<ShapeHandle> hs2 = stackalloc ShapeHandle[12];
        int hn2 = SelectionHandles.ShapeHandlesOf(s, hs2);
        bool hasP = false, hasChord2 = false;
        for (int i = 0; i < hn2; i++)
        {
            if (hs2[i] == ShapeHandle.FocusPoint) hasP = true;
            if (hs2[i] == ShapeHandle.ConicFocalChord) hasChord2 = true;
        }
        var frame = SelectionHandles.FrameOf(new[] { s });
        var pPos = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.FocusPoint);
        var cPos = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.ConicFocalChord);
        float sep = Vector2.Distance(pPos, cPos);
        var hitP = SelectionHandles.HitTest(pPos.X, pPos.Y, new[] { s }, frame, 1f);
        var hitC = SelectionHandles.HitTest(cPos.X, cPos.Y, new[] { s }, frame, 1f);
        Check.True(hasP && hasChord2 && sep > 30f
                   && hitP == SelHandle.FocusPoint && hitC == SelHandle.ConicFocalChord,
            $"焦点弦手柄与焦点三角形动点 P 同开：各自可命中且不粘连（间距 {sep:F1}，hitP={hitP}，hitC={hitC}）",
            file: "FocalChord");
    }

    [UnitTest]
    internal static void FocalChord_Hyperbola_SameAndOppositeBranches_AsymptoteSkip()
    {
        var s = MakeHyperbola(100f, 80f, 220f, 160f, 220f, 80f);
        Check.True(s.EffectiveAxis == CurveAxis.TransverseX, "测试双曲线实轴沿 x", file: "FocalChord");
        float a = s.HyperbolaRealLocal(), b = s.HyperbolaImagLocal();
        float alpha = MathF.Atan2(b, a) * 180f / MathF.PI;

        foreach (float ang in new[] { 60f, 90f, 120f })
        {
            Check.True(ConicFocalChord.TrySolveAt(s, ang, out var g), $"双曲线 {ang}° 有两交点", file: "FocalChord");
            CheckChordCommon(s, g, $"双曲线 {ang}°");
            CheckHyperbolaPoint(s, g.A, $"双曲线 A {ang}°");
            CheckHyperbolaPoint(s, g.B, $"双曲线 B {ang}°");
            if (ang == 90f)
            {
                Check.Near(2f * b * b / a, g.Length, 0.05f, file: "FocalChord");
                // 通径垂直于实轴 → 双交点同在焦点所在支（r > 0）。
                ConicFocalChord.Frame(s, out var axis, out var o, out _, out _);
                Check.True(Vector2.Dot(g.A - o, axis) > 0f && Vector2.Dot(g.B - o, axis) > 0f,
                    "90° 通径为同支焦点弦", file: "FocalChord");
            }
        }

        // 与渐近线平行：跳过（无焦点弦）。
        Check.True(!ConicFocalChord.TrySolveAt(s, alpha, out _)
                   && !ConicFocalChord.TrySolveAt(s, 180f - alpha, out _),
            "双曲线平行渐近线时跳过焦点弦", file: "FocalChord");

        // 浅倾角（小于渐近线倾角）→ 两交点分居左右支（异支弦）。
        float shallow = alpha * 0.5f;
        Check.True(ConicFocalChord.TrySolveAt(s, shallow, out var og), "双曲线异支弦有效", file: "FocalChord");
        CheckChordCommon(s, og, "双曲线异支弦");
        CheckHyperbolaPoint(s, og.A, "异支 A");
        CheckHyperbolaPoint(s, og.B, "异支 B");
        ConicFocalChord.Frame(s, out var hAxis, out var hO, out _, out _);
        Check.True(Vector2.Dot(og.A - hO, hAxis) * Vector2.Dot(og.B - hO, hAxis) < 0f,
            "浅倾角焦点弦两交点分居两支", file: "FocalChord");

        // 纵向双曲线（实轴沿 y）：焦点在上方，90° 通径仍为 2b²/a。
        var v = MakeHyperbola(100f, 80f, 160f, 220f, 80f, 220f);
        Check.True(v.EffectiveAxis == CurveAxis.TransverseY, "测试纵向双曲线实轴沿 y", file: "FocalChord");
        Check.True(ConicFocalChord.TrySolveAt(v, 90f, out var vg), "纵向双曲线 90° 有效", file: "FocalChord");
        CheckChordCommon(v, vg, "纵向双曲线 90°");
        CheckHyperbolaPoint(v, vg.A, "纵向双曲线 A");
        CheckHyperbolaPoint(v, vg.B, "纵向双曲线 B");
        float va = v.HyperbolaRealLocal(), vb = v.HyperbolaImagLocal();
        Check.Near(2f * vb * vb / va, vg.Length, 0.05f, file: "FocalChord");
        ConicFocalChord.Frame(v, out var vAxis, out var vc, out var vf, out _);
        Check.True(vAxis.Y < -0.99f && vf.Y < vc.Y, "纵向双曲线主焦点在上方", file: "FocalChord");
    }

    [UnitTest]
    internal static void FocalChord_Parabola_AxisGuard_Latus_Midpoint()
    {
        var s = MakeParabola(100f, 300f, 160f, 180f);
        float p = s.ParabolaPLocal();
        foreach (float ang in new[] { 30f, 45f, 60f, 90f, 120f, 135f, 150f })
        {
            Check.True(ConicFocalChord.TrySolveAt(s, ang, out var g), $"抛物线 {ang}° 有两交点", file: "FocalChord");
            CheckChordCommon(s, g, $"抛物线 {ang}°");
            CheckParabolaPoint(s, g.A, $"抛物线 A {ang}°");
            CheckParabolaPoint(s, g.B, $"抛物线 B {ang}°");
            if (ang == 90f)
            {
                Check.Near(2f * p, g.Length, 0.05f, file: "FocalChord");
                ConicFocalChord.Frame(s, out _, out _, out var focus, out _);
                Check.True(Near(g.Mid.X, focus.X, 0.05f) && Near(g.Mid.Y, focus.Y, 0.05f),
                    "抛物线通径中点 = 焦点", file: "FocalChord");
            }
        }
        // 与对称轴平行 / 接近平行：安全跳过，不会给出无界交点。
        Check.True(!ConicFocalChord.TrySolveAt(s, 0f, out _) && !ConicFocalChord.TrySolveAt(s, 180f, out _),
            "抛物线平行对称轴时安全跳过", file: "FocalChord");
        // 拖动手柄夹避：指针沿对称轴方向 → 至少夹到 8°。
        ConicFocalChord.Frame(s, out var axis, out _, out var focus0, out _);
        var perp = new Vector2(axis.Y, -axis.X);
        var along = focus0 + axis * 150f;
        float clamped = ConicFocalChord.PreviewAngleFromLocal(s, along, false, out _);
        Check.True(clamped >= ConicFocalChord.ParabolaMinAngleDeg - 0.01f
                   && clamped <= 180f - ConicFocalChord.ParabolaMinAngleDeg + 0.01f,
            "抛物线拖动近轴自动夹避", file: "FocalChord");
        // 不成直线的方向仍可自由选择（如 45°）。
        var d45 = ConicFocalChord.DirectionFromAngle(axis, 45f);
        float a45 = ConicFocalChord.PreviewAngleFromLocal(s, focus0 + d45 * 150f, false, out bool sn45);
        Check.True(sn45 && Near(a45, 45f), "抛物线 45° 吸附", file: "FocalChord");
        // 开口向右：p 与 span 保持，90° 通径仍为 2p。
        s.SetParabolaAxis(CurveAxis.OpenRight);
        Check.True(ConicFocalChord.TrySolveAt(s, 90f, out var rg), "向右抛物线 90° 有效", file: "FocalChord");
        CheckParabolaPoint(s, rg.A, "向右 A");
        CheckParabolaPoint(s, rg.B, "向右 B");
        Check.Near(2f * s.ParabolaPLocal(), rg.Length, 0.05f, file: "FocalChord");
        _ = perp;
    }

    [UnitTest]
    internal static void FocalChord_Panel_Overflow_Label_Toggle()
    {
        Check.Equal(ContextItemKind.Toggle, UnifiedShapePanel.KindOf(ContextItemId.ConicFocalChord), file: "FocalChord");
        Check.Equal("焦点弦", UnifiedShapePanel.ToggleLabel(ContextItemId.ConicFocalChord), file: "FocalChord");
        Check.Equal("焦点弦", UnifiedShapePanel.TooltipTitle(ContextItemId.ConicFocalChord), file: "FocalChord");
        Check.True(UnifiedShapePanel.TooltipNote(ContextItemId.ConicFocalChord).Length > 0, "焦点弦有悬停说明", file: "FocalChord");

        foreach (var kind in new[] { PilotKind.FocusEllipse, PilotKind.Hyperbola, PilotKind.Parabola })
        {
            var ov = UnifiedShapePanel.OverflowItemsOf(kind);
            Check.True(Array.IndexOf(ov, ContextItemId.ConicFocalChord) >= 0,
                $"{kind} 溢出弹层含焦点弦", file: "FocalChord");
        }
        var ellipse = MakeEllipse(0f, 0f, 120f, 80f);
        Check.True(!UnifiedShapePanel.IsToggleOn(ellipse, ContextItemId.ConicFocalChord), "默认关", file: "FocalChord");
        ellipse.SetConicFocalChord(true);
        Check.True(UnifiedShapePanel.IsToggleOn(ellipse, ContextItemId.ConicFocalChord)
                   && UnifiedShapePanel.DisplayOn(ellipse, ContextItemId.ConicFocalChord), "开启后显示", file: "FocalChord");
        ellipse.SetConicFocalChord(false);
        Check.True(!UnifiedShapePanel.IsToggleOn(ellipse, ContextItemId.ConicFocalChord), "再次关闭", file: "FocalChord");
    }

    private static Stroke MakeArrow(Vector2 start, Vector2 end, float width = 4f)
    {
        var s = new Stroke
        {
            Tool = Tool.Arrow, Kind = StrokeKind.Arrow,
            Color = new Color4(0.1f, 0.2f, 0.7f, 1f), Width = width,
            Dash = StrokeDash.Solid, Transform = Matrix3x2.Identity,
        };
        s.SetPoints(new[] { start, end });
        return s;
    }

    [UnitTest]
    internal static void VectorCompose_SharedOrigin_ParallelogramProjection_AndUndo()
    {
        var o = new Vector2(100f, 100f);
        var a = MakeArrow(o, new Vector2(220f, 160f));
        var b = MakeArrow(o, new Vector2(160f, 220f));
        var origin = new Vector2(100f, 100f);

        Check.True(VectorCompose.TryGetSharedOriginPair(new[] { a, b }, 1f, out var f, out var s)
                   && ReferenceEquals(f, a) && ReferenceEquals(s, b), "两条共起点箭头识别", file: "Vector");
        float tol = VectorCompose.SharedOriginToleranceLogical;
        Check.True(VectorCompose.TryGetSharedOriginPair(
            new[] { a, MakeArrow(origin + new Vector2(tol - 1f, 0f), new Vector2(300f, 300f)) }, 1f, out _, out _),
            "起点距离 ≤18 逻辑像素识别为共起点", file: "Vector");
        Check.True(!VectorCompose.TryGetSharedOriginPair(
            new[] { a, MakeArrow(origin + new Vector2(tol + 2f, 0f), new Vector2(300f, 300f)) }, 1f, out _, out _),
            "起点距离 >18 逻辑像素不识别", file: "Vector");
        Check.True(!VectorCompose.TryGetSharedOriginPair(new[] { a }, 1f, out _, out _), "单选不放向量条", file: "Vector");
        Check.True(!VectorCompose.TryGetSharedOriginPair(new[] { a, b, MakeArrow(o, new Vector2(50f, 30f)) }, 1f, out _, out _),
            "3 条共起点箭头不触发", file: "Vector");
        Check.True(!VectorCompose.TryGetSharedOriginPair(new[] { a, new Stroke { Kind = StrokeKind.Line } }, 1f, out _, out _),
            "非箭头对象不触发", file: "Vector");

        Check.True(VectorCompose.TrySolvePair(a, b, out var g) && g.Valid, "向量对解析", file: "Vector");
        var expectA = new Vector2(120f, 60f);
        var expectB = new Vector2(60f, 120f);
        Check.True(Near(g.O.X, o.X) && Near(g.O.Y, o.Y), "共起点 O", file: "Vector");
        Check.True(Near(g.VecA.X, expectA.X) && Near(g.VecA.Y, expectA.Y)
                   && Near(g.VecB.X, expectB.X) && Near(g.VecB.Y, expectB.Y), "a / b 向量分量", file: "Vector");
        Check.True(Near(g.C.X, 280f) && Near(g.C.Y, 280f), "平行四边形第四顶点 C = A+B−O", file: "Vector");
        Check.True(Near(g.C.X, g.O.X + g.VecA.X + g.VecB.X) && Near(g.C.Y, g.O.Y + g.VecA.Y + g.VecB.Y),
            "合成向量 OC = a + b 坐标精度", file: "Vector");
        Check.True(Near(g.H.X, 148f) && Near(g.H.Y, 196f), "投影垂足 H = O + proj_b(a)", file: "Vector");
        var residual = g.A - g.H;          // a − 投影 = A − H
        Check.Near(0f, Vector2.Dot(residual, g.VecB), 1e-3f, file: "Vector");
        Check.Near(0f, Vector2.Dot(residual, g.Proj) - 0f, 1e-3f, file: "Vector");
        Check.Near(Vector2.Dot(g.VecA, g.VecB) / g.VecB.LengthSquared(), (g.H - g.O).Length() / g.VecB.Length(), 1e-3f, file: "Vector");

        // 生成对象：两条淡虚线 Line + 醒目 Arrow。
        var para = VectorCompose.BuildParallelogramStrokes(a, b, out var sum);
        Check.True(para.Count == 3 && sum != null && para[2] == sum
                   && sum.Kind == StrokeKind.Arrow && sum.Dash == StrokeDash.Solid,
            "平行四边形生成 2 辅助线 + 合成箭头", file: "Vector");
        Check.True(para[0].Kind == StrokeKind.Line && para[0].Dash == StrokeDash.Dashed
                   && para[1].Kind == StrokeKind.Line && para[1].Dash == StrokeDash.Dashed,
            "辅助边为原生 Line 虚线对象", file: "Vector");
        Check.True(Near(sum.Points[0].X, o.X) && Near(sum.Points[0].Y, o.Y)
                   && Near(sum.Points[^1].X, 280f) && Near(sum.Points[^1].Y, 280f),
            "合成箭头 O → C", file: "Vector");
        Check.True(Near(sum.Color.R, 0.88f, 0.02f) && sum.Color.R > sum.Color.B + 0.3f,
            "合成向量用暖红对比色", file: "Vector");

        var proj = VectorCompose.BuildProjectionStrokes(a, b, out var pa);
        Check.True(proj.Count == 2 && pa != null && proj[1] == pa
                   && pa.Kind == StrokeKind.Arrow && pa.Dash == StrokeDash.Solid
                   && proj[0].Kind == StrokeKind.Line && proj[0].Dash == StrokeDash.Dashed,
            "投影生成垂线 AH 虚线 + 投影箭头", file: "Vector");
        Check.True(Near(proj[0].Points[0].X, g.A.X, 0.02f) && Near(proj[0].Points[0].Y, g.A.Y, 0.02f)
                   && Near(proj[0].Points[^1].X, g.H.X, 0.02f) && Near(proj[0].Points[^1].Y, g.H.Y, 0.02f),
            "垂线 A → H", file: "Vector");
        Check.True(Near(pa.Points[0].X, g.O.X, 0.02f) && Near(pa.Points[0].Y, g.O.Y, 0.02f)
                   && Near(pa.Points[^1].X, g.H.X, 0.02f) && Near(pa.Points[^1].Y, g.H.Y, 0.02f),
            "投影向量 O → H", file: "Vector");

        // 批量 AddStrokes：一次撤销整组撤回，重做恢复。
        var doc = new InkDocument();
        doc.AddStrokes(new[] { a, b });
        doc.ClearHistory();
        doc.SelectOnly(new[] { a, b });
        Check.True(VectorCompose.ApplyToDocument(doc, 1f, projection: false), "选中操作条执行合成", file: "Vector");
        Check.Equal(5, doc.Strokes.Count, file: "Vector");
        Check.True(doc.UndoDepth == 1 && doc.Selected.Count == 1 && doc.Selected[0].Kind == StrokeKind.Arrow
                   && ReferenceEquals(doc.Selected[0], doc.Strokes[^1]),
            "合成后一步撤销、自动选中合成箭头", file: "Vector");
        Check.True(doc.Undo() && doc.Strokes.Count == 2, "一次 Ctrl+Z 完整撤回整组生成对象", file: "Vector");
        Check.True(doc.Redo() && doc.Strokes.Count == 5, "重做恢复整组生成对象", file: "Vector");

        // 投影动作同样一步撤销。
        var doc2 = new InkDocument();
        var a2 = MakeArrow(o, new Vector2(220f, 160f));
        var b2 = MakeArrow(o, new Vector2(160f, 220f));
        doc2.AddStrokes(new[] { a2, b2 });
        doc2.ClearHistory();
        doc2.SelectOnly(new[] { a2, b2 });
        Check.True(VectorCompose.ApplyToDocument(doc2, 1f, projection: true), "选中操作条执行投影", file: "Vector");
        Check.Equal(4, doc2.Strokes.Count, file: "Vector");
        Check.True(doc2.UndoDepth == 1 && doc2.Selected.Count == 1 && doc2.Selected[0].Kind == StrokeKind.Arrow,
            "投影后一步撤销、自动选中投影向量", file: "Vector");
        Check.True(doc2.Undo() && doc2.Strokes.Count == 2, "投影一次撤销撤回整组", file: "Vector");
        var restored = doc2.Redo();
        Check.True(restored && doc2.Strokes.Count == 4, "投影重做恢复整组", file: "Vector");
    }

    [UnitTest]
    internal static void VectorCompose_TriangleSum_HeadToTail_AndDifference_Undo()
    {
        var a = new Vector2(100f, 300f);
        var b = new Vector2(250f, 360f);
        var c = new Vector2(200f, 160f);
        var o = new Vector2(100f, 100f);
        var ab = MakeArrow(a, b);
        var bc = MakeArrow(b, c);
        float tol = VectorCompose.SharedOriginToleranceLogical;

        // 首尾相连识别：正序 / 反序都自动还原出 AB → BC。
        Check.True(VectorCompose.TryGetHeadToTailPair(new[] { ab, bc }, 1f, out var f1, out var s1)
                   && ReferenceEquals(f1, ab) && ReferenceEquals(s1, bc),
            "首尾相连箭头（正序）识别为 AB → BC", file: "Vector");
        Check.True(VectorCompose.TryGetHeadToTailPair(new[] { bc, ab }, 1f, out var f2, out var s2)
                   && ReferenceEquals(f2, ab) && ReferenceEquals(s2, bc),
            "首尾相连箭头（反序）自动判定首向量 AB / 尾向量 BC", file: "Vector");
        Check.True(VectorCompose.TryGetHeadToTailPair(
            new[] { ab, MakeArrow(b + new Vector2(tol - 1f, 0f), c) }, 1f, out _, out _),
            "终点到起点距离 ≤18 逻辑像素识别为首尾相连", file: "Vector");
        Check.True(!VectorCompose.TryGetHeadToTailPair(
            new[] { ab, MakeArrow(b + new Vector2(tol + 2f, 0f), c) }, 1f, out _, out _),
            "终点到起点距离 >18 逻辑像素不识别为首尾相连", file: "Vector");
        Check.True(!VectorCompose.TryGetHeadToTailPair(new[] { ab }, 1f, out _, out _),
            "单选不识别首尾相连", file: "Vector");
        Check.True(!VectorCompose.TryGetHeadToTailPair(new[] { ab, bc, MakeArrow(c, a) }, 1f, out _, out _),
            "3 条首尾相接箭头不触发", file: "Vector");
        // 共起点一对不算首尾相连（走平行四边形 / 差 / 投影条）。
        var oa = MakeArrow(o, a);
        var ob = MakeArrow(o, b);
        Check.True(!VectorCompose.TryGetHeadToTailPair(new[] { oa, ob }, 1f, out _, out _),
            "共起点两条箭头不进三角形加法", file: "Vector");

        // 三角形法则几何：AB + BC => AC。
        Check.True(VectorCompose.TrySolveTrianglePair(ab, bc, out var ta, out var tb, out var tc)
                   && Near(ta.X, a.X) && Near(ta.Y, a.Y) && Near(tb.X, b.X) && Near(tb.Y, b.Y)
                   && Near(tc.X, c.X) && Near(tc.Y, c.Y),
            "首尾相连三角形三顶点 A / B / C", file: "Vector");
        var tri = VectorCompose.BuildTriangleSumStrokes(ab, bc, out var ac);
        Check.True(tri.Count == 1 && ac != null && tri[0] == ac
                   && ac.Kind == StrokeKind.Arrow && ac.Dash == StrokeDash.Solid
                   && Near(ac.Points[0].X, a.X, 0.01f) && Near(ac.Points[0].Y, a.Y, 0.01f)
                   && Near(ac.Points[^1].X, c.X, 0.01f) && Near(ac.Points[^1].Y, c.Y, 0.01f)
                   && Near(ac.Color.R, 0.88f, 0.02f) && ac.Color.R > ac.Color.B + 0.3f,
            "三角形法则生成醒目合成向量 AC（首起点 A → 尾终点 C）", file: "Vector");

        // 共起点减法：BA = a - b（从 B 终点指向 A 终点）。
        var aEnd = new Vector2(220f, 160f);
        var bEnd = new Vector2(160f, 220f);
        var va = MakeArrow(o, aEnd);
        var vb = MakeArrow(o, bEnd);
        var diff = VectorCompose.BuildDifferenceStrokes(va, vb, out var ba);
        Check.True(diff.Count == 1 && ba != null && diff[0] == ba
                   && ba.Kind == StrokeKind.Arrow && ba.Dash == StrokeDash.Solid
                   && Near(ba.Points[0].X, bEnd.X, 0.01f) && Near(ba.Points[0].Y, bEnd.Y, 0.01f)
                   && Near(ba.Points[^1].X, aEnd.X, 0.01f) && Near(ba.Points[^1].Y, aEnd.Y, 0.01f)
                   && Near(ba.Points[^1].X - ba.Points[0].X, aEnd.X - bEnd.X, 0.01f)
                   && Near(ba.Points[^1].Y - ba.Points[0].Y, aEnd.Y - bEnd.Y, 0.01f),
            "共起点差向量 B → A = a - b", file: "Vector");

        // 文档动作：反序框选首尾相连 → 三角形合成一步撤销 + 自动选中；撤销/重做整组。
        var docTri = new InkDocument();
        var tAb = MakeArrow(a, b);
        var tBc = MakeArrow(b, c);
        docTri.AddStrokes(new[] { tAb, tBc });
        docTri.ClearHistory();
        docTri.SelectOnly(new[] { tBc, tAb });       // 反序选择
        Check.True(VectorCompose.ApplyToDocument(docTri, 1f, VectorComposeAction.TriangleSum),
            "反序选中首尾相连箭头可执行三角形合成", file: "Vector");
        Check.Equal(3, docTri.Strokes.Count, file: "Vector");
        Check.True(docTri.UndoDepth == 1 && docTri.Selected.Count == 1
                   && docTri.Selected[0].Kind == StrokeKind.Arrow
                   && ReferenceEquals(docTri.Selected[0], docTri.Strokes[^1])
                   && Near(docTri.Selected[0].Points[0].X, a.X, 0.01f)
                   && Near(docTri.Selected[0].Points[^1].X, c.X, 0.01f),
            "三角形合成一步撤销、自动选中 A → C 合成箭头", file: "Vector");
        Check.True(docTri.Undo() && docTri.Strokes.Count == 2, "撤销一次撤回三角形合成箭头", file: "Vector");
        Check.True(docTri.Redo() && docTri.Strokes.Count == 3, "重做恢复三角形合成箭头", file: "Vector");

        // 共起点差向量动作：一步撤销 + 自动选中，且共起点不误触发三角形合成。
        var docDiff = new InkDocument();
        var dA = MakeArrow(o, aEnd);
        var dB = MakeArrow(o, bEnd);
        docDiff.AddStrokes(new[] { dA, dB });
        docDiff.ClearHistory();
        docDiff.SelectOnly(new[] { dA, dB });
        Check.True(VectorCompose.ApplyToDocument(docDiff, 1f, VectorComposeAction.Difference),
            "共起点选中可执行差向量 a - b", file: "Vector");
        Check.Equal(3, docDiff.Strokes.Count, file: "Vector");
        Check.True(docDiff.UndoDepth == 1 && docDiff.Selected.Count == 1
                   && docDiff.Selected[0].Kind == StrokeKind.Arrow
                   && Near(docDiff.Selected[0].Points[0].X, bEnd.X, 0.01f)
                   && Near(docDiff.Selected[0].Points[^1].X, aEnd.X, 0.01f),
            "差向量一步撤销、自动选中 B → A", file: "Vector");
        Check.True(docDiff.Undo() && docDiff.Strokes.Count == 2, "撤销一次撤回差向量", file: "Vector");
        Check.True(!VectorCompose.ApplyToDocument(docDiff, 1f, VectorComposeAction.TriangleSum),
            "共起点箭头不触发三角形合成", file: "Vector");

        // 两条普通不相连箭头：两种向量动作都保持无操作（不污染普通多选）。
        var docPlain = new InkDocument();
        var p1 = MakeArrow(new Vector2(10f, 10f), new Vector2(110f, 10f));
        var p2 = MakeArrow(new Vector2(500f, 500f), new Vector2(600f, 500f));
        docPlain.AddStrokes(new[] { p1, p2 });
        docPlain.ClearHistory();
        docPlain.SelectOnly(new[] { p1, p2 });
        Check.True(!VectorCompose.ApplyToDocument(docPlain, 1f, VectorComposeAction.ParallelogramSum)
                   && !VectorCompose.ApplyToDocument(docPlain, 1f, VectorComposeAction.Difference)
                   && !VectorCompose.ApplyToDocument(docPlain, 1f, VectorComposeAction.TriangleSum)
                   && docPlain.Strokes.Count == 2,
            "两条普通不相连箭头不触发任何向量动作", file: "Vector");
    }
}
