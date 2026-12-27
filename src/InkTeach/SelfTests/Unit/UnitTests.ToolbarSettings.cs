// [职责] 原生「设置 → 工具栏」纯逻辑单测：三区分组、锁定项、横竖位置联动、几何高度/越界/重叠。
// [测试] --unittest ToolbarSettings / --profiletest
using System.Collections.Generic;
using InkEngine;
using InkUi;

namespace InkTeach;

internal static class UnitTestsToolbarSettings
{
    private static int[] FallbackOrder()
    {
        var keys = UiCatalog.LegacyCellKeysByIdentity;
        var order = new int[keys.Length];
        var used = new bool[keys.Length];
        int n = 0;
        order[n++] = 0;                       // 球固定最前
        used[0] = true;
        foreach (var key in UiCatalog.LegacyMainBarOrder)
        {
            int idx = System.Array.IndexOf(keys, key);
            if (idx <= 0 || used[idx]) continue;
            order[n++] = idx;
            used[idx] = true;
        }
        for (int i = 1; i < keys.Length; i++)
            if (!used[i]) order[n++] = i;
        return order;
    }

    private static List<string> MainItems() => new()
    {
        "bar.ball", "tool.cursor", "tool.pen", "tool.eraser", "panel.more",
    };

    private static List<string> SecondaryItems() => new()
    {
        "tool.highlighter", "tool.laser", "tool.text", "tool.select", "action.capture",
        "panel.shapes", "panel.library", "action.redo", "page.clear", "freeze.toggle",
    };

    private static bool AllDistinctAndCounted(ToolbarGroupPlan plan)
    {
        var seen = new HashSet<int>();
        int total = 0;
        foreach (var zone in new[] { ToolbarSettingsZone.Main, ToolbarSettingsZone.Secondary, ToolbarSettingsZone.Hidden })
            foreach (int cell in plan.Cells(zone))
            {
                if (cell <= 0 || cell >= ToolbarSettingsLayout.TotalChipSlotCount) return false;
                if (!seen.Add(cell)) return false;
                total++;
            }
        return total == UiCatalog.LegacyCellKeysByIdentity.Length - 1 + UiCatalog.DividerActionIds.Length;
    }

    [UnitTest]
    internal static void ToolbarSettings_ComputeGroups_SingleAndDualBar()
    {
        int[] fallback = FallbackOrder();
        var main = MainItems();
        var sec = new List<string> { "tool.highlighter", "tool.laser" };

        var off = ToolbarSettingsLayout.ComputeGroups(main, sec, false, fallback);
        Check.Equal(4, off.Main.Count);            // 球不出现在芯片区
        Check.Equal(0, off.Secondary.Count);
        Check.Equal(16, off.Hidden.Count);         // 16 个非球格 - 4 主栏 + 4 分割线
        Check.True(AllDistinctAndCounted(off), "单条分组应不重复不丢项");
        Check.True(off.TryZoneOf(3, out var penZone) && penZone == ToolbarSettingsZone.Main);
        Check.True(off.TryZoneOf(4, out var hlZone) && hlZone == ToolbarSettingsZone.Hidden,
            "二级栏关闭时荧光笔应落到未显示，而不是二级栏");

        var on = ToolbarSettingsLayout.ComputeGroups(main, sec, true, fallback);
        Check.Equal(4, on.Main.Count);
        Check.Equal(2, on.Secondary.Count);
        Check.Equal(14, on.Hidden.Count);          // 16 - 4 - 2 + 4 分割线
        Check.True(AllDistinctAndCounted(on), "双条分组应不重复不丢项");
        Check.True(on.TryZoneOf(4, out var hlOn) && hlOn == ToolbarSettingsZone.Secondary);
        Check.True(on.TryZoneOf(5, out var laserOn) && laserOn == ToolbarSettingsZone.Secondary);
        Check.True(on.TryZoneOf(2, out var boardOn) && boardOn == ToolbarSettingsZone.Hidden);

        // 分割线：主栏出现时留在 Main；未在主栏的落 Hidden；绝不进 Secondary
        var divMain = new List<string>(main) { "bar.divider.1", "bar.divider.2" };
        var divSec = new List<string> { "bar.divider.3", "bar.divider.4", "tool.laser" };
        var divGroups = ToolbarSettingsLayout.ComputeGroups(divMain, divSec, true, fallback);
        Check.True(divGroups.Main.Contains(ToolbarSettingsLayout.DividerCellStart)
                   && divGroups.Main.Contains(ToolbarSettingsLayout.DividerCellStart + 1),
            "主栏内的分割线应留在主栏");
        Check.True(divGroups.Hidden.Contains(ToolbarSettingsLayout.DividerCellStart + 2)
                   && divGroups.Hidden.Contains(ToolbarSettingsLayout.DividerCellStart + 3),
            "未进入主栏的分割线应落到未显示");
        foreach (int cell in divGroups.Secondary)
            Check.True(!ToolbarSettingsLayout.IsDividerCell(cell), "分割线绝不进入二级栏");
        Check.True(AllDistinctAndCounted(divGroups), "含分割线分组应不重复不丢项");

        // 同一动作同时出现在主栏/二级栏：以主栏优先，不重复；未知 id 忽略
        var dupMain = new List<string> { "tool.pen", "tool.pen", "tool.cursor", "panel.more" };
        var dupSec = new List<string> { "tool.pen", "tool.laser", "future.unknown" };
        var dup = ToolbarSettingsLayout.ComputeGroups(dupMain, dupSec, true, fallback);
        Check.Equal(3, dup.Main.Count);
        Check.Equal(1, dup.Secondary.Count);
        Check.Equal(5, dup.Secondary[0]);
        Check.True(AllDistinctAndCounted(dup), "重复/未知 id 不应造成重复或丢项");
    }

