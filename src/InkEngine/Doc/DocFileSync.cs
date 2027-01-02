// [职责] PDF 源文件变更热同步、打开时改版页对齐恢复、顶部非模态提示状态与 pages.meta 保存。
// [测试] --unittest DocPageSync / --doctest

using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

internal enum DocSyncPromptKind { None, SourceModified, CopyCandidate }

/// <summary>文档热同步运行期状态（独立非 partial 类，挂到 Engine 上只用一个字段）。</summary>
internal sealed class DocSyncState
{
    public string WatchedPath = "";
    public long FileLength;
    public DateTime LastWriteUtc;
    public string QuickHeadTailHash = "";
    public double LastCheckMs;

    // 血缘索引 O(1) 缓存：同一键/路径/HasInk 时不重复算 128KB 哈希与页指纹指纹。
    public string IndexedKey = "";
    public string IndexedPath = "";
    public bool IndexedHasInk;

    public List<DocPageFp> CurrentPageFps;
    public DocSyncPromptKind PromptKind;
    public string PromptLine1 = "";
    public string PromptLine2 = "";
    public string PromptPrimaryLabel = "";
    public string PromptSecondaryLabel = "";
    public string CopyCandidateKey = "";
    public string CopyCandidateName = "";
    public string CopyCandidatePath = "";
    public int Hover;
    public int Pressed;
    public readonly List<int> ModifiedNewPages = new();

    /// <summary>打开流程中已对齐好的待加载笔画（LoadDocInk 消费一次）。</summary>
    public List<Stroke> PendingLoadStrokes;
    public int PendingLoadMaxId;
    public string OpenNotice = "";
    public string PendingOpenToast = "";

    public bool PromptVisible => PromptKind != DocSyncPromptKind.None;
}

