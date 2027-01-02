// [职责] 导出 PDF 内嵌的“可回编笔记包”格式：manifest + notes 两个附件。
// [测试] --pdftest

using System.Globalization;
using System.Text.Json;

namespace InkEngine;

/// <summary>
/// 导出 PDF 的“笔记包”格式（A/B 两层的 B 层）。
///
/// **为什么用两个附件**：manifest 是小 JSON，方便人看/排查；notes 就是原来的 `.inkb`，
/// 可以单独抽出来用 InkTeach 打开。合并成一个自定义二进制固然也行，但出问题时
/// “哪一层坏了”就说不清。
///
/// **兼容原则**：读不到 / 版本不认 / 页数或页尺寸对不上 → 一律当普通 PDF（A）；
/// 绝不让一个坏附件把文档打开流程炸掉。
/// </summary>
internal static class PdfNotePackage
{
    public const string ManifestName = "inkteach.manifest.json";
    public const string NotesName = "inkteach.notes.inkb";
    /// <summary>干净底页：回编时用它渲染，避免把压平的 A 层墨迹和可编辑 B 层叠在一起。</summary>
    public const string BaseName = "inkteach.base.pdf";
    /// <summary>v1 只可看；v2 起带 base.pdf（回编渲染干净底页）。旧版客户端仍按 2 判断底页能力。</summary>
    public const int CleanBaseVersion = 2;
    /// <summary>
    /// v3 = manifest 记录扩展页字段（fw/fh/bl/br/bt/bb）。只有页外墨迹真的扩展了
    /// MediaBox 的导出才写 v3；普通导出仍写 v2，旧客户端还能正常回编。
    /// 旧客户端看到 v3 会整包拒绝、退回只看主 PDF（墨迹仍可见），
    /// 不会再把扩展过 MediaBox 的底页误当成“尺寸对不上”的白页。
    /// 新客户端能读 v1/v2/v3。
    /// </summary>
    public const int Version = 3;

    internal sealed class PageEntry
    {
        public int ExportIndex;
        public int SourceIndex;
        public float X, Y, W, H;          // 导出时的原始画布页矩形（物理像素）
        public float PageW, PageH;        // 原始 PDF 页尺寸（点，未含页外墨迹扩展）
        public float FinalW, FinalH;      // 最终 PDF 页尺寸（点，含 MediaBox 扩展）
        public float BleedL, BleedR, BleedT, BleedB; // 原始页四周扩展的 PDF 点边距
        public int Start, Count;          // notes 里的切片
    }

    internal sealed class Manifest
    {
        public int Version;
        public string SourceName = "";
        public int SourcePages;
        public int Dpi;
        /// <summary>导出时刻（UTC）；解析可选 "created" 字段，向后兼容老清单。</summary>
        public DateTime? CreatedUtc;
        public readonly List<PageEntry> Pages = new();
    }

    public static byte[] Build(Manifest m)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteNumber("v", m.Version);
            w.WriteString("app", "InkTeach");
            DateTime created = m.CreatedUtc?.ToUniversalTime() ?? DateTime.UtcNow;
            m.CreatedUtc = created;
            w.WriteString("created", created.ToString("o", CultureInfo.InvariantCulture));
            w.WriteNumber("dpi", m.Dpi);
            w.WriteStartObject("source");
            w.WriteString("name", m.SourceName ?? "");
            w.WriteNumber("pages", m.SourcePages);
            w.WriteEndObject();
            w.WriteStartArray("pages");
            foreach (var p in m.Pages)
            {
                w.WriteStartObject();
                w.WriteNumber("i", p.ExportIndex);
                w.WriteNumber("src", p.SourceIndex);
                w.WriteNumber("x", p.X);
                w.WriteNumber("y", p.Y);
                w.WriteNumber("w", p.W);
                w.WriteNumber("h", p.H);
                w.WriteNumber("pw", p.PageW);
                w.WriteNumber("ph", p.PageH);
                w.WriteNumber("fw", p.FinalW);
                w.WriteNumber("fh", p.FinalH);
                w.WriteNumber("bl", p.BleedL);
                w.WriteNumber("br", p.BleedR);
                w.WriteNumber("bt", p.BleedT);
                w.WriteNumber("bb", p.BleedB);
                w.WriteNumber("start", p.Start);
                w.WriteNumber("count", p.Count);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static bool TryParse(byte[] json, out Manifest m)
    {
        m = null;
        if (json == null || json.Length == 0) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;
            if (!root.TryGetProperty("v", out var v)) return false;
            int version = v.GetInt32();
            if (version < 1 || version > Version) return false;

            var result = new Manifest
            {
                Version = version,
                SourceName = root.TryGetProperty("source", out var src) && src.ValueKind == JsonValueKind.Object
                    && src.TryGetProperty("name", out var nm) ? (nm.GetString() ?? "") : "",
                SourcePages = root.TryGetProperty("source", out var src2) && src2.ValueKind == JsonValueKind.Object
                    && src2.TryGetProperty("pages", out var pc) ? pc.GetInt32() : 0,
                Dpi = root.TryGetProperty("dpi", out var dp) ? dp.GetInt32() : 200,
            };
            if (root.TryGetProperty("created", out var cr) && cr.ValueKind == JsonValueKind.String
                && DateTime.TryParse(cr.GetString(), CultureInfo.InvariantCulture,
                                     DateTimeStyles.RoundtripKind, out var created))
                result.CreatedUtc = created.ToUniversalTime();
            if (!root.TryGetProperty("pages", out var pages) || pages.ValueKind != JsonValueKind.Array)
                return false;

            foreach (var e in pages.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) return false;
                var p = new PageEntry
                {
                    ExportIndex = e.GetProperty("i").GetInt32(),
                    SourceIndex = e.GetProperty("src").GetInt32(),
                    X = e.GetProperty("x").GetSingle(),
                    Y = e.GetProperty("y").GetSingle(),
                    W = e.GetProperty("w").GetSingle(),
                    H = e.GetProperty("h").GetSingle(),
                    PageW = e.GetProperty("pw").GetSingle(),
                    PageH = e.GetProperty("ph").GetSingle(),
                    Start = e.GetProperty("start").GetInt32(),
                    Count = e.GetProperty("count").GetInt32(),
                };
                // 旧版 manifest 没有扩展页字段：最终尺寸等于原始尺寸，边距为 0。
                p.FinalW = e.TryGetProperty("fw", out var fw) ? fw.GetSingle() : p.PageW;
                p.FinalH = e.TryGetProperty("fh", out var fh) ? fh.GetSingle() : p.PageH;
                p.BleedL = e.TryGetProperty("bl", out var bl) ? bl.GetSingle() : 0f;
                p.BleedR = e.TryGetProperty("br", out var br) ? br.GetSingle() : 0f;
                p.BleedT = e.TryGetProperty("bt", out var bt) ? bt.GetSingle() : 0f;
                p.BleedB = e.TryGetProperty("bb", out var bb) ? bb.GetSingle() : 0f;
                if (p.W <= 0f || p.H <= 0f || p.PageW <= 0f || p.PageH <= 0f
                    || p.FinalW <= 0f || p.FinalH <= 0f
                    || p.BleedL < 0f || p.BleedR < 0f || p.BleedT < 0f || p.BleedB < 0f
                    || p.Start < 0 || p.Count < 0) return false;
                result.Pages.Add(p);
            }
            if (result.Pages.Count == 0) return false;
            m = result;
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PDF 导出] 内嵌清单解析失败（按普通 PDF）：" + ex.Message);
            return false;
        }
    }
}