    [UnitTest]
    internal static void ToolbarSettings_Dividers_LayoutCollapseAndWidth()
    {
        var metrics = new UiBarMetrics();
        // 两工具之间放显式分割线：增量 = GroupDivider - GapInGroup = 13（4 + 9 + 4 = 17）
        var noDiv = new List<string> { "bar.ball", "tool.pen", "tool.eraser" };
        var withDiv = new List<string> { "bar.ball", "tool.pen", "bar.divider.1", "tool.eraser" };
        float wNo = UiLayoutSolver.MeasureMainBarWithStep(noDiv, metrics, metrics.ItemWidth, explicitDividers: true);
        float wWith = UiLayoutSolver.MeasureMainBarWithStep(withDiv, metrics, metrics.ItemWidth, explicitDividers: true);
        Check.Near(metrics.GroupDivider - metrics.GapInGroup, wWith - wNo, 0.01f);
        Check.Near(17f, 4f + UiLayoutSolver.DividerSlotSpan(metrics) + 4f, 0.01f);

        // 与旧自动分组线等宽：显式 4+9+4 对旧版组间 17 缝完全一致
        float legacyCrossGroup = UiLayoutSolver.MeasureMainBarWithStep(
            new List<string> { "tool.cursor", "tool.pen" }, metrics, metrics.ItemWidth);
        float explicitDivider = UiLayoutSolver.MeasureMainBarWithStep(
            new List<string> { "tool.cursor", "bar.divider.1", "tool.pen" }, metrics, metrics.ItemWidth,
            explicitDividers: true);
        Check.Near(legacyCrossGroup, explicitDivider, 0.01f);

        // 首部（紧跟球）、末尾、连续重复的冗余分割线自动折叠，不增加宽度
        var baseBar = new List<string> { "bar.ball", "tool.pen" };
        float baseW = UiLayoutSolver.MeasureMainBarWithStep(baseBar, metrics, metrics.ItemWidth, explicitDividers: true);
        float leading = UiLayoutSolver.MeasureMainBarWithStep(
            new List<string> { "bar.ball", "bar.divider.1", "tool.pen" }, metrics, metrics.ItemWidth, true);
        float trailing = UiLayoutSolver.MeasureMainBarWithStep(
            new List<string> { "bar.ball", "tool.pen", "bar.divider.1" }, metrics, metrics.ItemWidth, true);
        float dupSeparators = UiLayoutSolver.MeasureMainBarWithStep(
            new List<string> { "bar.ball", "tool.pen", "bar.divider.1", "bar.divider.2", "tool.eraser" },
            metrics, metrics.ItemWidth, true);
        float singleSeparator = UiLayoutSolver.MeasureMainBarWithStep(
            new List<string> { "bar.ball", "tool.pen", "bar.divider.1", "tool.eraser" },
            metrics, metrics.ItemWidth, true);
        Check.Near(baseW, leading, 0.01f);
        Check.Near(baseW, trailing, 0.01f);
        Check.Near(singleSeparator, dupSeparators, 0.01f);
        Check.Equal(2, UiLayoutSolver.NormalizeExplicitDividerItems(
            new List<string> { "bar.ball", "bar.divider.1", "tool.pen", "bar.divider.2", "bar.divider.3" }).Count);

        // 显式模式下移除全部 4 条分割线：非球工具之间均用 GapInGroup=4，无自动分组宽缝
        float explicitNoDiv = UiLayoutSolver.MeasureMainBarWithStep(
            new List<string> { "tool.cursor", "tool.pen", "tool.eraser" }, metrics, metrics.ItemWidth, true);
        Check.Near(metrics.BarPad * 2f + 3f * metrics.ItemWidth + 2f * metrics.GapInGroup, explicitNoDiv, 0.01f);
    }

