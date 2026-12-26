// [职责] 图形绘制 / 直线箭头端点拖动期的几何关系吸附：垂直垂足 / 垂线 / 相切 / 共线延长 / 平行。
// [测试] --unittest RelationSnap

using System.Numerics;

namespace InkEngine;

/// <summary>吸附到的几何关系（只用于视觉反馈与优先级）。</summary>
internal enum ShapeRelationKind
{
    /// <summary>没吸到。</summary>
    None = 0,
    /// <summary>起点在线段外：终点吸到垂足 H（作高 / 垂线）。</summary>
    PerpendicularFoot,
    /// <summary>起点在线段上：方向锁到过起点的精确法线。</summary>
    PerpendicularNormal,
    /// <summary>起点在圆外：终点吸到切点或沿切线方向。</summary>
    TangentExternal,
    /// <summary>起点在圆上：方向锁到过起点的精确切线。</summary>
    TangentOnCircle,
    /// <summary>从线段端点延长：终点投影到共线直线上。</summary>
    Collinear,
    /// <summary>与参考线段平行：终点投影到过起点且平行的直线上。</summary>
    Parallel,
}

/// <summary>
/// 画直线 / 箭头 / 折线终点时的**几何关系吸附**（纯静态，零全表扫描、零每帧分配）。
///
/// 参考实现（逻辑照搬）：AutoCAD OSNAP 的 Perpendicular / Tangent / Extension / Parallel
/// 与 GeoGebra 几何约束的作垂线 / 作切线 / 延长线 / 平行线。共同点都是
/// "邻域参考几何 + 距离阈值与角度阈值双判 + 明确优先级"。
/// 我们的差异：只收口成课堂画辅助线最常用的四种关系，不提供无穷多捕捉；视觉反馈走
/// 浮动层轻量提示（直角小方框 / 相切双环 / 双斜杠 / 延长虚线），不写进文档对象。
///
/// 三条设计约束与 <see cref="ShapeAnchorSnap"/> 同口径：
///   · **状态不挂在引擎上**（ADR-005 D3）：结果放这里，引擎只问、不管存；
///   · **零全表扫描**：候选只在起点 / 指针两个邻域走 <see cref="InkDocument.QueryGrid"/>；
///   · **`Alt` / `Shift` 与自检闸门在调用方**：这里只做几何。
/// </summary>
internal static class ShapeRelationSnap
{
    // ---- 当前吸附结果（画布坐标） ----

    /// <summary>现在是否吸在某个几何关系上（渲染与脏区都读这一位）。</summary>
    internal static bool Active;

    /// <summary>吸到的是哪一种关系。</summary>
    internal static ShapeRelationKind Kind;

    /// <summary>吸附后的终点（画布坐标）。</summary>
    internal static Vector2 Point;

    /// <summary>当前画线的起点 A（画布坐标）。</summary>
    internal static Vector2 LineStart;

    /// <summary>垂直 / 共线 / 平行用到的参考线段 PQ。</summary>
    internal static Vector2 RefA, RefB;

    /// <summary>平行吸附的参考线段中点（画 ∥ 提示用）。</summary>
    internal static Vector2 RefMid;

    /// <summary>直角标记的角点（垂足 H 或起点 A / 圆上切点）。</summary>
    internal static Vector2 Marker;

    /// <summary>直角标记的两条单位方向（从 Marker 出发）。</summary>
    internal static Vector2 MarkerDir1, MarkerDir2;

    /// <summary>这一档要不要画直角小方框。</summary>
    internal static bool HasRightAngle;

    /// <summary>相切吸附的几何切点 / 圆心 / 半径。</summary>
    internal static Vector2 TangentPoint, CircleCenter;

    /// <summary>参考圆半径（画布坐标）。</summary>
    internal static float CircleRadius;

    // ---- 阈值（逻辑像素换算成画布单位后使用） ----

    private const float PerpTolDegrees = 3.5f;
    private const float TangentDirTolDegrees = 2.5f;
    private const float ParallelTolDegrees = 3.5f;
    /// <summary>逻辑像素基准：调用方传进来的吸附半径按 12 逻辑像素换算（同 ShapeAnchorSnapRadiusLogical）。</summary>
    private const float RadiusLogical = 12f;

    private static readonly float SinPerpTol = MathF.Sin(PerpTolDegrees * MathF.PI / 180f);
    private static readonly float CosTanDirTol = MathF.Cos(TangentDirTolDegrees * MathF.PI / 180f);
    private static readonly float SinParallelTol = MathF.Sin(ParallelTolDegrees * MathF.PI / 180f);

