// [职责] L2 数据层自检 --profiletest：Profile 存储/active/原子写盘/旧 settings 迁移/备份/坏文件容错，以及 active.txt 驱动启动主条/副栏。
// [测试] --profiletest [目录]
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using InkEngine;
using InkUi;
using Vortice.Mathematics;

namespace InkTeach;

internal static class ProfileTest
{
    public static int Run(string[] args)
    {
        string root = args.Length > 1 && !args[1].StartsWith("--", StringComparison.Ordinal)
            ? Path.GetFullPath(args[1])
            : Path.Combine(SelfTestTemp.Root, "inkteach-profiletest");
        if (Directory.Exists(root)) Directory.Delete(root, true);
        Directory.CreateDirectory(root);

        string profilesRoot = Path.Combine(root, "profiles");
        int passed = 0, failed = 0;
        void Ok(bool cond, string name, string detail = "")
        {
            if (cond) { passed++; Console.WriteLine("PASS " + name + (detail.Length > 0 ? "  " + detail : "")); }
            else { failed++; Console.WriteLine("FAIL " + name + (detail.Length > 0 ? "  " + detail : "")); }
        }

        var store = new UiProfileStore(profilesRoot);
        Ok(store.TryEnsureInitialized(out string active, out string err), "ensure.default", active + " " + err);
        Ok(active == "default", "ensure.active.default", active);
        Ok(store.TryLoad("default", out var def, out err), "load.default", err);
        Ok(!UiProfileValidator.Validate(def, new UiLayoutContext()).HasErrors, "validate.default");
        Ok(File.Exists(store.ProfilePath("default")), "file.default.exists", store.ProfilePath("default"));

        var math = UiProfileTemplates.CreateDefault("math", "数学老师");
        Ok(store.TrySave(math, out err), "save.math", err);
        Ok(store.TrySetActive("math", out err), "active.math", err);
        var reopened = new UiProfileStore(profilesRoot);
        Ok(reopened.ReadActiveId() == "math", "active.persisted", reopened.ReadActiveId());
        Ok(reopened.TryLoad("math", out var math2, out err) && math2.Name == "数学老师", "load.math", err);
        Ok(reopened.ListProfiles().Exists(f => f.Id == "math" && f.Error == null), "list.math");
        string inside = Path.GetFullPath(reopened.ProfilePath("../evil/name"));
        string rootFull = Path.GetFullPath(reopened.Root) + Path.DirectorySeparatorChar;
        Ok(inside.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase), "id.path-safe", inside);
        Ok(Directory.GetFiles(reopened.Root, "*.tmp-*").Length == 0, "atomic.no-temp-leftovers");

        string settings = Path.Combine(root, "settings.json");
        File.WriteAllText(settings, "{\"ui\":{\"profile\":\"custom\"}}");
        var legacyStore = new UiProfileStore(Path.Combine(root, "profiles-legacy"));
        Ok(legacyStore.TryMigrateLegacy("custom", "highlighter,freeze",
            "ball,pen,freeze,highlighter,eraser,more,bogus", settings,
            out string legacyActive, out var ignored, out err), "migrate.legacy", err);
        Ok(legacyActive == "legacy", "migrate.active", legacyActive);
        string backup = settings + UiProfileStore.SettingsBackupSuffix;
        Ok(File.Exists(backup) && File.ReadAllText(backup) == "{\"ui\":{\"profile\":\"custom\"}}",
            "migrate.settings-backup", backup);
        Ok(legacyStore.TryLoad("legacy", out var legacy, out err), "migrate.load", err);
        var items = legacy.Surfaces["mainBar"].Items;
        Ok(items.Count == 4 && items[0] == UiActionIds.BarBall && items[1] == UiActionIds.ToolPen
           && items[2] == UiActionIds.ToolEraser && items[3] == UiActionIds.PanelMore,
            "migrate.items", string.Join(",", items));
        Ok(ignored.Count == 1 && ignored[0] == "bogus", "migrate.ignored", string.Join(",", ignored));

        legacy.Name = "已编辑";
        Ok(legacyStore.TrySave(legacy, out err), "migrate.edit-save", err);
        Ok(legacyStore.TryMigrateLegacy("custom", null, null, settings, out _, out _, out err),
            "migrate.idempotent", err);
        Ok(legacyStore.TryLoad("legacy", out var kept, out _) && kept.Name == "已编辑",
            "migrate.preserve-edit", kept?.Name ?? "");

        File.WriteAllText(legacyStore.ProfilePath("broken"), "not-json");
        Ok(legacyStore.ListProfiles().Exists(f => f.Id == "broken" && f.Error != null),
            "broken.list-with-error");
        Ok(!legacyStore.TryLoad("broken", out _, out err) && !string.IsNullOrEmpty(err),
            "broken.load-fails-soft", err);

        var miniStore = new UiProfileStore(Path.Combine(root, "profiles-mini"));
        Ok(miniStore.TryMigrateLegacy("mini", null, null, null, out var miniActive, out _, out err),
            "migrate.mini", err);
        Ok(miniActive == "legacy" && miniStore.TryLoad("legacy", out var mini, out _)
           && mini.Surfaces["mainBar"].Items.Count == 5, "migrate.mini.items");

        // ---- P3.3b2：active.txt 驱动启动主条/副栏；保存时保留 Profile 其它表面/偏好 ----
        RunStartupProfileTests(root, Ok);
        // ---- P4a：Profile Preferences 承载界面偏好（优先/回退/写回/legacy 守卫） ----
        RunUiPreferenceTests(root, Ok);
        // ---- P3.4c-part2：三区运行时 override（mode 切换/覆盖合并/回退/禁用/持久化） ----
        RunModeOverrideTests(root, Ok);
        // ---- S1 收尾：竖条/主栏文字/副栏纯图标/拖动后切档回锚点/mode override 还原 ----
        ProfileLayoutChecks.Run(root, Ok);
        // ---- R5 P2：新老用户分流默认界面（全新用户黄金默认 / 老用户 100% legacy）----
        RunFreshUserDefaultTests(root, Ok);

