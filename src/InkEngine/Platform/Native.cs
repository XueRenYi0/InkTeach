// [职责] Win32 P/Invoke 集合。
// [测试] --unittest

using System.Runtime.InteropServices;

namespace InkEngine;

internal static class Native
{
    // ---- window messages -------------------------------------------------
    public const int WM_DESTROY = 0x0002;
    public const int WM_SIZE = 0x0005;
    public const int WM_PAINT = 0x000F;
    public const int WM_CLOSE = 0x0010;
    public const int WM_QUERYENDSESSION = 0x0011;
    public const int WM_ENDSESSION = 0x0016;
    public const int WM_ERASEBKGND = 0x0014;
    public const int WM_CTLCOLOREDIT = 0x0133;
    public const int EM_SETRECT = 0x00B3;
    public const int EM_GETRECT = 0x00B2;
    // RichEdit???/????????
    public const int EM_SETCHARFORMAT = 0x0444;
    public const int EM_SETPARAFORMAT = 0x0447;
    public const int EM_SETBKGNDCOLOR = 0x0443;
    // RichEdit：读写内部滚动位置（只用于把水平滚动钉回 0）。
    public const int EM_GETSCROLLPOS = 0x04DD;
    public const int EM_SETSCROLLPOS = 0x04DE;
    public const int EM_SETOPTIONS = 0x044D;
    public const int EM_GETOPTIONS = 0x044E;
    public const int ECOOP_AND = 0x0003;
    public const int ECO_AUTOHSCROLL = 0x0080;
    public const int EM_REPLACESEL = 0x00C2;
    public const int SCF_ALL = 4;
    public const int SCF_SELECTION = 1;
    public const int EM_GETCHARFORMAT = 0x043A;
    public const uint CFM_BOLD = 0x00000001;
    public const uint CFM_ITALIC = 0x00000002;
    public const uint CFM_SIZE = 0x80000000;
    public const uint CFM_COLOR = 0x40000000;
    public const uint CFM_FACE = 0x20000000;
    public const uint CFM_CHARSET = 0x08000000;
    public const uint PFM_LINESPACING = 0x00000100;
    public const int WM_SETCURSOR = 0x0020;
    public const int WM_MOUSEACTIVATE = 0x0021;
    public const int WM_ACTIVATE = 0x0006;
    /// <summary>指针（笔 / 手指）**激活窗口**时问的这一条。返回 <see cref="PA_NOACTIVATE"/>
    /// 才能像 <see cref="MA_NOACTIVATE"/> 一样"点我不抢焦点"——触摸/笔这条链路
    /// **不走** WM_MOUSEACTIVATE，所以只答那条是不够的。</summary>
    public const int WM_POINTERACTIVATE = 0x024B;
    public const int WM_DISPLAYCHANGE = 0x007E;
    public const int WM_NCHITTEST = 0x0084;
    public const int WM_TIMER = 0x0113;
    public const int WM_HOTKEY = 0x0312;
    public const int WM_KEYDOWN = 0x0100;
    public const int WM_KEYUP = 0x0101;
    public const int WM_SYSKEYDOWN = 0x0104;
    public const int WM_SYSKEYUP = 0x0105;
    /// <summary>低级键盘钩子：全局/本线程输入先到本进程回调（快捷键录入用，稳态零钩子）。</summary>
    public const int WH_KEYBOARD_LL = 13;
    /// <summary>KBDLLHOOKSTRUCT.flags：事件由 SendInput / 合成输入注入（录入钩子忽略，保留原窗口路径）。</summary>
    public const uint LLKHF_INJECTED = 0x10;
    public const int WM_LBUTTONDOWN = 0x0201;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_RBUTTONDOWN = 0x0204;
    public const int WM_MOUSEMOVE = 0x0200;
    public const int WM_MOUSELEAVE = 0x02A3;
    public const int WM_POINTERUPDATE = 0x0245;
    public const int WM_POINTERDOWN = 0x0246;
    public const int WM_POINTERUP = 0x0247;
    public const int WM_POINTERENTER = 0x0249;
    public const int WM_POINTERLEAVE = 0x024A;
    public const int WM_POINTERCAPTURECHANGED = 0x024C;
    public const int WM_DPICHANGED = 0x02E0;
    public const int WM_KILLFOCUS = 0x0008;
    public const int WM_MOUSEWHEEL = 0x020A;
    public const int WM_SETFONT = 0x0030;
    public const int WM_GETDLGCODE = 0x0087;
    public const int WM_CHAR = 0x0102;
    public const int WM_IME_STARTCOMPOSITION = 0x010D;
    public const int WM_IME_ENDCOMPOSITION = 0x010E;
    public const int WM_IME_COMPOSITION = 0x010F;
    public const int WM_IME_CHAR = 0x0286;
    public const int WM_CUT = 0x0300;
    public const int WM_PASTE = 0x0302;
    public const int WM_CLEAR = 0x0303;
    public const int WM_UNDO = 0x0304;
    public const int EM_SETSEL = 0x00B1;
    public const int EM_GETSEL = 0x00B0;
    public const int EM_POSFROMCHAR = 0x00D6;
    public const int EM_SCROLLCARET = 0x00B7;          // 标准 EDIT
    public const int EM_CHARFROMPOS = 0x00D7;          // 标准 EDIT
    // RichEdit 的同名消息是 WM_USER + 38/39/49/52（见 richedit.h）；混用会进错分支。
    public const int EM_POSFROMCHAR_RICH = 0x0426;
    public const int EM_CHARFROMPOS_RICH = 0x0437;
    public const int EM_SCROLLCARET_RICH = 0x0449;
    public const int EM_EXGETSEL_RICH = 0x0434;
    public const int EM_SETLIMITTEXT = 0x00C5;
    public const int EM_SETMARGINS = 0x00D3;
    public const int EC_LEFTMARGIN = 0x0001;
    public const int EC_RIGHTMARGIN = 0x0002;
    public const int DLGC_WANTALLKEYS = 0x0004;
    public const int GWLP_WNDPROC = -4;
    public const int DEFAULT_GUI_FONT = 17;

    public const int HTTRANSPARENT = -1;
    public const int HTCLIENT = 1;
    public const int MA_ACTIVATE = 1;
    public const int MA_NOACTIVATE = 3;
    /// <summary>WM_POINTERACTIVATE 的返回值：这一下不许激活窗口（笔 / 手指也一样）。</summary>
    public const int PA_NOACTIVATE = 3;

    // ---- window styles ---------------------------------------------------
    public const int GWL_EXSTYLE = -20;
    public const long WS_EX_TOPMOST = 0x00000008L;
    public const long WS_EX_TRANSPARENT = 0x00000020L;
    public const long WS_EX_TOOLWINDOW = 0x00000080L;
    public const long WS_EX_APPWINDOW = 0x00040000L;
    public const long WS_EX_LAYERED = 0x00080000L;
    public const long WS_EX_NOREDIRECTIONBITMAP = 0x00200000L;
    public const long WS_EX_NOACTIVATE = 0x08000000L;
    /// <summary>GetAncestor：取根窗口。</summary>
    public const uint GA_ROOT = 2;
    /// <summary>ChildWindowFromPointEx 的跳过标志。</summary>
    public const uint CWP_SKIPINVISIBLE = 0x0001;
    public const uint CWP_SKIPDISABLED = 0x0002;
    public const uint CWP_SKIPTRANSPARENT = 0x0004;
    /// <summary>DwmGetWindowAttribute：DWM cloaked（隐身）状态。</summary>
    public const int DWMWA_CLOAKED = 14;

    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const uint GW_HWNDNEXT = 2;

    public const int SW_SHOWNOACTIVATE = 4;
    public const int SW_SHOW = 5;
    public const int SW_HIDE = 0;

    public static readonly IntPtr HWND_TOP = IntPtr.Zero;
    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new(-2);

    // ---- hotkey modifiers ------------------------------------------------
    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_NOREPEAT = 0x4000;

    // ---- pointer ---------------------------------------------------------
    // POINTER_INPUT_TYPE: 1 is PT_POINTER (unspecified), mouse is 4.
    public const uint PT_POINTER = 1;
    public const uint PT_TOUCH = 2;
    public const uint PT_PEN = 3;
    public const uint PT_MOUSE = 4;
    public const uint PT_TOUCHPAD = 5;
    public const uint PEN_FLAG_INVERTED = 0x00000002;
    public const uint PEN_FLAG_ERASER = 0x00000004;

