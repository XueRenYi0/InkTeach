// [职责] 启动参数解析：把 `string[] args` 变成一组**纯值结论**（mode / 开关 / 语言 / Profile / 路径覆盖）。
// [测试] --unittest（UnitTests.Args，覆盖 mode 判定、开关白名单、--lang/--profile 取值、--nosettings）

namespace InkEngine;

/// <summary>
/// **启动参数解析（纯函数，可单测）**。
///
/// 为什么单独抽出来：
///
/// 1. **它是启动路径上唯一"纯逻辑"的部分**，却一直埋在 `InkEngine.Run()` 的 848 行里，
///    零测试覆盖。而 `IsSwitchNotMode` 那条白名单曾经害我们查了好几轮
///    （2026-10-07：`InkTeach.exe --norawinput` 被当成自检 mode，程序偷偷进了半个
///    自检状态，用户完全看不出来）。
/// 2. `Run()` 里参数解析和初始化**是交织的**（`--nosettings` 影响 `LoadUiPrefs`、
///    `--lang` 影响 `Loc.Initialize`），整体搬移有行为风险。所以这里只抽**判断**，
///    不抽副作用——`Run()` 拿到结论后照原来的顺序执行。
///
/// 设计约束：
/// - **纯函数**：不读环境、不碰文件、不改全局状态。同样的 args 永远同样的结论。
/// - **不抛异常**：参数是用户输入，写错不能让程序崩。
/// </summary>
internal static class StartupArgs
{
    /// <summary>
    /// 判定 `args[0]` 到底算不算"自检 mode"。
    ///
    /// 规则：**不是开关**才当 mode。开关清单见 <see cref="IsSwitchNotMode"/>。
    /// 真敲错 mode 名（比如 `--inputtset`）仍按老规矩进自检模式——那正是自检模式存在的意义。
    /// </summary>
    /// <param name="args">完整命令行；null / 空数组都返回空串。</param>
    /// <returns>真正的 mode 名；不是 mode 时返回 <see cref="string.Empty"/>。</returns>
    public static string ResolveMode(string[] args)
    {
        if (args == null || args.Length == 0) return string.Empty;
        string a = args[0] ?? string.Empty;
        if (a.Length == 0) return string.Empty;
        return IsSwitchNotMode(a) ? string.Empty : a;
    }

    /// <summary>
    /// **不是 mode 的那些开关**（用户可能单独敲它们来对照手感）。
    ///
    /// 为什么要维护这份白名单而不是"以 `--` 开头就当开关"：
    /// 自检 mode 本身就是 `--` 开头（`--paneltest` / `--unittest`…），
    /// 两者无法靠前缀区分，只能**正向列举**。
    ///
    /// ⚠ 新增一个"用户可能单独敲的调试开关"时，**必须加进这里**，
    ///    否则它会悄悄把程序带进自检状态（换临时设置路径、关掉导出对话框）。
    /// </summary>
    public static bool IsSwitchNotMode(string a) => a switch
    {
        "--norawinput" or "--nopressure" or "--rawprobe" or "--notrend"
            or "--himetric" or "--nohimetric" or "--notouch" or "--syswet" or "--ownwet" or "--strokefile"
            or "--inktrail" or "--noinktrail" or "--trailonly" or "--trailcommit"
            or "--hud" or "--nohud" or "--fullpresent" or "--warp"
            or "--pdflowmem" or "--pdfhighmem"
            or "--recink" or "--recinkp" or "--reclive"
            or "--doc" or "--startup" or "--board" or "--doccam" or "--pptdebug" or "--pptcmd"
            or "--nosmooth" or "--printersafe"
            or "--mean2gauss" or "--mean2guniform" or "--mean2gsigma" or "--mean2gfast"
            or "--mean2glo" or "--mean2ghi" or "--mean2gtip"
            or "--predict2" or "--nopredict2" or "--syscursor" or "--nosyscursor"
            or "--profile" or "--data-dir" => true,
        _ => false,
    };

    /// <summary>
    /// 是否自检模式（`mode` 非空即算）。
    /// 抽成一个方法而不是就地判断，是为了让 `Run()` 里的意图更清楚、也方便单测。
    /// </summary>
    public static bool IsSelfCheck(string mode) => !string.IsNullOrEmpty(mode);

