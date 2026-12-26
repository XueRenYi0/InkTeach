// [职责] 独立平面坐标系 2.0 / 智能数轴 / 空间直角坐标系的刻度、标签与坐标面装饰渲染（Direct2D 原生，无反射）。
// [测试] --unittest Axis2 / --unittest SpaceCoord2 / --conicpaneltest / --shapetest

using System;
using System.Globalization;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed partial class OverlayWindow
{
    private static readonly Color4 Axis2PaperWhite = new(1f, 1f, 1f, 0.97f);

    private void DrawAxis2Decorations(Stroke s, Matrix3x2? extra)
    {
        if (s == null || s.Points.Count < 2) return;
        if (s.Kind == StrokeKind.Coordinate)
        {
            // 卡片小样：只留极简十字带箭头轴，刻度 / 轴标一律不画（彻底去脏）。
            if (s.PreviewNoAux) return;
            DrawCoordinate2Decorations(s, extra);
        }
        else if (s.Kind == StrokeKind.NumberLine) DrawNumberLineDecorations(s, extra);
    }

    // =====================================================================
    //  独立平面坐标系 2.0
    // =====================================================================

    private void DrawCoordinate2Decorations(Stroke s, Matrix3x2? extra)
    {
        if (s.Points.Count < 3) return;
        var (minX, minY, maxX, maxY) = s.AxisFrameLocal();
        var o = s.AxisOriginLocal();
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float ui = Dpi / 96f;
        var baseCol = s.Color;
        float tickHalf = 4f * ui;
        float fontPx = 11f * ui;
        float smallFontPx = 11f * ui;

        Vector2 T(float x, float y) => Vector2.Transform(new Vector2(x, y), m);
        var frameBox = RectF.Empty;
        frameBox.Add(T(minX, minY).X, T(minX, minY).Y);
        frameBox.Add(T(maxX, minY).X, T(maxX, minY).Y);
        frameBox.Add(T(maxX, maxY).X, T(maxX, maxY).Y);
        frameBox.Add(T(minX, maxY).X, T(minX, maxY).Y);
        NormalizeRect(ref frameBox);

        Vector2 originC = T(o.X, o.Y);
        Vector2 dirX = T(o.X + 1f, o.Y) - originC;
        dirX = dirX.LengthSquared() > 1e-8f ? Vector2.Normalize(dirX) : new Vector2(1f, 0f);
        Vector2 dirY = T(o.X, o.Y + 1f) - originC;
        dirY = dirY.LengthSquared() > 1e-8f ? Vector2.Normalize(dirY) : new Vector2(0f, 1f);
        // 本地方向 (0,-1)（数学 +y / 屏幕向上）在画布里的方向：
        Vector2 dirUp = -dirY;

        int fmtPx = Math.Max(8, (int)MathF.Round(fontPx));
        int smallPx = Math.Max(8, (int)MathF.Round(smallFontPx));
        var labelFmt = AiTextFormat(fmtPx, false, true);
        var smallFmt = AiTextFormat(smallPx, false, true);
        var quadFmt = AiTextFormat(Math.Max(8, (int)MathF.Round(15f * ui)), false, true);

        void FillRectClamped(ref RectF r)
        {
            float w = MathF.Min(r.MaxX - r.MinX, frameBox.MaxX - frameBox.MinX);
            float h = MathF.Min(r.MaxY - r.MinY, frameBox.MaxY - frameBox.MinY);
            if (w < 1f || h < 1f) { r = RectF.Empty; return; }
            float cx = (r.MinX + r.MaxX) * 0.5f;
            float cy = (r.MinY + r.MaxY) * 0.5f;
            float x0 = Math.Clamp(cx - w * 0.5f, frameBox.MinX, MathF.Max(frameBox.MinX, frameBox.MaxX - w));
            float y0 = Math.Clamp(cy - h * 0.5f, frameBox.MinY, MathF.Max(frameBox.MinY, frameBox.MaxY - h));
            r = new RectF { MinX = x0, MinY = y0, MaxX = x0 + w, MaxY = y0 + h };
        }

        void DrawLabel(string text, Vector2 desiredCenter, float w, float h,
                       Color4 col, IDWriteTextFormat fmt)
        {
            var r = new RectF
            {
                MinX = desiredCenter.X - w * 0.5f, MinY = desiredCenter.Y - h * 0.5f,
                MaxX = desiredCenter.X + w * 0.5f, MaxY = desiredCenter.Y + h * 0.5f,
            };
            FillRectClamped(ref r);
            if (r.IsEmpty) return;
            _ctx.DrawText(text, fmt, new Rect(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY),
                Brush(col));
        }

        // ---- 刻度线 + 刻度数字（与网格共用步长；过密自动跳标防重叠）----
        float step = s.CoordinateTickStepLocal();
        if (step > 1e-3f)
        {
            float spacingCanvas = MathF.Max(1e-3f,
                Vector2.Distance(T(o.X, o.Y), T(o.X + step, o.Y)));
            int labelStride = Stroke.AxisTickLabelStride(spacingCanvas, 18f * ui);
            var tickCol = Stroke.Fade(baseCol, 0.88f);
            var labelCol = Stroke.Fade(baseCol, 0.92f);
            float tickW = MathF.Max(1.1f * ui, s.Width * 0.5f);

            int xMinK = (int)MathF.Ceiling((minX - o.X) / step - 1e-4f);
            int xMaxK = (int)MathF.Floor((maxX - o.X) / step + 1e-4f);
            int yMinK = (int)MathF.Ceiling((minY - o.Y) / step - 1e-4f);
            int yMaxK = (int)MathF.Floor((maxY - o.Y) / step + 1e-4f);
            // 数学 y = -k（屏幕 y 向下）
            int xCount = Math.Max(0, xMaxK - xMinK + 1);
            int tickStrideX = Math.Max(1, (int)MathF.Ceiling(xCount / 256f));
            if (s.CoordShowTicks)
            {
                for (int k = xMinK; k <= xMaxK; k += tickStrideX)
                {
                    if (k == 0) continue;
                    var p = T(o.X + k * step, o.Y);
                    _ctx.DrawLine(p - dirY * tickHalf, p + dirY * tickHalf, Brush(tickCol), tickW);
                }
            }
            if (s.CoordShowTickLabels)
            {
                int labelStep = Math.Max(labelStride, tickStrideX);
                int start = CeilToMultiple(xMinK, labelStep);
                for (int k = start; k <= xMaxK; k += labelStep)
                {
                    if (k == 0) continue;
                    var p = T(o.X + k * step, o.Y);
                    string txt = k.ToString(CultureInfo.InvariantCulture);
                    float w = MathF.Max(8f * ui, txt.Length * 6.8f * ui + 3f * ui);
                    var center = p + dirY * (tickHalf + fontPx * 0.55f + 3f * ui);
                    DrawLabel(txt, center, w, fontPx + 2f * ui, labelCol, smallFmt);
                }
            }

            int yCount = Math.Max(0, yMaxK - yMinK + 1);
            int tickStrideY = Math.Max(1, (int)MathF.Ceiling(yCount / 256f));
            if (s.CoordShowTicks)
            {
                for (int k = yMinK; k <= yMaxK; k += tickStrideY)
                {
                    if (k == 0) continue;
                    var p = T(o.X, o.Y + k * step);
                    _ctx.DrawLine(p - dirX * tickHalf, p + dirX * tickHalf, Brush(tickCol), tickW);
                }
            }
            if (s.CoordShowTickLabels)
            {
                int labelStep = Math.Max(labelStride, tickStrideY);
                int start = CeilToMultiple(yMinK, labelStep);
                for (int k = start; k <= yMaxK; k += labelStep)
                {
                    if (k == 0) continue;
                    // 屏幕 y = o.Y + k*step ↔ 数学刻度 -k
                    int mathK = -k;
                    var p = T(o.X, o.Y + k * step);
                    string txt = mathK.ToString(CultureInfo.InvariantCulture);
                    float w = MathF.Max(8f * ui, txt.Length * 6.8f * ui + 3f * ui);
                    var center = p - dirX * (tickHalf + w * 0.5f + 3f * ui);
                    DrawLabel(txt, center, w, smallFontPx + 2f * ui, labelCol, smallFmt);
                }
            }
        }

        // ---- y = x 参照线（淡灰虚线，裁剪在坐标系框内，末端标 y = x）----
        if (s.CoordShowRefYX && s.CoordinateReferenceYXSegmentLocal(out var ra, out var rb))
        {
            var pa = T(ra.X, ra.Y);
            var pb = T(rb.X, rb.Y);
            DrawDashedCanvasLine(pa, pb, Stroke.Fade(baseCol, 0.48f),
                MathF.Max(1f, s.Width * 0.55f), 5f * ui, 4f * ui);
            if (Vector2.Distance(pa, pb) > 34f * ui)
            {
                var labelCenter = pb + new Vector2(-20f * ui, 11f * ui);
                DrawLabel("y = x", labelCenter, 30f * ui, smallFontPx + 2f * ui,
                    Stroke.Fade(baseCol, 0.62f), smallFmt);
            }
        }

        // ---- 四角象限标识 Ⅰ / Ⅱ / Ⅲ / Ⅳ（只画面积够的象限，淡色不抢戏）----
        if (s.CoordShowQuadrants)
        {
            float xL = (minX + o.X) * 0.5f, xR = (o.X + maxX) * 0.5f;
            float yT = (minY + o.Y) * 0.5f, yB = (o.Y + maxY) * 0.5f;
            float qw = 16f * ui, qh = 18f * ui;
            var qcol = Stroke.Fade(baseCol, 0.34f);
            DrawLabel("Ⅰ", T(xR, yT), qw, qh, qcol, quadFmt);
            DrawLabel("Ⅱ", T(xL, yT), qw, qh, qcol, quadFmt);
            DrawLabel("Ⅲ", T(xL, yB), qw, qh, qcol, quadFmt);
            DrawLabel("Ⅳ", T(xR, yB), qw, qh, qcol, quadFmt);
        }

        // ---- 轴端标签：x / y / O（复平面模式 Re / Im / O）----
        // 默认极致干净：刻度 / 刻度数字 / 复平面全关时不画任何轴标；
        // 只要打开其中之一，就自动显示规范轴标（复平面自动换 Re / Im），
        // 字号轻巧，位置靠轴末端箭头外侧，不与箭头翅膀和刻度数字打架。
        if (s.CoordShowTicks || s.CoordShowTickLabels || s.CoordComplex)
        {
            string xLabel = Stroke.CoordinateAxisLabel(s.CoordComplex, false);
            string yLabel = Stroke.CoordinateAxisLabel(s.CoordComplex, true);
            float labelW = (s.CoordComplex ? 21f : 12f) * ui;
            float labelH = fontPx + 2f * ui;
            float axisHead = s.PreviewArrowHeadLen > 0.5f
                ? s.PreviewArrowHeadLen : MathF.Max(s.Width * 5f, 12f);
            float wingSpread = axisHead * 0.45f;
            float pad = 3f * ui;
            var axisLabelCol = Stroke.Fade(baseCol, 0.96f);
            var tipX = T(maxX, o.Y);
            var tipY = T(o.X, minY);
            // x 轴标：右端箭头上方外侧（靠末端、远离轴下方的刻度数字）
            var xCenter = tipX + new Vector2(-(labelW * 0.5f + pad), -(wingSpread + labelH * 0.5f + pad));
            DrawLabel(xLabel, xCenter, labelW, labelH, axisLabelCol, labelFmt);
            // y 轴标：上端箭头右侧外侧（靠末端、远离轴左侧的刻度数字）
            var yCenter = tipY + new Vector2(wingSpread + labelW * 0.5f + pad, labelH * 0.5f + pad);
            DrawLabel(yLabel, yCenter, labelW, labelH, axisLabelCol, labelFmt);
            // 原点 O：左下角（第三象限内侧，避开正半轴刻度数字）
            DrawLabel("O", originC + new Vector2(-(12f * ui * 0.5f + pad), labelH * 0.5f + 2f * ui),
                12f * ui, labelH, axisLabelCol, labelFmt);
        }
    }

    // =====================================================================
    //  空间直角坐标系装饰（P1 阶段 2）
    //  轴标 x/y/z/O（默认开）、xOy 坐标面（默认关）、负半轴虚线（默认关）、
    //  单位刻度（默认关）；全部跟随 s.Color / s.Width，仅在正式画布绘制，
    //  卡片小样（PreviewNoAux / PreviewSmooth）一律跳过。
    // =====================================================================

    private void DrawSpaceCoordDecorations(Stroke s, Matrix3x2? extra)
    {
        if (s == null || s.Points.Count < 4) return;
        if (s.PreviewNoAux || s.PreviewSmooth) return;      // 缩略图保持极致干净
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float ui = Dpi / 96f;
        var baseCol = s.Color;
        Vector2 T(Vector2 p) => Vector2.Transform(p, m);
        var oLocal = new Vector2(s.Points[0].X, s.Points[0].Y);
        var O = T(oLocal);
        var X = T(new Vector2(s.Points[1].X, s.Points[1].Y));
        var Y = T(new Vector2(s.Points[2].X, s.Points[2].Y));
        var Z = T(new Vector2(s.Points[3].X, s.Points[3].Y));
        var xv = X - O;
        var yv = Y - O;
        var zv = Z - O;

        // ① xOy 坐标面：极淡半透明底色 + 稀疏 3×3 网格（画在轴下层）。
        if (s.SpaceCoordShowXoyPlane) DrawSpaceXoyPlane(s, O, xv, yv);

        // ② 负半轴：沿 −x / −y / −z 反向延展约 40% 长度的淡虚线。
        if (s.SpaceCoordShowNegAxes)
        {
            var negCol = Stroke.Fade(baseCol, 0.55f);
            float negW = MathF.Max(1f, s.Width * 0.65f);
            void NegAxis(Vector2 v)
            {
                if (v.LengthSquared() > 1e-4f)
                    DrawDashedCanvasLine(O, O - v * 0.4f, negCol, negW, 6f * ui, 4f * ui);
            }
            NegAxis(xv); NegAxis(yv); NegAxis(zv);
        }

        // ③ 单位刻度：按当前轴长均匀分布，避开原点与箭头。
        if (s.SpaceCoordShowUnitTicks)
        {
            float scale = MathF.Sqrt(MathF.Abs(m.M11 * m.M22 - m.M12 * m.M21));
            if (!(scale > 1e-3f) || !float.IsFinite(scale)) scale = 1f;
            float headLocal = s.PreviewArrowHeadLen > 0.5f
                ? s.PreviewArrowHeadLen : MathF.Max(s.Width * 5f, 12f);
            float headCanvas = headLocal * scale;
            DrawSpaceAxisTicks(s, O, xv, ui, headCanvas);
            DrawSpaceAxisTicks(s, O, yv, ui, headCanvas);
            DrawSpaceAxisTicks(s, O, zv, ui, headCanvas);
        }

        // ④ 轴标 x / y / z / O：最上层，落在箭头外侧、绝不压线。
        if (s.SpaceCoordShowLabels)
            DrawSpaceAxisLabels(s, O, X, Y, Z, ui);
    }

    private void DrawSpaceXoyPlane(Stroke s, Vector2 o, Vector2 xv, Vector2 yv)
    {
        if (xv.LengthSquared() < 1e-4f || yv.LengthSquared() < 1e-4f) return;
        var p1 = o + xv;
        var p2 = o + xv + yv;
        var p3 = o + yv;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(o, FigureBegin.Filled);
            sink.AddLine(p1);
            sink.AddLine(p2);
            sink.AddLine(p3);
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        _ctx.FillGeometry(geo, Brush(Stroke.Fade(s.Color, 0.08f)));
        var gridCol = Stroke.Fade(s.Color, 0.24f);
        float gw = MathF.Max(1f, s.Width * 0.42f);
        for (int k = 1; k <= 2; k++)
        {
            float t = k / 3f;
            _ctx.DrawLine(o + xv * t, o + xv * t + yv, Brush(gridCol), gw);
            _ctx.DrawLine(o + yv * t, o + yv * t + xv, Brush(gridCol), gw);
        }
    }

    private void DrawSpaceAxisTicks(Stroke s, Vector2 o, Vector2 v, float ui, float headCanvas)
    {
        float len = v.Length();
        if (len < 1e-3f) return;
        var u = v / len;
        float keepTip = MathF.Max(headCanvas + 4f * ui, 12f * ui);
        float usable = len - keepTip - 2f * ui;
        if (usable < 10f * ui) return;
        int count = Math.Clamp((int)MathF.Floor(usable / (34f * ui)), 1, 6);
        float spacing = usable / (count + 1);
        var perp = new Vector2(-u.Y, u.X);
        float half = MathF.Max(2.4f * ui, MathF.Min(4f * ui, s.Width * 1.05f));
        var col = Stroke.Fade(s.Color, 0.82f);
        float w = MathF.Max(1f, s.Width * 0.56f);
        var br = Brush(col);
        for (int k = 1; k <= count; k++)
        {
            var p = o + u * (spacing * k);
            _ctx.DrawLine(p - perp * half, p + perp * half, br, w);
        }
    }

    private void DrawSpaceAxisLabels(Stroke s, Vector2 o, Vector2 x, Vector2 y, Vector2 z, float ui)
    {
        int fontPx = Math.Max(8, (int)MathF.Round(11f * ui));
        var fmt = AiTextFormat(fontPx, false, true);
        float w = MathF.Max(13f * ui, fontPx + 4f * ui);
        float h = fontPx + 3f * ui;
        var br = Brush(s.Color);
        void DrawOne(string text, Vector2 center, float lw)
            => _ctx.DrawText(text, fmt,
                new Rect(center.X - lw * 0.5f, center.Y - h * 0.5f, lw, h), br);
        void AxisLabel(string text, Vector2 tip)
        {
            var v = tip - o;
            float len = v.Length();
            if (len < 1e-3f) return;
            var u = v / len;
            DrawOne(text, tip + u * (fontPx * 0.72f + 4f * ui), w);
        }
        AxisLabel("x", x);
        AxisLabel("y", y);
        AxisLabel("z", z);
        // 原点 O：沿局部左上外侧（默认 135° 视角即三根正半轴之外的空白区）。
        var off = Vector2.TransformNormal(new Vector2(-10f, -10f), s.Transform);
        if (off.LengthSquared() < 1e-4f) off = new Vector2(-1f, -1f);
        off = Vector2.Normalize(off);
        DrawOne("O", o + off * (12f * ui), w);
    }

    private static int CeilToMultiple(int value, int step)
    {
        if (step <= 1) return value;
        return (int)MathF.Ceiling(value / (float)step) * step;
    }

    private static void NormalizeRect(ref RectF r)
    {
        if (r.MaxX < r.MinX) (r.MinX, r.MaxX) = (r.MaxX, r.MinX);
        if (r.MaxY < r.MinY) (r.MinY, r.MaxY) = (r.MaxY, r.MinY);
    }

    private void DrawDashedCanvasLine(Vector2 a, Vector2 b, Color4 col, float width, float dash, float gap)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 1e-3f) return;
        var dir = d / len;
        float stepLen = MathF.Max(1e-3f, dash + gap);
        var br = Brush(col);
        for (float s = 0f; s < len; s += stepLen)
        {
            float e = MathF.Min(len, s + dash);
            _ctx.DrawLine(a + dir * s, a + dir * e, br, width);
        }
    }

    // =====================================================================
    //  智能数轴（刻度 / 刻度数字 / 区间图形）
    // =====================================================================

    private void DrawNumberLineDecorations(Stroke s, Matrix3x2? extra)
    {
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float ui = Dpi / 96f;
        var baseCol = s.Color;
        float lineW = MathF.Max(1f, s.Width);
        var (minX, maxX) = s.NumberLineSpanLocal();
        float y = s.Points[0].Y;
        float originX = s.NumberLineOriginLocal().X;
        float unit = MathF.Max(s.NumberLineUnitLocal(), 1e-4f);

        Vector2 T(float x, float yy) => Vector2.Transform(new Vector2(x, yy), m);
        Vector2 originC = T(originX, y);
        Vector2 dirX = T(originX + 1f, y) - originC;
        dirX = dirX.LengthSquared() > 1e-8f ? Vector2.Normalize(dirX) : new Vector2(1f, 0f);
        Vector2 dirY = T(originX, y + 1f) - originC;
        dirY = dirY.LengthSquared() > 1e-8f ? Vector2.Normalize(dirY) : new Vector2(0f, 1f);
        float scale = MathF.Sqrt(MathF.Abs(m.M11 * m.M22 - m.M12 * m.M21));
        if (!(scale > 1e-3f) || !float.IsFinite(scale)) scale = 1f;

        // ---- 卡片小样（PreviewNoAux）：一条干净水平带右箭头直线 + 仅 3 根稀疏轻巧短竖刻度 ----
        // 中点 0 处略长一点，左右各 1 根更短更细；绝不画数字 0。
        if (s.PreviewNoAux)
        {
            var tickCol = Stroke.Fade(baseCol, 0.86f);
            float span = maxX - minX;
            float leftX = originX - span * 0.25f;
            float rightX = originX + span * 0.25f;
            float centerW = MathF.Max(1.1f * ui, lineW * 0.7f);
            float sideW = MathF.Max(0.9f * ui, lineW * 0.45f);
            float centerHalf = 3.6f * ui;
            float sideHalf = 2.0f * ui;
            void PreviewTick(float lx, float half, float w)
            {
                var p = T(lx, y);
                _ctx.DrawLine(p - dirY * half, p + dirY * half, Brush(tickCol), w);
            }
            PreviewTick(leftX, sideHalf, sideW);
            PreviewTick(originX, centerHalf, centerW);
            PreviewTick(rightX, sideHalf, sideW);
            return;
        }

        float tickHalf = 4f * ui;
        float fontPx = 12f * ui;
        int fontPxInt = Math.Max(8, (int)MathF.Round(fontPx));
        var numFmt = AiTextFormat(fontPxInt, false, true);

        // ---- 短竖刻度线与整数数字（0, 1, 2, -1, -2 …，过密自动跳标）----
        if (s.NumberShowTicks || s.NumberShowTickLabels)
        {
            float spacingCanvas = MathF.Max(1e-3f, Vector2.Distance(T(originX, y), T(originX + unit, y)));
            int kMin = (int)MathF.Ceiling((minX - originX) / unit - 1e-4f);
            int kMax = (int)MathF.Floor((maxX - originX) / unit + 1e-4f);
            int count = Math.Max(0, kMax - kMin + 1);
            int capStride = Math.Max(1, (int)MathF.Ceiling(count / 256f));
            if (s.NumberShowTicks)
            {
                var tickCol = Stroke.Fade(baseCol, 0.88f);
                float tickW = MathF.Max(1.2f * ui, lineW * 0.78f);
                int stride = capStride;
                for (int k = kMin; k <= kMax; k += stride)
                {
                    var p = T(originX + k * unit, y);
                    _ctx.DrawLine(p - dirY * tickHalf, p + dirY * tickHalf, Brush(tickCol), tickW);
                }
            }
            if (s.NumberShowTickLabels)
            {
                int labelStride = Stroke.AxisTickLabelStride(spacingCanvas, 20f * ui);
                int stride = Math.Max(labelStride, capStride);
                int start = CeilToMultiple(kMin, stride);
                var labelCol = Stroke.Fade(baseCol, 0.92f);
                for (int k = start; k <= kMax; k += stride)
                {
                    var p = T(originX + k * unit, y);
                    string txt = k.ToString(CultureInfo.InvariantCulture);
                    float w = MathF.Max(8f * ui, txt.Length * 6.8f * ui + 3f * ui);
                    float h = fontPx + 2f * ui;
                    var center = p + dirY * (tickHalf + h * 0.5f + 1.5f * ui);
                    _ctx.DrawText(txt, numFmt,
                        new Rect(center.X - w * 0.5f, center.Y - h * 0.5f, w, h),
                        Brush(labelCol));
                }
            }
        }

        // ---- 集合区间表达（默认关）：上方竖线 + 顶部水平连线 + 半透明填充 + 实心/空心端点 ----
        if (!s.NumberShowInterval) return;
        int mode = s.NumberIntervalMode;
        float xA = s.NumberLineIntervalXLocal(true);
        float xB = s.NumberLineIntervalXLocal(false);
        float hInt = s.NumberLineIntervalHeightLocal();
        float topY = y - hInt;
        float xL, xR, stemA, stemB;
        bool drawA, drawB;
        if (mode == 1)
        {
            // 向左射线 (-∞, a]：有限端点是 A（右端），横向画到数轴左端。
            stemA = xA; stemB = float.NaN;
            xL = minX; xR = xA;
            drawA = true; drawB = false;
        }
        else if (mode == 2)
        {
            // 向右射线 [b, +∞)：有限端点是 B（左端），横向画到数轴右端。
            stemA = float.NaN; stemB = xB;
            xL = xB; xR = maxX;
            drawA = false; drawB = true;
        }
        else
        {
            stemA = xA; stemB = xB;
            xL = MathF.Min(xA, xB); xR = MathF.Max(xA, xB);
            drawA = true; drawB = true;
        }
        xL = Math.Clamp(xL, minX, maxX);
        xR = Math.Clamp(xR, minX, maxX);
        var fillCol = Stroke.Fade(baseCol, 0.13f);
        var lineCol = Stroke.Fade(baseCol, 0.88f);
        float outW = MathF.Max(1.2f * ui, lineW * 0.75f);

        // 半透明柔和色填充（数轴上方到区间顶部之间）
        if (xR > xL + 0.01f)
        {
            var p0 = T(xL, y);
            var p1 = T(xL, topY);
            var p2 = T(xR, topY);
            var p3 = T(xR, y);
            using var geo = Gfx.D2DFactory.CreatePathGeometry();
            using (var sink = geo.Open())
            {
                sink.SetFillMode(FillMode.Winding);
                sink.BeginFigure(p0, FigureBegin.Filled);
                sink.AddLine(p1);
                sink.AddLine(p2);
                sink.AddLine(p3);
                sink.EndFigure(FigureEnd.Closed);
                sink.Close();
            }
            _ctx.FillGeometry(geo, Brush(fillCol));
            // 顶部水平连线
            _ctx.DrawLine(p1, p2, Brush(lineCol), outW);
        }
        // 端点处垂直向上的短竖线
        if (drawA && float.IsFinite(stemA))
        {
            float sx = Math.Clamp(stemA, minX, maxX);
            _ctx.DrawLine(T(sx, y), T(sx, topY), Brush(lineCol), outW);
        }
        if (drawB && float.IsFinite(stemB))
        {
            float sx = Math.Clamp(stemB, minX, maxX);
            _ctx.DrawLine(T(sx, y), T(sx, topY), Brush(lineCol), outW);
        }

        // 端点圆点：闭 = 实心 ●；开 = 空心 ○（白底遮挡轴线）
        float localR = MathF.Max(4.5f, s.Width * 1.6f);
        float rr = localR * scale;
        void Endpoint(float xLocal, bool closed)
        {
            var c = T(Math.Clamp(xLocal, minX, maxX), y);
            if (closed)
            {
                _ctx.FillEllipse(new Ellipse(c, rr, rr), Brush(baseCol));
            }
            else
            {
                _ctx.FillEllipse(new Ellipse(c, rr, rr), Brush(Axis2PaperWhite));
                _ctx.DrawEllipse(new Ellipse(c, rr, rr), Brush(baseCol),
                    MathF.Max(1.5f * ui, lineW * 0.85f));
            }
        }
        if (drawA) Endpoint(xA, s.NumberLineFiniteEndpointClosed(true));
        if (drawB) Endpoint(xB, s.NumberLineFiniteEndpointClosed(false));
    }
}
