// [职责] PDF 页同步 L1 仿真测试：无锁读取 / 页指纹对齐 / 孤儿页 / 导出底页防覆盖 / 热同步。
// [测试] --unittest DocPageSync
using System.Numerics;
using InkEngine;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Vortice.Mathematics;
namespace InkTeach;
internal static class UnitTestsDocPageSync
{
    internal static void Register(List<(string Name, Action Body)> cases)
    {
        cases.Add((nameof(DocPageSync_UnlockedOverwrite_WhileOpen), DocPageSync_UnlockedOverwrite_WhileOpen));
        cases.Add((nameof(DocPageSync_InsertPages_HeadMiddleTail), DocPageSync_InsertPages_HeadMiddleTail));
        cases.Add((nameof(DocPageSync_DeletePage_OrphansAndRecovery), DocPageSync_DeletePage_OrphansAndRecovery));
        cases.Add((nameof(DocPageSync_ReorderPages_FollowTheirPages), DocPageSync_ReorderPages_FollowTheirPages));
        cases.Add((nameof(DocPageSync_CrossResolution_RescaleWithinOnePixel), DocPageSync_CrossResolution_RescaleWithinOnePixel));
        cases.Add((nameof(DocPageSync_UnrelatedPdf_ArchivesAndBlank), DocPageSync_UnrelatedPdf_ArchivesAndBlank));
        cases.Add((nameof(DocPageSync_ExternalModifiedExport_RejectsStaleBase), DocPageSync_ExternalModifiedExport_RejectsStaleBase));
        cases.Add((nameof(DocPageSync_HotReload_PromptAndRemap), DocPageSync_HotReload_PromptAndRemap));
    }
    // ---- 造真实 PDF --------------------------------------------------------
    private static string TempDir(string tag)
    {
        string dir = Path.Combine(SelfTestTemp.Root, "docpagesync-" + tag + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
    private static void TryDeleteDir(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        catch { /* 清理失败不影响测试结果 */ }
    }
    private static void MakePdf(string path, params int[] patterns)
        => MakePdfSize(path, 595, 842, patterns);
    private static void MakePdfSize(string path, float pageW, float pageH, params int[] patterns)
    {
        using var doc = new PdfDocument();
        for (int i = 0; i < patterns.Length; i++)
        {
            var page = doc.AddPage();
            page.Width = XUnit.FromPoint(pageW);
            page.Height = XUnit.FromPoint(pageH);
            using var g = XGraphics.FromPdfPage(page);
            DrawPattern(g, patterns[i]);
            // 页脚模拟页码（在 92% 裁剪线以下，不参与指纹）。
            g.DrawRectangle(new XSolidBrush(XColors.Black), 70 + (i + 1) * 36, pageH - 50, 16, 16);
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
                for (int i = 0; i < 4; i++)
                    g.DrawRectangle(black, 95 + i * 108, 190, 46, 460);
                break;
            case 3:
                for (int i = 0; i < 5; i++)
                    g.DrawRectangle(black, 90, 170 + i * 104, 420, 42);
                break;
            case 10:
                g.DrawEllipse(black, 165, 175, 270, 270);
                g.DrawRectangle(new XPen(XColors.Black, 14), 100, 510, 390, 120);
                break;
            case 11:
                for (int i = 0; i < 3; i++)
                    g.DrawRectangle(black, 90 + i * 170, 170, 70, 500);
                break;
            case 12:
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                        if ((r + c) % 2 == 0)
                            g.DrawRectangle(black, 105 + c * 132, 180 + r * 170, 105, 130);
                break;
            default:
                g.DrawLine(new XPen(XColors.Black, 14), 80, 650, 515, 170);
                break;
        }
    }
    private static List<DocPageFp> FpsOf(string path)
    {
        bool ok = Pdfium.Open(path, out var doc, out string err);
        Check.True(ok, "Pdfium.Open 失败：" + err);
        try { return DocPageFingerprint.ComputeForPdf(doc); }
        finally { doc.Dispose(); }
    }
    private static List<RectF> MakeRects(int count, float width, float gap = 24f)
    {
        float height = width * 842f / 595f;
        var list = new List<RectF>(count);
        float cx = width * 0.5f;
        float y = 0f;
        for (int i = 0; i < count; i++)
        {
            list.Add(new RectF { MinX = cx - width * 0.5f, MinY = y, MaxX = cx + width * 0.5f, MaxY = y + height });
            y += height + gap;
        }
        return list;
    }
    private static List<OldPageInfo> OldPages(List<DocPageFp> fps, List<RectF> rects, int[] strokes)
    {
        var list = new List<OldPageInfo>();
        for (int i = 0; i < rects.Count; i++)
            list.Add(new OldPageInfo
            {
                Index = i, Fp = fps[i], Rect = rects[i],
                StrokeCount = strokes != null && i < strokes.Length ? strokes[i] : 0,
            });
        return list;
    }
    private static List<NewPageInfo> NewPages(List<DocPageFp> fps, List<RectF> rects)
    {
        var list = new List<NewPageInfo>();
        for (int i = 0; i < rects.Count; i++)
            list.Add(new NewPageInfo { Index = i, Fp = fps[i], Rect = rects[i] });
        return list;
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
    // ---- 1. 无锁读取 --------------------------------------------------------
    internal static void DocPageSync_UnlockedOverwrite_WhileOpen()
    {
        string dir = TempDir("lock");
        string path = Path.Combine(dir, "a.pdf");
        try
        {
            MakePdf(path, 0, 1);
            Check.True(Pdfium.Open(path, out var oldDoc, out string err), "首次打开失败：" + err);
            try
            {
                Check.Equal(2, oldDoc.PageCount);
                // 打开期间直接原地覆写同名文件（新增 1 页）：不锁句柄，不抛共享冲突。
                MakePdf(path, 0, 1, 2);
                var oldRender = oldDoc.RenderPage(0, 48, 64);
                Check.True(oldRender != null && oldRender.Length == 48 * 64 * 4, "旧页面快照仍可渲染");
                Check.Equal(2, oldDoc.PageCount);
            }
            finally { oldDoc.Dispose(); }
            Check.True(Pdfium.Open(path, out var newDoc, out err), "覆写后重开失败：" + err);
            try { Check.Equal(3, newDoc.PageCount); }
            finally { newDoc.Dispose(); }
        }
        finally { TryDeleteDir(dir); }
    }
    // ---- 2. 头部 / 中间 / 尾部插页 -----------------------------------------
    internal static void DocPageSync_InsertPages_HeadMiddleTail()
    {
        string dir = TempDir("insert");
        string path = Path.Combine(dir, "doc.pdf");
        try
        {
            MakePdf(path, 0, 1, 2);
            var oldFps = FpsOf(path);
            var oldRects = MakeRects(3, 1200f);
            var oldStrokes = new List<Stroke>();
            var fx = new[] { 0.22f, 0.31f, 0.43f };
            var fy = new[] { 0.33f, 0.41f, 0.52f };
            for (int i = 0; i < 3; i++)
                oldStrokes.Add(MakeStroke(oldRects[i], fx[i], fy[i], fx[i] + 0.1f, fy[i] + 0.05f));
            var oldPages = OldPages(oldFps, oldRects, new[] { 1, 1, 1 });
            CheckInsertCase(path, oldPages, oldStrokes, oldRects, fx, fy,
                            new[] { 3, 0, 1, 2 }, new[] { 1, 2, 3 }, 0, "头部插页");
            CheckInsertCase(path, oldPages, oldStrokes, oldRects, fx, fy,
                            new[] { 0, 3, 1, 2 }, new[] { 0, 2, 3 }, 1, "中间插页");
            CheckInsertCase(path, oldPages, oldStrokes, oldRects, fx, fy,
                            new[] { 0, 1, 2, 3 }, new[] { 0, 1, 2 }, 3, "尾部加页");
            for (int i = 0; i < oldStrokes.Count; i++)
                Check.True(oldStrokes[i].Transform.IsIdentity, "原笔画对象不应被就地改动");
        }
        finally { TryDeleteDir(dir); }
    }
    private static void CheckInsertCase(string path, List<OldPageInfo> oldPages,
                                        List<Stroke> oldStrokes, List<RectF> oldRects,
                                        float[] fx, float[] fy, int[] newPatterns,
                                        int[] expectedNewIdx, int insertedIdx, string tag)
    {
        MakePdf(path, newPatterns);
        var newFps = FpsOf(path);
        var newRects = MakeRects(newPatterns.Length, 1360f);
        var newPages = NewPages(newFps, newRects);
        var align = DocPageAligner.Align(oldPages, newPages);
        Check.True(align.IsSameDocument, tag + " 应判为同一文档");
        Check.Equal(3, align.Matches.Count);
        for (int i = 0; i < 3; i++)
        {
            var m = align.Matches.Find(x => x.OldIndex == i);
            Check.Equal(expectedNewIdx[i], m.NewIndex);
            Check.True(m.Similarity >= DocPageAligner.HighSim, $"{tag} 旧{i} 相似度 {m.Similarity:F3}");
        }
        Check.Equal(1, align.InsertedNewPages.Count);
        Check.Equal(insertedIdx, align.InsertedNewPages[0]);
        Check.True(align.NeedsRemap, tag + " 应有页布局变化");
        var remap = DocPageAligner.RemapStrokes(oldPages, newPages, align, oldStrokes);
        Check.Equal(3, remap.MappedStrokes.Count);
        Check.Equal(0, remap.Orphans.Count);
        for (int i = 0; i < 3; i++)
            CheckRel(remap.MappedStrokes[i], newRects[expectedNewIdx[i]], fx[i], fy[i], tag + " 旧" + i);
        var counts = DocPageAligner.CountStrokesPerPage(newRects, remap.MappedStrokes);
        Check.Equal(0, counts[insertedIdx]);
    }
    // ---- 3. 删页 + 孤儿页保存 / 找回 / 清空 ---------------------------------
    internal static void DocPageSync_DeletePage_OrphansAndRecovery()
    {
        string dir = TempDir("orphan");
        string path = Path.Combine(dir, "doc.pdf");
        string storeKey = "docpagesync-orphan-" + Guid.NewGuid().ToString("N");
        try
        {
            MakePdf(path, 0, 1, 2);
            var oldFps = FpsOf(path);
            var oldRects = MakeRects(3, 1200f);
            var oldStrokes = new List<Stroke>
            {
                MakeStroke(oldRects[0], 0.25f, 0.30f, 0.35f, 0.36f),
                MakeStroke(oldRects[1], 0.40f, 0.45f, 0.52f, 0.55f),
                MakeStroke(oldRects[2], 0.60f, 0.62f, 0.70f, 0.70f),
            };
            var oldPages = OldPages(oldFps, oldRects, new[] { 1, 1, 1 });
            // SaveMeta / LoadMeta 往返（含页指纹、矩形、笔画数）。
            var entries = new List<DocPageMetaEntry>();
            for (int i = 0; i < 3; i++)
                entries.Add(new DocPageMetaEntry
                {
                    Index = i, Rect = oldRects[i], StrokeCount = 1, Fp = oldFps[i],
                });
            DocPageMetaStore.SaveMeta(storeKey, entries);
            var loadedMeta = DocPageMetaStore.LoadMeta(storeKey);
            Check.True(loadedMeta != null && loadedMeta.Count == 3, "pages.meta 往返失败");
            Check.Equal(oldFps[1].HashH, loadedMeta[1].Fp.HashH);
            Check.Equal(oldFps[2].HashV, loadedMeta[2].Fp.HashV);
            Check.True(DocPageAligner.RectNearlyEqual(oldRects[0], loadedMeta[0].Rect), "meta 矩形往返失败");
            MakePdf(path, 0, 2);
            var newFps = FpsOf(path);
            var newRects = MakeRects(2, 1200f);
            var newPages = NewPages(newFps, newRects);
            var align = DocPageAligner.Align(oldPages, newPages);
            Check.True(align.IsSameDocument, "删一页后仍应同文档");
            Check.Equal(0, align.Matches.Find(x => x.OldIndex == 0).NewIndex);
            Check.Equal(1, align.Matches.Find(x => x.OldIndex == 2).NewIndex);
            Check.Equal(1, align.OrphanOldPages.Count);
            Check.Equal(1, align.OrphanOldPages[0]);
            var remap = DocPageAligner.RemapStrokes(oldPages, newPages, align, oldStrokes);
            Check.Equal(2, remap.MappedStrokes.Count);
            Check.Equal(1, remap.Orphans.Count);
            var orphan = remap.Orphans[0];
            Check.Equal(2, orphan.OldPageNumber);
            Check.Equal(1, orphan.Strokes.Count);
            CheckRel(remap.MappedStrokes[0], newRects[0], 0.25f, 0.30f, "删页后旧0");
            CheckRel(remap.MappedStrokes[1], newRects[1], 0.60f, 0.62f, "删页后旧2");
            string orphanId = DocPageMetaStore.SaveOrphan(storeKey, orphan);
            Check.True(!string.IsNullOrEmpty(orphanId), "孤儿页保存失败");
            var listed = DocPageMetaStore.ListOrphans(storeKey);
            Check.Equal(1, listed.Count);
            Check.Equal(2, listed[0].OldPage);
            Check.Equal(1, listed[0].StrokeCount);
            var recovered = DocPageMetaStore.LoadOrphanStrokes(storeKey, orphanId, newRects[0],
                                                              out int oldPage, out int count);
            Check.Equal(2, oldPage);
            Check.Equal(1, count);
            Check.Equal(1, recovered.Count);
            CheckRel(recovered[0], newRects[0], 0.40f, 0.45f, "孤儿页贴到新页");
            DocPageMetaStore.DeleteAllOrphans(storeKey);
            Check.Equal(0, DocPageMetaStore.ListOrphans(storeKey).Count);
        }
        finally
        {
            TryDeleteDir(dir);
            TryDeleteDir(DocStore.DirOf(storeKey));
        }
    }
    // ---- 4. 调换页序 --------------------------------------------------------
    internal static void DocPageSync_ReorderPages_FollowTheirPages()
    {
        string dir = TempDir("reorder");
        string path = Path.Combine(dir, "doc.pdf");
        try
        {
            MakePdf(path, 0, 1, 2);
            var oldFps = FpsOf(path);
            var oldRects = MakeRects(3, 1200f);
            var oldStrokes = new List<Stroke>
            {
                MakeStroke(oldRects[0], 0.20f, 0.30f, 0.30f, 0.35f),
                MakeStroke(oldRects[1], 0.35f, 0.45f, 0.45f, 0.50f),
                MakeStroke(oldRects[2], 0.50f, 0.55f, 0.60f, 0.62f),
            };
            var oldPages = OldPages(oldFps, oldRects, new[] { 1, 1, 1 });
            MakePdf(path, 2, 0, 1);      // 原 [1,2,3] → [3,1,2]
            var newFps = FpsOf(path);
            var newRects = MakeRects(3, 1200f);
            var newPages = NewPages(newFps, newRects);
            var align = DocPageAligner.Align(oldPages, newPages);
            Check.True(align.IsSameDocument, "调换页序应同文档");
            Check.Equal(3, align.Matches.Count);
            Check.Equal(1, align.Matches.Find(x => x.OldIndex == 0).NewIndex);
            Check.Equal(2, align.Matches.Find(x => x.OldIndex == 1).NewIndex);
            Check.Equal(0, align.Matches.Find(x => x.OldIndex == 2).NewIndex);
            Check.Equal(DocPageMatchKind.Reordered, align.Matches.Find(x => x.OldIndex == 2).Kind);
            Check.True(align.NeedsRemap, "调序后应重映射");
            var remap = DocPageAligner.RemapStrokes(oldPages, newPages, align, oldStrokes);
            Check.Equal(3, remap.MappedStrokes.Count);
            Check.Equal(0, remap.Orphans.Count);
            CheckRel(remap.MappedStrokes[0], newRects[1], 0.20f, 0.30f, "调序 旧0");
            CheckRel(remap.MappedStrokes[1], newRects[2], 0.35f, 0.45f, "调序 旧1");
            CheckRel(remap.MappedStrokes[2], newRects[0], 0.50f, 0.55f, "调序 旧2");
        }
        finally { TryDeleteDir(dir); }
    }
    // ---- 5. 跨分辨率 / DPI ------------------------------------------------
    internal static void DocPageSync_CrossResolution_RescaleWithinOnePixel()
    {
        string dir = TempDir("dpi");
        string path = Path.Combine(dir, "doc.pdf");
        try
        {
            MakePdf(path, 0, 2);
            var fps = FpsOf(path);
            var oldRects = MakeRects(2, 1920f);
            var newRects = MakeRects(2, 2560f);
            var oldPages = OldPages(fps, oldRects, new[] { 1, 1 });
            var newPages = NewPages(fps, newRects);
            var align = DocPageAligner.Align(oldPages, newPages);
            Check.True(align.IsSameDocument, "同一 PDF 跨分辨率应同文档");
            Check.Equal(2, align.Matches.Count);
            Check.True(align.NeedsRemap, "矩形变化应重映射");
            var fx = new[] { 0.237f, 0.641f };
            var fy = new[] { 0.371f, 0.583f };
            var oldStrokes = new List<Stroke>
            {
                MakeStroke(oldRects[0], fx[0], fy[0], fx[0] + 0.06f, fy[0] + 0.04f),
                MakeStroke(oldRects[1], fx[1], fy[1], fx[1] + 0.06f, fy[1] + 0.04f),
            };
            var remap = DocPageAligner.RemapStrokes(oldPages, newPages, align, oldStrokes);
            Check.Equal(2, remap.MappedStrokes.Count);
            CheckRel(remap.MappedStrokes[0], newRects[0], fx[0], fy[0], "DPI 第1页");
            CheckRel(remap.MappedStrokes[1], newRects[1], fx[1], fy[1], "DPI 第2页");
            // 旧/新矩形几乎全等：零改动保留原笔画对象。
            var samePages = NewPages(fps, oldRects);
            var alignSame = DocPageAligner.Align(oldPages, samePages);
            Check.True(!alignSame.NeedsRemap, "矩形全等不应重映射");
            var remapSame = DocPageAligner.RemapStrokes(oldPages, samePages, alignSame, oldStrokes);
            Check.True(ReferenceEquals(oldStrokes[0], remapSame.MappedStrokes[0]), "全等时应保留原笔画对象");
        }
        finally { TryDeleteDir(dir); }
    }
    // ---- 6. 同路径换成完全无关的 PDF --------------------------------------
    internal static void DocPageSync_UnrelatedPdf_ArchivesAndBlank()
    {
        string dir = TempDir("unrelated");
        string path = Path.Combine(dir, "doc.pdf");
        string pathB = Path.Combine(dir, "other.pdf");
        string key = DocStore.KeyOf(new[] { path });
        try
        {
            MakePdf(path, 0, 1, 2);
            MakePdfSize(pathB, 420, 842, 10, 11, 12);
            var oldFps = FpsOf(path);
            var newFps = FpsOf(pathB);
            var rects = MakeRects(3, 1200f);
            var oldPages = OldPages(oldFps, rects, new[] { 1, 1, 1 });
            var newPages = NewPages(newFps, rects);
            var align = DocPageAligner.Align(oldPages, newPages);
            Check.True(!align.IsSameDocument, "完全无关的 PDF 不应判为同一文档");
            Check.Equal(0, align.Matches.Count);
            var e = new InkEngine.InkEngine { DocPageWorker = false, NowMs = 1000 };
            try
            {
                string err = e.OpenPdfDocument(path);
                Check.True(err == null, "打开原 PDF 失败：" + err);
                e.Doc.AddStroke(MakeStroke(e.DocView.At(0).Rect, 0.3f, 0.4f, 0.4f, 0.5f));
                e.SaveDocInk(force: true);
                e.CloseDocument(enterPassThrough: false);
                Check.True(DocStore.Load(key) != null, "旧笔记应已落盘");
                // 用完全不同的 PDF 覆盖同一路径。
                File.Copy(pathB, path, overwrite: true);
                err = e.OpenPdfDocument(path);
                Check.True(err == null, "打开无关 PDF 失败：" + err);
                Check.Equal(0, e.Doc.Strokes.Count);
                Check.True(DocStore.Load(key) == null, "无关 PDF 不应继承旧笔记");
                string docDir = DocStore.DirOf(key);
                Check.True(Directory.Exists(docDir)
                    && Directory.GetDirectories(docDir, "stale-*").Any(d => Directory.GetFiles(d, "*.inkb").Length > 0),
                    "旧笔记应归档到 stale-*");
            }
            finally
            {
                if (e.DocView.IsOpen) e.CloseDocument(enterPassThrough: false);
            }
        }
        finally
        {
            TryDeleteDir(dir);
            TryDeleteDir(DocStore.DirOf(key));
        }
    }
    // ---- 7. 外部修改导出 PDF：拒绝旧干净底页 -------------------------------
    internal static void DocPageSync_ExternalModifiedExport_RejectsStaleBase()
    {
        string dir = TempDir("export");
        try
        {
            DateTime now = DateTime.UtcNow;
            string okPath = Path.Combine(dir, "ok.pdf");
            MakeExportedPdf(okPath, "InkTeach", now, now);
            Check.True(Pdfium.Open(okPath, out var okDoc, out string err), "打开有效导出 PDF 失败：" + err);
            try
            {
                Check.True(okDoc.TryGetMetaText("Creator", out string creator), "读不到 Creator");
                Check.True(creator.IndexOf("InkTeach", StringComparison.OrdinalIgnoreCase) >= 0, "Creator=" + creator);
                bool prepared = PdfCleanBase.TryPrepare(okDoc, out var clean, out string temp, out string reason, okPath);
                Check.True(prepared && clean != null, "有效导出应使用干净底页：" + reason);
                clean?.Dispose();
                if (!string.IsNullOrEmpty(temp)) { try { File.Delete(temp); } catch { /* 临时文件清理 */ } }
            }
            finally { okDoc.Dispose(); }
            string creatorPath = Path.Combine(dir, "creator.pdf");
            MakeExportedPdf(creatorPath, "OtherEditor", now, now);
            CheckRejected(creatorPath, "Creator 被换");
            string modPath = Path.Combine(dir, "moddate.pdf");
            MakeExportedPdf(modPath, "InkTeach", now.AddHours(1), now);
            CheckRejected(modPath, "ModDate 偏移");
            string eofPath = Path.Combine(dir, "incremental.pdf");
            MakeExportedPdf(eofPath, "InkTeach", now, now);
            File.AppendAllText(eofPath, "\n% external incremental\n%%EOF\n");
            CheckRejected(eofPath, "多个 %%EOF");
            Check.True(PdfCleanBase.TryParsePdfDate("D:20270102183045+08'00'", out var utc), "PDF 日期解析失败");
            Check.Equal(new DateTime(2027, 1, 2, 10, 30, 45, DateTimeKind.Utc), utc);
            Check.True(!PdfCleanBase.TryParsePdfDate("bad", out _), "坏日期应拒绝");
            // 老 manifest 没有 created 字段：TryParse 成功且 CreatedUtc 为 null。
            string legacy = "{\"v\":2,\"dpi\":200,\"source\":{\"name\":\"a.pdf\",\"pages\":1},"
                          + "\"pages\":[{\"i\":0,\"src\":0,\"x\":0,\"y\":0,\"w\":100,\"h\":141,"
                          + "\"pw\":595,\"ph\":842,\"start\":0,\"count\":0}]}";
            Check.True(PdfNotePackage.TryParse(System.Text.Encoding.UTF8.GetBytes(legacy), out var lm), "老 manifest 应可读");
            Check.True(lm.CreatedUtc == null, "老 manifest created 应为 null");
        }
        finally { TryDeleteDir(dir); }
    }
    private static void CheckRejected(string path, string tag)
    {
        Check.True(Pdfium.Open(path, out var doc, out string err), tag + " 打开失败：" + err);
        try
        {
            bool ok = PdfCleanBase.TryPrepare(doc, out var clean, out string temp, out string reason, path);
            Check.True(!ok && clean == null, tag + " 应拒绝旧底页");
            Check.Equal("导出 PDF 已被外部编辑器修改，直接显示最新页面", reason);
        }
        finally { doc.Dispose(); }
    }
    private static void MakeExportedPdf(string path, string creator, DateTime modDate, DateTime created)
    {
        var manifest = new PdfNotePackage.Manifest
        {
            Version = PdfNotePackage.CleanBaseVersion,
            SourceName = "source.pdf", SourcePages = 2, Dpi = 200, CreatedUtc = created,
        };
        for (int i = 0; i < 2; i++)
            manifest.Pages.Add(new PdfNotePackage.PageEntry
            {
                ExportIndex = i, SourceIndex = i, X = 0, Y = i * 1700f, W = 1200, H = 1700,
                PageW = 595, PageH = 842, FinalW = 595, FinalH = 842, Start = i, Count = 0,
            });
        byte[] manifestBytes = PdfNotePackage.Build(manifest);
        byte[] baseBytes;
        using (var baseDoc = new PdfDocument())
        {
            AddTwoPages(baseDoc, "InkTeach");
            using var ms = new MemoryStream();
            baseDoc.Save(ms);
            baseBytes = ms.ToArray();
        }
        using var main = new PdfDocument();
        AddTwoPages(main, creator);
        main.Info.CreationDate = created;
        main.Info.ModificationDate = modDate;
        using (var mms = new MemoryStream(manifestBytes))
            main.AddEmbeddedFile(PdfNotePackage.ManifestName, mms);
        using (var bms = new MemoryStream(baseBytes))
            main.AddEmbeddedFile(PdfNotePackage.BaseName, bms);
        main.Save(path);
    }
    private static void AddTwoPages(PdfDocument doc, string creator)
    {
        doc.Info.Creator = creator;
        for (int i = 0; i < 2; i++)
        {
            var page = doc.AddPage();
            page.Width = XUnit.FromPoint(595);
            page.Height = XUnit.FromPoint(842);
            using var g = XGraphics.FromPdfPage(page);
            DrawPattern(g, i == 0 ? 0 : 1);
        }
    }
    // ---- 8. 完整热同步仿真 ------------------------------------------------
    internal static void DocPageSync_HotReload_PromptAndRemap()
    {
        string dir = TempDir("hot");
        string path = Path.Combine(dir, "live.pdf");
        string key = DocStore.KeyOf(new[] { path });
        var e = new InkEngine.InkEngine { DocPageWorker = false, NowMs = 100000 };
        try
        {
            MakePdf(path, 0, 1, 2);
            Check.True(e.OpenPdfDocument(path) == null, "打开热同步 PDF 失败");
            var oldRect = e.DocView.At(0).Rect;
            e.Doc.AddStroke(MakeStroke(oldRect, 0.28f, 0.36f, 0.38f, 0.42f)); // 故意不落盘
            Check.Equal(1, e.Doc.Strokes.Count);
            MakePdf(path, 3, 0, 1, 2);      // 原地覆写：头部新增 1 页
            Check.True(e.CheckDocSourceChanged(), "应检测到磁盘变更");
            Check.True(e.DocSync.PromptVisible, "应显示同步提示卡");
            Check.Equal(DocSyncPromptKind.SourceModified, e.DocSync.PromptKind);
            Check.Equal("同步更新", e.DocSync.PromptPrimaryLabel);
            Check.Equal("忽略", e.DocSync.PromptSecondaryLabel);
            Check.True(!e.DocResumeVisible, "同步卡与恢复卡不得叠加");
            Check.True(e.ReloadCurrentPdfDocument(), "热同步重载失败");
            Check.Equal(4, e.DocView.Count);
            Check.True(!e.DocSync.PromptVisible, "同步完成后提示卡应收起");
            Check.Equal(1, e.Doc.Strokes.Count);
            var newRect = e.DocView.At(1).Rect;
            CheckRel(e.Doc.Strokes[0], newRect, 0.28f, 0.36f, "热同步后旧第1页");
            Check.True(e.ToastText.Contains("已同步最新 PDF"), "Toast=" + e.ToastText);
            Check.True(!e.CheckDocSourceChanged(), "快照已刷新，不应再次提示");
            var fps = e.DocSync.CurrentPageFps;
            Check.True(fps != null && fps.Count == 4, "热同步后应缓存 4 页指纹");
            var meta = DocPageMetaStore.LoadMeta(key);
            Check.True(meta != null && meta.Count == 4, "pages.meta 应更新为 4 页");
            Check.Equal(1, meta[1].StrokeCount);
            var identity = File.ReadAllText(Path.Combine(DocStore.DirOf(key), "identity.txt"));
            Check.Equal(NoteSourceIdentity.Of(new[] { path }), identity);
            // 卡片按钮的矩形布局（标签随同步卡切换）也正常。
            var card = DocResumeLayout.Compute(
                new RectF { MinX = 0, MinY = 0, MaxX = 1920, MaxY = 1080 }, 1f,
                e.DocSync.PromptLine1, e.DocSync.PromptLine2, "同步更新", "忽略");
            Check.True(card.Continue.MaxX <= card.Card.MaxX && card.Card.MinX >= 0, "同步卡几何越界");
        }
        finally
        {
            if (e.DocView.IsOpen) e.CloseDocument(enterPassThrough: false);
            TryDeleteDir(dir);
            TryDeleteDir(DocStore.DirOf(key));
        }
    }
}
