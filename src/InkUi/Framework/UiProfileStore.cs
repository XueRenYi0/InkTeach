// [职责] Profile v2 文件存储：每 Profile 一个 .inkprofile.json、active.txt、原子写盘、旧 settings 备份与迁移（P2 数据层，不接界面）。
// [测试] --unittest UiProfile / --profiletest
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace InkUi;

/// <summary>启动 Profile 的解析来源（用于日志和是否走 legacy mtime 兼容规则）。</summary>
internal enum UiProfileResolutionSource
{
    RequestedArgument,
    ActiveFile,
    Legacy,
    Created,
}

/// <summary>
/// 启动 Profile 选择的纯逻辑：
///   --profile 参数有效 &gt; active.txt 有效 &gt; legacy 存在 &gt; 新建 legacy。
/// legacy 保留老用户兼容规则（settings 较新时以旧 prefs 为准），其余显式/用户 Profile 直接生效。
/// </summary>
internal static class UiProfileStartup
{
    public const string LegacyId = "legacy";

    public static bool IsLegacy(string id)
        => string.Equals(id, LegacyId, StringComparison.OrdinalIgnoreCase);

    public static string PickId(string requestedId, bool requestedValid,
                                string activeId, bool activeValid, bool legacyExists,
                                out UiProfileResolutionSource source)
    {
        if (!string.IsNullOrWhiteSpace(requestedId) && requestedValid)
        {
            source = UiProfileResolutionSource.RequestedArgument;
            return UiProfileStore.SanitizeId(requestedId);
        }
        if (!string.IsNullOrWhiteSpace(activeId) && activeValid)
        {
            source = UiProfileResolutionSource.ActiveFile;
            return UiProfileStore.SanitizeId(activeId);
        }
        if (legacyExists)
        {
            source = UiProfileResolutionSource.Legacy;
            return LegacyId;
        }
        source = UiProfileResolutionSource.Created;
        return LegacyId;
    }

    /// <summary>是否用 Profile 的主条接管旧 UI：显式参数或非 legacy 始终接管；legacy 沿用 mtime 规则。</summary>
    public static bool ShouldApplyMainBar(string chosenId, UiProfileResolutionSource source,
                                          DateTime settingsTimeUtc, DateTime profileTimeUtc)
        => source == UiProfileResolutionSource.RequestedArgument
           || !IsLegacy(chosenId)
           || settingsTimeUtc <= profileTimeUtc;
}

internal sealed class UiProfileFileInfo
{
    public string Id;
    public string Name;
    public string Path;
    public string Error;
}

/// <summary>
/// Profile 存储目录：
///   profiles\default.inkprofile.json
///   profiles\legacy.inkprofile.json
///   profiles\active.txt
/// 文件内容就是 UiProfileJson 的 schema v1；不依赖反射/AOT 不安全 API。
/// </summary>
internal sealed class UiProfileStore
{
    public const string FileSuffix = ".inkprofile.json";
    public const string ActiveFileName = "active.txt";
    public const string SettingsBackupSuffix = ".before-profile-v2";

    public string Root { get; }

    public UiProfileStore(string root)
    {
        Root = Path.GetFullPath(root ?? throw new ArgumentNullException(nameof(root)));
    }

