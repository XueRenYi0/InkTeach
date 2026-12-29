// [职责] 轻量配置的导出与导入（.inkconfig.json）：工具栏 Profile、快捷键、外观/书写/呼出盘偏好，不含板书、课件批注、名单与 AI 密钥。
// [测试] --unittest ConfigTransfer

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace InkEngine;

/// <summary>轻量配置包：键位表 + 界面偏好 + 当前 Profile 原文。</summary>
internal sealed class ConfigBundle
{
    public Dictionary<string, string> Keys = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> UiPrefs = new(StringComparer.Ordinal);
    public string ActiveProfileId;
    public string ActiveProfileJson;
}

/// <summary>
/// 轻量配置传输（NativeAOT 零反射：只用 Utf8JsonWriter / JsonDocument）。
/// 本机私有/路径偏好（黑名单）导出时过滤、导入时保留本机原值，绝不覆盖。
/// </summary>
internal static class ConfigTransfer
{
    public const string FormatName = "InkTeachConfig";
    public const int SchemaVersion = 1;

    private static readonly HashSet<string> PrivatePrefs = new(StringComparer.OrdinalIgnoreCase)
    {
        "backupDir", "configDir", "recentDocs", "lastDocDir", "lastExportDir",
        "privacyConsent", "deviceId", "autoStart", "fileOpenWith", "fileOpenWithExe", "fileOpenWithOff", "desktopShortcuts",
        // 引擎实际使用的本机/隐私键（同样的隔离语义）
        "privacy.consent", "privacy.ver", "privacy.at", "autostart",
    };

    public static bool IsPrivatePref(string key)
        => !string.IsNullOrEmpty(key) && PrivatePrefs.Contains(key);

    /// <summary>导出配置到 <paramref name="filePath"/>（原子落盘）。返回 false 时 error 是原因。</summary>
    public static bool Export(string filePath, KeyMap keys, IReadOnlyDictionary<string, string> uiPrefs,
                              string profilesDir, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(filePath)) { error = "没有选择保存位置"; return false; }
        if (keys == null) { error = "键位表为空"; return false; }

        string activeId = "";
        string profileJson = null;
        if (!string.IsNullOrWhiteSpace(profilesDir))
        {
            activeId = ReadActiveProfileId(profilesDir);
            if (activeId.Length > 0)
            {
                string profilePath = Path.Combine(profilesDir, activeId + ".inkprofile.json");
                if (File.Exists(profilePath))
                {
                    try { profileJson = File.ReadAllText(profilePath, Encoding.UTF8); }
                    catch (Exception ex) { error = "读当前 Profile 失败：" + ex.Message; return false; }
                    if (!TryValidateJsonObject(profileJson, out string why))
                    { error = "当前 Profile 文件不合法：" + why; return false; }
                }
            }
        }

