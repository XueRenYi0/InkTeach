// [职责] 文档概览侧栏的纯布局、目标屏选择、滚动与命中判定（零 Win32/D2D 依赖，单测直达）。
// [测试] --unittest DocOverview

using System;
using System.Collections.Generic;

namespace InkEngine;

/// <summary>文档概览侧栏停靠在目标屏的哪一侧。</summary>
internal enum DocOverviewDock
{
    Left = 0,
    Right = 1,
}

/// <summary>文档概览侧栏优先显示在哪一块屏幕（单屏时自动回退主屏）。</summary>
internal enum DocOverviewScreen
{
    Primary = 0,
    Secondary = 1,
}

/// <summary>文档概览侧栏的命中种类。</summary>
internal enum DocOverviewHitKind
{
    None = 0,
    Page = 1,
    ToggleDock = 2,
    ToggleScreen = 3,
    Close = 4,
    ScrollbarTrack = 5,
    Background = 6,
}

/// <summary>文档概览侧栏的一次命中结果（<see cref="PageIndex"/> 从 0 起，非页项为 -1）。</summary>
internal readonly record struct DocOverviewHit(DocOverviewHitKind Kind, int PageIndex = -1);

/// <summary>文档概览侧栏这一帧的完整几何（全部为物理屏幕坐标）。</summary>
internal readonly struct DocOverviewMetrics
{
    public readonly RectF TargetScreen;
    public readonly RectF Panel;
    public readonly RectF Header;
    public readonly RectF TitleRect;
    public readonly RectF ScreenBtn;
    public readonly RectF DockBtn;
    public readonly RectF CloseBtn;
    public readonly RectF ListViewport;
    public readonly RectF ScrollTrack;
    public readonly RectF ScrollThumb;
    public readonly bool HasSecondary;
    public readonly bool OnSecondary;
    public readonly bool HasScrollbar;
    public readonly float Unit;
    public readonly float CardWidth;
    public readonly float CardHeight;
    public readonly float ThumbBoxHeight;
    public readonly float CardGap;
    public readonly float Stride;
    public readonly float CardLeft;
    public readonly float ContentHeight;
    public readonly float MaxScroll;
    public readonly float ScrollY;
    public readonly int PageCount;
    public readonly int FirstVisible;
    public readonly int LastVisible;

    public DocOverviewMetrics(
        RectF targetScreen, RectF panel, RectF header, RectF titleRect,
        RectF screenBtn, RectF dockBtn, RectF closeBtn,
        RectF listViewport, RectF scrollTrack, RectF scrollThumb,
        bool hasSecondary, bool onSecondary, bool hasScrollbar,
        float unit, float cardWidth, float cardHeight, float thumbBoxHeight,
        float cardGap, float stride, float cardLeft,
        float contentHeight, float maxScroll, float scrollY,
        int pageCount, int firstVisible, int lastVisible)
    {
        TargetScreen = targetScreen; Panel = panel; Header = header; TitleRect = titleRect;
        ScreenBtn = screenBtn; DockBtn = dockBtn; CloseBtn = closeBtn;
        ListViewport = listViewport; ScrollTrack = scrollTrack; ScrollThumb = scrollThumb;
        HasSecondary = hasSecondary; OnSecondary = onSecondary; HasScrollbar = hasScrollbar;
        Unit = unit; CardWidth = cardWidth; CardHeight = cardHeight; ThumbBoxHeight = thumbBoxHeight;
        CardGap = cardGap; Stride = stride; CardLeft = cardLeft;
        ContentHeight = contentHeight; MaxScroll = maxScroll; ScrollY = scrollY;
        PageCount = pageCount; FirstVisible = firstVisible; LastVisible = lastVisible;
    }

    /// <summary>第 <paramref name="pageIndex"/> 页（0 起）整张卡片的屏幕矩形。</summary>
    public RectF CardRect(int pageIndex)
    {
        float top = ListViewport.MinY + pageIndex * Stride - ScrollY;
        return new RectF
        {
            MinX = CardLeft,
            MinY = top,
            MaxX = CardLeft + CardWidth,
            MaxY = top + CardHeight,
        };
    }

    /// <summary>第 <paramref name="pageIndex"/> 页缩略图外框（等比适配原页尺寸前）。</summary>
    public RectF ThumbAreaRect(int pageIndex)
    {
        var c = CardRect(pageIndex);
        float pad = 6f * Unit;
        return new RectF
        {
            MinX = c.MinX + pad,
            MinY = c.MinY + pad,
            MaxX = c.MaxX - pad,
            MaxY = c.MinY + pad + ThumbBoxHeight,
        };
    }

    /// <summary>第 <paramref name="pageIndex"/> 页页码文字区域。</summary>
    public RectF PageLabelRect(int pageIndex)
    {
        var c = CardRect(pageIndex);
        return new RectF
        {
            MinX = c.MinX + 4f * Unit,
            MinY = c.MinY + 6f * Unit + ThumbBoxHeight + 2f * Unit,
            MaxX = c.MaxX - 4f * Unit,
            MaxY = c.MaxY - 4f * Unit,
        };
    }
}

