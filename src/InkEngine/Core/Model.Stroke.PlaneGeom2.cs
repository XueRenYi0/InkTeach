// [职责] 平面几何 2.0（三角形 / 圆）：纯解析几何（三边 / 三心 / 四线 / 两圆、切线 / 垂径 / 圆周角）、规整动作、辅助开关与手柄参数（复用 v47 既有字段 + FuncShowAreaRect schema 标记）。
// [测试] --unittest PlaneGeom2 / --conicpaneltest / --shapetest

using System;
using System.Numerics;

namespace InkEngine;

internal enum TriangleRegularizeKind
{
    Right,
    Isosceles,
    Equilateral,
}

/// <summary>三角形的纯解析几何结果（局部坐标；Valid=false 表示退化三角形，调用方直接跳过）。</summary>
internal struct TrianglePlaneGeometry
{
    public bool Valid;
    public Vector2 A, B, C;
    /// <summary>三边：a = BC（对角 A），b = CA（对角 B），c = AB（对角 C）。</summary>
    public float SideA, SideB, SideC;
    public float Area;
    public Vector2 Centroid;
    public Vector2 MidBC, MidCA, MidAB;
    /// <summary>三条高线的垂足（可能落在线段延长线上，见 FootOutside*）。</summary>
    public Vector2 FootA, FootB, FootC;
    /// <summary>垂足在对边上的投影参数（B + t·(C-B) 一类；越界 = 钝角需延长对边）。</summary>
    public float FootParamA, FootParamB, FootParamC;
    public bool FootOutsideA, FootOutsideB, FootOutsideC;
    public Vector2 Orthocenter;
    public Vector2 Circumcenter;
    public float Circumradius;
    public Vector2 Incenter;
    public float Inradius;
    /// <summary>三条内角平分线在对边上的落点。</summary>
    public Vector2 BisectorFootA, BisectorFootB, BisectorFootC;
    public float AngleADeg, AngleBDeg, AngleCDeg;
}

internal static class PlaneGeom2
{
    public const float MinTriangleArea = 0.5f;
    public const float MinCircleRadius = 0.5f;
    public const float RightAngleToleranceDegrees = 1f;

    // ---- 圆辅助几何常量（角度均为屏幕坐标：x 右、y 下，0° = 右，90° = 下）----
    public const float CircleChordDefaultRatio = 0.55f;
    public const float CircleChordMaxRatio = 0.85f;
    public const float CircleTangentDefaultDegrees = -45f;
    public const float CircleAngleSnapStepDegrees = 15f;
    public const float CircleAngleSnapToleranceDegrees = 5f;
    /// <summary>切线总长 1.8R（过 P 对称延伸，每侧 0.9R）。</summary>
    public const float CircleTangentHalfLengthFactor = 0.9f;
    public const float CircleInscribedDefaultDegrees = -90f;
    /// <summary>固定底弧两端 A / B 的屏幕角度：圆心角 ∠AOB = 100°（从 A 140° 到 B 40° 经过下方 90°）。</summary>
    public const float CircleInscribedBaseADeg = 140f;
    public const float CircleInscribedBaseBDeg = 40f;
    /// <summary>动点 P 限制在优弧上的安全内缩（避免与 A/B 重合导致角退化）。</summary>
    public const float CircleInscribedArcMarginDeg = 2f;

    public const float Deg2Rad = MathF.PI / 180f;
    public const float Rad2Deg = 180f / MathF.PI;

    // =====================================================================
    //  通用角度工具
    // =====================================================================

    public static float AngleDegrees(Vector2 u, Vector2 v)
    {
        float lu = u.Length(), lv = v.Length();
        if (lu < 1e-5f || lv < 1e-5f) return 0f;
        float cos = Math.Clamp(Vector2.Dot(u, v) / (lu * lv), -1f, 1f);
        return MathF.Acos(cos) * Rad2Deg;
    }

    public static bool IsRightAngleDegrees(float deg)
        => MathF.Abs(deg - 90f) <= RightAngleToleranceDegrees + 1e-4f;

    // =====================================================================
    //  三角形解析几何
    // =====================================================================

