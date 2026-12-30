// [职责] 纯 Direct2D / DirectWrite 矢量数学公式引擎：LaTeX AST 解析、基线精确测量与矢量直绘（零 SkiaSharp / 零 CSharpMath / 零子进程 IPC）。
// [测试] --unittest Ai

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace InkEngine;

internal enum D2dMathKind
{
    Text = 0,
    Row = 1,
    Frac = 2,
    Sqrt = 3,
    Script = 4,
    Accent = 5,
    Delim = 6,
    Table = 7,
}

internal sealed class D2dMathBox
{
    public D2dMathKind Kind;
    public float Width;
    public float Ascent;
    public float Descent;
    public float Height => Ascent + Descent;
    public float FontSize;

    // Text
    public string Text = "";
    public bool Italic;
    public bool Bold;
    public bool IsBigOp;

    // Row / Table / Delim / Frac / Sqrt / Script / Accent
    public List<D2dMathBox> Children;
    public D2dMathBox A;      // Frac.Num / Sqrt.Body / Script.Base / Accent.Body / Delim.Body
    public D2dMathBox B;      // Frac.Den / Sqrt.Index / Script.Sup
    public D2dMathBox C;      // Script.Sub
    public string LeftDelim = "";
    public string RightDelim = "";
    public string AccentKind = ""; // vec / overline / underline / hat / tilde
    public List<List<D2dMathBox>> Rows;
    public float[] ColWidths;
    public float[] RowAscents;
    public float[] RowDescents;
}

/// <summary>
/// 纯 Direct2D / DirectWrite 中学数学公式排版器（NativeAOT 零反射、零外部依赖）。
/// 支持分式、根号（含 n 次根）、上下标、大算子上下限、向量箭头/上划线、
/// 伸缩括号/大括号、cases 分段函数、aligned/array/matrix 矩阵与全套常见数学/希腊符号。
/// </summary>
internal static class D2dMathEngine
{
    private const int MaxCache = 384;
    private static readonly ConcurrentDictionary<string, D2dMathBox> Cache = new(StringComparer.Ordinal);

    internal static int CacheCount => Cache.Count;

    private static readonly Dictionary<string, string> Symbols = new(StringComparer.Ordinal)
    {
        // 希腊字母（小写）
        ["alpha"] = "α", ["beta"] = "β", ["gamma"] = "γ", ["delta"] = "δ",
        ["epsilon"] = "ϵ", ["varepsilon"] = "ε", ["zeta"] = "ζ", ["eta"] = "η",
        ["theta"] = "θ", ["vartheta"] = "ϑ", ["iota"] = "ι", ["kappa"] = "κ",
        ["lambda"] = "λ", ["mu"] = "μ", ["nu"] = "ν", ["xi"] = "ξ",
        ["pi"] = "π", ["varpi"] = "ϖ", ["rho"] = "ρ", ["varrho"] = "ϱ",
        ["sigma"] = "σ", ["varsigma"] = "ς", ["tau"] = "τ", ["upsilon"] = "υ",
        ["phi"] = "ϕ", ["varphi"] = "φ", ["chi"] = "χ", ["psi"] = "ψ", ["omega"] = "ω",
        // 希腊字母（大写）
        ["Gamma"] = "Γ", ["Delta"] = "Δ", ["Theta"] = "Θ", ["Lambda"] = "Λ",
        ["Xi"] = "Ξ", ["Pi"] = "Π", ["Sigma"] = "Σ", ["Upsilon"] = "Υ",
        ["Phi"] = "Φ", ["Psi"] = "Ψ", ["Omega"] = "Ω",
        // 运算与关系
        ["pm"] = "±", ["mp"] = "∓", ["times"] = "×", ["cdot"] = "·", ["div"] = "÷",
        ["ast"] = "∗", ["star"] = "⋆", ["circ"] = "∘", ["bullet"] = "•",
        ["le"] = "≤", ["leq"] = "≤", ["leqslant"] = "≤",
        ["ge"] = "≥", ["geq"] = "≥", ["geqslant"] = "≥",
        ["ne"] = "≠", ["neq"] = "≠", ["approx"] = "≈", ["equiv"] = "≡",
        ["sim"] = "∼", ["simeq"] = "≃", ["cong"] = "≅", ["propto"] = "∝",
        ["ll"] = "≪", ["gg"] = "≫",
        // 集合与逻辑
        ["in"] = "∈", ["notin"] = "∉", ["ni"] = "∋",
        ["subset"] = "⊂", ["subseteq"] = "⊆", ["supset"] = "⊃", ["supseteq"] = "⊇",
        ["subsetneq"] = "⊊", ["supsetneq"] = "⊋",
        ["cup"] = "∪", ["cap"] = "∩", ["setminus"] = "∖",
        ["emptyset"] = "∅", ["varnothing"] = "∅",
        ["forall"] = "∀", ["exists"] = "∃", ["nexists"] = "∄",
        ["neg"] = "¬", ["lnot"] = "¬", ["land"] = "∧", ["wedge"] = "∧", ["lor"] = "∨", ["vee"] = "∨",
        // 箭头与几何
        ["to"] = "→", ["rightarrow"] = "→", ["leftarrow"] = "←", ["leftrightarrow"] = "↔",
        ["Rightarrow"] = "⇒", ["Leftarrow"] = "⇐", ["Leftrightarrow"] = "⇔", ["iff"] = "⇔",
        ["implies"] = "⇒", ["mapsto"] = "↦", ["uparrow"] = "↑", ["downarrow"] = "↓",
        ["parallel"] = "∥", ["perp"] = "⊥", ["angle"] = "∠", ["measuredangle"] = "∡",
        ["triangle"] = "△", ["square"] = "□", ["diamond"] = "◇",
        ["therefore"] = "∴", ["because"] = "∵",
        ["degree"] = "°", ["infty"] = "∞", ["partial"] = "∂", ["nabla"] = "∇",
        ["prime"] = "′", ["ell"] = "ℓ", ["hbar"] = "ℏ", ["Re"] = "Re", ["Im"] = "Im",
        ["cdots"] = "⋯", ["ldots"] = "…", ["dots"] = "…", ["vdots"] = "⋮", ["ddots"] = "⋱",
        ["quad"] = "  ", ["qquad"] = "    ", [","] = " ", [";"] = " ", [":"] = " ", ["!"] = "", [" "] = " ",
        ["{"] = "{", ["}"] = "}", ["%"] = "%", ["&"] = "&", ["#"] = "#", ["_"] = "_", ["$"] = "$",
        ["langle"] = "⟨", ["rangle"] = "⟩", ["lceil"] = "⌈", ["rceil"] = "⌉",
        ["lfloor"] = "⌊", ["rfloor"] = "⌋", ["mid"] = "|", ["vert"] = "|", ["Vert"] = "‖",
        // 常见黑板粗体快捷
        ["R"] = "ℝ", ["N"] = "ℕ", ["Z"] = "ℤ", ["Q"] = "ℚ", ["C"] = "ℂ",
    };

