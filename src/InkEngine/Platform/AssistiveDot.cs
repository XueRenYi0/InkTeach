// [职责] 常驻半透明悬浮呼出圆点（小白点）几何、停靠吸附、8 扇区配置持有与穿透输入小窗管理。
// [测试] --unittest RadialDot / --radialtest

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>常驻半透明悬浮呼出圆点（小白点）的组合状态对象（ADR-005 D3：不向 InkEngine 堆私有字段）。</summary>
internal sealed class AssistiveDotBar : IDisposable
{
    public const float Diameter = 44f;
    public const float Radius = Diameter * 0.5f;
    public const float EdgeMargin = 10f;
    public const float DragSlop = 6f;
    public const float IdleAlpha = 0.42f;
    public const float ActiveAlpha = 0.92f;

    internal bool Enabled;
    internal bool ShowRadialLabels;
    internal bool PreviewOn;
    internal int PreviewSector = -1;
    internal bool DockRight = true;
    internal float RatioX = 0.985f;
    internal float RatioY = 0.62f;

    internal bool Hovering;
    internal bool Pressed;
    internal bool Dragging;
    /// <summary>按下小白点的是哪根指针（多指触屏：别的手指的移动 / 抬起不归它）。</summary>
    internal uint PressId;
    internal bool Held => Pressed || Dragging;
    internal bool Owns(uint id) => Held && PressId == id;
    internal float PressX, PressY;
    internal float DragCenterX, DragCenterY;

    /// <summary>自定义 8 扇区动作 ID（存组合对象内，避免扩展 InkEngine 私有字段）。</summary>
    internal string[] Sectors = RadialCatalog.CloneDefault();

    /// <summary>自定义 8 扇区的逗号拼接缓存（每次修改/加载/重置同步更新，供 SnapshotState O(1) 零分配读取）。</summary>
    internal string SectorsRaw;

    private IntPtr _inputHwnd;
    private bool _inputShown;
    private RectF _inputRect = RectF.Empty;

    /// <summary>可见性：穿透 / 主条自动隐藏 / 桌面常驻时仍可见；截图、吸管、放置、扫码、回放、呼出盘时让路；
    /// 「呼出盘」总开关关着时也藏（2026-12-20）。</summary>
    internal bool IsVisible(InkEngine app)
        => app.RadialPaletteEnabled && Enabled && !app.RadialPaletteActive && !app.CaptureActive && !app.ColorPickActive
           && !app.LibraryPlacementMode && !app.FeedbackQrVisible && !app.Replay.Active;

    /// <summary>按下小白点：命中才吃；记下起始位置与圆心。</summary>
    internal bool PointerDown(InkEngine app, float sx, float sy, uint id = 0)
    {
        if (!IsVisible(app)) return false;
        var screen = app.AssistiveDotScreenRect();
        float dpi = app.UiUnit;
        if (!Contains(sx, sy, screen, dpi)) return false;
        Pressed = true;
        PressId = id;
        Dragging = false;
        Hovering = true;
        PressX = sx;
        PressY = sy;
        var c = Center(screen, dpi);
        DragCenterX = c.X;
        DragCenterY = c.Y;
        return true;
    }

    /// <summary>按住移动：超过 <see cref="DragSlop"/> 进入拖动；未按时只更新悬停。</summary>
    internal bool PointerMove(InkEngine app, float sx, float sy)
    {
        float dpi = app.UiUnit;
        if (Pressed || Dragging)
        {
            if (!Dragging && MathF.Abs(sx - PressX) + MathF.Abs(sy - PressY) >= DragSlop * dpi)
                Dragging = true;
            if (Dragging)
            {
                DragCenterX = sx;
                DragCenterY = sy;
                app._dirty = true;
                return true;
            }
            return true;
        }
        bool was = Hovering;
        Hovering = IsVisible(app) && Contains(sx, sy, app.AssistiveDotScreenRect(), dpi);
        if (Hovering != was) app._dirty = true;
        return Hovering;
    }

    /// <summary>抬起：拖动 = 吸边停靠并落盘；单击 = 在原地呼出 8 扇区圆盘。</summary>
    internal bool PointerUp(InkEngine app, float sx, float sy)
    {
        if (!Pressed && !Dragging) return false;
        if (Dragging)
        {
            CommitFreePos(sx, sy, app.AssistiveDotScreenRect(), app.UiUnit);
            app.SaveAssistiveDotPos();
            return true;
        }
        Pressed = false;
        if (!app.UiOverlayOpen) app.OpenRadialPaletteFromDot(sx, sy);
        return true;
    }

