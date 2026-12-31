// [职责] 自习修仙 V5 L2 验收（班级与大考弹窗 AutoConfirm 链路 / 课间战报卡显隐与 × 关闭 / 9 成就条与 Tab3 布局无重叠）与 4 张 V5 高清离屏出图（21~24）
// [测试] --noisetest / --noiseshow
using System;
using System.Globalization;
using System.IO;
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
internal static class NoiseStudyV5Test
{
    private const int ShotW = 1920, ShotH = 1080;

    // =====================================================================
    //  --noisetest：V5 三项 L2 实测断言
    // =====================================================================
    internal static void RunE2E(App app, Action<string, bool, string> check)
    {
        Console.WriteLine("--- 7. V5 班级与大考原生弹窗 / 课间战报卡关闭 / 9 成就条布局 ---");
        var s = app.NoiseMeter;
        if (!s.Open) s.OpenFromUi(app);
        app.SetPassThrough(false, restoreBoard: false); app.Host.Commands.SetBoard(false);
        var l = s.Logic;
        // 1) 班级/大考弹窗 AutoConfirm 链路
        l.Config.SetXianxiaMode(); l.ResetAllToDefaults(); var st = l.Cultivation; st.Load(true, DateTime.Now.Date);
        s.SetPopoverForTest(true, NoisePopoverTab.Realm); app.SettleFrames(30);
        string dateIso = DateTime.Now.Date.AddDays(25).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        NoiseClassProfileDialog.AutoCancelForTest = false;
        NoiseClassProfileDialog.AutoConfirmForTest = new NoiseClassProfileResult("高三(1)班", true, "高考", dateIso, "突破元婴期 · 周末看一场电影");
        NoiseClassProfileDialog.LastOpenedForTest = false;
        try
        {
            ClickZone(app, NoiseHitZone.OpenClassProfile);
            var exam = st.GetExamStatus(DateTime.Now);
            bool ok1 = NoiseClassProfileDialog.LastOpenedForTest && st.ClassName == "高三(1)班" && st.ExamCountdownOn
                && st.ExamName == "高考" && st.ExamDateIso == dateIso && st.MilestoneReward == "突破元婴期 · 周末看一场电影"
                && exam.Active && exam.Multiplier > 1.01f;
            check("V5 班级大考弹窗：AutoConfirm 写回档案并激活冲刺", ok1,
                $"opened={NoiseClassProfileDialog.LastOpenedForTest} cls={st.ClassName} on={st.ExamCountdownOn} date={st.ExamDateIso} boost={exam.Multiplier:F1}");
        }
        finally { NoiseClassProfileDialog.AutoConfirmForTest = null; NoiseClassProfileDialog.AutoCancelForTest = false; }
        // 2) 课间战报卡显隐与点击右上角 × 关闭
        s.DismissPopover(app); l.ResetAllToDefaults();
        s.ClearSimulatedDbForTest(); s.SetMockCaptureStatusForTest(null); s.SetMockLocalSecondsOfDayForTest(null); s.SetMockWallClockForTest(null);
        l.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers; l.Config.SetTargetMinutes(1); l.Config.SetBreakMinutes(10);
        s.InjectSimulatedDbForTest(40f);
        double now = 1000.0; int guard = 0;
        while ((l.Phase != NoiseSessionPhase.Break || l.FinaleActive) && guard++ < 900) { s.StepAtForTest(app, now); now += 250.0; }
        bool shown = NoiseWallpaperVfx.IsReportCardShown(l);
        l.Config.WallpaperOn = true;
        var screen = new RectF { MinX = app._virtualX, MinY = app._virtualY, MaxX = app._virtualX + app._virtualW, MaxY = app._virtualY + app._virtualH };
        RectF close = NoiseWallpaperVfx.ReportCloseScreenRect(screen, app.UiUnit);
        float cx = (close.MinX + close.MaxX) * 0.5f, cy = (close.MinY + close.MaxY) * 0.5f;
        bool hit = s.HitLayer(app, cx, cy);
        bool down = s.PointerDown(app, cx, cy);
        bool visibleBefore = s.WallpaperVisibleNow(app);
        check("V5 课间战报卡：断点显示并点右上角 × 关闭", shown && hit && down && visibleBefore && !l.ReportCardVisible,
            $"shown={shown} hit={hit} down={down} visible={visibleBefore} card={l.ReportCardVisible}");
        l.ResetAllToDefaults(); l.Config.WallpaperOn = false; s.WallpaperForTest.ReleaseCache(); s.ClearSimulatedDbForTest();
        // 3) 9 枚成就条与 Tab 3 布局无重叠
        l.Config.SetXianxiaMode(); s.SetPopoverForTest(true, NoisePopoverTab.Realm); app.SettleFrames(30);
        var rects = PopRects(app);
        var zones = new[]
        {
            rects.RealmCard, rects.BadgeStrip, rects.CycleYear, rects.CycleSemester, rects.RestoreYear0,
            rects.RestoreYear1, rects.RestoreYear2, rects.CareerSummary, rects.OpenClassProfile, rects.ArchiveYear,
        };
        bool inside = true, overlap = false;
        for (int i = 0; i < zones.Length; i++)
        {
            if (!Inside(rects.Popover, zones[i])) inside = false;
            for (int j = i + 1; j < zones.Length; j++) if (Intersects(zones[i], zones[j])) overlap = true;
        }
        var mon = NoiseMeterLayout.BuildPopover(screen, s.BadgeRectNow(app), app.UiUnit, NoisePopoverTab.Monitor,
            l.Config.ScheduleMode, s.ShowSystemMicActionNow);
        bool zoneOk = SameRect(rects.RectFor(NoiseHitZone.OpenClassProfile), rects.OpenClassProfile)
            && SameRect(rects.RectFor(NoiseHitZone.ArchiveYear), rects.ArchiveYear)
            && mon.RectFor(NoiseHitZone.OpenClassProfile).IsEmpty;
        bool badges9 = NoiseBadgeCatalog.All.Length == 9 && NoiseBadgeCatalog.CountBits(NoiseBadgeCatalog.AllMask) == 9;
        float height = rects.Popover.MaxY - rects.Popover.MinY;
        check("V5 第 3 页签布局：9 成就条与双钮不重叠且全在弹层内",
            inside && !overlap && zoneOk && badges9 && MathF.Abs(height - 487f * app.UiUnit) < 1f,
            $"inside={inside} overlap={overlap} zone={zoneOk} badges={badges9} h={height:F0}");
        s.DismissPopover(app); l.ResetAllToDefaults(); app.SettleFrames(20);
        // 4) 方案 A：第 2 页签「特效音」开关 + 预览圆满立即出声/停止静音
        l.Config.SetXianxiaMode(); l.ResetAllToDefaults(); NoiseSoundSynth.ResetTestStats();
        s.SetPopoverForTest(true, NoisePopoverTab.Effects); app.SettleFrames(20);
        ClickZone(app, NoiseHitZone.ToggleFinaleSound);
        bool off1 = !l.Config.FinaleSoundOn;
        ClickZone(app, NoiseHitZone.ToggleFinaleSound);
        bool on1 = l.Config.FinaleSoundOn;
        int play0 = NoiseSoundSynth.PlayCountForTest;
        ClickZone(app, NoiseHitZone.PreviewFinale);
        string kind = NoiseSoundSynth.LastPlayedKindForTest;
        int play1 = NoiseSoundSynth.PlayCountForTest;
        bool previewPlays = l.FinaleActive && l.FinaleIsPreview && play1 > play0
            && (kind.Contains("three") || kind.Contains("five"));
        int stop0 = NoiseSoundSynth.StopCountForTest;
        ClickZone(app, NoiseHitZone.PreviewFinale);
        int stop1 = NoiseSoundSynth.StopCountForTest;
        bool stopStops = !l.FinaleActive && stop1 > stop0;
        ClickZone(app, NoiseHitZone.ToggleFinaleSound);
        bool off2 = !l.Config.FinaleSoundOn;
        int play2 = NoiseSoundSynth.PlayCountForTest;
        ClickZone(app, NoiseHitZone.PreviewFinale);
        bool silentPreview = l.FinaleActive && NoiseSoundSynth.PlayCountForTest == play2;
        check("方案 A 第 2 页签特效音开关：开启预览即播、停止即静、关闭不播",
            off1 && on1 && previewPlays && stopStops && off2 && silentPreview,
            $"off1={off1} on1={on1} play={play0}->{play1} kind={kind} stop={stop0}->{stop1} off2={off2} play2={play2}->{NoiseSoundSynth.PlayCountForTest}");
        ClickZone(app, NoiseHitZone.PreviewFinale); s.DismissPopover(app); l.ResetAllToDefaults(); app.SettleFrames(20);
        // 5) 顶栏 × 仅收起弹层 + 底栏「退出悬浮窗」关闭整套监测 + 低配全自动省电节流
        VerifyCloseExitAndAutoEco(app, s, check);
    }
    private static void VerifyCloseExitAndAutoEco(App app, NoiseMeterSession s, Action<string, bool, string> check)
    {
        var l = s.Logic;
        l.Config.SetXianxiaMode(); l.ResetAllToDefaults();
        s.SetPopoverForTest(true, NoisePopoverTab.Effects); app.SettleFrames(20);
        var er = PopRects(app);
        bool wpRowOk = er.ToggleWallpaper.IsEmpty && !er.WallpaperThemeCycle.IsEmpty
            && Inside(er.Popover, er.WallpaperThemeCycle)
            && !er.PopExit.IsEmpty && Inside(er.Popover, er.PopExit) && !Intersects(er.FooterText, er.PopExit);
        // 极简模式隐藏三页签且无单独壁纸卡片/开关
        ClickZone(app, NoiseHitZone.ModeMinimal);
        var mr = PopRects(app);
        bool minPureOk = l.Config.IsMinimalMode && mr.TabMonitor.IsEmpty && mr.TabEffects.IsEmpty
            && mr.ToggleWallpaper.IsEmpty && mr.WallpaperThemeCycle.IsEmpty && mr.Card2.IsEmpty;
        // 顶栏 × 仅收起弹层，徽章仍在运行
        ClickZone(app, NoiseHitZone.PopClose);
        bool collapsedOnly = !s.PopoverOpen && s.Open;
        // 低配全自动后台降帧（无手动按钮，由系统压力自动激活；顺带验证极简档 ⛶ 进入全屏）
        ClickFullscreenBtn(app);
        bool wpVisible = s.WallpaperVisibleNow(app);
        double t0 = 1000000000.0;
        s.ForceEcoForTest = true;
        s.StepAtForTest(app, t0);
        bool ecoOn = s.EcoActiveNow;
        int ecoWait = s.NextWaitMs(t0 + 1.0);
        s.ForceEcoForTest = false;
        s.StepAtForTest(app, t0 + 50.0);
        bool ecoOff = !s.EcoActiveNow;
        int normalWait = s.NextWaitMs(t0 + 51.0);
        s.ForceEcoForTest = null;
        bool autoEcoOk = wpVisible && ecoOn && ecoOff && ecoWait > 150 && ecoWait <= 200 && normalWait >= 1 && normalWait <= 65;
        // 底栏「退出悬浮窗」才真正退出整套分贝悬浮窗
        s.SetPopoverForTest(true, NoisePopoverTab.Monitor); app.SettleFrames(20);
        ClickZone(app, NoiseHitZone.PopExit);
        bool exited = !s.Open && !s.PopoverOpen;
        s.OpenFromUi(app); l.Config.WallpaperOn = false; l.Config.SetMinimalMode(); l.ResetAllToDefaults(); s.DismissPopover(app); app.SettleFrames(20);
        check("双档重构：极简纯励志壁纸 + × 仅收起 + 退出悬浮窗 + 低配全自动省电",
            wpRowOk && minPureOk && collapsedOnly && autoEcoOk && exited,
            $"wpRow={wpRowOk} minPure={minPureOk} collapse={collapsedOnly} eco={ecoOn}/{ecoOff} wait={ecoWait}/{normalWait} exit={exited}");
    }
    private static NoisePopoverRects PopRects(App app)
    {
        var s = app.NoiseMeter;
        var screen = new RectF { MinX = app._virtualX, MinY = app._virtualY, MaxX = app._virtualX + app._virtualW, MaxY = app._virtualY + app._virtualH };
        return NoiseMeterLayout.BuildPopover(screen, s.BadgeRectNow(app), app.UiUnit, s.ActiveTab, s.Logic.Config.ScheduleMode, s.ShowSystemMicActionNow, s.Logic.Config.IsMinimalMode);
    }
    private static void ClickZone(App app, NoiseHitZone zone)
    {
        var s = app.NoiseMeter; var r = PopRects(app).RectFor(zone);
        if (r.IsEmpty) return;
        float x = (r.MinX + r.MaxX) * 0.5f, y = (r.MinY + r.MaxY) * 0.5f;
        s.PointerDown(app, x, y); s.PointerUp(app, x, y);
    }
    private static void ClickFullscreenBtn(App app)
    {
        var s = app.NoiseMeter; var r = NoiseMeterLayout.FullscreenButtonRect(s.BadgeRectNow(app), app.UiUnit);
        float x = (r.MinX + r.MaxX) * 0.5f, y = (r.MinY + r.MaxY) * 0.5f;
        s.PointerDown(app, x, y); s.PointerUp(app, x, y);
    }
    private static bool Inside(in RectF outer, in RectF inner)
        => inner.MinX >= outer.MinX - 0.01f && inner.MaxX <= outer.MaxX + 0.01f
           && inner.MinY >= outer.MinY - 0.01f && inner.MaxY <= outer.MaxY + 0.01f;
    private static bool Intersects(in RectF a, in RectF b)
        => a.MinX < b.MaxX - 0.01f && b.MinX < a.MaxX - 0.01f && a.MinY < b.MaxY - 0.01f && b.MinY < a.MaxY - 0.01f;
    private static bool SameRect(in RectF a, in RectF b)
        => MathF.Abs(a.MinX - b.MinX) < 0.01f && MathF.Abs(a.MinY - b.MinY) < 0.01f
           && MathF.Abs(a.MaxX - b.MaxX) < 0.01f && MathF.Abs(a.MaxY - b.MaxY) < 0.01f;

