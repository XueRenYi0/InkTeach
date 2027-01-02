// [职责] L2 布局 E2E 校验：横/竖条尺寸、主栏文字、副栏纯图标紧凑、拖动后切档回锚点、mode override 还原、统一退出尾按钮。
// [测试] --profiletest
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using InkEngine;
using InkUi;
using Vortice.Mathematics;

namespace InkTeach;

internal static class ProfileLayoutChecks
{
    /// <summary>S1 收尾：竖条/主栏文字/副栏纯图标/拖动后切档回锚点/mode override 还原。</summary>
    internal static void Run(string root, Action<bool, string, string> ok)
    {
        string dir = Path.Combine(root, "runtime-layout");
        Directory.CreateDirectory(dir);
        string settingsPath = Path.Combine(dir, "settings.json");
        File.WriteAllText(settingsPath, "{\"ui\":{}}");
        var store = new UiProfileStore(Path.Combine(dir, "profiles"));

        var labelsProfile = Make("layout-labels", vertical: false, labels: true, secondary: true, secondaryLabels: false);
        var iconsProfile = Make("layout-icons", vertical: false, labels: false, secondary: false, secondaryLabels: false);
        var vertProfile = Make("layout-vert", vertical: true, labels: true, secondary: false, secondaryLabels: false);
        var modeProfile = Make("layout-mode", vertical: false, labels: true, secondary: false, secondaryLabels: false);
        modeProfile.Overrides["ppt"] = new Dictionary<string, UiSurfaceOverride>(StringComparer.Ordinal)
        {
            ["mainBar"] = new UiSurfaceOverride { Template = "bar.vertical", ShowLabels = false },
        };
        var err = "";
        ok(store.TrySave(labelsProfile, out err) && store.TrySave(iconsProfile, out err)
           && store.TrySave(vertProfile, out err) && store.TrySave(modeProfile, out err),
            "layout.save-profiles", err);

        RunHorizontalAndVertical(settingsPath, ok);
        RunModeOverride(settingsPath, ok);
        RunTailExitChecks(settingsPath, ok);
        RunNativeSettingsClicks(root, ok);
    }

    /// <summary>统一退出尾按钮：白板 / PPT / 文档打开时显示且非空；桌面无模式时不显示。</summary>
    private static void RunTailExitChecks(string settingsPath, Action<bool, string, string> ok)
    {
        var host = new ProfileTest.ProfileTestHost(settingsPath, "layout-labels");
        var ui = new FullUi();
        ui.Attach(host);
        ok(ui.TailShownForTest == false && ui.TailRectForTest.IsEmpty,
            "tail.hidden-on-desktop", $"{ui.TailShownForTest}/{ui.TailRectForTest}");

        host.State = host.State with { Board = true };
        ui.OnStateChanged(host.State);
        var boardTail = ui.TailRectForTest;
        ok(ui.TailShownForTest && !boardTail.IsEmpty, "tail.shown-board",
            $"{ui.TailShownForTest}/{boardTail}");

        host.State = host.State with { Board = false, PptMode = true };
        ui.OnStateChanged(host.State);
        var pptTail = ui.TailRectForTest;
        ok(ui.TailShownForTest && !pptTail.IsEmpty, "tail.shown-ppt",
            $"{ui.TailShownForTest}/{pptTail}");

        host.State = host.State with { PptMode = false, DocOpen = true };
        ui.OnStateChanged(host.State);
        var docTail = ui.TailRectForTest;
        ok(ui.TailShownForTest && !docTail.IsEmpty, "tail.shown-doc",
            $"{ui.TailShownForTest}/{docTail}");

        host.State = host.State with { DocOpen = false };
        ui.OnStateChanged(host.State);
        ok(!ui.TailShownForTest && ui.TailRectForTest.IsEmpty,
            "tail.hidden-after-close", $"{ui.TailShownForTest}/{ui.TailRectForTest}");
    }

