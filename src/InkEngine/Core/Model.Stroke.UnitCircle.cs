// [职责] 高中「单位圆（三角函数线）」：终边角 / 特殊角吸附与根式读数、正弦线 / 余弦线 / 正切线解析几何、持久开关映射与辅助外接。
// [测试] --unittest UnitCircleAndNormal / --conicpaneltest / --shapetest

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Vortice.Direct2D1;

namespace InkEngine;

/// <summary>单位圆当前几何（局部坐标；O 为圆心、R 为半径，P/M/A/T 均为局部坐标）。</summary>
internal struct UnitCircleGeometry
{
    public bool Valid;
    public Vector2 O;
    public float Radius;
    public float AngleRad;
    public float Sin, Cos;
    /// <summary>正切原始值（cos 接近 0 时可能无效，见 TanDefined）。</summary>
    public float TanRaw;
    /// <summary>截断后的正切值（|tan| ≤ 2.8），用于绘制正切线 AT。</summary>
    public float TanClamped;
    public bool TanDefined;
    public bool TanClipped;
    public Vector2 P;          // (cosα, sinα)
    public Vector2 M;          // (cosα, 0) 垂足
    public Vector2 A;          // (1, 0)
    public Vector2 T;          // 截断后的交点 (1, tan_clamped)
}

internal static class UnitCircleGeom
{
    public const float DefaultAngleRad = MathF.PI / 4f;
    public const float SnapToleranceDegrees = 3.5f;
    public const float TanClamp = 2.8f;
    public const float MinRadius = 0.5f;
    public const float AxisExtentFactor = 1.28f;
    public const float SpecialAngleEpsilonDeg = 0.05f;

    /// <summary>人教版 16 个特殊角（度数，升序）——动点 P 拖动吸附用。</summary>
    public static readonly float[] SpecialDegrees =
        { 0f, 30f, 45f, 60f, 90f, 120f, 135f, 150f, 180f, 210f, 225f, 240f, 270f, 300f, 315f, 330f };

    /// <summary>圆周上轻巧标出的 12 个特殊角刻点（30° 整数倍）。</summary>
    public static readonly float[] DotDegrees =
        { 0f, 30f, 60f, 90f, 120f, 150f, 180f, 210f, 240f, 270f, 300f, 330f };

    private static readonly string[] RadLabels =
    { "0", "π/6", "π/4", "π/3", "π/2", "2π/3", "3π/4", "5π/6", "π", "7π/6", "5π/4", "4π/3", "3π/2", "5π/3", "7π/4", "11π/6" };

    private static readonly string[] SinLabels =
    {
        "0", "1/2", "√2/2", "√3/2", "1", "√3/2", "√2/2", "1/2",
        "0", "-1/2", "-√2/2", "-√3/2", "-1", "-√3/2", "-√2/2", "-1/2",
    };

    private static readonly string[] CosLabels =
    {
        "1", "√3/2", "√2/2", "1/2", "0", "-1/2", "-√2/2", "-√3/2",
        "-1", "-√3/2", "-√2/2", "-1/2", "0", "1/2", "√2/2", "√3/2",
    };

    private static readonly string[] TanLabels =
    {
        "0", "√3/3", "1", "√3", "不存在", "-√3", "-1", "-√3/3",
        "0", "√3/3", "1", "√3", "不存在", "-√3", "-1", "-√3/3",
    };

    public static float DegToRad(float deg) => deg * (MathF.PI / 180f);
    public static float RadToDeg(float rad) => rad * (180f / MathF.PI);

    public static float NormalizeDegrees(float deg)
    {
        if (!float.IsFinite(deg)) return 0f;
        deg %= 360f;
        if (deg < 0f) deg += 360f;
        if (deg >= 360f - 1e-4f) deg = 0f;
        return deg;
    }

    public static float NormalizeRadians360(float rad)
    {
        if (!float.IsFinite(rad)) rad = DefaultAngleRad;
        return DegToRad(NormalizeDegrees(RadToDeg(rad)));
    }

