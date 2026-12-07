// [职责] 插件清单、IPC 消息信封与能力常量契约（NativeAOT 安全）。

namespace InkPlugin.Sdk;

/// <summary>插件形态：原生按需组件包 vs 独立进程插件。</summary>
public enum PluginKind
{
    Component = 0,
    Process = 1,
}

/// <summary>插件在宿主中的运行期安装状态。</summary>
public enum PluginInstallStatus
{
    NotInstalled = 0,
    Installed = 1,
    UpdateAvailable = 2,
    Downloading = 3,
    Installing = 4,
    Failed = 5,
}

/// <summary>官方插件清单（plugins.json）中的单条描述，也用作插件包内 plugin.json 元数据。</summary>
public sealed class PluginManifestItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>内容/引擎版本；旧清单里也当作插件版本用（兼容历史）。</summary>
    public string Version { get; set; } = "0.0.0";
    /// <summary>插件自身的发布版本（可选）。为空 = 旧清单，更新判断回退到 <see cref="Version"/>。</summary>
    public string PluginVersion { get; set; } = "";
    public PluginKind Kind { get; set; } = PluginKind.Component;
    public string Description { get; set; } = "";
    public string MinHostVersion { get; set; } = "";
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = "";
    public string Url { get; set; } = "";
    public string CnUrl { get; set; } = "";
    /// <summary>入口相对路径：Component 为主 DLL（如 pdfium.dll），Process 为主 EXE（如 InkPlugin.Ai.exe）。</summary>
    public string Entry { get; set; } = "";
    public string[] Capabilities { get; set; } = Array.Empty<string>();
}

/// <summary>插件市场目录清单。</summary>
public sealed class PluginCatalog
{
    public int SchemaVersion { get; set; } = 1;
    public List<PluginManifestItem> Plugins { get; set; } = new();
}

/// <summary>本地命名管道 IPC 消息信封（UTF-8 单行 JSON）。</summary>
public sealed class PluginIpcMessage
{
    public string Id { get; set; } = "";
    /// <summary>消息类型：request / response / event。</summary>
    public string Type { get; set; } = "request";
    public string Method { get; set; } = "";
    public string PayloadJson { get; set; } = "";
    public string Error { get; set; } = "";
}

/// <summary>宿主与独立进程插件（AI / 未来真题库等）共享的主题与缩放同步载荷。</summary>
public sealed class PluginThemePayload
{
    public bool Dark { get; set; }
    public float DpiScale { get; set; } = 1f;
    public float UiScale { get; set; } = 1f;
    public string Language { get; set; } = "zh-CN";
    public float HostBarLeft { get; set; }
    public float HostBarTop { get; set; }
    public float HostBarRight { get; set; }
    public float HostBarBottom { get; set; }
}

/// <summary>选区动作触发载荷（AI 识别/作图、未来真题库以图搜题等共用）。</summary>
public sealed class PluginSelectionActionPayload
{
    public string Action { get; set; } = "";
    public string ImageBase64 { get; set; } = "";
    public string Text { get; set; } = "";
}

/// <summary>插件向主画布投送渲染结果图 + 结构化元数据的标准载荷。</summary>
public sealed class PluginInsertCardPayload
{
    public string PluginId { get; set; } = "";
    public string CardKind { get; set; } = "";
    public string CardId { get; set; } = "";
    public string ImageBase64 { get; set; } = "";
    public float LogicalWidth { get; set; }
    public float LogicalHeight { get; set; }
    public string MetadataJson { get; set; } = "";
}

/// <summary>插件请求宿主显示轻提示的标准载荷。</summary>
public sealed class PluginToastPayload
{
    public string Message { get; set; } = "";
    public int DurationMs { get; set; } = 2400;
}

/// <summary>插件请求宿主进入屏幕批注协同模式的标准载荷（例如视频展台上直接批注）。</summary>
public sealed class PluginAnnotatePayload
{
    public bool SwitchToDesktopOverlay { get; set; } = true;
    public bool SelectPen { get; set; } = true;
}

/// <summary>宿主与插件间标准 IPC 方法名常量（Step 2 预留，供 Step 3 AI 与二期真题库/展台复用）。</summary>
public static class PluginIpcMethods
{
    public const string Ping = "ping";
    public const string Ready = "ready";
    public const string ShowWindow = "show_window";
    public const string HideWindow = "hide_window";
    public const string Shutdown = "shutdown";
    public const string SyncTheme = "sync_theme";
    public const string InvokeSelectionAction = "invoke_selection_action";
    public const string RenderCard = "render_card";
    public const string InsertImageCard = "insert_image_card";
    public const string InsertPages = "insert_pages";
    public const string RequestSelectionSnapshot = "request_selection_snapshot";
    public const string RequestToast = "request_toast";
    public const string RequestAnnotateOverlay = "request_annotate_overlay";
    public const string KeepAlive = "keep_alive";
}
