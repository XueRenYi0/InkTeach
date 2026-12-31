// [职责] 键盘输入路由的裸翻页键表与系统热键注册组（成功状态、限频重试、注销）。
// [测试] --keytest / --ppttest

namespace InkEngine;

internal static class ShortcutRouting
{
    internal static readonly (uint Vk, KeyAction Act)[] PptPagingKeys =
    {
        (0x21, KeyAction.FlipPageUp), (0x22, KeyAction.FlipPageDown),
        (0x25, KeyAction.PptPrev), (0x27, KeyAction.PptNext),
        (0x26, KeyAction.PptPrev), (0x28, KeyAction.PptNext),
    };

}

// 一组系统热键的真实注册状态；失败成员限频重试，成功成员不重复 RegisterHotKey。
internal sealed class ShortcutRegistrationGroup
{
    private readonly HashSet<int> _registered = new();
    private double _retryAt;
    internal bool Contains(int id) => _registered.Contains(id);
    internal bool ShouldRetry(int count, double now)
    {
        if (_registered.Count == count || now < _retryAt) return false;
        _retryAt = now + 1000;
        return true;
    }
    internal bool Register(IntPtr hwnd, int id, uint mods, uint vk)
    {
        if (_registered.Contains(id)) return true;
        if (!Native.RegisterHotKey(hwnd, id, mods, vk)) return false;
        _registered.Add(id);
        return true;
    }
    internal void Release(IntPtr hwnd)
    {
        foreach (int id in _registered) Native.UnregisterHotKey(hwnd, id);
        _registered.Clear();
        _retryAt = 0;
    }
}

