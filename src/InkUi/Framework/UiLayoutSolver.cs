// [职责] 界面布局求解（锚点/跟随/夹取/副栏容量）与命中区——界面强自定义 P1 纯逻辑原型（无 D2D/无窗口）。
// [测试] --unittest UiProfile
using System;
using System.Collections.Generic;

namespace InkUi;

internal readonly struct UiRect
{
    public readonly float MinX, MinY, MaxX, MaxY;

    public UiRect(float minX, float minY, float maxX, float maxY)
    {
        MinX = minX; MinY = minY; MaxX = maxX; MaxY = maxY;
    }

    public float Width => MaxX - MinX;
    public float Height => MaxY - MinY;
    public bool IsEmpty => Width <= 0f || Height <= 0f;
    public bool Contains(float x, float y) => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;

    public static UiRect FromXYWH(float x, float y, float w, float h)
        => new(x, y, x + MathF.Max(0f, w), y + MathF.Max(0f, h));

    public override string ToString() => $"{MinX:F0},{MinY:F0}..{MaxX:F0},{MaxY:F0}";
}

internal sealed class UiLayoutContext
{
    // 逻辑像素（100% 界面缩放/DPI 基准；调用方会把 0.8/1.0/1.3 与 DPI 折算后的工作区传进来）。
    public float WorkWidth = 1280f;
    public float WorkHeight = 720f;
    public float MainBarHeight = 60f;
    public float MainItemWidth = 48f;
    public float BarPad = 16f;
    public float TileWidth = 80f;
    public float TileHeight = 82f;
    public float GridPad = 8f;
    public float Gap = 8f;
    public float Margin = 16f;
    public int MinColumns = 3;
    public int MaxColumns = 6;
    public int MaxSecondaryItems = 20;
    public float MinTouchTarget = 40f;

    /// <summary>主栏精确宽度策略（P2.4a）：默认值 8/48/56/4/17，调用方可用 Tokens 覆盖。</summary>
    public UiBarMetrics BarMetrics = new();

    public UiRect WorkArea => new(0f, 0f, WorkWidth, WorkHeight);
}

internal sealed class UiSolvedLayout
{
    public string SurfaceId = "";
    public UiSurfaceConfig Config;
    public UiRect Rect;
    public int Columns;
    public int Rows;
    public List<string> Items = new();
}

/// <summary>主条一个可见项的几何输入：宽 + 分组号（相邻项分组相同用组内间隙，否则用组间分隔）。</summary>
internal readonly struct UiBarEntry
{
    public readonly float Width;
    public readonly int Group;
    public readonly bool IsDivider;
    public UiBarEntry(float width, int group, bool isDivider = false)
    {
        Width = width; Group = group; IsDivider = isDivider;
    }
}

/// <summary>主条几何策略（P2.3b）：数值由调用方的 Tokens 传入，Framework 不引用界面颜色/令牌。</summary>
internal sealed class UiBarMetrics
{
    public float BarPad = 8f;
    public float ItemWidth = 48f;
    public float BarHeight = 60f;
    public float GapInGroup = 4f;
    public float GroupDivider = 17f;
    public float LabelItemWidth = 54f;
    public float LabelBarHeight = 64f;
    public float VerticalBarWidth = 60f;
    public float VerticalLabelBarWidth = 64f;
    public float VerticalItemHeight = 48f;
    public float VerticalLabelItemHeight = 54f;
}

internal static class UiLayoutSolver
{
    private static readonly HashSet<string> Anchors = new(StringComparer.Ordinal)
    {
        "topLeft", "topCenter", "topRight",
        "midLeft", "center", "midRight",
        "bottomLeft", "bottomCenter", "bottomRight",
    };

    public static bool IsKnownAnchor(string anchor) => anchor != null && Anchors.Contains(anchor);

    /// <summary>主栏模板是不是竖条（bar.vertical）。</summary>
    public static bool IsVerticalMainBar(UiSurfaceConfig cfg)
        => string.Equals(cfg?.Template, "bar.vertical", StringComparison.Ordinal);

