// [职责] 图形默认样式偏好：按 StrokeKind 记住面板开关组合，落盘 shape-defaults.json（NativeAOT 零反射手写读写，失败静默降级）。
// [测试] --unittest VertexLabels / --conicpaneltest

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace InkEngine;

internal static class ShapeDefaultPrefs
{
    public const string FileName = "shape-defaults.json";

    /// <summary>测试隔离用：非 null 时替代 UserDataPaths 下的真实文件路径。</summary>
    internal static string PathOverride;

    private const uint BitShowAxes = 1u << 0;
    private const uint BitGrid = 1u << 1;
    private const uint BitShowAsymptotes = 1u << 2;
    private const uint BitFocusTriangle = 1u << 3;
    private const uint BitHyperbolaFocusTriangle = 1u << 4;
    private const uint BitParabolaShowFocus = 1u << 5;
    private const uint BitParabolaShowDirectrix = 1u << 6;
    private const uint BitParabolaShowDefinition = 1u << 7;
    private const uint BitFuncShowFormula = 1u << 8;
    private const uint BitFuncShowInverse = 1u << 9;
    private const uint BitFuncShowAreaRect = 1u << 10;
    private const uint BitFuncShowInterval = 1u << 11;
    private const uint BitFuncShowFourCompare = 1u << 12;
    private const uint BitFuncShowTangent = 1u << 13;
    private const uint BitShowVertexLabels = 1u << 14;
    private const uint BitCustomFuncDerivative = 1u << 15;
    private const uint BitCustomFuncCritical = 1u << 16;
    private const uint BitCustomFuncScanLine = 1u << 17;

    private static readonly object Gate = new();
    private static Dictionary<StrokeKind, uint> _defaults;
    private static bool _loaded;

    internal static string FilePath
        => PathOverride ?? Path.Combine(UserDataPaths.RoamingRoot, FileName);

    /// <summary>该种类是否把 FuncShowAreaRect 当 schema 标记（不是面板开关，不进偏好位）。</summary>
    private static bool IsSchemaMarkerKind(StrokeKind kind)
        => Stroke.IsSolid2Kind(kind) || Stroke.IsPlaneGeom2Kind(kind)
           || kind == StrokeKind.UnitCircle || kind == StrokeKind.SpaceCoordinate;

    /// <summary>同种新图形创建时套用已保存偏好（没有保存过则什么都不做）。</summary>
    public static void ApplyIfSaved(Stroke s)
    {
        if (s == null) return;
        if (TryGet(s.Kind, out uint mask) && mask != 0) ApplyMask(s, mask);
    }

    public static bool TryGet(StrokeKind kind, out uint mask)
    {
        lock (Gate)
        {
            LoadIfNeeded();
            return _defaults.TryGetValue(kind, out mask) && mask != 0;
        }
    }

    /// <summary>
    /// 记住当前图形的全部面板开关。全部关闭（极简）时清除该种类偏好并返回 false（恢复极简默认）；
    /// 保存/删除文件失败静默降级，不抛异常。
    /// </summary>
    public static bool SaveFrom(Stroke s)
    {
        if (s == null) return false;
        uint mask = CaptureMask(s);
        lock (Gate)
        {
            LoadIfNeeded();
            if (mask == 0)
            {
                if (_defaults.Remove(s.Kind)) SaveIfNeeded();
                return false;
            }
            _defaults[s.Kind] = mask;
            SaveIfNeeded();
            return true;
        }
    }

