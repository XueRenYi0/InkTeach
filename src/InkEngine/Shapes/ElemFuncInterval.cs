// [职责] 初等函数通用定义域区间 [x₁, x₂]：默认区间、区间内曲线高亮与最值标尺的纯数学求值，以及左右端点手柄反解与读数。
// [测试] --unittest ElemFuncInterval

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal struct IntervalExtrema
{
    public List<List<Vector2>> HighlightSegments;
    public Vector2 MinPoint;
    public Vector2 MaxPoint;
    public float MinX, MinY, MaxX, MaxY;
    public bool Valid;
}

internal static class ElemFuncInterval
{
    public const float MinGap = 0.15f;
    public const int SampleSteps = 160;
    public const float StepSnap = 0.5f;
    public const float StepSnapTolerance = 0.06f;

    private static float SnapHalf(float v)
    {
        if (!float.IsFinite(v)) return v;
        float snapped = MathF.Round(v / StepSnap) * StepSnap;
        return MathF.Abs(v - snapped) <= StepSnapTolerance + 1e-5f ? snapped : v;
    }

    /// <summary>按函数类型给默认闭区间（数学 x）；再按实际模型值收紧 / 裁剪。</summary>
    private static void DefaultInterval(Stroke s, out float a, out float b)
    {
        float k = ElemFuncGeometry.EffectiveParam(s);
        float p = ElemFuncGeometry.EffectiveParamB(s);
        switch (s.Kind)
        {
            case StrokeKind.Linear:
                a = -1.5f; b = 2.0f; break;
            case StrokeKind.Quadratic:
                a = p - 1.0f; b = p + 1.8f; break;
            case StrokeKind.CubicFunc:
                a = p - 1.5f; b = p + 1.5f; break;
            case StrokeKind.NormalDist:
                a = p - k; b = p + k; break;
            case StrokeKind.Reciprocal:
                if (k > 0f) { a = 0.6f; b = 2.5f; }
                else { a = -2.5f; b = -0.6f; }
                break;
            case StrokeKind.Exponential:
                a = -1.0f; b = 1.5f; break;
            case StrokeKind.Logarithmic:
                a = 0.5f; b = 2.5f; break;
            case StrokeKind.PowerFunc:
            {
                bool positiveSide = k < 0f || MathF.Abs(k - 0.5f) < 0.02f || MathF.Abs(k + 0.5f) < 0.02f;
                if (positiveSide) { a = 0.5f; b = 2.2f; }
                else { a = -1.0f; b = 2.0f; }
                break;
            }
            case StrokeKind.CheckFunc:
            {
                float a0 = ElemFuncGeometry.EffectiveParam(s);
                float b0 = MathF.Max(1e-4f, ElemFuncGeometry.EffectiveParamB(s));
                float x0 = MathF.Sqrt(b0 / MathF.Max(1e-4f, a0));
                a = MathF.Min(0.4f, MathF.Max(0.05f, x0 - 0.15f));
                b = MathF.Max(2.5f, x0 + 0.15f);
                break;
            }
            case StrokeKind.Wave:
            {
                float period = MathF.Tau / MathF.Max(ElemFuncWave.OmegaMin,
                    ElemFuncWave.EffectiveOmega(s));
                a = -period * 0.5f;
                b = period * 0.5f;
                break;
            }
            case StrokeKind.Sine:
            case StrokeKind.Cosine:
            {
                float period = MathF.Tau / MathF.Max(ElemFuncWave.OmegaMin,
                    ElemFuncGeometry.EffectiveParamB(s));
                a = 0f;
                b = period;
                break;
            }
            case StrokeKind.Tangent:
            {
                float period = MathF.PI / MathF.Max(ElemFuncWave.OmegaMin,
                    ElemFuncGeometry.EffectiveParamB(s));
                a = -0.35f * period;
                b = 0.35f * period;
                break;
            }
            default:
                a = -1.5f; b = 2.0f; break;
        }
    }

