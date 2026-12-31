// [职责] 课堂实时分贝仪 L1 单元测试：高通滤波、阈值滞回、5s 漏桶与 1.5s 恢复、预设/校准、宽容扣能降阶、几何排版命中
// [测试] --unittest NoiseMeter
using System;
using System.Collections.Generic;
using InkEngine;
namespace InkTeach;
internal static class UnitTestsNoiseMeter
{
    private static void Feed(NoiseMeterLogic logic, ref double now, float db, double seconds, double stepMs = 50.0, bool hasSample = true)
    {
        int steps = (int)Math.Round(seconds * 1000.0 / stepMs);
        for (int i = 0; i < steps; i++)
        {
            logic.Step(now, db - 90f, hasSample, out _);
            now += stepMs;
        }
    }
    private static float[] SineWave(int sampleRate, double freq, float amp, int count, double phase = 0d)
    {
        var buf = new float[count];
        for (int i = 0; i < count; i++)
            buf[i] = amp * (float)Math.Sin(2d * Math.PI * freq * i / sampleRate + phase);
        return buf;
    }
    private static NoiseMeterLogic RunGradeSession(NoiseEffectStyle style, float quietSec, float noiseSec)
    {
        var logic = new NoiseMeterLogic();
        logic.Config.EffectStyle = style;
        logic.Config.SetTargetMinutes(1);
        logic.Config.SetBreakMinutes(0);
        double now = 0;
        Feed(logic, ref now, 30f, quietSec);
        Feed(logic, ref now, 78f, noiseSec);
        int guard = 0;
        while (!logic.SessionCompleted && guard++ < 500)
        {
            logic.Step(now, 30f - 90f, true, out _);
            now += 50;
        }
        Check.True(logic.SessionCompleted, $"{style} 会话应按时结算");
        return logic;
    }
    [UnitTest]
    internal static void NoiseMeter_HighPassRms_SilenceVsTone()
    {
        const int sr = 16000, warm = 4000, measure = 8000;
        float zIn = 0f, zOut = 0f;
        float silentDb = NoiseAudioCapture.ComputeHighPassRmsDbfs(new float[measure], sr, ref zIn, ref zOut);
        Check.Near(-90f, silentDb, 0.01f);
        float dcIn = 0f, dcOut = 0f;
        var dcWarm = new float[warm]; Array.Fill(dcWarm, 0.2f);
        NoiseAudioCapture.ComputeHighPassRmsDbfs(dcWarm, sr, ref dcIn, ref dcOut);
        var dcMeasure = new float[measure]; Array.Fill(dcMeasure, 0.2f);
        float dcDb = NoiseAudioCapture.ComputeHighPassRmsDbfs(dcMeasure, sr, ref dcIn, ref dcOut);
        Check.True(dcDb < -60f, $"150Hz 高通应滤掉直流，实测 {dcDb}");
        float hIn = 0f, hOut = 0f;
        NoiseAudioCapture.ComputeHighPassRmsDbfs(SineWave(sr, 30, 0.25f, warm), sr, ref hIn, ref hOut);
        float humDb = NoiseAudioCapture.ComputeHighPassRmsDbfs(
            SineWave(sr, 30, 0.25f, measure, 2d * Math.PI * 30 * warm / sr), sr, ref hIn, ref hOut);
        float tIn = 0f, tOut = 0f;
        NoiseAudioCapture.ComputeHighPassRmsDbfs(SineWave(sr, 800, 0.25f, warm), sr, ref tIn, ref tOut);
        float toneDb = NoiseAudioCapture.ComputeHighPassRmsDbfs(
            SineWave(sr, 800, 0.25f, measure, 2d * Math.PI * 800 * warm / sr), sr, ref tIn, ref tOut);
        Check.True(toneDb > -20f, $"800Hz 人声频段能量应保留，实测 {toneDb}");
        Check.Near(-15.2f, toneDb, 1.0f);
        Check.True(humDb < toneDb - 8f, $"30Hz 嗡嗡声应明显低于 800Hz：hum={humDb}, tone={toneDb}");
    }
    [UnitTest]
    internal static void NoiseMeter_Thresholds_GreenYellowAndHysteresis()
    {
        var logic = new NoiseMeterLogic();
        double now = 0;
        Feed(logic, ref now, 40f, 1.0);
        Check.Equal(NoiseZone.Quiet, logic.Zone);
        Check.Equal(40, logic.DisplayDb);
        Check.Near(0f, logic.ExceedAccumSec, 0.001f);
        Feed(logic, ref now, 46f, 1.0);
        Check.Equal(NoiseZone.Caution, logic.Zone);
        Check.True(!logic.InAlert && logic.ExceedCount == 0, "46dB 不应触发蓄能红灯");
        Feed(logic, ref now, 44f, 2.0);
        Check.Equal(NoiseZone.Caution, logic.Zone); // 44 落在 [43.5,45) 滞回带，保持黄灯
        Check.Near(0f, logic.ExceedAccumSec, 0.01f);
        Feed(logic, ref now, 42f, 2.5);
        Check.Equal(NoiseZone.Quiet, logic.Zone);
        Check.True(logic.DisplayDb <= 43, $"回落应显示约 42dB，实测 {logic.DisplayDb}");
        Check.True(logic.NormalizedLevel >= 0f && logic.NormalizedLevel <= 1f, "归一化能量条越界");
    }
    [UnitTest]
    internal static void NoiseMeter_ShortSpike_PenDrop_NeverTriggersRedAlert()
    {
        var logic = new NoiseMeterLogic();
        logic.Config.SoundAlertOn = true;
        double now = 0;
        Feed(logic, ref now, 30f, 1.0);
        Feed(logic, ref now, 78f, 0.8);
        Check.True(!logic.InAlert && logic.Zone != NoiseZone.Alert, "0.8s 短尖峰（掉笔）绝不能触红");
        Check.True(logic.ExceedProgress < 0.3f, $"0.8s 蓄能进度应 <0.3，实测 {logic.ExceedProgress}");
        Check.Equal(0, logic.ExceedCount);
        bool anyAlert = false;
        for (int i = 0; i < 80; i++)
        {
            bool trig = logic.Step(now, 30f - 90f, true, out bool sound);
            now += 50;
            if (trig || sound || logic.InAlert) anyAlert = true;
        }
        Check.True(!anyAlert, "尖峰回落后 4s 内不得补触红");
        Check.Equal(0, logic.ExceedCount);
        Check.Near(0f, logic.ExceedAccumSec, 0.01f);
        Check.Equal(NoiseZone.Quiet, logic.Zone);
    }
    [UnitTest]
    internal static void NoiseMeter_SustainedNoise_WithBreathPause_TriggersRedAndHysteresisRecovers()
    {
        var logic = new NoiseMeterLogic();
        double now = 0;
        Feed(logic, ref now, 78f, 2.0);
        Feed(logic, ref now, 0f, 0.3, hasSample: false); // 换气停顿：无新样本
        Feed(logic, ref now, 78f, 2.8);
        Check.True(logic.InAlert, $"5s 持续超标（含 0.3s 换气停顿）应稳定触红，accum={logic.ExceedAccumSec}");
        Check.Equal(NoiseZone.Alert, logic.Zone);
        Check.Equal(1, logic.ExceedCount);
        Check.Near(1f, logic.ExceedProgress, 0.001f);
        Check.True(logic.ExceedAccumSec >= logic.Config.HoldSeconds - 0.001f, "蓄能应封顶在 HoldSeconds");
        Feed(logic, ref now, 54f, 2.0);
        Check.True(logic.InAlert, "54dB 未低于 Red-3=52，不得闪退红灯");
        Check.Equal(NoiseZone.Alert, logic.Zone);
        Feed(logic, ref now, 50f, 1.2);
        Check.True(logic.InAlert, "低于 52dB 仅 1.2s（<1.5s）仍应保持红灯");
        Feed(logic, ref now, 50f, 1.6);
        Check.True(!logic.InAlert, "低于 52dB 持续 ≥1.5s 应恢复");
        Check.Equal(NoiseZone.Caution, logic.Zone);
        Check.Near(0f, logic.ExceedAccumSec, 0.001f);
        var lowLogic = new NoiseMeterLogic();
        double lowNow = 0;
        Feed(lowLogic, ref lowNow, 30f, 1.0);
        Feed(lowLogic, ref lowNow, 58f, 2.8);
        Feed(lowLogic, ref lowNow, 50f, 0.3);
        Feed(lowLogic, ref lowNow, 60f, 3.0);
        Check.True(lowLogic.InAlert, $"58→50(0.3s)→60 真实换气停顿仍应蓄满 5s 触红，accum={lowLogic.ExceedAccumSec}");
        Check.Equal(1, lowLogic.ExceedCount);
        Check.True(lowLogic.ExceedAccumSec >= lowLogic.Config.HoldSeconds - 0.001f, "真实换气后蓄能应封顶");
    }
    [UnitTest]
    internal static void NoiseMeter_Presets_Invariants_AndResetDefaults()
    {
        var cfg = new NoiseMeterConfig();
        Check.Equal(45, cfg.YellowDb); Check.Equal(55, cfg.RedDb); Check.Equal(5, cfg.HoldSeconds);
        Check.Equal(45, cfg.TargetMinutes); Check.Equal(NoisePreset.SelfStudy, cfg.Preset);
        Check.Equal(0f, cfg.CalibrationOffsetDb); Check.Near(1f, cfg.UserScale); Check.True(!cfg.SoundAlertOn && cfg.ScreenFlashOn);
        Check.True(cfg.EffectStyle == NoiseEffectStyle.None && cfg.IsMinimalMode
            && cfg.XianxiaStyle == NoiseEffectStyle.ThreeFlowers && cfg.TitleStyle == 0, "默认应为极简分贝档位");
        Check.Equal(NoiseDrainLevel.Standard, cfg.DrainLevel);
        Check.True(cfg.AutoLectureOn && !cfg.WallpaperOn && cfg.WallpaperTheme == NoiseWallpaperTheme.MathCosmos,
            "讲题免检/壁纸默认值不符");
        cfg.ApplyPreset(NoisePreset.Exam);
        Check.True(cfg.YellowDb == 40 && cfg.RedDb == 48 && cfg.HoldSeconds == 3 && cfg.Preset == NoisePreset.Exam, "Exam 预设不符");
        cfg.ApplyPreset(NoisePreset.Discussion);
        Check.True(cfg.YellowDb == 55 && cfg.RedDb == 68 && cfg.HoldSeconds == 8 && cfg.Preset == NoisePreset.Discussion, "Discussion 预设不符");
        cfg.ApplyPreset(NoisePreset.SelfStudy);
        Check.True(cfg.YellowDb == 45 && cfg.RedDb == 55 && cfg.HoldSeconds == 5, "SelfStudy 预设不符");
        cfg.SetYellowDb(200);
        Check.Equal(80, cfg.YellowDb); Check.True(cfg.RedDb >= cfg.YellowDb + 5 && cfg.RedDb <= 95, "红阈值未随黄阈值抬升");
        Check.Equal(NoisePreset.Custom, cfg.Preset);
        cfg.SetYellowDb(-100);
        Check.Equal(25, cfg.YellowDb); Check.True(cfg.RedDb >= 30 && cfg.RedDb <= 95);
        cfg.SetRedDb(0);
        Check.Equal(35, cfg.RedDb);
        cfg.SetRedDb(500);
        Check.Equal(95, cfg.RedDb);
        cfg.SetYellowDb(80); cfg.SetRedDb(35);
        Check.True(cfg.RedDb >= 85, $"RedDb 必须 >= YellowDb+5，实测 {cfg.RedDb}");
        cfg.SetHoldSeconds(100); Check.Equal(15, cfg.HoldSeconds);
        cfg.SetHoldSeconds(-1); Check.Equal(1, cfg.HoldSeconds);
        cfg.ApplyPreset(NoisePreset.Discussion);
        cfg.SetHoldSeconds(6);
        Check.Equal(NoisePreset.Custom, cfg.Preset);
        Check.Equal(6, cfg.HoldSeconds);
        cfg.SetTargetMinutes(999); Check.Equal(240, cfg.TargetMinutes);
        cfg.SetTargetMinutes(0); Check.Equal(1, cfg.TargetMinutes);
        cfg.SetCalibrationOffset(99f); Check.Near(25f, cfg.CalibrationOffsetDb);
        cfg.SetCalibrationOffset(-99f); Check.Near(-20f, cfg.CalibrationOffsetDb);
        cfg.SetUserScale(9f); Check.Near(2.20f, cfg.UserScale);
        cfg.SetUserScale(0.1f); Check.Near(0.75f, cfg.UserScale);
        cfg.DrainLevel = NoiseDrainLevel.Mild; Check.Near(1.5f, cfg.DrainMultiplier());
        cfg.DrainLevel = NoiseDrainLevel.Standard; Check.Near(3.0f, cfg.DrainMultiplier());
        cfg.DrainLevel = NoiseDrainLevel.Strict; Check.Near(5.0f, cfg.DrainMultiplier());
        cfg.SoundAlertOn = true; cfg.ScreenFlashOn = false; cfg.DeviceId = "mic-x";
        cfg.SetXianxiaStyle(NoiseEffectStyle.FiveElements); cfg.ApplyPreset(NoisePreset.Exam); cfg.SetTargetMinutes(120);
        cfg.ResetDefaults();
        Check.True(cfg.YellowDb == 45 && cfg.RedDb == 55 && cfg.HoldSeconds == 5 && cfg.TargetMinutes == 45, "ResetDefaults 数值未复位");
        Check.True(!cfg.SoundAlertOn && cfg.ScreenFlashOn && cfg.Preset == NoisePreset.SelfStudy, "ResetDefaults 偏好未复位");
        Check.True(cfg.EffectStyle == NoiseEffectStyle.ThreeFlowers && cfg.DrainLevel == NoiseDrainLevel.Standard && cfg.DeviceId == "", "修仙态 ResetDefaults 应留在修仙并恢复三花");
        Check.True(cfg.AutoLectureOn && !cfg.WallpaperOn && cfg.WallpaperTheme == NoiseWallpaperTheme.MathCosmos, "ResetDefaults 未复位讲题免检/壁纸默认值");
        cfg.SetXianxiaStyle(NoiseEffectStyle.FiveElements); cfg.SetMinimalMode();
        Check.True(cfg.IsMinimalMode && cfg.TitleStyle == 0 && cfg.XianxiaStyle == NoiseEffectStyle.FiveElements, "切极简应记住五气");
        cfg.ResetDefaults(); Check.True(cfg.IsMinimalMode && cfg.TitleStyle == 0, "极简态 ResetDefaults 应留在极简");
        cfg.SetXianxiaStyle(NoiseEffectStyle.FiveElements); cfg.SetMinimalMode(); cfg.SetXianxiaMode();
        Check.True(!cfg.IsMinimalMode && cfg.TitleStyle == 1 && cfg.EffectStyle == NoiseEffectStyle.FiveElements, "切回修仙应恢复五气");
        Check.True(NoiseMeterConfig.TitleName(0) == "极简分贝" && NoiseMeterConfig.TitleName(1) == "自习修仙", "双档标题名不符");
        Check.Near(0f, cfg.CalibrationOffsetDb); Check.Near(1f, cfg.UserScale);
        var logic = new NoiseMeterLogic();
        logic.Config.ApplyPreset(NoisePreset.Exam);
        logic.Config.SetXianxiaStyle(NoiseEffectStyle.FiveElements);
        logic.Config.SetTargetMinutes(10);
        double now = 0;
        Feed(logic, ref now, 80f, 8.0);
        logic.SetPaused(true);
        logic.ResetAllToDefaults();
        Check.Equal(NoiseZone.Quiet, logic.Zone); Check.Equal(0, logic.ExceedCount); Check.True(!logic.Paused);
        Check.Near(0f, logic.Energy); Check.True(!logic.SessionCompleted && !logic.FinaleActive && !logic.Calibrating);
        Check.Equal(45, logic.Config.YellowDb); Check.Equal(NoisePreset.SelfStudy, logic.Config.Preset);
        Check.Equal(NoiseEffectStyle.ThreeFlowers, logic.Config.EffectStyle);
        var preview = new NoiseMeterLogic();
        preview.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers; preview.TriggerPreviewFinale();
        Check.True(preview.FinaleActive && preview.FinaleIsPreview, "预览应启动结算特效");
        Check.Equal(3, preview.FinaleStageCount); Check.Equal(NoiseEffectStyle.ThreeFlowers, preview.ActiveFinaleStyle);
        preview.StopFinale(); preview.Config.EffectStyle = NoiseEffectStyle.FiveElements; preview.TriggerPreviewFinale();
        Check.Equal(5, preview.FinaleStageCount); Check.Equal(NoiseEffectStyle.FiveElements, preview.ActiveFinaleStyle);
        preview.StopFinale(); preview.Config.EffectStyle = NoiseEffectStyle.None; preview.TriggerPreviewFinale();
        Check.True(preview.FinaleActive && preview.FinaleIsPreview, "极简模式预览应展示完整三花");
        Check.Equal(3, preview.FinaleStageCount); Check.Equal(NoiseEffectStyle.ThreeFlowers, preview.ActiveFinaleStyle);
        preview.StopFinale();
        Check.Equal(NoiseEffectStyle.None, preview.ActiveFinaleStyle);
        VerifyScheduleConfigAndPreview();
        VerifyLectureGuardAndWallpaper();
        UnitTestsNoiseCultivation.RunAll();
    }
    [UnitTest]
    internal static void NoiseMeter_OneClickQuietCalibration_AnchorsTo35Db()
    {
        var logic = new NoiseMeterLogic();
        double now = 0;
        Feed(logic, ref now, 30f, 0.5);
        logic.StartCalibration();
        Check.True(logic.Calibrating, "StartCalibration 后应处于校准中");
        Check.Near(0f, logic.CalibrateProgress);
        Feed(logic, ref now, 30f, 0.7);
        Check.True(logic.Calibrating, "0.7s 时校准尚未结束");
        Check.True(logic.CalibrateProgress > 0.35f && logic.CalibrateProgress < 0.6f, $"校准进度异常 {logic.CalibrateProgress}");
        Feed(logic, ref now, 30f, 0.8);
        Check.True(!logic.Calibrating, "累计 1.5s 后校准应结束");
        Check.Near(1f, logic.CalibrateProgress);
        Check.Near(5f, logic.Config.CalibrationOffsetDb, 0.05f); // 35 - (raw -60 + 90)
        Feed(logic, ref now, 30f, 3.0);
        Check.Near(35f, logic.SmoothedDb, 0.4f);
        Check.Equal(35, logic.DisplayDb);
        Check.Equal(NoiseZone.Quiet, logic.Zone);
        logic.Config.SetCalibrationOffset(999f);
        Check.Near(25f, logic.Config.CalibrationOffsetDb);
        logic.Config.SetCalibrationOffset(-999f);
        Check.Near(-20f, logic.Config.CalibrationOffsetDb);
    }
    [UnitTest]
    internal static void NoiseMeter_DurationRange_UpTo240Minutes_AndQuickPresets()
    {
        int[] expected = { 40, 45, 60, 120 };
        Check.Equal(expected.Length, NoiseMeterConfig.QuickMinutes.Length);
        var logic = new NoiseMeterLogic(); logic.Config.SetXianxiaMode();
        for (int i = 0; i < expected.Length; i++)
        {
            Check.Equal(expected[i], NoiseMeterConfig.QuickMinutes[i]);
            logic.Config.SetTargetMinutes(expected[i]);
            Check.Equal(expected[i], logic.Config.TargetMinutes);
            Check.Near(expected[i] * 60f, logic.SessionTargetSec, 0.01f);
        }
        logic.Config.SetTargetMinutes(240);
        Check.Equal(240, logic.Config.TargetMinutes);
        Check.Near(14400f, logic.SessionTargetSec, 0.01f);
        logic.Config.SetTargetMinutes(999); Check.Equal(240, logic.Config.TargetMinutes);
        logic.Config.SetTargetMinutes(0); Check.Equal(1, logic.Config.TargetMinutes);
        Check.Near(60f, logic.SessionTargetSec, 0.01f);
        logic.Config.SetTargetMinutes(240);
        logic.Config.SetBreakMinutes(0);
        double now = 0;
        int guard = 0;
        while (!logic.SessionCompleted && guard++ < 60000)
        {
            logic.Step(now, 30f - 90f, true, out _);
            now += 250;
        }
        Check.True(logic.SessionCompleted, "240 分钟会话应按时完成");
        Check.Near(14400f, logic.SessionElapsedSec, 0.3f);
        Check.Near(1f, logic.TimeProgress, 0.001f);
        Check.True(logic.RemainingSeconds < 0.3f, $"剩余时间应归零，实测 {logic.RemainingSeconds}");
        Check.True(logic.FinaleActive && !logic.FinaleIsPreview, "完成后应自动播放正式结算");
        Check.Equal(3, logic.FinaleStageCount);
        Check.Near(1f, logic.Energy, 0.001f);
        Check.Equal(3, logic.CurrentStageCount);
        VerifyManualCycleBreakCycle();
    }
    [UnitTest]
    internal static void NoiseMeter_ForgivingEnergy_BriefSlipRecoversToFullThreeFlowers()
    {
        var logic = new NoiseMeterLogic(); logic.Config.SetXianxiaMode();
        logic.Config.SetBreakMinutes(0);
        double now = 0;
        bool sawDraining = false, sawRepairing = false;
        void Run(float db, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                logic.Step(now, db - 90f, true, out _);
                now += 250;
                if (logic.EnergyDraining) sawDraining = true;
                if (logic.EnergyRepairing) sawRepairing = true;
            }
        }
        Run(30f, 80);  // 初始安静 20s：攒能量
        Run(78f, 24);  // 第一次偶尔喧哗 6s：进入红灯约 1s
        Run(30f, 120); // 安静 30s：1.25x 回血
        Run(78f, 32);  // 第二次偶尔喧哗 8s：宽容期内
        int guard = 0;
        while (!logic.SessionCompleted && guard++ < 12000) Run(30f, 1);
        Check.True(sawDraining, "应有能量扣减阶段");
        Check.True(sawRepairing, "安静时应有 1.25x 回血追赶阶段");
        Check.True(logic.SessionCompleted, "45 分钟会话应完成");
        Check.True(logic.CumulativeRedAlertSec > 0f && logic.CumulativeRedAlertSec <= 20f,
            $"宽容期内累计红灯应 ≤20s，实测 {logic.CumulativeRedAlertSec}");
        Check.Equal(3, logic.CurrentStageCount);
        Check.Equal(3, logic.FinaleStageCount);
        Check.True(logic.Energy >= 0.90f, $"宽容回血后能量应达满格，实测 {logic.Energy}");
        for (int slot = 0; slot < 3; slot++) Check.Near(1f, logic.SlotFill(slot), 0.001f);
        Check.True(logic.FinaleActive && !logic.FinaleIsPreview, "应自动启动正式结算");
        Check.Equal("三花聚顶", NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.ThreeFlowers, logic.FinaleStageCount));
        Check.Equal("静修圆满", NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.ThreeFlowers, logic.FinaleStageCount));
    }
    [UnitTest]
    internal static void NoiseMeter_ProlongedNoise_DropsGrades_ThreeFlowersAndFiveElements()
    {
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.ThreeFlowers, 3) == "三花聚顶"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.ThreeFlowers, 3) == "静修圆满");
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.ThreeFlowers, 2) == "两花聚顶"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.ThreeFlowers, 2) == "差一步圆满");
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.ThreeFlowers, 1) == "一花初开"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.ThreeFlowers, 1) == "仍需静心");
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.ThreeFlowers, 0) == "未能聚顶"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.ThreeFlowers, 0) == "灵气涣散");
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.FiveElements, 5) == "五气朝元"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.FiveElements, 5) == "功德圆满");
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.FiveElements, 4) == "四气初聚"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.FiveElements, 4) == "只差一气");
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.FiveElements, 3) == "三气凝聚"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.FiveElements, 3) == "尚欠火候");
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.FiveElements, 2) == "二气微明"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.FiveElements, 2) == "仍需静心");
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.FiveElements, 1) == "一气初生"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.FiveElements, 1) == "灵气不足");
        Check.True(NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.FiveElements, 0) == "五气未聚"
            && NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.FiveElements, 0) == "静修未成");
        Check.Equal("", NoiseMeterLogic.FinaleTitle(NoiseEffectStyle.None, 3));
        Check.Equal("", NoiseMeterLogic.FinaleSubtitle(NoiseEffectStyle.None, 3));
        VerifyGrade(RunGradeSession(NoiseEffectStyle.ThreeFlowers, 50f, 10f), 2, "两花聚顶", "差一步圆满");
        VerifyGrade(RunGradeSession(NoiseEffectStyle.ThreeFlowers, 36f, 24f), 1, "一花初开", "仍需静心");
        VerifyGrade(RunGradeSession(NoiseEffectStyle.ThreeFlowers, 30f, 30f), 0, "未能聚顶", "灵气涣散");
        VerifyGrade(RunGradeSession(NoiseEffectStyle.FiveElements, 56f, 4f), 5, "五气朝元", "功德圆满");
        VerifyGrade(RunGradeSession(NoiseEffectStyle.FiveElements, 50f, 10f), 4, "四气初聚", "只差一气");
        VerifyGrade(RunGradeSession(NoiseEffectStyle.FiveElements, 45f, 15f), 3, "三气凝聚", "尚欠火候");
        VerifyGrade(RunGradeSession(NoiseEffectStyle.FiveElements, 36f, 24f), 2, "二气微明", "仍需静心");
        VerifyGrade(RunGradeSession(NoiseEffectStyle.FiveElements, 34f, 26f), 1, "一气初生", "灵气不足");
        VerifyGrade(RunGradeSession(NoiseEffectStyle.FiveElements, 30f, 30f), 0, "五气未聚", "静修未成");
    }
    private static void VerifyGrade(NoiseMeterLogic logic, int expectedStage, string title, string subtitle)
    {
        Check.True(logic.SessionCompleted && logic.FinaleActive && !logic.FinaleIsPreview, "正式会话应完成并结算");
        Check.Equal(expectedStage, logic.CurrentStageCount);
        Check.Equal(expectedStage, logic.FinaleStageCount);
        Check.Equal(title, NoiseMeterLogic.FinaleTitle(logic.Config.EffectStyle, logic.FinaleStageCount));
        Check.Equal(subtitle, NoiseMeterLogic.FinaleSubtitle(logic.Config.EffectStyle, logic.FinaleStageCount));
        float energy = logic.Energy;
        Check.True(energy >= 0f && energy <= 1f, $"能量越界 {energy}");
    }
    [UnitTest]
    internal static void NoiseMeter_Layout_CornerAnchoredExpansion_AndPopoverNonOverlapping()
    {
        var screen = new RectF { MinX = 0, MinY = 0, MaxX = 1920, MaxY = 1080 };
        float[] scales = { 0.8f, 1.0f, 1.3f };
        foreach (float u in scales)
        {
            foreach (float userScale in scales)
            {
                VerifyCornerExpansion(screen, u, userScale, false);
                VerifyCornerExpansion(screen, u, userScale, true);
            }
        }
        foreach (float u in new[] { 1f, 1.3f })
        { Check.Near(2f, NoiseMeterLayout.ComputeResizeScale(1f, 156f * u, 78f * u, u), 0.001f); Check.Near(1.5f, NoiseMeterLayout.ComputeResizeScale(1f, 78f * u, 0f, u), 0.001f); Check.Near(1.5f, NoiseMeterLayout.ComputeResizeScale(1f, 0f, 39f * u, u), 0.001f); Check.Near(0.75f, NoiseMeterLayout.ComputeResizeScale(1f, -39f * u, -19.5f * u, u), 0.001f); float prev = 1f; for (int i = 1; i <= 5; i++) { float s1 = NoiseMeterLayout.ComputeResizeScale(1f, i * 15.6f * u, 0f, u), s2 = NoiseMeterLayout.ComputeResizeScale(1f, 0f, i * 7.8f * u, u); Check.True(s1 > prev && s2 > prev && MathF.Abs(s1 - s2) < 0.001f, $"缩放单调 1:1 失败 i={i}: s1={s1} s2={s2}"); prev = s1; } }
        foreach (float u in scales)
        {
            RectF badge = NoiseMeterLayout.BadgeRect(screen, u, float.NaN, float.NaN, 1.0f, 0f, true);
            RectF grip = NoiseMeterLayout.ResizeGripRect(badge, u);
            Check.Near(28f * u, grip.MaxX - grip.MinX, 0.01f);
            Check.Near(28f * u, grip.MaxY - grip.MinY, 0.01f);
            Check.Equal(NoiseHitZone.BadgeBody, NoiseMeterLayout.HitTestBadge(badge, u, badge.MinX + 4f, badge.MinY + 4f));
            Check.Equal(NoiseHitZone.ResizeGrip, NoiseMeterLayout.HitTestBadge(badge, u, (grip.MinX + grip.MaxX) * 0.5f, (grip.MinY + grip.MaxY) * 0.5f));
            Check.Equal(NoiseHitZone.None, NoiseMeterLayout.HitTestBadge(badge, u, badge.MaxX + 4f, badge.MaxY + 4f));
            foreach (float userScale in new[] { 0.75f, 1.0f, 2.2f })
            { RectF badgeFs = NoiseMeterLayout.BadgeRect(screen, u, float.NaN, float.NaN, userScale, 0f, true), fs = NoiseMeterLayout.FullscreenButtonRect(badgeFs, u), gripFs = NoiseMeterLayout.ResizeGripRect(badgeFs, u);
              Check.True(!fs.IsEmpty && fs.MinX >= badgeFs.MinX - 0.01f && fs.MaxX <= badgeFs.MaxX + 0.01f && fs.MinY >= badgeFs.MinY - 0.01f && fs.MaxY <= badgeFs.MaxY + 0.01f && !Overlaps(fs, gripFs), $"全屏按钮在徽章内且与缩放手柄零重叠 (u={u}, scale={userScale})"); Check.Equal(NoiseHitZone.FullscreenBtn, NoiseMeterLayout.HitTestBadge(badgeFs, u, (fs.MinX + fs.MaxX) * 0.5f, (fs.MinY + fs.MaxY) * 0.5f)); }
            foreach (NoisePopoverTab tab in new[] { NoisePopoverTab.Monitor, NoisePopoverTab.Effects })
                foreach (NoiseScheduleMode sched in new[] { NoiseScheduleMode.ManualCycle, NoiseScheduleMode.DailySchedule })
                    foreach (bool showSys in new[] { false, true })
                        VerifyPopover(screen, badge, u, tab, sched, showSys, expectAbove: false);
            float bw = badge.MaxX - badge.MinX, bh = badge.MaxY - badge.MinY;
            RectF bottomBadge = NoiseMeterLayout.BadgeRect(screen, u, 20f * u, screen.MaxY - 20f * u - bh, 1f, 0f, true);
            foreach (NoisePopoverTab tab in new[] { NoisePopoverTab.Monitor, NoisePopoverTab.Effects })
                foreach (NoiseScheduleMode sched in new[] { NoiseScheduleMode.ManualCycle, NoiseScheduleMode.DailySchedule })
                    foreach (bool showSys in new[] { false, true })
                        VerifyPopover(screen, bottomBadge, u, tab, sched, showSys, expectAbove: true);
        }
        VerifyUniformBadgesAndTabs();
        VerifyDailySchedule();
    }
    private static void VerifyCornerExpansion(RectF screen, float u, float userScale, bool energyBar)
    {
        RectF topRight = NoiseMeterLayout.BadgeRect(screen, u, float.NaN, float.NaN, userScale, 0f, energyBar);
        Check.Near(screen.MaxX - 20f * u, topRight.MaxX, 0.05f);
        Check.Near(screen.MinY + 20f * u, topRight.MinY, 0.05f);
        RectF topAlert = NoiseMeterLayout.BadgeRect(screen, u, float.NaN, float.NaN, userScale, 1f, energyBar);
        CheckInScreen(topAlert, screen, 8f * u, "默认右上放大");
        Check.True(topAlert.MaxX - topAlert.MinX > topRight.MaxX - topRight.MinX + 0.01f, "警戒动画应放大徽章");
        Check.Near(topRight.MaxX, topAlert.MaxX, 0.05f);
        Check.Near(topRight.MinY, topAlert.MinY, 0.05f);
        float bw = topRight.MaxX - topRight.MinX, bh = topRight.MaxY - topRight.MinY;
        float wm = 20f * u;
        (float X, float Y)[] corners =
        {
            (wm, wm),
            (screen.MaxX - wm - bw, wm),
            (wm, screen.MaxY - wm - bh),
            (screen.MaxX - wm - bw, screen.MaxY - wm - bh),
        };
        float scx = (screen.MinX + screen.MaxX) * 0.5f, scy = (screen.MinY + screen.MaxY) * 0.5f;
        foreach (var (ax, ay) in corners)
        {
            RectF baseRect = NoiseMeterLayout.BadgeRect(screen, u, ax, ay, userScale, 0f, energyBar);
            RectF grown = NoiseMeterLayout.BadgeRect(screen, u, ax, ay, userScale, 1f, energyBar);
            CheckInScreen(baseRect, screen, 8f * u, "四角基础框");
            CheckInScreen(grown, screen, 8f * u, "四角警戒放大");
            bool anchorRight = (baseRect.MinX + baseRect.MaxX) * 0.5f >= scx;
            bool anchorBottom = (baseRect.MinY + baseRect.MaxY) * 0.5f >= scy;
            if (anchorRight) Check.Near(baseRect.MaxX, grown.MaxX, 0.05f);
            else Check.Near(baseRect.MinX, grown.MinX, 0.05f);
            if (anchorBottom) Check.Near(baseRect.MaxY, grown.MaxY, 0.05f);
            else Check.Near(baseRect.MinY, grown.MinY, 0.05f);
        }
    }
    private static void CheckInScreen(RectF r, RectF screen, float margin, string tag)
    {
        Check.True(r.MinX >= screen.MinX + margin - 0.02f && r.MaxX <= screen.MaxX - margin + 0.02f
            && r.MinY >= screen.MinY + margin - 0.02f && r.MaxY <= screen.MaxY - margin + 0.02f,
            $"{tag} 裁切出屏: ({r.MinX:F1},{r.MinY:F1})-({r.MaxX:F1},{r.MaxY:F1})");
    }
    private static void VerifyPopover(RectF screen, RectF badge, float u, NoisePopoverTab tab,
        NoiseScheduleMode schedMode, bool showSys, bool expectAbove)
    {
        RectF pop = NoiseMeterLayout.PopoverRect(screen, badge, u, tab, showSys);
        Check.Near(352f * u, pop.MaxX - pop.MinX, 0.05f);
        Check.True(pop.MaxY - pop.MinY > 100f * u && pop.MaxY - pop.MinY <= 492f * u + 0.01f,
            $"弹层高应 ≤492u，实测 {pop.MaxY - pop.MinY}");
        CheckInScreen(pop, screen, 8f * u, "弹层");
        if (expectAbove)
        {
            Check.True(pop.MaxY <= badge.MinY + 0.01f, "下方不够应翻到徽章上方");
        }
        else
        {
            Check.True(pop.MinY >= badge.MaxY - 0.01f, "顶部徽章弹层应贴在下方");
        }
        var rects = NoiseMeterLayout.BuildPopover(screen, badge, u, tab, schedMode, showSys);
        Check.Near(pop.MinX, rects.Popover.MinX, 0.01f);
        Check.Near(pop.MinY, rects.Popover.MinY, 0.01f);
        Check.Near(pop.MaxX, rects.Popover.MaxX, 0.01f);
        Check.Near(pop.MaxY, rects.Popover.MaxY, 0.01f);
        var active = new List<(NoiseHitZone Zone, RectF Rect)>();
        foreach (NoiseHitZone z in NoiseMeterLayout.ZonesFor(tab))
        {
            RectF r = rects.RectFor(z);
            if (r.IsEmpty) continue;
            active.Add((z, r));
            float h = r.MaxY - r.MinY;
            Check.True(h >= 28f * u - 0.01f, $"{z} 触控高度不足: {h}");
            bool primary = z == NoiseHitZone.CalibrateBtn || z == NoiseHitZone.PreviewFinale || z == NoiseHitZone.OpenSystemMic;
            if (primary) Check.True(h >= 32f * u - 0.01f, $"{z} 主操作高度应 ≥32u: {h}");
            Check.True(r.MinX >= pop.MinX - 0.01f && r.MaxX <= pop.MaxX + 0.01f
                && r.MinY >= pop.MinY - 0.01f && r.MaxY <= pop.MaxY + 0.01f, $"{z} 超出弹层");
            Check.Equal(z, NoiseMeterLayout.HitTestPopover(rects, (r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f));
        }
        for (int i = 0; i < active.Count; i++)
            for (int j = i + 1; j < active.Count; j++)
                Check.True(!Overlaps(active[i].Rect, active[j].Rect), $"控件重叠: {active[i].Zone} vs {active[j].Zone}");
        Check.Equal(NoiseHitZone.PopoverBody,
            NoiseMeterLayout.HitTestPopover(rects, (pop.MinX + pop.MaxX) * 0.5f, pop.MaxY - 4f * u));
        Check.Equal(NoiseHitZone.None,
            NoiseMeterLayout.HitTestPopover(rects, pop.MinX - 2f * u, pop.MinY - 2f * u));
        RectF m0 = rects.RectFor(NoiseHitZone.ModeMinimal), m1 = rects.RectFor(NoiseHitZone.ModeXianxia);
        Check.True(!m0.IsEmpty && !m1.IsEmpty && m1.MaxX <= rects.PopLecture.MinX - 8f * u + 0.05f, "顶栏双档开关应位于左侧且与讲题键留 8u 间距");
        Check.True(!rects.PopLecture.IsEmpty && MathF.Abs((rects.PopLecture.MaxX - rects.PopLecture.MinX) - 50f * u) < 0.05f
            && rects.PopLecture.MaxX <= rects.PopPause.MinX - 5f * u + 0.05f, "顶栏讲题键 50u 且在暂停键左侧留 5u");
        Check.True(!rects.PopExit.IsEmpty && MathF.Abs((rects.PopExit.MaxX - rects.PopExit.MinX) - 92f * u) < 0.05f
            && !Overlaps(rects.FooterText, rects.PopExit), "底栏退出悬浮窗键 92u 且与状态文不重叠");
        if (tab == NoisePopoverTab.Monitor)
        {
            Check.True(!rects.RectFor(NoiseHitZone.ToggleScreenFlash).IsEmpty && !rects.RectFor(NoiseHitZone.ToggleAutoLecture).IsEmpty
                && !rects.RectFor(NoiseHitZone.ToggleSound).IsEmpty, "页签 1 三开关应齐显");
            float w0 = rects.RectFor(NoiseHitZone.ToggleScreenFlash).MaxX - rects.RectFor(NoiseHitZone.ToggleScreenFlash).MinX;
            float w1 = rects.RectFor(NoiseHitZone.ToggleAutoLecture).MaxX - rects.RectFor(NoiseHitZone.ToggleAutoLecture).MinX;
            Check.True(MathF.Abs(w0 - w1) < 0.05f, $"页签 1 三开关应三等分: {w0} vs {w1}");
        }
        else
        {
            RectF wp = rects.RectFor(NoiseHitZone.ToggleWallpaper), th = rects.RectFor(NoiseHitZone.WallpaperThemeCycle);
            Check.True(wp.IsEmpty && !th.IsEmpty && MathF.Abs(th.MinX - (rects.Card2.MinX + 8f * u)) < 0.05f && MathF.Abs(th.MaxX - (rects.Card2.MaxX - 8f * u)) < 0.05f && MathF.Abs((th.MaxY - th.MinY) - 32f * u) < 0.05f, "页签 2 壁纸主题整行按钮（无独立开关）");
        }
        NoiseHitZone inactive = tab == NoisePopoverTab.Monitor ? NoiseHitZone.EffectThreeFlowers : NoiseHitZone.CalibrateBtn;
        Check.True(rects.RectFor(inactive).IsEmpty, "非当前页签控件矩形应为空");
        var minRects = NoiseMeterLayout.BuildPopover(screen, badge, u, NoisePopoverTab.Monitor, schedMode, showSys, minimalMode: true);
        Check.True(minRects.TabMonitor.IsEmpty && minRects.RectFor(NoiseHitZone.TabEffects).IsEmpty && minRects.RectFor(NoiseHitZone.TabRealm).IsEmpty && minRects.ToggleWallpaper.IsEmpty && minRects.WallpaperThemeCycle.IsEmpty && minRects.Card2.IsEmpty && minRects.RectFor(NoiseHitZone.ToggleWallpaper).IsEmpty && minRects.RectFor(NoiseHitZone.WallpaperThemeCycle).IsEmpty && (showSys || MathF.Abs((minRects.Popover.MaxY - minRects.Popover.MinY) - 402f * u) < 1f),
            "极简模式隐藏三页签且无单独壁纸卡片/开关（高 402u）");
        if (tab == NoisePopoverTab.Effects)
        {
            NoiseHitZone modeInactive = schedMode == NoiseScheduleMode.DailySchedule
                ? NoiseHitZone.DurPreset0 : NoiseHitZone.StartTimeMinus;
            Check.True(rects.RectFor(modeInactive).IsEmpty, $"{schedMode} 下非当前控件应为空");
            Check.True(!rects.RectFor(NoiseHitZone.BreakMinus).IsEmpty && !rects.RectFor(NoiseHitZone.DurMinus).IsEmpty,
                "上课/课间步进两组控件应常显");
            Check.True(rects.RectFor(NoiseHitZone.DurPreset0).IsEmpty == (schedMode == NoiseScheduleMode.DailySchedule),
                "时长快选仅在立即计时模式下显示");
        }
    }
    private static bool SameRect(in RectF a, in RectF b)
        => a.MinX == b.MinX && a.MinY == b.MinY && a.MaxX == b.MaxX && a.MaxY == b.MaxY;
    private static void VerifyScheduleConfigAndPreview()
    {
        var def = new NoiseMeterConfig();
        Check.True(def.BreakMinutes == 10 && def.ScheduleMode == NoiseScheduleMode.ManualCycle && def.ScheduleStartMinuteOfDay == 1140 && def.SchedulePeriodCount == 3, "新增作息默认值不符");
        var logicT = new NoiseMeterLogic(); logicT.Step(0, -60f, true, out _); logicT.Step(5000, -60f, true, out _);
        Check.Near(0.25f, logicT.MinimalElapsedSec, 0.01f); // single-step dt clamp = 0.25s
        logicT.SetPaused(true); logicT.Step(5200, -60f, true, out _); Check.Near(0.25f, logicT.MinimalElapsedSec, 0.01f);
        logicT.ResetMinimalTimer(); Check.Near(0f, logicT.MinimalElapsedSec, 0.001f);
        Check.Equal("00:00", NoisePowerPolicy.FormatElapsed(0f)); Check.Equal("00:59", NoisePowerPolicy.FormatElapsed(59.9f)); Check.Equal("1:02:03", NoisePowerPolicy.FormatElapsed(3723f));
        def.SetBreakMinutes(-5); Check.Equal(0, def.BreakMinutes);
        def.SetBreakMinutes(99); Check.Equal(30, def.BreakMinutes);
        def.SetScheduleStartMinute(-10); Check.Equal(0, def.ScheduleStartMinuteOfDay);
        def.SetScheduleStartMinute(5000); Check.Equal(1435, def.ScheduleStartMinuteOfDay);
        def.SetSchedulePeriodCount(0); Check.Equal(1, def.SchedulePeriodCount);
        def.SetSchedulePeriodCount(99); Check.Equal(6, def.SchedulePeriodCount);
        var cfg = new NoiseMeterConfig();
        cfg.SetYellowDb(40); cfg.SetRedDb(60); Check.True(cfg.YellowDb == 40 && cfg.RedDb == 60, "黄/红独立调节");
        cfg.SetRedDbLinked(60);
        Check.True(cfg.RedDb == 60 && cfg.YellowDb == 50 && cfg.Preset == NoisePreset.Custom, "SetRedDbLinked 60 联动不符");
        cfg.SetRedDbLinked(999); Check.True(cfg.RedDb == 95 && cfg.YellowDb == 80, "SetRedDbLinked 上限不符");
        cfg.SetRedDbLinked(0); Check.True(cfg.RedDb == 35 && cfg.YellowDb == 25, "SetRedDbLinked 下限不符");
        cfg.SetRedDbLinked(42); Check.True(cfg.RedDb == 42 && cfg.YellowDb == 32, $"SetRedDbLinked 42 联动不符: {cfg.RedDb}/{cfg.YellowDb}");
        Check.Equal("00:00", NoiseMeterLogic.FormatMinuteOfDay(0));
        Check.Equal("19:00", NoiseMeterLogic.FormatMinuteOfDay(1140));
        Check.Equal("00:00", NoiseMeterLogic.FormatMinuteOfDay(1440));
        Check.Equal("01:00", NoiseMeterLogic.FormatMinuteOfDay(1500));
        Check.Equal("23:00", NoiseMeterLogic.FormatMinuteOfDay(-60));
        var logic = new NoiseMeterLogic();
        var c = logic.Config;
        c.SetTargetMinutes(40); c.SetBreakMinutes(10); c.SetScheduleStartMinute(19 * 60); c.SetSchedulePeriodCount(3);
        Check.Equal("19:00-19:40 · 19:50-20:30 · 20:40-21:20", logic.FormatSchedulePreview());
        c.SetSchedulePeriodCount(5);
        Check.Equal("19:00-19:40 · 19:50-20:30 · … · 22:20-23:00", logic.FormatSchedulePreview());
        c.SetScheduleStartMinute(23 * 60 + 40); c.SetSchedulePeriodCount(2);
        Check.Equal("23:40-00:20 · 00:30-01:10", logic.FormatSchedulePreview());
        c.SetBreakMinutes(25); c.ScheduleMode = NoiseScheduleMode.DailySchedule;
        c.SetScheduleStartMinute(20 * 60); c.SetSchedulePeriodCount(5); c.DrainLevel = NoiseDrainLevel.Mild;
        c.ResetDefaults();
        Check.True(c.BreakMinutes == 10 && c.ScheduleMode == NoiseScheduleMode.ManualCycle
            && c.ScheduleStartMinuteOfDay == 1140 && c.SchedulePeriodCount == 3
            && c.DrainLevel == NoiseDrainLevel.Standard, "ResetDefaults 未复位作息/扣能默认值");
    }
    private static void VerifyUniformBadgesAndTabs()
    {
        var screen = new RectF { MinX = 0, MinY = 0, MaxX = 1920, MaxY = 1080 };
        var styles = new[] { NoiseEffectStyle.None, NoiseEffectStyle.ThreeFlowers, NoiseEffectStyle.FiveElements };
        for (int uIdx = 0; uIdx < 3; uIdx++)
        {
            float u = uIdx == 0 ? 0.8f : uIdx == 1 ? 1.0f : 1.3f;
            RectF reference = default;
            for (int i = 0; i < styles.Length; i++)
            {
                bool hasBar = styles[i] != NoiseEffectStyle.None;
                RectF badge = NoiseMeterLayout.BadgeRect(screen, u, float.NaN, float.NaN, 1.3f, 0.4f, hasBar);
                if (i == 0) reference = badge;
                else Check.True(SameRect(reference, badge), $"样式 {styles[i]} 徽章与极简尺寸不一致（发生跳动）");
                if (uIdx == 1)
                {
                    RectF baseBadge = NoiseMeterLayout.BadgeRect(screen, u, float.NaN, float.NaN, 1f, 0f, hasBar);
                    Check.Near(156f, baseBadge.MaxX - baseBadge.MinX, 0.01f);
                    Check.Near(78f, baseBadge.MaxY - baseBadge.MinY, 0.01f);
                }
            }
            foreach (var tab in new[] { NoisePopoverTab.Monitor, NoisePopoverTab.Effects })
            {
                var sched = tab == NoisePopoverTab.Effects ? NoiseScheduleMode.DailySchedule : NoiseScheduleMode.ManualCycle;
                RectF popRef = NoiseMeterLayout.PopoverRect(screen, reference, u, tab, false);
                RectF buildRef = NoiseMeterLayout.BuildPopover(screen, reference, u, tab, sched, false).Popover;
                Check.True(SameRect(popRef, buildRef), "PopoverRect 与 BuildPopover 外框不一致");
                if (tab == NoisePopoverTab.Effects)
                {
                    foreach (var schedOther in new[] { NoiseScheduleMode.ManualCycle, NoiseScheduleMode.DailySchedule })
                    {
                        RectF other = NoiseMeterLayout.BuildPopover(screen, reference, u, tab, schedOther, false).Popover;
                        Check.True(SameRect(popRef, other), "切换计时方式弹层高度/位置跳动");
                    }
                }
            }
        }
        RectF baseRect = NoiseMeterLayout.BadgeRect(screen, 1f, float.NaN, float.NaN, 1f, 0f, true);
        RectF noneRect = NoiseMeterLayout.BadgeRect(screen, 1f, float.NaN, float.NaN, 1f, 0f, false);
        Check.True(SameRect(baseRect, noneRect), "hasEnergyBar 开关不应改变徽章尺寸位置");
        RectF popManual = NoiseMeterLayout.BuildPopover(screen, baseRect, 1f, NoisePopoverTab.Effects, NoiseScheduleMode.ManualCycle, false).Popover;
        RectF popDaily = NoiseMeterLayout.BuildPopover(screen, baseRect, 1f, NoisePopoverTab.Effects, NoiseScheduleMode.DailySchedule, false).Popover;
        Check.True(SameRect(popManual, popDaily), "弹层页签2在两种计时模式下高度位置应一致");
    }
    private static void VerifyManualCycleBreakCycle()
    {
        var logic = new NoiseMeterLogic();
        logic.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers;
        logic.Config.SetTargetMinutes(40);
        logic.Config.SetBreakMinutes(10);
        double now = 0;
        Feed(logic, ref now, 30f, 2400.25, 250.0);
        Check.True(logic.Phase == NoiseSessionPhase.Break, $"40 分上课结束应进课间，实测 {logic.Phase}");
        Check.True(logic.FinaleActive && !logic.FinaleIsPreview && logic.FinaleStageCount == 3,
            $"下课应播放三花结算，active={logic.FinaleActive} stage={logic.FinaleStageCount}");
        Check.True(!logic.SessionCompleted && logic.CurrentPeriodIndex == 1, "课间阶段不应标记整场完成且仍为第 1 节");
        Check.Near(600f, logic.ActiveRemainingSeconds, 0.5f);
        float settledEnergy = logic.Energy, settledCumulative = logic.CumulativeRedAlertSec;
        Feed(logic, ref now, 80f, 60.0, 250.0);
        Check.True(!logic.InAlert && logic.Zone == NoiseZone.Quiet && !logic.EnergyDraining && logic.ExceedAccumSec <= 0.001f,
            $"课间 80dB 不得触红/蓄能/扣能: alert={logic.InAlert} zone={logic.Zone} drain={logic.EnergyDraining} accum={logic.ExceedAccumSec}");
        Check.Near(settledEnergy, logic.Energy, 0.0005f);
        Check.Near(settledCumulative, logic.CumulativeRedAlertSec, 0.0005f);
        Check.Near(540f, logic.ActiveRemainingSeconds, 0.5f);
        Feed(logic, ref now, 30f, 540.0, 250.0);
        Check.True(logic.Phase == NoiseSessionPhase.Studying && logic.CurrentPeriodIndex == 2,
            $"10 分课间结束应自动进第 2 节: phase={logic.Phase} period={logic.CurrentPeriodIndex}");
        Check.True(!logic.SessionCompleted && logic.Energy <= 0.001f && logic.SessionElapsedSec <= 0.5f,
            $"第 2 节应重置能量/计时: energy={logic.Energy} elapsed={logic.SessionElapsedSec}");
        Feed(logic, ref now, 30f, 10.0, 250.0);
        Check.True(logic.Energy > 0.001f, "第 2 节安静时应开始重新累计能量");
    }
    private static void FeedDaily(NoiseMeterLogic logic, ref double now, ref double localSec, float db, double seconds, double stepMs = 250.0)
    {
        int steps = (int)Math.Round(seconds * 1000.0 / stepMs);
        for (int i = 0; i < steps; i++)
        {
            logic.Step(now, db - 90f, true, out _, localSec);
            now += stepMs;
            localSec += stepMs / 1000.0;
        }
    }
    private static void VerifyDailySchedule()
    {
        var probe = new NoiseMeterLogic();
        probe.Config.SetTargetMinutes(40); probe.Config.SetBreakMinutes(10);
        probe.Config.SetScheduleStartMinute(19 * 60); probe.Config.SetSchedulePeriodCount(3);
        Check.True(probe.TryEvaluateDailySlot(19 * 3600, out var p0, out int i0, out float e0, out float d0)
            && p0 == NoiseSessionPhase.Studying && i0 == 1 && e0 < 0.01f && MathF.Abs(d0 - 2400f) < 0.01f,
            "19:00 应为第 1 节上课起点");
        Check.True(probe.TryEvaluateDailySlot(19 * 3600 + 40 * 60, out var p1, out int i1, out float e1, out float d1)
            && p1 == NoiseSessionPhase.Break && i1 == 1 && e1 < 0.01f && MathF.Abs(d1 - 600f) < 0.01f,
            "19:40 应进入第 1 节课间");
        Check.True(probe.TryEvaluateDailySlot(19 * 3600 + 50 * 60, out var p2, out int i2, out float e2, out _)
            && p2 == NoiseSessionPhase.Studying && i2 == 2 && e2 < 0.01f, "19:50 应为第 2 节起点");
        Check.True(!probe.TryEvaluateDailySlot(21 * 3600 + 20 * 60, out _, out _, out _, out _),
            "21:20 最后一节结束应离开作息窗");
        var logic = new NoiseMeterLogic();
        logic.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers;
        logic.Config.ScheduleMode = NoiseScheduleMode.DailySchedule;
        logic.Config.SetTargetMinutes(40); logic.Config.SetBreakMinutes(10);
        logic.Config.SetScheduleStartMinute(19 * 60); logic.Config.SetSchedulePeriodCount(3);
        double now = 0, local = 19 * 3600 + 5 * 60;
        logic.Step(now, 30f - 90f, true, out _, local);
        now += 250; local += 0.25;
        Check.True(logic.InDailyScheduleWindow && logic.CurrentPeriodIndex == 1 && logic.Phase == NoiseSessionPhase.Studying,
            "19:05 应落在作息窗第 1 节");
        Check.Near(300f, logic.SessionElapsedSec, 0.01f);
        Check.Near(2100f, logic.RemainingSeconds, 0.01f);
        Check.Near(0.125f, logic.Energy, 0.001f);
        FeedDaily(logic, ref now, ref local, 30f, 2099.75);
        logic.Step(now, 30f - 90f, true, out _, local);
        now += 250; local += 0.25;
        Check.True(logic.Phase == NoiseSessionPhase.Break && logic.CurrentPeriodIndex == 1,
            $"19:40 应切入课间休息: phase={logic.Phase} period={logic.CurrentPeriodIndex}");
        Check.True(logic.FinaleActive && !logic.FinaleIsPreview && logic.FinaleStageCount == 3,
            $"19:40 下课应准点触发三花结算: active={logic.FinaleActive} stage={logic.FinaleStageCount}");
        Check.Near(600f, logic.ActiveRemainingSeconds, 0.5f);
        float settledEnergy = logic.Energy;
        FeedDaily(logic, ref now, ref local, 80f, 30.0);
        Check.True(logic.Phase == NoiseSessionPhase.Break && !logic.InAlert && logic.Zone == NoiseZone.Quiet
            && !logic.EnergyDraining, "作息课间 80dB 不得触红/扣能");
        Check.Near(settledEnergy, logic.Energy, 0.0005f);
        FeedDaily(logic, ref now, ref local, 30f, 569.75);
        logic.Step(now, 30f - 90f, true, out _, local);
        Check.True(logic.Phase == NoiseSessionPhase.Studying && logic.CurrentPeriodIndex == 2,
            $"19:50 应自动开启第 2 节: phase={logic.Phase} period={logic.CurrentPeriodIndex}");
        Check.True(logic.SessionElapsedSec < 1f && logic.Energy < 0.01f,
            $"第 2 节应重置计时/能量: elapsed={logic.SessionElapsedSec} energy={logic.Energy}");
        var day = new NoiseMeterLogic();
        day.Config.EffectStyle = NoiseEffectStyle.ThreeFlowers;
        day.Config.ScheduleMode = NoiseScheduleMode.DailySchedule;
        day.Config.SetTargetMinutes(40); day.Config.SetBreakMinutes(10);
        double dn = 0, dl = 10 * 3600 + 30 * 60;
        day.Step(dn, 30f - 90f, true, out _, dl);
        dn += 250; dl += 0.25;
        FeedDaily(day, ref dn, ref dl, 30f, 10.0);
        Check.True(!day.InDailyScheduleWindow && day.Phase == NoiseSessionPhase.Studying,
            "白天 10:30 应退出作息窗并退化为立即计时");
        Check.True(day.SessionElapsedSec > 9f && day.Energy > 0f && day.RemainingSeconds > 2300f,
            $"白天退化应立即计时: elapsed={day.SessionElapsedSec} energy={day.Energy}");
    }
    private static void VerifyLectureGuardAndWallpaper()
    {
        var logic = new NoiseMeterLogic(); logic.Config.SetXianxiaMode();
        logic.Config.SetTargetMinutes(1); logic.Config.SetBreakMinutes(0);
        double now = 0;
        Feed(logic, ref now, 30f, 12.0);
        float e0 = logic.Energy;
        logic.SetManualLecture(true);
        Check.True(logic.ManualLectureOn && logic.LectureActive, "手动讲题免检应开启且 LectureActive");
        Feed(logic, ref now, 78f, 8.0);
        Check.True(!logic.InAlert && logic.ExceedCount == 0 && logic.Zone == NoiseZone.Quiet && !logic.EnergyDraining
            && logic.ExceedAccumSec <= 0.0001f,
            $"手动讲题免检 8s 78dB 不得触红/蓄能/扣能: alert={logic.InAlert} zone={logic.Zone} count={logic.ExceedCount} accum={logic.ExceedAccumSec}");
        Check.True(logic.Energy > e0 && logic.DisplayDb >= 70,
            $"讲题免检期间分贝可见、能量平稳推进: e0={e0:F4} e1={logic.Energy:F4} db={logic.DisplayDb}");
        logic.ToggleManualLecture();
        Check.True(!logic.ManualLectureOn && !logic.LectureActive, "ToggleManualLecture 应切换为关");
        var auto = new NoiseMeterLogic();
        auto.Config.SetTargetMinutes(1); auto.Config.SetBreakMinutes(0);
        Check.True(auto.Config.AutoLectureOn, "默认自动落笔免检应开启");
        auto.NotifyTeacherActivity();
        Check.Near(20f, auto.AutoLectureRemainSec, 0.001f);
        double an = 0;
        Feed(auto, ref an, 30f, 10.0);
        auto.NotifyTeacherActivity();
        Check.Near(20f, auto.AutoLectureRemainSec, 0.001f);
        Feed(auto, ref an, 78f, 19.5, 100.0);
        Check.True(!auto.InAlert && auto.Zone == NoiseZone.Quiet && auto.ExceedCount == 0, "自动讲题免检有效期内 19.5s 高噪不得触红");
        Feed(auto, ref an, 78f, 6.0, 100.0);
        Check.True(auto.InAlert && auto.Zone == NoiseZone.Alert && auto.ExceedCount == 1,
            $"自动讲题免检 20s 到期后高噪恢复触红: alert={auto.InAlert} zone={auto.Zone} count={auto.ExceedCount}");
        var off = new NoiseMeterLogic();
        off.Config.AutoLectureOn = false;
        off.NotifyTeacherActivity();
        Check.True(!off.LectureActive && off.AutoLectureRemainSec <= 0f, "关闭落笔免检后不自动续期");
        Check.Equal(28, NoiseMeterWallpaper.QuoteCount);
        Check.Equal(4, NoiseMeterWallpaper.ThemeCount);
        var minCfg = new NoiseMeterConfig { WallpaperTheme = NoiseWallpaperTheme.XianxiaScroll };
        Check.Equal(NoiseWallpaperTheme.MathCosmos, NoiseMeterWallpaper.EffectiveTheme(minCfg));
        Check.Equal(NoiseWallpaperTheme.MinimalAurora, NoiseMeterWallpaper.NextTheme(NoiseWallpaperTheme.PoetryInk, minimalMode: true));
        Check.Equal(NoiseWallpaperTheme.XianxiaScroll, NoiseMeterWallpaper.NextTheme(NoiseWallpaperTheme.PoetryInk, minimalMode: false));
        string[] themeNames = { "数海星穹", "墨韵青绿", "丹青修仙", "墨黑极光" };
        for (int t = 0; t < 4; t++)
        {
            var theme = (NoiseWallpaperTheme)t;
            Check.Equal(themeNames[t], NoiseMeterWallpaper.ThemeName(theme));
            for (int i = 0; i < NoiseMeterWallpaper.QuotesPerTheme; i++)
            {
                var q = NoiseMeterWallpaper.GetQuote(theme, i);
                Check.True(q.Theme == theme && q.Text.Length > 5 && q.Source.Length > 0, $"主题 {theme} 语录 {i} 缺失");
            }
        }
        using var wp = new NoiseMeterWallpaper();
        wp.ResetQuote();
        Check.Equal(0, wp.QuoteIndex);
        double tnow = 0;
        Check.True(!wp.AdvanceQuote(tnow) && !wp.AdvanceQuote(tnow + 119999.0), "120s 内不自动换句");
        Check.True(wp.AdvanceQuote(tnow + 120001.0) && wp.QuoteIndex == 1, "120s 到点自动温润轮换");
        for (int i = 0; i < 6; i++) wp.NextQuote(tnow + 120001.0 + i);
        Check.Equal(0, wp.QuoteIndex);
        var screen = new RectF { MinX = 0, MinY = 0, MaxX = 1920, MaxY = 1080 };
        foreach (float u in new[] { 0.8f, 1.0f, 1.3f })
        {
            RectF dock = NoiseMeterWallpaper.DockRect(screen, u);
            Check.Near(312f * u, dock.MaxX - dock.MinX, 0.05f);
            Check.Near(34f * u, dock.MaxY - dock.MinY, 0.05f);
            Check.Near(screen.MaxX - 24f * u, dock.MaxX, 0.05f);
            Check.Near(screen.MaxY - 96f * u, dock.MinY, 0.05f);
            RectF prev = default;
            for (int i = 0; i < 4; i++)
            {
                RectF b = NoiseMeterWallpaper.DockButtonRect(screen, u, i);
                Check.True(b.MinX >= dock.MinX && b.MaxX <= dock.MaxX && b.MinY >= dock.MinY && b.MaxY <= dock.MaxY, $"底栏按钮 {i} 越界");
                if (i > 0) Check.True(!Overlaps(prev, b), $"底栏按钮 {i} 与上一钮重叠");
                prev = b;
                Check.Equal(i, wp.HitTestDock(screen, u, (b.MinX + b.MaxX) * 0.5f, (b.MinY + b.MaxY) * 0.5f));
            }
            Check.Equal(-1, wp.HitTestDock(screen, u, dock.MinX - 4f * u, dock.MinY - 4f * u));
        }
    }
    private static bool Overlaps(RectF a, RectF b)
        => a.MinX < b.MaxX - 0.01f && a.MaxX > b.MinX + 0.01f
           && a.MinY < b.MaxY - 0.01f && a.MaxY > b.MinY + 0.01f;
}
