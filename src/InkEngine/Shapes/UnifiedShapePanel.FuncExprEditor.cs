// [职责] 自定义函数一体化公式编辑器浮层：51 槽位枚举、布局与命中同源（384 逻辑宽、按钮 ≥36dp、8 列键盘每键 43×36dp）、键盘键帽文案与插入文本映射。
// [测试] --unittest CustomFuncAndTemplates / --conicpaneltest

using System;
using System.Numerics;

namespace InkEngine;

internal enum FuncExprSlot
{
    Close = 0,
    Input = 1,
    Clear = 2,
    Tab0 = 3,
    Tab1 = 4,
    Tab2 = 5,
    Tab3 = 6,
    Preset0 = 7,
    Preset1 = 8,
    Preset2 = 9,
    Preset3 = 10,
    Preset4 = 11,
    Preset5 = 12,
    Preset6 = 13,
    Preset7 = 14,
    // ---- 科学函数行（8 键）----
    KeyE = 15,
    KeyLn = 16,
    KeyLg = 17,
    KeySin = 18,
    KeyCos = 19,
    KeyTan = 20,
    KeySqrt = 21,
    KeyAbs = 22,
    // ---- 变量幂次行（8 键）----
    KeyX = 23,
    KeyA = 24,
    KeySq = 25,
    KeyCube = 26,
    KeyPow = 27,
    KeyLParen = 28,
    KeyRParen = 29,
    KeyPi = 30,
    // ---- 数字运算行 A ----
    Key7 = 31,
    Key8 = 32,
    Key9 = 33,
    KeyPlus = 34,
    KeyMinus = 35,
    KeyMul = 36,
    KeyDiv = 37,
    KeyBackspace = 38,
    // ---- 数字运算行 B ----
    Key4 = 39,
    Key5 = 40,
    Key6 = 41,
    Key1 = 42,
    Key2 = 43,
    Key3 = 44,
    Key0 = 45,
    KeyDot = 46,
    // ---- 底部动作栏 ----
    CursorLeft = 47,
    CursorRight = 48,
    Cancel = 49,
    Apply = 50,
    Count = 51,
}

internal static partial class UnifiedShapePanel
{
    public const int FuncExprSlotCount = (int)FuncExprSlot.Count;
    public const float FuncExprWidthLogical = 384f;
    public const float FuncExprPadLogical = 6f;
    public const float FuncExprGapLogical = 4f;
    public const float FuncExprSectionGapLogical = 5f;
    public const float FuncExprTitleHLogical = 36f;
    public const float FuncExprInputHLogical = 40f;
    public const float FuncExprStatusHLogical = 20f;
    public const float FuncExprTabHLogical = 36f;
    public const float FuncExprPresetHLogical = 36f;
    public const float FuncExprKeyHLogical = 36f;
    public const float FuncExprBottomHLogical = 40f;
    public const float FuncExprClearWLogical = 56f;
    public const float FuncExprYLabelWLogical = 30f;
    public const int FuncExprTabCount = 4;
    public const int FuncExprPresetCols = 3;
    public const int FuncExprPresetMax = 8;
    public const int FuncExprKeyCols = 8;

    internal static readonly string[] FuncExprKeyLabels =
    {
        // 科学函数行
        "eˣ", "ln", "lg", "sin", "cos", "tan", "√", "| |",
        // 变量幂次行
        "x", "a", "²", "³", "^", "(", ")", "π",
        // 数字运算行 A
        "7", "8", "9", "+", "−", "×", "÷", "⌫",
        // 数字运算行 B
        "4", "5", "6", "1", "2", "3", "0", ".",
    };

    internal static readonly string[] FuncExprKeyInsert =
    {
        "e^", "ln()", "lg()", "sin()", "cos()", "tan()", "sqrt()", "||",
        "x", "a", "^2", "^3", "^", "(", ")", "π",
        "7", "8", "9", "+", "-", "*", "/", "",
        "4", "5", "6", "1", "2", "3", "0", ".",
    };

    internal static readonly int[] FuncExprKeyCaretOffset =
    {
        0, -1, -1, -1, -1, -1, -1, -1,
        0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0,
    };

    public static int FuncExprKeyIndexOf(int slot) => slot - (int)FuncExprSlot.KeyE;

    public static string FuncExprKeyLabel(int slot)
    {
        int k = FuncExprKeyIndexOf(slot);
        return k >= 0 && k < FuncExprKeyLabels.Length ? FuncExprKeyLabels[k] : "";
    }

