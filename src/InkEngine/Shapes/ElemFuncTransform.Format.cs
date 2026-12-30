// [职责] 函数图像变换展示层（ElemFuncTransform 的 format 半部）：平移/竖直步长档位、三角 π/12 分数约分、方向文案、数值/伸缩格式化与解析式包装替换。
// [测试] --unittest FuncTransform / --conicpaneltest

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

internal static partial class ElemFuncTransform
{
    // =====================================================================
    //  平移步进 / 展示值与解析式包装
    // =====================================================================

    public static float ShiftStepOf(StrokeKind kind)
        => IsTrigShiftKind(kind) ? MathF.PI / 4f : ShiftStep;

    /// <summary>UI 步长档位对应的平移步长：普通函数 0=1 / 1=0.5；三角函数 0=π/6 / 1=π/4 / 2=π/2。</summary>
    public static float ShiftStepFor(StrokeKind kind, int stepMode)
        => IsTrigShiftKind(kind)
            ? stepMode switch
            {
                1 => MathF.PI / 4f,
                2 => MathF.PI / 2f,
                _ => MathF.PI / 6f,
            }
            : stepMode == 1 ? ShiftStepHalf : ShiftStep;

    /// <summary>竖直平移步长：三角函数保持整数步长 1，普通函数按档位 1 / 0.5。</summary>
    public static float ShiftStepYFor(StrokeKind kind, int stepMode)
        => IsTrigShiftKind(kind) ? ShiftStep : stepMode == 1 ? ShiftStepHalf : ShiftStep;

    /// <summary>平移 h 的步进值（兼容旧两参调用：普通函数 1，三角函数 π/4）。</summary>
    public static float StepShiftX(Stroke s, int dir)
    {
        if (s == null) return 0f;
        return StepShiftX(s, dir, ShiftStepOf(s.Kind));
    }

    /// <summary>平移 h 按指定步长步进；连续点按当前档位加一步并消除浮点累积误差。</summary>
    public static float StepShiftX(Stroke s, int dir, float customStep)
    {
        if (s == null) return 0f;
        float step = float.IsFinite(customStep) && MathF.Abs(customStep) > 1e-6f
            ? MathF.Abs(customStep) : ShiftStepOf(s.Kind);
        float cur = SanitizeShift(s.FuncShiftX);
        float next = cur + dir * step;
        float snapped = MathF.Round(next / step) * step;
        if (MathF.Abs(next - snapped) < 1e-4f) next = snapped;
        return MathF.Abs(next) < 1e-5f ? 0f : next;
    }

    public static float StepShiftY(Stroke s, int dir)
    {
        if (s == null) return 0f;
        return StepShiftY(s, dir, ShiftStep);
    }

    /// <summary>上下平移 k 按指定步长步进（默认 1，普通函数可切 0.5）。</summary>
    public static float StepShiftY(Stroke s, int dir, float customStep)
    {
        if (s == null) return 0f;
        float step = float.IsFinite(customStep) && MathF.Abs(customStep) > 1e-6f
            ? MathF.Abs(customStep) : ShiftStep;
        float cur = SanitizeShift(s.FuncShiftY);
        float next = cur + dir * step;
        float snapped = MathF.Round(next / step) * step;
        if (MathF.Abs(next - snapped) < 1e-4f) next = snapped;
        return MathF.Abs(next) < 1e-5f ? 0f : next;
    }