    private static readonly Dictionary<string, string> BigOps = new(StringComparer.Ordinal)
    {
        ["sum"] = "∑", ["prod"] = "∏", ["coprod"] = "∐",
        ["int"] = "∫", ["iint"] = "∬", ["iiint"] = "∭", ["oint"] = "∮",
        ["bigcup"] = "⋃", ["bigcap"] = "⋂", ["lim"] = "lim",
    };

    private static readonly HashSet<string> UprightFuncs = new(StringComparer.Ordinal)
    {
        "sin", "cos", "tan", "cot", "sec", "csc", "arcsin", "arccos", "arctan",
        "sinh", "cosh", "tanh", "ln", "lg", "log", "exp", "max", "min", "sup", "inf",
        "det", "gcd", "lcm", "arg", "deg", "dim", "hom", "ker", "Pr", "mod", "bmod", "pmod",
    };

    /// <summary>解析并测量一条 LaTeX 公式；结果按 (latex, fontSize) 缓存，零跨进程、零位图。</summary>
    internal static D2dMathBox Measure(string rawLatex, float fontSize)
    {
        if (string.IsNullOrWhiteSpace(rawLatex)) return null;
        string norm = LatexCompat.Normalize(rawLatex);
        if (string.IsNullOrWhiteSpace(norm)) return null;
        float fs = Math.Clamp(fontSize, 8f, 96f);
        string key = $"{norm}|{fs:F1}";
        if (Cache.TryGetValue(key, out var hit)) return hit;

        var parser = new Parser(norm);
        var root = parser.ParseRow(fs, stopToken: null);
        if (root == null) return null;
        Layout(root);
        if (root.Width < 0.5f || root.Height < 0.5f) return null;

        if (Cache.Count >= MaxCache) Cache.Clear();
        Cache[key] = root;
        return root;
    }

    // =========================================================================
    //  1. 递归下降 LaTeX 解析器
    // =========================================================================

    private sealed class Parser
    {
        private readonly string _s;
        private int _i;

        public Parser(string s) => _s = s ?? "";

        private bool Eof => _i >= _s.Length;
        private char Peek => _i < _s.Length ? _s[_i] : '\0';

        private void SkipSpaces()
        {
            while (!Eof && char.IsWhiteSpace(_s[_i])) _i++;
        }

        public D2dMathBox ParseRow(float size, string stopToken)
        {
            var items = new List<D2dMathBox>();
            while (!Eof)
            {
                SkipSpaces();
                if (Eof) break;
                if (stopToken != null && StartsWith(stopToken)) break;
                if (stopToken == "}" && Peek == '}') break;
                if (stopToken == "]" && Peek == ']') break;
                if (stopToken == "END_CELL" && (Peek == '&' || StartsWith("\\\\") || StartsWith("\\end{")))
                    break;
                if (stopToken == "\\right" && StartsWith("\\right")) break;

                var atom = ParseAtomWithScripts(size);
                if (atom != null) items.Add(atom);
                else if (!Eof) _i++; // 容错推进，绝不死循环
            }
            if (items.Count == 0)
                return MakeText("", size, italic: false);
            if (items.Count == 1) return items[0];
            return new D2dMathBox { Kind = D2dMathKind.Row, FontSize = size, Children = items };
        }

        private D2dMathBox ParseAtomWithScripts(float size)
        {
            var baseNode = ParseAtom(size);
            if (baseNode == null) return null;

            D2dMathBox sup = null, sub = null;
            float scriptSize = MathF.Max(8f, size * 0.72f);

            // 连续处理 '（导数撇号）、^、_
            while (true)
            {
                SkipSpaces();
                if (Eof) break;
                if (Peek == '\'')
                {
                    int primes = 0;
                    while (!Eof && Peek == '\'') { primes++; _i++; }
                    string pStr = primes == 1 ? "′" : primes == 2 ? "″" : new string('′', primes);
                    var pNode = MakeText(pStr, scriptSize, italic: false);
                    sup = sup == null ? pNode : CombineRow(sup, pNode, scriptSize);
                    continue;
                }
                if (Peek == '^')
                {
                    _i++;
                    var s = ParseGroupOrAtom(scriptSize);
                    if (s != null) sup = sup == null ? s : CombineRow(sup, s, scriptSize);
                    continue;
                }
                if (Peek == '_')
                {
                    _i++;
                    var s = ParseGroupOrAtom(scriptSize);
                    if (s != null) sub = sub == null ? s : CombineRow(sub, s, scriptSize);
                    continue;
                }
                break;
            }

            if (sup == null && sub == null) return baseNode;
            return new D2dMathBox
            {
                Kind = D2dMathKind.Script,
                FontSize = size,
                A = baseNode,
                B = sup,
                C = sub,
            };
        }

