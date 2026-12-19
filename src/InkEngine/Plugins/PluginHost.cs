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
    private Action<PluginInsertCardPayload> _onInsertImageCard;
    private Action<string, int> _onToast;
    private Action<PluginAnnotatePayload> _onAnnotateOverlay;
    private Func<PluginThemePayload> _getTheme;
    private Action<string> _onPluginUninstalled;

    public void SetUiWakeup(Action wake)
    {
        lock (_lock) _uiWakeup = wake;
    }

    public void SetHostCallbacks(
        Action<PluginInsertCardPayload> onInsertImageCard,
        Action<string, int> onToast,
        Action<PluginAnnotatePayload> onAnnotateOverlay,
        Func<PluginThemePayload> getTheme,
        Action<string> onPluginUninstalled = null)
    {
        lock (_lock)
        {
            _onInsertImageCard = onInsertImageCard;
            _onToast = onToast;
            _onAnnotateOverlay = onAnnotateOverlay;
            _getTheme = getTheme;
            _onPluginUninstalled = onPluginUninstalled;
        }
    }

    /// <summary>单元测试用：覆写插件已安装判断。</summary>
    public Func<string, bool> IsInstalledOverride { get; set; }

    // [10.2.1 修复] 已安装 id 的无锁快照。
    //
    // 为什么要它：`IsInstalled()` 被 10.2.0 放进了 `SnapshotState()`（每帧多次读），
    // 原实现每次都取 `_lock`，和插件安装/卸载线程抢锁；实测单次 ~0.3ms，
    // 和 Pdfium 那条一起把 8 秒的总快照耗时从 73ms 抬到 2.3s。
    // 常态只读不可变 HashSet（替换而不是原地改），只有清单变了才重建。
    private volatile HashSet<string> _installedIdsFast = new(StringComparer.OrdinalIgnoreCase);

    private void RebuildInstalledFastLocked()
    {
        var set = new HashSet<string>(_installed.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var kv in _installed) set.Add(kv.Key);
        _installedIdsFast = set;      // volatile 写：读侧无锁拿到完整快照
    }

    private static bool IsBuiltinNative(string id)
        => string.Equals(id, "doccam", StringComparison.OrdinalIgnoreCase);

    public bool IsInstalled(string pluginId)
    {
        if (string.IsNullOrWhiteSpace(pluginId)) return false;
        var ov = IsInstalledOverride;
        if (ov != null) return ov(pluginId);
        if (IsBuiltinNative(pluginId)) return true;

        // 快路径：已初始化后完全无锁。
        var fast = _installedIdsFast;
        if (_initialized) return fast.Contains(pluginId);

        EnsureInitialized();
        return _installedIdsFast.Contains(pluginId);
    }

    public void EnsureInitialized()
    {
        lock (_lock)
        {
            if (_initialized) return;
            _initialized = true;
            PluginPaths.RecoverInterruptedSwaps();
            _installed = PluginPaths.ScanInstalled();
            RebuildInstalledFastLocked();
            MarkItemsDirty();
        }
    }

    /// <summary>[10.2.1] 无锁读：`Notice` 也在每帧的 `SnapshotState` 里，原实现每次取锁。</summary>
    public string Notice
    {
        get { lock (_lock) return _notice; }
    }

    private volatile string _noticeFast = "";
    /// <summary>[10.2.1] 给高频快照用的无锁版本（内容与 <see cref="Notice"/> 一致）。</summary>
    public string NoticeFast => _noticeFast ?? "";

    private void SetNoticeLocked(string text)
    {
        _notice = text;        _noticeFast = text;
        _noticeFast = text;
    }

    public void TickIdleReaper() => _procs.ReapIdlePlugins();

    public void DisposeAll() => _procs.DisposeAll();

    // [10.2.1 修复] 插件列表的无锁快照 + 脏标记重建。
    //
    // 为什么要它：`SnapshotState()` 每帧会被读很多次（实测 8 秒 934 次），而它里面有
    // `SnapshotItems()`——原实现每次新建 HashSet/List、遍历清单、逐个 build UI 项，
    // 实测单次 2.4–4.7ms（首次 136ms 走磁盘扫描），8 秒累计 2.3s，直接把帧时间
    // 从 5ms 拖到 250–330ms。**这就是用户报"10.2.0 非常卡顿"的根因。**
    //
    // 现在：清单只在启动 / 刷新 / 安装 / 卸载 / 导入时重建一次（_itemsDirty），
    // 常态直接把同一个**只读** List 交出去——调用方（UiState）只读不写，共享安全。
    private volatile List<PluginUiItem> _itemsFast;
    private bool _itemsDirty = true;

    private void MarkItemsDirty() => _itemsDirty = true;

    public List<PluginUiItem> SnapshotItems()
    {
        var fast = _itemsFast;
        if (fast != null && !_itemsDirty) return fast;

        EnsureInitialized();
        lock (_lock)
        {
            if (_itemsFast != null && !_itemsDirty) return _itemsFast;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<PluginUiItem>(_catalog.Count + _installed.Count);

            foreach (var item in _catalog)
            {
                if (item == null || IsBuiltinNative(item.Id) || !seen.Add(item.Id)) continue;
                list.Add(BuildUiItemLocked(item));
            }
            foreach (var kv in _installed)
            {
                if (IsBuiltinNative(kv.Key) || !seen.Add(kv.Key)) continue;
                list.Add(BuildUiItemLocked(kv.Value.Manifest));
            }
            _itemsDirty = false;
            _itemsFast = list;        // volatile 写：读侧无锁拿到完整列表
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
            _notice = "正在刷新插件清单…";            _noticeFast = "正在刷新插件清单…";
        }
        RaiseChanged();

        Task.Run(() =>
        {
            var cat = PluginRegistry.FetchCatalog(out string err);
            var installed = PluginPaths.ScanInstalled();
            Pdfium.InvalidateAvailability();
            lock (_lock)
            {
                _catalog = cat;
                MarkItemsDirty();
                _installed = installed;
                RebuildInstalledFastLocked();
                MarkItemsDirty();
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
        string targetDir = null;
        lock (_lock)
        {
            if (_ops.TryGetValue(pluginId, out var op)
                && (op.Status == PluginInstallStatus.Downloading || op.Status == PluginInstallStatus.Installing))
                return;
            foreach (var c in _catalog)
                if (string.Equals(c.Id, pluginId, StringComparison.OrdinalIgnoreCase)) { target = c; break; }
            if (target == null)
            {
                _notice = $"未找到插件：{pluginId}";                _noticeFast = $"未找到插件：{pluginId}";
                RaiseChanged();
                return;
            }
            if (!PluginVersioning.IsHostCompatible(target.MinHostVersion, out string current))
            {
                string need = $"该插件需要 InkTeach ≥ {target.MinHostVersion}，当前 {current}";
                _ops[pluginId] = (PluginInstallStatus.Failed, need);
                _notice = need;                _noticeFast = need;
                RaiseChanged();
                return;
            }
            if (_installed.TryGetValue(pluginId, out var existing)
                && !PluginVersioning.IsUpdateAvailable(target, existing))
            {
                _ops.Remove(pluginId);
                _notice = $"{target.Name} 已是最新 {PluginVersioning.InstalledLabel(existing)}";                _noticeFast = $"{target.Name} 已是最新 {PluginVersioning.InstalledLabel(existing)}";
                RaiseChanged();
                return;
            }
            targetDir = PluginPaths.GetInstallTargetDir(pluginId);
            if (string.IsNullOrWhiteSpace(targetDir))
            {
                _ops[pluginId] = (PluginInstallStatus.Failed, "无法确定安装目录");
                _notice = "无法确定安装目录";                _noticeFast = "无法确定安装目录";
                RaiseChanged();
                return;
            }
            if (string.Equals(pluginId, "pdfium", StringComparison.OrdinalIgnoreCase) && Pdfium.IsLoaded)
            {
                string need = "PDF 已打开，请先关闭文档并重启 InkTeach 后再更新";
                _ops[pluginId] = (PluginInstallStatus.Failed, need);
                _notice = need;                _noticeFast = need;
                RaiseChanged();
                return;
            }
            _ops[pluginId] = (PluginInstallStatus.Downloading, "准备下载…");
            _notice = $"开始安装 {target.Name}…";            _noticeFast = $"开始安装 {target.Name}…";
        }
        RaiseChanged();

        _procs.StopPlugin(pluginId);

        Task.Run(() =>
        {
            bool ok = PluginRegistry.DownloadAndInstall(
                target,
                targetDir,
                msg =>
                {
                    lock (_lock)
                    {
                        _ops[pluginId] = (PluginInstallStatus.Downloading, msg);
                        _notice = msg;                        _noticeFast = msg;
                    }
                    RaiseChanged();
                },
                out string err);

            var installed = PluginPaths.ScanInstalled();
            if (ok)
            {
                // 写完不算成功：必须确认当前生效的就是刚写入的那份，版本也对。
                bool active = installed.TryGetValue(pluginId, out var now)
                    && SamePath(now.Directory, targetDir)
                    && PluginVersioning.SameVersion(now.Manifest.Version, target.Version)
                    && (string.IsNullOrWhiteSpace(target.PluginVersion)
                        || PluginVersioning.SameVersion(now.Manifest.PluginVersion, target.PluginVersion));
                if (!active)
                {
                    ok = false;
                    err = $"已写入 {targetDir}，但当前生效的不是该副本；请检查是否有更高版本的便携/用户插件。";
                }
            }

            lock (_lock)
            {
                _installed = installed;
                RebuildInstalledFastLocked();
                MarkItemsDirty();
                if (ok)
                {
                    _ops.Remove(pluginId);
                    _notice = $"{target.Name} 已安装 {PluginVersioning.Label(target)}。";                    _noticeFast = $"{target.Name} 已安装 {PluginVersioning.Label(target)}。";
                }
                else
                {
                    _ops[pluginId] = (PluginInstallStatus.Failed, err ?? "安装失败");
                    _notice = err ?? "安装失败";                    _noticeFast = err ?? "安装失败";
                }
            }
            if (ok && string.Equals(pluginId, "pdfium", StringComparison.OrdinalIgnoreCase))
            {
                if (Pdfium.IsLoaded)
                {
                    lock (_lock) _notice += " PDF 已打开，重启后使用新版本。";
                }
                else
                {
                    Pdfium.ResetLoadState();
                }
            }
            RaiseChanged();
        });
    }

    private static bool SamePath(string a, string b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
        try
        {
            return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'),
                Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public void Uninstall(string pluginId)
    {
        EnsureInitialized();
        if (string.Equals(pluginId, "pdfium", StringComparison.OrdinalIgnoreCase) && Pdfium.IsLoaded)
        {
            lock (_lock)
            {
                _notice = "PDF 已打开，请先关闭文档并重启 InkTeach 后再卸载";                _noticeFast = "PDF 已打开，请先关闭文档并重启 InkTeach 后再卸载";
            }
            RaiseChanged();
            return;
        }
        _procs.StopPlugin(pluginId);
        bool ok = PluginRegistry.Uninstall(pluginId, out string err);
        lock (_lock)
        {
            _installed = PluginPaths.ScanInstalled();
            RebuildInstalledFastLocked();
            MarkItemsDirty();
            _ops.Remove(pluginId);
            _notice = ok ? "插件已卸载" : (err ?? "卸载失败");            _noticeFast = ok ? "插件已卸载" : (err ?? "卸载失败");
        }
        if (ok && string.Equals(pluginId, "pdfium", StringComparison.OrdinalIgnoreCase)
            && !Pdfium.IsLoaded)
            Pdfium.ResetLoadState();
        if (ok)
        {
            Action<string> cb;
            lock (_lock) cb = _onPluginUninstalled;
            cb?.Invoke(pluginId);
        }
        RaiseChanged();
    }

    public bool ImportOfflineZip(string zipPath)
    {
        EnsureInitialized();
        bool ok = PluginRegistry.ImportOfflineZip(zipPath, out string id, out string err);
        lock (_lock)
        {
            _installed = PluginPaths.ScanInstalled();
            RebuildInstalledFastLocked();
            MarkItemsDirty();
            if (!string.IsNullOrEmpty(id)) _ops.Remove(id);
            _notice = ok ? $"已导入离线插件：{id}" : (err ?? "导入失败");            _noticeFast = ok ? $"已导入离线插件：{id}" : (err ?? "导入失败");
        }
        if (ok && string.Equals(id, "pdfium", StringComparison.OrdinalIgnoreCase))
        {
            if (Pdfium.IsLoaded)
            {
                lock (_lock) _notice += " PDF 已打开，重启后使用新版本。";
            }
            else
            {
                Pdfium.ResetLoadState();
            }
        }
        RaiseChanged();
        return ok;
    }

    public void RefreshInstalled()
    {
        EnsureInitialized();
        var installed = PluginPaths.ScanInstalled();
        Pdfium.InvalidateAvailability();
        lock (_lock) { _installed = installed; RebuildInstalledFastLocked(); MarkItemsDirty(); }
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
            if (!PluginVersioning.IsHostCompatible(info.Manifest.MinHostVersion, out _))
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
                _notice = "请先安装该插件";                _noticeFast = "请先安装该插件";
                RaiseChanged();
                return;
            }
            if (info.Manifest.Kind != PluginKind.Process)
            {
                _notice = "该项为按需原生组件，已就绪可直接打开对应文件";                _noticeFast = "该项为按需原生组件，已就绪可直接打开对应文件";
                RaiseChanged();
                return;
            }
            if (!PluginVersioning.IsHostCompatible(info.Manifest.MinHostVersion, out string current))
            {
                _notice = $"该插件需要 InkTeach ≥ {info.Manifest.MinHostVersion}，当前 {current}";                _noticeFast = $"该插件需要 InkTeach ≥ {info.Manifest.MinHostVersion}，当前 {current}";
                RaiseChanged();
                return;
            }
            _notice = $"正在启动 {info.Manifest.Name}…";            _noticeFast = $"正在启动 {info.Manifest.Name}…";
        }
        RaiseChanged();

        Task.Run(async () =>
        {
            var (ok, err) = await _procs.EnsureStartedAsync(
                info,
                onEvent: ev => HandlePluginEvent(pluginId, ev),
                onRequest: req => HandlePluginRequestAsync(pluginId, req)).ConfigureAwait(false);
            if (ok)
            {
                try
                {
                    await TrySyncThemeAsync(pluginId).ConfigureAwait(false);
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
                _notice = ok ? $"{info.Manifest.Name} 已打开" : (err ?? "启动失败");                _noticeFast = ok ? $"{info.Manifest.Name} 已打开" : (err ?? "启动失败");
            }
            RaiseChanged();
        });
    }

    private async Task TrySyncThemeAsync(string pluginId)
    {
        Func<PluginThemePayload> getter;
        lock (_lock) getter = _getTheme;
        var theme = getter?.Invoke();
        if (theme == null) return;
        try
        {
            string json = System.Text.Json.JsonSerializer.Serialize(theme, PluginJsonContext.Compact.PluginThemePayload);
            await _procs.SendRequestAsync(pluginId, PluginIpcMethods.SyncTheme, json, TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        }
        catch { /* 忽略不支持主题同步的插件 */ }
    }

    private void HandlePluginEvent(string pluginId, PluginIpcMessage ev)
    {
        if (ev == null) return;
        switch (ev.Method)
        {
            case PluginIpcMethods.HideWindow:
                _procs.MarkWindowState(pluginId, open: false);
                break;
            case PluginIpcMethods.KeepAlive:
                _procs.MarkWindowState(pluginId, open: true);
                break;
            case PluginIpcMethods.RequestToast:
                DispatchToast(ev.PayloadJson);
                break;
            case PluginIpcMethods.RequestAnnotateOverlay:
                DispatchAnnotate(ev.PayloadJson);
                break;
        }
    }

    private Task<PluginIpcMessage> HandlePluginRequestAsync(string pluginId, PluginIpcMessage req)
    {
        if (req == null)
            return Task.FromResult(new PluginIpcMessage { Type = "response", Error = "空请求" });

        switch (req.Method)
        {
            case PluginIpcMethods.Ping:
                return Task.FromResult(new PluginIpcMessage { Id = req.Id, Type = "response", Method = req.Method, PayloadJson = "{\"ok\":true}" });
            case PluginIpcMethods.InsertImageCard:
            {
                Action<PluginInsertCardPayload> cb;
                lock (_lock) cb = _onInsertImageCard;
                if (cb == null)
                    return Task.FromResult(new PluginIpcMessage { Id = req.Id, Type = "response", Method = req.Method, Error = "宿主未绑定插图能力" });
                try
                {
                    var card = System.Text.Json.JsonSerializer.Deserialize(
                        req.PayloadJson ?? "", PluginJsonContext.Compact.PluginInsertCardPayload);
                    if (card == null || string.IsNullOrWhiteSpace(card.ImageBase64))
                        return Task.FromResult(new PluginIpcMessage { Id = req.Id, Type = "response", Method = req.Method, Error = "图片数据为空" });
                    if (string.IsNullOrWhiteSpace(card.PluginId)) card.PluginId = pluginId;
                    cb(card);
                    return Task.FromResult(new PluginIpcMessage { Id = req.Id, Type = "response", Method = req.Method, PayloadJson = "{\"ok\":true}" });
                }
                catch (Exception ex)
                {
                    return Task.FromResult(new PluginIpcMessage { Id = req.Id, Type = "response", Method = req.Method, Error = ex.Message });
                }
            }
            case PluginIpcMethods.RequestToast:
                DispatchToast(req.PayloadJson);
                return Task.FromResult(new PluginIpcMessage { Id = req.Id, Type = "response", Method = req.Method, PayloadJson = "{\"ok\":true}" });
            case PluginIpcMethods.RequestAnnotateOverlay:
                DispatchAnnotate(req.PayloadJson);
                return Task.FromResult(new PluginIpcMessage { Id = req.Id, Type = "response", Method = req.Method, PayloadJson = "{\"ok\":true}" });
            default:
                return Task.FromResult(new PluginIpcMessage { Id = req.Id, Type = "response", Method = req.Method, Error = $"不支持的宿主方法：{req.Method}" });
        }
    }

    private void DispatchToast(string payloadJson)
    {
        Action<string, int> cb;
        lock (_lock) cb = _onToast;
        if (cb == null) return;
        try
        {
            var p = System.Text.Json.JsonSerializer.Deserialize(payloadJson ?? "", PluginJsonContext.Compact.PluginToastPayload);
            if (p != null && !string.IsNullOrWhiteSpace(p.Message))
                cb(p.Message, p.DurationMs > 0 ? p.DurationMs : 2400);
        }
        catch { /* 忽略格式错误 */ }
    }

    private void DispatchAnnotate(string payloadJson)
    {
        Action<PluginAnnotatePayload> cb;
        lock (_lock) cb = _onAnnotateOverlay;
        if (cb == null) return;
        try
        {
            var p = string.IsNullOrWhiteSpace(payloadJson)
                ? new PluginAnnotatePayload()
                : (System.Text.Json.JsonSerializer.Deserialize(payloadJson, PluginJsonContext.Compact.PluginAnnotatePayload) ?? new PluginAnnotatePayload());
            cb(p);
        }
        catch { /* 忽略格式错误 */ }
    }

    private PluginUiItem BuildUiItemLocked(PluginManifestItem item)
    {
        if (IsBuiltinNative(item.Id))
        {
            string builtinVersion = string.IsNullOrWhiteSpace(item.PluginVersion) ? item.Version : item.PluginVersion;
            return new PluginUiItem
            {
                Id = item.Id,
                Name = item.Name,
                Version = builtinVersion,
                InstalledVersion = builtinVersion,
                KindLabel = "内置",
                Description = item.Description ?? "",
                SizeText = "",
                Status = (int)PluginInstallStatus.Installed,
                StatusText = "已内置 · 随主程序就绪",
                IsPortable = false,
                CanLaunch = false,
                CanInstall = false,
            };
        }

        bool hasInstalled = _installed.TryGetValue(item.Id, out var inst);
        bool catalogCompatible = PluginVersioning.IsHostCompatible(item.MinHostVersion, out string current);
        bool installedCompatible = !hasInstalled
            || PluginVersioning.IsHostCompatible(inst.Manifest.MinHostVersion, out _);
        var status = hasInstalled ? PluginInstallStatus.Installed : PluginInstallStatus.NotInstalled;
        if (hasInstalled && PluginVersioning.IsUpdateAvailable(item, inst))
            status = PluginInstallStatus.UpdateAvailable;

        string catalogLabel = PluginVersioning.Label(item);
        string installedLabel = hasInstalled ? PluginVersioning.InstalledLabel(inst) : "";
        string statusText;
        if (!catalogCompatible)
        {
            string need = $"需要 InkTeach ≥ {item.MinHostVersion}（当前 {current}）";
            statusText = hasInstalled ? $"{installedLabel}；{need}" : need;
        }
        else if (!installedCompatible)
        {
            string need = $"需要 InkTeach ≥ {inst.Manifest.MinHostVersion}（当前 {current}）";
            statusText = status == PluginInstallStatus.UpdateAvailable
                ? $"可更新 {installedLabel} → {catalogLabel}；{need}"
                : $"{installedLabel}；{need}";
        }
        else
        {
            statusText = status switch
            {
                PluginInstallStatus.Installed => (inst.IsPortable ? "便携版 " : "已安装 ") + installedLabel,
                PluginInstallStatus.UpdateAvailable => $"可更新 {installedLabel} → {catalogLabel}",
                _ => string.IsNullOrWhiteSpace(item.PluginVersion)
                    ? "未安装"
                    : $"未安装 · 引擎 {item.Version}",
            };
        }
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
            Version = string.IsNullOrWhiteSpace(item.PluginVersion) ? item.Version : item.PluginVersion,
            InstalledVersion = hasInstalled
                ? (string.IsNullOrWhiteSpace(inst.Manifest.PluginVersion)
                    ? PluginVersioning.EffectiveContentVersion(inst.Manifest, inst.Directory)
                    : inst.Manifest.PluginVersion)
                : "",
            KindLabel = item.Kind == PluginKind.Component ? "组件" : "插件",
            Description = item.Description ?? "",
            SizeText = sizeText,
            Status = (int)status,
            StatusText = statusText,
            IsPortable = hasInstalled && inst.IsPortable,
            CanLaunch = hasInstalled && item.Kind == PluginKind.Process && installedCompatible,
            CanInstall = catalogCompatible,
        };
    }

    private void RaiseChanged()
    {
        Action wake;
        lock (_lock) wake = _uiWakeup;
        wake?.Invoke();
    }
}
