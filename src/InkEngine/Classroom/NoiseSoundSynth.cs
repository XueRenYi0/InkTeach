// [职责] 自习修仙 2.0 电影级 44.1kHz 立体声物理建模音效合成器与 winmm 异步播放：Karplus-Strong 古筝刮奏、气旋扫频、拍频青铜大钟、亚低音太极冲击波、星辉风铃与仙山大殿立体声混响。
// [测试] --unittest NoiseMeter / --noisetest
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace InkEngine;

internal static class NoiseSoundSynth
{
    internal const int SampleRate = 44100;
    internal const int Channels = 2;
    private const double TwoPi = Math.PI * 2.0;
    private const uint SND_ASYNC = 0x0001, SND_NODEFAULT = 0x0002, SND_MEMORY = 0x0004;

    // 音高表（Hz）：覆盖低沉古钟 C3/G3 到璀璨玉磬风铃 E7
    private const double C3 = 130.81, G3 = 196.00, A3 = 220.00;
    private const double C4 = 261.63, D4 = 293.66, E4 = 329.63, Fs4 = 369.99, G4 = 392.00, A4 = 440.00, B4 = 493.88;
    private const double C5 = 523.25, D5 = 587.33, E5 = 659.25, Fs5 = 739.99, G5 = 783.99, A5 = 880.00, B5 = 987.77;
    private const double C6 = 1046.50, D6 = 1174.66, E6 = 1318.51, Fs6 = 1479.98, G6 = 1567.98, A6 = 1760.00, B6 = 1975.53;
    private const double C7 = 2093.00, D7 = 2349.32, E7 = 2637.02;

    private static readonly double[] ThreeGliss = { D4, E4, Fs4, A4, B4, D5, E5, Fs5, A5, B5, D6, E6 };
    private static readonly double[] ThreeSparkle = { D6, E6, Fs6, A6, B6, D7 };
    private static readonly double[] FiveScale = { C5, D5, E5, G5, A5 };
    private static readonly double[] FiveSparkle = { C6, D6, E6, G6, A6, C7, E7 };
    private static readonly double[] BreakthroughNotes = { E6, G6, A6, C7, D7, E7 };
    private static readonly int[] CombL = { 1116, 1188, 1277, 1356 };
    private static readonly int[] CombR = { 1139, 1211, 1300, 1379 };
    private static readonly int[] AllPassL = { 556, 441 };
    private static readonly int[] AllPassR = { 579, 464 };

    private static readonly object Gate = new();
    private static readonly object CacheGate = new();
    private static readonly Dictionary<string, byte[]> Cache = new(StringComparer.Ordinal);
    private static IntPtr _nativeBuf;
    private static bool _lastSilentMode;

    internal static string LastPlayedKindForTest { get; private set; } = "";
    internal static int PlayCountForTest { get; private set; }
    internal static int StopCountForTest { get; private set; }

