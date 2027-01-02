// [职责] 四个浮动条"老师定过的位置必须原样留着"的单测：重开 PPT、重启软件、开设置预览都不许挪。
// [测试] --unittest BarPlace

using System.Numerics;
using InkEngine;
using InkUi;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsBarPlace
{
    /// <summary>2027-01-01 学校反馈：批注栏拖到一体机最底端，关掉再开 PPT 会抬起来一截。</summary>
    [UnitTest]
    internal static void BarPlace_MainBar_SurvivesPptReopenAndRestart()
    {
        var host = new ProfileTest.ProfileTestHost("", "");
        var ui = Attach(host);
        var start = ui.BarRectForTest;
        DragBar(ui, new Vector2(60f, 400f));                 // 拼命往下拖，夹在屏幕底边
        var placed = ui.BarRectForTest;
        Check.True(placed.MaxY > start.MaxY + 4f && placed.MinX > start.MinX + 40f,
            $"（前提）条真的拖到了最底下：{start} → {placed}");

        for (int i = 0; i < 3; i++)
        {
            SetPpt(ui, host, true);
            Same(placed, ui.BarRectForTest, $"第 {i + 1} 次进放映");
            SetPpt(ui, host, false);
            Same(placed, ui.BarRectForTest, $"第 {i + 1} 次退出放映");
        }

        var again = Attach(host);                            // 同一份设置，重启软件
        Same(placed, again.BarRectForTest, "重启软件");
        SetPpt(again, host, true);
        Same(placed, again.BarRectForTest, "重启后再进放映");
        SetPpt(again, host, false);

        // 退放映自动收边会临时归到底边；露面时必须放回老师定的地方
        DragBar(again, new Vector2(-30f, -260f));
        var high = again.BarRectForTest;
        host.State = host.State with { BarIdleMode = BarIdleMode.StowEdge };
        SetPpt(again, host, true);
        Same(high, again.BarRectForTest, "收边模式进放映");
        SetPpt(again, host, false);
        again.Activate();
        Same(high, again.BarRectForTest, "自动收边后再叫出来");
    }

    [UnitTest]
    internal static void BarPlace_PageAndZoomBars_NotResetByStartupOrPreview()
    {
        // 界面每次启动都把存盘的"九档位置"推给引擎：没变就不许再推（推 = 清掉拖好的位置）
        var host = new ProfileTest.ProfileTestHost("", "");
        host.SetPref("pageBarPos", "bottomCorners");
        host.State = host.State with { PageBarPosition = PageZoomBarPosition.BottomCorners };
        Attach(host);
        Check.True(!host.CallArgs.ContainsKey("SetPageBarPosition"), "位置没变，启动时不该重摆");
        host.SetPref("pageBarPos", "midRight");
        Attach(host);
        Check.Equal("MidRight", host.CallArgs["SetPageBarPosition"]);

        var e = new InkEngine.InkEngine();
        Screen(e, 1920, 1080);
        e.PageBarPosition = PageZoomBarPosition.BottomCorners;
        e.SetUiPref("pptBarX", "300.0"); e.SetUiPref("pptBarY", "1010.0");
        e.SetUiPref("docZoomBarX", "900.0"); e.SetUiPref("docZoomBarY", "1010.0");
        e.SetPptModeForTest(true);
        e.LoadBarPositions();
        var page = e.PptBarRect(); var zoom = e.DocZoomBarRect();
        Check.True(Math.Abs(page.MinX - 300f) < 1f && Math.Abs(zoom.MinX - 900f) < 1f, $"{page} / {zoom}");

        e.SetPageBarPreviewFromUi(true);
        Same(page, e.PptBarRect(), "开设置预览：翻页条");
        Same(zoom, e.DocZoomBarRect(), "开设置预览：放大条");
        e.SetPageBarPreviewFromUi(false);

        // 临时换到小屏（投影复制模式）再换回来：夹取只影响画在哪，不许改写定下的位置
        Screen(e, 1024, 768);
        Check.True(e.PptBarRect().MaxY <= 768f && e.DocZoomBarRect().MaxY <= 768f);
        Screen(e, 1920, 1080);
        Same(page, e.PptBarRect(), "换回大屏：翻页条");
        Same(zoom, e.DocZoomBarRect(), "换回大屏：放大条");
    }

    /// <summary>2027-01-01 学校反馈：上课时点工具、点页码手一滑就把条拖跑了 → 开了「上课时锁定条位置」后只有设置页能挪。</summary>
    [UnitTest]
    internal static void BarPlace_BarsOnlyMoveInsideSettings()
    {
        // 批注栏（界面）：锁定后平时拖不动，滑出松手不触发；打开「四个条」设置页后照常能拖。
        var host = new ProfileTest.ProfileTestHost("", "");
        var ui = Attach(host);
        ui.FreeDragForTest = false;
        host.State = host.State with { Bars = host.State.Bars with { LockedInClass = true } };
        ui.OnStateChanged(host.State);
        var start = ui.BarRectForTest;
        ui.SetExpandForTest(1f);
        DragBar(ui, new Vector2(300f, -200f));
        Same(start, ui.BarRectForTest, "锁定时上课时按住主栏拖");
        Check.True(host.GetPref("mainBarX") == null, "锁定时没动过就别记位置");
        var pen = ui.CellRectForTest(1);
        float cx = (pen.MinX + pen.MaxX) * 0.5f, cy = (pen.MinY + pen.MaxY) * 0.5f;
        host.CallArgs.Clear();
        Press(cx, cy, 200f, -150f);
        Check.Equal(0, host.CallArgs.Count, "锁定时按住笔滑出去松手 = 没点");
        Press(cx, cy, 3f, 3f);                               // 手抖几个像素照样算点
        Check.True(host.CallArgs.Count > 0, "原地一点要有反应");
        void Press(float x, float y, float dx, float dy)
        {
            ui.PointerDown(new UiPointerEvent(x, y, 1f, false, false));
            ui.PointerMove(new UiPointerEvent(x + dx, y + dy, 1f, false, false));
            ui.PointerUp(new UiPointerEvent(x + dx, y + dy, 1f, false, false));
        }

        // 打开「设置 → 四个条」：锁定状态下仍能摆批注栏并记住位置。
        ui.OpenSettingsPageForTest();
        ui.SettingsSetCategoryForTest(FullUi.BarsCategoryForTest);
        ui.Layout(host.Screen, host.DpiScale);
        ui.SetExpandForTest(1f);
        var beforeSettingsDrag = ui.BarRectForTest;
        DragBar(ui, new Vector2(120f, -260f));
        Check.True(Math.Abs(ui.BarRectForTest.MinX - beforeSettingsDrag.MinX) > 30f
                   || Math.Abs(ui.BarRectForTest.MinY - beforeSettingsDrag.MinY) > 30f,
                   $"设置页里批注栏拖得动：{beforeSettingsDrag} → {ui.BarRectForTest}");
        Check.True(host.GetPref("mainBarX") != null && host.GetPref("mainBarY") != null, "设置页挪完记住位置");
        ui.CloseMoreForTest();

        var e = new InkEngine.InkEngine();
        Screen(e, 1920, 1080);
        e.PageBarPosition = PageZoomBarPosition.BottomCorners;
        e.SetPptModeForTest(true);
        e.SetBarsLockedInClassFromUi(true);
        Check.True(e.BarsSnapshot().LockedInClass, "锁定状态进快照");
        Check.Equal("1", e.GetUiPref("bars.lock"));
        foreach (bool editing in new[] { false, true })
        {
            e.EditBarsForTest(editing);
            var page = e.PptBarRect(); var zoom = e.DocZoomBarRect();
            var pc = PptBar.MergedPageCell(page, e.UiUnit, e.PptBarVertical);
            Slide(pc.MinX + 8f, pc.MinY + 8f);
            Slide((zoom.MinX + zoom.MaxX) * 0.5f, zoom.MinY + 8f);
            if (!editing)
            {
                Same(page, e.PptBarRect(), "锁定时放映中拖翻页条"); Same(zoom, e.DocZoomBarRect(), "锁定时放映中拖放大条");
                Check.True(!e.PptPagePanelOpen && !e.PptZoomMenuOpen, "锁定时滑出格子松手不许开浮层");
            }
            else
            {
                Check.True(e.PptBarRect().MinX > page.MinX + 50f, "设置页里翻页条拖得动");
                Check.True(e.DocZoomBarRect().MinY < zoom.MinY - 50f, "设置页里放大条拖得动");
            }
        }
        // 持久化：重启读回来仍是锁定；关掉后不写盘。
        var again = new InkEngine.InkEngine();
        Screen(again, 1920, 1080);
        again.SetUiPref("bars.lock", e.GetUiPref("bars.lock"));
        again.Bars.Load(again.GetUiPref);
        Check.True(again.Bars.LockedInClass, "重启后仍记得锁定");
        e.SetBarsLockedInClassFromUi(false);
        Check.True(e.GetUiPref("bars.lock") == null, "关掉锁定不写盘");
        Check.True(!e.BarsSnapshot().LockedInClass);

        void Slide(float x, float y)
        {
            e.PptBarPointerDown(x, y); e.PptBarPointerMove(x + 90f, y - 200f); e.PptBarPointerUp(x + 90f, y - 200f);
        }
    }

    /// <summary>2027-01-02：默认不锁定，老用户平时直接拖批注栏 / 翻页条 / 放大条照旧，位置记得住。</summary>
    [UnitTest]
    internal static void BarPlace_UnlockedByDefault_DragAndRemember()
    {
        var host = new ProfileTest.ProfileTestHost("", "");
        var ui = Attach(host);
        ui.FreeDragForTest = false;
        Check.True(!host.State.Bars.LockedInClass, "默认不锁定");
        var start = ui.BarRectForTest;
        DragBar(ui, new Vector2(120f, -260f));
        Check.True(Math.Abs(ui.BarRectForTest.MinX - start.MinX) > 30f
                   || Math.Abs(ui.BarRectForTest.MinY - start.MinY) > 30f,
                   $"默认平时批注栏直接拖得动：{start} → {ui.BarRectForTest}");
        Check.True(host.GetPref("mainBarX") != null && host.GetPref("mainBarY") != null, "拖完记住批注栏位置");

        var e = new InkEngine.InkEngine();
        Screen(e, 1920, 1080);
        e.PageBarPosition = PageZoomBarPosition.BottomCorners;
        e.SetPptModeForTest(true);
        Check.True(!e.BarsSnapshot().LockedInClass, "引擎默认不锁定");
        var page = e.PptBarRect(); var zoom = e.DocZoomBarRect();
        var pc = PptBar.MergedPageCell(page, e.UiUnit, e.PptBarVertical);
        Slide(pc.MinX + 8f, pc.MinY + 8f);
        Slide((zoom.MinX + zoom.MaxX) * 0.5f, zoom.MinY + 8f);
        Check.True(e.PptBarRect().MinX > page.MinX + 50f, "默认平时翻页条拖得动");
        Check.True(e.DocZoomBarRect().MinY < zoom.MinY - 50f, "默认平时放大条拖得动");
        Check.True(e.GetUiPref("pptBarX") != null && e.GetUiPref("pptBarY") != null, "翻页条拖完记住位置");
        Check.True(e.GetUiPref("docZoomBarX") != null && e.GetUiPref("docZoomBarY") != null, "放大条拖完记住位置");

        void Slide(float x, float y)
        {
            e.PptBarPointerDown(x, y); e.PptBarPointerMove(x + 90f, y - 200f); e.PptBarPointerUp(x + 90f, y - 200f);
        }
    }

    internal static void Screen(InkEngine.InkEngine e, int w, int h) { e._virtualW = w; e._virtualH = h; }

    internal static FullUi Attach(ProfileTest.ProfileTestHost host)
    {
        var ui = new FullUi();
        ui.Attach(host);
        ui.FreeDragForTest = true;                           // 这里查的是位置记不记得住；能不能拖另有用例
        return ui;
    }

    internal static void SetPpt(FullUi ui, ProfileTest.ProfileTestHost host, bool on)
    {
        host.State = host.State with { PptMode = on };
        ui.OnStateChanged(host.State);
    }

    /// <summary>真走一遍指针：按住第一格、移动、松手。</summary>
    internal static void DragBar(FullUi ui, Vector2 by)
    {
        var r = ui.BarRectForTest;
        float x = r.MinX + 24f, y = (r.MinY + r.MaxY) * 0.5f;
        ui.PointerDown(new UiPointerEvent(x, y, 1f, false, false));
        ui.PointerMove(new UiPointerEvent(x + by.X * 0.5f, y + by.Y * 0.5f, 1f, false, false));
        ui.PointerMove(new UiPointerEvent(x + by.X, y + by.Y, 1f, false, false));
        ui.PointerUp(new UiPointerEvent(x + by.X, y + by.Y, 1f, false, false));
    }

    internal static void Same(RectF want, RectF got, string what)
        => Check.True(Math.Abs(want.MinX - got.MinX) < 0.1f && Math.Abs(want.MinY - got.MinY) < 0.1f,
            $"{what}：应在 {want.MinX:F1},{want.MinY:F1}，实际 {got.MinX:F1},{got.MinY:F1}");
}
