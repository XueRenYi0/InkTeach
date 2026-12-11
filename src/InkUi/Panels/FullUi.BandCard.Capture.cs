// [职责] 截屏属性卡片：无标题栏，两行「截图 / 隐窗截图」「全屏 / 隐窗全屏」。
// [测试] --cardtest / --panelshow --capturecard

using System;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkUi;

public sealed partial class FullUi
{
    private const float CaptureSegGap = 6f;
    private const float CaptureCellH = 36f;
    private const float CaptureRowGap = 6f;

    private RectF CardCaptureRowRect(int row)
    {
        var c = CardRect();
        float y = CardContentTop + row * (Tokens.CardRowH + CaptureRowGap);
        return new RectF
        {
            MinX = c.MinX + Tokens.CardPadX, MinY = y,
            MaxX = c.MaxX - Tokens.CardPadX, MaxY = y + Tokens.CardRowH,
        };
    }

    /// <summary>
    /// 四段 2×2 等分：`[截图] [隐窗截图]`
    ///                   `[全屏] [隐窗全屏]`。
    /// </summary>
    private RectF CardCaptureSegRect(int i)
    {
        int row = i / 2, col = i % 2;
        var r = CardCaptureRowRect(row);
        float cy = (r.MinY + r.MaxY) * 0.5f;
        float w = (r.MaxX - r.MinX - CaptureSegGap) * 0.5f;
        float x = r.MinX + col * (w + CaptureSegGap);
        return new RectF
        {
            MinX = x, MinY = cy - CaptureCellH * 0.5f,
            MaxX = x + w, MaxY = cy + CaptureCellH * 0.5f,
        };
    }

    private void DrawCaptureRow(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        string[] labels = { "截图", "隐窗截图", "全屏", "隐窗全屏" };
        for (int i = 0; i < 4; i++)
        {
            var r = CardCaptureSegRect(i);
            bool active = st.CaptureFullScreen == (i >= 2)
                       && st.CaptureHideInk == ((i & 1) == 1);
            bool hover = CardHovered(CardZoneCaptureSegBase + i);
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f);
            if (active) ctx.FillRoundedRectangle(rr, Brush(ctx, Tokens.Accent));
            else if (hover) ctx.FillRoundedRectangle(rr, Brush(ctx, HoverCol));
            ctx.DrawRoundedRectangle(rr, Brush(ctx, active ? Tokens.Accent : BorderCol), 1f);
            _widgets.Text(ctx, labels[i], r, 11.5f,
                          Brush(ctx, active ? Tokens.AccentInk : ink));
        }
    }
}
