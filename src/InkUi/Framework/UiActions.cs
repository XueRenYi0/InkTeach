// [职责] 界面动作注册表（ActionId 稳定身份/标签/类型/作用域）—— 界面强自定义 P1 纯逻辑原型。
// [测试] --unittest UiAction / UiProfile
using System;
using System.Collections.Generic;

namespace InkUi;

internal enum UiCatalogActionKind
{
    Tool,
    Toggle,
    Command,
    OpenPage,
}

[Flags]
internal enum UiCatalogScopes
{
    None = 0,
    Desktop = 1,
    Ppt = 2,
    Pdf = 4,
    Whiteboard = 8,
    All = Desktop | Ppt | Pdf | Whiteboard,
}

internal sealed class UiCatalogAction
{
    public string Id;
    public string Label;
    public UiCatalogActionKind Kind;
    public UiCatalogScopes Scopes;
    public bool Protected;
    /// <summary>主栏分组（相邻项同组用紧凑 gap、异组用分隔 gap）；-1 = 非主栏动作/未分组（P2.4a）。</summary>
    public int Group = -1;
    /// <summary>老配置（settings.json 的 unpinned/cellOrder）里的稳定 key；无 = 新动作。</summary>
    public string LegacyKey;
    public string Note;
}

internal static class UiActionIds
{
    public const string BarBall = "bar.ball";
    public const string BarExpand = "bar.expand";
    public const string ToolCursor = "tool.cursor";
    public const string BoardToggle = "board.toggle";
    public const string FreezeToggle = "freeze.toggle";
    public const string ToolPen = "tool.pen";
    public const string ToolHighlighter = "tool.highlighter";
    public const string ToolLaser = "tool.laser";
    public const string ToolEraser = "tool.eraser";
    public const string ToolText = "tool.text";
    public const string ToolSelect = "tool.select";
    public const string ActionCapture = "action.capture";
    public const string PanelShapes = "panel.shapes";
    public const string PanelLibrary = "panel.library";
    public const string ActionUndo = "action.undo";
    public const string ActionRedo = "action.redo";
    public const string PanelMore = "panel.more";
    public const string PageClear = "page.clear";
    public const string BarDivider1 = "bar.divider.1";
    public const string BarDivider2 = "bar.divider.2";
    public const string BarDivider3 = "bar.divider.3";
    public const string BarDivider4 = "bar.divider.4";
}

internal static class UiCatalog
{
    /// <summary>旧主栏默认显示顺序（稳定 key，P4b-2b：FullUi 与旧配置迁移共用的唯一一份）。</summary>
    public static readonly string[] LegacyMainBarOrder =
    {
        "ball", "cursor", "board", "freeze", "pen", "highlighter", "laser",
        "text", "eraser", "trash", "select", "capture", "shapes", "star",
        "undo", "redo", "more",
    };

    /// <summary>旧极简档固定 5 格（含收起球；FullUi 派生 MiniCells 时跳过 ball）。</summary>
    public static readonly string[] LegacyMiniOrder = { "ball", "cursor", "pen", "eraser", "more" };

    /// <summary>旧 v2 numeric unpinned 顺序（收藏追加在最右；老配置数字只按此顺序翻译）。</summary>
    public static readonly string[] LegacyCellKeysV2 =
    {
        "ball", "cursor", "board", "pen", "highlighter", "laser", "eraser",
        "select", "shapes", "capture", "undo", "redo", "more", "star",
    };

    /// <summary>旧主栏 Cell 身份→稳定 key（下标 = Cell 枚举值；永久身份，排序看 LegacyMainBarOrder）。</summary>
    public static readonly string[] LegacyCellKeysByIdentity =
    {
        "ball", "cursor", "board", "pen", "highlighter", "laser", "eraser",
        "text", "select", "capture", "shapes", "star", "undo", "redo", "more",
        "trash", "freeze",
    };

    /// <summary>显式分割线动作 ID（4 条槽位；不属于老 17 格身份表）。</summary>
    public static readonly string[] DividerActionIds =
    {
        UiActionIds.BarDivider1, UiActionIds.BarDivider2, UiActionIds.BarDivider3, UiActionIds.BarDivider4,
    };

    public static bool IsDivider(string id)
        => id is UiActionIds.BarDivider1 or UiActionIds.BarDivider2
           or UiActionIds.BarDivider3 or UiActionIds.BarDivider4;

    public static bool HasAnyDivider(IReadOnlyList<string> items)
    {
        if (items == null) return false;
        for (int i = 0; i < items.Count; i++)
            if (IsDivider(items[i])) return true;
        return false;
    }

