// [职责] 让宿主界面（InkUi）把主图标表注入展台渲染器的挂钩。
// [测试] 展台出图（--doccamshow）会走同一条注入路径

using Vortice.Direct2D1;

namespace InkEngine;

/// <summary>
/// **图标注入点**（2026-12-06）。
///
/// 背景：主程序界面层（InkUi）已有一张统一的 24×24 图标表 `IconAtlas`
/// （Fluent UI，1.5 描边、圆头圆角）。展台渲染器在 InkEngine 层，
/// 而 InkUi 引用 InkEngine、不能反向引用，所以这里留一个公开挂钩：
/// 界面启动时把 `IconAtlas.Draw` 塞进来，展台底栏就和主界面用**同一套图标**了。
///
/// 之前展台自己手画了一套 15×13 网格、1.65 描边的图标，和主程序并排看线条粗细不一样。
/// 这个钩子就是为了消掉那套。
/// </summary>
public static class DocCamIconHook
{
    /// <summary>
    /// 绘制一个图标。参数：设备上下文、图标名、左上角 X/Y、边长、画刷。
    /// 为 null 时展台退回自己那几张"上游图标库没有"的自绘图标（暂停/对比/菜单/定时）。
    /// </summary>
    public static Action<ID2D1DeviceContext, string, float, float, float, ID2D1Brush> Painter;
}
