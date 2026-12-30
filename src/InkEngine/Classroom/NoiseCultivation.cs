// [职责] V5 九境长线修仙成长：九境表、灵气换算、只进不退学年档案、考前冲刺与 9 成就勋章、5 秒二次防误触封存、一键恢复续修与 NativeAOT 零反射原子 JSON 持久化
// [测试] --unittest NoiseMeter / --noisetest / --noiseshow
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace InkEngine;

internal enum NoiseRealmCycle { AcademicYear = 0, Semester = 1 }

internal readonly record struct NoiseRealmDef(int Index, string Name, string Subtitle, float Ratio, uint ColorRgb);

/// <summary>九境静态定义与纯换算工具（零 Win32/UI 依赖）。</summary>
internal static class NoiseCultivation
{
    internal static readonly NoiseRealmDef[] Realms =
    {
        new(0, "炼气期", "初入静室 · 心浮渐沉", 0.00f, 0x6EE7B7),
        new(1, "筑基期", "夯实根基 · 笔耕不辍", 0.04f, 0x10B981),
        new(2, "金丹期", "凝心聚气 · 渐入佳境", 0.11f, 0x38BDF8),
        new(3, "元婴期", "心如止水 · 气定神闲", 0.21f, 0x818CF8),
        new(4, "化神期", "融会贯通 · 举一反三", 0.34f, 0xE879F9),
        new(5, "炼虚期", "物我两忘 · 专注如渊", 0.50f, 0xF59E0B),
        new(6, "合体期", "全班同心 · 众志成城", 0.67f, 0xFBBF24),
        new(7, "大乘期", "厚积薄发 · 势不可挡", 0.84f, 0xFB7185),
        new(8, "飞升圆满", "九境圆满 · 金榜题名", 1.00f, 0xFDE047),
    };

    internal static int MaxPointsFor(NoiseRealmCycle cycle)
        => cycle == NoiseRealmCycle.Semester ? 18000 : 36000;

    internal static int PointsForStage(NoiseEffectStyle style, int stageCount)
    {
        if (style == NoiseEffectStyle.ThreeFlowers)
        {
            int s = Math.Clamp(stageCount, 0, 3);
            return s == 3 ? 100 : s == 2 ? 70 : s == 1 ? 40 : 10;
        }
        if (style == NoiseEffectStyle.FiveElements)
        {
            int s = Math.Clamp(stageCount, 0, 5);
            return s == 5 ? 100 : s == 4 ? 80 : s == 3 ? 60 : s == 2 ? 40 : s == 1 ? 25 : 10;
        }
        return 0;
    }

    internal static bool IsPerfectStage(NoiseEffectStyle style, int stageCount)
        => (style == NoiseEffectStyle.ThreeFlowers && stageCount >= 3)
           || (style == NoiseEffectStyle.FiveElements && stageCount >= 5);

    internal static int ThresholdPointsForRealm(int realmIndex, NoiseRealmCycle cycle)
    {
        int idx = Math.Clamp(realmIndex, 0, Realms.Length - 1);
        return (int)Math.Round((double)Realms[idx].Ratio * MaxPointsFor(cycle), MidpointRounding.AwayFromZero);
    }

    internal static int RealmIndexForPoints(int totalPoints, NoiseRealmCycle cycle)
    {
        int pts = Math.Max(0, totalPoints);
        for (int i = Realms.Length - 1; i >= 0; i--)
            if (pts >= ThresholdPointsForRealm(i, cycle)) return i;
        return 0;
    }

    internal static string YearLabelFor(DateTime now)
        => now.Month >= 9
            ? string.Format(CultureInfo.InvariantCulture, "{0}-{1} 学年", now.Year, now.Year + 1)
            : string.Format(CultureInfo.InvariantCulture, "{0}-{1} 学年", now.Year - 1, now.Year);

