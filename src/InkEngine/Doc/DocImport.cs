// [职责] 文档导入与文档页空间：打开图片 / PDF / PPT、批注读回、关文档回收。
// [测试] --doctest

using System.Diagnostics;
using Vortice.Mathematics;
using InkLocalization;

namespace InkEngine;

/// <summary>
/// 文档导入的"门厅"：文件 → 页配方 → <see cref="DocPages"/>。
/// 图片这一条走 GDI+（<see cref="DocImageSource"/>）；PDF 走 PDFium（S5 接入）。
///
/// **规矩（10-03 调研第十一节，三条硬规矩）**：
///   · 不调用 = 零开销：没打开文档时这里一行都不跑；
///   · 用完释放：关文档 → 页位图全放 + 解码缓存清掉；
///   · 失败当没有：文件读不了 = 一句提示，**不动当前状态**（绝不影响别的功能）。
/// </summary>
public partial class InkEngine
{
    /// <summary>当前打开的 PDF（渲染要用它；换文档/关文档时释放）。图片文档时是 null。</summary>
    private PdfiumDoc _pdfDoc;

    /// <summary>
    /// 导出 PDF 的“原文件”（附件所在）。回编时 <see cref="_pdfDoc"/> 指向临时干净底页，
    /// 附件/清单仍在原导出文件里；普通 PDF 时它是 null。
    /// </summary>
    private PdfiumDoc _pdfNoteDoc;

    /// <summary>回编用的临时干净底页路径（关文档时删除）。</summary>
    private string _pdfBaseTempPath;

    /// <summary>当前 PDF 的真实文件路径（导出/覆盖保护用；底页替换后 Spec.Source 是临时路径）。</summary>
    internal string DocPath = "";

    /// <summary>当前渲染页是不是从导出 PDF 的干净底页解出来的（B 回编的前提）。</summary>
    internal bool PdfRenderIsCleanBase;

    /// <summary>
    /// PDF 页的**视口高清补丁**（2026-11-16）：1× 整页底图之上的设备分辨率小图。
    /// 只有 PDF 文档才建（`_pdfDoc != null`）；关文档 / 换文档时必须先 Dispose 它，
    /// 再 Dispose `_pdfDoc`——它的后台线程正拿着 PDFium 文档渲。
    /// </summary>
    internal DocPatchCache DocPatch;

    /// <summary>
    /// 当前文档的落盘键（<see cref="DocStore.KeyOf"/>；空 = 没文档）。
    /// 文档批注的"自动保存/读回"都认它。
    /// </summary>
    internal string DocStoreKey = "";

    /// <summary>文档热同步 / 页指纹 / 提示卡状态（独立状态类；本文件只挂这一个字段）。</summary>
    internal readonly DocSyncState DocSync = new();

    /// <summary>这次打开文档从 PDF 内嵌数据恢复的可编辑对象数（0 = 没有/未恢复；状态行用）。</summary>
    internal int DocEmbeddedRestoredCount;

    /// <summary>文档批注节流保存的下一次时刻 / 上次存过的版本（"没变就不写"）。</summary>
    private double _nextDocAutoSaveAtMs;
    private long _docSavedVersion = -1;

    /// <summary>文档模式多场次历史墨迹状态（与 PPT 共用自动保存 / 自动恢复分离策略）。</summary>
    private bool _docAutoRestoreThisSession = true;
    private string _docSessionId;
    private List<PptSessionStore.SessionInfo> _docSessions = new();

    /// <summary>文档历史墨迹场次数（供菜单 / 导出只读访问，避免跨文件触碰私有字段）。</summary>
    internal int DocHistoryCount => _docSessions.Count;

    /// <summary>文档历史墨迹场次列表（供页码条菜单 / 历史浮层只读访问）。</summary>
    internal List<PptSessionStore.SessionInfo> DocHistorySessions => _docSessions;

    /// <summary>当前这份文档在 `InkDocument` 里的页槽键（没有文档时返回 0，调用方需先判空）。</summary>
    private int CurrentDocSlot => DocStoreKey.Length > 0 ? DocStore.SlotOf(DocStoreKey) : 0;

    /// <summary>人现在是否就在“这份 PDF / 图片文档”的页槽上。</summary>
    private bool IsOnDocumentPage
        => DocView.IsOpen && DocStoreKey.Length > 0 && Doc.PageKey == CurrentDocSlot;

    /// <summary>
    /// 离开文档页槽前先保存这次会话自己的内容。
    ///
    /// 用在所有会 `Doc.SwitchPage()` 离开文档的生产入口（开白板 / 进 PPT / 开展台 /
    /// 打开另一份板书）。判据是“当前页就是这份文档的槽”，不是 `DocView.IsOpen`：
    /// 白板/PPT 盖在上面时文档仍开着，但当前页并不归它，不能存。
    /// </summary>
    internal void SaveDocIfOnOwnPage()
    {
        FinishGestureBeforePageSwitch();   // 先收尾再存，否则最后那一笔不在这次保存里
        if (IsOnDocumentPage && Doc.Version != _docSavedVersion) SaveDocInk();
    }

    // ======================================================================
    //  底部页码条（"像打开 PPT 一样"——2026-10-07 用户定，见 计划-文档模式-状态模型.md）
    // ======================================================================

    /// <summary>底部页码条现在活跃吗（PPT 放映中 / 打开了文档 / 白板）。条的所有交互（命中/悬停/菜单/面板）都看它。</summary>
    internal bool PageBarActive => PptMode || DocView.IsOpen || BoardOn;

    /// <summary>
    /// 条现在**看得见 / 点得到**吗。与 <see cref="PageBarActive"/> 的差别 = 穿透：
    ///   · 文档 / 白板：穿透 = 全让开（S2，用户 2026-10-07 定）→ 条跟着收 ✗；
    ///   · PPT 模式：穿透时条**保留**（它管的是下层放映的东西，还有用 ✓，有接输入小窗撑着）。
    /// 白板现在有自己的页数，**不再**因为盖住文档就把条收掉。
    /// </summary>
    internal bool PageBarVisible => BarLayout.PageBarEnabled && PageBarContext;

    /// <summary>这会儿轮不轮得到翻页条 / 缩放条出场（不看各自的开关）。</summary>
    internal bool PageBarContext => (PageBarActive && (PptMode || !PassThrough))
        || (BarLayout.PreviewActive && UiOverlayOpen);

    /// <summary>翻页条、缩放条至少有一条在屏幕上（两个开关各管各的，命中 / 脏区 / 淡出都看它）。</summary>
    internal bool AnyPageBarVisible => PageBarVisible || DocZoomBar;

    /// <summary>条上的"第几页"（1 起）。白板 = 白板自己的屏页；文档 = 视口中心所在页。</summary>
    internal int BarPageNow
    {
        get
        {
            if (BoardOn) return ScreenIndex;
            if (!PptMode && DocView.IsOpen)
            {
                var vp = ViewportCanvas;
                int i = DocView.CurrentIndex(vp.MinY, vp.MaxY);
                if (i < 0) i = DocView.FirstAtOrAfter(vp.MinY);
                if (i >= DocView.Count) i = DocView.Count - 1;
                return 1 + Math.Max(0, i);
            }
            if (!BoardOn && !PptMode && !DocView.IsOpen && BarLayout.PreviewActive) return 3;
            return PptSlide;
        }
    }

    /// <summary>条上的"共几页"。白板 = 白板自己的内容页数。</summary>
    internal int BarTotal => BoardOn ? BoardPageCount
                           : !PptMode && DocView.IsOpen ? DocView.Count
                           : !PptMode && !DocView.IsOpen && BarLayout.PreviewActive ? 12
                           : PptTotal;

    /// <summary>条上写的当前页 / 总页数（各处画页码都用它）。放映中读不到页码时是"–"，绝不写旧数字。</summary>
    internal (string Now, string Total) BarPageText => !BoardOn && PptPageUnknown
        ? ("–", "–") : (BarPageNow.ToString(), BarTotal.ToString());

    /// <summary>翻上/下一页（箭头）。白板 = 白板自己的屏页；文档 = 跳页顶。</summary>
    internal void BarPrev()
    {
        if (BoardOn) FlipPage(false);
        else if (!PptMode && DocView.IsOpen) FlipPage(false);
        else PptPrevFromUi();
    }

    internal void BarNext()
    {
        if (BoardOn) FlipPage(true);
        else if (!PptMode && DocView.IsOpen) FlipPage(true);
        else PptNextFromUi();
    }

