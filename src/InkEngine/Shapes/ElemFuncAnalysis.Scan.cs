// [职责] M4 水平穿线 y=m 求解 / 拖动手柄 / 吸附映射 / 读数格式化，以及临界点标签格式化与 Liang-Barsky 裁剪几何工具。
// [测试] --unittest CustomFuncAndTemplates / --conicpaneltest

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

/// <summary>水平穿线 y = m 与函数图像的一个交点；IsTangent = 极值相切（重根临界点）。</summary>
internal readonly struct ScanIntersection
{
    public readonly float MathX, MathY;
    public readonly Vector2 LocalPos;
    public readonly bool IsTangent;

    public ScanIntersection(float mathX, float mathY, Vector2 localPos, bool isTangent)
    {
        MathX = mathX; MathY = mathY; LocalPos = localPos; IsTangent = isTangent;
    }
}

internal static partial class ElemFuncAnalysis
{
    // =====================================================================
    //  3) 水平穿线 y = m：有效值 / 交点求解 / 手柄 / 吸附 / 读数
    // =====================================================================

    /// <summary>当前生效的水平穿线高度（有限则夹进可见窗口；否则优选取窗口内首个非零极值的一半）。</summary>
    public static float EffectiveScanY(Stroke s)
    {
        if (s == null) return 0f;
        ElemFuncGeometry.LocalFrame4(s, out _, out _, out _, out _, out float minV, out float maxV);
        if (!(maxV > minV)) return 0f;
        if (float.IsFinite(s.CustomFuncScanY))
            return Math.Clamp(s.CustomFuncScanY, minV, maxV);
        var pts = AnalyzeCriticalPoints(s);
        for (int i = 0; i < pts.Count; i++)
        {
            var cp = pts[i];
            if (cp.Kind is not (CriticalKind.LocalMax or CriticalKind.LocalMin)) continue;
            float y = cp.MathY;
            if (!float.IsFinite(y) || MathF.Abs(y) <= 1e-4f) continue;
            if (y < minV || y > maxV) continue;
            return Math.Clamp(y * 0.5f, minV, maxV);
        }
        if (minV <= 0f && maxV >= 0f) return Math.Clamp(0.5f, minV, maxV);
        return (minV + maxV) * 0.5f;
    }

    public static float TangentSnapTolerance(float height)
        => MathF.Max(0.025f, height * 0.008f);

