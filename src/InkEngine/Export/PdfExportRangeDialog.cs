// [职责] 「导出批注 PDF」的范围/清晰度小对话框（原生模态框，不占主界面图标位）。
// [测试] --pdftest（无 UI 分支）；人工：文档菜单 → 导出批注 PDF

using System.Runtime.InteropServices;
using System.Text;

namespace InkEngine;

/// <summary>
/// 导出范围对话框。**为什么用原生模态框而不是自绘浮层**：
/// 这个选择只在导出时出现一次，需要键盘输入“起始页/结束页”；自绘浮层还要再写一套
/// 输入法/焦点/光标逻辑，而系统对话框已经有。界面入口仍只在文档菜单里，形态不变。
/// </summary>
internal static class PdfExportRangeDialog
{
    internal enum Scope { All, Current, Custom }

    internal sealed class Result
    {
        public Scope Scope;
        public int From;          // 1 起，含
        public int To;            // 1 起，含
        public int Dpi;           // 200 / 300
        public bool Flatten;      // true = 图片模式（压平、只读）
        public bool IncludeInk = true;
        public bool MergeHistory = true;
    }

    private sealed class Context
    {
        public int Total;
        public int Current;
        public bool DefaultMergeHistory = true;
        public Result Value;
    }

    /// <summary>自检用：创建后立刻发“取消”，验证模板/控件能正常建起来。</summary>
    internal static bool AutoCancelForTest;

    /// <summary>自检用：创建后勾上“图片模式”并直接确认，验证 Flatten 能从控件读回。</summary>
    internal static bool AutoConfirmFlattenForTest;

    /// <summary>自检用：WM_INITDIALOG 是否真的走到（= 模板没有在创建阶段失败）。</summary>
    internal static bool LastOpenedForTest;