    // ---- 静态复用缓冲（每帧都调，严禁 new 集合） ----

    private static readonly List<Stroke> s_hits = new();
    private static readonly List<Stroke> s_candidates = new();
    private static readonly List<(Vector2 A, Vector2 B)> s_segments = new();
    private static readonly Vector2[] s_polyVerts = new Vector2[8];

    /// <summary>一个关系候选（栈上结构体，不分配）。</summary>
    private struct Candidate
    {
        public bool Has;
        public float Dev;
        public ShapeRelationKind Kind;
        public Vector2 Snapped;
        public Vector2 RefA, RefB, RefMid;
        public Vector2 Marker, Dir1, Dir2;
        public bool HasRightAngle;
        public Vector2 TangentPoint, CircleCenter;
        public float CircleRadius;
    }

    /// <summary>抬笔 / 取消 / 切工具时立即清空（不清就会在屏幕上留标记）。</summary>
    internal static void Clear()
    {
        Active = false;
        Kind = ShapeRelationKind.None;
        Point = default;
        LineStart = default;
        RefA = default;
        RefB = default;
        RefMid = default;
        Marker = default;
        MarkerDir1 = default;
        MarkerDir2 = default;
        HasRightAngle = false;
        TangentPoint = default;
        CircleCenter = default;
        CircleRadius = 0f;
    }

    /// <summary>
    /// 直线 / 箭头端点吸附的统一优先级（绘制终点与端点拖动共用）：
    ///   1. `Alt` / 自检闸门拦住 → 全部清空、不吸；
    ///   2. **点锚点吸附最高**（<see cref="ShapeAnchorSnap.TrySnap"/>）；
    ///   3. 未命中原点锚点时，`Shift` 关掉关系吸附（交给正交 45° / 15° 角度锁）；
    ///   4. 最后尝试几何关系吸附（内部优先级 垂直 &gt; 相切 &gt; 共线 &gt; 平行）。
    /// </summary>
    internal static bool TrySnapLineEnd(
        InkDocument doc, Stroke exclude, Vector2 start, Vector2 raw, float radiusCanvas,
        bool alt, bool shift, bool selfCheckMode, bool allowInSelfCheck,
        out Vector2 snapped, out bool anchorSnapped, out bool relationSnapped)
    {
        snapped = raw;
        anchorSnapped = false;
        relationSnapped = false;
        if (alt || (selfCheckMode && !allowInSelfCheck))
        {
            ShapeAnchorSnap.Clear();
            Clear();
            return false;
        }

        if (ShapeAnchorSnap.TrySnap(doc, exclude, raw, radiusCanvas, out snapped, out _))
        {
            Clear();
            anchorSnapped = true;
            return true;
        }

        if (shift)
        {
            Clear();
            snapped = raw;
            return false;
        }

        if (TrySnap(doc, exclude, start, raw, radiusCanvas, out snapped, out _))
        {
            relationSnapped = true;
            return true;
        }

        snapped = raw;
        return false;
    }

