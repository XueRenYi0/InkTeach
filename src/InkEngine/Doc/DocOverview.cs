// [职责] 文档概览页面缩略图侧栏：状态管理、输入交互、接输入小窗（副屏透传下可点击/滚轮）与引擎胶水。
// [测试] --unittest DocOverview

using System;
using System.Collections.Generic;

namespace InkEngine;

/// <summary>文档概览侧栏的运行时状态与缩略图缓存持有者。</summary>
internal sealed class DocOverviewController : IDisposable
{
    public bool Open;
    public bool PrefsLoaded;
    public DocOverviewDock Dock = DocOverviewDock.Left;
    public DocOverviewScreen Screen = DocOverviewScreen.Primary;
    public float ScrollY;
    public int LastFollowPage = -1;
    public DocOverviewHit Hover = new(DocOverviewHitKind.None);
    public DocOverviewHit Pressed = new(DocOverviewHitKind.None);
    public bool Capturing;
    public bool DraggingScroll;
    public double LastPointerDownMs;

    /// <summary>穿透 / 副屏让开模式下接收点击与滚轮的 1/255 透明小窗。</summary>
    public CardInputWindow Input { get; } = new("InkTeachDocOverviewInput", "文档概览");

    /// <summary>惰性后台缩略图缓存（打开侧栏时才按需启动后台线程）。</summary>
    public DocThumbnailCache Thumbs { get; private set; }

    public DocThumbnailCache EnsureThumbs() => Thumbs ??= new DocThumbnailCache();

    public void DisposeThumbs()
    {
        Thumbs?.Dispose();
        Thumbs = null;
    }

    public void ResetInteraction()
    {
        Hover = new(DocOverviewHitKind.None);
        Pressed = new(DocOverviewHitKind.None);
        Capturing = false;
        DraggingScroll = false;
    }

    public void Dispose()
    {
        DisposeThumbs();
        Input.Destroy();
        Open = false;
        ResetInteraction();
    }
}

public partial class InkEngine
{
    internal readonly DocOverviewController DocOverview = new();

    private readonly List<RectF> _docOverviewMonitorsScratch = new(4);

    /// <summary>文档概览侧栏这一刻是否应当绘制并接收输入。</summary>
    internal bool DocOverviewVisibleNow
        => DocOverview.Open && DocView.IsOpen && !BoardOn && !PptMode
        && !DocCam.Active && !CaptureActive && !ColorPickActive;

    /// <summary>文档菜单「文档概览」开关入口。</summary>
    internal void ToggleDocOverviewFromUi()
    {
        if (!DocView.IsOpen || BoardOn || PptMode) return;
        EnsureDocOverviewPrefsLoaded();
        if (DocOverview.Open)
        {
            CloseDocOverview(releaseThumbs: false);
            return;
        }
        DocOverview.Open = true;
        DocOverview.LastFollowPage = -1;
        DocOverview.ResetInteraction();
        BindDocOverviewThumbs();
        var m = DocOverviewLayoutNow();
        DocOverview.ScrollY = DocOverviewLayout.EnsurePageVisible(m, Math.Max(0, BarPageNow - 1), DocOverview.ScrollY);
        DocOverview.LastFollowPage = BarPageNow;
        SyncDocOverviewInputWindow();
        _dirty = true;
    }

    /// <summary>关闭文档概览侧栏（关文档时同时释放缩略图后台线程，必须在 _pdfDoc.Dispose 之前）。</summary>
    internal void CloseDocOverview(bool releaseThumbs = false)
    {
        bool wasOpen = DocOverview.Open;
        DocOverview.Open = false;
        DocOverview.ResetInteraction();
        DocOverview.Input.Hide();
        if (releaseThumbs)
        {
            DocOverview.DisposeThumbs();
            DocOverview.ScrollY = 0f;
            DocOverview.LastFollowPage = -1;
        }
        if (wasOpen) _dirty = true;
    }

