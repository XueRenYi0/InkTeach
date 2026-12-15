// [职责] PDF 导出专项 E2E（2026-12-15 回归）：荧光笔缺墨、无批注误报、旋转页、页外墨迹回编/再导出。
// [测试] --pdftest

using System;
using System.Collections.Generic;
using System.IO;
using InkEngine;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 沿笔迹**中心线**逐点验墨：每个采样点的 5×5 邻域里都必须有墨。
    /// 荧光笔的轮廓填充在端帽处会被自己的圆抵消出一个白色月牙，月牙正好压在中心线上；
    /// 只数“粉像素总数”看不出来，这里按几何位置抓。
    /// </summary>
    private static int PdfCenterlineGaps(byte[] bgra, int w, int h,
                                         IReadOnlyList<InkPoint> pts, in RectF pageRect,
                                         Func<byte, byte, byte, bool> ink)
    {
        if (bgra == null || w <= 0 || h <= 0 || pts == null || pts.Count == 0) return 0;
        float rw = pageRect.MaxX - pageRect.MinX, rh = pageRect.MaxY - pageRect.MinY;
        if (rw <= 0f || rh <= 0f) return pts.Count;

        int gaps = 0;
        foreach (var p in pts)
        {
            int cx = (int)MathF.Round((p.X - pageRect.MinX) / rw * (w - 1));
            int cy = (int)MathF.Round((p.Y - pageRect.MinY) / rh * (h - 1));
            bool hit = false;
            for (int dy = -2; dy <= 2 && !hit; dy++)
                for (int dx = -2; dx <= 2 && !hit; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || x >= w || y < 0 || y >= h) continue;
                    int o = (y * w + x) * 4;
                    if (ink(bgra[o + 2], bgra[o + 1], bgra[o])) hit = true;
                }
            if (!hit) gaps++;
        }
        return gaps;
    }

    /// <summary>
    /// ⑳ 荧光笔/压感笔：**半透明带子和端帽不能缺墨**（2026-12-15 用户报的"导回以后荧光笔丢墨"）。
    ///
    /// 根因是矢量轮廓的端帽圆和笔身进了同一条 path，两段绕向相反，
    /// 非零填充把重叠区抵消成白色月牙（PDFium / WPS 都按规范画，只有 D2D 现场看不出来）。
    /// 这里沿笔迹中心线逐点验墨（只看粉像素总数抓不到这种缺口）。
    /// 同时验 B 层回编：Tool / 半透明 alpha / 宽度 / 压感标记都要原样回来。
    /// </summary>
    private void PdfTestPhaseHighlighter(string src, string dir,
                                         Action<string, bool, string> check)
    {
        string outPdf = Path.Combine(dir, "highlighter.pdf");
        if (DocView.IsOpen) CloseDocument();
        if (BoardOn) SetBoardFromUi(false);
        if (PassThrough) SetPassThroughFromUi(false);
        Doc.ResetToSinglePage();
        Doc.ClearHistory();

        string err = OpenPdfDocument(src);
        if (err != null) { check("⑳ 荧光笔：打开样张", false, err); return; }

        var p = DocView.At(0).Rect;
        float y0 = p.MinY + 900f;
        var hl = new Stroke
        {
            Tool = Tool.Highlighter, Kind = StrokeKind.Freehand,
            Color = new Color4(1f, 0.20f, 0.20f, 0.32f),
            Width = 60f, HasPressure = false,
        };
        // 手抖的横划：宽笔迹的逐点轮廓会在端帽处和圆互相抵消，
        // 屏幕（D2D 描边）看不出来，导出的 PDF 上就是一个白色月牙。
        for (int i = 0; i <= 60; i++)
        {
            float x = p.MinX + 150f + i * 10f;
            float y = y0 + ((i % 3) - 1) * 3f;
            hl.AddPoint(x, y, 0.5f, i * 8);
        }
        Doc.AddStroke(hl);

        // 顺带验一条**变宽**笔迹（有压感）：走单条轮廓 + 半圆端帽那条路。
        var pen = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand, HasPressure = true,
            Color = new Color4(1f, 0f, 0f, 1f), Width = 14f,
        };
        for (int i = 0; i <= 40; i++)
        {
            float x = p.MinX + 150f + i * 12f;
            float y = p.MinY + 1200f + ((i % 2) * 8f - 4f);
            pen.AddPoint(x, y, 0.2f + 0.8f * (i % 5) / 4f, i * 8);
        }
        Doc.AddStroke(pen);

        bool ok = ExportPdfToFile(outPdf, 1, 1, 200, out err);
        check("⑳ 荧光笔/压感笔：导出成功", ok && File.Exists(outPdf), err ?? outPdf);
        if (!ok) return;

        int gaps = -1, penGaps = -1;
        int pink = 0, redPen = 0;
        if (Pdfium.Open(outPdf, out var doc, out var openErr) && doc.PageCount == 1)
        {
            try
            {
                const int rw = 2480, rh = 3508;
                var bgra = doc.RenderPage(0, rw, rh);
                bool IsPink(byte r, byte g, byte b)
                    => r > 235 && g < 235 && b < 235 && r - g > 10;
                bool IsRed(byte r, byte g, byte b)
                    => r > 180 && g < 110 && b < 110;
                pink = PdfCountPixels(bgra, rw, rh, IsPink);
                redPen = PdfCountPixels(bgra, rw, rh, IsRed);
                gaps = PdfCenterlineGaps(bgra, rw, rh, hl.Points, p, IsPink);
                penGaps = PdfCenterlineGaps(bgra, rw, rh, pen.Points, p, IsRed);
            }
            finally { doc.Dispose(); }
        }
        check("⑳ 荧光笔：A 层中心线不断墨", pink > 4000 && gaps == 0,
              openErr ?? $"粉色={pink}px，中心线缺墨点={gaps}/{hl.Points.Count}");
        check("⑳ 压感笔：A 层端帽也不缺墨", redPen > 300 && penGaps == 0,
              openErr ?? $"红={redPen}px，中心线缺墨点={penGaps}/{pen.Points.Count}");

        if (DocView.IsOpen) CloseDocument();
        err = OpenPdfDocument(outPdf);
        var restored = err == null
            ? Doc.Strokes.Find(s => s.Tool == Tool.Highlighter)
            : null;
        var restoredPen = err == null
            ? Doc.Strokes.Find(s => s.Tool == Tool.Pen && s.HasPressure)
            : null;
        bool bOk = restored != null
                && MathF.Abs(restored.Color.A - 0.32f) < 0.02f
                && MathF.Abs(restored.Width - 60f) < 0.5f
                && restoredPen != null && MathF.Abs(restoredPen.Width - 14f) < 0.5f;
        check("⑳ 回编：荧光笔半透明/宽度 + 压感标记都保留", bOk,
              err ?? (restored == null ? "没恢复出荧光笔"
                    : restoredPen == null ? "没恢复出压感笔"
                    : $"hl alpha={restored.Color.A:F2} width={restored.Width:F1}，"
                      + $"pen width={restoredPen.Width:F1} pressure={restoredPen.HasPressure}"));
        if (DocView.IsOpen) CloseDocument();
    }

    /// <summary>
    /// ㉑ 旋转页（扫描件常见 /Rotate 90）：导出后不能转两遍 / 长宽比错。
    /// 根因是克隆原页会把 /Rotate 带过去，而 PDFium 整页栅格已经是旋转后的方向。
    /// </summary>
    private void PdfTestPhaseRotated(string dir, Action<string, bool, string> check)
    {
        string src = Path.Combine(dir, "rot-src.pdf");
        string outPdf = Path.Combine(dir, "rot-out.pdf");
        using (var doc = new PdfDocument())
        {
            var pg = doc.AddPage();
            pg.Width = XUnit.FromPoint(595);
            pg.Height = XUnit.FromPoint(842);
            pg.Rotate = 90;
            using var g = XGraphics.FromPdfPage(pg);
            g.DrawRectangle(new XPen(XColors.Black, 2), 40, 40, 180, 90);
            g.DrawLine(new XPen(XColors.Blue, 2), 40, 200, 420, 200);
            doc.Save(src);
        }

        if (DocView.IsOpen) CloseDocument();
        if (BoardOn) SetBoardFromUi(false);
        if (PassThrough) SetPassThroughFromUi(false);
        Doc.ResetToSinglePage();
        Doc.ClearHistory();
        string err = OpenPdfDocument(src);
        if (err != null) { check("㉑ 旋转页：打开样张", false, err); return; }
        var r = DocView.At(0).Rect;
        float rw = r.MaxX - r.MinX, rh = r.MaxY - r.MinY;
        bool landscape = rw > rh;
        Doc.AddStroke(PdfTestPen(r.MinX + 100f, r.MinY + 120f, new Color4(1f, 0f, 0f, 1f)));

        bool ok = ExportPdfToFile(outPdf, 1, 1, 200, out err);
        if (!ok) { check("㉑ 旋转页：导出成功", false, err); return; }

        bool pageOk = false;
        float pw = 0f, ph = 0f;
        int rot = -1;
        using (var exp = PdfSharp.Pdf.IO.PdfReader.Open(outPdf, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
        {
            var pg = exp.Pages[0];
            rot = pg.Rotate;
            pw = (float)pg.Width.Point;
            ph = (float)pg.Height.Point;
            pageOk = pg.Rotate == 0 && MathF.Abs(pw - 842f) <= 2f && MathF.Abs(ph - 595f) <= 2f;
        }
        check("㉑ 旋转页：导出页 0° 且是横向尺寸", landscape && pageOk,
              $"源显示={rw:F0}x{rh:F0}（横向={landscape}），导出页 Rotate={rot} {pw:F1}x{ph:F1}");

        int redN = 0;
        float cx = -1f, cy = -1f;
        if (Pdfium.Open(outPdf, out var doc2, out var openErr) && doc2.PageCount == 1)
        {
            try
            {
                const int w = 1684, h = 1190;
                var bgra = doc2.RenderPage(0, w, h);
                double sx = 0, sy = 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int o = (y * w + x) * 4;
                        byte b = bgra[o], g = bgra[o + 1], rr = bgra[o + 2];
                        if (rr > 180 && g < 110 && b < 110) { redN++; sx += x; sy += y; }
                    }
                if (redN > 0) { cx = (float)(sx / redN); cy = (float)(sy / redN); }
            }
            finally { doc2.Dispose(); }
        }
        bool redTopLeft = redN > 200 && cx < 1684 * 0.5f && cy < 1190 * 0.5f;
        check("㉑ 旋转页：A 层墨迹方向正确（落在左上）", redTopLeft,
              $"红={redN}px，重心=({cx:F0},{cy:F0})");

        if (DocView.IsOpen) CloseDocument();
        err = OpenPdfDocument(outPdf);
        bool bOk = err == null && DocView.Count == 1 && Doc.Strokes.Count == 1
                && PdfRenderIsCleanBase && string.IsNullOrEmpty(PdfNoteLoadReason);
        check("㉑ 旋转页：B 层回编（干净底页/无报错）", bOk,
              err ?? $"页={DocView.Count} 对象={Doc.Strokes.Count} 底页={PdfRenderIsCleanBase} 原因={PdfNoteLoadReason}");
        if (DocView.IsOpen) CloseDocument();
    }

    /// <summary>
    /// ⑲ 页外墨迹的多页导出回编：扩展过 MediaBox 的干净底页和 manifest 必须仍能对上，
    /// 恢复出的 Stroke 要能被橡皮擦命中。
    /// </summary>
    private void PdfTestBleedReopen(string outPdf, Action<string, bool, string> check)
    {
        if (DocView.IsOpen) CloseDocument();
        string err = OpenPdfDocument(outPdf);
        bool openOk = err == null && DocView.Count == 2 && PdfRenderIsCleanBase;
        check("⑲ 页外墨迹：多页导出后可回编", openOk,
              err ?? $"页={DocView.Count} 底页={PdfRenderIsCleanBase} 原因={PdfNoteLoadReason}");
        if (!openOk)
        {
            if (DocView.IsOpen) CloseDocument();
            return;
        }

        int restored = Doc.Strokes.Count;
        var rp = DocView.At(0).Rect;
        // 恢复后的笔迹坐标必须回到“原始页”，不能把扩展页左边当页内：
        // MediaBox 左边的白边宽度 / 整页宽度 = 原始页左边在画布里的偏移。
        float pageLeft = rp.MinX;
        using (var exp = PdfSharp.Pdf.IO.PdfReader.Open(outPdf,
                   PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
        {
            var mb = exp.Pages[0].MediaBoxReadOnly;
            float mediaW = (float)(mb.X2 - mb.X1);
            if (mediaW > 1f) pageLeft = rp.MinX + (rp.MaxX - rp.MinX) * (float)-mb.X1 / mediaW;
        }
        bool inMargin = restored == 1 && Doc.Strokes[0].Points.Count > 0
                     && Doc.Strokes[0].Points[0].X < pageLeft - 1f;
        check("⑲ 页外墨迹：回编笔迹仍在原页左边",
              inMargin,
              $"restored={restored}, x={(restored == 1 ? Doc.Strokes[0].Points[0].X : -1f):F1}, 原页左边={pageLeft:F1}");

        // **回编之后再导出**：源页 MediaBox 已经带上一轮白边，若坐标系不补原点，
        // 墨迹会整体平移一个白边宽度（2026-12-15 实测 20pt）。这里用 PDF 绝对值对。
        string againPdf = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(outPdf) ?? ".",
                                                 "overflow-out-again.pdf");
        float beforeX = PdfRedAbsX(outPdf, 0), beforeY = PdfRedAbsY(outPdf, 0);
        bool reexport = ExportPdfToFile(againPdf, 1, DocView.Count, 200, out string againErr);
        float afterX = PdfRedAbsX(againPdf, 0), afterY = PdfRedAbsY(againPdf, 0);
        check("⑲ 页外墨迹：回编后再导出红笔不偏移",
              reexport && beforeY > 0f && afterY > 0f
              && MathF.Abs(afterX - beforeX) < 2f && MathF.Abs(afterY - beforeY) < 2f,
              againErr ?? $"首次=({beforeX:F1},{beforeY:F1}) 再导出=({afterX:F1},{afterY:F1}) reexport={reexport}");

        var mid = restored == 1 && Doc.Strokes[0].Points.Count > 0
                ? Doc.Strokes[0].Points[Doc.Strokes[0].Points.Count / 2]
                : default;
        int hit = Doc.EraseAt(mid.X, mid.Y, 60f);
        int remaining = Doc.Strokes.Count;
        check("⑲ 页外墨迹：橡皮擦可删除恢复的批注",
              restored == 1 && hit > 0 && remaining == 0,
              $"restored={restored}, hit={hit}, remaining={remaining}");
        if (DocView.IsOpen) CloseDocument();
    }

    /// <summary>导出 PDF 里红色墨迹重心的绝对 PDF 坐标（页原点 = MediaBox 左下角）。</summary>
    private static float PdfRedAbsX(string pdf, int page)
    {
        var c = PdfRedAbs(pdf, page);
        return c.N > 0 ? c.X : -1f;
    }

    private static float PdfRedAbsY(string pdf, int page)
    {
        var c = PdfRedAbs(pdf, page);
        return c.N > 0 ? c.Y : -1f;
    }

    private static (float X, float Y, int N) PdfRedAbs(string pdf, int page, int outW = 1200)
    {
        float mx1, my1, mx2, my2;
        using (var exp = PdfSharp.Pdf.IO.PdfReader.Open(pdf,
                   PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
        {
            var mb = exp.Pages[page].MediaBoxReadOnly;
            mx1 = (float)mb.X1; my1 = (float)mb.Y1;
            mx2 = (float)mb.X2; my2 = (float)mb.Y2;
        }
        if (!Pdfium.Open(pdf, out var doc, out _)) return (-1f, -1f, 0);
        try
        {
            var (pw, ph) = doc.Size(page);
            int outH = Math.Max(1, (int)MathF.Round(outW * ph / pw));
            var px = doc.RenderPage(page, outW, outH);
            int n = 0;
            double sx = 0, sy = 0;
            for (int y = 0; y < outH; y++)
                for (int x = 0; x < outW; x++)
                {
                    int o = (y * outW + x) * 4;
                    if (px[o + 2] > 170 && px[o + 1] < 110 && px[o] < 110)
                    {
                        n++; sx += x; sy += y;
                    }
                }
            if (n == 0) return (-1f, -1f, 0);
            float cx = (float)(sx / n) / outW, cy = (float)(sy / n) / outH;
            return (mx1 + cx * (mx2 - mx1), my2 - cy * (my2 - my1), n);
        }
        finally { doc.Dispose(); }
    }

}