    /// <summary>区间端点夹取并保证 x₁ &lt; x₂ − 0.15；对数强制 x₁ ≥ 0.05。</summary>
    private static void Normalize(float a, float b, float minU, float maxU, bool log,
                                  out float x1, out float x2)
    {
        float minX = minU;
        float maxX = maxU;
        if (log) minX = MathF.Max(0.05f, minU);
        if (!(maxX > minX + MinGap))
        {
            if (log) { minX = 0.05f; maxX = MathF.Max(minX + MinGap, maxX); }
            else { maxX = minX + MinGap; }
        }
        if (a > b) (a, b) = (b, a);
        x1 = Math.Clamp(float.IsFinite(a) ? a : minX, minX, maxX);
        x2 = Math.Clamp(float.IsFinite(b) ? b : maxX, minX, maxX);
        if (x1 > x2 - MinGap)
        {
            x1 = MathF.Max(minX, x2 - MinGap);
            if (x1 > x2 - MinGap) x2 = MathF.Min(maxX, x1 + MinGap);
        }
        if (x2 < x1 + MinGap) x2 = MathF.Min(maxX, x1 + MinGap);
        if (x1 > x2 - MinGap) x1 = MathF.Max(minX, x2 - MinGap);
    }

    /// <summary>有效定义域闭区间（数学 x）。未设置（NaN）时按函数给默认区间并裁剪在 [-maxU, maxU]。</summary>
    public static void EffectiveInterval(Stroke s, out float x1, out float x2)
    {
        x1 = -1.5f; x2 = 2.0f;
        if (s == null || s.Points.Count < 2) return;
        ElemFuncGeometry.LocalFrame4(s, out _, out _, out float minU, out float maxU, out _, out _);
        if (!(maxU > 1e-4f)) return;
        if (s.Kind == StrokeKind.CustomFunc)
        {
            ElemFuncCustom.DefaultInterval(s, minU, maxU, out float cDefA, out float cDefB);
            float ca = float.IsFinite(s.FuncIntervalA) ? s.FuncIntervalA : cDefA;
            float cb = float.IsFinite(s.FuncIntervalB) ? s.FuncIntervalB : cDefB;
            Normalize(ca, cb, minU, maxU, false, out x1, out x2);
            return;
        }
        DefaultInterval(s, out float defA, out float defB);
        float a = float.IsFinite(s.FuncIntervalA) ? s.FuncIntervalA : defA;
        float b = float.IsFinite(s.FuncIntervalB) ? s.FuncIntervalB : defB;
        Normalize(a, b, minU, maxU, s.Kind == StrokeKind.Logarithmic, out x1, out x2);
    }

