// [职责] 圆锥曲线（焦点椭圆 / 双曲线 / 抛物线）「焦点弦 / 中点弦」纯解析几何：过焦点作倾角 θ 的直线、求两交点 A/B 与中点 M、倾角吸附与安全裁剪。
// [测试] --unittest FocalChord / --conicpaneltest

using System.Globalization;
using System.Numerics;

namespace InkEngine;

/// <summary>焦点弦一次求解的结果（全部局部坐标）。<see cref="Valid"/> = false 时其余字段无意义。</summary>
internal struct FocalChordGeometry
{
    public bool Valid;
    public Vector2 Focus;
    public Vector2 A;
    public Vector2 B;
    /// <summary>弦中点 M = (A + B) / 2。</summary>
    public Vector2 Mid;
    /// <summary>中心 O（椭圆 / 双曲线）；抛物线没有中心，<see cref="HasCenter"/> = false。</summary>
    public Vector2 Center;
    public bool HasCenter;
    /// <summary>主方向（椭圆长轴正端 / 双曲线实轴正端 / 抛物线开口方向），单位向量。</summary>
    public Vector2 AxisDir;
    /// <summary>焦点弦所在直线的单位方向向量。</summary>
    public Vector2 Direction;
    /// <summary>实际使用的倾斜角（度，从主方向逆时针量，[0°, 180°)）。</summary>
    public float AngleDeg;
    public float Length;
}

/// <summary>
/// 圆锥曲线「焦点弦 / 中点弦」解析几何核心（纯函数，无状态、无分配）：
///   · 焦点椭圆：任意倾角恒有两个交点（焦点在椭圆内）；
///   · 双曲线：直线与渐近线平行时跳过（无焦点弦），否则解析求两交点（支持同支 / 异支）；
///   · 抛物线：直线不平行对称轴时恒有两个交点，接近平行对称轴时安全跳过 / 由拖动手柄夹避；
/// 所有结果都带安全长度裁剪，避免趋近渐近线 / 对称轴时端点飞出画布。
/// </summary>
internal static class ConicFocalChord
{
    public const float DefaultAngleDeg = 60f;

    /// <summary>倾角手柄吸附档（通径 = 90°；不含 0°/180° 避免抛物线平行对称轴）。</summary>
    public static readonly float[] SnapAnglesDeg = { 30f, 45f, 60f, 90f, 120f, 135f, 150f };

    /// <summary>吸附容差（度）。</summary>
    public const float SnapToleranceDeg = 4f;

    /// <summary>抛物线拖动手柄时离对称轴的最小倾角（度）：夹避「近水平」导致远端点飞出画布。</summary>
    public const float ParabolaMinAngleDeg = 8f;

    /// <summary>倾角点是否接近 «通径» 档（90°），用于读数附注。</summary>
    public const float LatusRectumAngleDeg = 90f;

    public static bool IsConicKind(Stroke s) => s != null
        && s.Kind is StrokeKind.ConicEllipse or StrokeKind.Hyperbola or StrokeKind.Parabola;

    /// <summary>把角度折进 [0°, 180°)（直线倾斜角口径；非有限值回默认 60°）。</summary>
    public static float FoldAngle(float deg)
    {
        if (!float.IsFinite(deg)) return DefaultAngleDeg;
        deg %= 180f;
        if (deg < 0f) deg += 180f;
        if (deg == 0f) deg = 0f;
        return deg;
    }

    /// <summary>对象当前生效的焦点弦倾角（度）：FuncParam = NaN 时默认 60°。</summary>
    public static float AngleDegOf(Stroke s)
        => s != null && float.IsFinite(s.FuncParam) ? FoldAngle(s.FuncParam) : DefaultAngleDeg;

    public static string FormatReadout(float deg)
    {
        float d = float.IsFinite(deg) ? FoldAngle(deg) : DefaultAngleDeg;
        float rounded = MathF.Round(d);
        string head = "倾角 " + rounded.ToString("F0", CultureInfo.InvariantCulture) + "°";
        return MathF.Abs(rounded - LatusRectumAngleDeg) < 0.01f ? head + " (通径)" : head;
    }

