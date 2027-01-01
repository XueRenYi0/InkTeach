// [职责] 四个浮动条各自的大小 / 透明度 / 开关 / 位置（BarSetup）的单测：互不影响、老设置带过来、贴边的条放大后还贴边。
// [测试] --unittest BarSetup

using System.Numerics;
using InkEngine;
using InkUi;

namespace InkTeach;

internal static class UnitTestsBarSetup
{
    private static InkEngine.InkEngine Engine(PageZoomBarPosition pos = PageZoomBarPosition.BottomLeft)
    {
        var e = new InkEngine.InkEngine();
        UnitTestsBarPlace.Screen(e, 1920, 1080);
        e.PageBarPosition = pos;
        e.SetPptModeForTest(true);
        e.PageBarEnabled = e.ZoomBarEnabled = true;
        return e;
    }

    private static float W(RectF r) => r.MaxX - r.MinX;
    private static float H(RectF r) => r.MaxY - r.MinY;

    /// <summary>四个条 × 大小 / 透明度：动一个，其余三个一个像素都不许变。</summary>
    [UnitTest]
    internal static void BarSetup_EachBarChangesAlone()
    {
        foreach (BarKind kind in Enum.GetValues<BarKind>())
        {
            var e = Engine(PageZoomBarPosition.BottomCorners);
            e.AdoptBarsFromUi();
            e.SetBarOnFromUi(BarKind.Side, true, true);
            e.SetBarOnFromUi(BarKind.Side, false, true);
            e.DetachBars();
            var before = e.BarsSnapshot();
            var rects = Rects(e);
            e.SetBarScaleFromUi(kind, 1.5f);
            e.SetBarOpacityFromUi(kind, 0.4f);
            var after = e.BarsSnapshot();
            var now = Rects(e);
            foreach (BarKind k in Enum.GetValues<BarKind>())
            {
                if (k == kind) { Check.Near(1.5f, after.Of(k).Scale); Check.Near(0.4f, after.Of(k).Opacity); continue; }
                Check.True(after.Of(k) == before.Of(k), $"改 {kind} 时 {k} 的大小 / 透明度跟着变了");
                if (k == BarKind.Main) continue;
                UnitTestsBarPlace.Same(rects[(int)k], now[(int)k], $"改 {kind} 时 {k}");
                Check.Near(W(rects[(int)k]), W(now[(int)k]));
            }
            if (kind != BarKind.Main) Check.Near(W(rects[(int)kind]) * 1.5f, W(now[(int)kind]), 0.5f);
        }

        static RectF[] Rects(InkEngine.InkEngine e) => new[] { e.PageEdgeGroupRect(true), e.PptBarRect(), e.DocZoomBarRect() };
    }

    /// <summary>挨着的两条：一条放大 / 转向后盖住另一条，另一条让到旁边、不重叠；手柄拖大也一样。</summary>
    [UnitTest]
    internal static void BarSetup_GrowingBarPushesNeighbourAside()
    {
        foreach (var kind in new[] { BarKind.Page, BarKind.Zoom })
        foreach (bool byGrip in new[] { false, true })
        {
            var e = Engine();
            e.EditBarsForTest(true);
            e.DetachBars();
            if (byGrip)
            {
                var r = kind == BarKind.Page ? e.PptBarRect() : e.DocZoomBarRect();
                var h = e.BarHandle(kind, r);
                e.PptBarPointerDown(h.X, h.Y); e.PptBarPointerMove(h.X + W(r), h.Y - H(r)); e.PptBarPointerUp(h.X + W(r), h.Y - H(r));
            }
            else e.SetBarScaleFromUi(kind, 1.8f);
            Check.True(e.BarsSnapshot().Of(kind).Scale > 1.5f);
            Check.True(!e.PptBarRect().Intersects(e.DocZoomBarRect()), $"{kind} 放大后盖住了旁边那条（手柄 {byGrip}）");
            e.SetBarVerticalFromUi(kind, true);
            Check.True(!e.PptBarRect().Intersects(e.DocZoomBarRect()), $"{kind} 竖过来后盖住了旁边那条");
        }
    }

