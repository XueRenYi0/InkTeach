// [职责] 自习修仙 V5 纯逻辑扩展：9 枚高中成就勋章目录、智能考前冲刺加速、全程分贝心电图采样器与本节静修战报（零 Win32/D2D 依赖）
// [测试] --unittest NoiseMeter / --noisetest
//
// 本文件是 V5 高能玩法的纯逻辑基座（第一批：无 Win32 / D2D / 渲染依赖，可 L1 直接单测）：
//   1. NoiseBadgeCatalog：9 枚高中成就勋章，用 9 位位掩码存进学年档案，零集合开销、JSON 只需一个整数。
//   2. NoiseExamBoost：智能考前冲刺加速。
//        - 阶梯底线：≤14 天 3.0×，≤30 天 2.0×，≤60 天 1.5×，>60 天 1.0×；
//        - 智能追赶：距大考 ≤90 天且未满灵气时，按「每天约 2 节晚自习、每节基准 90 灵气」
//          估算保底配速，目标在大考前夕稳稳到达 92% 灵气（大乘→飞升区间），
//          最终倍率取阶梯与配速的较大值，并向上取整到清爽档位（上限 5.0×）。
//   3. NoiseSparklineRecorder：把任意时长（5 分钟短节 ~ 240 分钟连堂）的分贝轨迹均匀压成
//      固定 90 个 byte 槽位（20..110 dB）。只保留一个 90 字节数组 + 活跃桶累加器，
//      采样路径零 GC、堆内存恒定远小于 200 字节；同时精确积分总学习秒数与安静专注秒数。
//   4. NoisePeriodReport：下课结算后交给战报卡的只读数据模型（评级 S/A/B/C/D、专注率、
//      相对上一节变化、触红次数、收益、考前倍率、冲刺加分、连胜、新解锁成就、分贝轨迹、
//      黄/红参考线与破境信息）。
using System;
using System.Globalization;
using System.Text;

namespace InkEngine;

/// <summary>9 枚高中成就勋章位掩码（持久化到学年档案，零额外集合开销）。</summary>
[Flags]
internal enum NoiseBadgeFlags
{
    None = 0,
    /// <summary>绝对领域：单节全程 0 次触红且圆满。</summary>
    AbsoluteDomain = 1 << 0,
    /// <summary>力挽狂澜：中途掉过能量后靠自律修回满格圆满。</summary>
    TurnTheTide = 1 << 1,
    /// <summary>道心如磐：连续 3 节达成圆满。</summary>
    StreakThree = 1 << 2,
    /// <summary>星河长明：连续 10 节达成圆满。</summary>
    StreakTen = 1 << 3,
    /// <summary>夜行千里：单晚连上 ≥ 2 节且全部圆满。</summary>
    NightMarathon = 1 << 4,
    /// <summary>稳守收官：累计 3 次守住末段冲刺零触红。</summary>
    SprintMaster = 1 << 5,
    /// <summary>明师指路：累计使用讲题免检护航满 10 次。</summary>
    GuidedByMaster = 1 << 6,
    /// <summary>结丹成道：突破至金丹期及以上。</summary>
    RealmGoldenCore = 1 << 7,
    /// <summary>金榜题名：抵达大乘期或飞升圆满。</summary>
    RealmAscension = 1 << 8,
}

/// <summary>单枚成就勋章的展示定义。</summary>
/// <param name="Flag">勋章位（唯一，9 枚之一）。</param>
/// <param name="Name">四字勋章名（如「绝对领域」）。</param>
/// <param name="Desc">达成条件简述（供悬停/战报展示）。</param>
internal readonly record struct NoiseBadgeDef(NoiseBadgeFlags Flag, string Name, string Desc);

/// <summary>9 枚高中成就勋章静态目录与位掩码工具。</summary>
internal static class NoiseBadgeCatalog
{
    /// <summary>全部 9 枚勋章的合法位掩码（0x1FF）。</summary>
    internal const int AllMask = (1 << 9) - 1;

