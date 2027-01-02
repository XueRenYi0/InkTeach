// [职责] 另存为带板书的 PPT：全历史场次按时间正序去重合并、坐标映射与 OpenXML 包写出。
// [测试] --unittest PptInkExport_

using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace InkEngine;

/// <summary>
/// 将某一 PPT 的全部历史板书（跨所有保存场次 + 归档 + 当前内存）按时间顺序合并并写入一份新的 <c>.pptx</c> 文件。
/// 原 PPT 文件绝不被修改；新文件完整保留原 PPT 的文字、图片、动画、切换与图层顺序，
/// 并在每页最顶层叠加透明、不参与动画序列的矢量墨迹（PowerPoint 原生 InkML + DrawingML 矢量兜底）。
/// </summary>
internal static class PptInkExport
{
    private const long DefaultSlideCx = 12192000L; // 16:9 960pt
    private const long DefaultSlideCy = 6858000L;  // 16:9 540pt

    internal sealed class MergedDeckInk
    {
        public readonly Dictionary<int, List<Stroke>> Pages = new();
        public readonly Dictionary<int, int> SlideMap = new();
        public int SessionCount;
        public int TotalStrokes;
    }

    internal readonly record struct ExportResult(
        bool Ok,
        int MergedSlides,
        int MergedStrokes,
        int SessionCount,
        string Error);

    internal readonly record struct SlideViewport(double X, double Y, double W, double H);
    internal readonly record struct SlideMeta(int Index1Based, int SlideId, string PartPath);

    /// <summary>生成默认另存文件名：「原名-InkTeach 板书.pptx」（自动清理非法文件名字符，避免系统保存框报错）。</summary>
    internal static string SuggestedFileName(string sourcePath)
    {
        string stem = string.IsNullOrWhiteSpace(sourcePath)
            ? "演示文稿"
            : Path.GetFileNameWithoutExtension(sourcePath);
        if (!string.IsNullOrWhiteSpace(stem))
        {
            foreach (char bad in Path.GetInvalidFileNameChars())
                stem = stem.Replace(bad, '_');
            foreach (char bad in "<>:\"/\\|?*")
                stem = stem.Replace(bad, '_');
            stem = stem.Trim();
            if (stem.Length > 160) stem = stem[..160].TrimEnd();
        }
        if (string.IsNullOrWhiteSpace(stem)) stem = "演示文稿";
        return stem + "-InkTeach 板书.pptx";
    }

