// [职责] 界面强自定义 P1 纯逻辑单测：ActionRegistry / Profile JSON / Validator / 迁移 / 布局求解。
// [测试] --unittest UiProfile / UiAction
using System.Collections.Generic;
using InkEngine;
using InkUi;

namespace InkTeach;

internal static class UnitTestsUiProfile
{
    [UnitTest]
    internal static void UiCatalog_StableIds_AndLegacyMapping()
    {
        // 必需动作都在、ID 不重复
        var ids = new HashSet<string>();
        foreach (var d in UiCatalog.AllActions)
            Check.True(ids.Add(d.Id), $"重复 ActionId：{d.Id}");
        foreach (var id in new[]
        {
            "bar.ball", "bar.expand", "tool.cursor", "tool.pen", "tool.highlighter", "tool.laser",
            "tool.eraser", "tool.text", "tool.select", "action.capture", "panel.shapes", "panel.library",
            "action.undo", "action.redo", "panel.more", "page.clear", "board.toggle", "freeze.toggle",
            "class.timer", "class.rollcall", "settings.open", "app.exit",
            "page.prev", "page.next", "page.panel", "page.menu", "ppt.focus", "ppt.exitShow",
            "doc.zoomOut", "doc.zoomPct", "doc.zoomIn", "board.menu.background",
        })
            Check.True(UiCatalog.Exists(id), $"注册表缺少 {id}");

        // 旧 CellKeys → ActionId 映射
        Check.Equal("bar.ball", UiCatalog.MapLegacyKey("ball"));
        Check.Equal("tool.cursor", UiCatalog.MapLegacyKey("cursor"));
        Check.Equal("tool.pen", UiCatalog.MapLegacyKey("pen"));
        Check.Equal("panel.library", UiCatalog.MapLegacyKey("star"));
        Check.Equal("page.clear", UiCatalog.MapLegacyKey("trash"));
        Check.Equal("freeze.toggle", UiCatalog.MapLegacyKey("freeze"));
        Check.Equal(null, UiCatalog.MapLegacyKey("not-a-real-key"));

        // 书写工具判定（cursor 不算；未知不算）
        Check.True(UiCatalog.IsWritingTool("tool.pen"));
        Check.True(UiCatalog.IsWritingTool("tool.select"));
        Check.True(!UiCatalog.IsWritingTool("tool.cursor"));
        Check.True(!UiCatalog.IsWritingTool("panel.more"));
        Check.True(!UiCatalog.IsWritingTool("bogus"));
    }

    [UnitTest]
    internal static void FreshUserDefault_HasLabelsSecondaryBottomCornersAndAssistiveDot()
    {
        var p = UiProfileTemplates.CreateFreshUserDefault();
        Check.Equal("default", p.Id);
        Check.Equal("默认", p.Name);
        Check.Equal("default", p.BaseTemplate);

        var main = p.Surfaces["mainBar"];
        Check.True(main.Enabled, "主栏应启用");
        Check.Equal("bar.horizontal", main.Template);
        Check.True(main.ShowLabels, "全新用户主栏应显示文字");
        Check.Equal("bottomCenter", main.Placement.Anchor);
        Check.True(!main.Placement.WorkArea, "底边居中应贴底（WorkArea=false）");
        Check.Near(0f, main.Placement.OffsetX);
        Check.Near(0f, main.Placement.OffsetY);
        string[] expectedMain =
        {
            "bar.ball", "tool.cursor", "board.toggle", "bar.divider.1",
            "tool.pen", "tool.eraser", "page.clear", "bar.divider.2",
            "tool.select", "action.capture", "panel.shapes", "bar.divider.3",
            "action.undo", "bar.divider.4", "panel.more",
        };
        Check.Equal(expectedMain.Length, main.Items.Count);
        for (int i = 0; i < expectedMain.Length; i++)
            Check.Equal(expectedMain[i], main.Items[i], $"{i}: {main.Items[i]}");
        Check.True(!main.Items.Contains("bar.expand"), "全新用户主栏不带展开入口");
        Check.Equal("1", p.Preferences[UiProfilePreferences.KeyCustomDividers]);
        var validation = UiProfileValidator.Validate(p, new UiLayoutContext());
        Check.Equal(0, validation.ErrorCount);
        // 11 工具 + 4 分割线带文字主栏在默认 1280 逻辑宽度下会与 PPT 左下页条产生 1 条重叠提示（非错误）；
        // 常见教室 1920×1080 下无告警、无重叠。
        Check.True(validation.WarningCount <= 1,
            "warnings=" + validation.WarningCount + "：" +
            string.Join("；", validation.Issues.ConvertAll(i => i.Severity + "/" + i.Code + "/" + i.Message)));
        var wideValidation = UiProfileValidator.Validate(p, new UiLayoutContext { WorkWidth = 1920f, WorkHeight = 1080f });
        Check.Equal(0, wideValidation.ErrorCount);
        Check.True(wideValidation.WarningCount == 0,
            "1920 warnings=" + wideValidation.WarningCount + "：" +
            string.Join("；", wideValidation.Issues.ConvertAll(i => i.Severity + "/" + i.Code + "/" + i.Message)));
        Check.True(main.Items.Contains(UiActionIds.BoardToggle)
                   && main.Items.Contains(UiActionIds.ToolSelect)
                   && main.Items.Contains(UiActionIds.PanelShapes)
                   && main.Items.Contains(UiActionIds.ActionUndo)
                   && main.Items.Contains(UiActionIds.PageClear)
                   && main.Items.Contains(UiActionIds.ActionCapture),
            "全新用户 11 工具应含白板/选择/图形/撤销/清屏/截屏");

        var secondary = p.Surfaces["secondaryBar"];
        Check.True(!secondary.Enabled, "二级栏默认关闭");
        Check.Equal(0, secondary.Items.Count);

        var disc = p.Surfaces["quickDisc"];
        Check.True(!disc.Enabled, "快捷圆盘默认关闭");
        Check.Equal(0, disc.Items.Count);

        Check.Equal("bottomCorners", p.Preferences[UiProfilePreferences.KeyPageBarPos]);
        Check.True(!p.Preferences.ContainsKey(UiProfilePreferences.KeyAssistiveDot), "小白点默认关");
        Check.True(!p.Preferences.ContainsKey(UiProfilePreferences.KeyRadialPalette), "呼出盘总开关默认开（不写项）");
        Check.Equal("0", p.Preferences[UiProfilePreferences.KeyPressure]);
        Check.True(!p.Preferences.ContainsKey(UiProfilePreferences.KeyTaper), "笔锋保持默认开");
    }

    [UnitTest]
    internal static void UiProfileJson_RoundTrip()
    {
        var p = UiProfileTemplates.CreateDefault("math", "数学老师");
        p.Preferences["gestures.threeFingerErase"] = "0";
        string json = UiProfileJson.Serialize(p);
        Check.True(UiProfileJson.TryParse(json, out var q, out string err), $"解析失败：{err}");
        Check.Equal(1, q.SchemaVersion);
        Check.Equal("math", q.Id);
        Check.Equal("数学老师", q.Name);
        Check.Equal("default", q.BaseTemplate);
        Check.True(q.Surfaces.ContainsKey("mainBar"));
        Check.Equal(7, q.Surfaces["mainBar"].Items.Count);
        Check.Equal("bar.expand", q.Surfaces["mainBar"].Items[6]);
        Check.Equal("mainBar", q.Surfaces["secondaryBar"].Placement.AttachTo);
        Check.Equal("auto", q.Surfaces["secondaryBar"].Placement.Side);
        Check.True(q.TryGetOverride("ppt", "pptPageBar", out var pptBar) && pptBar.Items.Count == 5);
        Check.True(q.TryGetOverride("pdf", "quickDisc", out var pdfDisc) && pdfDisc.AddItems.Count == 3);
        Check.Equal("0", q.Preferences["gestures.threeFingerErase"]);
        Check.Equal(json, UiProfileJson.Serialize(q));

        // 未知字段容错 + 坏 JSON 返回 false
        Check.True(UiProfileJson.TryParse("{\"schemaVersion\":1,\"id\":\"x\",\"future\":42}", out var simple, out _)
                   && simple.Id == "x" && simple.Name == "默认");
        Check.True(!UiProfileJson.TryParse("not-json", out _, out string bad) && !string.IsNullOrEmpty(bad));
    }

    [UnitTest]
    internal static void UiProfileMigration_LegacyUnpinnedAndOrder()
    {
        var p = UiProfileMigration.MigrateLegacy("custom", "highlighter,freeze", "ball,pen,freeze,highlighter,eraser,more,bogus",
                                                out var ignored);
        Check.Equal("legacy", p.Id);
        Check.True(!p.Surfaces["secondaryBar"].Enabled, "老用户迁移不应强行打开副栏");
        Check.True(!p.Surfaces["quickDisc"].Enabled, "老用户迁移不应强行多出圆盘");
        Check.Equal("bar.ball", p.Surfaces["mainBar"].Items[0]);
        Check.Equal("tool.pen", p.Surfaces["mainBar"].Items[1]);
        Check.Equal("tool.eraser", p.Surfaces["mainBar"].Items[2]);
        Check.Equal("panel.more", p.Surfaces["mainBar"].Items[3]);
        Check.Equal(4, p.Surfaces["mainBar"].Items.Count);
        Check.True(ignored.Count == 1 && ignored[0] == "bogus", $"未知 key 应留痕：{string.Join(",", ignored)}");
        Check.True(!p.Surfaces["mainBar"].Items.Contains("bar.expand"), "老用户不应多出新展开格");

        var mini = UiProfileMigration.MigrateLegacy("mini", null, null, out _);
        Check.Equal(5, mini.Surfaces["mainBar"].Items.Count);
        Check.Equal("panel.more", mini.Surfaces["mainBar"].Items[4]);

        var full = UiProfileMigration.MigrateLegacy(null, null, null, out var ignored2);
        Check.Equal(17, full.Surfaces["mainBar"].Items.Count);
        Check.Equal(0, ignored2.Count);
        var v = UiProfileValidator.Validate(full, new UiLayoutContext());
        Check.True(!v.HasErrors, $"legacy 迁移配置不应有错误：{FirstError(v)}");
    }

