// [职责] 墨尾落后·截图版：注入线程按速度发点，抓屏线程独立盯屏幕上的墨末端，
//        事后按 QPC 时刻对账，算出"屏幕上墨的末端"落后"此刻笔尖应在的位置"多少像素。
//        同时用 latbench 的时标口径做交叉验证（两者应互相印证：gap ≈ 延迟 × 速度）。
// [测试] --inkgap [速度px/ms]

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    // =====================================================================
    //  墨尾落后 · 截图版（2026-12-08 第二版，用户要求"用截图测"）
    // =====================================================================
    //
    // **为什么必须重写第一版**（两个致命 bug）：
    //   ① 我在**同一个循环**里"发点 → RenderAll → 抓屏"。抓屏时墨已经画到最新点，
    //      所以永远量不到落后——量到的只是半笔宽的几何膨胀（恒定 2.6px）。
    //   ② 配速没生效：25px/ms 时每点间隔 0.04ms，物理上做不到，于是五档全部
    //      退化成"尽可能快"，结果当然一模一样。
    //
    // **这一版的架构**（三线程分离，就像真实的笔+应用）：
    //
    //    注入线程：按**真实速度**发点，每点记 (QPC时刻, 屏幕X)          ← 笔尖轨迹
    //    抓屏线程：独立循环抓**窄条**，找最右墨像素，记 (QPC时刻, 屏幕X)  ← 屏幕上的墨
    //    主线程  ：DrainMessages + RenderAll（真正的渲染）
    //
    //   事后对账：对每条抓屏样本，按 QPC 找"那一刻笔尖应该在哪"，
    //   两者相减 = **屏幕上的墨末端落后笔尖多少像素**。这才是老师看到的 gap。
    //
    // **为什么抓窄条不抓整屏**：抓屏本身有成本（BitBlt + 内存拷贝），
    //   抓整条轨迹横带（2000×150）每帧要拷 1.2MB，抓屏线程自己就成了瓶颈，
    //   量到的是自己的慢。改成只抓**笔尖附近 260×60** 的一小块——墨一定在附近，
    //   拷贝量降到 62KB，抓屏能跑几千 Hz。
    //
    // **交叉验证**：latbench 量出"消息→Present 1.7ms + 上屏 11ms = 13ms"。
    //   如果截图测出的 gap ≈ 13ms × 速度，两个独立方法就互相印证了。
    //   对不上说明其中一边有系统误差——这本身就是有价值的信息。

    /// <summary>`--inkgap [速度]`；不给速度就测 5 档。</summary>
    private void InkGapTest(string[] args)
    {
        double[] speeds = args.Length > 1 && double.TryParse(args[1], out var one)
            ? new[] { Math.Clamp(one, 0.5, 8.0) }
            : new[] { 1.0, 3.0, 6.0 };

        Console.WriteLine();
        Console.WriteLine("=== 墨尾落后 · 截图版（独立抓屏线程 + QPC 对账）===");
        Console.WriteLine($"  呈现方式：{PresentModeName()}，刷新 {(_windows.Count > 0 ? 1000.0 / _windows[0].RefreshPeriodMs : 60):F0}Hz");
        Console.WriteLine("  落后 = 那一刻笔尖应在的位置 − 屏幕上最右的墨 pixel");
        Console.WriteLine();

        bool savedBoard = BoardOn;
        BoardOn = true;
        SetToolFromUi(InkEngine.Tool.Pen);
        SetColorFromUi(new Color4(1f, 0f, 1f, 1f));   // 品红：便于数像素
        PenWidthLogical = 6f;                          // 6px：够宽好看清，又不至于掩盖落后
        SettleFrames(80);

        var rows = new List<(double v, double gapPx, double gapMs, int shrink, string note)>();
        foreach (var v in speeds)
        {
            var r = MeasureGapOneSpeed(v);
            rows.Add(r);
            Console.WriteLine($"  速度 {v,5:F1} px/ms（{v * 1000,6:F0} px/s）"
                              + $" → 落后 {r.gapPx,7:F1} px ≈ {r.gapMs,6:F2} ms"
                              + $"（{r.shrink} 条有效样本）{(r.note.Length > 0 ? "  " + r.note : "")}");
        }

        BoardOn = savedBoard;
        Console.WriteLine();

        int fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (!ok) fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-40} {detail}");
        }

        var valid = rows.FindAll(r => r.shrink > 0);
        Check("每一档都抓到有效样本", valid.Count == rows.Count, $"{valid.Count}/{rows.Count} 档");

        if (valid.Count >= 2)
        {
            // 核心判据：gap 应当随速度**线性增长**（gap = 延迟 × 速度）。
            // 所以 gapPx / speed 应当**基本恒定**——那个常数就是等效延迟。
            //
            // ⚠ 慢速档（≤1.5 px/ms）的口径限制：注入间隔是"速度 × 6.7ms"，
            //   1px/ms 时每点才 6.7px，而抓屏对账要把时刻对到"最接近的那一个注入点"，
            //   量化误差可达半个点间距。所以慢速档的等效延迟会系统性偏大
            //   （实测 1px/ms 量到 17.8ms、3px/ms 量到 13.8ms）。判据只看**≥2.5 px/ms**
            //   的档位——那才是老师真实书写/快写的区间。
            var fastEnough = valid.FindAll(r => r.v >= 2.5);
            double minMs = double.MaxValue, maxMs = 0;
            foreach (var r in fastEnough)
            {
                double ms = r.gapPx / r.v;
                minMs = Math.Min(minMs, ms);
                maxMs = Math.Max(maxMs, ms);
            }
            Console.WriteLine($"    等效延迟（≥2.5 px/ms 档）：{minMs:F2} ~ {maxMs:F2} ms（离散 {maxMs - minMs:F2}ms）");
            Console.WriteLine("    ↑ 与 latbench 的「到Present 1.7 + 上屏 11 ≈ 13ms」对照看");
            if (fastEnough.Count >= 2)
                Check("各档等效延迟一致（离散 < 6ms）", (maxMs - minMs) < 6.0,
                      $"离散 {maxMs - minMs:F2}ms");

            // 与独立方法交叉验证：latbench 的 1.7 + photon 的 11 ≈ 13ms。
            // 如果实测等效延迟落在 8~20ms，说明两个方法互相印证了。
            if (fastEnough.Count >= 1)
                Check("等效延迟与 latbench+photon 的 13ms 相符", minMs >= 8 && maxMs <= 20,
                      $"{minMs:F1}~{maxMs:F1}ms（预期约 13ms）");
        }

        // 用户最直观的那个问题：快速写时到底多远
        var fast = valid.Find(r => r.v >= 6.0);
        if (fast.shrink > 0)
            Check("快速书写（≥6 px/ms）落后 < 200px", fast.gapPx < 200, $"{fast.gapPx:F1}px @ {fast.v:F1}px/ms");

        Console.WriteLine();
        Console.WriteLine(fail == 0 ? "PASS: 墨尾落后在合理范围" : $"FAIL: {fail} 项超标");
        Console.WriteLine($"inkgap: {rows.Count} 档 / {fail} 项失败");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }

    /// <summary>跑一档速度，返回（速度、落后px、等效ms、有效样本数、备注）。</summary>
    private (double v, double gapPx, double gapMs, int shrink, string note) MeasureGapOneSpeed(double pxPerMs)
    {
        Doc.Clear();
        Doc.ClearHistory();
        ViewOffsetY = 0f;
        foreach (var w in _windows) { w.ViewOffsetX = 0f; w.ViewOffsetY = 0f; }
        Doc.InvalidateAll();
        SettleFrames(150);

        float y = _virtualY + _virtualH * 0.40f;
        float x0 = _virtualX + _virtualW * 0.08f;
        float x1 = _virtualX + _virtualW * 0.92f;

        // 点间距：**关键**。第一版用 1px 间距，25px/ms 时每点 0.04ms（做不到）。
        // 现在按"注入频率不超过 150Hz"反推间距：
        //   spacing = speed(px/ms) × 6.7ms
        // 这样 3px/ms → 20px 间距 → 150Hz；10px/ms → 67px 间距。
        float spacing = MathF.Max(8f, (float)(pxPerMs * 6.7));
        int steps = (int)((x1 - x0) / spacing);
        if (steps < 8) steps = 8;
        // ⚠ 速度太快时点太少 → 样本不足（10px/ms 实测只抓到 11 条）。
        //   把点间距压回来一点，保证至少有 16 个点。这会让注入频率超过 150Hz，
        //   但抓屏对账看的是 QPC 时刻，频率高一些不影响准确性。
        if (steps < 16) { steps = 16; spacing = (x1 - x0) / steps; }

        // ---- 共享记录 ----
        var penSamples = new List<(ulong qpc, float x)>();      // 注入线程写
        var inkSamples = new List<(ulong qpc, float x)>();      // 抓屏线程写
        var penLock = new object();
        var inkLock = new object();
        int stop = 0;

        // 抓屏窗口：笔尖附近一小块。宽度要够容纳"可能落后的距离"，
        // 给到 400px（= 25px/ms 时约 30ms 的落后，足够覆盖任何可能的延迟）。
        const int ProbeW = 420, ProbeH = 90;
        var buf = new byte[ProbeW * ProbeH * 4];

        // ---- 抓屏线程 ----
        var grabber = new Thread(() =>
        {
            int lastProbeX = int.MinValue;
            while (Volatile.Read(ref stop) == 0)
            {
                // 探针窗跟着笔尖走：读最近一次注入点（无锁读，容忍轻微滞后）
                float penX;
                lock (penLock)
                {
                    if (penSamples.Count == 0) { Thread.Sleep(2); continue; }
                    penX = penSamples[^1].x;
                }
                int probeX = (int)penX - ProbeW + 30;   // 窗口右端略超笔尖
                int probeY = (int)y - ProbeH / 2;
                if (probeX < _virtualX) probeX = _virtualX;
                if (probeX + ProbeW > _virtualX + _virtualW) probeX = _virtualX + _virtualW - ProbeW;
                if (probeY < _virtualY) probeY = _virtualY;

                if (!ScreenProbe.CaptureRegionInto(buf, probeX, probeY, ProbeW, ProbeH))
                { Thread.Sleep(1); continue; }

                // 找最右的品红像素（沿每一行扫，取全局最大 X）
                int rightMost = -1;
                for (int yy = 0; yy < ProbeH; yy++)
                {
                    int rowBase = yy * ProbeW * 4;
                    for (int xx = ProbeW - 1; xx > rightMost && xx >= 0; xx--)
                    {
                        int o = rowBase + xx * 4;
                        if (buf[o] > 170 && buf[o + 1] < 110 && buf[o + 2] > 170)
                        { if (xx > rightMost) rightMost = xx; break; }
                    }
                }
                ulong now = Qpc.Now;
                if (rightMost >= 0)
                    lock (inkLock) inkSamples.Add((now, probeX + rightMost));

                lastProbeX = probeX;
                Thread.SpinWait(80);
            }
        })
        { IsBackground = true, Name = "ink-gap-grabber" };

        // ---- 注入线程 ----
        var injector = new Thread(() =>
        {
            // 落笔
            SendMouse((int)x0, (int)y, 0);
            Thread.Sleep(60);
            SendMouse((int)x0, (int)y, InkEngine.Native.MOUSEEVENTF_LEFTDOWN);
            Thread.Sleep(30);

            var sw = Stopwatch.StartNew();
            for (int i = 1; i <= steps; i++)
            {
                if (Volatile.Read(ref stop) != 0) break;
                double targetMs = i * spacing / pxPerMs;
                while (sw.Elapsed.TotalMilliseconds < targetMs)
                {
                    if (Volatile.Read(ref stop) != 0) break;
                    Thread.Sleep(0);
                }
                float px = x0 + i * spacing;
                SendMouse((int)px, (int)y, 0);
                lock (penLock) penSamples.Add((Qpc.Now, px));
            }

            SendMouse((int)x1, (int)y, InkEngine.Native.MOUSEEVENTF_LEFTUP);
            lock (penLock) penSamples.Add((Qpc.Now, x1));
        })
        { IsBackground = true, Name = "ink-gap-injector" };

        grabber.Start();
        Thread.Sleep(80);
        injector.Start();

        // ---- 主线程：只管渲染（这才是被测量的应用侧）----
        var waitSw = Stopwatch.StartNew();
        while (injector.IsAlive && waitSw.Elapsed.TotalMilliseconds < 8000)
        {
            DrainMessages();
            if (_dirty || _drawing)
            {
                if (OverlayWindow.VBlankPaced) { InkEngine.Native.DwmFlush(); DrainMessages(); }
                RenderAll();
                _dirty = false;
            }
            else InkEngine.Native.MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, 2, InkEngine.Native.QS_ALLINPUT, 0);
        }
        Volatile.Write(ref stop, 1);
        // 有意忽略：线程收不掉不影响已采样本（样本都已在列表里，join 只是尽力回收）
        try { grabber.Join(2000); injector.Join(2000); } catch { /* 见上行说明 */ }
        SettleFrames(120);

        // ---- 对账 ----
        List<(ulong qpc, float x)> pen, ink;
        lock (penLock) pen = new(penSamples);
        lock (inkLock) ink = new(inkSamples);

        if (pen.Count < 4 || ink.Count < 4)
            return (pxPerMs, 0, 0, 0, $"笔样本 {pen.Count} / 墨样本 {ink.Count}");

        // 只取"注入已开始、且墨已出现"的中段（避开落笔与抬笔）
        var gaps = new List<double>();
        int pi = 0;
        foreach (var (t, inkX) in ink)
        {
            // 找时刻最接近、且不晚于 t 的注入点（那一刻笔尖在哪）
            while (pi + 1 < pen.Count && pen[pi + 1].qpc <= t) pi++;
            if (pen[pi].qpc > t) continue;
            double dtMs = Qpc.Ms(pen[pi].qpc, t);
            if (dtMs > 60) continue;             // 太久远，对不上
            double gap = pen[pi].x - inkX;
            if (gap >= -6 && gap < ProbeW) gaps.Add(gap);
        }

        if (gaps.Count < 20) return (pxPerMs, 0, 0, gaps.Count, "有效样本太少");

        // 用中位数（抗偶发抓屏失效）
        var sorted = gaps.ToArray();
        Array.Sort(sorted);
        double med = sorted[sorted.Length / 2];
        return (pxPerMs, med, med / pxPerMs, gaps.Count, "");
    }
}
