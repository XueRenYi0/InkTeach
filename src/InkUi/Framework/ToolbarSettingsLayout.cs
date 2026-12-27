// [职责] 原生「设置 → 工具栏」纯布局/分组计算：三区分配、控制卡、单/双条高度、横竖位置联动归一化。
// [测试] --unittest ToolbarSettings
using System;
using System.Collections.Generic;
using InkEngine;

namespace InkUi;

internal enum ToolbarSettingsZone
{
    Main = 0,
    Secondary = 1,
    Hidden = 2,
}

/// <summary>本次编辑作用域下，工具栏每格落在哪个分组区（主栏 / 二级栏 / 未显示）。</summary>
internal sealed class ToolbarGroupPlan
{
    public readonly List<int> Main = new();
    public readonly List<int> Secondary = new();
    public readonly List<int> Hidden = new();

    public IReadOnlyList<int> Cells(ToolbarSettingsZone zone) => zone switch
    {
        ToolbarSettingsZone.Main => Main,
        ToolbarSettingsZone.Secondary => Secondary,
        _ => Hidden,
    };

    public int Count(ToolbarSettingsZone zone) => zone switch
    {
        ToolbarSettingsZone.Main => Main.Count,
        ToolbarSettingsZone.Secondary => Secondary.Count,
        _ => Hidden.Count,
    };

    public bool TryZoneOf(int cell, out ToolbarSettingsZone zone)
    {
        if (Main.Contains(cell)) { zone = ToolbarSettingsZone.Main; return true; }
        if (Secondary.Contains(cell)) { zone = ToolbarSettingsZone.Secondary; return true; }
        if (Hidden.Contains(cell)) { zone = ToolbarSettingsZone.Hidden; return true; }
        zone = ToolbarSettingsZone.Hidden;
        return false;
    }
}

/// <summary>一键布局方案纯数据（5 套固定顺序；设置页与自检/应用共用）。</summary>
internal sealed class LayoutPresetSpec
{
    public string Name;
    public bool Vertical;
    public string Anchor;
    public bool ShowLabels;
    public bool SecondaryEnabled;
    public bool PageBarEnabled;
    public PageZoomBarPosition PageBarPos;
    public bool AssistiveDot;
}

/// <summary>工具栏设置页一次布局的完整几何与状态；绘制 / 命中 / 自检共用这一份。</summary>
internal sealed class ToolbarSettingsGeometry
{
    public const int MaxCells = 32;

    public UiRect LayoutPresetCard, LayoutPresetTitle, LayoutPresetSubTitle;
    public readonly UiRect[] LayoutPresets = new UiRect[5];
    public int ActiveLayoutPreset = -1;
    public readonly UiRect[] Profiles = new UiRect[3];
    public UiRect ControlCard;
    public readonly UiRect[] ControlRows = new UiRect[4];
    public readonly UiRect[] ControlSegTracks = new UiRect[2];
    public readonly UiRect[] ControlSegButtons = new UiRect[4];
    public readonly UiRect[] ControlSwitches = new UiRect[2];
    public UiRect Hint;
    public readonly UiRect[] Cards = new UiRect[3];
    public readonly UiRect[] Chips = new UiRect[MaxCells];
    public readonly bool[] HasChip = new bool[MaxCells];

    public ToolbarGroupPlan Groups;
    public float ContentHeight;

    public bool Vertical;
    public bool ShowLabels;
    public bool SecondaryEnabled;
    public string PositionAnchor = "bottomCenter";
}