    /// <summary>主栏展开后尺寸：按模板方向与 ShowLabels 选择单格跨度、条横截面和总长。</summary>
    public static void MainBarSize(UiSurfaceConfig cfg, UiLayoutContext ctx, out float width, out float height)
    {
        var m = ctx?.BarMetrics ?? new UiBarMetrics();
        bool lbl = cfg != null && cfg.ShowLabels;
        if (IsVerticalMainBar(cfg))
        {
            float step = lbl ? m.VerticalLabelItemHeight : m.VerticalItemHeight;
            width = lbl ? m.VerticalLabelBarWidth : m.VerticalBarWidth;
            height = MathF.Max(width, MeasureMainBarWithStep(cfg?.Items, m, step));
            return;
        }
        float mainH = ctx?.MainBarHeight ?? m.BarHeight;
        float hstep = lbl ? m.LabelItemWidth : m.ItemWidth;
        width = MathF.Max(mainH, MeasureMainBarWithStep(cfg?.Items, m, hstep));
        height = lbl ? m.LabelBarHeight : mainH;
    }

    /// <summary>副栏格子尺寸：直接尊重调用方传入的 ctx.TileWidth / ctx.TileHeight（缺省 80×82 仅作旧兜底）。</summary>
    public static void SecondaryTileSize(UiSurfaceConfig cfg, UiLayoutContext ctx,
                                         out float tileW, out float tileH)
    {
        ctx ??= new UiLayoutContext();
        tileW = ctx.TileWidth;
        tileH = ctx.TileHeight;
    }

    /// <summary>副栏网格在当前工作区下的列数（3~6，窄屏/大缩放先减列，不缩点击目标）。</summary>
    public static int SecondaryColumns(UiLayoutContext ctx) => SecondaryColumns(ctx, ctx.TileWidth);

    public static int SecondaryColumns(UiLayoutContext ctx, float tileW)
    {
        float usable = MathF.Max(0f, ctx.WorkWidth - ctx.Margin * 2f);
        float maxW = usable * 0.62f;
        int cols = (int)MathF.Floor((maxW + ctx.Gap) / (tileW + ctx.Gap));
        return Math.Clamp(cols, ctx.MinColumns, ctx.MaxColumns);
    }

    /// <summary>副栏一次全显的行数上限（由工作区/主栏/格高度算；不缩点击目标）。</summary>
    public static int SecondaryRows(UiLayoutContext ctx) => SecondaryRows(ctx, ctx.TileHeight);

    public static int SecondaryRows(UiLayoutContext ctx, float tileH)
    {
        float availH = ctx.WorkHeight - ctx.MainBarHeight - ctx.Gap - ctx.Margin * 2f;
        return Math.Max(0, (int)MathF.Floor((availH + ctx.Gap) / (tileH + ctx.Gap)));
    }

    /// <summary>副栏一次全显的容量上限（由工作区/主栏/格尺寸算；再受 MaxSecondaryItems 封顶）。columns 为空=自动列数。</summary>
    public static int SecondaryCapacity(UiLayoutContext ctx, int? columns = null)
        => SecondaryCapacity(ctx, columns, null);

    public static int SecondaryCapacity(UiLayoutContext ctx, int? columns, UiSurfaceConfig cfg)
    {
        SecondaryTileSize(cfg, ctx, out float tileW, out float tileH);
        int cols = columns.HasValue ? Math.Clamp(columns.Value, ctx.MinColumns, ctx.MaxColumns)
                                    : SecondaryColumns(ctx, tileW);
        int rows = SecondaryRows(ctx, tileH);
        if (rows < 1) return 0;
        return Math.Min(cols * rows, ctx.MaxSecondaryItems);
    }

    public static float MainBarWidth(UiSurfaceConfig cfg, UiLayoutContext ctx)
    {
        MainBarSize(cfg, ctx, out float width, out _);
        return width;
    }