    public static bool Ask(IntPtr owner, int total, int current, out Result result, bool defaultMergeHistory = true)
    {
        result = null;
        LastOpenedForTest = false;
        if (total <= 0) return false;
        current = Math.Clamp(current, 1, total);

        var ctx = new Context { Total = total, Current = current, DefaultMergeHistory = defaultMergeHistory };
        var handle = GCHandle.Alloc(ctx);
        IntPtr template = IntPtr.Zero;
        try
        {
            template = BuildTemplate();
            var proc = new DialogProc(DialogProcImpl);
            IntPtr fn = Marshal.GetFunctionPointerForDelegate(proc);
            IntPtr h = DialogBoxIndirectParamW(GetModuleHandleW(null), template, owner, fn,
                                               GCHandle.ToIntPtr(handle));
            GC.KeepAlive(proc);
            if (h == IntPtr.Zero) return false;   // -1 / 0 都当取消
            result = ctx.Value;
            return result != null;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PDF 导出] 范围对话框失败：" + ex.Message);
            return false;
        }
        finally
        {
            if (template != IntPtr.Zero) Marshal.FreeHGlobal(template);
            handle.Free();
        }
    }

    // ======================================================================
    //  DLGTEMPLATE：手写一段字节（菜单/类名/标题/字体 + 每个控件）
    // ======================================================================

    private const uint WS_POPUP = 0x80000000;
    private const uint WS_CAPTION = 0x00C00000;
    private const uint WS_SYSMENU = 0x00080000;
    private const uint WS_CHILD = 0x40000000;
    private const uint WS_VISIBLE = 0x10000000;
    private const uint WS_BORDER = 0x00800000;
    private const uint WS_TABSTOP = 0x00010000;
    private const uint DS_MODALFRAME = 0x00000080;
    private const uint DS_SETFONT = 0x00000040;

    private const uint SS_LEFT = 0x00000000;
    private const uint BS_AUTORADIOBUTTON = 0x00000009;
    private const uint BS_AUTOCHECKBOX = 0x00000003;
    private const uint BS_DEFPUSHBUTTON = 0x00000001;
    private const uint BS_PUSHBUTTON = 0x00000000;
    private const uint ES_NUMBER = 0x00002000;

    private const int IdAll = 100, IdCurrent = 101, IdCustom = 102;
    private const int IdFrom = 103, IdTo = 104, IdDpi = 105, IdFlatten = 106;
    private const int IdIncludeInk = 107, IdMergeHistory = 108;
    private const int IdOk = 1, IdCancel = 2;

    private static IntPtr BuildTemplate()
    {
        var ms = new MemoryStream(640);
        var w = new BinaryWriter(ms, Encoding.Unicode, leaveOpen: true);

        // DLGTEMPLATE
        w.Write(WS_POPUP | WS_CAPTION | WS_SYSMENU | DS_MODALFRAME | DS_SETFONT);
        w.Write(0u);                 // exStyle
        w.Write((ushort)15);         // cdit
        w.Write((short)10); w.Write((short)10); w.Write((short)250); w.Write((short)176);
        w.Write((ushort)0);          // menu = none
        w.Write((ushort)0);          // class = default
        WriteSz(w, "导出批注 PDF");

        // DS_SETFONT
        w.Write((ushort)9);          // point size
        WriteSz(w, "Microsoft YaHei UI");

        Align4(ms);

        Item(ms, w, WS_CHILD | WS_VISIBLE | SS_LEFT, 0, 10, 8, 225, 10, 200,
             "选择导出范围", 0xFFFF, 0x0082);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTORADIOBUTTON, 0, 10, 22, 220, 10, IdAll,
             "全部页", 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTORADIOBUTTON, 0, 10, 34, 220, 10, IdCurrent,
             "当前页", 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTORADIOBUTTON, 0, 10, 46, 60, 10, IdCustom,
             "自定义范围", 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_BORDER | WS_TABSTOP | ES_NUMBER, 0, 78, 45, 32, 12, IdFrom,
             "", 0xFFFF, 0x0081);
        Item(ms, w, WS_CHILD | WS_VISIBLE | SS_LEFT, 0, 113, 47, 8, 8, 201, "—", 0xFFFF, 0x0082);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_BORDER | WS_TABSTOP | ES_NUMBER, 0, 122, 45, 32, 12, IdTo,
             "", 0xFFFF, 0x0081);
        Item(ms, w, WS_CHILD | WS_VISIBLE | SS_LEFT, 0, 157, 47, 12, 8, 202, "页", 0xFFFF, 0x0082);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX, 0, 10, 64, 220, 10, IdDpi,
             "打印级 300 DPI（更清晰，文件更大；默认 200 DPI）", 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX, 0, 10, 78, 220, 10, IdFlatten,
             "图片模式（压平、只读：任何软件显示一致，不能回编）", 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX, 0, 10, 92, 220, 10, IdIncludeInk,
             "合并板书墨迹到导出的 PDF 中", 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX, 0, 22, 106, 208, 10, IdMergeHistory,
             "合并全部历史场次板书（含以往自动保存记录）", 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | SS_LEFT, 0, 10, 121, 230, 22, 203,
             "默认保留矢量文字，回编可继续编辑；图片模式每页压成图片，适合打印/发给学生。", 0xFFFF, 0x0082);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON, 0, 130, 150, 48, 14, IdOk,
             "导出", 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0, 184, 150, 48, 14, IdCancel,
             "取消", 0xFFFF, 0x0080);

        return CopyToNative(ms.ToArray());
    }

    private static void Item(Stream ms, BinaryWriter w, uint style, uint exStyle,
                             short x, short y, short cx, short cy, int id, string text,
                             ushort classHi, ushort classLo)
    {
        w.Write(style);
        w.Write(exStyle);
        w.Write(x); w.Write(y); w.Write(cx); w.Write(cy);
        w.Write((ushort)id);
        w.Write(classHi); w.Write(classLo);
        WriteSz(w, text);
        w.Write((ushort)0);       // 无创建数据
        Align4(ms);
    }

    private static void WriteSz(BinaryWriter w, string s)
    {
        w.Write(Encoding.Unicode.GetBytes(s ?? ""));
        w.Write((ushort)0);
    }

    private static void Align4(Stream s)
    {
        while ((s.Position & 3) != 0) s.WriteByte(0);
    }

    private static IntPtr CopyToNative(byte[] bytes)
    {
        IntPtr p = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, p, bytes.Length);
        return p;
    }

    // ======================================================================
    //  对话框过程
    // ======================================================================

    private delegate IntPtr DialogProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    private const uint WM_INITDIALOG = 0x0110;
    private const uint WM_COMMAND = 0x0111;
    private const uint WM_CLOSE = 0x0010;
    private const int GWLP_USERDATA = -21;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;
    private static readonly IntPtr HwndTop = IntPtr.Zero;

    private static IntPtr DialogProcImpl(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_INITDIALOG:
            {
                IntPtr gch = lParam;
                SetWindowLongPtrW(hwnd, GWLP_USERDATA, gch);
                var ctx = GCHandle.FromIntPtr(gch).Target as Context;
                if (ctx == null) { EndDialog(hwnd, 0); return (IntPtr)1; }

                SetDlgItemTextW(hwnd, 200, $"选择导出范围（本页共 {ctx.Total} 页）");
                SetDlgItemTextW(hwnd, IdCurrent, $"当前页（第 {ctx.Current} 页）");
                SetDlgItemInt(hwnd, IdFrom, (uint)1, false);
                SetDlgItemInt(hwnd, IdTo, (uint)ctx.Total, false);
                CheckRadioButton(hwnd, IdAll, IdCustom, IdAll);
                EnableWindow(GetDlgItem(hwnd, IdFrom), false);
                EnableWindow(GetDlgItem(hwnd, IdTo), false);
                CheckDlgButton(hwnd, IdIncludeInk, 1);
                CheckDlgButton(hwnd, IdMergeHistory, ctx.DefaultMergeHistory ? 1u : 0u);
                CenterOnOwner(hwnd);
                LastOpenedForTest = true;
                if (AutoCancelForTest)
                    PostMessageW(hwnd, WM_COMMAND, (IntPtr)IdCancel, IntPtr.Zero);
                else if (AutoConfirmFlattenForTest)
                {
                    CheckDlgButton(hwnd, IdFlatten, 1);
                    PostMessageW(hwnd, WM_COMMAND, (IntPtr)IdOk, IntPtr.Zero);
                }
                return (IntPtr)1;
            }
            case WM_COMMAND:
            {
                int id = (int)(wParam.ToInt64() & 0xFFFF);
                if (id == IdAll || id == IdCurrent || id == IdCustom)
                {
                    CheckRadioButton(hwnd, IdAll, IdCustom, id);
                    bool custom = id == IdCustom;
                    EnableWindow(GetDlgItem(hwnd, IdFrom), custom);
                    EnableWindow(GetDlgItem(hwnd, IdTo), custom);
                    if (custom) SetFocus(GetDlgItem(hwnd, IdFrom));
                    return (IntPtr)1;
                }
                if (id == IdIncludeInk)
                {
                    bool on = IsDlgButtonChecked(hwnd, IdIncludeInk) != 0;
                    EnableWindow(GetDlgItem(hwnd, IdMergeHistory), on);
                    return (IntPtr)1;
                }
                if (id == IdOk)
                {
                    if (!ReadResult(hwnd, out int from, out int to, out int dpi, out bool flatten))
                        return (IntPtr)1;
                    var ctx = GetContext(hwnd);
                    if (ctx == null) { EndDialog(hwnd, 0); return (IntPtr)1; }
                    bool inc = IsDlgButtonChecked(hwnd, IdIncludeInk) != 0;
                    ctx.Value = new Result
                    {
                        Scope = IsDlgButtonChecked(hwnd, IdCustom) != 0 ? Scope.Custom
                              : IsDlgButtonChecked(hwnd, IdCurrent) != 0 ? Scope.Current : Scope.All,
                        From = from, To = to, Dpi = dpi, Flatten = flatten,
                        IncludeInk = inc,
                        MergeHistory = inc && IsDlgButtonChecked(hwnd, IdMergeHistory) != 0,
                    };
                    EndDialog(hwnd, 1);
                    return (IntPtr)1;
                }
                if (id == IdCancel)
                {
                    EndDialog(hwnd, 0);
                    return (IntPtr)1;
                }
                return IntPtr.Zero;
            }
            case WM_CLOSE:
                EndDialog(hwnd, 0);
                return (IntPtr)1;
        }
        return IntPtr.Zero;
    }

    private static Context GetContext(IntPtr hwnd)
        => GCHandle.FromIntPtr(GetWindowLongPtrW(hwnd, GWLP_USERDATA)).Target as Context;

    private static bool ReadResult(IntPtr hwnd, out int from, out int to, out int dpi, out bool flatten)
    {
        from = to = 0;
        dpi = IsDlgButtonChecked(hwnd, IdDpi) != 0 ? 300 : 200;
        flatten = IsDlgButtonChecked(hwnd, IdFlatten) != 0;
        var ctx = GetContext(hwnd);
        if (ctx == null) return false;

        if (IsDlgButtonChecked(hwnd, IdCustom) != 0)
        {
            from = (int)GetDlgItemInt(hwnd, IdFrom, out _, false);
            to = (int)GetDlgItemInt(hwnd, IdTo, out _, false);
            if (from < 1 || to < 1 || from > ctx.Total || to > ctx.Total || from > to)
            {
                MessageBoxW(hwnd, $"请输入 1~{ctx.Total} 之间的页码，且起始页不能大于结束页。",
                            "导出范围", 0x00000030 /* MB_ICONWARNING */);
                return false;
            }
        }
        else if (IsDlgButtonChecked(hwnd, IdCurrent) != 0)
        {
            from = to = ctx.Current;
        }
        else
        {
            from = 1; to = ctx.Total;
        }
        return true;
    }

    private static void CenterOnOwner(IntPtr hwnd)
    {
        if (!GetWindowRect(hwnd, out var r)) return;
        int ow = r.Right - r.Left, oh = r.Bottom - r.Top;
        IntPtr owner = GetWindow(hwnd, 4 /* GW_OWNER */);
        int x, y;
        if (owner != IntPtr.Zero && GetWindowRect(owner, out var o))
        {
            x = o.Left + (o.Right - o.Left - ow) / 2;
            y = o.Top + (o.Bottom - o.Top - oh) / 2;
        }
        else
        {
            int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
            x = (sw - ow) / 2; y = (sh - oh) / 2;
        }
        SetWindowPos(hwnd, HwndTop, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
        SetForegroundWindow(hwnd);
    }

    // ======================================================================
    //  Win32
    // ======================================================================

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DialogBoxIndirectParamW(IntPtr hInstance, IntPtr template,
                                                         IntPtr owner, IntPtr proc, IntPtr param);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string name);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDlgItem(IntPtr hDlg, int id);

    [DllImport("user32.dll")]
    private static extern bool EnableWindow(IntPtr hWnd, bool enable);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetDlgItemTextW(IntPtr hDlg, int id, string text);

    [DllImport("user32.dll")]
    private static extern bool SetDlgItemInt(IntPtr hDlg, int id, uint value, bool signed);

    [DllImport("user32.dll")]
    private static extern uint GetDlgItemInt(IntPtr hDlg, int id, out bool translated, bool signed);

    [DllImport("user32.dll")]
    private static extern bool CheckRadioButton(IntPtr hDlg, int first, int last, int check);

    [DllImport("user32.dll")]
    private static extern uint IsDlgButtonChecked(IntPtr hDlg, int id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CheckDlgButton(IntPtr hDlg, int id, uint check);

    [DllImport("user32.dll")]
    private static extern bool EndDialog(IntPtr hDlg, IntPtr result);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtrW(IntPtr hWnd, int index, IntPtr value);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
