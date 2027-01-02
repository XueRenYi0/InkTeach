// [职责] 界面 Profile / Layout Schema v0 模型、JSON 读写、内置默认模板——界面强自定义 P1 纯逻辑原型。
// [测试] --unittest UiProfile
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace InkUi;

internal sealed class UiPlacement
{
    public string Anchor = "bottomCenter";
    public float OffsetX;
    public float OffsetY;
    public bool WorkArea = true;
    /// <summary>非空 = 跟随某个 Surface（如 mainBar）；空 = 屏幕/工作区锚点定位。</summary>
    public string AttachTo = "";
    /// <summary>auto / top / bottom / left / right。</summary>
    public string Side = "auto";
    public bool Follow = true;
    public float Gap = 8f;

    public UiPlacement Clone() => (UiPlacement)MemberwiseClone();
}

internal sealed class UiSurfaceConfig
{
    public string Id = "";
    public bool Enabled = true;
    public string Template = "bar.horizontal";
    public UiPlacement Placement = new();
    public List<string> Items = new();
    public int Columns = 5;
    public bool AutoColumns = true;
    public string TileStyle = "iconAboveText";
    public bool ShowLabels = true;

    public UiSurfaceConfig Clone()
    {
        var c = (UiSurfaceConfig)MemberwiseClone();
        c.Placement = Placement?.Clone() ?? new UiPlacement();
        c.Items = new List<string>(Items ?? new List<string>());
        return c;
    }
}

/// <summary>三区 override：null 字段 = 继承基础 Surface。</summary>
internal sealed class UiSurfaceOverride
{
    public bool? Enabled;
    public string Template;
    public UiPlacement Placement;
    public List<string> Items;          // 非 null = 整份替换基础 items
    public List<string> AddItems = new(); // 追加到继承/替换后的 items
    public int? Columns;
    public bool? AutoColumns;
    public string TileStyle;
    public bool? ShowLabels;

    public UiSurfaceOverride Clone()
    {
        var c = (UiSurfaceOverride)MemberwiseClone();
        c.Placement = Placement?.Clone();
        c.Items = Items != null ? new List<string>(Items) : null;
        c.AddItems = new List<string>(AddItems ?? new List<string>());
        return c;
    }
}

internal sealed class UiProfile
{
    public int SchemaVersion = 1;
    public string Id = "default";
    public string Name = "默认";
    public string Icon = "preset:default";
    public string BaseTemplate = "default";
    public Dictionary<string, UiSurfaceConfig> Surfaces = new(StringComparer.Ordinal);
    /// <summary>mode（ppt/pdf/whiteboard）→ surfaceId → override（quickDisc 也可在这里）。</summary>
    public Dictionary<string, Dictionary<string, UiSurfaceOverride>> Overrides = new(StringComparer.Ordinal);
    public Dictionary<string, string> Preferences = new(StringComparer.Ordinal);

    public static readonly string[] Modes = { "", "ppt", "pdf", "whiteboard" };

    public bool TryGetOverride(string mode, string surfaceId, out UiSurfaceOverride ov)
    {
        ov = null;
        if (string.IsNullOrEmpty(mode)) return false;
        return Overrides.TryGetValue(mode, out var map) && map.TryGetValue(surfaceId, out ov);
    }

    /// <summary>按 mode 解析有效 Surface（基础 + override 合并）；不存在返回 null。</summary>
    public UiSurfaceConfig ResolveSurface(string mode, string surfaceId)
    {
        UiSurfaceConfig baseCfg = null;
        Surfaces.TryGetValue(surfaceId, out baseCfg);
        UiSurfaceOverride ov = null;
        TryGetOverride(mode, surfaceId, out ov);
        if (baseCfg == null && ov == null) return null;

        var cfg = baseCfg?.Clone() ?? new UiSurfaceConfig { Id = surfaceId };
        cfg.Id = surfaceId;
        if (ov != null)
        {
            if (ov.Enabled.HasValue) cfg.Enabled = ov.Enabled.Value;
            if (ov.Template != null) cfg.Template = ov.Template;
            if (ov.Placement != null) cfg.Placement = ov.Placement.Clone();
            if (ov.Items != null) cfg.Items = new List<string>(ov.Items);
            if (ov.AddItems != null && ov.AddItems.Count > 0) cfg.Items.AddRange(ov.AddItems);
            if (ov.Columns.HasValue) cfg.Columns = ov.Columns.Value;
            if (ov.AutoColumns.HasValue) cfg.AutoColumns = ov.AutoColumns.Value;
            if (ov.TileStyle != null) cfg.TileStyle = ov.TileStyle;
            if (ov.ShowLabels.HasValue) cfg.ShowLabels = ov.ShowLabels.Value;
        }
        return cfg;
    }

