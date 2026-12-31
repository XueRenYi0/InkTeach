// [职责] PPT 放映联动：真实 COM 源（ROT / GetActiveObject / ViewType + 放映窗交叉验证）。
// [测试] --ppttest（假源）/ --pptprobe（真机连接探针）
// =====================================================================================
//  PPT 放映联动：真实 COM 源（AOT 安全版）
//
//  2026-10-05 从 PptLink.cs 拆出来，为 NativeAOT 改造：
//    · 去掉 `dynamic`（运行时绑定需要动态代码生成）
//    · 去掉 System.Runtime.InteropServices.ComTypes（内置 COM 的 ROT/moniker 接口）
//    · 去掉 Type.InvokeMember / Marshal.IsComObject / ReleaseComObject
//  全部换成 PptComLate.cs 的原始 vtable 函数指针 + IDispatch 迟绑定。
//
//  行为契约与原版一致：进程名探测 → ROT 扫描挑实例 → 读放映状态；
//  任何调用失败一律静默（没装 Office 的机器上零症状）。
//
//  2026-10-09 真机实测（WPS 放映）：根因在"WPS **无窗**打开"（WithWindow=false）——
//  无窗文稿遇前台切换（如从穿透切回批注）后，连 `ActivePresentation` 都读成空、
//  且本进程内重连也救不回（验证工具/脚本进程退出才恢复）。**根治 = 启动改用有窗
//  打开**（见 PptLaunch）。这里留两层兜底防再犯：①ROT 同优先级优先 WPS 本体
//  （WPS 会把自己的自动化同时注册成 KWPP 与 PowerPoint 兼容两个条目，见 PreferTie）；
//  ②读到空但放映窗还在时自动重连（TryReconnect，平时不该触发）。
// =====================================================================================

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace InkEngine;

internal sealed class PptComSource : IPptSource
{
    private IntPtr _app;                      // IDispatch*（Application），引用归我们
    private string _appProgId = "";           // 记一下是哪家的（PowerPoint / WPS）
    private long _nextProcessProbeMs;         // 下一次允许"枚举全机进程"的时刻
    private long _nextHealMs;                 // 下一次允许"连接自愈重连"的时刻（见 TryHealConnection）
    private long _nextPresRecoverMs;          // 下一次允许"ActivePresentation 读空 → 重扫 ROT"的时刻
    private long _nextRotRescanMs;            // 下一次允许"不在放映 → 看别家是否在放映"的时刻
    private long _nextFallbackRebindMs;        // 第④条兜底自愈重连节流（每 1.5 秒最多一次）
    private long _nextCrossRebindMs;           // 下一次允许"换一家重绑"的时刻（放映中每 80ms 一轮，不能轮轮重扫）
    private PptShowHost _appHost;              // _app 的宿主 + 这个结论用到什么时候；换连接就清（见 InvalidateCaches）
    private long _appHostUntilMs;
    private bool _viewUnreadable;              // 上一轮走的是第④条兜底：文稿读得到、放映到第几页读不到
    private readonly PptBlindDeck _blind = new();
    private int _lastShowingSlide;            // 上次读到的放映页号（COM 读空时兜底用；换稿/退放映必须清零）

    // ---- 命令回执（2026-12-16）：每次命令尝试/兜底/最终失败都留痕，不再静默 ----
    internal int CommandCalls { get; private set; }
    internal int CommandFallbacks { get; private set; }
    internal int CommandFailures { get; private set; }
    internal string LastCommandNote { get; private set; } = "";

    // ---- 身份 / 页号缓存（2026-11-23：削减 200ms 轮询的跨进程 RPC）----
    // 同一个 pres 下，1 秒内重复读 Name/FullName/Slides.Count 没有意义（只会卡动画）；
    // 页号缓存按 (pres, CurrentShowPosition) 命中，位置变了立即重读。
    private IntPtr _metaPres;
    private string _metaName = "";
    private string _metaFull = "";
    private int _metaTotal;
    private long _metaUntilMs;
    private IntPtr _idPres;
    private int _idSlide;
    private int _idSlideId;
    private long _idUntilMs;

    /// <summary>`--pptdebug`：把 ROT 扫描每一步打出来（排查连接问题用，平时关）。</summary>
    internal static bool Debug;
    private static void D(string s) { if (Debug) Console.WriteLine("[ppt] " + s); }

    // 微软 PowerPoint 原生 Application CLSID：注册表 `PowerPoint.Application` 被 WPS
    // 劫持时，直接用原生 CLSID 调 GetActiveObject / CoCreateInstance 绕过它。
    private static readonly Guid PowerPointNativeClsid = new("91493441-5A91-11CF-8700-00AA0060263B");
    private static readonly Guid IID_IDispatch = new("00020400-0000-0000-C000-000000000046");
    private const uint ClsctxLocalServer = 0x4;

    // PowerPoint / WPS 演示 的 ProgID（参考 Inkeys：KWPP/WPP 这些 WPS 别名要一起试）。
    private static readonly string[] ProgIds =
    {
        "PowerPoint.Application",
        "KWPP.Application",
        "Wpp.Application",
        "WPP.Application",
    };

    /// <summary>"没开 PPT 就别碰 COM"——没有目标进程时 ROT 扫描要么抛要么白扫一圈。</summary>
    private static bool AnyProcessRunning()
    {
        try
        {
            if (Process.GetProcessesByName("POWERPNT").Length > 0) return true;
            if (Process.GetProcessesByName("wpp").Length > 0) return true;
        }
        catch { /* 有意忽略：失败不影响主流程（ADR-005 D5） */ }
        // **窗口兜底**（2026-12-11 真机踩到）：本机 `Process.GetProcesses()` 只返回 19 个
        // 进程（WPS 在内），`GetProcessesByName("wpp")` 却是 0——于是 Poll 连 COM 都不碰，
        // 手动打开的放映永远识别不到。屏幕上有 PPT 放映窗就说明有目标进程。
        if (PptLaunch.FindShowWindow(out uint pid) != IntPtr.Zero && PptLaunch.IsPptShowProcess(pid))
            return true;
        return false;
    }

    public PptSnapshot Poll()
    {
        var showWin = PptLaunch.FindShowWindow(out _, out var showHost);
        var read = PollApp(showWin, showHost);
        string title = "";
        if (showWin != IntPtr.Zero && !(read.Showing && read.Total > 0))
        {
            var sb = new System.Text.StringBuilder(256);
            Native.GetWindowTextW(showWin, sb, sb.Capacity);
            title = sb.ToString();
        }
        return _blind.Resolve(read, showWin, showHost, title, Environment.TickCount64);
    }

    private PptSnapshot PollApp(IntPtr showWin, PptShowHost showHost)
    {
        ComLate.EnsureCom();
        if (_app != IntPtr.Zero && showWin != IntPtr.Zero && IsCrossHostConflict(CurrentAppHost(), showHost))
        {
            // 当前连接是旧宿主，而屏幕上的真实放映窗属于另一家：先重绑，绝不拿旧宿主的
            // 页码 / Key 交差。没连上就先交白卷（default），由 PptBlindDeck 顶着。
            long t = Environment.TickCount64;
            if (t < _nextCrossRebindMs) return default;
            _nextCrossRebindMs = t + 1000;
            D($"Poll: 跨宿主冲突，先重绑到 {showHost}");
            if (!SwitchToHost(showHost))
            {
                _nextProcessProbeMs = t + 1000;   // 旧连接已放掉：下一轮别马上又全扫一遍
                return default;
            }
        }
        if (_app == IntPtr.Zero)
        {
            // 频率纪律和原版一样：全机进程枚举 2 秒最多一次；屏幕上已经有放映窗时 1 秒一次。
            long now = Environment.TickCount64;
            if (now < _nextProcessProbeMs) return default;
            _nextProcessProbeMs = now + (showWin != IntPtr.Zero ? 1000 : 2000);
            if (!AnyProcessRunning()) return default;
        }

        try
        {
            var app = EnsureApp();
            if (app == IntPtr.Zero && TryReconnect()) app = _app;   // ROT 全读空：直接重建连接
            if (app == IntPtr.Zero) return default;
            D("Poll: Application 已连接");

            var pres = ComLate.GetObject(app, "ActivePresentation");
            if (pres == IntPtr.Zero && RecoverLostPresentation())
            {
                // 旧连接已经没用了（例如 WPS 文档关了但进程还吊着）：放掉后重扫 ROT。
                app = _app;
                pres = ComLate.GetObject(app, "ActivePresentation");
            }
            if (pres == IntPtr.Zero) return default;
            D("Poll: ActivePresentation 拿到了");
            try { return ReadSnapshot(app, pres); }
            finally { ComLate.Release(pres); }
        }
        catch
        {
            return default;
        }
    }