    public static TrianglePlaneGeometry TriangleGeometryOf(Stroke s)
    {
        if (s == null || s.Points.Count < 3) return default;
        return TriangleGeometryOf(new Vector2(s.Points[0].X, s.Points[0].Y),
                                 new Vector2(s.Points[1].X, s.Points[1].Y),
                                 new Vector2(s.Points[2].X, s.Points[2].Y));
    }

    public static TrianglePlaneGeometry TriangleGeometryOf(Vector2 a, Vector2 b, Vector2 c)
    {
        var g = new TrianglePlaneGeometry { A = a, B = b, C = c };
        float cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        g.Area = MathF.Abs(cross) * 0.5f;
        g.SideA = Vector2.Distance(b, c);
        g.SideB = Vector2.Distance(c, a);
        g.SideC = Vector2.Distance(a, b);
        if (!(g.Area > MinTriangleArea) || !(g.SideA > 1e-4f) || !(g.SideB > 1e-4f) || !(g.SideC > 1e-4f))
            return g;

        g.Valid = true;
        g.Centroid = (a + b + c) / 3f;
        g.MidBC = (b + c) * 0.5f;
        g.MidCA = (c + a) * 0.5f;
        g.MidAB = (a + b) * 0.5f;

        FootOf(a, b, c, out g.FootA, out g.FootParamA, out g.FootOutsideA);
        FootOf(b, c, a, out g.FootB, out g.FootParamB, out g.FootOutsideB);
        FootOf(c, a, b, out g.FootC, out g.FootParamC, out g.FootOutsideC);

        float d = 2f * (a.X * (b.Y - c.Y) + b.X * (c.Y - a.Y) + c.X * (a.Y - b.Y));
        if (MathF.Abs(d) > 1e-4f)
        {
            float a2 = a.LengthSquared(), b2 = b.LengthSquared(), c2 = c.LengthSquared();
            g.Circumcenter = new Vector2(
                (a2 * (b.Y - c.Y) + b2 * (c.Y - a.Y) + c2 * (a.Y - b.Y)) / d,
                (a2 * (c.X - b.X) + b2 * (a.X - c.X) + c2 * (b.X - a.X)) / d);
            g.Circumradius = Vector2.Distance(g.Circumcenter, a);
            g.Orthocenter = a + b + c - g.Circumcenter * 2f;
        }
        else
        {
            g.Circumcenter = g.Centroid;
            g.Orthocenter = g.Centroid;
        }

        float perimeter = g.SideA + g.SideB + g.SideC;
        g.Incenter = (a * g.SideA + b * g.SideB + c * g.SideC) / perimeter;
        g.Inradius = 2f * g.Area / perimeter;

        float ta = g.SideC / (g.SideB + g.SideC);
        float tb = g.SideA / (g.SideC + g.SideA);
        float tc = g.SideB / (g.SideA + g.SideB);
        g.BisectorFootA = b + (c - b) * ta;
        g.BisectorFootB = c + (a - c) * tb;
        g.BisectorFootC = a + (b - a) * tc;

        g.AngleADeg = AngleDegrees(b - a, c - a);
        g.AngleBDeg = AngleDegrees(a - b, c - b);
        g.AngleCDeg = AngleDegrees(a - c, b - c);
        return g;
    }

    private static void FootOf(Vector2 v, Vector2 p, Vector2 q, out Vector2 foot, out float t, out bool outside)
    {
        var e = q - p;
        float len2 = e.LengthSquared();
        if (len2 < 1e-8f) { foot = p; t = 0f; outside = true; return; }
        t = Vector2.Dot(v - p, e) / len2;
        foot = p + e * t;
        outside = t < -1e-4f || t > 1f + 1e-4f;
    }

    // =====================================================================
    //  三角形规整（底边 B/C 固定，保持位置与大致尺寸）
    // =====================================================================

    public static Vector2[] TriangleRegularizePoints(Vector2 a, Vector2 b, Vector2 c, TriangleRegularizeKind kind)
    {
        var g = TriangleGeometryOf(a, b, c);
        if (!g.Valid) return new[] { a, b, c };
        return kind switch
        {
            TriangleRegularizeKind.Isosceles => TriangleIsoscelesPoints(a, b, c),
            TriangleRegularizeKind.Equilateral => TriangleEquilateralPoints(a, b, c),
            _ => TriangleRightPoints(g),
        };
    }

