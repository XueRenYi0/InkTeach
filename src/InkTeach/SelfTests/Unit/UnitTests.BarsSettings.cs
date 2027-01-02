// [职责] 设置 →「工具栏 → 浮动条布局」单测：四张卡一一对应、每个控件只动自己那条、重复的老选项真的撤掉了；外加条上数字的字号收缩。
// [测试] --unittest BarsSettings / --unittest BarText

using InkEngine;
using InkUi;

namespace InkTeach;

internal static class UnitTestsBarsSettings
{
    /// <summary>宽窄两种面板：控件都在自己卡里、互不重叠、命中码对得上，四张卡上下对齐。</summary>
    [UnitTest]
    internal static void BarsSettings_Geometry_FourCardsOneToOne()
    {
        foreach (float width in new[] { 336f, 443f, 444f, 480f, 752f })
        {
            var g = BarsSettingsLayout.Compute(100f, width, 50f);
            Check.True(!g.LockLabel.IsEmpty && !g.LockSwitch.IsEmpty && !g.Hint.IsEmpty, $"{width}：顶部锁定开关几何");
            Check.True(!Overlaps(g.LockSwitch, g.LockLabel), $"{width}：LockSwitch 压到 LockLabel");
            Check.True(!Overlaps(g.LockSwitch, g.Hint), $"{width}：LockSwitch 压到 Hint");
            Check.True(g.LockLabel.MaxY <= g.Hint.MinY + 0.01f, $"{width}：LockLabel 压到 Hint");
            Check.True(g.Hint.MaxY <= g.Cards[(int)BarsSettingsLayout.Order[0]].Card.MinY + 0.01f, $"{width}：Hint 压到卡片");
            Check.True(BarsSettingsLayout.LockHitAt(g, (g.LockSwitch.MinX + g.LockSwitch.MaxX) * 0.5f,
                (g.LockSwitch.MinY + g.LockSwitch.MaxY) * 0.5f), $"{width}：锁定开关可命中");
            foreach (var kind in BarsSettingsLayout.Order)
                Check.True(!Overlaps(g.LockSwitch, g.Cards[(int)kind].Card), $"{width}：LockSwitch 压到 {kind} 卡片");
            float last = g.Hint.MaxY;
            foreach (var kind in BarsSettingsLayout.Order)
            {
                var c = g.Cards[(int)kind];
                Check.True(c.Card.MinY >= last - 0.01f, $"{width}：{kind} 压到上一张");
                last = c.Card.MaxY;
                var all = new List<UiRect> { c.Title, c.ScaleLabel, c.ScaleValue, c.OpacityLabel, c.OpacityValue };
                if (!c.Note.IsEmpty) all.Add(c.Note);
                all.AddRange(c.SwitchLabels.Where(r => !r.IsEmpty));
                for (int p = 0; p < BarsSettingsLayout.CodesPerBar; p++)
                {
                    var r = c.Parts[p];
                    bool has = (BarPart)p switch
                    {
                        BarPart.Switch2 => kind == BarKind.Side,
                        BarPart.Horizontal or BarPart.Vertical => kind != BarKind.Side,
                        _ => true,
                    };
                    Check.Equal(has, !r.IsEmpty, $"{kind} 的 {(BarPart)p}");
                    if (!has) continue;
                    all.Add(r);
                    Check.Equal((int)kind * BarsSettingsLayout.CodesPerBar + p,
                        BarsSettingsLayout.HitAt(g, (r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f));
                    Check.True(r.Width >= 26f && r.Height >= 23.9f, $"{kind} 的 {(BarPart)p} 太小不好点");
                }
                for (int i = 0; i < all.Count; i++)
                {
                    var a = all[i];
                    Check.True(a.MinX >= c.Card.MinX && a.MaxX <= c.Card.MaxX && a.MinY >= c.Card.MinY && a.MaxY <= c.Card.MaxY,
                        $"{width}：{kind} 第 {i} 个控件出了卡片");
                    for (int j = i + 1; j < all.Count; j++)
                        Check.True(a.MaxX <= all[j].MinX + 0.01f || all[j].MaxX <= a.MinX + 0.01f
                                   || a.MaxY <= all[j].MinY + 0.01f || all[j].MaxY <= a.MinY + 0.01f, $"{width}：{kind} 控件 {i}/{j} 重叠");
                }
                var first = g.Cards[(int)BarsSettingsLayout.Order[0]];
                Check.Near(first[BarPart.Bigger].MinX, c[BarPart.Bigger].MinX);
                Check.Near(first[BarPart.Reset].MinX, c[BarPart.Reset].MinX);
            }
        }

        static bool Overlaps(UiRect a, UiRect b)
            => a.MaxX > b.MinX + 0.01f && b.MaxX > a.MinX + 0.01f
               && a.MaxY > b.MinY + 0.01f && b.MaxY > a.MinY + 0.01f;
    }

    /// <summary>真引擎 + 真界面：逐个点四张卡上的每个控件，只有那一条变，别的条一项都不变。</summary>
    [UnitTest]
    internal static void BarsSettings_EveryControlMovesOnlyItsOwnBar()
    {
        foreach (var kind in BarsSettingsLayout.Order)
        foreach (BarPart part in Enum.GetValues<BarPart>())
        {
            var (e, ui) = UnitTestsBarSetup.WithUi();
            Open(ui);
            if (ui.BarPartRectForTest(kind, part).IsEmpty) continue;
            e.SetBarScaleFromUi(BarKind.Page, 1f);                       // 先拆开：下面只看这一下点击改了什么
            e.SetBarOpacityFromUi(kind, 0.5f);
            if (part == BarPart.Horizontal) Click(e, ui, kind, BarPart.Vertical);
            if (part == BarPart.Reset) e.SetBarScaleFromUi(kind, 1.4f);
            var a = e.BarsSnapshot(); bool page = e.PageBarEnabled, zoom = e.ZoomBarEnabled, mainV = ui.MainBarVerticalForTest;
            Click(e, ui, kind, part);
            var b = e.BarsSnapshot();
            Check.Equal(a.LockedInClass, b.LockedInClass, $"点 {kind} 的 {part}，锁定开关也跟着变了");
            foreach (var k in BarsSettingsLayout.Order)
                if (k != kind) Check.True(a.Of(k) == b.Of(k), $"点 {kind} 的 {part}，{k} 也变了");
            string what = $"{kind} 的 {part}";
            float ds = b.Of(kind).Scale - a.Of(kind).Scale, dO = b.Of(kind).Opacity - a.Of(kind).Opacity;
            switch (part)
            {
                case BarPart.Switch or BarPart.Switch2:
                    Check.Equal(kind == BarKind.Side && part == BarPart.Switch, a.LeftOn != b.LeftOn, what);
                    Check.Equal(kind == BarKind.Side && part == BarPart.Switch2, a.RightOn != b.RightOn, what);
                    Check.Equal(kind == BarKind.Main, a.MainOn != b.MainOn, what);
                    Check.Equal(kind == BarKind.Page, page != e.PageBarEnabled, what);
                    Check.Equal(kind == BarKind.Zoom, zoom != e.ZoomBarEnabled, what);
                    Check.True(ui.MoreOpenForTest && ui.Visible, $"{what}：设置页还开着");
                    Click(e, ui, kind, part);
                    Check.True(e.BarsSnapshot() == a && page == e.PageBarEnabled && zoom == e.ZoomBarEnabled, $"{what}：再点一下回来");
                    break;
                case BarPart.Smaller or BarPart.Bigger:
                    Check.Near(part == BarPart.Bigger ? 0.05f : -0.05f, ds, 0.001f); Check.Near(0f, dO, 0.001f); break;
                case BarPart.Fainter or BarPart.Solider:
                    Check.Near(part == BarPart.Solider ? 0.05f : -0.05f, dO, 0.001f); Check.Near(0f, ds, 0.001f); break;
                case BarPart.Horizontal or BarPart.Vertical:
                    Check.Equal(kind == BarKind.Page, a.PageVertical != b.PageVertical, what);
                    Check.Equal(kind == BarKind.Zoom, a.ZoomVertical != b.ZoomVertical, what);
                    Check.Equal(kind == BarKind.Main, mainV != ui.MainBarVerticalForTest, what); break;
                case BarPart.Reset:
                    Check.Near(1f, b.Of(kind).Scale); Check.Near(1f, b.Of(kind).Opacity); break;
            }
        }
    }

    /// <summary>「上课时锁定条位置」：默认关；点开关 / 回车可切换，状态进快照、bars.lock 正确持久化。</summary>
    [UnitTest]
    internal static void BarsSettings_LockSwitch_TogglesAndPersists()
    {
        var (e, ui) = UnitTestsBarSetup.WithUi();
        Open(ui);
        Check.True(!e.BarsSnapshot().LockedInClass, "默认不锁定");
        Check.True(e.GetUiPref("bars.lock") == null, "默认不写盘");
        ui.Layout(e.MainLogicalScreen, e.MainUnit);
        var sw = ui.BarLockSwitchRectForTest;
        var label = ui.BarLockLabelRectForTest;
        float k = e.UiUnit / e.MainUnit;
        float sx = (sw.MinX + sw.MaxX) * 0.5f * k, sy = (sw.MinY + sw.MaxY) * 0.5f * k;
        Check.Equal(ui.MoreHitBarsLockForTest, ui.MoreHitAtForTest(sx, sy), "开关中心命中锁定码");
        Check.Equal("settings.bars.lock", ui.MoreHitTargetAtForTest(sx, sy).ActionId, "稳定命中动作 ID");
        Check.True(ui.HasUiActionForTest("settings.bars.lock"), "动作表有锁定开关");

        ClickLock(ui, e, sw);
        Check.True(e.BarsSnapshot().LockedInClass, "点开关 → 锁定");
        Check.True(e.Host.State.Bars.LockedInClass, "界面快照读到锁定");
        Check.Equal("1", e.GetUiPref("bars.lock"));
        var again = new InkEngine.InkEngine();
        again.SetUiPref("bars.lock", e.GetUiPref("bars.lock"));
        again.Bars.Load(again.GetUiPref);
        Check.True(again.Bars.LockedInClass, "重启后仍记得锁定");

        ui.OpenBarsTabForTest();
        bool found = false;
        for (int i = 0; i < 200 && !found; i++)
        {
            ui.HandleUiKey(0x09 /*Tab*/, false, false, false, false);
            found = ui.FocusedSettingForTest == "settings.bars.lock";
        }
        Check.True(found, $"键盘焦点能到锁定开关（当前 {ui.FocusedSettingForTest}）");
        ui.HandleUiKey(0x0D /*Enter*/, false, false, false, false);
        Check.True(!e.BarsSnapshot().LockedInClass, "回车切回关");
        Check.True(e.GetUiPref("bars.lock") == null, "关掉不写盘");

        ClickLock(ui, e, sw);
        Check.True(e.BarsSnapshot().LockedInClass, "再点开关又锁定");
        ClickLock(ui, e, label);
        Check.True(!e.BarsSnapshot().LockedInClass, "点文字同样能切换");
    }

    /// <summary>条只在「工具栏 → 浮动条布局」子页签进入摆条预览；重复的老选项（九宫格位置、主栏方向 / 默认位置、共用透明度）不再出现。</summary>
    [UnitTest]
    internal static void BarsSettings_EditOnlyHere_DuplicatesGone()
    {
        var (e, ui) = UnitTestsBarSetup.WithUi();
        ui.OpenSettingsPageForTest();
        for (int c = 0; c < ui.SettingsCategoryCountForTest; c++)
        {
            ui.SettingsSetCategoryForTest(c);
            Check.True(!e.BarLayout.PreviewActive, $"第 {c} 页默认不摆条");
        }
        ui.OpenBarsTabForTest();
        Check.True(e.BarLayout.PreviewActive, "切到「工具栏 → 浮动条布局」开启摆条预览");
        ui.SettingsSetCategoryForTest(1);
        Check.True(!e.BarLayout.PreviewActive, "切到别的分类立刻收起预览");
        ui.OpenBarsTabForTest();
        Check.True(e.BarLayout.PreviewActive, "再回浮动条布局又开启预览");
        ui.SettingsSetCategoryForTest(0);
        Check.True(!e.BarLayout.PreviewActive, "切回工具栏默认按钮配置也收起预览");
        Check.Equal(-1, ui.SettingsRowIndexOfLabelForTest("透明度"));
        Open(ui);
        ui.CloseMoreForTest();
        Check.True(!e.BarLayout.PreviewActive && !e.BarsMovable, "关了设置就锁住");
        Check.Equal(ToolbarSettingsLayout.ControlCardPadY * 2f + ToolbarSettingsLayout.ControlRowH * 3f, ToolbarSettingsLayout.ControlCardHeight);
    }

    /// <summary>字号收缩：放得下不动，放不下收到刚好进格子，不许比格子宽。</summary>
    [UnitTest]
    internal static void BarText_FitPx_NeverWiderThanCell()
    {
        Check.Near(13f, BarTextFormats.FitPx(13f, 30f, 30f));
        Check.Near(13f, BarTextFormats.FitPx(13f, 0f, 10f));
        for (float px = 8f; px <= 40f; px += 1.5f)
            for (float maxW = 12f; maxW <= 90f; maxW += 7f)
            {
                float width = px * 2.9f;                                 // 「100%」大约这么宽
                float fit = BarTextFormats.FitPx(px, width, maxW);
                Check.True(fit <= px && (fit <= 5f || width * fit / px <= maxW + 0.01f), $"{px} → {fit}，格宽 {maxW}");
            }
    }

    private static void Open(FullUi ui)
    {
        ui.OpenSettingsPageForTest();
        ui.OpenBarsTabForTest();
    }

    /// <summary>按屏幕上画的位置真点一下（卡片超出可见区就先滚过去）。</summary>
    private static void Click(InkEngine.InkEngine e, FullUi ui, BarKind kind, BarPart part)
    {
        ui.Layout(e.MainLogicalScreen, e.MainUnit);
        ui.SettingsScrollToForTest(0f);
        var vp = ui.SettingsViewportRectForTest;
        var r = ui.BarPartRectForTest(kind, part);
        if (r.MaxY > vp.MaxY - 4f) ui.SettingsScrollToForTest(r.MaxY - vp.MaxY + 4f);
        r = ui.BarPartRectForTest(kind, part);
        ClickLock(ui, e, r);
    }

    private static void ClickLock(FullUi ui, InkEngine.InkEngine e, RectF rect)
    {
        ui.Layout(e.MainLogicalScreen, e.MainUnit);
        ui.SettingsScrollToForTest(0f);
        float k = e.UiUnit / e.MainUnit;
        var at = new UiPointerEvent((rect.MinX + rect.MaxX) * 0.5f * k, (rect.MinY + rect.MaxY) * 0.5f * k, 1f, false, false);
        ui.PointerDown(at); ui.PointerUp(at);
        ui.Layout(e.MainLogicalScreen, e.MainUnit);
    }
}