    /// <summary>
    /// 按几何关系把终点 <paramref name="raw"/> 吸附到精确位置；起点 <paramref name="start"/> 已定。
    /// 内部优先级：垂直垂足 / 法线 &gt; 相切 &gt; 共线延长 &gt; 平行。
    /// </summary>
    internal static bool TrySnap(InkDocument doc, Stroke exclude, Vector2 start, Vector2 raw,
                                 float radiusCanvas, out Vector2 snapped, out ShapeRelationKind kind)
    {
        snapped = raw;
        kind = ShapeRelationKind.None;
        if (doc == null || !(radiusCanvas > 0f))
        {
            Clear();
            return false;
        }

        float logical = radiusCanvas / RadiusLogical;
        float pad = radiusCanvas * 1.5f;

        // 只查"当前指针周围"与"起点周围"两个邻域；两个结果合并（重复的候选无害，结果相同）。
        s_candidates.Clear();
        var rect = RectF.Empty;
        rect.Add(raw.X - pad, raw.Y - pad);
        rect.Add(raw.X + pad, raw.Y + pad);
        doc.QueryGrid(rect, s_hits);
        for (int i = 0; i < s_hits.Count; i++) s_candidates.Add(s_hits[i]);

        rect = RectF.Empty;
        rect.Add(start.X - pad, start.Y - pad);
        rect.Add(start.X + pad, start.Y + pad);
        doc.QueryGrid(rect, s_hits);
        for (int i = 0; i < s_hits.Count; i++) s_candidates.Add(s_hits[i]);

        var perp = default(Candidate);
        var tan = default(Candidate);
        var col = default(Candidate);
        var par = default(Candidate);

        for (int i = 0; i < s_candidates.Count; i++)
        {
            var s = s_candidates[i];
            if (s == null || ReferenceEquals(s, exclude) || s.HiddenForPairing) continue;

            if (s.Kind == StrokeKind.Circle && s.Points.Count >= 2)
            {
                if (TryCircleReference(s, out var center, out float radius))
                    EvalTangent(center, radius, start, raw, radiusCanvas, logical, ref tan);
                continue;
            }

            s_segments.Clear();
            CollectSegments(s, s_segments);
            for (int k = 0; k < s_segments.Count; k++)
            {
                var (p, q) = s_segments[k];
                EvalPerpendicular(p, q, start, raw, radiusCanvas, logical, ref perp);
                EvalCollinear(p, q, start, raw, radiusCanvas, logical, ref col);
                EvalParallel(p, q, start, raw, radiusCanvas, logical, ref par);
            }
        }

        Candidate best;
        if (perp.Has) best = perp;
        else if (tan.Has) best = tan;
        else if (col.Has) best = col;
        else if (par.Has) best = par;
        else
        {
            Clear();
            return false;
        }

        Active = true;
        Kind = best.Kind;
        Point = best.Snapped;
        LineStart = start;
        RefA = best.RefA;
        RefB = best.RefB;
        RefMid = best.RefMid;
        Marker = best.Marker;
        MarkerDir1 = best.Dir1;
        MarkerDir2 = best.Dir2;
        HasRightAngle = best.HasRightAngle;
        TangentPoint = best.TangentPoint;
        CircleCenter = best.CircleCenter;
        CircleRadius = best.CircleRadius;
        snapped = best.Snapped;
        kind = best.Kind;
        return true;
    }

    /// <summary>
    /// 几何关系反馈占的**画布矩形**（空 = 这一帧没有提示；<paramref name="dpi"/> 是 FurnitureDpi）。
    /// 绘制与脏区共用同一份（含胶囊余量，屏幕边缘夹取也兜得住），抬笔那一帧靠三帧
    /// transient 历史擦净；多屏跳帧也读它判断这扇窗要不要陪画。
    /// </summary>
    internal static RectF BoundsCanvas(float dpi)
    {
        if (!Active || Kind == ShapeRelationKind.None) return RectF.Empty;
        var box = RectF.Empty;
        switch (Kind)
        {
            case ShapeRelationKind.PerpendicularFoot:
            case ShapeRelationKind.PerpendicularNormal:
                AddBoxAround(box, Marker, 48f * dpi);
                break;

            case ShapeRelationKind.TangentExternal:
            case ShapeRelationKind.TangentOnCircle:
                AddBoxAround(box, TangentPoint, 48f * dpi);
                AddBoxAround(box, CircleCenter, 8f * dpi);
                break;

            case ShapeRelationKind.Collinear:
                AddBoxAround(box, Point, 48f * dpi);
                {
                    float dp = Vector2.Distance(LineStart, RefA);
                    float dq = Vector2.Distance(LineStart, RefB);
                    var end = dp <= dq ? RefA : RefB;
                    AddBoxAround(box, end, 8f * dpi);
                }
                break;

            case ShapeRelationKind.Parallel:
                AddBoxAround(box, (LineStart + Point) * 0.5f, 20f * dpi);
                AddBoxAround(box, RefMid, 20f * dpi);
                break;
        }
        return box;
    }

    private static void AddBoxAround(RectF box, Vector2 p, float r)
    {
        box.Add(p.X - r, p.Y - r);
        box.Add(p.X + r, p.Y + r);
    }

    private static void Consider(ref Candidate best, in Candidate cand)
    {
        if (!cand.Has) return;
        if (!best.Has || cand.Dev < best.Dev) best = cand;
    }

    // =====================================================================
    //  参考几何提取：线段（直线 / 箭头 / 三角形 / 矩形 / 平行四边形 / 梯形 /
    //  正多边形 / 折线各段）与圆
    // =====================================================================

    private static Vector2 Local(Stroke s, int i) => new(s.Points[i].X, s.Points[i].Y);