    [UnitTest]
    internal static void ToolbarSettings_LockedCells_CursorAndMoreStayProtected()
    {
        int cursor = System.Array.IndexOf(UiCatalog.LegacyCellKeysByIdentity, "cursor");
        int more = System.Array.IndexOf(UiCatalog.LegacyCellKeysByIdentity, "more");
        Check.True(cursor > 0 && more > 0, "应能定位 cursor/more 身份格");
        Check.True(ToolbarSettingsLayout.IsLockedCell(cursor) && ToolbarSettingsLayout.IsLockedCell(more),
            "箭头和更多必须是锁定保底项");
        Check.True(!ToolbarSettingsLayout.IsLockedCell(3) && !ToolbarSettingsLayout.IsLockedCell(6),
            "画笔/橡皮应可移动");
        Check.True(!ToolbarSettingsLayout.IsLockedCell(-1)
                   && !ToolbarSettingsLayout.IsLockedCell(UiCatalog.LegacyCellKeysByIdentity.Length),
            "越界索引不应视为锁定项");
        Check.Equal("tool.pen", ToolbarSettingsLayout.ActionIdForCell(3));
        Check.True(ToolbarSettingsLayout.TryCellFromAction("page.clear", out int trash) && trash == 15);
        Check.True(!ToolbarSettingsLayout.TryCellFromAction("bar.expand", out _), "展开不是独立芯片格");
    }

    [UnitTest]
    internal static void ToolbarSettings_OrientationPlacementLinkage()
    {
        // 默认位置：横条 底部/顶部；竖条 左侧/右侧
        Check.Equal("bottomCenter", ToolbarSettingsLayout.PositionAnchor(false, 0));
        Check.Equal("topCenter", ToolbarSettingsLayout.PositionAnchor(false, 1));
        Check.Equal("midLeft", ToolbarSettingsLayout.PositionAnchor(true, 0));
        Check.Equal("midRight", ToolbarSettingsLayout.PositionAnchor(true, 1));
        Check.Equal(0, ToolbarSettingsLayout.PositionOption(false, "bottomCenter"));
        Check.Equal(1, ToolbarSettingsLayout.PositionOption(false, "topCenter"));
        Check.Equal(0, ToolbarSettingsLayout.PositionOption(true, "midLeft"));
        Check.Equal(1, ToolbarSettingsLayout.PositionOption(true, "midRight"));

        // 切换横/竖条时 NormalizePlacement 自动归一化并保留其它 placement 字段
        var bottom = new UiPlacement
        {
            Anchor = "bottomCenter", OffsetX = 4f, OffsetY = 8f,
            WorkArea = true, AttachTo = "mainBar", Side = "top", Follow = false, Gap = 9f,
        };
        var vert = ToolbarSettingsLayout.NormalizePlacement(bottom, vertical: true);
        Check.Equal("midRight", vert.Anchor);
        Check.Near(16f, vert.OffsetX, 0.001f);
        Check.Near(0f, vert.OffsetY, 0.001f);
        Check.True(vert.WorkArea && vert.AttachTo == "mainBar" && vert.Side == "top" && !vert.Follow,
            "联动改锚点时应保留其它 placement 字段");
        Check.Equal("midRight", ToolbarSettingsLayout.NormalizePlacement(new UiPlacement { Anchor = "topLeft" }, true).Anchor);
        Check.Equal("midRight", ToolbarSettingsLayout.NormalizePlacement(new UiPlacement { Anchor = "bottomRight" }, true).Anchor);
        var keepLeft = ToolbarSettingsLayout.NormalizePlacement(
            new UiPlacement { Anchor = "midLeft", OffsetX = 16f, OffsetY = 0f }, true);
        Check.Equal("midLeft", keepLeft.Anchor);
        Check.Near(16f, keepLeft.OffsetX, 0.001f);

        var horiz = ToolbarSettingsLayout.NormalizePlacement(new UiPlacement { Anchor = "midLeft", OffsetX = 16f }, false);
        Check.Equal("bottomCenter", horiz.Anchor);
        Check.Near(0f, horiz.OffsetX, 0.001f);
        Check.Near(0f, horiz.OffsetY, 0.001f);
        Check.Equal("bottomCenter", ToolbarSettingsLayout.NormalizePlacement(new UiPlacement { Anchor = "midRight" }, false).Anchor);
        var keepTop = ToolbarSettingsLayout.NormalizePlacement(new UiPlacement { Anchor = "topCenter", OffsetY = 2f }, false);
        Check.Equal("topCenter", keepTop.Anchor);
        Check.Near(2f, keepTop.OffsetY, 0.001f);

        var posLeft = ToolbarSettingsLayout.ForPosition(new UiPlacement { Anchor = "midRight", OffsetX = 16f }, true, 0);
        Check.Equal("midLeft", posLeft.Anchor);
        Check.Near(16f, posLeft.OffsetX, 0.001f);
        var posTop = ToolbarSettingsLayout.ForPosition(new UiPlacement { Anchor = "bottomCenter", OffsetY = 4f }, false, 1);
        Check.Equal("topCenter", posTop.Anchor);
        Check.Near(0f, posTop.OffsetY, 0.001f);
    }

