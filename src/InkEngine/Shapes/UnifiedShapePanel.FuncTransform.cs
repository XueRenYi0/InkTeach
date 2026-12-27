// [职责] 统一上下文面板「更多 → 图像变换 ▸」紧凑子面板：控件枚举、布局与命中同源、当前状态与下一步值计算。
// [测试] --unittest FuncTransform / --conicpaneltest

using System;

namespace InkEngine;

/// <summary>「图像变换」浮层卡片内 20 个槽位（2×2 翻折芯片 + 2 行平移 + 2 行伸缩 + 底部栏）。</summary>
internal enum FuncTransformSlot
{
    AbsOuter = 0,
    AbsInner = 1,
    FlipXAxis = 2,
    FlipYAxis = 3,
    ShiftXMinus = 4,
    ShiftXValue = 5,
    ShiftXPlus = 6,
    ShiftYMinus = 7,
    ShiftYValue = 8,
    ShiftYPlus = 9,
    ScaleXHalf = 10,
    ScaleXOne = 11,
    ScaleXTwo = 12,
    ScaleXThree = 13,
    ScaleYHalf = 14,
    ScaleYOne = 15,
    ScaleYTwo = 16,
    ScaleYThree = 17,
    GhostToggle = 18,
    Reset = 19,
}

internal static partial class UnifiedShapePanel
{
    public const int FuncTransformSlotCount = 20;
    public const float FuncTransformWidthLogical = 248f;
    public const float FuncTransformHeightLogical = 360f;
    public const float FuncTransformPadLogical = 10f;
    public const float FuncTransformSectionHLogical = 18f;
    public const float FuncTransformChipHLogical = 36f;
    public const float FuncTransformRowHLogical = 36f;
    public const float FuncTransformGapLogical = 6f;
    public const float FuncTransformInnerGapLogical = 4f;
    public const float FuncTransformBottomHLogical = 34f;
    public const float FuncTransformLabelWLogical = 64f;
    public const float FuncTransformStepBtnWLogical = 32f;
    public const float FuncTransformSectionGapLogical = 8f;

    /// <summary>「图像变换」浮层布局：紧贴「更多」弹层侧边（放不下翻到左侧），再夹进可见工作区防裁切。</summary>
    public static void ComputeFuncTransform(ContextPanelLayout L, Stroke stroke, float dpi,
        in RectF viewport, float margin)
    {
        if (L == null || dpi <= 0f) return;
        var anchor = !L.MorePopup.IsEmpty ? L.MorePopup : L.Card;
        if (anchor.IsEmpty) return;
        float pad = FuncTransformPadLogical * dpi;
        float dw = FuncTransformWidthLogical * dpi;
        float dh = FuncTransformHeightLogical * dpi;
        float sideGap = 8f * dpi;
        float x = anchor.MaxX + sideGap;
        float y = anchor.MinY;
        ClampFuncTransformPopup(ref x, ref y, dw, dh, anchor, sideGap, viewport, margin);
        L.FuncTransformPopup = new RectF { MinX = x, MinY = y, MaxX = x + dw, MaxY = y + dh };
        FillFuncTransformSlots(L, x, y, dpi);
    }

    private static void ClampFuncTransformPopup(ref float x, ref float y,
        float dw, float dh, in RectF anchor, float sideGap, in RectF viewport, float margin)
    {
        if (viewport.IsEmpty) return;
        float minX = viewport.MinX + margin, maxX = viewport.MaxX - margin;
        float minY = viewport.MinY + margin, maxY = viewport.MaxY - margin;
        if (x + dw > maxX + 0.01f) x = anchor.MinX - sideGap - dw;
        if (x < minX) x = minX;
        if (x + dw > maxX) x = MathF.Max(minX, maxX - dw);
        if (y + dh > maxY + 0.01f) y = maxY - dh;
        if (y < minY) y = minY;
    }

