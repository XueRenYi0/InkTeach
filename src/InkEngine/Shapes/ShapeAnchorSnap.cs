// [职责] 图形绘制期的几何吸附锚点：已有图形的顶点 / 圆心 / 中点 / 原点。
// [测试] --unittest ShapeAnchorSnap

using System.Numerics;

namespace InkEngine;

/// <summary>吸附到的**是哪一种锚点**（只用于视觉反馈与近等距时的优先级）。</summary>
internal enum ShapeAnchorKind
{
    /// <summary>没吸到。</summary>
    None = 0,
    /// <summary>顶点 / 端点 / 焦点 / 立体图形的顶点。</summary>
    Vertex,
    /// <summary>圆心 / 中心 / 底心 / 顶心。</summary>
    Center,
    /// <summary>线段中点（最弱的一种：近等距时让位给顶点与中心）。</summary>
    Midpoint,
    /// <summary>坐标系 / 数轴 / 空间坐标系的原点。</summary>
    Origin,
}

/// <summary>
/// 画图形时"吸到已有图形的关键几何点"的**纯静态**实现（阶段 2，2026-11-25）。
///
/// 三条设计约束：
///   · **状态不挂在引擎上**（ADR-005 D3）：吸住的那个点放这里，引擎只管问、不管存；
///   · **零全表扫描**：候选走文档的空间网格（<see cref="InkDocument.QueryGrid"/>），
///     只看指针附近那一两个格子；
///   · **`Alt` = 完全自由**：开关在调用方（`Engine.ShapeTools`），这里只做几何。
///
/// 自检默认**不吸附**（<see cref="AllowInSelfCheck"/>）：旧 `--shapetest` 在已有图形附近
/// 画线时断言的是精确坐标，默认吸上去会把它弄红。要测吸附时由专项自检自己打开这一档。
/// </summary>
internal static class ShapeAnchorSnap
{
    /// <summary>现在是否吸在一个锚点上（渲染与脏区都读这一个开关）。</summary>
    internal static bool Active;

    /// <summary>吸住的那个点（**画布坐标**）。</summary>
    internal static Vector2 Point;

    /// <summary>吸住的是哪一种锚点。</summary>
    internal static ShapeAnchorKind Kind;

    /// <summary>自检里要不要也吸附（默认关，见类型注释）。</summary>
    internal static bool AllowInSelfCheck;

    /// <summary>吸附类型的极轻巧语义提示（高光环旁小字胶囊用）：顶点 / 中点 / 圆心 / 原点。</summary>
    internal static string LabelOf(ShapeAnchorKind kind) => kind switch
    {
        ShapeAnchorKind.Vertex => "顶点",
        ShapeAnchorKind.Midpoint => "中点",
        ShapeAnchorKind.Center => "圆心",
        ShapeAnchorKind.Origin => "原点",
        _ => "",
    };

    /// <summary>近等距判定的容差（**画布像素**）：差这么一点就算"一样近"，按种类优先级挑。</summary>
    private const float TieEpsilon = 0.75f;

    /// <summary>网格查询的输出缓冲（静态复用，绘制期每帧都调）。</summary>
    private static readonly List<Stroke> s_hits = new();

    /// <summary>单个对象的锚点缓冲（同样复用，避免每帧为每个候选分配）。</summary>
    private static readonly List<(Vector2 Pos, ShapeAnchorKind Kind)> s_anchors = new();

    /// <summary>
    /// 空间坐标系建系吸附得到的「三条自然棱方向」（画布单位向量，0..1 共三位）；
    /// 由 <see cref="TrySnapSpaceCoordOrigin"/> 在吸附到长方体底面角点或直棱柱底面顶点时给出，
    /// 引擎拖动预览时沿这三条方向延展三轴（状态不挂在引擎上，见 ADR-005 D3）。
    /// </summary>
    internal static bool SpaceAxesValid;
    internal static Vector2 SpaceAxisDirX;
    internal static Vector2 SpaceAxisDirY;
    internal static Vector2 SpaceAxisDirZ;