    /// <summary>点击键盘键帽要插入的文本（⌫ 为独立动作，返回 ""）。</summary>
    public static string FuncExprKeyInsertText(int slot)
    {
        int k = FuncExprKeyIndexOf(slot);
        return k >= 0 && k < FuncExprKeyInsert.Length ? FuncExprKeyInsert[k] : "";
    }

    public static int FuncExprKeyCaretOffsetOf(int slot)
    {
        int k = FuncExprKeyIndexOf(slot);
        return k >= 0 && k < FuncExprKeyCaretOffset.Length ? FuncExprKeyCaretOffset[k] : 0;
    }

    public static bool IsFuncExprTabSlot(int slot)
        => slot >= (int)FuncExprSlot.Tab0 && slot <= (int)FuncExprSlot.Tab3;

    public static bool IsFuncExprPresetSlot(int slot)
        => slot >= (int)FuncExprSlot.Preset0 && slot <= (int)FuncExprSlot.Preset7;

    public static bool IsFuncExprKeySlot(int slot)
        => slot >= (int)FuncExprSlot.KeyE && slot <= (int)FuncExprSlot.KeyDot;

    public static int FuncExprPresetIndexOf(int slot) => slot - (int)FuncExprSlot.Preset0;

    public static int FuncExprTabIndexOf(int slot) => slot - (int)FuncExprSlot.Tab0;

    /// <summary>
    /// 自定义函数一体化公式编辑器浮层：以函数选区让位框 avoid 为零重叠目标智能侧边避让定位
    /// （右侧→左侧→下方→上方→兜底），再叠加用户手动拖拽偏移并夹进可见工作区。
    /// 宽固定 384dp，高随母图行数自适应。
    /// </summary>
    private static void ComputeFuncExprEditor(ContextPanelLayout L, float dpi, in RectF viewport,
        float margin, int activeTab, int presetCount, in RectF avoid, Vector2 offset)
    {
        if (L == null || dpi <= 0f || L.Card.IsEmpty) return;
        var anchor = L.Card;
        int fi = FindItem(L, ContextItemId.FuncEditExpr);
        if (fi >= 0 && !L.Rects[fi].IsEmpty) anchor = L.Rects[fi];

        int count = Math.Clamp(presetCount, 0, FuncExprPresetMax);
        int rows = Math.Clamp((count + FuncExprPresetCols - 1) / FuncExprPresetCols, 1, 3);
        float dw = FuncExprWidthLogical * dpi;
        float g = FuncExprGapLogical * dpi;
        float sg = FuncExprSectionGapLogical * dpi;
        float pad = FuncExprPadLogical * dpi;
        float dh = pad
            + FuncExprTitleHLogical * dpi + sg
            + FuncExprInputHLogical * dpi + 3f * dpi
            + FuncExprStatusHLogical * dpi + sg
            + FuncExprTabHLogical * dpi + sg
            + rows * FuncExprPresetHLogical * dpi + (rows - 1) * g + sg
            + 4f * FuncExprKeyHLogical * dpi + 3f * g + sg
            + FuncExprBottomHLogical * dpi
            + pad;

        float gap = DropdownGapLogical * dpi;
        var (baseX, baseY) = PlaceAvoidPopup(avoid, L.Card, anchor, dw, dh, gap, viewport, margin);
        float x = baseX + offset.X;
        float y = baseY + offset.Y;
        if (!viewport.IsEmpty)
        {
            float minX = viewport.MinX + margin;
            x = Math.Clamp(x, minX, MathF.Max(minX, viewport.MaxX - margin - dw));
            float yTop = viewport.MinY + margin;
            y = Math.Clamp(y, yTop, MathF.Max(yTop, viewport.MaxY - margin - dh));
        }
        L.FuncExprEditorPopup = new RectF { MinX = x, MinY = y, MaxX = x + dw, MaxY = y + dh };
        FillFuncExprSlots(L, x, y, dpi, activeTab, count, rows);
    }

    /// <summary>M2 公式编辑器浮层的可拖拽区：顶部标题栏非关闭按钮区 + 浮层空白区（含状态行 / 间距）。</summary>
    public static bool IsFuncExprDragZone(in ContextPanelLayout L, float x, float y)
    {
        if (L.FuncExprEditorPopup.IsEmpty || !L.FuncExprEditorPopup.Contains(x, y)) return false;
        int slot = FuncExprSlotAt(L, x, y);
        // 标题行只有 Close 一个槽位；其余非槽位区域（标题栏文字区 / 空白区）都可按住拖动。
        return slot < 0;
    }

