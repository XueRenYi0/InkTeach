// [职责] 自定义函数「编辑公式」原生轻量 Win32 模态对话框（单行输入 + 实时语法校验 + 5 个高三导数母图一键填充）。
// [测试] 人工：选中自定义函数 → 主行「编辑公式」；--unittest CustomFuncAndTemplates 验动作/解析

using System.Runtime.InteropServices;
using System.Text;

namespace InkEngine;

internal static class CustomFuncExprDialog
{
    /// <summary>5 个高三导数高频母图（面板按钮文案 + 写入表达式）。</summary>
    internal static readonly (string Label, string Expr)[] Presets =
    {
        ("x·eˣ", "x*exp(x)"),
        ("ln(x)/x", "ln(x)/x"),
        ("|x²-2x|", "abs(x^2-2*x)"),
        ("eˣ-x-1", "exp(x)-x-1"),
        ("x/eˣ", "x/exp(x)"),
    };

    private sealed class Context
    {
        public string Initial;
        public string Value;
    }

    // ---- 自检钩子（同 PdfExportRangeDialog）----
    internal static bool AutoCancelForTest;
    internal static string AutoConfirmTextForTest;
    internal static bool LastOpenedForTest;

    public static bool Ask(IntPtr owner, string initial, out string result)
    {
        result = null;
        LastOpenedForTest = false;
        var ctx = new Context
        {
            Initial = string.IsNullOrWhiteSpace(initial)
                ? ElemFuncCustom.DefaultExpression : initial.Trim(),
        };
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
            if (h == IntPtr.Zero) return false;
            result = ctx.Value;
            return result != null;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[自定义函数] 公式对话框失败：" + ex.Message);
            return false;
        }
        finally
        {
            if (template != IntPtr.Zero) Marshal.FreeHGlobal(template);
            handle.Free();
        }
    }

    // ======================================================================
    //  DLGTEMPLATE：手写字节（系统原生控件、零依赖）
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
    private const uint BS_PUSHBUTTON = 0x00000000;
    private const uint BS_DEFPUSHBUTTON = 0x00000001;
    private const uint ES_AUTOHSCROLL = 0x00000080;

    private const int IdExpr = 100;
    private const int IdError = 101;
    private const int IdPresetBase = 110;
    private const int IdOk = 1;
    private const int IdCancel = 2;

    private static IntPtr BuildTemplate()
    {
        var ms = new MemoryStream(640);
        var w = new BinaryWriter(ms, Encoding.Unicode, leaveOpen: true);

        // DLGTEMPLATE（12 个控件）
        w.Write(WS_POPUP | WS_CAPTION | WS_SYSMENU | DS_MODALFRAME | DS_SETFONT);
        w.Write(0u);
        w.Write((ushort)12);
        w.Write((short)10); w.Write((short)10); w.Write((short)350); w.Write((short)140);
        w.Write((ushort)0);
        w.Write((ushort)0);
        WriteSz(w, "编辑函数表达式");

        // DS_SETFONT
        w.Write((ushort)9);
        WriteSz(w, "Microsoft YaHei UI");
        Align4(ms);

        Item(ms, w, WS_CHILD | WS_VISIBLE | SS_LEFT, 0, 12, 16, 76, 10, 200,
             "函数表达式 y =", 0xFFFF, 0x0082);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_BORDER | ES_AUTOHSCROLL, 0,
             92, 14, 242, 14, IdExpr, "", 0xFFFF, 0x0081);
        Item(ms, w, WS_CHILD | WS_VISIBLE | SS_LEFT, 0, 92, 31, 242, 18, IdError,
             "", 0xFFFF, 0x0082);
        Item(ms, w, WS_CHILD | WS_VISIBLE | SS_LEFT, 0, 12, 55, 100, 10, 201,
             "高三导数高频母图（点选即填入）：", 0xFFFF, 0x0082);
        for (int i = 0; i < Presets.Length; i++)
        {
            Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0,
                 (short)(12 + i * 64), 69, 60, 15, IdPresetBase + i, Presets[i].Label,
                 0xFFFF, 0x0080);
        }
        Item(ms, w, WS_CHILD | WS_VISIBLE | SS_LEFT, 0, 12, 91, 328, 18, 202,
             "支持 + - * / ^、sin / cos / tan / exp / ln / log / abs / sqrt / pi / e；回车确认，Esc 取消。",
             0xFFFF, 0x0082);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON, 0,
             190, 116, 66, 15, IdOk, "确定", 0xFFFF, 0x0080);
        Item(ms, w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0,
             266, 116, 66, 15, IdCancel, "取消", 0xFFFF, 0x0080);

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
        w.Write((ushort)0);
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
    private const int EN_CHANGE = 0x0300;
    private const int EM_SETSEL = 0x00B1;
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

                IntPtr edit = GetDlgItem(hwnd, IdExpr);
                SetWindowTextW(edit, ctx.Initial);
                UpdateValidation(hwnd);
                SendMessageW(edit, EM_SETSEL, IntPtr.Zero, (IntPtr)(-1));
                SetFocus(edit);
                CenterOnOwner(hwnd);
                LastOpenedForTest = true;
                if (AutoCancelForTest)
                {
                    PostMessageW(hwnd, WM_COMMAND, (IntPtr)IdCancel, IntPtr.Zero);
                }
                else if (AutoConfirmTextForTest != null)
                {
                    SetWindowTextW(edit, AutoConfirmTextForTest);
                    UpdateValidation(hwnd);
                    PostMessageW(hwnd, WM_COMMAND, (IntPtr)IdOk, IntPtr.Zero);
                }
                return (IntPtr)1;
            }
            case WM_COMMAND:
            {
                int id = (int)(wParam.ToInt64() & 0xFFFF);
                int code = (int)((wParam.ToInt64() >> 16) & 0xFFFF);
                if (id == IdExpr && code == EN_CHANGE)
                {
                    UpdateValidation(hwnd);
                    return (IntPtr)1;
                }
                if (id >= IdPresetBase && id < IdPresetBase + Presets.Length && code == 0)
                {
                    string expr = Presets[id - IdPresetBase].Expr;
                    IntPtr edit = GetDlgItem(hwnd, IdExpr);
                    SetWindowTextW(edit, expr);
                    SendMessageW(edit, EM_SETSEL, IntPtr.Zero, (IntPtr)(-1));
                    UpdateValidation(hwnd);
                    SetFocus(edit);
                    return (IntPtr)1;
                }
                if (id == IdOk)
                {
                    string text = ReadEdit(hwnd);
                    if (!IsValidText(text, out _))
                    {
                        UpdateValidation(hwnd);
                        return (IntPtr)1;
                    }
                    var ctx = GetContext(hwnd);
                    if (ctx == null) { EndDialog(hwnd, 0); return (IntPtr)1; }
                    ctx.Value = text.Trim();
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

    private static string ReadEdit(IntPtr hwnd)
    {
        IntPtr edit = GetDlgItem(hwnd, IdExpr);
        int len = GetWindowTextLengthW(edit);
        var sb = new StringBuilder(Math.Max(16, len + 4));
        GetWindowTextW(edit, sb, sb.Capacity);
        return sb.ToString();
    }

    private static bool IsValidText(string text, out string error)
    {
        string trimmed = (text ?? "").Trim();
        if (trimmed.Length == 0)
        {
            error = "请输入函数表达式";
            return false;
        }
        return ElemFuncCustom.Validate(trimmed, out error);
    }

    private static void UpdateValidation(IntPtr hwnd)
    {
        string text = ReadEdit(hwnd);
        bool ok = IsValidText(text, out string error);
        SetDlgItemTextW(hwnd, IdError, ok ? "" : "⚠ " + error);
        EnableWindow(GetDlgItem(hwnd, IdOk), ok);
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

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetWindowTextW(IntPtr hWnd, string text);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLengthW(IntPtr hWnd);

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
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
