// [职责] 设置页「方案 B」分页自检块：8 分类收敛 / 切换分页 scroll 归零 / 短页无滚动条 / 跨分类不误命中 / AI 行始终可见。
// [测试] --settingsaudit（由 SettingsAudit.Run 调用）
using System;
using InkEngine;
using InkUi;

namespace InkTeach;

internal static class SettingsPaginationAudit
{
    public static void Run(FullUi ui, SettingsAudit.AuditHost host, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string detail = "") => check(name, ok, detail);
        int cats = ui.SettingsCategoryCountForTest;
        ui.OpenSettingsPageForTest();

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
