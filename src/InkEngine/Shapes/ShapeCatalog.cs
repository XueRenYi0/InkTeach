namespace InkEngine;

internal enum ShapeGroup
{
    Common = 0,
    Curve = 1,
    Solid = 2,
}

/// <summary>
/// 图形面板的一张卡：工具 + 档位。2026-11-02 起不再“一个工具一张卡、再点换档”，
/// 而是每个档位各占一张卡（直线 3 张、棱柱四档 4 张……）。
/// 2026-12-22 起焦点椭圆 / 双曲线 / 抛物线各合并为一张卡，画完在数学属性条里改档位。
/// </summary>
internal sealed class ShapePreset
{
    public Tool Tool;
    public string Label;
    public ShapeGroup Group;
    /// <summary>档位值：直线=StrokeDash、坐标=0带网格/1无网格、立体=3..6 边；三件圆锥曲线固定 0。</summary>
    public int Variant;

    public ShapePreset(Tool tool, string label, ShapeGroup group, int variant)
    {
        Tool = tool; Label = label; Group = group; Variant = variant;
    }
}

/// <summary>
/// 图形面板的固定目录（45 张卡）。
/// 顺序：常用（基础 + 梯形 + 五角星 + 扇形 + 坐标系 + 数轴 18）→ 曲线（18）→ 立体（9，空间坐标系开头）。
/// 立体 2026-12-25 收口为 9 张核心卡：长方体恢复入口，棱柱/棱锥/棱台各一张卡（默认三棱，选中后统一面板切 3/4/5/6 棱）。
/// 2026-12-26 P2 阶段 2：曲线组正切之后新增「单位圆」卡、曲线组末尾新增「正态分布」卡。
/// 2026-12-26 收官增强 2：曲线组新增「自定义函数」卡。
/// 2026-12-29 M2：自定义函数卡移到曲线组第 1 位（三大圆锥曲线之前），入口更显眼。
/// “全部”只是把这三组按顺序拼起来，不另维护一张表。
/// </summary>
internal static class ShapeCatalog
{
    public static readonly ShapePreset[] All =
    {
        // ---- 常用 18 ----
        // 直线 3 张：实线 / 虚线 / 点线（2026-11-12 用户定）。
        // 面板自己决定线型，不受工具栏那边“上一次切到哪档”影响；
        // 反过来点卡会同步 LineDash，工具栏图标也跟着变。
        new(Tool.Line, "直线（实线）", ShapeGroup.Common, 0),
        new(Tool.Line, "直线（虚线）", ShapeGroup.Common, 1),
        new(Tool.Line, "直线（点线）", ShapeGroup.Common, 2),
        new(Tool.Rectangle, "矩形", ShapeGroup.Common, 0),
        new(Tool.Ellipse, "椭圆", ShapeGroup.Common, 0),
        new(Tool.Circle, "圆", ShapeGroup.Common, 0),
        new(Tool.Triangle, "三角形", ShapeGroup.Common, 0),
        new(Tool.Trapezoid, "梯形", ShapeGroup.Common, 0),
        new(Tool.Parallelogram, "平行四边形", ShapeGroup.Common, 0),
        new(Tool.Arrow, "箭头", ShapeGroup.Common, 0),
        new(Tool.Star, "五角星", ShapeGroup.Common, 0),
        new(Tool.Sector, "扇形", ShapeGroup.Common, 0),
        new(Tool.RegularPentagon, "正五边形", ShapeGroup.Common, 0),
        new(Tool.RegularHexagon, "正六边形", ShapeGroup.Common, 0),
        new(Tool.RegularOctagon, "正八边形", ShapeGroup.Common, 0),
        new(Tool.Polyline, "折线", ShapeGroup.Common, 0),
        // 独立平面坐标系 2.0：网格 / 刻度 / 刻度数字 / y=x / 象限 / 复平面都在选中后的统一上下文面板里开关；
        // Variant = 1 表示默认无网格（与旧「无网格坐标系」档位兼容，旧存档 Grid 位照旧生效）。
        new(Tool.Coordinate, "坐标系", ShapeGroup.Common, 1),
        new(Tool.NumberLine, "数轴", ShapeGroup.Common, 0),

        // ---- 曲线 18 ----
        // 2026-12-29 M2：自定义函数卡提到曲线组第 1 位（三大圆锥曲线之前），老师进面板第一眼就能找到。
        new(Tool.CustomFunc, "自定义函数", ShapeGroup.Curve, 0),
        // 焦点椭圆 / 双曲线 / 抛物线各只留一张；显示开关与方向在画完选中后改。
        new(Tool.ConicEllipse, "焦点椭圆", ShapeGroup.Curve, 0),
        new(Tool.Hyperbola, "双曲线", ShapeGroup.Curve, 0),
        new(Tool.Parabola, "抛物线", ShapeGroup.Curve, 0),
        new(Tool.Reciprocal, "反比例函数", ShapeGroup.Curve, 0),
        new(Tool.Exponential, "指数函数", ShapeGroup.Curve, 0),
        new(Tool.Logarithmic, "对数函数", ShapeGroup.Curve, 0),
        new(Tool.PowerFunc, "幂函数", ShapeGroup.Curve, 0),
        new(Tool.Linear, "一次函数", ShapeGroup.Curve, 0),
        new(Tool.Quadratic, "二次函数", ShapeGroup.Curve, 0),
        new(Tool.CubicFunc, "三次函数", ShapeGroup.Curve, 0),
        new(Tool.CheckFunc, "对勾函数", ShapeGroup.Curve, 0),
        new(Tool.Sine, "正弦", ShapeGroup.Curve, 0),
        new(Tool.Cosine, "余弦", ShapeGroup.Curve, 0),
        new(Tool.Wave, "正弦型", ShapeGroup.Curve, 0),
        new(Tool.Tangent, "正切", ShapeGroup.Curve, 0),
        // 2026-12-26 P2 阶段 2：高中单位圆（三角函数线）紧跟正切；正态分布曲线放曲线组末尾。
        new(Tool.UnitCircle, "单位圆", ShapeGroup.Curve, 0),
        new(Tool.NormalDist, "正态分布", ShapeGroup.Curve, 0),

        // ---- 立体 9 ----
        new(Tool.SpaceCoordinate, "空间坐标系", ShapeGroup.Solid, 0),
        // 2026-12-25 恢复长方体入口（标准斜二测两笔：正面矩形 → 深度；老存档与画法都在）。
        new(Tool.Cuboid, "长方体", ShapeGroup.Solid, 0),
        new(Tool.Cylinder, "圆柱", ShapeGroup.Solid, 0),
        new(Tool.Cone, "圆锥", ShapeGroup.Solid, 0),
        new(Tool.ConeFrustum, "圆台", ShapeGroup.Solid, 0),
        new(Tool.Sphere, "球", ShapeGroup.Solid, 0),
        // 棱柱/棱锥/棱台合并为一张卡、默认三棱；3/4/5/6 棱在选中后的统一面板一键切换。
        new(Tool.Prism, "棱柱", ShapeGroup.Solid, 3),
        new(Tool.Pyramid, "棱锥", ShapeGroup.Solid, 3),
        new(Tool.Frustum, "棱台", ShapeGroup.Solid, 3),
    };