        string json;
        try
        {
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions
                   {
                       Indented = true,
                       Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                   }))
                WriteExportDocument(writer, keys, uiPrefs, activeId, profileJson);
            json = Encoding.UTF8.GetString(ms.ToArray());
        }
        catch (Exception ex) { error = "生成配置失败：" + ex.Message; return false; }

        if (!WriteAtomic(filePath, json, out string ioErr))
        {
            error = "写配置失败：" + ioErr;
            return false;
        }
        return true;
    }

    private static void WriteExportDocument(Utf8JsonWriter writer, KeyMap keys,
                                             IReadOnlyDictionary<string, string> uiPrefs,
                                             string activeId, string profileJson)
    {
        writer.WriteStartObject();
        writer.WriteString("format", FormatName);
        writer.WriteNumber("schemaVersion", SchemaVersion);
        writer.WriteString("exportedAt", DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture));

        writer.WritePropertyName("keys");
        writer.WriteStartObject();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in keys.Bindings)
        {
            if (b == null) continue;
            string key = $"{b.Scope}.{b.Action}";
            if (!seen.Add(key)) continue;      // 同一动作的别名只写生效的那一条
            writer.WriteString(key, b.Chord.IsValid ? b.Chord.ToString() : KeyChord.ClearToken);
        }
        writer.WriteEndObject();

        writer.WritePropertyName("uiPrefs");
        writer.WriteStartObject();
        if (uiPrefs != null)
        {
            foreach (var kv in uiPrefs)
            {
                if (string.IsNullOrEmpty(kv.Key) || IsPrivatePref(kv.Key)) continue;
                writer.WriteString(kv.Key, kv.Value ?? "");
            }
        }
        writer.WriteEndObject();

        writer.WriteString("activeProfileId", activeId ?? "");
        if (!string.IsNullOrEmpty(profileJson))
        {
            writer.WritePropertyName("activeProfile");
            using var doc = JsonDocument.Parse(profileJson);
            doc.RootElement.WriteTo(writer);
        }
        else
        {
            writer.WriteNull("activeProfile");
        }
        writer.WriteEndObject();
    }

    /// <summary>导入配置：坏文件/非配置 JSON 返回 false + 中文原因，绝不抛未处理异常。</summary>
    public static bool Import(string filePath, out ConfigBundle bundle, out string error)
    {
        bundle = null;
        error = null;
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        { error = "配置文件不存在"; return false; }

        try
        {
            string text = File.ReadAllText(filePath, Encoding.UTF8);
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            { error = "这不是 InkTeach 配置文件（顶层必须是 JSON 对象）"; return false; }

            if (!root.TryGetProperty("format", out var fmt) || fmt.ValueKind != JsonValueKind.String
                || fmt.GetString() != FormatName)
            { error = "这不是 InkTeach 配置文件（format 不是 InkTeachConfig）"; return false; }

            if (!root.TryGetProperty("schemaVersion", out var ver) || ver.ValueKind != JsonValueKind.Number
                || !ver.TryGetInt32(out int schema) || schema < 1)
            { error = "配置版本不认识（schemaVersion 需为 ≥ 1 的数字）"; return false; }

            var result = new ConfigBundle();
            ReadStringMap(root, "keys", result.Keys, filterPrivate: false);
            ReadStringMap(root, "uiPrefs", result.UiPrefs, filterPrivate: true);

            if (root.TryGetProperty("activeProfileId", out var pid) && pid.ValueKind == JsonValueKind.String)
                result.ActiveProfileId = SanitizeProfileId(pid.GetString());

            if (root.TryGetProperty("activeProfile", out var profile))
            {
                if (profile.ValueKind == JsonValueKind.Object)
                    result.ActiveProfileJson = profile.GetRawText();
                else if (profile.ValueKind != JsonValueKind.Null && profile.ValueKind != JsonValueKind.Undefined)
                { error = "activeProfile 必须是 JSON 对象"; return false; }
            }

            bundle = result;
            return true;
        }
        catch (JsonException ex) { error = "配置文件不是合法的 JSON：" + ex.Message; return false; }
        catch (Exception ex) { error = "读取配置失败：" + ex.Message; return false; }
    }

    private static void ReadStringMap(JsonElement root, string name,
                                      Dictionary<string, string> target, bool filterPrivate)
    {
        if (!root.TryGetProperty(name, out var map) || map.ValueKind != JsonValueKind.Object) return;
        foreach (var prop in map.EnumerateObject())
        {
            if (string.IsNullOrEmpty(prop.Name)) continue;
            if (filterPrivate && IsPrivatePref(prop.Name)) continue;
            if (prop.Value.ValueKind == JsonValueKind.String)
                target[prop.Name] = prop.Value.GetString() ?? "";
            else if (prop.Value.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
                target[prop.Name] = prop.Value.GetRawText();
        }
    }

    /// <summary>把导入的 Profile 原文原子写入 profiles/&lt;id&gt;.inkprofile.json 并切 active.txt。</summary>
    public static bool ApplyProfileFile(string profilesDir, string activeProfileId, string activeProfileJson,
                                        out string appliedId, out string error)
    {
        appliedId = "";
        error = null;
        if (string.IsNullOrWhiteSpace(profilesDir)) { error = "Profile 目录为空"; return false; }
        if (string.IsNullOrWhiteSpace(activeProfileJson)) { error = "Profile 内容为空"; return false; }
        if (!TryValidateJsonObject(activeProfileJson, out string why))
        { error = "Profile 不是合法的 JSON 对象：" + why; return false; }
        string id = SanitizeProfileId(activeProfileId);
        if (id.Length == 0) id = "profile";

        try
        {
            string dir = Path.GetFullPath(profilesDir);
            Directory.CreateDirectory(dir);
            string profilePath = Path.Combine(dir, id + ".inkprofile.json");
            if (!WriteAtomic(profilePath, activeProfileJson, out string err1))
            { error = "写 Profile 失败：" + err1; return false; }
            if (!WriteAtomic(Path.Combine(dir, "active.txt"), id, out string err2))
            { error = "写 active.txt 失败：" + err2; return false; }
            appliedId = id;
            return true;
        }
        catch (Exception ex) { error = "写入 Profile 失败：" + ex.Message; return false; }
    }

    private static string ReadActiveProfileId(string profilesDir)
    {
        try
        {
            string activePath = Path.Combine(profilesDir, "active.txt");
            if (!File.Exists(activePath)) return "";
            return SanitizeProfileId(File.ReadAllText(activePath, Encoding.UTF8).Trim());
        }
        catch { return ""; }
    }

    private static string SanitizeProfileId(string raw)
    {
        string s = (raw ?? "").Trim();
        if (s.Length == 0) return "";
        var sb = new StringBuilder(s.Length);
        foreach (char ch in s)
            sb.Append(ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' or '.' ? ch : '-');
        string result = sb.ToString().Trim('.', '-');
        if (result.Length == 0) result = "profile";
        if (result.Length > 64) result = result[..64];
        return result;
    }

    private static bool TryValidateJsonObject(string json, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(json)) { error = "内容为空"; return false; }
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            { error = "不是 JSON 对象"; return false; }
            return true;
        }
        catch (JsonException ex) { error = ex.Message; return false; }
    }

    private static bool WriteAtomic(string path, string text, out string error)
    {
        error = null;
        string tmp = path + ".tmp";
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var sw = new StreamWriter(fs, new UTF8Encoding(false)))
            {
                sw.Write(text ?? "");
                sw.Flush();
                fs.Flush(true);
            }
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            try { if (File.Exists(tmp)) File.Delete(tmp); }
            catch { /* 清理临时文件失败不影响主流程 */ }
            return false;
        }
    }
}