        private static D2dMathBox CombineRow(D2dMathBox a, D2dMathBox b, float size)
            => new() { Kind = D2dMathKind.Row, FontSize = size, Children = new List<D2dMathBox> { a, b } };

        private D2dMathBox ParseGroupOrAtom(float size)
        {
            SkipSpaces();
            if (Eof) return null;
            if (Peek == '{')
            {
                _i++;
                var inner = ParseRow(size, "}");
                if (!Eof && Peek == '}') _i++;
                return inner;
            }
            return ParseAtom(size);
        }

        private D2dMathBox ParseAtom(float size)
        {
            SkipSpaces();
            if (Eof) return null;
            char ch = Peek;

            if (ch == '{')
            {
                _i++;
                var inner = ParseRow(size, "}");
                if (!Eof && Peek == '}') _i++;
                return inner;
            }
            if (ch == '}') return null;

            if (ch == '\\')
                return ParseCommand(size);

            // 连续数字
            if (char.IsDigit(ch))
            {
                int start = _i;
                while (!Eof && (char.IsDigit(_s[_i]) || _s[_i] == '.')) _i++;
                return MakeText(_s[start.._i], size, italic: false);
            }

            // 单个英文字母（数学变量默认斜体）
            if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z'))
            {
                _i++;
                return MakeText(ch.ToString(), size, italic: true);
            }

            // 运算符自动补轻间距
            _i++;
            string sym = ch switch
            {
                '-' => "−",
                '*' => "·",
                _ => ch.ToString(),
            };
            bool paddedOp = ch is '+' or '-' or '=' or '<' or '>';
            return MakeText(paddedOp ? " " + sym + " " : sym, size, italic: false);
        }

        private D2dMathBox ParseCommand(float size)
        {
            _i++; // skip '\'
            if (Eof) return null;

            // 单符号转义：\{ \} \, \; \! \\ 等
            if (!char.IsLetter(Peek))
            {
                char esc = _s[_i++];
                string key = esc.ToString();
                if (Symbols.TryGetValue(key, out var mapped))
                    return MakeText(mapped, size, italic: false);
                return MakeText(key, size, italic: false);
            }

            int start = _i;
            while (!Eof && char.IsLetter(_s[_i])) _i++;
            string cmd = _s[start.._i];

            // \frac / \dfrac / \tfrac
            if (cmd is "frac" or "dfrac" or "tfrac")
            {
                float subSize = MathF.Max(8f, size * (cmd == "tfrac" ? 0.74f : 0.84f));
                var num = ParseGroupOrAtom(subSize) ?? MakeText("", subSize, false);
                var den = ParseGroupOrAtom(subSize) ?? MakeText("", subSize, false);
                return new D2dMathBox { Kind = D2dMathKind.Frac, FontSize = size, A = num, B = den };
            }

            // \sqrt[n]{body} 或 \sqrt{body}
            if (cmd == "sqrt")
            {
                SkipSpaces();
                D2dMathBox idx = null;
                if (!Eof && Peek == '[')
                {
                    _i++;
                    idx = ParseRow(MathF.Max(8f, size * 0.62f), "]");
                    if (!Eof && Peek == ']') _i++;
                }
                var body = ParseGroupOrAtom(size) ?? MakeText("", size, false);
                return new D2dMathBox { Kind = D2dMathKind.Sqrt, FontSize = size, A = body, B = idx };
            }

            // \left ... \right
            if (cmd == "left")
            {
                string ld = ReadDelimiter();
                var body = ParseRow(size, "\\right");
                string rd = "";
                if (StartsWith("\\right"))
                {
                    _i += "\\right".Length;
                    rd = ReadDelimiter();
                }
                return new D2dMathBox
                {
                    Kind = D2dMathKind.Delim,
                    FontSize = size,
                    A = body,
                    LeftDelim = ld,
                    RightDelim = rd,
                };
            }
            if (cmd == "right")
            {
                string rd = ReadDelimiter();
                return MakeText(rd == "." ? "" : rd, size, false);
            }

            // \begin{env} ... \end{env}
            if (cmd == "begin")
                return ParseEnvironment(size);

            // 文本与字体命令
            if (cmd is "text" or "mathrm" or "operatorname" or "mathbf" or "boldsymbol" or "mathbb" or "mathcal")
            {
                string raw = ReadRawGroup();
                if (cmd == "mathbb" && raw.Length == 1 && Symbols.TryGetValue(raw, out var bb))
                    return MakeText(bb, size, italic: false);
                bool bold = cmd is "mathbf" or "boldsymbol";
                return MakeText(raw, size, italic: false, bold: bold);
            }

            // 顶饰/下划线
            if (cmd is "vec" or "overrightarrow" or "overline" or "bar" or "underline" or "hat" or "widehat" or "tilde" or "widetilde")
            {
                var body = ParseGroupOrAtom(size) ?? MakeText("", size, false);
                string kind = cmd switch
                {
                    "vec" or "overrightarrow" => "vec",
                    "overline" or "bar" => "overline",
                    "underline" => "underline",
                    "hat" or "widehat" => "hat",
                    _ => "tilde",
                };
                return new D2dMathBox { Kind = D2dMathKind.Accent, FontSize = size, A = body, AccentKind = kind };
            }

            // 大算子（sum / prod / int / lim）
            if (BigOps.TryGetValue(cmd, out var bigSym))
            {
                float opSize = cmd == "lim" ? size : size * 1.28f;
                return new D2dMathBox
                {
                    Kind = D2dMathKind.Text,
                    FontSize = opSize,
                    Text = bigSym,
                    Italic = false,
                    IsBigOp = true,
                };
            }

            // 正体函数名（sin/cos/ln/lg/log...）
            if (UprightFuncs.Contains(cmd))
                return MakeText(cmd + " ", size, italic: false);

            // 常见符号表
            if (Symbols.TryGetValue(cmd, out var sym))
            {
                bool padded = cmd is "pm" or "mp" or "times" or "div" or "le" or "leq" or "leqslant"
                    or "ge" or "geq" or "geqslant" or "ne" or "neq" or "approx" or "equiv" or "sim"
                    or "in" or "notin" or "subset" or "subseteq" or "supset" or "supseteq"
                    or "cup" or "cap" or "to" or "rightarrow" or "leftarrow" or "Rightarrow"
                    or "Leftrightarrow" or "iff" or "parallel" or "perp";
                return MakeText(padded ? " " + sym + " " : sym, size, italic: false);
            }

            // 未知命令：保留名称，绝不吐出反斜杠和崩溃
            return MakeText(cmd, size, italic: false);
        }