    /// <summary>等腰：底边 BC 固定，顶角 A 落到底边中垂线上（高取原高，保持面积感）。</summary>
    private static Vector2[] TriangleIsoscelesPoints(Vector2 a, Vector2 b, Vector2 c)
    {
        var e = c - b;
        float len = e.Length();
        if (len < 1e-4f) return new[] { a, b, c };
        var n = new Vector2(-e.Y / len, e.X / len);
        var mid = (b + c) * 0.5f;
        float h = Vector2.Dot(a - mid, n);
        return new[] { mid + n * h, b, c };
    }

    /// <summary>等边：底边 BC 固定，顶角 A 落在中垂线上 √3/2·|BC| 处（取 A 原来所在一侧）。</summary>
    private static Vector2[] TriangleEquilateralPoints(Vector2 a, Vector2 b, Vector2 c)
    {
        var e = c - b;
        float len = e.Length();
        if (len < 1e-4f) return new[] { a, b, c };
        var n = new Vector2(-e.Y / len, e.X / len);
        var mid = (b + c) * 0.5f;
        if (Vector2.Dot(a - mid, n) < 0f) n = -n;
        float h = len * 0.8660254f;
        return new[] { mid + n * h, b, c };
    }

    /// <summary>直角三角形：选当前最接近 90° 的内角（平手优先顶角 A）规整为恰好 90°。</summary>
    private static Vector2[] TriangleRightPoints(TrianglePlaneGeometry g)
    {
        float da = MathF.Abs(g.AngleADeg - 90f);
        float db = MathF.Abs(g.AngleBDeg - 90f);
        float dc = MathF.Abs(g.AngleCDeg - 90f);
        if (da <= db && da <= dc) return RightAtA(g.A, g.B, g.C);
        if (db <= dc) return RightAtBase(g.A, g.B, g.C, atB: true);
        return RightAtBase(g.A, g.B, g.C, atB: false);
    }

    /// <summary>顶角 A = 90°：B/C 固定，A 落在以 BC 为直径的圆上（泰勒斯），横向位置尽量贴近原投影。</summary>
    private static Vector2[] RightAtA(Vector2 a, Vector2 b, Vector2 c)
    {
        var e = c - b;
        float len = e.Length();
        if (len < 1e-4f) return new[] { a, b, c };
        var n = new Vector2(-e.Y / len, e.X / len);
        if (Vector2.Dot(a - b, n) < 0f) n = -n;
        float t = Math.Clamp(Vector2.Dot(a - b, e) / (len * len), 0.2f, 0.8f);
        var foot = b + e * t;
        float h = len * MathF.Sqrt(t * (1f - t));
        return new[] { foot + n * h, b, c };
    }

    /// <summary>底角 B 或 C = 90°：底边固定，A 落到过该底角且垂直于底边的直线上（高度保持原值）。</summary>
    private static Vector2[] RightAtBase(Vector2 a, Vector2 b, Vector2 c, bool atB)
    {
        var pivot = atB ? b : c;
        var other = atB ? c : b;
        var e = other - pivot;
        float len = e.Length();
        if (len < 1e-4f) return new[] { a, b, c };
        var n = new Vector2(-e.Y / len, e.X / len);
        float h = Vector2.Dot(a - pivot, n);
        return new[] { pivot + n * h, b, c };
    }

    // =====================================================================
    //  圆解析几何
    // =====================================================================

    public static bool CircleGeometryOf(Stroke s, out Vector2 center, out float radius)
    {
        center = default;
        radius = 0f;
        if (s == null || s.Points.Count < 2) return false;
        center = new Vector2(s.Points[0].X, s.Points[0].Y);
        var rim = new Vector2(s.Points[1].X, s.Points[1].Y);
        radius = Vector2.Distance(center, rim);
        return radius >= MinCircleRadius;
    }

    public static Vector2 PointAt(Vector2 center, float radius, float angleRad)
        => center + new Vector2(MathF.Cos(angleRad), MathF.Sin(angleRad)) * radius;

    /// <summary>把角度规范到 (-π, π]。</summary>
    public static float NormalizeAngleRad(float rad)
    {
        if (!float.IsFinite(rad)) rad = 0f;
        while (rad > MathF.PI) rad -= MathF.Tau;
        while (rad <= -MathF.PI) rad += MathF.Tau;
        return rad;
    }