/// <summary>原生设置工具栏页的纯布局与位置联动规则（无 D2D / 无窗口依赖）。</summary>
internal static class ToolbarSettingsLayout
{
    public const float PresetH = 34f;
    public const float PresetGap = 8f;
    public const float LayoutPresetCardH = 80f;
    public const float LayoutPresetTitleH = 18f;
    public const float LayoutPresetTitleGap = 8f;
    public const float LayoutPresetButtonH = 34f;
    public const float LayoutPresetButtonGap = 6f;
    public const float ControlRowH = 38f;
    public const float ControlCardPadX = 12f;
    public const float ControlCardPadY = 6f;
    public const float ControlSectionGap = 8f;
    public const float SegH = 32f;
    public const float SegInset = 3f;
    public const float SwitchW = 44f;
    public const float SwitchH = 26f;
    public const float HintH = 20f;
    public const float HintGap = 6f;
    public const float CardPadX = 12f;
    public const float CardPadY = 10f;
    public const float CardTitleH = 18f;
    public const float CardTitleGap = 6f;
    public const float CardGap = 8f;
    public const float ChipH = 38f;
    public const float ChipGap = 8f;
    public const float EmptyBodyH = 22f;
    public const float BottomPad = 8f;

    public static readonly string[] DirectionLabels = { "横条", "竖条" };
    public static readonly string[] HorizontalPositionLabels = { "底部", "顶部" };
    public static readonly string[] VerticalPositionLabels = { "左侧", "右侧" };

    public static readonly LayoutPresetSpec[] LayoutPresets =
    {
        new()
        {
            Name = "希沃经典", Vertical = false, Anchor = "bottomCenter", ShowLabels = true,
            SecondaryEnabled = false, PageBarEnabled = true, PageBarPos = PageZoomBarPosition.BottomCorners,
            AssistiveDot = false,
        },
        new()
        {
            Name = "大屏双侧", Vertical = false, Anchor = "bottomCenter", ShowLabels = true,
            SecondaryEnabled = false, PageBarEnabled = true, PageBarPos = PageZoomBarPosition.Symmetric,
            AssistiveDot = false,
        },
        new()
        {
            Name = "侧栏授课", Vertical = true, Anchor = "midRight", ShowLabels = false,
            SecondaryEnabled = false, PageBarEnabled = true, PageBarPos = PageZoomBarPosition.BottomCenter,
            AssistiveDot = false,
        },
        new()
        {
            Name = "极简演讲", Vertical = false, Anchor = "bottomCenter", ShowLabels = false,
            SecondaryEnabled = false, PageBarEnabled = false, PageBarPos = PageZoomBarPosition.BottomLeft,
            AssistiveDot = true,
        },
        new()
        {
            Name = "一体跟随", Vertical = false, Anchor = "bottomCenter", ShowLabels = true,
            SecondaryEnabled = false, PageBarEnabled = true, PageBarPos = PageZoomBarPosition.FollowMainBar,
            AssistiveDot = false,
        },
    };

    /// <summary>当前状态与 5 套一键预设的吻合序号（0..4）；不吻合返回 -1。极简演讲隐藏翻页条时忽略位置差异。</summary>
    public static int MatchLayoutPreset(bool vertical, string anchor, bool showLabels,
        bool secondaryEnabled, bool pageBarEnabled, PageZoomBarPosition pageBarPos, bool assistiveDot)
    {
        string normAnchor = string.IsNullOrEmpty(anchor) ? "bottomCenter" : anchor;
        for (int i = 0; i < LayoutPresets.Length; i++)
        {
            var s = LayoutPresets[i];
            if (s.Vertical != vertical) continue;
            if (!string.Equals(s.Anchor, normAnchor, StringComparison.Ordinal)) continue;
            if (s.ShowLabels != showLabels) continue;
            if (s.SecondaryEnabled != secondaryEnabled) continue;
            if (s.PageBarEnabled != pageBarEnabled) continue;
            if (s.AssistiveDot != assistiveDot) continue;
            if (s.PageBarEnabled && s.PageBarPos != pageBarPos) continue;
            return i;
        }
        return -1;
    }

    public static bool IsVerticalTemplate(string template)
        => string.Equals(template, "bar.vertical", StringComparison.Ordinal);

    public static int DividerCellStart => UiCatalog.LegacyCellKeysByIdentity.Length; // 17
    public static int DividerCount => UiCatalog.DividerActionIds.Length;             // 4
    public static int TotalChipSlotCount => DividerCellStart + DividerCount;         // 21