    /// <summary>函数在数学 x 处的值（不在定义域内返回 NaN）。与 ElemFuncGeometry 的采样域保持同一口径。</summary>
    public static float EvalAt(Stroke s, float x)
    {
        if (s == null || !float.IsFinite(x)) return float.NaN;
        if (ElemFuncTransform.IsActive(s)) return ElemFuncTransform.Evaluate(s, x);
        switch (s.Kind)
        {
            case StrokeKind.Linear:
            {
                float k = ElemFuncGeometry.EffectiveParam(s);
                float b = ElemFuncGeometry.EffectiveParamB(s);
                return k * x + b;
            }
            case StrokeKind.Quadratic:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float h = ElemFuncGeometry.EffectiveParamB(s);
                float k = ElemFuncGeometry.EffectiveParamC(s);
                float d = x - h;
                return a * d * d + k;
            }
            case StrokeKind.CubicFunc:
                return ElemFuncCubic.ValueAt(s, x);
            case StrokeKind.NormalDist:
                return ElemFuncNormal.VisualValue(s, x);
            case StrokeKind.CustomFunc:
                return ElemFuncCustom.Eval(s, x);
            case StrokeKind.Reciprocal:
                return MathF.Abs(x) < 1e-6f ? float.NaN : ElemFuncGeometry.EffectiveParam(s) / x;
            case StrokeKind.Exponential:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                if (MathF.Abs(a - 1f) < 1e-4f) return float.NaN;
                return MathF.Pow(a, x);
            }
            case StrokeKind.Logarithmic:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                if (x <= 0f || MathF.Abs(a - 1f) < 1e-4f) return float.NaN;
                return MathF.Log(x) / MathF.Log(a);
            }
            case StrokeKind.PowerFunc:
                return EvalPower(x, ElemFuncGeometry.EffectiveParam(s));
            case StrokeKind.CheckFunc:
            {
                if (MathF.Abs(x) < 1e-6f) return float.NaN;
                float a = ElemFuncGeometry.EffectiveParam(s);
                float b = ElemFuncGeometry.EffectiveParamB(s);
                return a * x + b / x;
            }
            case StrokeKind.Wave:
                return ElemFuncWave.ValueAt(ElemFuncWave.EffectiveA(s),
                    ElemFuncWave.EffectiveOmega(s), ElemFuncWave.EffectivePhi(s),
                    ElemFuncWave.EffectiveB(s), x);
            case StrokeKind.Sine:
                return ElemFuncTrig.ValueAt(StrokeKind.Sine, ElemFuncGeometry.EffectiveParam(s),
                    ElemFuncGeometry.EffectiveParamB(s), x);
            case StrokeKind.Cosine:
                return ElemFuncTrig.ValueAt(StrokeKind.Cosine, ElemFuncGeometry.EffectiveParam(s),
                    ElemFuncGeometry.EffectiveParamB(s), x);
            case StrokeKind.Tangent:
            {
                float omega = ElemFuncGeometry.EffectiveParamB(s);
                float phase = omega * x;
                if (MathF.Abs(MathF.Cos(phase)) < 1e-4f) return float.NaN;
                return ElemFuncTrig.ValueAt(StrokeKind.Tangent, ElemFuncGeometry.EffectiveParam(s),
                    omega, x);
            }
            default:
                return float.NaN;
        }
    }

    private static float EvalPower(float x, float alpha)
    {
        if (MathF.Abs(alpha) < 0.02f) return 1f;
        if (MathF.Abs(alpha - 1f / 3f) < 0.02f)
            return x < 0f ? -MathF.Pow(-x, 1f / 3f) : MathF.Pow(x, 1f / 3f);
        if (MathF.Abs(alpha - 0.5f) < 0.02f)
            return x < 0f ? float.NaN : MathF.Sqrt(x);
        if (MathF.Abs(alpha + 0.5f) < 0.02f)
            return x <= 0f ? float.NaN : 1f / MathF.Sqrt(x);
        int rounded = (int)MathF.Round(alpha);
        if (MathF.Abs(alpha - rounded) < 0.02f)
        {
            if (rounded == 0) return 1f;
            float r = 1f;
            int n = Math.Abs(rounded);
            for (int i = 0; i < n; i++) r *= x;
            return rounded < 0 ? (MathF.Abs(r) < 1e-12f ? float.NaN : 1f / r) : r;
        }
        if (alpha < 0f && x <= 0f) return float.NaN;
        if (x < 0f) return float.NaN;
        float v = MathF.Pow(x, alpha);
        return float.IsFinite(v) ? v : float.NaN;
    }

    private static List<float> CandidateXs(Stroke s, float x1, float x2)
    {
        int steps = SampleSteps;
        bool periodic = s.Kind == StrokeKind.Wave || ElemFuncTrig.IsKind(s.Kind);
        if (s.Kind == StrokeKind.CustomFunc) steps = 240;
        if (periodic)
        {
            float omega0 = ElemFuncGeometry.EffectiveParamB(s);
            float cycles = (x2 - x1) * omega0 / (s.Kind == StrokeKind.Tangent
                ? MathF.PI : MathF.Tau);
            int need = (int)MathF.Ceiling(cycles * 64f);
            steps = Math.Clamp(need, SampleSteps, 520);
        }
        var xs = new List<float>(steps + 16);
        if (!(x2 > x1)) return xs;
        for (int i = 0; i <= steps; i++) xs.Add(x1 + (x2 - x1) * i / (float)steps);
        void AddCandidate(float x)
        {
            if (!float.IsFinite(x) || x < x1 || x > x2) return;
            for (int i = 0; i < xs.Count; i++)
                if (MathF.Abs(xs[i] - x) <= 1e-5f) return;
            xs.Add(x);
        }
        if (s.Kind == StrokeKind.Quadratic)
            AddCandidate(ElemFuncGeometry.EffectiveParamB(s));
        else if (s.Kind == StrokeKind.CubicFunc)
        {
            float a = ElemFuncGeometry.EffectiveParam(s);
            float h = ElemFuncGeometry.EffectiveParamB(s);
            float p = ElemFuncGeometry.EffectiveParamD(s);
            AddCandidate(h);
            if (ElemFuncCubic.TryExtremaX(a, h, p, out float xl, out float xr))
            {
                AddCandidate(xl);
                AddCandidate(xr);
            }
        }
        else if (s.Kind == StrokeKind.NormalDist)
        {
            float mu = ElemFuncGeometry.EffectiveParamB(s);
            float sigma = ElemFuncGeometry.EffectiveParam(s);
            AddCandidate(mu);
            AddCandidate(mu - sigma);
            AddCandidate(mu + sigma);
        }
        else if (s.Kind == StrokeKind.CheckFunc)
        {
            float a = ElemFuncGeometry.EffectiveParam(s);
            float b = MathF.Max(1e-4f, ElemFuncGeometry.EffectiveParamB(s));
            float x0 = MathF.Sqrt(b / MathF.Max(1e-4f, a));
            AddCandidate(x0); AddCandidate(-x0);
        }
        else if (s.Kind == StrokeKind.PowerFunc)
            AddCandidate(0f);
        else if (s.Kind == StrokeKind.Wave)
        {
            // 精确最值点 cos(ωx + φ) = 0 → x = (π/2 + kπ - φ) / ω。
            float omega = ElemFuncWave.EffectiveOmega(s);
            float phi = ElemFuncWave.EffectivePhi(s);
            int k0 = (int)MathF.Ceiling((omega * x1 + phi - MathF.PI * 0.5f) / MathF.PI - 1e-4f);
            int k1 = (int)MathF.Floor((omega * x2 + phi - MathF.PI * 0.5f) / MathF.PI + 1e-4f);
            for (int k = k0; k <= k1 && k - k0 < 600; k++)
                AddCandidate((MathF.PI * 0.5f + k * MathF.PI - phi) / omega);
        }
        else if (s.Kind is StrokeKind.Sine or StrokeKind.Cosine)
        {
            // 精确最值点：sin/cos 极值在 x = kπ/(2ω)。
            float omega = ElemFuncGeometry.EffectiveParamB(s);
            int k0 = (int)MathF.Ceiling(2f * omega * x1 / MathF.PI - 1e-4f);
            int k1 = (int)MathF.Floor(2f * omega * x2 / MathF.PI + 1e-4f);
            for (int k = k0; k <= k1 && k - k0 < 1200; k++)
                AddCandidate(k * MathF.PI / (2f * omega));
        }
        else if (s.Kind == StrokeKind.Tangent)
        {
            // 正切各支单调：补上竖直渐近线位置用于断开，避免跨渐近线连线。
            float omega = ElemFuncGeometry.EffectiveParamB(s);
            int k0 = (int)MathF.Ceiling(omega * x1 / MathF.PI - 0.5f);
            int k1 = (int)MathF.Floor(omega * x2 / MathF.PI - 0.5f);
            for (int k = k0; k <= k1 && k - k0 < 300; k++)
                AddCandidate((k + 0.5f) * MathF.PI / omega);
        }
        if (ElemFuncTransform.IsActive(s))
        {
            var cuts = new List<float>(12);
            ElemFuncTransform.CollectCriticalCuts(s, x1, x2, cuts);
            for (int i = 0; i < cuts.Count; i++) AddCandidate(cuts[i]);
        }
        AddCandidate(x1); AddCandidate(x2);
        xs.Sort();
        return xs;
    }

    /// <summary>区间 [x1, x2] 内高亮曲线段与最大 / 最小点（全部落在局部框内）。</summary>
    public static void EvaluateExtrema(Stroke s, float x1, float x2, out IntervalExtrema res)
    {
        var result = new IntervalExtrema
        {
            HighlightSegments = new List<List<Vector2>>(),
            MinPoint = Vector2.Zero, MaxPoint = Vector2.Zero,
            MinX = 0f, MinY = 0f, MaxX = 0f, MaxY = 0f, Valid = false,
        };
        res = result;
        if (s == null || s.Points.Count < 2 || !(x2 > x1)) return;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float lo = MathF.Max(x1, minU);
        float hi = MathF.Min(x2, maxU);
        if (!(hi > lo)) return;

        var xs = CandidateXs(s, lo, hi);
        var current = new List<Vector2>();
        bool haveMin = false, haveMax = false;
        float minY = 0f, maxY = 0f, minX = 0f, maxX = 0f;
        bool poleKind = s.Kind is StrokeKind.Reciprocal or StrokeKind.CheckFunc;
        bool tangent = s.Kind == StrokeKind.Tangent;
        float tanOmega = tangent ? ElemFuncGeometry.EffectiveParamB(s) : 0f;
        bool customKind = s.Kind == StrokeKind.CustomFunc;
        bool havePrevCustom = false;
        float prevCustomY = 0f;
        float prevCustomX = 0f;

        void Flush()
        {
            if (current.Count >= 2)
                result.HighlightSegments.Add(new List<Vector2>(current));
            current.Clear();
        }

        float prevX = float.NaN;
        for (int i = 0; i < xs.Count; i++)
        {
            float x = xs[i];
            float y = EvalAt(s, x);
            bool valid = float.IsFinite(y) && y >= minV - 1e-4f && y <= maxV + 1e-4f
                         && x >= minU - 1e-4f && x <= maxU + 1e-4f;
            if (tangent && !float.IsNaN(prevX)
                && MathF.Floor((prevX * tanOmega + MathF.PI * 0.5f) / MathF.PI)
                   != MathF.Floor((x * tanOmega + MathF.PI * 0.5f) / MathF.PI))
            {
                Flush();
                prevX = float.NaN;
            }
            if (!valid)
            {
                Flush();
                prevX = x;
                havePrevCustom = false;
                continue;
            }
            if (customKind && havePrevCustom
                && ElemFuncCustom.IsBreakBetween(s, prevCustomX, prevCustomY, x, y, minV, maxV))
            {
                Flush();
                prevX = x;
            }
            if (poleKind && !float.IsNaN(prevX) && (prevX < 0f) != (x < 0f))
                Flush();
            var local = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x, y);
            current.Add(local);
            if (customKind) { prevCustomX = x; prevCustomY = y; havePrevCustom = true; }
            if (!haveMin || y < minY) { minY = y; minX = x; haveMin = true; }
            if (!haveMax || y > maxY) { maxY = y; maxX = x; haveMax = true; }
            prevX = x;
        }
        Flush();
        if (!haveMin || !haveMax || result.HighlightSegments.Count == 0) return;
        result.MinX = minX; result.MinY = minY; result.MaxX = maxX; result.MaxY = maxY;
        result.MinPoint = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, minX, minY);
        result.MaxPoint = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, maxX, maxY);
        result.Valid = true;
        res = result;
    }

    /// <summary>左右边界手柄局部位置：落在 x 轴上 (x₁, 0) / (x₂, 0)。</summary>
    public static Vector2 HandleLocal(Stroke s, bool isA)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        EffectiveInterval(s, out float x1, out float x2);
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, isA ? x1 : x2, 0f);
    }

    /// <summary>拖动边界手柄：只改对应端点，保持 x₁ &lt; x₂ − 0.15；靠近 0.5 步长容差 0.06 轻吸附。</summary>
    public static float EndpointFromLocal(Stroke s, Vector2 local, bool isA, bool snap = true)
    {
        if (s == null || s.Points.Count < 2) return 0f;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out _, out _);
        EffectiveInterval(s, out float x1, out float x2);
        float minX = s.Kind == StrokeKind.Logarithmic ? MathF.Max(0.05f, minU) : minU;
        float maxX = maxU;
        float x = (local.X - o.X) / MathF.Max(unit, 1e-4f);
        if (snap)
            x = s.Kind == StrokeKind.NormalDist ? MathF.Round(x * 10f) * 0.1f : SnapHalf(x);
        if (isA)
        {
            float hi = MathF.Max(minX, x2 - MinGap);
            return Math.Clamp(x, minX, MathF.Min(hi, maxX));
        }
        float lo = MathF.Min(maxX, x1 + MinGap);
        return Math.Clamp(x, MathF.Max(lo, minX), maxX);
    }

    public static void PreviewInterval(Stroke s, float previewA, float previewB, out float x1, out float x2)
    {
        EffectiveInterval(s, out x1, out x2);
        if (!float.IsNaN(previewA)) x1 = previewA;
        if (!float.IsNaN(previewB)) x2 = previewB;
    }

    public static string FormatReadout(bool isA, float value)
    {
        float v = MathF.Round(value, 3);
        if (v == 0f) v = 0f;
        string num = v.ToString("0.##", CultureInfo.InvariantCulture);
        return (isA ? "x₁ = " : "x₂ = ") + num;
    }
}
