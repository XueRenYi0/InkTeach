// [职责] 工具条放在屏幕任何一边，图形 / 收藏面板都要看得见内容、不压工具条、不出屏。
// [测试] --unittest BarClearance

using InkEngine;
using Vortice.Direct2D1;

namespace InkTeach;

internal static class UnitTestsBarClearance
{
    /// <summary>只报一条工具条矩形的假界面。</summary>
    private sealed class BarOnlyUi : IOverlayUi
    {
        public RectF Bar = RectF.Empty;
        public string Name => "自检：只有工具条";
        public bool Visible => true;
        public bool IsAnimating => false;
        public void Attach(IUiHost host) { }
        public RectF Layout(RectF screen, float dpiScale) => Bar;
        public RectF QueryBounds() => Bar;
        public void Render(ID2D1DeviceContext ctx, UiTheme theme) { }
        public bool PointerDown(in UiPointerEvent e) => false;
        public bool PointerMove(in UiPointerEvent e) => false;
        public void PointerLeave() { }
        public bool PointerUp(in UiPointerEvent e) => false;
        public void OnStateChanged(in UiState state) { }
    }

    private static RectF R(float x0, float y0, float x1, float y1)
        => new() { MinX = x0, MinY = y0, MaxX = x1, MaxY = y1 };

    private static (InkEngine.InkEngine E, BarOnlyUi Ui) Engine(int w, int h, float uiScale = 1f)
    {
        var e = new InkEngine.InkEngine { UiScale = uiScale };
        e._virtualW = w; e._virtualH = h;
        var ui = new BarOnlyUi();
        e.SetUi(ui);
        return (e, ui);
    }

    /// <summary>每一边、贴边 / 居中 / 收成小球的工具条（界面逻辑坐标，屏幕 W×H）。</summary>
    private static (string Name, RectF Bar, BarEdge Edge)[] Bars(float W, float H)
    {
        float L = MathF.Min(780f, H - 40f);             // 竖条：14 格再加退出键，矮屏上几乎顶天立地
        return new[]
        {
            ("底部横条", R(W * 0.5f - 390f, H - 66f, W * 0.5f + 390f, H - 6f), BarEdge.Bottom),
            ("顶部横条", R(W * 0.5f - 390f, 6f, W * 0.5f + 390f, 66f), BarEdge.Top),
            ("右侧竖条", R(W - 66f, (H - L) * 0.5f, W - 6f, (H + L) * 0.5f), BarEdge.Right),
            ("左侧竖条", R(6f, (H - L) * 0.5f, 66f, (H + L) * 0.5f), BarEdge.Left),
            ("右侧竖条贴顶", R(W - 66f, 6f, W - 6f, 6f + L), BarEdge.Right),
            ("右侧短竖条", R(W - 66f, H * 0.5f - 140f, W - 6f, H * 0.5f + 140f), BarEdge.Right),
            ("右上角小球", R(W - 62f, 20f, W - 6f, 76f), BarEdge.Right),
            ("左边小球", R(6f, H * 0.5f, 62f, H * 0.5f + 56f), BarEdge.Left),
            ("底边小球", R(W * 0.35f, H - 62f, W * 0.35f + 56f, H - 6f), BarEdge.Bottom),
        };
    }

    [UnitTest]
    internal static void BarClearance_EdgeAndFreeArea_PerSideAndSecondMonitor()
    {
        foreach (var (w, h) in new[] { (1920f, 1080f), (1280f, 720f), (1024f, 768f) })
            foreach (var (name, bar, edge) in Bars(w, h))
            {
                var screen = R(0f, 0f, w, h);
                Check.Equal(edge, BarClearance.EdgeOf(screen, bar), name);
                var free = BarClearance.Free(screen, screen, bar, w * 0.5f, 8f, 12f);
                Check.True(!free.Intersects(bar), $"{name} {w}×{h}：剩下的地方还压着工具条");
                Check.True((free.MaxX - free.MinX) * (free.MaxY - free.MinY) > w * h * 0.8f,
                           $"{name} {w}×{h}：只剩 {free.MaxX - free.MinX:F0}×{free.MaxY - free.MinY:F0}");
            }

        // 两块屏并排，竖条贴在左屏的右边：左屏的面板让开它，右屏的面板不该被拽回来
        var desk = R(0f, 0f, 3840f, 1080f); var left = R(0f, 0f, 1920f, 1080f);
        var mid = R(1854f, 150f, 1914f, 930f);
        Check.Near(1842f, BarClearance.Free(desk, left, mid, 900f, 8f, 12f).MaxX);
        var other = BarClearance.Free(desk, left, mid, 2800f, 8f, 12f);
        Check.True(other.MinX > 1920f && other.MaxX > 3800f, $"右屏 {other.MinX:F0}..{other.MaxX:F0}");
        Check.Equal(BarEdge.None, BarClearance.EdgeOf(left, RectF.Empty));
    }