    /// <summary>抬笔 / 取消 / 切工具时立即清空（不清就会在屏幕上留一个环）。</summary>
    internal static void Clear()
    {
        Active = false;
        Point = default;
        Kind = ShapeAnchorKind.None;
        SpaceAxesValid = false;
        SpaceAxisDirX = default;
        SpaceAxisDirY = default;
        SpaceAxisDirZ = default;
        // 几何关系吸附与点锚点吸附共用同一套生命周期（抬笔 / 取消 / 切工具一起清）。
        ShapeRelationSnap.Clear();
    }

    /// <summary>
    /// 把"指针这个位置"吸到 `radiusCanvas` 内最近的锚点。
    /// 吸住时顺便把 <see cref="Active"/> / <see cref="Point"/> / <see cref="Kind"/> 写成本次结果；
    /// 没吸住（或调用方不该吸附）时清空状态并返回 false。
    /// </summary>
    internal static bool TrySnap(InkDocument doc, Stroke exclude, Vector2 raw,
                                 float radiusCanvas, out Vector2 snapped, out ShapeAnchorKind kind)
    {
        snapped = raw;
        kind = ShapeAnchorKind.None;
        if (doc == null || !(radiusCanvas > 0f))
        {
            Clear();
            return false;
        }

        var rect = RectF.Empty;
        rect.Add(raw.X - radiusCanvas, raw.Y - radiusCanvas);
        rect.Add(raw.X + radiusCanvas, raw.Y + radiusCanvas);

        doc.QueryGrid(rect, s_hits);
        float best = radiusCanvas;
        int bestRank = 0;
        bool found = false;
        for (int i = 0; i < s_hits.Count; i++)
        {
            var s = s_hits[i];
            if (ReferenceEquals(s, exclude) || s.HiddenForPairing) continue;
            s_anchors.Clear();
            CollectAnchors(s, s_anchors);
            for (int k = 0; k < s_anchors.Count; k++)
            {
                var (pos, kk) = s_anchors[k];
                float d = Vector2.Distance(pos, raw);
                if (d > radiusCanvas) continue;
                int rank = RankOf(kk);
                // 近等距时**不让中点抢走顶点/圆心/原点**（老师连两个顶点时更在意顶点）。
                bool better = !found
                              || d < best - TieEpsilon
                              || (d <= best + TieEpsilon && rank > bestRank);
                if (!better) continue;
                found = true;
                best = d;
                bestRank = rank;
                snapped = pos;
                kind = kk;
            }
        }

        if (!found)
        {
            Clear();
            return false;
        }
        Active = true;
        Point = snapped;
        Kind = kind;
        return true;
    }

    /// <summary>优先级：中点最弱（1），顶点 / 中心 / 原点同档（2）。</summary>
    private static int RankOf(ShapeAnchorKind k)
        => k == ShapeAnchorKind.Midpoint ? 1 : 2;

    /// <summary>
    /// 把一条对象的**几何关键点**（局部坐标 → 画布坐标）追加到 <paramref name="dst"/>。
    ///
    /// 覆盖面与"为什么不给自由笔迹"：
    ///   · 参数化图形给的是**它自己的定义元素**（角点 / 顶点 / 圆心 / 原点），不是采样点；
    ///   · 熔墨产物（<see cref="Stroke.ExactPolyline"/>）只给首尾两端——中间是采样点；
    ///   · 自由笔迹 / 图片 / 文本框 / 矢量图一律不给：它们没有"可对齐的几何点"。
    /// 具体分派见下面四个收集器（按"点的语义"分组，一组一个方法，好读也好改）。
    /// </summary>
    internal static void CollectAnchors(Stroke s, List<(Vector2 Pos, ShapeAnchorKind Kind)> dst)
    {
        if (s == null || dst == null || s.HiddenForPairing) return;
        int n = s.Points.Count;
        if (n == 0) return;

        var t = s.Transform;
        // 熔墨出来的精确折线：首尾是真几何，中间是采样点。
        if (s.ExactPolyline)
        {
            Add(dst, t, Local(s, 0), ShapeAnchorKind.Vertex);
            if (n >= 2) Add(dst, t, Local(s, n - 1), ShapeAnchorKind.Vertex);
            return;
        }

        if (CollectPolylineAnchors(s, dst, t, n)) return;
        if (CollectFrameAnchors(s, dst, t, n)) return;
        if (CollectSolidAnchors(s, dst, t, n)) return;
        // 其余（自由笔迹 / 图片 / 文本框 / 矢量图 / 星形……）没有"可对齐的几何点"，跳过。
    }

