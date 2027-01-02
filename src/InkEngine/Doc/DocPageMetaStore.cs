// [职责] 文档页元信息（pages.meta）与孤儿页（orphans/*.inkb+.meta）的原子读写、列表与仿射找回。
// [测试] --unittest DocPageSync

using System.Globalization;

using System.Numerics;

namespace InkEngine;

/// <summary>pages.meta 里的一页：当前画布矩形、笔画数、页指纹。</summary>
internal sealed class DocPageMetaEntry
{
    public int Index;
    public RectF Rect;
    public int StrokeCount;
    public DocPageFp Fp;
}

/// <summary>孤儿页列表项（未归属旧板书）。</summary>
internal sealed class OrphanPageEntry
{
    public string Id = "";
    public int OldPage;
    public RectF OldRect;
    public int StrokeCount;
    public DateTime SavedAtUtc = DateTime.UtcNow;
}

internal static class DocPageMetaStore
{
    private const string MetaFileName = "pages.meta";
    private const string OrphansDirName = "orphans";
    private const string MetaFormat = "v1";

    private static string DirOf(string storeKey) => DocStore.DirOf(storeKey);
    private static string MetaPath(string storeKey) => Path.Combine(DirOf(storeKey), MetaFileName);
    private static string OrphansDir(string storeKey) => Path.Combine(DirOf(storeKey), OrphansDirName);

    // ---- pages.meta ---------------------------------------------------------

    public static DateTime? TryGetMetaWriteTimeUtc(string storeKey)
    {
        try
        {
            string p = MetaPath(storeKey);
            return File.Exists(p) ? File.GetLastWriteTimeUtc(p) : null;
        }
        catch { return null; /* 读不到时间不影响主流程 */ }
    }

