// [职责] 统一上下文面板「图像变换」单卡浮层：控件枚举、布局与命中同源（288 逻辑宽、槽位高 36）、当前状态与下一步值计算、步长档位。
// [测试] --unittest FuncTransform / --conicpaneltest

using System;
using System.Numerics;

namespace InkEngine;

/// <summary>「图像变换」单卡浮层 28 个槽位：解析式条 + 6 枚翻折/对称芯片 + 平移区（含步长胶囊）+ 横纵伸缩 + 变换顺序 + 底部栏。</summary>
internal enum FuncTransformSlot
{
    FormulaPreview = 0,
    FormulaToggle = 1,
    AbsOuter = 2,
    AbsOuterNeg = 3,
    AbsInner = 4,
    FlipXAxis = 5,
    FlipYAxis = 6,
    FlipOrigin = 7,
    StepModeToggle = 8,
    ShiftXMinus = 9,
    ShiftXValue = 10,
    ShiftXPlus = 11,
    ShiftYMinus = 12,
    ShiftYValue = 13,
    ShiftYPlus = 14,
    ScaleXThird = 15,
    ScaleXHalf = 16,
    ScaleXOne = 17,
    ScaleXTwo = 18,
    ScaleXThree = 19,
    ScaleYHalf = 20,
    ScaleYOne = 21,
    ScaleYTwo = 22,
    ScaleYThree = 23,
    OrderScaleFirst = 24,
    OrderShiftFirst = 25,
    GhostToggle = 26,
    Reset = 27,
    Count = 28,
}

internal static partial class UnifiedShapePanel
{
    public const int FuncTransformSlotCount = (int)FuncTransformSlot.Count;
    public const float FuncTransformWidthLogical = 288f;
    public const float FuncTransformPadLogical = 8f;
    public const float FuncTransformFormulaHLogical = 36f;
    public const float FuncTransformSectionHLogical = 16f;
    public const float FuncTransformStepHeaderHLogical = 36f;
    public const float FuncTransformChipHLogical = 36f;
    public const float FuncTransformRowHLogical = 36f;
    public const float FuncTransformGapLogical = 6f;
    public const float FuncTransformInnerGapLogical = 4f;
    public const float FuncTransformBottomHLogical = 36f;
    public const float FuncTransformLabelWLogical = 48f;
    public const float FuncTransformStepBtnWLogical = 40f;
    public const float FuncTransformSectionGapLogical = 6f;
    public const float FuncTransformStepModeWLogical = 96f;
    public const float FuncTransformFormulaToggleWLogical = 64f;
    public const float FuncTransformHeightLogical =
        2f * FuncTransformPadLogical
        + FuncTransformFormulaHLogical + FuncTransformGapLogical
        + FuncTransformSectionHLogical + FuncTransformChipHLogical + FuncTransformGapLogical + FuncTransformChipHLogical
        + FuncTransformSectionGapLogical
        + FuncTransformStepHeaderHLogical + FuncTransformRowHLogical + FuncTransformInnerGapLogical + FuncTransformRowHLogical
        + FuncTransformSectionGapLogical
        + FuncTransformSectionHLogical + FuncTransformRowHLogical + FuncTransformInnerGapLogical + FuncTransformRowHLogical
        + FuncTransformGapLogical
        + FuncTransformChipHLogical
        + FuncTransformSectionGapLogical
        + FuncTransformBottomHLogical;