    /// <summary>按枚举位序排列的 9 枚勋章定义（名称与达成条件文案供战报/弹窗展示）。</summary>
    internal static readonly NoiseBadgeDef[] All =
    {
        new(NoiseBadgeFlags.AbsoluteDomain, "绝对领域", "单节全程 0 次触红且圆满"),
        new(NoiseBadgeFlags.TurnTheTide, "力挽狂澜", "中途掉能后修回满格圆满"),
        new(NoiseBadgeFlags.StreakThree, "道心如磐", "连续 3 节达成圆满"),
        new(NoiseBadgeFlags.StreakTen, "星河长明", "连续 10 节达成圆满"),
        new(NoiseBadgeFlags.NightMarathon, "夜行千里", "单晚连上 2 节全部圆满"),
        new(NoiseBadgeFlags.SprintMaster, "稳守收官", "累计 3 次守住末段冲刺零触红"),
        new(NoiseBadgeFlags.GuidedByMaster, "明师指路", "累计 10 次讲题免检护航"),
        new(NoiseBadgeFlags.RealmGoldenCore, "结丹成道", "突破至金丹期及以上"),
        new(NoiseBadgeFlags.RealmAscension, "金榜题名", "抵达大乘期或飞升圆满"),
    };

    /// <summary>统计掩码中已解锁的勋章数（自动忽略 9 位以外的脏位）。</summary>
    /// <param name="mask">存档中的成就位掩码。</param>
    /// <returns>已解锁枚数 0..9。</returns>
    internal static int CountBits(int mask)
    {
        int x = mask & AllMask;
        int count = 0;
        while (x != 0)
        {
            count += x & 1;
            x >>= 1;
        }
        return count;
    }

    /// <summary>按目录顺序拼接已解锁勋章名，最多取 maxCount 枚，超出以省略号提示。</summary>
    /// <param name="mask">成就位掩码。</param>
    /// <param name="maxCount">最多展示的勋章名数量（默认 3 枚）。</param>
    internal static string NamesOf(int mask, int maxCount = 3)
    {
        if (mask == 0 || maxCount <= 0) return "";
        var sb = new StringBuilder();
        int taken = 0;
        bool truncated = false;
        for (int i = 0; i < All.Length; i++)
        {
            if (((int)All[i].Flag & mask) == 0) continue;
            if (taken >= maxCount)
            {
                truncated = true;
                break;
            }
            if (taken > 0) sb.Append('、');
            sb.Append(All[i].Name);
            taken++;
        }
        if (truncated) sb.Append('…');
        return sb.ToString();
    }

    /// <summary>判断指定勋章位是否已解锁。</summary>
    /// <returns>该位已置位时为 true。</returns>
    internal static bool Has(int mask, NoiseBadgeFlags flag)
        => (mask & (int)flag) == (int)flag;
}

/// <summary>
/// 智能考前冲刺快照：是否启用、剩余天数、最终倍率与展示文案。
/// </summary>
/// <param name="Active">是否处于有效倒计时期内（未启用 / 日期非法 / 超出 0..365 天为 false）。</param>
/// <param name="DaysLeft">距考试日的自然日差（0 表示今天考试）。</param>
/// <param name="Multiplier">最终灵气倍率（1.0..5.0）；未激活时恒为 1.0。</param>
/// <param name="ExamName">净化后的考试名称（默认「高考」）。</param>
/// <param name="CountdownLabel">倒计时胶囊文案，如「距高考 25 天」「今日高考 · 加油」。</param>
/// <param name="BoostLabel">倍率标签，如「冲刺 ×1.5」「终极冲刺 ×3」；倍率 ≤1.01 时为空串。</param>
public readonly record struct NoiseExamStatus(
    bool Active,
    int DaysLeft,
    float Multiplier,
    string ExamName,
    string CountdownLabel,
    string BoostLabel);

/// <summary>
/// 智能考前冲刺加速计算器（零 Win32/UI 依赖，纯函数便于单测）。
/// 设计目标：考前越近基础倍率越高；晚启用的班级也能靠「智能追赶保底配速」在考前冲进高境界，
/// 但倍率封顶 5.0×，避免数值失控。
/// </summary>
internal static class NoiseExamBoost
{
    // 清爽倍率档位：所有 raw 倍率都向上取整到这几档，标签不会出现 ×1.333 这类杂乱数字。
    private static readonly float[] CleanTiers = { 1.0f, 1.5f, 2.0f, 2.5f, 3.0f, 4.0f, 5.0f };

