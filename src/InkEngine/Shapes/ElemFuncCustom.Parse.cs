// [职责] 自定义函数解析与求值（partial）：自然写法预处理、Unicode 符号、竖线绝对值配对、无括号初等函数容错、指数尾包装、隐式乘号、参数 a 检测与求值/中心差分求导。
// [测试] --unittest CustomFuncAndTemplates

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace InkEngine;

internal static partial class ElemFuncCustom
{
    private static string StripLeadingY(string raw)
    {
        string s = (raw ?? "").Trim();
        // y = ...
        if (s.Length >= 2 && (s[0] == 'y' || s[0] == 'Y'))
        {
            int i = 1;
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            if (i < s.Length && s[i] == '=') return s[(i + 1)..].Trim();
        }
        // f(x) = ... / f(x)=... / F( X ) = ...
        if (s.Length >= 4 && (s[0] == 'f' || s[0] == 'F'))
        {
            int i = 1;
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            if (i < s.Length && s[i] == '(')
            {
                int j = i + 1;
                while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
                if (j < s.Length && (s[j] == 'x' || s[j] == 'X'))
                {
                    j++;
                    while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
                    if (j < s.Length && s[j] == ')')
                    {
                        j++;
                        while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
                        if (j < s.Length && s[j] == '=') return s[(j + 1)..].Trim();
                    }
                }
            }
        }
        return s;
    }

    private static string NormalizeUnicode(string s)
    {
        return s.Replace("⁻ˣ", "^-x", StringComparison.Ordinal)
                .Replace("ˣ", "^x", StringComparison.Ordinal)
                .Replace("²", "^2", StringComparison.Ordinal)
                .Replace("³", "^3", StringComparison.Ordinal)
                .Replace("⁴", "^4", StringComparison.Ordinal)
                .Replace("⁵", "^5", StringComparison.Ordinal)
                .Replace("⁶", "^6", StringComparison.Ordinal)
                .Replace("⁷", "^7", StringComparison.Ordinal)
                .Replace("⁸", "^8", StringComparison.Ordinal)
                .Replace("⁹", "^9", StringComparison.Ordinal)
                .Replace("⁰", "^0", StringComparison.Ordinal)
                .Replace("log₂", "log2", StringComparison.Ordinal)
                .Replace("√", " sqrt ", StringComparison.Ordinal)
                .Replace("π", "pi", StringComparison.Ordinal)
                .Replace("·", "*", StringComparison.Ordinal)
                .Replace("⋅", "*", StringComparison.Ordinal)
                .Replace("×", "*", StringComparison.Ordinal)
                .Replace("÷", "/", StringComparison.Ordinal)
                .Replace("−", "-", StringComparison.Ordinal)
                .Replace("–", "-", StringComparison.Ordinal)
                .Replace("—", "-", StringComparison.Ordinal)
                .Replace("（", "(", StringComparison.Ordinal)
                .Replace("）", ")", StringComparison.Ordinal)
                .Replace("｜", "|", StringComparison.Ordinal)
                .Replace("＋", "+", StringComparison.Ordinal)
                .Replace("－", "-", StringComparison.Ordinal)
                .Replace("＊", "*", StringComparison.Ordinal)
                .Replace("／", "/", StringComparison.Ordinal)
                .Replace("＝", "=", StringComparison.Ordinal)
                .Replace("**", "^", StringComparison.Ordinal);
    }

    /// <summary>
    /// 自然写法全容错预处理：y=/f(x)= 前缀剥离 → Unicode 归一化（√ π × ÷ − ² ³ ˣ · 全角括号 / 竖线）
    /// → 词法配对竖线绝对值转 abs(...) → 无括号初等函数简写包括号（lnx / sin2x / lnx/x / √x）
    /// → e^-x / e^2x 指数尾包装 → 隐式乘号（2x / 2(x+1)）。
    /// 竖线未配对抛中文 <see cref="FormatException"/>。
    /// </summary>
    public static string PrepareExpression(string raw)
    {
        string body = NormalizeUnicode(StripLeadingY(raw));
        body = StripLeadingY(body);
        if (string.IsNullOrWhiteSpace(body)) return "";
        var toks = TokenizeNatural(body);
        toks = WrapBareFunctionArguments(toks, 0, toks.Count);
        toks = WrapExponentTails(toks, 0, toks.Count);
        return TokensToText(toks);
    }

    /// <summary>
    /// 检测是否存在独立参数 <c>a</c>：走缓存编译结果（含自然写法 ax / 2a 归一为 a*x / 2*a），
    /// abs / tan / asin / acos / atan 等完整标识符不会误判成参数 a。
    /// 每帧只查表，不重复解析。
    /// </summary>
    public static bool UsesParamA(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var c = GetCompiled(raw);
        return c.Expr != null && c.Expr.UsesParamA;
    }

