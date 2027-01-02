// [职责] 设置页「方案 B」分页自检块：8 分类收敛 / 切换分页 scroll 归零 / 短页无滚动条 / 跨分类不误命中 / AI 行始终可见。
// [测试] --settingsaudit（由 SettingsAudit.Run 调用）
using System;
using System.Numerics;
using InkEngine;
using InkUi;

namespace InkTeach;

internal static class SettingsPaginationAudit
{
    /// <summary>工具栏页分段子页签：默认页无几何重叠、命中码、点击切换、「浮动条布局」离屏出图。</summary>
    public static void RunToolbarSubTabChecks(FullUi ui, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string detail = "") => check(name, ok, detail);
        ui.SettingsSetCategoryForTest(0);
        var track = ui.ToolbarSubTabTrackRectForTest;
        var sub0 = ui.ToolbarSubTabRectForTest(0);
        var sub1 = ui.ToolbarSubTabRectForTest(1);
        var presets = new RectF[5];
        for (int i = 0; i < presets.Length; i++) presets[i] = ui.ToolbarLayoutPresetRectForTest(i);
        var profiles = new RectF[3];
        for (int i = 0; i < profiles.Length; i++) profiles[i] = ui.ProfileRectForTest(i);
        var controlCard = ui.ToolbarControlCardRectForTest;
        var profileLabel = ui.ToolbarProfileLabelRectForTest;
        var profileTrack = ui.ToolbarProfileTrackRectForTest;
        var controlRows = new RectF[2];
        for (int i = 0; i < controlRows.Length; i++) controlRows[i] = ui.ToolbarControlRowRectForTest(i);
        var labelsSwitch = ui.ToolbarLabelsSwitchRectForTest;
        var secondarySwitch = ui.ToolbarSecondarySwitchRectForTest;
        int autoHideIdx = ui.SettingsRowIndexOfLabelForTest("贴边隐藏");
        var firstRow = autoHideIdx >= 0 ? ui.SettingsRowRectForTest(autoHideIdx) : RectF.Empty;

        static bool Overlap(RectF a, RectF b)
            => a.MaxX > b.MinX + 0.01f && b.MaxX > a.MinX + 0.01f
               && a.MaxY > b.MinY + 0.01f && b.MaxY > a.MinY + 0.01f;
        static bool Inside(RectF inner, RectF outer)
            => inner.MinX >= outer.MinX - 0.01f && inner.MaxX <= outer.MaxX + 0.01f
               && inner.MinY >= outer.MinY - 0.01f && inner.MaxY <= outer.MaxY + 0.01f;