    /// <summary>
    /// 拿放映窗口：PowerPoint 走 `Presentation.SlideShowWindow`；
    /// WPS 12 的 IDispatch 有时不认这个属性，退回 `Application.SlideShowWindows.Item(1)`。
    /// 返回的引用归调用者，须 Release。
    /// </summary>
    private static IntPtr ShowWindowOf(IntPtr app, IntPtr pres)
    {
        var ssw = ComLate.GetObject(pres, "SlideShowWindow");
        if (ssw != IntPtr.Zero) return ssw;
        if (app == IntPtr.Zero) return IntPtr.Zero;
        var ssws = ComLate.GetObject(app, "SlideShowWindows");
        if (ssws == IntPtr.Zero) return IntPtr.Zero;
        try
        {
            if (!ComLate.TryGetInt(ssws, "Count", out int count) || count <= 0) return IntPtr.Zero;
            return ComLate.GetObject1Int(ssws, "Item", 1);
        }
        finally { ComLate.Release(ssws); }
    }

    /// <summary>放映视图的读数结果。**Unknown ≠ NotShowing**：前者是 COM 读不到，
    /// 后者是明确读到"当前不是放映视图"（关掉放映后退出要靠这个区分）。</summary>
    private enum ShowViewState { Unknown, NotShowing, Showing }

    /// <summary>项目宿主的放映窗是否与 COM 连接宿主匹配（纯函数，L1 单测直接测）。</summary>
    internal static bool HostMatches(PptShowHost appHost, PptShowHost showHost)
    {
        if (showHost == PptShowHost.None) return false;
        if (appHost == PptShowHost.None) return true;
        return appHost == showHost;
    }

    /// <summary>两家宿主都明确且不同 = 跨宿主冲突（WPS 残留 COM 遇上 PowerPoint 放映窗）。</summary>
    internal static bool IsCrossHostConflict(PptShowHost appHost, PptShowHost showHost)
        => appHost != PptShowHost.None && showHost != PptShowHost.None && appHost != showHost;

    /// <summary>
    /// 候选实例取舍：偏好宿主且优先级≥2（在放映）者优先；否则比优先级；
    /// 同级时偏好 Office 用宿主裁决（绝不走 PreferTie 偏袒 WPS）；
    /// 非 Office 偏好且宿主不冲突时才走原 PreferTie。
    /// </summary>
    internal static bool ShouldPreferCandidate(int newPriority, string newProgId, PptShowHost newHost,
        int curPriority, string curProgId, PptShowHost curHost, PptShowHost preferHost)
    {
        if (preferHost != PptShowHost.None)
        {
            bool newPref = newHost == preferHost && newPriority >= 2;
            bool curPref = curHost == preferHost && curPriority >= 2;
            if (newPref != curPref) return newPref;
        }
        if (newPriority != curPriority) return newPriority > curPriority;
        if (preferHost == PptShowHost.Office)
        {
            if ((newHost == PptShowHost.Office) != (curHost == PptShowHost.Office))
                return newHost == PptShowHost.Office;
            return false;
        }
        if (IsCrossHostConflict(newHost, curHost)) return false;
        return PreferTie(newProgId, curProgId);
    }

    internal static PptShowHost SelectAppHost(PptShowHost owner, PptShowHost name, PptShowHost progId)
        => owner != PptShowHost.None ? owner
            : progId == PptShowHost.Wps ? progId : name != PptShowHost.None ? name : progId;

    /// <summary>当前连接的宿主。有硬证据就记住：放映中每 80ms 一轮，不必轮轮跨进程去问。</summary>
    private PptShowHost CurrentAppHost()
    {
        if (_app == IntPtr.Zero) return PptShowHost.None;
        long now = Environment.TickCount64;
        if (now < _appHostUntilMs) return _appHost;
        _appHost = PptHostProbe.Certain(_app);
        if (_appHost != PptShowHost.None) { _appHostUntilMs = long.MaxValue; return _appHost; }
        _appHost = ResolveAppHost(_app, _appProgId);      // 只有名字这类软证据：过一秒再核一次
        _appHostUntilMs = now + 1000;
        return _appHost;
    }

    /// <summary>
    /// 这个 Application 是哪家的。先看硬证据（窗口 / 代理 / 安装目录，见 <see cref="PptHostProbe"/>），
    /// 都没有才看名字。**不能以"读得到 SlideShowWindow"为前提**：WPS 12 恰恰读不到它，
    /// 以前安装目录那条证据放在那个前提里面，等于对 WPS 12 从来没生效过。
    /// </summary>
    internal static PptShowHost ResolveAppHost(IntPtr app, string progId)
    {
        if (app == IntPtr.Zero) return PptLaunch.HostOfProgId(progId);
        var certain = PptHostProbe.Certain(app);
        if (certain != PptShowHost.None) return certain;
        var name = ComLate.TryGetString(app, "Name", out string appName)
            ? PptLaunch.HostOfAppName(appName) : PptShowHost.None;
        var reported = SelectAppHost(PptShowHost.None, name, PptLaunch.HostOfProgId(progId));
        if (reported == PptShowHost.Wps) return reported;
        var pres = ComLate.GetObject(app, "ActivePresentation");
        if (pres == IntPtr.Zero) return reported;
        try
        {
            var show = ComLate.GetObject(pres, "SlideShowWindow");
            if (show != IntPtr.Zero)
            {
                var owner = PptHostProbe.WindowOwnerHost(show);
                ComLate.Release(show);
                if (owner != PptShowHost.None) return owner;
            }
            // WPS 兼容对象可能声明 Office、又什么证据都不给：用同名真实放映窗与当前唯一宿主交叉确认。
            if (reported == PptShowHost.Office && IsCompatibleWpsShow(pres)) return PptShowHost.Wps;
        }
        finally { ComLate.Release(pres); }
        return reported;
    }