    /// <summary>追加一个锚点（局部 → 画布）。</summary>
    private static void Add(List<(Vector2 Pos, ShapeAnchorKind Kind)> dst, Matrix3x2 t,
                            Vector2 local, ShapeAnchorKind kind)
        => dst.Add((Vector2.Transform(local, t), kind));

    /// <summary>第 i 个控制点（局部坐标）。</summary>
    private static Vector2 Local(Stroke s, int i) => new(s.Points[i].X, s.Points[i].Y);

    /// <summary>一条线两个端点那一族：直线 / 箭头（＋中点）。</summary>
    private static bool CollectPolylineAnchors(
        Stroke s, List<(Vector2 Pos, ShapeAnchorKind Kind)> dst, Matrix3x2 t, int n)
    {
        switch (s.Kind)
        {
            case StrokeKind.Line:
            case StrokeKind.Arrow:
                if (n < 2) return true;
                {
                    var a = Local(s, 0);
                    var b = Local(s, n - 1);
                    Add(dst, t, a, ShapeAnchorKind.Vertex);
                    Add(dst, t, b, ShapeAnchorKind.Vertex);
                    Add(dst, t, (a + b) * 0.5f, ShapeAnchorKind.Midpoint);
                }
                return true;
            case StrokeKind.NumberLine:
            case StrokeKind.SpaceCoordinate:
                Add(dst, t, Local(s, 0), ShapeAnchorKind.Origin);
                return true;
            default:
                return false;
        }
    }

    /// <summary>"外框定形"那一族：矩形给四角＋中心，圆 / 椭圆给中心，坐标系给原点。</summary>
    private static bool CollectFrameAnchors(
        Stroke s, List<(Vector2 Pos, ShapeAnchorKind Kind)> dst, Matrix3x2 t, int n)
    {
        switch (s.Kind)
        {
            case StrokeKind.Rectangle:
                if (n < 2) return true;
                {
                    var a = Local(s, 0);
                    var b = Local(s, 1);
                    Add(dst, t, new Vector2(a.X, a.Y), ShapeAnchorKind.Vertex);
                    Add(dst, t, new Vector2(b.X, a.Y), ShapeAnchorKind.Vertex);
                    Add(dst, t, new Vector2(b.X, b.Y), ShapeAnchorKind.Vertex);
                    Add(dst, t, new Vector2(a.X, b.Y), ShapeAnchorKind.Vertex);
                    Add(dst, t, (a + b) * 0.5f, ShapeAnchorKind.Center);
                }
                return true;

            case StrokeKind.Circle:
            case StrokeKind.UnitCircle:
            case StrokeKind.Ellipse:
                Add(dst, t, s.ShapeCenterLocal, ShapeAnchorKind.Center);
                return true;

            case StrokeKind.ConicEllipse:
                Add(dst, t, s.ShapeCenterLocal, ShapeAnchorKind.Center);
                {
                    var (f1, f2) = s.ConicEllipseFociLocal();
                    Add(dst, t, f1, ShapeAnchorKind.Vertex);
                    Add(dst, t, f2, ShapeAnchorKind.Vertex);
                }
                return true;

            // 三件试点同一口径（2026-12-23）：中心/顶点 + 焦点都作为可吸附的几何关键点，
            // 画新图形时能直接连到双曲线中心/焦点、抛物线顶点/焦点上。
            case StrokeKind.Hyperbola:
                if (n < 2) return true;
                Add(dst, t, s.CurvePointLocal(0), ShapeAnchorKind.Center);
                {
                    var (hf1, hf2) = s.HyperbolaFociLocal();
                    Add(dst, t, hf1, ShapeAnchorKind.Vertex);
                    Add(dst, t, hf2, ShapeAnchorKind.Vertex);
                }
                return true;

            case StrokeKind.Parabola:
                if (n < 2) return true;
                Add(dst, t, s.CurvePointLocal(0), ShapeAnchorKind.Vertex);
                Add(dst, t, s.ParabolaFocusLocal(), ShapeAnchorKind.Vertex);
                return true;

            case StrokeKind.Coordinate:
                if (n >= 3) Add(dst, t, s.AxisOriginLocal(), ShapeAnchorKind.Origin);
                return true;

            case StrokeKind.Reciprocal:
            case StrokeKind.Exponential:
            case StrokeKind.Logarithmic:
            case StrokeKind.PowerFunc:
            case StrokeKind.Linear:
            case StrokeKind.Quadratic:
            case StrokeKind.CubicFunc:
            case StrokeKind.CheckFunc:
            case StrokeKind.NormalDist:
            case StrokeKind.CustomFunc:
                if (n >= 1) Add(dst, t, ElemFuncGeometry.OriginLocal(s), ShapeAnchorKind.Origin);
                return true;

            default:
                return false;
        }
    }

