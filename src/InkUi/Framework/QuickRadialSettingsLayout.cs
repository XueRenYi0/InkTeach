// [职责] 「设置 → 快捷呼出」纯几何布局：小白点卡、双区 8 扇区 + 19 项功能池。
// [测试] --unittest ToolbarSettings
using System;
using InkEngine;

namespace InkUi;

/// <summary>快捷呼出分类一次布局的完整几何与状态（绘制 / 命中 / 自检共用）。</summary>
internal sealed class QuickRadialSettingsGeometry
{
    /// <summary>「呼出盘」总开关那一行（2026-12-20，在小白点一行上面）。</summary>
    public UiRect MasterRow, MasterSwitch;
    public UiRect DotCard, DotRow, DotSwitch, DotHint;
    public UiRect LabelsRow, LabelsSwitch;
    public UiRect SectorsCard, SectorsTitle, ResetLink;
    public readonly UiRect[] SectorButtons = new UiRect[8];
    public UiRect PoolCard, PoolTitle;
    public readonly UiRect[] PoolButtons = new UiRect[RadialCatalog.Candidates.Length];
    public bool AssistiveDotOn, RadialLabelsOn, IsDefault;
    /// <summary>「呼出盘」总开关；关着时小白点那一行只做展示（变灰、不可点）。</summary>
    public bool RadialPaletteOn = true;
    public int SelectedSlot;
    public string[] SectorIds = RadialCatalog.CloneDefault();
    public float ContentHeight;
}

/// <summary>「快捷呼出」段纯几何：圆角卡本身、间距与无横线的两行说明。</summary>
internal static class QuickRadialSettingsLayout
{
    public const float CardPadX = 12f;
    public const float CardPadY = 10f;
    public const float CardGap = 10f;
    public const float TitleH = 20f;
    public const float TitleGap = 8f;
    public const float DotRowH = 38f;
    public const float DotHintH = 32f;
    public const float SwitchW = 44f;
    public const float SwitchH = 26f;
    public const float ResetW = 64f;
    public const float SectorsChipH = 36f;
    public const float SectorsGap = 6f;
    public const int SectorsCols = 4;
    public const float PoolChipH = 32f;
    public const float PoolGap = 6f;

    public static int PoolColumns(float width) => width < 420f ? 4 : 5;

    private static int RowsFor(int count, int cols)
        => Math.Max(1, (count + cols - 1) / cols);

    public static QuickRadialSettingsGeometry Compute(float left, float width, float top,
        bool dotOn, string radialSectorsRaw, int selectedSlot, bool radialLabelsOn = false,
        bool radialPaletteOn = true)
    {
        var g = new QuickRadialSettingsGeometry
        {
            AssistiveDotOn = dotOn,
            RadialLabelsOn = radialLabelsOn,
            RadialPaletteOn = radialPaletteOn,
            SectorIds = RadialCatalog.ParseSectors(radialSectorsRaw),
            SelectedSlot = Math.Clamp(selectedSlot, 0, RadialCatalog.SectorCount - 1),
        };
        g.IsDefault = RadialCatalog.IsDefault(g.SectorIds);

        float y = top;
        LayoutDotCard(g, left, width, ref y);
        LayoutSectorsCard(g, left, width, ref y);
        LayoutPoolCard(g, left, width, ref y);
        g.ContentHeight = y - top;
        return g;
    }

