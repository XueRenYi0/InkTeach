// [职责] 初等函数四向独立视野窗口 [minU,maxU]×[minV,maxV] 的坐标换算与 7 类函数精确采样裁剪。
// [测试] --unittest ElemFunc / ElemFuncBatch2

using System;
using System.Collections.Generic;
using System.Numerics;

namespace InkEngine;

internal static partial class ElemFuncGeometry
{
    /// <summary>正/负半宽半高：pos 来自 Points[1]，neg 来自 FuncNegHalfX/Y（NaN 或过小回对称）。</summary>
    public static void WindowHalfExtents(Stroke s, out float posX, out float posY,
        out float negX, out float negY)
    {
        // 旧版 3 点正余弦：按 P0 原点、P1/P2 换算出的外框参与四向窗口。
        if (ElemFuncTrig.TryLegacyFrame(s, out _, out _, out posX, out posY,
                out negX, out negY, out _, out _))
            return;
        var o = OriginLocal(s);
        var corner = s != null && s.Points.Count >= 2
            ? new Vector2(s.Points[1].X, s.Points[1].Y) : o;
        HalfSize(o, corner, out posX, out posY);
        negX = s != null && float.IsFinite(s.FuncNegHalfX) && s.FuncNegHalfX >= MinHalfLocal
            ? s.FuncNegHalfX : posX;
        negY = s != null && float.IsFinite(s.FuncNegHalfY) && s.FuncNegHalfY >= MinHalfLocal
            ? s.FuncNegHalfY : posY;
    }

    /// <summary>四向窗口版 BoxOf：正半宽来自 corner，负半宽来自 negX/negY（NaN 回对称）。</summary>
    public static RectF BoxOfWindow(Vector2 origin, Vector2 corner, float negHalfX, float negHalfY)
    {
        HalfSize(origin, corner, out float posX, out float posY);
        float negX = float.IsFinite(negHalfX) && negHalfX >= MinHalfLocal ? negHalfX : posX;
        float negY = float.IsFinite(negHalfY) && negHalfY >= MinHalfLocal ? negHalfY : posY;
        return new RectF
        {
            MinX = origin.X - negX, MinY = origin.Y - posY,
            MaxX = origin.X + posX, MaxY = origin.Y + negY,
        };
    }

    /// <summary>四向窗口：局部原点、单位格距、数学坐标 u∈[minU,maxU]、v∈[minV,maxV]。</summary>
    public static void LocalFrame4(Stroke s, out Vector2 o, out float unit,
        out float minU, out float maxU, out float minV, out float maxV)
    {
        o = OriginLocal(s);
        WindowHalfExtents(s, out float posX, out float posY, out float negX, out float negY);
        unit = GridUnitLocal(s);
        minU = -negX / unit;
        maxU = posX / unit;
        minV = -negY / unit;
        maxV = posY / unit;
    }

    /// <summary>四向窗口下的数学坐标 → 局部坐标（严格夹在 [minU,maxU]×[minV,maxV]）。</summary>
    internal static Vector2 ToLocal(Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float u, float v)
    {
        if (!float.IsFinite(u)) u = 0f;
        if (!float.IsFinite(v)) v = 0f;
        u = Math.Clamp(u, minU, maxU);
        v = Math.Clamp(v, minV, maxV);
        float x = Math.Clamp(o.X + u * unit, o.X + minU * unit, o.X + maxU * unit);
        float y = Math.Clamp(o.Y - v * unit, o.Y - maxV * unit, o.Y - minV * unit);
        return new Vector2(x, y);
    }