    [UnitTest]
    internal static void ToolbarSettings_ComputeGeometry_HeightAndNoOverlap()
    {
        int[] fallback = FallbackOrder();
        var singleGroups = ToolbarSettingsLayout.ComputeGroups(MainItems(), new List<string>(), false, fallback);
        var single = ToolbarSettingsLayout.Compute(0f, 480f, 0f, singleGroups,
            vertical: false, anchor: "bottomCenter", showLabels: false, secondaryEnabled: false);
        Check.True(!single.Cards[0].IsEmpty && single.Cards[1].IsEmpty && !single.Cards[2].IsEmpty,
            "单条应有主栏+未显示两张卡");
        Check.Equal(5, ToolbarSettingsLayout.ChipColumns(480f));
        Check.Equal(4, ToolbarSettingsLayout.ChipColumns(336f));
        Check.True(!single.ControlCard.IsEmpty, "控制项应装进统一圆角控制卡");
        Check.Near(ToolbarSettingsLayout.ControlCardHeight, single.ControlCard.Height, 0.01f);
        for (int r = 0; r < 4; r++)
        {
            Check.True(!single.ControlRows[r].IsEmpty, $"控制行 {r} 不应为空");
            Check.Near(ToolbarSettingsLayout.ControlRowH, single.ControlRows[r].Height, 0.01f);
            Check.True(single.ControlRows[r].MinX >= single.ControlCard.MinX
                       && single.ControlRows[r].MaxX <= single.ControlCard.MaxX
                       && single.ControlRows[r].MinY >= single.ControlCard.MinY
                       && single.ControlRows[r].MaxY <= single.ControlCard.MaxY,
                $"控制行 {r} 应落在控制卡内");
        }
        Check.Near(ToolbarSettingsLayout.EstimatedSectionHeight(singleGroups, 480f, false),
            single.ContentHeight, 0.01f);

        var dualGroups = ToolbarSettingsLayout.ComputeGroups(MainItems(), SecondaryItems(), true, fallback);
        var dual = ToolbarSettingsLayout.Compute(0f, 480f, 0f, dualGroups,
            vertical: false, anchor: "bottomCenter", showLabels: true, secondaryEnabled: true);
        Check.True(!dual.Cards[0].IsEmpty && !dual.Cards[1].IsEmpty && !dual.Cards[2].IsEmpty,
            "双条应展示主栏/二级栏/未显示三张卡");
        Check.Near(ToolbarSettingsLayout.EstimatedSectionHeight(dualGroups, 480f, true),
            dual.ContentHeight, 0.01f);
        Check.True(dual.ContentHeight > single.ContentHeight,
            $"开启二级栏高度应增长：single={single.ContentHeight} dual={dual.ContentHeight}");

        foreach (var geometry in new[] { single, dual })
        {
            float right = geometry.ControlCard.MaxX;
            float bottom = geometry.ContentHeight;
            var leaf = new List<UiRect>();
            for (int i = 0; i < geometry.LayoutPresets.Length; i++) leaf.Add(geometry.LayoutPresets[i]);
            for (int i = 0; i < 3; i++) leaf.Add(geometry.Profiles[i]);
            for (int i = 0; i < 4; i++) leaf.Add(geometry.ControlSegButtons[i]);
            for (int i = 0; i < 2; i++) leaf.Add(geometry.ControlSwitches[i]);
            leaf.Add(geometry.Hint);
            for (int i = 0; i < geometry.HasChip.Length; i++)
                if (geometry.HasChip[i]) leaf.Add(geometry.Chips[i]);
            foreach (var r in leaf)
            {
                Check.True(!r.IsEmpty, "控件/芯片矩形不应为空");
                Check.True(r.MinX >= -0.01f && r.MaxX <= right + 0.01f
                           && r.MinY >= -0.01f && r.MaxY <= bottom + 0.01f,
                    $"控件/芯片越界：{r} / 宽 {right} 高 {bottom}");
            }
            for (int a = 0; a < leaf.Count; a++)
                for (int b = a + 1; b < leaf.Count; b++)
                {
                    var p = leaf[a];
                    var q = leaf[b];
                    bool overlap = p.MinX < q.MaxX - 0.01f && p.MaxX > q.MinX + 0.01f
                                   && p.MinY < q.MaxY - 0.01f && p.MaxY > q.MinY + 0.01f;
                    Check.True(!overlap, $"控件/芯片重叠：{p} 与 {q}");
                }
        }
    }