    private static void AddEdge(List<(Vector2 A, Vector2 B)> dst, Matrix3x2 t, Vector2 la, Vector2 lb)
    {
        var a = Vector2.Transform(la, t);
        var b = Vector2.Transform(lb, t);
        if (Vector2.DistanceSquared(a, b) < 1e-6f) return;
        dst.Add((a, b));
    }

    /// <summary>把一条对象的边（局部 → 画布）追加到 dst；自由笔迹只认折线（ExactPolyline）。</summary>
    private static void CollectSegments(Stroke s, List<(Vector2 A, Vector2 B)> dst)
    {
        int n = s.Points.Count;
        if (n < 2) return;
        var t = s.Transform;

        // 折线（折线工具 / 熔墨精确折线）：每一段都是参考线段。
        if (s.Kind == StrokeKind.Freehand)
        {
            if (!s.ExactPolyline) return;
            for (int i = 0; i + 1 < n; i++)
                AddEdge(dst, t, Local(s, i), Local(s, i + 1));
            return;
        }

        switch (s.Kind)
        {
            case StrokeKind.Line:
            case StrokeKind.Arrow:
                AddEdge(dst, t, Local(s, 0), Local(s, n - 1));
                break;

            case StrokeKind.Triangle:
                if (n < 3) break;
                {
                    var p0 = Local(s, 0);
                    var p1 = Local(s, 1);
                    var p2 = Local(s, 2);
                    AddEdge(dst, t, p0, p1);
                    AddEdge(dst, t, p1, p2);
                    AddEdge(dst, t, p2, p0);
                }
                break;

            case StrokeKind.Rectangle:
                if (n < 2) break;
                {
                    var a = Local(s, 0);
                    var b = Local(s, 1);
                    var c0 = new Vector2(a.X, a.Y);
                    var c1 = new Vector2(b.X, a.Y);
                    var c2 = new Vector2(b.X, b.Y);
                    var c3 = new Vector2(a.X, b.Y);
                    AddEdge(dst, t, c0, c1);
                    AddEdge(dst, t, c1, c2);
                    AddEdge(dst, t, c2, c3);
                    AddEdge(dst, t, c3, c0);
                }
                break;

            case StrokeKind.Parallelogram:
                if (n < 3) break;
                {
                    var p0 = Local(s, 0);
                    var p1 = Local(s, 1);
                    var p2 = Local(s, 2);
                    var p3 = s.ParallelogramFourthLocal();
                    AddEdge(dst, t, p0, p1);
                    AddEdge(dst, t, p1, p3);
                    AddEdge(dst, t, p3, p2);
                    AddEdge(dst, t, p2, p0);
                }
                break;

            case StrokeKind.Trapezoid:
                if (n < 4) break;
                {
                    var p0 = Local(s, 0);
                    var p1 = Local(s, 1);
                    var p2 = Local(s, 2);
                    var p3 = Local(s, 3);
                    AddEdge(dst, t, p0, p1);
                    AddEdge(dst, t, p1, p2);
                    AddEdge(dst, t, p2, p3);
                    AddEdge(dst, t, p3, p0);
                }
                break;

            case StrokeKind.RegularPentagon:
            case StrokeKind.RegularHexagon:
            case StrokeKind.RegularOctagon:
                {
                    int m = s.RegularPolygonVerticesLocal(s_polyVerts);
                    if (m < 3) break;
                    int limit = Math.Min(m, s_polyVerts.Length);
                    for (int i = 0; i < limit; i++)
                        AddEdge(dst, t, s_polyVerts[i], s_polyVerts[(i + 1) % limit]);
                }
                break;
        }
    }

    /// <summary>圆参考：只有变换后仍是正圆（相似变换：两列基等长且正交）才给相切吸附。</summary>
    private static bool TryCircleReference(Stroke s, out Vector2 center, out float radius)
    {
        center = default;
        radius = 0f;
        if (s.Kind != StrokeKind.Circle || s.Points.Count < 2) return false;
        var lc = Local(s, 0);
        var lr = Local(s, 1);
        if (Vector2.DistanceSquared(lc, lr) < 1e-6f) return false;

        var t = s.Transform;
        float uu = t.M11 * t.M11 + t.M21 * t.M21;
        float vv = t.M12 * t.M12 + t.M22 * t.M22;
        if (uu < 1e-8f || vv < 1e-8f) return false;
        float uv = t.M11 * t.M12 + t.M21 * t.M22;
        float scale = MathF.Sqrt(uu * vv);
        if (MathF.Abs(uv) > scale * 1e-3f) return false;                 // 两列不垂直 → 椭圆
        if (MathF.Abs(uu - vv) > MathF.Max(uu, vv) * 1e-3f) return false; // 两列不等长 → 椭圆

        center = Vector2.Transform(lc, t);
        var rim = Vector2.Transform(lr, t);
        radius = Vector2.Distance(center, rim);
        return radius > 1e-3f;
    }