/// <summary>文档概览侧栏的纯布局、屏选、滚动与命中工具。</summary>
internal static class DocOverviewLayout
{
    public const float PanelWidthLogical = 228f;
    public const float MarginLogical = 16f;
    public const float HeaderHeightLogical = 44f;
    public const float ThumbBoxHeightLogical = 122f;
    public const float CardHeightLogical = 154f;
    public const float CardGapLogical = 10f;
    public const int ThumbMaxPxW = 200;
    public const int ThumbMaxPxH = 260;

    /// <summary>
    /// 按偏好选择侧栏所在屏幕。单屏时强制主屏；多屏时支持主屏 / 扩展屏切换。
    /// Windows 主屏左上角恒为 (0,0)。
    /// </summary>
    public static RectF ResolveTargetScreen(
        IReadOnlyList<RectF> monitors, DocOverviewScreen pref,
        out bool hasSecondary, out bool onSecondary)
    {
        hasSecondary = false;
        onSecondary = false;
        if (monitors == null || monitors.Count == 0) return RectF.Empty;

        int primaryIdx = 0;
        int secondaryIdx = -1;
        for (int i = 0; i < monitors.Count; i++)
        {
            var r = monitors[i];
            if (DocSecondaryScreen.IsPrimaryWindow((int)MathF.Round(r.MinX), (int)MathF.Round(r.MinY)))
                primaryIdx = i;
            else if (secondaryIdx < 0)
                secondaryIdx = i;
        }
        hasSecondary = secondaryIdx >= 0;
        if (pref == DocOverviewScreen.Secondary && hasSecondary)
        {
            onSecondary = true;
            return monitors[secondaryIdx];
        }
        return monitors[primaryIdx];
    }

