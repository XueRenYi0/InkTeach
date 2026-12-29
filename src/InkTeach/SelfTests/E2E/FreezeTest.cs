// [职责] 定格（钉住笔迹）自检：桌面进入/退出不换工具、锁死画布并转发滚轮/翻页键、非桌面拒绝、模式切换自动退出、非定格桌面导航。
// [测试] --freezetest

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    internal void FreezeTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 定格（钉住笔迹）自检（--freezetest） ===");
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
            FreezeResetDesktopState();
            FreezeDesktopChecks(Check);
            FreezeHotkeyStateChecks(Check);
            FreezeHotkeyDispatchChecks(Check);
            FreezeRejectChecks(Check, dir);
            FreezeAutoExitChecks(Check, dir);
            FreezeDocCamChecks(Check);
            FreezeNavChecks(Check);
            FreezeForwardChecks(Check, dir);
        }
        catch (Exception ex)
        {
            Check("专项异常收口", false, ex.Message);
        }
        finally
        {
            FreezeResetDesktopState();
            DocStore.RootOverride = oldRoot;
            try { Directory.Delete(dir, recursive: true); } catch { /* 清理失败不影响判据 */ }
        }

        Console.WriteLine($"  合计：{pass} 通过，{fail} 失败");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }

    private void FreezeResetDesktopState()
    {
        ClearFreezeHotkeysForTest();
        if (TextBoxEditing) EndTextBoxEditFromUi(false);
        if (FreezeOn) ExitFreeze();
        if (ReplayActive) StopReplayForTest("freezetest-reset");
        if (DocCam.Active) DocCam.Close(this, restorePage: false);
        if (DocView.IsOpen) CloseDocument(false);
        if (BoardOn) SetBoardFromUi(false);
        if (PptMode) SetPptModeForTest(false);
        if (PassThrough) SetPassThroughFromUi(false);
        if (UiOverlayOpen) SetUiOverlayFromUi(false);
        Doc.ResetToSinglePage();
        Doc.Clear();
        Doc.ClearHistory();
        Doc.Selected.Clear();
        ViewScale = 1f;
        ViewOffsetX = 0f;
        ViewOffsetY = 0f;
        DocZoom = 1f;
        StopCameraAnimation();
        ClampViewOffset();
        Tool = Tool.Pen;
        _dirty = true;
    }

    private void FreezeDesktopChecks(Action<string, bool, string> check)
    {
        check("① 桌面批注环境就绪",
              PureDesktopAnnotation && !FreezeOn && !PassThrough && !BoardOn && !PptMode && !DocView.IsOpen,
              $"desktop={PureDesktopAnnotation} freeze={FreezeOn} pass={PassThrough}");
        bool wantedBefore = DesktopNavHotkeysWantedNow;
        Tool = Tool.Highlighter;
        ToggleFreezeFromUi();
        check("② 桌面进入定格（钉住笔迹）",
              FreezeOn && InkStatus == "已锁住笔迹，底下文件可翻页；再点取消",
              $"FreezeOn={FreezeOn} status={InkStatus}");
        check("③ 进入定格不换当前工具", Tool == Tool.Highlighter, Tool.ToString());
        long freezeEx = _windows.Count > 0
            ? Native.GetWindowLongPtr(_windows[0].Hwnd, Native.GWL_EXSTYLE).ToInt64() : 0;
        check("③b 定格期间覆盖层不抢焦点但笔/鼠标可写画",
              (freezeEx & Native.WS_EX_NOACTIVATE) != 0 && (freezeEx & Native.WS_EX_TRANSPARENT) == 0,
              $"NOACTIVATE={(freezeEx & Native.WS_EX_NOACTIVATE) != 0} TRANSPARENT={(freezeEx & Native.WS_EX_TRANSPARENT) != 0}");
        int mouseAct = _windows.Count > 0
            ? Native.SendMessage(_windows[0].Hwnd, (uint)Native.WM_MOUSEACTIVATE, IntPtr.Zero, IntPtr.Zero).ToInt32() : -1;
        int pointerAct = _windows.Count > 0
            ? Native.SendMessage(_windows[0].Hwnd, (uint)Native.WM_POINTERACTIVATE, IntPtr.Zero, IntPtr.Zero).ToInt32() : -1;
        check("③c 定格期间鼠标/笔点覆盖层均不激活",
              mouseAct == Native.MA_NOACTIVATE && pointerAct == Native.PA_NOACTIVATE,
              $"mouse={mouseAct} pointer={pointerAct}");
        check("④ 进入定格立刻注销桌面导航键接管",
              wantedBefore && !DesktopNavHotkeysWantedNow,
              $"前={wantedBefore} 后={DesktopNavHotkeysWantedNow}");

        int before = Doc.Strokes.Count;
        Doc.AddStroke(PdfTestPen(240, 240, new Color4(1f, 0f, 0f, 1f)));
        RenderAll();
        check("⑤ 定格中仍可落笔（笔迹留在批注层）",
              Doc.Strokes.Count == before + 1, $"{Doc.Strokes.Count} 个对象");

        float camX = ViewOffsetX, camY = ViewOffsetY;
        RunActionForTest(KeyAction.NudgeUp);
        RunActionForTest(KeyAction.FlipPageDown);
        JumpCameraTo(camY + 500f);
        DocPanByTouch(0f, 200f);
        FlipPageFromUi(true);
        check("⑥ 定格中画布视野完全锁死",
              Math.Abs(ViewOffsetX - camX) < 0.01f && Math.Abs(ViewOffsetY - camY) < 0.01f,
              $"({camX:F1},{camY:F1}) → ({ViewOffsetX:F1},{ViewOffsetY:F1})");

        ToggleFreezeFromUi();
        check("⑦ 退出定格保持当前工具（不踢回选择）",
              !FreezeOn && Tool == Tool.Highlighter, $"FreezeOn={FreezeOn} Tool={Tool}");
        long exitEx = _windows.Count > 0
            ? Native.GetWindowLongPtr(_windows[0].Hwnd, Native.GWL_EXSTYLE).ToInt64() : 0;
        bool expectNoAct = !(KeyboardMode && !PassThrough);
        check("⑦b 退出定格按键盘模式恢复覆盖层激活样式",
              !FreezeOn && ((exitEx & Native.WS_EX_NOACTIVATE) != 0) == expectNoAct,
              $"NOACTIVATE={(exitEx & Native.WS_EX_NOACTIVATE) != 0} expect={expectNoAct} KeyboardMode={KeyboardMode}");
        check("⑧ 解锁提示与恢复桌面导航键接管",
              InkStatus == "已解锁笔迹" && DesktopNavHotkeysWantedNow,
              $"status={InkStatus} wanted={DesktopNavHotkeysWantedNow}");

        Tool = Tool.Highlighter;
        SetPassThroughFromUi(true, toPen: false);
        ToggleFreezeFromUi();
        check("⑨ 穿透中进入定格：回批注层且保持工具",
              FreezeOn && !PassThrough && Tool == Tool.Highlighter,
              $"Freeze={FreezeOn} Pass={PassThrough} Tool={Tool}");
        if (FreezeOn) ToggleFreezeFromUi();
        FreezeResetDesktopState();
    }

    private void FreezeHotkeyStateChecks(Action<string, bool, string> check)
    {
        FreezeResetDesktopState();
        ToggleFreezeFromUi();
        check("① 定格态：临时热键条件成立、桌面导航键让路",
              FreezeOn && FreezeHotkeysWantedNow && !DesktopNavHotkeysWantedNow,
              $"Freeze={FreezeOn} freezeKeys={FreezeHotkeysWantedNow} nav={DesktopNavHotkeysWantedNow}");
        check("② 自检模式不实际注册系统全局热键",
              !FreezeHotkeysOnForTest, $"on={FreezeHotkeysOnForTest}");

        SetUiOverlayFromUi(true);
        check("③ 打开设置/AI 浮层：定格热键让路",
              FreezeOn && !FreezeHotkeysWantedNow,
              $"ui={UiOverlayOpen} wanted={FreezeHotkeysWantedNow}");
        SetUiOverlayFromUi(false);
        check("④ 关闭浮层：定格热键条件恢复",
              FreezeOn && FreezeHotkeysWantedNow,
              $"ui={UiOverlayOpen} wanted={FreezeHotkeysWantedNow}");

        InsertPlainTextBoxForTest("定格热键文本框让路");
        var tb = Doc.Selected.Count == 1 ? Doc.Selected[0] : null;
        bool editing = false, wantedWhileEdit = true;
        if (tb != null)
        {
            BeginTextBoxEdit(tb);
            editing = TextBoxEditing;
            wantedWhileEdit = FreezeHotkeysWantedNow;
            EndTextBoxEditFromUi(false);
        }
        check("⑤ 编辑文本框：定格热键让路，结束后恢复",
              tb != null && editing && !wantedWhileEdit && FreezeHotkeysWantedNow,
              $"编辑={editing} 编辑中wanted={wantedWhileEdit} 结束后={FreezeHotkeysWantedNow}");

        ToggleFreezeFromUi();
        check("⑥ 退出定格：定格热键条件关闭",
              !FreezeOn && !FreezeHotkeysWantedNow,
              $"Freeze={FreezeOn} wanted={FreezeHotkeysWantedNow}");

        ToggleFreezeFromUi();
        bool inFreeze = FreezeOn && FreezeHotkeysWantedNow;
        SetPassThroughFromUi(true, toPen: false);
        check("⑦ 进穿透自动退出定格：定格热键条件关闭",
              inFreeze && !FreezeOn && PassThrough && !FreezeHotkeysWantedNow,
              $"进入={inFreeze} Freeze={FreezeOn} Pass={PassThrough} wanted={FreezeHotkeysWantedNow}");
        SetPassThroughFromUi(false);
        FreezeResetDesktopState();
    }

    private void FreezeHotkeyDispatchChecks(Action<string, bool, string> check)
    {
        FreezeResetDesktopState();
        EraserKindForTest = Tool.Eraser;
        Tool = Tool.Highlighter;
        ToggleFreezeFromUi();
        SeedFreezeHotkeysForTest();
        int clearId = FreezeHotkeyIdForTest(KeyAction.Clear);
        int penId = FreezeHotkeyIdForTest(KeyAction.ToolPen);
        int eraserId = FreezeHotkeyIdForTest(KeyAction.ToolEraser);
        int undoId = FreezeHotkeyIdForTest(KeyAction.Undo);
        int redoId = FreezeHotkeyIdForTest(KeyAction.Redo);
        int freezeId = FreezeHotkeyIdForTest(KeyAction.ToggleFreeze);
        check("① 定格热键槽含清屏/画笔/橡皮/撤销/重做/定格",
              clearId > 0 && penId > 0 && eraserId > 0 && undoId > 0 && redoId > 0 && freezeId > 0,
              $"Clear={clearId} Pen={penId} Eraser={eraserId} Undo={undoId} Redo={redoId} Freeze={freezeId}");

        HandleHotkeyForTest(eraserId);
        bool toEraser = Tool == Tool.Eraser;
        HandleHotkeyForTest(penId);
        bool toPen = Tool == Tool.Pen;
        check("② 定格热键切橡皮/画笔（与鼠标点击同一命令入口）",
              FreezeOn && toEraser && toPen, $"橡皮={toEraser} 画笔={toPen} Tool={Tool}");

        Doc.AddStroke(PdfTestPen(260, 260, new Color4(1f, 0f, 0f, 1f)));
        Doc.AddStroke(PdfTestPen(300, 300, new Color4(0f, 0f, 1f, 1f)));
        int before = Doc.Strokes.Count;
        HandleHotkeyForTest(clearId);
        int afterClear = Doc.Strokes.Count;
        HandleHotkeyForTest(undoId);
        int afterUndo = Doc.Strokes.Count;
        HandleHotkeyForTest(redoId);
        int afterRedo = Doc.Strokes.Count;
        check("③ 定格热键清屏→撤销→重做（可撤销、可连用）",
              before >= 2 && afterClear == 0 && afterUndo >= before && afterRedo == 0,
              $"{before}→{afterClear}→{afterUndo}→{afterRedo}");

        SetUiOverlayFromUi(true);
        SeedFreezeHotkeysForTest();        // 模拟注销/状态切换前已发出的滞后 WM_HOTKEY 槽位仍在
        Tool = Tool.Highlighter;
        HandleHotkeyForTest(eraserId);
        bool staleIgnored = Tool == Tool.Highlighter;
        SetUiOverlayFromUi(false);
        SeedFreezeHotkeysForTest();
        check("④ 滞后定格热键消息在浮层态被兜底忽略", staleIgnored, $"Tool={Tool}");

        HandleHotkeyForTest(freezeId);
        bool exited = !FreezeOn && !FreezeHotkeysWantedNow && !FreezeHotkeysOnForTest;
        Tool = Tool.Highlighter;
        HandleHotkeyForTest(eraserId);
        check("⑤ 定格热键退出定格，退出后滞后 id 不再生效",
              exited && Tool == Tool.Highlighter, $"exited={exited} Freeze={FreezeOn} Tool={Tool}");
        FreezeResetDesktopState();

        // 未定格态：原有批注快捷键路径保持可用（Ctrl+P 切笔）。
        Tool = Tool.Highlighter;
        bool handled = HandleKeyDownForTest(0x50, KeyChord.ModCtrl);
        check("⑥ 未定格原有批注快捷键路径不变（Ctrl+P 切笔）",
              handled && !FreezeOn && Tool == Tool.Pen && !FreezeHotkeysWantedNow,
              $"handled={handled} Tool={Tool} Freeze={FreezeOn} wanted={FreezeHotkeysWantedNow}");
        FreezeResetDesktopState();
    }

    private void FreezeRejectChecks(Action<string, bool, string> check, string dir)
    {
        FreezeResetDesktopState();

        SetPptModeForTest(true);
        ToggleFreezeFromUi();
        check("① PPT 放映中拒绝进入定格",
              !FreezeOn && InkStatus == "仅桌面批注可用",
              $"Freeze={FreezeOn} status={InkStatus}");
        SetPptModeForTest(false);

        SetBoardFromUi(true);
        ToggleFreezeFromUi();
        check("② 白板中拒绝进入定格",
              !FreezeOn && InkStatus == "仅桌面批注可用",
              $"Freeze={FreezeOn} status={InkStatus}");
        SetBoardFromUi(false);

        string src = Path.Combine(dir, "freeze-source.pdf");
        MakePdfExportSample(src);
        string err = OpenPdfDocument(src);
        check("③ 测试文档已打开", err == null && DocView.IsOpen, err ?? $"{DocView.Count} 页");
        SettleFrames(120);
        ToggleFreezeFromUi();
        check("④ 文档模式拒绝进入定格",
              !FreezeOn && InkStatus == "仅桌面批注可用",
              $"Freeze={FreezeOn} status={InkStatus}");
        CloseDocument(false);

        FreezeResetDesktopState();
        Doc.AddStroke(PdfTestPen(300, 300, new Color4(0f, 0f, 0f, 1f)));
        bool started = StartReplayForTest();
        ToggleFreezeFromUi();
        check("⑤ 回放中拒绝进入定格",
              started && ReplayActive && !FreezeOn && InkStatus == "仅桌面批注可用",
              $"replay={ReplayActive} freeze={FreezeOn} status={InkStatus}");
        StopReplayForTest("freezetest");
        FreezeResetDesktopState();
    }

    private void FreezeAutoExitChecks(Action<string, bool, string> check, string dir)
    {
        FreezeResetDesktopState();

        ToggleFreezeFromUi();
        bool inBoard = FreezeOn;
        SetBoardFromUi(true);
        check("① 开白板自动解锁笔迹", inBoard && !FreezeOn && BoardOn,
              $"进入={inBoard} Freeze={FreezeOn} Board={BoardOn}");
        SetBoardFromUi(false);

        ToggleFreezeFromUi();
        bool inPass = FreezeOn;
        SetPassThroughFromUi(true);
        check("② 进穿透自动解锁笔迹", inPass && !FreezeOn && PassThrough,
              $"进入={inPass} Freeze={FreezeOn} Pass={PassThrough}");
        SetPassThroughFromUi(false);

        ToggleFreezeFromUi();
        bool inPpt = FreezeOn;
        SetPptModeForTest(true);
        check("③ 进 PPT 自动解锁笔迹", inPpt && !FreezeOn && PptMode,
              $"进入={inPpt} Freeze={FreezeOn} Ppt={PptMode}");
        SetPptModeForTest(false);

        string src = Path.Combine(dir, "freeze-auto-source.pdf");
        MakePdfExportSample(src);
        ToggleFreezeFromUi();
        bool inDoc = FreezeOn;
        string err = OpenPdfDocument(src);
        check("④ 打开文档自动解锁笔迹",
              inDoc && err == null && !FreezeOn && DocView.IsOpen,
              $"进入={inDoc} err={err ?? "ok"} Freeze={FreezeOn} Doc={DocView.IsOpen}");
        CloseDocument(false);

        FreezeResetDesktopState();
        Doc.AddStroke(PdfTestPen(320, 320, new Color4(0f, 0f, 0f, 1f)));
        ToggleFreezeFromUi();
        bool inReplay = FreezeOn;
        bool started = StartReplayForTest();
        check("⑤ 进回放自动解锁笔迹",
              inReplay && started && !FreezeOn && ReplayActive,
              $"进入={inReplay} replay={ReplayActive} Freeze={FreezeOn}");
        StopReplayForTest("freezetest");
        FreezeResetDesktopState();
    }

    private void FreezeDocCamChecks(Action<string, bool, string> check)
    {
        FreezeResetDesktopState();
        DocCam.EnterForTest();
        DocCam.SetFakeLiveForTest(new byte[4 * 4 * 4], 4, 4);
        ToggleFreezeFromUi();
        check("① 展台模式定格仍转发展台冻结",
              DocCam.Active && DocCam.Frozen && !FreezeOn,
              $"Active={DocCam.Active} Frozen={DocCam.Frozen} Freeze={FreezeOn}");
        ToggleFreezeFromUi();
        check("② 展台再点恢复实时画面",
              DocCam.Active && !DocCam.Frozen && !FreezeOn,
              $"Frozen={DocCam.Frozen} Freeze={FreezeOn}");

        FreezeResetDesktopState();
        ToggleFreezeFromUi();
        bool was = FreezeOn;
        DocCam.EnterForTest();
        NotifyDocCamStateChanged();
        check("③ 进展台自动解锁笔迹",
              was && !FreezeOn && DocCam.Active,
              $"进入={was} Freeze={FreezeOn} Active={DocCam.Active}");
        DocCam.Close(this, restorePage: false);
        FreezeResetDesktopState();
    }

    private void FreezeNavChecks(Action<string, bool, string> check)
    {
        FreezeResetDesktopState();
        float screenH = _windows.Count > 0 ? _windows[0].Height : _virtualH;
        float upStep = screenH / 10f;
        float pageStep = screenH * 0.85f;
        float x0 = ViewOffsetX;

        RunActionForTest(KeyAction.NudgeUp);
        check("① 非定格桌面 ↑ 挪 1/10 屏（不卡第一屏）",
              ViewOffsetY > 0f && Math.Abs(ViewOffsetY - upStep) < 2f,
              $"{ViewOffsetY:F1}（应 {upStep:F1}）");
        RunActionForTest(KeyAction.NudgeDown);
        check("② ↓ 挪回第一屏", Math.Abs(ViewOffsetY) < 2f, $"{ViewOffsetY:F1}");

        RunActionForTest(KeyAction.FlipPageUp);
        check("③ PageUp 挪 0.85 屏",
              Math.Abs(ViewOffsetY - pageStep) < 2f,
              $"{ViewOffsetY:F1}（应 {pageStep:F1}）");
        RunActionForTest(KeyAction.FlipPageDown);
        check("④ PageDown 挪回第一屏", Math.Abs(ViewOffsetY) < 2f, $"{ViewOffsetY:F1}");

        Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(0x21), IntPtr.Zero);
        SettleFrames(80);
        check("⑤ 窗口 WM_KEYDOWN PageUp 也挪 0.85 屏",
              Math.Abs(ViewOffsetY - pageStep) < 2f, $"{ViewOffsetY:F1}");
        Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(0x22), IntPtr.Zero);
        SettleFrames(80);
        check("⑥ 窗口 WM_KEYDOWN PageDown 挪回", Math.Abs(ViewOffsetY) < 2f, $"{ViewOffsetY:F1}");

        for (int i = 0; i < 5; i++) RunActionForTest(KeyAction.FlipPageUp);
        check("⑦ 向上空白至少延展 3 屏",
              ViewOffsetY >= 3f * _virtualH - 2f, $"{ViewOffsetY:F1}（应 ≥ {3f * _virtualH:F0}）");
        JumpCameraTo(0f);
        for (int i = 0; i < 5; i++) RunActionForTest(KeyAction.FlipPageDown);
        check("⑧ 向下空白至少延展 3 屏",
              ViewOffsetY <= -3f * _virtualH + 2f, $"{ViewOffsetY:F1}（应 ≤ {-3f * _virtualH:F0}）");
        check("⑨ 纵向导航不动横向相机", Math.Abs(ViewOffsetX - x0) < 0.01f, $"{ViewOffsetX:F1}");

        JumpCameraTo(0f);
        float cam = ViewOffsetY;
        var st = PdfTestPen(300, 300, new Color4(1f, 0f, 0f, 1f));
        Doc.AddStroke(st);
        Doc.SelectOnly(new[] { st });
        float sy0 = st.WorldBounds.MinY;
        RunActionForTest(KeyAction.NudgeUp);
        check("⑩ 有选中对象时 ↑ 仍微调笔迹（不挪画布）",
              Math.Abs(ViewOffsetY - cam) < 0.01f && Math.Abs(st.WorldBounds.MinY - (sy0 - 1f)) < 1.5f,
              $"cam={ViewOffsetY:F1} y={sy0:F1}→{st.WorldBounds.MinY:F1}");
        Doc.Selected.Clear();
        FreezeResetDesktopState();
    }

    private void FreezeForwardChecks(Action<string, bool, string> check, string dir)
    {
        Process target = null;
        try
        {
            string log = Path.Combine(dir, $"freeze-target-{Environment.ProcessId}.txt");
            File.WriteAllText(log, "");
            var psi = new ProcessStartInfo(Environment.ProcessPath, $"--clicktarget \"{log}\"")
            {
                UseShellExecute = false,
            };
            target = Process.Start(psi);
            if (target == null) { check("① 下层窗口进程就绪", false, "无法启动 --clicktarget"); return; }
            for (int i = 0; i < 120 && !ReadTextShared(log, 200).Contains("ready"); i++)
                Thread.Sleep(50);
            bool ready = ReadTextShared(log, 200).Contains("ready");
            check("① 下层窗口进程就绪", ready, log);
            if (!ready) return;

            FreezeResetDesktopState();
            const int tx = 330, ty = 280;          // --clicktarget 窗口内部
            SendMouse(tx, ty, 0);
            SettleFrames(80);
            ToggleFreezeFromUi();
            check("② 进入定格（钉住笔迹）", FreezeOn, $"FreezeOn={FreezeOn}");
            float y0 = ViewOffsetY, x0 = ViewOffsetX;
            IntPtr Wheel(int delta) => new((long)(ushort)(short)delta << 16);

            HandleWheel(Wheel(-120));
            Thread.Sleep(200);                    // 等子进程处理完再读（读文件会占共享锁，别边读边等写）
            string text1 = ReadTextShared(log, 200);
            check("③ 定格中滚轮锁死画布并转发底层",
                  FreezeOn && Math.Abs(ViewOffsetY - y0) < 0.01f && Math.Abs(ViewOffsetX - x0) < 0.01f
                  && text1.Contains("wheel:-120"),
                  $"cam=({ViewOffsetX:F1},{ViewOffsetY:F1}) 转发={text1.Contains("wheel:-120")}");

            var selStroke = PdfTestPen(350, 350, new Color4(0f, 0f, 1f, 1f));
            Doc.AddStroke(selStroke);
            Doc.SelectOnly(new[] { selStroke });
            float sx0 = selStroke.WorldBounds.MinX, sy0 = selStroke.WorldBounds.MinY;

            int[] keys = { 0x26, 0x28, 0x21, 0x22, 0x25, 0x27 };
            foreach (int vk in keys)
                Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(vk), IntPtr.Zero);
            SettleFrames(120);
            Thread.Sleep(200);                    // 同上：等子进程把六键日志写完再读
            string text2 = ReadTextShared(log, 200);
            bool allKeys = true;
            foreach (int vk in keys)
                if (!text2.Contains($"keydown:{vk}") || !text2.Contains($"keyup:{vk}")) allKeys = false;
            check("④ 定格中↑↓←→/翻页键锁死画布与选中对象并转发底层",
                  FreezeOn && Math.Abs(ViewOffsetY - y0) < 0.01f && Math.Abs(ViewOffsetX - x0) < 0.01f
                  && Math.Abs(selStroke.WorldBounds.MinX - sx0) < 0.01f
                  && Math.Abs(selStroke.WorldBounds.MinY - sy0) < 0.01f
                  && allKeys,
                  $"cam=({ViewOffsetX:F1},{ViewOffsetY:F1}) 选中位移=({selStroke.WorldBounds.MinX - sx0:F1},{selStroke.WorldBounds.MinY - sy0:F1}) 六键转发={allKeys}");

            bool lrKeys = text2.Contains("keydown:37") && text2.Contains("keyup:37")
                && text2.Contains("keydown:39") && text2.Contains("keyup:39");
            check("④b 定格中 ←/→（0x25/0x27）同样转发且画布不动",
                  FreezeOn && Math.Abs(ViewOffsetX - x0) < 0.01f && Math.Abs(ViewOffsetY - y0) < 0.01f && lrKeys,
                  $"cam=({ViewOffsetX:F1},{ViewOffsetY:F1}) ←→转发={lrKeys}");
            Doc.Selected.Clear();

            var clearBinding = Keys.Find(KeyScope.Annotation, KeyAction.Clear);
            var oldClear = clearBinding.Chord;
            bool oldDirty = Keys.Dirty;
            bool ctrlUpSet = Keys.TrySet(KeyScope.Annotation, KeyAction.Clear,
                new KeyChord(KeyChord.ModCtrl, 0x26 /*Up*/), out string ctrlUpErr);
            int upBefore = FreezeCountOf(ReadTextShared(log, 200), "keydown:38");
            int strokesBefore = Doc.Strokes.Count;
            bool ctrlUpHandled = ctrlUpSet && HandleKeyDownForTest(0x26, KeyChord.ModCtrl);
            bool ctrlUpCleared = Doc.Strokes.Count == 0;
            SettleFrames(80);
            Thread.Sleep(150);
            int upAfter = FreezeCountOf(ReadTextShared(log, 200), "keydown:38");
            check("④c 定格态 Ctrl+Up 自定义清屏：归批注快捷键不转发底层",
                  ctrlUpSet && ctrlUpHandled && ctrlUpCleared && upAfter == upBefore
                  && Math.Abs(ViewOffsetX - x0) < 0.01f && Math.Abs(ViewOffsetY - y0) < 0.01f,
                  $"绑定={ctrlUpSet}({ctrlUpErr}) 处理={ctrlUpHandled} 清屏={ctrlUpCleared}({strokesBefore}→{Doc.Strokes.Count}) 转发增量={upAfter - upBefore}");
            if (oldClear.IsValid) Keys.TrySet(KeyScope.Annotation, KeyAction.Clear, oldClear, out _);
            Keys.Dirty = oldDirty;

            ToggleFreezeFromUi();
            check("⑤ 退出定格保持画布不动", !FreezeOn && Math.Abs(ViewOffsetY - y0) < 0.01f,
                  $"FreezeOn={FreezeOn} cam={ViewOffsetY:F1}");
            float beforeWheel = ViewOffsetY;
            HandleWheel(Wheel(-120));
            check("⑥ 解锁后滚轮回到桌面挪画布",
                  Math.Abs(ViewOffsetY - (beforeWheel - 72f * DpiScale)) < 2f,
                  $"{beforeWheel:F1} → {ViewOffsetY:F1}");
            int pgBefore = FreezeCountOf(ReadTextShared(log, 200), "keydown:33");
            float yAfterWheel = ViewOffsetY;
            Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(0x21), IntPtr.Zero);
            SettleFrames(80);
            Thread.Sleep(150);
            int pgAfter = FreezeCountOf(ReadTextShared(log, 200), "keydown:33");
            check("⑦ 非定格 PageUp 仍挪画布且不转发底层",
                  Math.Abs(ViewOffsetY - (yAfterWheel + _windows[0].Height * 0.85f)) < 2f
                  && pgAfter == pgBefore,
                  $"{yAfterWheel:F1} → {ViewOffsetY:F1} 转发增量={pgAfter - pgBefore}");
            FreezeResetDesktopState();
        }
        finally
        {
            if (target != null)
            {
                try
                {
                    if (!target.HasExited) target.Kill();
                    target.WaitForExit(2000);
                }
                catch { /* 清理点击目标进程失败不影响判据 */ }
            }
        }
    }

    private static int FreezeCountOf(string text, string needle)
    {
        int n = 0, i = 0;
        while (!string.IsNullOrEmpty(text) && (i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0)
        {
            n++;
            i += needle.Length;
        }
        return n;
    }
}
