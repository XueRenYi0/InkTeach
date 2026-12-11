// [职责] 选择属性卡片：一行模式「矩形 / 套索」＋ 一行动作「全选 / 复制 / 粘贴」。
// [测试] --cardtest / --panelshow --selectcard

using System;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkUi;

public sealed partial class FullUi
{
    private const float SelectRowGap = 4f;
    private const float SelectCellGap = 6f;
    private const float SelectCellH = 36f;

    private RectF CardSelectModeRowRect()
    {
        var c = CardRect();
        float y = CardContentTop;
        return new RectF
        {
            MinX = c.MinX + Tokens.CardPadX, MinY = y,
            MaxX = c.MaxX - Tokens.CardPadX, MaxY = y + Tokens.CardRowH,
        };
    }

    private RectF CardSelectActionRowRect()
    {
        var row = CardSelectModeRowRect();
        float y = row.MaxY + SelectRowGap;
        return new RectF { MinX = row.MinX, MinY = y, MaxX = row.MaxX, MaxY = y + Tokens.CardRowH };
    }

    /// <summary>模式两段：等分整行。</summary>
    private RectF CardSelectModeRect(int i)
    {
        var row = CardSelectModeRowRect();
        float cy = (row.MinY + row.MaxY) * 0.5f;
        float w = (row.MaxX - row.MinX - SelectCellGap) * 0.5f;
        float x = row.MinX + i * (w + SelectCellGap);
        return new RectF
        {
            MinX = x, MinY = cy - SelectCellH * 0.5f,
            MaxX = x + w, MaxY = cy + SelectCellH * 0.5f,
        };
    }

    /// <summary>动作三连：等分整行。</summary>
    private RectF CardSelectActionRect(int i)
    {
        var row = CardSelectActionRowRect();
        float cy = (row.MinY + row.MaxY) * 0.5f;
        float w = (row.MaxX - row.MinX - SelectCellGap * 2f) / 3f;
        float x = row.MinX + i * (w + SelectCellGap);
        return new RectF
        {
            MinX = x, MinY = cy - SelectCellH * 0.5f,
            MaxX = x + w, MaxY = cy + SelectCellH * 0.5f,
        };
    }

    private void DrawSelectRows(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        for (int i = 0; i < 2; i++)
        {
            var r = CardSelectModeRect(i);
            bool active = st.SelectMode == (i == 0 ? SelectMode.Rect : SelectMode.Lasso);
            bool hover = CardHovered(CardZoneSelectModeBase + i);
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f);
            if (active) ctx.FillRoundedRectangle(rr, Brush(ctx, Tokens.Accent));
            else if (hover) ctx.FillRoundedRectangle(rr, Brush(ctx, HoverCol));
            ctx.DrawRoundedRectangle(rr, Brush(ctx, active ? Tokens.Accent : BorderCol), 1f);
            _widgets.Text(ctx, i == 0 ? "矩形" : "套索", r, 11.5f,
                          Brush(ctx, active ? Tokens.AccentInk : ink));
        }

        string[] labels = { "全选", "复制", "粘贴" };
        for (int i = 0; i < 3; i++)
        {
            var r = CardSelectActionRect(i);
            bool hover = CardHovered(CardZoneSelectActionBase + i);
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f);
            ctx.FillRoundedRectangle(rr, Brush(ctx, hover
                ? HoverCol
                : new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.08f)));
            ctx.DrawRoundedRectangle(rr, Brush(ctx, BorderCol), 1f);
            _widgets.Text(ctx, labels[i], r, 11.5f, Brush(ctx, ink));
        }
    }
}