    /// <summary>
    /// 「图像变换」单卡浮层：以函数选区让位框 avoid 为零重叠目标智能侧边避让定位（右侧→左侧→下方→上方→兜底），
    /// 再叠加用户手动拖拽偏移并夹进可见工作区（绝不拖出屏幕外、绝不压函数图像与主条）。
    /// </summary>
    public static void ComputeFuncTransform(ContextPanelLayout L, Stroke stroke, float dpi,
        in RectF viewport, float margin, in RectF avoid, Vector2 offset)
    {
        if (L == null || dpi <= 0f) return;
        var card = L.Card;
        if (card.IsEmpty) return;
        var anchor = card;
        int fi = FindItem(L, ContextItemId.FuncTransform);
        if (fi >= 0 && !L.Rects[fi].IsEmpty) anchor = L.Rects[fi];
        float dw = FuncTransformWidthLogical * dpi;
        float dh = FuncTransformHeightLogical * dpi;
        float gap = DropdownGapLogical * dpi;
        var (baseX, baseY) = PlaceAvoidPopup(avoid, card, anchor, dw, dh, gap, viewport, margin);
        float x = baseX + offset.X;
        float y = baseY + offset.Y;
        if (!viewport.IsEmpty)
        {
            float minX = viewport.MinX + margin;
            x = Math.Clamp(x, minX, MathF.Max(minX, viewport.MaxX - margin - dw));
            float yTop = viewport.MinY + margin;
            y = Math.Clamp(y, yTop, MathF.Max(yTop, viewport.MaxY - margin - dh));
        }
        L.FuncTransformPopup = new RectF { MinX = x, MinY = y, MaxX = x + dw, MaxY = y + dh };
        FillFuncTransformSlots(L, x, y, dpi);
    }

    /// <summary>图像变换单卡的可拖拽区：浮层内非可点击槽位处（顶部/区头空白 + 只读预览/数值槽位）。</summary>
    public static bool IsFuncTransformDragZone(in ContextPanelLayout L, float x, float y)
    {
        if (L.FuncTransformPopup.IsEmpty || !L.FuncTransformPopup.Contains(x, y)) return false;
        int slot = FuncTransformSlotAt(L, x, y);
        return slot < 0 || !IsFuncTransformClickable((FuncTransformSlot)slot);
    }

    private static void FillFuncTransformSlots(ContextPanelLayout L, float x, float y, float dpi)
    {
        float pad = FuncTransformPadLogical * dpi;
        float inner = (FuncTransformWidthLogical * dpi) - 2f * pad;
        float curY = y + pad;
        float secH = FuncTransformSectionHLogical * dpi;
        float stepHeaderH = FuncTransformStepHeaderHLogical * dpi;
        float chipH = FuncTransformChipHLogical * dpi;
        float rowH = FuncTransformRowHLogical * dpi;
        float g6 = FuncTransformGapLogical * dpi;
        float g4 = FuncTransformInnerGapLogical * dpi;
        float g8 = FuncTransformSectionGapLogical * dpi;
        void Set(FuncTransformSlot slot, float sx, float sy, float sw, float sh)
        {
            L.FuncTransformRects[(int)slot] = new RectF { MinX = sx, MinY = sy, MaxX = sx + sw, MaxY = sy + sh };
        }

        // 顶部：实时解析式胶囊栏 + 贴图开关芯片
        float ftW = FuncTransformFormulaToggleWLogical * dpi;
        Set(FuncTransformSlot.FormulaPreview, x + pad, curY, inner - ftW - g6, chipH);
        Set(FuncTransformSlot.FormulaToggle, x + pad + inner - ftW, curY, ftW, chipH);
        curY += chipH + g6;

        // 第 1 区：翻折与对称（3 列 × 2 行）
        curY += secH;
        float thirdW = (inner - 2f * g6) / 3f;
        Set(FuncTransformSlot.AbsOuter, x + pad, curY, thirdW, chipH);
        Set(FuncTransformSlot.AbsOuterNeg, x + pad + thirdW + g6, curY, thirdW, chipH);
        Set(FuncTransformSlot.AbsInner, x + pad + 2f * (thirdW + g6), curY, thirdW, chipH);
        curY += chipH + g6;
        Set(FuncTransformSlot.FlipXAxis, x + pad, curY, thirdW, chipH);
        Set(FuncTransformSlot.FlipYAxis, x + pad + thirdW + g6, curY, thirdW, chipH);
        Set(FuncTransformSlot.FlipOrigin, x + pad + 2f * (thirdW + g6), curY, thirdW, chipH);
        curY += chipH + g8;

        // 第 2 区：平移 h / k（区头右侧步长切换胶囊 + 两行箭头 / 方向文字 / 箭头）
        float modeW = FuncTransformStepModeWLogical * dpi;
        Set(FuncTransformSlot.StepModeToggle, x + pad + inner - modeW, curY, modeW, stepHeaderH);
        curY += stepHeaderH;
        WriteShiftRow(L, dpi, x + pad, curY, inner, rowH, xRow: true);
        curY += rowH + g4;
        WriteShiftRow(L, dpi, x + pad, curY, inner, rowH, xRow: false);
        curY += rowH + g8;

        // 第 3 区：横纵伸缩 ω（5 档）/ A（4 档）
        curY += secH;
        WriteScaleRow(L, dpi, x + pad, curY, inner, rowH, xRow: true, count: 5);
        curY += rowH + g4;
        WriteScaleRow(L, dpi, x + pad, curY, inner, rowH, xRow: false, count: 4);
        curY += rowH + g6;

        // 第 4 区：变换顺序（左侧“变换顺序”标签 + 2 列等宽分段芯片，紧凑无独立区头）
        float orderW = MathF.Max(24f * dpi, inner - FuncTransformLabelWLogical * dpi - g6);
        float halfW = (orderW - g6) * 0.5f;
        float orderX = x + pad + FuncTransformLabelWLogical * dpi + g6;
        Set(FuncTransformSlot.OrderScaleFirst, orderX, curY, halfW, chipH);
        Set(FuncTransformSlot.OrderShiftFirst, orderX + halfW + g6, curY, halfW, chipH);
        curY += chipH + g8;

        // 底部栏：原图虚线 | 复位
        float bottomHalfW = (inner - g6) * 0.5f;
        Set(FuncTransformSlot.GhostToggle, x + pad, curY, bottomHalfW, FuncTransformBottomHLogical * dpi);
        Set(FuncTransformSlot.Reset, x + pad + bottomHalfW + g6, curY, bottomHalfW, FuncTransformBottomHLogical * dpi);
    }

