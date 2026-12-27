// [职责] 初等 / 三角 / 自定义函数通用图像变换：f(ω(x−h))、A·f+k、关于轴翻折、整体/横坐标绝对值、原图残影、锐利折点精确采样、动切线导数与解析式包装。
// [测试] --unittest FuncTransform / --conicpaneltest

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal static class ElemFuncTransform
{
    public const byte MaskAbsOuter = 1;
    public const byte MaskAbsInner = 2;
    public const byte MaskFlipXAxis = 4;
    public const byte MaskFlipYAxis = 8;

    public const float ScaleHalf = 0.5f;
    public const float ScaleOne = 1f;
    public const float ScaleTwo = 2f;
    public const float ScaleThree = 3f;
    public const float MinScale = 0.05f;
    public const float ShiftStep = 1f;

    private const float ValueEps = 5e-4f;
    private const int RootIterations = 24;
    private const int AdaptiveMaxDepth = 4;
    private const float AdaptiveErrorPx = 0.45f;

    private readonly struct Sample
    {
        public readonly float X, Y1, YF;
        public Sample(float x, float y1, float yf) { X = x; Y1 = y1; YF = yf; }
    }

    /// <summary>支持通用图像变换的 13 类函数；正态分布保持原样不接入。</summary>
    public static bool Supports(StrokeKind kind)
        => kind is StrokeKind.Reciprocal or StrokeKind.Exponential or StrokeKind.Logarithmic
            or StrokeKind.PowerFunc or StrokeKind.Linear or StrokeKind.Quadratic
            or StrokeKind.CubicFunc or StrokeKind.CheckFunc or StrokeKind.Sine
            or StrokeKind.Cosine or StrokeKind.Tangent or StrokeKind.Wave
            or StrokeKind.CustomFunc;

    public static bool IsTrigShiftKind(StrokeKind kind)
        => kind is StrokeKind.Sine or StrokeKind.Cosine or StrokeKind.Tangent or StrokeKind.Wave;

    public static bool IsActive(Stroke s)
        => s != null && s.HasFuncTransform && Supports(s.Kind);

    public static float SanitizeScale(float raw)
    {
        if (!float.IsFinite(raw)) return 1f;
        float a = MathF.Abs(raw);
        return a < MinScale ? MinScale : a;
    }

    public static float SanitizeShift(float raw) => float.IsFinite(raw) ? raw : 0f;

    // =====================================================================
    //  统一求值：先 x 对称/绝对值 → u = ω(x1 − h) → 原函数 → A·y+k → -y → |y|
    // =====================================================================

    public static float TransformU(Stroke s, float x)
    {
        byte mask = s.FuncFlipMask;
        float x1 = (mask & MaskAbsInner) != 0 ? MathF.Abs(x)
            : (mask & MaskFlipYAxis) != 0 ? -x : x;
        float w = SanitizeScale(s.FuncScaleX);
        return w * (x1 - SanitizeShift(s.FuncShiftX));
    }

    public static bool TryBaseValue(Stroke s, float u, out float y)
    {
        y = float.NaN;
        if (s == null || !float.IsFinite(u) || !Supports(s.Kind)) return false;
        switch (s.Kind)
        {
            case StrokeKind.Reciprocal:
            {
                if (MathF.Abs(u) < 1e-5f) return false;
                y = ElemFuncGeometry.EffectiveParam(s) / u;
                break;
            }
            case StrokeKind.Exponential:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                if (!(a > 0f) || MathF.Abs(a - 1f) < 1e-4f) return false;
                y = MathF.Pow(a, u);
                break;
            }
            case StrokeKind.Logarithmic:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                if (!(u > 1e-6f) || !(a > 0f) || MathF.Abs(a - 1f) < 1e-4f) return false;
                y = MathF.Log(u) / MathF.Log(a);
                break;
            }
            case StrokeKind.PowerFunc:
                y = PowerValue(ElemFuncGeometry.EffectiveParam(s), u);
                break;
            case StrokeKind.Linear:
            {
                float k = ElemFuncGeometry.EffectiveParam(s);
                y = k * u + ElemFuncGeometry.EffectiveParamB(s);
                break;
            }
            case StrokeKind.Quadratic:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float h = ElemFuncGeometry.EffectiveParamB(s);
                float k = ElemFuncGeometry.EffectiveParamC(s);
                float d = u - h;
                y = a * d * d + k;
                break;
            }
            case StrokeKind.CubicFunc:
                y = ElemFuncCubic.ValueAt(s, u);
                break;
            case StrokeKind.CheckFunc:
            {
                if (MathF.Abs(u) < 1e-5f) return false;
                float a = ElemFuncGeometry.EffectiveParam(s);
                float b = ElemFuncGeometry.EffectiveParamB(s);
                y = a * u + b / u;
                break;
            }
            case StrokeKind.Wave:
                y = ElemFuncWave.ValueAt(s, u);
                break;
            case StrokeKind.Sine:
            case StrokeKind.Cosine:
            case StrokeKind.Tangent:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float w = ElemFuncGeometry.EffectiveParamB(s);
                if (s.Kind == StrokeKind.Tangent && MathF.Abs(MathF.Cos(w * u)) < 1e-3f)
                    return false;
                y = ElemFuncTrig.ValueAt(s.Kind, a, w, u);
                break;
            }
            case StrokeKind.CustomFunc:
                y = ElemFuncCustom.Eval(s.CustomFuncExpr, u);
                break;
            default:
                return false;
        }
        return float.IsFinite(y);
    }

    private static float PowerValue(float alpha, float x)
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
        if (x < 0f) return float.NaN;
        float v = MathF.Pow(x, alpha);
        return float.IsFinite(v) ? v : float.NaN;
    }

    /// <summary>求变换后的线性部分 y1（整体绝对值之前）与最终值 yFinal。</summary>
    public static bool TryEvaluateLinear(Stroke s, float x, out float y1, out float yFinal)
    {
        y1 = 0f; yFinal = float.NaN;
        if (s == null || !float.IsFinite(x) || !Supports(s.Kind)) return false;
        float u = TransformU(s, x);
        if (!TryBaseValue(s, u, out float y0)) return false;
        float y = SanitizeScale(s.FuncScaleY) * y0 + SanitizeShift(s.FuncShiftY);
        if ((s.FuncFlipMask & MaskFlipXAxis) != 0) y = -y;
        if (!float.IsFinite(y)) return false;
        y1 = y;
        yFinal = (s.FuncFlipMask & MaskAbsOuter) != 0 ? MathF.Abs(y) : y;
        return float.IsFinite(yFinal);
    }

    public static bool TryEvaluate(Stroke s, float x, out float y)
    {
        y = float.NaN;
        if (!TryEvaluateLinear(s, x, out _, out float yf)) return false;
        y = yf;
        return true;
    }

    public static float Evaluate(Stroke s, float x)
        => TryEvaluate(s, x, out float y) ? y : float.NaN;

    /// <summary>变换后函数的高精度中心差分导数；边界单侧、尖点取安全有限斜率。</summary>
    public static bool TryDerivative(Stroke s, float x0, out float y0, out float slope)
    {
        y0 = 0f; slope = 0f;
        if (!TryEvaluate(s, x0, out y0)) return false;
        float h = 1e-4f * MathF.Max(1f, MathF.Abs(x0));
        bool okP = TryEvaluate(s, x0 + h, out float yp);
        bool okM = TryEvaluate(s, x0 - h, out float ym);
        if (okP && okM) slope = (yp - ym) / (2f * h);
        else if (okP) slope = (yp - y0) / h;
        else if (okM) slope = (y0 - ym) / h;
        else return false;
        return float.IsFinite(slope) && MathF.Abs(slope) < 1e12f;
    }

    // =====================================================================
    //  统一变换采样器：临界分割 + 自适应加密 + |f(x)| 零点二分插点 + 四向窗口裁剪
    // =====================================================================

    public static List<List<Vector2>> SampleTransformed(Stroke s)
    {
        var result = new List<List<Vector2>>();
        if (s == null || s.Points.Count < 2 || !IsActive(s)) return result;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (!(maxU > minU) || !(maxV > minV)) return result;
        var cuts = new List<float> { minU, maxU };
        AddCriticalCuts(s, minU, maxU, cuts);
        cuts.Sort();
        var unique = new List<float>(cuts.Count);
        for (int i = 0; i < cuts.Count; i++)
        {
            float x = Math.Clamp(cuts[i], minU, maxU);
            if (unique.Count == 0 || x - unique[^1] > 1e-4f) unique.Add(x);
        }
        if (unique.Count < 2) return result;
        int budget = 900;
        for (int i = 0; i + 1 < unique.Count && budget > 0; i++)
        {
            float xa = unique[i], xb = unique[i + 1];
            var samples = new List<Sample>(96);
            BuildSegmentSamples(s, xa, xb, unit, samples, ref budget);
            EmitBranch(s, samples, o, unit, minU, maxU, minV, maxV, result);
        }
        return result;
    }

    public static void CollectCriticalCuts(Stroke s, float minU, float maxU, List<float> cuts)
    {
        if (s == null || cuts == null || !IsActive(s)) return;
        AddCriticalCuts(s, minU, maxU, cuts);
    }

    private static void AddCriticalCuts(Stroke s, float minU, float maxU, List<float> cuts)
    {
        byte mask = s.FuncFlipMask;
        void Add(float x)
        {
            if (float.IsFinite(x) && x > minU + 1e-4f && x < maxU - 1e-4f) cuts.Add(x);
        }
        if ((mask & MaskAbsInner) != 0) Add(0f);
        float omegaT = SanitizeScale(s.FuncScaleX);
        float shift = SanitizeShift(s.FuncShiftX);
        void MapU(float us)
        {
            if (!(omegaT > 1e-6f)) return;
            float x1 = shift + us / omegaT;
            if ((mask & MaskAbsInner) != 0)
            {
                if (x1 < -1e-4f) return;
                Add(x1);
                if (x1 > 1e-4f) Add(-x1);
            }
            else
            {
                Add((mask & MaskFlipYAxis) != 0 ? -x1 : x1);
            }
        }
        bool zeroPole = s.Kind is StrokeKind.Reciprocal or StrokeKind.Logarithmic
            or StrokeKind.CheckFunc or StrokeKind.PowerFunc;
        if (s.Kind == StrokeKind.PowerFunc && MathF.Abs(ElemFuncGeometry.EffectiveParam(s)) < 0.02f)
            zeroPole = false;
        if (zeroPole) MapU(0f);
        if (s.Kind == StrokeKind.Tangent) AddTangentAsymptoteCuts(s, minU, maxU, mask, shift, omegaT, MapU);
    }

    private static void AddTangentAsymptoteCuts(Stroke s, float minU, float maxU, byte mask,
        float shift, float omegaT, Action<float> mapU)
    {
        float omegaBase = MathF.Max(1e-4f, ElemFuncGeometry.EffectiveParamB(s));
        float x1a, x1b;
        if ((mask & MaskAbsInner) != 0)
        {
            x1a = 0f; x1b = MathF.Max(MathF.Abs(minU), MathF.Abs(maxU));
        }
        else if ((mask & MaskFlipYAxis) != 0) { x1a = -maxU; x1b = -minU; }
        else { x1a = minU; x1b = maxU; }
        float ua = omegaT * (x1a - shift), ub = omegaT * (x1b - shift);
        float umin = MathF.Min(ua, ub), umax = MathF.Max(ua, ub);
        int k0 = (int)MathF.Floor(umin * omegaBase / MathF.PI - 0.5f) - 1;
        int k1 = (int)MathF.Ceiling(umax * omegaBase / MathF.PI - 0.5f) + 1;
        for (int k = k0; k <= k1 && k - k0 < 200; k++)
            mapU((k + 0.5f) * MathF.PI / omegaBase);
    }

    private static Sample EvalSample(Stroke s, float x)
    {
        if (!TryEvaluateLinear(s, x, out float y1, out float yf))
            return new Sample(x, float.NaN, float.NaN);
        return new Sample(x, y1, yf);
    }

    private static void BuildSegmentSamples(Stroke s, float xa, float xb, float unit,
        List<Sample> dst, ref int budget)
    {
        float widthPx = (xb - xa) * unit;
        int n = Math.Clamp((int)MathF.Ceiling(widthPx / 1.5f), 24, 420);
        Sample prev = EvalSample(s, xa);
        dst.Add(prev);
        for (int i = 1; i <= n; i++)
        {
            float x = xa + (xb - xa) * i / (float)n;
            if (i == n) x = xb;
            Sample next = EvalSample(s, x);
            EmitInterval(s, prev, next, 0, unit, dst, ref budget);
            prev = next;
        }
    }

    private static void EmitInterval(Stroke s, in Sample a, in Sample b, int depth, float unit,
        List<Sample> dst, ref int budget)
    {
        float xm = (a.X + b.X) * 0.5f;
        bool canSplit = depth < AdaptiveMaxDepth && budget > 0 && xm > a.X && xm < b.X;
        if (canSplit)
        {
            bool aFin = float.IsFinite(a.YF), bFin = float.IsFinite(b.YF);
            Sample m = EvalSample(s, xm);
            bool mFin = float.IsFinite(m.YF);
            if (aFin && bFin && !mFin)
            {
                budget--;
                dst.Add(m);
                dst.Add(b);
                return;
            }
            bool need = false;
            if (aFin && bFin && mFin)
            {
                float chord = (a.YF + b.YF) * 0.5f;
                bool nearView = MathF.Abs(a.YF) < 1e4f && MathF.Abs(b.YF) < 1e4f
                                && MathF.Abs(m.YF) < 1e4f;
                need = nearView && MathF.Abs(m.YF - chord) * unit > AdaptiveErrorPx;
            }
            else if (aFin != bFin)
            {
                need = (b.X - a.X) * unit > 0.35f;
            }
            if (need)
            {
                budget--;
                EmitInterval(s, a, m, depth + 1, unit, dst, ref budget);
                EmitInterval(s, m, b, depth + 1, unit, dst, ref budget);
                return;
            }
        }
        dst.Add(b);
    }

    private static void EmitBranch(Stroke s, List<Sample> samples, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, List<List<Vector2>> result)
    {
        var cur = new List<Vector2>(64);
        void Flush()
        {
            if (cur.Count >= 2) result.Add(new List<Vector2>(cur));
            cur.Clear();
        }
        void AppendSegment(float x0, float yf0, float x1, float yf1)
        {
            if (!ElemFuncTransform.ClipSegment(x0, yf0, x1, yf1, minU, maxU, minV, maxV,
                    out double ax, out double ay, out double bx, out double by))
            {
                if (cur.Count > 0) Flush();
                return;
            }
            var qa = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, (float)ax, (float)ay);
            var qb = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, (float)bx, (float)by);
            if (cur.Count == 0) cur.Add(qa);
            else if (Vector2.DistanceSquared(cur[^1], qa) > 0.04f)
            {
                Flush();
                cur.Add(qa);
            }
            cur.Add(qb);
        }

        bool havePrev = false;
        Sample prev = default;
        float height = maxV - minV;
        bool absOuter = (s.FuncFlipMask & MaskAbsOuter) != 0;
        for (int i = 0; i < samples.Count; i++)
        {
            Sample smp = samples[i];
            if (!float.IsFinite(smp.YF))
            {
                Flush();
                havePrev = false;
                continue;
            }
            if (!havePrev) { prev = smp; havePrev = true; continue; }
            if (ShouldBreak(s, prev, smp, minV, maxV, height))
            {
                Flush();
                prev = smp;
                continue;
            }
            if (absOuter && s.FuncFlipMask != 0
                && (prev.Y1 < 0f) != (smp.Y1 < 0f)
                && TryFindRoot(s, prev.X, smp.X, prev.Y1, out float rootX))
            {
                AppendSegment(prev.X, prev.YF, rootX, 0f);
                AppendSegment(rootX, 0f, smp.X, smp.YF);
            }
            else
            {
                AppendSegment(prev.X, prev.YF, smp.X, smp.YF);
            }
            prev = smp;
        }
        Flush();
    }

    private static bool TryFindRoot(Stroke s, float x0, float x1, float y0, out float root)
    {
        root = 0f;
        if (!(x1 > x0)) return false;
        float lo = x0, hi = x1, flo = y0;
        for (int i = 0; i < RootIterations; i++)
        {
            float mid = (lo + hi) * 0.5f;
            if (!TryEvaluateLinear(s, mid, out float f1, out _)) return false;
            if ((flo < 0f) == (f1 < 0f)) { lo = mid; flo = f1; }
            else hi = mid;
        }
        root = (lo + hi) * 0.5f;
        return float.IsFinite(root);
    }

    private static bool ShouldBreak(Stroke s, in Sample a, in Sample b,
        float minV, float maxV, float height)
    {
        if (!float.IsFinite(a.YF) || !float.IsFinite(b.YF)) return true;
        if (height <= 1e-5f) return false;
        bool outA = a.YF < minV - 1e-4f || a.YF > maxV + 1e-4f;
        bool outB = b.YF < minV - 1e-4f || b.YF > maxV + 1e-4f;
        bool opp = (a.YF < 0f) != (b.YF < 0f);
        bool oppY1 = (a.Y1 < 0f) != (b.Y1 < 0f);
        if (opp && outA && outB && MathF.Abs(a.YF) > height * 0.75f
            && MathF.Abs(b.YF) > height * 0.75f) return true;
        bool hugeJump = MathF.Abs(b.YF - a.YF) > height * 0.75f;
        bool bothHigh = outA && outB && a.YF > maxV && b.YF > maxV;
        bool bothLow = outA && outB && a.YF < minV && b.YF < minV;
        if (hugeJump || bothHigh || bothLow)
        {
            float xm = (a.X + b.X) * 0.5f;
            if (!TryEvaluateLinear(s, xm, out _, out float ym)) return true;
            if (oppY1 && outA && outB && MathF.Abs(ym) > MathF.Max(MathF.Abs(a.YF), MathF.Abs(b.YF)) * 1.35f + height)
                return true;
            if (MathF.Abs(ym) > 4f * (MathF.Max(MathF.Abs(a.YF), MathF.Abs(b.YF)) + height)) return true;
            if (bothHigh && ym > MathF.Max(a.YF, b.YF) * 1.5f + height) return true;
            if (bothLow && ym < MathF.Min(a.YF, b.YF) * 1.5f - height) return true;
            if ((s.FuncFlipMask & MaskAbsOuter) != 0 && MathF.Abs(ym) > MathF.Max(a.YF, b.YF) * 2f + height)
                return true;
        }
        return false;
    }

    private static bool ClipSegment(double x0, double y0, double x1, double y1,
        float minU, float maxU, float minV, float maxV,
        out double ax, out double ay, out double bx, out double by)
    {
        ax = ay = bx = by = 0;
        if (!(maxU > minU) || !(maxV > minV)) return false;
        if (!double.IsFinite(x0) || !double.IsFinite(y0) || !double.IsFinite(x1) || !double.IsFinite(y1))
            return false;
        double t0 = 0.0, t1 = 1.0;
        double dx = x1 - x0, dy = y1 - y0;
        bool Clip(double p, double q)
        {
            if (Math.Abs(p) < 1e-18) return q >= 0.0;
            double r = q / p;
            if (p < 0.0) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }
        if (!Clip(-dx, x0 - minU)) return false;
        if (!Clip(dx, maxU - x0)) return false;
        if (!Clip(-dy, y0 - minV)) return false;
        if (!Clip(dy, maxV - y0)) return false;
        if (t1 < t0 - 1e-12) return false;
        ax = x0 + dx * t0; ay = y0 + dy * t0;
        bx = x0 + dx * t1; by = y0 + dy * t1;
        return Math.Abs(bx - ax) > 1e-12 || Math.Abs(by - ay) > 1e-12;
    }

    /// <summary>变换前原函数 y = f(x) 在同一四向窗口上的采样（淡灰虚线残影）。</summary>
    public static List<List<Vector2>> OriginalPolylines(Stroke s)
    {
        var result = new List<List<Vector2>>();
        if (s == null || s.Points.Count < 2 || !Supports(s.Kind)) return result;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        return ElemFuncGeometry.SampleWindow(s.Kind, o, unit, minU, maxU, minV, maxV,
            ElemFuncGeometry.EffectiveParam(s), 0, ElemFuncGeometry.EffectiveParamB(s),
            ElemFuncGeometry.EffectiveParamC(s), ElemFuncGeometry.EffectiveParamD(s),
            s.CustomFuncExpr);
    }

    // =====================================================================
    //  平移步进 / 展示值与解析式包装
    // =====================================================================

    public static float ShiftStepOf(StrokeKind kind)
        => IsTrigShiftKind(kind) ? MathF.PI / 4f : ShiftStep;

    /// <summary>平移 h 的步进值：普通函数 1，三角函数 π/4；连续点按当前档位加一步并消除浮点累积误差。</summary>
    public static float StepShiftX(Stroke s, int dir)
    {
        if (s == null) return 0f;
        float step = ShiftStepOf(s.Kind);
        float cur = SanitizeShift(s.FuncShiftX);
        float next = cur + dir * step;
        float snapped = MathF.Round(next / step) * step;
        if (MathF.Abs(next - snapped) < 1e-4f) next = snapped;
        return MathF.Abs(next) < 1e-5f ? 0f : next;
    }

    public static float StepShiftY(Stroke s, int dir)
    {
        if (s == null) return 0f;
        float cur = SanitizeShift(s.FuncShiftY);
        float next = cur + dir * ShiftStep;
        if (MathF.Abs(next) < 1e-5f) return 0f;
        return next;
    }

    public static string Num(float v)
    {
        if (MathF.Abs(v) < ValueEps) return "0";
        float r = MathF.Round(v * 1000f) / 1000f;
        if (MathF.Abs(r) < ValueEps) return "0";
        if (MathF.Abs(r - MathF.Round(r)) < 1e-4f) return ((int)MathF.Round(r)).ToString(CultureInfo.InvariantCulture);
        return r.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static string FormatScale(float v)
    {
        if (MathF.Abs(v - ScaleHalf) < 1e-3f) return "½";
        if (MathF.Abs(v - ScaleOne) < 1e-3f) return "1";
        if (MathF.Abs(v - ScaleTwo) < 1e-3f) return "2";
        if (MathF.Abs(v - ScaleThree) < 1e-3f) return "3";
        return Num(v);
    }

    private static bool TryPiQuarter(float v, out int k)
    {
        float q = v / (MathF.PI / 4f);
        int r = (int)MathF.Round(q);
        if (MathF.Abs(q - r) < 2e-3f) { k = r; return true; }
        k = 0;
        return false;
    }

    private static string PiQuarterText(int k)
    {
        if (k == 0) return "0";
        string sign = k > 0 ? "+" : "-";
        int a = Math.Abs(k);
        int whole = a / 4, rem = a % 4;
        string body = rem switch
        {
            0 => whole == 1 ? "π" : whole + "π",
            1 => "π/4",
            2 => "π/2",
            3 => "3π/4",
            _ => "π/4",
        };
        if (rem != 0 && whole > 0) body = whole + body;
        return sign + body;
    }

    public static string FormatShiftX(Stroke s, float h)
    {
        h = SanitizeShift(h);
        if (MathF.Abs(h) < ValueEps) return "0";
        if (s != null && IsTrigShiftKind(s.Kind) && TryPiQuarter(h, out int k))
            return PiQuarterText(k);
        return (h > 0f ? "+" : "-") + Num(MathF.Abs(h));
    }

    public static string FormatShiftY(float k)
    {
        if (MathF.Abs(k) < ValueEps) return "0";
        return (k > 0f ? "+" : "-") + Num(MathF.Abs(k));
    }

    public static string WrapFormula(Stroke s, string baseFormula)
    {
        if (s == null || string.IsNullOrEmpty(baseFormula)) return baseFormula ?? "";
        string body = baseFormula.StartsWith("y = ", StringComparison.Ordinal)
            ? baseFormula[4..] : baseFormula;
        string arg = BuildArgumentDisplay(s);
        string expr = SubstituteX(body, arg);
        expr = ApplyVerticalDisplay(s, expr);
        return "y = " + expr;
    }

    private static string BuildArgumentDisplay(Stroke s)
    {
        byte mask = s.FuncFlipMask;
        float w = SanitizeScale(s.FuncScaleX);
        float h = SanitizeShift(s.FuncShiftX);
        bool hasH = MathF.Abs(h) >= ValueEps;
        bool hasW = MathF.Abs(w - 1f) >= 1e-4f;
        string inner = (mask & MaskAbsInner) != 0 ? "|x|"
            : (mask & MaskFlipYAxis) != 0 ? "-x" : "x";
        if (!hasW && !hasH) return inner;
        if (!hasH)
        {
            string wText = FormatScale(w);
            if (inner == "x") return wText + "x";
            if (inner == "-x") return "-" + wText + "x";
            return wText + inner;
        }
        string shift = h > 0f ? " - " + FormatMagnitude(s, h) : " + " + FormatMagnitude(s, -h);
        string shifted = inner + shift;
        if (!hasW) return shifted;
        return FormatScale(w) + "(" + shifted + ")";
    }

    private static string FormatMagnitude(Stroke s, float v)
    {
        if (IsTrigShiftKind(s.Kind) && TryPiQuarter(v, out int k) && k > 0)
        {
            int whole = k / 4, rem = k % 4;
            string body = rem switch
            {
                0 => whole == 1 ? "π" : whole + "π",
                1 => "π/4",
                2 => "π/2",
                3 => "3π/4",
                _ => "π/4",
            };
            return rem != 0 && whole > 0 ? whole + body : body;
        }
        return Num(v);
    }

    private static string SubstituteX(string body, string arg)
    {
        if (arg == "x") return body;
        if (arg == "|x|")
        {
            body = ReplaceStandaloneX(body, arg, wrap: false);
            return body.Replace("eˣ", "e^|x|", StringComparison.Ordinal)
                       .Replace("e⁻ˣ", "e^(-|x|)", StringComparison.Ordinal);
        }
        bool simple = arg == "-x";
        body = ReplaceStandaloneX(body, arg, wrap: !simple);
        string wrapped = "(" + arg + ")";
        return body.Replace("eˣ", "e^" + wrapped, StringComparison.Ordinal)
                   .Replace("e⁻ˣ", "e^(-(" + arg + "))", StringComparison.Ordinal);
    }

    private static string ReplaceStandaloneX(string body, string arg, bool wrap)
    {
        var sb = new System.Text.StringBuilder(body.Length + 8);
        for (int i = 0; i < body.Length; i++)
        {
            char c = body[i];
            if (c != 'x' || !IsStandaloneX(body, i)) { sb.Append(c); continue; }
            int prev = i - 1;
            while (prev >= 0 && body[prev] == ' ') prev--;
            char prevCh = prev >= 0 ? body[prev] : '\0';
            char nextCh = i + 1 < body.Length ? body[i + 1] : '\0';
            bool funcCtx = char.IsLetter(prevCh);
            bool divCtx = prevCh == '/';
            bool powCtx = prevCh == '^';
            bool supCtx = nextCh == '²' || nextCh == '³' || nextCh == 'ˣ';
            bool needParen = wrap;
            if (arg == "-x")
                needParen = funcCtx || divCtx || powCtx || supCtx || prevCh == '·' || char.IsDigit(prevCh);
            if (funcCtx && sb.Length > 0 && sb[^1] == ' ')
            {
                int k = sb.Length - 1;
                while (k > 0 && sb[k - 1] == ' ') k--;
                sb.Length = Math.Min(sb.Length, k);
            }
            if (needParen) sb.Append('(').Append(arg).Append(')');
            else sb.Append(arg);
        }
        return sb.ToString();
    }

    private static bool IsStandaloneX(string s, int i)
    {
        if (i > 0)
        {
            char p = s[i - 1];
            if (char.IsLetterOrDigit(p) || p == '_') return false;
        }
        if (i + 1 < s.Length)
        {
            char n = s[i + 1];
            if (char.IsLetterOrDigit(n) || n == '_') return false;
        }
        return true;
    }

    private static bool HasTopLevelAddSub(string expr)
    {
        int depth = 0;
        bool bar = false;
        for (int i = 0; i < expr.Length; i++)
        {
            char c = expr[i];
            if (c is '(' or '（') { depth++; continue; }
            if (c is ')' or '）') { if (depth > 0) depth--; continue; }
            if (c == '|') { bar = !bar; continue; }
            if (depth == 0 && !bar && (c == '+' || c == '-') && i > 0) return true;
        }
        return false;
    }

    private static string ApplyVerticalDisplay(Stroke s, string expr)
    {
        float a = SanitizeScale(s.FuncScaleY);
        float k = SanitizeShift(s.FuncShiftY);
        bool topAdd = HasTopLevelAddSub(expr);
        if (MathF.Abs(a - 1f) >= 1e-4f)
        {
            string factor = MathF.Abs(a + 1f) < 1e-4f ? "-" : FormatScale(MathF.Abs(a)) + "·";
            if (a < 0f && factor != "-") factor = "-" + factor;
            string inner = topAdd ? "(" + expr + ")" : expr;
            expr = factor + inner;
        }
        if (MathF.Abs(k) >= ValueEps)
        {
            string kText = Num(MathF.Abs(k));
            expr = expr + (k > 0f ? " + " : " - ") + kText;
        }
        if ((s.FuncFlipMask & MaskFlipXAxis) != 0)
        {
            topAdd = HasTopLevelAddSub(expr);
            expr = (topAdd || MathF.Abs(a - 1f) >= 1e-4f && a < 0f ? "-(" + expr + ")" : "-" + expr);
        }
        if ((s.FuncFlipMask & MaskAbsOuter) != 0) expr = "|" + expr + "|";
        return expr;
    }
}
