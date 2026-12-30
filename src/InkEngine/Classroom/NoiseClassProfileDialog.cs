// [职责] 班级与大考原生轻量 Win32 模态设置对话框：班级名 / 大考倒计时开关 / 考试名称与四个一键预设 / 日期实时校验预览 / 破境小约定（零反射 NativeAOT 安全）
// [测试] --noisetest（AutoConfirmForTest / AutoCancelForTest 自检钩子）
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using InkLocalization;
namespace InkEngine;
internal readonly record struct NoiseClassProfileResult(string ClassName, bool ExamOn, string ExamName, string ExamDateIso, string Reward);
internal static class NoiseClassProfileDialog
{
    private sealed class Context
    {
        public string ClassName = "", ExamName = "", ExamDate = "", Reward = "";
        public bool ExamOn;
        public int Points, MaxPoints;
        public NoiseClassProfileResult Result;
        public bool HasResult;
    }
    private static readonly string[] PresetKeys = { "高考", "期末考", "期中考", "一模" };
    internal static bool AutoCancelForTest;
    internal static NoiseClassProfileResult? AutoConfirmForTest;
    internal static bool LastOpenedForTest;

    public static bool Ask(IntPtr owner, NoiseCultivationStore store, out NoiseClassProfileResult result)
    {
        result = default; LastOpenedForTest = false;
        if (store == null) return false;
        var ctx = new Context
        {
            ClassName = store.ClassName ?? "",
            ExamOn = store.ExamCountdownOn,
            ExamName = string.IsNullOrWhiteSpace(store.ExamName) ? "高考" : store.ExamName,
            ExamDate = string.IsNullOrWhiteSpace(store.ExamDateIso) ? NoiseExamBoost.DefaultNextGaokaoIso(DateTime.Now) : store.ExamDateIso,
            Reward = store.MilestoneReward ?? "",
            Points = store.Current?.TotalPoints ?? 0,
            MaxPoints = store.MaxPointsFor(store.Current?.Cycle ?? NoiseRealmCycle.AcademicYear),
        };
        var handle = GCHandle.Alloc(ctx);
        IntPtr template = IntPtr.Zero;
        try
        {
            template = BuildTemplate();
            var proc = new DialogProc(DialogProcImpl);
            IntPtr fn = Marshal.GetFunctionPointerForDelegate(proc);
            IntPtr h = DialogBoxIndirectParamW(GetModuleHandleW(null), template, owner, fn, GCHandle.ToIntPtr(handle));
            GC.KeepAlive(proc);
            if (h == IntPtr.Zero || !ctx.HasResult) return false;
            result = ctx.Result; return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[班级与大考] 设置对话框失败：" + ex.Message);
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
    private const uint WS_POPUP = 0x80000000, WS_CAPTION = 0x00C00000, WS_SYSMENU = 0x00080000;
    private const uint WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_BORDER = 0x00800000, WS_TABSTOP = 0x00010000;
    private const uint DS_MODALFRAME = 0x00000080, DS_SETFONT = 0x00000040;
    private const uint SS_LEFT = 0, BS_PUSHBUTTON = 0, BS_DEFPUSHBUTTON = 1, BS_AUTOCHECKBOX = 3, ES_AUTOHSCROLL = 0x80;
    private const int IdClass = 100, IdExamOn = 101, IdExamName = 102, IdExamDate = 103, IdReward = 104, IdPreview = 105;
    private const int IdPresetBase = 110, IdOk = 1, IdCancel = 2;

    private static IntPtr BuildTemplate()
    {
        var ms = new MemoryStream(1024);
        var w = new BinaryWriter(ms, Encoding.Unicode, leaveOpen: true);
        w.Write(WS_POPUP | WS_CAPTION | WS_SYSMENU | DS_MODALFRAME | DS_SETFONT);
        w.Write(0u); w.Write((ushort)16);
        w.Write((short)10); w.Write((short)10); w.Write((short)350); w.Write((short)210);
        w.Write((ushort)0); w.Write((ushort)0);
        WriteSz(w, Loc.Tr("班级与大考设置"));
        w.Write((ushort)9); WriteSz(w, "Microsoft YaHei UI"); Align4(ms);
        const uint lbl = WS_CHILD | WS_VISIBLE | SS_LEFT;
        const uint edit = WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_BORDER | ES_AUTOHSCROLL;
        const uint btn = WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON;
        const uint defBtn = WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON;
        const uint chk = WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX;
        Item(ms, w, lbl, 0, 12, 13, 60, 10, 0, Loc.Tr("班级名称："), 0xFFFF, 0x0082);
        Item(ms, w, edit, 0, 76, 11, 262, 14, IdClass, "", 0xFFFF, 0x0081);
        Item(ms, w, chk, 0, 12, 33, 326, 12, IdExamOn, Loc.Tr("启用大考倒计时与考前冲刺加速"), 0xFFFF, 0x0080);
        Item(ms, w, lbl, 0, 12, 52, 60, 10, 0, Loc.Tr("考试名称："), 0xFFFF, 0x0082);
        Item(ms, w, edit, 0, 76, 50, 262, 14, IdExamName, "", 0xFFFF, 0x0081);
        for (int i = 0; i < PresetKeys.Length; i++)
            Item(ms, w, btn, 0, (short)(76 + i * 66), 68, 62, 15, IdPresetBase + i, Loc.Tr(PresetKeys[i]), 0xFFFF, 0x0080);
        Item(ms, w, lbl, 0, 12, 90, 128, 10, 0, Loc.Tr("考试日期 (YYYY-MM-DD)："), 0xFFFF, 0x0082);
        Item(ms, w, edit, 0, 142, 88, 196, 14, IdExamDate, "", 0xFFFF, 0x0081);
        Item(ms, w, lbl, 0, 12, 109, 326, 20, IdPreview, "", 0xFFFF, 0x0082);
        Item(ms, w, lbl, 0, 12, 136, 154, 10, 0, Loc.Tr("破境班级小约定（选填）："), 0xFFFF, 0x0082);
        Item(ms, w, edit, 0, 170, 134, 168, 14, IdReward, "", 0xFFFF, 0x0081);
        Item(ms, w, defBtn, 0, 220, 180, 56, 15, IdOk, Loc.Tr("确定"), 0xFFFF, 0x0080);
        Item(ms, w, btn, 0, 282, 180, 56, 15, IdCancel, Loc.Tr("取消"), 0xFFFF, 0x0080);
        return CopyToNative(ms.ToArray());
    }

    private static void Item(Stream ms, BinaryWriter w, uint style, uint exStyle,
        short x, short y, short cx, short cy, int id, string text, ushort classHi, ushort classLo)
    {
        w.Write(style); w.Write(exStyle);
        w.Write(x); w.Write(y); w.Write(cx); w.Write(cy);
        w.Write((ushort)id); w.Write(classHi); w.Write(classLo); WriteSz(w, text); w.Write((ushort)0); Align4(ms);
    }
    private static void WriteSz(BinaryWriter w, string s) { w.Write(Encoding.Unicode.GetBytes(s ?? "")); w.Write((ushort)0); }
    private static void Align4(Stream s) { while ((s.Position & 3) != 0) s.WriteByte(0); }
    private static IntPtr CopyToNative(byte[] bytes)
    {
        IntPtr p = Marshal.AllocHGlobal(bytes.Length); Marshal.Copy(bytes, 0, p, bytes.Length); return p;
    }

    // ======================================================================
    //  对话框过程
    // ======================================================================
    private delegate IntPtr DialogProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    private const uint WM_INITDIALOG = 0x0110, WM_COMMAND = 0x0111, WM_CLOSE = 0x0010;
    private const int EN_CHANGE = 0x0300, EM_SETSEL = 0x00B1, GWLP_USERDATA = -21;
    private const uint SWP_NOSIZE = 0x0001, SWP_NOACTIVATE = 0x0010;
    private static readonly IntPtr HwndTop = IntPtr.Zero;

    private static IntPtr DialogProcImpl(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_INITDIALOG:
            {
                IntPtr gch = lParam; SetWindowLongPtrW(hwnd, GWLP_USERDATA, gch);
                var ctx = GCHandle.FromIntPtr(gch).Target as Context;
                if (ctx == null) { EndDialog(hwnd, IntPtr.Zero); return (IntPtr)1; }
                SetWindowTextW(GetDlgItem(hwnd, IdClass), ctx.ClassName);
                CheckDlgButton(hwnd, IdExamOn, ctx.ExamOn ? 1u : 0u);
                SetWindowTextW(GetDlgItem(hwnd, IdExamName), ctx.ExamName);
                SetWindowTextW(GetDlgItem(hwnd, IdExamDate), ctx.ExamDate);
                SetWindowTextW(GetDlgItem(hwnd, IdReward), ctx.Reward);
                UpdatePreview(hwnd);
                IntPtr clsEdit = GetDlgItem(hwnd, IdClass);
                SendMessageW(clsEdit, EM_SETSEL, IntPtr.Zero, (IntPtr)(-1)); SetFocus(clsEdit);
                CenterOnOwner(hwnd); LastOpenedForTest = true;
                if (AutoCancelForTest) { EndDialog(hwnd, IntPtr.Zero); return (IntPtr)1; }
                if (AutoConfirmForTest.HasValue)
                { ctx.Result = AutoConfirmForTest.Value; ctx.HasResult = true; EndDialog(hwnd, (IntPtr)1); return (IntPtr)1; }
                return (IntPtr)1;
            }
            case WM_COMMAND:
            {
                int id = (int)(wParam.ToInt64() & 0xFFFF), code = (int)((wParam.ToInt64() >> 16) & 0xFFFF);
                if ((id == IdExamName || id == IdExamDate) && code == EN_CHANGE) { UpdatePreview(hwnd); return (IntPtr)1; }
                if (id == IdExamOn && code == 0) { UpdatePreview(hwnd); return (IntPtr)1; }
                if (id >= IdPresetBase && id < IdPresetBase + PresetKeys.Length && code == 0)
                { ApplyPreset(hwnd, id - IdPresetBase); return (IntPtr)1; }
                if (id == IdOk) { TryConfirm(hwnd); return (IntPtr)1; }
                if (id == IdCancel) { EndDialog(hwnd, IntPtr.Zero); return (IntPtr)1; }
                return IntPtr.Zero;
            }
            case WM_CLOSE: EndDialog(hwnd, IntPtr.Zero); return (IntPtr)1;
        }
        return IntPtr.Zero;
    }

    private static Context GetContext(IntPtr hwnd)
        => GCHandle.FromIntPtr(GetWindowLongPtrW(hwnd, GWLP_USERDATA)).Target as Context;

    private static string ReadEdit(IntPtr hwnd, int id)
    {
        IntPtr edit = GetDlgItem(hwnd, id); int len = GetWindowTextLengthW(edit);
        var sb = new StringBuilder(Math.Max(16, len + 4)); GetWindowTextW(edit, sb, sb.Capacity); return sb.ToString();
    }

    private static void ApplyPreset(IntPtr hwnd, int index)
    {
        if (index < 0 || index >= PresetKeys.Length) return;
        SetWindowTextW(GetDlgItem(hwnd, IdExamName), Loc.Tr(PresetKeys[index]));
        IntPtr dateEdit = GetDlgItem(hwnd, IdExamDate);
        if (index == 0) SetWindowTextW(dateEdit, NoiseExamBoost.DefaultNextGaokaoIso(DateTime.Now));
        else if (string.IsNullOrWhiteSpace(ReadEdit(hwnd, IdExamDate)))
            SetWindowTextW(dateEdit, DateTime.Now.Date.AddDays(60).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        UpdatePreview(hwnd);
    }

    private static void UpdatePreview(IntPtr hwnd)
    {
        var ctx = GetContext(hwnd); if (ctx == null) return;
        bool on = IsDlgButtonChecked(hwnd, IdExamOn) == 1;
        IntPtr ok = GetDlgItem(hwnd, IdOk);
        if (!on)
        { SetDlgItemTextW(hwnd, IdPreview, Loc.Tr("未启用大考倒计时（按常规速度修炼）")); EnableWindow(ok, true); return; }
        string date = ReadEdit(hwnd, IdExamDate).Trim();
        if (!NoiseExamBoost.ParseDateIso(date, out _))
        { SetDlgItemTextW(hwnd, IdPreview, Loc.Tr("⚠ 日期格式应为 YYYY-MM-DD，例如 2027-06-07")); EnableWindow(ok, false); return; }
        string name = ReadEdit(hwnd, IdExamName).Trim();
        var st = NoiseExamBoost.Evaluate(true, name, date, DateTime.Now, ctx.Points, ctx.MaxPoints);
        if (!st.Active)
        { SetDlgItemTextW(hwnd, IdPreview, Loc.Tr("⚠ 考试日期需在今天起 365 天内")); EnableWindow(ok, false); return; }
        string mult = st.Multiplier.ToString("0.#", CultureInfo.InvariantCulture);
        SetDlgItemTextW(hwnd, IdPreview, Loc.T("✓ 距{0} {1} 天 · 当前加速 ×{2}（考前自动提速冲刺高境界）", st.ExamName, st.DaysLeft, mult));
        EnableWindow(ok, true);
    }

    private static void TryConfirm(IntPtr hwnd)
    {
        var ctx = GetContext(hwnd); if (ctx == null) { EndDialog(hwnd, IntPtr.Zero); return; }
        bool on = IsDlgButtonChecked(hwnd, IdExamOn) == 1;
        string date = ReadEdit(hwnd, IdExamDate).Trim();
        if (on && !NoiseExamBoost.ParseDateIso(date, out _)) { UpdatePreview(hwnd); return; }
        ctx.Result = new NoiseClassProfileResult(ReadEdit(hwnd, IdClass).Trim(), on,
            ReadEdit(hwnd, IdExamName).Trim(), date, ReadEdit(hwnd, IdReward).Trim());
        ctx.HasResult = true; EndDialog(hwnd, (IntPtr)1);
    }

    private static void CenterOnOwner(IntPtr hwnd)
    {
        if (!GetWindowRect(hwnd, out var r)) return;
        int ow = r.Right - r.Left, oh = r.Bottom - r.Top; IntPtr owner = GetWindow(hwnd, 4 /* GW_OWNER */);
        int x, y;
        if (owner != IntPtr.Zero && GetWindowRect(owner, out var o))
        { x = o.Left + (o.Right - o.Left - ow) / 2; y = o.Top + (o.Bottom - o.Top - oh) / 2; }
        else { int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1); x = (sw - ow) / 2; y = (sh - oh) / 2; }
        SetWindowPos(hwnd, HwndTop, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE); SetForegroundWindow(hwnd);
    }

    // ======================================================================
    //  Win32
    // ======================================================================
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DialogBoxIndirectParamW(IntPtr hInstance, IntPtr template, IntPtr owner, IntPtr proc, IntPtr param);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string name);
    [DllImport("user32.dll")]
    private static extern IntPtr GetDlgItem(IntPtr hDlg, int id);
    [DllImport("user32.dll")]
    private static extern bool EnableWindow(IntPtr hWnd, bool enable);
    [DllImport("user32.dll")]
    private static extern bool CheckDlgButton(IntPtr hDlg, int id, uint check);
    [DllImport("user32.dll")]
    private static extern uint IsDlgButtonChecked(IntPtr hDlg, int id);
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
    private static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
