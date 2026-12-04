// [职责] 宿主侧插件协调中心：目录合并、异步下载安装/卸载/导入与进程生命周期调度。
// [测试] --unittest Plugin

using InkPlugin.Sdk;

namespace InkEngine;

internal sealed class PluginHost
{
    public static PluginHost Shared { get; } = new();

    private readonly object _lock = new();
    private readonly PluginProcessManager _procs = new();
    private List<PluginManifestItem> _catalog = PluginRegistry.BuiltinCatalog();
    private Dictionary<string, InstalledPluginInfo> _installed = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (PluginInstallStatus Status, string Text)> _ops = new(StringComparer.OrdinalIgnoreCase);
    private bool _refreshing;
    private string _notice = "";
    private bool _initialized;
    private Action _uiWakeup;

    public void SetUiWakeup(Action wake)
    {
        lock (_lock) _uiWakeup = wake;
    }

    /// <summary>单元测试用：覆写插件已安装判断。</summary>
    public Func<string, bool> IsInstalledOverride { get; set; }

    public bool IsInstalled(string pluginId)
    {
        if (string.IsNullOrWhiteSpace(pluginId)) return false;
        if (IsInstalledOverride != null) return IsInstalledOverride(pluginId);
        EnsureInitialized();
        lock (_lock) return _installed.ContainsKey(pluginId);
    }

    public void EnsureInitialized()
    {
        lock (_lock)
        {
            if (_initialized) return;
            _initialized = true;
            _installed = PluginPaths.ScanInstalled();
        }
    }

    public string Notice
    {
        get { lock (_lock) return _notice; }
    }

    public void TickIdleReaper() => _procs.ReapIdlePlugins();

    public void DisposeAll() => _procs.DisposeAll();