    /// <summary>切线切点角度吸附：落在 15° 倍数 ±5° 内就吸到该倍数（Alt 关闭吸附）。</summary>
    public static float SnapTangentAngleRad(float rad, bool snap)
    {
        rad = NormalizeAngleRad(rad);
        if (!snap) return rad;
        float deg = rad * Rad2Deg;
        float nearest = MathF.Round(deg / CircleAngleSnapStepDegrees) * CircleAngleSnapStepDegrees;
        if (MathF.Abs(deg - nearest) <= CircleAngleSnapToleranceDegrees)
            deg = nearest;
        return NormalizeAngleRad(deg * Deg2Rad);
    }

    public static float TangentAngleFromLocal(Stroke s, Vector2 local, bool snap)
    {
        if (!CircleGeometryOf(s, out var center, out _)) return CircleTangentDefaultDegrees * Deg2Rad;
        float rad = MathF.Atan2(local.Y - center.Y, local.X - center.X);
        return SnapTangentAngleRad(rad, snap);
    }

    public static float ChordRatioFromLocal(Stroke s, Vector2 local)
    {
        if (!CircleGeometryOf(s, out var center, out float radius)) return CircleChordDefaultRatio;
        float k = (local.Y - center.Y) / radius;
        return Math.Clamp(k, -CircleChordMaxRatio, CircleChordMaxRatio);
    }

    /// <summary>圆周角动点 P：限制在优弧（不经过下方底弧 AB）上，避免与 A/B 重合退化。</summary>
    public static float ClampInscribedAngleRad(float rad)
    {
        rad = NormalizeAngleRad(rad);
        float deg = rad * Rad2Deg;
        if (deg < 0f) deg += 360f;
        float lo = CircleInscribedBaseBDeg - CircleInscribedArcMarginDeg;   // 38°
        float hi = CircleInscribedBaseADeg + CircleInscribedArcMarginDeg;   // 142°
        if (deg > lo && deg < hi)
            deg = deg <= 90f ? hi : lo;
        return NormalizeAngleRad(deg * Deg2Rad);
    }

    public static float InscribedAngleFromLocal(Stroke s, Vector2 local)
    {
        if (!CircleGeometryOf(s, out var center, out _)) return CircleInscribedDefaultDegrees * Deg2Rad;
        float rad = MathF.Atan2(local.Y - center.Y, local.X - center.X);
        return ClampInscribedAngleRad(rad);
    }

    /// <summary>切点 P 与过 P 的切线两端（总长 1.8R 对称延伸）＋ 单位径向 / 切向。</summary>
    public static void CircleTangentLine(Stroke s, out Vector2 p, out Vector2 a, out Vector2 b,
                                         out Vector2 radial, out Vector2 tangent)
    {
        p = a = b = radial = tangent = default;
        if (!CircleGeometryOf(s, out var center, out float radius)) return;
        float theta = s.CircleTangentAngleRad;
        radial = new Vector2(MathF.Cos(theta), MathF.Sin(theta));
        tangent = new Vector2(-radial.Y, radial.X);
        p = center + radial * radius;
        float half = radius * CircleTangentHalfLengthFactor;
        a = p - tangent * half;
        b = p + tangent * half;
    }

    /// <summary>水平弦 AB（位置比 k 存 FuncParamB）＋ 弦中点 M 与弦心距 d、半弦长 L/2。</summary>
    public static void CircleChord(Stroke s, out Vector2 a, out Vector2 b, out Vector2 m,
                                   out float d, out float halfLength)
    {
        a = b = m = default;
        d = halfLength = 0f;
        if (!CircleGeometryOf(s, out var center, out float radius)) return;
        float k = s.CircleChordRatio;
        float y = center.Y + k * radius;
        d = MathF.Abs(k) * radius;
        halfLength = MathF.Sqrt(MathF.Max(0f, radius * radius - d * d));
        a = new Vector2(center.X - halfLength, y);
        b = new Vector2(center.X + halfLength, y);
        m = new Vector2(center.X, y);
    }