        private D2dMathBox ParseEnvironment(float size)
        {
            string env = ReadRawGroup().Trim();
            // array 可能后跟列对齐说明 {ccc}
            if (env == "array")
            {
                SkipSpaces();
                if (!Eof && Peek == '{') _ = ReadRawGroup();
            }

            float cellSize = MathF.Max(8f, size * 0.90f);
            var rows = new List<List<D2dMathBox>>();
            var curRow = new List<D2dMathBox>();

            while (!Eof)
            {
                SkipSpaces();
                if (StartsWith("\\end{"))
                {
                    _i += "\\end".Length;
                    _ = ReadRawGroup();
                    break;
                }
                var cell = ParseRow(cellSize, "END_CELL");
                curRow.Add(cell ?? MakeText("", cellSize, false));
                SkipSpaces();
                if (!Eof && Peek == '&')
                {
                    _i++;
                    continue;
                }
                if (StartsWith("\\\\"))
                {
                    _i += 2;
                    // 跳过可选行距 [4pt]
                    SkipSpaces();
                    if (!Eof && Peek == '[')
                    {
                        while (!Eof && Peek != ']') _i++;
                        if (!Eof && Peek == ']') _i++;
                    }
                    rows.Add(curRow);
                    curRow = new List<D2dMathBox>();
                    continue;
                }
                if (StartsWith("\\end{"))
                {
                    _i += "\\end".Length;
                    _ = ReadRawGroup();
                    break;
                }
                break;
            }
            if (curRow.Count > 0) rows.Add(curRow);
            if (rows.Count == 0) return MakeText("", size, false);

            var table = new D2dMathBox
            {
                Kind = D2dMathKind.Table,
                FontSize = size,
                Rows = rows,
            };
            (string ld, string rd) = env switch
            {
                "cases" => ("{", "."),
                "pmatrix" => ("(", ")"),
                "bmatrix" => ("[", "]"),
                "Bmatrix" => ("{", "}"),
                "vmatrix" => ("|", "|"),
                "Vmatrix" => ("‖", "‖"),
                _ => ("", ""),
            };
            if (ld.Length > 0 || rd.Length > 0)
            {
                return new D2dMathBox
                {
                    Kind = D2dMathKind.Delim,
                    FontSize = size,
                    A = table,
                    LeftDelim = ld,
                    RightDelim = rd,
                };
            }
            return table;
        }

        private string ReadDelimiter()
        {
            SkipSpaces();
            if (Eof) return ".";
            if (Peek == '\\')
            {
                _i++;
                if (Eof) return ".";
                if (!char.IsLetter(Peek)) return _s[_i++].ToString();
                int st = _i;
                while (!Eof && char.IsLetter(_s[_i])) _i++;
                string cmd = _s[st.._i];
                return Symbols.TryGetValue(cmd, out var mapped) ? mapped : cmd;
            }
            return _s[_i++].ToString();
        }

        private string ReadRawGroup()
        {
            SkipSpaces();
            if (Eof) return "";
            if (Peek != '{') return _s[_i++].ToString();
            _i++;
            int depth = 1;
            var sb = new StringBuilder();
            while (!Eof && depth > 0)
            {
                char c = _s[_i++];
                if (c == '{') { depth++; sb.Append(c); }
                else if (c == '}') { depth--; if (depth > 0) sb.Append(c); }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private bool StartsWith(string token)
            => _i + token.Length <= _s.Length
               && string.Compare(_s, _i, token, 0, token.Length, StringComparison.Ordinal) == 0;

        private static D2dMathBox MakeText(string text, float size, bool italic, bool bold = false)
            => new()
            {
                Kind = D2dMathKind.Text,
                Text = text ?? "",
                FontSize = size,
                Italic = italic,
                Bold = bold,
            };
    }

    // =========================================================================
    //  2. 递归基线排版测量（纯数值，零 GDI+，零进程）
    // =========================================================================

    private static float MeasureGlyphWidth(string text, float fontSize, bool italic)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        float w = 0f;
        foreach (char ch in text)
        {
            if (ch == ' ') { w += fontSize * 0.28f; continue; }
            if (ch >= 0x2E80 && ch <= 0x9FFF || ch >= 0xF900 && ch <= 0xFAFF || ch >= 0xFF00 && ch <= 0xFFEF)
            { w += fontSize * 1.0f; continue; }
            if (ch is 'i' or 'l' or 'I' or '1' or '.' or ',' or '\'' or '′' or '|' or '!')
            { w += fontSize * 0.36f; continue; }
            if (ch is 'm' or 'w' or 'M' or 'W' or '∑' or '∏' or '⋃' or '⋂' or '∞' or '±' or '×' or '÷' or '≤' or '≥' or '≠' or '≈' or '→' or '⇒' or '⇔')
            { w += fontSize * 0.82f; continue; }
            if (ch is '(' or ')' or '[' or ']' or '{' or '}')
            { w += fontSize * 0.42f; continue; }
            w += fontSize * (italic ? 0.58f : 0.56f);
        }
        return w;
    }