    /// <summary>跳到第 <paramref name="page"/> 页（1 起；页号面板用）。文档模式 = 页顶对齐视口顶。</summary>
    internal void BarGoto(int page)
    {
        // 同 FlipPage：文本编辑中跳页，先把文本框提交。
        if (_textBoxEditing) EndTextBoxEditFromUi(true);
        StopDocPanFling();
        if (BoardOn)
        {
            int idx = Math.Clamp(page - 1, 0, Math.Max(0, BoardPageCount - 1));
            float want = ClampOffset(_virtualY - idx * PageHeightCanvas * ViewScaleSafe);
            if (Math.Abs(want - ViewOffsetY) < 1f) return;
            // 同 FlipPage：跳页只动相机，选区留在上一屏会让统一面板悬空显示在新一屏上。
            ClearSelectionForNewContext();
            if (!ClientAreaAnimationOn)
            {
                ViewOffsetY = want;
                _camAnimating = false;
                _dirty = true;
            }
            else
            {
                _camFrom = ViewOffsetY;
                _camTo = want;
                _camStartMs = NowMs;
                _camAnimMs = CamAnimMs;
                _camAnimating = true;
                _dirty = true;
            }
            Console.WriteLine($"[白板] 跳到第 {idx + 1} 页");
            return;
        }
        if (!PptMode && DocView.IsOpen)
        {
            DismissDocResume("跳页");
            int idx = Math.Clamp(page - 1, 0, Math.Max(0, DocView.Count - 1));
            float want = ClampOffset(_virtualY - DocView.TopOf(idx) * ViewScaleSafe);
            if (Math.Abs(want - ViewOffsetY) >= 1f)
            {
                ClearSelectionForNewContext();
                DocView.PinPage(idx);
                if (!ClientAreaAnimationOn)
                {
                    ViewOffsetY = want;
                    _camAnimating = false;
                    DocView.UnpinPage();
                    _dirty = true;
                    NoteDocResumeChange();
                }
                else
                {
                    _camFrom = ViewOffsetY; _camTo = want; _camStartMs = NowMs;
                    _camAnimMs = DocMemory.FlipMs;
                    _camAnimating = true;
                    _dirty = true;
                    NoteDocResumeChange();
                }
            }
            Console.WriteLine($"[文档] 跳到第 {idx + 1} 页");
            return;
        }
        if (PptMode) ExitFocus("翻页");
        PostPptCommand(3, page);                    // 3 = 跳到第 n 页
        Console.WriteLine($"[PPT] 跳到第 {page} 页");
    }

    // ======================================================================
    //  文档页空间（墨迹和桌面板书 / PPT 批注互不污染；相机各自记忆）
    // ======================================================================

    /// <summary>
    /// 进文档页空间：记住当前（桌面）槽的相机位置 → 切到文档槽 → 恢复文档槽的位置。
    /// 每槽一个相机位置是 PPT 模式早就用的机制（<c>_pageScroll</c>，见 Ppt.GotoPage）。
    /// </summary>
    private void EnterDocPageSpace(string storeKey)
    {
        _pageScroll[Doc.PageKey] = ViewOffsetY;
        if (Doc.SwitchPage(DocStore.SlotOf(storeKey)))
        {
            ViewOffsetY = _pageScroll.TryGetValue(Doc.PageKey, out var v) ? v : 0f;
            ClampViewOffset();
            _camAnimating = false;
            Doc.InvalidateAll();        // 内容全换：分块缓存整层作废（同 GotoPage）
        }
    }

    /// <summary>回桌面页空间（关文档时）。</summary>
    private void LeaveDocPageSpace()
    {
        _pageScroll[Doc.PageKey] = ViewOffsetY;
        if (Doc.SwitchPage(0))
        {
            ViewOffsetY = _pageScroll.TryGetValue(0, out var v) ? v : 0f;
            ClampViewOffset();
            _camAnimating = false;
            Doc.InvalidateAll();
        }
    }

    /// <summary>
    /// 读回这份文档的批注（侧车优先，其次 PDF 内嵌；**目标槽一定先清空**）。
    ///
    /// 为什么“没文件”也要清槽：同一个哈希槽可能在本次运行里被别的路径先塞过内容
    /// （历史版本 PPT 整份保存就干过），不清就会把上一份笔记当成这一份的空白继承下来。
    /// 读坏也先显示空白、绝不合并，但原文件受保护（见 <see cref="UnreadableNotes"/>），
    /// 也不拿 PDF 内嵌的旧笔记顶替——老师会以为那就是全部。
    ///
    /// **自动保存只关侧车，不关内嵌数据**：导出 PDF 里的笔记是文件本身的一部分，
    /// 老师关掉“自动保存墨迹”也不该让回编失效；只有侧车读写受这个开关影响。
    /// </summary>
    private void LoadDocInk(string storeKey)
    {
        if (storeKey.Length == 0) return;
        int slot = Doc.PageKey;
        DocEmbeddedRestoredCount = 0;
        Doc.LoadPageContent(slot, new List<Stroke>(), 0);   // 先清；自带清撤销栈

        try
        {
            var policy = PptSessionStore.ResolveEntryPolicy(NotesAutoSaveOn, RestoreInkOnStartup);
            _docAutoRestoreThisSession = policy.ShouldAutoRestore;
            _docSessionId = null;

            if (policy.ShouldArchiveAndClearRoot)
            {
                // 开启自动保存但关闭自动恢复：先把已有活动墨迹归档到历史场次再开空白页，避免覆盖丢失历史板书。
                DocSessionStore.ArchiveActiveIfNeeded(storeKey, clearActive: true);
            }

            if (policy.ShouldAutoRestore)
            {
                if (DocSync.PendingLoadStrokes != null)
                {
                    var pending = DocSync.PendingLoadStrokes;
                    int pendingMax = DocSync.PendingLoadMaxId;
                    DocSync.PendingLoadStrokes = null;
                    DocSync.PendingLoadMaxId = 0;
                    Doc.LoadPageContent(slot, pending, pendingMax);
                    Console.WriteLine($"[文档] 载入已对齐的改版批注 {pending.Count} 个对象");
                    return;
                }
                var read = DocStore.Read(storeKey, out var blob);
                if (read == NoteRead.Loaded)
                {
                    List<Stroke> strokes = null;
                    int maxId = 0;
                    try { strokes = InkSerializer.LoadStrokes(blob, out maxId); }
                    catch (Exception ex)
                    {
                        Console.WriteLine("[文档] 批注文件解析失败（原文件保留）：" + ex.Message);
                        DocStore.MarkUnreadable(storeKey);
                        read = NoteRead.Unreadable;
                    }
                    if (strokes != null)
                    {
                        Doc.LoadPageContent(slot, strokes, maxId);
                        Console.WriteLine($"[文档] 读回批注 {strokes.Count} 个对象");
                        return;
                    }
                }
                if (read == NoteRead.Unreadable)
                {
                    ShowToast("这份文档以前的批注没读出来，原文件已保留", 5000);
                    return;
                }
            }
            else
            {
                DocSync.PendingLoadStrokes = null;
                Console.WriteLine(NotesAutoSaveOn
                    ? "[文档] 自动恢复上次板书关着：不自动加载旧墨迹（历史板书已保留，可从菜单手动调取）"
                    : "[文档] 自动保存关着：不读本机侧车");
                DocStore.MarkNotLoaded(storeKey);
                if (!RestoreInkOnStartup) return;
            }

            // 侧车没有 / 自动保存关着但允许恢复时，再试 PDF 内嵌的“可回编笔记包”。
            if (TryLoadPdfNotesFromAttachment(slot, out int restored))
            {
                DocEmbeddedRestoredCount = restored;
                if (restored > 0)
                    ShowToast($"已从 PDF 内嵌数据恢复 {restored} 个可编辑批注", 2600);
                return;
            }
            if (!string.IsNullOrEmpty(PdfNoteLoadReason))
                ShowToast($"这份 PDF 有内嵌笔记但未恢复：{PdfNoteLoadReason}（旧墨迹只能查看）", 5200);

            // 两边都没有 = 这份 PDF 还没有批注；槽已经在上面清过了。
        }
        catch (Exception ex)
        {
            Console.WriteLine("[文档] 读批注失败（当作没有）：" + ex.Message);
            Doc.LoadPageContent(slot, new List<Stroke>(), 0);
        }
    }

    /// <summary>
    /// 写文档批注（自动保存开着才写；**空文档不留空文件**——把已有文件删掉就完了，同 PPT 的规矩）。
    /// 关闭文档、节流（<see cref="StepDocAutoSave"/>）都走这里。
    /// `force=true`：不管自动保存开关都写——「清空当前页」要立刻把剩下的页落盘，
    /// 否则关掉自动保存时，重开又回到清空前。
    /// </summary>
    internal void SaveDocInk(bool force = false)
    {
        if (DocStoreKey.Length == 0) return;
        if (!force && !NotesAutoSaveOn) return;
        try
        {
            // **按这份文档自己的页槽取内容**，不能取 `Doc.Strokes`（那是当前显示页）。
            // 白板盖在 PDF 上 / PPT 放映中时，当前页并不归这份文档；用它保存就是把
            // 白板或幻灯片写进 PDF。`StrokesOf` 没有该槽时按“空文档”处理。
            var strokes = Doc.StrokesOf(CurrentDocSlot) ?? new List<Stroke>();
            bool savedInk = false, clearedInk = false;
            if (strokes.Count > 0)
            {
                DocStore.Save(DocStoreKey, InkSerializer.SaveStrokes(strokes));
                _docSessionId = DocSessionStore.SaveSessionSnapshot(DocStoreKey, strokes, _docSessionId);
                savedInk = true;
            }
            // 没读进来的旧批注：内存里空着不等于老师清空了，只有明确清空（force）才动它。
            else if (force || (_docAutoRestoreThisSession && !DocStore.IsUnreadable(DocStoreKey)))
            {
                DocStore.Delete(DocStoreKey);
                clearedInk = true;
            }
            if (_pdfDoc != null) SaveDocPageMeta(strokes);
            if (savedInk) UpdatePdfLineageIndex(true);
            else if (clearedInk) UpdatePdfLineageIndex(false);
            _docSavedVersion = Doc.Version;
        }
        catch (Exception ex) { Console.WriteLine("[文档] 批注写盘失败：" + ex.Message); }
    }

