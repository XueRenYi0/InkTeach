using System.Numerics;
using System.Text.Json;

namespace InkEngine;

/// <summary>
/// AI 题图的“结构化图形”描述：点 / 线段 / 圆 / 标签。
///
/// 为什么不用图片：数学题图需要清晰、可缩放、标签位置稳定；让模型返回坐标，
/// 我们自己画矢量图，比让模型生成图片可靠得多。图片只作为 OCR 裁图/AI 配图兜底。
/// </summary>
internal sealed class FigureSpec
{
    public string Kind = "geometry2d";
    public readonly Dictionary<string, Vector2> Points2D = new();
    public readonly Dictionary<string, Vector3> Points3D = new();
    public readonly List<(string A, string B)> Segments = new();
    public readonly List<(string Center, float Radius)> Circles = new();
    public readonly Dictionary<string, string> Labels = new();
    /// <summary>kind=quadratic 时的 y = a x² + b x + c 系数。</summary>
    public float Qa = 1f, Qb, Qc;
    public float DomainMin = -6f, DomainMax = 6f;

    public static FigureSpec Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var spec = new FigureSpec { Kind = Str(root, "kind") ?? "geometry2d" };

            if (root.TryGetProperty("points", out var pts) && pts.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in pts.EnumerateObject())
                {
                    if (p.Value.ValueKind != JsonValueKind.Array) continue;
                    var nums = new List<float>();
                    foreach (var n in p.Value.EnumerateArray())
                        if (n.ValueKind == JsonValueKind.Number) nums.Add((float)n.GetDouble());
                    if (nums.Count >= 3)
                        spec.Points3D[p.Name] = new Vector3(nums[0], nums[1], nums[2]);
                    else if (nums.Count >= 2)
                        spec.Points2D[p.Name] = new Vector2(nums[0], nums[1]);
                }
            }

            void ReadEdges(string name)
            {
                if (!root.TryGetProperty(name, out var segs) || segs.ValueKind != JsonValueKind.Array)
                    return;
                foreach (var e in segs.EnumerateArray())
                {
                    if (e.ValueKind != JsonValueKind.Array) continue;
                    string a = null, b = null;
                    int k = 0;
                    foreach (var v in e.EnumerateArray())
                    {
                        if (v.ValueKind != JsonValueKind.String) continue;
                        if (k++ == 0) a = v.GetString(); else b = v.GetString();
                    }
                    if (!string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b))
                        spec.Segments.Add((a, b));
                }
            }
            ReadEdges("segments");
            ReadEdges("edges");

            if (root.TryGetProperty("circles", out var circles) && circles.ValueKind == JsonValueKind.Array)
            {
                foreach (var c in circles.EnumerateArray())
                {
                    string center = Str(c, "center");
                    float radius = 1f;
                    if (c.TryGetProperty("r", out var rv) && rv.ValueKind == JsonValueKind.Number)
                        radius = (float)rv.GetDouble();
                    if (!string.IsNullOrEmpty(center) && radius > 0f)
                        spec.Circles.Add((center, radius));
                }
            }

            if (root.TryGetProperty("labels", out var labels) && labels.ValueKind == JsonValueKind.Object)
                foreach (var l in labels.EnumerateObject())
                    if (l.Value.ValueKind == JsonValueKind.String)
                        spec.Labels[l.Name] = NormalizeLabel(l.Value.GetString());

            // 二次函数：AI 只给 a/b/c，曲线由本地采样/现有抛物线对象画。
            if (spec.Kind == "quadratic")
            {
                if (root.TryGetProperty("a", out var av) && av.ValueKind == JsonValueKind.Number)
                    spec.Qa = (float)av.GetDouble();
                if (root.TryGetProperty("b", out var bv) && bv.ValueKind == JsonValueKind.Number)
                    spec.Qb = (float)bv.GetDouble();
                if (root.TryGetProperty("c", out var cv) && cv.ValueKind == JsonValueKind.Number)
                    spec.Qc = (float)cv.GetDouble();
                if (root.TryGetProperty("domain", out var dv) && dv.ValueKind == JsonValueKind.Array)
                {
                    var nums = new List<float>();
                    foreach (var n in dv.EnumerateArray())
                        if (n.ValueKind == JsonValueKind.Number) nums.Add((float)n.GetDouble());
                    if (nums.Count >= 2) { spec.DomainMin = nums[0]; spec.DomainMax = nums[1]; }
                }
                return MathF.Abs(spec.Qa) > 0.0001f ? spec : null;
            }

            bool hasPoints = spec.Points2D.Count + spec.Points3D.Count > 0;
            return hasPoints && spec.Segments.Count > 0 ? spec : null;
        }
        catch
        {
            return null;
        }
    }

    private static string Str(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>把 ₁/² 之类的上下标换成普通字符，避免字体缺字显示成方框。</summary>
    internal static string NormalizeLabel(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char ch in s)
        {
            sb.Append(ch switch
            {
                '₀' => '0', '₁' => '1', '₂' => '2', '₃' => '3', '₄' => '4',
                '₅' => '5', '₆' => '6', '₇' => '7', '₈' => '8', '₉' => '9',
                '⁰' => '0', '¹' => '1', '²' => '2', '³' => '3', '⁴' => '4',
                '⁵' => '5', '⁶' => '6', '⁷' => '7', '⁸' => '8', '⁹' => '9',
                '−' => '-', '–' => '-', '—' => '-',
                _ => ch,
            });
        }
        return sb.ToString();
    }
}

