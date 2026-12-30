// [职责] AI 作图数据模型（PlotSpec / PlotSeries / PlotConic）与无 Skia 渲染桩（ADR-006）。

using Vortice.Mathematics;

namespace InkEngine;

/// <summary>分段函数的一段：expr 在 [MinX,MaxX] 上生效；null = 不限制。</summary>
internal sealed class PlotPiece
{
    public string Expr = "";
    public float? MinX;
    public float? MaxX;
    public bool MinInclusive = true;
    public bool MaxInclusive = false;
}

/// <summary>一条函数曲线。第一版只用一条，后面多条直接加 list + 颜色。</summary>
internal sealed class PlotSeries
{
    public string Expr = "";
    public Color4 Color = new(0.12f, 0.14f, 0.18f, 1f);
    public string Label = "";
    public bool Dashed;
    /// <summary>非空 = 分段函数；每段自己的定义域。</summary>
    public readonly List<PlotPiece> Pieces = new();
    /// <summary>非空时直接用预采样点（圆锥曲线/参数曲线），不走 PlotExpression。</summary>
    public List<(float X, float Y)> Precomputed;
}

internal sealed class PlotConic
{
    /// <summary>ellipse / hyperbola / parabola</summary>
    public string Type = "ellipse";
    public float H, K;
    public float A = 3f, B = 2f;
    /// <summary>抛物线开口方向：right / left / up / down。</summary>
    public string Axis = "right";
    public string Equation = "";
    public Color4 Color = new(0.12f, 0.14f, 0.18f, 1f);
    public string Label = "";
}

/// <summary>AI 作图请求：函数 / 圆锥曲线 / 平面几何 / 立体几何。</summary>
internal sealed class PlotSpec
{
    public string Kind = "functions";
    public string Title = "";
    public float XMin = -5f, XMax = 5f;
    public readonly List<PlotSeries> Series = new();
    public readonly Dictionary<string, double> Params = new();
    public PlotConic Conic;
    public FigureSpec Figure;
    /// <summary>原生立体几何类型：cube / cuboid / prism / pyramid / frustum / cylinder / cone / conefrustum / sphere。</summary>
    public string SolidType = "";
    /// <summary>棱柱/棱锥/棱台底面边数（3..6）。</summary>
    public int SolidSides;
    /// <summary>原生平面几何类型：triangle / circle / rectangle / parallelogram / trapezoid / pentagon / hexagon。</summary>
    public string PlaneType = "";
}