    [UnitTest]
    internal static void UiProfileValidator_Rules_ProtectedCapacityAndWarnings()
    {
        var ctx = new UiLayoutContext();
        // 默认模板按真实运行尺寸（带文字 52×48 / 间隙 4）校验：横排单行副栏不压圆盘
        var runtimeCtx = new UiLayoutContext { TileWidth = 52f, TileHeight = 48f, Gap = 4f, GridPad = 8f };
        var ok = UiProfileValidator.Validate(UiProfileTemplates.CreateDefault(), runtimeCtx);
        Check.True(!ok.HasErrors, $"默认模板不应有错误：{FirstError(ok)}");
        Check.True(ok.WarningCount == 0, $"默认模板不应有警告：{FirstError(ok)}");

        // 删保底入口
        var noMore = UiProfileTemplates.CreateDefault();
        noMore.Surfaces["mainBar"].Items.Remove("panel.more");
        Check.True(UiProfileValidator.Validate(noMore, ctx).Has("required.more"), "缺 panel.more 应报错");

        var noBall = UiProfileTemplates.CreateDefault();
        noBall.Surfaces["mainBar"].Items.Remove("bar.ball");
        Check.True(UiProfileValidator.Validate(noBall, ctx).Has("required.ball"), "缺 bar.ball 应报错");

        var noExpand = UiProfileTemplates.CreateDefault();
        noExpand.Surfaces["mainBar"].Items.Remove("bar.expand");
        Check.True(UiProfileValidator.Validate(noExpand, ctx).Has("required.expand"), "副栏启用时缺展开应报错");
        noExpand.Surfaces["secondaryBar"].Enabled = false;
        Check.True(!UiProfileValidator.Validate(noExpand, ctx).Has("required.expand"), "副栏关闭后无需展开入口");

        // 副栏容量：20 上限
        var over = UiProfileTemplates.CreateDefault();
        for (int i = 0; i < 12; i++) over.Surfaces["secondaryBar"].Items.Add(UiActionIds.ToolPen);
        var vr = UiProfileValidator.Validate(over, ctx);
        Check.True(vr.Has("secondary.overflow"), "副栏超过容量应报错");

        // 固定 3 列时容量按实际列×行算（工作高 700 下 3×6=18，不再是自动列数上限 20）
        var narrow = UiProfileTemplates.CreateDefault();
        narrow.Surfaces["secondaryBar"].AutoColumns = false;
        narrow.Surfaces["secondaryBar"].Columns = 3;
        for (int i = 0; i < 8; i++) narrow.Surfaces["secondaryBar"].Items.Add(UiActionIds.ToolLaser);
        Check.Equal(19, narrow.Surfaces["secondaryBar"].Items.Count);
        var narrowCtx = new UiLayoutContext { WorkHeight = 700f };
        var vn = UiProfileValidator.Validate(narrow, narrowCtx);
        Check.True(vn.Has("secondary.overflow"), "固定 3 列装 19 项应报容量溢出");
        narrow.Surfaces["secondaryBar"].Items.RemoveAt(narrow.Surfaces["secondaryBar"].Items.Count - 1);
        Check.True(!UiProfileValidator.Validate(narrow, narrowCtx).Has("secondary.overflow"), "固定 3 列 18 项应刚好装下");

        // 圆盘 > 8
        var discOver = UiProfileTemplates.CreateDefault();
        for (int i = 0; i < 4; i++) discOver.Surfaces["quickDisc"].Items.Add(UiActionIds.ToolLaser);
        Check.True(UiProfileValidator.Validate(discOver, ctx).Has("quickDisc.tooMany"), "圆盘 >8 应报错");

        // 主栏装不下：17 项在 1280 宽没问题；再加多到超宽应报错
        var wideMain = UiProfileTemplates.CreateDefault();
        for (int i = 0; i < 20; i++) wideMain.Surfaces["mainBar"].Items.Add(UiActionIds.ToolLaser);
        Check.True(UiProfileValidator.Validate(wideMain, ctx).Has("mainBar.overflow"), "主栏超宽应报错");

        // 1.3× 缩放：逻辑工作区 985×554，自动 6 列副栏与展开圆盘重叠→提示；改 4 列后不再重叠
        var big = new UiLayoutContext { WorkWidth = 1280f / 1.3f, WorkHeight = 720f / 1.3f };
        var vbig = UiProfileValidator.Validate(UiProfileTemplates.CreateDefault(), big);
        Check.True(!vbig.HasErrors, $"1.3× 不应有错误：{FirstError(vbig)}");
        Check.True(vbig.Has("surface.overlap"), "1.3× 自动 6 列应提示与圆盘重叠");
        var fixedCols = UiProfileTemplates.CreateDefault();
        fixedCols.Overrides.Clear();      // 只验基础副栏/圆盘：ppt/doc 页条是另一组重叠，不在此断言
        fixedCols.Surfaces["secondaryBar"].AutoColumns = false;
        fixedCols.Surfaces["secondaryBar"].Columns = 4;
        var vfixed = UiProfileValidator.Validate(fixedCols, big);
        Check.True(!vfixed.Has("surface.overlap"), $"改成 4 列后重叠提示应消失：{FirstError(vfixed)}");
        // 带默认三区 override 时，1.3× 下 mainBar(428) 与左下 pptPageBar 有 10px 水平重叠 → 应如实提示
        var withOverride = UiProfileTemplates.CreateDefault();
        withOverride.Surfaces["secondaryBar"].AutoColumns = false;
        withOverride.Surfaces["secondaryBar"].Columns = 4;
        Check.True(UiProfileValidator.Validate(withOverride, big).Has("surface.overlap"),
            "1.3× 默认模板 428 宽主栏与 pptPageBar 的重叠应被提示");
    }

    [UnitTest]
    internal static void UiProfileValidator_WarningsAndTouchLimit()
    {
        var ctx = new UiLayoutContext();
        // 未知动作、重复动作、全隐藏书写工具：都是提示（warn）不是 error
        var warn = UiProfileTemplates.CreateDefault();
        warn.Surfaces["mainBar"].Items.Add("future.unknown");
        warn.Surfaces["secondaryBar"].Items.Add(UiActionIds.ToolPen);
        var vw = UiProfileValidator.Validate(warn, ctx);
        Check.True(!vw.HasErrors, $"仅警告项不应报错：{FirstError(vw)}");
        Check.True(vw.Has("action.unknown"), "未知动作应警告");
        Check.True(vw.Has("action.duplicate"), "主/副栏重复应警告");

        var noTools = UiProfileTemplates.CreateDefault();
        noTools.Surfaces["mainBar"].Items = new List<string> { UiActionIds.BarBall, UiActionIds.PanelMore };
        noTools.Surfaces["secondaryBar"].Items.Clear();
        noTools.Surfaces["quickDisc"].Items.Clear();
        var vt = UiProfileValidator.Validate(noTools, ctx);
        Check.True(!vt.HasErrors && vt.Has("tools.none"), $"无书写工具应警告但允许保存：{FirstError(vt)}");

        // 触控下限
        var smallTouch = new UiLayoutContext { TileWidth = 32f, TileHeight = 32f };
        Check.True(UiProfileValidator.Validate(UiProfileTemplates.CreateDefault(), smallTouch).Has("touch.tooSmall"),
            "格子 <40 应报错");
    }