    internal static void ResetTestStats()
    {
        LastPlayedKindForTest = "";
        PlayCountForTest = 0;
        StopCountForTest = 0;
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool PlaySoundW(IntPtr pszSound, IntPtr hmod, uint fdwSound);

    // =====================================================================
    //  统一协调与 NativeAOT 安全异步播放
    // =====================================================================
    internal static void PlayFinaleNow(NoiseMeterLogic logic, ref int lastFinaleSeq, bool silentMode)
    {
        if (logic == null || !logic.FinaleActive) return;
        lastFinaleSeq = logic.FinaleSeq;
        if (!logic.Config.FinaleSoundOn) return;
        NoiseEffectStyle style = logic.ActiveFinaleStyle;
        bool breakthrough = logic.LastBreakthroughRealm >= 0;
        string kind = (style == NoiseEffectStyle.FiveElements ? "five" : "three") + (breakthrough ? "-bt" : "");
        PlayKind(kind, BuildFinaleWav(style, logic.FinaleStageCount, breakthrough), silentMode);
    }

    internal static void Sync(NoiseMeterLogic logic, ref int lastFinaleSeq, bool triggerAlert, bool silentMode)
    {
        if (logic == null) return;
        if (logic.FinaleActive && logic.FinaleSeq != lastFinaleSeq)
        {
            PlayFinaleNow(logic, ref lastFinaleSeq, silentMode);
            return;
        }
        if (triggerAlert && logic.Config.SoundAlertOn)
            PlayKind("alert", BuildAlertWav(), silentMode);
    }

    private static void PlayKind(string kind, byte[] wav, bool silentMode)
    {
        lock (Gate)
        {
            LastPlayedKindForTest = kind;
            PlayCountForTest++;
            _lastSilentMode = silentMode;
            if (!silentMode) PlayMemory(wav);
        }
    }

    private static void PlayMemory(byte[] wav)
    {
        if (wav == null || wav.Length == 0) return;
        lock (Gate)
        {
            _lastSilentMode = false;
            PlaySoundW(IntPtr.Zero, IntPtr.Zero, 0);
            FreeNativeBuffer();
            IntPtr buf = Marshal.AllocHGlobal(wav.Length);
            if (buf == IntPtr.Zero) return;
            _nativeBuf = buf;
            try
            {
                Marshal.Copy(wav, 0, buf, wav.Length);
                if (!PlaySoundW(buf, IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT))
                    FreeNativeBuffer();
            }
            catch (Exception)
            {
                FreeNativeBuffer();
                /* 有意忽略：非托管缓冲拷贝异常时已安全释放，静默降级不影响监测（ADR-005 D5） */
            }
        }
    }

    internal static void Stop()
    {
        lock (Gate)
        {
            StopCountForTest++;
            if (!_lastSilentMode) PlaySoundW(IntPtr.Zero, IntPtr.Zero, 0);
            FreeNativeBuffer();
        }
    }

    private static void FreeNativeBuffer()
    {
        if (_nativeBuf == IntPtr.Zero) return;
        Marshal.FreeHGlobal(_nativeBuf);
        _nativeBuf = IntPtr.Zero;
    }

    // =====================================================================
    //  四组立体声电影级音效编排（轻量缓存）
    // =====================================================================
    internal static byte[] BuildAlertWav()
    {
        return GetOrBuild("v2:alert", () =>
        {
            var (L, R) = NewStereo(0.68);
            uint rng = 0x5A17C3E1u;
            AddZenWoodblock(L, R, 0.01, 540.0, 0.62f, -0.18f, ref rng);
            AddZenWoodblock(L, R, 0.22, 515.0, 0.50f, 0.18f, ref rng);
            return FinalizeStereoWav(L, R, reverbWet: 0.16f, drive: 1.05f, masterGain: 0.86f);
        });
    }

    internal static byte[] BuildThreeFlowersWav(int stage, bool breakthrough)
    {
        int s = Math.Clamp(stage, 0, 3);
        return GetOrBuild("v2:three:" + s + (breakthrough ? ":bt" : ""), () => SynthesizeThreeFlowers(s, breakthrough));
    }

    internal static byte[] BuildFiveElementsWav(int stage, bool breakthrough)
    {
        int s = Math.Clamp(stage, 0, 5);
        return GetOrBuild("v2:five:" + s + (breakthrough ? ":bt" : ""), () => SynthesizeFiveElements(s, breakthrough));
    }

    internal static byte[] BuildFinaleWav(NoiseEffectStyle style, int stage, bool breakthrough)
        => style == NoiseEffectStyle.FiveElements
            ? BuildFiveElementsWav(stage, breakthrough)
            : BuildThreeFlowersWav(stage, breakthrough);

    private static byte[] GetOrBuild(string key, Func<byte[]> build)
    {
        lock (CacheGate)
        {
            if (Cache.TryGetValue(key, out byte[] cached)) return cached;
        }
        byte[] wav = build();
        lock (CacheGate) Cache[key] = wav;
        return wav;
    }

    /// <summary>三花聚顶 2.0：璃月古筝快速刮奏 + 左右中三莲立体声绽放 + 灵气低震 + 星辉风铃雨。</summary>
    private static byte[] SynthesizeThreeFlowers(int stage, bool breakthrough)
    {
        double baseDur = stage >= 3 ? 4.75 : stage == 2 ? 3.35 : stage == 1 ? 2.50 : 2.15;
        double btStart = 1.72;
        double dur = breakthrough ? Math.Max(baseDur, btStart + 2.25) : baseDur;
        var (L, R) = NewStereo(dur);
        uint rng = (uint)(0x3F10A91Bu + stage * 997);

        if (stage >= 3)
        {
            AddSpiritSwell(L, R, 0.00, 0.62, 260.0, 2100.0, 0.14f, -0.75f, 0.75f, ref rng);
            for (int i = 0; i < ThreeGliss.Length; i++)
            {
                float p = -0.76f + 1.52f * i / (ThreeGliss.Length - 1);
                AddGuzhengPluck(L, R, 0.02 + i * 0.038, ThreeGliss[i], 0.22f + 0.014f * i, 1.05, p, 0.34f, ref rng);
            }
            // 第 1 朵青莲（左）→ 第 2 朵金莲（右）→ 第 3 朵紫莲（正中大爆发）
            AddGuzhengPluck(L, R, 0.56, D5, 0.50f, 1.55, -0.58f, 0.30f, ref rng);
            AddBronzeBell(L, R, 0.56, A4, 0.20f, 1.50, -0.50f);
            AddGuzhengPluck(L, R, 0.92, A5, 0.54f, 1.65, 0.58f, 0.28f, ref rng);
            AddGuzhengPluck(L, R, 0.95, Fs5, 0.30f, 1.45, 0.42f, 0.34f, ref rng);
            AddBronzeBell(L, R, 0.92, D5, 0.20f, 1.55, 0.50f);

            AddSubImpact(L, R, 1.28, 66.0, 35.0, 1.25, 0.48f, ref rng);
            AddSpiritSwell(L, R, 1.24, 0.70, 900.0, 3600.0, 0.11f, 0.0f, 0.0f, ref rng);
            double[] chord = { D4, A4, D5, Fs5, A5, D6 };
            float[] pans = { -0.35f, 0.35f, -0.50f, 0.50f, -0.20f, 0.20f };
            for (int i = 0; i < chord.Length; i++)
                AddGuzhengPluck(L, R, 1.28 + i * 0.024, chord[i], 0.34f - 0.02f * i, 2.30, pans[i], 0.28f, ref rng);
            AddBronzeBell(L, R, 1.28, D4, 0.34f, 2.55, 0.0f);
            AddBronzeBell(L, R, 1.30, A4, 0.24f, 2.25, 0.15f);
            AddSparkleShower(L, R, 1.45, 1.85, ThreeSparkle, 14, 0.16f, ref rng);
        }
        else if (stage == 2)
        {
            AddSpiritSwell(L, R, 0.00, 0.42, 260.0, 1400.0, 0.10f, -0.55f, 0.55f, ref rng);
            for (int i = 0; i < 7; i++)
                AddGuzhengPluck(L, R, 0.02 + i * 0.042, ThreeGliss[i], 0.21f, 0.95, -0.55f + 0.18f * i, 0.38f, ref rng);
            AddGuzhengPluck(L, R, 0.45, D5, 0.46f, 1.45, -0.48f, 0.34f, ref rng);
            AddGuzhengPluck(L, R, 0.85, A5, 0.50f, 1.65, 0.48f, 0.32f, ref rng);
            AddBronzeBell(L, R, 0.88, Fs5, 0.24f, 1.75, 0.0f);
            AddSparkleShower(L, R, 1.05, 1.15, ThreeSparkle, 6, 0.12f, ref rng);
        }
        else if (stage == 1)
        {
            for (int i = 0; i < 4; i++)
                AddGuzhengPluck(L, R, 0.02 + i * 0.048, ThreeGliss[i], 0.20f, 0.85, -0.35f + 0.22f * i, 0.40f, ref rng);
            AddGuzhengPluck(L, R, 0.36, D5, 0.44f, 1.35, -0.25f, 0.36f, ref rng);
            AddGuzhengPluck(L, R, 0.72, E5, 0.46f, 1.45, 0.25f, 0.36f, ref rng);
        }
        else
        {
            AddGuzhengPluck(L, R, 0.04, A3, 0.32f, 1.40, -0.20f, 0.46f, ref rng);
            AddBronzeBell(L, R, 0.06, A3, 0.42f, 1.65, 0.12f);
        }

        if (breakthrough) AddBreakthroughPillar(L, R, btStart, ref rng);
        return FinalizeStereoWav(L, R, reverbWet: 0.34f, drive: 1.08f, masterGain: 0.82f);
    }

    /// <summary>五气朝元 2.0：五行环绕加速飞旋 + 电影级气旋急收 + 太极亚低音冲击波 + 青铜古刹大钟。</summary>
    private static byte[] SynthesizeFiveElements(int stage, bool breakthrough)
    {
        double baseDur = stage >= 5 ? 5.15 : stage >= 1 ? 2.15 + 0.36 * stage : 2.15;
        double btStart = 1.92;
        double dur = breakthrough ? Math.Max(baseDur, btStart + 2.25) : baseDur;
        var (L, R) = NewStereo(dur);
        uint rng = (uint)(0x5E207C3Du + stage * 1301);

        if (stage >= 5)
        {
            // 0.00-1.15s：五行灵珠（木火土金水）左右环绕加速飞旋
            AddSpiritSwell(L, R, 0.00, 1.15, 160.0, 1350.0, 0.16f, -0.60f, 0.60f, ref rng);
            double[] times = { 0.04, 0.28, 0.49, 0.67, 0.83 };
            float[] orbPans = { -0.78f, 0.78f, -0.56f, 0.56f, 0.0f };
            for (int i = 0; i < FiveScale.Length; i++)
            {
                AddGuzhengPluck(L, R, times[i], FiveScale[i], 0.38f + 0.03f * i, 1.35, orbPans[i], 0.30f, ref rng);
                AddBronzeBell(L, R, times[i], FiveScale[i] * 0.5, 0.16f + 0.02f * i, 1.20, orbPans[i] * 0.75f);
            }
            // 1.14-1.38s：电影级气旋急收吸气（彗星向太极核收拢）
            AddSpiritSwell(L, R, 1.12, 0.26, 2400.0, 340.0, 0.18f, 0.35f, 0.0f, ref rng);
            // 1.38s：太极合印·三重冲击波 + 古刹青铜大钟 + 五音鎏金齐鸣
            AddSubImpact(L, R, 1.38, 74.0, 32.0, 1.50, 0.62f, ref rng);
            AddBronzeBell(L, R, 1.38, C3, 0.36f, 3.05, 0.0f);
            AddBronzeBell(L, R, 1.39, C4, 0.34f, 2.85, -0.22f);
            AddBronzeBell(L, R, 1.41, G4, 0.26f, 2.55, 0.24f);
            double[] bloom = { C5, E5, G5, C6, E6 };
            float[] bPans = { -0.58f, -0.25f, 0.25f, 0.58f, 0.0f };
            for (int i = 0; i < bloom.Length; i++)
                AddGuzhengPluck(L, R, 1.39 + i * 0.022, bloom[i], 0.34f - 0.02f * i, 2.35, bPans[i], 0.26f, ref rng);
            AddSparkleShower(L, R, 1.60, 2.10, FiveSparkle, 16, 0.17f, ref rng);
        }
        else if (stage >= 1)
        {
            AddSpiritSwell(L, R, 0.00, 0.22 * stage + 0.25, 180.0, 950.0, 0.11f, -0.45f, 0.45f, ref rng);
            float[] orbPans = { -0.65f, 0.65f, -0.40f, 0.40f };
            for (int i = 0; i < stage; i++)
                AddGuzhengPluck(L, R, 0.03 + i * 0.22, FiveScale[i], 0.42f, 1.25, orbPans[i], 0.34f, ref rng);
            double[] close = { C4, D4, E4, G4 };
            double tEnd = 0.03 + stage * 0.22 + 0.20;
            AddBronzeBell(L, R, tEnd, close[stage - 1], 0.34f, 1.65, 0.0f);
            AddSparkleShower(L, R, tEnd + 0.10, 0.90, FiveSparkle, stage + 2, 0.11f, ref rng);
        }
        else
        {
            AddGuzhengPluck(L, R, 0.04, G3, 0.30f, 1.35, -0.15f, 0.48f, ref rng);
            AddBronzeBell(L, R, 0.06, G3, 0.44f, 1.65, 0.10f);
        }

        if (breakthrough) AddBreakthroughPillar(L, R, btStart, ref rng);
        return FinalizeStereoWav(L, R, reverbWet: 0.38f, drive: 1.08f, masterGain: 0.80f);
    }

    /// <summary>破境成功：登仙玉磬光柱（立体声螺旋升调 + 琉璃星屑雨）。</summary>
    private static void AddBreakthroughPillar(float[] L, float[] R, double startSec, ref uint rng)
    {
        AddSpiritSwell(L, R, startSec - 0.06, 0.65, 1100.0, 4800.0, 0.12f, -0.40f, 0.40f, ref rng);
        for (int i = 0; i < BreakthroughNotes.Length; i++)
        {
            float pan = (i % 2 == 0 ? -1f : 1f) * (0.18f + 0.12f * i);
            AddJadeChime(L, R, startSec + i * 0.115, BreakthroughNotes[i], 0.32f + 0.02f * i, 0.88, pan);
        }
        AddSparkleShower(L, R, startSec + 0.35, 1.25, BreakthroughNotes, 10, 0.19f, ref rng);
    }

    // =====================================================================
    //  六大物理与电影级 DSP 发声器
    // =====================================================================
    private static (float[] L, float[] R) NewStereo(double seconds)
    {
        int n = Math.Max(1, (int)Math.Round(seconds * SampleRate));
        return (new float[n], new float[n]);
    }

    private static void PanGains(float pan, out float gL, out float gR)
    {
        double angle = (Math.Clamp(pan, -1f, 1f) + 1.0) * (Math.PI * 0.25);
        gL = (float)Math.Cos(angle);
        gR = (float)Math.Sin(angle);
    }

    private static double NextWhite(ref uint rng)
    {
        rng = rng * 1664525u + 1013904223u;
        return ((rng >> 8) * (1.0 / 8388608.0)) - 1.0;
    }

    private static int SampleOffset(int length, double sec)
        => Math.Clamp((int)Math.Round(sec * SampleRate), 0, length);

    /// <summary>Karplus-Strong 物理建模古筝拨弦（含分数延迟精确调音、指甲拨片瞬态与木腔微泛音）。</summary>
    private static void AddGuzhengPluck(float[] L, float[] R, double startSec, double freq, float amp,
        double decaySec, float pan, float warmth, ref uint rng)
    {
        int start = SampleOffset(L.Length, startSec);
        int total = L.Length - start;
        if (total <= 8 || freq < 60.0 || freq > 6000.0) return;
        double period = SampleRate / freq;
        int dInt = Math.Max(4, (int)Math.Floor(period));
        double frac = period - dInt;
        int bufLen = dInt + 2;
        var ring = new double[bufLen];
        double smooth = 0.0;
        for (int i = 0; i < dInt; i++)
        {
            double noise = NextWhite(ref rng);
            smooth = smooth * 0.55 + noise * 0.45;
            double pick = Math.Sin(Math.PI * i / dInt) * 0.34;
            ring[i] = (smooth * 0.72 + pick) * (1.0 - 0.15 * warmth);
        }
        double g = Math.Clamp(Math.Exp(-3.1 / (Math.Max(0.15, decaySec) * freq)), 0.975, 0.99965);
        double lpMix = Math.Clamp(warmth, 0.18, 0.52);
        int count = Math.Min(total, (int)Math.Round(Math.Min(decaySec * 3.2, 4.0) * SampleRate));
        PanGains(pan, out float gL, out float gR);
        int idx = 0;
        double prev = 0.0, symPhase = 0.0, symInc = TwoPi * (freq * 2.002) / SampleRate;
        for (int s = 0; s < count; s++)
        {
            int next = idx + 1;
            if (next >= bufLen) next = 0;
            double cur = ring[idx] + (ring[next] - ring[idx]) * frac;
            double filtered = (1.0 - lpMix) * cur + lpMix * prev;
            prev = cur;
            ring[idx] = filtered * g;
            idx = next;
            double t = s / (double)SampleRate;
            double env = t < 0.0025 ? t / 0.0025 : 1.0;
            if (count - s < 600) env *= (count - s) / 600.0;
            symPhase += symInc;
            double sym = Math.Sin(symPhase) * Math.Exp(-t / (decaySec * 0.45)) * 0.09;
            float sample = (float)((cur * 0.92 + sym) * amp * env);
            L[start + s] += sample * gL;
            R[start + s] += sample * gR;
        }
    }

    /// <summary>状态变量带通扫频气旋（灵气聚拢 / 急收吸气风声）。</summary>
    private static void AddSpiritSwell(float[] L, float[] R, double startSec, double durSec,
        double fStart, double fEnd, float amp, float panStart, float panEnd, ref uint rng)
    {
        int start = SampleOffset(L.Length, startSec);
        int count = Math.Min(L.Length - start, (int)Math.Round(Math.Max(0.05, durSec) * SampleRate));
        if (count <= 8) return;
        double low = 0.0, band = 0.0;
        const double damp = 0.34;
        for (int s = 0; s < count; s++)
        {
            double u = s / (double)(count - 1);
            double fc = Math.Clamp(fStart * Math.Pow(Math.Max(1.0, fEnd) / Math.Max(1.0, fStart), u), 60.0, 7200.0);
            double f = 2.0 * Math.Sin(Math.PI * fc / SampleRate);
            double input = NextWhite(ref rng);
            low += f * band;
            double high = input - low - damp * band;
            band += f * high;
            double env = Math.Sin(u * Math.PI);
            env = env * env * (0.35 + 0.65 * u);
            float pan = panStart + (panEnd - panStart) * (float)u;
            PanGains(pan, out float gL, out float gR);
            float y = (float)(band * amp * env * 0.55);
            L[start + s] += y * gL;
            R[start + s] += y * gR;
        }
    }

    /// <summary>电影级亚低音冲击波（72→32Hz 温厚落点震荡 + 鼓腔弹性瞬态）。</summary>
    private static void AddSubImpact(float[] L, float[] R, double startSec, double fStart, double fEnd,
        double durSec, float amp, ref uint rng)
    {
        int start = SampleOffset(L.Length, startSec);
        int count = Math.Min(L.Length - start, (int)Math.Round(Math.Max(0.2, durSec) * SampleRate));
        if (count <= 8) return;
        double phase = 0.0, punchPhase = 0.0, lpAir = 0.0;
        for (int s = 0; s < count; s++)
        {
            double t = s / (double)SampleRate;
            double freq = fEnd + (fStart - fEnd) * Math.Exp(-t / 0.14);
            phase += TwoPi * freq / SampleRate;
            double subEnv = (t < 0.006 ? t / 0.006 : 1.0) * Math.Exp(-t / (durSec * 0.42));
            double punchF = 62.0 + 95.0 * Math.Exp(-t / 0.028);
            punchPhase += TwoPi * punchF / SampleRate;
            double punch = Math.Sin(punchPhase) * Math.Exp(-t / 0.055) * 0.36;
            lpAir = lpAir * 0.88 + NextWhite(ref rng) * 0.12;
            double air = lpAir * Math.Exp(-t / 0.085) * 0.18;
            float y = (float)((Math.Sin(phase) * subEnv * 0.78 + punch + air) * amp);
            L[start + s] += y * 0.72f;
            R[start + s] += y * 0.72f;
        }
    }

    /// <summary>真实拍频青铜古刹大钟（含双模椭圆拍频嗡鸣与木槌撞击瞬态）。</summary>
    private static void AddBronzeBell(float[] L, float[] R, double startSec, double freq, float amp,
        double decaySec, float pan)
    {
        int start = SampleOffset(L.Length, startSec);
        int count = Math.Min(L.Length - start, (int)Math.Round(Math.Min(decaySec * 3.5, 4.2) * SampleRate));
        if (count <= 8 || freq <= 0.0) return;
        double[] ratios = { 0.50, 1.00, 1.0038, 1.19, 1.50, 2.00, 2.76 };
        float[] amps = { 0.30f, 0.44f, 0.30f, 0.14f, 0.18f, 0.22f, 0.11f };
        double[] decays = { 1.45, 1.00, 0.96, 0.74, 0.68, 0.56, 0.38 };
        PanGains(pan, out float gL, out float gR);
        for (int h = 0; h < ratios.Length; h++)
        {
            double f = freq * ratios[h];
            if (f > SampleRate * 0.44) continue;
            double tau = decaySec * decays[h];
            float pL = (h & 1) == 0 ? gL : gL * 0.88f + gR * 0.12f;
            float pR = (h & 1) == 0 ? gR : gR * 0.88f + gL * 0.12f;
            for (int s = 0; s < count; s++)
            {
                double t = s / (double)SampleRate;
                double env = (t < 0.002 ? t / 0.002 : 1.0) * Math.Exp(-t / tau);
                if (t > 0.005 && env < 0.0005) break;
                float y = (float)(amp * amps[h] * env * Math.Sin(TwoPi * f * t + h * 0.4));
                L[start + s] += y * pL;
                R[start + s] += y * pR;
            }
        }
        int strike = Math.Min(count, (int)Math.Round(0.014 * SampleRate));
        double sf = Math.Min(freq * 5.8, 9500.0);
        for (int s = 0; s < strike; s++)
        {
            double t = s / (double)SampleRate;
            float y = (float)(amp * 0.14 * Math.Exp(-t / 0.0032) * Math.Sin(TwoPi * sf * t));
            L[start + s] += y * gL;
            R[start + s] += y * gR;
        }
    }

    /// <summary>清亮玉磬仙音（带柔和 5.5Hz 琉璃颤音，用于破境升华光柱）。</summary>
    private static void AddJadeChime(float[] L, float[] R, double startSec, double freq, float amp,
        double decaySec, float pan)
    {
        int start = SampleOffset(L.Length, startSec);
        int count = Math.Min(L.Length - start, (int)Math.Round(Math.Min(decaySec * 3.8, 2.8) * SampleRate));
        if (count <= 8 || freq <= 0.0) return;
        double[] ratios = { 1.0, 2.0, 2.98, 4.02 };
        float[] amps = { 0.56f, 0.28f, 0.14f, 0.08f };
        double[] decays = { 1.00, 0.78, 0.58, 0.42 };
        PanGains(pan, out float gL, out float gR);
        for (int h = 0; h < ratios.Length; h++)
        {
            double f = freq * ratios[h];
            if (f > SampleRate * 0.44) break;
            double tau = decaySec * decays[h], phase = 0.0, inc = TwoPi * f / SampleRate;
            for (int s = 0; s < count; s++)
            {
                double t = s / (double)SampleRate;
                double env = (t < 0.0025 ? t / 0.0025 : 1.0) * Math.Exp(-t / tau);
                if (t > 0.004 && env < 0.0005) break;
                phase += inc * (1.0 + 0.0045 * Math.Sin(TwoPi * 5.5 * t + h * 0.8));
                float y = (float)(amp * amps[h] * env * Math.Sin(phase));
                L[start + s] += y * gL;
                R[start + s] += y * gR;
            }
        }
    }

    /// <summary>星辉风铃雨：在立体声场错落飘洒高频微晶玉铃，赋予仙侠收尾的高级感。</summary>
    private static void AddSparkleShower(float[] L, float[] R, double startSec, double spanSec,
        double[] notes, int count, float amp, ref uint rng)
    {
        for (int i = 0; i < count; i++)
        {
            double u = count <= 1 ? 0.0 : i / (double)(count - 1);
            double jitter = (NextWhite(ref rng) * 0.5 + 0.5) * (spanSec / Math.Max(4, count * 2));
            double f = notes[(i * 3 + (int)(rng % (uint)notes.Length)) % notes.Length];
            float pan = (i % 2 == 0 ? -1f : 1f) * (0.28f + 0.56f * (float)(NextWhite(ref rng) * 0.5 + 0.5));
            float a = amp * (0.62f + 0.38f * (float)(1.0 - 0.45 * u));
            AddJadeChime(L, R, startSec + u * spanSec + jitter, f, a, 0.52 + 0.25 * (1.0 - u), pan);
        }
    }

    /// <summary>温润禅堂双木鱼（用于警戒音：木腔双共鸣 + 短促木槌瞬态，绝不刺耳）。</summary>
    private static void AddZenWoodblock(float[] L, float[] R, double startSec, double baseFreq,
        float amp, float pan, ref uint rng)
    {
        int start = SampleOffset(L.Length, startSec);
        int count = Math.Min(L.Length - start, (int)Math.Round(0.32 * SampleRate));
        if (count <= 8) return;
        PanGains(pan, out float gL, out float gR);
        double f1 = baseFreq, f2 = baseFreq * 1.495, f3 = baseFreq * 2.38, lp = 0.0;
        for (int s = 0; s < count; s++)
        {
            double t = s / (double)SampleRate;
            double atk = t < 0.0012 ? t / 0.0012 : 1.0;
            double m1 = Math.Sin(TwoPi * f1 * t) * Math.Exp(-t / 0.072) * 0.66;
            double m2 = Math.Sin(TwoPi * f2 * t) * Math.Exp(-t / 0.048) * 0.28;
            double m3 = Math.Sin(TwoPi * f3 * t) * Math.Exp(-t / 0.018) * 0.14;
            lp = lp * 0.65 + NextWhite(ref rng) * 0.35;
            double knock = lp * Math.Exp(-t / 0.0045) * 0.22;
            float y = (float)((m1 + m2 + m3 + knock) * atk * amp);
            L[start + s] += y * gL;
            R[start + s] += y * gR;
        }
    }

    // =====================================================================
    //  立体声仙山大殿混响（4-Comb + 2-Allpass）与 44.1kHz Stereo WAV 封装
    // =====================================================================
    private static void ApplyStereoHallReverb(float[] L, float[] R, float wet)
    {
        int n = L.Length;
        if (n <= 0 || wet <= 0.001f) return;
        var inL = new float[n];
        var inR = new float[n];
        for (int i = 0; i < n; i++)
        {
            inL[i] = L[i] * 0.85f + R[i] * 0.15f;
            inR[i] = R[i] * 0.85f + L[i] * 0.15f;
        }
        float[] revL = ProcessHallChannel(inL, CombL, AllPassL);
        float[] revR = ProcessHallChannel(inR, CombR, AllPassR);
        float dry = 1.0f - wet * 0.30f;
        for (int i = 0; i < n; i++)
        {
            L[i] = L[i] * dry + revL[i] * wet;
            R[i] = R[i] * dry + revR[i] * wet;
        }
    }

    private static float[] ProcessHallChannel(float[] input, int[] combLens, int[] apLens)
    {
        int n = input.Length;
        var acc = new float[n];
        const float fb = 0.79f, damp = 0.34f, invDamp = 1f - damp;
        for (int c = 0; c < combLens.Length; c++)
        {
            int len = combLens[c];
            var buf = new float[len];
            int idx = 0;
            float store = 0f;
            for (int i = 0; i < n; i++)
            {
                float y = buf[idx];
                store = y * invDamp + store * damp;
                buf[idx] = input[i] + store * fb;
                if (++idx >= len) idx = 0;
                acc[i] += y * 0.25f;
            }
        }
        for (int a = 0; a < apLens.Length; a++)
        {
            int len = apLens[a];
            var buf = new float[len];
            int idx = 0;
            for (int i = 0; i < n; i++)
            {
                float x = acc[i];
                float d = buf[idx];
                buf[idx] = x + d * 0.5f;
                acc[i] = d - x * 0.5f;
                if (++idx >= len) idx = 0;
            }
        }
        return acc;
    }

    private static byte[] FinalizeStereoWav(float[] L, float[] R, float reverbWet, float drive, float masterGain)
    {
        ApplyStereoHallReverb(L, R, reverbWet);
        int n = L.Length;
        int fadeIn = Math.Min(n, (int)Math.Round(0.004 * SampleRate));
        int fadeOut = Math.Min(n, (int)Math.Round(0.085 * SampleRate));
        byte[] wav = new byte[44 + n * 4];
        WriteStereoHeader(wav, n * 4);
        for (int i = 0; i < n; i++)
        {
            float env = 1f;
            if (i < fadeIn) env *= (float)i / fadeIn;
            int fromEnd = n - 1 - i;
            if (fromEnd < fadeOut) env *= (float)fromEnd / fadeOut;
            float yL = MathF.Tanh(L[i] * drive) * masterGain * env;
            float yR = MathF.Tanh(R[i] * drive) * masterGain * env;
            int vL = Math.Clamp((int)MathF.Round(yL * 32767f), -32700, 32700);
            int vR = Math.Clamp((int)MathF.Round(yR * 32767f), -32700, 32700);
            int off = 44 + i * 4;
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(off, 2), (short)vL);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(off + 2, 2), (short)vR);
        }
        return wav;
    }

    private static void WriteStereoHeader(byte[] wav, int dataLen)
    {
        WriteAscii(wav, 0, "RIFF");
        WriteAscii(wav, 8, "WAVE");
        WriteAscii(wav, 12, "fmt ");
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), 36 + dataLen);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), Channels);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), SampleRate * Channels * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), Channels * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), 16);
        WriteAscii(wav, 36, "data");
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), dataLen);
    }

    private static void WriteAscii(byte[] dst, int offset, string text)
    {
        for (int i = 0; i < text.Length; i++) dst[offset + i] = (byte)text[i];
    }
}
