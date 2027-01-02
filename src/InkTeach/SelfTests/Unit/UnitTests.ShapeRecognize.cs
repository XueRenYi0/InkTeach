// [职责] L1 纯逻辑测试：多边形手绘识别优化（未闭合容错 + 正方形/三角形自动规整）。
// [测试] --unittest ShapeRecognize

using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// 多边形手绘识别优化的纯逻辑测试（零窗口）：
///   · 未闭合正方形 / 三角形（最后一条边缺 ~40%）仍能识别并规整；
///   · 反例守卫：V 形 / U 形 / 超大缺口不误认闭合多边形；
///   · 正方形 1:1 吸附（正放 / 斜放）与长方形不误吸；
///   · 三角形五类规整（等边 / 等腰直角 / 直角 / 等腰 / 底边拉平）与一般斜三角形不硬掰。
/// </summary>
internal static class UnitTestsShapeRecognize
{
    // =====================================================================
    //  采样辅助：沿直线段每 ~4 px 插一个点，模拟真实手绘一笔
    // =====================================================================

    private static void AddSeg(List<Vector2> pts, Vector2 a, Vector2 b, bool includeStart)
    {
        float len = Vector2.Distance(a, b);
        int n = Math.Max(2, (int)MathF.Ceiling(len / 4f));
        for (int k = includeStart ? 0 : 1; k <= n; k++)
            pts.Add(Vector2.Lerp(a, b, k / (float)n));
    }

    private static Vector2[] FullPolygon(params Vector2[] v)
    {
        var pts = new List<Vector2>();
        for (int i = 0; i < v.Length; i++)
            AddSeg(pts, v[i], v[(i + 1) % v.Length], i == 0);
        return pts.ToArray();
    }

    private static Vector2 Rotate(Vector2 p, Vector2 center, float deg)
    {
        float rad = deg * MathF.PI / 180f;
        float cs = MathF.Cos(rad), sn = MathF.Sin(rad);
        float dx = p.X - center.X, dy = p.Y - center.Y;
        return center + new Vector2(dx * cs - dy * sn, dx * sn + dy * cs);
    }

    private static float Side(Vector2 a, Vector2 b) => Vector2.Distance(a, b);

    private static float AngleAt(Vector2 a, Vector2 b, Vector2 c)
    {
        var u = a - b; var v = c - b;
        float lu = u.Length(), lv = v.Length();
        if (lu < 1e-4f || lv < 1e-4f) return 0f;
        float cos = Math.Clamp(Vector2.Dot(u, v) / (lu * lv), -1f, 1f);
        return MathF.Acos(cos) * 180f / MathF.PI;
    }

    private static float EdgeTiltDeg(Vector2 a, Vector2 b)
    {
        var d = b - a;
        return MathF.Atan2(MathF.Abs(d.Y), MathF.Abs(d.X)) * 180f / MathF.PI;
    }

    private static Vector2 Centroid(Vector2[] t) => (t[0] + t[1] + t[2]) / 3f;

    private static bool IsClosedPolygonKind(StrokeKind k)
        => k == StrokeKind.Rectangle || k == StrokeKind.Triangle
        || k == StrokeKind.Parallelogram || k == StrokeKind.Trapezoid;

    // =====================================================================
    //  ① 未闭合多边形容错
    // =====================================================================

    [UnitTest]
    internal static void ShapeRecognize_UnclosedSquare_MissingLastEdge40_SnappedSquare()
    {
        // 正方形 240×240：从左上角出发画完三条边 + 最后一条边只画 60%（缺 40%）
        var v0 = new Vector2(200, 200);
        var v1 = new Vector2(440, 200);
        var v2 = new Vector2(440, 440);
        var v3 = new Vector2(200, 440);
        var stop = Vector2.Lerp(v3, v0, 0.6f);      // 最后一边缺 40%（96 px）

        var pts = new List<Vector2>();
        AddSeg(pts, v0, v1, true);
        AddSeg(pts, v1, v2, false);
        AddSeg(pts, v2, v3, false);
        AddSeg(pts, v3, stop, false);

        var g = ShapeRecognize.Recognize(pts.ToArray());
        Check.Equal(StrokeKind.Rectangle, g.Kind, $"应识别为矩形/正方形，实际 {g.Kind}，判据：{g.Rule}");
        Check.True(g.Rule.Contains("正方形"), $"应吸附成正方形，实际判据：{g.Rule}");
        float dx = MathF.Abs(g.Def[1].X - g.Def[0].X);
        float dy = MathF.Abs(g.Def[1].Y - g.Def[0].Y);
        Check.Near(dx, dy, 0.5f, $"正方形两边应相等：{dx:F2}×{dy:F2}");
        Check.Near(240f, dx, 2f, $"正方形边长应≈240，实际 {dx:F2}×{dy:F2}");
    }