    /// <summary>各种屏幕 × 大小拉满：条不伸出屏幕、不崩；批注栏在小屏上自己封顶。</summary>
    [UnitTest]
    internal static void BarSetup_AnyScreenAnySize_StaysOnScreen()
    {
        foreach (var (w, h) in new[] { (800, 600), (960, 600), (1024, 768), (1366, 768), (1920, 1080), (1080, 1920), (3840, 2160) })
        foreach (float s in new[] { 0.7f, 1.3f, 2f })
        foreach (bool vertical in new[] { false, true })
        {
            var e = Engine();
            UnitTestsBarPlace.Screen(e, w, h);
            var ui = new FullUi();
            e.SetUi(ui);
            ui.Layout(e.MainLogicalScreen, e.MainUnit);
            ui.SetExpandForTest(1f);
            e.EditBarsForTest(true);
            e.SetBarOnFromUi(BarKind.Side, true, true); e.SetBarOnFromUi(BarKind.Side, false, true);
            foreach (var k in new[] { BarKind.Side, BarKind.Page, BarKind.Zoom })
            {
                e.SetBarVerticalFromUi(k, vertical);
                e.SetBarScaleFromUi(k, s);
            }
            string what = $"{w}×{h}，{s} 倍，竖 {vertical}";
            foreach (var r in new[] { e.PageEdgeGroupRect(true), e.PageEdgeGroupRect(false), e.PptBarRect(), e.DocZoomBarRect() })
                Check.True(r.MinX >= -0.5f && r.MinY >= -0.5f && r.MaxX <= w + 0.5f && r.MaxY <= h + 0.5f, $"{what}：{r.MinX:F0},{r.MinY:F0}-{r.MaxX:F0},{r.MaxY:F0} 出屏");
            for (int i = 0; i < 40; i++) ui.ScaleBarForTest(e.BarsSnapshot().Main.Scale + (s > 1f ? 0.05f : -0.05f));
            var bar = Px(ui.BarRectForTest, e.MainUnit);
            float cap = ui.BarScaleCapForTest;
            if (s > 1f) Check.Near(MathF.Max(1f, cap), e.BarsSnapshot().Main.Scale, 0.051f);
            if (W(bar) <= w - 8f) Check.True(bar.MinX >= -0.5f && bar.MaxX <= w + 0.5f && bar.MaxY <= h + 0.5f, $"{what}：批注栏出屏");
            else Check.True(cap <= 1f, $"{what}：批注栏放大到比屏幕还宽");
        }
    }

    /// <summary>升级：把当时的整体大小、共用透明度抄给四个条；之后再改整体大小，四个条不动。</summary>
    [UnitTest]
    internal static void BarSetup_OldSettingsCarryOver_ThenOverallSizeLetsGo()
    {
        var e = Engine();
        e.UiScale = 1.3f; e.WindowOpacity = 0.7f;
        var page = e.PptBarRect();
        e.AdoptBarsFromUi();
        UnitTestsBarPlace.Same(page, e.PptBarRect(), "升级那一刻看着不变");
        foreach (BarKind k in Enum.GetValues<BarKind>())
        { Check.Near(1.3f, e.BarsSnapshot().Of(k).Scale); Check.Near(0.7f, e.BarsSnapshot().Of(k).Opacity); }
        e.SetUiScaleFromUi(0.8f);
        Check.Near(W(page), W(e.PptBarRect()));
        Check.Near(1.3f, e.MainScale);
        Check.Near(0.8f, e.UiUnit);

        var again = Engine();                                  // 重启：读回来一样；再调一次 Adopt 不许又抄一遍
        foreach (var key in new[] { "side", "page", "zoom", "main" })
        {
            again.SetUiPref($"bars.{key}.scale", e.GetUiPref($"bars.{key}.scale"));
            again.SetUiPref($"bars.{key}.opacity", e.GetUiPref($"bars.{key}.opacity"));
        }
        again.SetUiPref("bars.own", e.GetUiPref("bars.own"));
        again.Bars.Load(again.GetUiPref);
        again.UiScale = 0.8f;
        again.AdoptBarsFromUi();
        Check.Near(1.3f, again.BarsSnapshot().Page.Scale);
        // 全新安装：都是标准大小
        var fresh = Engine();
        fresh.AdoptBarsFromUi();
        fresh.SetUiScaleFromUi(1.3f);
        Check.Near(1f, fresh.BarsSnapshot().Main.Scale);
    }

