// [职责] 课堂自习修仙纯内存音效合成与 winmm 异步播放：泛音叠加+双抽头古殿混响生成 24kHz/16bit/Mono WAV（木鱼/古筝/编钟/玉磬），NativeAOT 安全缓冲生命周期与自检观测。
// [测试] --unittest NoiseMeter / --noisetest
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace InkEngine;
internal static class NoiseSoundSynth
{
    private const int SampleRate = 24000;
    private const double TwoPi = Math.PI * 2.0;
    private const uint SND_ASYNC = 0x0001, SND_NODEFAULT = 0x0002, SND_MEMORY = 0x0004;
    private const double D4 = 293.66, Fs4 = 369.99, G4 = 392.00, A4 = 440.00;
    private const double A3 = 220.00, C4 = 261.63, E4 = 329.63, G3 = 196.00;
    private const double C5 = 523.25, D5 = 587.33, E5 = 659.25, Fs5 = 739.99, G5 = 783.99, A5 = 880.00;
    private const double C6 = 1046.50, D6 = 1174.66;
    private const double E6 = 1318.51, G6 = 1567.98, A6 = 1760.00, C7 = 2093.00;
    private static readonly object Gate = new();
    private static readonly object CacheGate = new();
    private static readonly Dictionary<string, byte[]> Cache = new(StringComparer.Ordinal);
    private static IntPtr _nativeBuf; private static bool _lastSilentMode;
    internal static string LastPlayedKindForTest { get; private set; } = "";
    internal static int PlayCountForTest { get; private set; }
    internal static int StopCountForTest { get; private set; }
    internal static void ResetTestStats()
    { LastPlayedKindForTest = ""; PlayCountForTest = 0; StopCountForTest = 0; }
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
                /* 有意忽略：非托管缓冲拷贝异常时已安全释放，静默降级不影响监测 */
            }
        }
    }
    internal static void Stop()
    {
        lock (Gate)
        {
            StopCountForTest++;
            if (!_lastSilentMode)
                PlaySoundW(IntPtr.Zero, IntPtr.Zero, 0);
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
    //  四组纯函数音效生成接口（结果轻量缓存）
    // =====================================================================
    internal static byte[] BuildAlertWav()
    {
        return GetOrBuild("alert", () =>
        {
            float[] mix = NewMix(0.55);
            AddWoodblock(mix, 0.00, 0.44f);
            AddWoodblock(mix, 0.18, 0.36f);
            return FinalizeWav(mix);
        });
    }
    internal static byte[] BuildThreeFlowersWav(int stage, bool breakthrough)
    {
        int s = Math.Clamp(stage, 0, 3);
        return GetOrBuild("three:" + s + (breakthrough ? ":bt" : ""), () => SynthesizeThreeFlowers(s, breakthrough));
    }
    internal static byte[] BuildFiveElementsWav(int stage, bool breakthrough)
    {
        int s = Math.Clamp(stage, 0, 5);
        return GetOrBuild("five:" + s + (breakthrough ? ":bt" : ""), () => SynthesizeFiveElements(s, breakthrough));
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
    private static byte[] SynthesizeThreeFlowers(int stage, bool breakthrough)
    {
        double baseDur = stage >= 3 ? 3.8 : stage == 2 ? 2.6 : stage == 1 ? 2.0 : 1.8;
        double btStart = 1.55;
        double dur = breakthrough ? Math.Max(baseDur, btStart + 1.75) : baseDur;
        float[] mix = NewMix(dur);
        if (stage >= 3)
        {
            AddPluck(mix, 0.00, D5, 0.55f, 0.72);
            AddPluck(mix, 0.34, A5, 0.58f, 0.78);
            AddPluck(mix, 0.68, D6, 0.62f, 0.85);
            AddBell(mix, 1.05, D4, 0.26f, 1.25);
            AddBell(mix, 1.05, A4, 0.22f, 1.20);
            AddBell(mix, 1.05, Fs5, 0.16f, 1.05);
            AddBell(mix, 1.05, A5, 0.18f, 1.10);
            AddBell(mix, 1.05, D6, 0.17f, 1.15);
        }
        else if (stage == 2)
        {
            AddPluck(mix, 0.00, D5, 0.55f, 0.72);
            AddPluck(mix, 0.34, A5, 0.58f, 0.80);
            AddBell(mix, 0.95, Fs5, 0.34f, 1.10);
        }
        else if (stage == 1)
        {
            AddPluck(mix, 0.00, D5, 0.52f, 0.72);
            AddPluck(mix, 0.34, E5, 0.54f, 0.82);
        }
        else AddBell(mix, 0.00, A3, 0.44f, 0.85);
        if (breakthrough) AddJadeArpeggio(mix, btStart);
        return FinalizeWav(mix);
    }
    private static byte[] SynthesizeFiveElements(int stage, bool breakthrough)
    {
        double baseDur = stage >= 5 ? 4.4 : stage >= 1 ? 1.8 + 0.35 * stage : 1.8;
        double btStart = 1.65;
        double dur = breakthrough ? Math.Max(baseDur, btStart + 1.75) : baseDur;
        float[] mix = NewMix(dur);
        double[] scale = { C5, D5, E5, G5, A5 };
        if (stage >= 5)
        {
            for (int i = 0; i < scale.Length; i++)
                AddPluck(mix, i * 0.22, scale[i], 0.46f + 0.03f * i, 0.72 + 0.03f * i);
            double[] chord = { C4, G4, C5, E5, G5, C6 };
            float[] amps = { 0.32f, 0.24f, 0.22f, 0.20f, 0.18f, 0.16f };
            for (int i = 0; i < chord.Length; i++)
                AddBell(mix, 1.20, chord[i], amps[i], i == 0 ? 1.45 : 1.20);
        }
        else if (stage >= 1)
        {
            for (int i = 0; i < stage; i++)
            {
                AddPluck(mix, i * 0.22, scale[i], 0.50f, 0.72);
            }
            double[] close = { C4, D4, E4, G4 };
            AddBell(mix, 0.22 * stage + 0.30, close[stage - 1], 0.36f, 0.95);
        }
        else AddBell(mix, 0.00, G3, 0.44f, 0.85);
        if (breakthrough) AddJadeArpeggio(mix, btStart);
        return FinalizeWav(mix);
    }
    private static void AddJadeArpeggio(float[] mix, double startSec)
    {
        AddJade(mix, startSec + 0.00, E6, 0.28f, 0.62);
        AddJade(mix, startSec + 0.16, G6, 0.27f, 0.60);
        AddJade(mix, startSec + 0.32, A6, 0.28f, 0.58);
        AddJade(mix, startSec + 0.48, C7, 0.30f, 0.66);
    }

    // =====================================================================
    //  合成器：古筝 / 编钟 / 玉磬 / 木鱼
    // =====================================================================
    private static float[] NewMix(double seconds)
        => new float[Math.Max(1, (int)Math.Round(seconds * SampleRate))];
    private static double AttackRelease(double t, double attack, double maxT, double tail)
    {
        double env = t < attack ? t / attack : 1.0;
        if (maxT - t < tail) env *= Math.Max(0.0, (maxT - t) / tail);
        return env;
    }
    private static void AddPluck(float[] mix, double startSec, double freq, float amp, double decaySec)
    {
        int start = SampleOffset(mix.Length, startSec);
        int total = mix.Length - start;
        if (total <= 0 || freq <= 0.0) return;
        double maxT = Math.Min(total / (double)SampleRate, decaySec * 6.0);
        int count = Math.Min(total, (int)Math.Round(maxT * SampleRate));
        float[] hAmp = { 1.0f, 0.42f, 0.22f, 0.11f, 0.055f };
        double[] hDecay = { 1.0, 0.72, 0.50, 0.36, 0.28 };
        const double detune = 0.0035;
        for (int h = 0; h < hAmp.Length; h++)
        {
            double f = freq * (h + 1);
            if (f > SampleRate * 0.45) break;
            double tau = decaySec * hDecay[h];
            double fLow = f * (1.0 - detune), fHigh = f * (1.0 + detune);
            for (int s = 0; s < count; s++)
            {
                double t = s / (double)SampleRate;
                double env = AttackRelease(t, 0.004, maxT, 0.015) * Math.Exp(-t / tau);
                if (t > 0.004 && env < 0.0006) break;
                double wave = Math.Sin(TwoPi * fLow * t) * 0.55 + Math.Sin(TwoPi * fHigh * t) * 0.45;
                mix[start + s] += (float)(amp * hAmp[h] * env * wave);
            }
        }
    }
    private static void AddBell(float[] mix, double startSec, double freq, float amp, double decaySec)
    {
        int start = SampleOffset(mix.Length, startSec);
        int total = mix.Length - start;
        if (total <= 0 || freq <= 0.0) return;
        double maxT = Math.Min(total / (double)SampleRate, decaySec * 6.0);
        int count = Math.Min(total, (int)Math.Round(maxT * SampleRate));
        double[] mult = { 0.5, 1.0, 2.0, 2.76, 4.07 };
        float[] pAmp = { 0.34f, 0.56f, 0.28f, 0.19f, 0.11f };
        double[] pDecay = { 1.45, 1.0, 0.72, 0.52, 0.36 };
        for (int h = 0; h < mult.Length; h++)
        {
            double f = freq * mult[h];
            if (f > SampleRate * 0.45) continue;
            double tau = decaySec * pDecay[h];
            for (int s = 0; s < count; s++)
            {
                double t = s / (double)SampleRate;
                double env = AttackRelease(t, 0.002, maxT, 0.02) * Math.Exp(-t / tau);
                if (t > 0.002 && env < 0.0006) break;
                mix[start + s] += (float)(amp * pAmp[h] * env * Math.Sin(TwoPi * f * t));
            }
        }
        double strikeF = freq * 6.2;
        if (strikeF < SampleRate * 0.45)
        {
            int strike = Math.Min(total, (int)Math.Round(0.012 * SampleRate));
            for (int s = 0; s < strike; s++)
            {
                double t = s / (double)SampleRate;
                double env = (t < 0.0005 ? t / 0.0005 : 1.0) * Math.Exp(-t / 0.003);
                mix[start + s] += (float)(amp * 0.12 * env * Math.Sin(TwoPi * strikeF * t));
            }
        }
    }
    private static void AddJade(float[] mix, double startSec, double freq, float amp, double decaySec)
    {
        int start = SampleOffset(mix.Length, startSec);
        int total = mix.Length - start;
        if (total <= 0 || freq <= 0.0) return;
        double maxT = Math.Min(total / (double)SampleRate, decaySec * 6.0);
        int count = Math.Min(total, (int)Math.Round(maxT * SampleRate));
        double[] mult = { 1.0, 2.0, 3.0, 4.0, 5.0 };
        float[] pAmp = { 0.56f, 0.24f, 0.11f, 0.055f, 0.03f };
        double[] pDecay = { 1.0, 0.78, 0.60, 0.46, 0.34 };
        for (int h = 0; h < mult.Length; h++)
        {
            double f = freq * mult[h];
            if (f > SampleRate * 0.45) break;
            double tau = decaySec * pDecay[h];
            double phase = 0.0, inc = TwoPi * f / SampleRate;
            for (int s = 0; s < count; s++)
            {
                double t = s / (double)SampleRate;
                double env = AttackRelease(t, 0.003, maxT, 0.02) * Math.Exp(-t / tau);
                if (t > 0.003 && env < 0.0005) break;
                double vib = 1.0 + 0.0055 * Math.Sin(TwoPi * 5.5 * t + h * 0.7);
                phase += inc * vib;
                mix[start + s] += (float)(amp * pAmp[h] * env * Math.Sin(phase));
            }
        }
    }
    private static void AddWoodblock(float[] mix, double startSec, float amp)
    {
        int start = SampleOffset(mix.Length, startSec);
        int total = mix.Length - start;
        if (total <= 0) return;
        double maxT = Math.Min(total / (double)SampleRate, 0.45);
        int count = Math.Min(total, (int)Math.Round(maxT * SampleRate));
        double[] freqs = { 520.0, 780.0 };
        double[] weights = { 0.72, 0.28 };
        double[] decays = { 1.0, 0.82 };
        for (int h = 0; h < freqs.Length; h++)
        {
            double tau = 0.09 * decays[h];
            for (int s = 0; s < count; s++)
            {
                double t = s / (double)SampleRate;
                double env = AttackRelease(t, 0.0015, maxT, 0.01) * Math.Exp(-t / tau);
                if (t > 0.0015 && env < 0.0008) break;
                mix[start + s] += (float)(amp * weights[h] * env * Math.Sin(TwoPi * freqs[h] * t));
            }
        }
    }
    private static int SampleOffset(int length, double sec)
        => Math.Clamp((int)Math.Round(sec * SampleRate), 0, length);

    // =====================================================================
    //  混响 / 限幅 / 淡入淡出 / PCM WAV 封装
    // =====================================================================
    private static byte[] FinalizeWav(float[] mix)
    {
        int n = mix.Length;
        int d1 = (int)Math.Round(0.095 * SampleRate), d2 = (int)Math.Round(0.185 * SampleRate);
        float[] dry = (float[])mix.Clone();
        for (int i = d1; i < n; i++) mix[i] += dry[i - d1] * 0.28f;
        for (int i = d2; i < n; i++) mix[i] += dry[i - d2] * 0.16f;
        int fadeIn = (int)Math.Round(0.005 * SampleRate), fadeOut = (int)Math.Round(0.040 * SampleRate);
        byte[] wav = new byte[44 + n * 2];
        WriteHeader(wav, n * 2);
        for (int i = 0; i < n; i++)
        {
            float y = MathF.Tanh(mix[i] * 0.88f);
            if (i < fadeIn) y *= (float)i / fadeIn;
            int fromEnd = n - 1 - i;
            if (fromEnd < fadeOut) y *= (float)fromEnd / fadeOut;
            int v = Math.Clamp((int)MathF.Round(y * 32767f), short.MinValue, short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2, 2), (short)v);
        }
        return wav;
    }
    private static void WriteHeader(byte[] wav, int dataLen)
    {
        WriteAscii(wav, 0, "RIFF"); WriteAscii(wav, 8, "WAVE"); WriteAscii(wav, 12, "fmt ");
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), 36 + dataLen);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), SampleRate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), 16);
        WriteAscii(wav, 36, "data");
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), dataLen);
    }
    private static void WriteAscii(byte[] dst, int offset, string text)
    {
        for (int i = 0; i < text.Length; i++) dst[offset + i] = (byte)text[i];
    }
}
