// [职责] 启动参数解析的零窗口单测：mode 判定 / 开关白名单 / --lang / --startup / --nosettings。
// [测试] 自身即测试：InkTeach.exe --unittest StartupArgs

using InkEngine;

namespace InkTeach;

/// <summary>
/// **启动参数解析的单测**（2026-12-08 补）。
///
/// 为什么单独立一组：这部分逻辑以前埋在 `InkEngine.Run()` 的 848 行里、零覆盖，
/// 而它踩过真实的坑——2026-10-07 `InkTeach.exe --norawinput` 被当成自检 mode，
/// 程序偷偷换成临时设置路径、关掉导出对话框，用户完全看不出来。
///
/// 现在 `StartupArgs` 是纯函数，这里把每条规则钉死。
/// </summary>
internal static class UnitTestsArgs
{
    // ---- ResolveMode：`args[0]` 到底算不算自检 mode --------------------------

    [UnitTest]
    internal static void Args_ResolveMode_EmptyAndNull()
    {
        Check.Equal(string.Empty, StartupArgs.ResolveMode(null));
        Check.Equal(string.Empty, StartupArgs.ResolveMode(Array.Empty<string>()));
        // args[0] 是空串：不算 mode（否则会进自检）
        Check.Equal(string.Empty, StartupArgs.ResolveMode(new[] { "" }));
    }

    [UnitTest]
    internal static void Args_ResolveMode_RealModeIsRecognized()
    {
        // 真正的自检 mode 必须认出来（这是自检模式的存在意义）
        Check.Equal("--unittest", StartupArgs.ResolveMode(new[] { "--unittest" }));
        Check.Equal("--paneltest", StartupArgs.ResolveMode(new[] { "--paneltest" }));
        Check.Equal("--doccamprobe", StartupArgs.ResolveMode(new[] { "--doccamprobe" }));
        // 打错的 mode 名仍按老规矩进自检（不静默纠正用户）
        Check.Equal("--inputtset", StartupArgs.ResolveMode(new[] { "--inputtset" }));
    }

    [UnitTest]
    internal static void Args_ResolveMode_SwitchIsNotMode()
    {
        // 回归：这些单独敲时**必须走正常模式**，不许进自检
        string[] switches =
        {
            "--norawinput", "--nopressure", "--rawprobe", "--notrend",
            "--himetric", "--nohimetric", "--notouch", "--syswet", "--ownwet",
            "--hud", "--nohud", "--fullpresent", "--warp",
            "--recink", "--recinkp", "--reclive",
            "--doc", "--startup", "--board", "--doccam",
            "--nosmooth", "--printersafe",
            "--predict2", "--nopredict2", "--syscursor", "--nosyscursor",
            "--profile", "--data-dir",
        };
        foreach (string s in switches)
            Check.Equal(string.Empty, StartupArgs.ResolveMode(new[] { s }),
                $"开关 {s} 不该被当成自检 mode");
    }

    [UnitTest]
    internal static void Args_ResolveMode_SwitchWithTrailingArgs()
    {
        // 开关后面跟参数（`--doc a.pdf`）也仍然是正常模式
        Check.Equal(string.Empty, StartupArgs.ResolveMode(new[] { "--doc", "a.pdf" }));
        Check.Equal(string.Empty, StartupArgs.ResolveMode(new[] { "--startup", "--hud" }));
        Check.Equal(string.Empty, StartupArgs.ResolveMode(new[] { "--profile", "math" }));
    }

    [UnitTest]
    internal static void Args_DataDir_IsNotSelfCheckMode()
    {
        var a = new[] { "--data-dir", "C:\\tmp\\try" };
        Check.Equal(string.Empty, StartupArgs.ResolveMode(a), "--data-dir 不该被当成自检 mode");
        Check.Equal("C:\\tmp\\try", StartupArgs.GetDataDirArg(a));
        Check.Equal(null, StartupArgs.GetDataDirArg(new[] { "--data-dir" }));
        Check.Equal(null, StartupArgs.GetDataDirArg(new[] { "--data-dir", "--hud" }));
    }

    [UnitTest]
    internal static void Args_IsSwitchNotMode_IsExactMatchOnly()
    {
        // 白名单是**精确匹配**：带后缀 / 大小写不同都不算
        Check.True(!StartupArgs.IsSwitchNotMode("--hud2"), "--hud2 不在白名单");
        Check.True(!StartupArgs.IsSwitchNotMode("--HUD"), "大小写敏感");
        Check.True(!StartupArgs.IsSwitchNotMode("--hud "), "带空格不匹配");
        Check.True(!StartupArgs.IsSwitchNotMode(""), "空串不匹配");
        Check.True(!StartupArgs.IsSwitchNotMode(null), "null 不匹配");
    }

    [UnitTest]
    internal static void Args_IsSelfCheck_FollowsMode()
    {
        Check.True(StartupArgs.IsSelfCheck("--unittest"), "有 mode 就是自检");
        Check.True(!StartupArgs.IsSelfCheck(""), "空 mode 不是自检");
        Check.True(!StartupArgs.IsSelfCheck(null), "null 不是自检");
    }

