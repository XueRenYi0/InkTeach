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
            PluginVersion = "1.0.0",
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
        new PluginManifestItem
        {
            Id = "doccam",
            Name = "视频展台",
            Version = "1.0.0",
            Kind = PluginKind.Component,
            Description = "内嵌高清实物展台：多路摄像头、3/5秒延时拍照、相册/展台抽屉、对比教学与直接批注/发白板联动（毫秒秒开）。",
            MinHostVersion = "10.1.0",
            SizeBytes = 2_048,
            Sha256 = "",
            Url = "https://github.com/XueRenYi0/InkTeach/releases/latest/download/inkteach-plugin-doccam-1.0.0-win-x64.zip",
            CnUrl = "https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/download/v10.1.0/inkteach-plugin-doccam-1.0.0-win-x64.zip",
            Entry = "doccam.manifest",
            Capabilities = new[] { "doccam.preview", "doccam.capture", "doccam.compare" },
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

    /// <summary>在线下载、SHA-256 校验并安装指定插件到目标目录（通常是当前生效副本所在目录）。</summary>
    public static bool DownloadAndInstall(
        PluginManifestItem item,
        string targetDir,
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
            return InstallZipToDir(zipPath, item, targetDir, out _, out error);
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
        return InstallZipToDir(zipPath, expectedItem: null, targetDir: null, out pluginId, out error);
    }

    public static bool Uninstall(string pluginId, out string error)
    {
        error = null;
        if (!PluginPaths.IsValidPluginId(pluginId))
        {
            error = "无效的插件标识";
            return false;
        }

        string active = PluginPaths.ResolveInstalledDir(pluginId);
        if (active != null && PluginPaths.IsUnder(active, PluginPaths.PortablePluginsDir))
        {
            error = $"当前生效的是便携/内置版本，不能在这里卸载：{active}";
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
            error = "卸载失败（文件可能正被占用，请关闭 PDF 并重启后再试）：" + ex.Message;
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

    /// <summary>
    /// 解压、校验并原子替换目标目录。targetDir 为空时按当前生效副本自动选择（离线导入用）。
    /// </summary>
    internal static bool InstallZipToDir(
        string zipPath,
        PluginManifestItem expectedItem,
        string targetDir,
        out string pluginId,
        out string error)
    {
        pluginId = null;
        error = null;
        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
        {
            error = "找不到指定的插件包";
            return false;
        }

        if (string.IsNullOrWhiteSpace(targetDir))
        {
            if (!TryReadManifestFromZip(zipPath, out var peek, out error)) return false;
            if (peek == null || !PluginPaths.IsValidPluginId(peek.Id))
            {
                error = "插件包缺少有效的 plugin.json 清单";
                return false;
            }
            targetDir = PluginPaths.GetInstallTargetDir(peek.Id);
        }
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            error = "无法确定插件安装目录";
            return false;
        }

        string root = Path.GetDirectoryName(targetDir);
        if (string.IsNullOrWhiteSpace(root))
        {
            error = "插件安装目录无效：" + targetDir;
            return false;
        }
        Directory.CreateDirectory(root);

        string staging = Path.Combine(root, ".staging-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(staging);
            if (!ExtractZipSafely(zipPath, staging, out error))
                return false;

            if (!ReadStagingManifest(staging, expectedItem, out var manifest, out bool manifestChanged, out error))
                return false;

            string rawVersion = manifest.Version;
            manifest.Version = PluginVersioning.EffectiveContentVersion(manifest, staging);
            if (!string.Equals(rawVersion, manifest.Version, StringComparison.Ordinal))
                manifestChanged = true;

            if (!ValidateInstallManifest(manifest, expectedItem, staging, out error))
                return false;

            // 旧包没有 pluginVersion：目录清单有值时补写，安装后就能按插件版本更新。
            if (expectedItem != null
                && string.IsNullOrWhiteSpace(manifest.PluginVersion)
                && !string.IsNullOrWhiteSpace(expectedItem.PluginVersion))
            {
                manifest.PluginVersion = expectedItem.PluginVersion;
                manifestChanged = true;
            }

            if (manifestChanged) WriteManifest(staging, manifest);

            pluginId = manifest.Id;
            return SwapIntoPlace(staging, targetDir, manifest, out error);
        }
        catch (Exception ex)
        {
            error = FriendlyInstallError(ex, targetDir);
            return false;
        }
        finally
        {
            TryDeleteDir(staging);
        }
    }

    private static bool ReadStagingManifest(
        string staging,
        PluginManifestItem expectedItem,
        out PluginManifestItem manifest,
        out bool changed,
        out string error)
    {
        manifest = null;
        changed = false;
        error = null;

        string manifestPath = Path.Combine(staging, "plugin.json");
        if (!File.Exists(manifestPath))
        {
            if (expectedItem == null)
            {
                error = "插件包缺少 plugin.json 清单";
                return false;
            }
            // 旧包只有入口文件时按目录清单补一份；必须克隆，不能改到目录缓存。
            string seed = JsonSerializer.Serialize(expectedItem, PluginJsonContext.Default.PluginManifestItem);
            File.WriteAllText(manifestPath, seed, new System.Text.UTF8Encoding(false));
            changed = true;
        }

        if (!TryReadManifest(staging, out manifest, out error)) return false;
        if (manifest == null || !PluginPaths.IsValidPluginId(manifest.Id))
        {
            error = "插件包缺少有效的 plugin.json 清单";
            return false;
        }
        return true;
    }

    private static bool ValidateInstallManifest(
        PluginManifestItem manifest,
        PluginManifestItem expectedItem,
        string staging,
        out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(manifest.Version))
        {
            error = "插件包清单缺少 version";
            return false;
        }
        if (expectedItem != null)
        {
            if (!string.Equals(manifest.Id, expectedItem.Id, StringComparison.OrdinalIgnoreCase))
            {
                error = $"插件包标识不匹配：期望 {expectedItem.Id}，实际 {manifest.Id}";
                return false;
            }
            if (!PluginVersioning.SameVersion(manifest.Version, expectedItem.Version))
            {
                error = $"插件包版本与清单不一致：包内 {manifest.Version}，清单 {expectedItem.Version}";
                return false;
            }
            if (!string.IsNullOrWhiteSpace(expectedItem.PluginVersion)
                && !string.IsNullOrWhiteSpace(manifest.PluginVersion)
                && !PluginVersioning.SameVersion(manifest.PluginVersion, expectedItem.PluginVersion))
            {
                error = $"插件包发布版本与清单不一致：包内 {manifest.PluginVersion}，清单 {expectedItem.PluginVersion}";
                return false;
            }
            if (!string.IsNullOrWhiteSpace(expectedItem.Entry)
                && !string.Equals(manifest.Entry, expectedItem.Entry, StringComparison.OrdinalIgnoreCase))
            {
                error = $"插件包入口与清单不一致：包内 {manifest.Entry}，清单 {expectedItem.Entry}";
                return false;
            }
        }

        string minHost = !string.IsNullOrWhiteSpace(manifest.MinHostVersion)
            ? manifest.MinHostVersion
            : expectedItem?.MinHostVersion;
        if (!PluginVersioning.IsHostCompatible(minHost, out string current))
        {
            error = $"该插件需要 InkTeach ≥ {minHost}，当前 {current}";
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
        return true;
    }

    private static bool SwapIntoPlace(
        string staging,
        string targetDir,
        PluginManifestItem manifest,
        out string error)
    {
        error = null;
        string parent = Path.GetDirectoryName(targetDir);
        string backup = null;
        bool targetCreated = false;
        try
        {
            if (Directory.Exists(targetDir))
            {
                backup = Path.Combine(parent, ".old-" + manifest.Id + "-" + Guid.NewGuid().ToString("N")[..8]);
                Directory.Move(targetDir, backup);
            }

            Directory.Move(staging, targetDir);
            targetCreated = true;

            if (!VerifyInstalled(targetDir, manifest, out error))
            {
                RollbackSwap(targetDir, backup, targetCreated, out string rollbackError);
                if (!string.IsNullOrEmpty(rollbackError)) error += "；回滚失败：" + rollbackError;
                return false;
            }

            if (!string.IsNullOrEmpty(backup)) TryDeleteDir(backup);
            return true;
        }
        catch (Exception ex)
        {
            error = FriendlyInstallError(ex, targetDir);
            RollbackSwap(targetDir, backup, targetCreated, out string rollbackError);
            if (!string.IsNullOrEmpty(rollbackError)) error += "；回滚失败：" + rollbackError;
            return false;
        }
    }

    private static void RollbackSwap(string targetDir, string backup, bool targetCreated, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(backup) || !Directory.Exists(backup))
        {
            if (targetCreated && !TryDeleteDir(targetDir))
                error = "新版本目录无法删除：" + targetDir;
            return;
        }

        // 旧目录已经移到 backup，此时 targetDir 里只可能是新版本或半成品，可以安全删掉再恢复。
        if (Directory.Exists(targetDir) && !TryDeleteDir(targetDir))
        {
            error = "新版本目录无法删除：" + targetDir + "；旧版本备份已保留：" + backup;
            return;
        }
        try
        {
            Directory.Move(backup, targetDir);
        }
        catch (Exception ex)
        {
            error = "旧版本恢复失败：" + ex.Message + "；备份：" + backup;
        }
    }

    private static bool VerifyInstalled(string targetDir, PluginManifestItem expected, out string error)
    {
        if (!TryReadManifest(targetDir, out var actual, out error)) return false;
        if (actual == null || !string.Equals(actual.Id, expected.Id, StringComparison.OrdinalIgnoreCase))
        {
            error = "安装后回读标识不一致";
            return false;
        }
        if (!PluginVersioning.SameVersion(actual.Version, expected.Version))
        {
            error = $"安装后回读版本不一致：期望 {expected.Version}，实际 {actual.Version}";
            return false;
        }
        if (!string.IsNullOrWhiteSpace(expected.PluginVersion)
            && !PluginVersioning.SameVersion(actual.PluginVersion, expected.PluginVersion))
        {
            error = $"安装后回读发布版本不一致：期望 {expected.PluginVersion}，实际 {actual.PluginVersion}";
            return false;
        }
        if (!string.IsNullOrWhiteSpace(expected.Entry))
        {
            string entry = PluginPaths.ResolveSafeChild(targetDir, expected.Entry);
            if (entry == null || !File.Exists(entry))
            {
                error = $"安装后入口文件缺失：{expected.Entry}";
                return false;
            }
        }
        return true;
    }

    private static bool TryReadManifest(string dir, out PluginManifestItem manifest, out string error)
    {
        manifest = null;
        error = null;
        string manifestPath = Path.Combine(dir, "plugin.json");
        if (!File.Exists(manifestPath))
        {
            error = "缺少 plugin.json 清单";
            return false;
        }
        try
        {
            string json = File.ReadAllText(manifestPath);
            manifest = JsonSerializer.Deserialize(json, PluginJsonContext.Default.PluginManifestItem);
            if (manifest == null)
            {
                error = "plugin.json 为空或格式错误";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = "plugin.json 读取失败：" + ex.Message;
            return false;
        }
    }

    private static bool TryReadManifestFromZip(
        string zipPath,
        out PluginManifestItem manifest,
        out string error)
    {
        manifest = null;
        error = null;
        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            var entry = archive.Entries.FirstOrDefault(e =>
                string.Equals(e.FullName, "plugin.json", StringComparison.OrdinalIgnoreCase));
            if (entry == null)
            {
                error = "插件包缺少 plugin.json 清单";
                return false;
            }
            using var reader = new StreamReader(entry.Open(), System.Text.Encoding.UTF8);
            manifest = JsonSerializer.Deserialize(reader.ReadToEnd(), PluginJsonContext.Default.PluginManifestItem);
            if (manifest == null)
            {
                error = "plugin.json 为空或格式错误";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = "插件包读取失败：" + ex.Message;
            return false;
        }
    }

    private static void WriteManifest(string dir, PluginManifestItem manifest)
    {
        string json = JsonSerializer.Serialize(manifest, PluginJsonContext.Default.PluginManifestItem);
        File.WriteAllText(Path.Combine(dir, "plugin.json"), json, new System.Text.UTF8Encoding(false));
    }

    private static bool TryDeleteDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string FriendlyInstallError(Exception ex, string targetDir)
    {
        if (ex is IOException || ex is UnauthorizedAccessException)
            return $"安装失败：目标文件被占用或没有写权限（{targetDir}）。请关闭 PDF/插件并重启 InkTeach 后重试。";
        return "安装插件失败：" + ex.Message;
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
        var builtins = BuiltinCatalog();
        foreach (var item in remote)
        {
            if (item == null || !PluginPaths.IsValidPluginId(item.Id) || !seen.Add(item.Id)) continue;

            // 旧镜像可能还没带 pluginVersion：同 id、同内容版本时从内置清单补齐，
            // 避免“内容已经最新、但插件版本字段缺失”导致后续更新判断退化。
            if (string.IsNullOrWhiteSpace(item.PluginVersion))
            {
                var b = builtins.FirstOrDefault(x =>
                    string.Equals(x.Id, item.Id, StringComparison.OrdinalIgnoreCase)
                    && PluginVersioning.SameVersion(x.Version, item.Version));
                if (b != null && !string.IsNullOrWhiteSpace(b.PluginVersion))
                    item.PluginVersion = b.PluginVersion;
            }
            merged.Add(item);
        }
        foreach (var b in builtins)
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