    /// <summary>按 ActionId 的分组测量主栏内容宽（不套 56 下限；空/全隐时 = BarPad*2）。</summary>
    public static float MeasureMainBar(IReadOnlyList<string> items, UiBarMetrics metrics, float[] offsets = null)
    {
        metrics ??= new UiBarMetrics();
        return MeasureMainBarWithStep(items, metrics, metrics.ItemWidth, offsets);
    }

    /// <summary>显式分割线槽主轴跨度：4(左缝) + 9(槽宽) + 4(右缝) = 17px == GroupDivider。</summary>
    public static float DividerSlotSpan(UiBarMetrics metrics)
    {
        var m = metrics ?? new UiBarMetrics();
        return MathF.Max(1f, m.GroupDivider - 2f * m.GapInGroup);
    }

    /// <summary>折叠冗余分割线：去掉首部/紧跟收起球、相邻重复、末尾以及紧贴末尾展开钮前的多余分割线。</summary>
    public static List<string> NormalizeExplicitDividerItems(IReadOnlyList<string> items)
    {
        var result = new List<string>(items?.Count ?? 0);
        if (items == null) return result;
        bool seenNonBallTool = false;
        bool lastWasDivider = false;
        for (int i = 0; i < items.Count; i++)
        {
            string id = items[i];
            if (string.IsNullOrEmpty(id)) continue;
            if (UiCatalog.IsDivider(id))
            {
                if (!seenNonBallTool || lastWasDivider) continue;
                result.Add(id);
                lastWasDivider = true;
                continue;
            }
            if (id == UiActionIds.BarExpand && lastWasDivider && result.Count > 0)
            {
                result.RemoveAt(result.Count - 1);
                lastWasDivider = false;
            }
            result.Add(id);
            if (id != UiActionIds.BarBall) seenNonBallTool = true;
            lastWasDivider = false;
        }
        while (result.Count > 0 && UiCatalog.IsDivider(result[result.Count - 1]))
            result.RemoveAt(result.Count - 1);
        return result;
    }

    /// <summary>按指定单格跨度测量主栏（默认自动分组线；兼容旧调用）。</summary>
    public static float MeasureMainBarWithStep(IReadOnlyList<string> items, UiBarMetrics metrics,
                                               float itemStep, float[] offsets = null)
        => MeasureMainBarWithStep(items, metrics, itemStep, UiCatalog.HasAnyDivider(items), offsets);

    /// <summary>按指定单格跨度测量主栏；显式分割线模式按 17px 总缝拆成槽宽+组内缝，其余复用分组累加。</summary>
    public static float MeasureMainBarWithStep(IReadOnlyList<string> items, UiBarMetrics metrics,
                                               float itemStep, bool explicitDividers, float[] offsets = null)
    {
        metrics ??= new UiBarMetrics();
        if (items == null || items.Count == 0) return metrics.BarPad * 2f;
        if (explicitDividers)
        {
            var normalized = NormalizeExplicitDividerItems(items);
            if (normalized.Count == 0) return metrics.BarPad * 2f;
            float divSpan = DividerSlotSpan(metrics);
            var entries = new UiBarEntry[normalized.Count];
            for (int i = 0; i < normalized.Count; i++)
            {
                string id = normalized[i];
                if (UiCatalog.IsDivider(id)) entries[i] = new UiBarEntry(divSpan, 1, true);
                else if (id == UiActionIds.BarBall) entries[i] = new UiBarEntry(itemStep, 0);
                else entries[i] = new UiBarEntry(itemStep, 1);
            }
            return MeasureBar(entries, normalized.Count, metrics, offsets);
        }
        var legacyEntries = new UiBarEntry[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            string id = items[i];
            int g = UiCatalog.GroupOf(id);
            if (g < 0) g = -1 - i;             // 每个未知/非主栏项独立分组：两侧都按组分隔缝
            legacyEntries[i] = new UiBarEntry(itemStep, g);
        }
        return MeasureBar(legacyEntries, items.Count, metrics, offsets);
    }

