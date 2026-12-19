// [职责] 内嵌视频展台的图像处理 / 滤镜增强 / 旋转镜像 / 多屏拼图合成与零依赖 PNG 编码。

using System.Buffers.Binary;
using System.IO.Compression;

namespace InkEngine;

internal enum DocCamFilterMode
{
    Original = 0,
    DocumentEnhance = 1,
    HighContrastBw = 2,
    Invert = 3,
}

internal enum DocCamLayout
{
    Single = 0,
    Split2 = 1,
    Grid4 = 2,
}

/// <summary>
/// 相册抽屉当前在干什么（四选一，互斥）：
/// 普通浏览 / 多选发白板 / 多选保存 / 对比教学选图。
/// </summary>
internal enum DocCamDrawerMode
{
    Normal = 0,
    PickSend = 1,
    PickSave = 2,
    Compare = 3,
}

/// <summary>展台设置里哪个下拉是展开的。</summary>
internal enum CamDropdown
{
    None = 0,
    Device = 1,
    Resolution = 2,
}

internal sealed class DocCamSnapshot
{
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public DateTime CapturedAt { get; init; } = DateTime.Now;
    public int Width { get; init; }
    public int Height { get; init; }
    /// <summary>原始 BGRA 像素（未压实时有值；退展台 / 空闲压实后置 null，由 <see cref="CompressedBytes"/> 代替）。</summary>
    public byte[] Bgra { get; set; }
    /// <summary>压实后的 JPEG 字节（相册空闲 / 退展台时写入，<see cref="EnsureBgra"/> 按需无损恢复尺寸、近似还原像素）。</summary>
    public byte[] CompressedBytes { get; set; }
    /// <summary>相册卡片用的缩略图（最长边 <see cref="DocCamRender.ThumbSide"/>，拍照时缩好）。</summary>
    public byte[] ThumbBgra { get; set; }
    public int ThumbWidth { get; set; }
    public int ThumbHeight { get; set; }

    /// <summary>是否还有可用原图（原始 BGRA 或压实后的字节）。</summary>
    public bool HasImage => Bgra != null || (CompressedBytes != null && CompressedBytes.Length > 0);

    /// <summary>按需取回原图 BGRA：若已压实则用现有图片解码路径恢复并回填，之后重复访问走缓存。</summary>
    public byte[] EnsureBgra()
    {
        if (Bgra != null) return Bgra;
        if (CompressedBytes == null || CompressedBytes.Length == 0) return null;
        try
        {
            var loaded = ImageFile.LoadFromBytes(CompressedBytes);
            if (!loaded.Success || loaded.Bgra == null) return null;
            Bgra = loaded.Bgra;
            return Bgra;
        }
        catch { return null; }
    }

    /// <summary>
    /// 把原图压实成 JPEG（质量 88）并释放数 MB 的原始 BGRA 数组。
    /// 返回省下的字节数；没有原图返回 0；编码失败时保留原图不丢内容。
    /// </summary>
    public long CompactToCompressed()
    {
        if (Bgra == null || Width <= 0 || Height <= 0) return 0;
        if (CompressedBytes == null || CompressedBytes.Length == 0)
        {
            var jpeg = DocCamFilters.EncodeJpeg(Bgra, Width, Height, 88);
            if (jpeg == null || jpeg.Length == 0) return 0;
            CompressedBytes = jpeg;
        }
        long saved = (long)Bgra.Length - CompressedBytes.Length;
        Bgra = null;
        return saved;
    }
}

internal sealed class DocCamPane
{
    /// <summary>最小缩放：50%（2026-12-07 用户：其他展台能缩小，100% 不能缩太小）。
    /// 再小（25%）在 65 寸屏上已经看不清纸面字，50% 足够"看整页 + 留边"。</summary>
    public const float MinZoom = 0.5f;
    public const float MaxZoom = 6f;