public partial class InkEngine
{
    public static bool TrySnapshotFile(string path, out long length, out DateTime writeUtc, out string id)
    {
        length = 0;
        writeUtc = default;
        id = "";
        if (string.IsNullOrEmpty(path)) return false;
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists) return false;
            length = fi.Length;
            writeUtc = fi.LastWriteTimeUtc;
            id = NoteSourceIdentity.Of(new[] { path });
            return id.Length > 0;
        }
        catch { return false; /* 读不到文件按未变化处理 */ }
    }

    private sealed class ReloadCapture
    {
        public int OldCount, OldSlot, OldViewIndex;
        public float FracX, FracY, Zoom;
        public List<Stroke> Strokes;
        public List<OldPageInfo> OldPages;
    }

    // ======================================================================
    //  打开时：快照与旧版笔记对齐
    // ======================================================================

    internal void ResetDocSyncForOpen(string path, double nowMs)
    {
        var s = DocSync;
        s.WatchedPath = "";
        s.FileLength = 0;
        s.LastWriteUtc = default;
        s.QuickHeadTailHash = "";
        s.LastCheckMs = nowMs;
        s.IndexedKey = "";
        s.IndexedPath = "";
        s.IndexedHasInk = false;
        s.CurrentPageFps = null;
        s.PromptKind = DocSyncPromptKind.None;
        s.PromptLine1 = s.PromptLine2 = s.PromptPrimaryLabel = s.PromptSecondaryLabel = "";
        s.CopyCandidateKey = s.CopyCandidateName = s.CopyCandidatePath = "";
        s.Hover = s.Pressed = 0;
        s.ModifiedNewPages.Clear();
        s.PendingLoadStrokes = null;
        s.PendingLoadMaxId = 0;
        s.OpenNotice = "";
        s.PendingOpenToast = "";
        if (!string.IsNullOrEmpty(path) && TrySnapshotFile(path, out long len, out var wt, out string id))
        {
            s.WatchedPath = path;
            s.FileLength = len;
            s.LastWriteUtc = wt;
            s.QuickHeadTailHash = id;
        }
    }

    private static bool TryBuildNewPages(IReadOnlyList<RectF> rects, IReadOnlyList<DocPageFp> fps,
                                         out List<NewPageInfo> pages)
    {
        pages = new List<NewPageInfo>();
        if (rects == null || fps == null) return false;
        int n = Math.Min(rects.Count, fps.Count);
        for (int i = 0; i < n; i++)
            pages.Add(new NewPageInfo { Index = i, Fp = fps[i], Rect = rects[i] });
        return n > 0;
    }

    private static List<OldPageInfo> BuildOldPages(IReadOnlyList<DocPageMetaEntry> meta)
    {
        var list = new List<OldPageInfo>();
        if (meta == null) return list;
        for (int i = 0; i < meta.Count; i++)
        {
            var e = meta[i];
            list.Add(new OldPageInfo
            {
                Index = i, Fp = e.Fp, Rect = e.Rect, StrokeCount = e.StrokeCount,
            });
        }
        return list;
    }

    private List<RectF> CurrentDocPageRects()
    {
        var rects = new List<RectF>(DocView.Count);
        for (int i = 0; i < DocView.Count; i++)
        {
            var p = DocView.At(i);
            if (p != null) rects.Add(p.Rect);
        }
        return rects;
    }

    private static int MaxStrokeId(IReadOnlyList<Stroke> strokes)
    {
        int max = 0;
        if (strokes != null)
            for (int i = 0; i < strokes.Count; i++)
                if (strokes[i] != null && strokes[i].Id > max) max = strokes[i].Id;
        return max;
    }

    private bool RebindDocSource(string storeKey, IReadOnlyList<string> paths)
    {
        try
        {
            string current = NoteSourceIdentity.Of(paths);
            if (current.Length == 0) return false;
            string dir = DocStore.DirOf(storeKey);
            Directory.CreateDirectory(dir);
            BackgroundSaver.WriteTextAtomic(Path.Combine(dir, "identity.txt"), current);
            NoteSourceIdentity.SaveLineage(dir, paths, force: true);
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[文档] 重写源文件身份失败：" + ex.Message);
            return false;
        }
    }

    private void ShowDocOpenNotice(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        DocSync.OpenNotice = text;
        DocSync.PendingOpenToast = text;
    }

    private void FlushPendingDocOpenToast()
    {
        if (DocSync.PendingOpenToast.Length == 0) return;
        string text = DocSync.PendingOpenToast;
        DocSync.PendingOpenToast = "";
        ShowToast(text, 4000);
    }

    // ======================================================================
    //  变更检测（零每帧成本：只在激活 / 退回事件触发）
    // ======================================================================

    internal void MaybeCheckDocSourceChanged()
    {
        if (!DocView.IsOpen || _pdfDoc == null || DocSync.WatchedPath.Length == 0) return;
        if (NowMs - DocSync.LastCheckMs < 1500) return;
        // 零内容读取：文件大小 + 最后写入时间都没变，不必读首尾 128KB 算哈希。
        try
        {
            var fi = new FileInfo(DocSync.WatchedPath);
            if (fi.Exists && fi.Length == DocSync.FileLength
                && fi.LastWriteTimeUtc == DocSync.LastWriteUtc)
            {
                DocSync.LastCheckMs = NowMs;
                return;
            }
        }
        catch { /* 读不到文件信息就交给完整检查 */ }
        CheckDocSourceChanged();
    }

    /// <summary>立刻检查磁盘上的当前 PDF 是否被外部修改；命中则显示非模态同步提示卡。</summary>
    internal bool CheckDocSourceChanged()
    {
        DocSync.LastCheckMs = NowMs;
        if (!DocView.IsOpen || _pdfDoc == null || !IsOnDocumentPage
            || DocSync.WatchedPath.Length == 0) return false;
        if (!TrySnapshotFile(DocSync.WatchedPath, out long len, out var wt, out string id))
            return false;
        DocSync.LastWriteUtc = wt;
        if (string.Equals(id, DocSync.QuickHeadTailHash, StringComparison.Ordinal)
            && len == DocSync.FileLength)
            return false;
        if (DocSync.PromptKind != DocSyncPromptKind.SourceModified)
            ShowSourceModifiedPrompt();
        return true;
    }

    private void ShowSourceModifiedPrompt()
    {
        var s = DocSync;
        s.PromptKind = DocSyncPromptKind.SourceModified;
        s.PromptLine1 = "源文件已被外部修改";
        s.PromptLine2 = "同步最新页面，板书会自动对齐到对应页";
        s.PromptPrimaryLabel = "同步更新";
        s.PromptSecondaryLabel = "忽略";
        s.Hover = s.Pressed = 0;
        if (DocResumeVisible) DismissDocResume("同步提示");
        _dirty = true;
        NotifyUiStateChanged();
        Console.WriteLine("[文档] 检测到源文件已更新，显示同步提示卡");
    }

    internal void DismissDocSyncPrompt(string why, bool markCurrentSnapshot = false)
    {
        if (!DocSync.PromptVisible) return;
        DocSync.PromptKind = DocSyncPromptKind.None;
        DocSync.PromptLine1 = DocSync.PromptLine2 = "";
        DocSync.PromptPrimaryLabel = DocSync.PromptSecondaryLabel = "";
        DocSync.CopyCandidateKey = DocSync.CopyCandidateName = DocSync.CopyCandidatePath = "";
        DocSync.Hover = DocSync.Pressed = 0;
        if (markCurrentSnapshot && DocSync.WatchedPath.Length > 0
            && TrySnapshotFile(DocSync.WatchedPath, out long len, out var wt, out string id))
        {
            DocSync.FileLength = len;
            DocSync.LastWriteUtc = wt;
            DocSync.QuickHeadTailHash = id;
        }
        _dirty = true;
        NotifyUiStateChanged();
        Console.WriteLine($"[文档] 同步提示关闭（{why}）");
    }

    // ======================================================================
    //  点击「同步更新」：重开最新 PDF + 页面/笔画对齐
    // ======================================================================

    private ReloadCapture CaptureForReload()
    {
        FinishGestureBeforePageSwitch();
        var rects = CurrentDocPageRects();
        var strokes = Doc.StrokesOf(CurrentDocSlot)?.ToList() ?? new List<Stroke>();
        var fps = DocSync.CurrentPageFps;
        if (fps == null || fps.Count != rects.Count)
            fps = DocPageFingerprint.ComputeForPdf(_pdfDoc);
        var counts = DocPageAligner.CountStrokesPerPage(rects, strokes);
        var oldPages = new List<OldPageInfo>(rects.Count);
        for (int i = 0; i < rects.Count; i++)
            oldPages.Add(new OldPageInfo
            {
                Index = i, Fp = i < fps.Count ? fps[i] : DocPageFp.Blank(),
                Rect = rects[i], StrokeCount = i < counts.Length ? counts[i] : 0,
            });

        var vp = ViewportCanvas;
        int viewIdx = DocView.IndexAt(vp.MinY);
        if (viewIdx < 0) viewIdx = DocView.FirstAtOrAfter(vp.MinY);
        if (viewIdx < 0) viewIdx = 0;
        if (viewIdx >= rects.Count) viewIdx = Math.Max(0, rects.Count - 1);
        var vr = rects.Count > 0 ? rects[viewIdx] : default;
        float w = MathF.Max(1f, vr.MaxX - vr.MinX);
        float h = MathF.Max(1f, vr.MaxY - vr.MinY);
        return new ReloadCapture
        {
            OldCount = rects.Count,
            OldSlot = CurrentDocSlot,
            OldViewIndex = viewIdx,
            FracX = Math.Clamp((vp.MinX - vr.MinX) / w, 0f, 1f),
            FracY = Math.Clamp((vp.MinY - vr.MinY) / h, 0f, 1f),
            Zoom = ViewScale,
            Strokes = strokes,
            OldPages = oldPages,
        };
    }

    private bool OpenPdfForReload(string path, out PdfiumDoc renderDoc, out PdfiumDoc noteDoc,
                                  out string baseTemp, out List<DocPages.Spec> specs, out string err)
    {
        renderDoc = null;
        noteDoc = null;
        baseTemp = null;
        specs = null;
        err = null;
        if (!Pdfium.Open(path, out var diskDoc, out err)) return false;
        PdfiumDoc r = diskDoc;
        PdfiumDoc n = null;
        string temp = null;
        PdfNoteLoadReason = null;
        if (PdfCleanBase.TryPrepare(diskDoc, out var clean, out temp, out string baseWhy, path))
        {
            r = clean;
            n = diskDoc;
        }
        else if (!string.IsNullOrEmpty(baseWhy))
        {
            PdfNoteLoadReason = baseWhy;
            Console.WriteLine("[文档] " + baseWhy);
        }
        if (!TryBuildPdfSpecs(r, temp, path, out var list, out err))
        {
            diskDoc.Dispose();
            if (!ReferenceEquals(r, diskDoc)) r.Dispose();
            if (!string.IsNullOrEmpty(temp))
                try { File.Delete(temp); } catch { /* 清理失败不影响当前文档 */ }
            return false;
        }
        renderDoc = r;
        noteDoc = n;
        baseTemp = temp;
        specs = list;
        return true;
    }

    private void SwapToReloadedPdf(PdfiumDoc renderDoc, PdfiumDoc noteDoc, string baseTemp, string path)
    {
        DisposeDocPatch();
        DocView.Close();                  // 先停旧页渲染线程，再释放旧 PdfiumDoc
        _pdfDoc?.Dispose();
        _pdfNoteDoc?.Dispose();
        if (!string.IsNullOrEmpty(_pdfBaseTempPath))
            try { File.Delete(_pdfBaseTempPath); } catch { /* 旧临时底页删除失败不影响 */ }
        _pdfDoc = renderDoc;
        _pdfNoteDoc = noteDoc;
        _pdfBaseTempPath = baseTemp;
        PdfRenderIsCleanBase = noteDoc != null;
        DocPath = path;
    }

    private static int MapViewIndex(DocPageAlignResult align, int oldIndex, int newCount)
    {
        if (newCount <= 0) return 0;
        if (align?.Matches != null)
            foreach (var m in align.Matches)
                if (m.OldIndex == oldIndex) return Math.Clamp(m.NewIndex, 0, newCount - 1);
        return Math.Clamp(oldIndex, 0, newCount - 1);
    }

    private void RestoreReloadView(ReloadCapture cap, DocPageAlignResult align)
    {
        int idx = MapViewIndex(align, cap.OldViewIndex, DocView.Count);
        float zoom = Math.Clamp(cap.Zoom, DocZoomFitMin, DocZoomMax);
        ViewScale = zoom;
        DocZoom = zoom;
        DocView.SetViewScale(zoom);
        DocPatch?.SetScale(zoom);
        var p = DocView.At(idx)?.Rect;
        if (p != null)
        {
            float w = MathF.Max(1f, p.Value.MaxX - p.Value.MinX);
            float h = MathF.Max(1f, p.Value.MaxY - p.Value.MinY);
            ViewOffsetX = ClampOffsetX(_virtualX - (p.Value.MinX + cap.FracX * w) * zoom);
            ViewOffsetY = ClampOffset(_virtualY - (p.Value.MinY + cap.FracY * h) * zoom);
        }
        _camAnimating = false;
        _dirty = true;
    }

    /// <summary>「同步更新」主流程：抓旧状态 → 无锁开最新 PDF → 对齐重映射 → 保存并停留对应新页。</summary>
    internal bool ReloadCurrentPdfDocument()
    {
        if (!DocView.IsOpen || _pdfDoc == null || string.IsNullOrEmpty(DocPath))
        {
            DismissDocSyncPrompt("无文档");
            return false;
        }
        DocSync.IndexedKey = "";
        DocSync.IndexedPath = "";
        DocSync.IndexedHasInk = false;
        var cap = CaptureForReload();
        if (!OpenPdfForReload(DocPath, out var renderDoc, out var noteDoc, out var baseTemp,
                              out var specs, out string err))
        {
            ShowToast("同步最新 PDF 失败：" + (err ?? "未知错误"), 4500);
            return false;
        }

        SwapToReloadedPdf(renderDoc, noteDoc, baseTemp, DocPath);
        DocView.Generator = DocRenderSpec;
        DocView.UseWorker = DocPageWorker;
        DocView.OnResultReady = WakeForDocPage;
        float gap = 24f * DpiScale;
        DocView.Open(specs, System.IO.Path.GetFileName(DocPath), PrimaryScreenCenterX(), 0f, gap);
        DocView.SetViewScale(1f);
        EnsureDocPatch();
        if (DocOverview.Open)
        {
            DocOverview.LastFollowPage = -1;
            BindDocOverviewThumbs();
        }

        var newFps = DocPageFingerprint.ComputeForPdf(_pdfDoc);
        var newRects = CurrentDocPageRects();
        TryBuildNewPages(newRects, newFps, out var newPages);
        var align = DocPageAligner.Align(cap.OldPages, newPages);
        bool sameDoc = align.IsSameDocument;
        DocSync.CurrentPageFps = newFps;
        DocSync.ModifiedNewPages.Clear();
        DocSync.ModifiedNewPages.AddRange(align.ModifiedNewPages);

        DocPageAlignResult remapAlign = align;
        if (!sameDoc)
        {
            // 换成了完全不同的一份文件：不把旧笔记映射到新页，全部转孤儿保护。
            remapAlign = new DocPageAlignResult { IsSameDocument = false, NeedsRemap = true };
        }
        var remap = DocPageAligner.RemapStrokes(cap.OldPages, newPages, remapAlign, cap.Strokes);
        foreach (var orphan in remap.Orphans)
            DocPageMetaStore.SaveOrphan(DocStoreKey, orphan);

        Doc.LoadPageContent(CurrentDocSlot, remap.MappedStrokes, MaxStrokeId(remap.MappedStrokes));
        Doc.InvalidateAll();
        SaveDocInk(force: true);
        RebindDocSource(DocStoreKey, new[] { DocPath });
        if (TrySnapshotFile(DocPath, out long len, out var wt, out string id))
        {
            DocSync.WatchedPath = DocPath;
            DocSync.FileLength = len;
            DocSync.LastWriteUtc = wt;
            DocSync.QuickHeadTailHash = id;
        }
        DocSync.LastCheckMs = NowMs;
        DocSync.PromptKind = DocSyncPromptKind.None;
        DocSync.Hover = DocSync.Pressed = 0;
        RestoreReloadView(cap, align);
        NotifyUiStateChanged();

        string msg = sameDoc
            ? $"已同步最新 PDF（{cap.OldCount} → {DocView.Count} 页），已对齐 {align.Matches.Count} 页板书"
            : $"已同步最新 PDF（{cap.OldCount} → {DocView.Count} 页），旧板书已转入未归属页";
        int targetIdx = MapViewIndex(align, cap.OldViewIndex, DocView.Count);
        bool currentModified = align.ModifiedNewPages.Contains(targetIdx);
        ShowToast(msg, 4200);
        SetInkStatus(msg + (currentModified ? "；当前页底稿有改动" : ""));
        Console.WriteLine("[文档] " + msg + (remap.Orphans.Count > 0 ? $"；孤儿页 {remap.Orphans.Count}" : ""));
        return true;
    }

    // ======================================================================
    //  普通重开：源文件身份变了先看页指纹，是同一 PDF 改版就保笔记对齐
    // ======================================================================

    /// <summary>
    /// StartDocView 调用（DocView 已排好页）：PDF 有旧 0.inkb + pages.meta 时，
    /// 身份变化先用页指纹判断是否同一份 PDF 改版；跨分辨率仅矩形变化也自动仿射对齐。
    /// 返回 true = 同路径换成了无关文件（旧笔记已归档，本次空白）。
    /// </summary>
    internal bool ReconcilePdfOpen(string storeKey, IReadOnlyList<string> sourcePaths)
    {
        bool isPdf = _pdfDoc != null && sourcePaths != null && sourcePaths.Count == 1
                  && string.Equals(Path.GetExtension(sourcePaths[0]), ".pdf", StringComparison.OrdinalIgnoreCase);
        if (!isPdf || string.IsNullOrEmpty(storeKey))
            return DocStore.Prepare(storeKey, sourcePaths);

        string dir = DocStore.DirOf(storeKey);
        var meta = DocPageMetaStore.LoadMeta(storeKey);
        bool oldInkExists = File.Exists(Path.Combine(dir, "0.inkb"));
        if (meta == null || !oldInkExists)
            return DocStore.Prepare(storeKey, sourcePaths);

        string currentId = NoteSourceIdentity.Of(sourcePaths);
        string idPath = Path.Combine(dir, "identity.txt");
        bool idDiffers = false;
        try
        {
            idDiffers = File.Exists(idPath) && currentId.Length > 0
                     && !string.Equals(File.ReadAllText(idPath), currentId, StringComparison.Ordinal);
        }
        catch (Exception ex) { Console.WriteLine("[文档] 读源文件身份失败（按已改版处理）：" + ex.Message); }

        bool rectDiff = meta.Count != DocView.Count;
        if (!rectDiff)
        {
            for (int i = 0; i < meta.Count; i++)
            {
                var p = DocView.At(i);
                if (p == null || !DocPageAligner.RectNearlyEqual(meta[i].Rect, p.Rect))
                { rectDiff = true; break; }
            }
        }

        if (!idDiffers)
        {
            bool changed = DocStore.Prepare(storeKey, sourcePaths);
            if (changed) return true;
            if (!rectDiff) return false;
            return TryApplyOpenAlignment(storeKey, sourcePaths, meta, null, currentId);
        }

        bool lineageSame = NoteSourceIdentity.SameDocument(dir, sourcePaths);
        var newFps = DocSync.CurrentPageFps;
        if (newFps == null || newFps.Count != DocView.Count)
            newFps = DocPageFingerprint.ComputeForPdf(_pdfDoc);
        DocSync.CurrentPageFps = newFps;
        var newPages = new List<NewPageInfo>();
        TryBuildNewPages(CurrentDocPageRects(), newFps, out newPages);
        var align = DocPageAligner.Align(BuildOldPages(meta), newPages, lineageSame);
        if (align.IsSameDocument)
        {
            if (ApplyOpenAlignment(storeKey, sourcePaths, meta, newPages, newFps, align, currentId))
                return false;
        }
        // 页指纹已判定不是同一份文档：不能让旧的 /ID 延续性白名单把它留下，强制走归档。
        try
        {
            string lineage = Path.Combine(dir, "lineage.txt");
            if (File.Exists(lineage)) File.Delete(lineage);
        }
        catch (Exception ex) { Console.WriteLine("[文档] 清理旧 lineage 失败（继续归档）：" + ex.Message); }
        bool archived = DocStore.Prepare(storeKey, sourcePaths);
        DocPageMetaStore.SaveMeta(storeKey, Array.Empty<DocPageMetaEntry>());
        DocPageMetaStore.DeleteAllOrphans(storeKey);
        return archived;
    }

    private bool TryApplyOpenAlignment(string storeKey, IReadOnlyList<string> sourcePaths,
                                       IReadOnlyList<DocPageMetaEntry> meta,
                                       List<DocPageFp> newFps, string currentId)
    {
        var fps = newFps ?? DocSync.CurrentPageFps;
        if (fps == null || fps.Count != DocView.Count)
            fps = DocPageFingerprint.ComputeForPdf(_pdfDoc);
        DocSync.CurrentPageFps = fps;
        var newPages = new List<NewPageInfo>();
        TryBuildNewPages(CurrentDocPageRects(), fps, out newPages);
        var align = DocPageAligner.Align(BuildOldPages(meta), newPages);
        if (!align.IsSameDocument) return false;
        if (!ApplyOpenAlignment(storeKey, sourcePaths, meta, newPages, fps, align, currentId))
            return false;
        return false;
    }

    private bool ApplyOpenAlignment(string storeKey, IReadOnlyList<string> sourcePaths,
                                    IReadOnlyList<DocPageMetaEntry> meta,
                                    List<NewPageInfo> newPages, List<DocPageFp> newFps,
                                    DocPageAlignResult align, string currentId)
    {
        if (DocStore.Read(storeKey, out var blob) != NoteRead.Loaded || blob == null) return false;
        List<Stroke> oldStrokes;
        try { oldStrokes = InkSerializer.LoadStrokes(blob, out _); }
        catch (Exception ex)
        {
            Console.WriteLine("[文档] 旧批注解析失败，改走归档保护：" + ex.Message);
            DocStore.MarkUnreadable(storeKey);
            return false;
        }
        if (oldStrokes == null) return false;
        var oldPages = BuildOldPages(meta);
        var remap = DocPageAligner.RemapStrokes(oldPages, newPages, align, oldStrokes);
        foreach (var orphan in remap.Orphans)
            DocPageMetaStore.SaveOrphan(storeKey, orphan);

        var rects = new List<RectF>(newPages.Count);
        var entries = new List<DocPageMetaEntry>(newPages.Count);
        foreach (var np in newPages) rects.Add(np.Rect);
        var counts = DocPageAligner.CountStrokesPerPage(rects, remap.MappedStrokes);
        for (int i = 0; i < newPages.Count; i++)
            entries.Add(new DocPageMetaEntry
            {
                Index = i, Rect = newPages[i].Rect,
                StrokeCount = i < counts.Length ? counts[i] : 0,
                Fp = i < newFps.Count ? newFps[i] : DocPageFp.Blank(),
            });
        DocPageMetaStore.SaveMeta(storeKey, entries);
        if (remap.MappedStrokes.Count > 0)
            DocStore.Save(storeKey, InkSerializer.SaveStrokes(remap.MappedStrokes));
        else
            DocStore.Delete(storeKey);

        string dir = DocStore.DirOf(storeKey);
        string idPath = Path.Combine(dir, "identity.txt");
        bool needRebind = !File.Exists(idPath);
        if (!needRebind)
        {
            try { needRebind = !string.Equals(File.ReadAllText(idPath), currentId, StringComparison.Ordinal); }
            catch { needRebind = true; /* 读不到身份就重新绑定 */ }
        }
        if (needRebind) RebindDocSource(storeKey, sourcePaths);
        else NoteSourceIdentity.SaveLineage(dir, sourcePaths, force: false);

        DocSync.CurrentPageFps = newFps;
        UpdatePdfLineageIndex(remap.MappedStrokes.Count > 0);
        if (RestoreInkOnStartup)
        {
            DocSync.PendingLoadStrokes = remap.MappedStrokes;
            DocSync.PendingLoadMaxId = MaxStrokeId(remap.MappedStrokes);
            string msg = $"PDF 已改版，已对齐 {align.Matches.Count} 页板书"
                       + (remap.Orphans.Count > 0 ? $"，{remap.Orphans.Count} 页旧板书已收进未归属" : "");
            ShowDocOpenNotice(msg);
            ShowToast(msg, 4000);
            Console.WriteLine("[文档] " + msg);
        }
        else
        {
            // 自动恢复关着：对齐结果保留在侧车（LoadDocInk 会归档进历史墨迹），画布保持空白。
            DocSync.PendingLoadStrokes = null;
            DocSync.PendingLoadMaxId = 0;
            Console.WriteLine($"[文档] PDF 已改版，已对齐 {align.Matches.Count} 页板书（自动恢复关着，保留在历史墨迹）");
        }
        return true;
    }

    // ======================================================================
    //  pages.meta 保存（SaveDocInk 同步调用；首次算页指纹并缓存）
    // ======================================================================

    private void SaveDocPageMeta(IReadOnlyList<Stroke> strokes)
    {
        if (_pdfDoc == null || DocStoreKey.Length == 0 || !DocView.IsOpen || DocView.Count == 0) return;
        var fps = DocSync.CurrentPageFps;
        if (fps == null || fps.Count != DocView.Count)
        {
            fps = DocPageFingerprint.ComputeForPdf(_pdfDoc);
            DocSync.CurrentPageFps = fps;
        }
        var rects = CurrentDocPageRects();
        var counts = DocPageAligner.CountStrokesPerPage(rects, strokes);
        var entries = new List<DocPageMetaEntry>(rects.Count);
        for (int i = 0; i < rects.Count; i++)
            entries.Add(new DocPageMetaEntry
            {
                Index = i,
                Rect = rects[i],
                StrokeCount = i < counts.Length ? counts[i] : 0,
                Fp = i < fps.Count ? fps[i] : DocPageFp.Blank(),
            });
        DocPageMetaStore.SaveMeta(DocStoreKey, entries);
    }
}