    /// <summary>返回距 today 最近的 6 月 7 日；今天已过当年 6 月 7 日则取明年（格式 yyyy-MM-dd）。</summary>
    internal static string DefaultNextGaokaoIso(DateTime today)
    {
        DateTime day = today.Date;
        DateTime gk = new DateTime(day.Year, 6, 7);
        if (day > gk) gk = new DateTime(day.Year + 1, 6, 7);
        return gk.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>严格解析 yyyy-MM-dd（InvariantCulture）；空串或非法格式返回 false。</summary>
    internal static bool ParseDateIso(string iso, out DateTime date)
    {
        date = default;
        if (string.IsNullOrEmpty(iso)) return false;
        if (!DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out date)) return false;
        date = date.Date;
        return true;
    }

    /// <summary>把任意字符串日期合法化为 yyyy-MM-dd；空串或非法格式返回空串（由调用方回退默认值）。</summary>
    internal static string NormalizeDateIso(string iso)
    {
        if (!ParseDateIso(iso?.Trim(), out DateTime date)) return "";
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>按每天约 2 节晚自习估算剩余可上节数（至少 4 节，避免临近考试除零/倍率爆炸）。</summary>
    internal static int EstimatedSessionsLeft(int daysLeft)
        => Math.Max(4, Math.Max(0, daysLeft) * 2);

    /// <summary>计算最终考前倍率与标签；未启用、日期非法或超出 0..365 天返回 inactive（1x）。</summary>
    internal static NoiseExamStatus Evaluate(bool enabled, string examName, string examDateIso,
        DateTime today, int currentPoints, int maxPoints)
    {
        if (!enabled) return Inactive();
        if (!ParseDateIso(examDateIso, out DateTime examDate)) return Inactive();
        int daysLeft = (examDate.Date - today.Date).Days;
        if (daysLeft < 0 || daysLeft > 365) return Inactive();
        string name = string.IsNullOrWhiteSpace(examName) ? "高考" : examName.Trim();
        float tier = TierForDays(daysLeft);
        float raw = tier;
        int maxPts = Math.Max(1, maxPoints);
        int curPts = Math.Max(0, currentPoints);
        if (daysLeft <= 90 && curPts < maxPts)
        {
            int estSessions = EstimatedSessionsLeft(daysLeft);
            int needed = Math.Max(0, TargetReachPoints(maxPts) - curPts);
            float rawPace = needed <= 0 ? 1f : needed / (estSessions * 90f);
            raw = MathF.Max(tier, rawPace);
        }
        float mult = RoundUpTier(raw);
        string countdown = daysLeft == 0
            ? "今日" + name + " · 加油"
            : string.Format(CultureInfo.InvariantCulture, "距{0} {1} 天", name, daysLeft);
        string boost = mult > 1.01f
            ? (daysLeft <= 14 ? "终极冲刺 ×" : "冲刺 ×") + mult.ToString("0.#", CultureInfo.InvariantCulture)
            : "";
        return new NoiseExamStatus(true, daysLeft, mult, name, countdown, boost);
    }

    /// <summary>按天数的阶梯保底倍率：≤14 天 3.0x，≤30 天 2.0x，≤60 天 1.5x，否则 1.0x。</summary>
    internal static float TierForDays(int daysLeft)
    {
        if (daysLeft <= 14) return 3.0f;
        if (daysLeft <= 30) return 2.0f;
        if (daysLeft <= 60) return 1.5f;
        return 1.0f;
    }

    /// <summary>大考前夕保底目标：满分 92%（向上取整，例如学年制 36000 → 33120，对应大乘→飞升区间）。</summary>
    internal static int TargetReachPoints(int maxPoints)
    {
        int maxPts = Math.Max(1, maxPoints);
        return (int)MathF.Ceiling(maxPts * 0.92f);
    }

    private static NoiseExamStatus Inactive()
        => new(false, 0, 1f, "", "", "");

    /// <summary>向上取整到清爽档位 {1.0, 1.5, 2.0, 2.5, 3.0, 4.0, 5.0}，上限 5.0。</summary>
    internal static float RoundUpTier(float raw)
    {
        if (float.IsNaN(raw) || raw <= 1.0f) return 1.0f;
        for (int i = 0; i < CleanTiers.Length; i++)
            if (CleanTiers[i] >= raw - 1e-4f) return CleanTiers[i];
        return 5.0f;
    }
}

/// <summary>
/// 全程分贝心电图采样器：把任意时长（5 分钟短节 ~ 240 分钟连堂）均匀映射到
/// 固定 90 个 byte 槽位（20..110 dB），同时精确累计安静专注时长与总学习时长。
/// 内存固定（一个 90 字节数组 + 少量标量字段，恒定 &lt; 200 字节），采样路径零 GC。
/// </summary>
/// <remarks>
/// 槽位计算：bucket = Clamp((int)(elapsedSec / targetSec * 90), 0, 89)；
/// 同一槽位内写入多帧采样时保存算术均值，跨槽跳变时用上一槽均值补齐空槽，
/// 保证战报卡折线无论 5 分钟还是 240 分钟都连续、均匀且完全落在 20..110 dB 内。
/// </remarks>
internal sealed class NoiseSparklineRecorder
{
    public const int MaxBuckets = 90;
    private const byte MinDb = 20;
    private const byte MaxDb = 110;