    private static void FillFuncTransformSlots(ContextPanelLayout L, float x, float y, float dpi)
    {
        float pad = FuncTransformPadLogical * dpi;
        float inner = (FuncTransformWidthLogical * dpi) - 2f * pad;
        float curY = y + pad;
        float secH = FuncTransformSectionHLogical * dpi;
        float chipH = FuncTransformChipHLogical * dpi;
        float rowH = FuncTransformRowHLogical * dpi;
        float g6 = FuncTransformGapLogical * dpi;
        float g4 = FuncTransformInnerGapLogical * dpi;
        float g8 = FuncTransformSectionGapLogical * dpi;
        void Set(FuncTransformSlot slot, float sx, float sy, float sw, float sh)
        {
            L.FuncTransformRects[(int)slot] = new RectF { MinX = sx, MinY = sy, MaxX = sx + sw, MaxY = sy + sh };
        }

        // 第 1 区：翻折与对称（2×2 芯片）
        curY += secH;
        float halfW = (inner - g6) * 0.5f;
        Set(FuncTransformSlot.AbsOuter, x + pad, curY, halfW, chipH);
        Set(FuncTransformSlot.AbsInner, x + pad + halfW + g6, curY, halfW, chipH);
        curY += chipH + g6;
        Set(FuncTransformSlot.FlipXAxis, x + pad, curY, halfW, chipH);
        Set(FuncTransformSlot.FlipYAxis, x + pad + halfW + g6, curY, halfW, chipH);
        curY += chipH + g8;

        // 第 2 区：平移 h / k（各一行：标签 [-] 当前值 [+]）
        curY += secH;
        FillShiftRow(L, dpi, x + pad, curY, inner, rowH, true, curY + rowH + g4);
        curY += rowH + g4 + rowH + g8;

        // 第 3 区：横纵伸缩 ω / A（各一行 4 枚高中高频档位芯片）
        curY += secH;
        FillScaleRow(L, dpi, x + pad, curY, inner, rowH, true, curY + rowH + g4);
        curY += rowH + g4 + rowH + g6;

        // 底部栏：原图虚线 | 复位
        Set(FuncTransformSlot.GhostToggle, x + pad, curY, halfW, FuncTransformBottomHLogical * dpi);
        Set(FuncTransformSlot.Reset, x + pad + halfW + g6, curY, halfW, FuncTransformBottomHLogical * dpi);
    }

    private static void FillShiftRow(ContextPanelLayout L, float dpi, float x, float y,
        float inner, float rowH, bool xRow, float secondRowY)
    {
        WriteShiftRow(L, dpi, x, y, inner, rowH, xRow);
        WriteShiftRow(L, dpi, x, secondRowY, inner, rowH, !xRow);
    }

    private static void WriteShiftRow(ContextPanelLayout L, float dpi, float x, float y,
        float inner, float rowH, bool xRow)
    {
        float labelW = FuncTransformLabelWLogical * dpi;
        float btnW = FuncTransformStepBtnWLogical * dpi;
        float g = FuncTransformGapLogical * dpi;
        float valueW = MathF.Max(24f * dpi, inner - labelW - 2f * btnW - 3f * g);
        float bx = x + labelW + g;
        FuncTransformSlot minus = xRow ? FuncTransformSlot.ShiftXMinus : FuncTransformSlot.ShiftYMinus;
        FuncTransformSlot value = xRow ? FuncTransformSlot.ShiftXValue : FuncTransformSlot.ShiftYValue;
        FuncTransformSlot plus = xRow ? FuncTransformSlot.ShiftXPlus : FuncTransformSlot.ShiftYPlus;
        RectF R(float rx, float rw) => new RectF { MinX = rx, MinY = y, MaxX = rx + rw, MaxY = y + rowH };
        L.FuncTransformRects[(int)minus] = R(bx, btnW);
        L.FuncTransformRects[(int)value] = R(bx + btnW + g, valueW);
        L.FuncTransformRects[(int)plus] = R(bx + btnW + g + valueW + g, btnW);
    }

    private static void FillScaleRow(ContextPanelLayout L, float dpi, float x, float y,
        float inner, float rowH, bool xRow, float secondRowY)
    {
        WriteScaleRow(L, dpi, x, y, inner, rowH, xRow);
        WriteScaleRow(L, dpi, x, secondRowY, inner, rowH, !xRow);
    }

    private static void WriteScaleRow(ContextPanelLayout L, float dpi, float x, float y,
        float inner, float rowH, bool xRow)
    {
        float labelW = FuncTransformLabelWLogical * dpi;
        float g = FuncTransformGapLogical * dpi;
        float g4 = FuncTransformInnerGapLogical * dpi;
        float rest = MathF.Max(4f * 24f * dpi, inner - labelW - g);
        float chipW = (rest - 3f * g4) / 4f;
        float bx = x + labelW + g;
        int baseSlot = (int)(xRow ? FuncTransformSlot.ScaleXHalf : FuncTransformSlot.ScaleYHalf);
        for (int i = 0; i < 4; i++)
        {
            float rx = bx + i * (chipW + g4);
            L.FuncTransformRects[baseSlot + i] = new RectF
            {
                MinX = rx, MinY = y, MaxX = rx + chipW, MaxY = y + rowH,
            };
        }
    }

