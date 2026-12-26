// [职责] 高三导数「自定义函数 y = f(x)」（StrokeKind.CustomFunc）纯数学：PlotExpression 解析缓存 + 隐式乘号容错、四向窗口自适应采样 / 断崖断枝、中心差分求导、区间函数值、解析式美化与新建视野。
// [测试] --unittest CustomFuncAndTemplates

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace InkEngine;

internal static class ElemFuncCustom
{
    public const string DefaultExpression = "x*exp(x)";
    public const float DefaultHalfXUnits = 3.5f;
    public const float DefaultLeftUnits = 1.5f;
    public const float DefaultRightUnits = 3.5f;
    public const float DerivativeH = 1e-4f;
    public const int ExpressionMaxLength = 256;

    private const int SampleBudget = 2800;
    private const int SampleMaxDepth = 4;
    private const float SampleErrorPx = 0.45f;
    private const int CacheSoftLimit = 512;

    private sealed class Compiled
    {
        public PlotExpression Expr;
        public string Error;
    }

    private static readonly ConcurrentDictionary<string, Compiled> Cache =
        new(StringComparer.Ordinal);

    private static readonly string[] KnownNames =
    {
        "cbrt", "asin", "acos", "atan", "sqrt", "log10", "log_2", "log2",
        "cot", "sec", "csc", "sin", "cos", "tan", "abs", "exp", "log", "ln",
        "pi", "x", "e",
    };

    private static readonly HashSet<string> FunctionNames = new(StringComparer.Ordinal)
    {
        "sin", "cos", "tan", "cot", "sec", "csc", "asin", "acos", "atan",
        "sqrt", "abs", "exp", "ln", "log", "log10", "log_2", "log2", "cbrt",
    };

    public static bool IsKind(StrokeKind kind) => kind == StrokeKind.CustomFunc;

    // =====================================================================
    //  解析 / 缓存（NativeAOT 零反射；每帧只查表，不重复解析）
    // =====================================================================

    private static Compiled GetCompiled(string raw)
    {
        string key = (raw ?? "").Trim();
        if (key.Length == 0) key = DefaultExpression;
        if (Cache.TryGetValue(key, out var hit)) return hit;

        Compiled compiled;
        if (key.Length > ExpressionMaxLength)
        {
            compiled = new Compiled { Error = "表达式过长（最多 " + ExpressionMaxLength + " 个字符）" };
        }
        else
        {
            try
            {
                string body = StripLeadingY(key);
                if (string.IsNullOrWhiteSpace(body))
                {
                    compiled = new Compiled { Error = "表达式为空" };
                }
                else
                {
                    string prepared = NormalizeUnicode(body);
                    prepared = InsertImplicitMultiplication(prepared);
                    var expr = PlotExpression.Parse(prepared);
                    compiled = expr == null
                        ? new Compiled { Error = "表达式无法解析" }
                        : new Compiled { Expr = expr };
                }
            }
            catch (FormatException ex)
            {
                compiled = new Compiled { Error = ex.Message };
            }
            catch (Exception)
            {
                compiled = new Compiled { Error = "表达式无法解析" };
            }
        }
        if (Cache.Count > CacheSoftLimit) Cache.Clear();
        Cache[key] = compiled;
        return compiled;
    }

    public static bool Validate(string raw, out string error)
    {
        var c = GetCompiled(raw);
        error = c.Error ?? "";
        return c.Expr != null;
    }

    public static string ErrorOf(string raw) => GetCompiled(raw).Error ?? "";

    private static string StripLeadingY(string raw)
    {
        string s = (raw ?? "").Trim();
        if (s.Length >= 2 && (s[0] == 'y' || s[0] == 'Y'))
        {
            int i = 1;
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            if (i < s.Length && s[i] == '=') return s[(i + 1)..].Trim();
        }
        return s;
    }

