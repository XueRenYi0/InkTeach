// [职责] 收藏库一键导入「初高中数学常用模板」：6 组课堂高价值原生 Stroke 组合，写入「数学模板」分类（自动指纹去重、不覆盖用户收藏）。
// [测试] --unittest CustomFuncAndTemplates / --librarytest

using System;
using System.Collections.Generic;
using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed class MathTemplateGroup
{
    public string Title;
    public List<Stroke> Strokes;
}

internal readonly struct MathTemplateImportResult
{
    public readonly int Imported;
    public readonly int Existing;
    public MathTemplateImportResult(int imported, int existing)
    {
        Imported = imported; Existing = existing;
    }
}

internal static class MathTemplates
{
    public const string CategoryName = "数学模板";

    private static readonly Color4 Ink = new(0.13f, 0.16f, 0.21f, 1f);
    private static readonly Color4 InkSoft = new(0.28f, 0.32f, 0.39f, 1f);
    private static readonly Color4 Blue = new(0.11f, 0.41f, 0.85f, 1f);
    private static readonly Color4 Red = new(0.85f, 0.23f, 0.24f, 1f);
    private static readonly Color4 Green = new(0.15f, 0.62f, 0.42f, 1f);
    private static readonly Color4 SoftBlue = new(0.30f, 0.55f, 0.88f, 1f);
    private static readonly Color4 SoftAmber = new(0.88f, 0.55f, 0.20f, 1f);
    private static readonly Color4 SoftGreen = new(0.30f, 0.68f, 0.50f, 1f);
    private static readonly Color4 BarBlue = new(0.18f, 0.36f, 0.66f, 1f);

    /// <summary>6 组程序化组合模板（每次调用构造结果逐字节一致，收藏指纹可稳定去重）。</summary>
    public static List<MathTemplateGroup> BuildAll() => new()
    {
        BuildCuboidWithAxes(),
        BuildVenn2(),
        BuildVenn3(),
        BuildSinCosCompare(),
        BuildExpLogInverse(),
        BuildHistogram(),
    };

    // ---- 1. 正方体 + 建系 ----------------------------------------------------

    private static MathTemplateGroup BuildCuboidWithAxes()
    {
        const float x0 = 62f, y0 = 58f, x1 = 172f, y1 = 168f;
        float w = x1 - x0;
        float d = w * 0.35f;
        var cube = new Stroke
        {
            Tool = Tool.Cuboid, Kind = StrokeKind.Cuboid,
            Color = Ink, Width = 2.2f,
            FuncShowAreaRect = true,   // Solid2 schema 标记
            ShowVertexLabels = true,   // 默认开顶点字母 A..D, A₁..D₁
        };
        cube.SetCuboidFront(x0, y0, x1, y1);
        cube.SetCuboidDepth(x1, y0 - d);

        var v = cube.CuboidVerticesLocal();
        var o = v[7];   // 背面左下角 D（教材 A 前左下 … D 后左下）
        var xDir = Vector2.Normalize(v[6] - v[7]);   // D → C（横向）
        var yDir = Vector2.Normalize(v[3] - v[7]);   // D → A（斜二测纵深）
        var zDir = Vector2.Normalize(v[4] - v[7]);   // D → D₁（向上）

        var axes = new Stroke
        {
            Tool = Tool.SpaceCoordinate, Kind = StrokeKind.SpaceCoordinate,
            Color = InkSoft, Width = 2f,
            ShowAxes = true,
            FuncShowAreaRect = true,   // SpaceCoordinate schema 标记
        };
        axes.SetSpaceAxisEndpoints(o,
            o + xDir * 112f,
            o + yDir * 82f,
            o + zDir * 112f);
        return new MathTemplateGroup
        {
            Title = "正方体+建系",
            Strokes = new List<Stroke> { cube, axes },
        };
    }

    // ---- 2 / 3. 韦恩图 -------------------------------------------------------

