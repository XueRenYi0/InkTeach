// [职责] 统一「描点作图 / 五点作图法」演示的纯数学：样本点表、三阶段进度、多支/多周期平滑连线与读数文案。
// [测试] --unittest ElemFunc / --elemfunctest
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal static partial class ElemFuncDemo
{
    private static string FormatCoord(float v)
    {
        if (MathF.Abs(v) < 5e-4f) return "0";
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static string FormatPlotLabel(float u, float v)
        => "(" + FormatCoord(u) + ", " + FormatCoord(v) + ")";

    private static bool InBox(float u, float v, float minU, float maxU, float minV, float maxV)
        => u >= minU - 1e-4f && u <= maxU + 1e-4f
           && v >= minV - 1e-4f && v <= maxV + 1e-4f;

    private static void AddPlotSample(List<PlotSample> list, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV,
        float u, float v, bool isKey)
    {
        if (!float.IsFinite(u) || !float.IsFinite(v)) return;
        if (!InBox(u, v, minU, maxU, minV, maxV)) return;
        var local = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
        list.Add(new PlotSample(u, v, local, isKey, FormatPlotLabel(u, v)));
    }

    /// <summary>演示第二行读数栏文案（统一描点作图 / 五点作图法口径）。</summary>
    public static string Readout(Stroke s)
    {
        if (s == null) return "";
        switch (s.Kind)
        {
            case StrokeKind.Reciprocal:
                return "描点作图：双曲线两支";
            case StrokeKind.Exponential:
                return "描点作图：过定点 (0, 1)";
            case StrokeKind.Logarithmic:
                return "描点作图：过定点 (1, 0)";
            case StrokeKind.PowerFunc:
                return "描点作图：过定点 (1, 1)";
            case StrokeKind.Linear:
                return "描点作图：过定点 (0, " + FormatCoord(ElemFuncGeometry.EffectiveParamB(s)) + ")";
            case StrokeKind.Quadratic:
                return "描点作图：顶点 (" + FormatCoord(ElemFuncGeometry.EffectiveParamB(s))
                    + ", " + FormatCoord(ElemFuncGeometry.EffectiveParamC(s)) + ")";
            case StrokeKind.CubicFunc:
                return "描点作图：拐点 (" + FormatCoord(ElemFuncGeometry.EffectiveParamB(s))
                    + ", " + FormatCoord(ElemFuncGeometry.EffectiveParamC(s)) + ")";
            case StrokeKind.CheckFunc:
            {
                float a = ElemFuncGeometry.EffectiveParam(s);
                float b = ElemFuncGeometry.EffectiveParamB(s);
                ElemFuncBatch2.CheckVertex(a, b, out float x0, out float y0);
                return "描点作图：拐点 (" + FormatCoord(x0) + ", " + FormatCoord(y0) + ")";
            }
            case StrokeKind.Sine:
            case StrokeKind.Cosine:
            case StrokeKind.Wave:
                return "五点作图法";
            case StrokeKind.Tangent:
                return "描点作图：过定点 (0, 0)";
            default:
                return "";
        }
    }

    private static float PowerValue(float alpha, float x)
    {
        if (MathF.Abs(alpha) < 0.02f) return 1f;
        if (x > 0f) return MathF.Pow(x, alpha);
        if (MathF.Abs(x) < 1e-6f) return alpha > 0f ? 0f : float.NaN;
        int rounded = (int)MathF.Round(alpha);
        if (MathF.Abs(alpha - rounded) < 0.02f)
        {
            float mag = MathF.Pow(-x, alpha);
            return rounded % 2 == 0 ? mag : -mag;
        }
        if (MathF.Abs(alpha - 1f / 3f) < 0.02f) return -MathF.Pow(-x, alpha);
        return float.NaN;
    }

    private static void AddExpLogSamples(List<PlotSample> list, Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        if (!(a > 0f) || MathF.Abs(a - 1f) < 1e-4f) return;
        for (int k = -2; k <= 2; k++)
        {
            float u = s.Kind == StrokeKind.Exponential ? k : MathF.Pow(a, k);
            float v = s.Kind == StrokeKind.Exponential ? MathF.Pow(a, k) : k;
            AddPlotSample(list, o, unit, minU, maxU, minV, maxV, u, v, k == 0);
        }
    }

    private static void AddReciprocalSamples(List<PlotSample> list, Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float k = ElemFuncGeometry.EffectiveParam(s);
        float root = MathF.Sqrt(MathF.Max(1e-6f, MathF.Abs(k)));
        float[] mags = { 0.5f, 1f, 2f };
        for (int side = 0; side < 2; side++)
        {
            float sign = side == 0 ? 1f : -1f;
            for (int i = 0; i < mags.Length; i++)
            {
                float u = sign * mags[i] * root;
                if (MathF.Abs(u) < 1e-5f) continue;
                AddPlotSample(list, o, unit, minU, maxU, minV, maxV, u, k / u, false);
            }
        }
    }

    private static void AddPowerSamples(List<PlotSample> list, Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float alpha = ElemFuncGeometry.EffectiveParam(s);
        if (MathF.Abs(alpha - 0.5f) < 0.02f)
        {
            float[] xs = { 0f, 0.25f, 1f, 2f, 4f };
            for (int i = 0; i < xs.Length; i++)
            {
                float v = PowerValue(alpha, xs[i]);
                AddPlotSample(list, o, unit, minU, maxU, minV, maxV,
                    xs[i], v, MathF.Abs(xs[i] - 1f) < 1e-4f);
            }
            return;
        }
        if (alpha < 0f)
        {
            float[] pos = { 0.5f, 1f, 2f };
            float[] neg = { 1f, 2f };
            for (int i = 0; i < pos.Length; i++)
            {
                float x = pos[i];
                AddPlotSample(list, o, unit, minU, maxU, minV, maxV,
                    x, PowerValue(alpha, x), MathF.Abs(x - 1f) < 1e-4f);
            }
            for (int i = 0; i < neg.Length; i++)
            {
                float x = -neg[i];
                AddPlotSample(list, o, unit, minU, maxU, minV, maxV,
                    x, PowerValue(alpha, x), false);
            }
            return;
        }
        float[] baseXs = { -2f, -1f, 0f, 1f, 2f };
        for (int i = 0; i < baseXs.Length; i++)
        {
            float x = baseXs[i];
            AddPlotSample(list, o, unit, minU, maxU, minV, maxV,
                x, PowerValue(alpha, x), MathF.Abs(x - 1f) < 1e-4f);
        }
    }

    private static void AddLinearSamples(List<PlotSample> list, Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float k = ElemFuncGeometry.EffectiveParam(s);
        float b = ElemFuncGeometry.EffectiveParamB(s);
        for (int x = -2; x <= 2; x++)
            AddPlotSample(list, o, unit, minU, maxU, minV, maxV, x, k * x + b, x == 0);
    }

    private static void AddQuadraticSamples(List<PlotSample> list, Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        float h = ElemFuncGeometry.EffectiveParamB(s);
        float k = ElemFuncGeometry.EffectiveParamC(s);
        for (int d = -2; d <= 2; d++)
            AddPlotSample(list, o, unit, minU, maxU, minV, maxV,
                h + d, a * d * d + k, d == 0);
    }

    private static void AddCubicSamples(List<PlotSample> list, Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        float h = ElemFuncGeometry.EffectiveParamB(s);
        float k = ElemFuncGeometry.EffectiveParamC(s);
        float p = ElemFuncGeometry.EffectiveParamD(s);
        var ds = new List<float> { 0f, -2f, -1f, 1f, 2f };
        if (ElemFuncCubic.TryExtremaX(a, h, p, out float xl, out float xr))
        {
            float de = ((xr - xl) * 0.5f);
            if (de > 1e-4f)
            {
                if (!ds.Exists(x => MathF.Abs(x + de) < 1e-4f)) ds.Add(-de);
                if (!ds.Exists(x => MathF.Abs(x - de) < 1e-4f)) ds.Add(de);
            }
        }
        ds.Sort();
        for (int i = 0; i < ds.Count; i++)
        {
            float d = ds[i];
            float x = h + d;
            float y = ElemFuncCubic.ValueAt(a, h, k, p, x);
            bool isKey = MathF.Abs(d) < 1e-4f
                         || (ElemFuncCubic.HasExtrema(a, p) && MathF.Abs(ElemFuncCubic.SlopeAt(a, h, p, x)) < 0.05f);
            AddPlotSample(list, o, unit, minU, maxU, minV, maxV, x, y, isKey);
        }
    }

    private static void AddCheckSamples(List<PlotSample> list, Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        float a = ElemFuncGeometry.EffectiveParam(s);
        float b = ElemFuncGeometry.EffectiveParamB(s);
        ElemFuncBatch2.CheckVertex(a, b, out float x0, out float y0);
        if (!(x0 > 1e-4f) || !(y0 > 1e-4f)) return;
        float[] mags = { 0.5f, 1f, 2f };
        for (int side = 0; side < 2; side++)
        {
            float sign = side == 0 ? 1f : -1f;
            for (int i = 0; i < mags.Length; i++)
            {
                float x = sign * mags[i] * x0;
                float y = a * x + b / x;
                AddPlotSample(list, o, unit, minU, maxU, minV, maxV,
                    x, y, side == 0 && i == 1);
            }
        }
    }

    /// <summary>
    /// 统一描点样本：一次取 x∈{-2..2}；二次取 h±{-2,-1,0,1,2}；反比例取两支 ±√k, ±2√k, ±0.5√k；
    /// 幂函数按 α 定义域取 5 个典型点；对勾取两支 ±x₀ 附近典型点；指数/对数保持原样本；
    /// 正弦/余弦取第一个周期的 5 个相位点。只保留落在当前局部框内的点。
    /// </summary>
    public static List<PlotSample> PlotSamplePoints(Stroke s)
    {
        var list = new List<PlotSample>();
        if (s == null || s.Points.Count < 2 || !Supports(s.Kind)) return list;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (s.Kind is StrokeKind.Sine or StrokeKind.Cosine)
        {
            var pts = ElemFuncTrig.DemoSamples(s);
            for (int i = 0; i < pts.Count; i++)
            {
                var fp = pts[i];
                list.Add(new PlotSample(fp.U, fp.V, fp.Local, true, fp.Label));
            }
            return list;
        }
        if (s.Kind == StrokeKind.Wave)
        {
            var pts = ElemFuncWave.FivePointsLocal(s);
            for (int i = 0; i < pts.Count; i++)
            {
                var fp = pts[i];
                list.Add(new PlotSample(fp.U, fp.V, fp.Local, true, fp.Label));
            }
            return list;
        }
        if (s.Kind == StrokeKind.Tangent) return TangentDemoSamples(s, o, unit, minU, maxU, minV, maxV);
        switch (s.Kind)
        {
            case StrokeKind.Exponential:
            case StrokeKind.Logarithmic:
                AddExpLogSamples(list, s, o, unit, minU, maxU, minV, maxV);
                break;
            case StrokeKind.Reciprocal:
                AddReciprocalSamples(list, s, o, unit, minU, maxU, minV, maxV);
                break;
            case StrokeKind.PowerFunc:
                AddPowerSamples(list, s, o, unit, minU, maxU, minV, maxV);
                break;
            case StrokeKind.Linear:
                AddLinearSamples(list, s, o, unit, minU, maxU, minV, maxV);
                break;
            case StrokeKind.Quadratic:
                AddQuadraticSamples(list, s, o, unit, minU, maxU, minV, maxV);
                break;
            case StrokeKind.CubicFunc:
                AddCubicSamples(list, s, o, unit, minU, maxU, minV, maxV);
                break;
            case StrokeKind.CheckFunc:
                AddCheckSamples(list, s, o, unit, minU, maxU, minV, maxV);
                break;
        }
        return list;
    }

    private static readonly float[] TangentDemoPhases =
        { -MathF.PI / 3f, -MathF.PI / 4f, 0f, MathF.PI / 4f, MathF.PI / 3f };

    private static List<PlotSample> TangentDemoSamples(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        var list = new List<PlotSample>(5);
        float a = ElemFuncGeometry.EffectiveParam(s);
        float omega = ElemFuncGeometry.EffectiveParamB(s);
        for (int i = 0; i < TangentDemoPhases.Length; i++)
        {
            float phase = TangentDemoPhases[i];
            float u = phase / omega;
            float v = a * MathF.Tan(phase);
            AddPlotSample(list, o, unit, minU, maxU, minV, maxV, u, v,
                MathF.Abs(phase) < 1e-5f);
        }
        return list;
    }

    /// <summary>Phase1 已点亮样本数：clamp(1 + floor(p / 0.48 * n), 1, n)；进入 Phase2 后全部显示。</summary>
    public static int VisiblePlotSampleCount(int sampleCount, float p)
    {
        if (sampleCount <= 0) return 0;
        p = Math.Clamp(p, 0f, 1f);
        if (p >= PlotPhase1End) return sampleCount;
        int count = 1 + (int)MathF.Floor(p / PlotPhase1End * sampleCount);
        return Math.Clamp(count, 1, sampleCount);
    }

    /// <summary>动画阶段：1=逐点描点，2=平滑连线，3=成图停顿。</summary>
    public static int PlotPhase(float p)
    {
        p = Math.Clamp(p, 0f, 1f);
        if (p < PlotPhase1End) return 1;
        if (p < PlotPhase2End) return 2;
        return 3;
    }

    /// <summary>Phase2 连线比例 (p-0.48)/0.44，夹在 [0,1]；Phase1 为 0，Phase3 为 1。</summary>
    public static float PlotTraceRatio(float p)
    {
        p = Math.Clamp(p, 0f, 1f);
        if (p < PlotPhase1End) return 0f;
        return Math.Clamp((p - PlotPhase1End) / (PlotPhase2End - PlotPhase1End), 0f, 1f);
    }

    private static List<List<Vector2>> PlotTraceSource(Stroke s)
    {
        var sources = new List<List<Vector2>>();
        var main = ElemFuncGeometry.MainPolylines(s);
        for (int i = 0; i < main.Count; i++)
            if (main[i] != null && main[i].Count >= 2) sources.Add(main[i]);
        return sources;
    }

    private static List<Vector2> SlicePolyline(List<Vector2> curve, float target)
    {
        var result = new List<Vector2>();
        if (curve.Count == 0) return result;
        if (target <= 0f) { result.Add(curve[0]); return result; }
        result.Add(curve[0]);
        float acc = 0f;
        for (int i = 1; i < curve.Count; i++)
        {
            float seg = Vector2.Distance(curve[i - 1], curve[i]);
            if (acc + seg >= target)
            {
                float t = seg > 1e-6f ? Math.Clamp((target - acc) / seg, 0f, 1f) : 0f;
                var end = Vector2.Lerp(curve[i - 1], curve[i], t);
                if (Vector2.Distance(result[result.Count - 1], end) > 1e-5f) result.Add(end);
                break;
            }
            acc += seg;
            result.Add(curve[i]);
        }
        return result;
    }

    /// <summary>
    /// Phase2/3 平滑连线（按支返回，多支不跨支相连）：各支按主曲线顺序累计弧长，
    /// 截取前 traceRatio 比例；Phase1 返回空表；Phase3 返回全部整支。
    /// 正弦/余弦沿全部已选周期（1..3 周期）从首个周期左端向右推进。
    /// </summary>
    public static List<List<Vector2>> PlotTracePolylines(Stroke s, float p)
    {
        var result = new List<List<Vector2>>();
        if (s == null || s.Points.Count < 2 || !Supports(s.Kind)) return result;
        float progress = Math.Clamp(p, 0f, 1f);
        if (progress < PlotPhase1End) return result;
        var sources = PlotTraceSource(s);
        if (sources.Count == 0) return result;
        float ratio = PlotTraceRatio(progress);
        if (ratio >= 1f)
        {
            for (int i = 0; i < sources.Count; i++) result.Add(new List<Vector2>(sources[i]));
            return result;
        }
        if (ratio <= 0f)
        {
            result.Add(new List<Vector2> { sources[0][0] });
            return result;
        }
        float total = 0f;
        var lens = new float[sources.Count];
        for (int i = 0; i < sources.Count; i++)
        {
            for (int k = 1; k < sources[i].Count; k++)
                lens[i] += Vector2.Distance(sources[i][k - 1], sources[i][k]);
            total += lens[i];
        }
        if (!(total > 1e-4f))
        {
            result.Add(new List<Vector2> { sources[0][0] });
            return result;
        }
        float target = total * ratio;
        float acc = 0f;
        for (int i = 0; i < sources.Count; i++)
        {
            float len = lens[i];
            if (!(len > 1e-6f)) continue;
            if (target >= acc + len - 1e-5f)
            {
                result.Add(new List<Vector2>(sources[i]));
                acc += len;
                if (target <= acc + 1e-5f) break;
                continue;
            }
            var slice = SlicePolyline(sources[i], MathF.Max(0f, target - acc));
            if (slice.Count > 0) result.Add(slice);
            break;
        }
        return result;
    }

    /// <summary>
    /// Phase2/3 连线的扁平表（单支时与旧 API 完全一致；多支按支顺序拼接，供旧测试/兼容调用）。
    /// 绘制叠加层使用 <see cref="PlotTracePolylines"/> 以保持多支断开。
    /// </summary>
    public static List<Vector2> PlotTraceLocal(Stroke s, float p)
    {
        var result = new List<Vector2>();
        var segs = PlotTracePolylines(s, p);
        for (int i = 0; i < segs.Count; i++) result.AddRange(segs[i]);
        return result;
    }
}