    /// <summary>圆周角吸附：落在 16 个特殊角 ±3.5° 内吸到该角，否则保留连续角（Alt 关闭吸附）。</summary>
    public static float SnapAngleRad(float rad, bool snap = true)
    {
        rad = NormalizeRadians360(rad);
        if (!snap) return rad;
        float deg = RadToDeg(rad);
        float best = deg;
        float bestD = SnapToleranceDegrees + 1e-4f;
        for (int i = 0; i < SpecialDegrees.Length; i++)
        {
            float t = SpecialDegrees[i];
            float d = MathF.Abs(deg - t);
            if (d > 180f) d = 360f - d;
            if (d <= bestD) { bestD = d; best = t; }
        }
        return DegToRad(best);
    }

    /// <summary>是否恰好落在某个特殊角上（用于精确根式读数）；返回表下标或 -1。</summary>
    public static int SpecialIndex(float rad)
    {
        float deg = NormalizeDegrees(RadToDeg(rad));
        for (int i = 0; i < SpecialDegrees.Length; i++)
        {
            float d = MathF.Abs(deg - SpecialDegrees[i]);
            if (d > 180f) d = 360f - d;
            if (d <= SpecialAngleEpsilonDeg) return i;
        }
        return -1;
    }

    public static Vector2 MathToLocal(Vector2 center, float radius, float mathX, float mathY)
        => center + new Vector2(mathX * radius, -mathY * radius);

    public static Vector2 PointAtAngleLocal(Vector2 center, float radius, float rad)
        => MathToLocal(center, radius, MathF.Cos(rad), MathF.Sin(rad));

    public static UnitCircleGeometry OfCenterRadius(Vector2 o, float radius, float angleRad)
    {
        var g = new UnitCircleGeometry { O = o, Radius = radius, Valid = radius >= MinRadius };
        if (!g.Valid) return g;
        float a = NormalizeRadians360(angleRad);
        g.AngleRad = a;
        float c = MathF.Cos(a), s = MathF.Sin(a);
        g.Cos = c;
        g.Sin = s;
        if (MathF.Abs(c) > 1e-4f)
        {
            float tan = s / c;
            g.TanRaw = tan;
            g.TanDefined = float.IsFinite(tan);
            g.TanClipped = float.IsFinite(tan) && MathF.Abs(tan) > TanClamp;
            g.TanClamped = float.IsFinite(tan) ? Math.Clamp(tan, -TanClamp, TanClamp) : 0f;
        }
        else
        {
            g.TanRaw = float.PositiveInfinity;
            g.TanDefined = false;
            g.TanClipped = true;
            g.TanClamped = 0f;
        }
        g.P = MathToLocal(o, radius, c, s);
        g.M = MathToLocal(o, radius, c, 0f);
        g.A = MathToLocal(o, radius, 1f, 0f);
        g.T = MathToLocal(o, radius, 1f, g.TanClamped);
        return g;
    }

    public static UnitCircleGeometry Of(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return default;
        return OfCenterRadius(s.ShapeCenterLocal, s.CircleRadiusLocal, s.UnitCircleAngleRad);
    }

    public static float FromLocal(Stroke s, Vector2 local, bool snap = true)
    {
        if (s == null || s.Points.Count < 2) return DefaultAngleRad;
        var c = s.ShapeCenterLocal;
        float dx = local.X - c.X;
        float dy = -(local.Y - c.Y);       // 数学 y 轴向上
        if (dx * dx + dy * dy < 1e-6f) return s.UnitCircleAngleRad;
        return SnapAngleRad(MathF.Atan2(dy, dx), snap);
    }

    // ---- 规范文案 ---------------------------------------------------------

    public static string RadicalOf(float rad)
    {
        int idx = SpecialIndex(rad);
        if (idx >= 0) return RadLabels[idx];
        return NormalizeRadians360(rad).ToString("0.00", CultureInfo.InvariantCulture) + " rad";
    }

    private static string Clean(float v)
    {
        if (MathF.Abs(v) < 5e-5f) v = 0f;
        return v.ToString("0.00", CultureInfo.InvariantCulture);
    }

