// [职责] 自动更新：版本比较、清单解析、下载/换壳。
// [测试] --updatetest

using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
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

        // 等所有并发探测都收齐（单条已受 ManifestTimeout=8s 封顶，总耗时不会超过 8s）：
        // 落后多版本时，快但滞后的 CDN 会率先返回中间版本；不能提前截断，否则慢一点的
        // 最新源还没答完就被放弃，导致用户被迫逐版本递增更新。
        while (pending.Count > 0)
        {
            Task<Probe> t = Task.WhenAny(pending).GetAwaiter().GetResult();
            pending.Remove(t);
            Probe p;
            try { p = t.GetAwaiter().GetResult(); }
            catch (Exception ex) { errs.Add("探测源异常：" + Flatten(ex)); continue; }

            if (p.Manifest == null) { errs.Add(p.Error); continue; }

            answered.Add(p);
        }

        // 取**所有应答里版本最高**的那份；只有"没有更高版本"才回退到最快的那份（已是最新）。
        Probe winner = PickWinner(answered, currentVersion);
        Probe chosen = winner ?? (answered.Count > 0 ? answered[0] : null);
        if (chosen == null)
        {
            error = errs.Count > 0 ? string.Join("；", errs) : "没有配置任何更新源";
            return null;
        }

        // 镜像缓存不同步时，最高版清单可能来自缺 stable* 的旧镜像；同版本的另一条源带了就补上。
        FillStableFromPeers(chosen, answered);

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

    /// <summary>构造清单探测 URL：加速站必须拼上 Prefix，否则会退化成直连上游。</summary>
    internal static string BuildProbeUrl((string Prefix, string Url, bool NoProxy) s)
        => string.IsNullOrEmpty(s.Prefix) ? s.Url : s.Prefix + s.Url;

    /// <summary>探测一条源；错误文案带上"直连/走系统代理"，日志一眼能看懂。</summary>
    private static Probe ProbeSource((string Prefix, string Url, bool NoProxy) s)
    {
        bool noProxy = s.NoProxy || s.Prefix.Length > 0;
        string probeUrl = BuildProbeUrl(s);
        var m = Fetch(probeUrl, out string e, useProxy: !noProxy);
        return new Probe
        {
            Source = s,
            Manifest = m,
            Error = $"{HostOf(probeUrl)}（{(noProxy ? "直连" : "走系统代理")}）：{e}",
        };
    }

    /// <summary>最高版清单缺 stable* 时，从同版本的另一条应答源补齐（镜像同步有滞后）。</summary>
    private static void FillStableFromPeers(Probe chosen, List<Probe> answered)
    {
        if (!string.IsNullOrWhiteSpace(chosen.Manifest.StableVersion)) return;
        foreach (var p in answered)
        {
            var q = p.Manifest;
            if (q == null || ReferenceEquals(p, chosen)) continue;
            if (CompareVersions(q.Version, chosen.Manifest.Version) != 0) continue;
            if (string.IsNullOrWhiteSpace(q.StableVersion)) continue;
            chosen.Manifest.StableVersion = q.StableVersion;
            chosen.Manifest.StableUrl = q.StableUrl;
            chosen.Manifest.StableCn = q.StableCn;
            chosen.Manifest.StableSha256 = q.StableSha256;
            chosen.Manifest.StableNotes = q.StableNotes;
            break;
        }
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
        if (!UpdateInstall.ValidVersion(ver)) throw new ArgumentException("更新版本格式非法", nameof(ver));
        return ver;
    }

    /// <summary>
    /// 某个版本的更新工作目录（下载的 zip、换壳脚本、swap.log、done.txt 都在这儿）。
    /// **换壳脚本自己算出来的目录必须和这里一致**（它用 <c>$PSCommandPath</c> 的父目录）。
    /// </summary>
    public static string UpdateDirFor(string ver) =>
        Path.Combine(
            UserDataPaths.LocalRoot, "update", SafeVer(ver));

    /// <summary>启动期只读检查旧备份，绝不自动搬运、覆盖或删除个人文件。</summary>
    public static UpdateSafety.RescueResult RescueUserFilesFromOldBackups(string appDir = null)
        => UpdateSafety.RescueUserFilesFromOldBackups(appDir);

    /// <summary>事故止损：历史备份可能包含用户个人文件，禁止自动删除。</summary>
    public static int CleanupOldBackups(string appDir = null) => 0;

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
        /// <summary>
        /// 稳定版指针（2026-12-21）：后台静默检查默认看的版本，即"落后一版"的上一版。
        /// 空 = 旧清单 / 自定义局域网清单，静默检查回退到最新字段。
        /// </summary>
        public string StableVersion = "";
        public string StableUrl = "";
        public string StableCn = "";
        public string StableSha256 = "";
        public string StableNotes = "";
    }

    /// <summary>
    /// 取本次检查要下载的目标：<paramref name="latest"/>=true 用最新字段；
    /// false 用稳定版指针（没有就回退最新字段，兼容旧清单 / 局域网自配清单）。
    /// </summary>
    internal static (string Version, string Url, string Cn, string Sha256, string Notes)
        ResolveTarget(Manifest m, bool latest)
    {
        if (latest || string.IsNullOrWhiteSpace(m.StableVersion))
            return (m.Version, m.Url, m.Cn, m.Sha256, m.Notes);
        return (m.StableVersion, m.StableUrl, m.StableCn, m.StableSha256, m.StableNotes);
    }

    /// <summary>
    /// 给稳定版目标拼下载候选（走和最新版同一批镜像/加速站：cn 直连排最前，GitHub 加速站随后，
    /// 最后是直链兜底）。最新版的候选由 <see cref="FetchBest"/> 按本次应答源顺手排好；
    /// 稳定版是上一版地址，不来自本次应答的 url，所以单独按同一套前缀表重写。
    /// </summary>
    internal static List<(string Url, bool UseProxy)> DownloadCandidatesFor(string url, string cn)
    {
        var list = new List<(string Url, bool UseProxy)>();
        if (string.IsNullOrWhiteSpace(url)) return list;
        if (!string.IsNullOrWhiteSpace(cn)) AddDownload(list, cn, useProxy: false);

        if (Url.Length > 0)
        {
            // 用户自配源（局域网共享 / 自定义网址）：沿用旧版规则——cn 直连，清单里的 url 走系统代理。
            AddDownload(list, url, useProxy: true);
            return list;
        }

        bool gh = url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)
               || url.StartsWith("http://github.com/", StringComparison.OrdinalIgnoreCase);
        foreach (var s in Sources)
        {
            if (s.Prefix.Length > 0)
                AddDownload(list, RewriteZipUrl(url, s.Prefix), useProxy: false);
        }
        AddDownload(list, url, useProxy: gh);
        return list;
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
                using var req = BuildManifestRequest(url);
                using var resp = http.SendAsync(req).GetAwaiter().GetResult();
                resp.EnsureSuccessStatusCode();
                text = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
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

    /// <summary>
    /// 构造带防缓存查询串与 no-cache 请求头的清单 GET 请求：
    /// 清单只有几百字节，必须尽量绕过代理/边缘缓存，确保各设备及时拿到最新版。
    /// </summary>
    internal static HttpRequestMessage BuildManifestRequest(string url)
    {
        string fresh = url + (url.Contains('?') ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks;
        var req = new HttpRequestMessage(HttpMethod.Get, fresh);
        req.Headers.CacheControl = new CacheControlHeaderValue
        {
            NoCache = true,
            NoStore = true,
            MaxAge = TimeSpan.Zero,
        };
        req.Headers.Pragma.ParseAdd("no-cache");
        return req;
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
                case "stableversion": m.StableVersion = value.Trim(); break;
                case "stableurl": m.StableUrl = value.Trim(); break;
                case "stablecn": m.StableCn = value.Trim(); break;
                case "stablesha256": m.StableSha256 = value.Trim().ToLowerInvariant(); break;
                case "stablenotes": m.StableNotes = value; break;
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
        bool created = false;
        try
        {
            UpdateInstall.EnsurePlainPath(destFile);
            var dir = Path.GetDirectoryName(destFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            if (IsLocal(url, out string path))
            {
                using var input = File.OpenRead(path);
                using var output = new FileStream(destFile, FileMode.CreateNew, FileAccess.Write);
                created = true;
                input.CopyTo(output);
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
                using var dst = new FileStream(destFile, FileMode.CreateNew, FileAccess.Write);
                created = true;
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
                    throw; // 退出 using 后由外层清理自己创建的半包
                }
                finally { stall.Cancel(); }
            }
        }
        catch (Exception ex)
        {
            error ??= "下载失败：" + Flatten(ex);
            if (created) TryDelete(destFile);
            return false;
        }

        if (!VerifySha256(destFile, sha256, out error))
        {
            if (created) TryDelete(destFile); // 仅清理自己本次创建的包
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
        try { UpdateInstall.EnsurePlainPath(f); if (File.Exists(f)) File.Delete(f); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
    }

    private static string Flatten(Exception ex)
    {
        var e = ex;
        while (e.InnerException != null) e = e.InnerException;
        return e.Message;
    }

    // ---- 换壳 ----------------------------------------------------------------

    /// <summary>安全文件级更新脚本。</summary>
    internal const string SwapScriptBody = UpdateInstall.Script;

    /// <summary>
    /// 把换壳脚本写到更新目录里，返回脚本路径。
    /// **UTF-8 带 BOM**（虽然内容是纯 ASCII，也把 BOM 写上——PowerShell 5.1 靠它认编码）。
    /// </summary>
    public static string WriteSwapScript(string updateDir)
    {
        UpdateInstall.EnsurePlainPath(updateDir);
        Directory.CreateDirectory(updateDir);
        string path = Path.Combine(updateDir, "swap.ps1");
        UpdateInstall.EnsurePlainPath(path);
        using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write),
                                            new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.Write(SwapScriptBody);
        return path;
    }

    /// <summary>
    /// 拉起换壳脚本（隐藏窗口，脚本自己等我们退出）。返回 false = 没拉起来，
    /// 调用方**不要退出**（留在原地继续跑，总比"更新没装成、软件也没了"强）。
    /// </summary>
    public static bool LaunchSwap(string script, string appDir, string zip, string exe,
                                  string sha256, string donePath, out string error)
    {
        error = null;
        try
        {
            if (!UpdateInstall.HasOwnership(exe)) throw new IOException("缺少安装文件清单，请手动更新一次");
            UpdateInstall.EnsurePlainPath(script);
            UpdateInstall.EnsurePlainPath(zip);
            UpdateInstall.EnsurePlainPath(donePath);
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false, CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(script),
            };
            foreach (string arg in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                "-WindowStyle", "Hidden", "-File", script, "-AppPid", Environment.ProcessId.ToString(),
                "-AppDir", appDir, "-Zip", zip, "-Exe", exe, "-ExpectedSha", sha256, "-DonePath", donePath })
                psi.ArgumentList.Add(arg);
            using var process = Process.Start(psi);
            if (process == null) throw new IOException("未启动更新进程");
            return true;
        }
        catch (Exception ex)
        {
            error = "启动更新失败：" + Flatten(ex);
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