    private static void WriteShiftRow(ContextPanelLayout L, float dpi, float x, float y,
        float inner, float rowH, bool xRow)
    {
        float btnW = FuncTransformStepBtnWLogical * dpi;
        float g = FuncTransformGapLogical * dpi;
        float valueW = MathF.Max(24f * dpi, inner - 2f * btnW - 2f * g);
        FuncTransformSlot minus = xRow ? FuncTransformSlot.ShiftXMinus : FuncTransformSlot.ShiftYMinus;
        FuncTransformSlot value = xRow ? FuncTransformSlot.ShiftXValue : FuncTransformSlot.ShiftYValue;
        FuncTransformSlot plus = xRow ? FuncTransformSlot.ShiftXPlus : FuncTransformSlot.ShiftYPlus;
        RectF R(float rx, float rw) => new RectF { MinX = rx, MinY = y, MaxX = rx + rw, MaxY = y + rowH };
        L.FuncTransformRects[(int)minus] = R(x, btnW);
        L.FuncTransformRects[(int)value] = R(x + btnW + g, valueW);
        L.FuncTransformRects[(int)plus] = R(x + btnW + g + valueW + g, btnW);
    }

    private static void WriteScaleRow(ContextPanelLayout L, float dpi, float x, float y,
        float inner, float rowH, bool xRow, int count)
    {
        float labelW = FuncTransformLabelWLogical * dpi;
        float g = FuncTransformGapLogical * dpi;
        float g4 = FuncTransformInnerGapLogical * dpi;
        float rest = MathF.Max(4f * 24f * dpi, inner - labelW - g);
        float chipW = (rest - (count - 1) * g4) / count;
        float bx = x + labelW + g;
        int baseSlot = xRow ? (int)FuncTransformSlot.ScaleXThird : (int)FuncTransformSlot.ScaleYHalf;
        for (int i = 0; i < count; i++)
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
        => slot is not (FuncTransformSlot.FormulaPreview
            or FuncTransformSlot.ShiftXValue or FuncTransformSlot.ShiftYValue);

    public static bool IsFuncTransformActive(Stroke s, FuncTransformSlot slot)
    {
        if (s == null) return false;
        byte mask = s.FuncFlipMask;
        bool absO = (mask & ElemFuncTransform.MaskAbsOuter) != 0;
        bool absI = (mask & ElemFuncTransform.MaskAbsInner) != 0;
        bool flipX = (mask & ElemFuncTransform.MaskFlipXAxis) != 0;
        bool flipY = (mask & ElemFuncTransform.MaskFlipYAxis) != 0;
        return slot switch
        {
            FuncTransformSlot.FormulaToggle => s.FuncShowFormula,
            FuncTransformSlot.AbsOuter => absO && !flipX,
            FuncTransformSlot.AbsOuterNeg =>
                (mask & (ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis))
                == (ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis),
            FuncTransformSlot.AbsInner => absI,
            FuncTransformSlot.FlipXAxis =>
                (mask & (ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis | ElemFuncTransform.MaskFlipYAxis))
                == ElemFuncTransform.MaskFlipXAxis,
            FuncTransformSlot.FlipYAxis =>
                (mask & (ElemFuncTransform.MaskAbsInner | ElemFuncTransform.MaskFlipXAxis | ElemFuncTransform.MaskFlipYAxis))
                == ElemFuncTransform.MaskFlipYAxis,
            FuncTransformSlot.FlipOrigin =>
                (mask & (ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskAbsInner
                         | ElemFuncTransform.MaskFlipXAxis | ElemFuncTransform.MaskFlipYAxis))
                == (ElemFuncTransform.MaskFlipXAxis | ElemFuncTransform.MaskFlipYAxis),
            FuncTransformSlot.ScaleXThird => MathF.Abs(s.FuncScaleX - ElemFuncTransform.ScaleThird) < 1e-3f,
            FuncTransformSlot.ScaleXHalf or FuncTransformSlot.ScaleYHalf
                => MathF.Abs((slot == FuncTransformSlot.ScaleXHalf ? s.FuncScaleX : s.FuncScaleY) - 0.5f) < 1e-3f,
            FuncTransformSlot.ScaleXOne or FuncTransformSlot.ScaleYOne
                => MathF.Abs((slot is FuncTransformSlot.ScaleXOne ? s.FuncScaleX : s.FuncScaleY) - 1f) < 1e-3f,
            FuncTransformSlot.ScaleXTwo or FuncTransformSlot.ScaleYTwo
                => MathF.Abs((slot is FuncTransformSlot.ScaleXTwo ? s.FuncScaleX : s.FuncScaleY) - 2f) < 1e-3f,
            FuncTransformSlot.ScaleXThree or FuncTransformSlot.ScaleYThree
                => MathF.Abs((slot is FuncTransformSlot.ScaleXThree ? s.FuncScaleX : s.FuncScaleY) - 3f) < 1e-3f,
            FuncTransformSlot.OrderScaleFirst => (mask & ElemFuncTransform.MaskShiftFirst) == 0,
            FuncTransformSlot.OrderShiftFirst => (mask & ElemFuncTransform.MaskShiftFirst) != 0,
            FuncTransformSlot.GhostToggle => s.FuncShowOrigGhost,
            FuncTransformSlot.Reset => s.HasFuncTransform || !s.FuncShowOrigGhost,
            _ => false,
        };
    }

    public static string FuncTransformChipLabel(FuncTransformSlot slot) => slot switch
    {
        FuncTransformSlot.AbsOuter => "|f(x)| 去下翻上",
        FuncTransformSlot.AbsOuterNeg => "-|f(x)| 去上翻下",
        FuncTransformSlot.AbsInner => "f(|x|) 留右翻左",
        FuncTransformSlot.FlipXAxis => "-f(x) x轴对称",
        FuncTransformSlot.FlipYAxis => "f(-x) y轴对称",
        FuncTransformSlot.FlipOrigin => "-f(-x) 原点对称",
        _ => "",
    };

    public static string FuncTransformRowLabel(FuncTransformSlot slot) => slot switch
    {
        FuncTransformSlot.ShiftXMinus or FuncTransformSlot.ShiftXValue or FuncTransformSlot.ShiftXPlus => "左右平移 h",
        FuncTransformSlot.ShiftYMinus or FuncTransformSlot.ShiftYValue or FuncTransformSlot.ShiftYPlus => "上下平移 k",
        FuncTransformSlot.ScaleXThird or FuncTransformSlot.ScaleXHalf or FuncTransformSlot.ScaleXOne
            or FuncTransformSlot.ScaleXTwo or FuncTransformSlot.ScaleXThree => "横向 ω",
        FuncTransformSlot.ScaleYHalf or FuncTransformSlot.ScaleYOne
            or FuncTransformSlot.ScaleYTwo or FuncTransformSlot.ScaleYThree => "纵向 A",
        FuncTransformSlot.OrderScaleFirst or FuncTransformSlot.OrderShiftFirst => "变换顺序",
        _ => "",
    };

    public static string FuncTransformStaticText(Stroke s, FuncTransformSlot slot) => slot switch
    {
        FuncTransformSlot.FormulaPreview => s == null ? "" : ElemFuncGeometry.FormatFormula(s),
        FuncTransformSlot.FormulaToggle => "贴图",
        FuncTransformSlot.ShiftXValue => s == null ? "原位" : ElemFuncTransform.FormatShiftXDirection(s, s.FuncShiftX),
        FuncTransformSlot.ShiftYValue => s == null ? "原位" : ElemFuncTransform.FormatShiftYDirection(s.FuncShiftY),
        FuncTransformSlot.ShiftXMinus => "←",
        FuncTransformSlot.ShiftXPlus => "→",
        FuncTransformSlot.ShiftYMinus => "↓",
        FuncTransformSlot.ShiftYPlus => "↑",
        FuncTransformSlot.ScaleXThird => "⅓",
        FuncTransformSlot.ScaleXHalf or FuncTransformSlot.ScaleYHalf => "½",
        FuncTransformSlot.ScaleXOne or FuncTransformSlot.ScaleYOne => "1",
        FuncTransformSlot.ScaleXTwo or FuncTransformSlot.ScaleYTwo => "2",
        FuncTransformSlot.ScaleXThree or FuncTransformSlot.ScaleYThree => "3",
        FuncTransformSlot.OrderScaleFirst => "先伸缩 f(ω(x-h))",
        FuncTransformSlot.OrderShiftFirst => "先平移 f(ωx-h)",
        FuncTransformSlot.GhostToggle => "原图虚线",
        FuncTransformSlot.Reset => "↺ 复位",
        _ => "",
    };

    /// <summary>UI 步长切换胶囊当前档位文案。</summary>
    public static string FuncTransformStepModeText(Stroke s, int stepMode)
    {
        if (s != null && ElemFuncTransform.IsTrigShiftKind(s.Kind))
            return stepMode == 1 ? "步长 π/4" : stepMode == 2 ? "步长 π/2" : "步长 π/6";
        return stepMode == 1 ? "步长 0.5" : "步长 1";
    }

    /// <summary>点击步长胶囊的下一档位：普通 1↔0.5；三角 π/6→π/4→π/2 循环。</summary>
    public static int NextFuncTransformStepMode(StrokeKind kind, int current)
    {
        if (ElemFuncTransform.IsTrigShiftKind(kind))
        {
            int norm = current % 3;
            if (norm < 0) norm += 3;
            return (norm + 1) % 3;
        }
        return current == 0 ? 1 : 0;
    }

    /// <summary>
    /// 根据点击槽位算出下一份完整变换状态（纯函数，无副作用）。
    /// <paramref name="stepMode"/>：普通 0=1 / 1=0.5；三角 0=π/6 / 1=π/4 / 2=π/2。
    /// </summary>
    public static bool TryNextFuncTransform(Stroke s, FuncTransformSlot slot,
        out float shiftX, out float shiftY, out float scaleX, out float scaleY,
        out byte flipMask, out bool showGhost, int stepMode = 0)
    {
        shiftX = s != null ? ElemFuncTransform.SanitizeShift(s.FuncShiftX) : 0f;
        shiftY = s != null ? ElemFuncTransform.SanitizeShift(s.FuncShiftY) : 0f;
        scaleX = s != null ? ElemFuncTransform.SanitizeScale(s.FuncScaleX) : 1f;
        scaleY = s != null ? ElemFuncTransform.SanitizeScale(s.FuncScaleY) : 1f;
        flipMask = s != null ? (byte)(s.FuncFlipMask & 0x1F) : (byte)0;
        showGhost = s == null || s.FuncShowOrigGhost;
        if (s == null || !ElemFuncTransform.Supports(s.Kind) || !IsFuncTransformClickable(slot))
            return false;
        byte flipBits = (byte)(ElemFuncTransform.MaskFlipXAxis | ElemFuncTransform.MaskFlipYAxis);
        byte ClearBits(byte m, byte bits) => (byte)(m & (0x1F ^ bits));
        switch (slot)
        {
            case FuncTransformSlot.AbsOuter:
                if ((flipMask & ElemFuncTransform.MaskAbsOuter) != 0
                    && (flipMask & ElemFuncTransform.MaskFlipXAxis) == 0)
                    flipMask = ClearBits(flipMask, ElemFuncTransform.MaskAbsOuter);
                else
                {
                    flipMask |= ElemFuncTransform.MaskAbsOuter;
                    flipMask = ClearBits(flipMask, ElemFuncTransform.MaskFlipXAxis);
                }
                return true;
            case FuncTransformSlot.AbsOuterNeg:
                if ((flipMask & (ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis))
                    == (ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis))
                    flipMask = ClearBits(flipMask, (byte)(ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis));
                else
                    flipMask |= (byte)(ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis);
                return true;
            case FuncTransformSlot.AbsInner:
                if ((flipMask & ElemFuncTransform.MaskAbsInner) != 0)
                    flipMask = ClearBits(flipMask, ElemFuncTransform.MaskAbsInner);
                else
                {
                    flipMask |= ElemFuncTransform.MaskAbsInner;
                    flipMask = ClearBits(flipMask, ElemFuncTransform.MaskFlipYAxis);
                }
                return true;
            case FuncTransformSlot.FlipXAxis:
                if ((flipMask & (ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis
                                 | ElemFuncTransform.MaskFlipYAxis))
                    == ElemFuncTransform.MaskFlipXAxis)
                    flipMask = ClearBits(flipMask, ElemFuncTransform.MaskFlipXAxis);
                else
                {
                    // 原点对称 → 纯 x 轴对称（所见即所得）
                    if ((flipMask & flipBits) == flipBits)
                        flipMask = ClearBits(flipMask, ElemFuncTransform.MaskFlipYAxis);
                    flipMask = ClearBits(flipMask, ElemFuncTransform.MaskAbsOuter);
                    flipMask |= ElemFuncTransform.MaskFlipXAxis;
                }
                return true;
            case FuncTransformSlot.FlipYAxis:
                if ((flipMask & (ElemFuncTransform.MaskAbsInner | ElemFuncTransform.MaskFlipXAxis
                                 | ElemFuncTransform.MaskFlipYAxis))
                    == ElemFuncTransform.MaskFlipYAxis)
                    flipMask = ClearBits(flipMask, ElemFuncTransform.MaskFlipYAxis);
                else
                {
                    if ((flipMask & flipBits) == flipBits)
                        flipMask = ClearBits(flipMask, ElemFuncTransform.MaskFlipXAxis);
                    flipMask = ClearBits(flipMask, ElemFuncTransform.MaskAbsInner);
                    flipMask |= ElemFuncTransform.MaskFlipYAxis;
                }
                return true;
            case FuncTransformSlot.FlipOrigin:
                if ((flipMask & 0x0F)
                    == (ElemFuncTransform.MaskFlipXAxis | ElemFuncTransform.MaskFlipYAxis))
                    flipMask = ClearBits(flipMask, flipBits);
                else
                {
                    flipMask = ClearBits(flipMask,
                        (byte)(ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskAbsInner));
                    flipMask |= (byte)(ElemFuncTransform.MaskFlipXAxis | ElemFuncTransform.MaskFlipYAxis);
                }
                return true;
            case FuncTransformSlot.ShiftXMinus:
                shiftX = ElemFuncTransform.StepShiftX(s, -1,
                    ElemFuncTransform.ShiftStepFor(s.Kind, stepMode));
                return true;
            case FuncTransformSlot.ShiftXPlus:
                shiftX = ElemFuncTransform.StepShiftX(s, 1,
                    ElemFuncTransform.ShiftStepFor(s.Kind, stepMode));
                return true;
            case FuncTransformSlot.ShiftYMinus:
                shiftY = ElemFuncTransform.StepShiftY(s, -1,
                    ElemFuncTransform.ShiftStepYFor(s.Kind, stepMode));
                return true;
            case FuncTransformSlot.ShiftYPlus:
                shiftY = ElemFuncTransform.StepShiftY(s, 1,
                    ElemFuncTransform.ShiftStepYFor(s.Kind, stepMode));
                return true;
            case FuncTransformSlot.ScaleXThird: scaleX = ElemFuncTransform.ScaleThird; return true;
            case FuncTransformSlot.ScaleXHalf: scaleX = 0.5f; return true;
            case FuncTransformSlot.ScaleXOne: scaleX = 1f; return true;
            case FuncTransformSlot.ScaleXTwo: scaleX = 2f; return true;
            case FuncTransformSlot.ScaleXThree: scaleX = 3f; return true;
            case FuncTransformSlot.ScaleYHalf: scaleY = 0.5f; return true;
            case FuncTransformSlot.ScaleYOne: scaleY = 1f; return true;
            case FuncTransformSlot.ScaleYTwo: scaleY = 2f; return true;
            case FuncTransformSlot.ScaleYThree: scaleY = 3f; return true;
            case FuncTransformSlot.OrderScaleFirst:
                flipMask &= (byte)(0x1F ^ ElemFuncTransform.MaskShiftFirst);
                return true;
            case FuncTransformSlot.OrderShiftFirst:
                flipMask |= ElemFuncTransform.MaskShiftFirst;
                return true;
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
            FuncTransformSlot.FormulaPreview => "当前解析式（实时跟随变换）",
            FuncTransformSlot.FormulaToggle => "贴图：在图上显示当前解析式",
            FuncTransformSlot.StepModeToggle => "平移步长（点击切换档位）",
            FuncTransformSlot.ShiftXMinus or FuncTransformSlot.ShiftXPlus => "左右平移 h（左加右减）",
            FuncTransformSlot.ShiftYMinus or FuncTransformSlot.ShiftYPlus => "上下平移 k（上加下减）",
            FuncTransformSlot.ShiftXValue => "左右平移当前方向与距离",
            FuncTransformSlot.ShiftYValue => "上下平移当前方向与距离",
            FuncTransformSlot.ScaleXThird or FuncTransformSlot.ScaleXHalf or FuncTransformSlot.ScaleXOne
                or FuncTransformSlot.ScaleXTwo or FuncTransformSlot.ScaleXThree
                => "横向伸缩 ω：先伸缩 f(ω(x-h)) / 先平移 f(ωx-h)",
            FuncTransformSlot.ScaleYHalf or FuncTransformSlot.ScaleYOne
                or FuncTransformSlot.ScaleYTwo or FuncTransformSlot.ScaleYThree => "纵向伸缩 A：A·f(x)",
            FuncTransformSlot.OrderScaleFirst => "先伸缩后平移：f(ω(x-h))",
            FuncTransformSlot.OrderShiftFirst => "先平移后伸缩：f(ωx-h)",
            FuncTransformSlot.GhostToggle => "变换后原图淡灰虚线残影对照",
            FuncTransformSlot.Reset => "一键复位为原函数（含变换顺序）",
            _ => "",
        };
    }
}