    // ---- 光标 -------------------------------------------------------------
    // IDC_* 都是 MAKEINTRESOURCE 的序号，用 LoadCursor(NULL, 序号) 取。
    // 语义见微软的 "About Cursors"：这些名字什么时候用是平台约定，不是随便挑的。
    public const int IDC_ARROW = 32512;      // Normal select
    public const int IDC_IBEAM = 32513;      // Text select
    public const int IDC_WAIT = 32514;       // Busy：只有真卡住才该出现
    public const int IDC_CROSS = 32515;      // Precision select
    public const int IDC_UPARROW = 32516;    // Alternate select
    // 笔（"a pen cursor"）：微软的附加光标，WinUser.h 里**没有**给它名字，序号就是 32631。
    // InkClass / Ink Canvas 的 Cursor="Pen"（WPF）拿到的就是它。实测（tmp/penprobe）：
    // 32×32、热点在笔尖 (0,0)、白笔身黑描边、固定配色（不跟墨色/笔宽）。
    // ⚠ 产品现在不加载它了（2026-09-27 换成自绘"彩笔"，跟墨色/笔宽，见 Cursors.RenderPen）
    // ——这里留着当**出处**：姿态、热点、比例都是照它量的，也留着做 A/B。
    public const int IDC_PEN = 32631;
    public const int IDC_SIZENWSE = 32642;   // Diagonal resize 1
    public const int IDC_SIZENESW = 32643;   // Diagonal resize 2
    public const int IDC_SIZEWE = 32644;     // Horizontal resize
    public const int IDC_SIZENS = 32645;     // Vertical resize
    public const int IDC_SIZEALL = 32646;    // Move
    public const int IDC_NO = 32648;         // Unavailable
    public const int IDC_HAND = 32649;       // Link select：只能表示链接
    public const int IDC_APPSTARTING = 32650;// Working in background

    public const int SM_CXCURSOR = 13;
    public const int SM_CYCURSOR = 14;

    public const uint TME_LEAVE = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    public struct TRACKMOUSEEVENT
    {
        public int cbSize;
        public uint dwFlags;
        public IntPtr hwndTrack;
        public uint dwHoverTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ICONINFO
    {
        public bool fIcon;          // false = 光标
        public int xHotspot;
        public int yHotspot;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr SetCursor(IntPtr hCursor);

    [DllImport("user32.dll")]
    public static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);

    [DllImport("user32.dll")]
    public static extern IntPtr GetCursor();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr CreateIconIndirect(ref ICONINFO iconInfo);

    /// <summary>读一个光标的详情（热点 + 两个位图）。⚠ 两个位图是**副本**，用完要 DeleteObject。
    /// 自检读"斜笔的热点在不在笔尖"用（见 Cursors.HotspotOf）。</summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO iconInfo);

    [DllImport("user32.dll")]
    public static extern bool DestroyCursor(IntPtr hCursor);

    [DllImport("user32.dll")]
    public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT tme);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetricsForDpi(int nIndex, uint dpi);

