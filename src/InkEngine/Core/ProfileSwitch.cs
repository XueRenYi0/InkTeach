// [职责] 单实例 Profile 交接协议（WM_COPYDATA magic/负载校验）与运行时切换安全门（纯逻辑）。
// [测试] --unittest ProfileSwitch / --profiletest

namespace InkEngine;

/// <summary>
/// 第二个实例 ↔ 已运行实例的 WM_COPYDATA 协议。
/// dwData 只认我们自己的两个 magic：文件路径沿用 'InkT'，Profile 切换用 'InkP'。
/// 纯函数：只做校验/裁剪，不碰窗口、不读文件。
/// </summary>
internal static class ProfileHandoff
{
    public const int FileMagic = 0x496E6B54;      // 'InkT'：要打开的文件路径
    public const int ProfileMagic = 0x496E6B50;   // 'InkP'：切换到指定 Profile id
    public const int ActionMagic = 0x496E6B41;    // 'InkA'：动作交接（"board" / "doccam"）

    public static bool TryDecodeFile(long magic, string payload, out string path)
    {
        path = "";
        if (magic != FileMagic || string.IsNullOrEmpty(payload)) return false;
        path = payload;
        return true;
    }

    public static bool TryDecodeProfile(long magic, string payload, out string id)
    {
        id = "";
        if (magic != ProfileMagic || string.IsNullOrWhiteSpace(payload)) return false;
        id = payload.Trim();
        return id.Length > 0;
    }

    public static bool TryDecodeAction(long magic, string payload, out string action)
    {
        action = "";
        if (magic != ActionMagic || string.IsNullOrWhiteSpace(payload)) return false;
        action = payload.Trim().ToLowerInvariant();
        return action is "board" or "doccam";
    }
}

/// <summary>运行时切换 Profile 前要检查的交互态（全部为 false 才安全）。</summary>
internal readonly struct ProfileSwitchConditions
{
    public bool Drawing { get; init; }
    public bool UiCapturing { get; init; }
    public bool TextEditing { get; init; }
    public bool CaptureActive { get; init; }
    public bool ColorPickActive { get; init; }
    public bool LibraryPlacement { get; init; }
    public bool ReplayPlaying { get; init; }
}

internal static class ProfileSwitchGate
{
    /// <summary>安全时才允许换界面；否则返回可读原因供日志暂缓。</summary>
    public static bool CanSwitchNow(in ProfileSwitchConditions c, out string reason)
    {
        if (c.Drawing) { reason = "正在书写"; return false; }
        if (c.UiCapturing) { reason = "界面指针捕获中"; return false; }
        if (c.TextEditing) { reason = "文本框编辑中"; return false; }
        if (c.CaptureActive) { reason = "截图取景中"; return false; }
        if (c.ColorPickActive) { reason = "吸管取色中"; return false; }
        if (c.LibraryPlacement) { reason = "收藏落点放置中"; return false; }
        if (c.ReplayPlaying) { reason = "回放播放中"; return false; }
        reason = "";
        return true;
    }
}

/// <summary>引擎里 Profile 请求/待办状态的组合对象（不往 Engine 摊散字段）。</summary>
internal sealed class ProfileSwitchState
{
    public string RequestedId = "";
    public string PendingId = "";
    public bool DeferLogged;
}
