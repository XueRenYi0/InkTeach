// [职责] 自动更新：版本比较、清单解析、下载/换壳。
// [测试] --updatetest

using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;

namespace InkEngine;

/// <summary>自动更新的当前状态（界面拿它显示「检查更新」那一行）。</summary>
public enum UpdateStage
{
    /// <summary>没配更新源（默认状态，完全正常）。</summary>
    NotConfigured = 0,
    Idle,
    Checking,
    UpToDate,
    /// <summary>发现新版本（再点一次就下载）。</summary>
    Available,
    Downloading,
    /// <summary>下载校验完毕，马上重启换壳。</summary>
    Ready,
    Failed,
}

/// <summary>
/// **自动更新**（2026-09-29 起）。三件事：查清单 → 比版本 → 下载并校验 sha256；
/// 下载好之后交给一个"换壳"脚本（它等我们退出 → 把旧目录改名 → 解压新的 → 重启）。
///
/// 清单（`update.json`，扁平、只有字符串，**故意不用 JSON 库**——和 Settings 同一个理由）：
/// <code>
/// {
///   "version": "8.0.1",
///   "url":     "https://github.com/&lt;账号&gt;/&lt;仓库&gt;/releases/latest/download/InkTeach-8.0.1-win-x64.zip",
///   "sha256":  "……64 位十六进制……",
///   "notes":   "一句话说明",
///   "minVersion": "8.0.0"
/// }
/// </code>
///
/// 三个设计决定：
///   1. **不用 GitHub API**（`/releases/latest` 那个匿名限流 60 次/小时，几十台教室机一起
///      点就废了）。清单放在**仓库里的一个文件**（raw 地址）——没有 API、没有 token，
///      而且比 release 附件新（附件走 CDN，刚发新版时会有一段时间取回来还是旧的，实测过）。
///   2. **一串候选源、并行探测、先到先得**（见 <see cref="Sources"/>）：国内教室机连不上
///      GitHub，所以前面几项是国内加速站、最后一项才是 GitHub 直连；六条源同时问，
///      谁先报"有新版"就用谁，报"已是最新"必须全部问完（规则见 <see cref="FetchBest"/>）。
///      下载优先走响应快的国内加速站，卡住/失败自动换下一条。用户还可以用 settings.json 的
///      `update.url` 换成局域网共享（**非空就只用它**）。
///   3. **换壳用 PowerShell 脚本**（Win10/11 自带），不落地 .cmd：路径里的空格、
///      中文、引号在 .cmd 里是灾难。脚本内容固定，路径用参数传。
/// </summary>
internal static class UpdateFeed
{
    /// <summary>清单在 GitHub 仓库里的原始地址（所有加速站都指向它）。
    /// 2026-11-17 起回到**最早那个公开仓库** `XueRenYi0/InkTeach`：源码、Release、清单都在这里，
    /// 不再依赖 `InkTeach-Releases`（它只留一条过渡清单给 9.7–9.9.2 的老客户端）。</summary>
    private const string RawUrl =
        "https://raw.githubusercontent.com/XueRenYi0/InkTeach/main/update.json";



    /// <summary>
    /// 更新源候选表（**十条同时问，见 <see cref="FetchBest"/>**）。每项 = (前缀, 上游地址, 直连)：
    /// 前缀非空 = "这台机器连不上 GitHub，借一个国内加速站过去"。
    ///
    /// 为什么需要它们（2026-09-29 实测：教室网络直连 GitHub 21 秒超时）：
    /// 下面 5 个加速站当时**清单和 33 MB 的 zip 都能过**——zip 走 gh-proxy.com
    /// 实测 32.9 MB / 3 秒、**sha256 与清单一致**；同时测的另外 9 个
    /// （mirror.ghproxy.com / hub.gitmirror.com / github.moeyy.xyz / ghproxy.cc /
    /// ghps.cc / gitdl.cn / kkgithub / bgithub[只收 raw、不收 zip] 等）当时已挂或超时。
    /// 加速站会生老病死，**多列几条、谁快用谁**就是为这个；内容安全不靠它们：
    /// 下载后 sha256 对不上直接拒绝安装。
    ///
    /// 大学镜像站那条路走不通：清华 / 南大 / 北外 / 中科大 / CERNET 的
    /// `github-release` 实测**都不覆盖任意仓库**（连 cli/cli 都是 404，白名单制）。
    ///
    /// 用户可以用 settings.json 的 `update.url` 换成局域网共享（**非空就只用它**，
    /// 教室环境最稳的一条）。
    /// </summary>
    /// 第三项 NoProxy：true = 这条源**直连、不许走系统代理**（国内源和加速站都属这一档；
    /// 很多机器上留着"给 GitHub 用的"半死代理，走它会一直卡到超时，见 NewHttp 的注释）。
    public static (string Prefix, string Url, bool NoProxy)[] Sources =
    {
        ("https://gh-proxy.com/",     RawUrl, true),
        ("https://ghfast.top/",       RawUrl, true),
        ("https://gh.jasonzeng.dev/", RawUrl, true),
        ("https://gh.llkk.cc/",       RawUrl, true),
        ("https://ghproxy.net/",      RawUrl, true),
        // GitCode（2026-10-08 加）：**API v5 直出 raw 文件**——网页那些 /raw/... 路径
        // 全被 SPA/人机验证拦着，只有这条 API 直出（实测 0.2s、免登录、返回真 JSON）。
        // 用户另一台机"不开代理死活检查失败、开了才能更新"，就缺它这一类源：
        // GitHub 被墙、加速站/jsDelivr 也不通时，全靠它兜底。zip 下载那边清单的
        // `cn`（GitCode 发行版直链）本来就在；这条补的是**清单本身**的国内直连。
        // 2026-11-17：GitCode 上是**发布镜像** `InkTeach-Releases`（只放附件 + 这条过渡清单），
        // 源码仓库只回 GitHub 原仓库；这条镜像清单内容指向原仓库的最新版，给国内直连兜底。
        ("", "https://gitcode.com/api/v5/repos/XueRenYI0/InkTeach-Releases/raw/update.json?ref=main", true),
        ("",                          RawUrl, false),   // GitHub 直连（能上的机器走它最省事）
        // jsDelivr：把 GitHub 仓库里的清单从国内 CDN 取（2026-10-03 实测 4 个域名全通，
        // 不需要任何国内账号/实名）。缓存最长 12 小时——刚发新版时它可能稍旧，但**有别的源
        // 先报新版**，它只在"全说已是最新"时提供最快的国内应答；发版时 publish.ps1 会 purge。
        ("", "https://cdn.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json", true),
        ("", "https://fastly.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json", true),
        ("", "https://gcore.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json", true),
    };

    /// <summary>
    /// 用户配置的更新源（settings.json 的 `update.url`）。**非空就只用它**（不试候选表）——
    /// 教室机器上指到局域网共享，比任何公网镜像都稳。
    /// </summary>
    public static string Url = "";

    /// <summary>有没有可用的更新源（用户配置的算一条；候选表里未填写的会跳过）。</summary>
    public static bool HasAnySource
    {
        get
        {
            if (Url.Length > 0) return true;
            foreach (var s in Sources)
                if (!string.IsNullOrWhiteSpace(s.Url) && !s.Url.Contains("<账号>")) return true;
            return false;
        }
    }

