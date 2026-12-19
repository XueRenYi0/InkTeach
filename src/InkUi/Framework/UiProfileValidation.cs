// [职责] Profile 校验（保底入口/容量/未知动作/无书写工具/触控下限）与老配置迁移——界面强自定义 P1 纯逻辑原型。
// [测试] --unittest UiProfile
using System;
using System.Collections.Generic;

namespace InkUi;

internal enum UiIssueSeverity { Warning, Error }

internal sealed class UiValidationIssue
{
    public UiIssueSeverity Severity;
    public string Code;
    public string Message;
}

internal sealed class UiValidationResult
{
    public readonly List<UiValidationIssue> Issues = new();

    public bool HasErrors
    {
        get
        {
            foreach (var i in Issues) if (i.Severity == UiIssueSeverity.Error) return true;
            return false;
        }
    }

    public int ErrorCount
    {
        get
        {
            int n = 0;
            foreach (var i in Issues) if (i.Severity == UiIssueSeverity.Error) n++;
            return n;
        }
    }

    public int WarningCount
    {
        get
        {
            int n = 0;
            foreach (var i in Issues) if (i.Severity == UiIssueSeverity.Warning) n++;
            return n;
        }
    }

    public bool Has(string code)
    {
        foreach (var i in Issues) if (i.Code == code) return true;
        return false;
    }

    public void Error(string code, string msg) => Issues.Add(new UiValidationIssue { Severity = UiIssueSeverity.Error, Code = code, Message = msg });
    public void Warn(string code, string msg) => Issues.Add(new UiValidationIssue { Severity = UiIssueSeverity.Warning, Code = code, Message = msg });
}

internal static class UiProfileValidator
{
    public const int QuickDiscMaxItems = 8;

    public static UiValidationResult Validate(UiProfile p, UiLayoutContext ctx)
    {
        var r = new UiValidationResult();
        if (p == null) { r.Error("profile.null", "Profile 为空"); return r; }
        ctx ??= new UiLayoutContext();
        if (ctx.TileWidth < ctx.MinTouchTarget || ctx.TileHeight < ctx.MinTouchTarget)
            r.Error("touch.tooSmall", $"副栏格子小于触控下限 {ctx.MinTouchTarget}px（{ctx.TileWidth}×{ctx.TileHeight}）");

        bool anyWritingTool = false;
        foreach (var mode in UiProfile.Modes)
        {
            bool isBase = string.IsNullOrEmpty(mode);
            string label = isBase ? "base" : mode;
            var seenActionSurfaces = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var s in p.ResolveAllSurfaces(mode))
            {
                // 书写工具统计跨全部模式（含 override 追加出的工具），用于“全隐藏”提示
                if (s.Enabled && s.Items != null)
                    foreach (var id in s.Items)
                        if (UiCatalog.IsWritingTool(id)) anyWritingTool = true;

                // 继承自基础、且本模式无 override 的表面不重复校验（基础已报过一次）
                bool hasOverride = !isBase && p.TryGetOverride(mode, s.Id, out _);
                if (!s.Enabled || (!isBase && !hasOverride)) continue;
                ValidateSurface(r, s, label, ctx, seenActionSurfaces);
            }
            if (isBase)
                ValidateProtectedEntries(r, p.ResolveAllSurfaces(""), p.ResolveSurface("", "secondaryBar"));
        }