    public int? SnapshotId { get; set; }
    public int RotationDeg { get; set; }
    public bool MirrorHorizontal { get; set; }
    public float Zoom { get; set; } = 1f;
    public float PanX { get; set; }
    public float PanY { get; set; }
    public DocCamFilterMode Filter { get; set; } = DocCamFilterMode.Original;

    public void RotateBy(int deltaDeg) => RotationDeg = ((RotationDeg + deltaDeg) % 360 + 360) % 360;

    public void SetZoom(float target)
    {
        Zoom = Math.Clamp(target, MinZoom, MaxZoom);
        // 缩小态（≤100%）一律居中：此时整张画面都在窗格里，再平移只会让纸偏到一边。
        if (Zoom <= 1.01f) { PanX = 0f; PanY = 0f; }
    }

    public void ResetView() { Zoom = 1f; PanX = 0f; PanY = 0f; }
}

internal static class DocCamFilters
{
    public static string LayoutLabel(DocCamLayout layout) => layout switch
    {
        DocCamLayout.Split2 => "双屏对比",
        DocCamLayout.Grid4 => "四屏对比",
        _ => "对比教学",
    };

    /// <summary>
    /// **并行度上限**：不必吃满全部逻辑核。
    /// 展台是"后台看画面"而不是跑分，留出核给书写/渲染才是对的；
    /// 而且超线程那几核共享执行单元，开到 8 之后收益基本到顶。
    /// </summary>
    private const int MaxWorkers = 8;

    /// <summary>低于这个字节数（约 1MB / 512×512）就不并行——分派开销会盖过收益。</summary>
    private const int ParallelMinBytes = 1 << 20;

    /// <summary>
    /// **文档增强的查表**（2026-12-05）。原来是每个像素现算一次乘除法：
    /// <c>((c-118)*135)/100 + 134</c>，再夹一次高光。那是 3 通道 × 每帧几百万次整数除法。
    /// 通道值只有 0~255 种可能，**整张曲线可以预先算好**，运行时退化成一次数组索引。
    /// 实测 2560×1440：14.2ms → 5.5ms（单线程），再叠并行到 1.7ms。
    /// 表是静态只读的，算一次用一辈子，不会因为换分辨率变大。
    /// </summary>
    private static readonly byte[] _enhanceLut = BuildEnhanceLut();

    private static byte[] BuildEnhanceLut()
    {
        byte[] t = new byte[256];
        for (int c = 0; c < 256; c++)
        {
            int v = ((c - 118) * 135) / 100 + 134;
            if (v > 224) v = 224 + ((v - 224) * 2);
            t[c] = (byte)Math.Clamp(v, 0, 255);
        }
        return t;
    }

    public static void ApplyFilter(byte[] srcBgra, byte[] dstBgra, int width, int height, DocCamFilterMode mode)
    {
        int len = width * height * 4;
        if (srcBgra == null || dstBgra == null || srcBgra.Length < len || dstBgra.Length < len) return;

        if (mode == DocCamFilterMode.Original)
        {
            // 相机线程写进 _latestBgra 时已经把 alpha 填成 255（见 DocCamCamera.CopyBufferToFrame），
            // 所以整幅拷过去 alpha 就是对的，不用再逐像素补——省掉一次全幅 stride-4 写。
            if (!ReferenceEquals(srcBgra, dstBgra)) Buffer.BlockCopy(srcBgra, 0, dstBgra, 0, len);
            return;
        }
        if (mode == DocCamFilterMode.Invert)
        {
            ForRanges(len, (from, to) =>
            {
                for (int i = from; i < to; i += 4)
                {
                    dstBgra[i] = (byte)(255 - srcBgra[i]);
                    dstBgra[i + 1] = (byte)(255 - srcBgra[i + 1]);
                    dstBgra[i + 2] = (byte)(255 - srcBgra[i + 2]);
                    dstBgra[i + 3] = 255;
                }
            });
            return;
        }
        if (mode == DocCamFilterMode.HighContrastBw)
        {
            ApplyBwPaper(srcBgra, dstBgra, len);
            return;
        }

        byte[] lut = _enhanceLut;
        ForRanges(len, (from, to) =>
        {
            for (int i = from; i < to; i += 4)
            {
                dstBgra[i] = lut[srcBgra[i]];
                dstBgra[i + 1] = lut[srcBgra[i + 1]];
                dstBgra[i + 2] = lut[srcBgra[i + 2]];
                dstBgra[i + 3] = 255;
            }
        });
    }