    /// <summary>把当前打开的文档绑定到缩略图缓存（惰性：只有开侧栏时才会请求后台渲染）。</summary>
    private void BindDocOverviewThumbs()
    {
        if (!DocView.IsOpen) return;
        var cache = DocOverview.EnsureThumbs();
        cache.Open(
            DocView.Count,
            pageIndex =>
            {
                var spec = DocView.At(pageIndex)?.Spec;
                return spec != null ? (spec.OutW, spec.OutH) : (0, 0);
            },
            RenderDocOverviewThumbnail,
            WakeForDocPage);
    }

    /// <summary>后台线程渲染单页缩略图（PDFium 已有 Pdfium.Gate 锁；图片走 GDI+ 裁切缩放）。</summary>
    private byte[] RenderDocOverviewThumbnail(int pageIndex, int thumbW, int thumbH)
    {
        var spec = DocView.At(pageIndex)?.Spec;
        if (spec == null) return null;
        byte[] buf = spec.Kind switch
        {
            1 => _pdfDoc?.RenderPage(spec.SourceIndex, thumbW, thumbH),
            0 => DocImageSource.RenderSpec(new DocPages.Spec
            {
                Kind = 0,
                Source = spec.Source,
                SourceIndex = spec.SourceIndex,
                SrcX = spec.SrcX, SrcY = spec.SrcY,
                SrcW = spec.SrcW, SrcH = spec.SrcH,
                OutW = thumbW, OutH = thumbH,
                RenderW = thumbW, RenderH = thumbH,
            }),
            _ => null,
        };
        if (DocDarkEye && buf != null) DocColorInvert.ApplyInPlace(buf);
        return buf;
    }

    private void EnsureDocOverviewPrefsLoaded()
    {
        if (DocOverview.PrefsLoaded) return;
        DocOverview.PrefsLoaded = true;
        string dock = GetUiPref("docOverviewDock");
        DocOverview.Dock = dock == "right" ? DocOverviewDock.Right : DocOverviewDock.Left;
        string scr = GetUiPref("docOverviewScreen");
        if (scr == "primary") DocOverview.Screen = DocOverviewScreen.Primary;
        else if (scr == "secondary") DocOverview.Screen = DocOverviewScreen.Secondary;
        else DocOverview.Screen = _windows.Count > 1 ? DocOverviewScreen.Secondary : DocOverviewScreen.Primary;
    }

    private IReadOnlyList<RectF> DocOverviewMonitorRects()
    {
        _docOverviewMonitorsScratch.Clear();
        if (_windows.Count > 0)
        {
            foreach (var w in _windows)
            {
                _docOverviewMonitorsScratch.Add(new RectF
                {
                    MinX = w.OriginX, MinY = w.OriginY,
                    MaxX = w.OriginX + w.Width, MaxY = w.OriginY + w.Height,
                });
            }
        }
        else
        {
            _docOverviewMonitorsScratch.Add(ScreenRectPhysical());
        }
        return _docOverviewMonitorsScratch;
    }

    /// <summary>当前帧文档概览侧栏的屏幕几何。</summary>
    internal DocOverviewMetrics DocOverviewLayoutNow()
    {
        EnsureDocOverviewPrefsLoaded();
        var monitors = DocOverviewMonitorRects();
        var m = DocOverviewLayout.Compute(monitors, UiUnit, DocOverview.Dock, DocOverview.Screen,
                                          DocView.Count, DocOverview.ScrollY);
        DocOverview.ScrollY = m.ScrollY;
        return m;
    }

    /// <summary>当前帧文档概览侧栏的外框（不可见时返回空矩形）。</summary>
    internal RectF DocOverviewRectNow() => DocOverviewVisibleNow ? DocOverviewLayoutNow().Panel : RectF.Empty;

    internal bool DocOverviewContains(float x, float y)
        => DocOverviewVisibleNow && DocOverviewLayoutNow().Panel.Contains(x, y);

    /// <summary>侧栏当前是否落在一扇"已让开（透传）"的副屏覆盖窗上。</summary>
    internal bool IsDocOverviewOnYieldingScreen()
    {
        if (!DocOverviewVisibleNow || _windows.Count <= 1) return false;
        var m = DocOverviewLayoutNow();
        if (!m.OnSecondary) return false;
        foreach (var w in _windows)
        {
            if (w.OriginX == (int)MathF.Round(m.TargetScreen.MinX)
                && w.OriginY == (int)MathF.Round(m.TargetScreen.MinY))
                return DocSecondaryYield(w);
        }
        return false;
    }