    public static string Num(float v)
    {
        if (MathF.Abs(v) < ValueEps) return "0";
        float r = MathF.Round(v * 1000f) / 1000f;
        if (MathF.Abs(r) < ValueEps) return "0";
        if (MathF.Abs(r - MathF.Round(r)) < 1e-4f) return ((int)MathF.Round(r)).ToString(CultureInfo.InvariantCulture);
        return r.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static string FormatScale(float v)
    {
        if (MathF.Abs(v - ScaleThird) < 1e-3f) return "⅓";
        if (MathF.Abs(v - ScaleHalf) < 1e-3f) return "½";
        if (MathF.Abs(v - ScaleOne) < 1e-3f) return "1";
        if (MathF.Abs(v - ScaleTwo) < 1e-3f) return "2";
        if (MathF.Abs(v - ScaleThree) < 1e-3f) return "3";
        return Num(v);
    }

    private static bool TryPiTwelfth(float v, out int k)
    {
        float q = v / (MathF.PI / 12f);
        int r = (int)MathF.Round(q);
        if (MathF.Abs(q - r) < 2e-3f) { k = r; return true; }
        k = 0;
        return false;
    }

    private static int Gcd(int a, int b)
    {
        a = Math.Abs(a); b = Math.Abs(b);
        while (b != 0) { int t = a % b; a = b; b = t; }
        return a == 0 ? 1 : a;
    }

    private static string PiFractionBody(int k)
    {
        if (k <= 0) return "0";
        int g = Gcd(k, 12);
        int num = k / g, den = 12 / g;
        if (den == 1) return num == 1 ? "π" : num + "π";
        return num == 1 ? "π/" + den : num + "π/" + den;
    }

    private static string PiFractionText(int k)
    {
        if (k == 0) return "0";
        return (k > 0 ? "+" : "-") + PiFractionBody(Math.Abs(k));
    }

    public static string FormatShiftX(Stroke s, float h)
    {
        h = SanitizeShift(h);
        if (MathF.Abs(h) < ValueEps) return "0";
        if (s != null && IsTrigShiftKind(s.Kind) && TryPiTwelfth(h, out int k))
            return PiFractionText(k);
        return (h > 0f ? "+" : "-") + Num(MathF.Abs(h));
    }

    public static string FormatShiftY(float k)
    {
        if (MathF.Abs(k) < ValueEps) return "0";
        return (k > 0f ? "+" : "-") + Num(MathF.Abs(k));
    }

    /// <summary>可读方向文案：0 → 原位；h&gt;0 → 右移 mag；h&lt;0 → 左移 mag（三角按 π/12 约分）。</summary>
    public static string FormatShiftXDirection(Stroke s, float h)
    {
        h = SanitizeShift(h);
        if (MathF.Abs(h) < ValueEps) return "原位";
        string mag = FormatMagnitude(s, MathF.Abs(h));
        return h > 0f ? "右移 " + mag : "左移 " + mag;
    }

    /// <summary>可读方向文案：0 → 原位；k&gt;0 → 上移 mag；k&lt;0 → 下移 mag。</summary>
    public static string FormatShiftYDirection(float k)
    {
        k = SanitizeShift(k);
        if (MathF.Abs(k) < ValueEps) return "原位";
        string mag = Num(MathF.Abs(k));
        return k > 0f ? "上移 " + mag : "下移 " + mag;
    }

    public static string WrapFormula(Stroke s, string baseFormula)
    {
        if (s == null || string.IsNullOrEmpty(baseFormula)) return baseFormula ?? "";
        string body = baseFormula.StartsWith("y = ", StringComparison.Ordinal)
            ? baseFormula[4..] : baseFormula;
        string arg = BuildArgumentDisplay(s);
        string expr = SubstituteX(body, arg);
        expr = ApplyVerticalDisplay(s, expr);
        return "y = " + expr;
    }

    private static string BuildArgumentDisplay(Stroke s)
    {
        byte mask = s.FuncFlipMask;
        float w = SanitizeScale(s.FuncScaleX);
        float h = SanitizeShift(s.FuncShiftX);
        bool hasH = MathF.Abs(h) >= ValueEps;
        bool hasW = MathF.Abs(w - 1f) >= 1e-4f;
        bool shiftFirst = (mask & MaskShiftFirst) != 0;
        string inner = (mask & MaskAbsInner) != 0 ? "|x|"
            : (mask & MaskFlipYAxis) != 0 ? "-x" : "x";
        if (!hasW && !hasH) return inner;
        string term = inner;
        if (hasW)
        {
            string wText = FormatScale(w);
            if (inner == "x") term = wText + "x";
            else if (inner == "-x") term = "-" + wText + "x";
            else term = wText + inner;
        }
        if (!hasH) return term;
        string shift = h > 0f ? " - " + FormatMagnitude(s, h) : " + " + FormatMagnitude(s, -h);
        if (shiftFirst) return term + shift;
        string shifted = inner + shift;
        if (!hasW) return shifted;
        return FormatScale(w) + "(" + shifted + ")";
    }

    private static string FormatMagnitude(Stroke s, float v)
    {
        if (s != null && IsTrigShiftKind(s.Kind) && TryPiTwelfth(v, out int k) && k > 0)
            return PiFractionBody(k);
        return Num(v);
    }

    private static string SubstituteX(string body, string arg)
    {
        if (arg == "x") return body;
        if (arg == "|x|")
        {
            body = ReplaceStandaloneX(body, arg, wrap: false);
            return body.Replace("eˣ", "e^|x|", StringComparison.Ordinal)
                       .Replace("e⁻ˣ", "e^(-|x|)", StringComparison.Ordinal);
        }
        bool simple = arg == "-x";
        body = ReplaceStandaloneX(body, arg, wrap: !simple);
        string wrapped = "(" + arg + ")";
        return body.Replace("eˣ", "e^" + wrapped, StringComparison.Ordinal)
                   .Replace("e⁻ˣ", "e^(-(" + arg + "))", StringComparison.Ordinal);
    }

    private static string ReplaceStandaloneX(string body, string arg, bool wrap)
    {
        var sb = new System.Text.StringBuilder(body.Length + 8);
        for (int i = 0; i < body.Length; i++)
        {
            char c = body[i];
            if (c != 'x' || !IsStandaloneX(body, i)) { sb.Append(c); continue; }
            int prev = i - 1;
            while (prev >= 0 && body[prev] == ' ') prev--;
            char prevCh = prev >= 0 ? body[prev] : '\0';
            char nextCh = i + 1 < body.Length ? body[i + 1] : '\0';
            bool funcCtx = char.IsLetter(prevCh);
            bool divCtx = prevCh == '/';
            bool powCtx = prevCh == '^';
            bool supCtx = nextCh == '²' || nextCh == '³' || nextCh == 'ˣ';
            bool needParen = wrap;
            if (arg == "-x")
                needParen = funcCtx || divCtx || powCtx || supCtx || prevCh == '·' || char.IsDigit(prevCh);
            if (funcCtx && sb.Length > 0 && sb[^1] == ' ')
            {
                int k = sb.Length - 1;
                while (k > 0 && sb[k - 1] == ' ') k--;
                sb.Length = Math.Min(sb.Length, k);
            }
            if (needParen) sb.Append('(').Append(arg).Append(')');
            else sb.Append(arg);
        }
        return sb.ToString();
    }

    private static bool IsStandaloneX(string s, int i)
    {
        if (i > 0)
        {
            char p = s[i - 1];
            // 含参公式美化后 a*x 写成紧凑的 ax：这里 x 仍按独立变量处理（a(x-1)）。
            bool paramA = p == 'a'
                && (i < 2 || (!char.IsLetterOrDigit(s[i - 2]) && s[i - 2] != '_'));
            if ((char.IsLetterOrDigit(p) || p == '_') && !paramA) return false;
        }
        if (i + 1 < s.Length)
        {
            char n = s[i + 1];
            if (char.IsLetterOrDigit(n) || n == '_') return false;
        }
        return true;
    }

    private static bool HasTopLevelAddSub(string expr)
    {
        int depth = 0;
        bool bar = false;
        for (int i = 0; i < expr.Length; i++)
        {
            char c = expr[i];
            if (c is '(' or '（') { depth++; continue; }
            if (c is ')' or '）') { if (depth > 0) depth--; continue; }
            if (c == '|') { bar = !bar; continue; }
            if (depth == 0 && !bar && (c == '+' || c == '-') && i > 0) return true;
        }
        return false;
    }

    private static string ApplyVerticalDisplay(Stroke s, string expr)
    {
        float a = SanitizeScale(s.FuncScaleY);
        float k = SanitizeShift(s.FuncShiftY);
        bool topAdd = HasTopLevelAddSub(expr);
        if (MathF.Abs(a - 1f) >= 1e-4f)
        {
            string factor = MathF.Abs(a + 1f) < 1e-4f ? "-" : FormatScale(MathF.Abs(a)) + "·";
            if (a < 0f && factor != "-") factor = "-" + factor;
            string inner = topAdd ? "(" + expr + ")" : expr;
            expr = factor + inner;
        }
        if (MathF.Abs(k) >= ValueEps)
        {
            string kText = Num(MathF.Abs(k));
            expr = expr + (k > 0f ? " + " : " - ") + kText;
        }
        byte mask = s.FuncFlipMask;
        if ((mask & MaskAbsOuter) != 0)
        {
            expr = "|" + expr + "|";
            if ((mask & MaskFlipXAxis) != 0) expr = "-" + expr;
        }
        else if ((mask & MaskFlipXAxis) != 0)
        {
            topAdd = HasTopLevelAddSub(expr);
            expr = (topAdd || MathF.Abs(a - 1f) >= 1e-4f && a < 0f ? "-(" + expr + ")" : "-" + expr);
        }
        return expr;
    }
}