    /// <summary>
    /// **同时**问所有候选源，取**版本号最高**的那份清单（不是谁先答完就用谁）；
    /// 全都说"已是最新"才算数（返回其中响应最快的一份）。
    ///
    /// <paramref name="downloads"/>：按"先用谁下载"排好序的 zip 候选（同版本的国内加速站
    /// 在前、GitHub 直连在后兜底，失败逐条换）。每项带"走不走系统代理"——加速站一律直连，
    /// GitHub 直链 / 用户自配源才用系统代理（理由见 <see cref="NewHttp"/>）。
    ///
    /// ⚠ 规则不是"第一个能取到就用"，也**不是"谁先报新版就听谁的"**：
    /// 每个加速站 / CDN 都有自己的缓存，刚发新版时旧清单可能先答完
    /// （2026-09-29 真机踩到：发了 8.0.2 之后 gh-proxy.com 仍送 8.0.1，
    /// App 显示"已是最新"，用户就再也点不动了）。
    ///
    /// 2026-12-14 用户实测又踩到另一半：落后好几个版本的用户会**先升到中间版本**，
    /// 重启后再升一次才到最新——因为 10.5.4 的旧清单先答、旧逻辑当场收工。
    /// 现在收到第一个"确实有新版本"后，再等最多 <c>SettleMs</c>（2.5 秒）或等所有源
    /// 答完，把这段时间内的应答都收进来，取**版本号最高**的那份。
    ///
    /// 为什么并行（2026-10-02，用户反馈"有时检查失败、有时等很久"）：原来是按顺序试，
    /// 每条最多 15 秒，六条全挂最坏要等 90 秒才报失败，而挂掉的源恰恰最耗时。
    /// 现在同时发出、单条超时 8 秒（<see cref="ManifestTimeout"/>）：有新版本时
    /// 通常 1~2 秒内就能收齐；只有"已是最新"才需要等到最慢的一条。
    /// </summary>
    public static Manifest FetchBest(string currentVersion, out string usedUrl, out string error)
        => FetchBest(currentVersion, out usedUrl, out error, out _);

    /// <summary>带下载候选的版本（<paramref name="downloads"/> 见上一条的说明）。</summary>
    public static Manifest FetchBest(string currentVersion, out string usedUrl, out string error,
                                     out List<(string Url, bool UseProxy)> downloads)
    {
        usedUrl = null;
        error = null;
        downloads = new List<(string Url, bool UseProxy)>();

        if (Url.Length > 0)
        {
            // 用户自己填的源：照他用系统代理（他的环境他自己清楚）。只用它，不试候选表。
            var one = Fetch(Url, out error);
            if (one != null)
            {
                usedUrl = Url;
                // 2026-10-08：**清单自带的"国内直连（cn）"也要排进来，而且排最前**——
                // 否则自配源只试清单的 url（通常 GitHub 直链、走系统代理），没代理的
                // 机器就"查得到新版、装不上包"（用户另一台机的现象）。cn 是直连。
                if (!string.IsNullOrWhiteSpace(one.Cn))
                    AddDownload(downloads, one.Cn, useProxy: false);
                AddDownload(downloads, one.Url, useProxy: true);
            }
            return one;
        }

        // ---- 同时发出，谁先答完谁先被处理（完成顺序 = 响应快慢）--------------------
        var pending = new List<Task<Probe>>();
        foreach (var s in Sources)
        {
            if (string.IsNullOrWhiteSpace(s.Url) || s.Url.Contains("<账号>")) continue;   // 还没填的跳过
            var src = s;
            pending.Add(Task.Run(() => ProbeSource(src)));
        }

        var errs = new List<string>();
        var answered = new List<Probe>();
        long firstNewAt = 0;                    // 收到第一个"确实有新版本"的时刻

        // 2026-12-14：**收到第一个新版后别立刻收工**。镜像 / CDN 的清单有滞后，
        // 落后好几个版本的用户会先被带到中间版本（用户实测：更新两次才到最新）。
        // 再等一小会儿（最多 2.5 秒，或者等所有源都答完）把所有应答收齐，取最高版本。
        const int SettleMs = 2500;
        while (pending.Count > 0)
        {
            Task<Probe> t;
            if (firstNewAt == 0)
            {
                t = Task.WhenAny(pending).GetAwaiter().GetResult();
            }
            else
            {
                long left = SettleMs - (Environment.TickCount64 - firstNewAt);
                if (left <= 0) break;
                var any = Task.WhenAny(pending);
                if (!any.Wait((int)left)) break;   // 等超时就不再为慢源拖时间
                t = any.Result;
            }

            pending.Remove(t);
            Probe p;
            try { p = t.GetAwaiter().GetResult(); }
            catch (Exception ex) { errs.Add("探测源异常：" + Flatten(ex)); continue; }

            if (p.Manifest == null) { errs.Add(p.Error); continue; }

            answered.Add(p);
            if (firstNewAt == 0 && CompareVersions(p.Manifest.Version, currentVersion) > 0)
                firstNewAt = Environment.TickCount64;
        }

        // 取**所有应答里版本最高**的那份；只有"没有更高版本"才回退到最快的那份（已是最新）。
        Probe winner = PickWinner(answered, currentVersion);
        Probe chosen = winner ?? (answered.Count > 0 ? answered[0] : null);
        if (chosen == null)
        {
            error = errs.Count > 0 ? string.Join("；", errs) : "没有配置任何更新源";
            return null;
        }

        usedUrl = chosen.Source.Prefix + chosen.Source.Url;

        // ---- 下载候选排序（2026-10-03 起"优先国内"）----------------------------------
        // ① 清单里自带的 `cn`（Gitee 直链）永远排第一；② 国内清单源自己放的包；
        // ③ 已答完的加速站（按响应快慢）；④ GitHub 直连 / 兜底。失败逐条换。
        if (!string.IsNullOrWhiteSpace(chosen.Manifest.Cn))
            AddDownload(downloads, chosen.Manifest.Cn, useProxy: false);
        foreach (var p in answered)
            if (CompareVersions(p.Manifest.Version, chosen.Manifest.Version) == 0
                && !p.Manifest.Url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)
                && !p.Manifest.Url.StartsWith("http://github.com/", StringComparison.OrdinalIgnoreCase))
                AddDownload(downloads, p.Manifest.Url, useProxy: false);
        foreach (var p in answered)
            if (p.Source.Prefix.Length > 0
                && CompareVersions(p.Manifest.Version, chosen.Manifest.Version) == 0)
                AddDownload(downloads, RewriteZipUrl(chosen.Manifest.Url, p.Source.Prefix),
                            useProxy: false);
        AddDownload(downloads, RewriteZipUrl(chosen.Manifest.Url, chosen.Source.Prefix),
                    useProxy: chosen.Source.Prefix.Length == 0);
        foreach (var p in answered)
            AddDownload(downloads, RewriteZipUrl(chosen.Manifest.Url, p.Source.Prefix),
                        useProxy: p.Source.Prefix.Length == 0);
        foreach (var s in Sources)
        {
            if (string.IsNullOrWhiteSpace(s.Url) || s.Url.Contains("<账号>")) continue;
            if (s.Prefix.Length > 0)
                AddDownload(downloads, RewriteZipUrl(chosen.Manifest.Url, s.Prefix), useProxy: false);
        }
        foreach (var s in Sources)
        {
            if (string.IsNullOrWhiteSpace(s.Url) || s.Url.Contains("<账号>")) continue;
            AddDownload(downloads, RewriteZipUrl(chosen.Manifest.Url, s.Prefix),
                        useProxy: s.Prefix.Length == 0);
        }

