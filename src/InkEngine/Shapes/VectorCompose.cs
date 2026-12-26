// [职责] 平面向量法则纯几何与生成：共起点（平行四边形合成 / 差向量 a-b / 投影向量）与首尾相连（三角形法则合成 AC = AB + BC）的识别、求解与原生对象生成（批量 AddStrokes 一步撤销）。
// [测试] --unittest FocalChord / --shapetest / --seltest / --selmenutest

using System;
using System.Collections.Generic;
using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>两条共起点箭头的向量几何（全部画布坐标）。</summary>
internal struct VectorPairGeometry
{
    public bool Valid;
    /// <summary>共起点 O（两起点中点；完全重合时即同一点）。</summary>
    public Vector2 O;
    /// <summary>第一条箭头终点 A（向量 a = OA）。</summary>
    public Vector2 A;
    /// <summary>第二条箭头终点 B（向量 b = OB）。</summary>
    public Vector2 B;
    /// <summary>平行四边形第四顶点 C = A + B − O（合成向量 OC = a + b）。</summary>
    public Vector2 C;
    /// <summary>a 在 b 方向上的投影垂足 H = O + proj_b(a)。</summary>
    public Vector2 H;
    /// <summary>向量 a = A − O。</summary>
    public Vector2 VecA;
    /// <summary>向量 b = B − O。</summary>
    public Vector2 VecB;
    /// <summary>投影向量 OH。</summary>
    public Vector2 Proj;
}

/// <summary>向量选中条上的动作（共起点：平行四边形合成 / 差向量 / 投影；首尾相连：三角形合成）。</summary>
internal enum VectorComposeAction
{
    ParallelogramSum,
    Projection,
    Difference,
    TriangleSum,
}

internal static class VectorCompose
{
    /// <summary>两条箭头视为“共起点”或“首尾相连”的最大端点距离（逻辑像素）。</summary>
    public const float SharedOriginToleranceLogical = 18f;

    public static bool IsArrow(Stroke s)
        => s != null && s.Kind == StrokeKind.Arrow && s.Points.Count >= 2;

    public static Vector2 StartCanvas(Stroke s)
    {
        var p = s.Points[0];
        return Vector2.Transform(new Vector2(p.X, p.Y), s.Transform);
    }

    public static Vector2 EndCanvas(Stroke s)
    {
        var p = s.Points[^1];
        return Vector2.Transform(new Vector2(p.X, p.Y), s.Transform);
    }

    /// <summary>选中的是否恰好两条共起点箭头（起点距离 ≤ 18 逻辑像素）。</summary>
    public static bool TryGetSharedOriginPair(IReadOnlyList<Stroke> sel, float dpiScale,
                                              out Stroke first, out Stroke second)
    {
        first = null; second = null;
        if (sel == null || sel.Count != 2) return false;
        var a = sel[0]; var b = sel[1];
        if (!IsArrow(a) || !IsArrow(b)) return false;
        float tol = SharedOriginToleranceLogical * MathF.Max(1e-3f, dpiScale);
        if (Vector2.Distance(StartCanvas(a), StartCanvas(b)) > tol) return false;
        first = a; second = b;
        return true;
    }

    /// <summary>
    /// 选中的是否恰好两条**首尾相连**箭头（不共起点，一条终点接另一条起点，距离 ≤ 18 逻辑像素）。
    /// 自动判定谁是首向量 AB、谁是尾向量 BC，不受框选 / 点选顺序影响。
    /// 共起点的一对（平行四边形 / 投影）优先走 <see cref="TryGetSharedOriginPair"/>，这里返回 false。
    /// </summary>
    public static bool TryGetHeadToTailPair(IReadOnlyList<Stroke> sel, float dpiScale,
                                            out Stroke first, out Stroke second)
    {
        first = null; second = null;
        if (sel == null || sel.Count != 2) return false;
        var a = sel[0]; var b = sel[1];
        if (!IsArrow(a) || !IsArrow(b)) return false;
        float tol = SharedOriginToleranceLogical * MathF.Max(1e-3f, dpiScale);
        // 共起点不进三角形法则（避免同一起点被误判成首尾相连）。
        if (Vector2.Distance(StartCanvas(a), StartCanvas(b)) <= tol) return false;
        var aStart = StartCanvas(a); var aEnd = EndCanvas(a);
        var bStart = StartCanvas(b); var bEnd = EndCanvas(b);
        if (Vector2.Distance(aEnd, bStart) <= tol)
        {
            first = a; second = b;       // AB → BC
            return true;
        }
        if (Vector2.Distance(bEnd, aStart) <= tol)
        {
            first = b; second = a;       // BA 选前 → AB 选后，仍还原成 AB → BC
            return true;
        }
        return false;
    }

