// [职责] 认清一个 PPT 自动化对象到底是 PowerPoint 还是 WPS 的；从 PowerPoint 窗口直接取自动化对象。
// [测试] --unittest（PptHost_*）/ --pptprobe（真机连接探针）
// =====================================================================================
//  为什么单独要这一层（WPS 与 PowerPoint 混用）
//
//  WPS 会把自己登记成"PowerPoint 兼容"：同一个 CLSID、同样的 Application.Name，
//  光看名字会把 WPS 认成 PowerPoint。两家同时开着时，认错一次的后果是：
//  屏幕上明明在放 WPS，我们却判成"连着 PowerPoint、放映窗是 WPS"，于是一直重连、
//  一直连不对，翻页条消失。
//
//  所以按"证据硬不硬"排队，前一条有结论就不看后一条：
//    ① 对象报出来的窗口句柄属于哪个进程（PowerPoint 有，WPS 多半不实现）；
//    ② 系统登记的 COM 代理指向哪个进程（CoDecodeProxy；普通机器上可能不让调，当没有）；
//    ③ 程序安装目录里躺着的是 wpp.exe 还是 POWERPNT.EXE（两家都有 Path 属性）。
//  三条都没结论，才退回看名字（见 PptComSource.SelectAppHost）。
// =====================================================================================

using System.Runtime.InteropServices;
using System.Text;

namespace InkEngine;

internal static class PptHostProbe
{
    /// <summary>硬证据：窗口归属 → 代理归属 → 安装目录。都没有返回 None（调用方再看名字）。</summary>
    internal static PptShowHost Certain(IntPtr app)
    {
        if (app == IntPtr.Zero) return PptShowHost.None;
        var host = WindowOwnerHost(app);
        if (host != PptShowHost.None) return host;
        host = ServerHost(app);
        if (host != PptShowHost.None) return host;
        return ComLate.TryGetString(app, "Path", out string path) ? HostOfInstallDir(path) : PptShowHost.None;
    }

    /// <summary>COM 返回的窗口句柄对应的真实进程优先于兼容 ProgID / Application.Name。</summary>
    internal static PptShowHost WindowOwnerHost(IntPtr obj)
    {
        if (!ComLate.TryGetWindowHandle(obj, out var hwnd)) return PptShowHost.None;
        if (!Native.IsWindow(hwnd)) return PptShowHost.None;
        Native.GetWindowThreadProcessId(hwnd, out uint pid);
        return PptLaunch.HostOfProcessId(pid);
    }

    /// <summary>安装目录 → 宿主：只有一家的主程序在里面才下结论。</summary>
    internal static PptShowHost HostOfInstallDir(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return PptShowHost.None;
        try
        {
            bool wps = File.Exists(Path.Combine(dir, "wpp.exe"));
            bool office = File.Exists(Path.Combine(dir, "POWERPNT.EXE"));
            if (wps == office) return PptShowHost.None;
            return wps ? PptShowHost.Wps : PptShowHost.Office;
        }
        catch { return PptShowHost.None; }   // 路径里有非法字符之类：当没有这条证据
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServerInformation
    {
        public uint ServerPid;
        public uint ServerTid;
        public ulong ServerAddress;
    }

    [DllImport("ole32.dll")]
    private static extern int CoDecodeProxy(uint clientPid, ulong proxyAddress, out ServerInformation info);

    private static PptShowHost ServerHost(IntPtr proxy)
    {
        try
        {
            int hr = CoDecodeProxy((uint)Environment.ProcessId, (ulong)proxy.ToInt64(), out var info);
            return hr == 0 ? PptLaunch.HostOfProcessId(info.ServerPid) : PptShowHost.None;
        }
        catch { return PptShowHost.None; }   // 老系统没有这个入口：当没有这条证据
    }

    // ---- 从 PowerPoint 的编辑窗口直接取自动化对象 -----------------------------------
    //
    // 系统的"运行对象表"里同名登记只给得出**先登记的那一个**。WPS 先开、又占着
    // PowerPoint 的登记名时，后开的 PowerPoint 从那张表里就取不到。
    // Office 另有一条不经过登记表的正路（AccessibleObjectFromWindow + OBJID_NATIVEOM，
    // 微软文档写明 PowerPoint 的 paneClassDC 窗口返回 DocumentWindow），直接问窗口要。

    private const uint OBJID_NATIVEOM = 0xFFFFFFF0;

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint id, ref Guid iid, out IntPtr obj);

    /// <summary>在 <paramref name="pid"/> 的窗口里找 PowerPoint 的 Application。引用归调用者；没有返回 0。</summary>
    internal static IntPtr AppFromProcessWindows(uint pid)
    {
        if (pid == 0) return IntPtr.Zero;
        var panes = new List<IntPtr>();
        Native.EnumWindows((top, _) =>
        {
            Native.GetWindowThreadProcessId(top, out uint owner);
            if (owner != pid) return true;
            Native.EnumChildWindows(top, (child, _) =>
            {
                var cls = new StringBuilder(32);
                Native.GetClassNameW(child, cls, cls.Capacity);
                if (cls.ToString() == "paneClassDC") panes.Add(child);
                return true;
            }, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);

        foreach (var pane in panes)
        {
            try
            {
                var iid = new Guid("00020400-0000-0000-C000-000000000046");   // IDispatch
                if (AccessibleObjectFromWindow(pane, OBJID_NATIVEOM, ref iid, out var win) != 0
                    || win == IntPtr.Zero) continue;
                var app = ComLate.GetObject(win, "Application");
                ComLate.Release(win);
                if (app != IntPtr.Zero) return app;
            }
            catch { return IntPtr.Zero; }   // oleacc 不可用：这条路当没有
        }
        return IntPtr.Zero;
    }
}
