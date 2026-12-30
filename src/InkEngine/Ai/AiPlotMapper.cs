// [职责] AI 作图原生映射器：把 PlotSpec 直接转换为 v11.3 原生数学对象（CustomFunc / 圆锥曲线 / Solid2 / PlaneGeom2），彻底取代旧 StrokeKind.Figure。
// [测试] --unittest AiPlot

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>
/// AI 识别作图 → v11.3 原生可交互数学对象。
/// 生成出的对象与老师手动从图形面板拖出的对象完全同源，天然享有公式编辑、参数动画、
/// 导数/零点极值/水平穿线/图像变换、焦点准线、高线/外接球/展开图/三心四线等全套能力。
/// </summary>
internal static class AiPlotMapper
{
    private static readonly Color4[] FunctionPalette =
    {
        new(0.12f, 0.14f, 0.18f, 1f),
        new(0.12f, 0.38f, 0.86f, 1f),
        new(0.82f, 0.16f, 0.16f, 1f),
        new(0.10f, 0.58f, 0.30f, 1f),
    };

    private static readonly Regex IdentRegex = new(@"\b[a-zA-Z_][a-zA-Z0-9_]*\b", RegexOptions.Compiled);

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "x", "e", "pi",
        "sin", "cos", "tan", "cot", "sec", "csc", "asin", "acos", "atan",
        "sqrt", "cbrt", "abs", "exp", "ln", "lg", "log", "log2", "log10", "log_2",
    };

    /// <summary>
    /// 把 <paramref name="spec"/> 转换为 1 个或多个可直接加入文档的原生 v11.3 <see cref="Stroke"/>。
    /// 坐标系以 <paramref name="targetBox"/>（画布坐标）为目标放置区域。
    /// </summary>
    internal static List<Stroke> BuildStrokes(PlotSpec spec, in RectF targetBox, float dpi,
                                              Color4 defaultInk)
    {
        var result = new List<Stroke>();
        if (spec == null) return result;
        float u = MathF.Max(0.75f, dpi);
        float strokeW = MathF.Max(2.4f, 3.2f * u);
        var box = targetBox.IsEmpty
            ? new RectF { MinX = 240f, MinY = 140f, MaxX = 1120f, MaxY = 740f }
            : targetBox;

        switch ((spec.Kind ?? "functions").Trim().ToLowerInvariant())
        {
            case "conic":
                BuildConic(spec, box, u, strokeW, defaultInk, result);
                break;
            case "solid":
                BuildSolid(spec, box, u, strokeW, defaultInk, result);
                break;
            case "plane":
                BuildPlane(spec, box, u, strokeW, defaultInk, result);
                break;
            default:
                BuildFunctions(spec, box, u, strokeW, result);
                break;
        }
        return result;
    }

    // ---- 函数（单条 / 多条同坐标系 / 含参 a / 分段函数）---------------------

    private static void BuildFunctions(PlotSpec spec, in RectF box, float u, float strokeW,
                                       List<Stroke> dst)
    {
        if (spec.Series.Count == 0) return;

        float xMin = float.IsFinite(spec.XMin) ? spec.XMin : -5f;
        float xMax = float.IsFinite(spec.XMax) ? spec.XMax : 5f;
        if (xMax <= xMin + 0.5f) { xMin = -5f; xMax = 5f; }

        float boxW = MathF.Max(320f * u, box.MaxX - box.MinX);
        float boxH = MathF.Max(240f * u, box.MaxY - box.MinY);
        float spanX = Math.Clamp(xMax - xMin, 2f, 24f);
        float unit = Math.Clamp(MathF.Min(boxW / spanX, boxH / 8f), 28f * u, 96f * u);

        // 原点落在画布箱体中：xMin<0<xMax 时按比例落原点，否则居中。
        float negUnits = xMin < 0f ? Math.Clamp(-xMin, 0.5f, 12f) : 1.5f;
        float posUnits = xMax > 0f ? Math.Clamp(xMax, 0.5f, 12f) : 1.5f;
        float totalW = (negUnits + posUnits) * unit;
        if (totalW > boxW)
        {
            unit = MathF.Max(20f * u, boxW / (negUnits + posUnits));
            totalW = (negUnits + posUnits) * unit;
        }
        float leftX = box.MinX + (boxW - totalW) * 0.5f;
        float ox = leftX + negUnits * unit;
        float oy = (box.MinY + box.MaxY) * 0.5f;
        float halfY = MathF.Min(boxH * 0.46f, MathF.Max(unit * 3.2f, 140f * u));

        int colorIdx = 0;
        bool firstAxes = true;

        foreach (var series in spec.Series)
        {
            var col = colorIdx == 0 && series.Color.A > 0.1f
                ? series.Color
                : FunctionPalette[colorIdx % FunctionPalette.Length];

            if (series.Pieces.Count > 0)
            {
                foreach (var piece in series.Pieces)
                {
                    if (string.IsNullOrWhiteSpace(piece.Expr)) continue;
                    string expr = NormalizeExprForCustomFunc(piece.Expr, spec.Params, out float paramA);
                    if (!ElemFuncCustom.Validate(expr, out _)) continue;

                    float pMin = piece.MinX.HasValue ? MathF.Max(xMin, piece.MinX.Value) : -negUnits;
                    float pMax = piece.MaxX.HasValue ? MathF.Min(xMax, piece.MaxX.Value) : posUnits;
                    float pNegPx = MathF.Max(0f, -pMin) * unit;
                    float pPosPx = MathF.Max(ElemFuncGeometry.MinHalfLocal, MathF.Max(0.05f, pMax) * unit);
                    if (pMax <= 0f) pPosPx = 0.05f * unit;
                    if (pMin >= 0f) pNegPx = 0f;

                    var s = CreateCustomFuncStroke(
                        expr, paramA, ox, oy, pPosPx, halfY, pNegPx, halfY, unit,
                        col, strokeW, showAxes: firstAxes, showFormula: firstAxes);
                    firstAxes = false;
                    dst.Add(s);
                }
                colorIdx++;
                continue;
            }

            if (string.IsNullOrWhiteSpace(series.Expr)) continue;
            string normExpr = NormalizeExprForCustomFunc(series.Expr, spec.Params, out float pa);
            if (!ElemFuncCustom.Validate(normExpr, out _)) continue;

            var stroke = CreateCustomFuncStroke(
                normExpr, pa, ox, oy,
                posUnits * unit, halfY, negUnits * unit, halfY, unit,
                col, strokeW, showAxes: firstAxes, showFormula: true);
            firstAxes = false;
            dst.Add(stroke);
            colorIdx++;
        }
    }

    private static Stroke CreateCustomFuncStroke(
        string expr, float paramA, float ox, float oy,
        float posHalfX, float posHalfY, float negHalfX, float negHalfY, float unit,
        Color4 color, float width, bool showAxes, bool showFormula)
    {
        var s = new Stroke
        {
            Tool = Tool.CustomFunc,
            Kind = StrokeKind.CustomFunc,
            Color = color,
            Width = width,
            ShowAxes = showAxes,
            ShowAsymptotes = false,
            FuncShowFormula = showFormula,
            CustomFuncExpr = expr,
            CustomFuncParamA = float.IsFinite(paramA) ? paramA : ElemFuncCustom.DefaultParamA,
            AxisGridStep = unit,
            FuncUnitLocal = unit,
            FuncNegHalfX = negHalfX,
            FuncNegHalfY = negHalfY,
        };
        s.AddPoint(ox, oy, 1f, 0);
        s.AddPoint(ox + MathF.Max(1f, posHalfX), oy - MathF.Max(1f, posHalfY), 1f, 0);
        s.RecomputeBounds();
        return s;
    }

    /// <summary>
    /// 把 AI 输出的表达式规整为 CustomFunc 可直接解析的表达式：
    ///   · 剥离前导 "y=" / "f(x)="；
    ///   · 若含参数且存在 "a"，保留 a 并取其默认值给 CustomFuncParamA；
    ///   · 若只用了一个非 a 参数（如 k / m），自动重命名为 a 接入原生 M3 动参滑块；
    ///   · 其它多出来的常数参数直接代换为默认值，保证表达式 100% 可求值。
    /// </summary>
    internal static string NormalizeExprForCustomFunc(
        string rawExpr, Dictionary<string, double> parameters, out float paramA)
    {
        paramA = ElemFuncCustom.DefaultParamA;
        string expr = (rawExpr ?? "").Trim();
        int eq = expr.IndexOf('=');
        if (eq >= 0 && eq < 8)
        {
            string lhs = expr[..eq].Trim();
            if (lhs.Equals("y", StringComparison.OrdinalIgnoreCase)
                || lhs.Equals("f(x)", StringComparison.OrdinalIgnoreCase)
                || lhs.Equals("g(x)", StringComparison.OrdinalIgnoreCase))
                expr = expr[(eq + 1)..].Trim();
        }
        if (expr.Length == 0) return expr;

        // 找出表达式里的非保留标识符（参数名）
        var usedParams = new List<string>();
        foreach (Match m in IdentRegex.Matches(expr))
        {
            string id = m.Value;
            if (ReservedNames.Contains(id)) continue;
            if (!usedParams.Exists(p => p.Equals(id, StringComparison.OrdinalIgnoreCase)))
                usedParams.Add(id);
        }

        if (usedParams.Count == 0) return expr;

        // 选一个主参数映射到原生 CustomFuncParamA（优先 'a'）
        string primary = usedParams.Find(p => p.Equals("a", StringComparison.OrdinalIgnoreCase))
                         ?? usedParams[0];

        if (parameters != null)
        {
            foreach (var kv in parameters)
            {
                if (kv.Key.Equals(primary, StringComparison.OrdinalIgnoreCase) && double.IsFinite(kv.Value))
                {
                    paramA = Math.Clamp((float)kv.Value, -ElemFuncCustom.ParamRangeLarge, ElemFuncCustom.ParamRangeLarge);
                    break;
                }
            }
        }

        // 替换标识符：primary → a，其余参数 → 默认数值
        return IdentRegex.Replace(expr, m =>
        {
            string id = m.Value;
            if (ReservedNames.Contains(id)) return id;
            if (id.Equals(primary, StringComparison.OrdinalIgnoreCase)) return "a";
            double val = 1.0;
            if (parameters != null)
            {
                foreach (var kv in parameters)
                {
                    if (kv.Key.Equals(id, StringComparison.OrdinalIgnoreCase) && double.IsFinite(kv.Value))
                    {
                        val = kv.Value;
                        break;
                    }
                }
            }
            string num = val.ToString("0.####", CultureInfo.InvariantCulture);
            return val < 0 ? "(" + num + ")" : num;
        });
    }

    // ---- 圆锥曲线（圆 / 椭圆 / 双曲线 / 抛物线）-------------------------------

    private static void BuildConic(PlotSpec spec, in RectF box, float u, float strokeW,
                                   Color4 defaultInk, List<Stroke> dst)
    {
        var c = spec.Conic;
        if (c == null) return;
        var col = c.Color.A > 0.1f ? c.Color : defaultInk;
        float cx = (box.MinX + box.MaxX) * 0.5f;
        float cy = (box.MinY + box.MaxY) * 0.5f;
        float maxW = MathF.Max(220f * u, (box.MaxX - box.MinX) * 0.62f);
        float maxH = MathF.Max(180f * u, (box.MaxY - box.MinY) * 0.62f);
        string type = (c.Type ?? "ellipse").Trim().ToLowerInvariant();

        if (type == "circle" || (type == "ellipse" && MathF.Abs(c.A - c.B) < 0.01f))
        {
            float r = MathF.Min(maxW, maxH) * 0.42f;
            var s = new Stroke
            {
                Tool = Tool.Circle,
                Kind = StrokeKind.Circle,
                Color = col,
                Width = strokeW,
                FuncShowAreaRect = true,
                ShowAsymptotes = false,
            };
            s.AddPoint(cx - r, cy - r, 1f, 0);
            s.AddPoint(cx + r, cy + r, 1f, 0);
            s.RecomputeBounds();
            dst.Add(s);
            return;
        }

        if (type == "ellipse")
        {
            float a = MathF.Max(0.2f, c.A);
            float b = MathF.Max(0.2f, c.B);
            bool vert = string.Equals(c.Axis, "y", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(c.Axis, "up", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(c.Axis, "down", StringComparison.OrdinalIgnoreCase);
            float rxMath = vert ? MathF.Min(a, b) : a;
            float ryMath = vert ? MathF.Max(a, b) : b;
            float scale = MathF.Min((maxW * 0.5f) / rxMath, (maxH * 0.5f) / ryMath);
            float rx = MathF.Max(40f * u, rxMath * scale);
            float ry = MathF.Max(30f * u, ryMath * scale);
            var s = new Stroke
            {
                Tool = Tool.ConicEllipse,
                Kind = StrokeKind.ConicEllipse,
                Color = col,
                Width = strokeW,
                ShowAxes = true,
                FocusTriangle = false,
            };
            s.AddPoint(cx - rx, cy - ry, 1f, 0);
            s.AddPoint(cx + rx, cy + ry, 1f, 0);
            s.RecomputeBounds();
            dst.Add(s);
            return;
        }

        if (type == "hyperbola")
        {
            float a = MathF.Max(0.2f, c.A);
            float b = MathF.Max(0.2f, c.B);
            bool vert = string.Equals(c.Axis, "y", StringComparison.OrdinalIgnoreCase);
            float unit = MathF.Min(maxW / (MathF.Max(a, b) * 5.2f), maxH / (MathF.Max(a, b) * 5.2f));
            unit = Math.Clamp(unit, 18f * u, 60f * u);
            float ax = MathF.Max(22f * u, (vert ? b : a) * unit);
            float by = MathF.Max(22f * u, (vert ? a : b) * unit);

            var s = new Stroke
            {
                Tool = Tool.Hyperbola,
                Kind = StrokeKind.Hyperbola,
                Color = col,
                Width = strokeW,
                ShowAxes = true,
                ShowAsymptotes = true,
                CurveAxis = vert ? CurveAxis.TransverseY : CurveAxis.TransverseX,
            };
            s.SetHyperbolaFromAsymptote(cx, cy, cx + ax, cy - by, 14f * u);
            // 取曲线上 t ≈ 1.35 的一点定开口与可视范围
            float ch = MathF.Cosh(1.35f);
            float sh = MathF.Sinh(1.35f);
            float px = vert ? cx + ax * sh : cx + ax * ch;
            float py = vert ? cy - by * ch : cy - by * sh;
            s.SetHyperbolaThroughPoint(px, py);
            s.RecomputeBounds();
            dst.Add(s);
            return;
        }

        // parabola
        {
            float p = MathF.Max(0.25f, c.A);
            var axis = (c.Axis ?? "right").Trim().ToLowerInvariant() switch
            {
                "left" => CurveAxis.OpenLeft,
                "up" => CurveAxis.OpenUp,
                "down" => CurveAxis.OpenDown,
                _ => CurveAxis.OpenRight,
            };
            float pPx = Math.Clamp(p * 32f * u, 28f * u, 110f * u);
            float reach = MathF.Min(maxW, maxH) * 0.42f;
            float spread = MathF.Sqrt(2f * pPx * reach);
            Vector2 end = axis switch
            {
                CurveAxis.OpenLeft => new Vector2(cx - reach, cy - spread),
                CurveAxis.OpenUp => new Vector2(cx + spread, cy - reach),
                CurveAxis.OpenDown => new Vector2(cx + spread, cy + reach),
                _ => new Vector2(cx + reach, cy - spread),
            };
            var s = new Stroke
            {
                Tool = Tool.Parabola,
                Kind = StrokeKind.Parabola,
                Color = col,
                Width = strokeW,
                ShowAxes = true,
                CurveAxis = axis,
            };
            s.SetParabolaVertex(cx, cy);
            s.SetParabolaThroughPoint(end.X, end.Y);
            s.RecomputeBounds();
            dst.Add(s);
        }
    }

    // ---- 立体几何（全部走 v11.3 Solid2 原生对象）------------------------------

    private static void BuildSolid(PlotSpec spec, in RectF box, float u, float strokeW,
                                   Color4 defaultInk, List<Stroke> dst)
    {
        var (kind, sides, isCube) = ResolveSolidKind(spec);
        float cx = (box.MinX + box.MaxX) * 0.5f;
        float cy = (box.MinY + box.MaxY) * 0.5f;
        float side = MathF.Min(MathF.Max(220f * u, (box.MaxX - box.MinX) * 0.46f),
                               MathF.Max(220f * u, (box.MaxY - box.MinY) * 0.54f));

        var s = new Stroke
        {
            Tool = ToolOfSolidKind(kind),
            Kind = kind,
            Color = defaultInk,
            Width = strokeW,
            PrismSides = sides,
            ShowAsymptotes = false,
            ParabolaShowDefinition = false,
            FuncShowFormula = false,
            FuncShowInverse = false,
            FuncShowAreaRect = true,   // Solid2 schema 标记
            TrigPeriods = 1,           // 标准视角
        };

        if (kind == StrokeKind.Cuboid)
        {
            float w = isCube ? side * 0.72f : side * 0.88f;
            float h = isCube ? w : side * 0.64f;
            float x0 = cx - w * 0.5f;
            float yBottom = cy + h * 0.5f;
            s.SetCuboidBase(x0, yBottom - w * 0.35f, x0 + w, yBottom);
            s.SetCuboidHeight(yBottom - h, 24f * u);
        }
        else if (kind is StrokeKind.Prism or StrokeKind.Pyramid or StrokeKind.Frustum)
        {
            float bw = side * 0.82f;
            float bh = side * 0.34f;
            float yBaseBottom = cy + side * 0.44f;
            s.SetPrismBase(cx - bw * 0.5f, yBaseBottom - bh, cx + bw * 0.5f, yBaseBottom);
            s.SetPrismApex(cx, cy - side * 0.44f);
        }
        else
        {
            // Cylinder / Cone / ConeFrustum / Sphere
            float rw = kind == StrokeKind.Sphere ? side * 0.84f : side * 0.68f;
            float rh = kind == StrokeKind.Sphere ? rw : side * 0.88f;
            s.SetSolidBox(cx - rw * 0.5f, cy - rh * 0.5f, cx + rw * 0.5f, cy + rh * 0.5f);
        }

        s.RecomputeBounds();
        dst.Add(s);
    }

    internal static (StrokeKind Kind, int Sides, bool IsCube) ResolveSolidKind(PlotSpec spec)
    {
        string raw = ((spec?.SolidType ?? "") + " " + (spec?.Title ?? "")).Trim().ToLowerInvariant();
        int sides = spec != null && spec.SolidSides is >= 3 and <= 6 ? spec.SolidSides : 0;

        if (raw.Contains("sphere") || raw.Contains("球"))
            return (StrokeKind.Sphere, 4, false);
        if (raw.Contains("conefrustum") || raw.Contains("cone_frustum") || raw.Contains("圆台"))
            return (StrokeKind.ConeFrustum, 4, false);
        if (raw.Contains("cone") || raw.Contains("圆锥"))
            return (StrokeKind.Cone, 4, false);
        if (raw.Contains("cylinder") || raw.Contains("圆柱"))
            return (StrokeKind.Cylinder, 4, false);
        if (raw.Contains("frustum") || raw.Contains("棱台"))
            return (StrokeKind.Frustum, sides > 0 ? sides : InferSides(raw, 4), false);
        if (raw.Contains("pyramid") || raw.Contains("tetra") || raw.Contains("棱锥") || raw.Contains("四面体"))
            return (StrokeKind.Pyramid, sides > 0 ? sides : InferSides(raw, raw.Contains("四面体") || raw.Contains("tetra") ? 3 : 4), false);
        if (raw.Contains("prism") || raw.Contains("棱柱"))
            return (StrokeKind.Prism, sides > 0 ? sides : InferSides(raw, 3), false);
        if (raw.Contains("cube") || raw.Contains("正方体") || raw.Contains("立方体"))
            return (StrokeKind.Cuboid, 4, true);
        if (raw.Contains("cuboid") || raw.Contains("长方体"))
            return (StrokeKind.Cuboid, 4, false);

        // 根据点数量兜底推断
        int pts = spec?.Figure?.Points3D.Count ?? 0;
        if (pts == 4) return (StrokeKind.Pyramid, 3, false);
        if (pts == 5) return (StrokeKind.Pyramid, 4, false);
        if (pts == 6) return (StrokeKind.Prism, 3, false);
        return (StrokeKind.Cuboid, 4, true);
    }

    private static int InferSides(string text, int fallback)
    {
        if (text.Contains("三") || text.Contains("3") || text.Contains("tri")) return 3;
        if (text.Contains("四") || text.Contains("4") || text.Contains("quad") || text.Contains("square")) return 4;
        if (text.Contains("五") || text.Contains("5") || text.Contains("pent")) return 5;
        if (text.Contains("六") || text.Contains("6") || text.Contains("hex")) return 6;
        return fallback;
    }

    private static Tool ToolOfSolidKind(StrokeKind kind) => kind switch
    {
        StrokeKind.Prism => Tool.Prism,
        StrokeKind.Pyramid => Tool.Pyramid,
        StrokeKind.Frustum => Tool.Frustum,
        StrokeKind.Cylinder => Tool.Cylinder,
        StrokeKind.Cone => Tool.Cone,
        StrokeKind.ConeFrustum => Tool.ConeFrustum,
        StrokeKind.Sphere => Tool.Sphere,
        _ => Tool.Cuboid,
    };

    // ---- 平面几何（全部走 v11.3 PlaneGeom2 / 原生图形）------------------------

    private static void BuildPlane(PlotSpec spec, in RectF box, float u, float strokeW,
                                   Color4 defaultInk, List<Stroke> dst)
    {
        string raw = ((spec?.PlaneType ?? "") + " " + (spec?.Title ?? "")).Trim().ToLowerInvariant();
        float cx = (box.MinX + box.MaxX) * 0.5f;
        float cy = (box.MinY + box.MaxY) * 0.5f;
        float maxW = MathF.Max(220f * u, (box.MaxX - box.MinX) * 0.52f);
        float maxH = MathF.Max(180f * u, (box.MaxY - box.MinY) * 0.54f);

        if (raw.Contains("circle") || raw.Contains("圆"))
        {
            float r = MathF.Min(maxW, maxH) * 0.45f;
            var s = new Stroke
            {
                Tool = Tool.Circle, Kind = StrokeKind.Circle,
                Color = defaultInk, Width = strokeW,
                FuncShowAreaRect = true, ShowAsymptotes = false,
            };
            s.AddPoint(cx - r, cy - r, 1f, 0);
            s.AddPoint(cx + r, cy + r, 1f, 0);
            s.RecomputeBounds();
            dst.Add(s);
            return;
        }

        if (raw.Contains("parallelogram") || raw.Contains("平行四边形"))
        {
            float hw = maxW * 0.42f, hh = maxH * 0.34f;
            var s = new Stroke
            {
                Tool = Tool.Parallelogram, Kind = StrokeKind.Parallelogram,
                Color = defaultInk, Width = strokeW,
            };
            s.AddPoint(cx - hw, cy - hh, 1f, 0);
            s.AddPoint(cx + hw, cy + hh, 1f, 0);
            s.RecomputeBounds();
            dst.Add(s);
            return;
        }

        if (raw.Contains("trapezoid") || raw.Contains("梯形"))
        {
            float hw = maxW * 0.44f, hh = maxH * 0.36f;
            var s = new Stroke
            {
                Tool = Tool.Trapezoid, Kind = StrokeKind.Trapezoid,
                Color = defaultInk, Width = strokeW,
            };
            s.AddPoint(cx - hw, cy - hh, 1f, 0);
            s.AddPoint(cx + hw, cy + hh, 1f, 0);
            s.RecomputeBounds();
            dst.Add(s);
            return;
        }

        if (raw.Contains("rect") || raw.Contains("square") || raw.Contains("矩形") || raw.Contains("长方形") || raw.Contains("正方形"))
        {
            bool sq = raw.Contains("square") || raw.Contains("正方形");
            float hw = sq ? MathF.Min(maxW, maxH) * 0.40f : maxW * 0.44f;
            float hh = sq ? hw : maxH * 0.34f;
            var s = new Stroke
            {
                Tool = Tool.Rectangle, Kind = StrokeKind.Rectangle,
                Color = defaultInk, Width = strokeW,
            };
            s.AddPoint(cx - hw, cy - hh, 1f, 0);
            s.AddPoint(cx + hw, cy + hh, 1f, 0);
            s.RecomputeBounds();
            dst.Add(s);
            return;
        }

        if (raw.Contains("pentagon") || raw.Contains("五边形"))
        {
            float r = MathF.Min(maxW, maxH) * 0.42f;
            var s = new Stroke
            {
                Tool = Tool.RegularPentagon, Kind = StrokeKind.RegularPentagon,
                Color = defaultInk, Width = strokeW,
            };
            s.AddPoint(cx - r, cy - r, 1f, 0);
            s.AddPoint(cx + r, cy + r, 1f, 0);
            s.RecomputeBounds();
            dst.Add(s);
            return;
        }

        if (raw.Contains("hexagon") || raw.Contains("六边形"))
        {
            float r = MathF.Min(maxW, maxH) * 0.42f;
            var s = new Stroke
            {
                Tool = Tool.RegularHexagon, Kind = StrokeKind.RegularHexagon,
                Color = defaultInk, Width = strokeW,
            };
            s.AddPoint(cx - r, cy - r, 1f, 0);
            s.AddPoint(cx + r, cy + r, 1f, 0);
            s.RecomputeBounds();
            dst.Add(s);
            return;
        }

        // 默认或三角形：优先用 AI 返回的精确 3 顶点坐标，保留直角/等腰/等边比例
        var tri = new Stroke
        {
            Tool = Tool.Triangle,
            Kind = StrokeKind.Triangle,
            Color = defaultInk,
            Width = strokeW,
            FuncShowAreaRect = true,   // PlaneGeom2 schema 标记
            ShowAsymptotes = false,
        };
        if (spec?.Figure?.Points2D != null && spec.Figure.Points2D.Count >= 3)
        {
            var pts = new List<Vector2>(3);
            foreach (var name in new[] { "A", "B", "C" })
                if (spec.Figure.Points2D.TryGetValue(name, out var p)) pts.Add(p);
            if (pts.Count < 3)
            {
                pts.Clear();
                foreach (var p in spec.Figure.Points2D.Values)
                {
                    pts.Add(p);
                    if (pts.Count == 3) break;
                }
            }
            float minX = MathF.Min(pts[0].X, MathF.Min(pts[1].X, pts[2].X));
            float maxX = MathF.Max(pts[0].X, MathF.Max(pts[1].X, pts[2].X));
            float minY = MathF.Min(pts[0].Y, MathF.Min(pts[1].Y, pts[2].Y));
            float maxY = MathF.Max(pts[0].Y, MathF.Max(pts[1].Y, pts[2].Y));
            float bw = MathF.Max(0.1f, maxX - minX);
            float bh = MathF.Max(0.1f, maxY - minY);
            float sc = MathF.Min(maxW / bw, maxH / bh);
            float ox = cx - bw * sc * 0.5f;
            float oy = cy + bh * sc * 0.5f;
            for (int i = 0; i < 3; i++)
                tri.AddPoint(ox + (pts[i].X - minX) * sc, oy - (pts[i].Y - minY) * sc, 1f, 0);
        }
        else
        {
            float hw = maxW * 0.42f, hh = maxH * 0.40f;
            tri.AddPoint(cx, cy - hh, 1f, 0);
            tri.AddPoint(cx - hw, cy + hh, 1f, 0);
            tri.AddPoint(cx + hw, cy + hh, 1f, 0);
        }
        tri.RecomputeBounds();
        dst.Add(tri);
    }
}