        return chosen.Manifest;
    }

    /// <summary>一条源的探测结果（并行任务体，2026-10-02）。</summary>
    private sealed class Probe
    {
        public (string Prefix, string Url, bool NoProxy) Source;
        public Manifest Manifest;
        public string Error;
    }

    /// <summary>探测一条源；错误文案带上"直连/走系统代理"，日志一眼能看懂。</summary>
    private static Probe ProbeSource((string Prefix, string Url, bool NoProxy) s)
    {
        bool noProxy = s.NoProxy || s.Prefix.Length > 0;
        var m = Fetch(s.Url, out string e, useProxy: !noProxy);
        return new Probe
        {
            Source = s,
            Manifest = m,
            Error = $"{HostOf(s.Url)}（{(noProxy ? "直连" : "走系统代理")}）：{e}",
        };
    }

    /// <summary>在所有应答里挑**版本号最高且高于当前版本**的那份；没有就返回 null。</summary>
    private static Probe PickWinner(List<Probe> answered, string currentVersion)
    {
        Probe best = null;
        foreach (var p in answered)
        {
            if (p.Manifest == null) continue;
            if (CompareVersions(p.Manifest.Version, currentVersion) <= 0) continue;
            if (best == null || CompareVersions(p.Manifest.Version, best.Manifest.Version) > 0)
                best = p;
        }
        return best;
    }

    /// <summary>
    /// 从一组版本号里挑最高的、且高于 <paramref name="currentVersion"/> 的那个；
    /// 没有则返回 null。抽成纯函数是为了离线自检（`--updatetest`）能直接钉住
    /// 「落后多个版本时不能先升到中间版本」这条规则。
    /// </summary>
    internal static string NewestVersion(IEnumerable<string> versions, string currentVersion)
    {
        string best = null;
        foreach (var v in versions)
        {
            if (string.IsNullOrWhiteSpace(v)) continue;
            if (CompareVersions(v, currentVersion) <= 0) continue;
            if (best == null || CompareVersions(v, best) > 0) best = v;
        }
        return best;
    }

    /// <summary>加一条下载候选（去重、空地址跳过）。</summary>
    private static void AddDownload(List<(string Url, bool UseProxy)> list, string url, bool useProxy)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        foreach (var d in list)
            if (string.Equals(d.Url, url, StringComparison.OrdinalIgnoreCase)) return;
        list.Add((url, useProxy));
    }

    /// <summary>
    /// 走加速站时，把清单里的 **zip 地址也套上同一个前缀**（纯函数版，见
    /// <see cref="FetchBest"/> 里构造下载候选那几行）。
    ///
    /// 为什么必须重写：教室机连不上 GitHub，清单里写的是 `github.com/.../下载/zip`
    /// 直链，不套前缀就下不动（清单几百字节能过、33 MB 的包过不去，那就成了
    /// "查得到新版、装不上"）。只重写**指向 GitHub 的**地址：局域网共享、
    /// 已经带前缀的、或其它镜像的地址一律不动。
    /// </summary>
    internal static string RewriteZipUrl(string url, string prefix)
    {
        if (prefix.Length == 0 || url.Length == 0) return url;
        if (url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return url;
        if (url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("http://github.com/", StringComparison.OrdinalIgnoreCase))
            return prefix + url;
        return url;
    }

    /// <summary>日志里只写主机名，别把整条长 URL 糊上去。</summary>
    internal static string HostOf(string url)
    {
        try { return new Uri(url).Host; } catch { return url; }
    }

    /// <summary>版本号里可能有路径非法字符（清单是外来的）——化作安全文件名。</summary>
    internal static string SafeVer(string ver)
    {
        if (string.IsNullOrWhiteSpace(ver)) return "0";
        var bad = Path.GetInvalidFileNameChars();
        var sb = new System.Text.StringBuilder(ver.Length);
        foreach (char c in ver) sb.Append(Array.IndexOf(bad, c) >= 0 ? '_' : c);
        return sb.ToString();
    }

    /// <summary>
    /// 某个版本的更新工作目录（下载的 zip、换壳脚本、swap.log、done.txt 都在这儿）。
    /// **换壳脚本自己算出来的目录必须和这里一致**（它用 <c>$PSCommandPath</c> 的父目录）。
    /// </summary>
    public static string UpdateDirFor(string ver) =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "InkTeach", "update", SafeVer(ver));

    /// <summary>
    /// 启动后清理安装目录旁边遗留的 `...old-YYYYMMDD-HHMMSS` 备份。
    ///
    /// 为什么放在 App 侧而不是只靠换壳脚本：换壳脚本是**旧版本**写出来并执行的，
    /// 修好脚本只能保证“下一次更新”不再堆；用户机器上已经堆出来的旧目录，需要
    /// 新版本启动后自己扫一遍。只删“名字带 .old- 且里面有 InkTeach.exe”的同级目录，
    /// 不碰用户自己的其它文件夹；删不掉（被占用/权限）就跳过，下次再试。
    ///
    /// 新版本已经启动成功，旧备份不再需要，**全部删掉**；如果当前进程本身就是从
    /// `.old-*` 启动的，跳过自己（这一份还在用），其余照删。
    /// </summary>
    public static int CleanupOldBackups(string appDir = null)
    {
        try
        {
            appDir ??= Path.GetDirectoryName(Environment.ProcessPath ?? "");
            if (string.IsNullOrWhiteSpace(appDir)) return 0;
            string current = Path.GetFullPath(appDir);
            var backups = UpdateSafety.FindMatchingOldBackups(current);

            int removed = 0;
            foreach (string dir in backups)
            {
                if (!UpdateSafety.IsSafeToDeleteOldBackup(dir, current))
                {
                    Console.WriteLine($"自动更新：保留旧备份目录 {dir}（检测到非本软件文件，跳过自动清理）");
                    continue;
                }
                try { Directory.Delete(dir, true); removed++; }
                catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }                                      // 被占用就下次再清
            }
            if (removed > 0)
                Console.WriteLine($"自动更新：清理了 {removed} 个旧备份目录");
            return removed;
        }
        catch { return 0; }
    }

    /// <summary>启动期立即抢救旧备份里的用户个人文件（薄包装，供 Engine.Host.cs 与单测调用）。</summary>
    public static UpdateSafety.RescueResult RescueUserFilesFromOldBackups(string appDir = null)
        => UpdateSafety.RescueUserFilesFromOldBackups(appDir);

    /// <summary>
    /// 删除升级后残留的包内字体（2026-11-16 起不再随包分发 `assets/fonts`）。
    ///
    /// 只在**当前程序目录**下清：`assets/fonts/*.ttf` 和同目录的 OFL 文本。
    /// 文件不存在、被占用或没权限都直接跳过（下次启动再试），绝不因此影响启动。
    /// 目录删空后顺手删掉空目录；`assets` 里还有群二维码等文件，不动。
    /// </summary>
    public static int CleanupStaleFonts(string appDir = null)
    {
        try
        {
            appDir ??= Path.GetDirectoryName(Environment.ProcessPath ?? "");
            if (string.IsNullOrWhiteSpace(appDir)) return 0;
            string dir = Path.Combine(appDir, "assets", "fonts");
            if (!Directory.Exists(dir)) return 0;

            int removed = 0;
            foreach (string f in Directory.GetFiles(dir, "*.ttf"))
            {
                try { File.Delete(f); removed++; }
                catch { /* 有意忽略：被占用/没权限就下次再清 */ }
            }
            foreach (string f in Directory.GetFiles(dir, "*.txt"))
            {
                try { File.Delete(f); removed++; }
                catch { /* 有意忽略：被占用/没权限就下次再清 */ }
            }
            try
            {
                if (Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir);
            }
            catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            if (removed > 0)
                Console.WriteLine($"升级清理：删除了 {removed} 个残留字体文件");
            return removed;
        }
        catch { return 0; }
    }

    /// <summary>
    /// 老版本（9.x / 10.0.2）自动更新到精简版时，旧换壳脚本尚未迁移 pdfium.dll / plugins\。
    /// 新进程在 <see cref="CleanupOldBackups"/> 删掉 <c>.old-*</c> 备份前主动搬运一次，
    /// 让老用户覆盖升级后打开 PDF 完全无感。
    /// </summary>
    public static int MigrateFromOldBackups(string appDir = null)
    {
        try
        {
            appDir ??= Path.GetDirectoryName(Environment.ProcessPath ?? "");
            if (string.IsNullOrWhiteSpace(appDir)) return 0;
            string current = Path.GetFullPath(appDir);
            var backups = UpdateSafety.FindMatchingOldBackups(current);

            int migrated = 0;
            foreach (string d in backups)
            {
                // 1) 保留旧备份里的便携 plugins\*
                string oldPlugins = Path.Combine(d, "plugins");
                if (Directory.Exists(oldPlugins))
                {
                    string dstPlugins = Path.Combine(current, "plugins");
                    foreach (string sub in Directory.GetDirectories(oldPlugins))
                    {
                        string dstSub = Path.Combine(dstPlugins, Path.GetFileName(sub));
                        if (Directory.Exists(dstSub)) continue;
                        try { CopyDirectoryRecursive(sub, dstSub); migrated++; }
                        catch { /* 有意忽略：迁移失败不影响主流程 */ }
                    }
                }

                // 2) 老版根目录 pdfium.dll 迁入 plugins\pdfium\
                string oldPdf = Path.Combine(d, "pdfium.dll");
                string curPdfRoot = Path.Combine(current, "pdfium.dll");
                string curPdfPlugin = Path.Combine(current, "plugins", "pdfium", "pdfium.dll");
                if (File.Exists(oldPdf) && !File.Exists(curPdfRoot) && !File.Exists(curPdfPlugin))
                {
                    try
                    {
                        string dstPdfDir = Path.Combine(current, "plugins", "pdfium");
                        Directory.CreateDirectory(dstPdfDir);
                        File.Copy(oldPdf, curPdfPlugin, overwrite: false);
                        string oldLic = Path.Combine(d, "pdfium-licenses");
                        if (Directory.Exists(oldLic))
                            CopyDirectoryRecursive(oldLic, Path.Combine(dstPdfDir, "pdfium-licenses"));
                        string pdfVer = "0.0.0";
                        try
                        {
                            string fileVer = FileVersionInfo.GetVersionInfo(curPdfPlugin).FileVersion;
                            if (!string.IsNullOrWhiteSpace(fileVer))
                                pdfVer = fileVer.Trim().Replace("\"", "");
                        }
                        catch { /* 读不到文件版本时退回 0.0.0，更新逻辑会提示修复 */ }
                        string mf = $"{{\"id\":\"pdfium\",\"name\":\"PDF 批注引擎\",\"version\":\"{pdfVer}\",\"pluginVersion\":\"1.0.0\",\"kind\":0,\"entry\":\"pdfium.dll\",\"capabilities\":[\"pdf.render\"]}}";
                        File.WriteAllText(Path.Combine(dstPdfDir, "plugin.json"), mf, new System.Text.UTF8Encoding(false));
                        migrated++;
                        Console.WriteLine("升级迁移：已将旧版 pdfium.dll 迁入 plugins\\pdfium");
                    }
                    catch { /* 有意忽略：迁移失败不影响主流程 */ }
                }
            }
            return migrated;
        }
        catch { return 0; }
    }

    /// <summary>
    /// 清理覆盖安装遗留在根目录的旧版 libSkiaSharp.dll（10.1.0 起主程序不再依赖 SkiaSharp；
    /// AI 插件自带的 <c>plugins\ai\libSkiaSharp.dll</c> 不受影响）。
    /// </summary>
    public static bool CleanupStaleRootSkia(string appDir = null)
    {
        try
        {
            appDir ??= Path.GetDirectoryName(Environment.ProcessPath ?? "");
            if (string.IsNullOrWhiteSpace(appDir)) return false;
            string stale = Path.Combine(appDir, "libSkiaSharp.dll");
            if (!File.Exists(stale)) return false;
            File.Delete(stale);
            Console.WriteLine("升级清理：已删除根目录旧版 libSkiaSharp.dll");
            return true;
        }
        catch { return false; }
    }

    private static void CopyDirectoryRecursive(string srcDir, string dstDir)
    {
        Directory.CreateDirectory(dstDir);
        foreach (string f in Directory.GetFiles(srcDir))
            File.Copy(f, Path.Combine(dstDir, Path.GetFileName(f)), overwrite: true);
        foreach (string sub in Directory.GetDirectories(srcDir))
            CopyDirectoryRecursive(sub, Path.Combine(dstDir, Path.GetFileName(sub)));
    }

    /// <summary>
    /// 建一个取清单 / 下载用的 <see cref="HttpClient"/>。<paramref name="useProxy"/>=false
    /// 时**显式不走系统代理**。
    ///
    /// 为什么要有这个开关（2026-09-29 实测踩到）：很多机器上留着"给 GitHub 用的"
    /// 系统代理（VPN / 加速器留下的 `127.0.0.1:端口`）。那个代理一旦没在跑（或者
    /// 半死不活），**走它的请求会一直卡到超时**——于是"明明直连就能用的国内加速站"
    /// 全被否决，更新检查看起来像坏了（开发机上蹲了半小时才看清）。
    /// 规矩：**加速站一律直连**（它们本来就是国内直连的）；GitHub 直连和用户自配的
    /// 源才用系统代理——那两条本来就是给"有代理/VPN 的人"准备的。
    /// </summary>
    private static HttpClient NewHttp(TimeSpan timeout, bool useProxy)
    {
        HttpClient http = useProxy
            ? new HttpClient()
            : new HttpClient(new HttpClientHandler { UseProxy = false });
        http.Timeout = timeout;
        http.DefaultRequestHeaders.UserAgent.ParseAdd("InkTeach-updater/" + CurrentVersion);
        return http;
    }

    /// <summary>
    /// 取清单的单条超时（并行探测，总时长封顶就是它）。原来是 15 秒/条、按顺序试，
    /// 六条全挂最坏要等 90 秒才报失败；现在六条同时问，最慢也就等这一条（2026-10-02）。
    /// </summary>
    private static readonly TimeSpan ManifestTimeout = TimeSpan.FromSeconds(8);

    /// <summary>
    /// 下载时"零进度"上限：这么久没有新字节就判这条源卡死，掐掉、换下一条候选
    /// （连接上了却一直不吐数据的半死镜像，不能让它耗满整体 10 分钟，2026-10-02）。
    /// </summary>
    private static readonly TimeSpan DownloadStall = TimeSpan.FromSeconds(30);

    /// <summary>本程序的版本（入口程序集，即 InkTeach.exe 的 `&lt;Version&gt;`）。</summary>
    public static string CurrentVersion { get; } = ReadVersion();

    private static string ReadVersion()
    {
        try
        {
            var asm = System.Reflection.Assembly.GetEntryAssembly()
                      ?? System.Reflection.Assembly.GetExecutingAssembly();

            // 优先读**信息版本**（就是 csproj 的 `<Version>`，如 8.6.0）。
            // 为什么不信 `AssemblyVersion`：它是给 .NET 程序集绑定用的，曾经被单独钉死在
            // 8.5.1 而 `<Version>` 已升到 8.6.0——装完更新 App 仍自报 8.5.1，于是永远
            // 提示"有新版本 8.6.0"（2026-10-02 发现）。信息版本才是"发布版本"。
            var attrs = (System.Reflection.AssemblyInformationalVersionAttribute[])
                asm.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false);
            if (attrs.Length > 0 && !string.IsNullOrWhiteSpace(attrs[0].InformationalVersion))
            {
                string s = attrs[0].InformationalVersion.Trim();
                int plus = s.IndexOf('+');                 // 有的构建会带 +提交号
                if (plus >= 0) s = s[..plus];
                if (s.Length > 0) return s;
            }

            var v = asm.GetName().Version;
            return v == null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
        catch { return "0.0.0"; }
    }

    /// <summary>清单内容。字段都是字符串，空 = 没写。</summary>
    internal sealed class Manifest
    {
        public string Version = "";
        public string Url = "";
        public string Sha256 = "";
        public string Notes = "";
        public string MinVersion = "";
        /// <summary>国内直链（Gitee 发行版附件；可空）。App 优先从它下载 zip，失败再退加速站。</summary>
        public string Cn = "";
    }

    // ---- 版本比较 ------------------------------------------------------------

    /// <summary>
    /// 版本比较：`a &gt; b` 返回正数。只认数字段（"8.0.1" / "8.0.0.0" / "8.0.1-beta" 都行，
    /// 非数字段当 0）。**不能用字符串比**——"8.0.10" &gt; "8.0.9" 但字符串比会反过来。
    /// </summary>
    public static int CompareVersions(string a, string b)
    {
        var pa = ParseParts(a);
        var pb = ParseParts(b);
        int n = Math.Max(pa.Length, pb.Length);
        for (int i = 0; i < n; i++)
        {
            int va = i < pa.Length ? pa[i] : 0;
            int vb = i < pb.Length ? pb[i] : 0;
            if (va != vb) return va - vb;
        }
        return 0;
    }

    private static int[] ParseParts(string v)
    {
        if (string.IsNullOrWhiteSpace(v)) return Array.Empty<int>();
        var parts = v.Trim().Split('.');
        var nums = new List<int>(parts.Length);
        foreach (var p in parts)
        {
            int end = 0;
            while (end < p.Length && char.IsAsciiDigit(p[end])) end++;
            nums.Add(end > 0 && int.TryParse(p.AsSpan(0, end), out int n) ? n : 0);
        }
        return nums.ToArray();
    }

    // ---- 取清单 --------------------------------------------------------------

    /// <summary>
    /// 取清单。**同时支持 http(s) 和本地路径 / file://**——后者是给自检用的：
    /// 自检不能依赖网络（也不该往真 GitHub 上打请求）。
    /// 失败返回 null 并给出用户能看懂的原因（网络错误、404、格式不对……）。
    /// </summary>
    /// <summary>
    /// 取清单。<paramref name="useProxy"/>=false 表示**完全不走系统代理**
    /// （加速站一律如此，理由见 <see cref="NewHttp"/>）。
    /// </summary>
    public static Manifest Fetch(string url, out string error, bool useProxy = true)
    {
        error = null;
        string text;
        try
        {
            if (IsLocal(url, out string path))
            {
                if (!File.Exists(path)) { error = $"清单文件不存在：{path}"; return null; }
                text = File.ReadAllText(path);
            }
            else
            {
                using var http = NewHttp(ManifestTimeout, useProxy);
                // **清单一定要"新鲜"的**：GitHub 的 release 附件走 CDN，刚发新版时
                // 会有一段时间仍然返回旧清单（2026-09-29 实测：附件 digest 已经换了，
                // 取回来还是旧的）。加一个每次都不同的查询串逼它回源——
                // 清单只有几百字节，不值得省这一次请求；zip 那边照旧吃缓存（好事）。
                string fresh = url + (url.Contains('?') ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks;
                text = http.GetStringAsync(fresh).GetAwaiter().GetResult();
            }
        }
        catch (Exception ex)
        {
            error = "取清单失败：" + Flatten(ex);
            return null;
        }

        var m = ParseManifest(text);
        if (m == null) { error = "清单格式不对（要 {\"version\":\"…\",\"url\":\"…\",\"sha256\":\"…\"}）"; return null; }
        if (m.Version.Length == 0) { error = "清单里没有 version"; return null; }
        return m;
    }

    private static bool IsLocal(string url, out string path)
    {
        path = null;
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            try { path = new Uri(url).LocalPath; return true; } catch { return false; }
        }
        if (url.Contains("://", StringComparison.Ordinal)) return false;   // http / https / 别的
        path = url;                                                       // 裸路径
        return true;
    }

    /// <summary>扁平 JSON 扫描：只认 `"键": "值"` 一层（和我们自己的清单格式对上）。</summary>
    internal static Manifest ParseManifest(string text)
    {
        if (text == null) return null;
        int open = text.IndexOf('{');
        int close = text.LastIndexOf('}');
        if (open < 0 || close <= open) return null;
        var body = text.Substring(open + 1, close - open - 1);

        var m = new Manifest();
        int i = 0;
        while (i < body.Length)
        {
            int q1 = body.IndexOf('"', i);
            if (q1 < 0) break;
            int q2 = body.IndexOf('"', q1 + 1);
            if (q2 < 0) break;
            string key = body.Substring(q1 + 1, q2 - q1 - 1);

            int colon = body.IndexOf(':', q2 + 1);
            if (colon < 0) break;
            int v1 = body.IndexOf('"', colon + 1);
            if (v1 < 0) break;
            int v2 = body.IndexOf('"', v1 + 1);
            if (v2 < 0) break;
            string value = body.Substring(v1 + 1, v2 - v1 - 1);

            switch (key.ToLowerInvariant())
            {
                case "version": m.Version = value.Trim(); break;
                case "url": m.Url = value.Trim(); break;
                case "sha256": m.Sha256 = value.Trim().ToLowerInvariant(); break;
                case "notes": m.Notes = value; break;
                case "minversion": m.MinVersion = value.Trim(); break;
                case "cn": m.Cn = value.Trim(); break;
            }
            i = v2 + 1;
        }
        return m;
    }

    // ---- 下载与校验 ----------------------------------------------------------

    /// <summary>
    /// 下载到 <paramref name="destFile"/> 并校验 sha256。**校验不过就删掉下载的文件**
    /// （绝不把一个来路不明的 zip 留在盘上）。<paramref name="progress"/> 可空。
    /// <paramref name="useProxy"/>：加速站一律 false（直连），GitHub 直链 / 用户自配源 true。
    ///
    /// 带"卡死哨兵"：连接上了却 <see cref="DownloadStall"/> 秒不吐字节的源会被掐掉
    /// （半死不活的镜像常见），调用方可以换下一条候选重试（见 Engine 的下载循环）。
    /// </summary>
    public static bool Download(string url, string destFile, string sha256,
                                Action<long, long> progress, out string error, bool useProxy = false)
    {
        error = null;
        try
        {
            var dir = Path.GetDirectoryName(destFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            if (IsLocal(url, out string path))
            {
                File.Copy(path, destFile, overwrite: true);
                progress?.Invoke(1, 1);
            }
            else
            {
                using var http = NewHttp(TimeSpan.FromMinutes(10), useProxy);
                using var resp = http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead)
                                     .GetAwaiter().GetResult();
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? -1;
                using var src = resp.Content.ReadAsStream();
                using var dst = File.Create(destFile);
                var buf = new byte[81920];
                long got = 0;

                var stall = new CancellationTokenSource();
                var watcher = new System.Threading.Thread(() =>
                {
                    long seen = 0;
                    var last = DateTime.UtcNow;
                    while (!stall.IsCancellationRequested)
                    {
                        System.Threading.Thread.Sleep(2000);
                        long now = System.Threading.Interlocked.Read(ref got);
                        if (now != seen) { seen = now; last = DateTime.UtcNow; }
                        else if (DateTime.UtcNow - last > DownloadStall)
                        {
                            try { stall.Cancel(); } catch { /* 有意忽略：读取失败走默认值（ADR-005 D5） */ }
                            return;
                        }
                    }
                })
                { IsBackground = true, Name = "InkTeach-Update-Stall" };
                watcher.Start();
                try
                {
                    int n;
                    while ((n = src.ReadAsync(buf, 0, buf.Length, stall.Token).GetAwaiter().GetResult()) > 0)
                    {
                        dst.Write(buf, 0, n);
                        long now = System.Threading.Interlocked.Add(ref got, n);
                        progress?.Invoke(now, total);
                    }
                }
                catch (OperationCanceledException) when (stall.IsCancellationRequested)
                {
                    error = $"下载卡住（{(int)DownloadStall.TotalSeconds} 秒没有数据）：{HostOf(url)}";
                    TryDelete(destFile);
                    return false;
                }
                finally { stall.Cancel(); }
            }
        }
        catch (Exception ex)
        {
            error = "下载失败：" + Flatten(ex);
            TryDelete(destFile);
            return false;
        }

        if (!VerifySha256(destFile, sha256, out error))
        {
            TryDelete(destFile);          // 校验不过的包绝不留下
            return false;
        }
        return true;
    }

    /// <summary>校验 sha256（大小写不敏感）。<paramref name="expect"/> 为空 = 拒绝（宁可不让自动更新）。</summary>
    public static bool VerifySha256(string file, string expect, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(expect))
        {
            error = "清单里没有 sha256——拒绝下载（宁可不让它自动装）";
            return false;
        }
        try
        {
            using var fs = File.OpenRead(file);
            var hash = SHA256.HashData(fs);
            string got = Convert.ToHexString(hash).ToLowerInvariant();
            if (!string.Equals(got, expect.Trim().ToLowerInvariant(), StringComparison.Ordinal))
            {
                error = $"sha256 对不上（期望 {expect[..Math.Min(12, expect.Length)]}…，实际 {got[..12]}…）";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = "算 sha256 失败：" + Flatten(ex);
            return false;
        }
    }

    private static void TryDelete(string f)
    {
        try { if (File.Exists(f)) File.Delete(f); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
    }

    private static string Flatten(Exception ex)
    {
        var e = ex;
        while (e.InnerException != null) e = e.InnerException;
        return e.Message;
    }

    // ---- 换壳 ----------------------------------------------------------------

    /// <summary>
    /// 换壳脚本的内容（固定；路径与 PID 由命令行参数传，避免引号地狱）。
    ///
    /// ⚠ **这份内容必须是纯 ASCII**（2026-09-29 踩过，代价是"更新装不上"）：
    /// Windows PowerShell 5.1 会把**没有 BOM 的 UTF-8 脚本按 ANSI 代码页读**，
    /// 中文字符的字节会把后面那个引号"吃掉"→ 整份脚本语法错误、一行都不执行。
    /// 写文件时另外补一个 BOM 做双保险（见 <see cref="WriteSwapScript"/>）。
    /// </summary>
    internal const string SwapScriptBody = """
        param(
          [Parameter(Mandatory=$true)][int]$AppPid,
          [Parameter(Mandatory=$true)][string]$AppDir,
          [Parameter(Mandatory=$true)][string]$Zip,
          [Parameter(Mandatory=$true)][string]$Exe
        )
        # ASCII-ONLY. Windows PowerShell 5.1 reads a BOM-less UTF-8 script using the
        # ANSI code page; a multi-byte char can swallow the next quote and the script
        # then fails to parse (measured 2026-09-29). Keep this file ASCII.
        $ErrorActionPreference = 'Continue'
        $log = Join-Path (Split-Path -Parent $PSCommandPath) 'swap.log'
        function Log($m) { try { Add-Content -LiteralPath $log -Value ("{0}  {1}" -f (Get-Date -Format 'HH:mm:ss'), $m) } catch { /* ignore log failure (ADR-005 D5) */ } }

        Log "waiting for pid $AppPid (dir=$AppDir)"
        $deadline = (Get-Date).AddSeconds(90)
        while ((Get-Date) -lt $deadline) {
            if (-not (Get-Process -Id $AppPid -ErrorAction SilentlyContinue)) { break }
            Start-Sleep -Milliseconds 300
        }
        if (Get-Process -Id $AppPid -ErrorAction SilentlyContinue) {
            Log "app still running after 90s; abort (no files touched)"
            exit 2
        }
        Start-Sleep -Milliseconds 800

        $parent = Split-Path -Parent $AppDir
        $leaf = Split-Path -Leaf $AppDir
        $baseLeaf = $leaf -replace '(\.old-\d{8}-\d{6})+$', ''

        # If this copy was launched from an .old-* backup, update the stable
        # sibling instead of touching the backup.
        if ($baseLeaf -ne $leaf) {
            $stable = Join-Path $parent $baseLeaf
            $stableExe = Join-Path $stable 'InkTeach.exe'
            if (Test-Path -LiteralPath $stableExe) {
                Log "running from backup; target stable dir $stable"
                $AppDir = $stable
                $Exe = $stableExe
                $leaf = $baseLeaf
            } else {
                Log "running from backup but stable dir is missing; abort"
                exit 3
            }
        }

        # Validate the package before touching the install dir. A zip without
        # InkTeach.exe at its root would otherwise leave a half-updated folder.
        $zipHasExe = $false
        try {
            Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction Stop
            $z = [System.IO.Compression.ZipFile]::OpenRead($Zip)
            try {
                foreach ($e in $z.Entries) {
                    if ($e.FullName -eq 'InkTeach.exe') { $zipHasExe = $true; break }
                }
            } finally { $z.Dispose() }
        } catch { Log ("zip check failed: " + $_.Exception.Message) }
        if (-not $zipHasExe) {
            Log "zip does not contain InkTeach.exe at root; abort"
            exit 4
        }

        $updDir = Split-Path -Parent $PSCommandPath
        $stage = Join-Path $updDir 'stage'
        $bak = Join-Path $updDir ('bak-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))

        function Remove-DirQuiet([string]$dir) {
            if (Test-Path -LiteralPath $dir) {
                try { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue } catch { <# // ignore #> }
            }
        }

        # Extract into a staging dir inside the update dir first. Any failure here
        # leaves the install dir completely untouched.
        Remove-DirQuiet $stage
        try {
            New-Item -ItemType Directory -Path $stage -Force -ErrorAction Stop | Out-Null
            Expand-Archive -LiteralPath $Zip -DestinationPath $stage -Force -ErrorAction Stop
        } catch {
            Log ("stage extract failed: " + $_.Exception.Message + " (no files touched)")
            Remove-DirQuiet $stage
            exit 1
        }
        $stageExe = Join-Path $stage 'InkTeach.exe'
        if (-not (Test-Path -LiteralPath $stageExe)) {
            Log "InkTeach.exe is missing in staged package; abort (no files touched)"
            Remove-DirQuiet $stage
            exit 1
        }

        # Replace InkTeach.exe first with retries (antivirus / OS can briefly lock it).
        $targetExe = Join-Path $AppDir 'InkTeach.exe'
        $exeExisted = Test-Path -LiteralPath $targetExe
        try { New-Item -ItemType Directory -Path $bak -Force -ErrorAction Stop | Out-Null } catch { Log ("create bak failed: " + $_.Exception.Message) }
        if ($exeExisted) {
            try { Copy-Item -LiteralPath $targetExe -Destination (Join-Path $bak 'InkTeach.exe') -Force -ErrorAction Stop }
            catch { Log ("backup exe failed: " + $_.Exception.Message) }
        }
        $exeCopied = $false
        for ($i = 0; $i -lt 40; $i++) {
            try { Copy-Item -LiteralPath $stageExe -Destination $targetExe -Force -ErrorAction Stop; $exeCopied = $true; break }
            catch { Start-Sleep -Milliseconds 500 }
        }
        if (-not $exeCopied) {
            Log "replace InkTeach.exe failed (file locked); giving up (no other files touched)"
            Remove-DirQuiet $stage
            exit 1
        }

        $replaced = New-Object System.Collections.ArrayList
        try {
            [void]$replaced.Add(@{ Rel = 'InkTeach.exe'; Existed = $exeExisted })

            # Top-level files (except InkTeach.exe, already replaced above).
            Get-ChildItem -LiteralPath $stage -File -ErrorAction Stop | ForEach-Object {
                if ($_.Name -ine 'InkTeach.exe') {
                    $dst = Join-Path $AppDir $_.Name
                    $existed = Test-Path -LiteralPath $dst
                    if ($existed) {
                        Copy-Item -LiteralPath $dst -Destination (Join-Path $bak $_.Name) -Force -ErrorAction Stop
                    }
                    Copy-Item -LiteralPath $_.FullName -Destination $dst -Force -ErrorAction Stop
                    [void]$replaced.Add(@{ Rel = $_.Name; Existed = $existed })
                }
            }

            # Top-level directories. Never delete AppDir\plugins wholesale: only
            # update plugin subdirs/files shipped by the new package, keeping extra
            # portable plugins untouched.
            Get-ChildItem -LiteralPath $stage -Directory -ErrorAction Stop | ForEach-Object {
                if ($_.Name -ieq 'plugins') {
                    $dstPlugins = Join-Path $AppDir 'plugins'
                    if (-not (Test-Path -LiteralPath $dstPlugins)) {
                        New-Item -ItemType Directory -Path $dstPlugins -Force -ErrorAction Stop | Out-Null
                    }
                    $bakPlugins = Join-Path $bak 'plugins'
                    Get-ChildItem -LiteralPath $_.FullName -Directory -ErrorAction Stop | ForEach-Object {
                        $rel = 'plugins\' + $_.Name
                        $dstSub = Join-Path $AppDir $rel
                        $existed = Test-Path -LiteralPath $dstSub
                        if ($existed) {
                            if (-not (Test-Path -LiteralPath $bakPlugins)) {
                                New-Item -ItemType Directory -Path $bakPlugins -Force -ErrorAction Stop | Out-Null
                            }
                            Copy-Item -LiteralPath $dstSub -Destination (Join-Path $bakPlugins $_.Name) -Recurse -Force -ErrorAction Stop
                            Remove-Item -LiteralPath $dstSub -Recurse -Force -ErrorAction Stop
                        }
                        Copy-Item -LiteralPath $_.FullName -Destination $dstSub -Recurse -Force -ErrorAction Stop
                        [void]$replaced.Add(@{ Rel = $rel; Existed = $existed })
                    }
                    Get-ChildItem -LiteralPath $_.FullName -File -ErrorAction Stop | ForEach-Object {
                        $rel = 'plugins\' + $_.Name
                        $dstFile = Join-Path $AppDir $rel
                        $existed = Test-Path -LiteralPath $dstFile
                        if ($existed) {
                            if (-not (Test-Path -LiteralPath $bakPlugins)) {
                                New-Item -ItemType Directory -Path $bakPlugins -Force -ErrorAction Stop | Out-Null
                            }
                            Copy-Item -LiteralPath $dstFile -Destination (Join-Path $bakPlugins $_.Name) -Force -ErrorAction Stop
                        }
                        Copy-Item -LiteralPath $_.FullName -Destination $dstFile -Force -ErrorAction Stop
                        [void]$replaced.Add(@{ Rel = $rel; Existed = $existed })
                    }
                } else {
                    $dstDir = Join-Path $AppDir $_.Name
                    $existed = Test-Path -LiteralPath $dstDir
                    if ($existed) {
                        Copy-Item -LiteralPath $dstDir -Destination (Join-Path $bak $_.Name) -Recurse -Force -ErrorAction Stop
                        Remove-Item -LiteralPath $dstDir -Recurse -Force -ErrorAction Stop
                    }
                    Copy-Item -LiteralPath $_.FullName -Destination $dstDir -Recurse -Force -ErrorAction Stop
                    [void]$replaced.Add(@{ Rel = $_.Name; Existed = $existed })
                }
            }

            if (-not (Test-Path -LiteralPath (Join-Path $AppDir 'InkTeach.exe'))) {
                throw "InkTeach.exe is missing after in-place replace"
            }
            Log "extracted $Zip (in-place)"
        } catch {
            Log ("in-place replace failed: " + $_.Exception.Message + " -- rolling back")
            for ($i = $replaced.Count - 1; $i -ge 0; $i--) {
                $r = $replaced[$i]
                try {
                    $dst = Join-Path $AppDir $r.Rel
                    $old = Join-Path $bak $r.Rel
                    if (Test-Path -LiteralPath $dst) {
                        Remove-Item -LiteralPath $dst -Recurse -Force -ErrorAction SilentlyContinue
                    }
                    if ($r.Existed -and (Test-Path -LiteralPath $old)) {
                        $parentDir = Split-Path -Parent $dst
                        if (-not (Test-Path -LiteralPath $parentDir)) {
                            New-Item -ItemType Directory -Path $parentDir -Force -ErrorAction SilentlyContinue | Out-Null
                        }
                        Copy-Item -LiteralPath $old -Destination $dst -Recurse -Force -ErrorAction Stop
                    }
                } catch { Log ("rollback item failed: " + $r.Rel + " : " + $_.Exception.Message) }
            }
            Remove-DirQuiet $stage
            exit 1
        }

        # Migrate legacy root pdfium.dll (pre-slim installs) into plugins\pdfium so
        # existing users keep PDF support seamlessly.
        $oldPdfium = Join-Path $AppDir 'pdfium.dll'
        $newPdfiumPlugin = Join-Path $AppDir 'plugins\pdfium\pdfium.dll'
        if ((Test-Path -LiteralPath $oldPdfium) -and -not (Test-Path -LiteralPath $newPdfiumPlugin)) {
            $dstPdfDir = Join-Path $AppDir 'plugins\pdfium'
            try {
                New-Item -ItemType Directory -Path $dstPdfDir -Force -ErrorAction Stop | Out-Null
                Copy-Item -LiteralPath $oldPdfium -Destination $newPdfiumPlugin -Force -ErrorAction Stop
                $oldLic = Join-Path $AppDir 'pdfium-licenses'
                if (Test-Path -LiteralPath $oldLic) {
                    Copy-Item -LiteralPath $oldLic -Destination (Join-Path $dstPdfDir 'pdfium-licenses') -Recurse -Force -ErrorAction SilentlyContinue
                }
                $pdfVer = "0.0.0"
                try {
                    $fv = (Get-Item -LiteralPath $oldPdfium).VersionInfo.FileVersion
                    if (-not [string]::IsNullOrWhiteSpace($fv)) { $pdfVer = $fv.Trim() }
                } catch { $pdfVer = "0.0.0" }
                # ASCII-only script: JSON \u escapes keep the Chinese display name
                # without putting non-ASCII bytes into this PowerShell file.
                $mfJson = '{"id":"pdfium","name":"PDF \u6279\u6ce8\u5f15\u64ce","version":"' + $pdfVer + '","pluginVersion":"1.0.0","kind":0,"entry":"pdfium.dll","capabilities":["pdf.render"]}'
                [System.IO.File]::WriteAllText((Join-Path $dstPdfDir 'plugin.json'), $mfJson, (New-Object System.Text.UTF8Encoding($false)))
                try { Remove-Item -LiteralPath $oldPdfium -Force -ErrorAction Stop } catch { Log ("remove legacy pdfium failed: " + $_.Exception.Message) }
                if (Test-Path -LiteralPath $oldLic) {
                    try { Remove-Item -LiteralPath $oldLic -Recurse -Force -ErrorAction Stop } catch { Log ("remove legacy pdfium-licenses failed: " + $_.Exception.Message) }
                }
                Log "migrated legacy pdfium.dll -> plugins\pdfium"
            } catch { Log ("migrate pdfium failed: " + $_.Exception.Message) }
        }

        # Tell the next startup that this launch came from an auto-update: the app shows
        # "updated to x.y.z" once and deletes the file. Written next to this script,
        # i.e. into the update dir (same place as swap.log).
        try {
            Set-Content -LiteralPath (Join-Path $updDir 'done.txt') -Value (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') -Encoding ASCII -ErrorAction Stop
            Log "wrote done.txt"
        } catch { Log ("done.txt failed: " + $_.Exception.Message) }

        # The downloaded update package (~33 MB) has served its purpose -- drop it so the
        # update dir does not grow by one copy per version. The log and done.txt stay.
        try { Remove-Item -LiteralPath $Zip -Force -ErrorAction Stop; Log "removed update zip" }
        catch { Log ("zip cleanup failed: " + $_.Exception.Message) }

        Remove-DirQuiet $stage
        Remove-DirQuiet $bak

        try { Start-Process -FilePath $Exe; Log "restarted $Exe" }
        catch { Log ("restart failed: " + $_.Exception.Message) }
        """;

    /// <summary>
    /// 把换壳脚本写到更新目录里，返回脚本路径。
    /// **UTF-8 带 BOM**（虽然内容是纯 ASCII，也把 BOM 写上——PowerShell 5.1 靠它认编码）。
    /// </summary>
    public static string WriteSwapScript(string updateDir)
    {
        Directory.CreateDirectory(updateDir);
        string path = Path.Combine(updateDir, "swap.ps1");
        File.WriteAllText(path, SwapScriptBody,
                          new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        return path;
    }

    /// <summary>
    /// 拉起换壳脚本（隐藏窗口，脚本自己等我们退出）。返回 false = 没拉起来，
    /// 调用方**不要退出**（留在原地继续跑，总比"更新没装成、软件也没了"强）。
    /// </summary>
    public static bool LaunchSwap(string script, string appDir, string zip, string exe, out string error)
    {
        error = null;
        try
        {
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(script),
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-WindowStyle");
            psi.ArgumentList.Add("Hidden");
            psi.ArgumentList.Add("-File");
            psi.ArgumentList.Add(script);
            psi.ArgumentList.Add("-AppPid");
            psi.ArgumentList.Add(Environment.ProcessId.ToString());
            psi.ArgumentList.Add("-AppDir");
            psi.ArgumentList.Add(appDir);
            psi.ArgumentList.Add("-Zip");
            psi.ArgumentList.Add(zip);
            psi.ArgumentList.Add("-Exe");
            psi.ArgumentList.Add(exe);
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            error = "拉换壳脚本失败：" + Flatten(ex);
            return false;
        }
    }
}

/// <summary>
/// 产品信息（给界面工程 `InkUi` 用——它拿不到 `UpdateFeed` 的 internal 身份）。
/// 版本号 = 程序集的 `&lt;Version&gt;`（唯一版本源，见 csproj）。界面「更多」面板显示（2026-10-08 用户提）。
/// </summary>
public static class ProductInfo
{
    /// <summary>版本号，例如 "8.11.1"。</summary>
    public static string Version => UpdateFeed.CurrentVersion;

    /// <summary>
    /// 反馈用的 QQ 群号（2026-11-03 用户给）。**只在这里写一份**：
    /// 「日志与反馈」页、更新提示、使用说明都读它，换群只改这一处。
    /// </summary>
    public const string FeedbackQQGroup = "1121678580";

    /// <summary>
    /// QQ 群的分享短链（2026-11-03 用户给，QQ「分享群链接」生成的标准格式）。
    /// 手机上点开可直接唤起 QQ 加群；课堂大屏上更适合复制发到手机 / 微信。
    /// </summary>
    public const string FeedbackQQUrl = "https://qm.qq.com/q/lTrNHTI2nQ";
}