    internal static string DateText(DateTime now)
        => now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

/// <summary>单个学年的执教修为档案；封存后 ArchivedDate 非空。</summary>
internal sealed class NoiseYearRecord
{
    public string Id { get; set; } = "";
    public string YearLabel { get; set; } = "";
    public int TotalPoints { get; set; }
    public int CompletedSessions { get; set; }
    public int PerfectSessions { get; set; }
    public int HighestRealmIndex { get; set; }
    public NoiseRealmCycle Cycle { get; set; } = NoiseRealmCycle.AcademicYear;
    public string StartedDate { get; set; } = "";
    public string ArchivedDate { get; set; } = "";
    // V5 持久化扩展（旧 V4 JSON 缺省自动为 0/空，完全向后兼容）
    public int UnlockedBadges { get; set; }
    public int CurrentStreak { get; set; }
    public int BestStreak { get; set; }
    public int NightPerfectCount { get; set; }
    public string LastNightDate { get; set; } = "";
    public int SprintSuccessCount { get; set; }
    public int LectureGuardUses { get; set; }
}

/// <summary>修为档案仓库：当前学年 + 历届封存列表，永久保留且只进不退。</summary>
internal sealed class NoiseCultivationStore
{
    private const double ArchiveConfirmMs = 5000.0;
    private readonly List<NoiseYearRecord> _archived = new();
    private double _archiveArmUntilMs;
    private bool _diskAllowed;

    internal static string PathOverride;

    private static string FilePath => PathOverride ?? Path.Combine(UserDataPaths.RoamingRoot, "cultivation-history.json");

    public NoiseCultivationStore()
    {
        DateTime now = DateTime.Now;
        Current = CreateFreshYear(NoiseCultivation.YearLabelFor(now), now);
    }

    public NoiseYearRecord Current { get; private set; }
    public IReadOnlyList<NoiseYearRecord> Archived => _archived;
    public bool ArchiveConfirmArmed => _archiveArmUntilMs > 0;

    // V5 班级/大考/约定偏好（存于 cultivation-history.json 根节点，封存切换学年时依然保留）
    public string ClassName { get; private set; } = "";
    public bool ExamCountdownOn { get; private set; }
    public string ExamName { get; private set; } = "高考";
    public string ExamDateIso { get; private set; } = "";
    public string MilestoneReward { get; private set; } = "";

    public int MaxPointsFor(NoiseRealmCycle cycle) => NoiseCultivation.MaxPointsFor(cycle);
    public int PointsForStage(NoiseEffectStyle style, int stageCount) => NoiseCultivation.PointsForStage(style, stageCount);

    public int CurrentRealmIndex
        => Math.Max(Current.HighestRealmIndex, NoiseCultivation.RealmIndexForPoints(Current.TotalPoints, Current.Cycle));

    public float CurrentRealmProgress
    {
        get
        {
            int idx = CurrentRealmIndex;
            if (idx >= NoiseCultivation.Realms.Length - 1) return 1f;
            int max = MaxPointsFor(Current.Cycle);
            int lower = NoiseCultivation.ThresholdPointsForRealm(idx, Current.Cycle);
            int upper = NoiseCultivation.ThresholdPointsForRealm(idx + 1, Current.Cycle);
            if (upper <= lower || max <= 0) return 1f;
            return Math.Clamp((Current.TotalPoints - lower) / (float)(upper - lower), 0f, 1f);
        }
    }

    public int SessionsToNextRealm
    {
        get
        {
            int idx = CurrentRealmIndex;
            if (idx >= NoiseCultivation.Realms.Length - 1) return 0;
            int nextPts = NoiseCultivation.ThresholdPointsForRealm(idx + 1, Current.Cycle);
            int curPts = Current.TotalPoints;
            return Math.Max(1, (nextPts - curPts + 99) / 100);
        }
    }

    public int TotalYearsTaught
    {
        get
        {
            int n = _archived.Count + (HasAnyRecord(Current) ? 1 : 0);
            return n < 1 ? 1 : n;
        }
    }