    [UnitTest]
    internal static void ShapeRecognize_UnclosedTriangle_VertexAndMidEdgeStart_MissingLastEdge40()
    {
        // 三角形：底边水平，最后一条边缺 ~40%
        var A = new Vector2(300, 140);
        var B = new Vector2(120, 460);
        var C = new Vector2(520, 460);

        // (a) 起笔在顶点 A：A→B 全画，B→C 全画，C→A 只画 60%
        {
            var pts = new List<Vector2>();
            AddSeg(pts, A, B, true);
            AddSeg(pts, B, C, false);
            AddSeg(pts, C, Vector2.Lerp(C, A, 0.6f), false);
            var g = ShapeRecognize.Recognize(pts.ToArray());
            Check.Equal(StrokeKind.Triangle, g.Kind,
                        $"起笔在顶点：应识别为三角形，实际 {g.Kind}，判据：{g.Rule}");
        }

        // (b) 起笔在边 BC 中段 M：M→C（半边）、C→A 全、A→B 全、
        //     B→M 只再画一小截，使整条边 BC 一共只覆盖 60%（缺 40%）
        {
            var M = (B + C) * 0.5f;
            var stop = Vector2.Lerp(B, M, 0.2f);    // BC 总覆盖 = 0.5 + 0.1 = 0.6
            var pts = new List<Vector2>();
            AddSeg(pts, M, C, true);
            AddSeg(pts, C, A, false);
            AddSeg(pts, A, B, false);
            AddSeg(pts, B, stop, false);
            var g = ShapeRecognize.Recognize(pts.ToArray());
            Check.Equal(StrokeKind.Triangle, g.Kind,
                        $"起笔在边中段：应识别为三角形，实际 {g.Kind}，判据：{g.Rule}");
        }
    }

    [UnitTest]
    internal static void ShapeRecognize_Guards_VShapeUAndLargeGap_NoClosedPolygon()
    {
        // V 形折线：不误认三角形
        {
            var v = new[] { new Vector2(160, 140), new Vector2(380, 420), new Vector2(600, 140) };
            var g = ShapeRecognize.Recognize(FullPolygonOpen(v));
            Check.True(g.Kind != StrokeKind.Triangle,
                       $"V 形不应误认三角形，实际 {g.Kind}，判据：{g.Rule}");
        }

        // U 形折线：不误认矩形
        {
            var u = new[]
            {
                new Vector2(200, 140), new Vector2(200, 420),
                new Vector2(500, 420), new Vector2(500, 140),
            };
            var g = ShapeRecognize.Recognize(FullPolygonOpen(u));
            Check.True(g.Kind != StrokeKind.Rectangle,
                       $"U 形不应误认矩形，实际 {g.Kind}，判据：{g.Rule}");
            Check.True(!IsClosedPolygonKind(g.Kind),
                       $"U 形不应误认闭合多边形，实际 {g.Kind}，判据：{g.Rule}");
        }

        // 超大缺口（缺口 > 40% 周长）：只画两条边 + 第三边一小截，不能补成闭合多边形
        {
            var v0 = new Vector2(200, 200);
            var v1 = new Vector2(440, 200);
            var v2 = new Vector2(440, 440);
            var stop = Vector2.Lerp(v2, new Vector2(200, 440), 0.1f);
            var pts = new List<Vector2>();
            AddSeg(pts, v0, v1, true);
            AddSeg(pts, v1, v2, false);
            AddSeg(pts, v2, stop, false);

            float total = ShapeRecognize.PathLength(pts);
            float gap = Vector2.Distance(stop, v0);
            Check.True(gap / total > 0.40f, $"测试语料缺口应 >40% 周长，实际 {gap / total * 100f:F1}%");

            var g = ShapeRecognize.Recognize(pts.ToArray());
            Check.True(!IsClosedPolygonKind(g.Kind),
                       $"超大缺口不应误认闭合多边形，实际 {g.Kind}，判据：{g.Rule}");
        }
    }

