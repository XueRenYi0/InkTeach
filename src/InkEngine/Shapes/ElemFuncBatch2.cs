// [职责] 初等函数第二批（一次函数 / 二次函数 / 对勾函数）纯数学采样、精确裁剪、辅助线、关键点、手柄反解与解析式格式化。
// [测试] --unittest ElemFuncBatch2

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal static class ElemFuncBatch2
{
    public const float LinearKMin = -10f;
    public const float LinearKMax = 10f;
    public const float LinearBMin = -12f;
    public const float LinearBMax = 12f;
    public const float QuadraticAMin = -6f;
    public const float QuadraticAMax = 6f;
    public const float QuadraticAGap = 0.1f;
    public const float QuadraticHMin = -10f;
    public const float QuadraticHMax = 10f;
    public const float QuadraticKMin = -10f;
    public const float QuadraticKMax = 10f;
    public const float CheckAMin = 0.2f;
    public const float CheckAMax = 4f;
    public const float CheckBMin = 0.2f;
    public const float CheckBMax = 12f;
    public const float StepSnap = 0.5f;
    public const float StepSnapTol = 0.06f;

    public static bool IsKind(StrokeKind kind)
        => kind is StrokeKind.Linear or StrokeKind.Quadratic or StrokeKind.CheckFunc;

    private static float ClampDefault(float raw, float def, float lo, float hi)
        => Math.Clamp(float.IsFinite(raw) ? raw : def, lo, hi);

    public static float EffectiveParam(StrokeKind kind, float raw)
    {
        switch (kind)
        {
            case StrokeKind.Linear:
                return ClampDefault(raw, 1f, LinearKMin, LinearKMax);
            case StrokeKind.Quadratic:
            {
                float a = ClampDefault(raw, 1f, QuadraticAMin, QuadraticAMax);
                if (MathF.Abs(a) < QuadraticAGap)
                    a = (a < 0f ? -1f : 1f) * QuadraticAGap;
                return a;
            }
            case StrokeKind.CheckFunc:
                return ClampDefault(raw, 1f, CheckAMin, CheckAMax);
            default:
                return float.IsFinite(raw) ? raw : 1f;
        }
    }

    public static float EffectiveParamB(StrokeKind kind, float raw)
    {
        switch (kind)
        {
            case StrokeKind.Linear:
                return ClampDefault(raw, 1f, LinearBMin, LinearBMax);
            case StrokeKind.Quadratic:
                return ClampDefault(raw, 0f, QuadraticHMin, QuadraticHMax);
            case StrokeKind.CheckFunc:
                return ClampDefault(raw, 1f, CheckBMin, CheckBMax);
            default:
                return float.IsFinite(raw) ? raw : 0f;
        }
    }

    public static float EffectiveParamC(StrokeKind kind, float raw)
    {
        return kind == StrokeKind.Quadratic
            ? ClampDefault(raw, -1f, QuadraticKMin, QuadraticKMax)
            : (float.IsFinite(raw) ? raw : 0f);
    }

    public static float SnapHalf(float v)
    {
        if (!float.IsFinite(v)) return v;
        float snapped = MathF.Round(v / StepSnap) * StepSnap;
        return MathF.Abs(v - snapped) <= StepSnapTol + 1e-5f ? snapped : v;
    }

    // ---- 一次函数 y = kx + b -------------------------------------------------

    public static bool TryLinearClip(float k, float b, float minU, float maxU,
                                     float minV, float maxV, out float ua, out float ub)
    {
        ua = minU; ub = maxU;
        if (MathF.Abs(k) < 1e-7f)
        {
            if (b < minV - 1e-5f || b > maxV + 1e-5f) return false;
        }
        else
        {
            float r1 = (minV - b) / k;
            float r2 = (maxV - b) / k;
            if (r1 > r2) (r1, r2) = (r2, r1);
            ua = MathF.Max(ua, r1);
            ub = MathF.Min(ub, r2);
        }
        if (!(ub > ua + 1e-5f)) return false;
        return true;
    }

    public static void SampleLinear(Vector2 o, float unit, float minU, float maxU,
                                    float minV, float maxV, float k, float b,
                                    List<List<Vector2>> result)
    {
        if (!TryLinearClip(k, b, minU, maxU, minV, maxV, out float ua, out float ub)) return;
        var pts = new List<Vector2>(2)
        {
            ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, ua, k * ua + b),
            ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, ub, k * ub + b),
        };
        AddBranch(result, pts);
    }

    // ---- 二次函数 y = a(x - h)^2 + k ------------------------------------------

    private static float QuadValue(float a, float h, float k, float x)
        => a * (x - h) * (x - h) + k;

    public static List<(float a, float b)> QuadraticVisibleX(float a, float h, float k,
                                                              float minU, float maxU,
                                                              float minV, float maxV)
    {
        var result = new List<(float, float)>();
        var xs = new List<float> { minU, maxU };
        if (h > minU && h < maxU) xs.Add(h);
        AddQuadraticRoots(xs, a, h, k, maxV);
        AddQuadraticRoots(xs, a, h, k, minV);
        xs.Sort();
        var unique = new List<float>(xs.Count);
        for (int i = 0; i < xs.Count; i++)
        {
            float x = Math.Clamp(xs[i], minU, maxU);
            if (unique.Count == 0 || MathF.Abs(x - unique[^1]) > 1e-4f) unique.Add(x);
        }
        if (unique.Count < 2) return result;
        float tol = 1e-3f * MathF.Max(1f, maxV);
        bool open = false;
        float start = 0f;
        for (int i = 0; i < unique.Count - 1; i++)
        {
            float x0 = unique[i], x1 = unique[i + 1];
            if (!(x1 > x0 + 1e-6f)) continue;
            float v = QuadValue(a, h, k, (x0 + x1) * 0.5f);
            bool inside = v >= minV - tol && v <= maxV + tol;
            if (inside && !open) { open = true; start = x0; }
            else if (!inside && open) { result.Add((start, x0)); open = false; }
        }
        if (open) result.Add((start, unique[^1]));
        return result;
    }

    private static void AddQuadraticRoots(List<float> xs, float a, float h, float k, float bound)
    {
        float ratio = (bound - k) / a;
        if (ratio < 0f || !float.IsFinite(ratio)) return;
        float d = MathF.Sqrt(ratio);
        xs.Add(h + d);
        if (d > 1e-5f) xs.Add(h - d);
    }

    public static void SampleQuadratic(Vector2 o, float unit, float minU, float maxU,
                                       float minV, float maxV, float a, float h, float k, int n,
                                       List<List<Vector2>> result)
    {
        var intervals = QuadraticVisibleX(a, h, k, minU, maxU, minV, maxV);
        if (intervals.Count == 0) return;
        float zeroD = -k / a;
        bool hasZeros = zeroD >= 0f;
        float dz = hasZeros ? MathF.Sqrt(zeroD) : 0f;
        int per = intervals.Count == 1 ? Math.Max(48, n) : Math.Max(32, n / 2);
        foreach (var (x0, x1) in intervals)
        {
            var extras = new List<float>(4) { h };
            if (hasZeros) { extras.Add(h + dz); extras.Add(h - dz); }
            var xs = GridParams(x0, x1, per, extras);
            var pts = new List<Vector2>(xs.Count);
            for (int i = 0; i < xs.Count; i++)
            {
                float x = xs[i];
                pts.Add(ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x,
                    QuadValue(a, h, k, x)));
            }
            AddBranch(result, pts);
        }
    }

    /// <summary>演示点关于 x = h 对称的可见半宽范围 [dMin, dMax]。</summary>
    public static bool QuadraticSymmetricD(float a, float h, float k,
                                           float minU, float maxU, float minV, float maxV,
                                           out float dMin, out float dMax)
    {
        dMin = float.MaxValue; dMax = float.MinValue;
        var iv = QuadraticVisibleX(a, h, k, minU, maxU, minV, maxV);
        for (int i = 0; i < iv.Count; i++)
        {
            for (int j = 0; j < iv.Count; j++)
            {
                float lo = MathF.Max(iv[i].a - h, h - iv[j].b);
                float hi = MathF.Min(iv[i].b - h, h - iv[j].a);
                lo = MathF.Max(lo, 1e-3f);
                if (hi <= lo + 1e-4f) continue;
                dMin = MathF.Min(dMin, lo);
                dMax = MathF.Max(dMax, hi);
            }
        }
        return dMin <= dMax;
    }

    /// <summary>二次函数演示：在可见对称区间内取 d（phase01 ∈ [0,1] 往返）。</summary>
    public static float QuadraticDemoD(float a, float h, float k,
                                       float minU, float maxU, float minV, float maxV,
                                       float phase01)
    {
        if (!QuadraticSymmetricD(a, h, k, minU, maxU, minV, maxV, out float dMin, out float dMax))
            return 0f;
        float tri = phase01 <= 0.5f ? phase01 * 2f : (1f - phase01) * 2f;
        return dMin + (dMax - dMin) * tri;
    }

    // ---- 对勾函数 y = ax + b/x ------------------------------------------------

    public static bool CheckBranchVisible(float a, float b, float vLimit, float wMax,
                                          out float wLo, out float wHi)
    {
        wLo = wHi = 0f;
        if (!(wMax > 1e-4f) || !(vLimit > 1e-4f)) return false;
        float disc = vLimit * vLimit - 4f * a * b;
        if (disc < 0f) return false;
        float sq = MathF.Sqrt(MathF.Max(0f, disc));
        float lo = (vLimit - sq) / (2f * a);
        float hi = (vLimit + sq) / (2f * a);
        lo = MathF.Max(lo, 1e-4f);
        hi = MathF.Min(hi, wMax);
        if (!(hi > lo + 1e-5f)) return false;
        wLo = lo; wHi = hi;
        return true;
    }

    public static void SampleCheck(Vector2 o, float unit, float minU, float maxU,
                                   float minV, float maxV, float a, float b, int n,
                                   List<List<Vector2>> result)
    {
        int count = Math.Max(48, n);
        if (CheckBranchVisible(a, b, maxV, maxU, out float rLo, out float rHi))
        {
            float w0 = MathF.Sqrt(b / a);
            var ws = LogGrid(rLo, rHi, count, w0);
            var right = new List<Vector2>(ws.Count);
            for (int i = 0; i < ws.Count; i++)
            {
                float w = ws[i];
                right.Add(ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV,
                    w, a * w + b / w));
            }
            AddBranch(result, right);
        }
        if (CheckBranchVisible(a, b, -minV, -minU, out float lLo, out float lHi))
        {
            float w0 = MathF.Sqrt(b / a);
            var ws = LogGrid(lLo, lHi, count, w0);
            var left = new List<Vector2>(ws.Count);
            for (int i = 0; i < ws.Count; i++)
            {
                float w = ws[i];
                left.Add(ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV,
                    -w, -(a * w + b / w)));
            }
            AddBranch(result, left);
        }
    }

    public static Vector2 CheckDemoPoint(Stroke s, Vector2 o, float unit,
                                         float minU, float maxU, float minV, float maxV,
                                         float phase01)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        float b = ElemFuncGeometry.EffectiveParamB(s);
        if (!CheckBranchVisible(a, b, maxV, maxU, out float wLo, out float wHi))
            return o;
        float ratio = wHi / wLo;
        float w = wLo * MathF.Pow(ratio, Math.Clamp(phase01, 0f, 1f));
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, w, a * w + b / w);
    }

    // ---- 辅助虚线 -------------------------------------------------------------

    public static void AddAsymptoteLines(StrokeKind kind, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float p, float b, float c,
        List<(Vector2 a, Vector2 b)> list)
    {
        if (kind == StrokeKind.Quadratic)
        {
            float h = EffectiveParamB(kind, b);
            float x = o.X + h * unit;
            float top = o.Y - maxV * unit, bottom = o.Y - minV * unit;
            list.Add((new Vector2(x, top), new Vector2(x, bottom)));
        }
        else if (kind == StrokeKind.CheckFunc)
        {
            float a = EffectiveParam(kind, p);
            if (TryLinearClip(a, 0f, minU, maxU, minV, maxV, out float ua, out float ub))
            {
                list.Add((ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, ua, a * ua),
                          ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, ub, a * ub)));
            }
            list.Add((new Vector2(o.X, o.Y - maxV * unit),
                      new Vector2(o.X, o.Y - minV * unit)));
        }
    }

    // ---- 关键点 ---------------------------------------------------------------

    public static List<Vector2> KeyPoints(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        var pts = new List<Vector2>();
        void AddMath(float u, float v)
        {
            if (!float.IsFinite(u) || !float.IsFinite(v)) return;
            if (u < minU - 1e-3f || u > maxU + 1e-3f
                || v < minV - 1e-3f || v > maxV + 1e-3f) return;
            var q = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
            for (int i = 0; i < pts.Count; i++)
                if (Vector2.Distance(pts[i], q) < 0.05f) return;
            pts.Add(q);
        }
        float a = ElemFuncGeometry.EffectiveParam(s);
        float b = ElemFuncGeometry.EffectiveParamB(s);
        if (s.Kind == StrokeKind.Linear)
        {
            AddMath(0f, b);
            if (MathF.Abs(a) > 1e-3f) AddMath(-b / a, 0f);
        }
        else if (s.Kind == StrokeKind.Quadratic)
        {
            float h = b, k = ElemFuncGeometry.EffectiveParamC(s);
            AddMath(h, k);
            float ratio = -k / a;
            if (ratio >= 0f)
            {
                float dz = MathF.Sqrt(ratio);
                AddMath(h + dz, 0f);
                AddMath(h - dz, 0f);
            }
        }
        else if (s.Kind == StrokeKind.CheckFunc)
        {
            float x0 = MathF.Sqrt(b / a);
            float y0 = 2f * MathF.Sqrt(a * b);
            AddMath(x0, y0);
            AddMath(-x0, -y0);
        }
        return pts;
    }

    // ---- 手柄位置 -------------------------------------------------------------

    public static Vector2 ParamHandleLocal(Stroke s, Vector2 o, float unit,
                                           float minU, float maxU, float minV, float maxV)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        float b = ElemFuncGeometry.EffectiveParamB(s);
        if (s.Kind == StrokeKind.Linear)
        {
            if (!TryLinearClip(a, b, minU, maxU, minV, maxV, out float ua, out float ub))
                return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, 0f, b);
            float u = 1f;
            if (u < ua || u > ub)
            {
                u = Math.Clamp(1f, ua, ub);
                if (MathF.Abs(u) < 0.4f)
                {
                    if (0.4f >= ua && 0.4f <= ub) u = 0.4f;
                    else if (-0.4f >= ua && -0.4f <= ub) u = -0.4f;
                    else u = MathF.Abs(ua) >= MathF.Abs(ub) ? ua : ub;
                }
            }
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, a * u + b);
        }
        if (s.Kind == StrokeKind.Quadratic)
        {
            float h = b, k = ElemFuncGeometry.EffectiveParamC(s);
            float uh = h + 1f, vk = a + k;
            if (uh >= minU && uh <= maxU && vk >= minV && vk <= maxV)
                return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, uh, vk);
            return QuadraticBranchHandle(o, unit, minU, maxU, minV, maxV, a, h, k);
        }
        if (s.Kind == StrokeKind.CheckFunc)
        {
            float x0 = MathF.Sqrt(b / a);
            float y0 = 2f * MathF.Sqrt(a * b);
            if (x0 >= minU && x0 <= maxU && y0 >= minV && y0 <= maxV)
                return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x0, y0);
            if (CheckBranchVisible(a, b, maxV, maxU, out float wLo, out float wHi))
            {
                float x = Math.Clamp(x0, wLo, wHi);
                return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x, a * x + b / x);
            }
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x0, y0);
        }
        return o;
    }

    private static Vector2 QuadraticBranchHandle(Vector2 o, float unit,
                                                 float minU, float maxU, float minV, float maxV,
                                                 float a, float h, float k)
    {
        var iv = QuadraticVisibleX(a, h, k, minU, maxU, minV, maxV);
        float bestX = h + 1f;
        float bestDist = float.MaxValue;
        for (int i = 0; i < iv.Count; i++)
        {
            float x = Math.Clamp(h + 1f, iv[i].a, iv[i].b);
            float d = MathF.Abs(x - (h + 1f));
            if (d < bestDist) { bestDist = d; bestX = x; }
        }
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, bestX,
            QuadValue(a, h, k, bestX));
    }

    public static Vector2 FuncParam2HandleLocal(Stroke s, Vector2 o, float unit,
                                                float minU, float maxU, float minV, float maxV)
    {
        if (s.Kind == StrokeKind.Linear)
        {
            float b = Math.Clamp(ElemFuncGeometry.EffectiveParamB(s), minV, maxV);
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, 0f, b);
        }
        if (s.Kind == StrokeKind.Quadratic)
        {
            float h = ElemFuncGeometry.EffectiveParamB(s);
            float k = ElemFuncGeometry.EffectiveParamC(s);
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, h, k);
        }
        return ParamHandleLocal(s, o, unit, minU, maxU, minV, maxV);
    }

    // ---- 拖动手柄反解 ----------------------------------------------------------

    private static void LocalUV(Vector2 local, Vector2 o, float unit, out float u, out float v)
    {
        float inv = 1f / MathF.Max(unit, 1e-4f);
        u = (local.X - o.X) * inv;
        v = -(local.Y - o.Y) * inv;
    }

    public static float LinearKFromLocal(Stroke s, Vector2 local, bool snap,
                                         out float newB, out bool hasB)
    {
        hasB = false; newB = float.NaN;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        LocalUV(local, o, unit, out float u, out float v);
        if (MathF.Abs(u) < 0.4f) u = 0.4f * (u < 0f ? -1f : 1f);
        float b = ElemFuncGeometry.EffectiveParamB(s);
        float k = (v - b) / u;
        if (snap) k = SnapHalf(k);
        return EffectiveParam(StrokeKind.Linear, k);
    }

    public static float LinearBFromLocal(Stroke s, Vector2 local, bool snap)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        LocalUV(local, o, unit, out _, out float v);
        if (snap) v = SnapHalf(v);
        return EffectiveParamB(StrokeKind.Linear, v);
    }

    public static float QuadraticAFromLocal(Stroke s, Vector2 local, bool snap)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        LocalUV(local, o, unit, out float u, out float v);
        float h = ElemFuncGeometry.EffectiveParamB(s);
        float k = ElemFuncGeometry.EffectiveParamC(s);
        float dx = u - h;
        if (MathF.Abs(dx) < 0.4f) dx = 0.4f * (dx < 0f ? -1f : 1f);
        float raw = (v - k) / (dx * dx);
        if (!float.IsFinite(raw)) return ElemFuncGeometry.EffectiveParam(s);
        return EffectiveParam(StrokeKind.Quadratic, raw);
    }

    public static void QuadraticVertexFromLocal(Stroke s, Vector2 local, bool snap,
                                                out float h, out float k)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        LocalUV(local, o, unit, out float u, out float v);
        if (snap) { u = SnapHalf(u); v = SnapHalf(v); }
        h = EffectiveParamB(StrokeKind.Quadratic, u);
        k = EffectiveParamC(StrokeKind.Quadratic, v);
    }

    public static void CheckParamsFromLocal(Stroke s, Vector2 local,
                                            out float newA, out float newB)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        LocalUV(local, o, unit, out float u, out float v);
        float x0 = MathF.Max(0.35f, u);
        float y0 = MathF.Max(0.7f, v);
        newA = EffectiveParam(StrokeKind.CheckFunc, y0 / (2f * x0));
        newB = EffectiveParamB(StrokeKind.CheckFunc, x0 * y0 * 0.5f);
    }

    public static void CheckVertex(float a, float b, out float x0, out float y0)
    {
        x0 = MathF.Sqrt(MathF.Max(1e-6f, b) / MathF.Max(1e-6f, a));
        y0 = 2f * MathF.Sqrt(MathF.Max(0f, a * b));
    }

    // ---- 解析式格式化 ---------------------------------------------------------

    private static string Num(float v)
    {
        if (MathF.Abs(v) < 5e-4f) return "0";
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static string FormatShort(float v)
    {
        if (MathF.Abs(v) < 5e-4f) return "0";
        return v.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static string FormatFormula(StrokeKind kind, float rawParam, float rawB, float rawC)
    {
        float a = EffectiveParam(kind, rawParam);
        float b = EffectiveParamB(kind, rawB);
        switch (kind)
        {
            case StrokeKind.Linear:
                return LinearFormula(a, b);
            case StrokeKind.Quadratic:
                return QuadraticFormula(a, b, EffectiveParamC(kind, rawC));
            case StrokeKind.CheckFunc:
                return "y = " + (MathF.Abs(a - 1f) < 1e-4f ? "x" : Num(a) + "x")
                       + " + " + Num(b) + "/x";
            default:
                return "";
        }
    }

    private static string LinearFormula(float k, float b)
    {
        if (MathF.Abs(k) < 5e-4f) return "y = " + Num(b);
        string kt = MathF.Abs(k - 1f) < 1e-4f ? "x"
                  : MathF.Abs(k + 1f) < 1e-4f ? "-x" : Num(k) + "x";
        if (MathF.Abs(b) < 5e-4f) return "y = " + kt;
        return b > 0f ? "y = " + kt + " + " + Num(b) : "y = " + kt + " - " + Num(-b);
    }

    private static string QuadraticFormula(float a, float h, float k)
    {
        string lead = MathF.Abs(a - 1f) < 1e-4f ? ""
                    : MathF.Abs(a + 1f) < 1e-4f ? "-" : Num(a);
        string inner = MathF.Abs(h) < 5e-4f ? "x²"
                     : h > 0f ? "(x - " + Num(h) + ")²" : "(x + " + Num(-h) + ")²";
        string res = "y = " + lead + inner;
        if (MathF.Abs(k) >= 5e-4f)
            res += k > 0f ? " + " + Num(k) : " - " + Num(-k);
        return res;
    }

    // ---- 内部小工具 -----------------------------------------------------------

    private static void AddBranch(List<List<Vector2>> result, List<Vector2> pts)
    {
        if (pts != null && pts.Count >= 2) result.Add(pts);
    }

    private static List<float> GridParams(float t0, float t1, int n, List<float> extras)
    {
        var ts = new List<float>(n + extras.Count + 1);
        if (!(t1 > t0) || n < 1) return ts;
        for (int i = 0; i <= n; i++) ts.Add(t0 + (t1 - t0) * i / n);
        float span = t1 - t0;
        for (int e = 0; e < extras.Count; e++)
        {
            float v = extras[e];
            if (v < t0 || v > t1) continue;
            bool dup = false;
            for (int i = 0; i < ts.Count; i++)
            {
                if (MathF.Abs(ts[i] - v) <= 1e-4f * span) { dup = true; break; }
            }
            if (!dup) ts.Add(v);
        }
        ts.Sort();
        return ts;
    }

    private static List<float> LogGrid(float lo, float hi, int n, float extra)
    {
        var vals = new List<float>(n + 2);
        if (!(hi > lo) || n < 1) return vals;
        float lr = MathF.Log(hi / lo);
        for (int i = 0; i <= n; i++)
            vals.Add(lo * MathF.Exp(lr * i / n));
        if (extra > lo && extra < hi) vals.Add(extra);
        vals.Sort();
        var unique = new List<float>(vals.Count);
        for (int i = 0; i < vals.Count; i++)
        {
            if (unique.Count == 0 || MathF.Abs(vals[i] - unique[^1]) > 1e-4f * vals[i])
                unique.Add(vals[i]);
        }
        return unique;
    }
}
