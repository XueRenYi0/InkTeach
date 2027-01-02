// [职责] 导出 PDF 的“干净底页”回读：解到临时文件，供回编时渲染（避免压平层与可编辑层叠加）。
// [测试] --pdfduptest / --pdftest

using System.Globalization;

namespace InkEngine;

/// <summary>
/// 10.5.2 起导出的 PDF 同时带 `inkteach.base.pdf`（原页、不含批注）。
/// 主 PDF 仍把批注压进页面给其他软件看；InkTeach 回编时只渲染干净底页，
/// 所以移动/擦除可编辑对象后不会留下“下面还有一层”的压平墨迹。
/// </summary>
internal static class PdfCleanBase
{
    private const string ExternalModifiedReason = "导出 PDF 已被外部编辑器修改，直接显示最新页面";

    public static bool TryPrepare(PdfiumDoc exported, out PdfiumDoc renderDoc,
                                  out string tempPath, out string reason,
                                  string exportedPath = null)
    {
        renderDoc = null;
        tempPath = null;
        reason = null;
        if (exported == null) return false;
        if (!exported.TryReadAttachment(PdfNotePackage.ManifestName, out var manifestBytes))
            return false;   // 普通 PDF：静默
        if (!PdfNotePackage.TryParse(manifestBytes, out var manifest))
        {
            reason = "内嵌清单损坏，无法确认底页";
            return false;
        }
        if (manifest.Version < PdfNotePackage.CleanBaseVersion)
        {
            reason = "这是旧版导出的 PDF（没有干净底页），请用 10.5.2+ 重新导出";
            return false;
        }
        if (WasExternallyModified(exported, manifest, exportedPath))
        {
            reason = ExternalModifiedReason;
            return false;
        }
        if (!exported.TryReadAttachment(PdfNotePackage.BaseName, out var baseBytes) || baseBytes.Length == 0)
        {
            reason = "内嵌底页缺失，请重新导出";
            return false;
        }

        string temp = TempRoot.Combine("inkteach-base-" + Guid.NewGuid().ToString("N") + ".pdf");
        PdfiumDoc clean = null;
        try
        {
            File.WriteAllBytes(temp, baseBytes);
            if (!Pdfium.Open(temp, out clean, out string err))
            {
                reason = "内嵌底页打不开：" + err;
                return false;
            }
            if (clean.PageCount != exported.PageCount)
            {
                reason = $"底页页数不对：{clean.PageCount} / {exported.PageCount}";
                return false;
            }
            for (int i = 0; i < clean.PageCount; i++)
            {
                var (bw, bh) = clean.Size(i);
                var (ew, eh) = exported.Size(i);
                if (Math.Abs(bw - ew) > 2f || Math.Abs(bh - eh) > 2f)
                {
                    reason = $"底页第 {i + 1} 页尺寸不对：{bw:F1}x{bh:F1} / {ew:F1}x{eh:F1}";
                    return false;
                }
            }
            renderDoc = clean;
            tempPath = temp;
            Console.WriteLine($"[PDF 导出] 回编使用内嵌干净底页（{clean.PageCount} 页）");
            return true;
        }
        catch (Exception ex)
        {
            reason = "解底页失败：" + ex.Message;
            return false;
        }
        finally
        {
            if (renderDoc == null)
            {
                clean?.Dispose();
                try { if (File.Exists(temp)) File.Delete(temp); } catch { /* 失败清理不阻塞打开 */ }
            }
        }
    }

    /// <summary>
    /// 外部编辑器改过导出 PDF 的三道检测：Creator 被换 / ModDate 与导出时刻差太远 / 出现增量更新 EOF。
    /// 任一命中都拒绝旧底页，让打开流程直接显示主 PDF 的最新页面。
    /// </summary>
    private static bool WasExternallyModified(PdfiumDoc exported, PdfNotePackage.Manifest manifest,
                                              string exportedPath)
    {
        if (exported.TryGetMetaText("Creator", out string creator)
            && creator.Length > 0
            && creator.IndexOf("InkTeach", StringComparison.OrdinalIgnoreCase) < 0)
            return true;

        if (exported.TryGetMetaText("ModDate", out string modText)
            && TryParsePdfDate(modText, out DateTime modUtc)
            && manifest.CreatedUtc is DateTime created
            && Math.Abs((modUtc - created).TotalSeconds) > 300)
            return true;

        if (!string.IsNullOrEmpty(exportedPath) && HasMultipleEofMarkers(exportedPath))
            return true;
        return false;
    }

