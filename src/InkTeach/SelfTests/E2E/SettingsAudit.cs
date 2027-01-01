// [职责] 设置页后台自检：分类/行/宫格/重置顺序的几何与命中（不建窗口、不抢前台）。
// [测试] --settingsaudit
// 设置页后台自检（2026-11-07）：
// **不创建任何窗口、不注入鼠标、不抢前台**——只摆几何 + 调命中 + 逐行执行一次。
// 用户在用电脑时也可以跑；它只往控制台打印。
//
// 背景：设置页出现过"有的分类里的行点不动"（MoreHitAt 在非工具栏分类提前 return），
// 以及"一个分类只有一行，看着像没内容"。这里把"每一类、每一行都能命中/能执行"
// 钉成一条可重复的后台用例。

using System.Numerics;
using System.Reflection;
using InkEngine;
using InkLocalization;
using InkUi;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace InkTeach;

internal static class SettingsAudit
{
    public static int Run()
    {
        Console.WriteLine();
        Console.WriteLine("=== 设置页后台自检（无窗口）===");

        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-34} {detail}");
        }

        var screen = new RectF { MinX = 0, MinY = 0, MaxX = 1280, MaxY = 800 };
        var ui = new FullUi();
        var host = new AuditHost(screen);
        ui.Attach(host);
        ui.OpenSettingsPageForTest();

        int cats = ui.SettingsCategoryCountForTest;
        int rows = ui.SettingsRowCountForTest;
        Check("分类数（稳定 9 项、无独立 AI 分类）", cats == 9, $"实际 {cats}");
        Check("行数", rows > 0, $"实际 {rows}");
        Check("「定格当前画面」动作行已从设置撤除",
              ui.RowRectByLabelForTest("定格当前画面").IsEmpty
              && !ui.IsToggleRowByLabelForTest("定格当前画面"));
        ui.SettingsSetCategoryForTest(2);                    // 书写（点击箭头属于笔迹与压感卡片）
        var clearArrowRect = ui.RowRectByLabelForTest("点击箭头");
        ui.SettingsSetCategoryForTest(0);                    // 工具栏
        Check("「点击箭头」是三选一非开关行",
              !clearArrowRect.IsEmpty
              && !ui.IsToggleRowByLabelForTest("点击箭头"));

        // A0（2026-11-08）：动作表必须覆盖所有设置行，ID 唯一，稳定命中能对回同一动作。
        int actionCount = ui.UiActionCountForTest;
        Check("动作表覆盖所有行", actionCount >= rows, $"动作 {actionCount} / 行 {rows}");
        var actionIds = ui.UiActionIdsForTest;
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        int dupIds = 0, missingActions = 0;
        foreach (var id in actionIds)
            if (!seenIds.Add(id)) dupIds++;
        for (int i = 0; i < rows; i++)
            if (!ui.HasUiActionForTest(ui.RowActionIdForTest(i))) missingActions++;
        Check("动作 ID 唯一", dupIds == 0, $"重复 {dupIds}");
        Check("每行都有动作", missingActions == 0, $"缺失 {missingActions}");

        // A1：PageHost 必须已经接管“更多 → 设置”的当前页/高度。
        Check("PageHost 接管设置页",
              ui.MorePageStackCountForTest == 2
              && ui.MorePageIdForTest == "more.settings"
              && ui.MoreTargetHForTest > 0f,
              $"depth={ui.MorePageStackCountForTest} id={ui.MorePageIdForTest} h={ui.MoreTargetHForTest:F0}");

        // A0（2026-11-08）：设置页键盘焦点——Tab/方向键/Enter 至少能走通一次。
        bool tabKey = ui.HandleUiKey(0x09 /*Tab*/, false, false, false, false);
        string focus1 = ui.FocusedSettingForTest;
        bool downKey = ui.HandleUiKey(0x28 /*Down*/, false, false, false, false);
        string focus2 = ui.FocusedSettingForTest;
        bool enterKey = ui.HandleUiKey(0x0D /*Enter*/, false, false, false, false);
        Check("设置页键盘焦点",
              tabKey && downKey && enterKey
              && ui.SettingsFocusVisibleForTest
              && !string.IsNullOrEmpty(focus1)
              && !string.IsNullOrEmpty(focus2)
              && !string.Equals(focus1, focus2, StringComparison.Ordinal),
              $"tab={tabKey} down={downKey} enter={enterKey} {focus1} -> {focus2}");

        // A1：返回必须回到 Home，PageHost 栈只剩一层。
        ui.BackMorePageForTest();
        Check("PageHost 返回根页",
              ui.MorePageStackCountForTest == 1 && ui.MorePageIdForTest == "more.home",
              $"depth={ui.MorePageStackCountForTest} id={ui.MorePageIdForTest}");
        ui.OpenSettingsPageForTest();

        // A0（2026-11-08）：弹层栈——两层时 Esc 只关最上面，不会一次关两层。
        var popups = new PopupStack();
        int popupClosed = 0;
        var popupBounds = new RectF { MinX = 0, MinY = 0, MaxX = 100, MaxY = 100 };
        popups.Push(new Popup
        {
            Id = "popup.1", OwnerPageId = "settings", Bounds = popupBounds,
            Dismiss = DismissPolicy.OutsideOrEscape, OnClose = () => popupClosed++,
        });
        popups.Push(new Popup
        {
            Id = "popup.2", OwnerPageId = "settings", Bounds = popupBounds,
            Dismiss = DismissPolicy.OutsideOrEscape, OnClose = () => popupClosed++,
        });
        bool escTop = popups.HandleEscape();
        bool oneLeft = popups.Top != null && popups.Top.Id == "popup.1";
        bool escBottom = popups.HandleEscape();
        Check("弹层栈只关最上面",
              escTop && oneLeft && escBottom && popups.IsEmpty && popupClosed == 2,
              $"escTop={escTop} oneLeft={oneLeft} escBottom={escBottom} closed={popupClosed}");

        // A0：稳定命中覆盖启动器/底栏/日志（不只设置行）。
        ui.OpenMoreForTest();
        ui.SetMorePageForTest(0);
        var hubRect = ui.HubTileRectForTest(0);
        var hubTarget = ui.MoreHitTargetAtForTest(
            (hubRect.MinX + hubRect.MaxX) * 0.5f, (hubRect.MinY + hubRect.MaxY) * 0.5f);
        var bottomRect = ui.HubBottomRectForTest(0);
        var bottomTarget = ui.MoreHitTargetAtForTest(
            (bottomRect.MinX + bottomRect.MaxX) * 0.5f, (bottomRect.MinY + bottomRect.MaxY) * 0.5f);
        ui.SetMorePageForTest(3);
        var logRect = ui.LogNoteRectForTest;
        var logTarget = ui.MoreHitTargetAtForTest(
            (logRect.MinX + logRect.MaxX) * 0.5f, (logRect.MinY + logRect.MaxY) * 0.5f);
        bool stableHits = hubTarget.Kind == HitKind.HubTile
                          && hubTarget.ActionId == "more.home.timer"
                          && bottomTarget.Kind == HitKind.BottomTile
                          && bottomTarget.ActionId == "more.bottom.settings"
                          && logTarget.Kind == HitKind.LogButton
                          && logTarget.ActionId == "more.log.note"
                          && ui.HasUiActionForTest("more.home.timer")
                          && ui.HasUiActionForTest("more.bottom.settings")
                          && ui.HasUiActionForTest("more.log.note");
        Check("启动器/底栏/日志稳定命中", stableHits,
              $"hub={hubTarget.Kind}/{hubTarget.ActionId} bottom={bottomTarget.Kind}/{bottomTarget.ActionId} log={logTarget.Kind}/{logTarget.ActionId}");
        ui.OpenSettingsPageForTest();

        // 1) 每一行都必须属于且只属于一个分类
        int unassigned = 0;
        for (int i = 0; i < rows; i++)
            if (ui.SettingsRowCategoryForTest(i) < 0) unassigned++;
        Check("所有行都归到分类", unassigned == 0, $"未归类 {unassigned}");

        // 2) 左侧分类：每一格都能命中
        int navBad = 0;
        for (int c = 0; c < cats; c++)
        {
            var r = ui.SettingsNavRectForTest(c);
            int hit = ui.MoreHitAtForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
            if (hit != 320 + c) { navBad++; Console.WriteLine($"    分类 {c} 命中 {hit}（应为 {320 + c}）"); }
        }
        Check("左侧分类全部可点", navBad == 0, $"异常 {navBad}");

        // 2.5) 方案 B 分页自检块（分类切换/滚动条/跨分类/AI 行）
        SettingsPaginationAudit.Run(ui, host, Check);

        // 3) 切到每一分类，页内每一行都要能命中自己（长页按需滚到可见）
        int rowBad = 0, offscreen = 0, targetBad = 0;
        for (int c = 0; c < cats; c++)
        {
            ui.SettingsSetCategoryForTest(c);
            for (int i = 0; i < rows; i++)
            {
                if (ui.SettingsRowCategoryForTest(i) != c) continue;
                var r = ui.SettingsRowRectForTest(i);
                var vp = ui.SettingsViewportRectForTest;
                float cx = (r.MinX + r.MaxX) * 0.5f, cy = (r.MinY + r.MaxY) * 0.5f;
                if (!r.IsEmpty && !vp.Contains(cx, cy))
                {
                    // 较长页（如「工具栏」「手势与滚轮」）需要滚动才能逐行看到。
                    float delta = cy < vp.MinY
                        ? (vp.MinY + 20f) - cy
                        : cy - (vp.MaxY - 20f);
                    ui.SetSettingsScrollForTest(ui.SettingsScrollValueForTest + delta);
                    r = ui.SettingsRowRectForTest(i);
                    vp = ui.SettingsViewportRectForTest;
                    cx = (r.MinX + r.MaxX) * 0.5f; cy = (r.MinY + r.MaxY) * 0.5f;
                }
                if (r.IsEmpty) { rowBad++; Console.WriteLine($"    行 {i} 矩形为空"); continue; }
                if (!vp.Contains(cx, cy)) { offscreen++; Console.WriteLine($"    行 {i} 不在视口（y={cy:F0}）"); continue; }
                int hit = ui.MoreHitAtForTest(cx, cy);
                if (hit != 60 + i) { rowBad++; Console.WriteLine($"    行 {i} 命中 {hit}（应为 {60 + i}）"); }
                var target = ui.MoreHitTargetAtForTest(cx, cy);
                if (target.Kind != HitKind.SettingsRow || target.ActionId != ui.RowActionIdForTest(i))
                {
                    targetBad++;
                    Console.WriteLine($"    行 {i} 稳定命中 {target.Kind}/{target.ActionId}（应为 SettingsRow/{ui.RowActionIdForTest(i)}）");
                }
            }
        }
        Check("所有行在所属分类页可见", offscreen == 0, $"离屏 {offscreen}");
        Check("所有行都能命中", rowBad == 0, $"异常 {rowBad}");
        Check("稳定命中对回动作", targetBad == 0, $"异常 {targetBad}");

        // 4) 单分类页也能滚动：工具栏页可滚、滚到底最后一行仍可见、滚动条可拖
        int barOnlyIdx = ui.SettingsRowIndexOfLabelForTest("退出 PPT 后");
        ui.SettingsSetCategoryForTest(0);
        bool canScroll = ui.SettingsScrollMaxForTest > 1f;
        Check("长页（工具栏）内容高于视口、可滚动", canScroll, $"max={ui.SettingsScrollMaxForTest:F0}");
        if (canScroll)
        {
            ui.SettingsScrollToForTest(ui.SettingsScrollMaxForTest);
            float max = ui.SettingsScrollMaxForTest;
            Check("滚到底不越界", MathF.Abs(ui.SettingsScrollValueForTest - max) < 0.5f,
                  $"{ui.SettingsScrollValueForTest:F0}/{max:F0}");
            Check("滚动后当前分类高亮不被抢走", ui.SettingsActiveCategoryForTest == 0,
                  $"高亮 {ui.SettingsActiveCategoryForTest}（应为 0）");

            var lr = ui.SettingsRowRectForTest(barOnlyIdx);
            var vp = ui.SettingsViewportRectForTest;
            Check("工具栏滚到底：末行「退出 PPT 后」可见且可命中",
                  !lr.IsEmpty && vp.Contains((lr.MinX + lr.MaxX) * 0.5f, (lr.MinY + lr.MaxY) * 0.5f)
                  && ui.MoreHitAtForTest((lr.MinX + lr.MaxX) * 0.5f, (lr.MinY + lr.MaxY) * 0.5f) == 60 + barOnlyIdx,
                  $"y={lr.MinY:F0}..{lr.MaxY:F0} / vp={vp.MinY:F0}..{vp.MaxY:F0}");

            var thumb = ui.SettingsScrollThumbRectForTest;
            int sh = ui.MoreHitAtForTest((thumb.MinX + thumb.MaxX) * 0.5f, (thumb.MinY + thumb.MaxY) * 0.5f);
            Check("滚动条可命中", sh == 340, $"命中 {sh}");
        }

        // 6) 双指纵滑 + 滚轮：设置页必须接住，不能漏到画布
        {
            ui.SettingsScrollToForTest(0);
            var vp = ui.SettingsViewportRectForTest;
            float cx = (vp.MinX + vp.MaxX) * 0.5f, cy = (vp.MinY + vp.MaxY) * 0.5f;
            bool begin = ui.TouchScroll(new UiTouchScrollEvent(UiTouchScrollPhase.Begin, cx, cy, 0, 0, 0));
            bool move = ui.TouchScroll(new UiTouchScrollEvent(UiTouchScrollPhase.Move, cx, cy, -100, -0.5f, 0));
            float afterMove = ui.SettingsScrollValueForTest;
            bool end = ui.TouchScroll(new UiTouchScrollEvent(UiTouchScrollPhase.End, cx, cy, 0, -0.5f, 0));
            Check("双指纵滑接住并滚动", begin && move && end && afterMove > 1f,
                  $"begin={begin} move={move} end={end} scroll={afterMove:F0}");

            float beforeFling = ui.SettingsScrollValueForTest;
            host.NowMs = 16;
            ui.PrepareFrame();
            bool flingMoved = ui.SettingsScrollValueForTest > beforeFling + 0.5f;
            Check("双指松手后惯性继续", flingMoved,
                  $"{beforeFling:F0} → {ui.SettingsScrollValueForTest:F0}");

            ui.TouchScroll(new UiTouchScrollEvent(UiTouchScrollPhase.Cancel, 0, 0, 0, 0, 0));
            ui.SettingsScrollToForTest(0);
            bool wheel = ui.Wheel(cx, cy, -120);
            Check("设置页滚轮可滚", wheel && ui.SettingsScrollValueForTest > 1f,
                  $"wheel={wheel} scroll={ui.SettingsScrollValueForTest:F0}");
        }

        // 7) 指针级双指纵滑：设置页的触摸按下会被 UI 先吃掉，必须自己记两根手指
        {
            ui.SettingsScrollToForTest(0);
            var vp = ui.SettingsViewportRectForTest;
            float cx = (vp.MinX + vp.MaxX) * 0.5f, cy = (vp.MinY + vp.MaxY) * 0.5f;
            var p1 = new UiPointerEvent(cx - 20, cy, 0.5f, false, false, true, 11);
            var p2 = new UiPointerEvent(cx + 20, cy, 0.5f, false, false, true, 12);
            ui.PointerDown(p1);
            ui.PointerDown(p2);
            ui.PointerMove(new UiPointerEvent(cx - 20, cy - 80, 0.5f, false, false, true, 11));
            ui.PointerMove(new UiPointerEvent(cx + 20, cy - 80, 0.5f, false, false, true, 12));
            float moved = ui.SettingsScrollValueForTest;
            ui.PointerUp(new UiPointerEvent(cx - 20, cy - 80, 0.5f, false, false, true, 11));
            ui.PointerUp(new UiPointerEvent(cx + 20, cy - 80, 0.5f, false, false, true, 12));
            ui.TouchScroll(new UiTouchScrollEvent(UiTouchScrollPhase.Cancel, 0, 0, 0, 0, 0));
            Check("指针级双指纵滑", moved > 1f, $"scroll={moved:F0}");
        }

        // 7.1 真实 UI 包装：FromTouch 必须传到 PointerMove/Up。
        //（之前包装层固定传 false，自检直接调 FullUi 看不出来，真机双指就永远不滚。）
        {
            var engine = new global::InkEngine.InkEngine();
            var ui2 = new FullUi();
            var host2 = new AuditHost(screen);
            ui2.AttachHostForTest(host2);
            ui2.PrepareSettingsAuditForTest(screen);
            engine.Ui = ui2;
            ui2.SettingsScrollToForTest(0);
            var vp = ui2.SettingsViewportRectForTest;
            float cx = (vp.MinX + vp.MaxX) * 0.5f, cy = (vp.MinY + vp.MaxY) * 0.5f;
            engine.UiPointerDownForTest(cx - 20, cy, true, 21);
            engine.UiPointerDownForTest(cx + 20, cy, true, 22);
            engine.UiPointerMoveForTest(cx - 20, cy - 80, true, 21);
            engine.UiPointerMoveForTest(cx + 20, cy - 80, true, 22);
            float moved = ui2.SettingsScrollValueForTest;
            engine.UiPointerUpForTest(cx - 20, cy - 80, true, 21);
            engine.UiPointerUpForTest(cx + 20, cy - 80, true, 22);
            Check("真实 UI 包装：双指 FromTouch 传到底", moved > 1f, $"scroll={moved:F0}");
        }

        // 7.1b 拖宫格后不能留下"幽灵手指"（2026-12-01 用户报：希沃触屏上拖一次图标，
        // 整块面板只剩滑动、连 ✕ 都点不掉）。根因是宫格拖动那次抬起走的分支提前
        // return 了，`SettingsTouchUp` 没跑到，触点账本里多留一根手指；下一次单指
        // 按下就被当成"第二根"，`SettingsTouchDown` 从此把所有点击当双指手势吃掉。
        {
            var ui3 = new FullUi();
            var host3 = new AuditHost(screen);
            ui3.AttachHostForTest(host3);
            ui3.PrepareSettingsAuditForTest(screen);
            ui3.SetProfileForTest(1);            // 自定义档：宫格才显示/可拖
            var chip = ui3.ChipRectForTest(3);
            var chip2 = ui3.ChipRectForTest(5);
            float hx = (chip.MinX + chip.MaxX) * 0.5f, hy = (chip.MinY + chip.MaxY) * 0.5f;
            float tx = (chip2.MinX + chip2.MaxX) * 0.5f, ty = (chip2.MinY + chip2.MaxY) * 0.5f;
            ui3.PointerDown(new UiPointerEvent(hx, hy, 0.5f, false, false, true, 41));
            ui3.PointerMove(new UiPointerEvent(tx, ty, 0.5f, false, false, true, 41));
            ui3.PointerUp(new UiPointerEvent(tx, ty, 0.5f, false, false, true, 41));
            // 重置顺序：只清顺序，不动档位/钉住；改过顺序后按钮才可命中。
            var reset = ui3.ResetOrderRectForTest;
            float sx = (reset.MinX + reset.MaxX) * 0.5f, sy = (reset.MinY + reset.MaxY) * 0.5f;
            int resetHit = ui3.MoreHitAtForTest(sx, sy);
            ui3.PointerDown(new UiPointerEvent(sx, sy, 0.5f, false, false, false, 43));
            ui3.PointerUp(new UiPointerEvent(sx, sy, 0.5f, false, false, false, 43));
            Check("重置顺序：可命中，点完恢复默认（钉住/档位不动）",
                  resetHit == 350 && ui3.OrderIsDefaultForTest && ui3.ProfileForTest == 1,
                  $"hit={resetHit} default={ui3.OrderIsDefaultForTest} profile={ui3.ProfileForTest}");
            // 单指点 ✕：必须真的关掉面板（以前这一下被当"双指手势"吃掉了）
            var close = ui3.MoreCloseRectForTest;
            float qx = (close.MinX + close.MaxX) * 0.5f, qy = (close.MinY + close.MaxY) * 0.5f;
            ui3.PointerDown(new UiPointerEvent(qx, qy, 0.5f, false, false, true, 42));
            ui3.PointerUp(new UiPointerEvent(qx, qy, 0.5f, false, false, true, 42));
            Check("拖宫格后单指仍能点关闭（不留幽灵手指）", !ui3.MoreOpenForTest,
                  $"面板 = {(ui3.MoreOpenForTest ? "仍开着" : "已关闭")}");
        }

        // 7.1c 拖动意图不能误触发「单击循环移区」：按下主栏芯片后拖到无效落点松手，
        // 必须原地取消（芯片仍留在主栏），不能像旧代码那样走 CycleToolbarChipZone 跳区。
        {
            var ui4 = new FullUi();
            var host4 = new AuditHost(screen);
            ui4.AttachHostForTest(host4);
            ui4.PrepareSettingsAuditForTest(screen);
            ui4.SetProfileForTest(1);
            var chip = ui4.ChipRectForTest(3);
            float hx = (chip.MinX + chip.MaxX) * 0.5f, hy = (chip.MinY + chip.MaxY) * 0.5f;
            var panel = ui4.MoreRectForTest;
            float bx = panel.MinX + 24f, by = panel.MinY + 12f;
            if (MathF.Abs(bx - hx) + MathF.Abs(by - hy) <= 24f) { bx = panel.MaxX - 24f; by = panel.MaxY - 12f; }
            int zone0 = ui4.ToolbarChipZoneForTest(3);
            ui4.PointerDown(new UiPointerEvent(hx, hy, 0.5f, false, false, true, 51));
            ui4.PointerMove(new UiPointerEvent((hx + bx) * 0.5f, (hy + by) * 0.5f, 0.5f, false, false, true, 51));
            ui4.PointerMove(new UiPointerEvent(bx, by, 0.5f, false, false, true, 51));
            ui4.PointerUp(new UiPointerEvent(bx, by, 0.5f, false, false, true, 51));
            int zone1 = ui4.ToolbarChipZoneForTest(3);
            Check("拖芯片到无效落点松手：不误触发单击跳区",
                  zone0 == 0 && zone1 == 0,
                  $"zone {zone0} → {zone1}（应保持主栏 0）");
        }

        // 7.2 更新说明页也能双指滚（不是只有设置页）
        {
            ui.SetMorePageForTest(2);
            ui.PrepareFrame();
            var vp = ui.HelpViewportRectForTest;
            float before = ui.HelpScrollForTest;
            float max = ui.HelpMaxScrollForTest;
            float cx = (vp.MinX + vp.MaxX) * 0.5f, cy = (vp.MinY + vp.MaxY) * 0.5f;
            ui.PointerDown(new UiPointerEvent(cx - 20, cy, 0.5f, false, false, true, 31));
            ui.PointerDown(new UiPointerEvent(cx + 20, cy, 0.5f, false, false, true, 32));
            ui.PointerMove(new UiPointerEvent(cx - 20, cy - 80, 0.5f, false, false, true, 31));
            ui.PointerMove(new UiPointerEvent(cx + 20, cy - 80, 0.5f, false, false, true, 32));
            float after = ui.HelpScrollForTest;
            ui.PointerUp(new UiPointerEvent(cx - 20, cy - 80, 0.5f, false, false, true, 31));
            ui.PointerUp(new UiPointerEvent(cx + 20, cy - 80, 0.5f, false, false, true, 32));
            Check("帮助页双指纵滑", max > 1f && after > before + 1f,
                  $"max={max:F0} {before:F0}→{after:F0}");
            ui.SetMorePageForTest(1);
            ui.PrepareFrame();
        }

        // 8) AI 服务页：假数据打开、字段/按钮命中、离屏出图（不写 ai.json、不联网）
        {
            ui.OpenApiPageForTest();
            Check("AI 服务页打开",
                  ui.MorePageIdForTest == "more.api" && ui.ApiProviderNameForTest == "DeepSeek 官方",
                  $"page={ui.MorePageIdForTest} provider={ui.ApiProviderNameForTest}");
            var baseRect = ui.ApiFieldRectForTest(1);
            int baseHit = ui.ApiHitAtForTest(
                (baseRect.MinX + baseRect.MaxX) * 0.5f, (baseRect.MinY + baseRect.MaxY) * 0.5f);
            var saveRect = ui.ApiBottomRectForTest(0);
            int saveHit = ui.ApiHitAtForTest(
                (saveRect.MinX + saveRect.MaxX) * 0.5f, (saveRect.MinY + saveRect.MaxY) * 0.5f);
            Check("AI 服务字段/按钮可命中", baseHit == 401 && saveHit == 405,
                  $"base={baseHit} save={saveHit}");

            ui.ApiClickForTest(400);            // 打开服务商菜单
            var itemRect = ui.ApiProviderItemRectForTest(1);
            int itemHit = ui.ApiHitAtForTest(
                (itemRect.MinX + itemRect.MaxX) * 0.5f, (itemRect.MinY + itemRect.MaxY) * 0.5f);
            Check("AI 服务菜单可命中", itemHit == 421, $"item={itemHit}");
            Check("AI 服务菜单离屏绘制", RenderSettingsPng(ui, "settings-api-menu.png"),
                  "reports/settings-api-menu.png");
            ui.ApiClickForTest(421);            // 选第二个服务商（自定义）
            Check("AI 服务切换服务商",
                  ui.ApiSelectedProviderIdForTest == "custom" && ui.ApiProviderNameForTest == "自定义",
                  $"id={ui.ApiSelectedProviderIdForTest} name={ui.ApiProviderNameForTest}");

            ui.ApiClickForTest(405);            // 保存
            Check("AI 服务保存", ui.ApiStatusForTest.Contains("已保存"), ui.ApiStatusForTest);
            ui.ApiClickForTest(404);            // 获取模型
            ui.PrepareFrame();
            Check("AI 服务获取模型",
                  ui.ApiStatusForTest == Loc.T("已获取 {0} 个模型，请在下拉里选择", 2),
                  ui.ApiStatusForTest);
            Check("获取模型后自动展开下拉",
                  ui.ApiModelMenuOpenForTest && ui.ApiModelCountForTest == 2,
                  $"open={ui.ApiModelMenuOpenForTest} models={ui.ApiModelCountForTest}");
            var modelItem = ui.ApiModelItemRectForTest(1);
            int modelHit = ui.ApiHitAtForTest(
                (modelItem.MinX + modelItem.MaxX) * 0.5f, (modelItem.MinY + modelItem.MaxY) * 0.5f);
            Check("模型下拉项可命中", modelHit == 441, $"hit={modelHit}");
            Check("模型下拉离屏绘制", RenderSettingsPng(ui, "settings-api-model-menu.png"),
                  "reports/settings-api-model-menu.png");
            ui.ApiClickForTest(441);
            Check("从下拉选择模型",
                  ui.ApiModelForTest == "deepseek-flash" && !ui.ApiModelMenuOpenForTest,
                  $"model={ui.ApiModelForTest} open={ui.ApiModelMenuOpenForTest}");
            ui.ApiClickForTest(407);            // 删除：第一次只确认
            ui.ApiClickForTest(407);            // 第二次真删
            Check("AI 服务删除", ui.ApiStatusForTest.Contains("已删除"), ui.ApiStatusForTest);

            Check("AI 服务页离屏绘制", RenderSettingsPng(ui, "settings-api.png"),
                  "reports/settings-api.png");
            ui.BackMorePageForTest();
            Check("AI 服务返回设置", ui.MorePageIdForTest == "more.settings",
                  $"page={ui.MorePageIdForTest}");
            ui.OpenSettingsPageForTest();
        }

        // 8.5 压感曲线子页：滑条命中 / 拖动 / 出图。
        {
            ui.OpenPressurePageForTest();
            Check("压感曲线页打开", ui.MorePageIdForTest == "more.pressure",
                  $"page={ui.MorePageIdForTest}");
            var slider = ui.PressureSliderRectForTest(1);          // 重写粗细
            int ph = ui.PressureHitForTest((slider.MinX + slider.MaxX) * 0.5f,
                                           (slider.MinY + slider.MaxY) * 0.5f);
            Check("压感曲线滑条可命中", ph == 361, $"hit={ph}");
            ui.PressureDownForTest(361, slider.MaxX, slider.MinY + 8f);
            ui.PressureUpForTest();
            Check("重写滑条拖到最右 = 3.00",
                  MathF.Abs(ui.PressureValueForTest(1) - 3.00f) < 0.05f,
                  $"重写倍率={ui.PressureValueForTest(1):F2}");
            Check("压感曲线页离屏绘制", RenderSettingsPng(ui, "settings-pressure.png"),
                  "reports/settings-pressure.png");
            ui.BackMorePageForTest();
            ui.OpenSettingsPageForTest();
        }

        // 8.6 书写列：「压感曲线…」等都在这一列，出图核对（「面积擦保护图形」2026-12-23 已删）。
        {
            ui.SettingsSetCategoryForTest(2);
            Check("书写列离屏绘制", RenderSettingsPng(ui, "settings-writing.png"),
                  "reports/settings-writing.png");
            ui.SettingsSetCategoryForTest(0);
        }

        // 8.7 快捷呼出 / 课件与白板（2026-12-20）：前者新增「呼出盘」总开关一行，
        //     后者的「白板 / PDF 窗口置顶」改成默认开——两页都出图核对。
        {
            ui.SettingsSetCategoryForTest(4);
            var master = ui.ToolbarRadialMasterRowRectForTest;
            var dot = ui.ToolbarDotRowRectForTest;
            Check("快捷呼出：总开关一行在小白点一行上面",
                  !master.IsEmpty && !dot.IsEmpty && master.MaxY <= dot.MinY + 0.01f,
                  $"总开关 y {master.MinY:F0}..{master.MaxY:F0}，小白点 y {dot.MinY:F0}..{dot.MaxY:F0}");
            Check("快捷呼出：总开关和小白点两行各命中自己",
                  ui.MoreHitAtForTest((master.MinX + master.MaxX) * 0.5f, (master.MinY + master.MaxY) * 0.5f) == 479
                  && ui.MoreHitAtForTest((dot.MinX + dot.MaxX) * 0.5f, (dot.MinY + dot.MaxY) * 0.5f) == 390,
                  "总开关应 479、小白点应 390");
            Check("快捷呼出页离屏绘制", RenderSettingsPng(ui, "settings-quickradial.png"),
                  "reports/settings-quickradial.png");

            ui.SettingsSetCategoryForTest(1);
            Check("课件与白板：「白板 / PDF 窗口置顶」默认开",
                  ui.IsToggleRowByLabelForTest("白板 / PDF 窗口置顶"), "开关应为开");
            Check("课件与白板页离屏绘制", RenderSettingsPng(ui, "settings-courseware.png"),
                  "reports/settings-courseware.png");

            ui.SettingsSetCategoryForTest(FullUi.BarsCategoryForTest);
            Check("四个条页离屏绘制", RenderSettingsPng(ui, "settings-bars.png"), "reports/settings-bars.png");

            ui.SettingsSetCategoryForTest(5);
            Check("快捷键页离屏绘制", RenderSettingsPng(ui, "settings-hotkeys.png"),
                  "reports/settings-hotkeys.png");
            Check("快捷键作用域：清屏开关可滚动到达并命中", ui.RevealHotkeyScopeForTest(KeyAction.Clear), "scope=Clear");
            Check("快捷键作用域离屏绘制", RenderSettingsPng(ui, "settings-hotkeys-scope.png"),
                  "reports/settings-hotkeys-scope.png");
            ui.SettingsSetCategoryForTest(5);
            bool hrStart = ui.StartHotkeyRecordingForTest(0);
            bool hrActive = ui.HotkeyRecordingActiveForTest;
            bool escConsumed = ui.HandleUiKey(0x1B /*Esc*/, false, false, false, false);
            bool escStops = !ui.HotkeyRecordingActiveForTest;
            bool hrStart2 = ui.StartHotkeyRecordingForTest(1);
            ui.SettingsSetCategoryForTest(0);       // 切换分类必须退出录入
            Check("快捷键录入：Esc/切换分类都会退出录入态",
                  hrStart && hrActive && escConsumed && escStops && hrStart2
                  && !ui.HotkeyRecordingActiveForTest,
                  $"start={hrStart} active={hrActive} esc消费={escConsumed} 停录={escStops} 切类停录={!ui.HotkeyRecordingActiveForTest}");
            ui.SettingsSetCategoryForTest(0);
        }

        // 8.7b 手势与滚轮（2026-12-29）：新分类导航 / 10 行命中 / 胶囊循环 / 灰显联动 / 恢复默认。
        GestureWheelAudit.Run(ui, host, (name, ok, detail) => Check(name, ok, detail));

        // 9) 日志页：绘制已搬到 LogPage，PageHost 渲染通路必须仍然出图。
        {
            ui.OpenLogPageForTest();
            var logNoteRect = ui.LogNoteRectForTest;
            int logHit = ui.MoreHitAtForTest(
                (logNoteRect.MinX + logNoteRect.MaxX) * 0.5f, (logNoteRect.MinY + logNoteRect.MaxY) * 0.5f);
            Check("日志页绘制/命中",
                  ui.MorePageIdForTest == "more.log" && logHit == 300
                  && RenderSettingsPng(ui, "settings-log.png"),
                  $"page={ui.MorePageIdForTest} hit={logHit} reports/settings-log.png");
            ui.OpenSettingsPageForTest();
        }

        // 10) 更新说明页：卡片时间线渲染、可滚动、视口命中与出图。
        {
            ui.OpenHelpPageForTest();
            var vp = ui.HelpViewportRectForTest;
            int bodyHit = ui.MoreHitAtForTest(
                (vp.MinX + vp.MaxX) * 0.5f, (vp.MinY + vp.MaxY) * 0.5f);
            Check("更新说明页绘制/命中",
                  ui.MorePageIdForTest == "more.help" && ui.HelpMaxScrollForTest > 1f
                  && bodyHit == 0 && RenderSettingsPng(ui, "settings-help.png"),
                  $"page={ui.MorePageIdForTest} maxScroll={ui.HelpMaxScrollForTest:F0} hit={bodyHit} reports/settings-help.png");
            ui.OpenSettingsPageForTest();
        }

        // 11) 启动器：绘制已搬到 MoreHomePage；格子/底栏命中仍走原表。
        {
            ui.OpenHomePageForTest();
            var hub = ui.HubTileRectForTest(0);
            int hubHit = ui.MoreHitAtForTest(
                (hub.MinX + hub.MaxX) * 0.5f, (hub.MinY + hub.MaxY) * 0.5f);
            var bottom = ui.HubBottomRectForTest(0);
            int bottomHit = ui.MoreHitAtForTest(
                (bottom.MinX + bottom.MaxX) * 0.5f, (bottom.MinY + bottom.MaxY) * 0.5f);
            Check("启动器绘制/命中",
                  ui.MorePageIdForTest == "more.home" && hubHit == 140 && bottomHit == 200
                  && RenderSettingsPng(ui, "settings-home.png"),
                  $"page={ui.MorePageIdForTest} hub={hubHit} bottom={bottomHit} reports/settings-home.png");
            ui.OpenSettingsPageForTest();
        }

        // 5) 每一行都能执行一次（不弹窗：命令全走 no-op 代理）
        // 先出两张图（顶部/底部），放在执行之前——执行会切深色主题，图会变。
        ui.SettingsScrollToForTest(0);
        Check("顶部整页离屏绘制", RenderSettingsPng(ui, "settings-audit-top.png"),
              "reports/settings-audit-top.png");
        if (canScroll)
        {
            ui.SettingsScrollToForTest(ui.SettingsScrollMaxForTest);
            Check("底部整页离屏绘制", RenderSettingsPng(ui, "settings-audit-bottom.png"),
                  "reports/settings-audit-bottom.png");
        }

        int actBad = 0;
        for (int i = 0; i < rows; i++)
        {
            try { ui.ActivateRowForTest(i); }
            catch (Exception ex)
            {
                actBad++;
                Console.WriteLine($"    行 {i} 执行异常：{ex.GetType().Name}: {ex.Message}");
            }
        }
        Check("所有行都能执行", actBad == 0, $"异常 {actBad}");

        Console.WriteLine($"  合计：{pass} 通过 / {fail} 失败");
        return fail == 0 ? 0 : 1;
    }

    /// <summary>离屏渲染：用 D2D device context 画到一张 CPU 可读位图，再写 PNG。</summary>
    /// <summary>把设置面板离屏画成 PNG（落在 exe 旁的 reports\）。窗口化自检也能借它出图。</summary>
    internal static bool RenderSettingsPng(FullUi ui, string fileName)
    {
        const int pad = 16;
        var panel = ui.MoreRectForTest;
        int w = (int)MathF.Ceiling(panel.MaxX - panel.MinX) + pad * 2;
        int h = (int)MathF.Ceiling(panel.MaxY - panel.MinY) + pad * 2;
        if (w <= 0 || h <= 0 || Gfx.D2DDevice == null) return false;

        var pf = new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied);
        using var ctx = Gfx.D2DDevice.CreateDeviceContext(DeviceContextOptions.None);
        using var target = ctx.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0,
            new BitmapProperties1(pf, 96f, 96f, BitmapOptions.Target | BitmapOptions.CannotDraw));
        using var cpu = ctx.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0,
            new BitmapProperties1(pf, 96f, 96f, BitmapOptions.CpuRead | BitmapOptions.CannotDraw));

        ctx.Target = target;
        ctx.BeginDraw();
        ctx.Clear(new Color4(0.92f, 0.92f, 0.94f, 1f));
        ctx.Transform = Matrix3x2.CreateTranslation(-panel.MinX + pad, -panel.MinY + pad);
        ui.Render(ctx, UiTheme.Default);
        ctx.Transform = Matrix3x2.Identity;
        var hr = ctx.EndDraw();
        ctx.Target = null;
        if (hr.Failure) return false;

        cpu.CopyFromBitmap(new System.Drawing.Point(0, 0), target);
        var map = cpu.Map(MapOptions.Read);
        var buf = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            System.Runtime.InteropServices.Marshal.Copy(
                IntPtr.Add(map.Bits, y * (int)map.Pitch), buf, y * w * 4, w * 4);
        cpu.Unmap();

        string dir = Path.Combine(AppContext.BaseDirectory, "reports");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, fileName),
                           PngWriter.EncodeBgraPremultiplied(buf, w, h));
        return true;
    }

    /// <summary>无窗口宿主：命令用 DispatchProxy 全部 no-op，状态用默认 UiState。</summary>
    internal sealed class AuditHost : IUiHost
    {
        private readonly Dictionary<string, string> _prefs = new();
        private readonly RectF _screen;

        public IEngineCommands Commands { get; }
        // UiState 是 struct，字段缺省是 0：界面上"整体透明度"那一行会显示成 0%，
        // 给一个和引擎一致的默认档（1 = 不透明）；AI 分类要可见，否则隐藏行和备份行
        // 在连续布局里会重叠（自检会把它当成"行命中串位"）。
        public UiState State { get; set; } = new()
        {
            WindowOpacity = 1f, AiPluginInstalled = true,
            PressureOn = true, TaperOn = true, DwellShapeOn = true,
            PageBarEnabled = true, ZoomBarEnabled = true,
            PressureMin = 0.22f, PressureMax = 2.00f, PressureGamma = 1.00f,
            // 和产品默认一致（2026-12-20）：白板 / PDF 置顶、呼出盘总开关、触控手势都是默认开。
            CanvasTopmostOn = true, RadialPaletteOn = true, TouchGesturesOn = true,
        };

        public AuditHost(RectF screen)
        {
            _screen = screen;
            Commands = DispatchProxy.Create<IEngineCommands, AuditCommands>();
            ((AuditCommands)Commands).Host = this;
        }

        public void HandleAuditCommand(string name, object[] args)
        {
            var st = State;
            if (name == "SetTouchGestures" && args != null && args.Length > 0)
            {
                State = st with { TouchGesturesOn = (bool)args[0] };
                return;
            }
            if (name == "ApplyGesturePrefs" && args != null && args.Length > 0)
            {
                var prefs = args[0] as IReadOnlyDictionary<string, string>;
                var cfg = TouchGesturePrefs.ResolveProfile(prefs, GetPref("touch.mode"), GetPref("touch.palmLevel"));
                State = st with
                {
                    TouchGesturesOn = cfg.Enabled,
                    WheelPpt = cfg.WheelPpt, WheelBoard = cfg.WheelBoard, WheelDesktop = cfg.WheelDesktop,
                    TwoFingerVerticalAnno = cfg.TwoFingerVerticalAnno,
                    TwoFingerVerticalBoard = cfg.TwoFingerVerticalBoard,
                    TwoFingerHorizontalFlip = cfg.TwoFingerHorizontalFlip,
                    TwoFingerRadial = cfg.TwoFingerRadial,
                    ThreeFingerEraseOn = cfg.ThreeFingerErase,
                    LongPressSelectOn = cfg.LongPressSelect,
                    TwoFingerPinch = cfg.TwoFingerPinch,
                    ThreeFingerAction = cfg.ThreeFingerAction,
                    FourFingerAction = cfg.FourFingerAction,
                    PalmEraseOn = cfg.PalmErase,
                };
            }
        }
        public RectF Screen => _screen;
        public RectF WorkArea => _screen;
        public float DpiScale => 1f;
        public float UiScale => 1f;
        public bool IsReattach => false;
        public Vortice.DirectWrite.IDWriteFactory TextFactory => Gfx.WriteFactory;
        public Vortice.Direct2D1.ID2D1Factory1 PathFactory => Gfx.D2DFactory;
        public double NowMs { get; set; }
        public int DocumentVersion => 0;
        public IAiApiUiService AiApi { get; } = new AuditAiApi();
        public void InvalidateUi() { }
        public string GetPref(string key) => _prefs.TryGetValue(key, out var v) ? v : null;
        public void SetPref(string key, string value)
        {
            if (value == null) _prefs.Remove(key);
            else _prefs[key] = value;
        }
        public string KeyText(KeyAction action) => null;
        public void SetFloatingTheme(UiTheme theme) { }
    }

    /// <summary>设置页手势 / 滚轮行自检用的命令代理：只把手势相关命令写回 AuditHost.State，其余 no-op。</summary>
    private class AuditCommands : DispatchProxy
    {
        public AuditHost Host;

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            Host?.HandleAuditCommand(targetMethod.Name, args);
            var rt = targetMethod.ReturnType;
            if (rt == typeof(void)) return null;
            if (rt == typeof(bool)) return false;
            if (rt == typeof(int)) return 0;
            if (rt == typeof(float)) return 0f;
            if (rt == typeof(double)) return 0d;
            if (rt == typeof(string)) return null;
            return rt.IsValueType ? Activator.CreateInstance(rt) : null;
        }
    }

    /// <summary>API 页自检用的假数据；不写 ai.json、不联网。</summary>
    private sealed class AuditAiApi : IAiApiUiService
    {
        private readonly AiApiSettingsSnapshot _snapshot = new()
        {
            ActiveId = "deepseek-official",
            Providers =
            {
                new AiApiProviderInfo
                {
                    Id = "deepseek-official", Name = "DeepSeek 官方",
                    BaseUrl = "https://api.deepseek.com", Key = "sk-audit",
                    Model = "deepseek-flash", Builtin = true,
                },
                new AiApiProviderInfo
                {
                    Id = "custom", Name = "自定义",
                    BaseUrl = "https://example.com/v1", Key = "sk-custom",
                    Model = "vl-model", Builtin = false,
                },
            },
        };

        public AiApiSettingsSnapshot Load() => _snapshot;

        public bool Save(AiApiSaveRequest request, out string error, out string activeId)
        {
            error = "";
            activeId = request?.Id ?? "";
            return true;
        }

        public bool Delete(string id, out string error)
        {
            error = "";
            return true;
        }

        public Task<AiApiModelsResult> FetchModelsAsync(string baseUrl, string key)
            => Task.FromResult(new AiApiModelsResult { Ok = true, Models = { "vl-model", "deepseek-flash" } });

        public void OpenKeyUrl(string id) { }
    }

    /// <summary>IEngineCommands 太大，用反射代理全部返回默认值；只为让 ActivateRow 不碰真引擎。</summary>
    private class NoopCommands : DispatchProxy
    {
        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            var rt = targetMethod.ReturnType;
            if (rt == typeof(void)) return null;
            if (rt == typeof(bool)) return false;
            if (rt == typeof(int)) return 0;
            if (rt == typeof(float)) return 0f;
            if (rt == typeof(double)) return 0d;
            if (rt == typeof(string)) return null;
            return rt.IsValueType ? Activator.CreateInstance(rt) : null;
        }
    }
}
