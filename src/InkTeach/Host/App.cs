// [职责] 宿主启动、参数分发、模式路由、用法帮助。
// [测试] --startupcheck

using System.Buffers;
using System.Diagnostics;
using System.Numerics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkTeach;

/// <summary>
/// 开发期宿主：持有引擎，外加一整套自动化测试/基准工具。
/// 继承只是为了让这些工具直接读引擎内部状态（产品代码请用组合：new InkEngine()）。
/// </summary>
internal sealed partial class App : InkEngine.InkEngine
{
#if INCLUDE_SELFTESTS
    private IntPtr _clickTargetHwnd;
    private string _clickLogFile;
    private bool _panelShowMore;
    private bool _panelShowMini;
    private bool _panelShowBand;
    private bool _selfCheckMode;
#endif

    /// <summary>
    /// `--doc <文件>`：启动后打开这份文档（图片 / PDF）。null = 没给。
    /// 解析在 <see cref="PrepareHostStartup"/>；真正的"打开"在窗口建好之后的正常启动分支里做
    /// （S4/S6 接线——现在先只记住并校验）。
    /// </summary>
    private string _startupDocPath;

#if INCLUDE_SELFTESTS
    /// <summary>密集模式：所有笔画写在一小块区域里（量"同一页很多墨迹"）。</summary>
    private bool DenseWrite;
#endif

    // =====================================================================
    //  Host hooks: everything here is a development tool, not engine code.
    //  引擎的 Run() 不再认识测试模式；模式分发全部落在这一层。
    // =====================================================================

    /// <summary>
    /// 建窗口之前就要处理掉的两件事：截图工具、作为"下层窗口"的点击目标。
    /// 二者都不需要覆盖层，所以必须在 CreateOverlays 之前拦下来。
    /// </summary>
    protected override bool PrepareHostStartup(string mode, string[] args, out int exitCode)
    {
        exitCode = 0;

        // 参数对照用：--tilesize 256|512 直接换内容层的分块边长（见 CanvasTiles.cs）。
        for (int i = 0; i + 1 < args.Length; i++)
            if (args[i] == "--tilesize" && int.TryParse(args[i + 1], out var ts) && ts >= 64)
                CanvasTileCache.TileSize = ts;

        // **识别诊断日志**（见 `Engine.InkLogEnabled`）：`--reclog` 或环境变量
        // `INKTEACH_RECLOG=1`。放在 `PrepareHostStartup` 里，所有模式（含各种自检）都吃得到。
        if (args.Contains("--reclog") || Environment.GetEnvironmentVariable("INKTEACH_RECLOG") == "1")
            InkLogEnabled = true;

        // **录墨迹**（`--recink <文件>`）：见 `InkRecordPath`。用户 2026-09-26 提的做法 ——
        // "我手画多少条双曲线给你，你根据这些来定制判据"：**真手画的样本**比任何合成语料都值钱。
        for (int i = 0; i + 1 < args.Length; i++)
            if (args[i] == "--recink")
            {
                InkRecordPath = System.IO.Path.GetFullPath(args[i + 1]);
                Console.WriteLine($"[录墨迹] 每一笔都会追加写进：{InkRecordPath}");
                if (args.Contains("--recinkp"))
                {
                    InkRecordWithPressure = true;
                    Console.WriteLine("           （--recinkp：多录 压力/来源/当时平板坐标）");
                }
            }

        // **输入黑匣子**（`--reclive <文件>`）：逐条记录喂进引擎的输入（起笔/采样/收笔 + 引擎时标）。
        // 配合 `--replayinput` 离线 1:1 复现——"偶尔跳一下"这类说不清的问题靠它留证据。
        for (int i = 0; i + 1 < args.Length; i++)
            if (args[i] == "--reclive")
            {
                var bb = System.IO.Path.GetFullPath(args[i + 1]);
                // ⚠ 表头在**参数解析前**生成，别读引擎的静态值（那时还是默认）——按 args 自己算：
                bool pred = args.Contains("--predict2") && !args.Contains("--nopredict2");   // 默认关（2026-10-16 起）
                InputBlackBox.Open(bb,
                    $"version {UpdateFeed.CurrentVersion} pred {(pred ? 1 : 0)}");
                Console.WriteLine($"[黑匣子] 输入日志：{bb}");
            }

        // **打开文档**（`--doc <文件>`）：图片 / PDF。实测与开发期直达用。
        // 只是"记住路径"：真正打开在窗口建好之后（文档模式要有覆盖层才能画页）。
        // 文件不存在 → 只提示、当没给（绝不因此影响启动——规矩三：失败当没有）。
        for (int i = 0; i + 1 < args.Length; i++)
            if (args[i] == "--doc")
            {
                var p = System.IO.Path.GetFullPath(args[i + 1]);
                if (System.IO.File.Exists(p))
                {
                    _startupDocPath = p;
                    Console.WriteLine($"[文档] 启动后打开：{p}");
                }
                else
                {
                    Console.WriteLine($"[文档] 找不到文件，已忽略：{p}");
                }
            }

#if INCLUDE_SELFTESTS
        // A separate process that just sits there waiting to be clicked. The
        // pass-through test uses it as the window *underneath* the overlay, so
        // the test observes real cross-process mouse routing.
        if (mode == "--clicktarget")
        {
            RunClickTarget(args.Length > 1 ? args[1] : "clicktarget.txt");
            return true;
        }

        // Capture-only mode: grab the desktop without creating any overlay.
        if (mode == "--screenshot")
        {
            string path = args.Length > 1 ? args[1] : "screen.bmp";
            int sx = Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN);
            int sy = Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN);
            int sw = Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN);
            int sh = Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN);

            // --screenshot <path> <x> <y> <w> <h>：只截一小块（1:1 像素），
            // 用来精确定位别的程序界面上的按钮位置。
            if (args.Length >= 6 &&
                int.TryParse(args[2], out int rx) && int.TryParse(args[3], out int ry) &&
                int.TryParse(args[4], out int rw) && int.TryParse(args[5], out int rh))
            {
                sx = rx; sy = ry; sw = rw; sh = rh;
            }

            bool okShot = ScreenProbe.SaveBmp(path, sx, sy, sw, sh);
            Console.WriteLine(okShot ? $"已保存 {path} ({sw}x{sh})" : "截图失败");
            exitCode = okShot ? 0 : 1;
            return true;
        }
