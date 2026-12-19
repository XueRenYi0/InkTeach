// [职责] NativeAOT 零反射创建/移除桌面快捷方式（主程序 / 白板 / 视频展台，纯 COM IShellLinkW + IPersistFile）。
// [测试] --unittest ShellShortcut

using System.Runtime.InteropServices;

namespace InkEngine;

/// <summary>
/// 桌面快捷方式管理器：只写桌面目录里的 3 个 `.lnk`，不碰注册表、不依赖反射。
///
/// 为什么不用 `Type.GetTypeFromProgID("WScript.Shell")` + `Activator.CreateInstance`：
/// NativeAOT 发布产物会裁掉动态创建/晚绑定所需元数据，那种写法在 AOT 包上直接失败。
/// 这里直接 `CoCreateInstance(CLSID_ShellLink)` 拿 `IShellLinkW` / `IPersistFile`，
/// 通过纯 vtable 函数指针调用，和仓库里 `WindowlessTextControl` 同一套做法。
///
/// 三个快捷方式：
///   · InkTeach.lnk         → 目标 exe，无参数，图标 exe
///   · InkTeach 白板.lnk    → 目标 exe `--board`，图标 assets\InkTeach-Board.ico（缺了回退 exe）
///   · InkTeach 视频展台.lnk → 目标 exe `--doccam`，图标 assets\InkTeach-DocCam.ico（缺了回退 exe）
/// </summary>
internal static class DesktopShortcuts
{
    public const string MainShortcutName = "InkTeach.lnk";
    public const string BoardShortcutName = "InkTeach 白板.lnk";
    public const string DocCamShortcutName = "InkTeach 视频展台.lnk";

    private static readonly string[] AllNames =
        { MainShortcutName, BoardShortcutName, DocCamShortcutName };

    private static readonly Guid ClsidShellLink = new("00021401-0000-0000-C000-000000000046");
    private static readonly Guid IidShellLinkW = new("000214F9-0000-0000-C000-000000000046");
    private static readonly Guid IidPersistFile = new("0000010B-0000-0000-C000-000000000046");
    private const uint CLSCTX_INPROC_SERVER = 1;

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoCreateInstance(
        ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext, ref Guid riid, out IntPtr ppv);

