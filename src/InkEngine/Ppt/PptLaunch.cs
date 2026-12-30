// =====================================================================================
//  PPT 直映：把老师的 PPT 交给系统里装好的 Office / WPS 直接放起来（2026-10-09）
//
//  背景与实测（计划文档 §十二 "实测收口"）：
//    · Office：`POWERPNT.EXE /S "文件"` 官方命令行 → 直接进全屏放映（冷启动 / 已开着
//      两种情形都实测过，编辑窗全程不出现）；
//    · WPS   ：没有放映命令行（`wpp.exe /S` 无效、右键也没有"放映"动词）；官方 COM
//      自动化 `KWPP.Application` → `Presentations.Open(路径, 只读, 不新建, 带窗口)`
//      → `SlideShowSettings.Run()` → 直接进放映。
//      ⚠ **必须有窗打开**（2026-10-09 真机教训）：无窗（WithWindow=false）虽然也能
//      直接进放映、连编辑界面都不建，但 WPS 的自动化会变成"前台被抢一次就永久读空"的
//      豆腐渣——从穿透切回批注（我们抢回键盘）一次，放映还在、控制条却再也不回来，
//      且本进程内怎么重连都救不回（详见 PptComSource.TryReconnect）。有窗打开则全程稳；
//      代价是加载的 1~2 秒里能看见 WPS 编辑窗（大课件更久一点）——**稳优先**；
//    · 选哪家 = 看 .pptx 的**默认关联**（和老师平时双击一致）。不按"速度/省资源"排名：
//      渲染本来就在 Office/WPS 里跑，我们两条路都只是"喊一嗓子"的成本；
//    · 两家都不是 / 启动失败 → 退回"普通打开 + 提示按 F5"，绝不挡路（规矩三：失败当没有）。
//
//  与 Ppt.cs 的分工：这里只管**把放映启动起来**；起来之后的"检测在放映 / 按页批注 /
//  翻页 / 退场"全部由现成的 PptLink + Ppt.cs 接管（零新逻辑，端到端 `--pptprobe` 已验）。
//
//  ⚠ AOT：全程原始接口——advapi32 读注册表、ComLate 迟绑定、CreateProcess——零反射。
// =====================================================================================

using System.Diagnostics;

namespace InkEngine;

/// <summary>PPT 的启动路由（纯枚举，自检直接测）。</summary>
internal enum PptRoute { None, Office, Wps }

/// <summary>当前放映窗 / 自动化实例属于哪一家宿主（跨宿主仲裁用）。</summary>
internal enum PptShowHost { None = 0, Office = 1, Wps = 2 }

internal static class PptLaunch
{
    /// <summary>"打开文档…"过滤器 / 扩展名判断共用的一份口径（见 ExportFileDialog.DocumentFilter）。</summary>
    internal const string FilterSpec = "*.pptx;*.ppt;*.ppsx";