    /// <summary>最近吸附档；返回吸附后的角度。</summary>
    public static float SnapAngle(float deg, bool noSnap, out bool snapped)
    {
        float folded = FoldAngle(deg);
        snapped = false;
        if (noSnap) return folded;
        float best = folded;
        float bestD = SnapToleranceDeg + 1e-4f;
        for (int i = 0; i < SnapAnglesDeg.Length; i++)
        {
            float target = SnapAnglesDeg[i];
            float d = MathF.Abs(folded - target);
            d = MathF.Min(d, 180f - d);
            if (d < bestD)
            {
                bestD = d;
                best = target;
            }
        }
        if (bestD <= SnapToleranceDeg)
        {
            snapped = true;
            return best;
        }
        return folded;
    }

    /// <summary>由主方向与倾角（度）算焦点弦直线的单位方向（屏幕坐标，数学逆时针为正）。</summary>
    public static Vector2 DirectionFromAngle(Vector2 axisDir, float deg)
    {
        float rad = FoldAngle(deg) * MathF.PI / 180f;
        float c = MathF.Cos(rad), s = MathF.Sin(rad);
        return new Vector2(axisDir.X * c + axisDir.Y * s,
                           axisDir.Y * c - axisDir.X * s);
    }

    /// <summary>对象的主方向 / 中心（或顶点）/ 主焦点（局部坐标）。</summary>
    public static void Frame(Stroke s, out Vector2 axis, out Vector2 centerOrVertex,
                             out Vector2 focus, out bool hasCenter)
    {
        axis = new Vector2(1f, 0f);
        centerOrVertex = Vector2.Zero;
        focus = Vector2.Zero;
        hasCenter = false;
        if (s == null) return;
        switch (s.Kind)
        {
            case StrokeKind.ConicEllipse:
            {
                var c = s.ShapeCenterLocal;
                float a = s.SemiAxisALocal, b = s.SemiAxisBLocal;
                bool horizontal = a >= b - 1e-4f;
                axis = horizontal ? new Vector2(1f, 0f) : new Vector2(0f, -1f);
                float f = MathF.Sqrt(MathF.Max(0f, MathF.Abs(a * a - b * b)));
                centerOrVertex = c;
                focus = c + axis * f;
                hasCenter = true;
                break;
            }
            case StrokeKind.Hyperbola:
            {
                var o = s.CurvePointLocal(0);
                float a = s.HyperbolaRealLocal(), b = s.HyperbolaImagLocal();
                float c = MathF.Sqrt(a * a + b * b);
                axis = ConicAuxGeometry.HyperbolaRealPositiveDir(s);
                centerOrVertex = o;
                focus = o + axis * c;
                hasCenter = true;
                break;
            }
            case StrokeKind.Parabola:
            {
                var v = s.CurvePointLocal(0);
                axis = s.ParabolaDirLocal();
                float p = s.ParabolaPLocal();
                centerOrVertex = v;
                focus = v + axis * (p * 0.5f);
                hasCenter = false;
                break;
            }
        }
    }

    /// <summary>指针所在局部位置相对焦点的倾角（度，折进 [0°,180°)）。</summary>
    public static float AngleDegFromLocal(Stroke s, Vector2 local)
    {
        Frame(s, out var axis, out _, out var focus, out _);
        var r = local - focus;
        if (r.LengthSquared() < 1e-6f) return AngleDegOf(s);
        // 主方向的数学逆时针垂直方向（屏幕 y 向下）：v = (axis.Y, -axis.X)。
        float along = Vector2.Dot(r, axis);
        float across = r.X * axis.Y - r.Y * axis.X;
        float deg = MathF.Atan2(across, along) * 180f / MathF.PI;
        return FoldAngle(deg);
    }

    /// <summary>拖动倾斜角手柄：从指针位置折出倾角、吸附特殊角并做抛物线最小夹角夹避。</summary>
    public static float PreviewAngleFromLocal(Stroke s, Vector2 local, bool noSnap, out bool snapped)
    {
        float raw = AngleDegFromLocal(s, local);
        float deg = SnapAngle(raw, noSnap, out snapped);
        if (s != null && s.Kind == StrokeKind.Parabola)
        {
            if (deg < ParabolaMinAngleDeg) deg = ParabolaMinAngleDeg;
            else if (deg > 180f - ParabolaMinAngleDeg) deg = 180f - ParabolaMinAngleDeg;
        }
        return FoldAngle(deg);
    }

