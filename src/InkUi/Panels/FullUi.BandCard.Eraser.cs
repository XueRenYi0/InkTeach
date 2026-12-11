// [职责] 橡皮属性卡片：标题栏的实时落点样本 ＋ 一行「类型 2 段 + 5 档大小」。
// [测试] --cardtest / --panelshow --erasercard

using System;
using System.Numerics;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkUi;

public sealed partial class FullUi
{
    private const float EraserSegW = 48f;
    private const float EraserSegGap = 6f;
    private const float EraserSegH = 36f;
    private const float EraserSizeGap = 2f;
    private const float EraserSizeAreaGap = 10f;

    /// <summary>橡皮卡片唯一的一行：无标题栏，从上内边距开始 48 高。</summary>
    private RectF CardEraserRowRect()
    {
        var c = CardRect();
        float y = CardContentTop;
        return new RectF
        {
            MinX = c.MinX + Tokens.CardPadX, MinY = y,
            MaxX = c.MaxX - Tokens.CardPadX, MaxY = y + Tokens.CardRowH,
        };
    }

    /// <summary>类型 2 段：左「像素」右「整笔」，各 48 宽。</summary>
    private RectF CardEraserSegRect(int i)
    {
        var row = CardEraserRowRect();
        float x = row.MinX + i * (EraserSegW + EraserSegGap);
        float cy = (row.MinY + row.MaxY) * 0.5f;
        return new RectF
        {
            MinX = x, MinY = cy - EraserSegH * 0.5f,
            MaxX = x + EraserSegW, MaxY = cy + EraserSegH * 0.5f,
        };
    }

    /// <summary>右侧 5 档大小：等分剩余宽度。</summary>
    private RectF CardEraserSizeRect(int i)
    {
        var row = CardEraserRowRect();
        float left = row.MinX + EraserSegW * 2f + EraserSegGap + EraserSizeAreaGap;
        float w = (row.MaxX - left - EraserSizeGap * 4f) / Tokens.CardWidthCount;
        float x = left + i * (w + EraserSizeGap);
        float cy = (row.MinY + row.MaxY) * 0.5f;
        return new RectF
        {
            MinX = x, MinY = cy - EraserSegH * 0.5f,
            MaxX = x + w, MaxY = cy + EraserSegH * 0.5f,
        };
    }

    /// <summary>一行：左类型 2 段，右 5 档大小（点选，不拖动）。</summary>
    private void DrawEraserRow(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        for (int i = 0; i < 2; i++)
        {
            var r = CardEraserSegRect(i);
            bool active = st.Tool == (i == 0 ? Tool.PixelEraser : Tool.Eraser);
            bool hover = CardHovered(CardZoneEraserSegBase + i);
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f);
            if (active) ctx.FillRoundedRectangle(rr, Brush(ctx, Tokens.Accent));
            else if (hover) ctx.FillRoundedRectangle(rr, Brush(ctx, HoverCol));
            ctx.DrawRoundedRectangle(rr, Brush(ctx, active ? Tokens.Accent : BorderCol), 1f);
            _widgets.Text(ctx, i == 0 ? "像素" : "整笔", r, 11f,
                          Brush(ctx, active ? Tokens.AccentInk : ink));
        }

        int activeSize = CardWidthPresetActive(st);
        for (int i = 0; i < Tokens.CardWidthCount; i++)
        {
            var r = CardEraserSizeRect(i);
            bool active = i == activeSize;
            bool hover = CardHovered(CardZoneWidthBase + i);
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f);
            if (active)
                ctx.FillRoundedRectangle(rr, Brush(ctx, new Color4(Tokens.Accent.R, Tokens.Accent.G,
                    Tokens.Accent.B, _dark ? 0.28f : 0.14f)));
            else if (hover)
                ctx.FillRoundedRectangle(rr, Brush(ctx, HoverCol));

            float k = i / (float)(Tokens.CardWidthCount - 1);
            var col = active ? Tokens.Accent : ink;
            var c = new Vector2((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
            if (st.Tool == Tool.Eraser)
            {
                float d = 6f + 12f * k;
                ctx.FillEllipse(new Ellipse(c, d * 0.5f, d * 0.5f), Brush(ctx, col));
            }
            else
            {
                float h = 8f + 16f * k;
                float w = h * 0.618f;
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(
                        c.X - w * 0.5f, c.Y - h * 0.5f, c.X + w * 0.5f, c.Y + h * 0.5f), 2f, 2f),
                    Brush(ctx, col));
            }
        }
    }
}
