// [职责] 指数 / 对数「经典四线对比」与幂函数人教版「经典五线对比」纯数学：经典曲线采样、参照线与交点/共点、解析式与标签防重叠排布。
// [测试] --unittest ElemFunc / ElemFuncPanel / --elemfunctest

using System;
using System.Collections.Generic;
using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

internal readonly struct CompareIntersection
{
    public readonly float U, V;
    public readonly Vector2 Local;
    public readonly bool InBox;
    public readonly Color4 Color;

    public CompareIntersection(float u, float v, Vector2 local, bool inBox, Color4 color)
    {
        U = u; V = v; Local = local; InBox = inBox; Color = color;
    }
}

internal static class ElemFuncCompare
{
    /// <summary>指数 / 对数四线对比的曲线条数。</summary>
    public const int CurveCount = 4;
    /// <summary>幂函数五线对比的曲线条数。</summary>
    public const int PowerCurveCount = 5;
    public const float RefValue = 1f;

    /// <summary>4 个经典底数：3、2、1/2、1/3（与教学色一一对应）。</summary>
    public static readonly float[] Bases = { 3f, 2f, 0.5f, 1f / 3f };

    /// <summary>4 种教学色：深红 / 主蓝 / 翠绿 / 雅紫。</summary>
    public static readonly Color4[] Colors =
    {
        new Color4(0.85f, 0.19f, 0.15f, 1f),
        new Color4(0.10f, 0.45f, 0.91f, 1f),
        new Color4(0.09f, 0.50f, 0.22f, 1f),
        new Color4(0.48f, 0.12f, 0.64f, 1f),
    };

    /// <summary>5 个经典幂指数：x, x², x³, x^(1/2), x⁻¹（与人教版五线对比顺序/配色一一对应）。</summary>
    public static readonly float[] PowerAlphas = { 1f, 2f, 3f, 0.5f, -1f };

    /// <summary>5 种清爽教学色：深灰蓝 / 主蓝 / 深红 / 翠绿 / 雅紫。</summary>
    public static readonly Color4[] PowerColors =
    {
        new Color4(0.27f, 0.35f, 0.39f, 1f),
        new Color4(0.10f, 0.45f, 0.91f, 1f),
        new Color4(0.85f, 0.19f, 0.15f, 1f),
        new Color4(0.09f, 0.50f, 0.22f, 1f),
        new Color4(0.48f, 0.12f, 0.64f, 1f),
    };

    private static readonly string[] ExpFormulas =
        { "y = 3^x", "y = 2^x", "y = (1/2)^x", "y = (1/3)^x" };

    private static readonly string[] LogFormulas =
        { "y = log₃x", "y = log₂x", "y = log_(1/2)x", "y = log_(1/3)x" };

    private static readonly string[] PowerFormulas =
        { "y = x", "y = x²", "y = x³", "y = x^(1/2)", "y = x⁻¹" };

    public static bool IsCompareKind(StrokeKind kind)
        => kind is StrokeKind.Exponential or StrokeKind.Logarithmic or StrokeKind.PowerFunc;

    public static bool IsPowerCompare(StrokeKind kind) => kind == StrokeKind.PowerFunc;

    public static int CurveCountOf(StrokeKind kind)
        => kind == StrokeKind.PowerFunc ? PowerCurveCount : CurveCount;

    public static Color4 ColorOf(StrokeKind kind, int index)
    {
        if (index < 0 || index >= CurveCountOf(kind)) return default;
        return kind == StrokeKind.PowerFunc ? PowerColors[index] : Colors[index];
    }

    public static float ParameterOf(StrokeKind kind, int index)
    {
        if (index < 0 || index >= CurveCountOf(kind)) return float.NaN;
        return kind == StrokeKind.PowerFunc ? PowerAlphas[index] : Bases[index];
    }

    public static string Formula(StrokeKind kind, int index)
    {
        if (index < 0 || index >= CurveCountOf(kind)) return "";
        if (kind == StrokeKind.PowerFunc) return PowerFormulas[index];
        return kind == StrokeKind.Logarithmic ? LogFormulas[index] : ExpFormulas[index];
    }

    public static string ReferenceLabel(StrokeKind kind)
        => kind == StrokeKind.Logarithmic ? "y = 1" : "x = 1";

