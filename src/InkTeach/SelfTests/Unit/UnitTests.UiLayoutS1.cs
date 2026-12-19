// [职责] S1 布局精修单测：竖条尺寸/文字默认、副栏纯图标紧凑与条目收紧、竖条跟随贴边。
// [测试] --unittest UiProfile / UiLayout
using System;
using System.Collections.Generic;
using InkUi;

namespace InkTeach;

internal static class UnitTestsUiLayoutS1
{
    [UnitTest]
    internal static void UiProfile_VerticalBarSizeAndOverflow()
    {
        var ctx = new UiLayoutContext();
        var p = UiProfileTemplates.CreateMinimal("v", "竖条");
        p.Surfaces["mainBar"].Template = "bar.vertical";
        p.Surfaces["mainBar"].ShowLabels = true;

        UiLayoutSolver.MainBarSize(p.Surfaces["mainBar"], ctx, out float w, out float h);
        Check.Near(64f, w, 0.01f);
        Check.Near(341f, h, 0.01f); // 16 + 5*54 + (17+17+4+17)
        Check.True(!UiProfileValidator.Validate(p, ctx).Has("mainBar.overflow"),
            $"默认 720 高不应报竖条溢出：{FirstError(UiProfileValidator.Validate(p, ctx))}");

        p.Surfaces["mainBar"].ShowLabels = false;
        UiLayoutSolver.MainBarSize(p.Surfaces["mainBar"], ctx, out float w2, out float h2);
        Check.Near(60f, w2, 0.01f);
        Check.Near(311f, h2, 0.01f); // 16 + 5*48 + (17+17+4+17)

        p.Surfaces["mainBar"].ShowLabels = true;
        var small = new UiLayoutContext { WorkHeight = 300f }; // 可用高 300 - 2*16 = 268 < 341
        Check.True(UiProfileValidator.Validate(p, small).Has("mainBar.overflow"), "竖条高度超限应报 mainBar.overflow");
    }

    [UnitTest]
    internal static void UiProfile_ShowLabelsDefaults()
    {
        var legacy = UiProfileMigration.MigrateLegacy(null, null, null, out _);
        Check.True(!legacy.Surfaces["mainBar"].ShowLabels, "legacy 迁移主栏应纯图标（ShowLabels=false）");
        var def = UiProfileTemplates.CreateDefault();
        Check.True(def.Surfaces["mainBar"].ShowLabels, "CreateDefault 主栏应带文字（ShowLabels=true）");
        var mini = UiProfileTemplates.CreateMinimal();
        Check.True(!mini.Surfaces["mainBar"].ShowLabels, "CreateMinimal 主栏应纯图标（ShowLabels=false）");
    }

    [UnitTest]
    internal static void UiProfile_SecondaryIconOnlyCompactAndIndependentAnchor()
    {
        var ctx = new UiLayoutContext
        {
            MainBarHeight = Tokens.BarHeight,
            TileWidth = Tokens.Button, TileHeight = 44f,
            Gap = Tokens.GapInGroup, GridPad = Tokens.BarPad,
        };
        var cfg = new UiSurfaceConfig
        {
            Id = "secondaryBar", Enabled = true, ShowLabels = false, AutoColumns = true,
            Placement = new UiPlacement { Anchor = "topRight", OffsetX = 16f, OffsetY = 16f, AttachTo = "" },
            Items = new List<string> { UiActionIds.ToolPen, UiActionIds.ToolLaser, UiActionIds.ToolText },
        };
        UiLayoutSolver.SecondaryTileSize(cfg, ctx, out float tw, out float th);
        Check.Near(48f, tw, 0.01f);
        Check.Near(44f, th, 0.01f);

        var solved = UiLayoutSolver.SolveSecondaryRect(cfg, default, ctx, hasParent: false);
        Check.Equal(3, solved.Columns);              // 3 项按条目收紧成 3 列，不再是最大 6 列
        Check.Equal(1, solved.Rows);
        Check.Near(168f, solved.Rect.Width, 0.01f);  // 3*48 + 2*4 + 16
        Check.Near(60f, solved.Rect.Height, 0.01f);  // 44 + 16（与主栏纯图标 60 等高）
        Check.Near(1096f, solved.Rect.MinX, 0.01f);  // 1280 - 16 - 168
        Check.Near(16f, solved.Rect.MinY, 0.01f);
    }

