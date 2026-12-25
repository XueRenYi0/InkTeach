// [职责] 正弦型函数 y = A sin(ωx + φ) + B（StrokeKind.Wave）纯数学：参数有效值、四向窗口加密采样与上下精确裁剪、原图 y = sin x 残影采样、五点作图关键点、双数学手柄反解/读数与规范解析式。
// [测试] --unittest ElemFuncWave / ElemFunc

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

/// <summary>五点作图法单个关键点：数学坐标、局部坐标与坐标标签。</summary>
internal readonly struct WaveFivePoint
{
    public readonly float U;
    public readonly float V;
    public readonly Vector2 Local;
    public readonly string Label;

    public WaveFivePoint(float u, float v, Vector2 local, string label)
    {
        U = u; V = v; Local = local; Label = label;
    }
}

internal static class ElemFuncWave
{
    public const float AMin = -4f;
    public const float AMax = 4f;
    public const float AGap = 0.15f;
    public const float OmegaMin = 0.25f;
    public const float OmegaMax = 4f;
    public const float PhiMin = -MathF.PI;
    public const float PhiMax = MathF.PI;
    public const float BMin = -4f;
    public const float BMax = 4f;
    public const float DefaultA = 1f;
    public const float DefaultOmega = 1f;
    public const float DefaultPhi = 0f;
    public const float DefaultB = 0f;
    public const float StepSnap = 0.5f;
    public const float StepSnapTolerance = 0.06f;
    public const float ClassicPhiSnapTolerance = 0.09f;
    public const int PointsPerCycle = 64;
    public const int MaxPoints = 520;

    /// <summary>经典初相角（弧度），用于轻吸附与胶囊/解析式漂亮显示。</summary>
    public static readonly float[] ClassicPhis =
    {
        -MathF.PI, -5f * MathF.PI / 6f, -3f * MathF.PI / 4f, -2f * MathF.PI / 3f,
        -MathF.PI / 2f, -MathF.PI / 3f, -MathF.PI / 4f, -MathF.PI / 6f,
        0f,
        MathF.PI / 6f, MathF.PI / 4f, MathF.PI / 3f, MathF.PI / 2f,
        2f * MathF.PI / 3f, 3f * MathF.PI / 4f, 5f * MathF.PI / 6f, MathF.PI,
    };

    private static readonly string[] ClassicPhiLabels =
    {
        "-π", "-5π/6", "-3π/4", "-2π/3", "-π/2", "-π/3", "-π/4", "-π/6",
        "0",
        "π/6", "π/4", "π/3", "π/2", "2π/3", "3π/4", "5π/6", "π",
    };

    /// <summary>ω 的经典轻吸附档位。</summary>
    public static readonly float[] ClassicOmegas = { 0.5f, 1f, 2f, 3f };

    // ---- 参数有效值 -----------------------------------------------------------

    public static float EffectiveA(StrokeKind kind, float raw)
    {
        float a = float.IsFinite(raw) ? raw : DefaultA;
        a = Math.Clamp(a, AMin, AMax);
        if (MathF.Abs(a) < AGap) a = (a < 0f ? -1f : 1f) * AGap;
        return a;
    }

    public static float EffectiveOmega(StrokeKind kind, float raw)
    {
        float w = float.IsFinite(raw) ? raw : DefaultOmega;
        return Math.Clamp(w, OmegaMin, OmegaMax);
    }

    public static float EffectivePhi(StrokeKind kind, float raw)
    {
        float p = float.IsFinite(raw) ? raw : DefaultPhi;
        return Math.Clamp(p, PhiMin, PhiMax);
    }

    public static float EffectiveB(StrokeKind kind, float raw)
    {
        float b = float.IsFinite(raw) ? raw : DefaultB;
        return Math.Clamp(b, BMin, BMax);
    }

