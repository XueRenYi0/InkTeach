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
internal static partial class D2dMathEngine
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

            var structured = TryParseStructuralCommand(cmd, size);
            if (structured != null) return structured;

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

        private D2dMathBox TryParseStructuralCommand(string cmd, float size)
        {
            if (cmd is "frac" or "dfrac" or "tfrac")
            {
                float subSize = MathF.Max(8f, size * (cmd == "tfrac" ? 0.74f : 0.84f));
                var num = ParseGroupOrAtom(subSize) ?? MakeText("", subSize, false);
                var den = ParseGroupOrAtom(subSize) ?? MakeText("", subSize, false);
                return new D2dMathBox { Kind = D2dMathKind.Frac, FontSize = size, A = num, B = den };
            }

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

            if (cmd == "begin")
                return ParseEnvironment(size);

            if (cmd is "text" or "mathrm" or "operatorname" or "mathbf" or "boldsymbol" or "mathbb" or "mathcal")
            {
                string raw = ReadRawGroup();
                if (cmd == "mathbb" && raw.Length == 1 && Symbols.TryGetValue(raw, out var bb))
                    return MakeText(bb, size, italic: false);
                bool bold = cmd is "mathbf" or "boldsymbol";
                return MakeText(raw, size, italic: false, bold: bold);
            }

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

            return null;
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

}