    // =====================================================================
    //  四种几何关系
    // =====================================================================

    /// <summary>垂直：垂足模式（起点在线段外）与法线模式（起点在线段上）。</summary>
    private static void EvalPerpendicular(Vector2 p, Vector2 q, Vector2 start, Vector2 raw,
        float radiusCanvas, float logical, ref Candidate best)
    {
        var d = q - p;
        float len = d.Length();
        if (len < 1e-4f) return;
        var u = d / len;
        float onTol = 3f * logical;

        float sA = Vector2.Dot(start - p, u);
        var h = p + u * sA;
        float distA = Vector2.Distance(start, h);

        // ① 垂足模式：A 在线段外，H 落在 [P,Q] 或小范围延长段内，指针靠近 H。
        if (distA > onTol && sA >= -onTol && sA <= len + onTol)
        {
            float dev = Vector2.Distance(raw, h);
            if (dev <= radiusCanvas)
            {
                var cand = new Candidate
                {
                    Has = true, Dev = dev, Kind = ShapeRelationKind.PerpendicularFoot,
                    Snapped = h, RefA = p, RefB = q, Marker = h,
                    Dir1 = (start - h) / distA, Dir2 = u, HasRightAngle = true,
                };
                Consider(ref best, in cand);
            }
        }

        // ② 法线模式：A 落在参考线段上（到线段距离 ≤ 3 逻辑像素），画线方向与 PQ 成 90°±3.5°。
        var v = raw - start;
        float vLen = v.Length();
        if (vLen < 4f * logical) return;
        float sClamped = Math.Clamp(sA, 0f, len);
        float distToSeg = Vector2.Distance(start, p + u * sClamped);
        if (distToSeg > onTol) return;
        if (MathF.Abs(Vector2.Dot(u, v)) / vLen > SinPerpTol) return;

        var perp = new Vector2(-u.Y, u.X);
        float proj = Vector2.Dot(v, perp);
        if (MathF.Abs(proj) < 1e-3f) return;
        var snapped = start + perp * proj;
        float sign = proj >= 0f ? 1f : -1f;
        var normal = new Candidate
        {
            Has = true, Dev = Vector2.Distance(raw, snapped), Kind = ShapeRelationKind.PerpendicularNormal,
            Snapped = snapped, RefA = p, RefB = q, Marker = start,
            Dir1 = perp * sign, Dir2 = u, HasRightAngle = true,
        };
        Consider(ref best, in normal);
    }

    /// <summary>相切：圆外一点作双切线（切点 / 切线方向），以及圆上一点的切线方向。</summary>
    private static void EvalTangent(Vector2 c, float r, Vector2 start, Vector2 raw,
        float radiusCanvas, float logical, ref Candidate best)
    {
        var ac = start - c;
        float d = ac.Length();
        if (!(r > 1e-3f) || d < 1e-4f) return;
        float onTol = 3f * logical;
        var v = raw - start;
        float vLen = v.Length();

        // ① 起点在圆周上：方向垂直于半径（±3.5°）→ 锁到精确切线方向。
        if (MathF.Abs(d - r) <= onTol)
        {
            if (vLen < 4f * logical) return;
            var radial = ac / d;
            if (MathF.Abs(Vector2.Dot(v, radial)) / vLen > SinPerpTol) return;
            var tau = new Vector2(-radial.Y, radial.X);
            float along = Vector2.Dot(v, tau);
            if (MathF.Abs(along) < 1e-3f) return;
            var dir = tau * (along >= 0f ? 1f : -1f);
            var snapped = start + dir * MathF.Abs(along);
            var cand = new Candidate
            {
                Has = true, Dev = Vector2.Distance(raw, snapped), Kind = ShapeRelationKind.TangentOnCircle,
                Snapped = snapped, TangentPoint = start, CircleCenter = c, CircleRadius = r,
                Marker = start, Dir1 = -radial, Dir2 = dir, HasRightAngle = true,
            };
            Consider(ref best, in cand);
            return;
        }

        // ② 圆外一点（|AC| > R + 2 逻辑像素）：解析求两个切点。
        if (d <= r + 2f * logical) return;
        var e = ac / d;
        var n = new Vector2(-e.Y, e.X);
        float proj = r * r / d;
        float off = r * MathF.Sqrt(MathF.Max(0f, d * d - r * r)) / d;
        EvalOneTangent(c, r, start, raw, c + e * proj + n * off, radiusCanvas, logical, ref best);
        EvalOneTangent(c, r, start, raw, c + e * proj - n * off, radiusCanvas, logical, ref best);
    }

