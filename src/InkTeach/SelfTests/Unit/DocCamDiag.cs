// [职责] 摄像头后端兼容性诊断（--doccamdiag）：对比 MF 与系统能看到哪些设备，定位"拿不到摄像头"。
// [测试] 自身即工具：InkTeach.exe --doccamdiag

using System.Runtime.InteropServices;
using InkEngine;

namespace InkTeach;

internal static class DocCamDiag
{
    internal static int Run()
    {
        Console.WriteLine("=== 摄像头后端诊断 ===");
        Console.WriteLine();

        // 1) Media Foundation 枚举
        Console.WriteLine("[1] Media Foundation 枚举");
        List<DocCamDeviceInfo> mfDevs;
        try
        {
            mfDevs = DocCamCamera.EnumerateDevices();
            Console.WriteLine($"    共 {mfDevs.Count} 台");
            for (int i = 0; i < mfDevs.Count; i++)
                Console.WriteLine($"    [{i}] {mfDevs[i].Name}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"    FAIL: {ex.Message}");
            mfDevs = new List<DocCamDeviceInfo>();
        }
        Console.WriteLine();

        // 2) Windows 系统看到的采集设备（PnP，包含只装了 DShow 驱动的）
        Console.WriteLine("[2] Windows PnP 设备（Camera / Image 类）");
        var pnp = EnumPnpCameras();
        Console.WriteLine($"    共 {pnp.Count} 台");
        foreach (var n in pnp) Console.WriteLine($"    · {n}");
        Console.WriteLine();

        // 3) 对比
        Console.WriteLine("[3] 差异分析");
        var mfNames = mfDevs.Select(d => d.Name).ToList();
        var onlyPnp = pnp.Where(p => !mfNames.Any(m =>
            m.Contains(p, StringComparison.OrdinalIgnoreCase) ||
            p.Contains(m, StringComparison.OrdinalIgnoreCase))).ToList();
        if (onlyPnp.Count > 0)
        {
            Console.WriteLine("    ⚠ 以下设备系统能看到、但 MF 枚举不到：");
            foreach (var n in onlyPnp) Console.WriteLine($"      · {n}");
            Console.WriteLine("      → 这类设备很可能只实现了 DirectShow 接口，需要 DShow 兜底。");
        }
        else
        {
            Console.WriteLine("    ✓ MF 枚举覆盖了系统能看到的全部设备");
        }
        Console.WriteLine();

        // 4) 逐台试开（这是最有价值的部分：直接告诉你哪台能用）
        Console.WriteLine("[4] 逐台尝试打开（每台最多 6 秒）");
        foreach (var d in mfDevs)
        {
            using var cam = new DocCamCamera();
            bool ok = cam.OpenAndGrabFirstFrameForTest(d.SymbolicLink,
                out int w, out int h, out long ms, out string err);
            Console.WriteLine(ok
                ? $"    ✓ {d.Name}  {w}x{h}  {ms}ms"
                : $"    ✗ {d.Name}  失败: {err}");
        }

        Console.WriteLine();
        Console.WriteLine("=== 结论 ===");
        if (mfDevs.Count == 0)
            Console.WriteLine("MF 一台也没枚举到：先查 Windows 相机隐私设置、设备是否被占用。");
        else
            Console.WriteLine($"MF 可用 {mfDevs.Count} 台，逐台打开结果见上。");
        return 0;
    }

    /// <summary>用 PnP 查系统里的摄像头（这条不受 MF 枚举逻辑影响，能看到"系统认为存在"的设备）。</summary>
    private static List<string> EnumPnpCameras()
    {
        var list = new List<string>();
        nint hDevInfo = 0;
        try
        {
            // GUID_DEVCLASS_CAMERA = {ca3e7ab9-b4c3-4ae6-8251-579ef933890f}
            // GUID_DEVCLASS_IMAGE  = {6bdd1fc6-810f-11d0-bec7-08002be2092f}
            var guidCamera = new Guid("ca3e7ab9-b4c3-4ae6-8251-579ef933890f");
            var guidImage = new Guid("6bdd1fc6-810f-11d0-bec7-08002be2092f");

            foreach (var g in new[] { guidCamera, guidImage })
            {
                var gg = g;
                // DIGCF_PRESENT = 0x02，DIGCF_DEVICEINTERFACE = 0x10。
                // 按设备类查（不是接口）只能用 PRESENT（0x02）——传 0x12 会返回 0 台。
                nint h = SetupDiGetClassDevs(ref gg, 0, 0, 0x00000002 /*DIGCF_PRESENT*/);
                if (h == 0 || h == -1) continue;
                try
                {
                    var did = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };
                    for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref did); i++)
                    {
                        var buf = new byte[512];
                        if (SetupDiGetDeviceRegistryProperty(h, ref did, 0x0C /*SPDRP_FRIENDLYNAME*/, out _, buf, (uint)buf.Length, out _))
                        {
                            string name = System.Text.Encoding.Unicode.GetString(buf).TrimEnd('\0');
                            if (!string.IsNullOrWhiteSpace(name)) list.Add(name);
                        }
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(h); }
            }
        }
        catch { /* 诊断用：枚举失败就当没有，不中断后续对比 */ }
        finally { if (hDevInfo != 0) SetupDiDestroyDeviceInfoList(hDevInfo); }
        return list;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public nint Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    private static extern nint SetupDiGetClassDevs(ref Guid classGuid, nint enumerator, nint hwndParent, uint flags);

    [DllImport("setupapi.dll")]
    private static extern bool SetupDiEnumDeviceInfo(nint deviceInfoSet, uint memberIndex, ref SP_DEVINFO_DATA deviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceRegistryProperty(nint deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData,
        uint property, out uint propertyRegDataType, byte[] propertyBuffer, uint propertyBufferSize, out uint requiredSize);

    [DllImport("setupapi.dll")]
    private static extern bool SetupDiDestroyDeviceInfoList(nint deviceInfoSet);
}
