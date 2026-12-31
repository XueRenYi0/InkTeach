// [职责] 界面 Profile 偏好映射：ui.* 稳定键、旧 settings 偏好回退解析、Profile/旧 prefs 双写格式化。
// [测试] --unittest UiProfile / --profiletest
using System;
using System.Collections.Generic;
using System.Globalization;
using InkEngine;

namespace InkUi;

/// <summary>界面偏好值快照（深色/贴边/白板底纹系列/坐标系网格/停顿成型/压感/笔锋/预测/边缘翻页条/翻页缩放条位置 + 界面缩放/整体透明度/语言/退出PPT后/箭头清屏 + 小白点开关/8 扇区自定义/呼出盘显示文字）。
/// 2026-12-23 起移除：面积擦恒保护图形、没有设置项（旧配置里残留的 eraserProtectShapes 键不读不写，按未知键原样保留）。</summary>
internal sealed class UiPreferenceValues
{
    public bool Dark;
    public bool Hide;
    public int BoardPattern;
    public float BoardStep = 40f;
    public float BoardOpacity = 1f;
    public bool CoordGrid;
    public bool DwellShape = true;
    /// <summary>画笔识别三态（自由 / 停顿成型 / 智能笔）：与 DwellShape 同步（Free=关，Dwell/Smart=开）。</summary>
    public PenAssistMode PenAssistMode = PenAssistMode.Dwell;
    public bool Pressure = true;
    public bool Taper = true;
    public bool Predict2;
    public bool PageEdge = true;
    public bool PageBarEnabled = true;
    public bool ZoomBarEnabled = true;
    public string PageBarPos = "bottomLeft";
    public float UiScale = 1f;
    public float WindowOpacity = 1f;
    public string Lang;
    public string BarOnlyPpt;
    /// <summary>「点击箭头」三选一行为（HideInk / ClearInk / KeepInk）：复用旧键 clearOnArrow。</summary>
    public ArrowActionMode ArrowAction = ArrowActionMode.HideInk;
    /// <summary>白板 / PDF 窗口置顶（2026-12-20 起默认开：开不写项，关才写 "0"；和引擎 <c>canvasTopmost</c> 同一个口径）。</summary>
    public bool CanvasTopmost = true;
    public bool AssistiveDot;
    /// <summary>「呼出盘」总开关（2026-12-20，默认开：开不写项，关才写 "0"；和引擎 <c>radialPalette</c> 同一个口径）。</summary>
    public bool RadialPalette = true;
    public string RadialSectors;
    public bool RadialLabels;
}

/// <summary>
/// P4a/P4b-2a：Profile.Preferences 承载界面偏好。规则：
///   · 读取：Profile 显式键优先；缺键回退旧 settings 偏好（再回退默认），旧配置行为不变。
///   · 写入：只写“和默认不一样”的项，默认值从 Preferences 删除（与旧 prefs 的差异存储一致）；
///           只触碰本表 17 个 ui.* 键，未知键 / gestures.* / mainBar.order / surfaces / overrides 原样保留。
///   · 旧 settings 偏好由 FullUi.SavePrefs 继续双写（兼容回退版本与 legacy mtime 守卫）。
///   · ui.lang：默认 null = 未显式选过（跟随安装器/系统）；显式 "system" 是有效值必须保留。
///   · ui.barOnlyPpt：沿用旧值 "1"=仅PPT显示 / "stow"=收球贴边 / 缺省=保持显示。
///   · ui.uiscale / ui.windowOpacity：复用引擎档表与 StoreValue 格式（标准档不写项）。
/// </summary>
internal static class UiProfilePreferences
{
    public const string KeyDark = "ui.dark";
    public const string KeyHide = "ui.hide";
    public const string KeyBoardPattern = "ui.boardPattern";
    public const string KeyBoardStep = "ui.boardStep";
    public const string KeyBoardOpacity = "ui.boardOpacity";
    public const string KeyCoordGrid = "ui.coordGrid";
    public const string KeyDwellShape = "ui.dwellShape";
    public const string KeyPenAssistMode = "ui.penAssistMode";
    public const string KeyPressure = "ui.pressure";
    public const string KeyTaper = "ui.taper";
    public const string KeyPredict2 = "ui.predict2";
    public const string KeyPageEdge = "ui.pageEdge";
    public const string KeyPageBarEnabled = "ui.pageBarEnabled";
    /// <summary>缺省 = 和翻页条一样（老配置只有一个开关）；不一样时才写 "1" / "0"。</summary>
    public const string KeyZoomBarEnabled = "ui.zoomBarEnabled";
    public const string KeyPageBarPos = "ui.pageBarPos";
    public const string KeyUiScale = "ui.uiscale";
    public const string KeyWindowOpacity = "ui.windowOpacity";
    public const string KeyLang = "ui.lang";
    public const string KeyBarOnlyPpt = "ui.barOnlyPpt";
    /// <summary>复用稳定的旧键名：值 "1"=ClearInk / "keep"=KeepInk / 缺省=HideInk。</summary>
    public const string KeyClearOnArrow = "ui.clearOnArrow";
    public const string KeyCanvasTopmost = "ui.canvasTopmost";
    public const string KeyAssistiveDot = "ui.assistiveDot";
    public const string KeyRadialPalette = "ui.radialPalette";
    public const string KeyRadialSectors = "ui.radialSectors";
    public const string KeyRadialLabels = "ui.radialLabels";
    public const string KeyCustomDividers = "ui.customDividers";