    /// <summary>手柄位置（局部坐标）：取交点 A；若当前角度无两交点（如平行渐近线）给沿倾角方向的回退控制点，
    /// 保证手柄不会消失、老师仍能把它拖回来。</summary>
    public static Vector2 AngleHandleLocal(Stroke s)
    {
        if (TrySolve(s, out var g) && g.Valid) return g.A;
        Frame(s, out var axis, out _, out var focus, out _);
        var d = DirectionFromAngle(axis, AngleDegOf(s));
        float unit = MathF.Max(8f, ConicAuxGeometry.GridUnitLocal(s));
        return focus + d * (unit * 1.5f);
    }

    /// <summary>按当前对象存储的倾角求焦点弦。</summary>
    public static bool TrySolve(Stroke s, out FocalChordGeometry g)
        => TrySolveAt(s, AngleDegOf(s), out g);

    /// <summary>按指定倾角求焦点弦。返回 false = 无合法焦点弦（退化 / 平行渐近线 / 平行对称轴）。</summary>
    public static bool TrySolveAt(Stroke s, float angleDeg, out FocalChordGeometry g)
    {
        g = default;
        if (!IsConicKind(s)) return false;
        float deg = FoldAngle(angleDeg);
        Frame(s, out var axis, out var origin, out var focus, out bool hasCenter);
        var d = DirectionFromAngle(axis, deg);
        Vector2 p1, p2;
        bool ok = s.Kind switch
        {
            StrokeKind.ConicEllipse => SolveEllipse(s, focus, d, out p1, out p2),
            StrokeKind.Hyperbola => SolveHyperbola(s, focus, axis, d, out p1, out p2),
            _ => SolveParabola(s, focus, axis, d, out p1, out p2),
        };
        if (!ok) return false;

        // 规范排序 A / B：沿主方向 / 垂直方向字典序，保证角度跨 0°/180° 时端点身份稳定（手柄不跳）。
        var v = new Vector2(axis.Y, -axis.X);
        Vector2 rel1 = p1 - origin, rel2 = p2 - origin;
        float a1 = Vector2.Dot(rel1, axis), b1 = Vector2.Dot(rel1, v);
        float a2 = Vector2.Dot(rel2, axis), b2 = Vector2.Dot(rel2, v);
        bool swap = a1 > a2 + 1e-4f || (MathF.Abs(a1 - a2) <= 1e-4f && b1 > b2);
        if (swap) (p1, p2) = (p2, p1);

        g.Valid = true;
        g.Focus = focus;
        g.A = p1;
        g.B = p2;
        g.Mid = (p1 + p2) * 0.5f;
        g.Center = origin;
        g.HasCenter = hasCenter;
        g.AxisDir = axis;
        g.Direction = d;
        g.AngleDeg = deg;
        g.Length = Vector2.Distance(p1, p2);
        return true;
    }

    // ---- 椭圆：((x-cx)/ax)^2 + ((y-cy)/by)^2 = 1 ---------------------------

    private static bool SolveEllipse(Stroke s, Vector2 focus, Vector2 d,
                                     out Vector2 p1, out Vector2 p2)
    {
        p1 = p2 = focus;
        float ax = s.SemiAxisALocal, by = s.SemiAxisBLocal;
        if (!(ax > 1e-4f) || !(by > 1e-4f)) return false;
        var c = s.ShapeCenterLocal;
        float fx = focus.X - c.X, fy = focus.Y - c.Y;
        float invA2 = 1f / (ax * ax), invB2 = 1f / (by * by);
        float qa = d.X * d.X * invA2 + d.Y * d.Y * invB2;
        float qb = 2f * (fx * d.X * invA2 + fy * d.Y * invB2);
        float qc = fx * fx * invA2 + fy * fy * invB2 - 1f;
        float disc = qb * qb - 4f * qa * qc;
        if (disc < 0f) disc = 0f;
        float root = MathF.Sqrt(disc);
        float t1 = (-qb - root) / (2f * qa);
        float t2 = (-qb + root) / (2f * qa);
        p1 = focus + d * t1;
        p2 = focus + d * t2;
        return true;
    }