    internal static bool IsPpt(string path)
    {
        var ext = System.IO.Path.GetExtension(path ?? "");
        return ext.Equals(".pptx", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".ppt", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".ppsx", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>按默认关联的 ProgId 判走哪家（纯函数）。</summary>
    internal static PptRoute RouteFor(string progId)
    {
        if (string.IsNullOrEmpty(progId)) return PptRoute.None;
        if (progId.StartsWith("WPP", StringComparison.OrdinalIgnoreCase)
            || progId.StartsWith("KWPP", StringComparison.OrdinalIgnoreCase)
            || progId.StartsWith("Kingsoft", StringComparison.OrdinalIgnoreCase))
            return PptRoute.Wps;
        if (progId.StartsWith("PowerPoint", StringComparison.OrdinalIgnoreCase))
            return PptRoute.Office;
        return PptRoute.None;
    }

    /// <summary>这个文件的默认关联 ProgId：先用户选择（UserChoice），再 HKCR 兜底。读不到 = null。</summary>
    internal static string ProgIdOf(string path)
    {
        var ext = System.IO.Path.GetExtension(path ?? "").ToLowerInvariant();
        if (ext.Length == 0) return null;
        if (Native.ReadString(Native.HKEY_CURRENT_USER,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\UserChoice",
                "ProgId", out var id, out _) && !string.IsNullOrEmpty(id))
            return id;
        if (Native.ReadString(Native.HKEY_CLASSES_ROOT, ext, null, out var cls, out _) && !string.IsNullOrEmpty(cls))
            return cls;
        return null;
    }

    /// <summary>
    /// 启动放映。返回**给状态栏的一句话**（成功 / 兜底都说清楚）。
    /// 调用方负责先"借前台"（见 InkEngine.LaunchPptShow 的注释——那一步决定放映窗
    /// 能不能直接盖到最前）。
    /// </summary>
    internal static string Run(string file)
    {
        var name = System.IO.Path.GetFileName(file);
        switch (RouteFor(ProgIdOf(file)))
        {
            case PptRoute.Wps:
                if (TryRunWps(file)) return $"已让 WPS 直接放映：{name}（Esc 退出）";
                ShellOpen(file);
                return "WPS 没能直接放映（已普通打开）——按 F5 开始放映";
            case PptRoute.Office:
                if (TryRunOffice(file)) return $"已让 PowerPoint 直接放映：{name}（Esc 退出）";
                ShellOpen(file);
                return "PowerPoint 没能直接放映（已普通打开）——按 F5 开始放映";
            default:
                ShellOpen(file);
                return "已打开 PPT（这台机不是 Office/WPS 直映；需要时按放映键）";
        }
    }

    // ---- 各条路线 ---------------------------------------------------------------------

    private static bool TryRunOffice(string file)
    {
        var exe = FindPowerPoint();
        if (exe == null) return false;
        try
        {
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                Arguments = "/S \"" + file + "\"",
                UseShellExecute = false,
            });
            return true;
        }
        catch { return false; }
    }