    // 槽位设计：固定 90 字节（每槽 1 byte 存 20..110 dB 的桶内算术均值），
    // 配合活跃桶累加器和总量字段，实例堆占用恒定 < 200 字节，采样不分配内存。
    private readonly byte[] _buckets = new byte[MaxBuckets];
    private int _activeBucket = -1;
    private float _activeSum;
    private int _activeCount;
    private int _filledCount;

    /// <summary>本节累计学习秒数（按 dt 积分，暂停/课间不计入）。</summary>
    public float TotalStudySec { get; private set; }

    /// <summary>本节累计安静（Zone==Quiet 或讲题免检）秒数。</summary>
    public float QuietStudySec { get; private set; }

    /// <summary>精确安静专注率 0..1（总学习时长为 0 时返回 0）。</summary>
    public float QuietRatio
        => TotalStudySec > 1e-4f ? Math.Clamp(QuietStudySec / TotalStudySec, 0f, 1f) : 0f;

    /// <summary>当前已填充到的有效槽位数（0..90），未开始采样时为 0。</summary>
    internal int FilledBuckets => Math.Clamp(_filledCount, 0, MaxBuckets);

    /// <summary>
    /// 喂入一帧采样：累计学习/安静时长，并把 smoothedDb 写入 elapsedSec 对应的均分槽位。
    /// 同一槽位内做算术均值；跨槽时自动冻结旧槽并对跳过的空格做保持填充，保证曲线连续。
    /// dt 为负或非有限值时按 0 处理（仍然记录 dB 槽位，不影响轨迹完整性）。
    /// </summary>
    public void Sample(float elapsedSec, float targetSec, float smoothedDb, bool quietOrLecture, float dt)
    {
        float step = float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f ? 0f : dt;
        TotalStudySec += step;
        if (quietOrLecture) QuietStudySec += step;
        int db = ClampDb(smoothedDb);
        int bucket = ResolveBucket(elapsedSec, targetSec);
        if (bucket == _activeBucket)
        {
            _activeSum += db;
            _activeCount++;
            _buckets[bucket] = (byte)ClampAverage(_activeSum, _activeCount);
            return;
        }
        int prev = _activeBucket;
        if (prev >= 0 && prev < MaxBuckets && _activeCount > 0)
            _buckets[prev] = (byte)ClampAverage(_activeSum, _activeCount);
        if (prev < 0)
        {
            for (int i = 0; i < bucket; i++) _buckets[i] = (byte)db;
        }
        else if (bucket > prev + 1)
        {
            byte hold = _buckets[prev];
            for (int i = prev + 1; i < bucket; i++) _buckets[i] = hold;
        }
        _activeBucket = bucket;
        _activeSum = db;
        _activeCount = 1;
        _buckets[bucket] = (byte)db;
        if (bucket + 1 > _filledCount) _filledCount = bucket + 1;
    }

    /// <summary>返回已填充有效长度的拷贝（供战报卡绘制折线；未采样时为空数组）。</summary>
    /// <returns>长度 0..90 的 20..110 dB 字节数组独立副本。</returns>
    public byte[] SnapshotBytes()
    {
        if (_activeBucket >= 0 && _activeBucket < MaxBuckets && _activeCount > 0)
            _buckets[_activeBucket] = (byte)ClampAverage(_activeSum, _activeCount);
        int len = FilledBuckets;
        if (len <= 0) return Array.Empty<byte>();
        var copy = new byte[len];
        Array.Copy(_buckets, copy, len);
        return copy;
    }