    private static Vector2[] FullPolygonOpen(params Vector2[] v)
    {
        var pts = new List<Vector2>();
        for (int i = 0; i + 1 < v.Length; i++)
            AddSeg(pts, v[i], v[i + 1], i == 0);
        return pts.ToArray();
    }

    // =====================================================================
    //  ② 正方形 1:1 吸附
    // =====================================================================

    [UnitTest]
    internal static void ShapeRecognize_SquareSnap_AxisAlignedTiltedAndNearSquare()
    {
        var center = new Vector2(420, 400);

        // 正放正方形 220×220 → 吸附成正方形
        {
            float h = 110f;
            var quad = new[]
            {
                center + new Vector2(-h, -h), center + new Vector2(h, -h),
                center + new Vector2(h, h), center + new Vector2(-h, h),
            };
            var g = ShapeRecognize.Recognize(FullPolygon(quad));
            Check.Equal(StrokeKind.Rectangle, g.Kind, $"正放正方形识别：{g.Rule}");
            Check.True(g.Rule.Contains("正方形"), $"正放正方形应吸附成正方形：{g.Rule}");
            float dx = MathF.Abs(g.Def[1].X - g.Def[0].X);
            float dy = MathF.Abs(g.Def[1].Y - g.Def[0].Y);
            Check.Near(dx, dy, 0.5f, $"正放正方形写回应等边：{dx:F2}×{dy:F2}");
            Check.Near(220f, dx, 2f, $"正放正方形边长应≈220：{dx:F2}×{dy:F2}");
        }

        // 略不等于 1:1 的近正方形 240×222（长宽比 1.08 ≤ 1.12）→ 按均值吸附成 231×231
        {
            float halfW = 120f, halfH = 111f;
            var quad = new[]
            {
                center + new Vector2(-halfW, -halfH), center + new Vector2(halfW, -halfH),
                center + new Vector2(halfW, halfH), center + new Vector2(-halfW, halfH),
            };
            var g = ShapeRecognize.Recognize(FullPolygon(quad));
            Check.Equal(StrokeKind.Rectangle, g.Kind, $"近正方形识别：{g.Rule}");
            Check.True(g.Rule.Contains("正方形"), $"长宽比 1.08 应吸附成正方形：{g.Rule}");
            float dx = MathF.Abs(g.Def[1].X - g.Def[0].X);
            float dy = MathF.Abs(g.Def[1].Y - g.Def[0].Y);
            Check.Near(dx, dy, 0.5f, $"近正方形吸附后应等边：{dx:F2}×{dy:F2}");
            Check.Near(231f, dx, 2f, $"近正方形吸附边长应≈(240+222)/2=231：{dx:F2}×{dy:F2}");
        }

        // 斜放正方形（25°）→ 仍吸附成正方形，姿态角保留
        {
            float h = 110f;
            var raw = new[]
            {
                center + new Vector2(-h, -h), center + new Vector2(h, -h),
                center + new Vector2(h, h), center + new Vector2(-h, h),
            };
            for (int i = 0; i < raw.Length; i++) raw[i] = Rotate(raw[i], center, 25f);
            var g = ShapeRecognize.Recognize(FullPolygon(raw));
            Check.Equal(StrokeKind.Rectangle, g.Kind, $"斜放正方形识别：{g.Rule}");
            Check.True(g.Rule.Contains("正方形"), $"斜放正方形应吸附成正方形：{g.Rule}");
            float dx = MathF.Abs(g.Def[1].X - g.Def[0].X);
            float dy = MathF.Abs(g.Def[1].Y - g.Def[0].Y);
            Check.Near(dx, dy, 0.5f, $"斜放正方形吸附后局部两边应相等：{dx:F2}×{dy:F2}");
            Check.Near(220f, dx, 2.5f, $"斜放正方形边长应≈220：{dx:F2}×{dy:F2}");
            Check.True(MathF.Abs(MathF.Abs(g.RotationDeg) - 25f) < 4f,
                       $"斜放正方形姿态角应≈±25°，实际 {g.RotationDeg:F1}°");
        }
    }