        bool overlap = Overlap(sub0, sub1) || !Inside(sub0, track) || !Inside(sub1, track);
        for (int i = 0; i < presets.Length; i++)
        {
            if (presets[i].IsEmpty) continue;
            if (Overlap(presets[i], track) || Overlap(presets[i], controlCard)
                || (!firstRow.IsEmpty && Overlap(presets[i], firstRow))) overlap = true;
            for (int j = i + 1; j < presets.Length; j++)
                if (!presets[j].IsEmpty && Overlap(presets[i], presets[j])) overlap = true;
            for (int j = 0; j < profiles.Length; j++)
                if (!profiles[j].IsEmpty && Overlap(presets[i], profiles[j])) overlap = true;
        }
        for (int i = 0; i < profiles.Length; i++)
        {
            if (profiles[i].IsEmpty) { overlap = true; continue; }
            if (Overlap(profiles[i], track) || !Inside(profiles[i], controlCard)
                || !Inside(profiles[i], profileTrack)) overlap = true;
            if (!Inside(profileLabel, controlCard) || !Inside(profileTrack, controlCard)
                || Overlap(profileLabel, profileTrack)) overlap = true;
            if (Overlap(profiles[i], profileLabel)) overlap = true;
            for (int r = 0; r < controlRows.Length; r++)
                if (Overlap(profiles[i], controlRows[r]) || Overlap(profileTrack, controlRows[r])
                    || Overlap(profileLabel, controlRows[r])) overlap = true;
            for (int j = 0; j < presets.Length; j++)
                if (!presets[j].IsEmpty && Overlap(profiles[i], presets[j])) overlap = true;
            for (int j = i + 1; j < profiles.Length; j++)
                if (!profiles[j].IsEmpty && Overlap(profiles[i], profiles[j])) overlap = true;
        }
        if (Overlap(controlCard, track) || (!firstRow.IsEmpty && Overlap(controlCard, firstRow)))
            overlap = true;
        if (Overlap(labelsSwitch, secondarySwitch)
            || !Inside(labelsSwitch, controlCard) || !Inside(secondarySwitch, controlCard))
            overlap = true;
        if (!firstRow.IsEmpty && firstRow.MinY < track.MaxY - 0.01f) overlap = true;
        Check("工具栏默认页（按钮配置）子页签与内容无几何重叠",
              !overlap && !track.IsEmpty && !sub0.IsEmpty && !sub1.IsEmpty
              && !firstRow.IsEmpty && ui.ToolbarSubTabForTest == 0,
              $"track={track.MinY:F0}..{track.MaxY:F0} firstRow={firstRow.MinY:F0}..{firstRow.MaxY:F0}");
        int profileHitBad = 0;
        string profileHitDetail = "";
        for (int i = 0; i < profiles.Length; i++)
        {
            float px = (profiles[i].MinX + profiles[i].MaxX) * 0.5f;
            float py = (profiles[i].MinY + profiles[i].MaxY) * 0.5f;
            int hit = ui.MoreHitAtForTest(px, py);
            var target = ui.MoreHitTargetAtForTest(px, py);
            if (hit != 20 + i || target.Kind != HitKind.SettingsProfile
                || target.ActionId != $"settings.toolbar.profile{i}")
            {
                profileHitBad++;
                profileHitDetail += $"{i}:hit={hit}/{target.Kind}/{target.ActionId} ";
            }
        }
        Check("按钮数量三段胶囊 [精简 | 自定义 | 全部] 命中 20..22",
              profileHitBad == 0, profileHitDetail);
        ui.SettingsScrollToForTest(0f);
        Check("工具栏 → 按钮配置离屏绘制", SettingsAudit.RenderSettingsPng(ui, "settings-toolbar.png"),
              "reports/settings-toolbar.png");

        float s0x = (sub0.MinX + sub0.MaxX) * 0.5f, s0y = (sub0.MinY + sub0.MaxY) * 0.5f;
        float s1x = (sub1.MinX + sub1.MaxX) * 0.5f, s1y = (sub1.MinY + sub1.MaxY) * 0.5f;
        Check("工具栏子页签命中码 567 / 568",
              ui.MoreHitAtForTest(s0x, s0y) == 567 && ui.MoreHitAtForTest(s1x, s1y) == 568,
              $"按钮配置={ui.MoreHitAtForTest(s0x, s0y)} 浮动条布局={ui.MoreHitAtForTest(s1x, s1y)}");

        var p1 = new UiPointerEvent(s1x, s1y, 1f, false, false);
        ui.PointerDown(p1); ui.PointerUp(p1);
        Check("工具栏 → 浮动条布局：点子页签切到 Toolbar + SubTab = 1",
              ui.SettingsActiveCategoryForTest == 0 && ui.ToolbarSubTabForTest == 1
              && ui.BarsTabShownForTest && ui.SettingsScrollValueForTest <= 0.01f,
              $"cat={ui.SettingsActiveCategoryForTest} tab={ui.ToolbarSubTabForTest} "
              + $"scroll={ui.SettingsScrollValueForTest:F1}");
        var lockRect = ui.BarLockLabelRectForTest;
        Check("浮动条布局内容在子页签栏下方",
              !lockRect.IsEmpty && lockRect.MinY >= track.MaxY - 0.5f,
              $"lockTop={lockRect.MinY:F0} trackBottom={track.MaxY:F0}");
        Check("工具栏 → 浮动条布局离屏绘制",
              SettingsAudit.RenderSettingsPng(ui, "settings-bars.png"), "reports/settings-bars.png");