    /// <summary>
    /// 同步文档概览的接输入小窗：全局穿透或侧栏位于透传副屏时铺在侧栏位置上，
    /// 让副屏其余区域继续透明穿透、只让侧栏自己接住点击与滚轮。
    /// </summary>
    internal void SyncDocOverviewInputWindow()
    {
        bool needInput = DocOverviewVisibleNow && (PassThrough || IsDocOverviewOnYieldingScreen());
        if (!needInput)
        {
            DocOverview.Input.Hide();
            return;
        }
        if (EnsureCardInputWindow(DocOverview.Input))
            DocOverview.Input.ShowAt(DocOverviewLayoutNow().Panel);
    }

    /// <summary>跟随当前页码（只在翻页改变时自动滚动，不打断用户手动翻看缩略图）。</summary>
    internal void SyncDocOverviewFollowPage(in DocOverviewMetrics m)
    {
        int cur = BarPageNow;
        if (cur == DocOverview.LastFollowPage) return;
        DocOverview.LastFollowPage = cur;
        float next = DocOverviewLayout.EnsurePageVisible(m, Math.Max(0, cur - 1), DocOverview.ScrollY);
        if (MathF.Abs(next - DocOverview.ScrollY) > 0.5f)
            DocOverview.ScrollY = next;
    }

    /// <summary>按当前可见页区间请求后台生成缩略图（前后各多预取 2 页）。</summary>
    internal void RequestDocOverviewThumbs(in DocOverviewMetrics m)
    {
        if (m.PageCount <= 0 || m.LastVisible < m.FirstVisible) return;
        if (DocOverview.Thumbs == null) BindDocOverviewThumbs();
        DocOverview.Thumbs?.RequestRange(m.FirstVisible - 2, m.LastVisible + 2);
    }

    internal bool DocOverviewPointerDown(float x, float y)
    {
        if (!DocOverviewVisibleNow) return false;
        var m = DocOverviewLayoutNow();
        var hit = DocOverviewLayout.HitTest(in m, x, y);
        if (hit.Kind == DocOverviewHitKind.None) return false;
        DocOverview.Hover = hit;
        DocOverview.Pressed = hit;
        if (hit.Kind == DocOverviewHitKind.ScrollbarTrack)
        {
            DocOverview.DraggingScroll = true;
            DocOverview.ScrollY = DocOverviewLayout.ScrollFromTrackY(in m, y);
        }
        _dirty = true;
        return true;
    }

    internal bool DocOverviewPointerMove(float x, float y)
    {
        if (!DocOverviewVisibleNow) return false;
        var m = DocOverviewLayoutNow();
        if (DocOverview.DraggingScroll)
        {
            float next = DocOverviewLayout.ScrollFromTrackY(in m, y);
            if (MathF.Abs(next - DocOverview.ScrollY) > 0.5f)
            {
                DocOverview.ScrollY = next;
                _dirty = true;
            }
            return true;
        }
        var hit = DocOverviewLayout.HitTest(in m, x, y);
        if (hit != DocOverview.Hover)
        {
            DocOverview.Hover = hit;
            _dirty = true;
        }
        return hit.Kind != DocOverviewHitKind.None;
    }

