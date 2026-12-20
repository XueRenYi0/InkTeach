// [职责] 白板 / PDF 窗口置顶层级自检 --topmosttest：默认开、关 = 普通窗口层、弹框借还焦点不残留置顶、桌面批注不受这个开关影响。
// [测试] --topmosttest
using System;
using InkEngine;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// `--topmosttest`：只看主覆盖层的窗口样式位（WS_EX_TOPMOST / WS_EX_APPWINDOW），
    /// 不依赖合成输入；自检模式下不碰任务栏 COM，所以任务栏隐藏那条路不在这里（要真机看）。
    /// 2026-12-20「白板 / PDF 窗口置顶」默认改成开之后立的：默认值、关闭路径、弹框借还焦点三件事都要卡住。
    /// </summary>
    private void TopmostTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-38} {detail}");
        }
        if (_windows.Count == 0)
        {
            Console.WriteLine("  失败  覆盖层窗口没建出来，无法自检");
            ExitCode = 1;
            _quit = true;
            return;
        }

        IntPtr main = _windows[0].Hwnd;
        long ExStyle() => Native.GetWindowLongPtr(main, Native.GWL_EXSTYLE).ToInt64();
        bool IsTopmost() => (ExStyle() & Native.WS_EX_TOPMOST) != 0;
        bool IsAppWindow() => (ExStyle() & Native.WS_EX_APPWINDOW) != 0;
        string Pref() => GetUiPref("canvasTopmost") ?? "(空)";

        bool boardBefore = BoardOn;
        bool prefBefore = CanvasTopmostOn;
        try
        {
            // ① 默认：开（自检模式不读 settings.json，拿到的就是代码里的默认值）
            Check("默认：白板 / PDF 窗口置顶 = 开", CanvasTopmostOn, $"CanvasTopmostOn={CanvasTopmostOn}");
            Check("默认落盘口径：开不写项", GetUiPref("canvasTopmost") == null, $"canvasTopmost={Pref()}");

            // ② 默认下开白板：置顶层（任务栏盖不上来）
            SetBoardFromUi(true);
            SettleFrames(400);
            Check("开白板（默认）：主覆盖层在置顶层", BoardOn && IsTopmost(),
                  $"BoardOn={BoardOn} 置顶={IsTopmost()}");

            // ③ 关掉开关：白板降到普通窗口层 + 全屏应用窗样式；过一个 250ms 重申周期也不变
            SetCanvasTopmostFromUi(false);
            SettleFrames(450);
            Check("关掉开关：白板降到普通窗口层", BoardOn && !IsTopmost(), $"置顶={IsTopmost()}");
            Check("关掉开关：切全屏应用窗样式", IsAppWindow(), $"应用窗样式={IsAppWindow()}");
            Check("关掉才落盘：canvasTopmost = \"0\"", GetUiPref("canvasTopmost") == "0", $"canvasTopmost={Pref()}");

            // ④ 弹系统对话框（另存为 / 备份）借还焦点：不残留置顶
            //    以前这里无条件把置顶装回去，关掉开关的老师一弹框就又被强制置顶。
            BorrowFocusForDialog();
            Check("弹框借用期间：摘掉置顶", !IsTopmost(), $"置顶={IsTopmost()}");
            ReturnFocusAfterDialog();
            SettleFrames(450);
            Check("弹框结束：仍是普通窗口层（不残留置顶）", BoardOn && !IsTopmost(), $"置顶={IsTopmost()}");

            // ⑤ 桌面批注不受这个开关影响
            SetBoardFromUi(false);
            SettleFrames(400);
            Check("开关关着 + 桌面批注：仍然置顶", !BoardOn && IsTopmost(), $"BoardOn={BoardOn} 置顶={IsTopmost()}");
            Check("开关关着 + 桌面批注：不再是全屏应用窗样式", !IsAppWindow(), $"应用窗样式={IsAppWindow()}");

            // ⑥ 重新打开：键删掉，白板回到置顶层
            SetCanvasTopmostFromUi(true);
            Check("重新打开：键删除（开不写项）", GetUiPref("canvasTopmost") == null, $"canvasTopmost={Pref()}");
            SetBoardFromUi(true);
            SettleFrames(400);
            Check("重新打开 + 开白板：回到置顶层", BoardOn && IsTopmost(), $"置顶={IsTopmost()}");
            Check("重新打开：不再是全屏应用窗样式", !IsAppWindow(), $"应用窗样式={IsAppWindow()}");
        }
        finally
        {
            // 不管哪一条红了都把状态还回去：偏好和白板都恢复成自检启动时的样子。
            SetCanvasTopmostFromUi(prefBefore);
            if (BoardOn != boardBefore) SetBoardFromUi(boardBefore);
            SettleFrames(200);
        }

        Console.WriteLine($"topmosttest: {pass} 通过 / {fail} 失败");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }
}
