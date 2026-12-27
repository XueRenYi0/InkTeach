// [职责] 统一上下文面板数学区的自绘图标（坐标系 / 渐近线 / 焦点三角形 / 焦点 / 准线 / 方向箭头）：只用 D2D 线段、圆与折线，不依赖字体与 SVG。
// [测试] --conicpanelshow 截图人工核对（Geometry 自检在 --unittest ConicProperties 的 PanelLayout 组只测几何，不测像素）

using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkEngine;

internal static class ConicGlyphs
{
    /// <summary>
    /// 画一枚"辅助显示开关"的图标。<paramref name="size"/> = 图标方框边长（已乘 dpi），
    /// <paramref name="sw"/> = 线宽。全部在 (cx,cy) 为中心的方框内构图，半边长 h = size/2。
    /// </summary>
    public static void DrawToggle(ID2D1DeviceContext ctx, ContextItemId id, float cx, float cy,
                                   float size, float sw, ID2D1SolidColorBrush brush)
    {
        float h = size * 0.5f;
        switch (id)
        {
            case ContextItemId.Axes: DrawAxes(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.Asymptote: DrawAsymptote(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.FocusTriangle: DrawFocusTriangle(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.Focus: DrawFocus(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.Directrix: DrawDirectrix(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.Definition: DrawDefinition(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.FuncInterval: DrawInterval(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.TrigKeyPoints: DrawTrigKeyPoints(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.CoordGrid: DrawGrid(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.CoordTicks:
            case ContextItemId.NumberTicks: DrawTicks(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.NumberInterval: DrawNumberInterval(ctx, cx, cy, h, sw, brush); break;
            // ---- 立体几何辅助图标（2026-12-25 P1 阶段 1）：线段 / 圆弧自绘，无字体依赖 ----
            case ContextItemId.SolidHeight: DrawSolidHeight(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidBaseDiag: DrawSolidBaseDiag(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidCircumsphere: DrawCircumsphere(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidBodyDiagonal: DrawSolidBodyDiagonal(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidFaceDiagonal: DrawSolidFaceDiagonal(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidEdgeMidpoints: DrawSolidEdgeMidpoints(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidAxialSection: DrawSolidAxialSection(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidSectionCircle: DrawSolidSectionCircle(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidLateralNet: DrawSolidLateralNet(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidCuboidRegularize: DrawCuboidCube(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidTriPresetRegular: DrawTriRegular(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidTriPresetLateralPerp: DrawTriLateralPerp(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidTriPresetWallCorner: DrawTriWallCorner(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SolidTriPresetSidePerp: DrawTriSidePerp(ctx, cx, cy, h, sw, brush); break;
            // ---- 空间直角坐标系图标（2026-12-25 P1 阶段 2）----
            case ContextItemId.SpaceLabels: DrawSpaceLabels(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SpaceXoyPlane: DrawSpaceXoyPlane(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SpaceNegAxes: DrawSpaceNegAxes(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SpaceUnitTicks: DrawSpaceUnitTicks(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SpaceStandard135: DrawSpaceStandard135(ctx, cx, cy, h, sw, brush); break;
            // ---- 平面几何 2.0 图标（2026-12-26 P2 阶段 1）：三角形 / 圆，线段与圆弧自绘 ----
            case ContextItemId.TriangleAltitude: DrawTriangleAltitude(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.TriangleCircumcircle: DrawTriangleCircumcircle(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.TriangleMedian: DrawTriangleMedian(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.TriangleBisector: DrawTriangleBisector(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.TriangleIncircle: DrawTriangleIncircle(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.TriangleAnnotate: DrawTriangleAnnotate(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.TriangleRegRight: DrawTriangleRegRight(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.TriangleRegIsosceles: DrawTriangleRegIsosceles(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.TriangleRegEquilateral: DrawTriangleRegEquilateral(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.CircleCenterDiameter: DrawCircleCenterDiameter(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.CircleTangent: DrawCircleTangent(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.CircleChord: DrawCircleChord(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.CircleInscribedAngle: DrawCircleInscribedAngle(ctx, cx, cy, h, sw, brush); break;
            // ---- P2 阶段 2 图标（2026-12-26）：单位圆三角函数线与正态分布曲线，纯线段 / 圆自绘 ----
            case ContextItemId.UnitTrigLines: DrawUnitTrigLines(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.UnitUseRadian: DrawUnitUseRadian(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.UnitSpecialAngles: DrawUnitSpecialAngles(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.UnitQuadrantSigns: DrawUnitQuadrantSigns(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.UnitCoordLabel: DrawUnitCoordLabel(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.NormalSigma3: DrawNormalSigma3(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.NormalAxis: DrawNormalAxis(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.NormalInterval: DrawNormalInterval(ctx, cx, cy, h, sw, brush); break;
            // ---- P2 阶段 3 图标（2026-12-26）：圆锥曲线焦点弦（过焦点弦 AB + 中点 M） ----
            case ContextItemId.ConicFocalChord: DrawConicFocalChord(ctx, cx, cy, h, sw, brush); break;
            // ---- 收官增强 1：顶点字母 / 设为默认样式（书签丝带）----
            case ContextItemId.VertexLabels: DrawVertexLabelsGlyph(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.SaveAsDefault: DrawSaveDefaultGlyph(ctx, cx, cy, h, sw, brush); break;
            // ---- 收官增强 2：编辑公式（曲线 + 铅笔）----
            case ContextItemId.FuncEditExpr: DrawFuncEditExprGlyph(ctx, cx, cy, h, sw, brush); break;
            case ContextItemId.FuncTransform: DrawFuncTransformGlyph(ctx, cx, cy, h, sw, brush); break;
        }
    }

    private static void DrawFuncTransformGlyph(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                               float sw, ID2D1SolidColorBrush brush)
    {
        float y1 = cy - h * 0.32f, y2 = cy + h * 0.32f;
        ctx.DrawLine(new Vector2(cx - h * 0.85f, y1), new Vector2(cx + h * 0.62f, y1), brush, sw * 0.8f);
        ArrowHead(ctx, new Vector2(cx + h * 0.85f, y1), new Vector2(-1f, 0f), h * 0.34f, sw * 0.8f, brush);
        ctx.DrawLine(new Vector2(cx + h * 0.85f, y2), new Vector2(cx - h * 0.62f, y2), brush, sw * 0.8f);
        ArrowHead(ctx, new Vector2(cx - h * 0.85f, y2), new Vector2(1f, 0f), h * 0.34f, sw * 0.8f, brush);
    }

    private static void DrawFuncEditExprGlyph(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                              float sw, ID2D1SolidColorBrush brush)
    {
        // 左上一条温和的函数曲线，右下斜放一支极简铅笔。
        var p0 = new Vector2(cx - h * 0.86f, cy + h * 0.10f);
        var p1 = new Vector2(cx - h * 0.46f, cy - h * 0.28f);
        var p2 = new Vector2(cx - h * 0.08f, cy - h * 0.42f);
        var p3 = new Vector2(cx + h * 0.36f, cy - h * 0.76f);
        ctx.DrawLine(p0, p1, brush, sw * 0.82f);
        ctx.DrawLine(p1, p2, brush, sw * 0.82f);
        ctx.DrawLine(p2, p3, brush, sw * 0.82f);
        // 铅笔：从中心斜向右下，双线笔杆 + 笔尖。
        var dir = Vector2.Normalize(new Vector2(1f, 1f));
        var perp = new Vector2(-dir.Y, dir.X);
        var tail = new Vector2(cx + h * 0.02f, cy + h * 0.16f);
        var tip = new Vector2(cx + h * 0.72f, cy + h * 0.86f);
        float halfW = h * 0.15f;
        var t0 = tail + perp * halfW;
        var t1 = tail - perp * halfW;
        var bodyEnd = tip - dir * (h * 0.28f);
        var e0 = bodyEnd + perp * halfW;
        var e1 = bodyEnd - perp * halfW;
        ctx.DrawLine(t0, e0, brush, sw * 0.9f);
        ctx.DrawLine(t1, e1, brush, sw * 0.9f);
        ctx.DrawLine(t0, t1, brush, sw * 0.9f);
        ctx.DrawLine(e0, tip, brush, sw * 0.9f);
        ctx.DrawLine(e1, tip, brush, sw * 0.9f);
        ctx.DrawLine(e0, e1, brush, sw * 0.72f);
    }

    private static void DrawVertexLabelsGlyph(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                              float sw, ID2D1SolidColorBrush brush)
    {
        var a = new Vector2(cx, cy - h * 0.78f);
        var b = new Vector2(cx - h * 0.82f, cy + h * 0.62f);
        var c = new Vector2(cx + h * 0.82f, cy + h * 0.62f);
        ctx.DrawLine(a, b, brush, sw * 0.82f);
        ctx.DrawLine(b, c, brush, sw * 0.82f);
        ctx.DrawLine(c, a, brush, sw * 0.82f);
        float r = h * 0.14f;
        ctx.FillEllipse(new Ellipse(a, r, r), brush);
        ctx.FillEllipse(new Ellipse(b, r, r), brush);
        ctx.FillEllipse(new Ellipse(c, r, r), brush);
    }

    private static void DrawSaveDefaultGlyph(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                              float sw, ID2D1SolidColorBrush brush)
    {
        // 书签丝带：保存当前开关组合为默认样式。
        float l = cx - h * 0.42f, r = cx + h * 0.42f;
        float top = cy - h * 0.84f, bot = cy + h * 0.84f, notch = cy + h * 0.46f;
        ctx.DrawLine(new Vector2(l, top), new Vector2(r, top), brush, sw * 0.9f);
        ctx.DrawLine(new Vector2(r, top), new Vector2(r, bot), brush, sw * 0.9f);
        ctx.DrawLine(new Vector2(r, bot), new Vector2(cx, notch), brush, sw * 0.9f);
        ctx.DrawLine(new Vector2(cx, notch), new Vector2(l, bot), brush, sw * 0.9f);
        ctx.DrawLine(new Vector2(l, bot), new Vector2(l, top), brush, sw * 0.9f);
    }

    /// <summary>立体辅助图标：高线（顶心垂线虚线 ＋ 底面水平线 ＋ 直角小方框 ＋ 垂足点）。</summary>
    private static void DrawSolidHeight(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float baseY = cy + h * 0.58f;
        ctx.DrawLine(new Vector2(cx - h * 0.88f, baseY), new Vector2(cx + h * 0.88f, baseY), brush, sw * 0.9f);
        DashLine(ctx, new Vector2(cx, cy - h * 0.86f), new Vector2(cx, baseY), brush, sw, 3);
        float q = h * 0.30f;
        ctx.DrawLine(new Vector2(cx, baseY), new Vector2(cx + q, baseY), brush, sw * 0.8f);
        ctx.DrawLine(new Vector2(cx + q, baseY), new Vector2(cx + q, baseY - q), brush, sw * 0.8f);
        ctx.DrawLine(new Vector2(cx + q, baseY - q), new Vector2(cx, baseY - q), brush, sw * 0.8f);
        float r = h * 0.15f;
        ctx.FillEllipse(new Ellipse(new Vector2(cx, baseY), r, r), brush);
    }

    /// <summary>立体辅助图标：底面中心 / 对角线（平行四边形底面轮廓 ＋ 两条虚线对角线 ＋ 底心点）。</summary>
    private static void DrawSolidBaseDiag(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var a = new Vector2(cx - h * 0.86f, cy + h * 0.48f);
        var b = new Vector2(cx + h * 0.50f, cy + h * 0.48f);
        var c = new Vector2(cx + h * 0.86f, cy - h * 0.42f);
        var d = new Vector2(cx - h * 0.50f, cy - h * 0.42f);
        ctx.DrawLine(a, b, brush, sw * 0.85f);
        ctx.DrawLine(b, c, brush, sw * 0.85f);
        ctx.DrawLine(c, d, brush, sw * 0.85f);
        ctx.DrawLine(d, a, brush, sw * 0.85f);
        DashLine(ctx, a, c, brush, sw * 0.78f, 3);
        DashLine(ctx, b, d, brush, sw * 0.78f, 3);
        float r = h * 0.14f;
        ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), r, r), brush);
    }

    /// <summary>立体辅助图标：外接球（虚线圆轮廓 ＋ 球心实心点）。</summary>
    private static void DrawCircumsphere(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        DashedCircle(ctx, cx, cy, h * 0.80f, sw * 0.85f, brush, 12);
        float r = h * 0.16f;
        ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), r, r), brush);
    }

    /// <summary>立体辅助图标：长方体体对角线（线框立方体 ＋ 一条虚线体对角线 ＋ 体心点）。</summary>
    private static void DrawSolidBodyDiagonal(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float x0 = cx - h * 0.72f, y0 = cy - h * 0.40f, s = h * 0.88f, d = h * 0.34f;
        var f0 = new Vector2(x0, y0);
        var f1 = new Vector2(x0 + s, y0);
        var f2 = new Vector2(x0 + s, y0 + s);
        var f3 = new Vector2(x0, y0 + s);
        var b0 = new Vector2(x0 + d, y0 - d);
        var b1 = new Vector2(x0 + s + d, y0 - d);
        var b2 = new Vector2(x0 + s + d, y0 + s - d);
        ctx.DrawLine(f0, f1, brush, sw * 0.8f);
        ctx.DrawLine(f1, f2, brush, sw * 0.8f);
        ctx.DrawLine(f2, f3, brush, sw * 0.8f);
        ctx.DrawLine(f3, f0, brush, sw * 0.8f);
        ctx.DrawLine(b0, b1, brush, sw * 0.8f);
        ctx.DrawLine(b1, b2, brush, sw * 0.8f);
        ctx.DrawLine(f0, b0, brush, sw * 0.8f);
        ctx.DrawLine(f1, b1, brush, sw * 0.8f);
        ctx.DrawLine(f2, b2, brush, sw * 0.8f);
        DashLine(ctx, f0, b2, brush, sw * 0.82f, 3);
        float r = h * 0.12f;
        ctx.FillEllipse(new Ellipse((f0 + b2) * 0.5f, r, r), brush);
    }

    /// <summary>立体辅助图标：长方体面对角线（线框立方体 ＋ 底面一条虚线面对角线）。</summary>
    private static void DrawSolidFaceDiagonal(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float x0 = cx - h * 0.72f, y0 = cy - h * 0.40f, s = h * 0.88f, d = h * 0.34f;
        var f0 = new Vector2(x0, y0);
        var f1 = new Vector2(x0 + s, y0);
        var f2 = new Vector2(x0 + s, y0 + s);
        var f3 = new Vector2(x0, y0 + s);
        var b0 = new Vector2(x0 + d, y0 - d);
        var b1 = new Vector2(x0 + s + d, y0 - d);
        var b2 = new Vector2(x0 + s + d, y0 + s - d);
        ctx.DrawLine(f0, f1, brush, sw * 0.8f);
        ctx.DrawLine(f1, f2, brush, sw * 0.8f);
        ctx.DrawLine(f2, f3, brush, sw * 0.8f);
        ctx.DrawLine(f3, f0, brush, sw * 0.8f);
        ctx.DrawLine(b0, b1, brush, sw * 0.8f);
        ctx.DrawLine(b1, b2, brush, sw * 0.8f);
        ctx.DrawLine(f0, b0, brush, sw * 0.8f);
        ctx.DrawLine(f2, b2, brush, sw * 0.8f);
        DashLine(ctx, f3, b2, brush, sw * 0.82f, 3);
    }

    /// <summary>立体辅助图标：棱中点标记（线框立方体 ＋ 棱中点小圆点）。</summary>
    private static void DrawSolidEdgeMidpoints(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float x0 = cx - h * 0.72f, y0 = cy - h * 0.40f, s = h * 0.88f, d = h * 0.34f;
        var f0 = new Vector2(x0, y0);
        var f1 = new Vector2(x0 + s, y0);
        var f2 = new Vector2(x0 + s, y0 + s);
        var f3 = new Vector2(x0, y0 + s);
        var b0 = new Vector2(x0 + d, y0 - d);
        var b1 = new Vector2(x0 + s + d, y0 - d);
        var b2 = new Vector2(x0 + s + d, y0 + s - d);
        var b3 = new Vector2(x0 + d, y0 + s - d);
        ctx.DrawLine(f0, f1, brush, sw * 0.78f);
        ctx.DrawLine(f1, f2, brush, sw * 0.78f);
        ctx.DrawLine(f2, f3, brush, sw * 0.78f);
        ctx.DrawLine(f3, f0, brush, sw * 0.78f);
        ctx.DrawLine(b0, b1, brush, sw * 0.78f);
        ctx.DrawLine(b1, b2, brush, sw * 0.78f);
        ctx.DrawLine(b2, b3, brush, sw * 0.78f);
        ctx.DrawLine(b3, b0, brush, sw * 0.78f);
        ctx.DrawLine(f0, b0, brush, sw * 0.78f);
        ctx.DrawLine(f1, b1, brush, sw * 0.78f);
        ctx.DrawLine(f2, b2, brush, sw * 0.78f);
        ctx.DrawLine(f3, b3, brush, sw * 0.78f);
        float r = h * 0.11f;
        var mids = new[]
        {
            (f0 + f1) * 0.5f, (f1 + f2) * 0.5f, (f2 + f3) * 0.5f, (f3 + f0) * 0.5f,
            (b0 + b1) * 0.5f, (b1 + b2) * 0.5f, (b2 + b3) * 0.5f, (b3 + b0) * 0.5f,
            (f0 + b0) * 0.5f, (f1 + b1) * 0.5f, (f2 + b2) * 0.5f, (f3 + b3) * 0.5f,
        };
        foreach (var m in mids) ctx.FillEllipse(new Ellipse(m, r, r), brush);
    }

    /// <summary>立体辅助图标：轴截面（矩形截面轮廓 ＋ 中心虚线轴）。</summary>
    private static void DrawSolidAxialSection(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float x0 = cx - h * 0.58f, x1 = cx + h * 0.58f, y0 = cy - h * 0.72f, y1 = cy + h * 0.72f;
        var a = new Vector2(x0, y0);
        var b = new Vector2(x1, y0);
        var c = new Vector2(x1, y1);
        var d = new Vector2(x0, y1);
        ctx.DrawLine(a, b, brush, sw);
        ctx.DrawLine(b, c, brush, sw);
        ctx.DrawLine(c, d, brush, sw);
        ctx.DrawLine(d, a, brush, sw);
        DashLine(ctx, new Vector2(cx, y0), new Vector2(cx, y1), brush, sw * 0.82f, 3);
        float r = h * 0.12f;
        ctx.FillEllipse(new Ellipse(new Vector2(cx, (y0 + y1) * 0.5f), r, r), brush);
    }

    /// <summary>立体辅助图标：球截面圆（外球轮廓 ＋ 上半部小截面椭圆 ＋ O→O₁ 垂线 / 半径线）。</summary>
    private static void DrawSolidSectionCircle(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float R = h * 0.84f;
        ctx.DrawEllipse(new Ellipse(new Vector2(cx, cy), R, R), brush, sw * 0.85f);
        float o1y = cy - h * 0.30f;
        float rx = h * 0.62f, ry = h * 0.20f;
        ctx.DrawEllipse(new Ellipse(new Vector2(cx, o1y), rx, ry), brush, sw * 0.8f);
        DashLine(ctx, new Vector2(cx, cy), new Vector2(cx, o1y), brush, sw * 0.8f, 2);
        ctx.DrawLine(new Vector2(cx, o1y), new Vector2(cx + rx, o1y), brush, sw * 0.8f);
        ctx.DrawLine(new Vector2(cx, cy), new Vector2(cx + rx, o1y), brush, sw * 0.75f);
        float r = h * 0.12f;
        ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), r, r), brush);
        ctx.FillEllipse(new Ellipse(new Vector2(cx, o1y), r, r), brush);
    }

    /// <summary>立体辅助图标：侧面展开图（顶点在上、开口朝下的扇形扇环：外弧 + 内弧 + 两条母线边）。</summary>
    private static void DrawSolidLateralNet(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float apexY = cy - h * 0.82f;
        float outer = h * 1.10f;
        float inner = h * 0.46f;
        float half = 0.72f;
        float a0 = MathF.PI * 0.5f - half;
        float a1 = MathF.PI * 0.5f + half;
        var o0 = new Vector2(cx + outer * MathF.Cos(a0), apexY + outer * MathF.Sin(a0));
        var o1 = new Vector2(cx + outer * MathF.Cos(a1), apexY + outer * MathF.Sin(a1));
        var i0 = new Vector2(cx + inner * MathF.Cos(a0), apexY + inner * MathF.Sin(a0));
        var i1 = new Vector2(cx + inner * MathF.Cos(a1), apexY + inner * MathF.Sin(a1));
        ctx.DrawLine(o0, i0, brush, sw * 0.85f);
        ctx.DrawLine(o1, i1, brush, sw * 0.85f);
        const int seg = 10;
        var prevOut = o0;
        var prevIn = i0;
        for (int i = 1; i <= seg; i++)
        {
            float a = a0 + (a1 - a0) * i / seg;
            var po = new Vector2(cx + outer * MathF.Cos(a), apexY + outer * MathF.Sin(a));
            var pi = new Vector2(cx + inner * MathF.Cos(a), apexY + inner * MathF.Sin(a));
            ctx.DrawLine(prevOut, po, brush, sw * 0.85f);
            ctx.DrawLine(prevIn, pi, brush, sw * 0.85f);
            prevOut = po;
            prevIn = pi;
        }
    }

    /// <summary>动作图标：正方体规整（标准斜二测小正方体线框）。</summary>
    private static void DrawCuboidCube(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float x0 = cx - h * 0.70f, y0 = cy - h * 0.48f, s = h * 0.84f, d = h * 0.32f;
        var f0 = new Vector2(x0, y0);
        var f1 = new Vector2(x0 + s, y0);
        var f2 = new Vector2(x0 + s, y0 + s);
        var f3 = new Vector2(x0, y0 + s);
        var b0 = new Vector2(x0 + d, y0 - d);
        var b1 = new Vector2(x0 + s + d, y0 - d);
        var b2 = new Vector2(x0 + s + d, y0 + s - d);
        ctx.DrawLine(f0, f1, brush, sw);
        ctx.DrawLine(f1, f2, brush, sw);
        ctx.DrawLine(f2, f3, brush, sw);
        ctx.DrawLine(f3, f0, brush, sw);
        ctx.DrawLine(b0, b1, brush, sw);
        ctx.DrawLine(b1, b2, brush, sw);
        ctx.DrawLine(f0, b0, brush, sw);
        ctx.DrawLine(f1, b1, brush, sw);
        ctx.DrawLine(f2, b2, brush, sw);
        DashLine(ctx, f3, new Vector2(x0 + d, y0 + s - d), brush, sw * 0.8f, 2);
        DashLine(ctx, new Vector2(x0 + d, y0 - d), new Vector2(x0 + d, y0 + s - d), brush, sw * 0.8f, 2);
    }

    /// <summary>空间坐标系轴标图标：三根短轴 + 极简 x / y / z 线段字形。</summary>
    /// <summary>正三棱锥图标：等边三角形底面 + 顶点在底心正上方。</summary>
    private static void DrawTriRegular(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float by = cy + h * 0.55f;
        var a = new Vector2(cx - h * 0.85f, by);
        var b = new Vector2(cx + h * 0.85f, by);
        var c = new Vector2(cx + h * 0.15f, cy + h * 0.10f);
        var p = new Vector2(cx, cy - h * 0.88f);
        ctx.DrawLine(a, b, brush, sw * 0.85f);
        ctx.DrawLine(b, c, brush, sw * 0.85f);
        ctx.DrawLine(c, a, brush, sw * 0.85f);
        ctx.DrawLine(a, p, brush, sw * 0.85f);
        ctx.DrawLine(b, p, brush, sw * 0.85f);
        ctx.DrawLine(c, p, brush, sw * 0.85f);
    }

    /// <summary>侧棱垂底图标：斜二测底面 + 左侧竖直侧棱 PA。</summary>
    private static void DrawTriLateralPerp(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var a = new Vector2(cx - h * 0.72f, cy + h * 0.25f);
        var b = new Vector2(cx + h * 0.25f, cy + h * 0.78f);
        var c = new Vector2(cx + h * 0.80f, cy + h * 0.18f);
        var p = new Vector2(a.X, cy - h * 0.88f);
        ctx.DrawLine(a, b, brush, sw * 0.85f);
        ctx.DrawLine(b, c, brush, sw * 0.85f);
        ctx.DrawLine(c, a, brush, sw * 0.85f);
        ctx.DrawLine(a, p, brush, sw);
        ctx.DrawLine(p, c, brush, sw * 0.85f);
        ctx.DrawLine(p, b, brush, sw * 0.85f);
    }

    /// <summary>墙角三棱锥图标：墙角三条两两垂直棱 + 三角外框。</summary>
    private static void DrawTriWallCorner(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var o = new Vector2(cx - h * 0.32f, cy + h * 0.18f);
        var a = new Vector2(cx - h * 0.82f, cy + h * 0.68f);
        var b = new Vector2(cx + h * 0.82f, cy + h * 0.18f);
        var c = new Vector2(cx - h * 0.32f, cy - h * 0.86f);
        ctx.DrawLine(o, a, brush, sw * 0.85f);
        ctx.DrawLine(o, b, brush, sw * 0.85f);
        ctx.DrawLine(o, c, brush, sw * 0.85f);
        ctx.DrawLine(a, b, brush, sw * 0.85f);
        ctx.DrawLine(b, c, brush, sw * 0.85f);
        ctx.DrawLine(c, a, brush, sw * 0.85f);
    }

    /// <summary>侧面垂底图标：底边水平、顶点在后边中点正上方。</summary>
    private static void DrawTriSidePerp(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var bl = new Vector2(cx - h * 0.80f, cy + h * 0.22f);
        var br = new Vector2(cx + h * 0.80f, cy + h * 0.22f);
        var a = new Vector2(cx - h * 0.08f, cy + h * 0.78f);
        var p = new Vector2(cx, cy - h * 0.88f);
        ctx.DrawLine(bl, br, brush, sw * 0.85f);
        ctx.DrawLine(br, a, brush, sw * 0.85f);
        ctx.DrawLine(a, bl, brush, sw * 0.85f);
        ctx.DrawLine(p, bl, brush, sw * 0.85f);
        ctx.DrawLine(p, br, brush, sw * 0.85f);
        ctx.DrawLine(p, a, brush, sw * 0.85f);
    }

    private static void DrawSpaceLabels(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var o = new Vector2(cx - h * 0.12f, cy + h * 0.20f);
        var xEnd = new Vector2(cx - h * 0.62f, cy + h * 0.70f);
        var yEnd = new Vector2(cx + h * 0.46f, cy + h * 0.20f);
        var zEnd = new Vector2(cx - h * 0.12f, cy - h * 0.50f);
        ctx.DrawLine(o, xEnd, brush, sw * 0.9f);
        ctx.DrawLine(o, yEnd, brush, sw * 0.9f);
        ctx.DrawLine(o, zEnd, brush, sw * 0.9f);
        ArrowHead(ctx, xEnd, new Vector2(-1f, 1f), h * 0.24f, sw * 0.85f, brush);
        ArrowHead(ctx, yEnd, new Vector2(-1f, 0f), h * 0.24f, sw * 0.85f, brush);
        ArrowHead(ctx, zEnd, new Vector2(0f, 1f), h * 0.24f, sw * 0.85f, brush);
        // 轴端外侧极简字母点示（x 左 / y 右 / z 上）：小线段，不依赖字体。
        DrawMiniLetterX(ctx, new Vector2(cx - h * 0.84f, cy + h * 0.22f), h * 0.24f, sw * 0.8f, brush);
        DrawMiniLetterY(ctx, new Vector2(cx + h * 0.80f, cy + h * 0.20f), h * 0.24f, sw * 0.8f, brush);
        DrawMiniLetterZ(ctx, new Vector2(cx - h * 0.12f, cy - h * 0.82f), h * 0.24f, sw * 0.8f, brush);
    }

    private static void DrawMiniLetterX(ID2D1DeviceContext ctx, Vector2 c, float r, float sw, ID2D1SolidColorBrush brush)
    {
        ctx.DrawLine(new Vector2(c.X - r, c.Y - r), new Vector2(c.X + r, c.Y + r), brush, sw);
        ctx.DrawLine(new Vector2(c.X + r, c.Y - r), new Vector2(c.X - r, c.Y + r), brush, sw);
    }

    private static void DrawMiniLetterY(ID2D1DeviceContext ctx, Vector2 c, float r, float sw, ID2D1SolidColorBrush brush)
    {
        ctx.DrawLine(new Vector2(c.X - r, c.Y - r), new Vector2(c.X, c.Y), brush, sw);
        ctx.DrawLine(new Vector2(c.X + r, c.Y - r), new Vector2(c.X, c.Y), brush, sw);
        ctx.DrawLine(new Vector2(c.X, c.Y), new Vector2(c.X, c.Y + r), brush, sw);
    }

    private static void DrawMiniLetterZ(ID2D1DeviceContext ctx, Vector2 c, float r, float sw, ID2D1SolidColorBrush brush)
    {
        ctx.DrawLine(new Vector2(c.X - r, c.Y - r), new Vector2(c.X + r, c.Y - r), brush, sw);
        ctx.DrawLine(new Vector2(c.X + r, c.Y - r), new Vector2(c.X - r, c.Y + r), brush, sw);
        ctx.DrawLine(new Vector2(c.X - r, c.Y + r), new Vector2(c.X + r, c.Y + r), brush, sw);
    }

    /// <summary>空间坐标系 xOy 坐标面图标：两条轴边 + 平行四边形 + 稀疏网格线。</summary>
    private static void DrawSpaceXoyPlane(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var o = new Vector2(cx - h * 0.32f, cy + h * 0.46f);
        var xEnd = new Vector2(cx - h * 0.86f, cy + h * 0.86f);
        var yEnd = new Vector2(cx + h * 0.86f, cy + h * 0.46f);
        var diag = xEnd + yEnd - o;
        ctx.DrawLine(o, xEnd, brush, sw * 0.9f);
        ctx.DrawLine(o, yEnd, brush, sw * 0.9f);
        ctx.DrawLine(xEnd, diag, brush, sw * 0.7f);
        ctx.DrawLine(yEnd, diag, brush, sw * 0.7f);
        // 稀疏 3×3 网格的各两条内线。
        var xVec = xEnd - o;
        var yVec = yEnd - o;
        for (int k = 1; k <= 2; k++)
        {
            float t = k / 3f;
            var a = o + xVec * t;
            var b = yEnd + xVec * t;
            ctx.DrawLine(a, b, brush, sw * 0.5f);
            var c = o + yVec * t;
            var d = xEnd + yVec * t;
            ctx.DrawLine(c, d, brush, sw * 0.5f);
        }
    }

    /// <summary>空间坐标系负半轴虚线图标：三根实线正半轴 + 反向淡虚线。</summary>
    private static void DrawSpaceNegAxes(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var o = new Vector2(cx, cy + h * 0.15f);
        var xDir = Vector2.Normalize(new Vector2(-1f, 1f));
        var yDir = new Vector2(1f, 0f);
        var zDir = new Vector2(0f, -1f);
        ctx.DrawLine(o, o + xDir * (h * 0.78f), brush, sw * 0.9f);
        ctx.DrawLine(o, o + yDir * (h * 0.86f), brush, sw * 0.9f);
        ctx.DrawLine(o, o + zDir * (h * 0.92f), brush, sw * 0.9f);
        DashLine(ctx, o, o - xDir * (h * 0.42f), brush, sw * 0.75f, 2);
        DashLine(ctx, o, o - yDir * (h * 0.42f), brush, sw * 0.75f, 2);
        DashLine(ctx, o, o - zDir * (h * 0.42f), brush, sw * 0.75f, 2);
    }

    /// <summary>空间坐标系单位刻度图标：两根正半轴 + 每轴均匀轻巧短刻度。</summary>
    private static void DrawSpaceUnitTicks(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var o = new Vector2(cx - h * 0.80f, cy + h * 0.72f);
        var xEnd = new Vector2(cx + h * 0.86f, cy + h * 0.72f);
        var yEnd = new Vector2(cx - h * 0.80f, cy - h * 0.84f);
        ctx.DrawLine(o, xEnd, brush, sw * 0.9f);
        ctx.DrawLine(o, yEnd, brush, sw * 0.9f);
        for (int k = 1; k <= 3; k++)
        {
            float t = k / 4f;
            float px = o.X + (xEnd.X - o.X) * t;
            float py = o.Y + (yEnd.Y - o.Y) * t;
            ctx.DrawLine(new Vector2(px, o.Y - h * 0.20f), new Vector2(px, o.Y + h * 0.20f), brush, sw * 0.75f);
            ctx.DrawLine(new Vector2(o.X - h * 0.20f, py), new Vector2(o.X + h * 0.20f, py), brush, sw * 0.75f);
        }
    }

    /// <summary>空间坐标系标准斜二测 135° 动作图标：y 右 / z 上 / x 左下 135° 三箭头。</summary>
    private static void DrawSpaceStandard135(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var o = new Vector2(cx + h * 0.06f, cy + h * 0.12f);
        var xEnd = o + Vector2.Normalize(new Vector2(-1f, 1f)) * (h * 0.62f);
        var yEnd = o + new Vector2(h * 0.82f, 0f);
        var zEnd = o + new Vector2(0f, -h * 0.96f);
        ctx.DrawLine(o, xEnd, brush, sw);
        ctx.DrawLine(o, yEnd, brush, sw);
        ctx.DrawLine(o, zEnd, brush, sw);
        ArrowHead(ctx, xEnd, new Vector2(1f, -1f), h * 0.26f, sw * 0.9f, brush);
        ArrowHead(ctx, yEnd, new Vector2(-1f, 0f), h * 0.26f, sw * 0.9f, brush);
        ArrowHead(ctx, zEnd, new Vector2(0f, 1f), h * 0.26f, sw * 0.9f, brush);
    }

    /// <summary>棱数下拉图标：按当前边数画一个正 n 边形（3 三角 / 4 方 / 5 五边 / 6 六边），右下角小 ▾ 由调用方补。</summary>
    public static void DrawSidesGlyph(ID2D1DeviceContext ctx, int sides, float cx, float cy,
                                      float size, float sw, ID2D1SolidColorBrush brush)
    {
        int n = Math.Clamp(sides, Stroke.MinPrismSides, Stroke.MaxPrismSides);
        float h = size * 0.5f;
        float r = h * 0.86f;
        float start = (n % 2 == 0) ? -MathF.PI * 0.5f + MathF.PI / n : -MathF.PI * 0.5f;
        var prev = new Vector2(cx + r * MathF.Cos(start), cy + r * MathF.Sin(start));
        for (int k = 1; k <= n; k++)
        {
            float a = start + k * MathF.Tau / n;
            var p = new Vector2(cx + r * MathF.Cos(a), cy + r * MathF.Sin(a));
            ctx.DrawLine(prev, p, brush, sw);
            prev = p;
        }
    }

    /// <summary>虚线圆（线段自绘）：<paramref name="dashes"/> 段等分，每段画前 62%。</summary>
    private static void DashedCircle(ID2D1DeviceContext ctx, float cx, float cy, float r,
                                     float sw, ID2D1SolidColorBrush brush, int dashes)
    {
        int steps = 4;
        for (int i = 0; i < dashes; i++)
        {
            float a0 = i * MathF.Tau / dashes;
            float a1 = a0 + MathF.Tau / dashes * 0.62f;
            var prev = new Vector2(cx + r * MathF.Cos(a0), cy + r * MathF.Sin(a0));
            for (int s = 1; s <= steps; s++)
            {
                float a = a0 + (a1 - a0) * s / steps;
                var p = new Vector2(cx + r * MathF.Cos(a), cy + r * MathF.Sin(a));
                ctx.DrawLine(prev, p, brush, sw);
                prev = p;
            }
        }
    }

    /// <summary>网格：两横两竖的淡网格（外框留角，一眼区别于坐标系十字）。</summary>
    private static void DrawGrid(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float x0 = cx - h * 0.78f, x1 = cx + h * 0.78f;
        float y0 = cy - h * 0.78f, y1 = cy + h * 0.78f;
        ctx.DrawLine(new Vector2(x0, cy - h * 0.26f), new Vector2(x1, cy - h * 0.26f), brush, sw * 0.85f);
        ctx.DrawLine(new Vector2(x0, cy + h * 0.26f), new Vector2(x1, cy + h * 0.26f), brush, sw * 0.85f);
        ctx.DrawLine(new Vector2(cx - h * 0.26f, y0), new Vector2(cx - h * 0.26f, y1), brush, sw * 0.85f);
        ctx.DrawLine(new Vector2(cx + h * 0.26f, y0), new Vector2(cx + h * 0.26f, y1), brush, sw * 0.85f);
    }

    /// <summary>刻度：一条轴线 + 四根垂直短刻度。</summary>
    private static void DrawTicks(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        ctx.DrawLine(new Vector2(cx - h * 0.92f, cy + h * 0.18f), new Vector2(cx + h * 0.92f, cy + h * 0.18f), brush, sw);
        for (int i = -1; i <= 2; i++)
        {
            float x = cx + i * h * 0.46f;
            float half = i % 2 == 0 ? h * 0.34f : h * 0.24f;
            ctx.DrawLine(new Vector2(x, cy + h * 0.18f - half), new Vector2(x, cy + h * 0.18f + half), brush, sw * 0.85f);
        }
    }

    /// <summary>数轴区间：水平轴 + 上方区间拱线 + 左右两个端点圆圈。</summary>
    private static void DrawNumberInterval(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float yAxis = cy + h * 0.30f;
        float yTop = cy - h * 0.30f;
        float lx = cx - h * 0.62f, rx = cx + h * 0.62f;
        ctx.DrawLine(new Vector2(cx - h * 0.92f, yAxis), new Vector2(cx + h * 0.92f, yAxis), brush, sw);
        ctx.DrawLine(new Vector2(lx, yAxis), new Vector2(lx, yTop), brush, sw * 0.85f);
        ctx.DrawLine(new Vector2(lx, yTop), new Vector2(rx, yTop), brush, sw * 0.85f);
        ctx.DrawLine(new Vector2(rx, yTop), new Vector2(rx, yAxis), brush, sw * 0.85f);
        float r = h * 0.16f;
        ctx.FillEllipse(new Ellipse(new Vector2(lx, yAxis), r, r), brush);
        ctx.DrawEllipse(new Ellipse(new Vector2(rx, yAxis), r, r), brush, sw * 0.85f);
    }

    /// <summary>区间最值：两条竖边界 + 区间内曲线段 + 上下两个实心最值点。</summary>
    private static void DrawInterval(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float lx = cx - h * 0.55f, rx = cx + h * 0.55f;
        DashLine(ctx, new Vector2(lx, cy - h * 0.92f), new Vector2(lx, cy + h * 0.92f), brush, sw * 0.8f, 2);
        DashLine(ctx, new Vector2(rx, cy - h * 0.92f), new Vector2(rx, cy + h * 0.92f), brush, sw * 0.8f, 2);
        var prev = new Vector2(lx, cy + h * 0.35f);
        for (int i = 1; i <= 6; i++)
        {
            float t = i / 6f;
            float x = lx + (rx - lx) * t;
            float y = cy + h * 0.35f - MathF.Sin(t * MathF.PI) * h * 0.95f;
            var p = new Vector2(x, y);
            ctx.DrawLine(prev, p, brush, sw);
            prev = p;
        }
        float r = h * 0.17f;
        ctx.FillEllipse(new Ellipse(new Vector2(cx, cy - h * 0.58f), r, r), brush);
        ctx.FillEllipse(new Ellipse(new Vector2(lx, cy + h * 0.35f), r, r), brush);
    }

    /// <summary>五点标注：一小段波形 + 5 个实心关键点。</summary>
    private static void DrawTrigKeyPoints(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float x0 = cx - h * 0.92f, x1 = cx + h * 0.92f;
        var prev = new Vector2(x0, cy);
        for (int i = 1; i <= 12; i++)
        {
            float t = i / 12f;
            var p = new Vector2(x0 + (x1 - x0) * t, cy - MathF.Sin(t * MathF.Tau) * h * 0.55f);
            ctx.DrawLine(prev, p, brush, sw * 0.85f);
            prev = p;
        }
        float r = h * 0.16f;
        for (int i = 0; i <= 4; i++)
        {
            float t = i * 0.25f;
            var p = new Vector2(x0 + (x1 - x0) * t, cy - MathF.Sin(t * MathF.Tau) * h * 0.55f);
            ctx.FillEllipse(new Ellipse(p, r, r), brush);
        }
    }

    /// <summary>
    /// 坐标系：干净的十字轴 + 右/上箭头，**不画刻度 / 格子**。
    /// 2026-12-23 用户："那个图标上好像有网格"——原来两根短刻度暗示"一格一格"，和实测图形里
    /// "轴线无刻度、网格是可选项"的画法不一致；去掉后和实际坐标系长得一样。
    /// （独立坐标系 2.0 的「网格」「刻度」「区间」图标另见 DrawGrid / DrawTicks / DrawNumberInterval。）
    /// </summary>
    private static void DrawAxes(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float tipX = cx + h * 0.94f, tipY = cy - h * 0.94f;
        // 横轴（左端略收一点，不和纵轴下端挤在一起）
        ctx.DrawLine(new Vector2(cx - h * 0.90f, cy), new Vector2(tipX, cy), brush, sw);
        ArrowHead(ctx, new Vector2(tipX, cy), new Vector2(-1f, 0f), h * 0.42f, sw, brush);
        // 纵轴
        ctx.DrawLine(new Vector2(cx, cy + h * 0.90f), new Vector2(cx, tipY), brush, sw);
        ArrowHead(ctx, new Vector2(cx, tipY), new Vector2(0f, 1f), h * 0.42f, sw, brush);
    }

    /// <summary>渐近线：两条虚斜线 + 左右两支小曲线。</summary>
    private static void DrawAsymptote(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        const float slope = 0.72f;
        DashLine(ctx, new Vector2(cx - h, cy + h * slope), new Vector2(cx + h, cy - h * slope), brush, sw * 0.92f, 3);
        DashLine(ctx, new Vector2(cx - h, cy - h * slope), new Vector2(cx + h, cy + h * slope), brush, sw * 0.92f, 3);
        // 两支：x = ±a·ch(t)、y = b·sh(t)，b/a = slope（与虚线同一条渐近线）
        float a = h * 0.26f, b = a * slope;
        const float tMax = 1.25f;
        const int seg = 8;
        for (int side = -1; side <= 1; side += 2)
        {
            var prev = new Vector2(cx + side * a, cy);
            for (int i = 1; i <= seg; i++)
            {
                float t = tMax * i / seg;
                var p = new Vector2(cx + side * a * MathF.Cosh(t), cy + b * MathF.Sinh(t));
                ctx.DrawLine(prev, p, brush, sw);
                prev = p;
            }
            prev = new Vector2(cx + side * a, cy);
            for (int i = 1; i <= seg; i++)
            {
                float t = -tMax * i / seg;
                var p = new Vector2(cx + side * a * MathF.Cosh(t), cy + b * MathF.Sinh(t));
                ctx.DrawLine(prev, p, brush, sw);
                prev = p;
            }
        }
    }

    /// <summary>焦点三角形：三角形 + 底边两个顶点（焦点）实心点。</summary>
    private static void DrawFocusTriangle(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        var apex = new Vector2(cx, cy - h * 0.86f);
        var left = new Vector2(cx - h * 0.88f, cy + h * 0.66f);
        var right = new Vector2(cx + h * 0.88f, cy + h * 0.66f);
        ctx.DrawLine(apex, left, brush, sw);
        ctx.DrawLine(left, right, brush, sw);
        ctx.DrawLine(right, apex, brush, sw);
        float r = h * 0.17f;
        ctx.FillEllipse(new Ellipse(left, r, r), brush);
        ctx.FillEllipse(new Ellipse(right, r, r), brush);
    }

    /// <summary>焦点：同心圆靶（环 + 实心圆心 + 四向短射线）。</summary>
    private static void DrawFocus(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float ring = h * 0.50f;
        ctx.DrawEllipse(new Ellipse(new Vector2(cx, cy), ring, ring), brush, sw);
        float dot = h * 0.18f;
        ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), dot, dot), brush);
        for (int k = 0; k < 4; k++)
        {
            float ang = k * MathF.PI * 0.5f;
            var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
            ctx.DrawLine(new Vector2(cx, cy) + dir * (h * 0.66f), new Vector2(cx, cy) + dir * (h * 0.94f), brush, sw * 0.9f);
        }
    }

    /// <summary>准线：一条竖虚线 + 左边一点（焦点）与它之间的连线。</summary>
    private static void DrawDirectrix(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float lx = cx + h * 0.55f;
        DashLine(ctx, new Vector2(lx, cy - h), new Vector2(lx, cy + h), brush, sw, 3);
        var dotC = new Vector2(cx - h * 0.50f, cy);
        float r = h * 0.17f;
        ctx.FillEllipse(new Ellipse(dotC, r, r), brush);
        ctx.DrawLine(new Vector2(dotC.X + r + sw * 0.6f, cy), new Vector2(lx, cy), brush, sw * 0.85f);
    }

    /// <summary>定义：P 到焦点 / 准线的两条等长线段 + 准线虚线 + 两点（简洁线稿，不画曲线本体）。</summary>
    private static void DrawDefinition(ID2D1DeviceContext ctx, float cx, float cy, float h, float sw, ID2D1SolidColorBrush brush)
    {
        float lx = cx + h * 0.72f;
        DashLine(ctx, new Vector2(lx, cy - h * 0.90f), new Vector2(lx, cy + h * 0.90f), brush, sw, 3);
        var focus = new Vector2(cx - h * 0.48f, cy + h * 0.30f);
        var p = new Vector2(cx + h * 0.04f, cy - h * 0.55f);
        var foot = new Vector2(lx, p.Y);
        ctx.DrawLine(focus, p, brush, sw * 0.85f);
        ctx.DrawLine(p, foot, brush, sw * 0.85f);
        float r = h * 0.16f;
        ctx.FillEllipse(new Ellipse(focus, r, r), brush);
        ctx.FillEllipse(new Ellipse(p, r, r), brush);
    }

    /// <summary>
    /// 函数参数下拉图标：居中矢量 `a`（底数）或 `α`（幂指数）。只用线段与椭圆，不依赖字体；
    /// 右下角的小 `▾` 由调用方按方向下拉同一位置补画。
    /// </summary>
    public static void DrawFuncPresetGlyph(ID2D1DeviceContext ctx, bool isBase, float cx, float cy,
                                            float size, float sw, ID2D1SolidColorBrush brush)
    {
        float h = size * 0.5f;
        if (isBase)
        {
            // a：左侧圆腹 + 右侧竖笔 + 右下小尾巴。
            var bowlC = new Vector2(cx - h * 0.12f, cy + h * 0.10f);
            ctx.DrawEllipse(new Ellipse(bowlC, h * 0.52f, h * 0.56f), brush, sw);
            ctx.DrawLine(new Vector2(cx + h * 0.40f, cy - h * 0.62f),
                         new Vector2(cx + h * 0.40f, cy + h * 0.60f), brush, sw);
            ctx.DrawLine(new Vector2(cx + h * 0.40f, cy + h * 0.60f),
                         new Vector2(cx + h * 0.66f, cy + h * 0.58f), brush, sw * 0.9f);
            return;
        }
        // α：左侧圆环 + 右侧斜尾。
        var loopC = new Vector2(cx - h * 0.18f, cy - h * 0.04f);
        ctx.DrawEllipse(new Ellipse(loopC, h * 0.50f, h * 0.56f), brush, sw);
        ctx.DrawLine(new Vector2(cx + h * 0.22f, cy - h * 0.52f),
                     new Vector2(cx + h * 0.62f, cy + h * 0.58f), brush, sw);
        ctx.DrawLine(new Vector2(cx + h * 0.62f, cy + h * 0.58f),
                     new Vector2(cx + h * 0.84f, cy + h * 0.44f), brush, sw * 0.9f);
    }

    /// <summary>方向箭头：双曲线 = 双头箭头（横向 ↔ / 纵向 ↕）；抛物线 = 单头箭头（开口朝哪指哪）。</summary>
    public static void DrawDirection(ID2D1DeviceContext ctx, CurveAxis axis, bool doubleHeaded, float cx, float cy,
                                      float size, float sw, ID2D1SolidColorBrush brush)
    {
        float h = size * 0.5f;
        float head = h * 0.42f;
        if (doubleHeaded)
        {
            bool horizontal = axis != CurveAxis.TransverseY;
            if (horizontal)
            {
                ctx.DrawLine(new Vector2(cx - h, cy), new Vector2(cx + h, cy), brush, sw);
                ArrowHead(ctx, new Vector2(cx + h, cy), new Vector2(-1f, 0f), head, sw, brush);
                ArrowHead(ctx, new Vector2(cx - h, cy), new Vector2(1f, 0f), head, sw, brush);
            }
            else
            {
                ctx.DrawLine(new Vector2(cx, cy - h), new Vector2(cx, cy + h), brush, sw);
                ArrowHead(ctx, new Vector2(cx, cy - h), new Vector2(0f, 1f), head, sw, brush);
                ArrowHead(ctx, new Vector2(cx, cy + h), new Vector2(0f, -1f), head, sw, brush);
            }
            return;
        }
        // 单头：从中心指向开口方向
        Vector2 tip, back;
        switch (axis)
        {
            case CurveAxis.OpenDown: tip = new(cx, cy + h); back = new(0f, -1f); break;
            case CurveAxis.OpenRight: tip = new(cx + h, cy); back = new(-1f, 0f); break;
            case CurveAxis.OpenLeft: tip = new(cx - h, cy); back = new(1f, 0f); break;
            default: tip = new(cx, cy - h); back = new(0f, 1f); break;
        }
        var tail = new Vector2(cx, cy) - (tip - new Vector2(cx, cy)) * 0.9f;
        ctx.DrawLine(tail, tip, brush, sw);
        ArrowHead(ctx, tip, back, head, sw, brush);
    }

    /// <summary>
    /// 周期数下拉图标：干净的居中 `T`（只用线段）；右下角小 `▾` 由调用方按同一内边距坐标补画。
    /// </summary>
    public static void DrawTrigPeriodsGlyph(ID2D1DeviceContext ctx, float cx, float cy,
                                            float size, float sw, ID2D1SolidColorBrush brush)
    {
        float h = size * 0.5f;
        ctx.DrawLine(new Vector2(cx - h * 0.72f, cy - h * 0.60f),
                     new Vector2(cx + h * 0.72f, cy - h * 0.60f), brush, sw);
        ctx.DrawLine(new Vector2(cx, cy - h * 0.60f),
                     new Vector2(cx, cy + h * 0.72f), brush, sw);
    }

    // =====================================================================
    //  平面几何 2.0：三角形 / 圆图标（线段与圆弧自绘，不依赖字体）
    // =====================================================================

    private static void PlaneTriangleOutline(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                              float sw, ID2D1SolidColorBrush brush)
    {
        var a = new Vector2(cx, cy - h * 0.78f);
        var b = new Vector2(cx - h * 0.86f, cy + h * 0.64f);
        var c = new Vector2(cx + h * 0.86f, cy + h * 0.64f);
        ctx.DrawLine(a, b, brush, sw * 0.85f);
        ctx.DrawLine(b, c, brush, sw * 0.85f);
        ctx.DrawLine(c, a, brush, sw * 0.85f);
    }

    private static void PlaneRightMark(ID2D1DeviceContext ctx, Vector2 corner, Vector2 d1, Vector2 d2,
                                       float q, float sw, ID2D1SolidColorBrush brush)
    {
        var p1 = corner + d1 * q;
        var p2 = corner + (d1 + d2) * q;
        var p3 = corner + d2 * q;
        ctx.DrawLine(corner, p1, brush, sw * 0.75f);
        ctx.DrawLine(p1, p2, brush, sw * 0.75f);
        ctx.DrawLine(p2, p3, brush, sw * 0.75f);
    }

    private static void DrawTriangleAltitude(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                             float sw, ID2D1SolidColorBrush brush)
    {
        PlaneTriangleOutline(ctx, cx, cy, h, sw, brush);
        float baseY = cy + h * 0.64f;
        DashLine(ctx, new Vector2(cx, cy - h * 0.78f), new Vector2(cx, baseY), brush, sw * 0.78f, 3);
        PlaneRightMark(ctx, new Vector2(cx, baseY), new Vector2(1f, 0f), new Vector2(0f, -1f),
            h * 0.24f, sw, brush);
        float r = h * 0.12f;
        ctx.FillEllipse(new Ellipse(new Vector2(cx, baseY), r, r), brush);
    }

    private static void DrawTriangleCircumcircle(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                                 float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.92f;
        DashedCircle(ctx, cx, cy, r, sw * 0.78f, brush, 10);
        var a = new Vector2(cx, cy - r);
        var b = new Vector2(cx - r * 0.82f, cy + r * 0.52f);
        var c = new Vector2(cx + r * 0.82f, cy + r * 0.52f);
        ctx.DrawLine(a, b, brush, sw * 0.85f);
        ctx.DrawLine(b, c, brush, sw * 0.85f);
        ctx.DrawLine(c, a, brush, sw * 0.85f);
    }

    private static void DrawTriangleMedian(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                           float sw, ID2D1SolidColorBrush brush)
    {
        PlaneTriangleOutline(ctx, cx, cy, h, sw, brush);
        var a = new Vector2(cx, cy - h * 0.78f);
        var mid = new Vector2(cx, cy + h * 0.64f);
        DashLine(ctx, a, mid, brush, sw * 0.78f, 3);
        float r = h * 0.13f;
        var g = (a + new Vector2(cx - h * 0.86f, cy + h * 0.64f) + new Vector2(cx + h * 0.86f, cy + h * 0.64f)) / 3f;
        ctx.FillEllipse(new Ellipse(g, r, r), brush);
        ctx.DrawEllipse(new Ellipse(mid, r * 0.85f, r * 0.85f), brush, sw * 0.75f);
    }

    private static void DrawTriangleBisector(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                             float sw, ID2D1SolidColorBrush brush)
    {
        PlaneTriangleOutline(ctx, cx, cy, h, sw, brush);
        var a = new Vector2(cx, cy - h * 0.78f);
        var b = new Vector2(cx - h * 0.86f, cy + h * 0.64f);
        var c = new Vector2(cx + h * 0.86f, cy + h * 0.64f);
        var i = new Vector2(cx, cy + h * 0.30f);
        DashLine(ctx, a, new Vector2(cx, cy + h * 0.55f), brush, sw * 0.72f, 3);
        DashLine(ctx, b, new Vector2(cx + h * 0.18f, cy - h * 0.12f), brush, sw * 0.72f, 3);
        DashLine(ctx, c, new Vector2(cx - h * 0.18f, cy - h * 0.12f), brush, sw * 0.72f, 3);
        float r = h * 0.12f;
        ctx.FillEllipse(new Ellipse(i, r, r), brush);
    }

    private static void DrawTriangleIncircle(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                             float sw, ID2D1SolidColorBrush brush)
    {
        PlaneTriangleOutline(ctx, cx, cy, h, sw, brush);
        float r = h * 0.34f;
        var center = new Vector2(cx, cy + h * 0.22f);
        DashedCircle(ctx, center.X, center.Y, r, sw * 0.78f, brush, 8);
        float dot = h * 0.11f;
        ctx.FillEllipse(new Ellipse(center, dot, dot), brush);
    }

    private static void DrawTriangleAnnotate(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                             float sw, ID2D1SolidColorBrush brush)
    {
        var a = new Vector2(cx - h * 0.10f, cy - h * 0.78f);
        var b = new Vector2(cx - h * 0.82f, cy + h * 0.64f);
        var c = new Vector2(cx + h * 0.86f, cy + h * 0.64f);
        ctx.DrawLine(a, b, brush, sw * 0.85f);
        ctx.DrawLine(b, c, brush, sw * 0.85f);
        ctx.DrawLine(c, a, brush, sw * 0.85f);
        PlaneRightMark(ctx, new Vector2(cx, cy + h * 0.64f), new Vector2(1f, 0f), new Vector2(0f, -1f),
            h * 0.24f, sw, brush);
        PlaneArc(ctx, a, h * 0.34f, 0.42f, 0.9f, sw * 0.75f, brush);
    }

    private static void DrawTriangleRegRight(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                             float sw, ID2D1SolidColorBrush brush)
    {
        var a = new Vector2(cx - h * 0.62f, cy - h * 0.74f);
        var b = new Vector2(cx - h * 0.62f, cy + h * 0.66f);
        var c = new Vector2(cx + h * 0.82f, cy + h * 0.66f);
        ctx.DrawLine(a, b, brush, sw);
        ctx.DrawLine(b, c, brush, sw);
        ctx.DrawLine(c, a, brush, sw);
        PlaneRightMark(ctx, b, new Vector2(1f, 0f), new Vector2(0f, -1f), h * 0.30f, sw, brush);
    }

    private static void DrawTriangleRegIsosceles(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                                 float sw, ID2D1SolidColorBrush brush)
    {
        var a = new Vector2(cx, cy - h * 0.80f);
        var b = new Vector2(cx - h * 0.78f, cy + h * 0.64f);
        var c = new Vector2(cx + h * 0.78f, cy + h * 0.64f);
        ctx.DrawLine(a, b, brush, sw);
        ctx.DrawLine(b, c, brush, sw);
        ctx.DrawLine(c, a, brush, sw);
        PlaneTick(ctx, (a + b) * 0.5f, b - a, h * 0.22f, sw * 0.8f, brush);
        PlaneTick(ctx, (a + c) * 0.5f, c - a, h * 0.22f, sw * 0.8f, brush);
    }

    private static void DrawTriangleRegEquilateral(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                                   float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.88f;
        var a = new Vector2(cx, cy - r * 0.95f);
        var b = new Vector2(cx - r * 0.86f, cy + r * 0.62f);
        var c = new Vector2(cx + r * 0.86f, cy + r * 0.62f);
        ctx.DrawLine(a, b, brush, sw);
        ctx.DrawLine(b, c, brush, sw);
        ctx.DrawLine(c, a, brush, sw);
        PlaneTick(ctx, (a + b) * 0.5f, b - a, h * 0.20f, sw * 0.8f, brush);
        PlaneTick(ctx, (b + c) * 0.5f, c - b, h * 0.20f, sw * 0.8f, brush);
        PlaneTick(ctx, (c + a) * 0.5f, a - c, h * 0.20f, sw * 0.8f, brush);
    }

    private static void DrawCircleCenterDiameter(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                                 float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.86f;
        ctx.DrawEllipse(new Ellipse(new Vector2(cx, cy), r, r), brush, sw * 0.9f);
        DashLine(ctx, new Vector2(cx - r, cy), new Vector2(cx + r, cy), brush, sw * 0.78f, 4);
        float dot = h * 0.15f;
        ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), dot, dot), brush);
    }

    private static void DrawCircleTangent(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                          float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.66f;
        var o = new Vector2(cx - h * 0.12f, cy + h * 0.14f);
        ctx.DrawEllipse(new Ellipse(o, r, r), brush, sw * 0.88f);
        float ang = -MathF.PI * 0.25f;
        var radial = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
        var p = o + radial * r;
        DashLine(ctx, o, p, brush, sw * 0.72f, 2);
        var tangent = new Vector2(-radial.Y, radial.X);
        ctx.DrawLine(p - tangent * (h * 0.62f), p + tangent * (h * 0.62f), brush, sw * 0.95f);
        PlaneRightMark(ctx, p, -radial, tangent, h * 0.24f, sw * 0.8f, brush);
        float dot = h * 0.12f;
        ctx.FillEllipse(new Ellipse(p, dot, dot), brush);
    }

    private static void DrawCircleChord(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                        float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.84f;
        var o = new Vector2(cx, cy - h * 0.04f);
        ctx.DrawEllipse(new Ellipse(o, r, r), brush, sw * 0.88f);
        float y = o.Y + h * 0.34f;
        float dx = MathF.Sqrt(MathF.Max(0f, r * r - (y - o.Y) * (y - o.Y)));
        var a = new Vector2(o.X - dx, y);
        var b = new Vector2(o.X + dx, y);
        var m = new Vector2(o.X, y);
        ctx.DrawLine(a, b, brush, sw * 0.95f);
        DashLine(ctx, o, m, brush, sw * 0.75f, 2);
        ctx.DrawLine(o, a, brush, sw * 0.6f);
        PlaneRightMark(ctx, m, new Vector2(0f, -1f), new Vector2(1f, 0f), h * 0.22f, sw * 0.75f, brush);
        float dot = h * 0.11f;
        ctx.FillEllipse(new Ellipse(o, dot, dot), brush);
        ctx.FillEllipse(new Ellipse(m, dot, dot), brush);
    }

    private static void DrawCircleInscribedAngle(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                                 float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.86f;
        var o = new Vector2(cx, cy);
        ctx.DrawEllipse(new Ellipse(o, r, r), brush, sw * 0.88f);
        var a = o + new Vector2(MathF.Cos(140f * MathF.PI / 180f), MathF.Sin(140f * MathF.PI / 180f)) * r;
        var b = o + new Vector2(MathF.Cos(40f * MathF.PI / 180f), MathF.Sin(40f * MathF.PI / 180f)) * r;
        var p = new Vector2(cx, cy - r * 0.94f);
        ctx.DrawLine(p, a, brush, sw * 0.8f);
        ctx.DrawLine(p, b, brush, sw * 0.8f);
        DashLine(ctx, o, a, brush, sw * 0.62f, 2);
        DashLine(ctx, o, b, brush, sw * 0.62f, 2);
        PlaneArc(ctx, p, h * 0.34f, 1.15f, 0.55f, sw * 0.75f, brush);
        float dot = h * 0.11f;
        ctx.FillEllipse(new Ellipse(a, dot, dot), brush);
        ctx.FillEllipse(new Ellipse(b, dot, dot), brush);
        ctx.FillEllipse(new Ellipse(p, dot, dot), brush);
    }

    /// <summary>圆锥曲线焦点弦图标：曲线轮廓 + 过焦点弦 AB + 端点实心点与中点空心圈。</summary>
    private static void DrawConicFocalChord(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                            float sw, ID2D1SolidColorBrush brush)
    {
        var o = new Vector2(cx, cy);
        float rx = h * 0.86f, ry = h * 0.60f;
        ctx.DrawEllipse(new Ellipse(o, rx, ry), brush, sw * 0.82f);
        // 过焦点 F 的弦 AB，端点落在外轮廓附近，中点 M 为空心圈。
        var f = o + new Vector2(rx * 0.52f, 0f);
        var a = o + new Vector2(-rx * 0.62f, -ry * 0.56f);
        var b = o + new Vector2(rx * 0.92f, ry * 0.72f);
        ctx.DrawLine(a, b, brush, sw * 0.95f);
        var m = (a + b) * 0.5f;
        float dot = h * 0.115f;
        ctx.FillEllipse(new Ellipse(a, dot, dot), brush);
        ctx.FillEllipse(new Ellipse(b, dot, dot), brush);
        ctx.FillEllipse(new Ellipse(f, dot * 0.85f, dot * 0.85f), brush);
        ctx.DrawEllipse(new Ellipse(m, dot * 1.10f, dot * 1.10f), brush, sw * 0.85f);
    }

    private static void PlaneTick(ID2D1DeviceContext ctx, Vector2 mid, Vector2 along,
                                  float half, float sw, ID2D1SolidColorBrush brush)
    {
        float len = along.Length();
        if (len < 1e-4f) return;
        var dir = along / len;
        var n = new Vector2(-dir.Y, dir.X);
        ctx.DrawLine(mid - n * half, mid + n * half, brush, sw);
    }

    private static void PlaneArc(ID2D1DeviceContext ctx, Vector2 center, float r, float a0, float sweep,
                                 float sw, ID2D1SolidColorBrush brush)
    {
        const int seg = 6;
        var prev = center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * r;
        for (int i = 1; i <= seg; i++)
        {
            float a = a0 + sweep * i / seg;
            var p = center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            ctx.DrawLine(prev, p, brush, sw);
            prev = p;
        }
    }

    /// <summary>在 <paramref name="tip"/> 画箭头两翼：<paramref name="back"/> 是"往回"的单位方向。</summary>
    private static void ArrowHead(ID2D1DeviceContext ctx, Vector2 tip, Vector2 back, float len, float sw, ID2D1SolidColorBrush brush)
    {
        var perp = new Vector2(-back.Y, back.X);
        var wingA = tip + back * len + perp * (len * 0.62f);
        var wingB = tip + back * len - perp * (len * 0.62f);
        ctx.DrawLine(tip, wingA, brush, sw);
        ctx.DrawLine(tip, wingB, brush, sw);
    }

    /// <summary>虚线：把 a→b 等分成 <paramref name="dashes"/> 段，每段画前面 62%（缝隙 38%）。</summary>
    private static void DashLine(ID2D1DeviceContext ctx, Vector2 a, Vector2 b, ID2D1SolidColorBrush brush,
                                 float sw, int dashes)
    {
        var d = b - a;
        for (int i = 0; i < dashes; i++)
        {
            float t0 = (i + 0.0f) / dashes;
            float t1 = (i + 0.62f) / dashes;
            ctx.DrawLine(a + d * t0, a + d * t1, brush, sw);
        }
    }

    // ---- P2 阶段 2：单位圆 / 正态分布辅助图标（纯线段 / 圆自绘，无字体依赖）----

    private static void DrawUnitTrigLines(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                          float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.72f;
        ctx.DrawEllipse(new Ellipse(new Vector2(cx, cy), r, r), brush, sw * 0.85f);
        ctx.DrawLine(new Vector2(cx - h * 0.94f, cy), new Vector2(cx + h * 0.94f, cy), brush, sw * 0.8f);
        ctx.DrawLine(new Vector2(cx, cy + h * 0.94f), new Vector2(cx, cy - h * 0.94f), brush, sw * 0.8f);
        float a = -MathF.PI * 0.25f;
        var p = new Vector2(cx + MathF.Cos(a) * r, cy + MathF.Sin(a) * r);
        var m = new Vector2(p.X, cy);
        ctx.DrawLine(new Vector2(cx, cy), p, brush, sw);
        ctx.DrawLine(m, p, brush, sw * 1.15f);
        ctx.FillEllipse(new Ellipse(p, h * 0.13f, h * 0.13f), brush);
    }

    private static void DrawUnitUseRadian(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                          float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.74f;
        ctx.DrawEllipse(new Ellipse(new Vector2(cx, cy), r, r), brush, sw * 0.8f);
        ctx.DrawLine(new Vector2(cx, cy), new Vector2(cx + r, cy), brush, sw * 0.9f);
        float a = -MathF.PI * 0.25f;
        var p = new Vector2(cx + MathF.Cos(a) * r, cy + MathF.Sin(a) * r);
        ctx.DrawLine(new Vector2(cx, cy), p, brush, sw * 0.9f);
        PlaneArc(ctx, new Vector2(cx, cy), r * 0.46f, 0f, a, sw * 1.1f, brush);
        ctx.FillEllipse(new Ellipse(p, h * 0.14f, h * 0.14f), brush);
    }

    private static void DrawUnitSpecialAngles(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                              float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.74f;
        ctx.DrawEllipse(new Ellipse(new Vector2(cx, cy), r, r), brush, sw * 0.85f);
        float dr = h * 0.11f;
        for (int k = 0; k < 8; k++)
        {
            float a = k * MathF.PI * 0.25f;
            var p = new Vector2(cx + MathF.Cos(a) * r, cy + MathF.Sin(a) * r);
            ctx.FillEllipse(new Ellipse(p, dr, dr), brush);
        }
    }

    private static void DrawUnitQuadrantSigns(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                              float sw, ID2D1SolidColorBrush brush)
    {
        ctx.DrawLine(new Vector2(cx - h * 0.9f, cy), new Vector2(cx + h * 0.9f, cy), brush, sw * 0.8f);
        ctx.DrawLine(new Vector2(cx, cy + h * 0.9f), new Vector2(cx, cy - h * 0.9f), brush, sw * 0.8f);
        float side = h * 0.42f, arm = h * 0.16f;
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sy in new[] { -1f, 1f })
            {
                var c = new Vector2(cx + sx * side, cy + sy * side);
                ctx.DrawLine(new Vector2(c.X - arm, c.Y), new Vector2(c.X + arm, c.Y), brush, sw);
                ctx.DrawLine(new Vector2(c.X, c.Y - arm), new Vector2(c.X, c.Y + arm), brush, sw);
            }
    }

    private static void DrawUnitCoordLabel(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                           float sw, ID2D1SolidColorBrush brush)
    {
        float r = h * 0.70f;
        ctx.DrawEllipse(new Ellipse(new Vector2(cx - h * 0.12f, cy + h * 0.06f), r, r), brush, sw * 0.8f);
        ctx.DrawLine(new Vector2(cx - h * 1.02f, cy + h * 0.06f), new Vector2(cx + h * 0.78f, cy + h * 0.06f),
            brush, sw * 0.75f);
        ctx.DrawLine(new Vector2(cx - h * 0.12f, cy + h * 0.92f), new Vector2(cx - h * 0.12f, cy - h * 0.84f),
            brush, sw * 0.75f);
        var p = new Vector2(cx - h * 0.12f + r * 0.707f, cy + h * 0.06f - r * 0.707f);
        ctx.FillEllipse(new Ellipse(p, h * 0.15f, h * 0.15f), brush);
        ctx.DrawLine(new Vector2(cx + h * 0.30f, cy - h * 0.62f), new Vector2(cx + h * 0.86f, cy - h * 0.62f),
            brush, sw * 0.8f);
        ctx.DrawLine(new Vector2(cx + h * 0.42f, cy - h * 0.40f), new Vector2(cx + h * 0.78f, cy - h * 0.40f),
            brush, sw * 0.8f);
    }

    private static Vector2 NormalBellPoint(float cx, float cy, float h, float t)
    {
        float x = cx + t * h * 0.88f;
        float z = t * 2.1f;
        float y = cy + h * 0.52f - MathF.Exp(-0.5f * z * z) * h * 1.22f;
        return new Vector2(x, y);
    }

    private static void DrawNormalBell(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                       float sw, ID2D1SolidColorBrush brush)
    {
        var prev = NormalBellPoint(cx, cy, h, -1f);
        for (int i = 1; i <= 18; i++)
        {
            var p = NormalBellPoint(cx, cy, h, -1f + 2f * i / 18f);
            ctx.DrawLine(prev, p, brush, sw);
            prev = p;
        }
    }

    private static void DrawNormalSigma3(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                         float sw, ID2D1SolidColorBrush brush)
    {
        DrawNormalBell(ctx, cx, cy, h, sw, brush);
        float baseY = cy + h * 0.58f;
        foreach (float off in new[] { -0.52f, -0.26f, 0.26f, 0.52f })
        {
            float x = cx + off * h * 0.88f;
            var top = NormalBellPoint(cx, cy, h, off);
            DashLine(ctx, new Vector2(x, baseY), new Vector2(x, top.Y), brush, sw * 0.7f, 2);
        }
    }

    private static void DrawNormalAxis(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                       float sw, ID2D1SolidColorBrush brush)
    {
        DrawNormalBell(ctx, cx, cy, h, sw, brush);
        float baseY = cy + h * 0.58f;
        var top = NormalBellPoint(cx, cy, h, 0f);
        DashLine(ctx, new Vector2(cx, baseY), new Vector2(cx, top.Y - h * 0.06f), brush, sw * 0.75f, 3);
    }

    private static void DrawNormalInterval(ID2D1DeviceContext ctx, float cx, float cy, float h,
                                           float sw, ID2D1SolidColorBrush brush)
    {
        DrawNormalBell(ctx, cx, cy, h, sw, brush);
        float baseY = cy + h * 0.58f;
        float lx = cx - h * 0.34f, rx = cx + h * 0.34f;
        var pl = NormalBellPoint(cx, cy, h, -0.34f);
        var pr = NormalBellPoint(cx, cy, h, 0.34f);
        DashLine(ctx, new Vector2(lx, baseY), new Vector2(lx, pl.Y), brush, sw * 0.7f, 2);
        DashLine(ctx, new Vector2(rx, baseY), new Vector2(rx, pr.Y), brush, sw * 0.7f, 2);
        ctx.DrawLine(new Vector2(lx, baseY), new Vector2(rx, baseY), brush, sw * 1.5f);
        ctx.FillEllipse(new Ellipse(pl, h * 0.13f, h * 0.13f), brush);
        ctx.FillEllipse(new Ellipse(pr, h * 0.13f, h * 0.13f), brush);
    }
}