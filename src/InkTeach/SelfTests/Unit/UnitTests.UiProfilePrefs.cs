// [职责] P4a 界面 Profile 偏好映射 L1 单测：ui.* 键名、旧 prefs 回退/默认、优先级与写回保留。
// [测试] --unittest UiProfile
using System.Collections.Generic;
using InkEngine;
using InkUi;

namespace InkTeach;

internal static class UnitTestsUiProfilePrefs
{
    [UnitTest]
    internal static void UiProfilePreferences_KeysAndLegacyFallbackDefaults()
    {
        // 稳定键名固定为 ui.*（与规格 P4a 对齐）
        Check.Equal("ui.dark", UiProfilePreferences.KeyDark);
        Check.Equal("ui.hide", UiProfilePreferences.KeyHide);
        Check.Equal("ui.boardPattern", UiProfilePreferences.KeyBoardPattern);
        Check.Equal("ui.boardStep", UiProfilePreferences.KeyBoardStep);
        Check.Equal("ui.boardOpacity", UiProfilePreferences.KeyBoardOpacity);
        Check.Equal("ui.coordGrid", UiProfilePreferences.KeyCoordGrid);
        Check.Equal("ui.dwellShape", UiProfilePreferences.KeyDwellShape);
        Check.Equal("ui.pressure", UiProfilePreferences.KeyPressure);
        Check.Equal("ui.taper", UiProfilePreferences.KeyTaper);
        Check.Equal("ui.predict2", UiProfilePreferences.KeyPredict2);
        Check.Equal("ui.pageEdge", UiProfilePreferences.KeyPageEdge);
        Check.Equal("ui.uiscale", UiProfilePreferences.KeyUiScale);
        Check.Equal("ui.windowOpacity", UiProfilePreferences.KeyWindowOpacity);
        Check.Equal("ui.lang", UiProfilePreferences.KeyLang);
        Check.Equal("ui.barOnlyPpt", UiProfilePreferences.KeyBarOnlyPpt);
        Check.Equal("ui.clearOnArrow", UiProfilePreferences.KeyClearOnArrow);

        // 旧 settings 缺省值必须与旧 LoadPrefs 默认完全一致
        var def = UiProfilePreferences.ReadLegacy(null);
        Check.True(!def.Dark && !def.Hide && def.BoardPattern == 0 && !def.CoordGrid,
            "缺省 dark/hide/boardPattern/coordGrid 必须是关");
        Check.Near(40f, def.BoardStep);
        Check.Near(1f, def.BoardOpacity);
        Check.True(def.DwellShape && def.Pressure && def.Taper && def.PageEdge,
            "缺省 dwellShape/pressure/taper/pageEdge 必须开");
        Check.True(!def.Predict2, "缺省 predict2 必须关");
        Check.Near(1f, def.UiScale);
        Check.Near(1f, def.WindowOpacity);
        Check.True(def.Lang == null && def.BarOnlyPpt == null, "缺省 lang/barOnlyPpt 必须为空");
        Check.True(def.ArrowAction == ArrowActionMode.HideInk, "缺省箭头行为 = 隐藏墨迹（不是清屏）");
        Check.True(def.CanvasTopmost, "缺省 canvasTopmost 必须开（2026-12-20 起）");

        // 旧 prefs 精确解析（"1"/"0"/数值；非法数字回默认）
        var legacy = new Dictionary<string, string>
        {
            ["dark"] = "1", ["hide"] = "1", ["boardPattern"] = "2", ["boardStep"] = "64",
            ["boardOpacity"] = "0.50", ["coordGrid"] = "1", ["dwellShape"] = "0",
            ["pressure"] = "0", ["taper"] = "0", ["predict2"] = "1", ["pageEdge"] = "0",
        };
        var parsed = UiProfilePreferences.ReadLegacy(k => legacy.TryGetValue(k, out var v) ? v : null);
        Check.True(parsed.Dark && parsed.Hide && parsed.BoardPattern == 2 && parsed.CoordGrid);
        Check.Near(64f, parsed.BoardStep);
        Check.Near(0.5f, parsed.BoardOpacity);
        Check.True(!parsed.DwellShape && !parsed.Pressure && !parsed.Taper && parsed.Predict2 && !parsed.PageEdge,
            "旧 prefs 关断项/预测/pageEdge 解析");

        var behavior = new Dictionary<string, string>
        {
            ["uiscale"] = "1.3", ["windowOpacity"] = "0.55", ["lang"] = "ja",
            ["barOnlyPpt"] = "stow", ["clearOnArrow"] = "1",
        };
        var b = UiProfilePreferences.ReadLegacy(k => behavior.TryGetValue(k, out var v) ? v : null);
        Check.Near(1.3f, b.UiScale);
        Check.Near(0.55f, b.WindowOpacity);
        Check.Equal("ja", b.Lang);
        Check.Equal("stow", b.BarOnlyPpt);
        Check.Equal(ArrowActionMode.ClearInk, b.ArrowAction, "旧 clearOnArrow=\"1\" 迁成清除墨迹");

        var bad = new Dictionary<string, string>
        {
            ["dark"] = "true", ["boardPattern"] = "abc", ["boardStep"] = "x", ["boardOpacity"] = "y",
        };
        var fallback = UiProfilePreferences.ReadLegacy(k => bad.TryGetValue(k, out var v) ? v : null);
        Check.True(!fallback.Dark && fallback.BoardPattern == 0, "旧 prefs 非 1/非法值按旧语义回默认");
        Check.Near(40f, fallback.BoardStep);
        Check.Near(1f, fallback.BoardOpacity);

        var badBehavior = new Dictionary<string, string>
        {
            ["uiscale"] = "80", ["windowOpacity"] = "0.6", ["lang"] = "   ",
            ["barOnlyPpt"] = "1x", ["clearOnArrow"] = "true",
        };
        var fb = UiProfilePreferences.ReadLegacy(k => badBehavior.TryGetValue(k, out var v) ? v : null);
        Check.Near(0.8f, fb.UiScale);
        Check.Near(0.55f, fb.WindowOpacity);
        Check.True(fb.Lang == null && fb.BarOnlyPpt == null, "非法 lang/barOnlyPpt 回缺省");
        Check.Equal(ArrowActionMode.HideInk, fb.ArrowAction, "非法箭头行为值回缺省（隐藏墨迹）");

        // 三选一新存储：keep / 2 读成 KeepInk；"0" 回 HideInk；Profile 与旧 prefs 双写一致。
        var arrowLegacy = new Dictionary<string, string>();
        string GetArrowLegacy(string k) => arrowLegacy.TryGetValue(k, out var v) ? v : null;
        arrowLegacy["clearOnArrow"] = "keep";
        Check.Equal(ArrowActionMode.KeepInk, UiProfilePreferences.ReadLegacy(GetArrowLegacy).ArrowAction);
        arrowLegacy["clearOnArrow"] = "2";
        Check.Equal(ArrowActionMode.KeepInk, UiProfilePreferences.ReadLegacy(GetArrowLegacy).ArrowAction);
        arrowLegacy["clearOnArrow"] = "0";
        Check.Equal(ArrowActionMode.HideInk, UiProfilePreferences.ReadLegacy(GetArrowLegacy).ArrowAction);
        ArrowActionMode[] modes = { ArrowActionMode.HideInk, ArrowActionMode.ClearInk, ArrowActionMode.KeepInk };
        foreach (var mode in modes)
        {
            var dict = new Dictionary<string, string>();
            UiProfilePreferences.WriteToDictionary(dict, new UiPreferenceValues { ArrowAction = mode });
            var old = new Dictionary<string, string>();
            UiProfilePreferences.WriteLegacy((k, v) => { if (v == null) old.Remove(k); else old[k] = v; },
                new UiPreferenceValues { ArrowAction = mode });
            if (mode == ArrowActionMode.HideInk)
            {
                Check.True(!dict.ContainsKey(UiProfilePreferences.KeyClearOnArrow)
                           && !old.ContainsKey("clearOnArrow"), "隐藏墨迹 = 默认不写项");
            }
            else if (mode == ArrowActionMode.ClearInk)
            {
                Check.Equal("1", dict[UiProfilePreferences.KeyClearOnArrow]);
                Check.Equal("1", old["clearOnArrow"]);
            }
            else
            {
                Check.Equal("keep", dict[UiProfilePreferences.KeyClearOnArrow]);
                Check.Equal("keep", old["clearOnArrow"]);
            }
        }
    }