    [UnitTest]
    internal static void ShapeRecognize_LongRectangle_NotSnappedToSquare()
    {
        var center = new Vector2(420, 400);
        float halfW = 130f, halfH = 70f;      // 260×140，长宽比 ≈1.86
        var quad = new[]
        {
            center + new Vector2(-halfW, -halfH), center + new Vector2(halfW, -halfH),
            center + new Vector2(halfW, halfH), center + new Vector2(-halfW, halfH),
        };
        var g = ShapeRecognize.Recognize(FullPolygon(quad));
        Check.Equal(StrokeKind.Rectangle, g.Kind, $"明显长方形识别：{g.Rule}");
        Check.True(!g.Rule.Contains("正方形"), $"明显长方形不应吸附成正方形：{g.Rule}");
        float dx = MathF.Abs(g.Def[1].X - g.Def[0].X);
        float dy = MathF.Abs(g.Def[1].Y - g.Def[0].Y);
        float longSide = MathF.Max(dx, dy), shortSide = MathF.Min(dx, dy);
        Check.True(longSide / MathF.Max(1e-3f, shortSide) > 1.5f,
                   $"明显长方形应保持长宽比：{dx:F1}×{dy:F1}");
    }

    // =====================================================================
    //  ③ 三角形五类规整
    // =====================================================================

    [UnitTest]
    internal static void ShapeRecognize_TriangleRegularize_Equilateral()
    {
        // 近似等边（底边略斜 ~1°，三边 ~200 / 197 / 187）
        var tri = new[]
        {
            new Vector2(200, 400), new Vector2(400, 404), new Vector2(310, 236),
        };
        var reg = ShapeRecognize.RegularizeTriangle(tri, out string note);
        Check.True(note == "等边三角形", $"应判等边：{note}");
        Check.True(reg != null && reg.Length == 3);
        float la = Side(reg[0], reg[1]), lb = Side(reg[1], reg[2]), lc = Side(reg[2], reg[0]);
        float lMin = MathF.Min(la, MathF.Min(lb, lc)), lMax = MathF.Max(la, MathF.Max(lb, lc));
        Check.True(lMax / lMin <= 1.001f, $"三边应严格等长：{la:F2}/{lb:F2}/{lc:F2}");
        Check.Near(60f, AngleAt(reg[1], reg[0], reg[2]), 0.05f);
        Check.Near(60f, AngleAt(reg[0], reg[1], reg[2]), 0.05f);
        Check.Near(60f, AngleAt(reg[1], reg[2], reg[0]), 0.05f);
        Check.True(EdgeTiltDeg(reg[0], reg[1]) <= 0.05f, $"近水平底边应拉平：{EdgeTiltDeg(reg[0], reg[1]):F2}°");
        Check.True(Vector2.Distance(Centroid(tri), Centroid(reg)) < 0.05f,
                   $"重心应保持：原 {Centroid(tri)} vs 新 {Centroid(reg)}");
    }

    [UnitTest]
    internal static void ShapeRecognize_TriangleRegularize_RightIsoscelesAndRoof()
    {
        // (a) 直角在 [0]，两直角边近轴（3.4° / 0.6° 偏差），腿长 200 vs 200
        {
            var tri = new[]
            {
                new Vector2(200, 200), new Vector2(400, 212), new Vector2(202, 400),
            };
            var reg = ShapeRecognize.RegularizeTriangle(tri, out string note);
            Check.True(note == "等腰直角三角形", $"应判等腰直角：{note}");
            Check.Near(90f, AngleAt(reg[1], reg[0], reg[2]), 0.05f);
            float l1 = Side(reg[0], reg[1]), l2 = Side(reg[0], reg[2]);
            Check.True(MathF.Max(l1, l2) / MathF.Min(l1, l2) <= 1.001f, $"两直角边应等长：{l1:F2}/{l2:F2}");
            Check.True(Vector2.Distance(Centroid(tri), Centroid(reg)) < 0.05f,
                       $"重心应保持：原 {Centroid(tri)} vs 新 {Centroid(reg)}");
        }

        // (b) 屋顶型：斜边近水平（~0.6°）且两腰近似等长 → 拉平斜边
        {
            var tri = new[]
            {
                new Vector2(400, 220), new Vector2(222, 400), new Vector2(582, 404),
            };
            var reg = ShapeRecognize.RegularizeTriangle(tri, out string note);
            Check.True(note == "等腰直角三角形", $"屋顶型应判等腰直角：{note}");
            Check.True(EdgeTiltDeg(reg[1], reg[2]) <= 0.05f,
                       $"屋顶斜边应拉平：{EdgeTiltDeg(reg[1], reg[2]):F2}°");
            Check.Near(90f, AngleAt(reg[1], reg[0], reg[2]), 0.05f);
            float l1 = Side(reg[0], reg[1]), l2 = Side(reg[0], reg[2]);
            Check.True(MathF.Max(l1, l2) / MathF.Min(l1, l2) <= 1.001f, $"屋顶两腰应等长：{l1:F2}/{l2:F2}");
            Check.True(Vector2.Distance(Centroid(tri), Centroid(reg)) < 0.05f);
        }
    }