    /// <summary>计算这一帧文档概览侧栏的全部矩形与可见页区间。</summary>
    public static DocOverviewMetrics Compute(
        IReadOnlyList<RectF> monitors, float unit,
        DocOverviewDock dock, DocOverviewScreen screenPref,
        int pageCount, float scrollY)
    {
        float u = MathF.Max(0.5f, unit);
        var screen = ResolveTargetScreen(monitors, screenPref, out bool hasSec, out bool onSec);
        float sw = MathF.Max(1f, screen.MaxX - screen.MinX);
        float sh = MathF.Max(1f, screen.MaxY - screen.MinY);

        float margin = MarginLogical * u;
        float panelW = MathF.Min(PanelWidthLogical * u, MathF.Max(140f * u, sw * 0.36f));
        float panelH = MathF.Max(160f * u, sh - margin * 2f);
        float px = dock == DocOverviewDock.Right
            ? screen.MaxX - margin - panelW
            : screen.MinX + margin;
        float py = screen.MinY + margin;
        var panel = new RectF { MinX = px, MinY = py, MaxX = px + panelW, MaxY = py + panelH };

        float headerH = HeaderHeightLogical * u;
        var header = new RectF { MinX = px, MinY = py, MaxX = px + panelW, MaxY = py + headerH };

        float btnH = 26f * u;
        float btnY = py + (headerH - btnH) * 0.5f;
        float btnGap = 5f * u;
        float closeW = 26f * u;
        float dockW = 36f * u;
        float scrW = 40f * u;

        float right = panel.MaxX - 10f * u;
        var closeBtn = new RectF { MinX = right - closeW, MinY = btnY, MaxX = right, MaxY = btnY + btnH };
        right = closeBtn.MinX - btnGap;
        var dockBtn = new RectF { MinX = right - dockW, MinY = btnY, MaxX = right, MaxY = btnY + btnH };
        right = dockBtn.MinX - btnGap;
        var screenBtn = hasSec
            ? new RectF { MinX = right - scrW, MinY = btnY, MaxX = right, MaxY = btnY + btnH }
            : RectF.Empty;
        float titleMaxX = hasSec ? screenBtn.MinX - 6f * u : dockBtn.MinX - 6f * u;
        var titleRect = new RectF { MinX = px + 12f * u, MinY = py, MaxX = MathF.Max(px + 20f * u, titleMaxX), MaxY = py + headerH };

        float scrollTrackW = 8f * u;
        float listPadX = 10f * u;
        var listVp = new RectF
        {
            MinX = px + listPadX,
            MinY = header.MaxY + 6f * u,
            MaxX = panel.MaxX - listPadX - scrollTrackW - 4f * u,
            MaxY = panel.MaxY - 10f * u,
        };
        float listH = MathF.Max(1f, listVp.MaxY - listVp.MinY);

        float cardW = MathF.Max(40f * u, listVp.MaxX - listVp.MinX);
        float cardH = CardHeightLogical * u;
        float thumbH = ThumbBoxHeightLogical * u;
        float gap = CardGapLogical * u;
        float stride = cardH + gap;
        int n = Math.Max(0, pageCount);
        float contentH = n > 0 ? n * stride - gap : 0f;
        float maxScroll = MathF.Max(0f, contentH - listH);
        float clampedScroll = Math.Clamp(scrollY, 0f, maxScroll);

        int firstVis = n > 0 ? Math.Clamp((int)MathF.Floor(clampedScroll / stride), 0, n - 1) : 0;
        int lastVis = n > 0 ? Math.Clamp((int)MathF.Ceiling((clampedScroll + listH) / stride) - 1, 0, n - 1) : -1;

        bool hasScroll = maxScroll > 0.5f;
        var scrollTrack = new RectF
        {
            MinX = panel.MaxX - 6f * u - scrollTrackW,
            MinY = listVp.MinY,
            MaxX = panel.MaxX - 6f * u,
            MaxY = listVp.MaxY,
        };
        RectF scrollThumb = RectF.Empty;
        if (hasScroll)
        {
            float thumbLen = MathF.Max(28f * u, listH * (listH / contentH));
            thumbLen = MathF.Min(listH, thumbLen);
            float t = clampedScroll / maxScroll;
            float ty = scrollTrack.MinY + t * (listH - thumbLen);
            scrollThumb = new RectF
            {
                MinX = scrollTrack.MinX,
                MinY = ty,
                MaxX = scrollTrack.MaxX,
                MaxY = ty + thumbLen,
            };
        }

        return new DocOverviewMetrics(
            screen, panel, header, titleRect, screenBtn, dockBtn, closeBtn,
            listVp, scrollTrack, scrollThumb, hasSec, onSec, hasScroll,
            u, cardW, cardH, thumbH, gap, stride, listVp.MinX,
            contentH, maxScroll, clampedScroll, n, firstVis, lastVis);
    }

    /// <summary>屏幕坐标 (x, y) 命中侧栏的哪一块。</summary>
    public static DocOverviewHit HitTest(in DocOverviewMetrics m, float x, float y)
    {
        if (!m.Panel.Contains(x, y)) return new DocOverviewHit(DocOverviewHitKind.None);
        if (m.CloseBtn.Contains(x, y)) return new DocOverviewHit(DocOverviewHitKind.Close);
        if (m.DockBtn.Contains(x, y)) return new DocOverviewHit(DocOverviewHitKind.ToggleDock);
        if (m.HasSecondary && m.ScreenBtn.Contains(x, y))
            return new DocOverviewHit(DocOverviewHitKind.ToggleScreen);
        if (m.HasScrollbar && m.ScrollTrack.Contains(x, y))
            return new DocOverviewHit(DocOverviewHitKind.ScrollbarTrack);
        if (m.ListViewport.Contains(x, y) && m.PageCount > 0)
        {
            float relY = y - m.ListViewport.MinY + m.ScrollY;
            if (relY >= 0f)
            {
                int idx = (int)MathF.Floor(relY / m.Stride);
                if (idx >= 0 && idx < m.PageCount && m.CardRect(idx).Contains(x, y))
                    return new DocOverviewHit(DocOverviewHitKind.Page, idx);
            }
        }
        return new DocOverviewHit(DocOverviewHitKind.Background);
    }

