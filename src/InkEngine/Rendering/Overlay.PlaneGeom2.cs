// [职责] 平面几何 2.0 辅助装饰层（Direct2D 原生）：三角形高线 / 中线与重心 / 角平分线 / 外接圆 / 内切圆 / 边角标注；圆 圆心与直径 / 切线 / 弦与垂径 / 圆周角演示。
// [测试] --conicpaneltest / --shapetest / --unittest PlaneGeom2（只画在共享 DrawStrokeCore，不引入每帧状态）

using System;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed partial class OverlayWindow
{
    private static readonly Color4 PlaneTangentOrange = new(0.96f, 0.45f, 0.08f, 0.95f);
    private static readonly Color4 PlaneAccentArc = new(0.90f, 0.34f, 0.08f, 0.92f);
    private static readonly Color4 PlaneInscribedFill = new(0.95f, 0.40f, 0.10f, 0.10f);
    private static readonly Color4 PlaneCentralFill = new(0.24f, 0.48f, 0.85f, 0.09f);
    private static readonly Color4 PlaneCentralArc = new(0.24f, 0.48f, 0.85f, 0.74f);
    private static readonly Color4 PlaneCentralLabel = new(0.16f, 0.34f, 0.66f, 0.95f);

    private void DrawPlaneGeom2Decorations(Stroke s, Matrix3x2? extra)
    {
        if (s == null || s.Points.Count < 2) return;
        if (!Stroke.IsPlaneGeom2Kind(s.Kind) || !s.PlaneGeom2Schema) return;
        // 卡片小样 / 缩略图保持极致干净：不往 44×44 缩略图里塞辅助线或文字。
        if (s.PreviewNoAux || s.PreviewSmooth) return;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float ui = Dpi / 96f;
        switch (s.Kind)
        {
            case StrokeKind.Triangle: DrawTrianglePlane(s, m, ui); break;
            case StrokeKind.Circle: DrawCirclePlane(s, m, ui); break;
        }
    }

    private static Color4 PlaneLabelColor(Color4 c)
    {
        var hc = HighContrastDotColor(c);
        return new Color4(hc.R, hc.G, hc.B, 0.95f);
    }

    // =====================================================================
    //  三角形：四线四心两圆 + 边角标注
    // =====================================================================

    private void DrawTrianglePlane(Stroke s, in Matrix3x2 m, float ui)
    {
        var g = PlaneGeom2.TriangleGeometryOf(s);
        if (!g.Valid) return;
        float lw = MathF.Max(1f, s.Width * 0.55f);
        var keyCol = HighContrastDotColor(s.Color);
        var labelCol = PlaneLabelColor(s.Color);
        if (s.TriangleAltitudeOn)
            DrawTriangleAltitudes(s, g, m, ui, keyCol, labelCol);
        if (s.TriangleMedianOn)
            DrawTriangleMedians(s, g, m, ui, keyCol, labelCol);
        if (s.TriangleBisectorOn)
            DrawTriangleBisectors(s, g, m, ui, keyCol, labelCol);
        if (s.TriangleCircumcircleOn)
        {
            var col = Stroke.Fade(s.Color, 0.58f);
            SolidEllipseArc(g.Circumcenter, g.Circumradius, g.Circumradius, 0f, 1f, m, col,
                MathF.Max(1f, s.Width * 0.5f), dashed: true, fill: false);
            SolidKeyDot(g.Circumcenter, m, keyCol, ui);
            SolidLabelAt("O", g.Circumcenter, m, -13f * ui, -10f * ui, labelCol, ui);
        }
        if (s.TriangleIncircleOn)
        {
            var col = Stroke.Fade(s.Color, 0.64f);
            SolidEllipseArc(g.Incenter, g.Inradius, g.Inradius, 0f, 1f, m, col,
                lw, dashed: true, fill: false);
            SolidKeyDot(g.Incenter, m, keyCol, ui);
            SolidLabelAt("I", g.Incenter, m, 13f * ui, 10f * ui, labelCol, ui);
        }
        if (s.TriangleAnnotateOn)
            DrawTriangleAnnotations(s, g, m, ui, labelCol);
    }

    private void DrawTriangleAltitudes(Stroke s, in TrianglePlaneGeometry g, Matrix3x2 m,
                                       float ui, Color4 keyCol, Color4 labelCol)
    {
        var fade = Stroke.Fade(s.Color, 0.64f);
        float width = MathF.Max(1f, s.Width * 0.52f);
        void One(Vector2 v, Vector2 p, Vector2 q, Vector2 foot, float t, bool outside)
        {
            SolidSegment(v, foot, m, fade, width, dashed: true, 7f * ui, 5f * ui);
            if (outside)
            {
                if (t < 0f) SolidSegment(p, foot, m, fade, width, dashed: true, 6f * ui, 4.5f * ui);
                else SolidSegment(q, foot, m, fade, width, dashed: true, 6f * ui, 4.5f * ui);
            }
            var eu = (q - p).LengthSquared() > 1e-8f ? Vector2.Normalize(q - p) : new Vector2(1f, 0f);
            var d1 = v - foot;
            d1 = d1.LengthSquared() > 1e-8f ? Vector2.Normalize(d1) : new Vector2(0f, -1f);
            var d2 = t < 0f ? eu : t > 1f ? -eu : (t < 0.5f ? -eu : eu);
            SolidRightAngle(foot, d1, d2, 8f * ui, m, fade, MathF.Max(1f, s.Width * 0.5f));
            SolidKeyDot(foot, m, keyCol, ui);
        }
        One(g.A, g.B, g.C, g.FootA, g.FootParamA, g.FootOutsideA);
        One(g.B, g.C, g.A, g.FootB, g.FootParamB, g.FootOutsideB);
        One(g.C, g.A, g.B, g.FootC, g.FootParamC, g.FootOutsideC);
        SolidKeyDot(g.Orthocenter, m, keyCol, ui);
        SolidLabelAt("H", g.Orthocenter, m, -12f * ui, -11f * ui, labelCol, ui);
    }

    private void DrawTriangleMedians(Stroke s, in TrianglePlaneGeometry g, in Matrix3x2 m,
                                     float ui, Color4 keyCol, Color4 labelCol)
    {
        var fade = Stroke.Fade(s.Color, 0.56f);
        float width = MathF.Max(1f, s.Width * 0.52f);
        SolidSegment(g.A, g.MidBC, m, fade, width, dashed: true, 6.5f * ui, 4.5f * ui);
        SolidSegment(g.B, g.MidCA, m, fade, width, dashed: true, 6.5f * ui, 4.5f * ui);
        SolidSegment(g.C, g.MidAB, m, fade, width, dashed: true, 6.5f * ui, 4.5f * ui);
        SolidHollowDot(g.MidBC, m, s.Color, ui);
        SolidHollowDot(g.MidCA, m, s.Color, ui);
        SolidHollowDot(g.MidAB, m, s.Color, ui);
        SolidKeyDot(g.Centroid, m, keyCol, ui);
        SolidLabelAt("G", g.Centroid, m, 13f * ui, 10f * ui, labelCol, ui);
    }

    private void DrawTriangleBisectors(Stroke s, in TrianglePlaneGeometry g, in Matrix3x2 m,
                                       float ui, Color4 keyCol, Color4 labelCol)
    {
        var fade = Stroke.Fade(s.Color, 0.58f);
        float width = MathF.Max(1f, s.Width * 0.50f);
        SolidSegment(g.A, g.BisectorFootA, m, fade, width, dashed: true, 7f * ui, 4.5f * ui);
        SolidSegment(g.B, g.BisectorFootB, m, fade, width, dashed: true, 7f * ui, 4.5f * ui);
        SolidSegment(g.C, g.BisectorFootC, m, fade, width, dashed: true, 7f * ui, 4.5f * ui);
        SolidKeyDot(g.Incenter, m, keyCol, ui);
        SolidLabelAt("I", g.Incenter, m, 13f * ui, 10f * ui, labelCol, ui);
    }

    private void DrawTriangleAnnotations(Stroke s, in TrianglePlaneGeometry g, Matrix3x2 m,
                                         float ui, Color4 labelCol)
    {
        var col = Stroke.Fade(s.Color, 0.80f);
        var centroidCanvas = Vector2.Transform(g.Centroid, m);
        void AngleAt(Vector2 v, Vector2 v1, Vector2 v2, float deg)
        {
            if (PlaneGeom2.IsRightAngleDegrees(deg))
            {
                var d1 = Vector2.Normalize(v1 - v);
                var d2 = Vector2.Normalize(v2 - v);
                SolidRightAngle(v, d1, d2, 9f * ui, m, col, MathF.Max(1f, s.Width * 0.55f));
                return;
            }
            var vc = Vector2.Transform(v, m);
            var toward = centroidCanvas - vc;
            if (toward.LengthSquared() > 1e-4f) toward = Vector2.Normalize(toward);
            SolidLabelAtCanvas(vc + toward * (21f * ui), $"{deg:F0}°", 0f, 0f, labelCol, ui);
        }
        AngleAt(g.A, g.B, g.C, g.AngleADeg);
        AngleAt(g.B, g.C, g.A, g.AngleBDeg);
        AngleAt(g.C, g.A, g.B, g.AngleCDeg);

        float minSide = MathF.Min(g.SideA, MathF.Min(g.SideB, g.SideC));
        if (!(minSide > 1e-4f)) return;
        void SideLabel(Vector2 p, Vector2 q, float len, string name)
        {
            var midCanvas = Vector2.Transform((p + q) * 0.5f, m);
            var away = midCanvas - centroidCanvas;
            if (away.LengthSquared() > 1e-4f) away = Vector2.Normalize(away);
            SolidLabelAtCanvas(midCanvas + away * (15f * ui),
                $"{name} {len / minSide:F1}", 0f, 0f, labelCol, ui);
        }
        SideLabel(g.B, g.C, g.SideA, "a");
        SideLabel(g.C, g.A, g.SideB, "b");
        SideLabel(g.A, g.B, g.SideC, "c");
    }

    // =====================================================================
    //  圆：圆心与直径 / 切线 / 弦与垂径 / 圆周角演示
    // =====================================================================

    private void DrawCirclePlane(Stroke s, in Matrix3x2 m, float ui)
    {
        if (!PlaneGeom2.CircleGeometryOf(s, out var o, out float radius)) return;
        float lw = MathF.Max(1f, s.Width * 0.55f);
        var keyCol = HighContrastDotColor(s.Color);
        var labelCol = PlaneLabelColor(s.Color);
        if (s.CircleCenterDiameterOn)
            DrawCircleCenterDiameter(s, o, radius, m, ui, lw, keyCol, labelCol);
        if (s.CircleTangentOn)
            DrawCircleTangent(s, o, radius, m, ui, lw, labelCol);
        if (s.CircleChordOn)
            DrawCircleChord(s, o, radius, m, ui, lw, keyCol, labelCol);
        if (s.CircleInscribedAngleOn)
            DrawCircleInscribed(s, o, radius, m, ui, lw, keyCol, labelCol);
    }

    private void DrawCircleCenterDiameter(Stroke s, Vector2 o, float radius, in Matrix3x2 m,
                                          float ui, float lw, Color4 keyCol, Color4 labelCol)
    {
        var fade = Stroke.Fade(s.Color, 0.62f);
        SolidSegment(o - new Vector2(radius, 0f), o + new Vector2(radius, 0f), m, fade,
            MathF.Max(1f, s.Width * 0.52f), dashed: true, 7f * ui, 5f * ui);
        SolidKeyDot(o, m, keyCol, ui);
        SolidLabelAt("O", o, m, -13f * ui, 12f * ui, labelCol, ui);
        SolidLabelAt("d", o + new Vector2(radius * 0.46f, 0f), m, 0f, -11f * ui, labelCol, ui);
        _ = lw;
    }

    private void DrawCircleTangent(Stroke s, Vector2 o, float radius, in Matrix3x2 m,
                                   float ui, float lw, Color4 labelCol)
    {
        PlaneGeom2.CircleTangentLine(s, out var p, out var a, out var b, out var radial, out var tangent);
        _ = o; _ = labelCol;
        SolidSegment(a, b, m, PlaneTangentOrange, MathF.Max(1.7f, s.Width * 0.75f),
            dashed: false, 0f, 0f);
        SolidSegment(o, p, m, Stroke.Fade(s.Color, 0.62f), lw, dashed: true, 7f * ui, 5f * ui);
        SolidRightAngle(p, -radial, tangent, 9f * ui, m, PlaneTangentOrange,
            MathF.Max(1f, s.Width * 0.55f));
        var dotCol = new Color4(PlaneTangentOrange.R, PlaneTangentOrange.G, PlaneTangentOrange.B, 1f);
        SolidKeyDot(p, m, dotCol, ui);
        var pc = Vector2.Transform(p, m);
        var rc = Vector2.TransformNormal(radial, m);
        rc = rc.LengthSquared() > 1e-6f ? Vector2.Normalize(rc) : new Vector2(1f, 0f);
        string text = "P · " + PlaneGeom2.FormatTangentAngle(s.CircleTangentAngleRad);
        SolidLabelAtCanvas(pc + rc * (23f * ui), text, 0f, 0f, dotCol, ui);
        _ = radius;
    }

    private void DrawCircleChord(Stroke s, Vector2 o, float radius, in Matrix3x2 m,
                                 float ui, float lw, Color4 keyCol, Color4 labelCol)
    {
        PlaneGeom2.CircleChord(s, out var a, out var b, out var mid, out float d, out _);
        var fade = Stroke.Fade(s.Color, 0.60f);
        float thin = MathF.Max(1f, s.Width * 0.52f);
        SolidSegment(a, b, m, Stroke.Fade(s.Color, 0.82f), MathF.Max(1f, s.Width * 0.62f),
            dashed: false, 0f, 0f);
        SolidSegment(o, mid, m, fade, thin, dashed: true, 6.5f * ui, 4.5f * ui);
        SolidSegment(o, a, m, fade, thin, dashed: true, 6.5f * ui, 4.5f * ui);
        SolidSegment(o, b, m, fade, thin, dashed: true, 6.5f * ui, 4.5f * ui);
        if (d > radius * 0.01f)
        {
            var dirOM = s.CircleChordRatio >= 0f ? new Vector2(0f, -1f) : new Vector2(0f, 1f);
            SolidRightAngle(mid, dirOM, new Vector2(1f, 0f), 8f * ui, m, fade,
                MathF.Max(1f, s.Width * 0.5f));
        }
        SolidKeyDot(o, m, keyCol, ui);
        SolidKeyDot(mid, m, keyCol, ui);
        SolidLabelAt("O", o, m, -13f * ui, -9f * ui, labelCol, ui);
        SolidLabelAt("M", mid, m, 12f * ui, 4f * ui, labelCol, ui);
        SolidLabelAt("d", (o + mid) * 0.5f, m, -13f * ui, 0f, labelCol, ui);
        SolidLabelAt("R", (o + a) * 0.5f, m, -4f * ui, -11f * ui, labelCol, ui);
        _ = lw;
    }

    private void DrawCircleInscribed(Stroke s, Vector2 o, float radius, in Matrix3x2 m,
                                     float ui, float lw, Color4 keyCol, Color4 labelCol)
    {
        PlaneGeom2.CircleInscribed(s, out var a, out var b, out var p,
                                   out float centralDeg, out float inscribedDeg);
        var fade = Stroke.Fade(s.Color, 0.56f);
        float thin = MathF.Max(1f, s.Width * 0.50f);
        // 固定底弧 AB（下方钝弧）与圆心角 / 圆周角的边。
        PlaneArcLine(o, radius, PlaneGeom2.CircleInscribedBaseBDeg * PlaneGeom2.Deg2Rad,
            (PlaneGeom2.CircleInscribedBaseADeg - PlaneGeom2.CircleInscribedBaseBDeg) * PlaneGeom2.Deg2Rad,
            m, Stroke.Fade(s.Color, 0.50f), MathF.Max(1.2f, s.Width * 0.55f));
        SolidSegment(o, a, m, fade, thin, dashed: false, 0f, 0f);
        SolidSegment(o, b, m, fade, thin, dashed: false, 0f, 0f);
        SolidSegment(a, b, m, Stroke.Fade(s.Color, 0.42f), thin, dashed: true, 6f * ui, 4.5f * ui);
        SolidSegment(p, a, m, Stroke.Fade(s.Color, 0.58f), thin, dashed: false, 0f, 0f);
        SolidSegment(p, b, m, Stroke.Fade(s.Color, 0.58f), thin, dashed: false, 0f, 0f);

        // 圆心角 ∠AOB：淡色扇弧 + 实时度数。
        float arcO = radius * 0.40f;
        float a0 = PlaneGeom2.CircleInscribedBaseBDeg * PlaneGeom2.Deg2Rad;
        float sweepO = (PlaneGeom2.CircleInscribedBaseADeg - PlaneGeom2.CircleInscribedBaseBDeg) * PlaneGeom2.Deg2Rad;
        PlaneSectorFill(o, arcO, a0, sweepO, m, PlaneCentralFill);
        PlaneArcLine(o, arcO, a0, sweepO, m, PlaneCentralArc, MathF.Max(1.4f, s.Width * 0.52f));
        var labelO = Vector2.Transform(
            PlaneGeom2.PointAt(o, radius * 0.64f, (a0 + sweepO * 0.5f)), m);
        SolidLabelAtCanvas(labelO, $"{centralDeg:F0}°", 0f, 0f, PlaneCentralLabel, ui);

        // 圆周角 ∠APB：强调色扇弧 + 实时度数。
        float pa = MathF.Atan2(a.Y - p.Y, a.X - p.X);
        float pb = MathF.Atan2(b.Y - p.Y, b.X - p.X);
        float delta = PlaneGeom2.NormalizeAngleRad(pb - pa);
        float arcP = MathF.Max(radius * 0.10f,
            MathF.Min(radius * 0.38f,
                MathF.Min(Vector2.Distance(a, p), Vector2.Distance(b, p)) * 0.28f));
        PlaneSectorFill(p, arcP, pa, delta, m, PlaneInscribedFill);
        PlaneArcLine(p, arcP, pa, delta, m, PlaneAccentArc, MathF.Max(1.7f, s.Width * 0.64f));
        var labelP = Vector2.Transform(
            PlaneGeom2.PointAt(p, arcP * 1.68f, pa + delta * 0.5f), m);
        SolidLabelAtCanvas(labelP, $"{inscribedDeg:F0}°", 0f, 0f, PlaneAccentArc, ui);

        SolidKeyDot(p, m, new Color4(PlaneAccentArc.R, PlaneAccentArc.G, PlaneAccentArc.B, 1f), ui);
        SolidKeyDot(a, m, keyCol, ui);
        SolidKeyDot(b, m, keyCol, ui);
        SolidLabelAt("A", a, m, -13f * ui, 10f * ui, labelCol, ui);
        SolidLabelAt("B", b, m, 13f * ui, 10f * ui, labelCol, ui);
        _ = lw;
    }

    // =====================================================================
    //  共用画弧（局部圆心 / 半径 / 弧度；经 m 映射到画布坐标）
    // =====================================================================

    private void PlaneArcLine(Vector2 centerLocal, float radiusLocal, float a0, float sweep,
                              Matrix3x2 m, Color4 col, float width)
    {
        const int segments = 36;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            Vector2 Pt(float t) => Vector2.Transform(
                centerLocal + new Vector2(MathF.Cos(a0 + sweep * t), MathF.Sin(a0 + sweep * t)) * radiusLocal, m);
            sink.BeginFigure(Pt(0f), FigureBegin.Hollow);
            for (int i = 1; i <= segments; i++) sink.AddLine(Pt(i / (float)segments));
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        _ctx.DrawGeometry(geo, Brush(col), width, Gfx.StyleFor(StrokeDash.Solid));
    }

    private void PlaneSectorFill(Vector2 centerLocal, float radiusLocal, float a0, float sweep,
                                 Matrix3x2 m, Color4 col)
    {
        const int segments = 36;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            Vector2 Pt(float t) => Vector2.Transform(
                centerLocal + new Vector2(MathF.Cos(a0 + sweep * t), MathF.Sin(a0 + sweep * t)) * radiusLocal, m);
            sink.BeginFigure(Vector2.Transform(centerLocal, m), FigureBegin.Filled);
            for (int i = 0; i <= segments; i++) sink.AddLine(Pt(i / (float)segments));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        _ctx.FillGeometry(geo, Brush(col));
    }
}