    // ---- 双曲线：(r/a)^2 - (s/b)^2 = 1（r 沿实轴，s 沿虚轴） --------------

    private static bool SolveHyperbola(Stroke s, Vector2 focus, Vector2 axis, Vector2 d,
                                       out Vector2 p1, out Vector2 p2)
    {
        p1 = p2 = focus;
        float a = s.HyperbolaRealLocal(), b = s.HyperbolaImagLocal();
        if (!(a > 1e-4f) || !(b > 1e-4f)) return false;
        float c = MathF.Sqrt(a * a + b * b);
        var real = axis;                                   // 实轴正方向（焦点 F2 侧）
        var imag = new Vector2(axis.Y, -axis.X);           // 与实轴正交的单位方向（符号不影响平方）
        float dr = Vector2.Dot(d, real), di = Vector2.Dot(d, imag);
        float invA2 = 1f / (a * a), invB2 = 1f / (b * b);
        // 焦点局部坐标 (c, 0)
        float qa = dr * dr * invA2 - di * di * invB2;
        float scale = invA2 + invB2;
        if (MathF.Abs(qa) < 1e-4f * scale) return false;   // 直线与渐近线平行：跳过
        float qb = 2f * c * dr * invA2;
        float qc = c * c * invA2 - 1f;                     // = b²/a² > 0
        float disc = qb * qb - 4f * qa * qc;
        if (disc <= 0f) return false;
        float root = MathF.Sqrt(disc);
        float t1 = (-qb - root) / (2f * qa);
        float t2 = (-qb + root) / (2f * qa);
        // 安全裁剪：趋近渐近线时端点可能极大，夹在合理范围内防止飞出画布。
        float cap = MaxReach(s, MathF.Max(a + b + c, c * 2f));
        t1 = Math.Clamp(t1, -cap, cap);
        t2 = Math.Clamp(t2, -cap, cap);
        p1 = focus + d * t1;
        p2 = focus + d * t2;
        return Vector2.Distance(p1, p2) > 1e-3f;
    }

    // ---- 抛物线：y'^2 = 2p x'（x' 沿开口方向，焦点 (p/2,0)） ---------------

    private static bool SolveParabola(Stroke s, Vector2 focus, Vector2 axis, Vector2 d,
                                      out Vector2 p1, out Vector2 p2)
    {
        p1 = p2 = focus;
        float p = s.ParabolaPLocal();
        if (!(p > 1e-4f)) return false;
        var perp = new Vector2(axis.Y, -axis.X);
        float du = Vector2.Dot(d, axis), dv = Vector2.Dot(d, perp);
        // 与对称轴平行 / 接近平行：只有一个交点（或无界），安全跳过。
        if (MathF.Abs(dv) < 1e-3f) return false;
        float dv2 = dv * dv;
        float t1 = p * (du - 1f) / dv2;
        float t2 = p * (du + 1f) / dv2;
        float cap = MaxReach(s, p);
        t1 = Math.Clamp(t1, -cap, cap);
        t2 = Math.Clamp(t2, -cap, cap);
        p1 = focus + d * t1;
        p2 = focus + d * t2;
        return Vector2.Distance(p1, p2) > 1e-3f;
    }

    /// <summary>安全长度上限：至少覆盖常规特殊角（30° 等）下的真实交点，又避免近渐近线 / 近对称轴时无限增长。</summary>
    private static float MaxReach(Stroke s, float shapeScale)
    {
        var box = ConicAuxGeometry.BodyBoxLocal(s);
        float diag = 0f;
        if (!box.IsEmpty)
        {
            float w = box.MaxX - box.MinX, h = box.MaxY - box.MinY;
            diag = MathF.Sqrt(w * w + h * h);
        }
        return MathF.Max(12f * diag, 16f * MathF.Max(shapeScale, 8f));
    }
}