    /// <summary>滚轮滚动一步（delta 与 Win32 WM_MOUSEWHEEL 同号：向下为负）。</summary>
    public static float ScrollByWheel(in DocOverviewMetrics m, float currentScroll, int wheelDelta)
    {
        if (m.MaxScroll <= 0.5f || wheelDelta == 0) return 0f;
        float step = m.Stride * 0.75f;
        float next = currentScroll - (wheelDelta / 120f) * step;
        return Math.Clamp(next, 0f, m.MaxScroll);
    }

    /// <summary>把滚动条上的点击/拖动 Y 坐标映射到 ScrollY。</summary>
    public static float ScrollFromTrackY(in DocOverviewMetrics m, float y)
    {
        if (!m.HasScrollbar) return 0f;
        float trackH = m.ScrollTrack.MaxY - m.ScrollTrack.MinY;
        float thumbH = m.ScrollThumb.MaxY - m.ScrollThumb.MinY;
        float usable = MathF.Max(1f, trackH - thumbH);
        float t = Math.Clamp((y - m.ScrollTrack.MinY - thumbH * 0.5f) / usable, 0f, 1f);
        return t * m.MaxScroll;
    }

    /// <summary>当前页不在视口内时，计算最小滚动偏移让它完整露出来。</summary>
    public static float EnsurePageVisible(in DocOverviewMetrics m, int pageIndex, float currentScroll)
    {
        if (pageIndex < 0 || pageIndex >= m.PageCount || m.MaxScroll <= 0.5f) return Math.Clamp(currentScroll, 0f, m.MaxScroll);
        float itemTop = pageIndex * m.Stride;
        float itemBot = itemTop + m.CardHeight;
        float vpH = m.ListViewport.MaxY - m.ListViewport.MinY;
        if (itemTop < currentScroll) return Math.Clamp(itemTop, 0f, m.MaxScroll);
        if (itemBot > currentScroll + vpH) return Math.Clamp(itemBot - vpH, 0f, m.MaxScroll);
        return Math.Clamp(currentScroll, 0f, m.MaxScroll);
    }

    /// <summary>按原页宽高比算出缩略图渲染像素尺寸（上限 maxW×maxH，最小 16×16）。</summary>
    public static (int W, int H) ThumbPixelSize(int pageW, int pageH, int maxW = ThumbMaxPxW, int maxH = ThumbMaxPxH)
    {
        if (pageW <= 0 || pageH <= 0) return (Math.Min(160, maxW), Math.Min(210, maxH));
        float scale = MathF.Min((float)maxW / pageW, (float)maxH / pageH);
        int w = Math.Max(16, (int)MathF.Round(pageW * scale));
        int h = Math.Max(16, (int)MathF.Round(pageH * scale));
        return (Math.Min(w, maxW), Math.Min(h, maxH));
    }

    /// <summary>把原页宽高比等比居中塞进目标矩形 <paramref name="box"/> 里。</summary>
    public static RectF FitAspect(in RectF box, int srcW, int srcH)
    {
        float bw = box.MaxX - box.MinX;
        float bh = box.MaxY - box.MinY;
        if (bw <= 1f || bh <= 1f) return box;
        float sw = srcW > 0 ? srcW : 3f;
        float sh = srcH > 0 ? srcH : 4f;
        float s = MathF.Min(bw / sw, bh / sh);
        float w = sw * s, h = sh * s;
        float x = box.MinX + (bw - w) * 0.5f;
        float y = box.MinY + (bh - h) * 0.5f;
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }
}
