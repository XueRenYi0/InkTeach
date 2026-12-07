// [职责] 插件版本归一化、更新判断与宿主兼容校验（旧 pdfium 的 migrated 清单也在这里兜底）。
// [测试] --unittest Plugin
// [边界] 只读清单/入口文件版本，不下载、不写盘；目录选择由 PluginPaths 负责。

using System.Diagnostics;
using InkPlugin.Sdk;

namespace InkEngine;

internal static class PluginVersioning
{
    /// <summary>第一个带 PluginVersion 的发布基线；旧清单内容一致时按它归一化。</summary>
    public const string LegacyBaseline = "1.0.0";

    /// <summary>入口文件里能读到的版本优先于清单里的非数字版本（例如 migrated）。</summary>
    public static string EffectiveContentVersion(PluginManifestItem manifest, string pluginDir)
    {
        if (manifest == null) return "";
        string version = (manifest.Version ?? "").Trim();
        if (IsNumericVersion(version)) return version;

        string fileVersion = ReadEntryFileVersion(manifest, pluginDir);
        return IsNumericVersion(fileVersion) ? fileVersion : version;
    }

    /// <summary>旧清单没有 PluginVersion：有可读内容版本时按第一个发布基线 1.0.0 归一化。</summary>
    public static string EffectiveInstalledPluginVersion(InstalledPluginInfo installed)
    {
        if (installed?.Manifest == null) return "";
        string own = (installed.Manifest.PluginVersion ?? "").Trim();
        if (!string.IsNullOrEmpty(own)) return own;

        string installedContent = EffectiveContentVersion(installed.Manifest, installed.Directory);
        return IsNumericVersion(installedContent) ? LegacyBaseline : "";
    }

    /// <summary>
    /// 更新判断：先比插件版本，插件版本相同再比内容/引擎版本；旧清单回退到内容版本。
    /// 已安装插件版本更高时返回 false，避免降级。
    /// </summary>
    public static bool IsUpdateAvailable(PluginManifestItem catalog, InstalledPluginInfo installed)
    {
        if (catalog == null || installed?.Manifest == null) return false;

        string installedContent = EffectiveContentVersion(installed.Manifest, installed.Directory);
        int contentCmp = UpdateFeed.CompareVersions(catalog.Version, installedContent);
        if (contentCmp < 0) return false;          // 已安装内容更新，不降级
        bool contentNewer = contentCmp > 0;

        string installedPlugin = EffectiveInstalledPluginVersion(installed);
        string catalogPlugin = (catalog.PluginVersion ?? "").Trim();
        if (!string.IsNullOrEmpty(catalogPlugin) && !string.IsNullOrEmpty(installedPlugin))
        {
            int pluginCmp = UpdateFeed.CompareVersions(catalogPlugin, installedPlugin);
            if (pluginCmp != 0) return pluginCmp > 0;
            return contentNewer;
        }
        return contentNewer;
    }

    /// <summary>两个已安装副本谁更优：内容版本高者优先，同内容版本时有 PluginVersion 者优先，最后便携优先。</summary>
    public static int CompareCandidates(InstalledPluginInfo a, InstalledPluginInfo b)
    {
        if (ReferenceEquals(a, b)) return 0;
        if (a == null) return -1;
        if (b == null) return 1;

        int cmp = UpdateFeed.CompareVersions(
            EffectiveContentVersion(a.Manifest, a.Directory),
            EffectiveContentVersion(b.Manifest, b.Directory));
        if (cmp != 0) return cmp;

        string ap = (a.Manifest?.PluginVersion ?? "").Trim();
        string bp = (b.Manifest?.PluginVersion ?? "").Trim();
        bool aHas = !string.IsNullOrEmpty(ap);
        bool bHas = !string.IsNullOrEmpty(bp);
        if (aHas != bHas) return aHas ? 1 : -1;
        if (aHas)
        {
            cmp = UpdateFeed.CompareVersions(ap, bp);
            if (cmp != 0) return cmp;
        }

        if (a.IsPortable != b.IsPortable) return a.IsPortable ? 1 : -1;
        return 0;
    }

    /// <summary>宿主版本兼容：格式非法时 fail-open，避免旧清单写错导致整个插件不可用。</summary>
    public static bool IsHostCompatible(string minHostVersion, out string currentVersion)
    {
        currentVersion = UpdateFeed.CurrentVersion;
        string min = (minHostVersion ?? "").Trim();
        if (min.Length > 1 && (min[0] == 'v' || min[0] == 'V')) min = min[1..].Trim();
        if (min.Length == 0 || !IsNumericVersion(min)) return true;
        if (string.IsNullOrWhiteSpace(currentVersion)) return true;   // 版本读不出来时不要误伤全部插件
        return UpdateFeed.CompareVersions(currentVersion, min) >= 0;
    }

    /// <summary>目录项的显示版本：有 PluginVersion 用插件版本，否则用内容版本。</summary>
    public static string Label(PluginManifestItem manifest)
    {
        if (manifest == null) return "";
        string plugin = (manifest.PluginVersion ?? "").Trim();
        string content = (manifest.Version ?? "").Trim();
        if (!string.IsNullOrEmpty(plugin))
            return SameVersion(plugin, content) ? $"v{plugin}" : $"v{plugin} · 引擎 {content}";
        return $"v{content}";
    }

    /// <summary>已安装副本的显示版本（旧清单按 1.0.0 基线）。</summary>
    public static string InstalledLabel(InstalledPluginInfo installed)
    {
        if (installed?.Manifest == null) return "";
        string plugin = EffectiveInstalledPluginVersion(installed);
        string content = EffectiveContentVersion(installed.Manifest, installed.Directory);
        if (!string.IsNullOrEmpty(plugin))
            return SameVersion(plugin, content) ? $"v{plugin}" : $"v{plugin} · 引擎 {content}";
        return $"v{content}";
    }

    public static bool SameVersion(string a, string b)
        => UpdateFeed.CompareVersions(a, b) == 0;

    private static bool IsNumericVersion(string version)
    {
        if (string.IsNullOrWhiteSpace(version)) return false;
        int digits = 0;
        foreach (char c in version)
        {
            if (char.IsAsciiDigit(c)) { digits++; continue; }
            if (c == '.') continue;
            return false;
        }
        return digits > 0;
    }

    private static string ReadEntryFileVersion(PluginManifestItem manifest, string pluginDir)
    {
        if (string.IsNullOrWhiteSpace(manifest?.Entry) || string.IsNullOrWhiteSpace(pluginDir))
            return "";
        try
        {
            string entry = PluginPaths.ResolveSafeChild(pluginDir, manifest.Entry);
            if (entry == null || !File.Exists(entry)) return "";
            string version = FileVersionInfo.GetVersionInfo(entry).FileVersion;
            return (version ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }
}
