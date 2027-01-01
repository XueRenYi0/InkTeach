// [职责] 「穿透 / 全局生效」小框的整张对照表：14 行 × 8 种键位状态，逐格验"点了有变化、勾了真能用"。
// [测试] --unittest GlobalScope

using System.Text;
using InkEngine;
using InkUi;

namespace InkTeach;

internal static class UnitTestsGlobalScope
{
    private enum KeyState { 出厂, 没键, 单字母, F键, 同自己的全局键, 同别的全局键, 同另一勾选行, 被别的程序占着 }

    private static readonly KeyChord Free = Chord("Ctrl+Alt+Shift+9");
    private static KeyChord Chord(string text)
    {
        Check.True(KeyChord.TryParse(text, out var c, out string err), err);
        return c;
    }

    /// <summary>一套真引擎 + 真设置页；系统注册那一步换成"哪些组合被占着"的名单。</summary>
    private static (InkEngine.InkEngine E, FullUi Ui, HashSet<KeyChord> Taken) Open()
    {
        var e = new InkEngine.InkEngine { _virtualW = 1920, _virtualH = 1080 };
        var taken = new HashSet<KeyChord>();
        e.PromotedForTest.TakenForTest = taken.Contains;
        var ui = new FullUi();
        ui.Attach(new UiHost(e, new RectF { MaxX = 1920f, MaxY = 1080f }, 1f));
        ui.OpenSettingsPageForTest();
        ui.SettingsSetCategoryForTest(5);
        return (e, ui, taken);
    }

    private static void Arrange(InkEngine.InkEngine e, HashSet<KeyChord> taken, KeyAction row, KeyState state)
    {
        var key = e.Keys.Find(KeyScope.Annotation, row);
        switch (state)
        {
            case KeyState.没键: Check.True(e.ClearHotkeyFromUi(false, row, out string err), err); break;
            case KeyState.单字母: key.Chord = Chord("G"); break;
            case KeyState.F键: key.Chord = Chord("F8"); break;
            case KeyState.同自己的全局键:
                key.Chord = Chord("Ctrl+Alt+Shift+6");
                if (e.Keys.Find(KeyScope.Global, row) is { } own) own.Chord = key.Chord;
                break;
            case KeyState.同别的全局键: key.Chord = e.Keys.Find(KeyScope.Global, KeyAction.Quit).Chord; break;
            case KeyState.同另一勾选行:
                var other = row == KeyAction.ToggleFreeze ? KeyAction.Clear : KeyAction.ToggleFreeze;
                e.Keys.Find(KeyScope.Annotation, other).Chord = key.Chord = Chord("Ctrl+Alt+7");
                e.SetUiPref($"hotkey.global.{other}", "1");
                break;
            case KeyState.被别的程序占着:
                if (!key.Chord.IsValid) key.Chord = Chord("Ctrl+Alt+5");
                taken.Add(key.Chord);
                break;
        }
    }