    private static void FillFuncExprSlots(ContextPanelLayout L, float x, float y, float dpi,
        int activeTab, int presetCount, int presetRows)
    {
        float pad = FuncExprPadLogical * dpi;
        float inner = FuncExprWidthLogical * dpi - 2f * pad;
        float g = FuncExprGapLogical * dpi;
        float sg = FuncExprSectionGapLogical * dpi;
        float innerX = x + pad;
        float curY = y + pad;

        void Set(FuncExprSlot slot, float sx, float sy, float sw, float sh)
        {
            if (sw > 0f && sh > 0f)
                L.FuncExprRects[(int)slot] = new RectF { MinX = sx, MinY = sy, MaxX = sx + sw, MaxY = sy + sh };
        }

        // 1) 标题行：关闭按钮 36×36
        float closeW = 36f * dpi;
        Set(FuncExprSlot.Close, innerX + inner - closeW, curY, closeW, FuncExprTitleHLogical * dpi);
        curY += FuncExprTitleHLogical * dpi + sg;

        // 2) 公式输入区：y = [输入框] [清空]
        float clearW = FuncExprClearWLogical * dpi;
        float yLabelW = FuncExprYLabelWLogical * dpi;
        float inputH = FuncExprInputHLogical * dpi;
        float inputW = MathF.Max(60f * dpi, inner - yLabelW - g - clearW - g);
        Set(FuncExprSlot.Input, innerX + yLabelW + g, curY, inputW, inputH);
        float clearH = 36f * dpi;
        Set(FuncExprSlot.Clear, innerX + inner - clearW, curY + (inputH - clearH) * 0.5f, clearW, clearH);
        curY += inputH + 3f * dpi;

        // 3) 实时校验状态行（非点击区）
        curY += FuncExprStatusHLogical * dpi + sg;

        // 4) 4 个母图分组页签
        float tabW = (inner - 3f * g) / 4f;
        for (int i = 0; i < FuncExprTabCount; i++)
            Set(FuncExprSlot.Tab0 + i, innerX + i * (tabW + g), curY, tabW, FuncExprTabHLogical * dpi);
        curY += FuncExprTabHLogical * dpi + sg;

        // 5) 3 列母图芯片（每页最多 2~3 行 × 3 列；Plate 0-2 恒为 6 枚）
        float presetH = FuncExprPresetHLogical * dpi;
        float presetW = (inner - 2f * g) / 3f;
        for (int i = 0; i < FuncExprPresetMax; i++)
        {
            if (i >= presetCount) break;
            int row = i / FuncExprPresetCols;
            int col = i % FuncExprPresetCols;
            Set(FuncExprSlot.Preset0 + i,
                innerX + col * (presetW + g), curY + row * (presetH + g), presetW, presetH);
        }
        curY += presetRows * presetH + (presetRows - 1) * g + sg;

        // 6) 触控数学键盘：4 行 × 8 列，每键 (372-7*4)/8 = 43dp 宽 × 36dp 高（≥42×36）
        float keyW = (inner - (FuncExprKeyCols - 1) * g) / FuncExprKeyCols;
        float keyH = FuncExprKeyHLogical * dpi;
        for (int row = 0; row < 4; row++)
        {
            for (int col = 0; col < FuncExprKeyCols; col++)
            {
                int k = row * FuncExprKeyCols + col;
                Set(FuncExprSlot.KeyE + k, innerX + col * (keyW + g),
                    curY + row * (keyH + g), keyW, keyH);
            }
        }
        curY += 4f * keyH + 3f * g + sg;

        // 7) 底部动作栏：[←] [→]   [取消] [✓ 应用]
        float arrowW = 44f * dpi;
        float bottomH = FuncExprBottomHLogical * dpi;
        Set(FuncExprSlot.CursorLeft, innerX, curY, arrowW, bottomH);
        Set(FuncExprSlot.CursorRight, innerX + arrowW + g, curY, arrowW, bottomH);
        float cancelW = 104f * dpi;
        float applyW = inner - 2f * arrowW - 3f * g - cancelW;
        float rightX = innerX + 2f * arrowW + 2f * g;
        Set(FuncExprSlot.Cancel, rightX, curY, cancelW, bottomH);
        Set(FuncExprSlot.Apply, rightX + cancelW + g, curY, applyW, bottomH);
    }

    /// <summary>命中公式编辑器浮层槽位（非浮层 / 空白返回 -1）。与绘制同源：只读 FuncExprRects。</summary>
    public static int FuncExprSlotAt(in ContextPanelLayout L, float x, float y)
    {
        if (L.FuncExprEditorPopup.IsEmpty || !L.FuncExprEditorPopup.Contains(x, y)) return -1;
        for (int i = 0; i < FuncExprSlotCount; i++)
            if (!L.FuncExprRects[i].IsEmpty && L.FuncExprRects[i].Contains(x, y)) return i;
        return -1;
    }
}
