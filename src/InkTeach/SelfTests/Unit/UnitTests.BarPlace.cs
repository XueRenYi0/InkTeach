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

    internal static void Screen(InkEngine.InkEngine e, int w, int h) { e._virtualW = w; e._virtualH = h; }

    internal static FullUi Attach(ProfileTest.ProfileTestHost host)
    {
        var ui = new FullUi();
        ui.Attach(host);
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