    [UnitTest]
    internal static void UiProfilePreferences_ResolvePriorityAndWritePreserve()
    {
        var profile = UiProfileTemplates.CreateDefault("math", "数学");
        profile.Preferences["custom.keep"] = "yes";
        profile.Preferences["gestures.mode"] = "single";
        profile.Preferences["mainBar.order"] = "ball,more";
        profile.Preferences[UiProfilePreferences.KeyDark] = "1";
        profile.Preferences[UiProfilePreferences.KeyHide] = "1";
        profile.Preferences[UiProfilePreferences.KeyBoardPattern] = "2";
        profile.Preferences[UiProfilePreferences.KeyBoardStep] = "64";
        profile.Preferences[UiProfilePreferences.KeyBoardOpacity] = "0.50";
        profile.Preferences[UiProfilePreferences.KeyCoordGrid] = "1";
        profile.Preferences[UiProfilePreferences.KeyDwellShape] = "0";
        profile.Preferences[UiProfilePreferences.KeyPressure] = "0";
        profile.Preferences[UiProfilePreferences.KeyTaper] = "0";
        profile.Preferences[UiProfilePreferences.KeyPredict2] = "1";
        profile.Preferences[UiProfilePreferences.KeyPageEdge] = "0";
        profile.Preferences[UiProfilePreferences.KeyUiScale] = "1.15";
        profile.Preferences[UiProfilePreferences.KeyWindowOpacity] = "0.40";
        profile.Preferences[UiProfilePreferences.KeyLang] = "ja";
        profile.Preferences[UiProfilePreferences.KeyBarOnlyPpt] = "1";
        profile.Preferences[UiProfilePreferences.KeyClearOnArrow] = "keep";

        var legacy = new Dictionary<string, string>
        {
            ["dark"] = "0", ["hide"] = "0", ["boardPattern"] = "1", ["boardStep"] = "30",
            ["boardOpacity"] = "0.80", ["coordGrid"] = "0", ["dwellShape"] = "1",
            ["pressure"] = "1", ["taper"] = "1", ["predict2"] = "0", ["pageEdge"] = "1",
        };
        string GetLegacy(string key) => legacy.TryGetValue(key, out var v) ? v : null;

        // Profile 显式键优先于旧 prefs
        var resolved = UiProfilePreferences.Resolve(profile, GetLegacy, true);
        Check.True(resolved.Dark && resolved.Hide && resolved.BoardPattern == 2 && resolved.CoordGrid,
            "Profile 显式键应覆盖旧 prefs");
        Check.Equal(ArrowActionMode.KeepInk, resolved.ArrowAction, "Profile ui.clearOnArrow=keep 解析为保留墨迹");
        Check.Near(64f, resolved.BoardStep);
        Check.Near(0.5f, resolved.BoardOpacity);
        Check.True(!resolved.DwellShape && !resolved.Pressure && !resolved.Taper && resolved.Predict2
                   && !resolved.PageEdge, "Profile 显式关断/预测/pageEdge 生效");

        // legacy settings 较新 / 无 Profile 权限时忽略 Profile 键，回退旧 prefs
        var oldWins = UiProfilePreferences.Resolve(profile, GetLegacy, false);
        Check.True(!oldWins.Dark && !oldWins.Hide && oldWins.BoardPattern == 1 && !oldWins.CoordGrid,
            "legacy mtime 旧 prefs 优先");
        Check.Near(30f, oldWins.BoardStep);
        Check.Near(0.8f, oldWins.BoardOpacity);
        Check.True(oldWins.DwellShape && oldWins.Pressure && oldWins.Taper && !oldWins.Predict2 && oldWins.PageEdge,
            "旧 prefs 关断/预测/pageEdge 优先");

        // 缺键回退旧 prefs；两者都缺回默认
        var partial = new UiProfile { Preferences = { [UiProfilePreferences.KeyDark] = "1" } };
        var fallback = UiProfilePreferences.Resolve(partial, GetLegacy, true);
        Check.True(fallback.Dark && !fallback.Hide && fallback.BoardPattern == 1 && fallback.DwellShape
                   && fallback.Pressure && fallback.PageEdge && !fallback.Predict2,
            "缺键逐项回退旧 prefs");
        var empty = UiProfilePreferences.Resolve(new UiProfile(), null, true);
        Check.True(!empty.Dark && empty.DwellShape && empty.Pressure && empty.Taper && empty.PageEdge
                   && !empty.Predict2 && empty.BoardPattern == 0, "空 Profile/旧 prefs 回默认");

        // 写回：只写非默认；默认值删项；未知键 / gestures / mainBar.order / overrides 完整保留
        UiProfilePreferences.WriteToProfile(profile, new UiPreferenceValues());
        Check.True(!profile.Preferences.ContainsKey(UiProfilePreferences.KeyDark)
                   && !profile.Preferences.ContainsKey(UiProfilePreferences.KeyPageEdge)
                   && !profile.Preferences.ContainsKey(UiProfilePreferences.KeyPressure)
                   && profile.Preferences.ContainsKey(UiProfilePreferences.KeyDwellShape) == false,
            "默认值对应 ui.* 键应删除");
        Check.Equal("yes", profile.Preferences["custom.keep"]);
        Check.Equal("single", profile.Preferences["gestures.mode"]);
        Check.Equal("ball,more", profile.Preferences["mainBar.order"]);
        Check.True(profile.Overrides.ContainsKey("ppt") && profile.Surfaces.ContainsKey("secondaryBar"),
            "overrides/surfaces 不应被写回破坏");

        UiProfilePreferences.WriteToProfile(profile, new UiPreferenceValues
        {
            Dark = true, Hide = true, BoardPattern = 3, BoardStep = 64f, BoardOpacity = 0.5f,
            CoordGrid = true, DwellShape = false, Pressure = false, Taper = false, Predict2 = true, PageEdge = false,
        });
        Check.Equal("1", profile.Preferences[UiProfilePreferences.KeyDark]);
        Check.Equal("1", profile.Preferences[UiProfilePreferences.KeyHide]);
        Check.Equal("3", profile.Preferences[UiProfilePreferences.KeyBoardPattern]);
        Check.Equal("64", profile.Preferences[UiProfilePreferences.KeyBoardStep]);
        Check.Equal("0.50", profile.Preferences[UiProfilePreferences.KeyBoardOpacity]);
        Check.Equal("1", profile.Preferences[UiProfilePreferences.KeyCoordGrid]);
        Check.Equal("0", profile.Preferences[UiProfilePreferences.KeyDwellShape]);
        Check.Equal("0", profile.Preferences[UiProfilePreferences.KeyPressure]);
        Check.Equal("0", profile.Preferences[UiProfilePreferences.KeyTaper]);
        Check.Equal("1", profile.Preferences[UiProfilePreferences.KeyPredict2]);
        Check.Equal("0", profile.Preferences[UiProfilePreferences.KeyPageEdge]);
        Check.Equal("yes", profile.Preferences["custom.keep"]);

        // 旧 settings 双写格式（默认不写；非默认按旧格式）
        var oldPrefs = new Dictionary<string, string>();
        UiProfilePreferences.WriteLegacy((k, v) => { if (v == null) oldPrefs.Remove(k); else oldPrefs[k] = v; },
            new UiPreferenceValues
            {
                Dark = true, Hide = false, BoardPattern = 2, BoardStep = 30f, BoardOpacity = 0.8f,
                CoordGrid = true, DwellShape = false, Pressure = false, Taper = false, Predict2 = true,
                PageEdge = false,
            });
        Check.Equal("1", oldPrefs["dark"]);
        Check.True(!oldPrefs.ContainsKey("hide") && oldPrefs["boardPattern"] == "2"
                   && oldPrefs["boardStep"] == "30" && oldPrefs["boardOpacity"] == "0.80"
                   && oldPrefs["coordGrid"] == "1" && oldPrefs["dwellShape"] == "0"
                   && oldPrefs["pressure"] == "0" && oldPrefs["taper"] == "0"
                   && oldPrefs["predict2"] == "1" && oldPrefs["pageEdge"] == "0",
            "旧 prefs 双写格式应与旧 SavePrefs 一致");
    }