    private static bool IsCompatibleWpsShow(IntPtr pres)
    {
        var hwnd = PptLaunch.FindShowWindow(out _, out var host);
        if (hwnd == IntPtr.Zero || host != PptShowHost.Wps) return false;
        // 两个程序同时存在时不靠同名文稿猜测宿主，保留原跨宿主保护。
        try
        {
            var office = Process.GetProcessesByName("POWERPNT");
            foreach (var process in office) process.Dispose();
            if (office.Length != 0) return false;
        }
        catch { return false; }
        bool officeWindow = false;
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            Native.GetWindowThreadProcessId(h, out uint pid);
            if (PptLaunch.HostOfProcessId(pid) != PptShowHost.Office) return true;
            officeWindow = true;
            return false;
        }, IntPtr.Zero);
        if (officeWindow) return false;
        if (!ComLate.TryGetString(pres, "Name", out string document) || string.IsNullOrWhiteSpace(document)) return false;
        var title = new System.Text.StringBuilder(512);
        Native.GetWindowTextW(hwnd, title, title.Capacity);
        bool same = title.ToString().Contains(document, StringComparison.OrdinalIgnoreCase);
        D($"WPS 兼容放映校验：document={document} title={title} same={same}");
        return same;
    }

    /// <summary>屏幕上真的有一个 PowerPoint / WPS 放映窗。
    /// WPS 退出放映后 `ActiveWindow.ViewType` 还会停在 9，必须用它交叉验证。</summary>
    private static bool ShowWindowVisibleFor(PptShowHost appHost)
        => PptLaunch.FindShowWindow(out _, out var showHost) != IntPtr.Zero
           && HostMatches(appHost, showHost);

    /// <summary>直接用 CLSID 调 GetActiveObject，返回 QI 后的 IDispatch（调用方 Release）。</summary>
    private static IntPtr GetActiveObjectByClsid(Guid clsid)
    {
        if (clsid == Guid.Empty) return IntPtr.Zero;
        if (GetActiveObject(ref clsid, IntPtr.Zero, out var unk) != 0 || unk == IntPtr.Zero)
            return IntPtr.Zero;
        var disp = ComLate.QiDispatch(unk);
        ComLate.Release(unk);
        return disp;
    }

    /// <summary>
    /// WPS 12 的 IDispatch 对 `Presentation.SlideShowWindow` / `Application.SlideShowWindows`
    /// 返回空（PowerShell 走 dual interface 能读到，IDispatch 不行）。改用
    /// `Application.ActiveWindow.ViewType == 9`（ppViewSlideShow）判断，再从
    /// `ActiveWindow.View.CurrentShowPosition` 读页号。
    /// 返回的 <paramref name="view"/> 归调用者，须 Release。
    /// </summary>
    private static ShowViewState ReadShowView(IntPtr app, out IntPtr view, out int slide, out int slideId)
    {
        view = IntPtr.Zero;
        slide = 0;
        slideId = 0;
        var win = ComLate.GetObject(app, "ActiveWindow");
        if (win == IntPtr.Zero) return ShowViewState.Unknown;
        try
        {
            // ViewType 读得到 = 这是**确定结论**：不是 9 就是没在放映。
            if (!ComLate.TryGetInt(win, "ViewType", out int viewType))
                return ShowViewState.Unknown;
            if (viewType != 9) return ShowViewState.NotShowing;

            view = ComLate.GetObject(win, "View");
            if (view == IntPtr.Zero) return ShowViewState.Showing;   // 视图类型已是放映
            ComLate.TryGetInt(view, "CurrentShowPosition", out slide);
            var slideObj = ComLate.GetObject(view, "Slide");
            if (slideObj != IntPtr.Zero)
            {
                ComLate.TryGetInt(slideObj, "SlideID", out slideId);
                // WPS 的 View.CurrentShowPosition 有时读不到（0），用 Slide.SlideIndex 补。
                if (slide <= 0 && ComLate.TryGetInt(slideObj, "SlideIndex", out int idx) && idx > 0)
                    slide = idx;
                ComLate.Release(slideObj);
            }
            return ShowViewState.Showing;
        }
        finally { ComLate.Release(win); }
    }

    /// <summary>第④条兜底用的页号：没有有效页码从第 1 页起；超出总页数夹到最后一页。</summary>
    internal static int FallbackSlide(int lastShowingSlide, int total)
    {
        if (total <= 0) return 1;
        return lastShowingSlide > 0 ? Math.Min(lastShowingSlide, total) : 1;
    }

    /// <summary>读一份文稿的当前状态（身份/页数走 1 秒缓存，页号按位置缓存）。</summary>
    private PptSnapshot ReadSnapshot(IntPtr app, IntPtr pres)
    {
        var showWin = PptLaunch.FindShowWindow(out uint showPid, out var showHost);
        var curHost = CurrentAppHost();

        // 多宿主混开：旧连接是 WPS、屏幕上的真实放映窗却是 PowerPoint（或反过来）。
        // 绝不返回后台旧宿主的旧页码 / 旧 Key。重绑在 PollApp 开头做；走到这里说明
        // 放映窗是这一轮中间才换的，交白卷等下一轮。
        if (showWin != IntPtr.Zero && IsCrossHostConflict(curHost, showHost))
        {
            _lastShowingSlide = 0;
            return default;
        }

        EnsureMeta(pres, out int total);
        string key = MakeKey(_metaName, _metaFull);

        if (TryReadExplicitViews(app, pres, total, key, curHost, out var snapshot))
            return snapshot;

        // ④ 最后一道兜底：COM 读不到，但屏幕上确实有一个 PowerPoint / WPS 放映窗。
        if (showWin != IntPtr.Zero && HostMatches(curHost, showHost))
        {
            // 僵尸 COM 句柄会锁死页码与翻页：节流强制重绑（1.5s 最多一次），
            // 重绑后能读到真实放映视图就立刻返回，绝不让兜底无限停在旧页码。
            long now = Environment.TickCount64;
            if (now >= _nextFallbackRebindMs)
            {
                _nextFallbackRebindMs = now + 1500;
                D("第④条兜底：强制重绑 COM 连接");
                int keptSlide = _lastShowingSlide;
                if (ForceReacquireForCommand(showHost))
                {
                    // 重绑会清页号；还是同一份课件就接着用（EnsureMeta 认出换了课件会再清）。
                    // 以前这里清成 0，兜底页号随即跳回第 1 页，批注也跟着换到第 1 页。
                    _lastShowingSlide = keptSlide;
                    var newApp = _app;
                    var newHost = ResolveAppHost(newApp, _appProgId);
                    if (HostMatches(newHost, showHost))
                    {
                        var newPres = ComLate.GetObject(newApp, "ActivePresentation");
                        if (newPres != IntPtr.Zero)
                        {
                            try
                            {
                                EnsureMeta(newPres, out int newTotal);
                                string newKey = MakeKey(_metaName, _metaFull);
                                if (TryReadExplicitViews(newApp, newPres, newTotal, newKey, newHost, out var healed))
                                {
                                    if (healed.Showing)
                                        D($"兜底重绑成功：读到放映视图（第 {healed.Slide}/{healed.Total} 页）");
                                    return healed;
                                }
                                // 重绑到了新实例但还读不到放映视图：兜底身份跟上当前文稿
                                total = newTotal;
                                key = newKey;
                            }
                            finally { ComLate.Release(newPres); }
                        }
                    }
                    else
                    {
                        // 重绑结果与 showHost 冲突：丢弃旧宿主元信息，不沿用旧页码/总页数/Key。
                        total = 0;
                        key = "";
                        _lastShowingSlide = 0;
                    }
                }
            }
            _viewUnreadable = true;
            int slide = FallbackSlide(_lastShowingSlide, total);
            D($"读不到放映窗，但屏幕上有放映窗（pid={showPid}）→ 按放映处理（第 {slide}/{total} 页）");
            return new PptSnapshot
            {
                Connected = true, Showing = true, Slide = slide, Total = total, Key = key, FullName = _metaFull,
            };
        }

        // 这家没在放映（也没看到放映窗）：旧页码作废，不能再带给下一轮/下一份课件。
        _lastShowingSlide = 0;
        TrySwitchToShowing();
        return new PptSnapshot { Connected = true, Key = key, FullName = _metaFull, Total = total };
    }

    /// <summary>
    /// 读 ① PowerPoint SlideShowWindow / ② ActiveWindow.ViewType / ③ Application.SlideShowWindows
    /// 三条权威路径；返回 false 表示三条都读不到（交给第④条兜底）。
    /// </summary>
    private bool TryReadExplicitViews(IntPtr app, IntPtr pres, int total, string key,
        PptShowHost appHost, out PptSnapshot snapshot)
    {
        snapshot = default;
        // ① PowerPoint：`Presentation.SlideShowWindow` 是权威读数。
        var ssw = ComLate.GetObject(pres, "SlideShowWindow");
        if (ssw != IntPtr.Zero)
        {
            try { snapshot = ShowingFrom(ssw, pres, total, key); return true; }
            finally { ComLate.Release(ssw); }
        }

        // ② WPS 12：SlideShowWindow 的 IDispatch 读不到，但 ActiveWindow.ViewType 能读到。
        //    **NotShowing 是确定结论**——这里绝不能再退回 `SlideShowWindows`：
        //    WPS 退出放映后那个集合里还会留着旧窗口，用它会让翻页条永远不退
        //    （2026-12-11 用户实测）。
        var viewState = ReadShowView(app, out var av, out int aslide, out int asid);
        if (viewState != ShowViewState.Unknown) _viewUnreadable = false;
        if (viewState == ShowViewState.Showing)
        {
            try
            {
                // **WPS 退出放映后 ViewType 仍是 9**（2026-12-11 实测），
                // 而且多宿主混开时不能拿别家的放映窗给后台壳作证。
                // 没有匹配宿主的放映窗就不能认，否则翻页条永远不退 / 页码停在旧宿主。
                if (!ShowWindowVisibleFor(appHost))
                {
                    _lastShowingSlide = 0;          // 确定退出放映：旧页码作废
                    TrySwitchToShowing();
                    snapshot = new PptSnapshot
                    {
                        Connected = true, ShowStateKnown = true, Key = key, FullName = _metaFull, Total = total,
                    };
                    return true;
                }
                if (aslide > 0) _lastShowingSlide = aslide;
                snapshot = new PptSnapshot
                {
                    Connected = true, Showing = true, ShowStateKnown = true,
                    Slide = aslide, Total = total, SlideId = asid, Key = key, FullName = _metaFull,
                };
                return true;
            }
            finally { ComLate.Release(av); }
        }
        if (viewState == ShowViewState.NotShowing)
        {
            _lastShowingSlide = 0;                  // 确定退出放映：不把旧页码带给下一份课件
            TrySwitchToShowing();       // 别家还在放映就切过去
            snapshot = new PptSnapshot
            {
                Connected = true, ShowStateKnown = true, Key = key, FullName = _metaFull, Total = total,
            };
            return true;
        }

        // ③ 读不到 ViewType（Unknown）：才试 `Application.SlideShowWindows`。
        var appSsw = AppShowWindows(app);
        if (appSsw != IntPtr.Zero)
        {
            try { snapshot = ShowingFrom(appSsw, pres, total, key); return true; }
            finally { ComLate.Release(appSsw); }
        }
        return false;
    }

    /// <summary>从放映窗口对象读页号，供第 ① / ③ 条共用。</summary>
    private PptSnapshot ShowingFrom(IntPtr ssw, IntPtr pres, int total, string key)
    {
        int slide = 0, slideId = 0;
        var view = ComLate.GetObject(ssw, "View");
        if (view != IntPtr.Zero)
        {
            ComLate.TryGetInt(view, "CurrentShowPosition", out slide);
            slideId = ReadSlideId(pres, view, slide);
            ComLate.Release(view);
        }
        if (slide > 0) { _lastShowingSlide = slide; _viewUnreadable = false; }
        return new PptSnapshot
        {
            Connected = true, Showing = true, ShowStateKnown = true,
            Slide = slide, Total = total, SlideId = slideId, Key = key, FullName = _metaFull,
        };
    }

    /// <summary>`Application.SlideShowWindows.Item(1)`（WPS 的兼容读数）。
    /// **只在 ViewType 读不到时用**：WPS 退出放映后这里可能留着旧窗口。</summary>
    private static IntPtr AppShowWindows(IntPtr app)
    {
        if (app == IntPtr.Zero) return IntPtr.Zero;
        var ssws = ComLate.GetObject(app, "SlideShowWindows");
        if (ssws == IntPtr.Zero) return IntPtr.Zero;
        try
        {
            if (!ComLate.TryGetInt(ssws, "Count", out int count) || count <= 0) return IntPtr.Zero;
            return ComLate.GetObject1Int(ssws, "Item", 1);
        }
        finally { ComLate.Release(ssws); }
    }

    /// <summary>Name / FullName / Slides.Count：同一个 pres 下 1 秒最多读一次。</summary>
    private void EnsureMeta(IntPtr pres, out int total)
    {
        long now = Environment.TickCount64;
        if (pres == _metaPres && now < _metaUntilMs)
        {
            total = _metaTotal;
            return;
        }

        total = 0;
        ComLate.TryGetString(pres, "Name", out string name);
        ComLate.TryGetString(pres, "FullName", out string full);
        bool identityChanged = pres != _metaPres
            || !string.Equals(name, _metaName, StringComparison.Ordinal)
            || !string.Equals(full, _metaFull, StringComparison.Ordinal);
        if (identityChanged)
        {
            // 换了一份课件（或首读）：上一份的放映页号绝不能串到新课件。
            // 名字和路径都没变、只是对象指针换了（重连一次就会这样）不算换课件。
            if (name.Length == 0 || name != _metaName || full != _metaFull) _lastShowingSlide = 0;
            _idPres = IntPtr.Zero;
            _idUntilMs = 0;
        }
        _metaName = name;
        _metaFull = full;
        var slides = ComLate.GetObject(pres, "Slides");
        if (slides != IntPtr.Zero)
        {
            ComLate.TryGetInt(slides, "Count", out total);
            ComLate.Release(slides);
        }
        _metaPres = pres;
        _metaTotal = total;
        _metaUntilMs = now + 1000;
    }

    /// <summary>SlideID：同一 pres + 同一放映位置下 1 秒内不重读（换讲稿/换页会立即失效）。</summary>
    private int ReadSlideId(IntPtr pres, IntPtr view, int slide)
    {
        long now = Environment.TickCount64;
        if (pres == _idPres && slide == _idSlide && now < _idUntilMs) return _idSlideId;

        int slideId = 0;
        var slideObj = ComLate.GetObject(view, "Slide");
        if (slideObj != IntPtr.Zero)
        {
            ComLate.TryGetInt(slideObj, "SlideID", out slideId);
            ComLate.Release(slideObj);
        }
        if (slideId > 0)
        {
            _idPres = pres;
            _idSlide = slide;
            _idSlideId = slideId;
            _idUntilMs = now + 1000;
        }
        return slideId;
    }

    /// <summary>
    /// `ActivePresentation` 读空 = 旧连接已经没用了（WPS 文档关了 / 进程还吊着）。
    /// 立即放掉 `_app` 与启动时抱住的引用，再扫一次 ROT 找当前真正开着的实例；
    /// 1 秒最多一次，避免"只开了编辑器没开文稿"时每 200ms 扫一圈 ROT。
    /// </summary>
    private bool RecoverLostPresentation()
    {
        long now = Environment.TickCount64;
        if (now < _nextPresRecoverMs) return false;
        _nextPresRecoverMs = now + 1000;

        D("ActivePresentation 读空：放掉旧连接，重扫 ROT");
        PptLaunch.ReleaseHeldRefs();
        ComLate.Release(_app);
        _app = IntPtr.Zero;
        _appProgId = "";
        InvalidateCaches();

        var showWin = PptLaunch.FindShowWindow(out _, out var showHost);
        var prefer = showWin != IntPtr.Zero ? showHost : PptShowHost.None;
        _app = RotFindApplication(out _appProgId, prefer);
        if (_app == IntPtr.Zero) { _appProgId = ""; return false; }
        D($"重新连上：{_appProgId}");
        return true;
    }

    /// <summary>
    /// 当前实例有文稿但没在放映（例如 WPS 停在编辑态）时，每秒看一次 ROT：
    /// 若另一家 PowerPoint/WPS 正在全屏放映，立刻切过去——不能被未放映的那家挡住。
    /// </summary>
    /// <summary>
    /// `GetActiveObject` 兜底：PowerShell / 自动化拿过放映窗的那条实例，ROT 逐条扫
    /// 有时读不到 `SlideShowWindow`（WPS 12 实测）。返回优先级最高的一个；没有返回 0。
    /// </summary>
    private static IntPtr TryGetActiveObjectShow(out string progId, PptShowHost preferHost = PptShowHost.None)
    {
        progId = "";
        IntPtr best = IntPtr.Zero;
        int bestPriority = 0;
        PptShowHost bestHost = PptShowHost.None;
        string bestProgId = "";
        var showWin = PptLaunch.FindShowWindow(out _, out var activeShowHost);
        if (showWin == IntPtr.Zero) activeShowHost = PptShowHost.None;

        void Consider(string id, Guid clsid)
        {
            var disp = GetActiveObjectByClsid(clsid);
            if (disp == IntPtr.Zero) return;
            var candHost = ResolveAppHost(disp, id);
            if (preferHost != PptShowHost.None && candHost != preferHost)
            {
                ComLate.Release(disp);
                return;
            }
            int pr = PriorityOf(disp, candHost, activeShowHost);
            D($"GetActiveObject({id}) host={candHost} priority={pr}");
            bool take = pr > 0 && (best == IntPtr.Zero
                || ShouldPreferCandidate(pr, id, candHost, bestPriority, bestProgId, bestHost, preferHost));
            if (take)
            {
                if (best != IntPtr.Zero) ComLate.Release(best);
                best = disp;
                bestPriority = pr;
                bestHost = candHost;
                bestProgId = id;
            }
            else ComLate.Release(disp);
        }

        // WPS 兼容实例也可能注册微软 CLSID：取到对象后按实际窗口宿主过滤。
        Consider("PowerPoint.Application", PowerPointNativeClsid);
        foreach (var id in ProgIds)
        {
            if (CLSIDFromProgID(id, out var clsid) != 0 || clsid == Guid.Empty) continue;
            if (id.Equals("PowerPoint.Application", StringComparison.OrdinalIgnoreCase)) continue; // 已尝试原生 CLSID。
            var host = PptLaunch.HostOfProgId(id);
            if (preferHost != PptShowHost.None && host != preferHost) continue;
            Consider(id, clsid);
        }
        progId = bestProgId;
        return best;
    }

    private void TrySwitchToShowing(PptShowHost preferHost = PptShowHost.None)
    {
        long now = Environment.TickCount64;
        if (now < _nextRotRescanMs) return;
        _nextRotRescanMs = now + 1000;

        var showWin = PptLaunch.FindShowWindow(out _, out var activeShowHost);
        if (showWin == IntPtr.Zero) activeShowHost = PptShowHost.None;

        var found = RotFindApplication(out string progId, preferHost);
        if (found != IntPtr.Zero && preferHost != PptShowHost.None
            && ResolveAppHost(found, progId) != preferHost)
        {
            ComLate.Release(found);
            found = IntPtr.Zero;
        }
        int pr = found != IntPtr.Zero
            ? PriorityOf(found, ResolveAppHost(found, progId), activeShowHost)
            : 0;
        // WPS 12 把放映窗挂在**最后注册**的 KWPP 实例上，ROT 逐条扫却读不到
        // `SlideShowWindow`（2026-12-11 实测）。用 GetActiveObject 补一次：
        // 它拿的是最后注册的那个实例，正好是放映窗所在的那份。
        if (found == IntPtr.Zero || pr < 2)
        {
            if (found != IntPtr.Zero) { ComLate.Release(found); found = IntPtr.Zero; }
            found = TryGetActiveObjectShow(out progId, preferHost);
            if (found != IntPtr.Zero && preferHost != PptShowHost.None
                && ResolveAppHost(found, progId) != preferHost)
            {
                ComLate.Release(found);
                found = IntPtr.Zero;
            }
            pr = found != IntPtr.Zero
                ? PriorityOf(found, ResolveAppHost(found, progId), activeShowHost)
                : 0;
        }
        if (found == IntPtr.Zero) return;
        if (pr < 2) { ComLate.Release(found); return; }   // 不是"有放映窗"的
        D($"发现正在放映的实例（{progId}）：切换连接");
        ComLate.Release(_app);
        _app = found;
        _appProgId = progId;
        InvalidateCaches();
    }

    private void InvalidateCaches()
    {
        _metaPres = IntPtr.Zero; _metaUntilMs = 0;
        _idPres = IntPtr.Zero; _idUntilMs = 0;
        _lastShowingSlide = 0;
        _appHost = PptShowHost.None;
        _appHostUntilMs = 0;
    }

    public bool Next() => Step("Next", +1);
    public bool Prev() => Step("Previous", -1);

    private bool Step(string what, int step)
    {
        int from = _lastShowingSlide;
        bool ok = InvokeView(what);          // 里面可能重绑，会清页号
        if (!ok) return false;
        _blind.Moved(step);
        // 第几页读不到、只能靠按键翻页时，自己把页号跟上：不跟的话页码不动，
        // 上一页的批注就一直留在新画面上。读数一恢复就以真实页号为准。
        if (_viewUnreadable) _lastShowingSlide = FallbackSlide(Math.Max(1, Math.Max(1, from) + step), _metaTotal);
        return true;
    }

    public bool ExitShow() => InvokeView("Exit");

    /// <summary>跳到第 n 页（进度条松手时用）。越界由 PowerPoint 自己抛，我们吞掉。</summary>
    public bool GotoSlide(int slide)
    {
        CommandCalls++;
        bool ok = TryGotoCore(slide);
        if (!ok && ForceReacquireForCommand()) ok = TryGotoCore(slide);
        if (!ok)
        {
            CommandFailures++;
            LastCommandNote = $"GotoSlide({slide}) 失败";
            Console.WriteLine("[PPT] " + LastCommandNote);
            return false;
        }
        LastCommandNote = $"GotoSlide({slide}) 成功";
        return true;
    }

    private bool TryGotoCore(int slide)
    {
        ComLate.EnsureCom();
        try
        {
            if (_app == IntPtr.Zero || slide < 1) return false;
            var showWin = PptLaunch.FindShowWindow(out _, out var showHost);
            if (showWin != IntPtr.Zero
                && IsCrossHostConflict(CurrentAppHost(), showHost))
            {
                D("GotoSlide: 跨宿主冲突，先重绑再发命令");
                return false;
            }
            var pres = ComLate.GetObject(_app, "ActivePresentation");
            if (pres == IntPtr.Zero) return false;
            try
            {
                var ssw = ShowWindowOf(_app, pres);
                IntPtr view = IntPtr.Zero;
                if (ssw == IntPtr.Zero)
                {
                    if (ReadShowView(_app, out view, out _, out _) != ShowViewState.Showing) return false;
                }
                else
                {
                    try { view = ComLate.GetObject(ssw, "View"); }
                    finally { ComLate.Release(ssw); }
                }
                if (view == IntPtr.Zero) return false;
                // 带 ResetSlide = msoTrue：从页号面板跳回已播过的页时，动画会重新播放。
                try { return ComLate.Invoke2Int(view, "GotoSlide", slide, ComLate.MsoTrue); }
                finally { ComLate.Release(view); }
            }
            finally { ComLate.Release(pres); }
        }
        catch (Exception ex)
        {
            D($"GotoSlide({slide}) 异常：{ex.Message}");
            return false;
        }
    }

    /// <summary>Office 忙 / 拒绝调用：这类 HRESULT 值得隔一会儿重试，不是连接坏了。</summary>
    internal static bool IsPptBusyHr(int hr)
        => hr == unchecked((int)0x80010001) || hr == unchecked((int)0x8001010A);

    /// <summary>窗口消息兜底用：命令对应的按键（PageDown / PageUp / Esc）。</summary>
    internal static int NativeFallbackVk(string what) => what switch
    {
        "Next" => 0x22,       // PageDown
        "Previous" => 0x21,   // PageUp
        "Exit" => 0x1B,       // Esc
        _ => 0,
    };

    private enum InvokeOutcome { Ok, Busy, NoTarget, Failed }

    /// <summary>控制放映视图：Next / Previous / Exit。
    /// 2026-12-16 重写：COM 有回执、忙重试、目标失效强制重绑、仍失败用窗口消息兜底。</summary>
    private bool InvokeView(string what)
    {
        CommandCalls++;
        string detail = "";
        for (int attempt = 0; attempt < 2; attempt++)
        {
            InvokeOutcome outcome;
            int hr;
            try { outcome = InvokeViewCore(what, out hr, out detail); }
            catch (Exception ex)
            {
                hr = 0;
                detail = "异常：" + ex.Message;
                outcome = InvokeOutcome.Failed;
            }
            if (outcome == InvokeOutcome.Ok)
            {
                if (attempt > 0) Console.WriteLine($"[PPT] {what} 重连后成功（{detail}）");
                LastCommandNote = detail;
                return true;
            }
            if (outcome == InvokeOutcome.Busy && attempt == 0)
            {
                D($"InvokeView({what}): 忙（hr=0x{hr:X8}），60ms 后重试");
                System.Threading.Thread.Sleep(60);
                continue;
            }
            if (attempt == 0)
            {
                D($"InvokeView({what}): 第一次失败（{detail}），强制重绑");
                try
                {
                    var sw = PptLaunch.FindShowWindow(out _, out var showHost);
                    ForceReacquireForCommand(sw != IntPtr.Zero ? showHost : PptShowHost.None);
                }
                catch (Exception ex) { D($"InvokeView({what}): 强制重绑异常：{ex.Message}"); }
                continue;
            }
            break;
        }
        if (TryNativeFallback(what, out string note))
        {
            CommandFallbacks++;
            LastCommandNote = note;
            Console.WriteLine($"[PPT] 命令 {what} COM 未成功，已走窗口消息兜底：{note}");
            return true;
        }
        CommandFailures++;
        LastCommandNote = $"命令 {what} 失败：{detail}";
        Console.WriteLine("[PPT] " + LastCommandNote);
        return false;
    }

    private InvokeOutcome InvokeViewCore(string what, out int hr, out string detail)
    {
        hr = 0; detail = "";
        if (_app == IntPtr.Zero) { detail = "app 空"; return InvokeOutcome.NoTarget; }
        var showWin = PptLaunch.FindShowWindow(out _, out var showHost);
        var curHost = CurrentAppHost();
        if (showWin != IntPtr.Zero && IsCrossHostConflict(curHost, showHost))
        {
            detail = $"跨宿主冲突 COM={curHost} 放映窗={showHost}";
            return InvokeOutcome.NoTarget;
        }
        var pres = ComLate.GetObject(_app, "ActivePresentation");
        if (pres == IntPtr.Zero) { detail = "pres 空"; return InvokeOutcome.NoTarget; }
        try
        {
            var ssw = ShowWindowOf(_app, pres);
            if (ssw != IntPtr.Zero)
            {
                try
                {
                    var view = ComLate.GetObject(ssw, "View");
                    if (view == IntPtr.Zero) { detail = "view 空"; return InvokeOutcome.NoTarget; }
                    try
                    {
                        bool ok = ComLate.Invoke0Ex(view, what, out hr);
                        detail = ok ? "ssw.View" : $"ssw.View hr=0x{hr:X8}";
                        return ok ? InvokeOutcome.Ok : ClassifyOutcome(hr);
                    }
                    finally { ComLate.Release(view); }
                }
                finally { ComLate.Release(ssw); }
            }
            // WPS 12：没有 SlideShowWindow，但 ActiveWindow.View 能拿到。
            if (ReadShowView(_app, out var av, out _, out _) == ShowViewState.Showing)
            {
                try
                {
                    bool ok = ComLate.Invoke0Ex(av, what, out hr);
                    detail = ok ? "ActiveWindow.View" : $"ActiveWindow.View hr=0x{hr:X8}";
                    return ok ? InvokeOutcome.Ok : ClassifyOutcome(hr);
                }
                finally { ComLate.Release(av); }
            }
            detail = "ssw 空且 ActiveWindow 不在放映";
            return InvokeOutcome.NoTarget;
        }
        finally
        {
            ComLate.Release(pres);
        }
    }

    private static InvokeOutcome ClassifyOutcome(int hr)
        => IsPptBusyHr(hr) ? InvokeOutcome.Busy : InvokeOutcome.Failed;

    /// <summary>跨宿主：把连接切到屏幕上放映窗对应的宿主（失败时旧连接已释放）。</summary>
    private bool SwitchToHost(PptShowHost host)
    {
        if (host == PptShowHost.None) return false;
        ResetConnection();
        return ReconnectToHost(host);
    }

    /// <summary>命令前强制重绑；未指定偏好时以屏幕放映窗宿主为准，不接受冲突实例。</summary>
    private bool ForceReacquireForCommand(PptShowHost preferHost = PptShowHost.None)
    {
        ResetConnection();
        if (preferHost == PptShowHost.None)
        {
            var show = PptLaunch.FindShowWindow(out _, out var showHost);
            if (show != IntPtr.Zero && showHost != PptShowHost.None) preferHost = showHost;
        }
        return ReconnectToHost(preferHost);
    }

    private void ResetConnection()
    {
        PptLaunch.ReleaseHeldRefs();
        ComLate.Release(_app);
        _app = IntPtr.Zero;
        _appProgId = "";
        InvalidateCaches();
    }

    private bool ReconnectToHost(PptShowHost preferHost)
    {
        var app = RotFindApplication(out string progId, preferHost);
        if (app != IntPtr.Zero)
        {
            var host = ResolveAppHost(app, progId);
            if (preferHost == PptShowHost.None || host == preferHost)
            {
                _app = app;
                _appProgId = progId;
                D($"命令重绑成功：ROT {progId}（宿主 {host}）");
                return true;
            }
            ComLate.Release(app);
        }
        if (TryAttachActiveObject(preferHost))
        {
            D($"命令重绑成功：GetActiveObject（宿主 {preferHost}）");
            return true;
        }
        if (preferHost == PptShowHost.Office)
        {
            if (TryAttachFromShowProcess()) return true;
            if (TryAttachByClsid(PowerPointNativeClsid, "PowerPoint.Application", PptShowHost.Office))
                return true;
            return TryAttach("PowerPoint.Application", PptShowHost.Office);
        }
        if (preferHost == PptShowHost.Wps)
            return TryAttach("KWPP.Application", PptShowHost.Wps);
        bool showOnScreen = PptLaunch.FindShowWindow(out uint showPid, out _) != IntPtr.Zero
                            && PptLaunch.IsPptShowProcess(showPid);
        if ((showOnScreen || ProcRunning("wpp") || ProcRunning("wps"))
            && TryAttach("KWPP.Application", PptShowHost.Wps)) return true;
        if (showOnScreen || ProcRunning("POWERPNT"))
        {
            if (TryAttachByClsid(PowerPointNativeClsid, "PowerPoint.Application", PptShowHost.Office))
                return true;
            if (TryAttach("PowerPoint.Application", PptShowHost.Office)) return true;
        }
        return false;
    }

    /// <summary>不经过登记表，直接向正在放映的 PowerPoint 进程的窗口要对象（见 PptHostProbe）。</summary>
    private bool TryAttachFromShowProcess()
    {
        if (PptLaunch.FindShowWindow(out uint pid, out var host) == IntPtr.Zero
            || host != PptShowHost.Office) return false;
        var app = PptHostProbe.AppFromProcessWindows(pid);
        if (app == IntPtr.Zero) return false;
        if (TryAcceptActiveObject(app, "PowerPoint.Application", PptShowHost.Office)) return true;
        ComLate.Release(app);
        return false;
    }

    private bool TryNativeFallback(string what, out string detail)
    {
        detail = "";
        int vk = NativeFallbackVk(what);
        if (vk == 0) { detail = "无对应按键"; return false; }
        var show = PptLaunch.FindShowWindow(out uint pid, out _);
        if (show == IntPtr.Zero || !PptLaunch.IsPptShowProcess(pid))
        {
            detail = "找不到放映窗";
            return false;
        }
        bool ok = PostKeyToWindow(show, vk);
        detail = ok ? $"show=0x{show.ToInt64():X} vk=0x{vk:X2}" : $"PostMessage 失败 show=0x{show.ToInt64():X}";
        return ok;
    }

    /// <summary>直接给放映窗投一记 WM_KEYDOWN + WM_KEYUP（不依赖前台窗口，也不会反触全局热键）。</summary>
    internal static bool PostKeyToWindow(IntPtr hWnd, int vk)
    {
        if (hWnd == IntPtr.Zero || vk == 0) return false;
        uint scan = Native.MapVirtualKeyW((uint)vk, 0) & 0xFF;
        var down = new IntPtr(1L | ((long)scan << 16));
        var up = new IntPtr(0xC0000001L | ((long)scan << 16));
        bool kd = Native.PostMessage(hWnd, (uint)Native.WM_KEYDOWN, new IntPtr(vk), down);
        bool ku = Native.PostMessage(hWnd, (uint)Native.WM_KEYUP, new IntPtr(vk), up);
        return kd && ku;
    }

    /// <summary>拿到 PowerPoint.Application（缓存；缓存失效时重新扫 ROT）。</summary>
    private IntPtr EnsureApp()
    {
        if (_app != IntPtr.Zero)
        {
            // 探活：随便读一个便宜属性。
            if (ComLate.TryGetString(_app, "Name", out _)) return _app;
            ComLate.Release(_app);
            _app = IntPtr.Zero;
            _appProgId = "";
            InvalidateCaches();
        }

        var showWin = PptLaunch.FindShowWindow(out _, out var showHost);
        var prefer = showWin != IntPtr.Zero ? showHost : PptShowHost.None;
        _app = RotFindApplication(out _appProgId, prefer);
        if (_app == IntPtr.Zero && TryAttachActiveObject(prefer)) return _app;
        return _app;
    }

    /// <summary>
    /// `GetActiveObject` 直连：ROT 枚举在部分机器上会失败（2026-12-11 本机实测
    /// `EnumRunning` 读空，但 PowerShell 的 GetActiveObject 正常）。这条和 PowerShell
    /// 走的是同一个 API，能拿到正在运行的那家；Office 优先走原生 CLSID 防劫持。
    /// </summary>
    private bool TryAttachActiveObject(PptShowHost preferHost = PptShowHost.None)
    {
        var native = GetActiveObjectByClsid(PowerPointNativeClsid);
        if (native != IntPtr.Zero)
        {
            if (TryAcceptActiveObject(native, "PowerPoint.Application", preferHost)) return true;
            ComLate.Release(native);
        }
        foreach (var id in ProgIds)
        {
            if (CLSIDFromProgID(id, out var clsid) != 0 || clsid == Guid.Empty) continue;
            if (id.Equals("PowerPoint.Application", StringComparison.OrdinalIgnoreCase)) continue; // 已尝试原生 CLSID。
            var host = PptLaunch.HostOfProgId(id);
            if (preferHost != PptShowHost.None && host != preferHost) continue;
            var disp = GetActiveObjectByClsid(clsid);
            if (disp == IntPtr.Zero) continue;
            if (TryAcceptActiveObject(disp, id, preferHost)) return true;
            ComLate.Release(disp);
        }
        return false;
    }

    private bool TryAcceptActiveObject(IntPtr disp, string progId, PptShowHost preferHost)
    {
        var host = ResolveAppHost(disp, progId);
        if (preferHost != PptShowHost.None && host != preferHost) return false;
        var chk = ComLate.GetObject(disp, "ActivePresentation");
        if (chk == IntPtr.Zero) return false;
        ComLate.Release(chk);
        _app = disp;
        _appProgId = progId;
        D($"GetActiveObject 直连成功：{progId}（宿主 {host}）");
        return true;
    }

    // =====================================================================
    //  连接自愈（2026-10-09 真机实测所加，见文件头）
    //
    //  症状：WPS 无窗放映期间前台被抢走一次（如从穿透切回批注），老连接上
    //  `ActivePresentation` 永久读空——放映还在、条却不回来；且此时**新连接也被
    //  读空**，直到把启动时抱着的 WPS 引用放掉才恢复（实测）。
    //
    //  所以重连做三件事：①放掉 PptLaunch 抱着的引用；②扔了旧连接；
    //  ③按 KWPP 优先重建（按"进程在跑"过滤，不给纯 Office 机器白拉 WPS）。
    //  只在"放映窗还在屏幕上"时做（真没在放就别白建对象），1 秒最多一次；
    //  **每次尝试都会重来**（就算失败也允许下一次再试——断线期恰恰要反复敲）。
    // =====================================================================
    private bool TryReconnect()
    {
        long now = Environment.TickCount64;
        if (now < _nextHealMs) return false;
        _nextHealMs = now + 1000;

        var show = PptLaunch.FindShowWindow(out _, out var showHost);
        if (show == IntPtr.Zero) return false;   // 放映窗都不在 = 真没在放
        D($"连接失效但放映窗还在（宿主 {showHost}）：重连");

        // **先连系统里已经在跑的那一家**：ROT 扫描不经过注册表，不会被 WPS 的
        // `PowerPoint.Application` 劫持带偏（先开 WPS 再关、再开 PowerPoint 的场景）。
        // 具体顺序与失败分支见 ForceReacquireForCommand（命令链共用同一条重绑）。
        return ForceReacquireForCommand(showHost);
    }

    /// <summary>重连一家：建对象 + 核宿主 + 试读 ActivePresentation；读得到才认。</summary>
    private bool TryAttach(string progId, PptShowHost expectHost = PptShowHost.None)
    {
        if (!ComLate.CreateFromProgId(progId, out var a) || a == IntPtr.Zero) return false;
        return FinishAttach(a, progId, expectHost);
    }

    /// <summary>按原生 CLSID 建对象（绕开被劫持的 PowerPoint.Application ProgID）。</summary>
    private bool TryAttachByClsid(Guid clsid, string progId, PptShowHost expectHost)
    {
        if (clsid == Guid.Empty) return false;
        var iid = IID_IDispatch;
        int hr = CoCreateInstance(ref clsid, IntPtr.Zero, ClsctxLocalServer, ref iid, out var a);
        if (hr != 0 || a == IntPtr.Zero) return false;
        return FinishAttach(a, progId, expectHost);
    }

    /// <summary>
    /// 校验实例宿主后再读取 ActivePresentation。**不拿 Application.Name 一票否决**：
    /// WPS 的 KWPP 对象也可能自称 "Microsoft PowerPoint"，以前这样会把正确的 WPS 连接扔掉；
    /// 名字该占多少分量由 <see cref="ResolveAppHost"/> 统一定。
    /// </summary>
    private bool FinishAttach(IntPtr a, string progId, PptShowHost expectHost)
    {
        var host = ResolveAppHost(a, progId);
        if (expectHost != PptShowHost.None && host != expectHost)
        {
            ComLate.Release(a);
            return false;
        }
        var chk = ComLate.GetObject(a, "ActivePresentation");
        if (chk != IntPtr.Zero)
        {
            ComLate.Release(chk);
            _app = a;
            _appProgId = progId;
            D($"重连成功：{progId}（宿主 {host}）");
            return true;
        }
        ComLate.Release(a);
        return false;
    }

    private static bool ProcRunning(string name)
    {
        try { return Process.GetProcessesByName(name).Length > 0; }
        catch { return false; }
    }

    /// <summary>
    /// ROT 同优先级的 tie-break：**优先 WPS 本体（KWPP/WPP）**——别选
    /// PowerPoint 兼容劫持那个，它在前台被抢一次后会永久读空（见文件头）。
    /// </summary>
    private static bool PreferTie(string newPid, string curPid)
    {
        if (string.IsNullOrEmpty(newPid) || string.IsNullOrEmpty(curPid)) return false;
        static bool IsWpsNative(string p) =>
            p.StartsWith("KWPP", StringComparison.OrdinalIgnoreCase)
            || p.StartsWith("WPP", StringComparison.OrdinalIgnoreCase);
        return IsWpsNative(newPid) && !IsWpsNative(curPid);
    }

    // -------------------------------------------------------------------------------
    //  ROT 扫描（和原版同一套优先级：ActivePresentation=1 ＜ 有 SlideShowWindow=2
    //  ＜ 放映窗口是前台=3）。所有接口指针手工 Release。
    // -------------------------------------------------------------------------------

    private static unsafe IntPtr RotFindApplication(out string progId, PptShowHost preferHost = PptShowHost.None)
    {
        progId = "";
        IntPtr best = IntPtr.Zero;
        int bestPriority = 0;
        string bestProgId = "";
        PptShowHost bestHost = PptShowHost.None;
        var showWin = PptLaunch.FindShowWindow(out _, out var activeShowHost);
        if (showWin == IntPtr.Zero) activeShowHost = PptShowHost.None;

        if (ComLate.GetRot(out var rot) != 0 || rot == IntPtr.Zero) return IntPtr.Zero;
        D($"GetRot ok rot={rot != IntPtr.Zero}");
        try
        {
            if (ComLate.RotEnumRunning(rot, out var penum) != 0 || penum == IntPtr.Zero) return IntPtr.Zero;
            D($"EnumRunning ok enum={penum != IntPtr.Zero}");
            try
            {
                IntPtr moniker = IntPtr.Zero;
                while (ComLate.EnumNext(penum, &moniker, out uint fetched) == 0 && fetched == 1)
                {
                    IntPtr bindCtx = IntPtr.Zero, com = IntPtr.Zero;
                    try
                    {
                        if (ComLate.CreateBindCtx(out bindCtx) != 0) { D("  CreateBindCtx 失败"); continue; }
                        string display = "";
                        int dhr = ComLate.GetDisplayName(moniker, bindCtx, out var psz);
                        if (dhr == 0 && psz != IntPtr.Zero)
                        {
                            display = Marshal.PtrToStringUni(psz) ?? "";
                            Marshal.FreeCoTaskMem(psz);
                        }
                        D($"  GetDisplayName hr=0x{dhr:X8} display=\"{display}\"");
                        if (display.Length == 0) continue;

                        bool isApp = IsAppMoniker(display, out string pid);
                        bool isFile = LooksLikePresentation(display);
                        D($"  moniker \"{display}\" app={isApp} file={isFile}");
                        if (!isApp && !isFile) continue;

                        if (ComLate.RotGetObject(rot, moniker, out com) != 0 || com == IntPtr.Zero) continue;

                        IntPtr app;
                        var disp = ComLate.QiDispatch(com);      // ROT 里给的是 IUnknown
                        if (disp == IntPtr.Zero) { D("    QI IDispatch 失败"); continue; }
                        D("    取到对象 + QI IDispatch");
                        if (isApp)
                        {
                            app = disp;
                        }
                        else
                        {
                            // 文件 moniker：先看**这个 Presentation 自己**有没有放映窗。
                            // WPS 手动打开时，放映窗挂在文件 moniker 的 Presentation 上，
                            // 反查 Application 再读 ActivePresentation 会丢掉它。
                            var fssw = ComLate.GetObject(disp, "SlideShowWindow");
                            D($"    文件 moniker SlideShowWindow={(fssw != IntPtr.Zero)}");
                            if (fssw != IntPtr.Zero) ComLate.Release(fssw);
                            // 文件 moniker：从 Presentation 反查 Application。
                            app = ComLate.GetObject(disp, "Application");
                            ComLate.Release(disp);
                        }
                        if (app == IntPtr.Zero) continue;

                        string candProgId = pid ?? "";
                        var candHost = ResolveAppHost(app, candProgId);
                        if (preferHost != PptShowHost.None && candHost != preferHost)
                        {
                            D($"    宿主 {candHost} 不符合偏好 {preferHost}，跳过");
                            ComLate.Release(app);
                            continue;
                        }
                        int priority = PriorityOf(app, candHost, activeShowHost);
                        D($"    优先级={priority} 宿主={candHost}");
                        bool take = priority > 0 && (best == IntPtr.Zero
                            || ShouldPreferCandidate(priority, candProgId, candHost,
                                bestPriority, bestProgId, bestHost, preferHost));
                        if (take)
                        {
                            if (best != IntPtr.Zero) ComLate.Release(best);
                            best = app;
                            bestPriority = priority;
                            bestProgId = candProgId;
                            bestHost = candHost;
                        }
                        else
                        {
                            ComLate.Release(app);
                        }
                    }
                    catch { /* 有意忽略：失败不影响主流程（ADR-005 D5） */ }
                    finally
                    {
                        if (com != IntPtr.Zero) ComLate.Release(com);
                        if (bindCtx != IntPtr.Zero) ComLate.Release(bindCtx);
                        if (moniker != IntPtr.Zero) ComLate.Release(moniker);
                        moniker = IntPtr.Zero;
                    }
                }
            }
            finally { ComLate.Release(penum); }
        }
        finally { ComLate.Release(rot); }
        progId = bestProgId;
        D($"扫描结束: bestPriority={bestPriority} progId=\"{progId}\"");
        return best;
    }

    /// <summary>微软 PowerPoint 原生 Application CLSID（`!{CLSID}` 形态）。</summary>
    private const string PowerPointNativeMoniker = "!{91493441-5A91-11CF-8700-00AA0060263B}";

    /// <summary>这个名字是不是"某个 PPT 应用实例"的 moniker（!{CLSID}）。</summary>
    internal static bool IsAppMoniker(string display, out string progId)
    {
        progId = null;
        // **微软 PowerPoint 原生 CLSID 硬编码**（2026-11-23）：WPS 装过以后常把
        // `PowerPoint.Application` 的注册表指向自己；按 ProgID 反查 CLSID 就认不出
        // 已经开着的微软 PowerPoint（症状：先开 WPS 再关、再开 PowerPoint，条不来）。
        if (string.Equals(display, PowerPointNativeMoniker, StringComparison.OrdinalIgnoreCase))
        {
            progId = "PowerPoint.Application";
            return true;
        }
        foreach (var id in ProgIds)
        {
            try
            {
                if (CLSIDFromProgID(id, out Guid clsid) != 0 || clsid == Guid.Empty) continue;
                // 被 WPS 劫持的 PowerPoint.Application 注册表条目不算 Office 原生实例：
                // 跳过它，让同一 CLSID 后面按 KWPP 匹配成 Wps，避免宿主被 ProgID 误标。
                if (id.Equals("PowerPoint.Application", StringComparison.OrdinalIgnoreCase)
                    && clsid != PowerPointNativeClsid) continue;
                string want = "!" + clsid.ToString("B").ToUpperInvariant();
                if (string.Equals(display, want, StringComparison.OrdinalIgnoreCase))
                {
                    progId = id;
                    return true;
                }
            }
            catch { /* 有意忽略：失败不影响主流程（ADR-005 D5） */ }
        }
        return false;
    }

    /// <summary>显示器名字像不像一个演示文稿文件（参考 Inkeys 的扩展名清单）。</summary>
    private static bool LooksLikePresentation(string display)
    {
        string[] exts = { ".pptx", ".pptm", ".ppt", ".ppsx", ".ppsm", ".pps", ".potx", ".potm", ".pot", ".dps", ".dpt" };
        string lower = display.ToLowerInvariant();
        foreach (var e in exts) if (lower.Contains(e)) return true;
        return false;
    }

    /// <summary>优先级：能读到 ActivePresentation 记 1；有放映窗口记 2；放映窗口在前台记 3。</summary>
    private static int PriorityOf(IntPtr app, PptShowHost appHost, PptShowHost activeShowHost)
    {
        try
        {
            var pres = ComLate.GetObject(app, "ActivePresentation");
            if (pres == IntPtr.Zero) return 0;
            try
            {
                // 跨宿主：屏幕上的放映窗属于别家，这个后台壳的残留 ViewType=9 / 旧窗口
                // 绝不能再被当成"在放映"（否则 WPS 残留会压过前台 PowerPoint 放映）。
                if (IsCrossHostConflict(appHost, activeShowHost)) return 1;
                // 只认权威读数，**不碰 `Application.SlideShowWindows`**：
                // WPS 退出放映后那个集合里还会留着旧窗口，用它会把"已退出"判成"还在放"。
                var ssw = ComLate.GetObject(pres, "SlideShowWindow");
                if (ssw == IntPtr.Zero)
                {
                    var vs = ReadShowView(app, out var av, out _, out _);
                    if (vs == ShowViewState.Showing)
                    {
                        ComLate.Release(av);
                        // 同 ReadSnapshot：ViewType=9 但放映窗没了 / 属于别家 = 残留，不算放映。
                        return HostMatches(appHost, activeShowHost) ? 2 : 1;
                    }
                    return 1;
                }
                try
                {
                    if (ComLate.TryGetWindowHandle(ssw, out var hwnd)
                        && Native.GetForegroundWindow() == hwnd)
                        return 3;
                    return 2;
                }
                finally { ComLate.Release(ssw); }
            }
            finally { ComLate.Release(pres); }
        }
        catch { return 0; }
    }

    /// <summary>
    /// 演示文稿的稳定标识 = 名字 + 完整路径的哈希（不带页数：页数会变，插一页就换目录）。
    /// </summary>
    private static string MakeKey(string name, string full)
    {
        string basis = string.IsNullOrEmpty(full) ? name : full;
        uint h = 2166136261u;
        foreach (char c in basis) { h ^= (byte)c; h *= 16777619u; }   // FNV-1a，够用就行
        return $"{name}_{h:x8}";
    }

    // ---- 只留一个纯 Win32 的 P/Invoke（CLSID 查询是 blittable 的，AOT 直接支持）----

    [DllImport("ole32.dll", CharSet = CharSet.Unicode)]
    private static extern int CLSIDFromProgID(string lpszProgID, out Guid pclsid);

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext,
        ref Guid riid, out IntPtr ppv);

    [DllImport("oleaut32.dll")]
    private static extern int GetActiveObject(ref Guid rclsid, IntPtr pvReserved, out IntPtr ppunk);
}
