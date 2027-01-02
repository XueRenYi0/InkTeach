// [职责] PDF 页对齐算法（保序 LCS + 调序恢复 + 相邻锚点救援）与旧笔画仿射重映射、孤儿页收集。
// [测试] --unittest DocPageSync

using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>旧页面信息：下标、指纹、当时画布矩形、该页笔画数。</summary>
internal sealed class OldPageInfo
{
    public int Index;
    public DocPageFp Fp;
    public RectF Rect;
    public int StrokeCount;
}

/// <summary>新页面信息：下标、指纹、当前画布矩形。</summary>
internal sealed class NewPageInfo
{
    public int Index;
    public DocPageFp Fp;
    public RectF Rect;
}

internal enum DocPageMatchKind
{
    /// <summary>阶段 1 保序匹配（含精确命中与中等相似改版）。</summary>
    Ordered,
    /// <summary>阶段 2 调序/交换页面恢复。</summary>
    Reordered,
    /// <summary>阶段 3 相邻锚点夹逼救援（单页改了大半段）。</summary>
    Modified,
}

internal readonly struct DocPageMatch
{
    public readonly int OldIndex;
    public readonly int NewIndex;
    public readonly float Similarity;
    public readonly DocPageMatchKind Kind;

    public DocPageMatch(int oldIndex, int newIndex, float similarity, DocPageMatchKind kind)
    {
        OldIndex = oldIndex;
        NewIndex = newIndex;
        Similarity = similarity;
        Kind = kind;
    }
}

internal sealed class DocPageAlignResult
{
    public bool IsSameDocument;
    public readonly List<DocPageMatch> Matches = new();
    public readonly List<int> OrphanOldPages = new();
    public readonly List<int> InsertedNewPages = new();
    public readonly List<int> ModifiedNewPages = new();
    public bool NeedsRemap;
}

/// <summary>未归属旧板书（孤儿页）：原页码（1 起）、原页矩形、该页笔画。</summary>
internal sealed class OrphanPageBundle
{
    public int OldPageNumber;
    public RectF OldRect;
    public readonly List<Stroke> Strokes = new();
}

internal sealed class DocPageRemapResult
{
    public readonly List<Stroke> MappedStrokes = new();
    public readonly List<OrphanPageBundle> Orphans = new();
}

internal static class DocPageAligner
{
    public const float HighSim = 0.85f;
    public const float MedSim = 0.72f;
    public const float ReorderSim = 0.88f;
    public const float RescueSim = 0.56f;

    public static DocPageAlignResult Align(IReadOnlyList<OldPageInfo> oldPages,
                                           IReadOnlyList<NewPageInfo> newPages,
                                           bool exactPdfIdMatch = false)
    {
        var result = new DocPageAlignResult();
        int n = oldPages?.Count ?? 0;
        int m = newPages?.Count ?? 0;
        if (n == 0 || m == 0)
        {
            result.NeedsRemap = true;
            return result;
        }
        var mapOld = new int[n];
        var mapNew = new int[m];
        for (int i = 0; i < n; i++) mapOld[i] = -1;
        for (int j = 0; j < m; j++) mapNew[j] = -1;

        var kinds = new Dictionary<int, DocPageMatchKind>();
        RunOrderedLcs(oldPages, newPages, mapOld, mapNew, kinds);
        Stage2Reordered(oldPages, newPages, mapOld, mapNew, kinds);
        Stage3Rescue(oldPages, newPages, mapOld, mapNew, kinds);

        int matched = 0;
        for (int oi = 0; oi < n; oi++)
        {
            int ni = mapOld[oi];
            if (ni < 0)
            {
                if (oldPages[oi].StrokeCount > 0) result.OrphanOldPages.Add(oi);
                continue;
            }
            matched++;
            float sim = DocPageFingerprint.Similarity(oldPages[oi].Fp, newPages[ni].Fp);
            var kind = kinds.TryGetValue(oi, out var k) ? k : DocPageMatchKind.Ordered;
            result.Matches.Add(new DocPageMatch(oi, ni, sim, kind));
            if (kind == DocPageMatchKind.Modified || (kind == DocPageMatchKind.Ordered && sim < HighSim))
                result.ModifiedNewPages.Add(ni);
        }
        for (int nj = 0; nj < m; nj++)
            if (mapNew[nj] < 0) result.InsertedNewPages.Add(nj);

        result.IsSameDocument = matched > 0 && (n == 1 && m == 1
            ? matched == 1
            : matched >= Math.Max(1, (int)Math.Ceiling(Math.Min(n, m) * 0.30f))
              || (exactPdfIdMatch && matched >= 1));

        bool remap = n != m;
        if (!remap)
        {
            for (int oi = 0; oi < n; oi++)
            {
                int ni = mapOld[oi];
                if (ni < 0 || ni != oi || !RectNearlyEqual(oldPages[oi].Rect, newPages[ni].Rect))
                {
                    remap = true;
                    break;
                }
            }
        }
        result.NeedsRemap = remap;
        return result;
    }

