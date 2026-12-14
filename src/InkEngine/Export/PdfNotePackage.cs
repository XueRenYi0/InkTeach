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
    /// <summary>v2 = 带 base.pdf；v1 只可看（重开因会叠墨，不回编，提示重新导出）。</summary>
    public const int Version = 2;

    internal sealed class PageEntry
    {
        public int ExportIndex;
        public int SourceIndex;
        public float X, Y, W, H;          // 导出时的画布页矩形（物理像素）
        public float PageW, PageH;        // PDF 页尺寸（点）
        public int Start, Count;          // notes 里的切片
    }

    internal sealed class Manifest
    {
        public int Version;
        public string SourceName = "";
        public int SourcePages;
        public int Dpi;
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
            w.WriteString("created", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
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
                if (p.W <= 0f || p.H <= 0f || p.PageW <= 0f || p.PageH <= 0f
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