    public static uint CaptureMask(Stroke s)
    {
        if (s == null) return 0;
        var kind = s.Kind;
        bool schemaKind = IsSchemaMarkerKind(kind);
        // 旧 .inkb（无 schema）里的历史噪音位不当作老师当前面板开关，避免把脏位记成默认。
        if (schemaKind && !s.FuncShowAreaRect) return 0;
        uint mask = 0;
        if (s.ShowAxes) mask |= BitShowAxes;
        if (s.Grid) mask |= BitGrid;
        if (s.ShowAsymptotes) mask |= BitShowAsymptotes;
        if (s.FocusTriangle) mask |= BitFocusTriangle;
        if (s.HyperbolaFocusTriangle) mask |= BitHyperbolaFocusTriangle;
        if (s.ParabolaShowFocus) mask |= BitParabolaShowFocus;
        if (s.ParabolaShowDirectrix) mask |= BitParabolaShowDirectrix;
        if (s.ParabolaShowDefinition) mask |= BitParabolaShowDefinition;
        if (s.FuncShowFormula) mask |= BitFuncShowFormula;
        if (s.FuncShowInverse) mask |= BitFuncShowInverse;
        if (!schemaKind && s.FuncShowAreaRect) mask |= BitFuncShowAreaRect;
        if (s.FuncShowInterval) mask |= BitFuncShowInterval;
        if (s.FuncShowFourCompare)
            mask |= BitFuncShowFourCompare | BitShowVertexLabels;   // ShowVertexLabels 复用该持久位
        if (s.FuncShowTangent) mask |= BitFuncShowTangent;
        if (s.CustomFuncShowDerivative) mask |= BitCustomFuncDerivative;
        if (s.CustomFuncShowCriticalPoints) mask |= BitCustomFuncCritical;
        if (s.CustomFuncShowScanLine) mask |= BitCustomFuncScanLine;
        return mask;
    }

    public static void ApplyMask(Stroke s, uint mask)
    {
        if (s == null) return;
        bool schemaKind = IsSchemaMarkerKind(s.Kind);
        if (schemaKind) s.FuncShowAreaRect = true;
        s.ShowAxes = (mask & BitShowAxes) != 0;
        s.Grid = (mask & BitGrid) != 0;
        s.ShowAsymptotes = (mask & BitShowAsymptotes) != 0;
        s.FocusTriangle = (mask & BitFocusTriangle) != 0;
        s.HyperbolaFocusTriangle = (mask & BitHyperbolaFocusTriangle) != 0;
        s.ParabolaShowFocus = (mask & BitParabolaShowFocus) != 0;
        s.ParabolaShowDirectrix = (mask & BitParabolaShowDirectrix) != 0;
        s.ParabolaShowDefinition = (mask & BitParabolaShowDefinition) != 0;
        s.FuncShowFormula = (mask & BitFuncShowFormula) != 0;
        s.FuncShowInverse = (mask & BitFuncShowInverse) != 0;
        if (!schemaKind) s.FuncShowAreaRect = (mask & BitFuncShowAreaRect) != 0;
        s.FuncShowInterval = (mask & BitFuncShowInterval) != 0;
        s.FuncShowFourCompare = (mask & (BitFuncShowFourCompare | BitShowVertexLabels)) != 0;
        s.FuncShowTangent = (mask & BitFuncShowTangent) != 0;
        if (s.Kind == StrokeKind.CustomFunc)
        {
            byte flags = 0;
            if ((mask & BitCustomFuncDerivative) != 0) flags |= Stroke.CustomFlagDerivative;
            if ((mask & BitCustomFuncCritical) != 0) flags |= Stroke.CustomFlagCriticalPoints;
            if ((mask & BitCustomFuncScanLine) != 0) flags |= Stroke.CustomFlagScanLine;
            s.CustomFuncFlags = flags;
        }
        // 打上 Solid2 / PlaneGeom2 / SpaceCoordinate / UnitCircle 对应 schema 标记（也兜住旧对象的噪音清理）。
        if (schemaKind)
        {
            s.FuncShowAreaRect = true;
            s.ShowVertexLabels = s.FuncShowFourCompare;
        }
        s.InvalidateMetrics();
    }

