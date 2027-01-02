// [职责] PPT 带板书导出的 OpenXML 构造器：生成原生 InkML 部件与 DrawingML 矢量兜底组。
// [测试] --unittest PptInkExport_

using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using System.Xml.Linq;
using Vortice.Mathematics;

namespace InkEngine;

internal static class PptInkExportXml
{
    private static readonly XNamespace NsP = "http://schemas.openxmlformats.org/presentationml/2006/main";
    private static readonly XNamespace NsA = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace NsR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace NsMc = "http://schemas.openxmlformats.org/markup-compatibility/2006";
    private static readonly XNamespace NsP14 = "http://schemas.microsoft.com/office/powerpoint/2010/main";
    private static readonly XNamespace NsCt = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace NsRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace NsInkMl = "http://www.w3.org/2003/InkML";
    private static readonly XNamespace NsMsInk = "http://schemas.microsoft.com/ink/2010/main";

    private const string InkRelType = "http://schemas.microsoft.com/office/2007/relationships/ink";
    private const string InkContentType = "application/inkml+xml";
    private const double EmuPerHimetric = 360.0; // 914400 / 2540

    internal static (long Cx, long Cy, List<PptInkExport.SlideMeta> Slides) ReadPresentationMeta(
        ZipArchive zip, long defaultCx, long defaultCy)
    {
        long cx = defaultCx, cy = defaultCy;
        var slides = new List<PptInkExport.SlideMeta>();

        var presEntry = zip.GetEntry("ppt/presentation.xml");
        var relsEntry = zip.GetEntry("ppt/_rels/presentation.xml.rels");
        if (presEntry == null || relsEntry == null) return (cx, cy, slides);

        var presDoc = LoadXmlEntry(presEntry);
        var relsDoc = LoadXmlEntry(relsEntry);

        var sldSz = presDoc.Root?.Element(NsP + "sldSz");
        if (sldSz != null)
        {
            if (long.TryParse((string)sldSz.Attribute("cx"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long vcx) && vcx > 0)
                cx = vcx;
            if (long.TryParse((string)sldSz.Attribute("cy"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long vcy) && vcy > 0)
                cy = vcy;
        }

        var relTarget = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var rel in relsDoc.Root?.Elements(NsRel + "Relationship") ?? Enumerable.Empty<XElement>())
        {
            string id = (string)rel.Attribute("Id");
            string target = (string)rel.Attribute("Target");
            if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(target))
                relTarget[id] = NormalizePptPartPath(target);
        }

        int idx = 1;
        var sldIdLst = presDoc.Root?.Element(NsP + "sldIdLst");
        foreach (var sldId in sldIdLst?.Elements(NsP + "sldId") ?? Enumerable.Empty<XElement>())
        {
            int.TryParse((string)sldId.Attribute("id"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int sid);
            string rid = (string)sldId.Attribute(NsR + "id");
            if (!string.IsNullOrEmpty(rid) && relTarget.TryGetValue(rid, out string partPath))
                slides.Add(new PptInkExport.SlideMeta(idx, sid, partPath));
            idx++;
        }

        return (cx, cy, slides);
    }

    internal static string AddInkRelationship(ZipArchive srcZip, string relsZipPath, string target, out string relsXml)
    {
        var existing = srcZip.GetEntry(relsZipPath);
        var relsDoc = existing != null
            ? LoadXmlEntry(existing)
            : new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), new XElement(NsRel + "Relationships"));

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rel in relsDoc.Root?.Elements(NsRel + "Relationship") ?? Enumerable.Empty<XElement>())
        {
            string id = (string)rel.Attribute("Id");
            if (!string.IsNullOrEmpty(id)) used.Add(id);
        }

        string rId = "rIdInkTeach" + Guid.NewGuid().ToString("N")[..6];
        for (int n = 1; n < 100000; n++)
        {
            string cand = $"rIdInkTeach{n}";
            if (!used.Contains(cand)) { rId = cand; break; }
        }

        relsDoc.Root!.Add(new XElement(NsRel + "Relationship",
            new XAttribute("Id", rId),
            new XAttribute("Type", InkRelType),
            new XAttribute("Target", target)));
        relsXml = SerializeXml(relsDoc);
        return rId;
    }

    internal static string BuildInkMlXml(List<Stroke> strokes, in PptInkExport.SlideViewport vp, long slideCx, long slideCy)
    {
        var brushes = new List<XElement>();
        var traces = new List<XElement>();
        int idx = 0;

        foreach (var s in strokes)
        {
            var polylines = ExtractPolylines(s, vp, slideCx, slideCy, out long widthEmu);
            if (polylines.Count == 0) continue;

            string brushId = $"br{idx++}";
            long hiW = Math.Max(20L, (long)Math.Round(widthEmu / EmuPerHimetric));
            double transparency = Math.Clamp(1.0 - s.Color.A, 0.0, 1.0);
            bool isHighlighter = s.Tool == Tool.Highlighter || s.Color.A < 0.85f;

            brushes.Add(new XElement(NsInkMl + "brush",
                new XAttribute(XNamespace.Xml + "id", brushId),
                new XElement(NsInkMl + "brushProperty", new XAttribute("name", "width"),
                    new XAttribute("value", hiW.ToString(CultureInfo.InvariantCulture)), new XAttribute("units", "himetric")),
                new XElement(NsInkMl + "brushProperty", new XAttribute("name", "height"),
                    new XAttribute("value", hiW.ToString(CultureInfo.InvariantCulture)), new XAttribute("units", "himetric")),
                new XElement(NsInkMl + "brushProperty", new XAttribute("name", "color"),
                    new XAttribute("value", "#" + ToHexRgb(s.Color))),
                new XElement(NsInkMl + "brushProperty", new XAttribute("name", "transparency"),
                    new XAttribute("value", transparency.ToString("0.###", CultureInfo.InvariantCulture))),
                new XElement(NsInkMl + "brushProperty", new XAttribute("name", "tip"),
                    new XAttribute("value", isHighlighter ? "rectangle" : "ellipse")),
                new XElement(NsInkMl + "brushProperty", new XAttribute("name", "rasterOp"),
                    new XAttribute("value", isHighlighter ? "maskPen" : "copyPen")),
                new XElement(NsInkMl + "brushProperty", new XAttribute("name", "ignorePressure"),
                    new XAttribute("value", "true"))));

            foreach (var pl in polylines)
            {
                var sb = new StringBuilder(pl.Count * 14);
                for (int i = 0; i < pl.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    long hx = (long)Math.Round(pl[i].EmuX / EmuPerHimetric);
                    long hy = (long)Math.Round(pl[i].EmuY / EmuPerHimetric);
                    sb.Append(hx.ToString(CultureInfo.InvariantCulture)).Append(' ')
                      .Append(hy.ToString(CultureInfo.InvariantCulture));
                }
                traces.Add(new XElement(NsInkMl + "trace",
                    new XAttribute("contextRef", "#ctx0"),
                    new XAttribute("brushRef", "#" + brushId),
                    sb.ToString()));
            }
        }

        var defs = new XElement(NsInkMl + "definitions",
            new XElement(NsInkMl + "context",
                new XAttribute(XNamespace.Xml + "id", "ctx0"),
                new XElement(NsInkMl + "inkSource",
                    new XAttribute(XNamespace.Xml + "id", "src0"),
                    new XAttribute("manufacturer", "InkTeach"),
                    new XElement(NsInkMl + "traceFormat",
                        new XElement(NsInkMl + "channel", new XAttribute("name", "X"), new XAttribute("type", "integer"), new XAttribute("units", "himetric")),
                        new XElement(NsInkMl + "channel", new XAttribute("name", "Y"), new XAttribute("type", "integer"), new XAttribute("units", "himetric"))))));
        foreach (var b in brushes) defs.Add(b);

        var root = new XElement(NsInkMl + "ink",
            new XAttribute(XNamespace.Xmlns + "inkml", NsInkMl.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "msink", NsMsInk.NamespaceName),
            defs);
        foreach (var t in traces) root.Add(t);
        return SerializeXml(new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), root));
    }

    internal static void AppendInkOverlayToSlide(
        XDocument slideDoc, string inkRelId, List<Stroke> strokes,
        in PptInkExport.SlideViewport vp, long slideCx, long slideCy)
    {
        var spTree = slideDoc.Root?.Element(NsP + "cSld")?.Element(NsP + "spTree");
        if (spTree == null) return;

        uint nextId = FindMaxShapeId(slideDoc) + 1;
        var contentPart = new XElement(NsP + "contentPart",
            new XAttribute(NsR + "id", inkRelId),
            new XElement(NsP + "nvContentPartPr",
                new XElement(NsP + "cNvPr", new XAttribute("id", nextId++), new XAttribute("name", "InkTeach Board Ink")),
                new XElement(NsP + "cNvContentPartPr"),
                new XElement(NsP + "nvPr")),
            new XElement(NsP + "xfrm",
                new XElement(NsA + "off", new XAttribute("x", 0), new XAttribute("y", 0)),
                new XElement(NsA + "ext", new XAttribute("cx", slideCx), new XAttribute("cy", slideCy))));

        var fallbackGroup = BuildDrawingMlFallbackGroup(strokes, vp, slideCx, slideCy, ref nextId);

        // 追加到 spTree 末尾 = 最顶层，背景完全透明，且不被 p:timing 引用 = 不参与任何动画序列
        spTree.Add(new XElement(NsMc + "AlternateContent",
            new XAttribute(XNamespace.Xmlns + "mc", NsMc.NamespaceName),
            new XElement(NsMc + "Choice",
                new XAttribute(XNamespace.Xmlns + "p14", NsP14.NamespaceName),
                new XAttribute("Requires", "p14"),
                contentPart),
            new XElement(NsMc + "Fallback", fallbackGroup)));
    }

    private static XElement BuildDrawingMlFallbackGroup(
        List<Stroke> strokes, in PptInkExport.SlideViewport vp, long slideCx, long slideCy, ref uint nextId)
    {
        var grp = new XElement(NsP + "grpSp",
            new XElement(NsP + "nvGrpSpPr",
                new XElement(NsP + "cNvPr", new XAttribute("id", nextId++), new XAttribute("name", "InkTeach Board Ink Group")),
                new XElement(NsP + "cNvGrpSpPr"),
                new XElement(NsP + "nvPr")),
            new XElement(NsP + "grpSpPr",
                new XElement(NsA + "xfrm",
                    new XElement(NsA + "off", new XAttribute("x", 0), new XAttribute("y", 0)),
                    new XElement(NsA + "ext", new XAttribute("cx", slideCx), new XAttribute("cy", slideCy)),
                    new XElement(NsA + "chOff", new XAttribute("x", 0), new XAttribute("y", 0)),
                    new XElement(NsA + "chExt", new XAttribute("cx", slideCx), new XAttribute("cy", slideCy)))));

        foreach (var s in strokes)
        {
            var polylines = ExtractPolylines(s, vp, slideCx, slideCy, out long widthEmu);
            if (polylines.Count == 0) continue;
            string hex = ToHexRgb(s.Color);
            int alpha100k = Math.Clamp((int)Math.Round(s.Color.A * 100000.0), 1000, 100000);
            foreach (var pl in polylines)
                if (pl.Count > 0) grp.Add(BuildStrokeShape(pl, hex, alpha100k, widthEmu, ref nextId));
        }
        return grp;
    }

    private static XElement BuildStrokeShape(
        List<(long EmuX, long EmuY)> pl, string hex, int alpha100k, long widthEmu, ref uint nextId)
    {
        long minX = long.MaxValue, minY = long.MaxValue, maxX = long.MinValue, maxY = long.MinValue;
        foreach (var p in pl)
        {
            if (p.EmuX < minX) minX = p.EmuX;
            if (p.EmuY < minY) minY = p.EmuY;
            if (p.EmuX > maxX) maxX = p.EmuX;
            if (p.EmuY > maxY) maxY = p.EmuY;
        }
        long bw = Math.Max(1L, maxX - minX);
        long bh = Math.Max(1L, maxY - minY);

        var pathEl = new XElement(NsA + "path", new XAttribute("w", bw), new XAttribute("h", bh));
        pathEl.Add(new XElement(NsA + "moveTo",
            new XElement(NsA + "pt", new XAttribute("x", pl[0].EmuX - minX), new XAttribute("y", pl[0].EmuY - minY))));
        if (pl.Count == 1)
        {
            pathEl.Add(new XElement(NsA + "lnTo",
                new XElement(NsA + "pt", new XAttribute("x", pl[0].EmuX - minX + 1), new XAttribute("y", pl[0].EmuY - minY))));
        }
        else
        {
            for (int i = 1; i < pl.Count; i++)
                pathEl.Add(new XElement(NsA + "lnTo",
                    new XElement(NsA + "pt", new XAttribute("x", pl[i].EmuX - minX), new XAttribute("y", pl[i].EmuY - minY))));
        }

        var clr = new XElement(NsA + "srgbClr", new XAttribute("val", hex));
        if (alpha100k < 100000) clr.Add(new XElement(NsA + "alpha", new XAttribute("val", alpha100k)));

        return new XElement(NsP + "sp",
            new XElement(NsP + "nvSpPr",
                new XElement(NsP + "cNvPr", new XAttribute("id", nextId++), new XAttribute("name", "InkStroke")),
                new XElement(NsP + "cNvSpPr"),
                new XElement(NsP + "nvPr")),
            new XElement(NsP + "spPr",
                new XElement(NsA + "xfrm",
                    new XElement(NsA + "off", new XAttribute("x", minX), new XAttribute("y", minY)),
                    new XElement(NsA + "ext", new XAttribute("cx", bw), new XAttribute("cy", bh))),
                new XElement(NsA + "custGeom",
                    new XElement(NsA + "avLst"),
                    new XElement(NsA + "gdLst"),
                    new XElement(NsA + "ahLst"),
                    new XElement(NsA + "cxnLst"),
                    new XElement(NsA + "rect", new XAttribute("l", "l"), new XAttribute("t", "t"),
                        new XAttribute("r", "r"), new XAttribute("b", "b")),
                    new XElement(NsA + "pathLst", pathEl)),
                new XElement(NsA + "noFill"),
                new XElement(NsA + "ln",
                    new XAttribute("w", widthEmu),
                    new XAttribute("cap", "rnd"),
                    new XElement(NsA + "solidFill", clr),
                    new XElement(NsA + "round"))));
    }

    private static List<List<(long EmuX, long EmuY)>> ExtractPolylines(
        Stroke s, in PptInkExport.SlideViewport vp, long slideCx, long slideCy, out long widthEmu)
    {
        var polylines = new List<List<(long, long)>>();
        float m11 = s.Transform.M11, m12 = s.Transform.M12, m21 = s.Transform.M21, m22 = s.Transform.M22;
        float localScale = MathF.Max(0.01f, (MathF.Sqrt(m11 * m11 + m12 * m12) + MathF.Sqrt(m21 * m21 + m22 * m22)) * 0.5f);
        widthEmu = Math.Max(6350L, (long)Math.Round(s.Width * localScale / vp.W * slideCx));

        var pts = s.Points;
        if (pts.Count == 0) return polylines;

        var viewport = vp;
        (long, long) MapPt(float x, float y)
        {
            var w = Vector2.Transform(new Vector2(x, y), s.Transform);
            return PptInkExport.CanvasToSlideEmu(w.X, w.Y, viewport, slideCx, slideCy);
        }

        if (s.Kind == StrokeKind.Rectangle && pts.Count >= 2)
        {
            float x0 = pts[0].X, y0 = pts[0].Y, x1 = pts[^1].X, y1 = pts[^1].Y;
            polylines.Add(new List<(long, long)> { MapPt(x0, y0), MapPt(x1, y0), MapPt(x1, y1), MapPt(x0, y1), MapPt(x0, y0) });
            return polylines;
        }
        if ((s.Kind == StrokeKind.Ellipse || s.Kind == StrokeKind.Circle) && pts.Count >= 2)
        {
            float cx = (pts[0].X + pts[^1].X) * 0.5f, cy = (pts[0].Y + pts[^1].Y) * 0.5f;
            float rx = MathF.Abs(pts[^1].X - pts[0].X) * 0.5f;
            float ry = s.Kind == StrokeKind.Circle ? rx : MathF.Abs(pts[^1].Y - pts[0].Y) * 0.5f;
            const int segs = 36;
            var ring = new List<(long, long)>(segs + 1);
            for (int i = 0; i <= segs; i++)
            {
                float ang = i * (MathF.PI * 2f / segs);
                ring.Add(MapPt(cx + rx * MathF.Cos(ang), cy + ry * MathF.Sin(ang)));
            }
            polylines.Add(ring);
            return polylines;
        }

        var runs = PdfInkRuns.Visible(s);
        if (runs.Count == 0)
        {
            var single = new List<(long, long)>(pts.Count);
            for (int i = 0; i < pts.Count; i++) single.Add(MapPt(pts[i].X, pts[i].Y));
            polylines.Add(single);
            return polylines;
        }
        foreach (var (start, count) in runs)
        {
            var run = new List<(long, long)>(count);
            for (int i = 0; i < count; i++) run.Add(MapPt(pts[start + i].X, pts[start + i].Y));
            if (run.Count > 0) polylines.Add(run);
        }
        return polylines;
    }

    internal static string ToHexRgb(Color4 c)
    {
        int r = Math.Clamp((int)MathF.Round(c.R * 255f), 0, 255);
        int g = Math.Clamp((int)MathF.Round(c.G * 255f), 0, 255);
        int b = Math.Clamp((int)MathF.Round(c.B * 255f), 0, 255);
        return $"{r:X2}{g:X2}{b:X2}";
    }

    private static string NormalizePptPartPath(string target)
    {
        string clean = target.Replace('\\', '/').TrimStart('/');
        return clean.StartsWith("ppt/", StringComparison.OrdinalIgnoreCase) ? clean : "ppt/" + clean;
    }

    internal static string SlideRelsPath(string slidePartPath)
    {
        int slash = slidePartPath.LastIndexOf('/');
        string dir = slash >= 0 ? slidePartPath[..slash] : "";
        string file = slash >= 0 ? slidePartPath[(slash + 1)..] : slidePartPath;
        return string.IsNullOrEmpty(dir) ? $"_rels/{file}.rels" : $"{dir}/_rels/{file}.rels";
    }

    internal static XDocument LoadXmlEntry(ZipArchiveEntry entry)
    {
        using var s = entry.Open();
        return XDocument.Load(s, LoadOptions.PreserveWhitespace);
    }

    internal static int FindNextInkPartNumber(ZipArchive zip)
    {
        int max = 0;
        foreach (var e in zip.Entries)
        {
            if (!e.FullName.StartsWith("ppt/ink/ink", StringComparison.OrdinalIgnoreCase)) continue;
            string stem = Path.GetFileNameWithoutExtension(e.FullName);
            if (stem.Length > 3 && int.TryParse(stem.AsSpan(3), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > max)
                max = n;
        }
        return max + 1;
    }

    private static uint FindMaxShapeId(XDocument slideDoc)
    {
        uint max = 100;
        foreach (var el in slideDoc.Descendants())
            if (el.Name.LocalName == "cNvPr"
                && uint.TryParse((string)el.Attribute("id"), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id)
                && id > max)
                max = id;
        return max;
    }

    internal static void EnsureInkContentTypes(XDocument ctDoc, IEnumerable<string> newInkZipPaths)
    {
        if (ctDoc.Root == null) return;
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ov in ctDoc.Root.Elements(NsCt + "Override"))
        {
            string pn = (string)ov.Attribute("PartName");
            if (!string.IsNullOrEmpty(pn)) existing.Add(pn);
        }
        foreach (string zipPath in newInkZipPaths)
        {
            string partName = "/" + zipPath.TrimStart('/');
            if (existing.Add(partName))
                ctDoc.Root.Add(new XElement(NsCt + "Override",
                    new XAttribute("PartName", partName),
                    new XAttribute("ContentType", InkContentType)));
        }
    }

    internal static string SerializeXml(XDocument doc)
    {
        using var ms = new MemoryStream();
        using (var writer = new StreamWriter(ms, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            doc.Save(writer, SaveOptions.DisableFormatting);
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    internal static void WriteTextEntry(ZipArchive zip, string entryName, string content)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
        using var s = entry.Open();
        byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(content);
        s.Write(bytes, 0, bytes.Length);
    }
}