    /// <summary>呼出盘卡：三行开关（总开关 / 小白点 / 显示文字）+ 两行说明。</summary>
    private static void LayoutDotCard(QuickRadialSettingsGeometry g, float left, float width, ref float y)
    {
        float innerLeft = left + CardPadX;
        float innerW = MathF.Max(1f, width - CardPadX * 2f);
        float cardTop = y;
        float cardH = CardPadY * 2f + DotRowH * 3f + DotHintH;
        g.DotCard = UiRect.FromXYWH(left, cardTop, width, cardH);

        float rowY = cardTop + CardPadY;
        g.MasterRow = UiRect.FromXYWH(innerLeft, rowY, innerW, DotRowH);
        g.MasterSwitch = UiRect.FromXYWH(innerLeft + innerW - SwitchW,
            rowY + (DotRowH - SwitchH) * 0.5f, SwitchW, SwitchH);
        rowY += DotRowH;
        g.DotRow = UiRect.FromXYWH(innerLeft, rowY, innerW, DotRowH);
        g.DotSwitch = UiRect.FromXYWH(innerLeft + innerW - SwitchW,
            rowY + (DotRowH - SwitchH) * 0.5f, SwitchW, SwitchH);
        float labelsY = rowY + DotRowH;
        g.LabelsRow = UiRect.FromXYWH(innerLeft, labelsY, innerW, DotRowH);
        g.LabelsSwitch = UiRect.FromXYWH(innerLeft + innerW - SwitchW,
            labelsY + (DotRowH - SwitchH) * 0.5f, SwitchW, SwitchH);
        g.DotHint = UiRect.FromXYWH(innerLeft, labelsY + DotRowH, innerW, DotHintH);
        y = cardTop + cardH + CardGap;
    }

    private static void LayoutSectorsCard(QuickRadialSettingsGeometry g, float left, float width, ref float y)
    {
        float innerLeft = left + CardPadX;
        float innerW = MathF.Max(1f, width - CardPadX * 2f);
        float cardTop = y;
        int rows = RowsFor(RadialCatalog.SectorCount, SectorsCols);
        float bodyH = rows * SectorsChipH + (rows - 1) * SectorsGap;
        float cardH = CardPadY * 2f + TitleH + TitleGap + bodyH;
        g.SectorsCard = UiRect.FromXYWH(left, cardTop, width, cardH);

        float titleY = cardTop + CardPadY;
        float titleW = MathF.Max(1f, innerW - ResetW - 6f);
        g.SectorsTitle = UiRect.FromXYWH(innerLeft, titleY, titleW, TitleH);
        g.ResetLink = UiRect.FromXYWH(innerLeft + innerW - ResetW, titleY, ResetW, TitleH);

        float bodyTop = titleY + TitleH + TitleGap;
        float chipW = MathF.Max(1f, (innerW - (SectorsCols - 1) * SectorsGap) / SectorsCols);
        for (int i = 0; i < RadialCatalog.SectorCount && i < g.SectorButtons.Length; i++)
        {
            int col = i % SectorsCols, row = i / SectorsCols;
            g.SectorButtons[i] = UiRect.FromXYWH(
                innerLeft + col * (chipW + SectorsGap),
                bodyTop + row * (SectorsChipH + SectorsGap), chipW, SectorsChipH);
        }
        y = cardTop + cardH + CardGap;
    }

    private static void LayoutPoolCard(QuickRadialSettingsGeometry g, float left, float width, ref float y)
    {
        float innerLeft = left + CardPadX;
        float innerW = MathF.Max(1f, width - CardPadX * 2f);
        float cardTop = y;
        int cols = PoolColumns(width);
        int count = RadialCatalog.Candidates.Length;
        int rows = RowsFor(count, cols);
        float bodyH = rows * PoolChipH + (rows - 1) * PoolGap;
        float cardH = CardPadY * 2f + TitleH + TitleGap + bodyH;
        g.PoolCard = UiRect.FromXYWH(left, cardTop, width, cardH);
        g.PoolTitle = UiRect.FromXYWH(innerLeft, cardTop + CardPadY, innerW, TitleH);

        float bodyTop = cardTop + CardPadY + TitleH + TitleGap;
        float chipW = MathF.Max(1f, (innerW - (cols - 1) * PoolGap) / cols);
        for (int i = 0; i < count && i < g.PoolButtons.Length; i++)
        {
            int col = i % cols, row = i / cols;
            g.PoolButtons[i] = UiRect.FromXYWH(
                innerLeft + col * (chipW + PoolGap),
                bodyTop + row * (PoolChipH + PoolGap), chipW, PoolChipH);
        }
        y = cardTop + cardH;
    }
}
