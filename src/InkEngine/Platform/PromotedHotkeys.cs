// [职责] 勾了「全局生效」的批注键：名单、真实注册结果、临时让路；以及"哪些键能全局用、代价是什么"的判据。
// [测试] --unittest GlobalScope / --keytest

namespace InkEngine;

/// <summary>
/// 界面上的勾只有一个意思：这个键现在真能用。所以注册没成的动作要记下来（<see cref="Refused"/>），
/// 不能像以前那样勾还亮着、键却没反应。
/// </summary>
internal sealed class PromotedHotkeys
{
    internal const int IdBase = 301;
    private readonly List<(KeyAction Action, KeyChord Chord)> _items = new();
    private readonly HashSet<int> _registered = new();
    private readonly HashSet<KeyAction> _refused = new();
    private double _retryAtMs;
    private bool _suspended;

    /// <summary>自检替身：不碰系统，用它回答"这个组合被别的程序占着吗"。</summary>
    internal Func<KeyChord, bool> TakenForTest;

    internal bool Contains(KeyChord chord) => _items.Any(k => k.Chord.Equals(chord));
    internal bool IsRefused(KeyAction action) => _refused.Contains(action);
    internal bool IsLive(KeyAction action)
    {
        for (int i = 0; i < _items.Count; i++)
            if (_items[i].Action == action) return _registered.Contains(IdBase + i);
        return false;
    }

    internal void Clear(IntPtr hwnd)
    {
        Release(hwnd);
        _items.Clear();
        _refused.Clear();
        _retryAtMs = 0;
        _suspended = false;
    }

    internal void Add(KeyAction action, KeyChord chord) => _items.Add((action, chord));

    /// <summary>没注册上的补一次。返回 true = 注册结果变了（界面要重画那一行）。</summary>
    internal bool Register(IntPtr hwnd, double nowMs)
    {
        if (_suspended || _registered.Count == _items.Count || nowMs < _retryAtMs) return false;
        _retryAtMs = nowMs + 1000;
        bool changed = false;
        for (int i = 0; i < _items.Count; i++)
        {
            if (_registered.Contains(IdBase + i)) continue;
            var (action, chord) = _items[i];
            // 撤销 / 重做允许按住连发，其余只认第一次按下。
            uint repeat = action is KeyAction.Undo or KeyAction.Redo ? 0u : Native.MOD_NOREPEAT;
            bool ok = TakenForTest != null ? !TakenForTest(chord)
                : Native.RegisterHotKey(hwnd, IdBase + i, chord.Modifiers | repeat, chord.Vk);
            if (ok) _registered.Add(IdBase + i);
            changed |= ok ? _refused.Remove(action) : _refused.Add(action);
        }
        return changed;
    }

    /// <summary>
    /// 让路：老师正在我们的文本框里打字，或者「仅放映时显示」把整个软件藏起来时，键先还给系统——
    /// 否则勾了复制 / 粘贴的人打字时粘不了，软件藏着时整台电脑也粘不了。勾选和注册结论都不变。
    /// </summary>
    internal void Suspend(IntPtr hwnd, bool on)
    {
        if (_suspended == on) return;
        _suspended = on;
        if (on) Release(hwnd);
        else _retryAtMs = 0;
    }

    /// <summary>这条 WM_HOTKEY 是不是我们的；是的话给出动作（滞后、对不上号的给 None）。</summary>
    internal bool TryResolve(int id, uint? nativeChord, out KeyAction action, out KeyChord chord)
    {
        action = KeyAction.None;
        chord = default;
        int slot = id - IdBase;
        if (slot < 0 || slot >= _items.Count) return false;
        var entry = _items[slot];
        if (!_registered.Contains(id)
            || (nativeChord.HasValue && nativeChord.Value != (entry.Chord.Modifiers | entry.Chord.Vk << 16))) return true;
        (action, chord) = entry;
        return true;
    }

    internal int IdOf(KeyAction action)
    {
        int i = _items.FindIndex(k => k.Action == action);
        return i < 0 ? 0 : IdBase + i;
    }

    internal void Release(IntPtr hwnd)
    {
        if (TakenForTest == null)
            foreach (int id in _registered) Native.UnregisterHotKey(hwnd, id);
        _registered.Clear();
    }

    private static bool IsFunctionKey(uint vk) => vk >= 0x70 && vk <= 0x87;

    /// <summary>键本身能不能全局用（空串 = 能）。F 键不打字，可以单独用；字母数字必须带 Ctrl 或 Alt。</summary>
    internal static string UnusableReason(KeyChord chord)
    {
        if (!chord.IsValid) return "还没有快捷键，点这里录一个";
        if (chord.Vk == 0x7B && !chord.HasModifier) return "F12 被系统留着，请换一个键";
        if (chord.Modifiers == KeyChord.ModAlt && chord.Vk is 0x73 or 0x09 or 0x1B)
            return $"{chord} 是系统切换和关窗口用的，请换一个组合键";
        if (!chord.HasModifier && !IsFunctionKey(chord.Vk)) return "单键会抢走打字，请换成 F 键，或者带 Ctrl 或 Alt 的组合键";
        return "";
    }

    /// <summary>
    /// 勾上以后别的软件会少掉什么（空串 = 基本没影响）。只有 Ctrl+一个键、或者单独的 F 键
    /// 会撞上别人的常用键；老师勾复制、粘贴之前得先知道整台电脑都会受影响。
    /// </summary>
    internal static string Cost(KeyChord chord)
    {
        bool ctrlOnly = chord.Modifiers == KeyChord.ModCtrl, bareF = !chord.HasModifier && IsFunctionKey(chord.Vk);
        if (!chord.IsValid || (!ctrlOnly && !bareF)) return "";
        string what = ctrlOnly
            ? chord.Vk switch
            {
                'C' => "复制", 'V' => "粘贴", 'X' => "剪切", 'Z' => "撤销", 'Y' => "重做",
                'S' => "保存", 'A' => "全选", 'P' => "打印", 'B' => "加粗", 'F' => "查找", _ => "",
            }
            : chord.Modifiers == 0 && chord.Vk == 0x74 ? "开始放映、刷新" : "";
        return $"别的软件里按 {chord}{(what.Length > 0 ? $"（{what}）" : " ")}也会被这里接走";
    }
}
