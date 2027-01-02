// [职责] 文档概览页面缩略图侧栏的 Direct2D 绘制（卡片、页眉按钮、当前页高亮、缩略图与滚动条）。
// [测试] --unittest DocOverview

using System;
using InkLocalization;
using Vortice;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>文档概览侧栏的 Direct2D 绘制器（独立类，不扩增 Overlay.* partial 家族）。</summary>
internal static class DocOverviewRenderer
{
    public static void Draw(
        ID2D1DeviceContext ctx, ID2D1SolidColorBrush scratch,
        InkEngine app, int originX, int originY, int width, int height,
        Action<RectF, float, float> drawPanelCard,
        IDWriteTextFormat titleFmt, IDWriteTextFormat smallFmt)
    {
        if (!app.DocOverviewVisibleNow) return;
        var m = app.DocOverviewLayoutNow();
        var winScreen = new RectF
        {
            MinX = originX, MinY = originY,
            MaxX = originX + width, MaxY = originY + height,
        };
        if (!m.Panel.Intersects(winScreen)) return;

        app.SyncDocOverviewFollowPage(in m);
        app.RequestDocOverviewThumbs(in m);

        float u = m.Unit;
        var th = app.FloatingTheme;
        drawPanelCard(m.Panel, th.CornerRadius * u, u);
        DrawHeader(ctx, scratch, app, in m, th, u, titleFmt, smallFmt);
        DrawList(ctx, scratch, app, in m, th, u, smallFmt);
        DrawScrollbar(ctx, scratch, in m, th, u);
    }

    private static void DrawHeader(
        ID2D1DeviceContext ctx, ID2D1SolidColorBrush scratch,
        InkEngine app, in DocOverviewMetrics m, UiTheme th, float u,
        IDWriteTextFormat titleFmt, IDWriteTextFormat smallFmt)
    {
        string title = $"{Loc.T("文档概览")} {app.BarPageNow}/{Math.Max(1, m.PageCount)}";
        scratch.Color = th.Text;
        ctx.DrawText(title, titleFmt,
            new Rect(m.TitleRect.MinX, m.TitleRect.MinY,
                     MathF.Max(1f, m.TitleRect.MaxX - m.TitleRect.MinX),
                     MathF.Max(1f, m.TitleRect.MaxY - m.TitleRect.MinY)), scratch);

        var hover = app.DocOverview.Hover;
        var pressed = app.DocOverview.Pressed;
        if (m.HasSecondary)
        {
            string scrText = m.OnSecondary ? Loc.T("主屏") : Loc.T("副屏");
            DrawBtn(ctx, scratch, m.ScreenBtn, scrText,
                hover.Kind == DocOverviewHitKind.ToggleScreen,
                pressed.Kind == DocOverviewHitKind.ToggleScreen, th, u, smallFmt);
        }
        string dockText = app.DocOverview.Dock == DocOverviewDock.Left ? Loc.T("靠右") : Loc.T("靠左");
        DrawBtn(ctx, scratch, m.DockBtn, dockText,
            hover.Kind == DocOverviewHitKind.ToggleDock,
            pressed.Kind == DocOverviewHitKind.ToggleDock, th, u, smallFmt);
        DrawBtn(ctx, scratch, m.CloseBtn, "×",
            hover.Kind == DocOverviewHitKind.Close,
            pressed.Kind == DocOverviewHitKind.Close, th, u, smallFmt);

        scratch.Color = new Color4(th.PanelBorder.R, th.PanelBorder.G, th.PanelBorder.B, 0.55f);
        ctx.DrawLine(new System.Numerics.Vector2(m.Panel.MinX + 8f * u, m.Header.MaxY),
                     new System.Numerics.Vector2(m.Panel.MaxX - 8f * u, m.Header.MaxY),
                     scratch, 1f * u);
    }

    private static void DrawBtn(
        ID2D1DeviceContext ctx, ID2D1SolidColorBrush scratch,
        in RectF box, string label, bool hot, bool pressed,
        UiTheme th, float u, IDWriteTextFormat smallFmt)
    {
        var rf = new RawRectF(box.MinX, box.MinY, box.MaxX, box.MaxY);
        float r = 6f * u;
        if (hot || pressed)
        {
            scratch.Color = pressed
                ? new Color4(th.Text.R, th.Text.G, th.Text.B, 0.14f)
                : th.Hover;
            ctx.FillRoundedRectangle(new RoundedRectangle(rf, r, r), scratch);
        }
        scratch.Color = new Color4(th.PanelBorder.R, th.PanelBorder.G, th.PanelBorder.B, 0.55f);
        ctx.DrawRoundedRectangle(new RoundedRectangle(rf, r, r), scratch, 1f * u);
        scratch.Color = th.Text;
        ctx.DrawText(label, smallFmt,
            new Rect(box.MinX, box.MinY, box.MaxX - box.MinX, box.MaxY - box.MinY), scratch);
    }