    /// <summary>命中「图像变换」浮层里的槽位（非浮层内返回 -1；浮层空白也返回 -1）。</summary>
    public static int FuncTransformSlotAt(in ContextPanelLayout L, float x, float y)
    {
        if (L.FuncTransformPopup.IsEmpty || !L.FuncTransformPopup.Contains(x, y)) return -1;
        for (int i = 0; i < FuncTransformSlotCount; i++)
            if (L.FuncTransformRects[i].Contains(x, y)) return i;
        return -1;
    }

    public static bool IsFuncTransformClickable(FuncTransformSlot slot)
        => slot is not (FuncTransformSlot.ShiftXValue or FuncTransformSlot.ShiftYValue);

    public static bool IsFuncTransformActive(Stroke s, FuncTransformSlot slot)
    {
        if (s == null) return false;
        return slot switch
        {
            FuncTransformSlot.AbsOuter => (s.FuncFlipMask & ElemFuncTransform.MaskAbsOuter) != 0,
            FuncTransformSlot.AbsInner => (s.FuncFlipMask & ElemFuncTransform.MaskAbsInner) != 0,
            FuncTransformSlot.FlipXAxis => (s.FuncFlipMask & ElemFuncTransform.MaskFlipXAxis) != 0,
            FuncTransformSlot.FlipYAxis => (s.FuncFlipMask & ElemFuncTransform.MaskFlipYAxis) != 0,
            FuncTransformSlot.ScaleXHalf or FuncTransformSlot.ScaleYHalf
                => MathF.Abs((slot == FuncTransformSlot.ScaleXHalf ? s.FuncScaleX : s.FuncScaleY) - 0.5f) < 1e-3f,
            FuncTransformSlot.ScaleXOne or FuncTransformSlot.ScaleYOne
                => MathF.Abs((slot is FuncTransformSlot.ScaleXOne ? s.FuncScaleX : s.FuncScaleY) - 1f) < 1e-3f,
            FuncTransformSlot.ScaleXTwo or FuncTransformSlot.ScaleYTwo
                => MathF.Abs((slot is FuncTransformSlot.ScaleXTwo ? s.FuncScaleX : s.FuncScaleY) - 2f) < 1e-3f,
            FuncTransformSlot.ScaleXThree or FuncTransformSlot.ScaleYThree
                => MathF.Abs((slot is FuncTransformSlot.ScaleXThree ? s.FuncScaleX : s.FuncScaleY) - 3f) < 1e-3f,
            FuncTransformSlot.GhostToggle => s.FuncShowOrigGhost,
            FuncTransformSlot.Reset => s.HasFuncTransform || !s.FuncShowOrigGhost,
            _ => false,
        };
    }

    public static string FuncTransformChipLabel(FuncTransformSlot slot) => slot switch
    {
        FuncTransformSlot.AbsOuter => "|f(x)| 去下翻上",
        FuncTransformSlot.AbsInner => "f(|x|) 留右翻左",
        FuncTransformSlot.FlipXAxis => "-f(x) 翻下",
        FuncTransformSlot.FlipYAxis => "f(-x) 翻左",
        _ => "",
    };

    public static string FuncTransformRowLabel(FuncTransformSlot slot) => slot switch
    {
        FuncTransformSlot.ShiftXValue => "左右平移 h",
        FuncTransformSlot.ShiftYValue => "上下平移 k",
        FuncTransformSlot.ScaleXHalf => "横向 ω",
        FuncTransformSlot.ScaleYHalf => "纵向 A",
        _ => "",
    };

    public static string FuncTransformStaticText(Stroke s, FuncTransformSlot slot) => slot switch
    {
        FuncTransformSlot.ShiftXValue => ElemFuncTransform.FormatShiftX(s, s.FuncShiftX),
        FuncTransformSlot.ShiftYValue => ElemFuncTransform.FormatShiftY(s.FuncShiftY),
        FuncTransformSlot.ShiftXMinus or FuncTransformSlot.ShiftYMinus => "−",
        FuncTransformSlot.ShiftXPlus or FuncTransformSlot.ShiftYPlus => "+",
        FuncTransformSlot.ScaleXHalf or FuncTransformSlot.ScaleYHalf => "½",
        FuncTransformSlot.ScaleXOne or FuncTransformSlot.ScaleYOne => "1",
        FuncTransformSlot.ScaleXTwo or FuncTransformSlot.ScaleYTwo => "2",
        FuncTransformSlot.ScaleXThree or FuncTransformSlot.ScaleYThree => "3",
        FuncTransformSlot.GhostToggle => "原图虚线",
        FuncTransformSlot.Reset => "↺ 复位",
        _ => "",
    };

