// [职责] 5 套学科/教学方案独立可配置单测：方案间工具栏/浮动条/呼出盘 100% 隔离、单方案恢复默认、冲突 1/3 回归、全局共享不串扰、legacy 迁移保留原配置。
// [测试] --unittest SubjectProfiles
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using InkEngine;
using InkUi;

namespace InkTeach;

internal static class UnitTestsSubjectProfiles
{
    private sealed class Fixture : IDisposable
    {
        public readonly string Root;
        public readonly string OldOverride;
        public readonly UiProfileStore Store;
        public readonly InkEngine.InkEngine Engine;
        public readonly FullUi Ui;

        public Fixture(string initialProfile = "general")
        {
            Root = Path.Combine(SelfTestTemp.Root, "inkteach-subject-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(Root);
            string settingsPath = Path.Combine(Root, "settings.json");
            File.WriteAllText(settingsPath, "{}");
            Store = new UiProfileStore(Path.Combine(Root, "profiles"));
            foreach (var id in UiProfileTemplates.SubjectIds)
                Store.TrySave(UiProfileTemplates.CreateSubjectPreset(id), out _);
            Store.TrySetActive(initialProfile, out _);
            OldOverride = InkSettings.PathOverride;
            InkSettings.PathOverride = settingsPath;
            Engine = new InkEngine.InkEngine { SelfCheckMode = true };
            UnitTestsBarPlace.Screen(Engine, 1920, 1080);
            Ui = new FullUi();
            Engine.SetUi(Ui);
            Ui.Layout(Engine.MainLogicalScreen, Engine.MainUnit);
            Ui.SetExpandForTest(1f);
        }

        public void Dispose()
        {
            InkSettings.PathOverride = OldOverride;
            try { Directory.Delete(Root, true); } catch { /* 清理失败不影响测试结论 */ }
        }
    }

