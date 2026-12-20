// [职责] 非系统盘数据目录探针 --datapathprobe：真进程里走 UserDataPaths.Configure 的自动选择，写设置 / PPT 批注 / 板书历史，第二次启动读回。
// [测试] --datapathprobe（exe 放在非系统盘的临时目录里连跑两次：第一次写、第二次读回）
using System;
using System.Collections.Generic;
using System.IO;
using InkEngine;

namespace InkTeach;

/// <summary>
/// 学校还原卡场景（C 盘重启还原、D 盘保留）：程序装在非系统盘时，设置 / Profile / 批注要
/// 落在程序旁边的 <c>InkTeach-data</c>，重启后还在，且不碰系统盘上的旧配置。
///
/// 为什么不是单测：<c>UserDataPaths.Configure</c> 按 <c>AppContext.BaseDirectory</c>
/// （exe 真实所在盘）决定根目录，进程里改不了，所以只能把整个输出目录拷到非系统盘、
/// 再起一个真进程。exe 在系统盘时自动便携目录按设计不生效——那几项报 SKIP，
/// 只验证显式 <c>--data-dir</c>。
///
/// 用法（同一个输出目录连跑两次）：
///   必须使用全新测试输出目录，已有实际 InkTeach-data 的安装目录会拒绝自动探针。
///   InkTeach.exe --datapathprobe      第一次：选目录 + 写入
///   InkTeach.exe --datapathprobe      第二次：读回第一次写的内容
///
/// 隔离：走 <c>Program.Main</c> 的早退分支（同 <c>--profiletest</c>）——不建窗口、不装日志、
/// 不抢单实例、不碰注册表。引擎启动段整段不执行，所以"开机自启把路径修成当前程序"那段
/// 也不会跑。**别为了测数据目录直接以正式模式从别的目录启动**：那会把本机的开机自启项
/// 改指到测试程序（<c>AutoStart.EnsureCurrentPath</c>）。
///
/// 不复制、不读系统盘的真实旧配置：探针在调用 <c>Configure</c> 之前先把迁移标记
/// <c>.configuration-migrated-v1</c> 写进目标目录，<c>CopyInitialConfiguration</c> 于是直接
/// 返回（标记本来是它复制完才写的）。"首次迁移把旧 settings.json / Profile 补过来"由
/// <c>--unittest UserDataPaths</c> 拿临时目录验证，这里不重复。
/// </summary>
internal static class DataPathProbe
{
    private const string TokenKey = "datapath.probe.token";
    private const string PptKey = "数据目录探针";
    private const int PageKey = 4321;
    private const int PagePosition = 9;
    private const string MarkerFile = ".configuration-migrated-v1";
    private const string ProbeOwnerFile = ".datapath-probe-owned-v1";
    private const string ProbeOwnerValue = "InkTeach DataPathProbe v1";

    public static int Run(string[] args)
    {
        int passed = 0, failed = 0, skipped = 0;
        void Ok(bool cond, string name, string detail = "")
        {
            if (cond) { passed++; Console.WriteLine("PASS " + name + (detail.Length > 0 ? "  " + detail : "")); }
            else { failed++; Console.WriteLine("FAIL " + name + (detail.Length > 0 ? "  " + detail : "")); }
        }
        void Skip(string name, string why)
        {
            skipped++;
            Console.WriteLine("SKIP " + name + "  " + why);
        }

        string programDir = AppContext.BaseDirectory;
        string programRoot = Path.GetPathRoot(programDir) ?? "";
        string systemRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "";
        string expected = Path.Combine(programDir, UserDataPaths.PortableDirectoryName);
        bool nonSystem = UserDataPaths.ShouldUsePortableDirectory(programRoot, systemRoot);
        Console.WriteLine($"程序目录：{programDir}");
        Console.WriteLine($"系统盘：{systemRoot}  程序所在盘：{programRoot}");

        // 系统盘旧配置只取元数据（长度 + 最后写入时间）当指纹：探针跑完必须一字不变
        string legacyDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "InkTeach");
        string legacySettings = Path.Combine(legacyDir, "settings.json");
        string legacyPptDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InkTeach", "Ppt", PptKey);
        string legacyBefore = Fingerprint(legacySettings);
        bool legacyPptHadProbe = Directory.Exists(legacyPptDir);

        // 临时根目录先取好：它的兜底分支要看 UserDataPaths.LocalRoot，别在切换根之后才取
        string explicitRoot = Path.Combine(
            SelfTestTemp.Root, "inkteach-datapathprobe-" + Guid.NewGuid().ToString("N"));