    /// <summary>呼出盘 / 小白点外接输入矩形（盘 + 扇区 + 四周对称投影留白；物理屏幕坐标）。</summary>
    internal static RectF RadialInputRect(float cx, float cy, float dpi)
    {
        float r = InkEngine.RadialRadiusLogical * dpi, pad = 24f * dpi;
        return new RectF
        {
            MinX = cx - r - pad, MinY = cy - r - pad,
            MaxX = cx + r + pad, MaxY = cy + r + pad,
        };
    }

    /// <summary>每帧推进：悬停 + 穿透下的接输入小窗（呼出盘展开时铺到盘外接矩形）。</summary>
    internal void Step(InkEngine app, IntPtr instance, string className)
    {
        bool vis = IsVisible(app);
        float dpi = app.UiUnit;
        if (app.PassThrough && app.RadialPaletteActive && app.RadialStickyNow)
        {
            float cx = app.CanvasToScreenX(app.RadialCenterX);
            float cy = app.CanvasToScreenY(app.RadialCenterY);
            SyncInputWindow(instance, className, RadialInputRect(cx, cy, dpi), true);
        }
        else if (vis && app.PassThrough && !app.UiOverlayOpen)
        {
            SyncInputWindow(instance, className, DotRect(app.AssistiveDotScreenRect(), dpi), true);
        }
        else if (_inputShown)
        {
            HideInputWindow();
        }

        if (vis && !Pressed && !Dragging && Native.GetCursorPos(out var p))
        {
            bool hover = Contains(p.X, p.Y, app.AssistiveDotScreenRect(), dpi);
            if (hover != Hovering) { Hovering = hover; app._dirty = true; }
        }
        else if (!vis && !Pressed && !Dragging && Hovering)
        {
            Hovering = false;
            app._dirty = true;
        }
    }

    internal void CancelGesture()
    {
        Pressed = false;
        Dragging = false;
        Hovering = false;
    }

    internal Vector2 Center(in RectF screen, float dpi)
    {
        float r = Radius * dpi;
        float m = EdgeMargin * dpi;
        float minX = screen.MinX + m + r, maxX = MathF.Max(minX, screen.MaxX - m - r);
        float minY = screen.MinY + m + r, maxY = MathF.Max(minY, screen.MaxY - m - r);
        if (Dragging)
            return new Vector2(Math.Clamp(DragCenterX, minX, maxX), Math.Clamp(DragCenterY, minY, maxY));
        float x = Math.Clamp(screen.MinX + (screen.MaxX - screen.MinX) * Math.Clamp(RatioX, 0f, 1f), minX, maxX);
        float y = Math.Clamp(screen.MinY + (screen.MaxY - screen.MinY) * Math.Clamp(RatioY, 0f, 1f), minY, maxY);
        return new Vector2(x, y);
    }

    internal RectF DotRect(in RectF screen, float dpi)
    {
        var c = Center(screen, dpi);
        float r = Radius * dpi;
        return new RectF { MinX = c.X - r, MinY = c.Y - r, MaxX = c.X + r, MaxY = c.Y + r };
    }

    internal bool Contains(float x, float y, in RectF screen, float dpi)
    {
        var c = Center(screen, dpi);
        float hitR = (Radius + 2f) * dpi;
        float dx = x - c.X, dy = y - c.Y;
        return dx * dx + dy * dy <= hitR * hitR;
    }

    internal void SnapToNearestEdge(float cx, float cy, in RectF screen, float dpi)
        => CommitFreePos(cx, cy, screen, dpi);

    internal void CommitFreePos(float cx, float cy, in RectF screen, float dpi)
    {
        float r = Radius * dpi, m = EdgeMargin * dpi;
        float minX = screen.MinX + m + r, maxX = MathF.Max(minX, screen.MaxX - m - r);
        float minY = screen.MinY + m + r, maxY = MathF.Max(minY, screen.MaxY - m - r);
        float x = Math.Clamp(cx, minX, maxX);
        float y = Math.Clamp(cy, minY, maxY);
        float w = MathF.Max(1f, screen.MaxX - screen.MinX);
        float h = MathF.Max(1f, screen.MaxY - screen.MinY);
        RatioX = Math.Clamp((x - screen.MinX) / w, 0f, 1f);
        RatioY = Math.Clamp((y - screen.MinY) / h, 0f, 1f);
        DockRight = RatioX >= 0.5f;
        Dragging = false;
        Pressed = false;
    }

