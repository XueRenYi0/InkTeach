// [职责] 定格自检：桌面/文档/白板都能冻结、墨迹保留、切回选择、翻页/穿透自动退出。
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
        Console.WriteLine("=== 定格自检（--freezetest） ===");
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

            FreezeDesktopChecks(Check);
            FreezeModeChecks(Check, dir);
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

    private void FreezeDesktopChecks(Action<string, bool, string> check)
    {
        ToggleFreezeFromUi();
        check("① 桌面进入定格", FreezeOn && FreezeBgra != null && FreezeW > 0 && FreezeH > 0,
              $"{FreezeW}x{FreezeH}");
        check("② 定格时不穿透", !PassThrough, $"PassThrough={PassThrough}");

        int before = Doc.Strokes.Count;
        Doc.AddStroke(PdfTestPen(240, 240, new Color4(1f, 0f, 0f, 1f)));
        RenderAll();                       // 冻结图 + 笔迹走的真实渲染路
        check("③ 定格中可落笔", Doc.Strokes.Count == before + 1, $"{Doc.Strokes.Count} 个对象");
        SaveFreezeShot("freeze-test.png");

        ToggleFreezeFromUi();
        check("④ 取消定格并释放整屏图", !FreezeOn && FreezeBgra == null, $"FreezeOn={FreezeOn}");
        check("⑤ 墨迹保留", Doc.Strokes.Count == before + 1, $"{Doc.Strokes.Count} 个对象");
        check("⑥ 取消后切回选择", Tool == Tool.Marquee, Tool.ToString());
    }

    private void FreezeModeChecks(Action<string, bool, string> check, string dir)
    {
        // 开白板会先退出定格（模式切换），但白板本身也能再进定格。
        ToggleFreezeFromUi();
        check("⑦ 可再次进入", FreezeOn, $"FreezeOn={FreezeOn}");
        SetBoardFromUi(true);
        check("⑧ 开白板自动退定格", !FreezeOn && BoardOn, $"Freeze={FreezeOn} Board={BoardOn}");
        SetBoardFromUi(false);

        SetBoardFromUi(true);
        ToggleFreezeFromUi();
        check("⑧b 白板模式也能定格", FreezeOn && FreezeBgra != null, $"Freeze={FreezeOn}");
        SaveFreezeShot("freeze-board.png");
        if (FreezeOn) ToggleFreezeFromUi();
        check("⑧c 白板定格退出后板还在", BoardOn && !FreezeOn, $"Board={BoardOn}");
        SetBoardFromUi(false);

        ToggleFreezeFromUi();
        SetPassThroughFromUi(true);
        check("⑨ 进穿透自动退定格", !FreezeOn && PassThrough, $"Freeze={FreezeOn} Pass={PassThrough}");
        SetPassThroughFromUi(false);

        string src = Path.Combine(dir, "freeze-source.pdf");
        MakePdfExportSample(src);
        string err = OpenPdfDocument(src);
        check("⑩ 测试文档已打开", err == null && DocView.IsOpen, err ?? $"{DocView.Count} 页");
        // 页位图是后台线程渲的：等它落位再定格，否则抓到的是浅灰占位。
        System.Threading.Thread.Sleep(800);
        RenderAll();
        ToggleFreezeFromUi();
        check("⑪ 文档模式也能定格", FreezeOn && FreezeBgra != null, $"Freeze={FreezeOn}");
        SaveFreezeShot("freeze-doc.png");
        if (FreezeOn) FlipPageFromUi(true);
        check("⑫ 文档翻页自动退定格", DocView.IsOpen && !FreezeOn,
              $"Doc={DocView.IsOpen} Freeze={FreezeOn}");
        if (DocView.IsOpen) CloseDocument();
    }

    /// <summary>留一张实拍图给人工核对（冻结背景 + 当前墨迹 + 工具条）。</summary>
    private void SaveFreezeShot(string file)
    {
        try
        {
            Native.DwmFlush();
            System.Threading.Thread.Sleep(250);
            var vs = VirtualScreen;
            int sw = (int)MathF.Round(vs.MaxX - vs.MinX);
            int sh = (int)MathF.Round(vs.MaxY - vs.MinY);
            var shot = ScreenCapture.Grab((int)MathF.Round(vs.MinX), (int)MathF.Round(vs.MinY), sw, sh);
            var png = shot == null ? null : PngWriter.EncodeBgraPremultiplied(shot, sw, sh);
            if (png == null) return;
            var path = Path.Combine(Environment.CurrentDirectory, "reports", file);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllBytes(path, png);
        }
        catch { /* 截图失败不影响判据 */ }
    }
}