        string summary = $"profiletest: {passed} passed / {failed} failed\nroot={root}\n"
                       + $"profiles={profilesRoot}\nsettings.before={backup}\n";
        File.WriteAllText(Path.Combine(root, "profiletest-summary.txt"), summary);
        Console.WriteLine(summary.TrimEnd());
        return failed == 0 ? 0 : 1;
    }

    /// <summary>P3.3b2 运行时验证：用无窗口假宿主驱动真实 FullUi，检查 Profile 解析/主副栏/回写保留。</summary>
    private static void RunStartupProfileTests(string root, Action<bool, string, string> ok)
    {
        string runtime = Path.Combine(root, "runtime");
        string runtimeSettings = Path.Combine(runtime, "settings.json");
        Directory.CreateDirectory(runtime);
        File.WriteAllText(runtimeSettings, "{\"ui\":{}}");
        var runtimeStore = new UiProfileStore(Path.Combine(runtime, "profiles"));

        var mathProfile = UiProfileTemplates.CreateDefault("math", "数学老师");
        mathProfile.Surfaces["mainBar"].Items = new List<string>
        {
            UiActionIds.BarBall, UiActionIds.ToolPen, UiActionIds.ToolEraser, UiActionIds.PanelMore,
        };
        mathProfile.Surfaces["mainBar"].Placement.OffsetY = 11f;
        mathProfile.Surfaces["secondaryBar"].Enabled = true;
        mathProfile.Surfaces["secondaryBar"].Columns = 4;
        mathProfile.Surfaces["secondaryBar"].Items = new List<string>
        {
            UiActionIds.ToolHighlighter, UiActionIds.ToolLaser, UiActionIds.ActionUndo,
        };
        mathProfile.Surfaces["quickDisc"].Enabled = true;
        mathProfile.Surfaces["quickDisc"].Items = new List<string> { UiActionIds.ToolPen };
        mathProfile.Preferences["custom.keep"] = "yes";
        ok(runtimeStore.TrySave(mathProfile, out var err), "startup.active.save", err);
        ok(runtimeStore.TrySetActive("math", out err), "startup.active.set", err);

        var activeUi = new FullUi();
        activeUi.Attach(new ProfileTestHost(runtimeSettings, ""));
        ok(activeUi.ProfileIdForTest == "math", "startup.active.profile", activeUi.ProfileIdForTest);
        ok(activeUi.ProfileForTest == 1, "startup.active.custom", activeUi.ProfileForTest.ToString());
        ok(activeUi.VisibleCountForTest == 5, "startup.active.mainbar", activeUi.VisibleCountForTest.ToString());
        ok(activeUi.SecondaryItemCountForTest == 3, "startup.active.secondary",
            activeUi.SecondaryItemCountForTest.ToString());
        ok(activeUi.QuickDiscItemCountForTest == 1, "startup.active.quickdisc",
            activeUi.QuickDiscItemCountForTest.ToString());
        ok(runtimeStore.ReadActiveId() == "math", "startup.active.preserved", runtimeStore.ReadActiveId());
        ok(runtimeStore.TryLoad("math", out var persisted, out err), "startup.persist.load", err);
        ok(persisted != null && persisted.Id == "math" && persisted.Name == "数学老师",
            "startup.persist.id-name", persisted?.Id ?? "");
        ok(persisted != null && MathF.Abs(persisted.Surfaces["mainBar"].Placement.OffsetY - 11f) < 0.01f,
            "startup.persist.mainbar-placement",
            persisted?.Surfaces["mainBar"].Placement.OffsetY.ToString("F1") ?? "");
        ok(persisted != null && persisted.Surfaces["secondaryBar"].Enabled
           && persisted.Surfaces["secondaryBar"].Items.Count == 3
           && persisted.Surfaces["secondaryBar"].Columns == 4,
            "startup.persist.secondary", "");
        ok(persisted != null && persisted.Surfaces["quickDisc"].Enabled
           && persisted.Surfaces["quickDisc"].Items.Count == 1,
            "startup.persist.quickdisc", "");
        ok(persisted != null && persisted.Preferences.TryGetValue("custom.keep", out var keep) && keep == "yes",
            "startup.persist.preference", "");
        ok(persisted != null && persisted.Overrides.ContainsKey("ppt"), "startup.persist.overrides", "");
        ok(persisted != null && persisted.Surfaces["mainBar"].Items.Contains(UiActionIds.BarExpand),
            "startup.persist.expand", "");

        // --profile 参数有效时优先于 active.txt；不存在的 id 回退 active.txt
        var missingUi = new FullUi();
        missingUi.Attach(new ProfileTestHost(runtimeSettings, "missing"));
        ok(missingUi.ProfileIdForTest == "math", "startup.requested-missing.fallback", missingUi.ProfileIdForTest);
        ok(runtimeStore.ReadActiveId() == "math", "startup.requested-missing.active", runtimeStore.ReadActiveId());

        var chinese = UiProfileTemplates.CreateDefault("chinese", "语文老师");
        chinese.Surfaces["mainBar"].Items = new List<string>
        {
            UiActionIds.BarBall, UiActionIds.ToolHighlighter, UiActionIds.PanelMore,
        };
        chinese.Surfaces["secondaryBar"].Enabled = false;
        chinese.Surfaces["secondaryBar"].Items.Clear();
        chinese.Surfaces["quickDisc"].Enabled = false;
        chinese.Surfaces["quickDisc"].Items.Clear();
        ok(runtimeStore.TrySave(chinese, out err), "startup.requested.save", err);
        var requestedUi = new FullUi();
        requestedUi.Attach(new ProfileTestHost(runtimeSettings, "chinese"));
        ok(requestedUi.ProfileIdForTest == "chinese", "startup.requested.profile", requestedUi.ProfileIdForTest);
        ok(requestedUi.VisibleCountForTest == 4, "startup.requested.mainbar", requestedUi.VisibleCountForTest.ToString());
        ok(requestedUi.SecondaryItemCountForTest == 0, "startup.requested.secondary",
            requestedUi.SecondaryItemCountForTest.ToString());
        ok(requestedUi.QuickDiscItemCountForTest == 0, "startup.requested.quickdisc-off", "");
        ok(runtimeStore.ReadActiveId() == "chinese", "startup.requested.active", runtimeStore.ReadActiveId());

        var minimal = UiProfileTemplates.CreateMinimal("mini-teacher", "极简老师");
        ok(runtimeStore.TrySave(minimal, out err), "startup.minimal.save", err);
        ok(runtimeStore.TrySetActive("mini-teacher", out err), "startup.minimal.set", err);
        var miniUi = new FullUi();
        miniUi.Attach(new ProfileTestHost(runtimeSettings, ""));
        ok(miniUi.ProfileIdForTest == "mini-teacher" && miniUi.ProfileForTest == 0
           && miniUi.VisibleCountForTest == 5 && miniUi.SecondaryItemCountForTest == 0
           && miniUi.QuickDiscItemCountForTest == 0,
            "startup.minimal.drives-ui",
            $"{miniUi.ProfileIdForTest}/{miniUi.ProfileForTest}/{miniUi.VisibleCountForTest}/{miniUi.SecondaryItemCountForTest}");

        // 老用户无 Profile：建 legacy，旧外观（副栏不出现）不变
        string legacyRuntime = Path.Combine(root, "runtime-legacy");
        Directory.CreateDirectory(legacyRuntime);
        string legacySettings = Path.Combine(legacyRuntime, "settings.json");
        File.WriteAllText(legacySettings, "{\"ui\":{\"profile\":\"custom\",\"unpinned\":\"laser\"}}");
        var legacyHost = new ProfileTestHost(legacySettings, "");
        legacyHost.SetPref("profile", "custom");
        legacyHost.SetPref("unpinned", "laser");
        legacyHost.SetPref("cellsVersion", "7");
        var legacyUi = new FullUi();
        legacyUi.Attach(legacyHost);
        var legacyRuntimeStore = new UiProfileStore(Path.Combine(legacyRuntime, "profiles"));
        ok(legacyRuntimeStore.ReadActiveId() == "legacy", "startup.legacy.active", legacyRuntimeStore.ReadActiveId());
        ok(legacyUi.SecondaryItemCountForTest == 0, "startup.legacy.no-secondary", "");
        ok(legacyUi.QuickDiscItemCountForTest == 0, "startup.legacy.no-quickdisc", "");
        ok(legacyUi.VisibleCountForTest == 16, "startup.legacy.old-appearance",
            legacyUi.VisibleCountForTest.ToString());
        ok(File.Exists(legacySettings + UiProfileStore.SettingsBackupSuffix), "startup.legacy.backup", "");
        legacyUi.ApplyModeForTest("ppt");
        ok(legacyUi.RuntimeModeForTest == "ppt" && legacyUi.SecondaryItemCountForTest == 0
           && legacyUi.QuickDiscItemCountForTest == 0 && legacyUi.VisibleCountForTest == 16,
            "startup.legacy.mode-override-safe",
            $"{legacyUi.RuntimeModeForTest}/{legacyUi.SecondaryItemCountForTest}/"
            + $"{legacyUi.QuickDiscItemCountForTest}/{legacyUi.VisibleCountForTest}");
        legacyUi.ApplyModeForTest("");
        ok(legacyUi.VisibleCountForTest == 16, "startup.legacy.mode-base-restore", "");
    }

    /// <summary>R5 P2：全新用户黄金默认（主栏文字 / 二级栏 / 底角翻页缩放条 / 小白点）与老用户 legacy 分流。</summary>
    private static void RunFreshUserDefaultTests(string root, Action<bool, string, string> ok)
    {
        string freshDir = Path.Combine(root, "runtime-fresh-default");
        Directory.CreateDirectory(freshDir);
        string freshSettings = Path.Combine(freshDir, "settings.json");
        var freshHost = new ProfileTestHost(freshSettings, "");
        FullUi.ForceFreshDefaultForTest = true;
        try
        {
            var freshUi = new FullUi();
            freshUi.Attach(freshHost);
            var freshStore = new UiProfileStore(Path.Combine(freshDir, "profiles"));
            ok(freshUi.ProfileIdForTest == "default" && freshStore.ReadActiveId() == "default",
                "fresh.active-and-profile", $"{freshUi.ProfileIdForTest}/{freshStore.ReadActiveId()}");
            ok(File.Exists(freshStore.ProfilePath("default")), "fresh.file.default", freshStore.ProfilePath("default"));
            ok(freshStore.TryLoad("default", out var saved, out var err), "fresh.load", err);
            ok(saved != null && saved.Surfaces["mainBar"].ShowLabels, "fresh.mainbar-labels",
                saved?.Surfaces["mainBar"].ShowLabels.ToString() ?? "");
            var savedItems = saved?.Surfaces["mainBar"].Items;
            int freshNonDiv = 0, freshDiv = 0;
            if (savedItems != null)
                foreach (var id in savedItems)
                    if (UiCatalog.IsDivider(id)) freshDiv++; else freshNonDiv++;
            ok(saved != null && freshNonDiv == 11 && freshDiv == 4
               && !savedItems.Contains(UiActionIds.BarExpand)
               && savedItems.Contains(UiActionIds.BoardToggle)
               && savedItems.Contains(UiActionIds.ToolSelect)
               && savedItems.Contains(UiActionIds.PanelShapes)
               && savedItems.Contains(UiActionIds.ActionUndo)
               && savedItems.Contains(UiActionIds.PageClear)
               && savedItems.Contains(UiActionIds.ActionCapture)
               && SavedPref(saved, UiProfilePreferences.KeyCustomDividers) == "1",
                "fresh.mainbar-11-tools-4-dividers-no-expand",
                $"{savedItems?.Count ?? 0}/{freshNonDiv}/{freshDiv}");
            ok(saved != null && !saved.Surfaces["secondaryBar"].Enabled
               && saved.Surfaces["secondaryBar"].Items.Count == 0,
                "fresh.secondary-off-empty", saved?.Surfaces["secondaryBar"].Items.Count.ToString() ?? "");
            ok(saved != null && saved.Surfaces["quickDisc"].Enabled == false
               && saved.Surfaces["quickDisc"].Items.Count == 0,
                "fresh.quickdisc-off", "");
            ok(SavedPref(saved, UiProfilePreferences.KeyPageBarPos) == "bottomCorners",
                "fresh.preference-pagebar-corners", SavedPref(saved, UiProfilePreferences.KeyPageBarPos) ?? "");
            ok(SavedPref(saved, UiProfilePreferences.KeyAssistiveDot) == null,
                "fresh.preference-assistive-dot-off", SavedPref(saved, UiProfilePreferences.KeyAssistiveDot) ?? "");
            ok(SavedPref(saved, UiProfilePreferences.KeyPressure) == "0",
                "fresh.preference-pressure-off", SavedPref(saved, UiProfilePreferences.KeyPressure) ?? "");
            ok(SavedPref(saved, UiProfilePreferences.KeyTaper) == null,
                "fresh.preference-taper-default", SavedPref(saved, UiProfilePreferences.KeyTaper) ?? "");
            ok(freshUi.MainBarShowLabelsForTest && !freshUi.SecondaryAvailableForTest
               && freshUi.SecondaryItemCountForTest == 0,
                "fresh.ui-labels-secondary-runtime",
                $"{freshUi.MainBarShowLabelsForTest}/{freshUi.SecondaryItemCountForTest}");
            ok(freshHost.State.PageBarPosition == PageZoomBarPosition.BottomCorners
               && !freshHost.State.AssistiveDotOn
               && !freshHost.State.PressureOn && freshHost.State.TaperOn,
                "fresh.ui-pagebar-dot-pressure-taper-runtime",
                $"{freshHost.State.PageBarPosition}/{freshHost.State.AssistiveDotOn}/"
                + $"{freshHost.State.PressureOn}/{freshHost.State.TaperOn}");
        }
        finally
        {
            FullUi.ForceFreshDefaultForTest = false;
        }

        string legacyDir = Path.Combine(root, "runtime-fresh-legacy");
        Directory.CreateDirectory(legacyDir);
        string legacySettings = Path.Combine(legacyDir, "settings.json");
        File.WriteAllText(legacySettings, "{\"ui\":{\"profile\":\"custom\",\"unpinned\":\"laser\"}}");
        var legacyHost = new ProfileTestHost(legacySettings, "");
        legacyHost.SetPref("profile", "custom");
        legacyHost.SetPref("unpinned", "laser");
        legacyHost.SetPref("cellsVersion", "7");
        FullUi.ForceFreshDefaultForTest = true;
        try
        {
            var legacyUi = new FullUi();
            legacyUi.Attach(legacyHost);
            var legacyStore = new UiProfileStore(Path.Combine(legacyDir, "profiles"));
            ok(legacyUi.ProfileIdForTest == "legacy" && legacyStore.ReadActiveId() == "legacy",
                "fresh.existing-settings-stays-legacy",
                $"{legacyUi.ProfileIdForTest}/{legacyStore.ReadActiveId()}");
            ok(!File.Exists(legacyStore.ProfilePath("default")) && File.Exists(legacyStore.ProfilePath("legacy")),
                "fresh.existing-settings-no-default", "");
            ok(legacyUi.VisibleCountForTest == 16 && legacyUi.SecondaryItemCountForTest == 0
               && legacyUi.QuickDiscItemCountForTest == 0 && !legacyUi.MainBarShowLabelsForTest,
                "fresh.existing-settings-layout-unchanged",
                $"{legacyUi.VisibleCountForTest}/{legacyUi.SecondaryItemCountForTest}/"
                + $"{legacyUi.QuickDiscItemCountForTest}/{legacyUi.MainBarShowLabelsForTest}");
        }
        finally
        {
            FullUi.ForceFreshDefaultForTest = false;
        }
    }

    /// <summary>P3.4c-part2：真实 FullUi + 假宿主，验证三区 mode 切换解析 override、恢复基础、禁用隐藏与快照保留。</summary>
    private static void RunModeOverrideTests(string root, Action<bool, string, string> ok)
    {
        string dir = Path.Combine(root, "runtime-mode");
        Directory.CreateDirectory(dir);
        string settingsPath = Path.Combine(dir, "settings.json");
        File.WriteAllText(settingsPath, "{\"ui\":{}}");
        var store = new UiProfileStore(Path.Combine(dir, "profiles"));

        var p = UiProfileTemplates.CreateDefault("modes", "三区覆盖");
        p.Surfaces["mainBar"].Items = new List<string>
        {
            UiActionIds.BarBall, UiActionIds.ToolCursor, UiActionIds.ToolPen,
            UiActionIds.ToolEraser, UiActionIds.PanelMore,
        };
        p.Surfaces["secondaryBar"].Enabled = true;
        p.Surfaces["secondaryBar"].Items = new List<string> { UiActionIds.ToolHighlighter, UiActionIds.ToolLaser };
        p.Surfaces["quickDisc"].Enabled = true;
        p.Surfaces["quickDisc"].Items = new List<string> { UiActionIds.ToolPen, UiActionIds.ToolEraser };
        p.Preferences["custom.keep"] = "yes";
        p.Overrides["ppt"] = new Dictionary<string, UiSurfaceOverride>(StringComparer.Ordinal)
        {
            ["mainBar"] = new UiSurfaceOverride
            {
                Items = new List<string> { UiActionIds.BarBall, UiActionIds.ToolPen, UiActionIds.PanelMore },
            },
            ["secondaryBar"] = new UiSurfaceOverride
            {
                AddItems = new List<string> { UiActionIds.ActionUndo, UiActionIds.ActionRedo },
            },
            ["quickDisc"] = new UiSurfaceOverride { AddItems = new List<string> { UiActionIds.ActionRedo } },
        };
        p.Overrides["pdf"] = new Dictionary<string, UiSurfaceOverride>(StringComparer.Ordinal)
        {
            ["secondaryBar"] = new UiSurfaceOverride { Enabled = false },
            ["quickDisc"] = new UiSurfaceOverride { Enabled = false },
        };
        p.Overrides["whiteboard"] = new Dictionary<string, UiSurfaceOverride>(StringComparer.Ordinal)
        {
            ["mainBar"] = new UiSurfaceOverride
            {
                Items = new List<string> { UiActionIds.BarBall, UiActionIds.ToolEraser, UiActionIds.PanelMore },
            },
            ["secondaryBar"] = new UiSurfaceOverride { Enabled = false },
            ["quickDisc"] = new UiSurfaceOverride { Items = new List<string> { UiActionIds.ToolHighlighter } },
        };
        ok(store.TrySave(p, out var err), "mode.save", err);
        ok(store.TrySetActive("modes", out err), "mode.active", err);

        var host = new ProfileTestHost(settingsPath, "");
        var ui = new FullUi();
        ui.Attach(host);
        ok(ui.ProfileIdForTest == "modes" && ui.RuntimeModeForTest == "", "mode.initial",
            $"{ui.ProfileIdForTest}/{ui.RuntimeModeForTest}");
        ok(string.Join(",", ui.SecondaryItemsForTest) == "tool.highlighter,tool.laser"
           && string.Join(",", ui.QuickDiscItemsForTest) == "tool.pen,tool.eraser"
           && ui.VisibleCountForTest == 5,
            "mode.base.surfaces",
            $"{string.Join("|", ui.SecondaryItemsForTest)} / {string.Join("|", ui.QuickDiscItemsForTest)} / {ui.VisibleCountForTest}");

        // 先在基础态开始后立刻查一次持久化快照（之后对比 override 态 SavePrefs 是否动它）
        var savedStore = new UiProfileStore(Path.Combine(dir, "profiles"));
        ok(savedStore.TryLoad("modes", out var baseline, out err), "mode.baseline.load", err);
        string baselineMain = baseline == null ? "" : string.Join(",", baseline.Surfaces["mainBar"].Items);

        host.State = host.State with { PptMode = true, DocOpen = true };
        ui.OnStateChanged(host.State);
        ok(ui.RuntimeModeForTest == "ppt", "mode.state.ppt-wins-over-doc", ui.RuntimeModeForTest);
        ok(string.Join(",", ui.SecondaryItemsForTest) == "tool.highlighter,tool.laser,action.undo,action.redo",
            "mode.ppt.secondary-additems", string.Join("|", ui.SecondaryItemsForTest));
        ok(string.Join(",", ui.QuickDiscItemsForTest) == "tool.pen,tool.eraser,action.redo",
            "mode.ppt.quickdisc-additems", string.Join("|", ui.QuickDiscItemsForTest));
        ok(ui.VisibleCountForTest == 4 && ui.OrderKeyAtForTest(1) == "pen",
            "mode.ppt.mainbar-items-order", $"{ui.VisibleCountForTest}/{ui.OrderKeyAtForTest(1)}");

        // override 态触发 SavePrefs（真实设置行：深色主题 -> SavePrefs）：基础 mainBar/override/偏好/active 必须保留
        ui.ActivateRowByLabelForTest("深色主题");
        ok(savedStore.TryLoad("modes", out var afterSave, out err), "mode.save-during-override.load", err);
        string afterMain = afterSave == null ? "" : string.Join(",", afterSave.Surfaces["mainBar"].Items);
        ok(afterMain == baselineMain, "mode.save-during-override.mainbar-kept", afterMain);
        ok(afterSave != null && afterSave.Overrides.ContainsKey("ppt")
           && afterSave.Overrides["ppt"].ContainsKey("mainBar")
           && afterSave.Overrides["ppt"]["secondaryBar"].AddItems.Count == 2
           && afterSave.Preferences.TryGetValue("custom.keep", out var keep) && keep == "yes",
            "mode.save-during-override.overrides-prefs-kept", "");
        ok(savedStore.ReadActiveId() == "modes", "mode.save-during-override.active-kept", savedStore.ReadActiveId());
        ok(ui.RuntimeModeForTest == "ppt" && string.Join(",", ui.SecondaryItemsForTest)
            == "tool.highlighter,tool.laser,action.undo,action.redo",
            "mode.save-during-override.runtime-kept", "");

        ui.ApplyModeForTest("");
        ok(ui.RuntimeModeForTest == "" && ui.VisibleCountForTest == 5 && ui.OrderKeyAtForTest(1) == "cursor"
           && string.Join(",", ui.SecondaryItemsForTest) == "tool.highlighter,tool.laser"
           && string.Join(",", ui.QuickDiscItemsForTest) == "tool.pen,tool.eraser",
            "mode.ppt.back-to-base-restores",
            $"{ui.VisibleCountForTest}/{ui.OrderKeyAtForTest(1)}/{string.Join("|", ui.SecondaryItemsForTest)}");
        RunModeOverrideTransitionsTests(dir, settingsPath, ui, host, ok);
    }

    /// <summary>P3.4c-part2 续：禁用/整份替换/未知 mode/OnStateChanged 优先级/启动即 ppt。</summary>
    private static void RunModeOverrideTransitionsTests(string dir, string settingsPath, FullUi ui,
        ProfileTestHost host, Action<bool, string, string> ok)
    {
        // 禁用 override：隐藏并关闭已打开的副栏
        ui.OpenSecondaryForTest();
        ok(ui.SecondaryOpenForTest && ui.SecondaryAvailableForTest, "mode.pdf.secondary-open-before", "");
        ui.ApplyModeForTest("pdf");
        ok(ui.RuntimeModeForTest == "pdf" && ui.SecondaryItemCountForTest == 0
           && !ui.SecondaryAvailableForTest && !ui.SecondaryOpenForTest,
            "mode.pdf.secondary-disabled-hides", $"{ui.SecondaryItemCountForTest}/{ui.SecondaryOpenForTest}");
        ok(ui.QuickDiscItemCountForTest == 0 && !ui.QuickDiscAvailableForTest,
            "mode.pdf.quickdisc-disabled-hides", ui.QuickDiscItemCountForTest.ToString());

        // 白板 override：quickDisc 整份替换、副栏禁用、主条另一套 items
        ui.ApplyModeForTest("whiteboard");
        ok(ui.RuntimeModeForTest == "whiteboard" && ui.SecondaryItemCountForTest == 0
           && string.Join(",", ui.QuickDiscItemsForTest) == "tool.highlighter"
           && ui.VisibleCountForTest == 4 && ui.OrderKeyAtForTest(1) == "eraser",
            "mode.whiteboard.override",
            $"{ui.VisibleCountForTest}/{ui.OrderKeyAtForTest(1)}/{string.Join("|", ui.QuickDiscItemsForTest)}");

        // 未知/非法 mode 安全回退 base
        ui.ApplyModeForTest("not-a-mode");
        ok(ui.RuntimeModeForTest == "" && ui.VisibleCountForTest == 5
           && string.Join(",", ui.SecondaryItemsForTest) == "tool.highlighter,tool.laser"
           && string.Join(",", ui.QuickDiscItemsForTest) == "tool.pen,tool.eraser",
            "mode.unknown-fallback-base", ui.RuntimeModeForTest);

        // OnStateChanged 优先级：三 flag 同真 -> 白板；PPT+文档 -> PPT；仅文档 -> PDF；全灭 -> base
        host.State = host.State with { Board = true, PptMode = true, DocOpen = true };
        ui.OnStateChanged(host.State);
        ok(ui.RuntimeModeForTest == "whiteboard" && ui.VisibleCountForTest == 4
           && ui.OrderKeyAtForTest(1) == "eraser", "mode.state.board-precedence", ui.RuntimeModeForTest);
        host.State = host.State with { Board = false, PptMode = true, DocOpen = true };
        ui.OnStateChanged(host.State);
        ok(ui.RuntimeModeForTest == "ppt" && ui.SecondaryItemCountForTest == 4
           && ui.VisibleCountForTest == 4 && ui.OrderKeyAtForTest(1) == "pen",
            "mode.state.ppt-after-board", ui.RuntimeModeForTest);
        host.State = host.State with { PptMode = false, DocOpen = true };
        ui.OnStateChanged(host.State);
        ok(ui.RuntimeModeForTest == "pdf" && ui.SecondaryItemCountForTest == 0
           && ui.QuickDiscItemCountForTest == 0, "mode.state.pdf-disabled", ui.RuntimeModeForTest);
        host.State = host.State with { DocOpen = false };
        ui.OnStateChanged(host.State);
        ok(ui.RuntimeModeForTest == "" && ui.VisibleCountForTest == 5
           && ui.SecondaryItemCountForTest == 2 && ui.QuickDiscItemCountForTest == 2,
            "mode.state.base-restored", $"{ui.VisibleCountForTest}/{ui.SecondaryItemCountForTest}");

        // 启动时状态已带 PptMode：Attach 直接按 ppt 解析
        var host2 = new ProfileTestHost(settingsPath, "");
        host2.State = host2.State with { PptMode = true };
        var ui2 = new FullUi();
        ui2.Attach(host2);
        ok(ui2.RuntimeModeForTest == "ppt" && ui2.SecondaryItemCountForTest == 4
           && ui2.QuickDiscItemCountForTest == 3 && ui2.VisibleCountForTest == 4,
            "mode.attach-with-ppt-state",
            $"{ui2.RuntimeModeForTest}/{ui2.SecondaryItemCountForTest}/{ui2.QuickDiscItemCountForTest}");
    }

    /// <summary>P4a：Profile ui.* 偏好优先于旧 settings、缺键回退、SavePrefs 双写与 legacy 守卫。</summary>
    private static void RunUiPreferenceTests(string root, Action<bool, string, string> ok)
    {
        RunProfileUiPreferencesTests(root, ok);
        RunFallbackUiPreferencesTests(root, ok);
        RunLegacyUiPreferencesTests(root, ok);
        RunLegacyUiMtimeTests(root, ok);
    }

    private static List<string> LegacyFullMainBarItems()
    {
        var items = new List<string>();
        foreach (var key in UiCatalog.LegacyMainBarOrder)
            if (UiCatalog.MapLegacyKey(key) is string id) items.Add(id);
        return items;
    }

    private static string SavedPref(UiProfile p, string key)
        => p?.Preferences != null && p.Preferences.TryGetValue(key, out var v) ? v : null;

    private static void SetOldUiPrefs(ProfileTestHost host)
    {
        host.SetPref("dark", "0");
        host.SetPref("hide", "0");
        host.SetPref("boardPattern", "1");
        host.SetPref("boardStep", "30");
        host.SetPref("boardOpacity", "0.80");
        host.SetPref("coordGrid", "0");
        host.SetPref("dwellShape", "1");
        host.SetPref("pressure", "1");
        host.SetPref("taper", "1");
        host.SetPref("predict2", "0");
        host.SetPref("pageEdge", "1");
    }

    private static void RunProfileUiPreferencesTests(string root, Action<bool, string, string> ok)
    {
        string dir = Path.Combine(root, "runtime-ui-profile");
        Directory.CreateDirectory(dir);
        string settingsPath = Path.Combine(dir, "settings.json");
        File.WriteAllText(settingsPath, "{\"ui\":{}}");
        var store = new UiProfileStore(Path.Combine(dir, "profiles"));

        var p = UiProfileTemplates.CreateDefault("ui-profile", "界面偏好");
        p.Surfaces["mainBar"].Items = LegacyFullMainBarItems();
        p.Surfaces["secondaryBar"].Enabled = false;
        p.Surfaces["secondaryBar"].Items.Clear();
        p.Surfaces["quickDisc"].Enabled = false;
        p.Surfaces["quickDisc"].Items.Clear();
        p.Preferences["custom.keep"] = "yes";
        p.Preferences["gestures.mode"] = "single";
        p.Preferences["gestures.palmErase"] = "0";
        p.Preferences["input.wheel.ppt"] = "scroll";
        p.Preferences["gestures.twoFingerHorizontal"] = "0";
        p.Preferences[UiProfilePreferences.KeyDark] = "1";
        p.Preferences[UiProfilePreferences.KeyHide] = "1";
        p.Preferences[UiProfilePreferences.KeyBoardPattern] = "2";
        p.Preferences[UiProfilePreferences.KeyBoardStep] = "64";
        p.Preferences[UiProfilePreferences.KeyBoardOpacity] = "0.50";
        p.Preferences[UiProfilePreferences.KeyCoordGrid] = "1";
        p.Preferences[UiProfilePreferences.KeyDwellShape] = "0";
        p.Preferences[UiProfilePreferences.KeyPressure] = "0";
        p.Preferences[UiProfilePreferences.KeyTaper] = "0";
        p.Preferences[UiProfilePreferences.KeyPredict2] = "1";
        p.Preferences[UiProfilePreferences.KeyPageEdge] = "0";
        ok(store.TrySave(p, out var err) && store.TrySetActive("ui-profile", out err),
            "ui-profile.save-active", err);

        var host = new ProfileTestHost(settingsPath, "");
        SetOldUiPrefs(host);
        var ui = new FullUi();
        ui.Attach(host);
        ok(ui.ProfileIdForTest == "ui-profile" && ui.DarkForTest && ui.HideEnabledForTest,
            "ui-profile.loaded", $"{ui.ProfileIdForTest}/{ui.DarkForTest}/{ui.HideEnabledForTest}");
        ok(host.State.BoardPattern == 2 && MathF.Abs(host.State.BoardPatternStep - 64f) < 0.5f
           && MathF.Abs(host.State.BoardOpacity - 0.5f) < 0.01f && host.State.CoordGridDefault
           && !host.State.DwellShapeOn && !host.State.PressureOn && !host.State.TaperOn
           && host.State.PredictTailOn && !host.State.PageEdgeOn,
            "ui-profile.applies-to-engine",
            $"pat={host.State.BoardPattern}/{host.State.BoardPatternStep}/{host.State.BoardOpacity}/"
            + $"grid={host.State.CoordGridDefault}/dwell={host.State.DwellShapeOn}/"
            + $"pressure={host.State.PressureOn}/taper={host.State.TaperOn}/"
            + $"predict={host.State.PredictTailOn}/edge={host.State.PageEdgeOn}");
        ok(host.CallArgs.ContainsKey("SetBoardPattern") && host.CallArgs.ContainsKey("SetBoardOpacity")
           && host.CallArgs.ContainsKey("SetCoordGridDefault") && host.CallArgs.ContainsKey("SetDwellShape")
           && host.CallArgs.ContainsKey("SetPageEdge") && host.CallArgs.ContainsKey("SetPressure")
           && host.CallArgs.ContainsKey("SetTaper") && host.CallArgs.ContainsKey("SetPredict"),
            "ui-profile.push-commands", string.Join(",", host.CallArgs.Keys));

        ok(ui.ActivateRowByLabelForTest("深色主题") && !ui.DarkForTest,
            "ui-profile.toggle-dark", $"dark={ui.DarkForTest}");
        var savedStore = new UiProfileStore(Path.Combine(dir, "profiles"));
        ok(savedStore.TryLoad("ui-profile", out var after, out err), "ui-profile.reload", err);
        ok(SavedPref(after, UiProfilePreferences.KeyDark) == null
           && SavedPref(after, UiProfilePreferences.KeyHide) == "1"
           && SavedPref(after, UiProfilePreferences.KeyBoardPattern) == "2"
           && SavedPref(after, UiProfilePreferences.KeyBoardStep) == "64"
           && SavedPref(after, UiProfilePreferences.KeyBoardOpacity) == "0.50"
           && SavedPref(after, UiProfilePreferences.KeyCoordGrid) == "1"
           && SavedPref(after, UiProfilePreferences.KeyDwellShape) == "0"
           && SavedPref(after, UiProfilePreferences.KeyPressure) == "0"
           && SavedPref(after, UiProfilePreferences.KeyTaper) == "0"
           && SavedPref(after, UiProfilePreferences.KeyPredict2) == "1"
           && SavedPref(after, UiProfilePreferences.KeyPageEdge) == "0",
            "ui-profile.save-writes-preferences", "");
        ok(SavedPref(after, "custom.keep") == "yes" && SavedPref(after, "gestures.mode") == "single"
           && SavedPref(after, "gestures.palmErase") == "0"
           && SavedPref(after, "input.wheel.ppt") == "scroll"
           && SavedPref(after, "gestures.twoFingerHorizontal") == "0"
           && after.Overrides.ContainsKey("ppt") && after.Overrides.ContainsKey("pdf")
           && after.Overrides.ContainsKey("whiteboard")
           && string.Join(",", after.Surfaces["mainBar"].Items) == string.Join(",", LegacyFullMainBarItems()),
            "ui-profile.preserves-unknown-gestures-overrides", "");
        ok(host.GetPref("dark") == null && host.GetPref("hide") == "1"
           && host.GetPref("boardPattern") == "2" && host.GetPref("boardStep") == "64"
           && host.GetPref("boardOpacity") == "0.50" && host.GetPref("coordGrid") == "1"
           && host.GetPref("dwellShape") == "0" && host.GetPref("pressure") == "0"
           && host.GetPref("taper") == "0" && host.GetPref("predict2") == "1"
           && host.GetPref("pageEdge") == "0",
            "ui-profile.legacy-dualwrite", "");
    }

    private static void RunFallbackUiPreferencesTests(string root, Action<bool, string, string> ok)
    {
        string dir = Path.Combine(root, "runtime-ui-fallback");
        Directory.CreateDirectory(dir);
        string settingsPath = Path.Combine(dir, "settings.json");
        File.WriteAllText(settingsPath, "{\"ui\":{}}");
        var store = new UiProfileStore(Path.Combine(dir, "profiles"));

        var p = UiProfileTemplates.CreateDefault("ui-fallback", "回退");
        p.Surfaces["mainBar"].Items = LegacyFullMainBarItems();
        p.Preferences["custom.keep"] = "yes";
        p.Preferences[UiProfilePreferences.KeyBoardPattern] = "3";  // 只覆盖一项，其余应回退旧 prefs
        ok(store.TrySave(p, out var err) && store.TrySetActive("ui-fallback", out err),
            "ui-fallback.save-active", err);

        var host = new ProfileTestHost(settingsPath, "");
        SetOldUiPrefs(host);
        host.SetPref("dark", "1");
        var ui = new FullUi();
        ui.Attach(host);
        ok(ui.ProfileIdForTest == "ui-fallback" && ui.DarkForTest && !ui.HideEnabledForTest,
            "ui-fallback.loaded", $"{ui.ProfileIdForTest}/{ui.DarkForTest}/{ui.HideEnabledForTest}");
        ok(host.State.BoardPattern == 3 && MathF.Abs(host.State.BoardPatternStep - 30f) < 0.5f
           && MathF.Abs(host.State.BoardOpacity - 0.8f) < 0.01f && !host.State.CoordGridDefault
           && host.State.DwellShapeOn && host.State.PressureOn && host.State.TaperOn
           && !host.State.PredictTailOn && host.State.PageEdgeOn,
            "ui-fallback.partial-profile-old-prefs-fallback",
            $"pat={host.State.BoardPattern}/{host.State.BoardPatternStep}/{host.State.BoardOpacity}/"
            + $"grid={host.State.CoordGridDefault}/dwell={host.State.DwellShapeOn}/"
            + $"pressure={host.State.PressureOn}/taper={host.State.TaperOn}/"
            + $"predict={host.State.PredictTailOn}/edge={host.State.PageEdgeOn}");

        ok(ui.ActivateRowByLabelForTest("深色主题"), "ui-fallback.toggle-dark", "");
        var savedStore = new UiProfileStore(Path.Combine(dir, "profiles"));
        ok(savedStore.TryLoad("ui-fallback", out var after, out err), "ui-fallback.reload", err);
        ok(SavedPref(after, UiProfilePreferences.KeyDark) == null
           && SavedPref(after, UiProfilePreferences.KeyHide) == null
           && SavedPref(after, UiProfilePreferences.KeyBoardPattern) == "3"
           && SavedPref(after, UiProfilePreferences.KeyBoardStep) == "30"
           && SavedPref(after, UiProfilePreferences.KeyBoardOpacity) == "0.80"
           && SavedPref(after, UiProfilePreferences.KeyCoordGrid) == null
           && SavedPref(after, UiProfilePreferences.KeyDwellShape) == null
           && SavedPref(after, UiProfilePreferences.KeyPressure) == null
           && SavedPref(after, UiProfilePreferences.KeyTaper) == null
           && SavedPref(after, UiProfilePreferences.KeyPredict2) == null
           && SavedPref(after, UiProfilePreferences.KeyPageEdge) == null
           && SavedPref(after, "custom.keep") == "yes",
            "ui-fallback.save-writes-fallback-values", "");
        ok(host.GetPref("boardPattern") == "3" && host.GetPref("boardStep") == "30"
           && host.GetPref("boardOpacity") == "0.80" && host.GetPref("dark") == null,
            "ui-fallback.legacy-dualwrite", "");
    }

    private static void RunLegacyUiPreferencesTests(string root, Action<bool, string, string> ok)
    {
        string dir = Path.Combine(root, "runtime-ui-legacy");
        Directory.CreateDirectory(dir);
        string settingsPath = Path.Combine(dir, "settings.json");
        File.WriteAllText(settingsPath, "{\"ui\":{}}");
        var host = new ProfileTestHost(settingsPath, "");
        host.SetPref("profile", "custom");
        host.SetPref("unpinned", "laser");
        host.SetPref("cellsVersion", "7");
        host.SetPref("dark", "1");
        host.SetPref("hide", "1");
        host.SetPref("boardPattern", "1");
        host.SetPref("boardStep", "64");
        host.SetPref("boardOpacity", "0.50");
        host.SetPref("coordGrid", "1");
        host.SetPref("dwellShape", "0");
        host.SetPref("pressure", "0");
        host.SetPref("taper", "0");
        host.SetPref("predict2", "1");
        host.SetPref("pageEdge", "0");
        var ui = new FullUi();
        ui.Attach(host);
        var store = new UiProfileStore(Path.Combine(dir, "profiles"));
        ok(store.ReadActiveId() == "legacy" && ui.ProfileIdForTest == "legacy"
           && ui.VisibleCountForTest == 16 && ui.SecondaryItemCountForTest == 0
           && ui.QuickDiscItemCountForTest == 0,
            "ui-legacy.appearance-unchanged",
            $"{ui.ProfileIdForTest}/{ui.VisibleCountForTest}/{ui.SecondaryItemCountForTest}/"
            + $"{ui.QuickDiscItemCountForTest}");
        ok(ui.DarkForTest && ui.HideEnabledForTest && host.State.BoardPattern == 1
           && MathF.Abs(host.State.BoardPatternStep - 64f) < 0.5f
           && MathF.Abs(host.State.BoardOpacity - 0.5f) < 0.01f && host.State.CoordGridDefault
           && !host.State.DwellShapeOn && !host.State.PressureOn && !host.State.TaperOn
           && host.State.PredictTailOn && !host.State.PageEdgeOn,
            "ui-legacy.migrates-old-prefs", "");
        ok(store.TryLoad("legacy", out var persisted, out var err), "ui-legacy.load", err);
        ok(SavedPref(persisted, UiProfilePreferences.KeyDark) == "1"
           && SavedPref(persisted, UiProfilePreferences.KeyHide) == "1"
           && SavedPref(persisted, UiProfilePreferences.KeyBoardPattern) == "1"
           && SavedPref(persisted, UiProfilePreferences.KeyBoardStep) == "64"
           && SavedPref(persisted, UiProfilePreferences.KeyBoardOpacity) == "0.50"
           && SavedPref(persisted, UiProfilePreferences.KeyCoordGrid) == "1"
           && SavedPref(persisted, UiProfilePreferences.KeyDwellShape) == "0"
           && SavedPref(persisted, UiProfilePreferences.KeyPressure) == "0"
           && SavedPref(persisted, UiProfilePreferences.KeyTaper) == "0"
           && SavedPref(persisted, UiProfilePreferences.KeyPredict2) == "1"
           && SavedPref(persisted, UiProfilePreferences.KeyPageEdge) == "0"
           && SavedPref(persisted, "gestures.mode") == "gestures",
            "ui-legacy.profile-preferences-migrated", "");
        ok(File.Exists(settingsPath + UiProfileStore.SettingsBackupSuffix), "ui-legacy.backup", "");
    }

    private static void RunLegacyUiMtimeTests(string root, Action<bool, string, string> ok)
    {
        string dir = Path.Combine(root, "runtime-ui-legacy-mtime");
        Directory.CreateDirectory(dir);
        string settingsPath = Path.Combine(dir, "settings.json");
        File.WriteAllText(settingsPath, "{\"ui\":{}}");
        var store = new UiProfileStore(Path.Combine(dir, "profiles"));
        var legacy = UiProfileMigration.MigrateLegacy(null, null, null, out _);
        legacy.Name = "旧配置";
        legacy.Preferences["custom.keep"] = "yes";
        legacy.Preferences[UiProfilePreferences.KeyDark] = "1";
        legacy.Preferences[UiProfilePreferences.KeyHide] = "1";
        legacy.Preferences[UiProfilePreferences.KeyBoardPattern] = "2";
        legacy.Preferences[UiProfilePreferences.KeyBoardStep] = "64";
        legacy.Preferences[UiProfilePreferences.KeyBoardOpacity] = "0.50";
        legacy.Preferences[UiProfilePreferences.KeyCoordGrid] = "1";
        legacy.Preferences[UiProfilePreferences.KeyDwellShape] = "0";
        legacy.Preferences[UiProfilePreferences.KeyPressure] = "0";
        legacy.Preferences[UiProfilePreferences.KeyTaper] = "0";
        legacy.Preferences[UiProfilePreferences.KeyPredict2] = "1";
        legacy.Preferences[UiProfilePreferences.KeyPageEdge] = "0";
        ok(store.TrySave(legacy, out var err) && store.TrySetActive("legacy", out err),
            "ui-legacy-mtime.save-active", err);
        string profilePath = store.ProfilePath("legacy");
        File.SetLastWriteTimeUtc(profilePath, DateTime.UtcNow.AddMinutes(-5));
        File.WriteAllText(settingsPath, "{\"ui\":{}}");

        var host = new ProfileTestHost(settingsPath, "");
        host.SetPref("boardPattern", "1");
        host.SetPref("boardStep", "30");
        host.SetPref("boardOpacity", "0.80");
        var ui = new FullUi();
        ui.Attach(host);
        ok(ui.ProfileIdForTest == "legacy" && !ui.DarkForTest && !ui.HideEnabledForTest,
            "ui-legacy-mtime.old-prefs-win", $"{ui.ProfileIdForTest}/{ui.DarkForTest}/{ui.HideEnabledForTest}");
        ok(host.State.BoardPattern == 1 && MathF.Abs(host.State.BoardPatternStep - 30f) < 0.5f
           && MathF.Abs(host.State.BoardOpacity - 0.8f) < 0.01f && !host.State.CoordGridDefault
           && host.State.DwellShapeOn && host.State.PressureOn && host.State.TaperOn
           && !host.State.PredictTailOn && host.State.PageEdgeOn,
            "ui-legacy-mtime.old-prefs-applied",
            $"pat={host.State.BoardPattern}/{host.State.BoardPatternStep}/{host.State.BoardOpacity}/"
            + $"grid={host.State.CoordGridDefault}/dwell={host.State.DwellShapeOn}/"
            + $"pressure={host.State.PressureOn}/predict={host.State.PredictTailOn}/edge={host.State.PageEdgeOn}");
        ok(store.TryLoad("legacy", out var after, out err), "ui-legacy-mtime.reload", err);
        ok(SavedPref(after, UiProfilePreferences.KeyDark) == null
           && SavedPref(after, UiProfilePreferences.KeyHide) == null
           && SavedPref(after, UiProfilePreferences.KeyBoardPattern) == "1"
           && SavedPref(after, UiProfilePreferences.KeyBoardStep) == "30"
           && SavedPref(after, UiProfilePreferences.KeyBoardOpacity) == "0.80"
           && SavedPref(after, UiProfilePreferences.KeyCoordGrid) == null
           && SavedPref(after, UiProfilePreferences.KeyDwellShape) == null
           && SavedPref(after, UiProfilePreferences.KeyPressure) == null
           && SavedPref(after, UiProfilePreferences.KeyTaper) == null
           && SavedPref(after, UiProfilePreferences.KeyPredict2) == null
           && SavedPref(after, UiProfilePreferences.KeyPageEdge) == null
           && SavedPref(after, "custom.keep") == "yes",
            "ui-legacy-mtime.profile-refreshed", "");
    }

    /// <summary>无窗口假宿主：FullUi 只读偏好/状态与 SettingsPath/RequestedProfileId，不碰 D2D。</summary>
    internal sealed class ProfileTestHost : IUiHost
    {
        private readonly Dictionary<string, string> _prefs = new(StringComparer.Ordinal);
        private readonly RectF _screen = new() { MinX = 0, MinY = 0, MaxX = 1280, MaxY = 800 };

        public ProfileTestHost(string settingsPath, string requestedProfileId)
        {
            SettingsPath = settingsPath ?? "";
            RequestedProfileId = requestedProfileId ?? "";
            Commands = DispatchProxy.Create<IEngineCommands, RecordingCommands>();
            ((RecordingCommands)Commands).Host = this;
        }

        private float _uiScale = 1f;

        public Dictionary<string, string> CallArgs { get; } = new(StringComparer.Ordinal);
        public IEngineCommands Commands { get; }
        public UiState State { get; set; } = new()
        {
            WindowOpacity = 1f, PressureOn = true, TaperOn = true,
            DwellShapeOn = true, PageEdgeOn = true, PageBarEnabled = true, ZoomBarEnabled = true,
            // 和产品的默认值保持一致（2026-12-20）：置顶、呼出盘总开关都是默认开。
            CanvasTopmostOn = true, RadialPaletteOn = true,
        };
        public RectF Screen => _screen;
        public RectF WorkArea => _screen;
        public float DpiScale => 1f;
        public float UiScale => _uiScale;
        public bool UiScaleFromArg { get; set; }
        public bool IsReattach => false;
        public Vortice.DirectWrite.IDWriteFactory TextFactory => null;
        public Vortice.Direct2D1.ID2D1Factory1 PathFactory => null;
        public double NowMs => 0;
        public int DocumentVersion => 0;
        public string SettingsPath { get; }
        public string RequestedProfileId { get; }
        public void InvalidateUi() { }
        public string GetPref(string key) => _prefs.TryGetValue(key, out var v) ? v : null;
        public void SetPref(string key, string value)
        {
            if (value == null) _prefs.Remove(key);
            else _prefs[key] = value;
        }
        public string KeyText(KeyAction action) => null;
        public void SetFloatingTheme(UiTheme theme) { }

        public void RecordCall(string name, string joined, object[] args)
        {
            CallArgs[name] = joined;
            var st = State;
            switch (name)
            {
                case "SetBoardPattern":
                    State = st with { BoardPattern = (int)args[0], BoardPatternStep = (float)args[1] };
                    break;
                case "SetBoardOpacity": State = st with { BoardOpacity = (float)args[0] }; break;
                case "SetCoordGridDefault": State = st with { CoordGridDefault = (bool)args[0] }; break;
                case "SetDwellShape": State = st with { DwellShapeOn = (bool)args[0] }; break;
                case "SetPressure": State = st with { PressureOn = (bool)args[0] }; break;
                case "SetTaper": State = st with { TaperOn = (bool)args[0] }; break;
                case "SetPredict": State = st with { PredictTailOn = (bool)args[0] }; break;
                case "SetPageEdge": State = st with { PageEdgeOn = (bool)args[0] }; break;
                case "SetPageBarEnabled": State = st with { PageBarEnabled = (bool)args[0] }; break;
                case "SetZoomBarEnabled": State = st with { ZoomBarEnabled = (bool)args[0] }; break;
                case "SetBarOn" when (BarKind)args[0] == BarKind.Page: State = st with { PageBarEnabled = (bool)args[2] }; break;
                case "SetBarOn" when (BarKind)args[0] == BarKind.Zoom: State = st with { ZoomBarEnabled = (bool)args[2] }; break;
                case "SetWindowOpacity":
                    State = st with { WindowOpacity = WindowOpacityPresets.Snap((float)args[0]) }; break;
                case "SetUiScale": _uiScale = UiScalePresets.Snap((float)args[0]); break;
                case "SetBarIdleMode": State = st with { BarIdleMode = (BarIdleMode)args[0] }; break;
                                case "SetArrowActionMode": State = st with { ArrowAction = (ArrowActionMode)args[0] }; break;
                case "SetPageBarPosition": State = st with { PageBarPosition = (PageZoomBarPosition)args[0] }; break;
                case "SetAssistiveDot": State = st with { AssistiveDotOn = (bool)args[0] }; break;
                case "SetRadialPaletteEnabled": State = st with { RadialPaletteOn = (bool)args[0] }; break;
                case "SetRadialSector":
                {
                    var secs = RadialCatalog.ParseSectors(st.RadialSectorsRaw);
                    int idx = (int)args[0];
                    if (idx >= 0 && idx < secs.Length) secs[idx] = args[1] as string;
                    State = st with { RadialSectorsRaw = RadialCatalog.SerializeSectors(secs) };
                    break;
                }
                case "ResetRadialSectors": State = st with { RadialSectorsRaw = null }; break;
            }
        }

        private class RecordingCommands : DispatchProxy
        {
            public ProfileTestHost Host;

            protected override object Invoke(MethodInfo targetMethod, object[] args)
            {
                string joined = string.Join(":", Array.ConvertAll(args ?? Array.Empty<object>(),
                    a => a == null ? "" : Convert.ToString(a, System.Globalization.CultureInfo.InvariantCulture)));
                Host?.RecordCall(targetMethod.Name, joined, args);
                var rt = targetMethod.ReturnType;
                if (rt == typeof(void)) return null;
                if (rt == typeof(bool)) return false;
                if (rt == typeof(int)) return 0;
                if (rt == typeof(float)) return 0f;
                if (rt == typeof(double)) return 0d;
                if (rt == typeof(string)) return null;
                return rt.IsValueType ? Activator.CreateInstance(rt) : null;
            }
        }
    }
}