    public static float EffectiveA(Stroke s)
        => s == null ? DefaultA : EffectiveA(StrokeKind.Wave, s.FuncParam);
    public static float EffectiveOmega(Stroke s)
        => s == null ? DefaultOmega : EffectiveOmega(StrokeKind.Wave, s.FuncParamB);
    public static float EffectivePhi(Stroke s)
        => s == null ? DefaultPhi : EffectivePhi(StrokeKind.Wave, s.FuncParamC);
    public static float EffectiveB(Stroke s)
        => s == null ? DefaultB : EffectiveB(StrokeKind.Wave, s.FuncParamD);

    /// <summary>把角度折回 [-π, π]（保持端点符号：-π 不进位成 π）。</summary>
    public static float WrapPi(float value)
    {
        if (!float.IsFinite(value)) return 0f;
        float tau = MathF.Tau;
        while (value > MathF.PI) value -= tau;
        while (value < -MathF.PI) value += tau;
        return value;
    }

    public static float SnapHalf(float v)
    {
        if (!float.IsFinite(v)) return v;
        float snapped = MathF.Round(v / StepSnap) * StepSnap;
        return MathF.Abs(v - snapped) <= StepSnapTolerance + 1e-5f ? snapped : v;
    }

    public static float SnapClassicPhi(float phi)
    {
        if (!float.IsFinite(phi)) return 0f;
        phi = WrapPi(phi);
        float best = phi;
        float bestD = ClassicPhiSnapTolerance;
        for (int i = 0; i < ClassicPhis.Length; i++)
        {
            float d = MathF.Abs(phi - ClassicPhis[i]);
            if (d < bestD) { bestD = d; best = ClassicPhis[i]; }
        }
        return best;
    }

    public static float SnapClassicOmega(float omega)
    {
        if (!float.IsFinite(omega)) return DefaultOmega;
        float best = omega;
        float bestD = StepSnapTolerance + 1e-5f;
        for (int i = 0; i < ClassicOmegas.Length; i++)
        {
            float d = MathF.Abs(omega - ClassicOmegas[i]);
            if (d < bestD) { bestD = d; best = ClassicOmegas[i]; }
        }
        return best;
    }

    public static float ValueAt(float a, float omega, float phi, float b, float u)
        => a * MathF.Sin(omega * u + phi) + b;

    public static float ValueAt(Stroke s, float u)
        => s == null ? 0f : ValueAt(EffectiveA(s), EffectiveOmega(s), EffectivePhi(s), EffectiveB(s), u);

    // ---- 采样与严格裁剪 -------------------------------------------------------

    /// <summary>
    /// 在当前四向窗口 [minU,maxU]×[minV,maxV] 上加密采样正弦型曲线；
    /// 超出上下边界时与边界精确线性插值求交并断开为独立折线段，总点数不超过 520。
    /// </summary>
    public static void SampleWave(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float a, float omega, float phi, float b,
        List<List<Vector2>> result)
    {
        if (result == null || !(maxU > minU) || !(maxV > minV)) return;
        float width = maxU - minU;
        float cycles = width * omega / MathF.Tau;
        int basePoints = Math.Clamp((int)MathF.Ceiling(cycles * PointsPerCycle) + 1,
                                    PointsPerCycle + 1, MaxPoints);
        var built = BuildClipped(o, unit, minU, maxU, minV, maxV, a, omega, phi, b, basePoints);
        for (int attempt = 0; attempt < 4 && CountPoints(built) > MaxPoints; attempt++)
        {
            int overflow = CountPoints(built) - MaxPoints;
            int reduce = Math.Max(1, overflow);
            basePoints = Math.Max(PointsPerCycle + 1, basePoints - reduce);
            built = BuildClipped(o, unit, minU, maxU, minV, maxV, a, omega, phi, b, basePoints);
        }
        if (CountPoints(built) > MaxPoints) TrimToMaxPoints(built, MaxPoints);
        result.AddRange(built);
    }

    private static void TrimToMaxPoints(List<List<Vector2>> branches, int max)
    {
        int total = CountPoints(branches);
        while (total > max)
        {
            int best = -1, bestCount = 2;
            for (int i = 0; i < branches.Count; i++)
            {
                if (branches[i].Count > bestCount) { bestCount = branches[i].Count; best = i; }
            }
            if (best < 0) break;
            branches[best].RemoveAt(branches[best].Count / 2);
            total--;
        }
    }