    public static List<List<Vector2>> SampleWindow(StrokeKind kind, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV,
        float rawParam, int segments = 0, float rawParamB = float.NaN, float rawParamC = float.NaN,
        float rawParamD = float.NaN, string customExpr = null, double customParamA = 1.0)
    {
        var result = new List<List<Vector2>>();
        if (!IsElemFuncKind(kind)) return result;
        float spanPx = MathF.Max(maxU - minU, maxV - minV) * unit;
        if (segments <= 0)
            segments = Math.Clamp((int)MathF.Ceiling(spanPx / 1.5f), 64, 520);
        float p = EffectiveParam(kind, rawParam);
        switch (kind)
        {
            case StrokeKind.Reciprocal:
                SampleReciprocal(o, unit, minU, maxU, minV, maxV, p, segments, result);
                break;
            case StrokeKind.Exponential:
                SampleExponential(o, unit, minU, maxU, minV, maxV, p, segments, result);
                break;
            case StrokeKind.Logarithmic:
                SampleLogarithmic(o, unit, minU, maxU, minV, maxV, p, segments, result);
                break;
            case StrokeKind.PowerFunc:
                SamplePower(o, unit, minU, maxU, minV, maxV, p, segments, result);
                break;
            case StrokeKind.Linear:
                ElemFuncBatch2.SampleLinear(o, unit, minU, maxU, minV, maxV, p,
                    ElemFuncBatch2.EffectiveParamB(kind, rawParamB), result);
                break;
            case StrokeKind.Quadratic:
                ElemFuncBatch2.SampleQuadratic(o, unit, minU, maxU, minV, maxV, p,
                    ElemFuncBatch2.EffectiveParamB(kind, rawParamB),
                    ElemFuncBatch2.EffectiveParamC(kind, rawParamC), segments, result);
                break;
            case StrokeKind.CheckFunc:
                ElemFuncBatch2.SampleCheck(o, unit, minU, maxU, minV, maxV, p,
                    ElemFuncBatch2.EffectiveParamB(kind, rawParamB), segments, result);
                break;
            case StrokeKind.CubicFunc:
                ElemFuncCubic.SampleCubic(o, unit, minU, maxU, minV, maxV, p,
                    ElemFuncCubic.EffectiveParamB(kind, rawParamB),
                    ElemFuncCubic.EffectiveParamC(kind, rawParamC),
                    ElemFuncCubic.EffectiveParamD(kind, rawParamD), segments, result);
                break;
            case StrokeKind.NormalDist:
                ElemFuncNormal.SampleNormal(o, unit, minU, maxU, minV, maxV, p,
                    ElemFuncNormal.EffectiveMu(kind, rawParamB), segments, result);
                break;
            case StrokeKind.CustomFunc:
                ElemFuncCustom.SampleCustom(customExpr, o, unit, minU, maxU, minV, maxV, result, customParamA);
                break;
            case StrokeKind.Wave:
            case StrokeKind.Sine:
            case StrokeKind.Cosine:
            case StrokeKind.Tangent:
                if (ElemFuncTrig.IsKind(kind))
                    ElemFuncTrig.SampleTrig(kind, o, unit, minU, maxU, minV, maxV, p,
                        EffectiveParamB(kind, rawParamB), result);
                else
                    ElemFuncWave.SampleWave(o, unit, minU, maxU, minV, maxV, p,
                        EffectiveParamB(kind, rawParamB), EffectiveParamC(kind, rawParamC),
                        EffectiveParamD(kind, rawParamD), result);
                break;
        }
        return result;
    }

