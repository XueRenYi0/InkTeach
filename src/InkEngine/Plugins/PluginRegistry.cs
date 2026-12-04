// [职责] 插件清单拉取、SHA-256 校验下载、离线 zip 导入与安全解压卸载。
// [测试] --unittest PluginRegistry

using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using InkPlugin.Sdk;

namespace InkEngine;

internal static class PluginRegistry
{
    private const string RawPluginsUrl =
        "https://raw.githubusercontent.com/XueRenYi0/InkTeach/main/plugins.json";
    private const string GitCodePluginsUrl =
        "https://gitcode.com/api/v5/repos/XueRenYI0/InkTeach-Releases/raw/plugins.json?ref=main";

    private static readonly TimeSpan CatalogTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(3);

    /// <summary>内置官方兜底清单：离线或尚未发布在线清单时仍能展示并走离线包导入。</summary>
    public static List<PluginManifestItem> BuiltinCatalog() => new()
    {
        new PluginManifestItem
        {
            Id = "pdfium",
            Name = "PDF 批注引擎",
            Version = "157.0.8086.0",
            Kind = PluginKind.Component,
            Description = "支持打开、高清渲染与批注 PDF 课件（PDFium 原生组件，按需下载）。",
            MinHostVersion = "10.1.0",
            SizeBytes = 3_760_228,
            Sha256 = "",
            Url = "https://github.com/XueRenYi0/InkTeach/releases/latest/download/inkteach-plugin-pdfium-157.0.8086.0-win-x64.zip",
            CnUrl = "https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/download/v10.1.0/inkteach-plugin-pdfium-157.0.8086.0-win-x64.zip",
            Entry = "pdfium.dll",
            Capabilities = new[] { "pdf.render" },
        },
        new PluginManifestItem
        {
            Id = "ai",
            Name = "AI 助手与公式引擎",
            Version = "1.0.0",
            Kind = PluginKind.Process,
            Description = "支持 AI 题卡识别、LaTeX 公式高清渲染、识别作图与手写优化（按需下载）。",
            MinHostVersion = "10.1.0",
            SizeBytes = 6_210_174,
            Sha256 = "",
            Url = "https://github.com/XueRenYi0/InkTeach/releases/latest/download/inkteach-plugin-ai-1.0.0-win-x64.zip",
            CnUrl = "https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/download/v10.1.0/inkteach-plugin-ai-1.0.0-win-x64.zip",
            Entry = "InkPlugin.Ai.exe",
            Capabilities = new[] { "ai.ocr", "ai.card", "math.render" },
        },
    };

    /// <summary>拉取远端插件目录；全部失败时回退内置清单并返回错误信息。</summary>
    public static List<PluginManifestItem> FetchCatalog(out string error)
    {
        error = null;
        if (!string.IsNullOrWhiteSpace(UpdateFeed.Url))
        {
            string localCatalog = ResolveSiblingPluginsJson(UpdateFeed.Url);
            var custom = TryFetchCatalogFromUrl(localCatalog, useProxy: true, out string err);
            if (custom?.Plugins != null && custom.Plugins.Count > 0)
                return MergeWithBuiltin(custom.Plugins);
            error = err;
            return BuiltinCatalog();
        }

        var sources = BuildCatalogSources();
        var tasks = new List<Task<(PluginCatalog Catalog, string Error)>>(sources.Count);
        foreach (var src in sources)
        {
            var s = src;
            tasks.Add(Task.Run(() =>
            {
                var cat = TryFetchCatalogFromUrl(s.Url, useProxy: !s.NoProxy, out string err);
                return (cat, err);
            }));
        }

        var errs = new List<string>();
        while (tasks.Count > 0)
        {
            var done = Task.WhenAny(tasks).GetAwaiter().GetResult();
            tasks.Remove(done);
            try
            {
                var res = done.GetAwaiter().GetResult();
                if (res.Catalog?.Plugins != null && res.Catalog.Plugins.Count > 0)
                    return MergeWithBuiltin(res.Catalog.Plugins);
                if (!string.IsNullOrEmpty(res.Error)) errs.Add(res.Error);
            }
            catch (Exception ex)
            {
                errs.Add(ex.Message);
            }
        }

        error = errs.Count > 0 ? errs[0] : "无法获取在线插件清单（可离线导入 .zip）";
        return BuiltinCatalog();
    }

