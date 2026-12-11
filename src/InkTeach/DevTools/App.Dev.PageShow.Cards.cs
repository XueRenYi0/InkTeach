// [职责] 界面出图的"属性卡片"专用开关（--card / --hlcard / --lasercard / --textcard / --erasercard / --selectcard / --capturecard）。
// [测试] --panelshow

using System;
using InkEngine;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 设计验收用的卡片出图开关。产品里**没有这些入口**——正常路径是"点两下工具格"。
    /// 从 PageShow 拆出来，避免 PageShow 单文件超过 800 行。
    /// </summary>
    private void ShowCardForDev(string[] cli, InkUi.FullUi ui)
    {
        // --card：把「笔」的属性卡片打开（2026-12-09 设计验收用）。
        if (cli.Contains("--card"))
        {
            Host.Commands.SetTool(Tool.Pen);
            ui.SelectBandCellForTest(3);
            if (cli.Contains("--picker")) ui.OpenCardPickerForTest(7);
            else ui.OpenBandCardForTest();
            SettleFrames(400);   // 等旧色带（SelectBandCellForTest 张开的）收干净
        }
        // --hlcard：把「荧光笔」的属性卡片打开（2026-12-09 阶段 2 出图用）。
        if (cli.Contains("--hlcard"))
        {
            Host.Commands.SetTool(Tool.Highlighter);
            ui.SelectBandCellForTest(4);
            ui.OpenBandCardForTest();
            SettleFrames(400);
        }
        // --lasercard：把「激光」的属性卡片打开（阶段 2 出图用）。
        if (cli.Contains("--lasercard"))
        {
            Host.Commands.SetTool(Tool.Laser);
            ui.SelectBandCellForTest(5);
            ui.OpenBandCardForTest();
            SettleFrames(400);
        }
        // --textcard：把「文本」的属性卡片打开（8 色 + 5 档字号）。
        if (cli.Contains("--textcard"))
        {
            Host.Commands.SetTool(Tool.Text);
            ui.SelectBandCellForTest(7);
            ui.OpenBandCardForTest();
            SettleFrames(400);
        }
        // --erasercard：把「橡皮」的属性卡片打开（类型 2 段 + 5 档大小）。
        if (cli.Contains("--erasercard"))
        {
            Host.Commands.SetTool(Tool.PixelEraser);
            ui.SelectBandCellForTest(6);
            ui.OpenBandCardForTest();
            SettleFrames(400);
        }
        // --selectcard：把「选择」的属性卡片打开（模式 2 段 + 动作 3 个）。
        if (cli.Contains("--selectcard"))
        {
            Host.Commands.SetTool(Tool.Marquee);
            ui.SelectBandCellForTest(8);
            ui.OpenBandCardForTest();
            SettleFrames(400);
        }
        // --capturecard：把「截屏」的属性卡片打开（截图 / 隐窗截图 + 粘贴）。
        if (cli.Contains("--capturecard"))
        {
            Host.Commands.SetTool(Tool.Capture);
            ui.SelectBandCellForTest(9);
            ui.OpenBandCardForTest();
            SettleFrames(400);
        }
    }
}