    private static UiProfile Make(string id, bool vertical, bool labels, bool secondary, bool secondaryLabels)
    {
        var p = UiProfileTemplates.CreateDefault(id, id);
        p.Surfaces["mainBar"].Template = vertical ? "bar.vertical" : "bar.horizontal";
        p.Surfaces["mainBar"].ShowLabels = labels;
        p.Surfaces["mainBar"].Items = new List<string>
        {
            UiActionIds.BarBall, UiActionIds.ToolCursor, UiActionIds.ToolPen,
            UiActionIds.ToolEraser, UiActionIds.PanelMore,
        };
        p.Surfaces["mainBar"].Placement = new UiPlacement
        {
            Anchor = "bottomCenter", OffsetX = 0f, OffsetY = 0f, WorkArea = true,
        };
        p.Surfaces["secondaryBar"].Enabled = secondary;
        p.Surfaces["secondaryBar"].ShowLabels = secondaryLabels;
        p.Surfaces["secondaryBar"].Items = secondary
            ? new List<string>
            {
                UiActionIds.ToolHighlighter, UiActionIds.ToolLaser, UiActionIds.ToolText, UiActionIds.ActionUndo,
            }
            : new List<string>();
        p.Surfaces["secondaryBar"].AutoColumns = true;
        p.Surfaces["secondaryBar"].Placement = new UiPlacement
        {
            Anchor = "bottomCenter", AttachTo = "mainBar", Side = "auto", Follow = true, Gap = 8f,
            WorkArea = true,
        };
        p.Surfaces["quickDisc"].Enabled = false;
        p.Surfaces["quickDisc"].Items.Clear();
        p.Overrides.Clear();
        return p;
    }

    /// <summary>横条带文字 + 副栏纯图标；同 items 纯图标的主栏尺寸应增长；竖条逐格命中与切档回锚点。</summary>
    private static void RunHorizontalAndVertical(string settingsPath, Action<bool, string, string> ok)
    {
        // 横条带文字 + 副栏纯图标紧凑（4 项按条目收紧成 4 列 1 行）
        var labelsUi = new FullUi();
        labelsUi.Attach(new ProfileTest.ProfileTestHost(settingsPath, "layout-labels"));
        ok(labelsUi.ProfileIdForTest == "layout-labels"
           && !labelsUi.MainBarVerticalForTest && labelsUi.MainBarShowLabelsForTest,
            "layout.horiz-labels.plan",
            $"{labelsUi.ProfileIdForTest}/{labelsUi.MainBarVerticalForTest}/{labelsUi.MainBarShowLabelsForTest}");
        ok(labelsUi.BarRectForTest.MaxX - labelsUi.BarRectForTest.MinX
           > labelsUi.BarRectForTest.MaxY - labelsUi.BarRectForTest.MinY,
            "layout.horiz-labels.rect", $"{labelsUi.BarRectForTest}");
        ok(labelsUi.SecondaryShowLabelsForTest == false && labelsUi.SecondaryAvailableForTest,
            "layout.secondary-icons.flags",
            $"{labelsUi.SecondaryShowLabelsForTest}/{labelsUi.SecondaryAvailableForTest}");
        // 图标副栏与主栏同高 60px、48px 方键 + 4px 组内间隙 + 8px 内边距 → 4 列宽 220、高 60
        var secRect = labelsUi.SecondaryRectForTest();
        ok(!secRect.IsEmpty && MathF.Abs((secRect.MaxX - secRect.MinX) - 220f) < 1f
           && MathF.Abs((secRect.MaxY - secRect.MinY) - 60f) < 1f,
            "layout.secondary-icons.compact-60", $"{secRect} {secRect.MaxX - secRect.MinX:F0}x{secRect.MaxY - secRect.MinY:F0}");
        var labelsBarRect = labelsUi.BarRectForTest;

        // 同一组 items 纯图标：主栏带文字尺寸应有增长（宽 341→311，高 64→56）
        var iconsUi = new FullUi();
        iconsUi.Attach(new ProfileTest.ProfileTestHost(settingsPath, "layout-icons"));
        ok(!iconsUi.MainBarVerticalForTest && !iconsUi.MainBarShowLabelsForTest, "layout.horiz-icons.plan",
            $"{iconsUi.MainBarVerticalForTest}/{iconsUi.MainBarShowLabelsForTest}");
        float lw = labelsBarRect.MaxX - labelsBarRect.MinX, lh = labelsBarRect.MaxY - labelsBarRect.MinY;
        var iconsBar = iconsUi.BarRectForTest;
        float iw = iconsBar.MaxX - iconsBar.MinX, ih = iconsBar.MaxY - iconsBar.MinY;
        ok(lw > iw && lh > ih,
            "layout.labels-grow-size", $"labels={lw:F0}x{lh:F0} icons={iw:F0}x{ih:F0}");

        // 竖条：高>宽，逐格中心点 HitCell 命中对应 Cell 身份
        var vertUi = new FullUi();
        vertUi.Attach(new ProfileTest.ProfileTestHost(settingsPath, "layout-vert"));
        var vertBar = vertUi.BarRectForTest;
        float vw = vertBar.MaxX - vertBar.MinX, vh = vertBar.MaxY - vertBar.MinY;
        ok(vertUi.MainBarVerticalForTest && vertUi.MainBarShowLabelsForTest && vh > vw,
            "layout.vertical-bar-tall", $"{vw:F0}x{vh:F0}");
        bool hitOk = vertUi.VisibleCountForTest > 0;
        string hitDetail = "";
        for (int i = 0; i < vertUi.VisibleCountForTest; i++)
        {
            string key = vertUi.VisibleKeyAtForTest(i);
            int cell = Array.IndexOf(UiCatalog.LegacyCellKeysByIdentity, key);
            var cr = cell >= 0 ? vertUi.CellRectForTest(cell) : RectF.Empty;
            int hit = cr.IsEmpty ? -2 : vertUi.HitCellForTest((cr.MinX + cr.MaxX) * 0.5f, (cr.MinY + cr.MaxY) * 0.5f);
            if (cell < 0 || cr.IsEmpty || hit != cell)
            {
                hitOk = false;
                hitDetail = $"i={i} key={key} cell={cell} hit={hit} rect={cr}";
                break;
            }
        }
        ok(hitOk, "layout.vertical-hit-cell-exact", hitDetail);

        // 手动拖动后切 Profile 应清拖位回锚点
        vertUi.SetAnchorForTest(new Vector2(100f, 200f));
        ok(vertUi.HasAnchorForTest && MathF.Abs(vertUi.BarRectForTest.MinX - 100f) < 1f
           && MathF.Abs(vertUi.BarRectForTest.MinY - 200f) < 1f,
            "layout.drag-anchor-applied", $"{vertUi.BarRectForTest}");
        vertUi.SetProfileForTest(2);
        ok(!vertUi.HasAnchorForTest && MathF.Abs(vertUi.BarRectForTest.MinY - 200f) > 1f,
            "layout.switch-profile-resets-anchor",
            $"{vertUi.HasAnchorForTest}/{vertUi.BarRectForTest}");
    }

