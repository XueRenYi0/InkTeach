// [职责] 笔记缓存的源文件身份：路径相同但文件被换掉时，拒绝继承旧笔记。
// [测试] --notetest

using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace InkEngine;

/// <summary>
/// 本地笔记缓存绑定的“源文件身份”。
///
/// 为什么不能只看路径：老师把新课件下载到同名路径、或把 U 盘里的新课覆盖到原文件上，
/// 路径哈希一模一样。只看路径就会把上一份课件的笔记读进新课件。
///
/// 身份 = **文件大小 + 首/尾各 64KB 的 SHA-256**（路径排序后拼接）：
///   · 路径相同但内容被换成另一份课件 → 大小/首尾哈希必变；
///   · 同一份文件只是复制到同一路径（字节未变）→ 仍然匹配，不误伤；
///   · 只读 128KB，不是全文哈希，几十 MB 的 PDF/PPT 打开也不会因此卡一下。
/// 创建时间只用于**老缓存没有身份文件时**的保守迁移判断，不参与正式身份比较——
/// Windows 的 CopyFile/ReplaceFile 在覆盖同名文件时会保留目标的创建时间，
/// 单靠创建时间抓不到“复制一份新课件盖掉旧路径”。
///
/// 身份变了还要再问一句：是**同一份课件改过再保存**，还是换成了另一份？
/// 见 <see cref="SameDocument"/>——老师改一个字保存，笔记不能跟着消失。
/// </summary>
internal static class NoteSourceIdentity
{
    /// <summary>时间精度容差：文件刚创建/笔记刚保存时，2 秒内的抖动不算换文件。</summary>
    private const long ToleranceSeconds = 2;
    /// <summary>首尾各取这么多字节做内容指纹（覆盖 PDF 头/尾、PPT ZIP 目录）。</summary>
    private const int FingerprintBytes = 64 * 1024;

