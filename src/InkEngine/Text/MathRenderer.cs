// [职责] 公式渲染桥接：主程序剥离 SkiaSharp/CSharpMath 后经 IPC 委托 InkPlugin.Ai 渲染公式位图（ADR-006）。

using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Vortice.Mathematics;

namespace InkEngine;

internal static class MathRenderer
{
    private const int MaxCache = 128;
    private static readonly ConcurrentDictionary<string, RenderedImage> s_imgCache = new();

    internal sealed class Rendered
    {
        public byte[] Png;
        public int Width;
        public int Height;
        public float Scale;
        public float LogicalWidth => Width / MathF.Max(0.5f, Scale);
        public float LogicalHeight => Height / MathF.Max(0.5f, Scale);
    }

    internal sealed class RenderedImage
    {
        public ImageData Image;
        public float Scale;
        public float Ascent;
        public float Descent;
        public float LogicalWidth => Image == null ? 0f : Image.Width / MathF.Max(0.5f, Scale);
        public float LogicalHeight => Image == null ? 0f : Image.Height / MathF.Max(0.5f, Scale);
        public float LogicalAscent => Ascent / MathF.Max(0.5f, Scale);
        public float LogicalDescent => Descent / MathF.Max(0.5f, Scale);
    }

    internal static int CacheCount => s_imgCache.Count;

    public static Rendered RenderPng(string latex, float fontSizePx, Color4 color, float scale = 2f)
    {
        if (string.IsNullOrWhiteSpace(latex)) return null;
        uint argb = ToArgb(color);
        if (!PluginHost.Shared.TryRenderAiFormulaPng(latex, fontSizePx, argb, scale, out byte[] png, out int w, out int h))
            return null;
        return new Rendered
        {
            Png = png,
            Width = w,
            Height = h,
            Scale = Math.Clamp(scale, 1f, 4f),
        };
    }

    public static RenderedImage RenderImage(string latex, float fontSizePx, Color4 color, float scale = 2f)
    {
        if (string.IsNullOrWhiteSpace(latex)) return null;
        uint argb = ToArgb(color);
        float sc = Math.Clamp(scale, 1f, 4f);
        string key = $"{latex.Trim()}|{fontSizePx:F1}|{argb:X8}|{sc:F2}";
        if (s_imgCache.TryGetValue(key, out var cached)) return cached;

        var r = RenderPng(latex, fontSizePx, color, sc);
        if (r?.Png == null) return null;

        var img = DecodePngToImageData(r.Png);
        if (img == null) return null;

        var res = new RenderedImage
        {
            Image = img,
            Scale = sc,
            Ascent = img.Height * 0.78f,
            Descent = img.Height * 0.22f,
        };
        if (s_imgCache.Count >= MaxCache) s_imgCache.Clear();
        s_imgCache[key] = res;
        return res;
    }

    private static uint ToArgb(Color4 c)
    {
        uint a = (uint)Math.Clamp((int)MathF.Round(c.A * 255f), 0, 255);
        uint r = (uint)Math.Clamp((int)MathF.Round(c.R * 255f), 0, 255);
        uint g = (uint)Math.Clamp((int)MathF.Round(c.G * 255f), 0, 255);
        uint b = (uint)Math.Clamp((int)MathF.Round(c.B * 255f), 0, 255);
        return (a << 24) | (r << 16) | (g << 8) | b;
    }

    private static ImageData DecodePngToImageData(byte[] png)
    {
        try
        {
            using var ms = new MemoryStream(png);
            using var src = new Bitmap(ms);
            int w = src.Width;
            int h = src.Height;
            if (w <= 0 || h <= 0) return null;

            using var dst = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(dst))
            {
                g.Clear(System.Drawing.Color.Transparent);
                g.DrawImage(src, 0, 0, w, h);
            }
            var rect = new Rectangle(0, 0, w, h);
            var bd = dst.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                byte[] bgra = new byte[w * h * 4];
                int rowBytes = w * 4;
                for (int y = 0; y < h; y++)
                    Marshal.Copy(IntPtr.Add(bd.Scan0, y * bd.Stride), bgra, y * rowBytes, rowBytes);
                return ImageData.AdoptPremultiplied(w, h, bgra);
            }
            finally { dst.UnlockBits(bd); }
        }
        catch { return null; }
    }

    internal static int RenderCorpus(string file, out int total)
    {
        total = 0;
        return 0;
    }

    internal static int RenderSamples(string dir, out int total)
    {
        total = 0;
        return 0;
    }
}