    /// <summary>当前显示模式的刷新率（Hz，取不到返回 0）。
    /// 用途：120Hz 屏上延时报告里的"折合几个刷新周期"要用真实周期，不能写死 60Hz。</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    public static int GetCurrentRefreshHz()
    {
        try
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            if (EnumDisplaySettingsW(null, -1 /*ENUM_CURRENT_SETTINGS*/, ref dm))
                return dm.dmDisplayFrequency;
        }
        catch { /* 有意忽略：失败不影响主流程（ADR-005 D5） */ }
        return 0;
    }

    /// <summary>EnumDisplaySettings 用的 DEVMODE（只关心尺寸/位深/刷新率这些字段）。</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields;
        public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitCount, IntPtr bits);

    // ---- dpi -------------------------------------------------------------
    public static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new(-4);

    // ---- structs ---------------------------------------------------------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CHARFORMAT2W
    {
        public int cbSize;
        public uint dwMask;
        public uint dwEffects;
        public int yHeight;
        public int yOffset;
        public int crTextColor;
        public byte bCharSet;
        public byte bPitchAndFamily;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szFaceName;
        public ushort wWeight;
        public short sSpacing;
        public int crBackColor;
        public int lcid;
        public uint dwReserved;
        public short sStyle;
        public ushort wKerning;
        public byte bUnderlineType;
        public byte bAnimation;
        public byte bRevAuthor;
        public byte bReserved1;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PARAFORMAT2
    {
        public int cbSize;
        public uint dwMask;
        public short wNumbering;
        public short wReserved;
        public int dxStartIndent;
        public int dxRightIndent;
        public int dxOffset;
        public short wAlignment;
        public short cTabCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public int[] rgxTabs;
        public int dySpaceBefore;
        public int dySpaceAfter;
        public int dyLineSpacing;
        public short sStyle;
        public byte bLineSpacingRule;
        public byte bOutlineLevel;
        public short wShadingWeight;
        public short wShadingStyle;
        public ushort wNumberingStart;
        public ushort wNumberingStyle;
        public ushort wNumberingTab;
        public short wBorderSpace;
        public short wBorderWidth;
        public short wBorders;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct GUITHREADINFO
    {
        public int cbSize;
        public uint flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RECT rcCaret;
    }

    [DllImport("user32.dll")]
    public static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

    [DllImport("user32.dll")]
    public static extern IntPtr ChildWindowFromPointEx(IntPtr hWndParent, POINT pt, uint flags);

    [DllImport("user32.dll")]
    public static extern bool ScreenToClient(IntPtr hWnd, ref POINT pt);

    [DllImport("user32.dll")]
    public static extern bool ClientToScreen(IntPtr hWnd, ref POINT pt);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [StructLayout(LayoutKind.Sequential)]
    public struct CHARRANGE
    {
        public int cpMin, cpMax;
    }

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT p);

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASSEX
    {
        public int cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX, ptY;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINTER_INFO
    {
        public uint pointerType;
        public uint pointerId;
        public uint frameId;
        public uint pointerFlags;
        public IntPtr sourceDevice;
        public IntPtr hwndTarget;
        public int ptPixelLocationX, ptPixelLocationY;
        public int ptHimetricLocationX, ptHimetricLocationY;
        public int ptPixelLocationRawX, ptPixelLocationRawY;
        public int ptHimetricLocationRawX, ptHimetricLocationRawY;
        public uint dwTime;
        public uint historyCount;
        public int InputData;
        public uint dwKeyStates;
        public ulong PerformanceCount;
        public int ButtonChangeType;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINTER_PEN_INFO
    {
        public POINTER_INFO pointerInfo;
        public uint penFlags;
        public uint penMask;
        public uint pressure;
        public uint rotation;
        public int tiltX, tiltY;
    }

    /// <summary>
    /// 触摸触点信息（Windows 真实定义 **144 字节**）。**接触面积 = `rcContact`**——
    /// 触点诊断（`--touchhud`）靠它量屏；**手势层目前不用它**（"什么时候擦"由三指回答），
    /// P1 的"手掌/大面积擦"会按 `touchMask` 判有效后再用。
    ///
    /// ⚠ 2026-10-05 修：此前这里漏了 `touchFlags` / `touchMask` 两个字段，
    /// 后面所有字段**整体偏移 8 字节**（`rcContact` 读到的是 touchFlags/touchMask），
    /// `--touchhud` 的"接触面积"读数一直是错的。
    /// 读面积前必须看 `touchMask & TOUCH_MASK_CONTACTAREA`；设备不上报时
    /// `rcContact` 规范默认是 0×0 的矩形（以指针位置为中心）。
    /// </summary>
    public struct POINTER_TOUCH_INFO
    {
        public POINTER_INFO pointerInfo;
        public uint touchFlags;
        public uint touchMask;
        public RECT rcContact;
        public RECT rcContactRaw;
        public uint orientation;
        public uint pressure;
    }

    public delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

    // ---- user32 ----------------------------------------------------------

    // ⚠ 同样显式写 W 版（2026-12-10 AOT 实测）：NativeAOT 下不带 EntryPoint 的
    //   Unicode P/Invoke 有解析到 A 版的风险，UTF-16 字符串会被按 ANSI 截成第一个字符
    //   （点击目标窗口标题只剩 "I"）。窗口类名 / 标题必须走 W 版。
    [DllImport("user32.dll", EntryPoint = "RegisterClassExW", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr CreateWindowEx(long dwExStyle, string lpClassName, string lpWindowName,
        long dwStyle, int x, int y, int w, int h, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", EntryPoint = "DefWindowProcW", CharSet = CharSet.Unicode)]
    public static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern void PostQuitMessage(int exitCode);

    [DllImport("user32.dll")]
    public static extern bool GetMessage(out MSG msg, IntPtr hWnd, uint min, uint max);

    [DllImport("user32.dll")]
    public static extern bool PeekMessage(out MSG msg, IntPtr hWnd, uint min, uint max, uint removeMsg);

    [DllImport("user32.dll")]
    public static extern bool TranslateMessage(ref MSG msg);

    [DllImport("user32.dll")]
    public static extern IntPtr DispatchMessage(ref MSG msg);

    [DllImport("user32.dll")]
    public static extern bool WaitMessage();

    /// <summary>课堂计时器到点的提示音（uType：0x40 = MB_ICONASTERISK）。
    /// 用系统自带的那一声，不引音频库（计划 4.1）。返回值失败也无妨。</summary>
    [DllImport("user32.dll")]
    public static extern bool MessageBeep(uint uType);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool EnableWindow(IntPtr hWnd, bool enable);

    /// <summary>
    /// 分层窗口的整体透明度。面板的"接输入小窗"用它把自己压到 1/255：
    /// 肉眼不可见，但**在**——既不能用 alpha=0（等于点不到自己），
    /// 也不能把窗口挪出屏幕（那样同样收不到输入）。
    /// </summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetLayeredWindowAttributes(IntPtr hWnd, uint crKey, byte bAlpha, uint dwFlags);

    /// <summary>
    /// 把自己挂到**父进程的控制台**上（没有就失败）。
    ///
    /// 为什么要它：产品发布时工程改成 WinExe（双击不能弹出黑框），但**自检和出图几乎
    /// 全是从命令行跑的**，那些 `Console.WriteLine` 不能一起丢掉。两者兼顾的做法就是
    /// "有命令行参数时试着接父控制台"：从终端跑 → 接上、输出照旧；
    /// 从资源管理器双击（无参数）→ 接不上、也就不会有黑框。
    /// 见 <c>InkTeach.Program.Main</c>。
    /// </summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool AttachConsole(int dwProcessId);

    /// <summary>控制台当前的**输出**代码页（65001 = UTF-8、936 = GBK…）。
    /// 控制台输出就按它来编码：中文 Windows 默认 936，硬写 UTF-8 会乱码（2026-10-17）。</summary>
    [DllImport("kernel32.dll")]
    public static extern uint GetConsoleOutputCP();

    /// <summary>标准设备句柄 id（`GetStdHandle` 的参数）。</summary>
    public const int STD_OUTPUT_HANDLE = -11;
    public const int STD_ERROR_HANDLE = -12;

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr GetStdHandle(int nStdHandle);

    /// <summary>这个句柄是不是**控制台**句柄（成功 = 它指着某个控制台屏幕缓冲区）。</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    /// <summary>**按宽字符写控制台**：与代码页无关（936 / 65001 都不会乱）。
    /// 返回 false 表示这次没写出去（句柄不是控制台 / 缓冲满）。</summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool WriteConsoleW(IntPtr hConsoleOutput, char[] lpBuffer,
                                            uint nNumberOfCharsToWrite, out uint lpNumberOfCharsWritten,
                                            IntPtr lpReserved);

    /// <summary><see cref="AttachConsole"/> 的参数：挂到父进程上。</summary>
    public const int ATTACH_PARENT_PROCESS = -1;

    /// <summary>
    /// 读系统设置。自检/翻页用它问"在 Windows 中显示动画"这一条
    /// （`SPI_GETCLIENTAREAANIMATION`）：关掉时动效直接跳终态。
    /// </summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref int pvParam, uint fWinIni);

    public const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

    /// <summary>
    /// 读系统设置（这是另一个入参形态）：<c>SPI_GETWORKAREA</c> 要的是一个 <see cref="RECT"/>，
    /// 它给的是**主屏的工作区**——屏幕减掉任务栏之后剩下的那块。
    ///
    /// 为什么要它（用户 2026-09-27）：悬浮条的默认位置要"落在任务栏**上方**、两者不重叠"。
    /// 按整个屏幕算的话，贴底那一条会压住任务栏（我们的覆盖层是置顶的，任务栏挡不住它，
    /// 而且面板矩形是"我们的地盘"、会吃掉那一块的点击）。工作区这个数天然把任务栏扣掉了，
    /// 任务栏在底部/左侧/顶部都成立。
    /// </summary>
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    public static extern bool SystemParametersInfoRect(uint uiAction, uint uiParam,
                                                       ref RECT pvParam, uint fWinIni);

    public const uint SPI_GETWORKAREA = 0x0030;

    public const uint LWA_ALPHA = 0x00000002;

    // ⚠ 必须显式写 W 版入口（2026-12-10 AOT 实测）：
    //   user32.dll **没有** `SetWindowLongPtr` / `GetWindowLongPtr` 这两个导出，
    //   只有 `...A` / `...W`。JIT 的 P/Invoke 会按默认 CharSet 退到 A 版，
    //   NativeAOT 却可能绑定失败并静默返回 0——穿透的 WS_EX_LAYERED 设不上，
    //   AOT 包里“穿透后点下层窗口”就失效（`--passtest` 的 LAYERED+TRANSPARENT 档）。
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr SetCapture(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    public static extern IntPtr SetTimer(IntPtr hWnd, IntPtr nIDEvent, uint elapse, IntPtr timerProc);

    [DllImport("user32.dll")]
    public static extern bool KillTimer(IntPtr hWnd, IntPtr uIDEvent);

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    // ---- 系统手势：在本窗口内关掉"按住不动 = 右键" ------------------------
    //
    // 为什么需要它：我们要做"笔按住不动 400ms → 把这一笔变成规整图形"（见
    // 计划-图形工具.md 的停顿成型那一批）。而 Windows 自己就有一条同款手势——
    // 笔/手指按住不动 = 右键（带一圈反馈动画）。两条撞在一起的结果是：
    // 用户按得越稳，系统越可能先弹右键环，我们的"停顿"根本轮不到。
    //
    // 关掉的是**我们窗口内**的这一条，不改系统全局设置（用户自己开的那个开关
    // 只影响别的程序）。三条路都走一遍，理由见各自的注释：
    //   · `WM_TABLET_QUERYSYSTEMGESTURESTATUS` 回 `TABLET_DISABLE_PRESSANDHOLD`
    //     —— 官方文档原话就写着它 "disables press and hold (right-click) gesture"，
    //     是**同时关手势和右键消息**的那一条（其余两条只保证关反馈/关手势）；
    //   · `SetProp(MicrosoftTabletPenServiceProperty, 1)` —— 官方 how-to 的等价写法；
    //   · `SetGestureConfig` 挡掉系统手势各个 ID —— Raymond Chen 给的 Win7+ 路径。
    //     2026-11-16 起**只对画布窗口放行 GID_ZOOM**（触控板捏合缩放），
    //     按住不动仍由前两条关着（见 DisableSystemPressAndHold 的 allowZoom）。
    //
    // ⚠ 拿不准的一条（**不许当结论**）：`SetWindowFeedbackSetting(FEEDBACK_*_PRESSANDHOLD)`
    // 名字和文档都只说"visual feedback（反馈/动画）"，**它到底阻不阻止右键消息，官方没说**。
    // 所以这里**不用它**——要靠"关反馈"来解决问题的话，等于赌一条没有出处的结论。
    public const uint WM_TABLET_DEFBASE = 0x02C0;
    public const uint WM_TABLET_QUERYSYSTEMGESTURESTATUS = WM_TABLET_DEFBASE + 12;   // 0x02CC

    /// <summary>关掉"按住不动 → 右键"这条手势。官方文档（Tpcshrd.h）原话：
    /// "disables press and hold (right-click) gesture"，也就是我们窗口内不再产生右键。</summary>
    public const int TABLET_DISABLE_PRESSANDHOLD = 0x0001;

    /// <summary>关掉抬笔那一下的水波反馈（顺带关，和按压无关但同属"别在板书时闪一下"）。</summary>
    public const int TABLET_DISABLE_PENTAPFEEDBACK = 0x0008;

    /// <summary>关掉笔筒按钮那一圈反馈。</summary>
    public const int TABLET_DISABLE_PENBARRELFEEDBACK = 0x0010;

    // ---- 系统触摸反馈圈（2026-12-12）---------------------------------------
    //
    // 手指在触摸屏上按下/停顿/点击时，Windows 会在触点画一个**半透明圆圈**
    //（触摸触点可视化）。它和我们的落点反馈是两套东西：项目只关了**笔**的
    // press-and-hold / 笔反馈（TABLET_DISABLE_*），**没关触摸的这层**。
    // 用户 2026-12-12 报"单指写字偶尔出一个半透明圈"就是它。
    //
    // `SetWindowFeedbackSetting` 是**按窗口**关的（Win8+），不改系统全局设置；
    // 对每个我们自己的窗口调用一次即可。笔的反馈仍由 Tpcshrd 那条管。
    public const uint FEEDBACK_TOUCH_CONTACTVISUALIZATION = 1;
    public const uint FEEDBACK_TOUCH_TAP = 7;
    public const uint FEEDBACK_TOUCH_DOUBLETAP = 8;
    public const uint FEEDBACK_TOUCH_PRESSANDHOLD = 9;
    public const uint FEEDBACK_TOUCH_RIGHTTAP = 10;
    public const uint FEEDBACK_GESTURE_PRESSANDTAP = 11;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowFeedbackSetting(IntPtr hwnd, uint feedback,
                                                        uint flags, uint size, ref int configuration);

    private static bool _touchFeedbackLogged;

    /// <summary>
    /// 关掉这个窗口自己的**触摸反馈圈 / 点击波纹**（不影响触摸输入，也不改系统设置）。
    /// 失败（Win7 没有这个 API）就静默退回：触摸只是多一个系统圈，功能不受影响。
    /// </summary>
    internal static void DisableTouchFeedback(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        int off = 0;
        bool ok = false;
        try
        {
            // 触点可视化（半透明圆）＋ 触摸的点击/双击/长按/右键波纹。
            ok |= SetWindowFeedbackSetting(hwnd, FEEDBACK_TOUCH_CONTACTVISUALIZATION, 0, 4, ref off);
            ok |= SetWindowFeedbackSetting(hwnd, FEEDBACK_TOUCH_TAP, 0, 4, ref off);
            ok |= SetWindowFeedbackSetting(hwnd, FEEDBACK_TOUCH_DOUBLETAP, 0, 4, ref off);
            ok |= SetWindowFeedbackSetting(hwnd, FEEDBACK_TOUCH_PRESSANDHOLD, 0, 4, ref off);
            ok |= SetWindowFeedbackSetting(hwnd, FEEDBACK_TOUCH_RIGHTTAP, 0, 4, ref off);
            ok |= SetWindowFeedbackSetting(hwnd, FEEDBACK_GESTURE_PRESSANDTAP, 0, 4, ref off);
        }
        catch (EntryPointNotFoundException)
        {
            return;     // Win7：没有这个 API
        }
        catch { /* 有意忽略：关不掉只是多一个系统圈 */ }

        if (!_touchFeedbackLogged)
        {
            _touchFeedbackLogged = true;
            Console.WriteLine(ok
                ? "触摸反馈圈：已关闭（SetWindowFeedbackSetting）"
                : "触摸反馈圈：关闭失败（系统可能仍显示触点圆圈）");
        }
    }

    // ---- 系统手势：WM_GESTURE / GID_* / GC_* ------------------------------
    //
    // 数值全部照抄 Windows SDK `WinUser.h`（本机核对：10.0.26100.0）：
    //   #define WM_GESTURE   0x0119
    //   #define GID_BEGIN 1 / GID_END 2 / GID_ZOOM 3 / GID_PAN 4
    //   #define GID_ROTATE 5 / GID_TWOFINGERTAP 6 / GID_PRESSANDTAP 7
    //   #define GID_ROLLOVER GID_PRESSANDTAP
    //   #define GC_ALLGESTURES 1 / GC_ZOOM 1 / GC_PAN 1 / GC_ROTATE 1 /
    //           GC_TWOFINGERTAP 1 / GC_PRESSANDTAP 1
    //
    // ⚠ **GC_* 的"1"是按 dwID 解释的**：`dwID = 0` 时 1 表示 "all gestures"；
    //   `dwID = GID_ZOOM` 时同一个 1 表示 "zoom"。所以放行一条、挡掉其余几条，
    //   要**一条一条写**（见 DisableSystemPressAndHold 里的配置表），不能只写
    //   一个 `dwID = 0`——那一条要么全挡（连捏合也没了），要么全放（翻页/旋转/
    //   双指轻点会同时回来）。
    public const int WM_GESTURE = 0x0119;

    public const uint GID_BEGIN = 1;
    public const uint GID_END = 2;
    public const uint GID_ZOOM = 3;
    public const uint GID_PAN = 4;
    public const uint GID_ROTATE = 5;
    public const uint GID_TWOFINGERTAP = 6;
    public const uint GID_PRESSANDTAP = 7;
    public const uint GID_ROLLOVER = GID_PRESSANDTAP;

    public const uint GC_ALLGESTURES = 0x00000001;
    public const uint GC_ZOOM = 0x00000001;
    public const uint GC_PAN = 0x00000001;
    public const uint GC_ROTATE = 0x00000001;
    public const uint GC_TWOFINGERTAP = 0x00000001;
    public const uint GC_PRESSANDTAP = 0x00000001;

    /// <summary>SetGestureConfig 的一条配置。`dwID = 0` 时 `dwBlock = GC_ALLGESTURES`
    /// 挡掉全部手势；`dwID = GID_*` 时只对那一条手势生效。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct GESTURECONFIG
    {
        public uint dwID;
        public uint dwWant;
        public uint dwBlock;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetGestureConfig(IntPtr hwnd, uint dwReserved, uint cIDs,
                                               [In] GESTURECONFIG[] pGestureConfig, uint cbSize);

    /// <summary>POINTS：两个 **short**（GESTUREINFO.ptsLocation 用的是它，不是 POINT）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct POINTS
    {
        public short X, Y;
    }

    /// <summary>GESTUREINFO（WinUser.h 的 tagGESTUREINFO；x64 下 56 字节——`ullArguments`
    /// 前面有 4 字节对齐填充）。`ptsLocation` 是**屏幕坐标**（物理像素）；
    /// `ullArguments` 低位按手势解释——GID_ZOOM 时低 16 位 = 两指距离（像素）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct GESTUREINFO
    {
        public uint cbSize;
        public uint dwFlags;
        public uint dwID;
        public IntPtr hwndTarget;
        public POINTS ptsLocation;
        public uint dwInstanceID;
        public uint dwSequenceID;
        public ulong ullArguments;
        public uint cbExtraArgs;
    }

    /// <summary>取一条手势的详情。**句柄在 WM_GESTURE 的 `lParam`**（不是 wParam），
    /// 用完必须 <see cref="CloseGestureInfoHandle"/>。cbSize 必须先填。</summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetGestureInfo(IntPtr hGestureInfo, ref GESTUREINFO pGestureInfo);

    /// <summary>处理完 WM_GESTURE 必须关掉这个句柄（官方示例的固定收尾）。</summary>
    [DllImport("user32.dll")]
    public static extern bool CloseGestureInfoHandle(IntPtr hGestureInfo);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SetProp(IntPtr hWnd, string lpString, IntPtr hData);

    /// <summary>
    /// 在本窗口内关掉系统的"按住不动 = 右键"手势（见上面那一段常量注释）。
    ///
    /// 三条路一起走、任一条成功就算成功：单条路在不同驱动/系统版本上偶有失效的报告，
    /// 而三条都是幂等且互不冲突的。返回"至少一条成功"，调用方把它印进启动横幅
    /// ——**这个开关到底生效没有，必须一眼看得见**（不然"停顿没反应"这件事
    /// 会被记成"识别不准"，排查方向从一开始就错了）。
    ///
    /// <paramref name="allowZoom"/>（2026-11-16）：**只有画布那个覆盖层窗口**传 true。
    /// 它把 `GID_ZOOM` 单独放行，让 Windows 精确式触控板（precision touchpad）的
    /// 双指捏合以 `WM_GESTURE` 送进来；按住不动/平移/旋转/双指轻点/双指按压仍然全挡。
    /// 面板/PPT 条/计时卡这些接输入小窗保持**全部挡掉**：它们本来就不吃手势，
    /// 放行只会让系统在那块区域做默认缩放/滚动。
    /// </summary>
    public static bool DisableSystemPressAndHold(IntPtr hwnd, bool allowZoom = false)
    {
        if (hwnd == IntPtr.Zero) return false;
        bool ok = false;

        // ⓪ 顺带关掉触摸反馈圈：手指按下/停顿时的半透明圆圈是系统的触点可视化，
        //    不是我们的落点反馈（用户 2026-12-12 报的"单指写字偶尔出一个半透明圈"）。
        DisableTouchFeedback(hwnd);

        // ① 窗口属性：官方 how-to 的写法（"只要能拿到窗口句柄，就能关掉长按"）。
        try
        {
            int flags = TABLET_DISABLE_PRESSANDHOLD
                      | TABLET_DISABLE_PENTAPFEEDBACK
                      | TABLET_DISABLE_PENBARRELFEEDBACK;
            if (SetProp(hwnd, "MicrosoftTabletPenServiceProperty", new IntPtr(flags))) ok = true;
        }
        catch { /* 有意忽略：失败不影响主流程（ADR-005 D5） */ }

        // ② 系统手势（Win7+）：逐条写，别用 `dwID = 0` 的"全挡/全放"。
        //    · 放行 GID_ZOOM（触控板捏合 → WM_GESTURE，见 Engine 的 WM_GESTURE 分支）；
        //    · 其余四条继续挡：平移 / 旋转 / 双指轻点 / 双指按压（GID_PRESSANDTAP，
        //      也就是 GID_ROLLOVER）——它们会和"双指手势 / 两指轻点呼出盘"打架。
        //    ⚠ "按住不动 = 右键"不是这五条里的任何一条，它归 ①③ 管（Tpcshrd.h 的
        //      TABLET_DISABLE_PRESSANDHOLD），所以这里放行 zoom **不会**把右键带回来。
        try
        {
            GESTURECONFIG[] cfg = allowZoom
                ? new[]
                {
                    new GESTURECONFIG { dwID = GID_ZOOM, dwWant = GC_ZOOM, dwBlock = 0 },
                    new GESTURECONFIG { dwID = GID_PAN, dwWant = 0, dwBlock = GC_PAN },
                    new GESTURECONFIG { dwID = GID_ROTATE, dwWant = 0, dwBlock = GC_ROTATE },
                    new GESTURECONFIG { dwID = GID_TWOFINGERTAP, dwWant = 0, dwBlock = GC_TWOFINGERTAP },
                    new GESTURECONFIG { dwID = GID_PRESSANDTAP, dwWant = 0, dwBlock = GC_PRESSANDTAP },
                }
                : new[] { new GESTURECONFIG { dwID = 0, dwWant = 0, dwBlock = GC_ALLGESTURES } };
            if (SetGestureConfig(hwnd, 0, (uint)cfg.Length, cfg,
                                 (uint)Marshal.SizeOf<GESTURECONFIG>())) ok = true;
        }
        catch { /* 有意忽略：失败不影响主流程（ADR-005 D5） */ }

        // ③ 消息那条在 WndProc 里回（见 Engine.WndProc 的 WM_TABLET_QUERYSYSTEMGESTURESTATUS）——
        //    它是系统主动来问的，答在那边才生效，这里没有对应调用。
        return ok;
    }

    // ---- pointer input ---------------------------------------------------

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool EnableMouseInPointer(bool enable);

    // ---- 原始输入（Raw Input）：`--rawprobe` 用来数"设备到底报了多少条" ----------
    //
    // 和鼠标消息的区别：WM_MOUSEMOVE / WM_POINTERUPDATE 走的是 Windows 的**合并管线**
    // （来不及投递的移动会被并进一条），而 **WM_INPUT 是每一条 HID 报逐一投递的**。
    // 所以"原始输入条数"才是"设备交给系统的原始条数"，用它才能判断
    // "关 ink 时收得少"到底怪我们、怪系统、还是怪驱动。
    public const uint WM_INPUT = 0x00FF;
    public const uint RIDEV_INPUTSINK = 0x00000100;

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterRawInputDevices(
        [In] RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

    /// <summary>原始输入的读取命令（GetRawInputData 的 uiCommand）。</summary>
    public const uint RID_INPUT = 0x10000003;
    /// <summary>RAWINPUTDEVICE.dwFlags：注销该设备的原始输入。</summary>
    public const uint RIDEV_REMOVE = 0x00000001;
    /// <summary>RAWINPUTHEADER.dwType：鼠标。</summary>
    public const uint RIM_TYPEMOUSE = 0;
    /// <summary>RAWMOUSE.usFlags：坐标是**绝对**的（少数设备/远程桌面会这么报）。</summary>
    public const ushort MOUSE_MOVE_ABSOLUTE = 0x01;
    /// <summary>RAWMOUSE.usFlags：与 `MOUSE_MOVE_ABSOLUTE` 同用——归一化基准是**整个虚拟桌面**，
    /// 不是主屏（见 `Engine.HandleRawInput` 的换算）。</summary>
    public const ushort MOUSE_VIRTUAL_DESKTOP = 0x02;
    /// <summary>RAWMOUSE.usFlags：这一报里没有位移信息（只有按键）。</summary>
    public const ushort MOUSE_MOVE_NOCOALESCE = 0x08;

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWMOUSE
    {
        public ushort usFlags;
        public ushort usButtonFlags;
        public ushort usButtonData;
        public uint ulRawButtons;
        /// <summary>相对位移（`MOUSE_MOVE_ABSOLUTE` 时是绝对坐标）。</summary>
        public int lLastX;
        public int lLastY;
        public uint ulExtraInformation;
    }

    /// <summary>
    /// RAWINPUT 是个联合体（mouse / keyboard / hid）。鼠标那一支是**结构体里最大的一档**
    /// （键盘更小、hid 需要先把头读出来才知道长度），所以按鼠标读是安全的：
    /// 我们只处理 `dwType == RIM_TYPEMOUSE` 的报，别的类型直接跳过。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUT
    {
        public RAWINPUTHEADER header;
        public RAWMOUSE mouse;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetRawInputData(
        IntPtr hRawInput, uint uiCommand, out RAWINPUT pData, ref uint pcbSize, uint cbSizeHeader);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetPointerInfo(uint pointerId, out POINTER_INFO pointerInfo);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetPointerType(uint pointerId, out uint pointerType);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetPointerPenInfo(uint pointerId, out POINTER_PEN_INFO penInfo);

    /// <summary>
    /// 触摸触点的详细信息（**接触面积在 `rcContact` 里**）。触点诊断（8.3.3）用它量
    /// "这块屏报不报面积"；**手势层目前不用它**（P1 手掌擦会按 `touchMask` 判有效后使用）。
    /// </summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetPointerTouchInfo(uint pointerId, IntPtr touchInfo);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetPointerPenInfoHistory(uint pointerId, ref uint entriesCount, [Out] POINTER_PEN_INFO[] penInfo);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetPointerInfoHistory(uint pointerId, ref uint entriesCount, [Out] POINTER_INFO[] pointerInfo);

    // ---- kernel32 --------------------------------------------------------

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandle(string moduleName);

    [DllImport("kernel32.dll")]
    public static extern ulong GetTickCount64();

    [DllImport("kernel32.dll")]
    public static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern uint WaitForSingleObjectEx(IntPtr handle, uint milliseconds, bool alertable);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr handle);

    [DllImport("psapi.dll")]
    public static extern bool EmptyWorkingSet(IntPtr hProcess);

    /// <summary>把进程工作集收回到给定上下限（-1/-1 = 只保留当前需要的最小工作集，
    /// 冷页归还给 Win10/Win11 的内存管理器，后续用页故障按需带回）。</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, nint dwMinimumWorkingSetSize, nint dwMaximumWorkingSetSize);

    /// <summary>
    /// 内存计数器的**扩展版 2**（Windows 11 / SDK 22000 起）。
    ///
    /// 关键在最后两个字段：
    ///   <c>PrivateWorkingSetSize</c> = **专用工作集**，也就是任务管理器"内存"
    ///     那一列显示的数（实测与 PerfCounter `\Process\Working Set - Private`、
    ///     NtQuerySystemInformation 的 WorkingSetPrivateSize 三者完全一致）；
    ///   <c>SharedCommitUsage</c> = 共享提交，解释"工作集里有多少是别人的"。
    ///
    /// 老系统上这两个字段会被留 0（系统按 cb 截断拷贝），调用方据此回退。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_MEMORY_COUNTERS_EX2
    {
        public uint cb;
        public uint PageFaultCount;
        public UIntPtr PeakWorkingSetSize, WorkingSetSize;
        public UIntPtr QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage;
        public UIntPtr QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage;
        public UIntPtr PagefileUsage, PeakPagefileUsage;
        public UIntPtr PrivateUsage;
        public UIntPtr PrivateWorkingSetSize;
        public ulong SharedCommitUsage;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    public static extern bool GetProcessMemoryInfo(IntPtr hProcess,
                                                   ref PROCESS_MEMORY_COUNTERS_EX2 counters,
                                                   uint cb);

    /// <summary>进程时间（CPU 用量）。比 Process.Refresh 便宜两个数量级。</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetProcessTimes(IntPtr hProcess,
                                              out long creation, out long exit,
                                              out long kernel, out long user);

    // ---- keyboard/mouse state (used for modifier checks) -----------------
    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    // ---- WH_KEYBOARD_LL（临时快捷键录入钩子；NativeAOT 用函数指针安装）----
    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookExW(int idHook, IntPtr lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    /// <summary>同步消息态键盘状态（WM_KEYDOWN 产生那一刻的修饰键，手写板 SendInput 突发可用）。</summary>
    [DllImport("user32.dll")]
    public static extern short GetKeyState(int vKey);

    /// <summary>
    /// 第二个进程唤醒已有实例的自定义消息（WM_APP + 0x51）。
    /// 产品里由 Program.BringExistingToFront 发送，Engine.WndProc 接。
    /// </summary>
    public const uint WM_INKTEACH_ACTIVATE = 0x8000 + 0x51;

    /// <summary>第二个实例把要打开的文件路径传给已运行实例（标准 WM_COPYDATA）。</summary>
    public const uint WM_COPYDATA = 0x004A;

    [StructLayout(LayoutKind.Sequential)]
    public struct COPYDATASTRUCT
    {
        public IntPtr dwData;
        public int cbData;
        public IntPtr lpData;
    }

    // ======================================================================
    //  系统托盘（Shell_NotifyIcon；「仅 PPT 显示」桌面零痕迹时的兜底入口）
    // ======================================================================

    /// <summary>托盘回调消息（WM_APP + 0x52）。**0x51 已被"激活"占用，别复用**。</summary>
    public const uint WM_INKTRAY = 0x8000 + 0x52;

    public const uint NIM_ADD = 0x00000000, NIM_MODIFY = 0x00000001,
                      NIM_DELETE = 0x00000002, NIM_SETVERSION = 0x00000004;
    public const uint NIF_MESSAGE = 0x00000001, NIF_ICON = 0x00000002,
                      NIF_TIP = 0x00000004, NIF_SHOWTIP = 0x00000080;

    /// <summary>NOTIFYICON_VERSION_4 的回调码（lParam 低 16 位）。</summary>
    public const int NIN_SELECT = 0x0400, NIN_KEYSELECT = 0x0401;
    /// <summary>右键菜单的通知码（版本 4 下右键发的是 WM_CONTEXTMENU 而不是 WM_RBUTTONUP）。</summary>
    public const int WM_CONTEXTMENU = 0x007B;

    public const uint MF_STRING = 0x00000000;
    public const uint TPM_RIGHTBUTTON = 0x0002, TPM_RETURNCMD = 0x0100;

    /// <summary>系统默认图标（`IDI_APPLICATION`）——取不到 exe 里的图标时用它兜底。</summary>
    public static readonly IntPtr IDI_APPLICATION = new(32512);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        /// <summary>NOTIFYICON_VERSION_4（和 `uTimeout` 共用同一格，这里只认版本）。</summary>
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool Shell_NotifyIconW(uint msg, ref NOTIFYICONDATA data);

    /// <summary>从 PE 资源里取图标（返回取到几个；大/小图标要自己 DestroyIcon）。</summary>
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern int ExtractIconExW(string file, int index,
                                            out IntPtr large, out IntPtr small, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr LoadIconW(IntPtr instance, IntPtr name);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    public static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool AppendMenuW(IntPtr menu, uint flags, UIntPtr item, string text);

    [DllImport("user32.dll")]
    public static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y,
                                            int reserved, IntPtr hwnd, IntPtr rect);

    [DllImport("user32.dll")]
    public static extern bool DestroyMenu(IntPtr menu);

    /// <summary>
    /// 「任务栏重生了」（explorer.exe 重启 / 登录时还没起来）。**托盘图标会跟着消失**，
    /// 必须收到这条消息后重新 NIM_ADD。
    /// </summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint RegisterWindowMessageW(string name);


    /// <summary>往窗口队列塞一条消息。自检里用它模拟"批注键盘模式下按了一个键"。</summary>
    [DllImport("user32.dll")]
    public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    /// <summary>虚拟键 → 扫描码（PPT 窗口消息兜底要拼 WM_KEYDOWN/WM_KEYUP 的 lParam）。</summary>
    [DllImport("user32.dll")]
    public static extern uint MapVirtualKeyW(uint uCode, uint uMapType);

    /// <summary>同步发一条窗口消息（第二个实例叫醒已有实例用，确保不会因为队列忙而丢）。</summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    /// <summary>Unicode 版：发 WM_CHAR / WM_SETTEXT 时必须用它，否则中文会被按 ANSI 截断。</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
    public static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
    public static extern IntPtr SendMessageRect(IntPtr hWnd, uint msg, IntPtr wParam, ref RECT lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
    public static extern IntPtr SendMessageCharFormat(IntPtr hWnd, uint msg, IntPtr wParam, ref CHARFORMAT2W lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
    public static extern IntPtr SendMessageCharRange(IntPtr hWnd, uint msg, IntPtr wParam, ref CHARRANGE lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
    public static extern IntPtr SendMessageParaFormat(IntPtr hWnd, uint msg, IntPtr wParam, ref PARAFORMAT2 lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr LoadLibraryW(string fileName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
    public static extern IntPtr SendMessageString(IntPtr hWnd, uint msg, IntPtr wParam, string lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool UpdateWindow(IntPtr hWnd);

    // ---- 线程消息（PPT 轮询线程 → 主线程的唤醒）---------------------------
    //
    // 为什么不给窗口 PostMessage：**不需要 hwnd**。主循环的消息泵本来就是
    // "当前线程的队列"（`PeekMessage(hWnd: IntPtr.Zero, ...)`），线程消息
    // 直接落在同一个队列里，引擎在 DrainMessages 里认一个自定义消息号就够了。

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    // ---- 子窗口排查（导出对话框探针用）----------------------------------

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

    [DllImport("user32.dll")]
    public static extern IntPtr GetTopWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    public delegate bool EnumChildProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumChildWindows(IntPtr parent, EnumChildProc cb, IntPtr lParam);

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassNameW(IntPtr hWnd, System.Text.StringBuilder s, int n);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr hWnd, out RECT r);

    [DllImport("user32.dll")]
    public static extern int FillRect(IntPtr hdc, ref RECT r, IntPtr brush);

    [DllImport("user32.dll")]
    public static extern IntPtr SetClassLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    public static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder s, int n);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextLengthW(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool SetWindowTextW(IntPtr hWnd, string text);

    [DllImport("gdi32.dll")]
    public static extern IntPtr GetStockObject(int i);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateSolidBrush(uint color);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom,
        int widthEllipse, int heightEllipse);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    /// <summary>CombineRgn 的合并方式：RGN_OR = 2（并集）。</summary>
    public const int RGN_OR = 2;

    [DllImport("gdi32.dll")]
    public static extern int CombineRgn(IntPtr hrgnDst, IntPtr hrgnSrc1, IntPtr hrgnSrc2, int iMode);

    /// <summary>给窗口设置区域；成功后区域归系统所有，不要再 DeleteObject。</summary>
    [DllImport("user32.dll")]
    public static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

    [DllImport("gdi32.dll")]
    public static extern uint SetBkColor(IntPtr hdc, uint color);

    [DllImport("gdi32.dll")]
    public static extern uint SetTextColor(IntPtr hdc, uint color);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr CreateFontW(int cHeight, int cWidth, int cEscapement, int cOrientation,
        int cWeight, uint bItalic, uint bUnderline, uint bStrikeOut, uint iCharSet,
        uint iOutPrecision, uint iClipPrecision, uint iQuality, uint iPitchAndFamily, string pszFaceName);

    [DllImport("user32.dll")]
    public static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    /// <summary>AttachThreadInput：借前台窗口线程的输入队列（"把放映窗提到最前"用，见 PptLaunch）。</summary>
    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    // 注：`MONITORINFO` / `GetMonitorInfo` 上面已经有了（多屏那块用的），这里不再重复定义。
    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromPoint(POINT pt, uint flags);

    /// <summary>`MONITOR_DEFAULTTONEAREST`：窗口不在任何显示器上时给最近的那块。</summary>
    public const uint MONITOR_DEFAULTTONEAREST = 2;

    // ---- painting --------------------------------------------------------

    [StructLayout(LayoutKind.Sequential)]
    public struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public int fErase;
        public RECT rcPaint;
        public int fRestore;
        public int fIncUpdate;
        public unsafe fixed byte rgbReserved[32];
    }

    [DllImport("user32.dll")]
    public static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT ps);

    [DllImport("user32.dll")]
    public static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT ps);

    // ---- screen capture (verification only) ------------------------------

    public const int SM_XVIRTUALSCREEN = 76;
    public const int SM_YVIRTUALSCREEN = 77;
    public const int SM_CXVIRTUALSCREEN = 78;
    public const int SM_CYVIRTUALSCREEN = 79;
    /// <summary>主屏尺寸（绝对原始报的归一化基准，见 Engine.HandleRawInput）。</summary>
    public const int SM_CXSCREEN = 0;
    public const int SM_CYSCREEN = 1;

    /// <summary>SM_DIGITIZER：系统有没有数字化器（触摸 / 笔）。返回值按位解释。</summary>
    public const int SM_DIGITIZER = 94;
    /// <summary>SM_DIGITIZER 的位：内置笔 / 外接笔。有这两位之一，才值得开委托墨迹轨迹。</summary>
    public const int NID_INTEGRATED_PEN = 0x04;
    public const int NID_EXTERNAL_PEN = 0x08;

    public const uint SRCCOPY = 0x00CC0020;
    public const uint DIB_RGB_COLORS = 0;
    public const uint BI_RGB = 0;

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(POINT point);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    /// <summary>前台窗口。PPT 联动用它判"哪个放映窗口在前面"（多个 PPT 实例时挑对那个）。</summary>
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    /// <summary>窗口句柄还有效吗。聚焦放大缓存放映窗时用它判要不要重新找。</summary>
    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hWnd);

    /// <summary>
    /// 最简单的消息框。**只在"没有控制台"的场合用**（WinExe 双击启动）：
    /// 崩溃时那句话没人看得到，至少得让用户看见一眼、知道去哪找详情。
    /// </summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    public const uint MB_OK = 0x00000000;
    public const uint MB_YESNO = 0x00000004;
    public const uint MB_YESNOCANCEL = 0x00000003;
    public const int IDCANCEL = 2;
    public const uint MB_ICONINFORMATION = 0x00000040;
    public const uint MB_ICONERROR = 0x00000010;
    public const uint MB_SETFOREGROUND = 0x00010000;
    public const uint MB_TOPMOST = 0x00040000;
    public const int IDYES = 6;
    public const int IDNO = 7;

    [DllImport("user32.dll")]
    public static extern IntPtr SetFocus(IntPtr hWnd);

    /// <summary>本线程输入队列当前的焦点窗口（别的线程拿着焦点时返回 NULL）。</summary>
    [DllImport("user32.dll")]
    public static extern IntPtr GetFocus();

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr ho);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

    [DllImport("gdi32.dll")]
    public static extern bool BitBlt(IntPtr hdcDest, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, uint rop);

    // =====================================================================
    //  剪贴板（截图落到剪贴板、粘贴图片）
    //
    //  只用 GDI 那套经典格式（CF_DIB / CF_DIBV5 / CF_BITMAP），**不注册
    //  自定义格式、不引 WIC**：
    //    · CF_DIB 是 1993 年就有的格式，任何程序都认（微信、QQ、Office、
    //      画图、浏览器……），比"只写 PNG 格式"通用得多；
    //    · 读的时候优先 CF_DIBV5（它带显式的 alpha 通道和 sRGB 信息），
    //      退回 CF_DIB（alpha 是垃圾，按不透明处理，见 ImageData.Adopt）。
    // =====================================================================

    public const uint CF_BITMAP = 2;
    public const uint CF_DIB = 8;
    public const uint CF_DIBV5 = 17;
    public const uint CF_UNICODETEXT = 13;
    public const uint GMEM_MOVEABLE = 0x0002;

    /// <summary>
    /// 注册一个自定义剪贴板格式（返回它的格式号，同一进程内同一个名字只注册一次）。
    /// 我们用 "InkTeach.InkObjects" 放**我们自己的对象字节**——粘回来仍是可编辑对象，
    /// 而不是一张图（见 ClipboardInk）。
    /// </summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint RegisterClipboardFormat(string lpszFormat);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int GetPriorityClipboardFormat(uint[] paFormatPriorityList, int cFormats);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern UIntPtr GlobalSize(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr GlobalFree(IntPtr hMem);

    // =====================================================================
    //  DWM：合成配速
    // =====================================================================

    /// <summary>
    /// 阻塞到 DWM 完成下一次合成为止。返回 0 表示成功。
    ///
    /// 为什么需要它：Present(1) 是把线程**卡在垂直同步里**，这段时间消息队列
    /// 没人抽，笔再快也得排队。改成"先 DwmFlush 等到合成边界、抽完消息、
    /// 立刻 Present(0)"，输入就不用等了。
    /// </summary>
    [DllImport("dwmapi.dll")]
    public static extern int DwmFlush();

    public const uint QS_ALLINPUT = 0x04FF;

    /// <summary>
    /// 阻塞到"有消息"或超时，二选一先到先返回。
    ///
    /// 用它而不是 Thread.Sleep(1)：Sleep 的精度受系统计时器粒度限制，默认
    /// 一粒就是 15.6ms——足够错过一整个刷新周期。实测配速模式下把 Sleep(1)
    /// 用在空闲分支上，帧数从 60 掉到 47，就是这一粒造成的。
    /// 有消息就立刻返回，所以连续书写时它不引入任何等待。
    /// </summary>
    [DllImport("user32.dll")]
    public static extern uint MsgWaitForMultipleObjectsEx(
        uint count, IntPtr handles, uint timeoutMs, uint wakeMask, uint flags);

    // =====================================================================
    //  合成笔输入（仅开发期实验用）
    // =====================================================================
    // 目的：验证"委托墨迹轨迹"（IDCompositionDelegatedInkTrail）这条通道到底
    // 认不认合成输入。它此前在本机验证不了，是因为只有合成鼠标可用，而系统
    // 很可能只对 PT_PEN 启用这条通道。CreateSyntheticPointerDevice(PT_PEN)
    // 造出来的消息走的是和真笔同一条 WM_POINTER 路径（pointerType = PT_PEN、
    // 带压感），所以能把这条链路跑通。

    public const uint POINTER_FLAG_NEW = 0x00000001;
    public const uint POINTER_FLAG_INRANGE = 0x00000002;
    public const uint POINTER_FLAG_INCONTACT = 0x00000004;
    public const uint POINTER_FLAG_FIRSTBUTTON = 0x00000010;
    public const uint POINTER_FLAG_PRIMARY = 0x00002000;
    public const uint POINTER_FLAG_CONFIDENCE = 0x00004000;

    public const uint PEN_MASK_PRESSURE = 0x00000001;
    public const uint PEN_MASK_ROTATION = 0x00000002;
    public const uint PEN_MASK_TILT_X = 0x00000004;
    public const uint PEN_MASK_TILT_Y = 0x00000008;

    /// <summary>touchMask：`rcContact`（接触区）有效。</summary>
    public const uint TOUCH_MASK_CONTACTAREA = 0x00000001;

    /// <summary>POINTER_FEEDBACK_DEFAULT。合成设备必须给一个反馈模式。</summary>
    public const uint POINTER_FEEDBACK_DEFAULT = 1;

    /// <summary>
    /// POINTER_TYPE_INFO：真实定义里中间是一个 union，最大成员是
    /// **POINTER_TOUCH_INFO（144 字节）**，我们只声明了 pen 分支（120 字节）
    /// 加 24 字节填充 → **托管大小 = 原生步长 = 152**（4 + 4 对齐 + 144）。
    /// 两个分支的**开头都是同一份 POINTER_INFO**，所以按 pen 的字段名填、
    /// 把 type 设成 PT_TOUCH 就能造出一个触摸触点；要写 `rcContact` 就按
    /// `Marshal.OffsetOf` 算出的偏移写（**别写魔法数字**——2026-10-05 之前
    /// 误按 144 排缓冲区，第二个触点整体错位、直接丢失）。
    ///
    /// ⚠ **不许改成 Explicit 叠放**（8.4.0 试过）：布局一换成 Explicit + 两个重叠字段，
    /// 注入就只进得去**一个**触点（第二根手指的按下收不到，实测 `触点 = 1`）。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct POINTER_TYPE_INFO
    {
        public uint type;
        public POINTER_PEN_INFO pen;
        public unsafe fixed byte unionPad[24];
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr CreateSyntheticPointerDevice(uint pointerType, uint maxCount, uint mode);

    /// <summary>
    /// 注入合成指针。⚠ 缓冲区必须按**托管结构体的步长**排
    /// （`Marshal.SizeOf&lt;POINTER_TYPE_INFO&gt;()`，实测 = 原生步长 **152**）；
    /// 步长写错（曾在 8.4.0 误按 144）会让第二个元素整体错位 8 字节 →
    /// **第二个触点收不到**（"一次注入两个新触点只有第一个生效"的根因）。
    /// </summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool InjectSyntheticPointerInput(IntPtr device, IntPtr pointerInfo, uint count);

    // ---- 真实触摸注入（只给自检用；产品不走这条路）-------------------------
    //
    // 和上面的"合成指针"是两套不同的系统能力：
    //   · `InjectSyntheticPointerInput` 造出来的是**合成设备**，系统把它当虚拟笔/触摸，
    //     消息照样走 WM_POINTER，但有些真实链路（手势识别、触摸板、系统手势）不认它；
    //   · `InitializeTouchInjection` / `InjectTouchInput` 走的是**触摸注入**通道：
    //     系统把它当真实触摸数字化器的一批触点（可多点、带接触面积），
    //     所以它是唯一能验证"真触摸屏捏合"这条链路的自动化办法。
    //
    // 前提（不满足就 SKIP，不算失败）：
    //   · 系统支持触摸注入（部分虚拟机/无触摸设备的机器返回 FALSE）；
    //   · 调用进程要够得着目标窗口（本程序自己是前台覆盖层，正常满足）；
    //   · 桌面未锁屏、没有 UAC 安全桌面。
    public const uint TOUCH_FLAG_NONE = 0x00000000;
    public const uint TOUCH_MASK_ORIENTATION = 0x00000002;
    public const uint TOUCH_MASK_PRESSURE = 0x00000004;

    public const uint POINTER_FLAG_DOWN = 0x00010000;
    public const uint POINTER_FLAG_UPDATE = 0x00020000;
    public const uint POINTER_FLAG_UP = 0x00040000;

    /// <summary>TOUCH_FEEDBACK_DEFAULT：让系统画它自己的触点反馈（和真实手指一致）。</summary>
    public const uint TOUCH_FEEDBACK_DEFAULT = 0x00000001;

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool InitializeTouchInjection(uint maxCount, uint dwMode);

    /// <summary>注入一批触点（`contacts` 是 <see cref="POINTER_TOUCH_INFO"/> 数组）。
    /// 同一批里的 pointerId 必须各不相同；每个触点第一次是 DOWN、中间是 UPDATE、最后是 UP。</summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool InjectTouchInput(uint count, IntPtr contacts);

    // ---- 注册表（只读，用来诊断"系统笔设置"）------------------------------
    //
    // 为什么用 P/Invoke 而不是 Microsoft.Win32.Registry：那个类型在 .NET Core 上要额外引包，
    // 而这个项目没有引；advapi32 的这几个函数一直是系统自带的，零依赖。
    //
    // 用途只有一个：把**系统级的笔延迟来源**打印出来。最典型的是"长按当右键"——
    // 笔尖停住不动会被判成长按，而板书时停顿是常态。
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int RegOpenKeyExW(IntPtr hKey, string subKey, uint options, uint samDesired,
                                           out IntPtr phkResult);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int RegQueryValueExW(IntPtr hKey, string valueName, IntPtr reserved,
                                              out uint type, byte[] data, ref uint cbData);

    [DllImport("advapi32.dll", SetLastError = true)]
    public static extern int RegCloseKey(IntPtr hKey);

    public static readonly IntPtr HKEY_CURRENT_USER = new IntPtr(unchecked((int)0x80000001));
    public const uint KEY_READ = 0x00020019;
    public const uint REG_DWORD = 4;
    public const int ERROR_SUCCESS = 0;
    public const int ERROR_FILE_NOT_FOUND = 2;

    /// <summary>
    /// 读一个 HKCU 下的 DWORD。读不到就把原因放在 <paramref name="err"/> 里返回 false
    /// （键不存在 / 值不存在 / 读失败）——**不猜、不用默认值顶替**。
    /// </summary>
    public static bool ReadDword(string subKey, string valueName, out uint value, out string err)
    {
        value = 0;
        err = null;
        if (RegOpenKeyExW(HKEY_CURRENT_USER, subKey, 0, KEY_READ, out IntPtr hk) != ERROR_SUCCESS)
        {
            err = "键不存在";
            return false;
        }
        try
        {
            uint type = 0, cb = 4;
            var buf = new byte[4];
            int rc = RegQueryValueExW(hk, valueName, IntPtr.Zero, out type, buf, ref cb);
            if (rc != ERROR_SUCCESS)
            {
                err = rc == ERROR_FILE_NOT_FOUND ? "值不存在" : $"读失败 rc={rc}";
                return false;
            }
            if (type != REG_DWORD)
            {
                err = $"类型不是 DWORD（{type}）";
                return false;
            }
            value = BitConverter.ToUInt32(buf, 0);
            return true;
        }
        finally { RegCloseKey(hk); }
    }

    public static readonly IntPtr HKEY_CLASSES_ROOT = new IntPtr(unchecked((int)0x80000000));
    public static readonly IntPtr HKEY_LOCAL_MACHINE = new IntPtr(unchecked((int)0x80000002));
    public const uint REG_SZ = 1;
    public const uint REG_EXPAND_SZ = 2;

    /// <summary>
    /// 读一个注册表字符串（REG_SZ / REG_EXPAND_SZ）。valueName 传 null = 读默认值。
    /// 读不到返回 false，原因放 err（和 <see cref="ReadDword"/> 一个规矩：不猜）。
    /// </summary>
    public static bool ReadString(IntPtr root, string subKey, string valueName, out string value, out string err)
    {
        value = null;
        err = null;
        if (RegOpenKeyExW(root, subKey, 0, KEY_READ, out IntPtr hk) != ERROR_SUCCESS)
        {
            err = "键不存在";
            return false;
        }
        try
        {
            uint type = 0, cb = 0;
            int rc = RegQueryValueExW(hk, valueName, IntPtr.Zero, out type, null, ref cb);
            if (rc != ERROR_SUCCESS)
            {
                err = rc == ERROR_FILE_NOT_FOUND ? "值不存在" : $"读失败 rc={rc}";
                return false;
            }
            if (type != REG_SZ && type != REG_EXPAND_SZ)
            {
                err = $"类型不是字符串（{type}）";
                return false;
            }
            var buf = new byte[cb + 2];          // 多给两字节，防 cb 没带结束符
            rc = RegQueryValueExW(hk, valueName, IntPtr.Zero, out type, buf, ref cb);
            if (rc != ERROR_SUCCESS)
            {
                err = $"读失败 rc={rc}";
                return false;
            }
            int n = (int)cb;
            if (n >= 2 && buf[n - 1] == 0 && buf[n - 2] == 0) n -= 2;   // 去掉结尾的 \0\0
            value = System.Text.Encoding.Unicode.GetString(buf, 0, System.Math.Max(0, n));
            return true;
        }
        finally { RegCloseKey(hk); }
    }

    [DllImport("user32.dll")]
    public static extern void DestroySyntheticPointerDevice(IntPtr device);

    public const int POINTER_DEVICE_PRODUCT_STRING_MAX = 520;

    /// <summary>
    /// POINTER_DEVICE_INFO。注意这**不是**指针消息里的 POINTER_INFO——
    /// 第一次写的时候按"displayOrientation + device + type + ..."猜布局，
    /// 结果 GetPointerDevices 把托管堆写坏直接崩进程。字段顺序和大小必须照抄
    /// 官方定义（尾部那 520 个 wchar 是最容易漏的）。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct POINTER_DEVICE_INFO
    {
        public uint displayOrientation;
        public IntPtr device;
        public uint pointerDeviceType;
        public IntPtr monitor;
        public uint startingCursorId;
        public ushort maxActiveContacts;
        public unsafe fixed ushort productString[POINTER_DEVICE_PRODUCT_STRING_MAX];
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetPointerDevices(ref uint deviceCount, [Out] POINTER_DEVICE_INFO[] devices);

    /// <summary>
    /// D1（亚像素输入）用：拿某台指针设备的两个矩形——`pointerDeviceRect` 是设备坐标系
    /// （himetric，0.01mm），`displayRect` 是它在屏幕/虚拟桌面上的像素范围。
    /// 两者做线性映射就能把 `ptHimetricLocation` 还原成**小数像素**（精度约 0.04px，
    /// 而 `ptPixelLocation` 是整数像素）。
    /// </summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetPointerDeviceRects(IntPtr device, out RECT pointerDeviceRect, out RECT displayRect);

    // POINTER_DEVICE_TYPE：设备的"出身"。**这块板子/这支笔的笔尖是不是就在屏幕上**，
    // 就靠它区分（见 Engine.PenDeviceOnScreen）：
    //   INTEGRATED_PEN = 触摸屏自带的笔（写字时笔尖压着屏幕，落点就是笔尖）；
    //   EXTERNAL_PEN   = 外接手写板/数位屏（笔尖在板子上，屏幕上必须给光标指示）。
    public const uint POINTER_DEVICE_TYPE_INTEGRATED_PEN = 0x00000001;
    public const uint POINTER_DEVICE_TYPE_EXTERNAL_PEN = 0x00000002;
    public const uint POINTER_DEVICE_TYPE_INTEGRATED_TOUCH = 0x00000003;
    public const uint POINTER_DEVICE_TYPE_EXTERNAL_TOUCH = 0x00000004;

    /// <summary>按设备句柄（POINTER_INFO.sourceDevice）查这一个设备的详情。</summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetPointerDevice(IntPtr device, out POINTER_DEVICE_INFO pointerDevice);

    // ---- synthetic input (used by the automated input-path test) ----------

    public const uint INPUT_MOUSE = 0;
    public const uint MOUSEEVENTF_MOVE = 0x0001;
    public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    public const uint MOUSEEVENTF_LEFTUP = 0x0004;
    public const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
    public const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx, dy;
        public uint mouseData, dwFlags, time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public MOUSEINPUT mi;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    // ---- 合成键盘输入（自检用：验证全局热键真的能"按"出来）------------------
    //
    // Windows 的 INPUT 是一个**联合体**：前 4 字节是 type，后面按 type 解释成
    // 鼠标 / 键盘 / 硬件事件。上面那个 INPUT 是按鼠标那一支写的（自检一直在用），
    // 这里再给键盘写一支**同布局的**结构，而不是把 INPUT 改成 Explicit 联合：
    // 联合成员的偏移在 x64 是 8、在 x86 是 4，写成 Explicit 就得按位数分两套，
    // 代价比分两份结构大。SendInput 只认那块内存的前 4 字节（type）和 cbSize，
    // 所以传键盘这一支的结构体一样能进去。

    public const uint INPUT_KEYBOARD = 1;
    public const uint KEYEVENTF_KEYUP = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk, wScan;
        public uint dwFlags, time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT_KBD
    {
        public uint type;
        public KEYBDINPUT ki;
        /// <summary>
        /// 补到和 <see cref="INPUT"/> 一样大（这个工程是 x64 的，INPUT = 40 字节）。
        ///
        /// **不是凑数**：SendInput 要求 cbSize 就是 INPUT 的大小（不是"这一支联合体成员"的大小），
        /// 而且它是按 cbSize 当步长遍历数组的——少这几个字节，一次发多个事件就会错位，
        /// 函数直接返回 0（一个事件都没进系统）。第一次写这版就是这样，自检里"注入事件 0/6"，
        /// 而工具一个没换。
        /// </summary>
        private ulong _pad;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT_KBD[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }
}