    [UnitTest]
    internal static void GlobalScope_EveryRowEveryKeyState_ClickChangesRowAndTickWorks()
    {
        Check.Equal(14, FullUi.HotkeyScopeActionsForTest.Length);
        var table = new StringBuilder();
        foreach (var row in FullUi.HotkeyScopeActionsForTest)
            foreach (var state in Enum.GetValues<KeyState>())
            {
                var (e, ui, taken) = Open();
                Arrange(e, taken, row, state);
                string at = $"{KeyMap.Describe(row)} × {state}";
                string Look() => ui.HotkeyScopeMarkForTest(row) + "|" + ui.HotkeyScopeTextForTest(row);

                string before = Look();
                bool already = ui.HotkeyScopeMarkForTest(row) == "✓";
                bool hasOwnGlobal = e.Keys.Find(KeyScope.Global, row) != null;
                Check.True(already == (state == KeyState.同自己的全局键 && hasOwnGlobal), $"{at}：没点之前只有已经全局的才显示勾，{before}");
                ui.ClickHotkeyScopeForTest(row);
                string after = Look();
                Check.True(before != after, $"{at}：点了一下这一行没变化：{before}");
                table.AppendLine($"{at,-24} {before}  →  {after}");

                if (already) continue;             // 上面那组已经占着同一个键，不重复注册
                bool needKey = state is KeyState.没键 or KeyState.单字母 or KeyState.同别的全局键 or KeyState.同另一勾选行
                    or KeyState.被别的程序占着 || (row == KeyAction.CycleColor && state == KeyState.出厂);
                Check.True(ui.HotkeyRecordingActiveForTest == needKey, $"{at}：{(needKey ? "应当场开始录键" : "应直接勾上")}，{after}");
                if (needKey)
                {
                    ui.HandleUiKey((int)Free.Vk, true, true, true, false);
                    Check.True(!ui.HotkeyRecordingActiveForTest, $"{at}：录到能用的键就该结束录入，{Look()}");
                }
                Check.Equal("✓", ui.HotkeyScopeMarkForTest(row));
                Check.True(e.PromotedForTest.IsLive(row), $"{at}：勾上了就必须真的注册着");
                foreach (bool ppt in new[] { false, true })
                    foreach (bool pass in new[] { true, false })
                        CheckWorks(e, row, ppt, pass, at);

                ui.ClickHotkeyScopeForTest(row);   // 再点一下：取消勾选，键留着，注册放掉
                Check.Equal("", ui.HotkeyScopeMarkForTest(row));
                Check.True(!e.PromotedForTest.IsLive(row) && e.GetHotkeyViewForUi(false, row).IsBound, $"{at}：取消勾选不许丢键");
            }
        if (Environment.GetEnvironmentVariable("INK_SCOPE_TABLE") is string path && path.Length > 0)
            File.WriteAllText(path, table.ToString());
    }

    /// <summary>勾上的键真按一次（走 WM_HOTKEY 那条路），看动作有没有发生。</summary>
    private static void CheckWorks(InkEngine.InkEngine e, KeyAction row, bool ppt, bool pass, string at)
    {
        if (e.FreezeOn) e.ToggleFreezeFromUi();
        if (e.BoardOn) e.SetBoardFromUi(false);
        e.CancelCapture();
        e.SetPptModeForTest(ppt);
        e.Tool = Tool.Marquee;
        if (row is KeyAction.ToolMarquee or KeyAction.CycleColor) e.Tool = Tool.Pen;
        e.SetPassThrough(pass);
        e.Doc.Clear();
        var s = new Stroke { Tool = Tool.Pen, Kind = StrokeKind.Freehand, Color = new(0f, 0f, 0f, 1f), Width = 4f };
        s.AddPoint(10f, 10f, 1f, 0);
        s.AddPoint(90f, 90f, 1f, 8);
        e.Doc.AddStroke(s);
        if (row == KeyAction.Redo) e.UndoFromUi();
        if (row == KeyAction.Copy) e.Doc.Selected.Add(s);
        var color = e.CurrentColor;
        int strokes = e.Doc.Strokes.Count;
        var chord = e.Keys.Find(KeyScope.Annotation, row).Chord;

        e.HandleHotkeyForTest(e.PromotedForTest.IdOf(row));

        string where = $"{at}（{chord}，{(ppt ? "放映" : "桌面")}，{(pass ? "穿透" : "批注")}）";
        void Tool_(params Tool[] want) => Check.True(Array.IndexOf(want, e.Tool) >= 0 && !e.PassThrough, $"{where}：工具 {e.Tool}，穿透 {e.PassThrough}");
        switch (row)
        {
            case KeyAction.ToolPen: Tool_(Tool.Pen); break;
            case KeyAction.ToolHighlighter: Tool_(Tool.Highlighter); break;
            case KeyAction.ToolLaser: Tool_(Tool.Laser); break;
            case KeyAction.ToolEraser: Tool_(Tool.Eraser, Tool.PixelEraser); break;
            case KeyAction.ToolMarquee: Tool_(Tool.Marquee); break;
            case KeyAction.ToolCapture: Tool_(Tool.Capture); break;
            case KeyAction.CycleColor: Tool_(Tool.Pen); Check.True(!Same(color, e.CurrentColor), $"{where}：颜色没换"); break;
            case KeyAction.ToggleBoard: Check.True(e.BoardOn && !e.PassThrough, $"{where}：白板没开"); break;
            // 定格只在桌面批注里有意义；放映里按它会在屏幕上说明"仅桌面批注可用"。
            case KeyAction.ToggleFreeze: Check.True(e.FreezeOn == !ppt, $"{where}：定格 {e.FreezeOn}"); break;
            case KeyAction.Clear: case KeyAction.Undo: Check.Equal(strokes - 1, e.Doc.Strokes.Count); break;
            case KeyAction.Redo: Check.Equal(strokes + 1, e.Doc.Strokes.Count); break;
            case KeyAction.Copy: Check.True(ClipboardInk.TryGetObjectsWithRaw(out var got, out _) && got.Count == 1, $"{where}：剪贴板里没有笔迹"); break;
            case KeyAction.Paste: Check.Equal(strokes + 1, e.Doc.Strokes.Count); break;
        }
        static bool Same(Vortice.Mathematics.Color4 a, Vortice.Mathematics.Color4 b) => a.R == b.R && a.G == b.G && a.B == b.B;
    }