    /// <summary>多边形 / 立体那一族：各顶点 ＋ 中心（旋转体在 <see cref="CollectRevolutionAnchors"/>）。</summary>
    private static bool CollectSolidAnchors(
        Stroke s, List<(Vector2 Pos, ShapeAnchorKind Kind)> dst, Matrix3x2 t, int n)
    {
        switch (s.Kind)
        {
            case StrokeKind.Triangle:
                for (int i = 0; i < 3 && i < n; i++) Add(dst, t, Local(s, i), ShapeAnchorKind.Vertex);
                return true;

            case StrokeKind.Parallelogram:
                for (int i = 0; i < 3 && i < n; i++) Add(dst, t, Local(s, i), ShapeAnchorKind.Vertex);
                if (n >= 3) Add(dst, t, s.ParallelogramFourthLocal(), ShapeAnchorKind.Vertex);
                return true;

            case StrokeKind.Trapezoid:
                for (int i = 0; i < 4 && i < n; i++) Add(dst, t, Local(s, i), ShapeAnchorKind.Vertex);
                return true;

            case StrokeKind.Sector:
                Add(dst, t, Local(s, 0), ShapeAnchorKind.Center);
                if (n >= 2) Add(dst, t, Local(s, 1), ShapeAnchorKind.Vertex);
                if (n >= 3) Add(dst, t, Local(s, 2), ShapeAnchorKind.Vertex);
                return true;

            case StrokeKind.Cuboid:
                if (n < 2) return true;
                if (n >= 3)
                {
                    // 2026-12-25：长方体 8 个顶点 + 12 条棱中点全部可吸附（画辅助线直接吸）。
                    var verts = s.CuboidVerticesLocal();
                    for (int i = 0; i < verts.Length; i++)
                        Add(dst, t, verts[i], ShapeAnchorKind.Vertex);
                    var mids = s.CuboidEdgeMidpointsLocal();
                    for (int i = 0; i < mids.Length; i++)
                        Add(dst, t, mids[i], ShapeAnchorKind.Midpoint);
                    Add(dst, t, s.CuboidBodyCenterLocal(), ShapeAnchorKind.Center);
                }
                else
                {
                    var (x0, y0, x1, y1) = s.CuboidFrontLocal();
                    Add(dst, t, new Vector2(x0, y0), ShapeAnchorKind.Vertex);
                    Add(dst, t, new Vector2(x1, y0), ShapeAnchorKind.Vertex);
                    Add(dst, t, new Vector2(x1, y1), ShapeAnchorKind.Vertex);
                    Add(dst, t, new Vector2(x0, y1), ShapeAnchorKind.Vertex);
                    Add(dst, t, new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f),
                        ShapeAnchorKind.Center);
                }
                return true;

            case StrokeKind.Tetrahedron:
                for (int i = 0; i < 3 && i < n; i++) Add(dst, t, Local(s, i), ShapeAnchorKind.Vertex);
                if (n >= 4) Add(dst, t, s.TetraApexLocal(), ShapeAnchorKind.Vertex);
                return true;

            default:
                break;
        }

