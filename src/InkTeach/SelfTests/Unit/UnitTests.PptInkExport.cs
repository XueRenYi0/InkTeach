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

    public static void PptInkExport_CoordinateMapping_DualMonitorOriginAndBounds()
    {
        long cx = 12192000L, cy = 6858000L; // 16:9

        // 1) 主屏 (0,0,1920,1080)（位于 3840x1080 双屏虚拟桌面左侧）
        var vpPrimary = PptInkExport.ComputeSlideViewport(1920, 1080, cx, cy, originX: 0, originY: 0);
        var (pmx, pmy) = PptInkExport.CanvasToSlideEmu(960, 540, vpPrimary, cx, cy);
        Check.Equal(cx / 2, pmx);
        Check.Equal(cy / 2, pmy);

        // 2) 右侧副屏放映 (1920,0,1920,1080)：屏幕中心 (2880, 540) 应映射到幻灯片正中，左上角 (1920,0) 映射到 (0,0)
        var vpRight = PptInkExport.ComputeSlideViewport(1920, 1080, cx, cy, originX: 1920, originY: 0);
        var (rlx, rly) = PptInkExport.CanvasToSlideEmu(1920, 0, vpRight, cx, cy);
        Check.Equal(0L, rlx);
        Check.Equal(0L, rly);
        var (rmx, rmy) = PptInkExport.CanvasToSlideEmu(2880, 540, vpRight, cx, cy);
        Check.Equal(cx / 2, rmx);
        Check.Equal(cy / 2, rmy);

        // 3) 左侧负坐标副屏放映 (-1920,0,1920,1080)：中心 (-960, 540) 应映射到幻灯片正中
        var vpLeft = PptInkExport.ComputeSlideViewport(1920, 1080, cx, cy, originX: -1920, originY: 0);
        var (lmx, lmy) = PptInkExport.CanvasToSlideEmu(-960, 540, vpLeft, cx, cy);
        Check.Equal(cx / 2, lmx);
        Check.Equal(cy / 2, lmy);

        // 4) StrokeSignature 应区分旋转/斜切分量 M12 / M21
        var sA = MakeStroke(10, 20, 100, 20, new Color4(1f, 0f, 0f, 1f));
        var sB = MakeStroke(10, 20, 100, 20, new Color4(1f, 0f, 0f, 1f));
        sA.Transform = new System.Numerics.Matrix3x2(1f, 0.25f, 0f, 1f, 0f, 0f);
        sB.Transform = new System.Numerics.Matrix3x2(1f, -0.25f, 0f, 1f, 0f, 0f);
        Check.True(PptInkExport.StrokeSignature(sA) != PptInkExport.StrokeSignature(sB),
            "M12/M21 不同的笔画不应被误判为重复");
    }

    public static void PptInkExport_MergeIntoPptx_SucceedsWhileSourceHeldOpenReadWrite()
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "inkteach-pptlock-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tmpDir);
        try
        {
            string srcPath = Path.Combine(tmpDir, "open_in_ppt.pptx");
            string dstPath = Path.Combine(tmpDir, "open_in_ppt-InkTeach 板书.pptx");
            CreateMinimalPptx(srcPath);

            var deck = new PptInkExport.MergedDeckInk { SessionCount = 1, TotalStrokes = 1 };
            deck.SlideMap[256] = 1;
            deck.Pages[256] = new List<Stroke> { MakeStroke(200, 200, 800, 400, new Color4(1f, 0f, 0f, 1f)) };

            // 模拟 PowerPoint / WPS 正在打开并放映原 .pptx（持有 ReadWrite 写入锁，允许共享读写）
            using var pptLock = new FileStream(srcPath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            var res = PptInkExport.MergeIntoPptx(srcPath, dstPath, deck, 1920, 1080);
            Check.True(res.Ok, "原 PPTX 被读写占用时仍应成功导出：" + res.Error);
            Check.Equal(1, res.MergedSlides);
            Check.Equal(1, res.MergedStrokes);
            Check.True(File.Exists(dstPath), "应写出新的带板书 PPTX");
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

    public static void PptInkExport_SuggestedFileNameAndExtensionGuard()
    {
        string name = PptInkExport.SuggestedFileName("C:\\课\\第1章:函数?.pptx");
        Check.True(name.EndsWith("-InkTeach 板书.pptx", StringComparison.Ordinal), "应带 InkTeach 板书后缀");
        Check.True(!name.Contains(':') && !name.Contains('?'), "应清理非法文件名字符");
        Check.Equal("abc.lesson.pptx", PptInkExport.EnsurePptxExtension("abc.lesson"));
        Check.Equal("abc.pptx", PptInkExport.EnsurePptxExtension("abc.pptx"));
    }

    public static void DocSessionStore_ArchiveAndCollectAllHistoricalStrokesDeduplicatesChronologically()
    {
        string key = "ut-doc-sess-" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            var red = new Color4(1f, 0f, 0f, 1f);
            var s1 = MakeStroke(10, 100, 110, 100, red);
            var s2 = MakeStroke(20, 200, 120, 200, red);
            var s3 = MakeStroke(30, 300, 130, 300, red);

            DocStore.Save(key, InkSerializer.SaveStrokes(new List<Stroke> { s1, s2 }));
            string archId = DocSessionStore.ArchiveActiveIfNeeded(key, clearActive: true);
            Check.True(!string.IsNullOrEmpty(archId), "应成功归档活动墨迹");
            Check.Equal(NoteRead.Missing, DocStore.Read(key, out _));

            string sid2 = DocSessionStore.SaveSessionSnapshot(key, new List<Stroke> { s2, s3 }, null);
            Check.True(!string.IsNullOrEmpty(sid2), "应成功写入第二场次快照");

            var list = DocSessionStore.ListSessions(key);
            Check.Equal(2, list.Count);

            var merged = DocSessionStore.CollectAllHistoricalStrokes(key, new List<Stroke> { s3 }, out int sc);
            Check.True(sc >= 2, "至少合并 2 次历史记录");
            Check.Equal(3, merged.Count);
            Check.Near(100f, merged[0].Points[0].Y, 0.5f);
            Check.Near(200f, merged[1].Points[0].Y, 0.5f);
            Check.Near(300f, merged[2].Points[0].Y, 0.5f);
        }
        finally
        {
            try { Directory.Delete(DocSessionStore.DocDir(key), recursive: true); }
            catch { /* 清理 */ }
        }
    }

    public static void SlideImageExport_AlphaOverBgraAndSuggestedNames()
    {
        // 1x1 蓝色不透明底图 + 50% 红色预乘墨迹（B=0,G=0,R=128,A=128）
        byte[] bg = { 200, 100, 0, 255 };
        byte[] ink = { 0, 0, 128, 128 };
        byte[] comp = ExportImages.AlphaOverBgra(bg, ink, 1, 1);
        Check.True(comp != null && comp.Length == 4, "合成缓冲应为 4 字节");
        Check.Equal((byte)255, comp[3]);
        Check.True(comp[2] >= 127 && comp[2] <= 129, "红通道应约 128");
        Check.True(comp[0] >= 98 && comp[0] <= 102, "蓝通道应衰减一半约 100");

        Check.True(InkEngine.InkEngine.SuggestedPptImageName("math.pptx", 3, true, ".png").Contains("InkTeach 板书"), "PPT 含板书命名");
        Check.True(!InkEngine.InkEngine.SuggestedPptImageName("math.pptx", 3, false, ".png").Contains("板书"), "PPT 不含板书命名");
        Check.True(InkEngine.InkEngine.SuggestedDocImageName("exam.pdf", 2, true, ".png").Contains("InkTeach 批注"), "文档含批注命名");
    }

    private static void Write(ZipArchive zip, string name, string content)
    {
        var e = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var s = e.Open();
        byte[] b = new UTF8Encoding(false).GetBytes(content);
        s.Write(b, 0, b.Length);
    }
}