    [UnitTest]
    internal static void ToolbarSettings_QuickRadialMasterRow_AboveDotRow()
    {
        // 「呼出盘」总开关（2026-12-20）：呼出盘卡最上面一行，在小白点一行上面；
        // 总开关 / 小白点 / 显示文字 / 说明 从上到下不重叠、都落在卡内。
        var g = QuickRadialSettingsLayout.Compute(0f, 480f, 0f, dotOn: true, null, selectedSlot: 0,
            radialLabelsOn: true, radialPaletteOn: false);
        Check.True(!g.MasterRow.IsEmpty && !g.MasterSwitch.IsEmpty, "总开关行和开关矩形应存在");
        Check.True(!g.RadialPaletteOn, "radialPaletteOn=false 应原样带进几何（绘制 / 命中靠它变灰）");
        Check.True(QuickRadialSettingsLayout.Compute(0f, 480f, 0f, dotOn: true, null, selectedSlot: 0).RadialPaletteOn,
            "不传 = 默认开");
        Check.True(g.MasterRow.MaxY <= g.DotRow.MinY + 0.01f
                   && g.DotRow.MaxY <= g.LabelsRow.MinY + 0.01f
                   && g.LabelsRow.MaxY <= g.DotHint.MinY + 0.01f,
            "总开关 / 小白点 / 显示文字 / 说明 从上到下不重叠");
        Check.True(g.MasterRow.MinY >= g.DotCard.MinY - 0.01f && g.DotHint.MaxY <= g.DotCard.MaxY - 0.01f,
            "四块都落在呼出盘卡内");
        Check.Near(QuickRadialSettingsLayout.DotRowH, g.MasterRow.Height, 0.01f);
        Check.Near(g.MasterRow.MaxX - QuickRadialSettingsLayout.SwitchW, g.MasterSwitch.MinX, 0.01f);
    }