    /// <summary>原图 y = sin x 在同一四向窗口上的残影折线（参数变化时原地不动）。</summary>
    public static List<List<Vector2>> OriginalSinPolylines(Stroke s)
    {
        var result = new List<List<Vector2>>();
        if (s == null || s.Points.Count < 2) return result;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        SampleWave(o, unit, minU, maxU, minV, maxV, 1f, 1f, 0f, 0f, result);
        return result;
    }

    /// <summary>正弦型辅助外接：原图残影 + 五点标注点（都计入脏区/导出范围）。</summary>
    public static void AddAuxBounds(ref RectF r, Stroke s)
    {
        if (s == null) return;
        if (s.FuncShowInverse)
        {
            foreach (var line in OriginalSinPolylines(s))
                foreach (var q in line) r.Add(q.X, q.Y);
        }
        if (s.FocusTriangle)
        {
            float dr = ElemFuncGeometry.KeyDotRadius;
            foreach (var fp in FivePointsLocal(s))
            {
                r.Add(fp.Local.X - dr, fp.Local.Y - dr);
                r.Add(fp.Local.X + dr, fp.Local.Y + dr);
            }
        }
    }

    private static List<List<Vector2>> BuildClipped(Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV,
        float a, float omega, float phi, float b, int basePoints)
    {
        var result = new List<List<Vector2>>();
        int n = Math.Max(2, basePoints);
        float width = maxU - minU;
        float prevU = minU;
        float prevV = ValueAt(a, omega, phi, b, prevU);
        bool prevIn = prevV >= minV && prevV <= maxV;
        List<Vector2> cur = null;
        if (prevIn)
        {
            cur = new List<Vector2>(Math.Min(n, MaxPoints) + 4)
            {
                ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, prevU, prevV),
            };
        }
        for (int i = 1; i < n; i++)
        {
            float u = minU + width * i / (n - 1);
            float v = ValueAt(a, omega, phi, b, u);
            bool inside = v >= minV && v <= maxV;
            if (inside)
            {
                if (!prevIn)
                {
                    float bound = prevV < minV ? minV : maxV;
                    cur = new List<Vector2>(Math.Min(n, MaxPoints) + 4);
                    var hit = MakeHit(o, unit, minU, maxU, minV, maxV, prevU, prevV, u, v, bound);
                    cur.Add(hit);
                    cur.Add(ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v));
                }
                else
                {
                    cur ??= new List<Vector2>(Math.Min(n, MaxPoints) + 4);
                    cur.Add(ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v));
                }
            }
            else if (prevIn)
            {
                float bound = v > maxV ? maxV : minV;
                var hit = MakeHit(o, unit, minU, maxU, minV, maxV, prevU, prevV, u, v, bound);
                cur ??= new List<Vector2>();
                cur.Add(hit);
                AddBranch(result, cur);
                cur = null;
            }
            prevU = u;
            prevV = v;
            prevIn = inside;
        }
        AddBranch(result, cur);
        return result;
    }

    private static Vector2 MakeHit(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float prevU, float prevV, float u, float v, float bound)
    {
        float dv = v - prevV;
        float t = MathF.Abs(dv) > 1e-9f ? Math.Clamp((bound - prevV) / dv, 0f, 1f) : 0f;
        float hitU = prevU + (u - prevU) * t;
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, hitU, bound);
    }

    private static void AddBranch(List<List<Vector2>> result, List<Vector2> pts)
    {
        if (pts != null && pts.Count >= 2) result.Add(pts);
    }

    private static int CountPoints(List<List<Vector2>> branches)
    {
        int n = 0;
        for (int i = 0; i < branches.Count; i++) n += branches[i].Count;
        return n;
    }

    // ---- 五点作图关键点 -------------------------------------------------------

    /// <summary>主周期起点 x₀ = -φ/ω，若落出窗口则平移整数倍周期 2π/ω 落回窗口内。</summary>
    public static float CycleStartInWindow(Stroke s, float minU, float maxU)
    {
        float omega = EffectiveOmega(s);
        float period = MathF.Tau / omega;
        float raw = -EffectivePhi(s) / omega;
        if (raw >= minU - 1e-4f && raw <= maxU + 1e-4f) return raw;
        float k = MathF.Ceiling((minU - raw) / period - 1e-5f);
        float x0 = raw + k * period;
        if (x0 <= maxU + 1e-4f) return x0;
        float center = (minU + maxU) * 0.5f;
        float nearK = MathF.Round((center - raw) / period);
        x0 = raw + nearK * period;
        if (x0 < minU - 1e-4f || x0 > maxU + 1e-4f)
            x0 = Math.Clamp(x0, minU, maxU);
        return x0;
    }

    /// <summary>五点作图关键点 x₀ + k·π/(2ω)（k=0..4），过滤出框内点并附坐标标签。</summary>
    public static List<WaveFivePoint> FivePointsLocal(Stroke s)
    {
        var list = new List<WaveFivePoint>(5);
        if (s == null || s.Points.Count < 2) return list;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float omega = EffectiveOmega(s);
        float phi = EffectivePhi(s);
        float a = EffectiveA(s);
        float b = EffectiveB(s);
        float x0 = CycleStartInWindow(s, minU, maxU);
        for (int k = 0; k < 5; k++)
        {
            float u = x0 + k * MathF.PI / (2f * omega);
            float v = ValueAt(a, omega, phi, b, u);
            if (!float.IsFinite(u) || !float.IsFinite(v)) continue;
            if (u < minU - 1e-3f || u > maxU + 1e-3f) continue;
            if (v < minV - 1e-3f || v > maxV + 1e-3f) continue;
            var local = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
            list.Add(new WaveFivePoint(u, v, local, FormatPointLabel(u, v)));
        }
        return list;
    }

    // ---- 双数学手柄 -----------------------------------------------------------

    /// <summary>平衡/初相手柄（FuncParam2）局部位置：(x₀, B)。</summary>
    public static Vector2 EquilibriumHandleLocal(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float x0 = CycleStartInWindow(s, minU, maxU);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x0, EffectiveB(s));
    }

    /// <summary>波峰手柄（FuncParam）局部位置：(x₀ + π/(2ω), B + A)；超框时按同相位可见极值点夹取。</summary>
    public static Vector2 PeakHandleLocal(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float omega = EffectiveOmega(s);
        float a = EffectiveA(s);
        float b = EffectiveB(s);
        float x0 = CycleStartInWindow(s, minU, maxU);
        float period = MathF.Tau / omega;
        float idealU = x0 + MathF.PI / (2f * omega);
        float targetU = Math.Clamp(idealU, minU, maxU);
        float k = MathF.Round((targetU - idealU) / period);
        float u = idealU + k * period;
        if (u < minU - 1e-4f || u > maxU + 1e-4f)
            u = targetU;
        float v = Math.Clamp(b + a, minV, maxV);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
    }

    /// <summary>拖平衡/初相手柄：左右改 φ = WrapPi(-ωu)（经典角轻吸附），上下改 B（0.5 步长轻吸附）。</summary>
    public static void EquilibriumFromLocal(Stroke s, Vector2 local, bool snap,
        out float newPhi, out float newB)
    {
        newPhi = DefaultPhi;
        newB = DefaultB;
        if (s == null || s.Points.Count < 2) return;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        float inv = 1f / MathF.Max(unit, 1e-4f);
        float u = (local.X - o.X) * inv;
        float v = -(local.Y - o.Y) * inv;
        float omega = EffectiveOmega(s);
        float phi = WrapPi(-omega * u);
        if (snap) phi = SnapClassicPhi(phi);
        newPhi = EffectivePhi(StrokeKind.Wave, phi);
        if (snap) v = SnapHalf(v);
        newB = EffectiveB(StrokeKind.Wave, v);
    }

    /// <summary>拖波峰手柄：上下改 A = v - B（避开 |A|&lt;0.15、0.5 步长轻吸附），左右改 ω（经典档轻吸附）。</summary>
    public static float PeakFromLocal(Stroke s, Vector2 local, bool snap, out float newOmega)
    {
        newOmega = DefaultOmega;
        if (s == null || s.Points.Count < 2) return DefaultA;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out _, out _);
        float inv = 1f / MathF.Max(unit, 1e-4f);
        float u = (local.X - o.X) * inv;
        float v = -(local.Y - o.Y) * inv;
        float b = EffectiveB(s);
        float rawA = v - b;
        if (snap) rawA = SnapHalf(rawA);
        float a = EffectiveA(StrokeKind.Wave, rawA);
        float x0 = CycleStartInWindow(s, minU, maxU);
        float dx = MathF.Max(0.15f, u - x0);
        float omega = MathF.PI / (2f * dx);
        if (snap) omega = SnapClassicOmega(omega);
        newOmega = EffectiveOmega(StrokeKind.Wave, omega);
        return a;
    }

    // ---- 读数与规范解析式 ------------------------------------------------------

    private static string Num(float v, string fmt = "0.###")
    {
        if (fmt == "F1")
        {
            if (MathF.Abs(v) < 0.05f) v = 0f;
            return v.ToString(fmt, CultureInfo.InvariantCulture);
        }
        if (MathF.Abs(v) < 5e-4f) return "0";
        return v.ToString(fmt, CultureInfo.InvariantCulture);
    }

    public static string FormatClassicPhi(float phi)
    {
        phi = WrapPi(phi);
        for (int i = 0; i < ClassicPhis.Length; i++)
            if (MathF.Abs(phi - ClassicPhis[i]) <= 0.02f) return ClassicPhiLabels[i];
        return Num(phi);
    }

    public static string FormatPhaseReadout(float phi, float b)
    {
        float p = EffectivePhi(StrokeKind.Wave, phi);
        float bv = EffectiveB(StrokeKind.Wave, b);
        return "φ = " + FormatClassicPhi(p) + ", B = " + Num(bv, "F1");
    }

    public static string FormatPeakReadout(float a, float omega)
    {
        float av = EffectiveA(StrokeKind.Wave, a);
        float w = EffectiveOmega(StrokeKind.Wave, omega);
        return "A = " + Num(av, "F1") + ", ω = " + Num(w, "F1");
    }

    public static string FormatPointLabel(float u, float v)
        => "(" + Num(u) + ", " + Num(v) + ")";

    public static string FormatFormula(Stroke s)
        => s == null ? "" : FormatFormula(StrokeKind.Wave, s.FuncParam, s.FuncParamB,
            s.FuncParamC, s.FuncParamD);

    public static string FormatFormula(StrokeKind kind, float rawA, float rawOmega,
        float rawPhi, float rawB)
    {
        float a = EffectiveA(kind, rawA);
        float omega = EffectiveOmega(kind, rawOmega);
        float phi = EffectivePhi(kind, rawPhi);
        float b = EffectiveB(kind, rawB);
        string lead = MathF.Abs(a - 1f) < 1e-4f ? ""
                    : MathF.Abs(a + 1f) < 1e-4f ? "-"
                    : Num(a);
        bool bareX = MathF.Abs(omega - 1f) < 1e-4f;
        bool noPhi = MathF.Abs(phi) < 5e-4f;
        string inner = bareX ? "x" : Num(omega) + "x";
        if (!noPhi)
        {
            string ph = FormatClassicPhi(MathF.Abs(phi));
            inner += phi > 0f ? " + " + ph : " - " + ph;
        }
        string body = bareX && noPhi ? "sin x" : "sin(" + inner + ")";
        string res = "y = " + lead + body;
        if (MathF.Abs(b) >= 5e-4f)
            res += b > 0f ? " + " + Num(b) : " - " + Num(-b);
        return res;
    }
}