    private static readonly UiCatalogAction[] All =
    {
        new() { Id = UiActionIds.BarBall, Label = "收起", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.All, Protected = true, Group = 0, LegacyKey = "ball" },
        new() { Id = UiActionIds.BarExpand, Label = "展开", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.All, Protected = true, Group = 5, Note = "二级展开（副栏）开关" },
        new() { Id = UiActionIds.ToolCursor, Label = "箭头", Kind = UiCatalogActionKind.Tool, Scopes = UiCatalogScopes.All, Group = 1, LegacyKey = "cursor", Note = "桌面/PPT=穿透，PDF=手掌，聚焦=退出放大并穿透" },
        new() { Id = UiActionIds.BoardToggle, Label = "白板", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.All, Group = 1, LegacyKey = "board" },
        new() { Id = UiActionIds.FreezeToggle, Label = "定格（锁住笔迹）", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.All, Group = 1, LegacyKey = "freeze" },
        new() { Id = UiActionIds.ToolPen, Label = "笔", Kind = UiCatalogActionKind.Tool, Scopes = UiCatalogScopes.All, Group = 2, LegacyKey = "pen" },
        new() { Id = UiActionIds.ToolHighlighter, Label = "荧光笔", Kind = UiCatalogActionKind.Tool, Scopes = UiCatalogScopes.All, Group = 2, LegacyKey = "highlighter" },
        new() { Id = UiActionIds.ToolLaser, Label = "激光笔", Kind = UiCatalogActionKind.Tool, Scopes = UiCatalogScopes.All, Group = 2, LegacyKey = "laser" },
        new() { Id = UiActionIds.ToolText, Label = "文本", Kind = UiCatalogActionKind.Tool, Scopes = UiCatalogScopes.All, Group = 2, LegacyKey = "text" },
        new() { Id = UiActionIds.ToolEraser, Label = "橡皮", Kind = UiCatalogActionKind.Tool, Scopes = UiCatalogScopes.All, Group = 2, LegacyKey = "eraser" },
        new() { Id = UiActionIds.ToolSelect, Label = "选择", Kind = UiCatalogActionKind.Tool, Scopes = UiCatalogScopes.All, Group = 3, LegacyKey = "select" },
        new() { Id = UiActionIds.ActionCapture, Label = "截屏", Kind = UiCatalogActionKind.Tool, Scopes = UiCatalogScopes.All, Group = 3, LegacyKey = "capture" },
        new() { Id = UiActionIds.PanelShapes, Label = "图形", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.All, Group = 3, LegacyKey = "shapes" },
        new() { Id = UiActionIds.PanelLibrary, Label = "收藏", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.All, Group = 3, LegacyKey = "star" },
        new() { Id = UiActionIds.ActionUndo, Label = "后撤", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All, Group = 4, LegacyKey = "undo" },
        new() { Id = UiActionIds.ActionRedo, Label = "重做", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All, Group = 4, LegacyKey = "redo" },
        new() { Id = UiActionIds.PanelMore, Label = "更多", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.All, Protected = true, Group = 5, LegacyKey = "more" },
        new() { Id = UiActionIds.PageClear, Label = "清屏", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All, Group = 2, LegacyKey = "trash" },
        new() { Id = UiActionIds.BarDivider1, Label = "分割线", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All, Group = 99 },
        new() { Id = UiActionIds.BarDivider2, Label = "分割线", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All, Group = 99 },
        new() { Id = UiActionIds.BarDivider3, Label = "分割线", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All, Group = 99 },
        new() { Id = UiActionIds.BarDivider4, Label = "分割线", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All, Group = 99 },

        // ---- 更多面板（v1 保持目录，仅登记） ----
        new() { Id = "class.timer", Label = "计时器", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "class.rollcall", Label = "点名", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "class.randomOne", Label = "随机一人", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All },
        new() { Id = "class.noise", Label = "自习修仙", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "file.save", Label = "保存", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All },
        new() { Id = "file.open", Label = "打开", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All },
        new() { Id = "ink.replay", Label = "回放", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All },
        new() { Id = "doc.close", Label = "关闭文档", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All },
        new() { Id = "doc.recent", Label = "最近文档", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "ai.question", Label = "AI 出题", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "doccam.open", Label = "视频展台", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "help.open", Label = "使用说明", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "plugins.page", Label = "组件", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "settings.open", Label = "设置", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "log.open", Label = "日志", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.All },
        new() { Id = "update.check", Label = "检查更新", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All },
        new() { Id = "app.restart", Label = "重启软件", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All },
        new() { Id = "app.exit", Label = "退出", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.All },

        // ---- 翻页条 / 缩放条 / 边缘条 / PPT/PDF/白板专属 ----
        new() { Id = "page.prev", Label = "上一页", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Ppt | UiCatalogScopes.Pdf | UiCatalogScopes.Whiteboard },
        new() { Id = "page.next", Label = "下一页", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Ppt | UiCatalogScopes.Pdf | UiCatalogScopes.Whiteboard },
        new() { Id = "page.panel", Label = "页码", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.Ppt | UiCatalogScopes.Pdf | UiCatalogScopes.Whiteboard },
        new() { Id = "page.menu", Label = "菜单", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.Ppt | UiCatalogScopes.Pdf | UiCatalogScopes.Whiteboard },
        new() { Id = "edge.prev", Label = "边缘上翻", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Ppt | UiCatalogScopes.Whiteboard },
        new() { Id = "edge.next", Label = "边缘下翻", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Ppt | UiCatalogScopes.Whiteboard },
        new() { Id = "ppt.focus", Label = "聚焦", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.Ppt },
        new() { Id = "ppt.exitShow", Label = "结束放映", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Ppt },
        new() { Id = "ppt.menu.autoSave", Label = "墨迹保存", Kind = UiCatalogActionKind.Toggle, Scopes = UiCatalogScopes.Ppt | UiCatalogScopes.Pdf },
        new() { Id = "ppt.menu.replay", Label = "回放本页", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Ppt },
        new() { Id = "ppt.menu.clearAll", Label = "清空全部", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Ppt },
        new() { Id = "ppt.menu.exit", Label = "结束放映", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Ppt },
        new() { Id = "doc.zoomOut", Label = "缩小", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Pdf },
        new() { Id = "doc.zoomPct", Label = "缩放百分比", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.Pdf },
        new() { Id = "doc.zoomIn", Label = "放大", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Pdf },
        new() { Id = "doc.menu.export", Label = "导出批注 PDF", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Pdf },
        new() { Id = "doc.menu.close", Label = "关闭文档", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Pdf },
        new() { Id = "board.menu.background", Label = "白板背景", Kind = UiCatalogActionKind.OpenPage, Scopes = UiCatalogScopes.Whiteboard },
        new() { Id = "board.menu.replay", Label = "播放本屏", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Whiteboard },
        new() { Id = "board.menu.clearAll", Label = "清空白板", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Whiteboard },
        new() { Id = "board.menu.exit", Label = "退出白板", Kind = UiCatalogActionKind.Command, Scopes = UiCatalogScopes.Whiteboard },
    };

