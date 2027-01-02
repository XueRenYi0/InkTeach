// [职责] 白板 ☰ →「白板背景…」的二级浮层绘制（6 个板色 3×2 + 4 档底纹）。
// [测试] --ppttest / --pptshow --boardbg

using System.Numerics;
using InkLocalization;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed partial class OverlayWindow
{
    /// <summary>白板 ☰ →「白板背景…」的二级浮层：6 个板色 3×2 + 4 档底纹。</summary>
    private void DrawBoardBgFlyout(InkEngine app)
    {
        float dpi = app.BarUnit;
        var theme = app.FloatingTheme;
        app.PptBoardBgRect(out var bg);
        DrawPanelCard(app, bg, theme.CornerRadius * dpi);

        var fmt = ReadoutFormatSmall(dpi);
        float pad = 12f * dpi;

        _scratch.Color = theme.TextMuted;
        _ctx.DrawText("背景颜色", fmt,
                      new Rect(bg.MinX + pad, bg.MinY + 8f * dpi, bg.MaxX - bg.MinX - pad * 2f, 18f * dpi),
                      _scratch);

        for (int i = 0; i < InkPalette.BoardPresets.Length; i++)
        {
            app.PptBoardBgColorRectAt(i, out var cell);
            var c = new Vector2((cell.MinX + cell.MaxX) * 0.5f, (cell.MinY + cell.MaxY) * 0.5f);
            float dotR = 16f * dpi, ringR = 20f * dpi;
            var col = InkPalette.BoardPresets[i].Color;

            bool active = MathF.Abs(col.R - app.BoardColor.R) < 0.02f
                       && MathF.Abs(col.G - app.BoardColor.G) < 0.02f
                       && MathF.Abs(col.B - app.BoardColor.B) < 0.02f;
            if (active)
            {
                _scratch.Color = theme.ActiveBg;
                _ctx.DrawEllipse(new Ellipse(c, ringR, ringR), _scratch, 2f * dpi);
            }

            _scratch.Color = col;
            _ctx.FillEllipse(new Ellipse(c, dotR, dotR), _scratch);
            // 白板色片在浅色面板上会“消失”，统一描一圈淡边（和卡片色片同一条规矩）。
            _scratch.Color = new Color4(theme.PanelBorder.R, theme.PanelBorder.G, theme.PanelBorder.B, 0.7f);
            _ctx.DrawEllipse(new Ellipse(c, dotR, dotR), _scratch, 1f * dpi);
        }

        _scratch.Color = theme.TextMuted;
        _ctx.DrawText("背景样式", fmt,
                      new Rect(bg.MinX + pad, bg.MinY + 132f * dpi,
                               bg.MaxX - bg.MinX - pad * 2f, 18f * dpi),
                      _scratch);

        string[] names = { "空白", "横线", "网格", "点阵" };
        for (int i = 0; i < 4; i++)
        {
            app.PptBoardBgPatternRectAt(i, out var r);
            bool active = app.PptBoardBgPatternChecked(i);
            var rr = new RoundedRectangle(
                new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 7f * dpi, 7f * dpi);
            _scratch.Color = active ? theme.ActiveBg : theme.Hover;
            _ctx.FillRoundedRectangle(rr, _scratch);
            _scratch.Color = active ? theme.ActiveText : theme.Text;
            _ctx.DrawText(names[i], fmt,
                          new Rect(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY),
                          _scratch);
        }

        _scratch.Color = theme.TextMuted;
        _ctx.DrawText("不透明度", fmt,
                      new Rect(bg.MinX + pad, bg.MinY + 196f * dpi,
                               bg.MaxX - bg.MinX - pad * 2f, 18f * dpi),
                      _scratch);

        string[] opacities = { "100", "85", "70", "55", "40" };
        for (int i = 0; i < opacities.Length; i++)
        {
            app.PptBoardBgOpacityRectAt(i, out var r);
            bool active = app.PptBoardBgOpacityChecked(i);
            var rr = new RoundedRectangle(
                new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 6f * dpi, 6f * dpi);
            _scratch.Color = active ? theme.ActiveBg : theme.Hover;
            _ctx.FillRoundedRectangle(rr, _scratch);
            _scratch.Color = active ? theme.ActiveText : theme.Text;
            _ctx.DrawText(opacities[i], fmt,
                          new Rect(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY),
                          _scratch);
        }

        _scratch.Color = theme.TextMuted;
        _ctx.DrawText("底纹间距", fmt,
                      new Rect(bg.MinX + pad, bg.MinY + 260f * dpi,
                               bg.MaxX - bg.MinX - pad * 2f, 18f * dpi),
                      _scratch);

        string[] steps = { "20", "30", "40", "64", "96" };
        for (int i = 0; i < steps.Length; i++)
        {
            app.PptBoardBgSpacingRectAt(i, out var r);
            bool active = app.PptBoardBgSpacingChecked(i);
            var rr = new RoundedRectangle(
                new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 6f * dpi, 6f * dpi);
            _scratch.Color = active ? theme.ActiveBg : theme.Hover;
            _ctx.FillRoundedRectangle(rr, _scratch);
            _scratch.Color = active ? theme.ActiveText : theme.Text;
            _ctx.DrawText(steps[i], fmt,
                          new Rect(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY),
                          _scratch);
        }
    }

    /// <summary>PPT ☰ →「历史墨迹…」二级浮层：按时间倒序列出可手动加载的历次板书。</summary>
    private void DrawPptHistoryFlyout(InkEngine app)
    {
        float dpi = app.BarUnit;
        var theme = app.FloatingTheme;
        app.PptHistoryRect(out var panel);
        DrawPanelCard(app, panel, theme.CornerRadius * dpi);

        var fmt = ReadoutFormatSmall(dpi);
        float pad = 10f * dpi;
        _scratch.Color = theme.TextMuted;
        _ctx.DrawText(Loc.Tr("历史墨迹"), fmt,
                      new Rect(panel.MinX + pad, panel.MinY + 6f * dpi,
                               panel.MaxX - panel.MinX - pad * 2f, 20f * dpi),
                      _scratch);

        int count = app.PptHistoryVisibleCount;
        if (count == 0)
        {
            app.PptHistoryItemRectAt(0, out var row);
            _scratch.Color = theme.TextMuted;
            _ctx.DrawText(Loc.Tr("暂无历史墨迹"), fmt,
                          new Rect(row.MinX + pad, row.MinY, row.MaxX - row.MinX - pad * 2f, row.MaxY - row.MinY),
                          _scratch);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            var info = app.PptHistorySessionAt(i);
            if (info == null) continue;
            app.PptHistoryItemRectAt(i, out var row);
            if (app.PptBarHover == 400 + i)
            {
                var bg = new Vortice.RawRectF(row.MinX + 2f * dpi, row.MinY + 2f * dpi,
                                              row.MaxX - 2f * dpi, row.MaxY - 2f * dpi);
                _scratch.Color = theme.Hover;
                _ctx.FillRoundedRectangle(new RoundedRectangle(bg, 6f * dpi, 6f * dpi), _scratch);
            }
            string left = info.TimeLabel;
            string right = info.DetailLabel;
            float rw = MeasureTextWidth(right, fmt);
            _scratch.Color = theme.Text;
            _ctx.DrawText(left, fmt,
                          new Rect(row.MinX + pad, row.MinY, row.MaxX - row.MinX - pad * 2f - rw, row.MaxY - row.MinY),
                          _scratch);
            _scratch.Color = theme.TextMuted;
            _ctx.DrawText(right, fmt,
                          new Rect(row.MaxX - pad - rw, row.MinY, rw, row.MaxY - row.MinY),
                          _scratch);
        }
    }

}
