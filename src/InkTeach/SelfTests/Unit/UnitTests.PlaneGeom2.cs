// [职责] P2 阶段 1 平面几何 2.0 纯逻辑回归：三角形规整 / 三心四线两圆 / 直角判定、圆切线垂直性 / 垂径定理 / 圆周角定理、手柄位置与拖动反解、撤销与存档往返、统一面板目录。
// [测试] --unittest PlaneGeom2

using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsPlaneGeom2
{
    private static bool Near(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;

    private static Stroke MakeTriangle(Vector2 a, Vector2 b, Vector2 c)
    {
        var s = new Stroke
        {
            Tool = Tool.Triangle, Kind = StrokeKind.Triangle,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(a.X, a.Y, 1f, 0);
        s.AddPoint(b.X, b.Y, 1f, 0);
        s.AddPoint(c.X, c.Y, 1f, 0);
        s.PreparePlaneGeom2Edit();     // 新对象：打 schema 标记、辅助默认全关
        return s;
    }

    private static Stroke MakeCircle(float cx, float cy, float r)
    {
        var s = new Stroke
        {
            Tool = Tool.Circle, Kind = StrokeKind.Circle,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.AddPoint(cx + r, cy, 1f, 0);
        s.PreparePlaneGeom2Edit();
        return s;
    }

    private static Vector2 P(Stroke s, int i) => new(s.Points[i].X, s.Points[i].Y);

    private static void SetTrianglePoints(Stroke s, Vector2 a, Vector2 b, Vector2 c)
    {
        s.SetPoints(new[] { a, b, c });
    }

    private static float SideDist(Vector2 p, Vector2 a, Vector2 b)
    {
        var e = b - a;
        if (e.LengthSquared() < 1e-8f) return Vector2.Distance(p, a);
        float t = Math.Clamp(Vector2.Dot(p - a, e) / e.LengthSquared(), 0f, 1f);
        return Vector2.Distance(p, a + e * t);
    }

    [UnitTest]
    internal static void PlaneGeom2_Triangle_Regularize_RightIsoscelesEquilateral()
    {
        // 等腰规整：底边 B/C 固定，AB = AC，顶点落中垂线。
        var s = MakeTriangle(new Vector2(40f, -300f), new Vector2(-200f, 0f), new Vector2(200f, 0f));
        var b0 = P(s, 1); var c0 = P(s, 2);
        var iso = s.TriangleRegularizePointsLocal(TriangleRegularizeKind.Isosceles);
        Check.True(iso.Length == 3 && iso[1] == b0 && iso[2] == c0, "等腰规整：底边 B/C 逐位不变", file: "PlaneGeom2");
        Check.Near(iso[0].X, (b0.X + c0.X) * 0.5f, 0.01f, file: "PlaneGeom2");
        Check.Near(Vector2.Distance(iso[0], b0), Vector2.Distance(iso[0], c0), 0.02f, file: "PlaneGeom2");
        Check.True(iso[0].Y < 0f, "等腰规整：顶点仍在原侧", file: "PlaneGeom2");

        // 等边规整：三边等长、底边固定。
        var eq = s.TriangleRegularizePointsLocal(TriangleRegularizeKind.Equilateral);
        float ab = Vector2.Distance(eq[0], eq[1]);
        float ac = Vector2.Distance(eq[0], eq[2]);
        float bc = Vector2.Distance(eq[1], eq[2]);
        Check.True(eq[1] == b0 && eq[2] == c0, "等边规整：底边位置不变", file: "PlaneGeom2");
        Check.Near(ab, bc, 0.02f, file: "PlaneGeom2");
        Check.Near(ac, bc, 0.02f, file: "PlaneGeom2");

        // 直角规整（接近 90° 的是顶角 → 顶角取直角；泰勒斯）。
        var wide = MakeTriangle(new Vector2(0f, -300f), new Vector2(-220f, 0f), new Vector2(220f, 0f));
        var gr = PlaneGeom2.TriangleGeometryOf(wide);
        float da = MathF.Abs(gr.AngleADeg - 90f), db = MathF.Abs(gr.AngleBDeg - 90f), dc = MathF.Abs(gr.AngleCDeg - 90f);
        bool apexNearest = da <= db && da <= dc;
        var rt = wide.TriangleRegularizePointsLocal(TriangleRegularizeKind.Right);
        var rgeo = PlaneGeom2.TriangleGeometryOf(rt[0], rt[1], rt[2]);
        Check.Near(apexNearest ? rgeo.AngleADeg : db <= dc ? rgeo.AngleBDeg : rgeo.AngleCDeg, 90f, 0.02f, file: "PlaneGeom2");
        Check.True(rt[1] == P(wide, 1) && rt[2] == P(wide, 2), "直角规整：底边 B/C 保持稳定", file: "PlaneGeom2");

        // 近似直角的三角形规整后内角恰好 90°（±1° 判定）。
        var nearRight = MakeTriangle(new Vector2(0f, -101f), new Vector2(-100f, 0f), new Vector2(100f, 0f));
        var nr = nearRight.TriangleRegularizePointsLocal(TriangleRegularizeKind.Right);
        var ng = PlaneGeom2.TriangleGeometryOf(nr[0], nr[1], nr[2]);
        Check.True(PlaneGeom2.IsRightAngleDegrees(ng.AngleADeg), "直角规整后：顶角落在 90°±1° 判据内", file: "PlaneGeom2");
        Check.True(PlaneGeom2.IsRightAngleDegrees(90f) && !PlaneGeom2.IsRightAngleDegrees(88.5f),
            "直角判定容差 ±1°", file: "PlaneGeom2");

        // 退化三角形（共线）不规整。
        var deg = MakeTriangle(new Vector2(0f, 0f), new Vector2(100f, 0f), new Vector2(200f, 0f));
        var same = deg.TriangleRegularizePointsLocal(TriangleRegularizeKind.Equilateral);
        Check.True(same[0] == P(deg, 0) && same[1] == P(deg, 1) && same[2] == P(deg, 2),
            "退化三角形：规整原样返回", file: "PlaneGeom2");
    }

    [UnitTest]
    internal static void PlaneGeom2_Triangle_CentersAltitudesBisectorsAndBounds()
    {
        // 直角三角形 A=(0,0)（直角）、B=(400,0)、C=(0,300)（3-4-5）。
        var s = MakeTriangle(new Vector2(0f, 0f), new Vector2(400f, 0f), new Vector2(0f, 300f));
        var g = PlaneGeom2.TriangleGeometryOf(s);
        Check.True(g.Valid && Near(g.Area, 60000f, 0.5f), "面积 = 60000", file: "PlaneGeom2");
        Check.True(PlaneGeom2.IsRightAngleDegrees(g.AngleADeg), "A 为直角", file: "PlaneGeom2");
        Check.Near(g.SideA, 500f, 0.01f, file: "PlaneGeom2");
        Check.True(Near(g.Centroid.X, 400f / 3f, 0.01f) && Near(g.Centroid.Y, 100f, 0.01f),
            "重心 G = (A+B+C)/3", file: "PlaneGeom2");
        Check.True(Near(g.Circumcenter.X, 200f, 0.01f) && Near(g.Circumcenter.Y, 150f, 0.01f)
                   && Near(g.Circumradius, 250f, 0.01f), "外心 O = 斜边中点 (200,150)，R=250", file: "PlaneGeom2");
        Check.True(Near(Vector2.Distance(g.Circumcenter, g.C), g.Circumradius, 0.01f),
            "外接圆过三顶点", file: "PlaneGeom2");
        // 直角三角形的内切圆：r = (b+c-a)/2 = 100，内心 (r,r) = (100,100)。
        Check.True(Near(g.Incenter.X, 100f, 0.02f) && Near(g.Incenter.Y, 100f, 0.02f)
                   && Near(g.Inradius, 100f, 0.02f), "内心 I=(100,100)，r=100", file: "PlaneGeom2");
        Check.True(Near(SideDist(g.Incenter, g.A, g.B), g.Inradius, 0.02f)
                   && Near(SideDist(g.Incenter, g.B, g.C), g.Inradius, 0.02f)
                   && Near(SideDist(g.Incenter, g.C, g.A), g.Inradius, 0.02f),
            "内心到三边距离均等于 r", file: "PlaneGeom2");
        // 三条高线共点：垂心 = A（直角三角形直角顶点）。
        Check.True(Near(g.Orthocenter.X, 0f, 0.02f) && Near(g.Orthocenter.Y, 0f, 0.02f),
            "直角三角形垂心 = 直角顶点 A", file: "PlaneGeom2");
        // 高线垂足：A 到斜边 BC 的垂足 (144,192)，AF ⟂ BC。
        Check.True(Near(g.FootA.X, 144f, 0.05f) && Near(g.FootA.Y, 192f, 0.05f), "垂足 F_A=(144,192)", file: "PlaneGeom2");
        Check.Near(Vector2.Dot(g.A - g.FootA, g.C - g.B), 0f, 0.02f, file: "PlaneGeom2");
        Check.True(!g.FootOutsideA, "直角三角形垂足在线段内", file: "PlaneGeom2");
        // 角平分线定理：BD/DC = AB/AC = 400/300。
        float bd = Vector2.Distance(g.B, g.BisectorFootA);
        float dc = Vector2.Distance(g.C, g.BisectorFootA);
        Check.Near(bd / dc, 400f / 300f, 0.01f, file: "PlaneGeom2");
        // 中线中点。
        Check.True(Near(g.MidBC.X, 200f, 0.01f) && Near(g.MidBC.Y, 150f, 0.01f), "BC 中点", file: "PlaneGeom2");
        Check.True(Near(g.MidCA.X, 0f, 0.01f) && Near(g.MidCA.Y, 150f, 0.01f), "CA 中点", file: "PlaneGeom2");
        Check.True(Near(g.MidAB.X, 200f, 0.01f) && Near(g.MidAB.Y, 0f, 0.01f), "AB 中点", file: "PlaneGeom2");

        // 钝角三角形：高线垂足落在线段延长线上（FootOutside）。
        var obt = PlaneGeom2.TriangleGeometryOf(new Vector2(-50f, 100f), new Vector2(0f, 0f), new Vector2(200f, 0f));
        Check.True(obt.Valid && obt.FootOutsideA && obt.FootParamA < 0f, "钝角三角形：A 对边垂足在延长线上", file: "PlaneGeom2");
        Check.Near(Vector2.Dot(obt.A - obt.FootA, obt.C - obt.B), 0f, 0.02f, file: "PlaneGeom2");

        // 外接圆开启后 PaddedBounds / 辅助外接覆盖圆外区域（钝角三角形外心在形外）。
        var ob = MakeTriangle(new Vector2(-50f, 100f), new Vector2(0f, 0f), new Vector2(200f, 0f));
        var og = PlaneGeom2.TriangleGeometryOf(ob);
        Check.True(ob.PlaneGeom2AuxBoundsLocal().IsEmpty, "默认全关：无辅助外接", file: "PlaneGeom2");
        ob.SetTriangleCircumcircle(true);
        Check.True(ob.TriangleCircumcircleOn && ob.PlaneGeom2Schema, "外接圆开关映射持久位", file: "PlaneGeom2");
        var aux = ob.PlaneGeom2AuxBoundsLocal();
        Check.True(!aux.IsEmpty && aux.Contains(og.Circumcenter.X + og.Circumradius, og.Circumcenter.Y),
            "辅助外接包含外接圆", file: "PlaneGeom2");
        Check.True(ob.PaddedBounds.Contains(og.Circumcenter.X + og.Circumradius, og.Circumcenter.Y),
            "PaddedBounds 纳入外接圆范围", file: "PlaneGeom2");
        var keepFrame = new RectF { MinX = -50f, MinY = 0f, MaxX = 200f, MaxY = 100f };
        var keep = InkEngine.InkEngine.UnifiedPanelKeepOut(ob, keepFrame);
        Check.True(keep.Contains(og.Circumcenter.X + og.Circumradius, og.Circumcenter.Y),
            "UnifiedPanelKeepOut 覆盖外接圆（面板不遮挡）", file: "PlaneGeom2");
    }

    [UnitTest]
    internal static void PlaneGeom2_Circle_Tangent_PerpendicularAndSnap()
    {
        var s = MakeCircle(100f, 80f, 120f);
        Check.True(s.PlaneGeom2Schema && !s.CircleTangentOn && !s.CircleCenterDiameterOn
                   && !s.CircleChordOn && !s.CircleInscribedAngleOn, "圆默认辅助全关", file: "PlaneGeom2");
        Check.True(SelectionHandles.ShapeHandlesOf(s, stackalloc ShapeHandle[8]) == 1, "默认只有圆周点手柄", file: "PlaneGeom2");

        s.SetCircleTangent(true);
        Check.True(s.CircleTangentOn, "切线开关置开", file: "PlaneGeom2");
        Check.Near(s.CircleTangentAngleRad, -MathF.PI * 0.25f, 1e-4f, file: "PlaneGeom2");
        PlaneGeom2.CircleTangentLine(s, out var p, out var a, out var b, out var radial, out var tangent);
        var center = new Vector2(100f, 80f);
        Check.True(Near(Vector2.Distance(center, p), 120f, 0.01f), "切点 P 在圆周上", file: "PlaneGeom2");
        Check.True(p.X > center.X && p.Y < center.Y, "默认 -45° 落在右上方", file: "PlaneGeom2");
        Check.True(Near(Vector2.Dot(radial, b - a), 0f, 0.01f), "OP ⟂ 切线（径向与切线方向点积 0）", file: "PlaneGeom2");
        Check.True(Near(Vector2.Distance(a, b), 120f * 1.8f, 0.05f), "切线总长 1.8R", file: "PlaneGeom2");
        Check.True(Near(SideDist(center, a, b), 120f, 0.05f), "圆心到切线距离 = R（相切）", file: "PlaneGeom2");

        // 15° 倍数吸附（±5° 容差）。
        Check.Near(PlaneGeom2.SnapTangentAngleRad(44f * PlaneGeom2.Deg2Rad, true),
            45f * PlaneGeom2.Deg2Rad, 1e-4f, file: "PlaneGeom2");
        Check.Near(PlaneGeom2.SnapTangentAngleRad(28f * PlaneGeom2.Deg2Rad, true),
            30f * PlaneGeom2.Deg2Rad, 1e-4f, file: "PlaneGeom2");
        Check.Near(PlaneGeom2.SnapTangentAngleRad(38f * PlaneGeom2.Deg2Rad, true),
            38f * PlaneGeom2.Deg2Rad, 1e-4f, file: "PlaneGeom2");
        Check.Near(PlaneGeom2.SnapTangentAngleRad(44f * PlaneGeom2.Deg2Rad, false),
            44f * PlaneGeom2.Deg2Rad, 1e-4f, file: "PlaneGeom2");

        // 拖动反解 + 存档往返（FuncParam）。
        var target = center + new Vector2(MathF.Cos(30f * PlaneGeom2.Deg2Rad), MathF.Sin(30f * PlaneGeom2.Deg2Rad)) * 120f;
        float ang = PlaneGeom2.TangentAngleFromLocal(s, target, true);
        Check.Near(ang, 30f * PlaneGeom2.Deg2Rad, 1e-3f, file: "PlaneGeom2");
        s.SetCircleTangentAngle(ang);
        Check.True(Near(s.CircleTangentAngleRad, 30f * PlaneGeom2.Deg2Rad, 1e-4f), "SetCircleTangentAngle 写 FuncParam", file: "PlaneGeom2");
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.True(BitConverter.ToInt32(blob, 4) == InkSerializer.FormatVersion, "沿用 v47 字节布局", file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.CircleTangentOn && Near(back.CircleTangentAngleRad, 30f * PlaneGeom2.Deg2Rad, 1e-4f),
            "切线开关与切点角度存档往返", file: "InkSerializer");
        Check.True(back.Clone().CircleTangentOn
                   && Near(back.Clone().CircleTangentAngleRad, 30f * PlaneGeom2.Deg2Rad, 1e-4f),
            "Clone 复制切线与切点角度", file: "PlaneGeom2");

        // 手柄：切点 P 接入 ShapeHandlesOf / ShapeHandleLocal / HandleOf。
        Span<ShapeHandle> hs = stackalloc ShapeHandle[8];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check.True(hn == 2 && hs[0] == ShapeHandle.Rim && hs[1] == ShapeHandle.CircleTangentPoint,
            "开切线后追加切点手柄", file: "PlaneGeom2");
        var hp = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.CircleTangentPoint);
        var pNow = s.CircleTangentPointLocal;
        Check.True(Near(hp.X, pNow.X, 0.05f) && Near(hp.Y, pNow.Y, 0.05f), "切点手柄位置 = 切点 P", file: "PlaneGeom2");
        Check.True(SelectionHandles.HandleOf(s, SelHandle.FuncParam) == ShapeHandle.CircleTangentPoint,
            "SelHandle.FuncParam 翻译为切点手柄", file: "PlaneGeom2");

        // 切线端点超出圆外 → PaddedBounds / 辅助外接覆盖。
        s.SetCircleTangentAngle(-45f * PlaneGeom2.Deg2Rad);
        PlaneGeom2.CircleTangentLine(s, out _, out var ta, out var tb, out _, out _);
        Check.True(s.PlaneGeom2AuxBoundsLocal().Contains(ta.X, ta.Y)
                   && s.PlaneGeom2AuxBoundsLocal().Contains(tb.X, tb.Y),
            "辅助外接覆盖切线两端", file: "PlaneGeom2");
        Check.True(s.PaddedBounds.Contains(ta.X, ta.Y) && s.PaddedBounds.Contains(tb.X, tb.Y),
            "PaddedBounds 纳入切线", file: "PlaneGeom2");
        var keepFrame = new RectF { MinX = 0f, MinY = 0f, MaxX = 200f, MaxY = 200f };
        var keep = InkEngine.InkEngine.UnifiedPanelKeepOut(s, keepFrame);
        Check.True(keep.Contains(ta.X, ta.Y) && keep.Contains(tb.X, tb.Y),
            "UnifiedPanelKeepOut 覆盖切线（面板不遮挡）", file: "PlaneGeom2");
    }

    [UnitTest]
    internal static void PlaneGeom2_Circle_ChordAndInscribedAngleLaws()
    {
        var s = MakeCircle(100f, 80f, 120f);
        s.SetCircleChord(true);
        Check.Near(s.CircleChordRatio, 0.55f, 1e-5f, file: "PlaneGeom2");
        PlaneGeom2.CircleChord(s, out var a, out var b, out var m, out float d, out float half);
        Check.True(Near(a.Y, b.Y, 1e-4f) && Near(a.Y, 80f + 0.55f * 120f, 0.01f), "默认水平弦位于圆心下方 0.55R", file: "PlaneGeom2");
        Check.Near(a.X + half, 100f, 0.02f, file: "PlaneGeom2");
        Check.True(Near(d * d + half * half, 120f * 120f, 0.05f), "垂径定理：R² = d² + (L/2)²（默认）", file: "PlaneGeom2");

        // 拖 M 反解弦心距比并夹取。
        float dragged = PlaneGeom2.ChordRatioFromLocal(s, new Vector2(100f, 80f + 0.42f * 120f));
        Check.Near(dragged, 0.42f, 1e-4f, file: "PlaneGeom2");
        Check.Near(PlaneGeom2.ChordRatioFromLocal(s, new Vector2(0f, 80f + 5f * 120f)),
            PlaneGeom2.CircleChordMaxRatio, 1e-4f, file: "PlaneGeom2");
        s.SetCircleChordRatio(dragged);
        PlaneGeom2.CircleChord(s, out _, out _, out var mNow, out d, out half);
        Check.Near(d, 0.42f * 120f, 0.02f, file: "PlaneGeom2");
        Check.True(Near(d * d + half * half, 120f * 120f, 0.05f), "垂径定理：R² = d² + (L/2)²（拖动后）", file: "PlaneGeom2");
        Span<ShapeHandle> hs = stackalloc ShapeHandle[8];
        Check.True(SelectionHandles.ShapeHandlesOf(s, hs) == 2 && hs[1] == ShapeHandle.CircleChordMid,
            "开弦与垂径后追加弦中点 M 手柄", file: "PlaneGeom2");
        var mh = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.CircleChordMid);
        Check.True(Near(mh.X, mNow.X, 0.05f) && Near(mh.Y, mNow.Y, 0.05f), "M 手柄位置 = 弦中点", file: "PlaneGeom2");
        Check.True(SelectionHandles.HandleOf(s, SelHandle.FuncParam2) == ShapeHandle.CircleChordMid,
            "SelHandle.FuncParam2 翻译为弦中点手柄", file: "PlaneGeom2");

        // 圆参数手柄提交走 SetStrokeGeometryAction（点表不变，只写 FuncParamB）：一步撤销 / 重做。
        var chordDoc = new InkDocument();
        chordDoc.AddStroke(s);
        chordDoc.ClearHistory();
        var pts = new[] { P(s, 0), P(s, 1) };
        Check.True(chordDoc.ApplyGeometry(s, pts, null, null, null, null, null, null, 0.25f, null)
                   && chordDoc.UndoDepth == 1 && Near(s.CircleChordRatio, 0.25f, 1e-4f),
            "圆手柄拖动提交：FuncParamB 一步撤销入栈", file: "EditAction");
        Check.True(chordDoc.Undo() && Near(s.CircleChordRatio, 0.42f, 1e-4f), "撤销弦中点拖动", file: "EditAction");
        Check.True(chordDoc.Redo() && Near(s.CircleChordRatio, 0.25f, 1e-4f), "重做弦中点拖动", file: "EditAction");
        s.SetCircleChordRatio(0.42f);

        // 圆周角演示：固定底弧 AB 圆心角 100°，优弧动点 P 处圆周角恒为 50°。
        var c = MakeCircle(0f, 0f, 100f);
        c.SetCircleInscribedAngle(true);
        PlaneGeom2.CircleInscribed(c, out var ia, out var ib, out var ip, out float centralDeg, out float inscribedDeg);
        Check.True(Near(centralDeg, 100f, 0.05f), "圆心角 ∠AOB = 100°", file: "PlaneGeom2");
        Check.True(Near(inscribedDeg, 50f, 0.05f), "默认顶部 P：圆周角 ∠APB = 50°", file: "PlaneGeom2");
        Check.True(Near(inscribedDeg, centralDeg * 0.5f, 0.05f), "圆周角 = 圆心角一半", file: "PlaneGeom2");
        Check.True(ip.Y < 0f, "默认 P 在顶部（上半圆）", file: "PlaneGeom2");

        // 拖动 P 到优弧上多个位置（含靠近 A/B 的边界）：圆周角恒为 50°。
        foreach (float deg in new[] { -150f, -120f, -60f, -20f, 0f, 10f, 170f })
        {
            var local = new Vector2(MathF.Cos(deg * PlaneGeom2.Deg2Rad), MathF.Sin(deg * PlaneGeom2.Deg2Rad)) * 100f;
            float next = PlaneGeom2.InscribedAngleFromLocal(c, local);
            c.SetCircleInscribedAngle(next);
            PlaneGeom2.CircleInscribed(c, out _, out _, out var pp, out float cd, out float id);
            Check.True(Near(id, cd * 0.5f, 0.2f), $"优弧动点 {deg}°：圆周角仍为圆心角一半", file: "PlaneGeom2");
            Check.True(Near(id, 50f, 0.2f), $"优弧动点 {deg}°：圆周角恒为 50°", file: "PlaneGeom2");
            float pd = MathF.Atan2(pp.Y, pp.X) * PlaneGeom2.Rad2Deg;
            if (pd < 0f) pd += 360f;
            Check.True(pd <= 38.5f || pd >= 141.5f, $"P 不会滑入下方底弧（{deg}° → {pd:F1}°）", file: "PlaneGeom2");
        }
        // 拖到下方底弧 90° 会被夹回优弧端点附近，仍保持 50°。
        float blocked = PlaneGeom2.InscribedAngleFromLocal(c, new Vector2(0f, 100f));
        c.SetCircleInscribedAngle(blocked);
        PlaneGeom2.CircleInscribed(c, out _, out _, out _, out float cdb, out float idb);
        Check.True(Near(idb, cdb * 0.5f, 0.3f), "拖入底弧：夹回优弧后仍满足定理", file: "PlaneGeom2");
        Check.True(SelectionHandles.HandleOf(c, SelHandle.FuncTangent) == ShapeHandle.CircleInscribedP,
            "SelHandle.FuncTangent 翻译为圆周角动点手柄", file: "PlaneGeom2");

        // 存档往返（FuncParamB / FuncParamC）。
        c.SetCircleChord(true);
        c.SetCircleChordRatio(0.42f);
        c.SetCircleTangent(true);
        byte[] blob = InkSerializer.SaveStrokes(new[] { c });
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.CircleChordOn && back.CircleInscribedAngleOn && back.CircleTangentOn
                   && Near(back.CircleChordRatio, 0.42f, 1e-4f)
                   && Near(back.CircleInscribedAngleRad, c.CircleInscribedAngleRad, 1e-4f),
            "弦位置比 / 圆周角角度 / 切线随既有字段存档往返", file: "InkSerializer");
    }

    [UnitTest]
    internal static void PlaneGeom2_Triangle_Actions_UndoRedo_AndPersistence()
    {
        var s = MakeTriangle(new Vector2(0f, -101f), new Vector2(-100f, 0f), new Vector2(100f, 0f));
        var doc = new InkDocument();
        doc.AddStroke(s);
        doc.ClearHistory();
        var oldPts = new[] { P(s, 0), P(s, 1), P(s, 2) };
        var next = s.TriangleRegularizePointsLocal(TriangleRegularizeKind.Right);
        Check.True(next != null && next.Length == 3, "三角形规整返回新的三顶点", file: "PlaneGeom2");
        var act = new SetStrokeGeometryAction(s, next);
        act.Redo(doc);
        doc.CommitInteractive(act);
        Check.True(doc.UndoDepth == 1, "规整动作一步撤销入栈", file: "EditAction");
        var gAfter = PlaneGeom2.TriangleGeometryOf(s);
        Check.True(PlaneGeom2.IsRightAngleDegrees(gAfter.AngleADeg), "规整后顶角为 90°", file: "PlaneGeom2");
        Check.True(doc.Undo(), "撤销规整", file: "EditAction");
        Check.True(Near(P(s, 0).Y, oldPts[0].Y, 0.001f), "撤销后顶点恢复原位", file: "PlaneGeom2");
        Check.True(doc.Redo(), "重做规整", file: "EditAction");
        Check.True(PlaneGeom2.IsRightAngleDegrees(PlaneGeom2.TriangleGeometryOf(s).AngleADeg),
            "重做后仍为直角三角形", file: "PlaneGeom2");
        doc.Undo();

        // 全部 6 个三角形开关 + Clone + 存档往返。
        s.SetTriangleAltitude(true);
        s.SetTriangleCircumcircle(true);
        s.SetTriangleMedian(true);
        s.SetTriangleBisector(true);
        s.SetTriangleIncircle(true);
        s.SetTriangleAnnotate(true);
        Check.True(s.PlaneGeom2Schema && s.TriangleAltitudeOn && s.TriangleCircumcircleOn
                   && s.TriangleMedianOn && s.TriangleBisectorOn && s.TriangleIncircleOn && s.TriangleAnnotateOn,
            "六个三角形开关全开并写 schema 标记", file: "PlaneGeom2");
        var clone = s.Clone();
        Check.True(clone.PlaneGeom2Schema && clone.TriangleAltitudeOn && clone.TriangleCircumcircleOn
                   && clone.TriangleMedianOn && clone.TriangleBisectorOn && clone.TriangleIncircleOn
                   && clone.TriangleAnnotateOn, "Clone 复制三角形全部辅助开关", file: "PlaneGeom2");
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.True(BitConverter.ToInt32(blob, 4) == InkSerializer.FormatVersion, "三角形辅助沿用 v47 字节布局", file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.PlaneGeom2Schema && back.TriangleAltitudeOn && back.TriangleCircumcircleOn
                   && back.TriangleMedianOn && back.TriangleBisectorOn && back.TriangleIncircleOn
                   && back.TriangleAnnotateOn, "三角形六开关完整往返", file: "InkSerializer");

        // 旧 .inkb 三角形：无 schema，raw 位原样读回但语义全关；首次点开高线才清噪音 + 打标。
        var legacy = MakeTriangle(new Vector2(0f, -100f), new Vector2(-100f, 0f), new Vector2(100f, 0f));
        legacy.FuncShowAreaRect = false;
        legacy.ShowAsymptotes = true;
        legacy.FuncShowFormula = true;
        legacy.ParabolaShowDefinition = true;
        legacy.FuncShowInverse = true;
        legacy.FuncShowInterval = true;
        legacy.FocusTriangle = true;
        byte[] oldBlob = InkSerializer.SaveStrokes(new[] { legacy });
        var oldBack = InkSerializer.LoadStrokes(oldBlob, out _)[0];
        Check.True(!oldBack.PlaneGeom2Schema && oldBack.ShowAsymptotes && oldBack.FuncShowFormula
                   && oldBack.ParabolaShowDefinition && oldBack.FuncShowInverse && oldBack.FuncShowInterval
                   && oldBack.FocusTriangle, "旧三角形：raw 历史位原样可读", file: "InkSerializer");
        Check.True(!oldBack.TriangleAltitudeOn && !oldBack.TriangleCircumcircleOn && !oldBack.TriangleMedianOn
                   && !oldBack.TriangleBisectorOn && !oldBack.TriangleIncircleOn && !oldBack.TriangleAnnotateOn
                   && oldBack.PlaneGeom2AuxBoundsLocal().IsEmpty
                   && !UnifiedShapePanel.IsToggleOn(oldBack, ContextItemId.TriangleAltitude),
            "旧三角形：无 schema → 默认彻底干净（辅助全关、不扩外接）", file: "PlaneGeom2");
        var legacyDoc = new InkDocument();
        legacyDoc.AddStroke(oldBack);
        legacyDoc.ClearHistory();
        var cleanAct = new SetConicPropAction(oldBack, SetConicPropAction.Prop.ShowAsymptotes, true);
        Check.True(cleanAct.HasChange, "旧三角形首次点开高线应视为关→开", file: "EditAction");
        cleanAct.Redo(legacyDoc);
        legacyDoc.CommitInteractive(cleanAct);
        Check.True(oldBack.PlaneGeom2Schema && oldBack.TriangleAltitudeOn && !oldBack.TriangleCircumcircleOn
                   && !oldBack.TriangleMedianOn && !oldBack.TriangleBisectorOn && !oldBack.TriangleIncircleOn
                   && !oldBack.TriangleAnnotateOn, "旧三角形首次编辑：噪音位归零 + 只保留本次点开项", file: "PlaneGeom2");
        Check.True(!oldBack.PlaneGeom2AuxBoundsLocal().IsEmpty, "旧三角形首次编辑后辅助范围生效", file: "PlaneGeom2");
        Check.True(legacyDoc.Undo() && !oldBack.TriangleAltitudeOn, "撤销首次开关", file: "EditAction");
        Check.True(legacyDoc.Redo() && oldBack.TriangleAltitudeOn, "重做首次开关", file: "EditAction");
    }

    [UnitTest]
    internal static void PlaneGeom2_Panel_Layout_Overflow_TooltipsAndCleanPreviews()
    {
        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1200f, MaxY = 800f };
        var frame = new RectF { MinX = 320f, MinY = 300f, MaxX = 520f, MaxY = 440f };

        void Expect(string name, PilotKind kind, ContextItemId[] main, ContextItemId[] overflow)
        {
            UnifiedShapePanel.ComputeLayout(L, kind, frame, 1f, vp, 0, false, rotateVisible: true, moreOpen: true);
            Check.True(L.ItemCount == main.Length, $"{name}：主行条目数 {L.ItemCount}", file: "PlaneGeom2");
            for (int i = 0; i < main.Length; i++)
                Check.True(L.Ids[i] == main[i], $"{name}：主行第 {i} 项 {L.Ids[i]}", file: "PlaneGeom2");
            var ov = UnifiedShapePanel.OverflowItemsOf(kind);
            Check.True(ov.Length == overflow.Length, $"{name}：溢出项数 {ov.Length}", file: "PlaneGeom2");
            for (int i = 0; i < overflow.Length; i++)
                Check.True(ov[i] == overflow[i], $"{name}：溢出第 {i} 项 {ov[i]}", file: "PlaneGeom2");
            static bool Overlap(in RectF a, in RectF b)
                => !(a.MaxX <= b.MinX || a.MinX >= b.MaxX || a.MaxY <= b.MinY || a.MinY >= b.MaxY);
            Check.True(!L.Card.IsEmpty && !Overlap(L.Card, frame)
                       && L.Card.MinX >= vp.MinX && L.Card.MaxX <= vp.MaxX
                       && L.Card.MinY >= vp.MinY && L.Card.MaxY <= vp.MaxY,
                $"{name}：面板在可见区内且不压选区", file: "PlaneGeom2");
            Check.True(!L.MorePopup.IsEmpty && L.MoreCount == overflow.Length
                       && L.MorePopup.MinX >= vp.MinX && L.MorePopup.MaxX <= vp.MaxX
                       && L.MorePopup.MinY >= vp.MinY && L.MorePopup.MaxY <= vp.MaxY,
                $"{name}：更多弹层可见且行数完整", file: "PlaneGeom2");
        }

        var triMain = new[]
        {
            ContextItemId.Collapse, ContextItemId.TriangleAltitude, ContextItemId.TriangleCircumcircle,
            ContextItemId.MoreMath, ContextItemId.Separator,
            ContextItemId.GenericColor, ContextItemId.GenericCopy, ContextItemId.GenericDelete, ContextItemId.GenericMore,
        };
        var triOv = new[]
        {
            ContextItemId.TriangleMedian, ContextItemId.TriangleBisector, ContextItemId.TriangleIncircle,
            ContextItemId.TriangleAnnotate, ContextItemId.TriangleRegRight, ContextItemId.TriangleRegIsosceles,
            ContextItemId.TriangleRegEquilateral, ContextItemId.VertexLabels,
        };
        var cirMain = new[]
        {
            ContextItemId.Collapse, ContextItemId.CircleCenterDiameter, ContextItemId.CircleTangent,
            ContextItemId.MoreMath, ContextItemId.Separator,
            ContextItemId.GenericColor, ContextItemId.GenericCopy, ContextItemId.GenericDelete, ContextItemId.GenericMore,
        };
        var cirOv = new[]
        {
            ContextItemId.CircleChord, ContextItemId.CircleInscribedAngle, ContextItemId.VertexLabels,
        };
        Expect("三角形", PilotKind.Triangle, triMain, triOv);
        Expect("圆", PilotKind.Circle, cirMain, cirOv);

        var tri = MakeTriangle(new Vector2(0f, -100f), new Vector2(-100f, 0f), new Vector2(100f, 0f));
        var cir = MakeCircle(0f, 0f, 100f);
        Check.True(UnifiedShapePanel.KindOf(tri) == PilotKind.Triangle
                   && UnifiedShapePanel.KindOf(cir) == PilotKind.Circle, "PilotKind 映射", file: "PlaneGeom2");
        Check.True(UnifiedShapePanel.KindOf(ContextItemId.TriangleAltitude) == ContextItemKind.Toggle
                   && UnifiedShapePanel.KindOf(ContextItemId.TriangleRegRight) == ContextItemKind.Action
                   && UnifiedShapePanel.KindOf(ContextItemId.CircleChord) == ContextItemKind.Toggle,
            "面板条目 Kind 分类", file: "PlaneGeom2");
        Check.True(UnifiedShapePanel.TooltipTitle(ContextItemId.TriangleAltitude) == "高线"
                   && UnifiedShapePanel.TooltipNote(ContextItemId.TriangleAltitude).Length > 0
                   && UnifiedShapePanel.TooltipTitle(ContextItemId.CircleTangent) == "切线"
                   && UnifiedShapePanel.TooltipNote(ContextItemId.CircleTangent).Length > 0
                   && UnifiedShapePanel.TooltipTitle(ContextItemId.TriangleRegEquilateral) == "规整：等边三角形",
            "新条目悬停提示标题与说明齐全", file: "PlaneGeom2");
        Check.True(tri.TriangleAltitudeOn == false && cir.CircleTangentOn == false, "默认开关为关", file: "PlaneGeom2");

        // 卡片小样 / 缩略图不变脏：ShapePreview 三角形与圆 schema=false、辅助位全关。
        var triPreset = Array.Find(ShapeCatalog.All, x => x.Tool == Tool.Triangle);
        var cirPreset = Array.Find(ShapeCatalog.All, x => x.Tool == Tool.Circle);
        Check.True(triPreset.Tool == Tool.Triangle && cirPreset.Tool == Tool.Circle, "目录含三角形 / 圆卡", file: "ShapeCatalog");
        foreach (var p in new[] { triPreset, cirPreset })
        {
            var pv = ShapePreview.Create(p);
            Check.True(!pv.PlaneGeom2Schema && !pv.ShowAsymptotes && !pv.FuncShowFormula
                       && !pv.ParabolaShowDefinition && !pv.FuncShowInverse && !pv.FuncShowInterval
                       && !pv.FocusTriangle && float.IsNaN(pv.FuncParam) && float.IsNaN(pv.FuncParamB)
                       && float.IsNaN(pv.FuncParamC),
                $"卡片小样 {p.Label}：辅助全关、无 schema、彻底干净", file: "ShapePreview");
        }
    }

    [UnitTest]
    internal static void PlaneGeom2_Handles_CircleCornerGripsAndTriangleAvoidance()
    {
        var cir = MakeCircle(200f, 200f, 120f);
        var frame = SelectionHandles.FrameOf(new[] { cir });
        float dpi = 1f;
        // 圆：四边非等比拉伸隐藏，保留四角等比缩放角柄；四角命中可返回角柄。
        Check.True(Stroke.UsesCornerGrips(StrokeKind.Circle) && Stroke.UsesCornerGrips(StrokeKind.Triangle)
                   && !Stroke.UsesCornerGrips(StrokeKind.Parallelogram), "UsesCornerGrips 名单", file: "PlaneGeom2");
        var tl = SelectionHandles.SolidCornerGripPosition(cir, SelHandle.TopLeft, frame, dpi);
        var hit = SelectionHandles.HitTest(tl.X, tl.Y, new[] { cir }, frame, dpi);
        Check.True(hit == SelHandle.TopLeft, $"圆：框角命中四角等比缩放角柄（实际 {hit}）", file: "PlaneGeom2");

        // 三角形：右下角与顶点 C 重合时，角柄自动外扩避让，顶点手柄优先命中。
        var tri = MakeTriangle(new Vector2(0f, -220f), new Vector2(-160f, 0f), new Vector2(160f, 0f));
        var triFrame = SelectionHandles.FrameOf(new[] { tri });
        var vc = SelectionHandles.ShapeHandleCanvasPosition(tri, ShapeHandle.Vertex2);
        var brBase = SelectionHandles.CanvasPosition(SelHandle.BottomRight, triFrame, dpi);
        Check.True(Vector2.Distance(vc, brBase) < 24f, "构造：顶点 C 贴近选区框右下角", file: "PlaneGeom2");
        var brGrip = SelectionHandles.SolidCornerGripPosition(tri, SelHandle.BottomRight, triFrame, dpi);
        Check.True(Vector2.Distance(brGrip, brBase) > 10f && Vector2.Distance(brGrip, vc) >= 28f,
            "三角形：角柄撞顶点时按 SolidCornerGripPosition 外扩避让", file: "PlaneGeom2");
        Check.True(SelectionHandles.HitTest(vc.X, vc.Y, new[] { tri }, triFrame, dpi) == SelHandle.VertexC,
            "三角形：重合处几何顶点手柄优先命中", file: "PlaneGeom2");
        var cornerHit = SelectionHandles.HitTest(brGrip.X, brGrip.Y, new[] { tri }, triFrame, dpi);
        Check.True(cornerHit == SelHandle.BottomRight, "三角形：外扩后的角柄仍可命中", file: "PlaneGeom2");
    }
}
