// [职责] L1 单测：截图贴当前白板页避让布局 + 全局热键默认/清空/落盘 + 两层冲突检测。
// [测试] --unittest

using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsCaptureHotkeys
{
    [UnitTest]
    internal static void CaptureBoardSamePagePlacement_EmptyBelowRightFullAndClamped()
    {
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1600f, MaxY = 900f };
        var basePlace = InkEngine.InkEngine.ComputeBoardCapturePlacement(vp, 300f, 200f, 1f, 1f);
        var empty = InkEngine.InkEngine.ComputeBoardSamePagePlacement(
            vp, Array.Empty<RectF>(), 300f, 200f, 1f, 1f);
        Check.Near(basePlace.X, empty.X, 0.01f, file: "空页应与贴新白板同位置");
        Check.Near(basePlace.Y, empty.Y, 0.01f, file: "空页应与贴新白板同位置");
        Check.Near(basePlace.Scale, empty.Scale, 0.001f, file: "空页缩放一致");

        // 下方避让：已有内容底 198 + gap 24 → y=222，保持水平居中。
        var below = InkEngine.InkEngine.ComputeBoardSamePagePlacement(
            vp, new[] { new RectF { MinX = 650f, MinY = 48f, MaxX = 950f, MaxY = 198f } },
            300f, 200f, 1f, 1f);
        Check.Near(650f, below.X, 0.5f, file: "下方避让保持居中");
        Check.Near(222f, below.Y, 0.5f, file: "下方避让留 24 间距");
        Check.True(below.Y >= 198f + 24f - 0.5f, "不得压住已有内容");

        // 右侧避让：已有内容高到下方放不下 → 贴到内容右侧空白。
        var right = InkEngine.InkEngine.ComputeBoardSamePagePlacement(
            vp, new[] { new RectF { MinX = 100f, MinY = 48f, MaxX = 500f, MaxY = 800f } },
            300f, 200f, 1f, 1f);
        Check.Near(524f, right.X, 0.5f, file: "右侧避让在内容右边留 24");
        Check.Near(basePlace.Y, right.Y, 0.5f, file: "右侧避让保持顶部对齐");
        Check.True(right.X + 300f <= vp.MaxX - 12f + 0.5f, "右侧候选不能出视口");

        // 满屏：居中轻微阶梯错开（按已有对象数错开），夹进视口。
        var full = InkEngine.InkEngine.ComputeBoardSamePagePlacement(
            vp, new[] { new RectF { MinX = 0f, MinY = 0f, MaxX = 1600f, MaxY = 900f } },
            300f, 200f, 1f, 1f);
        Check.Near(650f + 24f, full.X, 0.5f, file: "满屏居中 + 阶梯错开 X");
        Check.Near(350f + 24f, full.Y, 0.5f, file: "满屏居中 + 阶梯错开 Y");
        Check.True(full.X >= 12f - 0.01f && full.X + 300f <= vp.MaxX - 12f + 0.5f
                   && full.Y >= 12f - 0.01f && full.Y + 200f <= vp.MaxY - 12f + 0.5f,
                   "满屏错开结果必须夹进视口");

        // 小视口满屏：放大后阶梯错开必须被夹取在边界内。
        var small = new RectF { MinX = 0f, MinY = 0f, MaxX = 200f, MaxY = 150f };
        var clamped = InkEngine.InkEngine.ComputeBoardSamePagePlacement(
            small, new[] { new RectF { MinX = 0f, MinY = 0f, MaxX = 200f, MaxY = 150f } },
            300f, 200f, 1f, 1f);
        float dw = 300f * clamped.Scale, dh = 200f * clamped.Scale;
        Check.True(clamped.X >= 12f - 0.01f && clamped.X + dw <= small.MaxX - 12f + 0.5f
                   && clamped.Y >= 12f - 0.01f && clamped.Y + dh <= small.MaxY - 12f + 0.5f,
                   $"边界夹取失败：({clamped.X:F1},{clamped.Y:F1}) 尺寸 {dw:F1}×{dh:F1}");
    }

    [UnitTest]
    internal static void KeyMap_GlobalDefaults_ClearedPersistence_Roundtrip()
    {
        var map = KeyMap.Default();
        Check.Equal("Ctrl+Alt+Shift+P", map.Find(KeyScope.Global, KeyAction.ToolPen)?.Chord.ToString());
        Check.Equal("Ctrl+Alt+Shift+E", map.Find(KeyScope.Global, KeyAction.ToolEraser)?.Chord.ToString());
        Check.True(!map.Find(KeyScope.Global, KeyAction.ToggleBoard).Chord.IsValid, "全局白板默认未绑定");
        Check.True(!map.Find(KeyScope.Global, KeyAction.ToolCapture).Chord.IsValid, "全局截图默认未绑定");
        Check.Equal("Ctrl+P", map.Find(KeyScope.Annotation, KeyAction.ToolPen).Chord.ToString());
        Check.Equal("Ctrl+E", map.Find(KeyScope.Annotation, KeyAction.ToolEraser).Chord.ToString());
        Check.Equal("Ctrl+B", map.Find(KeyScope.Annotation, KeyAction.ToggleBoard).Chord.ToString());
        Check.Equal("Ctrl+Shift+A", map.Find(KeyScope.Annotation, KeyAction.ToolCapture).Chord.ToString());
        Check.True(map.Validate().Count == 0, "默认表（含未绑定项）Validate 必须干净");

        Check.True(map.TryClear(KeyScope.Global, KeyAction.ToolPen), "TryClear 全局画笔");
        Check.True(!map.Find(KeyScope.Global, KeyAction.ToolPen).Chord.IsValid, "清空后应为未绑定");
        Check.True(map.TryClear(KeyScope.Annotation, KeyAction.Redo), "TryClear 批注内重做（含别名）");
        Check.True(map.Bindings.Where(b => b.Scope == KeyScope.Annotation && b.Action == KeyAction.Redo)
                       .All(b => !b.Chord.IsValid), "清空应清掉同一动作的全部别名");
        Check.True(map.Validate().Count == 0, "主动清空是合法项，Validate 不得报错");

        var f11 = new KeyChord(KeyChord.ModCtrl | KeyChord.ModAlt | KeyChord.ModShift, 0x7A);
        Check.True(map.TrySet(KeyScope.Global, KeyAction.Quit, f11, out string e1), "改键准备失败：" + e1);
        Check.True(map.TryClear(KeyScope.Global, KeyAction.ToggleBoard), "清空默认未绑定项应成功");

        string old = InkSettings.PathOverride;
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-keys-clear-ut-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(dir);
            string cfg = Path.Combine(dir, "settings.json");
            InkSettings.PathOverride = cfg;
            Check.True(InkSettings.TrySave(map, null, null, out string saveErr), "写盘失败：" + saveErr);
            string text = File.ReadAllText(cfg);
            Check.True(text.Contains("\"Global.ToolPen\": \"None\""), "主动清空应显式写 None");
            Check.True(text.Contains("\"Annotation.Redo\": \"None\""), "别名清空只写一条 None");
            Check.True(!text.Contains("\"Global.ToggleBoard\""), "默认未绑定且未改过不写项");

            var reloaded = KeyMap.Default();
            var warns = InkSettings.Load(reloaded);
            Check.True(warns.Count == 0, "读回无警告：" + string.Join("；", warns));
            Check.True(!reloaded.Find(KeyScope.Global, KeyAction.ToolPen).Chord.IsValid, "重启后全局画笔保持清空");
            Check.True(!reloaded.Find(KeyScope.Global, KeyAction.ToggleBoard).Chord.IsValid, "重启后全局白板保持未绑定");
            Check.True(reloaded.Find(KeyScope.Global, KeyAction.Quit).Chord.Equals(f11), "其他改动生效");
            Check.True(reloaded.Bindings.Where(b => b.Scope == KeyScope.Annotation && b.Action == KeyAction.Redo)
                           .All(b => !b.Chord.IsValid), "重启后重做（含别名）保持清空");
            Check.Equal("Ctrl+P", reloaded.Find(KeyScope.Annotation, KeyAction.ToolPen).Chord.ToString());

            // 兼容空串清空写法
            File.WriteAllText(cfg, "{ \"keys\": { \"Global.ToolEraser\": \"\" } }");
            var emptyReload = KeyMap.Default();
            var w2 = InkSettings.Load(emptyReload);
            Check.True(w2.Count == 0 && !emptyReload.Find(KeyScope.Global, KeyAction.ToolEraser).Chord.IsValid,
                       "空串也应视为显式清空且无警告");

            reloaded.ResetAllToDefault();
            Check.True(reloaded.Bindings.All(b => b.IsDefault), "ResetAllToDefault 恢复整表");
        }
        finally
        {
            InkSettings.PathOverride = old;
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch { /* 清理临时目录失败不影响断言结果 */ }
        }
    }

    [UnitTest]
    internal static void KeyMap_TwoLayerConflictDetection_InternalAndSystem()
    {
        var map = KeyMap.Default();
        // ① 内部冲突：Ctrl+Alt+Shift+X 被“退出”占用。
        var taken = new KeyChord(KeyChord.ModCtrl | KeyChord.ModAlt | KeyChord.ModShift, 'X');
        bool ok1 = KeyMap.ValidateHotkeyCandidate(map, KeyScope.Global, KeyAction.TogglePassThrough,
            taken, null, out string err1);
        Check.True(!ok1 && (err1 ?? "").Contains("已被") && (err1 ?? "").Contains("退出")
                   && (err1 ?? "").Contains("占用"), "内部冲突提示应点名占用者：" + err1);

        // 批注内冲突：Ctrl+C 被“复制选中”占用。
        bool okAnno = KeyMap.ValidateHotkeyCandidate(map, KeyScope.Annotation, KeyAction.Undo,
            new KeyChord(KeyChord.ModCtrl, 'C'), null, out string errAnno);
        Check.True(!okAnno && (errAnno ?? "").Contains("复制选中"), "批注内冲突：" + errAnno);

        // 全局键必须含 Ctrl 或 Alt（只有 Shift 也不行）。
        bool okMod = KeyMap.ValidateHotkeyCandidate(map, KeyScope.Global, KeyAction.TogglePassThrough,
            new KeyChord(KeyChord.ModShift, 'Y'), null, out string errMod);
        Check.True(!okMod && !string.IsNullOrEmpty(errMod), "全局缺 Ctrl/Alt 应拒绝");

        // ② 系统外部占用探测：探测返回 false → 拒绝并给明确中文提示。
        var free = new KeyChord(KeyChord.ModCtrl | KeyChord.ModAlt | KeyChord.ModShift, 0x78 /*F9*/);
        bool probed = false;
        bool okExt = KeyMap.ValidateHotkeyCandidate(map, KeyScope.Global, KeyAction.TogglePassThrough,
            free, _ => { probed = true; return false; }, out string errExt);
        Check.True(!okExt && probed && (errExt ?? "").Contains("已被其他程序占用，请换组合键"),
                   "外部占用提示：" + errExt);

        // 探测通过 → 允许设置（且系统探测只在内部检查通过后才调用）。
        bool probeCalledOnConflict = false;
        bool okConflictShort = KeyMap.ValidateHotkeyCandidate(map, KeyScope.Global, KeyAction.TogglePassThrough,
            taken, _ => { probeCalledOnConflict = true; return true; }, out _);
        Check.True(!okConflictShort && !probeCalledOnConflict, "内部冲突时不应碰系统注册探测");

        bool okFree = KeyMap.ValidateHotkeyCandidate(map, KeyScope.Global, KeyAction.TogglePassThrough,
            free, _ => true, out string errFree);
        Check.True(okFree && string.IsNullOrEmpty(errFree), "两成通过应允许设置：" + errFree);

        // 批注内键不做系统探测（传探测也必须不被调用）。
        bool annoProbe = false;
        bool okAnnoFree = KeyMap.ValidateHotkeyCandidate(map, KeyScope.Annotation, KeyAction.Undo,
            new KeyChord(KeyChord.ModCtrl, '9'), _ => { annoProbe = true; return false; }, out string errAnnoFree);
        Check.True(okAnnoFree && !annoProbe, "批注内键不走系统探测：" + errAnnoFree);
    }

    /// <summary>「全局生效」勾不上时必须说得出原因（2026-12-31 反馈：定格以上的小框大多点不动）。</summary>
    [UnitTest]
    internal static void PromotedHotkey_BlockReason_TellsWhatToDo()
    {
        var keys = KeyMap.Default();
        string Why(KeyAction a, Func<KeyAction, bool> promoted = null)
            => InkEngine.InkEngine.PromotedBlockReason(keys, a, keys.Find(KeyScope.Annotation, a).Chord,
                                                       promoted ?? (_ => false));
        void Bind(KeyAction a, string chord)
        {
            Check.True(KeyChord.TryParse(chord, out var c, out _), chord);
            Check.True(keys.TrySet(KeyScope.Annotation, a, c, out string err), err);
        }

        foreach (var a in new[] { KeyAction.ToolPen, KeyAction.ToolHighlighter, KeyAction.ToolLaser, KeyAction.ToolEraser,
                                  KeyAction.ToolMarquee, KeyAction.ToolCapture, KeyAction.ToggleBoard, KeyAction.ToggleFreeze })
            Check.Equal("", Why(a));                        // 出厂键位都勾得上

        // 反馈截图里的配置：和上面的全局热键撞了、清空了、改成单键
        Bind(KeyAction.ToggleFreeze, "Ctrl+Alt+Shift+Q");
        Check.True(Why(KeyAction.ToggleFreeze).Contains("呼出盘"), Why(KeyAction.ToggleFreeze));
        Bind(KeyAction.Clear, "Ctrl+Alt+Shift+X");
        Check.True(Why(KeyAction.Clear).Contains("退出"), Why(KeyAction.Clear));
        Bind(KeyAction.ToolPen, "Ctrl+Alt+Shift+P");
        Check.True(Why(KeyAction.ToolPen).Contains("不用再勾"), Why(KeyAction.ToolPen));
        Check.True(keys.TryClear(KeyScope.Annotation, KeyAction.ToggleBoard), "清空白板键");
        Check.True(Why(KeyAction.ToggleBoard).Contains("录一个"), Why(KeyAction.ToggleBoard));
        Bind(KeyAction.ToolEraser, "G");
        Check.True(Why(KeyAction.ToolEraser).Contains("单键"), Why(KeyAction.ToolEraser));
        Bind(KeyAction.ToolEraser, "F8");
        Check.Equal("", Why(KeyAction.ToolEraser));        // F 键不打字，可以单独当全局键
        Bind(KeyAction.ToolEraser, "F12");
        Check.True(Why(KeyAction.ToolEraser).Contains("系统"), Why(KeyAction.ToolEraser));

        // 键不撞就照旧能勾；已经勾上的自己不算冲突
        Check.Equal("", Why(KeyAction.Undo, a => a == KeyAction.Undo));
    }
}