    private static void ClickRect(FullUi ui, Func<RectF> getter)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var r = getter();
            if (r.IsEmpty) return;
            var vp = ui.SettingsViewportRectForTest;
            if (r.MinY < vp.MinY + 4f)
                ui.SettingsScrollToForTest(ui.SettingsScrollValueForTest - (vp.MinY + 4f - r.MinY));
            else if (r.MaxY > vp.MaxY - 4f)
                ui.SettingsScrollToForTest(ui.SettingsScrollValueForTest + (r.MaxY - (vp.MaxY - 4f)));
            else break;
        }
        var target = getter();
        if (target.IsEmpty) return;
        var at = new UiPointerEvent((target.MinX + target.MaxX) * 0.5f,
            (target.MinY + target.MaxY) * 0.5f, 1f, false, false);
        ui.PointerDown(at);
        ui.PointerUp(at);
    }

    private static bool DeepEqual(UiSurfaceConfig a, UiSurfaceConfig b)
    {
        if (a.Items.Count != b.Items.Count) return false;
        for (int i = 0; i < a.Items.Count; i++)
            if (a.Items[i] != b.Items[i]) return false;
        return a.Enabled == b.Enabled && a.Template == b.Template && a.ShowLabels == b.ShowLabels;
    }

    /// <summary>5 套方案互不干扰：工具栏/二级栏 + 4 条大小/透明度/方向/开关/锁定 + 呼出盘扇区/显示文字。</summary>
    [UnitTest]
    internal static void SubjectProfiles_Isolation_ToolbarsBarsAndRadial()
    {
        using var f = new Fixture("general");
        var e = f.Engine;
        var ui = f.Ui;
        Check.Equal("general", ui.ProfileIdForTest);
        Check.True(ui.MainBarShowLabelsForTest && !ui.SecondaryAvailableForTest);
        Check.True(e.PageBarPosition == PageZoomBarPosition.BottomCorners && e.PageBarEnabled && e.ZoomBarEnabled);
        Check.True(e.RadialPaletteEnabled && !e.AssistiveDotOn);

        // 在通用方案里改：工具栏按钮（画笔移出主栏）、4 条样式、侧边开关、锁定、呼出盘扇区/显示文字。
        ui.OpenSettingsPageForTest();
        ui.SettingsSetCategoryForTest(0);
        ClickRect(ui, () => ui.ChipRectForTest(3));
        Check.True(ui.VisibleCountForTest < 11, $"画笔应移出主栏：{ui.VisibleCountForTest}");
        ui.OpenBarsTabForTest();
        ClickRect(ui, () => ui.BarPartRectForTest(BarKind.Page, BarPart.Bigger));
        ClickRect(ui, () => ui.BarLockSwitchRectForTest);
        f.Store.TryLoad("general", out var savedGeneral, out _);
        Check.True(savedGeneral.Preferences.TryGetValue("bars.page.scale", out var ps) && ps == "1.05",
            "ActivateBarPart 后当前方案文件应同步 bars.page.scale");
        Check.True(savedGeneral.Preferences.TryGetValue("bars.lock", out var lk) && lk == "1",
            "ToggleBarsLock 后当前方案文件应同步 bars.lock");
        ui.CloseMoreForTest();
        e.SetBarScaleFromUi(BarKind.Main, 1.15f);
        e.SetBarOpacityFromUi(BarKind.Main, 0.5f);
        e.SetBarOpacityFromUi(BarKind.Side, 0.6f);
        e.SetBarOnFromUi(BarKind.Side, true, true);
        e.SetBarOnFromUi(BarKind.Side, false, false);
        e.SetBarVerticalFromUi(BarKind.Page, true);
        e.Bars.SidePos[0] = new Vector2(12.5f, 300f);
        e.Bars.SidePos[1] = new Vector2(20f, 40f);
        e.SetRadialSectorFromUi(2, "tool.laser");
        e.RadialLabelsOn = true;
        e.SetUiPref("mainBarX", "120.00");
        e.SetUiPref("mainBarY", "400.00");

        // 切到数学：通用方案改动全部留在本文件，数学是独立默认值。
        ui.SwitchActiveProfileForTest("math");
        Check.Equal("math", ui.ProfileIdForTest);
        Check.True(ui.SecondaryAvailableForTest && ui.SecondaryItemCountForTest == 5,
            $"数学二级栏应有 5 项：{ui.SecondaryItemCountForTest}");
        var mb = e.BarsSnapshot();
        Check.Near(1f, mb.Page.Scale); Check.Near(1f, mb.Main.Opacity); Check.Near(1f, mb.Main.Scale);
        Check.True(!e.Bars.Detached && mb.MainOn && !mb.LockedInClass && e.Bars.LeftOn == null && e.Bars.RightOn == null);
        Check.True(float.IsNaN(e.Bars.SidePos[0].X) && float.IsNaN(e.Bars.SidePos[1].X), "数学不继承侧边条位置");
        Check.True(e.PageBarPosition == PageZoomBarPosition.Symmetric);
        Check.True(e.RadialPaletteEnabled && !e.AssistiveDotOn && !e.AssistiveDot.ShowRadialLabels);
        Check.Equal(RadialCatalog.DefaultSectorIds[2], e.AssistiveDot.Sectors[2]);
        Check.True(e.GetUiPref("mainBarX") == null && e.GetUiPref("pptBarX") == null
                   && e.GetUiPref("docZoomBarX") == null, "数学不继承通用主栏/翻页条/放大条位置");
        f.Store.TryLoad("general", out var generalSaved, out _);
        Check.True(generalSaved.Surfaces["mainBar"].Items.Count > 0
                   && !generalSaved.Surfaces["mainBar"].Items.Contains(UiActionIds.ToolPen)
                   && generalSaved.Preferences.TryGetValue("bars.main.scale", out var ms) && ms == "1.15"
                   && generalSaved.Preferences.TryGetValue("bars.main.opacity", out var mo) && mo == "0.5"
                   && generalSaved.Preferences.TryGetValue("bars.side.opacity", out var so) && so == "0.6"
                   && generalSaved.Preferences.TryGetValue("bars.side.left", out var sl) && sl == "1"
                   && generalSaved.Preferences.TryGetValue("bars.side.right", out var sr) && sr == "0"
                   && generalSaved.Preferences.TryGetValue("bars.split", out var sp) && sp.Length == 2
                   && generalSaved.Preferences.TryGetValue("bars.side.leftX", out var slx) && slx == "12.5"
                   && generalSaved.Preferences.TryGetValue("bars.side.rightY", out var sry) && sry == "40.0"
                   && generalSaved.Preferences.ContainsKey("pptBarX") && generalSaved.Preferences.ContainsKey("docZoomBarX")
                   && generalSaved.Preferences.TryGetValue("ui.radialSectors", out var rs) && rs.Contains("tool.laser")
                   && generalSaved.Preferences.TryGetValue("ui.radialLabels", out var rl) && rl == "1"
                   && generalSaved.Preferences.TryGetValue("mainBarX", out var gx) && gx == "120.00",
            "通用方案文件应完整保留自己的隔离项");

        // 数学也改自己：工具栏按钮（画笔进二级栏）、缩放条大小、锁定、右侧边条开。
        ui.OpenSettingsPageForTest();
        ui.SettingsSetCategoryForTest(0);
        ClickRect(ui, () => ui.ChipRectForTest(3));
        ui.CloseMoreForTest();
        e.SetBarScaleFromUi(BarKind.Zoom, 1.25f);
        e.SetBarsLockedInClassFromUi(true);
        e.SetBarOnFromUi(BarKind.Side, false, true);

        // 理科 / 文科模板互不串：secondary/主栏方向/文字/条样式均为各自默认。
        ui.SwitchActiveProfileForTest("science");
        Check.Equal("science", ui.ProfileIdForTest);
        f.Store.TryLoad("math", out var mathSaved, out _);
        Check.True(mathSaved.Preferences.TryGetValue("bars.zoom.scale", out var zs) && zs == "1.25",
            "切出数学时条大小应落进数学方案文件");
        Check.True(ui.MainBarVerticalForTest && !ui.MainBarShowLabelsForTest
                   && ui.SecondaryAvailableForTest && ui.SecondaryItemCountForTest == 6,
            "理科：竖条、纯图标、二级栏 6 项");
        var sb = e.BarsSnapshot();
        Check.Near(1f, sb.Zoom.Scale); Check.Near(1f, sb.Side.Opacity);
        Check.True(!e.Bars.Detached && sb.MainOn && !sb.LockedInClass && e.Bars.RightOn == null);
        Check.True(e.PageBarPosition == PageZoomBarPosition.BottomCenter);
        Check.True(e.GetUiPref("mainBarX") == null);
        Isolation_OtherSchemesAndRestore(f);
    }

    private static void Isolation_OtherSchemesAndRestore(Fixture f)
    {
        var e = f.Engine;
        var ui = f.Ui;
        ui.SwitchActiveProfileForTest("humanities");
        Check.Equal("humanities", ui.ProfileIdForTest);
        Check.True(!ui.MainBarVerticalForTest && ui.MainBarShowLabelsForTest && !ui.SecondaryAvailableForTest);
        Check.True(e.PageBarPosition == PageZoomBarPosition.FollowMainBar);

        ui.SwitchActiveProfileForTest("minimal");
        Check.Equal("minimal", ui.ProfileIdForTest);
        Check.True(!ui.MainBarShowLabelsForTest && ui.VisibleCountForTest == 6 && !ui.SecondaryAvailableForTest
                   && ui.ProfileForTest == 1,
            $"极简：6 格（含球）、自定义档不锁 Mini：{ui.VisibleCountForTest}/{ui.ProfileForTest}");
        Check.True(!e.PageBarEnabled && !e.ZoomBarEnabled && e.PageBarPosition == PageZoomBarPosition.BottomLeft);
        Check.True(e.RadialPaletteEnabled && e.AssistiveDotOn);

        // 切回数学：二级栏/画笔位置/缩放条大小/锁定/右侧边条全部还原。
        ui.SwitchActiveProfileForTest("math");
        Check.True(ui.SecondaryAvailableForTest && ui.SecondaryItemCountForTest == 6
                   && Array.IndexOf(ui.SecondaryItemsForTest, UiActionIds.ToolPen) >= 0,
            "数学：画笔回到二级栏且原设置仍在");
        Check.Near(1.25f, e.BarsSnapshot().Zoom.Scale);
        Check.True(e.Bars.Detached && e.BarsSnapshot().LockedInClass && e.Bars.RightOn == true);

        // 切回通用：工具栏、4 条、呼出盘、主栏位置全部还原。
        ui.SwitchActiveProfileForTest("general");
        var gb = e.BarsSnapshot();
        Check.True(ui.ProfileIdForTest == "general" && ui.VisibleCountForTest == 10
                   && !ui.SecondaryAvailableForTest);
        Check.Near(1.05f, gb.Page.Scale); Check.Near(1.15f, gb.Main.Scale);
        Check.Near(0.5f, gb.Main.Opacity); Check.Near(0.6f, gb.Side.Opacity);
        Check.True(e.Bars.Detached && gb.PageVertical && gb.LockedInClass
                   && gb.LeftOn && !gb.RightOn, "通用：4 条样式/开关/锁定应还原");
        Check.True(!float.IsNaN(e.Bars.SidePos[0].X) && MathF.Abs(e.Bars.SidePos[0].X - 12.5f) < 0.01f
                   && MathF.Abs(e.Bars.SidePos[1].Y - 40f) < 0.01f, "通用：侧边条位置应还原");
        Check.True(e.BarLayout.PptBarPinned && e.BarLayout.DocZoomBarPinned
                   && e.GetUiPref("pptBarX") != null && e.GetUiPref("docZoomBarX") != null,
            "通用：翻页条/放大条位置与 pinned 应还原");
        Check.True(e.PageBarPosition == PageZoomBarPosition.BottomCorners);
        Check.True(e.RadialPaletteEnabled && !e.AssistiveDotOn && e.AssistiveDot.ShowRadialLabels
                   && e.AssistiveDot.Sectors[2] == "tool.laser", "通用：呼出盘扇区/显示文字应还原");
        Check.True(e.GetUiPref("mainBarX") == "120.00" && e.GetUiPref("mainBarY") == "400.00");
    }

    /// <summary>「恢复本方案默认」只重置当前方案，不动其它 4 个方案文件。</summary>
    [UnitTest]
    internal static void SubjectProfiles_ResetOnlyCurrent()
    {
        using var f = new Fixture("math");
        var e = f.Engine;
        var ui = f.Ui;
        ui.OpenSettingsPageForTest();
        ui.SettingsSetCategoryForTest(0);
        Check.Equal(1, ui.ToolbarActiveLayoutPresetForTest, "当前学科方案胶囊应按 Profile ID 高亮数学(1)");
        var resetRect = ui.ToolbarPresetResetRectForTest;
        Check.True(!resetRect.IsEmpty, "当前在学科方案槽位时恢复本方案默认链接有可点几何");
        var resetTarget = ui.MoreHitTargetAtForTest(
            (resetRect.MinX + resetRect.MaxX) * 0.5f, (resetRect.MinY + resetRect.MaxY) * 0.5f);
        Check.Equal("settings.toolbar.presetReset", resetTarget.ActionId, "恢复本方案默认稳定动作 ID");
        ui.CloseMoreForTest();

        // 先给理科做一个独立改动并离开，让它的文件带着自己的内容。
        ui.SwitchActiveProfileForTest("science");
        e.SetBarScaleFromUi(BarKind.Page, 1.3f);
        ui.OpenSettingsPageForTest();
        ui.SettingsSetCategoryForTest(0);
        ClickRect(ui, () => ui.ChipRectForTest(3));
        ui.CloseMoreForTest();
        ui.SwitchActiveProfileForTest("math");

        // 当前数学方案也改：条样式 + 呼出盘 + 工具栏按钮，然后保存进文件。
        e.SetBarScaleFromUi(BarKind.Page, 1.5f);
        e.SetBarOpacityFromUi(BarKind.Main, 0.5f);
        e.SetBarsLockedInClassFromUi(true);
        e.SetBarOnFromUi(BarKind.Side, true, true);
        e.SetRadialSectorFromUi(2, "tool.laser");
        ui.OpenSettingsPageForTest();
        ui.SettingsSetCategoryForTest(0);
        ClickRect(ui, () => ui.ChipRectForTest(3));
        ui.CloseMoreForTest();

        var before = new Dictionary<string, string>();
        foreach (var id in UiProfileTemplates.SubjectIds)
            before[id] = File.ReadAllText(f.Store.ProfilePath(id));
        Check.True(before["math"] != UiProfileJson.Serialize(UiProfileTemplates.CreateSubjectPreset("math")),
            "前提：数学方案文件已被改动");

        ui.ResetActiveSubjectProfileForTest();
        Check.Equal("math", ui.ProfileIdForTest);
        foreach (var id in UiProfileTemplates.SubjectIds)
        {
            if (id == "math") continue;
            Check.Equal(before[id], File.ReadAllText(f.Store.ProfilePath(id)), $"{id} 方案文件不该被重置改动");
        }

        var fresh = UiProfileTemplates.CreateSubjectPreset("math");
        f.Store.TryLoad("math", out var math, out _);
        Check.True(DeepEqual(fresh.Surfaces["mainBar"], math.Surfaces["mainBar"])
                   && DeepEqual(fresh.Surfaces["secondaryBar"], math.Surfaces["secondaryBar"])
                   && math.Preferences.TryGetValue(UiProfilePreferences.KeyPageBarPos, out var pp) && pp == "symmetric",
            "数学方案主/二级栏与翻页条位置回到出厂");
        Check.True(!math.Preferences.ContainsKey("ui.radialSectors")
                   && !math.Preferences.ContainsKey("bars.page.scale")
                   && !math.Preferences.ContainsKey("bars.main.opacity")
                   && !math.Preferences.ContainsKey("bars.lock"),
            "数学方案的条与呼出盘改动应被清掉");
        var b = e.BarsSnapshot();
        Check.True(!e.Bars.Detached && !b.LockedInClass && e.Bars.LeftOn == null
                   && MathF.Abs(b.Page.Scale - 1f) < 0.001f && MathF.Abs(b.Main.Opacity - 1f) < 0.001f);
        Check.True(RadialCatalog.IsDefault(e.AssistiveDot.Sectors), "数学方案呼出盘应回到默认扇区");
        Check.True(ui.MainBarShowLabelsForTest && ui.SecondaryAvailableForTest && ui.SecondaryItemCountForTest == 5);
    }

    /// <summary>冲突 1 回归：MainOff 与 LeftOn/RightOn 不跨方案泄漏；DropOwnLayout 整套切换也清掉。</summary>
    [UnitTest]
    internal static void SubjectProfiles_Conflict1_MainOffAndSideFlagsDoNotLeak()
    {
        using var f = new Fixture("general");
        var e = f.Engine;
        var ui = f.Ui;
        e.SetBarOnFromUi(BarKind.Main, false, false);
        e.SetBarOnFromUi(BarKind.Side, true, true);
        e.SetBarOnFromUi(BarKind.Side, false, true);
        Check.True(e.Bars.MainOff && e.Bars.LeftOn == true && e.Bars.RightOn == true);

        ui.SwitchActiveProfileForTest("science");
        Check.True(!e.Bars.MainOff && e.BarsSnapshot().MainOn, "理科不应继承通用隐藏批注栏状态");
        Check.True(e.Bars.LeftOn == null && e.Bars.RightOn == null, "理科不应继承通用侧边条左右开关残留");

        ui.SwitchActiveProfileForTest("general");
        Check.True(e.Bars.MainOff && e.Bars.LeftOn == true && e.Bars.RightOn == true,
            "切回通用应恢复自己的隐藏批注栏与侧边条开关");

        // 直接验证引擎 DropOwnLayout：任何摆法都清掉隐藏状态与左右开关。
        var e2 = new InkEngine.InkEngine();
        UnitTestsBarPlace.Screen(e2, 1920, 1080);
        e2.SetBarOnFromUi(BarKind.Main, false, false);
        e2.SetBarOnFromUi(BarKind.Side, true, true);
        e2.SetBarOnFromUi(BarKind.Side, false, true);
        e2.PageBarPosition = PageZoomBarPosition.BottomCenter;
        Check.True(!e2.Bars.MainOff && e2.Bars.LeftOn == null && e2.Bars.RightOn == null,
            "DropOwnLayout 应无条件重置 MainOff 与 LeftOn/RightOn");
    }

    /// <summary>冲突 3 回归：通用关闭呼出盘总开关，切极简自动开小白点+呼出盘，切回通用恢复关闭。</summary>
    [UnitTest]
    internal static void SubjectProfiles_Conflict3_MinimalRadialAndDotIndependent()
    {
        using var f = new Fixture("general");
        var e = f.Engine;
        var ui = f.Ui;
        ui.OpenSettingsPageForTest();
        ui.SettingsSetCategoryForTest(4);
        ClickRect(ui, () => ui.ToolbarRadialMasterRowRectForTest);
        ui.CloseMoreForTest();
        Check.True(!e.RadialPaletteEnabled && !e.AssistiveDotOn, "通用：呼出盘总开关应已关闭");

        ui.SwitchActiveProfileForTest("minimal");
        Check.True(e.RadialPaletteEnabled && e.AssistiveDotOn,
            "切极简：应自动开启呼出盘总开关与小白点，不受通用关闭影响");

        ui.SwitchActiveProfileForTest("general");
        Check.True(!e.RadialPaletteEnabled && !e.AssistiveDotOn,
            "切回通用：应恢复原本关闭的呼出盘总开关与小白点状态");

        ui.SwitchActiveProfileForTest("minimal");
        Check.True(e.RadialPaletteEnabled && e.AssistiveDotOn, "再次切极简仍是开启");
    }

    /// <summary>全局共享项不串扰：深色主题 / 语言 / 界面大小 / 贴边隐藏切方案后保持不变，条的默认不混入全局界面大小。</summary>
    [UnitTest]
    internal static void SubjectProfiles_SharedGlobalPrefsStayUntouched()
    {
        using var f = new Fixture("general");
        var e = f.Engine;
        var ui = f.Ui;
        ui.OpenSettingsPageForTest();
        ui.SettingsSetCategoryForTest(6);
        ui.ActivateRowForTest(ui.SettingsRowIndexOfLabelForTest("深色主题"));
        ui.SettingsSetCategoryForTest(0);
        ui.ActivateRowForTest(ui.SettingsRowIndexOfLabelForTest("贴边隐藏"));
        ui.CloseMoreForTest();
        e.SetUiPref("lang", "ja");
        e.SetUiScaleFromUi(1.3f);
        Check.True(ui.DarkForTest && ui.HideEnabledForTest && e.GetUiPref("lang") == "ja"
                   && MathF.Abs(e.UiScale - 1.3f) < 0.001f);

        ui.SwitchActiveProfileForTest("math");
        Check.True(ui.DarkForTest && ui.HideEnabledForTest && e.GetUiPref("lang") == "ja"
                   && MathF.Abs(e.UiScale - 1.3f) < 0.001f, "切数学后全局共享项不应变化");
        Check.True(MathF.Abs(e.BarsSnapshot().Main.Scale - 1f) < 0.001f,
            "学科方案自己的条大小仍是标准 1，不应混入全局界面大小 1.3");

        ui.SwitchActiveProfileForTest("minimal");
        Check.True(ui.DarkForTest && ui.HideEnabledForTest && e.GetUiPref("lang") == "ja"
                   && MathF.Abs(e.UiScale - 1.3f) < 0.001f, "切极简后全局共享项不应变化");

        ui.SwitchActiveProfileForTest("general");
        Check.True(ui.DarkForTest && ui.HideEnabledForTest && e.GetUiPref("lang") == "ja"
                   && MathF.Abs(e.UiScale - 1.3f) < 0.001f, "切回通用后全局共享项不应变化");
    }

    /// <summary>老用户 legacy 迁移：切到学科方案时把当前快照落盘为 general，保留 legacy 文件与原配置。</summary>
    [UnitTest]
    internal static void SubjectProfiles_LegacyMigration_PreservesConfig()
    {
        string root = Path.Combine(SelfTestTemp.Root, "inkteach-subject-legacy-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(root);
            string settingsPath = Path.Combine(root, "settings.json");
            File.WriteAllText(settingsPath, "{}");
            var store = new UiProfileStore(Path.Combine(root, "profiles"));
            var legacy = UiProfileTemplates.CreateDefault("legacy", "默认（已迁移）");
            legacy.BaseTemplate = "legacy";
            legacy.Surfaces["mainBar"].ShowLabels = false;
            legacy.Surfaces["mainBar"].Placement.Anchor = "bottomCenter";
            legacy.Surfaces["mainBar"].Items = new List<string>
            {
                UiActionIds.BarBall, UiActionIds.ToolPen, UiActionIds.ToolEraser, UiActionIds.PanelMore,
            };
            legacy.Surfaces["secondaryBar"].Enabled = false;
            legacy.Surfaces["secondaryBar"].Items.Clear();
            legacy.Surfaces["quickDisc"].Enabled = false;
            legacy.Surfaces["quickDisc"].Items.Clear();
            legacy.Preferences["custom.keep"] = "yes";
            legacy.Preferences[UiProfilePreferences.KeyPageBarPos] = "bottomCorners";
            legacy.Preferences[UiProfilePreferences.KeyAssistiveDot] = "1";
            Check.True(store.TrySave(legacy, out var err), err);
            Check.True(store.TrySetActive("legacy", out err), err);
            File.SetLastWriteTimeUtc(store.ProfilePath("legacy"), DateTime.UtcNow.AddMinutes(1));

            var host = new ProfileTest.ProfileTestHost(settingsPath, "");
            var ui = new FullUi();
            ui.Attach(host);
            Check.True(ui.ProfileIdForTest == "legacy" && !ui.MainBarShowLabelsForTest,
                $"旧用户应先走 legacy：{ui.ProfileIdForTest}");

            ui.SwitchActiveProfileForTest("math");
            Check.True(ui.ProfileIdForTest == "math" && store.ReadActiveId() == "math");
            Check.True(File.Exists(store.ProfilePath("legacy")), "legacy.inkprofile.json 必须保留不删");
            Check.True(store.TryLoad("legacy", out var legacyAfter, out _)
                       && legacyAfter.Name == "默认（已迁移）" && legacyAfter.Preferences["custom.keep"] == "yes",
                "legacy 文件原配置保留");
            Check.True(store.TryLoad("general", out var general, out _) && general.Id == "general"
                       && general.Name == "通用"
                       && general.Preferences["custom.keep"] == "yes"
                       && general.Preferences[UiProfilePreferences.KeyPageBarPos] == "bottomCorners"
                       && general.Preferences[UiProfilePreferences.KeyAssistiveDot] == "1"
                       && general.Surfaces["mainBar"].Items.Contains(UiActionIds.ToolPen)
                       && general.Surfaces["mainBar"].Items.Contains(UiActionIds.ToolEraser)
                       && !general.Surfaces["mainBar"].Items.Contains(UiActionIds.BoardToggle),
                "切换到其它方案时应把旧用户当前配置落盘为 general");
            Check.True(store.TryLoad("math", out var math, out _)
                       && math.Surfaces["secondaryBar"].Enabled && math.Surfaces["secondaryBar"].Items.Count == 5,
                "数学方案应是独立学科模板");

            ui.SwitchActiveProfileForTest("general");
            Check.Equal("general", ui.ProfileIdForTest);
            Check.True(!ui.MainBarShowLabelsForTest, "切回通用应恢复旧用户纯图标配置");
            Check.True(host.State.PageBarPosition == PageZoomBarPosition.BottomCorners
                       && host.State.AssistiveDotOn, "切回通用应恢复旧用户翻页条位置与小白点设置");
            Check.True(host.GetPref("custom.keep") == "yes" || general.Preferences["custom.keep"] == "yes",
                "未知旧偏好不应丢失");
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { /* 清理失败不影响测试结论 */ }
        }
    }
}
