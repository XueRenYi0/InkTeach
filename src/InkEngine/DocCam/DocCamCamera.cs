// [职责] 内嵌视频展台的纯 Windows Media Foundation 采集器（NativeAOT 零反射 COM 封装，异步秒开与毫秒级强退释放）。

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace InkEngine;

internal sealed class DocCamDeviceInfo
{
    public string Name { get; set; } = "";
    public string SymbolicLink { get; set; } = "";
    /// <summary>
    /// 这个设备用哪个后端打开（2026-12-06）。
    /// MF = Media Foundation（现代、性能好）；DShow = DirectShow（兼容性好）。
    /// 枚举时会把两个后端能看到的设备合并，同名设备优先 MF，但**打开失败会自动换 DShow**。
    /// </summary>
    public DocCamBackend Backend { get; set; } = DocCamBackend.MediaFoundation;
}

/// <summary>摄像头采集后端。</summary>
internal enum DocCamBackend
{
    /// <summary>Media Foundation：Windows 现代采集栈，性能好、属性控制完整。</summary>
    MediaFoundation = 0,
    /// <summary>
    /// DirectShow：老式但兼容性极好。杂牌高拍仪、只实现 DShow 接口的驱动、
    /// OBS 虚拟摄像头这类设备，MF 常常枚举不到或激活失败，DShow 往往能开。
    /// （ccap / usbscan 两个开源项目都以 DShow 作兜底，原因就是这个。）
    /// </summary>
    DirectShow = 1,
}

internal sealed class DocCamResolution
{
    public int Width { get; set; }
    public int Height { get; set; }
    public int Fps { get; set; } = 30;
    public int StreamMediaTypeIndex { get; set; }
    public string Label => $"{Width}×{Height}";
}

internal sealed unsafe class DocCamCamera : IDisposable
{
    private const uint MF_VERSION = 0x00020070;
    private const uint MFSTARTUP_NOSOCKET = 0x1;
    private const uint MF_SOURCE_READER_FIRST_VIDEO_STREAM = 0xFFFFFFFC;
    private const int MF_E_NO_MORE_TYPES = unchecked((int)0xC00D36B9);

    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE =
        new("C60AC5FE-252A-478F-A0EF-BC8FA5F7CAD3");
    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID =
        new("8AC3587A-4AE7-42D8-99E0-0A6013EEF90F");
    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME =
        new("60D0E559-52F8-4FA2-BBCE-ACDB34A8EC01");
    private static readonly Guid MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK =
        new("58F0AAD8-22BF-4F8A-BB3D-D2C4978C6E2F");
    private static readonly Guid MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING =
        new("FB394F3D-CCF1-42EE-BBB3-F9B845D5681D");
    private static readonly Guid MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS =
        new("A634A91C-822B-41B9-A494-4DE4643612B0");

