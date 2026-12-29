// [职责] --panelshow 出图的 Profile 隔离辅助：隔离数据目录、副栏/快捷圆盘表面开关。
// [测试] --panelshow（本身不判定，出图给人工验收）
using System;
using System.IO;
using InkEngine;
using InkUi;

namespace InkTeach;

internal static class PanelShowProfileHelper
{
    /// <summary>
    /// `--data-dir &lt;目录&gt;`：本进程的 settings/profiles 全部落到这个隔离目录（S1 出图用）。
    /// 必须在 SetUiFactory（FullUi.Attach 读 settings/profiles）之前调用。
    /// </summary>
    internal static void ApplyDataDirOverride(App app = null)
    {
        var argv = Environment.GetCommandLineArgs();
        int di = Array.IndexOf(argv, "--data-dir");
        if (di < 0 || di + 1 >= argv.Length || string.IsNullOrWhiteSpace(argv[di + 1])) return;
        string dataDir = Path.GetFullPath(argv[di + 1]);
        Directory.CreateDirectory(dataDir);
        InkSettings.PathOverride = Path.Combine(dataDir, "settings.json");
        app?.ReloadUiPrefsForTest();
        Console.WriteLine($"  [panelshow] data-dir={dataDir}");
    }

    /// <summary>
    /// `--settings-tall [高度]`：仅截图验收用，把设置页右侧固定高度临时放大（默认 680），
    /// 便于一张图看完整个工具栏段落；给数字时按该高度出图（避免下一分类抬头被切一半）。
    /// </summary>
    internal static void ApplyShowFlagsBeforeAttach()
    {
        var argv = Environment.GetCommandLineArgs();
        int ti = Array.IndexOf(argv, "--settings-tall");
        if (ti < 0) return;
        float tall = 680f;
        if (ti + 1 < argv.Length
            && float.TryParse(argv[ti + 1], System.Globalization.NumberStyles.Float,
                              System.Globalization.CultureInfo.InvariantCulture, out float parsed)
            && parsed > 0f)
            tall = parsed;
        FullUi.SettingsBodyHeightOverrideForTest = tall;
        Console.WriteLine($"  [panelshow] settings-tall={tall:F0}");
    }

    /// <summary>
    /// `--secondary [N]` / `--open-secondary` / `--quickdisc [N]` / `--quickdisc-closed`：
    /// 本次运行启用并打开对应表面；**不写 Profile**。
    /// </summary>
    internal static void ApplySurfaceShowFlags(FullUi ui)
    {
        if (ui == null) return;
        var argv = Environment.GetCommandLineArgs();

        int si = Array.IndexOf(argv, "--secondary");
        if (si >= 0)
        {
            int secN = 7;
            if (si + 1 < argv.Length && int.TryParse(argv[si + 1], out int sn)) secN = sn;
            ui.EnableSecondaryForTest(secN);
            ui.OpenSecondaryForTest();
        }
        else if (Array.IndexOf(argv, "--open-secondary") >= 0)
        {
            // 打开 Profile 里已配置的副栏（保留它自己的 ShowLabels/跟随侧），不覆盖配置。
            ui.OpenSecondaryForTest();
        }

        int qi = Array.IndexOf(argv, "--quickdisc"), qci = Array.IndexOf(argv, "--quickdisc-closed");
        if (qi < 0 && qci < 0) return;
        int qidx = qi >= 0 ? qi : qci, qn = 8;
        if (qidx + 1 < argv.Length && int.TryParse(argv[qidx + 1], out int pq)) qn = pq;
        ui.EnableQuickDiscForTest(qn);
        if (qi >= 0) ui.OpenQuickDiscForTest();
        Console.WriteLine($"  [panelshow] quickdisc={qn} open={qi >= 0}");
    }

