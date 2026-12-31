// [职责] 阶段 3A：合并翻页+缩放条纯几何、8 档位置、拆分独立缩放条、PPT 聚焦阶梯与对侧精简条契约单测。
// [测试] --unittest PageZoomBar

using System;
using System.Collections.Generic;
using System.Numerics;
using InkEngine;
using InkUi;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsPageZoomBar
{
    private static bool Overlaps(RectF a, RectF b)
        => a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY;

    private static bool Inside(RectF inner, RectF outer, float tol = 0.01f)
        => inner.MinX >= outer.MinX - tol && inner.MinY >= outer.MinY - tol
        && inner.MaxX <= outer.MaxX + tol && inner.MaxY <= outer.MaxY + tol;

    private static float Cx(RectF r) => (r.MinX + r.MaxX) * 0.5f;
    private static float Cy(RectF r) => (r.MinY + r.MaxY) * 0.5f;

    [UnitTest]
    internal static void PageZoomBar_HorizontalMergedLayout_MenuCenteredAndNoOverlap()
    {
        foreach (float dpi in new[] { 1f, 1.5f })
        {
            var (w, h) = PptBar.MergedSize(hasZoom: true, vertical: false);
            Check.Near(371.08f, w, 0.05f);
            Check.Near(60f, h, 0.001f);

            var bar = PptBar.MergedRectAt(100f, 200f, dpi, hasZoom: true, vertical: false);
            Check.Near(100f + w * dpi, bar.MaxX, 0.05f);
            Check.Near(200f + 60f * dpi, bar.MaxY, 0.05f);

            var prev = PptBar.MergedArrowCell(bar, prev: true, dpi, vertical: false);
            var page = PptBar.MergedPageCell(bar, dpi, vertical: false);
            var next = PptBar.MergedArrowCell(bar, prev: false, dpi, vertical: false);
            var menu = PptBar.MergedMenuCell(bar, dpi, hasZoom: true, vertical: false);
            var zOut = PptBar.MergedZoomOutCell(bar, dpi, vertical: false);
            var zPct = PptBar.MergedZoomPctCell(bar, dpi, vertical: false);
            var zIn = PptBar.MergedZoomInCell(bar, dpi, vertical: false);

            RectF[] cells = { prev, page, next, menu, zOut, zPct, zIn };
            for (int i = 0; i < cells.Length; i++)
            {
                Check.True(cells[i].MaxX - cells[i].MinX > 1f && cells[i].MaxY - cells[i].MinY > 1f);
                for (int j = i + 1; j < cells.Length; j++)
                    Check.True(!Overlaps(cells[i], cells[j]), $"水平合并条热区 {i} 与 {j} 重叠");
            }

            float d1 = PptBar.MergedDivider1Pos(bar, dpi, vertical: false);
            float d2 = PptBar.MergedDivider2Pos(bar, dpi, vertical: false);
            Check.True(d1 > next.MaxX && d1 < menu.MinX, "分隔线 1 应在翻页组与菜单之间");
            Check.True(d2 > menu.MaxX && d2 < zOut.MinX, "分隔线 2 应在菜单与缩放组之间");
            Check.Near((d1 + d2) * 0.5f, Cx(menu), 0.05f);

            Check.Equal(PptBarZone.LeftArrow,
                PptBar.MergedZoneAt(bar, Cx(prev), Cy(prev), dpi, true, false));
            Check.Equal(PptBarZone.Page,
                PptBar.MergedZoneAt(bar, Cx(page), Cy(page), dpi, true, false));
            Check.Equal(PptBarZone.RightArrow,
                PptBar.MergedZoneAt(bar, Cx(next), Cy(next), dpi, true, false));
            Check.Equal(PptBarZone.Menu,
                PptBar.MergedZoneAt(bar, Cx(menu), Cy(menu), dpi, true, false));
            Check.Equal(PptBarZone.ZoomOut,
                PptBar.MergedZoneAt(bar, Cx(zOut), Cy(zOut), dpi, true, false));
            Check.Equal(PptBarZone.ZoomPct,
                PptBar.MergedZoneAt(bar, Cx(zPct), Cy(zPct), dpi, true, false));
            Check.Equal(PptBarZone.ZoomIn,
                PptBar.MergedZoneAt(bar, Cx(zIn), Cy(zIn), dpi, true, false));
            Check.Equal(PptBarZone.None,
                PptBar.MergedZoneAt(bar, d1, Cy(menu), dpi, true, false));
            Check.Equal(PptBarZone.None,
                PptBar.MergedZoneAt(bar, d2, Cy(menu), dpi, true, false));
        }

        // 白板（无缩放组）：仅翻页 + 菜单 = 225.08 × 60
        var (bw, bh) = PptBar.MergedSize(hasZoom: false, vertical: false);
        Check.Near(225.08f, bw, 0.05f);
        Check.Near(60f, bh, 0.001f);
        var boardBar = PptBar.MergedRectAt(0f, 0f, 1f, hasZoom: false, vertical: false);
        var boardMenu = PptBar.MergedMenuCell(boardBar, 1f, hasZoom: false, vertical: false);
        Check.Near(boardBar.MaxX, boardMenu.MaxX, 0.05f);
        Check.Equal(PptBarZone.Menu,
            PptBar.MergedZoneAt(boardBar, Cx(boardMenu), Cy(boardMenu), 1f, false, false));
        Check.True(!boardBar.Contains(boardBar.MaxX + 10f, 10f));
    }

    [UnitTest]
    internal static void PageZoomBar_VerticalMergedLayout_StacksAndZoomOrder()
    {
        foreach (float dpi in new[] { 1f, 1.25f })
        {
            var (w, h) = PptBar.MergedSize(hasZoom: true, vertical: true);
            Check.Near(60f, w, 0.001f);
            Check.Near(288f, h, 0.001f);
            var (bw, bh) = PptBar.MergedSize(hasZoom: false, vertical: true);
            Check.Near(60f, bw, 0.001f);
            Check.Near(172f, bh, 0.001f);

            var bar = PptBar.MergedRectAt(30f, 40f, dpi, hasZoom: true, vertical: true);
            var prev = PptBar.MergedArrowCell(bar, prev: true, dpi, vertical: true);
            var page = PptBar.MergedPageCell(bar, dpi, vertical: true);
            var next = PptBar.MergedArrowCell(bar, prev: false, dpi, vertical: true);
            var menu = PptBar.MergedMenuCell(bar, dpi, hasZoom: true, vertical: true);
            var zIn = PptBar.MergedZoomInCell(bar, dpi, vertical: true);
            var zPct = PptBar.MergedZoomPctCell(bar, dpi, vertical: true);
            var zOut = PptBar.MergedZoomOutCell(bar, dpi, vertical: true);

            RectF[] order = { prev, page, next, menu, zIn, zPct, zOut };
            for (int i = 0; i < order.Length; i++)
            {
                for (int j = i + 1; j < order.Length; j++)
                    Check.True(!Overlaps(order[i], order[j]), $"竖排热区 {i} 与 {j} 重叠");
                if (i + 1 < order.Length)
                    Check.True(order[i].MaxY <= order[i + 1].MinY + 0.01f, "竖排热区应自上而下排布");
            }
            Check.True(zIn.MinY < zPct.MinY && zPct.MinY < zOut.MinY, "竖排缩放应 + 在上、− 在下");
            Check.Near(bar.MaxY, zOut.MaxY, 0.05f);
            Check.Near(bar.MinY, prev.MinY, 0.05f);

            float d1 = PptBar.MergedDivider1Pos(bar, dpi, vertical: true);
            float d2 = PptBar.MergedDivider2Pos(bar, dpi, vertical: true);
            Check.True(d1 > next.MaxY && d1 < menu.MinY);
            Check.True(d2 > menu.MaxY && d2 < zIn.MinY);

            Check.Equal(PptBarZone.LeftArrow,
                PptBar.MergedZoneAt(bar, Cx(prev), Cy(prev), dpi, true, true));
            Check.Equal(PptBarZone.Page,
                PptBar.MergedZoneAt(bar, Cx(page), Cy(page), dpi, true, true));
            Check.Equal(PptBarZone.RightArrow,
                PptBar.MergedZoneAt(bar, Cx(next), Cy(next), dpi, true, true));
            Check.Equal(PptBarZone.Menu,
                PptBar.MergedZoneAt(bar, Cx(menu), Cy(menu), dpi, true, true));
            Check.Equal(PptBarZone.ZoomIn,
                PptBar.MergedZoneAt(bar, Cx(zIn), Cy(zIn), dpi, true, true));
            Check.Equal(PptBarZone.ZoomPct,
                PptBar.MergedZoneAt(bar, Cx(zPct), Cy(zPct), dpi, true, true));
            Check.Equal(PptBarZone.ZoomOut,
                PptBar.MergedZoneAt(bar, Cx(zOut), Cy(zOut), dpi, true, true));
            Check.Equal(PptBarZone.None,
                PptBar.MergedZoneAt(bar, Cx(bar), d1, dpi, true, true));
            Check.Equal(PptBarZone.None,
                PptBar.MergedZoneAt(bar, Cx(bar), d2, dpi, true, true));
        }
    }

    [UnitTest]
    internal static void PageZoomBar_VerticalPopups_OpenInwardAndClamped()
    {
        var screen = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        float mh = 60f, vh = 288f;
        var leftBar = new RectF { MinX = 16f, MinY = (1080f - vh) * 0.5f, MaxX = 16f + mh, MaxY = (1080f - vh) * 0.5f + vh };
        var rightBar = new RectF { MinX = 1920f - 16f - mh, MinY = leftBar.MinY, MaxX = 1920f - 16f, MaxY = leftBar.MaxY };

        var lm = PptBar.MenuRect(leftBar, 4, 1f, screen);
        Check.True(lm.MinX >= leftBar.MaxX - 0.01f, "左侧竖条菜单应向右展开");
        Check.True(Inside(lm, screen));
        var lz = PptBar.ZoomMenuRect(leftBar, 5, 1f, screen);
        Check.True(lz.MinX >= leftBar.MaxX - 0.01f, "左侧竖条缩放浮层应向右展开");
        Check.True(Inside(lz, screen));
        var lp = PptBar.PanelRect(leftBar, 60, 1f, screen);
        Check.True(lp.MinX >= leftBar.MaxX - 0.01f, "左侧竖条页号面板应向右展开");
        Check.True(Inside(lp, screen));

        var rm = PptBar.MenuRect(rightBar, 4, 1f, screen);
        Check.True(rm.MaxX <= rightBar.MinX + 0.01f, "右侧竖条菜单应向左展开");
        Check.True(Inside(rm, screen));
        var rz = PptBar.ZoomMenuRect(rightBar, 5, 1f, screen);
        Check.True(rz.MaxX <= rightBar.MinX + 0.01f, "右侧竖条缩放浮层应向左展开");
        Check.True(Inside(rz, screen));
        var rp = PptBar.PanelRect(rightBar, 60, 1f, screen);
        Check.True(rp.MaxX <= rightBar.MinX + 0.01f, "右侧竖条页号面板应向左展开");
        Check.True(Inside(rp, screen));

        // 窄屏下夹紧：整块必须在屏幕内不裁切
        var narrow = new RectF { MinX = 0f, MinY = 0f, MaxX = 360f, MaxY = 640f };
        var narrowRight = new RectF { MinX = 360f - 16f - mh, MinY = 200f, MaxX = 360f - 16f, MaxY = 488f };
        var nm = PptBar.MenuRect(narrowRight, 4, 1f, narrow);
        var nz = PptBar.ZoomMenuRect(narrowRight, 5, 1f, narrow);
        var np = PptBar.PanelRect(narrowRight, 5, 1f, narrow);
        Check.True(Inside(nm, narrow));
        Check.True(Inside(nz, narrow));
        Check.True(Inside(np, narrow));
        Check.True(Inside(nm, new RectF { MinX = 12f, MinY = 12f, MaxX = 348f, MaxY = 628f }));
    }

    [UnitTest]
    internal static void PageZoomBar_Positions_SymmetricAndFollowMainBar()
    {
        var keys = new Dictionary<PageZoomBarPosition, string>
        {
            [PageZoomBarPosition.BottomLeft] = "bottomLeft",
            [PageZoomBarPosition.BottomCenter] = "bottomCenter",
            [PageZoomBarPosition.BottomRight] = "bottomRight",
            [PageZoomBarPosition.MidLeft] = "midLeft",
            [PageZoomBarPosition.MidRight] = "midRight",
            [PageZoomBarPosition.Symmetric] = "symmetric",
            [PageZoomBarPosition.FollowMainBar] = "followMainBar",
            [PageZoomBarPosition.BottomCorners] = "bottomCorners",
            [PageZoomBarPosition.FollowAbove] = "followAbove",
        };
        foreach (var kv in keys)
        {
            Check.Equal(kv.Value, UiBarLayout.PageBarPositionKey(kv.Key));
            Check.True(UiBarLayout.TryParsePageBarPosition(kv.Value, out var parsed) && parsed == kv.Key);
        }
        Check.True(UiBarLayout.TryParsePageBarPosition("followSides", out var sides)
                   && sides == PageZoomBarPosition.FollowMainBar);
        Check.True(UiBarLayout.TryParsePageBarPosition(null, out var def) && def == PageZoomBarPosition.BottomLeft);
        Check.True(!UiBarLayout.TryParsePageBarPosition("bogus", out _));

        var rt = new BarLayoutRuntime();
        Check.Equal(PageZoomBarPosition.BottomLeft, rt.PageBarPosition);
        Check.True(!rt.PageBarPositionExplicit);
        Check.True(rt.PageBarEnabled);
        rt.PageBarEnabled = false;
        Check.True(!rt.PageBarEnabled);
        rt.PageBarEnabled = true;
        rt.PageBarPosition = PageZoomBarPosition.MidLeft;
        Check.True(rt.ResolveMergedBarOrientation(false));
        rt.PageBarPosition = PageZoomBarPosition.MidRight;
        Check.True(rt.ResolveMergedBarOrientation(false));
        rt.PageBarPosition = PageZoomBarPosition.Symmetric;
        Check.True(rt.ResolveMergedBarOrientation(false));
        rt.PageBarPosition = PageZoomBarPosition.BottomLeft;
        Check.True(!rt.ResolveMergedBarOrientation(true));
        rt.PageBarPosition = PageZoomBarPosition.BottomRight;
        Check.True(!rt.ResolveMergedBarOrientation(true));
        rt.PageBarPosition = PageZoomBarPosition.BottomCenter;
        Check.True(!rt.ResolveMergedBarOrientation(false));
        Check.True(!rt.ResolveMergedBarOrientation(true));
        rt.PageBarPosition = PageZoomBarPosition.BottomCorners;
        Check.True(!rt.ResolveMergedBarOrientation(false));
        Check.True(!rt.ResolveMergedBarOrientation(true));
        rt.PageBarPosition = PageZoomBarPosition.FollowMainBar;
        Check.True(!rt.ResolveMergedBarOrientation(false));
        Check.True(rt.ResolveMergedBarOrientation(true));
        rt.PageBarPosition = PageZoomBarPosition.FollowAbove;
        Check.True(!rt.ResolveMergedBarOrientation(false));
        Check.True(rt.ResolveMergedBarOrientation(true));

        var screen = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        var mainLeft = new RectF { MinX = 16f, MinY = 200f, MaxX = 72f, MaxY = 600f };
        var mainRight = new RectF { MinX = 1848f, MinY = 200f, MaxX = 1904f, MaxY = 600f };
        Check.True(rt.SymmetricFullOnRight(mainLeft, screen));
        Check.True(!rt.SymmetricFullOnRight(mainRight, screen));
        Check.True(!rt.SymmetricFullOnRight(RectF.Empty, screen));
        // 15% 屏宽居中死区：底部居中（含退出尾键）误偏左也不误翻；只有主栏明确靠左才翻转。
        var centerBar = new RectF { MinX = 760f, MinY = 1000f, MaxX = 1160f, MaxY = 1056f };
        Check.True(!rt.SymmetricFullOnRight(centerBar, screen), "居中主栏应固定左侧完整条");
        var slightlyLeft = new RectF { MinX = 560f, MinY = 1000f, MaxX = 960f, MaxY = 1056f };
        Check.True(!rt.SymmetricFullOnRight(slightlyLeft, screen), "左偏未超 15% 屏宽不误翻");
        var clearlyLeft = new RectF { MinX = 16f, MinY = 1000f, MaxX = 600f, MaxY = 1056f };
        Check.True(rt.SymmetricFullOnRight(clearlyLeft, screen), "主栏明确靠左才翻到右侧");
        var zeroWidth = new RectF { MinX = 500f, MinY = 0f, MaxX = 500f, MaxY = 100f };
        Check.True(!rt.SymmetricFullOnRight(zeroWidth, new RectF { MinX = 0f, MinY = 0f, MaxX = 0f, MaxY = 1080f }));

        var auto = new UiBarPlacementSpec(true, UiBarAnchor.TopLeft, 0f, 0f, UiBarItem.None,
            true, 0, 8f);
        var smallScreen = new RectF { MinX = 0f, MinY = 0f, MaxX = 1280f, MaxY = 720f };
        var hMain = new RectF { MinX = 400f, MinY = 650f, MaxX = 850f, MaxY = 706f };
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(auto, hMain, smallScreen, 218.6f, 56f, 1f, out var hPos));
        Check.True(hPos.X < hMain.MinX && MathF.Abs(hPos.Y - hMain.MinY) < 0.01f, "横主栏优先左右并排");
        Check.True(!Overlaps(new RectF { MinX = hPos.X, MinY = hPos.Y, MaxX = hPos.X + 218.6f, MaxY = hPos.Y + 56f }, hMain));

        var nearEdge = new RectF { MinX = 10f, MinY = 650f, MaxX = 460f, MaxY = 706f };
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(auto, nearEdge, smallScreen, 218.6f, 56f, 1f, out var flipped));
        Check.Near(468f, flipped.X, 0.05f);
        Check.Near(650f, flipped.Y, 0.05f);

        var vMainTop = new RectF { MinX = 20f, MinY = 200f, MaxX = 76f, MaxY = 600f };
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(auto, vMainTop, smallScreen, 56f, 172f, 1f, out var vAbove));
        Check.Near(20f, vAbove.X, 0.05f);
        Check.Near(20f, vAbove.Y, 0.05f);

        var vMainMid = new RectF { MinX = 20f, MinY = 100f, MaxX = 76f, MaxY = 500f };
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(auto, vMainMid, smallScreen, 56f, 288f, 1f, out var vInnerR));
        Check.Near(84f, vInnerR.X, 0.05f);
        Check.Near(156f, vInnerR.Y, 0.05f);

        var vMainMidRight = new RectF { MinX = 1200f, MinY = 100f, MaxX = 1256f, MaxY = 500f };
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(auto, vMainMidRight, smallScreen, 56f, 288f, 1f, out var vInnerL));
        Check.Near(1136f, vInnerL.X, 0.05f);
        Check.Near(156f, vInnerL.Y, 0.05f);

        // PptBar 合并条宽高与新旧位置契约兼容
        var (mw, mh) = PptBar.MergedSize(true, true);
        var merged = PptBar.MergedRectAt(0f, 0f, 1f, true, true);
        Check.Near(mw, merged.MaxX, 0.01f);
        Check.Near(mh, merged.MaxY, 0.01f);
    }

    [UnitTest]
    internal static void PageZoomBar_BottomCenterPlacementAndMainBarAvoidance()
    {
        var screen = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        float mw = 371.08f, mh = 60f, m = PptBar.EdgeMargin;
        float expectedCx = (1920f - mw) * 0.5f;
        float expectedBottom = 1080f - m - mh;

        // 主栏竖排在右侧：底中点稳居屏幕底部居中，不避让
        var sideMain = new RectF { MinX = 1840f, MinY = 200f, MaxX = 1896f, MaxY = 600f };
        var p = InkEngine.InkEngine.BottomCenterMergedTopLeft(screen, sideMain, 1f, mw, mh, m);
        Check.Near(expectedCx, p.X, 0.05f);
        Check.Near(expectedBottom, p.Y, 0.05f);

        // 主栏横排也在底中：与候选重叠 → 自动上让到主栏上方（间隔 8dpi）
        var bottomMain = new RectF { MinX = 600f, MinY = 1000f, MaxX = 1320f, MaxY = 1056f };
        var pAbove = InkEngine.InkEngine.BottomCenterMergedTopLeft(screen, bottomMain, 1f, mw, mh, m);
        Check.Near(expectedCx, pAbove.X, 0.05f);
        Check.Near(1000f - 8f - mh, pAbove.Y, 0.05f);
        Check.True(pAbove.Y + mh <= bottomMain.MinY, "底中条上让后不得与主栏重叠");

        // 全屏模态主栏（≥80% 宽高）不触发避让；空主栏同样贴底
        var fullMain = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        var pFull = InkEngine.InkEngine.BottomCenterMergedTopLeft(screen, fullMain, 1f, mw, mh, m);
        Check.Near(expectedBottom, pFull.Y, 0.05f);
        var pEmpty = InkEngine.InkEngine.BottomCenterMergedTopLeft(screen, RectF.Empty, 1f, mw, mh, m);
        Check.Near(expectedCx, pEmpty.X, 0.05f);
        Check.Near(expectedBottom, pEmpty.Y, 0.05f);
    }

    /// <summary>2026-12-31 群反馈：翻页条和缩放条绑在一个开关上，老师只想留翻页。</summary>
    [UnitTest]
    internal static void PageZoomBar_TwoSwitches_WorkSeparately()
    {
        var e = new InkEngine.InkEngine();
        e.SetPptModeForTest(true);
        foreach (var pos in Enum.GetValues<PageZoomBarPosition>())
        {
            e.PageBarPosition = pos;
            e.PageBarEnabled = true;
            e.ZoomBarEnabled = true;
            Check.True(e.PageBarVisible && (e.PageBarHasInlineZoom ^ e.DocZoomBar), $"{pos}：默认两条都在，缩放只出现一处");
            float both = Height(e.PptBarRect()) + Width(e.PptBarRect());

            e.ZoomBarEnabled = false;
            Check.True(e.PageBarVisible && !e.PageBarHasInlineZoom && !e.DocZoomBar, $"{pos}：只关缩放，翻页条还在");
            if (!e.BarSplitMode)
                Check.True(Height(e.PptBarRect()) + Width(e.PptBarRect()) < both, $"{pos}：合并条应跟着变短");

            e.PageBarEnabled = false;
            Check.True(!e.AnyPageBarVisible && !e.PageEdgeVisible, $"{pos}：都关 = 全没有");
            e.ZoomBarEnabled = true;
            Check.True(!e.PageBarVisible && e.DocZoomBar && e.AnyPageBarVisible, $"{pos}：只留缩放条");
            var z = e.DocZoomBarRect();
            Check.True(e.PptBarContains((z.MinX + z.MaxX) / 2, (z.MinY + z.MaxY) / 2), $"{pos}：看得见的缩放条要点得到");
            var hidden = e.PptBarRect();
            if (!hidden.Intersects(z))
                Check.True(!e.PptBarContains((hidden.MinX + hidden.MaxX) / 2, (hidden.MinY + hidden.MaxY) / 2),
                    $"{pos}：关掉的翻页条不许在原地吃点击");
        }

        // 老配置只有一个开关：关着的人升级后不该多出一条缩放条
        var old = UiProfilePreferences.ReadLegacy(k => k == "pageBarEnabled" ? "0" : null);
        Check.True(!old.PageBarEnabled && !old.ZoomBarEnabled);
        var prefs = new Dictionary<string, string>();
        foreach (var (page, zoom) in new[] { (true, true), (true, false), (false, true), (false, false) })
        {
            UiProfilePreferences.WriteToDictionary(prefs, new UiPreferenceValues { PageBarEnabled = page, ZoomBarEnabled = zoom });
            var back = UiProfilePreferences.Resolve(new UiProfile { Preferences = prefs }, _ => null, true);
            Check.True(back.PageBarEnabled == page && back.ZoomBarEnabled == zoom, $"存取往返 {page}/{zoom}");
        }

        var card = CoursewarePageBarLayout.Compute(0f, 336f, 0f, 0, true, false);
        Check.True(card.PageBarEnabled && !card.ZoomBarEnabled);
        Check.True(card.ZoomRow.MinY >= card.ToggleRow.MaxY - 0.01f && card.ZoomRow.MaxY < card.Buttons[0].MinY,
            "两行开关上下排开，九宫格在它们下面");

        static float Width(RectF r) => r.MaxX - r.MinX;
        static float Height(RectF r) => r.MaxY - r.MinY;
    }

    [UnitTest]
    internal static void PageZoomBar_ZoomKeepsClearOfPageBar()
    {
        var screen = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        var page = new RectF { MinX = 1500f, MinY = 1000f, MaxX = 1740f, MaxY = 1060f };
        var zoom = new RectF { MinX = 1700f, MinY = 1000f, MaxX = 1850f, MaxY = 1060f };
        var r = PptBar.KeepClear(zoom, page, screen, 1f);
        Check.True(!r.Intersects(page), "压到翻页条要让开");
        Check.True(r.MinX >= 0f && r.MaxX <= 1920f && r.MinY >= 0f && r.MaxY <= 1080f, "让开后还在屏幕里");
        Check.Near(150f, r.MaxX - r.MinX, 0.01f);
        var far = new RectF { MinX = 100f, MinY = 1000f, MaxX = 250f, MaxY = 1060f };
        Check.Near(100f, PptBar.KeepClear(far, page, screen, 1f).MinX, 0.001f);
    }

    [UnitTest]
    internal static void PageZoomBar_MasterSwitchHidesAllBars()
    {
        var e = new InkEngine.InkEngine();
        Check.True(e.PageBarEnabled, "总开关缺省应为开");
        e.SetPptModeForTest(true);
        Check.True(e.PageBarVisible, "总开关开启时 PPT 中翻页条应可见");
        e.PageBarEnabled = false;
        Check.True(!e.PageBarEnabled);
        Check.True(!e.PageBarVisible, "总开关关闭后合并/拆分/预览翻页条全部隐藏");
        Check.True(!e.PageEdgeVisible, "总开关关闭后对侧边缘条一并隐藏");
        e.PageBarEnabled = true;
        Check.True(e.PageBarEnabled && e.PageBarVisible);
    }

    [UnitTest]
    internal static void PageZoomBar_SplitModeIndependentVerticalZoomGeometry()
    {
        var (hw, hh) = PptBar.ZoomBarSize(false);
        Check.Near(PptBar.ZoomBarW, hw, 0.001f);
        Check.Near(PptBar.BarH, hh, 0.001f);

        foreach (float dpi in new[] { 1f, 1.5f })
        {
            var (w, h) = PptBar.ZoomBarSize(true);
            Check.Near(PptBar.BarH, w, 0.001f);
            Check.Near(PptBar.MergedZoomCellH * 3f, h, 0.001f);

            var bar = PptBar.ZoomBarRectAt(200f, 100f, dpi, vertical: true);
            Check.Near(200f + w * dpi, bar.MaxX, 0.01f);
            Check.Near(100f + h * dpi, bar.MaxY, 0.01f);

            var zIn = PptBar.ZoomInCell(bar, dpi, vertical: true);
            var zPct = PptBar.ZoomPctCell(bar, dpi, vertical: true);
            var zOut = PptBar.ZoomOutCell(bar, dpi, vertical: true);
            Check.True(zIn.MinY <= zPct.MinY && zPct.MinY <= zOut.MinY, "竖排缩放条应自上而下 [+][%][−]");
            Check.True(!Overlaps(zIn, zPct) && !Overlaps(zPct, zOut) && !Overlaps(zIn, zOut));
            Check.Near(bar.MinY, zIn.MinY, 0.01f);
            Check.Near(bar.MaxY, zOut.MaxY, 0.01f);
            Check.Equal(PptBarZone.ZoomIn, PptBar.ZoomBarZoneAt(bar, Cx(zIn), Cy(zIn), dpi, vertical: true));
            Check.Equal(PptBarZone.ZoomPct, PptBar.ZoomBarZoneAt(bar, Cx(zPct), Cy(zPct), dpi, vertical: true));
            Check.Equal(PptBarZone.ZoomOut, PptBar.ZoomBarZoneAt(bar, Cx(zOut), Cy(zOut), dpi, vertical: true));
            Check.Equal(PptBarZone.None, PptBar.ZoomBarZoneAt(bar, bar.MaxX + 5f, bar.MinY, dpi, vertical: true));
        }

        var screen = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        var vbar = PptBar.ZoomBarRectAt(16f, 480f, 1f, vertical: true);
        var menu = PptBar.ZoomMenuRect(vbar, 5, 1f, screen);
        Check.True(Inside(menu, screen));
        Check.True(menu.MinX >= vbar.MaxX - 0.01f, "竖排独立缩放条浮层应贴条内侧展开");
        var pct = PptBar.ZoomPctCell(vbar, 1f, vertical: true);
        Check.True(MathF.Abs(Cy(menu) - Cy(pct)) < 1f, "竖排独立缩放条浮层纵向应锚百分比格");
    }

    [UnitTest]
    internal static void PageZoomBar_PptZoomLadder_StepUpAndBackTo100()
    {
        float z = 1f;
        float[] expected = { 1.25f, 1.5f, 2f, 3f };
        foreach (float want in expected)
        {
            z = InkEngine.InkEngine.NextPptZoomStep(z, +1);
            Check.Near(want, z, 0.0001f);
        }
        Check.Near(3f, InkEngine.InkEngine.NextPptZoomStep(3f, +1), 0.0001f, "300% 已到顶");
        Check.Near(2f, InkEngine.InkEngine.NextPptZoomStep(3f, -1), 0.0001f);
        Check.Near(1.5f, InkEngine.InkEngine.NextPptZoomStep(2f, -1), 0.0001f);
        Check.Near(1.25f, InkEngine.InkEngine.NextPptZoomStep(1.5f, -1), 0.0001f);
        Check.Near(1f, InkEngine.InkEngine.NextPptZoomStep(1.25f, -1), 0.0001f, "125% 回落归 100%");
        Check.Near(1f, InkEngine.InkEngine.NextPptZoomStep(1f, -1), 0.0001f, "100% 已到底");

        Check.True(InkEngine.InkEngine.PptZoomTargetIsReset(1f));
        Check.True(InkEngine.InkEngine.PptZoomTargetIsReset(1.005f));
        Check.True(!InkEngine.InkEngine.PptZoomTargetIsReset(1.25f));
        Check.True(!InkEngine.InkEngine.PptZoomTargetIsReset(3f));
    }
}