    // ---- GetLangArg -------------------------------------------------------

    [UnitTest]
    internal static void Args_GetLangArg_BasicAndFirstWins()
    {
        Check.Equal("en", StartupArgs.GetLangArg(new[] { "--lang", "en" }));
        // 中文/带地区码原样返回
        Check.Equal("zh-CN", StartupArgs.GetLangArg(new[] { "--lang", "zh-CN" }));
        // 取第一个（和原实现一致）
        Check.Equal("en", StartupArgs.GetLangArg(new[] { "--lang", "en", "--lang", "ja" }));
        // 和其他参数混排
        Check.Equal("ko", StartupArgs.GetLangArg(new[] { "--hud", "--lang", "ko", "--doc" }));
    }

    [UnitTest]
    internal static void Args_GetLangArg_MissingValueIsSafe()
    {
        // 回归：原来用 IndexOf+1 的写法在最后一位会越界
        Check.Equal(null, StartupArgs.GetLangArg(new[] { "--lang" }));
        Check.Equal(null, StartupArgs.GetLangArg(new[] { "--hud", "--lang" }));
        Check.Equal(null, StartupArgs.GetLangArg(Array.Empty<string>()));
        Check.Equal(null, StartupArgs.GetLangArg(null));
    }

    // ---- GetProfileArg ----------------------------------------------------

    [UnitTest]
    internal static void Args_GetProfileArg_BasicAndFirstWins()
    {
        Check.Equal("math", StartupArgs.GetProfileArg(new[] { "--profile", "math" }));
        Check.Equal("chinese", StartupArgs.GetProfileArg(new[] { "--hud", "--profile", "chinese", "--doc" }));
        // 取第一个（和 GetLangArg 一致）
        Check.Equal("math", StartupArgs.GetProfileArg(new[] { "--profile", "math", "--profile", "chinese" }));
        // 首尾空白裁掉
        Check.Equal("math", StartupArgs.GetProfileArg(new[] { "--profile", "  math  " }));
        // 大小写敏感：--Profile 不认
        Check.Equal(null, StartupArgs.GetProfileArg(new[] { "--Profile", "math" }));
    }

    [UnitTest]
    internal static void Args_GetProfileArg_MissingOrBlankValueIsSafe()
    {
        Check.Equal(null, StartupArgs.GetProfileArg(new[] { "--profile" }));
        Check.Equal(null, StartupArgs.GetProfileArg(new[] { "--hud", "--profile" }));
        Check.Equal(null, StartupArgs.GetProfileArg(new[] { "--profile", "   " }));
        Check.Equal(null, StartupArgs.GetProfileArg(new[] { "--profile", "" }));
        Check.Equal(null, StartupArgs.GetProfileArg(new[] { "--profile", "--hud" }));
        Check.Equal(null, StartupArgs.GetProfileArg(Array.Empty<string>()));
        Check.Equal(null, StartupArgs.GetProfileArg(null));
    }

    // ---- HasFlag ----------------------------------------------------------

    [UnitTest]
    internal static void Args_HasFlag_ExactMatch()
    {
        string[] a = { "--hud", "--lang", "en" };
        Check.True(StartupArgs.HasFlag(a, "--hud"), "命中");
        Check.True(StartupArgs.HasFlag(a, "--lang"), "命中带值开关");
        Check.True(!StartupArgs.HasFlag(a, "hud"), "缺前缀不算");
        Check.True(!StartupArgs.HasFlag(a, "--HUD"), "大小写敏感");
        Check.True(!StartupArgs.HasFlag(a, "--hud2"), "带后缀不算");
        Check.True(!StartupArgs.HasFlag(null, "--hud"), "null 数组");
        Check.True(!StartupArgs.HasFlag(a, ""), "空 flag");
    }

    // ---- IsStartupPassive -------------------------------------------------

    [UnitTest]
    internal static void Args_StartupPassive_BothSpellings()
    {
        Check.True(StartupArgs.IsStartupPassive(new[] { "--startup" }), "--startup");
        // `--startupcheck` 名字像自检，但也要走真实待命装配
        Check.True(StartupArgs.IsStartupPassive(new[] { "--startupcheck" }), "--startupcheck");
        Check.True(StartupArgs.IsStartupPassive(new[] { "--hud", "--startup" }), "混排");
        Check.True(!StartupArgs.IsStartupPassive(new[] { "--hud" }), "无关参数");
        Check.True(!StartupArgs.IsStartupPassive(Array.Empty<string>()), "空");
        Check.True(!StartupArgs.IsStartupPassive(null), "null");
    }

    // ---- PickLang：优先级链 ------------------------------------------------

    [UnitTest]
    internal static void Args_PickLang_PriorityOrder()
    {
        // 命令行 > 用户设置 > 安装器
        Check.Equal("en", StartupArgs.PickLang("en", "ja", "ko"));
        Check.Equal("ja", StartupArgs.PickLang(null, "ja", "ko"));
        Check.Equal("ko", StartupArgs.PickLang(null, null, "ko"));
        // 全空 = 交给 Loc 用系统语言
        Check.Equal(null, StartupArgs.PickLang(null, null, null));
    }