    /// <summary>拖动胶囊读数：特殊角给精确根式；一般角给两位小数。</summary>
    public static string FormatCapsule(float rad)
    {
        rad = NormalizeRadians360(rad);
        int idx = SpecialIndex(rad);
        if (idx >= 0)
        {
            int deg = (int)MathF.Round(SpecialDegrees[idx]);
            return $"α = {deg}° ({RadLabels[idx]})  sin={SinLabels[idx]}  cos={CosLabels[idx]}";
        }
        float degF = NormalizeDegrees(RadToDeg(rad));
        return $"α = {degF.ToString("0.00", CultureInfo.InvariantCulture)}°"
             + $"  sin={Clean(MathF.Sin(rad))}  cos={Clean(MathF.Cos(rad))}";
    }

    /// <summary>圆周上的角度小标签（α = 45° / α = π/4；一般角两位小数）。</summary>
    public static string FormatAngleLabel(float rad, bool useRadian)
    {
        rad = NormalizeRadians360(rad);
        int idx = SpecialIndex(rad);
        if (useRadian)
        {
            if (idx >= 0) return "α = " + RadLabels[idx];
            return "α = " + rad.ToString("0.00", CultureInfo.InvariantCulture) + " rad";
        }
        string deg = idx >= 0
            ? ((int)MathF.Round(SpecialDegrees[idx])).ToString(CultureInfo.InvariantCulture)
            : NormalizeDegrees(RadToDeg(rad)).ToString("0.00", CultureInfo.InvariantCulture);
        return "α = " + deg + "°";
    }

    /// <summary>点 P 坐标标签用的数值/根式串（如 √3/2, 1/2 或 -0.50, 0.87）。</summary>
    public static void CoordStrings(float rad, out string sx, out string sy)
    {
        rad = NormalizeRadians360(rad);
        int idx = SpecialIndex(rad);
        if (idx >= 0)
        {
            sx = CosLabels[idx];
            sy = SinLabels[idx];
            return;
        }
        sx = Clean(MathF.Cos(rad));
        sy = Clean(MathF.Sin(rad));
    }

    public static string FormatCoordLabel(float rad)
    {
        CoordStrings(rad, out string sx, out string sy);
        return $"P({sx}, {sy})";
    }

    public static string SinText(float rad)
    {
        int idx = SpecialIndex(rad);
        return idx >= 0 ? SinLabels[idx] : Clean(MathF.Sin(rad));
    }

    public static string CosText(float rad)
    {
        int idx = SpecialIndex(rad);
        return idx >= 0 ? CosLabels[idx] : Clean(MathF.Cos(rad));
    }

    public static string TanText(float rad)
    {
        int idx = SpecialIndex(rad);
        return idx >= 0 ? TanLabels[idx] : Clean(MathF.Tan(rad));
    }
}

internal sealed partial class Stroke
{
    // =====================================================================
    //  高中「单位圆（三角函数线）」（2026-12-26 P2 阶段 2）
    //
    //  持久化（沿用 v47 字节布局、不追加字节、不升 FormatVersion）：
    //    · FuncShowAreaRect         → 单位圆 schema 标记（新建对象由 BeginShapeAt 写 true）
    //    · ShowAsymptotes           → 三角函数线开关（默认开：正弦线红 / 余弦线蓝 / 正切线绿）
    //    · ParabolaShowDefinition   → 弧度模式（true = 弧度，false = 角度）
    //    · FuncShowFormula          → 特殊角刻点（圆周 12 个特殊角小点）
    //    · FuncShowInverse          → 象限符号口诀（一全正 / 二正弦 / 三正切 / 四余弦）
    //    · FocusTriangle            → 点 P 坐标标注
    //    · FuncParam                → 终边角 α（弧度，NaN = π/4）
    // =====================================================================

    public static bool IsUnitCircleKind(StrokeKind kind) => kind == StrokeKind.UnitCircle;

    public bool UnitCircleSchema => FuncShowAreaRect;

    /// <summary>新建单位圆：打 schema 标记并默认开启三角函数线。</summary>
    public void MarkUnitCircleDefaults()
    {
        if (Kind != StrokeKind.UnitCircle) return;
        FuncShowAreaRect = true;
        ShowAsymptotes = true;
        Revision++;
    }

    public bool UnitShowTrigLinesOn
    {
        get => ShowAsymptotes;
        set { ShowAsymptotes = value; }
    }