    private static Stroke MakeCircle(float cx, float cy, float r, Color4 color)
    {
        var s = new Stroke
        {
            Tool = Tool.Circle, Kind = StrokeKind.Circle,
            Color = color, Width = 2.4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.SetEnd(cx + r, cy);
        return s;
    }

    private static MathTemplateGroup BuildVenn2()
    {
        var a = MakeCircle(122f, 118f, 64f, SoftBlue);
        var b = MakeCircle(186f, 118f, 64f, SoftAmber);
        return new MathTemplateGroup
        {
            Title = "韦恩图（两集合）",
            Strokes = new List<Stroke> { a, b },
        };
    }

    private static MathTemplateGroup BuildVenn3()
    {
        var top = MakeCircle(150f, 94f, 64f, SoftBlue);
        var left = MakeCircle(112f, 158f, 64f, SoftAmber);
        var right = MakeCircle(188f, 158f, 64f, SoftGreen);
        return new MathTemplateGroup
        {
            Title = "韦恩图（三集合）",
            Strokes = new List<Stroke> { top, left, right },
        };
    }

    // ---- 4. 正弦余弦对比 ------------------------------------------------------

    private static Stroke MakeTrigCurve(Tool tool, StrokeKind kind, Vector2 origin, float posX, float posY,
        Color4 color, bool showAxes)
    {
        var s = new Stroke
        {
            Tool = tool, Kind = kind,
            Color = color, Width = 2.4f,
            ShowAxes = showAxes,
        };
        s.AddPoint(origin.X, origin.Y, 1f, 0);
        s.SetEnd(origin.X + posX, origin.Y - posY);
        ElemFuncTrig.ApplyCreationView(s, keepUnit: false);
        return s;
    }

    private static MathTemplateGroup BuildSinCosCompare()
    {
        var origin = new Vector2(138f, 148f);
        float posX = 235f;       // ≈ 2.2π × 34px：右侧完整一个周期
        float posY = 72f;        // 振幅 1 ≈ 34px，上下留 2 格
        var sin = MakeTrigCurve(Tool.Sine, StrokeKind.Sine, origin, posX, posY, Blue, showAxes: true);
        var cos = MakeTrigCurve(Tool.Cosine, StrokeKind.Cosine, origin, posX, posY, Red, showAxes: false);
        return new MathTemplateGroup
        {
            Title = "正弦余弦对比",
            Strokes = new List<Stroke> { sin, cos },
        };
    }

    // ---- 5. 指对反函数对称 ----------------------------------------------------

    private static MathTemplateGroup BuildExpLogInverse()
    {
        var origin = new Vector2(148f, 148f);
        var corner = new Vector2(origin.X + 105f, origin.Y - 105f);   // ±3.5 格，unit = 30px
        var exp = new Stroke
        {
            Tool = Tool.Exponential, Kind = StrokeKind.Exponential,
            Color = Blue, Width = 2.4f, ShowAxes = false,
        };
        exp.AddPoint(origin.X, origin.Y, 1f, 0);
        exp.SetEnd(corner.X, corner.Y);
        exp.FuncParam = 2f;

        var log = new Stroke
        {
            Tool = Tool.Logarithmic, Kind = StrokeKind.Logarithmic,
            Color = Red, Width = 2.4f, ShowAxes = false,
        };
        log.AddPoint(origin.X, origin.Y, 1f, 0);
        log.SetEnd(corner.X, corner.Y);
        log.FuncParam = 2f;

        var axes = new Stroke
        {
            Tool = Tool.Coordinate, Kind = StrokeKind.Coordinate,
            Color = InkSoft, Width = 2f,
            Grid = false,
            FuncShowFormula = true,   // y = x 参照线
        };
        axes.AddPoint(origin.X, origin.Y, 1f, 0);
        axes.SetEnd(corner.X, corner.Y);
        axes.SetAxisBox(origin.X, origin.Y, corner.X, corner.Y);
        return new MathTemplateGroup
        {
            Title = "指对反函数对称",
            Strokes = new List<Stroke> { axes, exp, log },
        };
    }

    // ---- 6. 频率分布直方图 ----------------------------------------------------

    private static MathTemplateGroup BuildHistogram()
    {
        var axes = new Stroke
        {
            Tool = Tool.Coordinate, Kind = StrokeKind.Coordinate,
            Color = InkSoft, Width = 2f,
            Grid = false,
            ShowAsymptotes = false,       // 不要刻度线
            ParabolaShowDefinition = false, // 不要刻度数字
        };
        axes.AddPoint(50f, 180f, 1f, 0);
        axes.SetEnd(230f, 40f);
        axes.SetAxisBox(50f, 180f, 230f, 40f);

        var strokes = new List<Stroke> { axes };
        float[] heights = { 28f, 52f, 104f, 128f, 72f };
        const float baselineY = 180f;
        const float barW = 30f;
        float x = 62f;
        for (int i = 0; i < heights.Length; i++)
        {
            var bar = new Stroke
            {
                Tool = Tool.Rectangle, Kind = StrokeKind.Rectangle,
                Color = BarBlue, Width = 2.2f,
            };
            bar.AddPoint(x, baselineY - heights[i], 1f, 0);
            bar.SetEnd(x + barW, baselineY);
            strokes.Add(bar);
            x += barW;
        }
        return new MathTemplateGroup
        {
            Title = "频率分布直方图",
            Strokes = strokes,
        };
    }

    // ---- 一键导入 -------------------------------------------------------------

    public static MathTemplateImportResult ImportAll()
    {
        var groups = BuildAll();
        var categories = ShapeLibrary.ListCategories();
        var cat = categories.Find(c => string.Equals(c.Name, CategoryName, StringComparison.Ordinal));
        if (cat == null) cat = ShapeLibrary.CreateCategory(CategoryName);

        int imported = 0, existing = 0;
        foreach (var group in groups)
        {
            string fp = CollectionFingerprint.Of(group.Strokes);
            if (fp != null && ShapeLibrary.FindByFingerprint(fp) != null)
            {
                existing++;
                continue;
            }
            var saved = ShapeLibrary.SaveEx(group.Strokes, cat.Id, group.Title);
            if (saved.Success && !saved.Duplicate) imported++;
            else if (saved.Duplicate) existing++;
        }
        return new MathTemplateImportResult(imported, existing);
    }
}