    private static void DrawList(
        ID2D1DeviceContext ctx, ID2D1SolidColorBrush scratch,
        InkEngine app, in DocOverviewMetrics m, UiTheme th, float u,
        IDWriteTextFormat numFmt)
    {
        var clip = new RawRectF(m.ListViewport.MinX, m.ListViewport.MinY,
                                m.ListViewport.MaxX, m.ListViewport.MaxY);
        ctx.PushAxisAlignedClip(clip, AntialiasMode.Aliased);
        try
        {
            int currentIdx = Math.Max(0, app.BarPageNow - 1);
            var hover = app.DocOverview.Hover;
            var pressed = app.DocOverview.Pressed;
            var paperColor = app.ActiveDocPaperColor;

            for (int i = m.FirstVisible; i <= m.LastVisible && i < m.PageCount; i++)
            {
                var card = m.CardRect(i);
                var cardRf = new RawRectF(card.MinX, card.MinY, card.MaxX, card.MaxY);
                float cr = 8f * u;
                bool isCurrent = i == currentIdx;
                bool isHover = hover.Kind == DocOverviewHitKind.Page && hover.PageIndex == i;
                bool isPress = pressed.Kind == DocOverviewHitKind.Page && pressed.PageIndex == i;

                if (isCurrent)
                {
                    scratch.Color = new Color4(th.ActiveBg.R, th.ActiveBg.G, th.ActiveBg.B, 0.14f);
                    ctx.FillRoundedRectangle(new RoundedRectangle(cardRf, cr, cr), scratch);
                }
                else if (isHover || isPress)
                {
                    scratch.Color = isPress
                        ? new Color4(th.Text.R, th.Text.G, th.Text.B, 0.12f)
                        : th.Hover;
                    ctx.FillRoundedRectangle(new RoundedRectangle(cardRf, cr, cr), scratch);
                }

                var page = app.DocView.At(i);
                int srcW = page?.Spec?.OutW ?? 0;
                int srcH = page?.Spec?.OutH ?? 0;
                var thumbBox = DocOverviewLayout.FitAspect(m.ThumbAreaRect(i), srcW, srcH);
                var thumbRf = new RawRectF(thumbBox.MinX, thumbBox.MinY, thumbBox.MaxX, thumbBox.MaxY);

                scratch.Color = paperColor;
                ctx.FillRectangle(thumbRf, scratch);

                ID2D1Bitmap bmp = null;
                if (app.DocOverview.Thumbs != null && app.DocOverview.Thumbs.TryGet(i, out var thumbImg))
                {
                    bmp = thumbImg.GetBitmap(ctx);
                    if (bmp != null) thumbImg.DropCpuBytes();
                }
                else if (page?.Image != null)
                {
                    bmp = page.Image.GetBitmap(ctx);
                }
                if (bmp != null)
                    ctx.DrawBitmap(bmp, thumbRf, 1f, InterpolationMode.Linear, null, null);

                scratch.Color = isCurrent
                    ? th.ActiveBg
                    : new Color4(th.PanelBorder.R, th.PanelBorder.G, th.PanelBorder.B, 0.65f);
                ctx.DrawRectangle(thumbRf, scratch, (isCurrent ? 2f : 1f) * u);

                if (isCurrent)
                {
                    scratch.Color = th.ActiveBg;
                    ctx.DrawRoundedRectangle(new RoundedRectangle(cardRf, cr, cr), scratch, 2f * u);
                }

                var lbl = m.PageLabelRect(i);
                scratch.Color = isCurrent ? th.ActiveBg : th.TextMuted;
                ctx.DrawText((i + 1).ToString(), numFmt,
                    new Rect(lbl.MinX, lbl.MinY, lbl.MaxX - lbl.MinX, lbl.MaxY - lbl.MinY), scratch);
            }
        }
        finally
        {
            ctx.PopAxisAlignedClip();
        }
    }

    private static void DrawScrollbar(
        ID2D1DeviceContext ctx, ID2D1SolidColorBrush scratch,
        in DocOverviewMetrics m, UiTheme th, float u)
    {
        if (!m.HasScrollbar) return;
        float r = 4f * u;
        var trackRf = new RawRectF(m.ScrollTrack.MinX, m.ScrollTrack.MinY, m.ScrollTrack.MaxX, m.ScrollTrack.MaxY);
        scratch.Color = new Color4(th.Text.R, th.Text.G, th.Text.B, 0.08f);
        ctx.FillRoundedRectangle(new RoundedRectangle(trackRf, r, r), scratch);

        var thumbRf = new RawRectF(m.ScrollThumb.MinX, m.ScrollThumb.MinY, m.ScrollThumb.MaxX, m.ScrollThumb.MaxY);
        scratch.Color = new Color4(th.Text.R, th.Text.G, th.Text.B, 0.34f);
        ctx.FillRoundedRectangle(new RoundedRectangle(thumbRf, r, r), scratch);
    }
}
