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
}

/// <summary>AI 作图渲染桩：主程序已剥离 SkiaSharp，实际作图渲染归 InkPlugin.Ai（ADR-006）。</summary>
internal static class PlotRenderer
{
    public static ImageData Render(PlotSpec spec, int width = 1100, int height = 760) => null;
}
