// [职责] 高中「单位圆（三角函数线）」装饰层（Direct2D 原生）：坐标轴箭头、角度小弧与标注、白边高对比动点 P、正弦线 MP / 余弦线 OM / 正切线 AT、特殊角刻点与象限符号口诀。
// [测试] --conicpaneltest / --shapetest / --unittest UnitCircleAndNormal

using System;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed partial class OverlayWindow
{
    private static readonly Color4 UnitSinRed = new(0.8627f, 0.1490f, 0.1490f, 0.96f);
    private static readonly Color4 UnitCosBlue = new(0.1451f, 0.4196f, 0.9216f, 0.96f);
    private static readonly Color4 UnitTanGreen = new(0.0196f, 0.5882f, 0.4118f, 0.96f);
    private static readonly Color4 UnitArcOrange = new(0.90f, 0.38f, 0.06f, 0.92f);
    private static readonly Color4 UnitArcLabel = new(0.78f, 0.31f, 0.03f, 0.96f);

    private void DrawUnitCircleDecorations(Stroke s, Matrix3x2? extra)
    {
        if (s == null || s.Kind != StrokeKind.UnitCircle || s.Points.Count < 2) return;
        // 卡片小样：主几何已经是极简十字轴 + 正圆 + 45° 终边小射线，不往缩略图塞文字/辅助线。
        if (s.PreviewNoAux || s.PreviewSmooth) return;
        var g = UnitCircleGeom.Of(s);
        if (!g.Valid) return;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float ui = Dpi / 96f;
        float lw = MathF.Max(1.1f, s.Width * 0.55f);
        var keyCol = HighContrastDotColor(s.Color);
        var labelCol = PlaneLabelColor(s.Color);

        DrawUnitCircleAxesArrows(s, g, m, ui);
        DrawUnitCircleArc(s, g, m, ui, lw);
        DrawUnitCircleBaseLabels(s, g, m, ui, labelCol);
        if (s.UnitShowTrigLinesOn) DrawUnitCircleTrigLines(s, g, m, ui, lw);
        if (s.UnitShowSpecialAnglesOn) DrawUnitCircleSpecialDots(s, g, m, ui);
        if (s.UnitShowQuadrantSignsOn) DrawUnitCircleQuadrantSigns(s, g, m, ui, labelCol);
        DrawUnitCirclePoint(s, g, m, ui, keyCol, labelCol);
    }

    private void DrawUnitCircleAxesArrows(Stroke s, in UnitCircleGeometry g, Matrix3x2 m, float ui)
    {
        float ext = g.Radius * UnitCircleGeom.AxisExtentFactor;
        float head = MathF.Min(g.Radius * 0.12f, 14f * ui);
        float spread = head * 0.45f;
        var col = Stroke.Fade(s.Color, 0.82f);
        float width = MathF.Max(1.2f, s.Width * 0.6f);
        void VHead(Vector2 tip, Vector2 dir, Vector2 perp)
        {
            var root = tip - dir * head;
            SolidSegment(root + perp * spread, tip, m, col, width, false, 0f, 0f);
            SolidSegment(root - perp * spread, tip, m, col, width, false, 0f, 0f);
        }
        VHead(g.O + new Vector2(ext, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f));
        VHead(g.O + new Vector2(0f, -ext), new Vector2(0f, -1f), new Vector2(1f, 0f));
    }

    private void DrawUnitCircleArc(Stroke s, in UnitCircleGeometry g, in Matrix3x2 m, float ui, float lw)
    {
        if (g.AngleRad < 1e-3f) return;
        float arcR = g.Radius * 0.28f;
        PlaneArcLine(g.O, arcR, 0f, -g.AngleRad, m, UnitArcOrange, MathF.Max(1.6f, s.Width * 0.72f));
        _ = lw;
        // 角度小标签：位于终边角平分线上（0.45R 处）。
        float half = g.AngleRad * 0.5f;
        var local = UnitCircleGeom.PointAtAngleLocal(g.O, g.Radius * 0.46f, half);
        var canvas = Vector2.Transform(local, m);
        string text = UnitCircleGeom.FormatAngleLabel(g.AngleRad, s.UnitUseRadian);
        DecorLabelCanvas(canvas, text, UnitArcLabel, 11f * ui, backing: true);
    }

    private void DrawUnitCircleBaseLabels(Stroke s, in UnitCircleGeometry g, Matrix3x2 m, float ui,
                                          Color4 labelCol)
    {
        void Label(Vector2 local, string text, float dx, float dy)
            => DecorLabelCanvas(Vector2.Transform(local, m) + new Vector2(dx * ui, dy * ui),
                text, labelCol, 11f * ui, backing: false);
        Label(g.O, "O", -12f, 12f);
        float ext = g.Radius * UnitCircleGeom.AxisExtentFactor;
        Label(g.O + new Vector2(ext, 0f), "x", 12f, 0f);
        Label(g.O + new Vector2(0f, -ext), "y", 0f, -12f);
        if (!s.UnitShowTrigLinesOn) return;
        Label(g.A, "A", 0f, 15f);
        if (g.TanDefined && MathF.Abs(g.TanClamped) > 0.05f)
        {
            var tc = Vector2.Transform(g.T, m) + new Vector2(11f * ui, -4f * ui);
            DecorLabelCanvas(tc, "T", labelCol, 11f * ui, backing: false, align: 1);
        }
    }

    private void DrawUnitCircleTrigLines(Stroke s, in UnitCircleGeometry g, Matrix3x2 m, float ui, float lw)
    {
        float sinW = MathF.Max(2.2f, s.Width * 0.95f);
        float cosW = MathF.Max(2.6f, s.Width * 1.10f);
        float tanW = MathF.Max(2.2f, s.Width * 0.95f);
        // 竖直切线 x = 1 的轻虚线导轨：只画到交点 T 外侧一小截（|tan| ≤ 2.8 截断，不出屏幕）。
        var guide = Stroke.Fade(UnitTanGreen, 0.34f);
        float guideW = MathF.Max(1f, s.Width * 0.45f);
        if (g.TanDefined && MathF.Abs(g.TanClamped) > 0.02f)
        {
            float yT = g.T.Y - g.A.Y;
            float sign = MathF.Sign(yT);
            var from = g.A - new Vector2(0f, sign * 0.30f * g.Radius);
            var to = g.T + new Vector2(0f, sign * 0.25f * g.Radius);
            SolidSegment(from, to, m, guide, guideW, dashed: true, 6f * ui, 4.5f * ui);
        }
        else
        {
            float shortHalf = 0.55f * g.Radius;
            SolidSegment(g.A + new Vector2(0f, shortHalf), g.A - new Vector2(0f, shortHalf),
                m, guide, guideW, dashed: true, 6f * ui, 4.5f * ui);
        }

        // 余弦线 OM（蓝）：原点 O → 垂足 M。
        if (MathF.Abs(g.Cos) > 1e-3f)
            SolidSegment(g.O, g.M, m, UnitCosBlue, cosW, false, 0f, 0f);
        // 正弦线 MP（红）：垂足 M → 点 P。
        if (MathF.Abs(g.Sin) > 1e-3f)
        {
            SolidSegment(g.M, g.P, m, UnitSinRed, sinW, false, 0f, 0f);
            if (MathF.Abs(g.Cos) > 0.02f)
            {
                var d1 = Vector2.Normalize(g.P - g.M);
                var d2 = Vector2.Normalize(g.O - g.M);
                float len = MathF.Min(10f * ui, g.Radius * 0.28f);
                SolidRightAngle(g.M, d1, d2, len, m, Stroke.Fade(UnitSinRed, 0.85f),
                    MathF.Max(1f, s.Width * 0.5f));
            }
        }
        // 正切线 AT（绿）：过 A(1,0) 竖直线与射线 OP 的交点 T；|tan| > 2.8 时截断并淡出。
        if (g.TanDefined && MathF.Abs(g.TanClamped) > 0.02f)
        {
            var tanCol = g.TanClipped ? Stroke.Fade(UnitTanGreen, 0.48f) : UnitTanGreen;
            SolidSegment(g.A, g.T, m, tanCol, tanW, dashed: g.TanClipped, 7f * ui, 5f * ui);
            if (g.TanClipped)
                SolidHollowDot(g.T, m, UnitTanGreen, ui);
            else
                SolidKeyDot(g.T, m, new Color4(UnitTanGreen.R, UnitTanGreen.G, UnitTanGreen.B, 1f), ui);
        }
        else if (g.TanClipped)
        {
            SolidHollowDot(g.A, m, UnitTanGreen, ui);
        }
        _ = lw;
    }

    private void DrawUnitCircleSpecialDots(Stroke s, in UnitCircleGeometry g, in Matrix3x2 m, float ui)
    {
        var col = Stroke.Fade(s.Color, 0.80f);
        float r = 2.3f * ui;
        foreach (float deg in UnitCircleGeom.DotDegrees)
        {
            float rad = UnitCircleGeom.DegToRad(deg);
            var local = UnitCircleGeom.PointAtAngleLocal(g.O, g.Radius, rad);
            var c = Vector2.Transform(local, m);
            _ctx.FillEllipse(new Ellipse(c, r, r), Brush(col));
        }
    }

    private void DrawUnitCircleQuadrantSigns(Stroke s, in UnitCircleGeometry g, Matrix3x2 m, float ui,
                                             Color4 labelCol)
    {
        string[] signs = { "一全正", "二正弦", "三正切", "四余弦" };
        float[] degs = { 55f, 145f, 235f, 325f };
        var faint = Stroke.Fade(labelCol, 0.58f);
        for (int i = 0; i < signs.Length; i++)
        {
            var local = UnitCircleGeom.PointAtAngleLocal(g.O, g.Radius * 0.64f,
                UnitCircleGeom.DegToRad(degs[i]));
            DecorLabelCanvas(Vector2.Transform(local, m), signs[i], faint, 10f * ui,
                backing: true, backingAlpha: 0.68f);
        }
    }

    private void DrawUnitCirclePoint(Stroke s, in UnitCircleGeometry g, in Matrix3x2 m, float ui,
                                     Color4 keyCol, Color4 labelCol)
    {
        var pc = Vector2.Transform(g.P, m);
        float dotR = 4.2f * ui;
        _scratch.Color = new Color4(1f, 1f, 1f, 0.96f);
        _ctx.FillEllipse(new Ellipse(pc, dotR + 1.7f * ui, dotR + 1.7f * ui), _scratch);
        _scratch.Color = keyCol;
        _ctx.FillEllipse(new Ellipse(pc, dotR, dotR), _scratch);
        if (!s.UnitShowCoordLabelOn) return;
        string text = UnitCircleGeom.FormatCoordLabel(g.AngleRad);
        var oc = Vector2.Transform(g.O, m);
        float side = pc.X >= oc.X ? 1f : -1f;
        float vert = pc.Y <= oc.Y ? -1f : 1f;
        var anchor = pc + new Vector2(side * 10f * ui, vert * 14f * ui);
        DecorLabelCanvas(anchor, text, labelCol, 11f * ui, backing: true,
            align: side > 0f ? 1 : 2);
    }

    /// <summary>画布坐标下的小标签（自动量宽；align: 0 居中 / 1 左对齐 / 2 右对齐 / 3 左上对齐；可选白底衬与径向偏移），供单位圆 / 正态分布装饰共用。</summary>
    private void DecorLabelCanvas(Vector2 canvasPos, string text, Color4 col, float fontPx,
                                  bool backing, float dx = 0f, float dy = 0f,
                                  Vector2 dir = default, float radialGap = 0f,
                                  int align = 0, float backingAlpha = 0.80f)
    {
        if (string.IsNullOrEmpty(text)) return;
        int px = Math.Max(8, (int)MathF.Round(fontPx));
        var fmt = AiTextFormat(px, true, true);
        float tw = MathF.Max(MeasureTextWidth(text, fmt), px * 0.8f);
        float th = px * 1.35f;
        var center = canvasPos + new Vector2(dx, dy);
        if (dir.LengthSquared() > 1e-6f)
            center += Vector2.Normalize(dir) * (radialGap + tw * 0.5f);
        if (align == 1) center.X += tw * 0.5f;
        else if (align == 2) center.X -= tw * 0.5f;
        else if (align == 3) center += new Vector2(tw * 0.5f, th * 0.5f);
        if (backing)
        {
            const float padX = 3f, padY = 1.5f;
            var rr = new Vortice.RawRectF(center.X - tw * 0.5f - padX, center.Y - th * 0.5f - padY,
                center.X + tw * 0.5f + padX, center.Y + th * 0.5f + padY);
            _ctx.FillRoundedRectangle(new RoundedRectangle(rr, 3f, 3f),
                Brush(new Color4(1f, 1f, 1f, backingAlpha)));
        }
        var rect = new Rect(center.X - tw * 0.5f, center.Y - th * 0.5f, tw + 0.5f, th);
        _ctx.DrawText(text, fmt, rect, Brush(col));
    }
}