#endif

        return false;
    }

#if !INCLUDE_SELFTESTS
    /// <summary>精简发布版启动分发：仅保留产品启动与 --help（ADR-006）。</summary>
    protected override int RunModeDispatch(string mode, string[] args) => RunProductStartup(mode, args);

    private int RunProductStartup(string mode, string[] args)
    {
        StartupTrace.Mark("RunProductStartup 进入");
        DiagLog.EnvExtra = () => $"屏幕 {_virtualW}×{_virtualH} · 缩放 {DpiScale:0.00} · 窗口 {_windows.Count} 块"
            + $" · GPU {DiagLog.GpuName} · {DiagLog.RefreshHz}Hz · 软件渲染 {(DiagLog.GpuSoftware ? "是" : "否")}";

        string lid = GetUiPref("log.id");
        if (string.IsNullOrEmpty(lid)) { lid = Guid.NewGuid().ToString("N"); SetUiPref("log.id", lid); }
        DiagLog.DeviceId = lid;
        string firstDay = GetUiPref("log.first");
        if (string.IsNullOrEmpty(firstDay))
        {
            firstDay = DateTime.Now.ToString("yyyy-MM-dd");
            SetUiPref("log.first", firstDay);
        }
        DiagLog.InstallFirstDay = firstDay;
        Console.WriteLine($"[设备] {DiagLog.MachineModel} · {DiagLog.CpuName} · RAM {DiagLog.RamGb}G · id {(lid.Length >= 8 ? lid[..8] : lid)}");
        StartupTrace.Mark("设备信息（机型/CPU/RAM）");

        if (mode == "--help")
        {
            PrintUsageHelp();
            return 0;
        }

        SetUiFactory(() => new InkUi.FullUi());
        StartupTrace.Mark("SetUiFactory（挂 UI 工厂）");
        if (args.Contains("--board"))
        {
            SetBoardFromUi(true);
            Console.WriteLine("白板: 已打开");
        }
        if (args.Contains("--doccam"))
        {
            OpenDocCamFromUi();
            Console.WriteLine("视频展台: 已打开");
        }
        if (_startupDocPath != null)
        {
            var err = OpenDocuments(new[] { _startupDocPath });
            if (err != null) Console.WriteLine($"[文档] 打开失败：{err}");
        }
        return -1;
    }
