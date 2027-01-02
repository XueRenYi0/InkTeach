// [职责] PDF/PPT 跨路径血缘索引：按路径无关内容指纹与文档特征识别改名/移动/复制副本。
// [测试] --unittest NoteLineage

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>
/// 文档/课件跨路径身份索引（落在对应仓库根下的 `index.v1.txt`）。
///
/// 用途：
///   · 文件改名 / 移动后，新路径能找回旧键下的板书（优先按路径无关内容指纹精确命中）；
///   · 同一份文件的复制副本（原路径仍在）只作为“候选原件”，默认不自动污染副本；
///   · 顺手改过再另存（改名 + 增删页）时，PDF 用 `/ID` 或页指纹、PPT 用延续性特征再认一次。
///
/// 格式：每条一行，9 个字段用 `|` 分隔，字符串字段全部经过 <see cref="Uri.EscapeDataString"/> 转义。
/// 最长保留最近 <see cref="MaxEntries"/> 条（新写入置顶，超出裁掉尾部最旧条目）。
/// </summary>
internal static class NoteLineageIndex
{
    internal const string IndexFileName = "index.v1.txt";
    internal const int MaxEntries = 256;
    private const long FingerprintBytes = 64 * 1024;

    internal sealed class Entry
    {
        public string Key = "";
        public string SourcePath = "";
        public string FileName = "";
        public long FileSize;
        public string QuickHash = "";
        public string Lineage = "";
        public int PageCount;
        public long UpdatedUnix;
        public bool HasInk;
    }

    internal sealed class CandidateMatch
    {
        public Entry Entry;
        public bool OldStillExists;
        public bool ExactContent;
    }

    private static string IndexPath(string rootDir) => Path.Combine(rootDir ?? "", IndexFileName);

    internal static bool HasIndex(string rootDir)
        => !string.IsNullOrWhiteSpace(rootDir) && File.Exists(IndexPath(rootDir));

