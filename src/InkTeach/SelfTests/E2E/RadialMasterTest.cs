// [职责] 呼出盘总开关自检 --radialmastertest：默认开；关 = 小白点隐藏 + 快捷键 / 小白点 / 两指手势入口都不呼出 + 落盘 "0"；设置页那一行的命中与点击；再开恢复。
// [测试] --radialmastertest
using System;
using InkEngine;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// `--radialmastertest`（2026-12-20 用户："直接加一个关闭开启圆盘"）。
    /// 引擎那半不依赖输入：三个入口各调一次，看盘有没有出来。设置页那半走真实指针路径
    /// （打开设置 → 快捷呼出 → 命中 → 按下抬起）。两指手势的合成触摸在没触摸屏的机器上喂不进去，
    /// 所以入口函数用一个直调钩子（判据和正式路径同一句）。
    /// </summary>
    private void RadialMasterTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-40} {detail}");
        }
        string Pref() => GetUiPref("radialPalette") ?? "(空)";

        bool prefBefore = RadialPaletteEnabled;
        bool dotBefore = AssistiveDotOn;
        const int HitMaster = 479;                 // MoreHitToolbarRadialMaster
        const int HitAssistiveDot = 390;           // MoreHitToolbarAssistiveDot
        try
        {
            // ① 默认：开（自检模式不读 settings.json，拿到的是代码里的默认值）
            Check("默认：呼出盘总开关 = 开", RadialPaletteEnabled, $"RadialPaletteEnabled={RadialPaletteEnabled}");
            Check("默认落盘口径：开不写项", GetUiPref("radialPalette") == null, $"radialPalette={Pref()}");
            AssistiveDotOn = true;
            SettleFrames(200);
            Check("小白点开着时默认可见", AssistiveDotVisible, $"可见={AssistiveDotVisible}");

            // ② 关掉：三个入口都不呼出，小白点隐藏，小白点自己的开关不动
            RadialPaletteEnabled = false;
            SettleFrames(200);
            Check("关掉：小白点隐藏", !AssistiveDotVisible, $"可见={AssistiveDotVisible}");
            Check("关掉：小白点自己的开关没被改动", AssistiveDotOn, $"AssistiveDotOn={AssistiveDotOn}");
            Check("关掉才落盘：radialPalette = \"0\"", GetUiPref("radialPalette") == "0", $"radialPalette={Pref()}");
            RunActionForTest(KeyAction.RadialPalette);
            Check("关掉：快捷键不呼出", !RadialPaletteActive, $"RadialPaletteActive={RadialPaletteActive}");
            OpenRadialPaletteFromDot(600f, 400f);
            Check("关掉：点小白点那个入口不呼出", !RadialPaletteActive, $"RadialPaletteActive={RadialPaletteActive}");
            RadialOpenFromTouchForTest(600f, 400f, sticky: true);
            Check("关掉：两指手势入口不呼出", !RadialPaletteActive, $"RadialPaletteActive={RadialPaletteActive}");

            // ③ 再开：键删掉、小白点回来、快捷键又能呼出
            RadialPaletteEnabled = true;
            SettleFrames(200);
            Check("重新打开：键删除（开不写项）", GetUiPref("radialPalette") == null, $"radialPalette={Pref()}");
            Check("重新打开：小白点回来", AssistiveDotVisible, $"可见={AssistiveDotVisible}");
            RunActionForTest(KeyAction.RadialPalette);
            Check("重新打开：快捷键又能呼出", RadialPaletteActive, $"RadialPaletteActive={RadialPaletteActive}");
            RadialCancelForTest("用例收尾");
            SettleFrames(120);

            // ④ 设置 → 快捷呼出：总开关一行在小白点一行上面；点一下 = 关；关着时小白点一行不可点
            SetUiFactory(() => new InkUi.FullUi());
            SettleFrames(250);
            var ui = CurrentUi as InkUi.FullUi;
            ui?.OpenSettingsPageForTest();
            SettleFrames(200);
            ui?.SettingsSetCategoryForTest(1);            // 1 = 快捷呼出
            SettleFrames(300);
            var master = ui?.ToolbarRadialMasterRowRectForTest ?? RectF.Empty;
            var dot = ui?.ToolbarDotRowRectForTest ?? RectF.Empty;
            Check("设置「快捷呼出」：总开关一行在小白点一行上面",
                  ui != null && !master.IsEmpty && !dot.IsEmpty && master.MaxY <= dot.MinY + 0.01f,
                  $"总开关 y {master.MinY:F0}..{master.MaxY:F0}，小白点 y {dot.MinY:F0}..{dot.MaxY:F0}");
            float mx = (master.MinX + master.MaxX) * 0.5f, my = (master.MinY + master.MaxY) * 0.5f;
            float dx = (dot.MinX + dot.MaxX) * 0.5f, dy = (dot.MinY + dot.MaxY) * 0.5f;
            Check("设置：总开关一行命中的是它自己（479）",
                  ui != null && ui.MoreHitAtForTest(mx, my) == HitMaster,
                  $"命中={ui?.MoreHitAtForTest(mx, my)}");
            Check("设置：开着时小白点一行照常命中（390）",
                  ui != null && ui.MoreHitAtForTest(dx, dy) == HitAssistiveDot,
                  $"命中={ui?.MoreHitAtForTest(dx, dy)}");

            if (ui != null)
            {
                var e = new UiPointerEvent(mx, my, 1f, false, false);
                ui.PointerDown(e);
                ui.PointerUp(e);
            }
            SettleFrames(200);
            Check("点总开关：引擎里呼出盘关了、落盘 \"0\"",
                  !RadialPaletteEnabled && GetUiPref("radialPalette") == "0",
                  $"RadialPaletteEnabled={RadialPaletteEnabled} radialPalette={Pref()}");
            Check("关着时：设置页开关状态跟着变", ui != null && !ui.ToolbarRadialMasterOnForTest,
                  $"开关={ui?.ToolbarRadialMasterOnForTest}");
            Check("关着时：小白点一行不再命中（只是展示）",
                  ui != null && ui.MoreHitAtForTest(dx, dy) != HitAssistiveDot,
                  $"命中={ui?.MoreHitAtForTest(dx, dy)}");
            Check("关着时：小白点隐藏", !AssistiveDotVisible, $"可见={AssistiveDotVisible}");
            // 出图：总开关关着的那一页（小白点一行变灰）。落在 exe 旁的 reports\settings-quickradial-off.png。
            if (ui != null && SettingsAudit.RenderSettingsPng(ui, "settings-quickradial-off.png"))
                Console.WriteLine("  出图：reports/settings-quickradial-off.png（总开关关着，小白点一行变灰）");

            if (ui != null)
            {
                var e = new UiPointerEvent(mx, my, 1f, false, false);
                ui.PointerDown(e);
                ui.PointerUp(e);
            }
            SettleFrames(200);
            Check("再点总开关：呼出盘重新打开、键删除",
                  RadialPaletteEnabled && GetUiPref("radialPalette") == null && AssistiveDotVisible,
                  $"RadialPaletteEnabled={RadialPaletteEnabled} radialPalette={Pref()}");
        }
        finally
        {
            // 不管哪一条红了都把状态还回去。
            RadialCancelForTest("还原");
            RadialPaletteEnabled = prefBefore;
            AssistiveDotOn = dotBefore;
            SettleFrames(120);
        }

        Console.WriteLine($"radialmastertest: {pass} 通过 / {fail} 失败");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }
}