    /// <summary>按锚点 + 偏移算矩形，并夹在（工作区或整屏）里；anchor 认不出返回 false。</summary>
    public static bool PlaceByAnchor(UiPlacement pl, float width, float height, UiLayoutContext ctx, out UiRect rect)
    {
        rect = default;
        if (pl == null) return false;
        var area = pl.WorkArea ? ctx.WorkArea : new UiRect(0f, 0f, ctx.WorkWidth, ctx.WorkHeight);
        if (!TryPlaceOriginByAnchor(pl, area, width, height, out float x, out float y)) return false;
        rect = ClampTo(area, x, y, width, height);
        return true;
    }

    /// <summary>
    /// 只算锚点原点（不夹取）。偏移语义：从锚点边向内为正。
    /// 支持任意工作区矩形（含多屏负坐标/非零原点），夹取策略留给调用方。
    /// </summary>
    public static bool TryPlaceOriginByAnchor(UiPlacement pl, UiRect area, float width, float height,
                                              out float x, out float y)
    {
        x = y = 0f;
        if (pl == null) return false;
        string anchor = string.IsNullOrEmpty(pl.Anchor) ? "bottomCenter" : pl.Anchor;
        if (!Anchors.Contains(anchor)) return false;
        x = anchor switch
        {
            "topLeft" or "midLeft" or "bottomLeft" => area.MinX + pl.OffsetX,
            "topCenter" or "center" or "bottomCenter" => area.MinX + (area.MaxX - area.MinX - width) * 0.5f + pl.OffsetX,
            _ => area.MaxX - width - pl.OffsetX,
        };
        y = anchor switch
        {
            "topLeft" or "topCenter" or "topRight" => area.MinY + pl.OffsetY,
            "midLeft" or "center" or "midRight" => area.MinY + (area.MaxY - area.MinY - height) * 0.5f + pl.OffsetY,
            _ => area.MaxY - pl.OffsetY - height,
        };
        return true;
    }

    /// <summary>
    /// 主条精确测量（P2.3b）：与旧 ExpandedWidth 同顺序累加（BarPad*2 → 逐项 Width + gap）。
    /// offsets 非空时写入每项相对条左端的 X（不含条自身原点）；缓冲区由调用方缓存，热路径不分配。
    /// </summary>
    public static float MeasureBar(IReadOnlyList<UiBarEntry> entries, UiBarMetrics metrics, float[] offsets = null)
    {
        if (entries is UiBarEntry[] arr) return MeasureBar(arr, arr.Length, metrics, offsets);
        metrics ??= new UiBarMetrics();
        float w = metrics.BarPad * 2f;
        float cursor = metrics.BarPad;
        int n = entries?.Count ?? 0;
        for (int i = 0; i < n; i++)
        {
            var e = entries[i];
            if (offsets != null && i < offsets.Length) offsets[i] = cursor;
            w += e.Width;
            cursor += e.Width;
            if (i + 1 < n)
            {
                float gap = e.Group == entries[i + 1].Group ? metrics.GapInGroup : metrics.GroupDivider;
                w += gap;
                cursor += gap;
            }
        }
        return w;
    }

    /// <summary>数组+count 版：给 UI 预分配缓冲区和热路径用，不创建中间集合。</summary>
    public static float MeasureBar(UiBarEntry[] entries, int count, UiBarMetrics metrics, float[] offsets = null)
    {
        metrics ??= new UiBarMetrics();
        float w = metrics.BarPad * 2f;
        float cursor = metrics.BarPad;
        int n = entries == null ? 0 : Math.Min(Math.Max(0, count), entries.Length);
        for (int i = 0; i < n; i++)
        {
            var e = entries[i];
            if (offsets != null && i < offsets.Length) offsets[i] = cursor;
            w += e.Width;
            cursor += e.Width;
            if (i + 1 < n)
            {
                float gap = e.Group == entries[i + 1].Group ? metrics.GapInGroup : metrics.GroupDivider;
                w += gap;
                cursor += gap;
            }
        }
        return w;
    }

