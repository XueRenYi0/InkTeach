// [职责] Profile 手势偏好（gestures.*）与旧 touch.* 键 → TouchGestures 配置的纯映射（不依赖界面程序集）。
// [测试] --unittest TouchGesturePrefs / --profiletest / --touchtest
// [入口] TouchGesturePrefs.ResolveProfile / ResolveLegacy / Resolve
namespace InkEngine;

/// <summary>触摸手势运行配置（由 Profile 偏好或旧 touch.* 偏好解析得到）。</summary>
internal readonly record struct TouchGestureConfig(
    bool Enabled,
    bool SingleFingerRoam,
    bool LongPressSelect,
    bool TwoFingerTapSelect,
    bool TwoFingerHold,
    bool ThreeFingerErase,
    bool PalmErase,
    float PalmFactor);

/// <summary>
/// 手势偏好的纯映射：Profile Preferences 的 gestures.* 为主；缺省时回退旧 touch.mode / touch.palmLevel，
/// 保持老配置与默认行为一致（手势开、三指擦 / 手掌擦开、长按 / 两指点按 / 两指长按开、单指漫游关）。
/// </summary>
internal static class TouchGesturePrefs
{
    public const string ModeKey = "gestures.mode";
    public const string ThreeFingerEraseKey = "gestures.threeFingerErase";
    public const string PalmEraseKey = "gestures.palmErase";
    public const string LegacyModeKey = "touch.mode";
    public const string LegacyPalmLevelKey = "touch.palmLevel";

    public static TouchGestureConfig ResolveProfile(IReadOnlyDictionary<string, string> profilePrefs,
        string legacyTouchMode, string legacyPalmLevel)
        => Resolve(Read(profilePrefs, ModeKey), Read(profilePrefs, ThreeFingerEraseKey),
            Read(profilePrefs, PalmEraseKey), legacyTouchMode, legacyPalmLevel);

    public static TouchGestureConfig ResolveLegacy(string legacyTouchMode, string legacyPalmLevel)
        => Resolve(null, null, null, legacyTouchMode, legacyPalmLevel);

    public static TouchGestureConfig Resolve(string mode, string threeFingerErase, string palmErase,
        string legacyTouchMode, string legacyPalmLevel)
    {
        string effectiveMode = HasValue(mode) ? mode.Trim() : legacyTouchMode;
        return new TouchGestureConfig(
            Enabled: !string.Equals(effectiveMode, "single", StringComparison.Ordinal),
            SingleFingerRoam: false,
            LongPressSelect: true,
            TwoFingerTapSelect: true,
            TwoFingerHold: true,
            ThreeFingerErase: !string.Equals(threeFingerErase?.Trim(), "0", StringComparison.Ordinal),
            PalmErase: !string.Equals(palmErase?.Trim(), "0", StringComparison.Ordinal),
            PalmFactor: PalmFactorFor(legacyPalmLevel));
    }

    private static bool HasValue(string value) => !string.IsNullOrWhiteSpace(value);

    private static string Read(IReadOnlyDictionary<string, string> prefs, string key)
        => prefs != null && prefs.TryGetValue(key, out var value) ? value : null;

    private static float PalmFactorFor(string palmLevel)
        => palmLevel switch
        {
            "0" => 4f,      // 仅统计用（沿用现有 touch.palmLevel 口径）
            "2" => 2f,
            _ => 3f,
        };
}
