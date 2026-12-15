// [职责] PDF 导出页外墨迹：把页面 MediaBox / CropBox 扩到能装下页边的圈画与批注。
// [测试] --pdftest（⑲ 页外墨迹：左侧白边、多页回编、回编后再导出位置不偏）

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
    /// 计算页外墨迹需要扩展的 PDF 点边距。导出前先算一次并写入 plan，
    /// 这样 manifest 能记录“最终页面尺寸/原始页在扩展页中的位置”；
    /// 主 PDF 和内嵌干净底页也必须使用同一组边距，否则回编时尺寸校验会失败。
    /// 每边最多扩半页（AssignStrokesToPages 计算 InkBounds 时已先夹过一遍）。
    /// </summary>
    private static void ComputeInkBleed(PdfPagePlan plan)
    {
        plan.BleedL = plan.BleedR = plan.BleedT = plan.BleedB = 0f;
        if (plan.InkBounds.IsEmpty) return;

        float cw = RW(plan.CanvasRect), ch = RH(plan.CanvasRect);
        if (cw <= 0f || ch <= 0f) return;
        float kx = plan.PageW / cw, ky = plan.PageH / ch;

        float bl = Math.Max(0f, plan.CanvasRect.MinX - plan.InkBounds.MinX) * kx;
        float br = Math.Max(0f, plan.InkBounds.MaxX - plan.CanvasRect.MaxX) * kx;
        float bt = Math.Max(0f, plan.CanvasRect.MinY - plan.InkBounds.MinY) * ky;
        float bb = Math.Max(0f, plan.InkBounds.MaxY - plan.CanvasRect.MaxY) * ky;
        if (bl + br + bt + bb < 0.5f) return;

        float capX = plan.PageW * 0.5f, capY = plan.PageH * 0.5f;
        plan.BleedL = Math.Min(bl, capX);
        plan.BleedR = Math.Min(br, capX);
        plan.BleedT = Math.Min(bt, capY);
        plan.BleedB = Math.Min(bb, capY);
    }

    /// <summary>
    /// 把页面扩到能装下页外墨迹（2026-12-15 用户实测：“导出 PDF 内容少了一点”）。
    ///
    /// **只改 MediaBox / CropBox，不改任何内容坐标**：PDF 的坐标系是绝对的，
    /// 把左下角挪到负数就等于在左侧/下侧加白边，原页内容一个像素都不动。
    /// 上/右同理把右上角加大。XGraphics 在设置之前已经画完，所以不受
    /// “XGraphics 不支持非 0 原点 MediaBox”的限制。
    ///
    /// 不处理旋转页（`Rotate != 0` 已走栅格退化，坐标系方向不同）。
    /// </summary>
    private static void ApplyInkBleed(PdfPage page, PdfPagePlan plan)
    {
        if (page == null || page.Rotate != 0) return;
        if (plan.BleedL + plan.BleedR + plan.BleedT + plan.BleedB < 1e-3f) return;

        // 在页面**当前**的 MediaBox 基础上向外扩：回编后再导出时源页自带上一轮
        // 扩展过的 MediaBox（左下角可能是负数），从 -bleed 重算会把旧白边裁掉、
        // 又把内容整体挪偏。CropBox 同理各自按当前框扩。
        float x1 = 0f, y1 = 0f, x2 = (float)page.Width.Point, y2 = (float)page.Height.Point;
        if (page.HasMediaBox)
        {
            var mb = page.MediaBoxReadOnly;
            x1 = (float)mb.X1; y1 = (float)mb.Y1; x2 = (float)mb.X2; y2 = (float)mb.Y2;
        }
        page.MediaBox = new PdfRectangle(
            new XPoint(x1 - plan.BleedL, y1 - plan.BleedB),
            new XPoint(x2 + plan.BleedR, y2 + plan.BleedT));
        if (page.HasCropBox)
        {
            var cb = page.CropBox;
            page.CropBox = new PdfRectangle(
                new XPoint(cb.X1 - plan.BleedL, cb.Y1 - plan.BleedB),
                new XPoint(cb.X2 + plan.BleedR, cb.Y2 + plan.BleedT));
        }
    }
}