    public static bool IsDividerCell(int cell)
        => cell >= DividerCellStart && cell < TotalChipSlotCount;

    public static bool TryCellFromAction(string actionId, out int cell)
    {
        cell = -1;
        if (string.IsNullOrEmpty(actionId) || !UiCatalog.TryGet(actionId, out var action)) return false;
        int divIdx = Array.IndexOf(UiCatalog.DividerActionIds, action.Id);
        if (divIdx >= 0 && divIdx < DividerCount)
        {
            cell = DividerCellStart + divIdx;
            return true;
        }
        if (string.IsNullOrEmpty(action.LegacyKey)) return false;
        int idx = Array.IndexOf(UiCatalog.LegacyCellKeysByIdentity, action.LegacyKey);
        if (idx < 0 || idx >= UiCatalog.LegacyCellKeysByIdentity.Length) return false;
        cell = idx;
        return true;
    }

    public static string ActionIdForCell(int cell)
    {
        if (IsDividerCell(cell)) return UiCatalog.DividerActionIds[cell - DividerCellStart];
        if (cell < 0 || cell >= UiCatalog.LegacyCellKeysByIdentity.Length) return null;
        return UiCatalog.MapLegacyKey(UiCatalog.LegacyCellKeysByIdentity[cell]);
    }

    /// <summary>保底入口（箭头、更多）固定在主栏，不可移出。</summary>
    public static bool IsLockedCell(int cell)
    {
        if (cell < 0 || cell >= UiCatalog.LegacyCellKeysByIdentity.Length) return false;
        string key = UiCatalog.LegacyCellKeysByIdentity[cell];
        return key == "cursor" || key == "more";
    }

    /// <summary>三区分组：主栏按 items 顺序；二级栏仅在开启时按 secondary items 顺序；其余按回退顺序归未显示。</summary>
    public static ToolbarGroupPlan ComputeGroups(IReadOnlyList<string> mainItems, IReadOnlyList<string> secondaryItems,
                                                 bool secondaryEnabled, int[] fallbackOrder)
    {
        var plan = new ToolbarGroupPlan();
        int cellCount = UiCatalog.LegacyCellKeysByIdentity.Length;
        int totalSlots = TotalChipSlotCount;
        var mainSet = new HashSet<int>();
        if (mainItems != null)
        {
            foreach (var id in mainItems)
            {
                if (!TryCellFromAction(id, out int cell) || cell <= 0 || cell >= totalSlots) continue;
                if (mainSet.Add(cell)) plan.Main.Add(cell);
            }
        }
        var secSet = new HashSet<int>();
        if (secondaryEnabled && secondaryItems != null)
        {
            foreach (var id in secondaryItems)
            {
                if (!TryCellFromAction(id, out int cell) || cell <= 0 || cell >= totalSlots) continue;
                if (IsDividerCell(cell)) continue;
                if (mainSet.Contains(cell)) continue;
                if (secSet.Add(cell)) plan.Secondary.Add(cell);
            }
        }
        var hiddenSet = new HashSet<int>();
        if (fallbackOrder != null)
        {
            foreach (int cell in fallbackOrder)
            {
                if (cell <= 0 || cell >= cellCount) continue;
                if (mainSet.Contains(cell) || secSet.Contains(cell) || !hiddenSet.Add(cell)) continue;
                plan.Hidden.Add(cell);
            }
        }
        for (int cell = 1; cell < cellCount; cell++)
        {
            if (mainSet.Contains(cell) || secSet.Contains(cell) || !hiddenSet.Add(cell)) continue;
            plan.Hidden.Add(cell);
        }
        for (int cell = DividerCellStart; cell < totalSlots; cell++)
        {
            if (mainSet.Contains(cell) || secSet.Contains(cell) || !hiddenSet.Add(cell)) continue;
            plan.Hidden.Add(cell);
        }
        return plan;
    }

    public static int ChipColumns(float cardWidth)
    {
        float inner = cardWidth - CardPadX * 2f;
        return inner >= 430f ? 5 : 4;
    }

