// [职责] V4/V5 九境长修仙成长 L1 单测：境界比例与破境、只进不退、封存/恢复、AOT JSON 容错、第 3 页签几何与 V5 冲刺/战报/勋章核心
// [测试] --unittest NoiseMeter
using System;
using System.Globalization;
using System.IO;
using System.Text;
using InkEngine;

namespace InkTeach;

internal static class UnitTestsNoiseCultivation
{
    internal static void RunAll()
    {
        VerifyRealmTableAndPoints(); VerifyBreakthroughAndStickyRealm(); VerifyArchiveArmingAndTimeout();
        VerifyArchiveAndRestoreKeepAllPoints(); VerifyJsonRoundTripAndCorruptFallback();
        VerifyRealmLayoutGeometry(); VerifyLogicIntegration();
        VerifyExamBoostCurveAndCatchUp(); VerifySparklineAndReportGrades(); VerifySprintBonusAndCancel();
        VerifyNineBadgesAndDedupe(); VerifyPersistenceV5AndLegacyCompat();
        VerifySoundSynth();
        VerifyPowerPolicy();
    }

    private static string NewTempPath()
    { string dir = Path.Combine(Path.GetTempPath(), "inkteach-cult-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); return Path.Combine(dir, "cultivation-history.json"); }

    private static (bool Broke, int Realm, int Earned, int Newly, float Boost) Record(NoiseCultivationStore st,
        NoiseEffectStyle style, int stage, DateTime now, int red = 0, bool drop = false, bool sprint = false)
    {
        bool broke = st.RecordSessionCompletion(style, stage, now, red, drop, sprint,
            out int realm, out int earned, out int newly, out float boost);
        return (broke, realm, earned, newly, boost);
    }

    private static string IsoDays(DateTime today, int days)
        => today.Date.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static void FeedLogic(NoiseMeterLogic logic, ref double now, float db, float seconds, float stepMs = 50f)
    {
        int steps = (int)Math.Round(seconds * 1000.0 / stepMs);
        for (int i = 0; i < steps && !logic.SessionCompleted; i++) { logic.Step(now, db - 90f, true, out _); now += stepMs; }
    }

    private static void Cleanup(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path); if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
            string dir = Path.GetDirectoryName(path); if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        catch (Exception) { /* 有意忽略：测试临时目录清理失败不影响结果（ADR-005 D5） */ }
    }

    private static void VerifyRealmTableAndPoints()
    {
        string[] names = { "炼气期", "筑基期", "金丹期", "元婴期", "化神期", "炼虚期", "合体期", "大乘期", "飞升圆满" };
        uint[] colors = { 0x6EE7B7, 0x10B981, 0x38BDF8, 0x818CF8, 0xE879F9, 0xF59E0B, 0xFBBF24, 0xFB7185, 0xFDE047 };
        float[] ratios = { 0f, 0.04f, 0.11f, 0.21f, 0.34f, 0.50f, 0.67f, 0.84f, 1.00f };
        Check.Equal(9, NoiseCultivation.Realms.Length);
        for (int i = 0; i < 9; i++)
        {
            var d = NoiseCultivation.Realms[i];
            Check.Equal(i, d.Index); Check.Equal(names[i], d.Name); Check.True(!string.IsNullOrEmpty(d.Subtitle) && d.Subtitle.Contains("·"), $"境界 {i} 副题缺失");
            Check.Near(ratios[i], d.Ratio, 0.0001f); Check.Equal(colors[i], d.ColorRgb);
        }
        Check.Equal(36000, NoiseCultivation.MaxPointsFor(NoiseRealmCycle.AcademicYear)); Check.Equal(18000, NoiseCultivation.MaxPointsFor(NoiseRealmCycle.Semester));
        string[] subs = { "初入静室 · 心浮渐沉", "夯实根基 · 笔耕不辍", "凝心聚气 · 渐入佳境", "心如止水 · 气定神闲", "融会贯通 · 举一反三", "物我两忘 · 专注如渊", "全班同心 · 众志成城", "厚积薄发 · 势不可挡", "九境圆满 · 金榜题名" };
        for (int i = 0; i < 9; i++) Check.Equal(subs[i], NoiseCultivation.Realms[i].Subtitle);
        Check.True(NoiseCultivation.IsPerfectStage(NoiseEffectStyle.ThreeFlowers, 3) && !NoiseCultivation.IsPerfectStage(NoiseEffectStyle.ThreeFlowers, 2)
            && NoiseCultivation.IsPerfectStage(NoiseEffectStyle.FiveElements, 5) && !NoiseCultivation.IsPerfectStage(NoiseEffectStyle.None, 3), "满格判定");
        Check.Equal("2026-12-30", NoiseCultivation.DateText(new DateTime(2026, 12, 30)));
        int[] tf = { 10, 40, 70, 100 };
        for (int s = 0; s < 4; s++) Check.Equal(tf[s], NoiseCultivation.PointsForStage(NoiseEffectStyle.ThreeFlowers, s));
        int[] five = { 10, 25, 40, 60, 80, 100 };
        for (int s = 0; s < 6; s++) Check.Equal(five[s], NoiseCultivation.PointsForStage(NoiseEffectStyle.FiveElements, s));
        Check.Equal(0, NoiseCultivation.PointsForStage(NoiseEffectStyle.None, 3));
        int[] acadTh = { 0, 1440, 3960, 7560, 12240, 18000, 24120, 30240, 36000 };
        for (int i = 0; i < 9; i++) Check.Equal(acadTh[i], NoiseCultivation.ThresholdPointsForRealm(i, NoiseRealmCycle.AcademicYear));
        Check.Equal(720, NoiseCultivation.ThresholdPointsForRealm(1, NoiseRealmCycle.Semester));
        Check.Equal(9000, NoiseCultivation.ThresholdPointsForRealm(5, NoiseRealmCycle.Semester));
        Check.Equal(18000, NoiseCultivation.ThresholdPointsForRealm(8, NoiseRealmCycle.Semester));
        (int Pts, int Realm)[] academic = { (0, 0), (1439, 0), (1440, 1), (3959, 1), (3960, 2), (7559, 2), (7560, 3), (12239, 3), (12240, 4), (18000, 5), (24120, 6), (30240, 7), (35999, 7), (36000, 8), (99999, 8) };
        foreach (var (pts, realm) in academic) Check.Equal(realm, NoiseCultivation.RealmIndexForPoints(pts, NoiseRealmCycle.AcademicYear));
        Check.Equal(1, NoiseCultivation.RealmIndexForPoints(720, NoiseRealmCycle.Semester));
        Check.Equal(5, NoiseCultivation.RealmIndexForPoints(9000, NoiseRealmCycle.Semester));
        Check.Equal(8, NoiseCultivation.RealmIndexForPoints(18000, NoiseRealmCycle.Semester));
        Check.Equal("2026-2027 学年", NoiseCultivation.YearLabelFor(new DateTime(2026, 9, 1)));
        Check.Equal("2025-2026 学年", NoiseCultivation.YearLabelFor(new DateTime(2026, 8, 31)));
    }

    private static void VerifyBreakthroughAndStickyRealm()
    {
        string old = NoiseCultivationStore.PathOverride; string path = NewTempPath(); NoiseCultivationStore.PathOverride = path;
        try
        {
            var st = new NoiseCultivationStore(); st.Load(true, new DateTime(2026, 9, 1));
            Check.Equal("2026-2027 学年", st.Current.YearLabel); Check.Equal(0, st.CurrentRealmIndex); Check.Equal(15, st.SessionsToNextRealm); Check.Near(0f, st.CurrentRealmProgress, 0.0001f);
            var day = new DateTime(2026, 10, 1);
            for (int i = 0; i < 14; i++) Check.True(!st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, day, out int nr, out int earned) && nr == 0 && earned == 100, "14 节内不应破境");
            Check.Equal(1400, st.Current.TotalPoints); Check.Equal(0, st.Current.HighestRealmIndex);
            bool hit = st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, day, out int newRealm, out int earnedPts);
            Check.True(hit, "第 15 节应破境到筑基期"); Check.Equal(1, newRealm); Check.Equal(100, earnedPts);
            Check.Equal(1500, st.Current.TotalPoints); Check.Equal(15, st.Current.CompletedSessions); Check.Equal(15, st.Current.PerfectSessions);
            Check.Equal(1, st.Current.HighestRealmIndex); Check.Equal(1, st.CurrentRealmIndex); Check.Equal(25, st.SessionsToNextRealm);
            Check.Near(60f / 2520f, st.CurrentRealmProgress, 0.002f);
            Check.True(!st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 2, day, out _, out int e2), "两花 70 不破境");
            Check.Equal(70, e2); Check.Equal(16, st.Current.CompletedSessions); Check.Equal(15, st.Current.PerfectSessions);
            Check.True(!st.RecordSessionCompletion(NoiseEffectStyle.None, 3, day, out _, out int e0), "极简无灵气"); Check.Equal(0, e0); Check.Equal(1570, st.Current.TotalPoints);
            Check.True(st.SetCycle(NoiseRealmCycle.Semester), "切学期应生效"); Check.True(!st.SetCycle(NoiseRealmCycle.Semester), "重复切周期应返回 false");
            for (int i = 0; i < 75; i++) st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, day, out _, out _);
            Check.Equal(9070, st.Current.TotalPoints); Check.Equal(5, st.CurrentRealmIndex); Check.Equal(5, st.Current.HighestRealmIndex);
            st.SetCycle(NoiseRealmCycle.AcademicYear);
            Check.Equal(3, NoiseCultivation.RealmIndexForPoints(st.Current.TotalPoints, st.Current.Cycle));
            Check.Equal(5, st.CurrentRealmIndex); Check.Equal(5, st.Current.HighestRealmIndex);
            Check.True(st.SessionsToNextRealm > 0 && st.CurrentRealmProgress >= 0f && st.CurrentRealmProgress <= 1f);
        }
        finally { NoiseCultivationStore.PathOverride = old; Cleanup(path); }
    }

    private static void VerifyArchiveArmingAndTimeout()
    {
        string old = NoiseCultivationStore.PathOverride; string path = NewTempPath(); NoiseCultivationStore.PathOverride = path;
        try
        {
            var st = new NoiseCultivationStore(); st.Load(true, new DateTime(2026, 9, 1));
            Check.Equal(-1, st.HandleArchiveButtonClick(1000, new DateTime(2027, 1, 1)));
            Check.True(!st.ArchiveConfirmArmed && st.Archived.Count == 0, "空学年不进入确认");
            st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, new DateTime(2026, 10, 1), out _, out _);
            Check.Equal(0, st.HandleArchiveButtonClick(100000, new DateTime(2027, 1, 15)));
            Check.True(st.ArchiveConfirmArmed && st.Archived.Count == 0 && st.Current.TotalPoints == 100, "单点只武装不封存");
            Check.Near(5f, st.ArchiveConfirmRemainSec(100000), 0.001f);
            st.TickConfirm(104999); Check.True(st.ArchiveConfirmArmed, "4.999 秒仍处确认态");
            st.TickConfirm(105000); Check.True(!st.ArchiveConfirmArmed && st.ArchiveConfirmRemainSec(105000) == 0f, "5 秒超时自动退回");
            Check.Equal(0, st.HandleArchiveButtonClick(105000, new DateTime(2027, 1, 15)));
            Check.Equal(0, st.HandleArchiveButtonClick(111002, new DateTime(2027, 1, 15)));
            Check.True(st.ArchiveConfirmArmed && st.Archived.Count == 0, "超时后点击应重新武装而非直接封存");
            Check.Equal(1, st.HandleArchiveButtonClick(112000, new DateTime(2027, 1, 15)));
            Check.True(!st.ArchiveConfirmArmed && st.Archived.Count == 1, "5 秒内二次点击封存成功");
            Check.Equal("2027-01-15", st.Archived[0].ArchivedDate); Check.Equal(100, st.Archived[0].TotalPoints);
            Check.Equal(0, st.Current.TotalPoints); Check.Equal(0, st.Current.CompletedSessions);
            Check.True(st.Current.YearLabel.EndsWith("· 新卷", StringComparison.Ordinal), $"同年新卷标题: {st.Current.YearLabel}");
            st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, new DateTime(2027, 5, 1), out _, out _);
            Check.Equal(0, st.HandleArchiveButtonClick(200000, new DateTime(2027, 9, 1)));
            Check.Equal(1, st.HandleArchiveButtonClick(201000, new DateTime(2027, 9, 1)));
            Check.Equal("2027-2028 学年", st.Current.YearLabel); Check.Equal(2, st.Archived.Count);
            Check.True(st.Archived[0].YearLabel.EndsWith("· 新卷", StringComparison.Ordinal) && !st.Archived[1].YearLabel.Contains("新卷"), "历届年谱最新在前");
        }
        finally { NoiseCultivationStore.PathOverride = old; Cleanup(path); }
    }

    private static void VerifyArchiveAndRestoreKeepAllPoints()
    {
        string old = NoiseCultivationStore.PathOverride; string path = NewTempPath(); NoiseCultivationStore.PathOverride = path;
        try
        {
            var empty = new NoiseCultivationStore();
            Check.True(empty.TotalYearsTaught == 1 && empty.CareerSessions == 0 && empty.CareerPerfectSessions == 0 && empty.CurrentRealmIndex == 0, "空档案默认显示当前年");
            var st = new NoiseCultivationStore(); st.Load(true, new DateTime(2026, 9, 1)); var d = new DateTime(2026, 11, 1);
            for (int i = 0; i < 20; i++) st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, d, out _, out _);
            st.HandleArchiveButtonClick(1000, new DateTime(2027, 1, 10)); Check.Equal(1, st.HandleArchiveButtonClick(2000, new DateTime(2027, 1, 10)));
            Check.True(st.Archived.Count == 1 && st.Archived[0].TotalPoints == 2000 && st.Current.TotalPoints == 0, "封存应迁移全部灵气");
            for (int i = 0; i < 3; i++) st.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, new DateTime(2027, 3, 1), out _, out _);
            Check.Equal(2, st.TotalYearsTaught); Check.Equal(23, st.CareerSessions); Check.Equal(23, st.CareerPerfectSessions);
            Check.True(st.RestoreArchivedYear(0, new DateTime(2027, 4, 1)), "恢复应成功");
            Check.Equal(2000, st.Current.TotalPoints); Check.Equal(20, st.Current.CompletedSessions); Check.Equal("", st.Current.ArchivedDate);
            Check.Equal("2026-2027 学年", st.Current.YearLabel); Check.Equal(1, st.Archived.Count); Check.Equal(300, st.Archived[0].TotalPoints);
            Check.Equal("2027-04-01", st.Archived[0].ArchivedDate); Check.Equal(2300, st.Current.TotalPoints + st.Archived[0].TotalPoints); Check.Equal(2, st.TotalYearsTaught);
            Check.True(st.RestoreArchivedYear(0, new DateTime(2027, 5, 1)), "再次恢复应换回新学年");
            Check.True(st.Current.TotalPoints == 300 && st.Archived[0].TotalPoints == 2000, "往返切换不丢灵气");
            Check.True(!st.RestoreArchivedYear(-1, d) && !st.RestoreArchivedYear(99, d), "非法序恢复应失败");
            st.HandleArchiveButtonClick(5000, new DateTime(2027, 9, 1)); Check.Equal(1, st.HandleArchiveButtonClick(6000, new DateTime(2027, 9, 1)));
            Check.Equal(0, st.Current.TotalPoints); Check.Equal(2, st.Archived.Count);
            Check.True(st.RestoreArchivedYear(0, new DateTime(2027, 9, 2)), "空当前恢复应直接取出");
            Check.True(st.Current.TotalPoints == 300 && st.Archived.Count == 1 && st.Archived[0].TotalPoints == 2000 && st.Current.TotalPoints + st.Archived[0].TotalPoints == 2300, "空当前不入封存且灵气守恒");
        }
        finally { NoiseCultivationStore.PathOverride = old; Cleanup(path); }
    }

    private static void VerifyJsonRoundTripAndCorruptFallback()
    {
        string old = NoiseCultivationStore.PathOverride; string path = NewTempPath(); NoiseCultivationStore.PathOverride = path;
        try
        {
            var a = new NoiseCultivationStore(); a.Load(true, new DateTime(2026, 9, 1)); var d = new DateTime(2026, 11, 1);
            for (int i = 0; i < 15; i++) a.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, d, out _, out _);
            a.HandleArchiveButtonClick(1000, new DateTime(2027, 1, 15)); a.HandleArchiveButtonClick(2000, new DateTime(2027, 1, 15));
            a.RecordSessionCompletion(NoiseEffectStyle.FiveElements, 2, d, out _, out _); a.RecordSessionCompletion(NoiseEffectStyle.FiveElements, 1, d, out _, out _);
            a.SetCycle(NoiseRealmCycle.Semester);
            Check.True(File.Exists(path) && !File.Exists(path + ".tmp"), "原子写盘后主文件存在且无 .tmp 残留");
            string raw = File.ReadAllText(path, Encoding.UTF8);
            Check.True(raw.Contains("\"archived\"") && raw.Contains("\"highestRealmIndex\""), "JSON 字段缺失");
            var b = new NoiseCultivationStore(); b.Load(true, new DateTime(2026, 12, 30));
            Check.Equal(a.Current.YearLabel, b.Current.YearLabel); Check.Equal(65, b.Current.TotalPoints); Check.Equal(2, b.Current.CompletedSessions);
            Check.Equal(0, b.Current.PerfectSessions); Check.Equal(NoiseRealmCycle.Semester, b.Current.Cycle);
            Check.Equal(1, b.Archived.Count); Check.Equal(1500, b.Archived[0].TotalPoints); Check.Equal(15, b.Archived[0].CompletedSessions);
            Check.Equal("2026-2027 学年", b.Archived[0].YearLabel); Check.Equal("2027-01-15", b.Archived[0].ArchivedDate);
            Check.Equal(1, b.Archived[0].HighestRealmIndex); Check.True(!string.IsNullOrEmpty(b.Current.StartedDate));
            File.WriteAllText(path, "corrupted-content", new UTF8Encoding(false));
            var c = new NoiseCultivationStore(); c.Load(true, new DateTime(2026, 12, 30));
            Check.True(c.Current != null && c.Current.TotalPoints == 0 && c.Current.CompletedSessions == 0 && c.Archived.Count == 0, "坏文件应安全回退空档案");
            c.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, d, out _, out _);
            var dStore = new NoiseCultivationStore(); dStore.Load(true, new DateTime(2026, 12, 30)); Check.Equal(100, dStore.Current.TotalPoints);
            File.WriteAllText(path, "{\"current\":{\"totalPoints\":\"abc\",\"highestRealmIndex\":99,\"completedSessions\":-5},\"archived\":42}", new UTF8Encoding(false));
            var e = new NoiseCultivationStore(); e.Load(true, new DateTime(2026, 12, 30));
            Check.True(e.Current.TotalPoints == 0 && e.Current.CompletedSessions == 0 && e.Current.HighestRealmIndex == 8 && e.Archived.Count == 0, "脏字段应钳制回退");
            File.WriteAllText(path, "{\"current\":{\"totalPoints\":36000,\"highestRealmIndex\":8,\"completedSessions\":360,\"perfectSessions\":360,\"cycle\":0}}", new UTF8Encoding(false));
            var f = new NoiseCultivationStore(); f.Load(true, new DateTime(2026, 12, 30));
            Check.True(f.CurrentRealmIndex == 8 && f.CurrentRealmProgress == 1f && f.SessionsToNextRealm == 0 && f.Current.CompletedSessions == 360, "飞升圆满进度与节数");
        }
        finally { NoiseCultivationStore.PathOverride = old; Cleanup(path); }
    }

    private static void VerifyRealmLayoutGeometry()
    {
        var screen = new RectF { MinX = 0, MinY = 0, MaxX = 1920, MaxY = 1080 };
        float[] scales = { 0.8f, 1.0f, 1.3f };
        foreach (float u in scales)
        {
            RectF badge = NoiseMeterLayout.BadgeRect(screen, u, float.NaN, float.NaN, 1f, 0f, true);
            RectF bottomBadge = NoiseMeterLayout.BadgeRect(screen, u, 20f * u, screen.MaxY - 20f * u - (badge.MaxY - badge.MinY), 1f, 0f, true);
            foreach (RectF b in new[] { badge, bottomBadge })
            {
                var rects = NoiseMeterLayout.BuildPopover(screen, b, u, NoisePopoverTab.Realm, NoiseScheduleMode.ManualCycle, false);
                RectF pop = rects.Popover;
                Check.Near(352f * u, pop.MaxX - pop.MinX, 0.05f); Check.Near(487f * u, pop.MaxY - pop.MinY, 0.05f);
                float effectsH = NoiseMeterLayout.PopoverRect(screen, b, u, NoisePopoverTab.Effects, false).MaxY - NoiseMeterLayout.PopoverRect(screen, b, u, NoisePopoverTab.Effects, false).MinY;
                Check.Near(effectsH, pop.MaxY - pop.MinY, 0.05f);
                Check.True(pop.MinX >= screen.MinX + 8f * u - 0.01f && pop.MaxX <= screen.MaxX - 8f * u + 0.01f && pop.MinY >= screen.MinY + 8f * u - 0.01f && pop.MaxY <= screen.MaxY - 8f * u + 0.01f, "弹层出屏");
                float tw0 = rects.TabMonitor.MaxX - rects.TabMonitor.MinX, tw1 = rects.TabEffects.MaxX - rects.TabEffects.MinX, tw2 = rects.TabRealm.MaxX - rects.TabRealm.MinX;
                Check.True(MathF.Abs(tw0 - tw1) < 0.05f && MathF.Abs(tw1 - tw2) < 0.05f, "三页签应三等分");
                Check.True(!Overlaps(rects.TabMonitor, rects.TabEffects) && !Overlaps(rects.TabEffects, rects.TabRealm), "页签重叠");
                foreach (NoiseHitZone tabZone in new[] { NoiseHitZone.TabMonitor, NoiseHitZone.TabEffects, NoiseHitZone.TabRealm })
                { RectF tr = rects.RectFor(tabZone); Check.Equal(tabZone, NoiseMeterLayout.HitTestPopover(rects, (tr.MinX + tr.MaxX) * 0.5f, (tr.MinY + tr.MaxY) * 0.5f)); }
                var active = new System.Collections.Generic.List<(NoiseHitZone Zone, RectF Rect)>();
                foreach (NoiseHitZone z in NoiseMeterLayout.ZonesFor(NoisePopoverTab.Realm))
                {
                    RectF r = rects.RectFor(z); Check.True(!r.IsEmpty, $"{z} 矩形缺失"); if (r.IsEmpty) continue; active.Add((z, r));
                    Check.True(r.MaxY - r.MinY >= 28f * u - 0.01f, $"{z} 触控高度不足");
                    Check.True(r.MinX >= pop.MinX - 0.01f && r.MaxX <= pop.MaxX + 0.01f && r.MinY >= pop.MinY - 0.01f && r.MaxY <= pop.MaxY + 0.01f, $"{z} 超出弹层");
                    Check.Equal(z, NoiseMeterLayout.HitTestPopover(rects, (r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f));
                }
                for (int i = 0; i < active.Count; i++) for (int j = i + 1; j < active.Count; j++) Check.True(!Overlaps(active[i].Rect, active[j].Rect), $"控件重叠: {active[i].Zone} vs {active[j].Zone}");
                var all = new System.Collections.Generic.List<(string Name, RectF Rect)> { ("RealmCard", rects.RealmCard), ("CareerSummary", rects.CareerSummary) };
                foreach (var a in active) all.Add((a.Zone.ToString(), a.Rect));
                for (int i = 0; i < all.Count; i++)
                {
                    Check.True(!all[i].Rect.IsEmpty, $"{all[i].Name} 应为非空矩形");
                    for (int j = i + 1; j < all.Count; j++) Check.True(!Overlaps(all[i].Rect, all[j].Rect), $"区域重叠: {all[i].Name} vs {all[j].Name}");
                }
                Check.True(MathF.Abs((rects.CycleYear.MaxX - rects.CycleYear.MinX) - (rects.CycleSemester.MaxX - rects.CycleSemester.MinX)) < 0.05f, "周期两钮应等宽");
                Check.Near(60f * u, rects.RestoreYear0.MaxX - rects.RestoreYear0.MinX, 0.05f);
                Check.Equal(NoiseHitZone.PopoverBody, NoiseMeterLayout.HitTestPopover(rects, (pop.MinX + pop.MaxX) * 0.5f, rects.CareerSummary.MinY - 4f * u));
                Check.True(rects.RectFor(NoiseHitZone.EffectThreeFlowers).IsEmpty && rects.RectFor(NoiseHitZone.CalibrateBtn).IsEmpty, "非当前页签控件为空");
                var monitor = NoiseMeterLayout.BuildPopover(screen, b, u, NoisePopoverTab.Monitor, NoiseScheduleMode.ManualCycle, false);
                Check.True(monitor.RectFor(NoiseHitZone.CycleYear).IsEmpty && monitor.RectFor(NoiseHitZone.ArchiveYear).IsEmpty && monitor.RectFor(NoiseHitZone.RestoreYear0).IsEmpty, "非境界页签不暴露年谱命中");
            }
        }
    }

    private static void VerifyLogicIntegration()
    {
        string old = NoiseCultivationStore.PathOverride; string path = NewTempPath(); NoiseCultivationStore.PathOverride = path;
        try
        {
            var logic = new NoiseMeterLogic(); logic.Cultivation.Load(true, new DateTime(2026, 9, 1)); var d = new DateTime(2026, 10, 1);
            for (int i = 0; i < 14; i++) logic.Cultivation.RecordSessionCompletion(NoiseEffectStyle.ThreeFlowers, 3, d, out _, out _);
            logic.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers; logic.Config.SetTargetMinutes(1); logic.Config.SetBreakMinutes(0);
            double now = 0;
            for (int i = 0; i < 1220 && !logic.SessionCompleted; i++) { logic.Step(now, 30f - 90f, true, out _); now += 50; }
            Check.True(logic.SessionCompleted && logic.FinaleActive && !logic.FinaleIsPreview, "正式下课应结算");
            Check.Equal(3, logic.FinaleStageCount); Check.Equal(1, logic.LastBreakthroughRealm);
            Check.Equal(15, logic.Cultivation.Current.CompletedSessions);
            Check.Equal(1520, logic.Cultivation.Current.TotalPoints); // 14×100 + 第15节 100+20 末段冲刺
            Check.True(logic.ReportCardVisible && logic.LastPeriodReport != null && logic.LastPeriodReport.BreakthroughRealm == 1,
                "结算应出战报并带破境信息");
            logic.StopFinale(); Check.Equal(-1, logic.LastBreakthroughRealm);
            logic.TriggerPreviewFinale(3, 2); Check.True(logic.FinaleIsPreview && logic.LastBreakthroughRealm == 2, "预览破境铭牌参数应生效");
            logic.StopFinale(); Check.Equal(-1, logic.LastBreakthroughRealm);
            logic.TriggerPreviewFinale(3, 2); logic.ResetEnergySession(); Check.Equal(-1, logic.LastBreakthroughRealm);
            logic.TriggerPreviewFinale(); Check.Equal(-1, logic.LastBreakthroughRealm); logic.StopFinale();
        }
        finally { NoiseCultivationStore.PathOverride = old; Cleanup(path); }
    }

    private static void VerifyExamBoostCurveAndCatchUp()
    {
        var today = new DateTime(2027, 5, 28);
        Check.Equal("2027-06-07", NoiseExamBoost.DefaultNextGaokaoIso(today)); Check.Equal("2027-06-07", NoiseExamBoost.DefaultNextGaokaoIso(new DateTime(2027, 6, 7)));
        Check.Equal("2028-06-07", NoiseExamBoost.DefaultNextGaokaoIso(new DateTime(2027, 6, 8)));
        Check.True(NoiseExamBoost.ParseDateIso("2027-06-07", out DateTime parsed) && parsed == new DateTime(2027, 6, 7), "ISO 日期解析");
        Check.True(!NoiseExamBoost.ParseDateIso("2027/06/07", out _) && !NoiseExamBoost.ParseDateIso("", out _), "非法日期应拒绝");
        var off = NoiseExamBoost.Evaluate(false, "高考", "2027-06-07", today, 0, 36000); Check.True(!off.Active && MathF.Abs(off.Multiplier - 1f) < 0.0001f, "未启用应 inactive 1x");
        var bad = NoiseExamBoost.Evaluate(true, "高考", "bad", today, 0, 36000); Check.True(!bad.Active && MathF.Abs(bad.Multiplier - 1f) < 0.0001f, "非法日期应 inactive 1x");
        Check.True(!NoiseExamBoost.Evaluate(true, "高考", IsoDays(today, 366), today, 0, 36000).Active && !NoiseExamBoost.Evaluate(true, "高考", IsoDays(today, -1), today, 0, 36000).Active, "越界日期应 inactive");
        var d70 = NoiseExamBoost.Evaluate(true, "高考", IsoDays(today, 70), today, 36000, 36000);
        Check.True(d70.Active && d70.DaysLeft == 70 && MathF.Abs(d70.Multiplier - 1f) < 0.0001f && d70.BoostLabel == "", ">60 天阶梯倍率 1.0x");
        var d60 = NoiseExamBoost.Evaluate(true, "高考", IsoDays(today, 60), today, 36000, 36000); Check.Near(1.5f, d60.Multiplier);
        var d45 = NoiseExamBoost.Evaluate(true, "高考", IsoDays(today, 45), today, 36000, 36000);
        Check.True(d45.Multiplier >= 1.5f, $"45 天应 ≥1.5x 实测 {d45.Multiplier}"); Check.Equal("距高考 45 天", d45.CountdownLabel); Check.Equal("冲刺 ×1.5", d45.BoostLabel);
        var d20 = NoiseExamBoost.Evaluate(true, "高考", IsoDays(today, 20), today, 36000, 36000); Check.True(d20.Multiplier >= 2.0f, $"20 天应 ≥2.0x 实测 {d20.Multiplier}");
        var d14 = NoiseExamBoost.Evaluate(true, "高考", IsoDays(today, 14), today, 36000, 36000); Check.Near(3.0f, d14.Multiplier); Check.Equal("终极冲刺 ×3", d14.BoostLabel);
        var d10 = NoiseExamBoost.Evaluate(true, "高考", IsoDays(today, 10), today, 36000, 36000); Check.True(d10.Multiplier >= 3.0f, $"10 天应 ≥3.0x 实测 {d10.Multiplier}");
        var named = NoiseExamBoost.Evaluate(true, " 模拟考 ", IsoDays(today, 0), today, 0, 36000);
        Check.Equal("模拟考", named.ExamName); Check.Equal("今日模拟考 · 加油", named.CountdownLabel); Check.Equal("终极冲刺 ×5", named.BoostLabel); Check.True(named.Multiplier >= 4.0f, "临界 0 天保底应拉高倍率");
        Check.Equal("绝对领域、力挽狂澜", NoiseBadgeCatalog.NamesOf((int)(NoiseBadgeFlags.AbsoluteDomain | NoiseBadgeFlags.TurnTheTide), 2));
        Check.Equal("绝对领域、力挽狂澜、道心如磐…", NoiseBadgeCatalog.NamesOf(NoiseBadgeCatalog.AllMask, 3));
        string old = NoiseCultivationStore.PathOverride; string path = NewTempPath(); NoiseCultivationStore.PathOverride = path;
        try
        {
            var start = new DateTime(2027, 5, 13); // 距 2027-06-07 高考正好 25 天
            Check.Equal(25, (new DateTime(2027, 6, 7) - start).Days);
            var st = new NoiseCultivationStore(); st.Load(true, start); st.SetCycle(NoiseRealmCycle.Semester);
            st.SetClassProfile("高三(1)班", true, "高考", "2027-06-07", "考上理想大学");
            var s0 = st.GetExamStatus(start);
            Check.True(s0.Active && s0.DaysLeft == 25, "25 天高考倒计时应激活"); Check.True(s0.Multiplier >= 4f, $"晚启用 25 天保底追赶倍率应≥4x，实测 {s0.Multiplier}");
            int realm7At = -1;
            for (int i = 0; i < 50; i++) // 25 天 × 每天 2 节 = 50 节晚自习
            {
                var r = Record(st, NoiseEffectStyle.ThreeFlowers, 3, start.AddHours(12 * i), 0, false, true);
                Check.True(r.Earned >= 100, "每节至少获得基础 100 灵气"); if (realm7At < 0 && st.CurrentRealmIndex >= 7) realm7At = i + 1;
            }
            Check.True(realm7At > 0 && realm7At <= 50, $"应在 50 节内先突破大乘期，实测第 {realm7At} 节");
            Check.Equal(8, st.CurrentRealmIndex); Check.Equal(NoiseCultivation.ThresholdPointsForRealm(8, NoiseRealmCycle.Semester), st.Current.TotalPoints);
            Check.True((st.Current.UnlockedBadges & (int)NoiseBadgeFlags.RealmAscension) != 0, "抵达飞升圆满应解锁金榜题名");
            var noExam = new NoiseCultivationStore(); noExam.SetCycle(NoiseRealmCycle.Semester);
            for (int i = 0; i < 50; i++) Record(noExam, NoiseEffectStyle.ThreeFlowers, 3, start.AddHours(12 * i), 0, false, true);
            Check.True(noExam.Current.TotalPoints <= 6500, $"无考前加速应远低于飞升，实测 {noExam.Current.TotalPoints}");
            Check.True(st.Current.TotalPoints - noExam.Current.TotalPoints >= 12000, "考前加速应带来显著追赶");
        }
        finally { NoiseCultivationStore.PathOverride = old; Cleanup(path); }
    }
    private static void VerifySparklineAndReportGrades()
    {
        foreach (float dur in new[] { 300f, 2700f, 14400f }) // 5 / 45 / 240 分钟
        {
            var rec = new NoiseSparklineRecorder(); const int perBucket = 10; int total = NoiseSparklineRecorder.MaxBuckets * perBucket; float dt = dur / total;
            for (int i = 0; i < total; i++) rec.Sample((i + 0.5f) * dt, dur, 30f + (i / perBucket) * 0.5f, i < total / 2, dt);
            Check.Near(dur, rec.TotalStudySec, 0.05f); Check.Near(dur * 0.5f, rec.QuietStudySec, 0.05f); Check.Near(0.5f, rec.QuietRatio, 0.001f);
            byte[] spark = rec.SnapshotBytes(); Check.Equal(NoiseSparklineRecorder.MaxBuckets, spark.Length);
            for (int b = 0; b < NoiseSparklineRecorder.MaxBuckets; b++)
            {
                int expected = (int)MathF.Round(30f + b * 0.5f);
                Check.True(spark[b] >= 20 && spark[b] <= 110, $"分贝越界: {spark[b]}");
                Check.True(Math.Abs(spark[b] - expected) <= 1, $"第 {b} 槽应均匀覆盖（{dur}s）: {spark[b]} vs {expected}");
            }
            rec.Reset(); Check.Equal(0, rec.SnapshotBytes().Length); Check.Equal(0f, rec.TotalStudySec); Check.Equal(0f, rec.QuietRatio);
        }
        var partial = new NoiseSparklineRecorder();
        partial.Sample(10f, 300f, 5f, false, 0.5f); partial.Sample(10.5f, 300f, 200f, true, 0.5f);
        byte[] p1 = partial.SnapshotBytes(); Check.True(p1.Length == 4 && p1[0] == 20 && p1[3] >= 20 && p1[3] <= 110, $"前段槽位夹紧与均值异常: len={p1.Length}");
        partial.Sample(300f, 300f, 60f, true, 0.5f); byte[] p2 = partial.SnapshotBytes();
        Check.True(p2.Length == 90 && p2[50] == p1[3] && p2[0] == 20, "跨槽跳变应连续填满 90 点");
        Check.Equal("S", NoisePeriodReport.ComputeGrade(NoiseEffectStyle.ThreeFlowers, 3, 1f, 0)); Check.Equal("A", NoisePeriodReport.ComputeGrade(NoiseEffectStyle.ThreeFlowers, 3, 1f, 2));
        Check.Equal("B", NoisePeriodReport.ComputeGrade(NoiseEffectStyle.ThreeFlowers, 2, 0.70f, 0)); Check.Equal("B", NoisePeriodReport.ComputeGrade(NoiseEffectStyle.FiveElements, 3, 0.65f, 0));
        Check.Equal("C", NoisePeriodReport.ComputeGrade(NoiseEffectStyle.ThreeFlowers, 1, 0.35f, 0)); Check.Equal("C", NoisePeriodReport.ComputeGrade(NoiseEffectStyle.FiveElements, 2, 0.40f, 0));
        Check.Equal("D", NoisePeriodReport.ComputeGrade(NoiseEffectStyle.ThreeFlowers, 0, 0.10f, 0)); Check.Equal("D", NoisePeriodReport.ComputeGrade(NoiseEffectStyle.FiveElements, 1, 0.25f, 0));
        var logic = new NoiseMeterLogic(); logic.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers; logic.Config.SetTargetMinutes(1); logic.Config.SetBreakMinutes(0);
        double now = 0; FeedLogic(logic, ref now, 30f, 61f);
        Check.True(logic.SessionCompleted && logic.ReportCardVisible && logic.LastPeriodReport != null, "首节下课应弹战报");
        var r1 = logic.LastPeriodReport;
        Check.Equal("S", r1.Grade); Check.Near(100f, r1.QuietPercent, 0.05f); Check.True(!r1.DeltaQuietPercent.HasValue, "首节无相对变化");
        Check.Equal(90, r1.Sparkline.Length); Check.True(r1.YellowDb == 45 && r1.RedDb == 55 && r1.RedAlertCount == 0, "战报参考线与触红计数");
        Check.True(r1.EarnedPoints == 120 && r1.SprintBonusEarned && r1.StageCount == 3 && r1.CurrentStreak == 1, "首节满分战报字段");
        Check.Near(1f, r1.ExamBoostMultiplier); Check.Equal(-1, r1.BreakthroughRealm);
        logic.DismissReportCard(); Check.True(!logic.ReportCardVisible, "DismissReportCard 应收起战报"); logic.ResetEnergySession(); Check.True(!logic.ReportCardVisible, "开启新一节应自动复位战报可见");
        FeedLogic(logic, ref now, 30f, 42f); FeedLogic(logic, ref now, 78f, 25f);
        Check.True(logic.SessionCompleted && logic.LastPeriodReport != null, "第二节下课应出新战报");
        var r2 = logic.LastPeriodReport; Check.True(r2.QuietPercent < r1.QuietPercent, "节内喧哗应降低安静专注率");
        Check.True(r2.DeltaQuietPercent.HasValue && MathF.Abs(r2.DeltaQuietPercent.Value - (r2.QuietPercent - r1.QuietPercent)) < 0.001f, "相对上一节增减应精确等于两节专注率之差");
        Check.True(r2.RedAlertCount >= 1 && r2.Sparkline.Length == 90, "第二节应记录触红与 90 点曲线");
        logic.DismissReportCard(); logic.ResetEnergySession(); Check.True(logic.LastPeriodReport == r2, "重置新节应保留上一节战报对象（仅收起显隐）");
        logic.SetMockReportForTest(r2, true); Check.True(logic.ReportCardVisible && logic.LastPeriodReport == r2, "Mock 战报应可指定显隐"); logic.SetMockReportForTest(r2, false); Check.True(!logic.ReportCardVisible, "Mock 战报隐藏");
    }
    private static NoiseMeterLogic RunSprintCase(bool sprintOn, bool redInSprint,
        out bool sawSprintActive, out bool sprintActiveTooEarly)
    {
        var logic = new NoiseMeterLogic();
        logic.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers;
        logic.Config.SetTargetMinutes(30); logic.Config.SetBreakMinutes(0);
        logic.Config.FinalSprintOn = sprintOn;
        sawSprintActive = false; sprintActiveTooEarly = false;
        double now = 0;
        int totalSteps = 30 * 60 * 4 + 50;
        int redStart = 21 * 60 * 4; // 21 分钟起（已进入最后 10 分钟）
        for (int step = 0; step < totalSteps && !logic.SessionCompleted; step++)
        {
            bool noisy = redInSprint && step >= redStart && step < redStart + 32;
            logic.Step(now, (noisy ? 78f : 30f) - 90f, true, out _);
            now += 250;
            if (!logic.FinalSprintActive) continue;
            if (logic.SessionElapsedSec >= 21 * 60f) sawSprintActive = true;
            if (logic.SessionElapsedSec < 20 * 60f - 5f) sprintActiveTooEarly = true;
        }
        return logic;
    }
    private static void VerifySprintBonusAndCancel()
    {
        Check.True(new NoiseMeterConfig().FinalSprintOn, "末段冲刺默认应开启");
        var a = RunSprintCase(true, false, out bool sawActive, out bool tooEarly);
        Check.True(sawActive && !tooEarly, $"最后 10 分钟应处于冲刺态且此前不提前: saw={sawActive} early={tooEarly}");
        Check.True(a.SessionCompleted && a.ReportCardVisible && a.LastPeriodReport != null, "30 分钟课程应正常结算并出战报");
        var ra = a.LastPeriodReport;
        Check.True(!a.FinalSprintFailed && ra.SprintBonusEarned && ra.EarnedPoints == 120, "末段零触红应拿满 100+20 灵气");
        Check.Equal("S", ra.Grade); Check.Equal(120, a.Cultivation.Current.TotalPoints);
        Check.Equal(30 * 60, (int)MathF.Round(a.SessionElapsedSec));
        var b = RunSprintCase(true, true, out _, out _);
        Check.True(b.FinalSprintFailed && b.SessionCompleted && b.LastPeriodReport != null, "冲刺内触红应标记 FinalSprintFailed");
        var rb = b.LastPeriodReport;
        Check.True(!rb.SprintBonusEarned && rb.EarnedPoints == 100 && rb.RedAlertCount >= 1 && rb.Grade == "A",
            $"冲刺内触红应取消 +20 并降为 A: bonus={rb.SprintBonusEarned} pts={rb.EarnedPoints} red={rb.RedAlertCount} grade={rb.Grade}");
        Check.Equal(100, b.Cultivation.Current.TotalPoints);
        var c = RunSprintCase(false, false, out _, out _);
        Check.True(c.SessionCompleted && c.LastPeriodReport != null && !c.LastPeriodReport.SprintBonusEarned
            && c.LastPeriodReport.EarnedPoints == 100, "关闭 FinalSprintOn 不应发放冲刺加分");
    }
    private static void VerifyNineBadgesAndDedupe()
    {
        Check.Equal(9, NoiseBadgeCatalog.All.Length);
        Check.Equal(9, NoiseBadgeCatalog.CountBits(NoiseBadgeCatalog.AllMask));
        Check.Equal(0, NoiseBadgeCatalog.CountBits(0));
        for (int i = 0; i < NoiseBadgeCatalog.All.Length; i++)
            Check.True(NoiseBadgeCatalog.All[i].Flag == (NoiseBadgeFlags)(1 << i) && !string.IsNullOrEmpty(NoiseBadgeCatalog.All[i].Name)
                && !string.IsNullOrEmpty(NoiseBadgeCatalog.All[i].Desc), $"勋章目录第 {i} 项异常");
        string old = NoiseCultivationStore.PathOverride; string path = NewTempPath(); NoiseCultivationStore.PathOverride = path;
        try
        {
            var st = new NoiseCultivationStore();
            DateTime d0 = new DateTime(2026, 9, 2);
            st.Load(true, d0);
            Check.Equal(0, st.Current.CurrentStreak); Check.Equal(0, st.Current.UnlockedBadges);
            var r1 = Record(st, NoiseEffectStyle.ThreeFlowers, 3, d0);
            Check.Equal((int)NoiseBadgeFlags.AbsoluteDomain, r1.Newly, "首节零触红圆满应解锁绝对领域");
            var r2 = Record(st, NoiseEffectStyle.ThreeFlowers, 3, d0);
            Check.Equal((int)NoiseBadgeFlags.NightMarathon, r2.Newly, "同晚第二节圆满应解锁夜行千里");
            Check.Equal(2, st.Current.NightPerfectCount);
            var r3 = Record(st, NoiseEffectStyle.ThreeFlowers, 3, d0.AddDays(1));
            Check.Equal((int)NoiseBadgeFlags.StreakThree, r3.Newly, "连续第 3 节应解锁道心如磐");
            var r4 = Record(st, NoiseEffectStyle.ThreeFlowers, 3, d0.AddDays(2), 0, true, false);
            Check.Equal((int)NoiseBadgeFlags.TurnTheTide, r4.Newly, "掉能后圆满应解锁力挽狂澜");
            for (int i = 5; i <= 12; i++)
            {
                var ri = Record(st, NoiseEffectStyle.ThreeFlowers, 3, d0.AddDays(i - 1));
                int expect = i == 10 ? (int)NoiseBadgeFlags.StreakTen : 0;
                Check.Equal(expect, ri.Newly, $"第 {i} 节新解锁应为 {expect}，实测 {ri.Newly}");
            }
            Check.Equal(12, st.Current.CurrentStreak); Check.Equal(12, st.Current.BestStreak);
            for (int i = 1; i <= 3; i++)
            {
                var rs = Record(st, NoiseEffectStyle.ThreeFlowers, 3, d0.AddDays(20 + i), 0, false, true);
                int expect = i == 3 ? (int)NoiseBadgeFlags.SprintMaster : 0;
                Check.Equal(expect, rs.Newly, $"第 {i} 次冲刺新解锁应为 {expect}，实测 {rs.Newly}");
            }
            Check.Equal(3, st.Current.SprintSuccessCount);
            for (int i = 1; i <= 11; i++)
            {
                int newly = st.RecordLectureUse(d0.AddDays(30 + i));
                int expect = i == 10 ? (int)NoiseBadgeFlags.GuidedByMaster : 0;
                Check.Equal(expect, newly, $"第 {i} 次讲题免检新解锁应为 {expect}，实测 {newly}");
            }
            Check.Equal(11, st.Current.LectureGuardUses);
            Check.Equal(1560, st.Current.TotalPoints); // 15 节基础 1500 + 3 次冲刺 60
            bool goldSeen = false;
            for (int i = 0; i < 40 && !goldSeen; i++)
            {
                var rg = Record(st, NoiseEffectStyle.ThreeFlowers, 3, d0.AddDays(50 + i));
                if (rg.Broke)
                {
                    Check.Equal(2, rg.Realm); Check.Equal((int)NoiseBadgeFlags.RealmGoldenCore, rg.Newly, "突破金丹期应解锁结丹成道");
                    goldSeen = true;
                }
            }
            Check.True(goldSeen && (st.Current.UnlockedBadges & (int)NoiseBadgeFlags.RealmGoldenCore) != 0, "应自然突破至金丹期");
            DateTime examDay = new DateTime(2027, 5, 28);
            st.SetClassProfile("高三(1)班", true, "高考", "2027-06-07", "金榜题名");
            Check.Near(5f, st.GetExamStatus(examDay).Multiplier, 0.001f);
            bool ascSeen = false;
            for (int i = 0; i < 120 && !ascSeen; i++)
            {
                var ra = Record(st, NoiseEffectStyle.ThreeFlowers, 3, examDay);
                if (ra.Broke && ra.Realm == 7)
                {
                    ascSeen = true;
                    Check.Equal((int)NoiseBadgeFlags.RealmAscension, ra.Newly, "抵达大乘期应仅新解锁金榜题名");
                }
            }
            Check.True(ascSeen, "考前加速加持应真实抵达大乘期");
            Check.Equal(NoiseBadgeCatalog.AllMask, st.Current.UnlockedBadges, "9 枚成就应全部解锁");
            var rd = Record(st, NoiseEffectStyle.ThreeFlowers, 3, examDay.AddDays(1));
            Check.Equal(0, rd.Newly, "已解锁成就不应重复计为新解锁");
        }
        finally { NoiseCultivationStore.PathOverride = old; Cleanup(path); }
    }
    private static void VerifyPersistenceV5AndLegacyCompat()
    {
        string old = NoiseCultivationStore.PathOverride; string path = NewTempPath(); NoiseCultivationStore.PathOverride = path;
        try
        {
            var a = new NoiseCultivationStore();
            a.Load(true, new DateTime(2026, 9, 1));
            string longClass = "  高三年级一班冲刺重点班超长名称示例  ";
            string longExam = "  超长考试名称示例文字超出十个字  ";
            string longReward = "  考上理想大学并坚持每天晚自习冲呀冲呀冲呀冲呀冲呀冲呀冲呀冲呀冲呀冲呀  ";
            string expectedClass = longClass.Trim().Substring(0, 16);
            string expectedExam = longExam.Trim().Substring(0, 10);
            string expectedReward = longReward.Trim().Substring(0, 32);
            a.SetClassProfile(longClass, true, longExam, "2027-06-07", longReward);
            Check.True(longClass.Trim().Length > 16 && longExam.Trim().Length > 10 && longReward.Trim().Length > 32, "截断测试输入应超长");
            Check.Equal(expectedClass, a.ClassName); Check.Equal(expectedExam, a.ExamName); Check.Equal(expectedReward, a.MilestoneReward);
            Check.Equal("2027-06-07", a.ExamDateIso); Check.True(a.ExamCountdownOn, "考试开关应保存");
            DateTime day = new DateTime(2027, 5, 28);
            for (int i = 0; i < 3; i++) Record(a, NoiseEffectStyle.ThreeFlowers, 3, day, 0, false, true);
            a.RecordLectureUse(day); a.RecordLectureUse(day);
            Check.True(a.Current.CurrentStreak == 3 && a.Current.BestStreak == 3 && a.Current.NightPerfectCount == 3, "连胜/同晚计数");
            Check.True(a.Current.SprintSuccessCount == 3 && a.Current.LectureGuardUses == 2 && a.Current.LastNightDate == "2027-05-28", "冲刺/讲题统计");
            int oldMask = (int)(NoiseBadgeFlags.AbsoluteDomain | NoiseBadgeFlags.StreakThree | NoiseBadgeFlags.NightMarathon | NoiseBadgeFlags.SprintMaster);
            Check.Equal(oldMask, a.Current.UnlockedBadges);
            Check.True(File.Exists(path) && !File.Exists(path + ".tmp"), "原子写盘主文件存在且无 .tmp");
            string raw = File.ReadAllText(path, Encoding.UTF8);
            Check.True(raw.Contains("\"className\"") && raw.Contains("\"examCountdownOn\"") && raw.Contains("\"examDateIso\"")
                && raw.Contains("\"unlockedBadges\"") && raw.Contains("\"currentStreak\"") && raw.Contains("\"lectureGuardUses\""), "V5 JSON 字段缺失");
            var b = new NoiseCultivationStore(); b.Load(true, new DateTime(2026, 12, 30));
            Check.Equal(a.ClassName, b.ClassName); Check.Equal(a.ExamCountdownOn, b.ExamCountdownOn);
            Check.Equal(a.ExamName, b.ExamName); Check.Equal(a.ExamDateIso, b.ExamDateIso); Check.Equal(a.MilestoneReward, b.MilestoneReward);
            Check.Equal(a.Current.TotalPoints, b.Current.TotalPoints); Check.Equal(a.Current.CurrentStreak, b.Current.CurrentStreak);
            Check.Equal(a.Current.BestStreak, b.Current.BestStreak); Check.Equal(a.Current.UnlockedBadges, b.Current.UnlockedBadges);
            Check.Equal(a.Current.NightPerfectCount, b.Current.NightPerfectCount); Check.Equal(a.Current.LastNightDate, b.Current.LastNightDate);
            Check.Equal(a.Current.SprintSuccessCount, b.Current.SprintSuccessCount); Check.Equal(a.Current.LectureGuardUses, b.Current.LectureGuardUses);
            Check.Near(a.GetExamStatus(day).Multiplier, b.GetExamStatus(day).Multiplier, 0.001f);
            a.HandleArchiveButtonClick(1000, new DateTime(2027, 6, 1)); a.HandleArchiveButtonClick(2000, new DateTime(2027, 6, 1));
            Check.Equal(0, a.Current.TotalPoints); Check.Equal(expectedClass, a.ClassName); Check.Equal("2027-06-07", a.ExamDateIso);
            Check.True(a.ExamCountdownOn && a.ExamName == expectedExam && a.MilestoneReward == expectedReward, "学年封存后班级/大考/约定偏好应保留");
            var c = new NoiseCultivationStore(); c.Load(true, new DateTime(2027, 6, 2));
            Check.Equal(expectedClass, c.ClassName); Check.Equal(expectedExam, c.ExamName);
            Check.Equal(1, c.Archived.Count); Check.Equal(oldMask, c.Archived[0].UnlockedBadges); Check.Equal(2, c.Archived[0].LectureGuardUses);
            c.SetClassProfile("新班级", true, "月考", "2027/06/07", "奖励");
            Check.Equal("", c.ExamDateIso); Check.Equal("月考", c.ExamName);
            DateTime may28 = new DateTime(2027, 5, 28);
            Check.Equal(10, c.GetExamStatus(may28).DaysLeft);
            c.SetClassProfile("", false, "   ", "", "");
            Check.Equal("", c.ClassName); Check.True(!c.ExamCountdownOn && c.ExamName == "高考", "空考名应回退高考");
            Check.True(!c.GetExamStatus(may28).Active, "关闭考试倒计时应 inactive");
            File.WriteAllText(path, "{\"version\":1,\"current\":{\"id\":\"legacy\",\"yearLabel\":\"2026-2027 学年\",\"totalPoints\":1500,\"completedSessions\":15,\"perfectSessions\":15,\"highestRealmIndex\":1,\"cycle\":0,\"startedDate\":\"2026-09-01\",\"archivedDate\":\"\"},\"archived\":[]}", new UTF8Encoding(false));
            var d = new NoiseCultivationStore(); d.Load(true, new DateTime(2027, 1, 1));
            Check.True(d.ClassName == "" && !d.ExamCountdownOn && d.ExamName == "高考" && d.ExamDateIso == "" && d.MilestoneReward == "", "旧 V4 JSON 缺省偏好");
            Check.True(d.Current.TotalPoints == 1500 && d.Current.CompletedSessions == 15 && d.CurrentRealmIndex == 1, "旧 V4 档案灵气/境界应保留");
            Check.True(d.Current.UnlockedBadges == 0 && d.Current.CurrentStreak == 0 && d.Current.BestStreak == 0
                && d.Current.NightPerfectCount == 0 && d.Current.LastNightDate == "" && d.Current.SprintSuccessCount == 0
                && d.Current.LectureGuardUses == 0, "旧 V4 JSON 新字段应缺省为 0/空");
            var leg = Record(d, NoiseEffectStyle.ThreeFlowers, 3, new DateTime(2027, 1, 2));
            Check.Equal((int)NoiseBadgeFlags.AbsoluteDomain, leg.Newly, "旧 V4 档案读入后应能正常解锁新成就");
        }
        finally { NoiseCultivationStore.PathOverride = old; Cleanup(path); }
    }
    private static void VerifySoundSynth()
    {
        VerifyWav(NoiseSoundSynth.BuildAlertWav(), 0.55, 0.85, "alert");
        VerifyFinaleVariant(NoiseEffectStyle.ThreeFlowers, 3, requireStereoWidth: true);
        VerifyFinaleVariant(NoiseEffectStyle.ThreeFlowers, 2, requireStereoWidth: true);
        VerifyFinaleVariant(NoiseEffectStyle.ThreeFlowers, 1, requireStereoWidth: false);
        VerifyFinaleVariant(NoiseEffectStyle.ThreeFlowers, 0, requireStereoWidth: false);
        VerifyFinaleVariant(NoiseEffectStyle.FiveElements, 5, requireStereoWidth: true);
        VerifyFinaleVariant(NoiseEffectStyle.FiveElements, 3, requireStereoWidth: true);
        VerifyFinaleVariant(NoiseEffectStyle.FiveElements, 0, requireStereoWidth: false);
        VerifySoundDispatchAndDefaults();
    }
    private static void VerifyFinaleVariant(NoiseEffectStyle style, int stage, bool requireStereoWidth)
    {
        byte[] normal = NoiseSoundSynth.BuildFinaleWav(style, stage, false);
        byte[] bt = NoiseSoundSynth.BuildFinaleWav(style, stage, true);
        double nDur = VerifyWav(normal, 1.9, 5.5, $"{style}-{stage}", requireStereoWidth);
        double bDur = VerifyWav(bt, 1.9, 5.5, $"{style}-{stage}-bt", requireStereoWidth);
        (double lo, double hi) spec = style == NoiseEffectStyle.FiveElements
            ? stage >= 5 ? (4.8, 5.5) : stage == 3 ? (2.9, 3.6) : (1.9, 2.5)
            : stage >= 3 ? (4.4, 5.1) : stage == 2 ? (3.0, 3.7) : stage == 1 ? (2.2, 2.8) : (1.9, 2.5);
        Check.True(nDur >= spec.lo && nDur <= spec.hi, $"{style}-{stage} 普通版时长 {nDur:F2}s 应落在 {spec.lo}~{spec.hi}s");
        Check.True(bDur >= nDur - 0.001, $"{style}-{stage} 破境版不应短于普通版: {bDur:F2} < {nDur:F2}");
        Check.True(!normal.AsSpan().SequenceEqual(bt.AsSpan()), $"{style}-{stage} 破境版应与普通版不同");
        double tailStart = style == NoiseEffectStyle.FiveElements ? 1.90 : 1.70;
        double normalTail = TailHighEnergy(normal, tailStart);
        double btTail = TailHighEnergy(bt, tailStart);
        Check.True(btTail > normalTail * 1.01, $"{style}-{stage} 破境玉磬应增强高音尾韵: {normalTail:F2} -> {btTail:F2}");
    }
    private static double VerifyWav(byte[] wav, double minSec, double maxSec, string tag, bool requireStereoWidth = false)
    {
        Check.True(wav != null && wav.Length > 44, $"{tag} WAV 为空");
        if (wav == null || wav.Length <= 44) return 0.0;
        Check.True(wav[0] == (byte)'R' && wav[1] == (byte)'I' && wav[2] == (byte)'F' && wav[3] == (byte)'F'
            && wav[8] == (byte)'W' && wav[9] == (byte)'A' && wav[10] == (byte)'V' && wav[11] == (byte)'E'
            && wav[12] == (byte)'f' && wav[13] == (byte)'m' && wav[14] == (byte)'t' && wav[15] == (byte)' '
            && wav[36] == (byte)'d' && wav[37] == (byte)'a' && wav[38] == (byte)'t' && wav[39] == (byte)'a', $"{tag} RIFF/WAVE 头标识错误");
        int riffSize = BitConverter.ToInt32(wav, 4), fmtSize = BitConverter.ToInt32(wav, 16), dataSize = BitConverter.ToInt32(wav, 40);
        int fmt = BitConverter.ToInt16(wav, 20), ch = BitConverter.ToInt16(wav, 22), sr = BitConverter.ToInt32(wav, 24);
        int br = BitConverter.ToInt32(wav, 28), ba = BitConverter.ToInt16(wav, 32), bits = BitConverter.ToInt16(wav, 34);
        Check.True(riffSize == wav.Length - 8 && fmtSize == 16 && dataSize == wav.Length - 44 && (dataSize & 3) == 0,
            $"{tag} WAV 尺寸字段不匹配: riff={riffSize} fmt={fmtSize} data={dataSize} len={wav.Length}");
        Check.True(fmt == 1 && ch == 2 && sr == 44100 && br == 176400 && ba == 4 && bits == 16,
            $"{tag} PCM 格式头错误: fmt={fmt} ch={ch} sr={sr} br={br} ba={ba} bits={bits}");
        int frames = dataSize / 4; double seconds = frames / 44100.0;
        Check.True(seconds >= minSec && seconds <= maxSec, $"{tag} 时长越界: {seconds:F2}s");
        int peak = 0; long energy = 0, stereoDiff = 0; bool clipped = false;
        for (int i = 0; i < frames; i++)
        {
            int l = BitConverter.ToInt16(wav, 44 + i * 4), r = BitConverter.ToInt16(wav, 44 + i * 4 + 2);
            int a = Math.Max(Math.Abs(l), Math.Abs(r));
            if (a > peak) peak = a;
            if (a >= 32767) clipped = true;
            energy += (long)l * l + (long)r * r;
            stereoDiff += Math.Abs(l - r);
        }
        int firstL = BitConverter.ToInt16(wav, 44), firstR = BitConverter.ToInt16(wav, 46);
        int lastL = BitConverter.ToInt16(wav, wav.Length - 4), lastR = BitConverter.ToInt16(wav, wav.Length - 2);
        Check.True(peak > 1000 && energy > 0, $"{tag} 采样应非全零且响度充足（peak={peak}）");
        Check.True(!clipped && peak < 32760, $"{tag} 采样应无削波（peak={peak}）");
        Check.True(firstL == 0 && firstR == 0 && lastL == 0 && lastR == 0, $"{tag} 淡入/淡出应以零起止（{firstL},{firstR}/{lastL},{lastR}）");
        if (requireStereoWidth) Check.True(stereoDiff > (long)frames * 40, $"{tag} 应具明显立体声声场分离度（diff={stereoDiff}）");
        return seconds;
    }
    private static double TailHighEnergy(byte[] wav, double fromSec)
    {
        int frames = (wav.Length - 44) / 4;
        int start = Math.Clamp((int)Math.Round(fromSec * 44100.0), 2, Math.Max(2, frames - 1));
        double sum = 0.0; int count = 0;
        for (int i = start; i < frames; i++)
        {
            double l0 = BitConverter.ToInt16(wav, 44 + i * 4), r0 = BitConverter.ToInt16(wav, 44 + i * 4 + 2);
            double l1 = BitConverter.ToInt16(wav, 44 + (i - 1) * 4), r1 = BitConverter.ToInt16(wav, 44 + (i - 1) * 4 + 2);
            double l2 = BitConverter.ToInt16(wav, 44 + (i - 2) * 4), r2 = BitConverter.ToInt16(wav, 44 + (i - 2) * 4 + 2);
            double dl = l0 - 2.0 * l1 + l2, dr = r0 - 2.0 * r1 + r2;
            sum += dl * dl + dr * dr; count++;
        }
        return count > 0 ? sum / count : 0.0;
    }
    private static void VerifySoundDispatchAndDefaults()
    {
        var cfg = new NoiseMeterConfig();
        Check.True(!cfg.SoundAlertOn && cfg.FinaleSoundOn, "方案 A 默认值应为 SoundAlertOn=false、FinaleSoundOn=true");
        cfg.FinaleSoundOn = false; cfg.SoundAlertOn = true; cfg.ResetDefaults();
        Check.True(!cfg.SoundAlertOn && cfg.FinaleSoundOn, "ResetDefaults 应恢复方案 A 双开关默认值");
        string old = NoiseCultivationStore.PathOverride; string path = NewTempPath(); NoiseCultivationStore.PathOverride = path;
        try
        {
            var logic = new NoiseMeterLogic();
            logic.Cultivation.Load(true, new DateTime(2026, 9, 1));
            Check.Equal(0, logic.FinaleSeq);
            logic.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers; logic.Config.SetTargetMinutes(1); logic.Config.SetBreakMinutes(0);
            double now = 0; FeedLogic(logic, ref now, 30f, 61f);
            Check.True(logic.FinaleActive && !logic.FinaleIsPreview && logic.FinaleSeq == 1, $"真实结算应自增 FinaleSeq: seq={logic.FinaleSeq}");
            logic.TriggerPreviewFinale(); Check.Equal(2, logic.FinaleSeq);
            logic.TriggerPreviewFinale(); Check.Equal(3, logic.FinaleSeq);
            logic.StopFinale();
            NoiseSoundSynth.ResetTestStats();
            int lastSeq = 0;
            logic.Config.FinaleSoundOn = false; logic.Config.SoundAlertOn = false;
            NoiseSoundSynth.Sync(logic, ref lastSeq, true, true);
            Check.True(NoiseSoundSynth.PlayCountForTest == 0 && lastSeq == 0, "双关时不应播放任何声音");
            logic.Config.SoundAlertOn = true;
            NoiseSoundSynth.Sync(logic, ref lastSeq, true, true);
            Check.True(NoiseSoundSynth.PlayCountForTest == 1 && NoiseSoundSynth.LastPlayedKindForTest == "alert" && lastSeq == 0,
                $"仅开警戒音应只播 alert: count={NoiseSoundSynth.PlayCountForTest} kind={NoiseSoundSynth.LastPlayedKindForTest}");
            NoiseSoundSynth.Sync(logic, ref lastSeq, false, true);
            Check.Equal(1, NoiseSoundSynth.PlayCountForTest);
            logic.Config.SoundAlertOn = false; logic.Config.FinaleSoundOn = true;
            logic.TriggerPreviewFinale(); int seq1 = logic.FinaleSeq; lastSeq = 0;
            NoiseSoundSynth.ResetTestStats();
            NoiseSoundSynth.Sync(logic, ref lastSeq, true, true);
            Check.True(NoiseSoundSynth.PlayCountForTest == 1 && NoiseSoundSynth.LastPlayedKindForTest == "three" && lastSeq == seq1,
                $"开启特效音预览应播 three 且不误播警戒音: count={NoiseSoundSynth.PlayCountForTest} kind={NoiseSoundSynth.LastPlayedKindForTest}");
            NoiseSoundSynth.Sync(logic, ref lastSeq, false, true);
            Check.Equal(1, NoiseSoundSynth.PlayCountForTest);
            logic.TriggerPreviewFinale(3, 2); NoiseSoundSynth.ResetTestStats();
            NoiseSoundSynth.Sync(logic, ref lastSeq, false, true);
            Check.True(NoiseSoundSynth.PlayCountForTest == 1 && NoiseSoundSynth.LastPlayedKindForTest == "three-bt",
                $"破境预览应播三花升华: kind={NoiseSoundSynth.LastPlayedKindForTest}");
            logic.Config.EffectStyle = NoiseEffectStyle.FiveElements; logic.TriggerPreviewFinale(); NoiseSoundSynth.ResetTestStats();
            NoiseSoundSynth.Sync(logic, ref lastSeq, false, true);
            Check.True(NoiseSoundSynth.PlayCountForTest == 1 && NoiseSoundSynth.LastPlayedKindForTest == "five",
                $"五气预览应播 five: kind={NoiseSoundSynth.LastPlayedKindForTest}");
            logic.Config.FinaleSoundOn = false; logic.Config.SoundAlertOn = true;
            logic.TriggerPreviewFinale(); int seqOff = logic.FinaleSeq; lastSeq = seqOff - 1;
            NoiseSoundSynth.ResetTestStats();
            NoiseSoundSynth.Sync(logic, ref lastSeq, true, true);
            Check.True(NoiseSoundSynth.PlayCountForTest == 0 && lastSeq == seqOff,
                $"关闭特效音后预览应静默但记录序号: count={NoiseSoundSynth.PlayCountForTest} seq={lastSeq}/{seqOff}");
            logic.Config.FinaleSoundOn = true; logic.TriggerPreviewFinale(); int directSeq = -1;
            NoiseSoundSynth.ResetTestStats();
            NoiseSoundSynth.PlayFinaleNow(logic, ref directSeq, true);
            Check.True(directSeq == logic.FinaleSeq && NoiseSoundSynth.PlayCountForTest == 1
                && NoiseSoundSynth.LastPlayedKindForTest.StartsWith("five", StringComparison.Ordinal), "PlayFinaleNow 应记录序号并播放五气");
            NoiseSoundSynth.Stop();
            Check.True(NoiseSoundSynth.StopCountForTest == 1, "Stop 应记录停止次数");
            NoiseSoundSynth.ResetTestStats();
            Check.True(NoiseSoundSynth.LastPlayedKindForTest == "" && NoiseSoundSynth.PlayCountForTest == 0
                && NoiseSoundSynth.StopCountForTest == 0, "ResetTestStats 应清零观测字段");
        }
        finally { NoiseCultivationStore.PathOverride = old; Cleanup(path); }
    }
    private static void VerifyPowerPolicy()
    {
        Check.True(NoisePowerPolicy.IsHighRes4k(3840, 2160) && NoisePowerPolicy.IsHighRes4k(3840, 2000)
            && !NoisePowerPolicy.IsHighRes4k(2560, 1600) && !NoisePowerPolicy.IsHighRes4k(1920, 1080) && !NoisePowerPolicy.IsHighRes4k(0, 0), "4K 判定");
        Check.True(NoisePowerPolicy.IsEcoActive(true, false) && NoisePowerPolicy.IsEcoActive(false, true)
            && NoisePowerPolicy.IsEcoActive(true, true) && !NoisePowerPolicy.IsEcoActive(false, false), "全自动省电激活规则");
        // 仅徽章：低内存/高压自动 160ms，正常机 65ms（含 4K 无壁纸）
        Check.Near(65f, (float)NoisePowerPolicy.ResolveThrottleMs(false, false, false, false, 1920, 1080), 0.001f);
        Check.Near(65f, (float)NoisePowerPolicy.ResolveThrottleMs(false, false, false, false, 3840, 2160), 0.001f);
        Check.Near(160f, (float)NoisePowerPolicy.ResolveThrottleMs(false, false, true, false, 1920, 1080), 0.001f);
        Check.Near(160f, (float)NoisePowerPolicy.ResolveThrottleMs(false, false, false, true, 1920, 1080), 0.001f);
        // 壁纸态：正常 4K 自动 125ms / 非 4K 65ms；低配省电自动 200ms
        Check.Near(125f, (float)NoisePowerPolicy.ResolveThrottleMs(true, false, false, false, 3840, 2160), 0.001f);
        Check.Near(65f, (float)NoisePowerPolicy.ResolveThrottleMs(true, false, false, false, 1920, 1080), 0.001f);
        Check.Near(200f, (float)NoisePowerPolicy.ResolveThrottleMs(true, false, true, false, 1920, 1080), 0.001f);
        Check.Near(200f, (float)NoisePowerPolicy.ResolveThrottleMs(true, false, false, true, 3840, 2160), 0.001f);
        // 活跃动画（红光/下课/校准/阶跃）：正常机 0ms 即时，低配省电自动封顶 33ms
        Check.Near(0f, (float)NoisePowerPolicy.ResolveThrottleMs(false, true, false, false, 3840, 2160), 0.001f);
        Check.Near(33f, (float)NoisePowerPolicy.ResolveThrottleMs(false, true, true, false, 1920, 1080), 0.001f);
        Check.Near(33f, (float)NoisePowerPolicy.ResolveThrottleMs(true, true, false, true, 3840, 2160), 0.001f);
        var c4kEco = NoisePowerPolicy.WallpaperCacheSize(3840, 2160, true);
        Check.True(c4kEco.CacheW == 1920 && c4kEco.CacheH == 1080, $"4K 省电应半分辨率: {c4kEco.CacheW}x{c4kEco.CacheH}");
        var c4kFull = NoisePowerPolicy.WallpaperCacheSize(3840, 2160, false);
        Check.True(c4kFull.CacheW == 3840 && c4kFull.CacheH == 2160, $"4K 非省电应原分辨率: {c4kFull.CacheW}x{c4kFull.CacheH}");
        var c1080Eco = NoisePowerPolicy.WallpaperCacheSize(1920, 1080, true);
        Check.True(c1080Eco.CacheW == 1920 && c1080Eco.CacheH == 1080, $"1080p 省电不降档: {c1080Eco.CacheW}x{c1080Eco.CacheH}");
    }
    private static bool Overlaps(RectF a, RectF b)
        => a.MinX < b.MaxX - 0.01f && a.MaxX > b.MinX + 0.01f && a.MinY < b.MaxY - 0.01f && a.MaxY > b.MinY + 0.01f;
}
