// [职责] 独立平面坐标系 2.0 与智能数轴的模型辅助：字段复用映射、刻度/格距/区间几何、规范读数文案。
// [测试] --unittest Axis2 / --conicpaneltest / --shapetest

using System;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal sealed partial class Stroke
{
    // =====================================================================
    //  持久化字段复用（v46 不升格式版本，旧 .inkb 原样兼容）
    //
    //  Coordinate / NumberLine 本来不用这些初等函数 / 抛物线字段，且它们从 v12/v39/v41/v42/v44/v45
    //  起就**无条件**写进每条笔画、读回也**无条件**读：
    //    · 刻度开关       → ShowAsymptotes (v12)
    //    · 刻度数字       → ParabolaShowDefinition (v39)
    //    · y=x 参照线     → FuncShowFormula (v41)
    //    · 象限标识       → FuncShowInverse (v41)（数轴区间左端开闭用同一字段的反相）
    //    · 复平面 Re/Im   → FuncShowAreaRect (v41)（数轴区间右端开闭用同一字段的反相）
    //    · 数轴区间开关   → FuncShowInterval (v44)
    //    · 数轴区间端点   → FuncIntervalA / FuncIntervalB (v44，本文件存**本地 x 坐标**，旧值 NaN=默认)
    //    · 数轴单位格距   → FuncUnitLocal (v42，NaN=按线长自动取 1/2/5 档)
    //    · 数轴区间形态   → TrigPeriods (v45，存 1..3，映射 0/1/2 = 有界/向左射线/向右射线)
    //  这样旧存档打开不丢任何字段、字节布局不动（Golden Master 也不变）；
    //  两个对象各自的语义互不串，因为只有 Coordinate / NumberLine 的渲染与面板读这些映射。
    // =====================================================================

    /// <summary>
    /// 坐标系：是否显示短刻度线（复用 <see cref="ShowAsymptotes"/>）。
    /// 新建的独立坐标系默认关（干净十字轴，由 Engine.ShapeTools 起笔时写 false）；旧 2.0 存档按原值保留。
    /// </summary>
    public bool CoordShowTicks { get => ShowAsymptotes; set => SetShowAsymptotes(value); }

    /// <summary>坐标系：刻度旁是否标整数（复用 <see cref="ParabolaShowDefinition"/>，默认关）。</summary>
    public bool CoordShowTickLabels { get => ParabolaShowDefinition; set => SetParabolaShowDefinition(value); }

    /// <summary>坐标系：y = x 参照线开关（复用 <see cref="FuncShowFormula"/>）。</summary>
    public bool CoordShowRefYX { get => FuncShowFormula; set => SetFuncShowFormula(value); }

    /// <summary>坐标系：四角象限标识 Ⅰ/Ⅱ/Ⅲ/Ⅳ 开关（复用 <see cref="FuncShowInverse"/>）。</summary>
    public bool CoordShowQuadrants { get => FuncShowInverse; set => SetFuncShowInverse(value); }

    /// <summary>坐标系：复平面模式 Re/Im（复用 <see cref="FuncShowAreaRect"/>）。</summary>
    public bool CoordComplex { get => FuncShowAreaRect; set => SetFuncShowAreaRect(value); }

    /// <summary>数轴：是否显示短竖刻度线（复用 <see cref="ShowAsymptotes"/>，默认开）。</summary>
    public bool NumberShowTicks { get => ShowAsymptotes; set => SetShowAsymptotes(value); }

    /// <summary>
    /// 数轴：刻度旁是否标整数（复用 <see cref="ParabolaShowDefinition"/> 的反相位：
    /// 旧文件 / 抛物线默认 false → 数轴默认**开**，勾掉才写 true 隐藏）。
    /// </summary>
    public bool NumberShowTickLabels { get => !ParabolaShowDefinition; set => SetParabolaShowDefinition(!value); }

    /// <summary>数轴：区间图形开关（复用 <see cref="FuncShowInterval"/>，默认关）。</summary>
    public bool NumberShowInterval { get => FuncShowInterval; set => SetFuncShowInterval(value); }

    /// <summary>有界区间左端 / 右射线起点：是否闭（实心 ●）。存反相位，旧文件默认 false → 闭。</summary>
    public bool NumberIntervalLeftClosed { get => !FuncShowInverse; set => SetFuncShowInverse(!value); }

    /// <summary>有界区间右端 / 左射线终点：是否闭（实心 ●）。存反相位，旧文件默认 false → 闭。</summary>
    public bool NumberIntervalRightClosed { get => !FuncShowAreaRect; set => SetFuncShowAreaRect(!value); }

    /// <summary>数轴区间形态：0 有界 [a,b] / 1 向左射线 (-∞,a] / 2 向右射线 [b,+∞)。</summary>
    public int NumberIntervalMode
    {
        get => Math.Clamp(TrigPeriods - 1, 0, 2);
        set => SetTrigPeriods(Math.Clamp(value, 0, 2) + 1);
    }

    // ---- 数轴基础几何 ----

    /// <summary>数轴两端点的局部 x 范围（升序）。</summary>
    public (float MinX, float MaxX) NumberLineSpanLocal()
    {
        float x0 = Points.Count > 0 ? Points[0].X : 0f;
        float x1 = Points.Count > 1 ? Points[1].X : x0;
        return (MathF.Min(x0, x1), MathF.Max(x0, x1));
    }

    /// <summary>数轴原点（局部坐标）：默认在数轴正中间（0 刻度处）。</summary>
    public Vector2 NumberLineOriginLocal()
    {
        if (Points.Count < 2) return Vector2.Zero;
        return new Vector2((Points[0].X + Points[1].X) * 0.5f, Points[0].Y);
    }

    /// <summary>按线长自动选 1/2/5×10ⁿ 的单位格距（让数轴大约 6~12 格）。</summary>
    public static float NumberLineAutoUnit(float length)
    {
        float raw = MathF.Max(length, 4f) / 12f;
        float pow = MathF.Pow(10f, MathF.Floor(MathF.Log10(MathF.Max(raw, 1e-3f))));
        if (!(pow > 0f) || !float.IsFinite(pow)) pow = 1f;
        float m = raw / pow;
        float nice = m <= 1f ? 1f : m <= 2f ? 2f : m <= 5f ? 5f : 10f;
        return MathF.Max(1f, nice * pow);
    }

    /// <summary>单位格距（局部坐标）：锁定值优先，未锁定时按线长自动取档。</summary>
    public float NumberLineUnitLocal()
    {
        if (float.IsFinite(FuncUnitLocal) && FuncUnitLocal > 0f) return FuncUnitLocal;
        float len = Points.Count >= 2 ? MathF.Abs(Points[1].X - Points[0].X) : 0f;
        return NumberLineAutoUnit(len);
    }

    /// <summary>区间图形在数轴上方的高度（局部坐标）：随单位格距走，夹在一个合理范围。</summary>
    public float NumberLineIntervalHeightLocal()
    {
        float unit = NumberLineUnitLocal();
        return Math.Clamp(unit * 0.85f, 18f, 64f);
    }

    /// <summary>数轴区间端点的有效本地 x 坐标（自动默认 / 夹进数轴范围 / 有界区间保证 a ≤ b）。</summary>
    public float NumberLineIntervalXLocal(bool isA, float previewA = float.NaN, float previewB = float.NaN)
    {
        var (minX, maxX) = NumberLineSpanLocal();
        float originX = NumberLineOriginLocal().X;
        float unit = MathF.Max(NumberLineUnitLocal(), 1e-4f);
        float aRaw = float.IsFinite(previewA) ? previewA : FuncIntervalA;
        float bRaw = float.IsFinite(previewB) ? previewB : FuncIntervalB;
        if (!float.IsFinite(aRaw)) aRaw = NumberLineDefaultIntervalX(true, minX, maxX, originX, unit);
        if (!float.IsFinite(bRaw)) bRaw = NumberLineDefaultIntervalX(false, minX, maxX, originX, unit);
        float a = Math.Clamp(aRaw, minX, maxX);
        float b = Math.Clamp(bRaw, minX, maxX);
        if (NumberIntervalMode == 0 && a > b) (a, b) = (b, a);
        return isA ? a : b;
    }

    private float NumberLineDefaultIntervalX(bool isA, float minX, float maxX, float originX, float unit)
    {
        float leftUnits = MathF.Max(0f, (originX - minX) / unit);
        float rightUnits = MathF.Max(0f, (maxX - originX) / unit);
        int mode = NumberIntervalMode;
        if (mode == 1)
        {
            // 向左射线 (-∞, a]：a 默认在原点右侧 2 格（空间不够就贴右端）。
            float k = MathF.Min(2f, rightUnits);
            return originX + k * unit;
        }
        if (mode == 2)
        {
            // 向右射线 [b, +∞)：b 默认在原点右侧 1 格（空间不够就贴右端）。
            float k = MathF.Min(1f, rightUnits);
            return originX + k * unit;
        }
        return isA
            ? originX - MathF.Min(2f, leftUnits) * unit
            : originX + MathF.Min(2f, rightUnits) * unit;
    }

    /// <summary>数轴区间端点手柄（局部坐标）：落在区间顶部水平线的端点上。</summary>
    public Vector2 NumberLineIntervalHandleLocal(bool isA)
    {
        float x = NumberLineIntervalXLocal(isA);
        float y = Points.Count > 0 ? Points[0].Y : 0f;
        return new Vector2(x, y - NumberLineIntervalHeightLocal());
    }

    /// <summary>把数学数值按 0.5 半整数刻度吸附（数轴区间端点拖动用）。</summary>
    public static float SnapNumberLineHalf(float mathValue)
        => MathF.Round(mathValue * 2f) * 0.5f;

    /// <summary>把本地 x 坐标换成数轴数学坐标（以 0 刻度在原点中间计）。</summary>
    public float NumberLineMathAtLocalX(float localX)
    {
        float unit = MathF.Max(NumberLineUnitLocal(), 1e-4f);
        return (localX - NumberLineOriginLocal().X) / unit;
    }

    /// <summary>数轴某个有限端点此刻是闭（实心 ●）还是开（空心 ○）。</summary>
    public bool NumberLineFiniteEndpointClosed(bool atA)
    {
        switch (NumberIntervalMode)
        {
            case 1: return NumberIntervalRightClosed;   // (-∞, a] / (-∞, a)
            case 2: return NumberIntervalLeftClosed;    // [b, +∞) / (b, +∞)
            default: return atA ? NumberIntervalLeftClosed : NumberIntervalRightClosed;
        }
    }

    /// <summary>格式化一个数学刻度值：整数不带小数，半整数保留一位。</summary>
    public static string FormatNumberLineNumber(float value)
    {
        if (MathF.Abs(value) < 0.0005f) value = 0f;
        float r = MathF.Round(value);
        if (MathF.Abs(value - r) < 0.0005f)
            return ((int)r).ToString(CultureInfo.InvariantCulture);
        return value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary>规范区间读数文案：(-1, 2.5] / [-1, 2] / (-∞, 2) / [1, +∞) 等。</summary>
    public static string FormatNumberLineInterval(int mode, float aMath, float bMath,
                                                  bool leftClosed, bool rightClosed)
    {
        string fa = FormatNumberLineNumber(aMath);
        string fb = FormatNumberLineNumber(bMath);
        if (mode == 1)
            return rightClosed ? $"(-\u221e, {fa}]" : $"(-\u221e, {fa})";
        if (mode == 2)
            return leftClosed ? $"[{fb}, +\u221e)" : $"({fb}, +\u221e)";
        return (leftClosed ? "[" : "(") + fa + ", " + fb + (rightClosed ? "]" : ")");
    }

    /// <summary>按当前（或拖动预览）端点与开闭状态生成区间读数。</summary>
    public string FormatNumberLineIntervalLocal(float previewA = float.NaN, float previewB = float.NaN)
    {
        float xA = NumberLineIntervalXLocal(true, previewA, previewB);
        float xB = NumberLineIntervalXLocal(false, previewA, previewB);
        float aMath = NumberLineMathAtLocalX(xA);
        float bMath = NumberLineMathAtLocalX(xB);
        return FormatNumberLineInterval(NumberIntervalMode, aMath, bMath,
                                        NumberIntervalLeftClosed, NumberIntervalRightClosed);
    }

    /// <summary>数轴装饰（刻度数字 / 区间）的局部包围盒估计：供选中框与脏区使用。</summary>
    public RectF NumberLineDecorationLocalBounds()
    {
        var (minX, maxX) = NumberLineSpanLocal();
        float y = Points.Count > 0 ? Points[0].Y : 0f;
        float hw = MathF.Max(Width * 0.5f, 1.5f);
        float minY = y - hw, maxY = y + hw;
        if (NumberShowTicks)
        {
            float tickHalf = MathF.Max(3f, Width * 0.75f);
            minY = MathF.Min(minY, y - tickHalf);
            maxY = MathF.Max(maxY, y + tickHalf);
        }
        if (NumberShowTickLabels)
            maxY = MathF.Max(maxY, y + MathF.Max(36f, Width * 6f));
        if (NumberShowInterval)
        {
            float h = NumberLineIntervalHeightLocal();
            float r = MathF.Max(4.5f, Width * 1.6f);
            minY = MathF.Min(minY, y - h - r * 0.5f - 2f);
        }
        return new RectF
        {
            MinX = minX - hw, MinY = minY,
            MaxX = maxX + hw, MaxY = maxY,
        };
    }

    /// <summary>静态口径的数轴包围盒（模型动作算旧/新脏区时用，保守包住刻度数字与区间）。</summary>
    private static RectF NumberLineInkBoundsOf(ReadOnlySpan<Vector2> pts, in Matrix3x2 transform,
                                               in Matrix3x2 extra, float width)
    {
        if (pts.Length < 2) return RectF.Empty;
        float minX = MathF.Min(pts[0].X, pts[1].X), maxX = MathF.Max(pts[0].X, pts[1].X);
        float y = pts[0].Y;
        float padX = MathF.Max(width * 0.5f, 2f);
        float top = MathF.Max(96f, width * 8f);
        float bot = MathF.Max(48f, width * 6f);
        var m = transform * extra;
        var r = RectF.Empty;
        Span<Vector2> corners = stackalloc Vector2[4]
        {
            new(minX - padX, y - top), new(maxX + padX, y - top),
            new(maxX + padX, y + bot), new(minX - padX, y + bot),
        };
        for (int i = 0; i < 4; i++)
        {
            var q = Vector2.Transform(corners[i], m);
            r.Add(q.X, q.Y);
        }
        return r;
    }

    // ---- 坐标系 2.0 辅助 ----

    /// <summary>刻度 / 网格共用的步长（局部坐标）：沿用 <see cref="AxisGridStepLocal"/>。</summary>
    public float CoordinateTickStepLocal() => AxisGridStepLocal();

    /// <summary>刻度数字防重叠：步长过密时按本函数返回的跨步跳标（至少 1）。</summary>
    public static int AxisTickLabelStride(float stepLocal, float minGapLocal)
    {
        if (!(stepLocal > 1e-4f)) return 1;
        return Math.Max(1, (int)MathF.Ceiling(minGapLocal / stepLocal - 1e-4f));
    }

    /// <summary>
    /// y = x 参照线在坐标系框内的裁剪段（局部坐标，屏幕 y 向下所以方向是 (1,-1)）。
    /// 返回 false = 框退化 / 线不穿过框（正常坐标系不会）。
    /// </summary>
    public bool CoordinateReferenceYXSegmentLocal(out Vector2 a, out Vector2 b)
    {
        var (minX, minY, maxX, maxY) = AxisFrameLocal();
        var o = AxisOriginLocal();
        float tMin = MathF.Max(minX - o.X, o.Y - maxY);
        float tMax = MathF.Min(maxX - o.X, o.Y - minY);
        if (tMax - tMin < 1e-3f)
        {
            a = b = o;
            return false;
        }
        a = new Vector2(o.X + tMin, o.Y - tMin);
        b = new Vector2(o.X + tMax, o.Y - tMax);
        return true;
    }

    /// <summary>坐标轴端标签：普通 x/y，复平面 Re/Im。</summary>
    public static string CoordinateAxisLabel(bool complex, bool vertical)
        => complex ? (vertical ? "Im" : "Re") : (vertical ? "y" : "x");
}