public partial class InkEngine
{
    /// <summary>「设置 → 数据与隐私 → 导出配置…」。</summary>
    internal void ExportConfigFromUi()
    {
        if (!ExportDialogEnabled) { SetInkStatus("自检模式不弹对话框"); return; }
        string dir = GetUiPref("configDir");
        string suggested = $"InkTeach配置-{DateTime.Now:yyyyMMdd-HHmm}.inkconfig.json";
        string path;
        BorrowFocusForDialog();
        ExportDialogOpen = true;
        try { path = ExportFileDialog.AskForConfigSave(OwnerHwnd(), suggested, dir); }
        catch (Exception ex) { SetInkStatus("弹保存对话框失败：" + ex.Message); return; }
        finally { ExportDialogOpen = false; ReturnFocusAfterDialog(); }
        if (string.IsNullOrEmpty(path)) { SetInkStatus("已取消"); return; }

        SetUiPref("configDir", Path.GetDirectoryName(path) ?? "");
        string settingsDir = Path.GetDirectoryName(InkSettings.FilePath) ?? "";
        string profilesDir = Path.Combine(settingsDir, "profiles");
        if (ConfigTransfer.Export(path, Keys, UiPrefs, profilesDir, out string err))
            SetInkStatus("配置已导出：" + path);
        else
            SetInkStatus("导出配置失败：" + err);
    }