    public int CareerSessions
    {
        get
        {
            int sum = Current.CompletedSessions;
            for (int i = 0; i < _archived.Count; i++) sum += _archived[i].CompletedSessions;
            return sum;
        }
    }

    public int CareerPerfectSessions
    {
        get
        {
            int sum = Current.PerfectSessions;
            for (int i = 0; i < _archived.Count; i++) sum += _archived[i].PerfectSessions;
            return sum;
        }
    }

    public float ArchiveConfirmRemainSec(double nowMs)
    {
        if (_archiveArmUntilMs <= 0) return 0f;
        double remain = (_archiveArmUntilMs - nowMs) / 1000.0;
        return remain <= 0 ? 0f : (float)remain;
    }

    public void TickConfirm(double nowMs)
    {
        if (_archiveArmUntilMs > 0 && nowMs >= _archiveArmUntilMs) _archiveArmUntilMs = 0;
    }

    public bool SetCycle(NoiseRealmCycle cycle)
    {
        if (Current.Cycle == cycle) return false;
        Current.Cycle = cycle;
        SaveAtomic();
        return true;
    }

    /// <summary>保存班级名/大考倒计时/约定（长度安全截断、日期合法化后原子落盘；封存学年不清除）。</summary>
    public void SetClassProfile(string className, bool examOn, string examName, string examDateIso, string reward)
    {
        ClassName = ClipText(className, 16);
        ExamCountdownOn = examOn;
        string trimmedName = examName?.Trim() ?? "";
        ExamName = ClipText(string.IsNullOrEmpty(trimmedName) ? "高考" : trimmedName, 10);
        ExamDateIso = NoiseExamBoost.NormalizeDateIso(examDateIso);
        MilestoneReward = ClipText(reward, 32);
        SaveAtomic();
    }

    /// <summary>按当前档案灵气与周期计算考前冲刺状态；ExamDateIso 为空时自动取距 today 最近的 6 月 7 日。</summary>
    public NoiseExamStatus GetExamStatus(DateTime today)
    {
        if (Current == null) return NoiseExamBoost.Evaluate(false, "", "", today, 0, 0);
        string iso = string.IsNullOrWhiteSpace(ExamDateIso)
            ? NoiseExamBoost.DefaultNextGaokaoIso(today)
            : ExamDateIso;
        return NoiseExamBoost.Evaluate(ExamCountdownOn, ExamName, iso, today,
            Current.TotalPoints, MaxPointsFor(Current.Cycle));
    }

    /// <summary>单节结算记账（旧 5 参重载，100% 兼容既有调用）：默认无触红/掉能/冲刺加分。</summary>
    public bool RecordSessionCompletion(NoiseEffectStyle style, int stageCount, DateTime now,
        out int newRealmIndex, out int earnedPoints)
        => RecordSessionCompletion(style, stageCount, now, 0, false, false,
            out newRealmIndex, out earnedPoints, out _, out _);