    public static int Count => All.Length;

    /// <summary>分类页签（顺序固定）：全部 / 常用 / 曲线 / 立体。默认「全部」。</summary>
    public static readonly ShapeCategoryInfo[] Categories =
    {
        new("all", "全部", null),
        new("common", "常用", ShapeGroup.Common),
        new("curve", "曲线", ShapeGroup.Curve),
        new("solid", "立体", ShapeGroup.Solid),
    };

    public static ShapePreset[] ForCategory(string id)
    {
        var cat = Array.Find(Categories, c => c.Id == id);
        if (cat.Id == null || cat.Group == null) return All;
        var list = new List<ShapePreset>(All.Length);
        foreach (var p in All) if (p.Group == cat.Group.Value) list.Add(p);
        return list.ToArray();
    }

    public static int CountFor(string id) => ForCategory(id).Length;

    public static string NameFor(string id)
    {
        var cat = Array.Find(Categories, c => c.Id == id);
        return cat.Id == null ? "全部" : cat.Name;
    }
}

internal readonly struct ShapeCategoryInfo
{
    public readonly string Id;
    public readonly string Name;
    public readonly ShapeGroup? Group;
    public ShapeCategoryInfo(string id, string name, ShapeGroup? group)
    {
        Id = id; Name = name; Group = group;
    }
}
