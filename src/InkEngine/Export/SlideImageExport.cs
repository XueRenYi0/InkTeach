// [职责] PPT 与文档（PDF/图片）导出为图片：提供「合并板书墨迹 / 合并全部历史场次」选项对话框与底图+墨迹合成落盘。
// [测试] --unittest SlideImageExport_

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using InkLocalization;

namespace InkEngine;

/// <summary>
/// 「导出带板书图片」选项对话框（原生模态框，零第三方依赖，NativeAOT 安全）：
/// 让用户明确选择是否合并板书墨迹、是否合并全部历史场次，以及单页/全部页范围。
/// </summary>
internal static class ImageExportOptionsDialog
{
    public sealed class Result
    {
        public bool IncludeInk = true;
        public bool MergeHistory = true;
        public bool AllPages;
    }

    private sealed class Context
    {
        public string Title;
        public bool DefaultIncludeInk;
        public bool DefaultMergeHistory;
        public bool AllowAllPages;
        public int CurrentPage;
        public int TotalPages;
        public Result Value;
    }

    public static Result Show(
        IntPtr owner, string title,
        bool defaultIncludeInk, bool defaultMergeHistory,
        bool allowAllPages, int currentPage, int totalPages)
    {
        var ctx = new Context
        {
            Title = string.IsNullOrWhiteSpace(title) ? "导出带板书图片" : title,
            DefaultIncludeInk = defaultIncludeInk,
            DefaultMergeHistory = defaultMergeHistory,
            AllowAllPages = allowAllPages && totalPages > 1,
            CurrentPage = Math.Max(1, currentPage),
            TotalPages = Math.Max(1, totalPages),
        };
        var handle = GCHandle.Alloc(ctx);
        IntPtr template = IntPtr.Zero;
        try
        {
            template = BuildTemplate(ctx.Title);
            DialogProc proc = DialogProcImpl;
            IntPtr ret = DialogBoxIndirectParamW(
                GetModuleHandleW(null), template, owner, proc, GCHandle.ToIntPtr(handle));
            GC.KeepAlive(proc);
            return ret == (IntPtr)1 ? ctx.Value : null;
        }
        finally
        {
            if (template != IntPtr.Zero) Marshal.FreeHGlobal(template);
            handle.Free();
        }
    }

    private const uint WS_POPUP = 0x80000000, WS_CAPTION = 0x00C00000, WS_SYSMENU = 0x00080000;
    private const uint WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_TABSTOP = 0x00010000;
    private const uint DS_MODALFRAME = 0x00000080, DS_SETFONT = 0x00000040;
    private const uint SS_LEFT = 0x00000000, BS_AUTORADIOBUTTON = 0x00000009, BS_AUTOCHECKBOX = 0x00000003;
    private const uint BS_DEFPUSHBUTTON = 0x00000001, BS_PUSHBUTTON = 0x00000000;

    private const int IdIncludeInk = 101, IdMergeHistory = 102, IdCurPage = 103, IdAllPages = 104;
    private const int IdOk = 1, IdCancel = 2;