    /// <summary>圆周角演示：固定底弧 AB（下方）、动点 P（优弧）＋ 实时圆心角 / 圆周角度数。</summary>
    public static void CircleInscribed(Stroke s, out Vector2 a, out Vector2 b, out Vector2 p,
                                       out float centralDeg, out float inscribedDeg)
    {
        a = b = p = default;
        centralDeg = inscribedDeg = 0f;
        if (!CircleGeometryOf(s, out var center, out float radius)) return;
        float ra = CircleInscribedBaseADeg * Deg2Rad;
        float rb = CircleInscribedBaseBDeg * Deg2Rad;
        float rp = ClampInscribedAngleRad(s.CircleInscribedAngleRad);
        a = PointAt(center, radius, ra);
        b = PointAt(center, radius, rb);
        p = PointAt(center, radius, rp);
        centralDeg = AngleDegrees(a - center, b - center);
        inscribedDeg = AngleDegrees(a - p, b - p);
    }

    public static string FormatTangentAngle(float angleRad)
    {
        float deg = NormalizeAngleRad(angleRad) * Rad2Deg;
        int v = (int)MathF.Round(deg);
        if (v == 0) v = 0;
        return v.ToString(System.Globalization.CultureInfo.InvariantCulture) + "°";
    }
}

internal sealed partial class Stroke
{
    // =====================================================================
    //  平面几何 2.0（2026-12-26 P2 阶段 1）：三角形 / 圆统一上下文面板
    //
    //  持久化（沿用 v47 字节布局、不追加字节、不升 FormatVersion）：
    //    · FuncShowAreaRect  → **平面几何 2.0 schema 标记**（老 .inkb 三角形 / 圆恒为 false）：
    //                          旧存档读入时辅助开关一律视为关，保持原图 100% 干净；
    //                          首次编辑时 PreparePlaneGeom2Edit 清掉历史噪音位并打标。
    //    · ShowAsymptotes    → 三角形高线 / 圆 圆心与直径
    //    · FuncShowFormula   → 三角形外接圆 / 圆 切线
    //    · ParabolaShowDefinition → 三角形中线与重心 / 圆 弦与垂径
    //    · FuncShowInverse   → 三角形角平分线 / 圆 圆周角演示
    //    · FuncShowInterval  → 三角形内切圆
    //    · FocusTriangle     → 三角形边角标注
    //    · FuncParam         → 圆切点角度（弧度，NaN = -45°）
    //    · FuncParamB        → 圆弦位置比 k（y = O.y + kR，NaN = 0.55）
    //    · FuncParamC        → 圆圆周角动点角度（弧度，NaN = -90°）
    // =====================================================================

    public static bool IsPlaneGeom2Kind(StrokeKind kind)
        => kind is StrokeKind.Triangle or StrokeKind.Circle;

    /// <summary>哪些种类走四角等比缩放角柄（隐藏四边非等比拉伸）：立体几何 + 平面几何 2.0 三角形 / 圆。</summary>
    public static bool UsesCornerGrips(StrokeKind kind)
        => IsSolid2Kind(kind) || IsPlaneGeom2Kind(kind) || kind == StrokeKind.UnitCircle;

    /// <summary>平面几何 2.0 schema 标记（复用 FuncShowAreaRect 位；旧 .inkb 三角形 / 圆为 false）。</summary>
    public bool PlaneGeom2Schema => FuncShowAreaRect;

    public void MarkPlaneGeom2Schema() => FuncShowAreaRect = true;

    /// <summary>
    /// 首次编辑旧三角形 / 圆前的一次性清理（幂等）：历史 ShowAsymptotes 等噪音位归零、参数复位并打 schema 标记。
    /// 读盘不改写旧字段；默认渲染按 schema 门控，旧图不会凭空冒出辅助线。
    /// </summary>
    public void PreparePlaneGeom2Edit()
    {
        if (!IsPlaneGeom2Kind(Kind) || PlaneGeom2Schema) return;
        ShowAsymptotes = false;
        ParabolaShowDefinition = false;
        FuncShowFormula = false;
        FuncShowInverse = false;
        FuncShowInterval = false;
        FocusTriangle = false;
        FuncShowFourCompare = false;   // ShowVertexLabels 复用位：旧文件噪音归零
        FuncParam = float.NaN;
        FuncParamB = float.NaN;
        FuncParamC = float.NaN;
        FuncShowAreaRect = true;
        Revision++;
    }

