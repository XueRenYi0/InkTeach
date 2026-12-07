// [职责] UVC 相机属性控制（亮度/对比度/饱和度/曝光等）——能力探测 + 读写，全部经 IAMVideoProcAmp / IAMCameraControl。
// [测试] --doccamprobe 会打印本机相机支持哪些项

using System.Runtime.InteropServices;

namespace InkEngine;

/// <summary>一个可调的相机属性。</summary>
internal sealed class CamProp
{
    public int Id;
    public string Name = "";
    public int Min, Max, Step, Default, Caps;
    public int Current;
    /// <summary>最近一次 Get 回来的 flags（0x1 手动 / 0x2 自动），用来初始化界面状态。</summary>
    public int CurrentFlags;

    /// <summary>真的能调：范围有效、且驱动声明支持手动（caps bit0）。</summary>
    public bool Usable => (Max - Min) > 0 && (Caps & 0x1) != 0;
    /// <summary>支持自动（caps bit1），例如自动曝光、自动白平衡。</summary>
    public bool SupportsAuto => (Caps & 0x2) != 0;
    /// <summary>当前是否处于自动档（最近一次 Get/Set 的 flags）。</summary>
    public bool IsAuto => (CurrentFlags & 0x2) != 0;
}

/// <summary>
/// UVC 相机属性读写（第 4 项，2026-12-05）。
///
/// 为什么单独一个文件：这段是**唯一**会碰 COM 原始 vtable 的代码，
/// 索引写错就会把 Release 当成 GetRange 调用、把对象引用计数打到 0 再崩
/// （实测踩过一次：错误索引 2 → 返回 0x7/0x6/0x5，那是 Release 的递减返回值）。
/// 正确索引：GetRange=3、Set=4、Get=5。
///
/// 能力差异极大：同一台机器上 Brightness/Contrast/Saturation 可用，
/// 而 Focus（对焦锁定）返回 0x80070490（设备不支持）。
/// 所以 UI 必须**探测后再决定显示哪些项**，不能假设"展台都能调对焦"。
/// </summary>
internal static unsafe class CamControls
{
    private static Guid IID_IAMVideoProcAmp = new("C6E13360-30AC-11D0-A18C-00A0C9118956");
    private static Guid IID_IAMCameraControl = new("C6E13370-30AC-11D0-A18C-00A0C9118956");

    /// <summary>VideoProcAmp 属性号。</summary>
    internal const int Brightness = 0, Contrast = 1, Hue = 2, Saturation = 3,
        Sharpness = 4, Gamma = 5, WhiteBalance = 7, BacklightComp = 8, Gain = 9;

    /// <summary>CameraControl 属性号。</summary>
    internal const int Exposure = 4, Focus = 6;

    private static readonly (int Id, string Name)[] _vpaNames =
    {
        (Brightness, "亮度"), (Contrast, "对比度"), (Saturation, "饱和度"),
        (Sharpness, "锐度"), (Gamma, "伽马"), (WhiteBalance, "白平衡"),
        (BacklightComp, "逆光补偿"), (Gain, "增益"),
    };

    private static readonly (int Id, string Name)[] _camNames =
    {
        (Exposure, "曝光"), (Focus, "对焦"),
    };

    /// <summary>探测结果：只保留真正能调的项。相机不支持时返回空列表。</summary>
    internal static List<CamProp> Probe(nint mediaSource)
    {
        var list = new List<CamProp>();
        if (mediaSource == 0) return list;
        ProbeOne(list, mediaSource, IID_IAMVideoProcAmp, _vpaNames);
        ProbeOne(list, mediaSource, IID_IAMCameraControl, _camNames);
        return list;
    }

    private static void ProbeOne(List<CamProp> list, nint mediaSource, Guid iid, (int Id, string Name)[] names)
    {
        nint iface = 0;
        try
        {
            if (Marshal.QueryInterface(mediaSource, in iid, out iface) < 0 || iface == 0) return;
        }
        catch { return; }

        try
        {
            foreach (var (id, name) in names)
            {
                int mn, mx, st, df, cp;
                // GetRange 在 vtable 的第 3 位（0=QI, 1=AddRef, 2=Release）
                if (GetRange(iface, id, out mn, out mx, out st, out df, out cp) < 0) continue;
                // 手动或自动任一支持就保留：自动-only 的属性（部分相机的对焦）也要能让设置页看到；
                // 真正给滑条用的列表仍是 UsableProperties（只筛手动）。
                if ((mx - mn) <= 0 || (cp & 0x3) == 0) continue;

                int cur = df, fl = 0;
                try { Get(iface, id, out cur, out fl); } catch { cur = df; }

                list.Add(new CamProp
                {
                    Id = id, Name = name,
                    Min = mn, Max = mx, Step = Math.Max(1, st), Default = df, Caps = cp,
                    Current = cur, CurrentFlags = fl,
                });
            }
        }
        finally { Release(iface); }
    }

