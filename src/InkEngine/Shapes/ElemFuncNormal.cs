// [职责] 概率统计「正态分布曲线」N(μ, σ²)（StrokeKind.NormalDist）纯数学：密度 / 导数 / Erf 精确概率、视觉纵轴放大、可见区间采样、均值 / 标准差手柄反解与解析式。
// [测试] --unittest UnitCircleAndNormal / --unittest TangentAndCubic

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal static class ElemFuncNormal
{
    public const float DefaultSigma = 1f;
    public const float SigmaMin = 0.4f;
    public const float SigmaMax = 3f;
    public const float SigmaStep = 0.1f;
    public const float DefaultMu = 0f;
    public const float MuMin = -8f;
    public const float MuMax = 8f;
    public const float MuStep = 0.5f;

    /// <summary>视觉纵轴放大系数：只用于绘制曲线 / 切线 / 区间阴影，数学读数与导数仍按标准密度。</summary>
    public const float VisualYScale = 3f;
    public const float InvSqrt2Pi = 0.3989422804f;
    public const float InvSqrt2 = 0.7071067812f;

    /// <summary>新建默认横向视野半宽（格单位）：±3.5 格。</summary>
    public const float CreationHalfXUnits = 3.5f;
    public const float CreationTopUnits = 1.75f;
    /// <summary>
    /// 新建默认下视野（格单位）：0.9 格。
    /// 2026-12-26 精修：原 0.25 格离 x 轴过近——底部 -y 拉轴手柄与 x 轴上区间端点手柄触屏易打架，
    /// 轴下也放不下 3σ 三层跨度指示线；放宽 0.65 格（0.25 → 0.9），并用 CreationBottomMinPx 兜底小图。
    /// </summary>
    public const float CreationBottomUnits = 0.9f;

    /// <summary>
    /// 新建默认下视野的像素下限（画布像素）：保证小图 / 高 DPI 下 3σ 跨度标注（按 ui 放大字号）
    /// 与底部 -y 拉轴手柄仍有呼吸空间，不因整张图偏小而退回旧竖排。
    /// </summary>
    public const float CreationBottomMinPx = 96f;

    public static bool IsKind(StrokeKind kind) => kind == StrokeKind.NormalDist;

    private static float ClampDef(float raw, float def, float lo, float hi)
        => Math.Clamp(float.IsFinite(raw) ? raw : def, lo, hi);

    public static float EffectiveSigma(StrokeKind kind, float raw) => ClampDef(raw, DefaultSigma, SigmaMin, SigmaMax);
    public static float EffectiveMu(StrokeKind kind, float raw) => ClampDef(raw, DefaultMu, MuMin, MuMax);
    public static float EffectiveSigma(Stroke s) => s == null ? DefaultSigma : EffectiveSigma(s.Kind, s.FuncParam);
    public static float EffectiveMu(Stroke s) => s == null ? DefaultMu : EffectiveMu(s.Kind, s.FuncParamB);

    // ---- 标准正态密度 / 导数 / 误差函数概率 ------------------------------------

    /// <summary>标准正态密度 f(x) = 1/(σ√(2π)) · e^(−(x−μ)²/(2σ²))。</summary>
    public static float Density(float sigma, float mu, float x)
    {
        float s = MathF.Max(sigma, 1e-4f);
        float z = (x - mu) / s;
        return MathF.Exp(-0.5f * z * z) * InvSqrt2Pi / s;
    }

    public static float Density(Stroke s, float x) => Density(EffectiveSigma(s), EffectiveMu(s), x);

    /// <summary>绘制用视觉纵坐标（标准密度 × VisualYScale）。</summary>
    public static float VisualValue(float sigma, float mu, float x) => Density(sigma, mu, x) * VisualYScale;

    public static float VisualValue(Stroke s, float x) => VisualValue(EffectiveSigma(s), EffectiveMu(s), x);

    /// <summary>解析导数 f'(x) = −(x−μ)/σ² · f(x)。</summary>
    public static float Derivative(float sigma, float mu, float x)
    {
        float s = MathF.Max(sigma, 1e-4f);
        float d = x - mu;
        return -d / (s * s) * Density(s, mu, x);
    }

    public static float Derivative(Stroke s, float x) => Derivative(EffectiveSigma(s), EffectiveMu(s), x);

    /// <summary>误差函数 erf(x)：Abramowitz &amp; Stegun 7.1.26，最大绝对误差 &lt; 1.5e-7。</summary>
    public static float Erf(float x)
    {
        if (!float.IsFinite(x)) return x > 0f ? 1f : -1f;
        float sign = x < 0f ? -1f : 1f;
        float ax = MathF.Abs(x);
        float t = 1f / (1f + 0.3275911f * ax);
        float poly = ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - 0.284496736f) * t
                     + 0.254829592f) * t;
        float y = 1f - poly * MathF.Exp(-ax * ax);
        return sign * y;
    }

    /// <summary>标准正态分布函数 Φ(z) = ½(1 + erf(z/√2))。</summary>
    public static float StandardCdf(float z) => 0.5f * (1f + Erf(z * InvSqrt2));

    /// <summary>任意区间概率 P(a ≤ X ≤ b)，精确误差函数计算。</summary>
    public static float Probability(float a, float b, float mu, float sigma)
    {
        if (a > b) (a, b) = (b, a);
        float s = MathF.Max(sigma, 1e-4f);
        float p = 0.5f * (Erf((b - mu) * InvSqrt2 / s) - Erf((a - mu) * InvSqrt2 / s));
        return Math.Clamp(p, 0f, 1f);
    }

    public static float Probability(float a, float b, Stroke s)
        => Probability(a, b, EffectiveMu(s), EffectiveSigma(s));

    /// <summary>新建默认视野归一：横向 ±3.5 格、纵向默认 [-0.9, 1.75] 视觉格（峰值足够饱满、轴下留足 3σ 标尺与 -y 手柄空间）。</summary>
    public static void ApplyCreationView(Stroke s, bool keepUnit)
    {
        if (s == null || !IsKind(s.Kind) || s.Points.Count < 2) return;
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        float posX = MathF.Max(ElemFuncGeometry.MinHalfLocal, MathF.Abs(s.Points[1].X - o.X));
        // 2026-12-26 修复拖动新建「正态分布太扁、贴在 x 轴」：
        // 旧写法第 1 帧就把 posX/3.5 写进 FuncUnitLocal，下一帧见到 FuncUnitLocal ≥ 4 就不再更新，
        // 拖到 350px 仍沿用首帧几像素换出来的极小格距，钟形峰值只剩十几像素。
        // 规则：!keepUnit（非同原点吸附叠画）每帧都按当前拖曳宽度重算并覆盖格距；
        //       只有 keepUnit（同坐标系叠画）才沿用起笔时带来的参考格距。
        float dragUnit = MathF.Max(ElemFuncGeometry.MinHalfLocal, posX / CreationHalfXUnits);
        float unit = !keepUnit
            ? dragUnit
            : (float.IsFinite(s.FuncUnitLocal) && s.FuncUnitLocal >= 4f ? s.FuncUnitLocal : dragUnit);
        if (!keepUnit) s.SetFuncUnitLocal(unit);
        float maxU = MathF.Max(1.2f, posX / MathF.Max(unit, 1e-4f));
        posX = maxU * unit;
        // 纵向固定为 CreationTopUnits 格（1.75）：峰值 VisualValue(1,0,0)=0.39894×3≈1.197 格，
        // 占上半视野 1.197/1.75≈68.4%，稳定落在 65%~75%，不被指针高度拉扁/压扁。
        float wantTop = MathF.Max(ElemFuncGeometry.MinHalfLocal, CreationTopUnits * unit);
        float newPosY = wantTop;
        s.SetEnd(o.X + posX, o.Y - newPosY);
        float wantBottom = MathF.Max(CreationBottomUnits * unit, CreationBottomMinPx);
        s.SetFuncNegHalf(posX, MathF.Max(ElemFuncGeometry.MinHalfLocal, wantBottom));
    }

    // ---- 采样 -------------------------------------------------------------

    private static List<float> GridXs(float xa, float xb, int n, float mu, float sigma)
    {
        var xs = new List<float>(n + 6);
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
        AddExtra(mu);
        AddExtra(mu - sigma);
        AddExtra(mu + sigma);
        xs.Sort();
        return xs;
    }

    /// <summary>在四向窗口内采样钟形曲线（纵坐标使用 VisualYScale 视觉放大；超出上边界截断、低于下边界断开）。</summary>
    public static void SampleNormal(Vector2 o, float unit, float minU, float maxU,
        float minV, float maxV, float sigma, float mu, int segments, List<List<Vector2>> result)
    {
        if (result == null || !(maxU > minU) || !(maxV > minV)) return;
        float s = Math.Clamp(sigma, SigmaMin, SigmaMax);
        float peak = VisualValue(s, mu, mu);
        if (peak < minV - 1e-4f) return;
        float spanPx = (maxU - minU) * unit;
        int n = segments > 0 ? segments
            : Math.Clamp((int)MathF.Ceiling(spanPx / 1.5f), 64, 520);
        var xs = GridXs(minU, maxU, n, mu, s);
        if (xs.Count < 2) return;
        var cur = new List<Vector2>(xs.Count);
        void Flush()
        {
            if (cur.Count >= 2) result.Add(new List<Vector2>(cur));
            cur.Clear();
        }
        for (int i = 0; i < xs.Count; i++)
        {
            float x = xs[i];
            float v = VisualValue(s, mu, x);
            if (v < minV - 1e-4f)
            {
                Flush();
                continue;
            }
            float vc = Math.Clamp(v, minV, maxV);
            cur.Add(ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x, vc));
        }
        Flush();
    }

    // ---- 手柄位置与拖动反解 -------------------------------------------------

    public static Vector2 MuHandleLocal(Stroke s)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float mu = EffectiveMu(s), sigma = EffectiveSigma(s);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, mu, VisualValue(sigma, mu, mu));
    }

    public static Vector2 SigmaHandleLocal(Stroke s)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float mu = EffectiveMu(s), sigma = EffectiveSigma(s);
        float x = mu + sigma;
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, x, VisualValue(sigma, mu, x));
    }

    public static float MuFromLocal(Stroke s, Vector2 local, bool snap = true)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        float u = (local.X - o.X) / MathF.Max(unit, 1e-4f);
        if (snap) u = MathF.Round(u / MuStep) * MuStep;
        return EffectiveMu(StrokeKind.NormalDist, u);
    }

    public static float SigmaFromLocal(Stroke s, Vector2 local, bool snap = true)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        float u = (local.X - o.X) / MathF.Max(unit, 1e-4f);
        float mu = EffectiveMu(s);
        float sig = u - mu;
        if (snap) sig = MathF.Round(sig / SigmaStep) * SigmaStep;
        return EffectiveSigma(StrokeKind.NormalDist, sig);
    }

    // ---- 文案 -------------------------------------------------------------

    private static string Short(float v)
    {
        if (MathF.Abs(v) < 5e-4f) return "0";
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static string FormatFormula(StrokeKind kind, float rawSigma, float rawMu)
    {
        float sigma = EffectiveSigma(kind, rawSigma);
        float mu = EffectiveMu(kind, rawMu);
        return "X ~ N(" + Short(mu) + ", " + Short(sigma) + "²)";
    }

    public static string FormatFormula(Stroke s)
        => s == null ? "" : FormatFormula(s.Kind, s.FuncParam, s.FuncParamB);

    public static string FormatMuReadout(float mu) => "μ = " + mu.ToString("0.0#", CultureInfo.InvariantCulture);
    public static string FormatSigmaReadout(float sigma) => "σ = " + sigma.ToString("0.0#", CultureInfo.InvariantCulture);
    public static string FormatMuAxisLabel(float mu) => "x = " + Short(mu);

    /// <summary>3σ 原则教材数值（人教版）：68.3% / 95.4% / 99.7%。</summary>
    public static string FormatSigmaPercent(int k) => k switch
    {
        1 => "68.3%",
        2 => "95.4%",
        _ => "99.7%",
    };

    public static string FormatIntervalProbability(float a, float b, float mu, float sigma)
    {
        float p = Probability(a, b, mu, sigma);
        return "P(" + a.ToString("0.00", CultureInfo.InvariantCulture)
             + " ≤ X ≤ " + b.ToString("0.00", CultureInfo.InvariantCulture)
             + ") = " + p.ToString("0.0000", CultureInfo.InvariantCulture);
    }
}