    public bool UnitUseRadian
    {
        get => ParabolaShowDefinition;
        set { ParabolaShowDefinition = value; }
    }

    public bool UnitShowSpecialAnglesOn
    {
        get => FuncShowFormula;
        set { FuncShowFormula = value; }
    }

    public bool UnitShowQuadrantSignsOn
    {
        get => FuncShowInverse;
        set { FuncShowInverse = value; }
    }

    public bool UnitShowCoordLabelOn
    {
        get => FocusTriangle;
        set { FocusTriangle = value; }
    }

    public float UnitCircleAngleRad
        => UnitCircleGeom.NormalizeRadians360(float.IsFinite(FuncParam)
            ? FuncParam : UnitCircleGeom.DefaultAngleRad);

    public void SetUnitCircleAngle(float rad)
        => SetFuncParam(UnitCircleGeom.NormalizeRadians360(rad));

    public UnitCircleGeometry UnitCircleGeometryLocal => UnitCircleGeom.Of(this);

    public Vector2 UnitCirclePointLocal
    {
        get
        {
            var g = UnitCircleGeom.Of(this);
            return g.Valid ? g.P : ShapeCenterLocal;
        }
    }

    /// <summary>单位圆主几何：正圆环 ＋ 十字轴（略微伸出圆外）＋ 终边 OP。箭头 / 三角函数线由 Overlay 装饰层绘制。</summary>
    private ID2D1Geometry BuildUnitCircle(ID2D1Factory1 factory)
    {
        if (Points.Count < 2) return BuildLine(factory);
        var c = ShapeCenterLocal;
        float r = MathF.Max(0.5f, CircleRadiusLocal);
        int n = Math.Max(EllipseSegments(r), AdaptiveArcSegments(r * TransformScaleEstimate, MathF.Tau));
        var ring = new List<Vector2>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n * MathF.Tau;
            ring.Add(new Vector2(c.X + MathF.Cos(t) * r, c.Y + MathF.Sin(t) * r));
        }
        var pieces = new List<InkPiece> { new(ring, false) };
        float ext = r * UnitCircleGeom.AxisExtentFactor;
        pieces.Add(new InkPiece(new List<Vector2> { new(c.X - ext, c.Y), new(c.X + ext, c.Y) }, false));
        pieces.Add(new InkPiece(new List<Vector2> { new(c.X, c.Y + ext), new(c.X, c.Y - ext) }, false));
        var g = UnitCircleGeom.Of(this);
        if (g.Valid)
            pieces.Add(new InkPiece(new List<Vector2> { c, g.P }, false));
        return FromPieces(factory, pieces);
    }

    /// <summary>单位圆装饰（坐标轴箭头 / 辅助文字 / 正切线）的局部外接：供脏区、擦除、导出与面板让位。</summary>
    public RectF UnitCircleAuxBoundsLocal()
    {
        if (Kind != StrokeKind.UnitCircle || Points.Count < 2) return RectF.Empty;
        var g = UnitCircleGeom.Of(this);
        if (!g.Valid) return RectF.Empty;
        var r = RectF.Empty;
        float ext = g.Radius * (UnitCircleGeom.AxisExtentFactor + 0.04f);
        r.Add(g.O.X - ext, g.O.Y - ext);
        r.Add(g.O.X + ext, g.O.Y + ext);
        if (UnitShowTrigLinesOn)
        {
            if (g.TanDefined && MathF.Abs(g.TanClamped) > 0.02f)
            {
                float dir = g.TanClamped > 0f ? -1f : 1f;    // 屏幕 y 方向：正切向上为 -y
                r.Add(g.T.X - 6f, g.T.Y - 6f);
                r.Add(g.T.X + 6f, g.T.Y + 6f);
                r.Add(g.A.X, g.T.Y + dir * 0.28f * g.Radius);
            }
            else
            {
                r.Add(g.A.X - 4f, g.A.Y - 0.62f * g.Radius);
                r.Add(g.A.X + 4f, g.A.Y + 0.62f * g.Radius);
            }
        }
        float pad = UnitShowCoordLabelOn ? 62f : (UnitShowQuadrantSignsOn ? 42f : 28f);
        return r.Inflate(pad);
    }
}
