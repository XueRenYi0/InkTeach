using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 自检：「点击箭头」三选一行为（HideInk / ClearInk / KeepInk）只在**桌面批注**生效；
    /// 旧「箭头清屏」对应 ClearInk（2026-11-12 用户定；2026-12-27 升级三选一）。
    ///   --arrowcleartest
    /// </summary>
    private void ArrowClearTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 点击箭头（隐藏 / 清除 / 保留墨迹） ===");
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(160);
        PassThrough = false;
        ShowHud = false;

        void Check(string name, bool ok, string detail)
            => Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");

        Tool = Tool.Pen;
        SetBoardFromUi(false);
        SetPptModeForTest(false);
        Doc.Clear();
        Doc.ClearHistory();
        SettleFrames(80);

        Stroke AddInk(float y) => ArrowClearAddInk(y);

        // 0) 缺省 = 隐藏墨迹（与老版默认一致，不清屏）
        AddInk(280f);
        Host.Commands.SetArrowActionMode(ArrowActionMode.HideInk);
        SettleFrames(60);
        Check("缺省：隐藏墨迹（不清屏）",
              Host.State.ArrowAction == ArrowActionMode.HideInk
              && !Host.State.ClearOnArrowActive && !Host.State.KeepInkInPassThrough,
              $"mode={Host.State.ArrowAction} clear={Host.State.ClearOnArrowActive} keep={Host.State.KeepInkInPassThrough}");
        Host.Commands.ClearDesktopOnArrow();
        SettleFrames(40);
        Check("隐藏墨迹：点箭头不清屏", Doc.Strokes.Count > 0, $"{Doc.Strokes.Count} 笔");

        // 1) 桌面 + ClearInk → 清空，一步撤销
        AddInk(300f);
        Host.Commands.SetArrowActionMode(ArrowActionMode.ClearInk);
        SettleFrames(60);
        Check("桌面：清除墨迹 → 生效",
              Host.State.ArrowAction == ArrowActionMode.ClearInk
              && Host.State.ClearOnArrowActive && !Host.State.KeepInkInPassThrough,
              $"mode={Host.State.ArrowAction} active={Host.State.ClearOnArrowActive}");
        SettleFrames(240);
        ScreenProbe.SaveBmp("reports/arrow-clear-badge.bmp",
            (int)_virtualX, (int)_virtualY, (int)_virtualW, (int)_virtualH);
        int before = Doc.Strokes.Count;
        Host.Commands.ClearDesktopOnArrow();
        SettleFrames(80);
        Check("桌面：点箭头 → 清空本屏", Doc.Strokes.Count == 0, $"{before} → {Doc.Strokes.Count}");
        Doc.Undo();
        SettleFrames(80);
        Check("清空可一步撤销", Doc.Strokes.Count == before, $"{Doc.Strokes.Count} / 期望 {before}");

        // 2) 白板 → ClearInk 不清、KeepInk 也不保留墨迹
        SetBoardFromUi(true);
        SettleFrames(80);
        AddInk(320f);
        SettleFrames(60);
        int boardCount = Doc.Strokes.Count;
        Check("白板：ClearInk 不生效", !Host.State.ClearOnArrowActive,
              $"active={Host.State.ClearOnArrowActive}");
        Host.Commands.ClearDesktopOnArrow();
        SettleFrames(80);
        Check("白板：点箭头不清", Doc.Strokes.Count == boardCount,
              $"{Doc.Strokes.Count} / 期望 {boardCount}");
        Host.Commands.SetArrowActionMode(ArrowActionMode.KeepInk);
        SettleFrames(60);
        Check("白板：KeepInk 不保留墨迹", !Host.State.KeepInkInPassThrough,
              $"keep={Host.State.KeepInkInPassThrough}");
        SetBoardFromUi(false);

        // 3) PPT 放映 → ClearInk 不清、KeepInk 仍走 PPT 自己的保留规则
        Host.Commands.SetArrowActionMode(ArrowActionMode.ClearInk);
        SetPptModeForTest(true);
        SettleFrames(80);
        Check("PPT：ClearInk 不生效", !Host.State.ClearOnArrowActive,
              $"active={Host.State.ClearOnArrowActive}");
        SetPptModeForTest(false);

        // 4) 桌面 + KeepInk：穿透保留墨迹、不清屏（真实渲染路径断言）
        ArrowClearKeepInkChecks(Check);

        // 收尾：回到默认隐藏墨迹
        Host.Commands.SetArrowActionMode(ArrowActionMode.HideInk);
        SettleFrames(60);
        Check("收尾：隐藏墨迹（不清屏）",
              Host.State.ArrowAction == ArrowActionMode.HideInk && !Host.State.ClearOnArrowActive,
              $"mode={Host.State.ArrowAction} active={Host.State.ClearOnArrowActive}");
        Console.WriteLine("说明：ClearInk 只在桌面批注清屏；KeepInk 穿透时保留墨迹并穿透点击。");
    }

    private Stroke ArrowClearAddInk(float y)
    {
        var s = new Stroke
        {
            Tool = Tool.Pen,
            Kind = StrokeKind.Freehand,
            Color = new Color4(0.86f, 0.16f, 0.12f, 1f),
            Width = 6f,
        };
        for (int i = 0; i <= 20; i++)
            s.Points.Add(new InkPoint { X = 300 + i * 8f, Y = y, P = 1f, T = i });
        s.InvalidateMetrics();
        s.RecomputeBounds();
        Doc.AppendStroke(s);
        return s;
    }

    private void ArrowClearKeepInkChecks(Action<string, bool, string> check)
    {
        ArrowClearAddInk(340f);
        Host.Commands.SetArrowActionMode(ArrowActionMode.KeepInk);
        SettleFrames(60);
        int keepBefore = Doc.Strokes.Count;
        check("桌面：KeepInk → 穿透保留墨迹",
              Host.State.ArrowAction == ArrowActionMode.KeepInk
              && Host.State.KeepInkInPassThrough && !Host.State.ClearOnArrowActive,
              $"mode={Host.State.ArrowAction} keep={Host.State.KeepInkInPassThrough} clear={Host.State.ClearOnArrowActive}");
        Host.Commands.ClearDesktopOnArrow();
        SettleFrames(40);
        check("KeepInk：点箭头不清屏", Doc.Strokes.Count == keepBefore,
              $"{Doc.Strokes.Count} / 期望 {keepBefore}");
        Host.Commands.SetPassThrough(true);
        RenderAll();
        int keepDrawn = _windows.Count > 0 ? _windows[0].LastDrawnStrokes : -1;
        check("KeepInk：穿透时内容层仍绘制墨迹",
              PassThrough && keepDrawn > 0 && Doc.Strokes.Count == keepBefore,
              $"passThrough={PassThrough} drawn={keepDrawn} 笔画={Doc.Strokes.Count}");
        Host.Commands.SetPassThrough(false);
        SettleFrames(80);

        // 再切回 HideInk 进穿透：内容层不画墨迹（老默认不回退）
        Host.Commands.SetArrowActionMode(ArrowActionMode.HideInk);
        SettleFrames(60);
        Host.Commands.SetPassThrough(true);
        RenderAll();
        int hideDrawn = _windows.Count > 0 ? _windows[0].LastDrawnStrokes : -1;
        check("HideInk：穿透时内容层不画墨迹",
              PassThrough && hideDrawn == 0,
              $"passThrough={PassThrough} drawn={hideDrawn}");
        Host.Commands.SetPassThrough(false);
        SettleFrames(80);
    }
}