    private static void RunOrderedLcs(IReadOnlyList<OldPageInfo> oldPages,
                                      IReadOnlyList<NewPageInfo> newPages,
                                      int[] mapOld, int[] mapNew,
                                      Dictionary<int, DocPageMatchKind> kinds)
    {
        int n = oldPages.Count, m = newPages.Count;
        var dp = new float[n + 1, m + 1];
        for (int i = n - 1; i >= 0; i--)
            for (int j = m - 1; j >= 0; j--)
            {
                float best = MathF.Max(dp[i + 1, j], dp[i, j + 1]);
                float w = Stage1Weight(oldPages[i].Fp, newPages[j].Fp);
                if (w > 0f) best = MathF.Max(best, w + dp[i + 1, j + 1]);
                dp[i, j] = best;
            }

        int oi = 0, nj = 0;
        while (oi < n && nj < m)
        {
            float w = Stage1Weight(oldPages[oi].Fp, newPages[nj].Fp);
            if (w > 0f && w + dp[oi + 1, nj + 1] >= dp[oi, nj] - 1e-5f)
            {
                mapOld[oi] = nj;
                mapNew[nj] = oi;
                kinds[oi] = DocPageMatchKind.Ordered;
                oi++;
                nj++;
            }
            else if (dp[oi + 1, nj] >= dp[oi, nj + 1])
            {
                oi++;
            }
            else
            {
                nj++;
            }
        }
    }

    private static float Stage1Weight(in DocPageFp oldFp, in DocPageFp newFp)
    {
        float sim = DocPageFingerprint.Similarity(oldFp, newFp);
        if (sim >= HighSim) return sim + 0.05f;
        if (sim >= MedSim) return sim * 0.85f;
        return 0f;
    }

    private static void Stage2Reordered(IReadOnlyList<OldPageInfo> oldPages,
                                        IReadOnlyList<NewPageInfo> newPages,
                                        int[] mapOld, int[] mapNew,
                                        Dictionary<int, DocPageMatchKind> kinds)
    {
        var candidates = new List<(float Sim, int Old, int New)>();
        for (int oi = 0; oi < oldPages.Count; oi++)
        {
            if (mapOld[oi] >= 0 || oldPages[oi].Fp.IsBlank) continue;
            for (int nj = 0; nj < newPages.Count; nj++)
            {
                if (mapNew[nj] >= 0 || newPages[nj].Fp.IsBlank) continue;
                if (!AspectCompatible(oldPages[oi].Fp, newPages[nj].Fp)) continue;
                float sim = DocPageFingerprint.Similarity(oldPages[oi].Fp, newPages[nj].Fp);
                if (sim >= ReorderSim) candidates.Add((sim, oi, nj));
            }
        }
        candidates.Sort((a, b) =>
        {
            int c = b.Sim.CompareTo(a.Sim);
            if (c != 0) return c;
            c = a.Old.CompareTo(b.Old);
            return c != 0 ? c : a.New.CompareTo(b.New);
        });
        foreach (var (_, oi, nj) in candidates)
        {
            if (mapOld[oi] >= 0 || mapNew[nj] >= 0) continue;
            mapOld[oi] = nj;
            mapNew[nj] = oi;
            kinds[oi] = DocPageMatchKind.Reordered;
        }
    }

