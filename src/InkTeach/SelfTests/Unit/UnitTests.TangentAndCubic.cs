// [职责] P0-3 通用切线 + 三次函数纯逻辑回归：12 类函数解析求导与定义域防护、四向窗口裁剪/默认切点/读数、三次函数采样/极值/拐点/手柄反解/解析式/存档往返。
// [测试] --unittest TangentAndCubic
using System;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// P0-3 通用动切线 + 三次函数纯逻辑回归：
///   · 12 类函数解析求导精度与定义域边界防护；
///   · 四向窗口严格裁剪、默认切点选择、吸附与读数；
///   · 三次函数采样 / 极值 / 拐点 / 手柄反解（含双极值 ↔ 单调切换）/ 规范解析式 / 存档往返；
///   · 12 类「更多」溢出含切线且不超 MaxMoreRows、三次函数卡片与面板同步。
/// </summary>
internal static partial class UnitTestsTangentAndCubic
{
    private static Stroke MakeFunc(Tool tool, StrokeKind kind)
    {
        var s = new Stroke
        {
            Tool = tool,
            Kind = kind,
            Color = new Color4(0f, 0f, 0f, 1f),
            Width = 2f,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.AddPoint(190f, 190f, 1f, 0);
        return s;
    }

    private static (float u, float v) MathOf(Stroke s, Vector2 p)
    {
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return ((p.X - o.X) / unit, -(p.Y - o.Y) / unit);
    }

    private static Vector2 LocalOfMath(Stroke s, float u, float v)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        return new Vector2(o.X + u * unit, o.Y - v * unit);
    }

    private static bool Near(float a, float b, float tol) => MathF.Abs(a - b) <= tol;

    private static bool NearPt(Vector2 p, float u, float v, float tol)
        => MathF.Abs(p.X - u) <= tol && MathF.Abs(p.Y - v) <= tol;

    private static bool InBox(Stroke s, Vector2 p, float tol = 0.02f)
    {
        var box = ElemFuncGeometry.BoxLocal(s);
        return p.X >= box.MinX - tol && p.X <= box.MaxX + tol
               && p.Y >= box.MinY - tol && p.Y <= box.MaxY + tol;
    }

    private static void SetParams(Stroke s, float a = float.NaN, float b = float.NaN,
                                  float c = float.NaN, float d = float.NaN)
    {
        s.FuncParam = a;
        s.FuncParamB = b;
        s.FuncParamC = c;
        s.FuncParamD = d;
    }

    private static void CheckDeriv(Stroke s, float x, float yExpected, float slopeExpected,
                                   float yTol = 3e-3f, float slopeTol = 2e-3f)
    {
        string tag = s.Kind.ToString();
        Check.True(ElemFuncTangent.TryValueAndSlope(s, x, out float y, out float slope),
            $"{tag} 在 x={x} 应有定义", file: "TangentAndCubic");
        Check.Near(yExpected, y, yTol, file: "TangentAndCubic");
        Check.Near(slopeExpected, slope, slopeTol, file: "TangentAndCubic");
        const float h = 1e-3f;
        bool okL = ElemFuncTangent.TryValueAndSlope(s, x - h, out float yL, out _);
        bool okR = ElemFuncTangent.TryValueAndSlope(s, x + h, out float yR, out _);
        Check.True(okL && okR, $"{tag} 数值差分邻域应有定义", file: "TangentAndCubic");
        float num = (yR - yL) / (2f * h);
        Check.Near(slope, num, MathF.Max(0.04f * MathF.Abs(slope), 0.03f),
            file: "TangentAndCubic");
    }

    [UnitTest]
    internal static void TangentAndCubic_Derivatives_All12Kinds_AndDomainGuards()
    {
        // ---- 支持面：恰好 12 类初等 / 三角函数 ----
        var allKinds = new[]
        {
            StrokeKind.Linear, StrokeKind.Quadratic, StrokeKind.CubicFunc,
            StrokeKind.Reciprocal, StrokeKind.Exponential, StrokeKind.Logarithmic,
            StrokeKind.PowerFunc, StrokeKind.CheckFunc,
            StrokeKind.Wave, StrokeKind.Sine, StrokeKind.Cosine, StrokeKind.Tangent,
        };
        Check.Equal(12, allKinds.Length, file: "TangentAndCubic");
        foreach (var kind in allKinds)
        {
            Check.True(ElemFuncTangent.Supports(kind), $"{kind} 应支持通用切线", file: "TangentAndCubic");
            Check.True(ElemFuncGeometry.IsElemFuncKind(kind), $"{kind} 应属初等函数族", file: "TangentAndCubic");
        }
        Check.True(!ElemFuncTangent.Supports(StrokeKind.Circle)
                   && !ElemFuncTangent.Supports(StrokeKind.ConicEllipse)
                   && !ElemFuncTangent.Supports(StrokeKind.NumberLine),
            "非函数种类不支持通用切线", file: "TangentAndCubic");

        DerivativeChecks();
        DomainBoundaryGuards(allKinds);
    }

    private static void DerivativeChecks()
    {
        // ---- 12 类解析求导 + 数值差分校验 ----
        var lin = MakeFunc(Tool.Linear, StrokeKind.Linear);
        SetParams(lin, 2f, -3f);
        CheckDeriv(lin, 1.5f, 0f, 2f);

        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        SetParams(quad, 2f, 1f, -3f);
        CheckDeriv(quad, 2.5f, 1.5f, 6f);

        var cubic = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        SetParams(cubic, 1f, 0f, 0f, -3f);
        CheckDeriv(cubic, 2f, 2f, 9f);
        CheckDeriv(cubic, 0f, 0f, -3f);
        CheckDeriv(cubic, 1f, -2f, 0f);

        var recip = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        SetParams(recip, 4f);
        CheckDeriv(recip, 2f, 2f, -1f);
        CheckDeriv(recip, -2f, -2f, -1f);

        var exp = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        SetParams(exp, 2f);
        float expY = MathF.Pow(2f, 1.5f);
        CheckDeriv(exp, 1.5f, expY, expY * MathF.Log(2f));

        var log = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        SetParams(log, 2f);
        CheckDeriv(log, 4f, 2f, 1f / (4f * MathF.Log(2f)));

        var power = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        SetParams(power, 2f);
        CheckDeriv(power, 3f, 9f, 6f);
        SetParams(power, 1f / 3f);
        CheckDeriv(power, -8f, -2f, 1f / 12f);
        SetParams(power, 0.5f);
        CheckDeriv(power, 4f, 2f, 0.25f);
        SetParams(power, -0.5f);
        CheckDeriv(power, 4f, 0.5f, -1f / 16f);
        SetParams(power, -2f);
        CheckDeriv(power, -2f, 0.25f, 0.25f);
        SetParams(power, 0f);
        CheckDeriv(power, -2f, 1f, 0f);
        SetParams(power, 1.5f);
        CheckDeriv(power, 4f, 8f, 3f);

        var check = MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc);
        SetParams(check, 1f, 4f);
        CheckDeriv(check, 1f, 5f, -3f);
        CheckDeriv(check, -2f, -4f, 0f);

        var wave = MakeFunc(Tool.Wave, StrokeKind.Wave);
        SetParams(wave, 2f, 2f, MathF.PI / 6f, 1f);
        float angW = 2f * 0.5f + MathF.PI / 6f;
        CheckDeriv(wave, 0.5f, 2f * MathF.Sin(angW) + 1f, 4f * MathF.Cos(angW));

