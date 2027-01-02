// [职责] 正弦 / 余弦 / 正切（StrokeKind.Sine/Cosine/Tangent）纯数学：四向窗口参数有效值、周期 / 正切多支精确采样与渐近线、五点关键点、数学手柄反解/读数、规范解析式、新建默认视野与旧三点存档换算。
// [测试] --unittest TrigOptimization / --elemfunctest

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal static class ElemFuncTrig
{
    public const float DefaultA = 1f;
    public const float DefaultOmega = 1f;
    public const int PointsPerCycle = 64;
    public const int MaxPoints = 520;
    public const int MaxTangentPoints = 720;
    /// <summary>正弦 / 余弦 / 正弦型新建默认负半宽比例：0 = 从 x = 0 干净起笔（不再向左偏出）。</summary>
    public const float SineCosNegRatio = 0f;

    /// <summary>正弦 / 余弦 / 正弦型新建默认正半宽对应精确一个周期 2π（窗口 [0, 2π]）。</summary>
    public static readonly float SineCosRightMaxU = MathF.Tau;

    /// <summary>正切新建默认对称半宽对应 0.55π（完整主支 + 左右两条竖直渐近线）。</summary>
    public static readonly float TangentHalfMaxU = 0.55f * MathF.PI;

    private static readonly string[] PhaseLabels = { "0", "π/2", "π", "3π/2", "2π" };

    public static bool IsKind(StrokeKind kind)
        => kind is StrokeKind.Sine or StrokeKind.Cosine or StrokeKind.Tangent;

    public static float EffectiveA(StrokeKind kind, float raw)
        => ElemFuncWave.EffectiveA(kind, raw);

    public static float EffectiveOmega(StrokeKind kind, float raw)
        => ElemFuncWave.EffectiveOmega(kind, raw);

    public static float EffectiveA(Stroke s)
        => s == null ? DefaultA : EffectiveA(s.Kind, s.FuncParam);

    public static float EffectiveOmega(Stroke s)
        => s == null ? DefaultOmega : EffectiveOmega(s.Kind, s.FuncParamB);

    public static float ValueAt(StrokeKind kind, float a, float omega, float u)
    {
        switch (kind)
        {
            case StrokeKind.Sine:
                return a * MathF.Sin(omega * u);
            case StrokeKind.Cosine:
                return a * MathF.Cos(omega * u);
            case StrokeKind.Tangent:
                return a * MathF.Tan(omega * u);
            default:
                return 0f;
        }
    }

    /// <summary>
    /// 新建（BeginShapeAt / UpdateShapePreview）时的默认视野归一：
    /// 正弦 / 余弦 / 正弦型 = 干净一个周期 [0, 2π]（左边界 0，纵向对称并强制留足振幅呼吸余量防削顶）；正切对称主支。
    /// </summary>
    public static void ApplyCreationView(Stroke s, bool keepUnit)
    {
        if (s == null || s.Points.Count < 2) return;
        if (!IsKind(s.Kind) && s.Kind != StrokeKind.Wave) return;
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        float posX = MathF.Max(ElemFuncGeometry.MinHalfLocal,
            MathF.Abs(s.Points[1].X - o.X));
        float posY = MathF.Max(ElemFuncGeometry.MinHalfLocal,
            MathF.Abs(s.Points[1].Y - o.Y));
        // 注意：!keepUnit（非同原点吸附叠画）时这里每帧都按当前 posX 重写格距，
        // 不能加「FuncUnitLocal 已有有效值就跳过」的判断——否则首帧几像素的拖曳会把格距锁死，
        // 后续拖多大都沿用极小格距（正态分布曾经踩过这个坑，见 ElemFuncNormal.ApplyCreationView）。
        if (s.Kind == StrokeKind.Tangent)
        {
            if (!keepUnit) s.SetFuncUnitLocal(posX / TangentHalfMaxU);
            s.SetFuncNegHalf(posX, posY);
            return;
        }
        float unit;
        if (!keepUnit)
        {
            unit = posX / SineCosRightMaxU;
            s.SetFuncUnitLocal(unit);
        }
        else
        {
            unit = ElemFuncGeometry.GridUnitLocal(s);
        }
        // 横拉防削顶保护：纵向半高至少包住默认振幅 A = 1 并留 45% 呼吸余量；
        // 只改 Y、绝不破坏 s.Points[1].X（它决定周期像素宽）。
        float minPosY = MathF.Max(ElemFuncGeometry.MinHalfLocal, unit * 1.45f);
        if (posY < minPosY)
            s.SetPoint(1, new Vector2(s.Points[1].X, o.Y - minPosY));
        s.SetFuncNegHalf(0f, float.NaN);
    }

    // ---- 采样 -----------------------------------------------------------------

    public static void SampleTrig(StrokeKind kind, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float a, float omega,
        List<List<Vector2>> result)
    {
        if (result == null || !(maxU > minU) || !(maxV > minV)) return;
        if (kind == StrokeKind.Sine)
        {
            ElemFuncWave.SampleWave(o, unit, minU, maxU, minV, maxV, a, omega, 0f, 0f, result);
            return;
        }
        if (kind == StrokeKind.Cosine)
        {
            ElemFuncWave.SampleWave(o, unit, minU, maxU, minV, maxV, a, omega, MathF.PI * 0.5f, 0f, result);
            return;
        }
        if (kind == StrokeKind.Tangent)
            SampleTangent(o, unit, minU, maxU, minV, maxV, a, omega, result);
    }

    private static void SampleTangent(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float a, float omega, List<List<Vector2>> result)
    {
        if (!(maxU > minU) || !(maxV > minV) || MathF.Abs(a) < 1e-6f || !(omega > 1e-6f)) return;
        float thetaMin = MathF.Atan(minV / a);
        float thetaMax = MathF.Atan(maxV / a);
        float loTheta = MathF.Min(thetaMin, thetaMax);
        float hiTheta = MathF.Max(thetaMin, thetaMax);
        if (!(hiTheta > loTheta + 1e-5f)) return;

        int kLo = (int)MathF.Floor((minU * omega - MathF.PI * 0.5f) / MathF.PI) - 1;
        int kHi = (int)MathF.Ceiling((maxU * omega + MathF.PI * 0.5f) / MathF.PI) + 1;
        var spans = new List<(float lo, float hi, int k)>();
        var spansBoundary = new List<(bool lo, bool hi)>();
        for (int k = kLo; k <= kHi && spans.Count < 160; k++)
        {
            float center = k * MathF.PI / omega;
            float u0 = center + loTheta / omega;
            float u1 = center + hiTheta / omega;
            float lo = MathF.Max(u0, minU);
            float hi = MathF.Min(u1, maxU);
            bool loIsBranchEnd = MathF.Abs(lo - u0) <= 1e-4f;
            bool hiIsBranchEnd = MathF.Abs(hi - u1) <= 1e-4f;
            if (hi > lo + 1e-5f)
            {
                spans.Add((lo, hi, k));
                // 记下端点是否正是分支上下边界（用于精确贴齐上下框边）。
                spansBoundary.Add((loIsBranchEnd, hiIsBranchEnd));
            }
        }
        if (spans.Count == 0) return;
        int perBranch = Math.Clamp(MaxTangentPoints / spans.Count, 16, 96);
        for (int b = 0; b < spans.Count; b++)
        {
            var (lo, hi, k) = spans[b];
            bool loBound = spansBoundary[b].lo;
            bool hiBound = spansBoundary[b].hi;
            int n = Math.Clamp((int)MathF.Ceiling((hi - lo) * unit / 2f), 12, perBranch);
            var pts = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float u = lo + (hi - lo) * i / n;
                float theta = Math.Clamp(omega * u - k * MathF.PI,
                    -MathF.PI * 0.4995f, MathF.PI * 0.4995f);
                float v = a * MathF.Tan(theta);
                if (i == 0 && loBound) v = a * MathF.Tan(thetaMin);
                if (i == n && hiBound) v = a * MathF.Tan(thetaMax);
                if (!float.IsFinite(v)) v = v > 0f ? maxV : minV;
                v = Math.Clamp(v, minV, maxV);
                pts.Add(ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v));
            }
            if (pts.Count >= 2) result.Add(pts);
        }
    }

    /// <summary>正切全部竖直渐近线 u = (k + 0.5)π/ω，遍历落入 [minU,maxU] 的每一条。</summary>
    public static void AsymptoteLines(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float omega, List<(Vector2 a, Vector2 b)> list)
    {
        if (list == null || !(maxU > minU) || !(omega > 1e-6f)) return;
        float top = o.Y - maxV * unit, bottom = o.Y - minV * unit;
        float fLo = minU * omega / MathF.PI - 0.5f;
        float fHi = maxU * omega / MathF.PI - 0.5f;
        int k0 = (int)MathF.Ceiling(fLo - 1e-4f);
        int k1 = (int)MathF.Floor(fHi + 1e-4f);
        for (int k = k0; k <= k1 && k - k0 < 600; k++)
        {
            float u = (k + 0.5f) * MathF.PI / omega;
            if (u < minU - 1e-4f || u > maxU + 1e-4f) continue;
            float x = o.X + u * unit;
            list.Add((new Vector2(x, top), new Vector2(x, bottom)));
        }
    }

    // ---- 关键点（五点标注 / 演示） ----------------------------------------------

    /// <summary>当前窗口内所有 1/4 周期关键点（u = kπ/(2ω)）的局部坐标，用于五点标注实心点。</summary>
    public static List<Vector2> QuarterKeyPointsLocal(Stroke s)
    {
        var list = new List<Vector2>();
        if (s == null || s.Kind is not (StrokeKind.Sine or StrokeKind.Cosine) || s.Points.Count < 2)
            return list;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float a = ElemFuncGeometry.EffectiveParam(s);
        float omega = ElemFuncGeometry.EffectiveParamB(s);
        float step = MathF.PI / (2f * omega);
        if (!(step > 1e-5f)) return list;
        int k0 = (int)MathF.Ceiling(minU / step - 1e-4f);
        int k1 = (int)MathF.Floor(maxU / step + 1e-4f);
        for (int k = k0; k <= k1 && k - k0 < 400; k++)
        {
            float u = k * step;
            float v = ValueAt(s.Kind, a, omega, u);
            if (v < minV - 1e-4f || v > maxV + 1e-4f) continue;
            list.Add(ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v));
        }
        return list;
    }

    /// <summary>五点标注 / 五点作图法：当前窗口内一个周期的 5 个关键点（坐标标签）。</summary>
    public static List<WaveFivePoint> FivePointsLocal(Stroke s)
    {
        var list = new List<WaveFivePoint>(5);
        if (s == null || s.Kind is not (StrokeKind.Sine or StrokeKind.Cosine) || s.Points.Count < 2)
            return list;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float a = ElemFuncGeometry.EffectiveParam(s);
        float omega = ElemFuncGeometry.EffectiveParamB(s);
        float period = MathF.Tau / omega;
        float x0 = 0f;
        if (!(x0 >= minU - 1e-4f && x0 <= maxU + 1e-4f))
        {
            float k = MathF.Ceiling((minU - x0) / period - 1e-5f);
            x0 += k * period;
        }
        for (int i = 0; i < 5; i++)
        {
            float u = x0 + i * MathF.PI / (2f * omega);
            float v = ValueAt(s.Kind, a, omega, u);
            if (!float.IsFinite(u) || !float.IsFinite(v)) continue;
            if (u < minU - 1e-3f || u > maxU + 1e-3f) continue;
            if (v < minV - 1e-3f || v > maxV + 1e-3f) continue;
            var local = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
            list.Add(new WaveFivePoint(u, v, local, FormatPointLabel(u, v)));
        }
        return list;
    }

    /// <summary>演示五点样本（[0, 2π/ω] 的 5 个相位点，相位标签 0/π/2/π/3π/2/2π）。</summary>
    public static List<WaveFivePoint> DemoSamples(Stroke s)
    {
        var list = new List<WaveFivePoint>(5);
        if (s == null || s.Kind is not (StrokeKind.Sine or StrokeKind.Cosine) || s.Points.Count < 2)
            return list;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float a = ElemFuncGeometry.EffectiveParam(s);
        float omega = ElemFuncGeometry.EffectiveParamB(s);
        for (int i = 0; i < 5; i++)
        {
            float u = i * MathF.PI / (2f * omega);
            float v = ValueAt(s.Kind, a, omega, u);
            if (u < minU - 1e-3f || u > maxU + 1e-3f || v < minV - 1e-3f || v > maxV + 1e-3f)
                continue;
            var local = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
            list.Add(new WaveFivePoint(u, v, local, PhaseLabels[i]));
        }
        return list;
    }

    public static void AddAuxBounds(ref RectF r, Stroke s)
    {
        if (s == null || s.Kind is not (StrokeKind.Sine or StrokeKind.Cosine)) return;
        if (!s.FocusTriangle) return;
        float dr = ElemFuncGeometry.KeyDotRadius;
        foreach (var q in QuarterKeyPointsLocal(s))
        {
            r.Add(q.X - dr, q.Y - dr);
            r.Add(q.X + dr, q.Y + dr);
        }
    }

    // ---- 仅 1 颗核心数学手柄（FuncParam） ---------------------------------------

    public static Vector2 ParamHandleLocal(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        float omega = ElemFuncGeometry.EffectiveParamB(s);
        if (s.Kind == StrokeKind.Tangent)
        {
            float u = MathF.PI / (4f * omega);
            float v = a;
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
        }
        bool cosine = s.Kind == StrokeKind.Cosine;
        float targetU = cosine ? MathF.PI / omega : MathF.PI / (2f * omega);
        float targetV = cosine ? -a : a;
        if (targetU >= minU - 1e-4f && targetU <= maxU + 1e-4f
            && targetV >= minV - 1e-4f && targetV <= maxV + 1e-4f)
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, targetU, targetV);
        // 目标极值点出框：优先夹到同型可见极值点（波峰 / 波谷），再退到任一可见极值点。
        float period = MathF.Tau / omega;
        float bestU = float.NaN, bestV = 0f;
        float bestDist = float.MaxValue;
        int k0 = (int)MathF.Floor((minU - targetU) / period) - 1;
        int k1 = (int)MathF.Ceiling((maxU - targetU) / period) + 1;
        for (int k = k0; k <= k1 && k - k0 < 400; k++)
        {
            float u = targetU + k * period;
            if (u < minU - 1e-4f || u > maxU + 1e-4f) continue;
            if (targetV < minV - 1e-4f || targetV > maxV + 1e-4f) continue;
            float d = MathF.Abs(u - targetU);
            if (d < bestDist) { bestDist = d; bestU = u; bestV = targetV; }
        }
        if (!float.IsNaN(bestU))
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, bestU, bestV);
        // 同型极值全出框：尝试异型极值（sine 波谷 / cosine 波峰）。
        float altU = cosine ? 0f : -MathF.PI / (2f * omega);
        float altV = cosine ? a : -a;
        for (int k = k0 - 1; k <= k1 + 1 && k - k0 < 402; k++)
        {
            float u = altU + k * period;
            if (u < minU - 1e-4f || u > maxU + 1e-4f) continue;
            if (altV < minV - 1e-4f || altV > maxV + 1e-4f) continue;
            float d = MathF.Abs(u - targetU) + 0.5f * MathF.Abs(altV - targetV);
            if (d < bestDist) { bestDist = d; bestU = u; bestV = altV; }
        }
        if (!float.IsNaN(bestU))
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, bestU, bestV);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV,
            Math.Clamp(targetU, minU, maxU), Math.Clamp(targetV, minV, maxV));
    }

    /// <summary>拖 FuncParam 手柄：Sine 波峰 / Cosine 波谷 / Tangent (π/4ω, A) 反解 A 与 ω。</summary>
    public static float ParamFromLocal(Stroke s, Vector2 local, bool snap, out float newOmega)
    {
        newOmega = DefaultOmega;
        if (s == null || s.Points.Count < 2 || !IsKind(s.Kind)) return DefaultA;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        float inv = 1f / MathF.Max(unit, 1e-4f);
        float u = (local.X - o.X) * inv;
        float v = -(local.Y - o.Y) * inv;
        float rawA;
        float rawOmega;
        switch (s.Kind)
        {
            case StrokeKind.Sine:
                rawA = v;
                rawOmega = MathF.PI / (2f * MathF.Max(0.05f, MathF.Abs(u)));
                break;
            case StrokeKind.Cosine:
                rawA = -v;
                rawOmega = MathF.PI / MathF.Max(0.05f, MathF.Abs(u));
                break;
            default:
                rawA = v;
                rawOmega = MathF.PI / (4f * MathF.Max(0.05f, MathF.Abs(u)));
                break;
        }
        if (snap)
        {
            rawA = ElemFuncWave.SnapHalf(rawA);
            rawOmega = ElemFuncWave.SnapClassicOmega(rawOmega);
        }
        float a = EffectiveA(s.Kind, rawA);
        newOmega = EffectiveOmega(s.Kind, rawOmega);
        return a;
    }

    /// <summary>正弦 / 余弦在 u 处的函数值（供奇偶性 / 测试使用）。</summary>
    public static float ValueAt(Stroke s, float u)
        => s == null ? 0f : ValueAt(s.Kind, ElemFuncGeometry.EffectiveParam(s),
            ElemFuncGeometry.EffectiveParamB(s), u);

    // ---- 读数 / 规范解析式 ------------------------------------------------------

    public static string FormatReadout(float a, float omega)
        => ElemFuncWave.FormatPeakReadout(a, omega);

    private static string Num(float v)
    {
        if (MathF.Abs(v) < 5e-4f) return "0";
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static string FormatPointLabel(float u, float v)
        => "(" + Num(u) + ", " + Num(v) + ")";

    public static string FormatFormula(Stroke s)
        => s == null ? ""
            : FormatFormula(s.Kind, ElemFuncGeometry.EffectiveParam(s),
                ElemFuncGeometry.EffectiveParamB(s));

    public static string FormatFormula(StrokeKind kind, float rawA, float rawOmega)
    {
        if (!IsKind(kind)) return "";
        float a = EffectiveA(kind, rawA);
        float omega = EffectiveOmega(kind, rawOmega);
        string lead = MathF.Abs(a - 1f) < 1e-4f ? ""
                    : MathF.Abs(a + 1f) < 1e-4f ? "-"
                    : Num(a);
        bool bareX = MathF.Abs(omega - 1f) < 1e-4f;
        string body = kind switch
        {
            StrokeKind.Sine => bareX ? "sin x" : "sin(" + Num(omega) + "x)",
            StrokeKind.Cosine => bareX ? "cos x" : "cos(" + Num(omega) + "x)",
            _ => bareX ? "tan x" : "tan(" + Num(omega) + "x)",
        };
        return "y = " + lead + body;
    }

    // ---- 旧三点存档 / 旧测试兼容（无损换算） -------------------------------------

    /// <summary>旧版 3 点正余弦：P0 为原点，P1/P2 推导外框与 A、ω（ω=1）。</summary>
    public static bool TryLegacyFrame(Stroke s, out Vector2 origin, out float unit,
        out float posX, out float posY, out float negX, out float negY,
        out float a, out float omega)
    {
        origin = default; unit = 8f; posX = posY = negX = negY = ElemFuncGeometry.MinHalfLocal;
        a = DefaultA; omega = DefaultOmega;
        if (s == null || s.Kind is not (StrokeKind.Sine or StrokeKind.Cosine)
            || s.Points.Count < 3) return false;
        var p0 = new Vector2(s.Points[0].X, s.Points[0].Y);
        var p1 = new Vector2(s.Points[1].X, s.Points[1].Y);
        var p2 = new Vector2(s.Points[2].X, s.Points[2].Y);
        float periodPx = MathF.Abs(p1.X - p0.X);
        if (!(periodPx > 1e-3f)) periodPx = 4f * MathF.Abs(p2.X - p0.X);
        if (!(periodPx > 1e-3f)) periodPx = 8f;
        float ampPx = MathF.Abs(p2.Y - p0.Y);
        if (!(ampPx > 1e-3f)) ampPx = MathF.Abs(p1.Y - p0.Y);
        if (!(ampPx > 1e-3f)) ampPx = 1f;
        origin = p0;
        unit = MathF.Max(0.25f, periodPx / MathF.Tau);
        omega = DefaultOmega;
        bool up = p2.Y <= p0.Y;
        if (MathF.Abs(p2.Y - p0.Y) < 1e-3f) up = p1.Y <= p0.Y;
        a = (up ? 1f : -1f) * (ampPx / unit);
        float widthPx = MathF.Max(MathF.Abs(p1.X - p0.X), MathF.Abs(p2.X - p0.X));
        float heightPx = MathF.Max(MathF.Abs(p1.Y - p0.Y), MathF.Abs(p2.Y - p0.Y));
        posX = MathF.Max(ElemFuncGeometry.MinHalfLocal, widthPx);
        negX = ElemFuncGeometry.MinHalfLocal;
        posY = MathF.Max(ElemFuncGeometry.MinHalfLocal, heightPx * 1.5f);
        negY = posY;
        return true;
    }
}
