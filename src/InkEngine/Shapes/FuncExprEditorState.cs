// [职责] 自定义函数一体化公式编辑器纯状态与编辑逻辑（零 UI / Win32 依赖）：选区/光标编辑、实时校验预览、4 组母图模板、最近使用历史（手写 JSON 持久化，最多 8 条去重）。
// [测试] --unittest CustomFuncAndTemplates / --conicpaneltest

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed class FuncExprEditorState
{
    public const int MaxRecent = 8;
    public const int TabDerivative = 0;
    public const int TabTangent = 1;
    public const int TabClassic = 2;
    public const int TabRecent = 3;
    public const int TabCount = 4;
    public const string HistoryFileName = "custom-func-history.json";

    public static readonly string[] TabLabels = { "导数六大", "切线放缩", "经典综合", "含参 & 最近" };

    /// <summary>Tab 0 导数六大 / Tab 1 切线放缩 / Tab 2 经典综合（每页 3 列 × 2 行 = 6 枚；表达式全部可直接解析）。</summary>
    internal static readonly (string Label, string Expr)[][] Templates =
    {
        new[]
        {
            ("x·eˣ", "x*exp(x)"), ("x/eˣ", "x/exp(x)"), ("eˣ/x", "exp(x)/x"),
            ("x·lnx", "x*ln(x)"), ("lnx/x", "ln(x)/x"), ("x/lnx", "x/ln(x)"),
        },
        new[]
        {
            ("eˣ-x-1", "exp(x)-x-1"), ("lnx-x+1", "ln(x)-x+1"), ("sinx-x", "sin(x)-x"),
            ("x-ln(x+1)", "x-ln(x+1)"), ("eˣ-ex", "exp(x)-e*x"), ("x-sinx", "x-sin(x)"),
        },
        new[]
        {
            ("|x²-2x|", "|x^2-2x|"), ("x/(x²+1)", "x/(x^2+1)"), ("(2ˣ-1)/(2ˣ+1)", "(2^x-1)/(2^x+1)"),
            ("sinx/x", "sin(x)/x"), ("ln(√(x²+1)+x)", "ln(sqrt(x^2+1)+x)"), ("x³-3x", "x^3-3*x"),
        },
    };

    /// <summary>Tab 3「含参 &amp; 最近」高频补充（含参高频在前，空态正好 8 条推荐；与最近使用历史去重自然展示）。</summary>
    internal static readonly (string Label, string Expr)[] RecentSupplements =
    {
        ("eˣ-ax-1", "exp(x)-a*x-1"),
        ("lnx-ax", "ln(x)-a*x"),
        ("x³-3ax", "x^3-3*a*x"),
        ("ax²-2x", "a*x^2-2*x"),
        ("x²e⁻ˣ", "x^2*exp(-x)"),
        ("x·sinx", "x*sin(x)"),
        ("|lnx|", "abs(ln(x))"),
        ("(x²-1)/(x²+1)", "(x^2-1)/(x^2+1)"),
    };

    // ---- 运行态字段（纯内存） ----
    public bool IsOpen;
    public Stroke Target;
    public string Text = "";
    public int Caret;
    /// <summary>-1 = 无选区；否则选区另一端（与 Caret 一起构成 [SelStart, SelEnd)）。</summary>
    public int SelectAnchor = -1;
    /// <summary>0=导数六大 / 1=切线放缩 / 2=经典综合 / 3=最近使用。</summary>
    public int ActiveTab;
    public string ValidationError = "";
    public string PrettyPreview = "";
    public bool IsValid;
    public int HoverSlot = -1;
    public RectF DirtyPrev = RectF.Empty;

    public bool HasSelection => SelectAnchor >= 0 && SelectAnchor != Caret;
    public int SelStart => HasSelection ? Math.Min(Caret, SelectAnchor) : Caret;
    public int SelEnd => HasSelection ? Math.Max(Caret, SelectAnchor) : Caret;
    public int PresetCount => PresetCountForTab(ActiveTab);

    // ---- 打开 / 关闭 / 实时校验 ----

    public void Open(Stroke s)
    {
        Target = s;
        Text = string.IsNullOrWhiteSpace(s?.CustomFuncExpr)
            ? ElemFuncCustom.DefaultExpression
            : s.CustomFuncExpr.Trim();
        Caret = Text.Length;
        SelectAnchor = -1;
        ActiveTab = TabDerivative;
        HoverSlot = -1;
        IsOpen = true;
        Revalidate();
    }

    public void Close()
    {
        IsOpen = false;
        Target = null;
        Text = "";
        Caret = 0;
        SelectAnchor = -1;
        ActiveTab = TabDerivative;
        HoverSlot = -1;
        ValidationError = "";
        PrettyPreview = "";
        IsValid = false;
    }

    public void Revalidate()
    {
        string trimmed = (Text ?? "").Trim();
        if (trimmed.Length == 0)
        {
            IsValid = false;
            ValidationError = "请输入函数表达式";
            PrettyPreview = "";
            return;
        }
        bool ok = ElemFuncCustom.Validate(trimmed, out string err);
        IsValid = ok;
        ValidationError = ok ? "" : (string.IsNullOrWhiteSpace(err) ? "表达式无法解析" : err);
        PrettyPreview = ok ? ElemFuncCustom.FormatFormula(trimmed) : "";
    }

    public void SetActiveTab(int tab)
    {
        ActiveTab = Math.Clamp(tab, 0, TabCount - 1);
        HoverSlot = -1;
    }

    // ---- 编辑操作（纯逻辑） ----

    /// <summary>
    /// 在光标处插入文本；带选区时：函数模板（以 <c>()</c> 结尾）/ <c>| |</c> / <c>(</c> 把选中内容包进括号或绝对值。
    /// <paramref name="caretOffsetFromEnd"/>：相对插入段末尾的光标偏移，如 <c>ln()</c> 传 -1 让光标停在括号内。
    /// </summary>
    public void InsertText(string text, int caretOffsetFromEnd = 0)
    {
        if (!IsOpen || string.IsNullOrEmpty(text)) return;
        if (text == "| |") text = "||";
        bool hasSel = HasSelection;
        int start;
        string selected = "";
        if (hasSel)
        {
            start = SelStart;
            selected = Text.Substring(SelStart, SelEnd - SelStart);
            Text = Text.Remove(SelStart, SelEnd - SelStart);
        }
        else
        {
            start = Math.Clamp(Caret, 0, Text.Length);
        }

        string insert = text;
        int offset = caretOffsetFromEnd;
        if (hasSel)
        {
            if (text is "||" or "|")
            {
                insert = "|" + selected + "|";
                offset = 0;
            }
            else if (text is "(" or "()")
            {
                insert = "(" + selected + ")";
                offset = 0;
            }
            else if (text.EndsWith("()", StringComparison.Ordinal))
            {
                insert = text[..^2] + "(" + selected + ")";
                offset = 0;
            }
        }
        start = Math.Clamp(start, 0, Text.Length);
        Text = Text.Insert(start, insert);
        Caret = Math.Clamp(start + insert.Length + offset, 0, Text.Length);
        SelectAnchor = -1;
        Revalidate();
    }

    public void Backspace()
    {
        if (!IsOpen) return;
        if (HasSelection) { DeleteSelectionOnly(); Revalidate(); return; }
        if (Caret <= 0 || Text.Length == 0) return;
        int cut = Math.Clamp(Caret - 1, 0, Text.Length - 1);
        Text = Text.Remove(cut, 1);
        Caret = cut;
        SelectAnchor = -1;
        Revalidate();
    }

    public void Delete()
    {
        if (!IsOpen) return;
        if (HasSelection) { DeleteSelectionOnly(); Revalidate(); return; }
        if (Caret < 0 || Caret >= Text.Length) return;
        Text = Text.Remove(Caret, 1);
        SelectAnchor = -1;
        Revalidate();
    }

    private void DeleteSelectionOnly()
    {
        int start = SelStart, end = SelEnd;
        Text = Text.Remove(start, end - start);
        Caret = Math.Clamp(start, 0, Text.Length);
        SelectAnchor = -1;
    }

    public void MoveLeft()
    {
        if (!IsOpen) return;
        if (HasSelection) Caret = SelStart;
        else Caret = Math.Clamp(Caret - 1, 0, Text.Length);
        SelectAnchor = -1;
    }

    public void MoveRight()
    {
        if (!IsOpen) return;
        if (HasSelection) Caret = SelEnd;
        else Caret = Math.Clamp(Caret + 1, 0, Text.Length);
        SelectAnchor = -1;
    }

    public void Home()
    {
        if (!IsOpen) return;
        Caret = 0;
        SelectAnchor = -1;
    }

    public void End()
    {
        if (!IsOpen) return;
        Caret = Text.Length;
        SelectAnchor = -1;
    }

    public void SelectAll()
    {
        if (!IsOpen) return;
        SelectAnchor = 0;
        Caret = Text.Length;
    }

    public void Clear()
    {
        if (!IsOpen) return;
        Text = "";
        Caret = 0;
        SelectAnchor = -1;
        Revalidate();
    }

    public void ApplyPreset(string expr)
    {
        if (!IsOpen || expr == null) return;
        Text = expr;
        Caret = Text.Length;
        SelectAnchor = -1;
        Revalidate();
    }

    /// <summary>点击输入框大致定位光标：fraction ∈ [0,1] 映射到字符下标。</summary>
    public void PlaceCaretByFraction(float fraction)
    {
        if (!IsOpen) return;
        float f = float.IsFinite(fraction) ? Math.Clamp(fraction, 0f, 1f) : 1f;
        Caret = Math.Clamp((int)MathF.Round(f * Text.Length), 0, Text.Length);
        SelectAnchor = -1;
    }

    public string SelectedOrAllText()
    {
        if (HasSelection) return Text.Substring(SelStart, SelEnd - SelStart);
        return Text ?? "";
    }

    /// <summary>粘贴纯文本：折行 / 制表符压成空格、过滤控制字符后插入。</summary>
    public void PasteText(string raw)
    {
        if (!IsOpen || string.IsNullOrEmpty(raw)) return;
        var sb = new StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c == '\r' || c == '\n' || c == '\t') sb.Append(' ');
            else if (!char.IsControl(c)) sb.Append(c);
        }
        string t = sb.ToString().Trim();
        if (t.Length > 0) InsertText(t);
    }

    // ---- 母图模板 / 最近使用 ----

    public static string TabLabel(int tab)
        => tab >= 0 && tab < TabLabels.Length ? TabLabels[tab] : "";

    public static int PresetCountForTab(int tab)
    {
        if (tab == TabDerivative || tab == TabTangent || tab == TabClassic) return 6;
        if (tab != TabRecent) return 0;
        lock (HistoryGate)
        {
            EnsureHistory();
            // 最近使用（最多 8）排前，后面补含参 / 高频推荐（去重），总数封顶 8；空态正好 8 条推荐（含参 4 条在前）。
            int total = Math.Min(MaxRecent, _history.Count);
            int added = 0;
            for (int i = 0; i < RecentSupplements.Length && total + added < MaxRecent; i++)
                if (!HistoryContains(RecentSupplements[i].Expr)) added++;
            return Math.Min(MaxRecent, total + added);
        }
    }

    /// <summary>取当前页第 index 枚母图（label, expr）；越界返回 ("", "")。</summary>
    public (string Label, string Expr) PresetAt(int tab, int index)
    {
        if (index < 0) return ("", "");
        if (tab >= 0 && tab < Templates.Length)
        {
            var arr = Templates[tab];
            return index < arr.Length ? arr[index] : ("", "");
        }
        if (tab != TabRecent) return ("", "");
        return RecentItemAt(index);
    }

    private static (string Label, string Expr) RecentItemAt(int index)
    {
        lock (HistoryGate)
        {
            EnsureHistory();
            int hc = _history.Count;
            if (index < hc)
            {
                string expr = _history[index];
                return (RecentLabel(expr), expr);
            }
            int want = index - hc;
            for (int i = 0; i < RecentSupplements.Length; i++)
            {
                var item = RecentSupplements[i];
                if (HistoryContains(item.Expr)) continue;
                if (want == 0) return item;
                want--;
            }
            return ("", "");
        }
    }

    private static string RecentLabel(string expr)
    {
        string pretty = ElemFuncCustom.FormatFormula(expr);
        if (pretty.StartsWith("y = ", StringComparison.Ordinal)) pretty = pretty[4..];
        return string.IsNullOrWhiteSpace(pretty) ? expr : pretty;
    }

    private static bool HistoryContains(string expr)
    {
        for (int i = 0; i < _history.Count; i++)
            if (string.Equals(_history[i], expr, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // ---- 最近使用历史持久化（手写安全 JSON 数组，NativeAOT 零反射） ----

    /// <summary>测试隔离用：非 null 时替代 UserDataPaths.RoamingRoot 下的真实路径。</summary>
    internal static string HistoryPathOverride;
    /// <summary>自检模式（无测试覆盖路径时）跳过真实磁盘读写，零污染用户目录。</summary>
    internal static bool SkipRealHistoryPath;

    private static readonly object HistoryGate = new();
    private static List<string> _history;
    private static bool _historyLoaded;

    public static string HistoryFilePath
        => HistoryPathOverride ?? Path.Combine(UserDataPaths.RoamingRoot, HistoryFileName);

    public static int RecentHistoryCount
    {
        get
        {
            lock (HistoryGate)
            {
                EnsureHistory();
                return _history.Count;
            }
        }
    }

    public static IReadOnlyList<string> RecentSnapshot()
    {
        lock (HistoryGate)
        {
            EnsureHistory();
            return _history.ToArray();
        }
    }

    /// <summary>记录一次成功应用的公式：最近在前、去重（忽略大小写）、最多 8 条，并立即落盘。</summary>
    public static void RecordHistory(string expr)
    {
        string trimmed = (expr ?? "").Trim();
        if (trimmed.Length == 0) return;
        lock (HistoryGate)
        {
            EnsureHistory();
            for (int i = _history.Count - 1; i >= 0; i--)
                if (string.Equals(_history[i], trimmed, StringComparison.OrdinalIgnoreCase))
                    _history.RemoveAt(i);
            _history.Insert(0, trimmed);
            while (_history.Count > MaxRecent) _history.RemoveAt(_history.Count - 1);
            SaveHistoryLocked();
        }
    }

    internal static void ReloadHistoryForTests()
    {
        lock (HistoryGate)
        {
            _history = null;
            _historyLoaded = false;
        }
    }

    private static void EnsureHistory()
    {
        if (_historyLoaded && _history != null) return;
        _historyLoaded = true;
        var list = new List<string>(MaxRecent);
        try
        {
            if (HistoryPathOverride != null || !SkipRealHistoryPath)
            {
                string path = HistoryFilePath;
                if (File.Exists(path)) ParseJsonStringArray(File.ReadAllText(path, Encoding.UTF8), list);
            }
        }
        catch
        {
            list.Clear();
        }
        var clean = new List<string>(MaxRecent);
        for (int i = 0; i < list.Count && clean.Count < MaxRecent; i++)
        {
            string e = (list[i] ?? "").Trim();
            if (e.Length == 0) continue;
            bool dup = false;
            for (int k = 0; k < clean.Count; k++)
                if (string.Equals(clean[k], e, StringComparison.OrdinalIgnoreCase)) { dup = true; break; }
            if (!dup) clean.Add(e);
        }
        _history = clean;
    }

    private static void SaveHistoryLocked()
    {
        try
        {
            if (HistoryPathOverride == null && SkipRealHistoryPath) return;
            string path = HistoryFilePath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var sb = new StringBuilder(128);
            sb.Append('[');
            for (int i = 0; i < _history.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                AppendJsonString(sb, _history[i]);
            }
            sb.Append("]\n");
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // 静默降级：写不进去不影响编辑。
        }
    }

    private static void AppendJsonString(StringBuilder sb, string s)
    {
        sb.Append('"');
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }

    /// <summary>手写 JSON 字符串数组解析：只认 ["...","..."]，容错跳过空白 / 逗号 / 越界，损坏返回已读部分。</summary>
    internal static void ParseJsonStringArray(string json, List<string> dst)
    {
        if (string.IsNullOrEmpty(json) || dst == null) return;
        int i = 0, n = json.Length;
        while (i < n && json[i] != '[') i++;
        if (i >= n) return;
        i++;
        while (i < n)
        {
            while (i < n && (char.IsWhiteSpace(json[i]) || json[i] == ',')) i++;
            if (i >= n || json[i] == ']') break;
            if (json[i] != '"') { i++; continue; }
            i++;
            var sb = new StringBuilder(32);
            bool closed = false;
            while (i < n)
            {
                char c = json[i++];
                if (c == '"') { closed = true; break; }
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= n) break;
                char esc = json[i++];
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 <= n && ushort.TryParse(json.AsSpan(i, 4),
                                NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code))
                        {
                            sb.Append((char)code);
                            i += 4;
                        }
                        break;
                    default: sb.Append(esc); break;
                }
            }
            if (!closed) break;
            dst.Add(sb.ToString());
        }
    }
}
