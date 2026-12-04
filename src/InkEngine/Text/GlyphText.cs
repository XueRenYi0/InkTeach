// [职责] 矢量文字轮廓排版桩：主程序剥离 SkiaSharp 后由 InkPlugin.Ai 承担（ADR-006）。

using System;
using System.Collections.Generic;
using System.IO;
using InkLocalization;
using Vortice.Mathematics;

namespace InkEngine;

public static class GlyphText
{
    public const float SizePerLineHeight = 1.05f;

    private static string FontsDir
        => Environment.GetFolderPath(Environment.SpecialFolder.Fonts) is { Length: > 0 } d
            ? d : @"C:\Windows\Fonts";

    private static string FirstFontFile(params string[] names)
    {
        string dir = FontsDir;
        foreach (string name in names)
        {
            string p = Path.Combine(dir, name);
            if (File.Exists(p)) return p;
        }
        return null;
    }

    private static string LatinFontPath => FirstFontFile("segoeui.ttf", "arial.ttf");
    private static string SymbolFontPath => FirstFontFile("seguisym.ttf", "segoeui.ttf", "arial.ttf");

    public static string CjkFontPath
    {
        get
        {
            string code = Loc.CurrentCode;
            if (code == "zh-CN")
                return FirstFontFile("simkai.ttf", "msyh.ttc", "simsun.ttc");
            if (code == "ja")
                return FirstFontFile("YuGothR.ttc", "meiryo.ttc", "msgothic.ttc", "msyh.ttc");
            if (code == "ko")
                return FirstFontFile("malgun.ttf", "gulim.ttc", "msyh.ttc");
            return LatinFontPath;
        }
    }

    public static string HandwritingFontPath => CjkFontPath;

    public sealed class Fonts
    {
        public string Cjk;
        public string Latin;
        public string Symbol;

        public static Fonts Default => new()
        {
            Cjk = CjkFontPath ?? LatinFontPath,
            Latin = LatinFontPath,
            Symbol = SymbolFontPath,
        };
    }

    public sealed class LineLayout
    {
        public List<List<System.Numerics.Vector2>> Contours = new();
        public float Width;
        public float Height;
        public float MinX;
        public float MinY;
        public float Advance;
        public string Missing = "";
    }

    public static LineLayout Layout(string fontPath, string text, float fontSize,
                                    float startX, float baselineY)
        => new();

    public static LineLayout Layout(Fonts fonts, string text, float fontSize,
                                    float startX, float baselineY)
        => new();

    internal static Stroke BuildLine(string fontPath, string text, RectF box, Color4 color,
                                     float sizeOverride = 0f, bool allowShrink = true)
        => null;

    public static RectF Measure(string fontPath, string text, float size) => default;
}