    /// <summary>主栏是否启用显式分割线模式：含任意 bar.divider.* 或偏好显式标记 ui.customDividers=1。</summary>
    public static bool UsesExplicitDividers(UiProfile profile, IReadOnlyList<string> mainItems)
    {
        if (UiCatalog.HasAnyDivider(mainItems)) return true;
        return profile?.Preferences != null
            && profile.Preferences.TryGetValue(KeyCustomDividers, out var v)
            && v == "1";
    }

    /// <summary>从旧 settings 偏好读一份（含默认回退）；格式与旧 FullUi.LoadPrefs 完全一致。</summary>
    public static UiPreferenceValues ReadLegacy(Func<string, string> getLegacy)
    {
        if (getLegacy == null) return new UiPreferenceValues();
        string dark = getLegacy("dark");
        string hide = getLegacy("hide");
        string boardPattern = getLegacy("boardPattern");
        string boardStep = getLegacy("boardStep");
        string boardOpacity = getLegacy("boardOpacity");
        string coordGrid = getLegacy("coordGrid");
        string dwellShape = getLegacy("dwellShape");
        string penAssistRaw = getLegacy("penAssistMode");
        if (penAssistRaw == null && ParsePenAssistMode(getLegacy("dwell"), out var dwellLegacy))
            penAssistRaw = dwellLegacy.ToString();
        PenAssistMode assistMode = ParsePenAssistMode(penAssistRaw, out var parsedAssist)
            ? parsedAssist
            : (dwellShape == "0" ? PenAssistMode.Free : PenAssistMode.Dwell);
        string pressure = getLegacy("pressure");
        string taper = getLegacy("taper");
        string predict2 = getLegacy("predict2");
        string pageEdge = getLegacy("pageEdge");
        return new UiPreferenceValues
        {
            Dark = dark == "1",
            Hide = hide == "1",
            BoardPattern = int.TryParse(boardPattern, NumberStyles.Integer, CultureInfo.CurrentCulture, out int pat) ? pat : 0,
            BoardStep = float.TryParse(boardStep, NumberStyles.Float, CultureInfo.CurrentCulture, out float step) ? step : 40f,
            BoardOpacity = float.TryParse(boardOpacity, NumberStyles.Float, CultureInfo.CurrentCulture, out float op) ? op : 1f,
            CoordGrid = coordGrid == "1",
            DwellShape = assistMode != PenAssistMode.Free,
            PenAssistMode = assistMode,
            Pressure = pressure != "0",
            Taper = taper != "0",
            Predict2 = predict2 == "1",
            PageEdge = pageEdge != "0",
            PageBarEnabled = getLegacy("pageBarEnabled") != "0",
            ZoomBarEnabled = (getLegacy("zoomBarEnabled") ?? getLegacy("pageBarEnabled")) != "0",
            PageBarPos = NormalizePageBarPos(getLegacy("pageBarPos")),
            UiScale = ParseUiScale(getLegacy("uiscale")),
            WindowOpacity = ParseWindowOpacity(getLegacy("windowOpacity")),
            Lang = NormalizeLang(getLegacy("lang")),
            BarOnlyPpt = NormalizeBarOnlyPpt(getLegacy("barOnlyPpt")),
            ArrowAction = ArrowActionModePrefs.Parse(getLegacy(ArrowActionModePrefs.PrefKey)),
            CanvasTopmost = getLegacy("canvasTopmost") != "0",
            AssistiveDot = getLegacy("assistiveDot") == "1",
            RadialPalette = getLegacy("radialPalette") != "0",
            RadialSectors = NormalizeRadialSectors(getLegacy("radialSectors")),
            RadialLabels = getLegacy("radialLabels") == "1",
        };
    }