    private static string NormalizeUnicode(string s)
    {
        return s.Replace("⁻ˣ", "^-x", StringComparison.Ordinal)
                .Replace("ˣ", "^x", StringComparison.Ordinal)
                .Replace("²", "^2", StringComparison.Ordinal)
                .Replace("³", "^3", StringComparison.Ordinal)
                .Replace("log₂", "log2", StringComparison.Ordinal)
                .Replace("·", "*", StringComparison.Ordinal)
                .Replace("⋅", "*", StringComparison.Ordinal)
                .Replace("×", "*", StringComparison.Ordinal)
                .Replace("÷", "/", StringComparison.Ordinal)
                .Replace("−", "-", StringComparison.Ordinal)
                .Replace("–", "-", StringComparison.Ordinal)
                .Replace("（", "(", StringComparison.Ordinal)
                .Replace("）", ")", StringComparison.Ordinal)
                .Replace("**", "^", StringComparison.Ordinal);
    }

    private readonly struct Tok
    {
        public readonly char Kind; // n 数字 / v 变量常量 / f 函数 / u 未知标识 / ( / ) / o 运算符
        public readonly string Text;
        public Tok(char kind, string text) { Kind = kind; Text = text; }
    }

    private static bool IsFuncName(string name)
        => FunctionNames.Contains(name.ToLowerInvariant());

