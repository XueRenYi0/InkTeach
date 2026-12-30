// [职责] 统一上下文面板的收官增强 2 扩展（自定义函数表达式）：主行 [坐标系][编辑公式][图像变换][更多] + 溢出 [切线/解析式/网格/区间最值]
// + M3 含参函数参数滑块副行纯几何（ParamSliderLayout / 吸附反解 / 量程循环，绘制与命中同源）。
// [测试] --unittest CustomFuncAndTemplates / --conicpaneltest

using System;

namespace InkEngine;

/// <summary>参数滑块副行可点击槽位（顺序与左→右绘制一致；Value 只显示不可点）。</summary>
internal enum ParamSliderSlot
{
    None = 0,
    Play = 1,
    Value = 2,
    Minus = 3,
    Track = 4,
    Plus = 5,
    Range = 6,
}

/// <summary>
/// M3 参数滑块副行纯几何（全部画布坐标，已乘 FurnitureDpi）。绘制、命中、悬停都读同一份。
/// </summary>
internal readonly struct ParamSliderLayout
{
    public readonly RectF Play, Value, Minus, Track, Plus, Range;
    /// <summary>轨道取值端点 x（内缩拇指半径，极值处拇指不出槽位）。</summary>
    public readonly float TrackX0, TrackX1, TrackY;
    public readonly float RangeValue;

    public ParamSliderLayout(RectF play, RectF value, RectF minus, RectF track, RectF plus,
        RectF range, float trackX0, float trackX1, float trackY, float rangeValue)
    {
        Play = play; Value = value; Minus = minus; Track = track; Plus = plus; Range = range;
        TrackX0 = trackX0; TrackX1 = trackX1; TrackY = trackY; RangeValue = rangeValue;
    }

    public bool IsEmpty => Track.IsEmpty;
}

internal static partial class UnifiedShapePanel
{
    // ---- 自定义函数（主行：收起 / 坐标系 / 编辑公式 / 图像变换 / 更多；溢出：切线 / 解析式 / 网格 / 区间最值；底部固定设为默认样式）----
    private static readonly ContextItem FuncEditExprItem =
        new(ContextItemId.FuncEditExpr, ContextItemKind.Action, "编辑公式", IconBtnLogical);

    private static readonly ContextItem[] CustomFuncMath =
    {
        AxesItem,
        FuncEditExprItem,
        FuncTransformItem,
        MoreMathItem,
    };

    private static readonly ContextItemId[] CustomFuncOverflow =
    {
        ContextItemId.FuncDerivative,
        ContextItemId.FuncCriticalPoints,
        ContextItemId.FuncScanLine,
        ContextItemId.FuncTangent,
        ContextItemId.FuncFormula,
        ContextItemId.AxesGrid,
        ContextItemId.FuncInterval,
    };

    // =====================================================================
    //  M3 含参函数参数滑块副行（纯几何 + 吸附 / 反解）
    // =====================================================================

    /// <summary>含参滑块副行卡片最小逻辑宽：336dp（轨道 ≥110dp，按钮好点）。</summary>
    public const float ParamPanelMinWidthLogical = 336f;
    public const float ParamControlHLogical = 28f;
    public const float ParamPlayWLogical = 30f;
    public const float ParamValueWLogical = 54f;
    public const float ParamStepWLogical = 26f;
    public const float ParamRangeWLogical = 38f;
    public const float ParamGapLogical = 4f;
    public const float ParamPadLogical = 8f;
    public const float ParamThumbRadiusLogical = 7f;
    public const float ParamStep = 0.1f;
    public const float ParamClassicSnapTolerance = 0.08f;

    /// <summary>量程循环顺序：±5 → ±10 → ±2 → ±5。</summary>
    public static readonly float[] ParamRangeCycle =
    {
        ElemFuncCustom.ParamRangeMid, ElemFuncCustom.ParamRangeLarge, ElemFuncCustom.ParamRangeSmall,
    };

    public static bool HasParamRow(Stroke s)
        => s != null && s.Kind == StrokeKind.CustomFunc && ElemFuncCustom.UsesParamA(s.CustomFuncExpr);

    /// <summary>按当前选中对象与面板布局取参数滑块几何（没开副行返回空布局）。</summary>
    public static ParamSliderLayout ParamSliderFor(Stroke s, ContextPanelLayout L, float dpi)
    {
        if (!HasParamRow(s) || L == null || L.ExtraRect.IsEmpty || dpi <= 0f) return default;
        return ComputeParamSlider(L.ExtraRect, dpi, s.CustomFuncParamRange);
    }

