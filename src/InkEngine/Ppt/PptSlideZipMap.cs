// [职责] PPTX 稳定页键解析：从 presentation.xml 的 sldId（或 creationId 兜底）取与 SlideID 同源的稳定正整数页键。
// [测试] --unittest PptSlideZipMap

using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace InkEngine;

/// <summary>
/// WPS 放映时 COM 常返回 `SlideId == 0`，旧逻辑退化成 `-页码` 作页键，增删页后整份板书串页。
/// 这里直接读 `.pptx` 压缩包里的 `ppt/presentation.xml`：
///   · `<p:sldId id="...">` 就是 PowerPoint COM `Slide.SlideID` 的正整数（同一来源）；
///   · 某页没有有效正整数 id 时，按关系找到 `slideN.xml` 的 `p14:creationId` 映射成稳定正整数；
///   · 打开用 ReadWrite/Delete 共享（零文件锁），按路径+大小+写入时间缓存最近几份；
///   · 任何异常 / 旧 `.ppt` 格式安全回退 `-页码`（与旧行为一致）。
/// </summary>
internal static class PptSlideZipMap
{
    private const string PresentationEntry = "ppt/presentation.xml";
    private const string PresentationRelsEntry = "ppt/_rels/presentation.xml.rels";
    private const long MaxSlideXmlBytes = 8L * 1024 * 1024;
    private const int MaxCachedFiles = 6;

    private static readonly XNamespace PNs = "http://schemas.openxmlformats.org/presentationml/2006/main";
    private static readonly XNamespace RNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    private sealed class CacheEntry
    {
        public string Path = "";
        public long Length;
        public DateTime WriteUtc;
        public int[] Keys = Array.Empty<int>();
    }

    private static readonly object Gate = new();
    private static readonly List<CacheEntry> Cache = new();

    /// <summary>
    /// 1 基页号 → 稳定页键。读取失败 / 非 pptx / 文件不在时退回 `-Math.Max(1, slideIndex1Based)`。
    /// </summary>
    public static int ResolveSlideKey(string fullPath, int slideIndex1Based)
    {
        int fallback = -Math.Max(1, slideIndex1Based);
        if (slideIndex1Based <= 0 || string.IsNullOrWhiteSpace(fullPath)) return fallback;
        if (!string.Equals(Path.GetExtension(fullPath), ".pptx", StringComparison.OrdinalIgnoreCase))
            return fallback;
        try
        {
            var fi = new FileInfo(fullPath);
            if (!fi.Exists) return fallback;
            int[] keys = GetCachedOrRead(fi.FullName, fi.Length, fi.LastWriteTimeUtc);
            if (keys == null || slideIndex1Based > keys.Length) return fallback;
            int key = keys[slideIndex1Based - 1];
            return key > 0 ? key : fallback;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PPT] 稳定页键解析失败（回退页码键）：" + ex.Message);
            return fallback;
        }
    }

    private static int[] GetCachedOrRead(string path, long length, DateTime writeUtc)
    {
        lock (Gate)
        {
            for (int i = 0; i < Cache.Count; i++)
            {
                var c = Cache[i];
                if (c.Length == length && c.WriteUtc == writeUtc
                    && string.Equals(c.Path, path, StringComparison.OrdinalIgnoreCase))
                    return c.Keys;
            }
        }
        int[] keys = ReadSlideKeys(path);
        lock (Gate)
        {
            for (int i = Cache.Count - 1; i >= 0; i--)
                if (string.Equals(Cache[i].Path, path, StringComparison.OrdinalIgnoreCase))
                    Cache.RemoveAt(i);
            Cache.Insert(0, new CacheEntry { Path = path, Length = length, WriteUtc = writeUtc, Keys = keys });
            if (Cache.Count > MaxCachedFiles) Cache.RemoveRange(MaxCachedFiles, Cache.Count - MaxCachedFiles);
        }
        return keys;
    }

    private static int[] ReadSlideKeys(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                          FileShare.ReadWrite | FileShare.Delete);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: false);
            var presEntry = zip.GetEntry(PresentationEntry);
            if (presEntry == null) return Array.Empty<int>();
            XDocument doc;
            using (var s = presEntry.Open()) doc = XDocument.Load(s);
            var list = doc.Root?.Element(PNs + "sldIdLst");
            if (list == null) return Array.Empty<int>();

            Dictionary<string, string> rels = null;
            var keys = new List<int>();
            foreach (var item in list.Elements(PNs + "sldId"))
            {
                int id = 0;
                string idText = (string)item.Attribute("id");
                if (!string.IsNullOrWhiteSpace(idText))
                    int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out id);
                if (id > 0)
                {
                    keys.Add(id);
                    continue;
                }
                rels ??= ReadRelationships(zip);
                string rid = (string)item.Attribute(RNs + "id") ?? "";
                int stable = rels.TryGetValue(rid, out string target) ? CreationIdKey(zip, target) : 0;
                keys.Add(stable);
            }
            return keys.ToArray();
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PPT] 读取 pptx 页键失败（回退页码键）：" + ex.Message);
            return Array.Empty<int>();
        }
    }

    private static Dictionary<string, string> ReadRelationships(ZipArchive zip)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            var entry = zip.GetEntry(PresentationRelsEntry);
            if (entry == null) return map;
            XDocument doc;
            using (var s = entry.Open()) doc = XDocument.Load(s);
            if (doc.Root == null) return map;
            foreach (var rel in doc.Root.Elements())
            {
                if (rel.Name.LocalName != "Relationship") continue;
                string id = (string)rel.Attribute("Id") ?? "";
                string target = (string)rel.Attribute("Target") ?? "";
                if (id.Length == 0 || target.Length == 0) continue;
                map[id] = NormalizeTarget(target);
            }
        }
        catch (Exception ex) { Console.WriteLine("[PPT] 读取 presentation.xml.rels 失败：" + ex.Message); }
        return map;
    }

    private static string NormalizeTarget(string target)
    {
        string t = target.Replace('\\', '/');
        if (t.StartsWith("/", StringComparison.Ordinal)) return t.TrimStart('/');
        if (t.StartsWith("ppt/", StringComparison.OrdinalIgnoreCase)) return t;
        return "ppt/" + t;
    }

    private static int CreationIdKey(ZipArchive zip, string slidePath)
    {
        try
        {
            var entry = zip.GetEntry(slidePath);
            if (entry == null || entry.Length > MaxSlideXmlBytes) return 0;
            XDocument doc;
            using (var s = entry.Open()) doc = XDocument.Load(s);
            string val = "";
            foreach (var el in doc.Descendants())
            {
                if (el.Name.LocalName != "creationId") continue;
                val = (string)el.Attribute("val") ?? "";
                break;
            }
            if (val.Length == 0) return 0;
            uint h = 2166136261u;
            foreach (char c in val)
            {
                h ^= (byte)c;
                h *= 16777619u;
                h ^= (byte)(c >> 8);
                h *= 16777619u;
            }
            return (int)(0x40000000u | (h & 0x3FFFFFFEu));
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PPT] 读取 creationId 失败：" + ex.Message);
            return 0;
        }
    }
}