    internal string SerializePos()
        => string.Create(CultureInfo.InvariantCulture, $"F:{RatioX:0.###},{RatioY:0.###}");

    internal void LoadPos(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return;
        int colon = raw.IndexOf(':');
        if (colon <= 0 || colon >= raw.Length - 1) return;
        char kind = char.ToUpperInvariant(raw[0]);
        if (kind == 'F')
        {
            string body = raw.Substring(colon + 1);
            int comma = body.IndexOf(',');
            if (comma <= 0 || comma >= body.Length - 1) return;
            if (!float.TryParse(body.AsSpan(0, comma), NumberStyles.Float, CultureInfo.InvariantCulture, out float rx)) return;
            if (!float.TryParse(body.AsSpan(comma + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float ry)) return;
            RatioX = Math.Clamp(rx, 0f, 1f);
            RatioY = Math.Clamp(ry, 0f, 1f);
            DockRight = RatioX >= 0.5f;
            return;
        }
        if (kind != 'L' && kind != 'R') return;
        if (!float.TryParse(raw.AsSpan(colon + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float oy))
            return;
        RatioX = kind == 'R' ? 1f : 0f;
        RatioY = Math.Clamp(oy, 0f, 1f);
        DockRight = kind == 'R';
    }

    internal bool IsInputWindow(IntPtr h) => h != IntPtr.Zero && h == _inputHwnd;

    internal void AppendInputWindow(List<IntPtr> list)
    {
        if (_inputHwnd != IntPtr.Zero) list.Add(_inputHwnd);
    }

    internal bool InputShownForTest => _inputShown && _inputHwnd != IntPtr.Zero;
    internal RectF InputRectForTest => _inputRect;

    internal void SyncInputWindow(IntPtr instance, string className, in RectF box, bool needed)
    {
        if (!needed || box.IsEmpty) { HideInputWindow(); return; }
        EnsureInputWindow(instance, className);
        if (_inputHwnd == IntPtr.Zero) return;
        if (_inputShown && box.Equals(_inputRect)) return;
        Native.SetWindowPos(_inputHwnd, Native.HWND_TOPMOST,
            (int)MathF.Floor(box.MinX), (int)MathF.Floor(box.MinY),
            Math.Max(1, (int)MathF.Ceiling(box.MaxX - box.MinX)),
            Math.Max(1, (int)MathF.Ceiling(box.MaxY - box.MinY)),
            Native.SWP_NOACTIVATE | (_inputShown ? 0 : Native.SWP_SHOWWINDOW));
        _inputRect = box;
        _inputShown = true;
    }

    internal void HideInputWindow()
    {
        if (_inputHwnd != IntPtr.Zero && _inputShown)
            Native.ShowWindow(_inputHwnd, Native.SW_HIDE);
        _inputShown = false;
        _inputRect = RectF.Empty;
        Pressed = false;
        Dragging = false;
        Hovering = false;
    }

    private void EnsureInputWindow(IntPtr instance, string className)
    {
        if (_inputHwnd != IntPtr.Zero) return;
        long exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW
                     | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED;
        _inputHwnd = Native.CreateWindowEx(exStyle, className, "InkTeachAssistiveDotInput",
            0x80000000L /*WS_POPUP*/, 0, 0, 1, 1,
            IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
        if (_inputHwnd == IntPtr.Zero) return;
        Native.SetLayeredWindowAttributes(_inputHwnd, 0, 1, Native.LWA_ALPHA);
        Native.DisableSystemPressAndHold(_inputHwnd);
    }

    /// <summary>周期性重申接输入小窗的置顶顺序（在覆盖层之上）。</summary>
    internal void ReassertTopmost(bool forcePromote = false)
    {
        if (!_inputShown || _inputHwnd == IntPtr.Zero) return;
        if (forcePromote)
            Native.SetWindowPos(_inputHwnd, Native.HWND_NOTOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        Native.SetWindowPos(_inputHwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    public void Dispose()
    {
        if (_inputHwnd != IntPtr.Zero)
        {
            Native.DestroyWindow(_inputHwnd);
            _inputHwnd = IntPtr.Zero;
        }
        _inputShown = false;
        _inputRect = RectF.Empty;
        CancelGesture();
    }
}