    [UnitTest]
    internal static void ShapeRecognize_TriangleRegularize_RightScalene()
    {
        // 直角在 [0]，两直角边近轴（~3°），腿长 260 vs 180（明显不等 → 不硬掰成等腰）
        {
            var tri = new[]
            {
                new Vector2(220, 200), new Vector2(480, 212), new Vector2(230, 380),
            };
            float origL1 = Side(tri[0], tri[1]), origL2 = Side(tri[0], tri[2]);
            var reg = ShapeRecognize.RegularizeTriangle(tri, out string note);
            Check.True(note == "直角三角形", $"应判直角：{note}");
            Check.Near(90f, AngleAt(reg[1], reg[0], reg[2]), 0.05f);
            float l1 = Side(reg[0], reg[1]), l2 = Side(reg[0], reg[2]);
            Check.Near(origL1, l1, 0.5f, $"直角边应保留原长：{origL1:F1}->{l1:F1}");
            Check.Near(origL2, l2, 0.5f, $"另一直角边应保留原长：{origL2:F1}->{l2:F1}");
            Check.True(Vector2.Distance(Centroid(tri), Centroid(reg)) < 0.05f);
        }

        // 非轴对齐（两腿都不近水平/竖直）→ 沿角平分线对称微调半角，仍是 90°
        {
            var tri = new[]
            {
                new Vector2(200, 200), new Vector2(420, 150), new Vector2(260, 380),
            };
            var reg = ShapeRecognize.RegularizeTriangle(tri, out string note);
            Check.True(note == "直角三角形", $"非轴对齐直角应判直角：{note}");
            Check.Near(90f, AngleAt(reg[1], reg[0], reg[2]), 0.05f);
            Check.True(Vector2.Distance(Centroid(tri), Centroid(reg)) < 0.05f);
        }
    }

    [UnitTest]
    internal static void ShapeRecognize_TriangleRegularize_Isosceles()
    {
        // 底边近水平（~0.8°）、顶角偏离中垂线，两腰 ~259/245（比 1.06 ≤ 1.12）
        var tri = new[]
        {
            new Vector2(160, 420), new Vector2(460, 424), new Vector2(325, 220),
        };
        var reg = ShapeRecognize.RegularizeTriangle(tri, out string note);
        Check.True(note == "等腰三角形", $"应判等腰：{note}");
        Check.True(EdgeTiltDeg(reg[0], reg[1]) <= 0.05f,
                   $"底边应拉平：{EdgeTiltDeg(reg[0], reg[1]):F2}°");
        float l1 = Side(reg[2], reg[0]), l2 = Side(reg[2], reg[1]);
        Check.True(MathF.Max(l1, l2) / MathF.Min(l1, l2) <= 1.001f, $"两腰应严格等长：{l1:F2}/{l2:F2}");
        // 顶角应落在底边中垂线上且高保持
        float baseMidX = (reg[0].X + reg[1].X) * 0.5f;
        Check.Near(baseMidX, reg[2].X, 0.05f, "顶角应在底边中垂线上");
        float hBefore = MathF.Abs((tri[0].Y + tri[1].Y) * 0.5f - tri[2].Y);
        float hAfter = MathF.Abs((reg[0].Y + reg[1].Y) * 0.5f - reg[2].Y);
        Check.True(MathF.Abs(hAfter - hBefore) < 1f, $"高应大致保持：{hBefore:F1} -> {hAfter:F1}");
    }