    /// <summary>单条经典曲线（第 <paramref name="index"/> 条），严格裁剪在当前四向局部框内。</summary>
    public static List<Vector2> SampleCurve(Stroke s, int index)
    {
        if (s == null || s.Points.Count < 2 || !IsCompareKind(s.Kind)
            || index < 0 || index >= CurveCountOf(s.Kind))
            return new List<Vector2>();
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        var branches = ElemFuncGeometry.SampleWindow(s.Kind, o, unit, minU, maxU, minV, maxV,
            ParameterOf(s.Kind, index));
        return branches.Count > 0 ? branches[0] : new List<Vector2>();
    }

    /// <summary>全部对比曲线（四线 4 条 / 五线 5 条）；继承当前四向窗口与局部框范围。</summary>
    public static List<List<Vector2>> CurvePolylines(Stroke s)
    {
        int count = s != null && IsCompareKind(s.Kind) ? CurveCountOf(s.Kind) : 0;
        var all = new List<List<Vector2>>(count);
        for (int i = 0; i < count; i++) all.Add(SampleCurve(s, i));
        return all;
    }

    /// <summary>参照线（局部坐标）：指数 = 竖直线 x=1 贯穿框上下；对数 = 水平线 y=1 贯穿框左右；幂函数无参照线。</summary>
    public static bool TryReferenceLineLocal(Stroke s, out Vector2 a, out Vector2 b)
    {
        a = b = default;
        if (s == null || s.Points.Count < 2
            || s.Kind is not (StrokeKind.Exponential or StrokeKind.Logarithmic))
            return false;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (s.Kind == StrokeKind.Exponential)
        {
            if (RefValue < minU - 1e-4f || RefValue > maxU + 1e-4f) return false;
            a = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, RefValue, minV);
            b = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, RefValue, maxV);
        }
        else
        {
            if (RefValue < minV - 1e-4f || RefValue > maxV + 1e-4f) return false;
            a = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, minU, RefValue);
            b = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, maxU, RefValue);
        }
        return true;
    }

    /// <summary>
    /// 四线交点：指数 (1,3)/(1,2)/(1,0.5)/(1,1/3)，对数 (3,1)/(2,1)/(0.5,1)/(1/3,1)。
    /// 五线共点：幂函数返回单个共过第一象限定点 (1, 1)；<see cref="CompareIntersection.InBox"/> 标记是否在框内。
    /// </summary>
    public static List<CompareIntersection> Intersections(Stroke s)
    {
        var list = new List<CompareIntersection>();
        if (s == null || s.Points.Count < 2 || !IsCompareKind(s.Kind)) return list;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (s.Kind == StrokeKind.PowerFunc)
        {
            bool inBox = RefValue >= minU - 1e-4f && RefValue <= maxU + 1e-4f
                      && RefValue >= minV - 1e-4f && RefValue <= maxV + 1e-4f;
            var local = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, RefValue, RefValue);
            list.Add(new CompareIntersection(RefValue, RefValue, local, inBox, PowerColors[1]));
            return list;
        }
        for (int i = 0; i < CurveCount; i++)
        {
            float u = s.Kind == StrokeKind.Exponential ? RefValue : Bases[i];
            float v = s.Kind == StrokeKind.Exponential ? Bases[i] : RefValue;
            bool inBox = u >= minU - 1e-4f && u <= maxU + 1e-4f
                      && v >= minV - 1e-4f && v <= maxV + 1e-4f;
            var local = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
            list.Add(new CompareIntersection(u, v, local, inBox, Colors[i]));
        }
        return list;
    }

    /// <summary>对一组纵向坐标做最小间距修正（按原 y 顺序向下顺推，保证标签不叠字）。</summary>
    public static void SpaceLabels(float[] ys, float minGap)
    {
        if (ys == null || ys.Length <= 1) return;
        var order = new int[ys.Length];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        Array.Sort(order, (x, y) => ys[x].CompareTo(ys[y]));
        for (int k = 1; k < order.Length; k++)
        {
            int prev = order[k - 1], cur = order[k];
            float min = ys[prev] + minGap;
            if (ys[cur] < min) ys[cur] = min;
        }
    }
}
