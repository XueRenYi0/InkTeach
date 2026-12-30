// [职责] 初等函数（反比例/指数/对数/幂函数）纯数学几何采样、严格裁剪、辅助层与解析式格式化。
// [测试] --unittest ElemFunc

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal static partial class ElemFuncGeometry
{
    public const float MinHalfLocal = 4f;
    public const float DefaultParam = 2f;
    public const float ReciprocalKMin = 0.25f;
    public const float ReciprocalKMax = 12f;
    public const float BaseMin = 0.1f;
    public const float BaseMax = 10f;
    public const float BaseGapLow = 0.92f;
    public const float BaseGapHigh = 1.08f;
    public const float PowerAlphaMin = -3f;
    public const float PowerAlphaMax = 4f;
    public const float KeyDotRadius = 2.2f;

    /// <summary>幂函数面板经典 8 档（连续值仍走 FuncParam）。</summary>
    public static readonly float[] ClassicPowerAlphas =
        { -2f, -1f, -0.5f, 1f / 3f, 0.5f, 1f, 2f, 3f };

    public static bool IsElemFuncKind(StrokeKind kind)
        => kind is StrokeKind.Reciprocal or StrokeKind.Exponential
                or StrokeKind.Logarithmic or StrokeKind.PowerFunc
                or StrokeKind.Linear or StrokeKind.Quadratic or StrokeKind.CubicFunc
                or StrokeKind.CheckFunc or StrokeKind.NormalDist or StrokeKind.CustomFunc
                or StrokeKind.Wave
                or StrokeKind.Sine or StrokeKind.Cosine or StrokeKind.Tangent;

    public static bool IsElemFunc(Stroke s) => s != null && IsElemFuncKind(s.Kind);

    /// <summary>各类函数默认参数：反比例 k=2、指数/对数底 a=2、幂函数 α=2。</summary>
    public static float EffectiveParam(StrokeKind kind, float raw)
    {
        switch (kind)
        {
            case StrokeKind.Reciprocal:
            {
                float k = float.IsFinite(raw) ? raw : DefaultParam;
                k = Math.Clamp(k, -ReciprocalKMax, ReciprocalKMax);
                if (MathF.Abs(k) < ReciprocalKMin)
                    k = (k < 0f ? -1f : 1f) * ReciprocalKMin;
                return k;
            }
            case StrokeKind.Exponential:
            case StrokeKind.Logarithmic:
            {
                float a = float.IsFinite(raw) ? raw : DefaultParam;
                a = Math.Clamp(a, BaseMin, BaseMax);
                if (a >= BaseGapLow && a <= BaseGapHigh)
                    a = a < 1f ? BaseGapLow : BaseGapHigh;
                return a;
            }
            case StrokeKind.PowerFunc:
            {
                float al = float.IsFinite(raw) ? raw : DefaultParam;
                return Math.Clamp(al, PowerAlphaMin, PowerAlphaMax);
            }
            case StrokeKind.Linear:
            case StrokeKind.Quadratic:
            case StrokeKind.CheckFunc:
                return ElemFuncBatch2.EffectiveParam(kind, raw);
            case StrokeKind.CubicFunc:
                return ElemFuncCubic.EffectiveParam(kind, raw);
            case StrokeKind.NormalDist:
                return ElemFuncNormal.EffectiveSigma(kind, raw);
            case StrokeKind.Wave:
                return ElemFuncWave.EffectiveA(kind, raw);
            case StrokeKind.Sine:
            case StrokeKind.Cosine:
            case StrokeKind.Tangent:
                return ElemFuncTrig.EffectiveA(kind, raw);
            default:
                return float.IsFinite(raw) ? raw : DefaultParam;
        }
    }

    public static float EffectiveParamB(StrokeKind kind, float raw)
    {
        if (kind == StrokeKind.Wave)
            return ElemFuncWave.EffectiveOmega(kind, raw);
        if (ElemFuncTrig.IsKind(kind))
            return ElemFuncTrig.EffectiveOmega(kind, raw);
        if (kind == StrokeKind.CubicFunc)
            return ElemFuncCubic.EffectiveParamB(kind, raw);
        if (kind == StrokeKind.NormalDist)
            return ElemFuncNormal.EffectiveMu(kind, raw);
        return ElemFuncBatch2.EffectiveParamB(kind, raw);
    }

    public static float EffectiveParamB(Stroke s)
    {
        if (s == null) return 0f;
        if (s.Kind == StrokeKind.NormalDist)
            return ElemFuncNormal.EffectiveMu(s.Kind, s.FuncParamB);
        if (ElemFuncTrig.TryLegacyFrame(s, out _, out _, out _, out _, out _, out _,
                out _, out float legacyOmega))
            return legacyOmega;
        return s.Kind == StrokeKind.Wave
            ? ElemFuncWave.EffectiveOmega(s.Kind, s.FuncParamB)
            : EffectiveParamB(s.Kind, s.FuncParamB);
    }

    public static float EffectiveParamC(StrokeKind kind, float raw)
    {
        if (kind == StrokeKind.Wave)
            return ElemFuncWave.EffectivePhi(kind, raw);
        if (ElemFuncTrig.IsKind(kind)) return 0f;
        if (kind == StrokeKind.CubicFunc) return ElemFuncCubic.EffectiveParamC(kind, raw);
        return ElemFuncBatch2.EffectiveParamC(kind, raw);
    }

    public static float EffectiveParamC(Stroke s)
    {
        if (s == null) return 0f;
        if (ElemFuncTrig.IsKind(s.Kind)) return 0f;
        if (s.Kind == StrokeKind.CubicFunc) return ElemFuncCubic.EffectiveParamC(s);
        return s.Kind == StrokeKind.Wave
            ? ElemFuncWave.EffectivePhi(s.Kind, s.FuncParamC)
            : ElemFuncBatch2.EffectiveParamC(s.Kind, s.FuncParamC);
    }

    public static float EffectiveParamD(StrokeKind kind, float raw)
    {
        if (kind == StrokeKind.Wave)
            return ElemFuncWave.EffectiveB(kind, raw);
        if (ElemFuncTrig.IsKind(kind)) return 0f;
        if (kind == StrokeKind.CubicFunc) return ElemFuncCubic.EffectiveParamD(kind, raw);
        return float.IsFinite(raw) ? raw : 0f;
    }

    public static float EffectiveParamD(Stroke s)
        => s == null ? 0f : EffectiveParamD(s.Kind, s.FuncParamD);

    public static float EffectiveParam(Stroke s)
    {
        if (s == null) return DefaultParam;
        if (s.Kind == StrokeKind.NormalDist)
            return ElemFuncNormal.EffectiveSigma(s.Kind, s.FuncParam);
        if (ElemFuncTrig.TryLegacyFrame(s, out _, out _, out _, out _, out _, out _,
                out float legacyA, out _))
            return EffectiveParam(s.Kind, legacyA);
        return EffectiveParam(s.Kind, s.FuncParam);
    }

    public static Vector2 OriginLocal(Stroke s)
        => s != null && s.Points.Count > 0
            ? new Vector2(s.Points[0].X, s.Points[0].Y) : Vector2.Zero;

    private static void HalfSize(Vector2 origin, Vector2 corner, out float halfX, out float halfY)
    {
        halfX = MathF.Max(MinHalfLocal, MathF.Abs(corner.X - origin.X));
        halfY = MathF.Max(MinHalfLocal, MathF.Abs(corner.Y - origin.Y));
    }

    public static float GridUnitLocal(Stroke s)
    {
        if (s == null) return 8f;
        if (float.IsFinite(s.FuncUnitLocal) && s.FuncUnitLocal >= 4f) return s.FuncUnitLocal;
        if (ElemFuncTrig.TryLegacyFrame(s, out _, out float legacyUnit, out _, out _, out _, out _,
                out _, out _))
            return legacyUnit;
        if (s.Points.Count < 2) return 8f;
        HalfSize(OriginLocal(s),
            new Vector2(s.Points[1].X, s.Points[1].Y), out float hx, out float hy);
        return MathF.Max(8f, MathF.Min(hx, hy) / 3.5f);
    }

    /// <summary>局部裁剪框（局部坐标，以原点为中心、半宽半高都过下限）。</summary>
    public static RectF BoxOf(Vector2 origin, Vector2 corner)
    {
        HalfSize(origin, corner, out float hx, out float hy);
        return new RectF
        {
            MinX = origin.X - hx, MinY = origin.Y - hy,
            MaxX = origin.X + hx, MaxY = origin.Y + hy,
        };
    }

    public static RectF BoxLocal(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return RectF.Empty;
        var o = OriginLocal(s);
        WindowHalfExtents(s, out float posX, out float posY, out float negX, out float negY);
        return new RectF
        {
            MinX = o.X - negX, MinY = o.Y - posY,
            MaxX = o.X + posX, MaxY = o.Y + negY,
        };
    }

    internal static Vector2 ToLocal(Vector2 o, float unit, float maxU, float maxV, float u, float v)
        => ToLocal(o, unit, -maxU, maxU, -maxV, maxV, u, v);

    public static List<List<Vector2>> MainPolylines(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return new List<List<Vector2>>();
        if (ElemFuncTransform.IsActive(s)) return ElemFuncTransform.SampleTransformed(s);
        LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float rp = EffectiveParam(s);
        float rpb = EffectiveParamB(s);
        float rpc = EffectiveParamC(s);
        float rpd = EffectiveParamD(s);
        return SampleWindow(s.Kind, o, unit, minU, maxU, minV, maxV,
            rp, 0, rpb, rpc, rpd, s.CustomFuncExpr, ElemFuncCustom.EffectiveParamA(s));
    }

    public static List<List<Vector2>> Sample(StrokeKind kind, Vector2 origin, Vector2 corner,
                                             float rawParam, int segments = 0,
                                             float funcUnitLocal = float.NaN,
                                             float rawParamB = float.NaN,
                                             float rawParamC = float.NaN,
                                             float funcNegHalfX = float.NaN,
                                             float funcNegHalfY = float.NaN,
                                             float rawParamD = float.NaN,
                                             string customExpr = null,
                                             double customParamA = 1.0)
    {
        var result = new List<List<Vector2>>();
        if (!IsElemFuncKind(kind)) return result;
        HalfSize(origin, corner, out float halfX, out float halfY);
        var o = origin;
        float unit = float.IsFinite(funcUnitLocal) && funcUnitLocal >= 4f
            ? funcUnitLocal
            : MathF.Max(8f, MathF.Min(halfX, halfY) / 3.5f);
        float negX = float.IsFinite(funcNegHalfX) && funcNegHalfX >= MinHalfLocal
            ? funcNegHalfX : halfX;
        float negY = float.IsFinite(funcNegHalfY) && funcNegHalfY >= MinHalfLocal
            ? funcNegHalfY : halfY;
        return SampleWindow(kind, o, unit, -negX / unit, halfX / unit, -negY / unit, halfY / unit,
            rawParam, segments, rawParamB, rawParamC, rawParamD, customExpr, customParamA);
    }

    /// <summary>同底反函数采样（指数 ↔ 对数），局部框与底数与原对象一致（四向窗口）。</summary>
    public static List<List<Vector2>> InversePolylines(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return new List<List<Vector2>>();
        StrokeKind other = s.Kind switch
        {
            StrokeKind.Exponential => StrokeKind.Logarithmic,
            StrokeKind.Logarithmic => StrokeKind.Exponential,
            _ => s.Kind,
        };
        if (other == s.Kind) return new List<List<Vector2>>();
        return Sample(other, OriginLocal(s), new Vector2(s.Points[1].X, s.Points[1].Y),
                      s.FuncParam, 0, s.FuncUnitLocal, float.NaN, float.NaN,
                      s.FuncNegHalfX, s.FuncNegHalfY);
    }

    public static bool TryDiagonalLocal(Stroke s, out Vector2 a, out Vector2 b)
    {
        a = b = default;
        if (s == null || s.Points.Count < 2) return false;
        LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float lo = MathF.Max(minU, minV);
        float hi = MathF.Min(maxU, maxV);
        if (!(hi > lo + 1e-4f)) return false;
        a = ToLocal(o, unit, minU, maxU, minV, maxV, lo, lo);
        b = ToLocal(o, unit, minU, maxU, minV, maxV, hi, hi);
        return true;
    }

    /// <summary>渐近线（局部坐标，几何本身不看开关；调用方按 ShowAsymptotes 决定画不画）。</summary>
    public static List<(Vector2 a, Vector2 b)> AsymptoteLines(Stroke s)
    {
        var list = new List<(Vector2 a, Vector2 b)>();
        if (s == null || s.Points.Count < 2 || !IsElemFuncKind(s.Kind)) return list;
        LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float right = maxU * unit, left = -minU * unit;
        float top = maxV * unit, bottom = -minV * unit;
        float m = unit * 0.18f;
        void AddV() => list.Add((new Vector2(o.X, o.Y - top - m),
                                 new Vector2(o.X, o.Y + bottom + m)));
        void AddH() => list.Add((new Vector2(o.X - left - m, o.Y),
                                 new Vector2(o.X + right + m, o.Y)));
        switch (s.Kind)
        {
            case StrokeKind.Reciprocal:
                AddV(); AddH();
                break;
            case StrokeKind.Exponential:
                AddH();
                break;
            case StrokeKind.Logarithmic:
                AddV();
                break;
            case StrokeKind.PowerFunc:
                if (EffectiveParam(s) < 0f) { AddV(); AddH(); }
                break;
            case StrokeKind.Quadratic:
            case StrokeKind.CheckFunc:
                ElemFuncBatch2.AddAsymptoteLines(s.Kind, o, unit, minU, maxU, minV, maxV,
                    EffectiveParam(s), EffectiveParamB(s), EffectiveParamC(s), list);
                break;
            case StrokeKind.Tangent:
                ElemFuncTrig.AsymptoteLines(o, unit, minU, maxU, minV, maxV,
                    EffectiveParamB(s), list);
                break;
        }
        return list;
    }

    /// <summary>反比例面积矩形轮廓：O → x 轴垂足 → P → y 轴垂足 → O（演示与常驻共用）。</summary>
    public static List<Vector2> ReciprocalAreaRectLocal(Stroke s)
    {
        var pts = new List<Vector2>();
        if (s == null || s.Points.Count < 2 || s.Kind != StrokeKind.Reciprocal) return pts;
        var o = OriginLocal(s);
        var p = PointLocal(s);
        pts.Add(o);
        pts.Add(new Vector2(p.X, o.Y));
        pts.Add(p);
        pts.Add(new Vector2(o.X, p.Y));
        pts.Add(o);
        return pts;
    }

    internal static void LocalFrame(Stroke s, out Vector2 o, out float unit,
        out float maxU, out float maxV)
        => LocalFrame4(s, out o, out unit, out _, out maxU, out _, out maxV);

    /// <summary>
    /// 常驻动点 P（局部坐标）。反比例：FuncPointU = 数学 x（NaN → +√|k|，第一象限/第四象限）；
    /// 指数/对数：FuncPointU = 可见参数域的比例 t（NaN → 0.5）。始终落在曲线且在框内。
    /// </summary>
    public static Vector2 PointLocal(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        switch (s.Kind)
        {
            case StrokeKind.Reciprocal:
            {
                float k = EffectiveParam(s);
                float absK = MathF.Abs(k);
                float defaultRaw = MathF.Min(maxU * 0.75f, 1.5f * MathF.Sqrt(absK));
                float raw = float.IsFinite(s.FuncPointU) && MathF.Abs(s.FuncPointU) > 1e-4f
                    ? s.FuncPointU : defaultRaw;
                float sign = raw < 0f ? -1f : 1f;
                float uAbsMax = sign > 0f ? maxU : -minU;
                float vLimit = k * sign > 0f ? maxV : -minV;
                float xMin = absK / MathF.Max(vLimit, 1e-4f);
                if (!(xMin <= uAbsMax)) return o;
                float x = Math.Clamp(MathF.Abs(raw), xMin, uAbsMax);
                float u = sign * x;
                return ToLocal(o, unit, minU, maxU, minV, maxV, u, k / u);
            }
            case StrokeKind.Exponential:
            {
                float a = EffectiveParam(s);
                if (MathF.Abs(a - 1f) < 1e-4f
                    || !ExpRange(a, minU, maxU, maxV, out float u0, out float u1))
                    return o;
                float t = float.IsFinite(s.FuncPointU) ? Math.Clamp(s.FuncPointU, 0f, 1f) : 0.5f;
                float u = u0 + (u1 - u0) * t;
                return ToLocal(o, unit, minU, maxU, minV, maxV, u, MathF.Pow(a, u));
            }
            case StrokeKind.Logarithmic:
            {
                float a = EffectiveParam(s);
                if (MathF.Abs(a - 1f) < 1e-4f
                    || !LogRange(a, maxU, minV, maxV, out float v0, out float v1))
                    return o;
                float t = float.IsFinite(s.FuncPointU) ? Math.Clamp(s.FuncPointU, 0f, 1f) : 0.5f;
                float v = v0 + (v1 - v0) * t;
                return ToLocal(o, unit, minU, maxU, minV, maxV, MathF.Pow(a, v), v);
            }
            case StrokeKind.PowerFunc:
            {
                float alpha = EffectiveParam(s);
                float raw = float.IsFinite(s.FuncPointU) && s.FuncPointU > 0f ? s.FuncPointU : 1f;
                if (MathF.Abs(alpha) < 0.02f)
                {
                    if (maxV < 1f - 1e-4f) return o;
                    float x = Math.Clamp(raw, 1e-4f, MathF.Max(1e-4f, maxU));
                    return ToLocal(o, unit, minU, maxU, minV, maxV, x, 1f);
                }
                float xLo = alpha < 0f ? MathF.Pow(MathF.Max(maxV, 1e-6f), 1f / alpha) : 1e-4f;
                float xHi = alpha > 0f
                    ? MathF.Min(maxU, MathF.Pow(MathF.Max(maxV, 1e-6f), 1f / alpha))
                    : maxU;
                if (!(xHi > xLo)) return o;
                float xv = Math.Clamp(raw, xLo, xHi);
                float vv = MathF.Pow(xv, alpha);
                return ToLocal(o, unit, minU, maxU, minV, maxV, xv, vv);
            }
            default:
                return o;
        }
    }

    /// <summary>定点（实心小圆点）集合：旧四类单点（指数 (0,1)、对数 (1,0)、幂函数 (1,1)）；新三类可多点。</summary>
    public static List<Vector2> KeyPointsLocal(Stroke s)
    {
        var list = new List<Vector2>();
        if (s == null || s.Points.Count < 2) return list;
        if (ElemFuncTransform.IsActive(s)) return list;
        if (s.Kind is StrokeKind.NormalDist or StrokeKind.CustomFunc) return list;
        if (s.Kind == StrokeKind.CubicFunc)
        {
            if (!s.FocusTriangle) return list;
            LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
                out float minV, out float maxV);
            return ElemFuncCubic.KeyPoints(s, o, unit, minU, maxU, minV, maxV);
        }
        if (ElemFuncBatch2.IsKind(s.Kind))
        {
            LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
                out float minV, out float maxV);
            return ElemFuncBatch2.KeyPoints(s, o, unit, minU, maxU, minV, maxV);
        }
        if (TryKeyPointLocal(s, out var kp)) list.Add(kp);
        return list;
    }

    /// <summary>定点（实心小圆点）：指数 (0,1)、对数 (1,0)、幂函数 (1,1)；在框外不画。新三类取首颗关键点。</summary>
    public static bool TryKeyPointLocal(Stroke s, out Vector2 local)
    {
        local = default;
        if (s == null || s.Points.Count < 2) return false;
        LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        switch (s.Kind)
        {
            case StrokeKind.Exponential:
                if (maxV < 1f - 1e-4f || minV > 1f + 1e-4f) return false;
                local = ToLocal(o, unit, minU, maxU, minV, maxV, 0f, 1f);
                return true;
            case StrokeKind.Logarithmic:
                if (maxU < 1f - 1e-4f || minU > 1f + 1e-4f) return false;
                local = ToLocal(o, unit, minU, maxU, minV, maxV, 1f, 0f);
                return true;
            case StrokeKind.PowerFunc:
                if (maxU < 1f - 1e-4f || maxV < 1f - 1e-4f
                    || minU > 1f + 1e-4f || minV > 1f + 1e-4f) return false;
                local = ToLocal(o, unit, minU, maxU, minV, maxV, 1f, 1f);
                return true;
            case StrokeKind.Linear:
            case StrokeKind.Quadratic:
            case StrokeKind.CheckFunc:
            {
                var pts = ElemFuncBatch2.KeyPoints(s, o, unit, minU, maxU, minV, maxV);
                if (pts.Count == 0) return false;
                local = pts[0];
                return true;
            }
            case StrokeKind.CubicFunc:
            {
                if (!s.FocusTriangle) return false;
                var pts = ElemFuncCubic.KeyPoints(s, o, unit, minU, maxU, minV, maxV);
                if (pts.Count == 0) return false;
                local = pts[0];
                return true;
            }
            default:
                return false;
        }
    }

    // ---- 解析式格式化 ---------------------------------------------------------

    private static bool Near(float a, float b, float tol) => MathF.Abs(a - b) <= tol;

    private static string Num(float v)
    {
        if (MathF.Abs(v) < 5e-4f) return "0";
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static bool TryRational(float value, out int p, out int q)
    {
        p = 0; q = 0;
        float sign = value < 0f ? -1f : 1f;
        float av = MathF.Abs(value);
        for (int den = 2; den <= 10; den++)
        {
            int num = (int)MathF.Round(av * den);
            if (num <= 0) continue;
            if (MathF.Abs(av - num / (float)den) <= 0.002f)
            {
                p = (int)sign * num; q = den;
                return true;
            }
        }
        return false;
    }

    private static string Superscript(int v)
    {
        const string digits = "⁰¹²³⁴⁵⁶⁷⁸⁹";
        if (v == 0) return "⁰";
        bool neg = v < 0;
        if (neg) v = -v;
        var chars = new Stack<char>();
        while (v > 0) { chars.Push(digits[v % 10]); v /= 10; }
        var s = neg ? "⁻" : "";
        while (chars.Count > 0) s += chars.Pop();
        return s;
    }

    private static string Subscript(int v)
    {
        const string digits = "₀₁₂₃₄₅₆₇₈₉";
        if (v == 0) return "₀";
        var chars = new Stack<char>();
        while (v > 0) { chars.Push(digits[v % 10]); v /= 10; }
        var s = "";
        while (chars.Count > 0) s += chars.Pop();
        return s;
    }

    private static string ExpBase(float a)
    {
        if (Near(a, MathF.E, 0.03f)) return "e";
        int rounded = (int)MathF.Round(a);
        if (MathF.Abs(a - rounded) < 0.002f && rounded >= 1) return Num(rounded);
        if (TryRational(a, out int p, out int q)) return "(" + p + "/" + q + ")";
        return Num(a);
    }

    public static string FormatFormula(StrokeKind kind, float rawParam, float rawB, float rawC,
        float rawD = float.NaN)
    {
        if (kind == StrokeKind.NormalDist)
            return ElemFuncNormal.FormatFormula(kind, rawParam, rawB);
        if (kind == StrokeKind.CustomFunc)
            return ElemFuncCustom.FormatFormula((string)null);
        if (kind == StrokeKind.Wave)
            return ElemFuncWave.FormatFormula(kind, rawParam, rawB, rawC, rawD);
        if (ElemFuncTrig.IsKind(kind))
            return ElemFuncTrig.FormatFormula(kind, rawParam, rawB);
        if (kind == StrokeKind.CubicFunc)
            return ElemFuncCubic.FormatFormula(kind, rawParam, rawB, rawC, rawD);
        return ElemFuncBatch2.FormatFormula(kind, rawParam, rawB, rawC);
    }

    public static string FormatFormula(Stroke s)
    {
        if (s == null) return "";
        string text;
        if (s.Kind == StrokeKind.NormalDist) text = ElemFuncNormal.FormatFormula(s);
        else if (s.Kind == StrokeKind.CustomFunc)
        {
            text = ElemFuncCustom.FormatFormula(s.CustomFuncExpr);
            if (ElemFuncTransform.IsActive(s)) text = ElemFuncTransform.WrapFormula(s, text);
            return ElemFuncCustom.AppendParamLabel(s, text);
        }
        else if (s.Kind == StrokeKind.Wave) text = ElemFuncWave.FormatFormula(s);
        else if (ElemFuncTrig.IsKind(s.Kind)) text = ElemFuncTrig.FormatFormula(s);
        else if (s.Kind == StrokeKind.CubicFunc) text = ElemFuncCubic.FormatFormula(s);
        else text = s.Kind is StrokeKind.Linear or StrokeKind.Quadratic or StrokeKind.CheckFunc
            ? ElemFuncBatch2.FormatFormula(s.Kind, s.FuncParam, s.FuncParamB, s.FuncParamC)
            : FormatFormula(s.Kind, s.FuncParam);
        return ElemFuncTransform.IsActive(s) ? ElemFuncTransform.WrapFormula(s, text) : text;
    }

    public static string FormatFormula(StrokeKind kind, float rawParam)
    {
        if (kind == StrokeKind.NormalDist)
            return ElemFuncNormal.FormatFormula(kind, rawParam, float.NaN);
        if (kind == StrokeKind.CustomFunc)
            return ElemFuncCustom.FormatFormula(ElemFuncCustom.DefaultExpression);
        if (kind == StrokeKind.Wave)
            return ElemFuncWave.FormatFormula(kind, rawParam, float.NaN, float.NaN, float.NaN);
        if (ElemFuncTrig.IsKind(kind))
            return ElemFuncTrig.FormatFormula(kind, rawParam, float.NaN);
        if (kind == StrokeKind.CubicFunc)
            return ElemFuncCubic.FormatFormula(kind, rawParam, float.NaN, float.NaN, float.NaN);
        if (ElemFuncBatch2.IsKind(kind))
            return ElemFuncBatch2.FormatFormula(kind, rawParam, float.NaN, float.NaN);
        float p = EffectiveParam(kind, rawParam);
        switch (kind)
        {
            case StrokeKind.Reciprocal:
                return "y = " + Num(p) + "/x";

            case StrokeKind.Exponential:
                return "y = " + ExpBase(p) + "^x";

            case StrokeKind.Logarithmic:
            {
                if (Near(p, MathF.E, 0.03f)) return "y = ln x";
                int rounded = (int)MathF.Round(p);
                if (MathF.Abs(p - rounded) < 0.002f && rounded >= 1)
                    return "y = log" + Subscript(rounded) + "x";
                if (TryRational(p, out int num, out int den))
                    return "y = log_(" + num + "/" + den + ") x";
                return "y = log_(" + Num(p) + ") x";
            }

            case StrokeKind.PowerFunc:
            {
                int rounded = (int)MathF.Round(p);
                if (MathF.Abs(p - rounded) < 0.02f)
                {
                    if (rounded == 1) return "y = x";
                    if (rounded == 0) return "y = 1";
                    return "y = x" + Superscript(rounded);
                }
                if (MathF.Abs(p - 1f / 3f) < 0.02f) return "y = x^(1/3)";
                if (MathF.Abs(p - 0.5f) < 0.02f) return "y = x^(1/2)";
                if (MathF.Abs(p + 0.5f) < 0.02f) return "y = x^(-1/2)";
                if (TryRational(p, out int num, out int den))
                    return "y = x^(" + num + "/" + den + ")";
                return "y = x^(" + Num(p) + ")";
            }

            default:
                return "";
        }
    }
}
