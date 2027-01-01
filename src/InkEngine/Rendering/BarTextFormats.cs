// [职责] 浮动条上的数字字体：按条的大小出字号，格子放不下就自动收一号——字永远不许伸出边框。
// [入口] Overlay.PptBar.cs / Overlay.Readout.cs 画翻页条、放大条、侧边翻页条时取。
// [测试] --unittest BarText

using InkLocalization;
using Vortice.DirectWrite;

namespace InkEngine;

/// <summary>
/// 2027-01-01 学校反馈："缩放时图标文字与边框必须契合"。
/// 以前字号有 11 像素的下限：条缩到八成时格子小了、字没小，"100%"就顶出边框；页数上三位数时侧边条也会顶出去。
/// 一帧里几个条大小各不相同，所以按字号缓存，不再是每种文字只留一份。
/// </summary>
internal sealed class BarTextFormats : System.IDisposable
{
    private const int Keep = 24;
    private readonly System.Collections.Generic.Dictionary<int, IDWriteTextFormat> _byQuarterPx = new();

    /// <summary>想要 <paramref name="px"/> 这么大、但宽度只有 <paramref name="maxW"/>：量一下，放不下就按比例收。</summary>
    public IDWriteTextFormat Fit(string text, float px, float maxW, System.Func<string, IDWriteTextFormat, float> measure)
    {
        var fmt = At(px);
        return At(FitPx(px, measure(text, fmt), maxW));
    }

    /// <summary>收字号的算术（单测直接验）：放得下原样，放不下按比例收，再小也留 5 像素。</summary>
    public static float FitPx(float px, float width, float maxW)
        => width <= maxW || width <= 0f ? px : System.MathF.Max(5f, System.MathF.Floor(px * maxW / width * 4f) / 4f);

    private IDWriteTextFormat At(float px)
    {
        int key = System.Math.Max(20, (int)System.MathF.Round(px * 4f));
        if (_byQuarterPx.TryGetValue(key, out var hit)) return hit;
        if (_byQuarterPx.Count >= Keep) Dispose();         // 拖着改大小会一路换字号：攒多了整批扔掉
        var f = Gfx.WriteFactory.CreateTextFormat(Loc.FontFamily, null,
            FontWeight.SemiBold, FontStyle.Normal, FontStretch.Normal, key / 4f, Loc.LocaleName);
        f.TextAlignment = TextAlignment.Center;
        f.ParagraphAlignment = ParagraphAlignment.Center;
        f.WordWrapping = WordWrapping.NoWrap;
        return _byQuarterPx[key] = f;
    }

    public void Dispose()
    {
        foreach (var f in _byQuarterPx.Values) f.Dispose();
        _byQuarterPx.Clear();
    }
}
