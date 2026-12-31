// [职责] 课堂实时分贝仪会话控制器：生命周期、偏好持久化、主循环调度、三接输入小窗、徽章/弹层/壁纸底栏指针交互（组合逻辑/渲染/特效/壁纸）。
// [测试] --noisetest
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using InkLocalization;
using Vortice.Direct2D1;
namespace InkEngine;
internal sealed class NoiseMeterSession : IDisposable
{
    private double _curThrottleMs = NoisePowerPolicy.SmoothThrottleMs;
    private readonly NoiseAudioCapture _capture = new();
    private readonly NoiseMeterRender _render = new();
    private readonly NoiseMeterEffects _effects = new();
    private readonly NoiseMeterWallpaper _wallpaper = new();
    private readonly List<NoiseMicDevice> _devices = new();
    private bool _prefsLoaded, _disposed, _popoverOpen, _ecoActive;
    private int _lastUndoDepth, _lastFinaleSeq;
    private DateTime? _mockWallClock;
    private volatile bool _open;
    private NoisePopoverTab _activeTab;
    private NoiseCaptureStatus? _mockStatus;
    private string _mockDeviceName;
    private float? _simDb;
    private double? _mockLocalSecondsOfDay;
    private long _lastSampleSeq;
    private double _lastThrottleDirtyMs = double.NegativeInfinity;
    private float _anchorX = float.NaN, _anchorY = float.NaN;
    private float _pressX, _pressY, _lastX, _lastY;
    private bool _pressing, _dragging, _resizing, _hoverBadge;
    private float _resizeStartScale = 1f;
    private int _deviceIndex = -1;
    private IntPtr _badgeInputHwnd, _popoverInputHwnd;
    private bool _badgeInputShown, _popoverInputShown;
    private RectF _badgeInputRect = RectF.Empty, _popoverInputRect = RectF.Empty;
    public NoiseMeterLogic Logic { get; } = new();
    public bool Open => _open;
    internal bool PopoverOpen => _popoverOpen;
    internal NoisePopoverTab ActiveTab => _activeTab;
    internal NoiseCaptureStatus EffectiveCaptureStatus => _mockStatus ?? _capture.Status;
    internal string ActiveDeviceName => _mockDeviceName
        ?? (_capture.ActiveDeviceName is { Length: > 0 } s ? s : "系统默认麦克风");
    internal bool HasFullScreenEffect => _open && ((Logic.InAlert && Logic.Config.ScreenFlashOn) || Logic.FinaleActive);
    internal bool HasSimulatedSample => _simDb.HasValue;
    internal bool IsResizing => _resizing;
    internal bool IsDragging => _dragging;
    internal bool IsOverResizeGrip(InkEngine engine, float x, float y)
        => _open && (_resizing || NoiseMeterLayout.HitTestBadge(BadgeRectNow(engine), engine.UiUnit, x, y) == NoiseHitZone.ResizeGrip);
    internal bool ShowResizeGrip => _hoverBadge || _popoverOpen || _resizing || _pressing;
    internal bool ShowSystemMicActionNow => !_simDb.HasValue
        && EffectiveCaptureStatus is NoiseCaptureStatus.AccessDenied or NoiseCaptureStatus.NoDevice;
    internal bool WantsFrame => _open && (_dragging || _resizing || _pressing || (!_ecoActive && (Logic.InAlert || Logic.FinaleActive || Logic.Calibrating
        || (Logic.AlertAnim > 0.001f && Logic.AlertAnim < 0.999f) || Logic.StagePulseAnim > 0f)));
    internal bool InputWindowsShownForTest => _badgeInputShown || _popoverInputShown || _wallpaper.DockInputShownForTest;
    internal bool BadgeInputShownForTest => _badgeInputShown;
    internal bool PopoverInputShownForTest => _popoverInputShown;
    internal bool DockInputShownForTest => _wallpaper.DockInputShownForTest;
    internal bool ReportCloseInputShownForTest => _wallpaper.ReportCloseInputShownForTest;
    internal bool EcoActiveNow => _ecoActive;
    internal bool? ForceEcoForTest { get; set; }
    internal bool WallpaperCachedForTest => _wallpaper.HasCache;
    internal int WallpaperQuoteIndexForTest => _wallpaper.QuoteIndex; internal NoiseMeterWallpaper WallpaperForTest => _wallpaper;
    public void Toggle(InkEngine engine)
    {
        if (_open) Close(engine); else OpenFromUi(engine);
    }
    internal void OpenFromUi(InkEngine engine)
    {
        if (engine == null || _disposed) return;
        LoadPrefs(engine);
        RefreshDevices();
        _lastUndoDepth = engine.Doc.UndoDepth;
        if (_open) return;
        _open = true;
        _popoverOpen = false;
        _activeTab = NoisePopoverTab.Monitor;
        Logic.ResetMinimalTimer();
        _pressing = _dragging = _resizing = false;
        _lastThrottleDirtyMs = double.NegativeInfinity;
        _lastSampleSeq = _capture.SampleSeq;
        StartCapture(engine);
        SyncInputWindows(engine);
        engine._dirty = true;
        engine.NotifyUiStateChanged();
    }
    internal void Close(InkEngine engine)
    {
        if (!_open) return;
        _open = false;
        _popoverOpen = false;
        _pressing = _dragging = _resizing = _hoverBadge = false;
        _capture.Stop(); NoiseSoundSynth.Stop();
        HideInputWindows();
        _wallpaper.ReleaseCache();
        if (engine != null) { engine._dirty = true; engine.NotifyUiStateChanged(); }
    }
    public void Dispose()
    {
        if (_disposed) return;
        _open = false;
        _capture.Dispose(); NoiseSoundSynth.Stop();
        HideInputWindows();
        DestroyInputWindow(ref _badgeInputHwnd);
        DestroyInputWindow(ref _popoverInputHwnd);
        _wallpaper.Dispose();
        _render.Dispose();
        _effects.Dispose();
        _disposed = true;
    }
    private void StartCapture(InkEngine engine)
    {
        if (_disposed) return;
        _lastSampleSeq = _capture.SampleSeq;
        if (_mockStatus.HasValue || _simDb.HasValue || engine.SelfCheckMode) return;
        try { _capture.Start(Logic.Config.DeviceId, () => engine.WakeMainLoop()); }
        catch (Exception) { /* 有意忽略：启动采集失败由状态区提示（ADR-005 D5） */ }
    }
    internal void LoadPrefs(InkEngine engine)
    {
        if (_prefsLoaded || engine == null) return;
        _prefsLoaded = true;
        var screen = ScreenRectPhysical(engine);
        float dpi = engine.DpiScale > 0f ? engine.DpiScale : 1f;
        string pos = engine.GetUiPref("noisePos");
        var parts = string.IsNullOrEmpty(pos) ? null : pos.Split(',');
        if (parts != null && parts.Length == 2)
        {
            float lx = ParseFloat(parts[0], float.NaN), ly = ParseFloat(parts[1], float.NaN);
            if (!float.IsNaN(lx) && !float.IsNaN(ly))
            {
                _anchorX = screen.MinX + lx * dpi;
                _anchorY = screen.MinY + ly * dpi;
            }
        }
        int preset = -1;
        if (int.TryParse(engine.GetUiPref("noisePreset"), out int p) && p >= 0 && p <= 3)
            preset = p;
        if (float.TryParse(engine.GetUiPref("noiseScale"), NumberStyles.Float, CultureInfo.InvariantCulture, out float scale))
            Logic.Config.SetUserScale(scale);
        bool hasYellow = int.TryParse(engine.GetUiPref("noiseYellow"), out int y);
        bool hasRed = int.TryParse(engine.GetUiPref("noiseRed"), out int r);
        bool hasHold = int.TryParse(engine.GetUiPref("noiseHold"), out int h);
        if (preset == 3) Logic.Config.ApplyPreset(NoisePreset.Custom);
        else if (preset >= 0) Logic.Config.ApplyPreset((NoisePreset)preset);
        // 显式 0/1/2 预设直接生效，不让旧键（Exam 也可能落过键）把 Preset 顶成 Custom；
        // Custom(3) 或老配置缺 noisePreset 时才按顺序加载自定义阈值。
        if (preset == 3 || preset < 0)
        {
            if (hasYellow) Logic.Config.SetYellowDb(y);
            if (hasRed) Logic.Config.SetRedDb(r);
            if (hasHold) Logic.Config.SetHoldSeconds(h);
        }
        if (float.TryParse(engine.GetUiPref("noiseCalib"), NumberStyles.Float, CultureInfo.InvariantCulture, out float cal))
            Logic.Config.SetCalibrationOffset(cal);
        Logic.Config.SoundAlertOn = engine.GetUiPref("noiseSound") == "1";
        Logic.Config.FinaleSoundOn = engine.GetUiPref("noiseFinaleSound") != "0";
        string flash = engine.GetUiPref("noiseScreenFlash");
        if (flash != null) Logic.Config.ScreenFlashOn = flash != "0";
        Logic.Config.DeviceId = engine.GetUiPref("noiseDevice") ?? "";
        if (int.TryParse(engine.GetUiPref("noiseEffect"), out int effect) && effect >= 0 && effect <= 2)
            Logic.Config.EffectStyle = (NoiseEffectStyle)effect;
        if (int.TryParse(engine.GetUiPref("noiseXianxiaStyle"), out int xs) && (xs == 1 || xs == 2))
            Logic.Config.SetSavedXianxiaStyle((NoiseEffectStyle)xs);
        if (Logic.Config.EffectStyle != NoiseEffectStyle.None)
            Logic.Config.SetSavedXianxiaStyle(Logic.Config.EffectStyle);
        if (int.TryParse(engine.GetUiPref("noiseMinutes"), out int minutes)) Logic.Config.SetTargetMinutes(minutes);
        if (int.TryParse(engine.GetUiPref("noiseDrain"), out int drain) && drain >= 0 && drain <= 2)
            Logic.Config.DrainLevel = (NoiseDrainLevel)drain;
        if (int.TryParse(engine.GetUiPref("noiseSchedMode"), out int sched) && sched >= 0 && sched <= 1)
            Logic.Config.ScheduleMode = (NoiseScheduleMode)sched;
        if (int.TryParse(engine.GetUiPref("noiseBreak"), out int brk)) Logic.Config.SetBreakMinutes(brk);
        if (int.TryParse(engine.GetUiPref("noiseStartMin"), out int startMin)) Logic.Config.SetScheduleStartMinute(startMin);
        if (int.TryParse(engine.GetUiPref("noisePeriods"), out int periods)) Logic.Config.SetSchedulePeriodCount(periods);
        Logic.Config.AutoLectureOn = engine.GetUiPref("noiseAutoLecture") != "0";
        Logic.Config.FinalSprintOn = engine.GetUiPref("noiseFinalSprint") != "0";
        if (int.TryParse(engine.GetUiPref("noiseWpTheme"), out int wpTheme) && wpTheme >= 0 && wpTheme <= 3)
            Logic.Config.WallpaperTheme = (NoiseWallpaperTheme)wpTheme;
        Logic.Cultivation.Load(engine.SelfCheckMode);
    }
    internal void SavePrefs(InkEngine engine)
    {
        if (engine == null) return;
        var cfg = Logic.Config;
        var screen = ScreenRectPhysical(engine);
        float dpi = engine.DpiScale > 0f ? engine.DpiScale : 1f;
        string pos = float.IsNaN(_anchorX) || float.IsNaN(_anchorY) ? null
            : string.Format(CultureInfo.InvariantCulture, "{0:0.#},{1:0.#}",
                (_anchorX - screen.MinX) / dpi, (_anchorY - screen.MinY) / dpi);
        engine.SetUiPref("noisePos", pos);
        engine.SetUiPref("noiseScale", MathF.Abs(cfg.UserScale - 1f) < 0.0005f ? null
            : cfg.UserScale.ToString("F2", CultureInfo.InvariantCulture));
        SetIntPref(engine, "noiseYellow", cfg.YellowDb, NoiseMeterConfig.DefaultYellowDb);
        SetIntPref(engine, "noiseRed", cfg.RedDb, NoiseMeterConfig.DefaultRedDb);
        SetIntPref(engine, "noiseHold", cfg.HoldSeconds, NoiseMeterConfig.DefaultHoldSec);
        engine.SetUiPref("noiseCalib", MathF.Abs(cfg.CalibrationOffsetDb) < 0.0005f ? null
            : cfg.CalibrationOffsetDb.ToString("F2", CultureInfo.InvariantCulture));
        engine.SetUiPref("noiseSound", cfg.SoundAlertOn ? "1" : null);
        engine.SetUiPref("noiseFinaleSound", cfg.FinaleSoundOn ? null : "0");
        engine.SetUiPref("noiseScreenFlash", cfg.ScreenFlashOn ? null : "0");
        engine.SetUiPref("noisePreset", cfg.Preset == NoisePreset.SelfStudy ? null : ((int)cfg.Preset).ToString());
        engine.SetUiPref("noiseDevice", string.IsNullOrEmpty(cfg.DeviceId) ? null : cfg.DeviceId);
        engine.SetUiPref("noiseEffect", cfg.EffectStyle == NoiseEffectStyle.None ? null : ((int)cfg.EffectStyle).ToString());
        engine.SetUiPref("noiseXianxiaStyle", cfg.XianxiaStyle == NoiseEffectStyle.FiveElements ? "2" : null);
        SetIntPref(engine, "noiseMinutes", cfg.TargetMinutes, NoiseMeterConfig.DefaultTargetMinutes);
        engine.SetUiPref("noiseDrain", cfg.DrainLevel == NoiseDrainLevel.Standard ? null : ((int)cfg.DrainLevel).ToString());
        engine.SetUiPref("noiseSchedMode", cfg.ScheduleMode == NoiseScheduleMode.ManualCycle ? null : ((int)cfg.ScheduleMode).ToString());
        SetIntPref(engine, "noiseBreak", cfg.BreakMinutes, NoiseMeterConfig.DefaultBreakMinutes);
        SetIntPref(engine, "noiseStartMin", cfg.ScheduleStartMinuteOfDay, NoiseMeterConfig.DefaultScheduleStartMinute);
        SetIntPref(engine, "noisePeriods", cfg.SchedulePeriodCount, NoiseMeterConfig.DefaultSchedulePeriodCount);
        engine.SetUiPref("noiseAutoLecture", cfg.AutoLectureOn ? null : "0");
        engine.SetUiPref("noiseFinalSprint", cfg.FinalSprintOn ? null : "0");
        SetIntPref(engine, "noiseWpTheme", (int)cfg.WallpaperTheme, 0);
    }
    private static void SetIntPref(InkEngine engine, string key, int value, int def)
        => engine.SetUiPref(key, value == def ? null : value.ToString());
    private static float ParseFloat(string raw, float fallback)
        => float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
           && !float.IsNaN(v) && !float.IsInfinity(v) ? v : fallback;
    private void RefreshDevices()
    {
        try
        {
            var list = _capture.EnumerateDevices();
            _devices.Clear();
            if (list != null) _devices.AddRange(list);
        }
        catch (Exception) { /* 有意忽略：设备枚举失败按无设备处理（ADR-005 D5） */ }
        _deviceIndex = -1;
        for (int i = 0; i < _devices.Count; i++)
            if (string.Equals(_devices[i].Id, Logic.Config.DeviceId, StringComparison.Ordinal)) { _deviceIndex = i; break; }
        if (_deviceIndex < 0 && _devices.Count > 0) _deviceIndex = 0;
    }
    internal void Step(InkEngine engine) => StepInternal(engine, engine != null ? engine.NowMs : 0d);
    internal void StepAtForTest(InkEngine engine, double fakeNowMs) => StepInternal(engine, fakeNowMs);
    private void StepInternal(InkEngine engine, double nowMs)
    {
        if (!_open || _disposed || engine == null) return;
        Logic.Cultivation.TickConfirm(nowMs);
        bool teacherActive = engine._drawing || engine.ActiveStroke != null || engine.DocCam.Active
            || engine.Doc.UndoDepth != _lastUndoDepth;
        if (teacherActive) Logic.NotifyTeacherActivity();
        _lastUndoDepth = engine.Doc.UndoDepth;
        bool hasSample = false;
        float rawDb = -90f;
        if (_simDb.HasValue)
        {
            hasSample = true;
            rawDb = _simDb.Value - NoiseMeterConfig.BaseDbfsToDbOffset;
        }
        else if (EffectiveCaptureStatus == NoiseCaptureStatus.Running)
        {
            long seq = _capture.SampleSeq;
            if (seq != _lastSampleSeq) { _lastSampleSeq = seq; hasSample = true; rawDb = _capture.LatestRawDbfs; }
        }
        double localSec = _mockLocalSecondsOfDay ?? DateTime.Now.TimeOfDay.TotalSeconds;
        Logic.Step(nowMs, rawDb, hasSample, out bool triggerSound, localSec);
        NoiseSoundSynth.Sync(Logic, ref _lastFinaleSeq, triggerSound, engine.SelfCheckMode);
        if (WallpaperVisibleNow(engine))
        {
            if (_wallpaper.AdvanceQuote(nowMs)) engine._dirty = true;
        }
        else if (_wallpaper.HasCache) _wallpaper.ReleaseCache();
        bool lowMem = ForceEcoForTest ?? DocMemory.Low;
        bool highPressure = ForceEcoForTest == false ? false : FramePressureValve.Host.HighPressure;
        _ecoActive = NoisePowerPolicy.IsEcoActive(lowMem, highPressure);
        bool anim = Logic.InAlert || Logic.FinaleActive || Logic.Calibrating || Logic.StagePulseAnim > 0f
            || (Logic.AlertAnim > 0.001f && Logic.AlertAnim < 0.999f);
        _curThrottleMs = NoisePowerPolicy.ResolveThrottleMs(WallpaperVisibleNow(engine), anim,
            lowMem, highPressure, engine._virtualW, engine._virtualH);
        bool immediate = _dragging || _resizing || _pressing || _curThrottleMs <= 0.5;
        double delta = nowMs - _lastThrottleDirtyMs;
        if (immediate || double.IsInfinity(delta) || double.IsNaN(delta) || delta >= _curThrottleMs - 0.5)
        { engine._dirty = true; _lastThrottleDirtyMs = nowMs; }
        SyncInputWindows(engine);
    }
    internal int NextWaitMs(double nowMs)
    {
        if (!_open || _disposed || WantsFrame) return 0;
        double delta = nowMs - _lastThrottleDirtyMs;
        if (double.IsInfinity(delta) || double.IsNaN(delta)) return 1;
        return Math.Clamp((int)Math.Ceiling(_curThrottleMs - delta), 1, (int)Math.Ceiling(_curThrottleMs));
    }
    internal void SyncInputWindows(InkEngine engine)
    {
        if (!_open || !engine.PassThrough) { HideInputWindows(); return; }
        SyncOneWindow(engine, ref _badgeInputHwnd, ref _badgeInputShown, ref _badgeInputRect,
            "InkTeachNoiseBadgeInput", BadgeRectNow(engine), true);
        bool popNeeded = _popoverOpen;
        RectF popRect = popNeeded ? PopoverRectNow(engine) : RectF.Empty;
        SyncOneWindow(engine, ref _popoverInputHwnd, ref _popoverInputShown, ref _popoverInputRect,
            "InkTeachNoisePopoverInput", popRect, popNeeded);
        bool dockNeeded = WallpaperVisibleNow(engine);
        RectF dockRect = dockNeeded ? NoiseMeterWallpaper.DockRect(ScreenRectPhysical(engine), engine.UiUnit) : RectF.Empty;
        _wallpaper.SyncDockInputWindow(engine, dockRect, dockNeeded);
        _wallpaper.SyncReportCloseWindow(engine, ScreenRectPhysical(engine), engine.UiUnit, Logic, dockNeeded);
    }
    private void SyncOneWindow(InkEngine engine, ref IntPtr hwnd, ref bool shown, ref RectF rect,
        string title, in RectF box, bool needed)
    {
        if (!needed || box.IsEmpty)
        {
            if (hwnd != IntPtr.Zero && shown) Native.ShowWindow(hwnd, Native.SW_HIDE);
            shown = false;
            rect = RectF.Empty;
            return;
        }
        if (hwnd == IntPtr.Zero) EnsureInputWindow(engine, ref hwnd, title);
        if (hwnd == IntPtr.Zero || (shown && SameRect(rect, box))) return;
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST,
            (int)MathF.Floor(box.MinX), (int)MathF.Floor(box.MinY),
            Math.Max(1, (int)MathF.Ceiling(box.MaxX - box.MinX)),
            Math.Max(1, (int)MathF.Ceiling(box.MaxY - box.MinY)),
            Native.SWP_NOACTIVATE | (shown ? 0 : Native.SWP_SHOWWINDOW));
        rect = box;
        shown = true;
    }
    private static void EnsureInputWindow(InkEngine engine, ref IntPtr hwnd, string title)
    {
        long exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW
                     | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED;
        hwnd = Native.CreateWindowEx(exStyle, engine._className, title, 0x80000000L, 0, 0, 1, 1,
            IntPtr.Zero, IntPtr.Zero, engine._hInstance, IntPtr.Zero);
        if (hwnd == IntPtr.Zero)
        {
            Console.WriteLine("分贝仪接输入小窗创建失败: " + Marshal.GetLastWin32Error());
            return;
        }
        Native.SetLayeredWindowAttributes(hwnd, 0, 1, Native.LWA_ALPHA);
        Native.DisableSystemPressAndHold(hwnd);
    }
    private void HideInputWindows()
    {
        HideOne(ref _badgeInputHwnd, ref _badgeInputShown, ref _badgeInputRect);
        HideOne(ref _popoverInputHwnd, ref _popoverInputShown, ref _popoverInputRect);
        _wallpaper.HideDockInputWindow();
    }
    private static void HideOne(ref IntPtr hwnd, ref bool shown, ref RectF rect)
    {
        if (hwnd != IntPtr.Zero && shown) Native.ShowWindow(hwnd, Native.SW_HIDE);
        shown = false;
        rect = RectF.Empty;
    }
    private static void DestroyInputWindow(ref IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        Native.DestroyWindow(hwnd);
        hwnd = IntPtr.Zero;
    }
    internal bool IsInputWindow(IntPtr h)
        => h != IntPtr.Zero && (h == _badgeInputHwnd || h == _popoverInputHwnd || _wallpaper.IsInputWindow(h));
    internal void ReassertTopmost(bool forcePromote = false)
    {
        ReassertOne(_badgeInputHwnd, _badgeInputShown, forcePromote);
        ReassertOne(_popoverInputHwnd, _popoverInputShown, forcePromote);
        _wallpaper.ReassertTopmost(forcePromote);
    }
    private static void ReassertOne(IntPtr hwnd, bool shown, bool forcePromote)
    {
        if (!shown || hwnd == IntPtr.Zero) return;
        if (forcePromote)
            Native.SetWindowPos(hwnd, Native.HWND_NOTOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }
    internal IntPtr InputWndProc(InkEngine engine, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        void SetPointerCanvas(float sx, float sy)
        {
            float cx = sx, cy = sy;
            engine.ScreenToCanvas(ref cx, ref cy);
            engine.PointerX = cx; engine.PointerY = cy; engine.PointerInside = true;
        }
        bool Read(uint id, out float sx, out float sy, out uint ptype)
        {
            sx = sy = 0f; ptype = 0;
            if (!engine.ReadPointer(id, out sx, out sy, out _, out _, out ptype)) return false;
            SetPointerCanvas(sx, sy);
            return true;
        }
        switch (msg)
        {
            case Native.WM_NCHITTEST: engine._cntNcHitTest++; engine._cntNcHitClient++; return new IntPtr(Native.HTCLIENT);
            case Native.WM_MOUSEACTIVATE: return new IntPtr(Native.MA_NOACTIVATE);
            case Native.WM_POINTERACTIVATE: return new IntPtr(Native.PA_NOACTIVATE);
            case Native.WM_SETCURSOR: engine.ApplyCursor(force: true); return new IntPtr(1);
            case Native.WM_ERASEBKGND: return new IntPtr(1);
            case Native.WM_PAINT:
                Native.BeginPaint(hWnd, out var ps); Native.EndPaint(hWnd, ref ps); return IntPtr.Zero;
            case Native.WM_POINTERDOWN:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (!Read(id, out float sx, out float sy, out uint ptype)) return IntPtr.Zero;
                engine.StampInput(); engine._cntDown++; engine.LastPointerType = ptype;
                if (PointerDown(engine, sx, sy)) { engine._drawing = false; if (_open) Native.SetCapture(hWnd); }
                engine._dirty = true; engine.ApplyCursor();
                return IntPtr.Zero;
            }
            case Native.WM_POINTERUPDATE:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (!Read(id, out float sx, out float sy, out uint ptype)) return IntPtr.Zero;
                engine.StampInput(); engine._cntMove++; engine.LastPointerType = ptype;
                PointerMove(engine, sx, sy);
                engine._dirty = true; engine.ApplyCursor();
                return IntPtr.Zero;
            }
            case Native.WM_POINTERUP:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (Read(id, out float sx, out float sy, out _))
                {
                    engine.StampInput(); engine._cntUp++;
                    PointerUp(engine, sx, sy);
                }
                Native.ReleaseCapture();
                engine._drawing = false; engine._dirty = true; engine.ApplyCursor();
                return IntPtr.Zero;
            }
            case Native.WM_POINTERCAPTURECHANGED:
                engine._cntCaptureLost++;
                CancelGesture();
                engine._dirty = true;
                return IntPtr.Zero;
            case Native.WM_POINTERLEAVE:
                engine._dirty = true;
                return IntPtr.Zero;
            default: return IntPtr.Zero;
        }
    }
    internal RectF BadgeRectNow(InkEngine engine)
    {
        var screen = ScreenRectPhysical(engine);
        return NoiseMeterLayout.BadgeRect(screen, engine.UiUnit, _anchorX, _anchorY,
            Logic.Config.UserScale, Logic.AlertAnim, Logic.Config.EffectStyle != NoiseEffectStyle.None);
    }
    internal RectF PopoverRectNow(InkEngine engine)
    {
        var screen = ScreenRectPhysical(engine);
        return NoiseMeterLayout.BuildPopover(screen, BadgeRectNow(engine), engine.UiUnit,
            _activeTab, Logic.Config.ScheduleMode, ShowSystemMicActionNow, Logic.Config.IsMinimalMode).Popover;
    }
    internal bool Contains(InkEngine engine, float x, float y)
    {
        if (!_open) return false;
        if (BadgeRectNow(engine).Contains(x, y)) return true;
        return _popoverOpen && PopoverRectNow(engine).Contains(x, y);
    }
    internal bool WallpaperVisibleNow(InkEngine engine)
        => _open && !_disposed && engine != null && Logic.Config.WallpaperOn
           && !engine.BoardOn && !engine.DocView.IsOpen && !engine.DocCam.Active && !engine.PptMode;
    internal bool HitLayer(InkEngine engine, float x, float y)
    {
        if (!_open) return false;
        if (WallpaperVisibleNow(engine))
        {
            var screen = ScreenRectPhysical(engine);
            if (_wallpaper.HitTestDock(screen, engine.UiUnit, x, y) >= 0) return true;
            if (_wallpaper.HitTestReportClose(screen, engine.UiUnit, Logic, x, y)) return true;
        }
        return Contains(engine, x, y) || _popoverOpen;
    }
    internal bool PointerDown(InkEngine engine, float x, float y)
    {
        if (!_open) return false;
        var screen = ScreenRectPhysical(engine);
        if (WallpaperVisibleNow(engine))
        {
            if (_wallpaper.HitTestReportClose(screen, engine.UiUnit, Logic, x, y))
            { Logic.DismissReportCard(); engine._dirty = true; SyncInputWindows(engine); return true; }
            int dockHit = _wallpaper.HitTestDock(screen, engine.UiUnit, x, y);
            if (dockHit >= 0) { HandleWallpaperDock(engine, dockHit); engine._dirty = true; return true; }
        }
        var badge = BadgeRectNow(engine);
        if (_popoverOpen)
        {
            var rects = NoiseMeterLayout.BuildPopover(screen, badge, engine.UiUnit, _activeTab,
                Logic.Config.ScheduleMode, ShowSystemMicActionNow, Logic.Config.IsMinimalMode);
            if (rects.Popover.Contains(x, y))
            {
                HandleZone(engine, NoiseMeterLayout.HitTestPopover(rects, x, y));
                engine._dirty = true;
                return true;
            }
        }
        NoiseHitZone badgeHit = NoiseMeterLayout.HitTestBadge(badge, engine.UiUnit, x, y);
        if (badgeHit == NoiseHitZone.None)
        {
            if (_popoverOpen) DismissPopover(engine);
            return false;
        }
        if (badgeHit == NoiseHitZone.FullscreenBtn) { ToggleFullscreenWallpaper(engine); return true; }
        _pressX = x; _pressY = y; _lastX = x; _lastY = y;
        if (badgeHit == NoiseHitZone.ResizeGrip)
        {
            if (float.IsNaN(_anchorX) || float.IsNaN(_anchorY)) { _anchorX = badge.MinX; _anchorY = badge.MinY; }
            _resizing = true; _pressing = false; _dragging = false;
            _resizeStartScale = Logic.Config.UserScale;
            return true;
        }
        _pressing = true; _dragging = false;
        if (float.IsNaN(_anchorX) || float.IsNaN(_anchorY)) { _anchorX = badge.MinX; _anchorY = badge.MinY; }
        return true;
    }
    internal bool PointerMove(InkEngine engine, float x, float y)
    {
        if (!_open) return false;
        if (_resizing)
        {
            Logic.Config.SetUserScale(NoiseMeterLayout.ComputeResizeScale(_resizeStartScale, x - _pressX, y - _pressY, engine.UiUnit));
            engine._dirty = true;
            return true;
        }
        if (_pressing)
        {
            float threshold = 4f * MathF.Max(engine.UiUnit, 0.01f);
            if (!_dragging && (MathF.Abs(x - _pressX) > threshold || MathF.Abs(y - _pressY) > threshold))
            {
                _dragging = true;
                _popoverOpen = false;
            }
            if (_dragging)
            {
                _anchorX += x - _lastX;
                _anchorY += y - _lastY;
                ClampAnchor(engine);
            }
            _lastX = x; _lastY = y;
            engine._dirty = true;
            return true;
        }
        bool hover = BadgeRectNow(engine).Contains(x, y)
            || (_popoverOpen && PopoverRectNow(engine).Contains(x, y));
        if (hover != _hoverBadge) { _hoverBadge = hover; engine._dirty = true; }
        return _hoverBadge;
    }
    internal bool PointerUp(InkEngine engine, float x, float y)
    {
        if (!_open) return false;
        if (_resizing)
        {
            _resizing = false;
            var finalBadge = BadgeRectNow(engine);
            _anchorX = finalBadge.MinX; _anchorY = finalBadge.MinY;
            SavePrefs(engine);
            engine._dirty = true;
            return true;
        }
        if (_dragging)
        {
            _dragging = false; _pressing = false;
            SavePrefs(engine);
            engine._dirty = true;
            return true;
        }
        if (_pressing)
        {
            _pressing = false;
            _popoverOpen = !_popoverOpen;
            engine._dirty = true;
            return true;
        }
        return false;
    }
    internal bool DismissPopover(InkEngine engine)
    {
        if (!_popoverOpen) return false;
        _popoverOpen = false;
        if (engine != null) engine._dirty = true;
        return true;
    }
    internal bool DismissWallpaper(InkEngine engine)
    {
        if (!WallpaperVisibleNow(engine)) return false;
        Logic.Config.WallpaperOn = false;
        _wallpaper.ReleaseCache(); _wallpaper.HideDockInputWindow();
        if (engine != null) { SavePrefs(engine); SyncInputWindows(engine); engine._dirty = true; }
        return true;
    }
    internal void ToggleFullscreenWallpaper(InkEngine engine)
    {
        if (engine == null) return;
        if (Logic.Config.WallpaperOn)
        { DismissWallpaper(engine); SavePrefs(engine); SyncInputWindows(engine); return; }
        if (engine.BoardOn || engine.DocView.IsOpen || engine.DocCam.Active || engine.PptMode)
        { engine.ShowToast(Loc.Tr("白板或课件模式下不支持全屏壁纸，切回桌面即可全屏"), 2200); return; }
        _popoverOpen = false; Logic.Config.WallpaperOn = true; SavePrefs(engine); SyncInputWindows(engine); engine._dirty = true;
    }
    internal void PrepareWallpaper(ID2D1DeviceContext ctx, InkEngine engine, int width, int height)
        => _wallpaper.PrepareCache(ctx, engine, Logic, width, height, IsEcoActiveNow(engine));
    internal void RenderWallpaper(ID2D1DeviceContext ctx, InkEngine engine, int width, int height)
        => _wallpaper.Render(ctx, engine, Logic, width, height, _mockWallClock ?? DateTime.Now, IsEcoActiveNow(engine));
    private bool IsEcoActiveNow(InkEngine engine)
        => NoisePowerPolicy.IsEcoActive(ForceEcoForTest ?? DocMemory.Low, ForceEcoForTest == false ? false : FramePressureValve.Host.HighPressure);
    private void CycleWallpaperTheme(InkEngine engine)
    {
        Logic.Config.WallpaperTheme = NoiseMeterWallpaper.NextTheme(Logic.Config.WallpaperTheme, Logic.Config.IsMinimalMode);
        _wallpaper.ResetQuote(); SavePrefs(engine); engine._dirty = true;
    }
    private void HandleWallpaperDock(InkEngine engine, int hit)
    {
        switch (hit)
        {
            case 0: Logic.ToggleManualLecture(); break;
            case 1: CycleWallpaperTheme(engine); break;
            case 2: _wallpaper.NextQuote(engine.NowMs); break;
            case 3: DismissWallpaper(engine); break;
        }
        engine._dirty = true;
    }
    private void CancelGesture() => _pressing = _dragging = _resizing = false;
    private void ClampAnchor(InkEngine engine)
    {
        var screen = ScreenRectPhysical(engine);
        var badge = BadgeRectNow(engine);
        float m = 8f * MathF.Max(engine.UiUnit, 0.01f);
        if (badge.MinX < screen.MinX + m) _anchorX += screen.MinX + m - badge.MinX;
        else if (badge.MaxX > screen.MaxX - m) _anchorX += screen.MaxX - m - badge.MaxX;
        if (badge.MinY < screen.MinY + m) _anchorY += screen.MinY + m - badge.MinY;
        else if (badge.MaxY > screen.MaxY - m) _anchorY += screen.MaxY - m - badge.MaxY;
    }
    private void HandleZone(InkEngine engine, NoiseHitZone zone)
    {
        switch (zone)
        {
            case NoiseHitZone.None: case NoiseHitZone.PopoverBody: return;
            case NoiseHitZone.ModeMinimal: SetTopMode(engine, minimal: true); return;
            case NoiseHitZone.ModeXianxia: SetTopMode(engine, minimal: false); return;
            case NoiseHitZone.PopClose: DismissPopover(engine); return;
            case NoiseHitZone.PopExit: Close(engine); return;
            case NoiseHitZone.PopLecture: Logic.ToggleManualLecture(); break;
            case NoiseHitZone.PopPause: Logic.SetPaused(!Logic.Paused); break;
            case NoiseHitZone.TabMonitor: _activeTab = NoisePopoverTab.Monitor; break;
            case NoiseHitZone.TabEffects: _activeTab = NoisePopoverTab.Effects; break;
            case NoiseHitZone.TabRealm: _activeTab = NoisePopoverTab.Realm; break;
            case NoiseHitZone.PresetSelfStudy: SetPreset(engine, NoisePreset.SelfStudy); break;
            case NoiseHitZone.PresetExam: SetPreset(engine, NoisePreset.Exam); break;
            case NoiseHitZone.PresetDiscussion: SetPreset(engine, NoisePreset.Discussion); break;
            case NoiseHitZone.YellowMinus: AdjustYellow(engine, -1); break;
            case NoiseHitZone.YellowPlus: AdjustYellow(engine, 1); break;
            case NoiseHitZone.RedMinus: AdjustRed(engine, -1); break;
            case NoiseHitZone.RedPlus: AdjustRed(engine, 1); break;
            case NoiseHitZone.HoldMinus: AdjustHold(engine, -1); break;
            case NoiseHitZone.HoldPlus: AdjustHold(engine, 1); break;
            case NoiseHitZone.MicCycle: CycleDevice(engine); return;
            case NoiseHitZone.CalibrateBtn: if (!Logic.Calibrating) Logic.StartCalibration(); break;
            case NoiseHitZone.ToggleScreenFlash: Logic.Config.ScreenFlashOn = !Logic.Config.ScreenFlashOn; SavePrefs(engine); break;
            case NoiseHitZone.ToggleAutoLecture: Logic.Config.AutoLectureOn = !Logic.Config.AutoLectureOn; SavePrefs(engine); break;
            case NoiseHitZone.ToggleSound: Logic.Config.SoundAlertOn = !Logic.Config.SoundAlertOn; SavePrefs(engine); break;
            case NoiseHitZone.ToggleFinaleSound: Logic.Config.FinaleSoundOn = !Logic.Config.FinaleSoundOn; if (!Logic.Config.FinaleSoundOn) NoiseSoundSynth.Stop(); SavePrefs(engine); break;
            case NoiseHitZone.ResetExceedCount: Logic.ResetExceedCount(); break;
            case NoiseHitZone.ResetDefaults: ResetDefaults(engine); break;
            case NoiseHitZone.OpenSystemMic: OpenSystemMic(engine); break;
            case NoiseHitZone.EffectThreeFlowers: SetEffect(engine, NoiseEffectStyle.ThreeFlowers); break;
            case NoiseHitZone.EffectFiveElements: SetEffect(engine, NoiseEffectStyle.FiveElements); break;
            case NoiseHitZone.SchedManual: SetScheduleMode(engine, NoiseScheduleMode.ManualCycle); break;
            case NoiseHitZone.SchedDaily: SetScheduleMode(engine, NoiseScheduleMode.DailySchedule); break;
            case NoiseHitZone.StartTimeMinus: AdjustStartMinute(engine, -5); break;
            case NoiseHitZone.StartTimePlus: AdjustStartMinute(engine, 5); break;
            case NoiseHitZone.PeriodMinus: AdjustPeriods(engine, -1); break;
            case NoiseHitZone.PeriodPlus: AdjustPeriods(engine, 1); break;
            case NoiseHitZone.BreakMinus: AdjustBreak(engine, -1); break;
            case NoiseHitZone.BreakPlus: AdjustBreak(engine, 1); break;
            case NoiseHitZone.DurPreset0: SetDuration(engine, NoiseMeterConfig.QuickMinutes[0]); break;
            case NoiseHitZone.DurPreset1: SetDuration(engine, NoiseMeterConfig.QuickMinutes[1]); break;
            case NoiseHitZone.DurPreset2: SetDuration(engine, NoiseMeterConfig.QuickMinutes[2]); break;
            case NoiseHitZone.DurPreset3: SetDuration(engine, NoiseMeterConfig.QuickMinutes[3]); break;
            case NoiseHitZone.DurMinus: SetDuration(engine, Logic.Config.TargetMinutes - 5); break;
            case NoiseHitZone.DurPlus: SetDuration(engine, Logic.Config.TargetMinutes + 5); break;
            case NoiseHitZone.ResetEnergy: Logic.ResetEnergySession(); break;
            case NoiseHitZone.PreviewFinale:
                if (Logic.FinaleActive && Logic.FinaleIsPreview) { Logic.StopFinale(); NoiseSoundSynth.Stop(); }
                else { Logic.TriggerPreviewFinale(); NoiseSoundSynth.PlayFinaleNow(Logic, ref _lastFinaleSeq, engine.SelfCheckMode); }
                break;
            case NoiseHitZone.ToggleWallpaper: ToggleFullscreenWallpaper(engine); return;
            case NoiseHitZone.WallpaperThemeCycle: CycleWallpaperTheme(engine); break;
            case NoiseHitZone.CycleYear: Logic.Cultivation.SetCycle(NoiseRealmCycle.AcademicYear); break;
            case NoiseHitZone.CycleSemester: Logic.Cultivation.SetCycle(NoiseRealmCycle.Semester); break;
            case NoiseHitZone.ArchiveYear:
                if (Logic.Cultivation.HandleArchiveButtonClick(engine.NowMs, DateTime.Now) == 1) engine.ShowToast(Loc.Tr("已封存本学年并开启新学年，随时可在年谱恢复续修"), 2200);
                break;
            case NoiseHitZone.RestoreYear0: case NoiseHitZone.RestoreYear1: case NoiseHitZone.RestoreYear2:
                if (Logic.Cultivation.RestoreArchivedYear((int)zone - (int)NoiseHitZone.RestoreYear0, DateTime.Now)) engine.ShowToast(Loc.Tr("已恢复该学年继续修炼"), 2000);
                break;
            case NoiseHitZone.OpenClassProfile: EditClassProfile(engine); break;
        }
        engine._dirty = true;
    }
    private void EditClassProfile(InkEngine engine)
    {
        engine.EnterSystemDialogMode(60000);
        if (!NoiseClassProfileDialog.Ask(engine.OwnerHwndForDialog, Logic.Cultivation, out var r)) return;
        Logic.Cultivation.SetClassProfile(r.ClassName, r.ExamOn, r.ExamName, r.ExamDateIso, r.Reward);
        engine.ShowToast(Loc.Tr("已保存班级与大考冲刺设置"), 2200);
    }
    private void SetPreset(InkEngine e, NoisePreset p) { Logic.Config.ApplyPreset(p); SavePrefs(e); }
    private void AdjustYellow(InkEngine e, int d) { Logic.Config.SetYellowDb(Logic.Config.YellowDb + d); SavePrefs(e); }
    private void AdjustRed(InkEngine e, int d) { Logic.Config.SetRedDb(Logic.Config.RedDb + d); SavePrefs(e); }
    private void AdjustHold(InkEngine e, int d) { Logic.Config.SetHoldSeconds(Logic.Config.HoldSeconds + d); SavePrefs(e); }
    private void SetDuration(InkEngine e, int m) { Logic.Config.SetTargetMinutes(m); SavePrefs(e); }
    private void AdjustPeriods(InkEngine e, int d) { Logic.Config.SetSchedulePeriodCount(Logic.Config.SchedulePeriodCount + d); SavePrefs(e); }
    private void AdjustBreak(InkEngine e, int d) { Logic.Config.SetBreakMinutes(Logic.Config.BreakMinutes + d); SavePrefs(e); }
    private void SetScheduleMode(InkEngine e, NoiseScheduleMode m) { Logic.Config.ScheduleMode = m; Logic.ResetEnergySession(); SavePrefs(e); }
    private void AdjustStartMinute(InkEngine e, int d)
    {
        int m = Logic.Config.ScheduleStartMinuteOfDay + d; if (m < 0) m += 1440; else if (m >= 1440) m -= 1440;
        Logic.Config.SetScheduleStartMinute(m); SavePrefs(e);
    }
    private void SetTopMode(InkEngine engine, bool minimal)
    {
        if (minimal)
        {
            if (Logic.FinaleActive) { Logic.StopFinale(); NoiseSoundSynth.Stop(); }
            Logic.Config.SetMinimalMode(); _activeTab = NoisePopoverTab.Monitor;
            if (Logic.Config.WallpaperTheme == NoiseWallpaperTheme.XianxiaScroll) _wallpaper.ReleaseCache();
        }
        else { Logic.Config.SetXianxiaMode(); }
        SavePrefs(engine); engine.NotifyUiStateChanged(); engine._dirty = true;
    }
    private void SetEffect(InkEngine engine, NoiseEffectStyle style)
    { if (Logic.FinaleActive && Logic.FinaleIsPreview) { Logic.StopFinale(); NoiseSoundSynth.Stop(); } Logic.Config.SetXianxiaStyle(style); SavePrefs(engine); }
    private void ResetDefaults(InkEngine engine)
    { if (Logic.FinaleActive) { Logic.StopFinale(); NoiseSoundSynth.Stop(); } Logic.ResetAllToDefaults(); RefreshDevices(); StartCapture(engine); SavePrefs(engine); }
    private void CycleDevice(InkEngine engine)
    {
        if (_devices.Count == 0) RefreshDevices();
        if (_devices.Count == 0) { engine.ShowToast(Loc.Tr("未检测到麦克风设备"), 1800); return; }
        _deviceIndex = _deviceIndex < 0 || _deviceIndex >= _devices.Count ? 0 : (_deviceIndex + 1) % _devices.Count;
        Logic.Config.DeviceId = _devices[_deviceIndex].Id;
        StartCapture(engine);
        SavePrefs(engine);
    }
    private void OpenSystemMic(InkEngine engine)
    {
        string uri = EffectiveCaptureStatus == NoiseCaptureStatus.AccessDenied
            ? "ms-settings:privacy-microphone" : "ms-settings:sound";
        engine.EnterSystemDialogMode(8000);
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception) { /* 有意忽略：系统设置打不开不影响监测（ADR-005 D5） */ }
    }
    internal RectF BoundsScreenRect(InkEngine engine)
    {
        if (!_open || engine == null) return RectF.Empty;
        if (WallpaperVisibleNow(engine) || HasFullScreenEffect) return ScreenRectPhysical(engine);
        float pad = 28f * MathF.Max(engine.UiUnit, 0.01f);
        RectF r = BadgeRectNow(engine).Inflate(pad);
        if (_popoverOpen) r.Add(PopoverRectNow(engine).Inflate(pad));
        return r;
    }
    internal void RenderScreenEffects(ID2D1DeviceContext ctx, InkEngine engine, in RectF clipScreen)
    {
        if (!_open || engine == null) return;
        var screen = ScreenRectPhysical(engine);
        if (clipScreen.IsEmpty || !clipScreen.Intersects(screen)) return;
        float u = MathF.Max(engine.UiUnit, 0.01f);
        if (Logic.InAlert && Logic.Config.ScreenFlashOn)
            _effects.RenderRedEdgeGlow(ctx, this, u, screen);
        if (!Logic.FinaleActive) return;
        NoiseEffectStyle style = Logic.ActiveFinaleStyle;
        if (style == NoiseEffectStyle.ThreeFlowers)
            _effects.RenderThreeFlowersFinale(ctx, this, screen, u);
        else if (style == NoiseEffectStyle.FiveElements)
            _effects.RenderFiveElementsFinale(ctx, this, screen, u);
    }
    internal void RenderChrome(ID2D1DeviceContext ctx, InkEngine engine, in RectF clipScreen)
    {
        if (!_open || engine == null) return;
        _render.RenderChrome(ctx, engine, clipScreen);
    }
    internal void InjectSimulatedDbForTest(float db) => _simDb = db;
    internal void ClearSimulatedDbForTest() => _simDb = null;
    internal void SetMockLocalSecondsOfDayForTest(double? sec) => _mockLocalSecondsOfDay = sec;
    internal void SetMockCaptureStatusForTest(NoiseCaptureStatus? status, string devName = null)
    { _mockStatus = status; _mockDeviceName = devName; }
    internal void SetPopoverForTest(bool open, NoisePopoverTab tab)
    { _popoverOpen = open; _activeTab = tab; }
    internal void SetAnchorForTest(float x, float y) { _anchorX = x; _anchorY = y; }
    internal void SetMockWallClockForTest(DateTime? dt) => _mockWallClock = dt; internal void ResetWallpaperQuoteForTest() => _wallpaper.ResetQuote();
    private static RectF ScreenRectPhysical(InkEngine engine) => new()
    {
        MinX = engine._virtualX, MinY = engine._virtualY,
        MaxX = engine._virtualX + engine._virtualW, MaxY = engine._virtualY + engine._virtualH,
    };
    private static bool SameRect(in RectF a, in RectF b)
        => a.MinX == b.MinX && a.MinY == b.MinY && a.MaxX == b.MaxX && a.MaxY == b.MaxY;
}