    /// <summary>跟随父 Surface（如副栏贴主栏：优先上方/下方/左右，最后夹在屏内）。</summary>
    public static UiRect PlaceAttached(UiRect parent, UiPlacement pl, float width, float height, UiLayoutContext ctx)
    {
        var area = ctx.WorkArea;
        string side = pl?.Side ?? "auto";
        float gap = pl?.Gap ?? ctx.Gap;
        // auto：父条是竖条 → 优先贴左右外侧（父条在左半屏贴右、右半屏贴左，放不下翻边）；
        // 否则维持水平上下翻边：父条在屏幕下半 → 副栏放上面，在上半 → 放下方。
        if (string.IsNullOrEmpty(side) || side == "auto")
        {
            if (parent.Height > parent.Width * 1.15f)
            {
                bool leftHalf = (parent.MinX + parent.MaxX) * 0.5f < (area.MinX + area.MaxX) * 0.5f;
                side = leftHalf ? "right" : "left";
                if (side == "right" && parent.MaxX + gap + width > area.MaxX - ctx.Margin) side = "left";
                else if (side == "left" && parent.MinX - gap - width < area.MinX + ctx.Margin) side = "right";
            }
            else
            {
                float parentCenterY = (parent.MinY + parent.MaxY) * 0.5f;
                side = parentCenterY > ctx.WorkHeight * 0.5f ? "top" : "bottom";
                if (side == "top" && parent.MinY - gap - height < area.MinY + ctx.Margin) side = "bottom";
                else if (side == "bottom" && parent.MaxY + gap + height > area.MaxY - ctx.Margin) side = "top";
            }
        }
        float x, y;
        switch (side)
        {
            case "left":
                x = parent.MinX - gap - width;
                y = (parent.MinY + parent.MaxY - height) * 0.5f;
                break;
            case "right":
                x = parent.MaxX + gap;
                y = (parent.MinY + parent.MaxY - height) * 0.5f;
                break;
            case "top":
                x = (parent.MinX + parent.MaxX - width) * 0.5f;
                y = parent.MinY - gap - height;
                break;
            default: // bottom
                x = (parent.MinX + parent.MaxX - width) * 0.5f;
                y = parent.MaxY + gap;
                break;
        }
        x += pl?.OffsetX ?? 0f;
        y += pl?.OffsetY ?? 0f;
        return ClampTo(area, x, y, width, height);
    }

    public static UiRect ClampTo(UiRect area, float x, float y, float w, float h)
    {
        float cw = MathF.Min(w, area.Width);
        float ch = MathF.Min(h, area.Height);
        float cx = cw >= area.Width ? area.MinX : Math.Clamp(x, area.MinX, area.MaxX - w);
        float cy = ch >= area.Height ? area.MinY : Math.Clamp(y, area.MinY, area.MaxY - h);
        return UiRect.FromXYWH(cx, cy, cw, ch);
    }

    /// <summary>矩形是否实质重叠（>0.5 逻辑像素；用于“表面互不遮挡”校验）。</summary>
    public static bool Overlaps(UiRect a, UiRect b) => OverlapLen(a.MinX, a.MaxX, b.MinX, b.MaxX) > 0.5f
                                                       && OverlapLen(a.MinY, a.MaxY, b.MinY, b.MaxY) > 0.5f;

    private static float OverlapLen(float a0, float a1, float b0, float b1)
        => MathF.Max(0f, MathF.Min(a1, b1) - MathF.Max(a0, b0));