    public static float CardChromeH => CardPadY * 2f + CardTitleH + CardTitleGap;

    public static float CardBodyHeight(int count, int columns)
    {
        if (count <= 0) return EmptyBodyH;
        int rows = Math.Max(1, (count + columns - 1) / columns);
        return rows * ChipH + (rows - 1) * ChipGap;
    }

    public static float CardHeight(int count, int columns)
        => CardChromeH + CardBodyHeight(count, columns);

    public static float ControlCardHeight => ControlCardPadY * 2f + ControlRowH * 4f;

    /// <summary>工具栏段合计高度（控制卡 + 提示 + 2/3 张分组卡 + 底距；不含组头，用于测试与滚动）。</summary>
    public static float EstimatedSectionHeight(ToolbarGroupPlan groups, float width, bool secondaryEnabled)
    {
        int cols = ChipColumns(width);
        float h = LayoutPresetCardH + CardGap + PresetH + PresetGap + ControlCardHeight + ControlSectionGap
                  + HintH + HintGap;
        h += CardHeight(groups.Count(ToolbarSettingsZone.Main), cols) + CardGap;
        if (secondaryEnabled)
            h += CardHeight(groups.Count(ToolbarSettingsZone.Secondary), cols) + CardGap;
        h += CardHeight(groups.Count(ToolbarSettingsZone.Hidden), cols) + CardGap;
        return h + BottomPad;
    }