    private static readonly Dictionary<string, UiCatalogAction> ById = BuildById();
    private static readonly Dictionary<string, string> LegacyKeyToId = BuildLegacyMap();

    public static IReadOnlyList<UiCatalogAction> AllActions => All;

    private static Dictionary<string, UiCatalogAction> BuildById()
    {
        var map = new Dictionary<string, UiCatalogAction>(StringComparer.Ordinal);
        foreach (var d in All) map[d.Id] = d;
        return map;
    }

    private static Dictionary<string, string> BuildLegacyMap()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in All)
            if (!string.IsNullOrEmpty(d.LegacyKey)) map[d.LegacyKey] = d.Id;
        return map;
    }

    public static bool TryGet(string id, out UiCatalogAction descriptor)
        => ById.TryGetValue(id ?? "", out descriptor);

    public static bool Exists(string id) => id != null && ById.ContainsKey(id);

    /// <summary>主栏分组（P2.4a）：未知/非主栏动作返回 -1。</summary>
    public static int GroupOf(string id) => TryGet(id, out var d) ? d.Group : -1;

    /// <summary>老配置 key（ball/cursor/…/freeze）→ ActionId；认不出返回 null。</summary>
    public static string MapLegacyKey(string legacyKey)
        => legacyKey != null && LegacyKeyToId.TryGetValue(legacyKey, out var id) ? id : null;

    public static IReadOnlyCollection<string> LegacyKeys => LegacyKeyToId.Keys;

    /// <summary>书写/批注类工具（用于“所有工具都隐藏了”的提示；cursor 不算）。</summary>
    public static bool IsWritingTool(string id)
        => TryGet(id, out var d) && d.Kind == UiCatalogActionKind.Tool && d.Id != UiActionIds.ToolCursor;

    /// <summary>全部登记动作里检查未知 ID（UI 编辑器的“全部动作池”与迁移用）。</summary>
    public static IReadOnlyList<string> AllIds
    {
        get
        {
            var list = new List<string>(All.Length);
            foreach (var d in All) list.Add(d.Id);
            return list;
        }
    }
}
