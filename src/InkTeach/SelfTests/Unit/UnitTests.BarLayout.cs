// [职责] 浮动条中性布局契约（锚点/items 映射/旧默认等价/缓存）L1 纯逻辑单测。
// [测试] --unittest UiBarLayout

using System.Collections.Generic;
using System.Numerics;
using InkEngine;
using InkUi;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsBarLayout
{
    [UnitTest]
    internal static void UiBarLayout_AnchorPlacement_MatchesLegacyDefaultsAndSolver()
    {
        var screen = new RectF { MinX = -320f, MinY = 40f, MaxX = 1600f, MaxY = 1120f };
        foreach (float unit in new[] { 1f, 1.25f, 1.5f })
        {
            // Profile 默认模板的底部左/右锚点 = 旧 PptBar 默认位置（精确相等，保证默认像素不漂）。
            var page = new UiBarSurfaceLayout
            {
                Anchor = UiBarAnchor.BottomLeft,
                OffsetX = PptBar.EdgeMargin,
                OffsetY = PptBar.EdgeMargin,
            };
            Check.True(UiBarLayout.TryPlacePageBar(page, screen, unit, false, out var pt));
            var legacyPage = PptBar.DefaultTopLeft(screen, unit);
            Check.Equal(legacyPage.X, pt.X);
            Check.Equal(legacyPage.Y, pt.Y);

            var zoom = new UiBarSurfaceLayout
            {
                Anchor = UiBarAnchor.BottomRight,
                OffsetX = PptBar.EdgeMargin,
                OffsetY = PptBar.EdgeMargin,
            };
            Check.True(UiBarLayout.TryPlaceZoomBar(zoom, screen, unit, out var zt));
            var legacyZoom = PptBar.ZoomBarDefaultTopLeft(screen, unit);
            Check.Equal(legacyZoom.X, zt.X);
            Check.Equal(legacyZoom.Y, zt.Y);

            var edge = new UiBarSurfaceLayout
            {
                Anchor = UiBarAnchor.MidLeft,
                OffsetX = PageEdge.EdgeMargin,
                OffsetY = 0f,
            };
            foreach (bool left in new[] { true, false })
            {
                Check.True(UiBarLayout.TryPlacePageEdge(edge, screen, unit, left, out var et));
                var legacyEdge = PageEdge.LegacyTopLeft(screen, left, unit);
                Check.Equal(legacyEdge.X, et.X);
                Check.Equal(legacyEdge.Y, et.Y);
            }
        }

        // 与 UiLayoutSolver 锚点语义逐项一致（偏移从锚点边向内为正；任意工作区/逻辑单位）。
        (string Name, UiBarAnchor Anchor)[] anchors =
        {
            ("topLeft", UiBarAnchor.TopLeft), ("topCenter", UiBarAnchor.TopCenter),
            ("topRight", UiBarAnchor.TopRight), ("midLeft", UiBarAnchor.MidLeft),
            ("center", UiBarAnchor.Center), ("midRight", UiBarAnchor.MidRight),
            ("bottomLeft", UiBarAnchor.BottomLeft), ("bottomCenter", UiBarAnchor.BottomCenter),
            ("bottomRight", UiBarAnchor.BottomRight),
        };
        float u = 1.5f;
        var area = new UiRect(screen.MinX / u, screen.MinY / u, screen.MaxX / u, screen.MaxY / u);
        var ctx = new UiLayoutContext { WorkWidth = area.Width, WorkHeight = area.Height };
        foreach (var (name, anchor) in anchors)
        {
            var pl = new UiPlacement { Anchor = name, OffsetX = 12f, OffsetY = 34f, WorkArea = false };
            Check.True(UiLayoutSolver.TryPlaceOriginByAnchor(pl, area, 219f, 56f, out float sx, out float sy));
            Check.True(UiBarLayout.TryPlaceTopLeft(anchor, 12f, 34f, screen, 219f, 56f, u, out Vector2 got));
            Check.Near(sx * u, got.X, 0.05f);
            Check.Near(sy * u, got.Y, 0.05f);
        }
        Check.True(UiLayoutSolver.PlaceByAnchor(new UiPlacement { Anchor = "bottomCenter" }, 400f, 56f, ctx, out _));
        Check.True(!UiBarLayout.TryPlacePageBar(null, screen, 1f, false, out _));
        Check.True(!UiBarLayout.TryPlaceZoomBar(null, screen, 1f, out _));
        Check.True(!UiBarLayout.TryPlacePageEdge(null, screen, 1f, true, out _));
    }

    [UnitTest]
    internal static void UiBarLayout_ActionMapping_ItemsFallbackAndCache()
    {
        var map = new Dictionary<string, UiBarItem>
        {
            ["page.prev"] = UiBarItem.PagePrev,
            ["page.panel"] = UiBarItem.PagePanel,
            ["page.next"] = UiBarItem.PageNext,
            ["page.menu"] = UiBarItem.PageMenu,
            ["ppt.focus"] = UiBarItem.PageFocus,
            ["doc.zoomOut"] = UiBarItem.ZoomOut,
            ["doc.zoomPct"] = UiBarItem.ZoomPct,
            ["doc.zoomIn"] = UiBarItem.ZoomIn,
            ["edge.prev"] = UiBarItem.EdgePrev,
            ["edge.next"] = UiBarItem.EdgeNext,
        };
        foreach (var kv in map)
            Check.True(UiBarLayout.TryMapActionId(kv.Key, out var item) && item == kv.Value, kv.Key);
        Check.True(!UiBarLayout.TryMapActionId("future.unknown", out _));
        Check.True(!UiBarLayout.TryMapActionId(null, out _));

        // 固定槽语义：items 只决定已知项在/不在（focus 可选）；顺序不改变条内固定布局。
        Check.Equal(UiBarItem.PageCore | UiBarItem.PageFocus,
            UiBarLayout.EffectivePageItems(UiBarItem.PageCore | UiBarItem.PageFocus));
        Check.Equal(UiBarItem.PageCore, UiBarLayout.EffectivePageItems(UiBarItem.PageCore));
        Check.Equal(UiBarItem.PageCore | UiBarItem.PageFocus, UiBarLayout.EffectivePageItems(UiBarItem.PageFocus));
        Check.Equal(UiBarItem.PageCore | UiBarItem.PageFocus, UiBarLayout.EffectivePageItems(UiBarItem.None));
        Check.Equal(UiBarItem.PageCore,
            UiBarLayout.EffectivePageItems(UiBarItem.PageCore | UiBarItem.ZoomOut));
        Check.Equal(UiBarItem.ZoomCore, UiBarLayout.EffectiveZoomItems(UiBarItem.ZoomOut | UiBarItem.ZoomPct));
        Check.Equal(UiBarItem.ZoomCore, UiBarLayout.EffectiveZoomItems(UiBarItem.None));
        Check.Equal(UiBarItem.EdgeCore, UiBarLayout.EffectiveEdgeItems(UiBarItem.EdgeNext));
        Check.Equal(UiBarItem.EdgeCore, UiBarLayout.EffectiveEdgeItems(UiBarItem.None));

        Check.True(UiBarLayout.TryParseAnchor(null, out var def) && def == UiBarAnchor.BottomCenter);
        Check.True(UiBarLayout.TryParseAnchor("midRight", out var mid) && mid == UiBarAnchor.MidRight);
        Check.True(!UiBarLayout.TryParseAnchor("bogus", out _));

        // 引擎缓存（值类型、Apply 一次）：覆盖只读字段；未提供 Surface = 旧默认。
        var rt = new BarLayoutRuntime();
        rt.Apply(new UiBarLayoutProfile
        {
            PptPageBar = new UiBarSurfaceLayout
            {
                Anchor = UiBarAnchor.TopRight, OffsetX = 24f, OffsetY = 32f,
                Items = UiBarItem.PageCore,
            },
            PageEdge = new UiBarSurfaceLayout
            {
                Anchor = UiBarAnchor.BottomLeft, OffsetX = 80f, OffsetY = 20f,
                Items = UiBarItem.EdgeCore,
            },
        });
        Check.True(rt.PptPageBar.Valid && rt.PptPageBar.Anchor == UiBarAnchor.TopRight);
        Check.True(!rt.DocPageBar.Valid && !rt.DocZoomBar.Valid);
        Check.True(rt.PageEdgePpt.Valid && rt.PageEdgeBoard.Valid && rt.PageEdge.Valid);
        Check.True(rt.PptPageBar.Anchor == UiBarAnchor.TopRight
                   && rt.PageEdgePpt.Anchor == UiBarAnchor.BottomLeft);
        Check.True(rt.PptPageBar.SameAnchor(rt.PptPageBar));
        var legacy = new UiBarPlacementSpec(false, default, 0f, 0f, UiBarItem.None);
        Check.True(!rt.PptPageBar.SameAnchor(legacy));
        Check.True(legacy.SameAnchor(default));
    }

    [UnitTest]
    internal static void UiRuntimeMode_PrecedenceAndOverrideMerge()
    {
        // P3.4c-part2：三区 mode 选择优先级（白板 > PPT > 文档 > 基础），未知值回退基础
        Check.Equal("", UiRuntimeMode.FromState(false, false, false));
        Check.Equal("pdf", UiRuntimeMode.FromState(false, true, false));
        Check.Equal("ppt", UiRuntimeMode.FromState(true, false, false));
        Check.Equal("ppt", UiRuntimeMode.FromState(true, true, false));
        Check.Equal("whiteboard", UiRuntimeMode.FromState(false, false, true));
        Check.Equal("whiteboard", UiRuntimeMode.FromState(true, true, true));
        Check.Equal("ppt", UiRuntimeMode.Normalize("ppt"));
        Check.Equal("pdf", UiRuntimeMode.Normalize(" pdf "));
        Check.Equal("whiteboard", UiRuntimeMode.Normalize("whiteboard"));
        Check.Equal("", UiRuntimeMode.Normalize("bogus"));
        Check.Equal("", UiRuntimeMode.Normalize(null));

        // ResolveSurface：基础克隆 + override AddItems 追加；显式 Items 整份替换后再追加 AddItems
        var p = UiProfileTemplates.CreateDefault("merge", "合并");
        int baseSecCount = p.Surfaces["secondaryBar"].Items.Count;
        p.Overrides["ppt"]["secondaryBar"] = new UiSurfaceOverride
        {
            AddItems = new List<string> { UiActionIds.ActionUndo, UiActionIds.ActionRedo },
        };
        var sec = p.ResolveSurface("ppt", "secondaryBar");
        Check.True(sec != null && !ReferenceEquals(sec, p.Surfaces["secondaryBar"]), "ResolveSurface 应克隆基础");
        Check.Equal(baseSecCount + 2, sec.Items.Count);
        Check.Equal(UiActionIds.ActionRedo, sec.Items[^1]);
        Check.Equal(baseSecCount, p.Surfaces["secondaryBar"].Items.Count); // 基础不被改动

        p.Overrides["pdf"]["quickDisc"] = new UiSurfaceOverride
        {
            Items = new List<string> { UiActionIds.ToolPen },
            AddItems = new List<string> { "ppt.focus" },
        };
        var disc = p.ResolveSurface("pdf", "quickDisc");
        Check.Equal(2, disc.Items.Count);
        Check.Equal(UiActionIds.ToolPen, disc.Items[0]);
        Check.Equal("ppt.focus", disc.Items[1]);

        // Enabled=false override：解析结果禁用，基础表面仍启用；缺失表面 + override 可创建虚拟表面
        p.Overrides["whiteboard"]["secondaryBar"] = new UiSurfaceOverride { Enabled = false };
        Check.True(!p.ResolveSurface("whiteboard", "secondaryBar").Enabled && p.Surfaces["secondaryBar"].Enabled);
        Check.True(p.ResolveSurface("whiteboard", "secondaryBar").Items.Count == baseSecCount);
        Check.True(p.ResolveSurface("ppt", "missingBar") == null, "无基础且无 override 返回 null");
        p.Overrides["ppt"]["orphanBar"] = new UiSurfaceOverride
        {
            Enabled = true,
            Items = new List<string> { UiActionIds.PageClear, "future.unknown" },
        };
        var orphan = p.ResolveSurface("ppt", "orphanBar");
        Check.True(orphan != null && orphan.Enabled && orphan.Items.Count == 2, "override 可单独定义表面");
        Check.True(p.ResolveSurface("", "secondaryBar").Enabled, "基础 mode 不受三区 override 影响");
    }

    [UnitTest]
    internal static void UiBarLayout_FollowingMainBar_PlacementAndEdgeFallback()
    {
        var screen = new RectF { MinX = 0f, MinY = 0f, MaxX = 1280f, MaxY = 720f };
        static bool Overlaps(RectF a, float x, float y, float w, float h)
            => a.MinX < x + w && x < a.MaxX && a.MinY < y + h && y < a.MaxY;
        var autoTop = new UiBarPlacementSpec(true, UiBarAnchor.TopLeft, 0f, 0f, UiBarItem.None,
            true, 0, 8f);
        var right = new UiBarPlacementSpec(true, UiBarAnchor.TopLeft, 0f, 0f, UiBarItem.None,
            true, 4, 8f);

        // 横条在下方：auto 默认贴左，显式 right 贴右；均不重叠
        var hMain = new RectF { MinX = 400f, MinY = 650f, MaxX = 850f, MaxY = 706f };
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(autoTop, hMain, screen, 219f, 56f, 1f, out var hLeft));
        Check.Near(173f, hLeft.X, 0.01f);
        Check.Near(650f, hLeft.Y, 0.01f);
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(right, hMain, screen, 219f, 56f, 1f, out var hRight));
        Check.Near(858f, hRight.X, 0.01f);
        Check.Near(650f, hRight.Y, 0.01f);
        Check.True(!Overlaps(hMain, hLeft.X, hLeft.Y, 219f, 56f));
        Check.True(!Overlaps(hMain, hRight.X, hRight.Y, 219f, 56f));

        // 竖条：右半屏 auto 自动放左侧，左半屏放右侧；同样不重叠不出屏
        var vRight = new RectF { MinX = 1100f, MinY = 100f, MaxX = 1156f, MaxY = 500f };
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(autoTop, vRight, screen, 219f, 56f, 1f, out var vLeft));
        Check.Near(873f, vLeft.X, 0.01f);
        Check.Near(272f, vLeft.Y, 0.01f);
        Check.True(!Overlaps(vRight, vLeft.X, vLeft.Y, 219f, 56f));
        var vLeftParent = new RectF { MinX = 20f, MinY = 100f, MaxX = 76f, MaxY = 500f };
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(autoTop, vLeftParent, screen, 219f, 56f, 1f, out var vRightPos));
        Check.Near(84f, vRightPos.X, 0.01f);
        Check.Near(272f, vRightPos.Y, 0.01f);

        // 贴边翻面：横条靠左导致左侧放不下 → 自动翻到右侧且不出屏
        var nearEdge = new RectF { MinX = 10f, MinY = 650f, MaxX = 460f, MaxY = 706f };
        Check.True(UiBarLayout.TryPlaceFollowingMainBar(autoTop, nearEdge, screen, 219f, 56f, 1f, out var flipped));
        Check.Near(468f, flipped.X, 0.01f);
        Check.Near(650f, flipped.Y, 0.01f);
        Check.True(flipped.X >= screen.MinX && flipped.X + 219f <= screen.MaxX
                   && !Overlaps(nearEdge, flipped.X, flipped.Y, 219f, 56f),
            "翻面后仍应在屏内且不重叠");

        // 异常输入/主栏几乎占满屏 → 返回 false
        Check.True(!UiBarLayout.TryPlaceFollowingMainBar(autoTop, RectF.Empty, screen, 219f, 56f, 1f, out _));
        Check.True(!UiBarLayout.TryPlaceFollowingMainBar(autoTop, hMain,
            new RectF { MinX = 0f, MinY = 0f, MaxX = 0f, MaxY = 0f }, 219f, 56f, 1f, out _));
        Check.True(!UiBarLayout.TryPlaceFollowingMainBar(autoTop,
            new RectF { MinX = 0f, MinY = 0f, MaxX = 1280f, MaxY = 720f }, screen, 219f, 56f, 1f, out _));
    }
}