    private static void Stage3Rescue(IReadOnlyList<OldPageInfo> oldPages,
                                     IReadOnlyList<NewPageInfo> newPages,
                                     int[] mapOld, int[] mapNew,
                                     Dictionary<int, DocPageMatchKind> kinds)
    {
        int n = oldPages.Count, m = newPages.Count;
        for (int oi = 0; oi < n; oi++)
        {
            if (mapOld[oi] >= 0) continue;
            int nj = -1;
            if (oi > 0 && oi < n - 1 && mapOld[oi - 1] >= 0 && mapOld[oi + 1] >= 0
                && mapOld[oi + 1] == mapOld[oi - 1] + 2)
                nj = mapOld[oi - 1] + 1;
            else if (n == m && n >= 2)
            {
                if (oi == 0 && mapOld[1] == 1) nj = 0;
                else if (oi == n - 1 && mapOld[n - 2] == m - 2) nj = n - 1;
            }
            if (nj < 0 || nj >= m || mapNew[nj] >= 0) continue;
            if (!AspectCompatible(oldPages[oi].Fp, newPages[nj].Fp)) continue;
            float sim = DocPageFingerprint.Similarity(oldPages[oi].Fp, newPages[nj].Fp);
            if (sim < RescueSim) continue;
            mapOld[oi] = nj;
            mapNew[nj] = oi;
            kinds[oi] = DocPageMatchKind.Modified;
        }
    }

    private static bool AspectCompatible(in DocPageFp a, in DocPageFp b)
    {
        float max = MathF.Max(a.AspectRatio, b.AspectRatio);
        return max <= 0.01f || MathF.Abs(a.AspectRatio - b.AspectRatio) / max <= 0.25f;
    }

    public static bool RectNearlyEqual(in RectF a, in RectF b)
        => MathF.Abs(a.MinX - b.MinX) <= 0.5f && MathF.Abs(a.MinY - b.MinY) <= 0.5f
        && MathF.Abs(a.MaxX - b.MaxX) <= 0.5f && MathF.Abs(a.MaxY - b.MaxY) <= 0.5f;

    /// <summary>
    /// 把旧笔画按“相交面积最大”分给旧页，再按匹配仿射映射到新页；未匹配页的笔画收进孤儿页。
    /// 旧/新页矩形几乎全等时直接保留原笔画对象（零改动）。
    /// </summary>
    public static DocPageRemapResult RemapStrokes(IReadOnlyList<OldPageInfo> oldPages,
                                                  IReadOnlyList<NewPageInfo> newPages,
                                                  DocPageAlignResult align,
                                                  IReadOnlyList<Stroke> oldStrokes)
    {
        var result = new DocPageRemapResult();
        if (oldPages == null || oldPages.Count == 0 || oldStrokes == null) return result;
        var perOld = AssignStrokesToOldPages(oldPages, oldStrokes);
        var matchByOld = new Dictionary<int, DocPageMatch>();
        if (align?.Matches != null)
            foreach (var m in align.Matches) matchByOld[m.OldIndex] = m;

        for (int oi = 0; oi < oldPages.Count; oi++)
        {
            var strokes = perOld[oi];
            if (strokes == null || strokes.Count == 0) continue;
            if (matchByOld.TryGetValue(oi, out var match)
                && match.NewIndex >= 0 && match.NewIndex < newPages.Count)
            {
                var oldRect = oldPages[oi].Rect;
                var newRect = newPages[match.NewIndex].Rect;
                if (RectNearlyEqual(oldRect, newRect))
                {
                    result.MappedStrokes.AddRange(strokes);
                    continue;
                }
                var map = BuildPageMap(oldRect, newRect);
                foreach (var s in strokes)
                {
                    if (s == null) continue;
                    var c = s.Clone();
                    c.Transform = c.Transform * map;
                    result.MappedStrokes.Add(c);
                }
                continue;
            }
            var bundle = new OrphanPageBundle
            {
                OldPageNumber = oi + 1,
                OldRect = oldPages[oi].Rect,
            };
            bundle.Strokes.AddRange(strokes);
            result.Orphans.Add(bundle);
        }
        return result;
    }

