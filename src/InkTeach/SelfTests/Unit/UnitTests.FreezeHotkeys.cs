// [职责] 定格临时全局热键表纯逻辑回归：默认批注快捷键纳入、改键实时反映、排除导航/裸键/全局冲突。
// [测试] --unittest

using System.Collections.Generic;
using System.Linq;
using InkEngine;

namespace InkTeach;

internal static class UnitTestsFreezeHotkeys
{
    /// <summary>
    /// 2026-12-29：定格临时全局表必须纳入默认批注快捷键（清屏/工具/撤销/重做/定格等），
    /// 并实时跟随自定义改键（含把 Ctrl+Up 绑定成清屏）；撤销/重做不设 MOD_NOREPEAT。
    /// </summary>
    [UnitTest]
    internal static void BuildFreezeHotkeys_IncludesAnnotationActionsAndRespectsCustomKeyMap()
    {
        var keys = KeyMap.Default();
        var table = InkEngine.InkEngine.BuildFreezeHotkeys(keys);

        bool Has(uint mod, uint vk, KeyAction act, bool? noRepeat = null)
            => table.Any(e => e.Mod == mod && e.Vk == vk && e.Act == act
                              && (noRepeat == null || e.NoRepeat == noRepeat.Value));

        const uint Ctrl = InkEngine.Native.MOD_CONTROL;
        const uint Alt = InkEngine.Native.MOD_ALT;
        const uint Shift = InkEngine.Native.MOD_SHIFT;

        Check.True(Has(Ctrl, 0x50, KeyAction.ToolPen, true), "缺 ToolPen Ctrl+P");
        Check.True(Has(Ctrl, 0x45, KeyAction.ToolEraser, true), "缺 ToolEraser Ctrl+E");
        Check.True(Has(Ctrl | Shift, 0x43, KeyAction.Clear, true), "缺 Clear Ctrl+Shift+C");
        Check.True(Has(Ctrl, 0x5A, KeyAction.Undo, false), "缺 Undo Ctrl+Z 或误带 MOD_NOREPEAT");
        Check.True(Has(Ctrl, 0x59, KeyAction.Redo, false), "缺 Redo Ctrl+Y 或误带 MOD_NOREPEAT");
        Check.True(Has(Ctrl | Shift, 0x5A, KeyAction.Redo, false), "缺 Redo Ctrl+Shift+Z");
        Check.True(Has(Ctrl, 0x51, KeyAction.ToggleFreeze, true), "缺 ToggleFreeze Ctrl+Q");
        Check.True(Has(Ctrl, 0x41, KeyAction.SelectAll, true), "缺 SelectAll Ctrl+A");
        Check.True(Has(Ctrl, 0x56, KeyAction.Paste, true), "缺 Paste Ctrl+V");
        Check.True(Has(Ctrl, 0x43, KeyAction.Copy, true), "缺 Copy Ctrl+C");
        Check.True(Has(Ctrl | Shift, 0x41, KeyAction.ToolCapture, true), "缺 ToolCapture Ctrl+Shift+A");
        Check.True(Has(Ctrl, 0x42, KeyAction.ToggleBoard, true), "缺 ToggleBoard Ctrl+B");

        // 自定义改键：清屏 → Ctrl+Alt+X；画笔 → F6；动态表必须立刻反映新键并移除旧键。
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.Clear,
            new KeyChord(KeyChord.ModCtrl | KeyChord.ModAlt, 0x58), out string e1), "改键失败：" + e1);
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.ToolPen,
            new KeyChord(0, 0x75 /*F6*/), out string e2), "改 F6 失败：" + e2);
        var custom = InkEngine.InkEngine.BuildFreezeHotkeys(keys);
        Check.True(custom.Any(e => e.Mod == (Ctrl | Alt) && e.Vk == 0x58 && e.Act == KeyAction.Clear),
            "新清屏键 Ctrl+Alt+X 未进表");
        Check.True(!custom.Any(e => e.Act == KeyAction.Clear && e.Mod == (Ctrl | Shift) && e.Vk == 0x43),
            "改键后旧清屏键 Ctrl+Shift+C 仍在表");
        Check.True(custom.Any(e => e.Mod == 0 && e.Vk == 0x75 && e.Act == KeyAction.ToolPen && e.NoRepeat),
            "F6 画笔未进表");
        Check.True(!custom.Any(e => e.Act == KeyAction.ToolPen && e.Vk == 0x50),
            "改键后旧 Ctrl+P 仍在表");

        // Ctrl+Up 绑定清屏：不是画布导航动作 → 动态纳入，不能被排除。
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.Clear,
            new KeyChord(KeyChord.ModCtrl, 0x26 /*Up*/), out string e3), "Ctrl+Up 绑清屏失败：" + e3);
        var ctrlUp = InkEngine.InkEngine.BuildFreezeHotkeys(keys);
        Check.True(ctrlUp.Any(e => e.Mod == Ctrl && e.Vk == 0x26 && e.Act == KeyAction.Clear),
            "Ctrl+Up 清屏未进表");
    }

    /// <summary>
    /// 2026-12-29：定格临时全局表排除裸字母/裸方向/裸翻页、画布导航动作与全局热键冲突；
    /// 只允许带 Ctrl/Alt 或 F1–F24，且组合不重复。
    /// </summary>
    [UnitTest]
    internal static void BuildFreezeHotkeys_ExcludesNavBareKeysAndGlobalConflicts()
    {
        var keys = KeyMap.Default();
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.ToolPen,
            new KeyChord(0, 0x50 /*P*/), out string e1), "裸 P 改键失败：" + e1);
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.Clear,
            new KeyChord(KeyChord.ModCtrl | KeyChord.ModAlt | KeyChord.ModShift, 0x54 /*T*/),
            out string e2), "全局冲突键改键失败：" + e2);
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.NudgeUpFar,
            new KeyChord(KeyChord.ModCtrl, 0x26 /*Up*/), out string e3), "导航动作改 Ctrl+Up 失败：" + e3);
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.Copy,
            new KeyChord(KeyChord.ModShift, 0x58 /*X*/), out string e4), "Shift+X 改键失败：" + e4);
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.ToggleFreeze,
            new KeyChord(0, 0x77 /*F8*/), out string e5), "F8 改键失败：" + e5);

        var table = InkEngine.InkEngine.BuildFreezeHotkeys(keys);
        const uint Ctrl = InkEngine.Native.MOD_CONTROL;
        const uint Alt = InkEngine.Native.MOD_ALT;
        const uint Shift = InkEngine.Native.MOD_SHIFT;

        Check.True(!table.Any(e => e.Act == KeyAction.ToolPen), "裸字母 P 不应进表");
        Check.True(!table.Any(e => e.Act == KeyAction.Copy), "仅 Shift 修饰的键不应进表");
        Check.True(!table.Any(e => e.Act == KeyAction.Clear), "与全局热键冲突的组合不应进表");
        Check.True(table.Any(e => e.Mod == 0 && e.Vk == 0x77 && e.Act == KeyAction.ToggleFreeze),
            "功能键 F8 应允许进表");

        KeyAction[] navActions =
        {
            KeyAction.NudgeLeft, KeyAction.NudgeRight, KeyAction.NudgeUp, KeyAction.NudgeDown,
            KeyAction.NudgeLeftFar, KeyAction.NudgeRightFar, KeyAction.NudgeUpFar, KeyAction.NudgeDownFar,
            KeyAction.FlipPageUp, KeyAction.FlipPageDown,
            KeyAction.PptPrev, KeyAction.PptNext, KeyAction.PanUp, KeyAction.PanDown,
        };
        foreach (var a in navActions)
            Check.True(!table.Any(e => e.Act == a), $"画布导航动作 {a} 不应进表");

        Check.True(table.All(e => e.Mod != 0 || (e.Vk >= 0x70 && e.Vk <= 0x87)),
            "表里出现了不带修饰键的非功能键（会抢底层打字/翻页）");
        Check.True(!table.Any(e => e.Mod == (Ctrl | Alt | Shift) && e.Vk == 0x54),
            "与常驻全局热键 Ctrl+Alt+Shift+T 重复");

        var pairs = new HashSet<(uint Mod, uint Vk)>();
        foreach (var e in table)
            Check.True(pairs.Add((e.Mod, e.Vk)), $"定格临时热键表有重复组合：{e.Mod}/{e.Vk:X2}");
    }

    /// <summary>独立「切换颜色」三态：默认同画笔键 / 自定义独立键 / 显式清空落盘 "None" 并在重启后保持关闭。</summary>
    [UnitTest]
    internal static void CycleColor_ThreeStates_AndPersistence()
    {
        var keys = KeyMap.Default();
        var b = keys.Find(KeyScope.Annotation, KeyAction.CycleColor);
        Check.True(b != null && b.FollowDefaultImplicit && b.IsDefault && !b.Chord.IsValid, "CycleColor 默认应为隐式跟随态");
        Check.True(keys.ToolKeyCyclesColor, "默认状态画笔键应继续循环换色");

        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.CycleColor,
            new KeyChord(KeyChord.ModAlt, 0x43 /*C*/), out string err), "绑 Alt+C 失败：" + err);
        Check.True(!keys.ToolKeyCyclesColor && !b.IsDefault, "绑独立键后画笔键不得再换色");
        Check.True(InkEngine.InkEngine.BuildFreezeHotkeys(keys).Any(e => e.Act == KeyAction.CycleColor),
            "独立换色键应进入临时全局热键表");

        Check.True(keys.TryClear(KeyScope.Annotation, KeyAction.CycleColor), "清空 CycleColor 失败");
        Check.True(!keys.ToolKeyCyclesColor && b.ExplicitCleared && !b.IsDefault, "清空后应关闭同键换色且记为非默认");

        string tmp = Path.Combine(SelfTestTemp.Root, "cycle-color-" + Guid.NewGuid().ToString("N") + ".json");
        string oldOverride = InkSettings.PathOverride;
        try
        {
            InkSettings.PathOverride = tmp;
            Check.True(InkSettings.TrySave(keys, null, null, out string saveErr), "保存失败：" + saveErr);
            Check.True(File.ReadAllText(tmp).Contains("\"Annotation.CycleColor\": \"None\""), "清空应写盘 None");
            var reloaded = KeyMap.Default();
            var warns = InkSettings.Load(reloaded);
            Check.Equal(0, warns.Count, "加载不应报警");
            Check.True(!reloaded.ToolKeyCyclesColor && reloaded.Find(KeyScope.Annotation, KeyAction.CycleColor).ExplicitCleared,
                "重启读回后应仍保持关闭同键换色");
        }
        finally
        {
            InkSettings.PathOverride = oldOverride;
            try { File.Delete(tmp); } catch { /* 有意忽略：清理临时测试文件 */ }
        }

        keys.ResetToDefault(KeyScope.Annotation, KeyAction.CycleColor);
        Check.True(keys.ToolKeyCyclesColor && b.IsDefault && !b.ExplicitCleared, "恢复默认应回到同画笔键");
    }
}