    [UnitTest]
    internal static void UiProfilePreferences_CanvasTopmost_DefaultOn_OffWritesZero()
    {
        // 「白板 / PDF 窗口置顶」2026-12-20 起默认开（关着时任务栏有时盖在白板上，用户反馈）。
        // 存储口径沿用 pageEdge 那一档：开不写项，关才写 "0"；读值只有 "0" 算关
        //（"1" 是 11.0.0 / 11.0.1 存过的"开"，非法值回默认）。引擎启动读值是同一句，见 --topmosttest。
        Check.True(UiProfilePreferences.ReadLegacy(null).CanvasTopmost, "缺省 = 开");
        var legacy = new Dictionary<string, string>();
        string GetLegacy(string key) => legacy.TryGetValue(key, out var v) ? v : null;
        legacy["canvasTopmost"] = "0";
        Check.True(!UiProfilePreferences.ReadLegacy(GetLegacy).CanvasTopmost, "旧 prefs \"0\" = 关");
        legacy["canvasTopmost"] = "1";
        Check.True(UiProfilePreferences.ReadLegacy(GetLegacy).CanvasTopmost, "旧 prefs \"1\" = 开");
        legacy["canvasTopmost"] = "x";
        Check.True(UiProfilePreferences.ReadLegacy(GetLegacy).CanvasTopmost, "旧 prefs 非法值回默认（开）");

        var overlay = new UiPreferenceValues();
        UiProfilePreferences.OverlayProfile(overlay,
            new UiProfile { Preferences = { [UiProfilePreferences.KeyCanvasTopmost] = "0" } }.Preferences);
        Check.True(!overlay.CanvasTopmost, "Profile ui.canvasTopmost=\"0\" = 关");
        var overlayDefault = new UiPreferenceValues { CanvasTopmost = false };
        UiProfilePreferences.OverlayProfile(overlayDefault,
            new UiProfile { Preferences = { [UiProfilePreferences.KeyCanvasTopmost] = "1" } }.Preferences);
        Check.True(overlayDefault.CanvasTopmost, "Profile ui.canvasTopmost=\"1\" 覆盖旧 prefs 的关");

        var prefs = new Dictionary<string, string>();
        UiProfilePreferences.WriteToDictionary(prefs, new UiPreferenceValues());
        Check.True(!prefs.ContainsKey(UiProfilePreferences.KeyCanvasTopmost), "默认（开）不写 ui.canvasTopmost");
        UiProfilePreferences.WriteToDictionary(prefs, new UiPreferenceValues { CanvasTopmost = false });
        Check.Equal("0", prefs[UiProfilePreferences.KeyCanvasTopmost]);
        UiProfilePreferences.WriteToDictionary(prefs, new UiPreferenceValues { CanvasTopmost = true });
        Check.True(!prefs.ContainsKey(UiProfilePreferences.KeyCanvasTopmost), "再开 = 删项");

        var old = new Dictionary<string, string>();
        UiProfilePreferences.WriteLegacy((k, v) => { if (v == null) old.Remove(k); else old[k] = v; },
            new UiPreferenceValues { CanvasTopmost = false });
        Check.Equal("0", old["canvasTopmost"]);
        UiProfilePreferences.WriteLegacy((k, v) => { if (v == null) old.Remove(k); else old[k] = v; },
            new UiPreferenceValues { CanvasTopmost = true });
        Check.True(!old.ContainsKey("canvasTopmost"), "旧 prefs：开不写项");
    }