    /// <summary>mode override 切竖条/文字，离开后还原基础横条带文字。</summary>
    private static void RunModeOverride(string settingsPath, Action<bool, string, string> ok)
    {
        var modeUi = new FullUi();
        modeUi.Attach(new ProfileTest.ProfileTestHost(settingsPath, "layout-mode"));
        ok(!modeUi.MainBarVerticalForTest && modeUi.MainBarShowLabelsForTest, "layout.mode.base",
            $"{modeUi.MainBarVerticalForTest}/{modeUi.MainBarShowLabelsForTest}");
        modeUi.ApplyModeForTest("ppt");
        var modePptBar = modeUi.BarRectForTest;
        ok(modeUi.MainBarVerticalForTest && !modeUi.MainBarShowLabelsForTest
           && modePptBar.MaxY - modePptBar.MinY > modePptBar.MaxX - modePptBar.MinX,
            "layout.mode.ppt-vertical-no-labels",
            $"{modeUi.MainBarVerticalForTest}/{modeUi.MainBarShowLabelsForTest}/{modePptBar}");
        modeUi.ApplyModeForTest("");
        var modeBaseBar = modeUi.BarRectForTest;
        ok(!modeUi.MainBarVerticalForTest && modeUi.MainBarShowLabelsForTest
           && modeBaseBar.MaxX - modeBaseBar.MinX > modeBaseBar.MaxY - modeBaseBar.MinY
           && modeUi.VisibleCountForTest == 5,
            "layout.mode.leave-restores",
            $"{modeUi.MainBarVerticalForTest}/{modeUi.MainBarShowLabelsForTest}/{modeBaseBar}/{modeUi.VisibleCountForTest}");
    }

    // ---- 阶段 2：原生设置 → 工具栏点击实时联动 + 落盘 ------------------------

