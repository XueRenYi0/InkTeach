// [职责] 自动更新目录安全判定（系统高危目录/白名单文件识别）、旧 .old-* 备份个人文件抢救与资源管理器刷新。
// [测试] --unittest UpdateSafety / --updatetest

using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace InkEngine;

internal static class UpdateSafety
{
    public readonly record struct RescueResult(int RescuedCount, int FailedCount, int PreservedBackupCount);

    private static readonly HashSet<string> KnownAppDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        "assets", "plugins", "使用说明", "pdfium-licenses", "runtimes",
        "zh-Hans", "zh-CN", "ja", "ko", "de", "fr", "es", "pt-BR", "ru", "it",
    };

    private static readonly HashSet<string> KnownAppFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "InkTeach.exe", "InkTeach.dll", "InkTeach.pdb", "InkTeach.deps.json", "InkTeach.runtimeconfig.json",
        "InkTeachProfileEditor.exe", "InkTeachProfileEditor.dll", "InkTeachProfileEditor.pdb",
        "InkTeachProfileEditor.deps.json", "InkTeachProfileEditor.runtimeconfig.json",
        "InkEngine.dll", "InkEngine.pdb", "InkUi.dll", "InkUi.pdb", "InkLocalization.dll", "InkLocalization.pdb",
        "pdfium.dll", "libSkiaSharp.dll",
        "LICENSE", "LICENSE.txt", "PRIVACY.md", "THIRD-PARTY-NOTICES.md", "README.md", "README.txt",
    };

    private static readonly HashSet<string> ProtectedLeafNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Desktop", "桌面", "Downloads", "下载", "Documents", "文档",
    };

    private static readonly Regex OldSuffixChain = new(@"(\.old-\d{8}-\d{6})+$", RegexOptions.IgnoreCase);

    /// <summary>系统/用户共享高危目录：自动更新及其清理绝不能改名或删除这些目录。</summary>
    public static bool IsProtectedSystemDir(string dirPath)
    {
        string full;
        try
        {
            if (string.IsNullOrWhiteSpace(dirPath)) return true;
            full = Path.GetFullPath(dirPath).TrimEnd('\\', '/');
            if (full.Length == 0) return true;
        }
        catch { return true; }

        try
        {
            string root = Path.GetPathRoot(full)?.TrimEnd('\\', '/');
            if (!string.IsNullOrEmpty(root) && string.Equals(root, full, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        catch { return true; }

        foreach (string p in ProtectedDirs())
        {
            if (string.Equals(p, full, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        try
        {
            string leaf = Path.GetFileName(full);
            if (!string.IsNullOrEmpty(leaf) && ProtectedLeafNames.Contains(leaf))
                return true;
        }
        catch { return true; }

        return false;
    }

    private static List<string> ProtectedDirs()
    {
        var list = new List<string>();
        void Add(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return;
            try
            {
                string n = Path.GetFullPath(p).TrimEnd('\\', '/');
                if (n.Length > 0) list.Add(n);
            }
            catch { /* 有意忽略：单个特殊目录拿不到不影响其它判定 */ }
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        Add(Environment.GetFolderPath(Environment.SpecialFolder.Desktop));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments));
        Add(userProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
            Add(Path.Combine(userProfile, "Downloads"));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles));
        Add(localAppData);
        Add(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
        if (!string.IsNullOrWhiteSpace(localAppData))
            Add(Path.Combine(localAppData, "Programs"));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.System));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.Programs));
        try { Add(Path.GetTempPath()); } catch { /* 有意忽略 */ }
        return list;
    }

    /// <summary>严格白名单：只有 InkTeach 各版本曾分发过的文件/子目录才算本软件内容，其余一律视为用户数据。</summary>
    public static bool IsKnownAppEntry(string entryName, bool isDirectory)
    {
        if (string.IsNullOrEmpty(entryName)) return false;
        if (isDirectory) return KnownAppDirs.Contains(entryName);
        if (KnownAppFiles.Contains(entryName)) return true;

        if (entryName.StartsWith("unins", StringComparison.OrdinalIgnoreCase))
        {
            string ext = Path.GetExtension(entryName);
            if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".dat", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".msg", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        if (entryName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            && (entryName.StartsWith("Vortice.", StringComparison.OrdinalIgnoreCase)
                || entryName.StartsWith("SharpGen.", StringComparison.OrdinalIgnoreCase)))
            return true;

        return false;
    }

    /// <summary>列出目录顶层所有“非本软件”的条目（用户个人文件或自建目录）。枚举失败向上抛。</summary>
    public static List<(string FullPath, string Name, bool IsDirectory)> FindNonAppEntries(string dirPath)
    {
        var list = new List<(string FullPath, string Name, bool IsDirectory)>();
        foreach (string d in Directory.EnumerateDirectories(dirPath))
        {
            string name = Path.GetFileName(d);
            if (!IsKnownAppEntry(name, true))
                list.Add((Path.GetFullPath(d), name, true));
        }
        foreach (string f in Directory.EnumerateFiles(dirPath))
        {
            string name = Path.GetFileName(f);
            if (!IsKnownAppEntry(name, false))
                list.Add((Path.GetFullPath(f), name, false));
        }
        return list;
    }

    public static bool TryFindNonAppEntries(string dirPath,
        out List<(string FullPath, string Name, bool IsDirectory)> entries)
    {
        try
        {
            entries = FindNonAppEntries(dirPath);
            return true;
        }
        catch
        {
            entries = new List<(string FullPath, string Name, bool IsDirectory)>();
            return false;
        }
    }

    /// <summary>找到与当前程序目录同源、且确为本软件备份的旧 .old-* 目录（绝不匹配无关兄弟目录）。</summary>
    public static List<string> FindMatchingOldBackups(string currentAppDir)
    {
        var list = new List<string>();
        try
        {
            if (string.IsNullOrWhiteSpace(currentAppDir)) return list;
            string current = Path.GetFullPath(currentAppDir).TrimEnd('\\', '/');
            string parent = Path.GetDirectoryName(current);
            if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent)) return list;
            string leaf = Path.GetFileName(current);
            string baseLeaf = OldSuffixChain.Replace(leaf, "");

            foreach (string d in Directory.EnumerateDirectories(parent))
            {
                string full = Path.GetFullPath(d).TrimEnd('\\', '/');
                if (string.Equals(full, current, StringComparison.OrdinalIgnoreCase))
                    continue;
                string name = Path.GetFileName(full);
                bool nameMatch = name.StartsWith(baseLeaf + ".old-", StringComparison.OrdinalIgnoreCase);
                if (!nameMatch && baseLeaf.StartsWith("InkTeach", StringComparison.OrdinalIgnoreCase))
                    nameMatch = name.StartsWith("InkTeach", StringComparison.OrdinalIgnoreCase)
                                && name.Contains(".old-", StringComparison.OrdinalIgnoreCase);
                if (!nameMatch) continue;
                if (!File.Exists(Path.Combine(full, "InkTeach.exe"))) continue;
                list.Add(full);
            }
        }
        catch { /* 有意忽略：枚举失败时按“没有候选”处理 */ }
        return list;
    }

    /// <summary>
    /// 旧版本换壳脚本可能已经把桌面/混放目录改名为 &lt;Dir&gt;.old-*。新版本一启动就把其中
    /// 非本软件的个人文件搬回当前目录；冲突不覆盖，搬不干净就保留整个旧备份绝不删除。
    /// </summary>
    public static RescueResult RescueUserFilesFromOldBackups(string appDir = null)
    {
        int rescued = 0, failed = 0, preserved = 0;
        try
        {
            appDir ??= Path.GetDirectoryName(Environment.ProcessPath ?? "");
            if (string.IsNullOrWhiteSpace(appDir)) return default;
            string current = Path.GetFullPath(appDir).TrimEnd('\\', '/');

            foreach (string backupDir in FindMatchingOldBackups(current))
            {
                if (!TryFindNonAppEntries(backupDir, out var nonApp))
                {
                    preserved++;
                    Console.WriteLine($"自动更新：保留旧备份目录 {backupDir}（无法读取内容，跳过自动清理）");
                    continue;
                }
                if (nonApp.Count == 0)
                    continue;   // 纯软件备份，交给 CleanupOldBackups 处理

                int localFailed = 0;
                foreach (var (srcPath, name, isDir) in nonApp)
                {
                    string dstPath = Path.Combine(current, name);
                    if (!isDir && name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                    {
                        if (File.Exists(dstPath)) continue;   // 当前目录已有 desktop.ini，静默跳过
                    }
                    if (File.Exists(dstPath) || Directory.Exists(dstPath))
                    {
                        localFailed++;
                        failed++;
                        Console.WriteLine($"自动更新：保留旧备份目录 {backupDir}（冲突条目 {name} 未覆盖）");
                        continue;
                    }
                    try
                    {
                        if (isDir) Directory.Move(srcPath, dstPath);
                        else File.Move(srcPath, dstPath);
                        rescued++;
                    }
                    catch (Exception ex)
                    {
                        localFailed++;
                        failed++;
                        Console.WriteLine($"自动更新：保留旧备份目录 {backupDir}（条目 {name} 搬回失败：{ex.Message}）");
                    }
                }

                bool hasRemaining = false;
                if (!TryFindNonAppEntries(backupDir, out var remaining))
                {
                    hasRemaining = true;
                }
                else
                {
                    bool currentHasDesktopIni = File.Exists(Path.Combine(current, "desktop.ini"));
                    foreach (var (_, name, isDir) in remaining)
                    {
                        if (!isDir && name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) && currentHasDesktopIni)
                            continue;
                        hasRemaining = true;
                        break;
                    }
                }
                if (hasRemaining || localFailed > 0)
                {
                    preserved++;
                    Console.WriteLine($"自动更新：保留旧备份目录 {backupDir}（仍含非本软件文件，严禁自动删除）");
                }
            }
        }
        catch (Exception ex)
        {
            preserved++;
            Console.WriteLine("自动更新安全保护：抢救旧备份个人文件异常：" + ex.Message);
        }
        return new RescueResult(rescued, failed, preserved);
    }

    /// <summary>二次安全闸门：删除旧备份前逐个校验，含任何非本软件文件就拒绝删除。</summary>
    public static bool IsSafeToDeleteOldBackup(string backupDir, string currentAppDir)
    {
        if (IsProtectedSystemDir(backupDir)) return false;
        if (!TryFindNonAppEntries(backupDir, out var nonApp)) return false;
        bool currentHasDesktopIni = !string.IsNullOrWhiteSpace(currentAppDir)
                                    && File.Exists(Path.Combine(currentAppDir, "desktop.ini"));
        foreach (var (_, name, isDir) in nonApp)
        {
            if (!isDir && name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) && currentHasDesktopIni)
                continue;
            return false;
        }
        return true;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, string dwItem1, IntPtr dwItem2);

    /// <summary>通知资源管理器目录内容已更新（找回的桌面/文件夹文件立刻刷新）。</summary>
    public static void NotifyShellDirectoryUpdated(string dirPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dirPath)) return;
            SHChangeNotify(0x00001000 /* SHCNE_UPDATEDIR */, 0x0005 /* SHCNF_PATHW */, dirPath, IntPtr.Zero);
        }
        catch { /* 有意忽略：刷新失败不影响主流程 */ }
    }
}
