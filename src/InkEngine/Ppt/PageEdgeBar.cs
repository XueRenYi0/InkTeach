// [职责] 边缘翻页条的运行期状态：悬停高亮 + 穿透下的"接输入小窗"（左右各一块）。
// [入口] 引擎每帧 StepPageEdge()；窗口过程转 WM_* 到 PageEdgeInputWndProc()；绘制读 Alpha / HoverCell。
// [读写状态] 只持有自己的（开关、两块输入小窗句柄、悬停格、脏区记忆）。
// [落盘 Key] ui.pageEdge（**默认开**；关 = "0"，老版本 "1" 兼容；2026-12-16 改）。
// [测试] --ppttest（几何 + 上/下翻各点一次 + 穿透下的输入小窗）

using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>
/// **屏幕左右边缘整页翻页条**的运行期状态（2026-11-25，自研；几何见 <see cref="PageEdge"/>）。
///
/// 为什么是一个独立对象、而不是 Engine / Overlay 的私有字段（ADR-005 D3）：
/// 新功能不许再往那几个巨石里堆私有字段，需要状态就新建组合对象。
///
/// 三件事：
///   1. **悬停高亮**：指针落在哪一格，那一格加深；整组不再做透明度显隐——
///      用户 2026-12-15 要求它和工具栏一样**始终可见**（触屏没有 hover，
///      几乎透明等于没有）。窗口整体透明度由 DirectComposition 统一缩放。
///   2. **穿透下的接输入小窗**：穿透靠 `WS_EX_TRANSPARENT`，系统**跳过命中测试**
///      （连 WM_NCHITTEST 都不问），所以"看得见的一块就是点得到的"在穿透下不成立。
///      界面面板 / PPT 条都是靠一块 1/255 透明的独立小窗解决的，这里照抄同一套。
///      ⚠ **必须左右各一块**：两块整组隔着整块屏幕，合成一块外接矩形会把中间
///      一整条横带都吃掉（穿透下老师就点不到 PPT 了）。
///      ⚠ PR 那个实现最大的坑就在这里：只加了 NCHITTEST 豁免，穿透下整条是死的，
///      而且点击会漏给下层 PowerPoint。
///   3. **按下即翻页**：和 PPT 条的左右箭头一致（触屏没有 hover，按下就生效最跟手）。
/// </summary>
internal sealed class PageEdgeBar : IDisposable
{
    /// <summary>设置里开着吗（"ui.pageEdge" ≠ "0"）。**默认开**（2026-12-16 起）。</summary>
    internal bool Enabled;

    /// <summary>是否由用户/测试显式开关过（新位置模式下用于覆盖默认隐藏冗余旧 PageEdge）。</summary>
    internal bool EnabledExplicit;

    /// <summary>活跃侧位掩码：1 = 左侧，2 = 右侧，3 = 两侧（默认），0 = 无。</summary>
    internal int ActiveSideMask = 3;

    /// <summary>这一次按下归翻页条（松手要由它收尾、放开捕获）。</summary>
    internal bool Capturing;

    /// <summary>指针落在哪一格（100＋格号 = 左，200＋格号 = 右；-1 = 没落）。</summary>
    internal int HoverCell = -1;

    /// <summary>
    /// 绘制用的不透明度：**恒为 1**。整组跟着窗口整体透明度一起淡，
    /// 和工具栏同一层，不再额外压暗（用户 2026-12-15 定；旧版 10% 让触屏看不见）。
    /// </summary>
    internal float Alpha => 1f;

    // ---- 指针位置（鼠标靠它算"靠近"，手指靠按下）----
    private float _lastX, _lastY;
    private bool _lastValid;
    private bool _wasNear;

    /// <summary>指针进了"靠近就会显形"那一圈（自检 / 调试看）。</summary>
    internal bool NearForTest(in RectF screen, float dpi)
        => _lastValid && PageEdge.Near(_lastX, _lastY, screen, dpi);

    /// <summary>
    /// 记一个指针位置（覆盖层 / 接输入小窗的移动消息都走这里）。
    /// 返回 true = "靠近"的状态变了（调用方要出帧，让显隐动画动起来）。
    /// </summary>
    internal bool SideActive(bool left)
        => ((left ? 1 : 2) & ActiveSideMask) != 0;

    private bool NearActive(float x, float y, in Vector2 leftOrigin, in Vector2 rightOrigin, float dpi)
        => (SideActive(true) && PageEdge.Near(x, y, leftOrigin, dpi))
        || (SideActive(false) && PageEdge.Near(x, y, rightOrigin, dpi));

