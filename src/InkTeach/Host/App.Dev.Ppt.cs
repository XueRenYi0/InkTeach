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

internal sealed partial class App
{
    /// <summary>
    /// `--boardbgshow &lt;menu.bmp&gt; &lt;flyout.bmp&gt;`：白板 ☰ 菜单 + 「白板背景…」二级浮层出图。
    /// 走离屏浮动层渲染，不依赖桌面截图（本机 ScreenProbe 拍不到 DirectComposition 覆盖层）。
    /// </summary>
    private void BoardBgShow(string menuPath, string flyoutPath)
    {
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        ResetPptBarPosForTest();
        SetBoardFromUi(true);
        SetBoardColorFromUi(InkPalette.BoardPresets[0].Color);
        SetBoardPatternFromUi(3, 40f);   // 点阵，能看出底纹菜单
        SettleFrames(300);

        OpenPptMenuForTest(boardBg: false);
        SettleFrames(200);
        var box1 = PptBarRect();
        if (PptMenuOpen)
        {
            PptMenuRect(out var m1);
            box1.Add(m1.MinX, m1.MinY); box1.Add(m1.MaxX, m1.MaxY);
        }
        bool ok1 = OffscreenFloatingShot(menuPath, box1);
        Console.WriteLine($"白板菜单：写出={ok1} {menuPath}");

        OpenPptMenuForTest(boardBg: true);
        SettleFrames(200);
        var box2 = PptBarRect();
        if (PptMenuOpen)
        {
            PptMenuRect(out var m2);
            box2.Add(m2.MinX, m2.MinY); box2.Add(m2.MaxX, m2.MaxY);
        }
        if (PptMenuOpen && PptBoardBgOpen)
        {
            PptBoardBgRect(out var bg);
            box2.Add(bg.MinX, bg.MinY); box2.Add(bg.MaxX, bg.MaxY);
        }
        bool ok2 = OffscreenFloatingShot(flyoutPath, box2);
        Console.WriteLine($"白板背景浮层：写出={ok2} {flyoutPath}");
        ExitCode = ok1 && ok2 ? 0 : 1;
        _quit = true;
    }

