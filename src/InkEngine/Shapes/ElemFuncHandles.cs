// [职责] 初等函数（反比例/指数/对数/幂函数）专属手柄位置的纯数学：控制点位置、拖动反解、经典档位吸附与胶囊读数文案。
// [测试] --unittest ElemFunc

using System;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal static class ElemFuncHandles
{
    /// <summary>同坐标系原点吸附的屏幕手感半径（逻辑像素）：16 逻辑像素（乘 DpiScale 用）。</summary>
    public const float OriginSnapRadiusLogical = 16f;

    /// <summary>幂函数拖动手柄靠近经典档位时的轻吸附容差。</summary>
    public const float PowerClassicSnapTolerance = 0.08f;

    /// <summary>底数胶囊按 e 显示的容差。</summary>
    public const float BaseETolerance = 0.03f;

    private static readonly float[] PowerClassicOrder =
        { -2f, -1f, -0.5f, 1f / 3f, 0.5f, 1f, 2f, 3f };

    private static readonly string[] PowerClassicLabels =
        { "-2", "-1", "-1/2", "1/3", "1/2", "1", "2", "3" };

    /// <summary>X/Y 视野范围手柄外拉的最小 / 最大格数（相对锁定单位格距）。</summary>
    public const float RangeMinUnits = 1.2f;
    public const float RangeMaxUnits = 20f;

    /// <summary>
    /// X 视野范围手柄（局部坐标）：坐标系显示时在正 x 轴与裁剪框右边界交点 `(O.X + halfX, O.Y)`；
    /// 坐标系隐藏时改为画在虚拟裁剪框右边中点 `(b.MaxX, midY)`（一眼区分成轻量裁剪手柄）。
    /// 拖动只改 halfX（锁定单位格距与函数参数不变），使曲线沿 x 方向伸展 / 收近。
    /// </summary>
    public static Vector2 RangeXHandleLocal(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        var o = ElemFuncGeometry.OriginLocal(s);
        var b = ElemFuncGeometry.BoxLocal(s);
        return s.ShowAxes
            ? new Vector2(b.MaxX, o.Y)
            : new Vector2(b.MaxX, (b.MinY + b.MaxY) * 0.5f);
    }

    /// <summary>
    /// Y 视野范围手柄（局部坐标）：坐标系显示时在正 y 轴与裁剪框上边界交点 `(O.X, b.MinY)`；
    /// 坐标系隐藏时改为虚拟裁剪框上边中点 `(midX, b.MinY)`。
    /// </summary>
    public static Vector2 RangeYHandleLocal(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        var o = ElemFuncGeometry.OriginLocal(s);
        var b = ElemFuncGeometry.BoxLocal(s);
        return s.ShowAxes
            ? new Vector2(o.X, b.MinY)
            : new Vector2((b.MinX + b.MaxX) * 0.5f, b.MinY);
    }

    /// <summary>负 x 轴视野范围手柄（局部坐标）：坐标系显示时 `(b.MinX, O.Y)`；隐藏时左边中点 `(b.MinX, midY)`。</summary>
    public static Vector2 RangeLeftHandleLocal(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        var o = ElemFuncGeometry.OriginLocal(s);
        var b = ElemFuncGeometry.BoxLocal(s);
        return s.ShowAxes
            ? new Vector2(b.MinX, o.Y)
            : new Vector2(b.MinX, (b.MinY + b.MaxY) * 0.5f);
    }

    /// <summary>负 y 轴视野范围手柄（局部坐标）：坐标系显示时 `(O.X, b.MaxY)`；隐藏时下边中点 `(midX, b.MaxY)`。</summary>
    public static Vector2 RangeBottomHandleLocal(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        var o = ElemFuncGeometry.OriginLocal(s);
        var b = ElemFuncGeometry.BoxLocal(s);
        return s.ShowAxes
            ? new Vector2(o.X, b.MaxY)
            : new Vector2((b.MinX + b.MaxX) * 0.5f, b.MaxY);
    }

    /// <summary>
    /// 拖负 x / 负 y 轴端手柄：只改该侧半宽 / 半高，锁定单位格距，另一侧保持不动。
    /// 返回新的正半宽 / 半高（写回 FuncNegHalfX / FuncNegHalfY）。
    /// </summary>
    public static float RangeResizeNegHalf(Stroke s, Vector2 local, bool horizontal, float lockedUnit)
    {
        if (s == null || s.Points.Count < 2) return ElemFuncGeometry.MinHalfLocal;
        var o = ElemFuncGeometry.OriginLocal(s);
        float unit = float.IsFinite(lockedUnit) && lockedUnit >= 4f
            ? lockedUnit : ElemFuncGeometry.GridUnitLocal(s);
        float minHalf = MathF.Max(ElemFuncGeometry.MinHalfLocal, unit * RangeMinUnits);
        float maxHalf = unit * RangeMaxUnits;
        float raw = horizontal ? MathF.Abs(local.X - o.X) : MathF.Abs(local.Y - o.Y);
        return Math.Clamp(raw, minHalf, maxHalf);
    }

    /// <summary>
    /// 拖动 X/Y 视野范围手柄时的反解：保持原点、另一方向半宽、锁定单位格距与 FuncParam 不变，
    /// 只把被拖方向的半宽夹到 [max(MinHalfLocal, unit × 1.2), unit × 20]。
    /// 返回写回 `Points[1]` 的新外角（只改正侧；负侧由 FuncNegHalfX/Y 独立管）。
    /// </summary>
    public static Vector2 RangeResizeCorner(Stroke s, Vector2 local, bool horizontal, float lockedUnit)
    {
        if (s == null || s.Points.Count < 2) return local;
        var o = ElemFuncGeometry.OriginLocal(s);
        var b = ElemFuncGeometry.BoxLocal(s);
        float halfX = b.MaxX - o.X;
        float halfY = o.Y - b.MinY;
        float unit = float.IsFinite(lockedUnit) && lockedUnit >= 4f
            ? lockedUnit : ElemFuncGeometry.GridUnitLocal(s);
        float minHalf = MathF.Max(ElemFuncGeometry.MinHalfLocal, unit * RangeMinUnits);
        float maxHalf = unit * RangeMaxUnits;
        if (horizontal)
        {
            float newHalfX = Math.Clamp(MathF.Abs(local.X - o.X), minHalf, maxHalf);
            return new Vector2(o.X + newHalfX, o.Y - halfY);
        }
        float newHalfY = Math.Clamp(MathF.Abs(local.Y - o.Y), minHalf, maxHalf);
        return new Vector2(o.X + halfX, o.Y - newHalfY);
    }

    /// <summary>轴端视野胶囊读数：`+x = 5.2` / `-x = -4.0` / `+y = 4.5` / `-y = -3.5`。</summary>
    public static string FormatRangeReadout(bool horizontal, float signedUnits)
    {
        string v = signedUnits.ToString("F1", CultureInfo.InvariantCulture);
        if (horizontal) return (signedUnits >= 0f ? "+x = " : "-x = ") + v;
        return (signedUnits >= 0f ? "+y = " : "-y = ") + v;
    }

    /// <summary>隐藏坐标系裁剪时的实时范围胶囊：`x ∈ [-3.5, 3.5]` / `y ∈ [-2, 4]`。</summary>
    public static string FormatClipRange(bool horizontal, float min, float max)
    {
        string lo = ElemFuncBatch2.FormatShort(min);
        string hi = ElemFuncBatch2.FormatShort(max);
        return (horizontal ? "x" : "y") + " ∈ [" + lo + ", " + hi + "]";
    }

    /// <summary>FuncParam 手柄在局部坐标中的位置（落在曲线上；超出可见框时夹到可见段）。</summary>
    public static Vector2 ParamHandleLocal(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        if (!ElemFuncGeometry.IsElemFuncKind(s.Kind)) return ElemFuncGeometry.OriginLocal(s);
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        float p = ElemFuncGeometry.EffectiveParam(s);
        switch (s.Kind)
        {
            case StrokeKind.Reciprocal:
                return ReciprocalParamLocal(o, unit, minU, maxU, minV, maxV, p);
            case StrokeKind.Exponential:
                return ExponentialParamLocal(o, unit, minU, maxU, minV, maxV, p);
            case StrokeKind.Logarithmic:
                return LogarithmicParamLocal(o, unit, minU, maxU, minV, maxV, p);
            case StrokeKind.PowerFunc:
                return PowerParamLocal(o, unit, minU, maxU, minV, maxV, p);
            case StrokeKind.Linear:
            case StrokeKind.Quadratic:
            case StrokeKind.CheckFunc:
                return ElemFuncBatch2.ParamHandleLocal(s, o, unit, minU, maxU, minV, maxV);
            case StrokeKind.CubicFunc:
                return ElemFuncCubic.ShapeHandleLocal(s, o, unit, minU, maxU, minV, maxV);
            case StrokeKind.Wave:
                return ElemFuncWave.PeakHandleLocal(s, o, unit, minU, maxU, minV, maxV);
            case StrokeKind.Sine:
            case StrokeKind.Cosine:
            case StrokeKind.Tangent:
                return ElemFuncTrig.ParamHandleLocal(s, o, unit, minU, maxU, minV, maxV);
            case StrokeKind.NormalDist:
                return ElemFuncNormal.SigmaHandleLocal(s);
            default:
                return o;
        }
    }

    /// <summary>FuncParam2 手柄（一次函数截距 b / 二次函数顶点 h,k / 正弦型平衡初相点）.位置。</summary>
    public static Vector2 FuncParam2HandleLocal(Stroke s)
    {
        if (s == null || s.Points.Count < 2) return Vector2.Zero;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (s.Kind == StrokeKind.Wave)
            return ElemFuncWave.EquilibriumHandleLocal(s, o, unit, minU, maxU, minV, maxV);
        if (s.Kind == StrokeKind.CubicFunc)
            return ElemFuncCubic.InflectionHandleLocal(s, o, unit, minU, maxU, minV, maxV);
        if (s.Kind == StrokeKind.NormalDist)
            return ElemFuncNormal.MuHandleLocal(s);
        if (s.Kind is not (StrokeKind.Linear or StrokeKind.Quadratic))
            return o;
        return ElemFuncBatch2.FuncParam2HandleLocal(s, o, unit, minU, maxU, minV, maxV);
    }

    private static Vector2 ReciprocalParamLocal(Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float k)
    {
        float absK = MathF.Abs(k);
        float sign = k >= 0f ? 1f : -1f;
        float uAbsMax = sign > 0f ? maxU : -minU;
        float vLimit = k * sign > 0f ? maxV : -minV;
        float uMin = absK / MathF.Max(vLimit, 1e-4f);
        float u;
        if (uAbsMax <= 1e-4f)
        {
            u = MathF.Max(1e-4f, uAbsMax * 0.65f);
        }
        else if (uMin >= uAbsMax)
        {
            u = uAbsMax * 0.65f;
        }
        else
        {
            float ideal = MathF.Sqrt(absK);
            if (ideal >= uMin && ideal <= uAbsMax)
            {
                u = ideal;
            }
            else
            {
                float ratio = uAbsMax / MathF.Max(uMin, 1e-4f);
                u = ratio > 1.001f
                    ? uMin * MathF.Pow(ratio, 0.65f)
                    : uMin + (uAbsMax - uMin) * 0.65f;
            }
        }
        float uu = sign * u;
        float v = absK / MathF.Max(u, 1e-4f);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, uu, v);
    }

    private static Vector2 ExponentialParamLocal(Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float a)
    {
        if (MathF.Abs(a - 1f) < 1e-4f
            || !ElemFuncGeometry.ExpRange(a, minU, maxU, maxV, out float u0, out float u1))
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, 0f, 1f);
        float u = Math.Clamp(1f, u0, u1);
        float v = MathF.Pow(a, u);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
    }

    private static Vector2 LogarithmicParamLocal(Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float a)
    {
        if (MathF.Abs(a - 1f) < 1e-4f
            || !ElemFuncGeometry.LogRange(a, maxU, minV, maxV, out float v0, out float v1))
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, 1f, 0f);
        float v = Math.Clamp(1f, v0, v1);
        float u = MathF.Pow(a, v);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
    }

    private static Vector2 PowerParamLocal(Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float alpha)
    {
        if (maxU <= 1e-4f || maxV <= 1e-4f) return o;
        if (MathF.Abs(alpha) < 0.02f)
        {
            if (maxV < 1f - 1e-4f)
                return ToLocalFirstQuadrant(o, unit, minU, maxU, minV, maxV,
                    MathF.Min(1.16f, maxU * 0.75f));
            float u0 = Math.Clamp(2f, 1e-4f, maxU);
            return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u0, 1f);
        }

        float uLo = 1e-4f;
        float uHi = maxU;
        if (alpha > 0f)
            uHi = MathF.Min(maxU, MathF.Pow(MathF.Max(maxV, 1e-4f), 1f / alpha));
        else
            uLo = MathF.Pow(MathF.Max(maxV, 1e-4f), 1f / alpha);

        if (!(uHi > 1e-4f))
            return ToLocalFirstQuadrant(o, unit, minU, maxU, minV, maxV,
                MathF.Min(1.16f, maxU * 0.75f));
        float u = 2f;
        if (u > uHi) u = uHi * 0.75f;
        if (u < 1.16f && uHi > 1.17f) u = 1.16f;
        if (u < uLo) u = uLo * 1.02f;
        if (u > uHi) u = uHi * 0.95f;
        u = Math.Clamp(u, MathF.Max(1e-4f, uLo), MathF.Max(1e-4f, uHi));
        float v = MathF.Pow(u, alpha);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, u, v);
    }

    private static Vector2 ToLocalFirstQuadrant(Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float u)
    {
        float v = MathF.Min(1f, maxV);
        return ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV,
            Math.Clamp(u, 1e-4f, maxU), v);
    }

    /// <summary>
    /// 拖动 FuncParam 手柄的指针局部坐标 → 新的函数参数（已夹到有效范围、幂函数含经典档位轻吸附）。
    /// </summary>
    public static float FuncParamFromLocal(Stroke s, Vector2 local, bool snapClassic = true)
    {
        return FuncParamFromLocal(s, local, snapClassic, out _, out _);
    }

    /// <summary>拖动 FuncParam 手柄；对勾函数会同时改 a 和 b（<paramref name="hasB"/> 为真）。</summary>
    public static float FuncParamFromLocal(Stroke s, Vector2 local, bool snapClassic,
                                           out float newB, out bool hasB)
        => FuncParamFromLocal(s, local, snapClassic, out newB, out hasB, out _, out _);

    /// <summary>拖动 FuncParam 手柄；对勾函数同时改 b，三次函数同时改 p（FuncParamD）。</summary>
    public static float FuncParamFromLocal(Stroke s, Vector2 local, bool snapClassic,
                                           out float newB, out bool hasB,
                                           out float newD, out bool hasD)
    {
        newB = float.NaN; hasB = false;
        newD = float.NaN; hasD = false;
        if (s == null || s.Points.Count < 2) return ElemFuncGeometry.EffectiveParam(s);
        if (!ElemFuncGeometry.IsElemFuncKind(s.Kind)) return ElemFuncGeometry.EffectiveParam(s);
        if (s.Kind == StrokeKind.NormalDist)
            return ElemFuncNormal.SigmaFromLocal(s, local, snapClassic);
        if (s.Kind == StrokeKind.CubicFunc)
        {
            ElemFuncCubic.ShapeFromLocal(s, local, snapClassic, out float cubicA, out float cubicP);
            newD = cubicP; hasD = true;
            return cubicA;
        }
        if (s.Kind == StrokeKind.Linear)
            return ElemFuncBatch2.LinearKFromLocal(s, local, snapClassic, out _, out _);
        if (s.Kind == StrokeKind.CheckFunc)
        {
            ElemFuncBatch2.CheckParamsFromLocal(s, local, out float a, out float b);
            newB = b; hasB = true;
            return a;
        }
        if (s.Kind == StrokeKind.Quadratic)
            return ElemFuncBatch2.QuadraticAFromLocal(s, local, snapClassic);
        if (s.Kind == StrokeKind.Wave)
        {
            float a = ElemFuncWave.PeakFromLocal(s, local, snapClassic, out float omega);
            newB = omega;
            hasB = true;
            return a;
        }
        if (ElemFuncTrig.IsKind(s.Kind))
        {
            float a = ElemFuncTrig.ParamFromLocal(s, local, snapClassic, out float omega);
            newB = omega;
            hasB = true;
            return a;
        }
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        float u = (local.X - o.X) / MathF.Max(unit, 1e-4f);
        float v = -(local.Y - o.Y) / MathF.Max(unit, 1e-4f);
        float raw;
        switch (s.Kind)
        {
            case StrokeKind.Reciprocal:
                // k = u·v：指针拖到哪一象限，乘积的符号自然把 k 从正切到负（或反过来）。
                raw = u * v;
                break;
            case StrokeKind.Exponential:
                raw = v;
                break;
            case StrokeKind.Logarithmic:
                raw = u;
                break;
            case StrokeKind.PowerFunc:
            {
                float up = MathF.Max(1.16f, u);
                float vp = MathF.Max(1e-4f, v);
                raw = MathF.Log(vp) / MathF.Log(up);
                if (!float.IsFinite(raw)) raw = ElemFuncGeometry.DefaultParam;
                if (snapClassic) raw = SnapPowerAlpha(raw);
                break;
            }
            default:
                raw = ElemFuncGeometry.EffectiveParam(s);
                break;
        }
        return ElemFuncGeometry.EffectiveParam(s.Kind, raw);
    }

    /// <summary>拖动 FuncParam2（一次函数 b / 二次函数顶点 h,k）反解。</summary>
    public static void FuncParam2FromLocal(Stroke s, Vector2 local, bool snap,
                                           out float newB, out float newC, out bool hasC)
        => FuncParam2FromLocal(s, local, snap, out newB, out newC, out hasC, out _, out _);

    /// <summary>拖动 FuncParam2；正弦型同时返回初相 φ（newC）与纵向平移 B（newD）。</summary>
    public static void FuncParam2FromLocal(Stroke s, Vector2 local, bool snap,
                                           out float newB, out float newC, out bool hasC,
                                           out float newD, out bool hasD)
    {
        newB = float.NaN; newC = float.NaN; hasC = false; newD = float.NaN; hasD = false;
        if (s == null) return;
        if (s.Kind == StrokeKind.NormalDist)
        {
            newB = ElemFuncNormal.MuFromLocal(s, local, snap);
            return;
        }
        if (s.Kind == StrokeKind.Wave)
        {
            ElemFuncWave.EquilibriumFromLocal(s, local, snap, out float phi, out float b);
            newC = phi; hasC = true;
            newD = b; hasD = true;
            return;
        }
        if (s.Kind == StrokeKind.Linear)
        {
            newB = ElemFuncBatch2.LinearBFromLocal(s, local, snap);
            return;
        }
        if (s.Kind == StrokeKind.Quadratic)
        {
            ElemFuncBatch2.QuadraticVertexFromLocal(s, local, snap, out newB, out newC);
            hasC = true;
            return;
        }
        if (s.Kind == StrokeKind.CubicFunc)
        {
            ElemFuncCubic.InflectionFromLocal(s, local, snap, out newB, out newC);
            hasC = true;
        }
    }

    /// <summary>幂函数指数 α 靠近经典 8 档（容差 0.08）时轻吸附到精确档位。</summary>
    public static float SnapPowerAlpha(float alpha)
    {
        if (!float.IsFinite(alpha)) return alpha;
        for (int i = 0; i < PowerClassicOrder.Length; i++)
            if (MathF.Abs(alpha - PowerClassicOrder[i]) < PowerClassicSnapTolerance)
                return PowerClassicOrder[i];
        return alpha;
    }

    /// <summary>反比例常驻动点 P 的 FuncPointU（数学 x，带分支符号）；只沿曲线走、不改 k。</summary>
    public static float ReciprocalPointUFromLocal(Stroke s, Vector2 local)
    {
        if (s == null || s.Kind != StrokeKind.Reciprocal || s.Points.Count < 2) return float.NaN;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit,
            out float minU, out float maxU, out float minV, out float maxV);
        float u = (local.X - o.X) / MathF.Max(unit, 1e-4f);
        float k = ElemFuncGeometry.EffectiveParam(s);
        float absK = MathF.Abs(k);
        float sign = u < 0f ? -1f : 1f;
        float uAbsMax = sign > 0f ? maxU : -minU;
        float vLimit = k * sign > 0f ? maxV : -minV;
        float xMin = absK / MathF.Max(vLimit, 1e-4f);
        float lo = MathF.Min(xMin, uAbsMax);
        float hi = MathF.Max(lo, uAbsMax);
        float x = Math.Clamp(MathF.Abs(u), lo, hi);
        return sign * x;
    }

    /// <summary>手柄胶囊读数文案（k = 2.0 / a = e / α = 1/2 等）。</summary>
    public static string FormatParamReadout(StrokeKind kind, float value)
    {
        switch (kind)
        {
            case StrokeKind.Reciprocal:
                return "k = " + value.ToString("F1", CultureInfo.InvariantCulture);
            case StrokeKind.Exponential:
            case StrokeKind.Logarithmic:
            {
                float a = ElemFuncGeometry.EffectiveParam(kind, value);
                if (MathF.Abs(a - MathF.E) < BaseETolerance) return "a = e";
                return "a = " + a.ToString("0.##", CultureInfo.InvariantCulture);
            }
            case StrokeKind.PowerFunc:
            {
                float alpha = ElemFuncGeometry.EffectiveParam(kind, value);
                if (TryPowerClassicLabel(alpha, out string label)) return "α = " + label;
                return "α = " + alpha.ToString("F2", CultureInfo.InvariantCulture);
            }
            case StrokeKind.Linear:
                return "k = " + ElemFuncBatch2.FormatShort(value);
            case StrokeKind.Quadratic:
                return "a = " + ElemFuncBatch2.FormatShort(value);
            case StrokeKind.CheckFunc:
                return "a = " + ElemFuncBatch2.FormatShort(value);
            case StrokeKind.CubicFunc:
                return "a = " + ElemFuncBatch2.FormatShort(value);
            case StrokeKind.NormalDist:
                return ElemFuncNormal.FormatSigmaReadout(value);
            default:
                return "";
        }
    }

    /// <summary>幂函数经典档位文案（精确档位 / 容差 0.02 内）。</summary>
    public static bool TryPowerClassicLabel(float alpha, out string label)
    {
        label = "";
        for (int i = 0; i < PowerClassicOrder.Length; i++)
        {
            if (MathF.Abs(alpha - PowerClassicOrder[i]) > 0.02f) continue;
            label = PowerClassicLabels[i];
            return true;
        }
        return false;
    }

    /// <summary>底数图标的短文案（下拉 / 面板显示用）。</summary>
    public static string FormatBaseShort(float value)
    {
        float a = ElemFuncGeometry.EffectiveParam(StrokeKind.Exponential, value);
        if (MathF.Abs(a - MathF.E) < BaseETolerance) return "e";
        int rounded = (int)MathF.Round(a);
        if (MathF.Abs(a - rounded) < 0.002f && rounded >= 1)
            return rounded.ToString(CultureInfo.InvariantCulture);
        if (MathF.Abs(a - 0.5f) < 0.002f) return "1/2";
        if (MathF.Abs(a - 1f / 3f) < 0.002f) return "1/3";
        return a.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
