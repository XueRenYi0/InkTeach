// [职责] 跨路径血缘（PDF/PPT 改名承接、复制候选导入）与 WPS PPTX 稳定页键的磁盘仿真单测。
// [测试] --unittest NoteLineage / --unittest PptSlideZipMap / --unittest DocPageSync

using System.IO.Compression;
using System.Numerics;
using System.Text;
using InkEngine;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsNoteLineageAndPptMap
{
    internal static void Register(List<(string Name, Action Body)> cases)
    {
        cases.Add((nameof(NoteLineage_PdfRename_AutoCarriesInk), NoteLineage_PdfRename_AutoCarriesInk));
        cases.Add((nameof(NoteLineage_PdfRenameAndInsertHeadPage_AlignsInk), NoteLineage_PdfRenameAndInsertHeadPage_AlignsInk));
        cases.Add((nameof(NoteLineage_PdfCopyCandidate_BlankThenImportIndependent), NoteLineage_PdfCopyCandidate_BlankThenImportIndependent));
        cases.Add((nameof(NoteLineage_DocPageSync_PdfOffPageAnnotationFollowsPage), NoteLineage_DocPageSync_PdfOffPageAnnotationFollowsPage));
        cases.Add((nameof(NoteLineage_DocPageSync_PdfOverviewOpenHotReload), NoteLineage_DocPageSync_PdfOverviewOpenHotReload));
        cases.Add((nameof(NoteLineage_ComputeForPdfMaxPagesAndSaveDocInkIdempotent), NoteLineage_ComputeForPdfMaxPagesAndSaveDocInkIdempotent));
        cases.Add((nameof(PptSlideZipMap_WpsStableSlideKeys_InsertPageNoInkCrossTalk), PptSlideZipMap_WpsStableSlideKeys_InsertPageNoInkCrossTalk));
        cases.Add((nameof(NoteLineage_PptRename_AutoCarriesInk), NoteLineage_PptRename_AutoCarriesInk));
        cases.Add((nameof(NoteLineage_PptCopyCandidate_HistoryImportIndependent), NoteLineage_PptCopyCandidate_HistoryImportIndependent));
    }

    private static readonly float[] FX = { 0.25f, 0.45f, 0.65f };
    private static readonly float[] FY = { 0.31f, 0.47f, 0.63f };

    private sealed class TempRoots : IDisposable
    {
        public readonly string Root;
        private readonly string _oldDoc;
        private readonly string _oldPpt;

        public TempRoots(string tag)
        {
            Root = Path.Combine(SelfTestTemp.Root, "lineage-" + tag + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            _oldDoc = DocStore.RootOverride;
            _oldPpt = PptStore.RootOverride;
            DocStore.RootOverride = Path.Combine(Root, "doc");
            PptStore.RootOverride = Path.Combine(Root, "ppt");
        }

        public void Dispose()
        {
            DocStore.RootOverride = _oldDoc;
            PptStore.RootOverride = _oldPpt;
            SelfTestTemp.TryDelete(Root);
        }
    }

    private static InkEngine.InkEngine NewDocEngine()
    {
        var e = new InkEngine.InkEngine { DocPageWorker = false, NowMs = 100000 };
        e.SetUiPref("restoreInk", "1");
        return e;
    }

    // ---- PDF 仿真材料 -------------------------------------------------------

    private static void MakePdf(string path, params int[] patterns)
    {
        using var doc = new PdfDocument();
        for (int i = 0; i < patterns.Length; i++)
        {
            var page = doc.AddPage();
            page.Width = XUnit.FromPoint(595);
            page.Height = XUnit.FromPoint(842);
            using var g = XGraphics.FromPdfPage(page);
            DrawPattern(g, patterns[i]);
            g.DrawRectangle(new XSolidBrush(XColors.Black), 70 + (i + 1) * 36, 792, 16, 16);
        }
        doc.Save(path);
    }

    private static void DrawPattern(XGraphics g, int id)
    {
        var black = new XSolidBrush(XColors.Black);
        switch (id)
        {
            case 0:
                g.DrawRectangle(black, 95, 170, 190, 250);
                g.DrawEllipse(new XPen(XColors.Black, 8), 310, 470, 175, 175);
                break;
            case 1:
                g.DrawLine(new XPen(XColors.Black, 22), 85, 170, 505, 665);
                g.DrawLine(new XPen(XColors.Black, 22), 505, 170, 85, 665);
                break;
            case 2:
                for (int i = 0; i < 4; i++) g.DrawRectangle(black, 95 + i * 108, 190, 46, 460);
                break;
            case 3:
                for (int i = 0; i < 5; i++) g.DrawRectangle(black, 90, 170 + i * 104, 420, 42);
                break;
            default:
                g.DrawLine(new XPen(XColors.Black, 14), 80, 650, 515, 170);
                break;
        }
    }

    private static Stroke MakeStroke(in RectF r, float fx, float fy, float fx2, float fy2)
    {
        var s = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand, Width = 8f,
            Color = new Color4(1f, 0f, 0f, 1f),
        };
        float w = r.MaxX - r.MinX, h = r.MaxY - r.MinY;
        s.AddPoint(r.MinX + fx * w, r.MinY + fy * h, 1f, 0);
        s.AddPoint(r.MinX + fx2 * w, r.MinY + fy2 * h, 1f, 8);
        return s;
    }

    private static void AddPdfStrokes(InkEngine.InkEngine e, int count)
    {
        for (int i = 0; i < count; i++)
            e.Doc.AddStroke(MakeStroke(e.DocView.At(i).Rect, FX[i], FY[i], FX[i] + 0.08f, FY[i] + 0.05f));
    }

    private static Vector2 MappedPoint(Stroke s, int index = 0)
    {
        var p = s.Points[index];
        return Vector2.Transform(new Vector2(p.X, p.Y), s.Transform);
    }

    private static void CheckRel(Stroke s, in RectF rect, float fx, float fy, string tag)
    {
        var p = MappedPoint(s);
        float ex = rect.MinX + fx * (rect.MaxX - rect.MinX);
        float ey = rect.MinY + fy * (rect.MaxY - rect.MinY);
        Check.True(MathF.Abs(p.X - ex) < 1f && MathF.Abs(p.Y - ey) < 1f,
            $"{tag} 坐标偏离：({p.X:F2},{p.Y:F2}) 期望 ({ex:F2},{ey:F2})");
    }

    // ---- PPTX 仿真材料 ------------------------------------------------------

    private static void CreatePptx(string path, int[] ids)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
        var sldIds = new StringBuilder();
        var rels = new StringBuilder();
        for (int i = 0; i < ids.Length; i++)
        {
            string rid = "rId" + (i + 2).ToString();
            sldIds.Append($"<p:sldId id=\"{ids[i]}\" r:id=\"{rid}\"/>");
            rels.Append("<Relationship Id=\"").Append(rid)
                .Append("\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide\" Target=\"slides/slide")
                .Append(i + 1).Append(".xml\"/>");
            WriteZip(zip, $"ppt/slides/slide{i + 1}.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
                + "<p:sld xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\""
                + " xmlns:p14=\"http://schemas.microsoft.com/office/powerpoint/2010/main\">"
                + $"<p:cSld><p:spTree><p:sp><p:txBody><p:p><p:r><p:t>slide {i + 1} {string.Join(",", ids)}</p:t></p:r></p:p></p:txBody></p:sp></p:spTree></p:cSld>"
                + $"<p14:creationId val=\"{1000 + i}\"/></p:sld>");
        }
        WriteZip(zip, "ppt/presentation.xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<p:presentation xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\""
            + " xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">"
            + $"<p:sldIdLst>{sldIds}</p:sldIdLst></p:presentation>");
        WriteZip(zip, "ppt/_rels/presentation.xml.rels",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
            + rels + "</Relationships>");
    }

    private static void WriteZip(ZipArchive zip, string name, string text)
    {
        var entry = zip.CreateEntry(name);
        using var w = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        w.Write(text);
    }

    private static Stroke PptLine()
    {
        var s = new Stroke();
        s.Points.Add(new InkPoint { X = 10f, Y = 10f, P = 0.5f });
        s.Points.Add(new InkPoint { X = 90f, Y = 40f, P = 0.5f });
        return s;
    }

    // ---- 1. PDF 改名（原路径删除）自动承接 ----------------------------------
    internal static void NoteLineage_PdfRename_AutoCarriesInk()
    {
        using var roots = new TempRoots("pdf-rename");
        string dir = Path.Combine(roots.Root, "work");
        Directory.CreateDirectory(dir);
        string original = Path.Combine(dir, "课件.pdf");
        string renamed = Path.Combine(dir, "课件-改名.pdf");
        string oldKey = DocStore.KeyOf(new[] { original });
        string newKey = DocStore.KeyOf(new[] { renamed });
        var e = NewDocEngine();
        try
        {
            MakePdf(original, 0, 1, 2);
            Check.True(e.OpenPdfDocument(original) == null, "打开原始 PDF 失败");
            AddPdfStrokes(e, 3);
            e.SaveDocInk(force: true);
            Check.True(DocStore.Load(oldKey) != null, "原键板书应已落盘");
            e.CloseDocument(false);
            File.Move(original, renamed);

            var e2 = NewDocEngine();
            try
            {
                Check.True(e2.OpenPdfDocument(renamed) == null, "打开改名后 PDF 失败");
                Check.Equal(3, e2.Doc.Strokes.Count);
                Check.Equal(DocSyncPromptKind.None, e2.DocSync.PromptKind);
                Check.True(string.IsNullOrEmpty(e2.DocSync.CopyCandidateKey), "改名承接不应留下复制候选");
                Check.True(e2.ToastText.Contains("已自动关联原文件"), "Toast=" + e2.ToastText);
                Check.True(File.Exists(Path.Combine(DocStore.DirOf(oldKey), "0.inkb")), "旧键板书不能删");
                Check.True(DocStore.Load(newKey) != null, "新键应深拷贝 0.inkb");
                Check.Equal(3, DocPageMetaStore.LoadMeta(newKey)?.Count ?? 0);
                Check.Equal(NoteSourceIdentity.Of(new[] { renamed }),
                    File.ReadAllText(Path.Combine(DocStore.DirOf(newKey), "identity.txt")));
                Check.True(File.Exists(Path.Combine(DocStore.DirOf(newKey), "lineage.txt")), "应更新 lineage.txt");
                Check.True(NoteLineageIndex.Load(DocStore.Root).Exists(x => x.Key == newKey && x.HasInk),
                    "索引应记录新键");
                for (int i = 0; i < 3; i++)
                    CheckRel(e2.Doc.Strokes[i], e2.DocView.At(i).Rect, FX[i], FY[i], "改名承接第" + (i + 1) + "页");
            }
            finally { if (e2.DocView.IsOpen) e2.CloseDocument(false); }
        }
        finally { if (e.DocView.IsOpen) e.CloseDocument(false); }
    }

    // ---- 2. PDF 改名 + 头部插页 ---------------------------------------------
    internal static void NoteLineage_PdfRenameAndInsertHeadPage_AlignsInk()
    {
        using var roots = new TempRoots("pdf-rename-insert");
        string dir = Path.Combine(roots.Root, "work");
        Directory.CreateDirectory(dir);
        string original = Path.Combine(dir, "原始.pdf");
        string renamed = Path.Combine(dir, "新版.pdf");
        string newKey = DocStore.KeyOf(new[] { renamed });
        var e = NewDocEngine();
        try
        {
            MakePdf(original, 0, 1, 2);
            Check.True(e.OpenPdfDocument(original) == null, "打开原始 PDF 失败");
            AddPdfStrokes(e, 3);
            e.SaveDocInk(force: true);
            e.CloseDocument(false);
            File.Move(original, renamed);
            MakePdf(renamed, 3, 0, 1, 2);   // 头部插入 1 页新内容

            var e2 = NewDocEngine();
            try
            {
                Check.True(e2.OpenPdfDocument(renamed) == null, "打开改版 PDF 失败");
                Check.Equal(4, e2.DocView.Count);
                Check.Equal(3, e2.Doc.Strokes.Count);
                Check.Equal(DocSyncPromptKind.None, e2.DocSync.PromptKind);
                for (int i = 0; i < 3; i++)
                    CheckRel(e2.Doc.Strokes[i], e2.DocView.At(i + 1).Rect, FX[i], FY[i],
                        "改名插页后第" + (i + 1) + "页");
                var meta = DocPageMetaStore.LoadMeta(newKey);
                Check.True(meta != null && meta.Count == 4, "pages.meta 应更新为 4 页");
                Check.Equal(0, meta[0].StrokeCount);
                Check.Equal(1, meta[1].StrokeCount);
                Check.Equal(1, meta[2].StrokeCount);
                Check.Equal(1, meta[3].StrokeCount);
            }
            finally { if (e2.DocView.IsOpen) e2.CloseDocument(false); }
        }
        finally { if (e.DocView.IsOpen) e.CloseDocument(false); }
    }

    // ---- 3. PDF 复制副本：默认空白 + 一键导入，清空副本不影响原件 -----------
    internal static void NoteLineage_PdfCopyCandidate_BlankThenImportIndependent()
    {
        using var roots = new TempRoots("pdf-copy");
        string dir = Path.Combine(roots.Root, "work");
        Directory.CreateDirectory(dir);
        string original = Path.Combine(dir, "原版.pdf");
        string copy = Path.Combine(dir, "副本.pdf");
        string oldKey = DocStore.KeyOf(new[] { original });
        string copyKey = DocStore.KeyOf(new[] { copy });
        var e = NewDocEngine();
        try
        {
            MakePdf(original, 0, 1, 2);
            Check.True(e.OpenPdfDocument(original) == null, "打开原件 PDF 失败");
            AddPdfStrokes(e, 3);
            e.SaveDocInk(force: true);
            e.CloseDocument(false);
            string oldInkPath = Path.Combine(DocStore.DirOf(oldKey), "0.inkb");
            string oldMetaPath = Path.Combine(DocStore.DirOf(oldKey), "pages.meta");
            byte[] origInk = File.ReadAllBytes(oldInkPath);
            byte[] origMeta = File.ReadAllBytes(oldMetaPath);
            File.Copy(original, copy);

            var e2 = NewDocEngine();
            try
            {
                Check.True(e2.OpenPdfDocument(copy) == null, "打开副本 PDF 失败");
                Check.Equal(DocSyncPromptKind.CopyCandidate, e2.DocSync.PromptKind);
                Check.Equal(0, e2.Doc.Strokes.Count);
                Check.Equal(oldKey, e2.DocSync.CopyCandidateKey);
                Check.Equal("导入板书", e2.DocSync.PromptPrimaryLabel);
                Check.Equal("保持空白", e2.DocSync.PromptSecondaryLabel);
                Check.True(e2.DocSync.PromptLine1.Contains("检测到原件"), "Line1=" + e2.DocSync.PromptLine1);
                Check.True(!File.Exists(Path.Combine(DocStore.DirOf(copyKey), "0.inkb")), "副本默认不能自动落墨");

                Check.True(e2.ImportCopyCandidateInk(), "导入原件板书失败");
                Check.Equal(3, e2.Doc.Strokes.Count);
                Check.Equal(DocSyncPromptKind.None, e2.DocSync.PromptKind);
                Check.True(string.IsNullOrEmpty(e2.DocSync.CopyCandidateKey));
                Check.True(e2.ToastText.Contains("导入板书（与原件独立）"), "Toast=" + e2.ToastText);
                Check.True(File.Exists(Path.Combine(DocStore.DirOf(copyKey), "0.inkb")), "副本键应写入独立 0.inkb");
                Check.True(origInk.AsSpan().SequenceEqual(File.ReadAllBytes(oldInkPath)), "原件 0.inkb 不应被改");
                Check.True(origMeta.AsSpan().SequenceEqual(File.ReadAllBytes(oldMetaPath)), "原件 pages.meta 不应被改");

                e2.ClearDocMarks();
                Check.True(DocStore.Load(copyKey) == null, "清空副本应删副本板书");
                Check.True(DocStore.Load(oldKey) != null, "清空副本不能删原件板书");
                Check.True(origInk.AsSpan().SequenceEqual(File.ReadAllBytes(oldInkPath)), "清空副本不能改原件");
            }
            finally { if (e2.DocView.IsOpen) e2.CloseDocument(false); }

            var e3 = NewDocEngine();
            try
            {
                Check.True(e3.OpenPdfDocument(original) == null, "重新打开原件失败");
                Check.Equal(3, e3.Doc.Strokes.Count);
            }
            finally { if (e3.DocView.IsOpen) e3.CloseDocument(false); }
        }
        finally { if (e.DocView.IsOpen) e.CloseDocument(false); }
    }

    // ---- 4. PDF 页外批注（距离页边 80px）跟随对应页 -------------------------
    internal static void NoteLineage_DocPageSync_PdfOffPageAnnotationFollowsPage()
    {
        using var roots = new TempRoots("pdf-offpage");
        string dir = Path.Combine(roots.Root, "work");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "live.pdf");
        string key = DocStore.KeyOf(new[] { path });
        var e = new InkEngine.InkEngine { DocPageWorker = false, NowMs = 100000 };
        try
        {
            MakePdf(path, 0, 1);
            Check.True(e.OpenPdfDocument(path) == null, "打开 PDF 失败");
            var oldRect = e.DocView.At(1).Rect;
            float h = oldRect.MaxY - oldRect.MinY;
            var s = new Stroke { Tool = Tool.Pen, Kind = StrokeKind.Freehand, Width = 8f, Color = new Color4(1f, 0f, 0f, 1f) };
            s.AddPoint(oldRect.MinX - 80f, oldRect.MinY + 0.4f * h, 1f, 0);
            s.AddPoint(oldRect.MinX - 100f, oldRect.MinY + 0.45f * h, 1f, 8);
            e.Doc.AddStroke(s);

            MakePdf(path, 2, 0, 1);   // 头部插入 1 页
            Check.True(e.CheckDocSourceChanged(), "应检测到 PDF 变更");
            Check.True(e.ReloadCurrentPdfDocument(), "热同步失败");
            Check.Equal(3, e.DocView.Count);
            Check.Equal(1, e.Doc.Strokes.Count);
            var newRect = e.DocView.At(2).Rect;
            Check.Equal(0, DocPageAligner.CountStrokesPerPage(
                new List<RectF> { e.DocView.At(0).Rect, e.DocView.At(1).Rect, newRect }, e.Doc.Strokes)[1]);
            var p = MappedPoint(e.Doc.Strokes[0]);
            float ex = newRect.MinX - 80f;
            float ey = newRect.MinY + 0.4f * (newRect.MaxY - newRect.MinY);
            Check.True(MathF.Abs(p.X - ex) < 1f && MathF.Abs(p.Y - ey) < 1f,
                $"页外批注坐标偏离：({p.X:F2},{p.Y:F2}) 期望 ({ex:F2},{ey:F2})");
            var meta = DocPageMetaStore.LoadMeta(key);
            Check.Equal(1, meta[2].StrokeCount);
        }
        finally { if (e.DocView.IsOpen) e.CloseDocument(false); }
    }

    // ---- 5. PDF 文档概览打开时热同步：缩略图安全重绑 -------------------------
    internal static void NoteLineage_DocPageSync_PdfOverviewOpenHotReload()
    {
        using var roots = new TempRoots("pdf-overview");
        string dir = Path.Combine(roots.Root, "work");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "live.pdf");
        var e = NewDocEngine();
        try
        {
            MakePdf(path, 0, 1);
            Check.True(e.OpenPdfDocument(path) == null, "打开 PDF 失败");
            e.ToggleDocOverviewFromUi();
            Check.True(e.DocOverview.Open, "概览侧栏应打开");
            var oldThumbs = e.DocOverview.Thumbs;
            Check.True(oldThumbs != null, "概览应绑定缩略图");
            Check.Equal(2, e.DocOverviewLayoutNow().PageCount);

            MakePdf(path, 2, 0, 1);
            Check.True(e.CheckDocSourceChanged(), "应检测到页面新增");
            Check.True(e.ReloadCurrentPdfDocument(), "热同步失败");
            Check.Equal(3, e.DocView.Count);
            Check.True(e.DocOverview.Open, "热同步后概览应保持打开");
            Check.True(e.DocOverview.Thumbs != null, "缩略图缓存应重绑");
            Check.True(!ReferenceEquals(oldThumbs, e.DocOverview.Thumbs), "应重建缩略图缓存");
            Check.Equal(-1, e.DocOverview.LastFollowPage);
            Check.Equal(3, e.DocOverviewLayoutNow().PageCount);
        }
        finally { if (e.DocView.IsOpen) e.CloseDocument(false); }
    }

    // ---- 5b. ComputeForPdf maxPages 上限 + 连续 SaveDocInk 幂等索引 -------------
    internal static void NoteLineage_ComputeForPdfMaxPagesAndSaveDocInkIdempotent()
    {
        using var roots = new TempRoots("pdf-maxpages");
        string dir = Path.Combine(roots.Root, "work");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "many.pdf");
        string key = DocStore.KeyOf(new[] { path });
        var e = NewDocEngine();
        try
        {
            MakePdf(path, 0, 1, 2, 3);
            Check.True(Pdfium.Open(path, out var doc, out string err), "打开 PDF 失败：" + err);
            try
            {
                Check.Equal(4, doc.PageCount);
                var limited = DocPageFingerprint.ComputeForPdf(doc, maxPages: 2);
                Check.Equal(2, limited.Count);
                var full = DocPageFingerprint.ComputeForPdf(doc);
                Check.Equal(4, full.Count);
                for (int i = 0; i < 2; i++)
                {
                    Check.Equal(full[i].HashH, limited[i].HashH);
                    Check.Equal(full[i].HashV, limited[i].HashV);
                    Check.Equal(full[i].IsBlank, limited[i].IsBlank);
                }
                Check.Equal(0, DocPageFingerprint.ComputeForPdf(doc, maxPages: 0).Count);
            }
            finally { doc.Dispose(); }

            Check.True(e.OpenPdfDocument(path) == null, "打开 PDF 失败");
            AddPdfStrokes(e, 3);
            e.SaveDocInk(force: true);
            string indexPath = Path.Combine(DocStore.Root, NoteLineageIndex.IndexFileName);
            Check.True(File.Exists(indexPath), "首次保存应写出索引文件");
            byte[] indexAfterFirst = File.ReadAllBytes(indexPath);
            Check.Equal(key, e.DocSync.IndexedKey);
            Check.True(e.DocSync.IndexedHasInk, "保存后索引缓存应标记 HasInk");

            e.SaveDocInk(force: true);
            Check.True(indexAfterFirst.AsSpan().SequenceEqual(File.ReadAllBytes(indexPath)),
                "连续第二次 SaveDocInk 应命中 O(1) 缓存，不改写索引");
            var entries = NoteLineageIndex.Load(DocStore.Root);
            Check.Equal(1, entries.Count);
            Check.Equal(key, entries[0].Key);
            Check.True(entries[0].HasInk, "索引应保持 HasInk=true 且未被破坏");
            Check.True(DocStore.Load(key) != null, "连续两次 SaveDocInk 后板书文件应仍可读");
            Check.Equal(4, DocPageMetaStore.LoadMeta(key)?.Count ?? 0);
        }
        finally
        {
            if (e.DocView.IsOpen) e.CloseDocument(false);
        }
    }

    // ---- 6. WPS PPTX 稳定页键 -------------------------------------------------
    internal static void PptSlideZipMap_WpsStableSlideKeys_InsertPageNoInkCrossTalk()
    {
        string dir = Path.Combine(SelfTestTemp.Root, "lineage-pptzip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "wps.pptx");
            CreatePptx(path, new[] { 256, 257, 258 });
            Check.Equal(256, PptSlideZipMap.ResolveSlideKey(path, 1));
            Check.Equal(257, PptSlideZipMap.ResolveSlideKey(path, 2));
            Check.Equal(258, PptSlideZipMap.ResolveSlideKey(path, 3));
            Check.Equal(-4, PptSlideZipMap.ResolveSlideKey(path, 4));

            CreatePptx(path, new[] { 259, 256, 257, 258 });
            Check.Equal(259, PptSlideZipMap.ResolveSlideKey(path, 1));
            Check.Equal(256, PptSlideZipMap.ResolveSlideKey(path, 2));
            Check.Equal(257, PptSlideZipMap.ResolveSlideKey(path, 3));
            Check.Equal(258, PptSlideZipMap.ResolveSlideKey(path, 4));

            string fallbackPath = Path.Combine(dir, "creation.pptx");
            CreatePptx(fallbackPath, new[] { 0, 257, 258 });
            int stable = PptSlideZipMap.ResolveSlideKey(fallbackPath, 1);
            Check.True(stable > 0 && (stable & 0x40000000) != 0, $"creationId 兜底应为稳定正整数，实际 {stable}");
            Check.Equal(stable, PptSlideZipMap.ResolveSlideKey(fallbackPath, 1));
            Check.Equal(257, PptSlideZipMap.ResolveSlideKey(fallbackPath, 2));

            string oldPpt = Path.Combine(dir, "old.ppt");
            File.WriteAllBytes(oldPpt, new byte[] { 1, 2, 3 });
            Check.Equal(-2, PptSlideZipMap.ResolveSlideKey(oldPpt, 2));
            Check.Equal(-1, PptSlideZipMap.ResolveSlideKey("", 0));
            Check.Equal(-3, PptSlideZipMap.ResolveSlideKey(Path.Combine(dir, "missing.pptx"), 3));
        }
        finally { SelfTestTemp.TryDelete(dir); }
    }

    // ---- 7. PPT 改名（原路径删除）自动承接 ----------------------------------
    internal static void NoteLineage_PptRename_AutoCarriesInk()
    {
        using var roots = new TempRoots("ppt-rename");
        string dir = Path.Combine(roots.Root, "work");
        Directory.CreateDirectory(dir);
        string oldPath = Path.Combine(dir, "原课件.pptx");
        string newPath = Path.Combine(dir, "改名课件.pptx");
        string oldKey = "olddeck";
        string newKey = "newdeck";
        bool oldNoWin = PptLaunch.NoShowWindowForTest;
        PptLaunch.NoShowWindowForTest = true;
        var e = new InkEngine.InkEngine { NowMs = 1000 };
        e.SetUiPref("restoreInk", "1");
        var src = new PptFakeSource
        {
            Showing = true, Slide = 1, Total = 3, SlideId = 256, Key = oldKey, FullName = oldPath,
        };
        e.AttachPptSource(src, watch: false);
        try
        {
            CreatePptx(oldPath, new[] { 256, 257, 258 });
            e.StepPpt();
            Check.True(e.PptMode && e.Doc.PageKey == 256, "应进入第 1 页放映");
            e.Doc.AddStroke(PptLine());
            src.Showing = false;
            e.StepPpt();
            Check.True(!e.PptMode, "应退出放映");
            Check.True(PptStore.HasPageFile(oldKey, 256), "原键页板书应已落盘");
            Check.True(NoteLineageIndex.HasIndex(PptStore.Root), "应写入 PPT 血缘索引");

            File.Move(oldPath, newPath);
            src.Showing = true;
            src.Key = newKey;
            src.FullName = newPath;
            src.Slide = 1;
            src.SlideId = 256;
            src.Total = 3;
            e.StepPpt();
            Check.True(e.PptMode, "应再次进入放映");
            Check.Equal(256, e.Doc.PageKey);
            Check.Equal(1, e.Doc.Strokes.Count);
            Check.True(e.ToastText.Contains("已自动关联原课件"), "Toast=" + e.ToastText);
            Check.True(PptStore.HasPageFile(newKey, 256), "新键应深拷贝页板书");
            Check.True(File.Exists(Path.Combine(PptStore.Root, newKey, "slidemap.txt")), "应复制 slidemap.txt");
            Check.True(Directory.Exists(Path.Combine(PptStore.Root, newKey, "sessions")), "应复制 sessions/");
            Check.Equal(NoteSourceIdentity.Of(new[] { newPath }),
                File.ReadAllText(Path.Combine(PptStore.Root, newKey, "identity.txt")));
            Check.True(File.Exists(Path.Combine(PptStore.Root, newKey, "lineage.txt")), "应更新 lineage.txt");
            Check.True(NoteLineageIndex.Load(PptStore.Root).Exists(x => x.Key == newKey && x.HasInk),
                "索引应记录新键");
            Check.True(PptStore.HasPageFile(oldKey, 256), "旧键板书不能删");
        }
        finally
        {
            if (e.PptMode) { src.Showing = false; e.StepPpt(); }
            PptLaunch.NoShowWindowForTest = oldNoWin;
        }
    }

    // ---- 8. PPT 复制副本：默认空白 + 历史候选导入独立 -----------------------
    internal static void NoteLineage_PptCopyCandidate_HistoryImportIndependent()
    {
        using var roots = new TempRoots("ppt-copy");
        string dir = Path.Combine(roots.Root, "work");
        Directory.CreateDirectory(dir);
        string origPath = Path.Combine(dir, "原版.pptx");
        string copyPath = Path.Combine(dir, "原版-2班.pptx");
        string oldKey = "origdeck";
        string copyKey = "copydeck";
        bool oldNoWin = PptLaunch.NoShowWindowForTest;
        PptLaunch.NoShowWindowForTest = true;
        var e = new InkEngine.InkEngine { NowMs = 1000 };
        e.SetUiPref("restoreInk", "1");
        var src = new PptFakeSource
        {
            Showing = true, Slide = 1, Total = 3, SlideId = 256, Key = oldKey, FullName = origPath,
        };
        e.AttachPptSource(src, watch: false);
        try
        {
            CreatePptx(origPath, new[] { 256, 257, 258 });
            e.StepPpt();
            e.Doc.AddStroke(PptLine());
            src.Slide = 2;
            src.SlideId = 257;
            e.StepPpt();
            e.Doc.AddStroke(PptLine());
            src.Showing = false;
            e.StepPpt();
            Check.True(PptStore.HasPageFile(oldKey, 256) && PptStore.HasPageFile(oldKey, 257),
                "原件两页板书应已落盘");
            string old256 = Path.Combine(PptStore.Root, oldKey, "00000256.inkb");
            string old257 = Path.Combine(PptStore.Root, oldKey, "00000257.inkb");
            byte[] src256 = File.ReadAllBytes(old256);
            byte[] src257 = File.ReadAllBytes(old257);
            File.Copy(origPath, copyPath);

            src.Showing = true;
            src.Key = copyKey;
            src.FullName = copyPath;
            src.Slide = 1;
            src.SlideId = 256;
            src.Total = 3;
            e.StepPpt();
            Check.True(e.PptMode, "副本应能进入放映");
            Check.Equal(0, e.Doc.Strokes.Count);
            Check.True(e.ToastText.Contains("检测到原件"), "Toast=" + e.ToastText);

            e.RefreshPptHistoryList();
            Check.True(e.PptHistoryVisibleCount >= 1, "历史列表应包含候选");
            var info = e.PptHistorySessionAt(0);
            Check.True(info != null, "历史候选条目为空");
            Check.Equal("copy:" + oldKey, info.Id);
            Check.Equal("原件·原版.pptx", info.TimeOverride);
            Check.Equal("复制导入原件板书", info.DetailOverride);

            Check.True(e.LoadPptHistorySession(info), "点击候选应导入原件板书");
            Check.Equal(1, e.Doc.Strokes.Count);
            Check.Equal(1, e.Doc.StrokesOf(257)?.Count ?? 0);
            Check.Equal(256, e.Doc.PageKey);
            Check.True(PptStore.HasPageFile(copyKey, 256) && PptStore.HasPageFile(copyKey, 257),
                "副本键应深拷贝全部页");
            Check.True(src256.AsSpan().SequenceEqual(File.ReadAllBytes(old256)), "导入不能改原件第 1 页");
            Check.True(src257.AsSpan().SequenceEqual(File.ReadAllBytes(old257)), "导入不能改原件第 2 页");

            PptStore.DeleteAll(copyKey);
            Check.True(!PptStore.HasPageFile(copyKey, 256), "删除副本页文件应成功");
            Check.True(PptStore.HasPageFile(oldKey, 256) && PptStore.HasPageFile(oldKey, 257),
                "清空副本不能影响原件板书");
            Check.True(src256.AsSpan().SequenceEqual(File.ReadAllBytes(old256)), "清空副本后原件仍保持原字节");
        }
        finally
        {
            if (e.PptMode) { src.Showing = false; e.StepPpt(); }
            PptLaunch.NoShowWindowForTest = oldNoWin;
        }
    }
}