    /// <summary>副栏网格矩形（跟随主栏，或按自身锚点独立）。</summary>
    public static UiSolvedLayout SolveSecondary(UiProfile profile, string mode, UiLayoutContext ctx)
    {
        var cfg = profile.ResolveSurface(mode, "secondaryBar");
        if (cfg == null) return null;
        UiRect parent = default;
        bool hasParent = false;
        var pl = cfg.Placement ?? new UiPlacement();
        if (!string.IsNullOrEmpty(pl.AttachTo) && pl.Follow)
        {
            if (pl.AttachTo == "mainBar")
            {
                var solvedMain = SolveMainBar(profile, mode, ctx);
                if (solvedMain?.Config != null && solvedMain.Config.Enabled)
                {
                    parent = solvedMain.Rect;
                    hasParent = true;
                }
            }
            else
            {
                var parentCfg = profile.ResolveSurface(mode, pl.AttachTo);
                if (parentCfg != null && parentCfg.Enabled)
                {
                    float pw = MathF.Max(ctx.MainBarHeight, SecondaryGridWidth(cfg, ctx));
                    float ph = ctx.MainBarHeight;
                    if (!PlaceByAnchor(parentCfg.Placement, pw, ph, ctx, out parent)) parent = UiRect.FromXYWH(0, 0, pw, ph);
                    hasParent = true;
                }
            }
        }
        return SolveSecondaryRect(cfg, parent, ctx, hasParent);
    }

    /// <summary>
    /// P2.4b：用**运行时真实主条矩形**求解副栏；不 clone Profile、不重新解析表面。
    /// parentBar 为 default 且 hasParent=false 时按自身 placement 独立定位。
    /// </summary>
    public static UiSolvedLayout SolveSecondaryRect(UiSurfaceConfig cfg, UiRect parentBar, UiLayoutContext ctx,
                                                    bool hasParent = true)
    {
        if (cfg == null) return null;
        var solved = new UiSolvedLayout
        {
            SurfaceId = "secondaryBar",
            Config = cfg,
            Items = cfg.Items == null ? new List<string>() : new List<string>(cfg.Items),
        };
        if (!cfg.Enabled) { solved.Rect = default; return solved; }
        SecondaryTileSize(cfg, ctx, out float tileW, out float tileH);
        int count = Math.Max(1, cfg.Items?.Count ?? 0);
        bool parentVertical = hasParent && parentBar.Height > parentBar.Width * 1.15f;
        int cols, rows;
        if (parentVertical)
        {
            // 竖排主栏：副栏优先单竖列（放不下再增列），贴着竖条内侧垂直居中。
            int maxRows = Math.Max(1, (int)MathF.Floor(
                (ctx.WorkHeight - ctx.Margin * 2f - ctx.GridPad * 2f + ctx.Gap) / (tileH + ctx.Gap)));
            cols = Math.Clamp((int)MathF.Ceiling(count / (float)maxRows), 1, ctx.MaxColumns);
            rows = (int)MathF.Ceiling(count / (float)cols);
        }
        else
        {
            // 横排主栏：优先单行兄弟条（与主栏平行的一整行；仅当超窄屏真排不下才自动折行）。
            int fitCols = Math.Max(1, (int)MathF.Floor(
                (ctx.WorkWidth - ctx.Margin * 2f - ctx.GridPad * 2f + ctx.Gap) / (tileW + ctx.Gap)));
            int maxCols = cfg.AutoColumns
                ? fitCols
                : Math.Clamp(cfg.Columns, ctx.MinColumns, Math.Max(ctx.MaxColumns, fitCols));
            cols = Math.Max(1, Math.Min(maxCols, count));
            rows = (int)MathF.Ceiling(count / (float)cols);
        }
        solved.Columns = cols;
        solved.Rows = rows;
        float width = cols * tileW + (cols - 1) * ctx.Gap + ctx.GridPad * 2f;
        float height = rows * tileH + (rows - 1) * ctx.Gap + ctx.GridPad * 2f;
        var pl = cfg.Placement ?? new UiPlacement();
        bool attach = hasParent && !string.IsNullOrEmpty(pl.AttachTo) && pl.Follow;
        if (attach)
        {
            solved.Rect = PlaceAttached(parentBar, pl, width, height, ctx);
        }
        else if (!PlaceByAnchor(pl, width, height, ctx, out solved.Rect))
        {
            solved.Rect = ClampTo(ctx.WorkArea, 0f, 0f, width, height);
        }
        return solved;
    }