    // ---- 跨路径血缘：改名/移动自动承接 + 复制副本候选 -----------------------

    private List<DocPageFp> EnsureDocPageFps()
    {
        var fps = DocSync.CurrentPageFps;
        if (_pdfDoc == null || DocView.Count == 0) return fps ?? new List<DocPageFp>();
        if (fps == null || fps.Count != DocView.Count)
        {
            fps = DocPageFingerprint.ComputeForPdf(_pdfDoc);
            DocSync.CurrentPageFps = fps;
        }
        return fps;
    }

    /// <summary>把当前 PDF 的路径无关内容指纹 / 血缘写进索引（清空时 HasInk=false）。</summary>
    internal void UpdatePdfLineageIndex(bool hasInk, bool force = false)
    {
        if (_pdfDoc == null || string.IsNullOrEmpty(DocStoreKey) || string.IsNullOrEmpty(DocPath)) return;
        if (!string.Equals(Path.GetExtension(DocPath), ".pdf", StringComparison.OrdinalIgnoreCase)) return;
        if (!force && DocSync.IndexedKey == DocStoreKey && DocSync.IndexedPath == DocPath
            && DocSync.IndexedHasInk == hasInk) return;
        try
        {
            var fi = new FileInfo(DocPath);
            var fps = DocSync.CurrentPageFps;
            if (hasInk && (fps == null || fps.Count != DocView.Count)) fps = EnsureDocPageFps();
            var entry = new NoteLineageIndex.Entry
            {
                Key = DocStoreKey,
                SourcePath = DocPath,
                FileName = Path.GetFileName(DocPath),
                FileSize = fi.Exists ? fi.Length : 0,
                QuickHash = NoteLineageIndex.ContentFingerprintOf(DocPath),
                Lineage = NoteLineageIndex.BuildPdfLineage(DocPath, fps),
                PageCount = DocView.Count,
                UpdatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                HasInk = hasInk,
            };
            if (!NoteLineageIndex.Upsert(DocStore.Root, entry)) return;
            DocSync.IndexedKey = DocStoreKey;
            DocSync.IndexedPath = DocPath;
            DocSync.IndexedHasInk = hasInk;
        }
        catch (Exception ex) { Console.WriteLine("[文档] 更新文档血缘索引失败：" + ex.Message); }
    }

    private static bool PdfKeyHasInk(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        try
        {
            if (File.Exists(Path.Combine(DocStore.DirOf(key), "0.inkb"))) return true;
            return DocSessionStore.ListSessions(key).Count > 0;
        }
        catch { return false; /* 读不到按没有板书处理 */ }
    }

    /// <summary>StartDocView 排好页后：当前键盘上无 0.inkb 时，查血缘索引决定自动承接或显示复制候选提示。</summary>
    private void TryAutoAssociatePdfInk(string storeKey, IReadOnlyList<string> sourcePaths)
    {
        if (_pdfDoc == null || string.IsNullOrEmpty(storeKey) || string.IsNullOrEmpty(DocPath)) return;
        if (sourcePaths == null || sourcePaths.Count != 1) return;
        if (!string.Equals(Path.GetExtension(DocPath), ".pdf", StringComparison.OrdinalIgnoreCase)) return;
        if (PdfKeyHasInk(storeKey)) return;
        if (!NoteLineageIndex.HasIndex(DocStore.Root)) return;

        string contentFp = NoteLineageIndex.ContentFingerprintOf(DocPath);
        var match = NoteLineageIndex.FindBestCandidate(DocStore.Root, storeKey, DocPath,
            contentFp, NoteLineageIndex.BuildPdfLineage(DocPath, null), null, PdfKeyHasInk);
        if (match == null)
        {
            // 跨路径第二梯队只需前 16 页指纹（与索引里保存的口径一致），避免超长 PDF 全页渲染卡顿。
            var fps16 = DocPageFingerprint.ComputeForPdf(_pdfDoc, maxPages: 16);
            match = NoteLineageIndex.FindBestCandidate(DocStore.Root, storeKey, DocPath,
                contentFp, NoteLineageIndex.BuildPdfLineage(DocPath, fps16), fps16, PdfKeyHasInk);
        }
        if (match == null) return;
        if (!match.OldStillExists) AutoAssociatePdfFromOldKey(storeKey, sourcePaths, match);
        else ShowDocCopyCandidatePrompt(match);
    }

    private static List<Stroke> LoadPdfStrokesForCandidate(string key, out List<DocPageMetaEntry> oldMeta)
    {
        oldMeta = DocPageMetaStore.LoadMeta(key);
        if (string.IsNullOrEmpty(key)) return null;
        try
        {
            if (DocStore.Read(key, out var blob) == NoteRead.Loaded && blob != null)
            {
                var strokes = InkSerializer.LoadStrokes(blob, out _);
                if (strokes != null && strokes.Count > 0) return strokes;
            }
        }
        catch (Exception ex) { Console.WriteLine($"[文档] 读取原件板书失败（源键 {key}）：{ex.Message}"); }
        try
        {
            var sessions = DocSessionStore.ListSessions(key);
            foreach (var sess in sessions)
            {
                var strokes = DocSessionStore.LoadSessionStrokes(key, sess.Id, out _);
                if (strokes.Count > 0) return strokes;
            }
        }
        catch (Exception ex) { Console.WriteLine($"[文档] 读取原件历史板书失败（源键 {key}）：" + ex.Message); }
        return null;
    }

    private List<Stroke> MapPdfStrokesToCurrent(string targetKey, List<Stroke> oldStrokes,
        List<DocPageMetaEntry> oldMeta, out List<DocPageMetaEntry> newMeta)
    {
        newMeta = new List<DocPageMetaEntry>();
        var fps = EnsureDocPageFps();
        var newPages = new List<NewPageInfo>();
        TryBuildNewPages(CurrentDocPageRects(), fps, out newPages);
        if (newPages.Count == 0) return new List<Stroke>();
        List<Stroke> mapped;
        if (oldMeta != null && oldMeta.Count > 0)
        {
            var oldPages = BuildOldPages(oldMeta);
            var align = DocPageAligner.Align(oldPages, newPages);
            if (align.IsSameDocument)
            {
                var remap = DocPageAligner.RemapStrokes(oldPages, newPages, align, oldStrokes);
                foreach (var orphan in remap.Orphans) DocPageMetaStore.SaveOrphan(targetKey, orphan);
                mapped = remap.MappedStrokes;
            }
            else
            {
                mapped = oldStrokes;
            }
        }
        else
        {
            mapped = oldStrokes;
        }
        var rects = new List<RectF>(newPages.Count);
        foreach (var np in newPages) rects.Add(np.Rect);
        var counts = DocPageAligner.CountStrokesPerPage(rects, mapped);
        newMeta = new List<DocPageMetaEntry>(newPages.Count);
        for (int i = 0; i < newPages.Count; i++)
        {
            newMeta.Add(new DocPageMetaEntry
            {
                Index = i,
                Rect = newPages[i].Rect,
                StrokeCount = i < counts.Length ? counts[i] : 0,
                Fp = newPages[i].Fp,
            });
        }
        DocPageMetaStore.SaveMeta(targetKey, newMeta);
        return mapped;
    }