    /// <summary>把非法量程归一为合法三档 2 / 5 / 10（默认 5）。</summary>
    public static float NormalizeParamRange(float raw)
    {
        if (!float.IsFinite(raw)) return DefaultParamRange;
        if (MathF.Abs(raw - ParamRangeSmall) < 0.25f) return ParamRangeSmall;
        if (MathF.Abs(raw - ParamRangeMid) < 0.25f) return ParamRangeMid;
        if (MathF.Abs(raw - ParamRangeLarge) < 0.25f) return ParamRangeLarge;
        return DefaultParamRange;
    }

    /// <summary>合法量程档位（±2 / ±5 / ±10）。</summary>
    public static bool IsValidParamRange(float raw)
        => float.IsFinite(raw)
           && (MathF.Abs(raw - ParamRangeSmall) < 0.01f
               || MathF.Abs(raw - ParamRangeMid) < 0.01f
               || MathF.Abs(raw - ParamRangeLarge) < 0.01f);

    /// <summary>含参函数有效参数 a：非有限回默认 1，并按当前量程夹紧。</summary>
    public static float EffectiveParamA(Stroke s)
    {
        float range = s != null ? NormalizeParamRange(s.CustomFuncParamRange) : DefaultParamRange;
        float a = s != null && float.IsFinite(s.CustomFuncParamA) ? s.CustomFuncParamA : DefaultParamA;
        return Math.Clamp(a, -range, range);
    }

    /// <summary>参数值显示：整数不带 .0，小数最多两位（四舍五入，-0 归 0）。</summary>
    public static string FormatParamValue(float a)
    {
        if (!float.IsFinite(a)) a = DefaultParamA;
        float r = MathF.Round(a * 100f) / 100f;
        if (MathF.Abs(r) < 0.005f) r = 0f;
        if (MathF.Abs(r - MathF.Round(r)) < 1e-4f)
            return ((int)MathF.Round(r)).ToString(CultureInfo.InvariantCulture);
        return r.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>量程胶囊文案：±2 / ±5 / ±10。</summary>
    public static string FormatParamRange(float range)
    {
        float r = NormalizeParamRange(range);
        return "±" + ((int)MathF.Round(r)).ToString(CultureInfo.InvariantCulture);
    }

    private static List<Tok> TokenizeNatural(string s)
    {
        var toks = new List<Tok>(s.Length + 8);
        int barDepth = 0;
        int i = 0, n = s.Length;
        while (i < n)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '|')
            {
                // 左竖线上下文：开头 / 运算符 / ( / , / [ / 函数名后 / 另一左竖线之后；
                // 已有一层未闭合左竖线且前面是值 → 右竖线；depth == 0 且前面是值 → 2|x| 的隐式乘左竖线。
                bool openContext = toks.Count == 0 || toks[^1].Kind is 'o' or '(' or 'f';
                if (openContext || barDepth == 0)
                {
                    toks.Add(new Tok('f', "abs"));
                    toks.Add(new Tok('(', "("));
                    barDepth++;
                }
                else
                {
                    toks.Add(new Tok(')', ")"));
                    barDepth--;
                }
                i++;
                continue;
            }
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
        if (barDepth != 0) throw new FormatException("绝对值竖线 `|` 未配对");
        return toks;
    }

    /// <summary>无括号初等函数简写：lnx → ln(x)、sin2x → sin(2*x)、xlnx → x*ln(x)、lnx/x → ln(x)/x、√x → sqrt(x)。</summary>
    private static List<Tok> WrapBareFunctionArguments(List<Tok> toks, int from, int to)
    {
        var result = new List<Tok>(Math.Max(0, to - from) + 8);
        int i = from;
        while (i < to)
        {
            var t = toks[i];
            if (t.Kind == 'f' && i + 1 < to && toks[i + 1].Kind != '(')
            {
                int argEnd = FindMonomialEnd(toks, i + 1, to);
                if (argEnd > i + 1)
                {
                    result.Add(t);
                    result.Add(new Tok('(', "("));
                    result.AddRange(WrapBareFunctionArguments(toks, i + 1, argEnd));
                    result.Add(new Tok(')', ")"));
                    i = argEnd;
                    continue;
                }
            }
            result.Add(t);
            i++;
        }
        return result;
    }

    /// <summary>e^-x → e^(-x)、e^2x → e^(2*x)；单 token 指数（e^x / e^2）保持原样。</summary>
    private static List<Tok> WrapExponentTails(List<Tok> toks, int from, int to)
    {
        var result = new List<Tok>(Math.Max(0, to - from) + 8);
        int i = from;
        while (i < to)
        {
            var t = toks[i];
            result.Add(t);
            if (t.Kind == 'v' && t.Text == "e" && i + 1 < to
                && toks[i + 1].Kind == 'o' && toks[i + 1].Text == "^"
                && i + 2 < to && toks[i + 2].Kind != '(')
            {
                int expEnd = FindMonomialEnd(toks, i + 2, to);
                if (expEnd > i + 3)
                {
                    result.Add(toks[i + 1]);
                    result.Add(new Tok('(', "("));
                    result.AddRange(WrapExponentTails(toks, i + 2, expEnd));
                    result.Add(new Tok(')', ")"));
                    i = expEnd;
                    continue;
                }
            }
            i++;
        }
        return result;
    }