    internal bool Track(float x, float y, in Vector2 leftOrigin, in Vector2 rightOrigin, float dpi)
    {
        _lastX = x; _lastY = y; _lastValid = true;
        bool nearBefore = _wasNear;
        int hoverBefore = HoverCell;
        UpdateHover(leftOrigin, rightOrigin, dpi);
        _wasNear = NearActive(x, y, leftOrigin, rightOrigin, dpi);
        return _wasNear != nearBefore || HoverCell != hoverBefore;
    }

    /// <summary>指针走了（鼠标离开覆盖层）：不再算"靠近"。</summary>
    internal void PointerLeft()
    {
        _lastValid = false;
        _wasNear = false;
        HoverCell = -1;
    }

    private void UpdateHover(in Vector2 leftOrigin, in Vector2 rightOrigin, float dpi)
    {
        (HoverCell, _wasNear) = HitTest(_lastX, _lastY, _lastValid, leftOrigin, rightOrigin, dpi, ActiveSideMask);
    }

    /// <summary>命中 + "靠近"一起算（两条消息都问同一份判据）。</summary>
    internal static (int Hover, bool Near) HitTest(float x, float y, bool valid,
        in Vector2 leftOrigin, in Vector2 rightOrigin, float dpi)
        => HitTest(x, y, valid, leftOrigin, rightOrigin, dpi, 3);

    internal static (int Hover, bool Near) HitTest(float x, float y, bool valid,
        in Vector2 leftOrigin, in Vector2 rightOrigin, float dpi, int sideMask)
    {
        if (!valid) return (-1, false);
        bool allowLeft = (sideMask & 1) != 0, allowRight = (sideMask & 2) != 0;
        int cell = -1;
        int side = 0;
        if (allowLeft && PageEdge.GroupRectAt(leftOrigin.X, leftOrigin.Y, dpi).Contains(x, y)) side = -1;
        else if (allowRight && PageEdge.GroupRectAt(rightOrigin.X, rightOrigin.Y, dpi).Contains(x, y)) side = 1;
        if (side != 0)
        {
            cell = PageEdge.CellAt(x, y, side < 0 ? leftOrigin : rightOrigin, dpi);
            // 落在两格之间的缝里：CellAt 给 -1，整组仍然算"在这条上"，悬停收掉而已。
            cell = side < 0 ? 100 + cell : 200 + cell;
            if (cell is 99 or 199) cell = -1;
        }
        bool near = (allowLeft && PageEdge.Near(x, y, leftOrigin, dpi))
                 || (allowRight && PageEdge.Near(x, y, rightOrigin, dpi));
        return (cell, near);
    }

    /// <summary>按下：这一下归条（记成"按着"，显形立即开始）。</summary>
    internal void Press(float x, float y, in Vector2 leftOrigin, in Vector2 rightOrigin, float dpi)
    {
        Capturing = true;
        _lastX = x; _lastY = y; _lastValid = true;
        UpdateHover(leftOrigin, rightOrigin, dpi);
    }
    /// <summary>抬手：只清"按着"（翻页在按下那一刻已经走了）。</summary>
    internal void Release() => Capturing = false;

    /// <summary>
    /// 推进一帧：算悬停格；显隐已改为常显，不再推进淡入淡出。
    /// <paramref name="visible"/> = 开关开着且当前模式允许（PPT 放映 / 白板）。
    /// </summary>
    internal void Step(bool visible, in Vector2 leftOrigin, in Vector2 rightOrigin, float dpi)
    {
        if (!visible)
        {
            HoverCell = -1;
            return;
        }

        // 鼠标：用系统光标位置算"靠近"（穿透下覆盖层收不到悬停消息，只能这么办）。
        // **按着的时候不覆盖**：手指 / 笔按下时系统光标可能停在别处，
        // 盖进来会让悬停格和"在附近"当场作废（松手前一瞬间高亮就没了）。
        if (!Capturing && Native.GetCursorPos(out var p))
        {
            _lastX = p.X; _lastY = p.Y; _lastValid = true;
            UpdateHover(leftOrigin, rightOrigin, dpi);
            _wasNear = NearActive(_lastX, _lastY, leftOrigin, rightOrigin, dpi);
        }
    }