    [UnitTest]
    internal static void ShapeRecognize_TriangleRegularize_BaseLeveling()
    {
        // 一般三角形（边比 300/420/600，无等边/等腰/直角），底边倾角 5° → 绕重心刚体微旋拉平
        var tri = new[]
        {
            new Vector2(200, 420),
            new Vector2(618.4f, 456.6f),
            new Vector2(753.7f, 188.8f),
        };
        float before = Centroid(tri).X;
        var reg = ShapeRecognize.RegularizeTriangle(tri, out string note);
        Check.True(note == "底边拉平", $"应判底边拉平：{note}");
        Check.True(EdgeTiltDeg(reg[0], reg[1]) <= 0.05f,
                   $"底边应拉平：{EdgeTiltDeg(reg[0], reg[1]):F2}°");
        Check.True(Vector2.Distance(Centroid(tri), Centroid(reg)) < 0.05f,
                   $"重心应保持：原 {Centroid(tri)} vs 新 {Centroid(reg)}");
        // 刚体旋转：三边长度保持不变
        Check.Near(Side(tri[0], tri[1]), Side(reg[0], reg[1]), 0.05f);
        Check.Near(Side(tri[1], tri[2]), Side(reg[1], reg[2]), 0.05f);
        Check.Near(Side(tri[2], tri[0]), Side(reg[2], reg[0]), 0.05f);
        _ = before;
    }

    [UnitTest]
    internal static void ShapeRecognize_TriangleRegularize_OrdinaryOblique_NotForced()
    {
        // 4:5:7 三角形（角约 101.5° / 44.4° / 34.0°，无等边/等腰/直角），整体转 20° 使三边都不近水平
        var local = new[]
        {
            new Vector2(0, 0),
            new Vector2(700, 0),
            new Vector2(285.714f, 279.94f),
        };
        var pivot = new Vector2(300, 300);
        var tri = new Vector2[3];
        for (int i = 0; i < 3; i++)
            tri[i] = Rotate(local[i] + new Vector2(150, 150), pivot, 20f);

        // 确认语料本身三边都 > 8° 倾角、无特殊角/特殊边长比
        for (int i = 0; i < 3; i++)
            Check.True(EdgeTiltDeg(tri[i], tri[(i + 1) % 3]) > 8f,
                       $"普通斜三角形语料三边都应 >8° 倾角，边 {i} = {EdgeTiltDeg(tri[i], tri[(i + 1) % 3]):F2}°");

        var reg = ShapeRecognize.RegularizeTriangle(tri, out string note);
        Check.True(string.IsNullOrEmpty(note), $"普通斜三角形不应被强行规整：{note}");
        for (int i = 0; i < 3; i++)
            Check.True(Vector2.Distance(tri[i], reg[i]) < 1e-4f,
                       $"普通斜三角形顶点不应改动：{tri[i]} -> {reg[i]}");

        // 走完整识别路径也不应标注特殊三角形类型
        var g = ShapeRecognize.Recognize(FullPolygon(tri));
        Check.Equal(StrokeKind.Triangle, g.Kind, $"普通斜三角形应识别为三角形：{g.Rule}");
        Check.True(!g.Rule.Contains("等边") && !g.Rule.Contains("等腰")
                   && !g.Rule.Contains("直角") && !g.Rule.Contains("底边拉平"),
                   $"普通斜三角形不应被标成特殊类型：{g.Rule}");
    }

    // =====================================================================
    //  ④ 手写正弦 / 余弦 / 波浪线 → 新版四向模型写回贴合
    // =====================================================================