    private static readonly Guid IID_IMFMediaSource =
        new("279A808D-AEC7-40C8-9C6B-A6B492C78A66");
    private static readonly Guid MF_MT_MAJOR_TYPE =
        new("48EBA18E-F8C9-4687-BF11-0A74C9F96A8F");
    private static readonly Guid MF_MT_SUBTYPE =
        new("F7E34C9A-42E8-4714-B74B-CB29D72C35E5");
    private static readonly Guid MF_MT_FRAME_SIZE =
        new("1652C33D-D6B2-4012-B834-72030849A37D");
    private static readonly Guid MF_MT_FRAME_RATE =
        new("C459A2E8-3D2C-4E44-B132-FEE5156C7BB0");
    private static readonly Guid MF_MT_DEFAULT_STRIDE =
        new("644B4E48-1E02-4516-B0EB-C01CA9D49AC6");
    private static readonly Guid MFMediaType_Video =
        new("73646976-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFVideoFormat_RGB32 =
        new("00000016-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFVideoFormat_YUY2 =
        new("32595559-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFVideoFormat_NV12 =
        new("3231564E-0000-0010-8000-00AA00389B71");

    private static bool _mfStarted;
    private static readonly object _mfLock = new();

    private readonly object _frameLock = new();
    private readonly object _sourceLock = new();
    private CancellationTokenSource _cts;
    private Thread _worker;
    private volatile nint _activeMediaSource;
    private byte[] _latestBgra;
    /// <summary>双缓冲的后备页（相机写这一页，UI 读 <see cref="_latestBgra"/>）。</summary>
    private byte[] _backBgra;
    private int _frameWidth;
    private int _frameHeight;
    private long _frameSeq;
    private volatile bool _running;
    private volatile bool _opening;

    /// <summary>本机相机支持的全部属性（含不可用的，供排查）。</summary>
    public IReadOnlyList<CamProp> Properties { get; private set; } = Array.Empty<CamProp>();

    /// <summary>真正能调的属性——设置页只显示这些。</summary>
    public IReadOnlyList<CamProp> UsableProperties { get; private set; } = Array.Empty<CamProp>();

    /// <summary>设置某个相机属性（亮度/对比度/曝光…）。驱动拒绝时静默返回 false。</summary>
    public bool SetProperty(CamProp prop, int value)
    {
        nint src;
        lock (_sourceLock) src = _activeMediaSource;
        if (src == 0) return false;
        bool ok = CamControls.Set(src, prop, value);
        if (ok) MarkNewFrameHint();
        return ok;
    }

    /// <summary>读回某项的当前值/自动标志（锁定对焦前必须先读当前值）。</summary>
    public bool RefreshProperty(CamProp prop)
    {
        nint src;
        lock (_sourceLock) src = _activeMediaSource;
        if (src == 0 || prop == null) return false;
        return CamControls.Refresh(src, prop);
    }

    /// <summary>把某项交回自动（自动曝光/自动白平衡）。</summary>
    public bool SetPropertyAuto(CamProp prop)
    {
        nint src;
        lock (_sourceLock) src = _activeMediaSource;
        if (src == 0) return false;
        return CamControls.SetAuto(src, prop);
    }

    /// <summary>属性变了但画面内容没变时，催一次重绘让用户看到效果。</summary>
    private void MarkNewFrameHint() => Interlocked.Increment(ref _frameSeq);

    /// <summary>
    /// **帧率上限（0 = 不限）**：默认 30，避免相机以 60fps 空转。
    /// 采集线程按这个上限节流；超出上限的样本直接丢弃，连拷贝都不做。
    /// </summary>
    private int _maxFps = 30;

    /// <summary>
    /// **批注降帧标志**（第 1 项优化，2026-12-05）。
    ///
    /// 为什么需要在采集端降帧而不是只在渲染端丢帧：
    /// 渲染端丢帧只省了绘制，**采集线程仍在满速解码 + 全幅拷贝 + 滤镜**，
    /// CPU 照样被吃掉一半。老师在写字时卡顿，根因就在这条后台线程。
    /// 置位后采集线程降到 <see cref="AnnotatingFps"/>，把核让给笔迹。
    /// </summary>
    private volatile bool _annotating;

    /// <summary>批注期间的采集帧率：够看清"笔在原稿上移动"，又不和书写抢 CPU。</summary>
    private const int AnnotatingFps = 12;

    /// <summary>节流用的下一个允许时刻（Stopwatch 时基，只在采集线程读写）。</summary>
    private long _nextFrameTick;

    /// <summary>设置采集端帧率上限（0 = 不限）。外部一般不用改，默认 30 已经够。</summary>
    public void SetMaxFps(int fps) => _maxFps = fps <= 0 ? 0 : Math.Clamp(fps, 1, 120);

    /// <summary>
    /// 告知采集线程"现在在批注"，从而降到 <see cref="AnnotatingFps"/>。
    /// 由 <see cref="DocCamSession"/> 在笔迹落下/收起时切换，不需要重启相机。
    /// </summary>
    public bool Annotating
    {
        get => _annotating;
        set
        {
            if (_annotating == value) return;
            _annotating = value;
            // 重新放行：从批注切回实时时不要把下一个样本继续拖到 1/12 秒之后。
            Interlocked.Exchange(ref _nextFrameTick, 0);
        }
    }

    public bool IsRunning => _running;
    public bool IsOpening => _opening;
    public bool HasNewFrame(long lastSeq) => _running && Interlocked.Read(ref _frameSeq) > lastSeq;
    public string LastError { get; private set; } = "";
    public int CurrentWidth => _frameWidth;
    public int CurrentHeight => _frameHeight;
    public IReadOnlyList<DocCamResolution> Resolutions { get; private set; } = Array.Empty<DocCamResolution>();

    public static bool EnsureInitialized()
    {
        lock (_mfLock)
        {
            if (_mfStarted) return true;
            int hr = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
            if (hr < 0) Console.WriteLine($"[DocCam] MFStartup 失败: 0x{hr:X8}");
            _mfStarted = hr >= 0;
            return _mfStarted;
        }
    }

    /// <summary>枚举当前系统可用的 UVC 摄像头 / 视频展台设备。</summary>
    public static List<DocCamDeviceInfo> EnumerateDevices()
    {
        var list = new List<DocCamDeviceInfo>();
        int hrCo = CoInitializeEx(0, 0x0); // ThreadPool 线程在 NativeAOT 下默认未初始化 COM
        bool uninit = hrCo == 0 || hrCo == 1;
        nint attrs = 0;
        nint* devices = null;
        uint count = 0;
        try
        {
            if (!EnsureInitialized()) return list;
            int hrAttr = MFCreateAttributes(out attrs, 1);
            if (hrAttr < 0 || attrs == 0) { Console.WriteLine($"[DocCam] MFCreateAttributes 失败: 0x{hrAttr:X8}"); return list; }
            Guid key = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE;
            Guid val = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID;
            int hrSet = AttrSetGuid(attrs, &key, &val);
            if (hrSet < 0) { Console.WriteLine($"[DocCam] AttrSetGuid 失败: 0x{hrSet:X8}"); return list; }
            int hrEnum = MFEnumDeviceSources(attrs, out devices, out count);
            if (hrEnum < 0 || devices == null)
            {
                Console.WriteLine($"[DocCam] MFEnumDeviceSources 失败: 0x{hrEnum:X8}, count={count}");
                return list;
            }

            for (uint i = 0; i < count; i++)
            {
                nint act = devices[i];
                if (act == 0) continue;
                try
                {
                    string name = AttrGetAllocatedString(act, MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME);
                    string link = AttrGetAllocatedString(act, MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK);
                    if (string.IsNullOrWhiteSpace(name)) name = $"视频设备 {i + 1}";
                    list.Add(new DocCamDeviceInfo { Name = name, SymbolicLink = link ?? "" });
                }
                finally { ComRelease(act); }
            }
            list.Sort(static (a, b) => DevicePriority(a.Name).CompareTo(DevicePriority(b.Name)));
            Console.WriteLine($"[DocCam] 枚举到 {list.Count} 个摄像头: {string.Join(", ", list.Select(d => d.Name))}");
        }
        finally
        {
            if (devices != null) CoTaskMemFree((nint)devices);
            ComRelease(attrs);
            if (uninit) CoUninitialize();
        }
        return list;
    }

    private static int DevicePriority(string name)
    {
        if (string.IsNullOrEmpty(name)) return 5;
        if (name.Contains("展台", StringComparison.OrdinalIgnoreCase)
            || name.Contains("高拍", StringComparison.OrdinalIgnoreCase)
            || name.Contains("DocCam", StringComparison.OrdinalIgnoreCase)) return 0;
        if (name.Contains("IR ", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("IR", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Infrared", StringComparison.OrdinalIgnoreCase)) return 9;
        if (name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
            || name.Contains("连麦", StringComparison.OrdinalIgnoreCase)
            || name.Contains("OBS", StringComparison.OrdinalIgnoreCase)) return 7;
        return 2;
    }

    /// <summary>完全异步打开摄像头（不阻塞 UI 线程）；连接成功后回调 onOpened 与逐帧回调 onFrame。</summary>
    public void OpenAsync(
        string symbolicLink, int preferredWidth, int preferredHeight,
        Action onOpened, Action<string> onError, Action onFrame)
    {
        Close();
        LastError = "";
        _opening = true;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _worker = new Thread(() => RunWorker(symbolicLink, preferredWidth, preferredHeight, ct, onOpened, onError, onFrame))
        {
            IsBackground = true,
            Name = "InkTeach-DocCam-MF",
        };
        _worker.Start();
    }

    /// <summary>同步验证用：打开设备并抓取第一帧，然后立刻关闭释放（供自检与实机回归用）。</summary>
    public bool OpenAndGrabFirstFrameForTest(string symbolicLink, out int w, out int h, out long elapsedMs, out string err)
    {
        w = 0; h = 0; err = "";
        var sw = Stopwatch.StartNew();
        using var ev = new ManualResetEventSlim(false);
        string openErr = null;
        bool gotFrame = false;

        OpenAsync(symbolicLink, 1920, 1080,
            onOpened: null,
            onError: e => { openErr = e; ev.Set(); },
            onFrame: () => { gotFrame = true; ev.Set(); });

        ev.Wait(TimeSpan.FromSeconds(5));
        elapsedMs = sw.ElapsedMilliseconds;
        if (gotFrame)
        {
            lock (_frameLock) { w = _frameWidth; h = _frameHeight; }
        }
        else
        {
            err = openErr ?? LastError;
            if (string.IsNullOrEmpty(err)) err = "等待首帧超时";
        }
        Close();
        return gotFrame && w > 0 && h > 0;
    }

    /// <summary>
    /// 取最新一帧。
    ///
    /// **2026-12-06 性能改造**：原来这里每次 `Buffer.BlockCopy` 14MB 到调用方的 dst
    /// （2560×1440 下 0.6ms/帧 + 一整趟内存带宽）。但调用方只是拿去显示，
    /// 并不需要"拥有"这份数据——所以改成**引用交换**：
    ///   · 返回内部缓冲区的引用，调用方只读；
    ///   · 相机线程下一帧会写进**另一块**缓冲（双缓冲），不会撕裂正在显示的那帧。
    ///
    /// 这样每帧省掉一趟 14MB 的读+写，30fps 下约 0.84 GB/s 的内存带宽。
    /// 老电脑（4G 内存、双通道）对这个很敏感。
    /// </summary>
    public bool TryCopyLatestFrame(ref long lastSeq, ref byte[] dst, out int width, out int height)
    {
        lock (_frameLock)
        {
            width = _frameWidth;
            height = _frameHeight;
            if (_latestBgra == null || _frameSeq == 0 || _frameSeq == lastSeq)
                return false;

            // 直接给引用（只读约定）；不再逐字节拷贝。
            dst = _latestBgra;
            lastSeq = _frameSeq;
            return true;
        }
    }

    public void Close()
    {
        _opening = false;
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts != null)
        {
            try { cts.Cancel(); } catch { /* 有意忽略：取消安全 */ }
        }

        // 主动 Shutdown 正在阻塞 ReadSample 的媒体源，避免线程卡死或设备句柄残留占用
        lock (_sourceLock)
        {
            nint src = _activeMediaSource;
            _activeMediaSource = 0;
            if (src != 0)
            {
                try { MediaSourceShutdown(src); } catch { /* 有意忽略：清理关闭 */ }
            }
        }

        var t = Interlocked.Exchange(ref _worker, null);
        if (t != null && t.IsAlive && t != Thread.CurrentThread)
            t.Join(1500);
        cts?.Dispose();
        _running = false;
    }

    public void Dispose() => Close();

    /// <summary>
    /// 把两块全幅帧缓冲还掉（2026-12-06 内存）。在 <see cref="Close"/> 之后调：
    /// 采集线程已经停了，这两页没人读，留着就是 2×14MB（2560×1440）白占。
    /// 下次打开第一帧会重新按尺寸分配，不增加任何启动成本。
    /// </summary>
    public void ReleaseBuffers()
    {
        lock (_frameLock)
        {
            _latestBgra = null;
            _backBgra = null;
            _frameWidth = 0;
            _frameHeight = 0;
            _frameSeq = 0;
        }
    }

    private void RunWorker(
        string symbolicLink, int prefW, int prefH, CancellationToken ct,
        Action onOpened, Action<string> onError, Action onFrame)
    {
        int hrCo = CoInitializeEx(0, 0x0); // COINIT_MULTITHREADED
        bool uninit = hrCo == 0 || hrCo == 1;
        nint mediaSource = 0, reader = 0;
        try
        {
            if (!EnsureInitialized())
            {
                _opening = false;
                LastError = "Media Foundation 初始化失败";
                if (!ct.IsCancellationRequested) onError?.Invoke(LastError);
                return;
            }
            mediaSource = ActivateDeviceByEnum(symbolicLink, out string actErr);
            if (mediaSource == 0)
            {
                _opening = false;
                LastError = actErr;
                if (!ct.IsCancellationRequested) onError?.Invoke(actErr);
                return;
            }
            lock (_sourceLock)
            {
                if (!ct.IsCancellationRequested) _activeMediaSource = mediaSource;
            }
            if (ct.IsCancellationRequested) return;

            // 探测本机相机支持哪些属性（亮度/对比度/曝光…）。
            // 相机不支持时返回空列表，设置页就不显示这一块——不能假设"展台都能调"，
            // 实测有的相机 Focus 直接返回 0x80070490（设备不支持）。
            Properties = CamControls.Probe(mediaSource);
            UsableProperties = Properties.Where(p => p.Usable).ToList();
            if (UsableProperties.Count > 0)
                Console.WriteLine($"[DocCam] 相机属性可用 {UsableProperties.Count} 项: {string.Join(", ", UsableProperties.Select(p => p.Name))}");
            else
                Console.WriteLine("[DocCam] 本机相机不支持任何可调属性（亮度/对焦等全部不可用）");

            if (!TryCreateReader(mediaSource, prefW, prefH, out reader, out int curW, out int curH, out int stride, out int pixFmt, out string rErr))
            {
                _opening = false;
                LastError = rErr;
                if (!ct.IsCancellationRequested) onError?.Invoke(rErr);
                return;
            }

            _frameWidth = curW;
            _frameHeight = curH;
            _running = true;
            _opening = false;
            Console.WriteLine($"[DocCam] 摄像头已打开: {curW}x{curH}, stride={stride}, fmt={pixFmt}, 可选分辨率={Resolutions.Count}");
            if (!ct.IsCancellationRequested) onOpened?.Invoke();

            ReadFramesLoop(reader, curW, curH, stride, pixFmt, ct, onFrame, onError);
        }
        catch (Exception ex)
        {
            _opening = false;
            LastError = ex.Message;
            Console.WriteLine($"[DocCam] 采集线程异常: {ex.Message}");
            if (!ct.IsCancellationRequested) onError?.Invoke(ex.Message);
        }
        finally
        {
            _running = false;
            _opening = false;
            ComRelease(reader);
            lock (_sourceLock)
            {
                nint active = _activeMediaSource;
                _activeMediaSource = 0;
                if (active != 0) MediaSourceShutdown(active);
                ComRelease(mediaSource);
            }
            if (uninit) CoUninitialize();
        }
    }

    private static nint ActivateDeviceByEnum(string symbolicLink, out string err)
    {
        err = "";
        nint attrs = 0;
        nint* devices = null;
        uint count = 0;
        try
        {
            if (MFCreateAttributes(out attrs, 1) < 0 || attrs == 0) { err = "无法创建设备查询属性"; return 0; }
            Guid key = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE;
            Guid val = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID;
            AttrSetGuid(attrs, &key, &val);
            int hrEnum = MFEnumDeviceSources(attrs, out devices, out count);
            if (hrEnum < 0 || devices == null || count == 0)
            {
                err = $"未检测到可用摄像头 (0x{hrEnum:X8})";
                return 0;
            }

            nint chosenAct = 0;
            for (uint i = 0; i < count; i++)
            {
                if (devices[i] == 0) continue;
                string link = AttrGetAllocatedString(devices[i], MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK);
                if (chosenAct == 0 || (!string.IsNullOrEmpty(symbolicLink) && string.Equals(link, symbolicLink, StringComparison.OrdinalIgnoreCase)))
                {
                    chosenAct = devices[i];
                    if (!string.IsNullOrEmpty(symbolicLink) && string.Equals(link, symbolicLink, StringComparison.OrdinalIgnoreCase))
                        break;
                }
            }

            if (chosenAct == 0) { err = "找不到匹配的摄像头设备"; return 0; }

            Guid iid = IID_IMFMediaSource;
            int hrAct = ActivateObject(chosenAct, &iid, out nint mediaSource);
            if (hrAct < 0 || mediaSource == 0)
            {
                // **兜底一：改用 MFCreateDeviceSource 按符号链接建源**（2026-12-06）
                //
                // `ActivateObject` 会对设备做一次额外的合规检查，部分驱动（杂牌高拍仪、
                // 虚拟摄像头）在这一步被拒，但同一台设备用 `MFCreateDeviceSource` 能开。
                // 这是两个不同的入口，走的不是同一条代码路径，所以值得试。
                string link = AttrGetAllocatedString(chosenAct, MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK);
                if (!string.IsNullOrEmpty(link))
                {
                    mediaSource = TryCreateDeviceSource(link);
                    if (mediaSource != 0)
                    {
                        Console.WriteLine($"[DocCam] ActivateObject 失败(0x{hrAct:X8})，MFCreateDeviceSource 兜底成功");
                        return mediaSource;
                    }
                }

                err = $"摄像头打开失败 (0x{hrAct:X8}，可能正被其他应用占用或权限受限)";
                return 0;
            }
            return mediaSource;
        }
        finally
        {
            if (devices != null)
            {
                for (uint i = 0; i < count; i++)
                    if (devices[i] != 0) ComRelease(devices[i]);
                CoTaskMemFree((nint)devices);
            }
            ComRelease(attrs);
        }
    }

    /// <summary>
    /// 兜底路径：用 `MFCreateDeviceSource` + symbolic link 属性直接建源。
    /// 和 `ActivateObject` 是两个入口，前者更宽容（不做那层合规检查）。
    /// </summary>
    private static nint TryCreateDeviceSource(string symbolicLink)
    {
        nint attrs = 0;
        try
        {
            if (MFCreateAttributes(out attrs, 1) < 0 || attrs == 0) return 0;

            // 属性键用 SYMBOLIC_LINK，值用 SetString
            nint buf = Marshal.StringToCoTaskMemUni(symbolicLink);
            try
            {
                Guid key = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK;
                int hrSet = AttrSetString(attrs, &key, buf);
                if (hrSet < 0) return 0;

                int hr = MFCreateDeviceSource(attrs, out nint src);
                return hr >= 0 ? src : 0;
            }
            finally { CoTaskMemFree(buf); }
        }
        catch { return 0; }
        finally { ComRelease(attrs); }
    }

    private bool TryCreateReader(
        nint mediaSource, int prefW, int prefH,
        out nint reader, out int curW, out int curH, out int stride, out int pixFmt, out string err)
    {
        reader = 0; curW = 1280; curH = 720; stride = 0; pixFmt = 0; err = "";
        nint readerAttrs = 0;
        try
        {
            if (MFCreateAttributes(out readerAttrs, 2) >= 0 && readerAttrs != 0)
            {
                Guid vpKey = MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING;
                Guid hwKey = MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS;
                AttrSetUint32(readerAttrs, &vpKey, 1);
                AttrSetUint32(readerAttrs, &hwKey, 1);
            }
            int hr = MFCreateSourceReaderFromMediaSource(mediaSource, readerAttrs, out reader);
            if (hr < 0 || reader == 0)
                hr = MFCreateSourceReaderFromMediaSource(mediaSource, 0, out reader);
            if (hr < 0 || reader == 0) { err = $"无法创建视频读取器 (0x{hr:X8})"; return false; }
        }
        finally { ComRelease(readerAttrs); }

        var resList = EnumerateResolutions(reader);
        Resolutions = resList;
        var chosen = PickBestResolution(resList, prefW, prefH);

        if (!TryNegotiateVideoFormat(reader, chosen, out pixFmt, out err))
            return false;

        if (ReaderGetCurrentMediaType(reader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, out nint curMt) >= 0 && curMt != 0)
        {
            try
            {
                Guid sizeK = MF_MT_FRAME_SIZE;
                if (AttrGetUint64(curMt, &sizeK, out ulong packed) >= 0)
                {
                    curW = (int)(packed >> 32);
                    curH = (int)(packed & 0xFFFFFFFF);
                }
                Guid strideK = MF_MT_DEFAULT_STRIDE;
                if (AttrGetUint32(curMt, &strideK, out uint rawStride) >= 0)
                    stride = unchecked((int)rawStride);
            }
            finally { ComRelease(curMt); }
        }
        if (curW <= 0 || curH <= 0) { curW = chosen?.Width ?? 1280; curH = chosen?.Height ?? 720; }
        if (stride == 0) stride = pixFmt == 1 ? curW * 2 : (pixFmt == 2 ? curW : curW * 4);
        return true;
    }

    private static bool TryNegotiateVideoFormat(nint reader, DocCamResolution chosen, out int pixFmt, out string err)
    {
        pixFmt = 0; err = "";
        // 1) 先直接请求 RGB32（避免先锁 MJPG 原生格式导致部分高拍仪拒绝对接解码器）
        if (chosen != null && TrySetSubtype(reader, MFVideoFormat_RGB32, chosen.Width, chosen.Height) >= 0) return true;
        // 2) 切到目标原生流媒体类型后再请求 RGB32
        if (chosen != null && ReaderGetNativeMediaType(reader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, (uint)chosen.StreamMediaTypeIndex, out nint nativeMt) >= 0 && nativeMt != 0)
        {
            ReaderSetCurrentMediaType(reader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, nativeMt);
            ComRelease(nativeMt);
            if (TrySetSubtype(reader, MFVideoFormat_RGB32, chosen.Width, chosen.Height) >= 0) return true;
        }
        // 3) 目标尺寸的 YUY2 / NV12 软解码（兼容不支持 MF RGB32 转换的 UVC 展台）。
        //    必须排在"不限尺寸"前面：不限尺寸 RGB32 可能让设备退回别的档，
        //    表现就是用户选了分辨率却没切过去（或画面按别的档打开）。
        if (chosen != null && TrySetSubtype(reader, MFVideoFormat_YUY2, chosen.Width, chosen.Height) >= 0)
        { pixFmt = 1; return true; }
        if (chosen != null && TrySetSubtype(reader, MFVideoFormat_NV12, chosen.Width, chosen.Height) >= 0)
        { pixFmt = 2; return true; }
        // 4) 不限尺寸回退（兼容不支持精确尺寸协商的展台）
        int hrRgb = TrySetSubtype(reader, MFVideoFormat_RGB32, 0, 0);
        if (hrRgb >= 0) return true;
        if (TrySetSubtype(reader, MFVideoFormat_YUY2, 0, 0) >= 0)
        { pixFmt = 1; return true; }
        if (TrySetSubtype(reader, MFVideoFormat_NV12, 0, 0) >= 0)
        { pixFmt = 2; return true; }

        err = $"摄像头视频格式协商失败 (0x{hrRgb:X8})";
        return false;
    }

    private static int TrySetSubtype(nint reader, Guid subType, int w, int h)
    {
        if (MFCreateMediaType(out nint mt) < 0 || mt == 0) return -1;
        try
        {
            Guid majorK = MF_MT_MAJOR_TYPE, majorV = MFMediaType_Video, subK = MF_MT_SUBTYPE;
            AttrSetGuid(mt, &majorK, &majorV);
            AttrSetGuid(mt, &subK, &subType);
            if (w > 0 && h > 0)
            {
                Guid sizeK = MF_MT_FRAME_SIZE;
                AttrSetUint64(mt, &sizeK, ((ulong)(uint)w << 32) | (uint)h);
            }
            return ReaderSetCurrentMediaType(reader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, mt);
        }
        finally { ComRelease(mt); }
    }

    /// <summary>
    /// 这一帧该不该收：按当前上限（批注时 12fps，平时 <see cref="_maxFps"/>）限流。
    /// 只在采集线程调用，`_nextFrameTick` 无需同步。
    ///
    /// 用"目标时刻累加"而不是"每帧 Sleep(1000/fps)"：
    /// 后者会把每次读取的耗时也叠加上去，实际帧率会一路掉到一半以下。
    /// </summary>
    private bool ShouldEmitFrame()
    {
        int fps = _annotating ? AnnotatingFps : _maxFps;
        if (fps <= 0) return true;

        long period = System.Diagnostics.Stopwatch.Frequency / fps;
        if (period <= 0) return true;

        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        long due = Interlocked.Read(ref _nextFrameTick);

        if (due != 0 && now < due) return false;

        // 正常节奏就往前推一个周期；落后太多（窗口被挂起/卡过）就对齐到现在，
        // 否则会攒下一串"欠账"，恢复时突然连发好几帧。
        long next = due + period;
        if (next < now) next = now + period;
        Interlocked.Exchange(ref _nextFrameTick, next);
        return true;
    }

    private void ReadFramesLoop(nint reader, int curW, int curH, int stride, int pixFmt, CancellationToken ct, Action onFrame, Action<string> onError)
    {
        int rowBytes = curW * 4;
        int expectedBytes = rowBytes * curH;
        var scratch = new byte[expectedBytes];
        int consecutiveErr = 0;
        bool gotAnyFrame = false;

        while (!ct.IsCancellationRequested)
        {
            int hrRead = ReaderReadSample(reader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, 0, out _, out uint flags, out _, out nint sample);
            if (hrRead < 0)
            {
                if (ct.IsCancellationRequested) break;
                consecutiveErr++;
                if (!gotAnyFrame && consecutiveErr >= 30)
                {
                    LastError = $"摄像头读取画面失败 (0x{hrRead:X8}，可能被占用或系统相机权限关闭)";
                    Console.WriteLine($"[DocCam] {LastError}");
                    onError?.Invoke(LastError);
                    break;
                }
                Thread.Sleep(25);
                continue;
            }
            consecutiveErr = 0;
            if (sample == 0) { if ((flags & 0x2) != 0) break; continue; }

            // **采集端帧率节流**（第 1 项优化）：超上限的样本直接丢弃，连拷贝、滤镜都不做。
            // 这是"写字卡顿"的真正解药——渲染端丢帧救不了这条后台线程。
            if (!ShouldEmitFrame())
            {
                ComRelease(sample);
                continue;
            }

            try
            {
                if (SampleConvertToContiguousBuffer(sample, out nint buffer) >= 0 && buffer != 0)
                {
                    try
                    {
                        CopyBufferToFrame(buffer, scratch, curW, curH, stride, pixFmt, rowBytes, expectedBytes, onFrame);
                        gotAnyFrame = true;
                    }
                    finally { ComRelease(buffer); }
                }
            }
            finally { ComRelease(sample); }
        }
    }

    private void CopyBufferToFrame(
        nint buffer, byte[] scratch, int curW, int curH, int stride, int pixFmt, int rowBytes, int expectedBytes, Action onFrame)
    {
        if (BufferLock(buffer, out byte* ptr, out _, out uint curLen) < 0 || ptr == null) return;
        try
        {
            if (pixFmt == 1)
            {
                if (!DecodeYuy2(ptr, (int)curLen, scratch, curW, curH, Math.Max(curW * 2, Math.Abs(stride)))) return;
            }
            else if (pixFmt == 2)
            {
                if (!DecodeNv12(ptr, (int)curLen, scratch, curW, curH, Math.Max(curW, Math.Abs(stride)))) return;
            }
            else
            {
                int absStride = Math.Max(rowBytes, Math.Abs(stride));
                bool bottomUp = stride < 0;
                if ((long)absStride * curH > curLen) return;
                fixed (byte* dstPtr = scratch)
                {
                    for (int y = 0; y < curH; y++)
                    {
                        int srcRow = bottomUp ? (curH - 1 - y) : y;
                        Buffer.MemoryCopy(ptr + (long)srcRow * absStride, dstPtr + (long)y * rowBytes, rowBytes, rowBytes);
                    }
                }
                for (int i = 3; i < expectedBytes; i += 4) scratch[i] = 255;
            }

            lock (_frameLock)
            {
                // **双缓冲**（配合 TryCopyLatestFrame 的引用返回）：
                // 相机写新的一页，UI 线程读上一页。两边不碰同一块内存，不会撕裂。
                // 两页满编时直接轮换，不重新分配（4G 内存机器上要避免每帧 GC）。
                if (_backBgra == null || _backBgra.Length != expectedBytes)
                    _backBgra = new byte[expectedBytes];
                Buffer.BlockCopy(scratch, 0, _backBgra, 0, expectedBytes);

                // 轮换：新页成为显示页，旧显示页成为下次的后备页
                var prev = _latestBgra;
                _latestBgra = _backBgra;
                _backBgra = prev;

                _frameWidth = curW;
                _frameHeight = curH;
                _frameSeq++;
            }
            onFrame?.Invoke();
        }
        finally { BufferUnlock(buffer); }
    }

    private static List<DocCamResolution> EnumerateResolutions(nint reader)
    {
        var bestBySize = new Dictionary<(int W, int H), DocCamResolution>();
        for (uint idx = 0; idx < 256; idx++)
        {
            int hr = ReaderGetNativeMediaType(reader, MF_SOURCE_READER_FIRST_VIDEO_STREAM, idx, out nint mt);
            if (hr == MF_E_NO_MORE_TYPES || hr < 0 || mt == 0) break;
            try
            {
                Guid sizeK = MF_MT_FRAME_SIZE;
                if (AttrGetUint64(mt, &sizeK, out ulong packed) >= 0)
                {
                    int w = (int)(packed >> 32), h = (int)(packed & 0xFFFFFFFF);
                    if (w < 320 || h < 240 || w > 4096 || h > 3072) continue;
                    int fps = 30;
                    Guid fpsK = MF_MT_FRAME_RATE;
                    if (AttrGetUint64(mt, &fpsK, out ulong fp) >= 0 && (uint)fp > 0)
                        fps = (int)Math.Round((double)(uint)(fp >> 32) / (uint)fp);

                    var key = (w, h);
                    if (!bestBySize.TryGetValue(key, out var existing) || fps > existing.Fps)
                        bestBySize[key] = new DocCamResolution { Width = w, Height = h, Fps = fps, StreamMediaTypeIndex = (int)idx };
                }
            }
            finally { ComRelease(mt); }
        }
        return bestBySize.Values.OrderByDescending(r => (long)r.Width * r.Height).ThenByDescending(r => r.Fps).Take(8).ToList();
    }

    private static DocCamResolution PickBestResolution(List<DocCamResolution> list, int prefW, int prefH)
    {
        if (list == null || list.Count == 0) return null;
        // 0×0 = 没指定偏好：直接取最大分辨率（清晰度优先；学校展台多为 2K/4K，
        // 原先把默认钉在 ≤1920×1080 会把 2K/4K 画面压成 1080p，观感明显糊）。
        if (prefW <= 0 || prefH <= 0) return list[0];
        return list.FirstOrDefault(r => r.Width == prefW && r.Height == prefH)
            ?? list.FirstOrDefault(r => r.Width <= prefW && r.Height <= prefH)
            ?? list[0];
    }

    /// <summary>
    /// **YUY2 解码（并行版，2026-12-06）**。
    ///
    /// 实测这是整条链路最贵的一环：2560×1440 单线程 **10.87ms/帧**（92fps 上限），
    /// 比滤镜贵 5 倍、比整幅拷贝贵 16 倍。原因是每个像素两对 YUV→RGB
    /// 都要算三遍整数乘加（298/516/100/208/409），370 万像素全串行。
    ///
    /// 改法：**按行切块并行**。每行独立（YUY2 的色度对在行内成对，不跨行），
    /// 所以按行分给各核是安全的，也不会有"切到半个像素"的问题。
    /// 上限仍用 8 线程（给书写/渲染留核）。
    /// </summary>
    private static bool DecodeYuy2(byte* src, int srcLen, byte[] dst, int w, int h, int stride)
    {
        if (srcLen < stride * h) return false;

        int threads = Math.Min(8, Math.Max(1, Environment.ProcessorCount));
        // 小图不值得分派（< 720p 时串行更快）
        if (threads <= 1 || w * h < 640 * 360)
        {
            DecodeYuy2Rows(src, dst, w, h, stride, 0, h);
        }
        else
        {
            int rowsPer = (h + threads - 1) / threads;
            System.Threading.Tasks.Parallel.For(0, threads, t =>
            {
                int y0 = t * rowsPer;
                int y1 = Math.Min(h, y0 + rowsPer);
                DecodeYuy2Rows(src, dst, w, h, stride, y0, y1);
            });
        }
        return true;
    }

    private static void DecodeYuy2Rows(byte* src, byte[] dst, int w, int h, int stride, int yFrom, int yTo)
    {
        for (int y = yFrom; y < yTo; y++)
        {
            byte* row = src + (long)y * stride;
            int dOff = y * w * 4;
            for (int x = 0; x < w - 1; x += 2)
            {
                int y0 = row[x * 2], u = row[x * 2 + 1] - 128, y1 = row[x * 2 + 2], v = row[x * 2 + 3] - 128;
                WriteYuvPixel(dst, dOff, y0, u, v);
                WriteYuvPixel(dst, dOff + 4, y1, u, v);
                dOff += 8;
            }
        }
    }

    /// <summary>
    /// 基准入口：让 `--doccamperf` 能测到**相机实际用的那条解码路**。
    /// 复制一份基准实现的话，两边迟早会漂移，测出来的数就不作数了。
    /// </summary>
    internal static unsafe bool DecodeYuy2ForBench(byte* src, int srcLen, byte[] dst, int w, int h, int stride)
        => DecodeYuy2(src, srcLen, dst, w, h, stride);

    internal static unsafe bool DecodeNv12ForBench(byte* src, int srcLen, byte[] dst, int w, int h, int stride)
        => DecodeNv12(src, srcLen, dst, w, h, stride);

    /// <summary>NV12 解码（并行版，与 YUY2 同款改法：按行切块）。</summary>
    private static bool DecodeNv12(byte* src, int srcLen, byte[] dst, int w, int h, int stride)
    {
        int uvBase = stride * h;
        if (srcLen < uvBase + stride * (h / 2)) return false;

        int threads = Math.Min(8, Math.Max(1, Environment.ProcessorCount));
        if (threads <= 1 || w * h < 640 * 360)
        {
            DecodeNv12Rows(src, dst, w, h, stride, uvBase, 0, h);
        }
        else
        {
            int rowsPer = (h + threads - 1) / threads;
            System.Threading.Tasks.Parallel.For(0, threads, t =>
            {
                int y0 = t * rowsPer;
                int y1 = Math.Min(h, y0 + rowsPer);
                DecodeNv12Rows(src, dst, w, h, stride, uvBase, y0, y1);
            });
        }
        return true;
    }

    private static void DecodeNv12Rows(byte* src, byte[] dst, int w, int h, int stride, int uvBase, int yFrom, int yTo)
    {
        for (int y = yFrom; y < yTo; y++)
        {
            byte* yRow = src + (long)y * stride;
            byte* uvRow = src + uvBase + (long)(y >> 1) * stride;
            int dOff = y * w * 4;
            for (int x = 0; x < w - 1; x += 2)
            {
                int u = uvRow[x] - 128, v = uvRow[x + 1] - 128;
                WriteYuvPixel(dst, dOff, yRow[x], u, v);
                WriteYuvPixel(dst, dOff + 4, yRow[x + 1], u, v);
                dOff += 8;
            }
        }
    }

    private static void WriteYuvPixel(byte[] dst, int o, int yVal, int u, int v)
    {
        int c = Math.Max(0, yVal - 16) * 298;
        dst[o] = (byte)Math.Clamp((c + 516 * u + 128) >> 8, 0, 255);
        dst[o + 1] = (byte)Math.Clamp((c - 100 * u - 208 * v + 128) >> 8, 0, 255);
        dst[o + 2] = (byte)Math.Clamp((c + 409 * v + 128) >> 8, 0, 255);
        dst[o + 3] = 255;
    }

    // ---- COM Vtable Helpers ----

    private static void ComRelease(nint unk) { if (unk != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)(*(nint**)unk)[2])(unk); }
    private static int ActivateObject(nint act, Guid* iid, out nint ppv) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)(*(nint**)act)[33])(act, iid, &t); ppv = t; return hr; }
    private static int AttrGetUint32(nint a, Guid* k, out uint v) { uint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, uint*, int>)(*(nint**)a)[7])(a, k, &t); v = t; return hr; }
    private static int AttrGetUint64(nint a, Guid* k, out ulong v) { ulong t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, ulong*, int>)(*(nint**)a)[8])(a, k, &t); v = t; return hr; }
    private static int AttrSetUint32(nint a, Guid* k, uint v) => ((delegate* unmanaged[Stdcall]<nint, Guid*, uint, int>)(*(nint**)a)[21])(a, k, v);
    private static int AttrSetUint64(nint a, Guid* k, ulong v) => ((delegate* unmanaged[Stdcall]<nint, Guid*, ulong, int>)(*(nint**)a)[22])(a, k, v);
    private static int AttrSetGuid(nint a, Guid* k, Guid* v) => ((delegate* unmanaged[Stdcall]<nint, Guid*, Guid*, int>)(*(nint**)a)[24])(a, k, v);
    /// <summary>IMFAttributes::SetString 在 vtable 第 25 位（0-based，含 QI/AddRef/Release 三个）。</summary>
    private static int AttrSetString(nint a, Guid* k, nint value) => ((delegate* unmanaged[Stdcall]<nint, Guid*, char*, int>)(*(nint**)a)[25])(a, k, (char*)value);
    private static void MediaSourceShutdown(nint src) => ((delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)src)[12])(src);
    private static int ReaderGetNativeMediaType(nint r, uint s, uint i, out nint mt) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, uint, uint, nint*, int>)(*(nint**)r)[5])(r, s, i, &t); mt = t; return hr; }
    private static int ReaderGetCurrentMediaType(nint r, uint s, out nint mt) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)(*(nint**)r)[6])(r, s, &t); mt = t; return hr; }
    private static int ReaderSetCurrentMediaType(nint r, uint s, nint mt) => ((delegate* unmanaged[Stdcall]<nint, uint, uint*, nint, int>)(*(nint**)r)[7])(r, s, null, mt);
    private static int ReaderReadSample(nint r, uint s, uint f, out uint a, out uint sf, out long ts, out nint smp) { uint la = 0, lsf = 0; long lts = 0; nint ls = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, uint, uint, uint*, uint*, long*, nint*, int>)(*(nint**)r)[9])(r, s, f, &la, &lsf, &lts, &ls); a = la; sf = lsf; ts = lts; smp = ls; return hr; }
    private static int SampleConvertToContiguousBuffer(nint smp, out nint buf) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)(*(nint**)smp)[41])(smp, &t); buf = t; return hr; }
    private static int BufferLock(nint buf, out byte* p, out uint m, out uint c) { byte* lp = null; uint lm = 0, lc = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, byte**, uint*, uint*, int>)(*(nint**)buf)[3])(buf, &lp, &lm, &lc); p = lp; m = lm; c = lc; return hr; }
    private static int BufferUnlock(nint buf) => ((delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)buf)[4])(buf);

    private static string AttrGetAllocatedString(nint attr, Guid key)
    {
        char* ptr = null;
        uint len = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, char**, uint*, int>)(*(nint**)attr)[13])(attr, &key, &ptr, &len);
        if (hr < 0 || ptr == null) return "";
        try { return new string(ptr, 0, (int)len); }
        finally { CoTaskMemFree((nint)ptr); }
    }

    [DllImport("mfplat.dll")] private static extern int MFStartup(uint version, uint flags);
    [DllImport("mfplat.dll")] private static extern int MFCreateAttributes(out nint ppMFAttributes, uint initialSize);
    [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out nint ppMFType);
    [DllImport("mf.dll")] private static extern int MFEnumDeviceSources(nint pAttributes, out nint* pppSourceActivate, out uint pcSourceActivate);
    [DllImport("mf.dll")] private static extern int MFCreateDeviceSource(nint pAttributes, out nint ppSource);
    [DllImport("mfreadwrite.dll")] private static extern int MFCreateSourceReaderFromMediaSource(nint pMediaSource, nint pAttributes, out nint ppSourceReader);
    [DllImport("ole32.dll")] private static extern int CoInitializeEx(nint reserved, uint coInit);
    [DllImport("ole32.dll")] private static extern void CoUninitialize();
    [DllImport("ole32.dll")] private static extern void CoTaskMemFree(nint pv);
}
