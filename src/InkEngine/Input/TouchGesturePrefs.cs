// [职责] Profile 手势 / 滚轮偏好（gestures.* / input.wheel.*）与旧 touch.* 键 → TouchGestures 配置的纯映射（不依赖界面程序集）。
// [测试] --unittest TouchGesturePrefs / --profiletest / --touchtest / --ppttest / --keytest
// [入口] TouchGesturePrefs.ResolveProfile / ResolveLegacy / Store / Next
namespace InkEngine;

/// <summary>鼠标滚轮在某一类画布场景下的动作（纯值枚举）。</summary>
public enum WheelAction : byte
{
    Scroll = 0,     // 滚动墨迹 / 平滑滚动
    PageFlip = 1,   // 整页翻页
    Off = 2,        // 关闭
}

/// <summary>双指上下滑在某一类场景下的动作（纯值枚举）。</summary>
public enum TwoFingerVerticalAction : byte
{
    Scroll = 0,     // 滚动墨迹 / 滚动视野
    PageFlip = 1,   // 整页翻页
    Off = 2,        // 关闭
}

/// <summary>双指捏合（缩放）动作（纯值枚举）。</summary>
public enum TwoFingerPinchAction : byte
{
    All = 0,           // 缩放画布与对象（默认；含 PPT 聚焦放大内双指缩放）
    SelectionOnly = 1, // 仅缩放对象（PPT 聚焦放大内双指缩放保留）
    Off = 2,           // 关闭（连聚焦放大内双指缩放一并关闭）
}

/// <summary>三指 / 四指 / 手掌多指动作映射（纯值枚举）。</summary>
public enum MultiFingerAction : byte
{
    Off = 0,    // 关闭
    Erase = 1,  // 临时橡皮擦
    Select = 2, // 点选 / 框选
    Radial = 3, // 呼出快捷盘
}

/// <summary>触摸手势 / 滚轮运行配置（由 Profile 偏好或旧 touch.* 偏好解析得到）。</summary>
public readonly record struct TouchGestureConfig(
    bool Enabled,
    bool SingleFingerRoam,
    bool LongPressSelect,
    bool TwoFingerTapSelect,
    bool TwoFingerHold,
    MultiFingerAction ThreeFingerAction,
    bool PalmErase,
    float PalmFactor,
    WheelAction WheelPpt,
    WheelAction WheelBoard,
    WheelAction WheelDesktop,
    TwoFingerVerticalAction TwoFingerVerticalAnno,
    TwoFingerVerticalAction TwoFingerVerticalBoard,
    bool TwoFingerHorizontalFlip,
    bool TwoFingerRadial,
    TwoFingerPinchAction TwoFingerPinch,
    MultiFingerAction FourFingerAction)
{
    /// <summary>兼容旧调用方：三指擦 = 三指手势绑定为「临时橡皮擦」。</summary>
    public bool ThreeFingerErase => ThreeFingerAction == MultiFingerAction.Erase;
}

/// <summary>
/// 手势 / 滚轮偏好的纯映射：Profile Preferences 的 gestures.* / input.wheel.* 为主；
/// 缺省时回退旧 touch.mode / touch.palmLevel，保持老配置与默认行为一致
/// （手势开、三指擦 / 手掌擦 / 长按 / 两指轻点 / 两指长按开、单指漫游关；
///  PPT 滚轮默认翻页，白板 / 桌面滚轮与双指纵滑默认滚动；
///  双指捏合默认 All，三指默认 Erase、四指默认 Off）。
/// </summary>
public static class TouchGesturePrefs
{
    public const string ModeKey = "gestures.mode";
    public const string ThreeFingerEraseKey = "gestures.threeFingerErase"; // 旧键：只用于向后兼容读取/清理
    public const string ThreeFingerKey = "gestures.threeFinger";
    public const string FourFingerKey = "gestures.fourFinger";
    public const string TwoFingerPinchKey = "gestures.twoFingerPinch";
    public const string PalmEraseKey = "gestures.palmErase";
    public const string LongPressKey = "gestures.longPress";
    public const string TwoFingerHorizontalKey = "gestures.twoFingerHorizontal";
    public const string TwoFingerRadialKey = "gestures.twoFingerRadial";
    public const string TwoFingerVerticalAnnoKey = "gestures.twoFingerVertical.anno";
    public const string TwoFingerVerticalBoardKey = "gestures.twoFingerVertical.board";
    public const string WheelPptKey = "input.wheel.ppt";
    public const string WheelBoardKey = "input.wheel.board";
    public const string WheelDesktopKey = "input.wheel.desktop";
    public const string LegacyModeKey = "touch.mode";
    public const string LegacyPalmLevelKey = "touch.palmLevel";

    public static TouchGestureConfig ResolveProfile(IReadOnlyDictionary<string, string> profilePrefs,
        string legacyTouchMode, string legacyPalmLevel)
        => Resolve(profilePrefs, legacyTouchMode, legacyPalmLevel);

