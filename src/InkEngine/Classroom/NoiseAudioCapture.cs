// [职责] 课堂实时分贝仪音频采集器：纯内存零落盘，WASAPI 共享模式主后端 + winmm 兜底，一阶 150Hz 高通 + 50ms RMS 能量
// [测试] --unittest NoiseMeter
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
namespace InkEngine;
internal readonly record struct NoiseMicDevice(string Id, string Name, bool IsDefault);
internal enum NoiseCaptureStatus { Stopped = 0, Running, NoDevice, AccessDenied, DeviceLost, Error }
/// <summary>纯内存零落盘麦克风采集器：后台线程跑 WASAPI/winmm，只写 volatile/Interlocked 字段，读侧无锁。</summary>
internal sealed unsafe class NoiseAudioCapture : IDisposable
{
    private const int E_ACCESSDENIED = unchecked((int)0x80070005);
    private const int E_NOTFOUND = unchecked((int)0x80070490);
    private const int AUDCLNT_E_DEVICE_INVALIDATED = unchecked((int)0x88890004);
    private const uint CLSCTX_ALL = 0x17;
    private const int FlowCapture = 1, RoleConsole = 0, DeviceStateActive = 1;
    private const int AUDCLNT_SHAREMODE_SHARED = 0;
    private const uint AUDCLNT_STREAMFLAGS_EVENTCALLBACK = 0x00040000, AUDCLNT_BUFFERFLAGS_SILENT = 0x2;
    private const long BufferDuration100Ns = 1_000_000; // 100ms
    private const int WinMmSampleRate = 16000, WinMmBufferBytes = 1600; // 50ms @ 16k/16bit/mono
    private const uint CALLBACK_EVENT = 0x00050000, WHDR_DONE = 0x00000001, WHDR_PREPARED = 0x00000002;
    private const uint WAIT_OBJECT_0 = 0, WAIT_TIMEOUT = 258;
    private const int VT_LPWSTR = 31;
    private static readonly Guid ClsidMMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidIMMDeviceEnumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
    private static readonly Guid IidIAudioClient = new("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
    private static readonly Guid IidIAudioCaptureClient = new("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
    private static readonly Guid PkeyFriendlyNameFmtid = new("A45C254E-DF1C-4EFD-8020-67D146A850E0");
    private static readonly Guid SubTypeFloat = new("00000003-0000-0010-8000-00AA00389B71");
    private static readonly Guid SubTypePcm = new("00000001-0000-0010-8000-00AA00389B71");
    private readonly object _gate = new();
    private readonly nint _stopHandle;
    private Thread _thread;
    private Action _onSample;
    private string _preferredDeviceId = "";
    private bool _disposed;
    private volatile int _statusValue;
    private volatile float _latestRawDbfs = -90f;
    private long _sampleSeq;
    private volatile string _activeDeviceName = "";
    private volatile string _activeDeviceId = "";
    private volatile string _lastError = "";
    private volatile bool _usingWinMmFallback;
    private float _filterAlpha, _filterPrevIn, _filterPrevOut;
    private double _windowSumSq;
    private int _windowCount, _windowTarget = 1;
    public NoiseCaptureStatus Status => (NoiseCaptureStatus)_statusValue;
    public float LatestRawDbfs => _latestRawDbfs;
    public long SampleSeq => Interlocked.Read(ref _sampleSeq);
    public string ActiveDeviceName => _activeDeviceName;
    public string ActiveDeviceId => _activeDeviceId;
    public string LastError => _lastError;
    public bool UsingWinMmFallback => _usingWinMmFallback;
    public NoiseAudioCapture() => _stopHandle = CreateEventW(0, true, false, null);
    public void Start(string preferredDeviceId, Action onSample)
    {
        lock (_gate)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(NoiseAudioCapture));
            StopLocked();
            if (_stopHandle == 0) { _lastError = "创建停止事件失败"; _statusValue = (int)NoiseCaptureStatus.Error; return; }
            _preferredDeviceId = preferredDeviceId ?? "";
            _onSample = onSample;
            ResetEvent(_stopHandle);
            _latestRawDbfs = -90f; _usingWinMmFallback = false; _lastError = "";
            _activeDeviceId = ""; _activeDeviceName = "";
            _statusValue = (int)NoiseCaptureStatus.Stopped;
            _thread = new Thread(CaptureThreadMain) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "InkTeach-NoiseCapture" };
            _thread.Start();
        }
    }
    public void Stop() { lock (_gate) StopLocked(); }
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            StopLocked();
            _disposed = true;
            if (_stopHandle != 0) CloseHandle(_stopHandle);
        }
    }
    private void StopLocked()
    {
        if (_stopHandle != 0) SetEvent(_stopHandle);
        Thread t = _thread;
        if (t != null) { if (t.IsAlive) t.Join(1500); _thread = null; }
        _onSample = null;
        var st = Status;
        if (st == NoiseCaptureStatus.Running || st == NoiseCaptureStatus.DeviceLost) _statusValue = (int)NoiseCaptureStatus.Stopped;
    }
    private bool IsStopRequested() => WaitForSingleObject(_stopHandle, 0) == WAIT_OBJECT_0;
    private bool WaitStop(int ms) => WaitForSingleObject(_stopHandle, (uint)Math.Max(0, ms)) == WAIT_OBJECT_0;
    /// <summary>枚举活跃输入设备（默认设备排第一），WASAPI 失败时降级 winmm。</summary>
    public IReadOnlyList<NoiseMicDevice> EnumerateDevices() => TryEnumerateWasapi() ?? EnumerateWinMm();
    private static List<NoiseMicDevice> TryEnumerateWasapi()
    {
        bool uninit = CoInitializeEx(0, 0) >= 0;
        nint enumerator = 0, collection = 0, defaultDevice = 0;
        try
        {
            Guid clsid = ClsidMMDeviceEnumerator, iid = IidIMMDeviceEnumerator;
            if (CoCreateInstance(&clsid, 0, CLSCTX_ALL, &iid, out enumerator) < 0 || enumerator == 0) return null;
            string defaultId = EnumeratorGetDefaultEndpoint(enumerator, FlowCapture, RoleConsole, out defaultDevice) >= 0 && defaultDevice != 0
                ? ReadDeviceId(defaultDevice) : "";
            if (EnumeratorEnumEndpoints(enumerator, FlowCapture, DeviceStateActive, out collection) < 0 || collection == 0) return null;
            CollectionGetCount(collection, out uint count);
            var list = new List<NoiseMicDevice>((int)Math.Min(count, 64u));
            for (uint i = 0; i < count; i++)
            {
                if (CollectionItem(collection, i, out nint dev) < 0 || dev == 0) continue;
                try
                {
                    string id = ReadDeviceId(dev);
                    string name = ReadDeviceName(dev);
                    if (string.IsNullOrWhiteSpace(id)) id = "wasapi:" + i;
                    if (string.IsNullOrWhiteSpace(name)) name = $"麦克风 {i + 1}";
                    list.Add(new NoiseMicDevice(id, name, defaultId.Length > 0 && id == defaultId));
                }
                finally { ComRelease(dev); }
            }
            int defIdx = list.FindIndex(static d => d.IsDefault);
            if (defIdx > 0) { var d = list[defIdx]; list.RemoveAt(defIdx); list.Insert(0, d); }
            return list;
        }
        finally
        {
            ComRelease(collection); ComRelease(defaultDevice); ComRelease(enumerator);
            if (uninit) CoUninitialize();
        }
    }
    private static string ReadDeviceId(nint device)
    {
        if (DeviceGetId(device, out nint ptr) < 0 || ptr == 0) return "";
        try { return PtrToStringBounded((char*)ptr, 1024); }
        finally { CoTaskMemFree(ptr); }
    }
    private static string ReadDeviceName(nint device)
    {
        nint store = 0;
        try
        {
            if (DeviceOpenPropertyStore(device, 0, out store) < 0 || store == 0) return "";
            var key = new PropertyKey { fmtid = PkeyFriendlyNameFmtid, pid = 14 };
            var pv = default(PropVariant);
            if (PropertyStoreGetValue(store, &key, &pv) < 0) return "";
            try { return pv.vt == VT_LPWSTR && pv.ptr != 0 ? PtrToStringBounded((char*)pv.ptr, 512) : ""; }
            finally { PropVariantClear(&pv); }
        }
        finally { ComRelease(store); }
    }
    private static string PtrToStringBounded(char* p, int maxChars)
    {
        if (p == null) return "";
        int n = 0;
        while (n < maxChars && p[n] != '\0') n++;
        return n == 0 ? "" : new string(p, 0, n);
    }
    private enum SessionOutcome { Stopped = 0, NoDevice, AccessDenied, DeviceLost, FallbackNeeded }
    private void CaptureThreadMain()
    {
        bool uninit = CoInitializeEx(0, 0) >= 0;
        try
        {
            string preferred = _preferredDeviceId;
            bool useWinMm = false;
            while (!IsStopRequested())
            {
                SessionOutcome outcome = RunWasapiSession(preferred);
                if (outcome == SessionOutcome.NoDevice) { _statusValue = (int)NoiseCaptureStatus.NoDevice; break; }
                if (outcome == SessionOutcome.AccessDenied) { _statusValue = (int)NoiseCaptureStatus.AccessDenied; break; }
                if (outcome == SessionOutcome.FallbackNeeded) { useWinMm = true; break; }
                if (outcome == SessionOutcome.Stopped) break;
                if (outcome == SessionOutcome.DeviceLost)
                {
                    _statusValue = (int)NoiseCaptureStatus.DeviceLost;
                    if (WaitStop(1000)) break;
                    preferred = ""; // 1 秒后自动重连默认麦克风
                }
            }
            if (useWinMm && !IsStopRequested()) RunWinMmSession();
        }
        finally
        {
            if (uninit) CoUninitialize();
            if (IsStopRequested()) _statusValue = (int)NoiseCaptureStatus.Stopped;
        }
    }
    private SessionOutcome MapHr(int hr, string stage)
    {
        _lastError = $"{stage}: 0x{hr:X8}";
        if (hr == E_ACCESSDENIED) return SessionOutcome.AccessDenied;
        if (hr == E_NOTFOUND) return SessionOutcome.NoDevice;
        if (hr == AUDCLNT_E_DEVICE_INVALIDATED) return SessionOutcome.DeviceLost;
        return SessionOutcome.FallbackNeeded;
    }
    private static int AcquireDevice(nint enumerator, string preferredId, out nint device)
    {
        device = 0;
        if (!string.IsNullOrEmpty(preferredId))
        {
            fixed (char* idPtr = preferredId)
            {
                if (EnumeratorGetDevice(enumerator, idPtr, out device) >= 0 && device != 0) return 0;
                ComRelease(device); device = 0;
            }
        }
        return EnumeratorGetDefaultEndpoint(enumerator, FlowCapture, RoleConsole, out device);
    }
    private SessionOutcome RunWasapiSession(string preferredId)
    {
        nint enumerator = 0, device = 0, audioClient = 0, captureClient = 0, mixFormat = 0, audioEvent = 0;
        bool started = false;
        try
        {
            Guid clsid = ClsidMMDeviceEnumerator, iid = IidIMMDeviceEnumerator;
            int hr = CoCreateInstance(&clsid, 0, CLSCTX_ALL, &iid, out enumerator); if (hr < 0) return MapHr(hr, "创建音频设备枚举器");
            hr = AcquireDevice(enumerator, preferredId, out device); if (hr < 0) return MapHr(hr, "获取麦克风设备");
            ReadDeviceIdentity(device, out string id, out string name);
            Guid iidClient = IidIAudioClient;
            hr = DeviceActivate(device, &iidClient, CLSCTX_ALL, 0, out audioClient); if (hr < 0) return MapHr(hr, "激活音频客户端");
            hr = AudioClientGetMixFormat(audioClient, out mixFormat); if (hr < 0) return MapHr(hr, "读取混音格式");
            if (!TryParseFormat(mixFormat, out int channels, out int sampleRate, out int bits, out bool isFloat))
            { _lastError = "不支持的音频格式"; return SessionOutcome.FallbackNeeded; }
            audioEvent = CreateEventW(0, false, false, null);
            if (audioEvent == 0) { _lastError = "创建音频事件失败"; return SessionOutcome.FallbackNeeded; }
            hr = AudioClientInitialize(audioClient, AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_EVENTCALLBACK, BufferDuration100Ns, 0, mixFormat, 0);
            if (hr < 0) return MapHr(hr, "初始化音频客户端");
            hr = AudioClientSetEventHandle(audioClient, audioEvent); if (hr < 0) return MapHr(hr, "绑定音频事件");
            Guid iidCapture = IidIAudioCaptureClient;
            hr = AudioClientGetService(audioClient, &iidCapture, out captureClient); if (hr < 0) return MapHr(hr, "获取采集服务");
            _activeDeviceId = id; _activeDeviceName = name; _usingWinMmFallback = false;
            ResetFilterState(sampleRate);
            hr = AudioClientStart(audioClient); if (hr < 0) return MapHr(hr, "启动音频客户端");
            started = true; _statusValue = (int)NoiseCaptureStatus.Running;
            return PumpWasapi(captureClient, audioEvent, channels, sampleRate, bits, isFloat);
        }
        finally
        {
            if (audioClient != 0 && started) AudioClientStop(audioClient);
            ComRelease(captureClient); ComRelease(audioClient); ComRelease(device); ComRelease(enumerator);
            if (mixFormat != 0) CoTaskMemFree(mixFormat);
            if (audioEvent != 0) CloseHandle(audioEvent);
        }
    }
    private void ReadDeviceIdentity(nint device, out string id, out string name)
    {
        id = ReadDeviceId(device);
        name = ReadDeviceName(device);
        if (string.IsNullOrWhiteSpace(name)) name = "麦克风";
    }
    private static bool TryParseFormat(nint fmtPtr, out int channels, out int sampleRate, out int bits, out bool isFloat)
    {
        channels = 0; sampleRate = 0; bits = 0; isFloat = false;
        if (fmtPtr == 0) return false;
        var w = (WaveFormatEx*)fmtPtr;
        ushort tag = w->wFormatTag;
        if (tag == 0xFFFE)
        {
            if (w->cbSize < 22) return false;
            var ext = (WaveFormatExtensible*)fmtPtr;
            if (ext->SubFormat == SubTypeFloat) tag = 3;
            else if (ext->SubFormat == SubTypePcm) tag = 1;
            else return false;
        }
        if (tag == 3) isFloat = true; else if (tag != 1) return false;
        channels = w->nChannels; sampleRate = (int)w->nSamplesPerSec; bits = w->wBitsPerSample;
        if (channels < 1 || channels > 16 || sampleRate < 8000 || sampleRate > 384000) return false;
        return isFloat ? bits == 32 : bits == 16 || bits == 32;
    }
    private SessionOutcome PumpWasapi(nint captureClient, nint audioEvent, int channels, int sampleRate, int bits, bool isFloat)
    {
        nint* handles = stackalloc nint[2];
        handles[0] = _stopHandle; handles[1] = audioEvent;
        while (true)
        {
            uint w = WaitForMultipleObjects(2, handles, false, 100);
            if (w == 0) return SessionOutcome.Stopped;
            if (w == WAIT_TIMEOUT) continue;
            if (w != 1) { _lastError = "等待音频事件失败"; return SessionOutcome.FallbackNeeded; }
            while (true)
            {
                int hr = CaptureGetNextPacketSize(captureClient, out uint next);
                if (hr < 0) return MapHr(hr, "读取音频包");
                if (next == 0) break;
                hr = CaptureGetBuffer(captureClient, out nint data, out uint frames, out uint flags);
                if (hr < 0) return MapHr(hr, "读取音频缓冲");
                if (frames > 0)
                {
                    bool silent = (flags & AUDCLNT_BUFFERFLAGS_SILENT) != 0 || data == 0;
                    ProcessFrames((byte*)data, (int)frames, channels, sampleRate, bits, isFloat, silent);
                }
                hr = CaptureReleaseBuffer(captureClient, frames);
                if (hr < 0) return MapHr(hr, "释放音频缓冲");
            }
        }
    }
    private void ResetFilterState(int sampleRate)
    {
        int sr = Math.Max(1, sampleRate);
        _filterAlpha = 1f / (1f + 2f * MathF.PI * 150f / sr);
        _filterPrevIn = 0f; _filterPrevOut = 0f;
        _windowSumSq = 0d; _windowCount = 0; _windowTarget = Math.Max(1, sr / 20); // 约 50ms 窗口
    }
    private void ProcessFrames(byte* data, int frames, int channels, int sampleRate, int bits, bool isFloat, bool silent)
    {
        float invCh = 1f / channels;
        for (int f = 0; f < frames; f++)
        {
            float mono = 0f;
            if (!silent)
            {
                if (isFloat) { float* p = (float*)data + f * channels; for (int c = 0; c < channels; c++) mono += p[c]; }
                else if (bits == 16) { short* p = (short*)data + f * channels; for (int c = 0; c < channels; c++) mono += p[c] * (1f / 32768f); }
                else { int* p = (int*)data + f * channels; for (int c = 0; c < channels; c++) mono += (float)(p[c] * (1.0 / 2147483648.0)); }
                mono *= invCh;
            }
            FeedSample(mono);
        }
    }
    private void FeedSample(float x)
    {
        float y = _filterAlpha * (_filterPrevOut + x - _filterPrevIn);
        _filterPrevIn = x; _filterPrevOut = y;
        _windowSumSq += y * y; _windowCount++;
        if (_windowCount >= _windowTarget) EmitWindow();
    }
    private void EmitWindow()
    {
        float rms = (float)Math.Sqrt(_windowSumSq / _windowCount);
        _latestRawDbfs = ClampDb(20f * MathF.Log10(MathF.Max(rms, 1e-5f)));
        _windowSumSq = 0d; _windowCount = 0;
        Interlocked.Increment(ref _sampleSeq);
        Action cb = _onSample;
        if (cb == null) return;
        try { cb(); } catch (Exception) { /* 有意忽略：回调异常不得拖垮采集线程（ADR-005 D5） */ }
    }
    internal static float ComputeHighPassRmsDbfs(ReadOnlySpan<float> monoSamples, int sampleRate, ref float prevIn, ref float prevOut)
    {
        if (sampleRate <= 0 || monoSamples.IsEmpty) return -90f;
        float alpha = 1f / (1f + 2f * MathF.PI * 150f / sampleRate);
        double sum = 0d;
        for (int i = 0; i < monoSamples.Length; i++)
        {
            float x = monoSamples[i];
            float y = alpha * (prevOut + x - prevIn);
            prevIn = x; prevOut = y; sum += y * y;
        }
        float rms = (float)Math.Sqrt(sum / monoSamples.Length);
        return ClampDb(20f * MathF.Log10(MathF.Max(rms, 1e-5f)));
    }
    private static float ClampDb(float db) => float.IsNaN(db) ? -90f : Math.Clamp(db, -90f, 0f);
    private void MapWinMmError(int rc, string stage) { _lastError = $"{stage}: 码 {rc}"; _statusValue = (int)(rc == 2 || rc == 6 ? NoiseCaptureStatus.NoDevice : NoiseCaptureStatus.Error); }
    private void RunWinMmSession()
    {
        nint eventHandle = 0, hwi = 0; byte* buf0 = null, buf1 = null; WaveHdr* headers = null; bool opened = false;
        try
        {
            if (IsStopRequested()) return;
            eventHandle = CreateEventW(0, false, false, null);
            if (eventHandle == 0) { _lastError = "创建兼容模式事件失败"; _statusValue = (int)NoiseCaptureStatus.Error; return; }
            WaveFormatEx fmt = default;
            fmt.wFormatTag = 1; fmt.nChannels = 1; fmt.nSamplesPerSec = WinMmSampleRate; fmt.nAvgBytesPerSec = WinMmSampleRate * 2; fmt.nBlockAlign = 2; fmt.wBitsPerSample = 16;
            int rc = WaveInOpen(out hwi, new UIntPtr(0xFFFFFFFF), &fmt, eventHandle, 0, CALLBACK_EVENT);
            if (rc != 0) { MapWinMmError(rc, "打开兼容模式录音"); return; }
            opened = true;
            buf0 = (byte*)NativeMemory.AllocZeroed((nuint)WinMmBufferBytes); buf1 = (byte*)NativeMemory.AllocZeroed((nuint)WinMmBufferBytes);
            headers = (WaveHdr*)NativeMemory.AllocZeroed((nuint)(2 * sizeof(WaveHdr)));
            if (buf0 == null || buf1 == null || headers == null) { _lastError = "兼容模式缓冲区分配失败"; _statusValue = (int)NoiseCaptureStatus.Error; return; }
            for (int i = 0; i < 2; i++)
            {
                headers[i].lpData = (nint)(i == 0 ? buf0 : buf1); headers[i].dwBufferLength = WinMmBufferBytes;
                rc = WaveInPrepareHeader(hwi, &headers[i], (uint)sizeof(WaveHdr));
                if (rc == 0) rc = WaveInAddBuffer(hwi, &headers[i], (uint)sizeof(WaveHdr));
                if (rc != 0) { MapWinMmError(rc, "准备兼容模式缓冲"); return; }
            }
            rc = WaveInStart(hwi);
            if (rc != 0) { MapWinMmError(rc, "启动兼容模式录音"); return; }
            _activeDeviceId = "winmm"; _activeDeviceName = GetWinMmDeviceName(0); _usingWinMmFallback = true;
            ResetFilterState(WinMmSampleRate);
            _statusValue = (int)NoiseCaptureStatus.Running;
            nint* handles = stackalloc nint[2];
            handles[0] = _stopHandle; handles[1] = eventHandle;
            while (true)
            {
                uint w = WaitForMultipleObjects(2, handles, false, 100);
                if (w == 0) return;
                if (w == 1 || w == WAIT_TIMEOUT) { if (!ProcessWinMmBuffers(hwi, headers)) return; continue; }
                _lastError = "等待兼容模式音频事件失败"; _statusValue = (int)NoiseCaptureStatus.Error; return;
            }
        }
        finally
        {
            if (opened)
            {
                WaveInStop(hwi); WaveInReset(hwi);
                if (headers != null) for (int i = 0; i < 2; i++) if ((headers[i].dwFlags & WHDR_PREPARED) != 0) WaveInUnprepareHeader(hwi, &headers[i], (uint)sizeof(WaveHdr));
                WaveInClose(hwi);
            }
            if (buf0 != null) NativeMemory.Free(buf0); if (buf1 != null) NativeMemory.Free(buf1); if (headers != null) NativeMemory.Free(headers);
            if (eventHandle != 0) CloseHandle(eventHandle);
        }
    }
    private bool ProcessWinMmBuffers(nint hwi, WaveHdr* headers)
    {
        for (int i = 0; i < 2; i++)
        {
            WaveHdr* h = &headers[i];
            if ((h->dwFlags & WHDR_DONE) == 0) continue;
            int bytes = (int)Math.Min(h->dwBytesRecorded, h->dwBufferLength);
            if (bytes > 0) ProcessPcm16Mono((byte*)h->lpData, bytes);
            h->dwBytesRecorded = 0; h->dwFlags &= ~WHDR_DONE;
            int rc = WaveInAddBuffer(hwi, h, (uint)sizeof(WaveHdr));
            if (rc != 0) { MapWinMmError(rc, "回收兼容模式缓冲"); return false; }
        }
        return true;
    }
    private void ProcessPcm16Mono(byte* data, int bytes)
    {
        int count = bytes / 2; short* p = (short*)data;
        for (int i = 0; i < count; i++) FeedSample(p[i] * (1f / 32768f));
    }
    private static List<NoiseMicDevice> EnumerateWinMm()
    {
        var list = new List<NoiseMicDevice>();
        uint count = WaveInGetNumDevs();
        for (uint i = 0; i < count; i++)
        {
            WaveInCaps caps = default;
            string name = WaveInGetDevCapsW(new UIntPtr(i), out caps, (uint)sizeof(WaveInCaps)) == 0 ? ReadWinMmName(caps) : "";
            if (string.IsNullOrWhiteSpace(name)) name = $"麦克风 {i + 1}";
            list.Add(new NoiseMicDevice("winmm:" + i, name, i == 0));
        }
        return list;
    }
    private static string ReadWinMmName(WaveInCaps caps) => PtrToStringBounded(caps.szPname, 32);
    private static string GetWinMmDeviceName(int index)
    {
        try
        {
            WaveInCaps caps = default;
            if (WaveInGetDevCapsW(new UIntPtr((uint)index), out caps, (uint)sizeof(WaveInCaps)) == 0)
            { string n = ReadWinMmName(caps); if (!string.IsNullOrWhiteSpace(n)) return n; }
        }
        catch (Exception) { /* 有意忽略：兼容模式设备名读取失败用默认名（ADR-005 D5） */ }
        return "系统麦克风（兼容模式）";
    }
    // ---- 结构体（Pack=1 对照原生布局）----
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WaveFormatEx
    {
        public ushort wFormatTag; public ushort nChannels; public uint nSamplesPerSec; public uint nAvgBytesPerSec;
        public ushort nBlockAlign; public ushort wBitsPerSample; public ushort cbSize;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WaveFormatExtensible
    {
        public WaveFormatEx Format; public ushort wValidBitsPerSample; public uint dwChannelMask; public Guid SubFormat;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public nint ptr; }
    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        public nint lpData; public uint dwBufferLength; public uint dwBytesRecorded; public nint dwUser;
        public uint dwFlags; public uint dwLoops; public nint lpNext; public nint reserved;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct WaveInCaps
    {
        public ushort wMid; public ushort wPid; public uint vDriverVersion; public fixed char szPname[32];
        public uint dwFormats; public ushort wChannels; public ushort wReserved1;
    }
    // ---- COM vtable（Stdcall 精确索引）----
    private static void ComRelease(nint unk) { if (unk != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)(*(nint**)unk)[2])(unk); }
    private static int EnumeratorEnumEndpoints(nint e, int flow, int mask, out nint col) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, int, int, nint*, int>)(*(nint**)e)[3])(e, flow, mask, &t); col = t; return hr; }
    private static int EnumeratorGetDefaultEndpoint(nint e, int flow, int role, out nint dev) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, int, int, nint*, int>)(*(nint**)e)[4])(e, flow, role, &t); dev = t; return hr; }
    private static int EnumeratorGetDevice(nint e, char* id, out nint dev) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, char*, nint*, int>)(*(nint**)e)[5])(e, id, &t); dev = t; return hr; }
    private static int CollectionGetCount(nint c, out uint count) { uint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, uint*, int>)(*(nint**)c)[3])(c, &t); count = t; return hr; }
    private static int CollectionItem(nint c, uint index, out nint dev) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)(*(nint**)c)[4])(c, index, &t); dev = t; return hr; }
    private static int DeviceActivate(nint d, Guid* iid, uint clsCtx, nint p, out nint iface) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, uint, nint, nint*, int>)(*(nint**)d)[3])(d, iid, clsCtx, p, &t); iface = t; return hr; }
    private static int DeviceOpenPropertyStore(nint d, uint access, out nint store) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)(*(nint**)d)[4])(d, access, &t); store = t; return hr; }
    private static int DeviceGetId(nint d, out nint id) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)(*(nint**)d)[5])(d, &t); id = t; return hr; }
    private static int PropertyStoreGetValue(nint s, PropertyKey* key, PropVariant* pv) => ((delegate* unmanaged[Stdcall]<nint, PropertyKey*, PropVariant*, int>)(*(nint**)s)[5])(s, key, pv);
    private static int AudioClientInitialize(nint c, int share, uint flags, long bufDur, long period, nint fmt, nint guid) => ((delegate* unmanaged[Stdcall]<nint, int, uint, long, long, nint, nint, int>)(*(nint**)c)[3])(c, share, flags, bufDur, period, fmt, guid);
    private static int AudioClientGetMixFormat(nint c, out nint fmt) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)(*(nint**)c)[8])(c, &t); fmt = t; return hr; }
    private static int AudioClientStart(nint c) => ((delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)c)[10])(c);
    private static int AudioClientStop(nint c) => ((delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)c)[11])(c);
    private static int AudioClientSetEventHandle(nint c, nint ev) => ((delegate* unmanaged[Stdcall]<nint, nint, int>)(*(nint**)c)[13])(c, ev);
    private static int AudioClientGetService(nint c, Guid* iid, out nint svc) { nint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)(*(nint**)c)[14])(c, iid, &t); svc = t; return hr; }
    private static int CaptureGetNextPacketSize(nint c, out uint next) { uint t = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, uint*, int>)(*(nint**)c)[5])(c, &t); next = t; return hr; }
    private static int CaptureGetBuffer(nint c, out nint data, out uint frames, out uint flags)
    { nint d = 0; uint f = 0, fl = 0; ulong pos = 0, qpc = 0; int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, uint*, uint*, ulong*, ulong*, int>)(*(nint**)c)[3])(c, &d, &f, &fl, &pos, &qpc); data = d; frames = f; flags = fl; return hr; }
    private static int CaptureReleaseBuffer(nint c, uint frames) => ((delegate* unmanaged[Stdcall]<nint, uint, int>)(*(nint**)c)[4])(c, frames);
    // ---- Win32 / COM P/Invoke ----
    [DllImport("ole32.dll")] private static extern int CoInitializeEx(nint reserved, uint coInit);
    [DllImport("ole32.dll")] private static extern void CoUninitialize();
    [DllImport("ole32.dll", EntryPoint = "CoCreateInstance")] private static extern int CoCreateInstance(Guid* rclsid, nint pUnkOuter, uint dwClsContext, Guid* riid, out nint ppv);
    [DllImport("ole32.dll")] private static extern void CoTaskMemFree(nint pv);
    [DllImport("ole32.dll")] private static extern int PropVariantClear(PropVariant* pvar);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)] private static extern nint CreateEventW(nint attr, bool manualReset, bool initialState, string name);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetEvent(nint hEvent);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool ResetEvent(nint hEvent);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(nint h, uint ms);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForMultipleObjects(uint count, nint* handles, bool waitAll, uint ms);
    [DllImport("winmm.dll", EntryPoint = "waveInGetNumDevs", ExactSpelling = true)] private static extern uint WaveInGetNumDevs();
    [DllImport("winmm.dll", EntryPoint = "waveInGetDevCapsW", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern int WaveInGetDevCapsW(UIntPtr id, out WaveInCaps caps, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveInOpen", ExactSpelling = true)] private static extern int WaveInOpen(out nint hwi, UIntPtr id, WaveFormatEx* fmt, nint callback, nint instance, uint flags);
    [DllImport("winmm.dll", EntryPoint = "waveInPrepareHeader", ExactSpelling = true)] private static extern int WaveInPrepareHeader(nint hwi, WaveHdr* hdr, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveInUnprepareHeader", ExactSpelling = true)] private static extern int WaveInUnprepareHeader(nint hwi, WaveHdr* hdr, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveInAddBuffer", ExactSpelling = true)] private static extern int WaveInAddBuffer(nint hwi, WaveHdr* hdr, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveInStart", ExactSpelling = true)] private static extern int WaveInStart(nint hwi);
    [DllImport("winmm.dll", EntryPoint = "waveInStop", ExactSpelling = true)] private static extern int WaveInStop(nint hwi);
    [DllImport("winmm.dll", EntryPoint = "waveInReset", ExactSpelling = true)] private static extern int WaveInReset(nint hwi);
    [DllImport("winmm.dll", EntryPoint = "waveInClose", ExactSpelling = true)] private static extern int WaveInClose(nint hwi);
}