    private static void Layout(D2dMathBox n)
    {
        if (n == null) return;
        float fs = MathF.Max(8f, n.FontSize);
        float axis = fs * 0.28f; // 数学中轴在基线之上

        switch (n.Kind)
        {
            case D2dMathKind.Text:
                n.Width = MeasureGlyphWidth(n.Text, fs, n.Italic);
                n.Ascent = fs * (n.IsBigOp ? 0.92f : 0.82f);
                n.Descent = fs * (n.IsBigOp ? 0.36f : 0.26f);
                break;

            case D2dMathKind.Row:
            {
                float w = 0f, asc = fs * 0.72f, desc = fs * 0.22f;
                if (n.Children != null)
                {
                    foreach (var c in n.Children)
                    {
                        Layout(c);
                        w += c.Width;
                        if (c.Ascent > asc) asc = c.Ascent;
                        if (c.Descent > desc) desc = c.Descent;
                    }
                }
                n.Width = w;
                n.Ascent = asc;
                n.Descent = desc;
                break;
            }

            case D2dMathKind.Frac:
            {
                Layout(n.A);
                Layout(n.B);
                float padX = fs * 0.16f;
                float gap = fs * 0.15f;
                float bar = MathF.Max(1.1f, fs * 0.065f);
                float numW = n.A?.Width ?? 0f;
                float denW = n.B?.Width ?? 0f;
                float numH = n.A?.Height ?? fs * 0.7f;
                float denH = n.B?.Height ?? fs * 0.7f;
                n.Width = MathF.Max(numW, denW) + padX * 2f;
                n.Ascent = axis + bar * 0.5f + gap + numH;
                n.Descent = MathF.Max(fs * 0.26f, denH + gap + bar * 0.5f - axis);
                break;
            }

            case D2dMathKind.Sqrt:
            {
                Layout(n.A);
                if (n.B != null) Layout(n.B);
                float bodyW = n.A?.Width ?? fs * 0.6f;
                float bodyAsc = n.A?.Ascent ?? fs * 0.8f;
                float bodyDesc = n.A?.Descent ?? fs * 0.24f;
                float hookW = MathF.Max(fs * 0.58f, (n.B?.Width ?? 0f) + fs * 0.24f);
                float topPad = fs * 0.22f;
                n.Width = hookW + bodyW + fs * 0.14f;
                n.Ascent = bodyAsc + topPad;
                n.Descent = bodyDesc + fs * 0.04f;
                break;
            }

            case D2dMathKind.Script:
            {
                Layout(n.A);
                if (n.B != null) Layout(n.B);
                if (n.C != null) Layout(n.C);
                float bw = n.A?.Width ?? 0f;
                float ba = n.A?.Ascent ?? fs * 0.8f;
                float bd = n.A?.Descent ?? fs * 0.24f;

                if (n.A != null && n.A.IsBigOp && n.A.Text != "∫")
                {
                    // 求和/连乘/极限：上下限居中置于上下方
                    float gap = fs * 0.08f;
                    float supH = n.B?.Height ?? 0f;
                    float subH = n.C?.Height ?? 0f;
                    n.Width = MathF.Max(bw, MathF.Max(n.B?.Width ?? 0f, n.C?.Width ?? 0f)) + fs * 0.16f;
                    n.Ascent = ba + (supH > 0 ? supH + gap : 0f);
                    n.Descent = bd + (subH > 0 ? subH + gap : 0f);
                }
                else
                {
                    float supW = n.B?.Width ?? 0f;
                    float subW = n.C?.Width ?? 0f;
                    float scriptGap = fs * 0.06f;
                    n.Width = bw + scriptGap + MathF.Max(supW, subW);
                    float supShift = MathF.Max(fs * 0.36f, ba * 0.54f);
                    float subShift = MathF.Max(fs * 0.22f, bd * 0.85f);
                    n.Ascent = MathF.Max(ba, n.B != null ? supShift + n.B.Ascent : ba);
                    n.Descent = MathF.Max(bd, n.C != null ? subShift + n.C.Descent : bd);
                }
                break;
            }

            case D2dMathKind.Accent:
            {
                Layout(n.A);
                float bw = n.A?.Width ?? fs * 0.5f;
                float ba = n.A?.Ascent ?? fs * 0.8f;
                float bd = n.A?.Descent ?? fs * 0.24f;
                n.Width = bw + fs * 0.08f;
                if (n.AccentKind == "underline")
                {
                    n.Ascent = ba;
                    n.Descent = bd + fs * 0.22f;
                }
                else
                {
                    n.Ascent = ba + fs * (n.AccentKind == "vec" ? 0.32f : 0.24f);
                    n.Descent = bd;
                }
                break;
            }

            case D2dMathKind.Delim:
            {
                Layout(n.A);
                float bodyW = n.A?.Width ?? 0f;
                float bodyA = n.A?.Ascent ?? fs * 0.82f;
                float bodyD = n.A?.Descent ?? fs * 0.26f;
                float lw = DelimWidth(n.LeftDelim, fs);
                float rw = DelimWidth(n.RightDelim, fs);
                n.Width = lw + bodyW + rw;
                n.Ascent = bodyA + fs * 0.06f;
                n.Descent = bodyD + fs * 0.06f;
                break;
            }

            case D2dMathKind.Table:
            {
                int rowCount = n.Rows?.Count ?? 0;
                int cols = 0;
                for (int r = 0; r < rowCount; r++)
                    cols = Math.Max(cols, n.Rows[r].Count);
                n.ColWidths = new float[cols];
                n.RowAscents = new float[rowCount];
                n.RowDescents = new float[rowCount];
                for (int r = 0; r < rowCount; r++)
                {
                    float ra = fs * 0.72f, rd = fs * 0.24f;
                    for (int c = 0; c < n.Rows[r].Count; c++)
                    {
                        var cell = n.Rows[r][c];
                        Layout(cell);
                        if (cell.Width > n.ColWidths[c]) n.ColWidths[c] = cell.Width;
                        if (cell.Ascent > ra) ra = cell.Ascent;
                        if (cell.Descent > rd) rd = cell.Descent;
                    }
                    n.RowAscents[r] = ra;
                    n.RowDescents[r] = rd;
                }
                float colGap = fs * 0.55f;
                float rowGap = fs * 0.28f;
                float totalW = 0f;
                for (int c = 0; c < cols; c++) totalW += n.ColWidths[c] + (c > 0 ? colGap : 0f);
                float totalH = 0f;
                for (int r = 0; r < rowCount; r++)
                    totalH += n.RowAscents[r] + n.RowDescents[r] + (r > 0 ? rowGap : 0f);
                n.Width = totalW + fs * 0.24f;
                n.Ascent = totalH * 0.5f + axis;
                n.Descent = MathF.Max(fs * 0.24f, totalH * 0.5f - axis);
                break;
            }
        }
    }