    /// <summary>面板显示名（Toast 用）。</summary>
    public static string NameOf(StrokeKind kind) => kind switch
    {
        StrokeKind.Line => "直线",
        StrokeKind.Rectangle => "矩形",
        StrokeKind.Ellipse => "椭圆",
        StrokeKind.Arrow => "箭头",
        StrokeKind.Circle => "圆",
        StrokeKind.Triangle => "三角形",
        StrokeKind.Parallelogram => "平行四边形",
        StrokeKind.Coordinate => "坐标系",
        StrokeKind.NumberLine => "数轴",
        StrokeKind.Parabola => "抛物线",
        StrokeKind.Hyperbola => "双曲线",
        StrokeKind.Sine => "正弦",
        StrokeKind.Cosine => "余弦",
        StrokeKind.Cylinder => "圆柱",
        StrokeKind.Cone => "圆锥",
        StrokeKind.Cuboid => "长方体",
        StrokeKind.Tetrahedron => "四面体",
        StrokeKind.Prism => "棱柱",
        StrokeKind.Pyramid => "棱锥",
        StrokeKind.Frustum => "棱台",
        StrokeKind.ConeFrustum => "圆台",
        StrokeKind.Sphere => "球",
        StrokeKind.Tangent => "正切",
        StrokeKind.Wave => "正弦型",
        StrokeKind.ConicEllipse => "焦点椭圆",
        StrokeKind.Star => "五角星",
        StrokeKind.Trapezoid => "梯形",
        StrokeKind.Sector => "扇形",
        StrokeKind.SpaceCoordinate => "空间坐标系",
        StrokeKind.RegularPentagon => "正五边形",
        StrokeKind.RegularHexagon => "正六边形",
        StrokeKind.RegularOctagon => "正八边形",
        StrokeKind.Reciprocal => "反比例函数",
        StrokeKind.Exponential => "指数函数",
        StrokeKind.Logarithmic => "对数函数",
        StrokeKind.PowerFunc => "幂函数",
        StrokeKind.Linear => "一次函数",
        StrokeKind.Quadratic => "二次函数",
        StrokeKind.CubicFunc => "三次函数",
        StrokeKind.CheckFunc => "对勾函数",
        StrokeKind.UnitCircle => "单位圆",
        StrokeKind.NormalDist => "正态分布",
        StrokeKind.CustomFunc => "自定义函数",
        _ => "图形",
    };

    /// <summary>测试隔离：清空内存缓存并重新从当前 <see cref="FilePath"/> 加载（下次访问时）。</summary>
    internal static void ReloadForTests()
    {
        lock (Gate)
        {
            _defaults = null;
            _loaded = false;
        }
    }

    private static void LoadIfNeeded()
    {
        if (_loaded) return;
        _loaded = true;
        var map = new Dictionary<StrokeKind, uint>();
        try
        {
            string path = FilePath;
            if (File.Exists(path))
            {
                foreach (string raw in File.ReadLines(path))
                {
                    int colon = raw.IndexOf(':');
                    if (colon <= 0) continue;
                    string key = raw.Substring(0, colon).Trim().Trim('"', ' ');
                    string val = raw.Substring(colon + 1).Trim().TrimEnd(',').Trim();
                    if (!int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int k)) continue;
                    if (!uint.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint bits)) continue;
                    if (k < 0 || k > 64 || bits == 0) continue;
                    map[(StrokeKind)k] = bits;
                }
            }
        }
        catch
        {
            // 静默降级：文件损坏 / 无权限 = 没有保存过任何偏好。
            map.Clear();
        }
        _defaults = map;
    }

    private static void SaveIfNeeded()
    {
        try
        {
            string path = FilePath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.Append("{\n  \"version\": 1,\n  \"defaults\": {\n");
            int written = 0;
            foreach (var kv in _defaults)
            {
                if (kv.Value == 0) continue;
                if (written > 0) sb.Append(",\n");
                sb.Append("    \"").Append(((int)kv.Key).ToString(CultureInfo.InvariantCulture))
                  .Append("\": ").Append(kv.Value.ToString(CultureInfo.InvariantCulture));
                written++;
            }
            if (written > 0) sb.Append('\n');
            sb.Append("  }\n}\n");
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // 静默降级：写不进去也不影响老师继续使用当前图形。
        }
    }
}