    private static void ClickToolbarRectVisible(FullUi ui, Func<RectF> getter)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var r = getter();
            var vp = ui.SettingsViewportRectForTest;
            if (r.MinY < vp.MinY + 4f)
                ui.SettingsScrollToForTest(ui.SettingsScrollValueForTest - (vp.MinY + 4f - r.MinY));
            else if (r.MaxY > vp.MaxY - 4f)
                ui.SettingsScrollToForTest(ui.SettingsScrollValueForTest + (r.MaxY - (vp.MaxY - 4f)));
            else break;
        }
        var target = getter();
        var e = new UiPointerEvent((target.MinX + target.MaxX) * 0.5f,
                                   (target.MinY + target.MaxY) * 0.5f, 1f, false, false);
        ui.PointerDown(e);
        ui.PointerUp(e);
    }

    private static void ClickToolbarChipVisible(FullUi ui, int cell)
        => ClickToolbarRectVisible(ui, () => ui.ChipRectForTest(cell));

    private static void RunNativeSettingsClicks(string root, Action<bool, string, string> ok)
    {
        string dir = Path.Combine(root, "native-settings");
        Directory.CreateDirectory(dir);
        string settingsPath = Path.Combine(dir, "settings.json");
        File.WriteAllText(settingsPath, "{\"ui\":{}}");
        var store = new UiProfileStore(Path.Combine(dir, "profiles"));

        var p = UiProfileTemplates.CreateDefault("layout-native", "原生设置");
        var items = new List<string>();
        foreach (var key in UiCatalog.LegacyMainBarOrder)
            if (UiCatalog.MapLegacyKey(key) is string id) items.Add(id);
        p.Surfaces["mainBar"].Items = items;
        p.Surfaces["mainBar"].Template = "bar.horizontal";
        p.Surfaces["mainBar"].Placement = new UiPlacement
        {
            Anchor = "bottomCenter", OffsetX = 0f, OffsetY = 0f, WorkArea = true,
        };
        p.Surfaces["mainBar"].ShowLabels = false;
        p.Surfaces["secondaryBar"].Enabled = false;
        p.Surfaces["secondaryBar"].Items.Clear();
        p.Surfaces["quickDisc"].Enabled = false;
        p.Surfaces["quickDisc"].Items.Clear();
        ok(store.TrySave(p, out var err) && store.TrySetActive("layout-native", out err),
            "native.save-active", err);

        var host = new ProfileTest.ProfileTestHost(settingsPath, "layout-native");
        var ui = new FullUi();
        ui.Attach(host);
        ui.OpenSettingsPageForTest();
        ok(ui.ProfileIdForTest == "layout-native" && !ui.MainBarVerticalForTest
           && ui.VisibleCountForTest == 17 && ui.SecondaryItemCountForTest == 0,
            "native.initial", $"{ui.ProfileIdForTest}/{ui.MainBarVerticalForTest}/{ui.VisibleCountForTest}");

        // 竖条：bottomCenter 自动联动到 midRight(16, 0)，实时生效并落盘
        ui.OpenBarsTabForTest();
        ClickToolbarRectVisible(ui, () => ui.BarPartRectForTest(BarKind.Main, BarPart.Vertical));
        ok(store.TryLoad("layout-native", out var saved, out err), "native.vertical.load", err);
        ok(ui.MainBarVerticalForTest && !ui.HasAnchorForTest
           && saved.Surfaces["mainBar"].Template == "bar.vertical"
           && saved.Surfaces["mainBar"].Placement != null
           && saved.Surfaces["mainBar"].Placement.Anchor == "midRight"
           && MathF.Abs(saved.Surfaces["mainBar"].Placement.OffsetX - 16f) < 0.01f
           && MathF.Abs(saved.Surfaces["mainBar"].Placement.OffsetY) < 0.01f,
            "native.vertical.midRight-persist",
            $"{ui.MainBarVerticalForTest}/{saved?.Surfaces["mainBar"].Placement?.Anchor}/{saved?.Surfaces["mainBar"].Placement?.OffsetX}");

        // 横条：midRight 自动联动回 bottomCenter(0, 0)
        ClickToolbarRectVisible(ui, () => ui.BarPartRectForTest(BarKind.Main, BarPart.Horizontal));
        ok(store.TryLoad("layout-native", out saved, out err), "native.horizontal.load", err);
        ok(!ui.MainBarVerticalForTest
           && saved.Surfaces["mainBar"].Template == "bar.horizontal"
           && saved.Surfaces["mainBar"].Placement?.Anchor == "bottomCenter"
           && MathF.Abs(saved.Surfaces["mainBar"].Placement.OffsetX) < 0.01f
           && MathF.Abs(saved.Surfaces["mainBar"].Placement.OffsetY) < 0.01f,
            "native.horizontal.bottomCenter-persist",
            $"{ui.MainBarVerticalForTest}/{saved?.Surfaces["mainBar"].Placement?.Anchor}");

        ui.SettingsSetCategoryForTest(0);
        // 显示文字：主栏/二级栏同时改，屏幕主栏立即切图文/纯图标并落盘
        bool labelsBefore = ui.MainBarShowLabelsForTest;
        ClickToolbarRectVisible(ui, () => ui.ToolbarLabelsSwitchRectForTest);
        ok(store.TryLoad("layout-native", out saved, out err), "native.labels.load", err);
        ok(ui.MainBarShowLabelsForTest != labelsBefore
           && ui.MainBarShowLabelsForTest
           && saved.Surfaces["mainBar"].ShowLabels
           && saved.Surfaces["secondaryBar"].ShowLabels,
            "native.labels.live-and-persist",
            $"{labelsBefore}->{ui.MainBarShowLabelsForTest}/{saved?.Surfaces["mainBar"].ShowLabels}/{saved?.Surfaces["secondaryBar"].ShowLabels}");

        // 二级栏开关：首次打开空二级栏自动收低频工具，展开按钮进主栏配置，运行时可用
        ClickToolbarRectVisible(ui, () => ui.ToolbarSecondarySwitchRectForTest);
        ok(store.TryLoad("layout-native", out saved, out err), "native.secondary.load", err);
        ok(ui.SecondaryAvailableForTest && ui.SecondaryItemCountForTest > 0
           && saved.Surfaces["secondaryBar"].Enabled && saved.Surfaces["secondaryBar"].Items.Count > 0
           && saved.Surfaces["mainBar"].Items.Contains(UiActionIds.BarExpand),
            "native.secondary.enabled-populated",
            $"{ui.SecondaryAvailableForTest}/{ui.SecondaryItemCountForTest}/{saved?.Surfaces["secondaryBar"].Items.Count}");

        RunNativeChipZoneChecks(ui, store, ok);
        RunNativePageBarAndRadialChecks(ui, host, store, ok);

        // 重启复建：新 FullUi 按 active.txt 读回 science，二级栏、三区移动与页位置偏好保持
        var host2 = new ProfileTest.ProfileTestHost(settingsPath, "");
        var ui2 = new FullUi();
        ui2.Attach(host2);
        ok(store.TryLoad("science", out var reopened, out err), "native.restart.load", err);
        string persistedPageBar = reopened.Preferences.TryGetValue(UiProfilePreferences.KeyPageBarPos, out var pp)
            ? pp : "";
        string persistedRadial = reopened.Preferences.TryGetValue(UiProfilePreferences.KeyRadialSectors, out var pr)
            ? pr : "";
        ok(ui2.ProfileIdForTest == "science" && ui2.SecondaryAvailableForTest
           && ui2.SecondaryItemCountForTest == 6
           && Array.IndexOf(ui2.SecondaryItemsForTest, UiActionIds.ToolPen) < 0
           && reopened.Surfaces["mainBar"].Items.Contains(UiActionIds.ToolPen)
           && persistedPageBar == "bottomCenter" && persistedRadial.Contains("tool.laser"),
            "native.restart.persisted",
            $"{ui2.ProfileIdForTest}/{ui2.SecondaryItemCountForTest}/{persistedPageBar}/{persistedRadial}");
    }

    private static void RunNativeChipZoneChecks(FullUi ui, UiProfileStore store, Action<bool, string, string> ok)
    {
        string detail = $"zone={ui.ToolbarChipZoneForTest(3)} pin={ui.PinnedForTest(3)} "
                      + $"sec={string.Join("|", ui.SecondaryItemsForTest)}";
        ok(ui.ToolbarChipZoneForTest(3) == 0 && ui.PinnedForTest(3), "native.chip.initial-main", detail);

        // 主栏 → 二级栏
        ClickToolbarChipVisible(ui, 3);
        store.TryLoad("layout-native", out var saved, out _);
        detail = $"zone={ui.ToolbarChipZoneForTest(3)} sec={string.Join("|", ui.SecondaryItemsForTest)}";
        ok(ui.ToolbarChipZoneForTest(3) == 1 && !ui.PinnedForTest(3)
           && Array.IndexOf(ui.SecondaryItemsForTest, UiActionIds.ToolPen) >= 0
           && !saved.Surfaces["mainBar"].Items.Contains(UiActionIds.ToolPen)
           && saved.Surfaces["secondaryBar"].Items.Contains(UiActionIds.ToolPen),
            "native.chip.main-to-secondary", detail);

        // 二级栏 → 未显示
        ClickToolbarChipVisible(ui, 3);
        store.TryLoad("layout-native", out saved, out _);
        detail = $"zone={ui.ToolbarChipZoneForTest(3)} sec={string.Join("|", ui.SecondaryItemsForTest)}";
        ok(ui.ToolbarChipZoneForTest(3) == 2 && !ui.PinnedForTest(3)
           && Array.IndexOf(ui.SecondaryItemsForTest, UiActionIds.ToolPen) < 0
           && !saved.Surfaces["mainBar"].Items.Contains(UiActionIds.ToolPen)
           && !saved.Surfaces["secondaryBar"].Items.Contains(UiActionIds.ToolPen),
            "native.chip.secondary-to-hidden", detail);

        // 未显示 → 主栏（立刻回到屏幕主栏并落盘）
        ClickToolbarChipVisible(ui, 3);
        store.TryLoad("layout-native", out saved, out _);
        detail = $"zone={ui.ToolbarChipZoneForTest(3)} pin={ui.PinnedForTest(3)}";
        ok(ui.ToolbarChipZoneForTest(3) == 0 && ui.PinnedForTest(3)
           && saved.Surfaces["mainBar"].Items.Contains(UiActionIds.ToolPen)
           && !saved.Surfaces["secondaryBar"].Items.Contains(UiActionIds.ToolPen),
            "native.chip.hidden-to-main", detail);
        ok(ui.ProfileForTest == 1, "native.chip.sync-custom-profile", ui.ProfileForTest.ToString());
    }

    private static void RunNativePageBarAndRadialChecks(FullUi ui, ProfileTest.ProfileTestHost host,
        UiProfileStore store, Action<bool, string, string> ok)
    {
        // 浮动条布局：放大条单独关掉 → 只关它、写进 Profile；再点开回默认（不写项）
        ui.OpenBarsTabForTest();
        string pvCall = host.CallArgs.TryGetValue("SetPageBarPreview", out var pv) ? pv : "";
        ClickToolbarRectVisible(ui, () => ui.BarPartRectForTest(BarKind.Zoom, BarPart.Switch));
        store.TryLoad("layout-native", out var saved, out var err);
        bool zoomOff = saved.Preferences.TryGetValue(UiProfilePreferences.KeyZoomBarEnabled, out var zp) && zp == "0";
        ok(zoomOff && !host.State.ZoomBarEnabled && host.State.PageBarEnabled && pvCall == "True",
            "native.zoomBar.off-persist-and-preview", $"pref={zp}/zoom={host.State.ZoomBarEnabled}/page={host.State.PageBarEnabled}/{pvCall}");
        ClickToolbarRectVisible(ui, () => ui.BarPartRectForTest(BarKind.Zoom, BarPart.Switch));
        store.TryLoad("layout-native", out saved, out err);
        ok(host.State.ZoomBarEnabled && !saved.Preferences.ContainsKey(UiProfilePreferences.KeyZoomBarEnabled),
            "native.zoomBar.on-clears-key", $"zoom={host.State.ZoomBarEnabled}");

        // 双区 8 扇区替换：快捷呼出（分类 4）先选上区槽位，再点下区功能池一键放入并写 Profile
        ui.SettingsSetCategoryForTest(4);
        ClickToolbarRectVisible(ui, () => ui.ToolbarRadialSectorRectForTest(2));
        ok(ui.ToolbarRadialSelectedSlotForTest == 2,
            "native.radial.select-slot", $"slot={ui.ToolbarRadialSelectedSlotForTest}");
        int laserIndex = Array.FindIndex(RadialCatalog.Candidates, c => c.Id == "tool.laser");
        ClickToolbarRectVisible(ui, () => ui.ToolbarRadialPoolRectForTest(laserIndex));
        store.TryLoad("layout-native", out saved, out err);
        string radialRaw = saved.Preferences.TryGetValue(UiProfilePreferences.KeyRadialSectors, out var pr) ? pr : "";
        var parsed = RadialCatalog.ParseSectors(radialRaw);
        string rsCall = host.CallArgs.TryGetValue("SetRadialSector", out var rs) ? rs : "";
        ok(laserIndex >= 0 && parsed[2] == "tool.laser" && !RadialCatalog.IsDefault(parsed)
           && rsCall == "2:tool.laser",
            "native.radial.pool-assign-persist",
            $"idx={laserIndex}/raw={radialRaw}/call={rsCall}");

        // 恢复默认：清 Pref 并回到出厂 8 扇区
        ClickToolbarRectVisible(ui, () => ui.ToolbarRadialResetRectForTest);
        store.TryLoad("layout-native", out saved, out err);
        bool resetCleared = !saved.Preferences.ContainsKey(UiProfilePreferences.KeyRadialSectors);
        ok(resetCleared && host.CallArgs.TryGetValue("ResetRadialSectors", out _),
            "native.radial.reset-default", $"cleared={resetCleared}");

        // 教学方案：点方案 2 切到独立 science 方案，原 layout-native 配置原样保留；
        // 批注栏「恢复默认」只改当前 science 方案的批注栏外形，不动方案文件里的其它属性。
        ui.SettingsSetCategoryForTest(0);
        store.TryLoad("layout-native", out var nativeBefore, out err);
        string beforeAnchor = nativeBefore?.Surfaces["mainBar"].Placement?.Anchor ?? "";
        bool beforeSecondary = nativeBefore?.Surfaces["secondaryBar"].Enabled == true;
        bool beforePenInMain = nativeBefore?.Surfaces["mainBar"].Items.Contains(UiActionIds.ToolPen) == true;
        string beforeRadial = nativeBefore != null
            && nativeBefore.Preferences.TryGetValue(UiProfilePreferences.KeyRadialSectors, out var br) ? br : "";
        ClickToolbarRectVisible(ui, () => ui.ToolbarLayoutPresetRectForTest(2));       // 理科：竖条靠右、二级栏 6 项
        store.TryLoad("science", out var science, out err);
        bool sciencePreset = ui.ProfileIdForTest == "science" && ui.MainBarVerticalForTest
            && ui.SecondaryAvailableForTest && ui.SecondaryItemCountForTest == 6
            && science?.Surfaces["mainBar"].Template == "bar.vertical"
            && science?.Surfaces["mainBar"].Placement?.Anchor == "midRight"
            && science?.Surfaces["mainBar"].Items.Contains(UiActionIds.FreezeToggle) == true
            && science?.Preferences.TryGetValue(UiProfilePreferences.KeyPageBarPos, out var sp) == true
            && sp == "bottomCenter";
        store.TryLoad("layout-native", out var nativeAfter, out err);
        string afterRadial = nativeAfter != null
            && nativeAfter.Preferences.TryGetValue(UiProfilePreferences.KeyRadialSectors, out var ar) ? ar : "";
        bool nativeKept = nativeAfter != null
            && nativeAfter.Surfaces["mainBar"].Placement?.Anchor == beforeAnchor
            && nativeAfter.Surfaces["secondaryBar"].Enabled == beforeSecondary
            && nativeAfter.Surfaces["mainBar"].Items.Contains(UiActionIds.ToolPen) == beforePenInMain
            && afterRadial == beforeRadial
            && store.ReadActiveId() == "science";
        ok(sciencePreset && nativeKept, "native.preset.switch-science-keep-original",
            $"{ui.ProfileIdForTest}/{ui.MainBarVerticalForTest}/{ui.SecondaryItemCountForTest}/nativeAnchor={nativeAfter?.Surfaces["mainBar"].Placement?.Anchor}");

        ui.OpenBarsTabForTest();
        ClickToolbarRectVisible(ui, () => ui.BarPartRectForTest(BarKind.Main, BarPart.Reset));
        store.TryLoad("science", out saved, out err);
        var place = saved?.Surfaces["mainBar"].Placement;
        ok(!ui.MainBarVerticalForTest && place?.Anchor == "bottomCenter"
           && MathF.Abs(place.OffsetX) < 0.01f && MathF.Abs(place.OffsetY) < 0.01f,
            "native.main.preset-then-reset", $"{ui.MainBarVerticalForTest}/{place?.Anchor}");

        // 扇区替换，连同翻页条位置一起供重启复建校验偏好保持（science 已开二级栏，直接改呼出盘）
        ui.SettingsSetCategoryForTest(4);
        ClickToolbarRectVisible(ui, () => ui.ToolbarRadialSectorRectForTest(2));
        ClickToolbarRectVisible(ui, () => ui.ToolbarRadialPoolRectForTest(laserIndex));
    }
}