    /// <summary>PDF 标准日期 `D:YYYYMMDDHHmmSSOHH'mm'` → UTC。解析失败返回 false。</summary>
    internal static bool TryParsePdfDate(string text, out DateTime utc)
    {
        utc = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        string s = text.Trim();
        if (s.StartsWith("D:", StringComparison.Ordinal)) s = s.Substring(2);
        if (s.Length < 14) return false;
        for (int i = 0; i < 14; i++)
            if (s[i] < '0' || s[i] > '9') return false;
        int year = int.Parse(s.Substring(0, 4), CultureInfo.InvariantCulture);
        int month = int.Parse(s.Substring(4, 2), CultureInfo.InvariantCulture);
        int day = int.Parse(s.Substring(6, 2), CultureInfo.InvariantCulture);
        int hour = int.Parse(s.Substring(8, 2), CultureInfo.InvariantCulture);
        int minute = int.Parse(s.Substring(10, 2), CultureInfo.InvariantCulture);
        int second = int.Parse(s.Substring(12, 2), CultureInfo.InvariantCulture);
        if (month < 1 || month > 12 || day < 1 || day > 31 || hour > 23 || minute > 59 || second > 59)
            return false;
        int offsetMin = 0;
        string rest = s.Substring(14);
        if (rest.Length >= 1 && (rest[0] == '+' || rest[0] == '-'))
        {
            int sign = rest[0] == '+' ? 1 : -1;
            int oh = 0, om = 0;
            if (rest.Length >= 3 && int.TryParse(rest.Substring(1, 2), out oh))
            {
                int q = rest.IndexOf('\'');
                if (q > 3)
                    int.TryParse(rest.AsSpan(4, Math.Min(2, q - 4)), out om);
                offsetMin = sign * (oh * 60 + om);
            }
        }
        try
        {
            var dt = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc);
            utc = dt.AddMinutes(-offsetMin);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    /// <summary>
    /// 是否为增量更新（顶层 PDF 语法里出现多个 `%%EOF`）。
    /// 跳过 `stream ... endstream` 内部字节：内嵌附件 PDF 自己也有 `%%EOF`，
    /// 不能把正常全量导出误判成外部增量修改。
    /// </summary>
    private static bool HasMultipleEofMarkers(string path)
    {
        try
        {
            byte[] data;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                           FileShare.ReadWrite | FileShare.Delete))
            {
                if (fs.Length <= 0 || fs.Length > 64L * 1024 * 1024) return false;
                data = new byte[(int)fs.Length];
                int read = 0;
                while (read < data.Length)
                {
                    int got = fs.Read(data, read, data.Length - read);
                    if (got <= 0) break;
                    read += got;
                }
                if (read != data.Length) return false;
            }

            int count = 0;
            bool inStream = false;
            for (int i = 0; i + 5 <= data.Length; i++)
            {
                if (!inStream)
                {
                    if (data[i] == '%' && data[i + 1] == '%' && data[i + 2] == 'E'
                        && data[i + 3] == 'O' && data[i + 4] == 'F')
                    {
                        count++;
                        if (count > 1) return true;
                        i += 4;
                        continue;
                    }
                    if (i + 6 <= data.Length && data[i] == 's' && data[i + 1] == 't'
                        && data[i + 2] == 'r' && data[i + 3] == 'e' && data[i + 4] == 'a'
                        && data[i + 5] == 'm' && IsStreamKeyword(data, i))
                    {
                        int dataStart = i + 6;
                        if (dataStart < data.Length && data[dataStart] == '\r') dataStart++;
                        if (dataStart < data.Length && data[dataStart] == '\n') dataStart++;
                        if (TryReadDirectStreamLength(data, i, out int len)
                            && len >= 0 && (long)dataStart + len <= data.Length)
                        {
                            i = dataStart + len - 1;
                            continue;
                        }
                        inStream = true;
                        i += 5;
                    }
                }
                else if (i + 9 <= data.Length && data[i] == 'e' && data[i + 1] == 'n'
                    && data[i + 2] == 'd' && data[i + 3] == 's' && data[i + 4] == 't'
                    && data[i + 5] == 'r' && data[i + 6] == 'e' && data[i + 7] == 'a'
                    && data[i + 8] == 'm')
                {
                    inStream = false;
                    i += 8;
                }
            }
            return false;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PDF 导出] 扫描增量保存标记失败（按未修改）：" + ex.Message);
            return false;
        }
    }

    private static bool IsStreamKeyword(byte[] data, int i)
    {
        byte prev = i > 0 ? data[i - 1] : (byte)'\n';
        if (prev != '\n' && prev != '\r' && prev != ' ' && prev != '\t' && prev != '>') return false;
        int after = i + 6;
        if (after >= data.Length) return false;
        return data[after] == '\r' || data[after] == '\n';
    }

    /// <summary>从 stream 关键字前最近的字典里读直接数值 `/Length N`（间接引用时返回 false 走兜底）。</summary>
    private static bool TryReadDirectStreamLength(byte[] data, int streamIndex, out int length)
    {
        length = 0;
        int lo = Math.Max(0, streamIndex - 1024);
        int best = -1;
        for (int i = streamIndex - 8; i >= lo; i--)
        {
            if (data[i] == '/' && data[i + 1] == 'L' && data[i + 2] == 'e'
                && data[i + 3] == 'n' && data[i + 4] == 'g' && data[i + 5] == 't'
                && data[i + 6] == 'h' && (i + 7 >= streamIndex || IsDelimiter(data[i + 7])))
            { best = i; break; }
        }
        if (best < 0) return false;
        int p = best + 7;
        while (p < streamIndex && (data[p] == ' ' || data[p] == '\t' || data[p] == '\r' || data[p] == '\n')) p++;
        int start = p;
        long val = 0;
        while (p < streamIndex && data[p] >= (byte)'0' && data[p] <= (byte)'9')
        {
            val = val * 10 + (data[p] - (byte)'0');
            if (val > 64L * 1024 * 1024) return false;
            p++;
        }
        if (p == start) return false;
        while (p < streamIndex && (data[p] == ' ' || data[p] == '\t')) p++;
        // `/Length 12 0 R` 是间接引用，不在此处理。
        if (p < streamIndex && (data[p] == 'R'
            || (data[p] >= (byte)'0' && data[p] <= (byte)'9'))) return false;
        length = (int)val;
        return true;
    }

    private static bool IsDelimiter(byte c)
        => c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '/' || c == '<' || c == '>' || c == ']';
}
