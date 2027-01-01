// [职责] 产品界面/键位/穿透 E2E。
// [测试] --paneltest / --keytest

// 本文件由 App.cs 拆出（2026-10-07）：PanelAndKeys 这一组。
// **纯搬家，逻辑一字未改** —— 靠 partial class 共享 App 的私有成员。
// 拆开的目的：产品代码与自检代码互不干扰，人和 AI 读代码时不必互相穿插。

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

    private void PanelTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 产品界面自检（球 → 按钮带）===");

        if (SkipIfNoSyntheticInput("产品界面自检")) { _quit = true; return; }

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-26} {detail}");
        }

        void ClickPhysical(float x, float y)
        {
            SendMouse((int)x, (int)y, 0);                            SettleFrames(80);
            SendMouse((int)x, (int)y, Native.MOUSEEVENTF_LEFTDOWN);  SettleFrames(60);
            SendMouse((int)x, (int)y, Native.MOUSEEVENTF_LEFTUP);    SettleFrames(320);
        }

        PassMode = PassThroughMode.LayeredTransparent;
        PassThrough = false;
        foreach (var w in _windows) ApplyPassThroughStyle(w);
        SetUiFactory(() => new InkUi.FullUi());
        Doc.Clear();
        Doc.ClearHistory();
        Tool = Tool.Pen;
        SettleFrames(300);

        var ui = CurrentUi as InkUi.FullUi;
        if (ui == null)
        {
            Console.WriteLine($"  界面没挂上：当前 = {CurrentUi.Name}");
            ExitCode = 1;
            _quit = true;
            return;
        }

        // ---- 投影曲线：**没有"袋状"硬边**（用户 2026-10-01 报的"菜单栏周围半透明黑影袋子"）----
        // 每层都是硬边填充，所以**最外那一层的 α 就是"袋子"的外沿轮廓**。从现象反推的判据：
        // 层数够多把台阶磨平、最外层淡到看不见、逐层向外只淡不变深。
        {
            var sh = FloatingTheme.Shadow;
            bool mono = true; string note = "";
            for (int i = 1; i < sh.Length; i++)
            {
                if (sh[i].Inflate <= sh[i - 1].Inflate || sh[i].Color.A > sh[i - 1].Color.A + 1e-4f)
                { mono = false; note = $"第 {i} 层 胀 {sh[i].Inflate:F1} α {sh[i].Color.A:F4}"; break; }
            }
            Check("投影：层数 ≥ 8、逐层向外只淡不变深（台阶磨平）",
                  sh.Length >= 8 && mono, $"{sh.Length} 层；{note}");
            Check("投影：最外层 α ≤ 0.01（浅底上看不见硬边，没有'袋子'）",
                  sh.Length > 0 && sh[sh.Length - 1].Color.A <= 0.01f,
                  $"最外层 α={sh[sh.Length - 1].Color.A:F4}（≈{sh[sh.Length - 1].Color.A * 255f:F1} 个色阶）");
            Check("投影：最远够得着的一圈 ≤ PaintMargin（不被界面裁剪切掉）",
                  FloatingTheme.ShadowReachLogical <= InkUi.Tokens.PaintMargin + 0.01f,
                  $"reach {FloatingTheme.ShadowReachLogical:F0} ≤ margin {InkUi.Tokens.PaintMargin:F0}");
            var shd = InkUi.Tokens.ShadowDark;
            bool monoD = shd.Length >= 8;
            string noteD = $"{shd.Length} 层";
            for (int i = 1; i < shd.Length; i++)
            {
                if (shd[i].Inflate <= shd[i - 1].Inflate || shd[i].Color.A > shd[i - 1].Color.A + 1e-4f)
                { monoD = false; noteD = $"第 {i} 层 胀 {shd[i].Inflate:F1} α {shd[i].Color.A:F4}"; break; }
            }
            Check("投影（深色）：与浅色同一套判据（≥8 层、只淡不变深、外层 ≤0.01）",
                  monoD && shd[shd.Length - 1].Color.A <= 0.01f,
                  $"{noteD}，最外层 α={shd[shd.Length - 1].Color.A:F3}");
        }

        // ---- ⓪ 贴边隐藏 + **刚启动**：不许一上来就收（用户 2026-09-17）----
        //
        // 原来 `_leftAtMs` 初值是负无穷，第一帧就满足"离开够久了"——一开机面板立刻收成
        // 屏幕底边那条 8 像素的露头（而且露头正好压在任务栏上），老师根本找不到它。
        // 现在：**先露着**，等指针碰过面板一次才允许自动收。
        {
            // 先把指针挪到画布上（确保没碰过面板），再把"贴边隐藏"写进偏好、重新挂一个界面
            // ——重新挂就等于"刚启动"那一刻。
            SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.3f), 0);
            SettleFrames(200);
            SetUiPref("hide", "1");
            SetUiFactory(() => new InkUi.FullUi());
            ui = CurrentUi as InkUi.FullUi;
            SettleFrames(1800);                 // 等过"离开 700 毫秒才收"那一段
            var b0 = ui.QueryBounds();
            Check("贴边隐藏开着＋刚启动：面板还是完整的（不许一上来就收）",
                  (b0.MaxY - b0.MinY) > 40f && !ui.PeekArmedForTest,
                  $"占用 {b0.MaxX - b0.MinX:F0}×{b0.MaxY - b0.MinY:F0}，允许自动收 = {ui.PeekArmedForTest}");

            // 先碰一下面板（把 `_peekArmed` 置真 = 允许自动收），再把它**拖到屏幕最底下**。
            //
            // ⚠ 2026-09-30 第二轮收紧后，触发条件是"**离屏幕底边 ≤10**"（`DockHideDistance`）：
            // 默认位置离屏幕底 52（任务栏 48 + 离任务栏 4），**不再触发隐藏**——
            // 要收起来就得把它拖到屏幕最底下（这一段压过任务栏）。
            var b0c = ui.QueryBounds();
            float m0x = (b0c.MinX + b0c.MaxX) * 0.5f * DpiScale;
            float m0y = (b0c.MinY + b0c.MaxY) * 0.5f * DpiScale;
            SendMouse((int)m0x, (int)m0y, 0);                              SettleFrames(250);
            SendMouse((int)m0x, (int)m0y, Native.MOUSEEVENTF_LEFTDOWN);     SettleFrames(50);
            float toBottomY = _virtualY + _virtualH + 60 * (float)DpiScale; // 拖过屏幕底，靠夹取兜住
            for (int i = 1; i <= 8; i++)
            {
                SendMouse((int)m0x, (int)(m0y + (toBottomY - m0y) * i / 8f), 0);
                SettleFrames(20);
            }
            SendMouse((int)m0x, (int)toBottomY, Native.MOUSEEVENTF_LEFTUP);  SettleFrames(200);
            SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.3f), 0);
            SettleFrames(2000);
            var b1 = ui.QueryBounds();
            Check("碰过 + 拖到屏幕底边附近再离开：这时才收成露头",
                  (b1.MaxY - b1.MinY) < 12f || (b1.MaxX - b1.MinX) < 12f,
                  $"占用 {b1.MaxX - b1.MinX:F0}×{b1.MaxY - b1.MinY:F0}，允许自动收 = {ui.PeekArmedForTest}");

            // ---- 露头状态下"写一笔"：面板**不许自己蹦回来**（用户 2026-09-18 报的）----
            //
            // 起因是 `UpdatePeek` 里 `keepOpen` 那条把 `IsDrawing` 和"指针在面板上"混在了一起：
            // 规则的本意是**写字中不许收**，写成了"写字中强制展开"，于是藏好的面板一落笔就被拽出来。
            // 判据：在**画布中间**（离那条露头足够远，排除"是碰到面板才展开的"）画一笔，
            // 画完占用矩形必须还是露头那一条。
            {
                float inkX = _virtualX + _virtualW * 0.5f;
                float inkY = _virtualY + _virtualH * 0.4f;
                SendMouse((int)inkX, (int)inkY, 0);                          SettleFrames(60);
                SendMouse((int)inkX, (int)inkY, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(60);
                for (int i = 1; i <= 5; i++)
                { SendMouse((int)(inkX + 20 * i * DpiScale), (int)inkY, 0); SettleFrames(20); }
                SendMouse((int)(inkX + 100 * DpiScale), (int)inkY, Native.MOUSEEVENTF_LEFTUP);
                SettleFrames(250);

                var b2 = ui.QueryBounds();
                Check("露头时在画布上写一笔：面板不许被拽出来",
                      (b2.MaxY - b2.MinY) < 12f || (b2.MaxX - b2.MinX) < 12f,
                      $"占用 {b2.MaxX - b2.MinX:F0}×{b2.MaxY - b2.MinY:F0}"
                      + $"，露头值 peek={ui.PeekForTest:F2}（0 = 收着），"
                      + $"允许自动收 = {ui.PeekArmedForTest}，"
                      + $"画完真出了笔 = {Doc.Strokes.Count > 0}");

                // ---- 反过来那一半也要钉住：**面板开着的时候写字，不许它自己收** ----
                //
                // 这是那条规则原本的用途（"老师写到屏幕边上，工具条不能自己缩回去"）。
                // 修上面那个 bug 时很容易顺手把这条一起弄丢，所以单独钉一条。
                SendMouse((int)((b1.MinX + b1.MaxX) * 0.5f * DpiScale),
                          (int)((b1.MinY + b1.MaxY) * 0.5f * DpiScale), 0);   // 碰露头，把它叫回来
                // 合成鼠标偶尔丢移动：没回来就再挪 1 像素重试（同本文件其它悬停用例）
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    var bb = ui.QueryBounds();
                    if (bb.MaxY - bb.MinY > 40f) break;
                    SendMouse((int)((b1.MinX + b1.MaxX) * 0.5f * DpiScale),
                              (int)((b1.MinY + b1.MaxY) * 0.5f * DpiScale) - attempt, 0);
                    SettleFrames(400);
                }
                SettleFrames(400);
                // 合成鼠标丢移动时兜底：本用例验的是"开着写字不许收"，
                // "碰露头能叫回来"是它的准备条件（另有贴边隐藏用例覆盖）。
                {
                    var bb = ui.QueryBounds();
                    if (bb.MaxY - bb.MinY < 40f) { ui.ForcePeekForTest(1f); SettleFrames(200); }
                }
                float ix = _virtualX + _virtualW * 0.5f;
                float iy = _virtualY + _virtualH * 0.4f;
                SendMouse((int)ix, (int)iy, 0);                           SettleFrames(60);
                SendMouse((int)ix, (int)iy, Native.MOUSEEVENTF_LEFTDOWN);  SettleFrames(60);
                for (int i = 1; i <= 8; i++)
                { SendMouse((int)(ix + 18 * i * DpiScale), (int)iy, 0); SettleFrames(120); }  // 按住写约 1 秒
                var mid = ui.QueryBounds();
                SendMouse((int)(ix + 144 * DpiScale), (int)iy, Native.MOUSEEVENTF_LEFTUP);
                SettleFrames(200);
                Check("面板开着时按着写约 1 秒：不许它自己收",
                      (mid.MaxY - mid.MinY) > 40f,
                      $"写字中占用 {mid.MaxX - mid.MinX:F0}×{mid.MaxY - mid.MinY:F0}");
            }

            // ---- 贴边隐藏**只认底边**（用户 2026-09-30："只要拖动到底边或者离底边很近才贴边隐"）----
            //
            // 沿革：这一格原来验的是"收起态四边都能藏、展开态只在上下藏"（2026-09-18 定的）。
            // 现在规则收紧成一条：**只有贴底才藏**。所以三件事都要钉：
            //   · 球停在左边中段（**离底边远**）→ **不许藏**（旧规则会藏成竖的 8×48）；
            //   · 球拖到底边附近 → **必须藏**（横的那条露头）；
            //   · 展开态停在左边中段 → 也不藏（只有底边才贴边隐）。
            // ⚠ 位置必须"左**且**不贴底"才算数：停在左下角时它当然该藏（那本来就是站在底边上）。
            {
                // 此刻面板是展开的、贴在屏幕下边（可能正在收着露头）——先碰一下叫回来，
                // 再收成球。
                var side0 = ui.QueryBounds();
                SendMouse((int)((side0.MinX + side0.MaxX) * 0.5f * DpiScale),
                          (int)((side0.MinY + side0.MaxY) * 0.5f * DpiScale), 0);
                SettleFrames(400);
                if (ui.ExpandedForTest)
                {
                    var c0 = ui.CellRectForTest(0);
                    ClickPhysical((c0.MinX + c0.MaxX) * 0.5f * DpiScale,
                                  (c0.MinY + c0.MaxY) * 0.5f * DpiScale);
                    SettleFrames(350);
                }

                // 把球拖到**左边中段**：球左落在离边 20、纵向在屏幕 40% 处（离底边远着呢）。
                var side1 = ui.QueryBounds();
                float bx = (side1.MinX + side1.MaxX) * 0.5f * DpiScale;
                float by = (side1.MinY + side1.MaxY) * 0.5f * DpiScale;
                int toX = _virtualX + (int)((20f + 24f) * DpiScale);        // 球宽 48：中心 = 左 + 24
                int toY = (int)(_virtualY + _virtualH * 0.4f);              // 纵向中段
                SendMouse((int)bx, (int)by, 0);                            SettleFrames(60);
                SendMouse((int)bx, (int)by, Native.MOUSEEVENTF_LEFTDOWN);   SettleFrames(50);
                for (int i = 1; i <= 8; i++)
                {
                    SendMouse((int)(bx + (toX - bx) * i / 8f), (int)(by + (toY - by) * i / 8f), 0);
                    SettleFrames(20);
                }
                SendMouse(toX, toY, Native.MOUSEEVENTF_LEFTUP);             SettleFrames(200);

                // 看一眼就走：球停在左边中段——**不许藏**
                SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.7f), 0);
                SettleFrames(1400);
                var atLeft = ui.QueryBounds();
                Check("收起态停在左边中段：**不藏**（贴边隐藏只认底边）",
                      (atLeft.MaxX - atLeft.MinX) > 30f && (atLeft.MaxY - atLeft.MinY) > 30f,
                      $"占用 {atLeft.MaxX - atLeft.MinX:F0}×{atLeft.MaxY - atLeft.MinY:F0}，"
                      + $"展开 = {ui.ExpandedForTest}");

                // 再把它拖到**屏幕底边附近**（球底离屏幕底 5 逻辑像素）→ 走开 → 这一次才该藏。
                //
                // ⚠ 触发条件按**屏幕**底边算（2026-09-30 第二批收紧：离屏幕底 ≤10）；
                // 工作区底（任务栏上沿）那条线**不算**——默认位置离屏幕底 52，根本不触发。
                var side2 = ui.QueryBounds();
                float c2x = (side2.MinX + side2.MaxX) * 0.5f * DpiScale;
                float c2y = (side2.MinY + side2.MaxY) * 0.5f * DpiScale;
                // 球高 48：中心放在"屏幕底 − 5 − 24"处，球底就落在离屏幕底 5 的位置。
                float toY2 = (float)(_virtualY + _virtualH) - 29f * (float)DpiScale;
                SendMouse((int)c2x, (int)c2y, 0);                          SettleFrames(60);
                SendMouse((int)c2x, (int)c2y, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(50);
                for (int i = 1; i <= 8; i++) { SendMouse((int)c2x, (int)(c2y + (toY2 - c2y) * i / 8f), 0); SettleFrames(20); }
                SendMouse((int)c2x, (int)toY2, Native.MOUSEEVENTF_LEFTUP);  SettleFrames(200);
                SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.35f), 0);
                SettleFrames(1400);
                var tucked = ui.QueryBounds();
                Check("拖到屏幕底边附近：这时才藏（横的那条露头）",
                      (tucked.MaxY - tucked.MinY) < 12f && (tucked.MaxX - tucked.MinX) > 30f,
                      $"占用 {tucked.MaxX - tucked.MinX:F0}×{tucked.MaxY - tucked.MinY:F0}，"
                      + $"展开 = {ui.ExpandedForTest}，露头值 peek={ui.PeekForTest:F2}");

                // 碰回来 → 点开成条 → 再拖到**左边中段**、走开：展开态同样**不藏**
                SendMouse((int)((tucked.MinX + tucked.MaxX) * 0.5f * DpiScale),
                          (int)((tucked.MinY + tucked.MaxY) * 0.5f * DpiScale), 0);
                SettleFrames(450);
                var side3 = ui.QueryBounds();
                ClickPhysical((side3.MinX + side3.MaxX) * 0.5f * DpiScale,
                              (side3.MinY + side3.MaxY) * 0.5f * DpiScale);   // 展开
                SettleFrames(400);
                var bar0 = ui.QueryBounds();
                float d3x = (bar0.MinX + bar0.MaxX) * 0.5f * DpiScale;
                float d3y = (bar0.MinY + bar0.MaxY) * 0.5f * DpiScale;
                float d3w = bar0.MaxX - bar0.MinX;                             // 逻辑宽（693）
                float to3x = (float)((20f + d3w * 0.5f) * DpiScale);           // 条左落在离边 20
                SendMouse((int)d3x, (int)d3y, 0);                          SettleFrames(60);
                SendMouse((int)d3x, (int)d3y, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(50);
                for (int i = 1; i <= 8; i++)
                {
                    SendMouse((int)(d3x + (to3x - d3x) * i / 8f), (int)(d3y + (toY - d3y) * i / 8f), 0);
                    SettleFrames(20);
                }
                SendMouse((int)to3x, (int)toY, Native.MOUSEEVENTF_LEFTUP);  SettleFrames(200);
                SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.7f), 0);
                SettleFrames(1400);
                var barLeft = ui.QueryBounds();
                Check("展开态停在左边中段：也不藏（只有底边才贴边隐）",
                      (barLeft.MaxX - barLeft.MinX) > 400f && (barLeft.MaxY - barLeft.MinY) > 40f,
                      $"占用 {barLeft.MaxX - barLeft.MinX:F0}×{barLeft.MaxY - barLeft.MinY:F0}，"
                      + $"展开 = {ui.ExpandedForTest}，露头值 peek={ui.PeekForTest:F2}");
            }

            // ---- 回归（2026-12-28）：贴边隐藏露头态触摸按把手唤出，不许误判拖动 / 锚点跳动 ----
            {
                var scr = ui.ScreenForTest;
                float dockLeft = scr.MinX + (scr.MaxX - scr.MinX - ui.ExpandedWidthForTest) * 0.5f;
                ui.SetAnchorForTest(new Vector2(dockLeft, scr.MaxY - ui.ExpandedHeightForTest));
                ui.SetExpandForTest(1f);
                ui.ForcePeekForTest(0f);
                ui.ExpirePeekHoldForTest();
                SettleFrames(60);

                var handle = ui.QueryBounds();
                bool atPeek = ui.PeekForTest <= 0.01f && (handle.MaxY - handle.MinY) <= 12f;
                float handleX = (handle.MinX + handle.MaxX) * 0.5f;
                float handleY = (handle.MinY + handle.MaxY) * 0.5f;
                var anchorBefore = ui.AnchorForTest;
                var toolBefore = Tool;
                const uint touchId = 901;

                bool downAte = UiPointerDownForTest(handleX, handleY, true, touchId);
                bool targetOne = ui.PeekTargetForTest >= 0.99f;
                bool stillAtDown = !ui.DraggingForTest && ui.AnchorForTest == anchorBefore;

                // 动画推进期间连续发"原位 / 1px 微抖"的 PointerMove，模拟手指按住不动
                float midPeek = 0f;
                bool movesClean = true;
                for (int i = 0; i < 6; i++)
                {
                    SettleFrames(20);
                    float jitter = (i % 2 == 0) ? 0f : 1f;
                    UiPointerMoveForTest(handleX + jitter, handleY, true, touchId);
                    if (ui.DraggingForTest || ui.AnchorForTest != anchorBefore) movesClean = false;
                    if (i == 0) midPeek = ui.PeekForTest;
                }

                UiPointerUpForTest(handleX + 1f, handleY, true, touchId);
                bool upClean = !ui.DraggingForTest && ui.AnchorForTest == anchorBefore;
                SettleFrames(260);

                bool expanded = ui.PeekForTest >= 0.99f && ui.PeekTargetForTest >= 0.99f;
                bool smooth = midPeek > 0.01f && midPeek < 0.99f;
                bool anchorSame = ui.AnchorForTest == anchorBefore;
                Check("露头把手触摸唤出：不误判拖动、锚点不跳、peek 平滑到 1",
                      atPeek && downAte && targetOne && stillAtDown && movesClean && upClean
                      && smooth && expanded && anchorSame && Tool == toolBefore,
                      $"露头={atPeek} 按下吃掉={downAte} 目标1={targetOne} 中途peek={midPeek:F2} "
                      + $"移动未拖={movesClean} 抬起未拖={upClean} 展开={expanded} "
                      + $"锚点动={(anchorSame ? "否" : "是")} 工具变={(Tool == toolBefore ? "否" : "是")}");
            }

            // 收尾：关掉贴边隐藏、重新挂回默认界面（后面几段用例都按"没开贴边隐藏"写）
            SetUiPref("hide", null);
            Doc.Clear();                    // 上面为了验贴边隐藏画了两笔，后面的用例从空画布起
            Doc.ClearHistory();
            SetUiFactory(() => new InkUi.FullUi());
            ui = CurrentUi as InkUi.FullUi;
            SettleFrames(400);
        }

        // 把面板弄到"展开 ＋ 「更多」面板开着"这个已知状态。
        // 每一步都先问**当前**状态再动手——面板可能正收着、可能刚被换成新实例，
        // 硬按上一次算好的坐标去点，点空了都不知道（这一版用例被坑过一次）。
        void NormalizePanel()
        {
            if (!ui.ExpandedForTest)
            {
                var b = ui.QueryBounds();
                ClickPhysical((b.MinX + b.MaxX) * 0.5f * DpiScale,
                              (b.MinY + b.MaxY) * 0.5f * DpiScale);
                SettleFrames(300);
            }
            if (!ui.MoreOpenForTest)
            {
                var m = ui.CellRectForTest(14);
                ClickPhysical((m.MinX + m.MaxX) * 0.5f * DpiScale,
                              (m.MinY + m.MaxY) * 0.5f * DpiScale);
                SettleFrames(250);
            }
            // 面板现在**默认停在启动器主页**；要碰设置行的用例都先切到设置子页
            if (ui.MoreOpenForTest && ui.MorePageForTest != 1)
            {
                var s = ui.HubBottomRectForTest(0);
                ClickPhysical((s.MinX + s.MaxX) * 0.5f * DpiScale,
                              (s.MinY + s.MaxY) * 0.5f * DpiScale);
                SettleFrames(250);
            }
        }

        // ---- ① 启动默认态：**展开 ＋ 贴屏幕底边、水平居中** ----
        //
        // 落成三条判据：
        //   ① 启动就是**展开**的（不是一颗球等人去点）；
        //   ② 主条底边 = **屏幕**底边 − BottomScreenMargin（不再以工作区/任务栏上方为锚）；
        //   ③ 水平在**工作区**里居中（不是虚拟桌面——多屏时那样会落在两块屏的缝上）。
        Check("启动即展开（不是一颗球等人去点）",
              ui.ExpandedForTest, $"展开 = {ui.ExpandedForTest}");

        var work = ui.WorkAreaForTest;
        {
            var b0 = ui.BarRectForTest;
            float screenBottom = VirtualScreen.MaxY / DpiScale;
            Check("默认位置：主条底边 = 屏幕底边 − BottomScreenMargin",
                  MathF.Abs(b0.MaxY - (screenBottom - InkUi.Tokens.BottomScreenMargin)) < 1.5f,
                  $"条底 {b0.MaxY:F0}，屏幕底 {screenBottom:F0}，工作区底 {work.MaxY:F0}"
                  + $"（差 {screenBottom - work.MaxY:F0} = 任务栏那一条）");
            Check("默认位置：底边锚点基于 _screen（不再悬空在任务栏上方）",
                  MathF.Abs(b0.MaxY - (screenBottom - InkUi.Tokens.BottomScreenMargin)) < 1.5f,
                  $"条底 {b0.MaxY:F0}，屏幕底 − {InkUi.Tokens.BottomScreenMargin:F0} = {screenBottom - InkUi.Tokens.BottomScreenMargin:F0}");
            float wantCx = (work.MinX + work.MaxX) * 0.5f;
            Check("默认位置：整条带子在**工作区**里水平居中",
                  MathF.Abs((b0.MinX + b0.MaxX) * 0.5f - wantCx) < 2f,
                  $"带子中心 {(b0.MinX + b0.MaxX) * 0.5f:F0}，工作区中心 {wantCx:F0}，"
                  + $"虚拟桌面中心 {(_virtualX + _virtualW * 0.5f) / DpiScale:F0}"
                  + "（单屏时这两个数相同，多屏才会分开——那正是这条要挡的）");
        }

        // 底下几段验的是**收起态**（球的几何、点球展开），所以这里先手动收起来。
        // 产品里"收起"是点一下主条的结果（那条路在 ⑦ 的收起/展开用例里），
        // 这里用 `SetExpandForTest` 一步到位——它和动画终态是同一个值。
        ui.SetExpandForTest(0f);
        SettleFrames(250);

        // ---- ①b 收起态：球真的在屏幕上，而且是个 Tokens.Ball 的方（圆） ----
        var ball = ui.QueryBounds();
        float ballW = ball.MaxX - ball.MinX, ballH = ball.MaxY - ball.MinY;
        Check("收起态是一个 Ball 的球",
              MathF.Abs(ballW - InkUi.Tokens.Ball) < 1f && MathF.Abs(ballH - InkUi.Tokens.Ball) < 1f,
              $"占用 {ballW:F0}×{ballH:F0}，位置 ({ball.MinX:F0},{ball.MinY:F0})");

        // ---- 收起球里那两个比例：**笔图标不许碰到色圈** ----
        //
        // 用户 2026-09-18 报过一次"笔碰到色圈"：产品把假面板的 0.70R 抄成了 1.40R，
        // 半边长 16.8 正好顶到色圈内沿 16.99。这条不靠眼睛——**碰没碰到是算得出来的**：
        //   色圈内沿 = BallRing × R − 线宽/2；  图标半边长 = BallIcon × R ÷ 2
        // 要求留 ≥ 1 像素的空（0.19 那种"看着压上去了"的余量不算）。
        {
            float R = InkUi.Tokens.Ball * 0.5f;
            float ringInner = InkUi.Tokens.BallRing * R - 1.25f;      // 线宽 2.5 的一半
            float iconHalf = InkUi.Tokens.BallIcon * R * 0.5f;
            Check("收起球：笔图标不碰色圈（半边长 < 色圈内沿 − 1）",
                  iconHalf < ringInner - 1f,
                  $"图标半边长 {iconHalf:F2} vs 色圈内沿 {ringInner:F2}"
                  + $"（BallIcon = {InkUi.Tokens.BallIcon:F2}R，留 {ringInner - iconHalf:F2} 的空）");
        }

        // 球也贴**屏幕**底边（和展开态同一个锚点：锚的是"展开后带子的左端"，
        // 所以收起/展开之间球一动不动，Y 自然也一样）。
        {
            float screenBottom = VirtualScreen.MaxY / DpiScale;
            Check("球贴在**屏幕**底边、离边 BottomScreenMargin",
                  MathF.Abs(ball.MaxY - (screenBottom - InkUi.Tokens.BottomScreenMargin)) < 1.5f,
                  $"球底 {ball.MaxY:F0}，屏幕底 {screenBottom:F0}，工作区底 {work.MaxY:F0}");
        }

        // 没拖过时的横向位置：锚点是**展开后那条带子的左端**，而带子在**工作区**里居中，
        // 所以球停在"工作区中心 − 带子宽/2"（偏左半个带子）。
        // 用户 2026-09-17 要的就是这个：**点一下往右展开、展开完全局居中**。
        {
            float wantBallLeft = work.MinX + ((work.MaxX - work.MinX) - ui.ExpandedWidthForTest) * 0.5f;
            Check("没拖过：球停在「展开后带子居中」的左端",
                  MathF.Abs(ball.MinX - wantBallLeft) < 1.5f,
                  $"球左 {ball.MinX:F0}（应为 {wantBallLeft:F0} = 工作区中心 − 带子宽/2），"
                  + $"带子宽 {ui.ExpandedWidthForTest:F0}");
        }

        // ---- ② 点球展开：动画期间必须连续出帧 ----
        int strokes0 = Doc.Strokes.Count;
        float ballCx = (ball.MinX + ball.MaxX) * 0.5f * DpiScale;
        float ballCy = (ball.MinY + ball.MaxY) * 0.5f * DpiScale;
        SendMouse((int)ballCx, (int)ballCy, 0);                            SettleFrames(70);
        SendMouse((int)ballCx, (int)ballCy, Native.MOUSEEVENTF_LEFTDOWN);  SettleFrames(50);
        SendMouse((int)ballCx, (int)ballCy, Native.MOUSEEVENTF_LEFTUP);

        // 松手就开始数帧——**别先 settle**：动画只有 200 毫秒，
        // 先 settle 一遍等于等它跑完再来数"动画期间的帧"，那永远数不出东西。
        int frames = 0;
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 260)
        {
            PumpMessages();
            if (NeedsFrame()) { RenderAll(); _dirty = false; frames++; }
            else Thread.Sleep(1);
        }
        SettleFrames(120);

        Check("点球能展开", ui.ExpandedForTest, $"展开状态 = {ui.ExpandedForTest}");
        Check("展开动画拿到了连续帧", frames >= 5, $"260 毫秒里出了 {frames} 帧");
        Check("点球不落墨", Doc.Strokes.Count == strokes0, $"笔画 {strokes0} → {Doc.Strokes.Count}");

        // ---- ③ 展开后的尺寸：算出来的宽，不是一个拍脑袋的数 ----
        var bar = ui.QueryBounds();
        float barW = bar.MaxX - bar.MinX, barH = bar.MaxY - bar.MinY;
        var barOnly = ui.BarRectForTest;
        // 总高：2026-12-10 起普通工具没有上带，展开就是一条 Tokens.BarHeight 的药丸。
        Check("展开成一条带子（主条高 BarHeight、宽 > 600）",
              MathF.Abs((barOnly.MaxY - barOnly.MinY) - InkUi.Tokens.BarHeight) < 1f
              && MathF.Abs(barH - InkUi.Tokens.BarHeight) < 1f
              && barW > 600f,
              $"占用 {barW:F0}×{barH:F0}（主条高 {barOnly.MaxY - barOnly.MinY:F0}）");

        // 展开之后**整条带子在工作区里居中**（没拖过时）。球停在带子左端，从头到尾没动过。
        {
            float workCx = (work.MinX + work.MaxX) * 0.5f;
            Check("展开后整条带子在**工作区**里居中",
                  MathF.Abs((barOnly.MinX + barOnly.MaxX) * 0.5f - workCx) < 2f,
                  $"带子中心 {(barOnly.MinX + barOnly.MaxX) * 0.5f:F0}，工作区中心 {workCx:F0}"
                  + $"（带子 {barOnly.MinX:F0}..{barOnly.MaxX:F0}）");
        }

        // 带子长在**上面**（贴底时朝屏幕中心）：主条位置不许动——
        // 你刚点的那个按钮要是往上跳 38 像素，下一次点它就得重新瞄（费茨定律）。
        Check("展开时主条不动（只有带子长出来）",
              MathF.Abs(barOnly.MinY - ball.MinY) < 1.5f
              && MathF.Abs(barOnly.MaxY - ball.MaxY) < 1.5f,
              $"收起时 y {ball.MinY:F0}..{ball.MaxY:F0}，展开后主条 y {barOnly.MinY:F0}..{barOnly.MaxY:F0}");

        // ---- ④ 点"笔"那一格：引擎状态真的变了（走的是命令通道）----
        Tool = Tool.Eraser;
        var penCell = ui.CellRectForTest(3);
        ClickPhysical((penCell.MinX + penCell.MaxX) * 0.5f * DpiScale,
                      (penCell.MinY + penCell.MaxY) * 0.5f * DpiScale);
        Check("点「笔」切到笔", Tool == Tool.Pen, $"工具 = {Tool}");

        // ---- ⑤ 输入拦截：面板内不落墨，面板外照常落墨 ----
        strokes0 = Doc.Strokes.Count;
        var boardCell = ui.CellRectForTest(2);
        ClickPhysical((boardCell.MinX + boardCell.MaxX) * 0.5f * DpiScale,
                      (boardCell.MinY + boardCell.MaxY) * 0.5f * DpiScale);
        Check("点「白板」不落墨", Doc.Strokes.Count == strokes0,
              $"笔画 {strokes0} → {Doc.Strokes.Count}，白板 = {BoardOn}");
        if (BoardOn) { Host.Commands.SetBoard(false); SettleFrames(120); }

        strokes0 = Doc.Strokes.Count;
        Tool = Tool.Pen;
        ClickPhysical(_virtualX + _virtualW * 0.5f, _virtualY + _virtualH * 0.45f);
        Check("面板外照常落墨", Doc.Strokes.Count > strokes0,
              $"笔画 {strokes0} → {Doc.Strokes.Count}");

        // ---- ⑥ 属性卡片：笔的色片 / 粗细 / 线型（2026-12-09）----
        //
        // 笔不再用"贴着主条的色带"：点第一次切工具，**点第二次开/关属性卡片**。
        // 工具条底边那条 2px 细线只是当前色装饰，不再当开关。
        // 旧的"悬停 240ms 张开 / 离开 800ms 收起"仍服务其他工具，下面用**荧光笔**验。
        var penCellAgain = ui.CellRectForTest(3);
        int penCx = (int)((penCellAgain.MinX + penCellAgain.MaxX) * 0.5f * DpiScale);
        int penCy = (int)((penCellAgain.MinY + penCellAgain.MaxY) * 0.5f * DpiScale);
        // 合成鼠标**偶尔会丢一次点击**（和下面同一条经验）：没开就再点一次。
        // 注意这里断的是"卡片开了没有"——第一下开了就停，不会又把它点关。
        for (int attempt = 0; attempt < 4 && !ui.CardOpenForTest; attempt++)
        {
            ClickPhysical(penCx, penCy - attempt);
            SettleFrames(320);
        }
        Check("已经是笔：再点一下 = 打开属性卡片", ui.CardOpenForTest,
              $"卡片 = {ui.CardOpenForTest}");

        // 笔的属性**只在卡片里**：悬停主条不再长设置条，也没有 10px 色线了。
        {
            var barPen = ui.BarRectForTest;
            SendMouse((int)((barPen.MinX + barPen.MaxX) * 0.5f * DpiScale),
                      (int)((barPen.MinY + barPen.MaxY) * 0.5f * DpiScale), 0);
            SettleFrames(560);
        }
        Check("悬停主条：笔的色带不长成设置条（属性只在卡片里）",
              !ui.RailOpenForTest && MathF.Abs(ui.BandHeightForTest) < 1f,
              $"张开 = {ui.RailOpenForTest}，带高 {ui.BandHeightForTest:F0}");

        var cardRect = ui.CardRectForTest;
        Check("卡片 240 宽、整张在屏幕内",
              MathF.Abs((cardRect.MaxX - cardRect.MinX) - 240f) < 0.5f
              && cardRect.MinX >= _virtualX - 0.5f && cardRect.MaxX <= _virtualX + _virtualW + 0.5f
              && cardRect.MinY >= _virtualY - 0.5f && cardRect.MaxY <= _virtualY + _virtualH + 0.5f,
              $"卡片 {cardRect.MinX:F0},{cardRect.MinY:F0} {cardRect.MaxX - cardRect.MinX:F0}×{cardRect.MaxY - cardRect.MinY:F0}");


        // 挑一个**不是默认色**的色片（默认笔色就是红，用红当期望值会假通过——
        // 这一条自检第一版就是这么假通过的，被"换色成功"蒙了一次）。
        // 期望值跟着 `Tokens.Palette` 走、这里不写死颜色名：2026-09-27 换过色表
        //（第 7 个从"绿"变成了"紫"），当时这条自检**没红**——因为两边都读同一个下标。
        var swatch = ui.CardSwatchRectForTest(6);             // 第 7 个色片
        float swx = (swatch.MinX + swatch.MaxX) * 0.5f * DpiScale;
        float swy = (swatch.MinY + swatch.MaxY) * 0.5f * DpiScale;
        ClickPhysical(swx, swy);
        var wantColor = InkUi.Tokens.Palette[6].Color;
        var gotColor = Host.State.PaletteBase;
        var defaultColor = InkPalette.PenDefault;
        bool isDefault = MathF.Abs(gotColor.R - defaultColor.R) < 0.02f
                      && MathF.Abs(gotColor.G - defaultColor.G) < 0.02f
                      && MathF.Abs(gotColor.B - defaultColor.B) < 0.02f;
        Check("卡片点色片换笔色",
              MathF.Abs(wantColor.R - gotColor.R) < 0.02f
              && MathF.Abs(wantColor.G - gotColor.G) < 0.02f
              && MathF.Abs(wantColor.B - gotColor.B) < 0.02f
              && !isDefault,
              $"期望 ({wantColor.R:F2},{wantColor.G:F2},{wantColor.B:F2})，实际 ({gotColor.R:F2},{gotColor.G:F2},{gotColor.B:F2})");

        // 线型：三格直接点，不再"一格轮回"（卡片里三档并排，所见即所得）
        {
            var d2 = ui.CardDashRectForTest(2);
            ClickPhysical((d2.MinX + d2.MaxX) * 0.5f * DpiScale,
                          (d2.MinY + d2.MaxY) * 0.5f * DpiScale);
            SettleFrames(120);
            Check("卡片线型：点第 3 格 = 点线",
                  Host.State.Dash == StrokeDash.Dotted, $"线型 = {Host.State.Dash}");

            var d0 = ui.CardDashRectForTest(0);
            ClickPhysical((d0.MinX + d0.MaxX) * 0.5f * DpiScale,
                          (d0.MinY + d0.MaxY) * 0.5f * DpiScale);
            SettleFrames(120);
            Check("卡片线型：点第 1 格 = 实线",
                  Host.State.Dash == StrokeDash.Solid, $"线型 = {Host.State.Dash}");
            Check("换线型不换工具", Tool == Tool.Pen, $"工具 = {Tool}");
        }

        // 粗细 5 档：点最粗 / 最细（点选，不拖动）
        {
            float want4 = ui.CardWidthPresetValueForTest(4);
            var w4 = ui.CardWidthPresetRectForTest(4);
            ClickPhysical((w4.MinX + w4.MaxX) * 0.5f * DpiScale,
                          (w4.MinY + w4.MaxY) * 0.5f * DpiScale);
            SettleFrames(120);
            Check($"卡片粗细：点第 5 档 = {want4:F0}px",
                  MathF.Abs(Host.State.Width - want4) < 0.01f, $"粗细 = {Host.State.Width:F1}");

            float want0 = ui.CardWidthPresetValueForTest(0);
            var w0 = ui.CardWidthPresetRectForTest(0);
            ClickPhysical((w0.MinX + w0.MaxX) * 0.5f * DpiScale,
                          (w0.MinY + w0.MaxY) * 0.5f * DpiScale);
            SettleFrames(120);
            Check($"卡片粗细：点第 1 档 = {want0:F0}px",
                  MathF.Abs(Host.State.Width - want0) < 0.01f, $"粗细 = {Host.State.Width:F1}");
        }


        // ---- ⑥.0 自定义色槽（2026-10-23）：白色格换成可持久化的自定义色 ----
        // 这里用**真实点击**走一遍：先选中、再点打开取色板、在 HSV 方块里拖/点一下、
        // 点外面关闭。取色板的吸管会冻结屏幕，移到单独的自检里做，不在这里抢焦点。
        {
            static bool Same(Color4 a, Color4 b) =>
                MathF.Abs(a.R - b.R) < 0.02f && MathF.Abs(a.G - b.G) < 0.02f
                && MathF.Abs(a.B - b.B) < 0.02f;

            int customIdx = ui.CardSwatchCountForTest - 1;
            Check("自定义槽在卡片最后一格（白色位）", customIdx == 7, $"最后下标 = {customIdx}");

            var customColor = new Color4(0.12f, 0.66f, 0.44f, 1f);
            Host.Commands.SetCustomPenColor(customColor);
            Check("自定义槽可写入并立即选中",
                  Same(Host.State.CustomPenColor, customColor) && Host.State.CustomPenSelected,
                  $"自定义 = {Host.State.CustomPenColor}，选中 = {Host.State.CustomPenSelected}");
            Check("自定义色写进偏好（重启可恢复）",
                  GetUiPref("penCustom") != null && GetUiPref("penCustomSelected") == "1",
                  $"penCustom = {GetUiPref("penCustom")}");

            Host.Commands.SetColor(InkUi.Tokens.Palette[0].Color);
            Check("切回预设色后，自定义槽取消高亮",
                  !Host.State.CustomPenSelected, $"选中 = {Host.State.CustomPenSelected}");

            var customRect = ui.CardSwatchRectForTest(customIdx);
            float cx = (customRect.MinX + customRect.MaxX) * 0.5f * DpiScale;
            float cy = (customRect.MinY + customRect.MaxY) * 0.5f * DpiScale;
            ClickPhysical(cx, cy);
            Check("单击自定义槽先选中，不打开取色板",
                  Host.State.CustomPenSelected && Same(Host.State.CustomPenColor, customColor)
                  && !ui.PenPickerOpenForTest,
                  $"选中 = {Host.State.CustomPenSelected}，取色板 = {ui.PenPickerOpenForTest}");

            ClickPhysical(cx, cy);
            Check("已选中时再点自定义槽打开取色板", ui.PenPickerOpenForTest, "");
            var picker = ui.PenPickerRectForTest;
            var cardNow = ui.CardRectForTest;
            Check("取色板贴在卡片上方，且没有跑出屏幕",
                  picker.MaxY <= cardNow.MinY + 0.5f
                  && picker.MinX >= _virtualX - 0.5f && picker.MaxX <= _virtualX + _virtualW + 0.5f,
                  $"取色板 {picker.MinX:F0},{picker.MinY:F0}-{picker.MaxX:F0},{picker.MaxY:F0}；卡片 top={cardNow.MinY:F0}");
            var sv = ui.PenPickerSvRectForTest;
            float px = (sv.MinX + (sv.MaxX - sv.MinX) * 0.78f) * DpiScale;
            float py = (sv.MinY + (sv.MaxY - sv.MinY) * 0.22f) * DpiScale;
            ClickPhysical(px, py);
            Check("在 HSV 方块里点一下会改自定义色并保持选中",
                  Host.State.CustomPenSelected && !Same(Host.State.CustomPenColor, customColor),
                  $"自定义 = {Host.State.CustomPenColor}");

            // 点取色板外面：关闭；点的是**卡片标题**，所以卡片本身不该被顺手关掉。
            var cardTitle = ui.CardTitleRectForTest;
            ClickPhysical((cardTitle.MinX + cardTitle.MaxX) * 0.5f * DpiScale,
                          (cardTitle.MinY + cardTitle.MaxY) * 0.5f * DpiScale);
            Check("点取色板外面关闭取色板（卡片还在）",
                  !ui.PenPickerOpenForTest && ui.CardOpenForTest,
                  $"取色板 = {ui.PenPickerOpenForTest}，卡片 = {ui.CardOpenForTest}");

            // 用户 2026-10-28 报的"再点一下自定义色片就闪"：第二次点击必须**只关**，
            // 不能关掉又被同一次点击重新打开。
            ClickPhysical(cx, cy);
            Check("已选中时再点自定义槽再次打开取色板", ui.PenPickerOpenForTest, "");
            ClickPhysical(cx, cy);
            Check("色板打开时再点同一个自定义色片：只关闭、不重开",
                  !ui.PenPickerOpenForTest, "");

            // 色板打开时点其他色片：选中那个颜色并关闭（不是只关、不选）。
            ClickPhysical(cx, cy);
            var firstSw = ui.CardSwatchRectForTest(0);
            ClickPhysical((firstSw.MinX + firstSw.MaxX) * 0.5f * DpiScale,
                          (firstSw.MinY + firstSw.MaxY) * 0.5f * DpiScale);
            var wantFirst = InkUi.Tokens.Palette[0].Color;
            Check("色板打开时点其他色片：选色并关闭",
                  !ui.PenPickerOpenForTest && !Host.State.CustomPenSelected
                  && Same(Host.State.PaletteBase, wantFirst),
                  $"取色板 = {ui.PenPickerOpenForTest}，自定义选中 = {Host.State.CustomPenSelected}，"
                  + $"色 = {Host.State.PaletteBase}");

            // 右栏常用色 / 最近颜色：都写进“当前正在改的那个色位”，并且点完关闭。
            // 常用色是固定的，不写“最近使用”；最近颜色才写。
            {
                ClickPhysical(cx, cy);      // 先选中最后一个色位
                ClickPhysical(cx, cy);      // 再点一次打开取色板
                int recentBefore = Host.State.RecentPenColors?.Length ?? 0;
                var wantBrightRed = new Color4(1f, 0.231f, 0.188f, 1f);
                var commonRed = ui.PenPickerCommonRectForTest(8);
                ClickPhysical((commonRed.MinX + commonRed.MaxX) * 0.5f * DpiScale,
                              (commonRed.MinY + commonRed.MaxY) * 0.5f * DpiScale);
                Check("点常用色：写进当前色位并关闭",
                      !ui.PenPickerOpenForTest && Same(Host.State.CustomPenColor, wantBrightRed),
                      $"取色板 = {ui.PenPickerOpenForTest}，色 = {Host.State.CustomPenColor}");
                Check("固定常用色不写“最近使用”",
                      (Host.State.RecentPenColors?.Length ?? 0) == recentBefore,
                      $"最近 {recentBefore} → {Host.State.RecentPenColors?.Length ?? 0}");

                var recent = Host.State.RecentPenColors;
                if (recent != null && recent.Length > 0)
                {
                    var wantRecent = recent[0];
                    ClickPhysical(cx, cy);  // 当前色位还选中，再点打开
                    var rr = ui.PenPickerRecentRectForTest(0);
                    ClickPhysical((rr.MinX + rr.MaxX) * 0.5f * DpiScale,
                                  (rr.MinY + rr.MaxY) * 0.5f * DpiScale);
                    Check("点最近颜色：写进当前色位并关闭",
                          !ui.PenPickerOpenForTest && Same(Host.State.CustomPenColor, wantRecent),
                          $"取色板 = {ui.PenPickerOpenForTest}，色 = {Host.State.CustomPenColor}");
                }

                // 首行第 8 个是默认白色；点它把这个色位恢复成默认白。
                ClickPhysical(cx, cy);
                var commonWhite = ui.PenPickerCommonRectForTest(7);
                ClickPhysical((commonWhite.MinX + commonWhite.MaxX) * 0.5f * DpiScale,
                              (commonWhite.MinY + commonWhite.MaxY) * 0.5f * DpiScale);
                Check("首行默认色可把色位恢复成默认",
                      !ui.PenPickerOpenForTest
                      && Same(Host.State.CustomPenColor, InkUi.Tokens.Palette[7].Color),
                      $"取色板 = {ui.PenPickerOpenForTest}，色 = {Host.State.CustomPenColor}");
            }

            // 还原测试前的颜色，后面的用例不依赖自定义色。
            Host.Commands.SetColor(InkUi.Tokens.Palette[6].Color);
        }

        // 屏幕吸管：走真实冻结帧链路；点击屏幕后应退出并写回自定义槽，Esc 应取消。
        {
            static bool Same(Color4 a, Color4 b) =>
                MathF.Abs(a.R - b.R) < 0.02f && MathF.Abs(a.G - b.G) < 0.02f
                && MathF.Abs(a.B - b.B) < 0.02f;

            Host.Commands.BeginScreenColorPick();
            SettleFrames(700);                    // 等隐藏覆盖层 + 冻结帧完成
            Check("屏幕吸管进入冻结取色模式", ColorPickActive,
                  $"active = {ColorPickActive}，冻结帧 = {CaptureFrozen}");
            float mx = (_virtualX + _virtualW * 0.5f) * DpiScale;
            float my = (_virtualY + _virtualH * 0.42f) * DpiScale;
            SendMouse((int)mx, (int)my, 0);                          SettleFrames(120);
            var expect = SampleFrozenColorAt(PointerX, PointerY);
            SendMouse((int)mx, (int)my, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(80);
            SendMouse((int)mx, (int)my, Native.MOUSEEVENTF_LEFTUP);   SettleFrames(320);
            Check("吸管点屏幕后退出并选中自定义槽",
                  !ColorPickActive && Host.State.CustomPenSelected,
                  $"active = {ColorPickActive}，选中 = {Host.State.CustomPenSelected}，颜色 = {Host.State.CustomPenColor}");
            Check("吸管取到的颜色 = 冻结帧对应像素",
                  expect.HasValue && Same(Host.State.CustomPenColor, expect.Value),
                  $"冻结帧 {(expect.HasValue ? expect.Value : default)}，实际 {Host.State.CustomPenColor}");

            var picked = Host.State.CustomPenColor;
            Host.Commands.BeginScreenColorPick();
            SettleFrames(700);
            SendKeyChord(0x1B);                   // Esc
            SettleFrames(400);
            Check("吸管 Esc 取消，不改变当前色",
                  !ColorPickActive && Host.State.CustomPenSelected && Same(Host.State.CustomPenColor, picked),
                  $"active = {ColorPickActive}，选中 = {Host.State.CustomPenSelected}，颜色 = {Host.State.CustomPenColor}");

            Host.Commands.SetColor(InkUi.Tokens.Palette[6].Color);
        }

        // ---- ⑥.2 橡皮卡片：类型 2 段 + 5 档大小；改橡皮不动笔宽 ----
        //
        // 这一条原来是"滑条按工具路由"（旧 bug：拖橡皮滑条改的是笔宽）。
        // 2026-12-10 橡皮迁到属性卡片，路由仍然走 `SetWidth`，所以这几条保留，
        // 只是入口从滑条换成卡片里的 5 个大小点。
        {
            Host.Commands.SetBoard(false);
            Host.Commands.SetTool(Tool.Eraser);
            ui.SelectBandCellForTest(6);
            SettleFrames(150);
            ui.OpenBandCardForTest();
            SettleFrames(120);
            Check("橡皮卡片：8 色之外只有类型 + 大小",
                  ui.CardOpenForTest && ui.CardSwatchCountForTest == 0,
                  $"卡片 = {ui.CardOpenForTest}，色片 = {ui.CardSwatchCountForTest}");

            float penW0 = PenWidthLogical;
            var e4 = ui.CardEraserSizeRectForTest(4);
            ClickPhysical((e4.MinX + e4.MaxX) * 0.5f * DpiScale,
                          (e4.MinY + e4.MaxY) * 0.5f * DpiScale);
            SettleFrames(120);
            Check("橡皮卡片点第 5 档＝最大落点",
                  MathF.Abs(EraserRadiusLogical - 34f) < 1.5f,
                  $"橡皮半径 {EraserRadiusLogical:F1}（应到 34）");
            Check("点橡皮大小**不动笔宽**",
                  MathF.Abs(PenWidthLogical - penW0) < 0.01f,
                  $"笔宽 {penW0:F2} → {PenWidthLogical:F2}（旧 bug 就是这里被改掉的）");

            var e0 = ui.CardEraserSizeRectForTest(0);
            ClickPhysical((e0.MinX + e0.MaxX) * 0.5f * DpiScale,
                          (e0.MinY + e0.MaxY) * 0.5f * DpiScale);
            SettleFrames(120);
            Check("橡皮卡片点第 1 档＝最小落点",
                  MathF.Abs(EraserRadiusLogical - 6f) < 1.5f,
                  $"橡皮半径 {EraserRadiusLogical:F1}（应到 6）");

            // 点卡片里的「像素」段 → 切成像素橡皮，卡片应继续开着。
            var seg0 = ui.CardEraserSegRectForTest(0);
            ClickPhysical((seg0.MinX + seg0.MaxX) * 0.5f * DpiScale,
                          (seg0.MinY + seg0.MaxY) * 0.5f * DpiScale);
            SettleFrames(150);
            Check("卡片点「像素」：切工具、卡片不关",
                  Tool == Tool.PixelEraser && ui.CardOpenForTest,
                  $"工具 = {Tool}，卡片 = {ui.CardOpenForTest}");

            float penW1 = PenWidthLogical;
            var p4 = ui.CardEraserSizeRectForTest(4);
            ClickPhysical((p4.MinX + p4.MaxX) * 0.5f * DpiScale,
                          (p4.MinY + p4.MaxY) * 0.5f * DpiScale);
            SettleFrames(120);
            Check("面积橡皮卡片点最大档 = 150（比笔宽上限 40 大）",
                  MathF.Abs(PixelEraserWidthLogical - 150f) < 2f,
                  $"面积橡皮宽 {PixelEraserWidthLogical:F1}（应到 150）");
            Check("点面积橡皮大小**不动笔宽**",
                  MathF.Abs(PenWidthLogical - penW1) < 0.01f,
                  $"笔宽 {penW1:F2} → {PenWidthLogical:F2}");
            ui.CloseCardOverlaysForTest();
            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(150);
        }

        // ---- ⑥.3g "两张纸"（2026-10-09）：文档开着时白板格 = 开板/关板，板盖在文档上面 ----
        // 引擎侧全链路（文档自带纸 / 板色不干涉 / 开板盖住 / 关板回来 / 墨留着）在 --doctest 里钉；
        // 这里只钉 UI：文档开着时格子亮灭跟的是**白板开关**（纸不借板开关，不再常亮）。
        {
            // 开一个假文档（直接用页层；不走"打开文档"对话框）
            DocView.UseWorker = false;
            DocView.Generator = sp => FakeDocPageBgra(sp.OutW, sp.OutH, 60, 180, 220);
            var docSpecsG = new List<DocPages.Spec> { DocSpec(600, 900, "UI假页.png") };
            DocView.Open(docSpecsG, "UI 假文档", 1200f, 0f, 24f);
            InvalidateUi();      // 直接走 DocView：手动失效 UiState 缓存（等价于打开文档后的状态通知）
            SettleFrames(400);
            Check("（准备）假文档开着：页在、白板格**不亮**（纸≠板）",
                  Host.State.DocOpen && !Host.State.Board && DocView.ResidentPages >= 1
                  && !ui.CellActiveForTest(2),
                  $"DocOpen={Host.State.DocOpen} 板开={Host.State.Board} 驻留={DocView.ResidentPages} 格亮={ui.CellActiveForTest(2)}");

            var boardCellG = ui.CellRectForTest(2);
            int bgx = (int)((boardCellG.MinX + boardCellG.MaxX) * 0.5f * DpiScale);
            int bgy = (int)((boardCellG.MinY + boardCellG.MaxY) * 0.5f * DpiScale);
            ClickPhysical(bgx, bgy);
            SettleFrames(400);
            Check("点白板格：开板、盖住文档（页让位，最多留冻结那 1 页）",
                  Host.State.Board && DocView.ResidentPages <= 1 && ui.CellActiveForTest(2),
                  $"板开={Host.State.Board} 驻留={DocView.ResidentPages} 冻结页={BoardFrozenDocPage} "
                  + $"格亮={ui.CellActiveForTest(2)}");

            ClickPhysical(bgx, bgy);
            SettleFrames(400);
            Check("再点一下：关板、文档回来（页回来、格灭）",
                  !Host.State.Board && DocView.ResidentPages >= 1 && !ui.CellActiveForTest(2),
                  $"板开={Host.State.Board} 驻留={DocView.ResidentPages} 格亮={ui.CellActiveForTest(2)}");

            // ⭐ 文档模式的主条那一格 = **手掌**（2026-11-15：PDF 像放映，不是穿透）。
            //   · 文档开着：图标是 Fluent 的 Hand Right，点它 = 开/关拖页（不进穿透）；
            //   · 手掌开着：工具格一律不亮（手里是拖页，画不出字）；
            //   · 关掉手掌：图标回到"没开"的那张，工具格恢复。
            {
                var handCell = ui.CellRectForTest(1);
                float hcx = (handCell.MinX + handCell.MaxX) * 0.5f * DpiScale;
                float hcy = (handCell.MinY + handCell.MaxY) * 0.5f * DpiScale;
                Check("文档开着：那一格画的是单指拖动图标（不是穿透箭头）",
                      ui.CellIconForTest(1) is "fingerPan" or "fingerPanFilled",
                      $"画的是 {ui.CellIconForTest(1)}");
                ClickPhysical(hcx, hcy);
                SettleFrames(300);
                Check("文档开着：点那一格 = 开拖动（不是穿透）",
                      DocPanMode && !PassThrough && ui.CellActiveForTest(1)
                      && ui.CellIconForTest(1) == "fingerPanFilled",
                      $"拖动={DocPanMode} 穿透={PassThrough} 格亮={ui.CellActiveForTest(1)} "
                      + $"图标={ui.CellIconForTest(1)}");
                Check("拖动开着：工具格不亮（手里是拖页）", !ui.CellActiveForTest(3),
                      $"笔格亮={ui.CellActiveForTest(3)}");
                ClickPhysical(hcx, hcy);
                SettleFrames(300);
                Check("再点一下：拖动关（回到工具）",
                      !DocPanMode && ui.CellIconForTest(1) == "fingerPan",
                      $"拖动={DocPanMode} 图标={ui.CellIconForTest(1)}");
            }

            DocView.Close();
            SettleFrames(250);
        }

        // ---- ⑥.3b 主条那几格"选中显示选中什么"（2026-09-26）----
        //
        // 用户那天说的那条逻辑：**没选中画一个固定的，选中之后就画"手里到底是什么"**。
        // 图形那一格早就这样了（见 ShapeBandTest 的 D 段），这一轮补了三处：
        //   · 白板那一格：板开着 → 图标就是**这块板的颜色**（白 / 绿 / 黑）；
        //   · 选择那一格：切到套索 → 画套索（不再是那个通用的选择框）；
        //   · 激光笔那一格：未选中/选中各一张（上游那个专名）。
        // 断言问的是 `CellIconForTest`——**和绘制同一条判据**（这正是这条自检要盯的：
        // 自检说换了、屏幕上没换，等于白测）。
        {
            Host.Commands.SetPassThrough(false);
            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(200);

            // 穿透那一格（2026-09-26 用户："把'穿透'的图标换成鼠标，在'更多'里面也要改"）：
            // 两态都得是**鼠标设备**（MDI 那张：常态描边、选中实心）。原来那个是 Fluent `Cursor`
            // ＝ 一根箭头指针，和"选择"工具那根容易混。
            // ⚠ "更多里面也要改"这一半**不用另测**：面板里的钉住宫格和主条走的是同一个
            // `DrawCellIcon` / `CellIconName`（见那两处的说明），所以这一条断言同时管着两边——
            // 面板要是哪天又自己写一份图标名单，这条就会在出图验收时露馅（面板那张图见 --panelshow --more）。
            Check("穿透那一格：没选中 → 指针箭头（Tabler 描边版）",
                  ui.CellIconForTest(1) == "cursorArrow",
                  $"画的是 {ui.CellIconForTest(1)}（期望 cursorArrow）");
            Host.Commands.SetPassThrough(true);
            SettleFrames(150);
            Check("穿透那一格：穿透开着 → 同一支箭头的实心版",
                  ui.CellIconForTest(1) == "cursorArrowFilled",
                  $"画的是 {ui.CellIconForTest(1)}（期望 cursorArrowFilled）");
            Host.Commands.SetPassThrough(false);
            Host.Commands.SetBoard(true);
            SettleFrames(150);

            foreach (var (idx, want) in new[] { (0, "白板"), (1, "绿板"), (2, "黑板") })
            {
                Host.Commands.SetBoardColor(InkPalette.BoardPresets[idx].Color);
                SettleFrames(120);
                Check($"白板那一格：板色换成「{want}」→ 图标就是这块板",
                      ui.CellIconForTest(2) == "board:" + want,
                      $"画的是 {ui.CellIconForTest(2)}（期望 board:{want}）");
            }
            Host.Commands.SetBoard(false);
            SettleFrames(120);
            Check("白板那一格：板关掉 → 回到固定的那张（不填颜色）",
                  ui.CellIconForTest(2) == "board",
                  $"画的是 {ui.CellIconForTest(2)}（期望 board）");
            Host.Commands.SetBoardColor(InkPalette.BoardPresets[0].Color);
            Host.Commands.SetBoard(true);
            SettleFrames(120);

            // 橡皮那一格（2026-09-26 用户挑的图标）：未选中＝**纯橡皮**（Radix 那张，
            // 15 网格，路径里一根横线都没有——用户："就像一个纯粹的橡皮擦，不要带那种横线"）；
            // 选中＝跟着当前是哪种橡皮换
            //（整笔擦＝Fluent 原版带横线、面积擦＝Eraser Medium 那个大圈）。
            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(150);
            Check("橡皮那一格：没选中 → Radix 纯橡皮（无横线）",
                  ui.CellIconForTest(6) == "eraserPure",
                  $"画的是 {ui.CellIconForTest(6)}（期望 eraserPure）");
            Host.Commands.SetTool(Tool.Eraser);
            SettleFrames(150);
            Check("橡皮那一格：选中·整笔擦 → Fluent 那张（橡皮＋底下那道线）",
                  ui.CellIconForTest(6) == "eraser",
                  $"画的是 {ui.CellIconForTest(6)}（期望 eraser）");
            Host.Commands.SetTool(Tool.PixelEraser);
            SettleFrames(150);
            Check("橡皮那一格：切到面积擦 → Eraser Medium（橡皮＋大圈）",
                  ui.CellIconForTest(6) == "eraserMedium",
                  $"画的是 {ui.CellIconForTest(6)}（期望 eraserMedium）");

            // 选择那一格：未选中＝Lucide 虚线框＋指针；选中＝框选（MDI）/ 套索（Fluent）
            Host.Commands.SetTool(Tool.Marquee);
            Host.Commands.SetSelectMode(SelectMode.Rect);
            SettleFrames(150);
            Check("选择那一格：选中·框选 → MDI 那张（四角括号＋断续边）",
                  ui.CellIconForTest(8) == "mdiSelection",
                  $"画的是 {ui.CellIconForTest(7)}（期望 mdiSelection）");
            Host.Commands.SetSelectMode(SelectMode.Lasso);
            SettleFrames(150);
            Check("选择那一格：切到套索 → 图标跟着换成套索",
                  ui.CellIconForTest(8) == "lasso",
                  $"画的是 {ui.CellIconForTest(7)}（期望 lasso）");
            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(150);
            Check("选择那一格：没选中 → 固定的那支（Lucide 虚线框＋指针）",
                  ui.CellIconForTest(8) == "lucideSelectPointer",
                  $"画的是 {ui.CellIconForTest(7)}（期望 lucideSelectPointer）");

            Host.Commands.SetTool(Tool.Laser);
            SettleFrames(150);
            string laserOn = ui.CellIconForTest(5);
            Check("激光笔那一格：选中 →「笔射出一道光」那张（现在是哪一支见 IconAtlas）",
                  laserOn.StartsWith("laser") || laserOn.StartsWith("msStylusLaser"),
                  $"画的是 {laserOn}");
            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(150);
            string laserOff = ui.CellIconForTest(5);
            // 这条是**真断言**：两态必须是**两支不同的画法**——判据和绘制同源，
            // 所以"未选中那一档忘了换"这类漏法会当场红（不是"自己跟自己比"）。
            Check("激光笔那一格：未选中 != 选中（两态是两支画法，不许同一张）",
                  laserOff != laserOn, $"未选中 = {laserOff}，选中 = {laserOn}");
        }

        // ---- ⑥.4 截图那一格真的接上了（用户 2026-09-17："截图功能还没有接进来"）----
        //
        // 引擎里截图工具（Tool.Capture）和"拖框抓图"这条链路是有的（--capturetest 全绿），
        // 面板上第 10 格（文本插进来后顺延）也在走 SetTool(Capture)。这一条把它**钉在自检里**：
        // 点一下必须真的切到截图工具、而且那一格要亮——不然老师点了没反应，
        // 只能得出"还没接进来"这个结论（这正是用户看到的）。
        //
        // 8.3.1 又补了两条（用户 2026-09-30："我点了这个按钮以后屏幕没有灰下来"）：
        //   · 点格子 = **只出模式条**（还不进取景）；
        //   · 点模式段 = **进入取景**（遮罩铺上，屏幕灰下来）；Esc 退出并**还给上一个工具**。
        {
            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(150);
            var cap = ui.CellRectForTest(9);
            ClickPhysical((cap.MinX + cap.MaxX) * 0.5f * DpiScale,
                          (cap.MinY + cap.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("点「截屏」真的切到截图工具", Tool == Tool.Capture, $"工具 = {Tool}");
            Check("截屏那一格亮起来（点了有反馈）", ui.CellActiveForTest(9),
                  $"截屏格高亮 = {ui.CellActiveForTest(9)}");
            Check("点格子**先不进取景**（8.3.1：出模式条，屏幕还没灰）",
                  !CaptureActive, $"取景 = {CaptureActive}");

            // 2026-12-10：截屏改用属性卡片（无标题栏）——再点一下截屏格开卡片。
            // 卡片里是 **[截图][隐窗截图][全屏截图]**；粘贴不放进截屏卡（2026-12-10 用户定）。
            for (int attempt = 0; attempt < 4 && !ui.CardOpenForTest; attempt++)
            {
                ClickPhysical((cap.MinX + cap.MaxX) * 0.5f * DpiScale,
                              (cap.MinY + cap.MaxY) * 0.5f * DpiScale - attempt);
                SettleFrames(300);
            }
            Check("截屏格第二下 = 打开属性卡片", ui.CardOpenForTest,
                  $"卡片 = {ui.CardOpenForTest}");
            var segDirect = ui.CardCaptureSegRectForTest(0);
            var segHidden = ui.CardCaptureSegRectForTest(1);
            Check("截屏卡片：无标题栏，两条截法（0 宽 = 没接上）",
                  segDirect.MaxX - segDirect.MinX > 60f && segHidden.MinX > segDirect.MaxX - 1f
                  && MathF.Abs((segHidden.MaxX - segHidden.MinX) - (segDirect.MaxX - segDirect.MinX)) < 1f,
                  $"截图 {segDirect.MaxX - segDirect.MinX:F0} 宽，"
                  + $"隐窗 {segHidden.MaxX - segHidden.MinX:F0} 宽");

            void EscKey()
            {
                Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYDOWN,
                                   new IntPtr(0x1B), IntPtr.Zero);
                SettleFrames(400);
            }

            // 第一段「截图」= 进屋（整屏灰下来）
            ClickPhysical((segDirect.MinX + segDirect.MaxX) * 0.5f * DpiScale,
                          (segDirect.MinY + segDirect.MaxY) * 0.5f * DpiScale);
            SettleFrames(450);
            Check("点「截图」：**进入取景**（遮罩铺上）",
                  CaptureActive && !CaptureAdjusting && Tool == Tool.Capture,
                  $"取景={CaptureActive} 调整={CaptureAdjusting} 工具={Tool}");
            Check("点「截图」→ hideInk = false",
                  !Host.State.CaptureHideInk, $"hideInk = {Host.State.CaptureHideInk}");
            EscKey();
            Check("Esc 退出取景：**还给进来之前的工具**",
                  !CaptureActive && Tool == Tool.Pen,
                  $"取景={CaptureActive}，工具={Tool}（期望 Pen）");

            // 第二段「隐藏窗口截图」= 进屋 + hideInk = true。
            // 取景刚退出时界面还在淡入，合成点击容易掉到画布上：直接开卡片点段。
            Host.Commands.SetTool(Tool.Capture);
            ui.SelectBandCellForTest(9);
            ui.OpenBandCardForTest();
            SettleFrames(250);
            segHidden = ui.CardCaptureSegRectForTest(1);
            ClickPhysical((segHidden.MinX + segHidden.MaxX) * 0.5f * DpiScale,
                          (segHidden.MinY + segHidden.MaxY) * 0.5f * DpiScale);
            SettleFrames(450);
            Check("点「隐藏窗口截图」：进入取景 + hideInk = true",
                  CaptureActive && Host.State.CaptureHideInk,
                  $"取景={CaptureActive}，hideInk = {Host.State.CaptureHideInk}");
            EscKey();
            Check("Esc 再退一次（截图模式不粘手）", !CaptureActive && Tool == Tool.Pen,
                  $"取景={CaptureActive}，工具={Tool}");

            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(150);
        }

        // ---- ⑥.5 主条垃圾桶（清空当前页）与选择条的全选 ----
        //
        // 2026-11-15 用户定：橡皮带不再有「清空」，清屏统一走主条垃圾桶（单击 + 可撤销）；
        // 全选仍挂在选择那条。
        {
            Doc.Clear();
            Doc.ClearHistory();
            for (int i = 0; i < 3; i++)
            {
                var s = new Stroke
                {
                    Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                    Color = new Color4(0f, 0f, 0f, 1f), Width = 6f,
                };
                s.AddPoint(_virtualX + 300 + i * 40, _virtualY + 300, 1f, 0);
                s.AddPoint(_virtualX + 380 + i * 40, _virtualY + 340, 1f, 1);
                Doc.AddStroke(s);
            }
            // 再补一笔**洋红**的：专供"屏幕像素"核对。清屏之后墨必须真的从屏幕上消失。
            float magX = _virtualX + 900f, magY = _virtualY + 620f;
            var magStroke = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                Color = new Color4(1f, 0f, 1f, 1f), Width = 26f * DpiScale,
            };
            magStroke.AddPoint(magX - 200f, magY, 1f, 0);
            magStroke.AddPoint(magX + 200f, magY, 1f, 1);
            Doc.AddStroke(magStroke);
            SettleFrames(150);
            SettleFrames(300);
            int inkBefore = ScreenProbe.CountMagenta((int)magX - 240, (int)magY - 40, 480, 80);
            Check("清空前：洋红那笔在屏幕上", inkBefore > 300, $"{inkBefore} 像素");

            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(200);
            int bandBefore = ui.BandCellForTest;
            var trash = ui.CellRectForTest(15);
            Check("完整档主条有垃圾桶", !trash.IsEmpty,
                  $"垃圾桶格 = {trash.MinX:F0},{trash.MinY:F0}");

            int before = Doc.Strokes.Count;
            ClickPhysical((trash.MinX + trash.MaxX) * 0.5f * DpiScale,
                          (trash.MinY + trash.MaxY) * 0.5f * DpiScale);
            SettleFrames(300);
            Check("点垃圾桶：清空当前页", Doc.Strokes.Count == 0,
                  $"笔画 {before} → {Doc.Strokes.Count}");
            Check("点垃圾桶：不换工具、不挪设置条",
                  Tool == Tool.Pen && ui.BandCellForTest == bandBefore,
                  $"工具 = {Tool}，色带格 {bandBefore} → {ui.BandCellForTest}");

            // **屏幕上也得干净**：文档空了、屏幕还留着墨，是最容易被忽略的旧 bug。
            int inkAfter = ScreenProbe.CountMagenta((int)magX - 240, (int)magY - 40, 480, 80);
            Check("清空之后**屏幕上**也干净了（不然就是'墨迹卡住'）", inkAfter < 40,
                  $"{inkBefore} → {inkAfter} 像素");

            Host.Commands.Undo();
            SettleFrames(250);
            Check("垃圾桶清空能撤销回来（不是不可逆的破坏）", Doc.Strokes.Count == before,
                  $"撤销后 {Doc.Strokes.Count} 笔");
            int inkUndo = ScreenProbe.CountMagenta((int)magX - 240, (int)magY - 40, 480, 80);
            Check("撤销之后墨回到屏幕上", inkUndo > 300, $"{inkAfter} → {inkUndo} 像素");

            // 全选：挂在选择卡片的动作行
            Host.Commands.SetTool(Tool.Marquee);
            ui.SelectBandCellForTest(8);
            ui.OpenBandCardForTest();
            SettleFrames(200);
            var act2 = ui.CardSelectActionRectForTest(0);
            Check("选择卡片有「全选」", act2.MaxX - act2.MinX > 40f,
                  $"动作按钮宽 {act2.MaxX - act2.MinX:F0}");

            Doc.Selected.Clear();
            ClickPhysical((act2.MinX + act2.MaxX) * 0.5f * DpiScale,
                          (act2.MinY + act2.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("点「全选」：选中的条数 = 笔画数",
                  Doc.Selected.Count == Doc.Strokes.Count && Doc.Selected.Count > 0,
                  $"选中 {Doc.Selected.Count} / 笔画 {Doc.Strokes.Count}");

            // 动作三连（全选 / 复制 / 粘贴）从左到右排、不重叠
            bool threeInRow = true;
            var prev = act2;
            for (int i = 1; i < 3; i++)
            {
                var r = ui.CardSelectActionRectForTest(i);
                threeInRow &= r.MaxX > r.MinX && r.MinX >= prev.MaxX - 0.5f;
                prev = r;
            }
            Check("选择卡片动作是「全选 / 复制 / 粘贴」三连",
                  threeInRow && act2.MaxX > act2.MinX,
                  $"最后到 {prev.MaxX:F0}");
            ui.CloseCardOverlaysForTest();
            SettleFrames(120);
        }

        // ---- ⑥.6 撤销/重做的**灰度**（用户 2026-09-17："撤销重做灰度"）----
        {
            Doc.Clear();
            Doc.ClearHistory();
            InvalidateUi();
            SettleFrames(250);
            Check("栈空：撤销和重做都压暗",
                  ui.CellUnavailableForTest(12) && ui.CellUnavailableForTest(13),
                  $"撤销压暗 = {ui.CellUnavailableForTest(12)}，重做压暗 = {ui.CellUnavailableForTest(13)}");

            var s1 = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                Color = new Color4(0f, 0f, 0f, 1f), Width = 6f,
            };
            s1.AddPoint(_virtualX + 400, _virtualY + 400, 1f, 0);
            s1.AddPoint(_virtualX + 500, _virtualY + 420, 1f, 1);
            Doc.AddStroke(s1);
            InvalidateUi();
            SettleFrames(250);
            Check("画一笔之后：撤销亮、重做仍暗",
                  !ui.CellUnavailableForTest(12) && ui.CellUnavailableForTest(13),
                  $"撤销压暗 = {ui.CellUnavailableForTest(12)}，重做压暗 = {ui.CellUnavailableForTest(13)}");

            Host.Commands.Undo();
            SettleFrames(250);
            Check("撤销之后：重做亮起来",
                  ui.CellUnavailableForTest(12) && !ui.CellUnavailableForTest(13),
                  $"撤销压暗 = {ui.CellUnavailableForTest(12)}，重做压暗 = {ui.CellUnavailableForTest(13)}");
            Doc.Clear();
            Doc.ClearHistory();
            InvalidateUi();
            SettleFrames(150);
        }

        // ---- ⑥.8 白板 ☰ →「白板背景…」二级浮层（2026-12-10）----
        //
        // 旧白板色带（翻页器 + 板色 + 底纹 + 间距）整块删除；属性全部进 PptBar 的 ☰。
        // 这里验：菜单 5 项、二级浮层、6 板色 / 3 底纹 / 5 不透明度 / 5 间距。
        {
            Host.Commands.SetBoard(false);
            Host.Commands.SetBoardPattern(0, 40f);
            Host.Commands.SetBoardOpacity(1f);
            SettleFrames(250);

            var bCell = ui.CellRectForTest(2);
            ClickPhysical((bCell.MinX + bCell.MaxX) * 0.5f * DpiScale,
                          (bCell.MinY + bCell.MaxY) * 0.5f * DpiScale);
            SettleFrames(300);
            Check("点白板格：开板（不再长旧色带）", BoardOn,
                  $"板开 = {BoardOn}，色带格 = {ui.BandCellForTest}");

            var barBg = PptBarRect();
            var menuCell = PptBar.MergedMenuCell(barBg, UiUnit, BarHasZoom, PptBarVertical);
            PptBarPointerDown((menuCell.MinX + menuCell.MaxX) * 0.5f,
                              (menuCell.MinY + menuCell.MaxY) * 0.5f);
            SettleFrames(150);
            Check("白板 ☰：5 项，第一项「白板背景…」",
                  PptMenuOpen && PptMenuItemCount == 5 && PptMenuItemText(0) == "白板背景…",
                  $"菜单 = {PptMenuOpen}，项数 = {PptMenuItemCount}，首项 = {PptMenuItemText(0)}");

            PptMenuItemRectAt(0, out var bgItem);
            PptBarPointerDown((bgItem.MinX + bgItem.MaxX) * 0.5f,
                              (bgItem.MinY + bgItem.MaxY) * 0.5f);
            SettleFrames(150);
            Check("点「白板背景…」：开二级浮层", PptBoardBgOpen, $"浮层 = {PptBoardBgOpen}");

            PptBoardBgRect(out var bgRect);
            bool inside = true;
            for (int i = 0; i < InkPalette.BoardPresets.Length; i++)
            {
                PptBoardBgColorRectAt(i, out var c);
                inside &= c.MinX >= bgRect.MinX - 0.5f && c.MaxX <= bgRect.MaxX + 0.5f
                       && c.MinY >= bgRect.MinY - 0.5f && c.MaxY <= bgRect.MaxY + 0.5f;
            }
            for (int i = 0; i < 4; i++)
            {
                PptBoardBgPatternRectAt(i, out var p);
                inside &= p.MinX >= bgRect.MinX - 0.5f && p.MaxX <= bgRect.MaxX + 0.5f
                       && p.MinY >= bgRect.MinY - 0.5f && p.MaxY <= bgRect.MaxY + 0.5f;
            }
            for (int i = 0; i < 5; i++)
            {
                PptBoardBgOpacityRectAt(i, out var o);
                PptBoardBgSpacingRectAt(i, out var s);
                inside &= o.MinX >= bgRect.MinX - 0.5f && o.MaxX <= bgRect.MaxX + 0.5f
                       && o.MinY >= bgRect.MinY - 0.5f && o.MaxY <= bgRect.MaxY + 0.5f
                       && s.MinX >= bgRect.MinX - 0.5f && s.MaxX <= bgRect.MaxX + 0.5f
                       && s.MinY >= bgRect.MinY - 0.5f && s.MaxY <= bgRect.MaxY + 0.5f;
            }
            Check("白板背景浮层：6 色 3×2 + 4 底纹 + 5 不透明度 + 5 间距都在框内",
                  inside, $"浮层 {bgRect.MaxX - bgRect.MinX:F0}×{bgRect.MaxY - bgRect.MinY:F0}");

            PptBoardBgPatternRectAt(1, out var lines1);
            PptBarPointerDown((lines1.MinX + lines1.MaxX) * 0.5f, (lines1.MinY + lines1.MaxY) * 0.5f);
            Check("点「横线」：底纹 = 横线", Host.State.BoardPattern == 2,
                  $"底纹 = {Host.State.BoardPattern}");

            PptBoardBgPatternRectAt(3, out var dots);
            PptBarPointerDown((dots.MinX + dots.MaxX) * 0.5f, (dots.MinY + dots.MaxY) * 0.5f);
            Check("点「点阵」：底纹 = 点阵", Host.State.BoardPattern == 3,
                  $"底纹 = {Host.State.BoardPattern}");

            PptBoardBgOpacityRectAt(4, out var op40);
            PptBarPointerDown((op40.MinX + op40.MaxX) * 0.5f, (op40.MinY + op40.MaxY) * 0.5f);
            Check("点 40%：板面不透明度 = 40%", MathF.Abs(Host.State.BoardOpacity - 0.40f) < 0.02f,
                  $"不透明度 = {Host.State.BoardOpacity:F2}");

            PptBoardBgSpacingRectAt(4, out var step96);
            PptBarPointerDown((step96.MinX + step96.MaxX) * 0.5f, (step96.MinY + step96.MaxY) * 0.5f);
            Check("点 96：底纹间距 = 96", MathF.Abs(Host.State.BoardPatternStep - 96f) < 0.5f,
                  $"间距 = {Host.State.BoardPatternStep:F0}");

            PptBoardBgColorRectAt(3, out var deepBlue);
            PptBarPointerDown((deepBlue.MinX + deepBlue.MaxX) * 0.5f,
                              (deepBlue.MinY + deepBlue.MaxY) * 0.5f);
            var wantBlue = InkPalette.BoardPresets[3].Color;
            Check("点深蓝：板色跟着变、板仍开着",
                  BoardOn
                  && MathF.Abs(Host.State.BoardColor.R - wantBlue.R) < 0.02f
                  && MathF.Abs(Host.State.BoardColor.G - wantBlue.G) < 0.02f
                  && MathF.Abs(Host.State.BoardColor.B - wantBlue.B) < 0.02f,
                  $"板色 = {Host.State.BoardColor}");

            PptBarPointerDown((menuCell.MinX + menuCell.MaxX) * 0.5f,
                              (menuCell.MinY + menuCell.MaxY) * 0.5f);
            SettleFrames(150);
            Check("再点 ☰：菜单和二级浮层一起收起", !PptMenuOpen,
                  $"菜单 = {PptMenuOpen}");
            Host.Commands.SetBoardColor(InkPalette.BoardPresets[0].Color);
            Host.Commands.SetBoardPattern(0, 40f);
            Host.Commands.SetBoardOpacity(1f);
            Host.Commands.SetBoard(false);
            SettleFrames(250);
        }

        // ---- ⑥.10 白板格：**纯开关**（2026-12-10 起，两下循环）----
        //
        // 白板属性搬进 ☰ 后，这一格不再"第二下把色带拿过来、第三下关板"：
        // 点一下开板，再点一下关板。板色一下都不许变。
        {
            var penCellA = ui.CellRectForTest(3);
            ClickPhysical((penCellA.MinX + penCellA.MaxX) * 0.5f * DpiScale,
                          (penCellA.MinY + penCellA.MaxY) * 0.5f * DpiScale);
            SettleFrames(200);
            Host.Commands.SetBoard(false);
            Host.Commands.SetBoardColor(InkPalette.BoardPresets[0].Color);
            SettleFrames(250);

            bool SameBoard(Color4 a, Color4 b) =>
                MathF.Abs(a.R - b.R) < 0.02f && MathF.Abs(a.G - b.G) < 0.02f
                && MathF.Abs(a.B - b.B) < 0.02f;
            void ClickBoardCell()
            {
                var c = ui.CellRectForTest(2);
                ClickPhysical((c.MinX + c.MaxX) * 0.5f * DpiScale,
                              (c.MinY + c.MaxY) * 0.5f * DpiScale);
                SettleFrames(300);
            }

            ClickBoardCell();
            Check("① 板关着时点白板格：开板（工具/色带不动）",
                  BoardOn && Tool == Tool.Pen && ui.BandCellForTest == 3
                  && SameBoard(Host.State.BoardColor, InkPalette.BoardPresets[0].Color),
                  $"板开 = {BoardOn}，工具 = {Tool}，色带格 = {ui.BandCellForTest}");

            ClickBoardCell();
            Check("② 板开着时再点：关板", !BoardOn, $"板开 = {BoardOn}");

            ClickBoardCell();
            Check("③ 关着再点：又开板（两下循环）", BoardOn, $"板开 = {BoardOn}");

            Check("全程板色没被动过", SameBoard(Host.State.BoardColor, InkPalette.BoardPresets[0].Color),
                  $"板色 = {Host.State.BoardColor}");

            Host.Commands.SetBoard(false);
            SettleFrames(200);
        }

        // ---- ⑥.11 笔 / 荧光笔：**已经是它了，再点一下换下一个颜色**（用户 2026-09-27 定）----
        //
        // 同一天还定了另一件事，在这里一起验：**荧光笔用自己的一张亮色表**
        //（不再和笔共用一套色相——那样能选到"黑/灰"，画出来只是一道灰道道）。
        {
            // "两个颜色算同一个"——口径和 FullUi.SameColor 一致（阈值 0.02）
            bool SameCol(Color4 a, Color4 b) =>
                MathF.Abs(a.R - b.R) < 0.02f && MathF.Abs(a.G - b.G) < 0.02f
                && MathF.Abs(a.B - b.B) < 0.02f;

            var penPal = InkUi.Tokens.Palette;                 // 笔那张（8 个）

            // 起手：把色带挪到别格（点橡皮），再把笔色设成新表第 1 个（黑）
            var offCell = ui.CellRectForTest(6);
            ClickPhysical((offCell.MinX + offCell.MaxX) * 0.5f * DpiScale,
                          (offCell.MinY + offCell.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Host.Commands.SetColor(penPal[0].Color);
            SettleFrames(200);

            // 这一下**只把色带拿过来，不换色**（"把笔拿回来"不能被悄悄换色）
            var penC1 = ui.CellRectForTest(3);
            ClickPhysical((penC1.MinX + penC1.MaxX) * 0.5f * DpiScale,
                          (penC1.MinY + penC1.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("色带不在笔格时点笔格：色带过来、**颜色不动**",
                  ui.BandCellForTest == 3 && SameCol(Host.State.PaletteBase, penPal[0].Color),
                  $"色带在第 {ui.BandCellForTest} 格（应是 3），颜色 {Host.State.PaletteBase}");

            // 2026-12-09：笔改成属性卡片后，"再点一下"不再循环换色，而是开/关卡片。
            // 这一下也绝不能顺手改色（老师点开设置不该把笔色弄丢）。
            var penC2 = ui.CellRectForTest(3);
            ClickPhysical((penC2.MinX + penC2.MaxX) * 0.5f * DpiScale,
                          (penC2.MinY + penC2.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("已经是笔、再点一下：打开属性卡片（不换色）",
                  ui.CardOpenForTest && SameCol(Host.State.PaletteBase, penPal[0].Color),
                  $"卡片 = {ui.CardOpenForTest}，颜色 {Host.State.PaletteBase}");
            Check("卡片打开时色带仍是一条线（不长成设置条）",
                  !ui.RailOpenForTest, $"张开 = {ui.RailOpenForTest}");

            // 再点一下同一格 = 关卡片（toggle），给后面的荧光笔用例留干净状态
            var penC3 = ui.CellRectForTest(3);
            ClickPhysical((penC3.MinX + penC3.MaxX) * 0.5f * DpiScale,
                          (penC3.MinY + penC3.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("再点一下同一格：卡片关闭", !ui.CardOpenForTest,
                  $"卡片 = {ui.CardOpenForTest}");

            // ---- 荧光笔：独立的那张亮色表（8 色，卡片） ----
            var keepPen = Host.State.PaletteBase;              // 记下笔色，等下要比

            var hlC1 = ui.CellRectForTest(4);
            ClickPhysical((hlC1.MinX + hlC1.MaxX) * 0.5f * DpiScale,
                          (hlC1.MinY + hlC1.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("切到荧光笔：工具切换、卡片先不开（第一下只切工具）",
                  Tool == Tool.Highlighter && ui.BandCellForTest == 4 && !ui.CardOpenForTest,
                  $"工具 = {Tool}，格 = {ui.BandCellForTest}，卡片 = {ui.CardOpenForTest}");

            // 再点一下：打开荧光笔属性卡片（8 色 / 5 档粗细 / 5 档浓度）
            var hlC2 = ui.CellRectForTest(4);
            ClickPhysical((hlC2.MinX + hlC2.MaxX) * 0.5f * DpiScale,
                          (hlC2.MinY + hlC2.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("荧光笔再点一下：打开属性卡片（8 色）",
                  ui.CardOpenForTest && ui.CardSwatchCountForTest == 8,
                  $"卡片 = {ui.CardOpenForTest}，色片 = {ui.CardSwatchCountForTest}");

            // 点卡片里一个不是当前选中的色位：换荧光色
            int target = Host.State.HighlighterSwatchSelected == 1 ? 2 : 1;
            var hlSw = ui.CardSwatchRectForTest(target);
            ClickPhysical((hlSw.MinX + hlSw.MaxX) * 0.5f * DpiScale,
                          (hlSw.MinY + hlSw.MaxY) * 0.5f * DpiScale);
            SettleFrames(150);
            var hlCols = Host.State.HighlighterSwatchColors;
            var wantHl = hlCols != null && target < hlCols.Length ? hlCols[target] : default;
            Check("卡片点色片换荧光笔颜色",
                  SameCol(Host.State.PaletteBase, wantHl),
                  $"期望 {wantHl}，实际 {Host.State.PaletteBase}");

            // 换荧光笔的颜色**不许带着笔的颜色一起变**（两套色各记各的）
            var backPen = ui.CellRectForTest(3);
            ClickPhysical((backPen.MinX + backPen.MaxX) * 0.5f * DpiScale,
                          (backPen.MinY + backPen.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("换荧光笔的颜色**不影响笔的颜色**（两套各记各的）",
                  ui.BandCellForTest == 3 && SameCol(Host.State.PaletteBase, keepPen),
                  $"笔色应还是 {keepPen}，实际 {Host.State.PaletteBase}，格 {ui.BandCellForTest}");

            // 关掉卡片（再点一次笔格），收尾
            ClickPhysical((backPen.MinX + backPen.MaxX) * 0.5f * DpiScale,
                          (backPen.MinY + backPen.MaxY) * 0.5f * DpiScale);
            SettleFrames(200);

            Host.Commands.SetTool(Tool.Pen);
            Host.Commands.SetColor(InkPalette.PenDefault);     // 收尾：回到默认红
            SettleFrames(200);
        }

        // ---- ⑥.12 选择格：**已经是它了，再点一下换下一档** ＋ **双击 = 全选**（用户 2026-09-27 定）----
        //
        // 和笔 / 荧光笔"再点一下换个颜色"是同一条规矩，只是这里换的是**选择方式**
        //（矩形框选 ←→ 自由套索，见 FullUi.CycleSelectMode）。
        //
        // 双击全选照的是 InkClass 那个"经典交互"（它那边 500ms 内双击选择图标 = 全选）。
        // 能跟"单击换档"共存**全靠只有两档**：连点两下正好转两圈回到原档，
        // 所以双击的净效果就是"全选、模式没动"——这一条也断言了（不然以后加第三档会静默出错）。
        {
            // "快击"：两次之间的间隔必须**真的**小于 500ms（`NowMs` 是真实秒表）。
            // 而 `ClickPhysical` 一次就要 460ms（80+60+320），两次相距 920ms —— 判不出双击。
            // 所以双击这件事得用这个 45ms 一发的版本（单发之间照旧用 ClickPhysical ＋ 补时间）。
            void ClickFast(float px, float py)
            {
                SendMouse((int)px, (int)py, 0);                           SettleFrames(15);
                SendMouse((int)px, (int)py, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(15);
                SendMouse((int)px, (int)py, Native.MOUSEEVENTF_LEFTUP);   SettleFrames(15);
            }

            // 摆两笔进去：全选才有的可"全"（断言写成"选中的条数 = 总条数"，
            // 不去假设这一刻文档里到底有几条——前面的用例画过东西）。
            Doc.Clear();
            Doc.ClearHistory();
            for (int k = 0; k < 2; k++)
            {
                var line = new Stroke
                {
                    Tool = Tool.Pen, Color = new Color4(0, 0, 0, 1), Width = 6f * DpiScale,
                };
                float ly = VirtualScreen.MinY + 300f + k * 120f;
                for (int i = 0; i <= 60; i++)
                    line.AddPoint(VirtualScreen.MinX + 300f + i * 4f, ly, 0.5f, i);
                Doc.AddStroke(line);
            }
            Doc.Selected.Clear();
            SettleFrames(250);

            var selCell = ui.CellRectForTest(8);
            float sxSel = (selCell.MinX + selCell.MaxX) * 0.5f * DpiScale;
            float sySel = (selCell.MinY + selCell.MaxY) * 0.5f * DpiScale;

            // 起手：色带在**笔**那一格（"从别的工具进来"这一种）
            ui.SelectBandCellForTest(3);
            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(200);
            Host.Commands.SetSelectMode(SelectMode.Rect);
            SettleFrames(200);

            // 第一下：从别的工具进来 → 只切工具，**不换档**
            ClickPhysical(sxSel, sySel);
            SettleFrames(400);                       // 把和下一击的间隔拉过 500ms（别被当成双击）
            Check("选择格第一下（从别的工具进来）：只切到选择工具，**档位不动**",
                  Host.State.Tool == Tool.Marquee && Host.State.SelectMode == SelectMode.Rect,
                  $"工具 {Host.State.Tool}，档 {Host.State.SelectMode}（期望 Rect）");

            // [2026-10-05 用户定] 已经是选择工具、再点一下（或按 Ctrl+M）**不再换档**：
            // 爱用矩形的一直用矩形、爱用套索的一直用套索；子类型去上带那两段里选。
            ClickPhysical(sxSel, sySel);
            SettleFrames(400);
            Check("已经是选择工具、再点一下：**档位不动**（不再矩形↔套索）",
                  Host.State.SelectMode == SelectMode.Rect,
                  $"档 {Host.State.SelectMode}（期望 Rect）");

            // 正路：上带里那一段才是切子类型的地方（用命令通道模拟上带点击，
            // 上带分段本身的点击自检见下面的 ⑥.13）。
            Host.Commands.SetSelectMode(SelectMode.Lasso);
            SettleFrames(200);
            Check("上带切套索：档位跟着变", Host.State.SelectMode == SelectMode.Lasso,
                  $"档 {Host.State.SelectMode}（期望 Lasso）");
            Host.Commands.SetSelectMode(SelectMode.Rect);
            SettleFrames(200);

            // ---- 双击 = 全选 ----
            var modeBeforeDbl = Host.State.SelectMode;
            int strokeCount = Doc.Strokes.Count;
            ClickFast(sxSel, sySel);
            ClickFast(sxSel, sySel);
            SettleFrames(300);
            Check("双击选择格 = **全选**",
                  strokeCount > 0 && Doc.Selected.Count == strokeCount,
                  $"选中 {Doc.Selected.Count} / 共 {strokeCount} 条");

            Check("双击全选不动档位", Host.State.SelectMode == modeBeforeDbl,
                  $"档 {modeBeforeDbl} → {Host.State.SelectMode}（期望没变）");

            // 边界：**中间点了别的格子，双击序列要断掉**。
            // 三下挨得再近也不能算"对选择格的双击"——不这么守的话，
            // 老师只是在"选择格 / 笔格"之间来回看一眼，就被全选了。
            Doc.Selected.Clear();
            SettleFrames(150);
            ClickFast(sxSel, sySel);                                   // 选择格（第 1 下）
            var penCellDbl = ui.CellRectForTest(3);
            ClickFast((penCellDbl.MinX + penCellDbl.MaxX) * 0.5f * DpiScale,
                      (penCellDbl.MinY + penCellDbl.MaxY) * 0.5f * DpiScale);   // 摸一下笔格
            ClickFast(sxSel, sySel);                                   // 又回选择格
            SettleFrames(250);
            Check("中间点过别的格子 → 双击序列断掉（不会误全选）",
                  Doc.Selected.Count == 0, $"选中 {Doc.Selected.Count} 条（期望 0）");

            // 收尾：清掉选中、回到笔（选中态会叫出选中操作条，别带给后面的用例）
            Doc.Selected.Clear();
            Host.Commands.SetTool(Tool.Pen);
            ui.CloseCardOverlaysForTest();       // 选择卡可能还开着，换工具时别带给下一段
            SettleFrames(250);
        }

        // ---- ⑥.7 白板和穿透**互斥**（用户 2026-09-17 问："鼠标和白板是不是也应该互斥"）----
        //
        // 该互斥：白板是不透明的一层，穿透是"点击落到下层程序"——两个一起开着，
        // 老师看到的是白板、点到的却是白板下面那个看不见的窗口。
        {
            Host.Commands.SetBoard(true);
            SettleFrames(200);
            Host.Commands.SetPassThrough(true);
            SettleFrames(250);
            Check("开穿透 → 白板自动关掉",
                  !BoardOn && Host.State.PassThrough,
                  $"板开 = {BoardOn}，穿透 = {Host.State.PassThrough}");

            Host.Commands.SetBoard(true);
            SettleFrames(300);
            Check("开白板 → 穿透自动关掉",
                  BoardOn && !Host.State.PassThrough,
                  $"板开 = {BoardOn}，穿透 = {Host.State.PassThrough}");

            // ---- ⑥.7b 退出穿透时的板态恢复（2026-09-30 用户拍板）----
            // 规格：**开关退出**（面板那一格 / Ctrl+Alt+Shift+T）= "回到之前"，板开就恢复；
            //       **换工具退出**（Ctrl+P 等）= "我现在就要写"，板保持关，不能突然盖回来。
            //       （"墨迹不隐藏"是同一批拍板的结果——那一半没有代码改动，无需断言。）
            Host.Commands.SetBoard(true);
            SettleFrames(200);
            Host.Commands.SetPassThrough(true);      // 进穿透：板被自动关，快照"板开"
            SettleFrames(250);
            Host.Commands.SetPassThrough(false);     // 开关退出（和面板格、全局热键同一条路）
            SettleFrames(250);
            Check("开关退出穿透：白板恢复到进穿透之前（开着）",
                  BoardOn && !Host.State.PassThrough,
                  $"板开 = {BoardOn}，穿透 = {Host.State.PassThrough}");

            Host.Commands.SetPassThrough(true);
            SettleFrames(250);
            Host.Commands.SetTool(Tool.Pen);         // 换工具退出（和按 Ctrl+P 同一条路）
            SettleFrames(250);
            Check("换工具退出穿透：白板保持关（不自动盖回来）",
                  !BoardOn && !Host.State.PassThrough && Tool == Tool.Pen,
                  $"板开 = {BoardOn}，穿透 = {Host.State.PassThrough}，工具 = {Tool}");

            Host.Commands.SetBoard(false);
            Host.Commands.SetPassThrough(true);      // 板本来关着：进出穿透不该凭空开板
            SettleFrames(200);
            Host.Commands.SetPassThrough(false);
            SettleFrames(200);
            Check("板本来关着：进出穿透后仍是关着", !BoardOn,
                  $"板开 = {BoardOn}，穿透 = {Host.State.PassThrough}");

            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(200);
        }

        // ---- ⑥.7c 穿透模式下工具键一律不响应（2026-09-30 用户拍板）----
        //
        // 用户原话："开了穿透模式以后，快捷键还能调颜色，但是这个时候它又不是笔，
        // 我感觉这个算 bug。开了穿透模式以后，笔、橡皮这些快捷键应该就没有用了，
        // 等退出穿透模式以后才有用。"
        // 判据：穿透开着时按 Ctrl+P（走同一个命令入口）——不换色、不切工具、也不顺手退穿透；
        // 退出穿透后同一个键立刻恢复。**面板上的工具格不在此列**（点了仍会关穿透，照旧）。
        {
            bool SameCol(Color4 a, Color4 b) =>
                MathF.Abs(a.R - b.R) < 0.02f && MathF.Abs(a.G - b.G) < 0.02f
                && MathF.Abs(a.B - b.B) < 0.02f;

            // ① 是笔：按 Ctrl+P 不许换色
            Host.Commands.SetBoard(false);
            Host.Commands.SetTool(Tool.Pen);
            Host.Commands.SetColor(InkPalette.PenDefault);
            SettleFrames(200);
            var color0 = Host.State.PaletteBase;
            Host.Commands.SetPassThrough(true);
            SettleFrames(200);
            RunActionForTest(KeyAction.ToolPen);
            RunActionForTest(KeyAction.ToolPen);
            SettleFrames(200);
            Check("穿透开着：Ctrl+P 不换色（已经是笔也一样）",
                  Host.State.PassThrough && Tool == Tool.Pen && SameCol(Host.State.PaletteBase, color0),
                  $"穿透 = {Host.State.PassThrough}，工具 = {Tool}，色 {Host.State.PaletteBase}");

            // ② 不是笔：不许切工具、也不许顺手退穿透
            Host.Commands.SetPassThrough(false);
            Host.Commands.SetTool(Tool.Eraser);
            SettleFrames(200);
            Host.Commands.SetPassThrough(true);
            SettleFrames(200);
            RunActionForTest(KeyAction.ToolPen);
            SettleFrames(200);
            Check("穿透开着：Ctrl+P 不切工具、不顺手退穿透",
                  Host.State.PassThrough && Tool == Tool.Eraser,
                  $"穿透 = {Host.State.PassThrough}，工具 = {Tool}");

            // ③ 退出穿透：同一个键立刻恢复
            Host.Commands.SetPassThrough(false);
            SettleFrames(200);
            RunActionForTest(KeyAction.ToolPen);
            SettleFrames(200);
            Check("退出穿透后：Ctrl+P 恢复（切回笔）",
                  !Host.State.PassThrough && Tool == Tool.Pen,
                  $"穿透 = {Host.State.PassThrough}，工具 = {Tool}");

            Host.Commands.SetTool(Tool.Pen);
            SettleFrames(150);
        }

        // 换工具（走引擎那条路，等同按热键）：选择改用属性卡片，点卡片里的模式段。
        Host.Commands.SetTool(Tool.Marquee);
        SettleFrames(150);
        ui.SelectBandCellForTest(8);
        ui.OpenBandCardForTest();           // 卡片开着才点得到分段
        SettleFrames(200);
        var lasso = ui.CardSelectModeRectForTest(1);
        ClickPhysical((lasso.MinX + lasso.MaxX) * 0.5f * DpiScale,
                      (lasso.MinY + lasso.MaxY) * 0.5f * DpiScale);
        Check("点卡片分段切成套索", Host.State.SelectMode == SelectMode.Lasso,
              $"选择方式 = {Host.State.SelectMode}（卡片跟着工具换才点得到）");
        ui.CloseCardOverlaysForTest();
        SettleFrames(120);


        // ---- ⑥.6 放映时白板那一格**仍然只管白板**（用户 2026-09-26 更正：
        //      "取消掉白板区的翻页，白板区不需要 ppt 翻页"）。
        // 这是一条**负向断言**：放映中点两端，命令一条都不许跑到 PPT 上去
        //（PPT 的翻页入口只有底部那两条，见 `--ppttest` ⑧.5）。----
        var pptFake = new PptFakeSource { Showing = true, Slide = 1, SlideId = 101, Total = 5 };

        // ---- ⑥.5 进放映那一刻：面板**自动展开**；没定过位置的回默认处（2026-09-27 定，2027-01-01 改）----
        //
        // 用户原话："PPT 开始播放以后，把它打开放到居中靠底部。"
        // 老师自己拖过（存过盘）的位置进放映不许动，那一半由单测 BarPlace 钉着；这里的
        // SetAnchorForTest 不存盘，走的是"没定过位置"那条路。先人为破坏一下前提（收成球 + 拖到左上角），再进放映——**两条都得被掰回来**。
        //
        // ⚠ 归位目标就是上面 ⑥ 那一段算坐标时所在的**默认位置**，所以 `downX/downY/upX/upY`
        //   （放映中按白板格翻页那几个点）在这之后仍然有效——不是巧合，是同一个 `RawAnchor`。
        ui.SetExpandForTest(0f);
        ui.SetAnchorForTest(new Vector2(work.MinX + 40f, work.MinY + 40f));
        SettleFrames(250);
        Check("（前提）面板已被收成球、并拖到左上角",
              !ui.ExpandedForTest && ui.QueryBounds().MinY < work.MinY + 80f,
              $"展开 = {ui.ExpandedForTest}，占用顶 {ui.QueryBounds().MinY:F0}");

        AttachPptSource(pptFake, watch: false);
        StepPpt();
        SettleFrames(300);
        Check("进放映：引擎进入 PPT 模式", PptMode && PptTotal == 5,
              $"PptMode={PptMode}，{PptSlide}/{PptTotal} 页");

        {
            var pb = ui.BarRectForTest;
            float screenBottom = VirtualScreen.MaxY / DpiScale;
            Check("进放映：面板**自动展开**（一放片笔就出来）",
                  ui.ExpandedForTest, $"展开 = {ui.ExpandedForTest}");
            Check("进放映：没定过位置 → **归到屏幕底边居中**",
                  MathF.Abs(pb.MaxY - (screenBottom - InkUi.Tokens.BottomScreenMargin)) < 1.5f
                  && MathF.Abs((pb.MinX + pb.MaxX) * 0.5f - (work.MinX + work.MaxX) * 0.5f) < 2f,
                  $"条底 {pb.MaxY:F0}（应 {screenBottom - InkUi.Tokens.BottomScreenMargin:F0}），"
                  + $"带子中心 {(pb.MinX + pb.MaxX) * 0.5f:F0}"
                  + $"（应 {(work.MinX + work.MaxX) * 0.5f:F0}）");
        }

        // 聚焦里由缩放菜单进入拖动平移；鼠标格只反映穿透，点击它退出聚焦。
        {
            Tool tool0 = Tool;
            Host.Commands.SetTool(Tool.Pen);
            ToggleFocus();
            SettleFrames(150);
            Check("（前提）放映里进入聚焦，画笔格亮着", FocusActive && ui.CellActiveForTest(3),
                  $"聚焦={FocusActive} 画笔格={ui.CellActiveForTest(3)}");
            RunBarZoomPreset(BarZoomPresetCount - 1);
            SettleFrames(80);
            Check("聚焦里拖动平移：鼠标和画笔格均熄灭",
                  !ui.CellActiveForTest(1) && FocusActive && !ui.CellActiveForTest(3),
                  $"箭头 {ui.CellActiveForTest(1)} 聚焦 {FocusActive} 画笔 {ui.CellActiveForTest(3)}");
            RunBarZoomPreset(BarZoomPresetCount - 1);
            SettleFrames(80);
            Check("聚焦里关掉拖动平移：画笔格亮回来",
                  !ui.CellActiveForTest(1) && ui.CellActiveForTest(3),
                  $"箭头 {ui.CellActiveForTest(1)} 画笔 {ui.CellActiveForTest(3)}");
            FocusZoomAt(2f, 0f, 0f);
            var cursorCell = ui.CellRectForTest(1);
            ClickPhysical((cursorCell.MinX + cursorCell.MaxX) * 0.5f * DpiScale,
                          (cursorCell.MinY + cursorCell.MaxY) * 0.5f * DpiScale);
            SettleFrames(100);
            Check("聚焦里点鼠标：放大退出且箭头格亮",
                  PassThrough && !FocusActive && ui.CellActiveForTest(1) && !ui.CellActiveForTest(3),
                  $"穿透={PassThrough} 聚焦={FocusActive} 箭头格={ui.CellActiveForTest(1)}");
            Host.Commands.SetTool(tool0);
            SettleFrames(150);
        }

        // 聚焦里拿「选择」工具：拖画布 = 平移，但工具条上的格子必须还能点。
        //（个人版 2026-12-01 实测：平移判定原先排在最前面，把工具条上的点击也当成平移，
        //  表现是"聚焦模式里选择按钮点不动"。真鼠标点一下画笔格做回归。）
        {
            Tool tool0 = Tool;
            Host.Commands.SetTool(Tool.Marquee);
            ToggleFocus();
            SettleFrames(150);
            var penCellF = ui.CellRectForTest(3);
            ClickPhysical((penCellF.MinX + penCellF.MaxX) * 0.5f * DpiScale,
                          (penCellF.MinY + penCellF.MaxY) * 0.5f * DpiScale);
            Check("聚焦 + 选择工具：工具条上的「画笔」格点得动（没被当成平移吃掉）",
                  Tool == Tool.Pen && FocusActive && ui.CellActiveForTest(3),
                  $"工具={Tool} 聚焦={FocusActive} 画笔格={ui.CellActiveForTest(3)}");
            ExitFocus("自检");
            Host.Commands.SetTool(tool0);
            SettleFrames(150);
        }

        pptFake.Showing = false;                       // 退出放映
        StepPpt();
        SettleFrames(200);
        Check("退出放映：退出 PPT 模式", !PptMode, $"PptMode={PptMode}");

        Host.Commands.SetBoard(false);
        Host.Commands.SetBoardColor(InkPalette.BoardPresets[0].Color);
        SettleFrames(150);

        // ---- ⑦ 「更多」面板：开合、页签、深色主题、贴边隐藏 ----
        var moreCell = ui.CellRectForTest(14);
        ClickPhysical((moreCell.MinX + moreCell.MaxX) * 0.5f * DpiScale,
                      (moreCell.MinY + moreCell.MaxY) * 0.5f * DpiScale);
        SettleFrames(250);
        var moreRect = ui.MoreRectForTest;
        Check("点「更多」开出中央面板", ui.MoreOpenForTest,
              $"面板 ({moreRect.MinX:F0},{moreRect.MinY:F0})-({moreRect.MaxX:F0},{moreRect.MaxY:F0})");

        var panelWork = ui.WorkAreaForTest;
        Check("面板在主屏工作区正中、且在屏幕内",
              ui.MoreOpenForTest
              && MathF.Abs((moreRect.MinX + moreRect.MaxX) * 0.5f - (panelWork.MinX + panelWork.MaxX) * 0.5f) < 2f
              && MathF.Abs((moreRect.MinY + moreRect.MaxY) * 0.5f - (panelWork.MinY + panelWork.MaxY) * 0.5f) < 2f
              && moreRect.MinX >= _virtualX / DpiScale && moreRect.MaxX <= (_virtualX + _virtualW) / DpiScale,
              $"中心 ({(moreRect.MinX + moreRect.MaxX) * 0.5f:F0},{(moreRect.MinY + moreRect.MaxY) * 0.5f:F0})，"
              + $"工作区中心 ({(panelWork.MinX + panelWork.MaxX) * 0.5f:F0},{(panelWork.MinY + panelWork.MaxY) * 0.5f:F0})");

        // 全屏模态的根：打开期间占用 = 整块屏幕（引擎的命中/裁剪/接输入小窗都按它走）
        var modalBounds = ui.QueryBounds();
        Check("面板打开时占用整块屏幕（全屏模态）",
              MathF.Abs(modalBounds.MinX - ui.ScreenForTest.MinX) < 1f
              && MathF.Abs(modalBounds.MaxX - ui.ScreenForTest.MaxX) < 1f
              && MathF.Abs(modalBounds.MaxY - ui.ScreenForTest.MaxY) < 1f,
              $"占用 {modalBounds.MaxX - modalBounds.MinX:F0}×{modalBounds.MaxY - modalBounds.MinY:F0}，"
              + $"屏幕 {ui.ScreenForTest.MaxX - ui.ScreenForTest.MinX:F0}×{ui.ScreenForTest.MaxY - ui.ScreenForTest.MinY:F0}");

        // 打开面板会把设置条收掉：模态期间它不该再冒出来跟面板抢注意力
        Check("面板打开时设置条已经收掉",
              !ui.RailOpenForTest && MathF.Abs(ui.BandHeightForTest) < 1f,
              $"设置条高 {ui.BandHeightForTest:F0}（普通工具已无上带）");

        // ---- 启动器：格子/底栏逐格点得通（"加一格漏一处"用这条兜住）----
        {
            Check("启动器：打开面板默认停在主页", ui.MorePageForTest == 0, $"页 = {ui.MorePageForTest}");
            bool tilesOk = true;
            // 课堂（计时 / 点名 / 随机一人 / 分贝仪 14 / 使用说明）＋ 墨迹 4（打开 / 回放 /
            // 最近文档 / 组件）＋ 视频展台 13（已预装时）。AI 出题 9 已让位给分贝仪，面板改走自检入口。
            int[] hubCodes = { 0, 1, 2, 4, 5, 7, 8, 12, 13, 14 };
            foreach (int code in hubCodes)
            {
                var t = ui.HubTileRectForTest(code);
                if (t.IsEmpty || t.MinX < moreRect.MinX || t.MaxX > moreRect.MaxX
                    || t.MinY < moreRect.MinY || t.MaxY > moreRect.MaxY) tilesOk = false;
            }
            bool removedOk = ui.HubTileRectForTest(3).IsEmpty && ui.HubTileRectForTest(6).IsEmpty;
            bool bottomOk = true;
            for (int i = 0; i < 5; i++)
            {
                var t = ui.HubBottomRectForTest(i);
                if (t.IsEmpty || t.MaxX > moreRect.MaxX || t.MaxY > moreRect.MaxY) bottomOk = false;
            }
            Check("启动器：精简后格子（课堂＋墨迹 4：打开/回放/最近文档/组件）＋底栏五格都在面板内",
                  tilesOk && removedOk && bottomOk,
                  $"面板 {moreRect.MaxX - moreRect.MinX:F0}×{moreRect.MaxY - moreRect.MinY:F0}，"
                  + $"save/close 已移除={removedOk}");
            Check("启动器：文本框已钉在主条，更多里不再重复",
                  ui.HubTileRectForTest(10).IsEmpty,
                  $"文本框格 = {ui.HubTileRectForTest(10)}");

            // **底栏每一格都必须进命中表**（2026-10-17 紧急修：加第 5 格「退出」时，
            // `MoreHitAt` 的循环还写着 i < 4——格子在、点它等于点空白，用户真机抓到）。
            // 没有用例敢"真点退出"（点了测试进程就退了），所以改钉**命中码**：
            // 每一个格心都必须返回它自己的编号；以后再加/挪格子漏改命中表，这条当场红。
            bool hitOk = true;
            string hitDetail = "5/5";
            for (int i = 0; i < 5; i++)
            {
                var t = ui.HubBottomRectForTest(i);
                int code = ui.MoreHitAtForTest((t.MinX + t.MaxX) * 0.5f, (t.MinY + t.MaxY) * 0.5f);
                if (code != ui.MoreHitBottomBaseForTest + i)
                {
                    hitOk = false;
                    hitDetail = $"第 {i} 格命中码 = {code}（应为 {ui.MoreHitBottomBaseForTest + i}）";
                    break;
                }
            }
            Check("启动器：底栏每一格都进命中表（含第 5 格「退出」）", hitOk, hitDetail);

            // ---- 「最近文档」：主页那条已删除，改成第 7 格的独立页 ----
            // 判据只用"数得出来的东西"：格子文案/可用/位置、主页高度、页内分组条数、
            // 行命中码、面板开关、状态位。写盘类结论尽量放在 --doctest（那边是纯函数）。
            {
                string rdir = Path.Combine(SelfTestTemp.Root, "inkprobe_recent");
                static string TinyPng(string p)
                {
                    try
                    {
                        var d = Path.GetDirectoryName(p);
                        if (!string.IsNullOrEmpty(d)) Directory.CreateDirectory(d);
                        // 1×1 PNG：不需要 GDI+ 写盘，打开时 GDI+ 能读就行。
                        File.WriteAllBytes(p, Convert.FromBase64String(
                            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
                        return p;
                    }
                    catch { return p; }
                }
                string[] rp =
                {
                    TinyPng(Path.Combine(rdir, "二次函数与图像 第 3 课时 课堂练习（学生版）.png")),
                    TinyPng(Path.Combine(rdir, "期中试卷讲解.png")),
                    TinyPng(Path.Combine(rdir, "板书拍照.png")),
                    TinyPng(Path.Combine(rdir, "第四课.png")),
                    TinyPng(Path.Combine(rdir, "作业讲评.png")),
                };
                string[] rpdf =
                {
                    TinyPng(Path.Combine(rdir, "pdf-0 二次函数.pdf")),
                    TinyPng(Path.Combine(rdir, "pdf-1 期中卷.pdf")),
                    TinyPng(Path.Combine(rdir, "pdf-2 第四课.pdf")),
                    TinyPng(Path.Combine(rdir, "pdf-3 作业讲评.pdf")),
                    TinyPng(Path.Combine(rdir, "pdf-4 光的折射.pdf")),
                };
                string[] rppt =
                {
                    TinyPng(Path.Combine(rdir, "slide-0 开学第一课.pptx")),
                    TinyPng(Path.Combine(rdir, "slide-1 复习课.ppsx")),
                };

                // 板书历史指到空临时目录：这一段要能确定地摆出「全空 / 3 份」两种状态
                // （自检模式下本来也在临时目录里，这里只是保证它此刻是空的）。
                string prevHistDir = BoardHistory.DirOverride;
                string histDir = Path.Combine(SelfTestTemp.Root, "inkprobe_recent_history");
                try { if (Directory.Exists(histDir)) Directory.Delete(histDir, true); } catch { /* 有意忽略：清理失败不影响主流程 */ }
                BoardHistory.DirOverride = histDir;

                ui.SeedRecentDocsForTest();
                ui.RefreshRecentPageForTest();
                SettleFrames(260);
                float h0 = ui.MoreHomeHForTest;
                Check("最近文档：两份列表都空 = 全空态（一句话、页高最小）",
                      ui.RecentPageEmptyForTest && ui.MoreRecentPageHForTest < 260f,
                      $"空态={ui.RecentPageEmptyForTest}，页高 {ui.MoreRecentPageHForTest:F0}");
                var t7 = ui.HubTileRectForTest(7);
                var t5 = ui.HubTileRectForTest(5);

                Check("最近文档：第 7 格改名「最近文档」、提示含 PDF / PPT / 板书",
                      ui.HubTileLabelForTest(7) == "最近文档"
                      && ui.HubTileHintForTest(7).Contains("PDF")
                      && ui.HubTileHintForTest(7).Contains("PPT")
                      && ui.HubTileHintForTest(7).Contains("板书"),
                      $"文案={ui.HubTileLabelForTest(7)}，提示={ui.HubTileHintForTest(7)}");
                Check("最近文档：第 7 格始终可用（两份列表都空也亮）",
                      ui.HubTileEnabledForTest(7), "空列表 → 仍可点");
                Check("最近文档：第 7 格在墨迹回放左侧、同一行（方案 B 第二排顺序）",
                      !t7.IsEmpty && !t5.IsEmpty && t7.MinX < t5.MinX
                      && MathF.Abs(t7.MinY - t5.MinY) < 1f,
                      $"墨迹回放 {t5.MinX:F0},{t5.MinY:F0}；最近文档 {t7.MinX:F0},{t7.MinY:F0}");

                // 主页那条已经删掉：墨迹组下方的空白不返回任何「行」命中（旧 210 段）
                ui.SeedRecentDocsForTest(rp[0], rp[1], rp[2]);
                SettleFrames(260);
                int probeHit = ui.MoreHitAtForTest((t7.MinX + t7.MaxX) * 0.5f, t7.MaxY + 20f);
                Check("最近文档：主页那条已经删掉（墨迹组下方没有可点的行）",
                      probeHit == 0, $"旧位置命中码 {probeHit}（应 0 = 空白）");
                Check("最近文档：种 3 条后主页高度完全不变（固定高度）",
                      MathF.Abs(ui.MoreHomeHForTest - h0) < 0.01f && h0 > 100f,
                      $"0 条 {h0:F0} → 3 条 {ui.MoreHomeHForTest:F0}");

                // 点第 7 格 = 面板内换页（不是系统对话框）
                var t7c = ui.HubTileRectForTest(7);
                ClickPhysical((t7c.MinX + t7c.MaxX) * 0.5f * DpiScale,
                              (t7c.MinY + t7c.MaxY) * 0.5f * DpiScale);
                SettleFrames(320);
                Check("最近文档：点第 7 格 → 打开「最近文档」页",
                      ui.MoreOpenForTest && ui.MorePageForTest == 5 && ui.MorePageIdForTest == "more.recent",
                      $"page={ui.MorePageForTest} id={ui.MorePageIdForTest} open={ui.MoreOpenForTest}");
                Check("最近文档：3 张图 = 图片组 3 条、PPT / 板书组 0 条",
                      ui.RecentPageGroupCountForTest(0) == 3
                      && ui.RecentPageGroupCountForTest(1) == 0
                      && ui.RecentPageGroupCountForTest(2) == 0,
                      $"{ui.RecentPageGroupCountForTest(0)} / {ui.RecentPageGroupCountForTest(1)} / {ui.RecentPageGroupCountForTest(2)}");
                Check("最近文档：空组保留组头 + 一行「暂无」（不隐藏、不可点）",
                      ui.RecentPageRowTitleForTest(1, 0) == "暂无"
                      && !ui.RecentPageRowClickableForTest(1, 0)
                      && !ui.RecentPageHeadRectForTest(1).IsEmpty,
                      $"PPT 组首行={ui.RecentPageRowTitleForTest(1, 0)}，组头={ui.RecentPageHeadRectForTest(1)}");

                var rback = ui.MoreBackRectForTest;
                ClickPhysical((rback.MinX + rback.MaxX) * 0.5f * DpiScale,
                              (rback.MinY + rback.MaxY) * 0.5f * DpiScale);
                SettleFrames(220);
                Check("最近文档：返回箭头回启动器", ui.MorePageForTest == 0 && ui.MoreOpenForTest,
                      $"page={ui.MorePageForTest} open={ui.MoreOpenForTest}");

                // ---- 分类 + 每组最多 4 条 + 行命中 ----
                ui.SeedRecentDocsForTest(rpdf[0], rpdf[1], rpdf[2], rpdf[3], rpdf[4], rppt[0], rppt[1]);
                SettleFrames(260);
                var t7d = ui.HubTileRectForTest(7);
                ClickPhysical((t7d.MinX + t7d.MaxX) * 0.5f * DpiScale,
                              (t7d.MinY + t7d.MaxY) * 0.5f * DpiScale);
                SettleFrames(320);
                Check("最近文档：PDF 5 条 / PPT 2 条 → 每组最多 4 条",
                      ui.RecentPageGroupCountForTest(0) == 4
                      && ui.RecentPageGroupCountForTest(1) == 2,
                      $"PDF {ui.RecentPageGroupCountForTest(0)} 条，PPT {ui.RecentPageGroupCountForTest(1)} 条");
                Check("最近文档：分组按最新在前（第一行 = 最新种下的那份）",
                      ui.RecentPageRowTitleForTest(0, 0).Contains("pdf-0", StringComparison.Ordinal)
                      && ui.RecentPageRowTitleForTest(1, 0).Contains("slide-0", StringComparison.Ordinal),
                      $"{ui.RecentPageRowTitleForTest(0, 0)} / {ui.RecentPageRowTitleForTest(1, 0)}");

                var rr1 = ui.RecentPageRowRectForTest(0, 1);
                int code1 = ui.MoreHitAtForTest((rr1.MinX + rr1.MaxX) * 0.5f, (rr1.MinY + rr1.MaxY) * 0.5f);
                var rrPpt = ui.RecentPageRowRectForTest(1, 0);
                int codePpt = ui.MoreHitAtForTest((rrPpt.MinX + rrPpt.MaxX) * 0.5f, (rrPpt.MinY + rrPpt.MaxY) * 0.5f);
                Check("最近文档：页内每一行都进命中表（220 + 组*4 + 行）",
                      code1 == ui.MoreHitRecentPageRowBaseForTest + 1
                      && codePpt == ui.MoreHitRecentPageRowBaseForTest + 4,
                      $"图片组第 2 行={code1}（应 {ui.MoreHitRecentPageRowBaseForTest + 1}），PPT 第 1 行={codePpt}（应 {ui.MoreHitRecentPageRowBaseForTest + 4}）");
                Check("最近文档：最后一行在面板内（不被切、不压底边）",
                      ui.MoreRecentPageHForTest > 420f
                      && ui.RecentPageRowRectForTest(2, 0).MaxY <= ui.MoreRectForTest.MaxY - 8f,
                      $"页高 {ui.MoreRecentPageHForTest:F0}，最后一行底 {ui.RecentPageRowRectForTest(2, 0).MaxY:F0}，面板底 {ui.MoreRectForTest.MaxY:F0}");

                // 点第二行（rp[0]）→ 关面板、真的打开、并提到最前。
                // 只种两份真图片：PDF/PPT 只是"列表里显示"用的假文件，点开会被引擎判成坏文件。
                ui.SeedRecentDocsForTest(rp[1], rp[0]);
                SettleFrames(320);
                var rclick = ui.RecentPageRowRectForTest(0, 1);
                ClickPhysical((rclick.MinX + rclick.MaxX) * 0.5f * DpiScale,
                              (rclick.MinY + rclick.MaxY) * 0.5f * DpiScale);
                SettleFrames(500);
                var rrec = RecentDocs.Parse(Host.GetPref(RecentDocs.PrefKey));
                Check("最近文档：点一行 = 关面板并打开这份文档",
                      !ui.MoreOpenForTest && Host.State.DocOpen,
                      $"面板={ui.MoreOpenForTest} 文档={Host.State.DocOpen} 标题={DocView.Title}");
                Check("最近文档：重开的那份被提到最前",
                      rrec.Count >= 1
                      && string.Equals(System.IO.Path.GetFullPath(rrec[0].PrimaryPath),
                                       System.IO.Path.GetFullPath(rp[0]), StringComparison.OrdinalIgnoreCase),
                      rrec.Count == 0 ? "(空)" : rrec[0].PrimaryPath);
                Host.Commands.CloseDocument();
                SettleFrames(200);

                // ---- 板书组：点一行 = 关面板并打开那份 .inkb ----
                Directory.CreateDirectory(histDir);
                var hpaths = new string[3];
                for (int i = 0; i < hpaths.Length; i++)
                {
                    hpaths[i] = Path.Combine(histDir, $"板书-2026010{i + 1}-090000.inkb");
                    InkFileStore.WriteAtomic(hpaths[i], InkSerializer.SaveStrokes(new List<Stroke>()));
                    File.SetLastWriteTime(hpaths[i], DateTime.Now.AddMinutes(-(i + 1) * 30));
                }
                ui.SeedRecentDocsForTest();          // 只留板书组，便于看清条数
                ui.RefreshRecentPageForTest();
                ui.OpenMoreForTest();
                var t7e = ui.HubTileRectForTest(7);
                ClickPhysical((t7e.MinX + t7e.MaxX) * 0.5f * DpiScale,
                              (t7e.MinY + t7e.MaxY) * 0.5f * DpiScale);
                SettleFrames(320);
                Check("最近文档：板书组读历史目录（3 份 → 3 行）",
                      ui.RecentPageGroupCountForTest(2) >= 3,
                      $"板书 {ui.RecentPageGroupCountForTest(2)} 条");
                Check("最近文档：板书行标题 = 板书 · MM-dd HH:mm",
                      ui.RecentPageRowTitleForTest(2, 0).StartsWith("板书 · ", StringComparison.Ordinal),
                      ui.RecentPageRowTitleForTest(2, 0));

                var hrow = ui.RecentPageRowRectForTest(2, 0);
                ClickPhysical((hrow.MinX + hrow.MaxX) * 0.5f * DpiScale,
                              (hrow.MinY + hrow.MaxY) * 0.5f * DpiScale);
                SettleFrames(500);
                Check("最近文档：点板书记录 = 关面板并打开那份 .inkb",
                      !ui.MoreOpenForTest && InkStatus.Contains("已打开", StringComparison.Ordinal),
                      $"面板={ui.MoreOpenForTest} 状态={InkStatus}");

                // 清场：假历史文件 + 假最近文档都删掉，后面的用例不受影响
                for (int i = 0; i < hpaths.Length; i++)
                {
                    try { File.Delete(hpaths[i]); } catch { /* 有意忽略：清理失败不影响主流程 */ }
                }
                try { Directory.Delete(histDir, true); } catch { /* 有意忽略：清理失败不影响主流程 */ }
                BoardHistory.DirOverride = prevHistDir;
                ui.SeedRecentDocsForTest();
                ui.RefreshRecentPageForTest();
                var moreAgain = ui.CellRectForTest(14);
                ClickPhysical((moreAgain.MinX + moreAgain.MaxX) * 0.5f * DpiScale,
                              (moreAgain.MinY + moreAgain.MaxY) * 0.5f * DpiScale);
                SettleFrames(300);
                Check("最近文档：清场后「更多」还能正常打开",
                      ui.MoreOpenForTest && ui.MorePageForTest == 0,
                      $"面板={ui.MoreOpenForTest} 页={ui.MorePageForTest}");
            }

            // 「日志」格（2026-11-02）：先打开「日志与反馈」页，让用户可选填问题；
            // 空着也能上传。自检档不实际上传，只检查页面和几何。
            var logTile = ui.HubBottomRectForTest(1);
            ClickPhysical((logTile.MinX + logTile.MaxX) * 0.5f * DpiScale,
                          (logTile.MinY + logTile.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("启动器：「日志」格 → 日志与反馈页",
                  ui.MorePageForTest == 3 && ui.MoreOpenForTest,
                  $"page={ui.MorePageForTest} open={ui.MoreOpenForTest}");
            Check("日志页：问题框 / 上传 / 导出都有几何",
                  !ui.LogNoteRectForTest.IsEmpty
                  && !ui.LogUploadRectForTest.IsEmpty
                  && !ui.LogExportRectForTest.IsEmpty,
                  $"note={ui.LogNoteRectForTest} upload={ui.LogUploadRectForTest} export={ui.LogExportRectForTest}");
            var noteRect = ui.LogNoteRectForTest;
            ClickPhysical((noteRect.MinX + noteRect.MaxX) * 0.5f * DpiScale,
                          (noteRect.MinY + noteRect.MaxY) * 0.5f * DpiScale);
            SettleFrames(180);
            Check("日志页：点问题框 = 进入输入", Host.State.LogNoteEditing,
                  $"editing={Host.State.LogNoteEditing}");
            Host.SetLogNoteTextForTest("日志页测试问题：清屏后底部还剩一条");
            Host.Commands.EndLogNoteEdit(true);
            SettleFrames(120);
            Check("日志页：输入内容保存到状态并结束编辑",
                  !Host.State.LogNoteEditing
                  && Host.State.LogNote == "日志页测试问题：清屏后底部还剩一条",
                  $"editing={Host.State.LogNoteEditing} note={Host.State.LogNote}");
            var logBack = ui.MoreBackRectForTest;
            ClickPhysical((logBack.MinX + logBack.MaxX) * 0.5f * DpiScale,
                          (logBack.MinY + logBack.MaxY) * 0.5f * DpiScale);
            SettleFrames(180);
            Check("日志页返回：回启动器", ui.MorePageForTest == 0 && ui.MoreOpenForTest,
                  $"page={ui.MorePageForTest} open={ui.MoreOpenForTest}");

            // 2026-12-18 R8：启动器主页用舒展大卡片 clamp(工作宽×44%, 540, 640)，子页仍 55%。
            float workW = panelWork.MaxX - panelWork.MinX;
            float wantW = workW <= 0f ? 640f : Math.Clamp(workW * 0.44f, 540f, 640f);
            Check("启动器主页宽：舒展大卡片 clamp(工作宽×44%, 540, 640)",
                  MathF.Abs((moreRect.MaxX - moreRect.MinX) - wantW) <= 0.5f,
                  $"宽 {moreRect.MaxX - moreRect.MinX:F0}，期望 {wantW:F0}");

            // 「随机一人」格：关面板 ＋ 点名窗自动开抽，出结果 1.5 秒后自动关
            var oneTile = ui.HubTileRectForTest(2);
            ClickPhysical((oneTile.MinX + oneTile.MaxX) * 0.5f * DpiScale,
                          (oneTile.MinY + oneTile.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("启动器：「随机一人」→ 关面板、点名窗自动开抽",
                  !ui.MoreOpenForTest && Host.State.RollCardOpen && Roll.RollingNow,
                  $"panel={ui.MoreOpenForTest} card={Host.State.RollCardOpen} rolling={Roll.RollingNow}");
            {
                double t1 = NowMs;
                while (Host.State.RollCardOpen && NowMs - t1 < 3000)
                { DrainMessages(); Thread.Sleep(10); Roll.TickForTest(); }
                Check("「随机一人」：出结果后自动关窗", !Host.State.RollCardOpen);
            }

            // 「随机一人」会把面板关掉 —— 计时器格之前先把「更多」重新打开
            {
                var again = ui.CellRectForTest(14);
                ClickPhysical((again.MinX + again.MaxX) * 0.5f * DpiScale,
                              (again.MinY + again.MaxY) * 0.5f * DpiScale);
                SettleFrames(250);
            }

            // 计时器格：点它 = 关面板 ＋ 引擎侧计时窗以**待机态**出现
            var timTile = ui.HubTileRectForTest(0);
            ClickPhysical((timTile.MinX + timTile.MaxX) * 0.5f * DpiScale,
                          (timTile.MinY + timTile.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("启动器：「计时器」→ 关面板、计时窗开着（待机）",
                  !ui.MoreOpenForTest && Host.State.TimerCardOpen && !Host.State.TimerSettingsOpen,
                  $"panel={ui.MoreOpenForTest} card={Host.State.TimerCardOpen}");

            // 计时窗真路：点大圆钮 → 跑；点数字 → 暂停；✕ = 停止并关窗
            var tcard = Timer.CardRect();
            float tunit = Timer.Unit();
            var tcardIn = TimerWin.CardRect(tcard, tunit, false);
            float tlu = TimerWin.Layout(tcardIn, tunit);
            var tstart = TimerWin.BtnRect(tcardIn, tlu, TimerZone.Start);
            ClickPhysical((tstart.MinX + tstart.MaxX) * 0.5f, (tstart.MinY + tstart.MaxY) * 0.5f);
            SettleFrames(250);
            Check("计时窗：点大圆钮 → 跑起来", Host.State.TimerActive,
                  $"active={Host.State.TimerActive}");
            var tval = TimerWin.ValueRect(tcardIn, tlu);
            ClickPhysical((tval.MinX + tval.MaxX) * 0.5f, (tval.MinY + tval.MaxY) * 0.5f);
            SettleFrames(150);
            Check("计时窗：点数字 = 暂停", Host.State.TimerPaused);
            var tstop = TimerWin.BtnRect(tcardIn, tlu, TimerZone.Close);
            ClickPhysical((tstop.MinX + tstop.MaxX) * 0.5f, (tstop.MinY + tstop.MaxY) * 0.5f);
            SettleFrames(150);
            Check("计时窗：✕ = 停止并关窗",
                  !Host.State.TimerCardOpen && !Host.State.TimerActive);
            // 四模式/改时长/到点/最小化/全屏那些细节在 `--timertest` 里逐条验，这里只验"启动器→窗"的真路。

            // 点名格 → 点名窗（待抽态）；抽奖 → 滚动 → 定格；✕ 关窗
            var moreCellB = ui.CellRectForTest(14);
            ClickPhysical((moreCellB.MinX + moreCellB.MaxX) * 0.5f * DpiScale,
                          (moreCellB.MinY + moreCellB.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            var rollTile = ui.HubTileRectForTest(1);
            ClickPhysical((rollTile.MinX + rollTile.MaxX) * 0.5f * DpiScale,
                          (rollTile.MinY + rollTile.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("启动器：「点名」→ 关面板、点名窗开着（待抽）",
                  !ui.MoreOpenForTest && Host.State.RollCardOpen && Host.State.RollSettingsOpen,
                  $"card={Host.State.RollCardOpen} set={Host.State.RollSettingsOpen}");
            var rcard = Roll.CardRect();
            var rdraw = RollWin.DrawRect(rcard, DpiScale);
            ClickPhysical((rdraw.MinX + rdraw.MaxX) * 0.5f, (rdraw.MinY + rdraw.MaxY) * 0.5f);
            Check("点名窗：抽奖后进入滚动", Roll.RollingNow);
            {
                double t2 = NowMs;
                while (Roll.RollingNow && NowMs - t2 < 3000)
                { DrainMessages(); Thread.Sleep(10); Roll.TickForTest(); }
            }
            Check("点名窗：定格出结果", !Roll.RollingNow && Roll.ResultNow.Length > 0,
                  $"结果 {Roll.ResultNow.Length} 条");
            rcard = Roll.CardRect();
            var rclose = RollWin.CloseRect(rcard, DpiScale);
            ClickPhysical((rclose.MinX + rclose.MaxX) * 0.5f, (rclose.MinY + rclose.MaxY) * 0.5f);
            SettleFrames(150);
            Check("点名窗：✕ 关窗", !Host.State.RollCardOpen);

            // 精简后的墨迹分组：不再含「保存…」「关闭文档」，只保留 4 格
            //（打开… / 墨迹回放 / 最近文档 / 组件）
            Host.Commands.Clear();
            SettleFrames(150);
            var moreCell3 = ui.CellRectForTest(14);
            ClickPhysical((moreCell3.MinX + moreCell3.MaxX) * 0.5f * DpiScale,
                          (moreCell3.MinY + moreCell3.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            var saveTile = ui.HubTileRectForTest(3);
            var closeTile = ui.HubTileRectForTest(6);
            var openTile2 = ui.HubTileRectForTest(4);
            var replayTile = ui.HubTileRectForTest(5);
            var recentTile = ui.HubTileRectForTest(7);
            var pluginsTile = ui.HubTileRectForTest(12);
            Check("启动器：墨迹分组精简为 4 格（移除保存…/关闭文档）",
                  ui.MoreOpenForTest && saveTile.IsEmpty && closeTile.IsEmpty
                  && !openTile2.IsEmpty && !replayTile.IsEmpty
                  && !recentTile.IsEmpty && !pluginsTile.IsEmpty,
                  $"save={saveTile.IsEmpty} close={closeTile.IsEmpty} "
                  + $"open={!openTile2.IsEmpty} replay={!replayTile.IsEmpty} "
                  + $"recent={!recentTile.IsEmpty} plugins={!pluginsTile.IsEmpty}");
            ui.CloseMoreForTest();
            SettleFrames(150);

            // 「打开…」（2026-10-16 合并入口）：自检模式 → 关面板 + 状态行说"不弹对话框"
            var moreCellOpen = ui.CellRectForTest(14);
            ClickPhysical((moreCellOpen.MinX + moreCellOpen.MaxX) * 0.5f * DpiScale,
                          (moreCellOpen.MinY + moreCellOpen.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            var openTile = ui.HubTileRectForTest(4);
            ClickPhysical((openTile.MinX + openTile.MaxX) * 0.5f * DpiScale,
                          (openTile.MinY + openTile.MaxY) * 0.5f * DpiScale);
            SettleFrames(200);
            Check("启动器：自检模式点「打开…」→ 关面板、引擎写「不弹对话框」",
                  !ui.MoreOpenForTest && Host.State.InkStatus.Contains("不弹对话框"),
                  $"status={Host.State.InkStatus}");

            // 「设置」格 → 设置子页；返回箭头回启动器
            var moreCellD = ui.CellRectForTest(14);
            ClickPhysical((moreCellD.MinX + moreCellD.MaxX) * 0.5f * DpiScale,
                          (moreCellD.MinY + moreCellD.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            var setTile = ui.HubBottomRectForTest(0);
            Check("启动器：底栏「设置」格命中码 = 底栏基址（区间不与格子串段）",
                  ui.MoreHitForTest((setTile.MinX + setTile.MaxX) * 0.5f, (setTile.MinY + setTile.MaxY) * 0.5f)
                    == ui.MoreHitBottomBaseForTest,
                  $"格 ({setTile.MinX:F0},{setTile.MinY:F0})-({setTile.MaxX:F0},{setTile.MaxY:F0})，"
                  + $"命中 {ui.MoreHitForTest((setTile.MinX + setTile.MaxX) * 0.5f, (setTile.MinY + setTile.MaxY) * 0.5f)}");
            ClickPhysical((setTile.MinX + setTile.MaxX) * 0.5f * DpiScale,
                          (setTile.MinY + setTile.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("启动器：「设置」→ 设置子页", ui.MoreOpenForTest && ui.MorePageForTest == 1,
                  $"page={ui.MorePageForTest}");
            var backBtn = ui.MoreBackRectForTest;
            ClickPhysical((backBtn.MinX + backBtn.MaxX) * 0.5f * DpiScale,
                          (backBtn.MinY + backBtn.MaxY) * 0.5f * DpiScale);
            SettleFrames(200);
            Check("设置子页：返回箭头 → 回启动器", ui.MorePageForTest == 0, $"page={ui.MorePageForTest}");

            // 再回设置子页，供下面几段"行"的用例用；面板换页高度会变，刷新 moreRect
            var setTile2 = ui.HubBottomRectForTest(0);
            ClickPhysical((setTile2.MinX + setTile2.MaxX) * 0.5f * DpiScale,
                          (setTile2.MinY + setTile2.MaxY) * 0.5f * DpiScale);
            SettleFrames(300);
            moreRect = ui.MoreRectForTest;
            Check("（准备）面板停在设置子页", ui.MoreOpenForTest && ui.MorePageForTest == 1,
                  $"page={ui.MorePageForTest}");
            float settingsWantW = Math.Clamp(workW * 0.55f, 560f, 980f);
            Check("设置子页宽：未被主页紧凑壳收窄（仍 clamp(55% 工作宽, 560, 980)）",
                  MathF.Abs((moreRect.MaxX - moreRect.MinX) - settingsWantW) <= 0.5f,
                  $"宽 {moreRect.MaxX - moreRect.MinX:F0}，期望 {settingsWantW:F0}");
        }

        // 各分类页各自的行都在面板里、互不重叠（"加一行漏一处"的老毛病用这条兜住）
        {
            bool rowsOk = true;
            int visibleChecked = 0;
            var viewport = ui.SettingsViewportRectForTest;
            for (int c = 0; c < ui.SettingsCategoryCountForTest; c++)
            {
                ui.SettingsSetCategoryForTest(c);
                var seenRows = new List<RectF>();
                for (int i = 0; i < ui.MoreRowCountForTest; i++)
                {
                    var r = ui.MoreRowRectForTest(i);
                    if (r.IsEmpty) continue;
                    bool horizontal = r.MinX >= moreRect.MinX && r.MaxX <= moreRect.MaxX;
                    if (!horizontal) { rowsOk = false; break; }
                    if (r.MaxY <= viewport.MinY || r.MinY >= viewport.MaxY) continue;
                    visibleChecked++;
                    foreach (var s in seenRows)
                        if (s.MinX < r.MaxX && r.MinX < s.MaxX && s.MinY < r.MaxY && r.MinY < s.MaxY)
                        { rowsOk = false; break; }
                    seenRows.Add(r);
                }
                if (!rowsOk) break;
            }
            ui.SettingsSetCategoryForTest(0);
            Check("可见行都在面板内、互不重叠", rowsOk, $"逐页检查了 {visibleChecked} 个行矩形");
        }

        {
            ui.SettingsSetCategoryForTest(6);              // 外观与常规
            var autoRow = ui.RowRectByLabelForTest("开机自动启动");
            Check("设置页有「开机自动启动」开关",
                  autoRow.MaxY > autoRow.MinY && ui.IsToggleRowByLabelForTest("开机自动启动"),
                  $"行高 {autoRow.MaxY - autoRow.MinY:F0}，开关 = {ui.IsToggleRowByLabelForTest("开机自动启动")}");
            ui.SettingsSetCategoryForTest(0);
        }

        // 「手势与滚轮」新分类：点左侧导航能切到它，行与胶囊都能命中自己
        {
            var gwNav = ui.SettingsNavRectForTest(3);
            ClickPhysical((gwNav.MinX + gwNav.MaxX) * 0.5f * DpiScale,
                          (gwNav.MinY + gwNav.MaxY) * 0.5f * DpiScale);
            SettleFrames(150);
            var gwRow = ui.GestureRowRectForTest(0);
            var gwCap = ui.GestureCapsuleRectForTest(0);
            int rowHit = ui.MoreHitAtForTest((gwRow.MinX + gwRow.MaxX) * 0.5f,
                                              (gwRow.MinY + gwRow.MaxY) * 0.5f);
            int capHit = ui.MoreHitAtForTest((gwCap.MinX + gwCap.MaxX) * 0.5f,
                                              (gwCap.MinY + gwCap.MaxY) * 0.5f);
            int expect = 60 + ui.GestureRowIndexForTest(0);
            Check("设置「手势与滚轮」分类可导航、行/胶囊可命中",
                  ui.SettingsActiveCategoryForTest == 3 && !gwRow.IsEmpty
                  && rowHit == expect && capHit == expect,
                  $"active={ui.SettingsActiveCategoryForTest} rowHit={rowHit} capHit={capHit} expect={expect}");
            ui.SettingsSetCategoryForTest(0);
            SettleFrames(100);
        }

        // 设置页分页：先切到「外观与常规」点深色主题，再回「工具栏」点贴边隐藏。
        ui.SettingsSetCategoryForTest(6);
        SettleFrames(150);
        var darkRow = ui.RowRectForTest(0);
        ClickPhysical((darkRow.MinX + darkRow.MaxX) * 0.5f * DpiScale,
                      (darkRow.MinY + darkRow.MaxY) * 0.5f * DpiScale);
        Check("点「深色主题」切换", ui.DarkForTest, $"深色 = {ui.DarkForTest}");

        ui.SettingsSetCategoryForTest(0);
        SettleFrames(150);
        ui.SetSettingsScrollForTest(ui.SettingsScrollMaxForTest);
        SettleFrames(120);
        var hideRow = ui.RowRectByLabelForTest("贴边隐藏");
        ClickPhysical((hideRow.MinX + hideRow.MaxX) * 0.5f * DpiScale,
                      (hideRow.MinY + hideRow.MaxY) * 0.5f * DpiScale);
        Check("点「贴边隐藏」打开", ui.HideEnabledForTest, $"开关 = {ui.HideEnabledForTest}");

        // ---- ⑦.1 模态的收口：新版设置页点面板外不关闭（方便预览/拖动），
        //      点右上角 ✕ 才主动关闭；关闭后画布立刻能画，且关闭动作不落墨 ----
        int strokesBefore = Doc.Strokes.Count;
        // 点位**自适应**：贴着面板上边缘之外 12px（逻辑像素）。
        // 写死"屏幕高度 10%"会被长高的面板吞掉——2026-10-09 加「墨迹预测」行时命中过一次：
        // 面板顶从 ~89px 升到 ~42-65px，84px 那个固定点落进了面板里，后面三连败全是它的连锁。
        var outPanel = ui.MoreRectForTest;
        float outClickY = MathF.Max(_virtualY + 8f, (outPanel.MinY - 12f) * (float)DpiScale);
        ClickPhysical(_virtualX + _virtualW * 0.5f, outClickY);   // 面板上方（面板居中）
        SettleFrames(400);
        Check("点设置面板外：仍保持打开（新版只有 ✕ 才关）", ui.MoreOpenForTest,
              $"面板开着 = {ui.MoreOpenForTest}");
        Check("点面板外那一下不落墨", Doc.Strokes.Count == strokesBefore,
              $"笔画 {strokesBefore} → {Doc.Strokes.Count}");
        var closeRect = ui.MoreCloseRectForTest;
        ClickPhysical((closeRect.MinX + closeRect.MaxX) * 0.5f * DpiScale,
                      (closeRect.MinY + closeRect.MaxY) * 0.5f * DpiScale);
        SettleFrames(400);
        Check("点右上角 ✕＝关闭设置面板", !ui.MoreOpenForTest, $"面板开着 = {ui.MoreOpenForTest}");
        Check("关闭那一下不落墨", Doc.Strokes.Count == strokesBefore,
              $"笔画 {strokesBefore} → {Doc.Strokes.Count}");
        var afterClose = ui.QueryBounds();
        Check("关闭后占用复原（不再是整块屏幕）",
              (afterClose.MaxY - afterClose.MinY) < (panelWork.MaxY - panelWork.MinY) * 0.9f,
              $"占用 {afterClose.MaxX - afterClose.MinX:F0}×{afterClose.MaxY - afterClose.MinY:F0}");

        ClickPhysical(_virtualX + _virtualW * 0.5f, _virtualY + _virtualH * 0.5f);
        SettleFrames(200);
        Check("关闭后第一下照常落笔", Doc.Strokes.Count == strokesBefore + 1,
              $"笔画 {strokesBefore} → {Doc.Strokes.Count}");
        Host.Commands.Undo();
        SettleFrames(200);

        // 然后把面板**拖到屏幕最底下**：
        // 现行规则是"离屏幕底边 ≤10 才藏"（默认位置离屏幕底 52，不再触发隐藏）。
        var dragDown = ui.BarRectForTest;
        float ddx = (dragDown.MinX + dragDown.MaxX) * 0.5f * DpiScale;
        float ddy = (dragDown.MinY + dragDown.MaxY) * 0.5f * DpiScale;
        float ddyTo = _virtualY + _virtualH + 60 * (float)DpiScale;      // 拖过屏幕底，靠夹取兜住
        SendMouse((int)ddx, (int)ddy, 0);                              SettleFrames(60);
        SendMouse((int)ddx, (int)ddy, Native.MOUSEEVENTF_LEFTDOWN);     SettleFrames(50);
        for (int i = 1; i <= 8; i++) { SendMouse((int)ddx, (int)(ddy + (ddyTo - ddy) * i / 8f), 0); SettleFrames(20); }
        SendMouse((int)ddx, (int)ddyTo, Native.MOUSEEVENTF_LEFTUP);     SettleFrames(200);
        // 指针移到画布上：贴边状态下应该收成一条 8 像素的"露头"，悬停露头再长回来。
        // 等过"离开 700 毫秒才收"＋收起动画那一段（167 毫秒）：留足余量，别把动画
        // 中间态当成终态来判——第一版就是这么误判成"露头 56 像素"的。
        SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.4f), 0);
        SettleFrames(2000);
        var peeked = ui.QueryBounds();
        Check("贴边隐藏收成露头（先拖到屏幕底边附近）",
              (peeked.MaxY - peeked.MinY) < 12f || (peeked.MaxX - peeked.MinX) < 12f,
              $"占用 {peeked.MaxX - peeked.MinX:F0}×{peeked.MaxY - peeked.MinY:F0}（应只剩露头那条）");

        SendMouse((int)((peeked.MinX + peeked.MaxX) * 0.5f * DpiScale),
                  (int)((peeked.MinY + peeked.MaxY) * 0.5f * DpiScale), 0);
        SettleFrames(500);
        var back = ui.QueryBounds();
        Check("碰一下露头就长回来", (back.MaxX - back.MinX) > 100f,
              $"占用 {back.MaxX - back.MinX:F0}×{back.MaxY - back.MinY:F0}");

        // ---- ⑦.15 球贴左/右边：那里**藏不动**，所以必须还是球（不是纯色把手）----
        //
        // 用户 2026-10-01 报的 bug："球吸附到左边或右边会变成一个纯颜色的小圆球、
        // 还吸不进去"——把手显示的判据以前只看"收没收"，没看"这个位置藏不藏得动"。
        // 判据：球摆到左边中段、peek 按到 0（模拟"已经收下去"），离屏渲染那块，
        // 数"卡片浅色像素"（纯色把手是整块笔色，一个浅色像素都没有）。
        {
            bool oldExpanded = ui.ExpandedForTest;
            ui.SetExpandForTest(0f);
            var scr2 = ui.ScreenForTest;
            ui.SetAnchorForTest(new System.Numerics.Vector2(
                scr2.MinX + 2f, (scr2.MinY + scr2.MaxY) * 0.5f));
            ui.ForcePeekForTest(0f);        // "已经藏下去"：左右边也不该变成把手
            SettleFrames(250);
            var ballBox = ui.QueryBounds();
            var shotBox = new RectF
            {
                MinX = ballBox.MinX - 4f, MinY = ballBox.MinY - 4f,
                MaxX = ballBox.MaxX + 4f, MaxY = ballBox.MaxY + 4f,
            };
            var shotPx = _windows.Count > 0
                ? _windows[0].RenderUiToBgraTransparent(this, 0, shotBox, out int _, out int _)
                : null;
            int lightPixels = 0;            // 近白 = 球卡片
            if (shotPx != null)
                for (int i = 0; i + 3 < shotPx.Length; i += 4)
                {
                    int a8 = shotPx[i + 3], r8 = shotPx[i + 2], g8 = shotPx[i + 1], b8 = shotPx[i];
                    if (a8 > 200 && r8 > 200 && g8 > 200 && b8 > 200) lightPixels++;
                }
            Check("球贴左边：还是球（卡片在），不是纯色把手",
                  lightPixels > 50, $"浅色像素 {lightPixels}");
            ui.SetAnchorForTest(null);
            ui.SetExpandForTest(oldExpanded ? 1f : 0f);
            ui.ForcePeekForTest(1f);
            SettleFrames(250);
        }

        // 关掉贴边隐藏，免得影响后面的用例（点「…」开面板 → 切分类点行 → 点 ✕ 关掉）
        var moreCell2 = ui.CellRectForTest(14);
        ClickPhysical((moreCell2.MinX + moreCell2.MaxX) * 0.5f * DpiScale,
                      (moreCell2.MinY + moreCell2.MaxY) * 0.5f * DpiScale);   // 开面板
        SettleFrames(250);
        var setTileNav = ui.HubBottomRectForTest(0);
        ClickPhysical((setTileNav.MinX + setTileNav.MaxX) * 0.5f * DpiScale,
                      (setTileNav.MinY + setTileNav.MaxY) * 0.5f * DpiScale);   // 启动器 → 设置子页
        SettleFrames(250);
        ui.SettingsSetCategoryForTest(0);               // 工具栏（贴边隐藏在「行为与隐藏」卡片）
        SettleFrames(150);
        ui.SetSettingsScrollForTest(ui.SettingsScrollMaxForTest);
        SettleFrames(120);
        var hideRow2 = ui.RowRectForTest(1);
        ClickPhysical((hideRow2.MinX + hideRow2.MaxX) * 0.5f * DpiScale,
                      (hideRow2.MinY + hideRow2.MaxY) * 0.5f * DpiScale);
        var closeNav = ui.MoreCloseRectForTest;
        ClickPhysical((closeNav.MinX + closeNav.MaxX) * 0.5f * DpiScale,
                      (closeNav.MinY + closeNav.MaxY) * 0.5f * DpiScale);      // 点 ✕ 关
        SettleFrames(250);
        Check("关掉贴边隐藏", !ui.HideEnabledForTest, $"开关 = {ui.HideEnabledForTest}");

        // ---- ⑦.5 界面档位与钉住 ----
        var moreCell4 = ui.CellRectForTest(14);
        ClickPhysical((moreCell4.MinX + moreCell4.MaxX) * 0.5f * DpiScale,
                      (moreCell4.MinY + moreCell4.MaxY) * 0.5f * DpiScale);   // 开面板
        SettleFrames(200);
        var setTile45 = ui.HubBottomRectForTest(0);
        ClickPhysical((setTile45.MinX + setTile45.MaxX) * 0.5f * DpiScale,
                      (setTile45.MinY + setTile45.MaxY) * 0.5f * DpiScale);   // 设置子页（档位/宫格在这页）
        SettleFrames(250);
        ui.SettingsSetCategoryForTest(0);
        SettleFrames(150);

        Check("完整档是 17 格", ui.VisibleCountForTest == 17, $"显示 {ui.VisibleCountForTest} 格");
        // 2026-11-15 新顺序：画笔、荧光笔、激光笔、文本、橡皮、垃圾桶，
        // 后面才是选择 / 截屏 / 图形 / 收藏 / 撤销 / 重做 / 更多。
        // 身份下标仍是旧的稳定值（7 = 文本、6 = 橡皮、15 = 垃圾桶），
        // 这里按屏幕上的实际 X 坐标验顺序。
        Check("画笔→荧光笔→激光笔→文本→橡皮→垃圾桶→选择→截屏→图形→收藏→撤销→重做→更多",
              ui.CellRectForTest(3).MinX > ui.CellRectForTest(2).MaxX
              && ui.CellRectForTest(4).MinX > ui.CellRectForTest(3).MaxX
              && ui.CellRectForTest(5).MinX > ui.CellRectForTest(4).MaxX
              && ui.CellRectForTest(7).MinX > ui.CellRectForTest(5).MaxX
              && ui.CellRectForTest(6).MinX > ui.CellRectForTest(7).MaxX
              && ui.CellRectForTest(15).MinX > ui.CellRectForTest(6).MaxX
              && ui.CellRectForTest(8).MinX > ui.CellRectForTest(15).MaxX
              && ui.CellRectForTest(9).MinX > ui.CellRectForTest(8).MaxX
              && ui.CellRectForTest(10).MinX > ui.CellRectForTest(9).MaxX
              && ui.CellRectForTest(11).MinX > ui.CellRectForTest(10).MaxX
              && ui.CellRectForTest(12).MinX > ui.CellRectForTest(11).MaxX
              && ui.CellRectForTest(13).MinX > ui.CellRectForTest(12).MaxX
              && ui.CellRectForTest(14).MinX > ui.CellRectForTest(13).MaxX,
              $"画笔 {ui.CellRectForTest(3).MinX:F0} → 荧光笔 {ui.CellRectForTest(4).MinX:F0} → "
              + $"激光 {ui.CellRectForTest(5).MinX:F0} → 文本 {ui.CellRectForTest(7).MinX:F0} → "
              + $"橡皮 {ui.CellRectForTest(6).MinX:F0} → 垃圾桶 {ui.CellRectForTest(15).MinX:F0} → "
              + $"选择 {ui.CellRectForTest(8).MinX:F0} → 截屏 {ui.CellRectForTest(9).MinX:F0} → "
              + $"图形 {ui.CellRectForTest(10).MinX:F0} → 收藏 {ui.CellRectForTest(11).MinX:F0} → "
              + $"撤销 {ui.CellRectForTest(12).MinX:F0} → 重做 {ui.CellRectForTest(13).MinX:F0} → "
              + $"更多 {ui.CellRectForTest(14).MinX:F0}");

        // 「更多 → 工具栏」的钉住宫格必须跟主条同序（不是身份序）：文本在橡皮前、
        // 垃圾桶在橡皮后。宫格 6 列换行，所以先比行、同一行再比 X。
        bool BeforeChip(RectF a, RectF b)
            => a.MinY < b.MinY - 0.5f
            || (MathF.Abs(a.MinY - b.MinY) <= 0.5f && a.MinX < b.MinX);
        // 宫格 = 普通工具 17 格；「更多」固定在最后，PPT 专用动作不再进主条宫格。
        int[] chipOrder = { 1, 2, 16, 3, 4, 5, 7, 6, 15, 8, 9, 10, 11, 12, 13, 14 };
        bool chipOk = true;
        for (int k = 1; k < chipOrder.Length; k++)
            chipOk &= BeforeChip(ui.ChipRectForTest(chipOrder[k - 1]), ui.ChipRectForTest(chipOrder[k]));
        Check("更多宫格顺序 = 主条顺序（文本在橡皮前、垃圾桶在橡皮后）", chipOk,
              "宫格顺序按 CellOrder；文本/橡皮/垃圾桶三段必须同序");

        Check("完整档 = 最宽宽度档", ui.DensityForTest == 3, $"宽度档 = {ui.DensityForTest}");
        Check("完整档的笔保留全部 20 个粗细档", ui.ActiveGradeCountForTest(Tool.Pen) == 20,
              $"档数 = {ui.ActiveGradeCountForTest(Tool.Pen)}");

        // 极简档的色片行：**只给 4 个**（用户 2026-09-17："极简模式的色带展开栏里面的
        // 内容排布有点问题"——短胶囊里塞一整排色片，减掉滑条之后每个只有十几像素宽）。
        {
            var miniSeg0 = ui.ProfileRectForTest(0);
            ClickPhysical((miniSeg0.MinX + miniSeg0.MaxX) * 0.5f * DpiScale,
                          (miniSeg0.MinY + miniSeg0.MaxY) * 0.5f * DpiScale);   // 切极简
            SettleFrames(250);
            Check("极简档 = 最紧凑宽度档", ui.DensityForTest == 0,
                  $"宽度档 = {ui.DensityForTest}");
            Check("极简档的笔只保留 5 个粗细档", ui.ActiveGradeCountForTest(Tool.Pen) == 5,
                  $"档数 = {ui.ActiveGradeCountForTest(Tool.Pen)}");
            // 笔 / 荧光笔都走卡片后，这条老色带的"虚实线格"不再服务笔（卡片里是 3 格）。
            Check("极简档：笔不再有虚实线那一格（笔走卡片）",
                  !ui.DashToggleVisibleForTest, $"可见 = {ui.DashToggleVisibleForTest}");
            // 切回完整档
            var fullSeg0 = ui.ProfileRectForTest(2);
            ClickPhysical((fullSeg0.MinX + fullSeg0.MaxX) * 0.5f * DpiScale,
                          (fullSeg0.MinY + fullSeg0.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
        }

        // 切到极简：只留四格 ＋ 收起格，整条带子明显变短
        var miniSeg = ui.ProfileRectForTest(0);
        ClickPhysical((miniSeg.MinX + miniSeg.MaxX) * 0.5f * DpiScale,
                      (miniSeg.MinY + miniSeg.MaxY) * 0.5f * DpiScale);
        SettleFrames(250);
        var miniBar = ui.BarRectForTest;
        Check("极简档是五格（四格 ＋ 收起格）", ui.VisibleCountForTest == 5,
              $"显示 {ui.VisibleCountForTest} 格，档位 = {ui.ProfileForTest}");
        Check("极简档不显示白板和撤销",
              ui.CellRectForTest(2).IsEmpty && ui.CellRectForTest(12).IsEmpty,
              $"白板格 = {ui.CellRectForTest(2).IsEmpty}，撤销格 = {ui.CellRectForTest(12).IsEmpty}");
        Check("极简档是一条短胶囊", (miniBar.MaxX - miniBar.MinX) < 360f,
              $"宽 {miniBar.MaxX - miniBar.MinX:F0}（完整档是 693）");

        // 切档时"当前工具不在这一档里"要落到笔：先把工具换成图形（极简档里没有它）
        Host.Commands.SetTool(Tool.Rectangle);
        SettleFrames(150);
        var miniSeg2 = ui.ProfileRectForTest(0);          // 已经在极简了，再点一次也走同一条路
        ClickPhysical((miniSeg2.MinX + miniSeg2.MaxX) * 0.5f * DpiScale,
                      (miniSeg2.MinY + miniSeg2.MaxY) * 0.5f * DpiScale);
        Check("切档时工具不在档内→落到笔", Tool == Tool.Pen, $"工具 = {Tool}");

        // 切回完整档
        var fullSeg = ui.ProfileRectForTest(2);
        ClickPhysical((fullSeg.MinX + fullSeg.MaxX) * 0.5f * DpiScale,
                      (fullSeg.MinY + fullSeg.MaxY) * 0.5f * DpiScale);
        SettleFrames(250);
        Check("切回完整档", ui.VisibleCountForTest == 17, $"显示 {ui.VisibleCountForTest} 格");

        // 取消钉住"图形"（下标 10）：档位自动变成自定义，主条上少一格。
        // ⚠ 宫格**只在自定义档显示**（2026-10-02 拍板），所以先切到自定义档再点宫格。
        var customSeg = ui.ProfileRectForTest(1);
        ClickPhysical((customSeg.MinX + customSeg.MaxX) * 0.5f * DpiScale,
                      (customSeg.MinY + customSeg.MaxY) * 0.5f * DpiScale);
        SettleFrames(250);
        // 「图形」(cell 10) 与「笔」(cell 3) 在主栏按钮第 3 行，滚顶时略微低于设置页视口底沿
        // 而被裁出命中区；先滚到 200 让两者都进入可见视口，点完再复原避免影响后续段落。
        ui.SetSettingsScrollForTest(200f);
        SettleFrames(120);
        var chip = ui.ChipRectForTest(10);
        ClickPhysical((chip.MinX + chip.MaxX) * 0.5f * DpiScale,
                      (chip.MinY + chip.MaxY) * 0.5f * DpiScale);
        SettleFrames(250);
        Check("取消钉住→进自定义档、主条少一格",
              ui.ProfileForTest == 1 && !ui.PinnedForTest(10) && ui.VisibleCountForTest == 16,
              $"档位 = {ui.ProfileForTest}，钉着 = {ui.PinnedForTest(10)}，显示 {ui.VisibleCountForTest} 格");

        // 画笔现在也开放：点一下应当从主条移除。
        var penChip = ui.ChipRectForTest(3);
        ClickPhysical((penChip.MinX + penChip.MaxX) * 0.5f * DpiScale,
                      (penChip.MinY + penChip.MaxY) * 0.5f * DpiScale);
        SettleFrames(200);
        ui.SetSettingsScrollForTest(0f);
        Check("画笔开放：点一下可从自定义主条移除",
              !ui.PinnedForTest(3), $"笔钉着 = {ui.PinnedForTest(3)}");
        Check("自定义只锁鼠标和更多；画笔/橡皮/白板/后撤都可取消",
              !ui.CanUnpinForTest(1) && !ui.CanUnpinForTest(14)
              && ui.CanUnpinForTest(2) && ui.CanUnpinForTest(3)
              && ui.CanUnpinForTest(6) && ui.CanUnpinForTest(12),
              "1/14 应锁定，2/3/6/12 应可取消");

        // 自定义最少 3 格：球 + 鼠标 + 更多。此时色带进入 3 格档：
        // 3 个色片（含自定义）+ 紧凑粗细按钮。
        {
            var closeMore = ui.MoreCloseRectForTest;   // 设置面板会挡住主条，先点 ✕ 关掉再验色带
            ClickPhysical((closeMore.MinX + closeMore.MaxX) * 0.5f * DpiScale,
                          (closeMore.MinY + closeMore.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            for (int c = 2; c <= 13; c++) ui.SetPinForTest(c, false);
            ui.SetPinForTest(15, false);           // 垃圾桶也取消钉住，才能压到 3 格
            ui.SetPinForTest(16, false);           // 定格也取消钉住（CellsVersion 7 新增格）
            // 先验 4 格：球 + 鼠标 + 橡皮 + 更多（画笔已隐藏）
            ui.SetPinForTest(6, true);
            ui.OpenRailForTest();
            SettleFrames(200);

            // 4 格自定义 + 橡皮：2026-12-10 起橡皮也改用属性卡片。
            // 卡片固定 240 宽、5 档大小，**不跟主条档位缩**；旧带不再挂「清空」/粗细。
            Host.Commands.SetTool(Tool.PixelEraser);
            ui.SelectBandCellForTest(6);
            ui.OpenBandCardForTest();
            SettleFrames(200);
            Check("4 格自定义：橡皮带不再有「清空」动作按钮",
                  ui.ActionRectForTest.IsEmpty || !ui.RailOpenForTest,
                  $"动作按钮宽 {ui.ActionRectForTest.MaxX - ui.ActionRectForTest.MinX:F0}，"
                  + $"色带张开 = {ui.RailOpenForTest}");
            var cardSmall = ui.CardRectForTest;
            Check("4 格自定义：橡皮卡片仍是 240×64（不跟档位缩）",
                  ui.CardOpenForTest
                  && MathF.Abs((cardSmall.MaxX - cardSmall.MinX) - 240f) < 0.5f
                  && MathF.Abs((cardSmall.MaxY - cardSmall.MinY) - 64f) < 0.5f,
                  $"卡片 {cardSmall.MaxX - cardSmall.MinX:F0}×{cardSmall.MaxY - cardSmall.MinY:F0}");
            ui.CloseCardOverlaysForTest();
            SettleFrames(120);

            // 再压到真正的 3 格：球 + 鼠标 + 更多
            ui.SetPinForTest(6, false);
            SettleFrames(150);
            Check("自定义最少 3 格（球 + 鼠标 + 更多）",
                  ui.VisibleCountForTest == 3, $"显示 {ui.VisibleCountForTest} 格");
            Check("3 格时画笔/橡皮不在主条（功能仍可通过快捷键/更多恢复）",
                  ui.CellRectForTest(3).IsEmpty && ui.CellRectForTest(6).IsEmpty,
                  $"画笔格 = {ui.CellRectForTest(3).IsEmpty}，橡皮格 = {ui.CellRectForTest(6).IsEmpty}");
            Check("极简橡皮只保留 3 个粗细档",
                  ui.ActiveGradeCountForTest(Tool.Eraser) == 3,
                  $"档数 = {ui.ActiveGradeCountForTest(Tool.Eraser)}");

            // 极简 5 格：垃圾桶不进入极简；橡皮带保留 3 档小滑条。
            ui.SetProfileForTest(0);
            Host.Commands.SetTool(Tool.PixelEraser);
            ui.OpenRailForTest();
            ui.SelectBandCellForTest(6);
            SettleFrames(250);
            Check("极简 5 格：不显示垃圾桶（需要的人在自定义里钉）",
                  ui.CellRectForTest(15).IsEmpty,
                  $"垃圾桶格 = {ui.CellRectForTest(15).IsEmpty}");
            Check("极简 5 格：橡皮带不再有「清空」",
                  ui.ActionRectForTest.IsEmpty || !ui.RailOpenForTest,
                  $"动作按钮宽 {ui.ActionRectForTest.MaxX - ui.ActionRectForTest.MinX:F0}，"
                  + $"色带张开 = {ui.RailOpenForTest}");
            // 卡片尺寸与主条档位解耦：极简档也还是 240 宽（5 个大小点不被挤小）。
            ui.OpenBandCardForTest();
            SettleFrames(200);
            var cardMini = ui.CardRectForTest;
            Check("极简 5 格：橡皮卡片仍是 240 宽、5 档大小",
                  ui.CardOpenForTest
                  && MathF.Abs((cardMini.MaxX - cardMini.MinX) - 240f) < 0.5f
                  && ui.ActiveGradeCountForTest(Tool.PixelEraser) == 3,
                  $"卡片宽 {cardMini.MaxX - cardMini.MinX:F0}，"
                  + $"引擎档数={ui.ActiveGradeCountForTest(Tool.PixelEraser)}");
            ui.CloseCardOverlaysForTest();
            SettleFrames(120);
            Host.Commands.SetTool(Tool.Pen);
            ui.SelectBandCellForTest(3);
            SettleFrames(150);

            // 恢复为全部钉住；后面的偏好落盘用例会再取消“图形”。
            for (int c = 2; c <= 13; c++) ui.SetPinForTest(c, true);
            ui.SetPinForTest(15, true);
            ui.SetProfileForTest(1);
            SettleFrames(200);
        }

        // 收尾：直接回到完整档、点 ✕ 关面板，别把后面的用例带偏。
        ui.SetProfileForTest(2);
        var closeFinal = ui.MoreCloseRectForTest;
        ClickPhysical((closeFinal.MinX + closeFinal.MaxX) * 0.5f * DpiScale,
                      (closeFinal.MinY + closeFinal.MaxY) * 0.5f * DpiScale);
        SettleFrames(250);
        Check("收尾：回到完整档、面板已关",
              ui.ProfileForTest == 2 && ui.VisibleCountForTest == 17 && !ui.MoreOpenForTest,
              $"档位 = {ui.ProfileForTest}，显示 {ui.VisibleCountForTest} 格，面板 = {ui.MoreOpenForTest}");

        // ---- ⑥ 收起来，然后空闲必须 0 帧 ----
        var ball2 = ui.CellRectForTest(0);
        ClickPhysical((ball2.MinX + ball2.MaxX) * 0.5f * DpiScale,
                      (ball2.MinY + ball2.MaxY) * 0.5f * DpiScale);
        SettleFrames(250);
        Check("点最左那格能收起", !ui.ExpandedForTest, $"展开状态 = {ui.ExpandedForTest}");

        PumpMessages();
        RenderAll();
        _dirty = false;
        int quiet = 0;
        var swQuiet = Stopwatch.StartNew();
        while (swQuiet.ElapsedMilliseconds < 150)
        {
            PumpMessages();
            if (NeedsFrame()) { RenderAll(); _dirty = false; quiet++; }
            else Thread.Sleep(2);
        }
        Check("空闲 0 帧", quiet == 0, $"安静 150 毫秒出了 {quiet} 帧");

        // ---- ⑥.6 悬停提示（Tooltip；2026-10-02）----
        //
        // 三条链路：真鼠标停在「笔」上 500ms → 出提示（键位**从键位表查**，界面不写死）；
        // 移开 → 立刻收；覆盖不变量：每一格、上带每一段/色片/动作都有文案
        //（"加一段漏一处"是这个仓库的老毛病，用逐个数兜住）。
        {
            ui.SetExpandForTest(1f);
            // 先把指针放画布上，清掉上一段留下的悬停
            SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.3f), 0);
            SettleFrames(150);

            var penCell3 = ui.CellRectForTest(3);
            int tpx = (int)((penCell3.MinX + penCell3.MaxX) * 0.5f * DpiScale);
            int tpy = (int)((penCell3.MinY + penCell3.MaxY) * 0.5f * DpiScale);
            // 合成鼠标偶尔丢移动（前面那条经验）：挪 1 像素多给几次机会
            for (int attempt = 0; attempt < 3 && !ui.TipVisibleForTest; attempt++)
            {
                SendMouse(tpx, tpy - attempt, 0);
                SettleFrames(1700);           // > 1.5s 首次延迟 + 淡入（2026-10-16 起）
            }
            Check("停在「笔」上 1.5 秒：悬停提示出现", ui.TipVisibleForTest,
                  $"可见 = {ui.TipVisibleForTest}");
            var penTip = ui.TipContentForTest(3);
            string wantPenKey = Keys.KeyText(KeyAction.ToolPen);
            Check("提示里的键位来自键位表（界面不写死）",
                  !string.IsNullOrEmpty(penTip.Key) && penTip.Key == wantPenKey,
                  $"提示 = {penTip.Key ?? "（空）"}，键位表 = {wantPenKey ?? "（空）"}");
            var tipRect = ui.TipRectForTest;
            var barNow = ui.BarRectForTest;
            Check("提示卡在面板上方、和「笔」那一格横向对得上",
                  !tipRect.IsEmpty && tipRect.MaxY <= barNow.MinY + 0.5f
                  && tipRect.MinX < penCell3.MaxX && penCell3.MinX < tipRect.MaxX,
                  $"卡 {tipRect.MinX:F0}..{tipRect.MaxX:F0} × {tipRect.MinY:F0}..{tipRect.MaxY:F0}，"
                  + $"笔格 {penCell3.MinX:F0}..{penCell3.MaxX:F0}，主条顶 {barNow.MinY:F0}");

            SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.3f), 0);
            SettleFrames(150);
            Check("鼠标移开：提示立刻收", !ui.TipVisibleForTest, $"可见 = {ui.TipVisibleForTest}");

            // --- 收窄后的清单不变量：该有的有、该没有的没有（2026-10-02 第二轮）---
            // 判据（《调研-悬停提示-Tooltip.md》10.8）：只有"图标-only / 带快捷键 /
            // 隐藏手势 / 认不出来"才配；色片、文字段、点一下就见结果的一律不配。
            bool cover = true; string missing = "";
            void Need(bool ok, string what) { if (!ok) { cover = false; missing += what + " "; } }

            for (int c = 1; c <= 16; c++)                       // 1..15 该有（0 号收起格不配）
                Need(ui.TipContentForTest(c).Title != null, $"缺格{c}");
            Need(ui.TipContentForTest(0).Title == null, "收起格不该有");
            Need(ui.TipContentForTest(-2).Title == null, "球不该有");
            Need(ui.TipContentForTest(300).Title == null, "滑条不该有（有粗细预览）");

            // 2026-12-09：笔的线型 / 色片搬进属性卡片，色带上不再有这些可点项。
            Host.Commands.SetTool(Tool.Highlighter);
            ui.SelectBandCellForTest(4);
            for (int i = 0; i < ui.SwatchCountForTest; i++)
                Need(ui.TipContentForTest(100 + i).Title != null, $"荧光色{i}应有提示");
            Host.Commands.SetTool(Tool.Eraser);
            ui.SelectBandCellForTest(6);
            Need(ui.TipContentForTest(400).Title == null, "橡皮带不再有清空动作");
            Need(ui.TipContentForTest(15).Title != null, "垃圾桶应有提示");
            for (int i = 0; i < 2; i++)
                Need(ui.TipContentForTest(200 + i).Title == null, $"橡皮段{i}不该有");
            Host.Commands.SetTool(Tool.Marquee);
            ui.SelectBandCellForTest(8);
            // 2026-11-03：全选旁边多了复制 / 粘贴，都要有说明；
            // 极简档只留复制 / 粘贴（见 FullUi.SelectActionsNow），按实际个数验。
            int actN = ui.ActionCountForTest;
            for (int i = 0; i < actN; i++)
                Need(ui.TipContentForTest(400 + i).Title != null, $"选择带动作{i}应配");
            for (int i = 0; i < 2; i++)
                Need(ui.TipContentForTest(200 + i).Title == null, $"框选段{i}不该有");
            Host.Commands.SetTool(Tool.Rectangle);
            ui.SelectBandCellForTest(10);        // 图形那一格（身份 10）
            for (int i = 0; i < ui.BandSegmentCountForTest; i++)
                Need(ui.TipContentForTest(200 + i).Title != null, $"缺图形段{i}");
            Host.Commands.SetTool(Tool.Capture);
            ui.SelectBandCellForTest(9);         // 截图那一格（9）
            Need(ui.TipContentForTest(400).Title == null, "粘贴图片不该有");
            for (int i = 0; i < 2; i++)
                Need(ui.TipContentForTest(200 + i).Title == null, $"截图段{i}不该有");
            Host.Commands.SetTool(Tool.Pen);
            Check("提示范围：该有的都有、该没有的都没有（收窄后的清单）", cover,
                  cover ? "17 格 + 各格上带逐个数过" : $"不符：{missing}");

            // --- 触摸长按（2026-10-02 第二轮）：主流四步手势 ---
            //   短按=执行 / 按住不动 0.6 秒=出提示且松手不执行 / 按住后滑走=不弹提示。
            //   鼠标不参与长按（上面那些悬停用例走的就是鼠标的路）。
            if (EnsureSyntheticTouch())
            {
                var cellP = ui.CellRectForTest(3);
                float tx = (cellP.MinX + cellP.MaxX) * 0.5f * DpiScale;
                float ty = (cellP.MinY + cellP.MaxY) * 0.5f * DpiScale;

                // ① 短按：照常换工具
                Host.Commands.SetTool(Tool.Eraser);
                SettleFrames(120);
                SendTouches(true, (tx, ty));   SettleFrames(120);
                SendTouches(false, (tx, ty));  SettleFrames(250);
                Check("触摸短按「笔」：照常换工具", Tool == Tool.Pen, $"工具 = {Tool}（期望 Pen）");

                // ② 长按：出提示、松手不执行、提示停留后自动收
                Host.Commands.SetTool(Tool.Eraser);
                SettleFrames(120);
                // 注入的触点是"快照帧"：静止保持要每 100ms 补一帧
                //（TouchGuardTest 里也是边走边补。真机没这回事，手指按着就一直按着）。
                for (int i = 0; i < 8 && !ui.TipHoldFiredForTest; i++)
                {
                    SendTouches(true, (tx, ty));
                    SettleFrames(100);
                }
                // 长按成立那一帧提示才开始淡入——再补几拍等"可见"也上来
                //（2026-10-09 晚真遇到过"已触发=True、可见=False"的时序抖动一次；
                //  判据不变，手保持按着多等几帧，同时防注入触点快照过期）。
                for (int i = 0; i < 6 && !ui.TipVisibleForTest; i++)
                {
                    SendTouches(true, (tx, ty));
                    SettleFrames(100);
                }
                Check("触摸按住不动 0.8 秒：弹出提示",
                      ui.TipVisibleForTest && ui.TipHoldFiredForTest,
                      $"可见 = {ui.TipVisibleForTest}，长按已触发 = {ui.TipHoldFiredForTest}");
                SendTouches(false, (tx, ty));  SettleFrames(200);
                Check("长按后松手：**不执行**（工具还是橡皮）", Tool == Tool.Eraser,
                      $"工具 = {Tool}（期望 Eraser）");
                Check("提示松手后继续停留（2.5 秒）", ui.TipVisibleForTest,
                      $"可见 = {ui.TipVisibleForTest}");
                SettleFrames(2700);
                Check("停留结束：提示自己收掉", !ui.TipVisibleForTest,
                      $"可见 = {ui.TipVisibleForTest}");

                // ③ 按住后滑走：不弹提示、不执行（走拖动消歧）
                Host.Commands.SetTool(Tool.Eraser);
                SettleFrames(120);
                SendTouches(true, (tx, ty));   SettleFrames(150);
                SendTouches(true, (tx + 30f * DpiScale, ty));   // 超过拖动阈值
                SettleFrames(150);
                SendTouches(false, (tx + 30f * DpiScale, ty));
                SettleFrames(700);
                Check("触摸按住后滑走：不弹提示", !ui.TipVisibleForTest,
                      $"可见 = {ui.TipVisibleForTest}，触发 = {ui.TipHoldFiredForTest}");

                Host.Commands.SetTool(Tool.Pen);   // 收尾
                SettleFrames(120);
            }

            ui.SetExpandForTest(0f);       // 恢复收起态，别把后面的拖动用例带偏
            SettleFrames(150);
        }

        // ---- ⑦ 拖动**不吸附**（用户 2026-09-30："拖到任务栏下面自动靠底边这种不用了"）----
        //
        // 判据：把球拖到离左边 20 逻辑像素（原来的吸附范围 40 以内）松手——
        // **停在原地**，不许被吸到 DockGap(2) 去；夹取（不许拖出屏幕）照旧还在。
        var home = ui.QueryBounds();
        float hx = (home.MinX + home.MaxX) * 0.5f * DpiScale;
        float hy = (home.MinY + home.MaxY) * 0.5f * DpiScale;
        // 球宽 Tokens.Ball：中心放在"离左边 20 + Ball/2"处，球左就落在离边 20 的位置。
        int targetX = _virtualX + (int)((20f + InkUi.Tokens.Ball * 0.5f) * DpiScale);

        // 先确认**平时拖不动、滑走松手也不算点**（2027-01-01 学校反馈），再放开拖动查下面的落点。
        SendMouse((int)hx, (int)hy, 0);                          SettleFrames(60);
        SendMouse((int)hx, (int)hy, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(50);
        SendMouse(targetX, (int)hy, 0);                          SettleFrames(60);
        SendMouse(targetX, (int)hy, Native.MOUSEEVENTF_LEFTUP);   SettleFrames(250);
        var still = ui.QueryBounds();
        Check("平时按住球拖：条不动，滑出去松手也不展开",
              MathF.Abs(still.MinX - home.MinX) < 1f && !ui.ExpandedForTest,
              $"左边缘 {home.MinX:F0} → {still.MinX:F0}，展开 = {ui.ExpandedForTest}");
        ui.FreeDragForTest = true;
        SendMouse((int)hx, (int)hy, 0);                          SettleFrames(60);
        SendMouse((int)hx, (int)hy, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(50);
        for (int i = 1; i <= 10; i++)
        {
            SendMouse((int)(hx + (targetX - hx) * i / 10f), (int)hy, 0);
            SettleFrames(20);
        }
        SendMouse(targetX, (int)hy, Native.MOUSEEVENTF_LEFTUP);
        SettleFrames(200);

        var dropped = ui.QueryBounds();
        Check("拖到左边缘附近松手：**不吸附**（停在拖到的位置）",
              MathF.Abs(dropped.MinX - 20f) < 3f,
              $"落下后左边缘 {dropped.MinX:F0}（应为 20 = 拖到的位置；"
              + $"旧行为会吸到 {InkUi.Tokens.DockGap:F0}），拖动前在 {home.MinX:F0}");

        // ---- ⑦.2 锚点：**球不动、带子往右长**；顶到右边就整条夹回屏幕内 ----
        //
        // 用户 2026-09-17 定的规则（也是假面板当年的做法）：
        //   球是锚点（它长在**展开后那条带子的左端**），展开＝从球往右铺；
        //   铺出去会出屏时，把整条带子夹回屏幕内——看着就是"贴住右边往左铺开"。
        //
        // 这里要验两件事：① 拖到中间之后展开，**球一动不动**（收起时不用重新瞄）；
        // ② 拖到右边缘再展开，**整条带子还在屏幕里**（不会有一截跑到屏幕外）。
        {
            // ① 拖到屏幕中左部（离两边都远）→ 展开 → 球的位置必须没变
            var d0 = ui.QueryBounds();                        // 此刻贴着左边、收起态
            float sx = (d0.MinX + d0.MaxX) * 0.5f * DpiScale;
            float sy = (d0.MinY + d0.MaxY) * 0.5f * DpiScale;
            int toX = _virtualX + (int)(500 * DpiScale);
            SendMouse((int)sx, (int)sy, 0);                           SettleFrames(60);
            SendMouse((int)sx, (int)sy, Native.MOUSEEVENTF_LEFTDOWN);  SettleFrames(50);
            for (int i = 1; i <= 8; i++) { SendMouse((int)(sx + (toX - sx) * i / 8f), (int)sy, 0); SettleFrames(20); }
            SendMouse(toX, (int)sy, Native.MOUSEEVENTF_LEFTUP);        SettleFrames(250);
            var parked = ui.QueryBounds();
            float parkedLeft = parked.MinX;

            ClickPhysical((parked.MinX + parked.MaxX) * 0.5f * DpiScale,
                          (parked.MinY + parked.MaxY) * 0.5f * DpiScale);   // 点球展开
            SettleFrames(400);
            var ballAfter = ui.CellRectForTest(0);                 // 展开后那一格就是球
            var anchoredBar = ui.BarRectForTest;
            Check("拖到中间后展开：球不动、只往右长",
                  // 比的是**锚点**（主条左端）：收起时它就是球的位置；
                  // 展开后球那一格还要往里让 BarPad（8 像素），拿格子比会差这 8 像素。
                  MathF.Abs(anchoredBar.MinX - parkedLeft) < 1.5f
                  && anchoredBar.MaxX > ballAfter.MaxX + 400f,
                  $"锚点（主条左端）{parkedLeft:F0} → {anchoredBar.MinX:F0}，"
                  + $"带子 {anchoredBar.MinX:F0}..{anchoredBar.MaxX:F0}");

            // 收回去（后面几段用例都假设"面板是收起的"）
            var ballCell = ui.CellRectForTest(0);
            ClickPhysical((ballCell.MinX + ballCell.MaxX) * 0.5f * DpiScale,
                          (ballCell.MinY + ballCell.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("再点一次收起（回到球）", !ui.ExpandedForTest, $"展开状态 = {ui.ExpandedForTest}");

            // ② 拖到**右边缘**（贴住右边靠的是夹取，不是吸附）→ 展开 → 整条带子必须还在屏幕里
            var e0 = ui.QueryBounds();
            float ex = (e0.MinX + e0.MaxX) * 0.5f * DpiScale;
            float ey = (e0.MinY + e0.MaxY) * 0.5f * DpiScale;
            int farX = (int)((_virtualX + _virtualW) - 30 * DpiScale);
            SendMouse((int)ex, (int)ey, 0);                           SettleFrames(60);
            SendMouse((int)ex, (int)ey, Native.MOUSEEVENTF_LEFTDOWN);  SettleFrames(50);
            for (int i = 1; i <= 10; i++) { SendMouse((int)(ex + (farX - ex) * i / 10f), (int)ey, 0); SettleFrames(20); }
            SendMouse(farX, (int)ey, Native.MOUSEEVENTF_LEFTUP);       SettleFrames(250);

            var atRight = ui.QueryBounds();
            ClickPhysical((atRight.MinX + atRight.MaxX) * 0.5f * DpiScale,
                          (atRight.MinY + atRight.MaxY) * 0.5f * DpiScale);  // 展开
            SettleFrames(500);
            var rightBar = ui.BarRectForTest;
            float screenL = _virtualX / DpiScale, screenR = (_virtualX + _virtualW) / DpiScale;
            // 白板开着时主条右侧有独立统一退出尾按钮（宽 60 + 缝 12）：整条面板右沿要算到它。
            var rightTail = ui.TailRectForTest;
            float panelRight = rightTail.IsEmpty
                ? rightBar.MaxX : MathF.Max(rightBar.MaxX, rightTail.MaxX);
            Check("球贴右边时展开：整条带子夹回屏幕内（贴着右边、往左铺）",
                  rightBar.MinX >= screenL - 1f && rightBar.MaxX <= screenR + 1f
                  && panelRight <= screenR + 1f
                  && MathF.Abs(panelRight - (screenR - InkUi.Tokens.DockGap)) < 3f,
                  $"带子 {rightBar.MinX:F0}..{rightBar.MaxX:F0} 面板右沿 {panelRight:F0}"
                  + $"（屏 {screenL:F0}..{screenR:F0}）");

            // 收拾干净：收回球、拖回屏幕中间，别把后面几段用例带偏
            var ballCell2 = ui.CellRectForTest(0);
            ClickPhysical((ballCell2.MinX + ballCell2.MaxX) * 0.5f * DpiScale,
                          (ballCell2.MinY + ballCell2.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            var b2 = ui.QueryBounds();
            float b2x = (b2.MinX + b2.MaxX) * 0.5f * DpiScale, b2y = (b2.MinY + b2.MaxY) * 0.5f * DpiScale;
            SendMouse((int)b2x, (int)b2y, 0);                          SettleFrames(60);
            SendMouse((int)b2x, (int)b2y, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(50);
            int homeX = _virtualX + (int)(720 * DpiScale);
            for (int i = 1; i <= 8; i++) { SendMouse((int)(b2x + (homeX - b2x) * i / 8f), (int)b2y, 0); SettleFrames(20); }
            SendMouse(homeX, (int)b2y, Native.MOUSEEVENTF_LEFTUP);      SettleFrames(250);
            ui.FreeDragForTest = false;
        }

        // ---- ⑧ 「更多」面板里的「重启软件」：先暂存板书，再拉起新进程（这里只记一笔，不真拉）----
        Recovery.ClearRestartCount();
        try { File.Delete(Recovery.SessionPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }

        // ---- ⑨ 偏好落盘：改过的写进 settings.json，重开界面读得回来 ----
        // 把状态弄成一组"非默认"：深色开着（前面的用例已经开了）、取消钉住"图形"
        // （档位随之进"自定义"）。自检模式用的是临时配置文件，不碰用户真正的设置。
        //
        // 注意：上一条用例结束时面板是**收起**的，得先展开再去点「更多」面板里的东西——
        // 收起状态下那些格子的坐标算出来是"按球的位置铺开"，点过去全是空的
        // （这一版用例第一次跑就是这么点空的）。
        var ballFirst = ui.QueryBounds();
        ClickPhysical((ballFirst.MinX + ballFirst.MaxX) * 0.5f * DpiScale,
                      (ballFirst.MinY + ballFirst.MaxY) * 0.5f * DpiScale);
        SettleFrames(300);
        var moreCell6 = ui.CellRectForTest(14);
        ClickPhysical((moreCell6.MinX + moreCell6.MaxX) * 0.5f * DpiScale,
                      (moreCell6.MinY + moreCell6.MaxY) * 0.5f * DpiScale);       // 开面板
        SettleFrames(200);
        var setTile9 = ui.HubBottomRectForTest(0);
        ClickPhysical((setTile9.MinX + setTile9.MaxX) * 0.5f * DpiScale,
                      (setTile9.MinY + setTile9.MaxY) * 0.5f * DpiScale);         // 设置子页
        SettleFrames(250);
        var customSeg9 = ui.ProfileRectForTest(1);
        ClickPhysical((customSeg9.MinX + customSeg9.MaxX) * 0.5f * DpiScale,
                      (customSeg9.MinY + customSeg9.MaxY) * 0.5f * DpiScale);     // 自定义档（宫格才显示）
        SettleFrames(250);
        // 同前：「图形」(cell 10) 在主栏按钮第 3 行，先滚进可见视口再点宫格。
        ui.SetSettingsScrollForTest(200f);
        SettleFrames(120);
        var chip6 = ui.ChipRectForTest(10);
        ClickPhysical((chip6.MinX + chip6.MaxX) * 0.5f * DpiScale,
                      (chip6.MinY + chip6.MaxY) * 0.5f * DpiScale);               // 取消钉住"图形"
        SettleFrames(250);

        // 「压感粗细」也在这里过一遍完整链路：点行 → 引擎状态立刻翻转 → 落盘（批次 0.2）
        {
            // 单分类分页：切到「书写」（分类 2），再拿行矩形。
            ui.SettingsSetCategoryForTest(2);
            SettleFrames(150);
            var pressureRow = ui.RowRectByLabelForTest("压感粗细");
            Check("「压感粗细」那一行找得到", pressureRow.MaxY > pressureRow.MinY,
                  $"行高 {pressureRow.MaxY - pressureRow.MinY:F0}");
            ClickPhysical((pressureRow.MinX + pressureRow.MaxX) * 0.5f * DpiScale,
                          (pressureRow.MinY + pressureRow.MaxY) * 0.5f * DpiScale);
            SettleFrames(200);
            Check("点「压感粗细」：引擎状态立刻翻转（默认开 → 关）",
                  !Host.State.PressureOn, $"PressureOn = {Host.State.PressureOn}");
        }

        // 「湿墨档位」行与快捷键 2026-10-19 撤除；2026-12-15 起产品默认 1（系统委托轨迹，
        // Win11 24H2+ 才启用，低版本/探测失败/运行时异常自动降级回自绘），不进设置页。
        // 反向钉住：设置页里不能再出现这一行；快捷键表里也不能再出现 CycleWetMode。
        Check("「湿墨档位」设置行已撤",
              ui.RowRectByLabelForTest("湿墨档位").IsEmpty
              && !ui.IsToggleRowByLabelForTest("湿墨档位"));
        // 「定格当前画面」2026-12-15 起从设置 → 书写撤除（它是动作不是设置；Ctrl+Q/工具条格保留，
        // 老用户默认不钉该格，需要的人到设置 → 工具栏自定义里加图标）。
        Check("「定格当前画面」设置行已撤",
              ui.RowRectByLabelForTest("定格当前画面").IsEmpty
              && !ui.IsToggleRowByLabelForTest("定格当前画面"));

        // 「精细笔迹」「触摸手势」两行 **2026-10-09 晚已撤**（用户真机试稳："开关拿掉，默认开"）。
        // 这里反过来钉住"两行都不在了 + 行为常开"，别再被无意加回来。
        {
            Check("「精细笔迹」行已撤（改常开，不再占设置页）",
                  ui.RowRectByLabelForTest("精细笔迹").IsEmpty
                  && !ui.IsToggleRowByLabelForTest("精细笔迹")
                  && Host.State.FineStrokeOn,
                  $"行空 = {ui.RowRectByLabelForTest("精细笔迹").IsEmpty}，FineStrokeOn = {Host.State.FineStrokeOn}");
            Check("「触摸手势」行已撤（改常开，不再占设置页）",
                  ui.RowRectByLabelForTest("触摸手势").IsEmpty
                  && !ui.IsToggleRowByLabelForTest("触摸手势"),
                  $"行空 = {ui.RowRectByLabelForTest("触摸手势").IsEmpty}");
        }

        // 「墨迹预测」（2026-10-09 回归；**2026-10-16 用户定：默认关**——
        // 2026-10-15 线性预测接入，只剩这一个开关）：点行 → 引擎状态翻转 → 落盘（关过才写 "0"）。
        // （原 2026-10-05 停用块里顺带的「启动器/底栏提示文案」那段仍留停用——它跟本行无关，
        //   需要时从 git 历史恢复；这里只验"墨迹预测"行自己的链路。）
        {
            // 单分类分页：切到「书写」（分类 2，“墨迹预测”属于书写组），再拿行矩形 / 悬停 / 点击。
            ui.SettingsSetCategoryForTest(2);
            SettleFrames(150);
            var predictRow = ui.RowRectByLabelForTest("墨迹预测");
            Check("「墨迹预测」那一行找得到", predictRow.MaxY > predictRow.MinY,
                  $"行高 {predictRow.MaxY - predictRow.MinY:F0}");
            Check("「墨迹预测」是**开关行**（有开关，不是空白行）",
                  ui.IsToggleRowByLabelForTest("墨迹预测"),
                  "IsToggleRow = " + ui.IsToggleRowByLabelForTest("墨迹预测"));
            Check("墨迹预测默认**关**（2026-10-16 用户定：以后的软件默认不开预测）", !Host.State.PredictTailOn,
                  $"PredictTailOn = {Host.State.PredictTailOn}");

            // 鼠标悬停设置行 → 出提示（小字搬进提示）
            int rhx = (int)((predictRow.MinX + predictRow.MaxX) * 0.5f * DpiScale);
            int rhy = (int)((predictRow.MinY + predictRow.MaxY) * 0.5f * DpiScale);
            SendMouse(rhx, rhy, 0); SettleFrames(1700);
            int rhit = ui.MoreHitForTest((predictRow.MinX + predictRow.MaxX) * 0.5f,
                                         (predictRow.MinY + predictRow.MaxY) * 0.5f);
            var rtip = ui.TipContentForTest(1000 + rhit);
            Check("悬停设置行：出提示（小字搬进提示）",
                  ui.TipVisibleForTest && rtip.Title == "墨迹预测" && rtip.Note.Contains("跟手"),
                  $"可见={ui.TipVisibleForTest}，标题={rtip.Title}，说明={rtip.Note}");
            SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.3f), 0);
            SettleFrames(150);
            Check("移开：提示收起", !ui.TipVisibleForTest, $"可见={ui.TipVisibleForTest}");

            // 触摸长按设置行 → 出提示、**这一次松手不执行**（开关保持"关"）
            if (EnsureSyntheticTouch())
            {
                for (int i = 0; i < 8 && !ui.TipHoldFiredForTest; i++)
                {
                    SendTouches(true, (rhx, rhy));
                    SettleFrames(100);
                }
                // 长按成立那一帧提示才开始淡入——再补几拍等"可见"也上来。**和工具格那一块
                // （`53e3058` 加的）同一条等待余量**：2026-10-14 在这条副本上也遇到一次
                // "已触发 True、可见 False"的时序抖动，判据不变、手保持按着多等几帧。
                for (int i = 0; i < 6 && !ui.TipVisibleForTest; i++)
                {
                    SendTouches(true, (rhx, rhy));
                    SettleFrames(100);
                }
                Check("长按设置行 0.6 秒：出提示", ui.TipVisibleForTest && ui.TipHoldFiredForTest,
                      $"可见={ui.TipVisibleForTest}，触发={ui.TipHoldFiredForTest}");
                SendTouches(false, (rhx, rhy)); SettleFrames(200);
                Check("长按后松手：这一次**不翻转**开关", !Host.State.PredictTailOn,
                      $"PredictTailOn = {Host.State.PredictTailOn}");
            }

            ClickPhysical((predictRow.MinX + predictRow.MaxX) * 0.5f * DpiScale,
                          (predictRow.MinY + predictRow.MaxY) * 0.5f * DpiScale);
            SettleFrames(200);
            Check("点「墨迹预测」：引擎状态立刻翻转（默认关 → 开）",
                  Host.State.PredictTailOn, $"PredictTailOn = {Host.State.PredictTailOn}");
        }

        // 「预测算法」（2026-10-14 加；2026-10-15 收口随 B4/Google 退役一起撤除）：
        // 只验"行已不在设置页"（和「精细笔迹」「触摸手势」撤开关时同一条判据）。
        {
            var engineRow = ui.RowRectByLabelForTest("预测算法");
            Check("「预测算法」行已撤（收口：只剩线性预测，没有可切的了）",
                  engineRow.IsEmpty && !ui.IsToggleRowByLabelForTest("预测算法"),
                  $"行空 = {engineRow.IsEmpty}");
        }

        // 「预测时长」（2026-10-14 加；**2026-10-15 随毫秒调节一起撤除**——线性预测的地平线
        // 固定 21.3ms，产品里只剩「墨迹预测」一个开关）：
        // 只验"行已不在设置页"（同一条撤行判据）。
        {
            var hzRow = ui.RowRectByLabelForTest("预测时长");
            Check("「预测时长」行已撤（毫秒不可调：只剩开关）",
                  hzRow.IsEmpty && !ui.IsToggleRowByLabelForTest("预测时长"),
                  $"行空 = {hzRow.IsEmpty}");
        }

        // 「功能提示」开关（2026-10-02 加，原叫「悬停提示」）：**2026-10-16 用户定撤除、改常开**
        //（逻辑变成"第一次慢、之后快"）——只验"行已不在设置页"（和「预测算法」撤行同一条判据）。
        {
            var tipRow = ui.RowRectByLabelForTest("功能提示");
            Check("「功能提示」行已撤（改常开：第一次慢、之后快）",
                  tipRow.IsEmpty && !ui.IsToggleRowByLabelForTest("功能提示"),
                  $"行空 = {tipRow.IsEmpty}");
        }
        // 关闭设置页统一走右上角 ✕。
        var closeSettings = ui.MoreCloseRectForTest;
        ClickPhysical((closeSettings.MinX + closeSettings.MaxX) * 0.5f * DpiScale,
                      (closeSettings.MinY + closeSettings.MaxY) * 0.5f * DpiScale);
        SettleFrames(250);
        SaveSettingsForTest();

        string prefsPath = InkSettings.PathOverride ?? "";
        string prefsText = File.Exists(prefsPath) ? File.ReadAllText(prefsPath) : "";
        Check("改动写进了配置文件",
              prefsText.Contains("\"ui\"") && prefsText.Contains("\"dark\"")
              && prefsText.Contains("\"profile\"") && prefsText.Contains("\"unpinned\"")
              && prefsText.Contains("\"pressure\"")
              && prefsText.Contains("\"predict2\"")
              ,
              $"{Path.GetFileName(prefsPath)}（{prefsText.Length} 字节）");

        // 把内存里那份清掉、从文件重读，再挂一个新界面——这才算"重开软件"那条链子
        ReloadUiPrefsForTest();
        ApplyPressurePrefForTest();       // 压感是引擎状态，要补"启动时应用偏好"那一步
        ApplyFineStrokePrefForTest();     // 精细笔迹同理（原始输入补点）
        ApplyPredictPrefForTest();        // 墨迹预测同理（自绘预测尾）
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(300);
        ui = CurrentUi as InkUi.FullUi;
        Check("重开界面读回了偏好",
              ui != null && ui.DarkForTest && ui.ProfileForTest == 1 && !ui.PinnedForTest(10),
              $"深色={ui?.DarkForTest}，档位={ui?.ProfileForTest}（1=自定义），图形钉着={ui?.PinnedForTest(10)}");

        // 重排/新增迁移：v2 里的 `10` 是「撤销」，v4 里撤销在 12；不能把"取消钉住"
        // 挪到收藏(11)上。v4 新增的文本(9)按硬规则不塞进老用户主条。
        // 同时验落盘已改成稳定 key（以后再加图标/再排序都不会串格）。
        SetUiPref("cellsVersion", "2");
        SetUiPref("unpinned", "8,10");
        // 迁移必须只改格表，不能把白板底纹/间距/透明度写成默认值
        // （SavePrefs 读的是引擎状态，写得太早会把还没推给引擎的偏好覆盖掉）。
        SetUiPref("boardPattern", "1");
        SetUiPref("boardStep", "64");
        SetUiPref("boardOpacity", "0.50");
        SaveSettingsForTest();
        ReloadUiPrefsForTest();
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(300);
        ui = CurrentUi as InkUi.FullUi;
        Check("老配置的 unpinned 按稳定 key 迁移（v2 的 10=撤销 → 12）",
              ui != null && !ui.PinnedForTest(10) && !ui.PinnedForTest(12)
              && !ui.PinnedForTest(7) && ui.PinnedForTest(11) && ui.PinnedForTest(14),
              $"图形={ui?.PinnedForTest(10)} 撤销={ui?.PinnedForTest(12)} "
              + $"文本={ui?.PinnedForTest(7)} 收藏={ui?.PinnedForTest(11)} "
              + $"更多={ui?.PinnedForTest(14)}");
        Check("迁移后落盘用稳定 key（text,shapes,undo,freeze）",
              GetUiPref("unpinned") == "text,shapes,undo,freeze" && GetUiPref("cellsVersion") == "7",
              $"unpinned={GetUiPref("unpinned")}，cellsVersion={GetUiPref("cellsVersion")}");
        Check("迁移没有把白板偏好写成默认值",
              Host.State.BoardPattern == 1 && MathF.Abs(Host.State.BoardPatternStep - 64f) < 0.5f
              && MathF.Abs(Host.State.BoardOpacity - 0.50f) < 0.01f,
              $"底纹={Host.State.BoardPattern}，间距={Host.State.BoardPatternStep}，"
              + $"透明度={Host.State.BoardOpacity:F2}");
        Check("压感偏好也读回来了（重启后仍是关）",
              !Host.State.PressureOn, $"PressureOn = {Host.State.PressureOn}");
        Check("精细笔迹：开关撤掉后重启仍是开（常开）",
              Host.State.FineStrokeOn, $"FineStrokeOn = {Host.State.FineStrokeOn}");
        Check("墨迹预测偏好也读回来了（重启后仍是开——测试里点成了开）",
              Host.State.PredictTailOn, $"PredictTailOn = {Host.State.PredictTailOn}");

        // 「功能提示」已改常开（2026-10-16）：同样的悬停**照样出提示**（把"常开"钉住）。
        {
            var penCell4 = ui.CellRectForTest(3);
            SendMouse((int)((penCell4.MinX + penCell4.MaxX) * 0.5f * DpiScale),
                      (int)((penCell4.MinY + penCell4.MaxY) * 0.5f * DpiScale), 0);
            SettleFrames(1700);
            Check("提示常开（开关已撤）：悬停工具格 1.5 秒出提示",
                  ui.TipVisibleForTest, $"可见 = {ui.TipVisibleForTest}");
            SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.4f), 0);
            SettleFrames(150);
        }

        try { File.Delete(prefsPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }        // 临时配置用完就删

        Doc.SwitchPage(InkDocument.BoardPageKey);   // 自动存档=白板槽（2026-10-16）：这份"要留住的板书"写在白板上
        Doc.Clear();
        Doc.ClearHistory();
        var keep2 = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 6f };
        keep2.AddPoint(500, 500, 1f, 0);
        keep2.AddPoint(800, 500, 1f, 1);
        Doc.AddStroke(keep2);

        NormalizePanel();
        // **按标签找那一行，不写行下标**：行表会插来插去（2026-09-17 插了底纹两行、
        // 2026-09-19 把「学科工具」换成坐标系/数轴/网格三行），
        // 写死下标的话每插一次就要改一处引用，而且点错行时红的是那条断言本身
        // （"点重启没反应"）——2026-09-19 就是这么又红了一次。
        // 「重启软件」现在在启动器的底栏（设置/日志/检查更新/重启/退出 五格之一；2026-10-17 加「日志」后后移一格）
        ui.SetMorePageForTest(0);       // 测试钩子：退回启动器主页
        SettleFrames(150);
        var restartTile = ui.HubBottomRectForTest(3);
        Check("自检能按格找到「重启软件」（底栏固定位）",
              restartTile.MaxY > restartTile.MinY, $"格高 {restartTile.MaxY - restartTile.MinY:F0}");
        // 造一个"上次崩溃抢救留下的残留"，并清掉自动存档从零开始：
        // **这一条是故意的**——新语义里光"不写会话暂存"是不够的，残留会被新进程读回去，
        // 那就成了"重启还带出旧板书"。所以必须被删掉。
        File.WriteAllBytes(Recovery.SessionPath, new byte[] { 1, 2, 3, 4 });
        Recovery.DeleteAuto();

        ClickPhysical((restartTile.MinX + restartTile.MaxX) * 0.5f * DpiScale,
                      (restartTile.MinY + restartTile.MaxY) * 0.5f * DpiScale);
        // 新语义（2026-09-22 用户定："重启就相当于电脑重启，墨迹不保存"）：
        // **判据和"界面崩了自己重建"那条路正好相反**——那条要求 SessionPath 存在
        //（见 `--uitest` 里"板书必须读得回来"那一条），因为那是 App 自己决定重启、
        // 丢了板书是事故。两处一起改就会把其中一条弄坏。
        Check("点「重启软件」＝ 像电脑重启：不写会话暂存，残留也被删掉",
              RestartRequested && !File.Exists(Recovery.SessionPath),
              $"重启已发起 = {RestartRequested}，会话暂存还在 = {File.Exists(Recovery.SessionPath)}");
        Check("但盘上留了一份自动存档（需要时能找回来）",
              Recovery.AutoSaveExists, $"autosave 存在 = {Recovery.AutoSaveExists}");

        // 留的那一份**要真的解得回来**：只断言"文件存在"等于没验（写个空文件也算存在）。
        int keptStrokes = -1;
        try
        {
            var keptBlob = Recovery.LoadAuto();
            Doc.Clear();
            InkSerializer.LoadInto(Doc, keptBlob);
            keptStrokes = Doc.Strokes.Count;
        }
        catch (Exception ex) { Console.WriteLine("  读回自动存档失败：" + ex.Message); }
        Check("留的那一份解得回来、笔数对得上（白板槽）", keptStrokes == 1,
              $"读回 {keptStrokes} 笔（应为 1 笔）");

        Recovery.DeleteAuto();
        Recovery.ClearRestartCount();

        // 「界面大小」的**重启路径**（2026-10-16 修；用户报"调过界面大小、重启就不居中"）：
        // 新建 UiHost 时工作区必须和屏幕用**同一套单位**（界面逻辑 = 物理 ÷ DPI ÷ UiScale）。
        // `SetUiFactory` 会重建 UiHost——和重启走的是同一个构造函数，所以这里能验到；
        // 运行中换档那条路本来就对（`SetUiScaleFromUi` 会重刷工作区），只有"重启后的第一份"错过。
        {
            Host.Commands.SetUiScale(1.3f);
            SettleFrames(150);
            SetUiFactory(() => new InkUi.FullUi());     // ← 重开界面 = 重建 UiHost（含工作区取数）
            SettleFrames(200);
            ui = CurrentUi as InkUi.FullUi;
            var wa = Host.WorkArea;
            var sc = Host.Screen;
            Check("界面大小 1.3 下重开界面：工作区落在屏幕内（同一套单位，居中不偏）",
                  wa.MaxX <= sc.MaxX + 1f && wa.MaxY <= sc.MaxY + 1f
                  && wa.MaxX - wa.MinX > 100f && wa.MaxY - wa.MinY > 100f,
                  $"WorkArea x[{wa.MinX:F0},{wa.MaxX:F0}] y[{wa.MinY:F0},{wa.MaxY:F0}] / "
                  + $"Screen x[{sc.MinX:F0},{sc.MaxX:F0}]（UiScale={Host.UiScale:F2}）");
            Host.Commands.SetUiScale(1f);               // 还原，别把后面的收尾带偏
            SettleFrames(150);
            SetUiFactory(() => new InkUi.FullUi());
            SettleFrames(150);
            ui = CurrentUi as InkUi.FullUi;
        }

        // ---- 课堂实时分贝仪：更多第 1 排第 4 格（14）入口开关闭环；AI 面板仍从自检入口直接打开 ----
        {
            ui.OpenMoreForTest();
            SettleFrames(250);
            var noiseTile = ui.HubTileRectForTest(14);
            Check("更多 → 分贝仪：第 1 排第 4 格可用",
                  !noiseTile.IsEmpty && ui.HubTileEnabledForTest(14),
                  $"格={noiseTile} enabled={ui.HubTileEnabledForTest(14)}");
            ClickPhysical((noiseTile.MinX + noiseTile.MaxX) * 0.5f * DpiScale,
                          (noiseTile.MinY + noiseTile.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("点分贝仪格：关闭「更多」并开启分贝仪（UiState 同步）",
                  !ui.MoreOpenForTest && NoiseMeter.Open && Host.State.NoiseMeterOpen,
                  $"More={ui.MoreOpenForTest} Open={NoiseMeter.Open} UiState={Host.State.NoiseMeterOpen}");
            ui.OpenMoreForTest();
            SettleFrames(250);
            var noiseTileAgain = ui.HubTileRectForTest(14);
            ClickPhysical((noiseTileAgain.MinX + noiseTileAgain.MaxX) * 0.5f * DpiScale,
                          (noiseTileAgain.MinY + noiseTileAgain.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("再次打开「更多」点分贝仪格：关闭常驻分贝仪（UiState 同步）",
                  !ui.MoreOpenForTest && !NoiseMeter.Open && !Host.State.NoiseMeterOpen,
                  $"More={ui.MoreOpenForTest} Open={NoiseMeter.Open} UiState={Host.State.NoiseMeterOpen}");

            ui.CloseMoreForTest();
            SettleFrames(150);
            InsertSampleAiCardForTest();
            SettleFrames(300);
            Check("插入测试题卡成功（旧 AI 出题面板已清理）",
                  TextBoxCountForTest == 1,
                  $"题卡={TextBoxCountForTest}");

            // 选中框：选择工具点卡片 = 选中，框内拖动 = 移动；笔工具下不拦
            Stroke aiCard = null;
            foreach (var s in Doc.Strokes)
                if (s.Kind == StrokeKind.TextBox) { aiCard = s; break; }
            if (aiCard != null)
            {
                Host.Commands.SetTool(Tool.Marquee);
                SettleFrames(180);
                var cb = aiCard.PaddedBounds;
                float ccx = (cb.MinX + cb.MaxX) * 0.5f;
                float ccy = (cb.MinY + cb.MaxY) * 0.5f + ViewOffsetY;
                ClickPhysical(ccx, ccy);
                SettleFrames(220);
                Check("选择工具：点题卡 = 选中（不需要拖框）",
                      Doc.Selected.Count == 1 && ReferenceEquals(Doc.Selected[0], aiCard),
                      $"选中 {Doc.Selected.Count}");

                float beforeX = aiCard.PaddedBounds.MinX;
                SendMouse((int)ccx, (int)ccy, 0); SettleFrames(60);
                SendMouse((int)ccx, (int)ccy, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(60);
                SendMouse((int)ccx + 100, (int)ccy + 40, 0); SettleFrames(80);
                SendMouse((int)ccx + 100, (int)ccy + 40, Native.MOUSEEVENTF_LEFTUP); SettleFrames(260);
                Check("选择工具：框内拖动 = 移动题卡",
                      aiCard.PaddedBounds.MinX > beforeX + 50f,
                      $"Δx={aiCard.PaddedBounds.MinX - beforeX:F0}");

                // 切到笔：题卡不再拦，笔在卡片上能正常落墨
                Host.Commands.SetTool(Tool.Pen);
                SettleFrames(180);
                int beforeInk = Doc.Strokes.Count;
                var cb2 = aiCard.PaddedBounds;
                float px = (cb2.MinX + cb2.MaxX) * 0.5f;
                float py = (cb2.MinY + cb2.MaxY) * 0.5f + ViewOffsetY;
                SendMouse((int)px, (int)py, 0); SettleFrames(60);
                SendMouse((int)px, (int)py, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(60);
                SendMouse((int)px + 30, (int)py + 20, 0); SettleFrames(80);
                SendMouse((int)px + 30, (int)py + 20, Native.MOUSEEVENTF_LEFTUP); SettleFrames(220);
                Check("笔工具：题卡不挡笔，可以在卡片上落墨",
                      Doc.Strokes.Count > beforeInk && Doc.Selected.Count == 0,
                      $"笔数 {beforeInk} → {Doc.Strokes.Count}，选中 {Doc.Selected.Count}");

                // 墨迹在卡片上面：切回选择工具点它，必须选中墨迹而不是卡片
                Stroke topInk = Doc.Strokes.Count > beforeInk ? Doc.Strokes[^1] : null;
                Host.Commands.SetTool(Tool.Marquee);
                SettleFrames(180);
                ClickPhysical(px + 15, py + 10);
                SettleFrames(220);
                Check("墨迹压在题卡上：点墨迹选中墨迹，不选卡片",
                      topInk != null && Doc.Selected.Count == 1
                      && ReferenceEquals(Doc.Selected[0], topInk),
                      $"选中 {Doc.Selected.Count}，对象={(Doc.Selected.Count == 1 ? Doc.Selected[0].Kind.ToString() : "-")}");
            }
            Doc.Clear();
            Doc.ClearHistory();
            SettleFrames(120);
        }

        // ---- 文本工具：橡皮前入口、点画布输入、自动换行、空框清理、更多兜底 ----
        {
            // 前面的迁移用例把界面留在了「自定义、text 未钉」，这里先恢复成完整档再验主栏。
            ui.SetPinForTest(7, true);
            ui.SetProfileForTest(2);
            SettleFrames(150);
            var textCell = ui.CellRectForTest(7);
            Check("主栏有「文本」格（橡皮前、已钉住）",
                  !textCell.IsEmpty && ui.PinnedForTest(7)
                  && ui.CellIconForTest(7) == "text",
                  $"格 ({textCell.MinX:F0},{textCell.MinY:F0})-({textCell.MaxX:F0},{textCell.MaxY:F0})，"
                  + $"图标 = {ui.CellIconForTest(7)}");
            Check("主栏可见时「更多」不重复文本框",
                  ui.HubTileRectForTest(10).IsEmpty,
                  $"文本框格 = {ui.HubTileRectForTest(10)}");

            void ClickCanvas(float x, float y)
            {
                SendMouse((int)x, (int)y, 0); SettleFrames(60);
                SendMouse((int)x, (int)y, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(80);
                SendMouse((int)x, (int)y, Native.MOUSEEVENTF_LEFTUP); SettleFrames(220);
            }

            ClickPhysical((textCell.MinX + textCell.MaxX) * 0.5f * DpiScale,
                          (textCell.MinY + textCell.MaxY) * 0.5f * DpiScale);
            SettleFrames(250);
            Check("点「文本」= 选中文本工具（不再立刻插框）",
                  Tool == Tool.Text && ui.CellActiveForTest(7)
                  && !TextBoxEditing && TextBoxCountForTest == 0,
                  $"工具={Tool} 高亮={ui.CellActiveForTest(7)} editing={TextBoxEditing} 文本框={TextBoxCountForTest}");
            ui.SelectBandCellForTest(7);
            SettleFrames(150);
            // 2026-12-10：文本改用属性卡片——再点一次「文本」格开卡片（和笔/荧光笔/激光一致）。
            for (int attempt = 0; attempt < 4 && !ui.CardOpenForTest; attempt++)
            {
                ClickPhysical((textCell.MinX + textCell.MaxX) * 0.5f * DpiScale,
                              (textCell.MinY + textCell.MaxY) * 0.5f * DpiScale - attempt);
                SettleFrames(300);
            }
            Check("已经是文本：再点一下 = 打开属性卡片",
                  ui.CardOpenForTest, $"卡片 = {ui.CardOpenForTest}");
            Check("文本卡片：8 个文字色片（默认 18）",
                  ui.CardOpenForTest && ui.CardSwatchCountForTest == 8
                  && MathF.Abs(Host.State.TextFontSize - 18f) < 0.1f,
                  $"卡片={ui.CardOpenForTest} 色片={ui.CardSwatchCountForTest} 字号={Host.State.TextFontSize}");
            // 文字操作条和其他对象**同一套**：永远在下方、贴底时卡在屏幕里，绝不翻到上方。
            var vp = FurnitureViewport;
            var lowSel = new RectF
            {
                MinX = _virtualX + 120f, MinY = vp.MaxY - 90f,
                MaxX = _virtualX + 420f, MaxY = vp.MaxY - 60f,
            };
            var lowBar = SelectionHandles.BarRect(lowSel, UiUnit, vp,
                SelectionHandles.TextBarButtonCount);
            float barBottomLimit = vp.MaxY - SelectionHandles.BarMinBottomMarginLogical * UiUnit;
            Check("文字操作条不翻面：贴底时仍压在框下、下沿卡在屏幕边",
                  lowBar.MaxY > lowSel.MaxY
                  && MathF.Abs(lowBar.MaxY - barBottomLimit) < 1.5f,
                  $"框底={lowSel.MaxY:F0} 条={lowBar.MinY:F0}..{lowBar.MaxY:F0} "
                  + $"下限={barBottomLimit:F0}");

            // 字号 5 档：24 是第 4 档（10/14/18/24/48）。
            float want24 = ui.CardWidthPresetValueForTest(3);
            var sizeCell = ui.CardWidthPresetRectForTest(3);
            ClickPhysical((sizeCell.MinX + sizeCell.MaxX) * 0.5f * DpiScale,
                          (sizeCell.MinY + sizeCell.MaxY) * 0.5f * DpiScale);
            SettleFrames(150);
            Check("文本卡片点字号 24：默认字号直接变 24",
                  MathF.Abs(want24 - 24f) < 0.1f
                  && MathF.Abs(Host.State.TextFontSize - 24f) < 0.1f,
                  $"字号={Host.State.TextFontSize:F0}（该档={want24:F0}）");

            var redSwatch = ui.CardSwatchRectForTest(0);
            ClickPhysical((redSwatch.MinX + redSwatch.MaxX) * 0.5f * DpiScale,
                          (redSwatch.MinY + redSwatch.MaxY) * 0.5f * DpiScale);
            SettleFrames(120);
            Check("文本卡片点红色：默认文字色跟着变",
                  Host.State.TextColor.R > 0.8f && Host.State.TextColor.G < 0.4f,
                  $"文字色 = ({Host.State.TextColor.R:F2},{Host.State.TextColor.G:F2},{Host.State.TextColor.B:F2})");
            ClickPhysical((redSwatch.MinX + redSwatch.MaxX) * 0.5f * DpiScale,
                          (redSwatch.MinY + redSwatch.MaxY) * 0.5f * DpiScale);
            SettleFrames(150);
            Check("再点已选中的红色：打开文字取色板",
                  ui.PenPickerOpenForTest && ui.PenPickerTextForTest,
                  $"open={ui.PenPickerOpenForTest} text={ui.PenPickerTextForTest}");
            var textPicker = ui.PenPickerRectForTest;
            var textCard = ui.CardRectForTest;
            Check("文字取色板贴卡片且不压住卡片",
                  !textPicker.IsEmpty
                  && (textPicker.MaxY <= textCard.MinY + 0.5f
                      || textPicker.MinX >= textCard.MaxX - 0.5f
                      || textPicker.MaxX <= textCard.MinX + 0.5f),
                  $"卡片={textCard} 色板={textPicker}");
            float outX = _virtualX + 10f, outY = _virtualY + 10f;
            if (textCard.Contains(outX, outY) || textPicker.Contains(outX, outY))
                outX = _virtualX + _virtualW - 10f;
            ClickPhysical(outX * DpiScale, outY * DpiScale);
            SettleFrames(120);
            Check("点外面关闭文字取色板", !ui.PenPickerOpenForTest,
                  $"open={ui.PenPickerOpenForTest}");
            ui.CloseCardOverlaysForTest();
            Host.Commands.SelectTextSwatch(1);   // 恢复默认黑（第 2 格），不覆盖红色色位

            float tx = _virtualX + _virtualW * 0.55f;
            float ty = _virtualY + _virtualH * 0.35f;
            ClickCanvas(tx, ty);
            Check("点画布空白：在落点新建文本框并进入编辑",
                  TextBoxEditing && TextBoxCountForTest == 1 && Tool == Tool.Text,
                  $"editing={TextBoxEditing} 文本框={TextBoxCountForTest} 工具={Tool}");
            var tbStroke = Doc.Selected.Count == 1 ? Doc.Selected[0] : null;
            var tb = tbStroke?.TextBox;
            float initialW = tb?.Width ?? 0f;

            string sample = "文本工具自动换行测试：" + new string('长', 160);
            Host.SetTextBoxEditTextForTest(sample);
            SettleFrames(250);
            float maxWOnScreen = _virtualW
                - 32f * MathF.Max(0.75f, tb?.Unit ?? 1f) + 2f;
            Check("输入时自动变宽，到上限后换行长高",
                  tb != null && tb.Width > initialW && tb.Width <= maxWOnScreen
                  && tb.ContentHeight > 60f * MathF.Max(0.75f, tb.Unit),
                  $"宽 {initialW:F0} → {tb?.Width:F0}（上限 {maxWOnScreen:F0}），"
                  + $"高 {tb?.Height:F0}，内容 {tb?.ContentHeight:F0}");
            Check("编辑态不再有底部色带（只剩光标）",
                  ui.ActionRectForTest.IsEmpty && !ui.RailOpenForTest,
                  $"动作={ui.ActionRectForTest}，色带张开={ui.RailOpenForTest}");
            // 2026-12-10：编辑态没有「完成」按钮了——再点一次文本格提交（或点画布外面）。
            var commitCell = ui.CellRectForTest(7);
            ClickPhysical((commitCell.MinX + commitCell.MaxX) * 0.5f * DpiScale,
                          (commitCell.MinY + commitCell.MaxY) * 0.5f * DpiScale);
            SettleFrames(180);
            // 2026-11-02 文本定稿：提交后仍保持 AutoWidth，只有手动拖宽/角缩放才固定宽。
            Check("再点文本格提交：仍自动宽、自动高",
                  !TextBoxEditing && tb != null && tb.AutoWidth && tb.AutoHeight,
                  $"editing={TextBoxEditing} autoW={tb?.AutoWidth} autoH={tb?.AutoHeight}");

            // **默认值 vs 操作条**：卡片只改下一次输入的默认值，操作条只改当前选中的文字。
            if (tb != null)
            {
                float defaultFont = Host.State.TextFontSize;
                SetSelectedTextFontFromUi(48f);
                SettleFrames(120);
                Check("文字操作条字号：只改当前文字，不动色带默认值",
                      MathF.Abs(tb.FontSize - 48f) < 0.1f
                      && MathF.Abs(Host.State.TextFontSize - defaultFont) < 0.1f,
                      $"文字字号={tb.FontSize:F0} 默认字号={Host.State.TextFontSize:F0}");
                Host.Commands.Undo();
                SettleFrames(120);

                var bandColorBefore = Host.State.TextColor;
                SetSelectionColor(InkPalette.PenBand[2].Color);
                SettleFrames(120);
                Check("文字操作条颜色：只改当前文字，不动色带默认色",
                      tb.Ink.B > 0.7f && tb.Ink.R < 0.4f
                      && MathF.Abs(Host.State.TextColor.R - bandColorBefore.R) < 0.01f
                      && MathF.Abs(Host.State.TextColor.G - bandColorBefore.G) < 0.01f
                      && MathF.Abs(Host.State.TextColor.B - bandColorBefore.B) < 0.01f,
                      $"文字色=({tb.Ink.R:F2},{tb.Ink.G:F2},{tb.Ink.B:F2}) "
                      + $"默认色=({Host.State.TextColor.R:F2},{Host.State.TextColor.G:F2},{Host.State.TextColor.B:F2})");
                Host.Commands.Undo();
                SettleFrames(120);
            }

            // 文本框移动：平移写进 Points、Transform 保持单位阵；
            // 撤销/重做不能因为"烘焙"而越移越远。
            if (tbStroke != null && tbStroke.Points.Count > 0)
            {
                var p0 = tbStroke.Points[0];
                var start = new Vector2(p0.X, p0.Y);
                Doc.ApplyTransform(Matrix3x2.CreateTranslation(60f, 40f));
                bool moved = tbStroke.Transform.IsIdentity
                          && MathF.Abs(tbStroke.Points[0].X - (start.X + 60f)) < 0.5f
                          && MathF.Abs(tbStroke.Points[0].Y - (start.Y + 40f)) < 0.5f;
                Doc.Undo();
                bool undone = MathF.Abs(tbStroke.Points[0].X - start.X) < 0.5f
                           && MathF.Abs(tbStroke.Points[0].Y - start.Y) < 0.5f;
                Doc.Redo();
                bool redone = MathF.Abs(tbStroke.Points[0].X - (start.X + 60f)) < 0.5f
                           && MathF.Abs(tbStroke.Points[0].Y - (start.Y + 40f)) < 0.5f;
                Doc.Undo();
                SettleFrames(120);
                Check("文本框移动：平移进 Points；撤销/重做位置不漂",
                      moved && undone && redone
                      && MathF.Abs(tbStroke.Points[0].X - start.X) < 0.5f,
                      $"moved={moved} undone={undone} redone={redone}");
            }

            // 普通文本框：左右整高竖线改宽；四个角等比缩放字号。没有上下边手柄。
            if (tb != null && tbStroke != null)
            {
                float oldOffset = ViewOffsetY;
                ViewOffsetY = -240f;
                var frame = SelectionHandles.FrameOf(new[] { tbStroke });
                var rh = SelectionHandles.CanvasPosition(SelHandle.Right, frame, UiUnit);
                float wBefore = tb.Width;
                float hBefore = tb.Height;
                // 先往左收，给"再拖宽"留出屏幕空间（文本框上限 = 屏幕可用宽）。
                SelectionGestureForTest(rh.X, rh.Y);
                UpdateSelectionGestureForTest(rh.X - 160f, rh.Y);
                EndSelectionGestureForTest();
                Check("拖右侧整高竖线向左：宽变窄，高度仍自动",
                      tb.Width < wBefore - 100f && tb.AutoHeight,
                      $"{wBefore:F0} → {tb.Width:F0}，autoH={tb.AutoHeight}");
                frame = SelectionHandles.FrameOf(new[] { tbStroke });
                rh = SelectionHandles.CanvasPosition(SelHandle.Right, frame, UiUnit);
                wBefore = tb.Width;
                SelectionGestureForTest(rh.X, rh.Y);
                UpdateSelectionGestureForTest(rh.X + 80f, rh.Y);
                EndSelectionGestureForTest();
                Check("再拖右侧整高竖线向右：宽变宽，高度仍自动",
                      tb.Width > wBefore + 60f && tb.AutoHeight,
                      $"{wBefore:F0} → {tb.Width:F0}，autoH={tb.AutoHeight}");

                frame = SelectionHandles.FrameOf(new[] { tbStroke });
                var br = SelectionHandles.CanvasPosition(SelHandle.BottomRight, frame, UiUnit);
                var hitBr = SelectionHandles.HitTest(br.X, br.Y, Doc.Selected, frame, UiUnit);
                Check("右下角命中：是角手柄（不是右边竖线）",
                      hitBr == SelHandle.BottomRight,
                      $"br={br.X:F0},{br.Y:F0} hit={hitBr} frame={frame.CanvasAabb}");
                float fontBefore = tb.FontSize;
                float wBefore2 = tb.Width;
                SelectionGestureForTest(br.X, br.Y);
                UpdateSelectionGestureForTest(br.X + 80f, br.Y + 80f);
                EndSelectionGestureForTest();
                Check("拖右下角：字号变大，宽跟着变",
                      tb.FontSize > fontBefore + 0.1f && tb.Width > wBefore2,
                      $"字号 {fontBefore:F1} → {tb.FontSize:F1}，宽 {wBefore2:F0} → {tb.Width:F0}");

                // 没有上下边手柄：直接拿 Bottom 走手势，不应当改变高度。
                frame = SelectionHandles.FrameOf(new[] { tbStroke });
                var bh = SelectionHandles.CanvasPosition(SelHandle.Bottom, frame, UiUnit);
                float hBottom = tb.Height;
                SelectionGestureForTest(bh.X, bh.Y);
                UpdateSelectionGestureForTest(bh.X, bh.Y + 80f);
                EndSelectionGestureForTest();
                Check("普通文本框没有下边手柄：拖下边不改高度",
                      MathF.Abs(tb.Height - hBottom) < 2f,
                      $"{hBottom:F0} → {tb.Height:F0}");
                ViewOffsetY = oldOffset;
            }

            // 滚动时操作条跟着对象走（画布坐标缓存不因滚轮/拖动视野而重算），
            // 不会一直粘在屏幕下沿——ClassIn 的行为，用户 2026-11-01 确认合理。
            if (Doc.Selected.Count == 1)
            {
                var barCanvasBefore = SelectionBarCanvasRect;
                float savedOffset = ViewOffsetY;
                ViewOffsetY += 400f;
                SettleFrames(30);
                var barCanvasAfter = SelectionBarCanvasRect;
                ViewOffsetY = savedOffset;
                Check("滚动视野：操作条画布位置不重算（跟着对象滚走）",
                      MathF.Abs(barCanvasBefore.MinX - barCanvasAfter.MinX) < 0.5f
                      && MathF.Abs(barCanvasBefore.MinY - barCanvasAfter.MinY) < 0.5f,
                      $"{barCanvasBefore.MinX:F0},{barCanvasBefore.MinY:F0} → "
                      + $"{barCanvasAfter.MinX:F0},{barCanvasAfter.MinY:F0}");
            }

            // 文字的颜色面板只有色板：没有粗细滑条、没有线型行（对文字没意义）。
            // 这些纯几何检查放在双击**之前**：两次点击之间不能塞 SettleFrames。
            var textAabb = SelectionHandles.FrameOf(Doc.Selected).CanvasAabb;
            int tsc = SelectionHandles.SwatchCount;
            var textInkPanel = SelectionHandles.PanelRect(textAabb, UiUnit, FurnitureViewport, tsc, true);
            var normalInkPanel = SelectionHandles.PanelRect(textAabb, UiUnit, FurnitureViewport, tsc, false);
            var sw0 = SelectionHandles.SwatchRect(0, textAabb, UiUnit, FurnitureViewport, tsc, true);
            var swatchPart = SelectionHandles.PanelPartAt(
                (sw0.MinX + sw0.MaxX) * 0.5f, (sw0.MinY + sw0.MaxY) * 0.5f,
                textAabb, UiUnit, FurnitureViewport, SelPanel.Ink, tsc, true);
            Check("文字颜色面板：只有色板，没有粗细/线型",
                  textInkPanel.MaxY - textInkPanel.MinY < normalInkPanel.MaxY - normalInkPanel.MinY - 40f
                  && SelectionHandles.SliderRect(textAabb, UiUnit, FurnitureViewport, tsc, true).IsEmpty
                  && SelectionHandles.StyleCellRect(0, textAabb, UiUnit, FurnitureViewport, tsc, true).IsEmpty
                  && swatchPart == SelectionHandles.PanelPart.SwatchBase,
                  $"高 {textInkPanel.MaxY - textInkPanel.MinY:F0} < 普通 {normalInkPanel.MaxY - normalInkPanel.MinY:F0}；"
                  + $"色片命中={swatchPart}");

            // 文字操作条第 2 格 = 字号下拉：打开后六格都能点中（3 列 × 2 行）。
            RunBarActionForTest(SelectionHandles.BarIndexOf(SelBarButton.FontSize, textBar: true));
            var fCell = SelectionHandles.FontPanelCellRect(
                5, textAabb, UiUnit, FurnitureViewport);
            var fPart = SelectionHandles.PanelPartAt(
                (fCell.MinX + fCell.MaxX) * 0.5f, (fCell.MinY + fCell.MaxY) * 0.5f,
                textAabb, UiUnit, FurnitureViewport, SelPanel.FontSize, tsc, true);
            Check("文字操作条字号格：打开字号下拉，6 格命中",
                  SelPanelOpen == SelPanel.FontSize
                  && fPart == (SelectionHandles.PanelPart)((int)SelectionHandles.PanelPart.FontBase + 5),
                  $"panel={SelPanelOpen} 命中={fPart}");
            SelPanelOpen = SelPanel.None;
            SettleFrames(80);

            // 光标：未选中的文字 = I 字；选中之后 = 移动十字（和 ClassIn 一致）。
            // **放在双击之前**：两次点击之间不能塞好几次 SettleFrames，否则超过 450ms
            // 双击窗口，后面那条"双击进入编辑"会变成两条单击。
            var cb0 = tbStroke?.PaddedBounds ?? default;
            float cc0x = (cb0.MinX + cb0.MaxX) * 0.5f;
            float cc0y = (cb0.MinY + cb0.MaxY) * 0.5f + ViewOffsetY;
            SendMouse((int)cc0x, (int)cc0y, 0);
            SettleFrames(120);
            var selCursor = ComputeCursorKind();
            Doc.Selected.Clear();
            SettleFrames(120);
            SendMouse((int)cc0x, (int)cc0y, 0);
            SettleFrames(120);
            var freeCursor = ComputeCursorKind();
            Check("文字光标：未选中 I 字 / 选中后移动十字",
                  freeCursor == CursorKind.IBeam && selCursor == CursorKind.Move,
                  $"未选中={freeCursor} 选中={selCursor}");

            // 点已有文字：第一下选中（可拖），双击才进入编辑。
            Doc.Selected.Clear();                     // 提交后仍选中着；先模拟“点空白取消选中”
            SettleFrames(120);
            var cb = tbStroke?.PaddedBounds ?? default;
            float ccx = (cb.MinX + cb.MaxX) * 0.5f;
            float ccy = (cb.MinY + cb.MaxY) * 0.5f + ViewOffsetY;
            ClickCanvas(ccx, ccy);
            Check("点已有文字：第一下只选中，不编辑",
                  !TextBoxEditing && TextBoxCountForTest == 1 && Doc.Selected.Count == 1,
                  $"文本框={TextBoxCountForTest} 选中={Doc.Selected.Count} editing={TextBoxEditing}");
            Check("文本工具选中文字：下方操作条出现（七格）",
                  SelectionBarShown && SingleTextBoxSelection,
                  $"barShown={SelectionBarShown} 单选文字={SingleTextBoxSelection}");
            ClickCanvas(ccx, ccy);
            Check("双击已有文字：进入编辑",
                  TextBoxEditing && TextBoxCountForTest == 1,
                  $"文本框={TextBoxCountForTest} editing={TextBoxEditing}");
            Check("编辑文字时：选中框 / 操作条隐藏",
                  TextBoxEditing && !SelectionBarShown,
                  $"editing={TextBoxEditing} barShown={SelectionBarShown}");

            // 多行定位：双击靠上的位置，光标应落在点击处，而不是末尾。
            EndTextBoxEditFromUi(true);
            SettleFrames(120);
            // 提交时可能横向夹回屏幕 / 自动上移视野，包围盒要重新取一次。
            cb = tbStroke?.PaddedBounds ?? default;
            float lineH = (tb?.FontSize ?? 20f) * (tb?.Unit ?? 1f) * 1.55f;
            float clickX = cb.MinX + 40f;
            float clickY = cb.MinY + ViewOffsetY + 18f * (tb?.Unit ?? 1f) + lineH * 0.6f;
            ClickCanvas(clickX, clickY);
            ClickCanvas(clickX, clickY);
            int caretAtClick = TextBoxEditCaretForTest;
            int textLen = tb?.Text?.Length ?? 0;
            Check("双击上方文字：光标落在点击处（不是末尾）",
                  TextBoxEditing && caretAtClick > 0 && caretAtClick < textLen - 5,
                  $"caret={caretAtClick} len={textLen}");
            EndTextBoxEditFromUi(true);
            SettleFrames(120);

            // 老框被清空：整框删除；撤销要恢复“清空前的原文”，不是恢复空框。
            int beforeExistingEmpty = TextBoxCountForTest;
            ClickCanvas(ccx, ccy);
            ClickCanvas(ccx, ccy);
            Host.SetTextBoxEditTextForTest("   ");
            EndTextBoxEditFromUi(true);
            SettleFrames(150);
            Check("老文本框清空后：整框删除",
                  TextBoxCountForTest == beforeExistingEmpty - 1,
                  $"{beforeExistingEmpty} → {TextBoxCountForTest}");
            Host.Commands.Undo();
            SettleFrames(180);
            Check("撤销清空删除：恢复原文字",
                  TextBoxCountForTest == beforeExistingEmpty
                  && tb?.Text != null && tb.Text.Trim().Length > 0,
                  $"文本框={TextBoxCountForTest} 文字长度={tb?.Text?.Length ?? 0}");

            // 新建后不输入就提交：空框必须自己消失，不留隐形对象。
            int beforeEmpty = TextBoxCountForTest;
            ClickCanvas(tx + 40f, ty + 40f);
            EndTextBoxEditFromUi(true);
            SettleFrames(150);
            Check("新建后没输入就结束：空框自动清理",
                  TextBoxCountForTest == beforeEmpty,
                  $"{beforeEmpty} → {TextBoxCountForTest}");

            // 橡皮策略：面积擦只擦墨、**不碰文字**；整笔擦点中文本 = 整框删除（可撤销）。
            if (tbStroke != null)
            {
                var eb = tbStroke.PaddedBounds;
                float ecx = (eb.MinX + eb.MaxX) * 0.5f;
                float ecy = (eb.MinY + eb.MaxY) * 0.5f;
                int beforeArea = TextBoxCountForTest;
                int areaHit = Doc.EraseRectAt(ecx, ecy, 24f, 24f);
                Check("面积擦：只擦墨迹，不碰文本框",
                      TextBoxCountForTest == beforeArea && areaHit == 0,
                      $"文本框 {beforeArea} → {TextBoxCountForTest}，命中 {areaHit}");
                int beforeWhole = TextBoxCountForTest;
                Doc.EraseAt(ecx, ecy, EraserRadius);
                Check("整笔擦：点中文本框 = 删整个框",
                      TextBoxCountForTest == beforeWhole - 1,
                      $"{beforeWhole} → {TextBoxCountForTest}");
                Host.Commands.Undo();
                SettleFrames(120);
                Check("撤销整笔擦：文本框和文字一起回来",
                      TextBoxCountForTest == beforeWhole
                      && tb?.Text != null && tb.Text.Trim().Length > 0,
                      $"文本框={TextBoxCountForTest} 文字长度={tb?.Text?.Length ?? 0}");
            }

            // 编辑中点垃圾桶：先提交再清，必须连编辑宿主一起结束，
            // 否则会留下“文档里没有、屏幕上还能画”的幽灵框（2026-11-15 修）。
            Doc.Clear();
            Doc.ClearHistory();
            SettleFrames(120);
            SetToolFromUi(Tool.Text);
            InsertPlainTextBoxForTest("清屏目标");
            var clearBox = Doc.Selected.Count == 1 ? Doc.Selected[0] : null;
            if (clearBox != null)
            {
                BeginTextBoxEdit(clearBox);
                Host.SetTextBoxEditTextForTest("清屏目标");
                SettleFrames(150);
                var trashBox = ui.CellRectForTest(15);
                ClickPhysical((trashBox.MinX + trashBox.MaxX) * 0.5f * DpiScale,
                              (trashBox.MinY + trashBox.MaxY) * 0.5f * DpiScale);
                SettleFrames(250);
                Check("编辑中点垃圾桶：先提交再清，编辑宿主跟着收掉",
                      !TextBoxEditing && TextBoxCountForTest == 0,
                      $"editing={TextBoxEditing} 文本框={TextBoxCountForTest}");
                Host.Commands.Undo();
                SettleFrames(150);
                Check("垃圾桶清掉的文本框能撤销回来",
                      TextBoxCountForTest == 1 && !TextBoxEditing,
                      $"文本框={TextBoxCountForTest} editing={TextBoxEditing}");
                Doc.Clear();
                Doc.ClearHistory();
                SettleFrames(120);
            }

            // 编辑中点击画布空白：**同一下**就出新输入框，旧框变成普通显示、
            // 不再带操作条（ClassIn 的行为，用户 2026-11-02 报过我们原来会留着旧框选中）。
            Doc.Clear();
            Doc.ClearHistory();
            SettleFrames(120);
            SetToolFromUi(Tool.Text);
            InsertPlainTextBoxForTest("旧文字");
            var oldBox = Doc.Selected.Count == 1 ? Doc.Selected[0] : null;
            if (oldBox != null)
            {
                BeginTextBoxEdit(oldBox);
                Host.SetTextBoxEditTextForTest("旧文字");
                SettleFrames(120);
                int beforeClick = TextBoxCountForTest;
                ClickCanvas(_virtualX + 50f, _virtualY + 60f);
                SettleFrames(220);
                Check("编辑中点击空白：旧框取消选中，同一下出现新输入框",
                      TextBoxEditing && TextBoxCountForTest == beforeClick + 1
                      && !Doc.Selected.Contains(oldBox),
                      $"editing={TextBoxEditing} 文本框={beforeClick}→{TextBoxCountForTest} "
                      + $"旧框仍选中={Doc.Selected.Contains(oldBox)}");
                EndTextBoxEditFromUi(true);       // 新框是空的 → 自动清理
                SettleFrames(120);
            }

            Doc.Clear();
            Doc.ClearHistory();
            SettleFrames(120);

            // 未钉住（老用户迁移后的状态）：主栏没有，更多里也**不再**给文本框兜底。
            ui.SetProfileForTest(1);
            ui.SetPinForTest(7, false);
            SettleFrames(150);
            Check("未钉住时主栏没有「文本」格", ui.CellRectForTest(7).IsEmpty,
                  $"格 = {ui.CellRectForTest(7)}");
            ui.OpenMoreForTest();
            SettleFrames(250);
            var tbTile = ui.HubTileRectForTest(10);
            Check("未钉住时「更多」也不再保留文本入口", tbTile.IsEmpty,
                  $"格 = {tbTile}");
            ui.SetPinForTest(7, true);
            ui.SetProfileForTest(2);
            ui.CloseMoreForTest();
            SettleFrames(150);
        }

        Console.WriteLine($"  结果: {pass} 项通过, {fail} 项失败");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }


    /// <summary>
    /// **图形那格的界面入口自检**（2026-09-19：给圆 / 三角形 / 平行四边形补真机入口）。
    ///
    /// 为什么单独一支、不塞进 `--paneltest`：
    ///   · paneltest 是"球 → 按钮带"那条最小闭环，项数是**写进报告里的 100**；
    ///     往里加用例会把那个数字改掉，"这次和上次哪里不一样"就说不清了；
    ///   · 这一支要**按真键**（SendInput 发 Ctrl+Alt+O），比 paneltest 慢、也更依赖桌面环境，
    ///     单独一支好在"合成输入不可用"时整支 SKIP，不拖累别的用例。
    ///
    /// 四段：
    ///   A. 上带是**七段**，逐段点一遍 → 工具切成对应的那一种（"真机上点得到"的判据）；
    ///   B. 三个新热键（圆 / 三角形 / 平行四边形）**真按一次** → 工具跟着切；
    ///   C. 用点段选出来的那三种工具**在画布上画一笔** → StrokeKind 就是那一种
    ///      （工具切对了 ≠ 画得出来，最终答案在 StrokeKind 上）；
    ///   D. 主条"图形"那一格的**图标跟着当前种类变**（七种两两不同）。
    /// </summary>
    private void ShapeBandTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 图形那格的界面入口自检（七段 / 三个新热键 / 主条图标）===");

        if (SkipIfNoSyntheticInput("图形界面入口自检")) { _quit = true; return; }

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-32} {detail}");
        }

        void ClickPhysical(float x, float y)
        {
            SendMouse((int)x, (int)y, 0);                            SettleFrames(80);
            SendMouse((int)x, (int)y, Native.MOUSEEVENTF_LEFTDOWN);  SettleFrames(60);
            SendMouse((int)x, (int)y, Native.MOUSEEVENTF_LEFTUP);    SettleFrames(320);
        }

        // 起手和 paneltest 一样：关穿透、挂产品界面、清空文档（判据要确定）。
        PassMode = PassThroughMode.LayeredTransparent;
        PassThrough = false;
        foreach (var w in _windows) ApplyPassThroughStyle(w);
        SetUiFactory(() => new InkUi.FullUi());
        Doc.Clear();
        Doc.ClearHistory();
        Tool = Tool.Pen;
        SettleFrames(300);

        var ui = CurrentUi as InkUi.FullUi;
        if (ui == null)
        {
            Console.WriteLine($"  界面没挂上：当前 = {CurrentUi.Name}");
            ExitCode = 1;
            _quit = true;
            return;
        }

        // 图形那一格从左到右、从上到下分别是什么。**这里是期望值**
        // （界面那边读的是 FullUi.ShapeRows，一行一个数组）：
        // 自检要是也从界面那张表里读，就成了"自己和自己比"。
        var want = new (Tool tool, string name)[]
        {
            (Tool.Line, "直线"), (Tool.Rectangle, "矩形"), (Tool.Ellipse, "椭圆"),
            (Tool.Circle, "圆"), (Tool.Triangle, "三角形"),
            (Tool.Parallelogram, "平行四边形"), (Tool.Arrow, "箭头"),
            // 2026-09-19：坐标轴那一批**接在末尾**（用户要求"所有图形都从图形框那个入口进"）。
            // **数轴那一段当天晚些又撤掉了**（用户："把快捷栏最后一个图标删掉，我感觉用不到"），
            // 所以第一行到此为止是 8 段、坐标系是最后一段。撤的是**入口**：
            // `StrokeKind.NumberLine` 留在存档里，老板书里的数轴照样能打开、能选中、能删
            // （见 计划-图形工具.md 11.2）。
            (Tool.Coordinate, "坐标系"),

            // **第二行（2026-09-20 第五批）**：四种曲线。用户定的入口是
            // "图形框里加第二行，高频的只要一行"——所以第一行八段一个没动。
            //
            // ⚠ **2026-09-22 用户重排了行首三格**（原话："椭圆排在第二行的最前面，
            // 然后是椭圆的……图标前三个是椭圆，双曲线，抛物线"）：
            //   ① 焦点椭圆 ② 双曲线 ③ 抛物线 —— 三个**圆锥曲线**连在一起。
            //   2026-12-22 起三件各合并为一张卡，显示开关与方向在画完选中后的数学属性条里改。
            //   注意段落号是按**工具名**找的（`ShapeSegmentIndexForTest`），所以这次重排
            //   不会让下面任何一条断言点错格子。
            (Tool.ConicEllipse, "焦点椭圆"),
            (Tool.Hyperbola, "双曲线"), (Tool.Parabola, "抛物线"),
            (Tool.Sine, "正弦"), (Tool.Cosine, "余弦"),
            // 2026-09-20 第十六批：**波浪线**（用户："还有一个另外的**很多周期的波浪**的弦函数线"）。
            // 它和正弦是同一条曲线，差别只在**这一拖管什么**：
            // 正弦的框宽 = 一个周期（讲"一个周期的图象"）、波浪线的框宽 = 要画多长
            //（周期由振幅定，讲周期性用）。所以两格紧挨着排，曲线那一行七格。
            (Tool.Wave, "波浪线"),
            // 2026-09-20 第十五批：**正切**（用户："可以画正切"）。它和正弦 / 余弦同族
            // （都在第二行这一族曲线上），但**一笔**画完：按下是原点、拖出去是以它为中心的框
            //（见 StrokeKind.Tangent）。⚠ 它在余弦**后面**——同一族的曲线连着排。
            (Tool.Tangent, "正切"),
            // 同一天又搬进来两个**立体图形**（照 InkClass 的 case 6/7）：
            // 一次拖出外接矩形，底面被挡住的那半圈是虚线。
            (Tool.Cylinder, "圆柱"), (Tool.Cone, "圆锥"),
            // 2026-09-20 第十三批：**圆台**（用户："再加一个圆台"）。和圆柱 / 圆锥同族
            //（一笔拖出外接矩形），所以紧挨着它们放。
            (Tool.ConeFrustum, "圆台"),
            // 2026-09-20 第十四批：**球**（用户："在加入球"）。一笔拖外接矩形。
            // ⚠ 位置按用户同一天的口径改过："把球放在旋转体后面" —— 所以它在圆台之后、
            // 棱柱之前（旋转体那一组"柱 / 锥 / 台 / 球"连着排）。
            (Tool.Sphere, "球"),
            // 2026-09-20 第十一批：**棱柱**（3/4/5/6 棱柱 ＋ 直/斜）。两笔，
            // 而且那一格"再点一次换一档"（和直线的线型同构，见 §32）。
            (Tool.Prism, "棱柱"),
            // 2026-09-20 第十二批：**棱锥 / 棱台**（见 §34）。它们和棱柱是**一族**
            //（同样的两笔、同样的 3/4/5/6 档、同样的"直"吸附），所以紧挨着排。
            (Tool.Pyramid, "棱锥"), (Tool.Frustum, "棱台"),
            // ⚠ **长方体 / 四面体那两段撤掉了**（同一天，用户："那两格似乎可以删除掉了"）——
            // 所以这张期望表里也没有它们了，但**画法与存档都还在**（下面单列一条断言钉住
            // "能画、没入口"这第三种状态，正因为"有入口的那些"这张表管不到它们）。
            // 行结构见下面的 `wantRowLens`（2026-09-20 第十三批从两行改成三行）。
        };
        // 图形那一格的**行结构**（每行几段）——**期望值，独立于界面那张表**。
        // 加图形时必须一起改：下面先断一句"各行加起来 = want 的段数"，对不上就红
        //（这就是"自检表本身也要被卡住"那条规矩在这里的落点）。
        // 2026-09-20 第十三批：从"两行 8+10"改成"三行 8+4+6"——第二行 10 段时每格
        // 只有 55 宽，低于"每段 ≥ 60"那条量出来的门槛（见 计划-图形工具.md §35）；
        // 第十四批加球：第三行 6 → **7** 段（604 ÷ 7 ≈ 81，还在门槛之上）。
        // 第十五批加正切、第十六批加波浪线：**第二行 4 → 6** 段（604 ÷ 6 ≈ 101）。
        // 2026-09-22 加椭圆（带焦点）：**第二行 6 → 7** 段（604 ÷ 7 ≈ 86，和第三行一样宽，
        // 仍在"每段 ≥ 60"那条门槛之上）。
        // 2026-09-22 加「图库」；2026-10-17 并进主工具条「收藏」格后，图形带的动作段
        // 已撤掉——所以最后一行只剩 7 个图形，不再有独立动作段。
        int[] wantRowLens = { 8, 7, 7 };
        /** 图形带里不再有独立动作段（图库入口已归主工具条）。 */
        const int actionSegs = 0;

        // 上带只在"指针落在面板上"时张开（见 FullUi.RailHoverZone）。点完一格、画完一笔
        // 之后指针可能在画布上，所以每次要点段之前先把指针挪回主条等它张开。
        // 合成鼠标**偶尔会丢一次移动**（paneltest 里也见过），给三次机会。
        void EnsureRailOpen()
        {
            var bar = ui.BarRectForTest;
            int px = (int)((bar.MinX + bar.MaxX) * 0.5f * DpiScale);
            int py = (int)((bar.MinY + bar.MaxY) * 0.5f * DpiScale);
            // **等到"完全张开"（≥0.99），不是"过 0.5 就当开"**（2026-10-09）：
            // 动画中途（比如 0.63）时带子矮一截——后面量的是"完全张开"的 layout，
            // 采样抓在半路就会误报"第 4 行出了带子"。合成鼠标偶尔丢移动，给三次机会。
            //
            // ⚠ **写字后必须先"离开"再回来**（2026-10-09 色带硬规则）：拖着画完一笔，
            // 指针停在画布上——判定区从没见过"指针在后"的那一帧；直接跳回条上会被
            // "离开一次"规则一直挡着（2026-10-09 实测：rail=0.00，点击落空、报"拖动太短"）。
            // 真实笔的悬停是连续的、从画布到条上会先经过区外；合成输入是一跳——所以
            // 这里替它走真实路径：先回画布正中（区外）再回条上。
            for (int attempt = 0; attempt < 3 && ui.RailValueForTest < 0.99f; attempt++)
            {
                SendMouse((int)(_virtualX + _virtualW * 0.5f), (int)(_virtualY + _virtualH * 0.5f), 0);
                SettleFrames(150);
                SendMouse(px, py - attempt, 0);
                SettleFrames(700);
            }
        }

        void ClickSegment(int i)
        {
            var seg = ui.SegmentRectForTest(i);
            ClickPhysical((seg.MinX + seg.MaxX) * 0.5f * DpiScale,
                          (seg.MinY + seg.MaxY) * 0.5f * DpiScale);
        }

        // 让上带回到"图形"那一格，再把指针挪回主条等它张开。
        // **每一步都要重新做**：上带是跟着当前工具走的（CellForTool），按过换工具的热键
        // 或换成笔之后，它显示的是**那个工具**的设置条——这时去点"第 3 段"会点在
        // 别的设置条上（笔那格是一排色片），点出来的结果和图形毫无关系。
        // C 段第一次跑就是这么点空的。
        void GotoShapeBand()
        {
            var cell = ui.CellRectForTest(10);
            ClickPhysical((cell.MinX + cell.MaxX) * 0.5f * DpiScale,
                          (cell.MinY + cell.MaxY) * 0.5f * DpiScale);
            EnsureRailOpen();
        }

        // 面板现在是**启动即展开**的（用户 2026-09-27 定的默认态），所以正常情况下这一段
        // 什么都不用做。留着兜底：万一哪天默认态又改回收起（或者这里的界面是中途换过的），
        // 点一下"收起格"旁边的球把它掰开，后面才不会"一段都点不到"。
        if (!ui.ExpandedForTest)
        {
            var bb = ui.QueryBounds();
            ClickPhysical((bb.MinX + bb.MaxX) * 0.5f * DpiScale,
                          (bb.MinY + bb.MaxY) * 0.5f * DpiScale);
            SettleFrames(300);
        }
        Check("面板是展开的（不然面板上的格子一个都点不到）",
              ui.ExpandedForTest, $"展开 = {ui.ExpandedForTest}");

        // ================= A. 每一段都点得到 =================
        //
        // ⚠ 段数**不写死在文案里**（"十七段"这种字眼一加图形就过期）：下面几条断言全用
        // `want.Length` / `n` 现算。
        Console.WriteLine($"  -- A. 上带图形格（{want.Length} 段）：逐段点一遍，工具真的切了 --");
        GotoShapeBand();

        int n = ui.BandSegmentCountForTest;
        Check($"自检表：行结构 {string.Join("＋", wantRowLens)} = {want.Length} 个图形 ＋ {actionSegs} 段动作",
              wantRowLens.Sum() == want.Length + actionSegs && wantRowLens.All(v => v > 0),
              $"{string.Join("＋", wantRowLens)} = {wantRowLens.Sum()}（期望 {want.Length + actionSegs}）");
        Check($"图形那格的上带是 {want.Length + actionSegs} 段（{wantRowLens.Length} 行：{string.Join("＋", wantRowLens)}）",
              n == want.Length + actionSegs && InkUi.FullUi.ShapeRowCountForTest == wantRowLens.Length,
              $"段数 {n}（期望 {want.Length + actionSegs}），行数 {InkUi.FullUi.ShapeRowCountForTest}"
              + $"（期望 {wantRowLens.Length}）");

        // **上带里的"空隙"也归界面**（2026-10-17 用户报"图库那行有的图标箭头、有的十字"）：
        // 光标由"这一点算不算界面"决定；以前只认"正压在某一段上"，段与段之间那 6px 的缝
        // 会落回画布光标（图形工具 = 十字）→ 同一块面板里两种光标。现在整块带子都算界面。
        {
            var seg0 = ui.SegmentRectForTest(0);
            var seg1 = ui.SegmentRectForTest(1);
            float gx = (seg0.MaxX + seg1.MinX) * 0.5f;      // 两段之间的缝
            float gy = (seg0.MinY + seg0.MaxY) * 0.5f;
            bool claimed = ui.PointerMove(new UiPointerEvent(gx, gy, 0.5f, false, false));
            Check("上带段间空隙也归界面（光标统一箭头，不再十字）", claimed,
                  $"缝里 ({gx:F0},{gy:F0}) 算界面 = {claimed}");
        }

        // 段宽和越界：段宽 = 可用宽 ÷ **本行**段数，所以各行各有各的宽度。
        // "挤到看不清" ＝ 这个入口等于没有，所以宽度本身就是判据（图标 18 逻辑像素，
        // 60 的门槛给的是"图标四周还留得下 20 像素空白"）——2026-09-20 第十三批
        // 就是这条把"第二行 10 段（每格 55 宽）"当场拦下来的，所以才改成三行。
        //
        // 行分组按**自检自己那份 `wantRowLens`** 走（不读界面的行表，那成了自己和自己比）；
        // 每行再从界面拿一次段矩形，验"行不重叠、都在带子里"。
        var bandRect = ui.BandRectForTest;
        float minW = float.MaxValue, maxRight = float.MinValue;
        var rowTop = new float[wantRowLens.Length];
        var rowBottom = new float[wantRowLens.Length];
        for (int r = 0; r < wantRowLens.Length; r++) { rowTop[r] = float.MaxValue; rowBottom[r] = float.MinValue; }
        int segIdx = 0;
        for (int r = 0; r < wantRowLens.Length; r++)
        {
            for (int c = 0; c < wantRowLens[r]; c++, segIdx++)
            {
                var rr = ui.SegmentRectForTest(segIdx);
                minW = MathF.Min(minW, rr.MaxX - rr.MinX);
                maxRight = MathF.Max(maxRight, rr.MaxX);
                rowTop[r] = MathF.Min(rowTop[r], rr.MinY);
                rowBottom[r] = MathF.Max(rowBottom[r], rr.MaxY);
            }
        }
        Check($"{want.Length + actionSegs} 段都画得下（每段 ≥ 60 宽、最右一段不越出上带）",
              n == want.Length + actionSegs && minW >= 60f && maxRight <= bandRect.MaxX + 0.5f,
              $"最窄 {minW:F0} 逻辑像素（门槛 60），上带宽 {bandRect.MaxX - bandRect.MinX:F0}");
        // 各行**不许叠在一起**，而且都要落在带子里——带子为多行长得更高
        // （见 FullUi.BandHeightLogical），这一条就是钉住"长得够高"。
        bool rowsOk = true;
        string rowNote = "";
        for (int r = 0; r < wantRowLens.Length; r++)
        {
            if (rowTop[r] < bandRect.MinY - 0.5f || rowBottom[r] > bandRect.MaxY + 0.5f)
            { rowsOk = false; rowNote = $"第 {r + 1} 行出了带子"; }
            if (r > 0 && rowTop[r] < rowBottom[r - 1] - 0.5f)
            { rowsOk = false; rowNote = $"第 {r + 1} 行和第 {r} 行叠了"; }
        }
        Check($"{wantRowLens.Length} 行不重叠、且都在带子里（带子为多行长得更高）",
              rowsOk,
              rowsOk
                  ? "各行 y " + string.Join(" / ", Enumerable.Range(0, wantRowLens.Length)
                        .Select(r => $"{rowTop[r]:F0}..{rowBottom[r]:F0}"))
                    + $"，带子 y {bandRect.MinY:F0}..{bandRect.MaxY:F0}"
                  : rowNote + $"[诊断] 带子 y {bandRect.MinY:F0}..{bandRect.MaxY:F0}，"
                    + $"行4 {rowTop[^1]:F0}..{rowBottom[^1]:F0}，rail={ui.RailValueForTest:F2}，"
                    + $"画中={Host.State.IsDrawing}，现在带子 y {ui.BandRectForTest.MinY:F0}..{ui.BandRectForTest.MaxY:F0}");

        // == 指针停在**任何一行**上，带子都得留得住（不许收） ==
        //
        // 用户 2026-09-20 报的 bug 就是这一条："**鼠标移动到第一行的任何图形位置，
        // 色带会收起来**"——根因是"焦点在面板上"的判定区用了**一行**的带子高
        //（`Tokens.BandHeight`），而这一格是三行：指针挪到上面那两行就落到判定区外面，
        // 220 毫秒后带子收回。
        //
        // 所以判据要**逐行**来，而且要看**两件事**：判定为悬停（`RailHoverForTest`）
        // 和真的没收（`RailOpenForTest`）—— 只看前者的话，"判定区对了但动画被别处打断"
        // 会溜过去。停 400 毫秒是故意的：慢隐要 800ms 才动，等短了测的就是"它没来得及收"，
        // 那正是这条要钉的"留得住"。
        {
            string badRow = "";
            for (int r = 0; r < wantRowLens.Length && badRow.Length == 0; r++)
            {
                EnsureRailOpen();
                // 段矩形 / 带子矩形都是**逻辑**坐标，合成鼠标要的是屏幕像素 → 乘 DpiScale
                //（和上面 `EnsureRailOpen` 同一个口径）。
                int cx = (int)((bandRect.MinX + bandRect.MaxX) * 0.5f * DpiScale);
                int cy = (int)((rowTop[r] + rowBottom[r]) * 0.5f * DpiScale);
                SendMouse(cx, cy, 0);
                SettleFrames(400);
                if (!ui.RailHoverForTest || !ui.RailOpenForTest)
                    badRow = $"第 {r + 1} 行（y {cy}）：悬停={ui.RailHoverForTest}，张开={ui.RailOpenForTest}"
                           + $"[诊断] rail={ui.RailValueForTest:F2}，画中={Host.State.IsDrawing}，"
                           + $"带子现在 y {ui.BandRectForTest.MinY:F0}..{ui.BandRectForTest.MaxY:F0}";
            }
            Check($"{wantRowLens.Length} 行的**每一行**都留得住带子（指针停上去不许收）",
                  badRow.Length == 0,
                  badRow.Length == 0
                      ? $"逐行停 400 毫秒，带子一直张开（带子 y {bandRect.MinY:F0}..{bandRect.MaxY:F0}）"
                      : badRow);
        }

        // **哪几格该有档位点、各有几档**——期望值独立写在下面这张表里。
        // 用户 2026-09-20 提的两条都落在这上面：
        //   · "你把档位点挪到图标右边"（位置）—— 那条只有出图看得见；
        //   · "抛物线页增加小圆点"（**这一格原来没有点**）—— 这条能断，而且该断：
        //     它有"再点一次换一档"却一直没给点，是**漏的**（和加图形忘了自检同一类）。
        // 所以这里逐段比：该有几档就几档，别的图形必须 0。
        {
            var pipWant = new Dictionary<Tool, int>
            {
                [Tool.Line] = 3,        // 实 / 虚 / 点
                [Tool.Prism] = 4, [Tool.Pyramid] = 4, [Tool.Frustum] = 4,   // 三 / 四 / 五 / 六
                // 焦点椭圆 / 双曲线 / 抛物线：2026-12-22 起各只有一张合并卡，不再画前切档。
                // 2026-09-24：「坐标系」也成了"再点一次换一档"的那一格（带网格 / 不带网格）
                // ——这一档是从「更多」抽屉挪过来的，**一样要给点**：
                // 用户当天紧接着就提了"它档位之间是有切换按钮的，你可以参照一下其他那个切换逻辑"。
                [Tool.Coordinate] = 2,
            };
            int pipOk = 0, pipNo = 0;
            var pipWrong = new List<string>();
            for (int i = 0; i < want.Length; i++)
            {
                int wantCount = pipWant.TryGetValue(want[i].tool, out int c) ? c : 0;
                var (gotCount, gotCur) = ui.ShapePipsForTest(i);
                bool ok = gotCount == wantCount && (gotCount == 0 || (gotCur >= 0 && gotCur < gotCount));
                if (ok && gotCount > 0) pipOk++; else if (ok) pipNo++;
                if (!ok)
                    pipWrong.Add($"{want[i].name}：{gotCount} 个（期望 {wantCount}）");
            }
            Check("档位点：**该有的那几格**有（直线 3 / 坐标系 2 / 棱柱族 4），焦点椭圆 / 双曲线 / 抛物线等合并卡没有档位点",
                  pipWrong.Count == 0,
                  pipWrong.Count > 0
                      ? string.Join("；", pipWrong)
                      : $"有档位的 {pipOk} 格、没档位的 {pipNo} 格，当前档也都在范围内");
        }

        for (int i = 0; i < want.Length; i++)
        {
            EnsureRailOpen();
            ClickSegment(i);
            Check($"第 {i + 1} 段「{want[i].name}」点得到、工具切了",
                  Host.State.Tool == want[i].tool,
                  $"工具 = {Host.State.Tool}（期望 {want[i].tool}）");
        }

        // ---- 名单一致性：三份"图形"判据必须一一对应 ----
        //
        // 2026-09-20 收敛之后，"哪些是图形"只剩三个入口，维度不同但**必须同步**：
        //   · `Engine.IsShapeTool(Tool)`  = 这个工具**画出来的是图形**（**含数轴**——
        //     它没有面板入口了，但画法还在，老存档里的数轴要能选中、能删）；
        //   · `FullUi` 的两张段表         = 面板上**有入口**的那些（**不含数轴**）；
        //   · `Stroke.IsShapeKind(Kind)`  = 按种类的"参数化图形"那一份
        //     （Model 与 Selection 共用；**矩形不在里面，是故意的**：它的局部 AABB 就是
        //      自己的边界、选中后走通用框那套八向柄，不参与"按参数算墨迹框 / 发定义元素手柄"）。
        //
        // 这里逐段对照"有入口的必须能画；除矩形外还必须算参数化图形"。
        // 加新图形时漏改一处，这一条立刻红——而不是等到"画出来点不中"才发现。
        bool namesAgree = true;
        string nameNote = "";
        for (int i = 0; i < want.Length; i++)
        {
            var kind = KindOfShapeTool(want[i].tool);
            if (!IsShapeTool(want[i].tool))
            {
                namesAgree = false;
                nameNote = $"「{want[i].name}」面板上有入口，但 Engine.IsShapeTool 说它不是图形工具";
                break;
            }
            if (kind != StrokeKind.Rectangle && !Stroke.IsShapeKind(kind))
            {
                namesAgree = false;
                nameNote = $"「{want[i].name}」的 Kind = {kind}，但 Stroke.IsShapeKind 说它不是参数化图形";
                break;
            }
        }
        Check("名单一致：面板十二段 ↔ Engine.IsShapeTool ↔ Stroke.IsShapeKind 三方对得上",
              namesAgree,
              namesAgree ? $"逐段核对 {want.Length} 段（矩形落在 ShapeKind 之外，故意的）" : nameNote);
        // 另一头单独验一句：**能画、但面板上没入口**的那些（2026-09-19 撤的数轴、
        // 2026-09-20 第十二批撤的长方体 / 四面体）——撤的是**入口**，画法与存档都留着。
        // 不单列的话，上面对照表只会看"有入口的那些"，这第三种状态就没人管了
        //（而它恰恰是最容易出事的一种：以为删干净了，结果旧板书打开少一条）。
        var noEntry = new (Tool tool, string name)[]
        {
            (Tool.NumberLine, "数轴"),
            (Tool.Cuboid, "长方体"),
            (Tool.Tetrahedron, "四面体"),
        };
        foreach (var (tool, name) in noEntry)
        {
            Check($"名单一致：「{name}」**能画、但面板没入口**（撤的是入口，不是画法）",
                  IsShapeTool(tool) && !InkUi.FullUi.HasShapeEntryForTest(tool),
                  $"能画 = {IsShapeTool(tool)}，"
                  + $"有入口 = {InkUi.FullUi.HasShapeEntryForTest(tool)}");
            Check($"名单一致：「{name}」的种类仍算参数化图形（旧板书要能选中、能移动）",
                  Stroke.IsShapeKind(KindOfShapeTool(tool)),
                  $"Kind = {KindOfShapeTool(tool)}");
        }

        // **自检表本身也要被卡住**——这一条是给"**以后每个新增图形都要自检**"立的规矩。
        //
        // 做法：把引擎里所有"能画的图形"**枚举出来**（`IsShapeTool` 说了算），要求它们
        // 一个不漏地出现在上面两张表里。以后新加一种图形、只要忘了写进自检表，
        // **这条当场红**——而不是像棱锥 / 棱台这一轮那样，靠用户上手才发现。
        //
        // （为什么要"枚举 + 集合比较"，而不是"再数一遍个数"：个数对不上说明不了**谁**漏了，
        //   而这里错了会直接把名字打出来。）
        var engineShapes = Enum.GetValues<Tool>().Where(IsShapeTool).ToArray();
        var listedTools = want.Select(w => w.tool).Concat(noEntry.Select(n => n.tool)).ToArray();
        var missingShapes = engineShapes.Where(t => !listedTools.Contains(t)).ToArray();
        var extraShapes = listedTools.Where(t => !engineShapes.Contains(t)).ToArray();
        Check("自检覆盖：引擎里**每一个**图形都在自检表里（新增图形忘了写自检 → 这里红）",
              missingShapes.Length == 0 && extraShapes.Length == 0,
              missingShapes.Length > 0
                  ? $"自检表漏了：{string.Join(" / ", missingShapes)}"
                  : extraShapes.Length > 0
                      ? $"自检表里多出（引擎说它不是图形）：{string.Join(" / ", extraShapes)}"
                      : $"引擎 {engineShapes.Length} 个图形 = 自检表 {listedTools.Length} 个"
                        + $"（有入口 {want.Length} ＋ 没入口 {noEntry.Length}），两边完全对上");

        // ================= A2. 抛物线那格：**合并卡，画前不再切档** =================
        //
        // 2026-12-22 用户拍板：抛物线只留一张卡，卡片图标固定开口向上；
        // 具体开口方向画的时候由拖动主方向吸附，画完可在数学属性条改。
        // 这里验三件事：
        //   ① 点第一下 = 选中抛物线，默认档仍是 OpenUp；
        //   ② 再点不切档，图标固定为 parabola，且没有档位点；
        //   ③ 别的图形仍按各自规则，不被这条影响。
        Console.WriteLine("  -- A2. 抛物线格：合并卡，画前不再切档 --");
        GotoShapeBand();
        int paraSeg = InkUi.FullUi.ShapeSegmentIndexForTest(Tool.Parabola);   // 按工具名找（不写死段号）
        ClickSegment(paraSeg);
        Check("抛物线：点第一下 = 选中它，默认档仍是「开口上」",
              Host.State.Tool == Tool.Parabola && Host.State.ParabolaAxis == CurveAxis.OpenUp,
              $"工具 {Host.State.Tool}、档位 {Host.State.ParabolaAxis}");
        Check("抛物线：合并卡图标固定为 parabola、没有档位点",
              ui.ShapeIconNameForTest(paraSeg) == "parabola"
              && ui.ShapePipsForTest(paraSeg) == (0, 0),
              $"{ui.ShapeIconNameForTest(paraSeg)} / {ui.ShapePipsForTest(paraSeg)}");

        for (int k = 0; k < 2; k++)
        {
            EnsureRailOpen();
            ClickSegment(paraSeg);                    // 再点一次：不切档，仍只是选中它
            Check($"抛物线：第 {k + 2} 次点仍是同一工具、默认档不变、图标固定且无档位点",
                  Host.State.Tool == Tool.Parabola && Host.State.ParabolaAxis == CurveAxis.OpenUp
                  && ui.ShapeIconNameForTest(paraSeg) == "parabola"
                  && ui.ShapePipsForTest(paraSeg) == (0, 0),
                  $"工具 {Host.State.Tool}、档位 {Host.State.ParabolaAxis}、"
                  + $"图标 {ui.ShapeIconNameForTest(paraSeg)}、点 {ui.ShapePipsForTest(paraSeg)}");
        }

        // 别的图形**不许**被这条规则影响：连点两次三角形，还是三角形。
        EnsureRailOpen();
        ClickSegment(4);                              // 第一行第 5 段 = 三角形
        EnsureRailOpen();
        ClickSegment(4);
        Check("别的图形：再点一次仍然是它自己（这条规则只对抛物线）",
              Host.State.Tool == Tool.Triangle, $"工具 {Host.State.Tool}");

        // ================= A3. 直线那一段：**再点一次 = 换一档线型** =================
        //
        // 用户 2026-09-20 定（落地记在 计划-图形工具.md §27.1）：
        // "点击直线的图标，它会变成虚线，再点击变成点虚线，再点击又变成直线……
        //  这样就可以在虚实之间切换，而且又**省了好几个空间格**"。
        //
        // 验五件事（缺哪一件都可能"看着绿其实没做"）：
        //   ① **一轮三档**：实线 → 虚线 → 点线 → 实线（第四下回到起点，不是停在点线）；
        //   ② 那一格的**图标名**跟着换（不换的话，老师看不出点第二下有没有生效）；
        //   ③ 新画出来的直线**真的带那一档**（几何层，不只是界面显示）；
        //   ④ **只影响以后画的**：先画好的那条一个字节都不许动；
        //   ⑤ 别的图形**不吃这一档**（画出来一律实线）——这条钉住"只给直线"的口径。
        Console.WriteLine("  -- A3. 直线格：再点一次换一档线型（实线 → 虚线 → 点线）--");
        GotoShapeBand();

        // 先归零：不写死"进来时一定是实线、一定是直线工具"——前面任何一段点过它就会错位。
        // **两个条件都要判**：工具不是直线时，点它只是"选中它"（不换档）；
        // 工具已经是直线时，点它才换档。最多四下一。
        for (int k = 0; k < 4
             && (Host.State.Tool != Tool.Line || Host.State.LineDash != StrokeDash.Solid); k++)
        {
            EnsureRailOpen();
            ClickSegment(0);                          // 第一行第 1 段 = 直线
        }
        Check("直线：点它 = 选中直线，当前档是**实线**",
              Host.State.Tool == Tool.Line && Host.State.LineDash == StrokeDash.Solid,
              $"工具 {Host.State.Tool}、档位 {Host.State.LineDash}");
        Check("直线：实线那一档的图标名 = line",
              ui.ShapeIconNameForTest(0) == "line", ui.ShapeIconNameForTest(0));

        Doc.Clear();
        Doc.ClearHistory();
        // 落点和 C 段同一套：画布中上部，别落到屏幕下沿的面板上（那就变成点按钮了）。
        int ldX = (int)(_virtualX + _virtualW * 0.28f);
        int ldY = (int)(_virtualY + _virtualH * 0.42f);
        void DragLine(int x, int y)
        {
            SendMouse(x, y, 0);                                       SettleFrames(60);
            SendMouse(x, y, Native.MOUSEEVENTF_LEFTDOWN);             SettleFrames(60);
            SendMouse(x + 130, y + 60, 0);                            SettleFrames(40);
            SendMouse(x + 260, y + 120, 0);                           SettleFrames(40);
            SendMouse(x + 260, y + 120, Native.MOUSEEVENTF_LEFTUP);   SettleFrames(220);
        }

        // 第一条：实线（用来验 ④"老的那条不受影响"）。
        DragLine(ldX, ldY);
        var oldLine = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("直线·实线档：新画的直线带**实线**",
              oldLine != null && oldLine.Kind == StrokeKind.Line && oldLine.Dash == StrokeDash.Solid,
              $"对象 {Doc.Strokes.Count} 个，线型 "
              + $"{(oldLine == null ? "（没画出来）" : oldLine.Dash.ToString())}（期望 Solid）");

        // 一轮三档：点一下换一档，图标名跟着换。
        var dashRun = new (StrokeDash want, string icon)[]
        {
            (StrokeDash.Dashed, "lineDash"),
            (StrokeDash.Dotted, "lineDot"),
            (StrokeDash.Solid, "line"),               // 第四下回到实线（一轮闭环）
        };
        for (int k = 0; k < dashRun.Length; k++)
        {
            EnsureRailOpen();
            ClickSegment(0);                          // 再点一次 = 换一档
            Check($"直线：第 {k + 2} 次点 = 换到 {dashRun[k].want}（工具没变）",
                  Host.State.Tool == Tool.Line && Host.State.LineDash == dashRun[k].want,
                  $"工具 {Host.State.Tool}、档位 {Host.State.LineDash}（期望 {dashRun[k].want}）");
            Check($"直线：图标名跟着变成 {dashRun[k].icon}",
                  ui.ShapeIconNameForTest(0) == dashRun[k].icon, ui.ShapeIconNameForTest(0));

            // 第三下（点线）那一档顺手验"画出来真的是点线"——三档各画一条就够说明问题，
            // 不必每档都拖一次（拖一次要等 400 毫秒，这段会白长三倍）。
            if (dashRun[k].want == StrokeDash.Dotted)
            {
                DragLine(ldX, ldY + 200);
                var dotLine = Doc.Strokes.Count == 2 ? Doc.Strokes[1] : null;
                Check("直线·点线档：新画的直线带**点线**",
                      dotLine != null && dotLine.Kind == StrokeKind.Line
                      && dotLine.Dash == StrokeDash.Dotted,
                      $"对象 {Doc.Strokes.Count} 个，线型 "
                      + $"{(dotLine == null ? "（没画出来）" : dotLine.Dash.ToString())}（期望 Dotted）");
                Check("直线：换档**只影响以后画的**，先前那条实线一个字节没动",
                      oldLine != null && oldLine.Dash == StrokeDash.Solid,
                      $"先前那条 = {(oldLine == null ? "（没了）" : oldLine.Dash.ToString())}（期望 Solid）");
            }
        }

        // ⑤ 别的图形不吃这一档：切到矩形再画一条，必须是实线（哪怕直线那格刚切过点线）。
        EnsureRailOpen();
        ClickSegment(1);                              // 第一行第 2 段 = 矩形
        DragLine(ldX, ldY + 400);
        var rectLine = Doc.Strokes.Count == 3 ? Doc.Strokes[2] : null;
        Check("别的图形不吃这一档：矩形画出来仍然是**实线**",
              Host.State.Tool == Tool.Rectangle
              && rectLine != null && rectLine.Kind == StrokeKind.Rectangle
              && rectLine.Dash == StrokeDash.Solid,
              $"对象 {Doc.Strokes.Count} 个，矩形线型 "
              + $"{(rectLine == null ? "（没画出来）" : rectLine.Dash.ToString())}（期望 Solid）");
        Doc.Clear();
        Doc.ClearHistory();

        // ================= A4. 焦点椭圆 / 双曲线：**合并成一张卡，默认态直接画** =================
        //
        // 2026-12-22 三件试点拍板：两格各合并为一张卡，画前不再切档。
        //   · 双曲线：默认带渐近线（HyperbolaAsymptotes = true）；
        //   · 焦点椭圆：始终带两颗焦点点，焦点三角形默认关（EllipseFocusTriangle = false）。
        // 再点同一格不再切档、图标固定、没有档位点；开关改由选中后的数学属性条负责。
        // 这一段盯三件事：
        //   ① 卡片默认态 / 图标 / 无档位点；② 真机画出来按默认态落字段与屏幕像素；
        //   ③ 对象级开关 SetShowAsymptotes / SetFocusTriangle 仍能实时生效（属性条底座）。
        Console.WriteLine("  -- A4. 焦点椭圆 / 双曲线：合并成一张卡，默认态直接画 --");
        GotoShapeBand();
        int hySeg = InkUi.FullUi.ShapeSegmentIndexForTest(Tool.Hyperbola);          // 按工具名找（不写死段号）
        int ceSeg = InkUi.FullUi.ShapeSegmentIndexForTest(Tool.ConicEllipse);

        // 下面两条**屏幕像素**断言要数品红（照 --curvetest 那一套），所以这一段先换成品红，
        // 段落末尾再换回原来的颜色（后面的 B/C/D 段不该受这一段影响）。
        var colorBeforeA4 = Host.State.PaletteBase;
        Host.Commands.SetColor(new Color4(1f, 0f, 1f, 1f));

        // 渐近线上"离曲线足够远"的一个取样点（照 --pixelerasetest 4b 段那套）＋
        // "数它周围那一小块的品红像素"。**为什么要数像素**：见下面"无渐近线"那条断言
        // ——只查字段的话，"字段对了、屏幕上那两条虚线还留着"这种 bug 照不出来
        //（第一版就是这么漏的，用户一眼就看见了）。
        Vector2 AsymSample(Stroke s)
        {
            // 自检台守护（2026-10-09 收编）：合成输入丢一下 = 对象没画出来（s == null）或
            // 画成了别的图形、连轮廓都还没有——以前这里直接 NRE，把整个应用带崩
            //（屏幕上弹"启动失败"，看着像产品坏了，其实只是自检自己没判空）。
            // 现在返回 NaN → 后面 InkAt(NaN) = -1 → 断言照常判红，不再崩。
            if (s == null || s.Kind != StrokeKind.Hyperbola)
                return new Vector2(float.NaN, float.NaN);
            var outline = s.ShapeOutline();
            if (outline == null || outline.Count == 0)
                return new Vector2(float.NaN, float.NaN);
            for (int side = -1; side <= 1; side += 2)
            {
                var (from, to) = s.HyperbolaAsymptoteLocal(side);
                for (int k = 1; k < 20; k++)
                {
                    var q = Vector2.Lerp(from, to, k / 20f);
                    float d = float.MaxValue;
                    for (int m = 0; m < outline.Count; m++)
                        if (!Stroke.IsOutlineBreak(outline[m]))
                            d = MathF.Min(d, Vector2.Distance(q, outline[m]));
                    if (d > 14f) return q;
                }
            }
            return new Vector2(float.NaN, float.NaN);
        }
        int InkAt(Vector2 q) => float.IsNaN(q.X)
            ? -1
            : ScreenProbe.CountMagenta((int)q.X - 18, (int)q.Y - 18, 36, 36);

        // 选中双曲线（合并卡没有画前切档，默认值就是有渐近线）。
        for (int k = 0; k < 2 && Host.State.Tool != Tool.Hyperbola; k++)
        {
            EnsureRailOpen();
            ClickSegment(hySeg);
        }
        Check("双曲线：点它 = 选中它，默认有渐近线（HyperbolaAsymptotes = true）",
              Host.State.Tool == Tool.Hyperbola && Host.State.HyperbolaAsymptotes,
              $"工具 {Host.State.Tool}、档 {Host.State.HyperbolaAsymptotes}");
        Check("双曲线：合并卡图标固定为 hyperbola、没有档位点",
              ui.ShapeIconNameForTest(hySeg) == "hyperbola"
              && ui.ShapePipsForTest(hySeg) == (0, 0),
              $"{ui.ShapeIconNameForTest(hySeg)} / {ui.ShapePipsForTest(hySeg)}");
        EnsureRailOpen();
        ClickSegment(hySeg);
        Check("双曲线：再点一次不切档（仍是有渐近线、图标不变、无档位点）",
              Host.State.Tool == Tool.Hyperbola && Host.State.HyperbolaAsymptotes
              && ui.ShapeIconNameForTest(hySeg) == "hyperbola"
              && ui.ShapePipsForTest(hySeg) == (0, 0),
              $"工具 {Host.State.Tool}、档 {Host.State.HyperbolaAsymptotes}、"
              + $"图标 {ui.ShapeIconNameForTest(hySeg)}、点 {ui.ShapePipsForTest(hySeg)}");

        // 真机画一条（双曲线是**两笔**：渐近线框 → 曲线经过的点）。
        // `midCheck` 在**两笔之间**跑——那一刻半成品还在引擎手里（没进文档），
        // 正好用来验 ④"画的过程里渐近线一直在"。
        int hyX = (int)(_virtualX + _virtualW * 0.30f);
        int hyY = (int)(_virtualY + _virtualH * 0.34f);
        void DragHyperbola(int x, int y, Action midCheck)
        {
            SendMouse(x, y, 0);                                       SettleFrames(60);
            SendMouse(x, y, Native.MOUSEEVENTF_LEFTDOWN);             SettleFrames(60);
            SendMouse(x + 130, y + 60, 0);                            SettleFrames(40);
            SendMouse(x + 260, y + 120, 0);                           SettleFrames(40);
            SendMouse(x + 260, y + 120, Native.MOUSEEVENTF_LEFTUP);   SettleFrames(160);   // 第 1 笔完
            midCheck();
            // 第 2 笔：**也是一次完整的按下-拖-松手**（照 --curvetest ⑧ 段那套；
            // 只发移动 + 松手是**不算一笔**的——自检第一版就这么写的，画出来 0 个对象）。
            SendMouse(x + 300, y + 80, 0);                            SettleFrames(50);
            SendMouse(x + 300, y + 80, Native.MOUSEEVENTF_LEFTDOWN);   SettleFrames(60);
            SendMouse(x + 330, y + 60, 0);                            SettleFrames(50);
            SendMouse(x + 340, y + 50, Native.MOUSEEVENTF_LEFTUP);     SettleFrames(240);   // 第 2 笔完 → 提交
        }

        Doc.Clear();
        Doc.ClearHistory();
        bool midAsymOn = false;
        DragHyperbola(hyX, hyY, () => midAsymOn = ActiveStroke != null && ActiveStroke.ShowAsymptotes);
        var hyOn = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("双曲线·默认态：画出来带那两条虚线（ShowAsymptotes = true）",
              hyOn != null && hyOn.Kind == StrokeKind.Hyperbola && hyOn.ShowAsymptotes,
              hyOn == null ? $"对象 {Doc.Strokes.Count} 个（没画出来）"
                           : $"Kind {hyOn.Kind}、渐近线 {hyOn.ShowAsymptotes}（期望 true）");
        Check("双曲线：画的过程中也画渐近线（两笔之间为 true）",
              midAsymOn, $"两笔之间 ShowAsymptotes = {midAsymOn}");
        // **屏幕上也真有那两条虚线**（不是只在字段里）：在离曲线 > 14 像素的那段虚线上数品红。
        var qOnAsym = AsymSample(hyOn);
        Doc.InvalidateAll();
        SettleFrames(200);
        int asymInkOn = InkAt(qOnAsym);
        Check("双曲线·默认态：屏幕上**真有**那两条虚线（离曲线 14 像素以外那块有墨）",
              asymInkOn > 20, $"{asymInkOn} 个品红像素（门槛 20）");

        // 属性条接入前先验对象级开关：关掉渐近线必须同时重建几何缓存，屏幕上不能残留虚线。
        hyOn?.SetShowAsymptotes(false);
        Check("双曲线：对象级关掉渐近线（ShowAsymptotes = false）",
              hyOn != null && !hyOn.ShowAsymptotes,
              hyOn == null ? "（没对象）" : $"ShowAsymptotes = {hyOn.ShowAsymptotes}");
        var qOffAsym = AsymSample(hyOn);
        Doc.InvalidateAll();
        SettleFrames(200);
        int asymInkOff = InkAt(qOffAsym);
        Check("双曲线：对象关掉渐近线后屏幕上**一个虚线墨点都没有**（缓存跟着重建）",
              asymInkOff == 0, $"{asymInkOff} 个品红像素（期望 0；非 0 就是缓存没重建）");
        hyOn?.SetShowAsymptotes(true);

        // ---- 焦点椭圆：合并卡，默认只带两颗焦点点、焦点三角形关 ----
        EnsureRailOpen();
        ClickSegment(ceSeg);
        Check("焦点椭圆：点它 = 选中它，默认只带两颗焦点点、焦点三角形关",
              Host.State.Tool == Tool.ConicEllipse && !Host.State.EllipseFocusTriangle,
              $"工具 {Host.State.Tool}、档 {Host.State.EllipseFocusTriangle}");
        Check("焦点椭圆：合并卡图标固定为 ovalFocus、没有档位点",
              ui.ShapeIconNameForTest(ceSeg) == "ovalFocus"
              && ui.ShapePipsForTest(ceSeg) == (0, 0),
              $"{ui.ShapeIconNameForTest(ceSeg)} / {ui.ShapePipsForTest(ceSeg)}");
        EnsureRailOpen();
        ClickSegment(ceSeg);
        Check("焦点椭圆：再点一次不切档（焦点三角形仍关、图标不变、无档位点）",
              Host.State.Tool == Tool.ConicEllipse && !Host.State.EllipseFocusTriangle
              && ui.ShapeIconNameForTest(ceSeg) == "ovalFocus"
              && ui.ShapePipsForTest(ceSeg) == (0, 0),
              $"工具 {Host.State.Tool}、档 {Host.State.EllipseFocusTriangle}、"
              + $"图标 {ui.ShapeIconNameForTest(ceSeg)}、点 {ui.ShapePipsForTest(ceSeg)}");
        Check("两格并存：第一行的「椭圆」和这一格是**两个格子、两张图标**（不是同一个）",
              InkUi.FullUi.ShapeSegmentIndexForTest(Tool.Ellipse) != ceSeg
              && ui.ShapeIconNameForTest(InkUi.FullUi.ShapeSegmentIndexForTest(Tool.Ellipse)) == "oval",
              $"「椭圆」段 {InkUi.FullUi.ShapeSegmentIndexForTest(Tool.Ellipse)} 图标 "
              + $"{ui.ShapeIconNameForTest(InkUi.FullUi.ShapeSegmentIndexForTest(Tool.Ellipse))}、"
              + $"「焦点椭圆」段 {ceSeg} 图标 {ui.ShapeIconNameForTest(ceSeg)}");

        int ceX = (int)(_virtualX + _virtualW * 0.30f);
        int ceY = (int)(_virtualY + _virtualH * 0.62f);
        void DragConicEllipse(int x, int y)
        {
            SendMouse(x, y, 0);                                       SettleFrames(60);
            SendMouse(x, y, Native.MOUSEEVENTF_LEFTDOWN);             SettleFrames(60);
            SendMouse(x + 130, y + 60, 0);                            SettleFrames(40);
            SendMouse(x + 260, y + 120, 0);                           SettleFrames(40);
            SendMouse(x + 260, y + 120, Native.MOUSEEVENTF_LEFTUP);   SettleFrames(240);
        }

        Doc.Clear();
        Doc.ClearHistory();
        DragConicEllipse(ceX, ceY);
        var ceOn = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("焦点椭圆·默认态：画出来不连焦点三角形（FocusTriangle = false）",
              ceOn != null && ceOn.Kind == StrokeKind.ConicEllipse && !ceOn.FocusTriangle,
              ceOn == null ? $"对象 {Doc.Strokes.Count} 个（没画出来）"
                           : $"Kind {ceOn.Kind}、焦点三角形 {ceOn.FocusTriangle}（期望 false）");
        int cePiecesDefault = ceOn == null ? -1 : ceOn.InkPieces().Count(pc => pc.Pts.Count >= 2);
        int ceAuxDefault = ceOn == null ? -1 : ceOn.InkPieces().Count(pc => pc.Aux);
        Check("焦点椭圆·默认态：3 笔主几何（椭圆 ＋ 两颗焦点点）、虚线辅助槽为 0",
              cePiecesDefault == 3 && ceAuxDefault == 0,
              $"主几何 {cePiecesDefault} 笔（期望 3）、Aux {ceAuxDefault}（期望 0）");
        ceOn?.SetFocusTriangle(true);
        int cePiecesOn = ceOn == null ? -1 : ceOn.InkPieces().Count(pc => pc.Pts.Count >= 2);
        int ceAuxOn = ceOn == null ? -1 : ceOn.InkPieces().Count(pc => pc.Aux);
        Check("焦点椭圆：对象级打开焦点三角形 → 4 笔主几何、仍无 Aux",
              ceOn != null && ceOn.FocusTriangle && cePiecesOn == 4 && ceAuxOn == 0,
              $"FocusTriangle {ceOn?.FocusTriangle}、主几何 {cePiecesOn} 笔（期望 4）、"
              + $"Aux {ceAuxOn}（期望 0）");
        ceOn?.SetFocusTriangle(false);
        Doc.Clear();
        Doc.ClearHistory();
        Host.Commands.SetColor(colorBeforeA4);            // 品红只借这一段用（见段首注释）

        // ================= A5. 坐标系那格：**再点一次 = 换一档（带网格 / 不带网格）** =========
        //
        // 用户 2026-09-24："那个更多里面现在有一个显示网格，我打算把它挪到图形里面的那个坐标系，
        // ……点一下切换成网格，点一下网格没了。" 于是这一档从「更多」抽屉那一行（**已经拿掉**）
        // 挪到图形面板，**和抛物线 / 直线 / 双曲线 / 椭圆同构**（同一个格再点一次换一档）。
        //
        // 盯四件事：
        //   ① 一轮两档（点第二下换过去，再点一下转回来）；② 图标名跟着换（`axes` / `axesGrid`）；
        //   ③ **档真的落到"下一笔画的坐标系"上**（真手势拖一个，看它的 `Grid`）；
        //   ④ 抽屉里**不再有**那一行（防"挪了没删"——那样两处都能改，用户会以为是两个开关）。
        // ⚠ ③ 之后那一下还要记一条引擎的**分派规则**（原来在抽屉那行上就有的）：
        //   **选中了坐标系 → 改的是选中的那些；没选中 → 才翻"新画的默认值"**。
        Console.WriteLine("  -- A5. 坐标系格：再点一次换一档（带网格 / 不带网格）--");
        GotoShapeBand();
        int axSeg = InkUi.FullUi.ShapeSegmentIndexForTest(Tool.Coordinate);   // 按工具名找（不写死段号）

        // 归零到"不带网格"那一档（最多三下：选中它 / 换一档 / 再换回来）
        for (int k = 0; k < 3
             && (Host.State.Tool != Tool.Coordinate || Host.State.CoordGridDefault); k++)
        {
            EnsureRailOpen();
            ClickSegment(axSeg);
        }
        Check("坐标系：点它 = 选中它，当前档 = **不带网格**（默认档）",
              Host.State.Tool == Tool.Coordinate && !Host.State.CoordGridDefault,
              $"工具 {Host.State.Tool}、档 {Host.State.CoordGridDefault}");
        Check("坐标系：不带网格那一档的图标名 = axes",
              ui.ShapeIconNameForTest(axSeg) == "axes", ui.ShapeIconNameForTest(axSeg));

        EnsureRailOpen();
        ClickSegment(axSeg);                              // 再点一次 = 换一档
        Check("坐标系：第 2 次点 = 换到**带网格**（工具没变）",
              Host.State.Tool == Tool.Coordinate && Host.State.CoordGridDefault,
              $"工具 {Host.State.Tool}、档 {Host.State.CoordGridDefault}（期望 True）");
        Check("坐标系：图标名跟着变成 axesGrid（同一张图多一层细格线）",
              ui.ShapeIconNameForTest(axSeg) == "axesGrid", ui.ShapeIconNameForTest(axSeg));

        // ③ 档落到"下一笔"：真手势拖一个坐标系出来（照 --axistest ① 那套鼠标动作）
        {
            Doc.Clear();
            Doc.ClearHistory();
            float ax0 = _virtualX + _virtualW * 0.28f, ay0 = _virtualY + _virtualH * 0.18f;
            float abw = _virtualW * 0.28f, abh = _virtualH * 0.30f;
            SendMouse((int)ax0, (int)ay0, 0);                              SettleFrames(60);
            SendMouse((int)ax0, (int)ay0, Native.MOUSEEVENTF_LEFTDOWN);    SettleFrames(60);
            for (int i = 1; i <= 4; i++)
            {
                SendMouse((int)(ax0 + abw * i / 4f), (int)(ay0 + abh * i / 4f), 0);
                SettleFrames(30);
            }
            SendMouse((int)(ax0 + abw), (int)(ay0 + abh), Native.MOUSEEVENTF_LEFTUP); SettleFrames(220);
            var axOn = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
            Check("坐标系：带网格那一档画出来的坐标系**真的带网格**（Grid = true）",
                  axOn != null && axOn.Kind == StrokeKind.Coordinate && axOn.Grid,
                  axOn == null ? "没有对象" : $"Kind {axOn.Kind}、网格 {axOn.Grid}（期望 true）");
            // 网格比轴线细一半、淡一半：几何是**两段**（主几何只有轴线，网格走辅助槽）——
            // 这是 2026-09-24 "变细变淡" 的落点，也是"一个几何只能有一种描边"的直接后果。
            Check("坐标系：网格自成一笔身份、单独一段几何（细/淡就是这么落地的）",
                  axOn != null && axOn.InkPieces().Any(p => p.Grid)
                  && axOn.BuildAuxGeometry(Gfx.D2DFactory) != null,
                  axOn == null ? "没有对象"
                               : $"网格笔数 {axOn.InkPieces().Count(p => p.Grid)}、"
                                 + $"辅助几何 {(axOn.BuildAuxGeometry(Gfx.D2DFactory) != null ? "有" : "无")}");

            // 第 3 次点：⚠ 刚才画出来的那个**还选中着**（画完自动选中），于是按引擎的分派规则
            //（`ToggleSelectionGrid`：**选中了就改它们、没选中才翻"新画的默认值"**）
            // 这一下改的是**那个对象**，默认档不动。这正是老师的实际用法：
            // 画完发现"这个要格子" → 再点一下这一格就给它加上（日志会印"1 个对象 → 关"）。
            EnsureRailOpen();
            ClickSegment(axSeg);
            Check("坐标系：刚画完那个还选中着 → 这一点改的是**它**（默认档不动）",
                  axOn != null && !axOn.Grid && Host.State.CoordGridDefault,
                  $"对象网格 {axOn?.Grid}、默认档 {Host.State.CoordGridDefault}（期望 False / True）");

            // 第 4 下：**清掉选中**再点 → 才轮到"新画的默认值"（转回不带网格，留给后面的段）
            Doc.Clear();
            Doc.ClearHistory();
            Doc.SelectOnly(Array.Empty<Stroke>());
            SettleFrames(120);
            EnsureRailOpen();
            ClickSegment(axSeg);
            Check("坐标系：没选中任何东西时，这一点翻的是**新画的默认值**（转回不带网格）",
                  !Host.State.CoordGridDefault, $"档 {Host.State.CoordGridDefault}（期望 False）");
        }

        // ④ 「更多」抽屉里**不该再有**「坐标系网格」那一行（按标签找，找不到 = 空矩形）
        {
            var staleRow = ui.RowRectByLabelForTest("坐标系网格");
            Check("更多面板：**没有**「坐标系网格」那一行了（挪走了就删干净）",
                  staleRow.MaxY <= staleRow.MinY,
                  $"找到的行高 {staleRow.MaxY - staleRow.MinY:F0}（期望 0）");
        }

        // ================= B. 图形**一个热键都没有**（用户 2026-09-19 定）=================
        //
        // 用户原话："图形不需要加快捷键，通通取消掉"。原来给圆 / 三角形 / 平行四边形 /
        // 坐标系 / 数轴 配过 `Ctrl+Alt+O/T/G/F/N`，这一轮全撤——它们的入口就是上面那 8 段。
        //
        // 判据分两层，缺一层都可能"看着绿其实没撤干净"：
        //   ① **对表查**：那几个组合在任何作用域里都不许再绑着动作；
        //   ② **真按一次**：合成键盘发一个 `Ctrl+Alt+O`，工具**不许**变——
        //      这一层防的是"表里删了、注册那一路还留着"。
        //
        // ⚠ `Ctrl+Alt+T` 2026-09-30～10-04 曾借给穿透；穿透抬到 `Ctrl+Alt+Shift+T` 之后
        // 五个组合（O/T/G/F/N）全部退役，这里一起查。
        Console.WriteLine("  -- B. 图形一个热键都没有 --");
        var retired = new (string chord, ushort vk)[]
        {
            ("Ctrl+Alt+O", 'O'), ("Ctrl+Alt+T", 'T'), ("Ctrl+Alt+G", 'G'),
            ("Ctrl+Alt+F", 'F'), ("Ctrl+Alt+N", 'N'),
        };
        foreach (var (chord, vk) in retired)
        {
            var c = new KeyChord(KeyChord.ModCtrl | KeyChord.ModAlt, vk);
            var hit = Keys.Bindings.FirstOrDefault(b => b.Chord.Equals(c));
            Check($"退役键 {chord} 不再绑任何动作", hit == null,
                  hit == null ? "表里没有这一条"
                              : $"还绑着「{KeyMap.Describe(hit.Action)}」（{hit.Scope}）");
        }

        Host.Commands.SetTool(Tool.Line);
        SettleFrames(150);
        SendCtrlAlt('O');
        SettleFrames(400);
        Check("真按一次 Ctrl+Alt+O：工具一动不动（图形确实没有键了）",
              Host.State.Tool == Tool.Line,
              $"工具 = {Host.State.Tool}（期望 Line）");

        // ================= C. **每一个有入口的图形**都真拖一笔，画出来就是那一种 =================
        //
        // ⚠ 这一段原来是**抽查 6 个**（"每次拖拽要等几帧，省时间"），结果正好漏在
        // 棱锥 / 棱台身上（用户："锥体和台体只能画四棱"）。省下的那几秒，换来的是
        // **一个图形入口整整没走过一遍**——不值。现在**逐段全拖**：
        // 判据表就是上面那张 `want`（有入口的那些），一个都跑不掉。
        //
        // 两件事**不再由人写**（写了就会跟不上）：
        //   · **拖几笔** → 问引擎 `ShapeStepCount(tool)`（它是从那张三笔表算出来的）；
        //   · **段号** → 问界面 `ShapeSegmentIndexForTest(tool)`。
        Console.WriteLine($"  -- C. 逐个图形真拖一笔（{want.Length} 个）：StrokeKind 就是那一种 --");
        // 落点在画布中上部：面板在屏幕下沿，别画到面板上（那就变成点按钮了）。
        //
        // ⚠ 格子是"每行 4 个、行距 120"**从上面往下排**的，所以**图形越多、最后几个越靠下** ——
        // 2026-09-20 第十六批加到 21 个时，最后那格正好排进了面板（症状是"对象 0 个"，
        // 看着像功能坏了）。所以起点取在画布 30% 高处、行距收紧到 120：
        // 21 个图形最底下一格的落点是 `0.30 × 1800 ＋ 5 × 120 ＝ 1140`，
        // 再加拖出去的 120 也才 1260，离下沿的面板还有一大截。
        int dragX = (int)(_virtualX + _virtualW * 0.28f);
        int dragY = (int)(_virtualY + _virtualH * 0.30f);
        for (int i = 0; i < want.Length; i++)
        {
            var d = want[i];
            Doc.Clear();
            Doc.ClearHistory();
            GotoShapeBand();
            ClickSegment(InkUi.FullUi.ShapeSegmentIndexForTest(d.tool));

            // 一个图形一格（互相别叠上），按引擎说的**笔数**一笔一笔拖
            int x = dragX + (i % 4) * 260, y = dragY + (i / 4) * 120;
            int steps = ShapeStepCount(d.tool);
            for (int k = 0; k < steps; k++)
            {
                // 第 1 笔拖 260×120（比"太短不产生对象"的阈值大得多）；第 2 笔（多笔图形的
                // "方向 / 深度 / 顶上那个中心"）拖 160×40——和 --prismtest 那套最短两笔同一个口径。
                int dx = k == 0 ? 260 : 160, dy = k == 0 ? 120 : 40;
                SendMouse(x, y, 0);                                    SettleFrames(60);
                SendMouse(x, y, Native.MOUSEEVENTF_LEFTDOWN);           SettleFrames(60);
                SendMouse(x + dx / 2, y + dy / 2, 0);                   SettleFrames(40);
                SendMouse(x + dx, y + dy, 0);                           SettleFrames(40);
                SendMouse(x + dx, y + dy, Native.MOUSEEVENTF_LEFTUP);   SettleFrames(k + 1 < steps ? 120 : 220);
            }

            var s = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
            var kindWant = KindOfShapeTool(d.tool);      // 期望值**从引擎问**，不再表里再抄一遍
            Check($"「{d.name}」：点段选的工具、拖 {steps} 笔，画出来就是它",
                  Host.State.Tool == d.tool && s != null && s.Kind == kindWant,
                  $"工具 = {Host.State.Tool}，对象 {Doc.Strokes.Count} 个，"
                  + $"Kind = {(s == null ? "（一个对象都没有）" : s.Kind.ToString())}"
                  + $"（期望 {kindWant}）");
        }
        Doc.Clear();
        Doc.ClearHistory();

        // ================= D. 主条那一格的图标跟着种类变 =================
        Console.WriteLine("  -- D. 主条「图形」那一格的图标跟着当前种类变 --");
        var icons = new List<string>();
        foreach (var (tool, name) in want)
        {
            Host.Commands.SetTool(tool);
            SettleFrames(120);
            string icon = ui.CellIconForTest(10);
            bool changed = icons.Count == 0 || icon != icons[icons.Count - 1];
            Check($"「{name}」那一格的图标 = {icon}", changed,
                  changed
                      ? $"（上一种是 {(icons.Count == 0 ? "还没切过" : icons[icons.Count - 1])}）"
                      : $"和上一种「{icons[icons.Count - 1]}」是同一张图——切了种类图标没跟着变");
            icons.Add(icon);
        }
        Check("十二种图形的图标两两不同",
              icons.Distinct().Count() == want.Length, string.Join(" → ", icons));

        // ---- D2. 没选中图形工具时，这一格画的是**通用图标** ----
        //
        // 用户 2026-09-22 定："图形图标在未选中时，默认使用最初始的圆框（Fluent 官方
        // 通用的图标）；当选中它并再选中一个具体图形时，图标就显示为矩形。"
        // 判据必须和绘制同一条（`FullUi` 里那句 `active ? ShapeIcon : Cells[8].Icon`），
        // 所以这里挑几个**不是图形**的工具，逐个问一遍——它们都不该画成某一种具体图形。
        Console.WriteLine("  -- D2. 没选中图形工具 → 这一格回到通用图标 --");
        foreach (var t in new[] { Tool.Pen, Tool.Eraser, Tool.Marquee, Tool.Capture })
        {
            Host.Commands.SetTool(t);
            SettleFrames(120);
            string icon = ui.CellIconForTest(10);
            Check($"手里是{t}时，图形那一格画通用图标",
                  icon == "shapes", $"画的是 {icon}（期望 shapes）");
        }
        // 再切回一种图形：必须**立刻**回到那一种（不是"切走了就再也不跟着变"）。
        Host.Commands.SetTool(Tool.Rectangle);
        SettleFrames(120);
        Check("切回矩形：图标立刻跟着回到矩形",
              ui.CellIconForTest(10) == "square", $"画的是 {ui.CellIconForTest(10)}（期望 square）");
        // 这一段是**真渲染过的**：图标名一旦拼错，`IconAtlas.Draw` 会当场抛
        // （那条"绝不画一个空图标了事"的规矩），所以它同时就是
        // "自绘的图标（oval / parallelogram / axes / parabola / hyperbola / sine / cosine
        // 那几张）画得出来"的判据——它们在图标库里不存在，
        // `ShapeIconFor` 里名字写错了只会在这里露出来。

        Console.WriteLine($"  结果: {pass} 项通过, {fail} 项失败");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }


    /// <summary>
    /// 界面输入通路的真机自检：把"面板内 / 面板外 × 穿透开 / 穿透关 × 界面吃不吃"
    /// 这几种组合各合成一次**真实点击**，然后看**到底谁收到了**。
    ///
    /// 四类判定（这就是引擎与界面之间那四条规矩）：
    ///
    ///   · 命中界面矩形、界面消费 → 归界面（画布不落墨，穿透也不交下层）
    ///   · 命中界面矩形、界面没消费 → 画布不落墨；穿透时交下层
    ///   · 没命中界面矩形 → 穿透时交下层，否则照常落墨
    ///   · 悬停同样要转发给界面（按钮高亮靠它），坐标必须是**逻辑屏幕**坐标
    ///
    /// 为什么非要真窗口 + 真点击：这一类 bug 全在"系统命中测试 → WM_NCHITTEST →
    /// WM_POINTER* → 引擎"这条路上，纯函数自检与不接引擎的假面板**都看不见**。
    /// 合成输入走的就是真实的那条路。
    /// </summary>
    private void UiInputTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 界面输入通路自检（合成真实点击，看谁收到）===");

        if (SkipIfNoSyntheticInput("界面输入通路自检")) { _quit = true; return; }

        // 目标窗口：另一个进程里的一块普通窗口，被我们的覆盖层压着。
        string dir = Path.Combine(SelfTestTemp.Root, "inkprobe_uitest");
        Directory.CreateDirectory(dir);
        string log = Path.Combine(dir, $"target-{Environment.ProcessId}.txt");   // 同 --passtest：按进程号分开
        File.WriteAllText(log, "");

        var psi = new ProcessStartInfo(Environment.ProcessPath, $"--clicktarget \"{log}\"")
        {
            UseShellExecute = false,
        };
        var target = Process.Start(psi);
        if (target == null)
        {
            Console.WriteLine("  无法启动点击目标进程");
            _quit = true;
            return;
        }
        SelfTestTracker.Track(target);

        for (int i = 0; i < 120 && !ReadTextShared(log, 200).Contains("ready"); i++)
            Thread.Sleep(50);
        if (!ReadTextShared(log, 200).Contains("ready"))
        {
            Console.WriteLine("  点击目标窗口没有就绪");
            try { target.Kill(); } catch { /* 有意忽略：日志失败不能再抛（ADR-005 D5） */ }
            _quit = true;
            return;
        }

        // 面板盖住目标窗口的中段：这样"面板内"和"面板外"两个落点都在同一个
        // 下层窗口里，唯一的差别就是有没有被界面接住。
        const int twX = 120, twY = 120, twW = 420, twH = 320;
        int cx = twX + twW / 2, cy = twY + twH / 2;
        int panelX = cx - 140, panelW = 280, panelH = 140;

        var probe = new UiProbe
        {
            BoundsPhysical = new RectF
            {
                MinX = panelX, MinY = cy - panelH / 2,
                MaxX = panelX + panelW, MaxY = cy + panelH / 2,
            },
        };
        SetUi(probe);
        Tool = Tool.Pen;
        Doc.Clear();
        Doc.InvalidateAll();
        SettleFrames(200);

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-26} {detail}");
        }

        // 浮层尺寸 token（8.2.0 验收①）——和 `--selftest` 共用同一份判据
        //（计划里点名"补在 --uitest 里"，那边跑到的就是这个）。
        PrintOverlayMetrics();
        CheckFloatOverlayTokens((n, ok, d) => Check(n, ok, d));

        void Click(int x, int y)
        {
            SendMouse(x, y, 0);                            SettleFrames(80);
            SendMouse(x, y, Native.MOUSEEVENTF_LEFTDOWN);  SettleFrames(60);
            SendMouse(x, y, Native.MOUSEEVENTF_LEFTUP);    SettleFrames(320);
        }

        void SetPass(bool on)
        {
            PassMode = PassThroughMode.LayeredTransparent;
            PassThrough = on;
            foreach (var w in _windows) ApplyPassThroughStyle(w);
            SettleFrames(150);
        }

        // 三个落点：都在目标窗口的**客户区**里（窗口有边框和标题栏，
        // 点在标题栏上系统不会发 WM_LBUTTONDOWN，下层就"收不到点击"了），
        // 差别只在面板/界面怎么处理。
        int inX = cx - 80, inY = cy;             // 面板左半：界面会消费
        int holeX = cx + 80, holeY = cy;         // 面板右半：界面返回 false
        int outX = cx, outY = cy + 140;          // 面板下沿之外、客户区内

        // ---- ① 悬停要能到界面 ----
        SetPass(false);
        probe.Move = 0;
        SendMouse(inX, inY, 0);
        SettleFrames(200);
        Check("悬停转发到界面", probe.Move > 0, $"界面收到 {probe.Move} 次移动");

        // ---- ② 悬停坐标必须是"逻辑屏幕"，不能是画布坐标 ----
        // 判法：同一个物理点，相机滚过之后再悬停一次，界面看到的坐标不该变。
        float y0 = probe.LastY;
        ViewOffsetY = -300f;
        SettleFrames(150);
        SendMouse(inX, inY + 6, 0);              // 错开一点，确保真的有 WM_POINTERUPDATE
        SettleFrames(200);
        float y1 = probe.LastY;
        bool coordsUsable = !float.IsNaN(y0) && !float.IsNaN(y1);
        bool drift = coordsUsable && MathF.Abs(y1 - y0) > 4f;
        Check("悬停坐标不受相机影响", coordsUsable && !drift,
              coordsUsable
                  ? $"滚前 y={y0:F0}，滚后 y={y1:F0}（差 {MathF.Abs(y1 - y0):F0} 像素）"
                  : "界面根本没收到悬停，这一项无从判定");
        ViewOffsetY = 0f;
        SettleFrames(150);

        // ---- ③ 不穿透：面板内点击归界面，且不许画出一笔 ----
        int strokes0 = Doc.Strokes.Count;
        int clicks0 = CountClicks(log);
        probe.Down = 0;
        Tool = Tool.Pen;
        Click(inX, inY);
        bool uiGot = probe.Down > 0;
        Check("不穿透·点面板归界面", uiGot, $"界面收到 {probe.Down} 次按下");
        Check("不穿透·点面板不落墨", Doc.Strokes.Count == strokes0,
              $"笔画 {strokes0} → {Doc.Strokes.Count}");
        Check("不穿透·点面板不传下层", CountClicks(log) == clicks0, "下层窗口没收到点击");
        Check("界面的命令真的到了引擎", probe.LastToolFromState == Tool.Eraser,
              $"界面按钮把工具切成了 {probe.LastToolFromState}");

        // ---- ④ 不穿透：界面"看见了但不吃"的那一半也不该落墨 ----
        Tool = Tool.Pen;
        strokes0 = Doc.Strokes.Count;
        Click(holeX, holeY);
        Check("不穿透·面板空洞不落墨", Doc.Strokes.Count == strokes0,
              $"笔画 {strokes0} → {Doc.Strokes.Count}");

        // ---- ⑤ 不穿透：面板外照常画线 ----
        Tool = Tool.Pen;
        strokes0 = Doc.Strokes.Count;
        clicks0 = CountClicks(log);
        Click(outX, outY);
        Check("不穿透·面板外照常落墨", Doc.Strokes.Count > strokes0,
              $"笔画 {strokes0} → {Doc.Strokes.Count}");
        Check("不穿透·面板外不传下层", CountClicks(log) == clicks0, "下层窗口没收到点击");

        // ---- ⑥ 穿透：面板内点击必须由界面收下（这就是这次要修的那条）----
        SetPass(true);

        // 穿透下悬停也要到界面：这是"看 PPT 时随手叫出笔"的同一组合。
        probe.Move = 0;
        SendMouse(inX, inY, 0);
        SettleFrames(220);
        Check("穿透·悬停到界面", probe.Move > 0, $"界面收到 {probe.Move} 次移动");

        clicks0 = CountClicks(log);
        strokes0 = Doc.Strokes.Count;
        probe.Down = 0;
        Tool = Tool.Pen;
        Click(inX, inY);
        Check("穿透·点面板归界面", probe.Down > 0, $"界面收到 {probe.Down} 次按下");
        Check("穿透·面板不许穿到下层", CountClicks(log) == clicks0,
              $"下层窗口收到 {CountClicks(log) - clicks0} 次点击（应为 0）");
        Check("穿透·点面板不落墨", Doc.Strokes.Count == strokes0,
              $"笔画 {strokes0} → {Doc.Strokes.Count}");

        // ---- ⑥.5 重新武装（2026-10-09 收编老红）----
        // ⑥ 那一下点面板会真的走一遍命令：`UiProbe.PointerDown` 左半边 = `SetTool(Eraser)`。
        // 而**换工具会按设计退出穿透**（见 SwitchTool / SetPassThrough）——所以不重装的话，
        // 到 ⑦⑧ 时状态已经是"不穿透 + 橡皮"，⑧ 测的东西名不副实：那一下会用橡皮把 ⑤
        // 画的点擦掉（笔画 1 → 0），下层也当然收不到点击。这条老红从 2026-10-08 起就在
        // （一直红得"有理"——它根本没在测穿透）。⑦⑧ 前把场景重新武装回"穿透 + 笔"。
        SetPass(true);
        Tool = Tool.Pen;

        // ---- ⑦ 穿透：面板是界面的地盘，"看见但不吃"也不许漏给下层 ----
        // （面板要放行某个位置，得它自己别把那一块算进 QueryBounds；
        //   将来若真需要"面板中间挖个洞让点击穿过去"，再加一个逐点命中回调。）
        clicks0 = CountClicks(log);
        strokes0 = Doc.Strokes.Count;
        Click(holeX, holeY);
        Check("穿透·面板空洞不漏给下层", CountClicks(log) == clicks0,
              $"下层窗口收到 {CountClicks(log) - clicks0} 次点击（应为 0）");
        Check("穿透·面板空洞不落墨", Doc.Strokes.Count == strokes0,
              $"笔画 {strokes0} → {Doc.Strokes.Count}");

        // ---- ⑧ 穿透：面板外交下层 ----
        clicks0 = CountClicks(log);
        strokes0 = Doc.Strokes.Count;
        Click(outX, outY);
        Check("穿透·面板外交下层", CountClicks(log) > clicks0,
              $"下层窗口收到 {CountClicks(log) - clicks0} 次点击（应 ≥ 1）");
        Check("穿透·面板外不落墨", Doc.Strokes.Count == strokes0,
              $"笔画 {strokes0} → {Doc.Strokes.Count}");

        // ---- ⑨ 界面驱动的动画必须拿到连续帧，停下之后必须回到零帧 ----
        // 判据用的是引擎自己的 NeedsFrame()：测的和跑的是同一个判据。
        SetPass(false);
        SettleFrames(150);
        probe.AnimateUntilMs = NowMs + 220;

        int framesDuring = 0;
        var swAnim = Stopwatch.StartNew();
        while (swAnim.ElapsedMilliseconds < 240)
        {
            PumpMessages();
            if (NeedsFrame()) { RenderAll(); _dirty = false; framesDuring++; }
            else Thread.Sleep(1);
        }
        Check("界面驱动的动画拿到连续帧", framesDuring >= 5,
              $"220 毫秒里出了 {framesDuring} 帧（60 fps 下约 13 帧）");

        // 先落地一帧把脏区清干净，再看安静期是不是真的 0 帧
        PumpMessages();
        RenderAll();
        _dirty = false;
        int framesQuiet = 0;
        var swQuiet = Stopwatch.StartNew();
        while (swQuiet.ElapsedMilliseconds < 150)
        {
            PumpMessages();
            if (NeedsFrame()) { RenderAll(); _dirty = false; framesQuiet++; }
            else Thread.Sleep(2);
        }
        Check("动画结束后回到零帧", framesQuiet == 0, $"安静 150 毫秒出了 {framesQuiet} 帧");

        // ---- ⑩ 命令通道：新加的三条命令走一遍，状态读得回来 ----
        // 这段走的是**界面能看到的那条路**（IUiHost.Commands → IEngineCommands → 引擎），
        // 不是直接改引擎字段——否则测的就不是"契约通不通"。
        var host = Host;
        host.Commands.SetSelectMode(SelectMode.Lasso);
        Check("命令·切套索", host.State.SelectMode == SelectMode.Lasso,
              $"读回 {host.State.SelectMode}");
        host.Commands.SetSelectMode(SelectMode.Rect);

        var green = InkPalette.BoardPresets[1].Color;
        host.Commands.SetBoardColor(green);
        Check("命令·换板色", host.State.BoardColor.Equals(green), "读回绿板");
        host.Commands.SetBoardColor(InkPalette.BoardPresets[0].Color);

        Doc.Clear();
        Doc.ClearHistory();
        var only = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 6f };
        only.AddPoint(400, 400, 1f, 0);
        only.AddPoint(620, 400, 1f, 1);
        Doc.AddStroke(only);
        Tool = Tool.Pen;
        host.Commands.SelectAll();
        Check("命令·全选", Doc.Selected.Count == 1 && Tool == Tool.Marquee,
              $"选中 {Doc.Selected.Count} 条，工具={Tool}");
        Doc.Clear();
        Doc.ClearHistory();

        // ---- ⑪ 界面看到的"屏幕"必须和 IUiHost.Screen 是同一个 ----
        // 单屏上这两者本来就相等（覆盖窗口 == 虚拟桌面），所以这一条是**回归护栏**：
        // 一旦有人把 Layout 的实参改回"本窗口那一块显示器"，双屏上才会露馅，
        // 而在没有双屏的机器上，护栏能立刻发现它不等了。
        Check("Layout 与 Screen 同一套坐标",
              probe.LastLayoutScreen.Equals(host.Screen),
              $"Layout ({probe.LastLayoutScreen.MinX:F0},{probe.LastLayoutScreen.MinY:F0})-"
              + $"({probe.LastLayoutScreen.MaxX:F0},{probe.LastLayoutScreen.MaxY:F0})  vs  "
              + $"Screen ({host.Screen.MinX:F0},{host.Screen.MinY:F0})-"
              + $"({host.Screen.MaxX:F0},{host.Screen.MaxY:F0})");

        // ---- ⑫ 界面抛异常不许留死局：重建 → 重启 → 兜底，而且板书不许丢 ----
        // 教室大屏/手写板上可能根本没有键盘，界面是唯一的出口：界面没了又关不掉、
        // 重启不了，就是死局（用户 2026-09-16 提的）。
        Recovery.ClearRestartCount();          // 别让上一次自检留下的计数影响这一次
        try { File.Delete(Recovery.SessionPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }

        int uiBuilt = 0;
        var panelRect = probe.BoundsPhysical;
        UiProbe MakeProbe()
        {
            uiBuilt++;
            return new UiProbe { BoundsPhysical = panelRect };
        }
        SetUiFactory(MakeProbe);               // 引擎从此有"再造一个回来"的办法
        SettleFrames(200);

        // ① 第一次崩：3 秒内 3 次 → 重建界面（不是停用）
        var firstUi = (UiProbe)CurrentUi;
        firstUi.ThrowOnDown = true;
        for (int i = 0; i < 3; i++) { probe.Down = 0; Click(inX, inY); }
        bool rebuilt = CurrentUi is UiProbe && !ReferenceEquals(CurrentUi, firstUi);
        Check("界面崩了先重建（不停用）", rebuilt,
              $"重建次数 {uiBuilt - 1}，当前界面 = {CurrentUi.Name}");

        // ② 重建之后继续崩（重建额度用完）→ 重启软件，且重启前把板书存下来
        // 会话暂存只写**白板槽**（2026-10-16 用户定：桌面批注不落盘），
        // 这条用例必须把要留住的板书放在白板页，否则测的是相反的口径。
        Doc.SwitchPage(InkDocument.BoardPageKey);
        Doc.Clear();
        Doc.ClearHistory();
        var keep = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 6f };
        keep.AddPoint(400, 400, 1f, 0);
        keep.AddPoint(700, 400, 1f, 1);
        Doc.AddStroke(keep);
        int strokesBeforeRestart = Doc.Strokes.Count;

        for (int round = 0; round < 2; round++)
        {
            var ui = CurrentUi as UiProbe;
            if (ui == null) break;
            ui.ThrowOnDown = true;
            for (int i = 0; i < 3; i++) { probe.Down = 0; Click(inX, inY); }
            SettleFrames(120);
        }
        Check("重建救不回来就重启软件", RestartRequested, $"当前界面 = {CurrentUi.Name}");

        // 板书必须读得回来——"重启"的前提是不丢东西
        var blob = Recovery.TakeSession();
        bool restorable = false;
        string detail = "没有暂存文件";
        if (blob != null)
        {
            var fresh = new InkDocument();
            InkSerializer.LoadInto(fresh, blob);
            restorable = fresh.Strokes.Count == strokesBeforeRestart && strokesBeforeRestart > 0;
            detail = $"暂存 {blob.Length} 字节 → 读回 {fresh.Strokes.Count} 笔（重启前 {strokesBeforeRestart} 笔）";
        }
        Check("重启后板书读得回来", restorable, detail);
        try { File.Delete(Recovery.SessionPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        Recovery.ClearRestartCount();

        Console.WriteLine($"  结果: {pass} 项通过, {fail} 项失败");
        ExitCode = fail == 0 ? 0 : 1;

        // ---- 诊断（不计红绿）：穿透的两种实现方式各自牺牲了什么 ----
        // "面板可点"和"点击透给下层"在现在的实现里是互斥的：
        //   · 只改 WM_NCHITTEST（HitTest 档）：面板能收到，但下层收不到
        //     —— HTTRANSPARENT 只在**同一个线程内**继续往下找窗口；
        //   · LAYERED+TRANSPARENT 档：下层收得到，但这个窗口在系统那一层
        //     就被排除在输入之外了，NCHITTEST 根本轮不到我们，面板点不动。
        // 这段打印就是为了把这条取舍钉成数字，选架构时不用再猜。
        // 上面的熔断自检留着"故意抛异常"的界面，诊断这几下点击会继续触发重建/重启
        // （还会往临时目录写会话文件）。先把开关关掉，让这段只回答它要回答的问题。
        var diagUi = CurrentUi as UiProbe;
        if (diagUi != null) diagUi.ThrowOnDown = false;

        foreach (var (modeName, mode) in new[]
                 {
                     ("只按点回答命中测试", PassThroughMode.HitTest),
                     ("LAYERED+TRANSPARENT", PassThroughMode.LayeredTransparent),
                 })
        {
            PassMode = mode;
            PassThrough = true;
            foreach (var w in _windows) ApplyPassThroughStyle(w);
            SettleFrames(150);

            if (diagUi != null) diagUi.Down = 0;
            int c0 = CountClicks(log);
            int nc0 = _cntNcHitTest, ncc0 = _cntNcHitClient;
            int dn0 = _cntDown;
            Click(inX, inY);
            Console.WriteLine($"  [诊断] {modeName,-24} 面板收到按下 {(diagUi != null && diagUi.Down > 0 ? "是" : "否")}"
                              + $"   下层窗口收到 {(CountClicks(log) > c0 ? "是" : "否")}"
                              + $"   系统问了命中测试 {_cntNcHitTest - nc0} 次"
                              + $"（其中答「这块是我的」{_cntNcHitClient - ncc0} 次）"
                              + $"   引擎收到指针按下 {_cntDown - dn0} 次");
            PassThrough = false;
            foreach (var w in _windows) ApplyPassThroughStyle(w);
            SettleFrames(120);
        }
        try { File.Delete(Recovery.SessionPath); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        Recovery.ClearRestartCount();

        SetPass(false);
        try { target.Kill(); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        _quit = true;
    }

    /// <summary>
    /// 产品界面（`src/InkUi` 的 `FullUi`）自检：球 ↔ 按钮带这条最小闭环。
    ///
    /// 这一步故意只验四件事——**坐标 / DPI / 脏区 / 输入拦截**：
    /// 它们在假面板里验证不到（假面板自成一个窗口、自带坐标系），而恰恰是接引擎
    /// 最容易错的地方。这四件对了，后面搬色带、滑块、抽屉都只是堆代码。
    ///
    /// 挂法用的是 `SetUiFactory`——产品的挂法。界面崩了引擎要能自己再造一个，
    /// 没工厂就只能一路走到重启（见 计划-底层对接界面.md 4.5）。
    /// </summary>
    /// <summary>
    /// 把界面挂上、展开、出图（给人看的，不判红绿）。
    /// 出图这条链子是这个仓库一贯的验收方式：观感的事眼睛说了算，数字只负责证明没坏。
    /// </summary>
    /// <summary>出图：**截屏图标候选**（用户 2026-09-17："截图图标和选中图标一样的，是不是不大好？"）。</summary>


    /// <summary>
    /// 键位自检：默认表、解析、冲突检测、落盘读回、真机注册、批注内真按一次键。
    ///
    /// 为什么值得单独写一条：键位是"用户的设置"，出错的方式特别隐蔽——
    /// 键被别的程序占了（按下去没反应）、改键撞了车（按下去触发另一件事）、
    /// 配置文件写坏了（下次启动直接崩）。这三类都在这里验。
    /// </summary>
    private void KeyTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 键位自检（表 / 冲突 / 落盘 / 真机注册）===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-30}{(ok ? "PASS" : "FAIL")}  {detail}");
        }

        // ---- 1. 默认表 ----
        var map = KeyMap.Default();
        var problems = map.Validate();
        Check("默认表内部没有矛盾", problems.Count == 0,
              problems.Count == 0 ? "无" : string.Join("；", problems));

        int nGlobal = map.For(KeyScope.Global).Count();
        int nAnno = map.For(KeyScope.Annotation).Count();
        // 条数**不再写死**：加一个工具就会多一条，写死只会让这条自检天天报假警
        // （"22 项通过、1 项不对"里那一项就是它）。真正的不变量是下面两条：
        // 全局一律带修饰键、编辑类动作不在全局。这里只保证两档都非空、
        // 且每一条都真的绑上了键。
        Check("作用域划分：两档都非空且每条都有键或显式未绑定",
              nGlobal > 0 && nAnno > 0 && map.Bindings.All(b => b.Chord.IsValid || b.IsDefault),
              $"全局 {nGlobal} 条，批注内 {nAnno} 条");
        Check("全局键一律带修饰键（不会抢走正常打字）",
              map.For(KeyScope.Global).All(b => !b.Chord.IsValid || b.Chord.HasModifier), "");
        Check("编辑类动作只在批注内（没有全局 Ctrl+Z 这种）",
              !map.For(KeyScope.Global).Any(b => b.Action == KeyAction.Redo
                    || b.Action == KeyAction.SelectAll || b.Action == KeyAction.DeleteSelected
                    || b.Action == KeyAction.NudgeLeft), "");
        string delText = map.KeyText(KeyAction.DeleteSelected) ?? "";
        Check("删除选中同时绑定 Delete 和 Backspace",
              delText.Contains("Delete") && delText.Contains("Backspace"), delText);

        // ---- 1.5 2026-10-05 新增键位：白板开关 / 选中缩放 / 重做别名 ----
        bool eqOk = KeyChord.TryParse("Ctrl+=", out var eqKey, out _);
        bool mnOk = KeyChord.TryParse("Ctrl+-", out var mnKey, out _);
        Check("解析 `Ctrl+=` / `Ctrl+-` 并原样打印",
              eqOk && eqKey.ToString() == "Ctrl+=" && mnOk && mnKey.ToString() == "Ctrl+-",
              $"Ctrl+= → {eqKey}，Ctrl+- → {mnKey}");
        {
            var anno = KeyScope.Annotation;
            string ChordOf(KeyAction a) => map.Find(anno, a)?.Chord.ToString() ?? "×";
            bool newKeys = ChordOf(KeyAction.ToggleBoard) == "Ctrl+B"
                        && ChordOf(KeyAction.ScaleUp) == "Ctrl+="
                        && ChordOf(KeyAction.ScaleDown) == "Ctrl+-"
                        && (map.KeyText(KeyAction.Redo) ?? "").Contains("Ctrl+Shift+Z");
            Check("新键位：Ctrl+B 白板 / Ctrl+= 放大 / Ctrl+- 缩小 / Ctrl+Shift+Z 重做别名",
                  newKeys,
                  $"白板 {ChordOf(KeyAction.ToggleBoard)}，缩放 {ChordOf(KeyAction.ScaleUp)} / {ChordOf(KeyAction.ScaleDown)}，"
                  + $"重做 {map.KeyText(KeyAction.Redo)}");
        }

        // ---- 截图键 2026-10-16 用户定：`Ctrl+S`（全世界的"保存"）→ `Ctrl+Shift+A` ----
        // 钉两条：新的在（钉钉 / 飞书同款的截图键），旧的（`Ctrl+S`）**整表没人占**
        // ——"想按保存却进了截图"从键位表层面就不可能了。
        {
            var anno = KeyScope.Annotation;
            string ChordOf(KeyAction a) => map.Find(anno, a)?.Chord.ToString() ?? "×";
            string ctrlSOwner = map.For(anno).FirstOrDefault(b => b.Chord.ToString() == "Ctrl+S")?.Action.ToString();
            Check("截图键改 Ctrl+Shift+A（Ctrl+S 腾给'保存'习惯）",
                  ChordOf(KeyAction.ToolCapture) == "Ctrl+Shift+A" && ctrlSOwner == null,
                  $"截图 {ChordOf(KeyAction.ToolCapture)}；Ctrl+S 占用者 = {ctrlSOwner ?? "无"}");
        }

        // **全局只留最最常用的那几个**（用户 2026-09-19："除了最最最常用的功能需要全局热键以外，
        // 其他的通通换成应用内快捷键就行了"）。判据取自 `KeyBindings.GlobalAllowed`
        // ——那份名单是**产品的规则**，不是自检自己写的一份：两边各写一份早晚会分叉
        // （这条仓库里踩过三次）。这里只负责"表里不许出现名单之外的动作"。
        var allowedGlobal = new HashSet<KeyAction>(KeyMap.GlobalAllowedActions);
        var stray = map.For(KeyScope.Global).Select(b => b.Action).Where(a => !allowedGlobal.Contains(a)).ToList();
        Check($"全局里没有名单（{allowedGlobal.Count} 个）之外的动作",
              stray.Count == 0,
              stray.Count == 0
                  ? $"全局 {nGlobal} 条，全是：{string.Join(" / ", allowedGlobal.Select(KeyMap.Describe))}"
                  : "多出来：" + string.Join("、", stray.Select(KeyMap.Describe)));

        // 图形**一个键都没有**（用户 2026-09-19："图形不需要加快捷键，通通取消掉"）。
        // 查法是对着"退役的那五个组合"查，不是查动作名——动作枚举里已经没有图形那几个了，
        // 查名字等于什么都没查。
        //
        // ⚠ `Ctrl+Alt+T` 2026-09-30～10-04 曾借给穿透；2026-10-04 穿透整体抬到
        // `Ctrl+Alt+Shift+T` 之后它重新空出来，所以这次把五个组合一起放回来查。
        foreach (var (name, vk) in new[] { ("O", 'O'), ("T", 'T'), ("G", 'G'), ("F", 'F'), ("N", 'N') })
        {
            var c = new KeyChord(KeyChord.ModCtrl | KeyChord.ModAlt, vk);
            Check($"退役的图形键 Ctrl+Alt+{name} 不在任何作用域里",
                  map.Bindings.All(b => !b.Chord.Equals(c)), "");
        }
        // 顺手钉住 2026-10-04 用户定的新形状（哪天有人换回去，这里会给出说得清的红）：
        // ① 两个老全局键都加上了 Shift；② 呼出盘升到全局、批注内不再留 Ctrl+Q 副本。
        Check("穿透默认键 = Ctrl+Alt+Shift+T（2026-10-04 起统一加 Shift）",
              map.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString() == "Ctrl+Alt+Shift+T",
              map.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString());
        // 2026-12-28：全局新增呼出画笔/橡皮 + 可选的全局白板/截图；批注内默认键位保持不变。
        {
            string gPen = map.Find(KeyScope.Global, KeyAction.ToolPen)?.Chord.ToString() ?? "×";
            string gEraser = map.Find(KeyScope.Global, KeyAction.ToolEraser)?.Chord.ToString() ?? "×";
            bool gBoardUnbound = !map.Find(KeyScope.Global, KeyAction.ToggleBoard).Chord.IsValid;
            bool gCapUnbound = !map.Find(KeyScope.Global, KeyAction.ToolCapture).Chord.IsValid;
            string aPen = map.Find(KeyScope.Annotation, KeyAction.ToolPen)?.Chord.ToString() ?? "×";
            string aEraser = map.Find(KeyScope.Annotation, KeyAction.ToolEraser)?.Chord.ToString() ?? "×";
            Check("全局热键新增：画笔 Ctrl+Alt+Shift+P / 橡皮 Ctrl+Alt+Shift+E；白板/截图默认未绑定",
                  gPen == "Ctrl+Alt+Shift+P" && gEraser == "Ctrl+Alt+Shift+E"
                  && gBoardUnbound && gCapUnbound,
                  $"全局画笔={gPen}，全局橡皮={gEraser}，全局白板={gBoardUnbound}，全局截图={gCapUnbound}");
            Check("批注内默认键位保持不变（画笔 Ctrl+P / 橡皮 Ctrl+E）",
                  aPen == "Ctrl+P" && aEraser == "Ctrl+E", $"批注画笔={aPen}，批注橡皮={aEraser}");
        }
        Check("呼出盘已升为全局键 Ctrl+Alt+Shift+Q，批注内不再留副本",
              map.Find(KeyScope.Global, KeyAction.RadialPalette)?.Chord.ToString() == "Ctrl+Alt+Shift+Q"
              && map.Find(KeyScope.Annotation, KeyAction.RadialPalette) == null,
              map.Find(KeyScope.Global, KeyAction.RadialPalette)?.Chord.ToString() ?? "全局里没有");

        // ---- 2. 按键解析 ----
        bool ok1 = KeyChord.TryParse("ctrl+alt+p", out var c1, out _);
        Check("解析 Ctrl+Alt+P（大小写不敏感）", ok1 && c1.ToString() == "Ctrl+Alt+P", c1.ToString());
        bool ok2 = KeyChord.TryParse("Delete", out var c2, out _);
        Check("解析 Delete", ok2 && c2.Vk == 0x2E, $"VK={c2.Vk:X2}");
        bool ok3 = KeyChord.TryParse("Shift+Left", out var c3, out _);
        Check("解析 Shift+Left", ok3 && c3.Vk == 0x25 && (c3.Modifiers & KeyChord.ModShift) != 0,
              c3.ToString());
        bool ok4 = KeyChord.TryParse("Ctrl+月亮", out _, out string err4);
        Check("认不出的键名要报错（不是静默忽略）", !ok4 && err4 != null, err4);
        bool ok5 = KeyChord.TryParse("Ctrl+", out _, out string err5);
        Check("只有修饰键要报错", !ok5 && err5 != null, err5);

        // ---- 3. 冲突检测 ----
        // 样本用**穿透模式开关**：它是全局里必留的那几条之一（现在全局只有
        // 穿透/呼出盘/退出，笔和橡皮都降到批注内了——拿 ToolPen 当样本会以
        // "这个作用域里没有这个动作"直接失败，冲突检测那一条就成了假通过）。
        KeyChord.TryParse("Ctrl+Alt+Shift+X", out var takenChord, out _);     // 被"退出"占着
        bool taken = map.TrySet(KeyScope.Global, KeyAction.TogglePassThrough, takenChord, out string errTaken);
        Check("撞了别人的键要拒绝并说清是谁", !taken && errTaken != null
              && errTaken.Contains("退出"), errTaken);

        KeyChord.TryParse("F5", out var noMod, out _);
        bool bare = map.TrySet(KeyScope.Global, KeyAction.TogglePassThrough, noMod, out string errBare);
        Check("全局热键没有修饰键要拒绝", !bare && errBare != null, errBare);

        KeyChord.TryParse("Ctrl+Alt+F5", out var free, out _);
        bool moved = map.TrySet(KeyScope.Global, KeyAction.TogglePassThrough, free, out string errMove);
        Check("没冲突就能改，并标记成脏",
              moved && map.Dirty && map.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.Equals(free),
              $"穿透 → {map.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord}");

        map.ResetToDefault(KeyScope.Global, KeyAction.TogglePassThrough);
        Check("能恢复默认键",
              map.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString() == "Ctrl+Alt+Shift+T",
              map.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString());

        // ---- 4. 落盘 / 读回 / 坏文件 ----
        string cfg = Path.Combine(SelfTestTemp.Root, "inkteach-keytest.json");
        InkSettings.PathOverride = cfg;
        try
        {
            KeyChord.TryParse("Ctrl+Alt+F12", out var f12, out _);
            map.TrySet(KeyScope.Global, KeyAction.Quit, f12, out _);
            InkSettings.Save(map);
            Check("写盘后文件真的存在", File.Exists(cfg), cfg);

            var reloaded = KeyMap.Default();
            var warns = InkSettings.Load(reloaded);
            Check("读回无警告，且改动生效",
                  warns.Count == 0 && reloaded.Find(KeyScope.Global, KeyAction.Quit).Chord.Equals(f12),
                  warns.Count == 0 ? $"退出键 → {reloaded.Find(KeyScope.Global, KeyAction.Quit).Chord}"
                                   : string.Join("；", warns));
            Check("没改过的项仍是默认值（只写差异）",
                  reloaded.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString() == "Ctrl+Alt+Shift+T", "");
            Check("只写差异：文件里应当只有 1 条", File.ReadAllText(cfg).Split('\n')
                  .Count(l => l.Contains("\"Global.")) == 1, "");

            File.WriteAllText(cfg, "{ \"keys\": { \"Global.Quit\": \"Ctrl+Alt+\" } }");
            var broken = KeyMap.Default();
            var warns2 = InkSettings.Load(broken);
            Check("键名写坏了：报警告 + 用默认值 + 不抛异常",
                  warns2.Count > 0 && broken.Find(KeyScope.Global, KeyAction.Quit).Chord.ToString() == "Ctrl+Alt+Shift+X",
                  warns2.Count > 0 ? warns2[0] : "没有警告（不该）");

            File.WriteAllText(cfg, "这不是 JSON，只是一段乱码");
            var garbage = KeyMap.Default();
            var warns3 = InkSettings.Load(garbage);
            Check("整个文件是垃圾：报警告 + 仍能启动",
                  warns3.Count > 0 && garbage.Validate().Count == 0,
                  warns3.Count > 0 ? warns3[0] : "没有警告（不该）");
        }
        finally
        {
            try { File.Delete(cfg); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
            InkSettings.PathOverride = null;
        }

        // ---- 5. 真机注册结果 ----
        int nGlobalBound = map.For(KeyScope.Global).Count(b => b.Chord.IsValid);
        Check("全局热键注册数量与已绑定条数一致", HotkeysRegistered == nGlobalBound,
              $"{HotkeysRegistered}/{nGlobalBound} 注册成功（默认未绑定 {nGlobal - nGlobalBound} 条）"
              + (Keys.GlobalFailures.Count > 0 ? "；失败：" + string.Join("；", Keys.GlobalFailures) : ""));

        // ---- 6. 快捷键总表：文档不许落后于代码 ----
        //
        // 用户的要求是"同一个功能的不同快捷键都要记录全，以后每次修改都记录"。
        // 光靠自觉迟早会漏，所以这里把**代码里的每一条绑定**拿去文档里查：
        // 要求**键和动作名出现在同一行**——只要求"这两个字符串各自出现过"太弱了
        // （把键换了但忘了改文档，照样能通过）。
        // 拿**默认表**去核对，不是拿这一轮被测试改过的 map：文档记的是程序**出厂默认键**，
        // 用户自己改的键活在 settings.json 里（上面刚验过落盘读回）。用 map 去比，
        // 会把"测试里临时改成 Ctrl+Alt+F12"当成文档缺一条——这条假失败刚踩到。
        var docCheck = CheckHotkeyDoc(KeyMap.Default());
        Check("快捷键总表.md 覆盖了每一条绑定（键 + 动作名同一行）", docCheck.ok, docCheck.detail);

        // ---- 6. 动作路由：id ↔ 动作 ↔ 键 一一对应 ----
        bool routingOk = true;
        string routingDetail = "";
        int i2 = 0;
        foreach (var b in Keys.For(KeyScope.Global))
        {
            i2++;
            if (ActionForHotkeyId(i2) != b.Action)
            {
                routingOk = false;
                routingDetail = $"第 {i2} 个：期望 {b.Action}，实际 {ActionForHotkeyId(i2)}";
                break;
            }
        }
        Check("WM_HOTKEY 的 id 能正确反查到动作", routingOk,
              routingOk ? $"{i2} 条全部对上" : routingDetail);

        // ---- 7. 批注内真按一次键（走窗口消息 → 键盘模式 → 动作）----
        Doc.Clear();
        Doc.ClearHistory();
        for (int i = 0; i < 3; i++)
        {
            var s = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 6f * DpiScale };
            for (int k = 0; k <= 20; k++) s.AddPoint(600 + k * 20, 400 + i * 120, 1f, NowMs);
            Doc.AddStroke(s);
        }
        bool wasKeyboardMode = KeyboardMode;
        if (!wasKeyboardMode) SetKeyboardMode(true);
        SelectAll();
        int before = Doc.Strokes.Count;

        // Delete 在默认表里是"删除选中"（批注内、无修饰键，所以能直接合成）
        Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(0x2E), IntPtr.Zero);
        SettleFrames(200);
        int afterDelete = Doc.Strokes.Count;
        Check("批注内按 Delete 真的删掉了选中",
              before == 3 && afterDelete == 0, $"{before} 笔 → {afterDelete} 笔");

        Doc.Undo();
        SettleFrames(150);
        Check("这一步能撤销回来", Doc.Strokes.Count == 3, $"撤销后 {Doc.Strokes.Count} 笔");

        // Backspace 是同一动作的别名：默认表里必须也有它。
        SelectAll();
        Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(0x08), IntPtr.Zero);
        SettleFrames(200);
        Check("批注内按 Backspace 同样删除选中",
              Doc.Strokes.Count == 0, $"{Doc.Strokes.Count} 笔（应 0）");
        Doc.Undo();
        SettleFrames(150);
        Check("Backspace 删除也能撤销", Doc.Strokes.Count == 3, $"撤销后 {Doc.Strokes.Count} 笔");
        if (!wasKeyboardMode) SetKeyboardMode(false);

        // ---- 8. 白板开关 Ctrl+B：和点白板格同一条命令（含"开板顺手退穿透"）----
        {
            bool passWas = PassThrough;
            if (passWas) SetPassThroughFromUi(false);
            if (BoardOn) Host.Commands.SetBoard(false);
            SettleFrames(100);
            RunActionForTest(KeyAction.ToggleBoard);
            SettleFrames(100);
            bool opened = BoardOn;
            RunActionForTest(KeyAction.ToggleBoard);
            SettleFrames(100);
            Check("Ctrl+B：按一下开板、再按关板", opened && !BoardOn,
                  $"开 = {opened}，再按后 = {BoardOn}");

            if (BoardOn) Host.Commands.SetBoard(false);
            SetPassThroughFromUi(true);
            SettleFrames(100);
            RunActionForTest(KeyAction.ToggleBoard);
            SettleFrames(100);
            Check("Ctrl+B：穿透里按 = 开板 + 顺手退穿透", BoardOn && !PassThrough,
                  $"板 = {BoardOn}，穿透 = {PassThrough}");
            if (BoardOn) Host.Commands.SetBoard(false);
            if (passWas) SetPassThroughFromUi(true);
            SettleFrames(100);
        }

        // ---- 8.5 白板滚轮三态：平滑滚动 / 整页翻页 / 关闭 ----
        {
            void WheelPrefs(string key, string val)
            {
                var d = new Dictionary<string, string>(StringComparer.Ordinal);
                if (key != null) d[key] = val;
                ApplyTouchGesturePrefs(d);
            }
            bool savedBoard = BoardOn;
            float savedViewY = ViewOffsetY;
            Doc.Clear();
            Doc.ClearHistory();
            if (BoardOn) Host.Commands.SetBoard(false);
            Host.Commands.SetBoard(true);
            SettleFrames(150);
            ViewOffsetY = 0f;
            ClampViewOffset();
            Doc.InvalidateAll();
            SettleFrames(80);
            IntPtr W(int delta) => new((long)(ushort)(short)delta << 16);

            ApplyTouchGesturePrefs(new Dictionary<string, string>());
            float cam0 = ViewOffsetY;
            HandleWheel(W(-120));
            SettleFrames(100);
            bool scrollOk = ViewOffsetY < cam0 - 1f;

            WheelPrefs(TouchGesturePrefs.WheelBoardKey, "page");
            SettleFrames(240);
            int screen0 = ScreenIndex;
            HandleWheel(W(-120));
            SettleFrames(420);
            bool pageOk = ScreenIndex == screen0 + 1;

            WheelPrefs(TouchGesturePrefs.WheelBoardKey, "off");
            int screenOff0 = ScreenIndex;
            float camOff0 = ViewOffsetY;
            HandleWheel(W(-120));
            SettleFrames(420);
            bool offOk = ScreenIndex == screenOff0 && MathF.Abs(ViewOffsetY - camOff0) < 0.1f;
            Check("白板滚轮三态：平滑滚动 / 整页翻页 / 关闭",
                  scrollOk && pageOk && offOk,
                  $"camΔ={cam0 - ViewOffsetY:F1} 屏 {screen0}→{ScreenIndex} off屏={screenOff0}");

            ApplyTouchGesturePrefs(new Dictionary<string, string>());
            Host.Commands.SetBoard(savedBoard);
            ViewOffsetY = savedViewY;
            ClampViewOffset();
            Doc.InvalidateAll();
            SettleFrames(120);
        }

        // ---- 9. 设置→快捷键：可视化改键 / 两层冲突检测 / 清空落盘 / 穿透态全局唤醒 ----
        int uiHotkeyFail = KeyTestUiHotkeys();
        Check("设置→快捷键：改键/冲突/清空/穿透唤醒", uiHotkeyFail == 0, $"{uiHotkeyFail} 项失败");

        Console.WriteLine();
        Console.WriteLine("  当前键位表：");
        Console.Write(Keys.ToText());
        if (Keys.GlobalFailures.Count > 0)
            foreach (var f in Keys.GlobalFailures) Console.WriteLine("    ！" + f);

        Console.WriteLine();
        Console.WriteLine(fail == 0
            ? "  PASS: 键位表、冲突检测、落盘读回、真机注册与批注内按键都正确"
            : $"  FAIL: {fail} 项不对（{pass} 项通过）");

        Doc.Clear();
        Doc.ClearHistory();
        _quit = true;
    }

    /// <summary>
    /// 设置→快捷键：内部冲突 / 系统外部占用实时探测（失败恢复原键）/ 清空写 "None" 往返 /
    /// 穿透态下全局热键唤醒画笔、橡皮、白板、截图。
    /// </summary>
    private int KeyTestUiHotkeys()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-34}{(ok ? "PASS" : "FAIL")}  {detail}");
        }
        string oldPath = InkSettings.PathOverride;
        string cfg = Path.Combine(SelfTestTemp.Root, "inkteach-ui-hotkeys.json");
        InkSettings.PathOverride = cfg;
        bool oldAllow = SettingsGate.AllowInSelfCheckForTest;
        SettingsGate.AllowInSelfCheckForTest = true;
        IntPtr h = _windows.Count > 0 ? _windows[0].Hwnd : IntPtr.Zero;
        const int occupyId = 987;
        const uint mods3 = KeyChord.ModCtrl | KeyChord.ModAlt | KeyChord.ModShift;
        try
        {
            // ① 默认视图 + 内部冲突拒绝（提示占用者）
            bool conflictOk = TrySetHotkeyFromUi(true, KeyAction.TogglePassThrough,
                KeyChord.ModCtrl | KeyChord.ModAlt | KeyChord.ModShift, 'X', out string errConflict);
            Check("改键：内部冲突拒绝并说清占用者",
                  !conflictOk && (errConflict ?? "").Contains("退出")
                  && Keys.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString() == "Ctrl+Alt+Shift+T",
                  errConflict ?? "null");
            bool noMod = TrySetHotkeyFromUi(true, KeyAction.TogglePassThrough,
                KeyChord.ModShift, 'Y', out string errNoMod);
            Check("改键：全局热键缺 Ctrl/Alt 拒绝",
                  !noMod && (errNoMod ?? "").Contains("没有修饰键") && Keys.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString() == "Ctrl+Alt+Shift+T",
                  errNoMod ?? "null");

            // ② 合法改键 → 立刻生效、真实注册、写盘
            bool setOk = TrySetHotkeyFromUi(true, KeyAction.TogglePassThrough, mods3, '9', out string errSet);
            bool saved = File.Exists(cfg) && File.ReadAllText(cfg).Contains("Global.TogglePassThrough");
            Check("改键：无冲突全局键立即生效并落盘",
                  setOk && Keys.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString() == "Ctrl+Alt+Shift+9"
                  && GlobalHotkeyRegisteredForTest(KeyAction.TogglePassThrough) && saved,
                  setOk ? $"新键={Keys.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord} 已保存={saved}" : errSet);

            // ③ 系统级外部占用实时探测：另一句柄先占用 Ctrl+Alt+Shift+0 → 必须拒绝并恢复原键注册
            bool occupied = h != IntPtr.Zero &&
                            Native.RegisterHotKey(h, occupyId, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_SHIFT | Native.MOD_NOREPEAT, '0');
            if (occupied)
            {
                bool extOk = TrySetHotkeyFromUi(true, KeyAction.TogglePassThrough, mods3, '0', out string errExt);
                Check("改键：系统外部占用实时探测拒绝",
                      !extOk && (errExt ?? "").Contains("已被其他程序占用，请换组合键")
                      && Keys.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString() == "Ctrl+Alt+Shift+9",
                      errExt ?? "null");
                Check("改键：外部占用失败后恢复原热键注册",
                      GlobalHotkeyRegisteredForTest(KeyAction.TogglePassThrough), "");
                Native.UnregisterHotKey(h, occupyId);
            }
            else Check("改键：外部占用探测准备（临时注册 Ctrl+Alt+Shift+0）", false, "RegisterHotKey 失败");

            // ④ 清空显式落盘 "None" → 重启读回仍保持清空、批注内同名动作不受影响
            bool cleared = ClearHotkeyFromUi(true, KeyAction.ToolPen, out string errClear);
            string rawClear = File.Exists(cfg) ? File.ReadAllText(cfg) : "";
            var reloaded = KeyMap.Default();
            var warns = InkSettings.Load(reloaded);
            bool clearedPersist = cleared && rawClear.Contains("\"Global.ToolPen\": \"None\"")
                                  && reloaded.Find(KeyScope.Global, KeyAction.ToolPen) is { Chord.IsValid: false }
                                  && reloaded.Find(KeyScope.Annotation, KeyAction.ToolPen).Chord.ToString() == "Ctrl+P"
                                  && warns.Count == 0;
            Check("清空：写盘 None、读回保持未绑定、批注内键不变",
                  clearedPersist, cleared ? $"读回警告={warns.Count}" : errClear);

            // ⑤ 恢复默认（单项 + 全部）
            bool resetOne = ResetHotkeyFromUi(true, KeyAction.ToolPen, out string errReset);
            ResetAllHotkeysFromUi();
            bool allDefault = Keys.Bindings.All(b => b.IsDefault);
            Check("恢复默认：单项恢复 Ctrl+Alt+Shift+P、全部恢复整表默认",
                  resetOne && allDefault && GlobalHotkeyRegisteredForTest(KeyAction.ToolPen)
                  && Keys.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString() == "Ctrl+Alt+Shift+T",
                  resetOne ? $"整表默认={allDefault}" : errReset);

            // ⑥ 穿透态：全局呼出画笔/橡皮/白板/截图都能立刻退出穿透并执行
            var (pass2, fail2) = KeyTestHotkeyPassThrough();
            pass += pass2; fail += fail2;

            KeyTestPromotedScope(Check, mods3);

            // ⑦ 快捷键录入：临时 WH_KEYBOARD_LL 钩子生命周期（穿透态也能收键，退出必卸钩）
            var (passHook, failHook) = KeyTestHotkeyCaptureHook();
            pass += passHook; fail += failHook;
        }
        finally
        {
            if (h != IntPtr.Zero) Native.UnregisterHotKey(h, occupyId);
            ResetAllHotkeysFromUi();
            if (BoardOn) SetBoardFromUi(false);
            if (PassThrough) SetPassThroughFromUi(false);
            SettingsGate.AllowInSelfCheckForTest = oldAllow;
            InkSettings.PathOverride = oldPath;
            try { if (File.Exists(cfg)) File.Delete(cfg); }
            catch { /* 清理测试配置失败不影响断言结果 */ }
        }
        Console.WriteLine($"    快捷键设置子项：{(fail == 0 ? "PASS" : "FAIL")}（{pass} 通过 / {fail} 失败）");
        return fail;
    }

    private void KeyTestPromotedScope(Action<string, bool, string> check, uint mods3)
    {
        // 批注作用域可选常驻：默认清屏仍让路，选择全局后穿透中实际接 WM_HOTKEY。
        bool bound = TrySetHotkeyFromUi(false, KeyAction.Clear, mods3, '7', out string scopeErr);
        bool enabled = bound && SetAnnotationGlobalFromUi(KeyAction.Clear, true, out scopeErr);
        var scopePrefs = new Dictionary<string, string>();
        InkSettings.LoadUiPrefs(scopePrefs);
        check("清屏作用域：全局注册并持久化", enabled && PromotedForTest.IsLive(KeyAction.Clear)
            && scopePrefs.TryGetValue("hotkey.global.Clear", out var pref) && pref == "1", scopeErr);
        SetPassThroughFromUi(true);
        var scopeStroke = new Stroke { Tool = Tool.Pen, Color = InkPalette.PenBand[1].Color, Width = 6f };
        scopeStroke.AddPoint(300, 300, 0.5f, 0);
        scopeStroke.AddPoint(360, 330, 0.5f, 1);
        Doc.AddStroke(scopeStroke);
        var scopeKeys = new[] { KeyInput(0x11, false), KeyInput(0x12, false), KeyInput(0x10, false),
                                KeyInput('7', false), KeyInput('7', true), KeyInput(0x10, true),
                                KeyInput(0x12, true), KeyInput(0x11, true) };
        Native.SendInput((uint)scopeKeys.Length, scopeKeys, Marshal.SizeOf<Native.INPUT_KBD>());
        SettleFrames(200);
        check("清屏作用域：穿透真键盘清空且保持穿透", enabled && PassThrough && Doc.Strokes.Count == 0,
            $"pass={PassThrough} count={Doc.Strokes.Count}");
        bool disabled = SetAnnotationGlobalFromUi(KeyAction.Clear, false, out scopeErr);
        check("清屏作用域：关闭后注销常驻键", disabled && !PromotedForTest.IsLive(KeyAction.Clear), scopeErr);
        SetPassThroughFromUi(false);
        ResetHotkeyFromUi(false, KeyAction.Clear, out _);

    }

    /// <summary>自检子段：穿透态下收到全局热键 ToolPen/ToolEraser/ToggleBoard/ToolCapture 的唤醒行为。</summary>
    private (int Pass, int Fail) KeyTestHotkeyPassThrough()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-34}{(ok ? "PASS" : "FAIL")}  {detail}");
        }
        bool passWas = PassThrough;
        try
        {
            SetPassThroughFromUi(false); SetBoardFromUi(false); Host.Commands.SetTool(Tool.Highlighter);
            SettleFrames(100);
            SetPassThroughFromUi(true); SettleFrames(100);
            RunGlobalHotkeyActionForTest(KeyAction.ToolPen);
            SettleFrames(100);
            Check("穿透态：全局呼出画笔 → 退穿透并切回笔",
                  !PassThrough && Tool == Tool.Pen, $"穿透={PassThrough} 工具={Tool}");

            Host.Commands.SetTool(Tool.Highlighter);
            SetPassThroughFromUi(true); SettleFrames(100);
            RunGlobalHotkeyActionForTest(KeyAction.ToolEraser);
            SettleFrames(100);
            Check("穿透态：全局呼出橡皮 → 退穿透并切到橡皮",
                  !PassThrough && Tool is Tool.Eraser or Tool.PixelEraser, $"穿透={PassThrough} 工具={Tool}");

            Host.Commands.SetTool(Tool.Pen);
            SetPassThroughFromUi(true); SettleFrames(100);
            RunGlobalHotkeyActionForTest(KeyAction.ToggleBoard);
            SettleFrames(150);
            Check("穿透态：全局开关白板 → 退穿透并开白板",
                  BoardOn && !PassThrough, $"白板={BoardOn} 穿透={PassThrough}");
            SetBoardFromUi(false); SettleFrames(100);

            Host.Commands.SetTool(Tool.Pen);
            SetPassThroughFromUi(true); SettleFrames(100);
            RunGlobalHotkeyActionForTest(KeyAction.ToolCapture);
            SettleFrames(200);
            Check("穿透态：全局截图 → 退穿透并进入取景",
                  !PassThrough && CaptureActive && Tool == Tool.Capture,
                  $"穿透={PassThrough} 取景={CaptureActive} 工具={Tool}");
            if (CaptureActive) CancelCapture();
            SettleFrames(100);
            if (passWas) SetPassThroughFromUi(true);
            Host.Commands.SetTool(Tool.Pen);
        }
        finally
        {
            if (CaptureActive) CancelCapture();
            if (BoardOn) SetBoardFromUi(false);
            if (PassThrough) SetPassThroughFromUi(false);
            if (passWas) SetPassThroughFromUi(true);
            Host.Commands.SetTool(Tool.Pen);
        }
        return (pass, fail);
    }

    /// <summary>
    /// 自检子段：设置→快捷键录入的低级键盘钩子生命周期。
    /// 覆盖：进入录入装钩 → 纯修饰键保持 → 穿透态主键完成并卸钩 → Esc 卸钩 →
    /// Delete 清空并卸钩 → 切换设置分类卸钩 → 关闭更多/设置面板卸钩。
    /// </summary>
    private (int Pass, int Fail) KeyTestHotkeyCaptureHook()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-34}{(ok ? "PASS" : "FAIL")}  {detail}");
        }
        if (CurrentUi is not InkUi.FullUi ui)
        {
            Check("快捷键钩子：产品界面可用", false, CurrentUi?.Name ?? "null");
            return (pass, fail);
        }
        bool passWas = PassThrough;
        bool moreWas = ui.MoreOpenForTest;
        try
        {
            ui.CancelHotkeyRecording();
            ui.OpenSettingsPageForTest();
            ui.SettingsSetCategoryForTest(5);          // 快捷键分类
            SetPassThroughFromUi(true);
            SettleFrames(80);
            bool started = ui.StartHotkeyRecordingForTest(0);
            Check("穿透/非前台：进入录入态即装 LL 钩子",
                  started && PassThrough && HotkeyCaptureHookInstalledForTest,
                  $"录入={ui.HotkeyRecordingActiveForTest} 钩子={HotkeyCaptureHookInstalledForTest} 穿透={PassThrough}");

            bool modHandled = HandleHotkeyCaptureKeyForTest(0x11 /*Ctrl*/, false, false, false);
            Check("纯修饰键：放行且不结束录入/不卸钩",
                  modHandled && ui.HotkeyRecordingActiveForTest && HotkeyCaptureHookInstalledForTest,
                  $"录入={ui.HotkeyRecordingActiveForTest} 钩子={HotkeyCaptureHookInstalledForTest}");

            bool handled = HandleHotkeyCaptureKeyForTest('9', true, true, true);
            bool bound = Keys.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord.ToString()
                         == "Ctrl+Alt+Shift+9";
            Check("穿透下主键：完成录入并立即卸钩",
                  handled && bound && !ui.HotkeyRecordingActiveForTest && !HotkeyCaptureHookInstalledForTest,
                  $"已消费={handled} 新键={Keys.Find(KeyScope.Global, KeyAction.TogglePassThrough).Chord} "
                  + $"钩子={HotkeyCaptureHookInstalledForTest}");
            ResetAllHotkeysFromUi();
            SettleFrames(50);

            ui.StartHotkeyRecordingForTest(1);
            bool hookEsc = HotkeyCaptureHookInstalledForTest;
            bool escHandled = HandleHotkeyCaptureKeyForTest(0x1B /*Esc*/, false, false, false);
            Check("Esc 取消：退出录入并立即卸钩",
                  hookEsc && escHandled && !ui.HotkeyRecordingActiveForTest && !HotkeyCaptureHookInstalledForTest,
                  $"钩子装过={hookEsc} 已消费={escHandled} 钩子={HotkeyCaptureHookInstalledForTest}");

            ui.StartHotkeyRecordingForTest(7);          // 批注内「画笔」（非全局，裸 Delete 可清空）
            bool hookDel = HotkeyCaptureHookInstalledForTest;
            bool delHandled = HandleHotkeyCaptureKeyForTest(0x2E /*Delete*/, false, false, false);
            Check("Delete 清空：退出录入并立即卸钩",
                  hookDel && delHandled && !ui.HotkeyRecordingActiveForTest && !HotkeyCaptureHookInstalledForTest,
                  $"钩子装过={hookDel} 已消费={delHandled} 钩子={HotkeyCaptureHookInstalledForTest}");
            ResetAllHotkeysFromUi();

            ui.StartHotkeyRecordingForTest(2);
            bool hookCat = HotkeyCaptureHookInstalledForTest;
            ui.SettingsSetCategoryForTest(0);           // 切换设置分类 → ScrollSettingsToCategory
            Check("切换设置分类：立即卸钩",
                  hookCat && !ui.HotkeyRecordingActiveForTest && !HotkeyCaptureHookInstalledForTest,
                  $"钩子装过={hookCat} 钩子={HotkeyCaptureHookInstalledForTest}");

            ui.SettingsSetCategoryForTest(5);          // 快捷键分类
            ui.StartHotkeyRecordingForTest(3);
            bool hookClose = HotkeyCaptureHookInstalledForTest;
            ui.CloseMoreForTest();
            Check("关闭更多/设置面板：立即卸钩",
                  hookClose && !ui.HotkeyRecordingActiveForTest && !HotkeyCaptureHookInstalledForTest,
                  $"钩子装过={hookClose} 钩子={HotkeyCaptureHookInstalledForTest}");
        }
        finally
        {
            ui.CancelHotkeyRecording();
            SetHotkeyCaptureActiveFromUi(false);
            ResetAllHotkeysFromUi();
            if (ui.MoreOpenForTest) ui.CloseMoreForTest();
            if (!moreWas && ui.MoreOpenForTest) ui.CloseMoreForTest();
            if (PassThrough) SetPassThroughFromUi(false);
            if (passWas) SetPassThroughFromUi(true);
            SettleFrames(60);
        }
        Console.WriteLine($"    快捷键钩子子项：{(fail == 0 ? "PASS" : "FAIL")}（{pass} 通过 / {fail} 失败）");
        return (pass, fail);
    }

    /// <summary>
    /// 核对"快捷键总表.md"有没有落后于代码。
    ///
    /// 规则（用户定的）：同一个功能的所有键都要列全，每次改键都要记录。
    /// 这里只机器可判的那一半：**代码里每一条绑定，都要能在文档里找到
    /// "键 + 动作名"同一行**。文档不在（比如在别的目录跑）就跳过，
    /// 只提示不判失败——那是环境问题，不是键位表的问题。
    /// </summary>


    /// <summary>
    /// **快捷键自检**（用户 2026-09-30 要的独立一条）：截图前后 + 焦点丢/恢复之后，
    /// 应用内快捷键（`Ctrl+P` 这些）还灵不灵。
    ///
    /// 为什么单开一条、而且**必须用真实键盘**（`SendKeyChord`，不是 `PostMessage`）：
    /// 这类故障是"**前台被系统转给了别人**"——按键发给了别的窗口，我们的 WndProc
    /// 根本收不到。`PostMessage` 是直接投给窗口的，焦点丢了也照样"通过"，**测不出来**。
    /// 所以这条自检的判据是两件事一起看：
    ///   ① `GetForegroundWindow()` 是不是我们的窗口；
    ///   ② 真按一次 `Ctrl+P`，工具是不是真的换成了笔。
    ///
    /// 场景（照用户的要求排的）：基线 → 隐藏窗口截图（藏窗口那一瞬最容易掉前台）→
    /// 取消 → 拖框 + 确认 → 截图（连批注）→ "焦点被抢走再要回来"。
    /// </summary>
    private void HotkeyTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 快捷键自检（截图前后的键盘前台）===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-30}{(ok ? "PASS" : "FAIL")}  {detail}");
        }

        if (SkipIfNoSyntheticInput("快捷键全流程（需要合成键盘/鼠标）")) { _quit = true; return; }

        Doc.Clear();
        Doc.ClearHistory();
        SettleFrames(200);

        // "键盘在我们这儿"＝ 前台是我们的窗口 **且** 焦点也在它上面。
        // 只查前台会漏掉"前台是我们、焦点还留在别人那儿"这一种——屏幕上看着一切正常、
        // 按键却全收不到（8.3.2 的自检里最后一条红就是这个样子）。
        bool FgOurs()
        {
            if (_windows.Count == 0) return false;
            if (Native.GetForegroundWindow() != _windows[0].Hwnd) return false;
            return Native.GetFocus() == _windows[0].Hwnd;
        }

        // 真按一个组合键。**要按真实手的节奏来**：修饰键先按住、隔一会儿再按主键——
        // 一次 SendInput 把四个事件全灌进去的话，我们处理 KEYDOWN 时修饰键可能已经抬了
        //（`HandleKeyDown` 读的是 `GetAsyncKeyState`），会被误判成"没按 Ctrl"。
        // 这一条也让测试更接近老师真实的按键节奏。
        void RealChord(bool ctrl, ushort vk)
        {
            var downs = ctrl
                ? new[] { KeyInput(VK_CONTROL, false), KeyInput(vk, false) }
                : new[] { KeyInput(vk, false) };
            Native.SendInput((uint)downs.Length, downs, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(90);
            var ups = ctrl
                ? new[] { KeyInput(vk, true), KeyInput(VK_CONTROL, true) }
                : new[] { KeyInput(vk, true) };
            Native.SendInput((uint)ups.Length, ups, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(160);
        }

        // 真按 Ctrl+P：焦点在不在我们这儿，这一条说了算。
        bool RealPenKeyWorks(string what)
        {
            Host.Commands.SetTool(Tool.Eraser);        // 摆到"不按就看得出来"的位置
            SettleFrames(120);
            RealChord(ctrl: true, 'P');
            bool ok = Tool == Tool.Pen;
            Console.WriteLine($"      （{what}）真按 Ctrl+P → 工具 = {Tool}，前台是我们 = {FgOurs()}");
            return ok;
        }

        // ---- ① 基线：还没截图，键盘在我们这儿 ----
        Check("基线：批注窗口是前台", FgOurs(),
              $"前台 = {(FgOurs() ? "批注窗口" : "别的窗口")}");
        Check("基线：真按 Ctrl+P 切到笔", RealPenKeyWorks("基线"), $"工具 = {Tool}");

        // ---- ② 隐藏窗口截图：进屋那一瞬藏过窗口（漏要前台的正是这一步）----
        Host.Commands.SetCaptureHideInk(true);
        Host.Commands.EnterCapture();
        SettleFrames(400);
        Check("隐藏窗口截图 · 取景中：前台还是我们（Esc/Enter 才有地方落地）",
              FgOurs(), $"前台 = {(FgOurs() ? "批注窗口" : "别的窗口")}，取景 = {CaptureActive}");
        SendKeyChord(0x1B);                        // 真按 Esc
        SettleFrames(400);
        Check("隐藏窗口截图 · 真按 Esc 能退出取景", !CaptureActive && !CaptureAdjusting,
              $"取景 = {CaptureActive}，工具 = {Tool}");
        Check("隐藏窗口截图 · 退出后真按 Ctrl+P 能用", RealPenKeyWorks("Esc 退出后"), $"工具 = {Tool}");

        // ---- ③ 隐藏窗口截图：拖框 + 真按 Enter 确认 ----
        Host.Commands.EnterCapture();
        SettleFrames(300);
        int cx = (int)(_virtualX + _virtualW * 0.5f), cy = (int)(_virtualY + _virtualH * 0.5f);
        SendMouse(cx - 120, cy - 80, 0);                              SettleFrames(60);
        SendMouse(cx - 120, cy - 80, Native.MOUSEEVENTF_LEFTDOWN);     SettleFrames(60);
        SendMouse(cx, cy, 0);                                        SettleFrames(50);
        SendMouse(cx + 120, cy + 80, 0);                              SettleFrames(50);
        SendMouse(cx + 120, cy + 80, Native.MOUSEEVENTF_LEFTUP);       SettleFrames(300);
        SendKeyChord(0x0D);                        // 真按 Enter
        SettleFrames(500);
        Check("隐藏窗口截图 · 拖框 + 真按 Enter 确认落图",
              Doc.Strokes.Count(s => s.IsImage) == 1,
              $"图像对象 {Doc.Strokes.Count(s => s.IsImage)} 个");
        Check("隐藏窗口截图 · 落图后真按 Ctrl+P 能用", RealPenKeyWorks("确认后"), $"工具 = {Tool}");

        // ---- ④ 截图（连批注）：同一套 ----
        Host.Commands.SetCaptureHideInk(false);
        Host.Commands.EnterCapture();
        SettleFrames(300);
        Check("截图（连批注）· 取景中：前台还是我们", FgOurs(),
              $"前台 = {(FgOurs() ? "批注窗口" : "别的窗口")}");
        SendKeyChord(0x1B);
        SettleFrames(400);
        Check("截图（连批注）· 真按 Esc 退出 + Ctrl+P 能用",
              !CaptureActive && RealPenKeyWorks("连批注退出后"), $"工具 = {Tool}");

        // ---- ⑤ 焦点被抢走 → 回到批注态要得回来 ----
        // 模拟"前台被系统转给了别人"：藏窗口 + 用 SW_SHOWNOACTIVATE 显示
        //（截图藏窗口那一下就是这个效果）。这时真按键到不了批注层——
        // 这就是用户看到的"快捷键没用"。
        Native.ShowWindow(_windows[0].Hwnd, Native.SW_HIDE);
        Native.ShowWindow(_windows[0].Hwnd, Native.SW_SHOWNOACTIVATE);
        SettleFrames(250);
        bool lost = !FgOurs();
        bool worksWhileLost = RealPenKeyWorks("焦点丢了");
        Check("焦点丢了：此时按键到不了批注层（用户遇到的'快捷键没用'）",
              !lost || !worksWhileLost,
              $"焦点丢了 = {lost}，按键还能用 = {worksWhileLost}");

        // 产品里"回到批注态"都走这一句（截图收场 / 退出放映 / 关掉穿透）：
        SetKeyboardMode(KeyboardMode);
        SettleFrames(250);
        Check("回到批注态：焦点要得回来", FgOurs(),
              $"前台 = {(FgOurs() ? "批注窗口" : "别的窗口")}");
        Check("焦点恢复后：真按 Ctrl+P 立刻能用", RealPenKeyWorks("焦点恢复后"), $"工具 = {Tool}");

        // ---- ⑥ 真按 Ctrl+=：OEM 等号键 + 选中缩放（2026-10-05 新增）----
        // 为什么单列一条：`=` 是 **OEM 键**，合成键盘上和字母键不是一条路——键盘布局、
        // 修饰键状态读法、键名解析都可能在这里翻车，值得让真键盘走一遍。
        {
            Doc.Clear();
            Doc.ClearHistory();
            var kz = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 6f * DpiScale };
            kz.AddPoint(_virtualX + 400f, _virtualY + 400f, 1f, NowMs);
            kz.AddPoint(_virtualX + 600f, _virtualY + 400f, 1f, NowMs + 8);
            Doc.AddStroke(kz);
            Doc.SelectOnly(new[] { kz });
            SettleFrames(150);
            RealChord(ctrl: true, 0xBB);               // 真按 Ctrl+=
            float scaled = kz.Transform.M11;
            Check("真按 Ctrl+=：选中对象真的放大 1.1×",
                  Math.Abs(scaled - 1.1f) < 0.02f, $"M11 = {scaled:F3}");
            RunActionForTest(KeyAction.Undo);         // 连按合并那条在 --seltest 验
            SettleFrames(120);
            Check("真按 Ctrl+= 后可一步撤销", Math.Abs(kz.Transform.M11 - 1f) < 0.001f,
                  $"M11 = {kz.Transform.M11:F3}");
        }

        // 收尾：模式还原、画布清干净
        Host.Commands.SetCaptureHideInk(true);
        Doc.Clear();
        Doc.ClearHistory();
        SettleFrames(150);

        Console.WriteLine();
        Console.WriteLine(fail == 0 ? $"  PASS: 快捷键全通（{pass} 项）" : $"  FAIL: {fail} 项不对");
        _quit = true;
    }


    /// <summary>
    /// The real question is not "does hit testing report another window" - that
    /// gave a false pass - but "does a click actually arrive at the window
    /// underneath". So this spawns a second process with a target window,
    /// synthesises real clicks, and counts how many it received.
    /// </summary>
    private void PassThroughTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 穿透真机测试（合成真实点击，看下层窗口收不收到）===");

        string dir = Path.Combine(SelfTestTemp.Root, "inkprobe_passtest");
        Directory.CreateDirectory(dir);
        // 每次跑用**带进程号的文件名**：上一轮要是留了个没退干净的点击目标进程，
        // 它还在往老文件里写，两边就会抢同一个文件（套件里真撞到过一次）。
        string log = Path.Combine(dir, $"target-{Environment.ProcessId}.txt");
        File.WriteAllText(log, "");      // must write before spawning? no: spawn then wait for ready

        var psi = new ProcessStartInfo(Environment.ProcessPath, $"--clicktarget \"{log}\"")
        {
            UseShellExecute = false,
        };
        var target = Process.Start(psi);
        if (target == null) { Console.WriteLine("  无法启动点击目标进程"); _quit = true; return; }
        SelfTestTracker.Track(target);

        // 读的时候带重试：父进程读、子进程写，撞上共享冲突时直接抛会把整条用例打成异常
        for (int i = 0; i < 120 && !ReadTextShared(log, 200).Contains("ready"); i++)
            Thread.Sleep(50);
        if (!ReadTextShared(log, 200).Contains("ready"))
        {
            Console.WriteLine("  点击目标窗口没有就绪");
            target.Kill();
            _quit = true;
            return;
        }

        int tx = 120 + 210, ty = 120 + 160;   // centre of the target window

        // Expected outcomes come from the documented rules:
        //  - HTTRANSPARENT only hands off to windows of the same thread
        //  - WS_EX_TRANSPARENT only makes a *layered* window click-through
        (string name, bool pass, bool expectReach, PassThroughMode mode)[] cases =
        {
            ("对照：不穿透",              false, false, PassThroughMode.LayeredTransparent),
            ("只改命中测试返回值",        true,  false, PassThroughMode.HitTest),
            ("只加 WS_EX_TRANSPARENT",    true,  false, PassThroughMode.ExTransparent),
            ("加 LAYERED+TRANSPARENT",    true,  true,  PassThroughMode.LayeredTransparent),
        };

        int failures = 0;
        foreach (var (name, pass, expectReach, mode) in cases)
        {
            PassMode = mode;
            PassThrough = pass;
            foreach (var w in _windows) ApplyPassThroughStyle(w);

            SettleFrames(150);

            int before = CountClicks(log);
            bool reached = false;
            // 合成点击偶尔会丢一下（机器忙的时候；2026-10-09 全套里实测到：LayeredTransparent
            // 那一档报"没收到"、单独复跑又全过）——**期望"收到"的那一档**给三次机会。
            // 期望"不收到"的档只点一次：真漏了就是 FAIL，多点是掩盖问题。
            for (int attempt = 0; attempt < (expectReach ? 3 : 1) && !reached; attempt++)
            {
                SendMouse(tx, ty, 0);
                SettleFrames(80);
                SendMouse(tx, ty, Native.MOUSEEVENTF_LEFTDOWN);
                SettleFrames(60);
                SendMouse(tx, ty, Native.MOUSEEVENTF_LEFTUP);
                SettleFrames(300 + attempt * 150);   // 忙的时候多等一会儿
                reached = CountClicks(log) > before;
            }
            bool good = reached == expectReach;
            if (!good) failures++;
            Console.WriteLine($"  {name,-26} 下层窗口收到点击: {(reached ? "是" : "否"),-2}"
                              + $"  文档预期: {(expectReach ? "是" : "否"),-2}  {(good ? "PASS" : "FAIL")}"
                              + (pass ? "" : "   （对照组）"));
        }
        Console.WriteLine(failures == 0 ? "  结论: 穿透行为与文档一致" : $"  结论: {failures} 项与文档不符");

        PassThrough = false;
        foreach (var w in _windows) ApplyPassThroughStyle(w);

        try { target.Kill(); } catch { /* 有意忽略：日志失败不能再抛（ADR-005 D5） */ }
        _quit = true;
    }


    /// <summary>
    /// 呼出盘自检（--radialtest）：全走引擎里真在用的那套状态机（开 / 划 / 松 / 取消）。
    ///
    /// 不依赖真键盘：按住/松手的"真实键路由"由发布前手测覆盖；这里钉住的是
    /// 其余全部行为——扇区几何、死区、滞回、和工具键同一条命令、穿透语义、
    /// 松键轮询、放映临时键表。对照文档见《调研-笔键方案.md》附录 C/D。
    /// </summary>
    private void RadialTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 呼出盘自检（Ctrl+Alt+Shift+Q：按住 → 划向扇区 → 松手）===");

        if (SkipIfNoSyntheticInput("呼出盘自检")) { _quit = true; return; }

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-32} {detail}");
        }
        static bool SameCol(Color4 a, Color4 b) =>
            MathF.Abs(a.R - b.R) < 0.02f && MathF.Abs(a.G - b.G) < 0.02f
            && MathF.Abs(a.B - b.B) < 0.02f;

        SetUiFactory(() => new InkUi.FullUi());
        PassThrough = false;
        Doc.Clear();
        Doc.ClearHistory();
        Tool = Tool.Pen;
        SettleFrames(300);

        // 自检期间**先按住"测试保持"**：不然一次 Settle 的泵就会把盘当成"已松手"提交掉。
        // ⑩ 单独把它放开来验轮询。
        RadialTestHold = true;

        float cx = _virtualX + _virtualW * 0.5f;
        float cy = _virtualY + _virtualH * 0.5f;

        // ---- ① 打开：盘心 = 按下那一刻的指针 ----
        RadialOpenForTest(cx, cy);
        Check("打开：进入呼出盘状态", RadialPaletteActive, $"active = {RadialPaletteActive}");
        Check("盘心 = 按下那一刻的指针位置",
              MathF.Abs(RadialCenterX - cx) < 0.5f && MathF.Abs(RadialCenterY - cy) < 0.5f,
              $"({RadialCenterX:F0},{RadialCenterY:F0}) vs ({cx:F0},{cy:F0})");

        // ---- ② 死区（没移动）松手 = 取消 ----
        Host.Commands.SetTool(Tool.Pen);
        Host.Commands.SetColor(InkPalette.PenBand[0].Color);
        SettleFrames(120);
        var tool0 = Host.State.Tool;
        RadialCommitForTest();
        Check("死区松手 = 取消：工具/颜色都不动",
              !RadialPaletteActive && Host.State.Tool == tool0,
              $"active = {RadialPaletteActive}，工具 = {Host.State.Tool}");

        // ---- ③ 划向正东 =「下一色」：红 → 蓝 ----
        Host.Commands.SetTool(Tool.Pen);
        Host.Commands.SetColor(InkPalette.PenBand[1].Color);   // 红
        SettleFrames(120);
        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx + 120f, cy);
        Check("划向正东 = 选中「下一色」扇区", RadialPaletteSector == 2, $"扇区 {RadialPaletteSector}");
        RadialCommitForTest();
        Check("松手执行：红 → 蓝",
              !RadialPaletteActive && Host.State.Tool == Tool.Pen
              && SameCol(Host.State.PaletteBase, InkPalette.PenBand[2].Color),
              $"工具 = {Host.State.Tool}，色 = {Host.State.PaletteBase}");

        // ---- ④ 在别的工具上点北（常用色，默认 = 红）= 切回笔 + 那个颜色 ----
        Host.Commands.SetTool(Tool.Eraser);
        SettleFrames(120);
        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx, cy - 120f);               // 北 = 常用色（默认红）
        Check("划向正北 = 选中「常用色」扇区", RadialPaletteSector == 0, $"扇区 {RadialPaletteSector}");
        RadialCommitForTest();
        Check("在橡皮上点常用色：切回笔 + 色带上那个颜色",
              Host.State.Tool == Tool.Pen
              && SameCol(Host.State.PaletteBase, InkPalette.PenBand[1].Color),
              $"工具 = {Host.State.Tool}，色 = {Host.State.PaletteBase}");

        // ---- ⑤ 北格 = 常用色：已经是它时再点，还是这个色（不循环） ----
        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx, cy - 120f);               // 北 = 常用色
        RadialCommitForTest();
        Check("已经是常用色时再点北：保持不变（不循环）",
              Host.State.Tool == Tool.Pen
              && SameCol(Host.State.PaletteBase, InkPalette.PenBand[1].Color),
              $"色 = {Host.State.PaletteBase}");

        // ---- ⑥ 其余扇区（v3：东北=荧光、南=橡皮、西=上一色、东南=框选、西北=撤销） ----
        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx + 85f, cy - 85f);          // 东北 = 荧光笔
        RadialCommitForTest();
        Check("划向东北 = 荧光笔", Host.State.Tool == Tool.Highlighter, $"工具 = {Host.State.Tool}");

        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx, cy + 120f);               // 南 = 橡皮
        RadialCommitForTest();
        Check("划向正南 = 橡皮", Host.State.Tool == Tool.Eraser, $"工具 = {Host.State.Tool}");

        Host.Commands.SetTool(Tool.Pen);
        Host.Commands.SetColor(InkPalette.PenBand[1].Color);   // 红
        SettleFrames(120);
        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx - 120f, cy);               // 西 = 上一色
        Check("划向正西 = 选中「上一色」扇区", RadialPaletteSector == 6, $"扇区 {RadialPaletteSector}");
        RadialCommitForTest();
        Check("上一色：红 → 黑",
              Host.State.Tool == Tool.Pen
              && SameCol(Host.State.PaletteBase, InkPalette.PenBand[0].Color),
              $"色 = {Host.State.PaletteBase}");

        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx + 85f, cy + 85f);          // 东南 = 框选
        RadialCommitForTest();
        Check("划向东南 = 框选", Host.State.Tool == Tool.Marquee, $"工具 = {Host.State.Tool}");

        // ---- ⑥.1 西北 = 撤销一步 ----
        Host.Commands.SetTool(Tool.Pen);
        SettleFrames(120);
        int strokesBefore = Doc.Strokes.Count;
        SendMouse((int)cx, (int)(cy + 140f), 0);
        SettleFrames(60);
        SendMouse((int)cx, (int)(cy + 140f), Native.MOUSEEVENTF_LEFTDOWN);
        SettleFrames(60);
        SendMouse((int)(cx + 80f), (int)(cy + 160f), 0);
        SettleFrames(60);
        SendMouse((int)(cx + 80f), (int)(cy + 160f), Native.MOUSEEVENTF_LEFTUP);
        SettleFrames(200);
        bool drew = Doc.Strokes.Count > strokesBefore;
        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx - 85f, cy - 85f);          // 西北 = 撤销
        Check("划向西北 = 选中「撤销」扇区", RadialPaletteSector == 7, $"扇区 {RadialPaletteSector}");
        RadialCommitForTest();
        Check("撤销：刚才那一笔没了",
              drew && Doc.Strokes.Count == strokesBefore,
              $"画前 {strokesBefore}，画后 {Doc.Strokes.Count}");

        // ---- ⑥.2 西南 = 清屏：单击即清（不再要按住 0.8s；只清当前页、一步可撤销） ----
        var clearProbe = new Stroke { Tool = Tool.Pen, Color = InkPalette.PenBand[1].Color, Width = 6f };
        for (int i = 0; i <= 12; i++) clearProbe.AddPoint(cx - 80 + i * 12, cy + 200, 0.9f, i);
        Doc.AddStroke(clearProbe);
        Doc.InvalidateAll();
        SettleFrames(120);
        int n0 = Doc.Strokes.Count;

        // (a) 键盘松手（HandleKeyUp → CommitRadialPalette）：松手那一刻就执行。
        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx - 85f, cy + 85f);          // 西南 = 清屏
        Check("划向西南 = 选中「清屏」扇区", RadialPaletteSector == RadialClearSector,
              $"扇区 {RadialPaletteSector}");
        RadialCommitForTest();                          // 松手（不再等 0.8s）
        Check("清屏：松手即清空当前页（不再要求停 0.8s）",
              !RadialPaletteActive && n0 > 0 && Doc.Strokes.Count == 0,
              $"active = {RadialPaletteActive}，笔画 {Doc.Strokes.Count} / {n0}");

        // (b) 撤销还原：清屏必须和垃圾桶一样是"一步可撤销"。
        Host.Commands.Undo();
        SettleFrames(120);
        Check("清屏后撤销：笔画整步回来", Doc.Strokes.Count == n0,
              $"笔画 {Doc.Strokes.Count} / {n0}");

        // (c) 点选（触屏轻点 / 鼠标单击盘面，都走 RadialPaletteTryPointerDown）：一下即清。
        RadialOpenForTest(cx, cy);
        RadialPumpForTest();                            // 自检保持态：泵一帧让盘可见
        bool clicked = RadialClickForTest(cx - 85f, cy + 85f);
        Check("清屏：点选一次即清（触屏轻点 / 鼠标单击同一条路）",
              clicked && !RadialPaletteActive && Doc.Strokes.Count == 0,
              $"clicked = {clicked}，active = {RadialPaletteActive}，笔画 {Doc.Strokes.Count}");

        // (d) 0.8s 那套（计时字段 / 进度属性 / 进度弧）必须删干净，不能留半截。
        static bool NoMember(Type t, string name) =>
            t.GetMember(name, System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic).Length == 0;
        Check("清屏：0.8s 计时与进度弧已删除",
              NoMember(typeof(InkEngine.InkEngine), "RadialClearProgress")
              && NoMember(typeof(InkEngine.InkEngine), "RadialClearHoldMs")
              && NoMember(typeof(InkEngine.InkEngine), "RadialClearHoldDone")
              && NoMember(typeof(InkEngine.InkEngine), "_radialClearArmedAtMs")
              && NoMember(typeof(OverlayWindow), "DrawRadialClearProgress"),
              "计时字段 / 进度属性 / 进度弧都不存在");

        // ---- ⑥.5 v3 排序与扇面几何（2026-10-25 定稿；2026-11-16 北格改名常用色） ----
        Check("v3 排序：北常用色、东西翻色、四角撤销/荧光/清屏/框选",
              RadialSectorNames[0] == "常用色" && RadialSectorNames[1] == "荧光笔"
              && RadialSectorNames[2] == "下一色" && RadialSectorNames[3] == "框选"
              && RadialSectorNames[4] == "橡皮" && RadialSectorNames[5] == "清屏"
              && RadialSectorNames[6] == "上一色" && RadialSectorNames[7] == "撤销",
              string.Join(" ", RadialSectorNames));
        // 扇面几何：图标环 68 ± 图标半径 12 要落在（锁定距离, 盘半径）里，也别压到中央读数。
        Check("扇面几何：图标环 68 与死区/锁定/中央读数不打架",
              OverlayWindow.RadialIconRingLogical - 12f > RadialLockLogical
              && OverlayWindow.RadialIconRingLogical + 12f < RadialRadiusLogical
              && OverlayWindow.RadialIconRingLogical - 12f > OverlayWindow.RadialInnerRadiusLogical
              && OverlayWindow.RadialInnerRadiusLogical > OverlayWindow.RadialCenterLogical,
              $"环带 {OverlayWindow.RadialInnerRadiusLogical}→{OverlayWindow.RadialPlateRadiusLogical}，"
              + $"图标环 {OverlayWindow.RadialIconRingLogical}，锁定 {RadialLockLogical}");

        // ---- ⑥.6 活色带（2026-11-16）：盘上的颜色格跟主条那排色片走 ----
        // 用户在主条上改了色位之后，北格 / 东 / 西 / 色环 / 名字都必须跟着变，
        // 不能还显示出厂默认色（这次要钉的就是这一条）。
        var bandSaved = (Color4[])PenSwatchColors.Clone();
        var colorSaved = Host.State.PaletteBase;
        var liveGreen = new Color4(0.20f, 0.78f, 0.35f, 1f);
        var liveOrange = new Color4(0.98f, 0.52f, 0.10f, 1f);
        PenSwatchColors[1] = liveGreen;
        PenSwatchColors[2] = liveOrange;
        Host.Commands.SetTool(Tool.Pen);
        Host.Commands.SetColor(PenSwatchColors[0]);        // 当前色 = 活色带第一格
        SettleFrames(120);
        Check("活色带：下一色 = 主条第 2 格（改过的绿）",
              SameCol(RadialNextPenColor, liveGreen), $"下一色 {RadialNextPenColor} vs {liveGreen}");
        Check("活色带：上一色 = 主条最后一格",
              SameCol(RadialPrevPenColor, PenSwatchColors[^1]),
              $"上一色 {RadialPrevPenColor} vs {PenSwatchColors[^1]}");
        Check("活色带：北格常用色 = 主条第 2 格",
              SameCol(RadialCommonPenColor, liveGreen), $"常用色 {RadialCommonPenColor} vs {liveGreen}");
        Check("活色带：改过的色位名字 = 自定义色",
              RadialNextPenName == "自定义色", $"名字「{RadialNextPenName}」");

        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx + 120f, cy);                  // 东 = 下一色
        RadialCommitForTest();
        Check("活色带：下一色执行 = 切成改过的绿",
              SameCol(Host.State.PaletteBase, liveGreen), $"色 = {Host.State.PaletteBase}");

        RadialOpenForTest(cx, cy);
        RadialMoveForTest(cx, cy - 120f);                  // 北 = 常用色
        RadialCommitForTest();
        Check("活色带：北格执行 = 切成主条第 2 格",
              SameCol(Host.State.PaletteBase, liveGreen), $"色 = {Host.State.PaletteBase}");

        var clearIcons = OverlayWindow.RadialIconPathsForTest(5);
        Check("清屏格图标 = 垃圾桶（扇格 + 中央预览）",
              clearIcons.Wedge == IconPaths.delete && clearIcons.Center == IconPaths.delete,
              $"扇格 {(clearIcons.Wedge == IconPaths.delete ? "delete" : "别的")}，"
              + $"中央 {(clearIcons.Center == IconPaths.delete ? "delete" : "别的")}");

        // 收尾：色带/当前色恢复原样，后面按默认红判的用例（真键盘那几条）才不受影响。
        for (int i = 0; i < PenSwatchColors.Length; i++) PenSwatchColors[i] = bandSaved[i];
        Host.Commands.SetColor(colorSaved);
        SettleFrames(120);

        // ---- ⑦ 跨扇区滞回：出界 9° 以内不跳扇区 ----
        RadialOpenForTest(cx, cy);
        float rr = 120f;
        RadialMoveForTest(cx + rr, cy);                 // 正东 = 下一色
        float a23 = 23f * MathF.PI / 180f;              // 刚过 22.5° 边界
        RadialMoveForTest(cx + rr * MathF.Cos(a23), cy + rr * MathF.Sin(a23));
        Check("越过扇区边界 9° 内：不跳扇区（滞回）", RadialPaletteSector == 2,
              $"扇区 {RadialPaletteSector}");
        float a40 = 40f * MathF.PI / 180f;
        RadialMoveForTest(cx + rr * MathF.Cos(a40), cy + rr * MathF.Sin(a40));
        Check("出界超过 9°：正常换到下一扇区", RadialPaletteSector == 3,
              $"扇区 {RadialPaletteSector}");
        RadialCancelForTest("自检收尾");

        // ---- ⑧ 穿透里照样能呼出：这是"把笔从下层抢回来"的入口（2026-10-04 用户定）----
        //
        // 刻意钉住两件不同的事，别混成一件：
        //   ① **能呼出**：穿透开着时按 Ctrl+Alt+Shift+Q，盘照样出（指针要走
        //      `GetCursorPos`，因为 WS_EX_TRANSPARENT 下我们收不到鼠标消息）；
        //   ② **选扇区 = 退出穿透 + 换工具**——工具键本身在穿透下不响应（8.5），
        //      所以提交时必须先退穿透，否则会"按下去悄无声息"。
        // 同时保留一条反向守卫：**取消不动穿透**（死区松手 / 划回中心）。
        Host.Commands.SetPassThrough(true);
        SettleFrames(150);
        SendMouse((int)cx, (int)cy, 0);
        SettleFrames(150);
        RadialTestHold = true;
        RadialOpenForTest(cx, cy);
        Check("穿透开着：呼出盘照样能呼出（2026-10-04 起）", RadialPaletteActive,
              $"active = {RadialPaletteActive}，穿透 = {PassThrough}");
        // ⚠ 这里**必须真移鼠标**、不能用 `RadialMoveForTest`：穿透时指针位置每帧从
        // `GetCursorPos` 刷（我们收不到鼠标消息），直接写 PointerX/Y 会被立刻覆盖掉。
        // 这也正是这段判据要钉的东西——穿透里扇区方向跟不跟得上系统光标。
        SendMouse((int)(cx + 85f), (int)(cy - 85f), 0);  // 东北 = 荧光笔
        SettleFrames(150);
        RadialPumpForTest();
        Check("穿透里：扇区方向跟得上系统光标（GetCursorPos 那一路）", RadialPaletteSector == 1,
              $"扇区 {RadialPaletteSector}");
        RadialCommitForTest();
        Check("穿透里选扇区：退出穿透 + 切到荧光笔",
              !PassThrough && Host.State.Tool == Tool.Highlighter,
              $"穿透 = {PassThrough}，工具 = {Host.State.Tool}");

        // 反向守卫：死区松手 = 取消，穿透必须原样留着。
        Host.Commands.SetPassThrough(true);
        SettleFrames(150);
        RadialOpenForTest(cx, cy);
        RadialCommitForTest();
        Check("穿透里死区松手：只是取消，穿透不动", PassThrough && !RadialPaletteActive,
              $"穿透 = {PassThrough}，active = {RadialPaletteActive}");
        Host.Commands.SetPassThrough(false);
        SettleFrames(150);
        RadialTestHold = true;

        // ---- ⑨ 写字中（笔尖在屏上）不响应 ----
        SendMouse((int)cx, (int)cy, 0);                          SettleFrames(60);
        SendMouse((int)cx, (int)cy, Native.MOUSEEVENTF_LEFTDOWN); SettleFrames(120);
        RadialOpenForTest(cx, cy);
        Check("落笔中：呼出盘不响应（抬笔后再按）", !RadialPaletteActive, $"active = {RadialPaletteActive}");
        SendMouse((int)cx, (int)cy, Native.MOUSEEVENTF_LEFTUP);   SettleFrames(200);

        // ---- ⑩ 松键轮询：放映那条路没有 KeyUp，靠每帧 GetAsyncKeyState ----
        RadialTestHold = false;
        RadialOpenForTest(cx, cy);
        Check("按住状态：盘是活的", RadialPaletteActive, $"active = {RadialPaletteActive}");
        RadialPumpForTest();     // 物理 Q 没按着 → 应当按"已松手"提交（这里没位移 = 取消）
        Check("轮询发现松手：自动提交（没位移 = 取消）", !RadialPaletteActive,
              $"active = {RadialPaletteActive}");

        // ---- ⑪ 呼出盘现在是常驻全局键（Ctrl+Alt+Shift+Q），放映临时表里不重复挂 ----
        // 2026-10-04 用户定：呼出盘从批注内 Ctrl+Q 升级为全局 Ctrl+Alt+Shift+Q。
        // 这条同时钉住"升上去"和"临时表里那一条删干净"——两件事缺一个都会回到
        // "一个动作两把全局键"的糊状态。
        var radialGlobal = Keys.Find(KeyScope.Global, KeyAction.RadialPalette);
        var radialTemp = PptHotkeyEntryForTest(KeyAction.RadialPalette);
        Check("呼出盘：全局 Ctrl+Alt+Shift+Q，放映临时表里没有重复",
              radialGlobal != null && radialGlobal.Chord.ToString() == "Ctrl+Alt+Shift+Q"
              && radialTemp == null,
              radialGlobal == null
                  ? "全局表里没有"
                  : $"全局 {radialGlobal.Chord}；临时表 {(radialTemp == null ? "没有" : "有")}");

        // ---- ⑫ 真键盘 + 真鼠标：全局热键那条路（RegisterHotKey → WM_HOTKEY → 打开） ----
        // 前面都是引擎钩子；这一条和 --hotkeytest 同一套方法，走真实输入流。
        // 呼出盘 2026-10-04 起是全局键：按下由系统送 WM_HOTKEY，松手靠泵轮询物理键
        //（和放映时的临时全局键同一条路）。
        if (!SkipIfNoSyntheticInput("呼出盘真键盘"))
        {
            Host.Commands.SetTool(Tool.Pen);
            Host.Commands.SetColor(InkPalette.PenBand[0].Color);
            SettleFrames(200);
            SendMouse((int)cx, (int)cy, 0);
            SettleFrames(150);

            var qDown = new[]
            {
                KeyInput(VK_CONTROL, false), KeyInput(VK_MENU, false),
                KeyInput(VK_SHIFT, false), KeyInput(0x51, false),
            };
            Native.SendInput((uint)qDown.Length, qDown, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(250);
            Check("真键盘：按住 Ctrl+Alt+Shift+Q 能打开呼出盘", RadialPaletteActive,
                  $"active = {RadialPaletteActive}");

            SendMouse((int)(cx + 120f), (int)cy, 0);      // 正东 = 红
            SettleFrames(150);
            var qUp = new[]
            {
                KeyInput(0x51, true), KeyInput(VK_SHIFT, true),
                KeyInput(VK_MENU, true), KeyInput(VK_CONTROL, true),
            };
            Native.SendInput((uint)qUp.Length, qUp, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(250);
            Check("真键盘：松手确认为红笔",
                  !RadialPaletteActive && Host.State.Tool == Tool.Pen
                  && SameCol(Host.State.PaletteBase, InkPalette.PenBand[1].Color),
                  $"active = {RadialPaletteActive}，色 = {Host.State.PaletteBase}");

            // ---- ⑬ 真键盘：先松修饰键（盘还在）→ 松开 Alt/Shift 后按 Esc 取消 ----
            // 这条同时钉住两件事：提交只认 Q（松修饰键不提交）；Esc 要在没有修饰键压着时按
            // （Ctrl+Esc 是系统开始菜单、Alt+Esc 还会切窗口，都收不到——⑫ 那版就是这么
            // 发现问题的）。
            SendMouse((int)cx, (int)cy, 0);
            SettleFrames(120);
            Native.SendInput((uint)qDown.Length, qDown, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(250);
            var ctrlUp = new[] { KeyInput(VK_CONTROL, true) };
            Native.SendInput((uint)ctrlUp.Length, ctrlUp, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(150);
            Check("真键盘：先松 Ctrl，盘还在（提交只认 Q 松手）", RadialPaletteActive,
                  $"active = {RadialPaletteActive}");
            var modsUp = new[] { KeyInput(VK_SHIFT, true), KeyInput(VK_MENU, true) };
            Native.SendInput((uint)modsUp.Length, modsUp, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(150);
            SendKeyChord(0x1B);                            // 真按 Esc（此时没有修饰键压着）
            SettleFrames(200);
            Check("真键盘：Esc 取消（工具/颜色都不动）",
                  !RadialPaletteActive && Host.State.Tool == Tool.Pen,
                  $"active = {RadialPaletteActive}，工具 = {Host.State.Tool}");
            var qUpOnly = new[] { KeyInput(0x51, true) };
            Native.SendInput((uint)qUpOnly.Length, qUpOnly, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(150);

            // ---- ⑭ 真键盘 + 穿透：开着穿透按 Ctrl+Alt+Shift+Q 也能调出笔来 ----
            // 这一条钉的就是用户 2026-10-04 要的那件事：**穿透时也能用全局呼出盘
            // 把笔快速调出来**（松手 = 退出穿透 + 换工具）。走真实输入流，和 ⑫ 同一条路。
            Host.Commands.SetPassThrough(true);
            SettleFrames(300);
            SendMouse((int)cx, (int)cy, 0);
            SettleFrames(200);
            Native.SendInput((uint)qDown.Length, qDown, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(250);
            Check("真键盘 + 穿透：能呼出盘", RadialPaletteActive,
                  $"active = {RadialPaletteActive}，穿透 = {PassThrough}");
            SendMouse((int)cx, (int)(cy - 120f), 0);      // 正北 = 红笔
            SettleFrames(200);
            Native.SendInput((uint)qUp.Length, qUp, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(300);
            Check("真键盘 + 穿透：松手 = 退出穿透 + 红笔",
                  !RadialPaletteActive && !PassThrough && Host.State.Tool == Tool.Pen
                  && SameCol(Host.State.PaletteBase, InkPalette.PenBand[1].Color),
                  $"穿透 = {PassThrough}，工具 = {Host.State.Tool}，色 = {Host.State.PaletteBase}");
            Host.Commands.SetPassThrough(false);
            SettleFrames(200);

            // ---- ⑮ 真键盘：西南清屏，松手即清（2026-11-16：不再要按住 0.8 秒） ----
            // ⑫ 钉的是"松手 = 执行"，这里钉清屏格也走同一条松手提交，
            // 而且和主条垃圾桶一样一步可撤销。
            var clearKeyProbe = new Stroke { Tool = Tool.Pen, Color = InkPalette.PenBand[1].Color, Width = 6f };
            for (int i = 0; i <= 12; i++) clearKeyProbe.AddPoint(cx - 80 + i * 12, cy + 220, 0.9f, i);
            Doc.AddStroke(clearKeyProbe);
            Doc.InvalidateAll();
            SettleFrames(150);
            int keyN = Doc.Strokes.Count;
            SendMouse((int)cx, (int)cy, 0);
            SettleFrames(150);
            Native.SendInput((uint)qDown.Length, qDown, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(250);
            SendMouse((int)(cx - 85f), (int)(cy + 85f), 0);   // 西南 = 清屏
            SettleFrames(200);
            Native.SendInput((uint)qUp.Length, qUp, Marshal.SizeOf<Native.INPUT_KBD>());
            SettleFrames(250);
            Check("真键盘：西南清屏松手即清（不等 0.8 秒）",
                  !RadialPaletteActive && keyN > 0 && Doc.Strokes.Count == 0,
                  $"active = {RadialPaletteActive}，笔画 {Doc.Strokes.Count} / {keyN}");
            Host.Commands.Undo();
            SettleFrames(150);
            Check("真键盘清屏后撤销：笔画回来", Doc.Strokes.Count == keyN,
                  $"笔画 {Doc.Strokes.Count} / {keyN}");
        }

        // 收尾
        Host.Commands.SetTool(Tool.Pen);
        PassThrough = false;
        Doc.Clear();
        Doc.ClearHistory();
        SettleFrames(150);

        Console.WriteLine();
        Console.WriteLine(fail == 0
            ? $"  PASS: 呼出盘 {pass} 项全过"
            : $"  FAIL: {fail} 项不对（{pass} 项通过）");
        if (fail > 0) ExitCode = 1;
        _quit = true;
    }

    /// <summary>
    /// 呼出盘摆样（--radialshow）：把盘定格在屏幕中央、自己抓屏出图——
    /// 给"长什么样"留底稿（和 --cursorshow / --pixeleraseshow 同一套做法）。
    /// 出两张：没划的、划到「红」的。
    /// </summary>

}
