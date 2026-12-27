// [职责] 初等 / 三角函数的通用「动切线 & 斜率」：12 类函数的纯解析求导、定义域防护、默认切点、四向窗口严格裁剪、吸附与读数。
// [测试] --unittest TangentAndCubic

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal readonly struct TangentGeometry
{
    public readonly bool Valid;
    public readonly float X0, Y0, Slope;
    public readonly Vector2 PointLocal;
    public readonly Vector2 LineA, LineB;

    public TangentGeometry(bool valid, float x0, float y0, float slope,
        Vector2 pointLocal, Vector2 lineA, Vector2 lineB)
    {
        Valid = valid; X0 = x0; Y0 = y0; Slope = slope;
        PointLocal = pointLocal; LineA = lineA; LineB = lineB;
    }
}

internal static class ElemFuncTangent
{
    public const float StepSnap = 0.5f;
    public const float StepSnapTolerance = 0.06f;
    public const float ExtremaSnapTolerance = 0.12f;
    public const float TrigPiHalfSnapTolerance = 0.08f;
    public const float MinTanCos = 1e-3f;

    public static bool Supports(StrokeKind kind) => ElemFuncGeometry.IsElemFuncKind(kind);

    private static bool IsTrigLike(StrokeKind kind)
        => kind is StrokeKind.Sine or StrokeKind.Cosine or StrokeKind.Tangent or StrokeKind.Wave;

    private static bool Near(float a, float b, float tol) => MathF.Abs(a - b) <= tol;

    /// <summary>把数值折回 0（-0 显示成 0）。</summary>
    private static float Clean(float v) => MathF.Abs(v) < 5e-4f ? 0f : v;