    /// <summary>设置某项的值。返回 false 表示驱动拒绝（很常见，不应弹错）。</summary>
    internal static bool Set(nint mediaSource, CamProp prop, int value)
    {
        if (mediaSource == 0 || prop == null || !prop.Usable) return false;
        value = Math.Clamp(value, prop.Min, prop.Max);

        foreach (var iid in new[] { IID_IAMVideoProcAmp, IID_IAMCameraControl })
        {
            nint iface = 0;
            try
            {
                if (Marshal.QueryInterface(mediaSource, in iid, out iface) < 0 || iface == 0) continue;
            }
            catch { continue; }
            try
            {
                // 固定用"手动"标志（0x1），否则自动模式下设置会被忽略
                if (SetValue(iface, prop.Id, value, 0x1) >= 0)
                {
                    prop.Current = value;
                    prop.CurrentFlags = 0x1;
                    return true;
                }
            }
            finally { Release(iface); }
        }
        return false;
    }

    /// <summary>把某项交回自动（例如自动曝光）。</summary>
    internal static bool SetAuto(nint mediaSource, CamProp prop)
    {
        if (mediaSource == 0 || prop == null || !prop.SupportsAuto) return false;
        foreach (var iid in new[] { IID_IAMVideoProcAmp, IID_IAMCameraControl })
        {
            nint iface = 0;
            try
            {
                if (Marshal.QueryInterface(mediaSource, in iid, out iface) < 0 || iface == 0) continue;
            }
            catch { continue; }
            try
            {
                // 只改标志位、值传 0；0x2 = 自动
                if (SetValue(iface, prop.Id, prop.Current, 0x2) >= 0)
                {
                    prop.CurrentFlags = 0x2;
                    return true;
                }
            }
            finally { Release(iface); }
        }
        return false;
    }

    /// <summary>读回当前值和自动/手动标志（锁定对焦要在"当前"位置锁，不能读探测时的旧值）。</summary>
    internal static bool Refresh(nint mediaSource, CamProp prop)
    {
        if (mediaSource == 0 || prop == null) return false;
        foreach (var iid in new[] { IID_IAMVideoProcAmp, IID_IAMCameraControl })
        {
            nint iface = 0;
            try
            {
                if (Marshal.QueryInterface(mediaSource, in iid, out iface) < 0 || iface == 0) continue;
            }
            catch { continue; }
            try
            {
                if (Get(iface, prop.Id, out int cur, out int fl) >= 0)
                {
                    prop.Current = cur;
                    prop.CurrentFlags = fl;
                    return true;
                }
            }
            finally { Release(iface); }
        }
        return false;
    }

    // ---- COM vtable（索引务必对照 iamvideo.h：QI=0 AddRef=1 Release=2 GetRange=3 Set=4 Get=5）----
    private static int GetRange(nint o, int prop, out int mn, out int mx, out int st, out int df, out int cp)
    {
        int a = 0, b = 0, c = 0, d = 0, e = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, int*, int*, int*, int*, int*, int>)(*(nint**)o)[3])(o, prop, &a, &b, &c, &d, &e);
        mn = a; mx = b; st = c; df = d; cp = e;
        return hr;
    }

    private static int SetValue(nint o, int prop, int value, int flags)
        => ((delegate* unmanaged[Stdcall]<nint, int, int, int, int>)(*(nint**)o)[4])(o, prop, value, flags);

    private static int Get(nint o, int prop, out int val, out int flags)
    {
        int v = 0, f = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, int*, int*, int>)(*(nint**)o)[5])(o, prop, &v, &f);
        val = v; flags = f;
        return hr;
    }

    private static void Release(nint o)
    {
        if (o != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)(*(nint**)o)[2])(o);
    }
}
