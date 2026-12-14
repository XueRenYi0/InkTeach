// [职责] 桌面定格自检：进入/退出、墨迹保留、切回选择、文档/白板/穿透自动退出。
// [测试] --freezetest

using System;
using System.IO;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    internal void FreezeTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 桌面定格自检（--freezetest） ===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-38}{(ok ? "PASS" : "FAIL")}  {detail}");
        }

        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-freezetest-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        string oldRoot = DocStore.RootOverride;
        DocStore.RootOverride = Path.Combine(dir, "docstore");
        try
        {
            if (DocView.IsOpen) CloseDocument();
            if (BoardOn) SetBoardFromUi(false);
            if (PassThrough) SetPassThroughFromUi(false);
            Doc.ResetToSinglePage();
            Doc.ClearHistory();
            Tool = Tool.Pen;

            ToggleFreezeFromUi();
            Check("① 进入定格", FreezeOn && FreezeBgra != null && FreezeW > 0 && FreezeH > 0,
                  $"{FreezeW}x{FreezeH}");
            Check("② 定格时不穿透", !PassThrough, $"PassThrough={PassThrough}");

            int before = Doc.Strokes.Count;
            Doc.AddStroke(PdfTestPen(240, 240, new Color4(1f, 0f, 0f, 1f)));
            RenderAll();                       // 走“冻结图 + 直画笔迹”那条渲染路
            Check("③ 定格中可落笔", Doc.Strokes.Count == before + 1, $"{Doc.Strokes.Count} 个对象");

            // 留一张实拍图给人工核对（冻结背景 + 红色笔迹 + 工具条）。
            string shotPath = Path.Combine(Environment.CurrentDirectory, "reports", "freeze-test.png");
            try
            {
                Native.DwmFlush();
                System.Threading.Thread.Sleep(250);
                var vs = VirtualScreen;
                int sw = (int)MathF.Round(vs.MaxX - vs.MinX);
                int sh = (int)MathF.Round(vs.MaxY - vs.MinY);
                var shot = ScreenCapture.Grab((int)MathF.Round(vs.MinX), (int)MathF.Round(vs.MinY), sw, sh);
                var png = shot == null ? null : PngWriter.EncodeBgraPremultiplied(shot, sw, sh);
                if (png != null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(shotPath) ?? ".");
                    File.WriteAllBytes(shotPath, png);
                }
                Check("③b 定格画面截图", png != null, png == null ? "抓屏失败" : shotPath);
            }
            catch (Exception ex) { Check("③b 定格画面截图", false, ex.Message); }

            ToggleFreezeFromUi();
            Check("④ 取消定格并释放整屏图", !FreezeOn && FreezeBgra == null,
                  $"FreezeOn={FreezeOn}");
            Check("⑤ 墨迹保留", Doc.Strokes.Count == before + 1, $"{Doc.Strokes.Count} 个对象");
            Check("⑥ 取消后切回选择", Tool == Tool.Marquee, Tool.ToString());

            ToggleFreezeFromUi();
            Check("⑦ 可再次进入", FreezeOn, $"FreezeOn={FreezeOn}");
            SetBoardFromUi(true);
            Check("⑧ 开白板自动退定格", !FreezeOn && BoardOn, $"Freeze={FreezeOn} Board={BoardOn}");
            SetBoardFromUi(false);

            ToggleFreezeFromUi();
            SetPassThroughFromUi(true);
            Check("⑨ 进穿透自动退定格", !FreezeOn && PassThrough, $"Freeze={FreezeOn} Pass={PassThrough}");
            SetPassThroughFromUi(false);

            string src = Path.Combine(dir, "freeze-source.pdf");
            MakePdfExportSample(src);
            string err = OpenPdfDocument(src);
            Check("⑩ 测试文档已打开", err == null && DocView.IsOpen, err ?? $"{DocView.Count} 页");
            ToggleFreezeFromUi();
            Check("⑪ 文档中拒绝定格", !FreezeOn && DocView.IsOpen, $"Freeze={FreezeOn}");
            if (DocView.IsOpen) CloseDocument();
        }
        catch (Exception ex)
        {
            Check("专项异常收口", false, ex.Message);
        }
        finally
        {
            if (FreezeOn) ExitFreeze(toSelect: false);
            if (DocView.IsOpen) CloseDocument();
            if (BoardOn) SetBoardFromUi(false);
            if (PassThrough) SetPassThroughFromUi(false);
            Doc.ResetToSinglePage();
            Doc.ClearHistory();
            DocStore.RootOverride = oldRoot;
            try { Directory.Delete(dir, recursive: true); } catch { /* 清理失败不影响判据 */ }
        }

        Console.WriteLine($"  合计：{pass} 通过，{fail} 失败");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }
}