    /// <summary>
    /// 根据点击槽位算出下一份完整变换状态（纯函数，无副作用）。
    /// </summary>
    public static bool TryNextFuncTransform(Stroke s, FuncTransformSlot slot,
        out float shiftX, out float shiftY, out float scaleX, out float scaleY,
        out byte flipMask, out bool showGhost)
    {
        shiftX = s != null ? ElemFuncTransform.SanitizeShift(s.FuncShiftX) : 0f;
        shiftY = s != null ? ElemFuncTransform.SanitizeShift(s.FuncShiftY) : 0f;
        scaleX = s != null ? ElemFuncTransform.SanitizeScale(s.FuncScaleX) : 1f;
        scaleY = s != null ? ElemFuncTransform.SanitizeScale(s.FuncScaleY) : 1f;
        flipMask = s != null ? (byte)(s.FuncFlipMask & 15) : (byte)0;
        showGhost = s == null || s.FuncShowOrigGhost;
        if (s == null || !ElemFuncTransform.Supports(s.Kind) || !IsFuncTransformClickable(slot))
            return false;
        switch (slot)
        {
            case FuncTransformSlot.AbsOuter: flipMask ^= ElemFuncTransform.MaskAbsOuter; return true;
            case FuncTransformSlot.AbsInner: flipMask ^= ElemFuncTransform.MaskAbsInner; return true;
            case FuncTransformSlot.FlipXAxis: flipMask ^= ElemFuncTransform.MaskFlipXAxis; return true;
            case FuncTransformSlot.FlipYAxis: flipMask ^= ElemFuncTransform.MaskFlipYAxis; return true;
            case FuncTransformSlot.ShiftXMinus: shiftX = ElemFuncTransform.StepShiftX(s, -1); return true;
            case FuncTransformSlot.ShiftXPlus: shiftX = ElemFuncTransform.StepShiftX(s, 1); return true;
            case FuncTransformSlot.ShiftYMinus: shiftY = ElemFuncTransform.StepShiftY(s, -1); return true;
            case FuncTransformSlot.ShiftYPlus: shiftY = ElemFuncTransform.StepShiftY(s, 1); return true;
            case FuncTransformSlot.ScaleXHalf: scaleX = 0.5f; return true;
            case FuncTransformSlot.ScaleXOne: scaleX = 1f; return true;
            case FuncTransformSlot.ScaleXTwo: scaleX = 2f; return true;
            case FuncTransformSlot.ScaleXThree: scaleX = 3f; return true;
            case FuncTransformSlot.ScaleYHalf: scaleY = 0.5f; return true;
            case FuncTransformSlot.ScaleYOne: scaleY = 1f; return true;
            case FuncTransformSlot.ScaleYTwo: scaleY = 2f; return true;
            case FuncTransformSlot.ScaleYThree: scaleY = 3f; return true;
            case FuncTransformSlot.GhostToggle: showGhost = !showGhost; return true;
            case FuncTransformSlot.Reset:
                shiftX = 0f; shiftY = 0f; scaleX = 1f; scaleY = 1f;
                flipMask = 0; showGhost = true;
                return true;
            default:
                return false;
        }
    }

    public static string FuncTransformTooltipTitle(int slot)
    {
        if (slot < 0 || slot >= FuncTransformSlotCount) return "";
        var s = (FuncTransformSlot)slot;
        string chip = FuncTransformChipLabel(s);
        if (chip.Length > 0) return chip;
        return s switch
        {
            FuncTransformSlot.ShiftXMinus or FuncTransformSlot.ShiftXPlus => "左右平移 h（左加右减）",
            FuncTransformSlot.ShiftYMinus or FuncTransformSlot.ShiftYPlus => "上下平移 k（上加下减）",
            FuncTransformSlot.ScaleXHalf or FuncTransformSlot.ScaleXOne
                or FuncTransformSlot.ScaleXTwo or FuncTransformSlot.ScaleXThree => "横向伸缩 ω：f(ω(x − h))",
            FuncTransformSlot.ScaleYHalf or FuncTransformSlot.ScaleYOne
                or FuncTransformSlot.ScaleYTwo or FuncTransformSlot.ScaleYThree => "纵向伸缩 A：A·f(x)",
            FuncTransformSlot.GhostToggle => "变换后原图淡灰虚线残影对照",
            FuncTransformSlot.Reset => "一键复位为原函数",
            _ => "",
        };
    }
}
