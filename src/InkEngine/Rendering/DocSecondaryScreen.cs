// [职责] 双屏文档模式：副屏不铺文档的"纸"、鼠标穿透的纯判定（2027-01 反馈：双屏上课时副屏整块变白盖住视频）。
// [测试] --unittest DocSecondaryScreen

namespace InkEngine;

public partial class InkEngine
{
    private long PassThroughModeStyle => PassMode switch
    {
        PassThroughMode.ExTransparent => Native.WS_EX_TRANSPARENT,
        PassThroughMode.LayeredTransparent => Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED,
        _ => 0,
    };

    /// <summary>
    /// 双屏文档模式：这扇副屏覆盖窗这一刻要不要让开（透明 + 鼠标穿透）。
    /// 见 <see cref="DocSecondaryScreen"/>。
    /// </summary>
    internal bool DocSecondaryYield(OverlayWindow w)
        => DocSecondaryScreen.ShouldYield(_windows.Count, w.OriginX, w.OriginY,
                                          DocView.IsOpen, BoardOn, DocCam.Active,
                                          PassThrough, CaptureActive || ColorPickActive);

    /// <summary>有没有任何一扇副屏覆盖窗正在让开（界面接输入小窗据此决定要不要留着）。</summary>
    internal bool AnyDocSecondaryYield()
    {
        if (_windows.Count <= 1 || !DocView.IsOpen || BoardOn || PassThrough) return false;
        foreach (var w in _windows)
            if (DocSecondaryYield(w)) return true;
        return false;
    }

    /// <summary>
    /// 这一扇窗该带的穿透样式：全局穿透时按 PassMode；否则副屏在文档模式下让开时，
    /// 也按同一套样式穿透（PassMode 是"只靠命中测试"时，副屏仍要 WS_EX_TRANSPARENT，
    /// 因为 HTTRANSPARENT 只在同一线程内往下找窗口，跨进程点不到）。
    /// </summary>
    private long PassThroughStyleFor(OverlayWindow w)
    {
        if (PassThrough) return PassThroughWindowStyle;
        if (!DocSecondaryYield(w)) return 0;
        long style = PassThroughModeStyle;
        return style != 0 ? style : Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED;
    }

    /// <summary>
    /// 每帧一次：让每扇覆盖窗的穿透样式和"此刻该不该穿透"对上。
    /// 文档打开 / 关闭、白板开关这些路径很多，逐个挂钩容易漏；这里只读样式、
    /// 不一样才改，稳态下每扇窗一次 GetWindowLongPtr，没有别的开销。
    /// </summary>
    internal void SyncDocSecondaryPassThrough()
    {
        if (_windows.Count <= 1 && !_docSecondaryYieldApplied) return;   // 单屏：不碰
        const long clear = Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED;
        bool any = false;
        foreach (var w in _windows)
        {
            long want = PassThroughStyleFor(w);
            long ex = Native.GetWindowLongPtr(w.Hwnd, Native.GWL_EXSTYLE).ToInt64();
            if ((ex & clear) != want) ApplyPassThroughStyle(w);
            if (!PassThrough && want != 0) any = true;
        }
        _docSecondaryYieldApplied = any;
    }

    /// <summary>上一帧有没有副屏因为文档模式而让开（单屏快速返回用）。</summary>
    private bool _docSecondaryYieldApplied;
}

/// <summary>
/// 双屏文档模式下，副屏覆盖窗要不要"让开"（不铺文档的纸 + 鼠标穿透）。**纯判定**，单测直接钉住。
///
/// 背景：文档（PDF / 图片）的页锚在**主屏中心**（见 DocImport.PrimaryScreenCenterX），
/// 页只铺主屏；但文档的白"纸"以前铺满每一扇覆盖窗，副屏整块变白。
/// 现在文档模式下副屏覆盖窗：
///   · 底色改成全透明（<see cref="OverlayWindow"/> 的 BoardBrush），副屏露出下面的程序；
///   · 窗口加上和"穿透"同一套扩展样式（WS_EX_TRANSPARENT），鼠标 / 笔直接落到副屏下层程序；
///     副屏上的工具条 / 浮动条仍由它们各自的"接输入小窗"接收点击。
///
/// 不生效的情形（保持原样）：
///   · 单屏（只有一扇覆盖窗）；
///   · 主屏那扇窗（Windows 主屏原点恒为 (0,0)）；
///   · 白板开着（白板是另一张纸，照旧铺满所有屏）；
///   · 展台开着；截图 / 吸管这类整屏模态期间（那一下必须归我们）；
///   · 全局穿透已经打开（所有屏本来就穿透）。
/// </summary>
internal static class DocSecondaryScreen
{
    /// <summary>这扇覆盖窗是不是主屏那扇（Windows 主屏左上角恒为屏幕坐标 (0,0)）。</summary>
    public static bool IsPrimaryWindow(int originX, int originY) => originX == 0 && originY == 0;

    /// <summary>文档模式下，副屏覆盖窗这一刻要不要让开（透明 + 穿透）。</summary>
    public static bool ShouldYield(int windowCount, int originX, int originY,
                                   bool docOpen, bool boardOn, bool docCamActive,
                                   bool passThrough, bool modalCapture)
    {
        if (windowCount <= 1) return false;            // 单屏：行为和以前一个像素不差
        if (IsPrimaryWindow(originX, originY)) return false;
        if (!docOpen || boardOn || docCamActive) return false;
        if (passThrough || modalCapture) return false;
        return true;
    }

    /// <summary>
    /// 只看"画不画纸"：全局穿透时纸本来就不画，这里不把 passThrough 算进去，
    /// 免得进出穿透时副屏底色判定来回翻。
    /// </summary>
    public static bool PaperHidden(int windowCount, int originX, int originY,
                                   bool docOpen, bool boardOn, bool docCamActive)
        => ShouldYield(windowCount, originX, originY, docOpen, boardOn, docCamActive,
                       passThrough: false, modalCapture: false);
}