    /// <summary>解析有效界面偏好：旧 prefs 回退为底；独立的默认开启开关在生效 Profile 中缺键即为开启。</summary>
    public static UiPreferenceValues Resolve(UiProfile profile, Func<string, string> getLegacy,
                                              bool useProfilePreferences)
    {
        var values = ReadLegacy(getLegacy);
        if (useProfilePreferences && profile?.Preferences != null)
        {
            // 这两个键在 Profile 中的默认开启状态以缺键表示，不能继承另一 Profile 的旧全局镜像。
            values.CanvasTopmost = true;
            values.RadialPalette = true;
            OverlayProfile(values, profile.Preferences);
        }
        return values;
    }

    /// <summary>Profile 显式键覆盖（存在才覆盖；缺键保留传入的旧偏好回退值）。</summary>
    public static void OverlayProfile(UiPreferenceValues values, IReadOnlyDictionary<string, string> prefs)
    {
        if (values == null || prefs == null) return;
        if (prefs.TryGetValue(KeyDark, out string v)) values.Dark = v == "1";
        if (prefs.TryGetValue(KeyHide, out v)) values.Hide = v == "1";
        if (prefs.TryGetValue(KeyBoardPattern, out v))
            values.BoardPattern = int.TryParse(v, NumberStyles.Integer, CultureInfo.CurrentCulture, out int pat) ? pat : 0;
        if (prefs.TryGetValue(KeyBoardStep, out v))
            values.BoardStep = float.TryParse(v, NumberStyles.Float, CultureInfo.CurrentCulture, out float step) ? step : 40f;
        if (prefs.TryGetValue(KeyBoardOpacity, out v))
            values.BoardOpacity = float.TryParse(v, NumberStyles.Float, CultureInfo.CurrentCulture, out float op) ? op : 1f;
        if (prefs.TryGetValue(KeyCoordGrid, out v)) values.CoordGrid = v == "1";
        if (prefs.TryGetValue(KeyDwellShape, out v))
        {
            values.DwellShape = v != "0";
            if (!values.DwellShape) values.PenAssistMode = PenAssistMode.Free;
            else if (values.PenAssistMode == PenAssistMode.Free) values.PenAssistMode = PenAssistMode.Dwell;
        }
        if (prefs.TryGetValue(KeyPenAssistMode, out v) && ParsePenAssistMode(v, out var assistMode))
        {
            values.PenAssistMode = assistMode;
            values.DwellShape = assistMode != PenAssistMode.Free;
        }
        if (prefs.TryGetValue(KeyPressure, out v)) values.Pressure = v != "0";
        if (prefs.TryGetValue(KeyTaper, out v)) values.Taper = v != "0";
        if (prefs.TryGetValue(KeyPredict2, out v)) values.Predict2 = v == "1";
        if (prefs.TryGetValue(KeyPageEdge, out v)) values.PageEdge = v != "0";
        if (prefs.TryGetValue(KeyPageBarEnabled, out v)) values.PageBarEnabled = values.ZoomBarEnabled = v != "0";
        if (prefs.TryGetValue(KeyZoomBarEnabled, out v)) values.ZoomBarEnabled = v != "0";
        if (prefs.TryGetValue(KeyPageBarPos, out v)) values.PageBarPos = NormalizePageBarPos(v);
        if (prefs.TryGetValue(KeyUiScale, out v)) values.UiScale = ParseUiScale(v);
        if (prefs.TryGetValue(KeyWindowOpacity, out v)) values.WindowOpacity = ParseWindowOpacity(v);
        if (prefs.TryGetValue(KeyLang, out v)) values.Lang = NormalizeLang(v);
        if (prefs.TryGetValue(KeyBarOnlyPpt, out v)) values.BarOnlyPpt = NormalizeBarOnlyPpt(v);
        if (prefs.TryGetValue(KeyClearOnArrow, out v)) values.ArrowAction = ArrowActionModePrefs.Parse(v);
        if (prefs.TryGetValue(KeyCanvasTopmost, out v)) values.CanvasTopmost = v != "0";
        if (prefs.TryGetValue(KeyAssistiveDot, out v)) values.AssistiveDot = v == "1";
        if (prefs.TryGetValue(KeyRadialPalette, out v)) values.RadialPalette = v != "0";
        if (prefs.TryGetValue(KeyRadialSectors, out v)) values.RadialSectors = NormalizeRadialSectors(v);
        if (prefs.TryGetValue(KeyRadialLabels, out v)) values.RadialLabels = v == "1";
    }