    /// <summary>水平穿线 y = m 与函数图像在窗口内的全部交点（含极值相切重根），按 x 升序去重。</summary>
    public static List<ScanIntersection> SolveHorizontalIntersections(Stroke s, float m)
    {
        var result = new List<ScanIntersection>();
        if (s == null || s.Points.Count < 2 || !ElemFuncGeometry.IsElemFuncKind(s.Kind)
            || !float.IsFinite(m))
            return result;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (!(maxU > minU) || !(maxV > minV) || !(unit > 1e-4f)) return result;
        float span = maxU - minU;
        float height = maxV - minV;
        float tolRoot = MathF.Max(0.025f, height * 0.008f);
        bool mVisible = m >= minV - 1e-3f && m <= maxV + 1e-3f;

        void AddIntersection(float x, float y, bool tangent)
        {
            if (!float.IsFinite(x) || !float.IsFinite(y)) return;
            if (x < minU - 1e-3f || x > maxU + 1e-3f) return;
            if (!InVisibleV(y, minV, maxV)) return;
            for (int i = 0; i < result.Count; i++)
            {
                if (MathF.Abs(result[i].MathX - x) >= IntersectionDedupX) continue;
                if (tangent && !result[i].IsTangent)
                {
                    result[i] = new ScanIntersection(x, y,
                        ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x, y), true);
                }
                return;
            }
            result.Add(new ScanIntersection(x, y,
                ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x, y), tangent));
        }

        if (mVisible)
        {
            float dx = span / ScanLineSteps;
            bool prevValid = false;
            float prevX = 0f, prevG = 0f;
            for (int i = 0; i <= ScanLineSteps; i++)
            {
                float x = i == ScanLineSteps ? maxU : minU + dx * i;
                if (!TryEvalEffective(s, x, out float y) || !float.IsFinite(y))
                {
                    prevValid = false;
                    continue;
                }
                float g = y - m;
                if (MathF.Abs(g) <= 1e-4f)
                {
                    if (g == 0f) prevValid = false;
                    AddIntersection(x, y, false);
                }
                if (prevValid && ((prevG < 0f && g > 0f) || (prevG > 0f && g < 0f)))
                {
                    if (TryBisectScan(s, m, prevX, x, prevG, out float xr, out float yr, tolRoot))
                        AddIntersection(xr, yr, false);
                }
                prevX = x; prevG = g; prevValid = true;
            }
        }

        // 相切重根临界点：极值点 y 值贴近穿线高度（即使不发生变号也捕捉）。
        var cps = AnalyzeCriticalPoints(s);
        for (int i = 0; i < cps.Count; i++)
        {
            var cp = cps[i];
            if (cp.Kind is not (CriticalKind.LocalMax or CriticalKind.LocalMin)) continue;
            if (MathF.Abs(cp.MathY - m) > tolRoot) continue;
            AddIntersection(cp.MathX, cp.MathY, true);
        }

        result.Sort((a, b) => a.MathX.CompareTo(b.MathX));
        return result;
    }

    private static bool TryBisectScan(Stroke s, float m, float x0, float x1, float g0,
        out float xr, out float yr, float tolerance)
    {
        xr = 0f; yr = 0f;
        float a = x0, b = x1, ga = g0;
        for (int i = 0; i < RootIterations; i++)
        {
            float mid = (a + b) * 0.5f;
            if (!TryEvalEffective(s, mid, out float ym) || !float.IsFinite(ym)) return false;
            float gm = ym - m;
            if (gm == 0f) { a = b = mid; break; }
            if ((ga < 0f) == (gm < 0f)) { a = mid; ga = gm; }
            else b = mid;
        }
        float x = (a + b) * 0.5f;
        if (!TryEvalEffective(s, x, out float y) || !float.IsFinite(y)) return false;
        if (MathF.Abs(y - m) > tolerance) return false;
        xr = x; yr = y;
        return true;
    }

    /// <summary>水平穿线右端稍内侧的拖动手柄本地坐标。</summary>
    public static Vector2 ScanHandleLocal(Stroke s, float m)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (!(maxU > minU) || !(maxV > minV)) return Vector2.Zero;
        float x = maxU - (maxU - minU) * 0.05f;
        float y = float.IsFinite(m) ? Math.Clamp(m, minV, maxV) : (minV + maxV) * 0.5f;
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x, y);
    }

    /// <summary>
    /// 指针本地坐标 → 穿线高度 m：夹在 [minV, maxV]；贴近 0 或某极值点 y 值（视觉 10px 或
    /// 窗口高度 3%）时自动吸附并给出提示；否则按 0.1 温和取整。
    /// </summary>
    public static float ScanYFromLocal(Stroke s, Vector2 local, out bool snapped, out string snapHint)
    {
        snapped = false;
        snapHint = "";
        if (s == null || s.Points.Count < 2) return 0f;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (!(maxV > minV) || !(unit > 1e-4f)) return 0f;
        float raw = -(local.Y - o.Y) / MathF.Max(unit, 1e-4f);
        float m = Math.Clamp(raw, minV, maxV);
        float height = maxV - minV;
        float tol = MathF.Max(height * 0.03f, 10f / MathF.Max(unit, 1e-4f));

        float best = float.NaN;
        float bestD = tol + 1e-5f;
        string bestHint = "";
        void Consider(float cand, string hint)
        {
            if (!float.IsFinite(cand)) return;
            if (cand < minV - 1e-4f || cand > maxV + 1e-4f) return;
            float d = MathF.Abs(m - cand);
            if (d <= tol && d < bestD)
            {
                bestD = d; best = cand; bestHint = hint;
            }
        }

        var pts = AnalyzeCriticalPoints(s);
        for (int i = 0; i < pts.Count; i++)
        {
            var cp = pts[i];
            if (cp.Kind == CriticalKind.LocalMax) Consider(cp.MathY, "相切极大");
            else if (cp.Kind == CriticalKind.LocalMin) Consider(cp.MathY, "相切极小");
        }
        Consider(0f, "y = 0");
        if (!float.IsNaN(best))
        {
            snapped = true;
            snapHint = bestHint;
            return Math.Clamp(best, minV, maxV);
        }

        float q = MathF.Round(m * 10f) / 10f;
        q = Math.Clamp(q, minV, maxV);
        q = MathF.Round(q, 1);
        if (q == 0f)
        {
            q = 0f;
            if (MathF.Abs(m) * 10f < 0.5f + 1e-5f)
            {
                snapped = true;
                snapHint = "y = 0";
            }
        }
        return q;
    }

    /// <summary>判断某个穿线高度 m 是否正好落在临界吸附值上（静态渲染与拖动读数同源）。</summary>
    public static bool SnapHintOfValue(Stroke s, float m, out string hint)
    {
        hint = "";
        if (s == null || !float.IsFinite(m)) return false;
        var pts = AnalyzeCriticalPoints(s);
        for (int i = 0; i < pts.Count; i++)
        {
            var cp = pts[i];
            if (cp.Kind == CriticalKind.LocalMax && MathF.Abs(cp.MathY - m) <= 1e-3f)
            {
                hint = "相切极大";
                return true;
            }
            if (cp.Kind == CriticalKind.LocalMin && MathF.Abs(cp.MathY - m) <= 1e-3f)
            {
                hint = "相切极小";
                return true;
            }
        }
        if (MathF.Abs(m) <= 1e-3f)
        {
            hint = "y = 0";
            return true;
        }
        return false;
    }

    /// <summary>穿线精简读数：`y = -0.37 · 1 个交点（相切）` / `y = 0.50 · 2 个交点`。</summary>
    public static string FormatScanReadout(float m, int count, bool snapped, string snapHint)
    {
        float rounded = MathF.Round(m, 2);
        if (rounded == 0f) rounded = 0f;
        string text = "y = " + rounded.ToString("0.00", CultureInfo.InvariantCulture)
                    + " · " + count.ToString(CultureInfo.InvariantCulture) + " 个交点";
        if (snapped)
        {
            if (count == 1) text += "（相切）";
            else if (!string.IsNullOrEmpty(snapHint)) text += "（" + snapHint + "）";
        }
        return text;
    }

    // =====================================================================
    //  标签格式化（x 靠近 ±e / ±1/e / ±π / ±π/2 / 整数时友好简写）
    // =====================================================================

    private static readonly float[] FriendlyX =
    {
        MathF.E, -MathF.E,
        1f / MathF.E, -1f / MathF.E,
        MathF.PI, -MathF.PI,
        MathF.PI * 0.5f, -MathF.PI * 0.5f,
    };

    private static readonly string[] FriendlySymbol =
    {
        "e", "-e", "1/e", "-1/e", "π", "-π", "π/2", "-π/2",
    };

    public static string FormatLabelNumberX(float v)
    {
        if (!float.IsFinite(v)) return "—";
        for (int i = 0; i < FriendlyX.Length; i++)
            if (MathF.Abs(v - FriendlyX[i]) <= 0.015f) return FriendlySymbol[i];
        float r = MathF.Round(v);
        if (MathF.Abs(v - r) <= 0.005f) return ((int)r).ToString(CultureInfo.InvariantCulture);
        return v.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static string FormatLabelNumberY(float v)
    {
        if (!float.IsFinite(v)) return "—";
        if (MathF.Abs(v) < 0.005f) return "0";
        return v.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static string FormatLabel(CriticalKind kind, float mathX, float mathY)
    {
        string prefix = kind switch
        {
            CriticalKind.LocalMax => "极大",
            CriticalKind.LocalMin => "极小",
            CriticalKind.Zero => "零点",
            CriticalKind.YIntercept => "y 截距",
            _ => "",
        };
        return prefix + " (" + FormatLabelNumberX(mathX) + ", "
             + FormatLabelNumberY(mathY) + ")";
    }

    // =====================================================================
    //  几何工具（Liang-Barsky 裁剪）
    // =====================================================================

    private static bool ClipSegment(double x0, double y0, double x1, double y1,
        float minU, float maxU, float minV, float maxV,
        out double ax, out double ay, out double bx, out double by)
    {
        ax = ay = bx = by = 0;
        if (!(maxU > minU) || !(maxV > minV)) return false;
        if (!double.IsFinite(x0) || !double.IsFinite(y0)
            || !double.IsFinite(x1) || !double.IsFinite(y1))
            return false;
        double t0 = 0.0, t1 = 1.0;
        double dx = x1 - x0, dy = y1 - y0;

        bool Clip(double p, double q)
        {
            if (Math.Abs(p) < 1e-18) return q >= 0.0;
            double r = q / p;
            if (p < 0.0)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }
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
}