    [UnitTest]
    internal static void Args_PickLang_BlankIsTreatedAsAbsent()
    {
        // 空串 / 空白不算"给了值"，否则会用一个无效语言码去初始化
        Check.Equal("ja", StartupArgs.PickLang("", "ja", "ko"));
        Check.Equal("ko", StartupArgs.PickLang("   ", null, "ko"));
        Check.Equal(null, StartupArgs.PickLang("", "  ", ""));
    }

    // ---- ShouldStartInPassThrough：双击主图标 / 各入口启动态 -----------------

    [UnitTest]
    internal static void Args_ShouldStartInPassThrough_ByEntryScenario()
    {
        // 普通双击主图标交互启动 → 箭头穿透
        Check.True(StartupArgs.ShouldStartInPassThrough(false, false, false, false, false, false),
            "普通双击应默认箭头穿透");
        // 开机自启 --startup → 穿透
        Check.True(StartupArgs.ShouldStartInPassThrough(false, true, false, false, false, false),
            "开机自启应穿透");
        // 白板入口 → 直接画笔
        Check.True(!StartupArgs.ShouldStartInPassThrough(false, false, true, false, false, false),
            "白板入口不穿透");
        // 视频展台入口 → 不穿透
        Check.True(!StartupArgs.ShouldStartInPassThrough(false, false, false, false, true, false),
            "视频展台入口不穿透");
        // PDF 文档入口 → 直接画笔
        Check.True(!StartupArgs.ShouldStartInPassThrough(false, false, false, true, false, false),
            "文档入口不穿透");
        // PPT 放映入口 → 不穿透
        Check.True(!StartupArgs.ShouldStartInPassThrough(false, false, false, false, false, true),
            "PPT 入口不穿透");
        // 自检模式 → 保持原默认
        Check.True(!StartupArgs.ShouldStartInPassThrough(true, false, false, false, false, false),
            "自检模式不穿透");
    }

    // ---- --doccam / 单实例动作交接 / 桌面快捷方式 ---------------------------

    [UnitTest]
    internal static void Args_DocCamSwitchAndActionHandoff()
    {
        Check.Equal(string.Empty, StartupArgs.ResolveMode(new[] { "--doccam" }),
            "--doccam 不该被当成自检 mode");
        Check.True(StartupArgs.IsSwitchNotMode("--doccam"), "--doccam 在开关白名单");
        Check.True(StartupArgs.HasFlag(new[] { "--hud", "--doccam" }, "--doccam"), "混排也认");

        Check.True(ProfileHandoff.TryDecodeAction(ProfileHandoff.ActionMagic, "board", out string a1));
        Check.Equal("board", a1);
        Check.True(ProfileHandoff.TryDecodeAction(ProfileHandoff.ActionMagic, "  DOCCAM  ", out string a2));
        Check.Equal("doccam", a2, "负载裁空白并转小写");
        Check.True(!ProfileHandoff.TryDecodeAction(ProfileHandoff.ActionMagic, "bogus", out _),
            "非法动作不接");
        Check.True(!ProfileHandoff.TryDecodeAction(ProfileHandoff.ActionMagic, "   ", out _),
            "空白不接");
        Check.True(!ProfileHandoff.TryDecodeAction(ProfileHandoff.ActionMagic, null, out _),
            "null 不接");
        Check.True(!ProfileHandoff.TryDecodeAction(ProfileHandoff.FileMagic, "board", out _),
            "magic 不匹配不接");
        Check.True(!ProfileHandoff.TryDecodeAction(ProfileHandoff.ProfileMagic, "doccam", out _),
            "Profile magic 不接动作");
    }

    [UnitTest]
    internal static void Args_DesktopShortcuts_ShellShortcut_RoundTrip()
    {
        string exe = Environment.ProcessPath;
        Check.True(!string.IsNullOrEmpty(exe) && File.Exists(exe), "当前进程 exe 必须存在");
        string desktop = TempRoot.Combine("inkteach-shortcut-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(desktop);
        try
        {
            Check.True(!DesktopShortcuts.AreAllPresent(desktop), "空目录初始应为 false");
            Check.True(DesktopShortcuts.CreateAll(exe, out string err, desktop),
                "CreateAll 失败：" + err);
            Check.True(DesktopShortcuts.AreAllPresent(desktop), "3 个 .lnk 应全部存在且非空");
            foreach (string name in new[]
                     {
                         DesktopShortcuts.MainShortcutName,
                         DesktopShortcuts.BoardShortcutName,
                         DesktopShortcuts.DocCamShortcutName,
                     })
            {
                string p = Path.Combine(desktop, name);
                Check.True(File.Exists(p) && new FileInfo(p).Length > 0, "缺少或为空：" + name);
            }
            Check.True(DesktopShortcuts.RemoveAll(out string err2, desktop),
                "RemoveAll 失败：" + err2);
            Check.True(!DesktopShortcuts.AreAllPresent(desktop), "移除后应为 false");
        }
        finally
        {
            try { if (Directory.Exists(desktop)) Directory.Delete(desktop, true); }
            catch { /* 清理失败不影响判据 */ }
        }
    }
}
