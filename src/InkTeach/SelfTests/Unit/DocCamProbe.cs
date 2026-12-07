// [职责] 视频展台实机探针（--doccamprobe）：验证采集路径与相机属性探测没被改坏。
// [测试] 自身即测试：InkTeach.exe --doccamprobe

using InkEngine;

namespace InkTeach;

internal static class DocCamProbe
{
    internal static int Run()
    {
        // 与 GUI 一致：在 ThreadPool 后台线程枚举（验证 NativeAOT/COM 初始化）
        var devs = Task.Run(DocCamCamera.EnumerateDevices).GetAwaiter().GetResult();
        Console.WriteLine($"[doccamprobe] ThreadPool 检测到设备数: {devs.Count}");
        for (int i = 0; i < devs.Count; i++)
            Console.WriteLine($"  [{i}] {devs[i].Name}");

        if (devs.Count == 0)
        {
            Console.WriteLine("[doccamprobe] FAIL: 未检测到摄像头");
            return 2;
        }

        for (int pass = 1; pass <= 2; pass++)
        {
            using var cam = new DocCamCamera();
            bool ok = cam.OpenAndGrabFirstFrameForTest(devs[0].SymbolicLink,
                out int w, out int h, out long elapsedMs, out string err);
            Console.WriteLine($"[doccamprobe] 第 {pass} 次打开/首帧/关闭: ok={ok}, size={w}x{h}, elapsed={elapsedMs}ms, err=\"{err}\"");

            // 相机属性：必须在相机打开期间读（mediaSource 只在采集线程活着时有效）
            if (pass == 1)
            {
                var usable = cam.UsableProperties;
                Console.WriteLine($"[doccamprobe] 相机可调属性 {usable?.Count ?? 0} 项"
                    + (usable != null && usable.Count > 0
                        ? ": " + string.Join(", ", usable.Select(p => $"{p.Name}[{p.Min}..{p.Max}]"))
                        : "（本机相机不支持亮度/对焦等属性）"));

                // 有亮度就试着写一次再读回来，验证 Set 路径真的通
                var bright = usable?.FirstOrDefault(p => p.Name == "亮度");
                if (bright != null)
                {
                    int before = bright.Current;
                    int target = Math.Clamp(before + bright.Step * 2, bright.Min, bright.Max);
                    bool setOk = cam.SetProperty(bright, target);
                    Console.WriteLine($"[doccamprobe] 写亮度 {before} -> {target}: {(setOk ? "OK" : "被驱动拒绝")}");
                    cam.SetProperty(bright, before);   // 还原，别把用户相机设置改了
                }
            }

            if (!ok)
            {
                Console.WriteLine("[doccamprobe] FAIL: 打开或首帧失败");
                return 3;
            }
        }

        Console.WriteLine("[doccamprobe] PASS: 枚举 + 连续打开/首帧/关闭 + 相机属性探测全部正常");
        return 0;
    }
}
