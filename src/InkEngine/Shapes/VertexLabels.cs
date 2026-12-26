// [职责] 一键顶点字母：三角形 / 长方体 / 棱锥 / 棱柱 / 棱台 / 圆 / 球的教材标准字母序、外扩定位与局部包围（纯几何 + 零堆分配，随图形实时联动）。
// [测试] --unittest VertexLabels / --conicpaneltest / --shapetest

using System;
using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

internal enum VertexLabelId : byte
{
    A, B, C, D, E, F,
    A1, B1, C1, D1, E1, F1,
    P, O,
}

/// <summary>一个顶点字母标签（局部坐标锚点 + 是否内部点左下方轻偏）。纯值类型，渲染用 stackalloc 不分配。</summary>
internal struct VertexLabel
{
    public VertexLabelId Id;
    public Vector2 Anchor;
    public bool LeftDown;
}

internal static class VertexLabels
{
    public const int MaxLabels = 12;
    /// <summary>字母中心相对顶点外扩距离（逻辑像素，乘 ui）。</summary>
    public const float OffsetLogical = 14f;
    /// <summary>顶点字母字号（逻辑像素，乘 ui；加粗）。</summary>
    public const float FontLogical = 12.5f;
    public static readonly Vector2 LeftDownDir = Vector2.Normalize(new Vector2(-1f, 1f));

    private static readonly string[] Letter =
        { "A", "B", "C", "D", "E", "F" };
    private static readonly string[] SubLetter =
        { "A₁", "B₁", "C₁", "D₁", "E₁", "F₁" };

    /// <summary>哪些图形支持顶点字母（缩略图以外的画布对象）。</summary>
    public static bool SupportsKind(StrokeKind kind)
        => kind is StrokeKind.Triangle or StrokeKind.Circle or StrokeKind.Cuboid
            or StrokeKind.Prism or StrokeKind.Pyramid or StrokeKind.Frustum or StrokeKind.Sphere;

    public static string TextOf(VertexLabelId id) => id switch
    {
        VertexLabelId.A => Letter[0],
        VertexLabelId.B => Letter[1],
        VertexLabelId.C => Letter[2],
        VertexLabelId.D => Letter[3],
        VertexLabelId.E => Letter[4],
        VertexLabelId.F => Letter[5],
        VertexLabelId.A1 => SubLetter[0],
        VertexLabelId.B1 => SubLetter[1],
        VertexLabelId.C1 => SubLetter[2],
        VertexLabelId.D1 => SubLetter[3],
        VertexLabelId.E1 => SubLetter[4],
        VertexLabelId.F1 => SubLetter[5],
        VertexLabelId.P => "P",
        VertexLabelId.O => "O",
        _ => "",
    };