    private static void SampleReciprocal(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float k, int n, List<List<Vector2>> result)
    {
        float absK = MathF.Abs(k);
        for (int side = 0; side < 2; side++)
        {
            float uSign = side == 0 ? 1f : -1f;
            float uAbsMax = side == 0 ? maxU : -minU;
            float vLimit = k * uSign > 0f ? maxV : -minV;
            if (!(vLimit > 1e-6f) || !(uAbsMax > 1e-6f)) continue;
            float uMin = absK / vLimit;
            if (!(uMin < uAbsMax)) continue;
            float ratio = uAbsMax / MathF.Max(uMin, 1e-6f);
            bool log = ratio > 1.001f;
            var pts = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float w = log ? uMin * MathF.Pow(ratio, t) : uMin + (uAbsMax - uMin) * t;
                float u = uSign * w;
                float v = k / MathF.Max(MathF.Abs(u), 1e-6f) * uSign;
                pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV, u, v));
            }
            AddBranch(result, pts);
        }
    }

    internal static bool ExpRange(float a, float minU, float maxU, float maxV,
        out float u0, out float u1)
    {
        float lnA = MathF.Log(a);
        float uClip = MathF.Log(MathF.Max(maxV, 1e-12f)) / lnA;
        if (a > 1f)
        {
            u0 = minU;
            u1 = MathF.Min(maxU, uClip);
        }
        else
        {
            u0 = MathF.Max(minU, uClip);
            u1 = maxU;
        }
        return u1 > u0;
    }

    internal static bool LogRange(float a, float maxU, float minV, float maxV,
        out float v0, out float v1)
    {
        float lnA = MathF.Log(a);
        float vClip = MathF.Log(MathF.Max(maxU, 1e-12f)) / lnA;
        if (a > 1f)
        {
            v0 = minV;
            v1 = MathF.Min(maxV, vClip);
        }
        else
        {
            v0 = MathF.Max(minV, vClip);
            v1 = maxV;
        }
        return v1 > v0;
    }

    private static void SampleExponential(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float a, int n, List<List<Vector2>> result)
    {
        if (MathF.Abs(a - 1f) < 1e-4f) return;
        if (!ExpRange(a, minU, maxU, maxV, out float u0, out float u1)) return;
        float lnA = MathF.Log(a);
        var ts = GridParams(u0, u1, Math.Max(24, n), 0f);
        var pts = new List<Vector2>(ts.Count);
        for (int i = 0; i < ts.Count; i++)
        {
            float u = ts[i];
            pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV, u, MathF.Exp(lnA * u)));
        }
        AddBranch(result, pts);
    }

    private static void SampleLogarithmic(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float a, int n, List<List<Vector2>> result)
    {
        if (MathF.Abs(a - 1f) < 1e-4f) return;
        if (!LogRange(a, maxU, minV, maxV, out float v0, out float v1)) return;
        float lnA = MathF.Log(a);
        var ts = GridParams(v0, v1, Math.Max(24, n), 0f);
        var pts = new List<Vector2>(ts.Count);
        for (int i = 0; i < ts.Count; i++)
        {
            float v = ts[i];
            pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV, MathF.Exp(lnA * v), v));
        }
        AddBranch(result, pts);
    }

    private static float PowInt(float x, int n)
    {
        float r = 1f;
        for (int i = 0; i < n; i++) r *= x;
        return r;
    }

    private static float SignedRoot(float x, float invN)
    {
        if (x < 0f) return -MathF.Pow(-x, invN);
        return MathF.Pow(x, invN);
    }

    private static void SamplePower(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float alpha, int n, List<List<Vector2>> result)
    {
        if (MathF.Abs(alpha) < 0.02f)
        {
            if (maxV < 1f - 1e-4f) return;
            var ts = GridParams(minU, maxU, Math.Max(16, n / 4), 1f);
            var pts = new List<Vector2>(ts.Count);
            for (int i = 0; i < ts.Count; i++)
                pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV, ts[i], 1f));
            AddBranch(result, pts);
            return;
        }
        if (MathF.Abs(alpha - 1f / 3f) < 0.02f)
        {
            float vLo = MathF.Max(minV, SignedRoot(minU, 1f / 3f));
            float vHi = MathF.Min(maxV, SignedRoot(maxU, 1f / 3f));
            if (!(vHi > vLo)) return;
            var vs = GridParams(vLo, vHi, Math.Max(48, n), 0f);
            var pts = new List<Vector2>(vs.Count);
            for (int i = 0; i < vs.Count; i++)
            {
                float v = vs[i];
                pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV, v * v * v, v));
            }
            AddBranch(result, pts);
            return;
        }
        if (MathF.Abs(alpha - 0.5f) < 0.02f)
        {
            float vMax = MathF.Min(maxV, MathF.Sqrt(maxU));
            if (!(vMax > 0f)) return;
            var vs = GridParams(0f, vMax, Math.Max(48, n), 1f);
            var pts = new List<Vector2>(vs.Count);
            for (int i = 0; i < vs.Count; i++)
            {
                float v = vs[i];
                pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV, v * v, v));
            }
            AddBranch(result, pts);
            return;
        }
        if (MathF.Abs(alpha + 0.5f) < 0.02f)
        {
            SamplePowerNegSqrt(o, unit, minU, maxU, minV, maxV, n, result);
            return;
        }
        int rounded = (int)MathF.Round(alpha);
        bool nearInt = MathF.Abs(alpha - rounded) < 0.02f;
        if (nearInt && rounded >= 1 && rounded <= 4)
        {
            SamplePowerPosInt(o, unit, minU, maxU, minV, maxV, rounded, Math.Max(48, n), result);
            return;
        }
        if (nearInt && rounded <= -1 && rounded >= -3)
        {
            SamplePowerNegInt(o, unit, minU, maxU, minV, maxV, -rounded, Math.Max(48, n), result);
            return;
        }
        SamplePowerGeneral(o, unit, minU, maxU, minV, maxV, alpha, Math.Max(48, n), result);
    }

    private static void SamplePowerPosInt(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, int exp, int n, List<List<Vector2>> result)
    {
        float lim = MathF.Pow(MathF.Max(maxV, 1e-6f), 1f / exp);
        float xLo = MathF.Max(minU, -lim), xHi = MathF.Min(maxU, lim);
        if (exp % 2 == 1)
        {
            float loByV = minV <= 0f
                ? -MathF.Pow(MathF.Max(-minV, 1e-6f), 1f / exp)
                : MathF.Pow(minV, 1f / exp);
            xLo = MathF.Max(minU, loByV);
        }
        if (!(xHi > xLo)) return;
        var xs = GridParams(xLo, xHi, n, 0f, 1f, -1f);
        var pts = new List<Vector2>(xs.Count);
        for (int i = 0; i < xs.Count; i++)
            pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV, xs[i], PowInt(xs[i], exp)));
        AddBranch(result, pts);
    }

    private static void SamplePowerNegInt(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, int m, int n, List<List<Vector2>> result)
    {
        for (int side = 0; side < 2; side++)
        {
            float uSign = side == 0 ? 1f : -1f;
            float uAbsMax = side == 0 ? maxU : -minU;
            float vSign = side == 0 || m % 2 == 0 ? 1f : -1f;
            float vLimit = vSign > 0f ? maxV : -minV;
            if (!(vLimit > 1e-6f) || !(uAbsMax > 1e-6f)) continue;
            float xMin = MathF.Pow(1f / vLimit, 1f / m);
            if (!(xMin < uAbsMax - 1e-6f)) continue;
            float ratio = uAbsMax / MathF.Max(xMin, 1e-6f);
            bool log = ratio > 1.001f;
            var pts = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float w = log ? xMin * MathF.Pow(ratio, t) : xMin + (uAbsMax - xMin) * t;
                pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV,
                    uSign * w, vSign / PowInt(w, m)));
            }
            AddBranch(result, pts);
        }
    }

    private static void SamplePowerNegSqrt(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, int n, List<List<Vector2>> result)
    {
        float vLo = 1f / MathF.Sqrt(MathF.Max(maxU, 1e-6f));
        if (!(vLo < maxV)) return;
        float ratio = maxV / MathF.Max(vLo, 1e-6f);
        bool log = ratio > 1.001f;
        var pts = new List<Vector2>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float v = log ? vLo * MathF.Pow(ratio, t) : vLo + (maxV - vLo) * t;
            pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV, 1f / (v * v), v));
        }
        AddBranch(result, pts);
    }

    private static void SamplePowerGeneral(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float alpha, int n, List<List<Vector2>> result)
    {
        if (alpha > 0f)
        {
            float xMax = MathF.Min(maxU, MathF.Pow(MathF.Max(maxV, 1e-6f), 1f / alpha));
            if (!(xMax > 0f)) return;
            var pts = new List<Vector2>(n + 1);
            bool densify = alpha < 1f;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float x = xMax * (densify ? t * t : t);
                pts.Add(ToLocal(o, unit, minU, maxU, minV, maxV, x, MathF.Pow(x, alpha)));
            }
            AddBranch(result, pts);
            return;
        }
        float xMin = MathF.Pow(MathF.Max(maxV, 1e-6f), 1f / alpha);
        if (!(xMin < maxU - 1e-6f)) return;
        float ratio = maxU / MathF.Max(xMin, 1e-6f);
        bool log = ratio > 1.001f;
        var neg = new List<Vector2>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float x = log ? xMin * MathF.Pow(ratio, t) : xMin + (maxU - xMin) * t;
            neg.Add(ToLocal(o, unit, minU, maxU, minV, maxV, x, MathF.Pow(x, alpha)));
        }
        AddBranch(result, neg);
    }

    private static void AddBranch(List<List<Vector2>> result, List<Vector2> pts)
    {
        if (pts != null && pts.Count >= 2) result.Add(pts);
    }

    private static List<float> GridParams(float t0, float t1, int n, params float[] extra)
    {
        var ts = new List<float>(n + extra.Length + 2);
        if (!(t1 > t0) || n < 1) return ts;
        for (int i = 0; i <= n; i++) ts.Add(t0 + (t1 - t0) * i / n);
        float span = t1 - t0;
        for (int e = 0; e < extra.Length; e++)
        {
            float v = extra[e];
            if (v < t0 || v > t1) continue;
            bool dup = false;
            for (int i = 0; i < ts.Count; i++)
                if (MathF.Abs(ts[i] - v) <= 1e-4f * span) { dup = true; break; }
            if (!dup) ts.Add(v);
        }
        ts.Sort();
        return ts;
    }
}
