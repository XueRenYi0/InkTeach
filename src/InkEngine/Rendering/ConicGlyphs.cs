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
        }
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
}