    // ---- 三角形辅助开关（全部默认关）----

    public bool TriangleAltitudeOn => PlaneGeom2Schema && ShowAsymptotes;
    public bool TriangleCircumcircleOn => PlaneGeom2Schema && FuncShowFormula;
    public bool TriangleMedianOn => PlaneGeom2Schema && ParabolaShowDefinition;
    public bool TriangleBisectorOn => PlaneGeom2Schema && FuncShowInverse;
    public bool TriangleIncircleOn => PlaneGeom2Schema && FuncShowInterval;
    public bool TriangleAnnotateOn => PlaneGeom2Schema && FocusTriangle;

    public void SetTriangleAltitude(bool on) { PreparePlaneGeom2Edit(); SetShowAsymptotes(on); }
    public void SetTriangleCircumcircle(bool on) { PreparePlaneGeom2Edit(); SetFuncShowFormula(on); }
    public void SetTriangleMedian(bool on) { PreparePlaneGeom2Edit(); SetParabolaShowDefinition(on); }
    public void SetTriangleBisector(bool on) { PreparePlaneGeom2Edit(); SetFuncShowInverse(on); }
    public void SetTriangleIncircle(bool on) { PreparePlaneGeom2Edit(); SetFuncShowInterval(on); }
    public void SetTriangleAnnotate(bool on) { PreparePlaneGeom2Edit(); SetFocusTriangle(on); }

    /// <summary>三角形规整：返回新的三顶点（局部坐标）；退化三角形原样返回（动作无变更）。</summary>
    public Vector2[] TriangleRegularizePointsLocal(TriangleRegularizeKind kind)
    {
        if (Kind != StrokeKind.Triangle || Points.Count < 3)
            return null;
        return PlaneGeom2.TriangleRegularizePoints(
            new Vector2(Points[0].X, Points[0].Y),
            new Vector2(Points[1].X, Points[1].Y),
            new Vector2(Points[2].X, Points[2].Y),
            kind);
    }

    // ---- 圆辅助开关（全部默认关）----

    public bool CircleCenterDiameterOn => PlaneGeom2Schema && ShowAsymptotes;
    public bool CircleTangentOn => PlaneGeom2Schema && FuncShowFormula;
    public bool CircleChordOn => PlaneGeom2Schema && ParabolaShowDefinition;
    public bool CircleInscribedAngleOn => PlaneGeom2Schema && FuncShowInverse;

    public void SetCircleCenterDiameter(bool on) { PreparePlaneGeom2Edit(); SetShowAsymptotes(on); }
    public void SetCircleTangent(bool on) { PreparePlaneGeom2Edit(); SetFuncShowFormula(on); }
    public void SetCircleChord(bool on) { PreparePlaneGeom2Edit(); SetParabolaShowDefinition(on); }
    public void SetCircleInscribedAngle(bool on) { PreparePlaneGeom2Edit(); SetFuncShowInverse(on); }

    // ---- 圆手柄参数（复用 FuncParam / FuncParamB / FuncParamC）----

    public float CircleTangentAngleRad
        => PlaneGeom2.NormalizeAngleRad(float.IsFinite(FuncParam)
            ? FuncParam : PlaneGeom2.CircleTangentDefaultDegrees * PlaneGeom2.Deg2Rad);

    public void SetCircleTangentAngle(float rad)
    {
        PreparePlaneGeom2Edit();
        SetFuncParam(PlaneGeom2.NormalizeAngleRad(rad));
    }

    public float CircleChordRatio
        => float.IsFinite(FuncParamB)
            ? Math.Clamp(FuncParamB, -PlaneGeom2.CircleChordMaxRatio, PlaneGeom2.CircleChordMaxRatio)
            : PlaneGeom2.CircleChordDefaultRatio;

    public void SetCircleChordRatio(float ratio)
    {
        PreparePlaneGeom2Edit();
        SetFuncParamB(Math.Clamp(ratio, -PlaneGeom2.CircleChordMaxRatio, PlaneGeom2.CircleChordMaxRatio));
    }

    public float CircleInscribedAngleRad
        => PlaneGeom2.ClampInscribedAngleRad(float.IsFinite(FuncParamC)
            ? FuncParamC : PlaneGeom2.CircleInscribedDefaultDegrees * PlaneGeom2.Deg2Rad);