    private static string FindPowerPoint()
    {
        foreach (var sub in new[]
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\POWERPNT.EXE",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\POWERPNT.EXE",
        })
        {
            if (Native.ReadString(Native.HKEY_LOCAL_MACHINE, sub, null, out var p, out _)
                && !string.IsNullOrEmpty(p) && System.IO.File.Exists(p))
                return p;
        }
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        foreach (var root in new[] { pf, pf86 })
        {
            if (string.IsNullOrEmpty(root)) continue;
            var p = System.IO.Path.Combine(root, @"Microsoft Office\root\Office16\POWERPNT.EXE");
            if (System.IO.File.Exists(p)) return p;
        }
        return null;
    }

    // ⚠ COM 引用策略（2026-10-09 修订）：启动时照旧先抱住 app/文稿（已验证的行为），
    // 但**连接自愈时先放掉**——实测"前台被抢一次"后新连接全被读空，直到这几个引用
    // 被放掉才恢复（详情见 PptComSource.TryHealConnection）；而"放掉会收掉放映"的
    // 担心已被证伪（验证工具/脚本进程整体退出后，放映照常继续）。
    private static IntPtr _wpsApp;
    private static IntPtr _wpsPres;

    /// <summary>放掉启动时留着的 WPS 引用（连接自愈前调用，见 PptComSource.TryHealConnection）。</summary>
    internal static void ReleaseHeldRefs()
    {
        if (_wpsApp != IntPtr.Zero) { ComLate.Release(_wpsApp); _wpsApp = IntPtr.Zero; }
        if (_wpsPres != IntPtr.Zero) { ComLate.Release(_wpsPres); _wpsPres = IntPtr.Zero; }
    }

    private static bool TryRunWps(string file)
    {
        try
        {
            if (!ComLate.CreateFromProgId("KWPP.Application", out var app) || app == IntPtr.Zero)
                return false;
            var presentations = ComLate.GetObject(app, "Presentations");
            if (presentations == IntPtr.Zero) { ComLate.Release(app); return false; }

            var pres = ComLate.OpenPresentation(presentations, file, readOnly: true, untitled: false, withWindow: true);
            ComLate.Release(presentations);
            if (pres == IntPtr.Zero) { ComLate.Release(app); return false; }

            var settings = ComLate.GetObject(pres, "SlideShowSettings");
            if (settings == IntPtr.Zero) { ComLate.Release(pres); ComLate.Release(app); return false; }
            bool ok = ComLate.Invoke0(settings, "Run");
            ComLate.Release(settings);
            if (!ok) { ComLate.Release(pres); ComLate.Release(app); return false; }

            _wpsApp = app;          // 不释放，见上
            _wpsPres = pres;
            return true;
        }
        catch { return false; }
    }

    private static void ShellOpen(string file)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo { FileName = file, UseShellExecute = true });
        }
        catch { /* 规矩三：失败当没有 */ }
    }

    // ---- 放映窗（"上线保障"用）--------------------------------------------------------

    /// <summary>
    /// 找"正在放映"的窗口：PowerPoint 的 `screenClass`，或标题带"幻灯片放映 / Slide Show"
    /// 的（WPS / 各播放器）。找到返回窗口句柄（顺带给出进程号），没有返回 0。
    /// </summary>
    /// <summary>
    /// 自检开关：`--ppttest` 用假源，但机器上可能真的开着放映窗（老师没关）。
    /// 不关掉窗口扫描，退出放映那几条会被"窗还在 → 10 秒自愈宽限"挂住，
    /// 一次跑出 19 条假失败（2026-12-11 实测）。只在自检期间置 true。
    /// </summary>
    internal static bool NoShowWindowForTest;

    /// <summary>
    /// 自检开关：非零 = 不扫描桌面、假装放映窗一直在（句柄是假的，只用来判"在不在"）。
    /// 测"读数断了但放映窗还在 → 不收工具栏"（`--ppttest`）。只在自检期间置位。
    /// </summary>
    internal static IntPtr ShowWindowForTest;

    /// <summary>
    /// 自检开关：假放映窗没有真实进程号，用它显式指定宿主（默认 None，
    /// 保证现有 `--ppttest` 的假放映窗仍按旧行为工作）。
    /// </summary>
    internal static PptShowHost ShowWindowHostForTest;

    /// <summary>进程名 → 宿主（纯函数，忽略大小写）。</summary>
    internal static PptShowHost HostOfProcessName(string processName)
    {
        if (string.IsNullOrEmpty(processName)) return PptShowHost.None;
        if (processName.Equals("POWERPNT", StringComparison.OrdinalIgnoreCase)
            || processName.Equals("PPTVIEW", StringComparison.OrdinalIgnoreCase))
            return PptShowHost.Office;
        if (processName.Equals("wpp", StringComparison.OrdinalIgnoreCase)
            || processName.Equals("wps", StringComparison.OrdinalIgnoreCase)
            || processName.Equals("wpspresentation", StringComparison.OrdinalIgnoreCase))
            return PptShowHost.Wps;
        return PptShowHost.None;
    }

    /// <summary>进程号 → 宿主；进程已退出 / 无权限访问当 None。</summary>
    internal static PptShowHost HostOfProcessId(uint pid)
    {
        if (pid == 0) return PptShowHost.None;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return HostOfProcessName(p.ProcessName);
        }
        catch { /* 进程已退出或无权访问：当作没有宿主 */ return PptShowHost.None; }
    }

    /// <summary>
    /// 这个放映窗的进程是不是 PowerPoint / WPS。COM 读不到放映状态时，
    /// 用它和"屏幕上确实有放映窗"交叉验证，避免把别的同名窗口当成放映。
    /// </summary>
    internal static bool IsPptShowProcess(uint pid) => HostOfProcessId(pid) != PptShowHost.None;

    /// <summary>ProgID → 宿主（纯函数，忽略大小写）。</summary>
    internal static PptShowHost HostOfProgId(string progId)
    {
        if (string.IsNullOrEmpty(progId)) return PptShowHost.None;
        if (progId.StartsWith("PowerPoint", StringComparison.OrdinalIgnoreCase))
            return PptShowHost.Office;
        if (progId.StartsWith("KWPP", StringComparison.OrdinalIgnoreCase)
            || progId.StartsWith("WPP", StringComparison.OrdinalIgnoreCase)
            || progId.StartsWith("Kingsoft", StringComparison.OrdinalIgnoreCase))
            return PptShowHost.Wps;
        return PptShowHost.None;
    }

    /// <summary>
    /// Application.Name → 宿主（纯函数）。文件 moniker 没有 ProgID 时靠它辨识真实宿主。
    /// </summary>
    internal static PptShowHost HostOfAppName(string appName)
    {
        if (string.IsNullOrEmpty(appName)) return PptShowHost.None;
        if (appName.IndexOf("PowerPoint", StringComparison.OrdinalIgnoreCase) >= 0)
            return PptShowHost.Office;
        if (appName.IndexOf("WPS", StringComparison.OrdinalIgnoreCase) >= 0
            || appName.IndexOf("Kingsoft", StringComparison.OrdinalIgnoreCase) >= 0)
            return PptShowHost.Wps;
        return PptShowHost.None;
    }

    internal static IntPtr FindShowWindow(out uint pid) => FindShowWindow(out pid, out _);

    /// <summary>找"正在放映"的窗口，并返回它属于哪家宿主（跨宿主仲裁用）。</summary>
    internal static IntPtr FindShowWindow(out uint pid, out PptShowHost host)
    {
        if (NoShowWindowForTest || ShowWindowForTest != IntPtr.Zero)
        {
            pid = 0;
            host = ShowWindowHostForTest;
            return ShowWindowForTest;
        }
        IntPtr found = IntPtr.Zero;
        uint foundPid = 0;
        PptShowHost foundHost = PptShowHost.None;
        IntPtr fg = Native.GetForegroundWindow();
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            var cls = new System.Text.StringBuilder(64);
            Native.GetClassNameW(h, cls, cls.Capacity);
            if (cls.ToString() != "screenClass")
            {
                // 先看标题长度：空标题的窗口（大量隐藏辅助窗 / 输入法窗）连
                // GetWindowTextW 的跨进程拷贝都不用发（2026-11-23 卡顿收口）。
                if (Native.GetWindowTextLengthW(h) <= 0) return true;
                var title = new System.Text.StringBuilder(256);
                Native.GetWindowTextW(h, title, title.Capacity);
                var t = title.ToString();
                if (t.IndexOf("幻灯片放映", StringComparison.Ordinal) < 0
                    && t.IndexOf("Slide Show", StringComparison.OrdinalIgnoreCase) < 0)
                    return true;
            }
            Native.GetWindowThreadProcessId(h, out uint winPid);
            var winHost = HostOfProcessId(winPid);
            if (winHost == PptShowHost.None) return true;   // 过滤同名无关进程的窗口
            if (h == fg)
            {
                found = h;
                foundPid = winPid;
                foundHost = winHost;
                return false;
            }
            if (found == IntPtr.Zero)
            {
                // 先记后备候选并继续扫：多宿主同时残留窗口时优先命中前景放映的那一家。
                found = h;
                foundPid = winPid;
                foundHost = winHost;
            }
            return true;
        }, IntPtr.Zero);
        pid = foundPid;
        host = foundHost;
        return found;
    }

    /// <summary>把窗口拉到最前（一次性；调用方应刚"借过前台"才有资格设前台）。</summary>
    internal static bool TrySetForeground(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        try
        {
            var fg = Native.GetForegroundWindow();
            uint dummy;
            uint fgThread = Native.GetWindowThreadProcessId(fg, out dummy);
            uint me = Native.GetCurrentThreadId();
            bool attached = fgThread != me && Native.AttachThreadInput(me, fgThread, true);
            bool ok = Native.SetForegroundWindow(hwnd);
            if (attached) Native.AttachThreadInput(me, fgThread, false);
            return ok;
        }
        catch { return false; }
    }
}