    private static float DelimWidth(string d, float fs)
    {
        if (string.IsNullOrEmpty(d) || d == ".") return 0f;
        if (d is "{" or "}") return fs * 0.58f;
        if (d is "|" or "‖") return fs * 0.36f;
        return fs * 0.46f;
    }

    // =========================================================================
    //  3. 纯 Direct2D / DirectWrite 矢量渲染（无限缩放不发糊）
    // =========================================================================

    internal static void Draw(
        ID2D1DeviceContext ctx,
        D2dMathBox box,
        float x,
        float y,
        Color4 color,
        ID2D1SolidColorBrush brush,
        Func<float, bool, bool, IDWriteTextFormat> getFormat,
        float scale = 1f)
    {
        if (ctx == null || box == null || brush == null || getFormat == null) return;
        brush.Color = color;
        if (MathF.Abs(scale - 1f) > 0.002f)
        {
            var saved = ctx.Transform;
            ctx.Transform = Matrix3x2.CreateTranslation(-x, -y)
                            * Matrix3x2.CreateScale(scale)
                            * Matrix3x2.CreateTranslation(x, y)
                            * saved;
            DrawNode(ctx, box, x, y + box.Ascent, brush, getFormat);
            ctx.Transform = saved;
            return;
        }
        DrawNode(ctx, box, x, y + box.Ascent, brush, getFormat);
    }