    public static bool HasKey(UiProfile profile, string key)
        => profile?.Preferences != null && profile.Preferences.ContainsKey(key);

    /// <summary>把当前界面偏好写入 Profile.Preferences（只动本表 11 个键，默认值删项）。</summary>
    public static void WriteToProfile(UiProfile profile, UiPreferenceValues values)
    {
        if (profile == null || values == null) return;
        profile.Preferences ??= new Dictionary<string, string>(StringComparer.Ordinal);
        WriteToDictionary(profile.Preferences, values);
    }

    /// <summary>写进任意偏好字典（未知键保持不变；默认值对应键删除）。</summary>
    public static void WriteToDictionary(Dictionary<string, string> prefs, UiPreferenceValues values)
    {
        if (prefs == null || values == null) return;
        SetOrRemove(prefs, KeyDark, values.Dark ? "1" : null);
        SetOrRemove(prefs, KeyHide, values.Hide ? "1" : null);
        SetOrRemove(prefs, KeyBoardPattern, values.BoardPattern == 0
            ? null : values.BoardPattern.ToString(CultureInfo.CurrentCulture));
        SetOrRemove(prefs, KeyBoardStep, MathF.Abs(values.BoardStep - 40f) < 0.5f
            ? null : values.BoardStep.ToString("F0", CultureInfo.CurrentCulture));
        SetOrRemove(prefs, KeyBoardOpacity, values.BoardOpacity >= 0.995f
            ? null : values.BoardOpacity.ToString("F2", CultureInfo.CurrentCulture));
        SetOrRemove(prefs, KeyCoordGrid, values.CoordGrid ? "1" : null);
        bool dwellOn = values.DwellShape && values.PenAssistMode != PenAssistMode.Free;
        SetOrRemove(prefs, KeyDwellShape, dwellOn ? null : "0");
        SetOrRemove(prefs, KeyPenAssistMode, StorePenAssistMode(values.PenAssistMode));
        SetOrRemove(prefs, KeyPressure, values.Pressure ? null : "0");
        SetOrRemove(prefs, KeyTaper, values.Taper ? null : "0");
        SetOrRemove(prefs, KeyPredict2, values.Predict2 ? "1" : null);
        SetOrRemove(prefs, KeyPageEdge, values.PageEdge ? null : "0");
        SetOrRemove(prefs, KeyPageBarEnabled, values.PageBarEnabled ? null : "0");
        SetOrRemove(prefs, KeyZoomBarEnabled, StoreZoomBar(values.PageBarEnabled, values.ZoomBarEnabled));
        SetOrRemove(prefs, KeyPageBarPos, NormalizePageBarPos(values.PageBarPos));
        SetOrRemove(prefs, KeyUiScale, UiScalePresets.StoreValue(values.UiScale));
        SetOrRemove(prefs, KeyWindowOpacity, WindowOpacityPresets.StoreValue(values.WindowOpacity));
        SetOrRemove(prefs, KeyLang, NormalizeLang(values.Lang));
        SetOrRemove(prefs, KeyBarOnlyPpt, NormalizeBarOnlyPpt(values.BarOnlyPpt));
        SetOrRemove(prefs, KeyClearOnArrow, ArrowActionModePrefs.Store(values.ArrowAction));
        SetOrRemove(prefs, KeyCanvasTopmost, values.CanvasTopmost ? null : "0");
        SetOrRemove(prefs, KeyAssistiveDot, values.AssistiveDot ? "1" : null);
        SetOrRemove(prefs, KeyRadialPalette, values.RadialPalette ? null : "0");
        SetOrRemove(prefs, KeyRadialSectors, NormalizeRadialSectors(values.RadialSectors));
        SetOrRemove(prefs, KeyRadialLabels, values.RadialLabels ? "1" : null);
    }