    /// <summary>
    /// 单节结算记账（V5 完整重载）：先算基础灵气 → 叠加考前冲刺倍率与末段冲刺 +20 →
    /// 更新连胜/同晚圆满/冲刺守护次数 → 判定并解锁 9 枚成就 → 最高境界只升不降 → 原子落盘。
    /// 返回值表示本节是否触发破境。
    /// </summary>
    public bool RecordSessionCompletion(NoiseEffectStyle style, int stageCount, DateTime now,
        int redAlertsInPeriod, bool hadEnergyDrop, bool sprintBonus,
        out int newRealmIndex, out int earnedPoints, out int newlyUnlockedBadges, out float appliedBoost)
    {
        NoiseYearRecord cur = EnsureCurrent(now);
        appliedBoost = GetExamStatus(now).Multiplier;
        int basePts = NoiseCultivation.PointsForStage(style, stageCount);
        earnedPoints = (int)MathF.Round(basePts * appliedBoost) + (sprintBonus ? 20 : 0);
        newlyUnlockedBadges = 0;
        if (basePts <= 0 && !sprintBonus)
        {
            newRealmIndex = CurrentRealmIndex;
            return false;
        }
        bool perfect = NoiseCultivation.IsPerfectStage(style, stageCount);
        int oldMask = NormalizeBadgeMask(cur.UnlockedBadges);
        cur.TotalPoints = Math.Max(0, cur.TotalPoints) + earnedPoints;
        cur.CompletedSessions++;
        if (perfect)
        {
            cur.PerfectSessions++;
            cur.CurrentStreak = Math.Max(0, cur.CurrentStreak) + 1;
        }
        else cur.CurrentStreak = 0;
        cur.BestStreak = Math.Max(Math.Max(0, cur.BestStreak), cur.CurrentStreak);
        UpdateNightCount(cur, perfect, now);
        if (sprintBonus) cur.SprintSuccessCount = Math.Max(0, cur.SprintSuccessCount) + 1;
        int computed = NoiseCultivation.RealmIndexForPoints(cur.TotalPoints, cur.Cycle);
        bool broke = false;
        if (computed > cur.HighestRealmIndex)
        {
            cur.HighestRealmIndex = computed;
            broke = true;
        }
        int realm = CurrentRealmIndex;
        int mask = EvaluateBadgeMask(cur, perfect, redAlertsInPeriod, hadEnergyDrop, realm);
        newlyUnlockedBadges = mask & ~oldMask;
        cur.UnlockedBadges = mask;
        newRealmIndex = realm;
        SaveAtomic();
        return broke;
    }

    /// <summary>累计一次讲题免检护航（由逻辑层按节节流调用）；返回本次新解锁的成就位掩码（已解锁返回 0）。</summary>
    public int RecordLectureUse(DateTime now)
    {
        NoiseYearRecord cur = EnsureCurrent(now);
        cur.LectureGuardUses = Math.Max(0, cur.LectureGuardUses) + 1;
        int oldMask = NormalizeBadgeMask(cur.UnlockedBadges);
        int newMask = oldMask;
        if (cur.LectureGuardUses >= 10) newMask |= (int)NoiseBadgeFlags.GuidedByMaster;
        cur.UnlockedBadges = newMask;
        SaveAtomic();
        return newMask & ~oldMask;
    }

    private NoiseYearRecord EnsureCurrent(DateTime now)
    {
        if (Current == null) Current = CreateFreshYear(NoiseCultivation.YearLabelFor(now), now);
        if (string.IsNullOrEmpty(Current.YearLabel)) Current.YearLabel = NoiseCultivation.YearLabelFor(now);
        if (string.IsNullOrEmpty(Current.StartedDate)) Current.StartedDate = NoiseCultivation.DateText(now);
        return Current;
    }

    /// <summary>同晚圆满计数：圆满按日期累加，同一晚出现非圆满立即清零；跨晚重新计数。</summary>
    private static void UpdateNightCount(NoiseYearRecord r, bool perfect, DateTime now)
    {
        string date = NoiseCultivation.DateText(now);
        bool sameNight = string.Equals(r.LastNightDate, date, StringComparison.Ordinal);
        r.LastNightDate = date;
        if (!perfect)
        {
            r.NightPerfectCount = 0;
            return;
        }
        r.NightPerfectCount = sameNight ? Math.Max(0, r.NightPerfectCount) + 1 : 1;
    }

