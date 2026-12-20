// [职责] L1 纯逻辑测试：插件 JSON 源生成、双目录优先级、离线包导入与 Zip-Slip 防护、命名管道 IPC、闲置休眠判定。
// [测试] --unittest Plugin

using System.IO.Compression;
using System.Text.Json;
using InkEngine;
using InkPlugin.Sdk;

namespace InkTeach;

internal static class UnitTestsPlugins
{
    [UnitTest]
    internal static void PluginCatalog_JsonSourceGen_RoundTrip()
    {
        var cat = new PluginCatalog
        {
            SchemaVersion = 1,
            Plugins = new List<PluginManifestItem>
            {
                new()
                {
                    Id = "exambank",
                    Name = "真题库",
                    Version = "1.2.3",
                    PluginVersion = "1.2.3",
                    Kind = PluginKind.Process,
                    Description = "按考点与题型检索真题",
                    SizeBytes = 3_456_789,
                    Sha256 = "abcdef123456",
                    Url = "https://example.com/exam.zip",
                    CnUrl = "https://cn.example.com/exam.zip",
                    Entry = "InkPlugin.ExamBank.exe",
                    Capabilities = new[] { "exambank.search", "canvas.insert" },
                },
            },
        };

        string json = JsonSerializer.Serialize(cat, PluginJsonContext.Default.PluginCatalog);
        var back = JsonSerializer.Deserialize(json, PluginJsonContext.Default.PluginCatalog);

        Check.True(back != null && back.Plugins.Count == 1, "反序列化应保留 1 个插件");
        Check.Equal("exambank", back.Plugins[0].Id);
        Check.Equal("1.2.3", back.Plugins[0].PluginVersion);
        Check.Equal(PluginKind.Process, back.Plugins[0].Kind);
        Check.Equal("InkPlugin.ExamBank.exe", back.Plugins[0].Entry);
        Check.Equal(2, back.Plugins[0].Capabilities.Length);
    }