    /// <summary>确保目标路径以 <c>.pptx</c> 结尾（用户在保存框里输入带小数点文件名时，Windows 不会自动补后缀）。</summary>
    internal static string EnsurePptxExtension(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        string trimmed = path.Trim();
        return trimmed.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase) ? trimmed : trimmed + ".pptx";
    }

    /// <summary>判断两个路径是否指向同一文件（防止覆盖原 PPT）。</summary>
    internal static bool IsSameFilePath(string pathA, string pathB)
    {
        if (string.IsNullOrWhiteSpace(pathA) || string.IsNullOrWhiteSpace(pathB)) return false;
        try
        {
            string a = Path.GetFullPath(pathA).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string b = Path.GetFullPath(pathB).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        catch { return string.Equals(pathA, pathB, StringComparison.OrdinalIgnoreCase); }
    }

    /// <summary>计算 PPT 全屏放映时幻灯片在目标显示器画布中的居中适配矩形（等比缩放、留黑边，支持多屏原点偏移）。</summary>
    internal static SlideViewport ComputeSlideViewport(
        double canvasW, double canvasH, long slideCx, long slideCy,
        double originX = 0, double originY = 0)
    {
        if (canvasW <= 1) canvasW = 1920;
        if (canvasH <= 1) canvasH = 1080;
        if (slideCx <= 0) slideCx = DefaultSlideCx;
        if (slideCy <= 0) slideCy = DefaultSlideCy;

        double slideAspect = (double)slideCx / slideCy;
        double screenAspect = canvasW / canvasH;
        if (screenAspect >= slideAspect)
        {
            double vh = canvasH;
            double vw = vh * slideAspect;
            return new SlideViewport(originX + (canvasW - vw) * 0.5, originY, vw, vh);
        }
        double w = canvasW;
        double h = w / slideAspect;
        return new SlideViewport(originX, originY + (canvasH - h) * 0.5, w, h);
    }

    /// <summary>将画布坐标（像素）映射到幻灯片 EMU 坐标。</summary>
    internal static (long EmuX, long EmuY) CanvasToSlideEmu(
        double px, double py, in SlideViewport vp, long slideCx, long slideCy)
    {
        long ex = (long)Math.Round((px - vp.X) / vp.W * slideCx);
        long ey = (long)Math.Round((py - vp.Y) / vp.H * slideCy);
        return (ex, ey);
    }

    /// <summary>
    /// 按时间正序汇集该 PPT 的全部历史墨迹：
    /// ① <c>stale-*</c> 归档 → ② <c>sessions/*</c> 历次场次 → ③ 活动根目录页 → ④ 当前内存页。
    /// </summary>
    internal static MergedDeckInk CollectAllHistoricalStrokes(
        string pptKey,
        IReadOnlyDictionary<int, List<Stroke>> livePages = null,
        IReadOnlyDictionary<int, int> liveSlideMap = null)
    {
        var result = new MergedDeckInk();
        var seenPerPage = new Dictionary<int, HashSet<string>>();

        if (!string.IsNullOrWhiteSpace(pptKey))
        {
            MergeSlideMap(result.SlideMap, PptSessionStore.LoadSlideMap(pptKey));
            string deckDir = PptSessionStore.DeckDir(pptKey);

            if (Directory.Exists(deckDir))
            {
                foreach (string sd in Directory.GetDirectories(deckDir, "stale-*")
                             .OrderBy(d => Path.GetFileName(d), StringComparer.Ordinal))
                    AppendBlobPages(result, seenPerPage, ReadInkDir(sd));
            }

            foreach (var sess in PptSessionStore.ListSessionsChronological(pptKey))
            {
                MergeSlideMap(result.SlideMap, sess.SlideMap);
                AppendBlobPages(result, seenPerPage, PptSessionStore.LoadSessionPages(pptKey, sess.Id));
            }

            var rootPages = new Dictionary<int, byte[]>();
            foreach (int pk in PptStore.ListPageKeys(pptKey))
            {
                byte[] blob = PptStore.LoadPage(pptKey, pk);
                if (blob is { Length: > 0 }) rootPages[pk] = blob;
            }
            if (rootPages.Count > 0) AppendBlobPages(result, seenPerPage, rootPages);
        }

        MergeSlideMap(result.SlideMap, liveSlideMap);
        if (livePages != null)
        {
            bool anyLive = false;
            foreach (var kv in livePages.OrderBy(x => x.Key))
            {
                if (kv.Value is { Count: > 0 })
                {
                    AppendStrokes(result, seenPerPage, kv.Key, kv.Value);
                    anyLive = true;
                }
            }
            if (anyLive) result.SessionCount++;
        }

        return result;
    }

    /// <summary>将合并后的板书写入一份全新的 <c>.pptx</c> 文件；原文件只读不写。</summary>
    internal static ExportResult MergeIntoPptx(
        string sourcePptxPath,
        string destPptxPath,
        MergedDeckInk deckInk,
        double canvasW,
        double canvasH,
        double originX = 0,
        double originY = 0)
    {
        if (string.IsNullOrWhiteSpace(sourcePptxPath) || !File.Exists(sourcePptxPath))
            return new ExportResult(false, 0, 0, deckInk?.SessionCount ?? 0, "找不到原 PPT 文件");
        if (string.IsNullOrWhiteSpace(destPptxPath))
            return new ExportResult(false, 0, 0, deckInk?.SessionCount ?? 0, "未指定另存路径");
        if (IsSameFilePath(sourcePptxPath, destPptxPath))
            return new ExportResult(false, 0, 0, deckInk?.SessionCount ?? 0, "不能覆盖原 PPT，请另存为新文件");
        if (!sourcePptxPath.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase))
            return new ExportResult(false, 0, 0, deckInk?.SessionCount ?? 0,
                "当前原文件不是 .pptx 格式（旧版 .ppt 请先在 PowerPoint / WPS 中另存为 .pptx 后再导出）");

        destPptxPath = EnsurePptxExtension(destPptxPath);
        if (IsSameFilePath(sourcePptxPath, destPptxPath))
            return new ExportResult(false, 0, 0, deckInk?.SessionCount ?? 0, "不能覆盖原 PPT，请另存为新文件");

        deckInk ??= new MergedDeckInk();
        string tmpPath = destPptxPath + ".tmp-" + Guid.NewGuid().ToString("N")[..8];
        string tempSrcCopy = null;
        try
        {
            string destDir = Path.GetDirectoryName(destPptxPath);
            if (!string.IsNullOrEmpty(destDir)) Directory.CreateDirectory(destDir);

            int mergedSlides = 0, mergedStrokes = 0;
            FileStream srcFs = OpenSourceStreamWithFallback(sourcePptxPath, out tempSrcCopy, out string lockErr);
            if (srcFs == null)
                return new ExportResult(false, 0, 0, deckInk.SessionCount, lockErr);
            using (srcFs)
            using (var srcZip = new ZipArchive(srcFs, ZipArchiveMode.Read))
            {
                var (slideCx, slideCy, slides) = PptInkExportXml.ReadPresentationMeta(srcZip, DefaultSlideCx, DefaultSlideCy);
                if (slides.Count == 0)
                    return new ExportResult(false, 0, 0, deckInk.SessionCount, "原 PPTX 中没有可识别的幻灯片");

                var vp = ComputeSlideViewport(canvasW, canvasH, slideCx, slideCy, originX, originY);
                var strokesBySlidePart = MapPagesToSlideParts(deckInk, slides);
                int nextInkPartNum = PptInkExportXml.FindNextInkPartNumber(srcZip);

                var newInkParts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var modifiedSlides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var modifiedRels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (var slide in slides)
                {
                    if (!strokesBySlidePart.TryGetValue(slide.PartPath, out var slideStrokes) || slideStrokes.Count == 0)
                        continue;
                    var slideEntry = srcZip.GetEntry(slide.PartPath);
                    if (slideEntry == null) continue;

                    int inkNum = nextInkPartNum++;
                    string inkZipPath = $"ppt/ink/ink{inkNum}.xml";
                    string relsZipPath = PptInkExportXml.SlideRelsPath(slide.PartPath);
                    string rId = PptInkExportXml.AddInkRelationship(srcZip, relsZipPath, $"../ink/ink{inkNum}.xml", out string relsXml);
                    modifiedRels[relsZipPath] = relsXml;
                    newInkParts[inkZipPath] = PptInkExportXml.BuildInkMlXml(slideStrokes, vp, slideCx, slideCy);

                    var slideDoc = PptInkExportXml.LoadXmlEntry(slideEntry);
                    PptInkExportXml.AppendInkOverlayToSlide(slideDoc, rId, slideStrokes, vp, slideCx, slideCy);
                    modifiedSlides[slide.PartPath] = PptInkExportXml.SerializeXml(slideDoc);

                    mergedSlides++;
                    mergedStrokes += slideStrokes.Count;
                }

                WriteMergedZip(srcZip, tmpPath, modifiedSlides, modifiedRels, newInkParts);
            }

            File.Move(tmpPath, destPptxPath, overwrite: true);
            var outInfo = new FileInfo(destPptxPath);
            if (!outInfo.Exists || outInfo.Length <= 0)
                return new ExportResult(false, 0, 0, deckInk.SessionCount, "导出失败：目标文件未成功写入磁盘");
            return new ExportResult(true, mergedSlides, mergedStrokes, deckInk.SessionCount, null);
        }
        catch (Exception ex)
        {
            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { /* 临时文件清理失败忽略 */ }
            return new ExportResult(false, 0, 0, deckInk.SessionCount, "导出失败：" + ex.Message);
        }
        finally
        {
            if (tempSrcCopy != null)
                try { if (File.Exists(tempSrcCopy)) File.Delete(tempSrcCopy); } catch { /* 临时副本清理失败忽略 */ }
        }
    }

    /// <summary>打开原 .pptx 流：先共享读，若遇独占锁再尝试复制到临时目录读取。</summary>
    private static FileStream OpenSourceStreamWithFallback(
        string sourcePptxPath, out string tempCopyPath, out string error)
    {
        tempCopyPath = null;
        error = null;
        try
        {
            return new FileStream(
                sourcePptxPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (IOException ioEx) when (
            ioEx.HResult == unchecked((int)0x80070020) || ioEx.HResult == unchecked((int)0x80070021))
        {
            string copyPath = Path.Combine(Path.GetTempPath(), "inkteach-src-" + Guid.NewGuid().ToString("N")[..8] + ".pptx");
            try
            {
                File.Copy(sourcePptxPath, copyPath, overwrite: true);
                tempCopyPath = copyPath;
                return new FileStream(copyPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
            catch
            {
                try { if (File.Exists(copyPath)) File.Delete(copyPath); } catch { /* 忽略 */ }
                error = "无法读取原 PPT 文件（正被 PowerPoint / WPS 独占锁定），请先退出编辑或关闭该 PPT 后重试";
                return null;
            }
        }
    }

    private static void WriteMergedZip(
        ZipArchive srcZip,
        string dstPath,
        Dictionary<string, string> modifiedSlides,
        Dictionary<string, string> modifiedRels,
        Dictionary<string, string> newInkParts)
    {
        using var dstZip = ZipFile.Open(dstPath, ZipArchiveMode.Create);
        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in srcZip.Entries)
        {
            string name = entry.FullName;
            if (string.Equals(name, "[Content_Types].xml", StringComparison.OrdinalIgnoreCase))
            {
                var ctDoc = PptInkExportXml.LoadXmlEntry(entry);
                PptInkExportXml.EnsureInkContentTypes(ctDoc, newInkParts.Keys);
                PptInkExportXml.WriteTextEntry(dstZip, name, PptInkExportXml.SerializeXml(ctDoc));
                written.Add(name);
            }
            else if (modifiedSlides.TryGetValue(name, out string sXml))
            {
                PptInkExportXml.WriteTextEntry(dstZip, name, sXml);
                written.Add(name);
            }
            else if (modifiedRels.TryGetValue(name, out string rXml))
            {
                PptInkExportXml.WriteTextEntry(dstZip, name, rXml);
                written.Add(name);
            }
            else
            {
                var copy = dstZip.CreateEntry(name, CompressionLevel.Optimal);
                using var s = entry.Open();
                using var d = copy.Open();
                s.CopyTo(d);
                written.Add(name);
            }
        }

        foreach (var kv in modifiedRels)
            if (written.Add(kv.Key)) PptInkExportXml.WriteTextEntry(dstZip, kv.Key, kv.Value);
        foreach (var kv in newInkParts)
            if (written.Add(kv.Key)) PptInkExportXml.WriteTextEntry(dstZip, kv.Key, kv.Value);
    }

    private static Dictionary<string, List<Stroke>> MapPagesToSlideParts(MergedDeckInk deckInk, List<SlideMeta> slides)
    {
        var bySlideId = new Dictionary<int, SlideMeta>();
        var byIndex = new Dictionary<int, SlideMeta>();
        foreach (var sm in slides)
        {
            if (sm.SlideId > 0) bySlideId[sm.SlideId] = sm;
            byIndex[sm.Index1Based] = sm;
        }

        var mapped = new Dictionary<string, List<Stroke>>(StringComparer.OrdinalIgnoreCase);
        var seenPerPart = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var kv in deckInk.Pages)
        {
            int pk = kv.Key;
            SlideMeta target;
            if (pk > 0 && bySlideId.TryGetValue(pk, out var byId)) target = byId;
            else if (pk < 0 && byIndex.TryGetValue(-pk, out var byNeg)) target = byNeg;
            else if (deckInk.SlideMap.TryGetValue(pk, out int idx) && byIndex.TryGetValue(idx, out var byMap)) target = byMap;
            else continue;

            if (!mapped.TryGetValue(target.PartPath, out var list))
            {
                list = new List<Stroke>();
                mapped[target.PartPath] = list;
                seenPerPart[target.PartPath] = new HashSet<string>(StringComparer.Ordinal);
            }
            var seen = seenPerPart[target.PartPath];
            foreach (var s in kv.Value)
                if (seen.Add(StrokeSignature(s))) list.Add(s);
        }

        return mapped;
    }

    private static void MergeSlideMap(Dictionary<int, int> dest, IReadOnlyDictionary<int, int> src)
    {
        if (src == null) return;
        foreach (var kv in src)
            if (kv.Value > 0) dest[kv.Key] = kv.Value;
    }

    private static void AppendStrokes(
        MergedDeckInk result, Dictionary<int, HashSet<string>> seenPerPage, int pageKey, IEnumerable<Stroke> strokes)
    {
        if (strokes == null) return;
        if (!result.Pages.TryGetValue(pageKey, out var list))
        {
            list = new List<Stroke>();
            result.Pages[pageKey] = list;
            seenPerPage[pageKey] = new HashSet<string>(StringComparer.Ordinal);
        }
        var seen = seenPerPage[pageKey];
        foreach (var s in strokes)
        {
            if (s == null || s.Points.Count == 0) continue;
            if (!seen.Add(StrokeSignature(s))) continue;
            list.Add(s);
            result.TotalStrokes++;
        }
    }

    private static void AppendBlobPages(
        MergedDeckInk result, Dictionary<int, HashSet<string>> seenPerPage, IReadOnlyDictionary<int, byte[]> blobs)
    {
        bool any = false;
        foreach (var kv in blobs.OrderBy(x => x.Key))
        {
            try
            {
                var strokes = InkSerializer.LoadStrokes(kv.Value, out _);
                if (strokes.Count > 0)
                {
                    AppendStrokes(result, seenPerPage, kv.Key, strokes);
                    any = true;
                }
            }
            catch { /* 跳过损坏页，保留其余全部历史板书 */ }
        }
        if (any) result.SessionCount++;
    }

    private static Dictionary<int, byte[]> ReadInkDir(string dir)
    {
        var pages = new Dictionary<int, byte[]>();
        try
        {
            foreach (string f in Directory.GetFiles(dir, "*.ink"))
            {
                string stem = Path.GetFileNameWithoutExtension(f);
                if (!int.TryParse(stem, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pk)) continue;
                byte[] b = File.ReadAllBytes(f);
                if (b.Length > 0) pages[pk] = b;
            }
        }
        catch { /* 归档目录读取失败忽略 */ }
        return pages;
    }

    internal static string StrokeSignature(Stroke s)
    {
        int n = s.Points.Count;
        var p0 = s.Points[0];
        var pm = s.Points[n / 2];
        var p1 = s.Points[n - 1];
        return string.Create(CultureInfo.InvariantCulture,
            $"{(int)s.Tool}:{(int)s.Kind}:{PptInkExportXml.ToHexRgb(s.Color)}:{(int)MathF.Round(s.Color.A * 255f)}:{MathF.Round(s.Width, 1)}:{n}:"
            + $"{MathF.Round(p0.X, 1)},{MathF.Round(p0.Y, 1)}|{MathF.Round(pm.X, 1)},{MathF.Round(pm.Y, 1)}|{MathF.Round(p1.X, 1)},{MathF.Round(p1.Y, 1)}|"
            + $"{MathF.Round(s.Transform.M11, 2)},{MathF.Round(s.Transform.M12, 2)},{MathF.Round(s.Transform.M21, 2)},{MathF.Round(s.Transform.M22, 2)},{MathF.Round(s.Transform.M31, 1)},{MathF.Round(s.Transform.M32, 1)}");
    }
}
