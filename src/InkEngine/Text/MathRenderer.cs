// [职责] 数学公式渲染入口：直接委派纯 Direct2D 矢量公式引擎 D2dMathEngine（已彻底移除 SkiaSharp / CSharpMath / 独立进程 IPC）。
// [测试] --unittest Ai

using Vortice.Mathematics;

namespace InkEngine;

internal static class MathRenderer
{
    internal static int CacheCount => D2dMathEngine.CacheCount;

    /// <summary>直接以纯 Direct2D 矢量布局测量一条 LaTeX 公式。</summary>
    public static D2dMathBox Measure(string latex, float fontSizePx)
        => D2dMathEngine.Measure(latex, fontSizePx);
}