    private void PptShow(string path)
    {
        if (path == null)
        {
            Console.WriteLine("  用法：--pptshow <图.bmp> [--panel] [--menu] [--boardbg] [--ink] [--wide] [--pass]");
            _quit = true;
            return;
        }

        // 颜色与投影是界面推给引擎的（见 IUiHost.SetFloatingTheme）——
        // 不挂界面拿到的是 UiTheme.Default 那套兜底，出的图就不是产品里的样子。
        var argv = Environment.GetCommandLineArgs();
        PanelShowProfileHelper.ApplyDataDirOverride();
        SetUiFactory(() => new InkUi.FullUi());
        if (CurrentUi is InkUi.FullUi shotUi)
            shotUi.SetDarkForTest(argv.Contains("--dark"));

        PreparePptShowScene(argv);

        // `--pass`：诊断用——打开穿透，让"接输入小窗"铺上（代码注释说它是 1/255 的灰、
        // 肉眼看不见；这个开关就是拿来核对"到底看不看得见"的）。
        if (argv.Contains("--pass"))
        {
            SetPassThroughFromUi(true);
            SettleFrames(150);
        }

        var bar = PptBarRect();
        float midY = (bar.MinY + bar.MaxY) * 0.5f;
        var pageCell = PptBar.MidCell(bar, UiUnit);
        float pageX = (pageCell.MinX + pageCell.MaxX) * 0.5f;
        var menuCell = PptBar.MenuCell(bar, UiUnit);
        float menuX = (menuCell.MinX + menuCell.MaxX) * 0.5f;

        if (argv.Contains("--boardbg"))
        {
            // 白板 + ☰ + 二级「白板背景…」浮层（设计验收用）
            SetBoardFromUi(true);
            SettleFrames(150);
            OpenPptMenuForTest(boardBg: true);
        }
        else if (argv.Contains("--menu"))
        {
            PptBarPointerDown(menuX, midY);     // 2026-11-15：菜单在 ☰ 上（按下即开）
        }
        else if (argv.Contains("--panel"))
        {
            PptBarPointerDown(pageX, midY);     // 点页码 → 页号面板（直接开）
            PptBarPointerUp(pageX, midY);
        }
        else
        {
            // 悬停在**页码格**上：它才是条上的主角（点它出页号面板），顺便把悬停高亮
            // 出进图里——用户 2026-09-26 指出过"页码那里没有悬停指示"，这条图就是给那件事看的。
            if (!argv.Contains("--clean"))
                PptBarPointerMove(pageX, midY);
        }
        SettleFrames(200);

        // `--focus`：进聚焦（放大镜亮起来），出图核对按钮的激活态。
        if (argv.Contains("--focus")) { ToggleFocus(); SettleFrames(200); }

        // 截图范围 = 这一刻要拍的东西（条 ∪ 面板 ∪ 菜单 ∪ 首次引导）
        var box = PptBarRect();
        if (PptPagePanelOpen) { PptPanelRect(out var p); box.Add(p.MinX, p.MinY); box.Add(p.MaxX, p.MaxY); }
        if (PptMenuOpen || PptHintVisible) { PptMenuRect(out var m); box.Add(m.MinX, m.MinY); box.Add(m.MaxX, m.MaxY); }
        if (PptMenuOpen && PptBoardBgOpen) { PptBoardBgRect(out var bg); box.Add(bg.MinX, bg.MinY); box.Add(bg.MaxX, bg.MaxY); }
        if (argv.Contains("--edges"))
        {
            var el = PageEdgeGroupRect(true);
            var er = PageEdgeGroupRect(false);
            if (!el.IsEmpty) { box.Add(el.MinX, el.MinY); box.Add(el.MaxX, el.MaxY); }
            if (!er.IsEmpty) { box.Add(er.MinX, er.MinY); box.Add(er.MaxX, er.MaxY); }
        }

        // `--offscreen`：不抓桌面，直接离屏画浮动层（含主条外面的「结束放映」尾按钮）。
        // 用户 2026-12-13：验收优先离屏出图，不要长时间占用屏幕。
        if (argv.Contains("--offscreen"))
        {
            if (argv.Contains("--only"))
            {
                bool okOnly = OffscreenFloatingShot(path, box);
                Console.WriteLine(okOnly ? $"  已离屏出图 {path}" : "  离屏出图失败");
                ExitCode = okOnly ? 0 : 1;
            }
            else PptOffscreenShot(path, box);
            _quit = true;
            return;
        }
        float pad = argv.Contains("--wide") ? 160f : 24f;   // --wide：出图带上一圈周围，查"条外面有什么"
        int sx = (int)Math.Max(_virtualX, box.MinX - pad);
        int sy = (int)Math.Max(_virtualY, box.MinY - pad);
        int sw = (int)Math.Min(_virtualX + _virtualW - sx, box.MaxX - box.MinX + pad * 2);
        int sh = (int)Math.Min(_virtualY + _virtualH - sy, box.MaxY - box.MinY + pad * 2);
        bool ok = ScreenProbe.SaveBmp(path, sx, sy, sw, sh);
        Console.WriteLine(ok ? $"  已保存 {path}（{sw}×{sh}）" : "  截屏失败");
        _quit = true;
    }