    /// <summary>解析两条共起点箭头的合成 / 投影 / 差向量几何。</summary>
    public static bool TrySolvePair(Stroke first, Stroke second, out VectorPairGeometry g)
    {
        g = default;
        if (!IsArrow(first) || !IsArrow(second)) return false;
        var sA = StartCanvas(first); var eA = EndCanvas(first);
        var sB = StartCanvas(second); var eB = EndCanvas(second);
        var o = (sA + sB) * 0.5f;
        var a = eA - o;
        var b = eB - o;
        float b2 = b.LengthSquared();
        if (a.LengthSquared() < 1e-6f || b2 < 1e-6f) return false;
        var proj = b * (Vector2.Dot(a, b) / b2);
        g.Valid = true;
        g.O = o;
        g.A = eA;
        g.B = eB;
        g.C = eA + eB - o;
        g.VecA = a;
        g.VecB = b;
        g.Proj = proj;
        g.H = o + proj;
        return true;
    }

    /// <summary>解析首尾相连箭头 AB、BC 的三顶点 A / B / C（画布坐标），要求三条边均非退化。</summary>
    public static bool TrySolveTrianglePair(Stroke first, Stroke second,
                                            out Vector2 a, out Vector2 b, out Vector2 c)
    {
        a = b = c = default;
        if (!IsArrow(first) || !IsArrow(second)) return false;
        a = StartCanvas(first);
        b = EndCanvas(first);
        c = EndCanvas(second);
        if ((b - a).LengthSquared() < 1e-6f || (c - b).LengthSquared() < 1e-6f
            || (c - a).LengthSquared() < 1e-6f) return false;
        return true;
    }

    private static readonly Color4 VectorAccent = new(0.88f, 0.24f, 0.12f, 0.98f);

    private static Stroke MakeLine(Vector2 p0, Vector2 p1, Color4 col, float width)
    {
        var s = new Stroke
        {
            Tool = Tool.Line, Kind = StrokeKind.Line, Color = col, Width = width,
            Dash = StrokeDash.Dashed, Transform = Matrix3x2.Identity,
        };
        s.SetPoints(new[] { p0, p1 });
        return s;
    }

    private static Stroke MakeArrow(Vector2 p0, Vector2 p1, Color4 col, float width)
    {
        var s = new Stroke
        {
            Tool = Tool.Arrow, Kind = StrokeKind.Arrow, Color = col, Width = width,
            Dash = StrokeDash.Solid, Transform = Matrix3x2.Identity,
        };
        s.SetPoints(new[] { p0, p1 });
        return s;
    }

    private static float HighlightWidth(Stroke first, Stroke second)
    {
        float baseW = MathF.Max(1f, MathF.Max(first.Width, second.Width));
        return MathF.Max(2f, baseW * 1.05f);
    }

    /// <summary>平行四边形法则：辅助边 AC / BC（淡虚线 Line）+ 合成向量 OC（醒目 Arrow）。</summary>
    public static List<Stroke> BuildParallelogramStrokes(Stroke first, Stroke second, out Stroke sumArrow)
        => BuildParallelogramStrokes(first, second, TrySolvePair(first, second, out var g) ? g : default,
                                     out sumArrow);

    private static List<Stroke> BuildParallelogramStrokes(Stroke first, Stroke second,
                                                          in VectorPairGeometry g, out Stroke sumArrow)
    {
        sumArrow = null;
        var list = new List<Stroke>(3);
        if (!g.Valid) return list;
        float baseW = MathF.Max(1f, MathF.Max(first.Width, second.Width));
        float auxW = MathF.Max(1f, baseW * 0.56f);
        float vecW = HighlightWidth(first, second);
        var auxCol = Stroke.Fade(VectorAccent, 0.60f);
        list.Add(MakeLine(g.A, g.C, auxCol, auxW));
        list.Add(MakeLine(g.B, g.C, auxCol, auxW));
        sumArrow = MakeArrow(g.O, g.C, VectorAccent, vecW);
        list.Add(sumArrow);
        return list;
    }