    /// <summary>基于本节结果与累计统计判定 9 枚成就位掩码（已解锁勋章 sticky 保留）。</summary>
    private static int EvaluateBadgeMask(NoiseYearRecord r, bool perfect, int redAlertsInPeriod,
        bool hadEnergyDrop, int realmIndex)
    {
        int mask = NormalizeBadgeMask(r.UnlockedBadges);
        if (perfect && redAlertsInPeriod <= 0) mask |= (int)NoiseBadgeFlags.AbsoluteDomain;
        if (perfect && hadEnergyDrop) mask |= (int)NoiseBadgeFlags.TurnTheTide;
        if (r.CurrentStreak >= 3) mask |= (int)NoiseBadgeFlags.StreakThree;
        if (r.CurrentStreak >= 10) mask |= (int)NoiseBadgeFlags.StreakTen;
        if (r.NightPerfectCount >= 2) mask |= (int)NoiseBadgeFlags.NightMarathon;
        if (r.SprintSuccessCount >= 3) mask |= (int)NoiseBadgeFlags.SprintMaster;
        if (r.LectureGuardUses >= 10) mask |= (int)NoiseBadgeFlags.GuidedByMaster;
        if (realmIndex >= 2) mask |= (int)NoiseBadgeFlags.RealmGoldenCore;
        if (realmIndex >= 7) mask |= (int)NoiseBadgeFlags.RealmAscension;
        return mask;
    }

    private static int NormalizeBadgeMask(int mask) => mask & NoiseBadgeCatalog.AllMask;

    private static string ClipText(string text, int maxChars)
    {
        if (string.IsNullOrEmpty(text)) return "";
        string trimmed = text.Trim();
        if (maxChars <= 0) return "";
        if (trimmed.Length <= maxChars) return trimmed;
        int len = maxChars;
        if (char.IsHighSurrogate(trimmed[len - 1])) len--;
        return trimmed.Substring(0, len).TrimEnd();
    }

    /// <summary>封存按钮三态：-1 空学年不处理；0 进入/重入 5 秒二次确认；1 确认封存并开启新学年。</summary>
    public int HandleArchiveButtonClick(double nowMs, DateTime now)
    {
        if (!HasAnyRecord(Current)) return -1;
        bool armed = _archiveArmUntilMs > 0 && nowMs < _archiveArmUntilMs;
        if (!armed)
        {
            _archiveArmUntilMs = Math.Max(1.0, nowMs + ArchiveConfirmMs);
            return 0;
        }
        _archiveArmUntilMs = 0;
        string date = NoiseCultivation.DateText(now);
        var old = Current;
        old.ArchivedDate = date;
        _archived.Insert(0, old);
        string nextLabel = NoiseCultivation.YearLabelFor(now);
        if (old.YearLabel == nextLabel || old.YearLabel.StartsWith(nextLabel, StringComparison.Ordinal))
            nextLabel += " · 新卷";
        Current = CreateFreshYear(nextLabel, now);
        SaveAtomic();
        return 1;
    }

    /// <summary>一键恢复指定封存学年；若当前学年已有记录则自动安全封存，灵气永不丢失。</summary>
    public bool RestoreArchivedYear(int archiveIndex, DateTime now)
    {
        if (archiveIndex < 0 || archiveIndex >= _archived.Count) return false;
        var target = _archived[archiveIndex];
        _archived.RemoveAt(archiveIndex);
        if (HasAnyRecord(Current))
        {
            Current.ArchivedDate = NoiseCultivation.DateText(now);
            _archived.Insert(0, Current);
        }
        target.ArchivedDate = "";
        Current = target;
        SaveAtomic();
        return true;
    }