    /// <summary>
    /// 一组源文件的身份串（路径排序，顺序无关）。
    /// 文件不存在时写 missing 标记；等它出现/消失时身份会变化。
    /// </summary>
    public static string Of(IReadOnlyList<string> paths)
    {
        if (paths == null || paths.Count == 0) return "";
        var list = new List<string>(paths.Count);
        foreach (var p in paths)
            if (!string.IsNullOrWhiteSpace(p)) list.Add(p);
        list.Sort(StringComparer.OrdinalIgnoreCase);
        if (list.Count == 0) return "";

        var sb = new StringBuilder(list.Count * 160);
        foreach (var p in list)
        {
            string norm = SafeFullPath(p);
            long size = 0;
            string head = "missing", tail = "missing";
            try
            {
                var fi = new FileInfo(p);
                if (fi.Exists)
                {
                    size = fi.Length;
                    (head, tail) = QuickHash(fi.FullName, size);
                    // 读不到内容时**不参与身份判断**：不能因为一次杀软/占用读失败
                    // 就把老师的旧笔记归档成“换了文件”。
                    if (head == "unreadable") return "";
                }
            }
            catch { /* 有意忽略：读不到的文件按“不存在”参与身份 */ }

            sb.Append(norm).Append('|')
              .Append(size.ToString(CultureInfo.InvariantCulture)).Append('|')
              .Append(head).Append('|').Append(tail).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>只读首尾各 64KB；空文件/小文件不会越界。失败返回 unreadable。</summary>
    private static (string Head, string Tail) QuickHash(string path, long size)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                          FileShare.ReadWrite | FileShare.Delete);
            int n = (int)Math.Min(FingerprintBytes, size);
            byte[] headBuf = new byte[n];
            int read = 0;
            while (read < n)
            {
                int got = fs.Read(headBuf, read, n - read);
                if (got <= 0) break;
                read += got;
            }
            string head = Convert.ToHexString(SHA256.HashData(headBuf.AsSpan(0, read)));

            long tailStart = Math.Max(0, size - FingerprintBytes);
            fs.Seek(tailStart, SeekOrigin.Begin);
            byte[] tailBuf = new byte[(int)Math.Min(FingerprintBytes, size)];
            read = 0;
            while (read < tailBuf.Length)
            {
                int got = fs.Read(tailBuf, read, tailBuf.Length - read);
                if (got <= 0) break;
                read += got;
            }
            string tail = Convert.ToHexString(SHA256.HashData(tailBuf.AsSpan(0, read)));
            return (head, tail);
        }
        catch
        {
            return ("unreadable", "unreadable");
        }
    }

    /// <summary>
    /// 老缓存没有身份文件时的迁移判据：源文件创建时间晚于笔记文件的最后写入时间，
    /// 说明保守估计“这是后来换进来的另一份文件”，不能继承。
    /// （同一份文件先打开、后写笔记时，创建时间必然早于笔记时间。）
    /// </summary>
    public static bool AnySourceCreatedAfter(IReadOnlyList<string> paths, DateTime noteTimeUtc)
    {
        if (paths == null || paths.Count == 0 || noteTimeUtc.Year <= 1601) return false;
        DateTime threshold = noteTimeUtc.AddSeconds(ToleranceSeconds);
        foreach (var p in paths)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            try
            {
                var fi = new FileInfo(p);
                if (!fi.Exists) continue;
                var created = fi.CreationTimeUtc;
                if (created.Year <= 1601) created = fi.LastWriteTimeUtc;
                if (created > threshold) return true;
            }
            catch { /* 有意忽略：读不到当作不存在 */ }
        }
        return false;
    }

    // ---- 延续性：同一份课件改过再保存 ----------------------------------------
    //
    // 内容指纹分不清“改了一个字”和“换了一份课件”。这里另记一份**改动后仍认得出**的特征：
    //   · pptx / ppsx…：每张幻灯片的 creationId（PowerPoint 写的随机数，编辑不变）
    //     ＋ 幻灯片与媒体文件在 zip 目录里的 CRC（没动过的页字节不变，WPS 也适用）；
    //   · PDF：文件尾 /ID 数组的第一个值（规范规定：增量保存不变）。
    // 其它格式（老式 .ppt、图片）认不出，仍按内容指纹判断。
    // 只在首次绑定或内容真的变了时才算，平时打开不多花 IO。

    private const string LineageFileName = "lineage.txt";
    /// <summary>单张幻灯片 XML 的读取上限：正常只有几十 KB，超过的不解压（只用它的 CRC）。</summary>
    private const long MaxSlideXmlBytes = 8L * 1024 * 1024;

    /// <summary>
    /// 身份串变了之后的第二道判断：true = 还是同一份课件（只是改过），笔记应当留着。
    /// 没有旧特征、或任何一边认不出来，都返回 false（回到原来的“当作换了文件”）。
    /// </summary>
    public static bool SameDocument(string noteDir, IReadOnlyList<string> paths)
    {
        try
        {
            string file = Path.Combine(noteDir, LineageFileName);
            return File.Exists(file) && SameLineage(File.ReadAllText(file), LineageOf(paths));
        }
        catch (Exception ex)
        {
            Console.WriteLine("[笔记] 课件延续性核对失败：" + ex.Message);
            return false;
        }
    }

    /// <summary>缺特征文件（老缓存第一次打开）或身份刚重新绑定时写一份。失败只影响下次判断。</summary>
    public static void SaveLineage(string noteDir, IReadOnlyList<string> paths, bool force)
    {
        try
        {
            string file = Path.Combine(noteDir, LineageFileName);
            if (!force && File.Exists(file)) return;
            Directory.CreateDirectory(noteDir);
            BackgroundSaver.WriteTextAtomic(file, LineageOf(paths));
        }
        catch (Exception ex) { Console.WriteLine("[笔记] 课件特征写盘失败：" + ex.Message); }
    }

    /// <summary>一组源文件的特征：每份一行 `类型|特征,特征|特征,特征`；认不出的写 `none`。</summary>
    internal static string LineageOf(IReadOnlyList<string> paths)
    {
        var list = new List<string>();
        if (paths != null)
            foreach (var p in paths)
                if (!string.IsNullOrWhiteSpace(p)) list.Add(p);
        list.Sort(StringComparer.OrdinalIgnoreCase);
        var lines = new List<string>(list.Count);
        foreach (var p in list)
        {
            try { lines.Add(LineageOfFile(p)); }
            catch { lines.Add("none"); /* 读不到 / 不是合法 zip：当作认不出 */ }
        }
        return string.Join("\n", lines);
    }

    private static string LineageOfFile(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                      FileShare.ReadWrite | FileShare.Delete);
        var magic = new byte[4];
        if (fs.ReadAtLeast(magic, 4, throwOnEndOfStream: false) < 4) return "none";
        fs.Position = 0;
        if (magic[0] == 'P' && magic[1] == 'K') return PptxLineage(fs);
        if (magic[0] == '%' && magic[1] == 'P' && magic[2] == 'D' && magic[3] == 'F') return PdfLineage(fs);
        return "none";
    }

    private static string PptxLineage(Stream fs)
    {
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: true);
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        var crcs = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var e in zip.Entries)
        {
            bool slide = e.FullName.StartsWith("ppt/slides/slide", StringComparison.OrdinalIgnoreCase)
                      && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
            bool media = e.FullName.StartsWith("ppt/media/", StringComparison.OrdinalIgnoreCase);
            if (!slide && !media) continue;
            crcs.Add(e.Crc32.ToString("X8", CultureInfo.InvariantCulture));
            if (!slide || e.Length > MaxSlideXmlBytes) continue;
            using var r = new StreamReader(e.Open(), Encoding.UTF8);
            string id = Between(r.ReadToEnd(), "<p14:creationId", " val=\"", '"');
            if (id.Length > 0) ids.Add(id);
        }
        return ids.Count + crcs.Count == 0
            ? "none" : "pptx|" + string.Join(",", ids) + "|" + string.Join(",", crcs);
    }

    private static string PdfLineage(Stream fs)
    {
        // 普通 PDF 的 /ID 在文件尾；线性化（网页优化）的在文件头也有一份。
        int n = (int)Math.Min(FingerprintBytes, fs.Length);
        var buf = new byte[n];
        fs.Position = fs.Length - n;
        fs.ReadExactly(buf);
        string id = Between(Encoding.Latin1.GetString(buf), "/ID", "<", '>');
        if (id.Length == 0)
        {
            fs.Position = 0;
            fs.ReadExactly(buf);
            id = Between(Encoding.Latin1.GetString(buf), "/ID", "<", '>');
        }
        return id.Length > 0 ? "pdf|" + id.ToUpperInvariant() : "none";
    }

    /// <summary>
    /// 取**最后一处** `tag … open` 与 <paramref name="close"/> 之间的值；
    /// open 必须紧跟在 tag 后 256 字符内，值只认十六进制字符（两种特征都是），否则当没有。
    /// </summary>
    private static string Between(string text, string tag, string open, char close)
    {
        for (int at = text.LastIndexOf(tag, StringComparison.Ordinal); at >= 0;
             at = at == 0 ? -1 : text.LastIndexOf(tag, at - 1, StringComparison.Ordinal))
        {
            int from = text.IndexOf(open, at + tag.Length,
                Math.Min(256, text.Length - at - tag.Length), StringComparison.Ordinal);
            if (from < 0) continue;
            from += open.Length;
            int to = from;
            while (to < text.Length && char.IsAsciiHexDigit(text[to])) to++;
            if (to > from && to < text.Length && text[to] == close) return text[from..to];
        }
        return "";
    }

    /// <summary>逐份比：PDF 要 ID 相同；pptx 任一类特征重合达到较少一边的一半就算同一份。</summary>
    internal static bool SameLineage(string before, string after)
    {
        // 兼容 Windows 写出的 \r\n：去掉 \r，避免行尾差异把同一份课件误判成另一份。
        var a = (before ?? "").Replace("\r", "").Split('\n');
        var b = (after ?? "").Replace("\r", "").Split('\n');
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
        {
            var x = a[i].Split('|');
            var y = b[i].Split('|');
            if (x.Length < 2 || x.Length != y.Length || x[0] != y[0]) return false;
            bool same = x[0] == "pdf"
                ? x[1].Length > 0 && x[1] == y[1]
                : x.Length == 3 && (HalfShared(x[1], y[1]) || HalfShared(x[2], y[2]));
            if (!same) return false;
        }
        return true;
    }

    private static bool HalfShared(string a, string b)
    {
        var x = new HashSet<string>(a.Split(',', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
        var y = new HashSet<string>(b.Split(',', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
        int less = Math.Min(x.Count, y.Count);
        x.IntersectWith(y);
        return less > 0 && x.Count * 2 >= less;
    }

    /// <summary>写进日志的短说明：换文件时能看出是文件缺失、不可读还是内容变了。</summary>
    public static string Describe(IReadOnlyList<string> paths)
    {
        if (paths == null || paths.Count == 0) return "empty";
        foreach (var p in paths)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            try
            {
                var fi = new FileInfo(p);
                if (!fi.Exists) return "missing";
                return $"{paths.Count} files, content-fingerprint";
            }
            catch { return "unreadable"; }
        }
        return "empty";
    }

    private static string SafeFullPath(string path)
    {
        try { return Path.GetFullPath(path).ToLowerInvariant(); }
        catch { return path.ToLowerInvariant(); }
    }
}