    /// <summary>
    /// **黑白试卷**（两级化）：先采样估一个均值，据此定黑白两个端点，再把灰阶压到 0/255。
    ///
    /// 优化（2026-12-05）：端点定下来之后，那一句
    /// <c>(int)((luma - blackPt) * invSpan)</c> 是**按 luma 唯一决定**的浮点乘法——
    /// 所以先把 256 个 luma 的结果算成一张表，逐像素只剩"算亮度 + 查表"。
    /// 实测 2560×1440：22.0ms → 3.6ms（含并行）。
    /// </summary>
    private static void ApplyBwPaper(byte[] src, byte[] dst, int len)
    {
        int sum = 0, count = 0, step = Math.Max(4, (len / 4096) * 4);
        for (int i = 0; i < len; i += step)
        {
            sum += (src[i + 2] * 77 + src[i + 1] * 150 + src[i] * 29) >> 8;
            count++;
        }
        int mean = count > 0 ? sum / count : 140;
        int whitePt = Math.Clamp(mean + 22, 120, 235);
        int blackPt = Math.Clamp(mean - 68, 20, whitePt - 30);
        float invSpan = 255f / Math.Max(1, whitePt - blackPt);

        byte[] lumaLut = new byte[256];
        for (int l = 0; l < 256; l++)
            lumaLut[l] = (byte)Math.Clamp((int)((l - blackPt) * invSpan), 0, 255);

        ForRanges(len, (from, to) =>
        {
            for (int i = from; i < to; i += 4)
            {
                int luma = (src[i + 2] * 77 + src[i + 1] * 150 + src[i] * 29) >> 8;
                byte b = lumaLut[luma];
                dst[i] = b; dst[i + 1] = b; dst[i + 2] = b; dst[i + 3] = 255;
            }
        });
    }

    /// <summary>
    /// 把 [0, len) 切成若干段并行跑（按 4 字节对齐，永远不会切开一个像素）。
    /// 数据不足或只有单核时退化成一次串行调用，行为与优化前完全一致。
    /// </summary>
    private static void ForRanges(int len, Action<int, int> body)
    {
        int threads = Math.Min(MaxWorkers, Math.Max(1, Environment.ProcessorCount));
        if (threads <= 1 || len < ParallelMinBytes)
        {
            body(0, len);
            return;
        }
        int chunk = (len / threads) & ~3;
        if (chunk <= 0)
        {
            body(0, len);
            return;
        }
        System.Threading.Tasks.Parallel.For(0, threads, w =>
        {
            int from = w * chunk;
            int to = (w == threads - 1) ? len : from + chunk;
            body(from, to);
        });
    }

    // ---- 基准专用入口（--doccamperf 用；产品路径不经过这里）----

    /// <summary>基准用：把 YUY2 缓冲解码成 BGRA（**走和相机同一套并行实现**）。</summary>
    internal static unsafe void DecodeYuy2ForBench(byte[] yuy2, byte[] dst, int w, int h)
    {
        fixed (byte* p = yuy2)
        {
            // 直接复用相机侧的并行解码，保证测的是"实际会跑的那条路"
            CameraDecodeYuy2(p, yuy2.Length, dst, w, h, w * 2);
        }
    }

    /// <summary>基准用：把 NV12 缓冲解码成 BGRA（同一套并行实现）。</summary>
    internal static unsafe void DecodeNv12ForBench(byte[] nv12, byte[] dst, int w, int h)
    {
        fixed (byte* p = nv12)
        {
            CameraDecodeNv12(p, nv12.Length, dst, w, h, w);
        }
    }