    /// <summary>焊在一起的翻页＋放大条：谁先被单独动，就原地拆成两条；选回一键摆法又合上。</summary>
    [UnitTest]
    internal static void BarSetup_MergedBarSplitsInPlace()
    {
        foreach (var pos in Enum.GetValues<PageZoomBarPosition>())
        {
            var e = Engine(pos);
            var merged = e.PptBarRect();
            bool vert = e.PptBarVertical;
            bool was = e.PageBarHasInlineZoom;
            e.DetachBars();
            var page = e.PptBarRect(); var zoom = e.DocZoomBarRect();
            Check.True(e.DocZoomBar && !e.PageBarHasInlineZoom, $"{pos}：拆成两条");
            Check.Equal(vert, e.PptBarVertical);
            if (was)
            {
                Check.True(MathF.Abs(page.MinX - merged.MinX) < 24f && MathF.Abs(page.MinY - merged.MinY) < 24f, $"{pos}：翻页条留在原地 {merged.MinX},{merged.MinY} → {page.MinX},{page.MinY}");
                Check.True(vert ? zoom.MinY > page.MaxY : zoom.MinX > page.MaxX, $"{pos}：放大条挨在后面不叠着");
            }
            Check.True(zoom.MaxX <= 1920f && zoom.MaxY <= 1080f && page.MinX >= 0f && page.MinY >= 0f, $"{pos}：都在屏幕里");
            e.LoadBarPositions();
            UnitTestsBarPlace.Same(page, e.PptBarRect(), $"{pos}：重新进放映");
            e.PageBarPosition = pos;
            UnitTestsBarPlace.Same(merged, e.PptBarRect(), $"{pos}：选回这套摆法");
            Check.Equal(was, e.PageBarHasInlineZoom);
        }
    }

    /// <summary>左右侧边条：两个开关互不影响，也不看底部翻页条开没开；PPT、白板都出，桌面不出。</summary>
    [UnitTest]
    internal static void BarSetup_SideBars_LeftRightIndependent()
    {
        foreach (bool pageOn in new[] { true, false })
        foreach (bool left in new[] { true, false })
        foreach (bool right in new[] { true, false })
        {
            var e = Engine();
            e.PageBarEnabled = pageOn;
            e.SetBarOnFromUi(BarKind.Side, true, left);
            e.SetBarOnFromUi(BarKind.Side, false, right);
            var v = e.BarsSnapshot();
            Check.Equal(left, v.LeftOn); Check.Equal(right, v.RightOn);
            Check.Equal(left || right, e.PageEdgeVisible);
            Check.Equal(left, !e.PageEdgeGroupRect(true).IsEmpty);
            Check.Equal(right, !e.PageEdgeGroupRect(false).IsEmpty);
            Check.Equal(pageOn, e.PageBarVisible);
            e.SetPptModeForTest(false);
            Check.True(!e.PageEdgeVisible, "不放映、不开白板时不出");
        }
    }

