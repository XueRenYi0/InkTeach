// [职责] 笔记隔离专项 E2E：PDF / 白板 / PPT / 展台互不串槽（--notetest）。
// [测试] --notetest

using System;
using System.Collections.Generic;
using System.Diagnostics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>盘上这份文档有几个对象（没有文件 = -1）。</summary>
    private static int NoteDiskCount(string key)
    {
        var blob = DocStore.Load(key);
        if (blob == null) return -1;
        return InkSerializer.LoadStrokes(blob, out _).Count;
    }

    /// <summary>盘上这份文档是不是“只有指定那一笔”（数量、落点、颜色都对）。</summary>
    private static bool NoteDiskIs(string key, float x, float y,
                                   float r, float g, float b, out string detail)
    {
        var blob = DocStore.Load(key);
        if (blob == null) { detail = "没文件"; return false; }
        var strokes = InkSerializer.LoadStrokes(blob, out _);
        if (strokes.Count != 1) { detail = $"{strokes.Count} 笔"; return false; }
        var s = strokes[0];
        var p = s.Points.Count > 0 ? s.Points[0] : default;
        bool same = MathF.Abs(p.X - x) < 1f && MathF.Abs(p.Y - y) < 1f
                 && MathF.Abs(s.Color.R - r) < 0.02f
                 && MathF.Abs(s.Color.G - g) < 0.02f
                 && MathF.Abs(s.Color.B - b) < 0.02f;
        detail = $"({p.X:F0},{p.Y:F0}) rgb({s.Color.R:F2},{s.Color.G:F2},{s.Color.B:F2})";
        return same;
    }

    private static int PptDiskCount(string deck, int key)
    {
        var blob = PptStore.LoadPage(deck, key);
        if (blob == null) return -1;
        return InkSerializer.LoadStrokes(blob, out _).Count;
    }

    private static Stroke NotePen(float x, float y, Color4 color)
    {
        var s = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand, Color = color, Width = 8f,
        };
        s.AddPoint(x, y, 1f, 0);
        s.AddPoint(x + 120f, y + 40f, 1f, 8);
        return s;
    }

    /// <summary>把自动保存的节拍推到“已到点”，再让它只看自己该看的页槽。</summary>
    private void PumpNoteAutoSave()
    {
        SetAutoSaveIntervalForTest(1);
        NowMs += 20_000;
        StepDocAutoSave();
    }

    /// <summary>
    /// 笔记串页的隔离回归。判据全部是“盘上/槽里对象数”：
    /// 只要任何一次保存把当前显示页当成文档页，数字就会当场变红。
    ///
    /// 覆盖的路径（对应 `调研-笔记串页-所有权与隔离-2026-12-13.md`）：
    ///   ① 文档读回先清槽（没文件也不继承旧内存）；
    ///   ② PDF 开着开白板 + 自动保存 → PDF 盘上不出现白板；
    ///   ③ 白板为空时自动保存 → PDF 文件不能被删；
    ///   ④ PDF 开着进 PPT + 自动保存 → PDF 盘上不出现幻灯片；
    ///   ⑤ 退 PPT → 回原 PDF 页槽（不是桌面 0）；
    ///   ⑥ PDF 开着换 PPT 文稿 → 新稿不继承旧稿同 SlideID 的笔迹；
    ///   ⑦ PPT 的“清除全部墨迹”只清 PPT 页，不碰 PDF/白板；
    ///   ⑧ 正常关闭 / 重开 PDF → 读回 PDF 自己的那一笔。
    /// </summary>
    internal void NoteIsolationTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 笔记隔离自检（--notetest）===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-40}{(ok ? "PASS" : "FAIL")}  {detail}");
        }

        bool oldWorker = DocView.UseWorker;
        bool oldPageWorker = DocPageWorker;
        DocPageWorker = false;
        DocView.UseWorker = false;

        if (DocView.IsOpen) CloseDocument();
        if (BoardOn) SetBoardFromUi(false);
        if (PassThrough) SetPassThroughFromUi(false);
        Doc.ResetToSinglePage();
        Doc.ClearHistory();
        ViewOffsetY = 0f;
        foreach (var w in _windows) { w.ViewOffsetX = 0f; w.ViewOffsetY = 0f; }

        string docKey = "0a1b2c3d";
        int docSlot = DocStore.SlotOf(docKey);
        string pptA = "笔记隔离-课件A";
        string pptB = "笔记隔离-课件B";
        DocStore.Delete(docKey);
        PptStore.DeleteAll(pptA);
        PptStore.DeleteAll(pptB);

        var specs = new List<DocPages.Spec>
        {
            DocSpec(800, 1120, "note-a.png", 0),
            DocSpec(800, 1120, "note-b.png", 1),
        };

        try
        {
            DocBoardIsolationPhase(Check, docKey, docSlot, specs);
            PptIsolationPhase(Check, docKey, docSlot, specs, pptA, pptB);
            ClearAllSlidesIsolationPhase(Check, docSlot);
            ReopenDocumentPhase(Check, docKey, docSlot, specs);
            ImagePersistencePhase(Check, docKey, docSlot, specs);
            SourceIdentityPhase(Check);
        }
        catch (Exception ex)
        {
            Check("专项异常收口", false, ex.Message);
        }
        finally
        {
            AttachPptSource(null, watch: false);
            if (DocView.IsOpen) CloseDocument();
            if (BoardOn) SetBoardFromUi(false);
            if (PassThrough) SetPassThroughFromUi(false);
            Doc.ResetToSinglePage();
            Doc.ClearHistory();
            DocStore.Delete(docKey);
            PptStore.DeleteAll(pptA);
            PptStore.DeleteAll(pptB);
            SetAutoSaveIntervalForTest(15000);
            DocPageWorker = oldPageWorker;
            DocView.UseWorker = oldWorker;
            ViewOffsetY = 0f;
            foreach (var w in _windows) { w.ViewOffsetX = 0f; w.ViewOffsetY = 0f; }
        }

        Console.WriteLine($"  合计：{pass} 通过，{fail} 失败");
        _quit = true;
    }

    /// <summary>PDF × 白板：自动保存只认文档页槽，空白板不能删文档文件。</summary>
    private void DocBoardIsolationPhase(Action<string, bool, string> check,
                                        string docKey, int docSlot, List<DocPages.Spec> specs)
    {
        // ① 读回先清槽：先在文档槽里塞一笔“上一份残留”，再打开一份没有盘上文件的文档。
        Doc.LoadPageContent(docSlot, new List<Stroke> { NotePen(10, 10, new Color4(0, 0, 1, 1)) }, 0);
        StartDocViewForTest(specs, "笔记隔离.pdf", docKey);
        DocView.Generator = sp => FakeDocPageBgra(sp.OutW, sp.OutH, 246, 246, 248);
        SettleFrames(120);
        check("① 无盘上文件：读回前先清旧页槽",
              Doc.PageKey == docSlot && Doc.Strokes.Count == 0,
              $"slot={Doc.PageKey}/{docSlot} 笔={Doc.Strokes.Count}");

        // ② PDF 自己的 1 笔：先手动写盘，后面所有自动保存都应以它为基准。
        Doc.AddStroke(NotePen(100, 100, new Color4(1f, 0f, 0f, 1f)));
        SaveDocInk(force: true);
        check("② 文档基准：盘上只有红色那一笔",
              NoteDiskIs(docKey, 100, 100, 1f, 0f, 0f, out var baseDetail),
              baseDetail);

        // ③ 开白板写 1 笔 → 自动保存节拍 → PDF 盘上仍应只有文档那一笔。
        SetBoardFromUi(true);
        SettleFrames(100);
        Doc.AddStroke(NotePen(200, 200, new Color4(0f, 0f, 1f, 1f)));
        PumpNoteAutoSave();
        check("③ 白板开着：自动保存不写进 PDF",
              NoteDiskIs(docKey, 100, 100, 1f, 0f, 0f, out var boardDetail),
              $"{boardDetail} 当前页={Doc.PageKey}");
        SaveDocInk(force: true);    // 即便有人直接调“保存文档”，也必须按文档槽取
        check("④ 白板为当前页：SaveDocInk 仍只存 PDF 自己",
              NoteDiskIs(docKey, 100, 100, 1f, 0f, 0f, out var saveDetail), saveDetail);

        // ④ 白板清空后自动保存：绝不能因为“当前页为空”把 PDF 文件删掉。
        Doc.Clear();                // 白板槽清空
        PumpNoteAutoSave();
        check("⑤ 空白板：自动保存不删 PDF 文件",
              NoteDiskIs(docKey, 100, 100, 1f, 0f, 0f, out var emptyDetail), emptyDetail);

        SetBoardFromUi(false);
        check("⑥ 关白板：回到原文档页槽", Doc.PageKey == docSlot, $"slot={Doc.PageKey}");
    }

    /// <summary>PDF × PPT：进稿只写自己的页；换稿不继承；退稿回文档。</summary>
    private void PptIsolationPhase(Action<string, bool, string> check,
                                   string docKey, int docSlot, List<DocPages.Spec> specs,
                                   string pptA, string pptB)
    {
        // ⑤ PDF 开着进 PPT：写幻灯片 + 自动保存，PDF 盘上不能出现 PPT 内容。
        var fake = new PptFakeSource
        {
            Connected = true, Showing = true, Slide = 1, SlideId = 256, Total = 3, Key = pptA,
        };
        AttachPptSource(fake, watch: false);
        StepPpt();
        SettleFrames(100);
        check("⑦ 进 PPT：当前页 = 幻灯片槽", PptMode && Doc.PageKey == 256,
              $"PPT={PptMode} slot={Doc.PageKey}");
        Doc.AddStroke(NotePen(300, 300, new Color4(0f, 0.5f, 0f, 1f)));
        PumpNoteAutoSave();
        check("⑧ PPT 开着：自动保存不写进 PDF",
              NoteDiskIs(docKey, 100, 100, 1f, 0f, 0f, out var pptAutoDetail), pptAutoDetail);
        SaveDocInk(force: true);
        check("⑨ PPT 为当前页：SaveDocInk 仍只存 PDF 自己",
              NoteDiskIs(docKey, 100, 100, 1f, 0f, 0f, out var pptSaveDetail), pptSaveDetail);

        // ⑥ 换一份演示文稿（同 SlideID）：新稿第一页从空白开始，旧稿自己的盘不能丢。
        fake.Key = pptB;
        StepPpt();
        SettleFrames(120);
        check("⑩ 换 PPT（PDF 开着）：新稿不继承旧稿同页",
              PptMode && Doc.PageKey == 256 && Doc.Strokes.Count == 0,
              $"slot={Doc.PageKey} 笔={Doc.Strokes.Count}");
        Doc.AddStroke(NotePen(320, 360, new Color4(0.5f, 0f, 0.5f, 1f)));
        Doc.AddStroke(NotePen(420, 460, new Color4(0.5f, 0f, 0.6f, 1f)));

        // ⑦ 退 PPT：必须回 PDF 页槽，而不是固定桌面 0。
        fake.Showing = false;
        StepPpt();
        SettleFrames(120);
        check("⑪ 退 PPT：回到原 PDF 页槽", !PptMode && Doc.PageKey == docSlot,
              $"PPT={PptMode} slot={Doc.PageKey}");
        check("⑫ 退 PPT 后：PDF 盘上仍是红色那一笔",
              NoteDiskIs(docKey, 100, 100, 1f, 0f, 0f, out var exitDetail), exitDetail);

        var aKeys = PptStore.ListPageKeys(pptA);
        var bKeys = PptStore.ListPageKeys(pptB);
        check("⑬ PPT 盘上只写自己的页键（不含 PDF/白板）",
              aKeys.Contains(256) && !aKeys.Contains(docSlot)
              && !aKeys.Contains(InkDocument.BoardPageKey)
              && bKeys.Contains(256) && !bKeys.Contains(docSlot)
              && PptDiskCount(pptA, 256) == 1 && PptDiskCount(pptB, 256) == 2,
              $"A={aKeys.Count}/{PptDiskCount(pptA, 256)} 笔 "
              + $"B={bKeys.Count}/{PptDiskCount(pptB, 256)} 笔");
    }

    /// <summary>PPT 的“清除全部墨迹”不能顺手清白板 / PDF。</summary>
    private void ClearAllSlidesIsolationPhase(Action<string, bool, string> check, int docSlot)
    {
        Doc.LoadPageContent(256, new List<Stroke>(), 0);   // 收掉上一段留下的幻灯片页
        Doc.LoadPageContent(InkDocument.BoardPageKey,
                            new List<Stroke> { NotePen(500, 500, new Color4(0, 0.8f, 0, 1)) }, 0);
        Doc.LoadPageContent(999, new List<Stroke> { NotePen(600, 600, new Color4(0, 0, 0, 1)) }, 0);
        var (pages, strokes) = Doc.ClearAllSlides();
        check("⑭ 清除全部墨迹：只清 PPT 页（PDF/白板保留）",
              pages == 1 && strokes == 1
              && Doc.StrokesOf(docSlot)?.Count == 1
              && Doc.StrokesOf(InkDocument.BoardPageKey)?.Count == 1,
              $"页={pages} 笔={strokes} PDF={(Doc.StrokesOf(docSlot)?.Count ?? -1)} "
              + $"白板={(Doc.StrokesOf(InkDocument.BoardPageKey)?.Count ?? -1)}");
        Doc.LoadPageContent(InkDocument.BoardPageKey, new List<Stroke>(), 0);
        Doc.LoadPageContent(999, new List<Stroke>(), 0);
    }

    /// <summary>正常关闭 / 重开：读回的一定是文档自己那一笔。</summary>
    private void ReopenDocumentPhase(Action<string, bool, string> check,
                                     string docKey, int docSlot, List<DocPages.Spec> specs)
    {
        CloseDocument();
        if (PassThrough) SetPassThroughFromUi(false);
        check("⑮ 关文档：回桌面页", Doc.PageKey == 0 && !DocView.IsOpen,
              $"slot={Doc.PageKey} open={DocView.IsOpen}");

        StartDocViewForTest(specs, "笔记隔离.pdf", docKey);
        DocView.Generator = sp => FakeDocPageBgra(sp.OutW, sp.OutH, 246, 246, 248);
        SettleFrames(120);
        var reopened = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        var rp = reopened?.Points.Count > 0 ? reopened.Points[0] : default;
        check("⑯ 重开文档：读回 PDF 自己那 1 笔",
              Doc.PageKey == docSlot && reopened != null
              && MathF.Abs(rp.X - 100f) < 1f && MathF.Abs(rp.Y - 100f) < 1f
              && reopened.Color.R > 0.98f && reopened.Color.G < 0.02f,
              $"slot={Doc.PageKey} 笔={Doc.Strokes.Count} "
              + $"首点=({rp.X:F0},{rp.Y:F0}) rgb({reopened?.Color.R:F2},{reopened?.Color.G:F2},{reopened?.Color.B:F2})");
    }

    /// <summary>
    /// 图片随 PDF 文档一起保存：确认“下次打开截图还在”，并打印原始字节/耗时。
    /// 当前格式按 **BGRA 原图**存进 0.inkb，没有压缩——这里要把真实成本量出来。
    /// </summary>
    private void ImagePersistencePhase(Action<string, bool, string> check,
                                       string docKey, int docSlot, List<DocPages.Spec> specs)
    {
        const int w = 800, h = 600;
        var placed = Doc.AddImage(MakeTestImage(w, h), 100f, 900f, 1f);
        check("㉒ 图片进文档：对象是图像类型",
              placed != null && placed.IsImage && Doc.Strokes.Count == 2,
              $"图片={placed?.IsImage} 对象={Doc.Strokes.Count}");

        var swSer = Stopwatch.StartNew();
        var blob = InkSerializer.SaveStrokes(Doc.Strokes);
        swSer.Stop();

        var swSave = Stopwatch.StartNew();
        SaveDocInk(force: true);
        swSave.Stop();

        CheckImagePersistence(check, docKey, docSlot, specs, w, h, blob.Length, swSer.ElapsedMilliseconds, swSave.ElapsedMilliseconds);
    }

    private void CheckImagePersistence(Action<string, bool, string> check,
                                       string docKey, int docSlot, List<DocPages.Spec> specs,
                                       int w, int h, int serializedBytes, long serializeMs, long saveMs)
    {
        long expected = (long)w * h * 4;   // BGRA 原图
        Console.WriteLine($"      图片成本：{w}×{h}，序列化 {serializedBytes / 1024.0:F0} KB"
                        + $"（原图 {expected / 1024.0:F0} KB），序列化 {serializeMs} ms，写盘 {saveMs} ms");

        CloseDocument();
        if (PassThrough) SetPassThroughFromUi(false);
        StartDocViewForTest(specs, "笔记隔离.pdf", docKey);
        DocView.Generator = sp => FakeDocPageBgra(sp.OutW, sp.OutH, 246, 246, 248);
        SettleFrames(120);

        var img = Doc.Strokes.Find(s => s.IsImage && s.Image != null);
        check("㉓ 重开文档：截图还在（尺寸完整）",
              Doc.PageKey == docSlot && img != null
              && img.Image.Width == w && img.Image.Height == h
              && img.Image.Bgra.Length == expected,
              img == null ? "图片丢了" : $"{img.Image.Width}×{img.Image.Height}，{img.Image.Bgra.Length / 1024} KB");
    }

    /// <summary>
    /// 第二阶段：同路径换文件。用“创建时间”区分“同一份文件继续用”和“换了另一份同名文件”。
    /// 老缓存没绑定文件时，用“源文件创建时间晚于笔记/页文件最后写入”兜底迁移。
    /// </summary>
    private void SourceIdentityPhase(Action<string, bool, string> check)
    {
        string dir = System.IO.Path.Combine(SelfTestTemp.Root, "inkteach-note-identity");
        Directory.CreateDirectory(dir);
        string source = System.IO.Path.Combine(dir, "同名课件.pdf");
        File.WriteAllText(source, "v1");
        File.SetCreationTimeUtc(source, DateTime.UtcNow.AddHours(-2));

        string docKey = "0a1b2c3f";
        string pptKey = "笔记隔离-同路径";
        DocStore.Delete(docKey);
        PptStore.DeleteAll(pptKey);
        try
        {
            // ---- PDF：旧缓存没有 binding → 源文件老于笔记文件，允许迁移并绑定 ----
            DocStore.Save(docKey, InkSerializer.SaveStrokes(
                new List<Stroke> { NotePen(10, 10, new Color4(1f, 0f, 0f, 1f)) }));
            bool changed0 = DocStore.Prepare(docKey, new[] { source });
            check("⑰ 老缓存首次绑定：同文件不误判",
                  !changed0 && DocStore.Load(docKey) != null, $"changed={changed0}");

            // ---- 同路径换文件：内容变（模拟 CopyFile 覆盖，创建时间还会被保留）→ 仍然要抓出来 ----
            File.WriteAllText(source, "v2-content-changed");
            File.SetCreationTimeUtc(source, DateTime.UtcNow.AddHours(-2));
            bool changed1 = DocStore.Prepare(docKey, new[] { source });
            string staleDoc = System.IO.Path.Combine(DocStore.Root, docKey);
            bool archived = Directory.Exists(staleDoc)
                         && Directory.GetDirectories(staleDoc, "stale-*")
                              .Any(d => Directory.GetFiles(d, "*.inkb").Length > 0);
            check("⑱ 同路径换 PDF：旧笔记归档、本次不加载",
                  changed1 && DocStore.Load(docKey) == null && archived,
                  $"changed={changed1} load={(DocStore.Load(docKey) != null)} stale={archived}");

            // ---- 新文件可以正常写自己的笔记，不会把归档带回来 ----
            DocStore.Save(docKey, InkSerializer.SaveStrokes(
                new List<Stroke> { NotePen(20, 20, new Color4(0f, 1f, 0f, 1f)) }));
            bool changed2 = DocStore.Prepare(docKey, new[] { source });
            var now = DocStore.Load(docKey);
            var nowStrokes = now == null ? new List<Stroke>() : InkSerializer.LoadStrokes(now, out _);
            check("⑲ 新文件：只读回新笔迹",
                  !changed2 && nowStrokes.Count == 1
                  && nowStrokes[0].Points.Count > 0
                  && MathF.Abs(nowStrokes[0].Points[0].X - 20f) < 1f,
                  $"changed={changed2} 笔={nowStrokes.Count}");

            // ---- PPT：同一套身份规则；旧页文件也要归档、ListPageKeys 不再看见 ----
            File.SetCreationTimeUtc(source, DateTime.UtcNow.AddHours(-2));
            PptStore.SavePage(pptKey, 256, InkSerializer.SaveStrokes(
                new List<Stroke> { NotePen(30, 30, new Color4(0f, 0f, 1f, 1f)) }));
            bool p0 = PptStore.Prepare(pptKey, source);
            check("⑳ PPT 老缓存首次绑定：同文件不误判",
                  !p0 && PptStore.LoadPage(pptKey, 256) != null, $"changed={p0}");

            File.WriteAllText(source, "v3-ppt-content-changed");
            File.SetCreationTimeUtc(source, DateTime.UtcNow.AddHours(-2));
            bool p1 = PptStore.Prepare(pptKey, source);
            check("㉑ 同路径换 PPT：旧页归档、本次不加载",
                  p1 && PptStore.LoadPage(pptKey, 256) == null
                  && !PptStore.ListPageKeys(pptKey).Contains(256),
                  $"changed={p1} keys={PptStore.ListPageKeys(pptKey).Count}");
        }
        finally
        {
            DocStore.Delete(docKey);
            PptStore.DeleteAll(pptKey);
            try { Directory.Delete(dir, true); } catch { /* 有意忽略：清理失败不影响主流程（ADR-005 D5） */ }
        }
    }
}