        if (CollectRevolutionAnchors(s, dst, t)) return true;
        // 棱柱 / 棱锥 / 棱台：底面中心 ＋ 底面顶点、顶面顶点（棱柱 / 棱台）、
        // 全部底棱 / 侧棱中点（按 Vertex / Midpoint 优先级，方便虚线连空间辅助线）。
        if (Stroke.IsPrismFamily(s.Kind))
        {
            Add(dst, t, s.PrismBaseCenterLocal(), ShapeAnchorKind.Center);
            if (s.Points.Count >= 2)
            {
                var b = s.PrismBaseLocal();
                int sides = b.Length;
                for (int i = 0; i < sides; i++)
                    Add(dst, t, b[i], ShapeAnchorKind.Vertex);
                for (int i = 0; i < sides; i++)
                    Add(dst, t, (b[i] + b[(i + 1) % sides]) * 0.5f, ShapeAnchorKind.Midpoint);
                if (s.Points.Count >= 3)
                {
                    if (s.Kind == StrokeKind.Pyramid)
                    {
                        var apex = s.PrismApexLocal();
                        Add(dst, t, apex, ShapeAnchorKind.Vertex);
                        for (int i = 0; i < sides; i++)
                            Add(dst, t, (b[i] + apex) * 0.5f, ShapeAnchorKind.Midpoint);
                    }
                    else
                    {
                        var top = s.PrismTopLocal();
                        for (int i = 0; i < sides; i++)
                            Add(dst, t, top[i], ShapeAnchorKind.Vertex);
                        for (int i = 0; i < sides; i++)
                            Add(dst, t, (b[i] + top[i]) * 0.5f, ShapeAnchorKind.Midpoint);
                        // 保留旧的「顶心」锚点（老行为），并给顶心按 Vertex 档。
                        Add(dst, t, s.PrismApexLocal(), ShapeAnchorKind.Vertex);
                    }
                }
            }
            return true;
        }
        return false;
    }

    /// <summary>
    /// 空间直角坐标系**建系吸附**（2026-12-25 P1 阶段 2）：
    /// 落笔靠近长方体 / 棱柱 / 棱锥 / 棱台 / 圆柱 / 圆锥的底面顶点或底面中心时，
    /// 把原点吸到该点；若吸在长方体底面角点（尤其经典背面左下顶点 D）或直棱柱底面顶点上，
    /// 顺带提取三条自然棱方向（x 朝斜前下方、y 水平向右、z 竖直向上，右手系视角），
    /// 供拖动时沿棱方向延展三轴。只走局部网格查询 + 静态缓冲，不扫全表、不分配集合。
    /// </summary>
    internal static bool TrySnapSpaceCoordOrigin(InkDocument doc, Stroke exclude, Vector2 raw,
        float radiusCanvas, out Vector2 origin, out Vector2 dirX, out Vector2 dirY, out Vector2 dirZ,
        out bool hasAxes)
    {
        origin = raw;
        dirX = Stroke.SpaceCoordStandard135XDir;
        dirY = Stroke.SpaceCoordStandard135YDir;
        dirZ = Stroke.SpaceCoordStandard135ZDir;
        hasAxes = false;
        if (doc == null || !(radiusCanvas > 0f)) return false;

        var rect = RectF.Empty;
        rect.Add(raw.X - radiusCanvas, raw.Y - radiusCanvas);
        rect.Add(raw.X + radiusCanvas, raw.Y + radiusCanvas);
        doc.QueryGrid(rect, s_hits);

        bool found = false;
        float best = radiusCanvas;
        int bestRank = 0;
        Vector2 bestPos = raw;
        Stroke bestStroke = null;
        Vector2 bestLocal = default;
        int bestVertex = -1;

        for (int i = 0; i < s_hits.Count; i++)
        {
            var s = s_hits[i];
            if (s == null || ReferenceEquals(s, exclude) || s.HiddenForPairing) continue;
            var t = s.Transform;
            switch (s.Kind)
            {
                case StrokeKind.Cuboid:
                    if (s.Points.Count >= 3)
                    {
                        var v = s.CuboidVerticesLocal();
                        ConsiderSpaceSnap(s, t, v[2], ShapeAnchorKind.Vertex, 0, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                        ConsiderSpaceSnap(s, t, v[3], ShapeAnchorKind.Vertex, 1, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                        ConsiderSpaceSnap(s, t, v[6], ShapeAnchorKind.Vertex, 2, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                        ConsiderSpaceSnap(s, t, v[7], ShapeAnchorKind.Vertex, 3, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                        ConsiderSpaceSnap(s, t, (v[3] + v[6]) * 0.5f, ShapeAnchorKind.Center, -1, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                    }
                    else if (s.Points.Count >= 2)
                    {
                        var (x0, y0, x1, y1) = s.CuboidFrontLocal();
                        ConsiderSpaceSnap(s, t, new Vector2(x1, y1), ShapeAnchorKind.Vertex, 0, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                        ConsiderSpaceSnap(s, t, new Vector2(x0, y1), ShapeAnchorKind.Vertex, 1, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                        ConsiderSpaceSnap(s, t, new Vector2((x0 + x1) * 0.5f, y1), ShapeAnchorKind.Center, -1, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                    }
                    break;
                case StrokeKind.Prism:
                case StrokeKind.Pyramid:
                case StrokeKind.Frustum:
                    if (s.Points.Count < 2) break;
                    {
                        var b = s.PrismBaseLocal();
                        for (int k = 0; k < b.Length; k++)
                            ConsiderSpaceSnap(s, t, b[k], ShapeAnchorKind.Vertex, k, raw, radiusCanvas,
                                ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                        ConsiderSpaceSnap(s, t, s.PrismBaseCenterLocal(), ShapeAnchorKind.Center, -1, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                    }
                    break;
                case StrokeKind.Cylinder:
                case StrokeKind.Cone:
                    if (s.Points.Count < 2) break;
                    {
                        var (cx, _, bottomCy, _, _) = s.SolidEllipsesLocal();
                        ConsiderSpaceSnap(s, t, new Vector2(cx, bottomCy), ShapeAnchorKind.Center, -1, raw, radiusCanvas,
                            ref found, ref best, ref bestRank, ref bestPos, ref bestStroke, ref bestLocal, ref bestVertex);
                    }
                    break;
            }
        }

        if (!found) return false;
        origin = bestPos;
        if (bestStroke != null && bestVertex >= 0)
        {
            if (bestStroke.Kind == StrokeKind.Cuboid)
                hasAxes = TryBuildCuboidSpaceAxes(bestStroke, out dirX, out dirY, out dirZ);
            else if (bestStroke.Kind == StrokeKind.Prism)
                hasAxes = TryBuildPrismSpaceAxes(bestStroke, bestVertex, out dirX, out dirY, out dirZ);
        }
        return true;
    }

    private static void ConsiderSpaceSnap(
        Stroke s, in Matrix3x2 t, Vector2 localPos, ShapeAnchorKind kind, int vertexIndex,
        Vector2 raw, float radiusCanvas, ref bool found, ref float best, ref int bestRank,
        ref Vector2 bestPos, ref Stroke bestStroke, ref Vector2 bestLocal, ref int bestVertex)
    {
        var pos = Vector2.Transform(localPos, t);
        float d = Vector2.Distance(pos, raw);
        if (d > radiusCanvas) return;
        int rank = kind == ShapeAnchorKind.Vertex ? 2 : 1;
        bool better = !found || d < best - TieEpsilon
                      || (d <= best + TieEpsilon && rank > bestRank)
                      || (d <= best + TieEpsilon && rank == bestRank && d < best);
        if (!better) return;
        found = true;
        best = d;
        bestRank = rank;
        bestPos = pos;
        bestStroke = s;
        bestLocal = localPos;
        bestVertex = vertexIndex;
    }

    private static bool TryBuildCuboidSpaceAxes(Stroke s, out Vector2 dx, out Vector2 dy, out Vector2 dz)
    {
        dx = Stroke.SpaceCoordStandard135XDir;
        dy = Stroke.SpaceCoordStandard135YDir;
        dz = Stroke.SpaceCoordStandard135ZDir;
        if (s == null || s.Kind != StrokeKind.Cuboid || s.Points.Count < 3) return false;
        var v = s.CuboidVerticesLocal();
        Vector2 front = v[3] - v[7];   // 斜前下方（背面左下 D → 正面左下）
        Vector2 right = v[2] - v[3];   // 水平向右
        Vector2 up = v[0] - v[3];      // 竖直向上
        return TryTransformSpaceDirs(s.Transform, front, right, up, out dx, out dy, out dz);
    }

    private static bool TryBuildPrismSpaceAxes(Stroke s, int vertexIndex,
        out Vector2 dx, out Vector2 dy, out Vector2 dz)
    {
        dx = Stroke.SpaceCoordStandard135XDir;
        dy = Stroke.SpaceCoordStandard135YDir;
        dz = Stroke.SpaceCoordStandard135ZDir;
        if (s == null || s.Kind != StrokeKind.Prism || s.Points.Count < 3) return false;
        var lat = s.PrismLateralLocal();
        // 仅直棱柱（侧棱竖直向上）：拖歪的斜棱柱不强行套三条自然棱方向。
        if (!(lat.Y < -1e-3f) || MathF.Abs(lat.X) > MathF.Max(1e-3f, MathF.Abs(lat.Y) * 0.08f))
            return false;
        var b = s.PrismBaseLocal();
        int n = b.Length;
        if (vertexIndex < 0 || vertexIndex >= n) return false;
        var p = b[vertexIndex];
        Vector2 eNext = b[(vertexIndex + 1) % n] - p;
        Vector2 ePrev = b[(vertexIndex + n - 1) % n] - p;
        if (eNext.LengthSquared() < 1e-8f || ePrev.LengthSquared() < 1e-8f) return false;
        Vector2 yLocal, xLocal;
        if (MathF.Abs(eNext.Y) <= MathF.Abs(ePrev.Y)) { yLocal = eNext; xLocal = ePrev; }
        else { yLocal = ePrev; xLocal = eNext; }
        // y 朝水平向右（局部 +x）；x 朝斜前下方（屏幕左下，局部 (-1,+1) 方向）。
        if (yLocal.X < 0f || (MathF.Abs(yLocal.X) < 1e-4f && yLocal.Y > 0f)) yLocal = -yLocal;
        if (-xLocal.X + xLocal.Y < 0f) xLocal = -xLocal;
        return TryTransformSpaceDirs(s.Transform, xLocal, yLocal, lat, out dx, out dy, out dz);
    }

    private static bool TryTransformSpaceDirs(Matrix3x2 t, Vector2 xLocal, Vector2 yLocal, Vector2 zLocal,
        out Vector2 dx, out Vector2 dy, out Vector2 dz)
    {
        dx = Vector2.Normalize(Vector2.TransformNormal(xLocal, t));
        dy = Vector2.Normalize(Vector2.TransformNormal(yLocal, t));
        dz = Vector2.Normalize(Vector2.TransformNormal(zLocal, t));
        return IsFiniteDir(dx) && IsFiniteDir(dy) && IsFiniteDir(dz);
    }

    private static bool IsFiniteDir(Vector2 v)
        => float.IsFinite(v.X) && float.IsFinite(v.Y) && v.LengthSquared() > 0.5f;

    /// <summary>
    /// 同坐标系原点吸附（初等函数）：扫描当前页已有初等函数 / 圆锥曲线 / 坐标系对象的画布原点，
    /// 返回距离阈值内最近的那个原点及它的参考格距（画布单位）。阈值由调用方传（通常 16 * DpiScale）。
    /// </summary>
    internal static bool TrySnapElemFuncOrigin(InkDocument doc, Stroke exclude, Vector2 canvasPos,
        float thresholdCanvas, out Vector2 snappedOrigin, out float matchedGridUnit)
    {
        snappedOrigin = canvasPos;
        matchedGridUnit = 0f;
        if (doc == null || !(thresholdCanvas > 0f)) return false;
        var rect = RectF.Empty;
        rect.Add(canvasPos.X - thresholdCanvas, canvasPos.Y - thresholdCanvas);
        rect.Add(canvasPos.X + thresholdCanvas, canvasPos.Y + thresholdCanvas);
        doc.QueryGrid(rect, s_hits);
        float best = thresholdCanvas;
        bool found = false;
        for (int i = 0; i < s_hits.Count; i++)
        {
            var s = s_hits[i];
            if (s == null || ReferenceEquals(s, exclude) || s.HiddenForPairing) continue;
            Vector2 originLocal;
            float gridLocal;
            if (ElemFuncGeometry.IsElemFuncKind(s.Kind) && s.Points.Count >= 2)
            {
                originLocal = ElemFuncGeometry.OriginLocal(s);
                gridLocal = ConicAuxGeometry.GridStepLocal(s);
            }
            else if (ConicAuxGeometry.IsPilot(s) && s.Points.Count >= 2)
            {
                originLocal = ConicAuxGeometry.OriginLocal(s);
                gridLocal = ConicAuxGeometry.GridStepLocal(s);
            }
            else if (s.Kind == StrokeKind.Coordinate && s.Points.Count >= 3)
            {
                originLocal = s.AxisOriginLocal();
                gridLocal = s.AxisGridStepLocal();
            }
            else continue;
            var origin = Vector2.Transform(originLocal, s.Transform);
            float d = Vector2.Distance(origin, canvasPos);
            if (d > thresholdCanvas || (found && d >= best)) continue;
            float scale = 1f;
            if (!s.Transform.IsIdentity)
            {
                float det = s.Transform.M11 * s.Transform.M22 - s.Transform.M12 * s.Transform.M21;
                float sc = MathF.Sqrt(MathF.Abs(det));
                if (sc > 1e-4f) scale = sc;
            }
            found = true;
            best = d;
            snappedOrigin = origin;
            matchedGridUnit = gridLocal * scale;
        }
        if (!found)
        {
            snappedOrigin = canvasPos;
            matchedGridUnit = 0f;
        }
        return found;
    }

    /// <summary>旋转体那一族：球给球心，圆柱 / 圆锥 / 圆台给上下底心与顶点。</summary>
    private static bool CollectRevolutionAnchors(
        Stroke s, List<(Vector2 Pos, ShapeAnchorKind Kind)> dst, Matrix3x2 t)
    {
        switch (s.Kind)
        {
            case StrokeKind.Sphere:
                Add(dst, t, s.SphereLocal().Center, ShapeAnchorKind.Center);
                return true;

            case StrokeKind.Cylinder:
                {
                    var (cx, topCy, bottomCy, _, _) = s.SolidEllipsesLocal();
                    Add(dst, t, new Vector2(cx, topCy), ShapeAnchorKind.Center);
                    Add(dst, t, new Vector2(cx, bottomCy), ShapeAnchorKind.Center);
                }
                return true;

            case StrokeKind.Cone:
                {
                    var (cx, _, bottomCy, _, _) = s.SolidEllipsesLocal();
                    Add(dst, t, new Vector2(cx, bottomCy), ShapeAnchorKind.Center);
                    Add(dst, t, s.ConeApexLocal(), ShapeAnchorKind.Vertex);
                }
                return true;

            case StrokeKind.ConeFrustum:
                {
                    var (cx, _, bottomCy, _, _) = s.SolidEllipsesLocal();
                    var (top, _, _) = s.ConeFrustumTopLocal();
                    Add(dst, t, new Vector2(cx, bottomCy), ShapeAnchorKind.Center);
                    Add(dst, t, top, ShapeAnchorKind.Center);
                }
                return true;

            default:
                return false;
        }
    }
}
