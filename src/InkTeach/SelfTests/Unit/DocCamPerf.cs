// [职责] 视频展台性能基准（--doccamperf）：量化每帧各环节耗时，用于优化前后对比。
// [测试] 自身即工具：InkTeach.exe --doccamperf [--size 宽x高]

using System.Diagnostics;
using InkEngine;

namespace InkTeach;

internal static class DocCamPerf
{
    internal static int Run()
    {
        var cli = Environment.GetCommandLineArgs();
        int w = 2560, h = 1440;
        int si = Array.IndexOf(cli, "--size");
        if (si >= 0 && si + 1 < cli.Length)
        {
            var parts = cli[si + 1].Split('x', 'X');
            if (parts.Length == 2 && int.TryParse(parts[0], out int pw) && int.TryParse(parts[1], out int ph))
            {
                w = Math.Clamp(pw, 320, 3840);
                h = Math.Clamp(ph, 240, 2160);
            }
        }

        int len = w * h * 4;
        Console.WriteLine($"[perf] 分辨率 {w}×{h}  单帧 {len / 1048576.0:F1} MB  核数 {Environment.ProcessorCount}");
        Console.WriteLine($"[perf] 30fps 每趟拷贝带宽 = {len * 30.0 / 1073741824.0:F2} GB/s");
        Console.WriteLine();

        var src = new byte[len];
        var dst = new byte[len];
        var rnd = new Random(42);
        rnd.NextBytes(src);
        for (int i = 3; i < len; i += 4) src[i] = 255;

        Bench("整幅 BlockCopy", 60, () => Buffer.BlockCopy(src, 0, dst, 0, len));
        Bench("滤镜·原图", 60, () => DocCamFilters.ApplyFilter(src, dst, w, h, DocCamFilterMode.Original));
        Bench("滤镜·文档增强", 40, () => DocCamFilters.ApplyFilter(src, dst, w, h, DocCamFilterMode.DocumentEnhance));
        Bench("滤镜·黑白试卷", 40, () => DocCamFilters.ApplyFilter(src, dst, w, h, DocCamFilterMode.HighContrastBw));
        Bench("滤镜·反色", 40, () => DocCamFilters.ApplyFilter(src, dst, w, h, DocCamFilterMode.Invert));

        Console.WriteLine();
        // YUY2 解码：这是**相机给 YUY2/NV12 时**的必经开销，逐像素浮点转换。
        // MJPEG 格式由 MF 解码器处理，不走这里。
        // 注意：YUY2 每帧占 w*h*2 字节（2 字节/像素），NV12 是 w*h*1.5。
        var yuy2 = new byte[(long)w * h * 2 > int.MaxValue ? int.MaxValue : w * h * 2];
        for (int i = 0; i < yuy2.Length; i++) yuy2[i] = (byte)(i * 7);
        var nv12 = new byte[(int)(w * h * 1.5)];
        for (int i = 0; i < nv12.Length; i++) nv12[i] = (byte)(i * 5);
        Bench("解码·YUY2→BGRA", 20, () => DocCamFilters.DecodeYuy2ForBench(yuy2, dst, w, h));
        Bench("解码·NV12→BGRA", 20, () => DocCamFilters.DecodeNv12ForBench(nv12, dst, w, h));

        Console.WriteLine();
        Console.WriteLine("[perf] 采集链路每帧 CPU 侧动作：");
        Console.WriteLine("[perf]   1) 解码（MJPEG 由 MF 做；YUY2/NV12 是逐像素浮点，最贵）");
        Console.WriteLine("[perf]   2) scratch → _latestBgra   BlockCopy");
        Console.WriteLine("[perf]   3) _latestBgra → LiveRawBgra BlockCopy（UI 线程，可省）");
        Console.WriteLine("[perf]   4) 滤镜");
        Console.WriteLine("[perf]   5) 上传 GPU");
        return 0;
    }

    private static void Bench(string name, int iterations, Action body)
    {
        body();
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++) body();
        sw.Stop();
        double ms = sw.Elapsed.TotalMilliseconds / iterations;
        Console.WriteLine($"  {name,-18} {ms,7:F2} ms    {1000.0 / ms,7:F0} fps");
    }
}
