// [职责] 初等函数与正弦/余弦教学演示态的运行控制与旧版动点辅助：支持判定、进出、推进；统一描点/五点作图的样本与连线见 ElemFuncDemo.Plot.cs。
// [测试] --unittest ElemFunc / --conicpaneltest / --elemfunctest

using System;
using System.Collections.Generic;
using System.Numerics;

namespace InkEngine;

/// <summary>描点作图演示的单个样本点：数学坐标、局部坐标、是否为定点与坐标文案。</summary>
internal readonly struct PlotSample
{
    public readonly float U;
    public readonly float V;
    public readonly Vector2 Local;
    public readonly bool IsKey;
    public readonly string Label;

    public PlotSample(float u, float v, Vector2 local, bool isKey, string label)
    {
        U = u; V = v; Local = local; IsKey = isKey; Label = label;
    }
}

internal static partial class ElemFuncDemo
{
    public const float ReciprocalPhasePerSec = 0.35f;
    public const float SymmetricPhasePerSec = 0.30f;
    public const float PlotCycleSec = 5.5f;
    public const float PlotRatePerSec = 1f / PlotCycleSec;
    public const float PlotPhase1End = 0.48f;
    public const float PlotPhase2End = 0.92f;

    /// <summary>7 类初等函数 + 正弦型 + 正弦 / 余弦 / 正切是否支持统一演示（描点作图 / 五点作图法）。</summary>
    public static bool Supports(StrokeKind kind)
        => kind is StrokeKind.Reciprocal or StrokeKind.Exponential or StrokeKind.Logarithmic
                or StrokeKind.PowerFunc or StrokeKind.Linear or StrokeKind.Quadratic
                or StrokeKind.CubicFunc or StrokeKind.CheckFunc or StrokeKind.Sine or StrokeKind.Cosine
                or StrokeKind.Tangent or StrokeKind.Wave;

    public static bool Supports(Stroke s) => s != null && Supports(s.Kind);

    /// <summary>这条对象是否由 ElemFuncDemo 接管演示（含正弦 / 余弦 / 正切）。</summary>
    public static bool Handles(Stroke s) => Supports(s);

    /// <summary>进入演示（纯运行态：不碰持久开关、不进撤销）。</summary>
    public static void Enter(Stroke s)
    {
        if (!Supports(s)) return;
        s.ConicDemoOn = true;
        s.ConicDemoPlaying = true;
        s.ConicDemoBranch = 0;
        s.ConicDemoTracing = false;
        s.ConicDemoTraceLo = s.ConicDemoTraceHi = s.ConicDemoTraceCur = 0f;
        s.ConicDemoParam = 0f;
        s.ConicDemoLastMs = 0;
        s.InvalidateMetrics();
    }

    /// <summary>退出演示：恢复持久开关（强制项只在显示层，不改字段）。</summary>
    public static void Exit(Stroke s)
    {
        if (s == null) return;
        s.ConicDemoOn = false;
        s.ConicDemoPlaying = false;
        s.ConicDemoLastMs = 0;
        s.ConicDemoTracing = false;
        s.ConicDemoTraceLo = s.ConicDemoTraceHi = s.ConicDemoTraceCur = 0f;
        s.InvalidateMetrics();
    }

    public static bool Toggle(Stroke s)
    {
        if (!Supports(s)) return false;
        if (s.ConicDemoOn) Exit(s); else Enter(s);
        return s.ConicDemoOn;
    }

    /// <summary>推进演示参数（dt 秒）：全部统一按 [0,1) 描点/五点作图周期（约 5.5 秒一轮）。</summary>
    public static void Advance(Stroke s, float dtSec)
    {
        if (!Supports(s) || !s.ConicDemoOn || !s.ConicDemoPlaying || dtSec <= 0f) return;
        s.ConicDemoParam = Wrap01(s.ConicDemoParam + dtSec * PlotRatePerSec);
    }

