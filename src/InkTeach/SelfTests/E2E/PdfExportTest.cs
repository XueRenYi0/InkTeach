// [职责] PDF 批注导出专项 E2E：矢量页 + 墨迹层 + 内嵌可回编笔记（--pdftest）。
// [测试] --pdftest

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using InkEngine;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 造一份 3 页的测试 PDF：每页一个黑矩形 + 一条蓝线。
    /// 不写文字（PDFsharp Core 不保证字体解析），只验“矢量页还在 + 墨迹叠上去了”。
    /// </summary>
    private static void MakePdfExportSample(string path)
        => MakePdfExportSampleN(path, 3);

    /// <summary>造一份 N 页的测试 PDF（每页一个黑矩形 + 一条蓝线）。</summary>
    private static void MakePdfExportSampleN(string path, int pages)
    {
        using var doc = new PdfDocument();
        for (int i = 0; i < pages; i++)
        {
            var page = doc.AddPage();
            page.Width = XUnit.FromPoint(595);
            page.Height = XUnit.FromPoint(842);
            using var g = XGraphics.FromPdfPage(page);
            g.DrawRectangle(new XPen(XColors.Black, 2), 40, 40, 180 + (i % 5) * 20, 90);
            g.DrawLine(new XPen(XColors.Blue, 2), 40, 200, 420, 200);
        }
        doc.Save(path);
    }

    private static int PdfCountPixels(byte[] bgra, int w, int h, Func<byte, byte, byte, bool> match)
    {
        if (bgra == null || w <= 0 || h <= 0) return 0;
        int n = 0;
        for (int i = 0; i < w * h; i++)
        {
            int o = i * 4;
            if (match(bgra[o + 2], bgra[o + 1], bgra[o])) n++;   // BGRA
        }
        return n;
    }

    private static bool PdfHasPixel(byte[] bgra, int w, int h, Func<byte, byte, byte, bool> match)
        => PdfCountPixels(bgra, w, h, match) > 0;

    private static Stroke PdfTestPen(float x, float y, Color4 color)
    {
        var s = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand, Color = color, Width = 10f, HasPressure = false,
        };
        s.AddPoint(x, y, 0.5f, 0);
        s.AddPoint(x + 80f, y + 40f, 0.5f, 8);
        s.AddPoint(x + 160f, y + 20f, 0.5f, 16);
        return s;
    }

    private static Color4 PdfTestColor(Stroke s) => s.Color;

    /// <summary>
    /// 开发期出图：一页上放压感笔、荧光笔、普通线，导出后用 PDFium 重渲成 PNG。
    /// 用 `--pdfvisual` 跑，图在 `reports/pdfvisual/`，用来肉眼核对矢量笔迹的接头/笔锋。
    /// </summary>
    internal void PdfExportVisual(string outDir, string sourcePath = null)
    {
        Console.WriteLine();
        Console.WriteLine("=== PDF 导出出图（--pdfvisual） ===");
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-pdfvisual-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(outDir);
        string src = string.IsNullOrEmpty(sourcePath)
            ? Path.Combine(dir, "source.pdf")
            : Path.GetFullPath(sourcePath);
        string outPdf = Path.Combine(dir, "export.pdf");
        string oldRoot = DocStore.RootOverride;
        bool oldWorker = DocView.UseWorker;
        bool oldPageWorker = DocPageWorker;
        DocStore.RootOverride = Path.Combine(dir, "docstore");
        DocView.UseWorker = false;
        DocPageWorker = false;
        try
        {
            if (DocView.IsOpen) CloseDocument();
            if (string.IsNullOrEmpty(sourcePath)) MakePdfExportSample(src);
            string err = OpenPdfDocument(src);
            if (err != null) { Console.WriteLine("  打开失败：" + err); return; }
            var r = DocView.At(0).Rect;

            // 压感笔（起笔轻、中段重、收笔轻）
            var pen = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand, HasPressure = true,
                Color = new Color4(0.85f, 0.10f, 0.10f, 1f), Width = 9f,
            };
            for (int i = 0; i < 60; i++)
            {
                float t = i / 59f;
                pen.AddPoint(r.MinX + 70 + t * 330, r.MinY + 120 + MathF.Sin(t * 7f) * 45f,
                             0.15f + 0.8f * MathF.Sin(t * MathF.PI), i * 8);
            }
            Doc.AddStroke(pen);

            // 荧光笔（半透明宽笔）
            var hi = new Stroke
            {
                Tool = Tool.Highlighter, Kind = StrokeKind.Freehand,
                Color = new Color4(1f, 0.85f, 0.10f, 0.38f), Width = 36f,
            };
            for (int i = 0; i < 20; i++)
                hi.AddPoint(r.MinX + 80 + i * 18, r.MinY + 230, 0.5f, i * 10);
            Doc.AddStroke(hi);

            // 普通线（走高清层，验混合对象）
            var line = new Stroke
            {
                Tool = Tool.Line, Kind = StrokeKind.Line,
                Color = new Color4(0.10f, 0.25f, 0.85f, 1f), Width = 6f,
            };
            line.AddPoint(r.MinX + 90, r.MinY + 300, 1f, 0);
            line.AddPoint(r.MinX + 420, r.MinY + 380, 1f, 20);
            Doc.AddStroke(line);
            Console.WriteLine($"  对象={Doc.Strokes.Count}（压感笔/荧光笔/线）");
            foreach (var st in Doc.Strokes)
            {
                var wb = st.WorldBounds;
                Console.WriteLine($"    {st.Kind} {st.Tool} 宽={st.Width:F0} 点={st.Points.Count} "
                                + $"界={wb.MinX:F0},{wb.MinY:F0}..{wb.MaxX:F0},{wb.MaxY:F0} 空={wb.IsEmpty}");
            }

            if (!ExportPdfToFile(outPdf, 1, 1, 300, out err))
            {
                Console.WriteLine("  导出失败：" + err);
                return;
            }
            File.Copy(outPdf, Path.Combine(outDir, "export.pdf"), overwrite: true);

            if (Pdfium.Open(outPdf, out var doc, out err))
            {
                try
                {
                    var px = doc.RenderPage(0, 2480, 3508);
                    string png = Path.Combine(outDir, "export-300dpi.png");
                    using (var b = BgraToBitmap(px, 2480, 3508))
                        b.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                    Console.WriteLine($"  出图：{png}");
                }
                finally { doc.Dispose(); }
            }
            Console.WriteLine($"  PDF：{outPdf}");
        }
        finally
        {
            if (DocView.IsOpen) CloseDocument();
            Doc.ResetToSinglePage();
            Doc.ClearHistory();
            DocStore.RootOverride = oldRoot;
            DocView.UseWorker = oldWorker;
            DocPageWorker = oldPageWorker;
            try { Directory.Delete(dir, recursive: true); } catch { /* 出图后清理失败不影响 */ }
        }
        _quit = true;
    }

    /// <summary>只打开一份 PDF，打印页数/可编辑对象/回编失败原因（支持排障）。</summary>
    internal void PdfInspect(string path)
    {
        Console.WriteLine();
        Console.WriteLine("=== PDF 回编探针（--pdfinspect） ===");
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            Console.WriteLine("  FAIL：文件不存在");
            _quit = true;
            return;
        }
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-pdfinspect-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        string oldRoot = DocStore.RootOverride;
        bool oldWorker = DocView.UseWorker;
        bool oldPageWorker = DocPageWorker;
        DocStore.RootOverride = Path.Combine(dir, "docstore");
        DocView.UseWorker = false;
        DocPageWorker = false;
        try
        {
            if (DocView.IsOpen) CloseDocument();
            string err = OpenPdfDocument(path);
            Console.WriteLine($"  打开：{(err ?? "成功")}");
            if (err != null) return;
            Console.WriteLine($"  页数：{DocView.Count}");
            Console.WriteLine($"  可编辑对象：{Doc.Strokes.Count}");
            Console.WriteLine($"  渲染源：{PdfRenderSourceForTest}");
            Console.WriteLine($"  真实路径：{DocPath}");
            Console.WriteLine($"  干净底页：{PdfRenderIsCleanBase}");
            if (!string.IsNullOrEmpty(PdfNoteLoadReason))
                Console.WriteLine($"  回编未恢复原因：{PdfNoteLoadReason}");
        }
        catch (Exception ex)
        {
            Console.WriteLine("  FAIL：异常 " + ex.Message);
        }
        finally
        {
            if (DocView.IsOpen) CloseDocument();
            Doc.ResetToSinglePage();
            Doc.ClearHistory();
            DocStore.RootOverride = oldRoot;
            DocView.UseWorker = oldWorker;
            DocPageWorker = oldPageWorker;
            try { Directory.Delete(dir, recursive: true); } catch { /* 探针清理失败不影响结果 */ }
            _quit = true;
        }
    }

    /// <summary>
    /// 重复层回归：导出 → 回开 → 擦掉可编辑对象 → **重渲导出的 PDF 页面**。
    /// 如果页面内容里还烘着一层压平墨迹，擦完还能数到红色像素 = 用户看到的“移走下面还有一层”。
    /// </summary>
    internal void PdfExportDuplicateTest(string sourcePath = null)
    {
        Console.WriteLine();
        Console.WriteLine("=== PDF 导出重复层回归（--pdfduptest） ===");
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-pdfdup-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        string src = Path.Combine(dir, "source.pdf");
        string outPdf = Path.Combine(dir, "out.pdf");
        string oldRoot = DocStore.RootOverride;
        bool oldWorker = DocView.UseWorker;
        bool oldPageWorker = DocPageWorker;
        DocStore.RootOverride = Path.Combine(dir, "docstore");
        DocView.UseWorker = false;
        DocPageWorker = false;
        try
        {
            if (DocView.IsOpen) CloseDocument();
            if (string.IsNullOrEmpty(sourcePath)) MakePdfExportSample(src);
            else src = Path.GetFullPath(sourcePath);
            string err = OpenPdfDocument(src);
            if (err != null) { Console.WriteLine("  FAIL：打开源 PDF " + err); return; }
            var r = DocView.At(0).Rect;
            // 用洋红：真实试卷里几乎不会有，擦完后数它 = 0 就证明页面内容没残留。
            float x = r.MinX + 180, y = r.MinY + 520;
            Doc.AddStroke(PdfTestPen(x, y, new Color4(1f, 0f, 1f, 1f)));
            int lastPage = Math.Min(3, DocView.Count);
            if (!ExportPdfToFile(outPdf, 1, lastPage, 200, out err))
            {
                Console.WriteLine("  FAIL：导出 " + err);
                return;
            }
            CloseDocument();

            err = OpenPdfDocument(outPdf);
            if (err != null) { Console.WriteLine("  FAIL：回开 " + err); return; }
            int n0 = Doc.Strokes.Count;
            var p = DocView.At(0).Rect;
            float px = p.MinX + 180, py = p.MinY + 520;
            int hit = Doc.EraseAt(px, py, 60f);
            int n1 = Doc.Strokes.Count;
            // **验的是应用真正显示的渲染源**：普通 PDF 是 outPdf；回编导出 PDF 是干净底页。
            string renderSrc = PdfRenderSourceForTest;

            int magenta = 0;
            if (!string.IsNullOrEmpty(renderSrc)
                && Pdfium.Open(renderSrc, out var doc, out err) && doc.PageCount == lastPage)
            {
                try
                {
                    var bgra = doc.RenderPage(0, 1240, 1754);
                    magenta = PdfCountPixels(bgra, 1240, 1754, (rr, gg, bb) => rr > 180 && bb > 180 && gg < 90);
                }
                finally { doc.Dispose(); }
            }
            CloseDocument();
            Console.WriteLine($"  回开对象 {n0}，擦除命中 {hit}，剩余 {n1}，页面洋红像素 {magenta}");
            Console.WriteLine(n0 == 1 && hit > 0 && n1 == 0 && magenta < 50
                ? "  PASS：擦除后页面内容也没有残留"
                : "  FAIL：页面内容里仍烘着压平墨迹（或回开失败）");
        }
        catch (Exception ex)
        {
            Console.WriteLine("  FAIL：异常 " + ex.Message);
        }
        finally
        {
            if (DocView.IsOpen) CloseDocument();
            Doc.ResetToSinglePage();
            Doc.ClearHistory();
            DocStore.RootOverride = oldRoot;
            DocView.UseWorker = oldWorker;
            DocPageWorker = oldPageWorker;
            try { Directory.Delete(dir, recursive: true); } catch { /* 探针清理失败不影响结果 */ }
            _quit = true;
        }
    }

    /// <summary>真实 PDF 回编探针：导出前 3 页 → 关掉 → 直接重开，看能不能恢复对象。</summary>
    internal void PdfExportRealReopen(string sourcePath)
    {
        Console.WriteLine();
        Console.WriteLine("=== PDF 真实回编探针（--pdfreal） ===");
        if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
        {
            Console.WriteLine("  FAIL：给的 PDF 不存在");
            _quit = true;
            return;
        }
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-pdfreal-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        string outPdf = Path.Combine(dir, "out.pdf");
        string oldRoot = DocStore.RootOverride;
        bool oldWorker = DocView.UseWorker;
        bool oldPageWorker = DocPageWorker;
        DocStore.RootOverride = Path.Combine(dir, "docstore");
        DocView.UseWorker = false;
        DocPageWorker = false;
        try
        {
            if (DocView.IsOpen) CloseDocument();
            string err = OpenPdfDocument(Path.GetFullPath(sourcePath));
            if (err != null) { Console.WriteLine("  FAIL：打开失败 " + err); return; }
            var r = DocView.At(0).Rect;
            var pen = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand, HasPressure = true,
                Color = new Color4(0.9f, 0.1f, 0.1f, 1f), Width = 9f,
            };
            for (int i = 0; i < 40; i++)
                pen.AddPoint(r.MinX + 80 + i * 6, r.MinY + 160 + MathF.Sin(i * 0.4f) * 25,
                             0.4f, i * 8);
            Doc.AddStroke(pen);
            Console.WriteLine($"  源文档：{DocView.Count} 页，{Doc.Strokes.Count} 个对象");

            int last = Math.Min(3, DocView.Count);
            if (!ExportPdfToFile(outPdf, 1, last, 200, out err))
            {
                Console.WriteLine("  FAIL：导出失败 " + err);
                return;
            }
            Console.WriteLine($"  导出：{last} 页 → {new FileInfo(outPdf).Length / 1024} KB");
            CloseDocument();

            err = OpenPdfDocument(outPdf);
            Console.WriteLine($"  回开：{(err ?? "成功")}，{DocView.Count} 页，{Doc.Strokes.Count} 个可编辑对象");
            Console.WriteLine(Doc.Strokes.Count > 0
                ? "  PASS：回开仍可编辑"
                : "  FAIL：回开不可编辑（看上面的『内嵌笔记未恢复』原因）");
        }
        catch (Exception ex)
        {
            Console.WriteLine("  FAIL：异常 " + ex.Message);
        }
        finally
        {
            if (DocView.IsOpen) CloseDocument();
            Doc.ResetToSinglePage();
            Doc.ClearHistory();
            DocStore.RootOverride = oldRoot;
            DocView.UseWorker = oldWorker;
            DocPageWorker = oldPageWorker;
            try { Directory.Delete(dir, recursive: true); } catch { /* 探针清理失败不影响结果 */ }
            _quit = true;
        }
    }

    /// <summary>开发期测速：真实 PDF 全量导出（200 DPI），打耗时/文件大小。</summary>
    internal void PdfExportPerf(string sourcePath)
    {
        Console.WriteLine();
        Console.WriteLine("=== PDF 导出测速（--pdfperf） ===");
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-pdfperf-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        string outPdf = Path.Combine(dir, "out.pdf");
        string oldRoot = DocStore.RootOverride;
        bool oldWorker = DocView.UseWorker;
        bool oldPageWorker = DocPageWorker;
        DocStore.RootOverride = Path.Combine(dir, "docstore");
        DocView.UseWorker = false;
        DocPageWorker = false;
        try
        {
            if (DocView.IsOpen) CloseDocument();
            string err = OpenPdfDocument(Path.GetFullPath(sourcePath));
            if (err != null) { Console.WriteLine("  打开失败：" + err); return; }
            // 每页都写一笔，模拟“整本都批注过”的重负载。
            for (int p = 0; p < DocView.Count; p++)
            {
                var r = DocView.At(p).Rect;
                var pen = new Stroke
                {
                    Tool = Tool.Pen, Kind = StrokeKind.Freehand, HasPressure = true,
                    Color = new Color4(0.85f, 0.10f, 0.10f, 1f), Width = 9f,
                };
                for (int i = 0; i < 40; i++)
                    pen.AddPoint(r.MinX + 80 + i * 6, r.MinY + 140 + MathF.Sin(i * 0.4f) * 25,
                                 0.3f + 0.6f * MathF.Sin(i * 0.2f), i * 8);
                Doc.AddStroke(pen);
            }

            var sw = Stopwatch.StartNew();
            bool ok = ExportPdfToFile(outPdf, 1, DocView.Count, 200, out err);
            sw.Stop();
            long size = File.Exists(outPdf) ? new FileInfo(outPdf).Length : 0;
            Console.WriteLine(ok
                ? $"  PASS：{DocView.Count} 页，{sw.ElapsedMilliseconds} ms，{size / 1024} KB"
                : $"  FAIL：{err}");
        }
        finally
        {
            if (DocView.IsOpen) CloseDocument();
            Doc.ResetToSinglePage();
            Doc.ClearHistory();
            DocStore.RootOverride = oldRoot;
            DocView.UseWorker = oldWorker;
            DocPageWorker = oldPageWorker;
            try { Directory.Delete(dir, recursive: true); } catch { /* 测速清理失败不影响 */ }
        }
        _quit = true;
    }

    /// <summary>
    /// 验收矩阵（对应 `调研-导出可回编PDF-方案与原型-2026-12-13.md`）：
    ///   ① 全量导出：页数 = 3，附件齐全；
    ///   ② A 层可见：PDFium 重新渲染能看到黑矩形和红/绿墨迹；
    ///   ③ B 层可回编：重新打开导出 PDF，墨迹对象、颜色、所在页都对；
    ///   ④ 自定义范围：只导第 3 页，回读只有 1 页 / 1 个对象；
    ///   ⑤ 没墨迹的页：导第 2 页，回读 0 对象，但页面内容仍可见（A 底线）；
    ///   ⑥ 侧车优先：回编后保存侧车，再开时以侧车为准（对象数 3 而不是内嵌的 2）；
    ///   ⑦ 不允许覆盖源 PDF。
    /// </summary>
    internal void PdfExportTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== PDF 批注导出自检（--pdftest） ===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-38}{(ok ? "PASS" : "FAIL")}  {detail}");
        }

        if (!Pdfium.EnsureLoaded(out string loadErr))
        {
            Check("PDFium 可用", false, loadErr);
            Console.WriteLine($"  合计：{pass} 通过，{fail} 失败");
            _quit = true;
            return;
        }

        bool oldWorker = DocView.UseWorker;
        bool oldPageWorker = DocPageWorker;
        string oldRoot = DocStore.RootOverride;
        DocPageWorker = false;
        DocView.UseWorker = false;

        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-pdftest-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        string src = Path.Combine(dir, "source.pdf");
        string allPdf = Path.Combine(dir, "all.pdf");
        string page3Pdf = Path.Combine(dir, "page3.pdf");
        string page2Pdf = Path.Combine(dir, "page2.pdf");
        DocStore.RootOverride = Path.Combine(dir, "docstore");

        try
        {
            if (DocView.IsOpen) CloseDocument();
            if (BoardOn) SetBoardFromUi(false);
            if (PassThrough) SetPassThroughFromUi(false);
            Doc.ResetToSinglePage();
            Doc.ClearHistory();

            PdfTestPhaseSource(src, Check);
            PdfTestPhaseAll(allPdf, Check);
            PdfTestPhaseFlat(src, allPdf, Check);
            PdfTestPhaseB(allPdf, dir, Check);
            PdfTestPhaseRange(src, page3Pdf, page2Pdf, Check);
            PdfTestPhaseSidecar(src, allPdf, Check);
            PdfTestPhaseOverflow(dir, Check);
            PdfTestPhaseHighlighter(src, dir, Check);
            PdfTestPhaseRotated(dir, Check);
        }
        catch (Exception ex)
        {
            Check("专项异常收口", false, ex.Message);
        }
        finally
        {
            if (DocView.IsOpen) CloseDocument();
            if (BoardOn) SetBoardFromUi(false);
            if (PassThrough) SetPassThroughFromUi(false);
            Doc.ResetToSinglePage();
            Doc.ClearHistory();
            DocPageWorker = oldPageWorker;
            DocView.UseWorker = oldWorker;
            DocStore.RootOverride = oldRoot;
            try { Directory.Delete(dir, recursive: true); } catch { /* 测试清理失败不影响判据 */ }
        }

        Console.WriteLine($"  合计：{pass} 通过，{fail} 失败");
        _quit = true;
    }

    /// <summary>① 源文档：3 页空白 PDF，第 1 页红笔、第 3 页绿笔；顺带验范围对话框模板。</summary>
    private void PdfTestPhaseSource(string src, Action<string, bool, string> check)
    {
        MakePdfExportSample(src);
        check("① 测试 PDF 生成", File.Exists(src) && new FileInfo(src).Length > 500,
              $"{new FileInfo(src).Length} 字节");

        PdfExportRangeDialog.AutoCancelForTest = true;
        bool dialogCancelled = !PdfExportRangeDialog.Ask(IntPtr.Zero, 12, 5, out _);
        PdfExportRangeDialog.AutoCancelForTest = false;
        check("①b 范围对话框可创建/取消",
              dialogCancelled && PdfExportRangeDialog.LastOpenedForTest,
              $"已打开={PdfExportRangeDialog.LastOpenedForTest}");

        PdfExportRangeDialog.AutoConfirmFlattenForTest = true;
        bool flattenConfirmed = PdfExportRangeDialog.Ask(IntPtr.Zero, 12, 5, out var flatRange);
        PdfExportRangeDialog.AutoConfirmFlattenForTest = false;
        check("①c 对话框能读出“图片模式”勾选",
              flattenConfirmed && flatRange != null && flatRange.Flatten
              && flatRange.From == 1 && flatRange.To == 12,
              flatRange == null ? "无结果"
                  : $"flatten={flatRange.Flatten} {flatRange.From}~{flatRange.To} {flatRange.Dpi}DPI");

        string srcKey = DocStore.KeyOf(new[] { src });
        DocStore.Delete(srcKey);
        string err = OpenPdfDocument(src);
        check("② 打开源 PDF", err == null && DocView.Count == 3, err ?? $"{DocView.Count} 页");
        if (err != null) throw new Exception(err);

        var p1 = DocView.At(0).Rect;
        var p3 = DocView.At(2).Rect;
        Doc.AddStroke(PdfTestPen(p1.MinX + 60, p1.MinY + 120, new Color4(1f, 0f, 0f, 1f)));
        Doc.AddStroke(PdfTestPen(p3.MinX + 80, p3.MinY + 160, new Color4(0f, 0.75f, 0f, 1f)));
        check("③ 源文档写入 2 笔", Doc.Strokes.Count == 2, $"{Doc.Strokes.Count} 个对象");
    }

    /// <summary>② 全量导出 + A/B 附件 + A 层像素 + 矢量路径。</summary>
    private void PdfTestPhaseAll(string allPdf, Action<string, bool, string> check)
    {
        var sw = Stopwatch.StartNew();
        bool ok = ExportPdfToFile(allPdf, 1, 3, 200, out string err);
        sw.Stop();
        check("④ 全量导出成功", ok && File.Exists(allPdf),
              ok ? $"{sw.ElapsedMilliseconds} ms / {new FileInfo(allPdf).Length / 1024} KB" : err);
        if (!ok) throw new Exception(err);

        if (!Pdfium.Open(allPdf, out var outDoc, out var outErr))
        {
            check("⑤ 单 PDF 内嵌清单 + 笔记包", false, outErr);
            return;
        }
        try
        {
            bool hasManifest = outDoc.TryReadAttachment(PdfNotePackage.ManifestName, out var manifestBytes);
            bool hasNotes = outDoc.TryReadAttachment(PdfNotePackage.NotesName, out var notesBytes);
            bool parsed = hasManifest && PdfNotePackage.TryParse(manifestBytes, out var manifest)
                       && manifest.Pages.Count == 3;
            check("⑤ 单 PDF 内嵌清单 + 笔记包", hasManifest && hasNotes && parsed,
                  $"清单={hasManifest} 笔记={hasNotes} 页映射={parsed}");
            check("⑥ 导出文件页数 = 3", outDoc.PageCount == 3, $"{outDoc.PageCount} 页");

            var bgra1 = outDoc.RenderPage(0, 1240, 1754);
            var bgra3 = outDoc.RenderPage(2, 1240, 1754);
            int redN = PdfCountPixels(bgra1, 1240, 1754, (r, g, b) => r > 180 && g < 110 && b < 110);
            int greenN = PdfCountPixels(bgra3, 1240, 1754, (r, g, b) => g > 130 && r < 110 && b < 110);
            bool black = PdfHasPixel(bgra1, 1240, 1754, (r, g, b) => r < 80 && g < 80 && b < 80);
            check("⑦ A 层可见：页面内容 + 两页墨迹", redN > 300 && greenN > 300 && black,
                  $"红={redN}px 绿={greenN}px 黑={black}");

            using var exp = PdfSharp.Pdf.IO.PdfReader.Open(allPdf, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
            var res = exp.Pages[0].Elements.GetDictionary("/Resources");
            var xobj = res?.Elements.GetDictionary("/XObject");
            bool hasPageImage = xobj != null && xobj.Elements.Count > 0;
            check("⑦b 自由笔迹走矢量（无页图 XObject）", !hasPageImage,
                  hasPageImage ? "页上仍有位图 XObject" : "纯路径");
        }
        finally { outDoc.Dispose(); }
    }

    /// <summary>②b 图片模式：只读 A 版，无内嵌笔记；3 页 300 DPI，打开后仍是 0 个可编辑对象。</summary>
    private void PdfTestPhaseFlat(string src, string allPdf, Action<string, bool, string> check)
    {
        string flat = Path.Combine(Path.GetDirectoryName(allPdf) ?? ".", "flat.pdf");
        bool ok = ExportPdfToFile(flat, 1, 3, 300, out string err, flatten: true);
        check("⑯ 图片模式导出成功（3 页 / 300 DPI）", ok && File.Exists(flat),
              ok ? $"{new FileInfo(flat).Length / 1024} KB" : err);
        if (!ok) return;

        if (DocView.IsOpen) CloseDocument();
        err = OpenPdfDocument(flat);
        check("⑰ 图片模式回开：3 页 / 0 个可编辑对象",
              err == null && DocView.Count == 3 && Doc.Strokes.Count == 0,
              err ?? $"页={DocView.Count} 对象={Doc.Strokes.Count}");
        if (DocView.IsOpen) CloseDocument();

        int red = 0, green = 0;
        if (Pdfium.Open(flat, out var doc, out err) && doc.PageCount == 3)
        {
            try
            {
                var p1 = doc.RenderPage(0, 2480, 3508);
                red = PdfCountPixels(p1, 2480, 3508, (r, g, b) => r > 180 && g < 110 && b < 110);
                var p3 = doc.RenderPage(2, 2480, 3508);
                green = PdfCountPixels(p3, 2480, 3508, (r, g, b) => g > 130 && r < 110 && b < 110);
            }
            finally { doc.Dispose(); }
        }
        check("⑱ 图片模式：第 1/3 页墨迹都已压平", red > 600 && green > 600,
              $"红={red}px 绿={green}px");
    }

    /// <summary>③ B 层回编 + 页码映射 + 第三方丢附件后退 A。</summary>
    private void PdfTestPhaseB(string allPdf, string dir, Action<string, bool, string> check)
    {
        if (DocView.IsOpen) CloseDocument();
        string err = OpenPdfDocument(allPdf);
        bool restored = err == null && DocView.Count == 3 && Doc.Strokes.Count == 2;
        bool colorOk = restored
            && ((PdfTestColor(Doc.Strokes[0]).R > 0.9f && PdfTestColor(Doc.Strokes[0]).G < 0.1f)
                || (PdfTestColor(Doc.Strokes[1]).R > 0.9f && PdfTestColor(Doc.Strokes[1]).G < 0.1f));
        check("⑧ B 层可回编：页数/对象/颜色", restored && colorOk,
              err ?? $"页={DocView.Count} 对象={Doc.Strokes.Count}");

        if (restored)
        {
            var np1 = DocView.At(0).Rect;
            var np3 = DocView.At(2).Rect;
            int on1 = 0, on3 = 0;
            foreach (var s in Doc.Strokes)
            {
                float x = s.Points[0].X, y = s.Points[0].Y;
                if (x >= np1.MinX && x <= np1.MaxX && y >= np1.MinY && y <= np1.MaxY) on1++;
                if (x >= np3.MinX && x <= np3.MaxX && y >= np3.MinY && y <= np3.MaxY) on3++;
            }
            check("⑨ B 层页码映射正确", on1 == 1 && on3 == 1, $"第1页={on1} 第3页={on3}");
        }

        string stripped = Path.Combine(dir, "stripped.pdf");
        File.Copy(allPdf, stripped, overwrite: true);
        using (var mod = PdfSharp.Pdf.IO.PdfReader.Open(stripped, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Modify))
        {
            mod.Internals.Catalog.Elements.Remove("/Names");   // 内嵌文件树（附件）
            mod.Save(stripped);
        }
        if (DocView.IsOpen) CloseDocument();
        err = OpenPdfDocument(stripped);
        check("⑨b 附件被第三方弄丢：自动退化为 A",
              err == null && Doc.Strokes.Count == 0,
              err ?? $"{Doc.Strokes.Count} 个可编辑对象（应为 0）");

        if (Pdfium.Open(stripped, out var sdoc, out var serr) && sdoc.PageCount == 3)
        {
            var spx = sdoc.RenderPage(0, 1240, 1754);
            bool visible = PdfCountPixels(spx, 1240, 1754,
                (r, g, b) => r > 180 && g < 110 && b < 110) > 300;
            check("⑨c 附件丢失后墨迹仍看得见（A）", visible, "PDFium 重渲找到红笔");
            sdoc.Dispose();
        }
        else check("⑨c 附件丢失后墨迹仍看得见（A）", false, serr ?? "页数不对");
    }

    /// <summary>④ 自定义范围（只第 3 页）与无墨迹页（A 底线）。</summary>
    private void PdfTestPhaseRange(string src, string page3Pdf, string page2Pdf,
                                   Action<string, bool, string> check)
    {
        if (DocView.IsOpen) CloseDocument();
        string err = OpenPdfDocument(src);
        check("⑩ 重开源文档（侧车 2 笔）", err == null && Doc.Strokes.Count == 2,
              err ?? $"{Doc.Strokes.Count} 个对象");

        bool ok = ExportPdfToFile(page3Pdf, 3, 3, 200, out string exportErr);
        if (DocView.IsOpen) CloseDocument();
        if (ok)
        {
            err = OpenPdfDocument(page3Pdf);
            bool one = err == null && DocView.Count == 1 && Doc.Strokes.Count == 1;
            bool greenOnly = one && Doc.Strokes[0].Color.G > 0.6f && Doc.Strokes[0].Color.R < 0.2f;
            check("⑪ 自定义范围：只导第 3 页", one && greenOnly,
                  err ?? $"页={DocView.Count} 对象={Doc.Strokes.Count}");
        }
        else check("⑪ 自定义范围：只导第 3 页", false, exportErr);

        if (DocView.IsOpen) CloseDocument();
        err = OpenPdfDocument(src);
        ok = ExportPdfToFile(page2Pdf, 2, 2, 200, out exportErr);
        if (DocView.IsOpen) CloseDocument();
        if (!ok) { check("⑫ 无墨迹页：回读 0 对象", false, exportErr); return; }

        err = OpenPdfDocument(page2Pdf);
        bool empty = err == null && DocView.Count == 1 && Doc.Strokes.Count == 0;
        bool noWarn = string.IsNullOrEmpty(PdfNoteLoadReason);
        check("⑫ 无墨迹页：回读 0 对象", empty && noWarn,
              err ?? $"页={DocView.Count} 对象={Doc.Strokes.Count}"
                   + (noWarn ? "" : $"（误报：{PdfNoteLoadReason}）"));

        if (Pdfium.Open(page2Pdf, out var p2doc, out var p2err) && p2doc.PageCount == 1)
        {
            var px = p2doc.RenderPage(0, 1240, 1754);
            bool pageVisible = PdfHasPixel(px, 1240, 1754, (r, g, b) => r < 80 && g < 80 && b < 80);
            check("⑬ 无墨迹页：原页面仍可见（A）", pageVisible, "PDFium 重渲找到黑矩形");
            p2doc.Dispose();
        }
        else check("⑬ 无墨迹页：原页面仍可见（A）", false, p2err ?? "页数不对");
    }

    /// <summary>⑤ 侧车优先 + 不覆盖源 PDF。</summary>
    private void PdfTestPhaseSidecar(string src, string allPdf, Action<string, bool, string> check)
    {
        if (DocView.IsOpen) CloseDocument();
        string err = OpenPdfDocument(allPdf);
        if (err == null)
        {
            var r1 = DocView.At(0).Rect;
            Doc.AddStroke(PdfTestPen(r1.MinX + 220, r1.MinY + 260, new Color4(0f, 0f, 1f, 1f)));
            SaveDocInk(force: true);
            CloseDocument();
            err = OpenPdfDocument(allPdf);
            check("⑭ 侧车优先：重开以侧车为准", err == null && Doc.Strokes.Count == 3,
                  err ?? $"{Doc.Strokes.Count} 个对象（内嵌 2 + 侧车新增 1）");
        }
        else check("⑭ 侧车优先：重开以侧车为准", false, err);

        if (DocView.IsOpen) CloseDocument();
        err = OpenPdfDocument(src);
        bool refused = !ExportPdfToFile(src, 1, 1, 200, out string overwriteErr)
                    && (overwriteErr ?? "").Contains("覆盖", StringComparison.Ordinal);
        check("⑮ 拒绝覆盖正在打开的源 PDF", refused, overwriteErr ?? "(没有报错)");
    }

    /// <summary>
    /// ⑲ 页外墨迹：导出 PDF 必须**扩页面**保住页边批注，不能裁掉
    /// （2026-12-15 用户实测：页边的圈画/批注在导出文件里少了一点）。
    /// </summary>
    private void PdfTestPhaseOverflow(string dir, Action<string, bool, string> check)
    {
        string src = Path.Combine(dir, "overflow-src.pdf");
        string outPdf = Path.Combine(dir, "overflow-out.pdf");
        MakePdfExportSampleN(src, 2);
        if (DocView.IsOpen) CloseDocument();
        if (BoardOn) SetBoardFromUi(false);
        if (PassThrough) SetPassThroughFromUi(false);
        Doc.ResetToSinglePage();
        Doc.ClearHistory();

        string err = OpenPdfDocument(src);
        if (err != null) { check("⑲ 页外墨迹：打开样张", false, err); return; }
        var p = DocView.At(0).Rect;
        // 从页面左边外 80px 起笔、横跨到页内 80px：导出后左侧那一段也必须保留。
        Doc.AddStroke(PdfTestPen(p.MinX - 80f, p.MinY + 300f, new Color4(1f, 0f, 0f, 1f)));
        bool ok = ExportPdfToFile(outPdf, 1, 2, 200, out err);
        check("⑲ 页外墨迹：导出成功", ok && File.Exists(outPdf), err ?? outPdf);

        if (ok)
        {
            using (var exp = PdfSharp.Pdf.IO.PdfReader.Open(outPdf,
                       PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
            {
                var mb = exp.Pages[0].MediaBoxReadOnly;
                bool expanded = !mb.IsZero && mb.X1 < -1.0;
                check("⑲ 页外墨迹：页面向左扩了白边", expanded,
                      $"MediaBox=({mb.X1:F1},{mb.Y1:F1})..({mb.X2:F1},{mb.Y2:F1})");
            }

            if (Pdfium.Open(outPdf, out var doc, out var openErr) && doc.PageCount == 2)
            {
                const int rw = 1200, rh = 1600;
                var px = doc.RenderPage(0, rw, rh);
                int redLeft = 0;
                for (int y = 0; y < rh; y++)
                    for (int x = 0; x < rw / 10; x++)
                    {
                        int o = (y * rw + x) * 4;
                        if (px[o + 2] > 170 && px[o + 1] < 120 && px[o] < 120) redLeft++;
                    }
                check("⑲ 页外墨迹：左侧白边里渲染出红笔", redLeft > 20, $"redLeft={redLeft}px");
                doc.Dispose();
            }
            else check("⑲ 页外墨迹：左侧白边里渲染出红笔", false, openErr ?? "页数不对");
        }

        PdfTestBleedReopen(outPdf, check);
        if (DocView.IsOpen) CloseDocument();
    }

}
