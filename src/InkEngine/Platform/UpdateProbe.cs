using System.Diagnostics;

namespace InkEngine;

/// <summary>
/// `--updatetest`：**自动更新的自检**（纯离线，不碰网络、不真的换壳）。
///
/// 覆盖的是"错了会很难看"的那几处：
///   · 版本比较——字符串比会把 8.0.10 判成比 8.0.9 旧（这种错会让人永远收不到更新）；
///   · 清单解析——缺字段、多个空格、脏格式，都必须能读出"缺什么"而不是崩；
///   · sha256——**校验不过必须删掉下载的包**（盘上留着来路不明的 zip 是最坏的结果）；
///   · 换壳脚本——生成出来要能过 PowerShell 的**语法解析**（不执行）。
///
/// 真下真装那一步不在这里做：那要动正在运行的目录，属于人工流程（README 里写了怎么验）。
/// </summary>
internal static class UpdateProbe
{
    public static int Run()
    {
        Console.WriteLine("=== 自动更新自检（离线）===");
        Console.WriteLine($"  当前版本 {UpdateFeed.CurrentVersion}；"
                          + (UpdateFeed.Url.Length > 0
                             ? $"用户配置源 {UpdateFeed.Url}"
                             : $"候选源 {UpdateFeed.Sources.Length} 条（未填的会跳过）"));
        Console.WriteLine();

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-50} {detail}");
            if (ok) pass++; else fail++;
        }

        // ---- ① 版本比较 ------------------------------------------------------
        Check("版本：8.0.1 > 8.0.0", UpdateFeed.CompareVersions("8.0.1", "8.0.0") > 0);
        Check("版本：8.0.10 > 8.0.9（字符串比会判反）", UpdateFeed.CompareVersions("8.0.10", "8.0.9") > 0);
        Check("版本：8.0.0 == 8.0.0.0", UpdateFeed.CompareVersions("8.0.0", "8.0.0.0") == 0);
        Check("版本：8.0.0 < 8.1", UpdateFeed.CompareVersions("8.0.0", "8.1") < 0);
        Check("版本：垃圾串当 0，不崩", UpdateFeed.CompareVersions("abc", "8.0.0") < 0,
              "abc → 0.0.0");

        // ---- ② 清单解析 ------------------------------------------------------
        var m1 = UpdateFeed.ParseManifest("""
            {
              "version": "8.0.1",
              "url":     "https://example.com/InkTeach-8.0.1-win-x64.zip",
              "sha256":  "AABBCC",
              "notes":   "修了三个 bug"
            }
            """);
        Check("清单：正常解析（含换行与空格）",
              m1 != null && m1.Version == "8.0.1" && m1.Url.EndsWith(".zip")
              && m1.Sha256 == "aabbcc" && m1.Notes == "修了三个 bug",
              m1 == null ? "解析失败" : $"{m1.Version} / sha={m1.Sha256}");

        var m2 = UpdateFeed.ParseManifest("""{ "version": "9.9.9" }""");
        Check("清单：缺 url / sha256 也能解析出来（由引擎判'不完整'）",
              m2 != null && m2.Version == "9.9.9" && m2.Url.Length == 0 && m2.Sha256.Length == 0);

        Check("清单：不是 JSON → null（不崩）", UpdateFeed.ParseManifest("随便一段话") == null);
        Check("清单：null → null", UpdateFeed.ParseManifest(null) == null);

        // ---- ③ 本地取清单（file:// 与裸路径）---------------------------------
        // 2026-12-14：走统一的 TempRoot（%TEMP% 被沙箱封掉时自动退到可写目录），
        // 不要直接用 Path.GetTempPath()——本机自检环境里 %TEMP% 不可写，
        // 原来会在这里直接 FATAL，更新自检根本跑不完。
        string dir = TempRoot.Combine("inkteach-updatetest");
        try { Directory.CreateDirectory(dir); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        string manifestPath = Path.Combine(dir, "update.json");
        File.WriteAllText(manifestPath, """
            { "version": "7.6.5", "url": "本地.zip", "sha256": "00", "notes": "本地自检" }
            """);

        var f1 = UpdateFeed.Fetch(manifestPath, out string e1);
        Check("取清单：裸路径", f1 != null && f1.Version == "7.6.5", e1 ?? "");
        var f2 = UpdateFeed.Fetch("file:///" + manifestPath.Replace('\\', '/'), out string e2);
        Check("取清单：file:// URL", f2 != null && f2.Version == "7.6.5", e2 ?? "");
        var f3 = UpdateFeed.Fetch(Path.Combine(dir, "不存在.json"), out string e3);
        Check("取清单：不存在的文件 → 失败且给出原因", f3 == null && !string.IsNullOrEmpty(e3), e3 ?? "");

        // ---- ③c 自配源 + 清单带 cn：zip 候选要把"国内直连"排最前（2026-10-08）------
        // 背景：用户另一台机"不开代理更新失败、开了代理才行"。自配源原来只把清单的
        // `url`（GitHub 直链、走系统代理）当下载候选，**漏了清单里的 `cn` 国内直链**——
        // 于是"查得到新版、装不上包"。这条盯住它。
        string cnManifest = Path.Combine(dir, "update-cn.json");
        File.WriteAllText(cnManifest, """
            { "version": "7.6.6", "url": "https://github.com/a/b/releases/download/v7.6.6/x.zip",
              "sha256": "00", "cn": "https://gitcode.com/a/b/releases/download/v7.6.6/x.zip" }
            """);
        string oldUrlOverride = UpdateFeed.Url;
        try
        {
            UpdateFeed.Url = cnManifest;
            var mCn = UpdateFeed.FetchBest("7.6.5", out _, out string eCn, out var dlCn);
            Check("自配源：清单里的 cn 排最前（直连），GitHub 直链随后（走系统代理）",
                  mCn != null && dlCn.Count >= 2
                  && dlCn[0].Url == "https://gitcode.com/a/b/releases/download/v7.6.6/x.zip"
                  && !dlCn[0].UseProxy
                  && dlCn.Any(d => d.Url.EndsWith("github.com/a/b/releases/download/v7.6.6/x.zip")
                                && d.UseProxy),
                  eCn ?? $"{dlCn.Count} 条候选");
        }
        finally { UpdateFeed.Url = oldUrlOverride; }

        // ---- ③b 镜像加速站：候选表 + zip 地址前缀重写 ---------------------------
        // 背景：教室机连不上 GitHub（实测 21 秒超时），所以候选表前面是国内加速站。
        // 这里盯住两件"错了就装不上"的事：①候选表结构没被改坏；②清单里的 GitHub
        // 直链必须被套上同一个前缀，否则会"查得到新版、下不动包"。
        const string ghZip = "https://github.com/a/b/releases/download/v1/x.zip";
        const string px = "https://gh-proxy.com/";
        Check("镜像：候选源 >= 6 条；GitHub 加速批指着同一份 raw 清单，另有 GitCode 国内直连",
              UpdateFeed.Sources.Length >= 6
              && UpdateFeed.Sources.Count(s => s.Url.Contains("InkTeach/main/update.json")) >= 6
              && UpdateFeed.Sources.Any(s => s.Url.Contains("jsdelivr.net") && s.NoProxy));
        Check("镜像：GitCode 国内直连清单源（API v5 raw）在，且直连",
              UpdateFeed.Sources.Any(s => s.Url.Contains("gitcode.com/api/v5") && s.NoProxy));
        Check("镜像：至少 3 条带加速前缀，且有 GitHub 直连（走后系统代理）",
              UpdateFeed.Sources.Count(s => s.Prefix.Length > 0) >= 3
              && UpdateFeed.Sources.Any(s => s.Prefix.Length == 0 && !s.NoProxy));
        Check("镜像：GitHub 直链 → 套上前缀", UpdateFeed.RewriteZipUrl(ghZip, px) == px + ghZip);
        Check("镜像：局域网 / Gitee 地址 → 一律不动",
              UpdateFeed.RewriteZipUrl(@"\\server\share\x.zip", px) == @"\\server\share\x.zip"
              && UpdateFeed.RewriteZipUrl("https://gitee.com/a/b/raw/main/x.zip", px) == "https://gitee.com/a/b/raw/main/x.zip");
        Check("镜像：无前缀（GitHub 直连那条）→ 不动", UpdateFeed.RewriteZipUrl(ghZip, "") == ghZip);
        Check("镜像：已带前缀 → 不叠两次", UpdateFeed.RewriteZipUrl(px + ghZip, px) == px + ghZip);

        // ---- ④ sha256 与下载校验 ---------------------------------------------
        string payload = Path.Combine(dir, "payload.bin");
        var bytes = new byte[4096];
        new Random(7).NextBytes(bytes);
        File.WriteAllBytes(payload, bytes);
        string good = Sha(payload);

        Check("sha256：正确 → 通过", UpdateFeed.VerifySha256(payload, good, out _));
        Check("sha256：大小写不敏感", UpdateFeed.VerifySha256(payload, good.ToUpperInvariant(), out _));
        Check("sha256：清单里没写 → 拒绝", !UpdateFeed.VerifySha256(payload, "", out string e4), e4 ?? "");

        bytes[10] ^= 0xFF;
        File.WriteAllBytes(payload, bytes);
        Check("sha256：内容变了 → 不通过", !UpdateFeed.VerifySha256(payload, good, out _));

        // 下载（本地源）校验通过
        File.WriteAllBytes(payload, bytes);
        string dst = Path.Combine(dir, "dl-ok.zip");
        bool dlOk = UpdateFeed.Download(payload, dst, Sha(payload), null, out string e5);
        Check("下载：本地源 + 正确 sha256 → 成功且文件在",
              dlOk && File.Exists(dst), e5 ?? "");

        // 下载校验不过 → **文件必须被删掉**
        string dst2 = Path.Combine(dir, "dl-bad.zip");
        bool dlBad = UpdateFeed.Download(payload, dst2, new string('0', 64), null, out string e6);
        Check("下载：sha256 不对 → 失败，且**不留包**",
              !dlBad && !File.Exists(dst2), e6 ?? "");

        // ---- ⑤ 设置里的 update.url（**整文件重写不能把用户填的抹掉**）---------
        string cfg = Path.Combine(dir, "settings.json");
        string oldOverride = InkSettings.PathOverride;
        InkSettings.PathOverride = cfg;
        try
        {
            File.WriteAllText(cfg, """{ "version": 1, "update": { "url": "https://example.com/u.json" } }""");
            Check("设置：读得到 update.url",
                  InkSettings.LoadUpdateUrl() == "https://example.com/u.json",
                  InkSettings.LoadUpdateUrl() ?? "（null）");

            File.WriteAllText(cfg, """{ "version": 1 }""");
            Check("设置：没有 update 段 → null（不报错）", InkSettings.LoadUpdateUrl() == null);

            // ⚠ 这一条是防回归的：Save 是**整文件重写**，忘了带 update 段就会把
            //   用户填的更新源悄悄抹掉（键位那边用"只写差异"绕开了同一个坑）。
            var map = KeyMap.Default();
            InkSettings.Save(map, null, "https://example.com/u.json");
            Check("设置：保存后 update.url 还在（重写没抹掉）",
                  InkSettings.LoadUpdateUrl() == "https://example.com/u.json",
                  InkSettings.LoadUpdateUrl() ?? "（null）");

            InkSettings.Save(map, null, null);
            Check("设置：不带更新源保存 → 文件里没有 update 段", InkSettings.LoadUpdateUrl() == null);
        }
        finally { InkSettings.PathOverride = oldOverride; }

        // ---- ⑥ 换壳脚本：**在沙箱里真跑一遍**（不碰真目录、不真重启）------------
        //
        // ⚠ 这条以前只做"语法解析"，结果漏掉一个真 bug：Windows PowerShell 5.1 把
        //   没有 BOM 的 UTF-8 脚本按 ANSI 读，中文吃掉引号 → 整份脚本语法错、一行都不跑
        //   （2026-09-29 实测：更新下载完了但装不上）。当时那条"语法检查"还是**通过**的——
        //   因为它用 Get-Content 读文件，解码路径和 PowerShell 宿主不一样。
        //   所以现在改成**真跑**：假安装目录 + 一个能解出 marker 的小 zip + 不存在的 Exe，
        //   跑完验"备份留了、新文件到位、日志里有 extracted"。
        string sandbox = Path.Combine(dir, "sandbox");
        try { if (Directory.Exists(sandbox)) Directory.Delete(sandbox, true); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        Directory.CreateDirectory(sandbox);
        string instDir = Path.Combine(sandbox, "App-1.0");
        Directory.CreateDirectory(instDir);
        File.WriteAllText(Path.Combine(instDir, "old-marker.txt"), "old");
        File.WriteAllText(Path.Combine(instDir, "InkTeach.exe"), "old-exe");
        // 用户把绿色包放在混有个人文件的文件夹（桌面/下载/课件目录）时，原地更新必须
        // 原封不动保留这些个人文件，绝不重命名/删除整个目录。
        File.WriteAllText(Path.Combine(instDir, "我的课件.pptx"), "user-pptx-data");
        Directory.CreateDirectory(Path.Combine(instDir, "教案"));
        File.WriteAllText(Path.Combine(instDir, "教案", "第1课.txt"), "user-lesson-data");
        File.WriteAllText(Path.Combine(instDir, "desktop.ini"), "user-desktop-ini");
        string portablePluginDir = Path.Combine(instDir, "plugins", "custom-tool");
        Directory.CreateDirectory(portablePluginDir);
        File.WriteAllText(Path.Combine(portablePluginDir, "manifest.json"), "portable-plugin");
        // 安装版特有：卸载程序 unins000.* 住在 AppDir 里，而更新包里**没有**它们——
        // 原地更新不能删掉它们，否则"Apps & 功能"里的卸载按钮会指向不存在的文件。
        foreach (var un in new[] { "unins000.exe", "unins000.dat", "unins000.msg" })
            File.WriteAllText(Path.Combine(instDir, un), "fake-uninstaller");
        string stage = Path.Combine(sandbox, "stage");
        Directory.CreateDirectory(stage);
        File.WriteAllText(Path.Combine(stage, "new-marker.txt"), "new");
        // 换壳脚本最后会 Start-Process 这个 exe；文本假 exe 会弹
        // “不是有效的 Win32 应用”对话框把自检挂住。放一个真能启动的小程序。
        File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"),
                  Path.Combine(stage, "InkTeach.exe"), overwrite: true);
        string newZip = Path.Combine(sandbox, "new.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(stage, newZip);
        string swapDir = Path.Combine(sandbox, "upd");
        string swapScript = UpdateFeed.WriteSwapScript(swapDir);

        var (swapOk, swapMsg) = RunSwapSandbox(swapScript, instDir, newZip);
        bool newArrived = File.Exists(Path.Combine(instDir, "new-marker.txt"));
        bool newExeArrived = File.Exists(Path.Combine(instDir, "InkTeach.exe"))
                          && new FileInfo(Path.Combine(instDir, "InkTeach.exe")).Length > 1024;
        int oldDirCount = Directory.GetDirectories(sandbox, "App-1.0.old-*").Length;
        bool userPptxKept = File.Exists(Path.Combine(instDir, "我的课件.pptx"))
                         && File.ReadAllText(Path.Combine(instDir, "我的课件.pptx")) == "user-pptx-data";
        bool userLessonKept = File.Exists(Path.Combine(instDir, "教案", "第1课.txt"))
                           && File.ReadAllText(Path.Combine(instDir, "教案", "第1课.txt")) == "user-lesson-data";
        bool desktopIniKept = File.Exists(Path.Combine(instDir, "desktop.ini"))
                           && File.ReadAllText(Path.Combine(instDir, "desktop.ini")) == "user-desktop-ini";
        bool portablePluginKept = File.Exists(Path.Combine(portablePluginDir, "manifest.json"))
                               && File.ReadAllText(Path.Combine(portablePluginDir, "manifest.json")) == "portable-plugin";
        bool uninsKept = File.Exists(Path.Combine(instDir, "unins000.exe"))
                      && File.Exists(Path.Combine(instDir, "unins000.dat"))
                      && File.Exists(Path.Combine(instDir, "unins000.msg"));
        string swapLog = "";
        try { swapLog = File.ReadAllText(Path.Combine(swapDir, "swap.log")); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }

        Check("换壳（沙箱真跑）：跑得起来且解压到位", swapOk && newArrived && newExeArrived, swapMsg);
        Check("换壳（沙箱真跑）：原地换壳，绝不在父目录产生 .old-*（目录从未被重命名）",
              oldDirCount == 0, $"App-1.0.old-* 数量 {oldDirCount}");
        Check("换壳（沙箱真跑）：用户个人文件原封不动（课件 / 教案 / desktop.ini）",
              userPptxKept && userLessonKept && desktopIniKept,
              $"pptx={userPptxKept} lesson={userLessonKept} ini={desktopIniKept}");
        Check("换壳（沙箱真跑）：便携插件 plugins\\custom-tool 完好保留", portablePluginKept);
        Check("换壳（沙箱真跑）：日志里记着 extracted",
              swapLog.Contains("extracted", StringComparison.Ordinal),
              swapLog.Replace('\r', ' ').Replace('\n', ' ').Trim());
        Check("换壳：脚本内容**纯 ASCII**（PS 5.1 按 ANSI 读无 BOM 脚本，中文会吃掉引号）",
              UpdateFeed.SwapScriptBody.All(c => c < 128),
              "含非 ASCII 字符");
        Check("换壳（沙箱真跑）：安装版的卸载程序 unins000.* 被完好保留", uninsKept,
              uninsKept ? "" : "新目录里缺 unins000.*（卸载按钮会失效）");
        bool doneWrote = File.Exists(Path.Combine(swapDir, "done.txt"));
        Check("换壳（沙箱真跑）：写了 done.txt（下次启动显示「已更新到 x.y.z」）", doneWrote,
              doneWrote ? "内容 " + (File.ReadAllText(Path.Combine(swapDir, "done.txt")).Trim()) : "没写");
        Check("换壳（沙箱真跑）：更新包用完就删（不留 33 MB 的 zip）", !File.Exists(newZip),
              File.Exists(newZip) ? "zip 还在" : "");

        // ---- ⑥a 旧备份清理（2026-10-29 用户截图：同一目录堆了 3 个 .old）----
        string cleanupRoot = Path.Combine(dir, "cleanup");
        try { if (Directory.Exists(cleanupRoot)) Directory.Delete(cleanupRoot, true); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        Directory.CreateDirectory(cleanupRoot);
        string cleanupMain = Path.Combine(cleanupRoot, "InkTeach-9.4.2-win-x64");
        Directory.CreateDirectory(cleanupMain);
        File.WriteAllText(Path.Combine(cleanupMain, "InkTeach.exe"), "main");
        for (int i = 0; i < 3; i++)
        {
            string b = Path.Combine(cleanupRoot, $"InkTeach-9.4.2-win-x64.old-2026010{i + 1}-000000");
            Directory.CreateDirectory(b);
            File.WriteAllText(Path.Combine(b, "InkTeach.exe"), "old");
            Directory.SetLastWriteTimeUtc(b, DateTime.UtcNow.AddMinutes(-30 + i));
        }
        string mixedBackup = Path.Combine(cleanupRoot, "InkTeach-9.4.2-win-x64.old-20260104-000000");
        Directory.CreateDirectory(mixedBackup);
        File.WriteAllText(Path.Combine(mixedBackup, "InkTeach.exe"), "old");
        File.WriteAllText(Path.Combine(mixedBackup, "重要资料.docx"), "user-data");
        int cleaned = UpdateFeed.CleanupOldBackups(cleanupMain);
        int backupsLeft = Directory.GetDirectories(cleanupRoot, "*.old-*").Length;
        bool mixedKept = Directory.Exists(mixedBackup)
                      && File.Exists(Path.Combine(mixedBackup, "重要资料.docx"));
        Check("旧备份清理：纯软件 .old-* 全部删掉", cleaned == 3 && backupsLeft == 1,
              $"删了 {cleaned}，还剩 {backupsLeft}");
        Check("旧备份清理：含个人文件的混放备份拒绝删除", mixedKept,
              mixedKept ? "重要资料.docx 仍在备份目录中" : "混放备份被误删！");

        // ---- ⑥b 从 .old 备份启动时，改更新稳定目录，不再新建 .old ----
        string nestedRoot = Path.Combine(dir, "nested");
        try { if (Directory.Exists(nestedRoot)) Directory.Delete(nestedRoot, true); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        Directory.CreateDirectory(nestedRoot);
        string nestedMain = Path.Combine(nestedRoot, "InkTeach-9.4.2-win-x64");
        Directory.CreateDirectory(nestedMain);
        // 换壳脚本从 .old 备份启动时会改成启动稳定目录里的 InkTeach.exe。
        // 这里放一个**真能启动**的小程序：用文本假 exe 时 Windows 会弹
        // “不是有效的 Win32 应用”对话框，把自检挂住（2026-12-14 实测）。
        File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"),
                  Path.Combine(nestedMain, "InkTeach.exe"), overwrite: true);
        string nestedOld = Path.Combine(nestedRoot,
            "InkTeach-9.4.2-win-x64.old-20260101-000000.old-20260102-000000.old-20260103-000000");
        Directory.CreateDirectory(nestedOld);
        File.WriteAllText(Path.Combine(nestedOld, "InkTeach.exe"), "old");
        File.WriteAllText(Path.Combine(nestedOld, "old-marker.txt"), "old");
        string newZip2 = Path.Combine(nestedRoot, "new2.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(stage, newZip2);
        string swapDir2 = Path.Combine(nestedRoot, "upd");
        string swapScript2 = UpdateFeed.WriteSwapScript(swapDir2);
        var (nestedOk, nestedMsg) = RunSwapSandbox(swapScript2, nestedOld, newZip2);
        bool nestedArrived = File.Exists(Path.Combine(nestedMain, "new-marker.txt"));
        int nestedDepth = Directory.GetDirectories(nestedRoot, "*.old-*").Length;
        Check("换壳：从旧备份启动时改为更新稳定目录，不再新建 .old",
              nestedOk && nestedArrived && nestedDepth == 1,
              nestedMsg + $" / arrived={nestedArrived} / oldDirs={nestedDepth}");

        // ---- ⑥b 加速站缓存：不能"第一个说已是最新"就收工 -------------------------
        // 2026-09-29 真机踩到：发了 8.0.2 之后 gh-proxy.com 还在送 8.0.1 的清单，
        // App 于是显示"已是最新"，用户再也点不动。规则改成：**任一源报"有新版"就采纳**，
        // 全都说"已是最新"才算数。这里用两个本地清单把这条规则钉住。
        string staleJson = Path.Combine(dir, "stale-8.0.2.json");
        File.WriteAllText(staleJson, """{ "version": "8.0.2", "url": "x.zip", "sha256": "00", "notes": "", "minVersion": "" }""");
        string freshJson = Path.Combine(dir, "fresh-8.0.3.json");
        File.WriteAllText(freshJson, """{ "version": "8.0.3", "url": "y.zip", "sha256": "00", "notes": "", "minVersion": "" }""");
        var savedSources = UpdateFeed.Sources;
        string savedUrl = UpdateFeed.Url;
        try
        {
            UpdateFeed.Url = "";
            UpdateFeed.Sources = new[] { (Prefix: "", Url: staleJson, NoProxy: true) };
            var onlyStale = UpdateFeed.FetchBest("8.0.2", out _, out _);
            Check("镜像：所有源都说「已是最新」→ 才报已是最新",
                  onlyStale != null && onlyStale.Version == "8.0.2", onlyStale?.Version ?? "null");

            UpdateFeed.Sources = new[] { (Prefix: "", Url: staleJson, NoProxy: true), (Prefix: "", Url: freshJson, NoProxy: true) };
            var found = UpdateFeed.FetchBest("8.0.2", out string usedBy, out _, out var dl);
            Check("镜像：第一个源缓存着旧清单时**继续找** → 找到 8.0.3",
                  found != null && found.Version == "8.0.3", usedBy ?? "null");
            Check("下载候选：并列第一条就是这条源（下载也走同一批源，失败能换下一条）",
                  dl != null && dl.Count > 0 && dl[0].Url == "y.zip",
                  dl == null || dl.Count == 0 ? "空" : dl[0].Url + $"（共 {dl.Count} 条）");

            // ---- ⑥c 落后多个版本时，不能先升到中间版本（2026-12-14 用户实测）----
            // 镜像/CDN 的旧清单先答完时，旧逻辑会当场收工（比如先升 10.5.4，
            // 重启后才发现 10.6.0）。这里用两个本地清单把"取最高版本"钉住。
            string midJson = Path.Combine(dir, "mid-8.0.3.json");
            File.WriteAllText(midJson, """{ "version": "8.0.3", "url": "mid.zip", "sha256": "00", "notes": "", "minVersion": "" }""");
            string newestJson = Path.Combine(dir, "newest-8.0.4.json");
            File.WriteAllText(newestJson, """{ "version": "8.0.4", "url": "newest.zip", "sha256": "00", "notes": "", "minVersion": "" }""");

            UpdateFeed.Sources = new[]
            {
                (Prefix: "", Url: midJson, NoProxy: true),
                (Prefix: "", Url: newestJson, NoProxy: true),
            };
            var multi = UpdateFeed.FetchBest("8.0.2", out _, out _, out _);
            Check("镜像：同时看到 8.0.3 / 8.0.4 → 直接取最高 8.0.4（不先升中间版）",
                  multi != null && multi.Version == "8.0.4", multi?.Version ?? "null");

            Check("选版纯函数：当前 8.0.1，看到 8.0.2 / 8.0.4 → 8.0.4",
                  UpdateFeed.NewestVersion(new[] { "8.0.2", "8.0.4" }, "8.0.1") == "8.0.4");
            Check("选版纯函数：全部不高于当前 → null（仍报已是最新）",
                  UpdateFeed.NewestVersion(new[] { "8.0.1", "8.0.0" }, "8.0.1") == null);
        }
        finally
        {
            UpdateFeed.Sources = savedSources;
            UpdateFeed.Url = savedUrl;
        }

        Console.WriteLine();
        Console.WriteLine($"  合计 {pass + fail} 条：通过 {pass}，失败 {fail}");
        Console.WriteLine();
        return fail == 0 ? 0 : 1;
    }

    private static string Sha(string file)
    {
        using var fs = File.OpenRead(file);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fs)).ToLowerInvariant();
    }

    /// <summary>
    /// 在沙箱里跑一遍换壳脚本：`-Exe` 指向一个不存在的程序，所以只验
    /// "等进程退出 → 改名留备份 → 解压 → 重启那一步失败但不崩"。
    /// </summary>
    private static (bool ok, string msg) RunSwapSandbox(string script, string instDir, string zip)
    {
        try
        {
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-File");
            psi.ArgumentList.Add(script);
            psi.ArgumentList.Add("-AppPid");
            psi.ArgumentList.Add("999999");                       // 不存在的 pid → 立刻往下走
            psi.ArgumentList.Add("-AppDir");
            psi.ArgumentList.Add(instDir);
            psi.ArgumentList.Add("-Zip");
            psi.ArgumentList.Add(zip);
            psi.ArgumentList.Add("-Exe");
            psi.ArgumentList.Add(Path.Combine(instDir, "no-such-app.exe"));
            using var p = Process.Start(psi);
            string outp = p.StandardOutput.ReadToEnd();
            string err = p.StandardError.ReadToEnd();
            if (!p.WaitForExit(120000))
            {
                try { p.Kill(true); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
                return (false, "换壳脚本超时（120 秒）");
            }
            string msg = err.Trim().Length > 0 ? err.Trim() : outp.Trim();
            return (p.ExitCode == 0, msg.Length > 0 ? msg : ("exit=" + p.ExitCode));
        }
        catch (Exception ex)
        {
            return (false, "起不来 PowerShell：" + ex.Message);
        }
    }
}