    /// <summary>
    /// 生成一条图形的顶点字母（局部坐标锚点 + 内部点标记）。不分配；返回 false = 当前控制点不足 / 不支持。
    /// <paramref name="center"/> 为用于“从几何中心指向该顶点”外扩方向的几何中心（局部坐标）。
    /// </summary>
    public static bool TryBuild(Stroke s, Span<VertexLabel> dst, out int count, out Vector2 center)
    {
        count = 0; center = default;
        if (s == null || dst.Length < MaxLabels) return false;
        switch (s.Kind)
        {
            case StrokeKind.Triangle:
            {
                if (s.Points.Count < 3) return false;
                var a = Pt(s, 0); var b = Pt(s, 1); var c = Pt(s, 2);
                center = (a + b + c) / 3f;
                Put(dst, ref count, VertexLabelId.A, a);
                Put(dst, ref count, VertexLabelId.B, b);
                Put(dst, ref count, VertexLabelId.C, c);
                MarkInterior(dst, count);
                return true;
            }
            case StrokeKind.Circle:
            {
                if (!PlaneGeom2.CircleGeometryOf(s, out var c, out float radius) || !(radius > 0f))
                    return false;
                center = c;
                // 已有「圆心与直径 / 弦与垂径」画了 O：不重复叠画。
                if (s.CircleCenterDiameterOn || s.CircleChordOn) return true;
                Put(dst, ref count, VertexLabelId.O, c, leftDown: true);
                return true;
            }
            case StrokeKind.Sphere:
            {
                if (s.Points.Count < 2) return false;
                var (c, r) = s.SphereLocal();
                if (!(r > 0.5f)) return false;
                center = c;
                // 已有「截面圆」画了球心 O：不重复叠画。
                if (s.Solid2Schema && s.SolidSectionCircleOn) return true;
                Put(dst, ref count, VertexLabelId.O, c, leftDown: true);
                return true;
            }
            case StrokeKind.Cuboid:
            {
                if (s.Points.Count < 3) return false;
                if (s.CuboidHeightLocal() < 1f || s.CuboidDepthLocal() < 1f) return false;
                var v = s.CuboidVerticesLocal();
                if (v.Length < 8) return false;
                // 人教版必修二：底面逆时针 A(前左下) B(前右下) C(后右下) D(后左下)，顶面对应 A₁~D₁。
                Put(dst, ref count, VertexLabelId.A, v[3]);
                Put(dst, ref count, VertexLabelId.B, v[2]);
                Put(dst, ref count, VertexLabelId.C, v[6]);
                Put(dst, ref count, VertexLabelId.D, v[7]);
                Put(dst, ref count, VertexLabelId.A1, v[0]);
                Put(dst, ref count, VertexLabelId.B1, v[1]);
                Put(dst, ref count, VertexLabelId.C1, v[5]);
                Put(dst, ref count, VertexLabelId.D1, v[4]);
                center = Average(dst, count);
                MarkInterior(dst, count);
                return true;
            }
            case StrokeKind.Pyramid:
            {
                if (s.IsFreeTriPyramid)
                {
                    var v = s.TriPyramidVerticesLocal();
                    if (v.Length < 4) return false;
                    Put(dst, ref count, VertexLabelId.A, v[0]);
                    Put(dst, ref count, VertexLabelId.B, v[1]);
                    Put(dst, ref count, VertexLabelId.C, v[2]);
                    Put(dst, ref count, VertexLabelId.P, v[3]);
                    center = Average(dst, count);
                    MarkInterior(dst, count);
                    return true;
                }
                if (s.Points.Count < 3) return false;
                int n = s.PrismSidesClamped;
                var b = s.PrismBaseLocal();
                if (b.Length != n) return false;
                for (int i = 0; i < n; i++)
                    Put(dst, ref count, (VertexLabelId)i, b[i]);
                Put(dst, ref count, VertexLabelId.P, s.PrismApexLocal());
                center = Average(dst, count);
                MarkInterior(dst, count);
                return true;
            }
            case StrokeKind.Prism:
            case StrokeKind.Frustum:
            {
                if (s.Points.Count < 3) return false;
                int n = s.PrismSidesClamped;
                var b = s.PrismBaseLocal();
                var top = s.PrismTopLocal();
                if (b.Length != n || top.Length != n) return false;
                for (int i = 0; i < n; i++)
                    Put(dst, ref count, (VertexLabelId)i, b[i]);
                for (int i = 0; i < n; i++)
                    Put(dst, ref count, (VertexLabelId)((int)VertexLabelId.A1 + i), top[i]);
                center = Average(dst, count);
                MarkInterior(dst, count);
                return true;
            }
            default:
                return false;
        }
    }

    /// <summary>标签中心的画布坐标 = 顶点画布坐标 + 单位外扩方向 × OffsetLogical × ui；内部点 / 圆心左下方轻偏。</summary>
    public static Vector2 CanvasPosition(Vector2 anchorCanvas, Vector2 centerCanvas, bool leftDown, float ui)
    {
        Vector2 dir;
        if (leftDown)
        {
            dir = LeftDownDir;
        }
        else
        {
            var d = anchorCanvas - centerCanvas;
            dir = d.LengthSquared() > 1e-6f ? Vector2.Normalize(d) : LeftDownDir;
        }
        return anchorCanvas + dir * (OffsetLogical * ui);
    }