    private void AutoAssociatePdfFromOldKey(string storeKey, IReadOnlyList<string> sourcePaths,
                                            NoteLineageIndex.CandidateMatch match)
    {
        var oldStrokes = LoadPdfStrokesForCandidate(match.Entry.Key, out var oldMeta);
        if (oldStrokes == null || oldStrokes.Count == 0)
        {
            Console.WriteLine($"[文档] 源文件已改名/移动，但原《{match.Entry.FileName}》的板书为空或不可读");
            return;
        }
        var mapped = MapPdfStrokesToCurrent(storeKey, oldStrokes, oldMeta, out _);
        if (mapped.Count == 0) return;
        try
        {
            Directory.CreateDirectory(DocStore.DirOf(storeKey));
            DocStore.Save(storeKey, InkSerializer.SaveStrokes(mapped));
        }
        catch (Exception ex)
        {
            Console.WriteLine("[文档] 自动承接旧板书写入失败：" + ex.Message);
            return;
        }
        RebindDocSource(storeKey, sourcePaths);
        UpdatePdfLineageIndex(true);
        if (RestoreInkOnStartup)
        {
            DocSync.PendingLoadStrokes = mapped;
            DocSync.PendingLoadMaxId = MaxStrokeId(mapped);
            ShowToast($"已自动关联原文件《{match.Entry.FileName}》的板书", 4000);
            Console.WriteLine($"[文档] 已自动关联原文件《{match.Entry.FileName}》的板书（旧键 {match.Entry.Key} → 新键 {storeKey}）");
        }
        else
        {
            DocSessionStore.ArchiveActiveIfNeeded(storeKey, clearActive: false);
            Console.WriteLine($"[文档] 已自动关联原文件《{match.Entry.FileName}》的板书（自动恢复关着：已收进历史墨迹）");
        }
    }

    private void ShowDocCopyCandidatePrompt(NoteLineageIndex.CandidateMatch match)
    {
        var s = DocSync;
        s.CopyCandidateKey = match.Entry.Key;
        s.CopyCandidateName = match.Entry.FileName;
        s.CopyCandidatePath = match.Entry.SourcePath;
        s.PromptKind = DocSyncPromptKind.CopyCandidate;
        s.PromptLine1 = $"检测到原件《{match.Entry.FileName}》有板书";
        s.PromptLine2 = "复制导入后与原件独立，互不影响";
        s.PromptPrimaryLabel = "导入板书";
        s.PromptSecondaryLabel = "保持空白";
        s.Hover = s.Pressed = 0;
        if (DocResumeVisible) DismissDocResume("复制候选提示");
        _dirty = true;
        NotifyUiStateChanged();
        Console.WriteLine($"[文档] 检测到原件《{match.Entry.FileName}》有板书（副本默认空白，等待选择）");
    }

    /// <summary>点「导入板书」：把原件板书对齐到当前副本页矩形并独立写入当前键，绝不改原件目录。</summary>
    internal bool ImportCopyCandidateInk()
    {
        if (!DocView.IsOpen || _pdfDoc == null || DocStoreKey.Length == 0
            || string.IsNullOrEmpty(DocSync.CopyCandidateKey))
        {
            DismissDocSyncPrompt("导入板书");
            return false;
        }
        string sourceKey = DocSync.CopyCandidateKey;
        string name = DocSync.CopyCandidateName;
        var oldStrokes = LoadPdfStrokesForCandidate(sourceKey, out var oldMeta);
        if (oldStrokes == null || oldStrokes.Count == 0)
        {
            DismissDocSyncPrompt("导入失败");
            ShowToast("原件板书为空或已失效", 3000);
            return false;
        }
        var mapped = MapPdfStrokesToCurrent(DocStoreKey, oldStrokes, oldMeta, out _);
        DismissDocSyncPrompt("导入板书");
        if (mapped.Count == 0)
        {
            ShowToast("原件板书为空或已失效", 3000);
            return false;
        }
        Doc.LoadPageContent(CurrentDocSlot, mapped, MaxStrokeId(mapped));
        Doc.InvalidateAll();
        _dirty = true;
        SaveDocInk(force: true);
        RebindDocSource(DocStoreKey, new[] { DocPath });
        _docSavedVersion = Doc.Version;
        ShowToast(string.IsNullOrEmpty(name)
            ? "已从原件导入板书（与原件独立）"
            : $"已从《{name}》导入板书（与原件独立）", 4000);
        Console.WriteLine($"[文档] 已从《{name}》导入原件板书（独立副本，源键 {sourceKey}）");
        return true;
    }

    /// <summary>
    /// 节流自动保存（主循环每拍调）：文档开着 + 自动保存开 + **人就在这份文档的页槽上**
    /// + 真的变了 + 到间隔。
    ///
    /// 最后那条“页槽”判断是硬约束：全局 `Doc.Version` 会被白板/PPT/展台的内容变化推高，
    /// 只靠它判断“文档变没变”会把别的纸的改动当成文档改动。
    /// </summary>
    internal void StepDocAutoSave()
    {
        if (DocStoreKey.Length == 0 || !NotesAutoSaveOn) return;
        if (!IsOnDocumentPage) return;
        if (NowMs < _nextDocAutoSaveAtMs) return;
        _nextDocAutoSaveAtMs = NowMs + _autoSaveEveryMs;
        if (Doc.Version == _docSavedVersion) return;
        SaveDocInk();
    }

    /// <summary>「清空文档墨迹」（菜单第 4 项）：清当前槽 + **连盘一起删**（同 PPT 的理由）。</summary>
    internal void ClearDocMarks()
    {
        // 只清“这份文档”的槽。白板/PPT 盖着时调用方应先走它们自己的分支；
        // 这里再兜一道，避免状态错位时把当前白板/PPT 页当成文档清掉。
        if (!IsOnDocumentPage)
        {
            Console.WriteLine("[文档] 清空跳过：当前页不是文档页槽");
            SetInkStatus("当前不在文档页，未清空");
            return;
        }
        int n = Doc.Strokes.Count;
        Doc.Clear();
        DocPageMetaStore.DeleteAllOrphans(DocStoreKey);
        DocStore.Delete(DocStoreKey);
        DocSessionStore.DeleteAllSessions(DocStoreKey);
        UpdatePdfLineageIndex(false);
        _docSessionId = null;
        _docSessions = new List<PptSessionStore.SessionInfo>();
        _docSavedVersion = Doc.Version;
        SetInkStatus($"已清空文档墨迹（{n} 个对象）");
        Console.WriteLine($"[文档] 清空文档墨迹：{n} 个对象（连盘）");
    }

    internal void RefreshDocHistoryList()
    {
        if (!DocView.IsOpen || DocStoreKey.Length == 0)
        {
            _docSessions = new List<PptSessionStore.SessionInfo>();
            return;
        }
        if (!_docAutoRestoreThisSession)
            DocSessionStore.ArchiveActiveIfNeeded(DocStoreKey, clearActive: false);
        _docSessions = DocSessionStore.ListSessions(DocStoreKey);
        var orphans = DocPageMetaStore.ListOrphans(DocStoreKey);
        foreach (var o in orphans)
        {
            _docSessions.Add(new PptSessionStore.SessionInfo
            {
                Id = "orphan:" + o.Id,
                Dir = Path.Combine(DocStore.DirOf(DocStoreKey), "orphans", o.Id + ".inkb"),
                CreatedUtc = o.SavedAtUtc.ToUniversalTime(),
                PageCount = 1,
                StrokeCount = o.StrokeCount,
                TimeOverride = $"未归属·原第{o.OldPage}页",
                DetailOverride = $"{o.StrokeCount}笔·贴到当前页",
            });
        }
    }

    internal bool LoadDocHistorySession(PptSessionStore.SessionInfo info)
    {
        if (info == null || !DocView.IsOpen || DocStoreKey.Length == 0) return false;
        if (info.Id.StartsWith("orphan:", StringComparison.Ordinal))
            return PasteOrphanHistorySession(info);
        var strokes = DocSessionStore.LoadSessionStrokes(DocStoreKey, info.Id, out int maxId);
        if (strokes.Count == 0)
        {
            ShowToast("该次历史墨迹为空或已失效", 3000);
            return false;
        }
        Doc.LoadPageContent(CurrentDocSlot, strokes, maxId);
        Doc.InvalidateAll();
        _dirty = true;
        ShowToast($"已加载历史墨迹（{info.TimeLabel}，{strokes.Count} 笔）", 3500);
        return true;
    }

    /// <summary>翻页条菜单里点一条「未归属·原第N页」：把孤儿页仿射贴到当前视口所在页（追加、可撤销、立即保存）。</summary>
    private bool PasteOrphanHistorySession(PptSessionStore.SessionInfo info)
    {
        if (!IsOnDocumentPage || DocView.Count == 0)
        {
            ShowToast("请先回到文档页再贴入未归属板书", 3000);
            return false;
        }
        var vp = ViewportCanvas;
        int idx = DocView.CurrentIndex(vp.MinY, vp.MaxY);
        if (idx < 0) idx = DocView.FirstAtOrAfter(vp.MinY);
        idx = Math.Clamp(idx, 0, Math.Max(0, DocView.Count - 1));
        var page = DocView.At(idx);
        if (page == null) return false;
        var strokes = DocPageMetaStore.LoadOrphanStrokes(DocStoreKey, info.Id, page.Rect,
                                                         out int oldPage, out int count);
        if (strokes.Count == 0)
        {
            ShowToast("该未归属板书为空或已失效", 3000);
            return false;
        }
        Doc.AddStrokes(strokes);
        Doc.InvalidateAll();
        _dirty = true;
        SaveDocInk(force: true);
        ShowToast($"已将原第 {oldPage} 页板书（{strokes.Count} 笔）贴到当前第 {idx + 1} 页", 4000);
        return true;
    }