    public static ToolbarSettingsGeometry Compute(float left, float width, float presetTop,
        ToolbarGroupPlan groups, bool vertical, string anchor, bool showLabels, bool secondaryEnabled,
        bool pageBarEnabled = true, PageZoomBarPosition pageBarPos = PageZoomBarPosition.BottomLeft,
        bool assistiveDot = false)
    {
        groups ??= new ToolbarGroupPlan();
        var g = new ToolbarSettingsGeometry
        {
            Groups = groups,
            Vertical = vertical,
            PositionAnchor = string.IsNullOrEmpty(anchor) ? "bottomCenter" : anchor,
            ShowLabels = showLabels,
            SecondaryEnabled = secondaryEnabled,
            ActiveLayoutPreset = MatchLayoutPreset(vertical, anchor, showLabels, secondaryEnabled,
                pageBarEnabled, pageBarPos, assistiveDot),
        };

        float y = presetTop;
        float lpInnerLeft = left + CardPadX;
        float lpInnerW = MathF.Max(1f, width - CardPadX * 2f);
        g.LayoutPresetCard = UiRect.FromXYWH(left, y, width, LayoutPresetCardH);
        float lpTitleY = y + CardPadY;
        float lpTitleW = MathF.Min(160f, MathF.Max(1f, lpInnerW * 0.42f));
        g.LayoutPresetTitle = UiRect.FromXYWH(lpInnerLeft, lpTitleY, lpTitleW, LayoutPresetTitleH);
        g.LayoutPresetSubTitle = UiRect.FromXYWH(lpInnerLeft + lpTitleW, lpTitleY,
            MathF.Max(1f, lpInnerW - lpTitleW), LayoutPresetTitleH);
        float lpButtonTop = lpTitleY + LayoutPresetTitleH + LayoutPresetTitleGap;
        float lpButtonW = MathF.Max(1f,
            (lpInnerW - (LayoutPresets.Length - 1) * LayoutPresetButtonGap) / LayoutPresets.Length);
        for (int i = 0; i < LayoutPresets.Length; i++)
            g.LayoutPresets[i] = UiRect.FromXYWH(
                lpInnerLeft + i * (lpButtonW + LayoutPresetButtonGap),
                lpButtonTop, lpButtonW, LayoutPresetButtonH);
        y += LayoutPresetCardH + CardGap;

        float presetW = MathF.Max(1f, (width - PresetGap * 2f) / 3f);
        for (int i = 0; i < 3; i++)
            g.Profiles[i] = UiRect.FromXYWH(left + i * (presetW + PresetGap), y, presetW, PresetH);
        y += PresetH + PresetGap;

        float cardTop = y;
        g.ControlCard = UiRect.FromXYWH(left, cardTop, width, ControlCardHeight);
        float innerLeft = left + ControlCardPadX;
        float innerW = MathF.Max(1f, width - ControlCardPadX * 2f);
        float ctrlW = MathF.Min(204f, MathF.Max(148f, innerW * 0.44f));
        float ctrlX = innerLeft + innerW - ctrlW;
        for (int r = 0; r < 4; r++)
        {
            float rowY = cardTop + ControlCardPadY + r * ControlRowH;
            g.ControlRows[r] = UiRect.FromXYWH(innerLeft, rowY, innerW, ControlRowH);
            if (r < 2)
            {
                var track = UiRect.FromXYWH(ctrlX, rowY + (ControlRowH - SegH) * 0.5f, ctrlW, SegH);
                g.ControlSegTracks[r] = track;
                float innerX = track.MinX + SegInset;
                float segInnerW = MathF.Max(1f, track.Width - SegInset * 2f);
                float btnW = MathF.Max(1f, (segInnerW - 2f) * 0.5f);
                float btnY = track.MinY + SegInset;
                float btnH = MathF.Max(1f, SegH - SegInset * 2f);
                g.ControlSegButtons[r * 2] = UiRect.FromXYWH(innerX, btnY, btnW, btnH);
                g.ControlSegButtons[r * 2 + 1] = UiRect.FromXYWH(innerX + btnW + 2f, btnY, btnW, btnH);
            }
            else
            {
                g.ControlSwitches[r - 2] = UiRect.FromXYWH(innerLeft + innerW - SwitchW,
                    rowY + (ControlRowH - SwitchH) * 0.5f, SwitchW, SwitchH);
            }
        }
        y = cardTop + ControlCardHeight + ControlSectionGap;
        g.Hint = UiRect.FromXYWH(left, y, width, HintH);
        y += HintH + HintGap;

        int cols = ChipColumns(width);
        float innerWForCards = MathF.Max(1f, width - CardPadX * 2f);
        float chipW = MathF.Max(1f, (innerWForCards - (cols - 1) * ChipGap) / cols);
        for (int z = 0; z < 3; z++)
        {
            var zone = (ToolbarSettingsZone)z;
            if (zone == ToolbarSettingsZone.Secondary && !secondaryEnabled) continue;
            var list = groups.Cells(zone);
            float cardH = CardHeight(list.Count, cols);
            var card = UiRect.FromXYWH(left, y, width, cardH);
            g.Cards[z] = card;
            float bodyTop = y + CardPadY + CardTitleH + CardTitleGap;
            for (int i = 0; i < list.Count; i++)
            {
                int col = i % cols, row = i / cols;
                var chip = UiRect.FromXYWH(left + CardPadX + col * (chipW + ChipGap),
                                           bodyTop + row * (ChipH + ChipGap), chipW, ChipH);
                int cell = list[i];
                if (cell >= 0 && cell < ToolbarSettingsGeometry.MaxCells)
                {
                    g.Chips[cell] = chip;
                    g.HasChip[cell] = true;
                }
            }
            y += cardH + CardGap;
        }
        y += BottomPad;
        g.ContentHeight = y - presetTop;
        return g;
    }

    public static bool IsBottomAnchor(string anchor)
        => !string.IsNullOrEmpty(anchor) && anchor.StartsWith("bottom", StringComparison.Ordinal);

    public static bool IsTopAnchor(string anchor)
        => !string.IsNullOrEmpty(anchor) && anchor.StartsWith("top", StringComparison.Ordinal);

    public static bool IsMidAnchor(string anchor)
        => !string.IsNullOrEmpty(anchor) && anchor.StartsWith("mid", StringComparison.Ordinal);