        var sine = MakeFunc(Tool.Sine, StrokeKind.Sine);
        SetParams(sine, 2f, 3f);
        CheckDeriv(sine, 0.4f, 2f * MathF.Sin(1.2f), 6f * MathF.Cos(1.2f));

        var cosine = MakeFunc(Tool.Cosine, StrokeKind.Cosine);
        SetParams(cosine, 2f, 3f);
        CheckDeriv(cosine, 0.4f, 2f * MathF.Cos(1.2f), -6f * MathF.Sin(1.2f));

        var tan = MakeFunc(Tool.Tangent, StrokeKind.Tangent);
        SetParams(tan, 2f, 1.5f);
        float c45 = MathF.Cos(0.45f);
        CheckDeriv(tan, 0.3f, 2f * MathF.Tan(0.45f), 3f / (c45 * c45));

    }

    private static void DomainBoundaryGuards(StrokeKind[] allKinds)
    {
        // ---- 定义域边界防护 ----
        Check.True(!ElemFuncTangent.TryValueAndSlope(null, 1f, out _, out _), "null 对象应失败", file: "TangentAndCubic");
        foreach (var kind in allKinds)
        {
            var st = MakeFunc(Tool.CubicFunc, kind);
            Check.True(!ElemFuncTangent.TryValueAndSlope(st, float.NaN, out _, out _),
                $"{kind} NaN 切点应失败", file: "TangentAndCubic");
            Check.True(!ElemFuncTangent.TryValueAndSlope(st, float.PositiveInfinity, out _, out _),
                $"{kind} Inf 切点应失败", file: "TangentAndCubic");
        }
        var circle = new Stroke { Kind = StrokeKind.Circle };
        Check.True(!ElemFuncTangent.TryValueAndSlope(circle, 1f, out _, out _),
            "非函数种类求导应失败", file: "TangentAndCubic");

        var recip = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        var exp = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        var log = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        var power = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        var check = MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc);
        var tan = MakeFunc(Tool.Tangent, StrokeKind.Tangent);
        SetParams(recip, 4f);
        Check.True(!ElemFuncTangent.TryValueAndSlope(recip, 0f, out _, out _), "反比例 x=0 无定义", file: "TangentAndCubic");
        Check.True(!ElemFuncTangent.TryValueAndSlope(recip, 1e-8f, out _, out _), "反比例近 0 应拒绝", file: "TangentAndCubic");

        SetParams(exp, float.NaN);
        Check.True(ElemFuncTangent.TryValueAndSlope(exp, 3f, out float expY3, out float expS3)
                   && float.IsFinite(expY3) && float.IsFinite(expS3),
            "指数默认底数 2 全域有定义", file: "TangentAndCubic");
        float expGap = ElemFuncGeometry.EffectiveParam(StrokeKind.Exponential, 1f);
        Check.True(MathF.Abs(expGap - 1f) >= 0.05f, $"指数底数 1 应被拉开间隙（实际 {expGap}）", file: "TangentAndCubic");
        float expLow = ElemFuncGeometry.EffectiveParam(StrokeKind.Exponential, -5f);
        Check.True(expLow > 0f, "非法底数应夹到正域", file: "TangentAndCubic");
        var es = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        SetParams(es, -5f);
        Check.True(ElemFuncTangent.TryValueAndSlope(es, 1f, out _, out _), "夹取后的底数应可求导", file: "TangentAndCubic");

        SetParams(log, 2f);
        Check.True(!ElemFuncTangent.TryValueAndSlope(log, 0f, out _, out _), "对数 x=0 无定义", file: "TangentAndCubic");
        Check.True(!ElemFuncTangent.TryValueAndSlope(log, -1f, out _, out _), "对数负 x 无定义", file: "TangentAndCubic");
        Check.True(!ElemFuncTangent.TryValueAndSlope(log, 1e-5f, out _, out _), "对数 1e-5 边界拒绝", file: "TangentAndCubic");
        Check.True(ElemFuncTangent.TryValueAndSlope(log, 2e-5f, out float logNearY, out float logNearS)
                   && float.IsFinite(logNearY) && float.IsFinite(logNearS),
            "对数 2e-5 应可求导", file: "TangentAndCubic");
        float logGap = ElemFuncGeometry.EffectiveParam(StrokeKind.Logarithmic, 1f);
        Check.True(MathF.Abs(logGap - 1f) >= 0.05f, $"对数底数 1 应被拉开间隙（实际 {logGap}）", file: "TangentAndCubic");
        SetParams(log, 1f);
        Check.True(ElemFuncTangent.TryValueAndSlope(log, 2f, out _, out _), "夹取后的对数底数应可求导", file: "TangentAndCubic");

        SetParams(power, 2f);
        Check.True(ElemFuncTangent.TryValueAndSlope(power, 0f, out float p0y, out float p0s)
                   && Near(p0y, 0f, 1e-5f) && Near(p0s, 0f, 1e-5f), "x² 在 0 处求导为 0", file: "TangentAndCubic");
        SetParams(power, -2f);
        Check.True(!ElemFuncTangent.TryValueAndSlope(power, 0f, out _, out _)
                   && !ElemFuncTangent.TryValueAndSlope(power, 1e-7f, out _, out _),
            "x⁻² 在 0 附近无定义", file: "TangentAndCubic");
        SetParams(power, 0.5f);
        Check.True(!ElemFuncTangent.TryValueAndSlope(power, 0f, out _, out _)
                   && !ElemFuncTangent.TryValueAndSlope(power, -4f, out _, out _)
                   && !ElemFuncTangent.TryValueAndSlope(power, 1e-6f, out _, out _),
            "√x 定义域 x>0 边界防护", file: "TangentAndCubic");
        SetParams(power, 1f / 3f);
        Check.True(!ElemFuncTangent.TryValueAndSlope(power, 0f, out _, out _), "x^(1/3) 在 0 处导数不存在", file: "TangentAndCubic");
        Check.True(ElemFuncTangent.TryValueAndSlope(power, -8f, out _, out _), "x^(1/3) 负支可求导", file: "TangentAndCubic");
        SetParams(power, -0.5f);
        Check.True(!ElemFuncTangent.TryValueAndSlope(power, 0f, out _, out _)
                   && !ElemFuncTangent.TryValueAndSlope(power, -4f, out _, out _),
            "x^(-1/2) 只取 x>0", file: "TangentAndCubic");
        SetParams(power, 1.5f);
        Check.True(!ElemFuncTangent.TryValueAndSlope(power, 0f, out _, out _)
                   && !ElemFuncTangent.TryValueAndSlope(power, -4f, out _, out _),
            "一般实数幂只取 x>0", file: "TangentAndCubic");

        SetParams(check, 1f, 4f);
        Check.True(!ElemFuncTangent.TryValueAndSlope(check, 0f, out _, out _)
                   && !ElemFuncTangent.TryValueAndSlope(check, 1e-7f, out _, out _),
            "对勾函数 x=0 附近无定义", file: "TangentAndCubic");

        SetParams(tan, 2f, 1f);
        Check.True(!ElemFuncTangent.TryValueAndSlope(tan, MathF.PI * 0.5f, out _, out _),
            "正切渐近线 x=π/2 应拒绝", file: "TangentAndCubic");
        Check.True(!ElemFuncTangent.TryValueAndSlope(tan, MathF.PI * 0.5f - 1e-4f, out _, out _),
            "正切近渐近线 cos 过小应拒绝", file: "TangentAndCubic");
        Check.True(ElemFuncTangent.TryValueAndSlope(tan, MathF.PI * 0.5f - 0.05f, out float tanY, out float tanS)
                   && float.IsFinite(tanY) && float.IsFinite(tanS),
            "正切渐近线内侧应有定义", file: "TangentAndCubic");
        CheckDeriv(tan, 0f, 0f, 2f);
    }

    [UnitTest]
    internal static void TangentAndCubic_Tangent_Clip_DefaultPoints_Handles_AndReadout()
    {
        // ---- 四向窗口精确裁剪（Liang–Barsky 等价） ----
        Check.True(ElemFuncTangent.ClipLine(0f, 2f, 0f, -3f, 5f, -4f, 4f, out float xa, out float xb)
                   && Near(xa, -3f, 1e-5f) && Near(xb, 5f, 1e-5f),
            "水平切线 y=2 应贯穿整个 x 窗口", file: "TangentAndCubic");
        Check.True(!ElemFuncTangent.ClipLine(0f, 5f, 0f, -3f, 5f, -4f, 4f, out _, out _),
            "水平切线 y=5 在窗外应无效", file: "TangentAndCubic");
        Check.True(ElemFuncTangent.ClipLine(0f, 0f, 1f, -2f, 2f, -1f, 3f, out xa, out xb)
                   && Near(xa, -1f, 1e-4f) && Near(xb, 2f, 1e-4f),
            "y=x 在 [-2,2]×[-1,3] 应裁到 x∈[-1,2]", file: "TangentAndCubic");
        Check.True(ElemFuncTangent.ClipLine(1f, 0f, 10f, -2f, 2f, -3f, 3f, out xa, out xb)
                   && Near(xa, 0.7f, 1e-4f) && Near(xb, 1.3f, 1e-4f),
            "陡斜线 y=10(x−1) 应按上下边裁到 x∈[0.7,1.3]", file: "TangentAndCubic");
        Check.True(!ElemFuncTangent.ClipLine(0f, 20f, -1f, -2f, 2f, -3f, 3f, out _, out _),
            "整条切线与窗口无交应失败", file: "TangentAndCubic");
        Check.True(!ElemFuncTangent.ClipLine(0f, 0f, 1f, 1f, 1f, -1f, 1f, out _, out _),
            "零宽窗口应失败", file: "TangentAndCubic");

        // ---- 默认切点选择（按函数类型 + 四向窗口可见性） ----
        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        var cubic = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        var recip = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        var exp = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        var log = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        var power = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        var lin = MakeFunc(Tool.Linear, StrokeKind.Linear);
        var check = MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc);
        var wave = MakeFunc(Tool.Wave, StrokeKind.Wave);
        var sine = MakeFunc(Tool.Sine, StrokeKind.Sine);
        var cosine = MakeFunc(Tool.Cosine, StrokeKind.Cosine);
        var tan = MakeFunc(Tool.Tangent, StrokeKind.Tangent);

        Check.Near(1f, ElemFuncTangent.PreferredDefaultX0(quad), 1e-4f, file: "TangentAndCubic");
        Check.Near(1f, ElemFuncTangent.PreferredDefaultX0(cubic), 1e-4f, file: "TangentAndCubic");
        Check.Near(1f, ElemFuncTangent.PreferredDefaultX0(recip), 1e-4f, file: "TangentAndCubic");
        Check.Near(1f, ElemFuncTangent.PreferredDefaultX0(log), 1e-4f, file: "TangentAndCubic");
        Check.Near(1f, ElemFuncTangent.PreferredDefaultX0(power), 1e-4f, file: "TangentAndCubic");
        Check.Near(1f, ElemFuncTangent.PreferredDefaultX0(check), 1e-4f, file: "TangentAndCubic");
        foreach (var s0 in new[] { exp, lin, wave, sine, cosine, tan })
            Check.True(Near(0f, ElemFuncTangent.PreferredDefaultX0(s0), 1e-4f),
                $"{s0.Kind} 默认切点应为 x=0", file: "TangentAndCubic");

        // 默认切点：二次函数顶点横坐标 h+1；三次函数拐点横坐标 h+1。
        SetParams(quad, 1f, 2f, -1f);
        Check.Equal(3f, ElemFuncTangent.PreferredDefaultX0(quad), file: "TangentAndCubic");
        SetParams(cubic, 1f, -1f, 0f, -3f);
        Check.Equal(0f, ElemFuncTangent.PreferredDefaultX0(cubic), file: "TangentAndCubic");
        SetParams(cubic, 1f, 0f, 0f, -3f);
        Check.Equal(1f, ElemFuncTangent.PreferredDefaultX0(cubic), file: "TangentAndCubic");

        // 默认切点不在视野内时自动选最近的可见点：y=x²-9 在 ±3.5 窗口只在 |x|≥√5.5≈2.345 可见。
        SetParams(quad, 1f, 0f, -9f);
        float vis = ElemFuncTangent.DefaultX0(quad, -3.5f, 3.5f, -3.5f, 3.5f);
        bool visOk = ElemFuncTangent.TryValueAndSlope(quad, vis, out float vy, out _);
        Check.True(vis > 2.3f && vis <= 3.5f && visOk && vy >= -3.51f && vy <= 3.51f,
            $"默认切点应选最近可见点，实际 x={vis:F3} y={vy:F2}", file: "TangentAndCubic");

        // 用户已存切点优先，仍受窗口/定义域夹取；非法值回退默认。
        SetParams(cubic, 1f, 0f, 0f, -3f);
        cubic.FuncTangentX = 2f;
        Check.Near(2f, ElemFuncTangent.EffectiveX0(cubic, -3.5f, 3.5f, -3.5f, 3.5f), 1e-4f, file: "TangentAndCubic");
        cubic.FuncTangentX = 99f;
        float effFar = ElemFuncTangent.EffectiveX0(cubic, -3.5f, 3.5f, -3.5f, 3.5f);
        bool farOk = ElemFuncTangent.TryValueAndSlope(cubic, effFar, out float farY, out _);
        Check.True(effFar >= -3.5f && effFar <= 3.5f && farOk && farY >= -3.51f && farY <= 3.51f,
            $"存点越界应夹到可见点，实际 x={effFar:F2} y={farY:F2}", file: "TangentAndCubic");
        cubic.FuncTangentX = float.NaN;
        Check.Near(1f, ElemFuncTangent.EffectiveX0(cubic), 1e-4f, file: "TangentAndCubic");

        // ---- TryGetGeometry：默认三次函数切点 = 右极值 (1,-2)，k=0 水平线贯穿窗口 ----
        cubic.FuncShowTangent = true;
        Check.True(ElemFuncTangent.TryGetGeometry(cubic, out var g) && g.Valid,
            "默认三次函数切线应有效", file: "TangentAndCubic");
        Check.Near(1f, g.X0, 1e-4f, file: "TangentAndCubic");
        Check.Near(-2f, g.Y0, 1e-4f, file: "TangentAndCubic");
        Check.Near(0f, g.Slope, 1e-4f, file: "TangentAndCubic");
        var box = ElemFuncGeometry.BoxLocal(cubic);
        Check.True(Near(g.LineA.X, box.MinX, 1e-3f) && Near(g.LineB.X, box.MaxX, 1e-3f),
            "水平切线应正好贴左右窗口边界", file: "TangentAndCubic");
        var pLocal = LocalOfMath(cubic, 1f, -2f);
        Check.True(Vector2.Distance(g.PointLocal, pLocal) < 1e-3f, "切点局部位置应落在曲线上", file: "TangentAndCubic");
        Check.True(Near(g.LineA.Y, pLocal.Y, 1e-3f) && Near(g.LineB.Y, pLocal.Y, 1e-3f),
            "水平切线线段应与切点同高", file: "TangentAndCubic");
        Check.True(InBox(cubic, g.LineA) && InBox(cubic, g.LineB), "裁剪端点不得出四向窗口", file: "TangentAndCubic");

        // 线性 y=x：切线就是对角线，严格裁到窗口两角。
        SetParams(lin, 1f, 0f);
        lin.FuncShowTangent = true;
        Check.True(ElemFuncTangent.TryGetGeometry(lin, out var gl) && gl.Valid, "y=x 切线应有效", file: "TangentAndCubic");
        Check.Near(0f, gl.X0, 1e-4f, file: "TangentAndCubic");
        Check.Near(1f, gl.Slope, 1e-4f, file: "TangentAndCubic");
        Check.True(InBox(lin, gl.LineA) && InBox(lin, gl.LineB), "y=x 切线端点必须在窗口内", file: "TangentAndCubic");
        Check.True(Near(MathF.Abs(gl.LineA.X - gl.LineB.X), box.MaxX - box.MinX, 1e-3f)
                   && Near(MathF.Abs(gl.LineA.Y - gl.LineB.Y), box.MaxY - box.MinY, 1e-3f),
            "y=x 切线应裁到窗口对角", file: "TangentAndCubic");

        // 曲线整体在窗口外：不得伪造贴着边界的切点（顶点在窗口上方，全程高于 maxV）。
        SetParams(quad, 6f, 0f, 10f);
        quad.FuncShowTangent = true;
        Check.True(!ElemFuncTangent.TryGetGeometry(quad, out _),
            "窗口内看不到切点时 TryGetGeometry 应失败", file: "TangentAndCubic");
        Check.True(!ElemFuncTangent.TryGeometryLocal(quad, out bool hasLine, out _, out _, out _, out _, out _)
                   && !hasLine, "TryGeometryLocal 对不可见切点应返回 false", file: "TangentAndCubic");

        SlopeLabelAndHandleChecks(cubic, lin, quad, check, sine, tan);
    }

    private static void SlopeLabelAndHandleChecks(Stroke cubic, Stroke lin, Stroke quad,
        Stroke check, Stroke sine, Stroke tan)
    {
        var pLocal = LocalOfMath(cubic, 1f, -2f);
        ElemFuncTangent.TryGetGeometry(cubic, out var g);
        // ---- 斜率标签 / 胶囊读数 ----
        Check.Equal("k = 1", ElemFuncTangent.FormatSlopeLabel(1f), file: "TangentAndCubic");
        Check.Equal("k = 0", ElemFuncTangent.FormatSlopeLabel(-0f), file: "TangentAndCubic");
        Check.Equal("k = -1.5", ElemFuncTangent.FormatSlopeLabel(-1.5f), file: "TangentAndCubic");
        Check.Equal("k = 0.25", ElemFuncTangent.FormatSlopeLabel(0.25f), file: "TangentAndCubic");
        Check.Equal("P(1, -2)  k = 0（切线水平）", ElemFuncTangent.FormatReadout(cubic, 1f), file: "TangentAndCubic");
        Check.Equal("P(1, -2)  k = 0（切线水平）", ElemFuncTangent.FormatReadout(cubic), file: "TangentAndCubic");
        Check.Equal("P(0, 0)  k = 1", ElemFuncTangent.FormatReadout(lin, 0f), file: "TangentAndCubic");

        // ---- 切点手柄位置 / 拖动 / 吸附 ----
        Check.True(Vector2.Distance(ElemFuncTangent.HandleLocal(cubic), pLocal) < 1e-3f,
            "切点手柄应在默认切点 (1,-2)", file: "TangentAndCubic");
        Check.Near(1f, ElemFuncTangent.SnapX(cubic, 1.07f, -3.5f, 3.5f, -3.5f, 3.5f), 1e-4f,
            file: "TangentAndCubic");
        Check.Near(-1f, ElemFuncTangent.SnapX(cubic, -0.95f, -3.5f, 3.5f, -3.5f, 3.5f), 1e-4f,
            file: "TangentAndCubic");
        Check.Near(0.5f, ElemFuncTangent.SnapX(cubic, 0.47f, -3.5f, 3.5f, -3.5f, 3.5f), 1e-4f,
            file: "TangentAndCubic");
        Check.Near(0.23f, ElemFuncTangent.SnapX(cubic, 0.23f, -3.5f, 3.5f, -3.5f, 3.5f), 1e-4f,
            file: "TangentAndCubic");
        Check.Near(1.07f, ElemFuncTangent.SnapX(cubic, 1.07f, -3.5f, 3.5f, -3.5f, 3.5f, snap: false), 1e-4f,
            file: "TangentAndCubic");
        // 重置为默认 y=x²−1（顶点 (0,-1) 在窗口内）供吸附测试。
        SetParams(quad, 1f, 0f, -1f);
        Check.Near(0f, ElemFuncTangent.SnapX(quad, 0.05f, -3.5f, 3.5f, -3.5f, 3.5f), 1e-4f,
            file: "TangentAndCubic");
        Check.Near(0.5f, ElemFuncTangent.SnapX(quad, 0.55f, -3.5f, 3.5f, -3.5f, 3.5f), 1e-4f,
            file: "TangentAndCubic");
        SetParams(check, 0.5f, 2f);
        Check.Near(2f, ElemFuncTangent.SnapX(check, 1.95f, -3.5f, 3.5f, -3.5f, 3.5f), 1e-4f,
            file: "TangentAndCubic");
        Check.Near(MathF.PI * 0.5f, ElemFuncTangent.SnapX(sine, 1.56f, -3.5f, 3.5f, -3.5f, 3.5f), 1e-3f,
            file: "TangentAndCubic");
        float tanNearPole = ElemFuncTangent.SnapX(tan, MathF.PI * 0.5f - 0.02f, -3.5f, 3.5f, -3.5f, 3.5f);
        Check.True(tanNearPole < MathF.PI * 0.5f - 0.015f, "正切切点不得吸附到无定义的渐近线", file: "TangentAndCubic");

        Check.Near(2f, ElemFuncTangent.XFromLocal(cubic, LocalOfMath(cubic, 2.02f, 1f)), 1e-4f,
            file: "TangentAndCubic");
        Check.Near(1.73f, ElemFuncTangent.XFromLocal(cubic, LocalOfMath(cubic, 1.73f, 1f)), 1e-4f,
            file: "TangentAndCubic");
        Check.Near(3.5f, ElemFuncTangent.XFromLocal(lin, LocalOfMath(lin, 99f, 0f), snap: false), 1e-3f,
            file: "TangentAndCubic");
        Check.True(ElemFuncTangent.TryGeometryLocal(lin, out bool hasLine, out var pt, out _, out _, out float lx0, out float lSlope)
                   && hasLine && Near(lx0, 0f, 1e-4f) && Near(lSlope, 1f, 1e-4f)
                   && Vector2.Distance(pt, LocalOfMath(lin, 0f, 0f)) < 1e-3f,
            "TryGeometryLocal 应给出切点与斜率", file: "TangentAndCubic");

        // ---- 辅助外接：开切线计入、预览小样不计入 ----
        var r = RectF.Empty;
        ElemFuncTangent.AddAuxBounds(ref r, cubic);
        Check.True(!r.IsEmpty && r.Contains(g.PointLocal.X, g.PointLocal.Y),
            "开切线后辅助外接应包住切点", file: "TangentAndCubic");
        var rOff = RectF.Empty;
        var hidden = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        ElemFuncTangent.AddAuxBounds(ref rOff, hidden);
        Check.True(rOff.IsEmpty, "未开切线不计入辅助外接", file: "TangentAndCubic");
        var rPrev = RectF.Empty;
        var preview = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        preview.FuncShowTangent = true;
        preview.PreviewNoAux = true;
        ElemFuncTangent.AddAuxBounds(ref rPrev, preview);
        Check.True(rPrev.IsEmpty, "卡片小样不计入切线辅助外接", file: "TangentAndCubic");

        // ---- 一步撤销：拖切点只改 FuncTangentX ----
        var doc = new InkDocument();
        var tst = MakeFunc(Tool.Linear, StrokeKind.Linear);
        SetParams(tst, 1f, 0f);
        tst.FuncShowTangent = true;
        doc.AddStroke(tst);
        doc.ClearHistory();
        bool ok = doc.ApplyGeometry(tst, ConicAuxGeometry.CopyPoints(tst), null, null, null,
            null, null, null, null, null, null, null, null, null, null, null, newFuncTangentX: 2.25f);
        Check.True(ok && Near(tst.FuncTangentX, 2.25f, 1e-4f) && doc.UndoDepth == 1,
            "ApplyGeometry 应写回 FuncTangentX 且一步撤销", file: "TangentAndCubic");
        doc.Undo();
        Check.True(float.IsNaN(tst.FuncTangentX), "撤销后 FuncTangentX 恢复 NaN", file: "TangentAndCubic");
        tst.SetFuncShowTangent(true);
        tst.SetFuncTangentX(1.5f);
        Check.True(tst.FuncShowTangent && Near(tst.FuncTangentX, 1.5f, 1e-5f), "setter 正常", file: "TangentAndCubic");
    }

    [UnitTest]
    internal static void TangentAndCubic_Cubic_Sampling_Extrema_Handles_Formula_AndSerializer()
    {
        // ---- 参数默认与夹取 ----
        Check.Near(1f, ElemFuncCubic.EffectiveParam(StrokeKind.CubicFunc, float.NaN), 1e-5f, file: "TangentAndCubic");
        Check.Near(0f, ElemFuncCubic.EffectiveParamB(StrokeKind.CubicFunc, float.NaN), 1e-5f, file: "TangentAndCubic");
        Check.Near(0f, ElemFuncCubic.EffectiveParamC(StrokeKind.CubicFunc, float.NaN), 1e-5f, file: "TangentAndCubic");
        Check.Near(-3f, ElemFuncCubic.EffectiveParamD(StrokeKind.CubicFunc, float.NaN), 1e-5f, file: "TangentAndCubic");
        Check.Near(0.1f, ElemFuncCubic.EffectiveParam(StrokeKind.CubicFunc, 0f), 1e-5f, file: "TangentAndCubic");
        Check.Near(-0.1f, ElemFuncCubic.EffectiveParam(StrokeKind.CubicFunc, -0.05f), 1e-5f, file: "TangentAndCubic");
        Check.Near(4f, ElemFuncCubic.EffectiveParam(StrokeKind.CubicFunc, 99f), 1e-5f, file: "TangentAndCubic");
        Check.Near(-4f, ElemFuncCubic.EffectiveParam(StrokeKind.CubicFunc, -99f), 1e-5f, file: "TangentAndCubic");
        Check.Near(10f, ElemFuncCubic.EffectiveParamB(StrokeKind.CubicFunc, 99f), 1e-5f, file: "TangentAndCubic");
        Check.Near(-10f, ElemFuncCubic.EffectiveParamB(StrokeKind.CubicFunc, -99f), 1e-5f, file: "TangentAndCubic");
        Check.Near(10f, ElemFuncCubic.EffectiveParamC(StrokeKind.CubicFunc, 99f), 1e-5f, file: "TangentAndCubic");
        Check.Near(-10f, ElemFuncCubic.EffectiveParamC(StrokeKind.CubicFunc, -99f), 1e-5f, file: "TangentAndCubic");
        Check.Near(12f, ElemFuncCubic.EffectiveParamD(StrokeKind.CubicFunc, 99f), 1e-5f, file: "TangentAndCubic");
        Check.Near(-12f, ElemFuncCubic.EffectiveParamD(StrokeKind.CubicFunc, -99f), 1e-5f, file: "TangentAndCubic");

        var cubic = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        Check.Near(2f, ElemFuncCubic.ValueAt(cubic, 2f), 1e-5f, file: "TangentAndCubic");
        Check.Near(9f, ElemFuncCubic.SlopeAt(1f, 0f, -3f, 2f), 1e-5f, file: "TangentAndCubic");
        Check.True(ElemFuncCubic.HasExtrema(1f, -3f), "a·p<0 有双极值", file: "TangentAndCubic");
        Check.True(!ElemFuncCubic.HasExtrema(1f, 0f) && !ElemFuncCubic.HasExtrema(1f, 3f)
                   && !ElemFuncCubic.HasExtrema(-1f, -3f), "a·p≥0 单调无极值", file: "TangentAndCubic");
        Check.True(ElemFuncCubic.HasExtrema(-1f, 3f), "a=-1,p=3 有双极值", file: "TangentAndCubic");
        Check.True(ElemFuncCubic.TryExtremaX(1f, 0f, -3f, out float xl, out float xr)
                   && Near(xl, -1f, 1e-5f) && Near(xr, 1f, 1e-5f),
            "默认 y=x³−3x 极值横坐标 ±1", file: "TangentAndCubic");
        Check.Near(2f, ElemFuncCubic.ValueAt(1f, 0f, 0f, -3f, xl), 1e-5f, file: "TangentAndCubic");
        Check.Near(-2f, ElemFuncCubic.ValueAt(1f, 0f, 0f, -3f, xr), 1e-5f, file: "TangentAndCubic");
        Check.True(!ElemFuncCubic.TryExtremaX(1f, 0f, 0f, out float nx1, out float nx2)
                   && Near(nx1, 0f, 1e-5f) && Near(nx2, 0f, 1e-5f),
            "p=0 无极值时返回 false", file: "TangentAndCubic");

        // ---- 精确采样：默认 y=x³−3x 单支、三关键点、严格不出框 ----
        var mono = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        SetParams(mono, 1f, 0f, 0f, 0f);
        CubicSamplingAndKeyPoints(cubic, mono);
        CubicHandlesAndDrag(cubic, mono);
        CubicFormulaDemoAndSerializer(cubic);
    }

    private static void CubicSamplingAndKeyPoints(Stroke cubic, Stroke mono)
    {
        // ---- 精确采样：默认 y=x³−3x 单支、三关键点、严格不出框 ----
        var branches = ElemFuncGeometry.MainPolylines(cubic);
        Check.Equal(1, branches.Count, file: "TangentAndCubic");
        bool hasInf = false, hasMin = false, hasMax = false;
        foreach (var p in branches[0])
        {
            var (u, v) = MathOf(cubic, p);
            Check.True(InBox(cubic, p), "三次函数采样必须落在四向窗口内", file: "TangentAndCubic");
            Check.True(Near(v, u * u * u - 3f * u, 0.05f * MathF.Max(1f, MathF.Abs(v))),
                $"三次函数应满足 y=x³−3x，实际 u={u:F2} v={v:F2}", file: "TangentAndCubic");
            if (NearPt(new Vector2(u, v), 0f, 0f, 0.02f)) hasInf = true;
            if (NearPt(new Vector2(u, v), -1f, 2f, 0.02f)) hasMax = true;
            if (NearPt(new Vector2(u, v), 1f, -2f, 0.02f)) hasMin = true;
        }
        Check.True(hasInf && hasMax && hasMin, "默认采样应精确经过拐点 (0,0) 与极值 (±1,∓2)", file: "TangentAndCubic");

        // 陡峭单调 y=x³：可见区间被严格裁到 |x|≤∛3.5≈1.518，两端贴上下边界且单支连续。
        var mBranches = ElemFuncGeometry.MainPolylines(mono);
        Check.Equal(1, mBranches.Count, file: "TangentAndCubic");
        float maxAbsV = 0f, maxAbsU = 0f;
        foreach (var p in mBranches[0])
        {
            var (u, v) = MathOf(mono, p);
            Check.True(InBox(mono, p), "y=x³ 采样必须严格裁剪在窗口内", file: "TangentAndCubic");
            Check.True(Near(v, u * u * u, 0.06f * MathF.Max(1f, MathF.Abs(v))),
                $"y=x³ 采样应满足解析式，实际 u={u:F3} v={v:F3}", file: "TangentAndCubic");
            maxAbsV = MathF.Max(maxAbsV, MathF.Abs(v));
            maxAbsU = MathF.Max(maxAbsU, MathF.Abs(u));
        }
        float cubeRoot35 = MathF.Cbrt(3.5f);
        Check.True(Near(maxAbsV, 3.5f, 0.12f) && Near(maxAbsU, cubeRoot35, 0.08f),
            $"y=x³ 应在 ±∛3.5≈{cubeRoot35:F3} 处被裁平，实际 |u|max={maxAbsU:F3} |v|max={maxAbsV:F3}",
            file: "TangentAndCubic");

        // 一般参数：a=-1,h=1,k=0,p=3（左极值 -2、右极值 2、拐点 (1,0)），曲线连续且不出框。
        var shifted = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        SetParams(shifted, -1f, 1f, 0f, 3f);
        Check.True(ElemFuncCubic.TryExtremaX(-1f, 1f, 3f, out float sxl, out float sxr)
                   && Near(sxl, 0f, 1e-5f) && Near(sxr, 2f, 1e-5f),
            "a=-1,h=1,p=3 极值横坐标 0 与 2", file: "TangentAndCubic");
        var sBranches = ElemFuncGeometry.MainPolylines(shifted);
        Check.Equal(1, sBranches.Count, file: "TangentAndCubic");
        foreach (var p in sBranches[0])
        {
            var (u, v) = MathOf(shifted, p);
            float d = u - 1f;
            Check.True(InBox(shifted, p), "一般三次函数采样不出框", file: "TangentAndCubic");
            Check.True(Near(v, -d * d * d + 3f * d, 0.06f * MathF.Max(1f, MathF.Abs(v))),
                $"应满足 y=-(x-1)³+3(x-1)，实际 u={u:F2} v={v:F2}", file: "TangentAndCubic");
        }

        // ---- 极值 / 拐点关键点 ----
        Check.Equal(0, ElemFuncGeometry.KeyPointsLocal(cubic).Count, file: "TangentAndCubic");
        cubic.FocusTriangle = true;
        var keys = ElemFuncGeometry.KeyPointsLocal(cubic);
        Check.Equal(3, keys.Count, file: "TangentAndCubic");
        bool kInf = false, kMax = false, kMin = false;
        foreach (var kp in keys)
        {
            var (u, v) = MathOf(cubic, kp);
            if (NearPt(new Vector2(u, v), 0f, 0f, 0.02f)) kInf = true;
            if (NearPt(new Vector2(u, v), -1f, 2f, 0.02f)) kMax = true;
            if (NearPt(new Vector2(u, v), 1f, -2f, 0.02f)) kMin = true;
        }
        Check.True(kInf && kMax && kMin, "三次函数关键点 = 拐点 + 两个极值点", file: "TangentAndCubic");
        Check.True(ElemFuncCubic.KeyPoints(mono, new Vector2(100f, 100f),
                ElemFuncGeometry.GridUnitLocal(mono), -3.5f, 3.5f, -3.5f, 3.5f).Count == 1,
            "单调三次函数只有拐点一个关键点", file: "TangentAndCubic");
        // 极值出框时不硬塞进关键点。
        var wide = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        SetParams(wide, 1f, 5f, 0f, -3f);
        var wideKeys = ElemFuncCubic.KeyPoints(wide, new Vector2(100f, 100f),
            ElemFuncGeometry.GridUnitLocal(wide), -3.5f, 3.5f, -3.5f, 3.5f);
        Check.True(wideKeys.Count == 0, "拐点与极值都出框时关键点为空", file: "TangentAndCubic");

    }

    private static void CubicHandlesAndDrag(Stroke cubic, Stroke mono)
    {
        // ---- 手柄列表 / 位置 ----
        var hs = new ShapeHandle[12];
        int n = SelectionHandles.ShapeHandlesOf(cubic, hs);
        Check.True(n == 6 && hs[0] == ShapeHandle.FuncParam2 && hs[1] == ShapeHandle.FuncParam
                   && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom,
            $"三次函数默认也发 FuncParam2(拐点)/FuncParam(形态) + 四向裁剪手柄，实际 n={n}", file: "TangentAndCubic");
        cubic.ShowAxes = true;
        n = SelectionHandles.ShapeHandlesOf(cubic, hs);
        Check.True(n == 6 && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom,
            "三次函数开坐标系发四向独立拉轴手柄", file: "TangentAndCubic");
        cubic.FuncShowTangent = true;
        n = SelectionHandles.ShapeHandlesOf(cubic, hs);
        Check.True(n == 7 && hs[2] == ShapeHandle.FuncTangent
                   && hs[3] == ShapeHandle.AxisRight && hs[6] == ShapeHandle.AxisBottom,
            "三次函数开切线追加切点手柄", file: "TangentAndCubic");
        cubic.FuncShowInterval = true;
        n = SelectionHandles.ShapeHandlesOf(cubic, hs);
        Check.True(n == 9 && hs[7] == ShapeHandle.FuncIntervalA && hs[8] == ShapeHandle.FuncIntervalB,
            "三次函数开区间追加左右端点手柄", file: "TangentAndCubic");
        cubic.Grid = true;
        n = SelectionHandles.ShapeHandlesOf(cubic, hs);
        Check.True(n == 10 && hs[9] == ShapeHandle.Vertex3, "三次函数开网格追加格距手柄", file: "TangentAndCubic");

        var inflectionLocal = ElemFuncCubic.InflectionHandleLocal(cubic, new Vector2(100f, 100f),
            ElemFuncGeometry.GridUnitLocal(cubic), -3.5f, 3.5f, -3.5f, 3.5f);
        Check.True(Vector2.Distance(inflectionLocal, LocalOfMath(cubic, 0f, 0f)) < 1e-3f,
            "拐点手柄应在 (h,k)=(0,0)", file: "TangentAndCubic");
        Check.True(Vector2.Distance(SelectionHandles.ShapeHandleLocal(cubic, ShapeHandle.FuncParam2),
                LocalOfMath(cubic, 0f, 0f)) < 1e-3f, "FuncParam2 手柄位置 = 拐点", file: "TangentAndCubic");
        Check.True(Vector2.Distance(SelectionHandles.ShapeHandleLocal(cubic, ShapeHandle.FuncParam),
                LocalOfMath(cubic, 1f, -2f)) < 1e-3f, "FuncParam 形态手柄默认在右极值 (1,-2)", file: "TangentAndCubic");
        Check.True(Vector2.Distance(SelectionHandles.ShapeHandleLocal(mono, ShapeHandle.FuncParam),
                LocalOfMath(mono, 1f, 1f)) < 1e-3f, "单调时形态手柄在 (h+1, f(h+1))=(1,1)", file: "TangentAndCubic");
        var shifted2 = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        SetParams(shifted2, 1f, 3f, 0f, -3f);
        Check.True(Vector2.Distance(SelectionHandles.ShapeHandleLocal(shifted2, ShapeHandle.FuncParam),
                LocalOfMath(shifted2, 2f, 2f)) < 1e-3f, "右极值出框时回退到框内左极值 (2,2)", file: "TangentAndCubic");

        // ---- 拐点手柄拖动反解（0.5 吸附） ----
        ElemFuncCubic.InflectionFromLocal(cubic, LocalOfMath(cubic, 2.04f, -1.47f), true,
            out float newH, out float newK);
        Check.True(Near(newH, 2f, 1e-4f) && Near(newK, -1.5f, 1e-4f),
            $"拐点拖动应吸附 0.5：实际 ({newH:F3},{newK:F3})", file: "TangentAndCubic");
        ElemFuncCubic.InflectionFromLocal(cubic, LocalOfMath(cubic, 2.04f, -1.47f), false,
            out newH, out newK);
        Check.True(Near(newH, 2.04f, 1e-3f) && Near(newK, -1.47f, 1e-3f),
            "按住 Alt 拖动不吸附", file: "TangentAndCubic");
        ElemFuncHandles.FuncParam2FromLocal(cubic, LocalOfMath(cubic, 2.04f, -1.47f), true,
            out float wB, out float wC, out bool hasC);
        Check.True(hasC && Near(wB, 2f, 1e-4f) && Near(wC, -1.5f, 1e-4f),
            "FuncParam2FromLocal 包装三次拐点反解", file: "TangentAndCubic");

        // ---- 形态手柄拖动反解：双极值 ↔ 单调切换 ----
        ElemFuncCubic.ShapeFromLocal(cubic, LocalOfMath(cubic, 2f, -4f), false,
            out float sA, out float sP);
        Check.True(Near(sA, 0.25f, 1e-4f) && Near(sP, -3f, 1e-4f)
                   && ElemFuncCubic.HasExtrema(sA, sP)
                   && Near(ElemFuncCubic.SlopeAt(sA, 0f, sP, 2f), 0f, 1e-3f)
                   && Near(ElemFuncCubic.ValueAt(sA, 0f, 0f, sP, 2f), -4f, 1e-3f),
            $"拖右极值到 (2,-4) 应反解 a=0.25,p=-3：实际 a={sA:F3} p={sP:F3}", file: "TangentAndCubic");
        ElemFuncCubic.ShapeFromLocal(cubic, LocalOfMath(cubic, 2f, 4f), false,
            out sA, out sP);
        Check.True(Near(sA, 0.5f, 1e-4f) && Near(sP, 0f, 1e-4f) && !ElemFuncCubic.HasExtrema(sA, sP),
            $"拖到 k 上方应切到无极值单调 a=0.5,p=0：实际 a={sA:F3} p={sP:F3}", file: "TangentAndCubic");
        // 单调 → 拖回 k 下方重新出现双极值。
        var monoStroke = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        SetParams(monoStroke, 0.5f, 0f, 0f, 0f);
        float dragA = ElemFuncHandles.FuncParamFromLocal(monoStroke, LocalOfMath(monoStroke, 2f, -4f),
            false, out _, out _, out float dragP, out bool hasP);
        Check.True(hasP && Near(dragA, 0.25f, 1e-4f) && Near(dragP, -3f, 1e-4f)
                   && ElemFuncCubic.HasExtrema(dragA, dragP),
            $"单调拖回 k 下方应恢复双极值：a={dragA:F3} p={dragP:F3}", file: "TangentAndCubic");
        // 开口向下对称验证。
        var down = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        SetParams(down, -1f, 0f, 0f, 3f);
        ElemFuncCubic.ShapeFromLocal(down, LocalOfMath(down, 1f, 2f), false, out sA, out sP);
        Check.True(Near(sA, -1f, 1e-4f) && Near(sP, 3f, 1e-4f) && ElemFuncCubic.HasExtrema(sA, sP),
            $"开口向下拖右极值上方：a={sA:F3} p={sP:F3}", file: "TangentAndCubic");
        ElemFuncCubic.ShapeFromLocal(down, LocalOfMath(down, 1f, -2f), false, out sA, out sP);
        Check.True(Near(sA, -2f, 1e-4f) && Near(sP, 0f, 1e-4f) && !ElemFuncCubic.HasExtrema(sA, sP),
            $"开口向下拖到 k 下方应切单调：a={sA:F3} p={sP:F3}", file: "TangentAndCubic");
        // 0.5 吸附 + d 下限 + a 夹取后 p 仍保证导数在拖动点为 0。
        ElemFuncCubic.ShapeFromLocal(cubic, LocalOfMath(cubic, 1.47f, -1.03f), true, out sA, out sP);
        Check.True(Near(sA, 1f / 6.75f, 1e-4f) && Near(sP, -1f, 1e-4f),
            $"形态手柄吸附 0.5：d=1.5,w=-1 → a=0.148,p=-1，实际 a={sA:F4} p={sP:F3}", file: "TangentAndCubic");
        ElemFuncCubic.ShapeFromLocal(cubic, LocalOfMath(cubic, 0.05f, -1f), false, out sA, out sP);
        Check.True(Near(sA, 4f, 1e-4f) && ElemFuncCubic.HasExtrema(sA, sP)
                   && Near(ElemFuncCubic.SlopeAt(sA, 0f, sP, 0.35f), 0f, 1e-2f),
            $"d 下限 0.35 且 a 夹到 4 后 p 按新 a 反算保持极值：a={sA:F2} p={sP:F3}", file: "TangentAndCubic");

    }

    private static void CubicFormulaDemoAndSerializer(Stroke cubic)
    {
        // ---- 规范解析式 ----
        Check.Equal("y = x³ - 3x", ElemFuncCubic.FormatFormula(StrokeKind.CubicFunc, float.NaN, float.NaN, float.NaN, float.NaN),
            file: "TangentAndCubic");
        Check.Equal("y = x³ - 3x", ElemFuncGeometry.FormatFormula(cubic), file: "TangentAndCubic");
        Check.True(ElemFuncCubic.FormatFormula(StrokeKind.CubicFunc, 1f, 1f, 2f, -3f) == "y = x³ - 3x² + 4",
            "展开 y=(x−1)³−3(x−1)+2 = x³−3x²+4", file: "TangentAndCubic");
        Check.True(ElemFuncCubic.FormatFormula(StrokeKind.CubicFunc, -1f, -1f, 0f, 0f) == "y = -x³ - 3x² - 3x - 1",
            "展开 y=−(x+1)³", file: "TangentAndCubic");
        Check.Equal("y = 0.5x³", ElemFuncCubic.FormatFormula(StrokeKind.CubicFunc, 0.5f, 0f, 0f, 0f),
            file: "TangentAndCubic");

        // ---- 描点作图演示 + 区间最值接线 ----
        Check.True(ElemFuncDemo.Supports(StrokeKind.CubicFunc), "三次函数应支持统一描点演示", file: "TangentAndCubic");
        ElemFuncDemo.Exit(cubic);
        cubic.FocusTriangle = false;
        cubic.ShowAxes = false;
        cubic.FuncShowTangent = false;
        cubic.FuncShowInterval = false;
        cubic.Grid = false;
        cubic.FuncParam = float.NaN;
        cubic.FuncParamB = float.NaN;
        cubic.FuncParamC = float.NaN;
        cubic.FuncParamD = float.NaN;
        Check.Equal("描点作图：拐点 (0, 0)", ElemFuncDemo.Readout(cubic), file: "TangentAndCubic");
        var samples = ElemFuncDemo.PlotSamplePoints(cubic);
        Check.True(samples.Count >= 5
                   && samples.Exists(x => x.IsKey && Near(x.U, 0f, 0.01f) && Near(x.V, 0f, 0.01f))
                   && samples.Exists(x => x.IsKey && Near(x.U, -1f, 0.01f) && Near(x.V, 2f, 0.01f))
                   && samples.Exists(x => x.IsKey && Near(x.U, 1f, 0.01f) && Near(x.V, -2f, 0.01f))
                   && samples.TrueForAll(x => Near(x.V, x.U * x.U * x.U - 3f * x.U, 0.05f)),
            $"三次函数描点应含拐点/极值关键点，实际 {samples.Count}", file: "TangentAndCubic");
        int revDemo = cubic.Revision;
        ElemFuncDemo.Enter(cubic);
        Check.True(cubic.ConicDemoOn && cubic.ConicDemoPlaying && cubic.Revision > revDemo, "三次函数进演示", file: "TangentAndCubic");
        ElemFuncDemo.Advance(cubic, 0.5f);
        Check.True(ElemFuncDemo.PlotProgress(cubic) > 0f, "三次函数演示自动推进", file: "TangentAndCubic");
        ElemFuncDemo.Exit(cubic);
        Check.True(!cubic.ConicDemoOn && !cubic.ConicDemoPlaying, "三次函数退出演示", file: "TangentAndCubic");
        ElemFuncInterval.EffectiveInterval(cubic, out float ia, out float ib);
        Check.True(Near(ia, -1.5f, 1e-4f) && Near(ib, 1.5f, 1e-4f), "三次函数默认区间 h±1.5", file: "TangentAndCubic");
        ElemFuncInterval.EvaluateExtrema(cubic, -1.5f, 2f, out var ext);
        var (minU, minV) = MathOf(cubic, ext.MinPoint);
        Check.True(ext.Valid && Near(minU, 1f, 0.05f) && Near(minV, -2f, 0.05f),
            $"区间最值应捕获极值点 (1,-2)，实际最小点 ({minU:F2},{minV:F2})", file: "TangentAndCubic");

        // ---- 存档往返 + Clone + v46 兼容回退 ----
        var rich = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        SetParams(rich, 2f, 1.5f, -0.5f, 4f);
        rich.FuncUnitLocal = 25.5f;
        rich.FuncNegHalfX = 130f;
        rich.FuncNegHalfY = 70f;
        rich.FuncShowFormula = true;
        rich.FuncShowInterval = true;
        rich.FuncIntervalA = -1.25f;
        rich.FuncIntervalB = 3.5f;
        rich.FuncShowTangent = true;
        rich.FuncTangentX = 2.25f;
        rich.FocusTriangle = true;
        rich.ShowAxes = true;
        rich.Grid = true;

        var clone = rich.Clone();
        Check.True(clone.Kind == StrokeKind.CubicFunc && clone.Points.Count == 2
                   && Near(clone.FuncParam, 2f, 1e-5f) && Near(clone.FuncParamB, 1.5f, 1e-5f)
                   && Near(clone.FuncParamC, -0.5f, 1e-5f) && Near(clone.FuncParamD, 4f, 1e-5f)
                   && Near(clone.FuncUnitLocal, 25.5f, 1e-4f)
                   && Near(clone.FuncNegHalfX, 130f, 1e-3f) && Near(clone.FuncNegHalfY, 70f, 1e-3f)
                   && clone.FuncShowFormula && clone.FuncShowInterval
                   && Near(clone.FuncIntervalA, -1.25f, 1e-4f) && Near(clone.FuncIntervalB, 3.5f, 1e-4f)
                   && clone.FuncShowTangent && Near(clone.FuncTangentX, 2.25f, 1e-4f)
                   && clone.FocusTriangle && clone.ShowAxes && clone.Grid,
            "Clone 应完整复制三次函数与切线字段", file: "TangentAndCubic");

        byte[] blob = InkSerializer.SaveStrokes(new[] { rich });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Kind == StrokeKind.CubicFunc && back.Points.Count == 2
                   && Near(back.FuncParam, 2f, 1e-4f) && Near(back.FuncParamB, 1.5f, 1e-4f)
                   && Near(back.FuncParamC, -0.5f, 1e-4f) && Near(back.FuncParamD, 4f, 1e-4f)
                   && Near(back.FuncUnitLocal, 25.5f, 1e-3f)
                   && Near(back.FuncNegHalfX, 130f, 1e-3f) && Near(back.FuncNegHalfY, 70f, 1e-3f)
                   && back.FuncShowFormula && back.FuncShowInterval
                   && Near(back.FuncIntervalA, -1.25f, 1e-4f) && Near(back.FuncIntervalB, 3.5f, 1e-4f)
                   && back.FuncShowTangent && Near(back.FuncTangentX, 2.25f, 1e-4f)
                   && back.FocusTriangle && back.ShowAxes && back.Grid,
            "v47 三次函数 + 切线字段应完整往返", file: "InkSerializer");
        Check.Equal("y = 2x³ - 9x² + 17.5x - 13.25",
            ElemFuncCubic.FormatFormula(back), file: "TangentAndCubic");

        var blank = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        blank.FuncShowTangent = true;
        blank.FuncTangentX = float.NaN;
        var blankBack = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { blank }), out _)[0];
        Check.True(float.IsNaN(blankBack.FuncParam) && float.IsNaN(blankBack.FuncParamB)
                   && float.IsNaN(blankBack.FuncParamC) && float.IsNaN(blankBack.FuncParamD)
                   && blankBack.FuncShowTangent && float.IsNaN(blankBack.FuncTangentX)
                   && Near(ElemFuncCubic.EffectiveParamD(blankBack), -3f, 1e-5f)
                   && ElemFuncCubic.FormatFormula(blankBack) == "y = x³ - 3x",
            "三次函数 / 切线默认 NaN 应保持 NaN 并回落默认解析式", file: "InkSerializer");

        // 真 v46 旧文件（裁掉末尾 5 字节 v47 字段并把头版本改 46）：切线回退 false/NaN，三次函数参数保留。
        byte[] v46 = blob.AsSpan(0, blob.Length - 5).ToArray();
        BitConverter.GetBytes(46).CopyTo(v46, 4);
        var old = InkSerializer.LoadStrokes(v46, out _)[0];
        Check.True(old.Kind == StrokeKind.CubicFunc
                   && Near(old.FuncParam, 2f, 1e-4f) && Near(old.FuncParamB, 1.5f, 1e-4f)
                   && Near(old.FuncParamC, -0.5f, 1e-4f) && Near(old.FuncParamD, 4f, 1e-4f)
                   && !old.FuncShowTangent && float.IsNaN(old.FuncTangentX),
            "v46 旧文件读入切线开关/切点应回退默认且三次函数参数不错位", file: "InkSerializer");
    }
}
