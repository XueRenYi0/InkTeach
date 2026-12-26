// [职责] 立体几何辅助装饰层（Direct2D 原生）：高线 / 底面中心对角线 / 外接球 / 体对角线 / 面对角线 / 棱中点 / 轴截面 / 球截面圆 / 旋转体侧面展开图（贴右母线 + 圆心角标注）。
// [测试] --conicpaneltest / --shapetest / --prismtest / --unittest Solid2（辅助渲染只画在共享 DrawStrokeCore，不引入每帧状态）

using System;
using System.Collections.Generic;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed partial class OverlayWindow
{
    // ---- 外接球配色：柔蓝灰半透明球面 + 清晰细实线轮廓 + 赤道近实远虚 ----
    private static readonly Color4 SolidCircumFill = new(0.24f, 0.48f, 0.85f, 0.06f);
    private static readonly Color4 SolidCircumLine = new(0.24f, 0.48f, 0.85f, 0.62f);
    private static readonly Color4 SolidCircumDash = new(0.24f, 0.48f, 0.85f, 0.42f);
    private static readonly Color4 SolidCircumCore = new(0.14f, 0.32f, 0.66f, 1f);
    private static readonly Color4 SolidCircumLabel = new(0.16f, 0.34f, 0.66f, 0.95f);
    private static readonly Color4 SolidKeyHalo = new(1f, 1f, 1f, 0.96f);
    private static readonly Color4 SolidHollowWhite = new(1f, 1f, 1f, 1f);

    private void DrawSolid2Decorations(Stroke s, Matrix3x2? extra)
    {
        if (s == null || s.Points.Count < 2) return;
        if (!Stroke.IsSolid2Kind(s.Kind) || !s.Solid2Schema) return;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float ui = Dpi / 96f;
        switch (s.Kind)
        {
            case StrokeKind.Prism:
            case StrokeKind.Pyramid:
            case StrokeKind.Frustum:
                DrawSolidPrismFamily(s, m, ui);
                break;
            case StrokeKind.Cuboid:
                DrawSolidCuboid(s, m, ui);
                break;
            case StrokeKind.Cylinder:
            case StrokeKind.Cone:
            case StrokeKind.ConeFrustum:
                DrawSolidRevolution(s, m, ui);
                break;
            case StrokeKind.Sphere:
                DrawSolidSphereSection(s, m, ui);
                break;
        }
    }

    // ---- 三族：棱柱 / 棱锥 / 棱台 ----

    private void DrawSolidPrismFamily(Stroke s, in Matrix3x2 m, float ui)
    {
        if (s.SolidHeightOn)
        {
            var top = s.PrismTopCenterLocal();
            var foot = s.PrismHeightFootLocal();
            var baseCenter = s.PrismBaseCenterLocal();
            var fade = Stroke.Fade(s.Color, 0.62f);
            float lw = MathF.Max(1f, s.Width * 0.62f);
            SolidSegment(top, foot, m, fade, lw, dashed: true, 7f * ui, 5f * ui);
            SolidKeyDot(foot, m, HighContrastDotColor(s.Color), ui);
            float vy = top.Y <= foot.Y ? -1f : 1f;
            float hx = MathF.Abs(top.X - baseCenter.X) < 1e-3f ? 1f : (baseCenter.X > foot.X ? 1f : -1f);
            SolidRightAngle(foot, new Vector2(0f, vy), new Vector2(hx, 0f), 8f * ui, m, fade,
                MathF.Max(1f, s.Width * 0.55f));
        }
        if (s.SolidBaseDiagOn)
        {
            var fade = Stroke.Fade(s.Color, 0.54f);
            float lw = MathF.Max(1f, s.Width * 0.55f);
            var segs = s.PrismBaseDiagonalsLocal();
            for (int i = 0; i < segs.Length; i++)
                SolidSegment(segs[i].A, segs[i].B, m, fade, lw, dashed: true, 6f * ui, 4f * ui);
            SolidKeyDot(s.PrismBaseCenterLocal(), m, HighContrastDotColor(s.Color), ui);
        }
        if (s.SolidCircumsphereOn)
        {
            var (c, r) = s.PrismCircumsphereLocal();
            DrawSolidCircumsphere(c, r, s.SolidCircumsphereRadiusAnchorLocal(), m, ui);
        }
        if (s.SolidEdgeMidpointsOn)
        {
            var mids = s.PrismEdgeMidpointsLocal();
            for (int i = 0; i < mids.Length; i++) SolidHollowDot(mids[i], m, s.Color, ui);
        }
    }

    // ---- 长方体 ----

    private void DrawSolidCuboid(Stroke s, in Matrix3x2 m, float ui)
    {
        if (s.SolidBodyDiagonalOn)
        {
            var fade = Stroke.Fade(s.Color, 0.58f);
            float lw = MathF.Max(1f, s.Width * 0.58f);
            var diags = s.CuboidBodyDiagonalsLocal();
            for (int i = 0; i < diags.Length; i++)
                SolidSegment(diags[i].A, diags[i].B, m, fade, lw, dashed: true, 7f * ui, 4.5f * ui);
            SolidKeyDot(s.CuboidBodyCenterLocal(), m, HighContrastDotColor(s.Color), ui);
        }
        if (s.SolidFaceDiagonalOn)
        {
            var fade = Stroke.Fade(s.Color, 0.48f);
            float lw = MathF.Max(1f, s.Width * 0.55f);
            var diags = s.CuboidFaceDiagonalsLocal();
            for (int i = 0; i < diags.Length; i++)
                SolidSegment(diags[i].A, diags[i].B, m, fade, lw, dashed: true, 5.5f * ui, 4f * ui);
        }
        if (s.SolidCircumsphereOn)
        {
            var (c, r) = s.CuboidCircumsphereLocal();
            DrawSolidCircumsphere(c, r, s.SolidCircumsphereRadiusAnchorLocal(), m, ui);
        }
        if (s.SolidEdgeMidpointsOn)
        {
            var mids = s.CuboidEdgeMidpointsLocal();
            for (int i = 0; i < mids.Length; i++) SolidHollowDot(mids[i], m, s.Color, ui);
        }
    }

    // ---- 圆柱 / 圆锥 / 圆台 ----

    private void DrawSolidRevolution(Stroke s, in Matrix3x2 m, float ui)
    {
        if (s.SolidHeightOn)
        {
            var (top, bottom) = s.SolidHeightAxisLocal();
            var (center, rim) = s.SolidBaseRadiusLocal();
            var fade = Stroke.Fade(s.Color, 0.62f);
            float lw = MathF.Max(1f, s.Width * 0.60f);
            SolidSegment(top, bottom, m, fade, lw, dashed: true, 7f * ui, 5f * ui);
            SolidSegment(center, rim, m, Stroke.Fade(s.Color, 0.56f), lw, dashed: true, 6f * ui, 4f * ui);
            SolidKeyDot(center, m, HighContrastDotColor(s.Color), ui);
            SolidRightAngle(center, new Vector2(0f, -1f), new Vector2(1f, 0f), 8f * ui, m, fade,
                MathF.Max(1f, s.Width * 0.55f));
        }
        if (s.SolidAxialSectionOn)
        {
            var poly = s.SolidAxialSectionPolygonLocal();
            if (poly.Length >= 3)
            {
                SolidFillPolygon(poly, m, Stroke.Fade(s.Color, 0.11f));
                SolidPolyline(poly, closed: true, m, Stroke.Fade(s.Color, 0.66f),
                    MathF.Max(1f, s.Width * 0.55f), dashed: false);
            }
        }
        if (s.SolidCircumsphereOn)
        {
            var (c, r) = s.RevolutionCircumsphereLocal();
            DrawSolidCircumsphere(c, r, s.SolidCircumsphereRadiusAnchorLocal(), m, ui);
        }
        if (s.SolidLateralNetOn)
            DrawSolidLateralNet(s, m, ui);
    }

    // ---- 外接球：球面微体积底色 + 正圆实线外轮廓 + 赤道椭圆（近实远虚）+ 球心 O / 半径 R ----

    private void DrawSolidCircumsphere(Vector2 cLocal, float rLocal, Vector2 anchorLocal,
                                       in Matrix3x2 m, float ui)
    {
        if (!(rLocal > 0.5f)) return;

        // 1) 极淡蓝灰球面底色：透明玻璃球的包覆感
        SolidFillEllipse(cLocal, rLocal, rLocal, m, SolidCircumFill);

        // 2) 外轮廓正圆：干净细实线（不再用破碎虚线）
        float contourW = 1.3f * ui;
        SolidEllipseArc(cLocal, rLocal, rLocal, 0f, 1f, m, SolidCircumLine, contourW,
            dashed: false, fill: false);

        // 3) 赤道椭圆：与球工具完全一致的俯角；下半近侧实线、上半远侧虚线
        var (_, eqRy) = Stroke.SolidCircumsphereEquatorRadii(rLocal);
        SolidEllipseArc(cLocal, rLocal, eqRy, 0f, 0.5f, m, SolidCircumLine, 1.2f * ui,
            dashed: false, fill: false);
        SolidEllipseArc(cLocal, rLocal, eqRy, 0.5f, 1f, m, SolidCircumDash, 1.1f * ui,
            dashed: true, fill: false);

        // 4) 半径 R 示意虚线：球心 O → 立体上最远可见顶点 / 轮廓点
        if (Vector2.DistanceSquared(anchorLocal, cLocal) > 1e-6f)
        {
            SolidSegment(cLocal, anchorLocal, m, SolidCircumDash, 1.1f * ui,
                dashed: true, 5f * ui, 4f * ui);
        }

        // 5) 球心 O（白底外环 + 实心高对比圆点）与轻巧 O / R 标注
        SolidKeyDot(cLocal, m, SolidCircumCore, ui);
        var cCanvas = Vector2.Transform(cLocal, m);
        SolidLabelAtCanvas(cCanvas, "O", -12f * ui, -11f * ui, SolidCircumLabel, ui);

        if (Vector2.DistanceSquared(anchorLocal, cLocal) > 1e-6f)
        {
            var aCanvas = Vector2.Transform(anchorLocal, m);
            var d = aCanvas - cCanvas;
            var perp = new Vector2(-d.Y, d.X);
            if (perp.LengthSquared() > 1e-6f)
            {
                perp = Vector2.Normalize(perp);
                if (perp.Y > 0f) perp = -perp;
            }
            else perp = new Vector2(0f, -1f);
            var mid = (cCanvas + aCanvas) * 0.5f;
            SolidLabelAtCanvas(mid + perp * (11f * ui), "R", 0f, 0f, SolidCircumLabel, ui);
        }
    }

    // ---- 旋转体侧面展开图：贴右母线向右展开（圆柱矩形 / 圆锥扇形 / 圆台扇环），柔和填充 + 对象色细实线 + 教材标注 ----

    private void DrawSolidLateralNet(Stroke s, in Matrix3x2 m, float ui)
    {
        var net = s.SolidLateralNetLocal();
        if (!net.Visible) return;

        var fill = Stroke.Fade(s.Color, 0.12f);
        var line = Stroke.Fade(s.Color, 0.80f);
        var labelCol = Stroke.Fade(s.Color, 0.92f);
        float lw = MathF.Max(1f, s.Width * 0.58f);

        if (net.Kind == StrokeKind.Cylinder)
        {
            var rr = net.Rect;
            var pts = new List<Vector2>(4)
            {
                new(rr.MinX, rr.MinY), new(rr.MaxX, rr.MinY),
                new(rr.MaxX, rr.MaxY), new(rr.MinX, rr.MaxY),
            };
            SolidFillPolygon(pts, m, fill);
            SolidPolyline(pts, closed: true, m, line, lw, dashed: false);

            var bottomMid = Vector2.Transform(new Vector2((rr.MinX + rr.MaxX) * 0.5f, rr.MaxY), m);
            var rightMid = Vector2.Transform(new Vector2(rr.MaxX, (rr.MinY + rr.MaxY) * 0.5f), m);
            SolidLabelAtCanvas(bottomMid, "2πr", 0f, 11f * ui, labelCol, ui);
            SolidLabelAtCanvas(rightMid, "l", 11f * ui, 0f, labelCol, ui);
            return;
        }

        // 圆锥扇形 / 圆台扇环：顶点 / 还原圆锥顶点为圆心，起始边紧贴右母线，向右张开 θ
        float span = net.EndAngle - net.StartAngle;
        int n = Math.Clamp((int)MathF.Ceiling(MathF.Abs(span) * 16f), 12, 160);
        var poly = new List<Vector2>(n * 2 + 3);
        if (net.InnerRadius <= 0.01f)
        {
            poly.Add(net.Apex);
            for (int i = 0; i <= n; i++)
                poly.Add(NetPolar(net, net.OuterRadius, net.StartAngle + span * (i / (float)n)));
        }
        else
        {
            for (int i = 0; i <= n; i++)
                poly.Add(NetPolar(net, net.OuterRadius, net.StartAngle + span * (i / (float)n)));
            for (int i = n; i >= 0; i--)
                poly.Add(NetPolar(net, net.InnerRadius, net.StartAngle + span * (i / (float)n)));
        }
        SolidFillPolygon(poly, m, fill);
        SolidPolyline(poly, closed: true, m, line, lw, dashed: false);

        float midAngle = (net.StartAngle + net.EndAngle) * 0.5f;
        float rMid = net.InnerRadius > 0.01f
            ? (net.InnerRadius + net.OuterRadius) * 0.5f
            : net.OuterRadius * 0.5f;
        var edgeMid = Vector2.Transform(NetPolar(net, rMid, net.StartAngle), m);
        // 起始边（紧贴右母线）朝扇形内侧轻偏移，避开左侧圆锥/圆台本体的那一边。
        var edgeNormal = new Vector2(MathF.Sin(net.StartAngle), -MathF.Cos(net.StartAngle));
        var edgeNormalCanvas = Vector2.TransformNormal(edgeNormal, m);
        if (edgeNormalCanvas.LengthSquared() > 1e-6f)
            edgeNormalCanvas = Vector2.Normalize(edgeNormalCanvas);
        else
            edgeNormalCanvas = new Vector2(1f, 0f);
        SolidLabelAtCanvas(edgeMid + edgeNormalCanvas * (9f * ui), "l", 0f, 0f, labelCol, ui);

        // 扇心角旁同步轻巧标出当前圆心角（例如 120°）；圆锥顺手画一小段角弧。
        if (net.InnerRadius <= 0.01f && net.OuterRadius > 20f * ui)
        {
            float arcR = MathF.Min(net.OuterRadius * 0.20f, 46f * ui);
            SolidEllipseArc(net.Apex, arcR, arcR,
                net.StartAngle / MathF.Tau, net.EndAngle / MathF.Tau, m,
                Stroke.Fade(s.Color, 0.50f), MathF.Max(1f, s.Width * 0.42f),
                dashed: false, fill: false);
        }
        float labelR = net.InnerRadius > 0.01f
            ? net.InnerRadius + (net.OuterRadius - net.InnerRadius) * 0.25f
            : net.OuterRadius * 0.36f;
        var anglePos = Vector2.Transform(NetPolar(net, labelR, midAngle), m);
        SolidLabelAtCanvas(anglePos, $"{net.Theta * 180f / MathF.PI:F0}°", 0f, 0f, labelCol, ui);

        var outerMid = Vector2.Transform(NetPolar(net, net.OuterRadius, midAngle), m);
        if (net.InnerRadius <= 0.01f)
        {
            SolidLabelAtCanvas(outerMid, "2πr", 0f, 11f * ui, labelCol, ui);
        }
        else
        {
            var innerMid = Vector2.Transform(NetPolar(net, net.InnerRadius, midAngle), m);
            SolidLabelAtCanvas(innerMid, "2πr'", 0f, -10f * ui, labelCol, ui);
            SolidLabelAtCanvas(outerMid, "2πr", 0f, 11f * ui, labelCol, ui);
        }
    }

    private static Vector2 NetPolar(in SolidLateralNetLocal net, float radius, float angle)
        => net.Apex + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;

    // ---- 球截面圆：R² = r² + d² ----

    private void DrawSolidSphereSection(Stroke s, in Matrix3x2 m, float ui)
    {
        if (!s.SolidSectionCircleOn) return;
        var (o, o1, _, d, r) = s.SphereSectionLocal();
        float erx = r;
        float ery = MathF.Max(0.5f, r * Stroke.SolidEllipseRatio);
        var fade = Stroke.Fade(s.Color, 0.66f);
        float lw = MathF.Max(1f, s.Width * 0.55f);
        var keyCol = HighContrastDotColor(s.Color);

        SolidFillEllipse(o1, erx, ery, m, Stroke.Fade(s.Color, 0.11f));
        // 近侧（下半弧）实线、远侧（上半弧）虚线，和球赤道同一口径
        SolidEllipseArc(o1, erx, ery, 0f, 0.5f, m, Stroke.Fade(s.Color, 0.72f),
            MathF.Max(1f, s.Width * 0.60f), dashed: false, fill: false);
        SolidEllipseArc(o1, erx, ery, 0.5f, 1f, m, Stroke.Fade(s.Color, 0.56f), lw,
            dashed: true, fill: false);

        var p = new Vector2(o1.X + erx, o1.Y);        // 截面圆周最右点；OP 同时等于球半径 R
        SolidSegment(o, o1, m, Stroke.Fade(s.Color, 0.58f), lw, dashed: true, 6f * ui, 4f * ui);
        SolidSegment(o1, p, m, fade, lw, dashed: false, 0f, 0f);
        SolidSegment(o, p, m, Stroke.Fade(s.Color, 0.78f), lw, dashed: false, 0f, 0f);
        SolidRightAngle(o1, new Vector2(0f, 1f), new Vector2(1f, 0f), 8f * ui, m, fade, lw);

        SolidKeyDot(o, m, keyCol, ui);
        SolidKeyDot(o1, m, keyCol, ui);

        var labelCol = Stroke.Fade(s.Color, 0.86f);
        SolidLabelAt("O", o, m, -13f * ui, 11f * ui, labelCol, ui);
        SolidLabelAt("O₁", o1, m, -20f * ui, 2f * ui, labelCol, ui);
        SolidLabelAt("d", (o + o1) * 0.5f, m, -12f * ui, 0f, labelCol, ui);
        SolidLabelAt("r", (o1 + p) * 0.5f, m, 0f, -11f * ui, labelCol, ui);
        SolidLabelAt("R", (o + p) * 0.5f, m, 12f * ui, -12f * ui, labelCol, ui);
        _ = d;
    }

    // =====================================================================
    //  特殊点画笔（白底高对比核心点 / 白心描边空心圆点）
    // =====================================================================

    /// <summary>核心关键点的高对比填充色：浅色笔迹压白底时退回深蓝灰，避免白点融进白环。</summary>
    private static Color4 HighContrastDotColor(Color4 c)
    {
        float lum = 0.299f * c.R + 0.587f * c.G + 0.114f * c.B;
        return lum > 0.72f ? new Color4(0.10f, 0.13f, 0.20f, 1f)
                           : new Color4(c.R, c.G, c.B, 1f);
    }

    /// <summary>核心关键点：白底外环（约 1.4·ui）+ 实心高对比圆点（半径约 3.2·ui）。</summary>
    private void SolidKeyDot(Vector2 local, in Matrix3x2 m, Color4 fill, float ui)
    {
        var p = Vector2.Transform(local, m);
        float r = 3.2f * ui;
        float ring = 1.4f * ui;
        _scratch.Color = SolidKeyHalo;
        _ctx.FillEllipse(new Ellipse(p, r + ring, r + ring), _scratch);
        _scratch.Color = fill;
        _ctx.FillEllipse(new Ellipse(p, r, r), _scratch);
    }

    /// <summary>棱中点标记：白心描边的空心圆点（半径约 2.8·ui，白底遮背后棱线，对象色描边约 1.5·ui）。</summary>
    private void SolidHollowDot(Vector2 local, in Matrix3x2 m, Color4 strokeCol, float ui)
    {
        var p = Vector2.Transform(local, m);
        float r = 2.8f * ui;
        _scratch.Color = SolidHollowWhite;
        _ctx.FillEllipse(new Ellipse(p, r, r), _scratch);
        _scratch.Color = new Color4(strokeCol.R, strokeCol.G, strokeCol.B, 0.96f);
        _ctx.DrawEllipse(new Ellipse(p, r, r), _scratch, 1.5f * ui);
    }

    // =====================================================================
    //  共用画笔（全在画布坐标里画；变换 m 把局部点映射到画布坐标）
    // =====================================================================

    private void SolidSegment(Vector2 aLocal, Vector2 bLocal, in Matrix3x2 m, Color4 col,
                              float width, bool dashed, float dash, float gap)
    {
        var a = Vector2.Transform(aLocal, m);
        var b = Vector2.Transform(bLocal, m);
        if (dashed) DrawDashedCanvasLine(a, b, col, width, dash, gap);
        else
        {
            _scratch.Color = col;
            _ctx.DrawLine(a, b, _scratch, width);
        }
    }

    private void SolidPolyline(IReadOnlyList<Vector2> localPts, bool closed, in Matrix3x2 m,
                               Color4 col, float width, bool dashed)
    {
        if (localPts == null || localPts.Count < 2) return;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(Vector2.Transform(localPts[0], m), FigureBegin.Hollow);
            for (int i = 1; i < localPts.Count; i++) sink.AddLine(Vector2.Transform(localPts[i], m));
            sink.EndFigure(closed ? FigureEnd.Closed : FigureEnd.Open);
            sink.Close();
        }
        _ctx.DrawGeometry(geo, Brush(col), width,
            Gfx.StyleFor(dashed ? StrokeDash.Dashed : StrokeDash.Solid));
    }

    private void SolidFillPolygon(IReadOnlyList<Vector2> localPts, in Matrix3x2 m, Color4 col)
    {
        if (localPts == null || localPts.Count < 3) return;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(Vector2.Transform(localPts[0], m), FigureBegin.Filled);
            for (int i = 1; i < localPts.Count; i++) sink.AddLine(Vector2.Transform(localPts[i], m));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        _ctx.FillGeometry(geo, Brush(col));
    }

    private void SolidEllipseArc(Vector2 cLocal, float rx, float ry, float u0, float u1,
                                 in Matrix3x2 m, Color4 col, float width, bool dashed, bool fill)
    {
        var mat = m;
        float span = MathF.Abs(u1 - u0);
        int n = Math.Clamp((int)MathF.Ceiling(span * 56f), 8, 72);
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            Vector2 P(float u)
            {
                float a = u * MathF.Tau;
                return Vector2.Transform(new Vector2(cLocal.X + rx * MathF.Cos(a),
                                                     cLocal.Y + ry * MathF.Sin(a)), mat);
            }
            sink.BeginFigure(P(u0), fill ? FigureBegin.Filled : FigureBegin.Hollow);
            for (int i = 1; i <= n; i++) sink.AddLine(P(u0 + (u1 - u0) * (i / (float)n)));
            sink.EndFigure(fill ? FigureEnd.Closed : FigureEnd.Open);
            sink.Close();
        }
        if (fill) _ctx.FillGeometry(geo, Brush(col));
        else
            _ctx.DrawGeometry(geo, Brush(col), width,
                Gfx.StyleFor(dashed ? StrokeDash.Dashed : StrokeDash.Solid));
    }

    private void SolidFillEllipse(Vector2 cLocal, float rx, float ry, in Matrix3x2 m, Color4 col)
        => SolidEllipseArc(cLocal, rx, ry, 0f, 1f, m, col, 1f, dashed: false, fill: true);

    private void SolidRightAngle(Vector2 cornerLocal, Vector2 dir1Local, Vector2 dir2Local,
                                 float lenLocal, in Matrix3x2 m, Color4 col, float width)
    {
        var q0 = cornerLocal;
        var q1 = cornerLocal + dir1Local * lenLocal;
        var q2 = cornerLocal + (dir1Local + dir2Local) * lenLocal;
        var q3 = cornerLocal + dir2Local * lenLocal;
        var a = Vector2.Transform(q0, m);
        var b = Vector2.Transform(q1, m);
        var c = Vector2.Transform(q2, m);
        var d = Vector2.Transform(q3, m);
        _scratch.Color = col;
        _ctx.DrawLine(a, b, _scratch, width);
        _ctx.DrawLine(b, c, _scratch, width);
        _ctx.DrawLine(c, d, _scratch, width);
    }

    private void SolidLabelAt(string text, Vector2 local, in Matrix3x2 m,
                              float dxCanvas, float dyCanvas, Color4 col, float ui, bool backing = false)
        => SolidLabelAtCanvas(Vector2.Transform(local, m), text, dxCanvas, dyCanvas, col, ui, backing);

    /// <summary>
    /// 画布坐标里的标签（中线对齐）。<paramref name="backing"/> = true 时垫一层极轻白底胶囊（α = 0.86），
    /// 供压在曲线 / 坐标轴上的字母标签（圆锥曲线焦点弦 A/B/M/O、顶点字母）保持清晰可读。
    /// <paramref name="fontLogical"/> / <paramref name="bold"/> 供顶点字母加粗大一号，默认保持既有 11 * ui 常规字重。
    /// </summary>
    private void SolidLabelAtCanvas(Vector2 canvasPos, string text, float dxCanvas, float dyCanvas,
                                    Color4 col, float ui, bool backing = false,
                                    float fontLogical = 11f, bool bold = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        var p = canvasPos + new Vector2(dxCanvas, dyCanvas);
        float scale = fontLogical / 11f;
        int fontPx = Math.Max(8, (int)MathF.Round(fontLogical * ui));
        var fmt = AiTextFormat(fontPx, bold, true);
        float w = MathF.Max(10f * ui, (text.Length * 8f + 7f) * ui) * scale;
        float h = 16f * ui * scale;
        if (backing)
        {
            float padX = 2.5f * ui * scale, padY = 1.5f * ui * scale;
            float radius = h * 0.5f + padY;
            var pill = new RoundedRectangle(
                new Vortice.RawRectF(p.X - w * 0.5f - padX, p.Y - h * 0.5f - padY,
                                     p.X + w * 0.5f + padX, p.Y + h * 0.5f + padY),
                radius, radius);
            _ctx.FillRoundedRectangle(pill, Brush(new Color4(1f, 1f, 1f, 0.86f)));
        }
        _ctx.DrawText(text, fmt, new Rect(p.X - w * 0.5f, p.Y - h * 0.5f, w, h), Brush(col));
    }
}