    /// <summary>载入档案：自检模式且未设测试路径时只读内存，绝不碰用户真实目录。</summary>
    public void Load(bool selfCheckMode = false, DateTime? today = null)
    {
        _archiveArmUntilMs = 0;
        _archived.Clear();
        ResetClassProfile();
        DateTime now = today ?? DateTime.Now;
        string label = NoiseCultivation.YearLabelFor(now);
        if (selfCheckMode && PathOverride == null)
        {
            _diskAllowed = false;
            Current = CreateFreshYear(label, now);
            return;
        }
        _diskAllowed = true;
        string path = FilePath;
        try
        {
            if (!File.Exists(path))
            {
                Current = CreateFreshYear(label, now);
                return;
            }
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                Current = CreateFreshYear(label, now);
                return;
            }
            Current = root.TryGetProperty("current", out var curEl) && curEl.ValueKind == JsonValueKind.Object
                ? ReadRecord(curEl, now, label)
                : CreateFreshYear(label, now);
            Current.ArchivedDate = "";
            if (root.TryGetProperty("archived", out var arrEl) && arrEl.ValueKind == JsonValueKind.Array)
                foreach (var item in arrEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    var rec = ReadRecord(item, now, label);
                    if (string.IsNullOrEmpty(rec.ArchivedDate)) rec.ArchivedDate = NoiseCultivation.DateText(now);
                    _archived.Add(rec);
                }
            ReadClassProfile(root);
        }
        catch (Exception)
        {
            /* 有意忽略：坏档案安全回退当前学年（ADR-005 D5） */
            _archived.Clear();
            ResetClassProfile();
            Current = CreateFreshYear(label, now);
        }
    }

    private void ResetClassProfile()
    {
        ClassName = "";
        ExamCountdownOn = false;
        ExamName = "高考";
        ExamDateIso = "";
        MilestoneReward = "";
    }

    private void ReadClassProfile(JsonElement root)
    {
        ClassName = ClipText(ReadString(root, "className"), 16);
        ExamCountdownOn = ReadBool(root, "examCountdownOn");
        string name = ReadString(root, "examName");
        ExamName = ClipText(string.IsNullOrWhiteSpace(name) ? "高考" : name, 10);
        ExamDateIso = NoiseExamBoost.NormalizeDateIso(ReadString(root, "examDateIso"));
        MilestoneReward = ClipText(ReadString(root, "milestoneReward"), 32);
    }

    private static bool HasAnyRecord(NoiseYearRecord r)
        => r != null && (r.TotalPoints > 0 || r.CompletedSessions > 0);

    private static string NewId() => Guid.NewGuid().ToString("N");

    private static NoiseYearRecord CreateFreshYear(string label, DateTime now) => new()
    {
        Id = NewId(),
        YearLabel = label,
        Cycle = NoiseRealmCycle.AcademicYear,
        StartedDate = NoiseCultivation.DateText(now),
    };

