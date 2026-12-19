// [职责] 阶段 4-1 呼出盘目录 / 小白点纯逻辑单测。
// [测试] --unittest RadialDot
using System;
using System.Numerics;
using InkEngine;
using InkUi;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsRadialDot
{
    private static RectF Screen(float x, float y, float w, float h)
        => new() { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };

    [UnitTest]
    internal static void RadialIcons_AllSharedActionsMappedToMainAtlas()
    {
        bool sawBoard = false, sawLaser = false;
        foreach (var item in RadialCatalog.Candidates)
        {
            if (item.Id == "mode.board") sawBoard = true;
            if (item.Id == "tool.laser") sawLaser = true;
            if (item.Id is "page.prev" or "page.next") continue;

            bool covered = item.Id is "mode.board" or "tool.laser"
                || (IconAtlas.RadialActionToAtlasName(item.Id, false) != null
                    && IconAtlas.RadialActionToAtlasName(item.Id, true) != null);
            Check.True(covered, $"呼出盘动作 {item.Id} 在 IconAtlas.DrawRadialAction 没有主栏同源绘制");
        }
        Check.True(sawBoard, "候选池应包含 mode.board（白板同源图标）");
        Check.True(sawLaser, "候选池应包含 tool.laser（激光笔同源图标）");

        // 白板 / 激光走主栏专用绘制分支；其余动作走图标名映射。
        Check.Equal(null, IconAtlas.RadialActionToAtlasName("not.real.id", false));
    }

    [UnitTest]
    internal static void RadialDot_Catalog_DefaultMatchesLegacyAndRoundTrips()
    {
        var ids = RadialCatalog.CloneDefault();
        Check.Equal(RadialCatalog.SectorCount, ids.Length);
        for (int i = 0; i < RadialCatalog.SectorCount; i++)
        {
            var id = ids[i];
            Check.True(RadialCatalog.IsKnown(id), $"默认扇区 ID 不在候选池：{id}");
            Check.Equal(global::InkEngine.InkEngine.RadialSectorNames[i], RadialCatalog.LabelOf(id),
                $"第 {i} 槽名称不一致");
        }

        // 扇区短标签：候选池全部非空且 ≤3 字；未知 ID 回退 LabelOf。
        foreach (var item in RadialCatalog.Candidates)
        {
            string shortLabel = RadialCatalog.ShortLabelOf(item.Id);
            Check.True(!string.IsNullOrEmpty(shortLabel) && shortLabel.Length <= 3,
                $"短标签为空或超过 3 字：{item.Id} -> 「{shortLabel}」");
        }
        Check.Equal(RadialCatalog.LabelOf("not.real.id"), RadialCatalog.ShortLabelOf("not.real.id"));

        Check.True(RadialCatalog.IsDefault(ids));
        Check.Equal(null, RadialCatalog.SerializeSectors(ids));
        Check.Equal(null, RadialCatalog.SerializeSectors(RadialCatalog.ParseSectors(null)));

        var custom = (string[])ids.Clone();
        custom[0] = "tool.pen";
        custom[3] = "tool.laser";
        custom[7] = "page.next";
        string raw = RadialCatalog.SerializeSectors(custom);
        Check.True(raw != null, "自定义配置不应序列化为 null");
        var back = RadialCatalog.ParseSectors(raw);
        for (int i = 0; i < RadialCatalog.SectorCount; i++)
            Check.Equal(custom[i], back[i]);
        Check.True(!RadialCatalog.IsDefault(back), "自定义配置不应被判为默认");
    }

    [UnitTest]
    internal static void RadialDot_Catalog_ClampCenter_KeepsAll8SectorsInScreen()
    {
        Check.Near(108f, global::InkEngine.InkEngine.RadialRadiusLogical, 0.001f);
        var screen = Screen(0f, 0f, 1920f, 1080f);
        foreach (float dpi in new[] { 1f, 1.25f })
        {
            float r = global::InkEngine.InkEngine.RadialRadiusLogical * dpi;
            float hintPad = 24f * dpi;
            var points = new[]
            {
                (0f, 0f), (1920f, 0f), (0f, 1080f), (1920f, 1080f),
                (960f, 0f), (0f, 540f), (1920f, 540f), (960f, 1080f),
            };
            foreach (var (px, py) in points)
            {
                var c = RadialCatalog.ClampRadialCenter(px, py, screen, dpi);
                Check.True(c.X - r >= screen.MinX - 0.01f && c.X + r <= screen.MaxX + 0.01f,
                    $"dpi={dpi} 点({px},{py}) 盘左右越界：cx={c.X}");
                Check.True(c.Y - r >= screen.MinY - 0.01f,
                    $"dpi={dpi} 点({px},{py}) 盘上越界：cy={c.Y}");
                Check.True(c.Y + r + hintPad <= screen.MaxY + 0.01f,
                    $"dpi={dpi} 点({px},{py}) 底部留白越界：cy={c.Y}");
                var box = AssistiveDotBar.RadialInputRect(c.X, c.Y, dpi);
                Check.Near(c.Y - box.MinY, box.MaxY - c.Y, 0.01f); // 四周对称 24dp（无盘外底部胶囊）
                Check.Near(r + hintPad, box.MaxX - c.X, 0.01f);
                for (int s = 0; s < RadialCatalog.SectorCount; s++)
                {
                    double a = s * Math.PI / 4.0;
                    float sx = c.X + (float)Math.Cos(a) * r;
                    float sy = c.Y + (float)Math.Sin(a) * r;
                    Check.True(sx >= screen.MinX && sx <= screen.MaxX
                               && sy >= screen.MinY && sy <= screen.MaxY,
                        $"dpi={dpi} 点({px},{py}) 扇区 {s} 落在屏外");
                }
            }
        }
    }

    [UnitTest]
    internal static void RadialDot_AssistiveDot_FreePosAndSerialize()
    {
        var screen = Screen(0f, 0f, 1920f, 1080f);
        using var dot = new AssistiveDotBar();
        dot.CommitFreePos(760f, 420f, screen, 1f);
        Check.Near(760f, dot.Center(screen, 1f).X, 0.5f);
        Check.Near(420f, dot.Center(screen, 1f).Y, 0.5f);
        Check.True(!dot.DockRight, "左半屏自由停靠不吸左边缘");
        Check.Near(760f / 1920f, dot.RatioX, 0.001f);
        Check.Near(420f / 1080f, dot.RatioY, 0.001f);
        string freeRaw = dot.SerializePos();
        Check.True(freeRaw.StartsWith("F:"), $"自由停靠序列化错误：{freeRaw}");
        Check.True(freeRaw.Contains(','), $"自由停靠序列化应含逗号：{freeRaw}");

        using var loaded = new AssistiveDotBar();
        loaded.LoadPos(freeRaw);
        Check.Near(dot.RatioX, loaded.RatioX, 0.002f);
        Check.Near(dot.RatioY, loaded.RatioY, 0.002f);
        Check.Near(760f, loaded.Center(screen, 1f).X, 0.5f);
        Check.Near(420f, loaded.Center(screen, 1f).Y, 0.5f);
        Check.Equal(freeRaw, loaded.SerializePos());

        // 旧格式兼容：L/R 映射到左右边缘比例
        loaded.LoadPos("L:0.5");
        Check.True(!loaded.DockRight && loaded.RatioX == 0f, "旧 L: 应落在左边缘");
        Check.Near(0.5f, loaded.RatioY, 0.001f);
        loaded.LoadPos("R:0.4");
        Check.True(loaded.DockRight && loaded.RatioX == 1f, "旧 R: 应落在右边缘");
        Check.Near(0.4f, loaded.RatioY, 0.001f);
        Check.Near(screen.MaxX - AssistiveDotBar.EdgeMargin - AssistiveDotBar.Radius,
            loaded.Center(screen, 1f).X, 0.01f);

        // 非法串不改变当前值
        string keep = loaded.SerializePos();
        loaded.LoadPos("bogus");
        Check.Equal(keep, loaded.SerializePos());

        var c = loaded.Center(screen, 1f);
        Check.True(loaded.Contains(c.X, c.Y, screen, 1f), "圆心必须命中");
        Check.True(!loaded.Contains(c.X + AssistiveDotBar.Radius + 5f, c.Y, screen, 1f),
            "圆外不应命中");
        var rect = loaded.DotRect(screen, 1f);
        Check.Near(AssistiveDotBar.Diameter, rect.MaxX - rect.MinX, 0.01f);
        Check.True(rect.MaxX <= screen.MaxX && rect.MinX >= screen.MinX
                   && rect.MaxY <= screen.MaxY && rect.MinY >= screen.MinY,
            "小白点矩形应完全在屏内");
    }

    [UnitTest]
    internal static void RadialDot_Catalog_CustomSectorPersistsAndResetsToDefault()
    {
        string start = RadialCatalog.Candidates[0].Id;
        string cur = start;
        for (int i = 1; i <= RadialCatalog.Candidates.Length; i++)
        {
            cur = RadialCatalog.NextCandidateId(cur);
            Check.True(RadialCatalog.IsKnown(cur), $"候选切换得到未知 ID：{cur}");
            if (i < RadialCatalog.Candidates.Length)
                Check.True(cur != start, "未走完一圈不应回到起点");
        }
        Check.Equal(start, cur);
        Check.Equal(start, RadialCatalog.NextCandidateId("not.a.real.id"));

        var custom = RadialCatalog.CloneDefault();
        custom[0] = "tool.laser";
        custom[2] = "edit.redo";
        string raw = RadialCatalog.SerializeSectors(custom);
        Check.True(raw != null);

        var reset = RadialCatalog.ParseSectors(null);
        Check.True(RadialCatalog.IsDefault(reset), "空配置重置应回到出厂默认");
        Check.Equal(null, RadialCatalog.SerializeSectors(reset));
        var resetBad = RadialCatalog.ParseSectors("bogus,bogus");
        Check.True(RadialCatalog.IsDefault(resetBad));
        Check.Equal(null, RadialCatalog.SerializeSectors(new string[3]));
    }
}