    public List<UiSurfaceConfig> ResolveAllSurfaces(string mode)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var k in Surfaces.Keys) ids.Add(k);
        if (!string.IsNullOrEmpty(mode) && Overrides.TryGetValue(mode, out var ovMap))
            foreach (var k in ovMap.Keys) ids.Add(k);
        var list = new List<UiSurfaceConfig>();
        foreach (var id in ids)
        {
            var cfg = ResolveSurface(mode, id);
            if (cfg != null) list.Add(cfg);
        }
        return list;
    }
}

/// <summary>
/// P3.4c-part2：引擎状态 → Profile 三区 mode 的纯映射。
/// 优先级：whiteboard &gt; ppt &gt; pdf &gt; base（""）。
/// 对齐引擎现有语义：白板盖在文档/PPT 之上（Overlay/PptBar/UiBridge 都先看 BoardOn），
/// PPT 放映时文档模式让位（docMode = !BoardOn &amp;&amp; !PptMode &amp;&amp; DocView.IsOpen）。
/// 未知/非法 mode 一律归一化到 base，避免脏 key 进入 Overrides；DocCam 没有独立三区，归 base。
/// </summary>
internal static class UiRuntimeMode
{
    public const string Base = "";
    public const string Ppt = "ppt";
    public const string Pdf = "pdf";
    public const string Whiteboard = "whiteboard";

    public static string FromState(bool pptMode, bool docOpen, bool board)
    {
        if (board) return Whiteboard;
        if (pptMode) return Ppt;
        if (docOpen) return Pdf;
        return Base;
    }

    public static string Normalize(string mode)
    {
        if (string.IsNullOrEmpty(mode)) return Base;
        if (mode == Ppt || mode == Pdf || mode == Whiteboard) return mode;
        string trimmed = mode.Trim();
        return trimmed == Ppt || trimmed == Pdf || trimmed == Whiteboard ? trimmed : Base;
    }
}