    /// <summary>按同一套归属规则统计每页笔画数（写 pages.meta 用）。</summary>
    public static int[] CountStrokesPerPage(IReadOnlyList<RectF> rects, IReadOnlyList<Stroke> strokes)
    {
        int n = rects?.Count ?? 0;
        var counts = new int[n];
        if (n == 0 || strokes == null || strokes.Count == 0) return counts;
        var temp = new OldPageInfo[n];
        for (int i = 0; i < n; i++)
            temp[i] = new OldPageInfo { Index = i, Rect = rects[i] };
        var perOld = AssignStrokesToOldPages(temp, strokes);
        for (int i = 0; i < n; i++) counts[i] = perOld[i]?.Count ?? 0;
        return counts;
    }

    private static List<Stroke>[] AssignStrokesToOldPages(IReadOnlyList<OldPageInfo> oldPages,
                                                          IReadOnlyList<Stroke> strokes)
    {
        var perOld = new List<Stroke>[oldPages.Count];
        foreach (var s in strokes)
        {
            if (s == null) continue;
            var b = s.WorldBounds;
            if (b.IsEmpty) b = s.PaddedBounds;
            if (b.IsEmpty) continue;
            int best = -1;
            float bestArea = 0f;
            for (int i = 0; i < oldPages.Count; i++)
            {
                var r = oldPages[i].Rect;
                float ix = MathF.Min(b.MaxX, r.MaxX) - MathF.Max(b.MinX, r.MinX);
                float iy = MathF.Min(b.MaxY, r.MaxY) - MathF.Max(b.MinY, r.MinY);
                if (ix <= 0f || iy <= 0f) continue;
                float area = ix * iy;
                if (area > bestArea) { bestArea = area; best = i; }
            }
            if (best < 0)
            {
                float cx = (b.MinX + b.MaxX) * 0.5f, cy = (b.MinY + b.MaxY) * 0.5f;
                for (int i = 0; i < oldPages.Count; i++)
                {
                    var r = oldPages[i].Rect;
                    if (cx >= r.MinX && cx <= r.MaxX && cy >= r.MinY && cy <= r.MaxY)
                    { best = i; break; }
                }
                if (best < 0)
                {
                    float bestD = float.MaxValue;
                    for (int i = 0; i < oldPages.Count; i++)
                    {
                        var r = oldPages[i].Rect;
                        float dx = MathF.Max(0f, MathF.Max(r.MinX - cx, cx - r.MaxX));
                        float dy = MathF.Max(0f, MathF.Max(r.MinY - cy, cy - r.MaxY));
                        float d = dx * dx + dy * dy;
                        if (d < bestD) { bestD = d; best = i; }
                    }
                    // 页外批注（老师写在页边的圈画/草稿）仍归最近页：按该页宽高为上限，
                    // 不能用笔画自身宽度做上限（否则离页边 >32px 的批注在插页/改分辨率重映射时被丢掉）。
                    if (best >= 0)
                    {
                        var nr = oldPages[best].Rect;
                        float pageSpan = MathF.Max(nr.MaxX - nr.MinX, nr.MaxY - nr.MinY);
                        float limit = MathF.Max(200f, pageSpan * 0.6f);
                        if (bestD > limit * limit) best = -1;
                    }
                }
            }
            if (best < 0) continue;
            (perOld[best] ??= new List<Stroke>()).Add(s);
        }
        return perOld;
    }

    /// <summary>把 oldRect 里的坐标仿射映射到 newRect（支持跨分辨率/DPI 缩放）。</summary>
    public static Matrix3x2 BuildPageMap(in RectF oldRect, in RectF newRect)
    {
        float ow = MathF.Max(0.001f, oldRect.MaxX - oldRect.MinX);
        float oh = MathF.Max(0.001f, oldRect.MaxY - oldRect.MinY);
        float nw = newRect.MaxX - newRect.MinX;
        float nh = newRect.MaxY - newRect.MinY;
        return Matrix3x2.CreateTranslation(-oldRect.MinX, -oldRect.MinY)
             * Matrix3x2.CreateScale(nw / ow, nh / oh)
             * Matrix3x2.CreateTranslation(newRect.MinX, newRect.MinY);
    }
}