    internal bool DocOverviewPointerUp(float x, float y)
    {
        if (!DocOverviewVisibleNow) { DocOverview.ResetInteraction(); return false; }
        var m = DocOverviewLayoutNow();
        var pressed = DocOverview.Pressed;
        bool wasDrag = DocOverview.DraggingScroll;
        DocOverview.Pressed = new(DocOverviewHitKind.None);
        DocOverview.DraggingScroll = false;
        if (wasDrag) { _dirty = true; return true; }

        var hit = DocOverviewLayout.HitTest(in m, x, y);
        DocOverview.Hover = hit;
        bool closeToleranceHit = pressed.Kind == DocOverviewHitKind.Close
            && (hit.Kind == DocOverviewHitKind.Close || m.CloseBtn.Inflate(4f * m.Unit).Contains(x, y));
        if (hit == pressed || closeToleranceHit)
        {
            switch (hit.Kind)
            {
                case DocOverviewHitKind.Page:
                    int page = hit.PageIndex + 1;
                    if (page >= 1 && page <= DocView.Count && page != BarPageNow)
                        BarGoto(page);
                    DocOverview.LastFollowPage = BarPageNow;
                    break;
                case DocOverviewHitKind.ToggleDock:
                    DocOverview.Dock = DocOverview.Dock == DocOverviewDock.Left
                        ? DocOverviewDock.Right : DocOverviewDock.Left;
                    SetUiPref("docOverviewDock", DocOverview.Dock == DocOverviewDock.Right ? "right" : "left");
                    SyncDocOverviewInputWindow();
                    break;
                case DocOverviewHitKind.ToggleScreen:
                    DocOverview.Screen = DocOverview.Screen == DocOverviewScreen.Primary
                        ? DocOverviewScreen.Secondary : DocOverviewScreen.Primary;
                    SetUiPref("docOverviewScreen", DocOverview.Screen == DocOverviewScreen.Secondary ? "secondary" : "primary");
                    SyncDocOverviewInputWindow();
                    break;
                case DocOverviewHitKind.Close:
                    CloseDocOverview(releaseThumbs: false);
                    break;
            }
        }
        _dirty = true;
        return hit.Kind != DocOverviewHitKind.None || pressed.Kind != DocOverviewHitKind.None;
    }

    internal bool DocOverviewHandleWheel(float x, float y, int delta)
    {
        if (!DocOverviewVisibleNow || delta == 0) return false;
        var m = DocOverviewLayoutNow();
        if (!m.Panel.Contains(x, y)) return false;
        float next = DocOverviewLayout.ScrollByWheel(in m, DocOverview.ScrollY, delta);
        if (MathF.Abs(next - DocOverview.ScrollY) > 0.5f)
        {
            DocOverview.ScrollY = next;
            _dirty = true;
        }
        return true;
    }