    [UnitTest]
    internal static void ToolbarSettings_QuickRadialAndCoursewareGeometry()
    {
        var q = QuickRadialSettingsLayout.Compute(0f, 480f, 0f, dotOn: true, null, selectedSlot: 0);
        Check.True(!q.DotCard.IsEmpty && !q.DotRow.IsEmpty && !q.DotSwitch.IsEmpty && !q.DotHint.IsEmpty,
            "小白点卡应包含行、开关和说明区");
        Check.True(q.AssistiveDotOn && q.IsDefault && q.SelectedSlot == 0 && q.SectorIds.Length == 8);
        Check.Near(QuickRadialSettingsLayout.DotRowH, q.DotRow.Height, 0.01f);
        Check.Near(QuickRadialSettingsLayout.DotHintH, q.DotHint.Height, 0.01f);
        Check.True(q.DotHint.MinY >= q.DotRow.MaxY - 0.01f && q.DotHint.MaxY <= q.DotCard.MaxY - 0.01f,
            "说明区应紧跟开关行并落在卡内");
        Check.True(q.DotSwitch.MinX >= q.DotRow.MinX && q.DotSwitch.MaxX <= q.DotRow.MaxX,
            "小白点开关应贴右");

        var ql = QuickRadialSettingsLayout.Compute(0f, 480f, 0f, dotOn: true, null,
            selectedSlot: 0, radialLabelsOn: true);
        Check.True(ql.RadialLabelsOn && !ql.LabelsRow.IsEmpty && !ql.LabelsSwitch.IsEmpty,
            "呼出盘显示文字开关行应存在且状态为开");
        Check.True(!q.RadialLabelsOn && !q.LabelsRow.IsEmpty && !q.LabelsSwitch.IsEmpty,
            "默认布局也应包含呼出盘显示文字行（默认关）");
        Check.True(ql.LabelsRow.MinX >= ql.DotCard.MinX - 0.01f
                   && ql.LabelsRow.MaxX <= ql.DotCard.MaxX + 0.01f
                   && ql.LabelsRow.MinY >= ql.DotCard.MinY - 0.01f
                   && ql.LabelsRow.MaxY <= ql.DotCard.MaxY + 0.01f,
            "显示文字行应落在小白点卡内");
        Check.True(ql.LabelsSwitch.MinX >= ql.LabelsRow.MinX && ql.LabelsSwitch.MaxX <= ql.LabelsRow.MaxX,
            "显示文字开关应贴右");
        Check.True(ql.LabelsRow.MinY >= ql.DotRow.MaxY - 0.01f
                   && ql.DotHint.MinY >= ql.LabelsRow.MaxY - 0.01f,
            "两行开关与说明区应顺序排列且不重叠");
        Check.True(ql.DotHint.MaxY <= ql.DotCard.MaxY - 0.01f, "说明区应落在卡内");

        Check.True(!q.SectorsCard.IsEmpty && q.SectorButtons.Length == 8 && !q.ResetLink.IsEmpty);
        for (int i = 0; i < 8; i++)
        {
            Check.True(!q.SectorButtons[i].IsEmpty, $"扇区槽位 {i} 不应为空");
            Check.Near(QuickRadialSettingsLayout.SectorsChipH, q.SectorButtons[i].Height, 0.01f);
        }
        Check.True(q.SectorButtons[0].MinY < q.SectorButtons[4].MinY, "8 扇区应排成 4×2");
        Check.Near(q.SectorButtons[0].MinY, q.SectorButtons[3].MinY, 0.01f);

        Check.Equal(RadialCatalog.Candidates.Length, q.PoolButtons.Length);
        Check.Equal(5, QuickRadialSettingsLayout.PoolColumns(480f));
        Check.Equal(4, QuickRadialSettingsLayout.PoolColumns(336f));
        for (int i = 0; i < q.PoolButtons.Length; i++)
        {
            Check.True(!q.PoolButtons[i].IsEmpty, $"功能池芯片 {i} 不应为空");
            Check.Near(QuickRadialSettingsLayout.PoolChipH, q.PoolButtons[i].Height, 0.01f);
        }
        Check.Near(q.PoolButtons[0].MinY, q.PoolButtons[4].MinY, 0.01f);
        Check.True(q.PoolButtons[5].MinY > q.PoolButtons[0].MinY, "480 宽功能池应排 5 列");

        var custom = RadialCatalog.CloneDefault();
        custom[2] = "tool.laser";
        string raw = RadialCatalog.SerializeSectors(custom);
        var narrow = QuickRadialSettingsLayout.Compute(0f, 336f, 0f, dotOn: false, raw, selectedSlot: 2);
        Check.True(!narrow.IsDefault && !narrow.AssistiveDotOn && narrow.SelectedSlot == 2
                   && narrow.SectorIds[2] == "tool.laser");
        Check.Near(narrow.PoolButtons[0].MinY, narrow.PoolButtons[3].MinY, 0.01f);
        Check.True(narrow.PoolButtons[4].MinY > narrow.PoolButtons[0].MinY, "窄宽功能池应排 4 列");

        Check.Equal(9, CoursewarePageBarLayout.Labels.Length);
        Check.Equal(9, CoursewarePageBarLayout.Positions.Length);
        Check.Equal(3, CoursewarePageBarLayout.Columns(480f));
        Check.Equal(3, CoursewarePageBarLayout.Columns(336f));
        Check.Equal(PageZoomBarPosition.BottomCenter, CoursewarePageBarLayout.PositionAt(1));
        Check.Equal(PageZoomBarPosition.BottomCorners, CoursewarePageBarLayout.PositionAt(6));
        Check.Equal(PageZoomBarPosition.Symmetric, CoursewarePageBarLayout.PositionAt(4));
        Check.Equal(PageZoomBarPosition.FollowMainBar, CoursewarePageBarLayout.PositionAt(7));
        Check.Equal(PageZoomBarPosition.FollowAbove, CoursewarePageBarLayout.PositionAt(8));
        Check.Equal(1, CoursewarePageBarLayout.IndexOf(PageZoomBarPosition.BottomCenter));
        Check.Equal(3, CoursewarePageBarLayout.IndexOf(PageZoomBarPosition.MidLeft));
        Check.Equal(6, CoursewarePageBarLayout.IndexOf(PageZoomBarPosition.BottomCorners));
        Check.Equal(4, CoursewarePageBarLayout.IndexOf(PageZoomBarPosition.Symmetric));
        Check.Equal(7, CoursewarePageBarLayout.IndexOf(PageZoomBarPosition.FollowMainBar));
        Check.Equal(8, CoursewarePageBarLayout.IndexOf(PageZoomBarPosition.FollowAbove));
        Check.Equal(0, CoursewarePageBarLayout.IndexOf((PageZoomBarPosition)999));
        var c1 = CoursewarePageBarLayout.Compute(0f, 480f, 0f, pageBarPosIndex: 2);
        Check.True(!c1.Card.IsEmpty && c1.PosIndex == 2 && c1.Buttons.Length == 9 && c1.PageBarEnabled);
        Check.Near(CoursewarePageBarLayout.ButtonH, c1.Buttons[0].Height, 0.01f);
        Check.Near(c1.Card.Height + CoursewarePageBarLayout.RowsGap, c1.ContentHeight, 0.01f);
        Check.True(!c1.ToggleRow.IsEmpty && !c1.ToggleSwitch.IsEmpty && !c1.Title.IsEmpty && !c1.SubTitle.IsEmpty,
            "翻页条卡应含总开关行/开关与九宫格");
        Check.Near(CoursewarePageBarLayout.ToggleRowH, c1.ToggleRow.Height, 0.01f);
        Check.Near(CoursewarePageBarLayout.SwitchW, c1.ToggleSwitch.Width, 0.01f);
        Check.Near(CoursewarePageBarLayout.SwitchH, c1.ToggleSwitch.Height, 0.01f);
        Check.True(c1.ToggleRow.MaxY <= c1.Buttons[0].MinY - CoursewarePageBarLayout.ToggleGap + 0.01f,
            "九宫格应位于总开关行下方且留间距");
        var cOff = CoursewarePageBarLayout.Compute(0f, 480f, 0f, pageBarPosIndex: 1, pageBarEnabled: false);
        Check.True(!cOff.PageBarEnabled && cOff.PosIndex == 1 && cOff.Buttons.Length == 9);
        foreach (float width in new[] { 480f, 336f })
        {
            var c = CoursewarePageBarLayout.Compute(0f, width, 0f, pageBarPosIndex: 3);
            Check.True(c.PosIndex == 3 && c.Buttons.Length == 9);
            for (int r = 0; r < 3; r++)
                for (int col = 1; col < 3; col++)
                    Check.Near(c.Buttons[r * 3].MinY, c.Buttons[r * 3 + col].MinY, 0.01f);
            for (int r = 1; r < 3; r++)
                Check.True(c.Buttons[r * 3].MinY > c.Buttons[(r - 1) * 3].MinY, "9 档位置按钮应恒排 3×3 三排");
            Check.Near(c.Buttons[0].MinY, c.Buttons[2].MinY, 0.01f);
            Check.True(c.Buttons[1].MinX > c.Buttons[0].MinX && c.Buttons[2].MinX > c.Buttons[1].MinX,
                "底中档应位于左下与右下之间");
            for (int i = 0; i < c.Buttons.Length; i++)
            {
                var b = c.Buttons[i];
                Check.True(!b.IsEmpty && b.MinX >= c.Card.MinX - 0.01f && b.MaxX <= c.Card.MaxX + 0.01f
                           && b.MinY >= c.Card.MinY - 0.01f && b.MaxY <= c.Card.MaxY + 0.01f,
                    $"位置按钮应落在卡内：{b}");
                for (int j = i + 1; j < c.Buttons.Length; j++)
                {
                    var o = c.Buttons[j];
                    bool overlap = b.MinX < o.MaxX - 0.01f && b.MaxX > o.MinX + 0.01f
                                   && b.MinY < o.MaxY - 0.01f && b.MaxY > o.MinY + 0.01f;
                    Check.True(!overlap, $"位置按钮 {i} 与 {j} 不应重叠");
                }
            }
        }
    }

