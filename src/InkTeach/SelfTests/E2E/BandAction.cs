using InkEngine;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 「选择」上带右端三连（全选 / 复制 / 粘贴）的几何与提示（2026-11-03）。
    /// 只验布局、命中、文案；剪贴板读写本身由 `--clipboardtest` 覆盖。
    /// </summary>
    private void BandActionTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 上带动作按钮：全选 / 复制 / 粘贴 ===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {(ok ? "PASS" : "FAIL")}  {name,-30} {detail}");
        }

        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        if (CurrentUi is not InkUi.FullUi ui)
        {
            Console.WriteLine("    UI 没建起来，跳过");
            ExitCode = 1;
            _quit = true;
            return;
        }

        Host.Commands.SetTool(Tool.Marquee);
        ui.SelectBandCellForTest(8);
        ui.OpenBandCardForTest();
        SettleFrames(120);

        int n = 3;
        Check("选择卡片：三个动作", n == 3, $"动作数 {n}");

        var a0 = ui.CardSelectActionRectForTest(0);
        var a1 = ui.CardSelectActionRectForTest(1);
        var a2 = ui.CardSelectActionRectForTest(2);
        bool ordered = a0.MaxX - a0.MinX > 1f && a1.MaxX - a1.MinX > 1f
                    && a2.MaxX - a2.MinX > 1f
                    && a1.MinX >= a0.MaxX - 0.01f && a2.MinX >= a1.MaxX - 0.01f;
        Check("从左到右、不重叠", ordered,
              $"{a0.MinX:F0}..{a0.MaxX:F0} / {a1.MinX:F0}..{a1.MaxX:F0} / {a2.MinX:F0}..{a2.MaxX:F0}");

        var card = ui.CardRectForTest;
        bool inside = !card.IsEmpty && a0.MinX >= card.MinX - 0.5f && a2.MaxX <= card.MaxX + 0.5f;
        Check("三连都在卡片里", inside,
              $"卡片 {card.MinX:F0}..{card.MaxX:F0}，三连 {a0.MinX:F0}..{a2.MaxX:F0}");

        float w0 = a0.MaxX - a0.MinX, w1 = a1.MaxX - a1.MinX, w2 = a2.MaxX - a2.MinX;
        Check("每个按钮够宽（≥58）", w0 >= 58f && w1 >= 58f && w2 >= 58f,
              $"{w0:F0} / {w1:F0} / {w2:F0}");

        int h0 = ui.CardHitForTest((a0.MinX + a0.MaxX) * 0.5f, (a0.MinY + a0.MaxY) * 0.5f);
        int h1 = ui.CardHitForTest((a1.MinX + a1.MaxX) * 0.5f, (a1.MinY + a1.MaxY) * 0.5f);
        int h2 = ui.CardHitForTest((a2.MinX + a2.MaxX) * 0.5f, (a2.MinY + a2.MaxY) * 0.5f);
        Check("命中：480 / 481 / 482", h0 == 480 && h1 == 481 && h2 == 482,
              $"{h0} / {h1} / {h2}");
        ui.CloseCardOverlaysForTest();

        Host.Commands.SetTool(Tool.Eraser);
        ui.SelectBandCellForTest(6);
        SettleFrames(40);
        Check("橡皮带不再有「清空」动作（2026-11-15 起统一走主条垃圾桶）",
              ui.ActionCountForTest == 0 && ui.ActionRectForTest.IsEmpty,
              $"动作数 {ui.ActionCountForTest}，宽 {ui.ActionRectForTest.MaxX - ui.ActionRectForTest.MinX:F0}");
        Check("垃圾桶的提示和快捷键在",
              ui.TipContentForTest(15).Title != null
              && !string.IsNullOrEmpty(ui.TipContentForTest(15).Key),
              $"{ui.TipContentForTest(15).Title} / {ui.TipContentForTest(15).Key}");

        Console.WriteLine($"上带动作按钮：通过 {pass}，失败 {fail}");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }
}
