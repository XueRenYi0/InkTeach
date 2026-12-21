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

        // ---- ②b 稳定版指针（2026-12-21）：后台落后一版、手动检查最新版 ----
        var mStable = UpdateFeed.ParseManifest("""
            {
              "version": "8.0.5",
              "url": "new.zip",
              "cn": "cn-new.zip",
              "sha256": "AA",
              "notes": "new",
              "stableVersion": "8.0.4",
              "stableUrl": "old.zip",
              "stableCn": "cn-old.zip",
              "stableSha256": "BB",
              "stableNotes": "old"
            }
            """);
        Check("清单：解析稳定版指针字段",
              mStable != null && mStable.StableVersion == "8.0.4"
              && mStable.StableUrl == "old.zip" && mStable.StableCn == "cn-old.zip"
              && mStable.StableSha256 == "bb" && mStable.StableNotes == "old",
              mStable?.StableVersion ?? "null");
        var tLatest = UpdateFeed.ResolveTarget(mStable, latest: true);
        var tStable = UpdateFeed.ResolveTarget(mStable, latest: false);
        Check("更新目标：主动检查取最新版、静默检查取稳定版",
              tLatest.Version == "8.0.5" && tLatest.Url == "new.zip"
              && tStable.Version == "8.0.4" && tStable.Url == "old.zip"
              && tStable.Cn == "cn-old.zip" && tStable.Sha256 == "bb",
              $"{tLatest.Version} / {tStable.Version}");
        var tFallback = UpdateFeed.ResolveTarget(m1, latest: false);
        Check("更新目标：旧清单无 stable* 时回退最新字段",
              tFallback.Version == "8.0.1" && tFallback.Url == m1.Url,
              tFallback.Version);
        var stableDl = UpdateFeed.DownloadCandidatesFor(
            "https://github.com/a/b/releases/download/v8.0.4/x.zip",
            "https://gitcode.com/a/b/releases/download/v8.0.4/x.zip");
        Check("稳定版下载：cn 直连排最前，仍有兜底候选",
              stableDl.Count >= 2 && stableDl[0].Url.StartsWith("https://gitcode.com/")
              && !stableDl[0].UseProxy,
              stableDl.Count == 0 ? "空" : stableDl[0].Url);

        Check("清单：不是 JSON → null（不崩）", UpdateFeed.ParseManifest("随便一段话") == null);
        Check("清单：null → null", UpdateFeed.ParseManifest(null) == null);

        // ---- ③ 本地取清单（file:// 与裸路径）---------------------------------
        // 2026-12-14：走统一的 TempRoot（%TEMP% 被沙箱封掉时自动退到可写目录），
        // 不要直接用 Path.GetTempPath()——本机自检环境里 %TEMP% 不可写，
        // 原来会在这里直接 FATAL，更新自检根本跑不完。
        string dir = TempRoot.Combine("inkteach-updatetest-" + Guid.NewGuid().ToString("N"));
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

        // ---- ⑥ 文件级更新的安全回归 ----
        string sandbox = Path.Combine(dir, "incident-safety-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sandbox);
        void Put(string root, string relative, string value)
        {
            string file = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, value);
        }
        void Ownership(string root, params string[] files)
        {
            string manifest = Path.Combine(root, UpdateInstall.ManifestPath);
            Directory.CreateDirectory(Path.GetDirectoryName(manifest));
            File.WriteAllLines(manifest, files.Select(f => Sha(Path.Combine(root, f)) + "\t" + f));
        }
        string Old(string name, bool owned = true)
        {
            string root = Path.Combine(sandbox, name);
            Put(root, "InkTeach.exe", "old");
            Put(root, "assets/icon.txt", "old-icon");
            Put(root, "plugins/pdfium/data.txt", "old-plugin");
            if (owned) Ownership(root, "InkTeach.exe", "assets/icon.txt", "plugins/pdfium/data.txt");
            Put(root, "personal.txt", "personal");
            Put(root, "assets/personal.txt", "nested-personal");
            Put(root, "unins000.dat", "old-uninstaller");
            return root;
        }
        string stage = Path.Combine(sandbox, "stage");
        Put(stage, "InkTeach.exe", "new");
        Put(stage, "assets/icon.txt", "new-icon");
        Put(stage, "assets/added.txt", "new-file");
        Put(stage, "plugins/pdfium/data.txt", "new-plugin");
        Ownership(stage, "InkTeach.exe", "assets/icon.txt", "assets/added.txt", "plugins/pdfium/data.txt");
        string zip = Path.Combine(sandbox, "new.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(stage, zip);
        string script = UpdateFeed.WriteSwapScript(Path.Combine(sandbox, "update"));
        // 11.0.4 事故回归：Windows PowerShell 5.1 的 Compress-Archive 会把条目名写成 `assets\xxx`。
        // 换壳脚本必须把反斜杠归一成 '/' 后照常更新（旧客户端兼容），不能拒绝整包。
        string backslashZip = Path.Combine(sandbox, "backslash.zip");
        bool zipHadBackslash = false;
        using (var za = System.IO.Compression.ZipFile.Open(backslashZip, System.IO.Compression.ZipArchiveMode.Create))
        {
            foreach (string bf in Directory.GetFiles(stage, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(stage, bf).Replace('\\', '/');
                string bsName = rel.Replace('/', '\\');
                if (bsName.Contains('\\')) zipHadBackslash = true;
                var ze = za.CreateEntry(bsName);
                using var zin = File.OpenRead(bf);
                using var zout = ze.Open();
                zin.CopyTo(zout);
            }
        }
        string backslashRoot = Old("backslash-entry");
        var (bsOk, bsMsg) = RunSwapSandbox(script, backslashRoot, backslashZip);
        Check("反斜杠 ZIP 条目（旧 Compress-Archive）可更新",
              zipHadBackslash && bsOk
              && File.ReadAllText(Path.Combine(backslashRoot, "InkTeach.exe")) == "new",
              bsMsg);

        foreach (string name in new[] { "Downloads", "Desktop" })
        {
            string root = Old(name);
            string historical = Old(name + ".old-20261220-120000", false);
            var (ok, message) = RunSwapSandbox(script, root, zip);
            Check("共享目录文件级升级成功 " + name, ok, message);
            Check("新版程序与资源已到位", File.ReadAllText(Path.Combine(root, "InkTeach.exe")) == "new"
                  && File.ReadAllText(Path.Combine(root, "assets/icon.txt")) == "new-icon"
                  && File.Exists(Path.Combine(root, "assets/added.txt")));
            Check("个人文件、插件、卸载程序和旧备份保持原样",
                  File.ReadAllText(Path.Combine(root, "personal.txt")) == "personal"
                  && File.ReadAllText(Path.Combine(root, "assets/personal.txt")) == "nested-personal"
                  && File.ReadAllText(Path.Combine(root, "plugins/pdfium/data.txt")) == "old-plugin"
                  && File.ReadAllText(Path.Combine(root, "unins000.dat")) == "old-uninstaller"
                  && UpdateFeed.CleanupOldBackups(root) == 0
                  && File.ReadAllText(Path.Combine(historical, "personal.txt")) == "personal");
            Check("保留事务备份", Directory.GetFiles(root, "committed", SearchOption.AllDirectories).Length == 1);
        }
        string legacy = Old("legacy", false);
        Check("缺少旧清单的客户端拒绝自动安装", !UpdateInstall.HasOwnership(Path.Combine(legacy, "InkTeach.exe"))
              && !RunSwapSandbox(script, legacy, zip).ok && File.ReadAllText(Path.Combine(legacy, "personal.txt")) == "personal");
        string collision = Old("collision");
        Put(collision, "assets/added.txt", "personal-collision");
        Check("未登记的重名文件阻断整个更新", !RunSwapSandbox(script, collision, zip).ok
              && File.ReadAllText(Path.Combine(collision, "InkTeach.exe")) == "old"
              && File.ReadAllText(Path.Combine(collision, "assets/added.txt")) == "personal-collision");
        string edited = Old("edited");
        Put(edited, "assets/icon.txt", "modified");
        Check("已修改的文件阻断整个更新", !RunSwapSandbox(script, edited, zip).ok
              && File.ReadAllText(Path.Combine(edited, "assets/icon.txt")) == "modified"
              && File.ReadAllText(Path.Combine(edited, "InkTeach.exe")) == "old");
        foreach (int after in new[] { 1, 2, 3, 4 })
        {
            string root = Old("rollback-" + after);
            string m = Sha(Path.Combine(root, UpdateInstall.ManifestPath));
            var (ok, msg) = RunSwapSandbox(script, root, zip, after);
            Check("第 " + after + " 步故障自动回滚", !ok && msg.Contains("Rollback complete")
                  && File.ReadAllText(Path.Combine(root, "InkTeach.exe")) == "old"
                  && File.ReadAllText(Path.Combine(root, "assets/icon.txt")) == "old-icon"
                  && !File.Exists(Path.Combine(root, "assets/added.txt"))
                  && Sha(Path.Combine(root, UpdateInstall.ManifestPath)) == m
                  && File.ReadAllText(Path.Combine(root, "personal.txt")) == "personal", msg);
        }
        string wrong = Old("bad-sha");
        Check("下载后 ZIP 被篡改时拒绝更新", !RunSwapSandbox(script, wrong, zip, expectedSha: new string('0', 64)).ok
              && File.ReadAllText(Path.Combine(wrong, "InkTeach.exe")) == "old");
        string badZip = Path.Combine(sandbox, "bad.zip");
        File.Copy(zip, badZip);
        using (var archive = System.IO.Compression.ZipFile.Open(badZip, System.IO.Compression.ZipArchiveMode.Update))
        using (var writer = new StreamWriter(archive.CreateEntry("../escape.txt").Open()))
            writer.Write("escape");
        string traversal = Old("traversal");
        Check("拒绝 ZIP 路径越界", !RunSwapSandbox(script, traversal, badZip).ok
              && !Directory.EnumerateFiles(traversal, "escape.txt", SearchOption.AllDirectories).Any()
              && File.ReadAllText(Path.Combine(traversal, "InkTeach.exe")) == "old");
        Check("ZIP 不由更新脚本删除", File.Exists(zip));
        Check("更新版本路径校验拒绝越界", !UpdateInstall.ValidVersion("..") && !UpdateInstall.ValidVersion("1/2")
              && UpdateInstall.ValidVersion("11.0.1"));
        Check("脚本纯 ASCII", UpdateFeed.SwapScriptBody.All(c => c < 128));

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
    private static (bool ok, string msg) RunSwapSandbox(string script, string instDir, string zip, int failAfter = 0, string expectedSha = null)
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
            psi.ArgumentList.Add(Path.Combine(instDir, "InkTeach.exe"));
            psi.ArgumentList.Add("-ExpectedSha");
            psi.ArgumentList.Add(expectedSha ?? Sha(zip));
            psi.ArgumentList.Add("-NoRestart");
            if (failAfter > 0)
            {
                psi.ArgumentList.Add("-TestFailAfter");
                psi.ArgumentList.Add(failAfter.ToString());
            }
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