    /// <summary>从 start 起吃一个“紧贴单项式”（x / 2x / x^2 / pi*x / 2*x / -x / 函数调用 / 括号组），遇二元 +/- / / / , / ) 停。</summary>
    private static int FindMonomialEnd(List<Tok> toks, int start, int end)
    {
        int j = start;
        int depth = 0;
        bool any = false;
        bool expectOperand = true;
        while (j < end)
        {
            var t = toks[j];
            if (depth == 0 && t.Kind == 'o')
            {
                if (t.Text is "+" or "-")
                {
                    if (!expectOperand) break;
                    j++;
                    continue;
                }
                if (t.Text is "*" or "^")
                {
                    if (!any) break;
                    j++;
                    expectOperand = true;
                    continue;
                }
                break;
            }
            if (depth == 0 && (t.Kind == ')' || t.Kind == ',')) break;
            if (t.Kind == '(')
            {
                depth++;
                any = true;
                expectOperand = true;
                j++;
                continue;
            }
            if (t.Kind == ')')
            {
                if (depth == 0) break;
                depth--;
                any = true;
                expectOperand = false;
                j++;
                continue;
            }
            any = true;
            expectOperand = false;
            j++;
        }
        return any ? j : start;
    }

    private static string TokensToText(List<Tok> toks)
    {
        var sb = new StringBuilder(toks.Count * 3 + 8);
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
        => s == null ? float.NaN : Eval(s.CustomFuncExpr, x, EffectiveParamA(s));

    /// <summary>求值（数学 double；非有限 / 未定义返回 NaN）。paramA 默认 1 保持旧调用兼容。</summary>
    public static float Eval(string raw, double x, double paramA = 1.0)
    {
        if (!double.IsFinite(x)) return float.NaN;
        var c = GetCompiled(raw);
        if (c.Expr == null) return float.NaN;
        if (!double.IsFinite(paramA)) paramA = 1.0;
        double v = c.Expr.Eval(x, paramA);
        if (!double.IsFinite(v)) return float.NaN;
        if (Math.Abs(v) > 1e12) return v > 0 ? 1e12f : -1e12f;
        return (float)v;
    }

    /// <summary>
    /// 中心差分求导 f'(x0) ≈ (f(x0+h) − f(x0−h))/(2h)，h = 1e-4；
    /// 定义域边界（一侧非有限）自动退化为单侧差分。
    /// </summary>
    public static bool TryDerivative(string raw, double x0, out double slope, double paramA = 1.0)
        => TryDerivative(raw, x0, paramA, out slope);

    public static bool TryDerivative(string raw, double x0, double paramA, out double slope)
    {
        slope = double.NaN;
        if (!double.IsFinite(x0)) return false;
        if (!double.IsFinite(paramA)) paramA = 1.0;
        var c = GetCompiled(raw);
        if (c.Expr == null) return false;
        double f0 = c.Expr.Eval(x0, paramA);
        if (!double.IsFinite(f0)) return false;
        const double h = DerivativeH;
        double fp = c.Expr.Eval(x0 + h, paramA);
        double fm = c.Expr.Eval(x0 - h, paramA);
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

    public static bool TryDerivative(Stroke s, double x0, out double slope)
        => TryDerivative(s?.CustomFuncExpr ?? DefaultExpression, x0, EffectiveParamA(s), out slope);

    /// <summary>数值前向居中差分为正切提供 y0 / 斜率（float）；自动读取 s.CustomFuncParamA。</summary>
    public static bool TryValueAndSlope(Stroke s, float x0, out float y0, out float slope)
    {
        y0 = 0f; slope = 0f;
        if (s == null || !IsKind(s.Kind)) return false;
        return TryValueAndSlope(s, x0, EffectiveParamA(s), out y0, out slope);
    }

    public static bool TryValueAndSlope(Stroke s, float x0, float paramA, out float y0, out float slope)
    {
        y0 = 0f; slope = 0f;
        if (s == null || !IsKind(s.Kind)) return false;
        y0 = Eval(s.CustomFuncExpr, x0, paramA);
        if (!float.IsFinite(y0)) return false;
        if (!TryDerivative(s.CustomFuncExpr, x0, paramA, out double d)) return false;
        if (Math.Abs(d) > 1e12) return false;
        slope = (float)d;
        return float.IsFinite(slope);
    }
}