    /// <summary>--pptshow 场景准备：PDF 文档 / PPT 放映、统一位置、可选的示例墨迹。</summary>
    private void PreparePptShowScene(string[] argv)
    {
        bool docShot = argv.Contains("--pdf");
        if (docShot)
        {
            if (DocView.IsOpen) CloseDocument();
            BoardOn = false;
            Tool = Tool.Pen;
            Host.Commands.SetTool(Tool.Pen);
            var specs = new List<DocPages.Spec>();
            for (int i = 0; i < 3; i++)
                specs.Add(new DocPages.Spec
                {
                    Kind = 0, Source = "示范讲义.png", SourceIndex = i,
                    OutW = 1400, OutH = 1980,
                });
            DocPageWorker = false;
            DocView.UseWorker = false;
            StartDocViewForTest(specs, "示范讲义.pdf", "p3shot-pdf");
            DocView.Generator = sp => FakeDocPageBgra(sp.OutW, sp.OutH, 246, 246, 248);
            SettleFrames(500);
        }
        else
        {
            var fake = new PptFakeSource { Showing = true, Slide = 3, SlideId = 258, Total = 12, Key = "摆样" };
            AttachPptSource(fake, watch: false);
            ResetPptBarPosForTest();            // 从默认位置（左下角）起，出的图才是"第一眼"的样子
            StepPpt();
            SettleFrames(150);
            // 引导那一行字**每次进放映都会出现**（2026-09-27 起），而它和菜单长在同一处、
            // 会互相压着看不清——所以除了专门出它的 `--hint`，其余出图一律把它按下去。
            // ⚠ 必须压在 `StepPpt()` **之后**：进放映那一刻它才被点起来，压早了没用。
            if (!argv.Contains("--hint")) PptHintSuppressForTest();
        }
        int posAt = Array.IndexOf(argv, "--pos");
        if (posAt >= 0 && posAt + 1 < argv.Length
            && UiBarLayout.TryParsePageBarPosition(argv[posAt + 1], out var pageBarPos))
        {
            Host.Commands.SetPageBarPosition(pageBarPos);
            SettleFrames(180);
        }

        // `--ink`：给当前页铺三笔（一长一短一点）——「回放本页墨迹」那一项
        // 亮不亮、右侧"N 笔"对不对，出图时一眼就能看到。
        if (argv.Contains("--ink"))
        {
            var s1 = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                Color = new Color4(0.90f, 0.20f, 0.20f, 1f), Width = 8f,
            };
            for (int k = 0; k <= 4; k++)
                s1.AddPoint(300f + 320f * k / 4f, 300f + 40f * k, 0.3f + 0.1f * k, k * 200f);
            Doc.AddStroke(s1);
            var s2 = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                Color = new Color4(0.13f, 0.45f, 0.90f, 1f), Width = 8f,
            };
            for (int k = 0; k <= 4; k++)
                s2.AddPoint(320f + 280f * k / 4f, 560f - 30f * k, 0.4f + 0.1f * k, 1200f + k * 180f);
            Doc.AddStroke(s2);
            var dot = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                Color = new Color4(0.15f, 0.65f, 0.35f, 1f), Width = 8f,
            };
            dot.AddPoint(780f, 420f, 0.8f, 2200f);
            Doc.AddStroke(dot);
            SettleFrames(120);
        }
    }

    /// <summary>`--pptshow --offscreen`：离屏画浮动层（含主条外面的尾按钮），不抓桌面。</summary>
    private void PptOffscreenShot(string path, RectF box)
    {
        if (CurrentUi != null)
        {
            var uiBox = CurrentUi.QueryBounds();
            box.Add(uiBox.MinX, uiBox.MinY);
            box.Add(uiBox.MaxX, uiBox.MaxY);
        }
        bool ok = OffscreenFloatingShot(path, box);
        Console.WriteLine(ok ? $"  已离屏出图 {path}" : "  离屏出图失败");
    }

    /// <summary>
    /// `--pptprobe [秒]`：**真机连接探针**（用户在自己的机器上跑一次就知道通不通）。
    ///
    /// 为什么只能这样验：我这边没有 PowerPoint / WPS 环境，产品那条 COM 连接
    /// 没法在自检里跑（自检也不该去碰它——`StartPptLink` 在自检模式下直接返回）。
    /// 这条命令每秒问一次"现在连上谁了、在不在放映、第几页"，把答案打出来。
    ///
    /// 用法（老师的机器上）：
    ///   ① 跑 `InkTeach.exe --pptprobe 20`；
    ///   ② 趁这 20 秒打开一个 PPT，按 F5 放映、翻两页（WPS 演示也一样试一次）；
    ///   ③ 看输出：放映中应当从 False 变 True、页码跟着翻页变、SlideID 是个大整数。
    /// 三条都对 = 连接层在这台机器上没问题（WPS 也照这条走，它就是给国产办公套件铺的路）。
    /// </summary>
    private void PptProbe(double seconds)
    {
        Console.WriteLine();
        Console.WriteLine("=== PPT 连接探针 ===");
        Console.WriteLine($"  接下来 {seconds:F0} 秒里，请去打开一个 PPT 并按 F5 放映、翻两页；");
        Console.WriteLine("  WPS 演示也一样试一次（这条探针就是用来分清哪家的 Office 能连上的）。");
        Console.WriteLine();

        // `--pptcmd`：连接上之后真的按一下 Next / Prev / GotoSlide，看页码跟不跟着动
        //（这条路径走的是 IDispatch::Invoke，和只读属性不是同一条调用）。
        var argv = Environment.GetCommandLineArgs();
        bool cmdTest = Array.Exists(argv, a => a == "--pptcmd" || a == "--pptexit" || a == "--pptfallback" || a == "--pptfallexit");
        bool exitTest = Array.Exists(argv, a => a == "--pptexit" || a == "--pptfallexit");
        bool escapeExit = Array.Exists(argv, a => a == "--pptfallexit");
        bool fallbackKeys = Array.Exists(argv, a => a == "--pptfallback");
        bool cmdDone = !cmdTest;

        var showHwnd = PptLaunch.FindShowWindow(out uint showPid);
        Console.WriteLine($"  [环境] wpp={System.Diagnostics.Process.GetProcessesByName("wpp").Length} "
                        + $"POWERPNT={System.Diagnostics.Process.GetProcessesByName("POWERPNT").Length} "
                        + $"放映窗=0x{showHwnd.ToInt64():X} pid={showPid} "
                        + $"是PPT进程={PptLaunch.IsPptShowProcess(showPid)} 调试={PptComSource.Debug}");
        var src = new PptComSource();
        int connectedSamples = 0, showingSamples = 0;
        double t0 = NowMs;
        string lastLine = "";
        while (NowMs - t0 < seconds * 1000)
        {
            var s = src.Poll();
            if (s.Connected) connectedSamples++;
            if (s.Showing) showingSamples++;
            string line = $"  连上={s.Connected}  放映中={s.Showing}  第 {s.Slide}/{s.Total} 页  "
                        + $"SlideID={s.SlideId}  标识={s.Key}";
            if (line != lastLine) { Console.WriteLine(line); lastLine = line; }

            if (!cmdDone && s.Showing && NowMs - t0 > 1500)
            {
                PptProbeCommandSuite(src, s, exitTest, fallbackKeys, escapeExit);
                cmdDone = true;
            }

            SettleFrames(200);
        }

        Console.WriteLine();
        if (cmdTest && !cmdDone)
            Console.WriteLine("  命令自检：没跑（探针期间没读到放映状态）");
        Console.WriteLine(showingSamples > 0
            ? $"  PASS：读到过放映状态（{showingSamples} 次采样在放映中）——连接层在这台机器上可用"
            : connectedSamples > 0
                ? $"  半通：连上了演示文稿（{connectedSamples} 次采样），但没读到放映状态——请确认按了 F5 全屏放映"
                : "  不通：一次都没连上（没装桌面 Office / WPS、没有打开的演示文稿，或 COM 被安全软件挡住）");
        _quit = true;
    }

    private static string PptProbeMark(bool ok) => ok ? "PASS" : "FAIL";

    /// <summary>
    /// `--pptprobe --pptcmd` 的命令套件（2026-12-16 扩展）：
    /// 页码跳转（首页/末页/中间/原地/回原页）、Next/Prev、窗口消息兜底（PageDown/PageUp）、
    /// 结束放映（COM `ExitShow` 或 `--pptfallexit` 的 Esc 键兜底）。真实 WPS / PowerPoint 通用。
    /// </summary>
    private void PptProbeCommandSuite(PptComSource src, in PptSnapshot s,
                                      bool exitTest, bool fallbackKeys, bool escapeExit)
    {
        PptSnapshot WaitShow(int ms)
        {
            var end = NowMs + ms; var last = default(PptSnapshot);
            while (NowMs < end) { last = src.Poll(); if (last.Showing) return last; SettleFrames(100); }
            return last;
        }
        PptSnapshot WaitSlide(int want, int ms)
        {
            var end = NowMs + ms; var last = default(PptSnapshot);
            while (NowMs < end) { last = src.Poll(); if (last.Showing && last.Slide == want) return last; SettleFrames(100); }
            return last;
        }

        int total = Math.Max(1, Math.Min(99, s.Total));
        int before = Math.Clamp(s.Slide > 0 ? s.Slide : 1, 1, total);
        int mid = Math.Clamp((total + 1) / 2, 1, total);

        // ① GotoSlide：翻页条页号面板走的是同一条命令（PPT 的 View.GotoSlide）。
        src.GotoSlide(1); var gFirst = WaitSlide(1, 2500);
        src.GotoSlide(total); var gLast = WaitSlide(total, 2500);
        src.GotoSlide(mid); var gMid = WaitSlide(mid, 2500);
        src.GotoSlide(mid); var gSame = WaitSlide(mid, 2500);     // 原地再跳一次
        src.GotoSlide(before); var gBack = WaitSlide(before, 2500);
        bool okFirst = gFirst.Showing && gFirst.Slide == 1;
        bool okLast = gLast.Showing && gLast.Slide == total;
        bool okMid = gMid.Showing && gMid.Slide == mid;
        bool okSame = gSame.Showing && gSame.Slide == mid;
        bool okBack = gBack.Showing && gBack.Slide == before;

        // ② Next / Prev（COM，和翻页条左右箭头同一条命令）。从第 1 页起，
        //    动画页上 Next 一次可能只走一个动画步——按到页码真正变化为止。
        int nextPresses = 0, prevPresses = 0;
        bool okNext = false, okPrev = false;
        var sAfter = gBack;
        var sNextOut = gBack;
        var sPrevOut = gBack;
        if (total > 1)
        {
            src.GotoSlide(1); var start = WaitSlide(1, 2500);
            var sNext = start;
            while (nextPresses < 6 && (!sNext.Showing || sNext.Slide <= 1))
            { src.Next(); nextPresses++; sNext = WaitShow(1200); }
            okNext = sNext.Showing && sNext.Slide > 1;
            sNextOut = sNext;
            var sPrev = sNext;
            while (prevPresses < 8 && (!sPrev.Showing || sPrev.Slide > 1))
            { src.Prev(); prevPresses++; sPrev = WaitShow(1200); }
            okPrev = sPrev.Showing && sPrev.Slide <= 1;
            sPrevOut = sPrev;
            if (before != 1) { src.GotoSlide(before); sAfter = WaitSlide(before, 2000); }
            else sAfter = sPrev;
        }
        Console.WriteLine("  命令自检: Goto 首/末/中/原地/回原页 "
            + $"{PptProbeMark(okFirst)}/{PptProbeMark(okLast)}/{PptProbeMark(okMid)}/{PptProbeMark(okSame)}/{PptProbeMark(okBack)}"
            + $"（{total} 页，mid={mid}，before={before}）; "
            + $"Next x{nextPresses}->{sNextOut.Slide} {PptProbeMark(okNext)}; Prev x{prevPresses}->{sPrevOut.Slide} {PptProbeMark(okPrev)}");

        // ③ 窗口消息兜底：直接调产品用的 PostKeyToWindow（PageDown→下一页，PageUp→上一页）。
        if (fallbackKeys)
        {
            var show = PptLaunch.FindShowWindow(out uint pid);
            bool ok = false; string detail = "找不到放映窗";
            if (show != IntPtr.Zero && PptLaunch.IsPptShowProcess(pid) && total > 1)
            {
                src.GotoSlide(1); WaitSlide(1, 2000);
                bool kNext = PptComSource.PostKeyToWindow(show, PptComSource.NativeFallbackVk("Next"));
                var fNext = WaitSlide(2, 2000);
                bool kPrev = PptComSource.PostKeyToWindow(show, PptComSource.NativeFallbackVk("Previous"));
                var fPrev = WaitSlide(1, 2000);
                ok = kNext && kPrev && fNext.Showing && fNext.Slide == 2 && fPrev.Showing && fPrev.Slide == 1;
                detail = $"hwnd=0x{show.ToInt64():X} PageDown→{fNext.Slide} PageUp→{fPrev.Slide}";
                src.GotoSlide(before); WaitSlide(before, 1500);
            }
            Console.WriteLine($"  兜底按键自检: PageDown/PageUp {PptProbeMark(ok)}（{detail}）");
        }

        // ④ 结束放映：COM ExitShow（默认）或 --pptfallexit 的 Esc 窗口消息兜底。
        if (exitTest)
        {
            bool sent;
            if (escapeExit)
            {
                var show = PptLaunch.FindShowWindow(out _);
                sent = PptComSource.PostKeyToWindow(show, PptComSource.NativeFallbackVk("Exit"));
            }
            else sent = src.ExitShow();
            bool exited = false;
            var sEnd = sAfter;
            var exitEnd = NowMs + 3000;
            while (NowMs < exitEnd)
            {
                sEnd = src.Poll();
                var win = PptLaunch.FindShowWindow(out _);
                if (!sEnd.Showing && win == IntPtr.Zero) { exited = true; break; }
                SettleFrames(100);
            }
            var winAfter = PptLaunch.FindShowWindow(out _);
            Console.WriteLine($"  退出自检({(escapeExit ? "Esc键兜底" : "COM ExitShow")}): "
                + $"发送={PptProbeMark(sent)} 退场={PptProbeMark(exited)}"
                + $"（放映中={sEnd.Showing} 窗=0x{winAfter.ToInt64():X}）");
        }
    }

    private static double Median(List<double> v)
    {
        var s = v.OrderBy(x => x).ToList();
        return s.Count == 0 ? 0 : s[s.Count / 2];
    }

    /// <summary>
    /// 显存已用量（MB）。
    ///
    /// 注意：**别去解析 GpuMb() 返回的字符串**——那是"154/7396 MB"这种给人看的
    /// 格式，TryParse 会失败并静默返回 0（第一版就是这么错的，整列显示 0）。
    /// 要数就直接问同一个 API 要数。
    ///
    /// 为什么这项重要：核显的显存**是从系统内存里分的**，在 4GB 教室机上它和
    /// 进程内存抢的是同一块。--memory 报告里一万笔时显存 154MB，比点数据
    /// （3.9MB）大两个数量级——真正的大头很可能在这里。
    /// </summary>
    private static double GpuUsedMb()
    {
        try
        {
            if (Gfx.Adapter3 == null) return 0;
            var info = Gfx.Adapter3.QueryVideoMemoryInfo(0, Vortice.DXGI.MemorySegmentGroup.Local);
            return info.CurrentUsage / 1048576.0;
        }
        catch { return 0; }
    }
}