    // =====================================================================
    //  --noiseshow：V5 四张 1920×1080 高清出图（21~24）
    // =====================================================================
    internal static void RenderV5Shots(App app, ID2D1DeviceContext ctx, NoiseMeterSession s, string dir)
    {
        Directory.CreateDirectory(dir);
        WallpaperV5Shot(app, ctx, s, dir, "21-wp-exam-countdown-companion.png",
            "21 · 数海星穹 · 高三(1)班 + 距高考 25 天冲刺 ×2 + 连静 6 节 + 星座点亮 + 末段冲刺金进度条 + 破境约定",
            NoiseWallpaperTheme.MathCosmos, () => ConfigureExamCompanion(s, 0.85f, 26000, 6, 6, 25));
        WallpaperV5Shot(app, ctx, s, dir, "22-wp-break-report-sparkline.png",
            "22 · 丹青修仙 · 课间大时钟 + «本节静修战报» S 级徽印 + 96%(+4%) + 90 点动态分贝心电图 + 新解锁成就",
            NoiseWallpaperTheme.XianxiaScroll, () => ConfigureBreakReportShot(s));
        WallpaperV5Shot(app, ctx, s, dir, "23-wp-poetry-fireflies-companion.png",
            "23 · 墨韵青绿 · 13 只青玉流萤漫舞山岚 + 距高考 12 天「终极冲刺 ×3」珊瑚金胶囊 + 连静 8 节",
            NoiseWallpaperTheme.PoetryInk, () => ConfigureExamCompanion(s, 0.92f, 28000, 6, 8, 12));
        PopoverV5Shot(app, ctx, s, dir);
    }
    private static void ConfigureExamCompanion(NoiseMeterSession s, float energy, int points, int realm, int streak, int days)
    {
        var l = s.Logic; var st = l.Cultivation;
        st.Load(true, DateTime.Now.Date);
        st.Current.TotalPoints = points; st.Current.HighestRealmIndex = realm; st.Current.CurrentStreak = streak;
        st.Current.CompletedSessions = 108; st.Current.PerfectSessions = 60;
        st.Current.UnlockedBadges = (int)(NoiseBadgeFlags.AbsoluteDomain | NoiseBadgeFlags.TurnTheTide
            | NoiseBadgeFlags.StreakThree | NoiseBadgeFlags.RealmGoldenCore | NoiseBadgeFlags.SprintMaster);
        st.SetClassProfile("高三(1)班", true, "高考", DateTime.Now.Date.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "突破元婴期 · 周末看一场电影");
        double now = 0; int guard = 0;
        while (l.Energy < energy && guard++ < 26000) StepDb(l, ref now, 40f, 250);
    }
    private static void ConfigureBreakReportShot(NoiseMeterSession s)
    {
        var l = s.Logic; var st = l.Cultivation; st.Load(true, DateTime.Now.Date);
        st.Current.TotalPoints = 6000; st.Current.HighestRealmIndex = 2; st.Current.CurrentStreak = 7;
        st.SetClassProfile("高三(1)班", true, "高考", DateTime.Now.Date.AddDays(25).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "突破元婴期 · 周末看一场电影");
        l.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers; l.Config.SetTargetMinutes(1); l.Config.SetBreakMinutes(10);
        double now = 0; int guard = 0;
        while ((l.Phase != NoiseSessionPhase.Break || l.FinaleActive) && guard++ < 900) StepDb(l, ref now, 40f, 250);
        var report = new NoisePeriodReport
        {
            Style = NoiseEffectStyle.ThreeFlowers, StageCount = 3, Grade = "S", QuietPercent = 96f, DeltaQuietPercent = 4f,
            RedAlertCount = 0, EarnedPoints = 320, ExamBoostMultiplier = 3f, SprintBonusEarned = true, CurrentStreak = 7,
            NewlyUnlockedBadges = (int)(NoiseBadgeFlags.AbsoluteDomain | NoiseBadgeFlags.StreakThree | NoiseBadgeFlags.SprintMaster),
            Sparkline = BuildSparkline(), YellowDb = l.Config.YellowDb, RedDb = l.Config.RedDb, BreakthroughRealm = 3,
        };
        l.SetMockReportForTest(report, true);
        s.SetMockWallClockForTest(DateTime.Now.Date.AddHours(19).AddMinutes(40));
    }
    private static byte[] BuildSparkline()
    {
        var data = new byte[90];
        for (int i = 0; i < data.Length; i++)
        {
            float baseDb = 40f + 2.6f * MathF.Sin(i * 0.32f) + 0.8f * MathF.Sin(i * 0.11f + 1.3f);
            float t = (i - 46f) / 2.6f, bump = 10.5f * MathF.Exp(-0.5f * t * t);
            data[i] = (byte)Math.Clamp((int)MathF.Round(baseDb + bump), 20, 110);
        }
        return data;
    }
    private static void PrepareShot(App app, NoiseMeterSession s, bool dark)
    {
        app.DpiScale = 1f; app.UiScale = 1f; app.SetFloatingThemeFromUi(MakeTheme(dark));
        s.Logic.Config.SetXianxiaMode(); s.Logic.ResetAllToDefaults(); s.Logic.SetPaused(false);
        s.SetPopoverForTest(false, NoisePopoverTab.Monitor); s.SetMockCaptureStatusForTest(null);
        s.SetMockLocalSecondsOfDayForTest(null); s.ClearSimulatedDbForTest(); s.InjectSimulatedDbForTest(40f);
        s.SetAnchorForTest(float.NaN, float.NaN); s.SetMockWallClockForTest(null); s.ResetWallpaperQuoteForTest();
    }
    private static void WallpaperV5Shot(App app, ID2D1DeviceContext ctx, NoiseMeterSession s, string dir,
        string file, string caption, NoiseWallpaperTheme theme, Action configure)
    {
        PrepareShot(app, s, false);
        var cfg = s.Logic.Config; cfg.WallpaperOn = true; cfg.WallpaperTheme = theme;
        s.ResetWallpaperQuoteForTest(); s.SetMockWallClockForTest(DateTime.Now.Date.AddHours(19).AddMinutes(25));
        configure(); s.SetAnchorForTest(float.NaN, float.NaN); s.PrepareWallpaper(ctx, app, ShotW, ShotH);
        string path = Path.Combine(dir, file);
        bool ok = RenderToPng(ctx, path, c =>
        {
            s.RenderWallpaper(c, app, ShotW, ShotH);
            s.RenderChrome(c, app, new RectF { MinX = 0, MinY = 0, MaxX = ShotW, MaxY = ShotH }); DrawCaption(c, caption);
        });
        WriteShot(path, ok); s.SetMockWallClockForTest(null); s.ResetWallpaperQuoteForTest();
        cfg.WallpaperOn = false; s.WallpaperForTest.ReleaseCache();
    }
    private static void PopoverV5Shot(App app, ID2D1DeviceContext ctx, NoiseMeterSession s, string dir)
    {
        PrepareShot(app, s, false); SeedYearbook(s);
        double now = 0; int guard = 0;
        while (s.Logic.Energy < 0.60f && guard++ < 12000) StepDb(s.Logic, ref now, 40f, 250);
        s.SetPopoverForTest(true, NoisePopoverTab.Realm); s.SetAnchorForTest(float.NaN, float.NaN);
        string path = Path.Combine(dir, "24-popover-realm-v5-badges.png");
        bool ok = RenderToPng(ctx, path, c =>
        {
            DrawClassroomBg(c, ShotW, ShotH);
            var screen = new RectF { MinX = 0, MinY = 0, MaxX = ShotW, MaxY = ShotH };
            s.RenderScreenEffects(c, app, screen); s.RenderChrome(c, app, screen); DrawCaption(c, "24 · 浅色 · 第 3 页签「境界年谱」V5：高三(1)班 + 金丹期 + 距高考 25 天冲刺标 + 成就 5/9 鎏金勋章点条 + 2 届年谱续修 + 底部双钮");
        });
        WriteShot(path, ok); s.DismissPopover(app); s.Logic.ResetAllToDefaults();
    }
    private static void SeedYearbook(NoiseMeterSession s)
    {
        var st = s.Logic.Cultivation; st.Load(true, new DateTime(2024, 9, 1));
        void Fill(int pts, int sessions, int perfect, int realm, int streak, int badges)
        { st.Current.TotalPoints = pts; st.Current.CompletedSessions = sessions; st.Current.PerfectSessions = perfect; st.Current.HighestRealmIndex = realm; st.Current.CurrentStreak = streak; st.Current.UnlockedBadges = badges; }
        Fill(26000, 247, 141, 6, 9, (int)(NoiseBadgeFlags.AbsoluteDomain | NoiseBadgeFlags.StreakThree | NoiseBadgeFlags.RealmGoldenCore));
        st.HandleArchiveButtonClick(1000, new DateTime(2025, 9, 1)); st.HandleArchiveButtonClick(2000, new DateTime(2025, 9, 1));
        Fill(31000, 318, 180, 7, 4, (int)(NoiseBadgeFlags.AbsoluteDomain | NoiseBadgeFlags.TurnTheTide | NoiseBadgeFlags.StreakThree | NoiseBadgeFlags.NightMarathon | NoiseBadgeFlags.RealmGoldenCore));
        st.HandleArchiveButtonClick(1000, new DateTime(2026, 9, 1)); st.HandleArchiveButtonClick(2000, new DateTime(2026, 9, 1));
        Fill(6000, 88, 42, 2, 5, (int)(NoiseBadgeFlags.AbsoluteDomain | NoiseBadgeFlags.TurnTheTide | NoiseBadgeFlags.StreakThree | NoiseBadgeFlags.SprintMaster | NoiseBadgeFlags.RealmGoldenCore));
        string date = DateTime.Now.Date.AddDays(25).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        st.SetClassProfile("高三(1)班", true, "高考", date, "突破元婴期 · 周末看一场电影");
    }
    private static void StepDb(NoiseMeterLogic l, ref double now, float db, double dtMs)
    { l.Step(now, db - NoiseMeterConfig.BaseDbfsToDbOffset, true, out _); now += dtMs; }
    private static void WriteShot(string path, bool ok)
        => Console.WriteLine(ok ? $"  [noiseshow] 已写出 {Path.GetFullPath(path)}" : $"  [noiseshow] 写出失败 {path}");
    private static UiTheme MakeTheme(bool dark)
    {
        var layers = dark ? Tokens.ShadowDark : Tokens.ShadowLight; var ramp = new UiShadowLayer[layers.Length];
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
            ctx.Target = target; ctx.BeginDraw(); ctx.SetDpi(96f, 96f); ctx.Transform = Matrix3x2.Identity; ctx.Clear(new Color4(0f, 0f, 0f, 1f)); draw(ctx);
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
    private static void DrawCaption(ID2D1DeviceContext ctx, string caption)
    {
        using var b = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f), null);
        b.Color = new Color4(0.02f, 0.03f, 0.05f, 0.60f);
        ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(44f, 1002f, 1380f, 1052f), 10f, 10f), b);
        var dw = Gfx.WriteFactory; if (dw == null) return;
        using var fmt = dw.CreateTextFormat(Loc.FontFamily, null, FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, 18f, Loc.LocaleName);
        fmt.TextAlignment = TextAlignment.Leading; fmt.ParagraphAlignment = ParagraphAlignment.Near; b.Color = new Color4(0.92f, 0.95f, 0.97f, 0.96f);
        ctx.DrawText(caption, fmt, new Rect(62f, 1011f, 1300f, 36f), b);
    }
    private static void DrawClassroomBg(ID2D1DeviceContext ctx, float w, float h)
    {
        using var b = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f), null);
        using var stops = ctx.CreateGradientStopCollection(new[]
        { new GradientStop(0f, new Color4(0.980f, 0.972f, 0.953f, 1f)), new GradientStop(1f, new Color4(0.925f, 0.910f, 0.878f, 1f)) }, ExtendMode.Clamp);
        using var grad = ctx.CreateLinearGradientBrush(new LinearGradientBrushProperties
        { StartPoint = Vector2.Zero, EndPoint = new Vector2(w, h) }, new BrushProperties { Opacity = 1f, Transform = Matrix3x2.Identity }, stops);
        ctx.FillRectangle(new RawRectF(0, 0, w, h), grad);
        void Round(float x, float y, float fw, float fh, float r, Color4 c)
        { b.Color = c; ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(x, y, x + fw, y + fh), r, r), b); }
        void Line(float x1, float y1, float x2, float y2, Color4 c, float th)
        { b.Color = c; ctx.DrawLine(new Vector2(x1, y1), new Vector2(x2, y2), b, th); }
        Round(176, 80, w - 340, h - 148, 18, new Color4(0.30f, 0.25f, 0.18f, 0.10f));
        Round(160, 64, w - 340, h - 148, 16, new Color4(0.992f, 0.986f, 0.968f, 1f));
        b.Color = new Color4(0.900f, 0.878f, 0.820f, 0.80f); ctx.FillRectangle(new RawRectF(160, 64, 206, h - 84), b);
        Round(248, 116, w - 520, 112, 12, new Color4(0.886f, 0.930f, 0.976f, 1f));
        b.Color = new Color4(0.30f, 0.48f, 0.72f, 0.95f); ctx.FillRectangle(new RawRectF(248, 116, 260, 228), b);
        DrawTextLine(ctx, "课堂练习 · 静修修仙 V5 境界年谱", 286f, 132f, 44f, new Color4(0.15f, 0.22f, 0.34f, 1f), true);
        for (int i = 0; i < 7; i++) Round(286, 282 + i * 56, i % 3 == 2 ? 540 : 760, 10, 5, new Color4(0.76f, 0.80f, 0.86f, 0.72f));
        Round(1180, 292, 500, 420, 16, new Color4(0.985f, 0.990f, 1f, 1f));
        Line(1215, 600, 1645, 600, new Color4(0.40f, 0.45f, 0.55f, 0.75f), 2.5f);
        Line(1430, 330, 1430, 680, new Color4(0.40f, 0.45f, 0.55f, 0.75f), 2.5f);
        Line(1250, 560, 1370, 400, new Color4(0.20f, 0.43f, 0.76f, 0.85f), 4f);
        Line(1370, 400, 1600, 620, new Color4(0.20f, 0.43f, 0.76f, 0.85f), 4f);
    }
    private static void DrawTextLine(ID2D1DeviceContext ctx, string text, float x, float y, float size, Color4 color, bool bold)
    {
        var dw = Gfx.WriteFactory; if (dw == null) return;
        using var fmt = dw.CreateTextFormat(Loc.FontFamily, null, bold ? FontWeight.Bold : FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, size, Loc.LocaleName);
        fmt.TextAlignment = TextAlignment.Leading; fmt.ParagraphAlignment = ParagraphAlignment.Near;
        using var b = ctx.CreateSolidColorBrush(color, null);
        ctx.DrawText(text, fmt, new Rect(x, y, 1300f, size * 1.5f), b);
    }
}