    /// <summary>绘制单个节点；<paramref name="baselineY"/> 为该节点的数学基线纵坐标。</summary>
    private static void DrawNode(
        ID2D1DeviceContext ctx,
        D2dMathBox n,
        float x,
        float baselineY,
        ID2D1SolidColorBrush brush,
        Func<float, bool, bool, IDWriteTextFormat> getFormat)
    {
        if (n == null) return;
        float fs = MathF.Max(8f, n.FontSize);
        float axisY = baselineY - fs * 0.28f;
        float strokeW = MathF.Max(1.05f, fs * 0.065f);

        switch (n.Kind)
        {
            case D2dMathKind.Text:
            {
                if (string.IsNullOrEmpty(n.Text)) break;
                var fmt = getFormat(fs, n.Bold, n.Italic);
                float top = baselineY - n.Ascent;
                ctx.DrawText(n.Text, fmt,
                    new Rect(x, top, MathF.Max(n.Width + fs * 0.6f, fs), n.Height + fs * 0.35f),
                    brush);
                break;
            }

            case D2dMathKind.Row:
            {
                if (n.Children == null) break;
                float cx = x;
                foreach (var c in n.Children)
                {
                    DrawNode(ctx, c, cx, baselineY, brush, getFormat);
                    cx += c.Width;
                }
                break;
            }

            case D2dMathKind.Frac:
            {
                float padX = fs * 0.16f;
                float gap = fs * 0.15f;
                // 分子居中画在分数线上方
                if (n.A != null)
                {
                    float nx = x + (n.Width - n.A.Width) * 0.5f;
                    float nBase = axisY - strokeW * 0.5f - gap - n.A.Descent;
                    DrawNode(ctx, n.A, nx, nBase, brush, getFormat);
                }
                // 分数线
                ctx.DrawLine(
                    new Vector2(x + padX * 0.4f, axisY),
                    new Vector2(x + n.Width - padX * 0.4f, axisY),
                    brush, strokeW);
                // 分母居中画在分数线下方
                if (n.B != null)
                {
                    float dx = x + (n.Width - n.B.Width) * 0.5f;
                    float dBase = axisY + strokeW * 0.5f + gap + n.B.Ascent;
                    DrawNode(ctx, n.B, dx, dBase, brush, getFormat);
                }
                break;
            }

            case D2dMathKind.Sqrt:
            {
                float bodyW = n.A?.Width ?? fs * 0.6f;
                float hookW = MathF.Max(fs * 0.58f, (n.B?.Width ?? 0f) + fs * 0.24f);
                float topY = baselineY - n.Ascent + strokeW * 0.7f;
                float botY = baselineY + (n.A?.Descent ?? fs * 0.2f);
                float midY = topY + (botY - topY) * 0.56f;

                float x0 = x + MathF.Max(0f, hookW - fs * 0.55f);
                float x1 = x0 + fs * 0.14f;
                float x2 = x + hookW * 0.62f;
                float x3 = x + hookW;
                float x4 = x + n.Width - fs * 0.04f;

                ctx.DrawLine(new Vector2(x0, midY), new Vector2(x1, midY - fs * 0.06f), brush, strokeW);
                ctx.DrawLine(new Vector2(x1, midY - fs * 0.06f), new Vector2(x2, botY), brush, strokeW * 1.15f);
                ctx.DrawLine(new Vector2(x2, botY), new Vector2(x3, topY), brush, strokeW);
                ctx.DrawLine(new Vector2(x3, topY), new Vector2(x4, topY), brush, strokeW);

                if (n.B != null)
                {
                    float ix = x + MathF.Max(0f, x2 - n.B.Width - fs * 0.08f);
                    float iBase = midY - fs * 0.12f - n.B.Descent;
                    DrawNode(ctx, n.B, ix, iBase, brush, getFormat);
                }
                if (n.A != null)
                    DrawNode(ctx, n.A, x3 + fs * 0.06f, baselineY, brush, getFormat);
                break;
            }

            case D2dMathKind.Script:
            {
                if (n.A != null && n.A.IsBigOp && n.A.Text != "∫")
                {
                    float gap = fs * 0.08f;
                    float ax = x + (n.Width - n.A.Width) * 0.5f;
                    DrawNode(ctx, n.A, ax, baselineY, brush, getFormat);
                    if (n.B != null)
                    {
                        float sx = x + (n.Width - n.B.Width) * 0.5f;
                        float sBase = baselineY - n.A.Ascent - gap - n.B.Descent;
                        DrawNode(ctx, n.B, sx, sBase, brush, getFormat);
                    }
                    if (n.C != null)
                    {
                        float sx = x + (n.Width - n.C.Width) * 0.5f;
                        float sBase = baselineY + n.A.Descent + gap + n.C.Ascent;
                        DrawNode(ctx, n.C, sx, sBase, brush, getFormat);
                    }
                }
                else
                {
                    DrawNode(ctx, n.A, x, baselineY, brush, getFormat);
                    float sx = x + (n.A?.Width ?? 0f) + fs * 0.06f;
                    float ba = n.A?.Ascent ?? fs * 0.8f;
                    float bd = n.A?.Descent ?? fs * 0.24f;
                    if (n.B != null)
                    {
                        float supShift = MathF.Max(fs * 0.36f, ba * 0.54f);
                        DrawNode(ctx, n.B, sx, baselineY - supShift, brush, getFormat);
                    }
                    if (n.C != null)
                    {
                        float subShift = MathF.Max(fs * 0.22f, bd * 0.85f);
                        DrawNode(ctx, n.C, sx, baselineY + subShift, brush, getFormat);
                    }
                }
                break;
            }

            case D2dMathKind.Accent:
            {
                float bx = x + fs * 0.04f;
                float bw = n.A?.Width ?? fs * 0.5f;
                DrawNode(ctx, n.A, bx, baselineY, brush, getFormat);
                if (n.AccentKind == "underline")
                {
                    float uy = baselineY + (n.A?.Descent ?? fs * 0.22f) + fs * 0.08f;
                    ctx.DrawLine(new Vector2(bx, uy), new Vector2(bx + bw, uy), brush, strokeW);
                }
                else
                {
                    float ay = baselineY - (n.A?.Ascent ?? fs * 0.8f) - fs * 0.08f;
                    if (n.AccentKind == "vec")
                    {
                        float yArrow = ay - fs * 0.04f;
                        ctx.DrawLine(new Vector2(bx, yArrow), new Vector2(bx + bw, yArrow), brush, strokeW);
                        float tip = MathF.Max(3f, fs * 0.20f);
                        ctx.DrawLine(new Vector2(bx + bw - tip, yArrow - tip * 0.55f),
                                     new Vector2(bx + bw, yArrow), brush, strokeW);
                        ctx.DrawLine(new Vector2(bx + bw - tip, yArrow + tip * 0.55f),
                                     new Vector2(bx + bw, yArrow), brush, strokeW);
                    }
                    else if (n.AccentKind == "hat")
                    {
                        float mx = bx + bw * 0.5f;
                        float hw = MathF.Min(bw * 0.45f, fs * 0.35f);
                        ctx.DrawLine(new Vector2(mx - hw, ay + fs * 0.04f), new Vector2(mx, ay - fs * 0.12f), brush, strokeW);
                        ctx.DrawLine(new Vector2(mx, ay - fs * 0.12f), new Vector2(mx + hw, ay + fs * 0.04f), brush, strokeW);
                    }
                    else
                    {
                        ctx.DrawLine(new Vector2(bx, ay), new Vector2(bx + bw, ay), brush, strokeW);
                    }
                }
                break;
            }

            case D2dMathKind.Delim:
            {
                float lw = DelimWidth(n.LeftDelim, fs);
                float rw = DelimWidth(n.RightDelim, fs);
                float top = baselineY - n.Ascent + fs * 0.04f;
                float bot = baselineY + n.Descent - fs * 0.04f;
                if (lw > 0f) DrawDelim(ctx, n.LeftDelim, x, top, lw, bot - top, strokeW, brush);
                if (n.A != null) DrawNode(ctx, n.A, x + lw, baselineY, brush, getFormat);
                if (rw > 0f) DrawDelim(ctx, n.RightDelim, x + n.Width - rw, top, rw, bot - top, strokeW, brush);
                break;
            }

            case D2dMathKind.Table:
            {
                if (n.Rows == null || n.ColWidths == null) break;
                float colGap = fs * 0.55f;
                float rowGap = fs * 0.28f;
                float curY = baselineY - n.Ascent + fs * 0.04f;
                for (int r = 0; r < n.Rows.Count; r++)
                {
                    float rBase = curY + n.RowAscents[r];
                    float curX = x + fs * 0.12f;
                    for (int c = 0; c < n.Rows[r].Count; c++)
                    {
                        var cell = n.Rows[r][c];
                        DrawNode(ctx, cell, curX, rBase, brush, getFormat);
                        curX += n.ColWidths[c] + colGap;
                    }
                    curY += n.RowAscents[r] + n.RowDescents[r] + rowGap;
                }
                break;
            }
        }
    }