    public static string DefaultRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "InkTeach", "profiles");

    public string ActiveFilePath => Path.Combine(Root, ActiveFileName);

    public string ProfilePath(string id) => Path.Combine(Root, SanitizeId(id) + FileSuffix);

    public static string SanitizeId(string raw)
    {
        string s = (raw ?? "").Trim();
        if (s.Length == 0) return "profile";
        var sb = new StringBuilder(s.Length);
        foreach (char ch in s)
        {
            bool valid = ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' or '.';
            sb.Append(valid ? ch : '-');
        }
        string result = sb.ToString().Trim('.', '-');
        if (result.Length == 0) return "profile";
        if (result.Length > 64) result = result[..64];
        return result;
    }

    /// <summary>空目录时建立 default；active 无效时回落到 default 或第一个有效文件。不覆盖已有文件。</summary>
    public bool TryEnsureInitialized(out string activeId, out string error)
    {
        activeId = "";
        error = "";
        try
        {
            Directory.CreateDirectory(Root);
            var files = ListProfiles();
            bool hasValid = false;
            foreach (var f in files) if (f.Error == null) { hasValid = true; break; }

            if (!hasValid)
            {
                var d = UiProfileTemplates.CreateDefault();
                if (!TrySave(d, out error)) return false;
                if (!TrySetActive(d.Id, out error)) return false;
                activeId = d.Id;
                return true;
            }

            string wanted = ReadActiveId();
            if (!string.IsNullOrEmpty(wanted) && TryLoad(wanted, out _, out _))
            {
                activeId = wanted;
                return true;
            }

            string fallback = File.Exists(ProfilePath("default")) ? "default" : "";
            if (fallback.Length == 0)
                foreach (var f in files)
                    if (f.Error == null) { fallback = f.Id; break; }
            if (fallback.Length == 0) { error = "没有可用的 Profile 文件"; return false; }
            if (!TrySetActive(fallback, out error)) return false;
            activeId = fallback;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public string ReadActiveId()
    {
        try
        {
            if (!File.Exists(ActiveFilePath)) return "";
            return File.ReadAllText(ActiveFilePath, Encoding.UTF8).Trim();
        }
        catch { return ""; }
    }

    public bool TrySetActive(string id, out string error)
    {
        error = "";
        try
        {
            Directory.CreateDirectory(Root);
            if (!TryWriteAllTextAtomic(ActiveFilePath, SanitizeId(id), out error)) return false;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryLoad(string id, out UiProfile profile, out string error)
    {
        profile = null;
        error = "";
        string path = ProfilePath(id);
        try
        {
            if (!File.Exists(path)) { error = "找不到 Profile 文件：" + path; return false; }
            string json = File.ReadAllText(path, Encoding.UTF8);
            if (!UiProfileJson.TryParse(json, out profile, out error)) return false;
            if (string.IsNullOrWhiteSpace(profile.Id)) profile.Id = SanitizeId(id);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TrySave(UiProfile profile, out string error)
    {
        error = "";
        if (profile == null) { error = "Profile 为空"; return false; }
        profile.Id = SanitizeId(profile.Id);
        if (profile.Name == null) profile.Name = "";
        try
        {
            Directory.CreateDirectory(Root);
            string json = UiProfileJson.Serialize(profile);
            return TryWriteAllTextAtomic(ProfilePath(profile.Id), json, out error);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>列出目录里的 Profile；坏文件不崩溃，带 Error 返回，供 UI 标记/修复。</summary>
    public List<UiProfileFileInfo> ListProfiles()
    {
        var list = new List<UiProfileFileInfo>();
        try
        {
            if (!Directory.Exists(Root)) return list;
            foreach (var path in Directory.GetFiles(Root, "*" + FileSuffix))
            {
                string id = Path.GetFileName(path);
                id = id[..^FileSuffix.Length];
                var info = new UiProfileFileInfo { Id = id, Name = id, Path = path };
                try
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    if (UiProfileJson.TryParse(json, out var p, out string err))
                    {
                        info.Id = SanitizeId(string.IsNullOrWhiteSpace(p.Id) ? id : p.Id);
                        info.Name = p.Name ?? id;
                    }
                    else info.Error = err;
                }
                catch (Exception ex) { info.Error = ex.Message; }
                list.Add(info);
            }
        }
        catch { /* 列目录失败返回已读到的部分（调用方提示，不崩溃） */ }
        list.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.Ordinal));
        return list;
    }

    public static bool IsBuiltInId(string id)
        => id is "default" or "minimal" or "legacy";

    /// <summary>P3：复制一个 Profile 为新 id（内置模板也可以作为来源）；不覆盖已有目标、不改 active。</summary>
    public bool TryCopy(string sourceId, string newId, string newName, out UiProfile created, out string error)
    {
        created = null;
        error = "";
        UiProfile src;
        if (!TryLoad(sourceId, out src, out error))
        {
            if (string.Equals(sourceId, "minimal", StringComparison.OrdinalIgnoreCase))
            {
                src = UiProfileTemplates.CreateMinimal();
                error = "";
            }
            else return false;
        }
        string id = SanitizeId(newId);
        if (string.IsNullOrWhiteSpace(newId)) { error = "新 Profile id 不能为空"; return false; }
        if (File.Exists(ProfilePath(id))) { error = "已存在 Profile：" + id; return false; }
        var copy = UiProfileJson.TryParse(UiProfileJson.Serialize(src), out var parsed, out _) ? parsed : src;
        copy.Id = id;
        copy.Name = string.IsNullOrWhiteSpace(newName) ? (src.Name ?? id) + " 副本" : newName;
        if (!TrySave(copy, out error)) return false;
        created = copy;
        return true;
    }

    /// <summary>P3：删除用户 Profile；内置 default/minimal/legacy 不可删除；删掉 active 时回落到 default 或第一个有效项。</summary>
    public bool TryDelete(string id, out string error)
    {
        error = "";
        string sid = SanitizeId(id);
        if (IsBuiltInId(sid)) { error = "内置 Profile 不可删除：" + sid; return false; }
        try
        {
            string path = ProfilePath(sid);
            if (!File.Exists(path)) { error = "找不到 Profile 文件：" + path; return false; }
            File.Delete(path);
            if (string.Equals(ReadActiveId(), sid, StringComparison.OrdinalIgnoreCase))
            {
                string fallback = File.Exists(ProfilePath("default")) ? "default" : "";
                if (fallback.Length == 0)
                    foreach (var f in ListProfiles())
                        if (f.Error == null) { fallback = f.Id; break; }
                if (fallback.Length > 0) TrySetActive(fallback, out _);
            }
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    /// <summary>P3：导出单个 Profile 为 .inkprofile（JSON 文件，保留 id/name/全部表面与偏好）。</summary>
    public bool TryExport(string id, string destPath, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(destPath)) { error = "导出路径为空"; return false; }
        if (!TryLoad(id, out var p, out error)) return false;
        try { return TryWriteAllTextAtomic(destPath, UiProfileJson.Serialize(p), out error); }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    /// <summary>
    /// P3：导入 .inkprofile。先按当前工作区口径校验（安全/保底/容量 Error 拒绝），
    /// id 冲突时自动加 -2/-3… 不覆盖现有 Profile；不改变 active（由编辑器/用户确认）。
    /// </summary>
    public bool TryImport(string sourcePath, out string importedId, out UiProfile imported, out string error)
    {
        importedId = "";
        imported = null;
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            { error = "找不到导入文件：" + sourcePath; return false; }
            string json = File.ReadAllText(sourcePath, Encoding.UTF8);
            if (!UiProfileJson.TryParse(json, out var p, out error)) return false;
            var validation = UiProfileValidator.Validate(p, new UiLayoutContext());
            if (validation.HasErrors)
            {
                foreach (var issue in validation.Issues)
                    if (issue.Severity == UiIssueSeverity.Error) { error = issue.Code + ": " + issue.Message; break; }
                return false;
            }
            string baseId = SanitizeId(string.IsNullOrWhiteSpace(p.Id) ? "imported" : p.Id);
            string id = baseId;
            for (int n = 2; File.Exists(ProfilePath(id)) && n < 1000; n++) id = baseId + "-" + n;
            p.Id = id;
            if (!TrySave(p, out error)) return false;
            importedId = id;
            imported = p;
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    /// <summary>
    /// 老 settings.json → legacy Profile。先备份 settings，成功后 active=legacy。
    /// 已存在 legacy 文件时不覆盖（保留用户后来在编辑器里的修改）。
    /// </summary>
    public bool TryMigrateLegacy(string profileMode, string unpinnedCsv, string cellOrderCsv,
                                 string settingsPath, out string activeId, out List<string> ignoredKeys, out string error)
    {
        activeId = "";
        ignoredKeys = new List<string>();
        error = "";

        if (!string.IsNullOrEmpty(settingsPath) &&
            !TryBackupSettings(settingsPath, out _, out error))
            return false;

        try
        {
            Directory.CreateDirectory(Root);
            string legacyPath = ProfilePath("legacy");
            if (File.Exists(legacyPath))
            {
                if (!TryLoad("legacy", out _, out error)) return false;
            }
            else
            {
                var p = UiProfileMigration.MigrateLegacy(profileMode, unpinnedCsv, cellOrderCsv, out ignoredKeys);
                if (!TrySave(p, out error)) return false;
            }
            if (!TrySetActive("legacy", out error)) return false;
            activeId = "legacy";
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>把 settings.json 备份为 settings.json.before-profile-v2；已有备份不覆盖（保留第一次）。</summary>
    public static bool TryBackupSettings(string settingsPath, out string backupPath, out string error)
    {
        backupPath = "";
        error = "";
        if (string.IsNullOrWhiteSpace(settingsPath)) { error = "settings 路径为空"; return false; }
        try
        {
            if (!File.Exists(settingsPath)) return true; // 新装：没有旧配置，无需备份
            backupPath = settingsPath + SettingsBackupSuffix;
            if (File.Exists(backupPath)) return true;
            string tmp = backupPath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(settingsPath, tmp, overwrite: false);
                File.Move(tmp, backupPath);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); }
                catch { /* 清理临时备份失败不影响结果 */ }
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>同目录临时文件 + flush + Move；失败不留下半份目标文件。</summary>
    private static bool TryWriteAllTextAtomic(string path, string text, out string error)
    {
        error = "";
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var sw = new StreamWriter(fs, new UTF8Encoding(false)))
            {
                sw.Write(text ?? "");
                sw.Flush();
                fs.Flush(flushToDisk: true);
            }
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); }
            catch { /* 临时文件清理失败不影响主流程 */ }
        }
    }
}
