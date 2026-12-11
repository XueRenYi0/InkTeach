// [职责] 文本属性卡片：标题栏的实时文字样本（颜色 / 字号）＋ 5 档字号行。
// [测试] --cardtest / --panelshow --textcard

using System;
using System.Numerics;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkUi;

public sealed partial class FullUi
{
    /// <summary>文本标题栏：用当前文字色 / 字号画一个 "Aa" 样本，白字/黑字会自动垫底。</summary>
    private void DrawTextTitleSample(ID2D1DeviceContext ctx, in UiState st)
    {
        var t = CardTitleRect();
        var col = st.TextColor;
        // 14 是标题栏里放得下的“视觉字号”，跟着真实字号 10→48 平滑放大（12→26）。
        float size = Math.Clamp(12f + (st.TextFontSize - 10f) * 0.35f, 12f, 26f);
        var box = new RectF
        {
            MinX = t.MinX + 28f, MinY = t.MinY,
            MaxX = t.MinX + 128f, MaxY = t.MaxY,
        };

        bool nearWhite = col.R > 0.9f && col.G > 0.9f && col.B > 0.9f;
        float luma = 0.299f * col.R + 0.587f * col.G + 0.114f * col.B;
        bool nearBlackOnDark = _dark && luma < 0.22f;
        if ((nearWhite && !_dark) || nearBlackOnDark)
        {
            // 白字落在浅色卡片上 / 黑字落在深色卡片上会“消失”，垫一块对比底。
            // 底只包住 "Aa" 本身（量出来再留 10px），不做成一条通栏按钮。
            float tw = _widgets.Measure("Aa", size);
            float cx = (box.MinX + box.MaxX) * 0.5f;
            var chip = new RectF
            {
                MinX = cx - tw * 0.5f - 10f, MinY = t.MinY + 7f,
                MaxX = cx + tw * 0.5f + 10f, MaxY = t.MaxY - 7f,
            };
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(chip.MinX, chip.MinY, chip.MaxX, chip.MaxY), 7f, 7f),
                Brush(ctx, nearWhite && !_dark
                    ? new Color4(0.16f, 0.17f, 0.20f, 0.92f)
                    : new Color4(0.93f, 0.94f, 0.96f, 0.92f)));
        }

        _widgets.Text(ctx, "Aa", box, size, Brush(ctx, col));
    }

    /// <summary>
    /// 字号 5 档：和粗细行同一套 5 等分格，但画的是由小到大的 "A"，
    /// 选中的一格用淡强调色底 + 强调色字。**点选，不拖动**。
    /// </summary>
    private void DrawTextFontRow(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        int active = CardWidthPresetActive(st);

        for (int i = 0; i < Tokens.CardWidthCount; i++)
        {
            var r = CardWidthPresetRect(i);
            bool isActive = i == active;
            bool hover = CardHovered(CardZoneWidthBase + i);

            if (isActive)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f),
                    Brush(ctx, new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B,
                                          _dark ? 0.28f : 0.14f)));
            else if (hover)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f),
                    Brush(ctx, HoverCol));

            // 视觉上是 11 → 24 的 "A"；真实值 10/14/18/24/48 仍以点选后的引擎值为准。
            float glyph = 11f + i * 3.2f;
            _widgets.Text(ctx, "A", r, glyph, Brush(ctx, isActive ? Tokens.Accent : ink));
        }
    }
}