    [UnitTest]
    internal static void PluginPaths_PrefersHigherVersion_AndPortableOnTie()
    {
        string root = NewTestRoot("plugpaths");
        string userDir = Path.Combine(root, "user");
        string portDir = Path.Combine(root, "portable");
        string prevUser = PluginPaths.UserPluginsDirOverride;
        string prevPort = PluginPaths.PortablePluginsDirOverride;

        try
        {
            PluginPaths.UserPluginsDirOverride = userDir;
            PluginPaths.PortablePluginsDirOverride = portDir;

            WritePlugin(Path.Combine(userDir, "pdfium"), "pdfium", "157.0.8086.0", "pdfium.dll");
            string found1 = PluginPaths.FindInstalledEntry("pdfium", "pdfium.dll");
            Check.True(found1 != null && found1.StartsWith(userDir, StringComparison.OrdinalIgnoreCase),
                "只有用户目录存在时应命中用户目录");

            WritePlugin(Path.Combine(portDir, "pdfium"), "pdfium", "157.0.8086.0", "pdfium.dll");
            string found2 = PluginPaths.FindInstalledEntry("pdfium", "pdfium.dll");
            Check.True(found2 != null && found2.StartsWith(portDir, StringComparison.OrdinalIgnoreCase),
                "同版本时应优先命中便携目录");

            WritePlugin(Path.Combine(userDir, "pdfium"), "pdfium", "158.0.8086.0", "pdfium.dll");
            string found3 = PluginPaths.FindInstalledEntry("pdfium", "pdfium.dll");
            Check.True(found3 != null && found3.StartsWith(userDir, StringComparison.OrdinalIgnoreCase),
                "用户目录版本更高时应命中用户目录");
            Check.True(string.Equals(PluginPaths.GetInstallTargetDir("pdfium"),
                    Path.Combine(userDir, "pdfium"), StringComparison.OrdinalIgnoreCase),
                "更新目标应跟随用户目录");

            WritePlugin(Path.Combine(portDir, "pdfium"), "pdfium", "159.0.8086.0", "pdfium.dll");
            string found4 = PluginPaths.FindInstalledEntry("pdfium", "pdfium.dll");
            Check.True(found4 != null && found4.StartsWith(portDir, StringComparison.OrdinalIgnoreCase),
                "便携目录版本更高时应命中便携目录");
            Check.True(string.Equals(PluginPaths.GetInstallTargetDir("pdfium"),
                    Path.Combine(portDir, "pdfium"), StringComparison.OrdinalIgnoreCase),
                "更新目标应跟随便携目录");

            WritePlugin(Path.Combine(portDir, "pdfium"), "pdfium", "160.0.8086.0", "pdfium.dll");
            WritePlugin(Path.Combine(userDir, "pdfium"), "pdfium", "160.0.8086.0", "pdfium.dll", "1.0.1");
            string found5 = PluginPaths.FindInstalledEntry("pdfium", "pdfium.dll");
            Check.True(found5 != null && found5.StartsWith(userDir, StringComparison.OrdinalIgnoreCase),
                "同内容版本时，有 PluginVersion 的用户副本应优先");
            Check.True(PluginPaths.ResolveSafeChild(portDir, "../escape.txt") == null,
                "越界路径必须被拒绝");
        }
        finally
        {
            PluginPaths.UserPluginsDirOverride = prevUser;
            PluginPaths.PortablePluginsDirOverride = prevPort;
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void PluginRegistry_ImportOfflineZip_ValidAndRejectsZipSlip()
    {
        string root = NewTestRoot("plugzip");
        string userDir = Path.Combine(root, "user");
        string portDir = Path.Combine(root, "portable");
        string prevUser = PluginPaths.UserPluginsDirOverride;
        string prevPort = PluginPaths.PortablePluginsDirOverride;

        try
        {
            Directory.CreateDirectory(root);
            PluginPaths.UserPluginsDirOverride = userDir;
            PluginPaths.PortablePluginsDirOverride = portDir;

            string goodZip = Path.Combine(root, "good.zip");
            using (var zip = ZipFile.Open(goodZip, ZipArchiveMode.Create))
            {
                var mf = new PluginManifestItem
                {
                    Id = "demo",
                    Name = "Demo",
                    Version = "1.0.0",
                    Kind = PluginKind.Component,
                    Entry = "demo.dll",
                };
                using (var s = new StreamWriter(zip.CreateEntry("plugin.json").Open()))
                    s.Write(JsonSerializer.Serialize(mf, PluginJsonContext.Default.PluginManifestItem));
                using (var s = new StreamWriter(zip.CreateEntry("demo.dll").Open()))
                    s.Write("binary");
            }

            Check.True(PluginRegistry.ImportOfflineZip(goodZip, out string importedId, out string err),
                "合法离线包应导入成功：" + err);
            Check.Equal("demo", importedId);
            Check.True(PluginPaths.FindInstalledEntry("demo", "demo.dll") != null, "导入后应能找到入口文件");

            string badZip = Path.Combine(root, "bad-zipslip.zip");
            using (var zip = ZipFile.Open(badZip, ZipArchiveMode.Create))
            {
                using (var s = new StreamWriter(zip.CreateEntry("../escape.txt").Open()))
                    s.Write("evil");
            }

            Check.True(!PluginRegistry.ImportOfflineZip(badZip, out _, out string badErr),
                "包含 ../ 路径穿越的包必须被拒绝");
            Check.True(!string.IsNullOrEmpty(badErr), "被拒绝时应返回错误原因");
            Check.True(!File.Exists(Path.Combine(userDir, "escape.txt")), "不能有逃逸文件落地");

            Check.True(PluginRegistry.Uninstall("demo", out string uerr), "卸载用户目录插件应成功：" + uerr);
            Check.True(PluginPaths.FindInstalledEntry("demo", "demo.dll") == null, "卸载后入口应不存在");
        }
        finally
        {
            PluginPaths.UserPluginsDirOverride = prevUser;
            PluginPaths.PortablePluginsDirOverride = prevPort;
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void PluginPipe_RoundTrip_RequestAndResponse()
    {
        string pipeName = "inkteach-ut-pipe-" + Guid.NewGuid().ToString("N")[..10];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        var serverTask = PluginPipeTransport.AcceptServerAsync(
            pipeName,
            onRequest: req => Task.FromResult(new PluginIpcMessage
            {
                PayloadJson = "{\"pong\":true,\"method\":\"" + req.Method + "\"}",
            }),
            ct: cts.Token);

        using var client = PluginPipeTransport.ConnectClientAsync(pipeName, TimeSpan.FromSeconds(3), ct: cts.Token)
            .GetAwaiter().GetResult();
        using var server = serverTask.GetAwaiter().GetResult();

        var resp = client.SendRequestAsync(PluginIpcMethods.Ping, "{}", TimeSpan.FromSeconds(3), cts.Token)
            .GetAwaiter().GetResult();
        Check.True(string.IsNullOrEmpty(resp.Error), "响应不应报错：" + resp.Error);
        Check.True(resp.PayloadJson.Contains("pong", StringComparison.Ordinal), "响应载荷应包含 pong");
    }

    [UnitTest]
    internal static void PluginProcessManager_IdleTimeout_Calculation()
    {
        var timeout = TimeSpan.FromMinutes(4);
        long t0 = 100_000;
        Check.True(!PluginProcessManager.ShouldReapIdle(windowOpen: true, t0, t0 + 600_000, timeout),
            "窗口仍打开时不得回收");
        Check.True(!PluginProcessManager.ShouldReapIdle(windowOpen: false, t0, t0 + 239_999, timeout),
            "未到闲置阈值不得回收");
        Check.True(PluginProcessManager.ShouldReapIdle(windowOpen: false, t0, t0 + 240_000, timeout),
            "关窗且达到闲置阈值应回收");
    }

    [UnitTest]
    internal static void PluginHost_AiInstalledFlag_TogglesCleanly()
    {
        var prev = PluginHost.Shared.IsInstalledOverride;
        try
        {
            PluginHost.Shared.IsInstalledOverride = id => false;
            Check.True(!PluginHost.Shared.IsInstalled("ai"), "未装 AI 插件时应返回 false");
            Check.Equal(5, SelectionHandles.BarButtonCountFor(SelBarSurface.Normal));
            Check.Equal(6, SelectionHandles.BarButtonCountFor(SelBarSurface.Text));
            Check.Equal(5, SelectionHandles.BarButtonCountFor(SelBarSurface.Image));
            Check.Equal(-1, SelectionHandles.BarIndexOf(SelBarButton.Ai, SelBarSurface.Normal));

            PluginHost.Shared.IsInstalledOverride = id => string.Equals(id, "ai", StringComparison.OrdinalIgnoreCase);
            Check.True(PluginHost.Shared.IsInstalled("ai"), "安装 AI 插件后应返回 true");
            Check.Equal(6, SelectionHandles.BarButtonCountFor(SelBarSurface.Normal));
            Check.Equal(7, SelectionHandles.BarButtonCountFor(SelBarSurface.Text));
            Check.Equal(6, SelectionHandles.BarButtonCountFor(SelBarSurface.Image));
            Check.True(SelectionHandles.BarIndexOf(SelBarButton.Ai, SelBarSurface.Normal) >= 0,
                "安装 AI 插件后操作条应包含 AI 按钮");
        }
        finally
        {
            PluginHost.Shared.IsInstalledOverride = prev;
        }
    }

    [UnitTest]
    internal static void PluginHost_DocCam_IsBuiltinEvenWhenPluginDirsEmpty()
    {
        string root = NewTestRoot("doccam-builtin");
        string userDir = Path.Combine(root, "user");
        string portDir = Path.Combine(root, "portable");
        Directory.CreateDirectory(userDir);
        Directory.CreateDirectory(portDir);
        string prevUser = PluginPaths.UserPluginsDirOverride;
        string prevPort = PluginPaths.PortablePluginsDirOverride;
        var prevOverride = PluginHost.Shared.IsInstalledOverride;
        try
        {
            PluginPaths.UserPluginsDirOverride = userDir;
            PluginPaths.PortablePluginsDirOverride = portDir;
            PluginHost.Shared.IsInstalledOverride = null;
            Check.True(PluginHost.Shared.IsInstalled("doccam"),
                "便携/用户插件目录全空时，内置视频展台也应就绪");

            var host = new PluginHost();
            host.EnsureInitialized();
            Check.True(host.IsInstalled("doccam"), "新宿主实例也应默认内置 doccam");
            var items = host.SnapshotItems();
            var docCam = items.Find(x => string.Equals(x.Id, "doccam", StringComparison.OrdinalIgnoreCase));
            Check.True(docCam == null, "组件列表应隐藏内置 doccam，只显示真实外挂组件");
        }
        finally
        {
            PluginHost.Shared.IsInstalledOverride = prevOverride;
            PluginPaths.UserPluginsDirOverride = prevUser;
            PluginPaths.PortablePluginsDirOverride = prevPort;
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void PluginClipboard_CompositeTransparentAndPngHeader()
    {
        var clear = new byte[] { 0, 0, 0, 0 };
        var white = ExportImages.OverWhiteBgra(clear, 1, 1);
        Check.True(white != null && white.Length == 4, "白底合成应输出 4 字节像素");
        Check.Equal((byte)255, white[0], file: "OverWhite");
        Check.Equal((byte)255, white[1], file: "OverWhite");
        Check.Equal((byte)255, white[2], file: "OverWhite");
        Check.Equal((byte)255, white[3], file: "OverWhite");

        // 深绿底色合成：全透明像素应精确等于底色，alpha 必须不透明
        var green = ExportImages.OverColorBgra(clear, 1, 1, 0x2E, 0x5C, 0x3B);
        Check.True(green != null && green.Length == 4, "深绿底合成应输出 4 字节像素");
        Check.Equal((byte)0x2E, green[0], file: "OverColor.B");
        Check.Equal((byte)0x5C, green[1], file: "OverColor.G");
        Check.Equal((byte)0x3B, green[2], file: "OverColor.R");
        Check.Equal((byte)255, green[3], file: "OverColor.A");

        var png = PngWriter.EncodeBgraPremultiplied(clear, 1, 1);
        Check.True(png != null && png.Length > 8, "PNG 编码应输出有效字节");
        byte[] sig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        for (int i = 0; i < sig.Length; i++)
            Check.Equal(sig[i], png[i], file: "PngHeader");
    }

    [UnitTest]
    internal static void PluginRegistry_BuiltinCatalog_ContainsPdfiumAndAi()
    {
        var cat = PluginRegistry.BuiltinCatalog();
        var pdf = cat.Find(x => x.Id == "pdfium");
        var ai = cat.Find(x => x.Id == "ai");
        if (pdf != null) Check.Equal("1.0.0", pdf.PluginVersion);
        Check.True(pdf != null && pdf.Kind == PluginKind.Component, "内置清单应含 pdfium 组件");
        Check.True(ai != null && ai.Kind == PluginKind.Process, "内置清单应含 ai 独立进程插件");
    }

    [UnitTest]
    internal static void UpdateSwapScript_PreservesPortablePluginsAndMigratesLegacyPdfium()
    {
        string tmpDir = NewTestRoot("swap");
        try
        {
            string scriptPath = UpdateFeed.WriteSwapScript(tmpDir);
            string body = File.ReadAllText(scriptPath);
            Check.True(body.Contains("Join-Path $AppDir 'plugins'", StringComparison.Ordinal),
                "原地换壳脚本应保留并使用 AppDir\\plugins 目录");
            Check.True(body.Contains(@"Join-Path $AppDir 'pdfium.dll'", StringComparison.Ordinal),
                "换壳脚本应检测老版本根目录 pdfium.dll");
            Check.True(body.Contains(@"plugins\pdfium\pdfium.dll", StringComparison.Ordinal),
                "换壳脚本应将老版本 pdfium.dll 迁移到 plugins\\pdfium");
            Check.True(!body.Contains("\"version\":\"migrated\"", StringComparison.Ordinal),
                "迁移脚本不能再写 migrated 版本");
            Check.True(body.Contains("VersionInfo.FileVersion", StringComparison.Ordinal),
                "迁移脚本应读取真实文件版本");
            Check.True(body.Contains("\"pluginVersion\":\"1.0.0\"", StringComparison.Ordinal),
                "迁移脚本应写 pluginVersion 基线");
            Check.True(!body.Contains("Rename-Item -LiteralPath $AppDir", StringComparison.Ordinal),
                "原地换壳脚本绝不能重命名整个程序目录");
            Check.True(body.All(c => c < 128),
                "换壳脚本内容必须是 100% 纯 ASCII");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void UpdateSafety_IsProtectedSystemDir_DetectsDesktopDownloadsAndAllowsDedicatedChild()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        string driveRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";

        Check.True(UpdateSafety.IsProtectedSystemDir(desktop), "桌面目录必须受保护");
        Check.True(UpdateSafety.IsProtectedSystemDir(downloads), "下载目录必须受保护");
        Check.True(UpdateSafety.IsProtectedSystemDir(documents), "文档目录必须受保护");
        Check.True(UpdateSafety.IsProtectedSystemDir(driveRoot), "盘符根目录必须受保护");
        Check.True(UpdateSafety.IsProtectedSystemDir(Path.Combine(localAppData, "Programs")),
            "LocalApplicationData\\Programs 必须受保护");
        Check.True(!UpdateSafety.IsProtectedSystemDir(Path.Combine(localAppData, "Programs", "InkTeach")),
            "LocalApplicationData\\Programs\\InkTeach 专用子目录应允许更新");
        Check.True(!UpdateSafety.IsProtectedSystemDir(@"D:\Tools\InkTeach"),
            "独立工具目录应允许更新");

        string redirectedDesktop = Path.Combine(Path.GetTempPath(), "redir-" + Guid.NewGuid().ToString("N")[..8], "桌面");
        Check.True(UpdateSafety.IsProtectedSystemDir(redirectedDesktop), "重定向到任意盘的“桌面”末级目录也必须受保护");
        Check.True(UpdateSafety.IsProtectedSystemDir(""), "空路径兜底必须视为受保护");
    }

    [UnitTest]
    internal static void UpdateSafety_IsKnownAppEntry_SeparatesAppAndUserFiles()
    {
        Check.True(UpdateSafety.IsKnownAppEntry("InkTeach.exe", false), "InkTeach.exe 是软件文件");
        Check.True(UpdateSafety.IsKnownAppEntry("assets", true), "assets 是软件目录");
        Check.True(UpdateSafety.IsKnownAppEntry("plugins", true), "plugins 是软件目录");
        Check.True(UpdateSafety.IsKnownAppEntry("使用说明", true), "使用说明 是软件目录");
        Check.True(UpdateSafety.IsKnownAppEntry("unins000.exe", false), "卸载程序是软件文件");
        Check.True(UpdateSafety.IsKnownAppEntry("LICENSE.txt", false), "LICENSE.txt 是软件文件");

        Check.True(!UpdateSafety.IsKnownAppEntry("desktop.ini", false), "desktop.ini 必须视为用户文件");
        Check.True(!UpdateSafety.IsKnownAppEntry("教案.docx", false), "教案.docx 必须视为用户文件");
        Check.True(!UpdateSafety.IsKnownAppEntry("课件.pptx", false), "课件.pptx 必须视为用户文件");
        Check.True(!UpdateSafety.IsKnownAppEntry("我的文件夹", true), "用户自建文件夹必须视为用户数据");
        Check.True(!UpdateSafety.IsKnownAppEntry("随机笔记.txt", false), "任意文本文件必须视为用户文件");
    }

    [UnitTest]
    internal static void UpdateSafety_RescueAndCleanup_ProtectsMixedBackupAndRestoresUserFiles()
    {
        string root = NewTestRoot("updsafety");
        try
        {
            // 场景 A：模拟旧版把桌面改名为 Desktop.old-*，个人文件应完整搬回并可安全清理纯软件备份。
            string rootA = Path.Combine(root, "a");
            string desktopDir = Path.Combine(rootA, "Desktop");
            Directory.CreateDirectory(desktopDir);
            File.WriteAllText(Path.Combine(desktopDir, "InkTeach.exe"), "new");
            string backupA = Path.Combine(rootA, "Desktop.old-20261220-120000");
            Directory.CreateDirectory(Path.Combine(backupA, "教案"));
            File.WriteAllText(Path.Combine(backupA, "InkTeach.exe"), "old");
            File.WriteAllText(Path.Combine(backupA, "学生名单.xlsx"), "student-roster");
            File.WriteAllText(Path.Combine(backupA, "教案", "第1课.txt"), "lesson-1");
            File.WriteAllText(Path.Combine(backupA, "desktop.ini"), "ini-data");

            var rescueA = UpdateFeed.RescueUserFilesFromOldBackups(desktopDir);
            Check.Equal(3, rescueA.RescuedCount);
            Check.Equal(0, rescueA.FailedCount);
            Check.True(File.Exists(Path.Combine(desktopDir, "学生名单.xlsx"))
                       && File.ReadAllText(Path.Combine(desktopDir, "学生名单.xlsx")) == "student-roster",
                "学生名单.xlsx 应完整回到桌面目录");
            Check.True(File.Exists(Path.Combine(desktopDir, "教案", "第1课.txt"))
                       && File.ReadAllText(Path.Combine(desktopDir, "教案", "第1课.txt")) == "lesson-1",
                "教案\\第1课.txt 应完整回到桌面目录");
            int cleanedA = UpdateFeed.CleanupOldBackups(desktopDir);
            Check.True(cleanedA == 1 && !Directory.Exists(backupA),
                "搬空个人文件后的纯软件旧备份应可安全清理");

            // 场景 B：同名冲突绝不覆盖，且含个人文件的旧备份必须保留不删。
            string rootB = Path.Combine(root, "b");
            string desktopB = Path.Combine(rootB, "Desktop");
            Directory.CreateDirectory(desktopB);
            File.WriteAllText(Path.Combine(desktopB, "InkTeach.exe"), "new");
            File.WriteAllText(Path.Combine(desktopB, "学生名单.xlsx"), "current-version");
            string backupB = Path.Combine(rootB, "Desktop.old-20261220-120000");
            Directory.CreateDirectory(backupB);
            File.WriteAllText(Path.Combine(backupB, "InkTeach.exe"), "old");
            File.WriteAllText(Path.Combine(backupB, "学生名单.xlsx"), "backup-version");

            var rescueB = UpdateFeed.RescueUserFilesFromOldBackups(desktopB);
            Check.True(rescueB.FailedCount >= 1 && rescueB.PreservedBackupCount >= 1,
                "冲突文件不应覆盖，且应保留整个旧备份");
            Check.True(File.ReadAllText(Path.Combine(desktopB, "学生名单.xlsx")) == "current-version",
                "当前目录同名文件绝不能被旧备份覆盖");
            int cleanedB = UpdateFeed.CleanupOldBackups(desktopB);
            Check.True(cleanedB == 0 && Directory.Exists(backupB)
                       && File.Exists(Path.Combine(backupB, "学生名单.xlsx")),
                "含个人文件的旧备份必须拒绝自动删除（零数据丢失）");

            // 场景 C：纯软件备份（仅程序文件）正常清理。
            string rootC = Path.Combine(root, "c");
            string mainC = Path.Combine(rootC, "InkTeach");
            Directory.CreateDirectory(mainC);
            File.WriteAllText(Path.Combine(mainC, "InkTeach.exe"), "new");
            string backupC = Path.Combine(rootC, "InkTeach.old-20260101-000000");
            Directory.CreateDirectory(Path.Combine(backupC, "assets"));
            File.WriteAllText(Path.Combine(backupC, "InkTeach.exe"), "old");
            File.WriteAllText(Path.Combine(backupC, "assets", "x.png"), "asset");
            File.WriteAllText(Path.Combine(backupC, "LICENSE.txt"), "license");

            int cleanedC = UpdateFeed.CleanupOldBackups(mainC);
            Check.True(cleanedC == 1 && !Directory.Exists(backupC),
                "纯软件旧备份应被正常清理");
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void UpdateFeed_MigrateFromOldBackups_MigratesPdfiumAndCleansRootSkia()
    {
        string root = NewTestRoot("mig");
        try
        {
            string curDir = Path.Combine(root, "InkTeach");
            string oldDir = Path.Combine(root, "InkTeach.old-20261204-120000");
            Directory.CreateDirectory(curDir);
            Directory.CreateDirectory(oldDir);
            File.WriteAllText(Path.Combine(curDir, "InkTeach.exe"), "new");
            File.WriteAllText(Path.Combine(curDir, "libSkiaSharp.dll"), "stale");
            File.WriteAllText(Path.Combine(oldDir, "InkTeach.exe"), "old");
            File.WriteAllText(Path.Combine(oldDir, "pdfium.dll"), "pdf-bin");

            int migrated = UpdateFeed.MigrateFromOldBackups(curDir);
            Check.True(migrated >= 1, "应从 .old-* 备份迁出旧版 pdfium.dll");
            Check.True(File.Exists(Path.Combine(curDir, "plugins", "pdfium", "pdfium.dll")),
                "应落地到 plugins\\pdfium\\pdfium.dll");
            Check.True(File.Exists(Path.Combine(curDir, "plugins", "pdfium", "plugin.json")),
                "应生成兼容 plugin.json");
            string migratedManifest = File.ReadAllText(Path.Combine(curDir, "plugins", "pdfium", "plugin.json"));
            Check.True(!migratedManifest.Contains("\"version\":\"migrated\"", StringComparison.Ordinal),
                "迁移清单不能再写 migrated");
            Check.True(migratedManifest.Contains("\"pluginVersion\":\"1.0.0\"", StringComparison.Ordinal),
                "迁移清单应带 pluginVersion 基线");

            Check.True(UpdateFeed.CleanupStaleRootSkia(curDir), "应清理根目录残留 libSkiaSharp.dll");
            Check.True(!File.Exists(Path.Combine(curDir, "libSkiaSharp.dll")), "根目录残留应已被删");
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void PluginVersioning_UpdateDecision_HandlesLegacyAndPluginVersions()
    {
        string root = NewTestRoot("ver");
        try
        {
            string dir = Path.Combine(root, "pdfium");
            WritePlugin(dir, "pdfium", "157.0.8086.0", "pdfium.dll");
            var installed = new InstalledPluginInfo
            {
                Id = "pdfium",
                Directory = dir,
                Manifest = ReadPlugin(dir),
            };

            var catalog = new PluginManifestItem
            {
                Id = "pdfium",
                Version = "157.0.8086.0",
                PluginVersion = "1.0.0",
                Entry = "pdfium.dll",
            };
            Check.True(!PluginVersioning.IsUpdateAvailable(catalog, installed),
                "旧清单内容版本已是最新时不应提示更新");

            catalog.PluginVersion = "1.0.1";
            Check.True(PluginVersioning.IsUpdateAvailable(catalog, installed),
                "旧清单应能通过 PluginVersion 升级到新发布版");

            installed.Manifest.PluginVersion = "1.0.1";
            catalog.PluginVersion = "1.0.1";
            catalog.Version = "158.0.8086.0";
            Check.True(PluginVersioning.IsUpdateAvailable(catalog, installed),
                "插件版本相同、引擎更新时应提示更新");

            catalog.Version = "159.0.8086.0";
            catalog.PluginVersion = "1.0.0";
            Check.True(!PluginVersioning.IsUpdateAvailable(catalog, installed),
                "已安装插件版本更高时不应降级");

            var migrated = new PluginManifestItem
            {
                Id = "pdfium",
                Version = "migrated",
                Entry = "InkTeach.exe",
            };
            string effective = PluginVersioning.EffectiveContentVersion(migrated, AppContext.BaseDirectory);
            Check.True(Version.TryParse(effective, out var effVer) && effVer.Major >= 10,
                "migrated 应读取入口文件的真实版本，实际=" + effective);
            var migratedInstalled = new InstalledPluginInfo
            {
                Id = "pdfium",
                Directory = AppContext.BaseDirectory,
                Manifest = migrated,
            };
            Check.True(!PluginVersioning.IsUpdateAvailable(
                    new PluginManifestItem { Id = "pdfium", Version = effective, PluginVersion = "1.0.0" },
                    migratedInstalled),
                "migrated 归一化后与目录版本一致时不应提示更新");
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void PluginVersioning_HostCompatibility_IsFailOpenAndRejectsFutureHost()
    {
        Check.True(PluginVersioning.IsHostCompatible("", out _), "空 minHostVersion 应兼容");
        Check.True(PluginVersioning.IsHostCompatible("0.0.1", out _), "低版本要求应兼容");
        Check.True(PluginVersioning.IsHostCompatible("bad-version", out _), "格式非法应 fail-open");
        Check.True(!PluginVersioning.IsHostCompatible("999.0.0", out string current),
            "高于当前宿主应拒绝");
        Check.True(!string.IsNullOrWhiteSpace(current), "不兼容时应返回当前版本");
    }

    [UnitTest]
    internal static void PluginRegistry_InstallZipToDir_RejectsVersionMismatchAndKeepsOld()
    {
        string root = NewTestRoot("zipmismatch");
        try
        {
            string target = Path.Combine(root, "plugins", "demo");
            WritePlugin(target, "demo", "1.0.0", "demo.dll");
            string zip = WriteZip(root, "demo.zip",
                new PluginManifestItem { Id = "demo", Version = "0.9.0", Entry = "demo.dll" },
                "demo.dll");

            bool ok = PluginRegistry.InstallZipToDir(
                zip,
                new PluginManifestItem { Id = "demo", Version = "2.0.0", Entry = "demo.dll" },
                target,
                out _,
                out string error);

            Check.True(!ok, "包内版本和目录清单不一致时应拒绝安装");
            Check.True(!string.IsNullOrWhiteSpace(error), "拒绝时应返回原因");
            Check.Equal("1.0.0", ReadPlugin(target).Version);
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void PluginRegistry_InstallZipToDir_StampsPluginVersionForLegacyPackage()
    {
        string root = NewTestRoot("zipstamp");
        try
        {
            string target = Path.Combine(root, "plugins", "pdfium");
            string zip = WriteZip(root, "pdfium.zip",
                new PluginManifestItem { Id = "pdfium", Version = "157.0.8086.0", Entry = "pdfium.dll" },
                "pdfium.dll");

            bool ok = PluginRegistry.InstallZipToDir(
                zip,
                new PluginManifestItem
                {
                    Id = "pdfium",
                    Version = "157.0.8086.0",
                    PluginVersion = "1.0.0",
                    Entry = "pdfium.dll",
                },
                target,
                out string id,
                out string error);

            Check.True(ok, "旧包缺少 pluginVersion 时应允许安装并补写：" + error);
            Check.Equal("pdfium", id);
            var installed = ReadPlugin(target);
            Check.Equal("1.0.0", installed.PluginVersion);
            Check.True(File.Exists(Path.Combine(target, "pdfium.dll")), "入口文件应存在");
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void PluginGate_DocumentFilter_MatchesPdfAvailability()
    {
        bool pdf = Pdfium.IsLibraryPresent();
        Check.Equal(pdf, ExportFileDialog.DocumentFilter.Contains("*.pdf"));
        Check.Equal(pdf, ExportFileDialog.OpenAnyFilter.Contains("*.pdf"));

        string docOff = ExportFileDialog.BuildDocumentFilter(false);
        string anyOff = ExportFileDialog.BuildOpenAnyFilter(false);
        string docOn = ExportFileDialog.BuildDocumentFilter(true);
        string anyOn = ExportFileDialog.BuildOpenAnyFilter(true);
        Check.True(!docOff.Contains("*.pdf") && !anyOff.Contains("*.pdf"), "无 PDF 时过滤器不应出现 PDF");
        Check.True(docOn.Contains("*.pdf") && anyOn.Contains("*.pdf"), "有 PDF 时过滤器应包含 PDF");
        Check.True(docOff.Contains(PptLaunch.FilterSpec), "文档过滤器仍应包含 PPT");
        Check.True(anyOff.Contains("*.inkb"), "打开过滤器仍应包含板书");
    }

    [UnitTest]
    internal static void PluginPaths_RecoverInterruptedSwaps_RestoresOldDir()
    {
        string root = NewTestRoot("recover");
        string userDir = Path.Combine(root, "user");
        string prevUser = PluginPaths.UserPluginsDirOverride;
        string prevPort = PluginPaths.PortablePluginsDirOverride;
        try
        {
            PluginPaths.UserPluginsDirOverride = userDir;
            PluginPaths.PortablePluginsDirOverride = Path.Combine(root, "portable");
            Directory.CreateDirectory(userDir);

            string backup = Path.Combine(userDir, ".old-demo-abcd1234");
            WritePlugin(backup, "demo", "1.0.0", "demo.dll");
            int restored = PluginPaths.RecoverInterruptedSwaps();

            Check.Equal(1, restored);
            Check.True(Directory.Exists(Path.Combine(userDir, "demo")), "应恢复为正式目录");
            Check.True(!Directory.Exists(backup), "恢复后备份目录应消失");
            Check.True(PluginPaths.FindInstalledEntry("demo", "demo.dll") != null, "恢复后应能解析入口");
        }
        finally
        {
            PluginPaths.UserPluginsDirOverride = prevUser;
            PluginPaths.PortablePluginsDirOverride = prevPort;
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    private static string NewTestRoot(string name)
    {
        string root = Path.Combine(AppContext.BaseDirectory, "ut-tmp",
            name + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(root);
        return root;
    }

    private static void WritePlugin(string dir, string id, string version, string entry, string pluginVersion = "")
    {
        Directory.CreateDirectory(dir);
        var manifest = new PluginManifestItem
        {
            Id = id,
            Name = id,
            Version = version,
            PluginVersion = pluginVersion,
            Kind = PluginKind.Component,
            Entry = entry,
        };
        File.WriteAllText(Path.Combine(dir, "plugin.json"),
            JsonSerializer.Serialize(manifest, PluginJsonContext.Default.PluginManifestItem));
        File.WriteAllText(Path.Combine(dir, entry), "bin");
    }

    private static PluginManifestItem ReadPlugin(string dir)
    {
        return JsonSerializer.Deserialize(
            File.ReadAllText(Path.Combine(dir, "plugin.json")),
            PluginJsonContext.Default.PluginManifestItem);
    }

    private static string WriteZip(string root, string name, PluginManifestItem manifest, string entry)
    {
        string path = Path.Combine(root, name);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var writer = new StreamWriter(zip.CreateEntry("plugin.json").Open()))
            writer.Write(JsonSerializer.Serialize(manifest, PluginJsonContext.Default.PluginManifestItem));
        using (var writer = new StreamWriter(zip.CreateEntry(entry).Open()))
            writer.Write("bin");
        return path;
    }
}