    /// <summary>取指定槽位当前均值（dB，20..110）；越界或尚未填充返回 0。</summary>
    internal int BucketDb(int index)
    {
        if (index < 0 || index >= FilledBuckets) return 0;
        return _buckets[index];
    }

    /// <summary>新节清零（槽位、时长统计、活跃桶状态全部复位）。</summary>
    public void Reset()
    {
        Array.Clear(_buckets, 0, _buckets.Length);
        _activeBucket = -1;
        _activeSum = 0f;
        _activeCount = 0;
        _filledCount = 0;
        TotalStudySec = 0f;
        QuietStudySec = 0f;
    }

    /// <summary>把 (elapsedSec / targetSec) 映射到 0..89 槽位，越界夹紧并防护 NaN/除零。</summary>
    private static int ResolveBucket(float elapsedSec, float targetSec)
    {
        if (float.IsNaN(elapsedSec) || float.IsInfinity(elapsedSec)) elapsedSec = 0f;
        if (float.IsNaN(targetSec) || float.IsInfinity(targetSec) || targetSec <= 0f) return 0;
        float ratio = elapsedSec / targetSec;
        if (float.IsNaN(ratio) || float.IsInfinity(ratio)) ratio = 0f;
        int bucket = (int)(ratio * MaxBuckets);
        return Math.Clamp(bucket, 0, MaxBuckets - 1);
    }

    /// <summary>把分贝四舍五入并夹紧到 20..110；NaN/无穷回退到 20。</summary>
    private static int ClampDb(float db)
    {
        if (float.IsNaN(db) || float.IsInfinity(db)) return MinDb;
        return Math.Clamp((int)MathF.Round(db), MinDb, MaxDb);
    }

    /// <summary>算桶内算术均值并取整夹紧到 20..110 dB（空桶回退 20）。</summary>
    private static int ClampAverage(float sum, int count)
    {
        if (count <= 0 || float.IsNaN(sum) || float.IsInfinity(sum)) return MinDb;
        return Math.Clamp((int)MathF.Round(sum / count), MinDb, MaxDb);
    }
}

/// <summary>本节静修战报（下课结算后展示一次，供战报卡绘制与成就提示）。</summary>
/// <remarks>
/// 由 NoiseMeterLogic 在下课结算时构造；Sparkline 是采样器快照的独立拷贝，
/// 新一节复位采样器不会影响已发出的战报对象；BreakthroughRealm 与 LastBreakthroughRealm 保持一致。
/// 首节 DeltaQuietPercent 为 null，之后每节记录相对上一节结算专注率的百分点变化。
/// </remarks>
internal sealed class NoisePeriodReport
{
    /// <summary>本节使用的能量样式（三花 / 五气 / 极简）。</summary>
    public NoiseEffectStyle Style { get; init; }
    /// <summary>本节下课瞬间的阶数（三花 0..3 / 五气 0..5）。</summary>
    public int StageCount { get; init; }
    /// <summary>S=满格且 0 红灯；A=满格；B=降 1 档或能量 ≥60%；C=≥30%；D=&lt;30%。</summary>
    public string Grade { get; init; } = "D";
    /// <summary>安静专注率 0..100（由心电图采样器按时间精确积分）。</summary>
    public float QuietPercent { get; init; }
    /// <summary>相对上一节专注率变化（百分点）；本节为首节时为 null。</summary>
    public float? DeltaQuietPercent { get; init; }
    /// <summary>本节触发的红灯报警次数。</summary>
    public int RedAlertCount { get; init; }
    /// <summary>本节实际计入档案的灵气（已含考前倍率与冲刺加分）。</summary>
    public int EarnedPoints { get; init; }
    /// <summary>本节结算时生效的考前冲刺倍率（未启用为 1）。</summary>
    public float ExamBoostMultiplier { get; init; } = 1f;
    /// <summary>本节是否拿到末段冲刺 +20 加分。</summary>
    public bool SprintBonusEarned { get; init; }
    /// <summary>结算后的连续圆满节数。</summary>
    public int CurrentStreak { get; init; }
    /// <summary>本节新解锁成就位掩码（用于战报卡弹出勋章提示）。</summary>
    public int NewlyUnlockedBadges { get; init; }
    /// <summary>20..110 dB 分贝轨迹（最多 90 点，战报卡直接绘制折线）。</summary>
    public byte[] Sparkline { get; init; } = Array.Empty<byte>();
    /// <summary>本节黄线阈值（dB），供曲线绘制参考线。</summary>
    public int YellowDb { get; init; }
    /// <summary>本节红线阈值（dB），供曲线绘制参考线。</summary>
    public int RedDb { get; init; }
    /// <summary>-1 表示无破境；否则为新境界索引（0..8）。</summary>
    public int BreakthroughRealm { get; init; } = -1;

