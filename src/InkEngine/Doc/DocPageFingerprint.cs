// [职责] PDF 页级视觉指纹：裁掉页眉页脚与白边后算双 64bit dHash，用于跨改版页面对齐。
// [测试] --unittest DocPageSync

using System.Numerics;

namespace InkEngine;

/// <summary>一页的视觉指纹（横向/纵向 dHash + 空页标记 + 页面宽高比）。</summary>
internal readonly struct DocPageFp
{
    public readonly ulong HashH;
    public readonly ulong HashV;
    public readonly bool IsBlank;
    public readonly float AspectRatio;

    public DocPageFp(ulong hashH, ulong hashV, bool isBlank, float aspectRatio)
    {
        HashH = hashH;
        HashV = hashV;
        IsBlank = isBlank;
        AspectRatio = aspectRatio > 0.01f ? aspectRatio : 1f;
    }

    public static DocPageFp Blank(float aspectRatio = 1f)
        => new(0UL, 0UL, true, aspectRatio);
}

internal static class DocPageFingerprint
{
    // 裁掉页眉/页脚（纵向 8%–92%）与左右白边（横向 4%–96%）。
    // 底部页码 1/2/3 顺延到 2/3/4 不会影响页面主体指纹。
    private const float CropLeft = 0.04f, CropRight = 0.96f;
    private const float CropTop = 0.08f, CropBottom = 0.92f;
    private const float BlankStdThreshold = 3.0f;