    /// <summary>桌面目录：优先传参（单测用临时目录），否则系统的 DesktopDirectory。</summary>
    private static string ResolveDesktopDir(string desktopDir)
    {
        if (!string.IsNullOrWhiteSpace(desktopDir)) return desktopDir;
        try
        {
            string d = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(d))
                d = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            return d ?? "";
        }
        catch
        {
            return "";
        }
    }

    /// <summary>3 个快捷方式是否都在指定桌面目录（默认真实桌面）且非空。</summary>
    public static bool AreAllPresent(string desktopDir = null)
    {
        string desktop = ResolveDesktopDir(desktopDir);
        if (string.IsNullOrEmpty(desktop)) return false;
        try
        {
            foreach (string name in AllNames)
            {
                string path = Path.Combine(desktop, name);
                if (!File.Exists(path)) return false;
                if (new FileInfo(path).Length <= 0) return false;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>在桌面创建 3 个快捷方式（已存在会被覆盖）。</summary>
    public static bool CreateAll(string exePath, out string error, string desktopDir = null)
    {
        error = null;
        if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
        {
            error = "找不到 InkTeach.exe";
            return false;
        }
        string desktop = ResolveDesktopDir(desktopDir);
        if (string.IsNullOrEmpty(desktop))
        {
            error = "找不到桌面目录";
            return false;
        }

        try
        {
            Directory.CreateDirectory(desktop);
            string exeDir = Path.GetDirectoryName(exePath) ?? "";
            string boardIcon = Path.Combine(exeDir, "assets", "InkTeach-Board.ico");
            if (!File.Exists(boardIcon)) boardIcon = exePath;
            string docCamIcon = Path.Combine(exeDir, "assets", "InkTeach-DocCam.ico");
            if (!File.Exists(docCamIcon)) docCamIcon = exePath;

            if (!TryCreateOne(Path.Combine(desktop, MainShortcutName),
                    exePath, "", exeDir, exePath, "InkTeach", out error))
                return false;
            if (!TryCreateOne(Path.Combine(desktop, BoardShortcutName),
                    exePath, "--board", exeDir, boardIcon, "InkTeach 白板", out error))
                return false;
            if (!TryCreateOne(Path.Combine(desktop, DocCamShortcutName),
                    exePath, "--doccam", exeDir, docCamIcon, "InkTeach 视频展台", out error))
                return false;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>从桌面移除这 3 个快捷方式（不存在的跳过）。</summary>
    public static bool RemoveAll(out string error, string desktopDir = null)
    {
        error = null;
        string desktop = ResolveDesktopDir(desktopDir);
        if (string.IsNullOrEmpty(desktop))
        {
            error = "找不到桌面目录";
            return false;
        }
        try
        {
            foreach (string name in AllNames)
            {
                string path = Path.Combine(desktop, name);
                if (File.Exists(path)) File.Delete(path);
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static unsafe bool TryCreateOne(
        string lnkPath, string target, string args, string workingDir, string iconPath,
        string description, out string error)
    {
        error = null;
        IntPtr link = IntPtr.Zero;
        IntPtr persist = IntPtr.Zero;
        try
        {
            Guid clsid = ClsidShellLink;
            Guid iidLink = IidShellLinkW;
            int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_INPROC_SERVER, ref iidLink, out link);
            if (hr != 0 || link == IntPtr.Zero)
            {
                error = $"创建快捷方式对象失败（hr=0x{hr:X8}）";
                return false;
            }

            // IShellLinkW vtable：7 SetDescription / 9 SetWorkingDirectory / 11 SetArguments /
            // 17 SetIconLocation / 20 SetPath。
            var setDescription = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)(*(void***)link)[7];
            var setWorkingDir = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)(*(void***)link)[9];
            var setArguments = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)(*(void***)link)[11];
            var setIcon = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int>)(*(void***)link)[17];
            var setPath = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)(*(void***)link)[20];

            IntPtr pTarget = Marshal.StringToHGlobalUni(target ?? "");
            IntPtr pArgs = Marshal.StringToHGlobalUni(args ?? "");
            IntPtr pWork = Marshal.StringToHGlobalUni(workingDir ?? "");
            IntPtr pIcon = Marshal.StringToHGlobalUni(iconPath ?? "");
            IntPtr pDesc = Marshal.StringToHGlobalUni(description ?? "");
            try
            {
                hr = setPath(link, pTarget);
                if (hr != 0) { error = $"设置目标失败（hr=0x{hr:X8}）"; return false; }
                hr = setArguments(link, pArgs);
                if (hr != 0) { error = $"设置参数失败（hr=0x{hr:X8}）"; return false; }
                hr = setWorkingDir(link, pWork);
                if (hr != 0) { error = $"设置工作目录失败（hr=0x{hr:X8}）"; return false; }
                hr = setIcon(link, pIcon, 0);
                if (hr != 0) { error = $"设置图标失败（hr=0x{hr:X8}）"; return false; }
                hr = setDescription(link, pDesc);
                if (hr != 0) { error = $"设置说明失败（hr=0x{hr:X8}）"; return false; }
            }
            finally
            {
                Marshal.FreeHGlobal(pTarget);
                Marshal.FreeHGlobal(pArgs);
                Marshal.FreeHGlobal(pWork);
                Marshal.FreeHGlobal(pIcon);
                Marshal.FreeHGlobal(pDesc);
            }

            Guid iidPersist = IidPersistFile;
            var queryInterface = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)(*(void***)link)[0];
            hr = queryInterface(link, &iidPersist, &persist);
            if (hr != 0 || persist == IntPtr.Zero)
            {
                error = $"获取 IPersistFile 失败（hr=0x{hr:X8}）";
                return false;
            }

            // IPersistFile vtable 第 6 格 Save(LPCOLESTR pszFileName, BOOL fRemember)。
            IntPtr pLnk = Marshal.StringToHGlobalUni(lnkPath ?? "");
            try
            {
                var save = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int>)(*(void***)persist)[6];
                hr = save(persist, pLnk, 1);
                if (hr != 0)
                {
                    error = $"写入快捷方式失败（hr=0x{hr:X8}）";
                    return false;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(pLnk);
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            if (persist != IntPtr.Zero)
            {
                var releasePersist = (delegate* unmanaged[Stdcall]<IntPtr, uint>)(*(void***)persist)[2];
                releasePersist(persist);
            }
            if (link != IntPtr.Zero)
            {
                var releaseLink = (delegate* unmanaged[Stdcall]<IntPtr, uint>)(*(void***)link)[2];
                releaseLink(link);
            }
        }
    }
}