    private static void ClickSettingsControl(FullUi ui, Func<RectF> getter)
    {
        var r = getter();
        if (r.IsEmpty) return;
        var e = new UiPointerEvent((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f,
                                   1f, false, false);
        ui.PointerDown(e);
        ui.PointerUp(e);
    }

    /// <summary>
    /// `--settings-secondary` / `--settings-scroll &lt;px|max|radial&gt;`：设置页出图定位（三区分组 + 滚动），只服务 --panelshow。
    /// </summary>
    internal static void ApplySettingsShowFlags(FullUi ui)
    {
        if (ui == null) return;
        var argv = Environment.GetCommandLineArgs();
        if (Array.IndexOf(argv, "--settings-single") >= 0)
        {
            ui.UiHostRef.Commands.SetTouchGestures(false);
            Console.WriteLine("  [panelshow] settings-single enabled");
        }
        if (Array.IndexOf(argv, "--settings-allcats") >= 0)
        {
            FullUi.ForceAllSettingsCategoriesForTest = true;
            Console.WriteLine("  [panelshow] settings-allcats enabled");
        }
        if (Array.IndexOf(argv, "--settings-secondary") >= 0)
        {
            ClickSettingsControl(ui, () => ui.ToolbarSecondarySwitchRectForTest);
            Console.WriteLine($"  [panelshow] settings-secondary enabled={ui.SecondaryAvailableForTest}");
        }
        bool showDot = Array.IndexOf(argv, "--settings-dot") >= 0;
        bool customRadial = Array.IndexOf(argv, "--settings-radial-custom") >= 0;
        if (showDot && !ui.UiHostRef.State.AssistiveDotOn)
        {
            ui.UiHostRef.Commands.SetAssistiveDot(true);
            Console.WriteLine("  [panelshow] settings-dot enabled");
        }
        if (customRadial)
        {
            ui.UiHostRef.Commands.SetRadialSector(3, "tool.laser");
            ui.UiHostRef.Commands.SetRadialSector(7, "mode.board");
            Console.WriteLine("  [panelshow] settings-radial-custom SE=laser NW=board");
        }
        int sri = Array.IndexOf(argv, "--settings-scroll");
        if (sri >= 0 && sri + 1 < argv.Length)
        {
            string scrollArg = argv[sri + 1];
            if (string.Equals(scrollArg, "gestures-bottom", StringComparison.OrdinalIgnoreCase))
            {
                // 「手势与滚轮」下滚定位：让「单指与双指」+「多指与手掌」两个子组完整落进视口。
                var firstSingle = ui.GestureRowRectForTest(4);
                var vp = ui.SettingsViewportRectForTest;
                float want = ui.SettingsScrollValueForTest
                             + (firstSingle.MinY - 22f) - (vp.MinY + 8f);
                ui.SetSettingsScrollForTest(want);
                Console.WriteLine($"  [panelshow] settings-scroll=gestures-bottom actual={ui.SettingsScrollValueForTest:F0}");
            }
            else if (string.Equals(scrollArg, "radial", StringComparison.OrdinalIgnoreCase))
            {
                var header = ui.ToolbarRadialDotCardRectForTest;
                var vp = ui.SettingsViewportRectForTest;
                float want = ui.SettingsScrollValueForTest + header.MinY - (vp.MinY + 16f);
                ui.SetSettingsScrollForTest(want);
                Console.WriteLine($"  [panelshow] settings-scroll=radial actual={ui.SettingsScrollValueForTest:F0}"
                                  + $" card={header.MinY:F0}..{header.MaxY:F0} vp={vp.MinY:F0}..{vp.MaxY:F0}");
            }
            else
            {
                float scroll = string.Equals(scrollArg, "max", StringComparison.OrdinalIgnoreCase)
                    ? ui.SettingsScrollMaxForTest
                    : float.TryParse(scrollArg, System.Globalization.NumberStyles.Float,
                                     System.Globalization.CultureInfo.InvariantCulture, out float sv) ? sv : 0f;
                ui.SetSettingsScrollForTest(scroll);
                Console.WriteLine($"  [panelshow] settings-scroll={scroll:F0}");
            }
        }
        Console.WriteLine($"  [panelshow] settings-section-h={ui.ToolbarSectionHeightForTest:F0} page-scroll-max={ui.SettingsScrollMaxForTest:F0}");
    }
}