    [UnitTest]
    internal static void UiLayoutSolver_CapacityAnchorsAndAttach()
    {
        var ctx = new UiLayoutContext();
        Check.Equal(6, UiLayoutSolver.SecondaryColumns(ctx));
        Check.Equal(20, UiLayoutSolver.SecondaryCapacity(ctx));
        // 更小工作区（例如 1.3 缩放时逻辑区更小）先减列/减容量，不缩目标
        var small = new UiLayoutContext { WorkWidth = 800f, WorkHeight = 400f };
        Check.True(UiLayoutSolver.SecondaryColumns(small) >= 3 && UiLayoutSolver.SecondaryColumns(small) <= 6);
        Check.True(UiLayoutSolver.SecondaryCapacity(small) < UiLayoutSolver.SecondaryCapacity(ctx));
        // 锚点与夹取
        Check.True(UiLayoutSolver.PlaceByAnchor(new UiPlacement { Anchor = "bottomCenter" }, 400f, 56f, ctx, out var bottom));
        Check.Near(440f, bottom.MinX, 0.5f);
        Check.Near(664f, bottom.MinY, 0.5f);
        Check.True(UiLayoutSolver.PlaceByAnchor(new UiPlacement { Anchor = "topLeft", OffsetX = 9999f, OffsetY = 9999f },
            400f, 56f, ctx, out var clamped));
        Check.True(clamped.MaxX <= ctx.WorkWidth + 0.01f && clamped.MaxY <= ctx.WorkHeight + 0.01f,
            $"超界应夹回：{clamped}");
        Check.True(!UiLayoutSolver.PlaceByAnchor(new UiPlacement { Anchor = "bogus" }, 10f, 10f, ctx, out _));

        // 默认 Profile：主栏在底部居中，副栏在屏幕下半→自动贴主栏上方（向上展开），且全在工作区内
        var p = UiProfileTemplates.CreateDefault();
        var main = UiLayoutSolver.SolveMainBar(p, "", ctx);
        var sec = UiLayoutSolver.SolveSecondary(p, "", ctx);
        Check.True(main.Rect.MaxX <= ctx.WorkWidth && main.Rect.MaxY <= ctx.WorkHeight);
        Check.True(sec.Rect.MaxY <= main.Rect.MinY - 8f + 0.01f,
            $"副栏应在主栏上方：main={main.Rect} sec={sec.Rect}");
        Check.True(sec.Rect.MinX >= 0f && sec.Rect.MaxX <= ctx.WorkWidth && sec.Rect.MinY >= 0f,
            $"副栏应夹在工作区内：{sec.Rect}");
        Check.Equal(11, sec.Columns);
        Check.Equal(1, sec.Rows);

        // 副栏可独立锚点、可关闭
        var p2 = UiProfileTemplates.CreateDefault();
        p2.Surfaces["secondaryBar"].Placement = new UiPlacement
        {
            Anchor = "topRight", AttachTo = "", OffsetX = ctx.Margin, OffsetY = ctx.Margin,
        };
        p2.Surfaces["secondaryBar"].Items.RemoveRange(6, p2.Surfaces["secondaryBar"].Items.Count - 6);
        var sec2 = UiLayoutSolver.SolveSecondary(p2, "", ctx);
        Check.True(sec2.Rect.MaxX <= ctx.WorkWidth - ctx.Margin + 0.01f && sec2.Rect.MinY >= ctx.Margin - 0.01f,
            $"独立锚点应贴工作区右上：{sec2.Rect}");
        p2.Surfaces["secondaryBar"].Enabled = false;
        var secOff = UiLayoutSolver.SolveSecondary(p2, "", ctx);
        Check.True(!secOff.Config.Enabled && secOff.Rect.IsEmpty);

        // PDF 缩放条：右下锚点
        Check.True(UiLayoutSolver.SolveSimple(p, "pdf", "docZoomBar", ctx, out var zoom));
        Check.True(zoom.Rect.MinX > 0 && zoom.Rect.MaxX <= ctx.WorkWidth && zoom.Rect.MinY > 0,
            $"缩放条右下：{zoom.Rect}");
    }