    public static void SaveMeta(string storeKey, IReadOnlyList<DocPageMetaEntry> pages)
    {
        if (string.IsNullOrEmpty(storeKey)) return;
        try
        {
            string dir = DirOf(storeKey);
            Directory.CreateDirectory(dir);
            var sb = new System.Text.StringBuilder();
            sb.Append(MetaFormat).Append('\n');
            if (pages != null)
            {
                foreach (var p in pages)
                {
                    if (p == null) continue;
                    var fp = p.Fp;
                    sb.Append("p|").Append(p.Index.ToString(CultureInfo.InvariantCulture))
                      .Append('|').Append(F(p.Rect.MinX)).Append('|').Append(F(p.Rect.MinY))
                      .Append('|').Append(F(p.Rect.MaxX - p.Rect.MinX))
                      .Append('|').Append(F(p.Rect.MaxY - p.Rect.MinY))
                      .Append('|').Append(p.StrokeCount.ToString(CultureInfo.InvariantCulture))
                      .Append('|').Append(fp.HashH.ToString("x16", CultureInfo.InvariantCulture))
                      .Append('|').Append(fp.HashV.ToString("x16", CultureInfo.InvariantCulture))
                      .Append('|').Append(fp.IsBlank ? "1" : "0")
                      .Append('|').Append(F(fp.AspectRatio))
                      .Append('\n');
                }
            }
            string tmp = MetaPath(storeKey) + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new System.Text.UTF8Encoding(false));
            File.Move(tmp, MetaPath(storeKey), overwrite: true);
        }
        catch (Exception ex) { Console.WriteLine("[文档] pages.meta 写盘失败：" + ex.Message); }
    }

    public static List<DocPageMetaEntry> LoadMeta(string storeKey)
    {
        if (string.IsNullOrEmpty(storeKey)) return null;
        try
        {
            string path = MetaPath(storeKey);
            if (!File.Exists(path)) return null;
            var lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
            if (lines.Length == 0 || lines[0].Trim() != MetaFormat) return null;
            var list = new List<DocPageMetaEntry>();
            for (int li = 1; li < lines.Length; li++)
            {
                string line = lines[li].Trim();
                if (line.Length == 0) continue;
                var f = line.Split('|');
                if (f.Length < 11 || f[0] != "p") continue;
                if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)) continue;
                if (!float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) continue;
                if (!float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) continue;
                if (!float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float w)) continue;
                if (!float.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float h)) continue;
                if (w <= 0f || h <= 0f) continue;
                if (!int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int strokes)) continue;
                if (!ulong.TryParse(f[7], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong hh)) continue;
                if (!ulong.TryParse(f[8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong hv)) continue;
                if (!float.TryParse(f[10], NumberStyles.Float, CultureInfo.InvariantCulture, out float aspect)) continue;
                list.Add(new DocPageMetaEntry
                {
                    Index = index,
                    Rect = new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h },
                    StrokeCount = Math.Max(0, strokes),
                    Fp = new DocPageFp(hh, hv, f[9] == "1" || f[9] == "true", aspect),
                });
            }
            return list.Count > 0 ? list : null;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[文档] pages.meta 读取失败（按没有处理）：" + ex.Message);
            return null;
        }
    }

    private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    // ---- orphans ------------------------------------------------------------

    /// <summary>保存一页未归属旧板书；返回孤儿 Id（文件名去掉扩展名）。</summary>
    public static string SaveOrphan(string storeKey, OrphanPageBundle orphan)
    {
        if (string.IsNullOrEmpty(storeKey) || orphan == null || orphan.Strokes == null
            || orphan.Strokes.Count == 0) return null;
        try
        {
            string odir = OrphansDir(storeKey);
            Directory.CreateDirectory(odir);
            string id = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
                      + "-p" + Math.Max(1, orphan.OldPageNumber).ToString(CultureInfo.InvariantCulture);
            string inkPath = Path.Combine(odir, id + ".inkb");
            string metaPath = Path.Combine(odir, id + ".meta");
            byte[] blob = InkSerializer.SaveStrokes(orphan.Strokes);
            string tmp = inkPath + ".tmp";
            File.WriteAllBytes(tmp, blob);
            File.Move(tmp, inkPath, overwrite: true);

            var r = orphan.OldRect;
            string meta = string.Join("|", MetaFormat,
                Math.Max(1, orphan.OldPageNumber).ToString(CultureInfo.InvariantCulture),
                F(r.MinX), F(r.MinY), F(r.MaxX - r.MinX), F(r.MaxY - r.MinY),
                orphan.Strokes.Count.ToString(CultureInfo.InvariantCulture),
                DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
            string metaTmp = metaPath + ".tmp";
            File.WriteAllText(metaTmp, meta, new System.Text.UTF8Encoding(false));
            File.Move(metaTmp, metaPath, overwrite: true);
            return id;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[文档] 孤儿页保存失败：" + ex.Message);
            return null;
        }
    }

    /// <summary>列出该文档全部孤儿页（按保存时间倒序）。没有目录返回空列表。</summary>
    public static List<OrphanPageEntry> ListOrphans(string storeKey)
    {
        var list = new List<OrphanPageEntry>();
        if (string.IsNullOrEmpty(storeKey)) return list;
        try
        {
            string odir = OrphansDir(storeKey);
            if (!Directory.Exists(odir)) return list;
            foreach (string inkPath in Directory.GetFiles(odir, "*.inkb"))
            {
                string id = Path.GetFileNameWithoutExtension(inkPath);
                var entry = ParseOrphanMeta(storeKey, id);
                if (entry == null)
                {
                    entry = new OrphanPageEntry { Id = id, OldPage = ParsePageFromId(id, 1) };
                    try { entry.SavedAtUtc = File.GetLastWriteTimeUtc(inkPath); }
                    catch { entry.SavedAtUtc = DateTime.UtcNow; /* 回退保存时间即可 */ }
                }
                if (entry.StrokeCount <= 0)
                    entry.StrokeCount = CountBlobStrokes(inkPath);
                if (entry.StrokeCount <= 0) continue;
                list.Add(entry);
            }
            list.Sort((a, b) =>
            {
                int c = b.SavedAtUtc.CompareTo(a.SavedAtUtc);
                return c != 0 ? c : string.CompareOrdinal(b.Id, a.Id);
            });
        }
        catch (Exception ex) { Console.WriteLine("[文档] 孤儿页列表读取失败：" + ex.Message); }
        return list;
    }

    /// <summary>
    /// 读取一页孤儿板书，按 oldRect → targetRect 自动仿射缩放到目标页（并清空旧 Id，粘贴后重新分配）。
    /// </summary>
    public static List<Stroke> LoadOrphanStrokes(string storeKey, string orphanId, RectF targetRect,
                                                 out int oldPage, out int strokeCount)
    {
        oldPage = 1;
        strokeCount = 0;
        var result = new List<Stroke>();
        if (string.IsNullOrEmpty(storeKey) || string.IsNullOrEmpty(orphanId)) return result;
        string id = orphanId.StartsWith("orphan:", StringComparison.Ordinal)
                  ? orphanId.Substring("orphan:".Length) : orphanId;
        try
        {
            string inkPath = Path.Combine(OrphansDirForKey(storeKey), id + ".inkb");
            if (!File.Exists(inkPath)) return result;
            var meta = ParseOrphanMeta(storeKey, id);
            oldPage = meta?.OldPage ?? ParsePageFromId(id, 1);
            bool hasOldRect = meta != null && meta.OldRect.MaxX > meta.OldRect.MinX
                              && meta.OldRect.MaxY > meta.OldRect.MinY;
            var oldRect = hasOldRect ? meta.OldRect : default;
            byte[] blob = File.ReadAllBytes(inkPath);
            var strokes = InkSerializer.LoadStrokes(blob, out _);
            if (strokes == null) return result;
            var map = hasOldRect && targetRect.MaxX > targetRect.MinX && targetRect.MaxY > targetRect.MinY
                    ? DocPageAligner.BuildPageMap(oldRect, targetRect)
                    : Matrix3x2.Identity;
            bool need = !hasOldRect || !DocPageAligner.RectNearlyEqual(oldRect, targetRect);
            foreach (var s in strokes)
            {
                if (s == null) continue;
                var c = s.Clone();
                c.Id = 0;
                if (need) c.Transform = c.Transform * map;
                result.Add(c);
            }
            strokeCount = result.Count;
        }
        catch (Exception ex) { Console.WriteLine("[文档] 孤儿页读取失败：" + ex.Message); }
        return result;
    }

    /// <summary>清空这份文档的所有孤儿页（清空文档墨迹时同步调用）。</summary>
    public static void DeleteAllOrphans(string storeKey)
    {
        if (string.IsNullOrEmpty(storeKey)) return;
        try
        {
            string odir = OrphansDir(storeKey);
            if (Directory.Exists(odir)) Directory.Delete(odir, recursive: true);
        }
        catch (Exception ex) { Console.WriteLine("[文档] 清空孤儿页失败：" + ex.Message); }
    }

    private static string OrphansDirForKey(string storeKey) => OrphansDir(storeKey);

    private static OrphanPageEntry ParseOrphanMeta(string storeKey, string id)
    {
        try
        {
            string metaPath = Path.Combine(OrphansDir(storeKey), id + ".meta");
            if (!File.Exists(metaPath)) return null;
            var f = File.ReadAllText(metaPath, System.Text.Encoding.UTF8).Trim().Split('|');
            if (f.Length < 8 || f[0] != MetaFormat) return null;
            if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int oldPage)) return null;
            if (!float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) return null;
            if (!float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) return null;
            if (!float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float w)) return null;
            if (!float.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float h)) return null;
            if (!int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int strokes)) return null;
            DateTime.TryParse(f[7], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var saved);
            return new OrphanPageEntry
            {
                Id = id,
                OldPage = Math.Max(1, oldPage),
                OldRect = new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h },
                StrokeCount = Math.Max(0, strokes),
                SavedAtUtc = saved == default ? DateTime.UtcNow : saved.ToUniversalTime(),
            };
        }
        catch { return null; /* 坏 meta 由文件名与文件时间兜底 */ }
    }

    private static int ParsePageFromId(string id, int fallback)
    {
        int idx = id.LastIndexOf("-p", StringComparison.Ordinal);
        if (idx >= 0 && int.TryParse(id.Substring(idx + 2), NumberStyles.Integer,
                                      CultureInfo.InvariantCulture, out int page) && page > 0)
            return page;
        return fallback;
    }

    private static int CountBlobStrokes(string inkPath)
    {
        try
        {
            return InkSerializer.LoadStrokes(File.ReadAllBytes(inkPath), out _)?.Count ?? 0;
        }
        catch { return 0; /* 损坏的孤儿页当作空 */ }
    }
}