    /// <summary>归一到一个周期 [0,1)（负数/NaN 安全）。</summary>
    public static float Wrap01(float v)
    {
        if (!float.IsFinite(v)) return 0f;
        float p = v % 1f;
        if (p < 0f) p += 1f;
        return p;
    }

    /// <summary>描点 / 五点作图动画进度 p = Wrap01(ConicDemoParam)。</summary>
    public static float PlotProgress(Stroke s)
        => s == null ? 0f : Wrap01(s.ConicDemoParam);

    private static float Phase01(Stroke s) => ConicDemo.UnitPhase(s.ConicDemoParam);

    private static Vector2 ReciprocalPoint(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float k = ElemFuncGeometry.EffectiveParam(s);
        float absK = MathF.Abs(k);
        float sign = k >= 0f ? 1f : -1f;
        float uAbsMax = sign > 0f ? maxU : -minU;
        float vLimit = maxV;
        float uMin = absK / MathF.Max(vLimit, 1e-4f);
        if (!(uAbsMax > 1e-4f) || uMin >= uAbsMax) return o;
        float t = Phase01(s);
        float ratio = uAbsMax / MathF.Max(uMin, 1e-4f);
        float w = ratio > 1.001f
            ? uMin * MathF.Pow(ratio, t)
            : uMin + (uAbsMax - uMin) * t;
        float v = absK / MathF.Max(w, 1e-4f);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, sign * w, v);
    }

    private static Vector2 ExponentialPoint(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        if (MathF.Abs(a - 1f) < 1e-4f
            || !ElemFuncGeometry.ExpRange(a, minU, maxU, maxV, out float u0, out float u1))
            return o;
        float u = u0 + (u1 - u0) * Phase01(s);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, MathF.Pow(a, u));
    }

    private static Vector2 LogarithmicPoint(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        if (MathF.Abs(a - 1f) < 1e-4f
            || !ElemFuncGeometry.LogRange(a, maxU, minV, maxV, out float v0, out float v1))
            return o;
        float v = v0 + (v1 - v0) * Phase01(s);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, MathF.Pow(a, v), v);
    }

    private static Vector2 CubicPoint(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        float h = ElemFuncGeometry.EffectiveParamB(s);
        float k = ElemFuncGeometry.EffectiveParamC(s);
        float p = ElemFuncGeometry.EffectiveParamD(s);
        float u = Math.Clamp(h - 1.2f + 2.4f * Phase01(s), minU, maxU);
        float v = ElemFuncCubic.ValueAt(a, h, k, p, u);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
    }

    private static Vector2 QuadraticPoint(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, bool mirrored)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        float h = ElemFuncGeometry.EffectiveParamB(s);
        float k = ElemFuncGeometry.EffectiveParamC(s);
        float d = ElemFuncBatch2.QuadraticDemoD(a, h, k, minU, maxU, minV, maxV, Phase01(s));
        float dx = mirrored ? -d : d;
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV,
            h + dx, a * dx * dx + k);
    }

    /// <summary>演示动点 P（局部坐标）：反比例 / 指数 / 对数 / 二次 / 对勾按各自曲线往返。</summary>
    public static Vector2 PointLocal(Stroke s)
    {
        if (!Supports(s) || s.Points.Count < 2) return Vector2.Zero;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        return s.Kind switch
        {
            StrokeKind.Reciprocal =>
                ReciprocalPoint(s, o, unit, minU, maxU, minV, maxV),
            StrokeKind.Exponential =>
                ExponentialPoint(s, o, unit, minU, maxU, minV, maxV),
            StrokeKind.Logarithmic =>
                LogarithmicPoint(s, o, unit, minU, maxU, minV, maxV),
            StrokeKind.Quadratic =>
                QuadraticPoint(s, o, unit, minU, maxU, minV, maxV, mirrored: false),
            StrokeKind.CubicFunc =>
                CubicPoint(s, o, unit, minU, maxU, minV, maxV),
            StrokeKind.CheckFunc =>
                ElemFuncBatch2.CheckDemoPoint(s, o, unit, minU, maxU, minV, maxV, Phase01(s)),
            _ => o,
        };
    }

    /// <summary>二次函数演示对称点 P′（关于 x = h 对称）；其它类型回落 InversePointLocal。</summary>
    public static Vector2 SymmetricPointLocal(Stroke s)
    {
        if (!Supports(s) || s.Points.Count < 2) return Vector2.Zero;
        if (s.Kind != StrokeKind.Quadratic) return InversePointLocal(s);
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        return QuadraticPoint(s, o, unit, minU, maxU, minV, maxV, mirrored: true);
    }

    /// <summary>对称点 P′（局部坐标）：指数/对数关于 y = x 镜像；反比例演示不使用。</summary>
    public static Vector2 InversePointLocal(Stroke s)
    {
        if (!Supports(s) || s.Points.Count < 2) return Vector2.Zero;
        var o = ElemFuncGeometry.OriginLocal(s);
        var p = PointLocal(s);
        return new Vector2(o.X - (p.Y - o.Y), o.Y - (p.X - o.X));
    }

    /// <summary>把演示拖点 P 的局部坐标折回 ConicDemoParam（反比例：0..1 的可见段比例位置）。</summary>
    public static float ParamFromLocal(Stroke s, Vector2 local)
    {
        if (s == null || s.Kind != StrokeKind.Reciprocal || s.Points.Count < 2) return 0f;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float u = (local.X - o.X) / MathF.Max(unit, 1e-4f);
        float k = ElemFuncGeometry.EffectiveParam(s);
        float absK = MathF.Abs(k);
        float sign = k >= 0f ? 1f : -1f;
        float uAbsMax = sign > 0f ? maxU : -minU;
        float uMin = absK / MathF.Max(maxV, 1e-4f);
        if (!(uAbsMax > uMin) || uAbsMax <= 1e-4f) return 0f;
        float x = Math.Clamp(MathF.Abs(u), uMin, uAbsMax);
        float ratio = uAbsMax / MathF.Max(uMin, 1e-4f);
        float t = ratio > 1.001f
            ? MathF.Log(x / MathF.Max(uMin, 1e-4f)) / MathF.Log(ratio)
            : (x - uMin) / (uAbsMax - uMin);
        if (!float.IsFinite(t)) return 0f;
        return Math.Clamp(t, 0f, 1f);
    }

    // ---- 统一描点 / 五点作图演示（样本、进度、连线、读数）见 ElemFuncDemo.Plot.cs ----
    public static RectF BoundsCanvas(Stroke s, float dpi)
    {
        var r = RectF.Empty;
        if (s == null) return r;
        var body = ConicAuxGeometry.BodyBoxLocal(s);
        var aux = s.AuxLocalBounds();
        void AddCorners(RectF box)
        {
            if (box.IsEmpty) return;
            foreach (var p in new[]
            {
                new Vector2(box.MinX, box.MinY), new Vector2(box.MaxX, box.MinY),
                new Vector2(box.MaxX, box.MaxY), new Vector2(box.MinX, box.MaxY),
            })
            {
                var q = Vector2.Transform(p, s.Transform);
                r.Add(q.X, q.Y);
            }
        }
        AddCorners(body);
        AddCorners(aux);
        if (r.IsEmpty && s.Points.Count > 0)
        {
            var o = Vector2.Transform(ElemFuncGeometry.OriginLocal(s), s.Transform);
            r.Add(o.X, o.Y);
        }
        // 描点坐标胶囊 / 相位标签可伸出局部框较多（长坐标文案宽约 160*dpi），
        // 外扩 160*dpi 覆盖标签，保证进出演示 / 拖顶点 / 整体变换无残影。
        return r.Inflate(160f * dpi);
    }
}