    [UnitTest]
    internal static void ToolbarSettings_LayoutPresets_MatchAndGeometry()
    {
        Check.Equal(5, ToolbarSettingsLayout.LayoutPresets.Length);
        Check.Equal("希沃经典", ToolbarSettingsLayout.LayoutPresets[0].Name);
        Check.Equal("大屏双侧", ToolbarSettingsLayout.LayoutPresets[1].Name);
        Check.Equal("侧栏授课", ToolbarSettingsLayout.LayoutPresets[2].Name);
        Check.Equal("极简演讲", ToolbarSettingsLayout.LayoutPresets[3].Name);
        Check.Equal("一体跟随", ToolbarSettingsLayout.LayoutPresets[4].Name);

        for (int i = 0; i < ToolbarSettingsLayout.LayoutPresets.Length; i++)
        {
            var s = ToolbarSettingsLayout.LayoutPresets[i];
            Check.Equal(i, ToolbarSettingsLayout.MatchLayoutPreset(
                s.Vertical, s.Anchor, s.ShowLabels, s.SecondaryEnabled,
                s.PageBarEnabled, s.PageBarPos, s.AssistiveDot), s.Name);
        }
        // 极简演讲隐藏翻页条时忽略位置差异
        Check.Equal(3, ToolbarSettingsLayout.MatchLayoutPreset(
            false, "bottomCenter", false, false, false, PageZoomBarPosition.FollowAbove, true));
        // 其余 4 套严格比对位置；任意微调失配返回 -1
        Check.Equal(-1, ToolbarSettingsLayout.MatchLayoutPreset(
            false, "bottomCenter", true, false, true, PageZoomBarPosition.BottomCenter, false));
        Check.Equal(-1, ToolbarSettingsLayout.MatchLayoutPreset(
            false, "bottomCenter", true, false, true, PageZoomBarPosition.BottomCorners, true));
        Check.Equal(-1, ToolbarSettingsLayout.MatchLayoutPreset(
            true, "midRight", true, false, true, PageZoomBarPosition.BottomCenter, false));
        Check.Equal(-1, ToolbarSettingsLayout.MatchLayoutPreset(
            false, "bottomCenter", true, true, true, PageZoomBarPosition.BottomCorners, false));

        int[] fallback = FallbackOrder();
        var groups = ToolbarSettingsLayout.ComputeGroups(MainItems(), new List<string>(), false, fallback);
        var g = ToolbarSettingsLayout.Compute(0f, 480f, 0f, groups,
            false, "bottomCenter", true, false, true, PageZoomBarPosition.BottomCorners, false);
        Check.Equal(0, g.ActiveLayoutPreset);
        Check.True(!g.LayoutPresetCard.IsEmpty && !g.LayoutPresetTitle.IsEmpty && !g.LayoutPresetSubTitle.IsEmpty,
            "一键布局方案卡应完整");
        Check.Near(ToolbarSettingsLayout.LayoutPresetCardH, g.LayoutPresetCard.Height, 0.01f);
        Check.Equal(5, g.LayoutPresets.Length);
        for (int i = 0; i < 5; i++)
        {
            var b = g.LayoutPresets[i];
            Check.True(!b.IsEmpty && b.MinX >= g.LayoutPresetCard.MinX - 0.01f
                       && b.MaxX <= g.LayoutPresetCard.MaxX + 0.01f
                       && b.MinY >= g.LayoutPresetCard.MinY - 0.01f
                       && b.MaxY <= g.LayoutPresetCard.MaxY + 0.01f,
                $"预设按钮 {i} 应落在卡内");
            Check.Near(ToolbarSettingsLayout.LayoutPresetButtonH, b.Height, 0.01f);
            Check.True(b.MinX >= g.LayoutPresetCard.MinX && b.MaxY < g.Profiles[0].MinY,
                "预设按钮应在 3 档 Profile 上方");
            for (int j = i + 1; j < 5; j++)
                Check.True(b.MaxX <= g.LayoutPresets[j].MinX + 0.01f, "5 套预设按钮应等宽并排且不重叠");
        }
        Check.Near(ToolbarSettingsLayout.EstimatedSectionHeight(groups, 480f, false),
            g.ContentHeight, 0.01f);
        var gMismatch = ToolbarSettingsLayout.Compute(0f, 480f, 0f, groups,
            false, "bottomCenter", true, false, true, PageZoomBarPosition.BottomCenter, false);
        Check.Equal(-1, gMismatch.ActiveLayoutPreset);
    }

