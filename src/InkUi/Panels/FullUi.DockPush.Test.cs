// [职责] 下压贴边的零输入自检（模拟 PointerDown/Move/Up，不依赖系统鼠标）。
// [测试] --hidetest

using System;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkUi;

public sealed partial class FullUi
{
    /// <summary>
    /// `--hidetest` 的下压部分：
    ///   · 开关关：下压收起一次，手动锁能保持；碰露头解除；
    ///   · 下压不够：回弹；
    ///   · 开关开：下压立即收，不依赖手动锁（原来的自动隐藏照旧）；
    ///   · 触摸阈值 32px。
    /// 只验手势与状态，不移动真实鼠标。
    /// </summary>
    internal (int Pass, int Fail) DockPushSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-34} {detail}");
        }

        float left = (_screen.MinX + _screen.MaxX - ExpandedWidthForTest) * 0.5f;
        void ResetExpanded()
        {
            SetHideEnabledForTest(false);
            SetManualPeekForTest(false);
            SetAnchorForTest(new Vector2(left, _screen.MaxY - Tokens.BarHeight));
            SetExpandForTest(1f);
            ForcePeekForTest(1f);
            PrepareFrame();
        }

        void DragCell(float over, bool touch, uint id)
        {
            var cell = CellRectForTest(1);
            float x = (cell.MinX + cell.MaxX) * 0.5f;
            float y = (cell.MinY + cell.MaxY) * 0.5f;
            PointerDown(new UiPointerEvent(x, y, 0.5f, false, false, touch, id));
            PointerMove(new UiPointerEvent(x, y + over, 0.5f, false, false, touch, id));
            PointerUp(new UiPointerEvent(x, y + over, 0.5f, false, false, touch, id));
            PrepareFrame();
        }

        // ---- 开关关着时的“手动收起”锁：不能下一帧被弹回 ----
        SetHideEnabledForTest(false);
        SetAnchorForTest(new Vector2(left, _screen.MaxY - Tokens.BarHeight));
        SetExpandForTest(1f);
        SetManualPeekForTest(true);
        ForcePeekForTest(0f);
        PrepareFrame();
        var manualPeek = QueryBounds();
        Check("开关关：手动收起锁能保持露头",
              manualPeek.MaxY - manualPeek.MinY <= 12f && PeekTabShownForTest,
              $"占用 {manualPeek.MaxX - manualPeek.MinX:F1}×{manualPeek.MaxY - manualPeek.MinY:F1}");
        Check("手动收起锁 = 开", ManualPeekForTest);
        SetManualPeekForTest(false);
        ForcePeekForTest(1f);
        PrepareFrame();
        var manualBack = QueryBounds();
        Check("解除手动锁：恢复完整", manualBack.MaxY - manualBack.MinY > 40f,
              $"占用高 {manualBack.MaxY - manualBack.MinY:F1}");

        // ---- 开关关：零输入模拟一次“拖到底 + 下压” ----
        ResetExpanded();
        DragCell(80f, touch: false, id: 7);
        var pushPeek = QueryBounds();
        Check("下压手势：开关关也能收成露头",
              ManualPeekForTest && pushPeek.MaxY - pushPeek.MinY <= 12f,
              $"占用 {pushPeek.MaxX - pushPeek.MinX:F1}×{pushPeek.MaxY - pushPeek.MinY:F1}，手动锁={ManualPeekForTest}");

        // 指针碰一下露头：手动锁解除，回到展开（动画至少先启动）。
        PointerMove(new UiPointerEvent((pushPeek.MinX + pushPeek.MaxX) * 0.5f,
                                       (pushPeek.MinY + pushPeek.MaxY) * 0.5f,
                                       0.5f, false, false, false, 8));
        PrepareFrame();
        Check("下压收起后碰露头：手动锁解除", !ManualPeekForTest);

        // ---- 下压不够 28：回弹，不收起 ----
        ResetExpanded();
        DragCell(10f, touch: false, id: 9);
        Check("下压不够：回弹、不收",
              !ManualPeekForTest && !PeekTabShownForTest);

        // ---- 开关开：下压同样立即收，但不用手动锁（回到原来的自动隐藏） ----
        SetHideEnabledForTest(true);
        SetAnchorForTest(new Vector2(left, _screen.MaxY - Tokens.BarHeight));
        SetExpandForTest(1f);
        ForcePeekForTest(1f);
        PrepareFrame();
        DragCell(80f, touch: false, id: 10);
        var autoPeek = QueryBounds();
        Check("开关开：下压立即收，不依赖手动锁",
              autoPeek.MaxY - autoPeek.MinY <= 12f && !ManualPeekForTest,
              $"占用 {autoPeek.MaxX - autoPeek.MinX:F1}×{autoPeek.MaxY - autoPeek.MinY:F1}，手动锁={ManualPeekForTest}");

        // ---- 触摸阈值是 32：30 不回弹、34 收起 ----
        ResetExpanded();
        DragCell(30f, touch: true, id: 11);
        Check("触摸下压 30px（不足 32）：不收", !ManualPeekForTest);
        ResetExpanded();
        DragCell(34f, touch: true, id: 12);
        Check("触摸下压 34px（够 32）：收起", ManualPeekForTest);

        // 收尾：别把临时状态留给后续用例。
        SetHideEnabledForTest(false);
        SetManualPeekForTest(false);
        SetExpandForTest(1f);
        ForcePeekForTest(1f);
        SetAnchorForTest(null);
        PrepareFrame();

        return (pass, fail);
    }
}