    /// <summary>切换横/竖条时自动联动默认位置：竖条从上下锚点转 midRight(16,0)，横条从左右锚点转 bottomCenter(0,0)。</summary>
    public static UiPlacement NormalizePlacement(UiPlacement current, bool vertical)
    {
        var next = current?.Clone() ?? new UiPlacement();
        string anchor = next.Anchor ?? "";
        if (vertical)
        {
            if (anchor.Length == 0 || IsBottomAnchor(anchor) || IsTopAnchor(anchor) || anchor == "center")
            {
                next.Anchor = "midRight";
                next.OffsetX = 16f;
                next.OffsetY = 0f;
            }
        }
        else
        {
            if (anchor.Length == 0 || IsMidAnchor(anchor) || anchor == "center")
            {
                next.Anchor = "bottomCenter";
                next.OffsetX = 0f;
                next.OffsetY = 0f;
            }
        }
        return next;
    }

    public static string PositionAnchor(bool vertical, int option)
    {
        int idx = option == 1 ? 1 : 0;
        if (vertical) return idx == 1 ? "midRight" : "midLeft";
        return idx == 1 ? "topCenter" : "bottomCenter";
    }

    public static int PositionOption(bool vertical, string anchor)
    {
        if (vertical) return anchor == "midRight" ? 1 : 0;
        return IsTopAnchor(anchor) ? 1 : 0;
    }

    /// <summary>拖动落点编码：-2 = 主栏卡片末尾、-3 = 二级栏卡片末尾、-4 = 未显示卡片末尾；-1 = 无效。</summary>
    public static int DropZoneCode(ToolbarSettingsZone zone) => -2 - (int)zone;

    public static bool TryDropZone(int code, out ToolbarSettingsZone zone)
    {
        if (code <= -2 && code >= -4)
        {
            zone = (ToolbarSettingsZone)(-2 - code);
            return true;
        }
        zone = ToolbarSettingsZone.Hidden;
        return false;
    }

    /// <summary>列表内拖动排序：把 <paramref name="item"/> 移到 <paramref name="beforeItem"/> 之前；空/找不到则落到末尾。</summary>
    public static void MoveListItem(List<string> list, string item, string beforeItem)
    {
        if (list == null || string.IsNullOrEmpty(item)) return;
        list.Remove(item);
        int idx = string.IsNullOrEmpty(beforeItem) ? -1 : list.IndexOf(beforeItem);
        if (idx < 0) list.Add(item);
        else list.Insert(idx, item);
    }

    /// <summary>
    /// 「未显示」区顺序（回退顺序数组）内拖动排序：把 <paramref name="cell"/> 移到
    /// <paramref name="beforeCell"/> 之前；beforeCell &lt;= 0 时落到 tailFixedCell（更多）之前。
    /// 固定尾项（更多）自身不动。
    /// </summary>
    public static bool MoveIntInOrder(int[] order, int cell, int beforeCell, int tailFixedCell)
    {
        if (order == null || order.Length == 0) return false;
        if (cell <= 0 || cell == tailFixedCell) return false;
        int from = Array.IndexOf(order, cell);
        if (from < 0) return false;
        if (beforeCell == cell) return true;
        for (int i = from; i < order.Length - 1; i++) order[i] = order[i + 1];
        int tailPos = tailFixedCell > 0 ? Array.IndexOf(order, tailFixedCell) : -1;
        int limit = tailPos >= 0 ? tailPos : order.Length - 1;
        int pos = beforeCell > 0 ? Array.IndexOf(order, beforeCell) : -1;
        if (pos < 0 || pos > limit) pos = limit;
        for (int i = order.Length - 1; i > pos; i--) order[i] = order[i - 1];
        order[pos] = cell;
        return true;
    }

    public static UiPlacement ForPosition(UiPlacement current, bool vertical, int option)
    {
        var next = current?.Clone() ?? new UiPlacement();
        next.Anchor = PositionAnchor(vertical, option);
        if (vertical)
        {
            next.OffsetX = 16f;
            next.OffsetY = 0f;
        }
        else
        {
            next.OffsetX = 0f;
            next.OffsetY = 0f;
        }
        return next;
    }
}
