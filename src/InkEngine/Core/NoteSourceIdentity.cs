// [职责] 笔记缓存的源文件身份：路径相同但文件被换掉时，拒绝继承旧笔记。
// [测试] --notetest

using System.Globalization;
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