    /// <summary>
    /// 上一帧画过的两块脏区（窗口坐标；由 Overlay 换算）。**左右分开存**：
    /// 合成一块外接矩形会变成"横跨整屏的一条带子"，每次悬停都要重画半个屏幕。
    /// 放组合对象里而不是 Overlay 的私有字段（ADR-005 D3）。
    /// </summary>
    internal RectF DirtyPrevL = RectF.Empty, DirtyPrevR = RectF.Empty;

    // ---- 穿透下的接输入小窗（1/255 透明，只收输入不画东西；左右各一块）----
    private readonly IntPtr[] _inputHwnd = new IntPtr[2];
    private readonly bool[] _inputShown = new bool[2];
    private readonly RectF[] _inputRect = { RectF.Empty, RectF.Empty };

    /// <summary>自检用：左 / 右输入小窗这一刻在不在（穿透下"点得到"的硬件前提）。</summary>
    internal bool InputShownForTest(int side)
        => side is >= 0 and < 2 && _inputShown[side] && _inputHwnd[side] != IntPtr.Zero;

    /// <summary>自检用：某一边小窗的位置（物理屏幕坐标）。</summary>
    internal RectF InputRectForTest(int side)
        => side is >= 0 and < 2 ? _inputRect[side] : RectF.Empty;

    /// <summary>截图时要一起藏起来的小窗（1/255 的一层灰拍进图里就是脏）。</summary>
    internal void AppendInputWindows(System.Collections.Generic.List<IntPtr> list)
    {
        for (int i = 0; i < 2; i++)
            if (_inputHwnd[i] != IntPtr.Zero) list.Add(_inputHwnd[i]);
    }

    /// <summary>这个句柄是不是我们的输入小窗（窗口过程分派 / "是不是自己的窗口"都要问）。</summary>
    internal bool IsInputWindow(IntPtr h)
        => h != IntPtr.Zero && (h == _inputHwnd[0] || h == _inputHwnd[1]);

    /// <summary>哪一边的小窗（0 = 左、1 = 右、-1 = 都不是）。</summary>
    internal int InputSideOf(IntPtr h)
        => h == _inputHwnd[0] ? 0 : h == _inputHwnd[1] ? 1 : -1;

    /// <summary>
    /// 把两块输入小窗各铺在自己那一边的整组上（没有就收掉）。
    /// 每帧调一次，位置没变不动窗口。**只在穿透下需要**：不穿透时覆盖层自己就能收消息。
    /// </summary>
    internal void SyncInputWindows(IntPtr instance, string className,
                                   in Vector2 leftOrigin, in Vector2 rightOrigin, float dpi, bool needed)
    {
        for (int i = 0; i < 2; i++)
        {
            bool active = ((i == 0 ? 1 : 2) & ActiveSideMask) != 0;
            if (!needed || !active) { HideInputWindow(i); continue; }
            EnsureInputWindow(i, instance, className);
            if (_inputHwnd[i] == IntPtr.Zero) continue;

            var o = i == 0 ? leftOrigin : rightOrigin;
            var box = PageEdge.GroupRectAt(o.X, o.Y, dpi);
            if (_inputShown[i] && box.Equals(_inputRect[i])) continue;

            Native.SetWindowPos(_inputHwnd[i], Native.HWND_TOPMOST,
                (int)MathF.Floor(box.MinX), (int)MathF.Floor(box.MinY),
                Math.Max(1, (int)MathF.Ceiling(box.MaxX - box.MinX)),
                Math.Max(1, (int)MathF.Ceiling(box.MaxY - box.MinY)),
                Native.SWP_NOACTIVATE | (_inputShown[i] ? 0 : Native.SWP_SHOWWINDOW));
            _inputRect[i] = box;
            _inputShown[i] = true;
        }
    }

