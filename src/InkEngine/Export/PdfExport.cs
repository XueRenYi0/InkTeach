// [职责] 带批注 PDF 导出：原 PDF 矢量页 + 墨迹高清层 + 内嵌可回编笔记包。
// [测试] --pdftest

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using Vortice.Mathematics;
using InkLocalization;

namespace InkEngine;

public partial class InkEngine
{
    private bool _pdfExporting;

    /// <summary>自检用：当前显示页真正用的渲染源（普通 PDF = 原文件；回编导出 PDF = 临时干净底页）。</summary>
    internal string PdfRenderSourceForTest => DocView.IsOpen ? DocView.At(0)?.Spec?.Source : null;

    /// <summary>导出菜单项/自检用：当前是不是一份能导出批注的 PDF。</summary>
    internal bool PdfExportReady => _pdfDoc != null && DocView.IsOpen && DocStoreKey.Length > 0;

    /// <summary>
    /// 文档菜单「导出批注 PDF」的入口：范围/清晰度 → 另存为 → 导出。
    /// 自动保存关着也允许导出（导出用的是内存里的当前墨迹，不依赖盘上侧车）。
    /// </summary>
    internal void ExportPdfFromUi()
    {
        if (_pdfExporting) { SetInkStatus("正在导出 PDF…"); return; }
        if (!PdfExportReady) { SetInkStatus("当前没有打开的 PDF 文档"); return; }
        if (!ExportDialogEnabled) { SetInkStatus("自检模式不弹对话框"); return; }

        // 深色护眼会把黑笔自动换成白笔；白墨按原样压到白 PDF 上会“消失”。
        // 与其猜老师想要哪种颜色，不如先请他把护眼关掉——一步就能继续。
        if (DocDarkEye)
        {
            ShowToast("导出前请先关闭「深色护眼」（否则浅色墨迹在白纸上会看不见）", 4200);
            return;
        }

        string output = null;
        PdfExportRangeDialog.Result range = null;
        BorrowFocusForDialog();
        ExportDialogOpen = true;
        try
        {
            int current = Math.Clamp(BarPageNow, 1, DocView.Count);
            if (!PdfExportRangeDialog.Ask(OwnerHwnd(), DocView.Count, current, out range))
            {
                SetInkStatus("已取消导出 PDF");
                return;
            }
            string dir = GetUiPref("pdfExportDir");
            string baseName = System.IO.Path.GetFileNameWithoutExtension(DocView.Title);
            if (string.IsNullOrWhiteSpace(baseName)) baseName = "课件";
            string suggested = baseName + "-批注.pdf";
            output = ExportFileDialog.AskForPdfSave(OwnerHwnd(), suggested, dir);
        }
        catch (Exception ex)
        {
            SetInkStatus("导出 PDF 失败：" + ex.Message);
            return;
        }
        finally
        {
            ExportDialogOpen = false;
            ReturnFocusAfterDialog();
        }

        if (string.IsNullOrEmpty(output) || range == null) { SetInkStatus("已取消导出 PDF"); return; }
        if (!output.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) output += ".pdf";
        SetUiPref("pdfExportDir", System.IO.Path.GetDirectoryName(output) ?? "");

        if (!ExportPdfToFile(output, range.From, range.To, range.Dpi, out string error, range.Flatten))
        {
            ShowToast("导出 PDF 失败：" + error, 5000);
            SetInkStatus("导出 PDF 失败：" + error);
            return;
        }
        SetInkStatus($"已导出 PDF：{System.IO.Path.GetFileName(output)}");
    }

    /// <summary>
    /// 真正的导出（自检直接调这个，不弹框）。页码范围 1 起、含两端。
    /// 返回 false 时 <paramref name="error"/> 是一句给用户看的话。
    /// </summary>
    internal bool ExportPdfToFile(string outputPath, int fromPage, int toPage, int dpi,
                                  out string error, bool flatten = false)
    {
        error = null;
        if (_pdfDoc == null || !DocView.IsOpen)
        {
            error = "当前没有打开的 PDF 文档";
            return false;
        }
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            error = "没有选择输出文件";
            return false;
        }

        int total = DocView.Count;
        fromPage = Math.Clamp(fromPage, 1, total);
        toPage = Math.Clamp(toPage, 1, total);
        if (fromPage > toPage) (fromPage, toPage) = (toPage, fromPage);

