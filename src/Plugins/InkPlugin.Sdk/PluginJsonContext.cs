// [职责] NativeAOT 零反射 JSON 源生成上下文。

using System.Text.Json;
using System.Text.Json.Serialization;

namespace InkPlugin.Sdk;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PluginCatalog))]
[JsonSerializable(typeof(PluginManifestItem))]
[JsonSerializable(typeof(PluginIpcMessage))]
[JsonSerializable(typeof(PluginThemePayload))]
[JsonSerializable(typeof(PluginSelectionActionPayload))]
[JsonSerializable(typeof(PluginInsertCardPayload))]
[JsonSerializable(typeof(PluginToastPayload))]
[JsonSerializable(typeof(PluginAnnotatePayload))]
public sealed partial class PluginJsonContext : JsonSerializerContext
{
    /// <summary>单行紧凑输出上下文（供按行切帧的命名管道 IPC 使用）。</summary>
    public static PluginJsonContext Compact { get; } = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    });
}