    /// <summary>「设置 → 数据与隐私 → 导入配置…」。</summary>
    internal void ImportConfigFromUi()
    {
        if (!ExportDialogEnabled) { SetInkStatus("自检模式不弹对话框"); return; }
        string dir = GetUiPref("configDir");
        string path;
        BorrowFocusForDialog();
        ExportDialogOpen = true;
        try { path = ExportFileDialog.AskForConfigOpen(OwnerHwnd(), dir); }
        catch (Exception ex) { SetInkStatus("弹打开对话框失败：" + ex.Message); return; }
        finally { ExportDialogOpen = false; ReturnFocusAfterDialog(); }
        if (string.IsNullOrEmpty(path)) { SetInkStatus("已取消"); return; }

        SetUiPref("configDir", Path.GetDirectoryName(path) ?? "");
        if (ImportConfigFile(path, out string status)) SetInkStatus(status);
        else SetInkStatus("导入配置失败：" + status);
    }

    /// <summary>导入并热生效（供界面与自检直接调用）；不合法时现有数据一字节不动。</summary>
    internal bool ImportConfigFile(string path, out string message)
    {
        message = "";
        if (!ConfigTransfer.Import(path, out var bundle, out string err))
        {
            message = string.IsNullOrEmpty(err) ? "配置文件不合法" : err;
            return false;
        }

        bool hotkeysChanged = ApplyImportedKeys(bundle.Keys);
        ApplyImportedUiPrefs(bundle.UiPrefs);
        if (!ApplyImportedProfile(bundle, out string profileErr))
        {
            message = profileErr;
            return false;
        }

        SyncEnginePrefsAfterImport();
        if (hotkeysChanged) ReRegisterHotkeysAfterConfig();
        try { Ui?.ReloadFromConfig(); }
        catch (Exception ex) { Console.WriteLine("[配置导入] 刷新界面失败：" + ex.Message); }
        _dirty = true;
        NotifyUiStateChanged();
        message = "配置已导入并生效（快捷键、工具栏布局与偏好已更新）";
        return true;
    }

    private bool ApplyImportedKeys(Dictionary<string, string> imported)
    {
        var before = new Dictionary<KeyAction, KeyChord>();
        foreach (var b in Keys.For(KeyScope.Global)) before[b.Action] = b.Chord;

        foreach (var b in Keys.Bindings) b.Chord = b.DefaultChord;
        Keys.Dirty = false;
        int ignored = 0;
        if (imported != null)
        {
            foreach (var kv in imported)
            {
                string[] parts = (kv.Key ?? "").Split('.');
                if (parts.Length != 2
                    || !Enum.TryParse<KeyScope>(parts[0], true, out var scope)
                    || !Enum.TryParse<KeyAction>(parts[1], true, out var action)
                    || Keys.Find(scope, action) == null)
                { ignored++; continue; }
                if (KeyChord.IsClearToken(kv.Value))
                {
                    if (!Keys.TryClear(scope, action)) ignored++;
                    continue;
                }
                if (!KeyChord.TryParse(kv.Value, out var chord, out _)) { ignored++; continue; }
                if (!Keys.TrySet(scope, action, chord, out _)) ignored++;
            }
        }
        Keys.Dirty = false;
        bool changed = false;
        foreach (var b in Keys.For(KeyScope.Global))
        {
            if (!before.TryGetValue(b.Action, out var old) || !old.Equals(b.Chord))
            { changed = true; break; }
        }
        if (ignored > 0) Console.WriteLine($"[配置导入] 忽略 {ignored} 条无效快捷键");
        return changed;
    }