        // **矢量页来源**：普通 PDF 是原文件；回编打开的导出 PDF 是内嵌干净底页
        // （Spec.Source 指向临时底页，DocPath 才是用户看到的那份 PDF）。
        string sourcePath = DocView.At(0)?.Spec?.Source;
        string displayPath = string.IsNullOrEmpty(DocPath) ? sourcePath : DocPath;
        if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
        {
            error = "源 PDF 已不在原位置（无法保留矢量页面）";
            return false;
        }
        try
        {
            if (string.Equals(Path.GetFullPath(displayPath), Path.GetFullPath(outputPath),
                              StringComparison.OrdinalIgnoreCase))
            {
                error = "不能覆盖正在打开的源 PDF，请换一个文件名";
                return false;
            }
        }
        catch { /* 路径规范化失败交给后面的 IO 报错 */ }

        if (dpi != 300) dpi = 200;
        _pdfExporting = true;
        try
        {
            var sw = Stopwatch.StartNew();
            var allStrokes = Doc.StrokesOf(CurrentDocSlot) ?? new List<Stroke>();
            var plans = BuildPagePlans(fromPage, toPage, out error);
            if (plans == null) return false;

            AssignStrokesToPages(plans, allStrokes);

            int noteCount = 0;
            if (flatten)
            {
                WriteFlattenedPdf(outputPath, plans, dpi);
            }
            else
            {
                BuildNotePackage(displayPath, dpi, plans, out noteCount,
                                 out byte[] notesBlob, out byte[] manifestBlob);
                // 写 PDF：原页克隆（矢量）优先；单页失败才退化成该页栅格。
                WritePdfFile(sourcePath, outputPath, plans, notesBlob, manifestBlob, dpi);
            }

            long ms = sw.ElapsedMilliseconds;
            long size = new FileInfo(outputPath).Length;
            string range = fromPage == toPage ? $"第 {fromPage} 页" : $"第 {fromPage}~{toPage} 页";
            Console.WriteLine($"[PDF 导出] {range}，{plans.Count} 页，"
                            + (flatten ? "图片模式（只读）" : $"{noteCount} 个对象")
                            + $"，{dpi} DPI，{ms} ms，{size / 1024} KB → {outputPath}");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PDF 导出] 失败：" + ex);
            error = ex.Message;
            return false;
        }
        finally
        {
            _pdfExporting = false;
        }
    }

    /// <summary>把 1 起的页码范围变成导出页列表（只收 PDF 页）。</summary>
    private List<PdfPagePlan> BuildPagePlans(int fromPage, int toPage, out string error)
    {
        error = null;
        var plans = new List<PdfPagePlan>();
        for (int i = fromPage - 1; i <= toPage - 1; i++)
        {
            var page = DocView.At(i);
            if (page == null || page.Spec == null || page.Spec.Kind != 1) continue;
            var (pw, ph) = _pdfDoc.Size(page.Spec.SourceIndex);
            plans.Add(new PdfPagePlan
            {
                DocIndex = i,
                SourceIndex = page.Spec.SourceIndex,
                CanvasRect = page.Rect,
                PdfiumW = pw, PdfiumH = ph,
                PageW = pw, PageH = ph,
            });
        }
        if (plans.Count == 0) error = "选中的页不是 PDF 页";
        return plans.Count == 0 ? null : plans;
    }

    /// <summary>
    /// 生成 B 层：notes 只装选中页的对象；页码切片写进 manifest，回读时按页还原。
    /// 页范围导出时这一点尤其重要——不记原页号，回读会把第 3 页的字装到第 1 页。
    /// </summary>
    private void BuildNotePackage(string sourcePath, int dpi, List<PdfPagePlan> plans,
                                  out int noteCount, out byte[] notesBlob, out byte[] manifestBlob)
    {
        var noteStrokes = new List<Stroke>();
        var manifest = new PdfNotePackage.Manifest
        {
            Version = PdfNotePackage.Version,
            SourceName = Path.GetFileName(sourcePath),
            SourcePages = _pdfDoc.PageCount,
            Dpi = dpi,
        };
        for (int i = 0; i < plans.Count; i++)
        {
            var p = plans[i];
            int start = noteStrokes.Count;
            noteStrokes.AddRange(p.Strokes);
            manifest.Pages.Add(new PdfNotePackage.PageEntry
            {
                ExportIndex = i,
                SourceIndex = p.SourceIndex,
                X = p.CanvasRect.MinX, Y = p.CanvasRect.MinY,
                W = RW(p.CanvasRect), H = RH(p.CanvasRect),
                PageW = p.PageW, PageH = p.PageH,
                Start = start, Count = p.Strokes.Count,
            });
        }
        noteCount = noteStrokes.Count;
        notesBlob = noteCount > 0 ? InkSerializer.SaveStrokes(noteStrokes) : Array.Empty<byte>();
        manifestBlob = PdfNotePackage.Build(manifest);
    }

    /// <summary>导出的一页：源页号、画布矩形、该页墨迹、墨迹外接框。</summary>
    private sealed class PdfPagePlan
    {
        public int DocIndex;
        public int SourceIndex;
        public RectF CanvasRect;
        public float PdfiumW, PdfiumH;
        public float PageW, PageH;
        public bool RasterFallback;
        public readonly List<Stroke> Strokes = new();
        /// <summary>能直接画成 PDF 矢量路径的笔迹（自由笔迹）；其余走透明高清层。</summary>
        public readonly List<Stroke> VectorStrokes = new();
        /// <summary>必须走透明高清层的对象（图片/文本/AI 图卡/虚线等）。</summary>
        public readonly List<Stroke> RasterStrokes = new();
        public RectF InkBounds = RectF.Empty;          // 本页全部墨迹外接框
        public RectF RasterInkBounds = RectF.Empty;    // 只有 RasterStrokes 的外接框
    }

    /// <summary>
    /// 把墨迹按“和哪一页相交最多”分给导出页。
    /// **不按当前视口分**：老师可能滚到第 3 页，但第 2 页上还有字；
    /// 只导出选中页时，未选中页上的对象自然被丢掉。
    /// 跨页的笔只归重合面积最大的那一页（回读时不会变成两条重复对象）。
    /// </summary>
    private static void AssignStrokesToPages(List<PdfPagePlan> plans, List<Stroke> strokes)
    {
        foreach (var s in strokes)
        {
            if (s == null) continue;
            var b = s.WorldBounds;
            if (b.IsEmpty) b = s.PaddedBounds;
            if (b.IsEmpty) continue;

            int best = -1;
            float bestArea = 0f;
            for (int i = 0; i < plans.Count; i++)
            {
                var r = plans[i].CanvasRect;
                float ix = Math.Min(b.MaxX, r.MaxX) - Math.Max(b.MinX, r.MinX);
                float iy = Math.Min(b.MaxY, r.MaxY) - Math.Max(b.MinY, r.MinY);
                if (ix <= 0f || iy <= 0f) continue;
                float area = ix * iy;
                if (area > bestArea) { bestArea = area; best = i; }
            }

            // 横平竖直的笔迹（尤其荧光笔）WorldBounds 的高/宽可能正好是 0，面积永远是 0；
            // 这时按“中心落在哪一页”分，不能直接丢掉。
            float pad = MathF.Max(2f, s.Width * 0.5f);
            if (best < 0)
            {
                float cx = (b.MinX + b.MaxX) * 0.5f, cy = (b.MinY + b.MaxY) * 0.5f;
                for (int i = 0; i < plans.Count; i++)
                {
                    var r = plans[i].CanvasRect;
                    if (cx >= r.MinX && cx <= r.MaxX && cy >= r.MinY && cy <= r.MaxY)
                    { best = i; break; }
                }
                // 只在页边留一点余量里找最近页；离得远说明它不属于这次导出的页。
                if (best < 0)
                {
                    float bestD = float.MaxValue;
                    for (int i = 0; i < plans.Count; i++)
                    {
                        var r = plans[i].CanvasRect;
                        float dx = Math.Max(0f, Math.Max(r.MinX - cx, cx - r.MaxX));
                        float dy = Math.Max(0f, Math.Max(r.MinY - cy, cy - r.MaxY));
                        float d = dx * dx + dy * dy;
                        if (d < bestD) { bestD = d; best = i; }
                    }
                    float limit = MathF.Max(32f, s.Width * 2f);
                    if (bestD > limit * limit) best = -1;
                }
            }
            if (best < 0) continue;

            var plan = plans[best];
            plan.Strokes.Add(s);
            var rb = plan.CanvasRect;
            float x0 = Math.Max(rb.MinX, Math.Min(b.MinX, b.MaxX) - pad);
            float y0 = Math.Max(rb.MinY, Math.Min(b.MinY, b.MaxY) - pad);
            float x1 = Math.Min(rb.MaxX, Math.Max(b.MinX, b.MaxX) + pad);
            float y1 = Math.Min(rb.MaxY, Math.Max(b.MinY, b.MaxY) + pad);
            if (x1 <= x0 || y1 <= y0) continue;

            // **墨迹范围保留页外部分**（2026-12-15 用户实测：导出的 PDF 把页边的
            // 圈画/批注裁掉了）。页外最多留半页，防止一条飞出去的线把页面撑得离谱。
            var ink = s.PaddedBounds;
            if (ink.IsEmpty) ink = b;
            float bleedX = RW(rb) * 0.5f, bleedY = RH(rb) * 0.5f;
            ink = Intersect(ink, new RectF
            {
                MinX = rb.MinX - bleedX, MinY = rb.MinY - bleedY,
                MaxX = rb.MaxX + bleedX, MaxY = rb.MaxY + bleedY,
            });
            if (ink.IsEmpty) continue;
            plan.InkBounds = Union(plan.InkBounds, ink);
            if (CanVectorStroke(s))
            {
                plan.VectorStrokes.Add(s);
            }
            else
            {
                plan.RasterStrokes.Add(s);
                plan.RasterInkBounds = Union(plan.RasterInkBounds, ink);
            }
        }
    }

    /// <summary>
    /// 这一笔能不能直接写成 PDF 矢量路径。
    /// 只接自由笔迹：线/图形/坐标系/文本/图片/公式图卡都有各自的几何与字体，
    /// 第一版不冒险重画（它们走现有的高清层，视觉 100% 一致）。
    /// 自由笔迹连**压感和收笔笔锋**一起画：按逐点半宽生成左右轮廓，和屏幕上的形状同源。
    /// 虚线/点线不进（PDF 的 dash 与 D2D 的 dash 不完全同口径，交给高清层）。
    /// </summary>
    private static bool CanVectorStroke(Stroke s)
        => s != null && s.Kind == StrokeKind.Freehand
           && s.Tool != Tool.Laser && s.Dash == StrokeDash.Solid
           && s.Points.Count > 0 && s.Color.A > 0.01f && !s.HiddenForPairing;

    private static RectF Union(RectF a, RectF b)
    {
        if (a.IsEmpty) return b;
        if (b.IsEmpty) return a;
        return new RectF
        {
            MinX = Math.Min(a.MinX, b.MinX), MinY = Math.Min(a.MinY, b.MinY),
            MaxX = Math.Max(a.MaxX, b.MaxX), MaxY = Math.Max(a.MaxY, b.MaxY),
        };
    }

    private static float RW(in RectF r) => r.MaxX - r.MinX;
    private static float RH(in RectF r) => r.MaxY - r.MinY;

    /// <summary>
    /// 生成 PDF。**逐页处理、逐页释放**：原 PDF 和输出 PDF 同时打开是 PDFsharp 的常态，
    /// 但绝不能把整本的位图同时留在内存里（8G 教室机）。
    /// </summary>
    private void WritePdfFile(string sourcePath, string outputPath,
                              List<PdfPagePlan> plans, byte[] notesBlob, byte[] manifestBlob,
                              int dpi)
    {
        PdfDocument input = null;
        try { input = PdfReader.Open(sourcePath, PdfDocumentOpenMode.Import); }
        catch (Exception ex)
        {
            Console.WriteLine("[PDF 导出] 原 PDF 不能按矢量导入，改用逐页栅格（A）：" + ex.Message);
            input = null;
        }

        var keepAlive = new List<IDisposable>();
        var baseKeepAlive = new List<IDisposable>();
        try
        {
            using var output = new PdfDocument();
            output.Info.Title = Path.GetFileNameWithoutExtension(outputPath);
            output.Info.Creator = "InkTeach";

            // 有可回编笔记时，**同时**生成一份“干净底页”作为附件：
            // 回开时用它渲染页面，避免压平的 A 层墨迹和可编辑的 B 层叠在一起。
            // 学生用别的软件打开主 PDF，看到的仍是“底页 + 墨迹”。
            using var baseOutput = notesBlob.Length > 0 ? new PdfDocument() : null;
            if (baseOutput != null)
            {
                baseOutput.Info.Title = Path.GetFileNameWithoutExtension(outputPath) + "（底页）";
                baseOutput.Info.Creator = "InkTeach";
            }

            for (int i = 0; i < plans.Count; i++)
            {
                var plan = plans[i];

                if (baseOutput != null)
                {
                    var bpage = OpenPdfPage(baseOutput, input, plan);
                    using var bgfx = XGraphics.FromPdfPage(bpage, XGraphicsPdfPageOptions.Append);
                    bgfx.SmoothingMode = XSmoothingMode.HighQuality;
                    DrawRasterPageBase(bgfx, plan, dpi, baseKeepAlive);
                }

                PdfPage page = OpenPdfPage(output, input, plan);
                using (var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append))
                {
                    gfx.SmoothingMode = XSmoothingMode.HighQuality;
                    DrawRasterPageBase(gfx, plan, dpi, keepAlive);
                    DrawInkLayer(gfx, plan, dpi, keepAlive);
                }
                // **把页外墨迹纳入页面**：只扩 MediaBox / CropBox，不改页面内容坐标，
                // 所以原页矢量内容一个像素都不动，只是多出一圈白边（见 ApplyInkBleed）。
                ApplyInkBleed(page, plan);
            }

            // 4) B 层：把可编辑对象和映射一起塞进同一个 PDF。
            using (var ms = new MemoryStream(manifestBlob))
                output.AddEmbeddedFile(PdfNotePackage.ManifestName, ms);
            if (notesBlob.Length > 0)
            {
                using var ns = new MemoryStream(notesBlob);
                output.AddEmbeddedFile(PdfNotePackage.NotesName, ns);

                // 底页在 notes 之后塞：先有可回编数据，底页才有意义。
                if (baseOutput != null)
                {
                    var bs = new MemoryStream();
                    baseOutput.Save(bs);
                    bs.Position = 0;
                    keepAlive.Add(bs);
                    output.AddEmbeddedFile(PdfNotePackage.BaseName, bs);
                }
            }

            string tmp = outputPath + ".tmp";
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            output.Save(tmp);
            File.Move(tmp, outputPath, overwrite: true);
        }
        finally
        {
            foreach (var d in baseKeepAlive) d.Dispose();
            foreach (var d in keepAlive) d.Dispose();
            input?.Dispose();
        }
    }

    /// 建/克隆一页：能克隆原页就保留矢量；失败或旋转页就新建同尺寸页并标记整页退栅格。
    /// </summary>
    private static PdfPage OpenPdfPage(PdfDocument output, PdfDocument input, PdfPagePlan plan)
    {
        PdfPage page = null;
        if (input != null)
        {
            try
            {
                page = output.AddPage(input.Pages[plan.SourceIndex]);
                plan.PageW = (float)page.Width.Point;
                plan.PageH = (float)page.Height.Point;

                bool sizeOk = Math.Abs(plan.PageW - plan.PdfiumW) <= 1.5f
                           && Math.Abs(plan.PageH - plan.PdfiumH) <= 1.5f;
                if (!sizeOk || page.Rotate != 0) plan.RasterFallback = true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PDF 导出] 第 {plan.SourceIndex + 1} 页矢量克隆失败，退栅格：{ex.Message}");
                page = null;
            }
        }

        if (page == null)
        {
            page = output.AddPage();
            page.Width = XUnit.FromPoint(plan.PdfiumW);
            page.Height = XUnit.FromPoint(plan.PdfiumH);
            plan.PageW = plan.PdfiumW;
            plan.PageH = plan.PdfiumH;
            plan.RasterFallback = true;
        }
        return page;
    }

    /// <summary>A 的底线：矢量页不可用时，把 PDFium 渲的整页图铺满页面。</summary>
    private void DrawRasterPageBase(XGraphics gfx, PdfPagePlan plan, int dpi, List<IDisposable> keepAlive)
    {
        if (!plan.RasterFallback || _pdfDoc == null) return;

        double px = Math.Max(1, Math.Round(plan.PageW / 72.0 * dpi));
        double py = Math.Max(1, Math.Round(plan.PageH / 72.0 * dpi));
        long cap = Pdfium.MaxPagePixels;
        if (px * py > cap)
        {
            double k = Math.Sqrt(cap / (px * py));
            px = Math.Max(1, Math.Round(px * k));
            py = Math.Max(1, Math.Round(py * k));
        }
        var bgra = _pdfDoc.RenderPage(plan.SourceIndex, (int)px, (int)py);
        if (bgra == null) return;
        var jpg = JpegWriter.EncodeBgraOverWhite(bgra, (int)px, (int)py, 90);
        if (jpg == null) return;
        var ms = new MemoryStream(jpg);
        keepAlive.Add(ms);
        var img = XImage.FromStream(ms);
        keepAlive.Add(img);
        gfx.DrawImage(img, 0, 0, plan.PageW, plan.PageH);
    }

    /// <summary>
    /// 墨迹：自由笔迹直接画矢量路径；图片/文本/图卡/虚线走透明高清层。
    /// 矢量画不了（或整页已退栅格）时，整页墨迹都走高清层，绝不留半成品。
    /// </summary>
    private void DrawInkLayer(XGraphics gfx, PdfPagePlan plan, int dpi, List<IDisposable> keepAlive)
    {
        float kx = plan.PageW / RW(plan.CanvasRect);
        float ky = plan.PageH / RH(plan.CanvasRect);
        bool vectorOk = Math.Abs(kx - ky) <= 0.02f * Math.Max(kx, ky);
        if (vectorOk && !plan.RasterFallback && plan.VectorStrokes.Count > 0)
            vectorOk = DrawVectorStrokes(gfx, plan, kx, ky);
        else if (plan.RasterFallback)
            vectorOk = false;

        var rasterStrokes = (plan.RasterFallback || !vectorOk) ? plan.Strokes : plan.RasterStrokes;
        var rasterBounds = (plan.RasterFallback || !vectorOk) ? plan.InkBounds : plan.RasterInkBounds;
        if (rasterBounds.IsEmpty || rasterStrokes.Count == 0 || _windows.Count == 0) return;

        float scale = dpi / 72f * kx;
        var bgra = _windows[0].RenderCanvasInkToBgra(this, rasterBounds, rasterStrokes, scale,
                                                     out int iw, out int ih);
        if (bgra == null || iw <= 0 || ih <= 0) return;
        var png = PngWriter.EncodeBgraPremultiplied(bgra, iw, ih);
        if (png == null) return;

        var ms = new MemoryStream(png);
        keepAlive.Add(ms);
        var img = XImage.FromStream(ms);
        keepAlive.Add(img);
        double x = (rasterBounds.MinX - plan.CanvasRect.MinX) * kx;
        double y = (rasterBounds.MinY - plan.CanvasRect.MinY) * ky;
        double w = RW(rasterBounds) * kx;
        double h = RH(rasterBounds) * ky;
        // 不在这里裁页边：页外墨迹也要保留，最终由 ApplyInkBleed 扩 MediaBox 兜住。
        gfx.DrawImage(img, x, y, w, h);
    }

    private sealed class PdfVectorShape
    {
        public XGraphicsPath Path;
        public XSolidBrush Brush;
    }

    /// <summary>
    /// 把一页里的自由笔迹写成 PDF 矢量路径：按逐点半宽生成左右轮廓，
    /// 压感/收笔笔锋/荧光笔透明都保留。返回 false = 画不了（调用方整页退高清层，
    /// 不会出现“一半矢量一半位图”的半成品）。
    /// </summary>
    private static bool DrawVectorStrokes(XGraphics gfx, PdfPagePlan plan, float kx, float ky)
    {
        var shapes = new List<PdfVectorShape>();
        try
        {
            float kScale = (kx + ky) * 0.5f;
            foreach (var s in plan.VectorStrokes)
            {
                var shape = BuildVectorShape(s, plan.CanvasRect, kx, ky, kScale);
                if (shape != null) shapes.Add(shape);
            }
            foreach (var sh in shapes) gfx.DrawPath(sh.Brush, sh.Path);
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PDF 导出] 矢量笔迹失败，整页墨迹退高清层：" + ex.Message);
            return false;
        }
        finally
        {
            shapes.Clear();     // XGraphicsPath / XSolidBrush 是纯托管对象，不需要 Dispose
        }
    }

    private static PdfVectorShape BuildVectorShape(Stroke s, in RectF rect,
                                                   float kx, float ky, float kScale)
    {
        var pts = s.Points;
        if (pts.Count == 0) return null;

        // 荧光笔等半透明颜色：PDF 的 alpha 与 D2D 的直通 alpha 同口径。
        int a = Math.Clamp((int)MathF.Round(s.Color.A * 255f), 0, 255);
        int cr = Math.Clamp((int)MathF.Round(s.Color.R * 255f), 0, 255);
        int cg = Math.Clamp((int)MathF.Round(s.Color.G * 255f), 0, 255);
        int cb = Math.Clamp((int)MathF.Round(s.Color.B * 255f), 0, 255);
        var brush = new XSolidBrush(XColor.FromArgb(a, cr, cg, cb));

        var path = new XGraphicsPath { FillMode = XFillMode.Winding };
        var shape = new PdfVectorShape { Path = path, Brush = brush };

        // 每个点先过 s.Transform（移动/缩放/旋转过的笔迹），再换到 PDF 页坐标。
        var pagePts = new Vector2[pts.Count];
        for (int i = 0; i < pts.Count; i++)
        {
            var w = Vector2.Transform(new Vector2(pts[i].X, pts[i].Y), s.Transform);
            pagePts[i] = new Vector2((w.X - rect.MinX) * kx, (w.Y - rect.MinY) * ky);
        }

        float m11 = s.Transform.M11, m12 = s.Transform.M12;
        float m21 = s.Transform.M21, m22 = s.Transform.M22;
        float sx = MathF.Sqrt(m11 * m11 + m12 * m12);
        float sy = MathF.Sqrt(m21 * m21 + m22 * m22);
        float localScale = MathF.Max(0.01f, (sx + sy) * 0.5f);
        float halfScale = localScale * kScale;

        float[] taper = StrokeTaper.Factors(s);
        float HalfAt(int i)
        {
            float k = taper != null && i < taper.Length ? taper[i] : 1f;
            return MathF.Max(0.35f, s.HalfWidthAt(i) * k * halfScale);
        }

        if (s.RendersAsDot)
        {
            float r = MathF.Max(0.35f, s.DotRadius() * halfScale);
            path.AddEllipse(pagePts[0].X - r, pagePts[0].Y - r, r * 2f, r * 2f);
            return shape;
        }

        var runs = PdfInkRuns.Visible(s);
        if (runs.Count == 0) return null;

        foreach (var (start, end) in runs)
        {
            int n = end - start + 1;
            if (n <= 1)
            {
                float r = HalfAt(start);
                path.AddEllipse(pagePts[start].X - r, pagePts[start].Y - r, r * 2f, r * 2f);
                continue;
            }

            var left = new XPoint[n];
            var right = new XPoint[n];
            for (int i = 0; i < n; i++)
            {
                int idx = start + i;
                int ia = i > 0 ? idx - 1 : idx;
                int ib = i < n - 1 ? idx + 1 : idx;
                float dx = pagePts[ib].X - pagePts[ia].X;
                float dy = pagePts[ib].Y - pagePts[ia].Y;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len < 1e-4f) { dx = 1f; dy = 0f; len = 1f; }
                dx /= len; dy /= len;
                float nx = -dy, ny = dx;
                float hw = HalfAt(idx);
                left[i] = new XPoint(pagePts[idx].X + nx * hw, pagePts[idx].Y + ny * hw);
                right[i] = new XPoint(pagePts[idx].X - nx * hw, pagePts[idx].Y - ny * hw);
            }

            path.StartFigure();
            path.AddLine(left[0], left[1]);                 // AddLines 在空 figure 上的起点语义各家不同，显式给第一段
            for (int i = 2; i < n; i++) path.AddLine(left[i - 1], left[i]);
            path.AddLine(left[n - 1], right[n - 1]);
            for (int i = n - 2; i >= 0; i--) path.AddLine(right[i + 1], right[i]);
            path.CloseFigure();

            // 两端圆帽：只补半圆即可，补整圆会盖住笔迹内部（对半透明荧光笔更明显）。
            float r0 = HalfAt(start);
            float r1 = HalfAt(end);
            path.AddEllipse(pagePts[start].X - r0, pagePts[start].Y - r0, r0 * 2f, r0 * 2f);
            path.AddEllipse(pagePts[end].X - r1, pagePts[end].Y - r1, r1 * 2f, r1 * 2f);
        }
        return shape;
    }

    /// <summary>
    /// B 方案回读：从当前 PDF 的附件里恢复笔记对象。
    /// **只在页数、页尺寸、切片都对得上时恢复**；任何一项不对就返回 false，
    /// 调用方按普通 PDF 打开（旧墨迹已经压进页面，仍然看得见）。
    /// </summary>
    /// <summary>上一次内嵌笔记回读失败的原因（仅“有附件但校验不过”时非空，给界面提示用）。</summary>
    internal string PdfNoteLoadReason { get; private set; }

    internal bool TryLoadPdfNotesFromAttachment(int slot, out int restoredCount)
    {
        restoredCount = 0;
        if (_pdfDoc == null || !DocView.IsOpen || DocView.Count == 0) return false;
        string source = DocView.At(0)?.Spec?.Source;
        if (string.IsNullOrEmpty(source)
            || !string.Equals(Path.GetExtension(source), ".pdf", StringComparison.OrdinalIgnoreCase))
            return false;

        // 只在“有附件但校验不过”时打一行原因：正常普通 PDF 不该刷屏。
        bool Fail(string why, bool visible = true)
        {
            PdfNoteLoadReason = visible ? why : null;
            Console.WriteLine("[PDF 导出] 内嵌笔记未恢复（按普通 PDF）：" + why);
            return false;
        }

        var attachDoc = _pdfNoteDoc ?? _pdfDoc;
        if (!attachDoc.TryReadAttachment(PdfNotePackage.ManifestName, out var manifestBytes))
        {
            PdfNoteLoadReason = null;
            return false;
        }
        if (!PdfRenderIsCleanBase)
        {
            if (string.IsNullOrEmpty(PdfNoteLoadReason))
                PdfNoteLoadReason = "缺少干净底页，请用 10.5.2+ 重新导出";
            return false;
        }
        PdfNoteLoadReason = null;
        if (!attachDoc.TryReadAttachment(PdfNotePackage.NotesName, out var notesBytes))
            return Fail("没有 notes.inkb 附件（或笔记为空）", visible: false);
        if (!PdfNotePackage.TryParse(manifestBytes, out var manifest))
            return Fail("manifest 版本/内容不认");
        if (manifest.Pages.Count != DocView.Count)
            return Fail($"页数对不上：manifest {manifest.Pages.Count} / 当前 {DocView.Count}");

        List<Stroke> loaded;
        int maxId;
        try { loaded = InkSerializer.LoadStrokes(notesBytes, out maxId); }
        catch (Exception ex)
        {
            return Fail("笔记包解析异常：" + ex.Message);
        }
        if (loaded == null) return Fail("笔记包为空");

        var byPage = new List<Stroke>[manifest.Pages.Count];
        for (int i = 0; i < byPage.Length; i++) byPage[i] = new List<Stroke>();

        int next = 0;
        foreach (var p in manifest.Pages)
        {
            if (p.ExportIndex < 0 || p.ExportIndex >= DocView.Count)
                return Fail($"导出页号越界：{p.ExportIndex}（共 {DocView.Count} 页）");
            if (p.Start != next || p.Count < 0 || p.Start + p.Count > loaded.Count)
                return Fail($"notes 切片不对：start={p.Start} next={next} count={p.Count} total={loaded.Count}");
            next = p.Start + p.Count;

            var cur = DocView.At(p.ExportIndex);
            if (cur == null || cur.Spec == null) return Fail("当前页规格为空");
            var (cw, ch) = _pdfDoc.Size(cur.Spec.SourceIndex);
            if (Math.Abs(cw - p.PageW) > 2.0f || Math.Abs(ch - p.PageH) > 2.0f)
                return Fail($"页尺寸对不上：当前 {cw:F2}x{ch:F2} / manifest {p.PageW:F2}x{p.PageH:F2}");

            var nr = cur.Rect;
            if (RW(nr) <= 0f || RH(nr) <= 0f || p.W <= 0f || p.H <= 0f)
                return Fail($"页矩形为空：当前 {RW(nr):F0}x{RH(nr):F0} / manifest {p.W:F0}x{p.H:F0}");
            float kx = RW(nr) / p.W, ky = RH(nr) / p.H;
            if (Math.Abs(kx - ky) > 0.02f * Math.Max(kx, ky))
                return Fail($"页面纵横比变了：kx={kx:F4} ky={ky:F4}");

            var toCanvas = Matrix3x2.CreateTranslation(-p.X, -p.Y)
                         * Matrix3x2.CreateScale(kx, ky)
                         * Matrix3x2.CreateTranslation(nr.MinX, nr.MinY);
            bool need = !(Math.Abs(kx - 1f) < 1e-4f && Math.Abs(ky - 1f) < 1e-4f
                          && Math.Abs(nr.MinX - p.X) < 0.01f && Math.Abs(nr.MinY - p.Y) < 0.01f);

            for (int j = p.Start; j < p.Start + p.Count; j++)
            {
                var c = loaded[j].Clone();
                if (need) c.Transform = c.Transform * toCanvas;
                byPage[p.ExportIndex].Add(c);
            }
        }
        if (next != loaded.Count)
            return Fail($"notes 条数对不上：切片到 {next} / 实际 {loaded.Count}");

        var merged = new List<Stroke>(loaded.Count);
        foreach (var page in byPage) merged.AddRange(page);
        Doc.LoadPageContent(slot, merged, maxId);
        restoredCount = merged.Count;
        Console.WriteLine($"[文档] 从 PDF 内嵌笔记恢复 {restoredCount} 个对象（可继续编辑）");
        return true;
    }
}