        // ---- ① 显式 --data-dir：指哪就用哪（exe 在系统盘时也能跑）----
        string notice;
        try { notice = UserDataPaths.Configure(explicitRoot, allowAutomatic: true); }
        catch (Exception ex) { notice = "Configure 抛异常：" + ex.Message; }
        string explicitFull = Path.GetFullPath(explicitRoot);
        bool explicitOk = notice == null
            && Same(UserDataPaths.RoamingRoot, explicitFull) && Same(UserDataPaths.LocalRoot, explicitFull);
        Ok(explicitOk, "显式目录：--data-dir 指哪就用哪（漫游 / 本地同一个根）",
           $"{UserDataPaths.RoamingRoot}  {notice}".TrimEnd());
        if (explicitOk)
        {
            string writeError = WriteEverything(new Dictionary<string, string>(), "explicit-token-0001", explicitFull);
            Ok(writeError.Length == 0, "显式目录：设置 / PPT 批注 / 板书历史写进去又读回", writeError);
            string settingsBefore = Fingerprint(InkSettings.FilePath);
            Ok(!TryPrepareProbeDirectory(explicitFull, out _) && Fingerprint(InkSettings.FilePath) == settingsBefore,
                "自动探针拒绝没有所有权标记的已有数据目录");
        }
        SelfTestTemp.TryDelete(explicitFull);

        // ---- ② 自动选择：exe 在非系统盘 → 程序旁边的 InkTeach-data ----
        if (!nonSystem)
        {
            Skip("自动选择", $"exe 在系统盘 {systemRoot}，按设计沿用 %APPDATA% / %LOCALAPPDATA%；"
                 + "把输出目录拷到非系统盘再跑");
            return Summary(passed, failed, skipped, "系统盘，只验了显式目录");
        }

        if (!TryPrepareProbeDirectory(expected, out string probeError))
        {
            Ok(false, "安全检查：拒绝使用已有的真实数据目录，请复制 exe 到全新测试目录", probeError);
            return Summary(passed, failed, skipped, "中止");
        }
        notice = UserDataPaths.Configure(null, allowAutomatic: true);
        bool rootOk = notice == null && UserDataPaths.HasCustomRoot
            && Same(UserDataPaths.RoamingRoot, expected) && Same(UserDataPaths.LocalRoot, expected);
        Ok(rootOk, "自动选择：非系统盘 → 数据根是程序旁的 InkTeach-data",
           $"{UserDataPaths.RoamingRoot} / {UserDataPaths.LocalRoot}  {notice}".TrimEnd());
        // 保险丝：根不是预期的那个目录就到此为止，后面一个字节都不写（免得写进真实配置）
        if (!rootOk)
        {
            Ok(false, "保险丝：数据根不是预期的 InkTeach-data，停止写入", UserDataPaths.LocalRoot);
            return Summary(passed, failed, skipped, "中止");
        }
        Ok(!Same(Path.GetPathRoot(UserDataPaths.LocalRoot) ?? "", systemRoot),
           "自动选择：数据根不在系统盘", Path.GetPathRoot(UserDataPaths.LocalRoot) ?? "");

        var prefs = new Dictionary<string, string>();
        InkSettings.LoadUiPrefs(prefs);
        bool second = prefs.TryGetValue(TokenKey, out string previous) && previous.Length >= 16;
        Console.WriteLine($"本次是：{(second ? "第二次启动（读回）" : "第一次启动（写入）")}  "
                          + $"数据目录 {UserDataPaths.LocalRoot}");
        if (second) VerifyEverything(previous, expected, Ok);
        else
        {
            string writeError = WriteEverything(prefs, Guid.NewGuid().ToString("N"), expected);
            Ok(writeError.Length == 0, "第一次启动：设置 / PPT 批注 / 板书历史写进数据目录", writeError);
        }

