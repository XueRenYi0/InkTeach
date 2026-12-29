// [职责] 从引擎里拆出去的功能（回放、课堂卡片）共同要借的几样东西。

namespace InkEngine;

/// <summary>
/// 拆出去的功能**只通过这类接口**用引擎：它到底依赖什么，看接口就知道；自检里也能换成假的。
/// 各功能自己还要的，在自己的接口里加（<see cref="IReplayHost"/>、<see cref="IClassroomHost"/>）。
/// </summary>
internal interface IOverlayHost
{
    double NowMs { get; }
    /// <summary>逻辑像素 → 物理像素（含界面大小档）。</summary>
    float UiUnit { get; }
    /// <summary>主屏矩形（物理像素，屏幕坐标）。</summary>
    RectF ScreenRect { get; }
    /// <summary>要一帧。</summary>
    void RequestFrame();
}
