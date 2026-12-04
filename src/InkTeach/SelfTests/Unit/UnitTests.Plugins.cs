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
        Check.Equal(PluginKind.Process, back.Plugins[0].Kind);
        Check.Equal("InkPlugin.ExamBank.exe", back.Plugins[0].Entry);
        Check.Equal(2, back.Plugins[0].Capabilities.Length);
    }

    [UnitTest]
    internal static void PluginPaths_PortableOverridesUser_AndFallsBack()
    {
        string root = Path.Combine(Path.GetTempPath(), "inkteach-ut-plugpaths-" + Guid.NewGuid().ToString("N")[..8]);
        string userDir = Path.Combine(root, "user");
        string portDir = Path.Combine(root, "portable");
        string prevUser = PluginPaths.UserPluginsDirOverride;
        string prevPort = PluginPaths.PortablePluginsDirOverride;

        try
        {
            PluginPaths.UserPluginsDirOverride = userDir;
            PluginPaths.PortablePluginsDirOverride = portDir;

            Directory.CreateDirectory(Path.Combine(userDir, "pdfium"));
            File.WriteAllText(Path.Combine(userDir, "pdfium", "pdfium.dll"), "user");

            string found1 = PluginPaths.FindInstalledEntry("pdfium", "pdfium.dll");
            Check.True(found1 != null && found1.StartsWith(userDir, StringComparison.OrdinalIgnoreCase),
                "只有用户目录存在时应命中用户目录");

            Directory.CreateDirectory(Path.Combine(portDir, "pdfium"));
            File.WriteAllText(Path.Combine(portDir, "pdfium", "pdfium.dll"), "portable");

            string found2 = PluginPaths.FindInstalledEntry("pdfium", "pdfium.dll");
            Check.True(found2 != null && found2.StartsWith(portDir, StringComparison.OrdinalIgnoreCase),
                "便携目录存在时应优先命中便携目录");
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
        string root = Path.Combine(Path.GetTempPath(), "inkteach-ut-plugzip-" + Guid.NewGuid().ToString("N")[..8]);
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
    internal static void PluginRegistry_BuiltinCatalog_ContainsPdfiumAndAi()
    {
        var cat = PluginRegistry.BuiltinCatalog();
        var pdf = cat.Find(x => x.Id == "pdfium");
        var ai = cat.Find(x => x.Id == "ai");
        Check.True(pdf != null && pdf.Kind == PluginKind.Component, "内置清单应含 pdfium 组件");
        Check.True(ai != null && ai.Kind == PluginKind.Process, "内置清单应含 ai 独立进程插件");
    }

    [UnitTest]
    internal static void UpdateSwapScript_PreservesPortablePluginsAndMigratesLegacyPdfium()
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "inkteach-ut-swap-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            string scriptPath = UpdateFeed.WriteSwapScript(tmpDir);
            string body = File.ReadAllText(scriptPath);
            Check.True(body.Contains(@"Join-Path $bak 'plugins'", StringComparison.Ordinal),
                "换壳脚本应保留便携 plugins\\ 目录");
            Check.True(body.Contains(@"Join-Path $bak 'pdfium.dll'", StringComparison.Ordinal),
                "换壳脚本应检测老版本根目录 pdfium.dll");
            Check.True(body.Contains(@"plugins\pdfium\pdfium.dll", StringComparison.Ordinal),
                "换壳脚本应将老版本 pdfium.dll 迁移到 plugins\\pdfium");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }

    [UnitTest]
    internal static void UpdateFeed_MigrateFromOldBackups_MigratesPdfiumAndCleansRootSkia()
    {
        string root = Path.Combine(Path.GetTempPath(), "inkteach-ut-mig-" + Guid.NewGuid().ToString("N")[..8]);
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

            Check.True(UpdateFeed.CleanupStaleRootSkia(curDir), "应清理根目录残留 libSkiaSharp.dll");
            Check.True(!File.Exists(Path.Combine(curDir, "libSkiaSharp.dll")), "根目录残留应已被删");
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { /* 有意忽略：清理临时目录 */ }
        }
    }
}