    /// <summary>从任意 BGRA 缓冲计算页指纹（白底、非预乘均可）。</summary>
    public static DocPageFp ComputeFromBgra(ReadOnlySpan<byte> bgra, int w, int h,
                                            float pdfW, float pdfH)
    {
        float aspect = pdfH > 0.5f ? pdfW / pdfH : 1f;
        if (w < 2 || h < 2 || bgra.Length < (long)w * h * 4) return DocPageFp.Blank(aspect);

        int x0 = Math.Clamp((int)MathF.Round(w * CropLeft), 0, w - 1);
        int x1 = Math.Clamp((int)MathF.Round(w * CropRight), x0 + 1, w);
        int y0 = Math.Clamp((int)MathF.Round(h * CropTop), 0, h - 1);
        int y1 = Math.Clamp((int)MathF.Round(h * CropBottom), y0 + 1, h);
        if (x1 - x0 < 2 || y1 - y0 < 2) return DocPageFp.Blank(aspect);

        var gridH = new float[9 * 8];
        SampleGrid(bgra, w, x0, x1, y0, y1, 9, 8, gridH);
        var gridV = new float[8 * 9];
        SampleGrid(bgra, w, x0, x1, y0, y1, 8, 9, gridV);

        float std = CropStdDev(bgra, w, x0, x1, y0, y1);
        bool blank = std < BlankStdThreshold;

        ulong hashH = 0, hashV = 0;
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                int bit = y * 8 + x;
                if (gridH[y * 9 + x] > gridH[y * 9 + x + 1]) hashH |= 1UL << bit;
                if (gridV[y * 8 + x] > gridV[(y + 1) * 8 + x]) hashV |= 1UL << bit;
            }
        return new DocPageFp(hashH, hashV, blank, aspect);
    }

    /// <summary>把裁剪区盒式下采样成 cols×rows 灰度网格，存进 dst。</summary>
    private static void SampleGrid(ReadOnlySpan<byte> bgra, int w, int x0, int x1,
                                   int y0, int y1, int cols, int rows, float[] dst)
    {
        int cw = x1 - x0, ch = y1 - y0;
        for (int cy = 0; cy < rows; cy++)
        {
            int py0 = y0 + (int)MathF.Floor(ch * (float)cy / rows);
            int py1 = y0 + (int)MathF.Ceiling(ch * (float)(cy + 1) / rows);
            if (py1 <= py0) py1 = py0 + 1;
            if (py1 > y1) py1 = y1;
            for (int cx = 0; cx < cols; cx++)
            {
                int px0 = x0 + (int)MathF.Floor(cw * (float)cx / cols);
                int px1 = x0 + (int)MathF.Ceiling(cw * (float)(cx + 1) / cols);
                if (px1 <= px0) px1 = px0 + 1;
                if (px1 > x1) px1 = x1;
                double sum = 0;
                int n = 0;
                for (int y = py0; y < py1; y++)
                {
                    int row = y * w;
                    for (int x = px0; x < px1; x++)
                    {
                        int idx = (row + x) * 4;
                        sum += 0.114 * bgra[idx] + 0.587 * bgra[idx + 1] + 0.299 * bgra[idx + 2];
                        n++;
                    }
                }
                dst[cy * cols + cx] = n > 0 ? (float)(sum / n) : 0f;
            }
        }
    }

    private static float CropStdDev(ReadOnlySpan<byte> bgra, int w, int x0, int x1, int y0, int y1)
    {
        double sum = 0, sumSq = 0;
        long n = 0;
        for (int y = y0; y < y1; y++)
        {
            int row = y * w;
            for (int x = x0; x < x1; x++)
            {
                int idx = (row + x) * 4;
                double g = 0.114 * bgra[idx] + 0.587 * bgra[idx + 1] + 0.299 * bgra[idx + 2];
                sum += g;
                sumSq += g * g;
                n++;
            }
        }
        if (n == 0) return 0f;
        double mean = sum / n;
        double var = Math.Max(0.0, sumSq / n - mean * mean);
        return (float)Math.Sqrt(var);
    }

    /// <summary>提取一份 PDF 的页指纹（每页极小尺寸渲染，最长边 64px；>200 页降为 32px）。默认全部页，可用 maxPages 限制页数。</summary>
    public static List<DocPageFp> ComputeForPdf(PdfiumDoc doc, int maxPages = int.MaxValue)
    {
        var list = new List<DocPageFp>();
        if (doc == null || doc.PageCount <= 0) return list;
        int target = doc.PageCount > 200 ? 32 : 64;
        int limit = Math.Min(doc.PageCount, Math.Max(0, maxPages));
        for (int i = 0; i < limit; i++)
        {
            var (pw, ph) = doc.Size(i);
            float aspect = ph > 0.5f ? pw / ph : 1f;
            int rw, rh;
            if (pw >= ph)
            {
                rw = target;
                rh = Math.Max(1, (int)MathF.Round(target * ph / MathF.Max(0.5f, pw)));
            }
            else
            {
                rh = target;
                rw = Math.Max(1, (int)MathF.Round(target * pw / MathF.Max(0.5f, ph)));
            }
            byte[] bgra = doc.RenderPage(i, rw, rh);
            if (bgra == null || bgra.Length < rw * rh * 4)
            {
                list.Add(DocPageFp.Blank(aspect));
                continue;
            }
            list.Add(ComputeFromBgra(bgra, rw, rh, pw, ph));
        }
        return list;
    }

    /// <summary>两页视觉相似度 0..1；空页只和空页匹配，宽高比差 >25% 重罚。</summary>
    public static float Similarity(in DocPageFp a, in DocPageFp b)
    {
        if (a.IsBlank && b.IsBlank) return 0.95f;
        if (a.IsBlank || b.IsBlank) return 0f;
        int diff = BitOperations.PopCount(a.HashH ^ b.HashH)
                 + BitOperations.PopCount(a.HashV ^ b.HashV);
        float sim = 1f - diff / 128f;
        float maxAspect = MathF.Max(a.AspectRatio, b.AspectRatio);
        if (maxAspect > 0.01f
            && MathF.Abs(a.AspectRatio - b.AspectRatio) / maxAspect > 0.25f)
            sim *= 0.4f;
        return Math.Clamp(sim, 0f, 1f);
    }
}