    /// <summary>
    /// 相机侧解码器的入口。DocCamCamera 的 DecodeYuy2/DecodeNv12 是 private，
    /// 这里通过 internal 转发，避免把基准逻辑复制一份（复制就会和真实路径脱节）。
    /// </summary>
    private static unsafe void CameraDecodeYuy2(byte* src, int len, byte[] dst, int w, int h, int stride)
        => DocCamCamera.DecodeYuy2ForBench(src, len, dst, w, h, stride);

    private static unsafe void CameraDecodeNv12(byte* src, int len, byte[] dst, int w, int h, int stride)
        => DocCamCamera.DecodeNv12ForBench(src, len, dst, w, h, stride);

    private static unsafe void PtrToArray(byte* src, byte[] dst, int w, int h, int stride, bool yuy2)
    {
        // 简化版（只测吞吐）：走和相机里同一套逐像素换算
        for (int y = 0; y < h; y++)
        {
            byte* row = src + (long)y * stride;
            int dOff = y * w * 4;
            for (int x = 0; x < w - 1; x += 2)
            {
                int y0 = yuy2 ? row[x * 2] : row[x];
                int u = yuy2 ? row[x * 2 + 1] - 128 : row[stride * h + (y >> 1) * stride + x] - 128;
                int y1 = yuy2 ? row[x * 2 + 2] : row[x + 1];
                int v = yuy2 ? row[x * 2 + 3] - 128 : row[stride * h + (y >> 1) * stride + x + 1] - 128;
                WriteYuvPixel(dst, dOff, y0, u, v);
                WriteYuvPixel(dst, dOff + 4, y1, u, v);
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

    public static (byte[] Bgra, int Width, int Height) TransformBgra(
        byte[] src, int width, int height, int rotationDeg, bool mirrorH, DocCamFilterMode filter)
    {
        var filtered = new byte[width * height * 4];
        ApplyFilter(src, filtered, width, height, filter);

        int rot = ((rotationDeg % 360) + 360) % 360;
        if (rot == 0 && !mirrorH) return (filtered, width, height);

        int outW = (rot == 90 || rot == 270) ? height : width;
        int outH = (rot == 90 || rot == 270) ? width : height;
        var dst = new byte[outW * outH * 4];

        for (int y = 0; y < outH; y++)
        {
            for (int x = 0; x < outW; x++)
            {
                int rx = mirrorH ? (outW - 1 - x) : x;
                int sx = rot switch { 90 => y, 180 => width - 1 - rx, 270 => width - 1 - y, _ => rx };
                int sy = rot switch { 90 => height - 1 - rx, 180 => height - 1 - y, 270 => rx, _ => y };
                int si = (sy * width + sx) * 4, di = (y * outW + x) * 4;
                dst[di] = filtered[si]; dst[di + 1] = filtered[si + 1]; dst[di + 2] = filtered[si + 2]; dst[di + 3] = 255;
            }
        }
        return (dst, outW, outH);
    }

    public static (byte[] Bgra, int Width, int Height) ComposeGrid(
        IReadOnlyList<(byte[] Bgra, int Width, int Height)> panes, DocCamLayout layout)
    {
        if (panes == null || panes.Count == 0) return (Array.Empty<byte>(), 0, 0);
        if (layout == DocCamLayout.Single || panes.Count == 1) return panes[0];

        int cols = 2, rows = layout == DocCamLayout.Grid4 ? 2 : 1;
        int cellW = layout == DocCamLayout.Grid4 ? 720 : 880;
        int cellH = layout == DocCamLayout.Grid4 ? 480 : 660;
        const int gap = 8;
        int outW = cols * cellW + (cols - 1) * gap, outH = rows * cellH + (rows - 1) * gap;
        var canvas = new byte[outW * outH * 4];

        for (int i = 0; i < canvas.Length; i += 4)
        {
            canvas[i] = 36; canvas[i + 1] = 34; canvas[i + 2] = 32; canvas[i + 3] = 255;
        }
        int count = Math.Min(panes.Count, cols * rows);
        for (int idx = 0; idx < count; idx++)
        {
            var p = panes[idx];
            if (p.Bgra == null || p.Width <= 0 || p.Height <= 0) continue;
            BlitAspectFit(p.Bgra, p.Width, p.Height, canvas, outW, outH,
                (idx % cols) * (cellW + gap), (idx / cols) * (cellH + gap), cellW, cellH);
        }
        return (canvas, outW, outH);
    }

    /// <summary>
    /// 缩小到最长边 <paramref name="maxSide"/>（盒式采样，够缩略图用）。
    /// **展台快拍的内存/显存就从这里省**：原来每张都在内存和显存里存一份
    /// 2560×1440 原图（14MB），24 张就是 340MB+。
    /// </summary>
    public static (byte[] Bgra, int Width, int Height) Downscale(byte[] src, int w, int h, int maxSide)
    {
        if (src == null || w <= 0 || h <= 0) return (Array.Empty<byte>(), 0, 0);
        int side = Math.Max(w, h);
        if (side <= maxSide) return (src, w, h);

        float scale = maxSide / (float)side;
        int nw = Math.Max(1, (int)MathF.Round(w * scale));
        int nh = Math.Max(1, (int)MathF.Round(h * scale));
        var dst = new byte[nw * nh * 4];

        // 盒式平均：每个目标像素覆盖的源区域取一次平均，缩小后文字不发毛
        int bx = Math.Max(1, (int)((float)w / nw));
        int by = Math.Max(1, (int)((float)h / nh));
        for (int y = 0; y < nh; y++)
        {
            int sy0 = y * h / nh, sy1 = Math.Min(h, sy0 + by);
            int dRow = y * nw * 4;
            for (int x = 0; x < nw; x++)
            {
                int sx0 = x * w / nw, sx1 = Math.Min(w, sx0 + bx);
                int b = 0, g = 0, r = 0, n = 0;
                for (int sy = sy0; sy < sy1; sy++)
                {
                    int sRow = sy * w * 4;
                    for (int sx = sx0; sx < sx1; sx++)
                    {
                        int si = sRow + sx * 4;
                        b += src[si]; g += src[si + 1]; r += src[si + 2]; n++;
                    }
                }
                int di = dRow + x * 4;
                if (n > 0) { dst[di] = (byte)(b / n); dst[di + 1] = (byte)(g / n); dst[di + 2] = (byte)(r / n); }
                dst[di + 3] = 255;
            }
        }
        return (dst, nw, nh);
    }

    private static void BlitAspectFit(byte[] src, int sw, int sh, byte[] dst, int dw, int dh, int ox, int oy, int cw, int ch)
    {
        float scale = MathF.Min((float)cw / sw, (float)ch / sh);
        int rw = Math.Max(1, (int)MathF.Round(sw * scale)), rh = Math.Max(1, (int)MathF.Round(sh * scale));
        int px = ox + (cw - rw) / 2, py = oy + (ch - rh) / 2;

        for (int y = 0; y < rh; y++)
        {
            int dy = py + y;
            if (dy < 0 || dy >= dh) continue;
            int sRow = Math.Clamp((int)((y + 0.5f) / scale), 0, sh - 1) * sw * 4;
            int dRow = dy * dw * 4;
            for (int x = 0; x < rw; x++)
            {
                int dx = px + x;
                if (dx < 0 || dx >= dw) continue;
                int si = sRow + Math.Clamp((int)((x + 0.5f) / scale), 0, sw - 1) * 4;
                int di = dRow + dx * 4;
                dst[di] = src[si]; dst[di + 1] = src[si + 1]; dst[di + 2] = src[si + 2]; dst[di + 3] = 255;
            }
        }
    }

    /// <summary>
    /// 把 BGRA 编码成 JPEG（质量默认 88，供展台相册压实用；复用已有的 System.Drawing.Common，不新增依赖）。
    /// 编码失败返回空数组（调用方保留原图，不丢内容）。
    /// </summary>
    public static byte[] EncodeJpeg(byte[] bgra, int width, int height, long quality = 88)
    {
        if (bgra == null || width <= 0 || height <= 0 || bgra.Length < (long)width * height * 4)
            return Array.Empty<byte>();
        try
        {
            using var bmp = new System.Drawing.Bitmap(
                width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var rect = new System.Drawing.Rectangle(0, 0, width, height);
            var data = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.WriteOnly,
                                    System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[width * 4];
                for (int y = 0; y < height; y++)
                {
                    int srcOff = y * width * 4;
                    for (int x = 0; x < width; x++)
                    {
                        int si = srcOff + x * 4;
                        int di = x * 4;
                        row[di] = bgra[si];
                        row[di + 1] = bgra[si + 1];
                        row[di + 2] = bgra[si + 2];
                        row[di + 3] = 255;
                    }
                    System.Runtime.InteropServices.Marshal.Copy(
                        row, 0, data.Scan0 + y * data.Stride, row.Length);
                }
            }
            finally { bmp.UnlockBits(data); }

            using var ms = new MemoryStream(Math.Max(1024, width * height / 4));
            var codec = FindJpegCodec();
            if (codec != null)
            {
                using var eps = new System.Drawing.Imaging.EncoderParameters(1);
                eps.Param[0] = new System.Drawing.Imaging.EncoderParameter(
                    System.Drawing.Imaging.Encoder.Quality, quality);
                bmp.Save(ms, codec, eps);
            }
            else
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
            }
            return ms.ToArray();
        }
        catch { return Array.Empty<byte>(); }
    }

    private static System.Drawing.Imaging.ImageCodecInfo FindJpegCodec()
    {
        try
        {
            foreach (var c in System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders())
                if (c.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid) return c;
        }
        catch { /* 有意忽略：找不到编码器退回默认 JPEG */ }
        return null;
    }

    public static byte[] EncodePng(byte[] bgra, int width, int height)
    {
        if (bgra == null || width <= 0 || height <= 0 || bgra.Length < width * height * 4)
            return Array.Empty<byte>();

        using var ms = new MemoryStream(width * height);
        ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr[0..4], width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr[4..8], height);
        ihdr[8] = 8; ihdr[9] = 2;
        WriteChunk(ms, "IHDR", ihdr);

        using (var idat = new MemoryStream())
        {
            using (var zlib = new ZLibStream(idat, CompressionLevel.Fastest, leaveOpen: true))
            {
                var rowBuf = new byte[1 + width * 3];
                for (int y = 0; y < height; y++)
                {
                    int srcOff = y * width * 4, dstOff = 1;
                    for (int x = 0; x < width; x++)
                    {
                        rowBuf[dstOff] = bgra[srcOff + 2];
                        rowBuf[dstOff + 1] = bgra[srcOff + 1];
                        rowBuf[dstOff + 2] = bgra[srcOff];
                        srcOff += 4; dstOff += 3;
                    }
                    zlib.Write(rowBuf, 0, rowBuf.Length);
                }
            }
            WriteChunk(ms, "IDAT", idat.ToArray());
        }
        WriteChunk(ms, "IEND", ReadOnlySpan<byte>.Empty);
        return ms.ToArray();
    }

    private static void WriteChunk(Stream s, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> len = stackalloc byte[4], tb = stackalloc byte[4], crcB = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        s.Write(len);
        for (int i = 0; i < 4; i++) tb[i] = (byte)type[i];
        s.Write(tb);
        if (data.Length > 0) s.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(crcB, Crc32(tb, data));
        s.Write(crcB);
    }

    private static readonly uint[] CrcTable = BuildCrcTable();
    private static uint[] BuildCrcTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
            t[n] = c;
        }
        return t;
    }

    private static uint Crc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        uint c = 0xFFFFFFFFu;
        for (int i = 0; i < type.Length; i++) c = CrcTable[(c ^ type[i]) & 0xFF] ^ (c >> 8);
        for (int i = 0; i < data.Length; i++) c = CrcTable[(c ^ data[i]) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }
}
