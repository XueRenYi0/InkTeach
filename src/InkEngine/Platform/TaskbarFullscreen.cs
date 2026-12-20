// [职责] NativeAOT 零反射任务栏全屏登记（ITaskbarList2：AddTab / ActivateTab / MarkFullscreenWindow / DeleteTab）。
// [测试] --unittest WindowZOrder

using System;
using System.Runtime.InteropServices;

namespace InkEngine;

/// <summary>
/// 标准全屏应用窗的 Shell 登记入口：通过 NativeAOT 零反射 COM（CoCreateInstance + vtable 函数指针）
/// 调 <c>ITaskbarList2</c>，向任务栏登记标签与全屏属性，触发 Win10/Win11 原生自动隐藏系统任务栏。
///
/// 所有入口都吞异常（ADR-005 D5），绝不把 COM 失败抛到主流程；只在 STA UI 主线程调用。
/// </summary>
internal static unsafe class TaskbarFullscreen
{
    private static readonly Guid ClsidTaskbarList = new("56FDF344-FD6D-11d0-958A-006097C9A090");
    private static readonly Guid IidTaskbarList2 = new("602D4995-B13A-429b-A66E-1935E44F4317");
    private const uint CLSCTX_INPROC_SERVER = 1;
    private const int CO_E_NOTINITIALIZED = unchecked((int)0x800401F0);
    private const uint COINIT_APARTMENTTHREADED = 0x2;

    private static IntPtr _taskbar = IntPtr.Zero;
    private static bool _comInitializedByUs;

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoCreateInstance(
        ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext, ref Guid riid, out IntPtr ppv);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoInitializeEx(IntPtr pvReserved, uint dwCoInit);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern void CoUninitialize();

    /// <summary>懒建 <c>CLSID_TaskbarList</c> 并完成 <c>ITaskbarList2::HrInit</c>。</summary>
    private static bool EnsureInit()
    {
        if (_taskbar != IntPtr.Zero) return true;

        Guid clsid = ClsidTaskbarList;
        Guid iid = IidTaskbarList2;
        int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_INPROC_SERVER, ref iid, out IntPtr list);
        if (hr == CO_E_NOTINITIALIZED)
        {
            int coHr = CoInitializeEx(IntPtr.Zero, COINIT_APARTMENTTHREADED);
            if (coHr < 0) return false;
            _comInitializedByUs = true;
            hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_INPROC_SERVER, ref iid, out list);
        }
        if (hr != 0 || list == IntPtr.Zero) return false;

        try
        {
            // ITaskbarList vtable 第 3 格：HrInit()。
            var init = (delegate* unmanaged[Stdcall]<IntPtr, int>)(*(void***)list)[3];
            if (init(list) != 0)
            {
                var release = (delegate* unmanaged[Stdcall]<IntPtr, uint>)(*(void***)list)[2];
                release(list);
                return false;
            }
            _taskbar = list;
            return true;
        }
        catch
        {
            try
            {
                var release = (delegate* unmanaged[Stdcall]<IntPtr, uint>)(*(void***)list)[2];
                release(list);
            }
            catch { /* 有意忽略：释放失败不阻断主流程（ADR-005 D5） */ }
            return false;
        }
    }

    /// <summary>进入标准全屏应用窗：登记标签 → 激活标签 → 标记全屏。</summary>
    public static void Enter(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            if (!EnsureInit()) return;
            IntPtr p = _taskbar;
            if (p == IntPtr.Zero) return;
            var addTab = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)(*(void***)p)[4];
            var activateTab = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)(*(void***)p)[6];
            var mark = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int>)(*(void***)p)[8];
            addTab(p, hwnd);
            activateTab(p, hwnd);
            mark(p, hwnd, 1);
        }
        catch { /* 有意忽略：COM 失败不阻断主流程（ADR-005 D5） */ }
    }

    /// <summary>更新全屏属性（WM_ACTIVATE 时同步激活/失活状态）。</summary>
    public static void MarkFullscreen(IntPtr hwnd, bool fullscreen)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            if (!EnsureInit()) return;
            IntPtr p = _taskbar;
            if (p == IntPtr.Zero) return;
            var mark = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int>)(*(void***)p)[8];
            mark(p, hwnd, fullscreen ? 1 : 0);
        }
        catch { /* 有意忽略：COM 失败不阻断主流程（ADR-005 D5） */ }
    }

    /// <summary>退出标准全屏应用窗：取消全屏标记并移除任务栏标签。</summary>
    public static void Leave(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            if (!EnsureInit()) return;
            IntPtr p = _taskbar;
            if (p == IntPtr.Zero) return;
            var mark = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int>)(*(void***)p)[8];
            var deleteTab = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)(*(void***)p)[5];
            mark(p, hwnd, 0);
            deleteTab(p, hwnd);
        }
        catch { /* 有意忽略：COM 失败不阻断主流程（ADR-005 D5） */ }
    }

    /// <summary>释放 COM 接口指针并归还容错初始化过的 COM 单元。</summary>
    public static void Dispose()
    {
        try
        {
            if (_taskbar != IntPtr.Zero)
            {
                // IUnknown vtable 第 2 格：Release()。
                var release = (delegate* unmanaged[Stdcall]<IntPtr, uint>)(*(void***)_taskbar)[2];
                release(_taskbar);
                _taskbar = IntPtr.Zero;
            }
        }
        catch { /* 有意忽略：释放失败不阻断主流程（ADR-005 D5） */ }
        if (_comInitializedByUs)
        {
            try { CoUninitialize(); } catch { /* 有意忽略 */ }
            _comInitializedByUs = false;
        }
    }
}