    [UnitTest]
    internal static void UiProfile_SecondaryNarrowerThanMaxColumns()
    {
        var ctx = new UiLayoutContext
        {
            MainBarHeight = Tokens.BarHeight,
            TileWidth = Tokens.Button, TileHeight = 44f,
            Gap = Tokens.GapInGroup, GridPad = Tokens.BarPad,
        };
        var cfg = new UiSurfaceConfig
        {
            Id = "secondaryBar", Enabled = true, ShowLabels = false, AutoColumns = true,
            Placement = new UiPlacement { Anchor = "bottomCenter", AttachTo = "mainBar", Side = "top", Gap = 8f },
            Items = new List<string>
            {
                UiActionIds.ToolHighlighter, UiActionIds.ToolLaser, UiActionIds.ToolText, UiActionIds.ActionUndo,
            },
        };
        var parent = new UiRect(300f, 664f, 900f, 720f);
        var solved = UiLayoutSolver.SolveSecondaryRect(cfg, parent, ctx);
        Check.Equal(4, solved.Columns);              // 4 项 → 4 列 1 行，不留右侧两列空白
        Check.Equal(1, solved.Rows);
        Check.Near(220f, solved.Rect.Width, 0.01f);  // 4*48 + 3*4 + 16
        Check.Near(60f, solved.Rect.Height, 0.01f);  // 44 + 16

        // 满列时仍优先单行（cols == count，不再被 5/6 列上限强行折行）
        for (int i = 0; i < 8; i++) cfg.Items.Add(UiActionIds.ToolPen);
        var full = UiLayoutSolver.SolveSecondaryRect(cfg, parent, ctx);
        Check.Equal(12, full.Columns);
        Check.Equal(1, full.Rows);
        Check.Near(636f, full.Rect.Width, 0.01f);   // 12*48 + 11*4 + 16
        Check.Equal(20, UiLayoutSolver.SecondaryCapacity(ctx));

        // 超窄屏才自动折行（fitCols 变小）
        var narrow = new UiLayoutContext
        {
            WorkWidth = 400f, WorkHeight = 400f,
            MainBarHeight = Tokens.BarHeight,
            TileWidth = Tokens.Button, TileHeight = 44f,
            Gap = Tokens.GapInGroup, GridPad = Tokens.BarPad,
        };
        var folded = UiLayoutSolver.SolveSecondaryRect(cfg, parent, narrow);
        Check.Equal(6, folded.Columns);
        Check.Equal(2, folded.Rows);
    }

    [UnitTest]
    internal static void UiProfile_PlaceAttachedFollowsVerticalBar()
    {
        var ctx = new UiLayoutContext();
        var pl = new UiPlacement { Side = "auto", Gap = 8f };
        // 竖条在右半屏 → 副栏自动放左侧
        var rightParent = new UiRect(1100f, 100f, 1156f, 500f);
        var left = UiLayoutSolver.PlaceAttached(rightParent, pl, 200f, 120f, ctx);
        Check.Near(892f, left.MinX, 0.01f);           // 1100 - 8 - 200
        Check.Near(240f, left.MinY, 0.01f);           // (100+500-120)/2
        // 竖条在左半屏 → 副栏自动放右侧
        var leftParent = new UiRect(24f, 100f, 80f, 500f);
        var right = UiLayoutSolver.PlaceAttached(leftParent, pl, 200f, 120f, ctx);
        Check.Near(88f, right.MinX, 0.01f);           // 80 + 8
        Check.Near(240f, right.MinY, 0.01f);
    }

    [UnitTest]
    internal static void UiLayoutSolver_SolveSecondaryRect_VerticalParentStacksColumns()
    {
        var ctx = new UiLayoutContext
        {
            MainBarHeight = Tokens.BarHeight,
            TileWidth = Tokens.Button, TileHeight = 44f,
            Gap = Tokens.GapInGroup, GridPad = Tokens.BarPad,
        };
        var cfg = new UiSurfaceConfig
        {
            Id = "secondaryBar", Enabled = true, ShowLabels = false, AutoColumns = true,
            Placement = new UiPlacement { AttachTo = "mainBar", Side = "auto", Gap = 8f },
            Items = new List<string>
            {
                UiActionIds.ToolHighlighter, UiActionIds.ToolLaser, UiActionIds.ToolText, UiActionIds.ActionUndo,
            },
        };
        // 竖条父矩形（靠右）→ 紧贴内侧 1 竖列 4 行
        var vertParent = new UiRect(1100f, 100f, 1156f, 500f);
        var four = UiLayoutSolver.SolveSecondaryRect(cfg, vertParent, ctx);
        Check.Equal(1, four.Columns);
        Check.Equal(4, four.Rows);
        Check.Near(64f, four.Rect.Width, 0.01f);
        Check.Near(204f, four.Rect.Height, 0.01f);
        Check.Near(1028f, four.Rect.MinX, 0.01f);   // 1100 - 8 - 64
        Check.Near(198f, four.Rect.MinY, 0.01f);    // (100+500-204)/2

        // 11 项在 14 行上限内仍为 1 竖列 11 行（新紧凑格高 44）
        for (int i = 0; i < 7; i++) cfg.Items.Add(UiActionIds.ToolPen);
        var eleven = UiLayoutSolver.SolveSecondaryRect(cfg, vertParent, ctx);
        Check.Equal(1, eleven.Columns);
        Check.Equal(11, eleven.Rows);
        Check.Near(64f, eleven.Rect.Width, 0.01f);
        Check.Near(540f, eleven.Rect.Height, 0.01f);

        // 横条父矩形 → 仍横排（4 项 4 列 1 行）
        cfg.Items.RemoveRange(4, 7);
        var horizParent = new UiRect(300f, 664f, 900f, 720f);
        var horiz = UiLayoutSolver.SolveSecondaryRect(cfg, horizParent, ctx);
        Check.Equal(4, horiz.Columns);
        Check.Equal(1, horiz.Rows);
        Check.Near(220f, horiz.Rect.Width, 0.01f);
        Check.Near(60f, horiz.Rect.Height, 0.01f);
    }

    private static string FirstError(UiValidationResult r)
    {
        foreach (var i in r.Issues) return $"[{i.Severity}/{i.Code}] {i.Message}";
        return "(none)";
    }
}