/// <summary>
/// AI 题图离屏渲染桩：主程序已剥离 SkiaSharp，实际作图渲染由 InkPlugin.Ai 承担（ADR-006）。
/// 保留 <see cref="FigureSpec"/> 结构化解析供数据契约复用。
/// </summary>
internal static class FigureRenderer
{
    public static ImageData Render(FigureSpec spec, int width = 820, int height = 600) => null;

    public static ImageData RenderCard(FigureSpec spec, string title,
                                       int width = 1100, int height = 760) => null;

    /// <summary>自检/兜底：一个带标签的直角三角形。</summary>
    public static FigureSpec SampleTriangle()
    {
        var s = new FigureSpec { Kind = "geometry2d" };
        s.Points2D["A"] = new Vector2(0, 0);
        s.Points2D["B"] = new Vector2(4, 0);
        s.Points2D["C"] = new Vector2(0, 3);
        s.Segments.Add(("A", "B"));
        s.Segments.Add(("B", "C"));
        s.Segments.Add(("C", "A"));
        s.Labels["A"] = "A";
        s.Labels["B"] = "B";
        s.Labels["C"] = "C";
        return s;
    }

    /// <summary>自检/兜底：棱长 2 的正方体 ABCD-A1B1C1D1。</summary>
    public static FigureSpec SampleCube()
    {
        var s = new FigureSpec { Kind = "geometry3d" };
        s.Points3D["A"] = new Vector3(0, 0, 0);
        s.Points3D["B"] = new Vector3(2, 0, 0);
        s.Points3D["C"] = new Vector3(2, 2, 0);
        s.Points3D["D"] = new Vector3(0, 2, 0);
        s.Points3D["A1"] = new Vector3(0, 0, 2);
        s.Points3D["B1"] = new Vector3(2, 0, 2);
        s.Points3D["C1"] = new Vector3(2, 2, 2);
        s.Points3D["D1"] = new Vector3(0, 2, 2);
        foreach (var e in new[]
                 {
                     ("A", "B"), ("B", "C"), ("C", "D"), ("D", "A"),
                     ("A1", "B1"), ("B1", "C1"), ("C1", "D1"), ("D1", "A1"),
                     ("A", "A1"), ("B", "B1"), ("C", "C1"), ("D", "D1"),
                 })
            s.Segments.Add(e);
        foreach (var k in s.Points3D.Keys) s.Labels[k] = k;
        return s;
    }
}