        if (!anyWritingTool)
            r.Warn("tools.none", "没有任何书写/批注工具被放在启用界面里——课堂将无法书写（仍允许保存）");
        ValidateOverlaps(r, p, ctx);
        return r;
    }

    private static void ValidateOverlaps(UiValidationResult r, UiProfile p, UiLayoutContext ctx)
    {
        CheckModeOverlaps(r, p, "", ctx, null);
        foreach (var mode in UiProfile.Modes)
        {
            if (string.IsNullOrEmpty(mode)) continue;
            if (p.Overrides.TryGetValue(mode, out var ovMap) && ovMap.Count > 0)
                CheckModeOverlaps(r, p, mode, ctx, ovMap);
        }
    }

    private static void CheckModeOverlaps(UiValidationResult r, UiProfile p, string mode, UiLayoutContext ctx,
                                          Dictionary<string, UiSurfaceOverride> modeOverrides)
    {
        var solved = new List<(string Id, UiRect Rect)>();
        foreach (var s in p.ResolveAllSurfaces(mode))
        {
            if (!s.Enabled || (s.Items?.Count ?? 0) <= 0) continue;
            UiRect rect;
            if (s.Id == "mainBar") rect = UiLayoutSolver.SolveMainBar(p, mode, ctx)?.Rect ?? default;
            else if (s.Id == "secondaryBar") rect = UiLayoutSolver.SolveSecondary(p, mode, ctx)?.Rect ?? default;
            else if (UiLayoutSolver.SolveSimple(p, mode, s.Id, ctx, out var simple)) rect = simple.Rect;
            else continue;
            if (!rect.IsEmpty) solved.Add((s.Id, rect));
        }
        bool isMode = !string.IsNullOrEmpty(mode);
        for (int i = 0; i < solved.Count; i++)
            for (int j = i + 1; j < solved.Count; j++)
            {
                // 继承自基础且双方都不是本模式的 override/新增表面：基础模式已经检查过，不重复
                if (isMode && !IsModeSpecific(p, modeOverrides, solved[i].Id) && !IsModeSpecific(p, modeOverrides, solved[j].Id))
                    continue;
                if (!UiLayoutSolver.Overlaps(solved[i].Rect, solved[j].Rect)) continue;
                string label = isMode ? mode : "base";
                r.Warn("surface.overlap", $"{label}：{solved[i].Id} 与 {solved[j].Id} 重叠；请调列数/位置/缩放，避免遮挡点击");
            }
    }

    private static bool IsModeSpecific(UiProfile p, Dictionary<string, UiSurfaceOverride> ov, string id)
        => (ov != null && ov.ContainsKey(id)) || !p.Surfaces.ContainsKey(id);

    private static void ValidateSurface(UiValidationResult r, UiSurfaceConfig s, string modeLabel, UiLayoutContext ctx,
                                        Dictionary<string, string> seenActionSurfaces)
    {
        if (!UiLayoutSolver.IsKnownAnchor(s.Placement?.Anchor ?? "bottomCenter"))
            r.Error("placement.anchorUnknown", $"{modeLabel}/{s.Id} 锚点认不出：{s.Placement?.Anchor}");

        var items = s.Items ?? new List<string>();
        var unknownLocal = new HashSet<string>(StringComparer.Ordinal);
        var dupLocal = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in items)
        {
            if (!UiCatalog.Exists(id))
            {
                if (unknownLocal.Add(id))
                    r.Warn("action.unknown", $"未知动作 ID：{id}（{modeLabel}/{s.Id}）");
                continue;
            }
            // 主栏/副栏重复：只提示，不禁止（同一动作引用，状态不复制）
            if (s.Id is "mainBar" or "secondaryBar")
            {
                if (seenActionSurfaces.TryGetValue(id, out var other) && other != s.Id)
                {
                    if (dupLocal.Add(id))
                        r.Warn("action.duplicate", $"动作 {id} 同时出现在主栏和副栏（允许，仅提示）");
                }
                else if (!dupLocal.Contains(id)) seenActionSurfaces[id] = s.Id;
            }
        }

        if (s.Id == "quickDisc" && items.Count > QuickDiscMaxItems)
            r.Error("quickDisc.tooMany", $"快捷圆盘最多 {QuickDiscMaxItems} 项（{modeLabel} 当前 {items.Count} 项）");

        if (s.Id == "mainBar" && items.Count > 0)
        {
            UiLayoutSolver.MainBarSize(s, ctx, out float mainW, out float mainH);
            if (UiLayoutSolver.IsVerticalMainBar(s))
            {
                float availH = ctx.WorkHeight - ctx.Margin * 2f;
                if (mainH > availH)
                    r.Error("mainBar.overflow", $"主栏放不下：{items.Count} 项需高 {mainH:F0} > 可用 {availH:F0}（{modeLabel}，请减少或换更大屏/更小档）");
            }
            else
            {
                float availW = ctx.WorkWidth - ctx.Margin * 2f;
                if (mainW > availW)
                    r.Error("mainBar.overflow", $"主栏放不下：{items.Count} 项需宽 {mainW:F0} > 可用 {availW:F0}（{modeLabel}，请减少或换更大屏/更小档）");
            }
        }

        if (s.Id == "secondaryBar" && items.Count > 0)
        {
            int cap = UiLayoutSolver.SecondaryCapacity(ctx, s.AutoColumns ? null : s.Columns, s);
            if (items.Count > cap)
                r.Error("secondary.overflow", $"副栏一次全显装不下：{items.Count} 项 > 容量 {cap}（{modeLabel}，请删减或换更大屏/更小档）");
        }
    }

    private static void ValidateProtectedEntries(UiValidationResult r, List<UiSurfaceConfig> baseSurfaces, UiSurfaceConfig secondary)
    {
        bool hasBall = HasActionInEnabled(baseSurfaces, UiActionIds.BarBall);
        bool hasMore = HasActionInEnabled(baseSurfaces, UiActionIds.PanelMore);
        bool hasExpand = HasActionInEnabled(baseSurfaces, UiActionIds.BarExpand);
        if (!hasBall) r.Error("required.ball", "保底入口：收起球 bar.ball 不能在所有启用界面里消失");
        if (!hasMore) r.Error("required.more", "保底入口：更多 panel.more 必须留在某个启用界面里（否则无法进设置/帮助/退出）");
        bool secondaryOn = secondary != null && secondary.Enabled && (secondary.Items?.Count ?? 0) > 0;
        if (secondaryOn && !hasExpand)
            r.Error("required.expand", "副栏启用且有内容时，必须保留展开入口 bar.expand");
    }

    private static bool HasActionInEnabled(List<UiSurfaceConfig> surfaces, string actionId)
    {
        foreach (var s in surfaces)
        {
            if (!s.Enabled) continue;
            if (s.Items != null && s.Items.Contains(actionId)) return true;
        }
        return false;
    }
}