    private static void EvalOneTangent(Vector2 c, float r, Vector2 start, Vector2 raw, Vector2 t,
        float radiusCanvas, float logical, ref Candidate best)
    {
        float dev = Vector2.Distance(raw, t);
        var snapped = t;
        bool hit = dev <= radiusCanvas;

        if (!hit)
        {
            var v = raw - start;
            float vLen = v.Length();
            var ray = t - start;
            float rayLen = ray.Length();
            if (vLen < 4f * logical || rayLen < 1e-4f) return;
            float cos = Vector2.Dot(v, ray) / (vLen * rayLen);
            if (cos < CosTanDirTol) return;
            // 方向吸附只在光标靠近圆周附近生效，远处不抢用户的手。
            if (MathF.Abs(Vector2.Distance(raw, c) - r) > radiusCanvas) return;
            var u = ray / rayLen;
            float along = Vector2.Dot(v, u);
            if (along <= 0f) return;
            snapped = start + u * along;
            dev = Vector2.Distance(raw, snapped);
        }

        var cand = new Candidate
        {
            Has = true, Dev = dev, Kind = ShapeRelationKind.TangentExternal,
            Snapped = snapped, TangentPoint = t, CircleCenter = c, CircleRadius = r,
            HasRightAngle = false,
        };
        Consider(ref best, in cand);
    }

    /// <summary>共线延长：起点与参考线段端点重合，画线方向与 PQ 同向或反向（±3.5°）。</summary>
    private static void EvalCollinear(Vector2 p, Vector2 q, Vector2 start, Vector2 raw,
        float radiusCanvas, float logical, ref Candidate best)
    {
        var d = q - p;
        float len = d.Length();
        if (len < 1e-4f) return;
        float onTol = 3f * logical;
        if (Vector2.Distance(start, p) > onTol && Vector2.Distance(start, q) > onTol) return;

        var v = raw - start;
        float vLen = v.Length();
        if (vLen < 4f * logical) return;
        var u = d / len;
        float cross = MathF.Abs(u.X * v.Y - u.Y * v.X);
        if (cross / vLen > SinParallelTol) return;

        float along = Vector2.Dot(raw - p, u);
        var snapped = p + u * along;
        var cand = new Candidate
        {
            Has = true, Dev = Vector2.Distance(raw, snapped), Kind = ShapeRelationKind.Collinear,
            Snapped = snapped, RefA = p, RefB = q,
        };
        Consider(ref best, in cand);
    }

    /// <summary>平行：画线长度 ≥ 16 逻辑像素、方向与参考线段夹角 ≤ 3.5° 且非共线。</summary>
    private static void EvalParallel(Vector2 p, Vector2 q, Vector2 start, Vector2 raw,
        float radiusCanvas, float logical, ref Candidate best)
    {
        var d = q - p;
        float len = d.Length();
        if (len < 1e-4f) return;
        var v = raw - start;
        float vLen = v.Length();
        if (vLen < 16f * logical) return;

        var u = d / len;
        float cross = MathF.Abs(u.X * v.Y - u.Y * v.X);
        if (cross / vLen > SinParallelTol) return;

        // 非共线：起点离参考直线 ≤ 3 逻辑像素时属于共线情形，不按平行吸。
        float dx = start.X - p.X, dy = start.Y - p.Y;
        float distLine = MathF.Abs(u.X * dy - u.Y * dx);
        if (distLine <= 3f * logical) return;

        var snapped = start + u * Vector2.Dot(v, u);
        var cand = new Candidate
        {
            Has = true, Dev = Vector2.Distance(raw, snapped), Kind = ShapeRelationKind.Parallel,
            Snapped = snapped, RefA = p, RefB = q, RefMid = (p + q) * 0.5f,
        };
        Consider(ref best, in cand);
    }
}
