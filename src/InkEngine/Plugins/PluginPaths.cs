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
///   1. 便携目录：<c>&lt;InkTeach.exe 同级&gt;\plugins\</c>（绿色版 U 盘便携，优先）
///   2. 用户目录：<c>%LOCALAPPDATA%\InkTeach\plugins\</c>（免 UAC、主程序更新不丢）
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

    /// <summary>查找已安装插件的入口文件完整路径；便携目录优先于用户目录。</summary>
    public static string FindInstalledEntry(string pluginId, string entryRelativePath)
    {
        if (!IsValidPluginId(pluginId) || string.IsNullOrWhiteSpace(entryRelativePath))
            return null;

        string portable = ResolveSafeChild(Path.Combine(PortablePluginsDir, pluginId), entryRelativePath);
        if (portable != null && File.Exists(portable)) return portable;

        string user = ResolveSafeChild(Path.Combine(UserPluginsDir, pluginId), entryRelativePath);
        if (user != null && File.Exists(user)) return user;

        return null;
    }

    /// <summary>扫描两个目录中的已安装插件（读取各目录内的 plugin.json）。</summary>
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

            string manifestPath = Path.Combine(dir, "plugin.json");
            if (!File.Exists(manifestPath)) continue;

            try
            {
                string json = File.ReadAllText(manifestPath);
                var item = JsonSerializer.Deserialize(json, PluginJsonContext.Default.PluginManifestItem);
                if (item == null || !IsValidPluginId(item.Id)) continue;
                if (!string.IsNullOrEmpty(item.Entry))
                {
                    string entryPath = ResolveSafeChild(dir, item.Entry);
                    if (entryPath == null || !File.Exists(entryPath)) continue;
                }
                result[item.Id] = new InstalledPluginInfo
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
            }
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
