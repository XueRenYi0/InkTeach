// [职责] 课堂窗 E2E（计时/点名）。
// [测试] --timertest / --rolltest

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// 课堂窗自检（2026-10-02 起：计时/点名改为 InkClass 式独立窗口）。
/// 计时：四模式 / 改时长 / 开始暂停 / 到点超时 / 最小化 / 全屏 / 真拖动 / 接输入小窗。
/// 点名：人数 / 抽奖定格 / 去重池 / 三列排布 / 名单 / 快捷态自动关 / 真拖动 / 接输入小窗。
/// </summary>
internal sealed partial class App
{
    /// <summary>`--timertest`：计时窗（独立窗：四模式 / 改时长 / 到点 / 最小化 / 全屏 / 拖动）。</summary>
    private void TimerTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 课堂计时器自检（独立窗：四模式 / 改时长 / 到点 / 最小化 / 全屏 / 接输入小窗）===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-44} {detail}");
        }
        void ClickTimer(float x, float y) { Timer.PointerDownForTest(x, y); Timer.PointerUpForTest(x, y); }
        void ClickRect(in RectF r) => ClickTimer((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        void ClickMouse(float x, float y, int delay)
        {
            SendMouse((int)x, (int)y, 0);                              SettleFrames(60 + delay);
            SendMouse((int)x, (int)y, Native.MOUSEEVENTF_LEFTDOWN);    SettleFrames(60);
            SendMouse((int)x, (int)y, Native.MOUSEEVENTF_LEFTUP);      SettleFrames(250);
        }
        // 计时窗现在跟 UiScale 走，并按屏宽 70% / 屏高 80% 封顶；
        // 自检点击必须和产品绘制用同一个单位。
        float U() => Timer.Unit();
        RectF Card() => TimerWin.CardRect(Timer.CardRect(), U(), Timer.Minimized);

        Timer.StopFromUi();
        SetPassThroughFromUi(false);
        SettleFrames(120);

        // ① 打开 = 待机窗；尺寸 1100×700；居中
        Timer.OpenFromUi();
        var win = Timer.CardRect();
        Check("打开：窗口开着、待机（未编辑）", Timer.CardOpen && !Timer.Active && !Timer.SettingsOpen);
        Check("尺寸：1100×700 逻辑（卡片内缩 60）",
              MathF.Abs(win.MaxX - win.MinX - TimerWin.DW * U()) < 1.5f
              && MathF.Abs(win.MaxY - win.MinY - TimerWin.DH * U()) < 1.5f,
              $"{win.MaxX - win.MinX:F0}×{win.MaxY - win.MinY:F0}");
        Check("居中：窗口中心 = 屏中心",
              MathF.Abs((win.MinX + win.MaxX) * 0.5f - (_virtualX + _virtualW * 0.5f)) < 1.5f
              && MathF.Abs((win.MinY + win.MaxY) * 0.5f - (_virtualY + _virtualH * 0.5f)) < 1.5f,
              $"({(win.MinX + win.MaxX) * 0.5f:F0},{(win.MinY + win.MaxY) * 0.5f:F0})");

        var c2 = Card();
        float lu = TimerWin.Layout(c2, U());

        // ② 命中：四页签/开始/重置/最小化/全屏/关闭/数字
        TimerZone Z(in RectF r) => TimerWin.ZoneAt(c2, lu, (r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f,
                                                   Timer.SettingsOpen, Timer.Kind == TimerMode.Countdown);
        Check("命中：四页签 / 开始 / 重置 / 最小化 / 全屏 / 关闭 / 数字 都判对",
              TimerWin.ModeCount == 4
              && Z(TimerWin.TabRect(c2, lu, 0)) == TimerZone.Tab0
              && Z(TimerWin.TabRect(c2, lu, 1)) == TimerZone.Tab1
              && Z(TimerWin.TabRect(c2, lu, 2)) == TimerZone.Tab2
              && Z(TimerWin.TabRect(c2, lu, 3)) == TimerZone.Tab3
              && Z(TimerWin.BtnRect(c2, lu, TimerZone.Start)) == TimerZone.Start
              && Z(TimerWin.BtnRect(c2, lu, TimerZone.Reset)) == TimerZone.Reset
              && Z(TimerWin.BtnRect(c2, lu, TimerZone.Minimize)) == TimerZone.Minimize
              && Z(TimerWin.BtnRect(c2, lu, TimerZone.Fullscreen)) == TimerZone.Fullscreen
              && Z(TimerWin.BtnRect(c2, lu, TimerZone.Close)) == TimerZone.Close
              && Z(TimerWin.ValueRect(c2, lu)) == TimerZone.Value);

        // ②.5 四段页签不重叠、不压窗口钮、都在 980 卡片里
        {
            var tab0 = TimerWin.TabRect(c2, lu, 0);
            var tab3 = TimerWin.TabRect(c2, lu, 3);
            var winBtn = TimerWin.BtnRect(c2, lu, TimerZone.Minimize);
            Check("页签：4×108 排得下（不重叠 / 不压窗口钮）",
                  tab0.MaxX < TimerWin.TabRect(c2, lu, 1).MinX
                  && TimerWin.TabRect(c2, lu, 1).MaxX < TimerWin.TabRect(c2, lu, 2).MinX
                  && TimerWin.TabRect(c2, lu, 2).MaxX < tab3.MinX
                  && tab3.MaxX < winBtn.MinX
                  && tab3.MaxX <= c2.MaxX,
                  $"t3={tab3.MaxX:F0} 按钮={winBtn.MinX:F0}");
        }

        // ③ 四模式页签（待机可切）
        ClickRect(TimerWin.TabRect(c2, lu, 1));
        Check("页签：切「正计时」", Timer.Kind == TimerMode.CountUp, $"{Timer.Kind}");
        ClickRect(TimerWin.TabRect(c2, lu, 2));
        Check("页签：切「秒表」", Timer.Kind == TimerMode.Stopwatch, $"{Timer.Kind}");
        ClickRect(TimerWin.TabRect(c2, lu, 3));
        Check("页签：切「时间」", Timer.Kind == TimerMode.Clock, $"{Timer.Kind}");
        ClickRect(TimerWin.TabRect(c2, lu, 0));
        Check("页签：切回「倒计时」", Timer.Kind == TimerMode.Countdown, $"{Timer.Kind}");

        // ④ 改时长：点数字进入；±5/±1；✓ 返回
        ClickRect(TimerWin.ValueRect(c2, lu));
        Check("待机：点数字 → 改时长态", Timer.SettingsOpen);
        Timer.StartFromUi(TimerMode.Countdown, 300f);              // 钉一个已知设定（5:00）并跑起来
        ClickRect(TimerWin.BtnRect(c2, lu, TimerZone.Reset));     // 重置回待机（保留设定）
        ClickRect(TimerWin.ValueRect(c2, lu));                    // 再进改时长
        int m0 = Timer.SetM;
        ClickRect(TimerWin.StepRect(c2, lu, 1, 0, 1));
        Check("改时长：分 +1", Timer.SetM == (m0 + 1) % 60, $"{m0} → {Timer.SetM}");
        ClickRect(TimerWin.StepRect(c2, lu, 1, 0, 0));
        ClickRect(TimerWin.StepRect(c2, lu, 1, 1, 0));
        ClickRect(TimerWin.StepRect(c2, lu, 1, 1, 1));
        Check("改时长：+5 / −1 / −5 后回到原值", Timer.SetM == m0, $"{Timer.SetM}");
        ClickRect(TimerWin.OkRect(c2, lu));
        Check("改时长：点 ✓ 返回", !Timer.SettingsOpen);

        // ⑤ 开始 / 暂停 / 继续 / 重置
        ClickRect(TimerWin.BtnRect(c2, lu, TimerZone.Start));
        Check("开始：跑起来、设定 5:00 生效",
              Timer.Active && !Timer.SettingsOpen && Timer.ValueMs > 290_000f, $"{Timer.ValueMs / 1000f:F0}s");
        ClickRect(TimerWin.ValueRect(c2, lu));
        Check("跑着点数字：暂停", Timer.Paused);
        ClickRect(TimerWin.ValueRect(c2, lu));
        Check("再点数字：继续", !Timer.Paused);
        ClickRect(TimerWin.BtnRect(c2, lu, TimerZone.Start));
        Check("点大圆钮：暂停", Timer.Paused);
        ClickRect(TimerWin.BtnRect(c2, lu, TimerZone.Start));
        Check("再点大圆钮：继续", !Timer.Paused);
        ClickRect(TimerWin.BtnRect(c2, lu, TimerZone.Reset));
        Check("重置：回待机、保留设定",
              !Timer.Active && !Timer.Finished && Timer.ValueMs > 290_000f, $"{Timer.ValueMs / 1000f:F0}s");

        // ⑥ 到点：只响一次、继续显示 +MM:SS；大圆钮重开
        Timer.StartFromUi(TimerMode.Countdown, 1f);
        double t0 = NowMs;
        while (!Timer.Finished && NowMs - t0 < 3000) { DrainMessages(); Thread.Sleep(10); Timer.TickForTest(); }
        int beeps = Timer.BeepCountForTest;
        Timer.TickForTest(); Timer.TickForTest();
        Check("到点：只响一次 ＋ 跑着要帧",
              Timer.Finished && beeps == 1 && Timer.BeepCountForTest == 1 && Timer.WantsFrame, $"beeps {beeps}");
        t0 = NowMs;
        while (NowMs - t0 < 350) { DrainMessages(); Thread.Sleep(10); Timer.TickForTest(); }
        Check("到点后：继续正计时显示 +MM:SS",
              Timer.OvertimeForTest > 100f && Timer.DisplayText().StartsWith("+"), Timer.DisplayText());
        ClickRect(TimerWin.BtnRect(c2, lu, TimerZone.Start));
        Check("到点后点开始：从头重开",
              Timer.Active && !Timer.Finished && Timer.ValueMs > 900f, $"{Timer.ValueMs:F0}ms");
        Timer.StopFromUi();

        // ⑦ 帧口径：跑着要帧、暂停/停止不要
        Timer.OpenFromUi();
        Timer.StartFromUi(TimerMode.Stopwatch, 0f);
        Timer.TickForTest();
        Check("秒表：跑着要连续帧", Timer.WantsFrame);
        Check("秒表：显示百分秒（真秒表手感）", Timer.DisplayText().Contains('.'), Timer.DisplayText());
        Timer.PauseFromUi(); Timer.TickForTest();
        Check("暂停：不要帧", !Timer.WantsFrame);
        Timer.StopFromUi(); Timer.TickForTest();
        Check("停止：不要帧", !Timer.WantsFrame);

        // ⑦.5 秒表两键 / 分段：主显示始终总时间；分段不暂停；暂停出统计；继续/重置
        {
            Timer.OpenFromUi();
            var sc = Card();
            float slu = TimerWin.Layout(sc, U());
            ClickRect(TimerWin.TabRect(sc, slu, 2));
            var rightIdle = TimerWin.BtnRect(sc, slu, TimerZone.Reset);
            Check("两键：待机右侧是重置，不是分段",
                  !Timer.LapButtonVisible
                  && TimerWin.ZoneAt(sc, slu, (rightIdle.MinX + rightIdle.MaxX) * 0.5f,
                                     (rightIdle.MinY + rightIdle.MaxY) * 0.5f,
                                     false, false, false) == TimerZone.Reset);
            ClickRect(TimerWin.BtnRect(sc, slu, TimerZone.Start));
            SettleFrames(25);
            Check("秒表：跑着右侧变成分段", Timer.LapButtonVisible,
                  $"active={Timer.Active} paused={Timer.Paused}");

            var lap = TimerWin.BtnRect(sc, slu, TimerZone.Lap);
            Check("命中：秒表跑着右侧是独立分段热区",
                  TimerWin.ZoneAt(sc, slu, (lap.MinX + lap.MaxX) * 0.5f,
                                  (lap.MinY + lap.MaxY) * 0.5f,
                                  false, false, true) == TimerZone.Lap);
            SettleFrames(35);
            ClickRect(lap);
            Check("分段 1：秒表没暂停、主显示仍是总时间",
                  Timer.LapCount == 1 && Timer.Active && !Timer.Paused && Timer.DisplayText().Contains('.'),
                  $"{Timer.DisplayText()} laps={Timer.LapCount}");
            SettleFrames(35);
            ClickRect(lap);
            Check("分段 2：再记一段、仍然跑着", Timer.LapCount == 2 && Timer.Active && !Timer.Paused);

            SettleFrames(35);   // 给尾段留一点真实运行时间，暂停统计里才会出现第 3 行
            Timer.PauseFromUi(); Timer.TickForTest();
            var stats = Timer.LapRowsForUi();
            Check("暂停：统计显示、右侧变回重置",
                  Timer.StatsVisible && stats.Count == 3 && stats[2].Tail
                  && TimerWin.ZoneAt(sc, slu, (rightIdle.MinX + rightIdle.MaxX) * 0.5f,
                                     (rightIdle.MinY + rightIdle.MaxY) * 0.5f,
                                     false, false, false) == TimerZone.Reset,
                  $"stats={stats.Count} tail={(stats.Count > 2 && stats[2].Tail)}");
            Check("统计：本段 / 累计前后对得上",
                  stats.Count >= 2
                  && Math.Abs(stats[0].TotalMs - stats[0].LapMs) < 1
                  && Math.Abs(stats[1].TotalMs - (stats[0].TotalMs + stats[1].LapMs)) < 1,
                  stats.Count >= 2 ? $"{stats[0].LapMs:F0}/{stats[1].LapMs:F0}" : "无");

            ClickRect(TimerWin.BtnRect(sc, slu, TimerZone.Start));   // 继续
            Check("继续：统计收起、分段保留、计时接着跑",
                  !Timer.StatsVisible && Timer.LapCount == 2 && Timer.Active && !Timer.Paused);

            ClickRect(TimerWin.BtnRect(sc, slu, TimerZone.Start));   // 再暂停才允许重置
            ClickRect(TimerWin.BtnRect(sc, slu, TimerZone.Reset));
            Check("重置：分段清空、统计收起", Timer.LapCount == 0 && !Timer.StatsVisible && !Timer.Active);
            Timer.StopFromUi();
        }

        // ⑧ 最小化（48 高·按数字算宽）/ 还原；全屏往返
        Timer.OpenFromUi();
        var fullWin = Timer.CardRect();
        var fullCard = TimerWin.CardRect(fullWin, U(), false);
        float fullLu = TimerWin.Layout(fullCard, U());
        ClickRect(TimerWin.BtnRect(fullCard, fullLu, TimerZone.Minimize));
        var minWin = Timer.CardRect();
        // 2026-11-17：收起态宽度改成"按数字长度算"（不再固定 206），所以这里判
        // ① 高度仍是 48；② 宽度 = MinWidthFor(当前收起文案)；③ 落在 [104, 206] 之间。
        float wantMinW = TimerWin.MinWidthFor(Timer.MinimalText(), U());
        Check("最小化：高 48 / 宽按数字算",
              Timer.Minimized
              && MathF.Abs(minWin.MaxY - minWin.MinY - TimerWin.MinDH * U()) < 1.5f
              && MathF.Abs((minWin.MaxX - minWin.MinX) - wantMinW) < 1.5f
              && minWin.MaxX - minWin.MinX >= TimerWin.MinDWMin * U() - 1.5f
              && minWin.MaxX - minWin.MinX <= TimerWin.MinDWMax * U() + 1.5f,
              $"{minWin.MaxX - minWin.MinX:F0}×{minWin.MaxY - minWin.MinY:F0}（应 {wantMinW:F0}）");
        // 左右留白要收窄：外框宽与数字实测宽之差的一半 == MinPadX（允许抗锯齿 2px 误差）。
        {
            var tb = TimerWin.MinimalTextBox(minWin, U());
            float textW = tb.MaxX - tb.MinX;
            float expect = TimerWin.MinWidthFor(Timer.MinimalText(), U()) - 2f * TimerWin.MinPadX * U();
            Check("最小化：左右边距 = 16 逻辑像素（不多留）",
                  MathF.Abs(textW - expect) < 2f * U(),
                  $"文字区 {textW:F0} / 应为 {expect:F0}（旧留白约 65 逻辑像素）");
        }
        Check("最小化：不跳位（窗口中心不变）",
              MathF.Abs((minWin.MinX + minWin.MaxX) * 0.5f - (fullWin.MinX + fullWin.MaxX) * 0.5f) < 1.5f
              && MathF.Abs((minWin.MinY + minWin.MaxY) * 0.5f - (fullWin.MinY + fullWin.MaxY) * 0.5f) < 1.5f,
              $"({(minWin.MinX + minWin.MaxX) * 0.5f:F0},{(minWin.MinY + minWin.MaxY) * 0.5f:F0})");
        var mdr = TimerWin.MinimalDigitsRect(minWin, U());
        Check("最小化：整框都是还原/拖动热区（不留底部拖条）",
              MathF.Abs(mdr.MinX - minWin.MinX) < 0.5f && MathF.Abs(mdr.MinY - minWin.MinY) < 0.5f
              && MathF.Abs(mdr.MaxX - minWin.MaxX) < 0.5f && MathF.Abs(mdr.MaxY - minWin.MaxY) < 0.5f);
        ClickRect(mdr);
        var backWin = Timer.CardRect();
        Check("最小化：点整框还原 1100×700",
              !Timer.Minimized
              && MathF.Abs(backWin.MaxX - backWin.MinX - TimerWin.DW * U()) < 1.5f,
              $"{backWin.MaxX - backWin.MinX:F0}×{backWin.MaxY - backWin.MinY:F0}");
        var backCard = TimerWin.CardRect(backWin, U(), false);
        float backLu = TimerWin.Layout(backCard, U());
        ClickRect(TimerWin.BtnRect(backCard, backLu, TimerZone.Fullscreen));
        var fsWin = Timer.CardRect();
        Check("全屏：窗口铺满工作区",
              Timer.Expanded
              && MathF.Abs(fsWin.MaxX - fsWin.MinX - _virtualW) < 2f
              && MathF.Abs(fsWin.MaxY - fsWin.MinY - _virtualH) < 2f,
              $"{fsWin.MaxX - fsWin.MinX:F0}×{fsWin.MaxY - fsWin.MinY:F0}");
        Check("全屏：卡片铺满整屏（真全屏，不再内缩 60）",
              MathF.Abs(TimerWin.CardRect(fsWin, U(), false, true).MinX - fsWin.MinX) < 0.5f
              && MathF.Abs(TimerWin.CardRect(fsWin, U(), false, true).MaxY - fsWin.MaxY) < 0.5f);
        var fsCard = TimerWin.CardRect(fsWin, U(), false, true);
        float fsLu = TimerWin.Layout(fsCard, U());
        ClickRect(TimerWin.BtnRect(fsCard, fsLu, TimerZone.Fullscreen));
        Check("全屏：再点还原 1100×700",
              !Timer.Expanded
              && MathF.Abs(Timer.CardRect().MaxX - Timer.CardRect().MinX - TimerWin.DW * U()) < 1.5f);

        // 双击空白 = 全屏开关（用户 2026-10-02 加）
        {
            var dc = TimerWin.CardRect(Timer.CardRect(), U(), false);
            float dlu = TimerWin.Layout(dc, U());
            float dbx = dc.MinX + 60f * dlu, dby = dc.MinY + 300f * dlu;
            ClickTimer(dbx, dby); ClickTimer(dbx, dby);
            Check("双击空白：进全屏", Timer.Expanded);
            ClickTimer(dbx, dby); ClickTimer(dbx, dby);
            Check("再双击空白：退全屏", !Timer.Expanded);
        }

        // 回归（用户 2026-10-02 报）：全屏后点「开始」不许退出全屏
        {
            var fc = TimerWin.CardRect(Timer.CardRect(), U(), false);
            float flu = TimerWin.Layout(fc, U());
            ClickRect(TimerWin.BtnRect(fc, flu, TimerZone.Fullscreen));
            var fc2 = TimerWin.CardRect(Timer.CardRect(), U(), false, true);
            float flu2 = TimerWin.Layout(fc2, U());
            ClickRect(TimerWin.BtnRect(fc2, flu2, TimerZone.Start));
            Check("全屏后点开始：保持全屏（回归）", Timer.Active && Timer.Expanded,
                  $"active={Timer.Active} full={Timer.Expanded}");
            Timer.StopFromUi();
        }

        // ⑧.7 三模式独立：切走继续跑 + 页签圆点 + 关窗全停（用户 2026-10-03 定）
        {
            Timer.OpenFromUi();
            Timer.StartFromUi(TimerMode.Countdown, 300f);
            var mc = TimerWin.CardRect(Timer.CardRect(), U(), false);
            float ml = TimerWin.Layout(mc, U());
            ClickRect(TimerWin.TabRect(mc, ml, 1));
            Check("切到正计时：倒计时在后台继续跑（页签圆点）",
                  Timer.Kind == TimerMode.CountUp && Timer.TabRunning(0) && !Timer.TabRunning(1),
                  $"kind={Timer.Kind} cd={Timer.TabRunning(0)} up={Timer.TabRunning(1)}");
            ClickRect(TimerWin.BtnRect(mc, ml, TimerZone.Start));
            Check("正计时开跑", Timer.Active && Timer.TabRunning(1));
            ClickRect(TimerWin.TabRect(mc, ml, 0));
            Check("切回倒计时：两个都在跑",
                  Timer.Kind == TimerMode.Countdown && Timer.TabRunning(0) && Timer.TabRunning(1),
                  $"cd={Timer.TabRunning(0)} up={Timer.TabRunning(1)}");

            // 后台倒计时到点：照样响一次
            int beeps0 = Timer.BeepCountForTest;
            Timer.StartFromUi(TimerMode.Countdown, 1f);
            ClickRect(TimerWin.TabRect(mc, ml, 2));          // 切去看秒表
            double tb = NowMs;
            while (Timer.BeepCountForTest == beeps0 && NowMs - tb < 3000)
            { DrainMessages(); Thread.Sleep(10); Timer.TickForTest(); }
            Check("后台倒计时到点：照样响一次", Timer.BeepCountForTest == beeps0 + 1,
                  $"beeps {beeps0} → {Timer.BeepCountForTest}");
            ClickRect(TimerWin.TabRect(mc, ml, 0));
            Check("切回倒计时：显示超时 +MM:SS",
                  Timer.Finished && Timer.DisplayText().StartsWith("+"), Timer.DisplayText());

            // 关窗 = 全部停止（含后台在跑的）
            ClickRect(TimerWin.TabRect(mc, ml, 2));
            ClickRect(TimerWin.BtnRect(mc, ml, TimerZone.Start));   // 秒表也开跑
            Check("关窗前：倒计时（超时中）与秒表都在跑",
                  Timer.TabRunning(0) && Timer.TabRunning(2),
                  $"cd={Timer.TabRunning(0)} sw={Timer.TabRunning(2)}");
            ClickRect(TimerWin.BtnRect(mc, ml, TimerZone.Close));
            Timer.OpenFromUi();
            Check("关窗 = 全部停止（后台也停）",
                  !Timer.TabRunning(0) && !Timer.TabRunning(1) && !Timer.TabRunning(2) && !Timer.Active);
            Timer.StopFromUi();
        }

        // ⑨ 真拖动：按住空白才跟手；松手 / 单击后移动一步都不许动
        {
            Timer.OpenFromUi();
            SettleFrames(200);
            Timer.TickForTest();          // 先把穿透接输入小窗同步出来，再动真鼠标
            SettleFrames(200);
            var w0 = Timer.CardRect();
            var k0 = TimerWin.CardRect(w0, U(), false);
            float klu = TimerWin.Layout(k0, U());
            float bx = k0.MinX + 60f * klu;
            float by = k0.MinY + 300f * klu;
            float tx2 = bx + 140f * klu, ty2 = by + 90f * klu;
            SendMouse((int)bx, (int)by, 0);                               SettleFrames(60);
            SendMouse((int)bx, (int)by, Native.MOUSEEVENTF_LEFTDOWN);     SettleFrames(60);
            for (int i = 1; i <= 8; i++)
            {
                SendMouse((int)(bx + (tx2 - bx) * i / 8f), (int)(by + (ty2 - by) * i / 8f), 0);
                SettleFrames(20);
            }
            SendMouse((int)tx2, (int)ty2, Native.MOUSEEVENTF_LEFTUP);     SettleFrames(250);
            var moved = Timer.CardRect();
            Check("真拖动：按住空白跟手",
                  moved.MinX > w0.MinX + 60f * U() && moved.MinY > w0.MinY + 30f * U(),
                  $"({w0.MinX:F0},{w0.MinY:F0}) → ({moved.MinX:F0},{moved.MinY:F0})");
            for (int i = 1; i <= 8; i++)
            {
                SendMouse(_virtualX + _virtualW * i / 9, _virtualY + _virtualH * i / 9, 0);
                SettleFrames(20);
            }
            SettleFrames(150);
            var after = Timer.CardRect();
            Check("松手后移动：窗口不动",
                  MathF.Abs(after.MinX - moved.MinX) < 1.5f && MathF.Abs(after.MinY - moved.MinY) < 1.5f,
                  $"({moved.MinX:F0},{moved.MinY:F0}) → ({after.MinX:F0},{after.MinY:F0})");

            var k1 = TimerWin.CardRect(Timer.CardRect(), U(), false);
            float klu1 = TimerWin.Layout(k1, U());
            ClickMouse(k1.MinX + 60f * klu1, k1.MinY + 300f * klu1, 0);
            var posB = Timer.CardRect();
            for (int i = 1; i <= 8; i++)
            {
                SendMouse(_virtualX + _virtualW * i / 9, _virtualY + _virtualH * i / 9, 0);
                SettleFrames(20);
            }
            SettleFrames(150);
            var posA = Timer.CardRect();
            Check("单击后移动：同样不动（没按住不进入拖动）",
                  MathF.Abs(posA.MinX - posB.MinX) < 1.5f && MathF.Abs(posA.MinY - posB.MinY) < 1.5f,
                  $"({posB.MinX:F0},{posB.MinY:F0}) → ({posA.MinX:F0},{posA.MinY:F0})");
            Timer.StopFromUi();
            SettleFrames(120);
        }

        // ⑩ 格式（纯函数）
        Check("格式：00:00 / 01:01 / 1:01:01 / .cc / 超时 +",
              TimerWin.Format(0f, TimerMode.Countdown) == "00:00"
              && TimerWin.Format(61000f, TimerMode.Countdown) == "01:01"
              && TimerWin.Format(3661000f, TimerMode.CountUp) == "1:01:01"
              && TimerWin.Format(12340f, TimerMode.Stopwatch) == "00:12.34"
              && TimerWin.FormatOvertime(27000f) == "+00:27");

        // ⑪ 穿透：接输入小窗 = 窗口矩形；停止即收
        Timer.OpenFromUi();
        Timer.StartFromUi(TimerMode.CountUp, 0f);
        SetPassThroughFromUi(true);
        Timer.TickForTest();
        Timer.InputWindowRect(out var iwr);
        var w2 = Timer.CardRect();
        Check("穿透：窗口那块铺了接输入小窗（矩形 = 窗）",
              Timer.InputWindowShown
              && MathF.Abs(iwr.MinX - w2.MinX) < 1.5f && MathF.Abs(iwr.MinY - w2.MinY) < 1.5f
              && MathF.Abs(iwr.MaxX - w2.MaxX) < 1.5f && MathF.Abs(iwr.MaxY - w2.MaxY) < 1.5f,
              $"窗 {iwr.MinX:F0},{iwr.MinY:F0}-{iwr.MaxX:F0},{iwr.MaxY:F0}");
        Timer.StopFromUi();
        Timer.TickForTest();
        Check("停止：接输入小窗立刻收掉", !Timer.InputWindowShown);
        SetPassThroughFromUi(false);

        // ⑫ 课堂窗自动穿透（记事本 / 课件可交互），关窗恢复
        SetPassThroughFromUi(false);
        Timer.OpenFromUi();
        Check("课堂窗：打开自动切穿透", PassThrough);
        Timer.StopFromUi();
        Check("课堂窗：关掉自动恢复非穿透", !PassThrough);

        // ⑬ UiState 与引擎一致
        Timer.OpenFromUi();
        var st = Host.State;
        Check("UiState：Timer* 与引擎一致",
              st.TimerCardOpen == Timer.CardOpen && st.TimerSettingsOpen == Timer.SettingsOpen
              && st.TimerMode == Timer.Kind);
        Timer.StopFromUi(); SettleFrames(100);

        // ⑭ 「时间」档（2026-11-16）：HH:mm / 无开始重置 / 收起 48 高·按数字算宽 /
        //    文档自动挂回 / × 抑制 / 手动打开清抑制 / 偏好跨重启
        {
            void OpenFakeDoc(string key)
            {
                CloseDocument();
                var specs = new List<DocPages.Spec>();
                for (int i = 0; i < 4; i++)
                    specs.Add(new DocPages.Spec
                    {
                        Kind = 0, Source = "clock-test.png", SourceIndex = i,
                        OutW = 800, OutH = 1120,
                    });
                DocPageWorker = false;
                StartDocViewForTest(specs, "时钟测试.pdf", key);
                DocView.Generator = sp => FakeDocPageBgra(sp.OutW, sp.OutH, 246, 246, 248);
                SettleFrames(80);
            }

            Timer.StopFromUi();
            Timer.OpenFromUi();
            var cw = TimerWin.CardRect(Timer.CardRect(), U(), false);
            float clu = TimerWin.Layout(cw, U());

            Timer.StartFromUi(TimerMode.Countdown, 300f);   // 后台跑一个，验"切到时间不打断计时"
            ClickRect(TimerWin.TabRect(cw, clu, 3));
            Check("时间：切过去不打断后台倒计时", Timer.Kind == TimerMode.Clock && Timer.TabRunning(0));
            string t = Timer.DisplayText();
            bool hhmm = t.Length == 5 && t[2] == ':'
                        && t[0] >= '0' && t[0] <= '9' && t[1] >= '0' && t[1] <= '9'
                        && t[3] >= '0' && t[3] <= '9' && t[4] >= '0' && t[4] <= '9';
            Check("时间：显示 HH:mm（24 小时、不含秒）", Timer.Kind == TimerMode.Clock && hhmm, t);
            Check("时间：纯函数 ClockText 补零/24 小时",
                  TimerWin.ClockText(new DateTime(2026, 11, 16, 9, 5, 0)) == "09:05"
                  && TimerWin.ClockText(new DateTime(2026, 11, 16, 23, 59, 0)) == "23:59");

            Check("时间：切过去只要一帧（分钟边界），不跟 60fps", Timer.WantsFrame);
            Timer.TickForTest();
            Check("时间：分钟 tick 之后不再连续要帧", !Timer.WantsFrame);

            TimerZone ZC(in RectF r) => TimerWin.ZoneAt(cw, clu, (r.MinX + r.MaxX) * 0.5f,
                                                       (r.MinY + r.MaxY) * 0.5f, false, false, false, true);
            Check("时间：开始 / 重置 / 分段 / 数字都不再是动作热区",
                  ZC(TimerWin.BtnRect(cw, clu, TimerZone.Start)) == TimerZone.Body
                  && ZC(TimerWin.BtnRect(cw, clu, TimerZone.Reset)) == TimerZone.Body
                  && ZC(TimerWin.BtnRect(cw, clu, TimerZone.Lap)) == TimerZone.Body
                  && ZC(TimerWin.ValueRect(cw, clu)) == TimerZone.Body
                  && ZC(TimerWin.TabRect(cw, clu, 3)) == TimerZone.Tab3
                  && ZC(TimerWin.BtnRect(cw, clu, TimerZone.Close)) == TimerZone.Close);
            ClickRect(TimerWin.BtnRect(cw, clu, TimerZone.Start));
            Check("时间：点开始位置不会启动（无运行态、模式不变）",
                  !Timer.Active && !Timer.Paused && Timer.Kind == TimerMode.Clock);

            // 秒表收起：隐藏 .cc
            ClickRect(TimerWin.TabRect(cw, clu, 2));
            Timer.StartFromUi(TimerMode.Stopwatch, 0f);
            SettleFrames(40);
            Timer.TickForTest();
            string fullSw = Timer.DisplayText();
            ClickRect(TimerWin.BtnRect(cw, clu, TimerZone.Minimize));
            string minSw = Timer.MinimalText();
            Check("秒表：全卡保留百分秒、收起只留 MM:SS",
                  fullSw.Contains('.') && !minSw.Contains('.') && minSw.Length == 5,
                  $"{fullSw} → {minSw}");
            ClickRect(TimerWin.MinimalDigitsRect(Timer.CardRect(), U()));

            // 四种模式收起：高都是 48，宽度各自按自己的数字算（2026-11-17 不再固定 206）
            bool allMin = true;
            var minWidths = new System.Collections.Generic.List<string>();
            for (int i = 0; i < TimerWin.ModeCount; i++)
            {
                var cc = TimerWin.CardRect(Timer.CardRect(), U(), false);
                float cclu = TimerWin.Layout(cc, U());
                ClickRect(TimerWin.TabRect(cc, cclu, i));
                ClickRect(TimerWin.BtnRect(cc, cclu, TimerZone.Minimize));
                var mr = Timer.CardRect();
                float want = TimerWin.MinWidthFor(Timer.MinimalText(), U());
                minWidths.Add($"{Timer.MinimalText()}={mr.MaxX - mr.MinX:F0}(应{want:F0})");
                allMin &= Timer.Minimized
                          && MathF.Abs(mr.MaxY - mr.MinY - TimerWin.MinDH * U()) < 1.5f
                          && MathF.Abs((mr.MaxX - mr.MinX) - want) < 1.5f;
                ClickRect(TimerWin.MinimalDigitsRect(mr, U()));
            }
            Check("收起几何：高 48 / 宽度按数字长度算（四种模式）", allMin,
                  string.Join("  ", minWidths));

            // 时间 + 收起 → 偏好 → 模拟重启
            var c3 = TimerWin.CardRect(Timer.CardRect(), U(), false);
            float c3lu = TimerWin.Layout(c3, U());
            ClickRect(TimerWin.TabRect(c3, c3lu, 3));
            ClickRect(TimerWin.BtnRect(c3, c3lu, TimerZone.Minimize));
            Check("时间：收起态数字仍是 HH:mm", Timer.Minimized && Timer.MinimalText().Length == 5,
                  Timer.MinimalText());
            Check("偏好：timerKind=3 / timerMinimized=1 / timerCardOpen=1",
                  GetUiPref("timerKind") == "3" && GetUiPref("timerMinimized") == "1"
                  && GetUiPref("timerCardOpen") == "1",
                  $"kind={GetUiPref("timerKind")} min={GetUiPref("timerMinimized")} open={GetUiPref("timerCardOpen")}");
            Timer.ReloadPrefsForTest();
            SetPassThroughFromUi(false);       // 模拟新进程：不是"手动开窗强制穿透"那条路
            Check("模拟重启：读回「时间」+ 收起，但窗口不自己开",
                  Timer.Kind == TimerMode.Clock && Timer.Minimized && !Timer.CardOpen && !Timer.ClockClosed);

            // 进文档：自动挂回（收起 48 高、宽度按数字算）
            OpenFakeDoc("clock-auto-1");
            var aw = Timer.CardRect();
            float awWant = TimerWin.MinWidthFor(Timer.MinimalText(), U());
            Check("文档打开：时间挂钟自动挂回（收起态宽度按数字算）",
                  Timer.CardOpen && Timer.Minimized
                  && MathF.Abs((aw.MaxX - aw.MinX) - awWant) < 1.5f
                  && MathF.Abs(aw.MaxY - aw.MinY - TimerWin.MinDH * U()) < 1.5f,
                  $"{aw.MaxX - aw.MinX:F0}×{aw.MaxY - aw.MinY:F0}（应宽 {awWant:F0}）");

            // 点整框还原 → × 关窗 = 以后不再自动挂回
            ClickRect(TimerWin.MinimalDigitsRect(Timer.CardRect(), U()));
            Check("收起：点整框还原成完整卡片", !Timer.Minimized && Timer.CardOpen);
            var fw = TimerWin.CardRect(Timer.CardRect(), U(), false);
            float flu = TimerWin.Layout(fw, U());
            ClickRect(TimerWin.BtnRect(fw, flu, TimerZone.Close));
            Check("时间档 ×：记下 clockClosed 并关窗", Timer.ClockClosed && !Timer.CardOpen);
            Check("偏好：timerClockClosed=1、timerCardOpen 清掉",
                  GetUiPref("timerClockClosed") == "1" && GetUiPref("timerCardOpen") == null);
            CloseDocument();
            OpenFakeDoc("clock-auto-2");
            Check("× 关过后再进文档：不自动挂回", !Timer.CardOpen && Timer.ClockClosed);

            // 手动打开 = 清抑制（再模拟一次重启，确认偏好里真的清掉了）
            Timer.OpenFromUi();
            Check("手动打开：清掉 clockClosed（下次文档仍会挂回）",
                  !Timer.ClockClosed && Timer.CardOpen);
            Timer.ReloadPrefsForTest();
            Check("手动打开并重启：窗口不自己开、抑制已清",
                  !Timer.CardOpen && !Timer.ClockClosed);
            CloseDocument();
            OpenFakeDoc("clock-auto-3");
            Check("手动打开后进文档：照常挂回（按展开态）",
                  Timer.CardOpen && !Timer.Minimized && Timer.Kind == TimerMode.Clock);
            CloseDocument();
            Timer.StopFromUi(); SettleFrames(80);
        }

        // ⑮ 计时器 × 文档（2026-11-16 用户报：PDF 开着点「更多 → 计时器」，PDF 消失）
        TimerOverDocGroup(Check);

        Console.WriteLine();
        Console.WriteLine($"  合计 {pass + fail} 项：通过 {pass}，失败 {fail}");
        if (fail > 0) ExitCode = 1;
        _quit = true;
    }

    /// <summary>`--rolltest`：点名窗（人数 / 抽奖定格 / 去重池 / 三列 / 名单 / 快捷态 / 拖动）。</summary>
    private void RollTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 课堂点名自检（独立窗：人数 / 抽奖定格 / 去重池 / 三列 / 名单 / 快捷态 / 接输入小窗）===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-44} {detail}");
        }
        void ClickRoll(float x, float y) { Roll.PointerDownForTest(x, y); Roll.PointerUpForTest(x, y); }
        void ClickRect(in RectF r) => ClickRoll((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        void RunRollToEnd()
        {
            double t0 = NowMs;
            while (Roll.RollingNow && NowMs - t0 < 3000) { DrainMessages(); Thread.Sleep(10); Roll.TickForTest(); }
        }
        float U() => Roll.Unit();

        Roll.CloseFromUi();
        SetPassThroughFromUi(false);
        Roll.SetSeedForTest(12345);
        string noNames = Path.Combine(SelfTestTemp.Root, "inkteach-no-names.txt");
        try { File.Delete(noNames); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        RollCard.NamesPathOverride = noNames;
        Roll.ReloadNamesFromUi();
        SettleFrames(100);

        // ① 打开：900×500；待抽态；无名单 = 1..60
        Roll.OpenFromUi();
        var win = Roll.CardRect();
        Check("打开：窗口开着、待抽态", Roll.CardOpen && Roll.SettingsOpen && !Roll.RollingNow);
        Check("尺寸：900×500 逻辑",
              MathF.Abs(win.MaxX - win.MinX - RollWin.DW * U()) < 1.5f
              && MathF.Abs(win.MaxY - win.MinY - RollWin.DH * U()) < 1.5f,
              $"{win.MaxX - win.MinX:F0}×{win.MaxY - win.MinY:F0}");
        Check("无名单：候选 = 1..60", !Roll.HasNames && Roll.TotalNow == 60, $"{Roll.TotalNow}");

        // ② 命中：−/＋/抽奖/池重置/名单/重读/关闭
        var card = Roll.CardRect();
        float u = U();
        float MCX(in RectF r) => (r.MinX + r.MaxX) * 0.5f;
        float MCY(in RectF r) => (r.MinY + r.MaxY) * 0.5f;
        Check("命中：− / ＋ / 抽奖 / 池重置 / 重读 / 关闭 都判对",
              RollWin.ZoneAt(card, u, MCX(RollWin.MinusRect(card, u)), MCY(RollWin.MinusRect(card, u))) == RollZone.CountMinus
              && RollWin.ZoneAt(card, u, MCX(RollWin.PlusRect(card, u)), MCY(RollWin.PlusRect(card, u))) == RollZone.CountPlus
              && RollWin.ZoneAt(card, u, MCX(RollWin.DrawRect(card, u)), MCY(RollWin.DrawRect(card, u))) == RollZone.Draw
              && RollWin.ZoneAt(card, u, MCX(RollWin.PoolResetRect(card, u)), MCY(RollWin.PoolResetRect(card, u))) == RollZone.PoolReset

              && RollWin.ZoneAt(card, u, MCX(RollWin.ReloadRect(card, u)), MCY(RollWin.ReloadRect(card, u))) == RollZone.Reload
              && RollWin.ZoneAt(card, u, MCX(RollWin.CloseRect(card, u)), MCY(RollWin.CloseRect(card, u))) == RollZone.Close);

        // ③ 人数夹取：1..60
        for (int i = 0; i < 8; i++) ClickRect(RollWin.MinusRect(card, u));
        Check("人数：夹到 1", Roll.CountNow == 1, $"{Roll.CountNow}");
        ClickRect(RollWin.PlusRect(card, u));
        Check("人数：＋ → 2", Roll.CountNow == 2, $"{Roll.CountNow}");

        // ④ 抽奖：滚动要帧 → 750ms 定格；池 60−2
        ClickRect(RollWin.DrawRect(card, u));
        Check("抽奖：进入滚动、要连续帧", Roll.RollingNow && Roll.WantsFrame);
        RunRollToEnd();
        Check("定格：结果 2 条、不重复、池剩 58",
              !Roll.RollingNow && Roll.ResultNow.Length == 2 && Roll.ResultNow.Distinct().Count() == 2 && Roll.PoolNow == 58,
              $"结果 {Roll.ResultNow.Length}、池 {Roll.PoolNow}");
        Check("定格后：不要帧", !Roll.WantsFrame);

        // ⑤ 再抽：两轮不重叠；池重置回满
        var first = Roll.ResultNow.ToArray();
        ClickRect(RollWin.DrawRect(card, u));
        RunRollToEnd();
        bool noOverlap = !first.Intersect(Roll.ResultNow).Any();
        Check("再抽：去重生效（池 58→56）", noOverlap && Roll.PoolNow == 56, $"池 {Roll.PoolNow}");
        ClickRect(RollWin.PoolResetRect(card, u));
        Check("池重置：回满 60、已抽归零", Roll.PoolNow == 60 && Roll.DrawnNow == 0, $"池 {Roll.PoolNow}");

        // ⑥ 名牌排布：一次 12 人。
        // 2026-10-05 重设计：结果不再是"1/2/3 列纯文字"（那是照搬的版式），
        // 而是**圆角名牌按名换行**——所以这条判据换成"每个名字都排得进去、且不越出结果区"。
        for (int i = 0; i < 10; i++) ClickRect(RollWin.PlusRect(card, u));
        Check("人数：拉到 12", Roll.CountNow == 12, $"{Roll.CountNow}");
        ClickRect(RollWin.DrawRect(card, u));
        RunRollToEnd();
        var area12 = RollWin.ResultsRect(card, u);
        var chips12 = RollWin.Chips(area12, Roll.ResultNow, u);
        bool chipsFit = chips12.Count == 12
            && chips12.All(c => c.R.MinX >= area12.MinX - 0.5f && c.R.MaxX <= area12.MaxX + 0.5f
                             && c.R.MinY >= area12.MinY - 0.5f && c.R.MaxY <= area12.MaxY + 0.5f);
        Check("12 人：结果 12 条、不重复、名牌全部排在结果区内",
              Roll.ResultNow.Length == 12 && Roll.ResultNow.Distinct().Count() == 12 && chipsFit,
              $"结果 {Roll.ResultNow.Length} 条 / 排出 {chips12.Count} 个名牌");

        // ⑥.5 学号范围可调（无名单）：1–N
        {
            Roll.SetMaxForTest(45);
            Check("学号范围：设成 45 → 候选 45", Roll.TotalNow == 45, $"{Roll.TotalNow}");
            card = Roll.CardRect();
            ClickRect(RollWin.NumMinusRect(card, u));
            Check("学号范围：− → 44", Roll.MaxNumNow == 44, $"{Roll.MaxNumNow}");
            ClickRect(RollWin.NumPlusRect(card, u));
            ClickRect(RollWin.NumPlusRect(card, u));
            Check("学号范围：＋＋ → 46", Roll.MaxNumNow == 46, $"{Roll.MaxNumNow}");
            ClickRect(RollWin.DrawRect(card, u));
            RunRollToEnd();
            Check("范围抽取：结果都在 1–46",
                  Roll.ResultNow.Length == Roll.CountNow
                  && Roll.ResultNow.All(x => int.TryParse(x, out int v) && v >= 1 && v <= 46),
                  string.Join("、", Roll.ResultNow));
        }

        // ⑦ 名单：临时 Names.txt → 重读 → 抽出来的是名字
        string namesPath = Path.Combine(SelfTestTemp.Root, "inkteach-names-test.txt");
        File.WriteAllLines(namesPath, new[] { "# 注释行", "张三", "李四", "王五" });
        RollCard.NamesPathOverride = namesPath;
        Roll.ReloadNamesFromUi();
        Check("名单：读入 3 人（注释不算）、人数夹到 3",
              Roll.Names.Length == 3 && Roll.HasNames && Roll.CountNow == 3, $"{Roll.Names.Length} 人 / 一次 {Roll.CountNow}");
        ClickRect(RollWin.DrawRect(card, u));
        RunRollToEnd();
        Check("有名单：抽出来的是名字且不重复",
              Roll.ResultNow.Length == 3 && Roll.ResultNow.All(n => Roll.Names.Contains(n))
              && Roll.ResultNow.Distinct().Count() == 3,
              string.Join("、", Roll.ResultNow));

        int maxBeforeNames = Roll.MaxNumNow;
        card = Roll.CardRect();
        ClickRect(RollWin.NumMinusRect(card, u));
        Check("有名单：学号加减不生效", Roll.MaxNumNow == maxBeforeNames, $"{Roll.MaxNumNow}");

        // ⑧ 快捷态：自动抽 1 人、出结果 1.5 秒后自动关
        Roll.CloseFromUi();
        Roll.OpenOneForTest();
        Check("快捷态：自动开抽、一次 1 人", Roll.CardOpen && Roll.RollingNow && Roll.CountNow == 1,
              $"rolling={Roll.RollingNow} count={Roll.CountNow}");
        RunRollToEnd();
        Check("快捷态：出结果 1 条（池已抽空 → 自动重置后再抽）",
              !Roll.RollingNow && Roll.ResultNow.Length == 1, $"结果 {Roll.ResultNow.Length}");
        double t1 = NowMs;
        while (Roll.CardOpen && NowMs - t1 < 3000) { DrainMessages(); Thread.Sleep(10); Roll.TickForTest(); }
        Check("快捷态：1.5 秒后自动关窗", !Roll.CardOpen);

        // ⑨ 关闭按钮
        Roll.OpenFromUi();
        card = Roll.CardRect();
        ClickRect(RollWin.CloseRect(card, u));
        Check("✕：关窗", !Roll.CardOpen);

        // ⑩ 真拖动：按住空白才跟手；松手后移动一步都不许动
        {
            Roll.OpenFromUi();
            SettleFrames(200);
            Roll.TickForTest();           // 同步穿透接输入小窗
            SettleFrames(200);
            card = Roll.CardRect();
            float bx = card.MinX + 120f * u;
            float by = card.MaxY - 40f * u;
            float tx2 = bx + 120f * u, ty2 = by - 80f * u;
            SendMouse((int)bx, (int)by, 0);                               SettleFrames(60);
            SendMouse((int)bx, (int)by, Native.MOUSEEVENTF_LEFTDOWN);     SettleFrames(60);
            for (int i = 1; i <= 8; i++)
            {
                SendMouse((int)(bx + (tx2 - bx) * i / 8f), (int)(by + (ty2 - by) * i / 8f), 0);
                SettleFrames(20);
            }
            SendMouse((int)tx2, (int)ty2, Native.MOUSEEVENTF_LEFTUP);     SettleFrames(250);
            var moved = Roll.CardRect();
            Check("真拖动：按住空白跟手",
                  moved.MinX > card.MinX + 40f * U() || moved.MinY < card.MinY - 20f * U(),
                  $"({card.MinX:F0},{card.MinY:F0}) → ({moved.MinX:F0},{moved.MinY:F0})");
            for (int i = 1; i <= 8; i++)
            {
                SendMouse(_virtualX + _virtualW * i / 9, _virtualY + _virtualH * i / 9, 0);
                SettleFrames(20);
            }
            SettleFrames(150);
            var after = Roll.CardRect();
            Check("松手后移动：窗口不动",
                  MathF.Abs(after.MinX - moved.MinX) < 1.5f && MathF.Abs(after.MinY - moved.MinY) < 1.5f);
            Roll.CloseFromUi();
            SettleFrames(120);
        }

        // ⑪ 穿透：接输入小窗 = 窗口矩形；关窗即收
        Roll.OpenFromUi();
        SetPassThroughFromUi(true);
        Roll.TickForTest();
        Roll.InputWindowRect(out var iwr);
        var w3 = Roll.CardRect();
        Check("穿透：窗口那块铺了接输入小窗（矩形 = 窗）",
              Roll.InputWindowShown
              && MathF.Abs(iwr.MinX - w3.MinX) < 1.5f && MathF.Abs(iwr.MinY - w3.MinY) < 1.5f
              && MathF.Abs(iwr.MaxX - w3.MaxX) < 1.5f && MathF.Abs(iwr.MaxY - w3.MaxY) < 1.5f,
              $"窗 {iwr.MinX:F0},{iwr.MinY:F0}-{iwr.MaxX:F0},{iwr.MaxY:F0}");
        Roll.CloseFromUi();
        Roll.TickForTest();
        Check("✕：关窗、接输入小窗收掉", !Roll.CardOpen && !Roll.InputWindowShown);
        SetPassThroughFromUi(false);

        // ⑫ 课堂窗自动穿透 + 恢复
        SetPassThroughFromUi(false);
        Roll.OpenFromUi();
        Check("点名窗：打开自动切穿透", PassThrough);
        Roll.CloseFromUi();
        Check("点名窗：关掉自动恢复非穿透", !PassThrough);

        // ⑬ UiState 一致
        Roll.OpenFromUi();
        Check("UiState：RollCardOpen / RollSettingsOpen 与引擎一致",
              Host.State.RollCardOpen == Roll.CardOpen && Host.State.RollSettingsOpen == Roll.SettingsOpen);
        Roll.CloseFromUi();

        // 收尾：清掉测试名单与覆盖
        RollCard.NamesPathOverride = null;
        Roll.ReloadNamesFromUi();
        try { File.Delete(namesPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        try { File.Delete(noNames); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        SettleFrames(100);

        Console.WriteLine();
        Console.WriteLine($"  合计 {pass + fail} 项：通过 {pass}，失败 {fail}");
        if (fail > 0) ExitCode = 1;
        _quit = true;
    }
}