/// <summary>Profile JSON v0 读写（手写 JsonDocument/Utf8JsonWriter，AOT 安全、无反射）。</summary>
internal static class UiProfileJson
{
    public static string Serialize(UiProfile p)
    {
        using var ms = new System.IO.MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteNumber("schemaVersion", p.SchemaVersion);
            w.WriteString("id", p.Id ?? "");
            w.WriteString("name", p.Name ?? "");
            w.WriteString("icon", p.Icon ?? "");
            w.WriteString("baseTemplate", p.BaseTemplate ?? "");

            w.WritePropertyName("surfaces");
            w.WriteStartObject();
            foreach (var kv in p.Surfaces)
            {
                w.WritePropertyName(kv.Key);
                WriteSurface(w, kv.Value);
            }
            w.WriteEndObject();

            w.WritePropertyName("overrides");
            w.WriteStartObject();
            foreach (var mode in p.Overrides)
            {
                w.WritePropertyName(mode.Key);
                w.WriteStartObject();
                w.WritePropertyName("surfaces");
                w.WriteStartObject();
                foreach (var kv in mode.Value)
                {
                    w.WritePropertyName(kv.Key);
                    WriteOverride(w, kv.Value);
                }
                w.WriteEndObject();
                w.WriteEndObject();
            }
            w.WriteEndObject();

            w.WritePropertyName("preferences");
            w.WriteStartObject();
            foreach (var kv in p.Preferences) w.WriteString(kv.Key, kv.Value ?? "");
            w.WriteEndObject();

            w.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    public static bool TryParse(string json, out UiProfile profile, out string error)
    {
        profile = null;
        error = "";
        if (string.IsNullOrWhiteSpace(json)) { error = "empty"; return false; }
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "root is not object"; return false; }
            var p = new UiProfile
            {
                SchemaVersion = IntOr(root, "schemaVersion", 1),
                Id = StrOr(root, "id", "default"),
                Name = StrOr(root, "name", "默认"),
                Icon = StrOr(root, "icon", "preset:default"),
                BaseTemplate = StrOr(root, "baseTemplate", "default"),
            };
            if (TryProp(root, "surfaces", out var surfaces) && surfaces.ValueKind == JsonValueKind.Object)
                foreach (var sp in surfaces.EnumerateObject())
                    p.Surfaces[sp.Name] = ReadSurface(sp.Value, sp.Name);

            if (TryProp(root, "overrides", out var ovs) && ovs.ValueKind == JsonValueKind.Object)
                foreach (var mp in ovs.EnumerateObject())
                {
                    var map = new Dictionary<string, UiSurfaceOverride>(StringComparer.Ordinal);
                    if (mp.Value.ValueKind == JsonValueKind.Object)
                    {
                        bool sawSurfaces = false;
                        foreach (var op in mp.Value.EnumerateObject())
                        {
                            if (op.Name == "surfaces" && op.Value.ValueKind == JsonValueKind.Object)
                            {
                                sawSurfaces = true;
                                foreach (var sp in op.Value.EnumerateObject())
                                    map[sp.Name] = ReadOverride(sp.Value);
                            }
                        }
                        if (!sawSurfaces)
                            foreach (var op in mp.Value.EnumerateObject())
                                map[op.Name] = ReadOverride(op.Value);
                    }
                    p.Overrides[mp.Name] = map;
                }

            if (TryProp(root, "preferences", out var prefs) && prefs.ValueKind == JsonValueKind.Object)
                foreach (var pr in prefs.EnumerateObject())
                    p.Preferences[pr.Name] = pr.Value.ValueKind == JsonValueKind.String
                        ? pr.Value.GetString() ?? "" : pr.Value.ToString();

            profile = p;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static void WriteSurface(Utf8JsonWriter w, UiSurfaceConfig s)
    {
        w.WriteStartObject();
        w.WriteBoolean("enabled", s.Enabled);
        w.WriteString("template", s.Template ?? "");
        w.WriteString("tileStyle", s.TileStyle ?? "");
        w.WriteBoolean("showLabels", s.ShowLabels);
        w.WriteNumber("columns", s.Columns);
        w.WriteBoolean("autoColumns", s.AutoColumns);
        w.WritePropertyName("items");
        w.WriteStartArray();
        foreach (var it in s.Items) w.WriteStringValue(it);
        w.WriteEndArray();
        w.WritePropertyName("placement");
        WritePlacement(w, s.Placement);
        w.WriteEndObject();
    }

    private static void WritePlacement(Utf8JsonWriter w, UiPlacement p)
    {
        p ??= new UiPlacement();
        w.WriteStartObject();
        w.WriteString("anchor", p.Anchor ?? "");
        w.WriteNumber("offsetX", p.OffsetX);
        w.WriteNumber("offsetY", p.OffsetY);
        w.WriteBoolean("workArea", p.WorkArea);
        w.WriteString("attachTo", p.AttachTo ?? "");
        w.WriteString("side", p.Side ?? "");
        w.WriteBoolean("follow", p.Follow);
        w.WriteNumber("gap", p.Gap);
        w.WriteEndObject();
    }

    private static void WriteOverride(Utf8JsonWriter w, UiSurfaceOverride o)
    {
        w.WriteStartObject();
        if (o.Enabled.HasValue) w.WriteBoolean("enabled", o.Enabled.Value);
        if (o.Template != null) w.WriteString("template", o.Template);
        if (o.Placement != null) { w.WritePropertyName("placement"); WritePlacement(w, o.Placement); }
        if (o.Items != null)
        {
            w.WritePropertyName("items");
            w.WriteStartArray();
            foreach (var it in o.Items) w.WriteStringValue(it);
            w.WriteEndArray();
        }
        if (o.AddItems != null && o.AddItems.Count > 0)
        {
            w.WritePropertyName("addItems");
            w.WriteStartArray();
            foreach (var it in o.AddItems) w.WriteStringValue(it);
            w.WriteEndArray();
        }
        if (o.Columns.HasValue) w.WriteNumber("columns", o.Columns.Value);
        if (o.AutoColumns.HasValue) w.WriteBoolean("autoColumns", o.AutoColumns.Value);
        if (o.TileStyle != null) w.WriteString("tileStyle", o.TileStyle);
        if (o.ShowLabels.HasValue) w.WriteBoolean("showLabels", o.ShowLabels.Value);
        w.WriteEndObject();
    }

    private static UiSurfaceConfig ReadSurface(JsonElement e, string id)
    {
        var s = new UiSurfaceConfig
        {
            Id = id,
            Enabled = BoolOr(e, "enabled", true),
            Template = StrOr(e, "template", "bar.horizontal"),
            TileStyle = StrOr(e, "tileStyle", "iconAboveText"),
            ShowLabels = BoolOr(e, "showLabels", true),
            Columns = IntOr(e, "columns", 5),
            AutoColumns = BoolOr(e, "autoColumns", true),
        };
        if (TryProp(e, "items", out var items) && items.ValueKind == JsonValueKind.Array)
            foreach (var it in items.EnumerateArray())
                if (it.ValueKind == JsonValueKind.String) s.Items.Add(it.GetString());
        if (TryProp(e, "placement", out var pl) && pl.ValueKind == JsonValueKind.Object)
            s.Placement = ReadPlacement(pl);
        return s;
    }

    private static UiPlacement ReadPlacement(JsonElement e)
    {
        var p = new UiPlacement
        {
            Anchor = StrOr(e, "anchor", "bottomCenter"),
            OffsetX = FloatOr(e, "offsetX", 0f),
            OffsetY = FloatOr(e, "offsetY", 0f),
            WorkArea = BoolOr(e, "workArea", true),
            AttachTo = StrOr(e, "attachTo", ""),
            Side = StrOr(e, "side", "auto"),
            Follow = BoolOr(e, "follow", true),
            Gap = FloatOr(e, "gap", 8f),
        };
        return p;
    }

    private static UiSurfaceOverride ReadOverride(JsonElement e)
    {
        var o = new UiSurfaceOverride();
        if (TryProp(e, "enabled", out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False))
            o.Enabled = v.GetBoolean();
        if (TryProp(e, "template", out v) && v.ValueKind == JsonValueKind.String) o.Template = v.GetString();
        if (TryProp(e, "placement", out v) && v.ValueKind == JsonValueKind.Object) o.Placement = ReadPlacement(v);
        if (TryProp(e, "items", out v) && v.ValueKind == JsonValueKind.Array)
        {
            o.Items = new List<string>();
            foreach (var it in v.EnumerateArray())
                if (it.ValueKind == JsonValueKind.String) o.Items.Add(it.GetString());
        }
        if (TryProp(e, "addItems", out v) && v.ValueKind == JsonValueKind.Array)
            foreach (var it in v.EnumerateArray())
                if (it.ValueKind == JsonValueKind.String) o.AddItems.Add(it.GetString());
        if (TryProp(e, "columns", out v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int cols))
            o.Columns = cols;
        if (TryProp(e, "autoColumns", out v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False))
            o.AutoColumns = v.GetBoolean();
        if (TryProp(e, "tileStyle", out v) && v.ValueKind == JsonValueKind.String) o.TileStyle = v.GetString();
        if (TryProp(e, "showLabels", out v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False))
            o.ShowLabels = v.GetBoolean();
        return o;
    }

    private static bool TryProp(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out value)) return true;
        value = default;
        return false;
    }
    private static string StrOr(JsonElement o, string n, string def)
        => TryProp(o, n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? def : def;
    private static bool BoolOr(JsonElement o, string n, bool def)
        => TryProp(o, n, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False) ? v.GetBoolean() : def;
    private static int IntOr(JsonElement o, string n, int def)
        => TryProp(o, n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int x) ? x : def;
    private static float FloatOr(JsonElement o, string n, float def)
        => TryProp(o, n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetSingle(out float x) ? x : def;
}

internal static class UiProfileTemplates
{
    public static UiProfile CreateDefault(string id = "default", string name = "默认")
    {
        var p = new UiProfile { Id = id, Name = name, Icon = "preset:default", BaseTemplate = "default" };
        var main = new UiSurfaceConfig
        {
            Id = "mainBar",
            Template = "bar.horizontal",
            Placement = new UiPlacement { Anchor = "bottomCenter", OffsetX = 0f, OffsetY = 0f, WorkArea = true },
            ShowLabels = true,
            Items = new List<string>
            {
                UiActionIds.BarBall, UiActionIds.ToolCursor, UiActionIds.ToolPen, UiActionIds.ToolEraser,
                UiActionIds.ActionUndo, UiActionIds.PanelMore, UiActionIds.BarExpand,
            },
        };
        var secondary = new UiSurfaceConfig
        {
            Id = "secondaryBar",
            Enabled = true,
            Template = "grid",
            Columns = 5,
            AutoColumns = true,
            TileStyle = "iconAboveText",
            ShowLabels = true,
            Placement = new UiPlacement { Anchor = "bottomCenter", AttachTo = "mainBar", Side = "auto", Follow = true, Gap = 8f },
            Items = new List<string>
            {
                UiActionIds.ToolHighlighter, UiActionIds.ToolLaser, UiActionIds.ToolText, UiActionIds.ToolSelect,
                UiActionIds.ActionCapture, UiActionIds.PanelShapes, UiActionIds.PanelLibrary, UiActionIds.ActionRedo,
                UiActionIds.PageClear, UiActionIds.BoardToggle, UiActionIds.FreezeToggle,
            },
        };
        var disc = new UiSurfaceConfig
        {
            Id = "quickDisc",
            Enabled = true,
            Template = "radial",
            Placement = new UiPlacement { Anchor = "bottomRight", OffsetX = 16f, OffsetY = 180f, WorkArea = true },
            Items = new List<string>
            {
                UiActionIds.ToolPen, UiActionIds.ToolEraser, UiActionIds.ActionUndo, "page.next", "page.prev",
            },
        };
        p.Surfaces["mainBar"] = main;
        p.Surfaces["secondaryBar"] = secondary;
        p.Surfaces["quickDisc"] = disc;

        p.Overrides["ppt"] = new Dictionary<string, UiSurfaceOverride>(StringComparer.Ordinal)
        {
            ["pptPageBar"] = new UiSurfaceOverride
            {
                Template = "bar.horizontal",
                Placement = new UiPlacement { Anchor = "bottomLeft", OffsetX = 16f, OffsetY = 16f, WorkArea = true },
                Items = new List<string> { "page.prev", "page.panel", "page.next", "page.menu", "ppt.focus" },
            },
            ["quickDisc"] = new UiSurfaceOverride { AddItems = new List<string> { "ppt.focus", "ppt.exitShow" } },
        };
        p.Overrides["pdf"] = new Dictionary<string, UiSurfaceOverride>(StringComparer.Ordinal)
        {
            ["docPageBar"] = new UiSurfaceOverride
            {
                Template = "bar.horizontal",
                Placement = new UiPlacement { Anchor = "bottomLeft", OffsetX = 16f, OffsetY = 16f, WorkArea = true },
                Items = new List<string> { "page.prev", "page.panel", "page.next", "page.menu" },
            },
            ["docZoomBar"] = new UiSurfaceOverride
            {
                Template = "bar.horizontal",
                Placement = new UiPlacement { Anchor = "bottomRight", OffsetX = 16f, OffsetY = 16f, WorkArea = true },
                Items = new List<string> { "doc.zoomOut", "doc.zoomPct", "doc.zoomIn" },
            },
            ["quickDisc"] = new UiSurfaceOverride { AddItems = new List<string> { "doc.zoomIn", "doc.zoomOut", "doc.zoomPct" } },
        };
        p.Overrides["whiteboard"] = new Dictionary<string, UiSurfaceOverride>(StringComparer.Ordinal)
        {
            ["boardPageBar"] = new UiSurfaceOverride
            {
                Template = "bar.horizontal",
                Placement = new UiPlacement { Anchor = "bottomLeft", OffsetX = 16f, OffsetY = 16f, WorkArea = true },
                Items = new List<string> { "page.prev", "page.panel", "page.next", "page.menu" },
            },
            ["quickDisc"] = new UiSurfaceOverride { AddItems = new List<string> { "board.toggle" } },
        };
        p.Preferences["gestures.mode"] = "gestures";
        p.Preferences["gestures.threeFingerErase"] = "1";
        p.Preferences["gestures.palmErase"] = "1";
        return p;
    }

    public static UiProfile CreateFreshUserDefault()
    {
        var p = CreateDefault("default", "默认");
        p.BaseTemplate = "default";
        if (p.Surfaces.TryGetValue("mainBar", out var main))
        {
            main.Enabled = true;
            main.Template = "bar.horizontal";
            main.ShowLabels = true;
            main.Placement = new UiPlacement { Anchor = "bottomCenter", OffsetX = 0f, OffsetY = 0f, WorkArea = false };
            main.Items = new List<string>
            {
                UiActionIds.BarBall,
                UiActionIds.ToolCursor, UiActionIds.BoardToggle,
                UiActionIds.BarDivider1,
                UiActionIds.ToolPen, UiActionIds.ToolEraser, UiActionIds.PageClear,
                UiActionIds.BarDivider2,
                UiActionIds.ToolSelect, UiActionIds.ActionCapture, UiActionIds.PanelShapes,
                UiActionIds.BarDivider3,
                UiActionIds.ActionUndo,
                UiActionIds.BarDivider4,
                UiActionIds.PanelMore,
            };
        }
        if (p.Surfaces.TryGetValue("secondaryBar", out var sec))
        {
            sec.Enabled = false;
            sec.Template = "bar.horizontal";
            sec.ShowLabels = false;
            sec.Items.Clear();
        }
        if (p.Surfaces.TryGetValue("quickDisc", out var disc))
        {
            disc.Enabled = false;
            disc.Items.Clear();
        }
        p.Preferences[UiProfilePreferences.KeyPageBarPos] = "bottomCorners";
        p.Preferences[UiProfilePreferences.KeyCustomDividers] = "1";
        // 新用户默认关闭压感粗细（保留速度收笔笔锋）；只写在本 Profile 里，不动全局默认，老用户升级无感。
        p.Preferences[UiProfilePreferences.KeyPressure] = "0";
        return p;
    }

    public static UiProfile CreateMinimal(string id = "minimal", string name = "极简")
    {
        var p = new UiProfile { Id = id, Name = name, Icon = "preset:minimal", BaseTemplate = "minimal" };
        p.Surfaces["mainBar"] = new UiSurfaceConfig
        {
            Id = "mainBar",
            Template = "bar.horizontal",
            Placement = new UiPlacement { Anchor = "bottomCenter", WorkArea = true },
            ShowLabels = false,
            Items = new List<string>
            {
                UiActionIds.BarBall, UiActionIds.ToolCursor, UiActionIds.ToolPen, UiActionIds.ToolEraser, UiActionIds.PanelMore,
            },
        };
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
        return p;
    }

    /// <summary>5 套固定学科方案的稳定 Profile ID（槽位 0..4，顺序 = 设置页胶囊顺序）。</summary>
    public static readonly string[] SubjectIds = { "general", "math", "science", "humanities", "minimal" };

    /// <summary>5 套方案的中文源文名（界面翻译走 Loc）。</summary>
    public static readonly string[] SubjectNames = { "通用", "数学", "理科", "文科", "极简" };

    /// <summary>把 legacy / default 归到通用槽 0；其余 5 个固定 ID 原样；外部自定义返回 null。</summary>
    public static string NormalizeSubjectId(string raw)
    {
        string s = (raw ?? "").Trim().ToLowerInvariant();
        if (s is "legacy" or "default" or "general") return "general";
        return s is "math" or "science" or "humanities" or "minimal" ? s : null;
    }

    /// <summary>Profile ID → 5 套胶囊序号；legacy / default 视为通用(0)，外部自定义 = -1。</summary>
    public static int SubjectSlotIndex(string id)
    {
        string s = (id ?? "").Trim().ToLowerInvariant();
        return s switch
        {
            "general" or "legacy" or "default" => 0,
            "math" => 1,
            "science" => 2,
            "humanities" => 3,
            "minimal" => 4,
            _ => -1,
        };
    }

    /// <summary>新建某套学科方案的出厂模板（每次返回全新对象，互不共享引用）。</summary>
    public static UiProfile CreateSubjectPreset(string slotId)
    {
        int slot = SubjectSlotIndex(slotId);
        if (slot < 0) slot = 0;
        string id = SubjectIds[slot];
        var p = new UiProfile
        {
            Id = id, Name = SubjectNames[slot], Icon = "preset:" + id,
            BaseTemplate = slot == 4 ? "subject:minimal" : "subject:" + id,
        };
        switch (slot)
        {
            case 0: FillGeneral(p); break;
            case 1: FillMath(p); break;
            case 2: FillScience(p); break;
            case 3: FillHumanities(p); break;
            default: FillMinimal(p); break;
        }
        return p;
    }

    private static UiPlacement SubjectPlacement(string anchor, float offsetX = 0f, float offsetY = 0f)
        => new() { Anchor = anchor, OffsetX = offsetX, OffsetY = offsetY, WorkArea = true };

    private static UiSurfaceConfig SubjectMain(string template, UiPlacement placement, bool showLabels,
        params string[] items)
        => new()
        {
            Id = "mainBar", Template = template, Enabled = true, Placement = placement,
            ShowLabels = showLabels, Items = new List<string>(items),
        };

    private static UiSurfaceConfig SubjectSecondary(bool enabled, params string[] items)
        => new()
        {
            Id = "secondaryBar", Enabled = enabled, Template = "grid", Columns = 5, AutoColumns = true,
            TileStyle = "iconAboveText", ShowLabels = true,
            Placement = new UiPlacement
            {
                Anchor = "bottomCenter", AttachTo = "mainBar", Side = "auto", Follow = true, Gap = 8f,
            },
            Items = new List<string>(items),
        };

    private static void AddSubjectCommon(UiProfile p, bool pageBar, string pageBarPos,
        bool assistiveDot, bool customDividers)
    {
        p.Surfaces["quickDisc"] = new UiSurfaceConfig
        {
            Id = "quickDisc", Enabled = false, Template = "radial",
            Placement = new UiPlacement { Anchor = "bottomRight", OffsetX = 16f, OffsetY = 96f, WorkArea = true },
            Items = new List<string>(),
        };
        p.Preferences["bars.own"] = "1";
        if (!pageBar) p.Preferences[UiProfilePreferences.KeyPageBarEnabled] = "0";
        if (!string.IsNullOrEmpty(pageBarPos) && pageBarPos != "bottomLeft")
            p.Preferences[UiProfilePreferences.KeyPageBarPos] = pageBarPos;
        if (assistiveDot) p.Preferences[UiProfilePreferences.KeyAssistiveDot] = "1";
        if (customDividers) p.Preferences[UiProfilePreferences.KeyCustomDividers] = "1";
        p.Preferences["mainBar.order"] = SubjectOrderCsv(p.Surfaces["mainBar"].Items);
    }

    private static string SubjectOrderCsv(List<string> items)
    {
        var keys = new List<string>(18);
        var used = new HashSet<string>(StringComparer.Ordinal);
        void Add(string key)
        {
            if (string.IsNullOrEmpty(key) || key == "more" || !used.Add(key)) return;
            keys.Add(key);
        }
        Add("ball");
        if (items != null)
            foreach (var id in items)
                if (UiCatalog.TryGet(id, out var action)) Add(action.LegacyKey);
        foreach (var key in UiCatalog.LegacyMainBarOrder) Add(key);
        foreach (var key in UiCatalog.LegacyCellKeysByIdentity) Add(key);
        keys.Add("more");
        return string.Join(",", keys);
    }

    private static void FillGeneral(UiProfile p)
    {
        p.Surfaces["mainBar"] = SubjectMain("bar.horizontal", SubjectPlacement("bottomCenter"), true,
            UiActionIds.BarBall, UiActionIds.ToolCursor, UiActionIds.BoardToggle,
            UiActionIds.BarDivider1, UiActionIds.ToolPen, UiActionIds.ToolEraser, UiActionIds.PageClear,
            UiActionIds.BarDivider2, UiActionIds.ToolSelect, UiActionIds.ActionCapture, UiActionIds.PanelShapes,
            UiActionIds.BarDivider3, UiActionIds.ActionUndo, UiActionIds.BarDivider4, UiActionIds.PanelMore);
        p.Surfaces["secondaryBar"] = SubjectSecondary(false);
        AddSubjectCommon(p, true, "bottomCorners", false, true);
    }

    private static void FillMath(UiProfile p)
    {
        p.Surfaces["mainBar"] = SubjectMain("bar.horizontal", SubjectPlacement("bottomCenter"), true,
            UiActionIds.BarBall, UiActionIds.ToolCursor, UiActionIds.BoardToggle,
            UiActionIds.BarDivider1, UiActionIds.ToolPen, UiActionIds.ToolEraser, UiActionIds.PageClear,
            UiActionIds.BarDivider2, UiActionIds.PanelShapes, UiActionIds.ToolSelect, UiActionIds.ActionCapture,
            UiActionIds.BarDivider3, UiActionIds.ActionUndo, UiActionIds.ActionRedo,
            UiActionIds.BarDivider4, UiActionIds.PanelMore, UiActionIds.BarExpand);
        p.Surfaces["secondaryBar"] = SubjectSecondary(true,
            UiActionIds.ToolHighlighter, UiActionIds.ToolLaser, UiActionIds.ToolText,
            UiActionIds.PanelLibrary, UiActionIds.FreezeToggle);
        AddSubjectCommon(p, true, "symmetric", false, true);
    }

    private static void FillScience(UiProfile p)
    {
        p.Surfaces["mainBar"] = SubjectMain("bar.vertical", SubjectPlacement("midRight", 16f, 0f), false,
            UiActionIds.BarBall, UiActionIds.ToolCursor, UiActionIds.BoardToggle, UiActionIds.FreezeToggle,
            UiActionIds.BarDivider1, UiActionIds.ToolPen, UiActionIds.ToolHighlighter, UiActionIds.ToolEraser,
            UiActionIds.BarDivider2, UiActionIds.PanelShapes, UiActionIds.ActionCapture,
            UiActionIds.BarDivider3, UiActionIds.ActionUndo, UiActionIds.BarDivider4,
            UiActionIds.PanelMore, UiActionIds.BarExpand);
        p.Surfaces["secondaryBar"] = SubjectSecondary(true,
            UiActionIds.ToolLaser, UiActionIds.ToolText, UiActionIds.ToolSelect,
            UiActionIds.PanelLibrary, UiActionIds.ActionRedo, UiActionIds.PageClear);
        AddSubjectCommon(p, true, "bottomCenter", false, true);
    }

    private static void FillHumanities(UiProfile p)
    {
        p.Surfaces["mainBar"] = SubjectMain("bar.horizontal", SubjectPlacement("bottomCenter"), true,
            UiActionIds.BarBall, UiActionIds.ToolCursor, UiActionIds.BoardToggle,
            UiActionIds.BarDivider1, UiActionIds.ToolPen, UiActionIds.ToolHighlighter, UiActionIds.ToolLaser,
            UiActionIds.ToolText, UiActionIds.ToolEraser,
            UiActionIds.BarDivider2, UiActionIds.ToolSelect, UiActionIds.ActionUndo,
            UiActionIds.BarDivider3, UiActionIds.PanelMore);
        p.Surfaces["secondaryBar"] = SubjectSecondary(false);
        AddSubjectCommon(p, true, "followMainBar", false, true);
    }

    private static void FillMinimal(UiProfile p)
    {
        p.Surfaces["mainBar"] = SubjectMain("bar.horizontal", SubjectPlacement("bottomCenter"), false,
            UiActionIds.BarBall, UiActionIds.ToolCursor, UiActionIds.ToolPen, UiActionIds.ToolEraser,
            UiActionIds.ActionUndo, UiActionIds.PanelMore);
        p.Surfaces["secondaryBar"] = SubjectSecondary(false);
        AddSubjectCommon(p, false, "bottomLeft", true, false);
    }
}