#else
    /// <summary>测试模式分发。返回 -1 = 正常跑消息循环。</summary>
    /// <summary>
    /// **自检模式的路径隔离**（2026-12-08 从 `RunModeDispatch` 抽出）。
    ///
    /// 为什么单独立一个方法：这段是"自检绝不能碰用户真数据"的全部落点，
    /// 每条都是一次真实事故换来的（PptStore 曾把假演示文稿永久写进用户目录、
    /// 跨次累积把计数断言撑坏）。集中在一处，新增存储时不容易漏。
    ///
    /// 只在 `_selfCheckMode` 时生效；产品模式原样返回。
    /// </summary>
    private void ApplySelfCheckIsolation()
    {
        if (!_selfCheckMode) return;

        // ⚠ 自检的隔离路径**一律走 TempRoot**（2026-12-08），不要直接用
        //   `Path.GetTempPath()`：受限执行环境（沙箱 / App Container / 管控机）会
        //   整片封掉 `%TEMP%` 写入，自检还没跑就 FATAL 或卡死。
        //   TempRoot 会探测可写性并自动退到 `%LOCALAPPDATA%\InkTeach\Temp` 或
        //   工作目录下的 `reports\_selftest-tmp`。

        // 配置文件
        if (InkSettings.PathOverride == null)
            InkSettings.PathOverride = TempRoot.Combine("inkteach-selfcheck.json");
        // Profile v2：自检也不能跨次吃上一次的 Profile（P2.2 起界面会双写 profiles）。
        // `--keep-profiles` 仅给开发期“写 Profile → 重开出图”的句柄自检用，不用于常规模式。
        bool keepProfiles = Array.IndexOf(Environment.GetCommandLineArgs(), "--keep-profiles") >= 0;
        if (!keepProfiles)
        {
            try
            {
                string settingsDir = Path.GetDirectoryName(InkSettings.FilePath);
                if (!string.IsNullOrEmpty(settingsDir))
                {
                    string profilesDir = Path.Combine(settingsDir, "profiles");
                    if (Directory.Exists(profilesDir)) Directory.Delete(profilesDir, true);
                    string backup = InkSettings.FilePath + ".before-profile-v2";
                    if (File.Exists(backup)) File.Delete(backup);
                }
            }
            catch { /* 有意忽略：清理失败不影响主流程（ADR-005 D5） */ }
        }
        // 自动存档：自检绝不能碰用户真正的板书
        if (Recovery.AutoSavePathOverride == null)
            Recovery.AutoSavePathOverride = TempRoot.Combine("inkteach-selfcheck-autosave.ink");
        // PPT 批注缓存：假源用的键是"假演示文稿"，没隔离时会永久写进用户真目录，
        // 还会跨次累积、把计数类断言撑坏（2026-10-01 抓到）。
        if (PptStore.RootOverride == null)
        {
            PptStore.RootOverride = TempRoot.Combine("inkteach-selfcheck-ppt");
            try { if (Directory.Exists(PptStore.RootOverride)) Directory.Delete(PptStore.RootOverride, true); }
            catch { /* 有意忽略：清理失败不影响主流程（ADR-005 D5） */ }
        }
        // 文档批注缓存（同 PptStore）
        if (DocStore.RootOverride == null)
        {
            DocStore.RootOverride = TempRoot.Combine("inkteach-selfcheck-doc");
            try { if (Directory.Exists(DocStore.RootOverride)) Directory.Delete(DocStore.RootOverride, true); }
            catch { /* 有意忽略：清理失败不影响主流程（ADR-005 D5） */ }
        }
        // 阅读位置
        ApplyDocResumeSelfCheckRoot();
        // 板书历史（0 号页快照）
        if (BoardHistory.DirOverride == null)
        {
            BoardHistory.DirOverride = TempRoot.Combine("inkteach-selfcheck-history");
            try { if (Directory.Exists(BoardHistory.DirOverride)) Directory.Delete(BoardHistory.DirOverride, true); }
            catch { /* 有意忽略：清理失败不影响主流程（ADR-005 D5） */ }
            BoardHistory.CloseSession();
        }
        // 图形默认样式偏好：自检绝不读写用户真实的 shape-defaults.json
        if (ShapeDefaultPrefs.PathOverride == null)
        {
            ShapeDefaultPrefs.PathOverride = TempRoot.Combine("inkteach-selfcheck-shape-defaults.json");
            try { if (File.Exists(ShapeDefaultPrefs.FilePath)) File.Delete(ShapeDefaultPrefs.FilePath); }
            catch { /* 有意忽略：清理失败不影响主流程（ADR-005 D5） */ }
            ShapeDefaultPrefs.ReloadForTests();
        }
        // 运行日志：自检不往用户日志目录灌（2026-10-16）
        if (DiagLog.DirOverride == null)
            DiagLog.Retarget(TempRoot.Combine("inkteach-selfcheck-logs"));
        // 自检里文档/PDF 回编默认要能读回上次批注（产品默认关；Diagnostics 的恢复专项会显式置空验证默认档）。
        SetUiPref("restoreInk", "1");
    }

    protected override int RunModeDispatch(string mode, string[] args)
    {
        _selfCheckMode = mode.Length > 0;
        ApplySelfCheckIsolation();

        // 「导出日志…」的环境摘要（屏幕 / 缩放这些建了窗口才算得准）：只挂**惰性取值**，
        // 打包那一刻才调用。
        DiagLog.EnvExtra = () => $"屏幕 {_virtualW}×{_virtualH} · 缩放 {DpiScale:0.00} · 窗口 {_windows.Count} 块"
            + $" · GPU {DiagLog.GpuName} · {DiagLog.RefreshHz}Hz · 软件渲染 {(DiagLog.GpuSoftware ? "是" : "否")}";
        // 自检里**不弹"另存为"对话框**：它会阻塞等消息，而自检是自己抽消息推进的，
        // 一弹就卡到超时（`--selftest` 会逐个点操作条上的按钮，点到"导出"就中招）。
        // 导出那条链由 `--iotest` 走"不弹框、直接写指定路径"验，见 ExportSelectionToPathForTest。
        if (_selfCheckMode) ExportDialogEnabled = false;

        // 设备卡（台数 / 型号 / 活跃统计；2026-10-17 用户定）：安装 ID 首次生成、之后不变。
        // 匿名 GUID，不含任何个人信息；只在产品模式上传（自检/测试模式 ExportDialogEnabled=false，不传）。
        {
            string lid = GetUiPref("log.id");
            if (string.IsNullOrEmpty(lid)) { lid = Guid.NewGuid().ToString("N"); SetUiPref("log.id", lid); }
            DiagLog.DeviceId = lid;
            string firstDay = GetUiPref("log.first");
            if (string.IsNullOrEmpty(firstDay))
            {
                firstDay = DateTime.Now.ToString("yyyy-MM-dd");
                SetUiPref("log.first", firstDay);
            }
            DiagLog.InstallFirstDay = firstDay;
            Console.WriteLine($"[设备] {DiagLog.MachineModel} · {DiagLog.CpuName} · RAM {DiagLog.RamGb}G · id {(lid.Length >= 8 ? lid[..8] : lid)}");
        }
        StartupTrace.Mark("设备信息（机型/CPU/RAM）");

        // 交互模式挂**产品界面**；自检/基准模式挂"什么都不画"的空宿主
        // （自检要数屏幕上的墨，一块面板盖上去会把判据搞脏——这条踩过）。
        //
        // 用 SetUiFactory 而不是 SetUi：界面万一崩了，引擎要能自己再造一个回来，
        // 再造不回来才轮到重启（见 计划-底层对接界面.md 4.5 的三级阶梯）。
        if (mode.Length == 0) SetUiFactory(() => new InkUi.FullUi());
        else SetUi(new HeadlessUi());
        StartupTrace.Mark("SetUiFactory（挂 UI 工厂）");

        // --board：把白板打开（**不透明**底色）。
        //
        // 自检/摆样模式下面板一盖、桌面一露，截出来的图里全是别人的窗口，
        // 看图时反而要费劲把我们的墨从背景里挑出来。开了白板之后覆盖层是
        // 不透明的——截屏得到的就只有我们自己的白板 + 笔迹 + 落点，
        // 桌面上的东西一概进不来（用户提的"截图只截这个软件"就是这个开关）。
        // 注意：产品里的"截图"（Ctrl+Alt+S）**不能**这么做，它要的正是下层内容。
        if (args.Contains("--board"))
        {
            SetBoardFromUi(true);
            Console.WriteLine("白板: 已打开（截图只有我们自己的内容，不含桌面）");
        }
        // 视频展台快捷方式：只在正常启动（无自检 mode）时直接秒进展台；
        // 自检模式下仍保持画面判据确定，不自动开相机。
        if (mode.Length == 0 && args.Contains("--doccam"))
        {
            OpenDocCamFromUi();
            Console.WriteLine("视频展台: 已打开");
        }

        var modeEntry = FindMode(mode);
        if (!modeEntry.HasValue)
        {
            // 没有测试模式：交回引擎跑正常消息循环。
            //
            // ⚠ **但要把"自检那套隔离"撤掉**（2026-10-07 修）。
            // 上面一进来就 `_selfCheckMode = mode.Length > 0`，于是**任何一个非空的第一参数**
            // （包括 `--norawinput` / `--clean 3` / `--recink …` 这些**开关**）
            // 都会进"半个自检状态"：换临时设置、换存档路径、关掉导出对话框 ——
            // **而用户完全看不出来**（他只会觉得"怎么和平时不一样"）。
            //
            // 判据改成结构性的：**只有当某个 mode 分支真的认领了它，才算自检模式**。
            // 走到这个兜底分支 = 没人认领 = 当成正常启动。
            // （以前靠一张"这些开关不是 mode"的清单来挡 —— 那种清单一定会漏，今天漏了三次。）
            _selfCheckMode = false;
            SelfCheckMode = false;                 // 引擎那一份也撤掉，免得日志里谎报"自检"
            // `--nosettings` 的临时设置路径**不能在这里被撤**：撤了就会去读写用户真实
            // settings.json / profiles（2026-12-16 P3.3b2 检查隔离时确认）。其余隔离项照旧撤。
            bool hasDataDir = StartupArgs.GetDataDirArg(args) != null;
            if (Array.IndexOf(args, "--nosettings") < 0 && !hasDataDir) InkSettings.PathOverride = null;
            if (!hasDataDir)
            {
                Recovery.AutoSavePathOverride = null;
                PptStore.RootOverride = null;
                DocStore.RootOverride = null; DocResumeStore.RootOverride = null;
            }
            if (CurrentUi is HeadlessUi) SetUiFactory(() => new InkUi.FullUi());
            ExportDialogEnabled = true;

            // `--doc <文件>`：到这儿窗口/视口都就绪了，真正打开它
            // （失败只提示——规矩三：失败当没有，不影响启动）
            if (_startupDocPath != null)
            {
                var err = OpenDocuments(new[] { _startupDocPath });
                if (err != null) Console.WriteLine($"[文档] 打开失败：{err}");
            }
            return -1;
        }

        int? modeResult = modeEntry.Value.Run(args);
        if (modeResult.HasValue) return modeResult.Value;

        Loop();
        Shutdown();
        return ExitCode;
    }
