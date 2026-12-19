// [职责] 内存回收周期自检（--memreclaimtest）：空桌面→白板→展台→文档→回收前后 MB 对比。
// [测试] --memreclaimtest

#if INCLUDE_SELFTESTS
using System.Diagnostics;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// `--memreclaimtest`：演练完整重场景周期并打印各阶段真实内存（MB），验证
/// 展台相册压实可恢复、低延迟档退出、空桌面分块归零、回收后工作集/私有内存回落。
/// </summary>
internal static class MemReclaimTest
{
    private const int SnapW = 1440, SnapH = 1080;

    public static bool Run(App app)
    {
        Console.WriteLine();
        Console.WriteLine("=== 内存回收周期自检（--memreclaimtest）===");

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}  {name,-32} {detail}");
        }

        var baseMem = default((double ws, double priv));
        var boardMem = default((double ws, double priv));
        var camPeak = default((double ws, double priv));
        var docPeak = default((double ws, double priv));
        var preReclaim = default((double ws, double priv));
        var postReclaim = default((double ws, double priv));

        string dir = TempRoot.Combine("inkteach-memreclaim-test");
        try { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); }
        catch { /* 清理旧临时目录失败不影响本次测量 */ }
        System.IO.Directory.CreateDirectory(dir);
        string tmpPdf = System.IO.Path.Combine(dir, "memreclaim-3p.pdf");

        bool okAll = false;
        try
        {
            baseMem = StageEmptyDesktop(app, dir);
            boardMem = StageBoard(app);
            camPeak = StageDocCamPeak(app);
            docPeak = StageDocument(app, dir, tmpPdf);
            (preReclaim, postReclaim) = StageReclaim(app);

            double peakWs = Math.Max(Math.Max(Math.Max(baseMem.ws, boardMem.ws), Math.Max(camPeak.ws, docPeak.ws)),
                                     Math.Max(preReclaim.ws, postReclaim.ws));
            double peakPriv = Math.Max(Math.Max(Math.Max(baseMem.priv, boardMem.priv), Math.Max(camPeak.priv, docPeak.priv)),
                                       Math.Max(preReclaim.priv, postReclaim.priv));

            PrintMemoryTable(peakWs, peakPriv, baseMem, boardMem, camPeak, docPeak, preReclaim, postReclaim);
            VerifyAssertions(app, peakWs, peakPriv, postReclaim, Check);

            okAll = fail == 0 && pass == 5;
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL：内存回收周期自检异常：" + ex);
        }
        finally
        {
            try { app.DocCam.ClearSnapshots(); } catch { /* 清理失败不影响自检结论 */ }
            try { if (app.DocView.IsOpen) app.CloseDocument(enterPassThrough: true); } catch { /* 清理失败不影响自检结论 */ }
            try { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); }
            catch { /* 临时目录清理失败不影响自检结论 */ }
        }

        if (okAll)
        {
            Console.WriteLine($"PASS：内存回收周期自检通过（{pass}/5）");
        }
        else
        {
            Console.WriteLine($"FAIL：内存回收周期自检未通过（{pass}/5，失败 {fail} 项）");
        }
        return okAll;
    }

    // ---- 1. 空桌面基线 ----
    private static (double ws, double priv) StageEmptyDesktop(App app, string dir)
    {
        if (app.DocView.IsOpen) app.CloseDocument(enterPassThrough: false);
        if (app.DocCam.Active) app.DocCam.Close(app, restorePage: false);
        if (app.BoardOn) app.SetBoardFromUi(false);
        app.Doc.Clear();
        app.Doc.ClearHistory();
        app.SetPassThrough(true);
        app.SettleFrames(120);
        return SampleMem();
    }

    // ---- 2. 白板 + 40 笔（每笔 30 点）----
    private static (double ws, double priv) StageBoard(App app)
    {
        app.SetBoardFromUi(true);
        for (int i = 0; i < 40; i++)
        {
            var s = new Stroke
            {
                Tool = Tool.Pen,
                Kind = StrokeKind.Freehand,
                Color = new Color4(0f, 0f, 0f, 1f),
                Width = 4f,
            };
            float x0 = 200f + (i % 8) * 180f;
            float y0 = 120f + (i / 8) * 150f;
            for (int j = 0; j < 30; j++)
                s.AddPoint(x0 + j * 5f, y0 + (j % 2 == 0 ? 0f : 25f), 1f, j * 8.0);
            app.Doc.AddStroke(s);
        }
        app.SettleFrames(150);
        return SampleMem();
    }

    // ---- 3. 展台 6 张 1440×1080 快照 + 1920×1080 实时帧缓冲 → 关展台 ----
    private static (double ws, double priv) StageDocCamPeak(App app)
    {
        app.DocCam.EnterForTest();
        app.DocCam.ClearSnapshots();
        app.DocCam.LiveRawBgra = new byte[1920 * 1080 * 4];
        app.DocCam.LiveW = 1920;
        app.DocCam.LiveH = 1080;
        for (int k = 0; k < 6; k++)
        {
            var bgra = new byte[SnapW * SnapH * 4];
            for (int y = 0; y < SnapH; y++)
            {
                int row = y * SnapW * 4;
                byte gy = (byte)(y * 255 / (SnapH - 1));
                for (int x = 0; x < SnapW; x++)
                {
                    int p = row + x * 4;
                    bgra[p] = (byte)(x * 255 / (SnapW - 1));
                    bgra[p + 1] = gy;
                    bgra[p + 2] = (byte)((x + y) * 255 / (SnapW + SnapH - 2));
                    bgra[p + 3] = 255;
                }
            }
            app.DocCam.Snapshots.Add(new DocCamSnapshot
            {
                Id = 101 + k,
                Title = $"memreclaim #{k + 1}",
                Width = SnapW,
                Height = SnapH,
                Bgra = bgra,
            });
        }
        var peak = SampleMem();
        app.DocCam.Close(app, restorePage: false);
        return peak;
    }

    // ---- 4. 打开 3 页 PDF 渲染并翻页 → 关文档（缺 pdfium 用 3 张临时图兜底）----
    private static (double ws, double priv) StageDocument(App app, string dir, string tmpPdf)
    {
        App.WriteTestPdf(tmpPdf);
        string openErr = null;
        bool usedPdf = false;
        if (Pdfium.EnsureLoaded(out _))
        {
            openErr = app.OpenDocuments(new[] { tmpPdf });
            usedPdf = openErr == null;
        }
        if (!usedPdf)
        {
            if (openErr != null)
                Console.WriteLine($"  [info] PDF 打开失败（{openErr}），改用 3 张 1920×1080 临时图兜底");
            else
                Console.WriteLine("  [info] 本机缺 pdfium.dll，改用 3 张 1920×1080 临时图兜底");
            if (app.DocView.IsOpen) app.CloseDocument(enterPassThrough: false);
            var big = new byte[1920 * 1080 * 4];
            for (int i = 0; i < big.Length; i += 4)
            {
                byte v = (byte)((i >> 2) & 255);
                big[i] = v;
                big[i + 1] = (byte)(v * 3);
                big[i + 2] = (byte)(255 - v);
                big[i + 3] = 255;
            }
            var imgs = new string[3];
            for (int k = 0; k < 3; k++)
            {
                string img = System.IO.Path.Combine(dir, $"memreclaim-{k}.bmp");
                ScreenProbe.SaveBuffer(img, big, 1920, 1080);
                imgs[k] = img;
            }
            openErr = app.OpenDocuments(imgs);
        }
        Console.WriteLine($"  [info] 文档来源：{(usedPdf ? "PDFium 3 页" : "3 张 1920×1080 图片兜底")}；打开结果：{openErr ?? "成功"}");

        app.SettleFrames(250);
        if (app.DocView.IsOpen && app.DocView.Count > 1) app.FlipPageFromUi(true);
        app.SettleFrames(250);
        if (app.DocView.IsOpen && app.DocView.Count > 2) app.FlipPageFromUi(true);
        app.SettleFrames(300);
        var peak = SampleMem();
        app.CloseDocument(enterPassThrough: true);
        return peak;
    }

    // ---- 5. 退白板回空桌面穿透 → 回收前 vs RunPostModeReclaim 回收后 ----
    private static ((double ws, double priv) pre, (double ws, double priv) post) StageReclaim(App app)
    {
        app.SetBoardFromUi(false);
        app.Doc.Clear();
        app.Doc.ClearHistory();
        app.SetPassThrough(true);
        app.SettleFrames(80);
        var pre = SampleMem();

        // 模拟"刚停笔、低延迟档仍开着"：修复后回收路径必须自己退出它并完成 GC。
        GcLatency.Enter();
        app.RunPostModeReclaim(forceForTest: true);
        app.SettleFrames(80);
        return (pre, SampleMem());
    }

    private static void PrintMemoryTable(double peakWs, double peakPriv,
        (double ws, double priv) baseMem, (double ws, double priv) boardMem,
        (double ws, double priv) camPeak, (double ws, double priv) docPeak,
        (double ws, double priv) preReclaim, (double ws, double priv) postReclaim)
    {
        Console.WriteLine();
        Console.WriteLine("  阶段          WorkingSet(MB)  PrivateBytes(MB)  WS较峰值降(MB)  WS降幅    私有较峰值降(MB)  私有降幅");
        void Row(string stage, (double ws, double priv) m)
        {
            double dWs = peakWs - m.ws;
            double pWs = peakWs > 0 ? dWs / peakWs * 100 : 0;
            double dPriv = peakPriv - m.priv;
            double pPriv = peakPriv > 0 ? dPriv / peakPriv * 100 : 0;
            Console.WriteLine($"  {stage,-12}  {m.ws,14:F1}  {m.priv,16:F1}  {dWs,14:F1}  {pWs,6:F1}%  {dPriv,16:F1}  {pPriv,6:F1}%");
        }
        Row("空桌面基线", baseMem);
        Row("白板+40笔", boardMem);
        Row("展台峰值", camPeak);
        Row("文档峰值", docPeak);
        Row("回收前", preReclaim);
        Row("回收后", postReclaim);
        Console.WriteLine($"  （峰值：WS={peakWs:F1}MB，PrivateBytes={peakPriv:F1}MB）");
        Console.WriteLine();
    }

    // ---- 断言 5 项 ----
    private static void VerifyAssertions(App app, double peakWs, double peakPriv,
        (double ws, double priv) postReclaim, Action<string, bool, string> check)
    {
        bool compacted = app.DocCam.Snapshots.Count == 6;
        foreach (var s in app.DocCam.Snapshots)
            if (s == null || s.Bgra != null || !s.HasImage) compacted = false;
        var firstSnap = app.DocCam.Snapshots.Count > 0 ? app.DocCam.Snapshots[0] : null;
        var restored = firstSnap?.EnsureBgra();
        bool restoreOk = restored != null && restored.Length == SnapW * SnapH * 4;
        check("展台 6 张已压实且可恢复", compacted && restoreOk,
              $"count={app.DocCam.Snapshots.Count} compact={compacted} restored={(restored?.Length ?? 0)}B");

        check("书写低延迟档已退出", !GcLatency.On, GcLatency.Describe());

        int tiles = 0;
        foreach (var w in app._windows) tiles += w.LiveTileCount;
        check("空桌面分块数为 0", tiles == 0, $"分块={tiles}（{app._windows.Count} 窗口）");

        check("回收后 WS < 峰值×0.75", postReclaim.ws < peakWs * 0.75,
              $"post={postReclaim.ws:F1}MB peak={peakWs:F1}MB ratio={(peakWs > 0 ? postReclaim.ws / peakWs : 1):F2}");
        check("回收后私有 < 峰值", postReclaim.priv < peakPriv,
              $"post={postReclaim.priv:F1}MB peak={peakPriv:F1}MB");
    }

    private static (double ws, double priv) SampleMem()
    {
        using var p = Process.GetCurrentProcess();
        p.Refresh();
        return (p.WorkingSet64 / 1048576.0, p.PrivateMemorySize64 / 1048576.0);
    }
}
#endif