    private void ApplyImportedUiPrefs(Dictionary<string, string> imported)
    {
        var localKeep = new List<KeyValuePair<string, string>>();
        foreach (var kv in UiPrefs)
            if (ConfigTransfer.IsPrivatePref(kv.Key)) localKeep.Add(kv);

        UiPrefs.Clear();
        foreach (var kv in localKeep) UiPrefs[kv.Key] = kv.Value;
        if (imported != null)
        {
            foreach (var kv in imported)
                if (!ConfigTransfer.IsPrivatePref(kv.Key)) UiPrefs[kv.Key] = kv.Value;
        }

        _uiPrefsDirty = true;
        InkSettings.Save(Keys, UiPrefs, UpdateFeed.Url);
        _uiPrefsDirty = false;
        SettingsGate.ClearDue();
    }

    private static bool ApplyImportedProfile(ConfigBundle bundle, out string error)
    {
        error = null;
        if (bundle == null || string.IsNullOrEmpty(bundle.ActiveProfileJson)) return true;
        string settingsDir = Path.GetDirectoryName(InkSettings.FilePath) ?? "";
        string profilesDir = Path.Combine(settingsDir, "profiles");
        if (!ConfigTransfer.ApplyProfileFile(profilesDir, bundle.ActiveProfileId, bundle.ActiveProfileJson,
                                             out string appliedId, out error))
        {
            error = "写入 Profile 失败：" + error;
            return false;
        }
        try
        {
            string profilePath = Path.Combine(profilesDir, appliedId + ".inkprofile.json");
            if (File.Exists(profilePath)) File.SetLastWriteTimeUtc(profilePath, DateTime.UtcNow.AddSeconds(1));
        }
        catch (Exception ex) { Console.WriteLine("[配置导入] 刷新 Profile 时间失败：" + ex.Message); }
        return true;
    }

    private void SyncEnginePrefsAfterImport()
    {
        LoadRadialPrefs();
        LoadPageBarPositionPref();
        LoadTouchPrefs();
        _pageEdge.Enabled = GetUiPref("pageEdge") != "0";
        _pageEdge.EnabledExplicit = GetUiPref("pageEdge") != null;
        if (!_pageEdge.Enabled) _pageEdge.HideInputWindows();
        // 画笔不透明度：导入配置后立刻生效（默认 1.00 = 不透明）。
        RestorePenOpacityPref();
        PptAutoSaveOn = GetUiPref(PptAutoSavePref) != "0";
        DocDarkEye = GetUiPref("docDarkEye") == "1";
        ArrowAction = ArrowActionModePrefs.Parse(GetUiPref(ArrowActionModePrefs.PrefKey));
        BarIdleMode = ParseBarIdleMode(GetUiPref("barOnlyPpt"));
        if (GetUiPref("selMode") == "lasso") SelMode = SelectMode.Lasso;
        RestoreCaptureModePref();
        RestoreCaptureBoardSamePagePref();
        // 白板 / PDF 窗口置顶：导入后立刻按新值归位（以前不重读，导入的值要重开软件才生效）。
        bool pinCanvas = GetUiPref("canvasTopmost") != "0";
        if (pinCanvas != CanvasTopmostOn) SetCanvasTopmostFromUi(pinCanvas);
    }

    private void ReRegisterHotkeysAfterConfig()
    {
        if (_windows.Count == 0) return;
        IntPtr h = _windows[0].Hwnd;
        for (int i = 1; i <= _hotkeyActions.Count; i++) Native.UnregisterHotKey(h, i);
        if (_pptHotkeysOn)
        {
            for (int i = 0; i < _pptActiveHotkeys.Count; i++) Native.UnregisterHotKey(h, PptHotkeyBase + i);
            _pptActiveHotkeys.Clear();
            _pptHotkeysOn = false;
        }
        if (_freezeHotkeysOn)
        {
            for (int i = 0; i < _freezeActiveHotkeys.Count; i++) Native.UnregisterHotKey(h, FreezeHotkeyBase + i);
            _freezeActiveHotkeys.Clear();
            _freezeHotkeysOn = false;
        }
        _hotkeysRegistered = 0;
        RegisterHotkeys();
        SyncPptHotkeys();
        SyncDesktopNavHotkeys();
        SyncFreezeHotkeys();
        HotkeyVersion++;
        NotifyUiStateChanged();
    }
}