    private static float SecondaryGridWidth(UiSurfaceConfig cfg, UiLayoutContext ctx)
    {
        SecondaryTileSize(cfg, ctx, out float tileW, out _);
        int fitCols = Math.Max(1, (int)MathF.Floor(
            (ctx.WorkWidth - ctx.Margin * 2f - ctx.GridPad * 2f + ctx.Gap) / (tileW + ctx.Gap)));
        int cols = cfg.AutoColumns
            ? fitCols
            : Math.Clamp(cfg.Columns, ctx.MinColumns, Math.Max(ctx.MaxColumns, fitCols));
        return cols * tileW + (cols - 1) * ctx.Gap + ctx.GridPad * 2f;
    }

    /// <summary>主栏矩形（按 items 数算宽、56 高、锚点夹取）。</summary>
    public static UiSolvedLayout SolveMainBar(UiProfile profile, string mode, UiLayoutContext ctx)
    {
        var cfg = profile.ResolveSurface(mode, "mainBar");
        if (cfg == null) return null;
        var solved = new UiSolvedLayout { SurfaceId = "mainBar", Config = cfg, Items = new List<string>(cfg.Items) };
        if (!cfg.Enabled) { solved.Rect = default; return solved; }
        MainBarSize(cfg, ctx, out float width, out float height);
        if (!PlaceByAnchor(cfg.Placement, width, height, ctx, out solved.Rect))
            solved.Rect = ClampTo(ctx.WorkArea, (ctx.WorkWidth - width) * 0.5f, ctx.WorkHeight - height - ctx.Margin, width, height);
        return solved;
    }

    /// <summary>简单通用 Surface 矩形（页码条/缩放条/圆盘用锚点或跟随）。</summary>
    public static bool SolveSimple(UiProfile profile, string mode, string surfaceId, UiLayoutContext ctx, out UiSolvedLayout solved)
    {
        solved = null;
        var cfg = profile.ResolveSurface(mode, surfaceId);
        if (cfg == null) return false;
        solved = new UiSolvedLayout { SurfaceId = surfaceId, Config = cfg, Items = new List<string>(cfg.Items) };
        if (!cfg.Enabled) return true;
        float width = MathF.Max(ctx.MainBarHeight, cfg.Id == "quickDisc" ? 240f : (cfg.Items?.Count ?? 0) * 48f + 32f);
        float height = cfg.Id == "quickDisc" ? 240f : ctx.MainBarHeight;
        var pl = cfg.Placement ?? new UiPlacement();
        if (!string.IsNullOrEmpty(pl.AttachTo) && pl.Follow)
        {
            UiRect parent = default;
            bool hasParent = false;
            if (pl.AttachTo == "mainBar")
            {
                var mainSolved = SolveMainBar(profile, mode, ctx);
                if (mainSolved?.Config != null && mainSolved.Config.Enabled)
                {
                    parent = mainSolved.Rect;
                    hasParent = true;
                }
            }
            else
            {
                var parentCfg = profile.ResolveSurface(mode, pl.AttachTo);
                if (parentCfg != null && parentCfg.Enabled)
                {
                    float pw = MathF.Max(ctx.MainBarHeight, cfg.Id == "quickDisc" ? 240f : (cfg.Items?.Count ?? 0) * 48f + 32f);
                    float ph = ctx.MainBarHeight;
                    if (!PlaceByAnchor(parentCfg.Placement, pw, ph, ctx, out parent)) parent = UiRect.FromXYWH(0, 0, pw, ph);
                    hasParent = true;
                }
            }
            if (hasParent) solved.Rect = PlaceAttached(parent, pl, width, height, ctx);
            else if (!PlaceByAnchor(pl, width, height, ctx, out solved.Rect))
                solved.Rect = ClampTo(ctx.WorkArea, 0, 0, width, height);
        }
        else if (!PlaceByAnchor(pl, width, height, ctx, out solved.Rect))
            solved.Rect = ClampTo(ctx.WorkArea, 0, 0, width, height);
        return true;
    }
}