    /// <summary>
    /// 「打开文档…」（更多 → 墨迹）：多选对话框 → 图片铺页 / PDF 渲染 / PPT 直映（调 Office/WPS 放）。
    /// 与「打开墨迹」同一套对话框纪律：看门线程、焦点借用、自检不弹框。
    /// </summary>
    internal void OpenDocumentFromUi()
    {
        if (PptMode) { SetInkStatus("放映中不开文档（先退出放映）"); return; }
        if (!ExportDialogEnabled) { SetInkStatus("自检模式不弹对话框"); return; }

        string dir = GetUiPref("docDir");
        BorrowFocusForDialog();
        ExportDialogOpen = true;
        string[] files;
        try { files = ExportFileDialog.AskForOpenDocuments(OwnerHwnd(), dir); }
        catch (Exception ex) { SetInkStatus("弹打开对话框失败：" + ex.Message); return; }
        finally { ExportDialogOpen = false; ReturnFocusAfterDialog(); }
        if (files == null || files.Length == 0) { SetInkStatus("已取消"); return; }
        SetUiPref("docDir", System.IO.Path.GetDirectoryName(files[0]) ?? "");

        var err = OpenDocuments(files);
        if (err != null) { SetInkStatus("打开文档失败：" + err); return; }
        PrepareAnnotateAfterOpen();
    }

    /// <summary>
    /// **「打开…」**（2026-10-16 合并入口：原「打开墨迹」＋「打开文档」，用户定 7→5）。
    /// 一条"打开"收全——板书 .inkb / 图片 / PDF / PPT，**按扩展名分派**：
    /// 单独一个 .inkb → 替换板书（先备份）；其余 → 铺页 / 放映（图片仍可多选）。
    /// 放映中不响应；结果写进 <see cref="UiState.InkStatus"/>。
    /// </summary>
    internal void OpenBoardAnyFromUi()
    {
        if (PptMode) { SetInkStatus("放映中不打开（先退出放映）"); return; }
        if (!ExportDialogEnabled) { SetInkStatus("自检模式不弹对话框"); return; }

        string dir = GetUiPref("docDir");
        BorrowFocusForDialog();
        ExportDialogOpen = true;
        string[] files;
        try
        {
            files = ExportFileDialog.AskForOpenDocuments(OwnerHwnd(), dir,
                        ExportFileDialog.OpenAnyFilter, "打开（板书 / 图片 / PDF / PPT）");
        }
        catch (Exception ex) { SetInkStatus("弹打开对话框失败：" + ex.Message); return; }
        finally { ExportDialogOpen = false; ReturnFocusAfterDialog(); }
        if (files == null || files.Length == 0) { SetInkStatus("已取消"); return; }
        SetUiPref("docDir", System.IO.Path.GetDirectoryName(files[0]) ?? "");
        OpenBoardAnyCore(files);
    }

    /// <summary>「打开…」的分派核心（自检直接调它，绕开对话框）。</summary>
    internal void OpenBoardAnyCore(string[] files)
    {
        if (files == null || files.Length == 0) { SetInkStatus("没有选中文件"); return; }
        // 板书文件 = "替换整块板书"的重动作：只认单独一份（混选里不做，把原因说清）。
        bool anyInk = false;
        foreach (var f in files)
            if (string.Equals(System.IO.Path.GetExtension(f), ".inkb", StringComparison.OrdinalIgnoreCase))
            { anyInk = true; break; }
        if (anyInk && files.Length > 1)
        {
            SetInkStatus("板书文件（.inkb）请单独打开（它会替换整块板书）");
            return;
        }
        if (anyInk) { StartInkOpen(files[0]); return; }   // 大 .inkb 走后台（见 StartInkOpen）
        var err = OpenDocuments(files);
        if (err != null) { SetInkStatus("打开失败：" + err); return; }
        PrepareAnnotateAfterOpen();
    }

    /// <summary>
    /// 「更多 → 最近文档」点某一行：**不弹对话框**，直接按上次那批路径重开。
    /// 文件没了就跳过那一份（全没了只回一句提示，不抛、不关别的东西）。
    /// 返回 true = 已经发起打开（面板可以关掉了）。
    /// </summary>
    internal bool OpenRecentDocumentFromUi(string[] paths)
    {
        if (PptMode) { SetInkStatus("放映中不开文档（先退出放映）"); return false; }
        if (paths == null || paths.Length == 0) return false;

        var live = new List<string>(paths.Length);
        foreach (var p in paths)
            if (!string.IsNullOrWhiteSpace(p) && System.IO.File.Exists(p)) live.Add(p);

        if (live.Count == 0)
        {
            string name = paths.Length > 0 ? System.IO.Path.GetFileName(paths[0]) : "";
            SetInkStatus(name.Length > 0 ? $"文件已经不在了：{name}" : "文件已经不在了");
            Console.WriteLine("[最近文档] 文件已经不在了：" + string.Join("；", paths));
            return false;
        }

        var err = OpenDocuments(live);
        if (err != null) { SetInkStatus("打开失败：" + err); return false; }
        PrepareAnnotateAfterOpen();

        // 这一条里有文件已经没了：实际打开的那几条刚记成新的一条，
        // 把原来那条（含已删文件）删掉——列表里同一份文档不会留两行。
        if (live.Count != paths.Length)
        {
            try
            {
                var list = RecentDocs.Parse(GetUiPref(RecentDocs.PrefKey));
                if (RecentDocs.RemoveSet(list, paths))
                {
                    SetUiPref(RecentDocs.PrefKey, RecentDocs.Format(list));
                    FlushSettings();
                }
            }
            catch (Exception ex) { Console.WriteLine("[最近文档] 清理旧条目失败（不影响打开）：" + ex.Message); }
        }
        return true;
    }

    /// <summary>
    /// 打开成功后记一条「最近文档」（界面「更多 → 最近文档」读它）。
    ///
    /// 只认**文档**（图片 / PDF / PPT）：板书 .inkb 走的是"替换整块板书"，
    /// 不在这个列表里重复出现（它有「历史板书」那条自己的入口）。
    /// </summary>
    private void RecordRecentDoc(IReadOnlyList<string> paths)
    {
        if (paths == null || paths.Count == 0) return;
        try
        {
            bool any = false;
            foreach (var p in paths)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                var ext = System.IO.Path.GetExtension(p);
                if (DocImageSource.IsImage(p) || PptLaunch.IsPpt(p)
                    || string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase))
                { any = true; break; }
            }
            if (!any) return;