        // ---- 系统盘上的旧配置一个字节都不能动 ----
        Ok(Fingerprint(legacySettings) == legacyBefore, "旧配置：系统盘 settings.json 没被改写", legacyBefore);
        Ok(!Directory.Exists(legacyPptDir) || legacyPptHadProbe, "旧配置：没往系统盘的 PPT 批注目录写", legacyPptDir);
        string legacyLanguage = Path.Combine(legacyDir, "install-language.txt");
        if (File.Exists(legacyLanguage))
            Ok(!File.Exists(Path.Combine(expected, "install-language.txt")),
               "旧配置：没把系统盘的 install-language.txt 拷进数据目录", "探针预先落了迁移标记");
        return Summary(passed, failed, skipped, second ? "第二次启动" : "第一次启动");
    }

    /// <summary>写一份设置（带标记）+ 一页 PPT 批注 + 一份板书历史，当场读回；失败返回原因。</summary>
    private static string WriteEverything(Dictionary<string, string> prefs, string token, string root)
    {
        prefs[TokenKey] = token;
        if (!InkSettings.TrySave(new KeyMap(), prefs, null, out string saveError))
            return "settings.json 写失败：" + saveError;
        if (!Same(InkSettings.FilePath, Path.Combine(root, "settings.json")))
            return "settings.json 没落在数据目录：" + InkSettings.FilePath;
        var readBack = new Dictionary<string, string>();
        InkSettings.LoadUiPrefs(readBack);
        if (!readBack.TryGetValue(TokenKey, out string seen) || seen != token)
            return "settings.json 写后没读回：" + InkSettings.FilePath;

        PptStore.SavePage(PptKey, PageKey, new byte[] { 0x11, 0x22, 0x33, 0x44 });
        PptStore.SavePosition(PptKey, PagePosition);
        string board = BoardHistory.Save(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
        BoardHistory.CloseSession();
        bool ok = Under(PptStore.Root, root) && Under(BoardHistory.Dir, root)
            && PptStore.ListPageKeys(PptKey).Contains(PageKey)
            && board != null && Under(board, root) && File.Exists(board);
        return ok ? "" : $"写入后没读回：PPT={PptStore.Root}  板书={board ?? "没写出来"}";
    }

    /// <summary>读回上一个进程写下的设置 / 批注 / 板书历史。</summary>
    private static void VerifyEverything(string expectedToken, string root, Action<bool, string, string> ok)
    {
        var prefs = new Dictionary<string, string>();
        var warnings = InkSettings.LoadUiPrefs(prefs);
        ok(prefs.TryGetValue(TokenKey, out string token) && token == expectedToken && warnings.Count == 0,
           "第二次启动：设置里的标记和上一次写的一样",
           $"token={(token ?? "无").Substring(0, Math.Min(8, (token ?? "").Length))}…  警告 {warnings.Count}");

        byte[] page = PptStore.LoadPage(PptKey, PageKey);
        ok(page is { Length: 4 } && page[0] == 0x11 && page[3] == 0x44
           && PptStore.LoadPosition(PptKey) == PagePosition && Under(PptStore.Root, root),
           "第二次启动：PPT 批注那一页和放映位置读回", PptStore.Root);

        var recent = BoardHistory.ListRecent(5);
        ok(recent.Exists(b => b.Bytes == 8 && Under(b.Path, root)),
           "第二次启动：板书历史那一份读回",
           recent.Count > 0 ? recent[0].Path : BoardHistory.Dir);
    }

    /// <summary>先把迁移标记放进数据目录（已有一份 = 第二次启动，正常）。</summary>
    private static bool TryPrepareProbeDirectory(string dataRoot, out string error)
    {
        error = "";
        try
        {
            UpdateInstall.EnsurePlainPath(dataRoot);
            string owner = Path.Combine(dataRoot, ProbeOwnerFile);
            string migration = Path.Combine(dataRoot, MarkerFile);
            UpdateInstall.EnsurePlainPath(owner);
            UpdateInstall.EnsurePlainPath(migration);
            if (File.Exists(owner))
            {
                if (File.ReadAllText(owner) != ProbeOwnerValue)
                    throw new IOException("探针所有权标记无效");
            }
            else
            {
                if (Directory.Exists(dataRoot) && Directory.EnumerateFileSystemEntries(dataRoot).Any())
                    throw new IOException("目录已经有数据且没有探针所有权标记");
                Directory.CreateDirectory(dataRoot);
                using var stream = new FileStream(owner, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                using var writer = new StreamWriter(stream);
                writer.Write(ProbeOwnerValue);
            }
            if (!File.Exists(migration))
                using (new FileStream(migration, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    /// <summary>文件的指纹：不存在 = "missing"；否则长度 + 最后写入时间。只读元数据。</summary>
    private static string Fingerprint(string path)
    {
        var info = new FileInfo(path);
        return !info.Exists ? "missing" : $"{info.Length}|{info.LastWriteTimeUtc.Ticks}";
    }

    private static bool Same(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'),
            Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary><paramref name="path"/> 是否在目录 <paramref name="dir"/> 之下（不含相等）。</summary>
    private static bool Under(string path, string dir)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(dir)) return false;
        string full = Path.GetFullPath(path), root = Path.GetFullPath(dir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    private static int Summary(int passed, int failed, int skipped, string phase)
    {
        Console.WriteLine($"datapathprobe[{phase}]: {passed} 通过 / {failed} 失败 / {skipped} 跳过");
        if (failed == 0) Console.WriteLine($"PASS: datapathprobe {passed}/{passed + failed}（跳过 {skipped}）");
        else Console.WriteLine($"FAIL: datapathprobe {failed} 项不对（{passed} 项通过）");
        return failed == 0 ? 0 : 1;
    }
}