    public static TouchGestureConfig ResolveLegacy(string legacyTouchMode, string legacyPalmLevel)
        => Resolve(null, legacyTouchMode, legacyPalmLevel);

    /// <summary>兼容旧调用：新键全部按默认值解析（只在测试 / 迁移路径使用）。</summary>
    public static TouchGestureConfig Resolve(string mode, string threeFingerErase, string palmErase,
        string legacyTouchMode, string legacyPalmLevel)
    {
        var prefs = new Dictionary<string, string>(StringComparer.Ordinal);
        if (mode != null) prefs[ModeKey] = mode;
        if (threeFingerErase != null) prefs[ThreeFingerEraseKey] = threeFingerErase;
        if (palmErase != null) prefs[PalmEraseKey] = palmErase;
        return Resolve(prefs, legacyTouchMode, legacyPalmLevel);
    }

    private static TouchGestureConfig Resolve(IReadOnlyDictionary<string, string> prefs,
        string legacyTouchMode, string legacyPalmLevel)
    {
        string effectiveMode = ReadValue(prefs, ModeKey);
        if (!HasValue(effectiveMode)) effectiveMode = legacyTouchMode;
        bool radial = ParseToggle(ReadValue(prefs, TwoFingerRadialKey));

        // 三指：新键优先；新键缺省时兼容旧 gestures.threeFingerErase（"0" = 关闭，其余 = 临时橡皮擦）。
        string threeRaw = ReadValue(prefs, ThreeFingerKey);
        MultiFingerAction threeAction;
        if (HasValue(threeRaw))
            threeAction = ParseMultiFinger(threeRaw, MultiFingerAction.Erase);
        else
            threeAction = ParseToggle(ReadValue(prefs, ThreeFingerEraseKey))
                ? MultiFingerAction.Erase
                : MultiFingerAction.Off;

        return new TouchGestureConfig(
            Enabled: !string.Equals(effectiveMode?.Trim(), "single", StringComparison.Ordinal),
            SingleFingerRoam: false,
            LongPressSelect: ParseToggle(ReadValue(prefs, LongPressKey)),
            TwoFingerTapSelect: radial,
            TwoFingerHold: radial,
            ThreeFingerAction: threeAction,
            PalmErase: ParseToggle(ReadValue(prefs, PalmEraseKey)),
            PalmFactor: PalmFactorFor(legacyPalmLevel),
            WheelPpt: ParseWheel(ReadValue(prefs, WheelPptKey), WheelAction.PageFlip),
            WheelBoard: ParseWheel(ReadValue(prefs, WheelBoardKey), WheelAction.Scroll),
            WheelDesktop: ParseWheel(ReadValue(prefs, WheelDesktopKey), WheelAction.Scroll, allowPage: false),
            TwoFingerVerticalAnno: ParseVertical(ReadValue(prefs, TwoFingerVerticalAnnoKey)),
            TwoFingerVerticalBoard: ParseVertical(ReadValue(prefs, TwoFingerVerticalBoardKey)),
            TwoFingerHorizontalFlip: ParseToggle(ReadValue(prefs, TwoFingerHorizontalKey)),
            TwoFingerRadial: radial,
            TwoFingerPinch: ParsePinch(ReadValue(prefs, TwoFingerPinchKey)),
            FourFingerAction: ParseMultiFinger(ReadValue(prefs, FourFingerKey), MultiFingerAction.Off));
    }

    public static string Store(WheelAction action) => action switch
    {
        WheelAction.Scroll => "scroll",
        WheelAction.PageFlip => "page",
        _ => "off",
    };

    public static string Store(TwoFingerVerticalAction action) => action switch
    {
        TwoFingerVerticalAction.Scroll => "scroll",
        TwoFingerVerticalAction.PageFlip => "page",
        _ => "off",
    };

    public static string Store(TwoFingerPinchAction action) => action switch
    {
        TwoFingerPinchAction.All => "all",
        TwoFingerPinchAction.SelectionOnly => "selection",
        _ => "off",
    };

    public static string Store(MultiFingerAction action) => action switch
    {
        MultiFingerAction.Erase => "erase",
        MultiFingerAction.Select => "select",
        MultiFingerAction.Radial => "radial",
        _ => "off",
    };

    /// <summary>PPT 滚轮循环：翻页 → 滚动墨迹 → 关闭 → 翻页。</summary>
    public static WheelAction NextWheelPpt(WheelAction current) => current switch
    {
        WheelAction.PageFlip => WheelAction.Scroll,
        WheelAction.Scroll => WheelAction.Off,
        _ => WheelAction.PageFlip,
    };

    /// <summary>白板滚轮循环：平滑滚动 → 整页翻页 → 关闭 → 平滑滚动。</summary>
    public static WheelAction NextWheelBoard(WheelAction current) => current switch
    {
        WheelAction.Scroll => WheelAction.PageFlip,
        WheelAction.PageFlip => WheelAction.Off,
        _ => WheelAction.Scroll,
    };