    private static Vector2[] TrigInk(Vector2 origin, float width, float amp, float cycles,
        bool cosine, bool negative)
    {
        int n = Math.Max(32, (int)MathF.Ceiling(width / 4f));
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float ph = MathF.Tau * cycles * t;
            float y = cosine ? MathF.Cos(ph) : MathF.Sin(ph);
            if (negative) y = -y;
            pts[i] = new Vector2(origin.X + width * t, origin.Y - amp * y);
        }
        return pts;
    }

    private static void CheckTrigWriteBack(StrokeKind kind, Vector2 origin, float width,
        float amp, float cycles, bool cosine, bool negative, string label)
    {
        var ink = TrigInk(origin, width, amp, cycles, cosine, negative);
        var g = ShapeRecognize.Recognize(ink);
        Check.Equal(kind, g.Kind, $"{label} 应识别为 {kind}，实际 {g.Kind}，判据：{g.Rule}");
        var style = new Stroke
        {
            Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 4f,
        };
        var s = DwellAssist.BuildShapeStroke(g, style);
        Check.True(!s.ShowAxes && s.Points.Count == 2,
            $"{label} 写回应为纯曲线（ShowAxes=false）且只存 2 点，实际 axes={s.ShowAxes} n={s.Points.Count}",
            file: "ShapeRecognize");
        Check.True(float.IsFinite(s.FuncNegHalfX) && MathF.Abs(s.FuncNegHalfX) <= 1e-4f
                   && MathF.Abs(ElemFuncGeometry.BoxLocal(s).MinX - origin.X) <= 0.05f,
            $"{label} 左边界应为 0（x=0 干净起笔），实际 negX={s.FuncNegHalfX} boxMin={ElemFuncGeometry.BoxLocal(s).MinX:F2}",
            file: "ShapeRecognize");
        var lines = ElemFuncGeometry.MainPolylines(s);
        Check.True(lines.Count == 1 && lines[0].Count >= 60,
            $"{label} MainPolylines 应为单支完整曲线，实际 branches={lines.Count}",
            file: "ShapeRecognize");
        float dev = lines.Count > 0 ? CurveFit.MaxDeviationToPolyline(ink, lines[0]) : 9999f;
        float ix0 = float.MaxValue, iy0 = float.MaxValue, ix1 = float.MinValue, iy1 = float.MinValue;
        foreach (var p in ink)
        {
            ix0 = MathF.Min(ix0, p.X); iy0 = MathF.Min(iy0, p.Y);
            ix1 = MathF.Max(ix1, p.X); iy1 = MathF.Max(iy1, p.Y);
        }
        float px0 = float.MaxValue, py0 = float.MaxValue, px1 = float.MinValue, py1 = float.MinValue;
        foreach (var line in lines)
            foreach (var p in line)
            {
                px0 = MathF.Min(px0, p.X); py0 = MathF.Min(py0, p.Y);
                px1 = MathF.Max(px1, p.X); py1 = MathF.Max(py1, p.Y);
            }
        Check.True(dev <= 1.5f
                   && MathF.Abs(px0 - ix0) <= 1.2f && MathF.Abs(px1 - ix1) <= 1.2f
                   && MathF.Abs(py0 - iy0) <= 1.2f && MathF.Abs(py1 - iy1) <= 1.2f,
            $"{label} 写回曲线应逐点贴合墨迹且包围盒一致：maxDev={dev:F2} "
            + $"curveX={px0:F1}..{px1:F1} inkX={ix0:F1}..{ix1:F1} "
            + $"curveY={py0:F1}..{py1:F1} inkY={iy0:F1}..{iy1:F1}",
            file: "ShapeRecognize");
    }

    [UnitTest]
    internal static void ShapeRecognize_HandwrittenSineCosineWave_WriteBackFitsInk_AndNoAxes()
    {
        CheckTrigWriteBack(StrokeKind.Sine, new Vector2(400f, 600f), 360f, 90f, 1f,
            cosine: false, negative: false, "+sin 一周期");
        CheckTrigWriteBack(StrokeKind.Sine, new Vector2(400f, 600f), 360f, 90f, 1f,
            cosine: false, negative: true, "-sin 一周期");
        CheckTrigWriteBack(StrokeKind.Cosine, new Vector2(420f, 620f), 320f, 80f, 1f,
            cosine: true, negative: false, "+cos 一周期");
        CheckTrigWriteBack(StrokeKind.Cosine, new Vector2(420f, 620f), 320f, 80f, 1f,
            cosine: true, negative: true, "-cos 一周期");
        CheckTrigWriteBack(StrokeKind.Wave, new Vector2(380f, 640f), 480f, 60f, 3f,
            cosine: false, negative: false, "3 周期波浪线");
    }
}