    [UnitTest]
    internal static void GlobalScope_RecordingEdges_NoHalfChangedKey()
    {
        var (e, ui, taken) = Open();
        bool Press(int vk, bool ctrl = false, bool alt = false) => ui.HandleUiKey(vk, ctrl, false, alt, false);
        HotkeyView View(KeyAction a) => e.GetHotkeyViewForUi(false, a);
        string Text(KeyAction a) => ui.HotkeyScopeTextForTest(a);

        // 单键、撞键、被占：都留在录入里，原因写在这一行；Esc 后键和勾都是原样
        e.Keys.Find(KeyScope.Annotation, KeyAction.ToolLaser).Chord = Chord("L");
        taken.Add(Chord("Ctrl+Alt+8"));
        foreach (var (vk, ctrl, alt, why) in new[] { ((int)'K', false, false, "单键"), ('P', true, false, "占用"), ('8', true, true, "其他程序"), (0x7B, false, false, "F12") })
        {
            ui.ClickHotkeyScopeForTest(KeyAction.ToolLaser);
            Press(vk, ctrl, alt);
            Check.True(ui.HotkeyRecordingActiveForTest && Text(KeyAction.ToolLaser).Contains(why), $"{why}：{Text(KeyAction.ToolLaser)}");
            Press(0x1B);
            Check.Equal("L", View(KeyAction.ToolLaser).ChordText);
            Check.True(!View(KeyAction.ToolLaser).AnnotationGlobal && e.GetUiPref("hotkey.global.ToolLaser") == null, $"{why}：不许留下半截勾选");
        }

        // 已经勾着的行从键位胶囊重录一个不能用的：原因也写在这一行，旧键继续生效
        ui.ClickHotkeyScopeForTest(KeyAction.Clear);
        Check.Equal("✓", ui.HotkeyScopeMarkForTest(KeyAction.Clear));
        int clearRow = 7 + Array.IndexOf(FullUi.HotkeyScopeActionsForTest, KeyAction.Clear);
        ui.StartHotkeyRecordingForTest(clearRow);
        Press('8', true, true);
        Check.True(Text(KeyAction.Clear).Contains("其他程序") && e.PromotedForTest.IsLive(KeyAction.Clear), Text(KeyAction.Clear));
        Press(0x1B);
        Check.Equal("Ctrl+Shift+C", View(KeyAction.Clear).ChordText);

        // 待勾选状态：换行、清空、恢复默认、滚出视线、换页、再点一下都要作废
        void Pending(Action leave, string what)
        {
            ui.SettingsSetCategoryForTest(5);
            ui.RevealHotkeyScopeForTest(KeyAction.ToolLaser);
            ui.ClickHotkeyScopeForTest(KeyAction.ToolLaser);
            Check.True(ui.HotkeyRecordingActiveForTest, what);
            leave();
            bool wasOther = ui.HotkeyRecordingActiveForTest;
            Press('7', true, true);
            Check.True(!View(KeyAction.ToolLaser).AnnotationGlobal, $"{what}：之后按的键不许勾上激光笔");
            if (wasOther) Check.True(!View(KeyAction.ToolPen).AnnotationGlobal, $"{what}：普通录入不顺手勾");
            e.Keys.Find(KeyScope.Annotation, KeyAction.ToolLaser).Chord = Chord("L");
            e.ResetHotkeyFromUi(false, KeyAction.ToolPen, out _);
        }
        Pending(() => ui.StartHotkeyRecordingForTest(7), "改录画笔");
        Pending(() => ui.ClickHotkeyScopeForTest(KeyAction.ToolLaser), "再点一下");
        Pending(() => ui.SettingsSetCategoryForTest(0), "换页");
        Pending(() => ui.SetSettingsScrollForTest(100000f), "滚出视线");

        // 启动时键被占：勾显示成"!"，一行说明；对方放手后自己恢复
        taken.Add(View(KeyAction.Undo) is var u ? Chord(u.ChordText) : default);
        e.SetUiPref("hotkey.global.Undo", "1");
        e.ResetHotkeyFromUi(false, KeyAction.Redo, out _);         // 随便一步会触发重新注册
        Check.Equal("!", ui.HotkeyScopeMarkForTest(KeyAction.Undo));
        Check.True(Text(KeyAction.Undo).Contains("还没生效"), Text(KeyAction.Undo));
        taken.Clear();
        e.PromotedForTest.Suspend(IntPtr.Zero, true); e.StepPromotedForTest();
        Check.Equal("✓", ui.HotkeyScopeMarkForTest(KeyAction.Undo));
        Check.True(Text(KeyAction.Undo).Contains("撤销") && Text(KeyAction.Undo).Contains("接走"), "要说清别的软件会少掉撤销：" + Text(KeyAction.Undo));

        // 软件藏着（仅放映时显示）：键还给系统，勾不变；露面后收回
        e.BarIdleMode = BarIdleMode.PptOnlyTray;
        e.StepPromotedForTest();
        Check.True(!e.PromotedForTest.IsLive(KeyAction.Undo) && ui.HotkeyScopeMarkForTest(KeyAction.Undo) == "✓");
        e.SetPptModeForTest(true);
        e.StepPromotedForTest();
        Check.True(e.PromotedForTest.IsLive(KeyAction.Undo), "进放映要收回来");
        e.SetPptModeForTest(false);
        e.BarIdleMode = BarIdleMode.Off;

        // 恢复默认撞上别的行：拒绝并说明，不许两行同一个键
        Check.True(e.TrySetHotkeyFromUi(false, KeyAction.ToolPen, KeyChord.ModCtrl | KeyChord.ModAlt, '4', out string err), err);
        Check.True(e.TrySetHotkeyFromUi(false, KeyAction.ToolMarquee, KeyChord.ModCtrl, 'P', out err), err);
        Check.True(!e.ResetHotkeyFromUi(false, KeyAction.ToolPen, out err) && err.Contains("Ctrl+P"), err);

        // 全部恢复默认：勾和注册一起清掉
        e.ResetAllHotkeysFromUi();
        foreach (var a in FullUi.HotkeyScopeActionsForTest)
            Check.True(ui.HotkeyScopeMarkForTest(a) == "" && !e.PromotedForTest.IsLive(a), $"{a} 恢复默认后还勾着");
    }
}