    private static IntPtr BuildTemplate(string title)
    {
        var ms = new MemoryStream(512);
        var w = new BinaryWriter(ms, Encoding.Unicode, leaveOpen: true);

        w.Write(WS_POPUP | WS_CAPTION | WS_SYSMENU | DS_MODALFRAME | DS_SETFONT);
        w.Write(0u);
        w.Write((ushort)7);
        w.Write((short)10); w.Write((short)10); w.Write((short)236); w.Write((short)112);
        w.Write((ushort)0);
        w.Write((ushort)0);
        WriteSz(w, Loc.Tr(title));
        w.Write((ushort)9);
        WriteSz(w, "Microsoft YaHei UI");
        Align4(ms);

        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX, 0, 12, 12, 212, 11, IdIncludeInk,
             Loc.Tr("合并板书墨迹到导出的图片中"), 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX, 0, 24, 27, 200, 11, IdMergeHistory,
             Loc.Tr("合并全部历史场次板书（含以往保存记录）"), 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTORADIOBUTTON, 0, 12, 46, 210, 11, IdCurPage,
             Loc.Tr("仅导出当前页"), 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTORADIOBUTTON, 0, 12, 60, 210, 11, IdAllPages,
             Loc.Tr("导出全部页（逐页保存到目标文件夹）"), 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | SS_LEFT, 0, 12, 75, 212, 10, 200,
             Loc.Tr("不会修改原文件，导出为独立图片文件。"), 0xFFFF, 0x0082);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON, 0, 120, 90, 48, 14, IdOk,
             Loc.Tr("导出"), 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0, 174, 90, 48, 14, IdCancel,
             Loc.Tr("取消"), 0xFFFF, 0x0080);

        byte[] bytes = ms.ToArray();
        IntPtr p = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, p, bytes.Length);
        return p;
    }

    private static void Item(Stream ms, BinaryWriter w, uint style, uint exStyle,
                             short x, short y, short cx, short cy, int id, string text,
                             ushort classHi, ushort classLo)
    {
        w.Write(style); w.Write(exStyle);
        w.Write(x); w.Write(y); w.Write(cx); w.Write(cy);
        w.Write((ushort)id); w.Write(classHi); w.Write(classLo);
        WriteSz(w, text);
        w.Write((ushort)0);
        Align4(ms);
    }

    private static void WriteSz(BinaryWriter w, string s)
    {
        w.Write(Encoding.Unicode.GetBytes(s ?? ""));
        w.Write((ushort)0);
    }

    private static void Align4(Stream s) { while ((s.Position & 3) != 0) s.WriteByte(0); }

    private delegate IntPtr DialogProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    private const uint WM_INITDIALOG = 0x0110, WM_COMMAND = 0x0111, WM_CLOSE = 0x0010;
    private const int GWLP_USERDATA = -21;

    private static IntPtr DialogProcImpl(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_INITDIALOG:
            {
                SetWindowLongPtrW(hwnd, GWLP_USERDATA, lParam);
                var ctx = GCHandle.FromIntPtr(lParam).Target as Context;
                if (ctx == null) { EndDialog(hwnd, 0); return (IntPtr)1; }
                CheckDlgButton(hwnd, IdIncludeInk, ctx.DefaultIncludeInk ? 1u : 0u);
                CheckDlgButton(hwnd, IdMergeHistory, ctx.DefaultMergeHistory ? 1u : 0u);
                EnableWindow(GetDlgItem(hwnd, IdMergeHistory), ctx.DefaultIncludeInk);
                SetDlgItemTextW(hwnd, IdCurPage, Loc.T("仅导出当前页（第 {0} 页）", ctx.CurrentPage));
                SetDlgItemTextW(hwnd, IdAllPages, Loc.T("导出全部页（共 {0} 页，保存到目标文件夹）", ctx.TotalPages));
                CheckRadioButton(hwnd, IdCurPage, IdAllPages, IdCurPage);
                EnableWindow(GetDlgItem(hwnd, IdAllPages), ctx.AllowAllPages);
                return (IntPtr)1;
            }
            case WM_COMMAND:
            {
                int id = (int)(wParam.ToInt64() & 0xFFFF);
                if (id == IdIncludeInk)
                {
                    bool on = IsDlgButtonChecked(hwnd, IdIncludeInk) != 0;
                    EnableWindow(GetDlgItem(hwnd, IdMergeHistory), on);
                    return (IntPtr)1;
                }
                if (id == IdCurPage || id == IdAllPages)
                {
                    CheckRadioButton(hwnd, IdCurPage, IdAllPages, id);
                    return (IntPtr)1;
                }
                if (id == IdOk)
                {
                    var ctx = GCHandle.FromIntPtr(GetWindowLongPtrW(hwnd, GWLP_USERDATA)).Target as Context;
                    if (ctx == null) { EndDialog(hwnd, 0); return (IntPtr)1; }
                    bool inc = IsDlgButtonChecked(hwnd, IdIncludeInk) != 0;
                    ctx.Value = new Result
                    {
                        IncludeInk = inc,
                        MergeHistory = inc && IsDlgButtonChecked(hwnd, IdMergeHistory) != 0,
                        AllPages = ctx.AllowAllPages && IsDlgButtonChecked(hwnd, IdAllPages) != 0,
                    };
                    EndDialog(hwnd, 1);
                    return (IntPtr)1;
                }
                if (id == IdCancel) { EndDialog(hwnd, 0); return (IntPtr)1; }
                return IntPtr.Zero;
            }
            case WM_CLOSE:
                EndDialog(hwnd, 0);
                return (IntPtr)1;
        }
        return IntPtr.Zero;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr DialogBoxIndirectParamW(IntPtr hInst, IntPtr tpl, IntPtr owner, DialogProc proc, IntPtr param);
    [DllImport("user32.dll")] private static extern bool EndDialog(IntPtr hwnd, IntPtr result);
    [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr hwnd, int id);
    [DllImport("user32.dll")] private static extern bool EnableWindow(IntPtr hwnd, bool enable);
    [DllImport("user32.dll")] private static extern bool CheckRadioButton(IntPtr hwnd, int first, int last, int check);
    [DllImport("user32.dll")] private static extern bool CheckDlgButton(IntPtr hwnd, int id, uint check);
    [DllImport("user32.dll")] private static extern uint IsDlgButtonChecked(IntPtr hwnd, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetDlgItemTextW(IntPtr hwnd, int id, string text);
    [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtrW(IntPtr hwnd, int idx);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtrW(IntPtr hwnd, int idx, IntPtr val);
}

public partial class InkEngine
{
    /// <summary>生成 PPT 导出图片默认文件名。</summary>
    internal static string SuggestedPptImageName(string sourcePath, int slideNumber, bool includeInk, string ext)
    {
        string stem = string.IsNullOrWhiteSpace(sourcePath)
            ? "演示文稿" : Path.GetFileNameWithoutExtension(sourcePath);
        if (string.IsNullOrWhiteSpace(stem)) stem = "演示文稿";
        foreach (char bad in Path.GetInvalidFileNameChars()) stem = stem.Replace(bad, '_');
        foreach (char bad in "<>:\"/\\|?*") stem = stem.Replace(bad, '_');
        string suffix = includeInk ? "-InkTeach 板书" : "";
        return $"{stem}-第{Math.Max(1, slideNumber)}页{suffix}{ext}";
    }

    /// <summary>生成文档导出图片默认文件名。</summary>
    internal static string SuggestedDocImageName(string docTitle, int pageNumber, bool includeInk, string ext)
    {
        string stem = string.IsNullOrWhiteSpace(docTitle)
            ? "文档" : Path.GetFileNameWithoutExtension(docTitle);
        if (string.IsNullOrWhiteSpace(stem)) stem = "文档";
        foreach (char bad in Path.GetInvalidFileNameChars()) stem = stem.Replace(bad, '_');
        foreach (char bad in "<>:\"/\\|?*") stem = stem.Replace(bad, '_');
        string suffix = includeInk ? "-InkTeach 批注" : "";
        return $"{stem}-第{Math.Max(1, pageNumber)}页{suffix}{ext}";
    }

    /// <summary>PPT 菜单「另存为带板书图片」：可选是否合并板书与全部历史场次，抓当前放映页并合成墨迹输出。</summary>
    internal void ExportPptImageFromUi()
    {
        if (!PptMode) { ShowToast("当前未在 PPT 放映中", 3500); return; }
        if (!ExportDialogEnabled) { SetInkStatus("自检模式不弹对话框"); return; }
        if (_windows.Count == 0) { ShowToast("没有可用窗口，无法导出图片", 3500); return; }

        int curSlide = Math.Max(1, BarPageNow);
        int totalSlides = Math.Max(curSlide, PptTotal);
        bool defaultMergeHistory = NotesAutoSaveOn || _pptState.Sessions.Count > 0;

        ImageExportOptionsDialog.Result opts;
        string path;
        int chosen = 3; // PNG 白底/不透明
        BorrowFocusForDialog();
        ExportDialogOpen = true;
        try
        {
            opts = ImageExportOptionsDialog.Show(
                OwnerHwnd(), "另存为带板书图片",
                defaultIncludeInk: true, defaultMergeHistory: defaultMergeHistory,
                allowAllPages: false, currentPage: curSlide, totalPages: totalSlides);
            if (opts == null) return;

            string initDir = string.IsNullOrWhiteSpace(_pptState.FullName)
                ? GetUiPref("inkDir") : Path.GetDirectoryName(_pptState.FullName);
            string suggested = SuggestedPptImageName(_pptState.FullName, curSlide, opts.IncludeInk, ".png");
            path = ExportFileDialog.AskForImage(
                OwnerHwnd(), suggested, chosen, Loc.Tr("另存为带板书图片"), out int picked, initDir);
            if (picked >= 1) chosen = picked;
        }
        catch (Exception ex)
        {
            ShowToast("打开图片导出对话框失败：" + ex.Message, 4500);
            return;
        }
        finally
        {
            ExportDialogOpen = false;
            ReturnFocusAfterDialog();
        }
        if (string.IsNullOrWhiteSpace(path)) return;

        var (ox, oy, w, h) = ResolvePptExportScreenRect();
        int px = (int)Math.Round(ox), py = (int)Math.Round(oy);
        int pw = Math.Max(1, (int)Math.Round(w)), ph = Math.Max(1, (int)Math.Round(h));

        byte[] baseBgra;
        using (ScreenCapture.HiddenOverlay(OverlayHandles()))
            baseBgra = ScreenCapture.Grab(px, py, pw, ph);
        if (baseBgra == null)
        {
            ShowToast("抓取当前 PPT 画面失败，未能保存图片", 4500);
            return;
        }

        byte[] finalBgra = baseBgra;
        int inkCount = 0;
        if (opts.IncludeInk)
        {
            var strokes = CollectCurrentPptSlideStrokes(opts.MergeHistory);
            inkCount = strokes.Count;
            if (strokes.Count > 0)
            {
                var rect = new RectF { MinX = px, MinY = py, MaxX = px + pw, MaxY = py + ph };
                var inkBgra = _windows[0].RenderStrokesToBgra(strokes, rect, pw, ph);
                if (inkBgra != null)
                    finalBgra = ExportImages.AlphaOverBgra(baseBgra, inkBgra, pw, ph) ?? baseBgra;
            }
        }

        if (!WriteExport(finalBgra, pw, ph, path, chosen))
        {
            ShowToast("保存带板书图片失败，请检查目标路径权限", 5000);
            return;
        }
        string msg = opts.IncludeInk
            ? $"已保存带板书图片：{Path.GetFileName(path)}（{inkCount} 笔）"
            : $"已保存 PPT 图片（不含板书）：{Path.GetFileName(path)}";
        ShowToast(msg, 4500);
        SetInkStatus(msg);
    }

    private List<Stroke> CollectCurrentPptSlideStrokes(bool mergeHistory)
    {
        int key = Doc.PageKey;
        var live = Doc.StrokesOf(key) ?? new List<Stroke>();
        if (!mergeHistory || !PptKeyOnDisk) return new List<Stroke>(live);

        var livePages = new Dictionary<int, List<Stroke>> { [key] = new List<Stroke>(live) };
        var merged = PptInkExport.CollectAllHistoricalStrokes(_pptKey, livePages, _pptState.SlideMap);
        return merged.Pages.TryGetValue(key, out var all) ? all : new List<Stroke>(live);
    }

    /// <summary>文档（PDF / 图片）菜单「导出带板书图片」：可选是否合并板书、合并历史场次与导出范围。</summary>
    internal void ExportDocImageFromUi()
    {
        if (!DocView.IsOpen || DocView.Count <= 0) { ShowToast("当前没有打开的文档", 3500); return; }
        if (!ExportDialogEnabled) { SetInkStatus("自检模式不弹对话框"); return; }
        if (_windows.Count == 0) { ShowToast("没有可用窗口，无法导出图片", 3500); return; }
        if (DocDarkEye)
        {
            ShowToast("导出前请先关闭「深色护眼」（否则浅色墨迹在白纸上会看不见）", 4200);
            return;
        }

        int curPage = Math.Clamp(BarPageNow, 1, DocView.Count);
        bool defaultMergeHistory = NotesAutoSaveOn || DocHistoryCount > 0;
        ImageExportOptionsDialog.Result opts;
        string path;
        int chosen = 3;
        BorrowFocusForDialog();
        ExportDialogOpen = true;
        try
        {
            opts = ImageExportOptionsDialog.Show(
                OwnerHwnd(), "导出带板书图片",
                defaultIncludeInk: true, defaultMergeHistory: defaultMergeHistory,
                allowAllPages: DocView.Count > 1, currentPage: curPage, totalPages: DocView.Count);
            if (opts == null) return;

            var (dir, _) = ResolveAnnotatedPdfSaveTarget(DocPath, DocView.Title, GetUiPref("pdfExportDir"));
            string suggested = SuggestedDocImageName(DocView.Title, curPage, opts.IncludeInk, ".png");
            path = ExportFileDialog.AskForImage(
                OwnerHwnd(), suggested, chosen, Loc.Tr("导出带板书图片"), out int picked, dir);
            if (picked >= 1) chosen = picked;
        }
        catch (Exception ex)
        {
            ShowToast("打开图片导出对话框失败：" + ex.Message, 4500);
            return;
        }
        finally
        {
            ExportDialogOpen = false;
            ReturnFocusAfterDialog();
        }
        if (string.IsNullOrWhiteSpace(path)) return;

        var strokes = opts.IncludeInk
            ? (opts.MergeHistory && DocStoreKey.Length > 0
                ? DocSessionStore.CollectAllHistoricalStrokes(DocStoreKey, Doc.StrokesOf(CurrentDocSlot), out _)
                : new List<Stroke>(Doc.StrokesOf(CurrentDocSlot) ?? new List<Stroke>()))
            : new List<Stroke>();

        int fromPage = opts.AllPages ? 1 : curPage;
        int toPage = opts.AllPages ? DocView.Count : curPage;
        string outDir = Path.GetDirectoryName(path) ?? "";
        string baseStem = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        if (string.IsNullOrEmpty(ext)) ext = ".png";

        int okCount = 0;
        for (int p = fromPage; p <= toPage; p++)
        {
            string outPath = opts.AllPages
                ? Path.Combine(outDir, $"{baseStem}-P{p:D3}{ext}")
                : path;
            if (RenderAndWriteDocPageImage(p - 1, strokes, opts.IncludeInk, outPath, chosen))
                okCount++;
        }

        if (okCount <= 0)
        {
            ShowToast("导出文档图片失败，请检查目标目录权限", 5000);
            return;
        }
        string done = opts.AllPages
            ? $"已导出 {okCount} 页带板书图片至 {outDir}"
            : $"已导出文档图片：{Path.GetFileName(path)}";
        ShowToast(done, 4500);
        SetInkStatus(done);
    }

    private bool RenderAndWriteDocPageImage(
        int pageIndex, List<Stroke> allStrokes, bool includeInk, string outPath, int filterIndex)
    {
        var page = DocView.At(pageIndex);
        if (page?.Spec == null) return false;
        var spec = page.Spec;
        int w = Math.Max(1, spec.OutW), h = Math.Max(1, spec.OutH);
        byte[] baseBgra = spec.Kind == 1
            ? _pdfDoc?.RenderPage(spec.SourceIndex, w, h)
            : DocImageSource.RenderSpec(spec);
        if (baseBgra == null) return false;

        byte[] finalBgra = baseBgra;
        if (includeInk && allStrokes.Count > 0)
        {
            var box = page.Rect;
            var pageStrokes = new List<Stroke>();
            foreach (var s in allStrokes)
                if (s != null && s.PaddedBounds.Intersects(box)) pageStrokes.Add(s);
            if (pageStrokes.Count > 0)
            {
                var inkBgra = _windows[0].RenderStrokesToBgra(pageStrokes, box, w, h);
                if (inkBgra != null)
                    finalBgra = ExportImages.AlphaOverBgra(baseBgra, inkBgra, w, h) ?? baseBgra;
            }
        }
        return WriteExport(finalBgra, w, h, outPath, filterIndex);
    }
}