    [UnitTest]
    internal static void UiProfileStore_SaveLoadActiveAndIdSafety()
    {
        string root = Path.Combine(SelfTestTemp.Root, "inkteach-profile-store-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var store = new UiProfileStore(Path.Combine(root, "profiles"));
            Check.True(store.TryEnsureInitialized(out string active, out string err), err);
            Check.Equal("default", active);
            Check.True(store.TryLoad("default", out var def, out err), err);
            Check.True(!UiProfileValidator.Validate(def, new UiLayoutContext()).HasErrors);

            var math = UiProfileTemplates.CreateDefault("math", "数学老师");
            Check.True(store.TrySave(math, out err), err);
            Check.True(store.TrySetActive("math", out err), err);

            var reopened = new UiProfileStore(store.Root);
            Check.Equal("math", reopened.ReadActiveId());
            Check.True(reopened.TryLoad("math", out var loaded, out err), err);
            Check.Equal("数学老师", loaded.Name);
            Check.True(reopened.ListProfiles().Exists(f => f.Id == "math" && f.Error == null));

            string inside = Path.GetFullPath(reopened.ProfilePath("../evil/name"));
            string rootFull = Path.GetFullPath(reopened.Root) + Path.DirectorySeparatorChar;
            Check.True(inside.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase), $"路径越界：{inside}");
            Check.Equal(0, Directory.GetFiles(reopened.Root, "*.tmp-*").Length);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { /* 测试清理失败不影响结果 */ }
        }
    }

    [UnitTest]
    internal static void UiProfileStore_LegacyMigrationBackupAndCorruption()
    {
        string root = Path.Combine(SelfTestTemp.Root, "inkteach-profile-migrate-" + Guid.NewGuid().ToString("N")[..8]);
        string settings = Path.Combine(root, "settings.json");
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(settings, "old-settings-body");
            var store = new UiProfileStore(Path.Combine(root, "profiles"));
            Check.True(store.TryMigrateLegacy("custom", "highlighter,freeze",
                "ball,pen,freeze,highlighter,eraser,more,bogus", settings,
                out string active, out var ignored, out string err), err);
            Check.Equal("legacy", active);
            string backup = settings + UiProfileStore.SettingsBackupSuffix;
            Check.True(File.Exists(backup), "迁移前必须备份 settings.json");
            Check.Equal("old-settings-body", File.ReadAllText(backup));

            Check.True(store.TryLoad("legacy", out var legacy, out err), err);
            var items = legacy.Surfaces["mainBar"].Items;
            Check.Equal(4, items.Count);
            Check.Equal(UiActionIds.BarBall, items[0]);
            Check.Equal(UiActionIds.ToolPen, items[1]);
            Check.Equal(UiActionIds.ToolEraser, items[2]);
            Check.Equal(UiActionIds.PanelMore, items[3]);
            Check.True(ignored.Count == 1 && ignored[0] == "bogus", "未知旧 key 应留痕");

            // 已有 legacy Profile 不覆盖用户后来编辑的名字
            legacy.Name = "已编辑";
            Check.True(store.TrySave(legacy, out err), err);
            Check.True(store.TryMigrateLegacy("custom", null, null, settings, out _, out _, out err), err);
            Check.True(store.TryLoad("legacy", out var preserved, out _) && preserved.Name == "已编辑",
                "重复迁移不应覆盖已有 legacy Profile");

            // 坏文件带错误列出，不崩溃
            File.WriteAllText(store.ProfilePath("broken"), "not-json");
            Check.True(store.ListProfiles().Exists(f => f.Id == "broken" && f.Error != null), "坏 Profile 应带错误列出");
            Check.True(!store.TryLoad("broken", out _, out err) && !string.IsNullOrEmpty(err));

            // mini 档迁移
            var miniStore = new UiProfileStore(Path.Combine(root, "profiles-mini"));
            Check.True(miniStore.TryMigrateLegacy("mini", null, null, null, out var miniActive, out _, out err), err);
            Check.Equal("legacy", miniActive);
            Check.True(miniStore.TryLoad("legacy", out var mini, out err), err);
            Check.Equal(5, mini.Surfaces["mainBar"].Items.Count);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { /* 测试清理失败不影响结果 */ }
        }
    }

    [UnitTest]
    internal static void UiLayoutSolver_MeasureBar_ExactGroupedWidthAndOffsets()
    {
        var metrics = new UiBarMetrics();       // Tokens 默认值：pad8 / item48 / gap4 / divider17
        int[] fullGroups = { 0, 1, 1, 1, 2, 2, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 5 };
        var full = new UiBarEntry[fullGroups.Length];
        for (int i = 0; i < full.Length; i++) full[i] = new UiBarEntry(48f, fullGroups[i]);
        var offsets = new float[full.Length];
        float wFull = UiLayoutSolver.MeasureBar(full, metrics, offsets);
        Check.Near(961f, wFull, 0.01f);
        Check.Near(8f, offsets[0], 0.01f);
        for (int i = 1; i < full.Length; i++)
        {
            float gap = fullGroups[i - 1] == fullGroups[i] ? 4f : 17f;
            Check.Near(offsets[i - 1] + 48f + gap, offsets[i], 0.01f);
        }
        Check.Near(wFull - 8f, offsets[^1] + 48f, 0.01f);
        Check.Near(wFull, UiLayoutSolver.MeasureBar(full, metrics), 0.01f); // offsets=null 同结果

        // 极简 5 格：ball(0),cursor(1),pen(2),eraser(2),more(5)
        var mini = new[] { new UiBarEntry(48f, 0), new UiBarEntry(48f, 1), new UiBarEntry(48f, 2),
                           new UiBarEntry(48f, 2), new UiBarEntry(48f, 5) };
        Check.Near(311f, UiLayoutSolver.MeasureBar(mini, metrics), 0.01f);
        Check.Near(16f, UiLayoutSolver.MeasureBar(Array.Empty<UiBarEntry>(), metrics), 0.01f);

        // 非等宽/混组：显式校验 gap 由“相邻可见项分组”决定
        var mixed = new[] { new UiBarEntry(40f, 1), new UiBarEntry(50f, 1), new UiBarEntry(60f, 2) };
        var mixedOff = new float[3];
        float wMixed = UiLayoutSolver.MeasureBar(mixed, metrics, mixedOff);
        Check.Near(187f, wMixed, 0.01f);          // 16 + 40+4+50+17+60
        Check.Near(8f, mixedOff[0], 0.01f);
        Check.Near(52f, mixedOff[1], 0.01f);
        Check.Near(119f, mixedOff[2], 0.01f);
    }

    [UnitTest]
    internal static void UiLayoutSolver_TryPlaceOriginByAnchor_ArbitraryArea()
    {
        // 多屏负坐标/非零原点工作区：(-500,-100)..(900,600)
        var area = new UiRect(-500f, -100f, 900f, 600f);
        Check.True(UiLayoutSolver.TryPlaceOriginByAnchor(
            new UiPlacement { Anchor = "bottomCenter", OffsetY = 4f }, area, 400f, 56f, out float cx, out float cy));
        Check.Near(0f, cx, 0.01f);                // (-500 + 900 - 400) / 2
        Check.Near(540f, cy, 0.01f);              // 600 - 56 - 4
        Check.True(UiLayoutSolver.TryPlaceOriginByAnchor(
            new UiPlacement { Anchor = "bottomRight", OffsetX = 16f, OffsetY = 16f }, area, 400f, 56f, out float rx, out float ry));
        Check.Near(484f, rx, 0.01f);
        Check.Near(528f, ry, 0.01f);
        Check.True(!UiLayoutSolver.TryPlaceOriginByAnchor(new UiPlacement { Anchor = "bogus" }, area, 10f, 10f, out _, out _));

        // 原 PlaceByAnchor 不夹取时与原值一致
        var ctx = new UiLayoutContext();
        Check.True(UiLayoutSolver.PlaceByAnchor(new UiPlacement { Anchor = "bottomCenter" }, 400f, 56f, ctx, out var placed));
        Check.Near(440f, placed.MinX, 0.01f);
        Check.Near(664f, placed.MinY, 0.01f);
    }

    [UnitTest]
    internal static void UiCatalog_GroupOf_MatchesLegacyMainBar()
    {
        Check.Equal(0, UiCatalog.GroupOf(UiActionIds.BarBall));
        Check.Equal(1, UiCatalog.GroupOf(UiActionIds.ToolCursor));
        Check.Equal(1, UiCatalog.GroupOf(UiActionIds.BoardToggle));
        Check.Equal(1, UiCatalog.GroupOf(UiActionIds.FreezeToggle));
        Check.Equal(2, UiCatalog.GroupOf(UiActionIds.ToolPen));
        Check.Equal(2, UiCatalog.GroupOf(UiActionIds.PageClear));     // trash 身份属于工具组
        Check.Equal(3, UiCatalog.GroupOf(UiActionIds.ToolSelect));
        Check.Equal(3, UiCatalog.GroupOf(UiActionIds.PanelLibrary));
        Check.Equal(4, UiCatalog.GroupOf(UiActionIds.ActionUndo));
        Check.Equal(5, UiCatalog.GroupOf(UiActionIds.PanelMore));
        Check.Equal(5, UiCatalog.GroupOf(UiActionIds.BarExpand));
        Check.Equal(-1, UiCatalog.GroupOf("page.prev"));               // 非主栏动作不分组
        Check.Equal(-1, UiCatalog.GroupOf("future.unknown"));
    }

    [UnitTest]
    internal static void UiLayoutSolver_MeasureMainBar_ExactWidths()
    {
        var metrics = new UiBarMetrics();
        Check.Near(Tokens.BarPad, metrics.BarPad, 0.001f);
        Check.Near(Tokens.Button, metrics.ItemWidth, 0.001f);
        Check.Near(Tokens.BarHeight, metrics.BarHeight, 0.001f);
        Check.Near(Tokens.GapInGroup, metrics.GapInGroup, 0.001f);
        Check.Near(Tokens.GroupDivider, metrics.GroupDivider, 0.001f);

        string[] legacy =
        {
            "bar.ball", "tool.cursor", "board.toggle", "freeze.toggle",
            "tool.pen", "tool.highlighter", "tool.laser", "tool.text", "tool.eraser", "page.clear",
            "tool.select", "action.capture", "panel.shapes", "panel.library",
            "action.undo", "action.redo", "panel.more",
        };
        var offsets = new float[legacy.Length];
        float wLegacy = UiLayoutSolver.MeasureMainBar(legacy, metrics, offsets);
        Check.Near(961f, wLegacy, 0.01f);
        Check.Near(8f, offsets[0], 0.01f);
        Check.Near(wLegacy - 8f, offsets[^1] + 48f, 0.01f);

        string[] mini = { "bar.ball", "tool.cursor", "tool.pen", "tool.eraser", "panel.more" };
        Check.Near(311f, UiLayoutSolver.MeasureMainBar(mini, metrics), 0.01f);
        var def = UiProfileTemplates.CreateDefault();
        Check.Near(428f, UiLayoutSolver.MeasureMainBar(def.Surfaces["mainBar"].Items, metrics), 0.01f);
        Check.Near(16f, UiLayoutSolver.MeasureMainBar(Array.Empty<string>(), metrics), 0.01f);

        var ctx = new UiLayoutContext();
        var empty = new UiSurfaceConfig { Items = new List<string>() };
        Check.Near(60f, UiLayoutSolver.MainBarWidth(empty, ctx), 0.01f);      // 空栏保留下限（Tokens.BarHeight=60）
        Check.Near(470f, UiLayoutSolver.MainBarWidth(def.Surfaces["mainBar"], ctx), 0.01f);  // 带文字：16 + 7*54 + 76
        Check.Near(470f, UiLayoutSolver.SolveMainBar(def, "", ctx).Rect.Width, 0.01f);

        string[] unknown = { "tool.pen", "future.unknown", "tool.eraser" };
        Check.Near(194f, UiLayoutSolver.MeasureMainBar(unknown, metrics), 0.01f);    // 16 + 3*48 + 17 + 17
        string[] twoUnknown = { "future.a", "future.b" };
        Check.Near(129f, UiLayoutSolver.MeasureMainBar(twoUnknown, metrics), 0.01f);  // 16 + 96 + 17
    }

    [UnitTest]
    internal static void UiProfileValidator_MainBarWidthUnified()
    {
        var ctx = new UiLayoutContext();
        var legacy = UiProfileMigration.MigrateLegacy(null, null, null, out _);
        var vl = UiProfileValidator.Validate(legacy, ctx);
        Check.True(!vl.HasErrors, $"legacy 17 格不应超宽：{FirstError(vl)}");
        Check.True(!vl.Has("mainBar.overflow"));
        var def = UiProfileTemplates.CreateDefault();
        var runtimeCtx = new UiLayoutContext { TileWidth = 52f, TileHeight = 48f, Gap = 4f, GridPad = 8f };
        var vd = UiProfileValidator.Validate(def, runtimeCtx);
        Check.True(!vd.HasErrors, FirstError(vd));
        Check.Equal(0, vd.WarningCount);

        var big = new UiLayoutContext { WorkWidth = 1280f / 1.3f, WorkHeight = 720f / 1.3f };
        var vb = UiProfileValidator.Validate(legacy, big);
        Check.True(vb.HasErrors && vb.Has("mainBar.overflow"), $"1.3× legacy 961 宽应报超宽：{FirstError(vb)}");
        var vdb = UiProfileValidator.Validate(def, big);
        Check.True(!vdb.Has("mainBar.overflow"), "1.3× 默认模板 428 宽不应超宽");
    }

    [UnitTest]
    internal static void UiLayoutSolver_SolveSecondaryRect_RuntimeGeometry()
    {
        var ctx = new UiLayoutContext();
        var cfg = new UiSurfaceConfig
        {
            Id = "secondaryBar",
            Enabled = true,
            AutoColumns = false,
            Columns = 4,
            TileStyle = "iconAboveText",
            ShowLabels = true,
            Placement = new UiPlacement { AttachTo = "mainBar", Side = "top", Gap = 8f },
            Items = new List<string> { "tool.pen", "tool.highlighter", "tool.laser", "tool.text",
                                        "tool.eraser", "tool.select", "action.undo", "action.redo" },
        };
        var parent = new UiRect(300f, 664f, 900f, 720f);
        var solved = UiLayoutSolver.SolveSecondaryRect(cfg, parent, ctx);
        Check.Equal(4, solved.Columns);
        Check.Equal(2, solved.Rows);
        Check.Near(420f, solved.Rect.MinX, 0.01f);  // (300+900)/2 - (4*80+3*8+16)/2
        Check.Near(468f, solved.Rect.MinY, 0.01f);  // 664 - 8 - (2*82+8+16)
        Check.Near(780f, solved.Rect.MaxX, 0.01f);
        Check.Near(656f, solved.Rect.MaxY, 0.01f);

        // 明确四侧 + 自动翻面（主条在屏幕下半 → 副栏向上）
        var mid = new UiRect(500f, 300f, 1100f, 356f);
        cfg.Placement.Side = "left";
        var left = UiLayoutSolver.SolveSecondaryRect(cfg, mid, ctx);
        Check.Near(132f, left.Rect.MinX, 0.01f);   // 500 - 8 - 360
        Check.Near(234f, left.Rect.MinY, 0.01f);   // (300+356-188)/2
        cfg.Placement.Side = "right";
        var midRight = new UiRect(100f, 300f, 700f, 356f);
        var right = UiLayoutSolver.SolveSecondaryRect(cfg, midRight, ctx);
        Check.Near(708f, right.Rect.MinX, 0.01f);
        cfg.Placement.Side = "bottom";
        var bottom = UiLayoutSolver.SolveSecondaryRect(cfg, mid, ctx);
        Check.Near(364f, bottom.Rect.MinY, 0.01f);
        cfg.Placement.Side = "auto";
        var autoLow = UiLayoutSolver.SolveSecondaryRect(cfg, parent, ctx);
        Check.True(autoLow.Rect.MaxY <= parent.MinY - 8f + 0.01f, $"底部主条应向上展开：{autoLow.Rect}");
        var high = new UiRect(300f, 40f, 900f, 96f);
        var autoHigh = UiLayoutSolver.SolveSecondaryRect(cfg, high, ctx);
        Check.True(autoHigh.Rect.MinY >= high.MaxY + 8f - 0.01f, $"顶部主条应向下展开：{autoHigh.Rect}");

        // 空副栏 & 1.3× 容量：20 项横排优先单行，超宽折成 10 列 × 2 行（容量仍 20）
        cfg.Items.Clear();
        var empty = UiLayoutSolver.SolveSecondaryRect(cfg, parent, ctx);
        Check.Equal(0, empty.Items.Count);
        Check.True(!empty.Rect.IsEmpty, "空态仍返回跟随矩形，由 UI 决定隐藏");
        cfg.Items = new List<string>();
        for (int i = 0; i < 20; i++) cfg.Items.Add("tool.pen");
        cfg.AutoColumns = true;
        var scale = new UiLayoutContext { WorkWidth = 1280f / 1.3f, WorkHeight = 720f / 1.3f };
        var bigParent = new UiRect(308f, 498f, 676f, 554f);
        var big = UiLayoutSolver.SolveSecondaryRect(cfg, bigParent, scale);
        Check.Equal(10, big.Columns);
        Check.Equal(2, big.Rows);
        Check.Equal(20, UiLayoutSolver.SecondaryCapacity(scale, 6));
    }

    [UnitTest]
    internal static void UiProfileStore_CopyDeleteExportImport()
    {
        string root = Path.Combine(SelfTestTemp.Root, "inkteach-profile-manage-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var store = new UiProfileStore(Path.Combine(root, "profiles"));
            Check.True(store.TryEnsureInitialized(out _, out string err), err);
            var math = UiProfileTemplates.CreateDefault("math", "数学老师");
            Check.True(store.TrySave(math, out err), err);
            Check.True(store.TrySetActive("math", out err), err);

            Check.True(store.TryCopy("math", "math2", "数学教师", out var copy, out err), err);
            Check.Equal("math2", copy.Id);
            Check.Equal("数学教师", copy.Name);
            Check.True(store.TryLoad("math2", out var copyLoaded, out _) && copyLoaded.Name == "数学教师");
            Check.Equal("math", store.ReadActiveId());
            Check.True(store.TryCopy("minimal", "mini-copy", "", out var mini, out err), err);
            Check.Equal("极简 副本", mini.Name, "空名复制应自动加“副本”");

            Check.True(store.TryDelete("math2", out err), err);
            Check.True(!File.Exists(store.ProfilePath("math2")));
            Check.True(!store.TryDelete("default", out err) && !string.IsNullOrEmpty(err), "内置 Profile 不可删除");

            string exported = Path.Combine(root, "math.inkprofile");
            Check.True(store.TryExport("math", exported, out err), err);
            Check.True(File.Exists(exported));
            Check.True(store.TryDelete("math", out err), err);
            Check.Equal("default", store.ReadActiveId(), "删掉 active 应回落 default");
            Check.True(store.TryImport(exported, out string id1, out var imp1, out err), err);
            Check.Equal("math", id1);
            Check.Equal("数学老师", imp1.Name);
            Check.True(store.TryImport(exported, out string id2, out _, out err), err);
            Check.Equal("math-2", id2);

            // 坏 JSON / 校验 Error（删 panel.more）应拒绝导入
            string broken = Path.Combine(root, "broken.inkprofile");
            File.WriteAllText(broken, "not-json");
            Check.True(!store.TryImport(broken, out _, out _, out err) && !string.IsNullOrEmpty(err));
            string unsafeFile = Path.Combine(root, "unsafe.inkprofile");
            var bad = UiProfileTemplates.CreateDefault("bad", "坏配置");
            bad.Surfaces["mainBar"].Items.Remove(UiActionIds.PanelMore);
            File.WriteAllText(unsafeFile, UiProfileJson.Serialize(bad));
            Check.True(!store.TryImport(unsafeFile, out _, out _, out err) && err.Contains("required.more"),
                "缺保底入口的导入应被拒：" + err);
            Check.Equal(0, Directory.GetFiles(store.Root, "*.tmp-*").Length);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { /* 测试清理失败不影响结果 */ }
        }
    }

    [UnitTest]
    internal static void ProfileEditorLauncher_PathResolution_AndArguments()
    {
        string tmp = Path.Combine(SelfTestTemp.Root, "inkteach-profileeditor-ut");
        string appDir = Path.Combine(tmp, "app");
        string app = Path.Combine(appDir, "InkTeach.exe");
        string besideExe = Path.Combine(appDir, ProfileEditorLauncher.ExeName);
        string nestedExe = Path.Combine(appDir, "editor", ProfileEditorLauncher.ExeName);
        try
        {
            Directory.CreateDirectory(appDir);
            Check.Equal(besideExe, ProfileEditorLauncher.ResolveExePath(app),
                "两处都不存在时回落到同目录路径");
            Check.Equal("InkTeachProfileEditor.exe", ProfileEditorLauncher.ExeName);

            Directory.CreateDirectory(Path.GetDirectoryName(nestedExe)!);
            File.WriteAllText(nestedExe, "");
            Check.Equal(nestedExe, ProfileEditorLauncher.ResolveExePath(app),
                "只有 editor\\ 子目录存在时应解析到子目录");

            File.WriteAllText(besideExe, "");
            Check.Equal(besideExe, ProfileEditorLauncher.ResolveExePath(app),
                "同目录与 editor\\ 都在时应优先同目录");
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { /* 测试清理失败不影响结果 */ }
        }

        string current = ProfileEditorLauncher.ResolveExePath();
        Check.Equal(ProfileEditorLauncher.ExeName, Path.GetFileName(current));
        string processDir = Path.GetDirectoryName(Environment.ProcessPath);
        if (!string.IsNullOrEmpty(processDir))
            Check.Equal(Path.Combine(processDir, ProfileEditorLauncher.ExeName), current);

        string settings = Path.Combine(tmp, "roaming", "settings.json");
        Check.Equal(Path.GetFullPath(Path.Combine(tmp, "roaming", "profiles")),
            ProfileEditorLauncher.ResolveProfilesRoot(settings));
        string fallback = ProfileEditorLauncher.ResolveProfilesRoot("");
        Check.Equal(Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "InkTeach", "profiles")), fallback);

        string root = @"C:\Users\teacher\AppData\Roaming\InkTeach\profiles";
        Check.Equal("--profiles \"" + root + "\"", ProfileEditorLauncher.BuildArguments(root));
        string extra = ProfileEditorLauncher.BuildArguments(Path.Combine(tmp, "profiles"), "--smoke \"" + tmp + "\"");
        Check.True(extra.StartsWith("--profiles \"", StringComparison.Ordinal)
                   && extra.Contains("--profiles", StringComparison.Ordinal)
                   && extra.EndsWith("--smoke \"" + tmp + "\"", StringComparison.Ordinal), extra);

        string missing = Path.Combine(tmp, "missing", ProfileEditorLauncher.ExeName);
        Check.True(!ProfileEditorLauncher.TryLaunch(missing, Path.Combine(tmp, "profiles"), out string err),
            "缺失 exe 应 fail-soft 返回 false");
        Check.True(!string.IsNullOrEmpty(err) && err.Contains(ProfileEditorLauncher.ExeName, StringComparison.Ordinal),
            "错误信息应包含 exe 名：" + err);
    }

    [UnitTest]
    internal static void TouchGesturePrefs_ProfileMappingDefaultsAndToggles()
    {
        // 缺省：与旧 LoadTouchPrefs 的默认完全一致
        var def = TouchGesturePrefs.ResolveLegacy(null, null);
        Check.True(def.Enabled, "缺省应为手势档");
        Check.True(!def.SingleFingerRoam, "单指漫游默认关");
        Check.True(def.LongPressSelect, "长按选择默认开");
        Check.True(def.TwoFingerTapSelect, "两指轻点默认开");
        Check.True(def.TwoFingerHold, "两指长按默认开");
        Check.True(def.ThreeFingerErase, "三指擦默认开");
        Check.True(def.PalmErase, "手掌擦默认开");
        Check.Near(3f, def.PalmFactor, 1e-5f);

        // 旧 preferences 兼容：touch.mode=single 仍关总闸；palmLevel 档位沿用
        var legacySingle = TouchGesturePrefs.ResolveLegacy("single", "0");
        Check.True(!legacySingle.Enabled, "旧 touch.mode=single 应关手势");
        Check.Near(4f, legacySingle.PalmFactor, 1e-5f);
        Check.True(TouchGesturePrefs.ResolveLegacy(null, "2").Enabled, "旧默认档仍开手势");
        Check.Near(2f, TouchGesturePrefs.ResolveLegacy(null, "2").PalmFactor, 1e-5f);

        // 旧 legacy Profile 缺 gestures.*：回退旧 touch.mode / touch.palmLevel
        var legacyProfile = UiProfileMigration.MigrateLegacy("custom", null, null, out _);
        Check.True(!legacyProfile.Preferences.ContainsKey("gestures.mode"));
        var fromLegacy = TouchGesturePrefs.ResolveProfile(legacyProfile.Preferences, "single", "2");
        Check.True(!fromLegacy.Enabled, "legacy 缺键应回退旧 touch.mode=single");
        Check.Near(2f, fromLegacy.PalmFactor, 1e-5f);
        Check.True(TouchGesturePrefs.ResolveProfile(null, null, null).Enabled, "空偏好默认手势");

        // Profile 显式 gestures/1/1 覆盖旧 touch.mode=single
        var p = UiProfileTemplates.CreateDefault("math", "数学");
        var mapped = TouchGesturePrefs.ResolveProfile(p.Preferences, "single", null);
        Check.True(mapped.Enabled && mapped.ThreeFingerErase && mapped.PalmErase,
            "Profile gestures/1/1 应生效并覆盖旧 touch.mode");

        // gestures.mode=single 完全关掉手势
        p.Preferences["gestures.mode"] = "single";
        var single = TouchGesturePrefs.ResolveProfile(p.Preferences, null, null);
        Check.True(!single.Enabled, "gestures.mode=single 应关总闸");

        // "0" 只关对应开关，其余保持
        p = UiProfileTemplates.CreateDefault("math", "数学");
        p.Preferences["gestures.threeFingerErase"] = "0";
        var noThree = TouchGesturePrefs.ResolveProfile(p.Preferences, null, null);
        Check.True(noThree.Enabled && !noThree.ThreeFingerErase && noThree.PalmErase,
            "只关三指擦");
        p.Preferences["gestures.threeFingerErase"] = "1";
        p.Preferences["gestures.palmErase"] = "0";
        var noPalm = TouchGesturePrefs.ResolveProfile(p.Preferences, null, null);
        Check.True(noPalm.Enabled && noPalm.ThreeFingerErase && !noPalm.PalmErase,
            "只关手掌擦");

        // TouchGestures 判定：关三指擦后第三指不再判 Erase；字段默认与旧行为一致
        var touch = new TouchGestures { Enabled = true, ThreeFingerErase = false };
        Check.True(touch.PalmErase, "PalmErase 字段默认开");
        Check.Equal(TouchVerdict.Write, touch.Down(1, 0f, 0f, 0f, 0, 1f));
        Check.Equal(TouchVerdict.Gesture2, touch.Down(2, 100f, 0f, 0f, 0, 1f));
        Check.Equal(TouchVerdict.Ignore, touch.Down(3, 200f, 0f, 0f, 0, 1f));
        var touchOn = new TouchGestures { Enabled = true, ThreeFingerErase = true };
        touchOn.Down(1, 0f, 0f, 0f, 0, 1f);
        touchOn.Down(2, 100f, 0f, 0f, 0, 1f);
        Check.Equal(TouchVerdict.Erase, touchOn.Down(3, 200f, 0f, 0f, 0, 1f));
    }

    [UnitTest]
    internal static void TouchGesturePrefs_PinchAndMultiFingerMapping()
    {
        var def = TouchGesturePrefs.ResolveLegacy(null, null);
        Check.Equal(TwoFingerPinchAction.All, def.TwoFingerPinch, "双指捏合默认 All");
        Check.Equal(MultiFingerAction.Erase, def.ThreeFingerAction, "三指默认 Erase");
        Check.Equal(MultiFingerAction.Off, def.FourFingerAction, "四指默认 Off");
        Check.True(def.PalmErase, "手掌大面积擦默认开");
        Check.True(def.ThreeFingerErase, "兼容属性 ThreeFingerErase = 三指 Erase");
        Check.Equal(0, (int)TwoFingerPinchAction.All);
        Check.Equal(1, (int)TwoFingerPinchAction.SelectionOnly);
        Check.Equal(2, (int)TwoFingerPinchAction.Off);
        Check.Equal(0, (int)MultiFingerAction.Off);
        Check.Equal(1, (int)MultiFingerAction.Erase);
        Check.Equal(2, (int)MultiFingerAction.Select);
        Check.Equal(3, (int)MultiFingerAction.Radial);

        // 逐字段解析（含大小写 / 未知值回退）
        var p = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TouchGesturePrefs.TwoFingerPinchKey] = "selection",
            [TouchGesturePrefs.ThreeFingerKey] = "radial",
            [TouchGesturePrefs.FourFingerKey] = "select",
            [TouchGesturePrefs.PalmEraseKey] = "0",
        };
        var cfg = TouchGesturePrefs.ResolveProfile(p, null, null);
        Check.Equal(TwoFingerPinchAction.SelectionOnly, cfg.TwoFingerPinch, "twoFingerPinch=selection");
        Check.Equal(MultiFingerAction.Radial, cfg.ThreeFingerAction, "threeFinger=radial");
        Check.Equal(MultiFingerAction.Select, cfg.FourFingerAction, "fourFinger=select");
        Check.True(!cfg.PalmErase, "palmErase=0 关闭");
        Check.True(!cfg.ThreeFingerErase, "兼容属性三指非 Erase 时为 false");

        p = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TouchGesturePrefs.TwoFingerPinchKey] = "bogus",
            [TouchGesturePrefs.ThreeFingerKey] = "nonsense",
            [TouchGesturePrefs.FourFingerKey] = "nonsense",
            [TouchGesturePrefs.PalmEraseKey] = "1",
        };
        cfg = TouchGesturePrefs.ResolveProfile(p, null, null);
        Check.Equal(TwoFingerPinchAction.All, cfg.TwoFingerPinch, "捏合未知值回退 All");
        Check.Equal(MultiFingerAction.Erase, cfg.ThreeFingerAction, "三指未知值回退 Erase");
        Check.Equal(MultiFingerAction.Off, cfg.FourFingerAction, "四指未知值回退 Off");
        Check.True(cfg.PalmErase, "palmErase=1 开启");

        p = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TouchGesturePrefs.TwoFingerPinchKey] = "off",
            [TouchGesturePrefs.ThreeFingerKey] = "off",
            [TouchGesturePrefs.FourFingerKey] = "erase",
        };
        cfg = TouchGesturePrefs.ResolveProfile(p, null, null);
        Check.Equal(TwoFingerPinchAction.Off, cfg.TwoFingerPinch, "twoFingerPinch=off");
        Check.Equal(MultiFingerAction.Off, cfg.ThreeFingerAction, "threeFinger=off");
        Check.Equal(MultiFingerAction.Erase, cfg.FourFingerAction, "fourFinger=erase");

        // 旧 gestures.threeFingerErase 向后兼容：新键缺省时 "0" → Off，其余 → Erase；新键存在时以新键为准
        var legacyOff = TouchGesturePrefs.ResolveProfile(new Dictionary<string, string>
        {
            [TouchGesturePrefs.ThreeFingerEraseKey] = "0",
        }, null, null);
        Check.Equal(MultiFingerAction.Off, legacyOff.ThreeFingerAction, "旧 threeFingerErase=0 → Off");
        Check.True(!legacyOff.ThreeFingerErase, "旧键关闭时兼容属性为 false");
        var legacyOn = TouchGesturePrefs.ResolveProfile(new Dictionary<string, string>
        {
            [TouchGesturePrefs.ThreeFingerEraseKey] = "1",
        }, null, null);
        Check.Equal(MultiFingerAction.Erase, legacyOn.ThreeFingerAction, "旧 threeFingerErase=1 → Erase");
        var newWins = TouchGesturePrefs.ResolveProfile(new Dictionary<string, string>
        {
            [TouchGesturePrefs.ThreeFingerKey] = "select",
            [TouchGesturePrefs.ThreeFingerEraseKey] = "0",
        }, null, null);
        Check.Equal(MultiFingerAction.Select, newWins.ThreeFingerAction, "新三指键优先于旧键");
        Check.Equal(MultiFingerAction.Off,
            TouchGesturePrefs.Resolve("gestures", "0", null, null, null).ThreeFingerAction,
            "旧 Resolve 重载 threeFingerErase=0 → Off");
    }

    [UnitTest]
    internal static void TouchGesturePrefs_PinchAndMultiFingerRoundTripAndCycles()
    {
        // Store ↔ Resolve 往返（全部枚举值）
        foreach (var a in new[]
        {
            TwoFingerPinchAction.All, TwoFingerPinchAction.SelectionOnly, TwoFingerPinchAction.Off,
        })
        {
            var round = TouchGesturePrefs.ResolveProfile(new Dictionary<string, string>
            {
                [TouchGesturePrefs.TwoFingerPinchKey] = TouchGesturePrefs.Store(a),
            }, null, null);
            Check.Equal(a, round.TwoFingerPinch, $"捏合 Store 往返 {a}");
        }
        foreach (var a in new[]
        {
            MultiFingerAction.Off, MultiFingerAction.Erase, MultiFingerAction.Select, MultiFingerAction.Radial,
        })
        {
            var roundThree = TouchGesturePrefs.ResolveProfile(new Dictionary<string, string>
            {
                [TouchGesturePrefs.ThreeFingerKey] = TouchGesturePrefs.Store(a),
            }, null, null);
            Check.Equal(a, roundThree.ThreeFingerAction, $"三指 Store 往返 {a}");
            var roundFour = TouchGesturePrefs.ResolveProfile(new Dictionary<string, string>
            {
                [TouchGesturePrefs.FourFingerKey] = TouchGesturePrefs.Store(a),
            }, null, null);
            Check.Equal(a, roundFour.FourFingerAction, $"四指 Store 往返 {a}");
        }
        Check.Equal("all", TouchGesturePrefs.Store(TwoFingerPinchAction.All));
        Check.Equal("selection", TouchGesturePrefs.Store(TwoFingerPinchAction.SelectionOnly));
        Check.Equal("off", TouchGesturePrefs.Store(TwoFingerPinchAction.Off));
        Check.Equal("erase", TouchGesturePrefs.Store(MultiFingerAction.Erase));
        Check.Equal("select", TouchGesturePrefs.Store(MultiFingerAction.Select));
        Check.Equal("radial", TouchGesturePrefs.Store(MultiFingerAction.Radial));
        Check.Equal("off", TouchGesturePrefs.Store(MultiFingerAction.Off));

        // 循环顺序：捏合 All → SelectionOnly → Off → All；多指 Off → Erase → Select → Radial → Off
        Check.Equal(TwoFingerPinchAction.SelectionOnly,
            TouchGesturePrefs.NextTwoFingerPinch(TwoFingerPinchAction.All));
        Check.Equal(TwoFingerPinchAction.Off,
            TouchGesturePrefs.NextTwoFingerPinch(TwoFingerPinchAction.SelectionOnly));
        Check.Equal(TwoFingerPinchAction.All,
            TouchGesturePrefs.NextTwoFingerPinch(TwoFingerPinchAction.Off));
        var cycle = MultiFingerAction.Off;
        var seen = new List<MultiFingerAction>();
        for (int i = 0; i < 4; i++)
        {
            cycle = TouchGesturePrefs.NextMultiFingerAction(cycle);
            seen.Add(cycle);
        }
        Check.Equal(MultiFingerAction.Erase, seen[0]);
        Check.Equal(MultiFingerAction.Select, seen[1]);
        Check.Equal(MultiFingerAction.Radial, seen[2]);
        Check.Equal(MultiFingerAction.Off, seen[3]);
        Check.Equal(MultiFingerAction.Erase,
            TouchGesturePrefs.NextMultiFingerAction(MultiFingerAction.Off),
            "四指默认 Off 点一下 → Erase");
        Check.Equal(MultiFingerAction.Select,
            TouchGesturePrefs.NextMultiFingerAction(MultiFingerAction.Erase),
            "三指默认 Erase 点一下 → Select");
    }

    [UnitTest]
    internal static void TouchGesturePrefs_ThreeFourFingerDownVerdicts()
    {
        // TouchGestures 判定：三指 / 四指时间窗映射
        var tThreeOffFourErase = new TouchGestures
        {
            Enabled = true, ThreeFingerAction = MultiFingerAction.Off,
            FourFingerAction = MultiFingerAction.Erase,
        };
        Check.Equal(TouchVerdict.Write, tThreeOffFourErase.Down(1, 0f, 0f, 0f, 0, 1f));
        Check.Equal(TouchVerdict.Gesture2, tThreeOffFourErase.Down(2, 100f, 0f, 0f, 0, 1f));
        Check.Equal(TouchVerdict.Ignore, tThreeOffFourErase.Down(3, 200f, 0f, 0f, 0, 1f));
        Check.Equal(TouchVerdict.Erase, tThreeOffFourErase.Down(4, 300f, 0f, 0f, 0, 1f));

        var tBothErase = new TouchGestures
        {
            Enabled = true, ThreeFingerAction = MultiFingerAction.Erase,
            FourFingerAction = MultiFingerAction.Erase,
        };
        tBothErase.Down(1, 0f, 0f, 0f, 0, 1f);
        tBothErase.Down(2, 100f, 0f, 0f, 0, 1f);
        Check.Equal(TouchVerdict.Erase, tBothErase.Down(3, 200f, 0f, 0f, 0, 1f));
        Check.Equal(TouchVerdict.Erase, tBothErase.Down(4, 300f, 0f, 0f, 0, 1f),
            "三指四指都擦时第 4 指仍返回 Erase");

        var tThreeSelectFourErase = new TouchGestures
        {
            Enabled = true, ThreeFingerAction = MultiFingerAction.Select,
            FourFingerAction = MultiFingerAction.Erase,
        };
        tThreeSelectFourErase.Down(1, 0f, 0f, 0f, 0, 1f);
        tThreeSelectFourErase.Down(2, 100f, 0f, 0f, 0, 1f);
        Check.Equal(TouchVerdict.Select, tThreeSelectFourErase.Down(3, 200f, 0f, 0f, 0, 1f));
        Check.Equal(TouchVerdict.Erase, tThreeSelectFourErase.Down(4, 300f, 0f, 0f, 0, 1f),
            "三指选框选 + 四指选擦 → 150ms 内第 4 指升级擦");

        var tThreeSelectFourOff = new TouchGestures
        {
            Enabled = true, ThreeFingerAction = MultiFingerAction.Select,
            FourFingerAction = MultiFingerAction.Off,
        };
        tThreeSelectFourOff.Down(1, 0f, 0f, 0f, 0, 1f);
        tThreeSelectFourOff.Down(2, 100f, 0f, 0f, 0, 1f);
        Check.Equal(TouchVerdict.Select, tThreeSelectFourOff.Down(3, 200f, 0f, 0f, 0, 1f));
        Check.Equal(TouchVerdict.Ignore, tThreeSelectFourOff.Down(4, 300f, 0f, 0f, 0, 1f),
            "四指关时第 4 指只并入三指会话");

        var tDisabled = new TouchGestures
        {
            Enabled = false, ThreeFingerAction = MultiFingerAction.Erase,
            FourFingerAction = MultiFingerAction.Erase,
        };
        tDisabled.Down(1, 0f, 0f, 0f, 0, 1f);
        tDisabled.Down(2, 100f, 0f, 0f, 0, 1f);
        Check.Equal(TouchVerdict.Ignore, tDisabled.Down(3, 200f, 0f, 0f, 0, 1f));
        Check.Equal(TouchVerdict.Ignore, tDisabled.Down(4, 300f, 0f, 0f, 0, 1f),
            "仅单指书写档下第 3/4 指一律 Ignore");
    }

    [UnitTest]
    internal static void TouchGesturePrefs_WheelAndTwoFingerModeMapping()
    {
        // 缺省：PPT 滚轮翻页，白板 / 桌面滚轮与双指纵滑滚动，双指横滑 / 呼出盘 / 长按开
        var def = TouchGesturePrefs.ResolveLegacy(null, null);
        Check.Equal(WheelAction.PageFlip, def.WheelPpt, "PPT 滚轮默认翻页");
        Check.Equal(WheelAction.Scroll, def.WheelBoard, "白板滚轮默认滚动");
        Check.Equal(WheelAction.Scroll, def.WheelDesktop, "桌面滚轮默认滚动");
        Check.Equal(TwoFingerVerticalAction.Scroll, def.TwoFingerVerticalAnno, "PPT/桌面双指纵滑默认滚动");
        Check.Equal(TwoFingerVerticalAction.Scroll, def.TwoFingerVerticalBoard, "白板/PDF 双指纵滑默认滚动");
        Check.True(def.TwoFingerHorizontalFlip, "双指横滑默认开");
        Check.True(def.TwoFingerRadial, "双指呼出盘默认开");
        Check.True(def.TwoFingerTapSelect && def.TwoFingerHold, "呼出盘同步驱动轻点与长按");
        Check.True(def.LongPressSelect, "单指长按默认开");
        Check.Equal(0, (int)WheelAction.Scroll);
        Check.Equal(1, (int)WheelAction.PageFlip);
        Check.Equal(2, (int)WheelAction.Off);
        Check.Equal(0, (int)TwoFingerVerticalAction.Scroll);
        Check.Equal(1, (int)TwoFingerVerticalAction.PageFlip);
        Check.Equal(2, (int)TwoFingerVerticalAction.Off);

        // 全部新键解析（含枚举字符串与 "1"/"0"）
        var p = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TouchGesturePrefs.WheelPptKey] = "scroll",
            [TouchGesturePrefs.WheelBoardKey] = "page",
            [TouchGesturePrefs.WheelDesktopKey] = "off",
            [TouchGesturePrefs.TwoFingerVerticalAnnoKey] = "page",
            [TouchGesturePrefs.TwoFingerVerticalBoardKey] = "off",
            [TouchGesturePrefs.TwoFingerHorizontalKey] = "0",
            [TouchGesturePrefs.TwoFingerRadialKey] = "0",
            [TouchGesturePrefs.LongPressKey] = "0",
            [TouchGesturePrefs.ThreeFingerEraseKey] = "0",
            [TouchGesturePrefs.ModeKey] = "single",
        };
        var cfg = TouchGesturePrefs.ResolveProfile(p, "gestures", null);
        Check.True(!cfg.Enabled, "gestures.mode=single 关总闸");
        Check.Equal(WheelAction.Scroll, cfg.WheelPpt);
        Check.Equal(WheelAction.PageFlip, cfg.WheelBoard);
        Check.Equal(WheelAction.Off, cfg.WheelDesktop);
        Check.Equal(TwoFingerVerticalAction.PageFlip, cfg.TwoFingerVerticalAnno);
        Check.Equal(TwoFingerVerticalAction.Off, cfg.TwoFingerVerticalBoard);
        Check.True(!cfg.TwoFingerHorizontalFlip, "twoFingerHorizontal=0 关闭");
        Check.True(!cfg.TwoFingerRadial && !cfg.TwoFingerTapSelect && !cfg.TwoFingerHold,
            "twoFingerRadial=0 同时关闭轻点与长按");
        Check.True(!cfg.LongPressSelect && !cfg.ThreeFingerErase, "longPress=0 / threeFingerErase=0");

        // 反向值与未知值回退默认；桌面滚轮不接受 page
        p = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TouchGesturePrefs.WheelPptKey] = "off",
            [TouchGesturePrefs.WheelBoardKey] = "bogus",
            [TouchGesturePrefs.WheelDesktopKey] = "page",
            [TouchGesturePrefs.TwoFingerVerticalAnnoKey] = "scroll",
            [TouchGesturePrefs.TwoFingerVerticalBoardKey] = "page",
            [TouchGesturePrefs.TwoFingerHorizontalKey] = "1",
            [TouchGesturePrefs.TwoFingerRadialKey] = "1",
            [TouchGesturePrefs.LongPressKey] = "1",
        };
        cfg = TouchGesturePrefs.ResolveProfile(p, null, null);
        Check.Equal(WheelAction.Off, cfg.WheelPpt);
        Check.Equal(WheelAction.Scroll, cfg.WheelBoard, "未知白板滚轮回退默认滚动");
        Check.Equal(WheelAction.Scroll, cfg.WheelDesktop, "桌面滚轮 page 非法回退滚动");
        Check.Equal(TwoFingerVerticalAction.Scroll, cfg.TwoFingerVerticalAnno);
        Check.Equal(TwoFingerVerticalAction.PageFlip, cfg.TwoFingerVerticalBoard);
        Check.True(cfg.TwoFingerHorizontalFlip && cfg.TwoFingerRadial && cfg.TwoFingerTapSelect
                   && cfg.TwoFingerHold && cfg.LongPressSelect);

        // 枚举往返 + 循环顺序
        foreach (var a in new[] { WheelAction.PageFlip, WheelAction.Scroll, WheelAction.Off })
            Check.Equal(a, TouchGesturePrefs.NextWheelPpt(TouchGesturePrefs.NextWheelPpt(
                TouchGesturePrefs.NextWheelPpt(a))));
        Check.Equal(WheelAction.Scroll, TouchGesturePrefs.NextWheelPpt(WheelAction.PageFlip));
        Check.Equal(WheelAction.PageFlip, TouchGesturePrefs.NextWheelBoard(WheelAction.Scroll));
        Check.Equal(WheelAction.Scroll, TouchGesturePrefs.NextWheelDesktop(WheelAction.Off));
        Check.Equal(TwoFingerVerticalAction.PageFlip,
            TouchGesturePrefs.NextTwoFingerVertical(TwoFingerVerticalAction.Scroll));
        Check.Equal("page", TouchGesturePrefs.Store(WheelAction.PageFlip));
        Check.Equal("off", TouchGesturePrefs.Store(TwoFingerVerticalAction.Off));
        Check.Equal(WheelAction.PageFlip,
            TouchGesturePrefs.ResolveProfile(new Dictionary<string, string>
            {
                [TouchGesturePrefs.WheelPptKey] = TouchGesturePrefs.Store(WheelAction.PageFlip),
            }, null, null).WheelPpt);

        // 新字段默认与旧行为一致 + 二指全关时 Down 仍返回 Ignore（四指/两指判定不受影响）
        var tg = new TouchGestures { Enabled = true, TwoFingerRadial = false,
            TwoFingerTapSelect = false, TwoFingerHold = false,
            TwoFingerVerticalAnno = TwoFingerVerticalAction.Off };
        tg.Down(1, 0f, 0f, 0f, 0, 1f);
        Check.Equal(TouchVerdict.Ignore, tg.Down(2, 100f, 0f, 0f, 0, 1f, suppressTwoFinger: true));
        Check.True(!tg.HasTwoFingerAction(false, false, false, true),
            "桌面纵滑/横滑/呼出盘全关时无可用双指动作");
        Check.True(tg.HasTwoFingerAction(false, true, false, true),
            "PPT 横滑开着时仍有可用双指动作");
    }

    [UnitTest]
    internal static void UiProfileStartup_PrioritiesAndLegacyMtime()
    {
        string id = UiProfileStartup.PickId("math", true, "chinese", true, true,
                                            out var source);
        Check.Equal("math", id);
        Check.True(source == UiProfileResolutionSource.RequestedArgument, source.ToString());

        id = UiProfileStartup.PickId("missing", false, "chinese", true, true, out source);
        Check.Equal("chinese", id);
        Check.True(source == UiProfileResolutionSource.ActiveFile, source.ToString());

        id = UiProfileStartup.PickId("missing", false, "broken", false, true, out source);
        Check.Equal("legacy", id);
        Check.True(source == UiProfileResolutionSource.Legacy, source.ToString());

        id = UiProfileStartup.PickId(null, false, "", false, false, out source);
        Check.Equal("legacy", id);
        Check.True(source == UiProfileResolutionSource.Created, source.ToString());

        // id 会被收敛到安全文件名（和 Store 用同一个 SanitizeId）
        id = UiProfileStartup.PickId("../math", true, "", false, false, out source);
        Check.Equal("math", id);

        var newerSettings = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
        var olderProfile = newerSettings.AddMinutes(-1);
        Check.True(UiProfileStartup.ShouldApplyMainBar("math", UiProfileResolutionSource.ActiveFile,
                                                       newerSettings, olderProfile),
                   "非 legacy 的用户 Profile 始终以其主条为准");
        Check.True(!UiProfileStartup.ShouldApplyMainBar("legacy", UiProfileResolutionSource.ActiveFile,
                                                        newerSettings, olderProfile),
                   "legacy 自动回退时旧 prefs 较新则保留旧外观");
        Check.True(UiProfileStartup.ShouldApplyMainBar("legacy", UiProfileResolutionSource.ActiveFile,
                                                       olderProfile, newerSettings),
                   "legacy 不旧于 settings 时可接管");
        Check.True(UiProfileStartup.ShouldApplyMainBar("legacy", UiProfileResolutionSource.RequestedArgument,
                                                       newerSettings, olderProfile),
                   "显式 --profile legacy 不受 mtime 兼容规则拦截");
    }

    [UnitTest]
    internal static void ProfileHandoff_DecodesAndGateBlocksRiskyStates()
    {
        Check.True(ProfileHandoff.TryDecodeFile(ProfileHandoff.FileMagic, @"C:\a.pdf", out string file));
        Check.Equal(@"C:\a.pdf", file);
        Check.True(!ProfileHandoff.TryDecodeFile(ProfileHandoff.ProfileMagic, @"C:\a.pdf", out _),
                   "magic 不匹配不接文件");
        Check.True(!ProfileHandoff.TryDecodeFile(ProfileHandoff.FileMagic, "", out _), "空路径不接");

        Check.True(ProfileHandoff.TryDecodeProfile(ProfileHandoff.ProfileMagic, "  math  ", out string id));
        Check.Equal("math", id);
        Check.True(!ProfileHandoff.TryDecodeProfile(ProfileHandoff.FileMagic, "math", out _),
                   "magic 不匹配不切 Profile");
        Check.True(!ProfileHandoff.TryDecodeProfile(ProfileHandoff.ProfileMagic, "   ", out _), "空 id 不接");

        Check.True(ProfileSwitchGate.CanSwitchNow(new ProfileSwitchConditions(), out string reason), reason);
        Check.Equal("", reason);
        bool blocked(ProfileSwitchConditions c) => !ProfileSwitchGate.CanSwitchNow(c, out string why)
                                                  && !string.IsNullOrEmpty(why);
        Check.True(blocked(new ProfileSwitchConditions { Drawing = true }), "书写中暂缓");
        Check.True(blocked(new ProfileSwitchConditions { UiCapturing = true }), "界面捕获中暂缓");
        Check.True(blocked(new ProfileSwitchConditions { TextEditing = true }), "文本编辑中暂缓");
        Check.True(blocked(new ProfileSwitchConditions { CaptureActive = true }), "截图中暂缓");
        Check.True(blocked(new ProfileSwitchConditions { ColorPickActive = true }), "吸管中暂缓");
        Check.True(blocked(new ProfileSwitchConditions { LibraryPlacement = true }), "收藏落点中暂缓");
        Check.True(blocked(new ProfileSwitchConditions { ReplayPlaying = true }), "回放中暂缓");
    }


    private static string FirstError(UiValidationResult r)
    {
        foreach (var i in r.Issues) return $"[{i.Severity}/{i.Code}] {i.Message}";
        return "(none)";
    }
}
