// [职责] 触摸手势 E2E。
// [测试] --touchtest / --ppttouchtest

// 本文件由 App.cs 拆出（2026-10-07）：Touch 这一组。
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

    /// <summary>
    /// **触摸手势自检**（8.4.0）：合成触摸注入（可带接触面积、可同时 3 点）走真链路。
    /// 规格见 调研-触摸手势-学校大屏.md；判据是"文档/相机/撤销栈有没有按预期动"，
    /// 不看像素（触摸没有光标，屏幕上看不出对错）。
    /// </summary>
    private void TouchTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 触摸手势自检（合成触摸：单指写 / 双指漫游翻页 / 手掌三指擦 / 长按选 / 选中变换）===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-30}{(ok ? "PASS" : "FAIL")}  {detail}");
        }

        float dpi = DpiScale;
        float cx = _virtualX + _virtualW * 0.5f, cy = _virtualY + _virtualH * 0.5f;

        // ---- ⓪ 手势 / 滚轮独立映射与双指防误触（无窗口直喂，先于合成输入可用性检查）----
        {
            bool savedBoard = BoardOn;
            float savedViewY = ViewOffsetY;
            double savedNow = NowMs;
            string savedPptRoot = PptStore.RootOverride;
            bool savedPptNoShow = PptLaunch.NoShowWindowForTest;
            bool savedRadial = RadialPaletteEnabled;
            Tool savedEraserKind = EraserKindForTest;
            void ApplyPrefs(params (string Key, string Value)[] pairs)
            {
                var prefs = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var kv in pairs) prefs[kv.Key] = kv.Value;
                ApplyTouchGesturePrefs(prefs);
            }

            Doc.Selected.Clear();
            if (PptMode)
            {
                AttachPptSource(new PptFakeSource { Showing = false }, watch: false);
                StepPpt();
            }
            if (BoardOn) SetBoardFromUi(false);
            TouchResetForTest();
            ApplyPrefs();
            var st0 = SnapshotState();
            Check("滚轮 / 双指默认值",
                  st0.WheelPpt == WheelAction.PageFlip && st0.WheelBoard == WheelAction.Scroll
                  && st0.WheelDesktop == WheelAction.Scroll
                  && st0.TwoFingerVerticalAnno == TwoFingerVerticalAction.Scroll
                  && st0.TwoFingerVerticalBoard == TwoFingerVerticalAction.Scroll
                  && st0.TwoFingerHorizontalFlip && st0.TwoFingerRadial
                  && st0.TwoFingerPinch == TwoFingerPinchAction.All
                  && st0.ThreeFingerAction == MultiFingerAction.Erase
                  && st0.FourFingerAction == MultiFingerAction.Off
                  && st0.PalmEraseOn
                  && st0.ThreeFingerEraseOn && st0.LongPressSelectOn,
                  $"ppt={st0.WheelPpt} board={st0.WheelBoard} desk={st0.WheelDesktop} "
                  + $"vAnno={st0.TwoFingerVerticalAnno} vBoard={st0.TwoFingerVerticalBoard} "
                  + $"h={st0.TwoFingerHorizontalFlip} radial={st0.TwoFingerRadial} "
                  + $"pinch={st0.TwoFingerPinch} three={st0.ThreeFingerAction} four={st0.FourFingerAction} "
                  + $"palm={st0.PalmEraseOn} lp={st0.LongPressSelectOn}");

            // 桌面批注全关（含双指捏合关闭）：第二指 Ignore；不升级 Gesture2、不滚画布、不撤第一笔
            ApplyPrefs((TouchGesturePrefs.TwoFingerVerticalAnnoKey, "off"),
                       (TouchGesturePrefs.TwoFingerHorizontalKey, "0"),
                       (TouchGesturePrefs.TwoFingerRadialKey, "0"),
                       (TouchGesturePrefs.TwoFingerPinchKey, "off"));
            TouchResetForTest();
            float camOff0 = ViewOffsetY;
            var vFirst = TouchLiveVerdictForTest(1001, cx - 100, cy);
            var vSecond = TouchLiveVerdictForTest(1002, cx + 100, cy);
            TouchResetForTest();
            TouchSingleDownForTest(1003, cx - 100, cy);
            TouchDirectDownForTest(1004, cx + 100, cy);
            bool stayedWrite = TouchModeForTest == TouchMode.Write;
            TouchDirectMoveForTest(1003, cx - 100, cy - 140);
            TouchDirectMoveForTest(1004, cx + 100, cy - 140);
            bool deskNoScroll = MathF.Abs(ViewOffsetY - camOff0) < 0.01f;
            TouchDirectUpForTest(1003);
            TouchDirectUpForTest(1004);
            TouchResetForTest();
            Check("桌面双指全关：第二指 Ignore、不升级不滚画布",
                  vFirst == TouchVerdict.Write && vSecond == TouchVerdict.Ignore
                  && stayedWrite && deskNoScroll,
                  $"v1={vFirst} v2={vSecond} modeWrite={stayedWrite} camΔ={ViewOffsetY - camOff0:F1}");

            // 桌面批注纵滑设为翻页：无页码 → 不动作、不滚墨迹
            ApplyPrefs((TouchGesturePrefs.TwoFingerVerticalAnnoKey, "page"),
                       (TouchGesturePrefs.TwoFingerHorizontalKey, "0"),
                       (TouchGesturePrefs.TwoFingerRadialKey, "0"));
            TouchResetForTest();
            float camDeskPage = ViewOffsetY;
            TouchDirectDownForTest(1005, cx - 100, cy + 120);
            TouchDirectDownForTest(1006, cx + 100, cy + 120);
            bool deskG2 = TouchModeForTest == TouchMode.Gesture2;
            TouchDirectMoveForTest(1005, cx - 100, cy);
            TouchDirectMoveForTest(1006, cx + 100, cy);
            bool deskPageNoop = deskG2 && _touchDebugAxis == 2
                                && MathF.Abs(ViewOffsetY - camDeskPage) < 0.01f;
            TouchDirectUpForTest(1005);
            TouchDirectUpForTest(1006);
            TouchResetForTest();
            Check("桌面双指纵滑=翻页：无页码不动作、不滚墨迹", deskPageNoop,
                  $"g2={deskG2} axis={_touchDebugAxis} camΔ={ViewOffsetY - camDeskPage:F1}");

            // PPT：双指上滑下一页 / 下滑上一页 / 一次手势只一页；横滑开关独立
            ApplyPrefs((TouchGesturePrefs.TwoFingerVerticalAnnoKey, "page"),
                       (TouchGesturePrefs.TwoFingerHorizontalKey, "0"),
                       (TouchGesturePrefs.TwoFingerRadialKey, "0"));
            PptLaunch.NoShowWindowForTest = true;
            PptStore.RootOverride = Path.Combine(SelfTestTemp.Root, "touch-gesture-ppt");
            SelfTestTemp.TryDelete(PptStore.RootOverride);
            var fakePpt = new PptFakeSource
            {
                Showing = true, Slide = 1, SlideId = 256, Total = 3, Key = "触摸手势映射自检",
            };
            AttachPptSource(fakePpt, watch: false);
            StepPpt();
            bool pptReady = PptMode;
            TouchResetForTest();
            Doc.Selected.Clear();
            int pptNext0 = fakePpt.NextCalls, pptPrev0 = fakePpt.PrevCalls;
            float vTurn = TouchGestures.PageTurnLogical * dpi + 60f;
            TouchDirectDownForTest(2001, cx - 100, cy - 60);
            TouchDirectDownForTest(2002, cx + 100, cy - 60);
            TouchDirectMoveForTest(2001, cx - 100, cy - 60 - vTurn * 0.5f);
            TouchDirectMoveForTest(2002, cx + 100, cy - 60 - vTurn * 0.5f);
            TouchDirectMoveForTest(2001, cx - 100, cy - 60 - vTurn);
            TouchDirectMoveForTest(2002, cx + 100, cy - 60 - vTurn);
            bool pptNext = fakePpt.NextCalls == pptNext0 + 1;
            TouchDirectMoveForTest(2001, cx - 100, cy - 60 - vTurn * 1.8f);
            TouchDirectMoveForTest(2002, cx + 100, cy - 60 - vTurn * 1.8f);
            bool pptOnce = fakePpt.NextCalls == pptNext0 + 1;
            // 翻完页不抬手：抬起一根再点回来，仍是同一个手势，不许判成“写字”
            TouchDirectUpForTest(2001);
            var backVerdict = TouchLiveVerdictForTest(2005, cx - 100, cy);
            TouchDirectUpForTest(2005);
            TouchDirectUpForTest(2002);
            TouchResetForTest();
            Check("PPT 双指翻页后抬一根再点回来：不会当成写字", backVerdict != TouchVerdict.Write,
                  $"判定={backVerdict}");
            TouchDirectDownForTest(2003, cx - 100, cy + 60);
            TouchDirectDownForTest(2004, cx + 100, cy + 60);
            TouchDirectMoveForTest(2003, cx - 100, cy + 60 + vTurn * 0.5f);
            TouchDirectMoveForTest(2004, cx + 100, cy + 60 + vTurn * 0.5f);
            TouchDirectMoveForTest(2003, cx - 100, cy + 60 + vTurn);
            TouchDirectMoveForTest(2004, cx + 100, cy + 60 + vTurn);
            bool pptPrev = fakePpt.PrevCalls == pptPrev0 + 1;
            TouchDirectUpForTest(2003);
            TouchDirectUpForTest(2004);
            TouchResetForTest();
            Check("PPT 双指上滑=下一页 / 下滑=上一页 / 一次一页",
                  pptReady && pptNext && pptOnce && pptPrev,
                  $"ppt={pptReady} next={pptNext} once={pptOnce} prev={pptPrev} "
                  + $"NextCalls={fakePpt.NextCalls} PrevCalls={fakePpt.PrevCalls}");

            // PPT 纵滑关闭：不翻页、不滚画布（横滑保持开启，仍允许升级 Gesture2）
            ApplyPrefs((TouchGesturePrefs.TwoFingerVerticalAnnoKey, "off"),
                       (TouchGesturePrefs.TwoFingerRadialKey, "0"));
            TouchResetForTest();
            float camPptOff0 = ViewOffsetY;
            int nextPptOff = fakePpt.NextCalls, prevPptOff = fakePpt.PrevCalls;
            TouchDirectDownForTest(2051, cx - 100, cy - 60);
            TouchDirectDownForTest(2052, cx + 100, cy - 60);
            TouchDirectMoveForTest(2051, cx - 100, cy - 60 - vTurn * 0.5f);
            TouchDirectMoveForTest(2052, cx + 100, cy - 60 - vTurn * 0.5f);
            TouchDirectMoveForTest(2051, cx - 100, cy - 60 - vTurn);
            TouchDirectMoveForTest(2052, cx + 100, cy - 60 - vTurn);
            bool pptOffNoop = TouchModeForTest == TouchMode.Gesture2 && _touchDebugAxis == 2
                              && MathF.Abs(ViewOffsetY - camPptOff0) < 0.01f
                              && fakePpt.NextCalls == nextPptOff && fakePpt.PrevCalls == prevPptOff;
            TouchDirectUpForTest(2051);
            TouchDirectUpForTest(2052);
            TouchResetForTest();
            Check("PPT 双指纵滑关闭：不翻页不滚画布", pptOffNoop,
                  $"axis={_touchDebugAxis} camΔ={ViewOffsetY - camPptOff0:F1} "
                  + $"Next/Prev={fakePpt.NextCalls}/{fakePpt.PrevCalls}");

            // 横滑：关 = 不翻页；开 = 翻下一页（纵向保持滚动，隔离横滑开关）
            ApplyPrefs((TouchGesturePrefs.TwoFingerHorizontalKey, "0"),
                       (TouchGesturePrefs.TwoFingerRadialKey, "0"));
            TouchResetForTest();
            int hNext0 = fakePpt.NextCalls;
            TouchDirectDownForTest(2101, cx + 120, cy - 80);
            TouchDirectDownForTest(2102, cx + 200, cy - 80);
            TouchDirectMoveForTest(2101, cx - 120, cy - 80);
            TouchDirectMoveForTest(2102, cx - 40, cy - 80);
            bool hOff = fakePpt.NextCalls == hNext0 && _touchDebugAxis == 1;
            TouchDirectUpForTest(2101);
            TouchDirectUpForTest(2102);
            TouchResetForTest();
            ApplyPrefs((TouchGesturePrefs.TwoFingerRadialKey, "0"));
            TouchResetForTest();
            int hNext1 = fakePpt.NextCalls;
            TouchDirectDownForTest(2103, cx + 120, cy - 80);
            TouchDirectDownForTest(2104, cx + 200, cy - 80);
            TouchDirectMoveForTest(2103, cx - 120, cy - 80);
            TouchDirectMoveForTest(2104, cx - 40, cy - 80);
            bool hOn = fakePpt.NextCalls == hNext1 + 1;
            TouchDirectUpForTest(2103);
            TouchDirectUpForTest(2104);
            TouchResetForTest();
            Check("双指横滑开关独立：关=不翻页 / 开=翻下一页", hOff && hOn,
                  $"off={hOff} on={hOn} axis={_touchDebugAxis}");

            // 双指捏合偏好：聚焦里 All / SelectionOnly 保留触摸捏合；Off 连聚焦也关
            {
                TouchResetForTest();
                Doc.Selected.Clear();
                ApplyPrefs((TouchGesturePrefs.TwoFingerPinchKey, "selection"));
                ToggleFocus();
                SettleFrames(80);
                bool focusEntered = FocusActive;
                bool focusSelEligible = DocPinchPanEligible;
                float zf0 = ViewScaleSafe;
                DocPinchZoomFromTouch(zf0, 100f, 150f, cx, cy);
                float zf1 = ViewScaleSafe;
                bool focusSelZoom = focusSelEligible && zf1 > zf0 + 0.1f;

                ApplyPrefs((TouchGesturePrefs.TwoFingerPinchKey, "off"));
                bool focusOffEligible = DocPinchPanEligible;
                float zfOff0 = ViewScaleSafe;
                DocPinchZoomFromTouch(zfOff0, 100f, 150f, cx, cy);
                bool focusOffBlocked = !focusOffEligible
                                       && MathF.Abs(ViewScaleSafe - zfOff0) < 0.001f;

                ApplyPrefs((TouchGesturePrefs.TwoFingerPinchKey, "all"));
                bool focusAllEligible = DocPinchPanEligible;
                float zfAll0 = ViewScaleSafe;
                DocPinchZoomFromTouch(zfAll0, 100f, 150f, cx, cy);
                bool focusAllZoom = focusAllEligible && ViewScaleSafe > zfAll0 + 0.1f;
                if (FocusActive) ExitFocus("自检");
                SettleFrames(80);
                TouchResetForTest();
                ApplyPrefs();
                Check("双指捏合：聚焦里 All/SelectionOnly 保留、Off 关闭",
                      focusEntered && focusSelZoom && focusOffBlocked && focusAllZoom,
                      $"聚焦={focusEntered} sel={focusSelZoom}（{zf0:F2}→{zf1:F2}） "
                      + $"off禁用={focusOffBlocked} all={focusAllZoom}");
            }

            // 退出 PPT，回到桌面批注做呼出盘 / 长按 / 三指开关回归
            fakePpt.Showing = false;
            StepPpt();
            AttachPptSource(null, watch: false);
            PptStore.RootOverride = savedPptRoot;
            PptLaunch.NoShowWindowForTest = savedPptNoShow;
            if (PptMode) { AttachPptSource(new PptFakeSource { Showing = false }, watch: false); StepPpt(); }
            Doc.Selected.Clear();

            double tapNow = NowMs;
            // 呼出盘关：轻点 / 长按都不出盘
            ApplyPrefs((TouchGesturePrefs.TwoFingerRadialKey, "0"),
                       (TouchGesturePrefs.TwoFingerHorizontalKey, "0"));
            TouchResetForTest();
            RadialCancelForTest("回归起手");
            NowMs = tapNow;
            TouchDirectDownForTest(2201, cx - 60, cy);
            TouchDirectDownForTest(2202, cx + 60, cy);
            bool tapG2 = TouchModeForTest == TouchMode.Gesture2;
            TouchDirectUpForTest(2201);
            TouchDirectUpForTest(2202);
            TouchResetForTest();
            bool tapOff = !RadialPaletteActive;
            TouchDirectDownForTest(2203, cx - 60, cy);
            TouchDirectDownForTest(2204, cx + 60, cy);
            NowMs = tapNow + 600;
            TouchTickForTest();
            bool holdOff = TouchModeForTest != TouchMode.Radial && !RadialPaletteActive;
            NowMs = tapNow;
            TouchDirectUpForTest(2203);
            TouchDirectUpForTest(2204);
            TouchResetForTest();
            Check("双指呼出盘关闭：轻点 / 长按都不出盘", tapG2 && tapOff && holdOff,
                  $"g2={tapG2} tapOff={tapOff} holdOff={holdOff}");

            // 呼出盘开：轻点出盘（留在盘上）；长按出盘
            ApplyPrefs();
            TouchResetForTest();
            RadialCancelForTest("回归起手");
            NowMs = tapNow;
            TouchDirectDownForTest(2205, cx - 60, cy);
            TouchDirectDownForTest(2206, cx + 60, cy);
            TouchDirectUpForTest(2205);
            bool tapOn = RadialPaletteActive;
            TouchDirectUpForTest(2206);
            TouchResetForTest();
            RadialCancelForTest("轻点回归收尾");
            TouchDirectDownForTest(2207, cx - 60, cy);
            TouchDirectDownForTest(2208, cx + 60, cy);
            NowMs = tapNow + 600;
            TouchTickForTest();
            bool holdOn = TouchModeForTest == TouchMode.Radial && RadialPaletteActive;
            NowMs = tapNow;
            RadialCancelForTest("长按回归收尾");
            TouchDirectUpForTest(2207);
            TouchDirectUpForTest(2208);
            TouchResetForTest();
            Check("双指呼出盘开启：轻点出盘 / 长按出盘", tapOn && holdOn,
                  $"tapOn={tapOn} holdOn={holdOn}");

            // 单指长按关：长按不进点选 / 框选
            ApplyPrefs((TouchGesturePrefs.LongPressKey, "0"));
            TouchResetForTest();
            NowMs = tapNow;
            TouchSingleDownForTest(2301, cx, cy);
            NowMs = tapNow + 600;
            TouchTickForTest();
            bool longPressOff = TouchModeForTest == TouchMode.Write;
            NowMs = tapNow;
            TouchDirectUpForTest(2301);
            TouchResetForTest();
            Check("单指长按关闭：长按不进入点选 / 框选", longPressOff,
                  $"mode={TouchModeForTest}");

            // 三指滑动关：第三指不再判擦
            ApplyPrefs((TouchGesturePrefs.ThreeFingerEraseKey, "0"));
            TouchResetForTest();
            var er1 = TouchLiveVerdictForTest(2401, cx, cy);
            var er2 = TouchLiveVerdictForTest(2402, cx + 100, cy);
            var er3 = TouchLiveVerdictForTest(2403, cx + 200, cy);
            TouchResetForTest();
            Check("三指滑动关闭：第三指不判擦",
                  er1 == TouchVerdict.Write && er2 == TouchVerdict.Gesture2
                  && er3 == TouchVerdict.Ignore, $"1={er1} 2={er2} 3={er3}");

            // ---- ⓪-1 三指关 + 四指橡皮擦：3 指不擦、4 指开擦且一步撤销 ----
            {
                EraserKindForTest = Tool.Eraser;     // 固定整笔擦，避免受本机像素橡皮偏好影响
                Doc.Clear();
                Doc.ClearHistory();
                Doc.Selected.Clear();
                var sA = new Stroke { Tool = Tool.Pen, Color = new Color4(1f, 0f, 1f, 1f), Width = 30f * dpi };
                for (int i = 0; i <= 10; i++) sA.AddPoint(cx - 100 + i * 20, cy, 0.9f, i);
                Doc.AddStroke(sA);
                Doc.InvalidateAll();
                int undo0 = Doc.UndoDepth;
                ApplyPrefs((TouchGesturePrefs.ThreeFingerKey, "off"),
                           (TouchGesturePrefs.FourFingerKey, "erase"));
                TouchResetForTest();
                TouchSingleDownForTest(3001, cx - 120, cy);
                TouchDirectDownForTest(3002, cx - 40, cy);
                TouchDirectDownForTest(3003, cx + 40, cy);
                bool threeNotErase = TouchModeForTest == TouchMode.Gesture2 && Doc.Strokes.Contains(sA);
                TouchDirectDownForTest(3004, cx + 120, cy);
                bool fourErases = TouchModeForTest == TouchMode.Erase && TouchEraseSessionActive
                                  && !Doc.Strokes.Contains(sA);
                TouchDirectUpForTest(3001);
                TouchDirectUpForTest(3002);
                TouchDirectUpForTest(3003);
                TouchDirectUpForTest(3004);
                bool ended = TouchModeForTest == TouchMode.None && TouchCountForTest == 0;
                bool oneUndo = Doc.UndoDepth == undo0 + 1;
                Doc.Undo();
                bool restored = Doc.Strokes.Contains(sA);
                TouchResetForTest();
                Check("三指关 + 四指橡皮擦：3 指不擦、4 指开擦且一步撤销",
                      threeNotErase && fourErases && ended && oneUndo && restored,
                      $"3指不擦={threeNotErase} 4指擦={fourErases} 收尾={ended} "
                      + $"撤销+1={oneUndo}（{undo0}→{Doc.UndoDepth}） 还原={restored}");
            }

            // ---- ⓪-2 三指和四指都选橡皮擦：3 指开擦、第 4 指无缝并入不断批 ----
            {
                Doc.Clear();
                Doc.ClearHistory();
                Doc.Selected.Clear();
                var sB = new Stroke { Tool = Tool.Pen, Color = new Color4(1f, 0f, 1f, 1f), Width = 30f * dpi };
                for (int i = 0; i <= 10; i++) sB.AddPoint(cx - 100 + i * 20, cy, 0.9f, i);
                Doc.AddStroke(sB);
                Doc.InvalidateAll();
                int undo0 = Doc.UndoDepth;
                ApplyPrefs((TouchGesturePrefs.ThreeFingerKey, "erase"),
                           (TouchGesturePrefs.FourFingerKey, "erase"));
                TouchResetForTest();
                TouchSingleDownForTest(3101, cx - 120, cy);
                TouchDirectDownForTest(3102, cx - 40, cy);
                TouchDirectDownForTest(3103, cx + 40, cy);
                bool threeErases = TouchModeForTest == TouchMode.Erase && TouchEraseSessionActive
                                   && !Doc.Strokes.Contains(sB);
                TouchDirectDownForTest(3104, cx + 120, cy);
                bool fourJoins = TouchModeForTest == TouchMode.Erase && TouchCountForTest == 4
                                 && TouchEraseSessionActive;
                TouchDirectUpForTest(3101);
                TouchDirectUpForTest(3102);
                TouchDirectUpForTest(3103);
                TouchDirectUpForTest(3104);
                bool ended = TouchModeForTest == TouchMode.None && TouchCountForTest == 0;
                bool oneUndo = Doc.UndoDepth == undo0 + 1;
                Doc.Undo();
                bool restored = Doc.Strokes.Contains(sB);
                TouchResetForTest();
                Check("三指/四指都擦：3 指开擦、4 指无缝并入不断批",
                      threeErases && fourJoins && ended && oneUndo && restored,
                      $"3指擦={threeErases} 4指并入={fourJoins} 撤销+1={oneUndo}（{undo0}→{Doc.UndoDepth}）");
            }

            // ---- ⓪-3 三指选框选 + 四指选橡皮擦：150ms 内未移动升级为四指擦 ----
            {
                Doc.Clear();
                Doc.ClearHistory();
                Doc.Selected.Clear();
                var sC = new Stroke { Tool = Tool.Pen, Color = new Color4(1f, 0f, 1f, 1f), Width = 30f * dpi };
                for (int i = 0; i <= 10; i++) sC.AddPoint(cx - 100 + i * 20, cy, 0.9f, i);
                Doc.AddStroke(sC);
                Doc.InvalidateAll();
                ApplyPrefs((TouchGesturePrefs.ThreeFingerKey, "select"),
                           (TouchGesturePrefs.FourFingerKey, "erase"));
                TouchResetForTest();
                TouchSingleDownForTest(3201, cx - 120, cy);
                TouchDirectDownForTest(3202, cx, cy);
                TouchDirectDownForTest(3203, cx + 120, cy);
                bool threeSelected = TouchModeForTest == TouchMode.SelDrag
                                     && TouchMultiFingerSelectForTest;
                TouchDirectDownForTest(3204, cx + 60, cy);
                bool fourUpgradedErase = TouchModeForTest == TouchMode.Erase
                                         && TouchEraseSessionActive
                                         && !TouchMultiFingerSelectForTest
                                         && !Doc.Strokes.Contains(sC);
                TouchDirectUpForTest(3201);
                TouchDirectUpForTest(3202);
                TouchDirectUpForTest(3203);
                TouchDirectUpForTest(3204);
                TouchResetForTest();
                Check("三指选框选 + 四指橡皮擦：第 4 指升级为擦",
                      threeSelected && fourUpgradedErase,
                      $"3指选择={threeSelected} 4指升级擦={fourUpgradedErase} mode={TouchModeForTest}");
            }

            // ---- ⓪-4 四指点选 / 框选：命中对象拖动（最后一指抬起才提交） & 空白拉框出选区 ----
            {
                ApplyPrefs((TouchGesturePrefs.ThreeFingerKey, "off"),
                           (TouchGesturePrefs.FourFingerKey, "select"));
                Doc.Clear();
                Doc.ClearHistory();
                Doc.Selected.Clear();
                var sD = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 30f * dpi };
                for (int i = 0; i <= 10; i++) sD.AddPoint(cx - 100 + i * 20, cy, 0.9f, i);
                Doc.AddStroke(sD);
                Doc.InvalidateAll();
                TouchResetForTest();
                TouchSingleDownForTest(3301, cx - 150, cy);
                TouchDirectDownForTest(3302, cx - 50, cy);
                TouchDirectDownForTest(3303, cx + 50, cy);
                TouchDirectDownForTest(3304, cx + 150, cy);
                bool fourSelectHit = TouchModeForTest == TouchMode.SelDrag
                                     && Doc.Selected.Count == 1 && TouchMultiFingerSelectForTest;
                var beforeD = sD.WorldBounds;
                TouchDirectMoveForTest(3301, cx - 90, cy + 40);
                TouchDirectMoveForTest(3302, cx + 10, cy + 40);
                TouchDirectMoveForTest(3303, cx + 110, cy + 40);
                TouchDirectMoveForTest(3304, cx + 210, cy + 40);
                TouchDirectUpForTest(3301);              // 第一根先抬：不提交
                bool stillDragging = TouchModeForTest == TouchMode.SelDrag
                                     && TouchMultiFingerSelectForTest;
                TouchDirectUpForTest(3302);
                TouchDirectUpForTest(3303);
                TouchDirectUpForTest(3304);
                var afterD = sD.WorldBounds;
                bool dragged = afterD.MinX > beforeD.MinX + 30f
                               && afterD.MinY > beforeD.MinY + 20f;
                TouchResetForTest();

                // 空白拉框：四指起手，中心移动成矩形，最后一指抬起才出选区。
                Doc.Clear();
                Doc.ClearHistory();
                Doc.Selected.Clear();
                var sE = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 30f * dpi };
                for (int i = 0; i <= 8; i++) sE.AddPoint(cx + 20 + i * 20, cy, 0.9f, i);
                Doc.AddStroke(sE);
                Doc.InvalidateAll();
                TouchResetForTest();
                TouchSingleDownForTest(3401, cx - 180, cy - 60);
                TouchDirectDownForTest(3402, cx - 140, cy - 60);
                TouchDirectDownForTest(3403, cx - 100, cy - 60);
                TouchDirectDownForTest(3404, cx - 60, cy - 60);
                bool marqueeStarted = TouchModeForTest == TouchMode.Marquee
                                      && TouchMultiFingerSelectForTest;
                TouchDirectMoveForTest(3401, cx + 60, cy + 60);
                TouchDirectMoveForTest(3402, cx + 100, cy + 60);
                TouchDirectMoveForTest(3403, cx + 140, cy + 60);
                TouchDirectMoveForTest(3404, cx + 180, cy + 60);
                TouchDirectUpForTest(3401);
                bool stillMarquee = TouchModeForTest == TouchMode.Marquee
                                    && Doc.Selected.Count == 0;
                TouchDirectUpForTest(3402);
                TouchDirectUpForTest(3403);
                TouchDirectUpForTest(3404);
                bool marqueeSelected = Doc.Selected.Contains(sE);
                TouchResetForTest();
                Check("四指点选/框选：对象拖动 & 空白拉框（最后一指才提交）",
                      fourSelectHit && stillDragging && dragged && marqueeStarted
                      && stillMarquee && marqueeSelected,
                      $"点选={fourSelectHit} 拖动中不提前提交={stillDragging} 拖了={dragged} "
                      + $"框选={marqueeStarted} 末指前不提交={stillMarquee} 选出={marqueeSelected}");
            }

            // ---- ⓪-5 四指呼出快捷盘 ----
            {
                ApplyPrefs((TouchGesturePrefs.ThreeFingerKey, "off"),
                           (TouchGesturePrefs.FourFingerKey, "radial"));
                bool savedRadialOn = RadialPaletteEnabled;
                RadialPaletteEnabled = true;
                RadialCancelForTest("四指呼出盘起手");
                TouchResetForTest();
                TouchSingleDownForTest(3501, cx - 60, cy);
                TouchDirectDownForTest(3502, cx - 20, cy);
                TouchDirectDownForTest(3503, cx + 20, cy);
                TouchDirectDownForTest(3504, cx + 60, cy);
                bool radialOpened = TouchModeForTest == TouchMode.Radial && RadialPaletteActive;
                TouchDirectUpForTest(3501);
                TouchDirectUpForTest(3502);
                TouchDirectUpForTest(3503);
                TouchDirectUpForTest(3504);
                bool afterUpSticky = TouchModeForTest == TouchMode.None && RadialPaletteActive;
                RadialCancelForTest("四指呼出盘收尾");
                RadialPaletteEnabled = savedRadialOn;
                TouchResetForTest();
                Check("四指呼出快捷盘：落下即开、松手走 Commit",
                      radialOpened && afterUpSticky,
                      $"打开={radialOpened} 松手后留盘={afterUpSticky}");
            }

            // ---- ⓪-6 双指捏合 All / SelectionOnly / Off：画布、对象、聚焦路由 ----
            {
                bool savedPassThrough = PassThrough;
                if (PassThrough) SetPassThroughFromUi(false);
                ApplyPrefs();
                Doc.Selected.Clear();
                TouchResetForTest();
                bool eligAllDesktop = DocPinchPanEligible;
                ApplyPrefs((TouchGesturePrefs.TwoFingerPinchKey, "selection"));
                bool eligSelDesktop = DocPinchPanEligible;
                ApplyPrefs((TouchGesturePrefs.TwoFingerPinchKey, "off"));
                bool eligOffDesktop = DocPinchPanEligible;
                bool desktopModeOk = eligAllDesktop && !eligSelDesktop && !eligOffDesktop;

                // 有选中对象：SelectionOnly 允许对象缩放；Off 不启动对象缩放
                Doc.Clear();
                Doc.ClearHistory();
                Doc.Selected.Clear();
                var sF = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 30f * dpi };
                for (int i = 0; i <= 10; i++) sF.AddPoint(cx - 100 + i * 20, cy, 0.9f, i);
                Doc.AddStroke(sF);
                Doc.InvalidateAll();
                Doc.Selected.Add(sF);
                float w0 = sF.WorldBounds.MaxX - sF.WorldBounds.MinX;
                ApplyPrefs((TouchGesturePrefs.TwoFingerPinchKey, "selection"));
                TouchResetForTest();
                TouchSingleDownForTest(3601, cx - 80, cy);
                TouchDirectDownForTest(3602, cx + 80, cy);
                bool selTransformStart = TouchModeForTest == TouchMode.Gesture2 && SelDragging;
                TouchDirectMoveForTest(3601, cx - 160, cy);
                TouchDirectMoveForTest(3602, cx + 160, cy);
                TouchDirectUpForTest(3601);
                TouchDirectUpForTest(3602);
                float w1 = sF.WorldBounds.MaxX - sF.WorldBounds.MinX;
                bool selScaled = w1 > w0 * 1.5f;
                bool selStillSelected = Doc.Selected.Count > 0;
                Doc.Selected.Clear();
                Doc.Selected.Add(sF);
                float wSel = sF.WorldBounds.MaxX - sF.WorldBounds.MinX;

                ApplyPrefs((TouchGesturePrefs.TwoFingerPinchKey, "off"));
                TouchResetForTest();
                TouchSingleDownForTest(3701, cx - 80, cy);
                TouchDirectDownForTest(3702, cx + 80, cy);
                bool offNoTransformStart = TouchModeForTest == TouchMode.Gesture2 && !SelDragging;
                TouchDirectMoveForTest(3701, cx - 160, cy);
                TouchDirectMoveForTest(3702, cx + 160, cy);
                TouchDirectUpForTest(3701);
                TouchDirectUpForTest(3702);
                float w2 = sF.WorldBounds.MaxX - sF.WorldBounds.MinX;
                bool offNoScale = offNoTransformStart && MathF.Abs(w2 - wSel) < 0.5f;
                Doc.Selected.Clear();
                TouchResetForTest();
                Check("双指捏合：All 允许画布 / SelectionOnly 禁画布留对象 / Off 全关",
                      desktopModeOk && selTransformStart && selScaled && selStillSelected && offNoScale,
                      $"桌面 all={eligAllDesktop} sel={eligSelDesktop} off={eligOffDesktop} "
                      + $"对象缩放起手={selTransformStart} 放大={selScaled}（{w0:F0}→{w1:F0}） "
                      + $"Off不缩放={offNoScale}（{wSel:F0}→{w2:F0}）");
                if (savedPassThrough && !PassThrough) SetPassThroughFromUi(true);
            }

            // ---- ⓪-7 手掌大面积擦开关 ----
            {
                ApplyPrefs((TouchGesturePrefs.PalmEraseKey, "0"));
                var palmOff = SnapshotState();
                bool offOk = !palmOff.PalmEraseOn && !TouchPalmEraseForTest;
                ApplyPrefs((TouchGesturePrefs.PalmEraseKey, "1"));
                var palmOn = SnapshotState();
                bool onOk = palmOn.PalmEraseOn && TouchPalmEraseForTest;
                ApplyPrefs();
                Check("手掌大面积擦开关：关闭/开启同步到引擎", offOk && onOk,
                      $"off={offOk} on={onOk}");
                EraserKindForTest = savedEraserKind;
            }

            // 白板双指上滑 = 整页翻页
            ApplyPrefs((TouchGesturePrefs.TwoFingerVerticalBoardKey, "page"),
                       (TouchGesturePrefs.TwoFingerHorizontalKey, "0"),
                       (TouchGesturePrefs.TwoFingerRadialKey, "0"));
            if (!BoardOn) SetBoardFromUi(true);
            SettleFrames(120);
            ViewOffsetY = 0f;
            ClampViewOffset();
            Doc.InvalidateAll();
            SettleFrames(60);
            TouchResetForTest();
            int boardScreen0 = ScreenIndex;
            TouchDirectDownForTest(2501, cx - 100, cy - vTurn * 0.5f);
            TouchDirectDownForTest(2502, cx + 100, cy - vTurn * 0.5f);
            TouchDirectMoveForTest(2501, cx - 100, cy - vTurn * 0.5f - vTurn * 0.5f);
            TouchDirectMoveForTest(2502, cx + 100, cy - vTurn * 0.5f - vTurn * 0.5f);
            TouchDirectMoveForTest(2501, cx - 100, cy - vTurn * 0.5f - vTurn);
            TouchDirectMoveForTest(2502, cx + 100, cy - vTurn * 0.5f - vTurn);
            TouchDirectUpForTest(2501);
            TouchDirectUpForTest(2502);
            TouchResetForTest();
            SettleFrames(450);
            Check("白板双指上滑：整页翻页",
                  ScreenIndex == boardScreen0 + 1,
                  $"屏号 {boardScreen0} → {ScreenIndex}");
            if (savedBoard) SetBoardFromUi(true); else SetBoardFromUi(false);
            ViewOffsetY = savedViewY;
            ClampViewOffset();
            Doc.InvalidateAll();
            SettleFrames(120);

            // 收尾：恢复全部默认与引擎环境，避免影响后续合成输入用例
            ApplyPrefs();
            RadialPaletteEnabled = savedRadial;
            NowMs = savedNow;
            Doc.Selected.Clear();
            TouchResetForTest();
            if (fail > 0) ExitCode = 1;
        }

        if (SkipIfNoSyntheticInput("触摸手势（需要合成触摸/鼠标）")) { _quit = true; return; }
        if (!EnsureSyntheticTouch())
        {
            Console.WriteLine("  SKIP: 拿不到合成触摸设备（CreateSyntheticPointerDevice(PT_TOUCH) 失败）");
            _quit = true; return;
        }

        Doc.Clear();
        Doc.ClearHistory();
        Tool = Tool.Pen;
        SettleFrames(200);

        void TouchWrite(float x0, float y0, float x1, float y1, float size = 24f)
        {
            SendTouchesSized(true, (x0, y0, size));
            SettleFrames(30);
            for (int i = 1; i <= 4; i++)
                SendTouchesSized(true, (x0 + (x1 - x0) * i / 4f, y0 + (y1 - y0) * i / 4f, size));
            SettleFrames(30);
            SendTouchesSized(false, (x1, y1, size));
            SettleFrames(80);
        }

        // 多指落下**要一个一个来**：系统对"一次注入里出现两个新触点"只认第一个
        //（实测：同一批塞两个新触点 → 只收到 1 根手指；分两次注入就对了）。
        // 真实手指也是先后落下的，30ms 间隔在**两指 300ms**的升级窗口里。
        void Touch2Down(float x1, float y1, float x2, float y2, float size = 24f)
        {
            SendTouchesSized(true, (x1, y1, size));
            SettleFrames(30);
            SendTouchesSized(true, (x1, y1, size), (x2, y2, size));
            SettleFrames(30);
        }
        void Touch2Move(float x1, float y1, float x2, float y2, float size = 24f)
            => SendTouchesSized(true, (x1, y1, size), (x2, y2, size));
        void Touch2Up(float x1, float y1, float x2, float y2, float size = 24f)
            => SendTouchesSized(false, (x1, y1, size), (x2, y2, size));
        void Touch3Down(float x1, float y1, float x2, float y2, float x3, float y3, float size = 24f)
        {
            SendTouchesSized(true, (x1, y1, size));
            SettleFrames(30);
            SendTouchesSized(true, (x1, y1, size), (x2, y2, size));
            SettleFrames(30);
            SendTouchesSized(true, (x1, y1, size), (x2, y2, size), (x3, y3, size));
            SettleFrames(30);
        }

        // ---- ① 不报面积的屏：单指一律当"写"（不误擦）----
        {
            int before = Doc.Strokes.Count;
            TouchWrite(cx - 120, cy, cx + 120, cy, size: 0f);
            Check("不报面积：单指 = 写字（不误判成手掌擦）",
                  Doc.Strokes.Count == before + 1 && Doc.Strokes[^1].Points.Count >= 3,
                  $"笔画 {before} → {Doc.Strokes.Count}，点数 {Doc.Strokes[^1].Points.Count}");
        }

        // ---- ② 双指纵滑 = 漫游：相机动、墨迹坐标一个没变 ----
        // 方向：**手指往上滑**（内容上移、相机偏移变负）——从顶往下滑会被正确夹住，
        // 那是产品行为而不是 bug（旧用例方向反了，2026-10-05 修）。
        {
            float cam0 = ViewOffsetY;
            var p0 = Doc.Strokes[^1].Points[0];
            SendTouchesSized(true, (cx - 260, cy - 60, 24f), (cx - 60, cy - 60, 24f));
            SettleFrames(40);
            Console.WriteLine($"      [探针] 两指按下后：模式 = {TouchModeForTest}，触点 = {TouchCountForTest}，相机 = {ViewOffsetY:F0}");
            SendTouchesSized(true, (cx - 260, cy - 110, 24f), (cx - 60, cy - 110, 24f));
            SettleFrames(40);
            Console.WriteLine($"      [探针] 滑了 50px：模式 = {TouchModeForTest}，相机 = {ViewOffsetY:F0}，轴 = {_touchDebugAxis}");
            SettleFrames(40);
            SendTouchesSized(true, (cx - 260, cy - 200, 24f), (cx - 60, cy - 200, 24f));
            SettleFrames(120);
            SendTouchesSized(false, (cx - 260, cy - 200, 24f), (cx - 60, cy - 200, 24f));
            SettleFrames(120);
            var p1 = Doc.Strokes[^1].Points[0];
            Check("双指纵滑 = 漫游（相机动、墨迹坐标一个没变）",
                  MathF.Abs(ViewOffsetY - cam0) > 60f && MathF.Abs(p1.X - p0.X) < 0.01f && MathF.Abs(p1.Y - p0.Y) < 0.01f,
                  $"相机 {cam0:F0} → {ViewOffsetY:F0}；首点 ({p0.X:F0},{p0.Y:F0}) → ({p1.X:F0},{p1.Y:F0})");

            // 松手后再跑一段：浏览器式惯性（2026-10-28）。
            float camRelease = ViewOffsetY;
            bool flingStarted = TouchFlingActiveForTest;
            SettleFrames(240);
            Check("双指纵滑松手后有惯性（还会继续走）",
                  flingStarted && MathF.Abs(ViewOffsetY - camRelease) > 12f,
                  $"松手时 {camRelease:F0}（惯性 {flingStarted}）→ {ViewOffsetY:F0}");
            StopTouchFlingForTest();
        }

        // ---- ③ 桌面批注禁双指横滑翻页（不调 FlipPage、不误判成捏合）----
        {
            TouchResetForTest();
            int idx0 = ScreenIndex;
            float scale0 = ViewScale;
            Touch2Down(cx + 300, cy - 200, cx + 300, cy - 60);
            for (int i = 1; i <= 4; i++)
            {
                Touch2Move(cx + 300 - i * 60, cy - 200, cx + 300 - i * 60, cy - 60);
                SettleFrames(30);
            }
            SettleFrames(80);
            bool pinchDesktop = TouchDocPinchForTest;
            Touch2Up(cx - 60, cy - 200, cx - 60, cy - 60);
            SettleFrames(200);
            Check("桌面批注：双指横滑不翻页（不误判捏合）",
                  ScreenIndex == idx0 && MathF.Abs(ViewScale - scale0) < 1e-3f && !pinchDesktop,
                  $"屏号 {idx0} → {ScreenIndex}，倍率 {scale0:F2} → {ViewScale:F2}，捏合 = {pinchDesktop}");
        }

        // ---- ③b 白板双指横滑 = 翻页（一次手势只翻一页）----
        {
            TouchResetForTest();
            SetBoardFromUi(true);
            SettleFrames(120);
            int idx0 = ScreenIndex;
            float cam0 = ViewOffsetY;
            // 方向：**往左滑 = 下一页**（和产品一致；旧用例向右滑，翻的是上一页）。
            Touch2Down(cx + 300, cy - 200, cx + 300, cy - 60);
            for (int i = 1; i <= 4; i++)
            {
                Touch2Move(cx + 300 - i * 60, cy - 200, cx + 300 - i * 60, cy - 60);
                SettleFrames(30);
            }
            SettleFrames(80);
            Touch2Move(cx - 200, cy - 200, cx - 200, cy - 60);   // 继续滑：不该翻第二页
            SettleFrames(80);
            Touch2Up(cx - 200, cy - 200, cx - 200, cy - 60);
            SettleFrames(300);
            Check("白板：双指横滑 = 翻一页（一次手势只翻一页）",
                  ScreenIndex == idx0 + 1 && MathF.Abs(ViewOffsetY - cam0) > 100f,
                  $"屏号 {idx0} → {ScreenIndex}（期望 +1），相机 {cam0:F0} → {ViewOffsetY:F0}");
            SetBoardFromUi(false);
            TouchResetForTest();
            // 回第一屏，别把后面的用例带跑
            ViewOffsetY = 0f;
            ClampViewOffset();
            SettleFrames(80);
        }

        // ---- ④ 写字中途晚到的掌根（>300ms）= 忽略 ----
        {
            int before = Doc.Strokes.Count;
            SendTouchesSized(true, (cx - 300, cy + 80, 24f));
            SettleFrames(400);              // 超过两指可升级的 300ms
            SendTouchesSized(true, (cx - 300, cy + 80, 24f), (cx - 100, cy + 80, 200f));   // 手掌晚到
            SettleFrames(80);
            SendTouchesSized(true, (cx - 260, cy + 80, 24f), (cx - 100, cy + 80, 200f));
            SettleFrames(80);
            SendTouchesSized(false, (cx - 260, cy + 80, 24f), (cx - 100, cy + 80, 200f));
            SettleFrames(120);
            Check("写字中途来的手掌（>300ms）= 忽略（不抢笔、不误擦）",
                  Doc.Strokes.Count == before + 1 && TouchModeForTest == TouchMode.None,
                  $"笔画 {before} → {Doc.Strokes.Count}，模式 {TouchModeForTest}");
        }

        // ---- ④b 第一指已经画出去，第二指仍能升级（真机日志的主场景）----
        {
            int before = Doc.Strokes.Count;
            float cam0 = ViewOffsetY;
            SendTouchesSized(true, (cx + 320, cy + 120, 24f));
            SettleFrames(30);
            SendTouchesSized(true, (cx + 290, cy + 120, 24f));      // 第一指先走 30px
            SettleFrames(20);
            SendTouchesSized(true, (cx + 290, cy + 120, 24f), (cx + 90, cy + 120, 24f)); // 第二指 ~50ms
            SettleFrames(60);
            SendTouchesSized(true, (cx + 230, cy + 120, 24f), (cx + 30, cy + 120, 24f));
            SettleFrames(60);
            SendTouchesSized(false, (cx + 230, cy + 120, 24f), (cx + 30, cy + 120, 24f));
            SettleFrames(120);
            Check("第一指已移动，第二指仍能升级为手势（不落墨）",
                  Doc.Strokes.Count == before,
                  $"笔画 {before} → {Doc.Strokes.Count}，模式 {TouchModeForTest}，相机 {cam0:F0} → {ViewOffsetY:F0}");
            TouchResetForTest();
            ZoomTestResetCamera();
            SettleFrames(80);
        }

        // ---- ④c 第二指 250ms 晚到、第一笔还短 → 仍升级（旧规则会 Ignore）----
        {
            int before = Doc.Strokes.Count;
            SendTouchesSized(true, (cx - 320, cy + 180, 24f));
            SettleFrames(250);
            SendTouchesSized(true, (cx - 320, cy + 180, 24f), (cx - 120, cy + 180, 24f));
            SettleFrames(60);
            SendTouchesSized(true, (cx - 260, cy + 180, 24f), (cx - 60, cy + 180, 24f));
            SettleFrames(60);
            SendTouchesSized(false, (cx - 260, cy + 180, 24f), (cx - 60, cy + 180, 24f));
            SettleFrames(120);
            Check("第二指 250ms 晚到、第一笔还短 → 仍升级为手势",
                  Doc.Strokes.Count == before,
                  $"笔画 {before} → {Doc.Strokes.Count}，模式 {TouchModeForTest}");
            TouchResetForTest();
            ZoomTestResetCamera();
            SettleFrames(80);
        }

        // ---- ⑤ 快速两指 = 手势：刚起头那一小笔被撤掉 ----
        {
            int before = Doc.Strokes.Count;
            int undo0 = Doc.UndoDepth;
            SendTouchesSized(true, (cx + 260, cy - 180, 24f));
            SendTouchesSized(true, (cx + 260, cy - 180, 24f), (cx + 400, cy - 180, 24f));   // 150ms 内第二指（第一指原地不动）
            SettleFrames(40);
            SendTouchesSized(true, (cx + 200, cy - 120, 24f), (cx + 400, cy - 120, 24f));
            SettleFrames(60);
            SendTouchesSized(false, (cx + 200, cy - 120, 24f), (cx + 400, cy - 120, 24f));
            SettleFrames(120);
            Check("快速两指 = 手势：刚起头那一小笔被撤掉（0 笔、撤销栈不涨）",
                  Doc.Strokes.Count == before && Doc.UndoDepth == undo0,
                  $"笔画 {before} → {Doc.Strokes.Count}，撤销深度 {undo0} → {Doc.UndoDepth}");
            TouchResetForTest();
            ZoomTestResetCamera();
            SettleFrames(80);
        }

        // ---- ⑥ 角色判定表（**面积不参与**）：1 指写 / 2 指手势 / ≥3 指擦 ----
        // 走"直接喂判定"的口子（`TouchClassifyForTest`）：合成触摸的 `rcContact` 系统不认，
        // 而判定本来也只看"触点数 + 干净开始"。
        {
            TouchResetForTest();
            var v1 = TouchClassifyForTest(1, cx, cy, 24f);
            TouchResetForTest();
            var v2a = TouchClassifyForTest(1, cx, cy, 24f);
            var v2b = TouchClassifyForTest(2, cx + 200, cy, 24f);
            TouchResetForTest();
            var v3a = TouchClassifyForTest(1, cx, cy, 24f);
            var v3b = TouchClassifyForTest(2, cx + 150, cy, 24f);
            var v3c = TouchClassifyForTest(3, cx + 300, cy, 24f);
            TouchResetForTest();
            Check("角色判定：1 指 = 写、2 指 = 手势、≥3 指 = 擦（面积不参与）",
                  v1 == TouchVerdict.Write && v2a == TouchVerdict.Write && v2b == TouchVerdict.Gesture2
                  && v3a == TouchVerdict.Write && v3b == TouchVerdict.Gesture2 && v3c == TouchVerdict.Erase,
                  $"1 指 {v1}，2 指 {v2b}，3 指 {v3c}");
        }

        // ---- ⑦ 三指一起落下 = 擦（不依赖面积；鼠标那把橡皮：整笔擦；落点 = 三指中心）----
        {
            EraserKindForTest = Tool.Eraser;     // 固定种类，免得受本机偏好影响
            Doc.Clear();
            Doc.ClearHistory();
            var s = new Stroke { Tool = Tool.Pen, Color = new Color4(1f, 0f, 1f, 1f), Width = 30f * dpi };
            for (int i = 0; i <= 20; i++) s.AddPoint(cx - 200 + i * 20, cy, 0.9f, i);
            Doc.AddStroke(s);
            Doc.InvalidateAll();
            SettleFrames(150);

            Touch3Down(cx - 300, cy - 10, cx - 180, cy - 10, cx - 60, cy - 10);
            SendTouchesSized(true, (cx - 60, cy - 10, 24f), (cx + 60, cy - 10, 24f), (cx + 180, cy - 10, 24f));
            SettleFrames(150);
            SendTouchesSized(false, (cx - 60, cy - 10, 24f), (cx + 60, cy - 10, 24f), (cx + 180, cy - 10, 24f));
            SettleFrames(200);
            Check("三指一起落下 = 擦（包围盒扫过，整条被擦掉）",
                  Doc.Strokes.Count == 0, $"笔画 {Doc.Strokes.Count}（期望 0）");
            Doc.Undo();
            SettleFrames(150);
        }

        // ---- ⑧ 长按 0.5 秒 = 进入选择（长按在对象上 = 点选它）----
        {
            TouchResetForTest();
            Doc.Clear();
            Doc.ClearHistory();
            var s = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 30f * dpi };
            for (int i = 0; i <= 20; i++) s.AddPoint(cx - 200 + i * 20, cy, 0.9f, i);
            Doc.AddStroke(s);
            Doc.InvalidateAll();
            SettleFrames(150);

            SendTouchesSized(true, (cx, cy, 24f));
            // 长按要按住 500ms；**合成触点久不"喂"会被系统自动抬起**（实测 ~0.5s），
            // 一抬手就把 SelDrag 清回 None（后面的拖动当场变成写字）。
            // 所以按住期间每 100ms 原地补一针（0 位移，不影响"从头到尾没画出去"那条判据）。
            for (int k = 0; k < 8; k++) { SettleFrames(100); SendTouchesSized(true, (cx, cy, 24f)); }
            Check("长按 0.5 秒 = 进入选择（对象上 = 点选）",
                  Doc.Selected.Count == 1 && TouchModeForTest == TouchMode.SelDrag,
                  $"选中 {Doc.Selected.Count}，模式 {TouchModeForTest}，"
                  + $"拖动中 = {SelDragging}，丢了捕获 {_cntCaptureLost} 次");

            // 选中后：单指拖 = 移动（一步撤销）
            var before = s.WorldBounds;
            SendTouchesSized(true, (cx + 60, cy + 40, 24f));
            SettleFrames(60);
            SendTouchesSized(true, (cx + 160, cy + 120, 24f));
            SettleFrames(60);
            SendTouchesSized(false, (cx + 160, cy + 120, 24f));
            SettleFrames(200);
            var after = s.WorldBounds;
            Check("选中后单指拖 = 移动（位置变了、一步撤销）",
                  MathF.Abs(after.MinX - before.MinX) > 40f && MathF.Abs(after.MinY - before.MinY) > 20f,
                  $"({before.MinX:F0},{before.MinY:F0}) → ({after.MinX:F0},{after.MinY:F0})");
            Doc.Undo();
            SettleFrames(150);
            var back = s.WorldBounds;
            Check("移动 = 一步撤销（撤销回原位）",
                  MathF.Abs(back.MinX - before.MinX) < 2f && MathF.Abs(back.MinY - before.MinY) < 2f,
                  $"({back.MinX:F0},{back.MinY:F0}) vs ({before.MinX:F0},{before.MinY:F0})");
        }

        // ---- ⑨ 选中后：双指 = **只缩放**（不含平移、不含旋转；旋转走拖手柄，见 ⑲）----
        {
            Doc.Selected.Clear();
            Doc.Selected.Add(Doc.Strokes[^1]);
            SettleFrames(80);
            var before = Doc.Strokes[^1].WorldBounds;
            float w0 = before.MaxX - before.MinX;
            float cxm = (before.MinX + before.MaxX) * 0.5f, cym = (before.MinY + before.MaxY) * 0.5f;

            // 两指从 200px 宽张到 400px（放大一倍）；两指中点**故意整体右移 100px**——
            // 平移已经和缩放分开，中点移动不该带走对象。**旋转已不在双指里**（走旋转手柄）。
            Touch2Down(cxm - 100, cym, cxm + 100, cym);
            Touch2Move(cxm - 100, cym, cxm + 300, cym);
            SettleFrames(80);
            bool rotating = SelRotating;                 // 双指不该产生度数胶囊
            Touch2Up(cxm - 100, cym, cxm + 300, cym);
            SettleFrames(250);
            var after = Doc.Strokes[^1].WorldBounds;
            float w1 = after.MaxX - after.MinX;
            float h1 = after.MaxY - after.MinY;
            float cx1 = (after.MinX + after.MaxX) * 0.5f, cy1 = (after.MinY + after.MaxY) * 0.5f;
            // 原始笔画是**零高度的横线**：只放大不变向 → 宽度翻倍、高度仍然约 0。
            Check("选中后双指 = 只缩放（不旋转、不平移、无度数胶囊）",
                  w1 > w0 * 1.6f && h1 < w0 * 0.2f && !rotating
                  && MathF.Abs(cx1 - cxm) < 6f && MathF.Abs(cy1 - cym) < 6f,
                  $"宽 {w0:F0} → {w1:F0}，高 {h1:F0}，中心 ({cxm:F0},{cym:F0}) → ({cx1:F0},{cy1:F0})，旋转中 = {rotating}");
            Doc.Undo();
            SettleFrames(150);
            var back = Doc.Strokes[^1].WorldBounds;
            Check("选中变换 = 一步撤销（撤销回原尺寸）",
                  MathF.Abs((back.MaxX - back.MinX) - w0) < 4f,
                  $"宽 {back.MaxX - back.MinX:F0} vs {w0:F0}");
        }

        // ---- ⑩ 单指漫游已取消：单指仍然是写字，不再拖动画布 ----
        {
            SetUiPref("touch.roam", "1");            // 旧偏好；2026-10-24 起不再采纳
            LoadTouchPrefs();
            TouchResetForTest();                     // 清掉上一用例可能残留的合成触点
            int before = Doc.Strokes.Count;
            float cam0 = ViewOffsetY;
            SendTouchesSized(true, (cx - 100, cy - 100, 24f));
            SettleFrames(40);
            SendTouchesSized(true, (cx - 100, cy - 180, 24f));
            SettleFrames(40);
            SendTouchesSized(false, (cx - 100, cy - 180, 24f));
            SettleFrames(150);
            Check("单指漫游已取消：单指只写字、不拖动画布",
                  Doc.Strokes.Count == before + 1 && MathF.Abs(ViewOffsetY - cam0) < 1f,
                  $"笔画 {before} → {Doc.Strokes.Count}，相机 {cam0:F0} → {ViewOffsetY:F0}");
            SetUiPref("touch.roam", null);
            LoadTouchPrefs();
            ViewOffsetY = 0f;
            ClampViewOffset();
            SettleFrames(80);
        }

        // ---- ⑪ 收场干净：全抬起后状态复位，接着单指还能写 ----
        {
            TouchWrite(cx - 260, cy + 200, cx - 60, cy + 200);
            Check("收场干净：全抬起后模式复位，接着单指还能写",
                  TouchModeForTest == TouchMode.None && TouchCountForTest == 0 && Doc.Strokes.Count > 0,
                  $"模式 {TouchModeForTest}，触点 {TouchCountForTest}，笔画 {Doc.Strokes.Count}");
        }

        // ---- ⑫ 总开关关掉：只剩单指书写（内核开关还在；设置里那一行 2026-10-09 晚已撤，
        //          这里直接调内核开关验行为）----
        {
            SetTouchGesturesFromUi(false);
            TouchResetForTest();
            int before = Doc.Strokes.Count;
            // 双指一起落：不许进手势（也不许擦）——第一根手指仍照常写，第二根被忽略
            SendTouchesSized(true, (cx - 120, cy + 240, 24f), (cx + 120, cy + 240, 24f));
            SettleFrames(120);
            bool modeOK = TouchModeForTest == TouchMode.Write;   // 还在"单指写"，不是 Gesture2 / Erase
            string modeAtTwin = TouchModeForTest.ToString();     // 提示文案用按下那一刻的读数
            SendTouchesSized(true, (cx - 120, cy + 280, 24f), (cx + 120, cy + 280, 24f));
            SettleFrames(80);
            SendTouchesSized(false, (cx - 120, cy + 280, 24f), (cx + 120, cy + 280, 24f));
            SettleFrames(150);
            int mid = Doc.Strokes.Count;                          // 只多了第一根手指写的那一笔
            TouchWrite(cx - 200, cy + 320, cx - 60, cy + 320);    // 单指照样写
            Check("总开关关掉：双指不进手势、单指照样写（保险丝）",
                  modeOK && mid == before + 1 && Doc.Strokes.Count == mid + 1,
                  $"双指时模式 {modeAtTwin}（应 Write——还在写），笔画 {before} → {mid} → {Doc.Strokes.Count}");

            // 单指档下三指也不能变成橡皮（它应当继续按单指书写处理）。
            var protectedLine = new Stroke { Tool = Tool.Pen, Color = new Color4(1f, 0f, 1f, 1f), Width = 30f * dpi };
            for (int i = 0; i <= 16; i++) protectedLine.AddPoint(cx - 160 + i * 20, cy + 400, 0.9f, i);
            Doc.AddStroke(protectedLine);
            Doc.InvalidateAll();
            SettleFrames(100);
            Touch3Down(cx - 120, cy + 400, cx, cy + 400, cx + 120, cy + 400);
            SettleFrames(100);
            Check("单指模式：三指不启动橡皮",
                  Doc.Strokes.Contains(protectedLine),
                  $"三指后目标还在 = {Doc.Strokes.Contains(protectedLine)}");
            SendTouchesSized(false, (cx - 120, cy + 400, 24f),
                             (cx, cy + 400, 24f), (cx + 120, cy + 400, 24f));
            SettleFrames(100);
            SetTouchGesturesFromUi(true);
            TouchResetForTest();
        }

        // ---- ⑬ 两指长按 = 呼出盘；划向右松手 = 红笔 ----
        {
            static bool SameC(Color4 a, Color4 b) =>
                MathF.Abs(a.R - b.R) < 0.02f && MathF.Abs(a.G - b.G) < 0.02f && MathF.Abs(a.B - b.B) < 0.02f;
            TouchResetForTest();
            RadialCancelForTest("用例起手");
            Tool = Tool.Pen;
            var red = InkPalette.PenBand[1].Color;
            float by = cy + 420;                        // 挑一块空处（别和上面的用例重叠）
            SendTouchesSized(true, (cx - 60, by, 24f), (cx + 60, by, 24f));
            // 长按要 500ms；合成触点久不喂会被系统自动抬起——每 100ms 原地补一针。
            for (int k = 0; k < 8; k++) { SettleFrames(100); SendTouchesSized(true, (cx - 60, by, 24f), (cx + 60, by, 24f)); }
            bool opened = RadialPaletteActive;
            // 划向正北（北 = 红笔）：两指一起上移两段，再松开
            SendTouchesSized(true, (cx - 60, by - 60, 24f), (cx + 60, by - 60, 24f));
            SettleFrames(60);
            SendTouchesSized(true, (cx - 60, by - 150, 24f), (cx + 60, by - 150, 24f));
            SettleFrames(60);
            SendTouchesSized(false, (cx - 60, by - 150, 24f), (cx + 60, by - 150, 24f));
            SettleFrames(150);
            Check("两指长按 = 呼出盘；划向正北松手 = 红笔",
                  opened && !RadialPaletteActive && Tool == Tool.Pen && SameC(CurrentColor, red),
                  $"opened={opened}，active={RadialPaletteActive}，色=({CurrentColor.R:F2},{CurrentColor.G:F2},{CurrentColor.B:F2})");
        }

        // ---- ⑭ 两指轻点 = 呼出盘（留在盘上）；点东南扇区 = 蓝笔并关闭 ----
        {
            static bool SameC(Color4 a, Color4 b) =>
                MathF.Abs(a.R - b.R) < 0.02f && MathF.Abs(a.G - b.G) < 0.02f && MathF.Abs(a.B - b.B) < 0.02f;
            TouchResetForTest();
            RadialCancelForTest("用例起手");
            Tool = Tool.Pen;
            Host.Commands.SetColor(InkPalette.PenBand[1].Color);   // 红；下一色 = 蓝
            var blue = InkPalette.PenBand[2].Color;
            float by = cy + 420;
            SendTouchesSized(true, (cx - 60, by, 24f), (cx + 60, by, 24f));
            SettleFrames(60);
            SendTouchesSized(false, (cx - 60, by, 24f), (cx + 60, by, 24f));
            SettleFrames(150);
            bool opened = RadialPaletteActive;           // 轻点 = 留在盘上等点选
            SettleFrames(150);                           // 出盘延迟 120ms 之后再点
            // 点"正东"扇区（下一色）：径向距离要大于死区、小于半径（96 逻辑 × 2 倍屏 = 192 物理）
            SendTouches(true, (cx + 130, by + 0));
            SettleFrames(120);
            Check("两指轻点 = 呼出盘；点扇区 = 应用并关闭",
                  opened && !RadialPaletteActive && Tool == Tool.Pen && SameC(CurrentColor, blue),
                  $"opened={opened}，active={RadialPaletteActive}，色=({CurrentColor.R:F2},{CurrentColor.G:F2},{CurrentColor.B:F2})");
        }

        // ---- ⑮ 手掌擦：进入共享擦除会话（2026-12-15 统一，与三指擦同一套）----
        {
            TouchResetForTest();
            RadialCancelForTest("用例起手");
            Doc.Clear();
            Doc.ClearHistory();
            Tool = Tool.Pen;
            EraserKindForTest = Tool.PixelEraser;
            float savedW = PixelEraserWidthLogical;
            float savedAspect = PixelEraserAspect;
            var target = new Stroke { Tool = Tool.Pen, Color = new Color4(1f, 0f, 1f, 1f), Width = 30f * dpi };
            for (int i = 0; i <= 10; i++) target.AddPoint(cx - 20 + i * 4, cy, 0.9f, i);
            Doc.AddStroke(target);
            Doc.InvalidateAll();
            SettleFrames(150);
            // 先喂一根正常手指建立基线，避免第一下就因基线=0 的路径不一样。
            TouchWrite(cx - 260, cy - 420, cx - 160, cy - 420, size: 24f);
            int before = Doc.Strokes.Count;

            // 手掌（大触点）落下 = 进入共享擦除会话，不切换 Tool、不改橡皮形状。
            SendTouchesSized(true, (cx, cy, 200f));
            SettleFrames(120);
            bool palmStarted = TouchModeForTest == TouchMode.Erase && TouchEraseSessionActive
                               && Tool == Tool.Pen
                               && MathF.Abs(PixelEraserAspect - savedAspect) < 0.001f
                               && MathF.Abs(PixelEraserWidthLogical - savedW) < 0.001f;
            bool palmErased = !Doc.Strokes.Contains(target);

            // 换成手指加入同一会话：多一个触点仍是 Erase，不重开。
            SendTouchesSized(true, (cx, cy, 200f), (cx + 30, cy, 24f));
            SettleFrames(80);
            bool fingerJoined = TouchModeForTest == TouchMode.Erase && TouchCountForTest == 2;

            // 手掌抬起，剩一根手指——会话继续（关键是别跟着手掌 pointer 一起结束）。
            SendTouchesSized(false, (cx, cy, 200f));
            SettleFrames(100);
            bool fingerContinues = TouchModeForTest == TouchMode.Erase && TouchCountForTest == 1
                                   && TouchEraseSessionActive;

            // 最后一根手指抬起才收尾。
            SendTouchesSized(false, (cx + 30, cy, 24f), (cx + 30, cy, 24f));
            SettleFrames(160);
            bool endedClean = TouchModeForTest == TouchMode.None && TouchCountForTest == 0
                              && !TouchEraseSessionActive && Tool == Tool.Pen;

            Check("手掌擦：大触点进共享擦除会话（工具/橡皮尺寸不变，确实擦除）",
                  palmStarted && palmErased && Doc.Strokes.Count < before + 1
                  && MathF.Abs(PixelEraserAspect - savedAspect) < 0.001f,
                  $"模式={(palmStarted ? "Erase" : TouchModeForTest.ToString())}，擦掉={palmErased}，"
                  + $"Tool={Tool}，高宽比={PixelEraserAspect:F3}（基准 {savedAspect:F3}）");
            Check("手掌擦：换手指继续擦（手掌抬起后剩手指，会话不断）",
                  fingerJoined && fingerContinues && endedClean,
                  $"加手指={fingerJoined}，抬掌剩一指={fingerContinues}，全抬收尾={endedClean}，"
                  + $"触点数={TouchCountForTest}，模式={TouchModeForTest}");
            TouchResetForTest();
        }

        // ---- ⑯ 触摸 + 橡皮工具：落点反馈 = 鼠标同款（按着出现、松手消失）----
        {
            TouchResetForTest();
            Tool = Tool.Eraser;                  // 整笔擦 → 圆环
            SettleFrames(60);
            bool hover = DrawnCursor != ToolCursorShape.None;     // 触摸悬停不该有落点（会留在屏上）
            SendTouchesSized(true, (cx - 320, cy + 360, 24f));
            SettleFrames(60);
            bool ring = DrawnCursor == ToolCursorShape.Ring;
            SendTouchesSized(false, (cx - 320, cy + 360, 24f));
            SettleFrames(80);
            bool gone = DrawnCursor == ToolCursorShape.None;

            Tool = Tool.PixelEraser;             // 面积擦 → 同款矩形
            SettleFrames(60);
            SendTouchesSized(true, (cx - 320, cy + 360, 24f));
            SettleFrames(60);
            bool rect = DrawnCursor == ToolCursorShape.Rect;
            SendTouchesSized(false, (cx - 320, cy + 360, 24f));
            SettleFrames(80);
            bool gone2 = DrawnCursor == ToolCursorShape.None;
            Tool = Tool.Pen;
            TouchResetForTest();

            Check("触摸 + 橡皮工具：落点反馈 = 鼠标同款（按着出现、松手消失）",
                  !hover && ring && gone && rect && gone2,
                  $"悬停有落点 = {hover}，整笔擦圆环 = {ring}，面积擦矩形 = {rect}，松手后无 = {gone}/{gone2}");
        }

        // ---- ⑰ 选中后：双指放在**别处**也能变换（真机反馈的场景）----
        {
            // 场景 1：走真机的路子——长按选中，再在白板空处放两指转 90°
            TouchResetForTest();
            Doc.Clear();
            Doc.ClearHistory();
            var s2 = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 30f * dpi };
            for (int i = 0; i <= 20; i++) s2.AddPoint(cx - 200 + i * 20, cy, 0.9f, i);
            Doc.AddStroke(s2);
            Doc.InvalidateAll();
            Tool = Tool.Pen;
            SettleFrames(150);

            SendTouchesSized(true, (cx, cy, 24f));
            for (int k = 0; k < 8; k++) { SettleFrames(100); SendTouchesSized(true, (cx, cy, 24f)); }
            SendTouchesSized(false, (cx, cy, 24f));
            SettleFrames(150);
            bool selOK = Doc.Selected.Count == 1;

            float w2 = s2.WorldBounds.MaxX - s2.WorldBounds.MinX;
            float fx = cx + 320, fy = cy + 300;
            // 双指放在别处：间隔 200 张开到 300（放大 1.5 倍）——只缩放，不旋转
            Touch2Down(fx, fy - 100, fx, fy + 100);
            Touch2Move(fx - 150, fy, fx + 150, fy);
            SettleFrames(80);
            bool rot2 = SelRotating;                     // 双指不该产生旋转
            Touch2Up(fx - 150, fy, fx + 150, fy);
            SettleFrames(250);
            var after2 = s2.WorldBounds;
            float w2a = after2.MaxX - after2.MinX;
            float c2x = (after2.MinX + after2.MaxX) * 0.5f, c2y = (after2.MinY + after2.MaxY) * 0.5f;
            Check("选中后双指放在别处 = 缩放（真机路径：长按选中；不旋转）",
                  selOK && !rot2 && w2a > w2 * 1.3f
                  && MathF.Abs(c2x - cx) < 6f && MathF.Abs(c2y - cy) < 6f,
                  $"选中 = {selOK}，旋转中 = {rot2}，宽 {w2:F0} → {w2a:F0}，"
                  + $"中心 ({cx:F0},{cy:F0}) → ({c2x:F0},{c2y:F0})");

            // 场景 2：图形工具下按在框外会先"收起选区"（原逻辑）——双指手势要把它救回来
            var s3 = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 30f * dpi };
            for (int i = 0; i <= 20; i++) s3.AddPoint(cx - 200 + i * 20, cy, 0.9f, i);
            Doc.AddStroke(s3);
            Doc.InvalidateAll();
            Doc.Selected.Clear();
            Doc.Selected.Add(s3);
            Tool = Tool.Line;
            SettleFrames(100);
            float w3 = s3.WorldBounds.MaxX - s3.WorldBounds.MinX;
            Touch2Down(fx, fy - 100, fx, fy + 100);
            Touch2Move(fx - 150, fy, fx + 150, fy);
            SettleFrames(80);
            bool rot3 = SelRotating;
            Touch2Up(fx - 150, fy, fx + 150, fy);
            SettleFrames(250);
            var after3 = s3.WorldBounds;
            float w3a = after3.MaxX - after3.MinX;
            Check("图形工具下按下把选区清了 → 双指手势仍能变换（选区救回）",
                  !rot3 && w3a > w3 * 1.3f,
                  $"旋转中 = {rot3}（应 False），宽 {w3:F0} → {w3a:F0}");

            // 场景 3：框选工具下双指放别处——第一根手指起的框要被手势撤掉，不能留着
            var s4 = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 30f * dpi };
            for (int i = 0; i <= 20; i++) s4.AddPoint(cx - 200 + i * 20, cy, 0.9f, i);
            Doc.AddStroke(s4);
            Doc.InvalidateAll();
            Doc.Selected.Clear();
            Doc.Selected.Add(s4);
            Tool = Tool.Marquee;
            SettleFrames(100);
            float w4 = s4.WorldBounds.MaxX - s4.WorldBounds.MinX;
            Touch2Down(fx, fy - 100, fx, fy + 100);
            Touch2Move(fx - 150, fy, fx + 150, fy);
            SettleFrames(80);
            bool rot4 = SelRotating;
            bool mq = MarqueeActive;             // 手势期间不该还挂着框
            Touch2Up(fx - 150, fy, fx + 150, fy);
            SettleFrames(250);
            var after4 = s4.WorldBounds;
            float w4a = after4.MaxX - after4.MinX;
            Check("框选工具下双指放别处 = 缩放（误起的框被撤掉）",
                  !rot4 && !mq && w4a > w4 * 1.3f,
                  $"旋转中 = {rot4}（应 False），框还在 = {mq}，宽 {w4:F0} → {w4a:F0}");
            Tool = Tool.Pen;
            TouchResetForTest();
        }

        // ---- ⑱ 长按选中后：再按住选中的东西拖 = 移动；按框外拖 = 照常写字 ----
        {
            TouchResetForTest();
            Doc.Clear();
            Doc.ClearHistory();
            var s5 = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 30f * dpi };
            for (int i = 0; i <= 20; i++) s5.AddPoint(cx - 200 + i * 20, cy, 0.9f, i);
            Doc.AddStroke(s5);
            Doc.InvalidateAll();
            Tool = Tool.Pen;
            SettleFrames(150);

            // 长按选中（点选）
            SendTouchesSized(true, (cx, cy, 24f));
            for (int k = 0; k < 8; k++) { SettleFrames(100); SendTouchesSized(true, (cx, cy, 24f)); }
            SendTouchesSized(false, (cx, cy, 24f));
            SettleFrames(150);
            bool selOK2 = Doc.Selected.Count == 1;

            // **抬手之后再按住**选中的东西拖 = 移动（不是再画一笔）
            var b5 = s5.WorldBounds;
            int strokes0 = Doc.Strokes.Count;
            SendTouchesSized(true, (cx + 40, cy, 24f));      // 按在框内
            SettleFrames(60);
            SendTouchesSized(true, (cx + 140, cy + 80, 24f));
            SettleFrames(60);
            SendTouchesSized(false, (cx + 140, cy + 80, 24f));
            SettleFrames(200);
            var a5 = s5.WorldBounds;
            Check("长按选中后，再按住选中的东西拖 = 移动（不再落墨、状态不残留）",
                  selOK2 && Doc.Strokes.Count == strokes0 && !SelDragging
                  && MathF.Abs(a5.MinX - b5.MinX) > 60f && MathF.Abs(a5.MinY - b5.MinY) > 40f,
                  $"选中 = {selOK2}，笔画 {strokes0} → {Doc.Strokes.Count}，拖动中 = {SelDragging}，"
                  + $"位置 ({b5.MinX:F0},{b5.MinY:F0}) → ({a5.MinX:F0},{a5.MinY:F0})");

            // 按框外拖 = 照常写字（画笔没有"卡住"）
            int strokes1 = Doc.Strokes.Count;
            SendTouchesSized(true, (cx - 350, cy + 380, 24f));
            SettleFrames(60);
            SendTouchesSized(true, (cx - 250, cy + 420, 24f));
            SettleFrames(60);
            SendTouchesSized(false, (cx - 250, cy + 420, 24f));
            SettleFrames(200);
            bool cleared = Doc.Selected.Count == 0;
            Check("按框外拖 = 照常写字（选区收起、画笔不卡）",
                  Doc.Strokes.Count == strokes1 + 1 && cleared,
                  $"笔画 {strokes1} → {Doc.Strokes.Count}，选区已收 = {cleared}");
            TouchResetForTest();
        }

        // ---- ⑲ 选中后：拖**旋转手柄** = 旋转（触摸走鼠标同一条路，带度数胶囊）----
        {
            TouchResetForTest();
            Doc.Clear();
            Doc.ClearHistory();
            var s6 = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 30f * dpi };
            for (int i = 0; i <= 20; i++) s6.AddPoint(cx - 200 + i * 20, cy, 0.9f, i);
            Doc.AddStroke(s6);
            Doc.InvalidateAll();
            Tool = Tool.Pen;
            SettleFrames(150);

            // 长按选中（点选）
            SendTouchesSized(true, (cx, cy, 24f));
            for (int k = 0; k < 8; k++) { SettleFrames(100); SendTouchesSized(true, (cx, cy, 24f)); }
            SendTouchesSized(false, (cx, cy, 24f));
            SettleFrames(150);
            bool sel6 = Doc.Selected.Count == 1;
            float w6 = s6.WorldBounds.MaxX - s6.WorldBounds.MinX;

            // 旋转手柄的位置：和服务端**同一份算法**（画与命中同源，见 SelectionHandles.CanvasPosition）
            var frame6 = SelectionHandles.FrameOf(Doc.Selected);
            var handle6 = SelectionHandles.CanvasPosition(SelHandle.Rotate, frame6, dpi);
            float radius6 = Vector2.Distance(handle6, new Vector2(cx, cy));
            // 绕选区中心把"正上方"转到"正左方" = 逆时针 90°
            SendTouchesSized(true, (handle6.X, handle6.Y, 24f));
            SettleFrames(60);
            SendTouchesSized(true, (cx - radius6, cy, 24f));
            SettleFrames(80);
            bool rot6 = SelRotating;
            float deg6 = SelRotationDegrees;
            SendTouchesSized(false, (cx - radius6, cy, 24f));
            SettleFrames(250);
            var after6 = s6.WorldBounds;
            Check("拖旋转手柄 = 旋转（触摸同鼠标一条路，带度数）",
                  sel6 && rot6 && MathF.Abs(deg6) > 60f
                  && (after6.MaxY - after6.MinY) > w6 * 0.5f,
                  $"选中 = {sel6}，旋转中 = {rot6}，读数 {deg6:F0}°，"
                  + $"纵向 {(after6.MaxY - after6.MinY):F0}（原横长 {w6:F0}）");
            Doc.Undo();
            SettleFrames(150);
            TouchResetForTest();
        }

        // ---- ⑳ 三指擦 + 面积橡皮 = 动态大小（快扫变大、松手回基准）----
        {
            TouchResetForTest();
            Doc.Selected.Clear();
            EraserKindForTest = Tool.PixelEraser;
            bool savedDyn = DynamicEraserForTest;
            DynamicEraserForTest = true;
            float baseW = PixelEraserHalfWidthPx;
            // 三指落下 → 擦会话（面积擦），落点在 cx-380 一带
            Touch3Down(cx - 420, cy - 200, cx - 380, cy - 200, cx - 340, cy - 200);
            SettleFrames(30);
            // 连续三段快扫（每段质心 200px / 50ms ≈ 4px/ms）：系数一路涨（生长时间常数 220ms）
            SendTouchesSized(true, (cx - 220, cy - 200, 24f), (cx - 180, cy - 200, 24f), (cx - 140, cy - 200, 24f));
            SettleFrames(50);
            SendTouchesSized(true, (cx - 20, cy - 200, 24f), (cx + 20, cy - 200, 24f), (cx + 60, cy - 200, 24f));
            SettleFrames(50);
            SendTouchesSized(true, (cx + 180, cy - 200, 24f), (cx + 220, cy - 200, 24f), (cx + 260, cy - 200, 24f));
            SettleFrames(50);
            bool pixelDragging = PixelEraseDragging;
            float duringW = PixelEraserCursorHalfWidthPx;
            Check("三指擦（面积橡皮）= 动态大小（快扫变大）",
                  pixelDragging && duringW > baseW * 1.25f,
                  $"基准 {baseW:F0} → 拖动中 {duringW:F0}（×{duringW / baseW:F2}），拖动中标志 = {pixelDragging}");

            // **只抬前两根手指**（合成注入按数组序给 id 1..n；抬 1、2 → 剩 3 号还按着）。
            // 会话不能断、动态不能关、尺寸不能冻回基准
            //（2026-10-05 真机反馈："三指会变大，但剩一根手指接着擦时就不变了"）
            SendTouchesSized(false, (cx + 220, cy - 200, 24f), (cx + 260, cy - 200, 24f));
            SettleFrames(60);
            bool stillErase = TouchModeForTest == TouchMode.Erase;
            bool stillDyn = PixelEraseDragging;
            float oneFingerW = PixelEraserCursorHalfWidthPx;
            Check("三指擦中途剩一根手指按着：会话不断、动态大小还在（不再冻住）",
                  stillErase && stillDyn && oneFingerW > baseW * 1.2f,
                  $"模式 = {(stillErase ? "Erase" : "变了")}，动态标志 = {stillDyn}，"
                  + $"剩一指时尺寸 {oneFingerW:F0}（基准 {baseW:F0}，应还在放大档）");

            // 全抬起：动态归位（尺寸回基准）
            SendTouchesSized(false, (cx + 260, cy - 200, 24f), (cx + 260, cy - 200, 24f), (cx + 260, cy - 200, 24f));
            SettleFrames(200);
            bool goneDyn = !PixelEraseDragging;
            float afterW = PixelEraserCursorHalfWidthPx;
            Check("三指擦全抬起：动态归位（尺寸回基准）",
                  goneDyn && MathF.Abs(afterW - baseW) < 0.5f,
                  $"松手后 {afterW:F0}（基准 {baseW:F0}），拖动中标志 {pixelDragging} → {PixelEraseDragging}");
            DynamicEraserForTest = savedDyn;
            EraserKindForTest = Tool.Eraser;
            TouchResetForTest();
        }

        // ---- ㉑ 文档模式（PDF / 图片）：双指捏合缩放 / 100% 翻页 / 200% 平移 / H · 空格 ----
        // 2026-11-16：判据全部落在"数得出来"的量上（倍率、锚点画布坐标、页码、模式）。
        // 文档用假页源（和 --doctest 的 A7 同一套），不依赖 pdfium / 外部素材。
        {
            TouchResetForTest();
            Doc.Selected.Clear();
            Tool = Tool.Pen;
            if (BoardOn) SetBoardFromUi(false);
            DocPageWorker = false;
            DocView.UseWorker = false;
            float halfW = _virtualW * 0.5f;
            DocView.Generator = sp => FakeDocPageBgra(sp.OutW, sp.OutH, 245, 245, 245);
            DocView.Open(new List<DocPages.Spec>
            {
                DocSpec(1400, 1500, "pinch1.png"),
                DocSpec(1400, 1500, "pinch2.png"),
            }, "触摸捏合测试", halfW, 0f, 48f);
            ZoomTestResetCamera();
            SettleFrames(200);

            // ① 捏合 = 缩放：两指**对称**张开（中点不动），锚点画布坐标必须原地不动。
            TouchResetForTest();
            float camX0 = ScreenToCanvasX(cx), camY0 = ScreenToCanvasY(cy);
            Touch2Down(cx - 120, cy, cx + 120, cy);
            SettleFrames(60);
            Console.WriteLine($"      [探针] ① 两指落下：模式 = {TouchModeForTest}，触点 = {TouchCountForTest}，"
                              + $"倍率 = {ViewScale:F2}");
            int step = 0;
            for (int i = 1; i <= 80 && ViewScale < 1.98f; i++)
            {
                step = i;
                Touch2Move(cx - 120 - i * 10, cy, cx + 120 + i * 10, cy);
                SettleFrames(30);
            }
            Touch2Up(cx - 120 - step * 10, cy, cx + 120 + step * 10, cy);
            SettleFrames(250);
            float zoomPinch = ViewScale;
            float camX1 = ScreenToCanvasX(cx), camY1 = ScreenToCanvasY(cy);
            Console.WriteLine($"      [探针] ① 张开 {step} 步：倍率 = {zoomPinch:F2}，"
                              + $"模式 = {TouchModeForTest}，触点 = {TouchCountForTest}");
            Check("文档：双指捏合 = 缩放（锁定后连续放大到 ~200%）",
                  zoomPinch > 1.8f && TouchModeForTest == TouchMode.None,
                  $"倍率 1.00 → {zoomPinch:F2}，条上 {DocZoomPercentText}，模式 {TouchModeForTest}");
            Check("文档：捏合锚点 = 两指中点（画布点不动 ≤2px）",
                  MathF.Abs(camX1 - camX0) <= 2f && MathF.Abs(camY1 - camY0) <= 2f,
                  $"锚点 ({camX0:F1},{camY0:F1}) → ({camX1:F1},{camY1:F1})");

            // 出图（相机 ~200% + 缩放条百分比）：截图 = 屏幕合成结果，自己抓屏。
            string shotNote = "未保存";
            try
            {
                System.IO.Directory.CreateDirectory("reports");
                using var bmp = new System.Drawing.Bitmap((int)_virtualW, (int)_virtualH);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                    g.CopyFromScreen((int)_virtualX, (int)_virtualY, 0, 0, bmp.Size);
                bmp.Save("reports/doc-pinch.png", System.Drawing.Imaging.ImageFormat.Png);
                shotNote = "已保存";
            }
            catch (Exception ex) { Console.WriteLine($"      截图失败（不影响判定）：{ex.Message}"); }
            Console.WriteLine($"      出图：reports/doc-pinch.png（{shotNote}，相机 {ViewScale:F2}）");

            // ② 100%：两指横滑仍然翻页（距离不变 → 不许被认成缩放，也不许走平移）。
            TouchResetForTest();
            ZoomTestResetCamera();
            SettleFrames(150);
            int page0 = BarPageNow;
            Console.WriteLine($"      [探针] ② 起手：模式 = {TouchModeForTest}，触点 = {TouchCountForTest}，"
                              + $"页 = {page0}，倍率 = {ViewScale:F2}");
            Touch2Down(cx + 300, cy - 200, cx + 300, cy - 60);
            SettleFrames(60);
            for (int i = 1; i <= 4; i++)
            {
                Touch2Move(cx + 300 - i * 60, cy - 200, cx + 300 - i * 60, cy - 60);
                SettleFrames(30);
            }
            SettleFrames(80);
            int axis100 = _touchDebugAxis;
            bool pinch100 = TouchDocPinchForTest, pan100 = TouchDocPanForTest;
            Console.WriteLine($"      [探针] ② 滑完：轴 = {axis100}，捏合 = {pinch100}，平移 = {pan100}，"
                              + $"倍率 = {ViewScale:F2}，页 = {BarPageNow}");
            Touch2Up(cx - 60, cy - 200, cx - 60, cy - 60);
            SettleFrames(1300);      // 文档翻页过渡最长 1000ms（DocMemory.FlipMs）
            Check("文档 100%：两指横滑 = 翻页（不是缩放 / 平移）",
                  page0 == 1 && BarPageNow == 2 && axis100 == 1 && !pinch100 && !pan100,
                  $"页 {page0} → {BarPageNow}，轴 = {axis100}，捏合 = {pinch100}，平移 = {pan100}");

            // ③ 200%：两指横滑 = **两轴平移画布**，不再翻页。
            TouchResetForTest();
            ZoomTestResetCamera();
            SetDocZoomFromUi(2f);
            SettleFrames(150);
            int page200 = BarPageNow;
            float offX0 = ViewOffsetX, offY0 = ViewOffsetY;
            Touch2Down(cx + 300, cy - 200, cx + 300, cy - 60);
            SettleFrames(60);
            for (int i = 1; i <= 4; i++)
            {
                Touch2Move(cx + 300 - i * 60, cy - 200 - i * 12, cx + 300 - i * 60, cy - 60 - i * 12);
                SettleFrames(30);
            }
            SettleFrames(80);
            bool pan200 = TouchDocPanForTest;
            bool pinch200 = TouchDocPinchForTest;
            Console.WriteLine($"      [探针] ③ 滑完：平移 = {pan200}，捏合 = {pinch200}，轴 = {_touchDebugAxis}，"
                              + $"倍率 = {ViewScale:F2}，相机 X {ViewOffsetX:F0} / Y {ViewOffsetY:F0}");
            Touch2Up(cx - 60, cy - 200 - 48, cx - 60, cy - 60 - 48);
            SettleFrames(250);
            Check("文档 200%：两指拖动 = 平移画布（两轴，不翻页）",
                  pan200 && BarPageNow == page200
                  && MathF.Abs(ViewOffsetX - offX0) > 40f && MathF.Abs(ViewOffsetY - offY0) > 6f,
                  $"页 {page200} → {BarPageNow}，相机 X {offX0:F0} → {ViewOffsetX:F0}，"
                  + $"Y {offY0:F0} → {ViewOffsetY:F0}，平移分支 = {pan200}");

            // ③b 50% → 100%：从 50% 往上捏合**不许闪 / 不许跳到 300%**（2026-11-16 用户反馈）。
            // 两指对称张开，屏幕距离 240 → ~510px（≈2.1 倍）；判据落在"倍率曲线最高点 + 落点 + 锚点"。
            TouchResetForTest();
            ZoomTestResetCamera();
            SetDocZoomFromUi(0.5f);
            SettleFrames(180);
            float z50 = ViewScale;
            float a50x = ScreenToCanvasX(cx), a50y = ScreenToCanvasY(cy);
            int page50 = BarPageNow;
            float zPeak = z50;
            Console.WriteLine($"      [探针] ③b 50% 起手：倍率 = {z50:F2}，锚点 = ({a50x:F1},{a50y:F1})，页 = {page50}");
            Touch2Down(cx - 120, cy, cx + 120, cy);
            SettleFrames(60);
            int spread = 0;
            string shot50 = "未保存";
            for (int i = 1; i <= 30; i++)
            {
                spread = i;
                Touch2Move(cx - 120 - i * 10, cy, cx + 120 + i * 10, cy);
                SettleFrames(30);
                zPeak = MathF.Max(zPeak, ViewScale);
                if (i == 4)
                {
                    // 50% 往上捏合的**中途**：出图看页面有没有闪 / 百分比有没有乱跳。
                    try
                    {
                        System.IO.Directory.CreateDirectory("reports");
                        using var bmp50 = new System.Drawing.Bitmap((int)_virtualW, (int)_virtualH);
                        using (var g50 = System.Drawing.Graphics.FromImage(bmp50))
                            g50.CopyFromScreen((int)_virtualX, (int)_virtualY, 0, 0, bmp50.Size);
                        bmp50.Save("reports/doc-pinch-50.png", System.Drawing.Imaging.ImageFormat.Png);
                        shot50 = "已保存";
                    }
                    catch (Exception ex) { Console.WriteLine($"      截图失败（不影响判定）：{ex.Message}"); }
                    Console.WriteLine($"      出图：reports/doc-pinch-50.png（{shot50}，捏合中 {ViewScale:F2}）");
                }
                if (ViewScale >= 0.99f) break;
            }
            Touch2Up(cx - 120 - spread * 10, cy, cx + 120 + spread * 10, cy);
            SettleFrames(250);
            float z100 = ViewScale;
            float a100x = ScreenToCanvasX(cx), a100y = ScreenToCanvasY(cy);
            Console.WriteLine($"      [探针] ③b 张开 {spread} 步：倍率 {z50:F2} → {z100:F2}"
                              + $"（过程中最高 {zPeak:F2}），页 = {BarPageNow}");
            Check("文档 50%→100%：捏合放大不闪不跳（≤1.25，落点 0.8~1.2，不翻页）",
                  z100 >= 0.8f && z100 <= 1.2f && zPeak <= 1.25f && BarPageNow == page50,
                  $"倍率 {z50:F2} → {z100:F2}（最高 {zPeak:F2}），页 {page50} → {BarPageNow}");
            Check("文档 50%→100%：锚点（视口中心）画布点不动 ≤2px",
                  MathF.Abs(a100x - a50x) <= 2f && MathF.Abs(a100y - a50y) <= 2f,
                  $"锚点 ({a50x:F1},{a50y:F1}) → ({a100x:F1},{a100y:F1})");

            // ③c 100% → 50%：往里捏合，倍率只许一路降到 50% 并**夹住**（不穿底、不回跳）。
            TouchResetForTest();
            ZoomTestResetCamera();
            SettleFrames(150);
            float zInMin = ViewScale;
            Touch2Down(cx - 120, cy, cx + 120, cy);
            SettleFrames(60);
            int pinchIn = 0;
            for (int i = 1; i <= 12; i++)
            {
                pinchIn = i;
                Touch2Move(cx - 120 + i * 10, cy, cx + 120 - i * 10, cy);
                SettleFrames(30);
                zInMin = MathF.Min(zInMin, ViewScale);
                if (ViewScale <= 0.5005f && i >= 9) break;
            }
            // 再往里挤两下：已经在 50%，倍率必须一动不动（不是"还能再小一点"）。
            Touch2Move(cx - 15, cy, cx + 15, cy);
            SettleFrames(40);
            Touch2Move(cx - 10, cy, cx + 10, cy);
            SettleFrames(40);
            float zClamp = ViewScale;
            Touch2Up(cx - 10, cy, cx + 10, cy);
            SettleFrames(250);
            Console.WriteLine($"      [探针] ③c 捏合 {pinchIn} 步：倍率 {zInMin:F3} → {zClamp:F3}，页 = {BarPageNow}");
            // ⚠ 不断言 BarPageNow：它是"视口中心所在页"，缩到 50% 时 ClampOffset 会把内容
            // 推到底部、页码自然换一页——那是相机夹取，不是翻页。
            Check("文档 100%→50%：捏合缩小一路降到 50% 并夹住（不穿底、不回跳）",
                  zClamp >= 0.4995f && zClamp <= 0.5005f && zInMin >= 0.4995f,
                  $"倍率最低 {zInMin:F3}，夹住后 {zClamp:F3}");

            // ③d 200%：两指平移的**屏幕位移必须 1:1 落到相机**（不是画布位移 = 一半）。
            // 两指距离恒定、一起左移 240 屏幕像素；相机 X 的增量应该 ≈ −240（±15%）。
            TouchResetForTest();
            ZoomTestResetCamera();
            SetDocZoomFromUi(2f);
            SettleFrames(150);
            int pagePan = BarPageNow;
            float panX0 = ViewOffsetX, panY0 = ViewOffsetY;
            float zoomPan0 = ViewScale;
            Touch2Down(cx - 120, cy - 200, cx + 120, cy - 200);
            SettleFrames(60);
            for (int i = 1; i <= 4; i++)
            {
                Touch2Move(cx - 120 - i * 25, cy - 200, cx + 120 - i * 25, cy - 200);
                SettleFrames(30);
            }
            bool pan200b = TouchDocPanForTest, pinch200b = TouchDocPinchForTest;
            Touch2Up(cx - 120 - 100, cy - 200, cx + 120 - 100, cy - 200);
            SettleFrames(250);
            float panDX = ViewOffsetX - panX0, panDY = ViewOffsetY - panY0;
            Console.WriteLine($"      [探针] ③d 200% 拖 −100：相机 ΔX = {panDX:F1}，ΔY = {panDY:F1}，"
                              + $"平移 = {pan200b}，捏合 = {pinch200b}，倍率 = {ViewScale:F2}");
            Check("文档 200%：双指平移 = 屏幕位移 1:1（ΔX ≈ −100，不是画布的一半）",
                  pan200b && !pinch200b && BarPageNow == pagePan
                  && MathF.Abs(panDX + 100f) <= 15f && MathF.Abs(panDY) <= 2f
                  && MathF.Abs(ViewScale - zoomPan0) <= 0.001f,
                  $"相机 ΔX {panDX:F1}（期望 −100 ±15），ΔY {panDY:F1}，"
                  + $"倍率 {zoomPan0:F2} → {ViewScale:F2}，平移 = {pan200b}，捏合 = {pinch200b}");

            // ④ 有选中：捏合不接管文档（走原来的"缩放选中对象"）。
            TouchResetForTest();
            ZoomTestResetCamera();
            Doc.Selected.Clear();
            var selInk = new Stroke { Tool = Tool.Pen, Color = new Color4(0f, 0f, 0f, 1f), Width = 20f * dpi };
            for (int i = 0; i <= 10; i++) selInk.AddPoint(cx - 100 + i * 20, cy, 0.9f, i);
            Doc.AddStroke(selInk);
            Doc.Selected.Add(selInk);
            SettleFrames(150);
            float zoomSel0 = ViewScale;
            Touch2Down(cx - 100, cy + 300, cx + 100, cy + 300);
            Touch2Move(cx - 300, cy + 300, cx + 300, cy + 300);
            SettleFrames(80);
            bool pinchSel = TouchDocPinchForTest;
            Touch2Up(cx - 300, cy + 300, cx + 300, cy + 300);
            SettleFrames(200);
            Check("有选中：捏合不接管文档（相机倍率不变，缩放的是对象）",
                  !pinchSel && MathF.Abs(ViewScale - zoomSel0) < 1e-3f,
                  $"捏合分支 = {pinchSel}，倍率 {zoomSel0:F2} → {ViewScale:F2}");
            Doc.Selected.Clear();
            Doc.Undo();
            SettleFrames(120);

            // ⑤ H：文档模式切换手掌；Ctrl+H 不接管。
            if (DocPanMode) ToggleDocPanFromUi();
            bool hOn = DocPanKeyDown(0x48, 0, false) && DocPanMode;
            bool hCtrl = !DocPanKeyDown(0x48, KeyChord.ModCtrl, false) && DocPanMode;
            bool hOff = DocPanKeyDown(0x48, 0, false) && !DocPanMode;
            Check("H：文档模式切换手掌（Ctrl+H 不接管）", hOn && hCtrl && hOff,
                  $"H 开 = {hOn}，Ctrl+H 不动 = {hCtrl}，再按 H 关 = {hOff}");

            // ⑥ 空格：按住 = 临时手掌，松手收回；本来就是手掌时不许被关掉。
            if (DocPanMode) ToggleDocPanFromUi();
            Tool tool0 = Tool;
            bool spaceOn = DocPanKeyDown(0x20, 0, false) && DocPanMode && DocPanSpaceHeldForTest;
            bool spaceRepeat = DocPanKeyDown(0x20, 0, true) && DocPanMode;
            bool spaceOff = DocPanKeyUp(0x20) && !DocPanMode && !DocPanSpaceHeldForTest;
            Check("空格按住 = 临时手掌；松手收回（工具不变）",
                  spaceOn && spaceRepeat && spaceOff && Tool == tool0,
                  $"按下开 = {spaceOn}，连发仍开 = {spaceRepeat}，松手关 = {spaceOff}，工具 {tool0} → {Tool}");
            ToggleDocPanFromUi();                    // 用户自己开着手掌
            bool alreadyOn = DocPanMode;
            bool spaceKeep = DocPanKeyDown(0x20, 0, false) && DocPanMode && !DocPanSpaceHeldForTest;
            bool upKeep = !DocPanKeyUp(0x20) && DocPanMode;
            ToggleDocPanFromUi();                    // 收起
            Check("本来就是手掌：按一下空格再松手，手掌仍然开着",
                  alreadyOn && spaceKeep && upKeep && !DocPanMode,
                  $"原本开 = {alreadyOn}，空格后仍开 = {spaceKeep}，松手后仍开 = {upKeep}");

            // ⑦ 文本编辑中：H / 空格都不接管（Space 留给输入框）。
            InsertPlainTextBoxForTest("空格");
            var tb = Doc.Selected[0];
            BeginTextBoxEdit(tb);
            bool editing = TextBoxEditing;
            bool hGuard = !DocPanKeyDown(0x48, 0, false) && !DocPanMode;
            bool spaceGuard = !DocPanKeyDown(0x20, 0, false) && !DocPanMode;
            EndTextBoxEditFromUi(false);
            Check("文本编辑中：H / 空格都不接管（Space 照常输入）",
                  editing && hGuard && spaceGuard && !TextBoxEditing,
                  $"编辑中 = {editing}，H 被拦 = {hGuard}，空格被拦 = {spaceGuard}");
            Doc.Selected.Clear();

            // ⑧ 关文档之后：H 什么都不做（只在文档模式生效）。
            CloseDocument();
            bool hOutside = !DocPanKeyDown(0x48, 0, false) && !DocPanMode;
            Check("文档关掉后：H 不接管（只在文档模式生效）", hOutside && !DocView.IsOpen,
                  $"H 接管 = {!hOutside}，文档 = {DocView.IsOpen}，手掌 = {DocPanMode}");
            ZoomTestResetCamera();
            DocView.Generator = null;
            Doc.Clear();
            Doc.ClearHistory();
            TouchResetForTest();
            SettleFrames(150);
        }

        // ---- ㉒ 触控板捏合（WM_GESTURE / GID_ZOOM）：合成手势喂同一套判据 ----
        // 为什么要单独喂：触控板的捏合是**系统手势消息**，合成触摸造不出来；
        // `HandleDocGestureForTest` 走的就是 WM_GESTURE 分支里的同一段判断/换算，
        // 只是跳过了 HWND 和手势句柄。判据全是数得出来的量（倍率、锚点、基线）。
        {
            TouchResetForTest();
            Doc.Selected.Clear();
            Tool = Tool.Pen;
            if (BoardOn) SetBoardFromUi(false);
            DocPageWorker = false;
            DocView.UseWorker = false;
            float halfW = _virtualW * 0.5f;
            DocView.Generator = sp => FakeDocPageBgra(sp.OutW, sp.OutH, 246, 246, 246);
            DocView.Open(new List<DocPages.Spec>
            {
                DocSpec(1400, 1500, "pad1.png"),
                DocSpec(1400, 1500, "pad2.png"),
            }, "触控板捏合测试", halfW, 0f, 48f);
            if (PassThrough) SetPassThroughFromUi(false);   // 上一段关文档会进穿透；本节直接开文档要复位
            ZoomTestResetCamera();
            SettleFrames(200);

            int strokes0 = Doc.Strokes.Count;
            float ax0 = ScreenToCanvasX(cx), ay0 = ScreenToCanvasY(cy);

            // 第一段：100 → 150 → 200（比例 1.5 / 2.0），锚点 = 手势中心。
            HandleDocGestureForTest(Native.GID_BEGIN, 0, (int)cx, (int)cy);
            HandleDocGestureForTest(Native.GID_ZOOM, 100, (int)cx, (int)cy);   // 只记基线
            bool baseline = DocPadGestureActiveForTest;
            float zBase = ViewScale;
            HandleDocGestureForTest(Native.GID_ZOOM, 150, (int)cx, (int)cy);
            SettleFrames(60);
            float z15 = ViewScale;
            float ax1 = ScreenToCanvasX(cx), ay1 = ScreenToCanvasY(cy);
            HandleDocGestureForTest(Native.GID_ZOOM, 200, (int)cx, (int)cy);
            SettleFrames(60);
            float z20 = ViewScale;
            Check("触控板捏合：首帧只记基线、之后 100→150→200 = 1.5/2.0 倍",
                  baseline && MathF.Abs(zBase - 1f) < 1e-3f
                  && MathF.Abs(z15 - 1.5f) < 0.01f && MathF.Abs(z20 - 2f) < 0.01f,
                  $"基线 {zBase:F2}（{baseline}）→ {z15:F2} → {z20:F2}，条上 {DocZoomPercentText}");
            Check("触控板捏合：锚点 = 手势中心（画布点不动 ≤2px）",
                  MathF.Abs(ax1 - ax0) <= 2f && MathF.Abs(ay1 - ay0) <= 2f,
                  $"锚点 ({ax0:F1},{ay0:F1}) → ({ax1:F1},{ay1:F1})");

            // 夹取：8 倍 → 300%，0.1 倍 → 50%（和档位按钮同一套上下限）。
            HandleDocGestureForTest(Native.GID_ZOOM, 800, (int)cx, (int)cy);
            SettleFrames(50);
            float zMax = ViewScale;
            HandleDocGestureForTest(Native.GID_ZOOM, 10, (int)cx, (int)cy);
            SettleFrames(50);
            float zMin = ViewScale;
            Check("触控板捏合：夹取 0.5–3.0（8 倍 → 300%，0.1 倍 → 50%）",
                  MathF.Abs(zMax - 3f) < 1e-3f && MathF.Abs(zMin - DocZoomMin) < 1e-3f,
                  $"8 倍 → {zMax:F2}，0.1 倍 → {zMin:F2}（下限 {DocZoomMin}）");

            // 一段手势结束 → 下一段从新距离重新算（不接着上一段的 100）。
            HandleDocGestureForTest(Native.GID_END, 0, (int)cx, (int)cy);
            ZoomTestResetCamera();
            SettleFrames(80);
            HandleDocGestureForTest(Native.GID_ZOOM, 300, (int)cx, (int)cy);   // 新基线
            SettleFrames(40);
            float zNewBase = ViewScale;
            HandleDocGestureForTest(Native.GID_ZOOM, 450, (int)cx, (int)cy);
            SettleFrames(60);
            float zNew = ViewScale;
            Check("触控板捏合：GID_END 复位基线（下一段 300→450 = 1.5，不接着上一段）",
                  MathF.Abs(zNewBase - 1f) < 1e-3f && MathF.Abs(zNew - 1.5f) < 0.01f,
                  $"新基线 {zNewBase:F2} → {zNew:F2}");
            Check("触控板捏合：全程不落墨（手势不是指针）",
                  Doc.Strokes.Count == strokes0,
                  $"笔画 {strokes0} → {Doc.Strokes.Count}");

            // 触屏捏合进行中：触控板手势必须让路（同一时刻只允许一条缩放链路）。
            // 判据：触屏那一路已经锁了捏合；这时再喂一段"放大到 9 倍"的手势，
            // 相机不能动、基线也不能被记下（`_touchMode != None` 时 ApplyDocGestureZoom 直接复位）。
            {
                ZoomTestResetCamera();
                TouchResetForTest();
                SettleFrames(120);
                Touch2Down(cx - 100, cy, cx + 100, cy);
                for (int i = 1; i <= 4; i++)
                {
                    Touch2Move(cx - 100 - i * 15, cy, cx + 100 + i * 15, cy);
                    SettleFrames(30);
                }
                bool touchPinch = TouchDocPinchForTest;
                float zBefore = ViewScale;
                HandleDocGestureForTest(Native.GID_BEGIN, 0, (int)cx, (int)cy);
                HandleDocGestureForTest(Native.GID_ZOOM, 100, (int)cx, (int)cy);
                HandleDocGestureForTest(Native.GID_ZOOM, 900, (int)cx, (int)cy);
                SettleFrames(60);
                float zAfter = ViewScale;
                bool padActive = DocPadGestureActiveForTest;
                Touch2Up(cx - 160, cy, cx + 160, cy);
                SettleFrames(200);
                Check("触屏捏合进行中：触控板手势让路（相机不动、基线不记）",
                      touchPinch && MathF.Abs(zAfter - zBefore) < 1e-3f && !padActive,
                      $"触屏捏合 = {touchPinch}，倍率 {zBefore:F2} → {zAfter:F2}，触控板基线 = {padActive}");
                TouchResetForTest();
                ZoomTestResetCamera();
                SettleFrames(80);
            }

            // 文档关掉：手势不许动相机（桌面批注不该被触控板缩放）。
            HandleDocGestureForTest(Native.GID_END, 0, (int)cx, (int)cy);
            CloseDocument();
            SettleFrames(120);
            float zNoDoc = ViewScale;
            HandleDocGestureForTest(Native.GID_BEGIN, 0, (int)cx, (int)cy);
            HandleDocGestureForTest(Native.GID_ZOOM, 100, (int)cx, (int)cy);
            HandleDocGestureForTest(Native.GID_ZOOM, 400, (int)cx, (int)cy);
            SettleFrames(60);
            Check("文档关掉：触控板捏合不动相机（只在文档模式生效）",
                  MathF.Abs(ViewScale - zNoDoc) < 1e-3f && !DocPadGestureActiveForTest,
                  $"倍率 {zNoDoc:F2} → {ViewScale:F2}，基线还在 = {DocPadGestureActiveForTest}");
            DocView.Generator = null;
            Doc.Clear();
            Doc.ClearHistory();
            TouchResetForTest();
            SettleFrames(120);
        }

        // ---- ㉓ 真实触摸注入（InitializeTouchInjection / InjectTouchInput）----
        // 这一条验的是**真触摸屏那条链路**：系统把注入触点当真实数字化器上报，
        // 引擎收到 WM_POINTER（PT_TOUCH）→ 双指捏合 → 文档缩放，且不落墨。
        // 注入不可用/被拒收 = SKIP（无触摸设备的机器、锁屏、安全桌面），不算失败。
        {
            string skipWhy = null;
            if (!EnsureTouchInjection(out skipWhy))
            {
                Console.WriteLine($"  SKIP: 真实触摸注入不可用（{skipWhy}）——不判失败");
            }
            else
            {
                Doc.Selected.Clear();
                Tool = Tool.Pen;
                if (BoardOn) SetBoardFromUi(false);
                DocPageWorker = false;
                DocView.UseWorker = false;
                float halfW = _virtualW * 0.5f;
                DocView.Generator = sp => FakeDocPageBgra(sp.OutW, sp.OutH, 246, 246, 246);
                DocView.Open(new List<DocPages.Spec>
                {
                    DocSpec(1400, 1500, "inject1.png"),
                    DocSpec(1400, 1500, "inject2.png"),
                }, "触摸注入测试", halfW, 0f, 48f);
                ZoomTestResetCamera();
                SettleFrames(200);

                float z0 = ViewScale;
                int strokes0 = Doc.Strokes.Count;
                Console.WriteLine($"      [探针] 触摸注入：POINTER_TOUCH_INFO = {Marshal.SizeOf<Native.POINTER_TOUCH_INFO>()} 字节，"
                                  + $"SM_DIGITIZER = 0x{Native.GetSystemMetrics(Native.SM_DIGITIZER):X}"
                                  + $"（触摸位 0x1/0x2，笔位 0x4/0x8，就绪 0x80）；"
                                  + $"桌面 {_virtualW}x{_virtualH}");
                bool okDown = InjectTouches(0, out int errDown, (cx - 80f, cy), (cx + 80f, cy));
                SettleFrames(80);
                bool okMove = true; int errMove = 0;
                for (int i = 1; i <= 6; i++)
                {
                    okMove &= InjectTouches(1, out errMove, (cx - 80f - i * 20f, cy), (cx + 80f + i * 20f, cy));
                    SettleFrames(40);
                }
                bool okUp = InjectTouches(2, out int errUp, (cx - 200f, cy), (cx + 200f, cy));
                SettleFrames(250);
                float z1 = ViewScale;

                // 出图：注入之后、关文档之前（图上应能看出页被放大）。
                string shotNote = "未保存";
                try
                {
                    System.IO.Directory.CreateDirectory("reports");
                    using var bmp = new System.Drawing.Bitmap((int)_virtualW, (int)_virtualH);
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                        g.CopyFromScreen((int)_virtualX, (int)_virtualY, 0, 0, bmp.Size);
                    bmp.Save("reports/touch-inject-pinch.png", System.Drawing.Imaging.ImageFormat.Png);
                    shotNote = "已保存";
                }
                catch (Exception ex) { Console.WriteLine($"      截图失败（不影响判定）：{ex.Message}"); }
                Console.WriteLine($"      出图：reports/touch-inject-pinch.png（{shotNote}，相机 {z1:F2}）");

                int err = errDown != 0 ? errDown : (errMove != 0 ? errMove : errUp);
                if (!okDown || !okMove || !okUp)
                {
                    Console.WriteLine($"  SKIP: 系统拒收触摸注入（DOWN={okDown} MOVE={okMove} UP={okUp}，"
                                      + $"Win32 {err}：{new System.ComponentModel.Win32Exception(err).Message}）——不判失败");
                }
                else if (MathF.Abs(z1 - z0) < 1e-3f)
                {
                    Console.WriteLine("  SKIP: 注入被 API 接受但没有送达（本机可能没有触摸数字化器 / 窗口不是桌面焦点）"
                                      + $"——不判失败；相机 {z0:F2} → {z1:F2}");
                }
                else
                {
                    Check("真实触摸注入：两指张开 → 文档放大（走真触摸链路）",
                          z1 > z0 + 0.1f,
                          $"倍率 {z0:F2} → {z1:F2}（条上 {DocZoomPercentText}）");
                    Check("真实触摸注入：捏合全程不落墨",
                          Doc.Strokes.Count == strokes0,
                          $"笔画 {strokes0} → {Doc.Strokes.Count}");
                }

                CloseDocument();
                DocView.Generator = null;
                Doc.Clear();
                Doc.ClearHistory();
                ZoomTestResetCamera();
                TouchResetForTest();
                SettleFrames(150);
            }
        }

        // 收尾
        TouchResetForTest();
        Doc.Clear();
        Doc.ClearHistory();
        SettleFrames(150);

        Console.WriteLine();
        Console.WriteLine(fail == 0 ? $"  PASS: 触摸手势全通（{pass} 项）" : $"  FAIL: {fail} 项不对");
        _quit = true;
    }


    /// <summary>PPT 与工具栏混合触控丢捕获后，后续写字和擦除必须正常。</summary>
    private void PptTouchTest()
    {
        Console.WriteLine("=== PPT 混合触控回归（工具栏 / 画布 / 丢捕获）===");
        int failures = 0;
        void Check(string name, bool ok, string detail)
        {
            if (!ok) failures++;
            Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}: {name}  {detail}");
        }

        if (SkipIfNoSyntheticInput("PPT 混合触控")) { _quit = true; return; }

        PptLaunch.NoShowWindowForTest = true;
        PptStore.RootOverride = System.IO.Path.Combine(SelfTestTemp.Root, "ppt-touch-test");
        SelfTestTemp.TryDelete(PptStore.RootOverride);
        var fake = new PptFakeSource { Showing = true, Key = "PPT 混合触控回归" };
        AttachPptSource(fake, watch: false);
        try
        {
            StepPpt();
            SetPassThroughFromUi(false);
            SetUiFactory(() => new InkUi.FullUi());
            Tool = Tool.Pen;
            SettleFrames(200);
            if (CurrentUi is not InkUi.FullUi ui || !PptMode || _windows.Count == 0)
            {
                Check("进入放映并挂载工具栏", false, $"PptMode={PptMode}");
                return;
            }
            ui.SetExpandForTest(1f);
            SettleFrames(150);
            var pen = ui.CellRectForTest(3);
            float ux = (pen.MinX + pen.MaxX) * 0.5f;
            float uy = (pen.MinY + pen.MaxY) * 0.5f;
            float x = _virtualX + _virtualW * 0.4f;
            float y = _virtualY + _virtualH * 0.25f;

            Doc.Clear();
            CheckPptTouchWrite(x, y, "故障前鼠标能连续书写", Check);
            Tool = Tool.Eraser;
            PptTouchMouseStroke(x - 70, y);
            Check("故障前橡皮能擦除", Doc.Strokes.Count == 0, $"剩余={Doc.Strokes.Count}");
            Doc.Clear();
            Tool = Tool.Pen;
            SettleFrames(80);

            // 按工具栏的触点，在主覆盖窗丢失捕获，系统可能不会补发该 ID 的 UP。
            // 使用确切的 ID 和真正的窗口消息稳定重现这条异常收尾路径。
            const uint lostId = 60001;
            bool captured = UiPointerDownForTest(ux, uy, true, lostId);
            Check("工具栏确实捕获了触点", captured && UiCapturing, $"captured={captured}, UiCapturing={UiCapturing}");
            // 同时留一根画布触点，主窗的真实收尾必须把它清掉。
            // EndStroke 会把 _cntCaptureLost 归零，不能靠该计数确认消息已执行。
            TouchClassifyForTest(lostId + 1, x, y, 24f);
            Check("画布触点确实登记", TouchCountForTest == 1, $"触点={TouchCountForTest}");
            Native.SendMessage(_windows[0].Hwnd, (uint)Native.WM_POINTERCAPTURECHANGED,
                new IntPtr(lostId), IntPtr.Zero);
            Check("主覆盖窗已执行丢捕获收尾", TouchCountForTest == 0, $"画布触点={TouchCountForTest}");
            Check("主覆盖窗丢捕获后清除界面捕获", !UiCapturing, $"UiCapturing={UiCapturing}");

            // 在同一个会话继续测试，不重置输入状态、不重启。
            Tool = Tool.Pen;
            CheckPptTouchWrite(x, y, "丢捕获后鼠标仍能连续书写", Check);
            // 独立放一条测试墨迹，橡皮必须通过移动扫到它，避免起点碰到墨迹造成假绿。
            var target = new Stroke { Tool = Tool.Pen, Kind = StrokeKind.Freehand, Width = 8f };
            float eraseY = y + 100;
            for (int i = 0; i <= 6; i++)
                target.AddPoint(ScreenToCanvasX(x + 90 + i * 8), ScreenToCanvasY(eraseY), 1f, i * 10);
            Doc.AddStroke(target);
            Tool = Tool.Eraser;
            PptTouchMouseStroke(x, eraseY);
            Check("丢捕获后橡皮仍能擦除", !Doc.Strokes.Contains(target), $"目标仍存在={Doc.Strokes.Contains(target)}");

            UiPointerUpForTest(x / UiUnit, y / UiUnit, true, lostId);

            // 真实 Windows 触摸注入：工具栏与画布混合两指/三指，交换触点先后。
            Doc.Clear();
            Tool = Tool.Pen;
            SettleFrames(100);
            CheckPptTouchWrite(x, y, "清理测试触点后恢复连续书写", Check);
            Doc.Clear();
            RunPptMixedTouchStress(ui, x, y, Check);
        }
        finally
        {
            Doc.Clear();
            Doc.ClearHistory();
            fake.Showing = false;
            StepPpt();
            SelfTestTemp.TryDelete(PptStore.RootOverride);
            PptStore.RootOverride = null;
            PptLaunch.NoShowWindowForTest = false;
            Console.WriteLine(failures == 0 ? "PASS: PPT 混合触控回归" : $"FAIL: PPT 混合触控回归 {failures} 项");
            ExitCode = failures == 0 ? 0 : 1;
            _quit = true;
        }
    }

    private void PptTouchMouseStroke(float startX, float strokeY)
    {
        SendMouse((int)startX, (int)strokeY, Native.MOUSEEVENTF_LEFTDOWN);
        SettleFrames(40);
        for (int i = 1; i <= 8; i++)
        {
            SendMouse((int)(startX + 18 * i), (int)strokeY, 0);
            SettleFrames(20);
        }
        SendMouse((int)(startX + 144), (int)strokeY, Native.MOUSEEVENTF_LEFTUP);
        SettleFrames(100);
    }

    private void CheckPptTouchWrite(float x, float y, string name, Action<string, bool, string> check)
    {
        int n = Doc.Strokes.Count;
        PptTouchMouseStroke(x, y);
        int points = Doc.Strokes.Count > n ? Doc.Strokes[^1].Points.Count : 0;
        check(name, points >= 3 && Doc.Strokes.Count == n + 1, $"新增笔画点数={points}");
    }

    private void RunPptMixedTouchStress(InkUi.FullUi ui, float x, float y, Action<string, bool, string> check)
    {
        if (!EnsureTouchInjection(out string why))
        {
            Console.WriteLine($"  SKIP: 多指注入不可用（{why}）");
            return;
        }

        int touchFrames = 0, uiCaptures = 0, frames = 0;
        int error = 0;
        bool injected = true;
        const int rounds = 8;

        bool Frame(params (uint id, int phase, float x, float y)[] contacts)
        {
            if (!InjectTouchFrame(out error, contacts)) return false;
            frames++;
            SettleFrames(50);
            return true;
        }

        for (int i = 0; i < rounds && injected; i++)
        {
            var cell = ui.CellRectForTest(i % 2 == 0 ? 3 : 6);
            float tx = (cell.MinX + cell.MaxX) * 0.5f * UiUnit;
            float ty = (cell.MinY + cell.MaxY) * 0.5f * UiUnit;
            float cx = x, cy = y + 200;
            float firstX = i % 2 == 0 ? cx : tx;
            float firstY = i % 2 == 0 ? cy : ty;
            float secondX = i % 2 == 0 ? tx : cx;
            float secondY = i % 2 == 0 ? ty : cy;
            injected = Frame((1, 0, firstX, firstY))
                    && Frame((1, 1, firstX, firstY), (2, 0, secondX, secondY));
            if (!injected) break;
            if (LastPointerType == Native.PT_TOUCH) touchFrames++;
            if (UiCapturing) uiCaptures++;

            if (i % 2 == 0)
            {
                // 画布先按，工具栏先抬起，画布继续移动后才松手。
                injected = Frame((1, 1, firstX + 24, firstY), (2, 2, secondX, secondY))
                        && Frame((1, 2, firstX + 24, firstY));
            }
            else
            {
                // 工具栏先按，第三指加入画布，再按不同顺序逐根抬起。
                injected = Frame((1, 1, firstX, firstY), (2, 1, secondX, secondY), (3, 0, cx + 180, cy))
                        && Frame((1, 1, firstX, firstY), (2, 2, secondX, secondY), (3, 1, cx + 180, cy))
                        && Frame((1, 2, firstX, firstY), (3, 1, cx + 180, cy))
                        && Frame((3, 2, cx + 180, cy));
            }
            SettleFrames(100);
        }
        check("真实多指输入完成全部轮次", injected && touchFrames == rounds,
              $"轮次={touchFrames}/{rounds}, 注入帧={frames}, Win32={error}");
        if (injected && touchFrames == rounds)
        {
            check("实际注入覆盖工具栏捕获", uiCaptures > 0, $"捕获轮次={uiCaptures}/{rounds}");
            check("多指松手后界面捕获结束", !UiCapturing, $"UiCapturing={UiCapturing}");
            check("多指松手后画布触点和手势结束",
                  TouchCountForTest == 0 && TouchModeForTest == TouchMode.None,
                  $"触点={TouchCountForTest}, 手势={TouchModeForTest}");

            CheckPptTouchTools(ui, x, y, check);
        }
    }

    private void CheckPptTouchTools(InkUi.FullUi ui, float x, float y, Action<string, bool, string> check)
    {
        void ClickTool(int cellId, Tool expected)
        {
            var r = ui.CellRectForTest(cellId);
            int clickX = (int)((r.MinX + r.MaxX) * 0.5f * UiUnit);
            int clickY = (int)((r.MinY + r.MaxY) * 0.5f * UiUnit);
            SendMouse(clickX, clickY, 0);
            SettleFrames(60);
            SendMouse(clickX, clickY, Native.MOUSEEVENTF_LEFTDOWN);
            SettleFrames(40);
            SendMouse(clickX, clickY, Native.MOUSEEVENTF_LEFTUP);
            SettleFrames(100);
            check($"多指操作后工具栏切换 {expected}", Tool == expected, $"实际={Tool}");
        }

        bool TouchStroke(float startX, float strokeY)
        {
            bool accepted = InjectTouchFrame(out _, (1, 0, startX, strokeY));
            if (!accepted) return false;
            SettleFrames(40);
            for (int i = 1; i <= 8; i++)
            {
                accepted &= InjectTouchFrame(out _, (1, 1, startX + 18 * i, strokeY));
                SettleFrames(20);
            }
            accepted &= InjectTouchFrame(out _, (1, 2, startX + 144, strokeY));
            SettleFrames(120);
            return accepted;
        }

        // 仅清理测试墨迹，保留实际注入后的输入状态；工具切换必须点真实工具栏。
        Doc.Clear();
        EraserKindForTest = Tool.Eraser;
        ClickTool(3, Tool.Pen);
        CheckPptTouchWrite(x, y, "多指松手后鼠标仍能连续书写", check);
        ClickTool(6, Tool.Eraser);
        int before = Doc.Strokes.Count;
        PptTouchMouseStroke(x - 70, y);
        check("多指松手后鼠标橡皮能擦除", before > 0 && Doc.Strokes.Count == 0,
              $"笔画 {before} → {Doc.Strokes.Count}");

        ClickTool(3, Tool.Pen);
        before = Doc.Strokes.Count;
        bool wrote = TouchStroke(x, y + 100);
        int points = Doc.Strokes.Count > before ? Doc.Strokes[^1].Points.Count : 0;
        check("多指松手后单指触摸能连续书写", wrote && points >= 3, $"点数={points}");
        ClickTool(6, Tool.Eraser);
        before = Doc.Strokes.Count;
        bool erased = TouchStroke(x - 70, y + 100);
        check("多指松手后单指触摸橡皮能擦除", erased && before > 0 && Doc.Strokes.Count == 0,
              $"笔画 {before} → {Doc.Strokes.Count}");
    }

    // =====================================================================
    //  压感采集与笔迹预测的自检
    // =====================================================================

    /// <summary>
    /// 笔迹预测自检（**纯算法**：不需要真笔、不需要屏幕、不画东西）。
    /// 把 `调研-压感与预测-原理.md` 第三节里那些"别甩墨"的约束逐条变成断言。
    /// </summary>
    /* [删除 2026-10-05] 预测算法自检 + 预测尾自检：随老预测系统移除
       （原文备份见 `.revert/2026-10-05-渲染减法/`；恢复见 `已停用-渲染实验.md`）。
    private void PredictorTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 笔迹预测自检（纯算法）===");
        int pass = 0, fail = 0;
        void Check(string what, bool ok, string detail)
        {
            Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}: {what,-36} {detail}");
            if (ok) pass++; else fail++;
        }

        var pred = new PredictedPoint[8];
        static InkPredictor New(double horizonMs = 10.0)
        {
            var p = new InkPredictor { HorizonMs = horizonMs };
            p.ClampHorizon();
            return p;
        }

        // 1) 直线匀速：v = 1 px/ms，地平线 10 ms，阻尼 0.7 → 最远点应在 7 px 处
        {
            var p = New();
            p.Damping = 0.70f;                                  // 显式给值，别跟默认值耦合
            p.Add(0, 0, 0); p.Add(5, 0, 5); p.Add(10, 0, 10);
            int n = p.Predict(pred);
            float dx = n > 0 ? pred[n - 1].X - 10f : float.NaN;
            Check("直线匀速：给出预测点且在前方", n >= 1 && dx > 0, $"点数 {n}，位移 {dx:F2} px");
            Check("直线匀速：位移 = v·τ·阻尼", n >= 1 && MathF.Abs(dx - 7f) < 0.5f, $"期望 7.00，实得 {dx:F2}");
            Check("直线匀速：时间单调递增且不超过地平线",
                  n >= 2 && pred[0].TimeMs > 10 && pred[n - 1].TimeMs <= 20.01 &&
                  pred[1].TimeMs > pred[0].TimeMs,
                  n >= 2 ? $"{pred[0].TimeMs:F1} → {pred[n - 1].TimeMs:F1} ms（最后一点 = 起点 + 10）" : "点不够");
            Check("默认阻尼就是数据扫出来的 0.80", MathF.Abs(new InkPredictor().Damping - 0.80f) < 1e-6f,
                  $"{new InkPredictor().Damping:F2}");
        }

        // 2) 匀加速：二阶项应让它比"只用速度"更远（但被 AccelDamping 收着）
        {
            var p = New();
            p.Add(0, 0, 0); p.Add(5, 0, 5); p.Add(11, 0, 10);   // v: 1 → 1.2，a = 0.04 px/ms²
            int n = p.Predict(pred);
            float dx = n > 0 ? pred[n - 1].X - 11f : float.NaN;
            float firstOrder = 1.2f * 10f * 0.7f;               // 只算速度项
            Check("匀加速：比一阶更远（加速度项生效）", n >= 1 && dx > firstOrder + 0.2f,
                  $"二阶 {dx:F2} > 一阶 {firstOrder:F2}");
            Check("匀加速：加速度被衰减，不会失控", n >= 1 && dx < firstOrder + 3f, $"二阶 {dx:F2}");
        }

        // 3) 慢速不预测：速度低于阈值时返回 0 个点（慢写时预测只有抖动没有收益）
        {
            var p = New();
            p.Add(0, 0, 0); p.Add(0.05f, 0, 5);                 // v = 0.01 px/ms < 0.02
            int n = p.Predict(pred);
            Check("慢速：不预测", n == 0, $"速度 {p.Speed:F3} px/ms → 点数 {n}");
        }

        // 4) 断笔重置：相邻采样间隔 > 20 ms 就当新的一笔（Chromium 的 kMaxTimeDelta）
        {
            var p = New();
            p.Add(0, 0, 0); p.Add(5, 0, 5);
            p.Add(100, 0, 105);                                 // 间隔 100 ms
            int n = p.Predict(pred);
            Check("断笔：间隔 100 ms 后重置", p.Count == 1 && n == 0, $"队列长度 {p.Count}，点数 {n}");
        }

        // 5) 反向/急转：新点与当前速度反向 → 丢掉速度，这一帧不预测（拐弯处最容易甩墨）
        {
            var p = New();
            p.Add(0, 0, 0); p.Add(10, 0, 10);                   // v = +1
            p.Add(-1, 0, 20);                                   // 立刻反向
            int n = p.Predict(pred);
            Check("急转：反向时丢掉速度", MathF.Abs(p.Speed) < 0.001f && n == 0,
                  $"速度 {p.Speed:F3} px/ms，点数 {n}");
        }

        // 6) 限幅：极快速度下，预测段长度被 MaxDistance 截住（兜底，防长尾）
        {
            var p = New();
            p.Add(0, 0, 0); p.Add(500, 0, 5);                   // v = 100 px/ms
            int n = p.Predict(pred);
            float dx = n > 0 ? pred[n - 1].X - 500f : float.NaN;
            Check("限幅：位移不超过 MaxDistance", n >= 1 && dx <= p.MaxDistance + 0.01f,
                  $"位移 {dx:F2} px（上限 {p.MaxDistance}）");
        }

        // 7) 地平线夹取：命令行传进来的值会被收进 8~硬上限。
        //    **别把推荐区间（8~15）当夹取区间**：真机调手感时要能把地平线调到远超推荐值，
        //    否则"过头有多难受"这件事根本看不出来（2026-09-22 用户要 --predictms 100 时才拆开）。
        {
            var lo = New(1.0); var hi = New(100.0); var over = New(1e6);
            Check("地平线：低于 8 ms 收到 8", Math.Abs(lo.HorizonMs - 8) < 0.001, $"{lo.HorizonMs}");
            Check("地平线：100 ms 照收（推荐区间之外仍然可调）",
                  Math.Abs(hi.HorizonMs - 100) < 0.001, $"{hi.HorizonMs}");
            Check($"地平线：超过硬上限 {InkPredictor.HardMaxHorizonMs:F0} ms 才收住",
                  Math.Abs(over.HorizonMs - InkPredictor.HardMaxHorizonMs) < 0.001, $"{over.HorizonMs}");
        }

        // 8) 点数与上限：按采样间隔铺满地平线；**最后一点必须落在正地平线上**
        //    （实测教训：只铺到"离地平线最近的那个整数倍"，5 ms 采样 + 8 ms 地平线会少补 3 ms）
        {
            var p = New(10);
            p.Add(0, 0, 0); p.Add(3, 0, 3); p.Add(6, 0, 6);      // 间隔 3 ms
            int n = p.Predict(pred);
            Check("点数：3 ms 间隔 + 10 ms 地平线 → 铺到地平线",
                  n == 4 && Math.Abs(pred[n - 1].TimeMs - 16.0) < 1e-6,
                  $"点数 {n}，最后一点 {pred[n - 1].TimeMs:F1} ms（应 = 6 + 10）");

            var p8 = New(8);
            p8.Add(0, 0, 0); p8.Add(5, 0, 5); p8.Add(10, 0, 10); // 间隔 5 ms
            int n8 = p8.Predict(pred);
            Check("地平线不被采样间隔截短（8 ms + 5 ms 采样）",
                  n8 == 2 && Math.Abs(pred[n8 - 1].TimeMs - 18.0) < 1e-6,
                  $"点数 {n8}，最后一点 {pred[n8 - 1].TimeMs:F1} ms（应 = 10 + 8）");

            var p2 = New(15);
            p2.MaxPoints = 4;
            for (int i = 0; i < 8; i++) p2.Add(i * 1.0f, 0, i * 1.0);   // 1 ms 间隔
            int n2 = p2.Predict(pred);
            Check("点数：不超过 MaxPoints", n2 <= p2.MaxPoints, $"点数 {n2}（上限 {p2.MaxPoints}）");
        }

        // 9) 成本：预测必须是"顺手就做了"，不能进性能预算
        {
            var p = New();
            const int N = 200_000;
            p.Add(0, 0, 0); p.Add(5, 0, 5); p.Add(10, 0, 10);
            var sw = Stopwatch.StartNew();
            int acc = 0;
            for (int i = 0; i < N; i++)
            {
                p.Add(10 + i * 0.001f, 0, 10 + i * 0.005);
                acc += p.Predict(pred);
            }
            sw.Stop();
            double us = sw.Elapsed.TotalMilliseconds * 1000.0 / N;
            Check("成本：每次 < 5 µs", us < 5.0, $"{us:F3} µs/次（累计预测 {acc} 个点）");
        }

        Console.WriteLine($"  合计：{pass} 项通过，{fail} 项失败");
        Console.WriteLine(fail == 0 ? "  PASS: 预测器自检全部通过" : "  FAIL: 预测器自检有失败项");
        _quit = true;
    }

    // ---- 预测尾（鼠标 / 触摸那条路）--------------------------------------
    /// <summary>
    /// 预测尾自检：验"鼠标 / 触摸写出来的墨，末端回到了现在"这条链路的四件事。
    ///
    ///   ① 几何层：尾巴真的接进了几何；**清掉之后几何要回到原样**——这一条专门盯
    ///      几何缓存的键（键里少了"尾版本"，清尾之后会把带尾的旧几何还回来）；
    ///   ② 模型层：尾不进点数、不进包围盒，收笔后也不留在文档里（存档/导出都看不见它）；
    ///   ③ **压感变宽那条渲染路（ID2D1Ink）也要带上尾**：真笔必报压感，走的正是这一路。
    ///      这一条是 2026-09-22 补的——原来只测了"无压感 → 等宽描边"那条，结果
    ///      "鼠标甩得出来、手写板毫无反应"这个 bug 全绿通过（漏的就是这里）；
    ///   ④ 引擎层：真实鼠标拖一笔，`POINTER_INFO` 那条新分支真的在跑，读到的点一个不丢；
    ///   ⑤ 屏幕层：同一位置做"开预测 / 关预测"的 A/B——开着时前方那一带的墨明显更多，
    ///      多出来的就是尾巴（顺便证明尾收掉之后那几个像素被擦干净了）。
    ///
    /// 为什么用 SendInput 的真鼠标、而不是合成笔：这条路的用户场景就是"手写板没开
    /// Windows Ink（设备以 `PT_MOUSE` 上报）"和"触摸屏"，而合成笔走的是 `PT_PEN` 分支，
    /// 验不到这里。真鼠标还会真的产生合并点（一批连发、中间不抽消息），这正是 ③ 要的。
    /// </summary>
    private void PredictTailTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 预测尾自检（鼠标 / 触摸那条路）===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-40} {detail}");
        }

        Doc.Clear();
        Doc.ClearHistory();
        Doc.InvalidateAll();
        // 相机归零：屏幕层的像素判据要按"画布 → 屏幕"换算，相机不动才换得准。
        ViewOffsetY = 0f;
        foreach (var w in _windows) { w.ViewOffsetX = 0f; w.ViewOffsetY = 0f; }
        Tool = Tool.Pen;
        SettleFrames(150);

        // ---- ① / ② 几何与模型：不依赖任何输入设备 ----
        {
            var s = new Stroke
            {
                Tool = Tool.Pen,
                Kind = StrokeKind.Freehand,
                Color = new Color4(1f, 0f, 0f, 1f),
                Width = 6f,
            };
            s.AddPoint(100, 100, 0.5f, 0);
            s.AddPoint(200, 100, 0.5f, 1);

            var b0 = s.BuildGeometry(Gfx.D2DFactory).GetWidenedBounds(6f, Gfx.Round, 0.25f);

            var tail = new List<Vector2> { new(240f, 100f) };
            s.SetRenderTail(tail);
            var b1 = s.BuildGeometry(Gfx.D2DFactory).GetWidenedBounds(6f, Gfx.Round, 0.25f);
            Check("渲染尾接进了几何（右边界往外长了约 40 px）",
                  b1.Right > b0.Right + 30f,
                  $"无尾 {b0.Right:F1} → 有尾 {b1.Right:F1}");

            s.SetRenderTail(null);
            var b2 = s.BuildGeometry(Gfx.D2DFactory).GetWidenedBounds(6f, Gfx.Round, 0.25f);
            Check("尾清掉之后几何回到原样（几何缓存的键带了尾版本，不会还回旧几何）",
                  MathF.Abs(b2.Right - b0.Right) < 0.5f,
                  $"清掉后 {b2.Right:F1}，原本 {b0.Right:F1}");

            Check("渲染尾不进模型：点数还是 2、最后一个点还在 200",
                  s.Points.Count == 2 && MathF.Abs(s.Points[^1].X - 200f) < 0.01f,
                  $"点数 {s.Points.Count}，末点 x {s.Points[^1].X:F2}");
        }

        // ---- ③ 压感变宽那条渲染路（ID2D1Ink）也要带上尾 ----
        //
        // 为什么单开这一条：**真笔必然报压感**，于是一定走 DrawPressureInk 那条路，
        // 而它当初只按 `s.Points` 建 ink 对象——尾被整个丢掉。上面 ① 走的是
        // "无压感 → 等宽描边"，所以照不出这个漏（2026-09-22 用户实测抓到的原话：
        // "还是鼠标甩，手写板不甩"，而两边的 [笔画] 都报"预测尾=有（最多 100 px）"）。
        {
            var probe = new Stroke
            {
                Tool = Tool.Pen, Kind = StrokeKind.Freehand,
                Color = new Color4(1f, 0f, 0f, 1f), Width = 12f,
                HasPressure = true,                       // ← 关键：这一位决定走哪条渲染路
            };
            probe.AddPoint(0f, 0f, 0.3f, 0);
            probe.AddPoint(40f, 0f, 0.6f, 8);
            probe.AddPoint(80f, 0f, 0.9f, 16);
            probe.SetRenderTail(new List<Vector2> { new(120f, 0f), new(160f, 0f) });

            // 离屏渲染（和导出/剪贴板同一条 DrawStroke），取景框把尾那一段包进来。
            var reg = new RectF { MinX = -30, MinY = -30, MaxX = 190, MaxY = 30 };
            int draws0 = OverlayWindow.PressureInkDraws;
            var bgra = _windows.Count > 0
                ? _windows[0].RenderStrokesToBgra(new[] { probe }, reg, 220, 60) : null;
            Check("有压感的笔迹确实走了变宽那条路（ID2D1Ink）",
                  OverlayWindow.PressureInkDraws > draws0,
                  $"变宽绘制次数 {draws0} → {OverlayWindow.PressureInkDraws}");

            // 取景框 1:1 → 像素 x = 画布 x + 30。只数"最后一个真实点(80)之外"那一段：
            // 从像素 130（画布 100，已经越过末点的圆头）到 215。
            int tailRed = 0;
            if (bgra != null)
                for (int y = 0; y < 60; y++)
                    for (int x = 130; x < 215; x++)
                    {
                        int i = (y * 220 + x) * 4;
                        if (i + 3 < bgra.Length && bgra[i + 2] > 170 && bgra[i + 1] < 110 && bgra[i] < 110)
                            tailRed++;
                    }
            Check("有压感的笔迹，预测尾也画得出来（这条以前漏掉了）",
                  tailRed > 0,
                  $"末点之外那一段红像素 {tailRed} 个（漏掉时是 0）");
        }

        // ---- ④ / ⑤ 真鼠标拖一笔 ----
        {
            var oldColor = CurrentColor;
            CurrentColor = new Color4(1f, 0f, 1f, 1f);      // 品红：屏幕上好数
            int msg0 = PtrMessages, samp0 = PtrSamples;

            float x0 = _virtualX + _virtualW * 0.34f;
            float y0 = _virtualY + _virtualH * 0.34f;
            const int Burst = 40;                            // 一口气连发的点数
            float stepX = 8f;

            SendMouse((int)x0, (int)y0, 0);
            SettleFrames(80);
            SendMouse((int)x0, (int)y0, Native.MOUSEEVENTF_LEFTDOWN);
            SettleFrames(40);

            // 一批连发、**中间一次消息都不抽**，看这条新分支收到多少点。
            for (int i = 1; i <= Burst; i++) SendMouse((int)(x0 + stepX * i), (int)y0, 0);
            SettleFrames(30);
            int msg1 = PtrMessages, samp1 = PtrSamples;
            int moves = _cntMove;                  // 引擎自己记的"收到几条移动消息"

            // 判据只说我们自己的代码该保证的事：**这条新分支真的在跑，而且读到的点一个不丢**。
            //
            // 这里刻意**不**拿"采样点数 > 消息数"当判据：鼠标几乎不产生合并点——系统对
            // 鼠标输入只保留最新位置（实测连发 40 个点，应用只收到 2 条消息），
            // 合并点是触摸与笔才有的现象。触摸屏上能拿到多少合并点，在真机上跑
            // `--penlive` 看 `[笔画] ... 合并(N 条消息 → M 个采样点)` 那一行即可。
            Check("鼠标这条路在读 POINTER_INFO（新分支真的在跑）",
                  samp1 - samp0 > 0,
                  $"{msg1 - msg0} 条消息 → {samp1 - samp0} 个采样点（系统只投递了 {moves} 条移动）");

            var live = ActiveStroke;
            Check("读到的采样点一个不丢地进了这一笔",
                  live != null && live.Points.Count >= samp1 - samp0 && samp1 - samp0 > 0,
                  $"笔画点数 {live?.Points.Count ?? 0}，读到采样点 {samp1 - samp0}");

            // **A 组之前显式把预测打开**：2026-09-29 起预测默认关（自绘尾会"突突"跳），
            // 自检不能依赖启动默认值——B 组会显式关掉、再复原成开。
            PredictEnabled = true;

            // 再走几小批，让"帧与帧之间"有速度 → 预测器才肯出点（慢速它会主动不给）。
            //
            // **必须"等到这一刻模型里真的有尾"再量像素**：指针偶尔会送来一个"没动"的
            // 采样点，速度掉到 MinSpeed 之下 → 预测器主动收尾（那是正确行为）。
            // 第一次写这段时就撞上了：尾长量到 0、A 组红像素 0 个，看着像"功能没生效"。
            int tailMax = 0;
            float leadMax = 0;
            float x1 = x0 + stepX * Burst;
            int inkOn = -1, ax = 0, ay = 0;
            float leadOn = 0;
            for (int b = 1; b <= 30 && inkOn < 0; b++)
            {
                for (int k = 1; k <= 4; k++)
                    SendMouse((int)(x1 + 10f * ((b - 1) * 4 + k)), (int)(y0 + 3f * b), 0);
                SettleFrames(17);
                if (RenderTailPoints > tailMax) { tailMax = RenderTailPoints; leadMax = PredictedTailLead; }
                if (RenderTailPoints > 0)
                {
                    leadOn = PredictedTailLead;
                    inkOn = MagentaAhead(out ax, out ay);   // A 组：这一刻屏上"末点前方"有多少墨
                }
            }
            Check("拖动过程中预测尾真的产生了", tailMax > 0,
                  $"尾最多 {tailMax} 个点、最长 {leadMax:F1} px");

            // ⑤ 屏幕层。麻烦在于"最后一个真实点前方 5~15 px"那一带**不止尾巴**：
            //    落点反馈圆环也画在指针那儿。所以这里做 **A/B**：
            //       A = 开着预测（那一带有圆环 + 尾巴）
            //       B = 关掉预测再走一小批（那一带只剩圆环）
            //    A 明显多于 B，多出来的就只能是尾巴。顺带把脏区扩边也测了：
            //    尾收掉之后旧尾巴那几个像素必须被擦干净，擦不掉的话 B 会跟 A 一样多。
            int MagentaAhead(out int ox, out int oy)
            {
                ox = oy = 0;
                var st = ActiveStroke;
                if (st == null || st.Points.Count < 2) return -1;
                var a = st.Points[^2];
                var b = st.Points[^1];
                float dx = b.X - a.X, dy = b.Y - a.Y;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len < 0.01f) return -1;
                // 沿运动方向往前 11 px：真实采样点最远只到 0，这一段只可能是画出来的东西。
                ox = (int)(b.X + dx / len * 11f);
                oy = (int)(b.Y + dy / len * 11f + ViewOffsetY);
                var buf = ScreenProbe.CaptureRegion(ox - 5, oy - 5, 11, 11);
                int ink = 0;
                for (int i = 0; i + 3 < buf.Length; i += 4)
                    if (buf[i + 2] > 190 && buf[i + 1] < 90 && buf[i] > 190) ink++;   // BGRA 里的品红
                return ink;
            }

            // ---- B 组：关掉预测，同一套动作再来一次 ----
            PredictEnabled = false;
            int inkOff = -1, bx = 0, by = 0;
            for (int b = 1; b <= 12 && inkOff < 0; b++)
            {
                for (int k = 1; k <= 4; k++)
                    SendMouse((int)(x1 + 400f + 10f * ((b - 1) * 4 + k)), (int)(y0 + 34f), 0);
                SettleFrames(17);
                if (RenderTailPoints == 0) inkOff = MagentaAhead(out bx, out by);
            }
            PredictEnabled = true;                        // ---- 复原 ----

            Check("最后一个真实点的前方有墨，而且关掉预测就没那么多 = 那些墨就是尾巴",
                  inkOn > 0 && inkOff >= 0 && inkOn > inkOff + 8,
                  $"开预测 ({ax},{ay}) {inkOn} 个 → 关预测 ({bx},{by}) {inkOff} 个；尾长 {leadOn:F1} px");

            SendMouse((int)(x1 + 400f), (int)(y0 + 40f), Native.MOUSEEVENTF_LEFTUP);
            SettleFrames(250);

            var committed = Doc.Strokes.Count > 0 ? Doc.Strokes[^1] : null;
            Check("收笔后这一条没有渲染尾（尾不会留在文档里）",
                  committed != null && committed.RenderTail == null,
                  committed == null ? "文档里没有笔画" : $"尾点数 {committed.RenderTail?.Count ?? 0}");

            CurrentColor = oldColor;
        }

        Console.WriteLine();
        Console.WriteLine($"  合计：{pass} 项通过，{fail} 项失败");
        Console.WriteLine(fail == 0 ? "  PASS: 预测尾自检全部通过" : "  FAIL: 预测尾自检有失败项");
        Doc.Clear();
        Doc.ClearHistory();
        Doc.InvalidateAll();
        SettleFrames(120);
        _quit = true;
    }

    /// <summary>
    /// 触摸自检（合成触摸注入）。单开这一条的理由：**触摸这条路只有触摸踩得到**——
    /// 鼠标和笔一次只有一个指针，于是"多指 / 掌根"那一类分支从来没被任何自检走到过。
    /// 2026-09-22 就是在这一片里抓到"第二根手指抢走正在写的那一笔"（写一半的字凭空消失）。
    ///
    /// 四件事：
    ///   ① 合成触摸以 `PT_TOUCH` 真进来（不是被当成鼠标）；
    ///   ② 触摸这一笔建得起来、点收得下；
    ///   ③ 触摸照样有预测尾（触摸没压感 → 走等宽描边那条渲染路，与真笔的 ink 那条不同）；
    ///   ④ **第二根手指按下时，正在写的那一笔不能被换掉**，而且第一根手指还能接着写。
    /// </summary>
    */

    private void TouchGuardTest()
    {        Console.WriteLine();
        Console.WriteLine("=== 触摸自检（合成触摸注入）===");
        if (!EnsureSyntheticTouch())
        {
            Console.WriteLine("  SKIP: 拿不到合成触摸设备（CreateSyntheticPointerDevice(PT_TOUCH) 失败）");
            Console.WriteLine("        这条只能在真触摸屏上手工验：写一笔的同时用另一根手指碰屏，"
                              + "正在写的字不许消失、笔也不许被抢走。");
            _quit = true;
            return;
        }

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-40} {detail}");
        }

        Doc.Clear();
        Doc.ClearHistory();
        Doc.InvalidateAll();
        ViewOffsetY = 0f;
        foreach (var w in _windows) { w.ViewOffsetX = 0f; w.ViewOffsetY = 0f; }
        Tool = Tool.Pen;
        var oldColor = CurrentColor;
        CurrentColor = new Color4(1f, 0f, 1f, 1f);
        SettleFrames(150);

        float x0 = _virtualX + _virtualW * 0.34f;
        float y0 = _virtualY + _virtualH * 0.45f;

        // ---- ① 单指按下，看它是不是以 PT_TOUCH 进来 ----
        TouchHud = true;                 // 触点诊断先开着（它只跟"开关打开之后"的指针事件）
        SendTouches(true, (x0, y0));
        // 合成注入是**异步**的：负载重时可能晚几十毫秒才到（2026-10-05 连跑偶发过：
        // 30ms 读取时还没到、下一项多等 40ms 就读到了）。多等一会儿，别冤枉它。
        SettleFrames(120);
        Check("合成触摸以 PT_TOUCH 进来", LastPointerType == Native.PT_TOUCH,
              $"LastPointerType = {DeviceName(LastPointerType)}");

        // ---- ①b 触点诊断（8.3.3）：数得到触点数 ----
        SettleFrames(40);
        Check("触点诊断：数得到触点数（并标出「触摸」）",
              TouchHudNow == 1 && (TouchHudText ?? "").Contains("触摸"),
              $"当前 {TouchHudNow} 指，最多 {TouchHudMax} 指");

        // ---- ② 走一段（预测尾已随老预测系统删除，这里只验点在往里进）----
        float cx = x0;
        for (int i = 1; i <= 14; i++)
        {
            cx = x0 + 14f * i;
            SendTouches(true, (cx, y0));
            SettleFrames(17);
        }
        var live = ActiveStroke;
        Check("触摸这一笔建起来了、点在往里进",
              live != null && live.Points.Count > 5,
              live == null ? "ActiveStroke 为 null" : $"笔画点数 {live.Points.Count}");
        // [删除 2026-10-05] "触摸也有预测尾"检查：随老预测系统移除。

        // ---- ④ 第二根手指按下：正在写的那一笔不许被换掉 ----
        var before = ActiveStroke;
        int downBefore = _cntDown;
        int ptsBefore = before?.Points.Count ?? 0;
        SendTouches(true, (cx, y0), (x0, y0 + 200f));      // ← 第二根手指落屏
        SettleFrames(30);

        Check("第二根手指的按下真的到了引擎（不然下一条会假绿）",
              _cntDown > downBefore, $"_cntDown {downBefore} → {_cntDown}");
        // 注：合成注入的第二根手指**不以 WM_POINTERDOWN 到达**（系统把它并成 UPDATE），
        // 所以"最多几指"这项在注入环境里量不准——真机上才是准的（诊断浮层就是干这个的）。
        Check("第二根手指不许抢走正在写的那一笔",
              ReferenceEquals(ActiveStroke, before), "ActiveStroke 被换成了新对象就是抢走了");
        Check("那一笔已经写下的点一个都没丢",
              before != null && before.Points.Count >= ptsBefore,
              $"{ptsBefore} → {before?.Points.Count ?? 0}");

        // 第一根手指还得能接着写（指针没被抢走）
        cx += 14f;
        SendTouches(true, (cx, y0), (x0, y0 + 200f));
        SettleFrames(30);
        Check("第二根手指按着的时候，第一根手指还能接着写",
              ReferenceEquals(ActiveStroke, before) && before != null && before.Points.Count > ptsBefore,
              $"{ptsBefore} → {before?.Points.Count ?? 0}");

        // ---- 收尾：两根一起抬，交进文档 ----
        SendTouches(false, (cx, y0), (x0, y0 + 200f));
        SettleFrames(250);
        var committed = Doc.Strokes.Count > 0 ? Doc.Strokes[^1] : null;
        Check("松手后这一笔进了文档",
              committed != null,
              committed == null ? "文档里没有笔画" : $"点数 {committed.Points.Count}");

        CurrentColor = oldColor;
        TouchHud = false;
        Console.WriteLine();
        Console.WriteLine($"  合计：{pass} 项通过，{fail} 项失败");
        Console.WriteLine(fail == 0 ? "  PASS: 触摸自检全部通过" : "  FAIL: 触摸自检有失败项");
        Doc.Clear();
        Doc.ClearHistory();
        Doc.InvalidateAll();
        SettleFrames(120);
        _quit = true;
    }

    /// <summary>--palmerasetest：手掌大面积擦纯判定 + 偏好开关自检（无窗口判据）。</summary>
    private void PalmEraseTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {name,-34}{(ok ? "PASS" : "FAIL")}  {detail}");
        }

        Check("普通手指不是手掌（20/20）",
              !DocCamSession.IsPalmContactForTest(20f, 20f));
        Check("略大未过基线 2.5 倍不是手掌（50/45）",
              !DocCamSession.IsPalmContactForTest(50f, 45f));
        Check("≥75 逻辑像素 = 手掌（80/20）",
              DocCamSession.IsPalmContactForTest(80f, 20f));
        Check("明显大于本机基线 = 手掌（55/15）",
              DocCamSession.IsPalmContactForTest(55f, 15f));
        Check("不报面积 = 不判手掌（0/20）",
              !DocCamSession.IsPalmContactForTest(0f, 20f));

        var def = TouchGesturePrefs.ResolveLegacy(null, null);
        Check("手掌擦偏好默认开", def.PalmErase);
        var off = TouchGesturePrefs.ResolveProfile(new Dictionary<string, string>
        {
            [TouchGesturePrefs.PalmEraseKey] = "0",
        }, null, null);
        var on = TouchGesturePrefs.ResolveProfile(new Dictionary<string, string>
        {
            [TouchGesturePrefs.PalmEraseKey] = "1",
        }, null, null);
        Check("gestures.palmErase=0 关闭 / 1 开启", !off.PalmErase && on.PalmErase,
              $"off={off.PalmErase} on={on.PalmErase}");
        var touch = new TouchGestures();
        Check("TouchGestures.PalmErase 默认开", touch.PalmErase);

        Console.WriteLine($"  合计：{pass} 项通过，{fail} 项失败");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }

}