    private void EnsureInputWindow(int side, IntPtr instance, string className)
    {
        if (_inputHwnd[side] != IntPtr.Zero) return;
        long exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW
                     | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED;
        _inputHwnd[side] = Native.CreateWindowEx(exStyle, className,
            side == 0 ? "InkTeachPageEdgeInputL" : "InkTeachPageEdgeInputR",
            0x80000000L /*WS_POPUP*/, 0, 0, 1, 1,
            IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
        if (_inputHwnd[side] == IntPtr.Zero)
        {
            Console.WriteLine("边缘翻页条接输入小窗创建失败: " + Marshal.GetLastWin32Error()
                              + "（穿透模式下边缘翻页条会点不动）");
            return;
        }
        // 1/255 的不透明度：肉眼看不见，但对命中测试来说它**实实在在地在这**。
        Native.SetLayeredWindowAttributes(_inputHwnd[side], 0, 1, Native.LWA_ALPHA);
        Native.DisableSystemPressAndHold(_inputHwnd[side]);
    }

    private void HideInputWindow(int side)
    {
        if (_inputHwnd[side] != IntPtr.Zero && _inputShown[side])
            Native.ShowWindow(_inputHwnd[side], Native.SW_HIDE);
        _inputShown[side] = false;
        _inputRect[side] = RectF.Empty;
    }

    /// <summary>该收了：两块一起藏（悬停格也清掉，别留一个"亮着"的假状态）。</summary>
    internal void HideInputWindows()
    {
        HideInputWindow(0);
        HideInputWindow(1);
        HoverCell = -1;
        Capturing = false;
    }

    /// <summary>退出时把它收掉（窗口句柄要还给系统）。</summary>
    public void Dispose()
    {
        for (int i = 0; i < 2; i++)
        {
            if (_inputHwnd[i] == IntPtr.Zero) continue;
            Native.DestroyWindow(_inputHwnd[i]);
            _inputHwnd[i] = IntPtr.Zero;
            _inputShown[i] = false;
        }
        Capturing = false;
        HoverCell = -1;
    }

    /// <summary>周期性重申接输入小窗的置顶顺序（在覆盖层之上）。</summary>
    internal void ReassertTopmost(bool forcePromote = false)
    {
        for (int i = 0; i < 2; i++)
        {
            if (!_inputShown[i] || _inputHwnd[i] == IntPtr.Zero) continue;
            if (forcePromote)
                Native.SetWindowPos(_inputHwnd[i], Native.HWND_NOTOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            Native.SetWindowPos(_inputHwnd[i], Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }
    }

    // ---- 多屏屏幕矩形缓存（避免每帧绘制/命中多次 EnumWindows）----
    private RectF _cachedScreen;
    private double _cachedScreenAtMs = double.NegativeInfinity;
    private bool _cachedScreenPpt;
    private int _cachedScreenWinCount;

    /// <summary>
    /// 多屏下解析翻页条应该贴哪一块屏幕的物理矩形（500ms 节流缓存，防热路径反复 EnumWindows）。
    /// 放映时优先跟放映窗中心所在屏；非放映或找不到放映窗时跟包含主屏原点 (0,0) 的窗。
    /// </summary>
    internal RectF ResolveScreenRect(double nowMs, bool pptMode, IReadOnlyList<OverlayWindow> windows,
                                     float primaryW, float primaryH, RectF fallback)
    {
        if (windows == null || windows.Count <= 1) return fallback;
        if (!_cachedScreen.IsEmpty && _cachedScreenPpt == pptMode
            && _cachedScreenWinCount == windows.Count && nowMs - _cachedScreenAtMs < 500.0)
            return _cachedScreen;

        var rect = ComputeScreenRect(pptMode, windows, primaryW, primaryH, fallback);
        _cachedScreen = rect;
        _cachedScreenAtMs = nowMs;
        _cachedScreenPpt = pptMode;
        _cachedScreenWinCount = windows.Count;
        return rect;
    }

    private static RectF ComputeScreenRect(bool pptMode, IReadOnlyList<OverlayWindow> windows,
                                           float primaryW, float primaryH, RectF fallback)
    {
        if (windows == null || windows.Count <= 1) return fallback;

        static RectF WindowRect(OverlayWindow w) => new()
        {
            MinX = w.OriginX, MinY = w.OriginY,
            MaxX = w.OriginX + w.Width, MaxY = w.OriginY + w.Height,
        };
        static bool Contains(in RectF r, float x, float y)
            => x >= r.MinX && x < r.MaxX && y >= r.MinY && y < r.MaxY;

        if (pptMode)
        {
            var show = PptLaunch.FindShowWindow(out _);
            if (show != IntPtr.Zero && Native.GetWindowRect(show, out var sr))
            {
                float cx = (sr.Left + sr.Right) * 0.5f;
                float cy = (sr.Top + sr.Bottom) * 0.5f;
                foreach (var w in windows)
                {
                    var wr = WindowRect(w);
                    if (Contains(wr, cx, cy)) return wr;
                }
            }
        }

        foreach (var w in windows)
        {
            var wr = WindowRect(w);
            if (Contains(wr, 0f, 0f)) return wr;
        }
        if (primaryW > 0f && primaryH > 0f)
            return new RectF { MinX = 0f, MinY = 0f, MaxX = primaryW, MaxY = primaryH };
        return fallback;
    }
}