    private static void DrawDelim(ID2D1DeviceContext ctx, string d, float x, float y,
                                  float w, float h, float sw, ID2D1SolidColorBrush brush)
    {
        if (string.IsNullOrEmpty(d) || d == ".") return;
        float x0 = x + w * 0.20f;
        float x1 = x + w * 0.80f;
        float xm = x + w * 0.50f;
        float ym = y + h * 0.50f;

        switch (d)
        {
            case "|":
                ctx.DrawLine(new Vector2(xm, y), new Vector2(xm, y + h), brush, sw);
                break;
            case "‖":
                ctx.DrawLine(new Vector2(xm - sw * 1.4f, y), new Vector2(xm - sw * 1.4f, y + h), brush, sw);
                ctx.DrawLine(new Vector2(xm + sw * 1.4f, y), new Vector2(xm + sw * 1.4f, y + h), brush, sw);
                break;
            case "[":
                ctx.DrawLine(new Vector2(x1, y), new Vector2(x0 + sw, y), brush, sw);
                ctx.DrawLine(new Vector2(x0 + sw, y), new Vector2(x0 + sw, y + h), brush, sw);
                ctx.DrawLine(new Vector2(x0 + sw, y + h), new Vector2(x1, y + h), brush, sw);
                break;
            case "]":
                ctx.DrawLine(new Vector2(x0, y), new Vector2(x1 - sw, y), brush, sw);
                ctx.DrawLine(new Vector2(x1 - sw, y), new Vector2(x1 - sw, y + h), brush, sw);
                ctx.DrawLine(new Vector2(x1 - sw, y + h), new Vector2(x0, y + h), brush, sw);
                break;
            case "(":
            {
                const int segs = 12;
                float curve = MathF.Min(w * 0.42f, h * 0.18f);
                Vector2 prev = new(x1, y);
                for (int i = 1; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float py = y + h * t;
                    float px = x1 - curve * MathF.Sin(MathF.PI * t);
                    var cur = new Vector2(px, py);
                    ctx.DrawLine(prev, cur, brush, sw);
                    prev = cur;
                }
                break;
            }
            case ")":
            {
                const int segs = 12;
                float curve = MathF.Min(w * 0.42f, h * 0.18f);
                Vector2 prev = new(x0, y);
                for (int i = 1; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float py = y + h * t;
                    float px = x0 + curve * MathF.Sin(MathF.PI * t);
                    var cur = new Vector2(px, py);
                    ctx.DrawLine(prev, cur, brush, sw);
                    prev = cur;
                }
                break;
            }
            case "{":
            {
                float bend = MathF.Min(w * 0.34f, h * 0.12f);
                float stemX = x0 + bend;
                ctx.DrawLine(new Vector2(x1, y), new Vector2(stemX, y + bend), brush, sw);
                ctx.DrawLine(new Vector2(stemX, y + bend), new Vector2(stemX, ym - bend), brush, sw);
                ctx.DrawLine(new Vector2(stemX, ym - bend), new Vector2(x0, ym), brush, sw);
                ctx.DrawLine(new Vector2(x0, ym), new Vector2(stemX, ym + bend), brush, sw);
                ctx.DrawLine(new Vector2(stemX, ym + bend), new Vector2(stemX, y + h - bend), brush, sw);
                ctx.DrawLine(new Vector2(stemX, y + h - bend), new Vector2(x1, y + h), brush, sw);
                break;
            }
            case "}":
            {
                float bend = MathF.Min(w * 0.34f, h * 0.12f);
                float stemX = x1 - bend;
                ctx.DrawLine(new Vector2(x0, y), new Vector2(stemX, y + bend), brush, sw);
                ctx.DrawLine(new Vector2(stemX, y + bend), new Vector2(stemX, ym - bend), brush, sw);
                ctx.DrawLine(new Vector2(stemX, ym - bend), new Vector2(x1, ym), brush, sw);
                ctx.DrawLine(new Vector2(x1, ym), new Vector2(stemX, ym + bend), brush, sw);
                ctx.DrawLine(new Vector2(stemX, ym + bend), new Vector2(stemX, y + h - bend), brush, sw);
                ctx.DrawLine(new Vector2(stemX, y + h - bend), new Vector2(x0, y + h), brush, sw);
                break;
            }
            default:
                ctx.DrawLine(new Vector2(xm, y), new Vector2(xm, y + h), brush, sw);
                break;
        }
    }
}
