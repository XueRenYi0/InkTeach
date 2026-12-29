// [职责] 「设置 → 手势与滚轮」后台自检测试块：新分类导航 / 13 行命中 / 胶囊循环 / 灰显联动 / 恢复默认与出图。
// [测试] --settingsaudit（由 SettingsAudit.Run 调用）
using System;
using InkEngine;
using InkUi;
using Vortice.Mathematics;

namespace InkTeach;

internal static class GestureWheelAudit
{
    public static void Run(FullUi ui, SettingsAudit.AuditHost host, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string detail = "") => check(name, ok, detail);

        ui.SettingsSetCategoryForTest(3);
        Check("手势与滚轮：分类可切换且行可见",
              ui.SettingsActiveCategoryForTest == 3
              && !ui.GestureResetRectForTest(0).IsEmpty
              && !ui.GestureResetRectForTest(1).IsEmpty,
              $"active={ui.SettingsActiveCategoryForTest}");

        string[] wantDefaults =
        {
            "翻页", "平滑滚动", "滚动墨迹",
            "手势",
            "点选 / 框选", "缩放画布与对象", "滚动墨迹",
            "滚动视野", "翻页", "呼出快捷盘",
            "临时橡皮擦", "关闭", "临时橡皮擦",
        };
        bool defaultsOk = true;
        string defaultsActual = "";
        for (int slot = 0; slot < wantDefaults.Length; slot++)
        {
            string val = ui.GestureRowValueForTest(slot);
            if (val == wantDefaults[slot]) continue;
            defaultsOk = false;
            defaultsActual += $"{slot}:{val}(期望 {wantDefaults[slot]}) ";
        }
        Check("手势与滚轮：13 行默认动作值", defaultsOk, defaultsActual);

        int hitBad = 0;
        string hitDetail = "";
        for (int slot = 0; slot < 13; slot++)
        {
            EnsureVisible(ui, ui.GestureRowRectForTest(slot));
            int rowIdx = ui.GestureRowIndexForTest(slot);
            var rr = ui.GestureRowRectForTest(slot);
            var cr = ui.GestureCapsuleRectForTest(slot);
            float rx = (rr.MinX + rr.MaxX) * 0.5f, ry = (rr.MinY + rr.MaxY) * 0.5f;
            float cxp = (cr.MinX + cr.MaxX) * 0.5f, cyp = (cr.MinY + cr.MaxY) * 0.5f;
            if (ui.MoreHitAtForTest(rx, ry) != 60 + rowIdx
                || ui.MoreHitAtForTest(cxp, cyp) != 60 + rowIdx
                || !ui.SettingsViewportRectForTest.Contains(rx, ry))
            {
                hitBad++;
                if (hitDetail.Length < 120)
                    hitDetail += $"slot{slot}:row={ui.MoreHitAtForTest(rx, ry)}/cap={ui.MoreHitAtForTest(cxp, cyp)}期望{60 + rowIdx} ";
            }
        }
        Check("手势与滚轮：13 行与胶囊都能命中自己", hitBad == 0, hitBad == 0 ? "" : hitDetail);

        ui.SettingsSetCategoryForTest(3);
        ClickRect(ui, ui.GestureRowRectForTest(0));
        bool c1 = ui.GestureRowValueForTest(0) == "滚动墨迹"
                  && ui.ProfileGesturePrefForTest("input.wheel.ppt") == "scroll";
        ui.SettingsSetCategoryForTest(3);
        ClickRect(ui, ui.GestureRowRectForTest(0));
        bool c2 = ui.GestureRowValueForTest(0) == "关闭"
                  && ui.ProfileGesturePrefForTest("input.wheel.ppt") == "off";
        ui.SettingsSetCategoryForTest(3);
        ClickRect(ui, ui.GestureRowRectForTest(0));
        bool c3 = ui.GestureRowValueForTest(0) == "翻页"
                  && ui.ProfileGesturePrefForTest("input.wheel.ppt") == "page";
        Check("手势与滚轮：PPT 滚轮三态循环并落 Profile",
              c1 && c2 && c3, $"scroll={c1} off={c2} page={c3}");