    /// <summary>在线下载、SHA-256 校验并安装指定插件到用户插件目录。</summary>
    public static bool DownloadAndInstall(
        PluginManifestItem item,
        Action<string> onProgress,
        out string error)
    {
        error = null;
        if (item == null || !PluginPaths.IsValidPluginId(item.Id))
        {
            error = "无效的插件标识";
            return false;
        }

        var urls = BuildDownloadUrls(item);
        if (urls.Count == 0)
        {
            error = "清单缺少下载地址，请使用「导入离线包 (.zip)」";
            return false;
        }

        string tempDir = Path.Combine(Path.GetTempPath(), "inkteach-plugin-dl");
        Directory.CreateDirectory(tempDir);
        string zipPath = Path.Combine(tempDir, $"{item.Id}-{Guid.NewGuid():N}.zip");

        try
        {
            bool downloaded = false;
            string lastErr = "下载失败";
            foreach (var (url, useProxy) in urls)
            {
                onProgress?.Invoke($"正在下载 {item.Name}…");
                if (TryDownloadFile(url, zipPath, useProxy, onProgress, out lastErr))
                {
                    downloaded = true;
                    break;
                }
            }
            if (!downloaded)
            {
                error = lastErr;
                return false;
            }

            if (!string.IsNullOrWhiteSpace(item.Sha256))
            {
                onProgress?.Invoke("校验安装包完整性…");
                string actual = ComputeSha256(zipPath);
                if (!string.Equals(actual, item.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    error = "SHA-256 校验失败，安装包可能已损坏";
                    return false;
                }
            }

            onProgress?.Invoke("正在解压安装…");
            return InstallZipToUserDir(zipPath, item, out _, out error);
        }
        finally
        {
            try { if (File.Exists(zipPath)) File.Delete(zipPath); }
            catch { /* 有意忽略：临时下载包清理失败不影响结果 */ }
        }
    }

    /// <summary>从本地离线 .zip 导入插件包（zip 内必须包含有效 plugin.json）。</summary>
    public static bool ImportOfflineZip(string zipPath, out string pluginId, out string error)
    {
        pluginId = null;
        error = null;
        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
        {
            error = "找不到指定的离线插件包";
            return false;
        }
        return InstallZipToUserDir(zipPath, expectedItem: null, out pluginId, out error);
    }

    public static bool Uninstall(string pluginId, out string error)
    {
        error = null;
        if (!PluginPaths.IsValidPluginId(pluginId))
        {
            error = "无效的插件标识";
            return false;
        }

        string portableDir = Path.Combine(PluginPaths.PortablePluginsDir, pluginId);
        if (Directory.Exists(portableDir))
        {
            error = "当前为绿色便携插件，请直接删除程序目录下的 plugins 文件夹";
            return false;
        }

        string userDir = PluginPaths.GetUserPluginDir(pluginId);
        if (string.IsNullOrEmpty(userDir) || !Directory.Exists(userDir))
            return true;

        try
        {
            Directory.Delete(userDir, recursive: true);
            return true;
        }
        catch (Exception ex)
        {
            error = "卸载失败（文件可能正被占用）：" + ex.Message;
            return false;
        }
    }

    public static string ComputeSha256(string filePath)
    {
        using var sha = SHA256.Create();
        using var fs = File.OpenRead(filePath);
        byte[] hash = sha.ComputeHash(fs);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static bool InstallZipToUserDir(
        string zipPath,
        PluginManifestItem expectedItem,
        out string pluginId,
        out string error)
    {
        pluginId = null;
        error = null;

        Directory.CreateDirectory(PluginPaths.UserPluginsDir);
        string staging = Path.Combine(PluginPaths.UserPluginsDir, ".staging-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(staging);
            if (!ExtractZipSafely(zipPath, staging, out error))
                return false;

            string manifestPath = Path.Combine(staging, "plugin.json");
            PluginManifestItem manifest = null;
            if (File.Exists(manifestPath))
            {
                string json = File.ReadAllText(manifestPath);
                manifest = JsonSerializer.Deserialize(json, PluginJsonContext.Default.PluginManifestItem);
            }
            else if (expectedItem != null)
            {
                manifest = expectedItem;
                string json = JsonSerializer.Serialize(manifest, PluginJsonContext.Default.PluginManifestItem);
                File.WriteAllText(manifestPath, json);
            }

            if (manifest == null || !PluginPaths.IsValidPluginId(manifest.Id))
            {
                error = "插件包缺少有效的 plugin.json 清单";
                return false;
            }
            if (expectedItem != null && !string.Equals(manifest.Id, expectedItem.Id, StringComparison.OrdinalIgnoreCase))
            {
                error = $"插件包标识不匹配：期望 {expectedItem.Id}，实际 {manifest.Id}";
                return false;
            }
            if (!string.IsNullOrWhiteSpace(manifest.Entry))
            {
                string entry = PluginPaths.ResolveSafeChild(staging, manifest.Entry);
                if (entry == null || !File.Exists(entry))
                {
                    error = $"插件包缺少入口文件：{manifest.Entry}";
                    return false;
                }
            }

            string targetDir = PluginPaths.GetUserPluginDir(manifest.Id);
            if (Directory.Exists(targetDir))
                Directory.Delete(targetDir, recursive: true);
            Directory.Move(staging, targetDir);
            pluginId = manifest.Id;
            return true;
        }
        catch (Exception ex)
        {
            error = "安装插件失败：" + ex.Message;
            return false;
        }
        finally
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
            catch { /* 有意忽略：临时解压目录清理失败不影响结果 */ }
        }
    }

    private static bool ExtractZipSafely(string zipPath, string destDir, out string error)
    {
        error = null;
        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name) && (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\")))
                {
                    string subDir = PluginPaths.ResolveSafeChild(destDir, entry.FullName);
                    if (subDir == null) { error = "插件包包含非法目录路径"; return false; }
                    Directory.CreateDirectory(subDir);
                    continue;
                }

                string destFile = PluginPaths.ResolveSafeChild(destDir, entry.FullName);
                if (destFile == null)
                {
                    error = $"插件包包含越界路径：{entry.FullName}";
                    return false;
                }
                string parent = Path.GetDirectoryName(destFile);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                entry.ExtractToFile(destFile, overwrite: true);
            }
            return true;
        }
        catch (Exception ex)
        {
            error = "解压插件包失败：" + ex.Message;
            return false;
        }
    }

    private static List<PluginManifestItem> MergeWithBuiltin(List<PluginManifestItem> remote)
    {
        var merged = new List<PluginManifestItem>(remote.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in remote)
        {
            if (item != null && PluginPaths.IsValidPluginId(item.Id) && seen.Add(item.Id))
                merged.Add(item);
        }
        foreach (var b in BuiltinCatalog())
        {
            if (seen.Add(b.Id)) merged.Add(b);
        }
        return merged;
    }

    private static PluginCatalog TryFetchCatalogFromUrl(string url, bool useProxy, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(url)) { error = "空地址"; return null; }
        try
        {
            if (File.Exists(url))
            {
                string localJson = File.ReadAllText(url);
                return JsonSerializer.Deserialize(localJson, PluginJsonContext.Default.PluginCatalog);
            }
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                error = "未找到本地清单：" + url;
                return null;
            }

            using var http = useProxy
                ? new HttpClient { Timeout = CatalogTimeout }
                : new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = CatalogTimeout };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("InkTeach-plugin/" + UpdateFeed.CurrentVersion);
            string json = http.GetStringAsync(url).GetAwaiter().GetResult();
            return JsonSerializer.Deserialize(json, PluginJsonContext.Default.PluginCatalog);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    private static bool TryDownloadFile(
        string url,
        string destPath,
        bool useProxy,
        Action<string> onProgress,
        out string error)
    {
        error = null;
        try
        {
            if (File.Exists(url))
            {
                File.Copy(url, destPath, overwrite: true);
                return true;
            }
            using var http = useProxy
                ? new HttpClient { Timeout = DownloadTimeout }
                : new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = DownloadTimeout };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("InkTeach-plugin/" + UpdateFeed.CurrentVersion);
            using var resp = http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            if (!resp.IsSuccessStatusCode)
            {
                error = $"HTTP {(int)resp.StatusCode}";
                return false;
            }

            long total = resp.Content.Headers.ContentLength ?? -1;
            using var src = resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult();
            using var dst = File.Create(destPath);
            byte[] buf = new byte[65536];
            long readSum = 0;
            int lastPct = -1;
            int n;
            while ((n = src.Read(buf, 0, buf.Length)) > 0)
            {
                dst.Write(buf, 0, n);
                readSum += n;
                if (total > 0)
                {
                    int pct = (int)(readSum * 100 / total);
                    if (pct != lastPct && pct % 10 == 0)
                    {
                        lastPct = pct;
                        onProgress?.Invoke($"正在下载 {pct}%…");
                    }
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static List<(string Url, bool NoProxy)> BuildCatalogSources()
    {
        var list = new List<(string Url, bool NoProxy)>
        {
            ("https://gh-proxy.com/" + RawPluginsUrl, true),
            ("https://ghfast.top/" + RawPluginsUrl, true),
            (GitCodePluginsUrl, true),
            (RawPluginsUrl, false),
            ("https://cdn.jsdelivr.net/gh/XueRenYi0/InkTeach@main/plugins.json", true),
        };
        return list;
    }

    private static List<(string Url, bool UseProxy)> BuildDownloadUrls(PluginManifestItem item)
    {
        var list = new List<(string Url, bool UseProxy)>();
        if (!string.IsNullOrWhiteSpace(item.CnUrl))
            list.Add((item.CnUrl, false));
        if (!string.IsNullOrWhiteSpace(item.Url))
        {
            if (item.Url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
            {
                list.Add((UpdateFeed.RewriteZipUrl(item.Url, "https://gh-proxy.com/"), false));
                list.Add((UpdateFeed.RewriteZipUrl(item.Url, "https://ghfast.top/"), false));
            }
            list.Add((item.Url, true));
        }
        return list;
    }

    private static string ResolveSiblingPluginsJson(string updateUrl)
    {
        if (updateUrl.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            int idx = updateUrl.LastIndexOfAny(new[] { '/', '\\' });
            return idx >= 0 ? updateUrl[..(idx + 1)] + "plugins.json" : "plugins.json";
        }
        return updateUrl.TrimEnd('/', '\\') + "/plugins.json";
    }
}
