// [职责] 课堂自习系统 L2 E2E 自检（--noisetest：入口/穿透小窗/声学能量/三名自选/交互持久化/讲题免检/自习壁纸/作息课间/境界年谱/异常/白板共存）与多状态高清离屏出图（--noiseshow：24 张 PNG）。
// [测试] --noisetest / --noiseshow
using System.Numerics;
using System.Runtime.InteropServices;
using InkEngine;
using InkLocalization;
using InkUi;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
namespace InkTeach;
internal static class NoiseMeterTest
{
    private const int ShotW = 1920, ShotH = 1080;
    private static int s_pass, s_fail;
    private static void Check(string name, bool ok, string detail = "")
    {
        if (ok) s_pass++; else s_fail++;
        Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-40} {detail}");
    }
    private static float Area(in RectF r) => MathF.Max(0f, r.MaxX - r.MinX) * MathF.Max(0f, r.MaxY - r.MinY);
    private static bool SameRect(in RectF a, in RectF b)
        => MathF.Abs(a.MinX - b.MinX) < 0.01f && MathF.Abs(a.MinY - b.MinY) < 0.01f
           && MathF.Abs(a.MaxX - b.MaxX) < 0.01f && MathF.Abs(a.MaxY - b.MaxY) < 0.01f;
    // =====================================================================
    //  --noisetest
    // =====================================================================
    internal static int Run(App app)
    {
        s_pass = s_fail = 0;
        Console.WriteLine();
        Console.WriteLine("=== 课堂实时分贝仪 E2E 自检 ===");
        try
        {
            TestEntryAndInputWindows(app);
            TestAcousticEnergy(app);
            TestInteractionsAndPersistence(app);
            TestTitleAndSchedule(app);
            TestLectureGuardAndWallpaper(app);
            TestFaultAndBoard(app);
            TestRealmYearbook(app);
            NoiseStudyV5Test.RunE2E(app, Check);
        }
        finally
        {
            app.NoiseMeter.SetMockCaptureStatusForTest(null);
            app.NoiseMeter.ClearSimulatedDbForTest();
            app.NoiseMeter.SetMockWallClockForTest(null);
            app.NoiseMeter.SetMockLocalSecondsOfDayForTest(null);
            app.NoiseMeter.Logic.Config.WallpaperOn = false;
            app.NoiseMeter.Logic.SetManualLecture(false);
            if (app.NoiseMeter.Open) app.NoiseMeter.Close(app);
            app.PassThrough = false;
            foreach (var w in app._windows) app.ApplyPassThroughStyle(w);
        }
        Console.WriteLine($"  合计：{s_pass} 通过 / {s_fail} 失败");
        return s_fail == 0 ? 0 : 1;
    }
    private static void TestEntryAndInputWindows(App app)
    {
        Console.WriteLine("--- 1. 更多第 14 格入口开关 + 2. 穿透态双接输入小窗 ---");
        app.PassThrough = false;
        foreach (var w in app._windows) app.ApplyPassThroughStyle(w);
        app.SetUiFactory(() => new FullUi());
        app.SettleFrames(300);
        var ui = app.CurrentUi as FullUi;
        Check("更多面板 UI 已挂载", ui != null);
        if (ui != null)
        {
            ui.OpenMoreForTest(); app.SettleFrames(250);
            var tile = ui.HubTileRectForTest(14);
            Check("更多→分贝仪：第 1 排第 4 格（14）可用", !tile.IsEmpty && ui.HubTileEnabledForTest(14),
                $"enabled={ui.HubTileEnabledForTest(14)}");
            ClickScreen(app, (tile.MinX + tile.MaxX) * 0.5f * app.UiUnit, (tile.MinY + tile.MaxY) * 0.5f * app.UiUnit);
            app.SettleFrames(250);
            Check("点分贝仪格：关「更多」并开启分贝仪（UiState 同步）",
                !ui.MoreOpenForTest && app.NoiseMeter.Open && app.Host.State.NoiseMeterOpen,
                $"More={ui.MoreOpenForTest} Open={app.NoiseMeter.Open} UiState={app.Host.State.NoiseMeterOpen}");
            ui.OpenMoreForTest(); app.SettleFrames(250);
            var tile2 = ui.HubTileRectForTest(14);
            ClickScreen(app, (tile2.MinX + tile2.MaxX) * 0.5f * app.UiUnit, (tile2.MinY + tile2.MaxY) * 0.5f * app.UiUnit);
            app.SettleFrames(250);
            Check("再次打开「更多」点分贝仪格：关闭常驻分贝仪（UiState 同步）",
                !ui.MoreOpenForTest && !app.NoiseMeter.Open && !app.Host.State.NoiseMeterOpen,
                $"More={ui.MoreOpenForTest} Open={app.NoiseMeter.Open} UiState={app.Host.State.NoiseMeterOpen}");
        }
        var s = app.NoiseMeter;
        if (s.Open) s.Close(app);
        app.SetPassThrough(true, restoreBoard: false);
        s.OpenFromUi(app); app.SettleFrames(80);
        Check("穿透态开窗：仅徽章接输入小窗显示", s.BadgeInputShownForTest && !s.PopoverInputShownForTest,
            $"badge={s.BadgeInputShownForTest} popover={s.PopoverInputShownForTest}");
        ClickBadge(app); s.SyncInputWindows(app);
        Check("点徽章开弹层：徽章+弹层小窗都显示", s.BadgeInputShownForTest && s.PopoverInputShownForTest,
            $"badge={s.BadgeInputShownForTest} popover={s.PopoverInputShownForTest}");
        s.DismissPopover(app); s.SyncInputWindows(app);
        Check("收弹层：弹层小窗隐藏、徽章小窗仍在", s.BadgeInputShownForTest && !s.PopoverInputShownForTest,
            $"badge={s.BadgeInputShownForTest} popover={s.PopoverInputShownForTest}");
        s.Close(app);
        Check("关分贝仪：两个接输入小窗全部隐藏", !s.InputWindowsShownForTest && !s.Open);
        app.SetPassThrough(false, restoreBoard: false);
        app.SettleFrames(60);
    }
    private static void TestAcousticEnergy(App app)
    {
        Console.WriteLine("--- 3. 声学与能量闭环（模拟分贝 + 时间步进） ---");
        var s = app.NoiseMeter;
        if (s.Open) s.Close(app);
        app.PassThrough = false;
        s.SetMockCaptureStatusForTest(null);
        s.OpenFromUi(app);
        s.Logic.ResetAllToDefaults(); s.Logic.Config.SetXianxiaMode();
        s.SetPopoverForTest(false, NoisePopoverTab.Monitor);
        var l = s.Logic;
        double now = 1000.0;
        s.InjectSimulatedDbForTest(38f);
        for (int i = 0; i < 50; i++) { s.StepAtForTest(app, now); now += 100.0; }
        Check("38 dB 安静绿且能量增长",
            l.Zone == NoiseZone.Quiet && l.DisplayDb is >= 36 and <= 40 && l.Energy > 0f,
            $"zone={l.Zone} db={l.DisplayDb} energy={l.Energy:F4}");
        var quietBadge = s.BadgeRectNow(app);
        s.InjectSimulatedDbForTest(76f);
        for (int i = 0; i < 8; i++) { s.StepAtForTest(app, now); now += 100.0; }
        Check("0.8s 76 dB 掉笔尖峰：绝不触红", l.ExceedCount == 0 && !l.InAlert && l.Zone != NoiseZone.Alert,
            $"zone={l.Zone} count={l.ExceedCount} accum={l.ExceedAccumSec:F2}");
        for (int i = 0; i < 52; i++) { s.StepAtForTest(app, now); now += 100.0; }
        var alertBadge = s.BadgeRectNow(app);
        var screen = new RectF { MinX = app._virtualX, MinY = app._virtualY, MaxX = app._virtualX + app._virtualW, MaxY = app._virtualY + app._virtualH };
        Check("持续 5.2s 76 dB：触红且只计一次", l.Zone == NoiseZone.Alert && l.InAlert && l.ExceedCount == 1,
            $"zone={l.Zone} count={l.ExceedCount} alertAnim={l.AlertAnim:F2}");
        Check("触红：全屏警示生效、徽章明显放大且不越屏",
            s.HasFullScreenEffect && Area(alertBadge) > Area(quietBadge) * 1.4f
            && alertBadge.MinX >= screen.MinX && alertBadge.MaxX <= screen.MaxX
            && alertBadge.MinY >= screen.MinY && alertBadge.MaxY <= screen.MaxY,
            $"quiet={Area(quietBadge):F0} alert={Area(alertBadge):F0}");
        s.InjectSimulatedDbForTest(40f);
        for (int i = 0; i < 20; i++) { s.StepAtForTest(app, now); now += 100.0; }
        Check("降回 40 dB 持续 2.0s：恢复退出 Alert、全屏效果关闭",
            !l.InAlert && l.Zone != NoiseZone.Alert && !s.HasFullScreenEffect,
            $"zone={l.Zone} inAlert={l.InAlert} effect={s.HasFullScreenEffect} db={l.DisplayDb}");
    }
    private static void TestInteractionsAndPersistence(App app)
    {
        Console.WriteLine("--- 4. 交互与持久化 ---");
        var s = app.NoiseMeter;
        if (!s.Open) s.OpenFromUi(app);
        app.PassThrough = false;
        s.ClearSimulatedDbForTest(); s.SetMockCaptureStatusForTest(null);
        s.Logic.ResetAllToDefaults(); s.SetPopoverForTest(false, NoisePopoverTab.Monitor);
        app.SettleFrames(60);
        var b0 = s.BadgeRectNow(app);
        float cx = (b0.MinX + b0.MaxX) * 0.5f, cy = (b0.MinY + b0.MaxY) * 0.5f;
        s.PointerDown(app, cx, cy); s.PointerMove(app, cx - 160f, cy + 45f); s.PointerUp(app, cx - 160f, cy + 45f);
        var b1 = s.BadgeRectNow(app);
        Check("拖拽移位", b1.MinX < b0.MinX - 100f && b1.MinY > b0.MinY + 20f, $"x {b0.MinX:F0}->{b1.MinX:F0} y {b0.MinY:F0}->{b1.MinY:F0}");
        var grip = NoiseMeterLayout.ResizeGripRect(b1, app.UiUnit);
        float gx = (grip.MinX + grip.MaxX) * 0.5f, gy = (grip.MinY + grip.MaxY) * 0.5f, scale0 = s.Logic.Config.UserScale;
        s.PointerDown(app, gx, gy); s.PointerMove(app, gx + 40f, gy + 20f); s.PointerUp(app, gx + 40f, gy + 20f);
        float scale1 = s.Logic.Config.UserScale;
        Check("角标缩放：右下拖拽放大", scale1 > scale0 + 0.05f, $"scale {scale0:F2}->{scale1:F2}");
        var b2 = s.BadgeRectNow(app);
        var grip2 = NoiseMeterLayout.ResizeGripRect(b2, app.UiUnit);
        float gx2 = (grip2.MinX + grip2.MaxX) * 0.5f, gy2 = (grip2.MinY + grip2.MaxY) * 0.5f;
        s.PointerDown(app, gx2, gy2); s.PointerMove(app, gx2 - 30f, gy2 - 15f); s.PointerUp(app, gx2 - 30f, gy2 - 15f);
        Check("角标缩放：左上拖拽缩小", s.Logic.Config.UserScale < scale1 - 0.05f, $"scale {scale1:F2}->{s.Logic.Config.UserScale:F2}");
        if (s.PopoverOpen) s.DismissPopover(app);
        ClickBadge(app);
        Check("点徽章展开弹层（极简默认一屏）", s.PopoverOpen && s.ActiveTab == NoisePopoverTab.Monitor, $"open={s.PopoverOpen} tab={s.ActiveTab}");
        ClickZone(app, NoiseHitZone.ModeXianxia);
        ClickZone(app, NoiseHitZone.TabEffects);
        Check("切修仙并进页签 → 作息壁纸", s.PopoverOpen && !s.Logic.Config.IsMinimalMode && s.ActiveTab == NoisePopoverTab.Effects);
        ClickZone(app, NoiseHitZone.EffectFiveElements);
        var bFive = s.BadgeRectNow(app);
        Check("特效切换：五气朝元", s.Logic.Config.EffectStyle == NoiseEffectStyle.FiveElements);
        ClickZone(app, NoiseHitZone.EffectThreeFlowers);
        var bThree = s.BadgeRectNow(app);
        Check("特效切换：三花聚顶", s.Logic.Config.EffectStyle == NoiseEffectStyle.ThreeFlowers);
        ClickZone(app, NoiseHitZone.ModeMinimal);
        var bMinimal = s.BadgeRectNow(app);
        Check("顶栏切极简：隐藏页签且零跳动", s.Logic.Config.IsMinimalMode && SameRect(bMinimal, bFive) && SameRect(bFive, bThree));
        ClickZone(app, NoiseHitZone.ModeXianxia); ClickZone(app, NoiseHitZone.TabEffects);
        ClickZone(app, NoiseHitZone.PreviewFinale);
        Check("预览圆满特效开启", s.Logic.FinaleActive && s.Logic.FinaleIsPreview && s.HasFullScreenEffect);
        ClickZone(app, NoiseHitZone.PreviewFinale);
        Check("再次点击停止预览", !s.Logic.FinaleActive && !s.HasFullScreenEffect);
        ClickZone(app, NoiseHitZone.DurPreset3);
        Check("时长快选 120 分钟", s.Logic.Config.TargetMinutes == 120, $"min={s.Logic.Config.TargetMinutes}");
        for (int i = 0; i < 24; i++) ClickZone(app, NoiseHitZone.DurPlus);
        Check("时长步进到上限 240 分钟", s.Logic.Config.TargetMinutes == 240, $"min={s.Logic.Config.TargetMinutes}");
        ClickZone(app, NoiseHitZone.SchedDaily);
        Check("计时方式切换：晚自习作息表", s.Logic.Config.ScheduleMode == NoiseScheduleMode.DailySchedule);
        ClickZone(app, NoiseHitZone.SchedManual);
        ClickZone(app, NoiseHitZone.TabMonitor);
        Check("弹层切回页签 → 监测与阈值", s.ActiveTab == NoisePopoverTab.Monitor);
        var cfg = s.Logic.Config;
        ClickZone(app, NoiseHitZone.PresetExam);
        Check("预设：考试午休 40/48/3", cfg.Preset == NoisePreset.Exam && cfg.YellowDb == 40 && cfg.RedDb == 48 && cfg.HoldSeconds == 3, $"{cfg.Preset} {cfg.YellowDb}/{cfg.RedDb}/{cfg.HoldSeconds}");
        ClickZone(app, NoiseHitZone.PresetDiscussion);
        Check("预设：小组讨论 55/68/8", cfg.Preset == NoisePreset.Discussion && cfg.YellowDb == 55 && cfg.RedDb == 68 && cfg.HoldSeconds == 8, $"{cfg.Preset} {cfg.YellowDb}/{cfg.RedDb}/{cfg.HoldSeconds}");
        ClickZone(app, NoiseHitZone.PresetSelfStudy);
        Check("预设：安静自习 45/55/5", cfg.Preset == NoisePreset.SelfStudy && cfg.YellowDb == 45 && cfg.RedDb == 55 && cfg.HoldSeconds == 5, $"{cfg.Preset} {cfg.YellowDb}/{cfg.RedDb}/{cfg.HoldSeconds}");
        s.SetPopoverForTest(true, NoisePopoverTab.Monitor);
        Native.PostMessage(app._windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(0x1B), IntPtr.Zero);
        Native.PostMessage(app._windows[0].Hwnd, (uint)Native.WM_KEYUP, new IntPtr(0x1B), IntPtr.Zero);
        app.SettleFrames(150);
        Check("Esc 仅收起弹层，不关常驻分贝仪", !s.PopoverOpen && s.Open, $"popover={s.PopoverOpen} open={s.Open}");
        ClickBadge(app);
        if (s.ActiveTab != NoisePopoverTab.Monitor) ClickZone(app, NoiseHitZone.TabMonitor);
        ClickZone(app, NoiseHitZone.ResetDefaults);
        Check("一键恢复默认（阈值/预设/特效/时长/缩放/扣能/校准/开关）",
            cfg.Preset == NoisePreset.SelfStudy && cfg.YellowDb == 45 && cfg.RedDb == 55 && cfg.HoldSeconds == 5
            && cfg.EffectStyle == NoiseEffectStyle.ThreeFlowers && cfg.TargetMinutes == 45
            && MathF.Abs(cfg.UserScale - 1f) < 0.001f && MathF.Abs(cfg.CalibrationOffsetDb) < 0.001f
            && !cfg.SoundAlertOn && cfg.ScreenFlashOn && cfg.DrainLevel == NoiseDrainLevel.Standard && s.Logic.ExceedCount == 0,
            $"{cfg.Preset} {cfg.YellowDb}/{cfg.RedDb}/{cfg.HoldSeconds} eff={cfg.EffectStyle} min={cfg.TargetMinutes}");
        cfg.EffectStyle = NoiseEffectStyle.FiveElements;
        cfg.SetYellowDb(47); cfg.SetRedDb(60); cfg.SetHoldSeconds(6);
        cfg.SetCalibrationOffset(1.5f); cfg.SoundAlertOn = true; cfg.ScreenFlashOn = false;
        cfg.SetTargetMinutes(240); cfg.DrainLevel = NoiseDrainLevel.Strict; cfg.SetUserScale(1.2f);
        s.SavePrefs(app);
        var rectBefore = s.BadgeRectNow(app);
        var rebuilt = new NoiseMeterSession();
        try
        {
            rebuilt.LoadPrefs(app);
            var rc = rebuilt.Logic.Config;
            var rectAfter = rebuilt.BadgeRectNow(app);
            Check("SavePrefs / LoadPrefs 往返（Custom 阈值·特效·时长·扣能·校准·开关·位置·缩放）",
                rc.Preset == NoisePreset.Custom && rc.YellowDb == 47 && rc.RedDb == 60 && rc.HoldSeconds == 6
                && rc.EffectStyle == NoiseEffectStyle.FiveElements && rc.TargetMinutes == 240
                && rc.DrainLevel == NoiseDrainLevel.Strict && MathF.Abs(rc.CalibrationOffsetDb - 1.5f) < 0.01f
                && rc.SoundAlertOn && !rc.ScreenFlashOn && MathF.Abs(rc.UserScale - 1.2f) < 0.01f
                && MathF.Abs(rectAfter.MinX - rectBefore.MinX) < 2f && MathF.Abs(rectAfter.MinY - rectBefore.MinY) < 2f,
                $"{rc.Preset} {rc.YellowDb}/{rc.RedDb}/{rc.HoldSeconds} eff={rc.EffectStyle} min={rc.TargetMinutes} scale={rc.UserScale:F2}");
        }
        finally { rebuilt.Dispose(); }
        cfg.ApplyPreset(NoisePreset.Exam);
        s.SavePrefs(app);
        var presetReload = new NoiseMeterSession();
        try
        {
            presetReload.LoadPrefs(app);
            var pc = presetReload.Logic.Config;
            Check("预设持久化：Exam 不被自定义键顶成 Custom",
                pc.Preset == NoisePreset.Exam && pc.YellowDb == 40 && pc.RedDb == 48 && pc.HoldSeconds == 3,
                $"{pc.Preset} {pc.YellowDb}/{pc.RedDb}/{pc.HoldSeconds}");
        }
        finally { presetReload.Dispose(); }
    }
    private static void TestTitleAndSchedule(App app)
    {
        Console.WriteLine("--- 4b. 双档真模式切换（极简分贝 / 自习修仙）+ 晚自习作息表与课间状态机 ---");
        var s = app.NoiseMeter;
        if (!s.Open) s.OpenFromUi(app);
        app.PassThrough = false;
        s.ClearSimulatedDbForTest(); s.SetMockCaptureStatusForTest(null);
        s.Logic.Config.SetMinimalMode(); s.Logic.ResetAllToDefaults(); s.SavePrefs(app); app.NotifyUiStateChanged(); app.SettleFrames(60);
        var ui = app.CurrentUi as FullUi;
        bool catalogOk = UiCatalog.TryGet("class.noise", out var act) && act.Label == "极简分贝";
        if (!s.PopoverOpen) ClickBadge(app);
        Check("默认极简分贝：无页签 + 入口同步「极简分贝」",
            s.Logic.Config.IsMinimalMode && app.GetUiPref("noiseEffect") == null && app.Host.State.NoiseMeterTitleStyle == 0
            && ui?.HubTileLabelForTest(14) == "极简分贝" && catalogOk && PopRects(app).TabEffects.IsEmpty);
        ClickZone(app, NoiseHitZone.ModeXianxia);
        Check("顶栏切「自习修仙」：展开三页签 + 持久化 + 入口同步",
            !s.Logic.Config.IsMinimalMode && app.GetUiPref("noiseEffect") == "1" && app.Host.State.NoiseMeterTitleStyle == 1
            && ui?.HubTileLabelForTest(14) == "自习修仙" && !PopRects(app).TabEffects.IsEmpty);
        ClickZone(app, NoiseHitZone.TabEffects); ClickZone(app, NoiseHitZone.EffectFiveElements);
        ClickZone(app, NoiseHitZone.ModeMinimal);
        bool memMin = s.Logic.Config.IsMinimalMode && app.GetUiPref("noiseXianxiaStyle") == "2" && ui?.HubTileLabelForTest(14) == "极简分贝";
        ClickZone(app, NoiseHitZone.ModeXianxia);
        Check("切回修仙记住「五气朝元」", memMin && s.Logic.Config.EffectStyle == NoiseEffectStyle.FiveElements);
        var rebuilt = new NoiseMeterSession();
        try { s.SavePrefs(app); rebuilt.LoadPrefs(app); Check("双档模式持久化往返", rebuilt.Logic.Config.EffectStyle == NoiseEffectStyle.FiveElements); }
        finally { rebuilt.Dispose(); }
        s.Logic.Config.SetMinimalMode(); s.SavePrefs(app); app.NotifyUiStateChanged();
        var l = s.Logic;
        l.ResetAllToDefaults();
        l.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers;
        l.Config.ScheduleMode = NoiseScheduleMode.DailySchedule;
        l.Config.SetTargetMinutes(40); l.Config.SetBreakMinutes(10);
        l.Config.SetScheduleStartMinute(19 * 60); l.Config.SetSchedulePeriodCount(3);
        double now = 1000.0, local = 19 * 3600;
        for (int i = 0; i < 9602; i++) { l.Step(now, 40f - 90f, true, out _, local); now += 250; local += 0.25; }
        Check("晚自习作息表：19:40 准点切入课间并触发三花结算",
            l.Phase == NoiseSessionPhase.Break && l.CurrentPeriodIndex == 1 && l.FinaleActive,
            $"phase={l.Phase} period={l.CurrentPeriodIndex} finale={l.FinaleActive}");
        float settled = l.Energy; bool anyAlert = false;
        for (int i = 0; i < 120; i++)
        {
            l.Step(now, 80f - 90f, true, out _, local); now += 250; local += 0.25;
            if (l.InAlert || l.Zone == NoiseZone.Alert) anyAlert = true;
        }
        Check("课间休息 30s 高噪音：不触红、不蓄能、不扣能",
            !anyAlert && l.Zone == NoiseZone.Quiet && !l.EnergyDraining && l.ExceedAccumSec <= 0.001f
            && MathF.Abs(l.Energy - settled) < 0.0005f,
            $"zone={l.Zone} drain={l.EnergyDraining} accum={l.ExceedAccumSec:F3} dE={l.Energy - settled:F4}");
        l.ResetAllToDefaults(); s.SetMockLocalSecondsOfDayForTest(null);
    }
    private static void TestLectureGuardAndWallpaper(App app)
    {
        Console.WriteLine("--- 4c. 讲题免检双保险 + 自习壁纸开关/Esc/白板礼让 ---");
        var s = app.NoiseMeter;
        if (!s.Open) s.OpenFromUi(app);
        app.Host.Commands.SetBoard(false); app.SetPassThrough(false, restoreBoard: false);
        app.SettleFrames(60);
        s.ClearSimulatedDbForTest(); s.SetMockCaptureStatusForTest(null); s.SetMockLocalSecondsOfDayForTest(null);
        var l = s.Logic; l.Config.SetXianxiaMode(); l.ResetAllToDefaults(); s.SetPopoverForTest(true, NoisePopoverTab.Monitor);
        ClickZone(app, NoiseHitZone.PopLecture);
        Check("弹层「讲题」一键开启手动免检", l.ManualLectureOn && l.LectureActive);
        s.InjectSimulatedDbForTest(76f);
        double now = 2000.0;
        for (int i = 0; i < 60; i++) { s.StepAtForTest(app, now); now += 100.0; }
        Check("手动讲题免检：6s 76dB 不触红/不扣能/分贝可见/能量推进",
            !l.InAlert && l.Zone == NoiseZone.Quiet && l.ExceedCount == 0 && !l.EnergyDraining && l.DisplayDb >= 70 && l.Energy > 0f,
            $"zone={l.Zone} db={l.DisplayDb} count={l.ExceedCount} energy={l.Energy:F4}");
        ClickZone(app, NoiseHitZone.PopLecture);
        Check("弹层「讲题」再点关闭手动免检", !l.ManualLectureOn && !l.LectureActive);
        l.ResetAllToDefaults(); s.SetPopoverForTest(false, NoisePopoverTab.Monitor); s.ClearSimulatedDbForTest();
        app._drawing = true; s.StepAtForTest(app, now); app._drawing = false;
        Check("落笔自动触发 20s 讲题免检续期", l.AutoLectureRemainSec > 19f && l.LectureActive, $"remain={l.AutoLectureRemainSec:F1}");
        s.InjectSimulatedDbForTest(76f);
        for (int i = 0; i < 55; i++) { s.StepAtForTest(app, now); now += 100.0; }
        Check("自动免检有效期内 5.5s 76dB：不触红不扣能", !l.InAlert && l.Zone == NoiseZone.Quiet && l.ExceedCount == 0 && !l.EnergyDraining);
        for (int i = 0; i < 210; i++) { s.StepAtForTest(app, now); now += 100.0; }
        Check("自动免检 20s 到期后恢复声学触红", l.InAlert && l.ExceedCount == 1 && l.Zone == NoiseZone.Alert,
            $"alert={l.InAlert} count={l.ExceedCount} remain={l.AutoLectureRemainSec:F1}");
        l.ResetAllToDefaults(); s.SetPopoverForTest(true, NoisePopoverTab.Effects); s.InjectSimulatedDbForTest(39f);
        ClickFullscreenBtn(app);
        Check("徽章 ⛶ 一键进入全屏壁纸且主屏可见", l.Config.WallpaperOn && s.WallpaperVisibleNow(app) && !s.PopoverOpen);
        s.DismissPopover(app); app.SettleFrames(120);
        Check("壁纸离屏位图缓存已准备", s.WallpaperCachedForTest);
        ClickDock(app, 1);
        Check("底栏「换壁纸」切主题并持久化 noiseWpTheme",
            l.Config.WallpaperTheme == NoiseWallpaperTheme.PoetryInk && app.GetUiPref("noiseWpTheme") == "1",
            $"theme={l.Config.WallpaperTheme} pref={app.GetUiPref("noiseWpTheme")}");
        for (int i = 0; i < 3; i++) ClickDock(app, 1);
        Check("壁纸主题循环回默认 0 不写键", l.Config.WallpaperTheme == NoiseWallpaperTheme.MathCosmos && app.GetUiPref("noiseWpTheme") == null);
        int q0 = s.WallpaperQuoteIndexForTest; ClickDock(app, 2);
        Check("底栏「换一句」立即切下一条名言", s.WallpaperQuoteIndexForTest == (q0 + 1) % 7);
        ClickDock(app, 0); Check("底栏「讲题免检」一键切换", l.ManualLectureOn);
        ClickDock(app, 0); Check("底栏讲题免检再点关闭", !l.ManualLectureOn);
        ClickDock(app, 3); Check("底栏「退出全屏」一键取消并释放缓存", !l.Config.WallpaperOn && !s.WallpaperVisibleNow(app) && !s.WallpaperCachedForTest);
        ClickFullscreenBtn(app); app.SettleFrames(100);
        Check("再次点击徽章 ⛶ 进入全屏壁纸", l.Config.WallpaperOn && s.WallpaperVisibleNow(app));
        ClickFullscreenBtn(app);
        Check("全屏态再次点击徽章 ⛶ 缩回角落徽章", !l.Config.WallpaperOn && !s.WallpaperVisibleNow(app) && !s.WallpaperCachedForTest);
        ClickFullscreenBtn(app); app.SettleFrames(100);
        Check("重新进入全屏壁纸（供 Esc 测试）", l.Config.WallpaperOn && s.WallpaperVisibleNow(app));
        Native.PostMessage(app._windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(0x1B), IntPtr.Zero);
        Native.PostMessage(app._windows[0].Hwnd, (uint)Native.WM_KEYUP, new IntPtr(0x1B), IntPtr.Zero);
        app.SettleFrames(150);
        Check("Esc 一键退出全屏并释放缓存", !l.Config.WallpaperOn && !s.WallpaperVisibleNow(app) && !s.WallpaperCachedForTest);
        ClickFullscreenBtn(app);
        app.Host.Commands.SetBoard(true); app.SettleFrames(180);
        Check("切白板自动礼让隐藏壁纸并释放缓存", !s.WallpaperVisibleNow(app) && !s.WallpaperCachedForTest && !s.DockInputShownForTest,
            $"vis={s.WallpaperVisibleNow(app)} cache={s.WallpaperCachedForTest} dockWin={s.DockInputShownForTest}");
        app.Host.Commands.SetBoard(false); app.SettleFrames(180); Check("回主屏壁纸自动恢复可见", s.WallpaperVisibleNow(app) && s.WallpaperCachedForTest);
        l.Config.WallpaperOn = false; s.WallpaperForTest.ReleaseCache(); app.SettleFrames(80);
        app.SetPassThrough(true, restoreBoard: false); l.Config.WallpaperOn = true; s.SyncInputWindows(app);
        Check("穿透态壁纸底栏接输入小窗显示", s.DockInputShownForTest && s.InputWindowsShownForTest);
        s.DismissWallpaper(app); app.SetPassThrough(false, restoreBoard: false);
        var cfg = l.Config; cfg.AutoLectureOn = false; cfg.WallpaperTheme = NoiseWallpaperTheme.PoetryInk; s.SavePrefs(app);
        var rebuilt = new NoiseMeterSession();
        try
        {
            rebuilt.LoadPrefs(app);
            Check("自动落笔免检/壁纸主题持久化往返", !rebuilt.Logic.Config.AutoLectureOn
                && rebuilt.Logic.Config.WallpaperTheme == NoiseWallpaperTheme.PoetryInk
                && app.GetUiPref("noiseAutoLecture") == "0" && app.GetUiPref("noiseWpTheme") == "1");
        }
        finally { rebuilt.Dispose(); }
        l.ResetAllToDefaults(); app._drawing = false; s.SetPopoverForTest(false, NoisePopoverTab.Monitor); app.SettleFrames(80);
    }
    private static void TestRealmYearbook(App app)
    {
        Console.WriteLine("--- 4d. 九境境界年谱：三页签切换 / 5 秒二次确认封存 / 一键续修找回 ---");
        var s = app.NoiseMeter; if (!s.Open) s.OpenFromUi(app); app.PassThrough = false;
        s.Logic.Config.SetXianxiaMode(); s.Logic.ResetAllToDefaults(); var st = s.Logic.Cultivation; st.Load(true, new DateTime(2026, 9, 1));
        var d = new DateTime(2026, 12, 1);
        for (int i = 0; i < 15; i++) st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, d, out _, out _);
        s.SetPopoverForTest(true, NoisePopoverTab.Monitor); app.SettleFrames(40);
        ClickZone(app, NoiseHitZone.TabRealm);
        Check("弹层切第 3 页签 → 境界年谱", s.PopoverOpen && s.ActiveTab == NoisePopoverTab.Realm, $"tab={s.ActiveTab}");
        var rects = PopRects(app);
        Check("境界年谱控件矩形齐备（周期/年谱/封存）", !rects.CycleYear.IsEmpty && !rects.CycleSemester.IsEmpty && !rects.RestoreYear0.IsEmpty && !rects.ArchiveYear.IsEmpty);
        ClickZone(app, NoiseHitZone.ArchiveYear);
        Check("单点封存：仅进入 5 秒二次确认态、不丢数据", st.ArchiveConfirmArmed && st.Archived.Count == 0 && st.Current.TotalPoints == 1500,
            $"armed={st.ArchiveConfirmArmed} archived={st.Archived.Count}");
        ClickZone(app, NoiseHitZone.ArchiveYear);
        Check("5 秒内二次点击：封存本学年并开启新学年", !st.ArchiveConfirmArmed && st.Archived.Count == 1 && st.Current.TotalPoints == 0 && st.Archived[0].TotalPoints == 1500,
            $"archived={st.Archived.Count} cur={st.Current.TotalPoints}");
        st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, d, out _, out _); app.SettleFrames(20);
        ClickZone(app, NoiseHitZone.RestoreYear0);
        Check("一键续修：找回封存学年全部灵气且新学年不丢", st.Current.TotalPoints == 1500 && st.Archived.Count == 1 && st.Archived[0].TotalPoints == 100,
            $"cur={st.Current.TotalPoints} arch={st.Archived[0].TotalPoints}");
        ClickZone(app, NoiseHitZone.CycleSemester); bool sem = st.Current.Cycle == NoiseRealmCycle.Semester;
        ClickZone(app, NoiseHitZone.CycleYear);
        Check("周期切换：一学期 / 一学年", sem && st.Current.Cycle == NoiseRealmCycle.AcademicYear);
        st.HandleArchiveButtonClick(50000, d); st.TickConfirm(54999); bool stillArmed = st.ArchiveConfirmArmed; st.TickConfirm(55000);
        Check("5 秒超时自动退回确认态", stillArmed && !st.ArchiveConfirmArmed && st.RestoreArchivedYear(0, d) && st.Current.TotalPoints == 100);
    }
    private static void ClickDock(App app, int index)
    { var s = app.NoiseMeter; var screen = new RectF { MinX = app._virtualX, MinY = app._virtualY, MaxX = app._virtualX + app._virtualW, MaxY = app._virtualY + app._virtualH };
      var r = NoiseMeterWallpaper.DockButtonRect(screen, app.UiUnit, index); float x = (r.MinX + r.MaxX) * 0.5f, y = (r.MinY + r.MaxY) * 0.5f; s.PointerDown(app, x, y); s.PointerUp(app, x, y); }
    private static void TestFaultAndBoard(App app)
    {
        Console.WriteLine("--- 5. 异常容错 + 6. 白板共存 ---");
        var s = app.NoiseMeter;
        if (!s.Open) s.OpenFromUi(app);
        app.PassThrough = false;
        s.ClearSimulatedDbForTest();
        s.Logic.ResetAllToDefaults();
        s.SetPopoverForTest(true, NoisePopoverTab.Monitor);
        s.SetMockCaptureStatusForTest(NoiseCaptureStatus.NoDevice);
        bool noDev = s.ShowSystemMicActionNow;
        app.SettleFrames(120);
        var rects = PopRects(app);
        Check("NoDevice：显示「打开声音设置」系统入口且不崩溃",
            noDev && s.ShowSystemMicActionNow && s.Open && !rects.RectFor(NoiseHitZone.OpenSystemMic).IsEmpty, $"action={s.ShowSystemMicActionNow}");
        s.SetMockCaptureStatusForTest(NoiseCaptureStatus.AccessDenied);
        app.SettleFrames(120);
        rects = PopRects(app);
        Check("AccessDenied：显示「去开启麦克风权限」系统入口且不崩溃",
            s.ShowSystemMicActionNow && s.Open && !rects.RectFor(NoiseHitZone.OpenSystemMic).IsEmpty, $"action={s.ShowSystemMicActionNow}");
        s.SetMockCaptureStatusForTest(null);
        s.SetPopoverForTest(false, NoisePopoverTab.Monitor);
        s.Close(app);
        app.SetPassThrough(false, restoreBoard: false);
        app.Host.Commands.SetBoard(true); app.Host.Commands.SetTool(Tool.Pen);
        app.Doc.Clear(); app.Doc.ClearHistory();
        app.SettleFrames(120);
        Check("白板基态：BoardOn 且非穿透", app.BoardOn && !app.PassThrough);
        s.OpenFromUi(app);
        Check("白板下开分贝仪：不强切穿透", app.BoardOn && !app.PassThrough && s.Open,
            $"board={app.BoardOn} pass={app.PassThrough} open={s.Open}");
        int before = app.Doc.Strokes.Count;
        DrawStrokeSynthetic(app, app._virtualX + app._virtualW * 0.22f, app._virtualY + app._virtualH * 0.55f, 140f, 40f);
        Check("徽章外区域正常落笔成笔画", app.Doc.Strokes.Count > before, $"strokes {before}->{app.Doc.Strokes.Count}");
        s.Close(app);
    }
    private static void ClickBadge(App app)
    { var s = app.NoiseMeter; var b = s.BadgeRectNow(app); float x = (b.MinX + b.MaxX) * 0.5f, y = (b.MinY + b.MaxY) * 0.5f; s.PointerDown(app, x, y); s.PointerUp(app, x, y); }
    private static void ClickFullscreenBtn(App app)
    { var s = app.NoiseMeter; var r = NoiseMeterLayout.FullscreenButtonRect(s.BadgeRectNow(app), app.UiUnit); float x = (r.MinX + r.MaxX) * 0.5f, y = (r.MinY + r.MaxY) * 0.5f; s.PointerDown(app, x, y); s.PointerUp(app, x, y); }
    private static NoisePopoverRects PopRects(App app)
    { var s = app.NoiseMeter; var screen = new RectF { MinX = app._virtualX, MinY = app._virtualY, MaxX = app._virtualX + app._virtualW, MaxY = app._virtualY + app._virtualH };
      return NoiseMeterLayout.BuildPopover(screen, s.BadgeRectNow(app), app.UiUnit, s.ActiveTab, s.Logic.Config.ScheduleMode, s.ShowSystemMicActionNow, s.Logic.Config.IsMinimalMode); }
    private static void ClickZone(App app, NoiseHitZone zone)
    { var s = app.NoiseMeter; var r = PopRects(app).RectFor(zone); if (r.IsEmpty) return; float x = (r.MinX + r.MaxX) * 0.5f, y = (r.MinY + r.MaxY) * 0.5f; s.PointerDown(app, x, y); s.PointerUp(app, x, y); }
    private static Native.INPUT MouseInput(App app, int x, int y, uint extraFlags)
    {
        var inp = new Native.INPUT { type = Native.INPUT_MOUSE };
        inp.mi.dx = (int)Math.Round((x - app._virtualX) * 65535.0 / Math.Max(1, app._virtualW - 1));
        inp.mi.dy = (int)Math.Round((y - app._virtualY) * 65535.0 / Math.Max(1, app._virtualH - 1));
        inp.mi.dwFlags = Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_ABSOLUTE
                       | Native.MOUSEEVENTF_VIRTUALDESK | extraFlags;
        return inp;
    }
    private static void SendMouse(App app, int x, int y, uint extraFlags)
    {
        var inp = new[] { MouseInput(app, x, y, extraFlags) };
        Native.SendInput(1, inp, Marshal.SizeOf<Native.INPUT>());
    }
    private static void ClickScreen(App app, float x, float y)
    {
        SendMouse(app, (int)x, (int)y, 0); app.SettleFrames(80);
        SendMouse(app, (int)x, (int)y, Native.MOUSEEVENTF_LEFTDOWN); app.SettleFrames(60);
        SendMouse(app, (int)x, (int)y, Native.MOUSEEVENTF_LEFTUP); app.SettleFrames(320);
    }
    private static void DrawStrokeSynthetic(App app, float x, float y, float dx, float dy)
    {
        SendMouse(app, (int)x, (int)y, 0); app.SettleFrames(80);
        SendMouse(app, (int)x, (int)y, Native.MOUSEEVENTF_LEFTDOWN); app.SettleFrames(60);
        for (int i = 1; i <= 4; i++)
        {
            SendMouse(app, (int)(x + dx * i / 4f), (int)(y + dy * i / 4f), 0);
            app.SettleFrames(50);
        }
        SendMouse(app, (int)(x + dx), (int)(y + dy), Native.MOUSEEVENTF_LEFTUP);
        app.SettleFrames(220);
    }
    // =====================================================================
    //  --noiseshow
    // =====================================================================
    internal static void Show(App app, string dir)
    {
        Console.WriteLine(); Console.WriteLine("=== 课堂实时分贝仪多状态高清出图 ===");
        Loc.Initialize("zh-CN"); Directory.CreateDirectory(dir);
        int ox = app._virtualX, oy = app._virtualY, ow = app._virtualW, oh = app._virtualH;
        float od = app.DpiScale, ou = app.UiScale; var oldTheme = app.FloatingTheme;
        app._virtualX = 0; app._virtualY = 0; app._virtualW = ShotW; app._virtualH = ShotH; app.DpiScale = 1f;
        using var ctx = Gfx.D2DDevice.CreateDeviceContext(DeviceContextOptions.None);
        try
        {
            app.NoiseMeter.OpenFromUi(app);
            ShowBadgeShots(app, ctx, app.NoiseMeter, dir); ShowFinaleShots(app, ctx, app.NoiseMeter, dir);
            ShowPopoverShots(app, ctx, app.NoiseMeter, dir); ShowLectureAndWallpaperShots(app, ctx, app.NoiseMeter, dir);
            ShowMorePanel(ctx, dir);
            NoiseStudyV5Test.RenderV5Shots(app, ctx, app.NoiseMeter, dir);
        }
        finally
        {
            app.NoiseMeter.Close(app); app._virtualX = ox; app._virtualY = oy; app._virtualW = ow; app._virtualH = oh;
            app.DpiScale = od; app.UiScale = ou; app.SetFloatingThemeFromUi(oldTheme);
        }
        Console.WriteLine($"  [noiseshow] 完成 → {Path.GetFullPath(dir)}");
    }
    private static void PrepareShot(App app, NoiseMeterSession s, bool dark, float scale)
    {
        app.DpiScale = 1f;
        app.UiScale = scale;
        app.SetFloatingThemeFromUi(MakeTheme(dark));
        s.Logic.Config.SetXianxiaMode();
        s.Logic.ResetAllToDefaults();
        s.Logic.SetPaused(false);
        s.SetPopoverForTest(false, NoisePopoverTab.Monitor);
        s.SetMockCaptureStatusForTest(null);
        s.SetMockLocalSecondsOfDayForTest(null);
        s.ClearSimulatedDbForTest();
        s.InjectSimulatedDbForTest(40f);
        s.SetAnchorForTest(float.NaN, float.NaN);
        s.SetMockWallClockForTest(null);
        s.ResetWallpaperQuoteForTest();
    }
    private static void Shot(App app, ID2D1DeviceContext ctx, NoiseMeterSession s, string dir,
        string file, string caption, bool dark, float scale, Action configure)
    {
        PrepareShot(app, s, dark, scale);
        configure();
        string path = Path.Combine(dir, file);
        bool ok = RenderToPng(ctx, path, c =>
        {
            DrawClassroomBg(c, ShotW, ShotH, dark);
            var screen = new RectF { MinX = 0, MinY = 0, MaxX = ShotW, MaxY = ShotH };
            s.RenderScreenEffects(c, app, screen);
            s.RenderChrome(c, app, screen);
            DrawCaption(c, caption, dark);
        });
        Console.WriteLine(ok ? $"  [noiseshow] 已写出 {Path.GetFullPath(path)}"
                            : $"  [noiseshow] 写出失败 {path}");
    }
    private static void ShowBadgeShots(App app, ID2D1DeviceContext ctx, NoiseMeterSession s, string dir)
    {
        void B(string f, string cap, bool dark, Action cfg) => Shot(app, ctx, s, dir, f, cap, dark, 1f, cfg);
        B("01-quiet-light.png", "01 · 浅色 · 宝石翠绿呼吸灯 41 dB · 三花聚顶", false, () =>
        { s.InjectSimulatedDbForTest(41f); Warm(s.Logic, 41f, 0.45f, 2); });
        B("02-quiet-dark.png", "02 · 深色 · 宝石翠绿呼吸灯 39 dB · 五气朝元", true, () =>
        { s.InjectSimulatedDbForTest(39f); s.Logic.Config.EffectStyle = NoiseEffectStyle.FiveElements; Warm(s.Logic, 39f, 0.65f, 2); });
        B("03-caution-accum.png", "03 · 浅色 · 鲜亮金琥珀呼吸灯 58 dB · 底沿 5s 蓄能条", false, () =>
        {
            s.InjectSimulatedDbForTest(58f); var l = s.Logic; double now = 0; int g = 0;
            StepDb(l, ref now, 58f, 100);
            while (!l.InAlert && l.ExceedProgress < 0.68f && g++ < 200) StepDb(l, ref now, 58f, 100);
        });
        B("04-alert-fullscreen-red.png", "04 · 深色课堂 · 66 dB 红底放大 + 无缝满屏四边红光 + 能量流失", true, () =>
        {
            s.InjectSimulatedDbForTest(66f); var l = s.Logic; double now = 0; int g = 0;
            while (!l.InAlert && g++ < 200) StepDb(l, ref now, 66f, 50);
            for (int i = 0; i < 10 && l.InAlert; i++) StepDb(l, ref now, 66f, 50);
        });
        B("09-break-state-light.png", "09 · 浅色 · 课间休息天蓝呼吸灯 · 课间 08:42（不报警不扣能）", false, () =>
        {
            s.InjectSimulatedDbForTest(41f); var l = s.Logic; l.Config.SetTargetMinutes(1); l.Config.SetBreakMinutes(10);
            double now = 0; int g = 0;
            while (l.Phase != NoiseSessionPhase.Break && g++ < 600) StepDb(l, ref now, 41f, 250);
            for (int i = 0; i < 312; i++) StepDb(l, ref now, 41f, 250);
        });
    }
    private static void ShowFinaleShots(App app, ID2D1DeviceContext ctx, NoiseMeterSession s, string dir)
    {
        void F(string f, string cap, bool dark, float energy, int stage, bool five) => Shot(app, ctx, s, dir, f, cap, dark, 1f, () =>
        {
            s.InjectSimulatedDbForTest(41f); var l = s.Logic;
            if (five) l.Config.EffectStyle = NoiseEffectStyle.FiveElements;
            Warm(l, 41f, energy); l.TriggerPreviewFinale(stage); double now = 0; AdvanceFinale(l, ref now, 0, 3.6);
        });
        F("05-finale-three-flowers-dark.png", "05 · 深色课堂 · 2.0 史诗级「三花聚顶 · 静修圆满」（t = 3.6s）", true, 0.96f, 3, false);
        F("06-finale-three-flowers-light.png", "06 · 浅色白板底 · 2.0 史诗级「三花聚顶」（径向玄金暗幕衬托）", false, 0.96f, 3, false);
        F("07-finale-two-flowers-degraded.png", "07 · 深色课堂 · 2.0「两花聚顶 · 差一步圆满」降阶（含银含苞）", true, 0.66f, 2, false);
        F("08-finale-five-elements-full.png", "08 · 深色课堂 · 2.0 史诗级「五气朝元 · 功德圆满」（t = 3.6s）", true, 0.96f, 5, true);
    }
    private static void ShowPopoverShots(App app, ID2D1DeviceContext ctx, NoiseMeterSession s, string dir)
    {
        void P(string f, string cap, bool dark, Action cfg) => Shot(app, ctx, s, dir, f, cap, dark, 1f, cfg);
        P("10-popover-monitor-light.png", "10 · 浅色 · 默认「极简分贝」无页签纯净弹层（顶栏双档开关 + 噪音标准 + 麦克风提醒 + 励志壁纸 + 退出悬浮窗）", false, () =>
        { s.Logic.Config.SetMinimalMode(); s.InjectSimulatedDbForTest(42f); Warm(s.Logic, 42f, 0f); s.SetPopoverForTest(true, NoisePopoverTab.Monitor); });
        P("11-popover-schedule-dark.png", "11 · 深色 · 「自习修仙」第 2 页签：三花聚顶/五气朝元二选一 + 晚自习作息表 + 壁纸与主操作", true, () =>
        {
            s.InjectSimulatedDbForTest(39f); var l = s.Logic; l.Config.ScheduleMode = NoiseScheduleMode.DailySchedule;
            l.Config.SetTargetMinutes(40); l.Config.SetBreakMinutes(10); l.Config.SetScheduleStartMinute(19 * 60); l.Config.SetSchedulePeriodCount(3);
            Warm(l, 39f, 0.65f); s.SetPopoverForTest(true, NoisePopoverTab.Effects);
        });
        P("19-popover-realm-yearbook.png", "19 · 浅色 · 第 3 页签「境界年谱」：金丹期进度 + 2 条历届执教年谱带「续修」+ 底部执教汇总", false, () =>
        { SeedYearbook(s); s.SetPopoverForTest(true, NoisePopoverTab.Realm); });
        P("20-popover-realm-confirm-dark.png", "20 · 深色 · 境界年谱：点击封存后的 5 秒二次防误触确认高亮态（进度永不删除）", true, () =>
        { SeedYearbook(s); s.SetPopoverForTest(true, NoisePopoverTab.Realm); s.Logic.Cultivation.HandleArchiveButtonClick(app.NowMs, new DateTime(2026, 12, 30)); });
    }
    private static void SeedYearbook(NoiseMeterSession s)
    {
        var st = s.Logic.Cultivation; st.Load(true, new DateTime(2024, 9, 1));
        for (int i = 0; i < 247; i++) st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, new DateTime(2025, 6, 1), out _, out _);
        st.HandleArchiveButtonClick(1000, new DateTime(2025, 9, 1)); st.HandleArchiveButtonClick(2000, new DateTime(2025, 9, 1));
        for (int i = 0; i < 318; i++) st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, new DateTime(2026, 6, 1), out _, out _);
        st.HandleArchiveButtonClick(1000, new DateTime(2026, 9, 1)); st.HandleArchiveButtonClick(2000, new DateTime(2026, 9, 1));
        for (int i = 0; i < 60; i++) st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, new DateTime(2026, 12, 20), out _, out _);
    }
    private static void ShowLectureAndWallpaperShots(App app, ID2D1DeviceContext ctx, NoiseMeterSession s, string dir)
    {
        string p13 = Path.Combine(dir, "13-lecture-guard-badge.png");
        PrepareShot(app, s, false, 1f);
        var l = s.Logic; l.SetManualLecture(true);
        s.InjectSimulatedDbForTest(58f); double now = 0;
        for (int i = 0; i < 12; i++) StepDb(l, ref now, 58f, 100);
        s.SetPopoverForTest(true, NoisePopoverTab.Monitor);
        bool ok13 = RenderToPng(ctx, p13, c =>
        {
            DrawClassroomBg(c, ShotW, ShotH, false);
            var screen = new RectF { MinX = 0, MinY = 0, MaxX = ShotW, MaxY = ShotH };
            s.RenderScreenEffects(c, app, screen); s.RenderChrome(c, app, screen);
            s.SetPopoverForTest(true, NoisePopoverTab.Effects); s.SetAnchorForTest(70f, 60f);
            s.RenderChrome(c, app, screen);
            DrawCaption(c, "13 · 浅色 · 靛蓝呼吸灯「讲题免检」+ 弹层「讲题」高亮 · 页签1「落笔免检」/ 页签2「自习壁纸」", false);
        });
        WriteShot(p13, ok13);
        WallpaperShot(app, ctx, s, dir, "14-wp-math-cosmos.png", "14 · 数海星穹 · 数学壁纸：19:25 大时钟 + 华罗庚名言 + 函数公式水印 + 分贝框 + 4 钮底栏",
            NoiseWallpaperTheme.MathCosmos, () => PrepareWallpaperStudy(app, s, 39f));
        WallpaperShot(app, ctx, s, dir, "15-wp-poetry-ink.png", "15 · 墨韵青绿 · 语文诗词壁纸：青绿叠嶂远山 + 冷月竹影 + 李白名句",
            NoiseWallpaperTheme.PoetryInk, () => PrepareWallpaperStudy(app, s, 39f));
        WallpaperShot(app, ctx, s, dir, "16-wp-xianxia-scroll.png", "16 · 丹青修仙 · 静修书院壁纸：玄金夜境飞檐祥云 + 诸葛亮名句",
            NoiseWallpaperTheme.XianxiaScroll, () => PrepareWallpaperStudy(app, s, 39f));
        WallpaperShot(app, ctx, s, dir, "17-wp-minimal-aurora.png", "17 · 极简分贝 · 纯励志护眼壁纸（无修仙境界条/无倒计时，仅大时钟 + 日期 + 励志名言 + 极简分贝框）",
            NoiseWallpaperTheme.MinimalAurora, () => { s.Logic.Config.SetMinimalMode(); s.InjectSimulatedDbForTest(39f); s.StepAtForTest(app, 1000.0); });
        WallpaperShot(app, ctx, s, dir, "18-wp-with-three-flowers.png", "18 · 丹青修仙壁纸 + 中央时钟淡出 + 2.0 三花聚顶 + ✦ 破境成功 · 晋升「金丹期」 ✦（晚自习下课高光瞬间）",
            NoiseWallpaperTheme.XianxiaScroll, () => PrepareWallpaperFinale(app, s), finale: true);
    }
    private static void PrepareWallpaperStudy(App app, NoiseMeterSession s, float db)
    {
        var l = s.Logic;
        l.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers; l.Config.ScheduleMode = NoiseScheduleMode.DailySchedule;
        l.Config.SetTargetMinutes(40); l.Config.SetBreakMinutes(10); l.Config.SetScheduleStartMinute(19 * 60); l.Config.SetSchedulePeriodCount(3);
        s.SetMockLocalSecondsOfDayForTest(19 * 3600 + 25 * 60); s.InjectSimulatedDbForTest(db);
        s.StepAtForTest(app, 1000.0);
    }
    private static void PrepareWallpaperFinale(App app, NoiseMeterSession s)
    {
        var l = s.Logic;
        l.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers; l.Config.SetTargetMinutes(1); l.Config.SetBreakMinutes(10);
        var st = l.Cultivation; st.Load(true, new DateTime(2026, 12, 30));
        for (int i = 0; i < 39; i++) st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, new DateTime(2026, 12, 30), out _, out _);
        s.InjectSimulatedDbForTest(40f); double now = 0; int g = 0;
        while (l.Phase != NoiseSessionPhase.Break && g++ < 400) StepDb(l, ref now, 40f, 250);
        double t = now - 150.0;
        for (int i = 0; i < 36; i++) { l.Step(t, -90f, false, out _); t += 100.0; }
        s.SetMockWallClockForTest(new DateTime(2026, 12, 30, 19, 40, 0));
    }
    private static void WallpaperShot(App app, ID2D1DeviceContext ctx, NoiseMeterSession s, string dir,
        string file, string caption, NoiseWallpaperTheme theme, Action configure, bool finale = false)
    {
        PrepareShot(app, s, false, 1f);
        var cfg = s.Logic.Config; cfg.WallpaperOn = true; cfg.WallpaperTheme = theme;
        s.ResetWallpaperQuoteForTest(); s.SetMockWallClockForTest(new DateTime(2026, 12, 30, 19, 25, 0));
        configure(); s.SetAnchorForTest(float.NaN, float.NaN);
        s.PrepareWallpaper(ctx, app, ShotW, ShotH);
        string path = Path.Combine(dir, file);
        bool ok = RenderToPng(ctx, path, c =>
        {
            var screen = new RectF { MinX = 0, MinY = 0, MaxX = ShotW, MaxY = ShotH };
            s.RenderWallpaper(c, app, ShotW, ShotH);
            if (finale) s.RenderScreenEffects(c, app, screen);
            s.RenderChrome(c, app, screen);
            DrawCaption(c, caption, true);
        });
        WriteShot(path, ok); s.SetMockWallClockForTest(null); s.SetMockLocalSecondsOfDayForTest(null); s.ResetWallpaperQuoteForTest();
    }
    private static void WriteShot(string path, bool ok)
    {
        Console.WriteLine(ok ? $"  [noiseshow] 已写出 {Path.GetFullPath(path)}" : $"  [noiseshow] 写出失败 {path}");
    }
    private static void ShowMorePanel(ID2D1DeviceContext ctx, string dir)
    {
        string path = Path.Combine(dir, "12-more-panel-replaced.png");
        bool ok = RenderToPng(ctx, path, c =>
        {
            DrawClassroomBg(c, ShotW, ShotH, false);
            var host = new SettingsAudit.AuditHost(new RectF { MinX = 0, MinY = 0, MaxX = ShotW, MaxY = ShotH });
            host.State = host.State with { DocCamPluginInstalled = true };
            var ui = new FullUi();
            ui.Attach(host);
            ui.SetDarkForTest(false);
            ui.SetProfileForTest(2);
            ui.OpenMoreForTest();
            ui.Render(c, MakeTheme(false));
        });
        Console.WriteLine(ok ? $"  [noiseshow] 已写出 {Path.GetFullPath(path)}"
                            : $"  [noiseshow] 写出失败 {path}");
    }
    private static void StepDb(NoiseMeterLogic l, ref double now, float db, double dtMs)
    { l.Step(now, db - NoiseMeterConfig.BaseDbfsToDbOffset, true, out _); now += dtMs; }
    private static void Warm(NoiseMeterLogic l, float db, float energy, int extra = 0)
    { double now = 0; int g = 0; do { StepDb(l, ref now, db, 250); } while (l.Energy < energy && g++ < 30000); for (int i = 0; i < extra; i++) StepDb(l, ref now, db, 250); }
    private static void AdvanceFinale(NoiseMeterLogic l, ref double now, double lastStepMs, double seconds)
    { l.SetPaused(true); double t = now - lastStepMs; int n = (int)MathF.Round((float)(seconds * 10.0)); for (int i = 0; i < n; i++) { t += 100.0; l.Step(t, -90f, false, out _); } now = t + 100.0; l.SetPaused(false); }
    private static UiTheme MakeTheme(bool dark)
    {
        var layers = dark ? Tokens.ShadowDark : Tokens.ShadowLight;
        var ramp = new UiShadowLayer[layers.Length];
        for (int i = 0; i < layers.Length; i++) ramp[i] = new UiShadowLayer(layers[i].Inflate, layers[i].Dy, layers[i].Color);
        return new UiTheme(panel: dark ? Tokens.PanelDark : Tokens.PanelLight, panelBorder: dark ? Tokens.BorderDark : Tokens.BorderLight,
            text: dark ? Tokens.InkDark : Tokens.InkLight, textMuted: dark ? Tokens.InkMutedDark : Tokens.InkMutedLight,
            hover: dark ? Tokens.HoverDark : Tokens.HoverLight, activeBg: Tokens.Accent, activeText: Tokens.AccentInk, cornerRadius: Tokens.FloatingCorner,
            edgeBottom: dark ? Tokens.EdgeDarkBottom : Tokens.EdgeLightBottom, topSheen: dark ? Tokens.TopSheenDark : Tokens.TopSheenLight, shadow: ramp);
    }
    private static bool RenderToPng(ID2D1DeviceContext ctx, string path, Action<ID2D1DeviceContext> draw)
    {
        var pf = new PixelFormat(Vortice.DXGI.Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied);
        using var target = ctx.CreateBitmap(new SizeI(ShotW, ShotH), IntPtr.Zero, 0, new BitmapProperties1(pf, 96f, 96f, BitmapOptions.Target | BitmapOptions.CannotDraw));
        using var cpu = ctx.CreateBitmap(new SizeI(ShotW, ShotH), IntPtr.Zero, 0, new BitmapProperties1(pf, 96f, 96f, BitmapOptions.CpuRead | BitmapOptions.CannotDraw));
        try
        {
            ctx.Target = target; ctx.BeginDraw(); ctx.SetDpi(96f, 96f); ctx.Transform = Matrix3x2.Identity; ctx.Clear(new Color4(0f, 0f, 0f, 1f));
            draw(ctx);
            var hr = ctx.EndDraw(); ctx.Target = null;
            if (hr.Failure) { Console.WriteLine("  [noiseshow] EndDraw 失败: " + hr.Description); return false; }
            cpu.CopyFromBitmap(new System.Drawing.Point(0, 0), target);
            var map = cpu.Map(MapOptions.Read); var buf = new byte[ShotW * ShotH * 4];
            for (int y = 0; y < ShotH; y++) Marshal.Copy(IntPtr.Add(map.Bits, y * (int)map.Pitch), buf, y * ShotW * 4, ShotW * 4);
            cpu.Unmap(); Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
            File.WriteAllBytes(path, PngWriter.EncodeBgraPremultiplied(buf, ShotW, ShotH)); return true;
        }
        catch (Exception ex) { Console.WriteLine("  [noiseshow] 出图异常: " + ex.Message); ctx.Target = null; return false; }
    }
    private static void DrawLabel(ID2D1DeviceContext ctx, string text, float x, float y, float size, Color4 color, bool bold)
    {
        var dw = Gfx.WriteFactory; if (dw == null) return;
        using var fmt = dw.CreateTextFormat(Loc.FontFamily, null, bold ? FontWeight.Bold : FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, size, Loc.LocaleName);
        fmt.TextAlignment = TextAlignment.Leading; fmt.ParagraphAlignment = ParagraphAlignment.Near;
        using var b = ctx.CreateSolidColorBrush(color, null);
        ctx.DrawText(text, fmt, new Rect(x, y, 1300f, size * 1.5f), b);
    }
    private static void DrawCaption(ID2D1DeviceContext ctx, string caption, bool dark)
    {
        using var b = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f), null);
        b.Color = dark ? new Color4(0.02f, 0.03f, 0.05f, 0.58f) : new Color4(1f, 1f, 1f, 0.78f);
        ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(44f, 1002f, 1000f, 1052f), 10f, 10f), b);
        DrawLabel(ctx, caption, 62f, 1008f, 19f, dark ? new Color4(0.85f, 0.90f, 0.92f, 0.94f) : new Color4(0.20f, 0.25f, 0.33f, 0.94f), false);
    }
    private static void DrawClassroomBg(ID2D1DeviceContext ctx, float w, float h, bool dark)
    {
        using var b = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f), null);
        using var stops = ctx.CreateGradientStopCollection(new[]
        {
            new GradientStop(0f, dark ? new Color4(0.067f, 0.118f, 0.149f, 1f) : new Color4(0.980f, 0.972f, 0.953f, 1f)),
            new GradientStop(1f, dark ? new Color4(0.094f, 0.180f, 0.220f, 1f) : new Color4(0.925f, 0.910f, 0.878f, 1f)),
        }, ExtendMode.Clamp);
        using var grad = ctx.CreateLinearGradientBrush(new LinearGradientBrushProperties
        { StartPoint = Vector2.Zero, EndPoint = new Vector2(w, h) },
        new BrushProperties { Opacity = 1f, Transform = Matrix3x2.Identity }, stops);
        ctx.FillRectangle(new RawRectF(0, 0, w, h), grad);
        void Fill(float x, float y, float fw, float fh, Color4 c) { b.Color = c; ctx.FillRectangle(new RawRectF(x, y, x + fw, y + fh), b); }
        void Round(float x, float y, float fw, float fh, float r, Color4 c) { b.Color = c; ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(x, y, x + fw, y + fh), r, r), b); }
        void Line(float x1, float y1, float x2, float y2, Color4 c, float th) { b.Color = c; ctx.DrawLine(new Vector2(x1, y1), new Vector2(x2, y2), b, th); }
        if (dark)
        {
            Fill(0, 0, w, h, new Color4(0f, 0f, 0f, 0.18f));
            Round(42, 40, w - 84, h - 80, 24, new Color4(0.070f, 0.150f, 0.182f, 1f));
            Line(90, 140, w - 90, 140, new Color4(0.86f, 0.72f, 0.40f, 0.28f), 3f);
            DrawLabel(ctx, "二次函数与图像", 130f, 78f, 46f, new Color4(0.93f, 0.95f, 0.92f, 0.84f), true);
            DrawLabel(ctx, "y = ax² + bx + c", 130f, 190f, 32f, new Color4(0.72f, 0.88f, 0.92f, 0.76f), false);
            for (int i = 1; i < 8; i++) Line(90 + (w - 180) * i / 8f, 150, 90 + (w - 180) * i / 8f, h - 90, new Color4(1f, 1f, 1f, 0.035f), 1.5f);
            Line(180, 760, 760, 520, new Color4(0.32f, 0.78f, 0.94f, 0.78f), 5f);
            Line(180, 820, 620, 700, new Color4(0.97f, 0.82f, 0.38f, 0.55f), 5f);
            Line(1340, 180, 1700, 150, new Color4(0.95f, 0.68f, 0.55f, 0.45f), 4f);
        }
        else
        {
            Round(176, 80, w - 340, h - 148, 18, new Color4(0.30f, 0.25f, 0.18f, 0.10f));
            Round(160, 64, w - 340, h - 148, 16, new Color4(0.992f, 0.986f, 0.968f, 1f));
            Fill(160, 64, 46, h - 148, new Color4(0.900f, 0.878f, 0.820f, 0.80f));
            Round(248, 116, w - 520, 112, 12, new Color4(0.886f, 0.930f, 0.976f, 1f));
            Fill(248, 116, 12, 112, new Color4(0.30f, 0.48f, 0.72f, 0.95f));
            DrawLabel(ctx, "课堂练习 · 二次函数", 286f, 132f, 46f, new Color4(0.15f, 0.22f, 0.34f, 1f), true);
            for (int i = 0; i < 7; i++) Round(286, 282 + i * 56, i % 3 == 2 ? 540 : 760, 10, 5, new Color4(0.76f, 0.80f, 0.86f, 0.72f));
            Round(1180, 292, 500, 420, 16, new Color4(0.985f, 0.990f, 1f, 1f));
            Line(1215, 600, 1645, 600, new Color4(0.40f, 0.45f, 0.55f, 0.75f), 2.5f);
            Line(1430, 330, 1430, 680, new Color4(0.40f, 0.45f, 0.55f, 0.75f), 2.5f);
            Line(1250, 560, 1370, 400, new Color4(0.20f, 0.43f, 0.76f, 0.85f), 4f);
            Line(1370, 400, 1600, 620, new Color4(0.20f, 0.43f, 0.76f, 0.85f), 4f);
            Round(286, 806, 330, 142, 12, new Color4(1f, 0.904f, 0.655f, 0.88f));
            DrawLabel(ctx, "要点", 316f, 824f, 30f, new Color4(0.45f, 0.32f, 0.10f, 0.9f), true);
            Line(316, 884, 560, 876, new Color4(0.45f, 0.34f, 0.15f, 0.45f), 4f);
        }
    }
}