            var list = RecentDocs.Parse(GetUiPref(RecentDocs.PrefKey));
            RecentDocs.Push(list, paths, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            SetUiPref(RecentDocs.PrefKey, RecentDocs.Format(list));
            // 打开文档是低频动作：直接落盘，别等退出时才写（崩溃也不丢）。
            FlushSettings();
        }
        catch (Exception ex)
        {
            Console.WriteLine("[文档] 记「最近文档」失败（不影响打开）：" + ex.Message);
        }
    }

    /// <summary>
    /// 打开文档**成功之后**的"准备批注"组合（2026-10-16 用户提议：
    /// "穿透模式里打开 PDF，屏幕上什么都不显示，这样才知道 PDF 打开了？"）：
    ///   · **在穿透里 → 自动退出穿透**：穿透下页位图是**全放掉**的（省内存）——
    ///     PDF 打开了屏幕上却没有东西、也没法写；退出来页面立刻上屏，就知道"已就绪"；
    ///   · **总是把工具切回画笔、手掌关掉**（2026-11-15 用户定：文档模式像放映——
    ///     "打开就是笔"是这一模式的默认态；不这样的话上次用橡皮，一打开文档就是橡皮，
    ///     看起来像"PDF 不能写字"）。
    /// </summary>
    private void PrepareAnnotateAfterOpen()
    {
        bool wasPass = PassThrough;
        ExitDocPan("打开文档");
        if (wasPass) SetPassThrough(false, restoreBoard: false);   // 画布保持眼前所见（文档），不弹回白板
        SetToolFromUi(Tool.Pen);
        // 文档模式里的课堂窗（计时 / 点名）**不靠穿透**：这里退掉的强制穿透标记同步失效，
        // 关文档时由 CloseDocument 按"卡片还开着"重新补回（2026-11-16，PDF 被吞那条的孪生面）。
        Classroom.NotePassThroughReleasedForDoc();
        if (wasPass) SetInkStatus(InkStatus + "；已在穿透里自动退出穿透并切回「笔」");
        NotifyUiStateChanged();
    }

    /// <summary>
    /// 自检用：绕开对话框，直接按扩展名分派。`.inkb` 走的是**异步**路，
    /// 所以这里等它落地（老自检要的是"调完就能判"的确定性，不是同步实现）。
    /// </summary>
    internal void OpenBoardAnyForTest(string[] files)
    {
        OpenBoardAnyCore(files);
        WaitInkOpenForTest();
    }

    /// <summary>自检用：只跑"打开成功之后"的准备批（退穿透 / 切画笔），配合 StartDocViewForTest。</summary>
    internal void PrepareAnnotateAfterOpenForTest() => PrepareAnnotateAfterOpen();

    /// <summary>自检用：只跑"正在打开…"提示 + 强制一帧（验提示真的在阻塞调用之前上屏）。</summary>
    internal void ShowBusyHintForTest(string name) => ShowBusyHintAndPump(name);

    /// <summary>「关闭文档」：页位图 / 解码缓存 / PDF 全放；**批注留在画布上**。</summary>
    internal void CloseDocumentFromUi()
    {
        if (!DocView.IsOpen && _pdfDoc == null) { SetInkStatus("当前没有打开的文档"); return; }
        CloseDocument();
    }

    /// <summary>
    /// 文档页是否交给**后台线程**渲染（产品 = true）。自检里要"确定性的一拍一页"时关掉它
    /// （关掉就回到"同步当场渲"，判据稳定、不掺时序）。
    /// </summary>
    internal bool DocPageWorker = true;

    /// <summary>
    /// 打开文档。返回 null = 成功；否则是给用户看的一句失败原因。
    /// 分工：都是图片 → 一叠图页；就一份 PDF → PDF 文档；就一份 PPT → 直映（调 Office/WPS 放）；混选 → 提示重选。
    /// </summary>
    internal string OpenDocuments(IReadOnlyList<string> paths)
    {
        if (FreezeOn) ExitFreeze();
        if (paths == null || paths.Count == 0) return "没有选中文件";
        // 打开文档 = 换掉眼前这一份：在途的"打开墨迹"结果不能迟到地盖上来。
        CancelInkOpen();

        var images = new List<string>();
        var pdfs = new List<string>();
        var ppts = new List<string>();
        foreach (var p in paths)
        {
            if (DocImageSource.IsImage(p)) images.Add(p);
            else if (string.Equals(System.IO.Path.GetExtension(p), ".pdf", StringComparison.OrdinalIgnoreCase))
                pdfs.Add(p);
            else if (PptLaunch.IsPpt(p)) ppts.Add(p);
        }

        // PPT 走"直映"：不铺页、不进文档层——交给系统里现成的 Office/WPS 放起来
        // （放映检测 / 批注联动由现成的 Ppt.cs 接管，见 LaunchPptShow）。
        if (ppts.Count > 0)
        {
            if (images.Count > 0 || pdfs.Count > 0) return "PPT 和图片/PDF 不能一起选（一次选一种）";
            if (ppts.Count > 1) return $"PPT 一次放一个（这次选了 {ppts.Count} 个）";
            // 叫 Office/WPS 起来是**同步阻塞**的（可能几秒）：先把提示贴出去再叫。
            ShowBusyHintAndPump(System.IO.Path.GetFileName(ppts[0]));
            string msg = LaunchPptShow(ppts[0]);
            FinishPptHint(msg);
            // 放映喊起来了（含"退回普通打开"的兜底）才算打开成功 → 记「最近文档」。
            if (msg == null) RecordRecentDoc(ppts);
            return msg;
        }

        if (pdfs.Count == 0 && images.Count > 0)
        {
            ShowBusyHintAndPump(images.Count == 1
                ? System.IO.Path.GetFileName(images[0]) : $"{images.Count} 张图片");
            string err = OpenImageDocument(images);
            FinishBusyHint(err);
            return err;
        }
        if (images.Count == 0 && pdfs.Count == 1)
        {
            ShowBusyHintAndPump(System.IO.Path.GetFileName(pdfs[0]));
            string err = OpenPdfDocument(pdfs[0]);
            FinishBusyHint(err);
            return err;
        }
        if (pdfs.Count > 0) return "PDF 一次打开一份（图片可以多选）";
        return "没有能打开的文件（支持图片、PDF 和 PPT）";
    }

    /// <summary>
    /// **"正在打开…"提示 + 强制出一帧**（2026-11-16）：打开 PDF / 图片 / PPT 的那一步
    /// 是同步阻塞的（PDFium 原生库、Office/WPS 启动几秒都正常）。不先把这一帧真贴出去，
    /// 提示就只是内存里的一句话，屏幕上还是上一帧——用户看到的就是"点了没反应"。
    ///
    /// ⚠ 只在**消息线程**上调（打开命令都从 WndProc 那条路来，不在 RenderAll 里）。
    /// </summary>
    private void ShowBusyHintAndPump(string name)
    {
        string text = Loc.T("正在打开 {0}…", name);
        ShowToast(text, 30000);     // 30 秒兜底；打开一结束就主动收掉（成功/失败都收）
        SetInkStatus(text);
        RenderAll();
    }

    /// <summary>打开结束：成功就收掉提示；失败把提示换成原因（2 秒后自己消失）。</summary>
    private void FinishBusyHint(string error)
    {
        if (string.IsNullOrEmpty(error))
        {
            ClearToast();
            FlushPendingDocOpenToast();
            return;
        }
        ShowToast(error.StartsWith("打开", StringComparison.Ordinal) ? error : "打开失败：" + error);
    }

    /// <summary>PPT 直映的收尾：状态行里是失败原因就换成一条轻提示，否则收掉提示。</summary>
    private void FinishPptHint(string error)
    {
        bool fail = !string.IsNullOrEmpty(error)
                 || InkStatus.Contains("失败", StringComparison.Ordinal)
                 || InkStatus.Contains("不能", StringComparison.Ordinal)
                 || InkStatus.Contains("没有", StringComparison.Ordinal);
        if (fail) ShowToast(InkStatus);
        else ClearToast();
    }

    /// <summary>
    /// 打开一批图片：每张按屏宽铺页（超长图按 1 屏高切片），纵向一叠。
    /// 只有"读尺寸"这一步是现在做的（很快）；页位图到进视口才会生成（惰性）。
    /// </summary>
    internal string OpenImageDocument(IReadOnlyList<string> files)
    {
        var specs = new List<DocPages.Spec>();
        var opened = new List<string>(files.Count);       // 真的读出来的那些（最近文档只记它们）
        int ok = 0, bad = 0;
        int primaryW = Native.GetSystemMetrics(0);       // 页锚在主屏中心 → 按主屏宽铺页
        int primaryH = Native.GetSystemMetrics(1);
        int layoutW = DocMemory.LayoutWidth(primaryW);
        foreach (var f in files)
        {
            if (!DocImageSource.TryReadInfo(f, out int w, out int h)) { bad++; continue; }
            specs.AddRange(DocImageSource.PlanSpecs(f, w, h, layoutW, primaryH));
            opened.Add(f);
            ok++;
        }
        if (specs.Count == 0 || ok == 0) return "这些图片都读不了（格式不支持或文件损坏）";

        // **换文档 = 先结束上一份会话**：保存它的批注、释放页位图/PDF，再铺新页。
        // 不先关的话，上一份的 `DocStoreKey` 会被这里直接覆盖，槽位留在内存里，
        // 后面 PPT 整份保存 / 自动保存都可能把它带到别处。
        if (DocView.IsOpen || _pdfDoc != null) CloseDocument(enterPassThrough: false);

        DisposeDocPatch();        // 补丁线程先停：它正拿着上一份 PdfiumDoc 渲
        _pdfDoc?.Dispose();       // 换文档：上一份 PDF 放掉（图片文档不用它）
        _pdfDoc = null;
        DiagLog.PdfNote = $"image/{layoutW}px/cache1";

        string title = files.Count == 1 ? System.IO.Path.GetFileName(files[0]) : $"{ok} 张图片";
        StartDocView(specs, title, DocStore.KeyOf(files), opened);
        RecordRecentDoc(opened);           // 最近文档：一组图片算一份（读不了的别记）
        if (bad > 0) Console.WriteLine($"    [文档] 有 {bad} 个文件读不了，已跳过");
        return null;
    }

    /// <summary>
    /// 打开一份 PDF：每页按**屏宽**（fit width，用户 2026-10-07 定）排页，纵向一叠。
    /// 页位图惰性生成——打开只做"页数 + 每页尺寸"（读头，很快）。
    /// </summary>
    internal string OpenPdfDocument(string path)
    {
        // **先停补丁线程，再碰 PDFium**：worker 可能正拿着旧 PdfiumDoc 在原生库里渲，
        // 而下面 `doc.Size(i)` 也要读 PDFium——两条线程同时进原生库会崩（2026-11-16 评审 P0-1）。
        // 打开失败要把补丁**补回给还在开着的旧文档**（见 EnsureDocPatch）。
        DisposeDocPatch();
        if (!Pdfium.Open(path, out var doc, out string err))
        {
            EnsureDocPatch();          // 失败不动当前文档：旧文档的高清补丁照旧
            if (!Pdfium.IsLibraryPresent()) ShowToast("未安装 PDF 批注组件，请在「更多 → 插件」下载安装", 4000);
            return err;
        }

        // 导出 PDF 自带“干净底页”：回编时渲染它，压平墨迹只留给别的软件看。
        PdfiumDoc renderDoc = doc;
        PdfiumDoc noteDoc = null;
        string baseTemp = null;
        string baseWhy = null;
        PdfNoteLoadReason = null;
        if (PdfCleanBase.TryPrepare(doc, out var cleanDoc, out baseTemp, out baseWhy, path))
        {
            renderDoc = cleanDoc;
            noteDoc = doc;
        }
        else if (!string.IsNullOrEmpty(baseWhy))
        {
            PdfNoteLoadReason = baseWhy;
            Console.WriteLine("[文档] " + baseWhy);
        }

        if (!TryBuildPdfSpecs(renderDoc, baseTemp, path, out var specs, out string specErr))
        {
            doc.Dispose();
            if (!ReferenceEquals(renderDoc, doc)) renderDoc.Dispose();
            noteDoc?.Dispose();
            if (!string.IsNullOrEmpty(baseTemp)) try { File.Delete(baseTemp); } catch { /* 删除失败不影响主流程 */ }
            EnsureDocPatch();
            return specErr;
        }

        // 新 PDF 已经读成功，现在才结束旧文档：保存旧批注 → 释放旧页位图/PDF →
        // 切回桌面，然后 `StartDocView` 再进新文档页槽。失败路径完全不动旧文档。
        if (DocView.IsOpen || _pdfDoc != null) CloseDocument(enterPassThrough: false);
        _pdfDoc?.Dispose();            // 旧文档这时才放：它上面已经没有 worker 了（CloseDocument 正常已置空）
        _pdfNoteDoc?.Dispose();
        _pdfNoteDoc = null;
        _pdfDoc = renderDoc;
        _pdfNoteDoc = noteDoc;
        _pdfBaseTempPath = baseTemp;
        PdfRenderIsCleanBase = noteDoc != null;
        DocPath = path;

        StartDocView(specs, System.IO.Path.GetFileName(path), DocStore.KeyOf(new[] { path }), new[] { path });
        RecordRecentDoc(new[] { path });   // 最近文档：PDF 一份
        return null;
    }

    /// <summary>按主屏宽排 PDF 页配方（打开 / 热同步共用）；失败返回给用户看的提示。</summary>
    private bool TryBuildPdfSpecs(PdfiumDoc renderDoc, string baseTemp, string path,
                                 out List<DocPages.Spec> specs, out string error)
    {
        specs = new List<DocPages.Spec>();
        error = null;
        try
        {
            int primaryW = Native.GetSystemMetrics(0);       // 页锚在主屏中心 → 按主屏宽渲染
            if (primaryW <= 0) primaryW = _virtualW;
            int layoutW = DocMemory.LayoutWidth(primaryW);
            int maxPx = DocMemory.MaxPagePixelsBase;
            for (int i = 0; i < renderDoc.PageCount; i++)
            {
                var (pw, ph) = renderDoc.Size(i);
                int displayW = Math.Max(1, primaryW);
                int displayH = Math.Max(1, (int)MathF.Round(ph * (displayW / pw)));
                int renderW = Math.Max(1, layoutW);
                int renderH = Math.Max(1, (int)MathF.Round(ph * (renderW / pw)));
                long px = (long)renderW * renderH;
                if (px > maxPx)
                {
                    float k = MathF.Sqrt((float)maxPx / px);
                    renderW = Math.Max(1, (int)MathF.Round(renderW * k));
                    renderH = Math.Max(1, (int)MathF.Round(renderH * k));
                    Console.WriteLine($"    [文档] 第 {i + 1} 页很大，渲染已缩到约 {maxPx / 1_000_000}MP");
                }
                specs.Add(new DocPages.Spec
                {
                    Kind = 1,
                    Source = baseTemp ?? path,
                    SourceIndex = i,
                    SrcX = 0f, SrcY = 0f, SrcW = pw, SrcH = ph,
                    OutW = displayW, OutH = displayH,
                    RenderW = renderW, RenderH = renderH,
                });
            }
            Console.WriteLine($"[文档] PDF 渲染：主屏 {primaryW}px → 显示 {primaryW}px / 位图 ≤{layoutW}px"
                + $"（{DocMemory.Name}档；静止缓存 1 页；翻页 {DocMemory.FlipMs:F0}ms）");
            DiagLog.PdfNote = DocMemory.Note;
            return specs.Count > 0;
        }
        catch (Exception ex)
        {
            error = "读取 PDF 页面尺寸失败：" + ex.Message;
            return false;
        }
    }

    /// <summary>
    /// 排好页、进文档页空间、读回批注。
    ///
    /// **页锚在固定画布位置**（2026-10-07 定）：横向 = 主屏中心、纵向 = 画布 y=0 起。
    /// 为什么必须固定：批注是按画布坐标存的，页一挪位置批注就对不上了 ✗——
    /// 而"关掉再打开、切走再回来"都要能对上（自动保存/读回的前提）。
    /// 相机：进空间时恢复"上次在这份文档里滚到哪"（没有就停在页顶 = y 0）。
    /// </summary>
    private void StartDocView(List<DocPages.Spec> specs, string title, string storeKey,
                             IReadOnlyList<string> sourcePaths = null)
    {
        if (FreezeOn) ExitFreeze();       // 进入文档自动解锁笔迹（定格仅桌面批注可用）
        // 新文档 = 100%：缩放是**这一份文档的临时视图状态**，不跨文档继承
        // （上一份放到 200%，打开下一份还是 200% 会让人以为"文件变大了"）。
        // 必须在 EnterDocPageSpace / ClampViewOffset 之前复位：夹取要按新缩放算。
        DocZoom = 1f;
        ViewScale = 1f;
        ViewOffsetX = 0f;

        DocView.Generator = DocRenderSpec;
        DocView.UseWorker = DocPageWorker;      // 后台渲染（产品默认开；见那行注释）
        DocView.OnResultReady = WakeForDocPage; // 后台渲完一页叫醒主循环（不叫就不上屏）

        // **文档的"纸"**（2026-10-09"两张纸"模型）：文档开着时自动铺一层白底
        //（Overlay.BoardBrush 里按 DocView.IsOpen 现判，不需要开关）——
        //   ① 页缝 / 页边有纸感（不再透出桌面）；② 页不满屏时四周也是纸。
        // ⚠ **和白板无关**：纸不是白板，改板色/关白板都动不了它；关文档它自己收。
        // ⚠ 但"白板"是**另一张纸、盖在文档上面**——打开文档先把白板收掉，
        //    不然新打开的文档会被盖在白板底下看不见（用户要的是"先看见文档"）。
        if (BoardOn) SetBoardFromUi(false); BarTempShown = false;

        // 新文档打开：重置热同步状态（PDF 记下当前磁盘快照；首次保存才惰性算页指纹）。
        ResetDocSyncForOpen(_pdfDoc != null ? DocPath : "", NowMs);

        // 先进页空间（切槽 + 相机就位），再排页——页的锚点是固定的，不依赖当时视口。
        DocStoreKey = storeKey;
        EnterDocPageSpace(storeKey);
        LoadBarPositions();               // 翻页条 / 缩放条位置：老师上次放哪儿还在哪儿

        float gap = 24f * DpiScale;                       // 页缝 = 24 逻辑像素（和白板页界线同语言）
        DocView.Open(specs, title, PrimaryScreenCenterX(), 0f, gap);
        DocView.SetViewScale(1f);

        // **同路径换文件 / 改版 / 跨分辨率**：PDF 走页指纹+页矩形对齐，真换成无关文件才归档。
        // 必须在 LoadDocInk / LoadDocResumePrompt 之前；旧阅读位置也不属于新文件。
        bool identityChanged = sourcePaths != null && sourcePaths.Count > 0
                            && ReconcilePdfOpen(storeKey, sourcePaths);
        if (identityChanged) DocResumeStore.Delete(storeKey);

        // 高清补丁：**只有 PDF**（图片页源像素就那么多，放大重渲只是白花内存）。
        // 它在后台按"可见区 + 256 设备像素"渲一块设备分辨率小图，底图永远 1×。
        DisposeDocPatch();
        EnsureDocPatch();
        if (DocOverview.Open)
        {
            DocOverview.ScrollY = 0f;
            DocOverview.LastFollowPage = -1;
            BindDocOverviewThumbs();
        }

        TryAutoAssociatePdfInk(storeKey, sourcePaths);
        LoadDocInk(storeKey);
        ClampViewOffset();
        LoadDocResumePrompt(storeKey);   // 只在跨会话、且位置不是"第 1 页页顶"时弹卡（不自动跳）
        // 进文档（PDF）模式：如果「时间」档还挂着（收起或展开、且没被 × 关过），按上次状态挂回来。
        // 每次打开文档都判断一次——不是只有第一次（用户 2026-11-16 定）。
        Timer.MaybeAutoShowOnDocEntry();
        _docSavedVersion = Doc.Version;
        SyncOverlayZOrder();
        SyncModeHotkeys();          // 进入文档：桌面导航键让路
        SetInkStatus($"文档：{title}（{DocView.Count} 页）"
                   + (DocEmbeddedRestoredCount > 0 ? $"，内嵌可回编 {DocEmbeddedRestoredCount} 笔" : "")
                   + (identityChanged ? "；同名文件已更换，旧笔记未加载"
                                      : DocSync.OpenNotice.Length > 0 ? "；" + DocSync.OpenNotice : ""));
        Console.WriteLine($"[文档] 已打开 {title}：{DocView.Count} 页（页图惰性生成）"
                        + (identityChanged ? "（源文件已更换，旧笔记归档未加载）"
                                           : DocSync.OpenNotice.Length > 0 ? "（" + DocSync.OpenNotice + "）" : ""));
    }

    /// <summary>
    /// 页往哪块屏上铺：**主屏的横向中心**。固定值（不是"光标所在屏"）——
    /// 锚点必须跨会话稳定，否则批注对不上（见 StartDocView 的说明）。
    /// </summary>
    private static float PrimaryScreenCenterX()
        => Native.GetSystemMetrics(0 /*SM_CXSCREEN*/) * 0.5f;

    /// <summary>页生成的分派：图片走 GDI+（解码+裁切+缩放），PDF 走 PDFium（渲染进缓冲）。
    /// **深色护眼**在这里统一收口：两条路产出的都是 BGRA 底图，反一次就够
    /// （后台线程渲完、直通模式当场渲，都经过这个方法）。</summary>
    private byte[] DocRenderSpec(DocPages.Spec spec)
    {
        byte[] buf = spec.Kind switch
        {
            0 => DocImageSource.RenderSpec(spec),
            1 => _pdfDoc?.RenderPage(spec.SourceIndex, spec.BitmapW, spec.BitmapH),
            _ => null,
        };
        if (DocDarkEye && buf != null) DocColorInvert.ApplyInPlace(buf);
        return buf;
    }

    /// <summary>
    /// 停掉高清补丁线程（并放掉补丁位图）。**必须在 `_pdfDoc.Dispose()` 之前调**：
    /// 补丁 worker 正拿着 <see cref="PdfiumDoc"/> 在 PDFium 里渲，反过来的话原生代码会踩到已释放的文档。
    /// </summary>
    private void DisposeDocPatch()
    {
        DocOverview.DisposeThumbs();
        DocPatch?.Dispose();
        DocPatch = null;
    }

    /// <summary>
    /// 建好高清补丁缓存（PDF 才有；图片文档 / 没有文档时什么都不做）。
    /// **两条路都走它**：新文档成功之后（<see cref="StartDocView"/>），
    /// 以及"新文档打不开、旧文档还开着"的失败回滚——
    /// 打开前先 <see cref="DisposeDocPatch"/> 停掉了旧 worker，失败时不补回来，
    /// 还开着的旧文档就再也没有高清补丁了（一次失败的打开不该让当前文档降级）。
    /// </summary>
    private void EnsureDocPatch()
    {
        if (_pdfDoc == null || DocPatch != null) return;
        DocPatch = new DocPatchCache(_pdfDoc,
            i => DocView.At(i)?.Rect,
            () => DocView.Count,
            WakeForDocPage);
        DocPatch.SetScale(ViewScale);
        DocPatch.SetInvert(DocDarkEye);     // 深色护眼：补丁块也要反（顺序在 SetScale 之后无所谓，代次都会 +1）
    }

    /// <summary>
    /// 关掉文档：**先存批注**（自动保存开着才写）→ 释放页位图 / 解码缓存 / PDF 文档
    /// （"用完释放"，10-03 文档 7.4）→ 切回桌面页空间（相机回到老师原来的位置）。
    /// </summary>
    /// <param name="enterPassThrough">
    /// 用户主动关文档时 = true（沿用 2026-11-23 的“关文档回鼠标穿透”）。
    /// **换文档时传 false**：旧文档关掉、新文档马上铺上来，中间不能把讲台丢进穿透态
    /// （否则页位图整层放掉，看起来像“打开没反应”）。
    /// </param>
    internal void CloseDocument(bool enterPassThrough = true)
    {
        if (!DocView.IsOpen && _pdfDoc == null) return;
        var swClose = Stopwatch.StartNew();
        void T(string what)
        {
            long ms = swClose.ElapsedMilliseconds;
            Console.WriteLine($"[关文档] {what,-28} {ms,5} ms");
            // 卡顿现场：老师的机器没有控制台，导出日志时这条能告诉我们是哪一段等了。
            DiagLog.LogOnly($"[关文档] {what} {ms}ms");
        }
        // 关文档 = 换目标：在途的"打开墨迹"不许迟到地把白板换掉（同 OpenDocuments）。
        CancelInkOpen();
        T("CancelInkOpen");
        // 退出文档也先提交文本框：关掉页图/切回桌面后，编辑宿主不能还挂着。
        if (_textBoxEditing) EndTextBoxEditFromUi(true);
        // 手掌是"文档模式"的一部分：关文档就关掉（退出文档 = 回到桌面 + 那格恢复成穿透箭头）。
        ExitDocPan("关文档");
        PptZoomMenuOpen = false;            // 缩放浮层同理：文档都没了，别留一个孤儿浮层吃点击
        CloseDocZoomBarUi();                // 缩放条的按下 / 拖动状态一起收（无孤儿状态）
        T("EndEdit/ExitDocPan");
        string title = DocView.Title;

        // 白板是独立槽：关文档前先退出白板，回到文档页，避免出现
        // “BoardOn 还是 true、但 Doc.PageKey 已经不是 BoardPageKey”的混合状态。
        if (BoardOn) SetBoardFromUi(false); BarTempShown = false;

        SaveDocInk();                       // 关闭时兜底存一次（节流之外的那一下）
        T("SaveDocInk");
        SaveDocResumeOnClose();             // 阅读位置也兜底存一次（卡片还开着时保留旧位置）
        T("SaveDocResume");
        DismissDocResume("关文档");         // 卡不能跟到桌面上去
        CloseDocOverview(releaseThumbs: true);
        ClearBoardFreeze();                 // 文档都关了，白板下面没有页可冻结
        T("ClearBoardFreeze");

        DocView.Close();
        T("DocView.Close");
        DocImageSource.TrimCache();
        T("TrimCache");
        DisposeDocPatch();                  // 补丁线程先停，PDF 文档随后才安全释放
        T("DisposeDocPatch");
        _pdfDoc?.Dispose();
        T("pdfDoc.Dispose");
        _pdfDoc = null;
        _pdfNoteDoc?.Dispose();
        _pdfNoteDoc = null;
        T("pdfNoteDoc.Dispose");
        if (!string.IsNullOrEmpty(_pdfBaseTempPath))
        {
            try { File.Delete(_pdfBaseTempPath); } catch { /* 临时底页删除失败不影响关文档 */ }
            _pdfBaseTempPath = null;
        }
        PdfRenderIsCleanBase = false;
        DocPath = "";
        DocSync.PromptKind = DocSyncPromptKind.None;
        DocSync.PendingLoadStrokes = null;
        DocSync.CurrentPageFps = null;
        DocSync.WatchedPath = "";
        DiagLog.PdfNote = "";

        // 缩放在文档关闭时复位（相机先回 100%，再回桌面槽——桌面槽的偏移是
        // 按 1:1 记的，带着 200% 的 ViewOffsetY 回去会落到别的屏上）。
        ViewScale = 1f;
        DocZoom = 1f;
        ViewOffsetX = 0f;
        DocView.SetViewScale(1f);

        LeaveDocPageSpace();                // 回桌面（含相机位置恢复）
        T("LeaveDocPageSpace");

        // 关文档时课堂窗（计时 / 点名）还开着 → 补回普通穿透路径（2026-11-16）；关文档即回桌面穿透
        // （2026-11-23）——不留"白板关、穿透也关"那块点不到下层的透明全屏窗。顺序要在下面那句之前：
        // 换文档（enterPassThrough=false）时不做：新文档会马上铺上来，不能中间穿一下。
        if (enterPassThrough)
        {
            if ((Timer.CardOpen || Roll.CardOpen) && !PassThrough) Classroom.WantPassThrough(true);
            if (!PassThrough) SetPassThrough(true);
            // 真关文档（不是换文档）= 退出重模式：1.5s 后延迟归还内存。
            RequestPostModeMemoryReclaim("关文档");
        }

        // **纸随文档一起收**：文档的"纸"是按 DocView.IsOpen 现判的，关文档自然就收了。
        // 白板是**另一张纸**：文档的开关不动它——打开时替你把它收过一次（好让你看见文档），
        // 这里不回补（想要白板再点一下那一格就行）。
        DocStoreKey = "";
        SyncOverlayZOrder();
        SyncModeHotkeys();          // 离开文档：回桌面批注则恢复桌面导航键
        T("Done");

        SetInkStatus($"已关闭文档：{title}");
        Console.WriteLine($"[文档] 已关闭：{title}（批注已存；页位图 / 解码缓存 / PDF 文档都已释放）");
    }
}