    private static string Num(float v)
    {
        v = Clean(v);
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static string FormatShort(float v)
    {
        v = Clean(v);
        return v.ToString("0.##", CultureInfo.InvariantCulture);
    }

    // ---- 纯解析求导 -----------------------------------------------------------

    private static float PowInt(float x, int n)
    {
        float r = 1f;
        int m = Math.Abs(n);
        for (int i = 0; i < m; i++) r *= x;
        return n < 0 ? 1f / r : r;
    }

    private static bool TryPower(float alpha, float x, out float y, out float slope)
    {
        y = 0f; slope = 0f;
        if (MathF.Abs(alpha) < 0.02f) { y = 1f; slope = 0f; return true; }
        if (MathF.Abs(alpha - 1f / 3f) < 0.02f)
        {
            if (MathF.Abs(x) < 1e-4f) return false;
            float c = x < 0f ? -MathF.Pow(-x, 1f / 3f) : MathF.Pow(x, 1f / 3f);
            float mag = MathF.Pow(MathF.Abs(x), 2f / 3f);
            if (!(mag > 1e-12f)) return false;
            y = c; slope = 1f / (3f * mag);
            return float.IsFinite(y) && float.IsFinite(slope);
        }
        if (MathF.Abs(alpha - 0.5f) < 0.02f)
        {
            if (!(x > 1e-6f)) return false;
            float s = MathF.Sqrt(x);
            y = s; slope = 0.5f / s;
            return true;
        }
        if (MathF.Abs(alpha + 0.5f) < 0.02f)
        {
            if (!(x > 1e-6f)) return false;
            float s = MathF.Sqrt(x);
            y = 1f / s; slope = -0.5f / (x * s);
            return float.IsFinite(y) && float.IsFinite(slope);
        }
        int rounded = (int)MathF.Round(alpha);
        if (MathF.Abs(alpha - rounded) < 0.02f)
        {
            int n = rounded;
            if (n == 0) { y = 1f; slope = 0f; return true; }
            if (n == 1) { y = x; slope = 1f; return true; }
            if (n < 0 && MathF.Abs(x) < 1e-6f) return false;
            float yv = PowInt(x, n);
            float sv = n * PowInt(x, n - 1);
            if (!float.IsFinite(yv) || !float.IsFinite(sv)) return false;
            y = yv; slope = sv;
            return true;
        }
        // 一般实数幂：与采样定义域一致，只取 x > 0 支。
        if (!(x > 1e-6f)) return false;
        float vv = MathF.Pow(x, alpha);
        float ss = alpha * MathF.Pow(x, alpha - 1f);
        if (!float.IsFinite(vv) || !float.IsFinite(ss)) return false;
        y = vv; slope = ss;
        return true;
    }

    /// <summary>解析求值 y = f(x0) 与切线斜率 k = f'(x0)；不在定义域内返回 false。</summary>
    public static bool TryValueAndSlope(Stroke s, float x0, out float y0, out float slope)
    {
        y0 = 0f; slope = 0f;
        if (s == null || !float.IsFinite(x0)) return false;
        if (ElemFuncTransform.IsActive(s))
            return ElemFuncTransform.TryDerivative(s, x0, out y0, out slope);
        switch (s.Kind)
        {
            case StrokeKind.Linear:
            {
                float k = ElemFuncGeometry.EffectiveParam(s);
                float b = ElemFuncGeometry.EffectiveParamB(s);
                y0 = k * x0 + b;
                slope = k;
                return float.IsFinite(y0);
            }
            case StrokeKind.Quadratic:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float h = ElemFuncGeometry.EffectiveParamB(s);
                float k = ElemFuncGeometry.EffectiveParamC(s);
                float d = x0 - h;
                y0 = a * d * d + k;
                slope = 2f * a * d;
                return float.IsFinite(y0);
            }
            case StrokeKind.CubicFunc:
            {
                float a = ElemFuncCubic.EffectiveParam(s);
                float h = ElemFuncCubic.EffectiveParamB(s);
                float k = ElemFuncCubic.EffectiveParamC(s);
                float p = ElemFuncCubic.EffectiveParamD(s);
                float d = x0 - h;
                y0 = a * d * d * d + p * d + k;
                slope = 3f * a * d * d + p;
                return float.IsFinite(y0);
            }
            case StrokeKind.NormalDist:
                return TryNormalValueAndSlope(s, x0, out y0, out slope);
            case StrokeKind.CustomFunc:
                return ElemFuncCustom.TryValueAndSlope(s, x0, out y0, out slope);
            case StrokeKind.Reciprocal:
            {
                if (MathF.Abs(x0) < 1e-5f) return false;
                float k = ElemFuncGeometry.EffectiveParam(s);
                y0 = k / x0;
                slope = -k / (x0 * x0);
                return float.IsFinite(y0) && float.IsFinite(slope);
            }
            case StrokeKind.Exponential:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                if (!(a > 0f) || Near(a, 1f, 1e-4f)) return false;
                y0 = MathF.Pow(a, x0);
                slope = y0 * MathF.Log(a);
                return float.IsFinite(y0) && float.IsFinite(slope);
            }
            case StrokeKind.Logarithmic:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                if (!(x0 > 1e-5f) || !(a > 0f) || Near(a, 1f, 1e-4f)) return false;
                float lnA = MathF.Log(a);
                y0 = MathF.Log(x0) / lnA;
                slope = 1f / (x0 * lnA);
                return float.IsFinite(y0) && float.IsFinite(slope);
            }
            case StrokeKind.PowerFunc:
                return TryPower(ElemFuncGeometry.EffectiveParam(s), x0, out y0, out slope);
            case StrokeKind.CheckFunc:
            {
                if (MathF.Abs(x0) < 1e-5f) return false;
                float a = ElemFuncGeometry.EffectiveParam(s);
                float b = ElemFuncGeometry.EffectiveParamB(s);
                y0 = a * x0 + b / x0;
                slope = a - b / (x0 * x0);
                return float.IsFinite(y0) && float.IsFinite(slope);
            }
            case StrokeKind.Wave:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float omega = ElemFuncGeometry.EffectiveParamB(s);
                float phi = ElemFuncGeometry.EffectiveParamC(s);
                float b = ElemFuncGeometry.EffectiveParamD(s);
                float ang = omega * x0 + phi;
                y0 = a * MathF.Sin(ang) + b;
                slope = a * omega * MathF.Cos(ang);
                return float.IsFinite(y0) && float.IsFinite(slope);
            }
            case StrokeKind.Sine:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float omega = ElemFuncGeometry.EffectiveParamB(s);
                float ang = omega * x0;
                y0 = a * MathF.Sin(ang);
                slope = a * omega * MathF.Cos(ang);
                return true;
            }
            case StrokeKind.Cosine:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float omega = ElemFuncGeometry.EffectiveParamB(s);
                float ang = omega * x0;
                y0 = a * MathF.Cos(ang);
                slope = -a * omega * MathF.Sin(ang);
                return true;
            }
            case StrokeKind.Tangent:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float omega = ElemFuncGeometry.EffectiveParamB(s);
                float ang = omega * x0;
                float c = MathF.Cos(ang);
                if (MathF.Abs(c) < MinTanCos) return false;
                y0 = a * MathF.Tan(ang);
                slope = a * omega / (c * c);
                return float.IsFinite(y0) && float.IsFinite(slope);
            }
            default:
                return false;
        }
    }

    private static bool TryNormalValueAndSlope(Stroke s, float x0, out float y0, out float slope)
    {
        y0 = ElemFuncNormal.Density(s, x0);
        slope = ElemFuncNormal.Derivative(s, x0);
        return float.IsFinite(y0) && float.IsFinite(slope);
    }

    private static float FindCustomExtremumSnap(Stroke s, float x, float minU, float maxU,
        float minV, float maxV)
    {
        float c0 = MathF.Round(x * 2f) * 0.5f;
        float best = float.NaN, bestD = float.MaxValue;
        void Consider(float cand)
        {
            if (!float.IsFinite(cand) || cand < minU - 1e-4f || cand > maxU + 1e-4f) return;
            if (!VisibleAt(s, cand, minV, maxV, out _)) return;
            float d = MathF.Abs(cand - x);
            if (d > ExtremaSnapTolerance + 1e-5f || d >= bestD) return;
            bestD = d;
            best = cand;
        }
        for (int k = -2; k <= 2; k++)
        {
            float cand = c0 + k * 0.25f;
            if (cand < minU - 1e-4f || cand > maxU + 1e-4f) continue;
            if (!VisibleAt(s, cand, minV, maxV, out _)) continue;
            if (!ElemFuncCustom.TryValueAndSlope(s, cand, out _, out float kSlope)) continue;
            if (MathF.Abs(kSlope) > 0.08f) continue;
            float left = cand - 0.125f, right = cand + 0.125f;
            if (!ElemFuncCustom.TryValueAndSlope(s, left, out _, out float kl)) continue;
            if (!ElemFuncCustom.TryValueAndSlope(s, right, out _, out float kr)) continue;
            if ((kl < 0f) == (kr < 0f)) { Consider(cand); continue; }
            for (int it = 0; it < 12; it++)
            {
                float mid = (left + right) * 0.5f;
                if (!ElemFuncCustom.TryValueAndSlope(s, mid, out _, out float km)) break;
                if (km < 0f) left = mid; else right = mid;
            }
            Consider((left + right) * 0.5f);
        }
        return best;
    }

    // ---- 默认切点与视野内选择 -------------------------------------------------

    /// <summary>首次开启「切线」的默认切点横坐标（未按视野夹取）。</summary>
    public static float PreferredDefaultX0(Stroke s)
    {
        if (s == null) return 0f;
        switch (s.Kind)
        {
            case StrokeKind.Quadratic:
                return ElemFuncGeometry.EffectiveParamB(s) + 1f;
            case StrokeKind.CubicFunc:
                return ElemFuncCubic.EffectiveParamB(s) + 1f;
            case StrokeKind.NormalDist:
                // 默认切点放在 μ + 1.5σ（避开峰顶 μ 与右侧拐点 μ+σ 两颗专属手柄，免触控热区重叠）。
                return ElemFuncNormal.EffectiveMu(s) + 1.5f * ElemFuncNormal.EffectiveSigma(s);
            case StrokeKind.Logarithmic:
            case StrokeKind.Reciprocal:
            case StrokeKind.PowerFunc:
            case StrokeKind.CheckFunc:
                return 1f;
            case StrokeKind.Exponential:
            case StrokeKind.Linear:
            case StrokeKind.Sine:
            case StrokeKind.Cosine:
            case StrokeKind.Wave:
            case StrokeKind.Tangent:
            default:
                return 0f;
        }
    }

    private static bool VisibleAt(Stroke s, float x, float minV, float maxV, out float y)
    {
        y = 0f;
        if (!TryValueAndSlope(s, x, out y, out _)) return false;
        if (s.Kind == StrokeKind.NormalDist) y *= ElemFuncNormal.VisualYScale;
        return y >= minV - 1e-4f && y <= maxV + 1e-4f;
    }

    /// <summary>把期望 x 落到当前四向视野内且函数有定义的最近可见位置。</summary>
    public static float ChooseVisibleX(Stroke s, float desired, float minU, float maxU,
        float minV, float maxV)
    {
        if (!float.IsFinite(desired)) desired = 0f;
        desired = Math.Clamp(desired, minU, maxU);
        if (VisibleAt(s, desired, minV, maxV, out _)) return desired;
        float best = desired;
        float bestD = float.MaxValue;
        const int steps = 128;
        for (int i = 0; i <= steps; i++)
        {
            float x = minU + (maxU - minU) * i / steps;
            if (!VisibleAt(s, x, minV, maxV, out _)) continue;
            float d = MathF.Abs(x - desired);
            if (d < bestD) { bestD = d; best = x; }
        }
        return bestD < float.MaxValue ? best : desired;
    }

    public static float DefaultX0(Stroke s, float minU, float maxU, float minV, float maxV)
    {
        if (s == null) return Math.Clamp(0f, minU, maxU);
        return ChooseVisibleX(s, PreferredDefaultX0(s), minU, maxU, minV, maxV);
    }

    public static float EffectiveX0(Stroke s, float minU, float maxU, float minV, float maxV)
    {
        if (s == null) return Math.Clamp(0f, minU, maxU);
        float raw = float.IsFinite(s.FuncTangentX) ? s.FuncTangentX : PreferredDefaultX0(s);
        return ChooseVisibleX(s, raw, minU, maxU, minV, maxV);
    }

    /// <summary>当前对象的有效切点横坐标（局部坐标由对象自身帧换算，只取数学窗口）。</summary>
    public static float EffectiveX0(Stroke s)
    {
        if (s == null) return 0f;
        if (s.Points.Count < 2)
            return float.IsFinite(s.FuncTangentX) ? s.FuncTangentX : PreferredDefaultX0(s);
        ElemFuncGeometry.LocalFrame4(s, out _, out _, out float minU, out float maxU,
            out float minV, out float maxV);
        return EffectiveX0(s, minU, maxU, minV, maxV);
    }

    // ---- 四向窗口严格裁剪 -----------------------------------------------------

    /// <summary>
    /// 把直线 y = y0 + slope·(x − x0) 严格裁剪到四向窗口 [minU,maxU]×[minV,maxV]；
    /// 返回裁剪后的 x 区间 [xa, xb]（等价于参数化 Liang–Barsky，不超出坐标轴边界）。
    /// </summary>
    public static bool ClipLine(float x0, float y0, float slope,
        float minU, float maxU, float minV, float maxV, out float xa, out float xb)
    {
        xa = minU; xb = maxU;
        if (!(maxU > minU) || !(maxV > minV) || !float.IsFinite(slope)) return false;
        if (MathF.Abs(slope) < 1e-7f)
        {
            if (y0 < minV - 1e-5f || y0 > maxV + 1e-5f) return false;
        }
        else
        {
            float x1 = x0 + (minV - y0) / slope;
            float x2 = x0 + (maxV - y0) / slope;
            if (x1 > x2) (x1, x2) = (x2, x1);
            xa = MathF.Max(xa, x1);
            xb = MathF.Min(xb, x2);
        }
        return xb > xa + 1e-6f;
    }

    public static bool TryGetGeometry(Stroke s, out TangentGeometry g)
    {
        g = default;
        if (s == null || !ElemFuncGeometry.IsElemFunc(s) || s.Points.Count < 2) return false;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit,
            out float minU, out float maxU, out float minV, out float maxV);
        float x0 = EffectiveX0(s, minU, maxU, minV, maxV);
        if (!TryValueAndSlope(s, x0, out float y0, out float slope)) return false;
        float yVis = y0, slopeVis = slope;
        if (s.Kind == StrokeKind.NormalDist)
        {
            yVis = y0 * ElemFuncNormal.VisualYScale;
            slopeVis = slope * ElemFuncNormal.VisualYScale;
        }
        // 切点必须真正落在四向视野窗口内（曲线整体在窗口外时不能把圆点硬夹到边界上冒充切点）。
        if (yVis < minV - 1e-4f || yVis > maxV + 1e-4f) return false;
        if (!ClipLine(x0, yVis, slopeVis, minU, maxU, minV, maxV, out float xa, out float xb))
        {
            // 切点本身可能刚好在窗口角上：仍给出有效点，只是线段为空。
            g = new TangentGeometry(true, x0, y0, slope,
                ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x0, yVis),
                Vector2.Zero, Vector2.Zero);
            return true;
        }
        var pLocal = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x0, yVis);
        var aLocal = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, xa, yVis + slopeVis * (xa - x0));
        var bLocal = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, xb, yVis + slopeVis * (xb - x0));
        g = new TangentGeometry(true, x0, y0, slope, pLocal, aLocal, bLocal);
        return true;
    }

    /// <summary>当前四向窗口内切线在局部坐标中的位置；空/无效时返回 false。</summary>
    public static bool TryGeometryLocal(Stroke s, out bool hasLine, out Vector2 point,
        out Vector2 lineA, out Vector2 lineB, out float x0, out float slope)
    {
        hasLine = false; point = lineA = lineB = default; x0 = 0f; slope = 0f;
        if (!TryGetGeometry(s, out var g) || !g.Valid) return false;
        hasLine = g.LineA != g.LineB;
        point = g.PointLocal;
        lineA = g.LineA; lineB = g.LineB;
        x0 = g.X0; slope = g.Slope;
        return true;
    }

    // ---- 切点吸附与拖动手柄 ---------------------------------------------------

    /// <summary>
    /// 拖动切点 P 的横坐标吸附：极值点（f'(x)=0）→ 三角函数 π/2 整数倍 → 0.5 半整数（含整数）；
    /// 所有候选都必须落在定义域与当前视野内。
    /// </summary>
    public static float SnapX(Stroke s, float x, float minU, float maxU, float minV, float maxV,
        bool snap = true)
    {
        x = Math.Clamp(x, minU, maxU);
        if (s == null || !snap) return x;

        float best = float.NaN;
        float bestD = float.MaxValue;
        void Consider(float cand, float tol)
        {
            if (!float.IsFinite(cand) || cand < minU - 1e-4f || cand > maxU + 1e-4f) return;
            if (!VisibleAt(s, cand, minV, maxV, out _)) return;
            float d = MathF.Abs(cand - x);
            if (d > tol + 1e-5f) return;
            if (d < bestD) { bestD = d; best = cand; }
        }

        // 1) 极值点 f'(x) = 0
        switch (s.Kind)
        {
            case StrokeKind.Quadratic:
                Consider(ElemFuncGeometry.EffectiveParamB(s), ExtremaSnapTolerance);
                break;
            case StrokeKind.CubicFunc:
            {
                float a = ElemFuncCubic.EffectiveParam(s);
                float h = ElemFuncCubic.EffectiveParamB(s);
                float p = ElemFuncCubic.EffectiveParamD(s);
                if (ElemFuncCubic.TryExtremaX(a, h, p, out float xl, out float xr))
                {
                    Consider(xl, ExtremaSnapTolerance);
                    Consider(xr, ExtremaSnapTolerance);
                }
                break;
            }
            case StrokeKind.NormalDist:
            {
                float mu = ElemFuncNormal.EffectiveMu(s);
                float sigma = ElemFuncNormal.EffectiveSigma(s);
                Consider(mu, ExtremaSnapTolerance);
                Consider(mu - sigma, ExtremaSnapTolerance);
                Consider(mu + sigma, ExtremaSnapTolerance);
                break;
            }
            case StrokeKind.CustomFunc:
                Consider(FindCustomExtremumSnap(s, x, minU, maxU, minV, maxV), ExtremaSnapTolerance);
                break;
            case StrokeKind.CheckFunc:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float b = ElemFuncGeometry.EffectiveParamB(s);
                if (a > 1e-6f && b > 1e-6f)
                {
                    float x0 = MathF.Sqrt(b / a);
                    Consider(x0, ExtremaSnapTolerance);
                    Consider(-x0, ExtremaSnapTolerance);
                }
                break;
            }
        }
        if (!float.IsNaN(best)) return best;

        // 2) 三角函数：π/2 整数倍 + 精确极值点
        if (IsTrigLike(s.Kind))
        {
            float halfPi = MathF.PI * 0.5f;
            if (halfPi > 1e-5f)
            {
                float k = MathF.Round(x / halfPi);
                Consider(k * halfPi, TrigPiHalfSnapTolerance);
            }
            float omega = MathF.Max(1e-4f, ElemFuncGeometry.EffectiveParamB(s));
            switch (s.Kind)
            {
                case StrokeKind.Sine:
                {
                    float k = MathF.Round((x * omega - MathF.PI * 0.5f) / MathF.PI);
                    Consider((MathF.PI * 0.5f + k * MathF.PI) / omega, ExtremaSnapTolerance);
                    break;
                }
                case StrokeKind.Cosine:
                {
                    float k = MathF.Round(x * omega / MathF.PI);
                    Consider(k * MathF.PI / omega, ExtremaSnapTolerance);
                    break;
                }
                case StrokeKind.Wave:
                {
                    float phi = ElemFuncGeometry.EffectiveParamC(s);
                    float k = MathF.Round((x * omega + phi - MathF.PI * 0.5f) / MathF.PI);
                    Consider((MathF.PI * 0.5f + k * MathF.PI - phi) / omega, ExtremaSnapTolerance);
                    break;
                }
            }
            if (!float.IsNaN(best)) return best;
        }

        // 3) 0.5 半整数（覆盖整数）
        float half = MathF.Round(x / StepSnap) * StepSnap;
        Consider(half, StepSnapTolerance);
        return float.IsNaN(best) ? x : best;
    }

    /// <summary>拖切点手柄：把指针局部坐标折成数学 x，落在定义域 / 视野内并按规则轻吸附。</summary>
    public static float XFromLocal(Stroke s, Vector2 local, bool snap = true)
    {
        if (s == null || s.Points.Count < 2) return 0f;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit,
            out float minU, out float maxU, out float minV, out float maxV);
        float u = (local.X - o.X) / MathF.Max(unit, 1e-4f);
        u = Math.Clamp(u, minU, maxU);
        u = ChooseVisibleX(s, u, minU, maxU, minV, maxV);
        return SnapX(s, u, minU, maxU, minV, maxV, snap);
    }

    /// <summary>切点手柄位置（局部坐标）。</summary>
    public static Vector2 HandleLocal(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        if (TryGetGeometry(s, out var g) && g.Valid) return g.PointLocal;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit,
            out float minU, out float maxU, out float minV, out float maxV);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, 0f, 0f);
    }

    // ---- 标签 / 胶囊读数 ------------------------------------------------------

    public static string FormatSlopeLabel(float slope)
        => "k = " + Num(slope);

    /// <summary>拖动胶囊读数：P(x, y)  k = …；k = 0 时明确提示切线水平。</summary>
    public static string FormatReadout(Stroke s, float x0)
    {
        if (!TryValueAndSlope(s, x0, out float y0, out float slope))
            return "P(" + FormatShort(x0) + ", 0)  k = 0";
        string res = "P(" + FormatShort(x0) + ", " + FormatShort(y0) + ")  k = " + FormatShort(slope);
        if (MathF.Abs(slope) < 5e-3f) res += "（切线水平）";
        return res;
    }

    public static string FormatReadout(Stroke s)
        => s == null ? "" : FormatReadout(s, EffectiveX0(s));

    /// <summary>切线相关元素（切点 / 线段）计入辅助外接，刷新无残影。</summary>
    public static void AddAuxBounds(ref RectF r, Stroke s)
    {
        if (s == null || !s.FuncShowTangent || s.PreviewNoAux) return;
        if (!TryGetGeometry(s, out var g) || !g.Valid) return;
        float pad = 8f;
        r.Add(g.PointLocal.X - pad, g.PointLocal.Y - pad);
        r.Add(g.PointLocal.X + pad, g.PointLocal.Y + pad);
        if (g.LineA != g.LineB)
        {
            r.Add(g.LineA.X, g.LineA.Y);
            r.Add(g.LineB.X, g.LineB.Y);
        }
    }
}
