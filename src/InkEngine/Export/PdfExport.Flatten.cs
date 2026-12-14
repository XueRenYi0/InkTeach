// [职责] 图片模式（压平只读）PDF 导出：每页原页 + 墨迹合成 JPEG。
// [测试] --pdftest

using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace InkEngine;

public partial class InkEngine
{
    /// <summary>
    /// 图片模式：把每页“原页 + 墨迹”合成一张 JPEG 图片，生成只读 PDF。
    /// **不写 `.inkb`、不写底页、不写注释**：这是给打印/老软件/发给学生的压平版。
    /// </summary>
    private void WriteFlattenedPdf(string outputPath, List<PdfPagePlan> plans, int dpi)
    {
        using var output = new PdfDocument();
        output.Info.Title = Path.GetFileNameWithoutExtension(outputPath);
        output.Info.Creator = "InkTeach";

        var keepAlive = new List<IDisposable>();
        try
        {
            for (int i = 0; i < plans.Count; i++)
            {
                var plan = plans[i];
                ShowToast($"正在导出图片 PDF {i + 1}/{plans.Count}…", 30000);
                // 100 页 300 DPI 要几十秒：每页刷一次进度并处理消息，
                // 否则窗口会被系统判成“未响应”（灰屏/假死）。
                RenderAll();
                DrainMessages();

                double px = Math.Max(1, Math.Round(plan.PageW / 72.0 * dpi));
                double py = Math.Max(1, Math.Round(plan.PageH / 72.0 * dpi));
                long cap = Pdfium.MaxPagePixels;
                if (px * py > cap)
                {
                    double k = Math.Sqrt(cap / (px * py));
                    px = Math.Max(1, Math.Round(px * k));
                    py = Math.Max(1, Math.Round(py * k));
                }
                int w = (int)px, h = (int)py;
                var baseBgra = _pdfDoc?.RenderPage(plan.SourceIndex, w, h);
                if (baseBgra == null)
                    throw new InvalidOperationException($"第 {plan.SourceIndex + 1} 页渲染失败");

                CompositePageInk(baseBgra, w, h, plan, dpi);

                var jpg = JpegWriter.EncodeBgraOverWhite(baseBgra, w, h, 90);
                if (jpg == null) throw new InvalidOperationException("JPEG 编码失败");
                var ms = new MemoryStream(jpg);
                keepAlive.Add(ms);
                var img = XImage.FromStream(ms);
                keepAlive.Add(img);

                var page = output.AddPage();
                page.Width = XUnit.FromPoint(plan.PageW);
                page.Height = XUnit.FromPoint(plan.PageH);
                using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
                gfx.DrawImage(img, 0, 0, plan.PageW, plan.PageH);
            }

            string tmp = outputPath + ".tmp";
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            output.Save(tmp);
            File.Move(tmp, outputPath, overwrite: true);
        }
        finally
        {
            ClearToast();
            foreach (var d in keepAlive) d.Dispose();
        }
    }

    /// <summary>
    /// 把一页墨迹贴到整页底图上。墨迹按**页内墨迹外接框**离屏渲染，再按与矢量层
    /// 同一套 kx/ky 映射贴回；不能用整页 CanvasRect 渲染（100 页 300 DPI 会撞 12000px 上限）。
    /// </summary>
    private void CompositePageInk(byte[] baseBgra, int w, int h, PdfPagePlan plan, int dpi)
    {
        float kx = plan.PageW / RW(plan.CanvasRect);
        float ky = plan.PageH / RH(plan.CanvasRect);
        if (plan.Strokes.Count == 0 || _windows.Count == 0
            || plan.InkBounds.IsEmpty || kx <= 0f || ky <= 0f) return;

        float scale = dpi / 72f * kx;
        var ink = _windows[0].RenderCanvasInkToBgra(
            this, plan.InkBounds, plan.Strokes, scale, out int iw, out int ih);
        if (ink == null || iw <= 0 || ih <= 0) return;

        int ox = (int)Math.Round((plan.InkBounds.MinX - plan.CanvasRect.MinX) * kx * dpi / 72.0);
        int oy = (int)Math.Round((plan.InkBounds.MinY - plan.CanvasRect.MinY) * ky * dpi / 72.0);
        int destW = Math.Max(1, (int)Math.Round(RW(plan.InkBounds) * kx * dpi / 72.0));
        int destH = Math.Max(1, (int)Math.Round(RH(plan.InkBounds) * ky * dpi / 72.0));
        for (int y = 0; y < destH; y++)
        {
            int dy = oy + y;
            if (dy < 0 || dy >= h) continue;
            int sy = destH == ih ? y : (int)((long)y * ih / destH);
            int row = dy * w * 4, irow = sy * iw * 4;
            for (int x = 0; x < destW; x++)
            {
                int dx = ox + x;
                if (dx < 0 || dx >= w) continue;
                int sx = destW == iw ? x : (int)((long)x * iw / destW);
                int o = row + dx * 4, io = irow + sx * 4;
                int a = ink[io + 3];
                if (a == 0) continue;
                int inv = 255 - a;
                baseBgra[o + 0] = (byte)Math.Min(255, ink[io + 0] + baseBgra[o + 0] * inv / 255);
                baseBgra[o + 1] = (byte)Math.Min(255, ink[io + 1] + baseBgra[o + 1] * inv / 255);
                baseBgra[o + 2] = (byte)Math.Min(255, ink[io + 2] + baseBgra[o + 2] * inv / 255);
                baseBgra[o + 3] = 255;
            }
        }
    }
}
