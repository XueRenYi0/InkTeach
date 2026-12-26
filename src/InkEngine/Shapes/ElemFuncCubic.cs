// [职责] 三次函数 y = a(x − h)³ + p(x − h) + k（StrokeKind.CubicFunc）纯数学：拐点中心参数化、可见区间精确采样、极值/拐点、手柄反解与规范解析式。
// [测试] --unittest TangentAndCubic

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal static class ElemFuncCubic
{
    public const float AMin = -4f;
    public const float AMax = 4f;
    public const float AGap = 0.1f;
    public const float HMin = -10f;
    public const float HMax = 10f;
    public const float KMin = -10f;
    public const float KMax = 10f;
    public const float PMin = -12f;
    public const float PMax = 12f;
    public const float DefaultA = 1f;
    public const float DefaultH = 0f;
    public const float DefaultK = 0f;
    public const float DefaultP = -3f;
    public const float StepSnap = 0.5f;
    public const float StepSnapTolerance = 0.06f;

    public static bool IsKind(StrokeKind kind) => kind == StrokeKind.CubicFunc;

    private static float ClampDefault(float raw, float def, float lo, float hi)
        => Math.Clamp(float.IsFinite(raw) ? raw : def, lo, hi);

    public static float EffectiveParam(StrokeKind kind, float raw)
    {
        float a = ClampDefault(raw, DefaultA, AMin, AMax);
        if (MathF.Abs(a) < AGap)
            a = (a < 0f ? -1f : 1f) * AGap;
        return a;
    }

    public static float EffectiveParamB(StrokeKind kind, float raw)
        => ClampDefault(raw, DefaultH, HMin, HMax);

    public static float EffectiveParamC(StrokeKind kind, float raw)
        => ClampDefault(raw, DefaultK, KMin, KMax);

    public static float EffectiveParamD(StrokeKind kind, float raw)
        => ClampDefault(raw, DefaultP, PMin, PMax);

    public static float EffectiveParam(Stroke s)
        => s == null ? DefaultA : EffectiveParam(s.Kind, s.FuncParam);
    public static float EffectiveParamB(Stroke s)
        => s == null ? DefaultH : EffectiveParamB(s.Kind, s.FuncParamB);
    public static float EffectiveParamC(Stroke s)
        => s == null ? DefaultK : EffectiveParamC(s.Kind, s.FuncParamC);
    public static float EffectiveParamD(Stroke s)
        => s == null ? DefaultP : EffectiveParamD(s.Kind, s.FuncParamD);

    public static float ValueAt(float a, float h, float k, float p, float x)
    {
        float d = x - h;
        return a * d * d * d + p * d + k;
    }

    public static float ValueAt(Stroke s, float x)
        => s == null ? 0f : ValueAt(EffectiveParam(s), EffectiveParamB(s),
            EffectiveParamC(s), EffectiveParamD(s), x);

    /// <summary>f'(x) = 3a(x − h)² + p。</summary>
    public static float SlopeAt(float a, float h, float p, float x)
    {
        float d = x - h;
        return 3f * a * d * d + p;
    }

    /// <summary>a·p &lt; 0 时有两个极值点；p ≥ 0（a &gt; 0）或 p ≤ 0（a &lt; 0）时单调无极值。</summary>
    public static bool HasExtrema(float a, float p) => a * p < -1e-6f;

    /// <summary>极值点横坐标（左、右）：h ± √(−p/(3a))。</summary>
    public static bool TryExtremaX(float a, float h, float p, out float xLeft, out float xRight)
    {
        xLeft = xRight = h;
        if (!HasExtrema(a, p)) return false;
        float d = MathF.Sqrt(MathF.Max(0f, -p / (3f * a)));
        xLeft = h - d;
        xRight = h + d;
        return true;
    }

    public static float SnapHalf(float v)
    {
        if (!float.IsFinite(v)) return v;
        float snapped = MathF.Round(v / StepSnap) * StepSnap;
        return MathF.Abs(v - snapped) <= StepSnapTolerance + 1e-5f ? snapped : v;
    }

    private static bool InBox(float u, float v, float minU, float maxU, float minV, float maxV)
        => u >= minU - 1e-4f && u <= maxU + 1e-4f && v >= minV - 1e-4f && v <= maxV + 1e-4f;

    // ---- 采样与严格裁剪 -------------------------------------------------------

    private static float InverseOnMonotonic(float a, float h, float k, float p,
        float x0, float x1, float y, bool increasing)
    {
        float lo = x0, hi = x1;
        for (int i = 0; i < 34; i++)
        {
            float mid = (lo + hi) * 0.5f;
            float gy = ValueAt(a, h, k, p, mid);
            if (increasing)
            {
                if (gy < y) lo = mid; else hi = mid;
            }
            else
            {
                if (gy > y) lo = mid; else hi = mid;
            }
        }
        return (lo + hi) * 0.5f;
    }

    private static List<float> GridXs(float xa, float xb, int n, float h, float a, float p)
    {
        var xs = new List<float>(n + 4);
        if (!(xb > xa) || n < 1) return xs;
        for (int i = 0; i <= n; i++) xs.Add(xa + (xb - xa) * i / n);
        float span = xb - xa;
        void AddExtra(float v)
        {
            if (!float.IsFinite(v) || v < xa || v > xb) return;
            for (int i = 0; i < xs.Count; i++)
                if (MathF.Abs(xs[i] - v) <= 1e-4f * span) return;
            xs.Add(v);
        }
        AddExtra(h);
        if (TryExtremaX(a, h, p, out float xl, out float xr))
        {
            AddExtra(xl);
            AddExtra(xr);
        }
        xs.Sort();
        return xs;
    }

    private static void AddBranch(List<List<Vector2>> result, List<Vector2> pts)
    {
        if (pts != null && pts.Count >= 2) result.Add(pts);
    }

    private static void SampleMonotonicSegment(Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV,
        float a, float h, float k, float p, float x0, float x1, int nBase,
        List<List<Vector2>> result)
    {
        if (!(x1 > x0 + 1e-6f)) return;
        float y0 = ValueAt(a, h, k, p, x0);
        float y1 = ValueAt(a, h, k, p, x1);
        float lo = MathF.Min(y0, y1), hi = MathF.Max(y0, y1);
        float yLo = MathF.Max(lo, minV), yHi = MathF.Min(hi, maxV);
        if (!(yHi > yLo + 1e-6f)) return;
        bool inc = y1 >= y0;
        float xAtLo = inc ? x0 : x1;
        float xAtHi = inc ? x1 : x0;
        // 边界正好落在段端点（如极值点 y=2 处导数=0，浮点求值平台很宽）时直接取端点横坐标，
        // 避免二分在平顶处反解出偏一点的值、造成相邻单调段之间出现亚像素接缝。
        float xa = yLo == lo ? xAtLo : InverseOnMonotonic(a, h, k, p, x0, x1, yLo, inc);
        float xb = yHi == hi ? xAtHi : InverseOnMonotonic(a, h, k, p, x0, x1, yHi, inc);
        if (xa > xb) (xa, xb) = (xb, xa);
        xa = MathF.Max(xa, x0);
        xb = MathF.Min(xb, x1);
        if (!(xb > xa + 1e-5f)) return;
        int n = Math.Clamp((int)MathF.Ceiling((xb - xa) * unit / 1.5f) + 1,
            Math.Max(16, Math.Min(nBase, 48)), 520);
        var xs = GridXs(xa, xb, n, h, a, p);
        if (xs.Count < 2) return;
        var pts = new List<Vector2>(xs.Count);
        for (int i = 0; i < xs.Count; i++)
        {
            float x = xs[i];
            float y = Math.Clamp(ValueAt(a, h, k, p, x), minV, maxV);
            pts.Add(ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x, y));
        }
        AddBranch(result, pts);
    }

    /// <summary>
    /// 在当前四向窗口 [minU,maxU]×[minV,maxV] 上精确裁剪采样三次函数：
    /// 按拐点 / 极值拆成单调段 → 每段二分反解 y 边界得到可见 x 区间 → 等像素密度采样。
    /// </summary>
    public static void SampleCubic(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float a, float h, float k, float p, int segments,
        List<List<Vector2>> result)
    {
        if (result == null || !(maxU > minU) || !(maxV > minV)) return;
        var breaks = new List<float>(6) { minU, maxU };
        if (h > minU && h < maxU) breaks.Add(h);
        if (TryExtremaX(a, h, p, out float xl, out float xr))
        {
            if (xl > minU && xl < maxU) breaks.Add(xl);
            if (xr > minU && xr < maxU) breaks.Add(xr);
        }
        breaks.Sort();
        var uniq = new List<float>(breaks.Count);
        for (int i = 0; i < breaks.Count; i++)
        {
            float x = Math.Clamp(breaks[i], minU, maxU);
            if (uniq.Count == 0 || MathF.Abs(x - uniq[^1]) > 1e-4f) uniq.Add(x);
        }
        var raw = new List<List<Vector2>>();
        int nBase = segments > 0 ? segments : 160;
        for (int i = 0; i < uniq.Count - 1; i++)
            SampleMonotonicSegment(o, unit, minU, maxU, minV, maxV,
                a, h, k, p, uniq[i], uniq[i + 1], nBase, raw);
        // 相邻单调段在极值 / 拐点处相接：合并成一条连续曲线，避免描边接缝。
        var merged = new List<List<Vector2>>();
        for (int i = 0; i < raw.Count; i++)
        {
            var seg = raw[i];
            if (seg.Count < 2) continue;
            if (merged.Count > 0)
            {
                var prev = merged[^1];
                if (Vector2.Distance(prev[^1], seg[0]) < 1e-3f)
                {
                    for (int j = 1; j < seg.Count; j++) prev.Add(seg[j]);
                    continue;
                }
            }
            merged.Add(seg);
        }
        result.AddRange(merged);
    }

    // ---- 关键点：极大值点 / 极小值点 / 拐点对称中心 ---------------------------

    public static List<Vector2> KeyPoints(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        var pts = new List<Vector2>(3);
        if (s == null) return pts;
        float a = EffectiveParam(s);
        float h = EffectiveParamB(s);
        float k = EffectiveParamC(s);
        float p = EffectiveParamD(s);
        void AddMath(float u, float v)
        {
            if (!float.IsFinite(u) || !float.IsFinite(v)) return;
            if (!InBox(u, v, minU, maxU, minV, maxV)) return;
            var q = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
            for (int i = 0; i < pts.Count; i++)
                if (Vector2.Distance(pts[i], q) < 0.05f) return;
            pts.Add(q);
        }
        AddMath(h, k);
        if (TryExtremaX(a, h, p, out float xl, out float xr))
        {
            AddMath(xl, ValueAt(a, h, k, p, xl));
            AddMath(xr, ValueAt(a, h, k, p, xr));
        }
        return pts;
    }

    // ---- 手柄位置与拖动反解 ---------------------------------------------------

    /// <summary>拐点（对称中心）手柄：数学坐标 (h, k) 的局部位置。</summary>
    public static Vector2 InflectionHandleLocal(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float h = EffectiveParamB(s);
        float k = EffectiveParamC(s);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, h, k);
    }

    /// <summary>
    /// 极值/形态手柄：a·p &lt; 0 时位于右极值点 (h + √(−p/(3a)), y_ext)，
    /// 否则位于 (h + 1, f(h + 1))；出框时回退到框内可见位置。
    /// </summary>
    public static Vector2 ShapeHandleLocal(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float a = EffectiveParam(s);
        float h = EffectiveParamB(s);
        float k = EffectiveParamC(s);
        float p = EffectiveParamD(s);
        if (TryExtremaX(a, h, p, out float xl, out float xr))
        {
            float yr = ValueAt(a, h, k, p, xr);
            if (InBox(xr, yr, minU, maxU, minV, maxV))
                return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, xr, yr);
            float yl = ValueAt(a, h, k, p, xl);
            if (InBox(xl, yl, minU, maxU, minV, maxV))
                return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, xl, yl);
        }
        float x = Math.Clamp(h + 1f, minU, maxU);
        float y = ValueAt(a, h, k, p, x);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x, y);
    }

    public static void InflectionFromLocal(Stroke s, Vector2 local, bool snap,
        out float newH, out float newK)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        float u = (local.X - o.X) / MathF.Max(unit, 1e-4f);
        float v = -(local.Y - o.Y) / MathF.Max(unit, 1e-4f);
        if (snap) { u = SnapHalf(u); v = SnapHalf(v); }
        newH = EffectiveParamB(StrokeKind.CubicFunc, u);
        newK = EffectiveParamC(StrokeKind.CubicFunc, v);
    }

    /// <summary>
    /// 拖极值/形态手柄反解 (a, p)：
    ///   · 与当前开口同向的极值侧 → 以拖到的点作为右极值点：a = −w/(2d³), p = −3ad²（a·p &lt; 0）；
    ///   · 拖到另一侧（越过 k）→ 平滑切到无极值单调三次：a = w/d³, p = 0（如拖动到 (h+1, k+1) 得 y = x³）。
    /// </summary>
    public static void ShapeFromLocal(Stroke s, Vector2 local, bool snap,
        out float newA, out float newP)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        float u = (local.X - o.X) / MathF.Max(unit, 1e-4f);
        float v = -(local.Y - o.Y) / MathF.Max(unit, 1e-4f);
        float h = EffectiveParamB(s);
        float k = EffectiveParamC(s);
        float d = u - h;
        if (d < 0.35f) d = 0.35f;
        float w = v - k;
        if (snap)
        {
            d = SnapHalf(d);
            if (d < 0.5f) d = 0.5f;
            w = SnapHalf(w);
        }
        float curA = EffectiveParam(s);
        bool positive = curA >= 0f;
        bool twoExtrema = (positive && w < 0f) || (!positive && w > 0f);
        float rawA = twoExtrema ? -w / (2f * d * d * d) : w / (d * d * d);
        newA = EffectiveParam(StrokeKind.CubicFunc, rawA);
        // p 用夹取后的 a 反算，保证拖动点 (h+d, k+w) 仍是极值点（导数在该处为 0）。
        newP = EffectiveParamD(StrokeKind.CubicFunc,
            twoExtrema ? -3f * newA * d * d : 0f);
    }

    // ---- 规范解析式（展开为 y = Ax³ + Bx² + Cx + D） --------------------------

    private static string Num(float v)
    {
        if (MathF.Abs(v) < 5e-4f) return "0";
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 展开为高中课本规范式：y = a(x − h)³ + p(x − h) + k → y = Ax³ + Bx² + Cx + D。
    /// 例：a=1,h=0,p=−3,k=0 → "y = x³ - 3x"。
    /// </summary>
    public static string FormatFormula(StrokeKind kind, float rawParam, float rawB,
        float rawC, float rawD)
    {
        float a = EffectiveParam(kind, rawParam);
        float h = EffectiveParamB(kind, rawB);
        float k = EffectiveParamC(kind, rawC);
        float p = EffectiveParamD(kind, rawD);
        float A = a;
        float B = -3f * a * h;
        float C = 3f * a * h * h + p;
        float D = -a * h * h * h - p * h + k;
        string res = "";
        bool first = true;
        void Add(float coef, string body)
        {
            if (MathF.Abs(coef) < 5e-4f) return;
            bool neg = coef < 0f;
            float abs = MathF.Abs(coef);
            bool unitCoef = MathF.Abs(abs - 1f) < 2e-4f && body.Length > 0;
            string term = (unitCoef ? "" : Num(abs)) + body;
            if (first) res = neg ? "-" + term : term;
            else res += neg ? " - " + term : " + " + term;
            first = false;
        }
        Add(A, "x³");
        Add(B, "x²");
        Add(C, "x");
        Add(D, "");
        if (res.Length == 0) res = "0";
        return "y = " + res;
    }

    public static string FormatFormula(Stroke s)
        => s == null ? "" : FormatFormula(s.Kind, s.FuncParam, s.FuncParamB, s.FuncParamC, s.FuncParamD);
}