#endif

#if INCLUDE_SELFTESTS
    /// <summary>自检/出图：阅读位置改用临时根目录（不碰用户真实数据）。</summary>
    private static void ApplyDocResumeSelfCheckRoot()
    {
        if (DocResumeStore.RootOverride != null) return;
        DocResumeStore.RootOverride = TempRoot.Combine("inkteach-selfcheck-docresume");
        try { if (Directory.Exists(DocResumeStore.RootOverride)) Directory.Delete(DocResumeStore.RootOverride, true); }
        catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
    }

    /// <summary>退出前把工具条的配置落盘，保证老师拖动的位置不会丢。</summary>
    protected override void Shutdown()
    {
        base.Shutdown();
    }

    /// <summary>点击目标窗口只关心"有没有被点到"。</summary>
    /// <summary>
    /// 自检里**不真的拉新进程**（会开出一堆覆盖窗口，把机器占满），
    /// 只记一笔并返回"成功"——这样"重建救不回来就重启"那条路能被完整走到。
    /// 产品里走基类实现（真拉进程）。
    /// </summary>
    protected override bool RestartSelf(string why)
    {
        // **只有自检模式才拦**。以前这里无条件返回 true，于是产品里的"重启"也不重启了
        // （用户点了一下，界面还在，什么都没发生）——自检的替身把产品路径一起换掉了。
        if (!_selfCheckMode) return base.RestartSelf(why);
        Console.WriteLine($"[自检] 不真的重启（{why}）；产品里这一步会重新拉起自己");
        return true;
    }

    protected override bool HandleHostWindowMessage(
        IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, out IntPtr result)
    {
        result = IntPtr.Zero;
        if (_clickTargetHwnd == IntPtr.Zero || hWnd != _clickTargetHwnd)
            return false;

        if (msg == Native.WM_LBUTTONDOWN)
        {
            try { File.AppendAllText(_clickLogFile, "clicked\n"); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            return true;
        }
        if (msg == Native.WM_KEYDOWN || msg == Native.WM_KEYUP)
        {
            try
            {
                File.AppendAllText(_clickLogFile,
                    (msg == Native.WM_KEYDOWN ? "keydown:" : "keyup:") + wParam.ToInt32() + "\n");
            }
            catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            return true;
        }
        if (msg == Native.WM_MOUSEWHEEL)
        {
            int delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
            try { File.AppendAllText(_clickLogFile, "wheel:" + delta + "\n"); }
            catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            return true;
        }
        if (msg == Native.WM_CLOSE) { _quit = true; return true; }

        // 其它消息交回默认处理，不能在这儿吞掉，否则窗口画不出来。
        result = Native.DefWindowProc(hWnd, msg, wParam, lParam);
        return true;
    }
#endif

    protected override void PrintUsageHelp()
    {
        base.PrintUsageHelp();
#if INCLUDE_SELFTESTS
        // 模式表由注册表生成（ADR-005 D2）；新增模式只改 App.Modes.*.cs，不再手写这份表。
        Console.WriteLine("开发期测试模式（不属于引擎；完整表：InkTeach.exe --help）：");
        foreach (var e in ModeEntries.OrderBy(e => e.Mode, StringComparer.Ordinal))
            Console.WriteLine($"  {e.Mode,-22} {(string.IsNullOrEmpty(e.Help) ? "（待补说明）" : e.Help)}");
        Console.WriteLine("  --list-modes          只输出 mode → 说明（机器可读；AI 用来查改哪跑哪）");
        Console.WriteLine("  --unittest [过滤词]   L1 纯逻辑测试（Program 层，不建窗口）");
        Console.WriteLine("  --profiletest [目录]  P2 Profile 存储/旧设置迁移数据层自检（不建窗口）");
        Console.WriteLine("  --profileeditorprobe [exe|目录] [临时目录]  独立界面配置编辑器探针（解析 + --smoke 拉起验证）");
        Console.WriteLine();
        Console.WriteLine("开关（不是模式，和 --xxx 一起用）：");
        Console.WriteLine("  --eraserhud         橡皮读数浮层（左下角实时 速度/目标/当前系数/尺寸；调门槛用，不进界面）");
        Console.WriteLine("  --noprefetch        关掉分块空闲预取（对照；默认开）");
        Console.WriteLine("  --lang <code>       界面语言：system|en|zh-CN|ja|ko|de|fr|es|pt-BR|ru|it（本次运行覆盖设置）");
        Console.WriteLine("  --profile <id>      切换到指定界面 Profile（profiles\\<id>.inkprofile.json；不存在时回退当前/legacy）");
        Console.WriteLine("  --langaudit         语言覆盖率审计（不建窗口，逐语言报缺失 key / 占位符）");
        Console.WriteLine("  --warp              强制 WARP 软件渲染（无显卡兜底；诊断/性能地板用）");
        Console.WriteLine("  --pdflowmem         强制 PDF 省内存档（4GB 档：渲染宽 1600 / 1 页缓存 / 1s 翻页）");
        Console.WriteLine("  --pdfhighmem        强制 PDF 高清档（尽量按主屏物理宽；单页最多 12MP）");
        Console.WriteLine("  --uiscale <0.8|0.9|1|1.15|1.3>  界面缩放档（工具带/色带/抽屉/设置页；只覆盖本次运行，不落盘）");
        Console.WriteLine("  --motion <名字>     catmull / mean2（**默认 mean2**=距离窗＋过点曲线＋收笔追赶）");
        Console.WriteLine("  --reclive <文件>     输入黑匣子：记录喂进引擎的输入（配 --replayinput 离线复现）");
        Console.WriteLine("  --himetric / --nohimetric  亚像素输入（默认开；--nohimetric 退回 D0 对照）");
        Console.WriteLine("  --notouch           触摸手势总开关**临时关掉**（保险丝 / A-B 对照；不写偏好）");
        Console.WriteLine("  --touchhud          触点诊断浮层（触点数 / 接触面积 / 最近的输入设备）");
        Console.WriteLine("  --wetmode <0..1>    湿墨档位（默认 1 系统委托轨迹，0=原路径；记住到设置）：");
        Console.WriteLine("  --syswet            真笔 + 实线笔：湿墨只让系统轨迹画（诊断；⚠ 单条轨迹系统上限 128 点，长笔画会回滚）");
        Console.WriteLine("  --syscursor         三支笔一律系统斜笔（零延迟硬件光标）——**已是默认**，写上等于没写");
        Console.WriteLine("  --nosyscursor       退回自绘落点（笔尖环 / 荧光笔圆盘 / 激光实心点）做对照");
        Console.WriteLine("  --trailonly         自己那一笔不画（湿墨只剩系统轨迹）——手动验证系统到底给哪种输入画");
        // [停用] Console.WriteLine("  --predictdata [路径] 真实笔迹数据上的预测评测（UCI Character Trajectories）");
        Console.WriteLine("  --board             打开白板（不透明底色）：自检截图里只有我们自己的内容");
        Console.WriteLine("  --doccam            打开视频展台（直接进入展台页）");
        Console.WriteLine("  --screenshot <路径> [x y w h]  截屏工具");
        Console.WriteLine("  --clicktarget <日志>           穿透测试用的下层窗口");
        Console.WriteLine("  自检取消：Ctrl+Alt+Shift+C（全局；UI 卡住也能停；终端 Ctrl+C 也行）");
#else
        PrintProductUsageSwitches();
#endif
    }

    private static void PrintProductUsageSwitches()
    {
        Console.WriteLine("可用参数：");
        Console.WriteLine("  --doc <文件>        启动后打开指定图片或 PDF 文档");
        Console.WriteLine("  --lang <code>       界面语言：system|en|zh-CN|ja|ko|de|fr|es|pt-BR|ru|it");
        Console.WriteLine("  --profile <id>      切换到指定界面 Profile（如数学老师快捷方式：--profile math）");
        Console.WriteLine("  --uiscale <档位>    界面缩放：0.8 | 0.9 | 1 | 1.15 | 1.3");
        Console.WriteLine("  --board             启动时打开白板");
        Console.WriteLine("  --doccam            启动时打开视频展台");
        Console.WriteLine("  --warp              强制 WARP 软件渲染（无显卡/兼容兜底）");
        Console.WriteLine("  --pdflowmem         强制 PDF 省内存档（适合 4GB 机器）");
        Console.WriteLine("  --pdfhighmem        强制 PDF 高清档");
        Console.WriteLine("  --notouch           本次运行临时关闭触摸手势");
        Console.WriteLine("  --reclive <文件>    输入诊断日志（排障用）");
    }

    /// <summary>
    /// 对比实验：同一笔画，开/关 Direct2D 的抗锯齿各画一次。
    /// 用来说明"关掉我们的优化之后，看着仍然平滑"这部分是系统给的。
    /// </summary>
}
