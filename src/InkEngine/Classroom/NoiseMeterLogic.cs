// [职责] 课堂实时分贝仪纯逻辑状态机（V5）：三区滞回、5s 漏桶蓄能、一键校准、宽容改错分级能量、晚自习作息循环、末段冲刺、战报采样与结算文案
// [测试] --unittest NoiseMeter
using System;
using System.Collections.Generic;
using System.Globalization;
namespace InkEngine;
internal enum NoiseZone { Quiet = 0, Caution = 1, Alert = 2 }
internal enum NoisePreset { SelfStudy = 0, Exam = 1, Discussion = 2, Custom = 3 }
internal enum NoiseEffectStyle { None = 0, ThreeFlowers = 1, FiveElements = 2 }
internal enum NoiseDrainLevel { Mild = 0, Standard = 1, Strict = 2 }
internal enum NoiseScheduleMode { ManualCycle = 0, DailySchedule = 1 }
internal enum NoiseSessionPhase { Studying = 0, Break = 1 }
internal enum NoiseWallpaperTheme { MathCosmos = 0, PoetryInk = 1, XianxiaScroll = 2, MinimalAurora = 3 }
/// <summary>分贝仪阈值、校准、时长、课间作息与外观偏好（零 Win32/UI 依赖）。</summary>
internal sealed class NoiseMeterConfig
{
    public const int DefaultYellowDb = 45;
    public const int DefaultRedDb = 55;
    public const int DefaultHoldSec = 5;
    public const int DefaultTargetMinutes = 45;
    public const int MinTargetMinutes = 1;
    public const int MaxTargetMinutes = 240;
    public const int DefaultBreakMinutes = 10;
    public const int DefaultScheduleStartMinute = 19 * 60;
    public const int DefaultSchedulePeriodCount = 3;
    public const float BaseDbfsToDbOffset = 90f;
    public static readonly int[] QuickMinutes = { 40, 45, 60, 120 };
    public int YellowDb { get; private set; } = DefaultYellowDb;
    public int RedDb { get; private set; } = DefaultRedDb;
    public int HoldSeconds { get; private set; } = DefaultHoldSec;
    public float CalibrationOffsetDb { get; private set; }
    public float UserScale { get; private set; } = 1.0f;
    public bool SoundAlertOn { get; set; }
    public bool FinaleSoundOn { get; set; } = true;
    public bool ScreenFlashOn { get; set; } = true;
    public NoiseEffectStyle EffectStyle { get; set; } = NoiseEffectStyle.None;
    public NoiseEffectStyle XianxiaStyle { get; private set; } = NoiseEffectStyle.ThreeFlowers;
    public bool IsMinimalMode => EffectStyle == NoiseEffectStyle.None;
    public int TargetMinutes { get; private set; } = DefaultTargetMinutes;
    public NoiseDrainLevel DrainLevel { get; set; } = NoiseDrainLevel.Standard;
    public NoisePreset Preset { get; private set; } = NoisePreset.SelfStudy;
    public string DeviceId { get; set; } = "";
    public int BreakMinutes { get; private set; } = DefaultBreakMinutes;
    public NoiseScheduleMode ScheduleMode { get; set; } = NoiseScheduleMode.ManualCycle;
    public int ScheduleStartMinuteOfDay { get; private set; } = DefaultScheduleStartMinute;
    public int SchedulePeriodCount { get; private set; } = DefaultSchedulePeriodCount;
    public int TitleStyle => IsMinimalMode ? 0 : 1;
    public bool AutoLectureOn { get; set; } = true;
    public bool WallpaperOn { get; set; }
    public NoiseWallpaperTheme WallpaperTheme { get; set; } = NoiseWallpaperTheme.MathCosmos;
    public bool FinalSprintOn { get; set; } = true;
    public void SetMinimalMode()
    {
        if (EffectStyle != NoiseEffectStyle.None) XianxiaStyle = EffectStyle;
        EffectStyle = NoiseEffectStyle.None;
    }
    public void SetXianxiaMode()
    {
        if (XianxiaStyle == NoiseEffectStyle.None) XianxiaStyle = NoiseEffectStyle.ThreeFlowers;
        EffectStyle = XianxiaStyle;
    }
    public void SetXianxiaStyle(NoiseEffectStyle style)
    {
        if (style == NoiseEffectStyle.None) style = NoiseEffectStyle.ThreeFlowers;
        XianxiaStyle = style;
        EffectStyle = style;
    }
    public void SetSavedXianxiaStyle(NoiseEffectStyle style)
    {
        if (style != NoiseEffectStyle.None) XianxiaStyle = style;
    }
    public static string TitleName(int style) => style == 1 ? "自习修仙" : "极简分贝";
    public void ApplyPreset(NoisePreset p)
    {
        if (p == NoisePreset.SelfStudy) { YellowDb = 45; RedDb = 55; HoldSeconds = 5; }
        else if (p == NoisePreset.Exam) { YellowDb = 40; RedDb = 48; HoldSeconds = 3; }
        else if (p == NoisePreset.Discussion) { YellowDb = 55; RedDb = 68; HoldSeconds = 8; }
        Preset = p;
    }
    public void SetYellowDb(int v)
    {
        int y = Math.Clamp(v, 25, 80);
        if (RedDb < y + 5) RedDb = Math.Min(95, y + 5);
        YellowDb = y;
        Preset = NoisePreset.Custom;
    }
    public void SetRedDb(int v)
    {
        int r = Math.Clamp(v, 35, 95);
        int minRed = YellowDb + 5;
        if (r < minRed) r = minRed;
        RedDb = r;
        Preset = NoisePreset.Custom;
    }
    /// <summary>精简版联动：只调警戒红线，黄线自动跟随红线 -10 dB。</summary>
    public void SetRedDbLinked(int v)
    {
        int r = Math.Clamp(v, 35, 95);
        RedDb = r;
        YellowDb = Math.Clamp(r - 10, 25, 80);
        Preset = NoisePreset.Custom;
    }
    public void SetHoldSeconds(int v)
    {
        HoldSeconds = Math.Clamp(v, 1, 15);
        Preset = NoisePreset.Custom;
    }
    public void SetTargetMinutes(int v) => TargetMinutes = Math.Clamp(v, MinTargetMinutes, MaxTargetMinutes);
    public void SetBreakMinutes(int v) => BreakMinutes = Math.Clamp(v, 0, 30);
    public void SetScheduleStartMinute(int v) => ScheduleStartMinuteOfDay = Math.Clamp(v, 0, 1435);
    public void SetSchedulePeriodCount(int v) => SchedulePeriodCount = Math.Clamp(v, 1, 6);
    public void SetCalibrationOffset(float v)
    {
        if (float.IsNaN(v)) v = 0f;
        CalibrationOffsetDb = Math.Clamp(v, -20f, 25f);
    }
    public void SetUserScale(float v)
    {
        if (float.IsNaN(v)) v = 1.0f;
        UserScale = Math.Clamp(v, 0.75f, 2.20f);
    }
    public void ResetDefaults()
    {
        bool keepMinimal = IsMinimalMode;
        YellowDb = DefaultYellowDb; RedDb = DefaultRedDb; HoldSeconds = DefaultHoldSec;
        CalibrationOffsetDb = 0f; UserScale = 1.0f; SoundAlertOn = false; FinaleSoundOn = true; ScreenFlashOn = true;
        XianxiaStyle = NoiseEffectStyle.ThreeFlowers;
        EffectStyle = keepMinimal ? NoiseEffectStyle.None : NoiseEffectStyle.ThreeFlowers;
        TargetMinutes = DefaultTargetMinutes;
        DrainLevel = NoiseDrainLevel.Standard; Preset = NoisePreset.SelfStudy; DeviceId = "";
        BreakMinutes = DefaultBreakMinutes; ScheduleMode = NoiseScheduleMode.ManualCycle;
        ScheduleStartMinuteOfDay = DefaultScheduleStartMinute; SchedulePeriodCount = DefaultSchedulePeriodCount;
        AutoLectureOn = true; WallpaperOn = false; WallpaperTheme = NoiseWallpaperTheme.MathCosmos; FinalSprintOn = true;
        // 顶层工作模式（极简分贝 / 自习修仙）保留用户当前选择，不因恢复阈值默认而切走。
    }
    public float DrainMultiplier()
    {
        if (DrainLevel == NoiseDrainLevel.Mild) return 1.5f;
        if (DrainLevel == NoiseDrainLevel.Strict) return 5.0f;
        return 3.0f;
    }
}
/// <summary>课堂实时分贝仪纯逻辑核心：每次 Step 推进声学、分区滞回、能量、课间休息与结算。</summary>
internal sealed class NoiseMeterLogic
{
    private const float ThreeFlowerFinaleSec = 7.5f;
    private static readonly float[] ThreeThresholds = { 0.30f, 0.60f, 0.90f };
    private static readonly float[] FiveThresholds = { 0.20f, 0.38f, 0.56f, 0.74f, 0.92f };
    private bool _hasSmoothedSample;
    private bool _hasLastNow;
    private double _lastNowMs;
    private float _alertHoldSec, _quietRecoverSec;
    private double _lastSoundAlertMs = double.NegativeInfinity;
    private float _calibElapsed;
    private double _calibSum;
    private int _calibCount;
    private float _stagePulseRemain;
    private int _lastStageCount;
    private bool _dailySlotInitialized;
    private int _dailySlotPeriod;
    private bool _dailyPeriodSettled;
    private readonly NoiseSparklineRecorder _sparkline = new();
    private int _periodExceedCount;
    private bool _hadEnergyDrop;
    private bool _lectureGuardCounted;
    private float? _lastPeriodQuietPercent;
    public NoiseCultivationStore Cultivation { get; } = new();
    public NoiseMeterConfig Config { get; } = new();
    public bool FinalSprintActive { get; private set; }
    public bool FinalSprintFailed { get; private set; }
    public NoisePeriodReport LastPeriodReport { get; private set; }
    public bool ReportCardVisible { get; private set; }
    public void DismissReportCard() => ReportCardVisible = false;
    internal void SetMockReportForTest(NoisePeriodReport report, bool visible = true) { LastPeriodReport = report; ReportCardVisible = visible; }
    public NoiseZone Zone { get; private set; } = NoiseZone.Quiet;
    public float SmoothedDb { get; private set; } = 20f;
    public int DisplayDb => Math.Clamp((int)MathF.Round(SmoothedDb), 20, 110);
    public float NormalizedLevel => Math.Clamp((SmoothedDb - 20f) / 90f, 0f, 1f);
    public float ExceedAccumSec { get; private set; }
    public float ExceedProgress => Config.HoldSeconds <= 0 ? 0f : Math.Clamp(ExceedAccumSec / Config.HoldSeconds, 0f, 1f);
    public bool InAlert { get; private set; }
    public float AlertAnim { get; private set; }
    public int ExceedCount { get; private set; }
    public bool Paused { get; private set; }
    public bool Calibrating { get; private set; }
    public float CalibrateProgress { get; private set; }
    public float BreathPhase { get; private set; }
    public NoiseSessionPhase Phase { get; private set; } = NoiseSessionPhase.Studying;
    public int CurrentPeriodIndex { get; private set; } = 1;
    public bool InDailyScheduleWindow { get; private set; }
    public float BreakElapsedSec { get; private set; }
    public float BreakTargetSec => Config.BreakMinutes * 60f;
    public float SessionElapsedSec { get; private set; }
    public float MinimalElapsedSec { get; private set; }
    public void ResetMinimalTimer() => MinimalElapsedSec = 0f;
    public float SessionTargetSec => Config.TargetMinutes * 60f;
    public float TimeProgress => SessionTargetSec <= 0f ? 0f : Math.Clamp(SessionElapsedSec / SessionTargetSec, 0f, 1f);
    public float RemainingSeconds => MathF.Max(0f, SessionTargetSec - SessionElapsedSec);
    public float ActiveRemainingSeconds
        => Phase == NoiseSessionPhase.Break ? MathF.Max(0f, BreakTargetSec - BreakElapsedSec) : RemainingSeconds;
    public float Energy { get; private set; }
    public float CumulativeRedAlertSec { get; private set; }
    public bool EnergyDraining { get; private set; }
    public bool EnergyRepairing { get; private set; }
    public float StagePulseAnim { get; private set; }
    public bool SessionCompleted { get; private set; }
    public bool FinaleActive { get; private set; }
    public int FinaleSeq { get; private set; }
    public float FinaleTimeSec { get; private set; }
    public float FinaleDurationSec => ThreeFlowerFinaleSec;
    public int FinaleStageCount { get; private set; }
    public bool FinaleIsPreview { get; private set; }
    public int LastBreakthroughRealm { get; private set; } = -1;
    public NoiseEffectStyle PreviewStyleOverride { get; private set; } = NoiseEffectStyle.None;
    public bool ManualLectureOn { get; private set; }
    public float AutoLectureRemainSec { get; private set; }
    public bool LectureActive => ManualLectureOn || AutoLectureRemainSec > 0.01f;
    private bool IsLectureProtected => LectureActive && !Paused && Phase == NoiseSessionPhase.Studying;
    public void ToggleManualLecture() => ManualLectureOn = !ManualLectureOn;
    public void SetManualLecture(bool on) => ManualLectureOn = on;
    public void NotifyTeacherActivity() { if (Config.AutoLectureOn) AutoLectureRemainSec = 20f; }
    public NoiseEffectStyle ActiveFinaleStyle
        => FinaleIsPreview && PreviewStyleOverride != NoiseEffectStyle.None
            ? PreviewStyleOverride : Config.EffectStyle;
    public int CurrentStageCount
    {
        get
        {
            float e = Energy;
            if (Config.EffectStyle == NoiseEffectStyle.ThreeFlowers)
                return e >= 0.90f ? 3 : e >= 0.60f ? 2 : e >= 0.30f ? 1 : 0;
            if (Config.EffectStyle == NoiseEffectStyle.FiveElements)
                return e >= 0.92f ? 5 : e >= 0.74f ? 4 : e >= 0.56f ? 3 : e >= 0.38f ? 2 : e >= 0.20f ? 1 : 0;
            return 0;
        }
    }
    /// <summary>第 slotIndex 朵花 / 颗灵珠的当前充能比 0..1（分段平滑渐进）。</summary>
    public float SlotFill(int slotIndex)
    {
        float e = Math.Clamp(Energy, 0f, 1f);
        if (Config.EffectStyle == NoiseEffectStyle.ThreeFlowers)
        {
            if (slotIndex < 0 || slotIndex >= ThreeThresholds.Length) return 0f;
            float lo = slotIndex == 0 ? 0f : ThreeThresholds[slotIndex - 1];
            return Math.Clamp((e - lo) / (ThreeThresholds[slotIndex] - lo), 0f, 1f);
        }
        if (Config.EffectStyle == NoiseEffectStyle.FiveElements)
        {
            if (slotIndex < 0 || slotIndex >= FiveThresholds.Length) return 0f;
            float lo = slotIndex == 0 ? 0f : FiveThresholds[slotIndex - 1];
            return Math.Clamp((e - lo) / (FiveThresholds[slotIndex] - lo), 0f, 1f);
        }
        return 0f;
    }
    public static string FinaleTitle(NoiseEffectStyle style, int stageCount)
    {
        if (style == NoiseEffectStyle.ThreeFlowers)
            return Math.Clamp(stageCount, 0, 3) switch { 3 => "三花聚顶", 2 => "两花聚顶", 1 => "一花初开", _ => "未能聚顶" };
        if (style == NoiseEffectStyle.FiveElements)
            return Math.Clamp(stageCount, 0, 5) switch
            {
                5 => "五气朝元", 4 => "四气初聚", 3 => "三气凝聚", 2 => "二气微明", 1 => "一气初生", _ => "五气未聚",
            };
        return "";
    }
    public static string FinaleSubtitle(NoiseEffectStyle style, int stageCount)
    {
        if (style == NoiseEffectStyle.ThreeFlowers)
            return Math.Clamp(stageCount, 0, 3) switch { 3 => "静修圆满", 2 => "差一步圆满", 1 => "仍需静心", _ => "灵气涣散" };
        if (style == NoiseEffectStyle.FiveElements)
            return Math.Clamp(stageCount, 0, 5) switch
            {
                5 => "功德圆满", 4 => "只差一气", 3 => "尚欠火候", 2 => "仍需静心", 1 => "灵气不足", _ => "静修未成",
            };
        return "";
    }
    public static string FormatMinuteOfDay(int minuteOfDay)
    {
        int m = ((minuteOfDay % 1440) + 1440) % 1440;
        return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", m / 60, m % 60);
    }
    public string FormatSchedulePreview()
    {
        int n = Math.Clamp(Config.SchedulePeriodCount, 1, 6);
        int study = Config.TargetMinutes, cycle = study + Config.BreakMinutes;
        int start = Config.ScheduleStartMinuteOfDay;
        string Slot(int k)
        {
            int p = start + k * cycle;
            return FormatMinuteOfDay(p) + "-" + FormatMinuteOfDay(p + study);
        }
        if (n <= 3)
        {
            var all = new List<string>(n);
            for (int k = 0; k < n; k++) all.Add(Slot(k));
            return string.Join(" · ", all);
        }
        return Slot(0) + " · " + Slot(1) + " · … · " + Slot(n - 1);
    }
    public bool TryEvaluateDailySlot(double secOfDay, out NoiseSessionPhase phase, out int periodIdx,
        out float slotElapsed, out float slotDuration)
    {
        phase = NoiseSessionPhase.Studying; periodIdx = 1; slotElapsed = 0f; slotDuration = 0f;
        double study = SessionTargetSec, brk = Config.BreakMinutes * 60.0;
        if (study <= 0.0) return false;
        double cycle = study + brk;
        int n = Math.Clamp(Config.SchedulePeriodCount, 1, 6);
        double start = Config.ScheduleStartMinuteOfDay * 60.0;
        double rel = (secOfDay - start) % 86400.0;
        if (rel < 0.0) rel += 86400.0;
        double total = (n - 1) * cycle + study;
        if (rel >= total - 1e-6) return false;
        int k = Math.Clamp((int)Math.Floor(rel / cycle), 0, n - 1);
        double within = rel - k * cycle;
        periodIdx = k + 1;
        if (within < study - 1e-6)
        {
            phase = NoiseSessionPhase.Studying;
            slotElapsed = (float)Math.Clamp(within, 0.0, study);
            slotDuration = (float)study;
            return true;
        }
        if (k >= n - 1) return false;
        phase = NoiseSessionPhase.Break;
        slotElapsed = (float)Math.Clamp(within - study, 0.0, brk);
        slotDuration = (float)brk;
        return true;
    }
    public bool Step(double nowMs, float rawDbfs, bool hasSample, out bool triggerSoundAlert)
        => Step(nowMs, rawDbfs, hasSample, out triggerSoundAlert, null);
    public bool Step(double nowMs, float rawDbfs, bool hasSample, out bool triggerSoundAlert, double? localSecondsOfDay = null)
    {
        triggerSoundAlert = false;
        float dt = ComputeDt(nowMs);
        if (Paused)
        {
            if (FinaleActive && FinaleIsPreview) AdvanceFinale(dt);
            return false;
        }
        BreathPhase += dt;
        AutoLectureRemainSec = MathF.Max(0f, AutoLectureRemainSec - dt);
        UpdateAcoustic(dt, rawDbfs, hasSample);
        UpdateCalibration(rawDbfs, hasSample, dt);
        bool sound = false;
        bool wasFinaleActive = FinaleActive;
        if (Config.EffectStyle == NoiseEffectStyle.None)
        {
            InDailyScheduleWindow = false; FinalSprintActive = false; MinimalElapsedSec += dt;
            if (IsLectureProtected) SuppressAlert();
            else UpdateAlertAndZone(dt, nowMs, ref sound);
        }
        else if (Config.ScheduleMode == NoiseScheduleMode.DailySchedule && localSecondsOfDay.HasValue)
            UpdateDailySchedule(dt, nowMs, localSecondsOfDay.Value, ref sound);
        else
        {
            InDailyScheduleWindow = false;
            if (Phase == NoiseSessionPhase.Break) UpdateBreakPhase(dt);
            else UpdateStudying(dt, nowMs, ref sound);
        }
        UpdateAlertAnim(dt);
        UpdateStagePulse(dt);
        if (wasFinaleActive) AdvanceFinale(dt);
        triggerSoundAlert = sound;
        return sound;
    }
    private float ComputeDt(double nowMs)
    {
        if (double.IsNaN(nowMs) || double.IsInfinity(nowMs)) { _hasLastNow = false; return 0f; }
        float dt = 0f;
        if (!_hasLastNow) _hasLastNow = true;
        else
        {
            double diff = (nowMs - _lastNowMs) / 1000.0;
            if (diff > 0) dt = (float)Math.Min(diff, 0.25);
        }
        _lastNowMs = nowMs;
        return dt;
    }
    private void UpdateAcoustic(float dt, float rawDbfs, bool hasSample)
    {
        if (!hasSample || float.IsNaN(rawDbfs) || float.IsInfinity(rawDbfs)) return;
        float targetDb = Math.Clamp(rawDbfs + NoiseMeterConfig.BaseDbfsToDbOffset + Config.CalibrationOffsetDb, 20f, 110f);
        if (!_hasSmoothedSample) { _hasSmoothedSample = true; SmoothedDb = targetDb; return; }
        if (dt <= 0f) return;
        float tau = targetDb > SmoothedDb ? 0.18f : 0.45f;
        float k = 1f - MathF.Exp(-dt / tau);
        SmoothedDb = Math.Clamp(SmoothedDb + (targetDb - SmoothedDb) * k, 20f, 110f);
    }
    private void UpdateCalibration(float rawDbfs, bool hasSample, float dt)
    {
        if (!Calibrating) return;
        _calibElapsed += dt;
        if (hasSample && !float.IsNaN(rawDbfs) && !float.IsInfinity(rawDbfs))
        {
            _calibSum += rawDbfs;
            _calibCount++;
        }
        CalibrateProgress = Math.Clamp(_calibElapsed / 1.5f, 0f, 1f);
        if (_calibElapsed < 1.5f - 1e-4f) return;
        float avg = _calibCount > 0 ? (float)(_calibSum / _calibCount) : (float.IsNaN(rawDbfs) ? -90f : rawDbfs);
        Config.SetCalibrationOffset(35f - (avg + NoiseMeterConfig.BaseDbfsToDbOffset));
        Calibrating = false;
        CalibrateProgress = 1f;
    }
    private void UpdateAlertAndZone(float dt, double nowMs, ref bool triggerSoundAlert)
    {
        if (!InAlert)
        {
            float hold = Config.HoldSeconds;
            if (SmoothedDb > Config.RedDb) ExceedAccumSec = MathF.Min(hold, ExceedAccumSec + dt);
            else ExceedAccumSec = MathF.Max(0f, ExceedAccumSec - 2f * dt);
            if (ExceedAccumSec >= hold - 1e-4f) EnterAlert(nowMs, ref triggerSoundAlert);
        }
        else
        {
            _alertHoldSec += dt;
            if (SmoothedDb < Config.RedDb - 3f) _quietRecoverSec += dt;
            else _quietRecoverSec = 0f;
            if (_alertHoldSec >= 1.5f - 1e-4f && _quietRecoverSec >= 1.5f - 1e-4f)
            {
                InAlert = false;
                ExceedAccumSec = 0f;
                _alertHoldSec = 0f;
                _quietRecoverSec = 0f;
            }
        }
        if (InAlert) Zone = NoiseZone.Alert;
        else if (SmoothedDb >= Config.YellowDb || ExceedAccumSec > 0.01f) Zone = NoiseZone.Caution;
        else if (SmoothedDb < Config.YellowDb - 1.5f && ExceedAccumSec <= 0.01f) Zone = NoiseZone.Quiet;
    }
    private void EnterAlert(double nowMs, ref bool triggerSoundAlert)
    {
        InAlert = true;
        ExceedAccumSec = Config.HoldSeconds;
        _alertHoldSec = 0f;
        _quietRecoverSec = 0f;
        ExceedCount++;
        _periodExceedCount++;
        if (IsInFinalSprintWindow()) FinalSprintFailed = true;
        if (Config.SoundAlertOn && (double.IsNegativeInfinity(_lastSoundAlertMs) || nowMs - _lastSoundAlertMs >= 15000.0))
        {
            triggerSoundAlert = true;
            _lastSoundAlertMs = nowMs;
        }
    }
    private void UpdateAlertAnim(float dt)
    {
        float target = InAlert ? 1f : 0f;
        float step = dt / 0.22f;
        if (AlertAnim < target) AlertAnim = MathF.Min(target, AlertAnim + step);
        else if (AlertAnim > target) AlertAnim = MathF.Max(target, AlertAnim - step);
    }
    private void UpdateStudying(float dt, double nowMs, ref bool sound)
    {
        if (IsLectureProtected) SuppressAlert();
        else UpdateAlertAndZone(dt, nowMs, ref sound);
        TrackStudyTick(dt);
        UpdateEnergy(dt);
        RefreshFinalSprintActive();
    }
    private void TrackStudyTick(float dt)
    {
        if (Config.EffectStyle == NoiseEffectStyle.None || Phase != NoiseSessionPhase.Studying || SessionCompleted || _dailyPeriodSettled)
        {
            FinalSprintActive = false;
            return;
        }
        _sparkline.Sample(SessionElapsedSec, SessionTargetSec, SmoothedDb, Zone == NoiseZone.Quiet || LectureActive, dt);
        if (!_lectureGuardCounted && LectureActive)
        {
            _lectureGuardCounted = true;
            Cultivation.RecordLectureUse(DateTime.Now);
        }
    }
    private void RefreshFinalSprintActive()
    {
        FinalSprintActive = Config.FinalSprintOn && Config.EffectStyle != NoiseEffectStyle.None && Phase == NoiseSessionPhase.Studying
            && !SessionCompleted && !_dailyPeriodSettled && SessionTargetSec > 0f && SessionElapsedSec >= FinalSprintStartSec();
        if (FinalSprintActive && (InAlert || Zone == NoiseZone.Alert)) FinalSprintFailed = true;
    }
    private float FinalSprintStartSec()
        => SessionTargetSec < 1800f ? SessionTargetSec * 0.8f : MathF.Max(0f, SessionTargetSec - 600f);
    private bool IsInFinalSprintWindow()
        => Config.FinalSprintOn && Config.EffectStyle != NoiseEffectStyle.None && Phase == NoiseSessionPhase.Studying
            && !SessionCompleted && SessionElapsedSec >= FinalSprintStartSec();
    private void UpdateEnergy(float dt)
    {
        EnergyDraining = false;
        EnergyRepairing = false;
        if (Config.EffectStyle == NoiseEffectStyle.None || SessionCompleted) return;
        float targetSec = SessionTargetSec;
        SessionElapsedSec = MathF.Min(targetSec, SessionElapsedSec + dt);
        float timeProg = targetSec > 0f ? SessionElapsedSec / targetSec : 1f;
        ApplyEnergyDynamics(dt, targetSec, timeProg);
        if (SessionElapsedSec >= targetSec - 1e-4f)
        {
            SessionElapsedSec = targetSec;
            TriggerFinaleCore();
            if (Config.BreakMinutes > 0)
            {
                Phase = NoiseSessionPhase.Break;
                BreakElapsedSec = 0f;
                SessionCompleted = false;
            }
            else SessionCompleted = true;
        }
    }
    private void ApplyEnergyDynamics(float dt, float targetSec, float timeProg)
    {
        if (Zone == NoiseZone.Quiet)
        {
            if (Energy < timeProg)
            {
                Energy = MathF.Min(timeProg, Energy + 1.25f * dt / targetSec);
                EnergyRepairing = true;
            }
            else Energy = MathF.Min(timeProg, Energy + dt / targetSec);
        }
        else if (Zone == NoiseZone.Alert)
        {
            CumulativeRedAlertSec += dt;
            float mult = CumulativeRedAlertSec <= 20f ? 0.5f : Config.DrainMultiplier();
            float before = Energy;
            Energy = MathF.Max(0f, Energy - mult * dt / targetSec);
            if (Energy < before - 1e-9f) _hadEnergyDrop = true;
            EnergyDraining = true;
        }
    }
    private void UpdateBreakPhase(float dt)
    {
        SuppressAlert();
        BreakElapsedSec += dt;
        if (BreakElapsedSec >= BreakTargetSec - 1e-4f)
        {
            BreakElapsedSec = BreakTargetSec;
            Phase = NoiseSessionPhase.Studying;
            CurrentPeriodIndex++;
            BreakElapsedSec = 0f;
            ResetStudyProgress(0f);
        }
    }
    private void SuppressAlert()
    {
        InAlert = false;
        ExceedAccumSec = 0f;
        Zone = NoiseZone.Quiet;
        EnergyDraining = false;
        EnergyRepairing = false;
        _alertHoldSec = 0f;
        _quietRecoverSec = 0f;
    }
    private void UpdateDailySchedule(float dt, double nowMs, double secOfDay, ref bool sound)
    {
        if (!TryEvaluateDailySlot(secOfDay, out var slotPhase, out int periodIdx, out float slotElapsed, out _))
        {
            bool wasIn = InDailyScheduleWindow;
            InDailyScheduleWindow = false;
            if (wasIn)
            {
                if (Phase == NoiseSessionPhase.Studying && !_dailyPeriodSettled) TriggerDailyFinale();
                ResetStudyProgress(0f, clearReport: false);
                Phase = NoiseSessionPhase.Studying;
            }
            UpdateStudying(dt, nowMs, ref sound);
            return;
        }
        InDailyScheduleWindow = true;
        if (slotPhase == NoiseSessionPhase.Studying)
        {
            bool same = _dailySlotInitialized && _dailySlotPeriod == periodIdx && Phase == NoiseSessionPhase.Studying;
            if (!same)
            {
                if (_dailySlotInitialized && Phase == NoiseSessionPhase.Studying && !_dailyPeriodSettled)
                    TriggerDailyFinale();
                InitializeDailyPeriod(periodIdx, slotElapsed);
            }
            if (_dailyPeriodSettled)
            {
                SuppressAlert();
                FinalSprintActive = false;
            }
            else
            {
                if (IsLectureProtected) SuppressAlert();
                else UpdateAlertAndZone(dt, nowMs, ref sound);
                UpdateDailyStudyEnergy(dt);
                RefreshFinalSprintActive();
            }
            return;
        }
        bool justEnded = _dailySlotInitialized && _dailySlotPeriod == periodIdx
            && Phase == NoiseSessionPhase.Studying && !_dailyPeriodSettled;
        if (justEnded) TriggerDailyFinale();
        Phase = NoiseSessionPhase.Break;
        CurrentPeriodIndex = periodIdx;
        BreakElapsedSec = slotElapsed;
        _dailySlotInitialized = true;
        _dailySlotPeriod = periodIdx;
        SuppressAlert();
    }
    private void InitializeDailyPeriod(int periodIdx, float slotElapsed)
    {
        ResetStudyProgress(slotElapsed);
        Phase = NoiseSessionPhase.Studying;
        CurrentPeriodIndex = periodIdx;
        _dailySlotInitialized = true;
        _dailySlotPeriod = periodIdx;
        _dailyPeriodSettled = false;
        if (SessionElapsedSec > 0.001f && SessionTargetSec > 0f)
            Energy = Math.Clamp(SessionElapsedSec / SessionTargetSec, 0f, 1f);
    }
    private void UpdateDailyStudyEnergy(float dt)
    {
        EnergyDraining = false;
        EnergyRepairing = false;
        float targetSec = SessionTargetSec;
        TrackStudyTick(dt);
        SessionElapsedSec = MathF.Min(targetSec, SessionElapsedSec + dt);
        float timeProg = targetSec > 0f ? SessionElapsedSec / targetSec : 1f;
        ApplyEnergyDynamics(dt, targetSec, timeProg);
        if (SessionElapsedSec >= targetSec - 1e-4f)
        {
            SessionElapsedSec = targetSec;
            if (!_dailyPeriodSettled) TriggerDailyFinale();
        }
    }
    private void TriggerDailyFinale()
    {
        if (_dailyPeriodSettled) return;
        _dailyPeriodSettled = true;
        SessionElapsedSec = SessionTargetSec;
        TriggerFinaleCore();
    }
    private void TriggerFinaleCore()
    {
        FinaleStageCount = CurrentStageCount;
        FinaleIsPreview = false;
        FinaleActive = true;
        FinaleSeq++;
        FinaleTimeSec = 0f;
        bool sprintBonus = Config.FinalSprintOn && !FinalSprintFailed && SessionElapsedSec >= SessionTargetSec * 0.8f;
        bool broke = Cultivation.RecordSessionCompletion(Config.EffectStyle, FinaleStageCount, DateTime.Now,
            _periodExceedCount, _hadEnergyDrop, sprintBonus,
            out int newRealm, out int earned, out int newBadges, out float boost);
        LastBreakthroughRealm = broke ? newRealm : -1;
        float quietPercent = _sparkline.QuietRatio * 100f;
        float? delta = _lastPeriodQuietPercent.HasValue ? quietPercent - _lastPeriodQuietPercent.Value : (float?)null;
        _lastPeriodQuietPercent = quietPercent;
        LastPeriodReport = new NoisePeriodReport
        {
            Style = Config.EffectStyle, StageCount = FinaleStageCount,
            Grade = NoisePeriodReport.ComputeGrade(Config.EffectStyle, FinaleStageCount, Energy, _periodExceedCount),
            QuietPercent = quietPercent, DeltaQuietPercent = delta, RedAlertCount = _periodExceedCount,
            EarnedPoints = earned, ExamBoostMultiplier = boost, SprintBonusEarned = sprintBonus,
            CurrentStreak = Cultivation.Current.CurrentStreak, NewlyUnlockedBadges = newBadges,
            Sparkline = _sparkline.SnapshotBytes(), YellowDb = Config.YellowDb, RedDb = Config.RedDb,
            BreakthroughRealm = LastBreakthroughRealm,
        };
        ReportCardVisible = true;
        FinalSprintActive = false;
    }
    private void ResetStudyProgress(float elapsedSec, bool clearReport = true)
    {
        SessionElapsedSec = Math.Clamp(elapsedSec, 0f, SessionTargetSec);
        Energy = 0f;
        CumulativeRedAlertSec = 0f;
        EnergyDraining = false;
        EnergyRepairing = false;
        SessionCompleted = false;
        InAlert = false;
        ExceedAccumSec = 0f;
        Zone = NoiseZone.Quiet;
        _alertHoldSec = 0f;
        _quietRecoverSec = 0f;
        _stagePulseRemain = 0f;
        StagePulseAnim = 0f;
        _lastStageCount = 0;
        _dailySlotInitialized = false;
        _dailySlotPeriod = 0;
        _dailyPeriodSettled = false;
        LastBreakthroughRealm = -1;
        _sparkline.Reset();
        _periodExceedCount = 0;
        _hadEnergyDrop = false;
        _lectureGuardCounted = false;
        FinalSprintActive = false;
        FinalSprintFailed = false;
        if (clearReport) ReportCardVisible = false;
    }
    private void UpdateStagePulse(float dt)
    {
        int stage = CurrentStageCount;
        if (stage > _lastStageCount) _stagePulseRemain = 1.2f;
        _lastStageCount = stage;
        if (_stagePulseRemain > 0f) _stagePulseRemain = MathF.Max(0f, _stagePulseRemain - dt);
        StagePulseAnim = Math.Clamp(_stagePulseRemain / 1.2f, 0f, 1f);
    }
    private void AdvanceFinale(float dt)
    {
        if (!FinaleActive) return;
        FinaleTimeSec += dt;
        if (FinaleTimeSec >= FinaleDurationSec - 1e-4f)
        {
            FinaleTimeSec = FinaleDurationSec;
            FinaleActive = false;
            LastBreakthroughRealm = -1;
        }
    }
    public void StartCalibration()
    {
        Calibrating = true;
        CalibrateProgress = 0f;
        _calibElapsed = 0f;
        _calibSum = 0d;
        _calibCount = 0;
    }
    public void TriggerPreviewFinale(int? stageOverride = null, int breakthroughRealm = -1)
    {
        NoiseEffectStyle style = Config.EffectStyle;
        if (style == NoiseEffectStyle.None)
        {
            PreviewStyleOverride = NoiseEffectStyle.ThreeFlowers;
            style = NoiseEffectStyle.ThreeFlowers;
        }
        else PreviewStyleOverride = NoiseEffectStyle.None;
        int maxStage = style == NoiseEffectStyle.ThreeFlowers ? 3
            : style == NoiseEffectStyle.FiveElements ? 5 : 0;
        int stage = stageOverride.HasValue ? Math.Clamp(stageOverride.Value, 0, maxStage) : maxStage;
        FinaleStageCount = stage;
        FinaleIsPreview = true;
        FinaleActive = true;
        FinaleSeq++;
        FinaleTimeSec = 0f;
        LastBreakthroughRealm = breakthroughRealm;
    }
    public void StopFinale()
    {
        FinaleActive = false;
        FinaleIsPreview = false;
        FinaleTimeSec = 0f;
        LastBreakthroughRealm = -1;
        PreviewStyleOverride = NoiseEffectStyle.None;
    }
    public void ResetEnergySession()
    {
        FinaleActive = false;
        FinaleIsPreview = false;
        FinaleTimeSec = 0f;
        FinaleStageCount = 0;
        LastBreakthroughRealm = -1;
        PreviewStyleOverride = NoiseEffectStyle.None;
        Phase = NoiseSessionPhase.Studying;
        BreakElapsedSec = 0f;
        ResetStudyProgress(0f);
    }
    public void ResetExceedCount() => ExceedCount = 0;
    public void ResetAllToDefaults()
    {
        Config.ResetDefaults();
        Zone = NoiseZone.Quiet;
        SmoothedDb = 20f;
        _hasSmoothedSample = false;
        ExceedAccumSec = 0f;
        InAlert = false;
        AlertAnim = 0f;
        ExceedCount = 0;
        Paused = false;
        Calibrating = false;
        CalibrateProgress = 0f;
        BreathPhase = 0f;
        _alertHoldSec = 0f;
        _quietRecoverSec = 0f;
        _lastSoundAlertMs = double.NegativeInfinity;
        _hasLastNow = false;
        _lastNowMs = 0d;
        _calibElapsed = 0f;
        _calibSum = 0d;
        _calibCount = 0;
        AutoLectureRemainSec = 0f;
        ManualLectureOn = false;
        ResetEnergySession();
        MinimalElapsedSec = 0f;
        CurrentPeriodIndex = 1;
        InDailyScheduleWindow = false;
        LastPeriodReport = null;
        _lastPeriodQuietPercent = null;
    }
    public void SetPaused(bool paused) => Paused = paused;
}