    public static Color4 LabelColor(Color4 strokeColor)
    {
        float lum = 0.299f * strokeColor.R + 0.587f * strokeColor.G + 0.114f * strokeColor.B;
        if (lum > 0.72f) return new Color4(0.10f, 0.13f, 0.20f, 0.95f);
        return new Color4(strokeColor.R, strokeColor.G, strokeColor.B, 0.95f);
    }

    /// <summary>已开启的顶点字母（含 DPI 余量）局部外接；并入 AuxLocalBounds，供脏区 / 面板让位 / 导出覆盖。</summary>
    public static void AddLocalBounds(Stroke s, ref RectF r)
    {
        if (s == null || !s.ShowVertexLabels || s.PreviewNoAux || s.PreviewSmooth) return;
        if (!SupportsKind(s.Kind)) return;
        Span<VertexLabel> labels = stackalloc VertexLabel[MaxLabels];
        if (!TryBuild(s, labels, out int n, out var center) || n <= 0) return;
        var lr = RectF.Empty;
        for (int i = 0; i < n; i++)
        {
            var anchor = labels[i].Anchor;
            lr.Add(anchor.X, anchor.Y);
            // 取 ui=2 时的外扩落点再留 32 逻辑像素，覆盖 200% 缩放下字母胶囊的整块范围。
            var pos = CanvasPosition(anchor, center, labels[i].LeftDown, 2f);
            lr.Add(pos.X, pos.Y);
        }
        if (!lr.IsEmpty) r.Add(lr.Inflate(32f));
    }

    private static Vector2 Pt(Stroke s, int i) => new(s.Points[i].X, s.Points[i].Y);

    private static void Put(Span<VertexLabel> dst, ref int count, VertexLabelId id, Vector2 anchor, bool leftDown = false)
    {
        if (count >= dst.Length) return;
        dst[count++] = new VertexLabel { Id = id, Anchor = anchor, LeftDown = leftDown };
    }

    private static Vector2 Average(Span<VertexLabel> dst, int count)
    {
        var sum = Vector2.Zero;
        for (int i = 0; i < count; i++) sum += dst[i].Anchor;
        return count > 0 ? sum / count : default;
    }

    /// <summary>逐个顶点判断是否落在其它顶点的凸包内部（如墙角三棱锥的墙角顶点）：内部点字母左下方轻偏。</summary>
    private static void MarkInterior(Span<VertexLabel> dst, int count)
    {
        for (int i = 0; i < count; i++)
            dst[i].LeftDown = IsInteriorVertex(dst, count, i);
    }

    private static bool IsInteriorVertex(Span<VertexLabel> labels, int count, int idx)
    {
        if (count < 4) return false;
        var p = labels[idx].Anchor;
        bool hasSeparator = false;
        for (int j = 0; j < count; j++)
        {
            if (j == idx) continue;
            var e = labels[j].Anchor - p;
            if (e.LengthSquared() < 1e-8f) continue;
            hasSeparator = true;
            bool anyPos = false, anyNeg = false;
            for (int k = 0; k < count; k++)
            {
                if (k == idx || k == j) continue;
                float cross = e.X * (labels[k].Anchor.Y - p.Y) - e.Y * (labels[k].Anchor.X - p.X);
                if (cross > 1e-3f) anyPos = true;
                else if (cross < -1e-3f) anyNeg = true;
                if (anyPos && anyNeg) break;
            }
            // 存在一条过 p 与 j 的直线，其余点都在同一侧 → p 在凸包边界 / 顶点上，不是内部点。
            if (!(anyPos && anyNeg)) return false;
        }
        return hasSeparator;
    }
}