    /// <summary>纯几何：把 ExtraRect 切成 [▶/⏸][a = …][−][======●======][+][±5]。</summary>
    public static ParamSliderLayout ComputeParamSlider(in RectF extraRect, float dpi, float range)
    {
        if (extraRect.IsEmpty || dpi <= 0f) return default;
        var box = extraRect;
        float h = box.MaxY - box.MinY;
        float ctrlH = MathF.Min(ParamControlHLogical * dpi, MathF.Max(1f, h));
        float y = box.MinY + (h - ctrlH) * 0.5f;
        float pad = ParamPadLogical * dpi;
        float gap = ParamGapLogical * dpi;
        float playW = ParamPlayWLogical * dpi;
        float valueW = ParamValueWLogical * dpi;
        float stepW = ParamStepWLogical * dpi;
        float rangeW = ParamRangeWLogical * dpi;

        float x = box.MinX + pad;
        RectF Make(float left, float width)
        {
            float right = MathF.Min(box.MaxX, left + width);
            return new RectF { MinX = left, MinY = y, MaxX = MathF.Max(left, right), MaxY = y + ctrlH };
        }

        var play = Make(x, playW);
        x = play.MaxX + gap;
        var value = Make(x, valueW);
        x = value.MaxX + gap;
        var minus = Make(x, stepW);

        float rangeMin = box.MaxX - pad - rangeW;
        var rangeRect = Make(rangeMin, rangeW);
        float plusMin = rangeRect.MinX - gap - stepW;
        var plus = Make(plusMin, stepW);
        float trackLeft = MathF.Max(minus.MaxX + gap, box.MinX);
        float trackRight = MathF.Max(trackLeft, plus.MinX - gap);
        var track = new RectF { MinX = trackLeft, MinY = y, MaxX = trackRight, MaxY = y + ctrlH };

        float thumbR = ParamThumbRadiusLogical * dpi;
        float trackX0 = track.MinX + thumbR;
        float trackX1 = MathF.Max(trackX0, track.MaxX - thumbR);
        return new ParamSliderLayout(play, value, minus, track, plus, rangeRect,
            trackX0, trackX1, y + ctrlH * 0.5f, ElemFuncCustom.NormalizeParamRange(range));
    }

    public static ParamSliderSlot ParamSlotAt(in ParamSliderLayout L, float x, float y)
    {
        if (L.IsEmpty) return ParamSliderSlot.None;
        if (L.Play.Contains(x, y)) return ParamSliderSlot.Play;
        if (L.Minus.Contains(x, y)) return ParamSliderSlot.Minus;
        if (L.Track.Contains(x, y)) return ParamSliderSlot.Track;
        if (L.Plus.Contains(x, y)) return ParamSliderSlot.Plus;
        if (L.Range.Contains(x, y)) return ParamSliderSlot.Range;
        if (L.Value.Contains(x, y)) return ParamSliderSlot.Value;
        return ParamSliderSlot.None;
    }

    public static float ClampParamA(float a, float range)
    {
        float r = ElemFuncCustom.NormalizeParamRange(range);
        float v = float.IsFinite(a) ? a : 0f;
        return Math.Clamp(v, -r, r);
    }

    /// <summary>
    /// 滑块吸附：先强吸附经典值 0 / ±1 / ±2 / ±e（≤ 容差且不越量程），否则落到 0.1 步进并夹进 [-R, R]。
    /// </summary>
    public static float SnapParamA(float raw, float range)
    {
        float r = ElemFuncCustom.NormalizeParamRange(range);
        if (!float.IsFinite(raw)) raw = 0f;
        float v = Math.Clamp(raw, -r, r);
        float best = 0f, bestD = float.MaxValue;
        bool found = false;
        void Consider(float c)
        {
            if (MathF.Abs(c) > r + 1e-4f) return;
            float d = MathF.Abs(v - c);
            if (d <= ParamClassicSnapTolerance + 1e-5f && d < bestD)
            {
                bestD = d;
                best = c;
                found = true;
            }
        }
        Consider(0f);
        Consider(1f); Consider(-1f);
        Consider(2f); Consider(-2f);
        Consider(MathF.E); Consider(-MathF.E);
        if (found) return best;
        float q = MathF.Round(v / ParamStep) * ParamStep;
        q = Math.Clamp(q, -r, r);
        if (MathF.Abs(q) < ParamStep * 0.5f) q = 0f;
        return MathF.Round(q, 1);
    }

    /// <summary>步进按钮 ±0.1（0.1 网格吸附，夹进量程，保留经典值 ±e 不因步进而跳变）。</summary>
    public static float StepParamA(float a, float range, int dir)
    {
        float r = ElemFuncCustom.NormalizeParamRange(range);
        float v = float.IsFinite(a) ? a : 0f;
        float next = v + (dir >= 0 ? ParamStep : -ParamStep);
        next = MathF.Round(next / ParamStep) * ParamStep;
        next = Math.Clamp(next, -r, r);
        if (MathF.Abs(next) < ParamStep * 0.5f) next = 0f;
        return MathF.Round(next, 1);
    }

    /// <summary>量程循环：±5 → ±10 → ±2 → ±5。</summary>
    public static float NextParamRange(float range)
    {
        float r = ElemFuncCustom.NormalizeParamRange(range);
        if (MathF.Abs(r - ElemFuncCustom.ParamRangeMid) < 0.25f) return ElemFuncCustom.ParamRangeLarge;
        if (MathF.Abs(r - ElemFuncCustom.ParamRangeLarge) < 0.25f) return ElemFuncCustom.ParamRangeSmall;
        return ElemFuncCustom.ParamRangeMid;
    }

    /// <summary>轨道 x 坐标反解参数 a（含经典值强吸附）。</summary>
    public static float ParamAFromX(in ParamSliderLayout L, float x, float range)
    {
        float r = ElemFuncCustom.NormalizeParamRange(range);
        float span = L.TrackX1 - L.TrackX0;
        if (!(span > 1e-4f)) return 0f;
        float t = Math.Clamp((x - L.TrackX0) / span, 0f, 1f);
        return SnapParamA(-r + 2f * r * t, r);
    }

    /// <summary>参数 a → 轨道 x 坐标（绘制拇指与反解同源）。</summary>
    public static float ParamXOfValue(in ParamSliderLayout L, float a, float range)
    {
        float r = ElemFuncCustom.NormalizeParamRange(range);
        float span = L.TrackX1 - L.TrackX0;
        float v = ClampParamA(a, r);
        float t = r > 1e-6f ? Math.Clamp((v + r) / (2f * r), 0f, 1f) : 0.5f;
        return L.TrackX0 + span * t;
    }
}