    [UnitTest]
    internal static void UiProfilePreferences_RadialPalette_DefaultOn_OffWritesZero()
    {
        // 「呼出盘」总开关（2026-12-20 用户："直接加一个关闭开启圆盘"）：默认开，开不写项，关才写 "0"。
        // 小白点自己的 assistiveDot 各管各的——关掉总开关不动它，重新打开时小白点还在。
        Check.True(UiProfilePreferences.ReadLegacy(null).RadialPalette, "缺省 = 开");
        var legacy = new Dictionary<string, string> { ["radialPalette"] = "0", ["assistiveDot"] = "1" };
        string GetLegacy(string key) => legacy.TryGetValue(key, out var v) ? v : null;
        var off = UiProfilePreferences.ReadLegacy(GetLegacy);
        Check.True(!off.RadialPalette && off.AssistiveDot, "旧 prefs \"0\" = 关；小白点开关不受影响");
        legacy["radialPalette"] = "1";
        Check.True(UiProfilePreferences.ReadLegacy(GetLegacy).RadialPalette, "\"1\" 算开");

        var prefs = new Dictionary<string, string>();
        UiProfilePreferences.WriteToDictionary(prefs, new UiPreferenceValues { AssistiveDot = true });
        Check.True(!prefs.ContainsKey(UiProfilePreferences.KeyRadialPalette)
                   && prefs[UiProfilePreferences.KeyAssistiveDot] == "1",
            "默认（开）不写 ui.radialPalette；小白点照常写");
        UiProfilePreferences.WriteToDictionary(prefs, new UiPreferenceValues { RadialPalette = false });
        Check.Equal("0", prefs[UiProfilePreferences.KeyRadialPalette]);

        var overlay = new UiPreferenceValues();
        UiProfilePreferences.OverlayProfile(overlay,
            new UiProfile { Preferences = { [UiProfilePreferences.KeyRadialPalette] = "0" } }.Preferences);
        Check.True(!overlay.RadialPalette, "Profile ui.radialPalette=\"0\" = 关");

        var old = new Dictionary<string, string>();
        UiProfilePreferences.WriteLegacy((k, v) => { if (v == null) old.Remove(k); else old[k] = v; },
            new UiPreferenceValues { RadialPalette = false });
        Check.Equal("0", old["radialPalette"]);
        UiProfilePreferences.WriteLegacy((k, v) => { if (v == null) old.Remove(k); else old[k] = v; },
            new UiPreferenceValues { RadialPalette = true });
        Check.True(!old.ContainsKey("radialPalette"), "旧 prefs：开不写项");

        // A Profile 关闭两项后，镜像 settings 留下 0；B Profile 缺键表示默认开启。
        legacy["radialPalette"] = "0";
        legacy["canvasTopmost"] = "0";
        var profileB = new UiProfile();
        var enabled = UiProfilePreferences.Resolve(profileB, GetLegacy, true);
        Check.True(enabled.RadialPalette && enabled.CanvasTopmost, "切换到默认开启的 Profile，不继承上一份的关闭状态");
        var legacyOnly = UiProfilePreferences.Resolve(profileB, GetLegacy, false);
        Check.True(!legacyOnly.RadialPalette && !legacyOnly.CanvasTopmost, "未启用 Profile 偏好时保留旧配置状态");
    }