    /// <summary>路径无关的内容指纹：`size|headSha256|tailSha256`（首尾各 64KB，与 NoteSourceIdentity 同口径）。</summary>
    internal static string ContentFingerprintOf(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists) return "";
            using var fs = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read,
                                          FileShare.ReadWrite | FileShare.Delete);
            long size = fi.Length;
            int headLen = (int)Math.Min(FingerprintBytes, size);
            byte[] headBuf = new byte[headLen];
            int read = 0;
            while (read < headLen)
            {
                int got = fs.Read(headBuf, read, headLen - read);
                if (got <= 0) break;
                read += got;
            }
            string head = Convert.ToHexString(SHA256.HashData(headBuf.AsSpan(0, read)));

            long tailStart = Math.Max(0, size - FingerprintBytes);
            fs.Seek(tailStart, SeekOrigin.Begin);
            int tailLen = (int)Math.Min(FingerprintBytes, size);
            byte[] tailBuf = new byte[tailLen];
            read = 0;
            while (read < tailLen)
            {
                int got = fs.Read(tailBuf, read, tailLen - read);
                if (got <= 0) break;
                read += got;
            }
            string tail = Convert.ToHexString(SHA256.HashData(tailBuf.AsSpan(0, read)));
            return size.ToString(CultureInfo.InvariantCulture) + "|" + head + "|" + tail;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[血缘索引] 内容指纹读取失败：" + ex.Message);
            return "";
        }
    }

    /// <summary>PDF 血缘：`pdf|/ID|前16页指纹摘要`（每页 `hashH:hashV`，空页记 `0:0`）。</summary>
    internal static string BuildPdfLineage(string path, IReadOnlyList<DocPageFp> fps)
    {
        string full = string.IsNullOrWhiteSpace(path) ? "" : NoteSourceIdentity.LineageOf(new[] { path });
        string id = full.StartsWith("pdf|", StringComparison.Ordinal) ? full.Substring(4) : "";
        var sb = new StringBuilder("pdf|").Append(id).Append('|');
        if (fps != null)
        {
            int n = Math.Min(16, fps.Count);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(',');
                var fp = fps[i];
                if (fp.IsBlank)
                {
                    sb.Append("0:0");
                }
                else
                {
                    sb.Append(fp.HashH.ToString("x16", CultureInfo.InvariantCulture))
                      .Append(':')
                      .Append(fp.HashV.ToString("x16", CultureInfo.InvariantCulture));
                }
            }
        }
        return sb.ToString();
    }

    /// <summary>PPT 血缘直接沿用 NoteSourceIdentity 的延续性特征（creationId + 页/媒体 CRC）。</summary>
    internal static string BuildPptLineage(string path)
        => string.IsNullOrWhiteSpace(path) ? "" : NoteSourceIdentity.LineageOf(new[] { path });

    /// <summary>写入/更新一条索引：同 Key 置顶，最多保留最近 256 条，原子换名落盘。返回是否落盘成功。</summary>
    internal static bool Upsert(string rootDir, Entry entry)
    {
        if (string.IsNullOrWhiteSpace(rootDir) || entry == null || string.IsNullOrWhiteSpace(entry.Key)) return false;
        try
        {
            var list = Load(rootDir);
            list.RemoveAll(e => string.Equals(e.Key, entry.Key, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, entry);
            if (list.Count > MaxEntries) list.RemoveRange(MaxEntries, list.Count - MaxEntries);
            Save(rootDir, list);
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[血缘索引] 更新失败：" + ex.Message);
            return false;
        }
    }

    internal static List<Entry> Load(string rootDir)
    {
        var list = new List<Entry>();
        if (string.IsNullOrWhiteSpace(rootDir)) return list;
        try
        {
            string path = IndexPath(rootDir);
            if (!File.Exists(path)) return list;
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var e = ParseLine(raw);
                if (e != null) list.Add(e);
            }
        }
        catch (Exception ex) { Console.WriteLine("[血缘索引] 读取失败（按空处理）：" + ex.Message); }
        return list;
    }

    /// <summary>
    /// 找最合适的候选原件：
    ///   优先级 1 = 路径无关内容指纹完全一致（改名/移动/复制的零延迟精确命中）；
    ///   优先级 2 = PPT 延续性一致，或 PDF `/ID` 相同 / 页指纹对齐为同一文档。
    /// </summary>
    internal static CandidateMatch FindBestCandidate(
        string rootDir, string excludeKey, string currentPath,
        string currentContentFp, string currentLineage,
        IReadOnlyList<DocPageFp> currentPdfFps, Func<string, bool> hasInkOnDisk)
    {
        if (string.IsNullOrWhiteSpace(rootDir)) return null;
        var list = Load(rootDir);
        if (list.Count == 0) return null;

        if (!string.IsNullOrEmpty(currentContentFp))
        {
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (!Eligible(e, excludeKey, hasInkOnDisk)) continue;
                if (string.Equals(e.QuickHash, currentContentFp, StringComparison.Ordinal))
                    return MakeMatch(e, exactContent: true);
            }
        }

        bool currentIsPpt = IsPptLineage(currentLineage);
        string currentPdfId = PdfIdOf(currentLineage);
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            if (!Eligible(e, excludeKey, hasInkOnDisk)) continue;
            if (currentIsPpt || IsPptLineage(e.Lineage))
            {
                if (currentIsPpt && IsPptLineage(e.Lineage)
                    && !string.IsNullOrEmpty(currentLineage)
                    && NoteSourceIdentity.SameLineage(e.Lineage, currentLineage))
                    return MakeMatch(e, exactContent: false);
                continue;
            }
            if (!IsPdfLineage(e.Lineage) || !IsPdfLineage(currentLineage)) continue;
            string oldId = PdfIdOf(e.Lineage);
            if (!string.IsNullOrEmpty(oldId) && !string.IsNullOrEmpty(currentPdfId)
                && string.Equals(oldId, currentPdfId, StringComparison.OrdinalIgnoreCase))
                return MakeMatch(e, exactContent: false);
            if (currentPdfFps != null && currentPdfFps.Count > 0
                && PdfPagesSameDocument(e.Lineage, currentPdfFps))
                return MakeMatch(e, exactContent: false);
        }
        return null;
    }

    private static bool Eligible(Entry e, string excludeKey, Func<string, bool> hasInkOnDisk)
    {
        if (e == null || !e.HasInk || string.IsNullOrEmpty(e.Key)) return false;
        if (!string.IsNullOrEmpty(excludeKey)
            && string.Equals(e.Key, excludeKey, StringComparison.OrdinalIgnoreCase)) return false;
        if (hasInkOnDisk != null)
        {
            try { if (!hasInkOnDisk(e.Key)) return false; }
            catch { return false; /* 回调失败按不可用处理 */ }
        }
        return true;
    }

    private static CandidateMatch MakeMatch(Entry e, bool exactContent)
    {
        bool oldExists = false;
        try { oldExists = !string.IsNullOrWhiteSpace(e.SourcePath) && File.Exists(e.SourcePath); }
        catch { /* 路径读不到按已消失处理 */ }
        return new CandidateMatch { Entry = e, OldStillExists = oldExists, ExactContent = exactContent };
    }

    private static bool IsPdfLineage(string s)
        => !string.IsNullOrEmpty(s) && s.StartsWith("pdf|", StringComparison.Ordinal);

    private static bool IsPptLineage(string s)
        => !string.IsNullOrEmpty(s) && s.StartsWith("pptx|", StringComparison.Ordinal);

    private static string PdfIdOf(string lineage)
    {
        if (!IsPdfLineage(lineage)) return "";
        int end = lineage.IndexOf('|', 4);
        return end < 0 ? lineage.Substring(4) : lineage.Substring(4, end - 4);
    }

    private static bool PdfPagesSameDocument(string lineage, IReadOnlyList<DocPageFp> currentFps)
    {
        var oldKeys = ParsePdfPageKeys(lineage);
        if (oldKeys == null || oldKeys.Count == 0 || currentFps == null || currentFps.Count == 0)
            return false;
        var unit = new RectF { MinX = 0f, MinY = 0f, MaxX = 1f, MaxY = 1f };
        var oldPages = new List<OldPageInfo>(oldKeys.Count);
        for (int i = 0; i < oldKeys.Count; i++)
            oldPages.Add(new OldPageInfo { Index = i, Fp = oldKeys[i], Rect = unit, StrokeCount = 0 });
        var newPages = new List<NewPageInfo>(currentFps.Count);
        for (int i = 0; i < currentFps.Count; i++)
        {
            var fp = currentFps[i];
            newPages.Add(new NewPageInfo
            {
                Index = i,
                Fp = new DocPageFp(fp.HashH, fp.HashV, fp.IsBlank, 1f),
                Rect = unit,
            });
        }
        var align = DocPageAligner.Align(oldPages, newPages, exactPdfIdMatch: false);
        return align.IsSameDocument;
    }

    private static List<DocPageFp> ParsePdfPageKeys(string lineage)
    {
        if (!IsPdfLineage(lineage)) return null;
        var parts = lineage.Split('|');
        if (parts.Length < 3 || parts[2].Length == 0) return null;
        var list = new List<DocPageFp>();
        foreach (string token in parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = token.IndexOf(':');
            if (colon <= 0) continue;
            if (!ulong.TryParse(token.AsSpan(0, colon), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out ulong hh)) continue;
            if (!ulong.TryParse(token.AsSpan(colon + 1), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out ulong hv)) continue;
            list.Add(new DocPageFp(hh, hv, hh == 0 && hv == 0, 1f));
        }
        return list;
    }

    private static void Save(string rootDir, List<Entry> list)
    {
        Directory.CreateDirectory(rootDir);
        var sb = new StringBuilder(list.Count * 192);
        foreach (var e in list) sb.Append(FormatLine(e)).Append('\n');
        string path = IndexPath(rootDir);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }

    private static string FormatLine(Entry e)
    {
        return string.Join("|",
            Uri.EscapeDataString(e.Key ?? ""),
            Uri.EscapeDataString(e.SourcePath ?? ""),
            Uri.EscapeDataString(e.FileName ?? ""),
            e.FileSize.ToString(CultureInfo.InvariantCulture),
            Uri.EscapeDataString(e.QuickHash ?? ""),
            Uri.EscapeDataString(e.Lineage ?? ""),
            e.PageCount.ToString(CultureInfo.InvariantCulture),
            e.UpdatedUnix.ToString(CultureInfo.InvariantCulture),
            e.HasInk ? "1" : "0");
    }

    private static Entry ParseLine(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw[0] == '#') return null;
        var f = raw.Split('|');
        if (f.Length < 9) return null;
        if (!long.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long size)) return null;
        if (!int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int pages)) return null;
        if (!long.TryParse(f[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out long updated)) return null;
        try
        {
            return new Entry
            {
                Key = Uri.UnescapeDataString(f[0]),
                SourcePath = Uri.UnescapeDataString(f[1]),
                FileName = Uri.UnescapeDataString(f[2]),
                FileSize = size,
                QuickHash = Uri.UnescapeDataString(f[4]),
                Lineage = Uri.UnescapeDataString(f[5]),
                PageCount = pages,
                UpdatedUnix = updated,
                HasInk = f[8] == "1" || string.Equals(f[8], "true", StringComparison.OrdinalIgnoreCase),
            };
        }
        catch { return null; /* 坏转义条目跳过，不影响其它条目 */ }
    }
}