    /// <summary>2027-01-02 学校反馈：工具条放右侧，点「常用图形」只剩页签，图形一个都看不见。</summary>
    [UnitTest]
    internal static void BarClearance_LibraryPanel_ShowsCellsWhereverBarIs()
    {
        foreach (var (w, h) in new[] { (1920, 1080), (1366, 768), (1280, 720) })
            foreach (float scale in new[] { 0.8f, 1f, 1.3f })
                for (int b = 0; b < Bars(1f, 1f).Length; b++)
                    foreach (bool vertical in new[] { false, true })
                    {
                        var (e, ui) = Engine(w, h, scale);
                        var (name, bar, _) = Bars(w / scale, h / scale)[b];
                        ui.Bar = bar;
                        if (vertical) e.SetUiPref("libMode", "v");
                        e.SetUiPref("libVer", "3");
                        foreach (var tab in new[] { LibraryTab.Shapes, LibraryTab.Favorites })
                        {
                            e.OpenLibraryPanel(tab);
                            foreach (string cat in new[] { "all", "common", "curve", "solid" })
                            {
                                if (tab == LibraryTab.Shapes) e.SetShapeCategory(cat);
                                string what = $"{w}×{h} 界面 {scale:F1} {name} {(vertical ? "竖排" : "横排")} {tab}/{cat}";
                                Usable(e, bar, what, h / scale > 700f && tab == LibraryTab.Shapes ? 5 : 2);
                            }
                            e.LibraryMenu = 4;
                            var menu = e.LibraryMenuRect();
                            Check.True(!menu.Intersects(Scaled(bar, scale)) && menu.MinY >= 0f && menu.MaxY <= h
                                       && menu.MinX >= 0f && menu.MaxX <= w, $"{w}×{h} {scale} {name}：☰ 菜单出界");
                            e.LibraryMenu = 0;
                        }
                    }
    }

    [UnitTest]
    internal static void BarClearance_LibraryPanel_SqueezeIsNotRemembered()
    {
        // 老师定的大小，工具条挪一圈再回来必须原样
        var (e, ui) = Engine(1920, 1080);
        var bars = Bars(1920f, 1080f);
        ui.Bar = bars[0].Bar;
        e.OpenLibraryPanel(LibraryTab.Shapes);
        var before = e.LibraryPanelRectNow();
        ui.Bar = R(570f, 250f, 1350f, 500f);                // 一大块停在中间：上下左右都放不下整个面板
        var small = e.LibraryPanelRectNow();
        Check.True(small.MaxY - small.MinY <= before.MaxY - before.MinY);
        e.CloseLibraryPanel(); e.OpenLibraryPanel(LibraryTab.Shapes);
        foreach (var (name, bar, _) in bars)
        {
            ui.Bar = bar;
            SameSize(before, e.LibraryPanelRectNow(), name);
        }

        // 换到矮屏再换回来
        e._virtualW = 800; e._virtualH = 420; ui.Bar = R(20f, 354f, 780f, 414f);
        Check.True(e.LibraryPanelRectNow().MaxY <= 354f, "矮屏上不许压到工具条");
        e.SetLibraryTab(LibraryTab.Favorites); e.SetLibraryTab(LibraryTab.Shapes);
        e._virtualW = 1920; e._virtualH = 1080; ui.Bar = bars[0].Bar;
        SameSize(before, e.LibraryPanelRectNow(), "矮屏换回来");

        // 11.4.7 及以前已经被压扁并存盘的（只剩页签 72、后来露一行 146）：打开就恢复默认高度
        foreach (string bad in new[] { "72.0", "146.0" })
        {
            var (old, oldUi) = Engine(1920, 1080);
            oldUi.Bar = bars[0].Bar;
            old.SetUiPref("libVer", "3");
            old.SetUiPref("libRect", $"672.0,8.0,576.0,{bad}");
            old.SetUiPref("libHShapes", bad); old.SetUiPref("libHFav", bad);
            old.OpenLibraryPanel(LibraryTab.Shapes);
            Usable(old, oldUi.Bar, $"存过 {bad}", 5);
            old.SetLibraryTab(LibraryTab.Favorites);
            Usable(old, oldUi.Bar, $"存过 {bad}（收藏）", 2);
        }
        // 老师自己拖到最矮的不动它
        var (mine, mineUi) = Engine(1920, 1080);
        mineUi.Bar = bars[2].Bar;
        mine.SetUiPref("libVer", "3"); mine.SetUiPref("libRect", "600.0,200.0,576.0,208.0");
        mine.SetUiPref("libHShapes", "208.0");
        mine.OpenLibraryPanel(LibraryTab.Shapes);
        Check.Equal(2, mine.LibraryPanelInfoNow().Rows);
    }