    /// <summary>桌面批注滚轮循环：滚动墨迹 → 关闭 → 滚动墨迹。</summary>
    public static WheelAction NextWheelDesktop(WheelAction current)
        => current == WheelAction.Scroll ? WheelAction.Off : WheelAction.Scroll;

    /// <summary>双指上下滑循环：滚动 → 翻页 → 关闭 → 滚动。</summary>
    public static TwoFingerVerticalAction NextTwoFingerVertical(TwoFingerVerticalAction current) => current switch
    {
        TwoFingerVerticalAction.Scroll => TwoFingerVerticalAction.PageFlip,
        TwoFingerVerticalAction.PageFlip => TwoFingerVerticalAction.Off,
        _ => TwoFingerVerticalAction.Scroll,
    };

    /// <summary>双指捏合循环：缩放画布与对象 → 仅缩放对象 → 关闭 → 缩放画布与对象。</summary>
    public static TwoFingerPinchAction NextTwoFingerPinch(TwoFingerPinchAction current) => current switch
    {
        TwoFingerPinchAction.All => TwoFingerPinchAction.SelectionOnly,
        TwoFingerPinchAction.SelectionOnly => TwoFingerPinchAction.Off,
        _ => TwoFingerPinchAction.All,
    };

    /// <summary>多指动作循环：关闭 → 临时橡皮擦 → 点选 / 框选 → 呼出快捷盘 → 关闭。</summary>
    public static MultiFingerAction NextMultiFingerAction(MultiFingerAction current) => current switch
    {
        MultiFingerAction.Off => MultiFingerAction.Erase,
        MultiFingerAction.Erase => MultiFingerAction.Select,
        MultiFingerAction.Select => MultiFingerAction.Radial,
        _ => MultiFingerAction.Off,
    };

    private static string ReadValue(IReadOnlyDictionary<string, string> prefs, string key)
        => prefs != null && prefs.TryGetValue(key, out var value) ? value : null;

    private static bool HasValue(string value) => !string.IsNullOrWhiteSpace(value);

    private static bool ParseToggle(string raw) => !string.Equals(raw?.Trim(), "0", StringComparison.Ordinal);

    private static WheelAction ParseWheel(string raw, WheelAction fallback, bool allowPage = true)
    {
        string s = raw?.Trim();
        if (string.Equals(s, "scroll", StringComparison.OrdinalIgnoreCase)) return WheelAction.Scroll;
        if (string.Equals(s, "off", StringComparison.OrdinalIgnoreCase)) return WheelAction.Off;
        if (allowPage && (string.Equals(s, "page", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(s, "pageflip", StringComparison.OrdinalIgnoreCase)))
            return WheelAction.PageFlip;
        return fallback;
    }

    private static TwoFingerVerticalAction ParseVertical(string raw)
    {
        string s = raw?.Trim();
        if (string.Equals(s, "page", StringComparison.OrdinalIgnoreCase)
            || string.Equals(s, "pageflip", StringComparison.OrdinalIgnoreCase))
            return TwoFingerVerticalAction.PageFlip;
        if (string.Equals(s, "off", StringComparison.OrdinalIgnoreCase)) return TwoFingerVerticalAction.Off;
        if (string.Equals(s, "scroll", StringComparison.OrdinalIgnoreCase)) return TwoFingerVerticalAction.Scroll;
        return TwoFingerVerticalAction.Scroll;
    }

    private static TwoFingerPinchAction ParsePinch(string raw)
    {
        string s = raw?.Trim();
        if (string.Equals(s, "selection", StringComparison.OrdinalIgnoreCase)
            || string.Equals(s, "selectiononly", StringComparison.OrdinalIgnoreCase))
            return TwoFingerPinchAction.SelectionOnly;
        if (string.Equals(s, "off", StringComparison.OrdinalIgnoreCase)) return TwoFingerPinchAction.Off;
        if (string.Equals(s, "all", StringComparison.OrdinalIgnoreCase)) return TwoFingerPinchAction.All;
        return TwoFingerPinchAction.All;
    }

    private static MultiFingerAction ParseMultiFinger(string raw, MultiFingerAction fallback)
    {
        string s = raw?.Trim();
        if (string.Equals(s, "off", StringComparison.OrdinalIgnoreCase)) return MultiFingerAction.Off;
        if (string.Equals(s, "erase", StringComparison.OrdinalIgnoreCase)) return MultiFingerAction.Erase;
        if (string.Equals(s, "select", StringComparison.OrdinalIgnoreCase)) return MultiFingerAction.Select;
        if (string.Equals(s, "radial", StringComparison.OrdinalIgnoreCase)) return MultiFingerAction.Radial;
        return fallback;
    }

    private static float PalmFactorFor(string palmLevel)
        => palmLevel switch
        {
            "0" => 4f,      // 仅统计用（沿用现有 touch.palmLevel 口径）
            "2" => 2f,
            _ => 3f,
        };
}
