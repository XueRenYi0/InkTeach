// [职责] 独立插件内的 LaTeX 公式高清渲染器（基于 CSharpMath.SkiaSharp）。

using CSharpMath.SkiaSharp;
using SkiaSharp;

namespace InkPlugin.Ai;

internal static class AiFormulaRenderer
{
    public static byte[] RenderPng(string latex, float fontSizePx, SKColor color, float scale,
        out int width, out int height)
    {
        width = 0;
        height = 0;
        if (string.IsNullOrWhiteSpace(latex)) return null;

        try
        {
            var painter = new MathPainter
            {
                LaTeX = latex.Trim(),
                DisplayErrorInline = false,
                FontSize = MathF.Max(8f, fontSizePx * Math.Clamp(scale, 1f, 4f)),
                TextColor = color,
            };
            var measured = painter.Measure(1200f);
            if (!string.IsNullOrEmpty(painter.ErrorMessage)) return null;
            if (measured.Width < 1f || measured.Height < 1f) return null;

            width = Math.Max(1, (int)MathF.Ceiling(measured.Width) + 12);
            height = Math.Max(1, (int)MathF.Ceiling(measured.Height) + 12);

            using var bmp = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
            using (var canvas = new SKCanvas(bmp))
            {
                canvas.Clear(SKColors.Transparent);
                painter.Draw(canvas, CSharpMath.Rendering.FrontEnd.TextAlignment.Left);
            }
            using var image = SKImage.FromBitmap(bmp);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data?.ToArray();
        }
        catch (Exception ex)
        {
            Console.WriteLine("[InkPlugin.Ai] 公式渲染异常：" + ex.Message);
            return null;
        }
    }
}
