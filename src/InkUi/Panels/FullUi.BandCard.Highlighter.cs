// [职责] 荧光笔属性卡片：8 色 × 5 档粗细 × 5 档浓度的绘制 / 布局。
//        笔的 4 个笔槽、5 档粗细、色片绘制仍共用 FullUi.BandCard.cs。
// [测试] --cardtest / --panelshow --hlcard

using System;
using System.Numerics;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkUi;

public sealed partial class FullUi
{
    private const int CardZoneOpacityBase = 450;  // 450 .. 454（荧光笔 5 档浓度）

    /// <summary>荧光笔浓度行：5 个由淡到浓的色块（和笔的线型行同一高度）。</summary>
    private RectF CardOpacityRect(int i)
    {
        var c = CardRect();
        var row = CardWidthRowRect();
        float y = row.MaxY;
        float inner = c.MaxX - c.MinX - Tokens.CardPadX * 2f;
        const int n = 5;
        const float gap = 6f;
        float w = (inner - gap * (n - 1)) / n;
        float x = c.MinX + Tokens.CardPadX + i * (w + gap);
        return new RectF { MinX = x, MinY = y + 4f, MaxX = x + w, MaxY = y + Tokens.CardRowH - 4f };
    }

    /// <summary>荧光笔标题栏：一条实时笔迹样本，颜色/浓度/粗细一眼可见（没有文字）。</summary>
    private void DrawHighlighterTitleSample(ID2D1DeviceContext ctx, in UiState st)
    {
        var t = CardTitleRect();
        var col = CardBaseColor(st);

        float alpha = st.HighlighterColor.A > 0.01f ? st.HighlighterColor.A : 0.32f;
        if (st.HighlighterSwatchSelected >= 0
            && st.HighlighterSwatchOpacity != null
            && st.HighlighterSwatchSelected < st.HighlighterSwatchOpacity.Length)
        {
            int lv = Math.Clamp(st.HighlighterSwatchOpacity[st.HighlighterSwatchSelected], 0,
                                InkPalette.HighlighterOpacityLevels.Length - 1);
            alpha = InkPalette.HighlighterOpacityLevels[lv];
        }

        var (min, max) = WidthRange(Tool.Highlighter);
        float k = max > min ? Math.Clamp((st.HighlighterWidth - min) / (max - min), 0f, 1f) : 0f;
        float h = 6f + 12f * k;
        float cy = (t.MinY + t.MaxY) * 0.5f;
        float x0 = t.MinX + 30f, x1 = t.MinX + 150f;
        var rr = new RoundedRectangle(new Vortice.RawRectF(x0, cy - h * 0.5f, x1, cy + h * 0.5f),
                                      h * 0.5f, h * 0.5f);
        ctx.FillRoundedRectangle(rr, Brush(ctx, new Color4(col.R, col.G, col.B, alpha)));

        // 近白/极淡的样本在浅底上会糊掉，补一道极淡的边（不改变颜色本身）。
        bool nearWhite = col.R > 0.93f && col.G > 0.93f && col.B > 0.93f;
        if (nearWhite || alpha < 0.20f)
            ctx.DrawRoundedRectangle(rr, Brush(ctx, new Color4(0f, 0f, 0f, 0.10f)), 1f);
    }

    /// <summary>荧光笔浓度 5 档：当前颜色在 5 个 alpha 下的样子，点一下换浓度。</summary>
    private void DrawBandCardOpacity(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        int sel = st.HighlighterSwatchSelected >= 0 ? st.HighlighterSwatchSelected : 0;
        int active = 2;
        if (st.HighlighterSwatchOpacity != null && sel < st.HighlighterSwatchOpacity.Length)
            active = Math.Clamp(st.HighlighterSwatchOpacity[sel], 0,
                                InkPalette.HighlighterOpacityLevels.Length - 1);

        var col = CardBaseColor(st);
        bool nearWhite = col.R > 0.93f && col.G > 0.93f && col.B > 0.93f;

        for (int i = 0; i < 5; i++)
        {
            var r = CardOpacityRect(i);
            float cx = (r.MinX + r.MaxX) * 0.5f;
            float cy = (r.MinY + r.MaxY) * 0.5f;
            float sw = 30f, sh = 14f;
            var sample = new RoundedRectangle(
                new Vortice.RawRectF(cx - sw * 0.5f, cy - sh * 0.5f,
                                     cx + sw * 0.5f, cy + sh * 0.5f), 7f, 7f);

            bool hover = CardHovered(CardZoneOpacityBase + i);
            if (i == active)
            {
                var ring = new RoundedRectangle(
                    new Vortice.RawRectF(cx - sw * 0.5f - 3f, cy - sh * 0.5f - 3f,
                                         cx + sw * 0.5f + 3f, cy + sh * 0.5f + 3f), 10f, 10f);
                ctx.DrawRoundedRectangle(ring, Brush(ctx, Tokens.Accent), 2f);
            }
            else if (hover)
            {
                var ring = new RoundedRectangle(
                    new Vortice.RawRectF(cx - sw * 0.5f - 3f, cy - sh * 0.5f - 3f,
                                         cx + sw * 0.5f + 3f, cy + sh * 0.5f + 3f), 10f, 10f);
                ctx.DrawRoundedRectangle(ring,
                    Brush(ctx, new Color4(ink.R, ink.G, ink.B, 0.28f)), 1.5f);
            }

            float a = InkPalette.HighlighterOpacityLevels[i];
            ctx.FillRoundedRectangle(sample, Brush(ctx, new Color4(col.R, col.G, col.B, a)));
            if (nearWhite || a < 0.20f)
                ctx.DrawRoundedRectangle(sample,
                    Brush(ctx, new Color4(0f, 0f, 0f, _dark ? 0.30f : 0.12f)), 1f);
        }
    }
}