        var p0 = new UiPointerEvent(s0x, s0y, 1f, false, false);
        ui.PointerDown(p0); ui.PointerUp(p0);
        Check("工具栏子页签：点按钮配置切回 SubTab = 0",
              ui.ToolbarSubTabForTest == 0 && !ui.BarsTabShownForTest,
              $"tab={ui.ToolbarSubTabForTest}");
    }

    public static void Run(FullUi ui, SettingsAudit.AuditHost host, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string detail = "") => check(name, ok, detail);
        int cats = ui.SettingsCategoryCountForTest;
        ui.OpenSettingsPageForTest();
        Check("左栏恢复为 8 分类", cats == 8, $"实际 {cats}");

        int autoHideIdx = ui.SettingsRowIndexOfLabelForTest("贴边隐藏");
        int barOnlyIdx = ui.SettingsRowIndexOfLabelForTest("退出 PPT 后");
        int aiApiIdx = ui.SettingsRowIndexOfLabelForTest("AI 识别 API");
        int pressureIdx = ui.SettingsRowIndexOfLabelForTest("压感粗细");
        Check("条目归属：贴边隐藏 / 退出 PPT 后在「工具栏」",
              autoHideIdx >= 0 && barOnlyIdx >= 0
              && ui.SettingsRowCategoryForTest(autoHideIdx) == 0
              && ui.SettingsRowCategoryForTest(barOnlyIdx) == 0,
              $"autoHide={ui.SettingsRowCategoryForTest(Math.Max(autoHideIdx, 0))} "
              + $"barOnlyPpt={ui.SettingsRowCategoryForTest(Math.Max(barOnlyIdx, 0))}");
        Check("条目归属：压感粗细在「书写」，AI 服务行在「外观与常规」",
              pressureIdx >= 0 && aiApiIdx >= 0
              && ui.SettingsRowCategoryForTest(pressureIdx) == 2
              && ui.SettingsRowCategoryForTest(aiApiIdx) == 6,
              $"pressure={ui.SettingsRowCategoryForTest(Math.Max(pressureIdx, 0))} "
              + $"ai={ui.SettingsRowCategoryForTest(Math.Max(aiApiIdx, 0))}");

        var navVp = ui.SettingsViewportRectForTest;
        Check("左侧 8 分类一屏全显（nav 底部不超过面板内容区）",
              ui.SettingsNavBottomForTest <= ui.SettingsViewportBottomForTest + 0.5f,
              $"navBottom={ui.SettingsNavBottomForTest:F0} viewportBottom={ui.SettingsViewportBottomForTest:F0} "
              + $"h={navVp.MaxY - navVp.MinY:F0}");

        ui.OpenBarsTabForTest();
        Check("工具栏 → 浮动条布局：仍是工具栏分类、子页签 1",
              ui.SettingsActiveCategoryForTest == 0 && ui.ToolbarSubTabForTest == 1
              && ui.BarsTabShownForTest,
              $"cat={ui.SettingsActiveCategoryForTest} tab={ui.ToolbarSubTabForTest}");
        ui.SettingsSetCategoryForTest(0);
        Check("点左栏「工具栏」回到按钮配置子页签",
              ui.SettingsActiveCategoryForTest == 0 && ui.ToolbarSubTabForTest == 0
              && !ui.BarsTabShownForTest,
              $"cat={ui.SettingsActiveCategoryForTest} tab={ui.ToolbarSubTabForTest}");

        int switchBad = 0;
        string switchDetail = "";
        for (int c = 0; c < cats; c++)
        {
            ui.SettingsSetCategoryForTest(0);
            if (ui.SettingsScrollMaxForTest > 1f) ui.SettingsScrollToForTest(40f);
            ui.SettingsSetCategoryForTest(c);
            if (ui.SettingsActiveCategoryForTest != c
                || MathF.Abs(ui.SettingsScrollValueForTest) > 0.01f)
            {
                switchBad++;
                switchDetail += $"{c}:active={ui.SettingsActiveCategoryForTest}/scroll={ui.SettingsScrollValueForTest:F1} ";
            }
        }
        Check("8 分类切换分页且切后 _settingsScroll == 0", switchBad == 0, switchDetail);

        int shortBad = 0;
        string shortDetail = "";
        foreach (int sc in new[] { 2, 6, 7 })
        {
            ui.SettingsSetCategoryForTest(sc);
            float max = ui.SettingsScrollMaxForTest;
            var bar = ui.SettingsScrollbarRectForTest;
            int barHit = ui.MoreHitAtForTest((bar.MinX + bar.MaxX) * 0.5f,
                (bar.MinY + bar.MaxY) * 0.5f);
            bool ok = max <= 0.5f && !ui.SettingsScrollbarHitEnabledForTest && barHit != 340;
            if (!ok)
            {
                shortBad++;
                shortDetail += $"cat{sc}:max={max:F0}/hit={barHit} ";
            }
        }
        Check("短页无滚动条、滚动条位置不误命中", shortBad == 0, shortDetail);

        int crossBad = 0;
        ui.SettingsSetCategoryForTest(6);
        int darkIdx = ui.SettingsRowIndexOfLabelForTest("深色主题");
        var darkRectGeneral = ui.SettingsRowRectForTest(darkIdx);
        float dgx = (darkRectGeneral.MinX + darkRectGeneral.MaxX) * 0.5f;
        float dgy = (darkRectGeneral.MinY + darkRectGeneral.MaxY) * 0.5f;
        ui.SettingsSetCategoryForTest(0);
        var darkRectToolbar = ui.SettingsRowRectForTest(darkIdx);
        int crossHit = ui.MoreHitAtForTest(dgx, dgy);
        if (!darkRectToolbar.IsEmpty || crossHit == 60 + darkIdx) crossBad++;
        ui.SettingsSetCategoryForTest(4);
        var masterRect = ui.ToolbarRadialMasterRowRectForTest;
        float mgx = (masterRect.MinX + masterRect.MaxX) * 0.5f;
        float mgy = (masterRect.MinY + masterRect.MaxY) * 0.5f;
        ui.SettingsSetCategoryForTest(0);
        int masterCrossHit = ui.MoreHitAtForTest(mgx, mgy);
        if (masterCrossHit == 479) crossBad++;
        Check("跨分类不误命中（隐藏行矩形为空/旧坐标不命中）", crossBad == 0,
              $"darkCrossHit={crossHit} masterCrossHit={masterCrossHit}");

        ui.SettingsSetCategoryForTest(6);
        var aiRect = ui.SettingsRowRectForTest(aiApiIdx);
        int aiHit = ui.MoreHitAtForTest((aiRect.MinX + aiRect.MaxX) * 0.5f,
            (aiRect.MinY + aiRect.MaxY) * 0.5f);
        bool aiVisible = !aiRect.IsEmpty && aiHit == 60 + aiApiIdx;
        host.State = host.State with { AiPluginInstalled = false };
        ui.SettingsSetCategoryForTest(6);
        var aiRectMissing = ui.SettingsRowRectForTest(aiApiIdx);
        int aiHitMissing = ui.MoreHitAtForTest((aiRectMissing.MinX + aiRectMissing.MaxX) * 0.5f,
            (aiRectMissing.MinY + aiRectMissing.MaxY) * 0.5f);
        string aiValueMissing = aiApiIdx >= 0 ? ui.SettingsRowValueForTest(aiApiIdx) : "";
        bool aiMissingVisible = !aiRectMissing.IsEmpty && aiHitMissing == 60 + aiApiIdx
                                && aiValueMissing == "未安装插件";
        ui.ActivateRowForTest(aiApiIdx);
        bool aiFallbackToPlugins = ui.MorePageIdForTest == "more.plugins";
        ui.OpenSettingsPageForTest();
        host.State = host.State with { AiPluginInstalled = true };
        Check("AI 服务行始终在「外观与常规」且可命中",
              aiVisible && aiMissingVisible && aiFallbackToPlugins,
              $"visible={aiVisible} missingVisible={aiMissingVisible} value={aiValueMissing} fallback={aiFallbackToPlugins}");
    }
}
