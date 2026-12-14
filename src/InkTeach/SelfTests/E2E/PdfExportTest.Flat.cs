// [职责] 图片模式导出探针（--pdfflat）：真实文件或现造 N 页，打印用时/大小。
// [测试] --pdfflat

using System;
using System.Diagnostics;
using System.IO;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 图片模式导出探针（`--pdfflat [源PDF|页数] [dpi]`）：真实文件或现造 N 页、全页、
    /// 打印用时/大小。传数字（如 `--pdfflat 100 300`）时现场生成 100 页样本。
    /// 不判 PASS/FAIL，只把“100 页会不会慢/内存炸”的量级摆出来；默认 300 DPI。
    /// </summary>
    internal void PdfFlatProbe(string sourcePath, int dpi)
    {
        Console.WriteLine();
        Console.WriteLine("=== 图片模式导出探针（--pdfflat） ===");
        if (dpi != 300) dpi = 200;

        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-pdfflat-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);

        string src = sourcePath;
        if (!string.IsNullOrEmpty(sourcePath) && int.TryParse(sourcePath, out int genPages) && genPages > 0)
        {
            genPages = Math.Min(genPages, 500);
            src = Path.Combine(dir, $"sample-{genPages}p.pdf");
            MakePdfExportSampleN(src, genPages);
        }
        if (string.IsNullOrEmpty(src) || !File.Exists(src))
        {
            Console.WriteLine("  FAIL：文件不存在（用法：--pdfflat <源PDF|页数> [200|300]）");
            try { Directory.Delete(dir, recursive: true); } catch { /* 清理 */ }
            _quit = true;
            return;
        }

        string outPdf = Path.Combine(dir, "flat.pdf");
        string oldRoot = DocStore.RootOverride;
        bool oldWorker = DocView.UseWorker;
        bool oldPageWorker = DocPageWorker;
        DocStore.RootOverride = Path.Combine(dir, "docstore");
        DocView.UseWorker = false;
        DocPageWorker = false;
        try
        {
            if (DocView.IsOpen) CloseDocument();
            string err = OpenPdfDocument(Path.GetFullPath(src));
            if (err != null) { Console.WriteLine("  FAIL：打开 " + err); return; }

            int pages = DocView.Count;
            var r = DocView.At(0).Rect;
            Doc.AddStroke(PdfTestPen(r.MinX + 60, r.MinY + 120, new Color4(1f, 0f, 0f, 1f)));

            var sw = Stopwatch.StartNew();
            bool ok = ExportPdfToFile(outPdf, 1, pages, dpi, out err, flatten: true);
            sw.Stop();
            long size = File.Exists(outPdf) ? new FileInfo(outPdf).Length : 0;
            Console.WriteLine($"  导出：{(ok ? "成功" : "失败：" + err)}");
            Console.WriteLine($"  页数={pages} DPI={dpi} 用时={sw.ElapsedMilliseconds}ms "
                              + $"平均={sw.ElapsedMilliseconds / Math.Max(1, pages)}ms/页 大小={size / 1024}KB");

            if (ok)
            {
                CloseDocument();
                err = OpenPdfDocument(outPdf);
                Console.WriteLine($"  回开：{(err ?? "成功")} 页={DocView.Count} 可编辑对象={Doc.Strokes.Count}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("  FAIL：异常 " + ex.Message);
        }
        finally
        {
            if (DocView.IsOpen) CloseDocument();
            DocStore.RootOverride = oldRoot;
            DocView.UseWorker = oldWorker;
            DocPageWorker = oldPageWorker;
            try { Directory.Delete(dir, recursive: true); } catch { /* 探针清理失败不影响结果 */ }
        }
        _quit = true;
    }
}