    /// <summary>旧 settings 偏好双写（键名不带 ui. 前缀，值与旧 FullUi.SavePrefs 完全一致）。</summary>
    public static void WriteLegacy(Action<string, string> setPref, UiPreferenceValues values)
    {
        if (setPref == null || values == null) return;
        setPref("dark", values.Dark ? "1" : null);
        setPref("hide", values.Hide ? "1" : null);
        setPref("boardPattern", values.BoardPattern == 0
            ? null : values.BoardPattern.ToString(CultureInfo.CurrentCulture));
        setPref("boardStep", MathF.Abs(values.BoardStep - 40f) < 0.5f
            ? null : values.BoardStep.ToString("F0", CultureInfo.CurrentCulture));
        setPref("boardOpacity", values.BoardOpacity >= 0.995f
            ? null : values.BoardOpacity.ToString("F2", CultureInfo.CurrentCulture));
        setPref("coordGrid", values.CoordGrid ? "1" : null);
        bool dwellOn = values.DwellShape && values.PenAssistMode != PenAssistMode.Free;
        setPref("dwellShape", dwellOn ? null : "0");
        setPref("penAssistMode", StorePenAssistMode(values.PenAssistMode));
        setPref("pressure", values.Pressure ? null : "0");
        setPref("taper", values.Taper ? null : "0");
        setPref("predict2", values.Predict2 ? "1" : null);
        setPref("pageEdge", values.PageEdge ? null : "0");
        setPref("pageBarEnabled", values.PageBarEnabled ? null : "0");
        setPref("zoomBarEnabled", StoreZoomBar(values.PageBarEnabled, values.ZoomBarEnabled));
        setPref("pageBarPos", NormalizePageBarPos(values.PageBarPos));
        setPref("uiscale", UiScalePresets.StoreValue(values.UiScale));
        setPref("windowOpacity", WindowOpacityPresets.StoreValue(values.WindowOpacity));
        setPref("lang", NormalizeLang(values.Lang));
        setPref("barOnlyPpt", NormalizeBarOnlyPpt(values.BarOnlyPpt));
        setPref(ArrowActionModePrefs.PrefKey, ArrowActionModePrefs.Store(values.ArrowAction));
        setPref("canvasTopmost", values.CanvasTopmost ? null : "0");
        setPref("assistiveDot", values.AssistiveDot ? "1" : null);
        setPref("radialPalette", values.RadialPalette ? null : "0");
        setPref("radialSectors", NormalizeRadialSectors(values.RadialSectors));
        setPref("radialLabels", values.RadialLabels ? "1" : null);
    }

    private static float ParseUiScale(string raw)
        => float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
            ? UiScalePresets.Snap(v) : 1f;

    private static float ParseWindowOpacity(string raw)
        => float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
            ? WindowOpacityPresets.Snap(v) : 1f;

    private static string NormalizeLang(string raw)
        => string.IsNullOrWhiteSpace(raw) ? null : raw;

    private static bool ParsePenAssistMode(string raw, out PenAssistMode mode)
    {
        mode = PenAssistMode.Dwell;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        switch (raw.Trim().ToLowerInvariant())
        {
            case "free": case "0": mode = PenAssistMode.Free; return true;
            case "dwell": case "1": mode = PenAssistMode.Dwell; return true;
            case "smart": case "2": mode = PenAssistMode.Smart; return true;
            default: return false;
        }
    }

    /// <summary>默认 Dwell 不写项（和默认值差异存储一致）；Free / Smart 才落盘。</summary>
    private static string StorePenAssistMode(PenAssistMode mode)
        => mode == PenAssistMode.Smart ? "smart" : mode == PenAssistMode.Free ? "free" : null;

    private static string NormalizeBarOnlyPpt(string raw)
        => raw == "1" || raw == "stow" ? raw : null;

    /// <summary>缩放条开关的存法：和翻页条一样就不写。</summary>
    public static string StoreZoomBar(bool pageBarOn, bool zoomBarOn)
        => zoomBarOn == pageBarOn ? null : zoomBarOn ? "1" : "0";

    private static string NormalizePageBarPos(string raw)
        => UiBarLayout.TryParsePageBarPosition(raw, out var pos) && pos != PageZoomBarPosition.BottomLeft
            ? UiBarLayout.PageBarPositionKey(pos) : null;

    private static string NormalizeRadialSectors(string raw)
        => RadialCatalog.SerializeSectors(RadialCatalog.ParseSectors(raw));

    private static void SetOrRemove(Dictionary<string, string> prefs, string key, string value)
    {
        if (value == null) prefs.Remove(key);
        else prefs[key] = value;
    }
}