    [UnitTest]
    internal static void ToolbarSettings_DragDrop_MoveListOrderAndZoneCards()
    {
        // 三区拖动落点编码：芯片身份 >0；卡片末尾 -2/-3/-4；-1 无效全部返回 false。
        Check.Equal(-2, ToolbarSettingsLayout.DropZoneCode(ToolbarSettingsZone.Main));
        Check.Equal(-3, ToolbarSettingsLayout.DropZoneCode(ToolbarSettingsZone.Secondary));
        Check.Equal(-4, ToolbarSettingsLayout.DropZoneCode(ToolbarSettingsZone.Hidden));
        foreach (var z in new[] { ToolbarSettingsZone.Main, ToolbarSettingsZone.Secondary, ToolbarSettingsZone.Hidden })
            Check.True(ToolbarSettingsLayout.TryDropZone(ToolbarSettingsLayout.DropZoneCode(z), out var back) && back == z,
                "落点编码应可逆");
        Check.True(!ToolbarSettingsLayout.TryDropZone(-1, out _) && !ToolbarSettingsLayout.TryDropZone(-5, out _),
            "无效落点不能识别成区域卡片");

        // 同区 / 跨区列表移动：落到目标前；空目标落到末尾；源项只留一份。
        var list = new List<string> { "tool.pen", "tool.highlighter", "tool.laser", "tool.eraser" };
        ToolbarSettingsLayout.MoveListItem(list, "tool.laser", "tool.pen");
        Check.Equal("tool.laser|tool.pen|tool.highlighter|tool.eraser", string.Join("|", list),
            "落到目标芯片前");
        ToolbarSettingsLayout.MoveListItem(list, "tool.pen", null);
        Check.Equal("tool.laser|tool.highlighter|tool.eraser|tool.pen", string.Join("|", list),
            "空目标（卡片末尾）追加");
        ToolbarSettingsLayout.MoveListItem(list, "tool.highlighter", "tool.laser");
        Check.Equal("tool.highlighter|tool.laser|tool.eraser|tool.pen", string.Join("|", list),
            "同区排序保持其余项次序");
        Check.Equal(4, list.Count, "移动不得复制或丢失条目");

        // 未显示区顺序（回退顺序数组）：移到目标前 / 卡片末尾在「更多」之前 / 锁定更多不动。
        int more = 14;
        int[] order = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 15, 16, more };
        Check.True(ToolbarSettingsLayout.MoveIntInOrder(order, 5, 3, more));
        Check.True(System.Array.IndexOf(order, 5) == System.Array.IndexOf(order, 3) - 1,
            "未显示芯片应插到目标芯片之前");
        Check.Equal(more, order[^1], "「更多」仍固定最后");
        Check.Equal(0, order[0], "球仍固定最前");
        Check.True(ToolbarSettingsLayout.MoveIntInOrder(order, 12, 0, more));
        Check.True(System.Array.IndexOf(order, 12) == System.Array.IndexOf(order, more) - 1,
            "落卡片末尾应到「更多」之前（未显示区末尾）");
        int morePos = System.Array.IndexOf(order, more);
        Check.True(!ToolbarSettingsLayout.MoveIntInOrder(order, more, 0, more));
        Check.Equal(morePos, System.Array.IndexOf(order, more), "锁定「更多」不可被移动");
        Check.True(System.Array.IndexOf(order, 0) < System.Array.IndexOf(order, 1),
            "锁定箭头保持在球之后区域");
    }
}