    public List<PluginUiItem> SnapshotItems()
    {
        EnsureInitialized();
        lock (_lock)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<PluginUiItem>(_catalog.Count + _installed.Count);

            foreach (var item in _catalog)
            {
                if (item == null || !seen.Add(item.Id)) continue;
                list.Add(BuildUiItemLocked(item));
            }
            foreach (var kv in _installed)
            {
                if (!seen.Add(kv.Key)) continue;
                list.Add(BuildUiItemLocked(kv.Value.Manifest));
            }
            return list;
        }
    }

    public void RefreshCatalogAsync()
    {
        EnsureInitialized();
        lock (_lock)
        {
            if (_refreshing) return;
            _refreshing = true;
            _notice = "正在刷新插件清单…";
        }
        RaiseChanged();

        Task.Run(() =>
        {
            var cat = PluginRegistry.FetchCatalog(out string err);
            var installed = PluginPaths.ScanInstalled();
            lock (_lock)
            {
                _catalog = cat;
                _installed = installed;
                _refreshing = false;
                _notice = string.IsNullOrEmpty(err)
                    ? $"清单已更新（共 {cat.Count} 项）"
                    : $"已使用本地清单（在线刷新：{err}）";
            }
            RaiseChanged();
        });
    }

    public void InstallAsync(string pluginId)
    {
        EnsureInitialized();
        PluginManifestItem target = null;
        lock (_lock)
        {
            if (_ops.TryGetValue(pluginId, out var op)
                && (op.Status == PluginInstallStatus.Downloading || op.Status == PluginInstallStatus.Installing))
                return;
            foreach (var c in _catalog)
                if (string.Equals(c.Id, pluginId, StringComparison.OrdinalIgnoreCase)) { target = c; break; }
            if (target == null)
            {
                _notice = $"未找到插件：{pluginId}";
                RaiseChanged();
                return;
            }
            _ops[pluginId] = (PluginInstallStatus.Downloading, "准备下载…");
            _notice = $"开始安装 {target.Name}…";
        }
        RaiseChanged();

        Task.Run(() =>
        {
            bool ok = PluginRegistry.DownloadAndInstall(
                target,
                msg =>
                {
                    lock (_lock)
                    {
                        _ops[pluginId] = (PluginInstallStatus.Downloading, msg);
                        _notice = msg;
                    }
                    RaiseChanged();
                },
                out string err);

            var installed = PluginPaths.ScanInstalled();
            lock (_lock)
            {
                _installed = installed;
                if (ok)
                {
                    _ops.Remove(pluginId);
                    _notice = $"{target.Name} 已安装，立即可用";
                }
                else
                {
                    _ops[pluginId] = (PluginInstallStatus.Failed, err ?? "安装失败");
                    _notice = err ?? "安装失败";
                }
            }
            if (ok && string.Equals(pluginId, "pdfium", StringComparison.OrdinalIgnoreCase))
                Pdfium.ResetLoadState();
            RaiseChanged();
        });
    }

    public void Uninstall(string pluginId)
    {
        EnsureInitialized();
        _procs.StopPlugin(pluginId);
        bool ok = PluginRegistry.Uninstall(pluginId, out string err);
        lock (_lock)
        {
            _installed = PluginPaths.ScanInstalled();
            _ops.Remove(pluginId);
            _notice = ok ? "插件已卸载" : (err ?? "卸载失败");
        }
        if (ok && string.Equals(pluginId, "pdfium", StringComparison.OrdinalIgnoreCase))
            Pdfium.ResetLoadState();
        RaiseChanged();
    }

    public bool ImportOfflineZip(string zipPath)
    {
        EnsureInitialized();
        bool ok = PluginRegistry.ImportOfflineZip(zipPath, out string id, out string err);
        lock (_lock)
        {
            _installed = PluginPaths.ScanInstalled();
            if (!string.IsNullOrEmpty(id)) _ops.Remove(id);
            _notice = ok ? $"已导入离线插件：{id}" : (err ?? "导入失败");
        }
        if (ok && string.Equals(id, "pdfium", StringComparison.OrdinalIgnoreCase))
            Pdfium.ResetLoadState();
        RaiseChanged();
        return ok;
    }

    public void RefreshInstalled()
    {
        EnsureInitialized();
        lock (_lock) _installed = PluginPaths.ScanInstalled();
        RaiseChanged();
    }

    /// <summary>
    /// 若已安装 <c>ai</c> 插件，则经由命名管道请求独立插件进程将 LaTeX 公式渲染为透明 PNG。
    /// 未安装时 O(1) 返回 false，不启动任何外部进程。
    /// </summary>
    public bool TryRenderAiFormulaPng(
        string latex,
        float fontSizePx,
        uint argb,
        float scale,
        out byte[] png,
        out int width,
        out int height)
    {
        png = null;
        width = 0;
        height = 0;
        if (string.IsNullOrWhiteSpace(latex) || !IsInstalled("ai")) return false;

        EnsureInitialized();
        InstalledPluginInfo info;
        lock (_lock)
        {
            if (!_installed.TryGetValue("ai", out info) || info.Manifest.Kind != PluginKind.Process)
                return false;
        }

        try
        {
            var (ok, _) = _procs.EnsureStartedAsync(info).GetAwaiter().GetResult();
            if (!ok) return false;

            using var ms = new MemoryStream();
            using (var w = new System.Text.Json.Utf8JsonWriter(ms))
            {
                w.WriteStartObject();
                w.WriteString("latex", latex);
                w.WriteNumber("fontSize", fontSizePx);
                w.WriteNumber("argb", argb);
                w.WriteNumber("scale", scale);
                w.WriteEndObject();
            }
            string reqJson = System.Text.Encoding.UTF8.GetString(ms.ToArray());
            var resp = _procs.SendRequestAsync("ai", PluginIpcMethods.RenderCard, reqJson)
                .GetAwaiter().GetResult();
            if (resp == null || !string.IsNullOrEmpty(resp.Error) || string.IsNullOrWhiteSpace(resp.PayloadJson))
                return false;

            var card = System.Text.Json.JsonSerializer.Deserialize(
                resp.PayloadJson, PluginJsonContext.Compact.PluginInsertCardPayload);
            if (card == null || string.IsNullOrWhiteSpace(card.ImageBase64))
                return false;

            png = Convert.FromBase64String(card.ImageBase64);
            float sc = Math.Clamp(scale, 1f, 4f);
            width = Math.Max(1, (int)MathF.Round(card.LogicalWidth * sc));
            height = Math.Max(1, (int)MathF.Round(card.LogicalHeight * sc));
            return png.Length > 16;
        }
        catch
        {
            return false;
        }
    }

    public void LaunchAsync(string pluginId)
    {
        EnsureInitialized();
        InstalledPluginInfo info;
        lock (_lock)
        {
            if (!_installed.TryGetValue(pluginId, out info))
            {
                _notice = "请先安装该插件";
                RaiseChanged();
                return;
            }
            if (info.Manifest.Kind != PluginKind.Process)
            {
                _notice = "该项为按需原生组件，已就绪可直接打开对应文件";
                RaiseChanged();
                return;
            }
            _notice = $"正在启动 {info.Manifest.Name}…";
        }
        RaiseChanged();

        Task.Run(async () =>
        {
            var (ok, err) = await _procs.EnsureStartedAsync(info).ConfigureAwait(false);
            if (ok)
            {
                try
                {
                    await _procs.SendRequestAsync(pluginId, PluginIpcMethods.ShowWindow).ConfigureAwait(false);
                    _procs.MarkWindowState(pluginId, open: true);
                }
                catch (Exception ex)
                {
                    ok = false;
                    err = ex.Message;
                }
            }
            lock (_lock)
            {
                _notice = ok ? $"{info.Manifest.Name} 已打开" : (err ?? "启动失败");
            }
            RaiseChanged();
        });
    }

    private PluginUiItem BuildUiItemLocked(PluginManifestItem item)
    {
        bool hasInstalled = _installed.TryGetValue(item.Id, out var inst);
        var status = hasInstalled ? PluginInstallStatus.Installed : PluginInstallStatus.NotInstalled;
        if (hasInstalled && !string.IsNullOrWhiteSpace(item.Version)
            && UpdateFeed.CompareVersions(item.Version, inst.Manifest.Version) > 0)
            status = PluginInstallStatus.UpdateAvailable;

        string statusText = status switch
        {
            PluginInstallStatus.Installed => inst.IsPortable ? $"便携版 v{inst.Manifest.Version}" : $"已安装 v{inst.Manifest.Version}",
            PluginInstallStatus.UpdateAvailable => $"可更新 {inst.Manifest.Version} → {item.Version}",
            _ => "未安装",
        };
        if (_ops.TryGetValue(item.Id, out var op))
        {
            status = op.Status;
            statusText = op.Text;
        }

        string sizeText = item.SizeBytes > 0
            ? $"{item.SizeBytes / (1024f * 1024f):0.0} MB"
            : "";

        return new PluginUiItem
        {
            Id = item.Id,
            Name = item.Name,
            Version = item.Version,
            InstalledVersion = hasInstalled ? inst.Manifest.Version : "",
            KindLabel = item.Kind == PluginKind.Component ? "组件" : "插件",
            Description = item.Description ?? "",
            SizeText = sizeText,
            Status = (int)status,
            StatusText = statusText,
            IsPortable = hasInstalled && inst.IsPortable,
            CanLaunch = hasInstalled && item.Kind == PluginKind.Process,
        };
    }

    private void RaiseChanged()
    {
        Action wake;
        lock (_lock) wake = _uiWakeup;
        wake?.Invoke();
    }
}
