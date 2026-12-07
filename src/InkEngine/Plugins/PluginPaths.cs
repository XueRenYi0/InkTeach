// [职责] 插件双目录发现（便携目录优先 + 用户目录）与路径安全校验。
// [测试] --unittest PluginPaths

using System.Text.Json;
using InkPlugin.Sdk;

namespace InkEngine;

internal sealed class InstalledPluginInfo
{
    public string Id { get; init; } = "";
    public string Directory { get; init; } = "";
    public bool IsPortable { get; init; }
    public PluginManifestItem Manifest { get; init; } = new();
}

/// <summary>
/// 插件双目录查找与安装目录管理：
///   1. 便携目录：<c>&lt;InkTeach.exe 同级&gt;\plugins\</c>（绿色版 U 盘便携；同版本优先）
///   2. 用户目录：<c>%LOCALAPPDATA%\InkTeach\plugins\</c>（免 UAC、主程序更新不丢）
/// 两个目录都有时按内容版本取高者，避免旧便携版压住新用户版。
/// </summary>
internal static class PluginPaths
{
    /// <summary>自检/单元测试隔离用：覆写用户插件根目录。</summary>
    public static string UserPluginsDirOverride;

    /// <summary>自检/单元测试隔离用：覆写便携插件根目录。</summary>
    public static string PortablePluginsDirOverride;