/// <summary>老 settings.json（profile/unpinned/cellOrder）→ Profile v2 纯迁移（不碰磁盘）。</summary>
internal static class UiProfileMigration
{
    /// <summary>
    /// 迁移老配置到一个“legacy” Profile：
    /// · 旧用户保持原工具条外观（副栏关闭、圆盘关闭、无新展开格）；
    /// · unpinned 里的 key 不进主栏；cellOrder 决定顺序；未知 key 忽略；
    /// · profile="mini" 映射极简 5 格；full/custom/null 按可见旧格。
    /// </summary>
    public static UiProfile MigrateLegacy(string profileMode, string unpinnedCsv, string cellOrderCsv,
                                          out List<string> ignoredKeys)
    {
        ignoredKeys = new List<string>();
        var p = new UiProfile
        {
            Id = "legacy",
            Name = "默认（已迁移）",
            Icon = "preset:default",
            BaseTemplate = "legacy",
        };
        var main = new UiSurfaceConfig
        {
            Id = "mainBar",
            Template = "bar.horizontal",
            Placement = new UiPlacement { Anchor = "bottomCenter", WorkArea = true },
            ShowLabels = false,
            Items = new List<string>(),
        };
        p.Surfaces["mainBar"] = main;
        p.Surfaces["secondaryBar"] = new UiSurfaceConfig
        {
            Id = "secondaryBar",
            Enabled = false,
            Template = "grid",
            Placement = new UiPlacement { Anchor = "bottomCenter", AttachTo = "mainBar", Side = "auto", Follow = true },
            Items = new List<string>(),
        };
        p.Surfaces["quickDisc"] = new UiSurfaceConfig
        {
            Id = "quickDisc",
            Enabled = false,
            Template = "radial",
            Placement = new UiPlacement { Anchor = "bottomRight", OffsetX = 16f, OffsetY = 96f, WorkArea = true },
            Items = new List<string>(),
        };

        var unpinned = ParseKeys(unpinnedCsv);
        bool isMini = string.Equals(profileMode, "mini", StringComparison.OrdinalIgnoreCase);
        // 所有已知动作（含新动作）默认不进旧用户主栏；保持旧外观。
        if (isMini)
        {
            foreach (var k in UiCatalog.LegacyMiniOrder)
                if (!unpinned.Contains(k) && UiCatalog.MapLegacyKey(k) is { } id) main.Items.Add(id);
            return p;
        }

        var order = ParseKeys(cellOrderCsv);
        if (order.Count == 0) order = new List<string>(UiCatalog.LegacyMainBarOrder);
        var added = new HashSet<string>(StringComparer.Ordinal);
        foreach (var k in order)
        {
            if (unpinned.Contains(k)) continue;
            string id = UiCatalog.MapLegacyKey(k);
            if (id == null)
            {
                if (!ignoredKeys.Contains(k)) ignoredKeys.Add(k);
                continue;
            }
            if (added.Add(id)) main.Items.Add(id);
        }
        // 老配置里未写全的已知旧格（比如迁移中途版本缺项）不擅自补进主栏——
        // 严格按旧配置的可见集合还原；保持一致。
        return p;
    }

    private static List<string> ParseKeys(string csv)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(csv)) return list;
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (!list.Contains(part)) list.Add(part);
        return list;
    }
}