    /// <summary>按样式/阶数/能量/触红次数计算 S/A/B/C/D 评级。</summary>
    internal static string ComputeGrade(NoiseEffectStyle style, int stageCount, float energy, int redAlerts)
    {
        if (NoiseCultivation.IsPerfectStage(style, stageCount)) return redAlerts <= 0 ? "S" : "A";
        int maxStage = style == NoiseEffectStyle.ThreeFlowers ? 3
            : style == NoiseEffectStyle.FiveElements ? 5 : 0;
        bool oneBelow = maxStage > 0 && Math.Clamp(stageCount, 0, maxStage) == maxStage - 1;
        float e = Math.Clamp(energy, 0f, 1f);
        if (oneBelow || e >= 0.60f) return "B";
        if (e >= 0.30f) return "C";
        return "D";
    }
}

/// <summary>低配自动省电降帧纯策略（零 Win32/D2D 依赖，100% 后台全自动，无需老师手动开关）。</summary>
internal static class NoisePowerPolicy
{
    internal const double SmoothThrottleMs = 65.0;
    internal const double Auto4kWallpaperThrottleMs = 125.0;
    internal const double EcoBadgeThrottleMs = 160.0;
    internal const double EcoWallpaperThrottleMs = 200.0;
    internal const double EcoActiveAnimThrottleMs = 33.0;

    /// <summary>低内存（DocMemory.Low）或帧高压（FramePressureValve）时自动启用省电档。</summary>
    internal static bool IsEcoActive(bool lowMem, bool highPressure) => lowMem || highPressure;

    /// <summary>屏幕总像素 ≥ 750 万视为 4K 级（3840×2160 = 829 万）。</summary>
    internal static bool IsHighRes4k(int screenW, int screenH)
        => (long)Math.Max(0, screenW) * Math.Max(0, screenH) >= 7_500_000L;

    /// <summary>
    /// 自动解析当前应使用的帧节流间隔（毫秒）：
    /// 活跃动画（红光/下课/校准/阶跃脉冲）在低配省电态封顶 30 FPS（33ms），正常机 0ms 满帧；
    /// 壁纸态在省电时 200ms（~5 FPS）、正常 4K 屏自动 125ms（~8 FPS）、其余 65ms（~15 FPS）；
    /// 仅徽章态在省电时 160ms（~6 FPS）、正常机 65ms（~15 FPS）。
    /// </summary>
    internal static double ResolveThrottleMs(bool wallpaperVisible, bool activeAnim,
        bool lowMem, bool highPressure, int screenW, int screenH)
    {
        bool eco = IsEcoActive(lowMem, highPressure);
        if (activeAnim) return eco ? EcoActiveAnimThrottleMs : 0.0;
        if (wallpaperVisible)
        {
            if (eco) return EcoWallpaperThrottleMs;
            return IsHighRes4k(screenW, screenH) ? Auto4kWallpaperThrottleMs : SmoothThrottleMs;
        }
        return eco ? EcoBadgeThrottleMs : SmoothThrottleMs;
    }

    /// <summary>省电态下超 1080p 的壁纸缓存按半分辨率生成（3840×2160 → 1920×1080，显存省 75%）。</summary>
    internal static (int CacheW, int CacheH) WallpaperCacheSize(int width, int height, bool eco)
    {
        int w = Math.Max(16, width), h = Math.Max(16, height);
        if (eco && (w > 1920 || h > 1080))
            return (Math.Max(16, (w + 1) / 2), Math.Max(16, (h + 1) / 2));
        return (w, h);
    }

    /// <summary>正计时格式化（向下取整，从 00:00 起步；超过 1 小时显示 H:MM:SS）。</summary>
    internal static string FormatElapsed(float seconds)
    {
        int total = Math.Max(0, (int)MathF.Floor(float.IsNaN(seconds) || seconds < 0f ? 0f : seconds));
        int h = total / 3600, m = (total % 3600) / 60, s = total % 60;
        return h > 0
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", h, m, s)
            : string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", m, s);
    }
}