    public void SetCircleInscribedAngle(float rad)
    {
        PreparePlaneGeom2Edit();
        SetFuncParamC(PlaneGeom2.ClampInscribedAngleRad(rad));
    }

    // ---- 圆手柄位置（局部坐标；ShapeHandleLocal 与渲染共用）----

    public Vector2 CircleTangentPointLocal
        => PlaneGeom2.CircleGeometryOf(this, out var c, out float r)
            ? PlaneGeom2.PointAt(c, r, CircleTangentAngleRad) : ShapeCenterLocal;

    public Vector2 CircleChordMidHandleLocal
    {
        get
        {
            if (!PlaneGeom2.CircleGeometryOf(this, out var c, out float r)) return ShapeCenterLocal;
            return new Vector2(c.X, c.Y + CircleChordRatio * r);
        }
    }

    public Vector2 CircleInscribedPointLocal
        => PlaneGeom2.CircleGeometryOf(this, out var c, out float r)
            ? PlaneGeom2.PointAt(c, r, CircleInscribedAngleRad) : ShapeCenterLocal;

    // =====================================================================
    //  辅助几何局部外接（进脏区 / 擦除 / 导出 / 面板让位，不进选中框）
    // =====================================================================

    public RectF PlaneGeom2AuxBoundsLocal()
    {
        if (PreviewNoAux || PreviewSmooth) return RectF.Empty;
        if (!PlaneGeom2Schema && !ShowVertexLabels) return RectF.Empty;
        var r = RectF.Empty;
        if (ShowVertexLabels) VertexLabels.AddLocalBounds(this, ref r);
        if (Kind == StrokeKind.Triangle)
        {
            if (!TriangleAltitudeOn && !TriangleCircumcircleOn && !TriangleMedianOn
                && !TriangleBisectorOn && !TriangleIncircleOn && !TriangleAnnotateOn)
                return r.IsEmpty ? r : r.Inflate(18f);
            var g = PlaneGeom2.TriangleGeometryOf(this);
            if (!g.Valid) return r.IsEmpty ? r : r.Inflate(18f);
            r.Add(g.A.X, g.A.Y); r.Add(g.B.X, g.B.Y); r.Add(g.C.X, g.C.Y);
            if (TriangleAltitudeOn)
                { r.Add(g.FootA.X, g.FootA.Y); r.Add(g.FootB.X, g.FootB.Y); r.Add(g.FootC.X, g.FootC.Y); }
            if (TriangleCircumcircleOn)
            {
                r.Add(g.Circumcenter.X - g.Circumradius, g.Circumcenter.Y - g.Circumradius);
                r.Add(g.Circumcenter.X + g.Circumradius, g.Circumcenter.Y + g.Circumradius);
            }
            if (TriangleIncircleOn)
            {
                r.Add(g.Incenter.X - g.Inradius, g.Incenter.Y - g.Inradius);
                r.Add(g.Incenter.X + g.Inradius, g.Incenter.Y + g.Inradius);
            }
            return r.IsEmpty ? r : r.Inflate(18f);
        }
        if (Kind == StrokeKind.Circle)
        {
            if (!CircleCenterDiameterOn && !CircleTangentOn && !CircleChordOn && !CircleInscribedAngleOn)
                return r.IsEmpty ? r : r.Inflate(18f);
            if (!PlaneGeom2.CircleGeometryOf(this, out var c, out float radius))
                return r.IsEmpty ? r : r.Inflate(18f);
            if (CircleTangentOn)
            {
                PlaneGeom2.CircleTangentLine(this, out var p, out var a, out var b, out _, out _);
                r.Add(a.X, a.Y); r.Add(b.X, b.Y); r.Add(p.X, p.Y);
                return r.Inflate(26f);
            }
            // 圆心 / 直径 / 弦 / 圆周角都在圆内或圆上；圆本身已在 WorldInkBounds 里，这里只需标签余量。
            r.Add(c.X - radius, c.Y - radius);
            r.Add(c.X + radius, c.Y + radius);
            return r.Inflate(18f);
        }
        return r.IsEmpty ? r : r.Inflate(18f);
    }
}