    private void SaveAtomic()
    {
        if (!_diskAllowed) return;
        string path = FilePath;
        string tmp = path + ".tmp";
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteNumber("version", 1);
                writer.WritePropertyName("current");
                WriteRecordObject(writer, Current ?? new NoiseYearRecord());
                writer.WritePropertyName("archived");
                writer.WriteStartArray();
                for (int i = 0; i < _archived.Count; i++) WriteRecordObject(writer, _archived[i]);
                writer.WriteEndArray();
                writer.WriteString("className", ClassName ?? "");
                writer.WriteBoolean("examCountdownOn", ExamCountdownOn);
                writer.WriteString("examName", ExamName ?? "高考");
                writer.WriteString("examDateIso", ExamDateIso ?? "");
                writer.WriteString("milestoneReward", MilestoneReward ?? "");
                writer.WriteEndObject();
                writer.Flush();
                stream.Flush(true);
            }
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception)
        {
            /* 有意忽略：修为落盘失败不阻断课堂（ADR-005 D5） */
        }
    }

    private static void WriteRecordObject(Utf8JsonWriter writer, NoiseYearRecord r)
    {
        writer.WriteStartObject();
        writer.WriteString("id", r.Id ?? "");
        writer.WriteString("yearLabel", r.YearLabel ?? "");
        writer.WriteNumber("totalPoints", Math.Max(0, r.TotalPoints));
        writer.WriteNumber("completedSessions", Math.Max(0, r.CompletedSessions));
        writer.WriteNumber("perfectSessions", Math.Max(0, r.PerfectSessions));
        writer.WriteNumber("highestRealmIndex", Math.Clamp(r.HighestRealmIndex, 0, NoiseCultivation.Realms.Length - 1));
        writer.WriteNumber("cycle", (int)r.Cycle);
        writer.WriteString("startedDate", r.StartedDate ?? "");
        writer.WriteString("archivedDate", r.ArchivedDate ?? "");
        writer.WriteNumber("unlockedBadges", NormalizeBadgeMask(r.UnlockedBadges));
        writer.WriteNumber("currentStreak", Math.Max(0, r.CurrentStreak));
        writer.WriteNumber("bestStreak", Math.Max(0, r.BestStreak));
        writer.WriteNumber("nightPerfectCount", Math.Max(0, r.NightPerfectCount));
        writer.WriteString("lastNightDate", r.LastNightDate ?? "");
        writer.WriteNumber("sprintSuccessCount", Math.Max(0, r.SprintSuccessCount));
        writer.WriteNumber("lectureGuardUses", Math.Max(0, r.LectureGuardUses));
        writer.WriteEndObject();
    }

    private static NoiseYearRecord ReadRecord(JsonElement e, DateTime now, string fallbackLabel)
    {
        var r = new NoiseYearRecord
        {
            Id = ReadString(e, "id"),
            YearLabel = ReadString(e, "yearLabel"),
            TotalPoints = ReadInt(e, "totalPoints"),
            CompletedSessions = ReadInt(e, "completedSessions"),
            PerfectSessions = ReadInt(e, "perfectSessions"),
            HighestRealmIndex = ReadInt(e, "highestRealmIndex"),
            Cycle = ReadInt(e, "cycle") == 1 ? NoiseRealmCycle.Semester : NoiseRealmCycle.AcademicYear,
            StartedDate = ReadString(e, "startedDate"),
            ArchivedDate = ReadString(e, "archivedDate"),
            UnlockedBadges = ReadInt(e, "unlockedBadges"),
            CurrentStreak = ReadInt(e, "currentStreak"),
            BestStreak = ReadInt(e, "bestStreak"),
            NightPerfectCount = ReadInt(e, "nightPerfectCount"),
            LastNightDate = ReadString(e, "lastNightDate"),
            SprintSuccessCount = ReadInt(e, "sprintSuccessCount"),
            LectureGuardUses = ReadInt(e, "lectureGuardUses"),
        };
        if (string.IsNullOrEmpty(r.Id)) r.Id = NewId();
        if (string.IsNullOrEmpty(r.YearLabel)) r.YearLabel = fallbackLabel;
        if (string.IsNullOrEmpty(r.StartedDate)) r.StartedDate = NoiseCultivation.DateText(now);
        r.TotalPoints = Math.Max(0, r.TotalPoints);
        r.CompletedSessions = Math.Max(0, r.CompletedSessions);
        r.PerfectSessions = Math.Clamp(r.PerfectSessions, 0, r.CompletedSessions);
        r.HighestRealmIndex = Math.Clamp(r.HighestRealmIndex, 0, NoiseCultivation.Realms.Length - 1);
        r.UnlockedBadges = NormalizeBadgeMask(r.UnlockedBadges);
        r.CurrentStreak = Math.Max(0, r.CurrentStreak);
        r.BestStreak = Math.Max(r.CurrentStreak, r.BestStreak);
        r.NightPerfectCount = Math.Max(0, r.NightPerfectCount);
        r.SprintSuccessCount = Math.Max(0, r.SprintSuccessCount);
        r.LectureGuardUses = Math.Max(0, r.LectureGuardUses);
        return r;
    }

    private static string ReadString(JsonElement e, string name)
        => e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";

    private static bool ReadBool(JsonElement e, string name)
        => e.TryGetProperty(name, out var p) && (p.ValueKind == JsonValueKind.True
            || (p.ValueKind == JsonValueKind.String
                && string.Equals(p.GetString(), "true", StringComparison.OrdinalIgnoreCase)));

    private static int ReadInt(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var p)) return 0;
        if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out int n)) return n;
        if (p.ValueKind == JsonValueKind.String
            && int.TryParse(p.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int s)) return s;
        return 0;
    }
}
