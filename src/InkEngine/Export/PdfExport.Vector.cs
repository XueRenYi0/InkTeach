// [职责] PDF 导出的矢量墨迹：等宽描边 / 变宽单条轮廓 + 半圆端帽。
// [测试] --pdftest

using System.Numerics;
using PdfSharp.Drawing;
using Vortice.Mathematics;

namespace InkEngine;

public partial class InkEngine
{
    private sealed class PdfVectorShape
    {
        public XGraphicsPath Path;
        /// <summary>非空 = 填充（压感/笔锋的变宽轮廓、单点圆点）。</summary>
        public XSolidBrush Brush;
        /// <summary>非空 = 描边（等宽笔迹，见下面的说明）。</summary>
        public XPen Pen;
    }

    /// <summary>
    /// 把一页里的自由笔迹写成 PDF 矢量路径。两条路：
    /// <list type="bullet">
    /// <item>**等宽笔迹**（荧光笔、鼠标笔、压感关掉的笔）→ 直接 `DrawPath` 描边：
    ///   PDF 的圆头端帽/圆角拐角就是 D2D 那一套，半透明也只在一次绘制里混合一次。
    ///   2026-12-15 用户报的“导回以后荧光笔丢墨”就是轮廓填充在端帽处把圆和笔身
    ///   互相抵消出一个白色月牙；描边没有这个问题，文件也更小。</item>
    /// <item>**变宽笔迹**（有压感 / 收笔笔锋）→ 逐点半宽生成**一条闭合轮廓**：
    ///   端帽用半圆接进轮廓里，不再单独追加两个整圆（整圆与笔身绕向相反，
    ///   非零填充会把重叠区抵消掉）。</item>
    /// </list>
    /// 返回 false = 画不了（调用方整页退高清层，不会出现“一半矢量一半位图”的半成品）。
    /// </summary>
    private static bool DrawVectorStrokes(XGraphics gfx, PdfPagePlan plan, float kx, float ky)
    {
        var shapes = new List<PdfVectorShape>();
        try
        {
            float kScale = (kx + ky) * 0.5f;
            foreach (var s in plan.VectorStrokes)
                BuildVectorShapes(s, plan.CanvasRect, kx, ky, kScale,
                                  plan.DrawOffsetX, plan.DrawOffsetY, shapes);
            foreach (var sh in shapes)
            {
                if (sh.Pen != null) gfx.DrawPath(sh.Pen, sh.Path);
                else gfx.DrawPath(sh.Brush, sh.Path);
            }
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PDF 导出] 矢量笔迹失败，整页墨迹退高清层：" + ex.Message);
            return false;
        }
        finally
        {
            // XGraphicsPath / XSolidBrush / XPen 在 PDFsharp Core 里都是纯托管对象，不需要 Dispose
            shapes.Clear();
        }
    }

    private static void BuildVectorShapes(Stroke s, in RectF rect,
                                          float kx, float ky, float kScale,
                                          float offsetX, float offsetY,
                                          List<PdfVectorShape> shapes)
    {
        var pts = s.Points;
        if (pts.Count == 0) return;

        // 荧光笔等半透明颜色：PDF 的 alpha 与 D2D 的直通 alpha 同口径。
        int a = Math.Clamp((int)MathF.Round(s.Color.A * 255f), 0, 255);
        int cr = Math.Clamp((int)MathF.Round(s.Color.R * 255f), 0, 255);
        int cg = Math.Clamp((int)MathF.Round(s.Color.G * 255f), 0, 255);
        int cb = Math.Clamp((int)MathF.Round(s.Color.B * 255f), 0, 255);
        var color = XColor.FromArgb(a, cr, cg, cb);
        var brush = new XSolidBrush(color);

        // 每个点先过 s.Transform（移动/缩放/旋转过的笔迹），再换到 PDF 页坐标。
        var pagePts = new Vector2[pts.Count];
        for (int i = 0; i < pts.Count; i++)
        {
            var w = Vector2.Transform(new Vector2(pts[i].X, pts[i].Y), s.Transform);
            pagePts[i] = new Vector2((w.X - rect.MinX) * kx + offsetX,
                                     (w.Y - rect.MinY) * ky + offsetY);
        }

        float m11 = s.Transform.M11, m12 = s.Transform.M12;
        float m21 = s.Transform.M21, m22 = s.Transform.M22;
        float sx = MathF.Sqrt(m11 * m11 + m12 * m12);
        float sy = MathF.Sqrt(m21 * m21 + m22 * m22);
        float localScale = MathF.Max(0.01f, (sx + sy) * 0.5f);
        float halfScale = localScale * kScale;

        if (s.RendersAsDot)
        {
            var dotPath = new XGraphicsPath();
            float r = MathF.Max(0.35f, s.DotRadius() * halfScale);
            dotPath.AddEllipse(pagePts[0].X - r, pagePts[0].Y - r, r * 2f, r * 2f);
            shapes.Add(new PdfVectorShape { Path = dotPath, Brush = brush });
            return;
        }

        var runs = PdfInkRuns.Visible(s);
        if (runs.Count == 0) return;

        // 这一笔是不是**逐点变宽**：只有“压感真的开着”或“收笔笔锋生效”才是。
        // 荧光笔按约定永远忽略压感（见 Input/Engine.ShapeTools），所以必然走等宽描边。
        float[] taper = StrokeTaper.Factors(s);
        bool variable = !s.ExactPolyline
                     && (taper != null || (s.HasPressure && PressureWidth.Enabled));

        // 单点段（像素橡皮擦剩下的孤立点）：统一用实心圆补，别塞进描边路径。
        XGraphicsPath dots = null;
        if (!variable)
            AppendUniformShapes(s, runs, pagePts, color, localScale * kScale, ref dots, shapes);
        else
            AppendVariableShapes(s, taper, runs, pagePts, brush, halfScale, ref dots, shapes);

        if (dots != null)
            shapes.Add(new PdfVectorShape { Path = dots, Brush = brush });
    }

    /// <summary>等宽笔迹：一条描边路径（圆头端帽 + 圆角拐角），多个可见段放在同一 path 里只混合一次。</summary>
    private static void AppendUniformShapes(Stroke s, List<(int start, int end)> runs,
                                            Vector2[] pagePts, XColor color, float scale,
                                            ref XGraphicsPath dots, List<PdfVectorShape> shapes)
    {
        float full = MathF.Max(0.35f, s.Width * scale);
        float half = full * 0.5f;
        XGraphicsPath strokePath = null;
        foreach (var (start, end) in runs)
        {
            if (end <= start) { AppendDot(ref dots, pagePts, start, half); continue; }
            strokePath ??= new XGraphicsPath();
            strokePath.StartFigure();
            strokePath.AddLine(Pt(pagePts[start]), Pt(pagePts[start + 1]));
            for (int i = start + 2; i <= end; i++)
                strokePath.AddLine(Pt(pagePts[i - 1]), Pt(pagePts[i]));
        }
        if (strokePath == null) return;
        shapes.Add(new PdfVectorShape
        {
            Path = strokePath,
            Pen = new XPen(color, full)
            {
                LineCap = XLineCap.Round,
                LineJoin = XLineJoin.Round,
            },
        });
    }

    /// <summary>变宽笔迹：每一段可见点生成一条闭合轮廓（端帽是半圆，不再追加整圆）。</summary>
    private static void AppendVariableShapes(Stroke s, float[] taper,
                                             List<(int start, int end)> runs, Vector2[] pagePts,
                                             XSolidBrush brush, float halfScale,
                                             ref XGraphicsPath dots, List<PdfVectorShape> shapes)
    {
        var ribbon = new XGraphicsPath { FillMode = XFillMode.Winding };
        bool any = false;
        foreach (var (start, end) in runs)
            if (AppendRibbonRun(s, taper, start, end, pagePts, halfScale, ribbon, ref dots))
                any = true;
        if (any)
            shapes.Add(new PdfVectorShape { Path = ribbon, Brush = brush });
    }

    private static bool AppendRibbonRun(Stroke s, float[] taper, int start, int end,
                                        Vector2[] pagePts, float halfScale,
                                        XGraphicsPath ribbon, ref XGraphicsPath dots)
    {
        int n = end - start + 1;
        if (n <= 1)
        {
            AppendDot(ref dots, pagePts, start, HalfAt(s, taper, start, halfScale));
            return false;
        }

        float Ang(int idx)
        {
            int ia = idx > start ? idx - 1 : idx;
            int ib = idx < end ? idx + 1 : idx;
            float dx = pagePts[ib].X - pagePts[ia].X;
            float dy = pagePts[ib].Y - pagePts[ia].Y;
            if (MathF.Abs(dx) + MathF.Abs(dy) < 1e-5f) return 0f;
            return MathF.Atan2(dy, dx) * (180f / MathF.PI);
        }

        var left = new XPoint[n];
        var right = new XPoint[n];
        for (int i = 0; i < n; i++)
        {
            int idx = start + i;
            int ia = i > 0 ? idx - 1 : idx;
            int ib = i < n - 1 ? idx + 1 : idx;
            float dx = pagePts[ib].X - pagePts[ia].X;
            float dy = pagePts[ib].Y - pagePts[ia].Y;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 1e-4f) { dx = 1f; dy = 0f; len = 1f; }
            dx /= len; dy /= len;
            float nx = -dy, ny = dx;
            float hw = HalfAt(s, taper, idx, halfScale);
            left[i] = new XPoint(pagePts[idx].X + nx * hw, pagePts[idx].Y + ny * hw);
            right[i] = new XPoint(pagePts[idx].X - nx * hw, pagePts[idx].Y - ny * hw);
        }

        float h0 = HalfAt(s, taper, start, halfScale);
        float h1 = HalfAt(s, taper, end, halfScale);
        ribbon.StartFigure();
        // 起点半圆：从 right 绕到 left（走背面）；终点半圆：从 left 绕到 right（走前方）。
        ribbon.AddArc(new XRect(pagePts[start].X - h0, pagePts[start].Y - h0,
                                h0 * 2f, h0 * 2f), Ang(start) - 90f, -180f);
        for (int i = 1; i < n; i++) ribbon.AddLine(left[i - 1], left[i]);
        ribbon.AddArc(new XRect(pagePts[end].X - h1, pagePts[end].Y - h1,
                                h1 * 2f, h1 * 2f), Ang(end) + 90f, -180f);
        for (int i = n - 2; i >= 0; i--) ribbon.AddLine(right[i + 1], right[i]);
        ribbon.CloseFigure();
        return true;
    }

    private static float HalfAt(Stroke s, float[] taper, int i, float halfScale)
    {
        float k = taper != null && i < taper.Length ? taper[i] : 1f;
        return MathF.Max(0.35f, s.HalfWidthAt(i) * k * halfScale);
    }

    private static void AppendDot(ref XGraphicsPath dots, Vector2[] pagePts, int idx, float r)
    {
        dots ??= new XGraphicsPath();
        dots.AddEllipse(pagePts[idx].X - r, pagePts[idx].Y - r, r * 2f, r * 2f);
    }

    private static XPoint Pt(Vector2 v) => new(v.X, v.Y);
}