    /// <summary>鼠标摆条：角上圆点拖大拖小、滚轮、按住侧边条挪；贴着屏幕边的那个角不动。</summary>
    [UnitTest]
    internal static void BarSetup_MouseResizeAndMove()
    {
        var e = Engine(PageZoomBarPosition.BottomCorners);
        e.SetBarOnFromUi(BarKind.Side, true, true);
        e.SetBarOnFromUi(BarKind.Side, false, true);
        e.EditBarsForTest(true);
        foreach (var (kind, left) in InkEngine.InkEngine.EditableBars)
        {
            var r = e.EditableBarRect(kind, left);
            var h = e.BarHandle(kind, r);
            var corner = BarGrip.FixedCorner(r, h);
            float s0 = e.BarsSnapshot().Of(kind).Scale;
            Drag(h, h + (h - corner) * 0.4f);
            var big = e.EditableBarRect(kind, left);
            Check.Near(s0 * 1.4f, e.BarsSnapshot().Of(kind).Scale, 0.03f);
            Check.True(Touches(big, corner), $"{kind}：贴边的角不动");
            Check.True(e.BarWheel((big.MinX + big.MaxX) * 0.5f, (big.MinY + big.MaxY) * 0.5f, -120), "条上滚轮归条");
            Check.True(W(e.EditableBarRect(kind, left)) < W(big), $"{kind}：往下滚变小");
            e.BarWheel((big.MinX + big.MaxX) * 0.5f, (big.MinY + big.MaxY) * 0.5f, 120);
            UnitTestsBarPlace.Same(big, e.EditableBarRect(kind, left), $"{kind}：滚小再滚大回到原处");
            e.ResetBarFromUi(kind);
            Check.Near(1f, e.BarsSnapshot().Of(kind).Scale);
        }
        Check.True(!e.BarWheel(960f, 300f, -120), "不在条上的滚轮还给界面");

        var side = e.EditableBarRect(BarKind.Side, true);
        var other = e.EditableBarRect(BarKind.Side, false);
        Drag(new Vector2(side.MinX + 20f, side.MinY + 20f), new Vector2(300f, 5000f));
        var moved = e.EditableBarRect(BarKind.Side, true);
        Check.Near(1080f, moved.MaxY); Check.Near(280f, moved.MinX);
        UnitTestsBarPlace.Same(other, e.EditableBarRect(BarKind.Side, false), "挪左边那条，右边不动");

        // 翻页条、放大条能一直拖到屏幕最底边
        foreach (bool zoom in new[] { false, true })
        {
            var r = zoom ? e.DocZoomBarRect() : e.PptBarRect();
            Drag(new Vector2((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f), new Vector2(900f + (zoom ? 400f : 0f), 3000f));
            Check.Near(1080f, (zoom ? e.DocZoomBarRect() : e.PptBarRect()).MaxY);
        }
        e.EditBarsForTest(false);
        Check.True(!e.BarWheel(moved.MinX + 5f, moved.MinY + 5f, -120), "上课时滚轮不改大小");

        void Drag(Vector2 from, Vector2 to)
        {
            Check.True(e.PptBarPointerDown(from.X, from.Y), $"按得到 {from}");
            e.PptBarPointerMove((from.X + to.X) * 0.5f, (from.Y + to.Y) * 0.5f);
            e.PptBarPointerMove(to.X, to.Y);
            e.PptBarPointerUp(to.X, to.Y);
        }
        static bool Touches(RectF r, Vector2 c)
            => (MathF.Abs(r.MinX - c.X) < 1f || MathF.Abs(r.MaxX - c.X) < 1f) && (MathF.Abs(r.MinY - c.Y) < 1f || MathF.Abs(r.MaxY - c.Y) < 1f);
    }

    /// <summary>还焊着时按住放大那一半拖：只挪放大条，翻页条留在原地。</summary>
    [UnitTest]
    internal static void BarSetup_DragHalfOfMergedBar()
    {
        foreach (bool zoomHalf in new[] { false, true })
        {
            var e = Engine();
            e.EditBarsForTest(true);
            var bar = e.PptBarRect();
            var cell = zoomHalf ? PptBar.MergedZoomPctCell(bar, 1f, false) : PptBar.MergedPageCell(bar, 1f, false);
            float x = (cell.MinX + cell.MaxX) * 0.5f, y = (cell.MinY + cell.MaxY) * 0.5f;
            e.PptBarPointerDown(x, y); e.PptBarPointerMove(x + 200f, y - 300f); e.PptBarPointerUp(x + 200f, y - 300f);
            var page = e.PptBarRect(); var zoom = e.DocZoomBarRect();
            Check.True(e.DocZoomBar);
            Check.Equal(zoomHalf, page.MinY > 900f); Check.Equal(!zoomHalf, zoom.MinY > 900f);
        }
    }

    internal static (InkEngine.InkEngine Engine, FullUi Ui) WithUi(float overall = 1f)
    {
        var e = Engine();
        e._virtualW = 1920; e._virtualH = 1080;
        e.UiScale = overall;
        var ui = new FullUi();
        e.SetUi(ui);
        ui.Layout(e.MainLogicalScreen, e.MainUnit);
        ui.SetExpandForTest(1f);
        return (e, ui);
    }

    private static RectF Px(RectF r, float k) => new() { MinX = r.MinX * k, MinY = r.MinY * k, MaxX = r.MaxX * k, MaxY = r.MaxY * k };

    /// <summary>批注栏大小和「整体大小」互不影响：改一个，另一个在屏幕上一个像素都不动，面板照样点得准。</summary>
    [UnitTest]
    internal static void BarSetup_MainBarAndMorePanelScaleSeparately()
    {
        foreach (float overall in new[] { 0.8f, 1f, 1.5f })
        foreach (float main in new[] { 0.7f, 1f, 1.6f })
        {
            var (e, ui) = WithUi();
            ui.OpenMoreForTest();
            var panel0 = Panel(e, ui); var bar0 = Px(ui.BarRectForTest, e.MainUnit);
            e.SetBarScaleFromUi(BarKind.Main, main);
            ui.Layout(e.MainLogicalScreen, e.MainUnit);
            Near(panel0, Panel(e, ui), $"批注栏 {main}：更多面板不动");
            Check.Near(W(bar0) * main, W(Px(ui.BarRectForTest, e.MainUnit)), 1f);
            var bar1 = Px(ui.BarRectForTest, e.MainUnit);
            e.SetUiScaleFromUi(overall);
            ui.Layout(e.MainLogicalScreen, e.MainUnit);
            Near(bar1, Px(ui.BarRectForTest, e.MainUnit), $"整体 {overall}：批注栏不动");

            // 面板画在哪、点就中在哪：✕ 的物理位置按下去，面板真的关
            ui.OpenMoreForTest();
            var close = Px(ui.MoreCloseRectForTest, e.UiUnit);
            Check.True(close.MaxX <= 1920f && close.MinY >= 0f, "✕ 在屏幕里");
            var at = new UiPointerEvent((close.MinX + close.MaxX) * 0.5f / e.MainUnit, (close.MinY + close.MaxY) * 0.5f / e.MainUnit, 1f, false, false);
            Check.True(ui.MoreOpenForTest);
            ui.PointerDown(at); ui.PointerUp(at);
            Check.True(!ui.MoreOpenForTest, $"批注栏 {main}、整体 {overall}：✕ 点得中");
        }

        static RectF Panel(InkEngine.InkEngine e, FullUi ui) => Px(ui.MoreRectForTest, e.UiUnit);
        static void Near(RectF a, RectF b, string what)
            => Check.True(MathF.Abs(a.MinX - b.MinX) < 1f && MathF.Abs(a.MinY - b.MinY) < 1f
                          && MathF.Abs(a.MaxX - b.MaxX) < 1f && MathF.Abs(a.MaxY - b.MaxY) < 1f,
                          $"{what}：{a.MinX:F0},{a.MinY:F0}-{a.MaxX:F0},{a.MaxY:F0} → {b.MinX:F0},{b.MinY:F0}-{b.MaxX:F0},{b.MaxY:F0}");
    }

    /// <summary>老师定好的批注栏位置：改大小、重开 PPT、重启都留着；贴底的放大后还贴底。</summary>
    [UnitTest]
    internal static void BarSetup_MainBarKeepsPlaceWhenResized()
    {
        MainBarKeepsPlace(tail: true);
        MainBarKeepsPlace(tail: false);      // 有没有「结束放映」尾按钮，都要回得到原处
    }

    private static void MainBarKeepsPlace(bool tail)
    {
        var (e, ui) = WithUi();
        if (!tail) { e.SetPptModeForTest(false); ui.OnStateChanged(e.Host.State); }
        ui.FreeDragForTest = true;
        UnitTestsBarPlace.DragBar(ui, new Vector2(120f, 600f));      // 拖到最底边
        var dropped = Px(ui.BarRectForTest, e.MainUnit);
        float gap = 1080f - Px(ui.BarRectForTest, e.MainUnit).MaxY;
        foreach (float s in new[] { 1.5f, 0.7f, 1.8f, 1f })
        {
            ui.ScaleBarForTest(s);
            var r = Px(ui.BarRectForTest, e.MainUnit);
            Check.Near(s, e.MainScale);
            Check.True(MathF.Abs(1080f - r.MaxY - gap * s) < 0.6f, $"{s} 倍：还贴着底（离底 {1080f - r.MaxY:F1}）");
            Check.True(r.MinX >= 0f && r.MaxX <= 1920f, $"{s} 倍：没伸出屏幕");
        }
        var placed = Px(ui.BarRectForTest, e.MainUnit);
        UnitTestsBarPlace.Same(dropped, placed, "大大小小调一圈回到 1 倍，还在原处");
        var again = new FullUi();                                   // 重启
        e.SetUi(again);
        again.Layout(e.MainLogicalScreen, e.MainUnit);
        again.SetExpandForTest(1f);
        UnitTestsBarPlace.Same(placed, Px(again.BarRectForTest, e.MainUnit), "改过大小再重启");
    }

    /// <summary>批注栏关掉：PPT 里翻页条照用，托盘一点就回来，再点又收；重启还记得。</summary>
    [UnitTest]
    internal static void BarSetup_MainBarOff_TrayBringsItBack()
    {
        var (e, ui) = WithUi();
        Check.True(ui.Visible && !e.WantTray);
        e.SetBarOnFromUi(BarKind.Main, false, false);
        Check.True(!ui.Visible && e.WantTray && e.MainBarHidden && !e.BarSuppressedNow, "藏栏、留托盘、快捷键不停");
        Check.True(e.PassThrough, "鼠标还给下面的软件");
        Check.True(e.PageBarVisible, "翻页条照用");
        e.ToggleBarFromTray();
        Check.True(ui.Visible, "托盘叫回来");
        e.ToggleBarFromTray();
        Check.True(!ui.Visible, "再点收起");
        e.Bars.Load(e.GetUiPref);
        Check.True(e.Bars.MainOff, "重启还记得");
        e.SetBarOnFromUi(BarKind.Main, false, true);
        Check.True(ui.Visible && !e.WantTray);
    }
}