    public static string UserPluginsDir => UserPluginsDirOverride
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "InkTeach", "plugins");

    public static string PortablePluginsDir => PortablePluginsDirOverride
        ?? Path.Combine(AppContext.BaseDirectory, "plugins");

    public static bool IsValidPluginId(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 64) return false;
        foreach (char c in id)
        {
            bool ok = (c >= 'a' && c <= 'z')
                   || (c >= 'A' && c <= 'Z')
                   || (c >= '0' && c <= '9')
                   || c == '-' || c == '_' || c == '.';
            if (!ok) return false;
        }
        return !id.Contains("..");
    }

    public static string GetUserPluginDir(string pluginId)
        => IsValidPluginId(pluginId) ? Path.Combine(UserPluginsDir, pluginId) : null;

    public static string GetPortablePluginDir(string pluginId)
        => IsValidPluginId(pluginId) ? Path.Combine(PortablePluginsDir, pluginId) : null;

    /// <summary>查找已安装插件的入口文件完整路径；和扫描/加载共用同一个“生效副本”。</summary>
    public static string FindInstalledEntry(string pluginId, string entryRelativePath)
    {
        if (!IsValidPluginId(pluginId) || string.IsNullOrWhiteSpace(entryRelativePath))
            return null;

        string active = ResolveInstalledDir(pluginId);
        if (string.IsNullOrEmpty(active)) return null;

        string entry = ResolveSafeChild(active, entryRelativePath);
        return entry != null && File.Exists(entry) ? entry : null;
    }

    /// <summary>当前生效的插件目录：内容版本高者优先，同版本便携目录优先。</summary>
    public static string ResolveInstalledDir(string pluginId)
    {
        if (!IsValidPluginId(pluginId)) return null;
        return ScanInstalled().TryGetValue(pluginId, out var info) ? info.Directory : null;
    }

    /// <summary>
    /// 安装/更新目标：优先写当前生效目录；没有有效副本时，坏掉的便携目录也就地修，
    /// 否则写用户目录。这样更新不会出现“写用户目录、跑便携目录”的错位。
    /// </summary>
    public static string GetInstallTargetDir(string pluginId)
    {
        if (!IsValidPluginId(pluginId)) return null;
        string active = ResolveInstalledDir(pluginId);
        if (!string.IsNullOrEmpty(active)) return active;

        string portable = GetPortablePluginDir(pluginId);
        if (portable != null && Directory.Exists(portable)) return portable;

        return GetUserPluginDir(pluginId);
    }

    /// <summary>
    /// 启动时恢复“旧目录已移走、新目录还没就位”的中断安装。
    /// 备份名格式 .old-&lt;id&gt;-&lt;8hex&gt;；目标已存在时不动（说明替换已完成）。
    /// </summary>
    public static int RecoverInterruptedSwaps()
    {
        int restored = 0;
        restored += RecoverRoot(UserPluginsDir);
        restored += RecoverRoot(PortablePluginsDir);
        return restored;
    }

    private static int RecoverRoot(string root)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return 0;
        int restored = 0;
        string[] dirs;
        try { dirs = Directory.GetDirectories(root, ".old-*", SearchOption.TopDirectoryOnly); }
        catch { return 0; }

        foreach (string dir in dirs)
        {
            string name = Path.GetFileName(dir);
            int dash = name.LastIndexOf('-');
            if (dash <= 5) continue;
            string id = name[5..dash];
            if (!IsValidPluginId(id)) continue;

            string target = Path.Combine(root, id);
            if (Directory.Exists(target)) continue;
            if (!File.Exists(Path.Combine(dir, "plugin.json"))) continue;

            try
            {
                Directory.Move(dir, target);
                restored++;
            }
            catch
            {
                /* 有意忽略：恢复失败保留备份，下一次启动再试 */
            }
        }
        return restored;
    }

    /// <summary>扫描两个目录中的已安装插件（读取各目录内的 plugin.json）；同一个 id 只保留最优副本。</summary>
    public static Dictionary<string, InstalledPluginInfo> ScanInstalled()
    {
        var result = new Dictionary<string, InstalledPluginInfo>(StringComparer.OrdinalIgnoreCase);
        ScanRoot(UserPluginsDir, isPortable: false, result);
        ScanRoot(PortablePluginsDir, isPortable: true, result);
        return result;
    }

    private static void ScanRoot(
        string rootDir,
        bool isPortable,
        Dictionary<string, InstalledPluginInfo> result)
    {
        if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir)) return;
        string[] dirs;
        try { dirs = Directory.GetDirectories(rootDir); }
        catch { /* 有意忽略：目录权限/瞬时状态不影响启动 */ return; }

        foreach (string dir in dirs)
        {
            string folderName = Path.GetFileName(dir);
            if (folderName.StartsWith(".", StringComparison.Ordinal)) continue;

            var candidate = TryReadInstalled(dir, isPortable);
            if (candidate == null) continue;

            if (!result.TryGetValue(candidate.Id, out var existing)
                || PluginVersioning.CompareCandidates(candidate, existing) > 0)
            {
                result[candidate.Id] = candidate;
            }
        }
    }

    private static InstalledPluginInfo TryReadInstalled(string dir, bool isPortable)
    {
        string manifestPath = Path.Combine(dir, "plugin.json");
        if (!File.Exists(manifestPath)) return null;

        try
        {
            string json = File.ReadAllText(manifestPath);
            var item = JsonSerializer.Deserialize(json, PluginJsonContext.Default.PluginManifestItem);
            if (item == null || !IsValidPluginId(item.Id)) return null;
            if (!string.IsNullOrEmpty(item.Entry))
            {
                string entryPath = ResolveSafeChild(dir, item.Entry);
                if (entryPath == null || !File.Exists(entryPath)) return null;
            }
            return new InstalledPluginInfo
            {
                Id = item.Id,
                Directory = dir,
                IsPortable = isPortable,
                Manifest = item,
            };
        }
        catch
        {
            /* 有意忽略：损坏的单个插件元数据跳过，不阻断其余插件扫描 */
            return null;
        }
    }

    /// <summary>判断目录是否位于指定根目录下（用于区分便携/用户目录）。</summary>
    public static bool IsUnder(string dir, string rootDir)
    {
        if (string.IsNullOrWhiteSpace(dir) || string.IsNullOrWhiteSpace(rootDir)) return false;
        try
        {
            string rootFull = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                            + Path.DirectorySeparatorChar;
            string dirFull = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                           + Path.DirectorySeparatorChar;
            return dirFull.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>校验相对路径不能逃逸出 <paramref name="rootDir"/>。</summary>
    public static string ResolveSafeChild(string rootDir, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(rootDir) || string.IsNullOrWhiteSpace(relativePath))
            return null;
        try
        {
            string rootFull = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                            + Path.DirectorySeparatorChar;
            string combined = Path.GetFullPath(Path.Combine(rootFull, relativePath.Replace('/', Path.DirectorySeparatorChar)));
            return combined.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) ? combined : null;
        }
        catch
        {
            return null;
        }
    }
}