    [UnitTest]
    internal static void UiProfilePrefs_WindowOpacityTiers_LowTiersAndSnap()
    {
        // 批注栏外框透明度档表（2026-12-30）：末尾追加 20% 与 0%（0% = 纯悬浮无框透明），
        // 旧值 0.6 仍吸附到 55%；0% 落盘写 "0"。
        Check.True(System.Array.IndexOf(WindowOpacityPresets.Tiers, 0.20f) >= 0
                   && System.Array.IndexOf(WindowOpacityPresets.Tiers, 0f) >= 0,
            "WindowOpacityPresets.Tiers 应包含 0.20 与 0");
        Check.Near(0.55f, WindowOpacityPresets.Snap(0.6f));
        Check.Near(0.40f, WindowOpacityPresets.Snap(0.40f));
        Check.Near(0.20f, WindowOpacityPresets.Snap(0.19f));
        Check.Near(0f, WindowOpacityPresets.Snap(0.05f));
        Check.Equal("0", WindowOpacityPresets.StoreValue(0f));

        // 光晕：默认档不画（零额外绘制），外框越淡越强，三条栏共用这一份
        Check.Near(0f, WindowOpacityPresets.HaloStrength(1f));
        Check.True(WindowOpacityPresets.HaloStrength(0.85f) > 0f
                   && WindowOpacityPresets.HaloStrength(0.85f) < WindowOpacityPresets.HaloStrength(0.55f));
        Check.Near(1f, WindowOpacityPresets.HaloStrength(0.40f));
        Check.Near(1f, WindowOpacityPresets.HaloStrength(0f));
    }
}