    /// <summary>文档概览接输入小窗的消息处理（支持副屏透传下的点击、拖动滚动条与滚轮）。</summary>
    private IntPtr DocOverviewInputWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        void SetPointerCanvas(float sx, float sy)
        {
            float cx = sx, cy = sy;
            ScreenToCanvas(ref cx, ref cy);
            PointerX = cx; PointerY = cy; PointerInside = true;
        }
        switch (msg)
        {
            case Native.WM_NCHITTEST: _cntNcHitTest++; _cntNcHitClient++; return new IntPtr(Native.HTCLIENT);
            case Native.WM_MOUSEACTIVATE: return new IntPtr(Native.MA_NOACTIVATE);
            case Native.WM_POINTERACTIVATE: return new IntPtr(Native.PA_NOACTIVATE);
            case Native.WM_SETCURSOR: ApplyCursor(force: true); return new IntPtr(1);
            case Native.WM_ERASEBKGND: return new IntPtr(1);
            case Native.WM_PAINT:
                Native.BeginPaint(hWnd, out var ps); Native.EndPaint(hWnd, ref ps); return IntPtr.Zero;
            case Native.WM_MOUSEWHEEL:
            {
                int delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
                Native.GetCursorPos(out var pt);
                DocOverviewHandleWheel(pt.X, pt.Y, delta);
                return IntPtr.Zero;
            }
            case Native.WM_POINTERDOWN:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (!ReadPointer(id, out float sx, out float sy, out _, out _, out uint ptype)) return IntPtr.Zero;
                StampInput(); _cntDown++; LastPointerType = ptype;
                DocOverview.LastPointerDownMs = NowMs;
                SetPointerCanvas(sx, sy);
                if (DocOverviewPointerDown(sx, sy))
                {
                    _drawing = false;
                    DocOverview.Capturing = true;
                    Native.SetCapture(hWnd);
                }
                _dirty = true; ApplyCursor();
                return IntPtr.Zero;
            }
            case Native.WM_POINTERUPDATE:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (!ReadPointer(id, out float sx, out float sy, out _, out _, out uint ptype)) return IntPtr.Zero;
                StampInput(); _cntMove++; LastPointerType = ptype;
                SetPointerCanvas(sx, sy);
                DocOverviewPointerMove(sx, sy);
                _dirty = true; ApplyCursor();
                return IntPtr.Zero;
            }
            case Native.WM_POINTERUP:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (ReadPointer(id, out float sx, out float sy, out _, out _, out _))
                {
                    StampInput(); _cntUp++;
                    SetPointerCanvas(sx, sy);
                    if (DocOverview.Capturing) { DocOverview.Capturing = false; DocOverviewPointerUp(sx, sy); }
                }
                Native.ReleaseCapture();
                _drawing = false; _dirty = true; ApplyCursor();
                return IntPtr.Zero;
            }
            case Native.WM_POINTERLEAVE:
                if (!DocOverview.Capturing && DocOverview.Hover.Kind != DocOverviewHitKind.None)
                {
                    DocOverview.Hover = new(DocOverviewHitKind.None);
                    _dirty = true;
                }
                return IntPtr.Zero;
            case Native.WM_POINTERCAPTURECHANGED:
            case 0x0215u /* WM_CAPTURECHANGED */:
                _cntCaptureLost++;
                DocOverview.ResetInteraction();
                _dirty = true;
                return IntPtr.Zero;
            case Native.WM_LBUTTONDOWN: return DocOverviewInputLeftButtonDown(hWnd, lParam);
            case Native.WM_MOUSEMOVE: return DocOverviewInputMouseMove(hWnd, lParam);
            case Native.WM_LBUTTONUP: return DocOverviewInputLeftButtonUp(hWnd, lParam);
            default:
                return Native.DefWindowProc(hWnd, msg, wParam, lParam);
        }
    }

    /// <summary>WM_LBUTTONDOWN 兜底：部分红外一体机触摸降级成鼠标左键；150ms 内刚收过 WM_POINTERDOWN 则跳过防双触。</summary>
    private IntPtr DocOverviewInputLeftButtonDown(IntPtr hWnd, IntPtr lParam)
    {
        if (NowMs - DocOverview.LastPointerDownMs < 150) return IntPtr.Zero;
        ClientLParamToScreen(hWnd, lParam, out float sx, out float sy);
        float cx = sx, cy = sy; ScreenToCanvas(ref cx, ref cy);
        PointerX = cx; PointerY = cy; PointerInside = true;
        if (DocOverviewPointerDown(sx, sy))
        {
            _drawing = false;
            DocOverview.Capturing = true;
            Native.SetCapture(hWnd);
        }
        _dirty = true; ApplyCursor();
        return IntPtr.Zero;
    }

    /// <summary>WM_MOUSEMOVE 兜底：鼠标拖动滚动条或悬停高亮。</summary>
    private IntPtr DocOverviewInputMouseMove(IntPtr hWnd, IntPtr lParam)
    {
        if (NowMs - DocOverview.LastPointerDownMs < 150 && !DocOverview.Capturing) return IntPtr.Zero;
        ClientLParamToScreen(hWnd, lParam, out float sx, out float sy);
        float cx = sx, cy = sy; ScreenToCanvas(ref cx, ref cy);
        PointerX = cx; PointerY = cy; PointerInside = true;
        DocOverviewPointerMove(sx, sy);
        _dirty = true; ApplyCursor();
        return IntPtr.Zero;
    }

    /// <summary>WM_LBUTTONUP 兜底：只有按下归过文档概览（Capturing）才收尾并放开捕获。</summary>
    private IntPtr DocOverviewInputLeftButtonUp(IntPtr hWnd, IntPtr lParam)
    {
        if (!DocOverview.Capturing) return IntPtr.Zero;
        DocOverview.Capturing = false;
        ClientLParamToScreen(hWnd, lParam, out float sx, out float sy);
        float cx = sx, cy = sy; ScreenToCanvas(ref cx, ref cy);
        PointerX = cx; PointerY = cy; PointerInside = true;
        DocOverviewPointerUp(sx, sy);
        Native.ReleaseCapture();
        _drawing = false; _dirty = true; ApplyCursor();
        return IntPtr.Zero;
    }
}
