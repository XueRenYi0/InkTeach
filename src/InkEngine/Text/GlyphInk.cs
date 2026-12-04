// [职责] 字库描边桩：主程序剥离 SkiaSharp 后手写优化转轮廓能力归 InkPlugin.Ai（ADR-006）。

using System.Collections.Generic;

namespace InkEngine;

public static class GlyphInk
{
    /// <summary>一个字转出来的笔画（点已归一化到「字高 = 1」，原点在左上）。</summary>
    public sealed class Glyph
    {
        public float WidthRatio;
        public List<(float[] Xs, float[] Ys, float W)> Strokes = new();
    }

    public static Glyph Get(string fontPath, char ch) => null;

    public static string GetSvgPath(string fontPath, char ch) => null;
}