    /// <summary>
    /// 三角形减法法则：共起点 OA、OB 的差向量 BA = a − b，
    /// 一步生成从 B（第二条箭头终点）指向 A（第一条箭头终点）的醒目差向量。
    /// </summary>
    public static List<Stroke> BuildDifferenceStrokes(Stroke first, Stroke second, out Stroke diffArrow)
        => BuildDifferenceStrokes(first, second, TrySolvePair(first, second, out var g) ? g : default,
                                  out diffArrow);

    private static List<Stroke> BuildDifferenceStrokes(Stroke first, Stroke second,
                                                       in VectorPairGeometry g, out Stroke diffArrow)
    {
        diffArrow = null;
        var list = new List<Stroke>(1);
        if (!g.Valid) return list;
        diffArrow = MakeArrow(g.B, g.A, VectorAccent, HighlightWidth(first, second));
        list.Add(diffArrow);
        return list;
    }

    /// <summary>投影向量：A → 垂足 H 的淡虚线垂线（Line）+ 起点 O → H 的投影向量（Arrow）。</summary>
    public static List<Stroke> BuildProjectionStrokes(Stroke first, Stroke second, out Stroke projArrow)
        => BuildProjectionStrokes(first, second, TrySolvePair(first, second, out var g) ? g : default,
                                  out projArrow);

    private static List<Stroke> BuildProjectionStrokes(Stroke first, Stroke second,
                                                       in VectorPairGeometry g, out Stroke projArrow)
    {
        projArrow = null;
        var list = new List<Stroke>(2);
        if (!g.Valid) return list;
        float baseW = MathF.Max(1f, MathF.Max(first.Width, second.Width));
        float auxW = MathF.Max(1f, baseW * 0.56f);
        float vecW = HighlightWidth(first, second);
        var auxCol = Stroke.Fade(VectorAccent, 0.60f);
        list.Add(MakeLine(g.A, g.H, auxCol, auxW));
        projArrow = MakeArrow(g.O, g.H, VectorAccent, vecW);
        list.Add(projArrow);
        return list;
    }

    /// <summary>
    /// 三角形法则加法：首尾相连的 AB、BC 一步生成从首起点 A 指向尾终点 C 的醒目合成向量 AC。
    /// </summary>
    public static List<Stroke> BuildTriangleSumStrokes(Stroke first, Stroke second, out Stroke sumArrow)
    {
        sumArrow = null;
        var list = new List<Stroke>(1);
        if (!TrySolveTrianglePair(first, second, out var a, out _, out var c)) return list;
        sumArrow = MakeArrow(a, c, VectorAccent, HighlightWidth(first, second));
        list.Add(sumArrow);
        return list;
    }

    /// <summary>
    /// 选中操作条动作入口：按 <paramref name="action"/> 检查当前选区（2 条共起点箭头或首尾相连箭头），
    /// 生成整组对象（一次 <see cref="InkDocument.AddStrokes"/> = 一步撤销），并自动选中生成的向量箭头。
    /// </summary>
    public static bool ApplyToDocument(InkDocument doc, float dpiScale, VectorComposeAction action)
    {
        if (doc == null) return false;
        List<Stroke> list;
        Stroke highlight;
        if (action == VectorComposeAction.TriangleSum)
        {
            if (!TryGetHeadToTailPair(doc.Selected, dpiScale, out var first, out var second)) return false;
            list = BuildTriangleSumStrokes(first, second, out highlight);
        }
        else
        {
            if (!TryGetSharedOriginPair(doc.Selected, dpiScale, out var first, out var second)) return false;
            if (!TrySolvePair(first, second, out var g) || !g.Valid) return false;
            if (action == VectorComposeAction.Projection)
                list = BuildProjectionStrokes(first, second, g, out highlight);
            else if (action == VectorComposeAction.Difference)
                list = BuildDifferenceStrokes(first, second, g, out highlight);
            else
                list = BuildParallelogramStrokes(first, second, g, out highlight);
        }
        if (list.Count == 0 || highlight == null) return false;
        doc.AddStrokes(list);
        doc.SelectOnly(new[] { highlight });
        return true;
    }

    /// <summary>旧调用兼容：projection=false 走平行四边形合成、true 走投影向量。</summary>
    public static bool ApplyToDocument(InkDocument doc, float dpiScale, bool projection)
        => ApplyToDocument(doc, dpiScale,
            projection ? VectorComposeAction.Projection : VectorComposeAction.ParallelogramSum);
}
