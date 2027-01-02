// [职责] 另存为带板书 PPT 单元测试：坐标映射、跨多场次正序合并去重、OpenXML 包结构与原稿无损校验。
// [测试] --unittest PptInkExport_

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsPptInkExport
{
    private static Stroke MakeStroke(float x0, float y0, float x1, float y1, Color4 color, float width = 4f, Tool tool = Tool.Pen)
    {
        var s = new Stroke { Tool = tool, Color = color, Width = width };
        s.Points.Add(new InkPoint { X = x0, Y = y0, P = 0.5f });
        s.Points.Add(new InkPoint { X = x1, Y = y1, P = 0.5f });
        return s;
    }

    public static void PptInkExport_CoordinateMapping_AspectFitAndCenter()
    {
        // 16:9 幻灯片在 1920x1080 屏上铺满
        long cx169 = 12192000L, cy169 = 6858000L;
        var vp1 = PptInkExport.ComputeSlideViewport(1920, 1080, cx169, cy169);
        Check.Near(0f, (float)vp1.X, 0.01f);
        Check.Near(1920f, (float)vp1.W, 0.01f);
        var (mx, my) = PptInkExport.CanvasToSlideEmu(960, 540, vp1, cx169, cy169);
        Check.Equal(cx169 / 2, mx);
        Check.Equal(cy169 / 2, my);

        // 4:3 幻灯片在 1920x1080 屏上左右留黑边（各 240px，中间 1440x1080）
        long cx43 = 9144000L, cy43 = 6858000L;
        var vp2 = PptInkExport.ComputeSlideViewport(1920, 1080, cx43, cy43);
        Check.Near(240f, (float)vp2.X, 0.5f);
        Check.Near(1440f, (float)vp2.W, 0.5f);
        var (lx, ly) = PptInkExport.CanvasToSlideEmu(240, 0, vp2, cx43, cy43);
        Check.Equal(0L, lx);
        Check.Equal(0L, ly);
    }

    public static void PptInkExport_MultiSessionMerge_ChronologicalOrderAndDedup()
    {
        string key = "ut-pptexp-merge-" + Guid.NewGuid().ToString("N");
        try
        {
            var red = new Color4(1f, 0f, 0f, 1f);
            var blue = new Color4(0f, 0f, 1f, 1f);
            var green = new Color4(0f, 0.7f, 0f, 1f);

            var s1 = MakeStroke(100, 100, 300, 100, red);
            var s2 = MakeStroke(100, 200, 400, 200, blue);
            var s3 = MakeStroke(100, 300, 500, 300, green);

            // 第 1 次课（较早）
            PptSessionStore.SaveSessionSnapshot(
                key,
                new Dictionary<int, byte[]> { [256] = InkSerializer.SaveStrokes(new[] { s1 }) },
                new Dictionary<int, int> { [256] = 1 },
                createdUtcOverride: DateTime.UtcNow.AddHours(-2));

            // 第 2 次课（较晚）
            PptSessionStore.SaveSessionSnapshot(
                key,
                new Dictionary<int, byte[]> { [256] = InkSerializer.SaveStrokes(new[] { s2 }) },
                new Dictionary<int, int> { [256] = 1 },
                createdUtcOverride: DateTime.UtcNow.AddHours(-1));

            // 第 3 次课（当前内存：含重复的 s2 + 新增的 s3）
            var live = new Dictionary<int, List<Stroke>> { [256] = new() { s2, s3 } };
            var merged = PptInkExport.CollectAllHistoricalStrokes(key, live, new Dictionary<int, int> { [256] = 1 });

            Check.True(merged.Pages.ContainsKey(256), "应合并第 1 页墨迹");
            var list = merged.Pages[256];
            Check.Equal(3, list.Count);
            // 严格保持时间顺序：s1 (y=100) → s2 (y=200) → s3 (y=300)，且 s2 不重复
            Check.Near(100f, list[0].Points[0].Y, 0.5f);
            Check.Near(200f, list[1].Points[0].Y, 0.5f);
            Check.Near(300f, list[2].Points[0].Y, 0.5f);
        }
        finally
        {
            try { Directory.Delete(Path.Combine(PptStore.Root, key), recursive: true); }
            catch { /* 测试临时目录清理 */ }
        }
    }

    public static void PptInkExport_MergeIntoPptx_PreservesOriginalAndAddsTopmostVectorInk()
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "inkteach-pptx-ut-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            string srcPath = Path.Combine(tmpDir, "lesson.pptx");
            string dstPath = Path.Combine(tmpDir, "lesson-InkTeach 板书.pptx");
            CreateMinimalPptx(srcPath);
            byte[] origSha = SHA256.HashData(File.ReadAllBytes(srcPath));

            var deck = new PptInkExport.MergedDeckInk { SessionCount = 2 };
            deck.Pages[256] = new List<Stroke>
            {
                MakeStroke(200, 200, 900, 400, new Color4(1f, 0f, 0f, 1f), 6f, Tool.Pen),
                MakeStroke(300, 500, 1200, 500, new Color4(1f, 1f, 0f, 0.45f), 20f, Tool.Highlighter),
            };
            deck.SlideMap[256] = 1;

            // 禁止覆盖原稿
            var sameRes = PptInkExport.MergeIntoPptx(srcPath, srcPath, deck, 1920, 1080);
            Check.True(!sameRes.Ok, "不允许覆盖原 PPT 文件");

            // 正常另存为新文件
            var res = PptInkExport.MergeIntoPptx(srcPath, dstPath, deck, 1920, 1080);
            Check.True(res.Ok, "另存为带板书 PPT 应成功：" + res.Error);
            Check.Equal(1, res.MergedSlides);
            Check.Equal(2, res.MergedStrokes);

            // 原文件字节零修改
            Check.True(origSha.SequenceEqual(SHA256.HashData(File.ReadAllBytes(srcPath))), "原 PPT 文件被改动");

            // 校验新 PPTX 结构：InkML 部件、Content_Types、slide1.xml.rels、最顶层、保留动画与文字
            using var zip = ZipFile.OpenRead(dstPath);
            var ctXml = ReadZipText(zip, "[Content_Types].xml");
            Check.True(ctXml.Contains("/ppt/ink/ink1.xml") && ctXml.Contains("application/inkml+xml"),
                "[Content_Types].xml 缺少 inkml 声明");

            var inkXml = ReadZipText(zip, "ppt/ink/ink1.xml");
            Check.True(inkXml.Contains("<inkml:trace ") && inkXml.Contains("#FF0000"),
                "ppt/ink/ink1.xml 缺少 InkML 轨迹或笔色");

            var relsXml = ReadZipText(zip, "ppt/slides/_rels/slide1.xml.rels");
            Check.True(relsXml.Contains("http://schemas.microsoft.com/office/2007/relationships/ink")
                       && relsXml.Contains("../ink/ink1.xml"),
                "slide1.xml.rels 缺少 ink 关系");

            var slideDoc = XDocument.Parse(ReadZipText(zip, "ppt/slides/slide1.xml"));
            XNamespace nsP = "http://schemas.openxmlformats.org/presentationml/2006/main";
            XNamespace nsMc = "http://schemas.openxmlformats.org/markup-compatibility/2006";
            var spTree = slideDoc.Root!.Element(nsP + "cSld")!.Element(nsP + "spTree")!;
            Check.Equal(nsMc + "AlternateContent", spTree.Elements().Last().Name);
            Check.True(slideDoc.ToString().Contains("Hello InkTeach"), "原幻灯片文字丢失");
            Check.True(slideDoc.Root.Element(nsP + "timing") != null, "原幻灯片动画节点 p:timing 丢失");
        }
        finally
        {
            try { Directory.Delete(tmpDir, recursive: true); }
            catch { /* 测试临时目录清理 */ }
        }
    }

    private static string ReadZipText(ZipArchive zip, string path)
    {
        var e = zip.GetEntry(path);
        Check.True(e != null, "PPTX 缺少条目：" + path);
        using var r = new StreamReader(e!.Open(), Encoding.UTF8);
        return r.ReadToEnd();
    }

    internal static void CreateMinimalPptx(string path)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        Write(zip, "[Content_Types].xml",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/ppt/presentation.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml"/><Override PartName="/ppt/slides/slide1.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.slide+xml"/><Override PartName="/ppt/slideLayouts/slideLayout1.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.slideLayout+xml"/><Override PartName="/ppt/slideMasters/slideMaster1.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.slideMaster+xml"/></Types>""");
        Write(zip, "_rels/.rels",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="ppt/presentation.xml"/></Relationships>""");
        Write(zip, "ppt/presentation.xml",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><p:presentation xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"><p:sldMasterIdLst><p:sldMasterId id="2147483648" r:id="rId1"/></p:sldMasterIdLst><p:sldIdLst><p:sldId id="256" r:id="rId2"/></p:sldIdLst><p:sldSz cx="12192000" cy="6858000"/><p:notesSz cx="6858000" cy="9144000"/></p:presentation>""");
        Write(zip, "ppt/_rels/presentation.xml.rels",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideMaster" Target="slideMasters/slideMaster1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide" Target="slides/slide1.xml"/></Relationships>""");
        Write(zip, "ppt/slideMasters/slideMaster1.xml",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><p:sldMaster xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"><p:cSld><p:bg><p:bgPr><a:solidFill><a:srgbClr val="FFFFFF"/></a:solidFill><a:effectLst/></p:bgPr></p:bg><p:spTree><p:nvGrpSpPr><p:cNvPr id="1" name=""/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr/></p:spTree></p:cSld><p:clrMap bg1="lt1" tx1="dk1" bg2="lt2" tx2="dk2" accent1="accent1" accent2="accent2" accent3="accent3" accent4="accent4" accent5="accent5" accent6="accent6" hlink="hlink" folHlink="folHlink"/><p:sldLayoutIdLst><p:sldLayoutId id="2147483649" r:id="rId1"/></p:sldLayoutIdLst></p:sldMaster>""");
        Write(zip, "ppt/slideMasters/_rels/slideMaster1.xml.rels",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideLayout" Target="../slideLayouts/slideLayout1.xml"/></Relationships>""");
        Write(zip, "ppt/slideLayouts/slideLayout1.xml",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><p:sldLayout xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" type="blank"><p:cSld><p:spTree><p:nvGrpSpPr><p:cNvPr id="1" name=""/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr/></p:spTree></p:cSld></p:sldLayout>""");
        Write(zip, "ppt/slideLayouts/_rels/slideLayout1.xml.rels",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideMaster" Target="../slideMasters/slideMaster1.xml"/></Relationships>""");
        Write(zip, "ppt/slides/slide1.xml",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><p:sld xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"><p:cSld><p:spTree><p:nvGrpSpPr><p:cNvPr id="1" name=""/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr/><p:sp><p:nvSpPr><p:cNvPr id="2" name="Title"/><p:cNvSpPr txBox="1"/><p:nvPr/></p:nvSpPr><p:spPr><a:xfrm><a:off x="914400" y="914400"/><a:ext cx="9144000" cy="1371600"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></p:spPr><p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:r><a:rPr lang="zh-CN" sz="3600"/><a:t>Hello InkTeach</a:t></a:r></a:p></p:txBody></p:sp></p:spTree></p:cSld><p:timing><p:tnLst><p:par><p:cTn id="1" dur="indefinite" restart="never" nodeType="tmRoot"/></p:par></p:tnLst></p:timing></p:sld>""");
        Write(zip, "ppt/slides/_rels/slide1.xml.rels",
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideLayout" Target="../slideLayouts/slideLayout1.xml"/></Relationships>""");
    }

    private static void Write(ZipArchive zip, string name, string content)
    {
        var e = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var s = e.Open();
        byte[] b = new UTF8Encoding(false).GetBytes(content);
        s.Write(b, 0, b.Length);
    }
}