    /// <summary>
    /// 常见隐式乘号容错：`2x` → `2*x`、`xe^x` → `x*e^x`、`xsin(x)` → `x*sin(x)`、`2(x+1)` → `2*(x+1)`；
    /// 同时把 `2e^x` 的数字与常量 e 分开（避免被当成科学计数法 `2e` 解析失败）。
    /// </summary>
    internal static string InsertImplicitMultiplication(string s)
    {
        var toks = new List<Tok>(s.Length + 4);
        int i = 0, n = s.Length;
        while (i < n)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (char.IsDigit(c) || c == '.')
            {
                int st = i;
                while (i < n && char.IsDigit(s[i])) i++;
                if (i < n && s[i] == '.')
                {
                    i++;
                    while (i < n && char.IsDigit(s[i])) i++;
                }
                if (i < n && (s[i] == 'e' || s[i] == 'E'))
                {
                    int save = i;
                    int j = i + 1;
                    if (j < n && (s[j] == '+' || s[j] == '-')) j++;
                    if (j < n && char.IsDigit(s[j]))
                    {
                        i = j;
                        while (i < n && char.IsDigit(s[i])) i++;
                    }
                    else i = save;
                }
                toks.Add(new Tok('n', s[st..i]));
                continue;
            }
            if (char.IsLetter(c) || c == '_')
            {
                string match = null;
                for (int k = 0; k < KnownNames.Length; k++)
                {
                    string name = KnownNames[k];
                    if (i + name.Length <= n
                        && string.Compare(s, i, name, 0, name.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        match = name;
                        break;
                    }
                }
                if (match != null)
                {
                    toks.Add(new Tok(IsFuncName(match) ? 'f' : 'v', match.ToLowerInvariant()));
                    i += match.Length;
                    continue;
                }
                int st = i;
                while (i < n && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
                toks.Add(new Tok('u', s[st..i].ToLowerInvariant()));
                continue;
            }
            if (c == '(') { toks.Add(new Tok('(', "(")); i++; continue; }
            if (c == ')') { toks.Add(new Tok(')', ")")); i++; continue; }
            toks.Add(new Tok('o', c.ToString()));
            i++;
        }

        var sb = new StringBuilder(s.Length + 8);
        for (int t = 0; t < toks.Count; t++)
        {
            if (t > 0)
            {
                var p = toks[t - 1];
                var q = toks[t];
                bool prevValue = p.Kind is 'n' or 'v' or ')';
                bool nextValue = q.Kind is 'n' or 'v' or 'f' or 'u' or '(';
                if (prevValue && nextValue) sb.Append('*');
            }
            sb.Append(toks[t].Text);
        }
        return sb.ToString();
    }

    public static float Eval(Stroke s, double x)
        => s == null ? float.NaN : Eval(s.CustomFuncExpr, x);

    /// <summary>求值（数学 double；非有限 / 未定义返回 NaN）。</summary>
    public static float Eval(string raw, double x)
    {
        if (!double.IsFinite(x)) return float.NaN;
        var c = GetCompiled(raw);
        if (c.Expr == null) return float.NaN;
        double v = c.Expr.Eval(x);
        if (!double.IsFinite(v)) return float.NaN;
        if (Math.Abs(v) > 1e12) return v > 0 ? 1e12f : -1e12f;
        return (float)v;
    }

    /// <summary>
    /// 中心差分求导 f'(x0) ≈ (f(x0+h) − f(x0−h))/(2h)，h = 1e-4；
    /// 定义域边界（一侧非有限）自动退化为单侧差分。
    /// </summary>
    public static bool TryDerivative(string raw, double x0, out double slope)
    {
        slope = double.NaN;
        if (!double.IsFinite(x0)) return false;
        var c = GetCompiled(raw);
        if (c.Expr == null) return false;
        double f0 = c.Expr.Eval(x0);
        if (!double.IsFinite(f0)) return false;
        const double h = DerivativeH;
        double fp = c.Expr.Eval(x0 + h);
        double fm = c.Expr.Eval(x0 - h);
        bool okP = double.IsFinite(fp), okM = double.IsFinite(fm);
        double d;
        if (okP && okM) d = (fp - fm) / (2.0 * h);
        else if (okP) d = (fp - f0) / h;
        else if (okM) d = (f0 - fm) / h;
        else return false;
        if (!double.IsFinite(d)) return false;
        slope = d;
        return true;
    }

    /// <summary>数值前向居中差分为正切提供 y0 / 斜率（float）。</summary>
    public static bool TryValueAndSlope(Stroke s, float x0, out float y0, out float slope)
    {
        y0 = 0f; slope = 0f;
        if (s == null || !IsKind(s.Kind)) return false;
        y0 = Eval(s.CustomFuncExpr, x0);
        if (!float.IsFinite(y0)) return false;
        if (!TryDerivative(s.CustomFuncExpr, x0, out double d)) return false;
        if (Math.Abs(d) > 1e12) return false;
        slope = (float)d;
        return float.IsFinite(slope);
    }

    // =====================================================================
    //  四向视野窗口采样：自适应加密 + 断崖 / 渐近线断枝 + 精确裁剪
    // =====================================================================

    private readonly struct Sample
    {
        public readonly float X, Y;
        public Sample(float x, float y) { X = x; Y = y; }
    }

    public static void SampleCustom(Stroke s, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, List<List<Vector2>> result)
        => SampleCustom(s?.CustomFuncExpr ?? DefaultExpression, o, unit,
            minU, maxU, minV, maxV, result);

    public static void SampleCustom(string rawExpr, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, List<List<Vector2>> result)
    {
        if (result == null || !(maxU > minU) || !(maxV > minV)
            || !float.IsFinite(unit) || unit <= 1e-4f) return;
        var c = GetCompiled(rawExpr);
        if (c.Expr == null) return;

        float spanPx = MathF.Max(maxU - minU, maxV - minV) * unit;
        int baseN = Math.Clamp((int)MathF.Ceiling(spanPx / 1.5f), 96, 480);
        var samples = new List<Sample>(baseN + 256);
        int budget = SampleBudget;

        double x0 = minU;
        double d0 = c.Expr.Eval(x0);
        samples.Add(new Sample((float)x0, FiniteOrNaN(d0)));
        for (int i = 0; i < baseN; i++)
        {
            double x1 = minU + (maxU - minU) * (i + 1) / (double)baseN;
            double d1 = c.Expr.Eval(x1);
            float y0 = samples[^1].Y;
            float y1 = FiniteOrNaN(d1);
            EmitSegment(c.Expr, (float)x0, y0, (float)x1, y1, 0, unit, ref budget, samples);
            x0 = x1;
        }

        float height = maxV - minV;
        var cur = new List<Vector2>(64);
        void Flush()
        {
            if (cur.Count >= 2) result.Add(new List<Vector2>(cur));
            cur.Clear();
        }

        bool havePrev = false;
        Sample prev = default;
        for (int i = 0; i < samples.Count; i++)
        {
            var smp = samples[i];
            if (!float.IsFinite(smp.Y))
            {
                Flush();
                havePrev = false;
                continue;
            }
            if (!havePrev)
            {
                prev = smp;
                havePrev = true;
                continue;
            }
            if (ShouldBreakStep(c.Expr, prev.X, prev.Y, smp.X, smp.Y, minV, maxV, height))
            {
                Flush();
                prev = smp;
                continue;
            }
            if (!ClipSegment(prev.X, prev.Y, smp.X, smp.Y, minU, maxU, minV, maxV,
                    out double ax, out double ay, out double bx, out double by))
            {
                Flush();
                prev = smp;
                continue;
            }
            var qa = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, (float)ax, (float)ay);
            var qb = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, (float)bx, (float)by);
            if (cur.Count == 0)
            {
                cur.Add(qa);
            }
            else if (Vector2.DistanceSquared(cur[^1], qa) > 0.04f)
            {
                Flush();
                cur.Add(qa);
            }
            cur.Add(qb);
            prev = smp;
        }
        Flush();
    }

    private static float FiniteOrNaN(double v)
    {
        if (!double.IsFinite(v)) return float.NaN;
        if (Math.Abs(v) > 1e12) return v > 0 ? 1e12f : -1e12f;
        return (float)v;
    }

    private static void EmitSegment(PlotExpression expr, float x0, float y0, float x1, float y1,
        int depth, float unit, ref int budget, List<Sample> dst)
    {
        if (!(x1 > x0)) { dst.Add(new Sample(x1, y1)); return; }
        if (depth >= SampleMaxDepth || budget <= 0
            || !float.IsFinite(y0) || !float.IsFinite(y1))
        {
            dst.Add(new Sample(x1, y1));
            return;
        }
        float xm = (x0 + x1) * 0.5f;
        if (!(xm > x0 && xm < x1)) { dst.Add(new Sample(x1, y1)); return; }
        double dm = expr.Eval(xm);
        float ym = FiniteOrNaN(dm);
        bool refine = !float.IsFinite(ym);
        if (!refine)
        {
            float chord = (y0 + y1) * 0.5f;
            // 垂直偏差换算到屏幕像素：只对接近视野的段加密；远离窗口的段交给断崖检测。
            float dev = MathF.Abs(ym - chord) * unit;
            bool nearView = (y0 <= 1e4f && y1 <= 1e4f && y0 >= -1e4f && y1 >= -1e4f);
            if (nearView && dev > SampleErrorPx) refine = true;
        }
        if (!refine)
        {
            dst.Add(new Sample(x1, y1));
            return;
        }
        budget--;
        if (!float.IsFinite(ym))
        {
            // 中点恰在定义域外 / 奇点：插入断点样本，后续在这里断开。
            dst.Add(new Sample(xm, float.NaN));
            dst.Add(new Sample(x1, y1));
            return;
        }
        EmitSegment(expr, x0, y0, xm, ym, depth + 1, unit, ref budget, dst);
        EmitSegment(expr, xm, ym, x1, y1, depth + 1, unit, ref budget, dst);
    }

    private static float SampleMidpoint(PlotExpression expr, float x0, float x1)
    {
        float xm = (x0 + x1) * 0.5f;
        if (!(xm > x0 && xm < x1)) return float.NaN;
        return FiniteOrNaN(expr.Eval(xm));
    }

    /// <summary>相邻两点是否跨过断崖 / 渐近线（NaN、无穷、两侧远离视野且反号、中点奇点）。</summary>
    private static bool ShouldBreakStep(PlotExpression expr, float x0, float y0,
        float x1, float y1, float minV, float maxV, float height)
    {
        if (!float.IsFinite(y0) || !float.IsFinite(y1)) return true;
        if (height <= 1e-5f) return false;
        bool y0Out = y0 < minV - 1e-4f || y0 > maxV + 1e-4f;
        bool y1Out = y1 < minV - 1e-4f || y1 > maxV + 1e-4f;
        bool opposite = (y0 < 0f) != (y1 < 0f);
        if (opposite && y0Out && y1Out
            && MathF.Abs(y0) > height * 0.75f && MathF.Abs(y1) > height * 0.75f)
            return true;
        if (MathF.Abs(y1 - y0) > height * 0.75f)
        {
            float ym = SampleMidpoint(expr, x0, x1);
            if (!float.IsFinite(ym)) return true;
            if (opposite && MathF.Abs(ym) > MathF.Max(MathF.Abs(y0), MathF.Abs(y1)) * 1.35f + height)
                return true;
            if (MathF.Abs(ym) > 4f * (MathF.Max(MathF.Abs(y0), MathF.Abs(y1)) + height))
                return true;
        }
        return false;
    }

    /// <summary>区间采样 / 高亮用：数学 x 相邻点是否应断开（NaN 或跨极点）。</summary>
    public static bool IsBreakBetween(Stroke s, float x0, float y0, float x1, float y1,
        float minV, float maxV)
    {
        if (s == null || !IsKind(s.Kind)) return true;
        if (!float.IsFinite(y0) || !float.IsFinite(y1)) return true;
        var c = GetCompiled(s.CustomFuncExpr);
        if (c.Expr == null) return true;
        return ShouldBreakStep(c.Expr, x0, y0, x1, y1, minV, maxV, maxV - minV);
    }

    private static bool ClipSegment(double x0, double y0, double x1, double y1,
        float minU, float maxU, float minV, float maxV,
        out double ax, out double ay, out double bx, out double by)
    {
        ax = ay = bx = by = 0;
        if (!(maxU > minU) || !(maxV > minV)) return false;
        if (!double.IsFinite(x0) || !double.IsFinite(y0) || !double.IsFinite(x1) || !double.IsFinite(y1))
            return false;
        double t0 = 0.0, t1 = 1.0;
        double dx = x1 - x0, dy = y1 - y0;

        bool Clip(double p, double q)
        {
            if (Math.Abs(p) < 1e-18) return q >= 0.0;
            double r = q / p;
            if (p < 0.0)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }
            return true;
        }

        if (!Clip(-dx, x0 - minU)) return false;
        if (!Clip(dx, maxU - x0)) return false;
        if (!Clip(-dy, y0 - minV)) return false;
        if (!Clip(dy, maxV - y0)) return false;
        if (t1 < t0 - 1e-12) return false;
        ax = x0 + dx * t0; ay = y0 + dy * t0;
        bx = x0 + dx * t1; by = y0 + dy * t1;
        // 单点相交（相切于边界）不构成可画线段。
        return Math.Abs(bx - ax) > 1e-12 || Math.Abs(by - ay) > 1e-12;
    }

    // =====================================================================
    //  新建默认视野（拖动期每帧按当前外框宽重算格距，绝不首帧锁死）
    // =====================================================================

    public static void ApplyCreationView(Stroke s, bool keepUnit)
    {
        if (s == null || !IsKind(s.Kind) || s.Points.Count < 2) return;
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        float posX = MathF.Max(ElemFuncGeometry.MinHalfLocal, MathF.Abs(s.Points[1].X - o.X));
        float posY = MathF.Max(ElemFuncGeometry.MinHalfLocal, MathF.Abs(s.Points[1].Y - o.Y));
        float dragUnit = MathF.Max(ElemFuncGeometry.MinHalfLocal, posX / DefaultHalfXUnits);
        float unit = !keepUnit
            ? dragUnit
            : (float.IsFinite(s.FuncUnitLocal) && s.FuncUnitLocal >= 4f ? s.FuncUnitLocal : dragUnit);
        if (!keepUnit) s.SetFuncUnitLocal(unit);
        // 外框保持用户拖出的方向与尺寸；负半宽 / 负半高与正半轴对称，不翻转指针落点。
        s.SetFuncNegHalf(posX, posY);
    }

    // =====================================================================
    //  区间 [x1, x2] 默认范围与求值
    // =====================================================================

    public static void DefaultInterval(Stroke s, float minU, float maxU, out float a, out float b)
    {
        a = Math.Clamp(-DefaultLeftUnits, minU, maxU);
        b = Math.Clamp(DefaultRightUnits, minU, maxU);
        if (!(b > a + 0.15f))
        {
            a = minU;
            b = maxU;
        }
        if (s == null) return;
        float lo = MathF.Max(minU, a);
        float hi = MathF.Min(maxU, b);
        if (!(hi > lo)) return;
        // 把默认区间收紧到可见定义域内：从左端 / 右端向内找第一个有限值。
        const int steps = 48;
        float first = float.NaN, last = float.NaN;
        for (int i = 0; i <= steps; i++)
        {
            float x = lo + (hi - lo) * i / (float)steps;
            float y = Eval(s.CustomFuncExpr, x);
            if (!float.IsFinite(y)) continue;
            if (float.IsNaN(first)) first = x;
            last = x;
        }
        if (float.IsNaN(first))
        {
            // 默认区间全在定义域外：扫描整个可见窗口。
            for (int i = 0; i <= steps; i++)
            {
                float x = minU + (maxU - minU) * i / (float)steps;
                float y = Eval(s.CustomFuncExpr, x);
                if (!float.IsFinite(y)) continue;
                if (float.IsNaN(first)) first = x;
                last = x;
            }
        }
        if (!float.IsNaN(first))
        {
            a = MathF.Max(minU, first);
            b = MathF.Min(maxU, MathF.Max(last, a + 0.15f));
            if (b > maxU) b = maxU;
        }
    }

    // =====================================================================
    //  解析式美化（y = x·eˣ / y = ln(x)/x / y = |x² - 2x|）
    // =====================================================================

    public static string FormatFormula(string raw)
    {
        string src = StripLeadingY(string.IsNullOrWhiteSpace(raw) ? DefaultExpression : raw);
        string pretty = RewriteFunctions(src);
        pretty = SuperscriptPowers(pretty);
        pretty = CompactMultiply(pretty);
        pretty = SpaceBinaryAddSub(pretty);
        pretty = CollapseSpaces(pretty);
        if (string.IsNullOrWhiteSpace(pretty)) pretty = DefaultExpression;
        return "y = " + pretty;
    }

    public static string FormatFormula(Stroke s)
        => s == null ? "y = " + DefaultExpression : FormatFormula(s.CustomFuncExpr);

    private static bool MatchesAt(string s, int i, string word)
    {
        if (i + word.Length > s.Length) return false;
        return string.Compare(s, i, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0;
    }

    private static string RewriteFunctions(string s)
    {
        var sb = new StringBuilder(s.Length + 4);
        int i = 0;
        while (i < s.Length)
        {
            bool isAbs = MatchesAt(s, i, "abs");
            bool isExp = MatchesAt(s, i, "exp");
            if (isAbs || isExp)
            {
                int lp = i + 3;
                while (lp < s.Length && char.IsWhiteSpace(s[lp])) lp++;
                if (lp < s.Length && s[lp] == '(')
                {
                    int depth = 0, rp = -1;
                    for (int j = lp; j < s.Length; j++)
                    {
                        if (s[j] == '(') depth++;
                        else if (s[j] == ')')
                        {
                            depth--;
                            if (depth == 0) { rp = j; break; }
                        }
                    }
                    if (rp > lp)
                    {
                        string inner = RewriteFunctions(s[(lp + 1)..rp]).Trim();
                        if (isAbs) sb.Append('|').Append(inner).Append('|');
                        else sb.Append(PrettyExp(inner));
                        i = rp + 1;
                        continue;
                    }
                }
            }
            sb.Append(s[i]);
            i++;
        }
        return sb.ToString();
    }

    private static string PrettyExp(string inner)
    {
        if (inner == "x") return "eˣ";
        if (inner == "-x") return "e⁻ˣ";
        return "e^(" + inner + ")";
    }

    private static string SuperscriptPowers(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '^' && i + 1 < s.Length && s[i + 1] >= '0' && s[i + 1] <= '9'
                && (i + 2 >= s.Length || s[i + 2] < '0' || s[i + 2] > '9'))
            {
                sb.Append(ToSuperscript(s[i + 1] - '0'));
                i++;
                continue;
            }
            if (s[i] == '^' && i + 1 < s.Length && s[i + 1] == '(')
            {
                int depth = 0, rp = -1;
                for (int j = i + 1; j < s.Length; j++)
                {
                    if (s[j] == '(') depth++;
                    else if (s[j] == ')')
                    {
                        depth--;
                        if (depth == 0) { rp = j; break; }
                    }
                }
                if (rp > i + 2)
                {
                    string inner = s[(i + 2)..rp];
                    if (inner.Length > 0 && AllSimpleDigits(inner))
                    {
                        sb.Append('^').Append('(').Append(inner).Append(')');
                        i = rp;
                        continue;
                    }
                }
            }
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    private static bool AllSimpleDigits(string s)
    {
        for (int i = 0; i < s.Length; i++)
            if (s[i] < '0' || s[i] > '9') return false;
        return true;
    }

    private static char ToSuperscript(int d) => d switch
    {
        0 => '⁰', 1 => '¹', 2 => '²', 3 => '³', 4 => '⁴',
        5 => '⁵', 6 => '⁶', 7 => '⁷', 8 => '⁸', 9 => '⁹', _ => '?',
    };

    private static bool IsValueTail(char c)
        => char.IsLetterOrDigit(c) || c == ')' || c == '|' || c is '²' or '³' or 'ˣ';

    private static string CompactMultiply(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c != '*') { sb.Append(c); continue; }
            char prev = sb.Length > 0 ? sb[^1] : '\0';
            int j = i + 1;
            while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
            char next = j < s.Length ? s[j] : '\0';
            if (next == '\0') continue;
            if (char.IsDigit(prev) && (char.IsLetter(next) || next == '(' || next == '|'))
                continue; // 2*x → 2x
            if (char.IsDigit(prev) && next == '.') { sb.Append('·'); continue; }
            sb.Append('·');
        }
        return sb.ToString();
    }

    private static string SpaceBinaryAddSub(string s)
    {
        var sb = new StringBuilder(s.Length + 8);
        char prevNonSpace = '\0';
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '+' || c == '-')
            {
                bool binary = prevNonSpace != '\0' && IsValueTail(prevNonSpace);
                if (binary)
                {
                    if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
                    sb.Append(c).Append(' ');
                    prevNonSpace = c;
                    continue;
                }
            }
            sb.Append(c);
            if (!char.IsWhiteSpace(c)) prevNonSpace = c;
        }
        return sb.ToString();
    }

    private static string CollapseSpaces(string s)
    {
        var sb = new StringBuilder(s.Length);
        bool lastSpace = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c))
            {
                if (!lastSpace && sb.Length > 0) sb.Append(' ');
                lastSpace = true;
            }
            else
            {
                sb.Append(c);
                lastSpace = false;
            }
        }
        return sb.ToString().Trim();
    }
}