    /// <summary>
    /// 取 `--lang &lt;code&gt;` 的值（取**第一个**出现的）。
    ///
    /// 为什么不用 `args.Contains("--lang")` + IndexOf：那种写法在
    /// `--lang` 出现在最后一位（没有值）时会越界。
    /// </summary>
    /// <returns>没给、或给了但后面没值时返回 null。</returns>
    public static string GetLangArg(string[] args)
    {
        if (args == null) return null;
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "--lang", StringComparison.Ordinal))
                return args[i + 1];
        return null;
    }

    /// <summary>
    /// 取 `--profile &lt;id&gt;` 的值（取**第一个**出现的；首尾空白裁掉，空白视为未给）。
    /// 和 <see cref="GetLangArg"/> 同口径：最后一位没值时不越界。
    /// </summary>
    /// <returns>没给、给了空值、或后面没值时返回 null。</returns>
    public static string GetProfileArg(string[] args)
    {
        if (args == null) return null;
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "--profile", StringComparison.Ordinal))
            {
                string value = (args[i + 1] ?? "").Trim();
                // 后面紧跟另一个开关 = 忘了给值，别把 `--hud` 当成 Profile 名。
                return value.Length > 0 && !value.StartsWith("--", StringComparison.Ordinal) ? value : null;
            }
        return null;
    }

    /// <summary>
    /// 取 `--data-dir &lt;dir&gt;` 的值（取**第一个**出现的；首尾空白裁掉，空白视为未给）。
    /// 和 <see cref="GetProfileArg"/> 同口径：最后一位没值时不越界。
    /// </summary>
    /// <returns>没给、给了空值、或后面没值时返回 null。</returns>
    public static string GetDataDirArg(string[] args)
    {
        if (args == null) return null;
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], "--data-dir", StringComparison.Ordinal))
            {
                string value = (args[i + 1] ?? "").Trim();
                // 后面紧跟另一个开关 = 忘了给值，别把 `--hud` 当成数据目录。
                return value.Length > 0 && !value.StartsWith("--", StringComparison.Ordinal) ? value : null;
            }
        return null;
    }

    /// <summary>命令行里有没有某个开关（区分大小写，和原来的 `args.Contains` 一致）。</summary>
    public static bool HasFlag(string[] args, string flag)
    {
        if (args == null || string.IsNullOrEmpty(flag)) return false;
        for (int i = 0; i < args.Length; i++)
            if (string.Equals(args[i], flag, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>
    /// 启动完成后是否应默认处于「箭头（穿透）」态：
    ///   · 自检模式：保持原默认（不干扰现有自检）；
    ///   · 开机自启（--startup）：穿透 + 收起小球；
    ///   · 白板（--board）/ 视频展台（--doccam）/ 已打开文档（--doc）/ PPT 放映：直接可写/可用（不穿透）；
    ///   · 普通双击主图标启动：默认箭头（穿透）+ 主栏展开，避免锁住桌面导致点不开 PPT / 浏览器。
    /// </summary>
    internal static bool ShouldStartInPassThrough(
        bool selfCheckMode, bool startupMode, bool boardOn, bool docOpen, bool docCamActive, bool pptMode)
        => !selfCheckMode && (startupMode || (!boardOn && !docOpen && !docCamActive && !pptMode));

    /// <summary>
    /// 开机自启拉起的后台待命模式。
    /// `--startupcheck` 虽然名字像自检，但也要走一遍真实的待命装配。
    /// </summary>
    public static bool IsStartupPassive(string[] args)
        => HasFlag(args, "--startup") || HasFlag(args, "--startupcheck");

    /// <summary>
    /// 界面语言的**优先级链**结论（只表达优先级，不读文件也不读设置）：
    ///
    /// `--lang` 命令行 &gt; 用户设置 `ui.lang` &gt; 安装器写入的语言 &gt; 系统 UI 语言。
    ///
    /// 这里只负责"先问谁"；后三档的实际读取由调用方注入（自检模式下前两档要跳过）。
    /// </summary>
    /// <param name="langArg">命令行 --lang 的值（可能为 null）。</param>
    /// <param name="userPref">用户设置里的 ui.lang（可能为 null）。</param>
    /// <param name="installerLang">安装器写入的语言（可能为 null）。</param>
    /// <returns>第一个非空值；全空返回 null（交给 Loc 用系统语言）。</returns>
    public static string PickLang(string langArg, string userPref, string installerLang)
    {
        if (!string.IsNullOrWhiteSpace(langArg)) return langArg;
        if (!string.IsNullOrWhiteSpace(userPref)) return userPref;
        if (!string.IsNullOrWhiteSpace(installerLang)) return installerLang;
        return null;
    }
}
