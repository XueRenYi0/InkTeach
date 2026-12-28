// [职责] 轻量配置导出/导入（.inkconfig.json）与历史清理默认 1 年的单元测试。
// [测试] --unittest ConfigTransfer

using System.IO;
using System.Text.Json;
using InkEngine;

namespace InkTeach;

internal static class UnitTestsConfigTransfer
{
    [UnitTest]
    internal static void History_DefaultIsOneYear_AndZeroIsForever()
    {
        Check.Equal(365, InkHistory.RetentionDays(null));
        Check.Equal(365, InkHistory.RetentionDays(""));
        Check.Equal(365, InkHistory.RetentionDays("365"));
        Check.Equal(365, InkHistory.RetentionDays("unknown"));
        Check.Equal(0, InkHistory.RetentionDays("0"));
        Check.Equal(0, InkHistory.RetentionDays("forever"));
        Check.Equal(90, InkHistory.RetentionDays("90"));
        Check.Equal(30, InkHistory.RetentionDays("30"));
        Check.Equal(7, InkHistory.RetentionDays("7"));

        string oldPpt = PptStore.RootOverride;
        string oldDoc = DocStore.RootOverride;
        string oldHist = BoardHistory.DirOverride;
        string oldBackup = InkFileStore.BackupDirOverride;
        string root = Path.Combine(SelfTestTemp.Root, "inkteach-history-unittest");
        try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 清理失败不影响测试 */ }
        try
        {
            PptStore.RootOverride = Path.Combine(root, "ppt");
            DocStore.RootOverride = Path.Combine(root, "doc");
            BoardHistory.DirOverride = Path.Combine(root, "history");
            InkFileStore.BackupDirOverride = Path.Combine(root, "backup");

            DateTime old = DateTime.UtcNow.AddDays(-400);
            DateTime recent = DateTime.UtcNow.AddDays(-2);
            string pptOld = Path.Combine(PptStore.Root, "oldshot", "1.inkb");
            string pptNew = Path.Combine(PptStore.Root, "newshot", "1.inkb");
            string docOld = Path.Combine(DocStore.Root, "oldkey", "0.inkb");
            string docNew = Path.Combine(DocStore.Root, "newkey", "0.inkb");
            string histOld = Path.Combine(BoardHistory.Dir, "old.inkb");
            string histNew = Path.Combine(BoardHistory.Dir, "new.inkb");
            string backupOld = Path.Combine(InkFileStore.BackupDir, "old.inkb");
            string backupNew = Path.Combine(InkFileStore.BackupDir, "new.inkb");

            WriteFileWithTime(pptOld, old);
            WriteFileWithTime(pptNew, recent);
            WriteFileWithTime(docOld, old);
            WriteFileWithTime(docNew, recent);
            WriteFileWithTime(histOld, old);
            WriteFileWithTime(histNew, recent);
            WriteFileWithTime(backupOld, old);
            WriteFileWithTime(backupNew, recent);
            string keepAutoSave = Path.Combine(root, "autosave.ink");
            string keepManual = Path.Combine(root, "manual.inkb");
            WriteFileWithTime(keepAutoSave, old);
            WriteFileWithTime(keepManual, old);

            var (files, dirs) = InkHistory.Sweep(365);
            Check.True(files >= 4, $"应清理 4 个超期文件（PPT/Doc/历史/备份），实际 {files}");
            Check.True(dirs >= 2, $"应删掉 2 个清空目录（PPT 课件目录 / 文档批注目录），实际 {dirs}");
            Check.True(!File.Exists(pptOld), "超期 PPT 缓存应被删除");
            Check.True(File.Exists(pptNew), "未超期 PPT 缓存不能删");
            Check.True(!File.Exists(docOld), "超期文档批注缓存应被删除");
            Check.True(File.Exists(docNew), "未超期文档批注缓存不能删");
            Check.True(!File.Exists(histOld), "超期历史板书应被删除");
            Check.True(File.Exists(histNew), "未超期历史板书不能删");
            Check.True(!File.Exists(backupOld), "超期打开前备份应被删除");
            Check.True(File.Exists(backupNew), "未超期打开前备份不能删");
            Check.True(!Directory.Exists(Path.Combine(PptStore.Root, "oldshot")), "清空的 PPT 缓存目录应删除");
            Check.True(!Directory.Exists(Path.Combine(DocStore.Root, "oldkey")), "清空的文档批注目录应删除");
            Check.True(File.Exists(keepAutoSave), "当前板书 autosave.ink 不在清理范围");
            Check.True(File.Exists(keepManual), "用户手动保存的 .inkb 不在清理范围");

            WriteFileWithTime(Path.Combine(BoardHistory.Dir, "old2.inkb"), old);
            var zero = InkHistory.Sweep(0);
            Check.True(zero.Files == 0 && zero.Dirs == 0, "保留期 0 = 永久，一份都不删");
            Check.True(File.Exists(Path.Combine(BoardHistory.Dir, "old2.inkb")), "永久档不得删除超期文件");
        }
        finally
        {
            PptStore.RootOverride = oldPpt;
            DocStore.RootOverride = oldDoc;
            BoardHistory.DirOverride = oldHist;
            InkFileStore.BackupDirOverride = oldBackup;
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 清理失败不影响测试 */ }
        }
    }

    [UnitTest]
    internal static void ConfigTransfer_ExportImport_RoundTripAndPrivacyFilter()
    {
        string root = Path.Combine(SelfTestTemp.Root, "inkteach-configtransfer-unittest");
        try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 清理失败不影响测试 */ }
        Directory.CreateDirectory(root);
        try
        {
            string profilesDir = Path.Combine(root, "profiles");
            Directory.CreateDirectory(profilesDir);
            File.WriteAllText(Path.Combine(profilesDir, "active.txt"), "math");
            string profileText = "{\"id\":\"math\",\"name\":\"数学老师\",\"surfaces\":{\"mainBar\":{\"enabled\":true,\"items\":[\"bar.ball\",\"tool.pen\"]}}}";
            File.WriteAllText(Path.Combine(profilesDir, "math.inkprofile.json"), profileText);

            var keys = KeyMap.Default();
            Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.ToggleBoard,
                new KeyChord(KeyChord.ModCtrl | KeyChord.ModShift, 'B'), out string keyErr),
                "改键准备失败：" + keyErr);
            Check.True(keys.TryClear(KeyScope.Global, KeyAction.ToolPen),
                "清空全局画笔准备失败");
            var prefs = new Dictionary<string, string>
            {
                ["profile"] = "custom",
                ["dark"] = "1",
                ["unpinned"] = "freeze",
                ["cellOrder"] = "bar.ball,tool.pen",
                ["assistiveDot"] = "1",
                ["captureBoardSamePage"] = "1",
                ["penOpacity"] = "0.4",
                ["radialSectors"] = "color,highlighter,nextColor,marquee,eraser,clear,prevColor,undo",
                ["backupDir"] = @"C:\private\backup",
                ["recentDocs"] = "999999|abc",
                ["privacyConsent"] = "granted",
                ["deviceId"] = "dev-secret",
                ["configDir"] = @"D:\secret",
            };

            string exportPath = Path.Combine(root, "out.inkconfig.json");
            Check.True(ConfigTransfer.Export(exportPath, keys, prefs, profilesDir, out string err),
                "导出失败：" + err);
            Check.True(File.Exists(exportPath), "导出文件必须落盘");
            string raw = File.ReadAllText(exportPath);
            foreach (string secret in new[] { "backupDir", "recentDocs", "privacyConsent", "deviceId", "configDir", "dev-secret" })
                Check.True(!raw.Contains(secret, StringComparison.Ordinal), "导出泄露本机私有项：" + secret);

            Check.True(ConfigTransfer.Import(exportPath, out var bundle, out err), "导入失败：" + err);
            Check.True(bundle != null, "导入应返回 bundle");
            Check.Equal("custom", bundle.UiPrefs.TryGetValue("profile", out var vProf) ? vProf : null);
            Check.Equal("1", bundle.UiPrefs.TryGetValue("dark", out var vDark) ? vDark : null);
            Check.Equal("freeze", bundle.UiPrefs.TryGetValue("unpinned", out var vUnpin) ? vUnpin : null);
            Check.Equal("bar.ball,tool.pen", bundle.UiPrefs.TryGetValue("cellOrder", out var vOrder) ? vOrder : null);
            Check.Equal("1", bundle.UiPrefs.TryGetValue("assistiveDot", out var vDot) ? vDot : null);
            Check.Equal("1", bundle.UiPrefs.TryGetValue("captureBoardSamePage", out var vCapture) ? vCapture : null);
            Check.Equal("0.4", bundle.UiPrefs.TryGetValue("penOpacity", out var vPenOpacity) ? vPenOpacity : null);
            Check.Equal("None", bundle.Keys.TryGetValue("Global.ToolPen", out var vCleared) ? vCleared : null);
            Check.True(bundle.UiPrefs.TryGetValue("radialSectors", out var vSectors)
                       && vSectors == "color,highlighter,nextColor,marquee,eraser,clear,prevColor,undo",
                       "呼出盘偏好应往返一致");
            foreach (string privateKey in new[] { "backupDir", "recentDocs", "privacyConsent", "deviceId", "configDir" })
                Check.True(!bundle.UiPrefs.ContainsKey(privateKey), "导入结果不得包含私有项：" + privateKey);
            Check.Equal("math", bundle.ActiveProfileId);
            Check.True(!string.IsNullOrEmpty(bundle.ActiveProfileJson)
                       && bundle.ActiveProfileJson.Contains("数学老师", StringComparison.Ordinal),
                       "activeProfile 应完整保留");
            using (var doc = JsonDocument.Parse(bundle.ActiveProfileJson))
                Check.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
            Check.Equal("Ctrl+Shift+B",
                bundle.Keys.TryGetValue("Annotation.ToggleBoard", out var vChord) ? vChord : null);

            string profilesOut = Path.Combine(root, "profiles-out");
            Check.True(ConfigTransfer.ApplyProfileFile(profilesOut, "../evil/math?",
                bundle.ActiveProfileJson, out string appliedId, out err), "ApplyProfileFile 失败：" + err);
            Check.True(appliedId.Length > 0 && !appliedId.Contains("..", StringComparison.Ordinal)
                       && !appliedId.Contains('/', StringComparison.Ordinal),
                       "Profile id 必须清理非法路径字符：" + appliedId);
            Check.True(File.Exists(Path.Combine(profilesOut, appliedId + ".inkprofile.json")),
                "Profile 文件应原子写入");
            Check.Equal(appliedId, File.ReadAllText(Path.Combine(profilesOut, "active.txt")).Trim());
            Check.True(!Directory.GetFiles(profilesOut, "*.tmp").Any(), "不应留下 .tmp 临时文件");

            string filterPath = Path.Combine(root, "filter.inkconfig.json");
            File.WriteAllText(filterPath,
                "{\"format\":\"InkTeachConfig\",\"schemaVersion\":1,\"keys\":{},\"uiPrefs\":{\"deviceId\":\"evil\",\"backupDir\":\"X\",\"dark\":\"1\"},\"activeProfileId\":\"\",\"activeProfile\":null}");
            Check.True(ConfigTransfer.Import(filterPath, out var filtered, out err), "黑名单过滤样例应可读：" + err);
            Check.True(!filtered.UiPrefs.ContainsKey("deviceId") && !filtered.UiPrefs.ContainsKey("backupDir"),
                "导入时必须再次过滤黑名单私有项");
            Check.Equal("1", filtered.UiPrefs.TryGetValue("dark", out var vFilteredDark) ? vFilteredDark : null);

            string badPath = Path.Combine(root, "bad.inkconfig.json");
            File.WriteAllText(badPath, "{ not json");
            Check.True(!ConfigTransfer.Import(badPath, out var badBundle, out string badErr)
                       && badBundle == null && !string.IsNullOrEmpty(badErr),
                "坏 JSON 应安全返回 false 并给出原因");
            string notCfg = Path.Combine(root, "notcfg.json");
            File.WriteAllText(notCfg, "{\"format\":\"Other\",\"schemaVersion\":1}");
            Check.True(!ConfigTransfer.Import(notCfg, out _, out string notCfgErr)
                       && !string.IsNullOrEmpty(notCfgErr), "非配置 JSON 应返回 false");
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 清理失败不影响测试 */ }
        }
    }

    private static void WriteFileWithTime(string path, DateTime utc)
    {
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, "x");
        File.SetLastWriteTimeUtc(path, utc);
    }
}
