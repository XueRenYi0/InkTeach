// [职责] PDF 导出页外墨迹：把页面 MediaBox / CropBox 扩到能装下页边的圈画与批注。
// [测试] --pdftest（⑲ 页外墨迹：页面扩出左侧白边且红笔渲染出来）

using System;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Vortice.Mathematics;

namespace InkEngine;

public partial class InkEngine
{
    /// <summary>两个画布矩形求交（空交返回的空矩形交给调用方判 IsEmpty）。</summary>
    private static RectF Intersect(in RectF a, in RectF b)
        => new()
        {
            MinX = Math.Max(a.MinX, b.MinX), MinY = Math.Max(a.MinY, b.MinY),
            MaxX = Math.Min(a.MaxX, b.MaxX), MaxY = Math.Min(a.MaxY, b.MaxY),
        };

    /// <summary>
    /// 把页面扩到能装下页外墨迹（2026-12-15 用户实测：“导出 PDF 内容少了一点”）。
    ///
    /// **只改 MediaBox / CropBox，不改任何内容坐标**：PDF 的坐标系是绝对的，
    /// 把左下角挪到负数就等于在左侧/下侧加白边，原页内容一个像素都不动。
    /// 上/右同理把右上角加大。XGraphics 在设置之前已经画完，所以不受
    /// “XGraphics 不支持非 0 原点 MediaBox”的限制。
    ///
    /// 不处理旋转页（`Rotate != 0` 已走栅格退化，坐标系方向不同）；
    /// 每边最多扩半页（AssignStrokesToPages 计算 InkBounds 时已先夹过一遍）。
    /// </summary>
    private static void ApplyInkBleed(PdfPage page, PdfPagePlan plan)
    {
        if (page == null || plan.InkBounds.IsEmpty || page.Rotate != 0) return;
        float cw = RW(plan.CanvasRect), ch = RH(plan.CanvasRect);
        if (cw <= 0f || ch <= 0f) return;
        float kx = plan.PageW / cw, ky = plan.PageH / ch;

        float bl = Math.Max(0f, plan.CanvasRect.MinX - plan.InkBounds.MinX) * kx;
        float br = Math.Max(0f, plan.InkBounds.MaxX - plan.CanvasRect.MaxX) * kx;
        float bt = Math.Max(0f, plan.CanvasRect.MinY - plan.InkBounds.MinY) * ky;
        float bb = Math.Max(0f, plan.InkBounds.MaxY - plan.CanvasRect.MaxY) * ky;
        if (bl + br + bt + bb < 0.5f) return;

        float capX = plan.PageW * 0.5f, capY = plan.PageH * 0.5f;
        bl = Math.Min(bl, capX); br = Math.Min(br, capX);
        bt = Math.Min(bt, capY); bb = Math.Min(bb, capY);

        var box = new PdfRectangle(new XPoint(-bl, -bb),
                                   new XPoint(plan.PageW + br, plan.PageH + bt));
        page.MediaBox = box;
        if (page.HasCropBox) page.CropBox = box;
    }
}