    [UnitTest]
    internal static void BarClearance_LibraryPanel_DragStaysClearOfBar()
    {
        foreach (var (name, bar, _) in Bars(1920f, 1080f))
        {
            var (e, ui) = Engine(1920, 1080);
            ui.Bar = bar;
            e.OpenLibraryPanel(LibraryTab.Shapes);
            var size = e.LibraryPanelRectNow();
            // 按住页签下面的空白，往四个角拖到底：到边就停，大小不变，不压工具条
            foreach (var (dx, dy) in new[] { (3000f, 3000f), (-3000f, 3000f), (-3000f, -3000f), (3000f, -3000f), (-700f, 300f) })
            {
                var p = e.LibraryPanelRectNow();
                float x = p.MinX + 5f, y = p.MinY + 50f;
                e.LibraryPointerDown(x, y, Native.PT_PEN, 7);
                e.LibraryPanelDragMove(x + dx * 0.5f, y + dy * 0.5f);
                Check.True(!e.LibraryPanelRectNow().Intersects(bar), $"{name}：拖动中压到工具条");
                e.LibraryPanelDragMove(x + dx, y + dy);
                e.LibraryPanelDragEnd();
                SameSize(size, e.LibraryPanelRectNow(), $"{name} 拖 {dx},{dy}");
                Usable(e, bar, $"{name} 拖 {dx},{dy}", 5);
            }
            // 拖右下角放到最大，再缩到最小
            foreach (float d in new[] { 3000f, -3000f })
            {
                var grip = LibraryLayout.ResizeRect(e.LibraryPanelRectNow(), e.UiUnit);
                float x = (grip.MinX + grip.MaxX) * 0.5f, y = (grip.MinY + grip.MaxY) * 0.5f;
                e.LibraryPointerDown(x, y, Native.PT_PEN, 8);
                e.LibraryPanelDragMove(x + d, y + d);
                e.LibraryPanelDragEnd();
                var p = e.LibraryPanelRectNow();
                Check.True(d > 0f ? p.MaxY - p.MinY > size.MaxY - size.MinY : p.MaxY - p.MinY < 220f,
                           $"{name} 缩放 {d}：高 {p.MaxY - p.MinY:F0}");
                Usable(e, bar, $"{name} 缩放 {d}", 2);
            }
        }
    }

    /// <summary>选中操作条、颜色面板：工具条竖在两侧时只让宽度，不许被赶到屏幕顶上。</summary>
    [UnitTest]
    internal static void BarClearance_SelectionFurniture_StaysNearSelection()
    {
        var (e, ui) = Engine(1920, 1080);
        foreach (var (name, bar, edge) in Bars(1920f, 1080f))
        {
            ui.Bar = bar;
            var vp = e.FurnitureViewport;
            Check.True(!vp.Intersects(bar), $"{name}：操作条会钻到工具条底下");
            Check.True(vp.MaxY - vp.MinY > 900f, $"{name}：只剩 {vp.MaxY - vp.MinY:F0} 高");
            if (edge is BarEdge.Left or BarEdge.Right) Check.Near(1080f, vp.MaxY - vp.MinY);
            var sel = R(800f, 400f, 1000f, 500f);
            var opBar = SelectionHandles.BarRect(sel, e.UiUnit, vp);
            Check.True(opBar.MinY > sel.MaxY && opBar.MinY < sel.MaxY + 60f, $"{name}：操作条跑到了 y={opBar.MinY:F0}");
        }
    }

    private static RectF Scaled(in RectF r, float k) => R(r.MinX * k, r.MinY * k, r.MaxX * k, r.MaxY * k);

    private static void SameSize(in RectF want, in RectF got, string what)
        => Check.True(Math.Abs(want.MaxX - want.MinX - got.MaxX + got.MinX) < 0.6f
                      && Math.Abs(want.MaxY - want.MinY - got.MaxY + got.MinY) < 0.6f,
            $"{what}：应是 {want.MaxX - want.MinX:F0}×{want.MaxY - want.MinY:F0}，实际 {got.MaxX - got.MinX:F0}×{got.MaxY - got.MinY:F0}");

    private static void Usable(InkEngine.InkEngine e, in RectF bar, string what, int rows)
    {
        var m = e.LibraryPanelInfoNow();
        var p = m.Panel;
        Check.True(!p.Intersects(Scaled(bar, e.UiScale)), $"{what}：压到工具条");
        Check.True(p.MinX >= 0f && p.MinY >= 0f && p.MaxX <= e._virtualW && p.MaxY <= e._virtualH, $"{what}：出屏");
        int whole = (int)MathF.Floor((m.Grid.MaxY - m.Grid.MinY + m.RowGap) / (m.CellH + m.RowGap) + 0.01f);
        Check.True(whole >= rows, $"{what}：只露得出 {whole} 行（面板高 {p.MaxY - p.MinY:F0}）");
        var last = LibraryLayout.CellRect(m, rows * m.Cols - 1);
        Check.True(last.MaxY <= p.MaxY && last.MaxX <= p.MaxX, $"{what}：第 {rows} 行画到面板外面");
        var thumb = LibraryLayout.ScrollThumb(m, 9999, 0f);
        Check.True(!thumb.IsEmpty && thumb.MaxY <= p.MaxY, $"{what}：滚动条伸出面板");
    }
}
