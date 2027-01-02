// [职责] PPT 批注落盘 E2E。
// [测试] --ppttest

// 本文件由 App.cs 拆出（2026-10-07）：PPT / 存档 / 导出 那一组自检。
// **纯搬家，逻辑一字未改** —— 靠 partial class 共享 App 的私有成员。
// 用途：产品代码与自检代码分开，人和 AI 读代码时不必互相干扰。

using System.Diagnostics;
using System.Numerics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// **导出（选中的内容 → 透明底 PNG）自检**。
    ///
    /// 用户 2026-09-17 定：只导选中的、透明底、弹"另存为"、**同时进剪贴板**。
    /// 这里不走对话框（对话框在自检里会卡住），直接写到临时文件，其余流程一模一样。
    ///
    /// 关键是**把 PNG 解回来验像素**：PNG 要的是直通 alpha，而我们渲染出来的是
    /// 预乘 alpha——不还原就发灰（半透明荧光笔最明显），而这条错误光看"文件写出来了"
    /// 是发现不了的。所以这里自己解 IDAT（inflate ＋ 去 filter 字节）抽像素比。
    /// </summary>
    private void IoTest(string keepPath = null)
    {
        Console.WriteLine();
        Console.WriteLine("=== 导出自检（选中 → PNG 透明底 / JPEG 白底；不碰剪贴板）===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-34} {detail}");
        }

        string path = keepPath ?? Path.Combine(SelfTestTemp.Root, "inkteach-iotest.png");
        if (keepPath == null) { try { File.Delete(path); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ } }

        Doc.Clear();
        Doc.ClearHistory();
        ViewOffsetY = 0f;
        foreach (var w in _windows) { w.ViewOffsetX = 0f; w.ViewOffsetY = 0f; }
        SettleFrames(200);

        // ① 没选中 → 不导出、也不该留下文件
        bool ok0 = ExportSelectionToPathForTest(path);
        Check("没选中时不导出、不写文件", !ok0 && !File.Exists(path),
              $"返回 {ok0}，文件在 = {File.Exists(path)}");

        // ② 一笔实心笔 ＋ 一笔半透明荧光笔，全选中
        var red = new Color4(0.95f, 0.18f, 0.18f, 1f);
        var yellow = new Color4(0.98f, 0.82f, 0.12f, 1f);
        var pen = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand,
            Color = red, Width = 20f * DpiScale,
        };
        for (int i = 0; i <= 20; i++) pen.AddPoint(600 + i * 10, 400, 1f, i * 8);
        Doc.AddStroke(pen);

        var hlColor = InkPalette.ToHighlighter(yellow);
        var hl = new Stroke
        {
            Tool = Tool.Highlighter, Kind = StrokeKind.Freehand,
            Color = hlColor, Width = 40f * DpiScale,
        };
        for (int i = 0; i <= 20; i++) hl.AddPoint(600 + i * 10, 500, 1f, i * 8);
        Doc.AddStroke(hl);
        Doc.SelectOnly(new[] { pen, hl });
        Tool = Tool.Marquee;
        SettleFrames(300);

        // 先在剪贴板上放一个"标记"（一条蓝色笔迹）：导出之后它必须**原样还在**——
        // 用户 2026-09-17 明确："导出不用进剪贴板，因为我们有复制功能"。
        var marker = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand,
            Color = new Color4(0f, 0f, 1f, 1f), Width = 5f,
        };
        marker.AddPoint(10, 10, 1f, 0); marker.AddPoint(20, 20, 1f, 1);
        ClipboardInk.Set(ClipboardInk.Serialize(new[] { marker }), null, 0, 0);

        bool ok = ExportSelectionToPathForTest(path);
        Check("导出返回成功", ok, $"返回 {ok}");
        if (!ok || !File.Exists(path))
        {
            Console.WriteLine($"  FAIL: 文件没写出来，后面几项没法验（{fail} 项失败）");
            _quit = true;
            return;
        }

        var png = File.ReadAllBytes(path);
        Check("文件非空", png.Length > 100, $"{png.Length} 字节");
        Check("PNG 签名正确",
              png.Length > 8 && png[0] == 0x89 && png[1] == 0x50 && png[2] == 0x4E && png[3] == 0x47,
              $"{png[0]:X2} {png[1]:X2} {png[2]:X2} {png[3]:X2}");

        // ③ 解回像素：走 chunks → 拼 IDAT → inflate → 去每行的 filter 字节
        int iw = 0, ih = 0;
        var idat = new MemoryStream();
        int p = 8;
        while (p + 8 <= png.Length)
        {
            int len = (png[p] << 24) | (png[p + 1] << 16) | (png[p + 2] << 8) | png[p + 3];
            string type = "" + (char)png[p + 4] + (char)png[p + 5] + (char)png[p + 6] + (char)png[p + 7];
            int dataAt = p + 8;
            if (type == "IHDR")
            {
                iw = (png[dataAt] << 24) | (png[dataAt + 1] << 16) | (png[dataAt + 2] << 8) | png[dataAt + 3];
                ih = (png[dataAt + 4] << 24) | (png[dataAt + 5] << 16) | (png[dataAt + 6] << 8) | png[dataAt + 7];
            }
            else if (type == "IDAT") idat.Write(png, dataAt, len);
            p = dataAt + len + 4;
        }

        var box = EditRegion.Of(new[] { pen, hl }).Inflate(4f * DpiScale);
        int wantW = (int)MathF.Ceiling(box.MaxX - box.MinX);
        int wantH = (int)MathF.Ceiling(box.MaxY - box.MinY);
        Check("IHDR 的宽高 = 选区像素尺寸", iw == wantW && ih == wantH,
              $"图 {iw}×{ih}，选区 {wantW}×{wantH}");

        // inflate：zlib 头 2 字节 ＋ 尾部 adler32 4 字节，中间是裸 deflate
        var z = idat.ToArray();
        byte[] raw;
        using (var ms = new MemoryStream(z, 2, z.Length - 6))
        using (var inf = new System.IO.Compression.DeflateStream(ms, System.IO.Compression.CompressionMode.Decompress))
        using (var outMs = new MemoryStream())
        {
            inf.CopyTo(outMs);
            raw = outMs.ToArray();
        }
        Check("IDAT 能解回原始像素（每行 1 个 filter 字节）",
              raw.Length >= ih * (1 + iw * 4), $"{raw.Length} 字节（应为 {ih * (1 + iw * 4)}）");

        (byte R, byte G, byte B, byte A) PixelAt(float canvasX, float canvasY)
        {
            int x = Math.Clamp((int)(canvasX - box.MinX), 0, iw - 1);
            int y = Math.Clamp((int)(canvasY - box.MinY), 0, ih - 1);
            int o = y * (1 + iw * 4) + 1 + x * 4;
            return (raw[o], raw[o + 1], raw[o + 2], raw[o + 3]);
        }

        var px = PixelAt(700, 400);           // 红笔的中心
        Check("实心笔：不透明、颜色就是笔色",
              px.A == 255
              && Math.Abs(px.R - red.R * 255) < 6 && Math.Abs(px.G - red.G * 255) < 6
              && Math.Abs(px.B - red.B * 255) < 6,
              $"RGBA = {px.R},{px.G},{px.B},{px.A}（应为 {(int)(red.R * 255)},{(int)(red.G * 255)},{(int)(red.B * 255)},255）");

        var hp = PixelAt(700, 500);           // 荧光笔的中心
        int wantA = (int)(hlColor.A * 255);
        Check("荧光笔：半透明（没被压成不透明）",
              hp.A > 20 && hp.A < 250, $"alpha = {hp.A}（应为 {wantA} 上下）");
        // 预乘 → 直通没做对的话，这里会明显偏暗（R 会从 ~250 掉到 ~80）
        Check("荧光笔：颜色是**直通 alpha**（预乘没还原就会发灰）",
              Math.Abs(hp.R - yellow.R * 255) < 12 && Math.Abs(hp.G - yellow.G * 255) < 12
              && Math.Abs(hp.B - yellow.B * 255) < 12,
              $"RGB = {hp.R},{hp.G},{hp.B}（应为 {(int)(yellow.R * 255)},{(int)(yellow.G * 255)},{(int)(yellow.B * 255)}）");

        var blank = PixelAt(300, 300);        // 选区左上角那块（没有墨）
        Check("空白处：完全透明（透明底）", blank.A == 0 && blank.R == 0 && blank.G == 0 && blank.B == 0,
              $"RGBA = {blank.R},{blank.G},{blank.B},{blank.A}");

        // ④ 剪贴板：导出**不许动它**（用户 2026-09-17："导出不用进剪贴板，我们有复制功能"）。
        // 判据：导出前放一条"标记"笔迹，导出之后读回来还得是那一条（1 个，不是选中的 2 个）。
        bool clip = ClipboardInk.TryGetObjects(out var back);
        Check("导出**不动剪贴板**（复制那条路各管各的）",
              clip && back != null && back.Count == 1,
              clip ? $"读回 {back?.Count} 个对象（应为 1 = 导出前放的那条标记）"
                   : "剪贴板里没有对象（不该）");

        // ⑤ 另一种格式：**JPEG（白底）**——用户 2026-09-17："导出功能增加 jpg 格式，
        //    然后让用户知道 png 是透明底、jpg 是白底"。格式差别写在文件类型那一行，
        //    这里验的是"真按 JPG 编码了、而且透明处是白的（不是黑的）"。
        string jpgPath = System.IO.Path.ChangeExtension(path, ".jpg");
        try { File.Delete(jpgPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        bool okJpg = ExportSelectionToPathForTest(jpgPath);
        Check("导出成 .jpg：返回成功、文件存在", okJpg && File.Exists(jpgPath),
              $"返回 {okJpg}，文件在 = {File.Exists(jpgPath)}");
        if (File.Exists(jpgPath))
        {
            var jpg = File.ReadAllBytes(jpgPath);
            Check("是真正的 JPEG（FF D8 FF 开头）",
                  jpg.Length > 4 && jpg[0] == 0xFF && jpg[1] == 0xD8 && jpg[2] == 0xFF,
                  $"{jpg[0]:X2} {jpg[1]:X2} {jpg[2]:X2}，{jpg.Length / 1024.0:F0} KB");
            // 解码回来验像素：GDI+ 解、和我们编码用的不是同一段代码
            try
            {
                using var bmp = new System.Drawing.Bitmap(jpgPath);
                Check("JPEG 尺寸 = 选区像素尺寸", bmp.Width == wantW && bmp.Height == wantH,
                      $"{bmp.Width}×{bmp.Height}，选区 {wantW}×{wantH}");
                // 空白处（原来透明）必须是**白**的——JPEG 没有透明通道，
                // 不合成白底的话那里会是黑块（很多程序都踩过）
                var blankPx = bmp.GetPixel(20, 20);
                Check("原来透明的地方变成**白底**（不是黑块）",
                      blankPx.R > 235 && blankPx.G > 235 && blankPx.B > 235,
                      $"({blankPx.R},{blankPx.G},{blankPx.B})");
                // 笔迹颜色还在（JPEG 有损，给宽一点的容差）
                var penPx = bmp.GetPixel(Math.Clamp((int)(700 - box.MinX), 0, bmp.Width - 1),
                                         Math.Clamp((int)(400 - box.MinY), 0, bmp.Height - 1));
                Check("笔迹颜色还在（有损压缩，允许偏差）",
                      Math.Abs(penPx.R - red.R * 255) < 40 && penPx.G < 110 && penPx.B < 110,
                      $"({penPx.R},{penPx.G},{penPx.B})，原笔色 ({(int)(red.R * 255)},{(int)(red.G * 255)},{(int)(red.B * 255)})");
            }
            catch (Exception ex) { Check("JPEG 能被别的解码器读出来", false, ex.Message); }
            try { File.Delete(jpgPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        }

        // ⑥ **PNG 白底**（第 3 条）：无损 + 白底。
        //    给"深色模板"用的——透明底的黑色笔迹贴到深色 PPT 上会看不见。
        //    注意它和第 1 条**同一个扩展名**，差别只在"选了哪一条"，
        //    所以这里必须传 filterIndex=3，不能靠扩展名区分。
        {
            string whiteP = Path.Combine(SelfTestTemp.Root, "inkteach-iotest-white.png");
            try { File.Delete(whiteP); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            bool okW = ExportSelectionToPathForTest(whiteP, 3);
            Check("导出成「PNG 白底」（第 3 条）：文件存在", okW && File.Exists(whiteP), $"返回 {okW}");
            if (File.Exists(whiteP))
            {
                var bytes = File.ReadAllBytes(whiteP);
                Check("还是 PNG 签名（同一条扩展名，两个选择）",
                      bytes.Length > 8 && bytes[0] == 0x89 && bytes[3] == 0x47,
                      $"{bytes[0]:X2} {bytes[1]:X2} {bytes[2]:X2} {bytes[3]:X2}");
                try
                {
                    using var bmp = new System.Drawing.Bitmap(whiteP);
                    var blankPx = bmp.GetPixel(20, 20);
                    Check("空白处是**白底**（透明底那条这里是全透明）",
                          blankPx.R > 250 && blankPx.G > 250 && blankPx.B > 250 && blankPx.A == 255,
                          $"({blankPx.R},{blankPx.G},{blankPx.B},a={blankPx.A})");
                    var penPx = bmp.GetPixel(Math.Clamp((int)(700 - box.MinX), 0, bmp.Width - 1),
                                             Math.Clamp((int)(400 - box.MinY), 0, bmp.Height - 1));
                    Check("笔迹颜色**一个不差**（无损，不是 JPEG 那种有损）",
                          Math.Abs(penPx.R - red.R * 255) < 4
                          && Math.Abs(penPx.G - red.G * 255) < 4
                          && Math.Abs(penPx.B - red.B * 255) < 4,
                          $"({penPx.R},{penPx.G},{penPx.B})");
                }
                catch (Exception ex) { Check("白底 PNG 能被别的解码器读出来", false, ex.Message); }
                try { File.Delete(whiteP); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            }
        }

        // ⑦ **BMP 白底**（第 4 条）：老软件也打得开的无损位图。
        //    自己写的编码器，所以逐字段验：签名、宽高、位深、以及**像素真的是白的和白底**。
        {
            string bmpPath = Path.Combine(SelfTestTemp.Root, "inkteach-iotest.bmp");
            try { File.Delete(bmpPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            bool okB = ExportSelectionToPathForTest(bmpPath, 4);
            Check("导出成 .bmp：返回成功、文件存在", okB && File.Exists(bmpPath),
                  $"返回 {okB}，文件在 = {File.Exists(bmpPath)}");
            if (File.Exists(bmpPath))
            {
                var b = File.ReadAllBytes(bmpPath);
                int bw = b[18] | (b[19] << 8) | (b[20] << 16) | (b[21] << 24);
                int bh = b[22] | (b[23] << 8) | (b[24] << 16) | (b[25] << 24);
                int bits = b[28] | (b[29] << 8);
                int off = b[10] | (b[11] << 8) | (b[12] << 16) | (b[13] << 24);
                Check("BMP 文件头：'BM' + 宽高 + 24 位",
                      b[0] == (byte)'B' && b[1] == (byte)'M' && bw == wantW && bh == wantH && bits == 24,
                      $"{(char)b[0]}{(char)b[1]}，{bw}×{bh}，{bits} 位，像素起点 {off}，{b.Length / 1024.0:F0} KB");

                // **用别的解码器读**（GDI+），不自己解——自己解只能证明"我写的我自己读得懂"，
                // 证不了这个文件在别的程序里对不对（和上面 JPEG 那条同一个道理）。
                try
                {
                    using var bmpImg = new System.Drawing.Bitmap(bmpPath);
                    Check("GDI+ 也读得出来（尺寸对）",
                          bmpImg.Width == wantW && bmpImg.Height == wantH,
                          $"{bmpImg.Width}×{bmpImg.Height}");
                    var blankPx = bmpImg.GetPixel(20, 20);
                    Check("空白处是**白底**（不是黑块、不是透明）",
                          blankPx.R > 250 && blankPx.G > 250 && blankPx.B > 250,
                          $"({blankPx.R},{blankPx.G},{blankPx.B})");
                    var penPx = bmpImg.GetPixel(Math.Clamp((int)(700 - box.MinX), 0, bmpImg.Width - 1),
                                                Math.Clamp((int)(400 - box.MinY), 0, bmpImg.Height - 1));
                    Check("笔迹颜色**一个不差**（无损）",
                          Math.Abs(penPx.R - red.R * 255) < 4
                          && Math.Abs(penPx.G - red.G * 255) < 4
                          && Math.Abs(penPx.B - red.B * 255) < 4,
                          $"({penPx.R},{penPx.G},{penPx.B})");
                    // 反过来：**上下不能颠倒**（BMP 是自下而上存的，写反了图是扣着的）
                    var topRow = bmpImg.GetPixel(Math.Clamp((int)(700 - box.MinX), 0, bmpImg.Width - 1), 1);
                    Check("上下没写反（最上一行是空白，不是笔迹）",
                          topRow.R > 250 && topRow.G > 250 && topRow.B > 250,
                          $"最上一行 ({topRow.R},{topRow.G},{topRow.B})");
                }
                catch (Exception ex) { Check("BMP 能被别的解码器读出来", false, ex.Message); }
                try { File.Delete(bmpPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            }
        }

        // ⑧ **保存图片**（2026-10-02「更多 → 墨迹 → 保存图片」）：整块板书 → 图片。
        //    判据：写盘成功 / 尺寸 = 整块内容包围盒 / 默认白底 / 笔迹在 /
        //    **不碰选中与剪贴板** / 空板书拒绝。
        {
            string boardPath = Path.Combine(SelfTestTemp.Root, "inkteach-iotest-board.jpg");
            try { File.Delete(boardPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }

            // 先把选区清干净：证明保存图片**不依赖、也不改动**选区
            Doc.Selected.Clear();
            var boxAll = EditRegion.Of(new[] { pen, hl }).Inflate(4f * DpiScale);
            int bw = (int)MathF.Ceiling(boxAll.MaxX - boxAll.MinX);
            int bh = (int)MathF.Ceiling(boxAll.MaxY - boxAll.MinY);

            bool okBoard = SaveBoardImageForTest(boardPath);
            Check("保存图片：返回成功、文件存在", okBoard && File.Exists(boardPath),
                  $"返回 {okBoard}，文件在 = {File.Exists(boardPath)}");
            if (File.Exists(boardPath))
            {
                try
                {
                    using var bmp = new System.Drawing.Bitmap(boardPath);
                    Check("保存图片：尺寸 = 整块板书内容",
                          bmp.Width == bw && bmp.Height == bh,
                          $"{bmp.Width}×{bmp.Height}，内容 {bw}×{bh}");
                    var blankPx = bmp.GetPixel(20, 20);
                    Check("保存图片：默认白底（发微信不露黑）",
                          blankPx.R > 235 && blankPx.G > 235 && blankPx.B > 235,
                          $"({blankPx.R},{blankPx.G},{blankPx.B})");
                    var penPx = bmp.GetPixel(Math.Clamp((int)(700 - boxAll.MinX), 0, bmp.Width - 1),
                                             Math.Clamp((int)(400 - boxAll.MinY), 0, bmp.Height - 1));
                    Check("保存图片：笔迹在里面", penPx.G < 110 && penPx.B < 110,
                          $"({penPx.R},{penPx.G},{penPx.B})");
                }
                catch (Exception ex) { Check("保存图片：能被别的解码器读出来", false, ex.Message); }
                try { File.Delete(boardPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            }
            Check("保存图片：**不碰选中**（之前清空的选区还是空的）",
                  Doc.Selected.Count == 0, $"选中 {Doc.Selected.Count}");
            bool clip2 = ClipboardInk.TryGetObjects(out var back2);
            Check("保存图片：**不动剪贴板**（还是那条标记）",
                  clip2 && back2 != null && back2.Count == 1, $"读回 {back2?.Count}");

            // 空板书拒绝、不写文件
            Doc.Clear();
            string emptyBoard = Path.Combine(SelfTestTemp.Root, "inkteach-iotest-board-empty.jpg");
            try { File.Delete(emptyBoard); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            bool okEmpty = SaveBoardImageForTest(emptyBoard);
            Check("保存图片：空板书拒绝、不写文件",
                  !okEmpty && !File.Exists(emptyBoard),
                  $"返回 {okEmpty}，文件在 = {File.Exists(emptyBoard)}");
            try { File.Delete(emptyBoard); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        }

        Console.WriteLine();
        Console.WriteLine(fail == 0
            ? "  PASS：四种格式都对（PNG 透明底 / JPEG 白底 / PNG 白底 / BMP 白底，逐像素验过），而且没碰剪贴板"
            : $"  FAIL：{fail} 项不对（{pass} 项通过）");
        Console.WriteLine($"  文件：{path}（{png.Length} 字节）");

        // 给了路径就留着（人工核对 / 拿别的解码器验它）
        if (keepPath == null) { try { File.Delete(path); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ } }
        Doc.Clear();
        Doc.ClearHistory();
        _quit = true;
    }

    /// <summary>
    /// `--ppttest`：**PPT 模式自检**（用户 2026-09-26 拍板"参考 InkClass 原味"）。
    ///
    /// 用**假页码源**驱动（`PptFakeSource`）——我这边没有 PowerPoint 环境，
    /// 产品那条 COM 连接由用户在装了 PPT / WPS 的机器上跑 `--pptprobe` 确认。
    /// 假源和真源走的是**同一份状态机**（`StepPpt` → `ApplyPptState`），
    /// 所以这里验过的"进放映 / 翻页 / 存取 / 退出恢复"在真机上就是同一段代码。
    ///
    /// 验的九件事（对应参考来的语义 + 我们的两处适配）：
    ///   ① 进放映 = 切到 PPT 页，桌面批注**看不见**（完全隔离）；
    ///   ② 每页一套内容：翻页看不到别页、翻回来原样；
    ///   ③ **页内照样能滚动**，而且每页记住自己滚到哪（用户要的"我依然支持向下滚动"）；
    ///   ④ **清除全部墨迹 = 清掉所有页**（2026-10-14 用户定的统一口径；
    ///      InkClass 那套"只清本页"已废——橡皮自己就能擦本页），
    ///      而且**一步撤销**能整份回来（跨页撤销动作）；撤销栈本身仍是每页一套；
    ///   ⑤ 翻页时**先存上一页**（防一节课中途崩了丢东西）；
    ///   ⑥ 退出放映 = 逐页写盘 + 回桌面页（桌面批注原样回来）；
    ///   ⑦ 再进放映 = 从盘里读回（模拟"关软件再打开、下一节课接着讲"）；
    ///   ⑧ 界面按钮那条路：命令走 PPT（`fake.NextCalls` 涨），页跟着变；
    ///   ⑨ 没有 PPT / 连不上时一个字都不发生（没装 Office 的机器上零症状）。
    /// </summary>

    /// <summary>
    /// `--ppttest`：**PPT 模式自检**（用户 2026-09-26 拍板"参考 InkClass 原味"）。
    ///
    /// 用**假页码源**驱动（`PptFakeSource`）——我这边没有 PowerPoint 环境，
    /// 产品那条 COM 连接由用户在装了 PPT / WPS 的机器上跑 `--pptprobe` 确认。
    /// 假源和真源走的是**同一份状态机**（`StepPpt` → `ApplyPptState`），
    /// 所以这里验过的"进放映 / 翻页 / 存取 / 退出恢复"在真机上就是同一段代码。
    ///
    /// 验的九件事（对应参考来的语义 + 我们的两处适配）：
    ///   ① 进放映 = 切到 PPT 页，桌面批注**看不见**（完全隔离）；
    ///   ② 每页一套内容：翻页看不到别页、翻回来原样；
    ///   ③ **页内照样能滚动**，而且每页记住自己滚到哪（用户要的"我依然支持向下滚动"）；
    ///   ④ 清空只清本页（InkClass 的语义）；撤销栈也是每页一套；
    ///   ⑤ 翻页时**先存上一页**（防一节课中途崩了丢东西）；
    ///   ⑥ 退出放映 = 逐页写盘 + 回桌面页（桌面批注原样回来）；
    ///   ⑦ 再进放映 = 从盘里读回（模拟"关软件再打开、下一节课接着讲"）；
    ///   ⑧ 界面按钮那条路：命令走 PPT（`fake.NextCalls` 涨），页跟着变；
    ///   ⑨ 没有 PPT / 连不上时一个字都不发生（没装 Office 的机器上零症状）。
    /// </summary>
    private void PptTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== PPT 模式自检（假页码源驱动）===");

        // 假源驱动时，真实桌面上如果还开着一个放映窗（老师没关），
        // "退出放映"会走 10 秒自愈宽限，后面一串全假失败。自检期间关掉窗口扫描。
        PptLaunch.NoShowWindowForTest = true;

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-34} {detail}");
        }

        // 自检**绝不碰用户真实的 PPT 批注**：把根目录指到临时目录（同 Recovery 的套路）。
        PptStore.RootOverride = Path.Combine(SelfTestTemp.Root, "inkteach-ppttest");
        try { if (Directory.Exists(PptStore.RootOverride)) Directory.Delete(PptStore.RootOverride, true); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }

        // 干净起手：只有 0 号桌面页、相机归零
        Doc.ResetToSinglePage();
        Doc.ClearHistory();
        ViewOffsetY = 0f;
        foreach (var w in _windows) { w.ViewOffsetX = 0f; w.ViewOffsetY = 0f; }
        Doc.InvalidateAll();
        SettleFrames(150);

        var fake = new PptFakeSource();
        AttachPptSource(fake, watch: false);
        void Step() { StepPpt(); SettleFrames(50); }
        IntPtr Wheel(int delta) => new((long)(ushort)(short)delta << 16);
        int penSeq = 0;
        void MakePen(float x, float y)
        {
            var s = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                Color = new Color4(0.12f, 0.13f, 0.16f, 1f), Width = 8f,
            };
            s.AddPoint(x, y, 1f, 0);
            s.AddPoint(x + 160f, y + 30f, 1f, 8);
            int seq = penSeq++;
            s.AddPoint(x + 240f, y + (seq % 3) * 20f, 1f, 16);   // 让每笔略有不同
            Doc.AddStroke(s);
        }

        // 桌面批注：进放映前写 3 笔（它们必须"进得去、出得来"）
        for (int i = 0; i < 3; i++) MakePen(300 + i * 70, 320);
        SettleFrames(100);
        Check("桌面页起手 3 笔", Doc.Strokes.Count == 3, $"{Doc.Strokes.Count} 条");

        // ---- ① 进放映 ----
        fake.Showing = true; fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
        Step();
        Check("进放映：进入 PPT 模式", PptMode, $"PptMode={PptMode}");
        Check("进放映：覆盖窗在第一次拖工具栏前禁止抢焦点",
              _windows.Count > 0 && _windows.All(w =>
                  (Native.GetWindowLongPtr(w.Hwnd, Native.GWL_EXSTYLE).ToInt64() & Native.WS_EX_NOACTIVATE) != 0),
              $"窗口数={_windows.Count}");
        Check("进放映：切到第 1 页（键 = SlideID）", Doc.PageKey == 256, $"页键 {Doc.PageKey}");
        Check("进放映：桌面批注**看不见了**（完全隔离）", Doc.Strokes.Count == 0, $"{Doc.Strokes.Count} 条");

        // ---- ①.1 空页翻页：**一次盘都不碰**（2026-11-23 卡顿收口）----
        // 以前每翻一页都排一次同步删除（哪怕盘上根本没有这一页）；现在先问 HasPageFile。
        {
            PptStore.ResetDiskOpsForTest();
            fake.Slide = 2; fake.SlideId = 257;
            Step();
            fake.Slide = 1; fake.SlideId = 256;
            Step();
            Check("空页来回翻：写/删盘 0 次", PptStore.DiskOpsForTest == 0,
                  $"盘操作 {PptStore.DiskOpsForTest} 次");
            Check("空页来回翻：盘上没留下空文件",
                  !PptStore.HasPageFile(fake.Key, 256) && !PptStore.HasPageFile(fake.Key, 257),
                  $"256={PptStore.HasPageFile(fake.Key, 256)}，257={PptStore.HasPageFile(fake.Key, 257)}");
        }

        // ---- ①.2 危险顺序：**面板先开着，PptMode 才打开**——第一次定位不许被顶走 ----
        //
        // 用户 2026-10-01 实测："先开放映、再开「更多」"条不动——那是**安全顺序**：
        // 条在放映第一帧就定位完了（那时界面只是工具条）。真正的危险顺序是反过来：
        // 面板开着时 PptMode 才打开（比如 Alt+Tab 回 PPT 按 F5；我们的覆盖层不抢前台，
        // 键盘还在 PPT 手里）。那时 `PptBarRect` 的"避让工具条"会把条顶到屏幕顶部
        // （修之前实测落在 (32,32)，默认应是左下角 (32,1672)）。
        {
            SetUiFactory(() => new InkUi.FullUi());
            SettleFrames(150);
            var uiProbe = CurrentUi as InkUi.FullUi;
            var scr = new RectF { MinX = _virtualX, MinY = _virtualY,
                                  MaxX = _virtualX + _virtualW, MaxY = _virtualY + _virtualH };
            float defTop = scr.MaxY - 16f * DpiScale - PptBar.BarH * DpiScale;
            float defLeft = scr.MinX + 16f * DpiScale;

            var toolbarRect = new RectF { MinX = 600f, MinY = scr.MaxY - 96f,
                                          MaxX = 1000f, MaxY = scr.MaxY - 32f };
            Check("判据：全屏模态矩形不参与避让、工具条矩形参与",
                  UiLooksFullscreen(scr, scr) && !UiLooksFullscreen(toolbarRect, scr),
                  $"全屏 {UiLooksFullscreen(scr, scr)}，工具条 {UiLooksFullscreen(toolbarRect, scr)}");

            ResetPptBarPosForTest();
            uiProbe?.OpenMoreForTest();
            SettleFrames(200);
            var barProbe = PptBarRect();
            Check("面板开着时首次定位：PPT 条仍在默认左下角（全屏模态不参与避让）",
                  MathF.Abs(barProbe.MinX - defLeft) < 1.5f && MathF.Abs(barProbe.MinY - defTop) < 1.5f,
                  $"条左上 ({barProbe.MinX:F0},{barProbe.MinY:F0})，期望 ({defLeft:F0},{defTop:F0})");

            uiProbe?.CloseMoreForTest();
            ResetPptBarPosForTest();
            SettleFrames(150);
        }

        // ---- ①.5 放映临时全局键 × 穿透：穿透期间让给下层（用户 2026-09-30 定）----
        //
        // 用户定的总规则："正常模式我们的键起作用、PPT 的键不起作用；穿透模式反过来。"
        // 放映时那 8 个键是临时全局热键，穿透开着就该整体注销，把键盘还给 PPT/WPS。
        {
            Check("放映中：临时全局键已挂", PptHotkeysOnForTest,
                  $"挂着 = {PptHotkeysOnForTest}");
            var hkPu = PptHotkeyEntryForTest(KeyAction.FlipPageUp);
            var hkPd = PptHotkeyEntryForTest(KeyAction.FlipPageDown);
            var hkLeft = PptHotkeyEntryForTest(KeyAction.PptPrev);
            var hkRight = PptHotkeyEntryForTest(KeyAction.PptNext);
            Check("放映临时全局键含 PPT 翻页键：PageUp/PageDown/←→↑↓",
                  hkPu.HasValue && hkPu.Value.Mod == 0u && hkPu.Value.Vk == 0x21
                  && hkPd.HasValue && hkPd.Value.Mod == 0u && hkPd.Value.Vk == 0x22
                  && hkLeft.HasValue && hkLeft.Value.Mod == 0u && hkLeft.Value.Vk == 0x25
                  && hkRight.HasValue && hkRight.Value.Mod == 0u && hkRight.Value.Vk == 0x27,
                  $"PageUp={hkPu} PageDown={hkPd} ←={hkLeft} →={hkRight}");
            SetPassThroughFromUi(true);
            SettleFrames(150);
            Check("放映中开穿透：临时全局键让给下层（PPT 的 Ctrl+P/E 等恢复可用）",
                  PassThrough && !PptHotkeysOnForTest,
                  $"穿透 = {PassThrough}，挂着 = {PptHotkeysOnForTest}");
            SetPassThroughFromUi(false);
            SettleFrames(150);
            Check("关掉穿透（还在放映）：临时全局键收回",
                  !PassThrough && PptHotkeysOnForTest,
                  $"穿透 = {PassThrough}，挂着 = {PptHotkeysOnForTest}");
            Check("放映关穿透后覆盖窗仍禁止抢焦点",
                  _windows.All(w =>
                      (Native.GetWindowLongPtr(w.Hwnd, Native.GWL_EXSTYLE).ToInt64() & Native.WS_EX_NOACTIVATE) != 0),
                  $"窗口数={_windows.Count}");
            var ui = CurrentUi as InkUi.FullUi;
            ui?.OpenMoreForTest();
            SettleFrames(200);
            int prev = fake.PrevCalls, next = fake.NextCalls;
            bool local = HandleKeyDownForTest(0x22, 0);
            bool registered = DispatchPptHotkeyForTest(0x21);
            HandleKeyDownForTest(0x22, 0, isRepeat: true);
            Check("更多打开：窗口与全局翻页键各只执行一次",
                  local && registered && fake.NextCalls == next + 1 && fake.PrevCalls == prev + 1,
                  $"local={local} registered={registered} next={fake.NextCalls-next} prev={fake.PrevCalls-prev}");
            SetPassThroughFromUi(true);
            SettleFrames(150);
            next = fake.NextCalls;
            local = HandleKeyDownForTest(0x22, 0);
            Check("更多+穿透：覆盖层收到翻页键仍交给 PPT", local && fake.NextCalls == next + 1, $"next={fake.NextCalls-next}");
            prev = fake.PrevCalls; next = fake.NextCalls;
            HandleKeyDownForTest(0x22, KeyChord.ModCtrl);
            Check("组合键不误翻 PPT", fake.NextCalls == next && fake.PrevCalls == prev, "Ctrl+PageDown");
            ui?.CloseMoreForTest();
            SetPassThroughFromUi(false);
            fake.Slide = 1; fake.SlideId = 256; Step();

        }

        // ---- ①.6 悬停提示：页码格 / ◀ / ☰ / 菜单（2026-10-02，2026-11-15 加 ☰）----
        {
            var bar = PptBarRect();
            float dpi = DpiScale;
            var page = PptBar.MergedPageCell(bar, dpi, PptBarVertical);
            PptBarPointerMove((page.MinX + page.MaxX) * 0.5f, (page.MinY + page.MaxY) * 0.5f);
            UpdateEngineTooltip();
            SettleFrames(1700);                   // > 1.5s 首次延迟 + 淡入（2026-10-16 起延迟两档）
            StepEngineTooltip();                  // 自检里没有主循环，手动推一下"到点"
            Check("悬停页码格 1.5 秒：提示出现（点 = 页号格子）",
                  TooltipShown && TooltipTitle == "页码" && TooltipNote.Contains("页号"),
                  $"亮={TooltipShown}，标题={TooltipTitle}，说明={TooltipNote}");

            // ◀ ▶ 按收窄后的清单**不配提示**（箭头一看就懂、按下即翻页）：悬停也不该冒卡
            var left = PptBar.MergedArrowCell(bar, prev: true, dpi, PptBarVertical);
            PptBarPointerMove((left.MinX + left.MaxX) * 0.5f, (left.MinY + left.MaxY) * 0.5f);
            UpdateEngineTooltip();
            SettleFrames(650);
            StepEngineTooltip();
            Check("悬停 ◀：**不出提示**（收窄：箭头不要提示）",
                  !TooltipShown && string.IsNullOrEmpty(TooltipTitle),
                  $"亮={TooltipShown}，标题={TooltipTitle ?? "（空）"}");

            // ☰ 有提示（它是新入口，不点不知道里面是什么）
            var mcell = PptBar.MergedMenuCell(bar, dpi, BarHasZoom, PptBarVertical);
            PptBarPointerMove((mcell.MinX + mcell.MaxX) * 0.5f, (mcell.MinY + mcell.MaxY) * 0.5f);
            UpdateEngineTooltip();
            Check("悬停 ☰：有提示（标题 = 菜单）",
                  TooltipTitle == "菜单" && !string.IsNullOrEmpty(TooltipNote),
                  $"标题={TooltipTitle ?? "（空）"}，说明={TooltipNote}");

            PptBarPointerMove(bar.MinX + 6f * dpi, bar.MaxY + 160f * dpi);   // 条外面
            UpdateEngineTooltip();
            SettleFrames(120);
            Check("指针移开条：提示立刻收", !TooltipShown, $"亮={TooltipShown}");

            // 菜单各项：逐项核对有说明（悬停码 100+i，和真实悬停同一套编号）
            bool menuTipsAll = true; string menuTipsMiss = "";
            for (int i = 0; i < PptMenuItemCount; i++)
            {
                PptBarHover = 100 + i;
                UpdateEngineTooltip();
                if (string.IsNullOrEmpty(TooltipTitle) || string.IsNullOrEmpty(TooltipNote))
                { menuTipsAll = false; menuTipsMiss += i + " "; }
            }
            Check("菜单各项都有说明（标题之外）", menuTipsAll,
                  menuTipsAll ? $"{PptMenuItemCount} 项" : $"缺：{menuTipsMiss}");

            PptBarHover = -1;
            ClearEngineTooltip();
            SettleFrames(120);
        }

        // ---- ② 每页一套 + 页内滚动 + 鼠标滚轮三态 ----
        MakePen(400, 420);
        MakePen(520, 420);
        Check("第 1 页写了 2 笔", Doc.Strokes.Count == 2, $"{Doc.Strokes.Count} 条");

        float scrolled;
        {
            void WheelPrefs(string key, string val)
            {
                var d = new Dictionary<string, string>(StringComparer.Ordinal);
                if (key != null) d[key] = val;
                ApplyTouchGesturePrefs(d);
            }

            // 默认：PPT 滚轮翻页（下滚下一页 / 上滚上一页）+ 180ms 节流
            ApplyTouchGesturePrefs(new Dictionary<string, string>());
            int next0 = fake.NextCalls, prev0 = fake.PrevCalls;
            HandleWheel(Wheel(-120));
            bool flipNext = fake.NextCalls == next0 + 1;
            int next1 = fake.NextCalls;
            HandleWheel(Wheel(-120));                 // 冷却内再滚一格：不连跳
            bool throttled = fake.NextCalls == next1;
            SettleFrames(240);
            HandleWheel(Wheel(120));
            bool flipPrev = fake.PrevCalls == prev0 + 1;
            Check("PPT 滚轮默认翻页（下滚下一页 / 上滚上一页）",
                  flipNext && flipPrev, $"Next {next0}→{fake.NextCalls}，Prev {prev0}→{fake.PrevCalls}");
            Check("PPT 滚轮 180ms 节流：同向连滚不连跳", throttled,
                  $"第二次后 NextCalls={fake.NextCalls}（应仍 {next1}）");

            // 切换方向时累计清零：先 -100 不翻，再 +120 应立刻翻上一页（不残留抵消）
            SettleFrames(240);
            int prev1 = fake.PrevCalls;
            HandleWheel(Wheel(-100));
            bool partialNoFlip = fake.NextCalls == next1;
            HandleWheel(Wheel(120));
            Check("PPT 滚轮换向清零累计（不卡顿）",
                  partialNoFlip && fake.PrevCalls == prev1 + 1,
                  $"partialNoFlip={partialNoFlip} PrevCalls {prev1}→{fake.PrevCalls}");

            // 切回「滚动墨迹」
            fake.Slide = 1; fake.SlideId = 256; Step();
            WheelPrefs(TouchGesturePrefs.WheelPptKey, "scroll");
            ViewOffsetY = 0f;
            ClampViewOffset();
            int nextScroll0 = fake.NextCalls;
            HandleWheel(Wheel(-120));
            SettleFrames(120);
            scrolled = ViewOffsetY;
            Check("PPT 滚轮切回滚动墨迹：平滑滚动不翻页",
                  scrolled < -1f && fake.NextCalls == nextScroll0,
                  $"相机 {scrolled:F0}，NextCalls={fake.NextCalls}");

            // 关闭：不滚动也不翻页
            WheelPrefs(TouchGesturePrefs.WheelPptKey, "off");
            float camOff0 = ViewOffsetY;
            int nextOff = fake.NextCalls, prevOff = fake.PrevCalls;
            HandleWheel(Wheel(-120));
            SettleFrames(120);
            Check("PPT 滚轮关闭：不滚动不翻页",
                  MathF.Abs(ViewOffsetY - camOff0) < 0.01f
                  && fake.NextCalls == nextOff && fake.PrevCalls == prevOff,
                  $"相机 {camOff0:F0}→{ViewOffsetY:F0}，Next/Prev {fake.NextCalls}/{fake.PrevCalls}");
            ApplyTouchGesturePrefs(new Dictionary<string, string>());
            fake.Slide = 1; fake.SlideId = 256; Step();
            ViewOffsetY = scrolled;
            ClampViewOffset();
        }
        Check("PPT 页内**照样能滚动**（用户要的那条）", scrolled < -1f, $"相机 {scrolled:F0}");

        fake.Slide = 2; fake.SlideId = 257;
        Step();
        Check("翻到第 2 页", Doc.PageKey == 257, $"页键 {Doc.PageKey}");
        Check("第 2 页是**空的**（隔离的另一半）", Doc.Strokes.Count == 0, $"{Doc.Strokes.Count} 条");
        Check("翻到没去过的页：相机归零", Math.Abs(ViewOffsetY) < 0.01f, $"相机 {ViewOffsetY:F2}");
        MakePen(600, 520);

        fake.Slide = 1; fake.SlideId = 256;
        Step();
        Check("翻回第 1 页：2 笔都在", Doc.Strokes.Count == 2, $"{Doc.Strokes.Count} 条");
        Check("翻回第 1 页：**滚到哪还记得**",
              Math.Abs(ViewOffsetY - scrolled) < 2f, $"相机 {ViewOffsetY:F0}（原来 {scrolled:F0}）");
        Check("页面条数字（界面显示 n/N 用）",
              PptSlide == 1 && PptTotal == 3, $"{PptSlide}/{PptTotal}");

        // ---- ③b 橡皮「清空墨迹」= 只清**当前页**（2026-10-25 用户定）----
        // 当前在第 1 页（2 笔），第 2 页有 1 笔；清完第 1 页，第 2 页必须还在。
        ClearCurrentPageFromUi();
        SettleFrames(150);
        Check("清空墨迹：只清当前页（第 1 页）", Doc.Strokes.Count == 0,
              $"{Doc.Strokes.Count} 条");
        fake.Slide = 2; fake.SlideId = 257;
        Step();
        Check("清空墨迹：第 2 页那 1 笔还在", Doc.Strokes.Count == 1,
              $"{Doc.Strokes.Count} 条");
        fake.Slide = 1; fake.SlideId = 256;
        Step();
        UndoFromUi();
        SettleFrames(150);
        Check("清空墨迹：撤销后第 1 页 2 笔回来", Doc.Strokes.Count == 2,
              $"{Doc.Strokes.Count} 条");
        fake.Slide = 2; fake.SlideId = 257;
        Step();
        Check("清空墨迹：撤销后第 2 页仍是 1 笔", Doc.Strokes.Count == 1,
              $"{Doc.Strokes.Count} 条");
        fake.Slide = 1; fake.SlideId = 256;
        Step();

        // ---- ④ 清除全部墨迹 = 清掉**所有页** + 一步撤销（2026-10-14 用户定的统一口径）----
        ClearAllInkFromUi();
        SettleFrames(150);
        Check("清除全部墨迹：本页清了", Doc.Strokes.Count == 0, $"{Doc.Strokes.Count} 条");

        // **一步撤销**：整份回来（跨页撤销动作，见 ClearSlidesAction）——此刻还在第 1 页
        UndoFromUi();
        SettleFrames(150);
        Check("一步撤销：本页（第 1 页）那 2 笔回来了", Doc.Strokes.Count == 2, $"{Doc.Strokes.Count} 条");
        fake.Slide = 2; fake.SlideId = 257;
        Step();
        Check("一步撤销：**第 2 页那 1 笔也回来了**（跨页）", Doc.Strokes.Count == 1, $"{Doc.Strokes.Count} 条");

        // ---- 撤销栈仍按页（参考 InkClass 的 TimeMachineHistories[页]）----
        // 现在在第 2 页：写一笔 → 撤销 → 重做，动的都是这一页自己的栈。
        MakePen(660, 560);
        Check("第 2 页写一笔（共 2 笔）", Doc.Strokes.Count == 2, $"{Doc.Strokes.Count} 条");
        UndoFromUi();
        SettleFrames(100);
        Check("撤销：撤掉的是**这一页刚写的那笔**", Doc.Strokes.Count == 1, $"{Doc.Strokes.Count} 条");
        RedoFromUi();
        SettleFrames(100);
        Check("重做：又回来了", Doc.Strokes.Count == 2, $"{Doc.Strokes.Count} 条");
        UndoFromUi();
        SettleFrames(100);
        Check("（准备）第 2 页回到 1 笔（后面写盘那几条按 1 笔算）",
              Doc.Strokes.Count == 1, $"{Doc.Strokes.Count} 条");

        // 回到第 1 页：那 2 笔是"清除全部墨迹 → 一步撤销"恢复回来的
        fake.Slide = 1; fake.SlideId = 256;
        Step();
        int page1Count = Doc.Strokes.Count;
        Check("回到第 1 页：2 笔都在（撤销恢复的）", page1Count == 2, $"{page1Count} 条");

        // ---- ⑥ 退出放映：写盘 + 回桌面 ----
        fake.Showing = false;
        Step();
        Check("退出放映：退出 PPT 模式", !PptMode, $"PptMode={PptMode}");
        Check("退出放映：回到 0 号页", Doc.PageKey == 0, $"页键 {Doc.PageKey}");
        Check("退出放映：桌面 3 笔**原样回来**", Doc.Strokes.Count == 3, $"{Doc.Strokes.Count} 条");

        var savedKeys = PptStore.ListPageKeys(fake.Key);
        savedKeys.Sort();
        Check("退出放映：两页都写了盘（且不含桌面页）",
              savedKeys.Count == 2 && savedKeys[0] == 256 && savedKeys[1] == 257,
              $"盘上 {savedKeys.Count} 页：{string.Join(",", savedKeys)}");
        Check("退出放映：Position 记了页码", PptStore.LoadPosition(fake.Key) == 1,
              $"记的是 {PptStore.LoadPosition(fake.Key)}");

        // ---- ⑨ 没有 PPT 时：一个字都不发生 ----
        // ⚠ 顺序有讲究：下面 ⑦ 会 `ResetToSinglePage` **模拟"关掉软件"**——那一句
        // 会把内存里的页全丢掉（**包括桌面页**；桌面批注靠自动存档那条路持久化，
        // 不归 PPT 模式管），所以"桌面批注还在吗"这一条必须排在它之前。
        fake.Showing = false; fake.Connected = false;
        Step();
        Check("连不上 PPT：退出 PPT 模式、回桌面页", !PptMode && Doc.PageKey == 0,
              $"PptMode={PptMode}，页键 {Doc.PageKey}");
        Check("连不上 PPT：桌面批注还在（没被谁清掉）", Doc.Strokes.Count == 3, $"{Doc.Strokes.Count} 条");
        fake.Connected = true;
        Step();

        // ---- ⑦ 再进放映：从盘里读回（模拟关掉软件再打开）----
        Doc.ResetToSinglePage();                    // 内存里的页全丢掉
        Check("（模拟关软件：内存里一页都不剩）",
              Doc.Strokes.Count == 0 && Doc.PageKey == 0, $"页键 {Doc.PageKey}");
        fake.Showing = true; fake.Slide = 1; fake.SlideId = 256;
        Step();
        Check("再进放映：第 1 页从盘里读回来（2 笔）", Doc.Strokes.Count == 2, $"{Doc.Strokes.Count} 条");
        fake.Slide = 2; fake.SlideId = 257;
        Step();
        Check("再进放映：第 2 页也读回来（1 笔）", Doc.Strokes.Count == 1, $"{Doc.Strokes.Count} 条");

        // ---- ⑧ 界面按钮那条路：命令走 PPT、页跟着变 ----
        int nextBefore = fake.NextCalls;
        PptNextFromUi();
        Step();
        Check("点界面“下一页”：命令交给 PPT（NextCalls +1）",
              fake.NextCalls == nextBefore + 1, $"NextCalls={fake.NextCalls}");
        Check("点了“下一页”之后页跟着变（第 3 页）", Doc.PageKey == 258, $"页键 {Doc.PageKey}");
        Check("到末页再点“下一页”不越界（PPT 自己夹住）",
              fake.Slide == 3, $"PPT 第 {fake.Slide} 页");

        // ---- ⑧.2 放映 + 未开白板：**↑↓←→ 全部给 PPT 翻页**（兼容翻页笔，2026-11-23）----
        // 翻页笔的"上一页/下一页"常发 ↑/↓；以前 ↑↓ 被当成滚画布，翻页笔只成功一半。
        {
            Doc.Selected.Clear();
            int prev0 = fake.PrevCalls, next0 = fake.NextCalls;
            RunActionForTest(KeyAction.NudgeUp);
            Step();
            Check("放映中 ↑：翻上一页（PPT Prev）", fake.PrevCalls == prev0 + 1,
                  $"PrevCalls={fake.PrevCalls}（应 {prev0 + 1}）");

            RunActionForTest(KeyAction.NudgeDown);
            Step();
            Check("放映中 ↓：翻下一页（PPT Next）", fake.NextCalls == next0 + 1,
                  $"NextCalls={fake.NextCalls}（应 {next0 + 1}）");

            RunActionForTest(KeyAction.NudgeLeft);
            Step();
            Check("放映中 ←：翻上一页（PPT Prev）", fake.PrevCalls == prev0 + 2,
                  $"PrevCalls={fake.PrevCalls}（应 {prev0 + 2}）");

            RunActionForTest(KeyAction.NudgeRight);
            Step();
            Check("放映中 →：翻下一页（PPT Next）", fake.NextCalls == next0 + 2,
                  $"NextCalls={fake.NextCalls}（应 {next0 + 2}）");

            // PageUp/PageDown 与翻页条同一条路（2026-12-16）；有选中对象时方向热键也仍翻页。
            int prev1 = fake.PrevCalls, next1 = fake.NextCalls;
            RunActionForTest(KeyAction.FlipPageUp);
            Step();
            Check("放映中 PageUp：翻上一页（PPT Prev）", fake.PrevCalls == prev1 + 1,
                  $"PrevCalls={fake.PrevCalls}（应 {prev1 + 1}）");
            RunActionForTest(KeyAction.FlipPageDown);
            Step();
            Check("放映中 PageDown：翻下一页（PPT Next）", fake.NextCalls == next1 + 1,
                  $"NextCalls={fake.NextCalls}（应 {next1 + 1}）");

            if (Doc.Strokes.Count > 0)
            {
                var selProbe = Doc.Strokes[0];
                float selX0 = selProbe.Bounds.MinX;
                Doc.Selected.Add(selProbe);
                int prev2 = fake.PrevCalls, next2 = fake.NextCalls;
                RunActionForTest(KeyAction.PptPrev);
                Step();
                Check("放映中有选中对象：← 仍翻上一页、不微调对象",
                      fake.PrevCalls == prev2 + 1 && Math.Abs(selProbe.Bounds.MinX - selX0) < 0.01f,
                      $"PrevCalls={fake.PrevCalls}（应 {prev2 + 1}） X={selProbe.Bounds.MinX:F2}（应 {selX0:F2}）");
                RunActionForTest(KeyAction.PptNext);
                Step();
                Check("放映中有选中对象：→ 仍翻下一页、不微调对象",
                      fake.NextCalls == next2 + 1 && Math.Abs(selProbe.Bounds.MinX - selX0) < 0.01f,
                      $"NextCalls={fake.NextCalls}（应 {next2 + 1}） X={selProbe.Bounds.MinX:F2}（应 {selX0:F2}）");
                Doc.Selected.Clear();
            }
        }

        // ---- ⑧.5 PPT 控件条（PptBar）：2026-09-26 定形态，2026-11-15 拆出 ☰ ----
        //      一条、默认屏幕左下角、可拖可记；点箭头翻页、点页码开页号面板、
        //      点最右 ☰ 开菜单、按住页码格拖挪位置。
        {
            float screenW = _virtualW, screenBottom = _virtualY + _virtualH;

            // 尺寸：**高度跟主界面那条走**、**中区是黄金矩形**。这两条断言是"同一个数写在
            // 两处"的那道保险：`PptBar.BarH` 在引擎里、`Tokens.BarHeight` 在界面里，
            // 改了一个忘了另一个，这里当场红（同 `--shapebandtest` 盯"加图形漏自检"的思路）。
            Check("PPT 条的高 = 主界面那条的高",
                  Math.Abs(PptBar.BarH - InkUi.Tokens.BarHeight) < 0.01f,
                  $"PptBar.BarH={PptBar.BarH}，Tokens.BarHeight={InkUi.Tokens.BarHeight}");
            Check("页码格是黄金矩形",
                  Math.Abs(PptBar.PageCellW / PptBar.BarH - 1.618f) < 0.02f,
                  $"页码格 {PptBar.PageCellW:F0} ÷ 高 {PptBar.BarH} = {PptBar.PageCellW / PptBar.BarH:F3}（黄金比 1.618）");
            Check("条宽 = ◀ + 页码格 + ▶ + 分隔带 + ☰（≈219）",
                  Math.Abs(PptBar.BarW - (PptBar.ArrowW * 2f + PptBar.PageCellW
                                          + PptBar.MenuGapW + PptBar.MenuBtnW)) < 0.01f
                  && PptBar.BarW > 219f - 8f && PptBar.BarW < 219f + 8f,
                  $"BarW={PptBar.BarW:F0}");
            Check("菜单宽固定 180、**不跟条同宽**",
                  Math.Abs(PptBar.MenuW - 180f) < 0.01f && PptBar.BarW > PptBar.MenuW + 20f,
                  $"MenuW={PptBar.MenuW:F0}，BarW={PptBar.BarW:F0}");
            // 合并条（阶段 3A）：翻页 + 菜单 + 缩放组（PPT / PDF 带缩放，白板无）——不再有独立 Focus 格。
            {
                bool hasZoom = BarHasZoom;
                bool vert = PptBarVertical;
                var (mw, mh) = PptBar.MergedSize(hasZoom, vert);
                var mb = PptBar.MergedRectAt(0, 0, DpiScale, hasZoom, vert);
                var zPct = PptBar.MergedZoomPctCell(mb, DpiScale, vert);
                float zx = (zPct.MinX + zPct.MaxX) * 0.5f;
                float zy = (zPct.MinY + zPct.MaxY) * 0.5f;
                Check("PPT 合并条：含缩放组三格、无独立 Focus 格",
                      !PptFocusBar
                      && Math.Abs(mw - PptBar.MergedSize(true, false).W) < 0.1f
                      && Math.Abs(mh - PptBar.MergedSize(true, false).H) < 0.1f
                      && PptBar.MergedZoneAt(mb, zx, zy, DpiScale, hasZoom, vert) == PptBarZone.ZoomPct,
                      $"宽={mw:F1} 高={mh:F1} focus={PptFocusBar} zPct={zx:F0}");
            }

            // 菜单锚法（纯几何，不碰运行状态）：条在左半边 → 左缘对齐；右半边 → 右缘对齐。
            // 只按屏幕中线分（不按"右边放不放得下"），否则条拖到某条线上菜单会突然换边。
            {
                var scr = new RectF { MinX = _virtualX, MinY = _virtualY,
                                      MaxX = _virtualX + screenW, MaxY = screenBottom };
                float bw = PptBar.BarW * DpiScale, bh = PptBar.BarH * DpiScale;
                float top = scr.MaxY - 200f;
                var leftBar = new RectF { MinX = scr.MinX + 40f, MinY = top,
                                          MaxX = scr.MinX + 40f + bw, MaxY = top + bh };
                var rightBar = new RectF { MinX = scr.MaxX - 40f - bw, MinY = top,
                                           MaxX = scr.MaxX - 40f, MaxY = top + bh };
                var lm = PptBar.MenuRect(leftBar, PptMenuItemCount, DpiScale, scr);
                var rm = PptBar.MenuRect(rightBar, PptMenuItemCount, DpiScale, scr);
                Check("菜单外缘对齐：条在左 → 左缘齐、条在右 → 右缘齐；宽固定、在屏幕里",
                      Math.Abs(lm.MinX - leftBar.MinX) < 0.6f
                      && Math.Abs(rm.MaxX - rightBar.MaxX) < 0.6f
                      && Math.Abs((lm.MaxX - lm.MinX) - PptBar.MenuW * DpiScale) < 0.6f
                      && Math.Abs((rm.MaxX - rm.MinX) - PptBar.MenuW * DpiScale) < 0.6f
                      && lm.MaxY <= leftBar.MinY + 0.5f && rm.MaxY <= rightBar.MinY + 0.5f,
                      $"左: {lm.MinX - leftBar.MinX:F1}px 差；右: {rm.MaxX - rightBar.MaxX:F1}px 差；"
                      + $"宽 {lm.MaxX - lm.MinX:F0}/{rm.MaxX - rm.MinX:F0}（应 {PptBar.MenuW * DpiScale:F0}）");

                // 条贴着屏幕顶：上方没地方 → 改开在**下方**（不能伸到屏幕外）
                var topBar = new RectF { MinX = scr.MinX + 40f, MinY = scr.MinY + 10f,
                                         MaxX = scr.MinX + 40f + bw, MaxY = scr.MinY + 10f + bh };
                var tm = PptBar.MenuRect(topBar, PptMenuItemCount, DpiScale, scr);
                Check("菜单上方放不下时：开在条的下方、仍在屏幕里",
                      tm.MinY >= topBar.MaxY - 0.5f && tm.MaxY <= scr.MaxY
                      && tm.MinX >= scr.MinX + PptBar.MenuMargin * DpiScale - 0.5f,
                      $"菜单 y {tm.MinY:F0}..{tm.MaxY:F0}，条底 {topBar.MaxY:F0}，屏底 {scr.MaxY:F0}");
            }

            // 默认位置：**屏幕左下角**（用户："因为 PPT 本来的工具就在这里"）。
            // 先清干净：上一次自检可能把位置留在临时配置里了（不清的话这一条会飘）。
            SetUiPref("pptBarX", null);
            SetUiPref("pptBarY", null);
            ResetPptBarPosForTest();
            var bar = PptBarRect();
            float defX = _virtualX + PptBar.EdgeMargin * DpiScale;
            float defY = screenBottom - PptBar.EdgeMargin * DpiScale - PptBar.BarH * DpiScale;
            var uiBarCheck = CurrentUi?.QueryBounds() ?? default;
            float uiTopPx = uiBarCheck.IsEmpty ? float.NaN : uiBarCheck.MinY * DpiScale;
            bool atDefault = Math.Abs(bar.MinX - defX) < 1f && Math.Abs(bar.MinY - defY) < 1f;
            bool liftedAboveUi = !float.IsNaN(uiTopPx)
                && Math.Abs(bar.MinX - defX) < 1f
                && Math.Abs(bar.MaxY - (uiTopPx - 8f * DpiScale)) < 1.5f;
            Check("默认位置 = 屏幕左下角、整条在屏幕里",
                  (atDefault || liftedAboveUi)
                  && bar.MaxX <= _virtualX + screenW && bar.MaxY <= screenBottom,
                  $"条 x {bar.MinX:F0}..{bar.MaxX:F0}，y {bar.MinY:F0}..{bar.MaxY:F0}");

            // ---- P3.4c Profile 锚点 opt-in（pptPageBar）：锚点/偏移/items(focus) 驱动几何，
            //      条内固定热区语义不变；清空契约后恢复旧默认像素。----
            {
                float u = UiUnit;
                var sb = new RectF { MinX = _virtualX, MinY = _virtualY,
                                     MaxX = _virtualX + screenW, MaxY = screenBottom };
                ApplyBarLayoutFromUi(new UiBarLayoutProfile
                {
                    PptPageBar = new UiBarSurfaceLayout
                    {
                        Anchor = UiBarAnchor.TopRight, OffsetX = 24f, OffsetY = 32f,
                        Items = UiBarItem.PageCore | UiBarItem.PageFocus,
                    },
                });
                ResetPptBarPosForTest();
                var customBar = PptBarRect();
                float mw = PptBar.MergedSize(hasZoom: true, vertical: false).W;
                float wantX = sb.MaxX - 24f * u - mw * u;
                float wantY = sb.MinY + 32f * u;
                float cmidY = (customBar.MinY + customBar.MaxY) * 0.5f;
                var cmc = PptBar.MergedMenuCell(customBar, u, hasZoom: true, vertical: false);
                var cpc = PptBar.MergedPageCell(customBar, u, vertical: false);
                Check("Profile 锚点：pptPageBar 落在 topRight(24,32)、宽度 = 合并条",
                      Math.Abs(customBar.MinX - wantX) < 1f && Math.Abs(customBar.MinY - wantY) < 1f
                      && Math.Abs((customBar.MaxX - customBar.MinX) - mw * u) < 1f,
                      $"条 ({customBar.MinX:F1},{customBar.MinY:F1}) 期望 ({wantX:F1},{wantY:F1})");
                Check("Profile 锚点：条内 ◀/页码/▶/☰ 热区语义不变",
                      PptBar.MergedZoneAt(customBar, customBar.MinX + 2f, cmidY, u, true, false) == PptBarZone.LeftArrow
                      && PptBar.MergedZoneAt(customBar, (cpc.MinX + cpc.MaxX) * 0.5f, cmidY, u, true, false) == PptBarZone.Page
                      && PptBar.MergedZoneAt(customBar, (cmc.MinX + cmc.MaxX) * 0.5f, cmidY, u, true, false) == PptBarZone.Menu,
                      $"左端/页码/菜单 zone={PptBar.MergedZoneAt(customBar, customBar.MinX + 2f, cmidY, u, true, false)}");

                ApplyBarLayoutFromUi(new UiBarLayoutProfile
                {
                    PptPageBar = new UiBarSurfaceLayout
                    {
                        Anchor = UiBarAnchor.TopRight, OffsetX = 24f, OffsetY = 32f,
                        Items = UiBarItem.PageCore,
                    },
                });
                ResetPptBarPosForTest();
                var noFocusBar = PptBarRect();
                Check("Profile items 去 ppt.focus：聚焦不出现、宽仍为合并条",
                      !PptFocusBar
                      && Math.Abs((noFocusBar.MaxX - noFocusBar.MinX) - mw * u) < 1f,
                      $"focus={PptFocusBar} 宽={noFocusBar.MaxX - noFocusBar.MinX:F1}");

                ApplyBarLayoutFromUi(new UiBarLayoutProfile());
                ResetPptBarPosForTest();
                var restoredBar = PptBarRect();
                Check("清空 Profile 契约：恢复默认左下几何",
                      Math.Abs(restoredBar.MinX - defX) < 1f
                      && Math.Abs((restoredBar.MaxX - restoredBar.MinX) - mw * u) < 1f,
                      $"条 ({restoredBar.MinX:F1},{restoredBar.MinY:F1})");
            }

            // 点右端 ▶ = 下一页（命令给 PPT）。▶ 现在**不在条的最右**了（最右是 ☰），
            // 所以位置必须按 ArrowCell 取——照旧用 `bar.MaxX - ArrowW/2` 会点到 ☰ 上。
            int nextBefore2 = fake.NextCalls;
            var rightArrowCell = PptBar.MergedArrowCell(bar, prev: false, DpiScale, PptBarVertical);
            float arX = (rightArrowCell.MinX + rightArrowCell.MaxX) * 0.5f;
            float arY = (bar.MinY + bar.MaxY) * 0.5f;
            bool ate = PptBarPointerDown(arX, arY);
            Step();
            Check("点右端 ▶：这一下归它、命令给 PPT",
                  ate && fake.NextCalls == nextBefore2 + 1, $"吃掉={ate}，NextCalls={fake.NextCalls}");

            // ---- 回归（2026-12-28）：触摸首点箭头即翻页，抬起后悬停高亮清零（不卡灰） ----
            {
                var savedDev = LastPointerType;
                LastPointerType = Native.PT_TOUCH;
                var touchArrow = PptBar.MergedArrowCell(bar, prev: false, DpiScale, PptBarVertical);
                float tx = (touchArrow.MinX + touchArrow.MaxX) * 0.5f;
                float ty = (bar.MinY + bar.MaxY) * 0.5f;
                PptBarPointerMove(tx, ty);                     // 首触 update：箭头高亮变灰
                bool touchHovered = PptBarHover == (int)PptBarZone.RightArrow;
                int nextBeforeTouch = fake.NextCalls;
                bool ateTouch = PptBarPointerDown(tx, ty);     // 首点按下即翻页
                PptBarPointerUp(tx, ty);                       // 抬起：清掉触摸悬停高亮
                Step();
                Check("触摸点 ▶：首点即翻页、抬起后 hover == -1（不卡灰）",
                      touchHovered && ateTouch && fake.NextCalls == nextBeforeTouch + 1
                      && PptBarHover == -1,
                      $"悬停={touchHovered} 吃掉={ateTouch} NextCalls={nextBeforeTouch}→{fake.NextCalls} "
                      + $"抬起后 hover={PptBarHover}");
                LastPointerType = savedDev;
            }

            // 点页码格 → **直接开页号面板**（2026-11-15：菜单搬去 ☰ 之后回归本职）。
            // 先把页数设成 12（页号面板铺成 2 行）：3 页时面板只有一行、点"第 5 格"根本不在面板里，
            // 那样测的是"点面板外"——**用例要挑有代表性的输入**（这坑自检当场踩了一次）。
            fake.Total = 12;
            Step();
            float midX = (bar.MinX + bar.MaxX) * 0.5f, midY = (bar.MinY + bar.MaxY) * 0.5f;
            var pageCell = PptBar.MergedPageCell(bar, DpiScale, PptBarVertical);
            float pageX = (pageCell.MinX + pageCell.MaxX) * 0.5f;
            PptBarPointerDown(pageX, midY);
            PptBarPointerUp(pageX, midY);
            Check("点页码：**直接开页号面板**、菜单不开（2026-11-15）",
                  PptPagePanelOpen && !PptMenuOpen, $"菜单={PptMenuOpen}，面板={PptPagePanelOpen}");
            PptPanelRect(out var panel);
            Check("面板长在条的上方、在屏幕里",
                  panel.MaxY <= bar.MinY + 0.5f && panel.MinY >= _virtualY
                  && panel.MaxX <= _virtualX + screenW,
                  $"面板 y {panel.MinY:F0}..{panel.MaxY:F0}，条顶 {bar.MinY:F0}");

            // 点面板里第 5 格 → 跳到第 5 页、**面板保持打开**（2026-10-09 用户定：
            // "点错了可以继续点，只有点其他地方才消失"）。
            int gotoBefore = fake.GotoCalls;
            PptPanelCellRectAt(4, out var cell5);
            Check("第 5 格落在面板里（页数够、格子才排得下）",
                  panel.Contains((cell5.MinX + cell5.MaxX) * 0.5f, (cell5.MinY + cell5.MaxY) * 0.5f),
                  $"格中心 ({(cell5.MinX + cell5.MaxX) * 0.5f:F0},{(cell5.MinY + cell5.MaxY) * 0.5f:F0})，面板 {panel.MinX:F0}..{panel.MaxX:F0}");
            bool ateCell = PptBarPointerDown((cell5.MinX + cell5.MaxX) * 0.5f,
                                             (cell5.MinY + cell5.MaxY) * 0.5f);
            Step();
            Check("点面板第 5 格：跳页命令给 PPT、**面板保持打开**",
                  ateCell && fake.GotoCalls == gotoBefore + 1 && fake.GotoTarget == 5 && PptPagePanelOpen,
                  $"GotoCalls={fake.GotoCalls}，跳到第 {fake.GotoTarget} 页，面板={PptPagePanelOpen}");

            // 接着点第 3 格（用户要的"点错了接着点"）：再跳一次、面板仍开着
            PptPanelCellRectAt(2, out var cell3);
            bool ateCell2 = PptBarPointerDown((cell3.MinX + cell3.MaxX) * 0.5f,
                                              (cell3.MinY + cell3.MaxY) * 0.5f);
            Step();
            Check("再点第 3 格：继续跳页、面板还开着",
                  ateCell2 && fake.GotoCalls == gotoBefore + 2 && fake.GotoTarget == 3 && PptPagePanelOpen,
                  $"GotoCalls={fake.GotoCalls}，跳到第 {fake.GotoTarget} 页，面板={PptPagePanelOpen}");

            // 点别处：面板收起（这才是收起的路径；下面几段要重新走"点页码 / 点 ☰"入口）
            PptBarPointerDown(_virtualX + 6f, _virtualY + 6f);
            Check("点别处：面板收起", !PptPagePanelOpen, $"面板={PptPagePanelOpen}");

            // ---- 页号面板：**每一个格子的悬停都要准**（用户 2026-09-27 报的）----
            // 原话："PPT 的悬停页码好像不是那么准确……后面的页码还落在外面。"
            // 逐格量两件事（不靠眼睛）：
            //   ① 整格在面板矩形里（画得出来、也点得到）；
            //   ② 悬停能命中它自己（hover == 200+i，绘制的高亮就是照这个比对的）。
            // 用 75 页（8 行）压：行数一多，"后面的行"最容易暴露坐标算错。
            // 面板走**真实入口**打开（点页码 → 松手），不直接改状态（那个属性是只读的）。
            fake.Total = 75;
            Step();
            bar = PptBarRect();
            midY = (bar.MinY + bar.MaxY) * 0.5f;
            pageCell = PptBar.MergedPageCell(bar, DpiScale, PptBarVertical);
            pageX = (pageCell.MinX + pageCell.MaxX) * 0.5f;
            PptBarPointerDown(pageX, midY);                // 点页码 → 页号面板
            PptBarPointerUp(pageX, midY);
            Check("（准备）75 页时页号面板已打开", PptPagePanelOpen, $"面板={PptPagePanelOpen}");
            PptPanelRect(out var panel75);
            int cellsBad = 0; string firstBadCell = "（全部命中）";
            for (int i = 0; i < 75; i++)
            {
                PptPanelCellRectAt(i, out var c);
                bool inPanel = panel75.Contains(c.MinX, c.MinY) && panel75.Contains(c.MaxX, c.MaxY);
                PptBarPointerMove((c.MinX + c.MaxX) * 0.5f, (c.MinY + c.MaxY) * 0.5f);
                bool hot = PptBarHover == 200 + i;
                if (!inPanel || !hot)
                {
                    cellsBad++;
                    if (cellsBad == 1)
                        firstBadCell = $"第 {i + 1} 格：在面板内={inPanel}、悬停命中={hot}"
                                     + $"，格 ({c.MinX:F0},{c.MinY:F0})-({c.MaxX:F0},{c.MaxY:F0})"
                                     + $"，面板 ({panel75.MinX:F0},{panel75.MinY:F0})-({panel75.MaxX:F0},{panel75.MaxY:F0})";
                }
            }
            Check("页号面板 · 75 页逐格：都在面板内、悬停都能命中",
                  cellsBad == 0, $"坏格 {cellsBad} 个；{firstBadCell}");

            // —— 页数多到"面板顶到屏幕顶"时，面板底部会**压到条上** ——
            // 那时悬停判定必须**面板优先**（与按下分派 PptBarPointerDown 同一个顺序：
            // 菜单 → 面板 → 条）。原来悬停这边是"条优先"——两处顺序不一致，
            // 表现就是"格子明明看得见、悬停不亮，按下去却真跳页"。
            // 用户 2026-09-27 报的"悬停页码不准确"最可能就是这个。
            fake.Total = 400;
            Step();
            // 先把 75 页那一轮开着的页号面板收掉（不先收，下面"点页码"会被面板吃掉）
            PptBarPointerDown(_virtualX + 6f, _virtualY + 6f);
            bar = PptBarRect();
            midY = (bar.MinY + bar.MaxY) * 0.5f;
            pageCell = PptBar.MergedPageCell(bar, DpiScale, PptBarVertical);
            pageX = (pageCell.MinX + pageCell.MaxX) * 0.5f;
            PptBarPointerDown(pageX, midY);                // 点页码 → 页号面板
            PptBarPointerUp(pageX, midY);
            PptPanelRect(out var panelBig);
            Check("大页数（400 页）：面板被夹顶、确实压到条上（构造出了问题现场）",
                  panelBig.MaxY > bar.MinY + 0.5f,
                  $"面板底 {panelBig.MaxY:F0}，条顶 {bar.MinY:F0}（面板高 {panelBig.MaxY - panelBig.MinY:F0}）");
            int clash = -1;
            for (int i = 0; i < 400; i++)
            {
                PptPanelCellRectAt(i, out var c);
                float ccx = (c.MinX + c.MaxX) * 0.5f, ccy = (c.MinY + c.MaxY) * 0.5f;
                if (bar.Contains(ccx, ccy)) { clash = i; break; }   // 格子中心落在条上 = 冲突点
            }
            if (clash >= 0)
            {
                PptPanelCellRectAt(clash, out var cc);
                PptBarPointerMove((cc.MinX + cc.MaxX) * 0.5f, (cc.MinY + cc.MaxY) * 0.5f);
                Check($"重叠区里第 {clash + 1} 格：悬停命中**面板**（不是条）",
                      PptBarHover == 200 + clash,
                      $"hover={PptBarHover}（期望 {200 + clash}；条 zone 最大 {(int)PptBarZone.Page} 一档）");
            }
            else
            {
                Check("大页数：没有格子中心落在条上（这次构造不出冲突点）", true, "跳过");
            }
            PptBarPointerDown(_virtualX + 6f, _virtualY + 6f);   // 点别处：把面板收起来（真实路径）
            Check("（收尾）点别处后面板已收起", !PptPagePanelOpen, $"面板={PptPagePanelOpen}");
            fake.Total = 12;
            Step();

            // 页码格：按住 750ms 不动 → 不会自己开面板（单击判据仍是"松手才算"）；
            // 松手 = 一次正常单击 → 页号面板打开；再点一下 = 收起。
            bar = PptBarRect();
            midX = (bar.MinX + bar.MaxX) * 0.5f; midY = (bar.MinY + bar.MaxY) * 0.5f;
            pageCell = PptBar.MergedPageCell(bar, DpiScale, PptBarVertical);
            pageX = (pageCell.MinX + pageCell.MaxX) * 0.5f;
            var menuCell = PptBar.MergedMenuCell(bar, DpiScale, BarHasZoom, PptBarVertical);
            float menuX = (menuCell.MinX + menuCell.MaxX) * 0.5f;
            PptBarPointerDown(pageX, midY);
            SettleFrames(750);                     // 按着不动也不该有面板（松手才算）
            Check("按住 750ms 不动：面板 / 菜单都没开", !PptPagePanelOpen && !PptMenuOpen,
                  $"面板={PptPagePanelOpen}，菜单={PptMenuOpen}");
            PptBarPointerUp(pageX, midY);
            Check("松手 = 单击：页号面板打开", PptPagePanelOpen, $"面板={PptPagePanelOpen}");
            PptBarPointerDown(pageX, midY);        // 再点页码格 = 收起（不鬼打墙）
            Check("再点页码格：面板收起", !PptPagePanelOpen, $"面板={PptPagePanelOpen}");

            // ☰（2026-11-15 新增）：**按下即开**，同一颗键再按一下收起；
            // 菜单开着时点 ☰ 不许"收起来又立刻打开"（鬼打墙）。
            Check("（准备）菜单 / 面板都收着", !PptMenuOpen && !PptPagePanelOpen,
                  $"菜单={PptMenuOpen}，面板={PptPagePanelOpen}");
            PptBarPointerDown(menuX, midY);
            Check("点 ☰：菜单打开", PptMenuOpen && !PptPagePanelOpen,
                  $"菜单={PptMenuOpen}，面板={PptPagePanelOpen}");
            PptBarPointerDown(menuX, midY);
            Check("菜单开着再点 ☰：收起（不鬼打墙）", !PptMenuOpen, $"菜单={PptMenuOpen}");
            // 面板开着时点 ☰：换成菜单（两层不并存）
            PptBarPointerDown(pageX, midY); PptBarPointerUp(pageX, midY);
            Check("（准备）页号面板已打开", PptPagePanelOpen, $"面板={PptPagePanelOpen}");
            PptBarPointerDown(menuX, midY);
            Check("面板开着点 ☰：面板收起、菜单打开", PptMenuOpen && !PptPagePanelOpen,
                  $"菜单={PptMenuOpen}，面板={PptPagePanelOpen}");
            PptBarPointerDown(menuX, midY);        // 收起，别影响后面的拖动用例
            PptBarPointerDown(_virtualX + 6f, _virtualY + 6f);   // 点别处：什么都不发生
            Check("点别处：菜单仍是收起的", !PptMenuOpen, $"菜单={PptMenuOpen}");

            // 分隔带（页码组与 ☰ 之间的 8 宽）不是热区：**但必须被吃掉**，
            // 漏下去就变成画布上的一笔（拖动也不许从这儿起手）。
            float divX = PptBar.MergedDivider1Pos(PptBarRect(), DpiScale, PptBarVertical);
            Check("分隔带：不算热区、但这一下归条（不漏成笔画）",
                  PptBar.MergedZoneAt(PptBarRect(), divX, midY, DpiScale, BarHasZoom, PptBarVertical) == PptBarZone.None
                  && PptBarPointerDown(divX, midY) && !PptBarDragging,
                  $"zone={PptBar.MergedZoneAt(PptBarRect(), divX, midY, DpiScale, BarHasZoom, PptBarVertical)}，拖动={PptBarDragging}");

            // 条内顺序**固定、不镜像**：拖到屏幕右半边，页码组仍在左、☰ 仍最右。
            {
                var now = PptBarRect();
                float nowMidY = (now.MinY + now.MaxY) * 0.5f;
                var nowMenu = PptBar.MergedMenuCell(now, DpiScale, BarHasZoom, PptBarVertical);
                var nowIn = PptBar.MergedZoomInCell(now, DpiScale, PptBarVertical);
                Check("条内顺序固定：◀ 在左、☰ 在菜单格、＋ 在最右（不镜像）",
                      PptBar.MergedZoneAt(now, now.MinX + 2f, nowMidY, DpiScale, BarHasZoom, PptBarVertical) == PptBarZone.LeftArrow
                      && PptBar.MergedZoneAt(now, (nowMenu.MinX + nowMenu.MaxX) * 0.5f, nowMidY, DpiScale, BarHasZoom, PptBarVertical) == PptBarZone.Menu
                      && PptBar.MergedZoneAt(now, (nowIn.MinX + nowIn.MaxX) * 0.5f, nowMidY, DpiScale, BarHasZoom, PptBarVertical) == PptBarZone.ZoomIn,
                      $"左端={PptBar.MergedZoneAt(now, now.MinX + 2f, nowMidY, DpiScale, BarHasZoom, PptBarVertical)}，"
                      + $"菜单={(nowMenu.MinX + nowMenu.MaxX) * 0.5f:F0}/{nowMidY:F0}，＋={(nowIn.MinX + nowIn.MaxX) * 0.5f:F0}");
            }

            // **上课时拖不动**（2027-01-01 学校反馈：点页码手一滑就把条拖跑了）
            {
                SetBarsLockedInClassFromUi(true);
                var still = PptBarRect();
                var pc = PptBar.MergedPageCell(still, DpiScale, PptBarVertical);
                float px = (pc.MinX + pc.MaxX) * 0.5f, py = (pc.MinY + pc.MaxY) * 0.5f;
                PptBarPointerDown(px, py);
                PptBarPointerMove(px + 240f, py - 320f);
                bool moving = PptBarDragging;
                PptBarPointerUp(px + 240f, py - 320f);
                Check("放映中按住页码滑走：条不动、滑出格子松手也不开面板",
                      !moving && !PptPagePanelOpen && !PptMenuOpen
                      && MathF.Abs(PptBarRect().MinX - still.MinX) < 0.01f,
                      $"拖动={moving}，面板={PptPagePanelOpen}，x {still.MinX:F0} → {PptBarRect().MinX:F0}");
                SetBarsLockedInClassFromUi(false);
            }

            // 设置页里摆条：**按下就移** → 直接拖动，不用长按
            EditBarsForTest(true);
            // 抓的是页码格，不是条中心：PPT 聚焦时条右端多一格放大镜，几何中心已经不在页码格。
            bar = PptBarRect();
            var dragCell = PptBar.MergedPageCell(bar, DpiScale, PptBarVertical);
            float gx = (dragCell.MinX + dragCell.MaxX) * 0.5f, gy = (bar.MinY + bar.MaxY) * 0.5f;
            PptBarPointerDown(gx, gy);
            PptBarPointerMove(gx + 240f, gy - 320f);      // 一步就过阈值，**不用等 600ms**
            Check("按下就移（不用长按）：直接进入拖动", PptBarDragging, $"拖动={PptBarDragging}");
            PptBarPointerUp(gx + 240f, gy - 320f);
            var barMoved = PptBarRect();
            Check("松手：条真的挪了位置、且不是在拖了",
                  Math.Abs(barMoved.MinX - bar.MinX) > 100f && !PptBarDragging,
                  $"x {bar.MinX:F0} → {barMoved.MinX:F0}，y {bar.MinY:F0} → {barMoved.MinY:F0}");
            Check("松手：位置**存进了偏好**（重启还在）",
                  GetUiPref("pptBarX") != null && GetUiPref("pptBarY") != null,
                  $"pptBarX={GetUiPref("pptBarX")}，pptBarY={GetUiPref("pptBarY")}");

            // 模拟"关掉软件再打开"：退出放映（清内存位置）→ 再进放映（EnterPptMode 会读回）
            float keptX = barMoved.MinX, keptY = barMoved.MinY;
            EditBarsForTest(false);
            fake.Showing = false; Step();                    // 退出放映
            ResetPptBarPosForTest();                         // 内存里的位置清掉（重启后就是这状态）
            fake.Showing = true; fake.Slide = 1; fake.SlideId = 256; Step();   // 再进放映
            var barBack = PptBarRect();
            Check("再进放映：位置从盘里读回来（重启还在这个位置）",
                  Math.Abs(barBack.MinX - keptX) < 2f && Math.Abs(barBack.MinY - keptY) < 2f,
                  $"记的是 ({keptX:F0},{keptY:F0})，读回来 ({barBack.MinX:F0},{barBack.MinY:F0})");

            EditBarsForTest(true);
            // 拖到屏幕外：必须被夹住（**拖出去找不回来**是这个功能最坏的失败模式）
            bar = PptBarRect();
            dragCell = PptBar.MergedPageCell(bar, DpiScale, PptBarVertical);
            gx = (dragCell.MinX + dragCell.MaxX) * 0.5f; gy = (bar.MinY + bar.MaxY) * 0.5f;
            PptBarPointerDown(gx, gy);
            PptBarPointerMove(_virtualX - 5000f, screenBottom + 5000f);   // 拼命往屏幕外拖（按下就移）
            PptBarPointerUp(_virtualX - 5000f, screenBottom + 5000f);
            var bc = PptBarRect();
            Check("拖到屏幕外：被夹住、整条还在屏幕里",
                  bc.MinX >= _virtualX && bc.MinY >= _virtualY
                  && bc.MaxX <= _virtualX + screenW && bc.MaxY <= screenBottom,
                  $"条 x {bc.MinX:F0}..{bc.MaxX:F0}，y {bc.MinY:F0}..{bc.MaxY:F0}");

            // ---- **拖起来了，松手就不许弹菜单**（用户 2026-09-27 报过"拖页码时弹菜单"）----
            // 现在"拖"和"单击"是同一次按下的两条岔路：移动超阈值 → 变拖动、按下标记清掉，
            // 松手只放条，不会再被当成单击去开菜单。
            bar = PptBarRect();
            dragCell = PptBar.MergedPageCell(bar, DpiScale, PptBarVertical);
            gx = (dragCell.MinX + dragCell.MaxX) * 0.5f; gy = (bar.MinY + bar.MaxY) * 0.5f;
            PptBarPointerDown(gx, gy);
            PptBarPointerMove(gx + 30f, gy - 12f);        // 慢慢拖起来（过阈值）
            SettleFrames(750);                            // 过 600ms：以前这里会弹菜单
            EditBarsForTest(true);                        // 真设置页没开，跑帧时界面会把"摆条"收回去、条回原处
            PptBarPointerMove(gx + 30f, gy - 12f);
            Check("拖动中（含过 600ms）：**不弹菜单**（拖和单击是两条路）",
                  !PptMenuOpen, $"菜单={PptMenuOpen}，拖动={PptBarDragging}");
            PptBarPointerUp(gx + 30f, gy - 12f);
            EditBarsForTest(false);
            Check("松手：拖动正常结束、**不弹菜单**",
                  !PptBarDragging && !PptMenuOpen && Math.Abs(PptBarRect().MinX - bar.MinX) > 20f,
                  $"拖动={PptBarDragging}，菜单={PptMenuOpen}，x {bar.MinX:F0} → {PptBarRect().MinX:F0}");

            // ---- PPT 浮层（条 / 菜单 / 页号面板）上的光标：一律箭头 ----
            // 与图库面板同型的洞（"一块是界面就是界面"，见 Engine.PointerOnDrawnChrome）：
            // 以前悬停在条上时顶着的是工具光标（框选=十字、笔=斜笔），笔/激光/橡皮的
            // 落点反馈还会画到条上面。判据已收进 PointerOnDrawnChrome（含 PptBarContains）。
            {
                var keepTool = Tool;
                float keepPx = PointerX, keepPy = PointerY;
                bar = PptBarRect();
                midX = (bar.MinX + bar.MaxX) * 0.5f; midY = (bar.MinY + bar.MaxY) * 0.5f;
                Tool = Tool.Marquee;                        // 框选：画布上是十字，最容易暴露
                PointerX = midX; PointerY = midY;
                ScreenToCanvas(ref PointerX, ref PointerY); // 光标判定用画布坐标
                Check("PPT 条上：光标是箭头（不是十字）",
                      ComputeCursorKind() == CursorKind.Default,
                      $"光标={Cursors.Name(ComputeCursorKind())}");
                Check("PPT 条上：落点反馈不画（不顶着圆环）",
                      DrawnCursor == ToolCursorShape.None, $"DrawnCursor={DrawnCursor}");
                Tool = keepTool;
                PointerX = keepPx; PointerY = keepPy;
            }

            // ---- 菜单：**点最右 ☰ 开**（2026-11-15）；七项逐项点一遍 ----
            // （"加一项漏一处"是这个仓库的老毛病，见 架构-分层与规则.md 五-7）
            bar = PptBarRect();
            midY = (bar.MinY + bar.MaxY) * 0.5f;
            menuCell = PptBar.MergedMenuCell(bar, DpiScale, BarHasZoom, PptBarVertical);
            menuX = (menuCell.MinX + menuCell.MaxX) * 0.5f;
            Check("菜单七项（存/放/历史/另存为/图片/清/退；「指定页码跳转」已删）",
                  PptMenuItemCount == 7
                  && PptMenuItemText(0) == "自动保存墨迹" && PptMenuItemText(1) == "回放本页墨迹"
                  && PptMenuItemText(2) == "历史墨迹…" && PptMenuItemText(3) == "另存为带板书 PPT"
                  && PptMenuItemText(4) == "另存为带板书图片"
                  && PptMenuItemText(5) == "清除全部墨迹" && PptMenuItemText(6) == "结束本次放映",
                  $"{PptMenuItemText(0)} / {PptMenuItemText(1)} / {PptMenuItemText(2)} / "
                  + $"{PptMenuItemText(3)} / {PptMenuItemText(4)} / {PptMenuItemText(5)} / {PptMenuItemText(6)}");

            // ① 点 ☰ = 开菜单
            PptBarPointerDown(menuX, midY);
            Check("点 ☰：菜单打开", PptMenuOpen, $"菜单={PptMenuOpen}");

            // ①.5 「回放本页墨迹」（索引 1）：有墨迹 → 点了起回放、菜单收起
            Check("（准备）当前页有墨迹可回放", Doc.Strokes.Count > 0, $"{Doc.Strokes.Count} 笔");
            PptMenuItemRectAt(1, out var miReplay);
            PptBarPointerDown((miReplay.MinX + miReplay.MaxX) * 0.5f, (miReplay.MinY + miReplay.MaxY) * 0.5f);
            Step();
            Check("点「回放本页墨迹」：起回放、菜单收起",
                  Replay.Active && !PptMenuOpen, $"回放={Replay.Active}，菜单={PptMenuOpen}");
            Replay.Stop("自检收尾");
            Step();
            Check("（收尾）回放已停", !Replay.Active, $"回放={Replay.Active}");

            // 菜单再开一次，给 ② 用
            PptBarPointerDown(menuX, midY);
            Check("（准备）菜单重新打开", PptMenuOpen, $"菜单={PptMenuOpen}");

            // ② 菜单开着时**点 ☰ = 收起**（同一颗键开、同一颗键收，不能鬼打墙）
            PptBarPointerDown(menuX, midY);
            Check("菜单开着再点 ☰：收起（不鬼打墙）", !PptMenuOpen, $"菜单={PptMenuOpen}");

            // ---- 穿透开着时，条仍然归我们 ----
            // 用户 2026-09-27 问的"穿透模式下 PPT 翻页起不起作用"，两层都要验：
            //   · 引擎的分派：`PptBarPointerDown` 排在 `if (PassThrough) return;` **之前**，
            //     所以点 ▶ 照样翻页、这一下不会被让给下层；
            //   · 系统的命中测试：穿透用的是 **WS_EX_TRANSPARENT**，它让系统**跳过命中测试**
            //     ——覆盖层那条 WM_NCHITTEST 豁免根本执行不到（这就是用户实测"不管用"的原因）。
            //     修法是照面板那套**再开一块接输入小窗**，下面几条量它的矩形。
            bar = PptBarRect();
            var rxCell = PptBar.MergedArrowCell(bar, prev: false, DpiScale, PptBarVertical);
            float rx = (rxCell.MinX + rxCell.MaxX) * 0.5f;
            float ry = (bar.MinY + bar.MaxY) * 0.5f;

            // 2026-12-13：**PPT 穿透保留墨迹**（桌面/白板仍全让开）。
            // 写一条洋红探针：穿透前后都必须在屏幕上（其它 UI 不会用这个颜色）。
            var passInk = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                Color = new Color4(1f, 0f, 1f, 1f), Width = 12f * DpiScale,
            };
            passInk.AddPoint(700f, 700f, 1f, 0);
            passInk.AddPoint(860f, 760f, 1f, 8);
            Doc.AddStroke(passInk);
            SettleFrames(200);
            int PassInkPixels() => ScreenProbe.CountMagenta(
                (int)_virtualX, (int)_virtualY, (int)_virtualW, (int)_virtualH);
            int passInkBefore = PassInkPixels();

            SetPassThroughFromUi(true);
            SettleFrames(250);
            int passInkAfter = PassInkPixels();
            Check("PPT 穿透：墨迹仍然显示（只把鼠标还给 PPT）",
                  passInkBefore > 50 && passInkAfter >= (int)(passInkBefore * 0.85f),
                  $"穿透前 {passInkBefore} → 穿透中 {passInkAfter} 像素");
            Check("穿透开着：条那一块仍算「我们的地盘」（NCHITTEST 不会让出去）",
                  PptBarContains(rx, ry), $"条内点 ({rx:F0},{ry:F0})");
            int nx = fake.NextCalls;
            bool ateP = PptBarPointerDown(rx, ry);
            Step();
            Check("穿透开着：点 ▶ 照样翻页、这一下没被让给下层",
                  ateP && fake.NextCalls == nx + 1, $"吃掉={ateP}，NextCalls={fake.NextCalls}");

            // ---- 回归（2026-12-28）：接输入小窗 WM_LBUTTONDOWN 兜底（首触降级成左键） ----
            // ① 近期有 WM_POINTERDOWN → 去重不重复翻页；② 超过 150ms 无指针消息 → 单次直翻。
            {
                PptInputWindowRect(out var pwin);
                IntPtr pth = PptInputWindowHandleForTest;
                int pcx = (int)MathF.Round(rx - MathF.Floor(pwin.MinX));
                int pcy = (int)MathF.Round(ry - MathF.Floor(pwin.MinY));
                IntPtr plp = new((long)(uint)(ushort)pcx | ((long)(uint)(ushort)pcy << 16));
                MarkPptPointerDownForTest();
                int nextBeforeDedupe = fake.NextCalls;
                Native.SendMessage(pth, (uint)Native.WM_LBUTTONDOWN, new IntPtr(1), plp);
                Step();
                bool deduped = fake.NextCalls == nextBeforeDedupe;
                SettleFrames(180);                             // 让 150ms 去重窗口过去
                Native.SendMessage(pth, (uint)Native.WM_LBUTTONDOWN, new IntPtr(1), plp);
                Step();
                bool singleFlip = fake.NextCalls == nextBeforeDedupe + 1 && PptCapturingForTest;
                Native.SendMessage(pth, (uint)Native.WM_LBUTTONUP, IntPtr.Zero, plp);
                bool released = !PptCapturingForTest;
                Check("接输入小窗 WM_LBUTTONDOWN 兜底：近期指针按下防双翻、否则单次直翻",
                      pth != IntPtr.Zero && deduped && singleFlip && released,
                      $"句柄={pth != IntPtr.Zero} 去重={deduped} 直翻={singleFlip} 捕获放开={released} "
                      + $"NextCalls={nextBeforeDedupe}→{fake.NextCalls}");
            }

            // **接输入小窗**（穿透下条能点的真正原因）：
            //   ① 只覆盖"条 ∪ 菜单 ∪ 页号面板"，一像素都不多（多出来的地方会挡住下层程序）；
            //   ② 关掉穿透 / 退出放映**必须收掉**（留着就成了屏幕上一块看不见的挡板）。
            Check("穿透 + 放映：条的接输入小窗已经铺上", PptInputWindowShown, $"铺上={PptInputWindowShown}");
            {
                PptInputWindowRect(out var win);
                Check("接输入小窗就贴在条上（不越界、也不是整屏）",
                      Math.Abs(win.MinX - bar.MinX) < 1.5f && Math.Abs(win.MinY - bar.MinY) < 1.5f
                      && Math.Abs(win.MaxX - bar.MaxX) < 1.5f && Math.Abs(win.MaxY - bar.MaxY) < 1.5f,
                      $"窗 ({win.MinX:F0},{win.MinY:F0})-({win.MaxX:F0},{win.MaxY:F0})，"
                      + $"条 ({bar.MinX:F0},{bar.MinY:F0})-({bar.MaxX:F0},{bar.MaxY:F0})");

                // 打开页号面板：窗要**变高**把面板也罩住（不然面板看得见、点不动）。
                // 2026-11-15：点页码 = 直接开面板。
                var pcNow = PptBar.MergedPageCell(bar, DpiScale, PptBarVertical);
                float pcx = (pcNow.MinX + pcNow.MaxX) * 0.5f;
                PptBarPointerDown(pcx, (bar.MinY + bar.MaxY) * 0.5f);
                PptBarPointerUp(pcx, (bar.MinY + bar.MaxY) * 0.5f);
                Check("（准备）页号面板已打开", PptPagePanelOpen, $"面板={PptPagePanelOpen}");
                Step();
                PptPanelRect(out var panelNow);
                PptInputWindowRect(out var win2);
                Check("面板开着时：小窗跟着长高（面板那几格也点得中）",
                      win2.MinY <= panelNow.MinY + 1.5f && win2.MaxY >= bar.MaxY - 1.5f,
                      $"窗顶 {win2.MinY:F0} ≤ 面板顶 {panelNow.MinY:F0}，窗底 {win2.MaxY:F0} ≥ 条底 {bar.MaxY:F0}");
                PptBarPointerDown(_virtualX + 6f, _virtualY + 6f);   // 点别处：收面板（真实路径）
                Step();
            }
            SetPassThroughFromUi(false);
            Step();
            Check("关掉穿透：接输入小窗立刻收掉（不留看不见的挡板）",
                  !PptInputWindowShown, $"铺上={PptInputWindowShown}");

            // ---- 回归（2026-12-28）：主覆盖层 WM_LBUTTONDOWN 兜底（非穿透 + 条可见）----
            {
                IntPtr mainWnd = _windows[0].Hwnd;
                var pt = new Native.POINT { X = (int)MathF.Round(rx), Y = (int)MathF.Round(ry) };
                Native.ScreenToClient(mainWnd, ref pt);
                IntPtr mlp = new((long)(uint)(ushort)pt.X | ((long)(uint)(ushort)pt.Y << 16));
                MarkOverlayPointerDownForTest();
                int nextBeforeDedupe = fake.NextCalls;
                Native.SendMessage(mainWnd, (uint)Native.WM_LBUTTONDOWN, new IntPtr(1), mlp);
                Step();
                bool deduped = fake.NextCalls == nextBeforeDedupe;
                SettleFrames(180);
                Native.SendMessage(mainWnd, (uint)Native.WM_LBUTTONDOWN, new IntPtr(1), mlp);
                Step();
                bool singleFlip = fake.NextCalls == nextBeforeDedupe + 1;
                Check("主覆盖层 WM_LBUTTONDOWN 兜底：近期指针按下防双翻、否则单次直翻",
                      !PassThrough && PageBarVisible && deduped && singleFlip,
                      $"非穿透={!PassThrough} 条可见={PageBarVisible} 去重={deduped} 直翻={singleFlip} "
                      + $"NextCalls={nextBeforeDedupe}→{fake.NextCalls}");
            }

            Doc.RemoveStroke(passInk);
            SettleFrames(120);

            // 穿透那两条点了一下 ▶（顺手把开着的菜单收起了），这里重新开起来给 ③④ 用
            {
                var b3 = PptBarRect();
                var mc3 = PptBar.MergedMenuCell(b3, DpiScale, BarHasZoom, PptBarVertical);
                PptBarPointerDown((mc3.MinX + mc3.MaxX) * 0.5f, (b3.MinY + b3.MaxY) * 0.5f);
            }
            Check("（准备）菜单已打开", PptMenuOpen, $"菜单={PptMenuOpen}");

            // ③ 「自动保存墨迹」（开关，索引 0）：点一下翻状态、**菜单留着**（要让老师看见"开 → 关"）
            bool saveBefore = NotesAutoSaveOn;
            PptMenuItemRectAt(0, out var mi0);
            PptBarPointerDown((mi0.MinX + mi0.MaxX) * 0.5f, (mi0.MinY + mi0.MaxY) * 0.5f);
            Check("点「自动保存墨迹」：状态翻过来、菜单留着",
                  NotesAutoSaveOn == !saveBefore && PptMenuOpen,
                  $"{saveBefore} → {NotesAutoSaveOn}，菜单={PptMenuOpen}");
            Check("关掉后偏好里记的是 \"0\"（默认开 → 只记差异）",
                  NotesAutoSaveOn || GetUiPref("pptAutoSave") == "0",
                  $"pptAutoSave={GetUiPref("pptAutoSave") ?? "(空 = 开)"}");

            // ④ 「清除全部墨迹」（索引 5，两段确认）：**第一下不执行**
            int diskBefore = PptStore.ListPageKeys(fake.Key).Count;
            PptMenuItemRectAt(5, out var mi1);
            PptBarPointerDown((mi1.MinX + mi1.MaxX) * 0.5f, (mi1.MinY + mi1.MaxY) * 0.5f);
            Check("点「清除全部墨迹」第一下：进入等确认、文字变「再点确认」、**还没清**",
                  PptClearConfirm && PptMenuOpen && PptMenuItemText(5) == "再点确认"
                  && PptStore.ListPageKeys(fake.Key).Count == diskBefore,
                  $"等确认={PptClearConfirm}，文字={PptMenuItemText(5)}，盘上还是 {diskBefore} 页");

            // 把自动保存打开，好验证"清空是连盘一起清的"（关着的话盘上本来就该原样）
            PptMenuItemRectAt(0, out var mi0b);
            PptBarPointerDown((mi0b.MinX + mi0b.MaxX) * 0.5f, (mi0b.MinY + mi0b.MaxY) * 0.5f);

            // 第二下：真清
            PptMenuItemRectAt(5, out var mi1b);
            PptBarPointerDown((mi1b.MinX + mi1b.MaxX) * 0.5f, (mi1b.MinY + mi1b.MaxY) * 0.5f);
            Step();
            Check("点第二下：清空执行、菜单收起、等确认状态放掉",
                  !PptClearConfirm && !PptMenuOpen, $"等确认={PptClearConfirm}，菜单={PptMenuOpen}");
            Check("清空后：**盘上这份 PPT 的批注文件真没了**（显式删盘，不靠写空内容）",
                  PptStore.ListPageKeys(fake.Key).Count == 0,
                  $"清空前 {diskBefore} 页 → 现在 {PptStore.ListPageKeys(fake.Key).Count} 页");
            Check("清空后：内存里也是空的", Doc.Strokes.Count == 0, $"{Doc.Strokes.Count} 条");

            // ⑤ 清空完再进一次放映：**不能复活**（这是"清空到底有没有用"的唯一判据）
            fake.Showing = false; Step();
            fake.Showing = true; fake.Slide = 1; fake.SlideId = 256; Step();
            Check("清空后再进放映：**不复活**", Doc.Strokes.Count == 0, $"{Doc.Strokes.Count} 条");

            // ⑥ 引导：**每次进放映都提示一遍**（用户 2026-09-27 定；2026-11-15 文案改成
            //    "点页码跳页，点 ☰ 开菜单"）。强断言：先把"已经提示过"这个偏好**写死**
            //    （老逻辑下它就不会再出现了），再进放映——引导**照样出现**。
            SetUiPref("pptHint", "1");
            fake.Showing = false; Step();
            fake.Showing = true; Step();
            Check("进放映：冒出一行引导（告诉老师页码跳页、☰ 开菜单）", PptHintVisible, $"提示={PptHintVisible}");
            SettleFrames(1700);            // 1.5 秒后应该自己消失（不挡讲课）
            Check("1.5 秒后引导自己消失", !PptHintVisible, $"提示={PptHintVisible}");
            fake.Showing = false; Step();
            fake.Showing = true; Step();
            Check("第二次进放映：**照样提示**（不是只提示一次）", PptHintVisible, $"提示={PptHintVisible}");
            PptHintSuppressForTest();      // 压下去，别挡着后面⑦的菜单

            // ⑦ 「结束放映」（最后一项，它会把放映退掉，所以排在最后）
            bar = PptBarRect();
            menuCell = PptBar.MergedMenuCell(bar, DpiScale, BarHasZoom, PptBarVertical);
            menuX = (menuCell.MinX + menuCell.MaxX) * 0.5f;
            PptBarPointerDown(menuX, (bar.MinY + bar.MaxY) * 0.5f);

            // ⑦.0 清空之后没有墨迹：「回放本页墨迹」（索引 1）**置灰**（右侧 0 笔），点了不动
            Check("（准备）清空后无墨迹：回放项置灰、右侧 0 笔",
                  !PptMenuItemEnabled(1) && PptMenuItemStatus(1) == "0 笔",
                  $"enabled={PptMenuItemEnabled(1)}，状态={PptMenuItemStatus(1)}");
            PptMenuItemRectAt(1, out var miReplay0);
            PptBarPointerDown((miReplay0.MinX + miReplay0.MaxX) * 0.5f, (miReplay0.MinY + miReplay0.MaxY) * 0.5f);
            Check("清空后点置灰的回放项：菜单留着、没有起回放",
                  PptMenuOpen && !Replay.Active, $"菜单={PptMenuOpen}，回放={Replay.Active}");

            int exitBefore = fake.ExitCalls;
            PptMenuItemRectAt(6, out var mi2);            // 结束放映（索引 6）
            PptBarPointerDown((mi2.MinX + mi2.MaxX) * 0.5f, (mi2.MinY + mi2.MaxY) * 0.5f);
            Step();
            Check("点「结束放映」：命令给 PPT、菜单收起",
                  fake.ExitCalls == exitBefore + 1 && !PptMenuOpen,
                  $"ExitCalls={fake.ExitCalls}，菜单={PptMenuOpen}");
            Check("退出放映后：条不再命中（它是放映时才有的）",
                  !PptMode && !PptBarContains(bar.MinX + 10f, bar.MinY + 10f),
                  $"PptMode={PptMode}");
            // 2026-11-23：**不在白板**退出放映 = 回桌面，鼠标要还给下层（不留透明挡板）。
            Check("退出放映（不在白板）：自动回到鼠标穿透", PassThrough, $"穿透={PassThrough}");
            SetPassThroughFromUi(false);
            Step();
        }

        // ---- ⑦.1 主条外面的「结束放映」独立尾按钮（2026-12-13）----
        //   它不进主条 CellOrder / 钉住 / 密度：放映时在主条右侧多一颗独立圆角按钮，
        //   点它和翻页条菜单里的「结束放映」同一条命令。
        {
            fake.Connected = true; fake.Showing = true; fake.Slide = 1; fake.SlideId = 256;
            Step();
            SettleFrames(250);
            var uiTail = CurrentUi as InkUi.FullUi;
            var tail = uiTail?.TailRectForTest ?? default;
            // 参照物是**主工具条**：尾按钮就挂在它右侧、和它同一行，两者都是界面逻辑坐标。
            // 以前拿 PptBarRect()（左下角翻页条，物理坐标）当「条右」比——11.0.0 起主条
            // 贴底留 10、翻页条留 16，100% 缩放下底边差 6px，这条恒红（原始 11.0.2 同环境
            // 对照同样失败）；缩放 ≠100% 时两边单位又对不上。
            var barNow = UiBarBoundsNow();
            Check("放映中：主条外面有独立「结束放映」尾按钮",
                  uiTail?.TailShownForTest == true && !tail.IsEmpty && !barNow.IsEmpty
                  && tail.MinX >= barNow.MaxX
                  && tail.MinY >= barNow.MinY - 1f && tail.MaxY <= barNow.MaxY + 1f,
                  $"显示={uiTail?.TailShownForTest} 尾按钮={(tail.IsEmpty ? "空" : $"{tail.MinX:F0}..{tail.MaxX:F0} × {tail.MinY:F0}..{tail.MaxY:F0}")} 主条={barNow.MaxX:F0} 右 / {barNow.MinY:F0}..{barNow.MaxY:F0}");

            if (uiTail != null && !tail.IsEmpty)
            {
                int exitTail = fake.ExitCalls;
                float tx = (tail.MinX + tail.MaxX) * 0.5f;
                float ty = (tail.MinY + tail.MaxY) * 0.5f;
                uiTail.PointerDown(new UiPointerEvent(tx, ty, 0.5f, false, false, false, 77));
                uiTail.PointerUp(new UiPointerEvent(tx, ty, 0.5f, false, false, false, 77));
                Step();
                Check("点尾按钮：结束放映（和菜单同一条命令）",
                      fake.ExitCalls == exitTail + 1 && !PptMode,
                      $"ExitCalls={fake.ExitCalls}，放映={PptMode}");
                SetPassThroughFromUi(false);
                Step();
            }
        }

        // ---- 兜底：读不到 SlideID 时用负页码当键（参考 Ultra 的 GetStrokeCacheKey）----
        fake.Connected = true; fake.Showing = true; fake.Slide = 2; fake.SlideId = 0;
        Step();
        Check("读不到 SlideID：用负页码兜底当页键", Doc.PageKey == -2, $"页键 {Doc.PageKey}");
        fake.Showing = false; fake.SlideId = 0;
        Step();

        // ---- 白板独立纸 × PPT：背景翻页 / 结束放映都不打断白板 ----
        {
            fake.Connected = true; fake.Showing = true; fake.Slide = 1; fake.SlideId = 256;
            Step();
            SetBoardFromUi(true);
            SettleFrames(150);
            Check("白板盖 PPT：进入白板槽、页码条改白板",
                  BoardOn && Doc.PageKey == InkDocument.BoardPageKey
                  && PptMenuItemText(0) == "白板背景…"
                  && PptMenuItemText(1) == "播放本屏墨迹"
                  && PptMenuItemText(2) == "清空白板全部墨迹"
                  && PptMenuItemText(3) == "历史板书"
                  && PptMenuItemText(4) == "退出白板",
                  $"板开={BoardOn} slot={Doc.PageKey} 菜单={PptMenuItemText(1)} / {PptMenuItemText(2)} / {PptMenuItemText(3)}");

            // 白板开着时 ↑↓ 仍然是滚白板，绝不翻 PPT（2026-11-23 的方向键改动不能带偏它）。
            {
                Doc.Selected.Clear();
                int prevB = fake.PrevCalls, nextB = fake.NextCalls;
                float camB = ViewOffsetY;
                RunActionForTest(KeyAction.NudgeDown);
                SettleFrames(80);
                Check("白板 + 放映：↓ 滚白板、不翻 PPT",
                      fake.NextCalls == nextB && fake.PrevCalls == prevB
                      && Doc.PageKey == InkDocument.BoardPageKey
                      && ViewOffsetY < camB - 0.5f,
                      $"Next/Prev={fake.NextCalls}/{fake.PrevCalls}，相机 {camB:F0}→{ViewOffsetY:F0}");
                RunActionForTest(KeyAction.NudgeUp);
                SettleFrames(80);
                Check("白板 + 放映：↑ 滚回白板、也不翻 PPT",
                      fake.NextCalls == nextB && fake.PrevCalls == prevB
                      && MathF.Abs(ViewOffsetY - camB) < 1f,
                      $"Next/Prev={fake.NextCalls}/{fake.PrevCalls}，相机 {ViewOffsetY:F0}");
            }

            var boardMark = new Stroke { Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                                         Color = new Color4(0f, 0f, 0f, 1f), Width = 8f };
            boardMark.AddPoint(_virtualX + 160f, _virtualY + 160f, 1f, 0);
            boardMark.AddPoint(_virtualX + 260f, _virtualY + 220f, 1f, 0);
            Doc.AddStroke(boardMark);
            SettleFrames(120);
            Check("白板槽有墨，PPT 页仍不在当前槽", Doc.Strokes.Count == 1 && Doc.PageKey == InkDocument.BoardPageKey,
                  $"{Doc.Strokes.Count} 笔 / slot={Doc.PageKey}");

            // 清空白板必须优先走 BoardOn：从白板页码条菜单点两项确认，
            // 不能清到 PPT 当前页，也不能关掉白板。
            {
                var bbar = PptBarRect();
                var bmenu = PptBar.MergedMenuCell(bbar, DpiScale, BarHasZoom, PptBarVertical);
                float bmx = (bmenu.MinX + bmenu.MaxX) * 0.5f;
                float bmy = (bbar.MinY + bbar.MaxY) * 0.5f;
                PptBarPointerDown(bmx, bmy);
                Check("白板页码条：点 ☰ 开白板菜单", PptMenuOpen, $"菜单={PptMenuOpen}");
                PptMenuItemRectAt(2, out var miClearBoard);
                PptBarPointerDown((miClearBoard.MinX + miClearBoard.MaxX) * 0.5f,
                                  (miClearBoard.MinY + miClearBoard.MaxY) * 0.5f);
                Check("白板清空第一下：等确认、还没清",
                      PptClearConfirm && PptMenuItemText(2) == "再点确认"
                      && Doc.Strokes.Count == 1,
                      $"等确认={PptClearConfirm} 文字={PptMenuItemText(2)} 笔={Doc.Strokes.Count}");
                PptBarPointerDown((miClearBoard.MinX + miClearBoard.MaxX) * 0.5f,
                                  (miClearBoard.MinY + miClearBoard.MaxY) * 0.5f);
                SettleFrames(150);
                Check("白板清空第二下：只清白板、PPT 保持、回第 1 屏",
                      BoardOn && PptMode && Doc.PageKey == InkDocument.BoardPageKey
                      && Doc.Strokes.Count == 0 && !PptMenuOpen
                      && Math.Abs(ViewOffsetY) < 1f,
                      $"板开={BoardOn} PPT={PptMode} slot={Doc.PageKey} 笔={Doc.Strokes.Count} cam={ViewOffsetY:F0}");
            }

            // 白板背景二级浮层：菜单第一项打开，6 色 + 4 档底纹（空白/横线/网格/点阵）。
            {
                OpenPptMenuForTest(boardBg: true);
                Check("白板菜单：5 项，第一项「白板背景…」",
                      PptMenuItemCount == 5 && PptMenuItemText(0) == "白板背景…",
                      $"项数={PptMenuItemCount} 首项={PptMenuItemText(0)}");

                PptBoardBgRect(out var bg);
                bool inside = true;
                for (int i = 0; i < InkPalette.BoardPresets.Length; i++)
                {
                    PptBoardBgColorRectAt(i, out var c);
                    inside &= c.MinX >= bg.MinX - 0.5f && c.MaxX <= bg.MaxX + 0.5f
                           && c.MinY >= bg.MinY - 0.5f && c.MaxY <= bg.MaxY + 0.5f;
                }
                for (int i = 0; i < 4; i++)
                {
                    PptBoardBgPatternRectAt(i, out var p);
                    inside &= p.MinX >= bg.MinX - 0.5f && p.MaxX <= bg.MaxX + 0.5f
                           && p.MinY >= bg.MinY - 0.5f && p.MaxY <= bg.MaxY + 0.5f;
                }
                for (int i = 0; i < 5; i++)
                {
                    PptBoardBgOpacityRectAt(i, out var o);
                    PptBoardBgSpacingRectAt(i, out var s);
                    inside &= o.MinX >= bg.MinX - 0.5f && o.MaxX <= bg.MaxX + 0.5f
                           && o.MinY >= bg.MinY - 0.5f && o.MaxY <= bg.MaxY + 0.5f
                           && s.MinX >= bg.MinX - 0.5f && s.MaxX <= bg.MaxX + 0.5f
                           && s.MinY >= bg.MinY - 0.5f && s.MaxY <= bg.MaxY + 0.5f;
                }
                Check("白板背景浮层：6 色 3×2 + 4 档底纹 + 5 不透明度 + 5 间距都在框内", inside,
                      $"浮层 {bg.MaxX - bg.MinX:F0}×{bg.MaxY - bg.MinY:F0}，"
                      + $"板色={InkPalette.BoardPresets.Length}");

                PptBoardBgColorRectAt(4, out var deepBlue);
                PptBarPointerDown((deepBlue.MinX + deepBlue.MaxX) * 0.5f,
                                  (deepBlue.MinY + deepBlue.MaxY) * 0.5f);
                var wantBlue = InkPalette.BoardPresets[4].Color;
                Check("点第 5 个板色：板色跟着变",
                      MathF.Abs(BoardColor.R - wantBlue.R) < 0.02f
                      && MathF.Abs(BoardColor.G - wantBlue.G) < 0.02f
                      && MathF.Abs(BoardColor.B - wantBlue.B) < 0.02f,
                      $"板色 = {BoardColor}");

                PptBoardBgPatternRectAt(1, out var lines);
                PptBarPointerDown((lines.MinX + lines.MaxX) * 0.5f,
                                  (lines.MinY + lines.MaxY) * 0.5f);
                Check("点「横线」：底纹 = 2（横线）", BoardPattern == 2,
                      $"底纹 = {BoardPattern}");

                PptBoardBgPatternRectAt(3, out var dots);
                PptBarPointerDown((dots.MinX + dots.MaxX) * 0.5f,
                                  (dots.MinY + dots.MaxY) * 0.5f);
                Check("点「点阵」：底纹 = 3（点阵）", BoardPattern == 3,
                      $"底纹 = {BoardPattern}");

                // 还原并收菜单，别把后面的白板用例带偏。
                SetBoardColorFromUi(InkPalette.BoardPresets[0].Color);
                SetBoardPatternFromUi(0, BoardPatternStepLogical);
                var bm0 = PptBar.MergedMenuCell(PptBarRect(), DpiScale, BarHasZoom, PptBarVertical);
                PptBarPointerDown((bm0.MinX + bm0.MaxX) * 0.5f,
                                  (bm0.MinY + bm0.MaxY) * 0.5f);
                SettleFrames(120);
            }

            // 给后面的“白板保持”用例补一笔
            boardMark = new Stroke { Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                                     Color = new Color4(0f, 0f, 0f, 1f), Width = 8f };
            boardMark.AddPoint(_virtualX + 160f, _virtualY + 160f, 1f, 0);
            boardMark.AddPoint(_virtualX + 260f, _virtualY + 220f, 1f, 0);
            Doc.AddStroke(boardMark);
            SettleFrames(120);

            // PPT 遥控器翻页：只更新背景和返回目标，不能把白板关掉或切走。
            fake.Slide = 2; fake.SlideId = 257;
            Step();
            Check("PPT 背景翻页：白板保持、笔迹不动、返回目标更新",
                  BoardOn && Doc.PageKey == InkDocument.BoardPageKey
                  && PptSlide == 2 && Doc.Strokes.Count == 1,
                  $"板开={BoardOn} slot={Doc.PageKey} PPT={PptSlide} 笔={Doc.Strokes.Count}");

            SetBoardFromUi(false);
            SettleFrames(120);
            Check("关白板：回到当前 PPT 第 2 页，不是开板时的第 1 页",
                  !BoardOn && Doc.PageKey == 257,
                  $"板开={BoardOn} slot={Doc.PageKey}");

            // 再开板，然后 PPT 结束：白板仍然留着；关板才回桌面。
            SetBoardFromUi(true);
            SettleFrames(120);
            fake.Showing = false;
            Step();
            SettleFrames(120);
            Check("PPT 结束放映：白板不自动退出",
                  BoardOn && !PptMode && Doc.PageKey == InkDocument.BoardPageKey,
                  $"板开={BoardOn} PPT={PptMode} slot={Doc.PageKey}");
            // 2026-11-23：白板开着时**不**进穿透（留白板 = 老师要继续在板上写）。
            Check("PPT 结束放映（在白板）：不进穿透", !PassThrough, $"穿透={PassThrough} 板开={BoardOn}");
            // 从白板页码条菜单的「退出白板」退出：只关白板，不关 PPT / 软件。
            var endBar = PptBarRect();
            var endMenu = PptBar.MergedMenuCell(endBar, DpiScale, BarHasZoom, PptBarVertical);
            float endX = (endMenu.MinX + endMenu.MaxX) * 0.5f;
            float endY = (endBar.MinY + endBar.MaxY) * 0.5f;
            PptBarPointerDown(endX, endY);
            Check("PPT 结束后白板页码条还能开菜单", PptMenuOpen, $"菜单={PptMenuOpen}");
            PptMenuItemRectAt(4, out var miExitBoard);
            PptBarPointerDown((miExitBoard.MinX + miExitBoard.MaxX) * 0.5f,
                              (miExitBoard.MinY + miExitBoard.MaxY) * 0.5f);
            SettleFrames(120);
            Check("点「退出白板」：只关白板，回桌面，不关软件/PPT",
                  !BoardOn && Doc.PageKey == 0 && !PptMode,
                  $"板开={BoardOn} PPT={PptMode} slot={Doc.PageKey}");
        }

        // ---- ⑩ 左右边缘翻页条（做法 1：九宫格严格所见即所得；仅左右对称档保留对侧精简条）----
        //
        // 2026-12-16 起出厂默认开（无 key=开，关写 "0"）；但「所见即所得」：只有 Symmetric 档
        // 主栏在左/右一侧时才在对侧出现单侧精简条，其余 8 档一律不凭空多出旧左右边缘条。
        {
            var keepPos = PageBarPosition;

            // 回到桌面，先确认"默认开但不在桌面出现"（只在 PPT 放映 / 白板出现）。
            SetPassThroughFromUi(false);
            SettleFrames(80);
            Check("边缘翻页条：出厂默认开（桌面不显示）",
                  PageEdgeOn && GetUiPref("pageEdge") == null && !PageEdgeVisible,
                  $"开关={PageEdgeOn} key={GetUiPref("pageEdge") ?? "空"} 可见={PageEdgeVisible}");

            // 模拟旧配置曾显式开过 pageEdge（EnabledExplicit=true）：非对称档仍不得凭空出现。
            PageEdgeOn = false;
            PageEdgeOn = true;

            // ① 非对称 8 档（抽 BottomLeft / BottomCorners 两档）：PPT 放映 + 白板都不出现侧边条。
            foreach (var pos in new[] { PageZoomBarPosition.BottomLeft, PageZoomBarPosition.BottomCorners })
            {
                PageBarPosition = pos;
                fake.Showing = true; fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
                Step();
                SettleFrames(80);
                Check($"边缘翻页条：{pos} 档 PPT 放映不凭空出现侧边条",
                      PptMode && PageEdgeOn && !PageEdgeVisible,
                      $"开关={PageEdgeOn} 放映={PptMode} 可见={PageEdgeVisible}");
                SetBoardFromUi(true);
                SettleFrames(120);
                Check($"边缘翻页条：{pos} 档白板不凭空出现侧边条",
                      BoardOn && !PageEdgeVisible,
                      $"板开={BoardOn} 可见={PageEdgeVisible}");
                SetBoardFromUi(false);
                SettleFrames(80);
            }

            // ② 仅「左右对称」档：完整条在一侧、单侧精简边缘条在另一侧（只激活对侧一侧）。
            PageBarPosition = PageZoomBarPosition.Symmetric;
            fake.Showing = true; fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
            Step();
            SettleFrames(100);
            bool symVisible = PageEdgeVisible;
            Check("边缘翻页条：左右对称档 PPT 放映时出现（对侧精简条）",
                  symVisible, $"可见={symVisible} mask={_pageEdge.ActiveSideMask}");
            bool activeLeft = _pageEdge.ActiveSideMask == 1;
            int activeSide = activeLeft ? 0 : 1;
            int inactiveSide = 1 - activeSide;
            string activeTag = activeLeft ? "左" : "右";

            // 几何：只在对侧一组、垂直居中、贴屏幕边缘；另一侧为空。
            var scrEdge = new RectF { MinX = _virtualX, MinY = _virtualY,
                                      MaxX = _virtualX + _virtualW, MaxY = _virtualY + _virtualH };
            var gA = PageEdgeGroupRect(left: activeLeft);
            var gOff = PageEdgeGroupRect(left: !activeLeft);
            float wantMargin = PageEdge.EdgeMargin * UiUnit;
            float wantH = PageEdge.GroupH * UiUnit;
            float edgeErr = activeLeft
                ? MathF.Abs(gA.MinX - (scrEdge.MinX + wantMargin))
                : MathF.Abs(gA.MaxX - (scrEdge.MaxX - wantMargin));
            Check("边缘翻页条：对称档只激活对侧一组、贴边垂直居中",
                  edgeErr < 1.5f
                  && MathF.Abs((gA.MinY + gA.MaxY) * 0.5f - (scrEdge.MinY + scrEdge.MaxY) * 0.5f) < 2f
                  && MathF.Abs((gA.MaxY - gA.MinY) - wantH) < 1.5f
                  && gOff.IsEmpty,
                  $"{activeTag}侧 x{(activeLeft ? gA.MinX : gA.MaxX):F0} 高 {gA.MaxY - gA.MinY:F0}（应 {wantH:F0}）"
                  + $" 另一侧空={gOff.IsEmpty}");

            // ---- P3.4c Profile 锚点 opt-in（pageEdge）：对侧贴边 + 纵向锚点；清空恢复旧几何 ----
            {
                float u = UiUnit;
                ApplyBarLayoutFromUi(new UiBarLayoutProfile
                {
                    PageEdge = new UiBarSurfaceLayout
                    {
                        Anchor = UiBarAnchor.BottomLeft, OffsetX = 60f, OffsetY = 20f,
                        Items = UiBarItem.EdgeCore,
                    },
                });
                var pa = PageEdgeGroupRect(left: activeLeft);
                float wantX = activeLeft
                    ? scrEdge.MinX + 60f * u
                    : scrEdge.MaxX - 60f * u - PageEdge.Cell * u;
                float wantY = scrEdge.MaxY - 20f * u - PageEdge.GroupH * u;
                var pc = PageEdgeCellRect(left: activeLeft, index: 0);
                Check("边缘翻页条 Profile 锚点：对侧贴边(60,20)、命中/悬停几何同源",
                      MathF.Abs(pa.MinX - wantX) < 1f
                      && MathF.Abs(pa.MinY - wantY) < 1f
                      && PageEdgeContains((pc.MinX + pc.MaxX) * 0.5f, (pc.MinY + pc.MaxY) * 0.5f),
                      $"{activeTag} x{pa.MinX:F1} y{pa.MinY:F1}（期望 {wantX:F1}/{wantY:F1}）");
                ApplyBarLayoutFromUi(new UiBarLayoutProfile());
                var ba = PageEdgeGroupRect(left: activeLeft);
                Check("清空 Profile 契约：边缘翻页条恢复旧居中贴边几何",
                      MathF.Abs(ba.MinX - gA.MinX) < 1f && MathF.Abs(ba.MinY - gA.MinY) < 1f,
                      $"({ba.MinX:F1},{ba.MinY:F1}) vs 旧 ({gA.MinX:F1},{gA.MinY:F1})");
            }

            // 按下 = 翻页：第 1 页点上格置灰禁用（吞点击且不发 Prev）；点下格翻到第 2 页后再点上格 = 上一页；中格（页码）不翻页。
            int nc0 = fake.NextCalls, pc0 = fake.PrevCalls;
            var upCell = PageEdgeCellRect(left: activeLeft, index: 0);
            var downCell = PageEdgeCellRect(left: activeLeft, index: 2);
            var pageCell = PageEdgeCellRect(left: activeLeft, index: 1);
            bool ateUp1 = PageEdgePress((upCell.MinX + upCell.MaxX) * 0.5f,
                                        (upCell.MinY + upCell.MaxY) * 0.5f);
            Check("边缘翻页条：第 1 页点上格置灰禁用（不发 Prev）", ateUp1 && fake.PrevCalls == pc0,
                  $"吃掉={ateUp1} PrevCalls={fake.PrevCalls}（应 {pc0}）");
            _pageEdge.Release();
            bool ateDown = PageEdgePress((downCell.MinX + downCell.MaxX) * 0.5f,
                                         (downCell.MinY + downCell.MaxY) * 0.5f);
            Check("边缘翻页条：点下格 = 下一页", ateDown && fake.NextCalls == nc0 + 1,
                  $"吃掉={ateDown} NextCalls={fake.NextCalls}（应 {nc0 + 1}）");
            _pageEdge.Release();
            Step();
            bool ateUp2 = PageEdgePress((upCell.MinX + upCell.MaxX) * 0.5f,
                                        (upCell.MinY + upCell.MaxY) * 0.5f);
            Check("边缘翻页条：第 2 页点上格 = 上一页", ateUp2 && fake.PrevCalls == pc0 + 1,
                  $"吃掉={ateUp2} PrevCalls={fake.PrevCalls}（应 {pc0 + 1}）");
            _pageEdge.Release();
            Step();
            int nc1 = fake.NextCalls, pc1 = fake.PrevCalls;
            bool atePage = PageEdgePress((pageCell.MinX + pageCell.MaxX) * 0.5f,
                                         (pageCell.MinY + pageCell.MaxY) * 0.5f);
            Check("边缘翻页条：中格（页码）只吃掉、不翻页",
                  atePage && fake.NextCalls == nc1 && fake.PrevCalls == pc1,
                  $"吃掉={atePage} Next/Prev={fake.NextCalls}/{fake.PrevCalls}");
            _pageEdge.Release();

            // 屏幕中部（正中）**不是它**：那是画布，点下去得照常画。
            Check("边缘翻页条：屏幕中部不是它（不误吃一笔）",
                  !PageEdgeContains((scrEdge.MinX + scrEdge.MaxX) * 0.5f,
                                    (scrEdge.MinY + scrEdge.MaxY) * 0.5f),
                  "");

            // ⚠ **只激活对侧一块、不合成横条**：脏区 / 浮层 bounds 不许用横跨整屏的外接矩形。
            var aRect = PageEdgeGroupRect(left: activeLeft);
            var iRect = PageEdgeGroupRect(left: !activeLeft);
            Check("边缘翻页条：对称档只一块、不合成横条",
                  !aRect.IsEmpty && iRect.IsEmpty
                  && (aRect.MaxX - aRect.MinX) <= PageEdge.Cell * UiUnit + 1.5f,
                  $"{activeTag}块宽 {aRect.MaxX - aRect.MinX:F0}，另一侧空={iRect.IsEmpty}");

            // 常显（2026-12-15 用户实测后改）：透明度和工具栏一致，不再有 10% 待机档。
            // 判据直接读 Alpha（恒 1）；窗口整体透明度另由 DComp 统一缩放。
            Check("边缘翻页条：始终和工具栏同透明度（不再 10% 隐身）",
                  MathF.Abs(_pageEdge.Alpha - 1f) < 0.02f,
                  $"alpha={_pageEdge.Alpha:F3}");

            // 穿透 + 放映：只在对侧铺接输入小窗（这是"穿透下点得到"的硬件前提），另一侧不铺。
            SetPassThroughFromUi(true);
            SettleFrames(120);
            var inActive = PageEdgeInputShownForTest(activeSide);
            var inInactive = PageEdgeInputShownForTest(inactiveSide);
            Check("边缘翻页条：穿透下只在对侧铺接输入小窗", inActive && !inInactive,
                  $"{activeTag}={inActive} 另一侧={inInactive}");
            Check("边缘翻页条：穿透下照样能点（点下格仍然翻页）",
                  PageEdgeContains((downCell.MinX + downCell.MaxX) * 0.5f,
                                   (downCell.MinY + downCell.MaxY) * 0.5f),
                  "");
            SetPassThroughFromUi(false);
            SettleFrames(120);

            // 关掉开关：立刻不可见、小窗收掉、**旧位置也要擦**（脏区记忆会清）。
            PageEdgeOn = false;
            SettleFrames(120);
            Check("边缘翻页条：关掉后立刻不可见、小窗收掉",
                  !PageEdgeVisible && !PageEdgeInputShownForTest(0) && !PageEdgeInputShownForTest(1),
                  $"可见={PageEdgeVisible} 左={PageEdgeInputShownForTest(0)} 右={PageEdgeInputShownForTest(1)}");
            Check("边缘翻页条：默认开下关闭必须显式写 \"0\"",
                  GetUiPref("pageEdge") == "0", $"pageEdge={GetUiPref("pageEdge") ?? "空"}");

            // 2026-12-16：调完设置不再等正常退出才落盘——排期到点自动写（这里显式放行自检写临时路径）。
            {
                string settingsPath = InkSettings.PathOverride ?? "";
                bool allowKeep = SettingsGate.AllowInSelfCheckForTest;
                double nowKeep = NowMs;
                SettingsGate.AllowInSelfCheckForTest = true;
                try
                {
                    NowMs = nowKeep + 500;
                    MaybeFlushPendingSettings();
                    string txt = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : "";
                    Check("设置自动落盘：关翻页条 150ms 后写盘（含 pageEdge=0）",
                          txt.Contains("\"pageEdge\": \"0\""),
                          $"{Path.GetFileName(settingsPath)}（{txt.Length} 字节）");
                    PageEdgeOn = true;
                    NowMs = nowKeep + 1000;
                    MaybeFlushPendingSettings();
                    txt = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : "";
                    Check("设置自动落盘：翻页条开=默认值，pageEdge 键被删掉",
                          !txt.Contains("\"pageEdge\""),
                          $"{Path.GetFileName(settingsPath)}（{txt.Length} 字节）");

                    // 关机 / 注销（WM_QUERYENDSESSION）：不等 WM_TIMER，立刻同步写盘并答“可以结束”。
                    PageEdgeOn = false;
                    IntPtr qres = Native.SendMessage(_windows[0].Hwnd,
                        (uint)Native.WM_QUERYENDSESSION, IntPtr.Zero, IntPtr.Zero);
                    txt = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : "";
                    Check("WM_QUERYENDSESSION：关机/注销前同步落盘（pageEdge=0）",
                          qres == new IntPtr(1) && txt.Contains("\"pageEdge\": \"0\""),
                          $"答={qres} 含 key={txt.Contains("\"pageEdge\": \"0\"")}");
                    PageEdgeOn = true;
                    NowMs = nowKeep + 1500;
                    MaybeFlushPendingSettings();
                }
                finally
                {
                    SettingsGate.AllowInSelfCheckForTest = allowKeep;
                    NowMs = nowKeep;
                }
            }

            // 白板也用它（白板本身就是"一页一屏"）；文档则不然——
            // 判据写在 `PageEdgeVisible` 一处：`BoardOn || (PptMode && !DocView.IsOpen)`，
            // 文档打开时后半个分支当场垮掉，所以文档模式**开关开着也不出现**。
            PageEdgeOn = true;                     // 上一段关掉了，这里打开再验白板
            SetBoardFromUi(true);
            SettleFrames(120);
            Check("边缘翻页条：白板也显示（同一套翻屏）", PageEdgeVisible,
                  $"板开={BoardOn} 可见={PageEdgeVisible}");
            int boardNc = fake.NextCalls;
            var bDown = PageEdgeCellRect(left: activeLeft, index: 2);
            bool ateBoard = PageEdgePress((bDown.MinX + bDown.MaxX) * 0.5f,
                                          (bDown.MinY + bDown.MaxY) * 0.5f);
            _pageEdge.Release();
            Check("边缘翻页条：白板上点对侧下格 = 下一屏（不走 PPT）",
                  ateBoard && fake.NextCalls == boardNc,
                  $"吃掉={ateBoard} NextCalls={fake.NextCalls}（应不变 {boardNc}）");
            SetBoardFromUi(false);
            SettleFrames(120);
            // 关白板 = 回到 PPT 页（还在放映）→ 条仍在：它服务放映，这是对的。
            Check("边缘翻页条：关白板回放映，条还在",
                  PptMode && PageEdgeVisible, $"放映={PptMode} 可见={PageEdgeVisible}");

            fake.Showing = false;
            Step();
            PageEdgeOn = false;
            SettleFrames(80);
            Check("边缘翻页条：退出放映后不可见", !PageEdgeVisible, $"可见={PageEdgeVisible}");
            PageBarPosition = keepPos;
        }

        // ---- 聚焦放大：开 = 冻结整屏 + 相机 1:1；缩放/平移夹在冻结图里；退出 = 相机还原 ----
        {
            fake.Showing = true; fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
            Step();
            float scale0 = ViewScaleSafe, offX0 = ViewOffsetX, offY0 = ViewOffsetY;
            bool pt0 = PassThrough;
            int next0 = fake.NextCalls;

            ToggleFocus();
            SettleFrames(80);
            Check("聚焦：放映里点「聚焦」→ 进入聚焦、拿到冻结整屏图",
                  FocusActive && FocusImageData != null && !FocusImageCanvasRect.IsEmpty,
                  $"开={FocusActive} 图={(FocusImageData != null ? "有" : "无")}");
            Check("聚焦：进入时相机归 1:1、不在穿透",
                  !PassThrough && MathF.Abs(ViewScaleSafe - 1f) < 0.001f
                  && MathF.Abs(ViewOffsetX) < 0.5f && MathF.Abs(ViewOffsetY) < 0.5f,
                  $"穿透={PassThrough} 倍率={ViewScaleSafe:F2} 偏移={ViewOffsetX:F0},{ViewOffsetY:F0}");

            FocusZoomAt(2f, 0f, 0f);
            Check("聚焦：缩放到 2×", MathF.Abs(ViewScaleSafe - 2f) < 0.001f, $"倍率={ViewScaleSafe:F2}");
            FocusZoomAt(99f, 0f, 0f);
            Check("聚焦：上限 4×", MathF.Abs(ViewScaleSafe - FocusZoomMax) < 0.001f, $"倍率={ViewScaleSafe:F2}");
            FocusZoomAt(2f, 0f, 0f);

            // 夹取：往两个方向猛拖，偏移都不许把冻结图拖出视口（2× 的图比视口大 → 贴边夹住）。
            // 自检里没有真放映窗，视口 = 整个虚拟桌面（和冻结图同一块矩形）。
            var img = FocusImageCanvasRect;
            var vp = VirtualScreen;
            float z = ViewScaleSafe;
            FocusPanBy(100000f, 100000f);
            float hiX = vp.MinX - img.MinX * z, hiY = vp.MinY - img.MinY * z;        // 贴图左/上边
            FocusPanBy(-100000f, -100000f);
            float loX = vp.MaxX - img.MaxX * z, loY = vp.MaxY - img.MaxY * z;        // 贴图右/下边
            Check("聚焦：平移被夹在冻结图里（拖不出图边）",
                  MathF.Abs(ViewOffsetX - loX) < 0.5f && MathF.Abs(ViewOffsetY - loY) < 0.5f,
                  $"偏移={ViewOffsetX:F0},{ViewOffsetY:F0} 应 {loX:F0},{loY:F0}");
            FocusPanBy(100000f, 100000f);
            Check("聚焦：反方向同样贴边夹住",
                  MathF.Abs(ViewOffsetX - hiX) < 0.5f && MathF.Abs(ViewOffsetY - hiY) < 0.5f,
                  $"偏移={ViewOffsetX:F0},{ViewOffsetY:F0} 应 {hiX:F0},{hiY:F0}");

            // 假放映测试可能与机器上正在使用的另一个 InkTeach 共存。
            // 触摸注入按屏幕窗口层序分发，先确认两根手指都命中本测试进程。
            bool PrepareFocusTouchTarget(float x, float y)
            {
                bool OwnedAt(float px)
                {
                    IntPtr hit = Native.WindowFromPoint(new Native.POINT { X = (int)px, Y = (int)y });
                    Native.GetWindowThreadProcessId(hit, out uint owner);
                    return owner == (uint)Environment.ProcessId;
                }

                if (OwnedAt(x - 80) && OwnedAt(x + 80)) return true;
                foreach (var window in _windows)
                    Native.SetWindowPos(window.Hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                        Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                SettleFrames(100);
                return OwnedAt(x - 80) && OwnedAt(x + 80);
            }

            // 触摸屏：真触摸注入 → 聚焦里双指捏合就放大（判据放宽：距离一变就是捏合）。
            // 注入不可用/被拒收 = SKIP（无触摸设备的机器、锁屏、安全桌面），不算失败。
            if (!EnsureTouchInjection(out string skipWhy))
                Console.WriteLine($"  SKIP: 真实触摸注入不可用（{skipWhy}）——聚焦双指捏合不判失败");
            else if (!PrepareFocusTouchTarget(_virtualW * 0.5f, _virtualH * 0.5f))
                Console.WriteLine("  SKIP: 聚焦触点位置被其他进程窗口覆盖");
            else
            {
                float z0 = ViewScaleSafe, tx = _virtualW * 0.5f, ty = _virtualH * 0.5f;
                bool okDown = InjectTouches(0, out int errDown, (tx - 80f, ty), (tx + 80f, ty));
                SettleFrames(80);
                int countDown = TouchCountForTest;
                bool okMove = true; int errMove = 0;
                for (int i = 1; i <= 6; i++)
                {
                    okMove &= InjectTouches(1, out errMove, (tx - 80f - i * 20f, ty), (tx + 80f + i * 20f, ty));
                    SettleFrames(40);
                }
                InjectTouches(2, out _, (tx - 200f, ty), (tx + 200f, ty));
                SettleFrames(150);
                if (!okDown || !okMove)
                    Console.WriteLine($"  SKIP: 触点注入被系统拒收（落 {okDown}/{errDown}，移 {okMove}/{errMove}）——聚焦双指捏合不判失败");
                else
                    Check("聚焦：触摸屏双指捏合 → 放大", ViewScaleSafe > z0 + 0.05f,
                          $"倍率 {z0:F2} → {ViewScaleSafe:F2}（落下后触点数 {countDown}）");
            }

            // 「拖动平移」开着时捏合（个人版 2026-12-02 用户报：聚焦里开了选择只能拖、捏合不放大）：
            // 第一根手指落下先起平移，第二根落下后手势层接管、平移作废 → 捏合照常放大；
            // 抬手后触点表必须清空（不留"幽灵手指"，否则下一次单指会被当成双指手势吃掉）。
            if (!EnsureTouchInjection(out string skipWhy2))
                Console.WriteLine($"  SKIP: 真实触摸注入不可用（{skipWhy2}）——平移开关下的捏合不判失败");
            else if (!PrepareFocusTouchTarget(_virtualW * 0.5f, _virtualH * 0.5f))
                Console.WriteLine("  SKIP: 聚焦平移触点位置被其他进程窗口覆盖");
            else
            {
                FocusZoomAt(2f, 0f, 0f);
                ToggleFocusPan();
                float z1 = ViewScaleSafe, tx2 = _virtualW * 0.5f, ty2 = _virtualH * 0.5f;
                bool okDown2 = InjectTouches(0, out int errDown2, (tx2 - 80f, ty2), (tx2 + 80f, ty2));
                SettleFrames(80);
                int count2 = TouchCountForTest;
                bool okMove2 = true; int errMove2 = 0;
                for (int i = 1; i <= 6; i++)
                {
                    okMove2 &= InjectTouches(1, out errMove2, (tx2 - 80f - i * 20f, ty2), (tx2 + 80f + i * 20f, ty2));
                    SettleFrames(40);
                }
                InjectTouches(2, out _, (tx2 - 200f, ty2), (tx2 + 200f, ty2));
                SettleFrames(150);
                ToggleFocusPan();
                if (!okDown2 || !okMove2)
                    Console.WriteLine($"  SKIP: 触点注入被系统拒收（落 {okDown2}/{errDown2}，移 {okMove2}/{errMove2}）——平移开关下的捏合不判失败");
                else
                {
                    Check("聚焦：拖动平移开着时双指捏合照样放大", ViewScaleSafe > z1 + 0.05f,
                          $"倍率 {z1:F2} → {ViewScaleSafe:F2}（两指落下后触点数 {count2}）");
                    Check("聚焦：捏合抬手后触点表清空（不留幽灵手指）",
                          TouchCountForTest == 0 && TouchModeForTest == TouchMode.None,
                          $"触点 {TouchCountForTest} 模式 {TouchModeForTest}");
                }
            }

            // 拖动平移仍然可从聚焦缩放菜单进入，换工具时自动退出平移。
            {
                Tool tool0 = Tool;
                int panMenuItem = BarZoomPresetCount - 1;
                Check("聚焦：缩放菜单包含拖动平移入口", BarZoomPresetText(panMenuItem) == "拖动平移", BarZoomPresetText(panMenuItem));
                RunBarZoomPreset(panMenuItem);
                Check("聚焦：缩放菜单 → 拖动平移开，仍可放大",
                      FocusPanActive && !PassThrough, $"平移={FocusPanActive} 穿透={PassThrough}");
                Check("聚焦：菜单中的拖动平移勾选", BarZoomPresetChecked(panMenuItem), $"平移={FocusPanActive}");
                // 点任何工具格 = 要写字/要工具：平移这个临时态自动退出。
                Tool other = tool0 == Tool.Marquee ? Tool.Pen : Tool.Marquee;
                SetToolFromUi(other);
                Check("聚焦：换工具 → 拖动平移自动退出", !FocusPanActive && Tool == other,
                      $"平移={FocusPanActive} 工具={Tool}");
                SetToolFromUi(tool0);
                RunBarZoomPreset(panMenuItem);
                Check("聚焦：再点菜单 → 拖动平移开",
                      FocusPanActive && Tool == tool0, $"平移={FocusPanActive} 工具={Tool}");
                RunBarZoomPreset(panMenuItem);
                Check("聚焦：再点一次菜单 → 拖动平移关", !FocusPanActive, $"平移={FocusPanActive}");
                RunBarZoomPreset(panMenuItem);       // 留着开：下面验证退出聚焦时一并清掉
            }

            // 退出 = 相机/穿透还原、冻结图释放（同一次聚焦里验证：翻页会换页，换页本身会动相机）。
            ExitFocus("自检");
            Check("聚焦：退出后相机和穿透还原、冻结图释放",
                  !FocusActive && !FocusPanActive && FocusImageData == null
                  && MathF.Abs(ViewScaleSafe - scale0) < 0.001f
                  && MathF.Abs(ViewOffsetX - offX0) < 0.5f && MathF.Abs(ViewOffsetY - offY0) < 0.5f
                  && PassThrough == pt0,
                  $"开={FocusActive} 倍率={ViewScaleSafe:F2}（应 {scale0:F2}） 偏移={ViewOffsetX:F0},{ViewOffsetY:F0}"
                  + $"（应 {offX0:F0},{offY0:F0}） 穿透={PassThrough}（应 {pt0}）");

            // 主条鼠标与穿透快捷键共用底层切换；无论开始时是不是穿透，都要离开放大态。
            foreach (bool beforeFocus in new[] { false, true })
            {
                SetPassThroughFromUi(beforeFocus);
                ToggleFocus();
                SettleFrames(60);
                FocusZoomAt(2f, 0f, 0f);
                RunBarZoomPreset(BarZoomPresetCount - 1);
                Check($"穿透回归前提：聚焦已放大（原穿透={beforeFocus}）", FocusActive && ViewScaleSafe > 1.5f,
                    $"聚焦={FocusActive} 倍率={ViewScaleSafe:F2}");
                SetPassThroughFromUi(true);
                Check($"聚焦：切穿透后恢复放映（原穿透={beforeFocus}）",
                    PassThrough && !FocusActive && !FocusPanActive && FocusImageData == null
                    && MathF.Abs(BarZoomValue - 1f) < 0.001f && MathF.Abs(ViewScaleSafe - scale0) < 0.001f,
                    $"穿透={PassThrough} 聚焦={FocusActive} 平移={FocusPanActive} 倍率={BarZoomValue:F2}");
                Check("聚焦：退出后滚轮不再被放大功能消费", !FocusWheelFromUi(120, 0f, 0f), $"聚焦={FocusActive}");
            }
            SetPassThroughFromUi(pt0);

            // 翻页 = 自动退出聚焦（冻结的还是上一页）。
            ToggleFocus();
            SettleFrames(60);
            PptNextFromUi();
            Check("聚焦：翻页时自动退出聚焦",
                  !FocusActive && FocusImageData == null && fake.NextCalls == next0 + 1,
                  $"开={FocusActive} NextCalls={fake.NextCalls}（应 {next0 + 1}）");

            // 不在放映时点「聚焦」是空操作（那一格本来也不出现）。
            fake.Showing = false;
            Step();
            ToggleFocus();
            Check("聚焦：不在放映时是空操作", !FocusActive && !PptMode, $"开={FocusActive} 放映={PptMode}");
            ToggleFocusPan();
            Check("聚焦：不在聚焦时平移开关是空操作", !FocusPanActive, $"平移={FocusPanActive}");
        }

        // ---- 放映期间笔 / 手指按下不抢前台 ----
        // 鼠标那一路早就答了"不激活"（WM_MOUSEACTIVATE）；笔 / 手指走的是 WM_POINTERACTIVATE，
        // 不答就按默认激活——前台一被我们从 PPT/WPS 手里拿走，翻页动画卡住、翻页笔失灵
        //（个人维护版 2026-11-26 用户报）。这里直接问窗口过程：放映期答 PA_NOACTIVATE，平时不拦。
        {
            IntPtr overlay = _windows.Count > 0 ? _windows[0].Hwnd : IntPtr.Zero;
            Check("（前提）覆盖层窗口在", overlay != IntPtr.Zero, $"句柄 {overlay}");
            int Ask() => overlay != IntPtr.Zero
                ? Native.SendMessage(overlay, (uint)Native.WM_POINTERACTIVATE, IntPtr.Zero, IntPtr.Zero).ToInt32() : -1;
            fake.Showing = false;
            Step();
            Check("不在放映：笔 / 手指按下照常可以激活（不拦）", Ask() != Native.PA_NOACTIVATE, $"答 {Ask()}");
            fake.Showing = true; fake.Slide = 1; fake.SlideId = 256;
            Step();
            Check("放映中：笔 / 手指按下不抢前台（答 PA_NOACTIVATE）", Ask() == Native.PA_NOACTIVATE,
                  $"答 {Ask()}（应 {Native.PA_NOACTIVATE}）");
            fake.Showing = false;
            Step();
        }

        // ---- WPS 读空期：放映窗还在就绝不收工具栏 ----
        // 个人维护版 2026-12-08 用户报：托盘打开设置再关掉，工具栏整个消失、只能重启。
        // WPS 前台被抢后有一段 Showing=false 的读空期；以前 10 秒到点就收场，
        // 而 WPS 之后不再报 Showing，就再也回不来。
        {
            fake.Key = "读空期自检";
            fake.Showing = true; fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
            Step();
            Check("读空期（前提）：在放映里", PptMode, $"PptMode={PptMode}");
            PptLaunch.ShowWindowForTest = (IntPtr)0x5A5A;       // 假装放映窗还在屏幕上
            fake.Showing = false;                                 // COM 读空（ShowStateKnown = false）
            Step();
            Check("读空期：放映窗还在 → 进自愈宽限，工具栏不收", PptMode, $"PptMode={PptMode}");
            double now0 = NowMs;
            NowMs = now0 + 11000; StepPpt();                      // 10 秒宽限到点
            Check("读空期：宽限到点、放映窗还在 → 照样不收工具栏", PptMode, $"PptMode={PptMode}");
            NowMs = now0 + 3600000; StepPpt();                    // 过了再久也一样
            Check("读空期：等多久都不收（只等放映窗消失）", PptMode, $"PptMode={PptMode}");
            PptLaunch.ShowWindowForTest = IntPtr.Zero;            // 放映窗真的没了
            NowMs = now0 + 3601000; StepPpt();
            NowMs = now0;
            SettleFrames(60);
            Check("读空期：放映窗消失 → 正常收场", !PptMode && Doc.PageKey == 0,
                  $"PptMode={PptMode} 页键={Doc.PageKey}");
            fake.Key = "假演示文稿";
        }

        // ---- 放映中换了一份演示文稿（COM 的 Key 变了）----
        // 页槽键只有 SlideId，两篇 PPT 的同一页很容易同键：旧键不清就会把上一篇的笔记读到这一篇里。
        {
            fake.Showing = true; fake.Key = "A 篇"; fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
            Step();
            MakePen(300, 320);
            Check("换演示文稿（前提）：A 篇第 1 页写了 1 笔",
                  PptMode && Doc.PageKey == 256 && Doc.Strokes.Count == 1,
                  $"页键 {Doc.PageKey}，{Doc.Strokes.Count} 条");

            // 放映没停，直接换成 B 篇——第 1 页的 SlideID 和 A 篇撞车。
            fake.Key = "B 篇";
            Step();
            Check("换演示文稿：B 篇第 1 页不带走 A 篇的笔记",
                  PptMode && Doc.PageKey == 256 && Doc.Strokes.Count == 0,
                  $"PptMode={PptMode} 页键 {Doc.PageKey}，{Doc.Strokes.Count} 条");
            var aKeys = PptStore.ListPageKeys("A 篇");
            Check("换演示文稿：A 篇的笔记已按旧 Key 落盘", aKeys.Contains(256), $"A 篇盘上 {aKeys.Count} 页");

            MakePen(300, 320);
            MakePen(300, 420);
            // 切回 A 篇：看到的是 A 篇自己的 1 笔，不是 B 篇的 2 笔。
            fake.Key = "A 篇";
            Step();
            Check("换演示文稿：切回 A 篇 → 读回 A 篇的 1 笔（不混进 B 篇的 2 笔）",
                  PptMode && Doc.PageKey == 256 && Doc.Strokes.Count == 1,
                  $"PptMode={PptMode} 页键 {Doc.PageKey}，{Doc.Strokes.Count} 条");
            var bKeys = PptStore.ListPageKeys("B 篇");
            Check("换演示文稿：B 篇的笔记记在 B 篇名下", bKeys.Contains(256), $"B 篇盘上 {bKeys.Count} 页");

            fake.Showing = false;
            Step();
            Check("换演示文稿：之后照常退出放映", !PptMode && Doc.PageKey == 0,
                  $"PptMode={PptMode} 页键={Doc.PageKey}");
            fake.Key = "假演示文稿";
        }

        // ---- 折线草稿必须在旧页保存、旧稿页槽清空之前提交 ----
        {
            int desktopCount = Doc.Strokes.Count;
            fake.Showing = true; fake.Key = "折线收尾-A"; fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
            Step();
            void MakeDraft()
            {
                SetToolFromUi(Tool.Polyline);
                PolylinePointerDown(200, 200); PolylinePointerUp();
                PolylinePointerDown(500, 300); PolylinePointerUp();
            }
            bool HasSavedPolyline(string key, int page)
            {
                var bytes = PptStore.LoadPage(key, page);
                return bytes != null && InkSerializer.LoadStrokes(bytes, out _).Exists(s => s.ExactPolyline);
            }

            MakeDraft();
            fake.Slide = 2; fake.SlideId = 257; Step();
            BackgroundSaver.Flush(5000);
            Check("折线翻页：上一页落盘时已收尾", HasSavedPolyline("折线收尾-A", 256) && !PolylineActive,
                  $"草稿={PolylineActive} 页键={Doc.PageKey}");

            MakeDraft();
            fake.Key = "折线收尾-B"; fake.Slide = 1; fake.SlideId = 256; Step();
            Check("折线换稿：旧稿批注已保存、新稿无旧折线", HasSavedPolyline("折线收尾-A", 257)
                  && !PolylineActive && Doc.Strokes.Count == 0, $"草稿={PolylineActive} 新稿笔迹={Doc.Strokes.Count}");

            MakeDraft();
            fake.Showing = false; Step();
            Check("折线退出放映：最后一页已保存、桌面没有混入笔迹",
                  HasSavedPolyline("折线收尾-B", 256) && !PolylineActive && Doc.Strokes.Count == desktopCount,
                  $"草稿={PolylineActive} 桌面笔迹={Doc.Strokes.Count}/{desktopCount}");
            SetToolFromUi(Tool.Pen);
            fake.Key = "假演示文稿";
        }

        // ---- 白板背景二级浮层必须进脏区 ----
        // 2026-12-11 用户截图：浮层只上屏了和菜单重叠的一小条，因为 Overlay.Frame 的脏区
        // 漏了 PptBoardBgRect。这里直接钉住"并集包含整个浮层"。
        {
            SetBoardFromUi(true);
            SettleFrames(80);
            OpenPptMenuForTest(boardBg: true);
            SettleFrames(50);
            PptBoardBgRect(out var bg);
            var chrome = PptChromeBounds();
            Check("白板背景浮层在脏区并集内",
                  chrome.Contains(bg.MinX, bg.MinY) && chrome.Contains(bg.MaxX, bg.MaxY),
                  $"浮层 {bg.MinX:F0},{bg.MinY:F0}..{bg.MaxX:F0},{bg.MaxY:F0}；并集 {chrome.MinX:F0},{chrome.MinY:F0}..{chrome.MaxX:F0},{chrome.MaxY:F0}");
            ClosePptMenuForTest();
            SetBoardFromUi(false);
            SettleFrames(80);
        }

        // ---- 拆分条接输入小窗（希沃经典底角对称 / 一体跟随）：穿透下不得盖住主工具条与红色尾按钮 ----
        {
            var splitUi = CurrentUi as InkUi.FullUi;
            if (splitUi == null)
            {
                SetUiFactory(() => new InkUi.FullUi());
                SettleFrames(200);
                splitUi = CurrentUi as InkUi.FullUi;
            }
            var keepPos = PageBarPosition;
            bool keepEnabled = PageBarEnabled;

            bool Overlap(RectF a, RectF b)
                => a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY;
            RectF ToPhysical(RectF r) => r.IsEmpty ? r : new RectF
            {
                MinX = r.MinX * UiUnit, MinY = r.MinY * UiUnit,
                MaxX = r.MaxX * UiUnit, MaxY = r.MaxY * UiUnit,
            };

            SetBoardFromUi(false);
            SetPassThroughFromUi(false);
            PageBarEnabled = true;
            fake.Connected = true; fake.Key = "拆分条自检";
            fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
            SettleFrames(120);

            void ClickUiLogical(InkUi.FullUi ui, float lx, float ly, uint id)
            {
                ui.PointerDown(new UiPointerEvent(lx, ly, 0.5f, false, false, false, id));
                ui.PointerUp(new UiPointerEvent(lx, ly, 0.5f, false, false, false, id));
            }

            foreach (var pos in new[] { PageZoomBarPosition.BottomCorners, PageZoomBarPosition.FollowMainBar })
            {
                string tag = pos == PageZoomBarPosition.BottomCorners ? "希沃经典(底角对称)" : "一体跟随";
                PageBarPosition = pos;
                ResetPptBarPosForTest();
                ResetDocZoomBarPosForTest();
                SetToolFromUi(Tool.Marquee);
                SetPassThroughFromUi(false);
                fake.Showing = true; fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
                Step();
                SetPassThroughFromUi(true);
                Step();
                SettleFrames(220);
                splitUi = CurrentUi as InkUi.FullUi;

                Check($"{tag}：穿透+拆分条两块接输入小窗都铺上",
                      PptInputWindowShown && PptZoomInputWindowShown,
                      $"翻页窗={PptInputWindowShown} 缩放窗={PptZoomInputWindowShown}");

                PptInputWindowRect(out var pWin);
                PptZoomInputWindowRect(out var zWin);
                var uiLogical = UiChromeBoundsNow();
                var uiPhys = ToPhysical(uiLogical);
                bool pzOverlap = Overlap(pWin, zWin);
                bool pUiOverlap = Overlap(pWin, uiPhys);
                bool zUiOverlap = Overlap(zWin, uiPhys);
                Check($"{tag}：翻页条小窗与缩放条小窗互不重叠", !pzOverlap,
                      $"翻页 ({pWin.MinX:F0},{pWin.MinY:F0})-({pWin.MaxX:F0},{pWin.MaxY:F0})，"
                      + $"缩放 ({zWin.MinX:F0},{zWin.MinY:F0})-({zWin.MaxX:F0},{zWin.MaxY:F0})");
                Check($"{tag}：两块小窗都不与主工具条及红色尾按钮相交", !pUiOverlap && !zUiOverlap,
                      $"界面/尾按钮 ({uiPhys.MinX:F0},{uiPhys.MinY:F0})-({uiPhys.MaxX:F0},{uiPhys.MaxY:F0})，"
                      + $"翻页相交={pUiOverlap} 缩放相交={zUiOverlap}");

                var uiNow = splitUi;
                var penCell = uiNow?.CellRectForTest(3) ?? default;
                var tailRect = uiNow?.TailRectForTest ?? default;
                float penLx = (penCell.MinX + penCell.MaxX) * 0.5f;
                float penLy = (penCell.MinY + penCell.MaxY) * 0.5f;
                float tailLx = (tailRect.MinX + tailRect.MaxX) * 0.5f;
                float tailLy = (tailRect.MinY + tailRect.MaxY) * 0.5f;
                float penPx = penLx * UiUnit, penPy = penLy * UiUnit;
                float tailPx = tailLx * UiUnit, tailPy = tailLy * UiUnit;
                Check($"{tag}：主工具条画笔中心不在 PPT 条命中区", !PptBarContains(penPx, penPy),
                      $"画笔中心物理 ({penPx:F0},{penPy:F0})");
                Check($"{tag}：红色结束放映尾按钮中心不在 PPT 条命中区", !PptBarContains(tailPx, tailPy),
                      $"尾按钮中心物理 ({tailPx:F0},{tailPy:F0})");

                bool passBefore = PassThrough;
                if (uiNow != null && !penCell.IsEmpty)
                    ClickUiLogical(uiNow, penLx, penLy, 81);
                Step();
                Check($"{tag}：点主工具条画笔格退出穿透进入标注",
                      passBefore && !PassThrough && Tool == Tool.Pen,
                      $"穿透 {passBefore}→{PassThrough}，工具={Tool}");

                SetPassThroughFromUi(true);
                Step();
                SettleFrames(160);
                uiNow = CurrentUi as InkUi.FullUi;
                tailRect = uiNow?.TailRectForTest ?? default;
                tailLx = (tailRect.MinX + tailRect.MaxX) * 0.5f;
                tailLy = (tailRect.MinY + tailRect.MaxY) * 0.5f;
                int exitBefore = fake.ExitCalls;
                if (uiNow != null && !tailRect.IsEmpty)
                    ClickUiLogical(uiNow, tailLx, tailLy, 82);
                Step();
                Check($"{tag}：点红色结束放映尾按钮触发 ExitShow 并退出放映",
                      fake.ExitCalls == exitBefore + 1 && !PptMode,
                      $"ExitCalls {exitBefore}→{fake.ExitCalls}，放映={PptMode}");

                SetPassThroughFromUi(false);
                Step();
            }

            // 关闭翻页条总开关时，连隐藏的条也不许留接输入小窗（否则看不见却吃点击）
            PageBarPosition = PageZoomBarPosition.BottomCorners;
            ResetPptBarPosForTest();
            ResetDocZoomBarPosForTest();
            SetPassThroughFromUi(false);
            fake.Showing = true; fake.Slide = 1; fake.SlideId = 256; fake.Total = 3;
            Step();
            SetPassThroughFromUi(true);
            Step();
            SettleFrames(180);
            Check("页条开关关闭前（前提）：两块接输入小窗铺上",
                  PptInputWindowShown && PptZoomInputWindowShown,
                  $"翻页窗={PptInputWindowShown} 缩放窗={PptZoomInputWindowShown}");
            PageBarEnabled = false;
            Step();
            SettleFrames(120);
            Check("只关翻页条：缩放条自己的接输入小窗还在",
                  !PptInputWindowShown && PptZoomInputWindowShown,
                  $"翻页窗={PptInputWindowShown} 缩放窗={PptZoomInputWindowShown}");
            ZoomBarEnabled = false;
            Step();
            SettleFrames(120);
            Check("两个开关都关：隐藏条不再生成接输入小窗",
                  !PptInputWindowShown && !PptZoomInputWindowShown,
                  $"翻页窗={PptInputWindowShown} 缩放窗={PptZoomInputWindowShown}");

            // 收尾恢复
            PageBarEnabled = true;
            ZoomBarEnabled = true;
            PageBarPosition = PageZoomBarPosition.BottomLeft;
            ResetPptBarPosForTest();
            ResetDocZoomBarPosForTest();
            fake.Showing = false;
            Step();
            SetPassThroughFromUi(false);
            SettleFrames(120);
            Check("（收尾）页条开关与默认位置已恢复",
                  PageBarEnabled && PageBarPosition == PageZoomBarPosition.BottomLeft,
                  $"PageBarEnabled={PageBarEnabled}，位置={PageBarPosition}（原 {keepPos}/{keepEnabled}）");
        }

        Console.WriteLine();
        Console.WriteLine(fail == 0
            ? $"  PASS：PPT 模式正确（隔离 / 页内滚动 / 清除全部墨迹=所有页且可撤销 / 退出写盘 / 再进读回 / 按钮走 PPT / 聚焦放大 / 读空期不收工具栏 / 换演示文稿）——共 {pass} 项"
            : $"  FAIL：{fail} 项不对（{pass} 项通过）");

        try { Directory.Delete(PptStore.RootOverride, true); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        PptStore.RootOverride = null;

        // 收尾：把文档清干净、退出（自检宿主跑完就结束，别留着一块盖在桌面上的窗口）。
        Doc.ResetToSinglePage();
        Doc.ClearHistory();
        _quit = true;
    }

    /// <summary>
    /// `--pptshow <图>`：**PPT 控件条的摆样**——用假源进入 PPT 模式，把它画出来再截一张。
    /// 加 `--panel` 出"点页码弹出的页号面板"，加 `--menu` 出"点 ☰ 弹出的菜单"；
    /// 加 `--ink` 给当前页铺三笔——「回放本页墨迹」那一项才有得看（右邻显示"N 笔"，
    /// 不加 --ink 出的是置灰的"0 笔"态）。
    ///
    /// 为什么要单开一条：排版好不好看**自检判不了**（几何全对也一样难看），
    /// 所以项目里界面（`--panelshow`）、浮层（`--selshowcase`）、旋转标签
    /// （`--rotateshow`）都各有一条这样的出图命令（见 README 的"出图"一节）。
    /// </summary>

    /// <summary>
    /// 保存 / 加载往返自检。
    ///
    /// 验的是"存下去的和读回来的完全一样"。这条比看起来重要：序列化是
    /// **唯一会碰全部字段**的代码，任何一个字段忘了写、或者顺序写错，
    /// 表现都是"用户存了一学期的批注打不开"，而且开发时很难发现。
    /// </summary>
    private void SaveTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 保存 / 加载往返自检 ===");

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-22}{(ok ? "PASS" : "FAIL")}  {detail}");
        }

        Doc.Clear();
        Doc.ClearHistory();

        // 自由笔迹：带压感、带时间戳
        var freehand = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand,
            Color = new Color4(0.95f, 0.18f, 0.18f, 1f),
            Width = 6f,
        };
        for (int i = 0; i < 40; i++)
            freehand.AddPoint(100 + i * 7f, 200 + MathF.Sin(i * 0.3f) * 30f,
                              0.2f + 0.6f * (i / 40f), 1000 + i * 8.5);
        Doc.AddStroke(freehand);

        // 顺手用像素橡皮在这条笔迹上擦掉一小段：**存档必须把擦除区间一起带上**，
        // 否则"存一次再打开"会把擦掉的墨又画回来（v4 新增的那段就是它）。
        Doc.BeginEraseRect();
        Doc.EraseRectAt(100 + 14 * 7f, 200, 12f, 12f);
        Doc.EndErase();
        bool erasedSaved = freehand.Erased.Count > 0;

        // 图形：带非等比缩放 + 旋转（最容易在序列化里被写错的东西）
        var rect = new Stroke
        {
            Tool = Tool.Rectangle, Kind = StrokeKind.Rectangle,
            Color = new Color4(0.13f, 0.45f, 0.90f, 0.8f),
            Width = 12f,
            Transform = Matrix3x2.CreateRotation(0.5f)
                      * Matrix3x2.CreateScale(1.5f, 0.75f)
                      * Matrix3x2.CreateTranslation(300f, 120f),
        };
        rect.AddPoint(10, 20, 1f, 5000);
        rect.AddPoint(210, 160, 1f, 5000);
        Doc.AddStroke(rect);

        int before = Doc.Strokes.Count;
        int maxId = 0;
        foreach (var s in Doc.Strokes) maxId = Math.Max(maxId, s.Id);

        var bytes = InkSerializer.Save(Doc);
        Check("格式头可识别", InkSerializer.LooksLikeInk(bytes), $"{bytes.Length} 字节");
        Check("每对象体积合理", bytes.Length / Math.Max(1, before) < 4000,
              $"{bytes.Length / Math.Max(1, before)} 字节/对象");

        var target = new InkDocument();
        InkSerializer.LoadInto(target, bytes);

        Check("对象数量", target.Strokes.Count == before, $"{target.Strokes.Count}");
        Check("加载后撤销栈为空", target.UndoDepth == 0, $"{target.UndoDepth}");

        bool allEqual = target.Strokes.Count == before;
        string diff = "";
        for (int i = 0; allEqual && i < before; i++)
        {
            var a = Doc.Strokes[i];
            var b = target.Strokes[i];
            bool eq = a.Id == b.Id && a.Tool == b.Tool && a.Kind == b.Kind
                   && a.Color.R == b.Color.R && a.Color.G == b.Color.G
                   && a.Color.B == b.Color.B && a.Color.A == b.Color.A
                   && a.Width == b.Width
                   && a.Transform.Equals(b.Transform)
                   && a.Points.Count == b.Points.Count
                   && a.Erased.Count == b.Erased.Count;
            for (int k = 0; eq && k < a.Erased.Count; k++)
                if (a.Erased[k] != b.Erased[k]) eq = false;
            if (eq)
            {
                for (int k = 0; k < a.Points.Count; k++)
                {
                    var p = a.Points[k];
                    var q = b.Points[k];
                    // 时间戳是"绝对量 + float 偏移"，会有浮点截断，给 0.05ms 容差。
                    if (p.X != q.X || p.Y != q.Y || p.P != q.P || Math.Abs(p.T - q.T) > 0.05)
                    { eq = false; diff = $"对象{i} 第{k}点"; break; }
                }
            }
            else diff = $"对象{i} 的字段";
            allEqual = eq;
        }
        Check("逐字段一致", allEqual, allEqual ? "含变换、颜色、压感、时间" : diff);
        Check("擦除区间也一起存了", erasedSaved && allEqual,
              erasedSaved ? "存前有区间、读回后一致（否则擦掉的墨会画回来）"
                          : "这一轮没造出擦除区间，等于没验");

        var probe = new Stroke { Tool = Tool.Pen, Width = 3f };
        probe.AddPoint(0, 0, 1f, 0);
        target.AddStroke(probe);
        Check("新对象 id 不撞车", probe.Id > maxId, $"新 {probe.Id} > 旧最大 {maxId}");

        bool threw = false;
        try { InkSerializer.LoadInto(new InkDocument(), new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }); }
        catch (InvalidDataException) { threw = true; }
        Check("乱数据抛异常", threw, "");

        var truncated = new byte[bytes.Length / 2];
        Array.Copy(bytes, truncated, truncated.Length);
        var keep = new InkDocument();
        threw = false;
        try { InkSerializer.LoadInto(keep, truncated); } catch (Exception) { threw = true; }
        Check("截断数据抛异常", threw, "");
        Check("失败时文档未被动过", keep.Strokes.Count == 0, $"{keep.Strokes.Count} 个对象");

        // ---- 老文件兼容：v2（每条笔画多一个"笔锋预设"字节）必须还能打开 ----
        // 手写美化删掉之后，那个字节不再写、不再读；**但读老文件时必须读掉它**，
        // 否则后面的变换、点数据全部错位——用户存了一学期的批注会全部打不开。
        // 这个字节就在"宽度"和"变换"之间，写错了表现是"能打开但东西是乱的"，
        // 比打不开更难查，所以专门造一个 v2 文件来验。
        var v2 = new MemoryStream();
        using (var w = new BinaryWriter(v2, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(new byte[] { (byte)'I', (byte)'N', (byte)'K', (byte)'B' });
            w.Write(2);                     // 版本 2：每条笔画带预设字节
            w.Write(0);                     // flags
            w.Write(1);                     // 一块画布
            w.Write((byte)0);               // Blank
            w.Write(0f); w.Write(0f); w.Write(0f); w.Write(0f);
            w.Write("");
            w.Write(1);                     // 一个对象
            w.Write(42);                    // id
            w.Write((byte)Tool.Pen);
            w.Write((byte)StrokeKind.Freehand);
            w.Write(0.95f); w.Write(0.18f); w.Write(0.18f); w.Write(1f);
            w.Write(7.5f);                  // 宽度
            w.Write((byte)1);               // ← 已废弃的"笔锋预设"字节（v2 才有）
            w.Write(1f); w.Write(0f); w.Write(0f); w.Write(1f); w.Write(100f); w.Write(200f);
            w.Write(2);                     // 两个点
            w.Write(0.0);                   // 第一个点的时间戳
            w.Write(10f); w.Write(20f); w.Write(0.5f); w.Write(0f);
            w.Write(30f); w.Write(40f); w.Write(0.5f); w.Write(8f);
            w.Write((byte)0);               // 无图像
        }
        var old = new InkDocument();
        bool oldOk = true; string oldNote = "";
        try { InkSerializer.LoadInto(old, v2.ToArray()); }
        catch (Exception ex) { oldOk = false; oldNote = ex.GetType().Name; }
        var os = old.Strokes.Count > 0 ? old.Strokes[0] : null;
        Check("v2 老文件能打开", oldOk && os != null && os.Points.Count == 2, oldNote);
        Check("v2 老文件字段不错位",
            os != null && Math.Abs(os.Width - 7.5f) < 1e-4f
            && Math.Abs(os.Points[1].X - 30f) < 1e-4f && Math.Abs(os.Points[1].Y - 40f) < 1e-4f
            && Math.Abs(os.Transform.M31 - 100f) < 1e-4f,
            os == null ? "没读到对象"
                       : $"宽 {os.Width}、第二个点 ({os.Points[1].X},{os.Points[1].Y})、"
                         + $"平移 ({os.Transform.M31},{os.Transform.M32})");

        Console.WriteLine();
        Console.WriteLine(fail == 0 ? "  PASS: 保存/加载往返正确" : $"  FAIL: {fail} 项不对");
        _quit = true;
    }

    /// <summary>
    /// 图形命中测试自检。
    ///
    /// 验的是"图形走精确命中、自由笔迹走中心线距离"这条分岔有没有走对。
    /// 关键在于：**图形画的是描边轮廓，中间是空的**——用"点到中心线的距离"
    /// 去判定，会把"点在矩形正中央"也当成命中，那是错的。
    /// </summary>

    /// <summary>
    /// 剪贴板**对象通道**自检（--clipboardtest）。
    ///
    /// 验的是"复制一段板书 → 粘到别处 → 还是可编辑对象"这条链，分四段：
    ///   ① 写进去的对象字节读回来**逐字段一致**（点数 / 粗细 / 颜色 / 变换 / 擦除区间 /
    ///      图像像素），差一个字段就是"粘回来少了一块"；
    ///   ② 身份必须**重新发**（Id 归零）：文件里的 Id 是原对象的，直接插进同一个文档
    ///      会和原件撞号，撤销 / 多选就会指错对象；
    ///   ③ 同一次复制里还夹着一张**图**（Word / PPT / 微信粘得到），尺寸 = 选区包围盒
    ///      两边各留 4 逻辑像素，背景**全透明**（粘到别处不该带我们的白底）；
    ///   ④ 粘贴是**智能**的：有对象格式就粘对象（落在原件旁边 24px、自动选中、一步撤销），
    ///      只剩一张图才退回"当图粘"——两条分支都要真的走一遍。
    ///
    /// **这个用例会覆盖系统剪贴板**（和 --capturetest 一样）：跑之前先存好要粘的东西。
    /// 剪贴板被别的程序占着时会明确报出来并跳过，那是环境问题，不是 bug。
    /// </summary>
    private void ClipboardTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 剪贴板对象通道自检（复制 → 粘回来仍是对象）===");
        Console.WriteLine("  注意：本用例会覆盖系统剪贴板（跑之前先存好要粘的东西）");

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-32} {detail}");
        }

        // 逐字段比对：任何一处不同都回报"差在哪"，不靠肉眼看数字。
        static bool SameStroke(Stroke a, Stroke b, out string why)
        {
            why = "";
            if (a.Tool != b.Tool) { why = "工具不同"; return false; }
            if (a.Kind != b.Kind) { why = "类型不同"; return false; }
            if (a.Width != b.Width) { why = $"粗细 {a.Width} → {b.Width}"; return false; }
            if (a.Color.R != b.Color.R || a.Color.G != b.Color.G
                || a.Color.B != b.Color.B || a.Color.A != b.Color.A)
            { why = $"颜色 {a.Color} → {b.Color}"; return false; }
            if (!a.Transform.Equals(b.Transform)) { why = "变换不同"; return false; }
            if (a.IsImage != b.IsImage) { why = "一个像是一个不是"; return false; }
            if (a.IsImage)
            {
                if (a.Image.Width != b.Image.Width || a.Image.Height != b.Image.Height)
                { why = $"图 {a.Image.Width}×{a.Image.Height} → {b.Image.Width}×{b.Image.Height}"; return false; }
                if (a.Image.Bgra.Length != b.Image.Bgra.Length) { why = "图像字节数不同"; return false; }
                for (int i = 0; i < a.Image.Bgra.Length; i++)
                    if (a.Image.Bgra[i] != b.Image.Bgra[i]) { why = $"图像第 {i} 个字节"; return false; }
            }
            if (a.Points.Count != b.Points.Count)
            { why = $"点数 {a.Points.Count} → {b.Points.Count}"; return false; }
            for (int i = 0; i < a.Points.Count; i++)
            {
                var p = a.Points[i]; var q = b.Points[i];
                // 时间戳是"绝对量 + float 偏移"，会有浮点截断，给 0.05ms 容差（同存档自检）。
                if (p.X != q.X || p.Y != q.Y || p.P != q.P || Math.Abs(p.T - q.T) > 0.05)
                { why = $"第 {i} 个点"; return false; }
            }
            if (a.Erased.Count != b.Erased.Count)
            { why = $"擦除区间 {a.Erased.Count} 段 → {b.Erased.Count} 段"; return false; }
            for (int i = 0; i < a.Erased.Count; i++)
                if (a.Erased[i] != b.Erased[i]) { why = $"第 {i} 段擦除区间"; return false; }
            return true;
        }

        float cx = _virtualX + _virtualW * 0.5f, cy = _virtualY + _virtualH * 0.5f;

        // --- 0. 没选中时不该动剪贴板 -------------------------------------------
        Doc.Clear();
        Doc.ClearHistory();
        Check("没选中任何东西 → 不写剪贴板", !CopySelectionToClipboard(),
              "返回 false，剪贴板里原来的东西不动");

        // --- 1. 造三条要复制的东西 ---------------------------------------------
        var plain = new Stroke
        {
            Tool = Tool.Pen, Color = new Color4(0.1f, 0.35f, 0.95f, 1f), Width = 7.5f,
        };
        for (int i = 0; i <= 40; i++) plain.AddPoint(cx - 320 + i * 8, cy - 60, 0.9f, 1000 + i * 8);

        var turned = new Stroke
        {
            Tool = Tool.Pen, Color = new Color4(1f, 0f, 1f, 1f), Width = 12f,
            // 变换要在 AddStroke **之前**设好（空间网格按添加时的包围盒索引，见像素橡皮自检）
            Transform = Matrix3x2.CreateRotation(0.37f)
                      * Matrix3x2.CreateScale(1.3f, 0.7f)
                      * Matrix3x2.CreateTranslation(cx - 160, cy + 120),
        };
        for (int i = 0; i <= 60; i++) turned.AddPoint(i * 6, 40, 0.7f, 2000 + i * 4);
        turned.AddErased(12f, 20f);                 // 假装被像素橡皮擦掉两段
        turned.AddErased(30.5f, 33f);

        Doc.AddStroke(plain);
        Doc.AddStroke(turned);
        var picture = Doc.AddImage(MakeTestImage(48, 32), cx + 120, cy + 60, 1f);

        Doc.SelectOnly(new[] { plain, turned, picture });
        var expect = new[] { plain, turned, picture };
        var box = EditRegion.Of(expect);

        // --- 2. 复制 → 读回对象 ------------------------------------------------
        bool copied = CopySelectionToClipboard();
        if (!copied)
        {
            Console.WriteLine("  环境：剪贴板被别的程序占着 → SKIP: 剪贴板相关的几项跳过"
                            + "（关掉占用剪贴板的程序再跑）");
            Console.WriteLine($"  合计：通过 {pass}，失败 {fail}（剪贴板相关未验）");
            _quit = true;
            return;
        }

        bool gotObjects = ClipboardInk.TryGetObjects(out var back);
        Check("读回来的是**对象**（不是图）", gotObjects && back.Count == expect.Length,
              gotObjects ? $"{back.Count} 个对象（期望 {expect.Length}）" : "读不到我们的对象格式，只剩图了");

        bool same = gotObjects && back.Count == expect.Length;
        string diff = "";
        if (same)
            for (int i = 0; i < expect.Length; i++)
                if (!SameStroke(expect[i], back[i], out diff))
                { same = false; diff = $"第 {i} 个对象：{diff}"; break; }
        Check("逐字段一致（含变换 / 擦除区间 / 图像像素）",
              same,
              same ? $"3 个对象全对上（擦除区间 {turned.Erased.Count} 段、图 48×32 逐字节）" : diff);

        bool idsCleared = gotObjects && back.Count > 0;
        if (idsCleared)
            foreach (var s in back) if (s.Id != 0) idsCleared = false;
        Check("身份重新发（Id 归零）", idsCleared,
              idsCleared ? "读回来的都是 0，粘进文档时由文档发新号"
                         : $"还带着原 Id：{string.Join(",", back.ConvertAll(s => s.Id))}");

        // --- 3. 同一份剪贴板里那张图（给外部程序的兜底）-------------------------
        // 期望尺寸用**和复制那条路完全一样的算式**（先 Inflate 再相减），
        // 换成"宽度 + 两边留白"会和它在浮点上差一丢丢，跨整数边界就成了假失败。
        float margin = 4f * DpiScale;
        var boxIn = box.Inflate(margin);
        int expW = Math.Max(1, (int)MathF.Ceiling(boxIn.MaxX - boxIn.MinX));
        int expH = Math.Max(1, (int)MathF.Ceiling(boxIn.MaxY - boxIn.MinY));
        bool gotImg = ClipboardImage.TryGetImage(out var dib, out int bw, out int bh, out _);
        Check("同一份剪贴板里还有一张图", gotImg && bw == expW && bh == expH,
              gotImg ? $"{bw}×{bh}，期望 {expW}×{expH}"
                     : "没读到 CF_DIB（外部程序粘不到了）");

        if (gotImg && bw > 0 && bh > 0)
        {
            // 双格式合同：CF_DIB 合成到白底不透明（微信/QQ/画图不再黑底），
            // 同时写入 "PNG" 让支持透明的软件拿到真透明底。
            int corner = 3;                                  // 左上角那个像素的 alpha
            int opaque = 0;
            for (int i = 3; i < dib.Length; i += 4) if (dib[i] > 8) opaque++;
            uint pngFmt = Native.RegisterClipboardFormat("PNG");
            bool hasPng = pngFmt != 0 && Native.IsClipboardFormatAvailable(pngFmt);
            Check("CF_DIB 背景白底不透明、内容非空，且同时写入 PNG 透明格式",
                  dib[corner] == 255 && dib[0] >= 250 && dib[1] >= 250 && dib[2] >= 250
                  && opaque > 100 && hasPng,
                  $"左上角 BGRA = ({dib[0]},{dib[1]},{dib[2]},{dib[3]})，"
                  + $"不透明像素 {opaque} 个，PNG 格式 = {hasPng}");
        }

        // --- 4. 智能粘贴：有对象 → 粘成对象 ------------------------------------
        Doc.Clear();
        Doc.ClearHistory();
        int undos0 = Doc.UndoDepth;
        bool pasted = PasteFromClipboard();
        bool asObjects = pasted && Doc.Strokes.Count == expect.Length
                      && Doc.Selected.Count == expect.Length;
        Check("粘贴：有对象格式就粘成**对象**（不是一张图）", asObjects,
              asObjects ? $"{Doc.Strokes.Count} 个对象、全选中"
                        : $"对象数 {Doc.Strokes.Count}、选中 {Doc.Selected.Count}（期望 3 / 3）");

        var vp = ViewportCanvas;
        float m = CaptureMarginLogical * DpiScale;
        var pastedBox = EditRegion.Of(Doc.Strokes);
        // 2026-11-03：粘贴不再是"永远落到视口左上角"——复制后接着粘，落在**原件旁边 24px**
        // （和 Ctrl+D 同一个手感）。只有剪贴板不是刚复制的那批（被别的程序换过 / 另一实例）
        // 才退回左上角。这条验的是前者。
        Check("粘贴：落在原件旁边 24px（复制后接力）",
              Math.Abs(pastedBox.MinX - (box.MinX + 24f)) < 0.6f
              && Math.Abs(pastedBox.MinY - (box.MinY + 24f)) < 0.6f,
              $"落在 ({pastedBox.MinX:F0},{pastedBox.MinY:F0})，期望 ({box.MinX + 24f:F0},{box.MinY + 24f:F0})");

        bool newIds = Doc.Strokes.Count > 0;
        foreach (var s in Doc.Strokes) if (s.Id == 0) newIds = false;
        Check("粘进来的对象拿到了新身份", newIds,
              newIds ? $"Id {Doc.Strokes[0].Id}…（不是 0，也不和原件相等）" : "有对象的 Id 还是 0");

        bool erasedKept = Doc.Strokes.Count == 3;
        if (erasedKept)
        {
            var backTurned = Doc.Strokes.Find(s => s.Erased.Count > 0);
            erasedKept = backTurned != null && backTurned.Erased.Count == turned.Erased.Count;
        }
        Check("粘回来的笔迹还带着擦除区间（擦掉的墨不会画回来）", erasedKept,
              erasedKept ? $"区间 {Doc.Strokes.Find(s => s.Erased.Count > 0).Erased.Count} 段"
                         : "区间丢了");

        Doc.Undo();
        Check("粘贴算一步撤销（3 个对象一起回去）",
              Doc.Strokes.Count == 0 && Doc.UndoDepth == undos0,
              $"撤销后对象 {Doc.Strokes.Count}，撤销栈回到 {Doc.UndoDepth}");

        // --- 4.5 翻到别处再粘：落在当前屏，不把人拽回原件（2026-11-03）-------------
        {
            float camWas = ViewOffsetY;
            ViewOffsetY = camWas + (ViewportCanvas.MaxY - ViewportCanvas.MinY) + 600f;
            var vpFar = ViewportCanvas;
            Doc.Clear();
            Doc.ClearHistory();
            bool pastedFar = PasteFromClipboard();
            var farBox = EditRegion.Of(Doc.Strokes);
            bool inFarView = pastedFar && Doc.Strokes.Count == expect.Length
                          && farBox.MinY >= vpFar.MinY - 0.5f && farBox.MaxY <= vpFar.MaxY + 0.5f;
            Check("翻到下一屏再粘贴：落在当前屏内（不拽回原件）", inFarView,
                  $"落在 y {farBox.MinY:F0}..{farBox.MaxY:F0}，当前屏 {vpFar.MinY:F0}..{vpFar.MaxY:F0}");
            Doc.Clear();
            Doc.ClearHistory();
            ViewOffsetY = camWas;
        }

        // --- 5. 只有图（没有对象格式）→ 退回"当图粘" ---------------------------
        var little = MakeTestImage(64, 48);
        bool wroteImg = ClipboardImage.SetImage(little.Bgra, little.Width, little.Height);
        Check("准备：把剪贴板换成一张纯图（对象格式没了）", wroteImg,
              wroteImg ? "写进去 64×48" : "写不进去（被别的程序占着？）");
        if (wroteImg)
        {
            bool hadObjects = ClipboardInk.TryGetObjects(out _);
            Check("这时候剪贴板里确实没有对象了", !hadObjects,
                  hadObjects ? "居然还读得到对象" : "只剩 CF_DIB");

            Doc.Clear();
            Doc.ClearHistory();
            bool pasted2 = PasteFromClipboard();
            bool asImage = pasted2 && Doc.Strokes.Count == 1 && Doc.Strokes[0].IsImage
                        && Doc.Strokes[0].Image.Width == 64 && Doc.Strokes[0].Image.Height == 48;
            Check("只有图时退回当图粘（老行为不变）", asImage,
                  asImage ? "粘成一个 64×48 的图像对象、自动选中"
                          : $"对象数 {Doc.Strokes.Count}，"
                            + (Doc.Strokes.Count > 0 ? $"Kind={Doc.Strokes[0].Kind}" : "什么都没有"));

            int diff2 = -1;
            if (asImage)
            {
                diff2 = 0;
                var got = Doc.Strokes[0].Image.Bgra;
                for (int i = 0; i < got.Length; i++) if (got[i] != little.Bgra[i]) diff2++;
            }
            Check("粘回来的图逐字节一致", diff2 == 0,
                  diff2 < 0 ? "上一条没过，这条没验" : $"差异 {diff2} 字节");
        }

        Doc.Clear();
        Console.WriteLine("  剪贴板里现在留着自检那张 64×48 的图（退出不会恢复你原来的内容）");
        Console.WriteLine($"  合计：通过 {pass}，失败 {fail}");
        Console.WriteLine(fail == 0 ? "PASS" : "FAIL");
        _quit = true;
    }

    /// <summary>
    /// 套索自检（--lassotest）。判据全是能算出来的数，不看屏幕。
    ///
    /// 七条：
    ///   ① `Ctrl+Alt+9` 真的在切方式（默认矩形）；
    ///   ② **80% 边界**：代表点 79% 在圈里 → 不选，81% → 选（WPF 的 _percentIntersectForInk）；
    ///   ③ **贴边＝无限延伸**：同一条半个身子在屏幕外的长笔迹，圈贴左边 → 选中；
    ///      圈不贴边（只有可见的那一小段在圈里）→ 不选。这一对**必须成对验**，
    ///      只验"贴边选中"看不出延伸是不是把什么都选进来了；
    ///   ④ **图形按轮廓判**：矩形只差右下角没圈住（4/5 轮廓点）→ 选；
    ///      再少一个角（3/5）→ 不选。用"两个端点"当代表点的话前者会漏选；
    ///   ⑤ **图像按四个角判**：四角全在圈里 → 选；少一个角（3/4 = 75%）→ 不选；
    ///   ⑥ **被擦掉的那一段不算墨**：圈住一条笔迹"被擦掉的那半截"，不该选中它；
    ///   ⑦ 引擎那条路（按下→拖→松手）真的会用这条判据；路径太短＝单击空白＝取消选中。
    /// </summary>

}