        ClickSlot(ui, 1);
        bool boardCycled = ui.GestureRowValueForTest(1) == "整页翻页"
                           && ui.ProfileGesturePrefForTest("input.wheel.board") == "page";
        Check("手势与滚轮：白板滚轮循环并落 Profile", boardCycled,
              $"value={ui.GestureRowValueForTest(1)}");

        ClickReset(ui, 0);
        Check("手势与滚轮：鼠标滚轮「恢复默认」",
              ui.GestureRowValueForTest(0) == "翻页"
              && ui.GestureRowValueForTest(1) == "平滑滚动"
              && ui.GestureRowValueForTest(2) == "滚动墨迹"
              && !ui.HasProfileGesturePrefForTest("input.wheel.ppt")
              && !ui.HasProfileGesturePrefForTest("input.wheel.board"),
              $"ppt={ui.GestureRowValueForTest(0)} board={ui.GestureRowValueForTest(1)}");

        RunTouchMaster(ui, host, check);
        RunTouchActionCycles(ui, check);
        RunTouchResetAndRender(ui, check);
    }

    private static void RunTouchMaster(FullUi ui, SettingsAudit.AuditHost host,
        Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string detail = "") => check(name, ok, detail);

        ui.SettingsSetCategoryForTest(3);
        ClickSlot(ui, 3);
        bool grayOn = !host.State.TouchGesturesOn && ui.GestureRowValueForTest(3) == "仅单指书写";
        bool grayRows = true;
        for (int slot = 4; slot <= 12; slot++)
            if (!ui.GestureRowGrayForTest(slot)) grayRows = false;
        bool notGray = !ui.GestureRowGrayForTest(0) && !ui.GestureRowGrayForTest(1)
                       && !ui.GestureRowGrayForTest(2) && !ui.GestureRowGrayForTest(3);
        ui.SettingsSetCategoryForTest(3);
        var dimRow = ui.GestureRowRectForTest(6);
        if ((dimRow.MinY + dimRow.MaxY) * 0.5f > ui.SettingsViewportRectForTest.MaxY - 18f)
        {
            ui.SetSettingsScrollForTest(ui.SettingsScrollValueForTest + 140f);
            dimRow = ui.GestureRowRectForTest(6);
        }
        int dimHit = ui.MoreHitAtForTest((dimRow.MinX + dimRow.MaxX) * 0.5f,
            (dimRow.MinY + dimRow.MaxY) * 0.5f);
        string beforeDim = ui.GestureRowValueForTest(6);
        ClickRect(ui, dimRow);
        bool dimNoClick = dimHit != 60 + ui.GestureRowIndexForTest(6)
                          && ui.GestureRowValueForTest(6) == beforeDim;
        Check("手势与滚轮：总开关=仅单指书写时下方 9 行灰显且禁用",
              grayOn && grayRows && notGray && dimNoClick,
              $"on={host.State.TouchGesturesOn} grayRows={grayRows} dimHit={dimHit} noClick={dimNoClick}");
        ui.SettingsSetCategoryForTest(3);
        Check("手势与滚轮：灰显态离屏绘制",
              SettingsAudit.RenderSettingsPng(ui, "settings-gestures-wheel-single.png"),
              "reports/settings-gestures-wheel-single.png");

        ClickSlot(ui, 3);
        bool grayOff = host.State.TouchGesturesOn
                       && !ui.GestureRowGrayForTest(4) && !ui.GestureRowGrayForTest(12)
                       && ui.GestureRowValueForTest(3) == "手势";
        Check("手势与滚轮：总开关切回手势后立即恢复", grayOff,
              $"on={host.State.TouchGesturesOn}");
    }

    private static void RunTouchActionCycles(FullUi ui, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string detail = "") => check(name, ok, detail);

        ui.SettingsSetCategoryForTest(3);
        ClickSlot(ui, 5);
        bool pinch1 = ui.GestureRowValueForTest(5) == "仅缩放对象"
                      && ui.ProfileGesturePrefForTest("gestures.twoFingerPinch") == "selection";
        ClickSlot(ui, 5);
        bool pinch2 = ui.GestureRowValueForTest(5) == "关闭"
                      && ui.ProfileGesturePrefForTest("gestures.twoFingerPinch") == "off";
        ClickSlot(ui, 5);
        bool pinch3 = ui.GestureRowValueForTest(5) == "缩放画布与对象"
                      && ui.ProfileGesturePrefForTest("gestures.twoFingerPinch") == "all";
        Check("手势与滚轮：双指捏合三态循环并落 Profile",
              pinch1 && pinch2 && pinch3, $"sel={pinch1} off={pinch2} all={pinch3}");

        ClickSlot(ui, 10);
        bool three1 = ui.GestureRowValueForTest(10) == "点选 / 框选"
                      && ui.ProfileGesturePrefForTest("gestures.threeFinger") == "select"
                      && !ui.HasProfileGesturePrefForTest("gestures.threeFingerErase");
        ClickSlot(ui, 10);
        bool three2 = ui.GestureRowValueForTest(10) == "呼出快捷盘"
                      && ui.ProfileGesturePrefForTest("gestures.threeFinger") == "radial";
        ClickSlot(ui, 10);
        bool three3 = ui.GestureRowValueForTest(10) == "关闭"
                      && ui.ProfileGesturePrefForTest("gestures.threeFinger") == "off";
        ClickSlot(ui, 10);
        bool three4 = ui.GestureRowValueForTest(10) == "临时橡皮擦"
                      && ui.ProfileGesturePrefForTest("gestures.threeFinger") == "erase";
        Check("手势与滚轮：三指手势四态循环并落 Profile",
              three1 && three2 && three3 && three4,
              $"select={three1} radial={three2} off={three3} erase={three4}");

        ClickSlot(ui, 11);
        bool four1 = ui.GestureRowValueForTest(11) == "临时橡皮擦"
                     && ui.ProfileGesturePrefForTest("gestures.fourFinger") == "erase";
        ClickSlot(ui, 11);
        bool four2 = ui.GestureRowValueForTest(11) == "点选 / 框选"
                     && ui.ProfileGesturePrefForTest("gestures.fourFinger") == "select";
        ClickSlot(ui, 11);
        bool four3 = ui.GestureRowValueForTest(11) == "呼出快捷盘"
                     && ui.ProfileGesturePrefForTest("gestures.fourFinger") == "radial";
        ClickSlot(ui, 11);
        bool four4 = ui.GestureRowValueForTest(11) == "关闭"
                     && ui.ProfileGesturePrefForTest("gestures.fourFinger") == "off";
        Check("手势与滚轮：四指手势四态循环并落 Profile",
              four1 && four2 && four3 && four4,
              $"erase={four1} select={four2} radial={four3} off={four4}");

        ClickSlot(ui, 12);
        bool palm1 = ui.GestureRowValueForTest(12) == "关闭"
                     && ui.ProfileGesturePrefForTest("gestures.palmErase") == "0"
                     && !_palmStateCheck(ui);
        ClickSlot(ui, 12);
        bool palm2 = ui.GestureRowValueForTest(12) == "临时橡皮擦"
                     && ui.ProfileGesturePrefForTest("gestures.palmErase") == "1"
                     && _palmStateCheck(ui);
        Check("手势与滚轮：手掌大面积擦开关并落 Profile", palm1 && palm2,
              $"off={palm1} on={palm2}");

        ClickSlot(ui, 4);
        bool lp1 = ui.GestureRowValueForTest(4) == "关闭"
                   && ui.ProfileGesturePrefForTest("gestures.longPress") == "0";
        ClickSlot(ui, 4);
        bool lp2 = ui.GestureRowValueForTest(4) == "点选 / 框选"
                   && ui.ProfileGesturePrefForTest("gestures.longPress") == "1";
        Check("手势与滚轮：单指长按开关并落 Profile", lp1 && lp2, $"off={lp1} on={lp2}");
    }

    private static bool _palmStateCheck(FullUi ui)
        => ui.UiHostRef.State.PalmEraseOn;

    private static void RunTouchResetAndRender(FullUi ui, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string detail = "") => check(name, ok, detail);

        ui.SettingsSetCategoryForTest(3);
        ClickSlot(ui, 8);
        ClickSlot(ui, 9);
        ClickSlot(ui, 10);
        ClickSlot(ui, 11);
        ClickSlot(ui, 12);
        bool toggled = ui.GestureRowValueForTest(8) == "关闭"
                       && ui.GestureRowValueForTest(9) == "关闭"
                       && ui.GestureRowValueForTest(10) == "点选 / 框选"
                       && ui.GestureRowValueForTest(11) == "临时橡皮擦"
                       && ui.GestureRowValueForTest(12) == "关闭"
                       && ui.ProfileGesturePrefForTest("gestures.twoFingerHorizontal") == "0"
                       && ui.ProfileGesturePrefForTest("gestures.twoFingerRadial") == "0"
                       && ui.ProfileGesturePrefForTest("gestures.threeFinger") == "select"
                       && ui.ProfileGesturePrefForTest("gestures.fourFinger") == "erase"
                       && ui.ProfileGesturePrefForTest("gestures.palmErase") == "0";
        ClickReset(ui, 1);
        bool resetTouch = true;
        string resetDetail = "";
        for (int slot = 0; slot < 13; slot++)
        {
            string val = ui.GestureRowValueForTest(slot);
            string want = slot switch
            {
                0 => "翻页", 1 => "平滑滚动", 2 => "滚动墨迹",
                3 => "手势",
                4 => "点选 / 框选", 5 => "缩放画布与对象", 6 => "滚动墨迹",
                7 => "滚动视野", 8 => "翻页", 9 => "呼出快捷盘",
                10 => "临时橡皮擦", 11 => "关闭", 12 => "临时橡皮擦",
                _ => "",
            };
            if (val != want) { resetTouch = false; resetDetail += $"{slot}:{val} "; }
        }
        bool resetKeysGone = !ui.HasProfileGesturePrefForTest("gestures.twoFingerHorizontal")
                             && !ui.HasProfileGesturePrefForTest("gestures.twoFingerRadial")
                             && !ui.HasProfileGesturePrefForTest("gestures.threeFinger")
                             && !ui.HasProfileGesturePrefForTest("gestures.threeFingerErase")
                             && !ui.HasProfileGesturePrefForTest("gestures.fourFinger")
                             && !ui.HasProfileGesturePrefForTest("gestures.palmErase")
                             && !ui.HasProfileGesturePrefForTest("gestures.longPress")
                             && !ui.HasProfileGesturePrefForTest("gestures.twoFingerPinch");
        Check("手势与滚轮：触控手势「恢复默认」全组还原",
              toggled && resetTouch && resetKeysGone,
              $"toggled={toggled} reset={resetTouch} keysGone={resetKeysGone} {resetDetail}");

        ui.SettingsSetCategoryForTest(3);
        Check("手势与滚轮页离屏绘制", SettingsAudit.RenderSettingsPng(ui, "settings-gestures-wheel.png"),
              "reports/settings-gestures-wheel.png");
        ui.SetSettingsScrollForTest(ui.SettingsScrollValueForTest + 150f);
        Check("手势与滚轮页（下滚）离屏绘制",
              SettingsAudit.RenderSettingsPng(ui, "settings-gestures-wheel-bottom.png"),
              "reports/settings-gestures-wheel-bottom.png");
        ui.SettingsSetCategoryForTest(0);
    }

    private static void EnsureVisible(FullUi ui, RectF r)
    {
        if (r.IsEmpty) return;
        var vp = ui.SettingsViewportRectForTest;
        float cy = (r.MinY + r.MaxY) * 0.5f;
        if (cy >= vp.MinY + 18f && cy <= vp.MaxY - 18f) return;
        float delta = cy < vp.MinY + 18f
            ? (vp.MinY + 18f) - cy
            : cy - (vp.MaxY - 18f);
        ui.SetSettingsScrollForTest(ui.SettingsScrollValueForTest + delta);
    }

    private static void ClickSlot(FullUi ui, int slot)
    {
        var r = ui.GestureRowRectForTest(slot);
        EnsureVisible(ui, r);
        r = ui.GestureRowRectForTest(slot);
        ClickRect(ui, r);
    }

    private static void ClickReset(FullUi ui, int group)
    {
        ui.SettingsSetCategoryForTest(3);
        var rr = ui.GestureResetRectForTest(group);
        EnsureVisible(ui, rr);
        rr = ui.GestureResetRectForTest(group);
        ClickRect(ui, rr);
    }

    private static void ClickRect(FullUi ui, RectF r)
    {
        var ev = new UiPointerEvent((r.MinX + r.MaxX) * 0.5f,
            (r.MinY + r.MaxY) * 0.5f, 1f, false, false);
        ui.PointerDown(ev);
        ui.PointerUp(ev);
    }
}
