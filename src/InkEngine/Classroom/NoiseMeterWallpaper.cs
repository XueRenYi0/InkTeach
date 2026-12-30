// [职责] 自习修仙纯矢量 GPU 壁纸：28 条高中励志语录、4 套离屏位图缓存背景、动态大时钟/名言前景与 4 钮穿透底栏
// [测试] --unittest NoiseMeter / --noisetest / --noiseshow
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using InkLocalization;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;
namespace InkEngine;
internal readonly struct NoiseWallpaperQuote
{
    public string Text { get; }
    public string Source { get; }
    public NoiseWallpaperTheme Theme { get; }
    public NoiseWallpaperQuote(string text, string source, NoiseWallpaperTheme theme)
    { Text = text; Source = source; Theme = theme; }
}
internal sealed class NoiseMeterWallpaper : IDisposable
{
    internal const int QuotesPerTheme = 7;
    private const double QuoteRotateMs = 120000.0;
    private const float DockWidthLogical = 312f, DockHeightLogical = 34f;
    private const float DockRightLogical = 24f, DockBottomLogical = 96f;
    private static readonly float[] DockWeights = { 0.31f, 0.255f, 0.21f, 0.225f };
    private static readonly string[] WeekNames = { "日", "一", "二", "三", "四", "五", "六" };
    private static readonly NoiseWallpaperQuote[] QuoteData =
    {
        // 数海星穹（高中数学）
        new("数缺形时少直观，形少数时难入微。", "华罗庚", NoiseWallpaperTheme.MathCosmos),
        new("在数学的天地里，重要的不是我们知道什么，而是我们怎么知道什么。", "毕达哥拉斯", NoiseWallpaperTheme.MathCosmos),
        new("数学是科学的女王，数论是数学的皇冠。", "高斯", NoiseWallpaperTheme.MathCosmos),
        new("循序而渐进，熟读而精思。", "朱熹", NoiseWallpaperTheme.MathCosmos),
        new("千淘万漉虽辛苦，吹尽狂沙始到金。", "刘禹锡", NoiseWallpaperTheme.MathCosmos),
        new("道阻且长，行则将至；行而不辍，未来可期。", "《荀子》化用", NoiseWallpaperTheme.MathCosmos),
        new("每解出一道难题，世界就向你敞开一扇新的窗。", "高中晚自习寄语", NoiseWallpaperTheme.MathCosmos),
        // 墨韵青绿（语文诗词）
        new("长风破浪会有时，直挂云帆济沧海。", "李白《行路难》", NoiseWallpaperTheme.PoetryInk),
        new("大鹏一日同风起，扶摇直上九万里。", "李白《上李邕》", NoiseWallpaperTheme.PoetryInk),
        new("博观而约取，厚积而薄发。", "苏轼《稼说送张琥》", NoiseWallpaperTheme.PoetryInk),
        new("千磨万击还坚劲，任尔东西南北风。", "郑燮《竹石》", NoiseWallpaperTheme.PoetryInk),
        new("不积跬步，无以至千里；不积小流，无以成江海。", "《荀子·劝学》", NoiseWallpaperTheme.PoetryInk),
        new("路漫漫其修远兮，吾将上下而求索。", "屈原《离骚》", NoiseWallpaperTheme.PoetryInk),
        new("落霞与孤鹜齐飞，秋水共长天一色。", "王勃《滕王阁序》", NoiseWallpaperTheme.PoetryInk),
        // 丹青修仙（静修书院）
        new("非淡泊无以明志，非宁静无以致远。", "诸葛亮《诫子书》", NoiseWallpaperTheme.XianxiaScroll),
        new("静以修身，俭以养德。", "诸葛亮《诫子书》", NoiseWallpaperTheme.XianxiaScroll),
        new("心静如水，气定神闲；厚积薄发，水到渠成。", "静修古训", NoiseWallpaperTheme.XianxiaScroll),
        new("星光不问赶路人，时光不负有心人。", "晚自习寄语", NoiseWallpaperTheme.XianxiaScroll),
        new("乾坤未定，你我皆是黑马。", "高考励志语", NoiseWallpaperTheme.XianxiaScroll),
        new("知止而后有定，定而后能静，静而后能安。", "《大学》", NoiseWallpaperTheme.XianxiaScroll),
        new("潜龙勿用，养晦待时；一朝功成，三花聚顶。", "书院静修录", NoiseWallpaperTheme.XianxiaScroll),
        // 墨黑极光（极简护眼）
        new("追风赶月莫停留，平芜尽处是春山。", "田锡", NoiseWallpaperTheme.MinimalAurora),
        new("所有看似不起波澜的日复一日，都会在某天让你看到坚持的意义。", "青春寄语", NoiseWallpaperTheme.MinimalAurora),
        new("愿你合上笔盖的那一刻，有侠客收剑入鞘的骄傲。", "高考寄语", NoiseWallpaperTheme.MinimalAurora),
        new("把此刻的安静，留给未来发光的自己。", "晚自习寄语", NoiseWallpaperTheme.MinimalAurora),
        new("少年不惧岁月长，彼方尚有荣光在。", "青春寄语", NoiseWallpaperTheme.MinimalAurora),
        new("缓慢而坚定地前进，比慌乱奔跑走得更远。", "治学格言", NoiseWallpaperTheme.MinimalAurora),
        new("保持热爱，奔赴下一场山海。", "高中寄语", NoiseWallpaperTheme.MinimalAurora),
    };
    private ID2D1DeviceContext _boundCtx;
    private ID2D1SolidColorBrush _brush;
    private readonly NoiseWallpaperVfx _vfx = new();
    private ID2D1Bitmap _bgSource, _bgTarget;
    private ID3D11Texture2D _bgTex;
    private int _bgW, _bgH, _bgTheme = -1, _quoteIndex;
    private bool _bgEco;
    private double _quoteBaseMs = double.NaN;
    private IntPtr _dockInputHwnd;
    private bool _dockInputShown;
    private RectF _dockInputRect = RectF.Empty;
    private readonly Dictionary<(int Px, bool Bold), IDWriteTextFormat> _formats = new();
    internal int QuoteIndex => _quoteIndex;
    internal bool HasCache => _bgSource != null;
    internal int CacheWidthForTest => _bgW;
    internal int CacheHeightForTest => _bgH;
    internal bool DockInputShownForTest => _dockInputShown;
    internal bool ReportCloseInputShownForTest => _vfx.ReportCloseShownForTest;
    internal static int QuoteCount => QuoteData.Length;
    internal static int ThemeCount => 4;
    internal static NoiseWallpaperQuote GetQuote(NoiseWallpaperTheme theme, int index)
        => QuoteData[((int)theme * QuotesPerTheme + index % QuotesPerTheme) % QuoteData.Length];
    internal static string ThemeKey(NoiseWallpaperTheme theme) => theme switch
    {
        NoiseWallpaperTheme.PoetryInk => "墨韵青绿", NoiseWallpaperTheme.XianxiaScroll => "丹青修仙",
        NoiseWallpaperTheme.MinimalAurora => "墨黑极光", _ => "数海星穹",
    };
    internal static string ThemeName(NoiseWallpaperTheme theme) => Loc.Tr(ThemeKey(theme));
    internal static NoiseWallpaperTheme EffectiveTheme(NoiseMeterConfig cfg)
        => cfg != null && cfg.IsMinimalMode && cfg.WallpaperTheme == NoiseWallpaperTheme.XianxiaScroll
            ? NoiseWallpaperTheme.MathCosmos : (cfg?.WallpaperTheme ?? NoiseWallpaperTheme.MathCosmos);
    internal static NoiseWallpaperTheme NextTheme(NoiseWallpaperTheme cur, bool minimalMode)
    {
        var next = (NoiseWallpaperTheme)(((int)cur + 1) % ThemeCount);
        if (minimalMode && next == NoiseWallpaperTheme.XianxiaScroll)
            next = (NoiseWallpaperTheme)(((int)next + 1) % ThemeCount);
        return next;
    }
    internal NoiseWallpaperQuote CurrentQuote(NoiseWallpaperTheme theme) => GetQuote(theme, _quoteIndex);
    internal void ResetQuote(int index = 0)
    { _quoteIndex = ((index % QuotesPerTheme) + QuotesPerTheme) % QuotesPerTheme; _quoteBaseMs = double.NaN; }
    internal void NextQuote(double nowMs)
    { _quoteIndex = (_quoteIndex + 1) % QuotesPerTheme; _quoteBaseMs = nowMs; }
    internal bool AdvanceQuote(double nowMs)
    {
        if (double.IsNaN(_quoteBaseMs)) { _quoteBaseMs = nowMs; return false; }
        if (nowMs - _quoteBaseMs < QuoteRotateMs) return false;
        _quoteBaseMs = nowMs; _quoteIndex = (_quoteIndex + 1) % QuotesPerTheme; return true;
    }
    // ------------------------------------------------------------------
    //  右下角 4 钮底栏布局与命中
    // ------------------------------------------------------------------
    internal static RectF DockRect(in RectF screen, float uiUnit)
    {
        float u = MathF.Max(uiUnit, 0.01f), maxX = screen.MaxX - DockRightLogical * u, top = screen.MaxY - DockBottomLogical * u;
        float w = DockWidthLogical * u, h = DockHeightLogical * u;
        return new RectF { MinX = maxX - w, MinY = top, MaxX = maxX, MaxY = top + h };
    }
    internal static RectF DockButtonRect(in RectF screen, float uiUnit, int index)
    {
        if (index < 0 || index >= 4) return RectF.Empty;
        float u = MathF.Max(uiUnit, 0.01f);
        RectF dock = DockRect(screen, u);
        float pad = 4f * u, gap = 3f * u, avail = (dock.MaxX - dock.MinX) - 2f * pad - 3f * gap, x = dock.MinX + pad;
        for (int i = 0; i < index; i++) x += avail * DockWeights[i] + gap;
        float w = avail * DockWeights[index];
        return new RectF { MinX = x, MinY = dock.MinY + 3f * u, MaxX = x + w, MaxY = dock.MaxY - 3f * u };
    }
    internal int HitTestDock(in RectF screen, float uiUnit, float x, float y)
    {
        for (int i = 0; i < 4; i++) if (DockButtonRect(screen, uiUnit, i).Contains(x, y)) return i;
        return -1;
    }
    private static string DockLabel(int index) => index switch
    { 0 => Loc.Tr("讲题免检"), 1 => Loc.Tr("换壁纸"), 2 => Loc.Tr("换一句"), _ => Loc.Tr("退出壁纸") };
    // ------------------------------------------------------------------
    //  离屏背景位图缓存（必须在 BeginDraw 之前调用）
    // ------------------------------------------------------------------
    internal void PrepareCache(ID2D1DeviceContext ctx, InkEngine engine, NoiseMeterLogic logic, int width, int height, bool eco = false)
    {
        if (ctx == null || logic == null || width <= 0 || height <= 0 || Gfx.Device == null) { ReleaseCache(); return; }
        var theme = EffectiveTheme(logic.Config);
        var (cw, ch) = NoisePowerPolicy.WallpaperCacheSize(width, height, eco);
        if (!EnsureBrush(ctx)) { ReleaseCache(); return; }
        if (_bgSource != null && _bgW == cw && _bgH == ch && _bgTheme == (int)theme && _bgEco == eco) return;
        ReleaseCache();
        var desc = new Texture2DDescription
        {
            Width = (uint)cw, Height = (uint)ch, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default,
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
            CPUAccessFlags = CpuAccessFlags.None, MiscFlags = ResourceOptionFlags.None,
        };
        _bgTex = Gfx.Device.CreateTexture2D(desc);
        var pf = new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied);
        using (var surface = _bgTex.QueryInterface<IDXGISurface>())
        {
            _bgTarget = ctx.CreateBitmapFromDxgiSurface(surface, new BitmapProperties1(pf, 96f, 96f, BitmapOptions.Target | BitmapOptions.CannotDraw));
            _bgSource = ctx.CreateBitmapFromDxgiSurface(surface, new BitmapProperties1(pf, 96f, 96f, BitmapOptions.None));
        }
        ctx.SetDpi(96f, 96f); ctx.Transform = Matrix3x2.Identity; ctx.PrimitiveBlend = PrimitiveBlend.SourceOver;
        ctx.AntialiasMode = AntialiasMode.PerPrimitive; ctx.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
        ctx.Target = _bgTarget; ctx.BeginDraw(); ctx.Clear(new Color4(0f, 0f, 0f, 1f));
        DrawBackground(ctx, _brush, theme, cw, ch);
        var hr = ctx.EndDraw(); ctx.Target = null;
        if (hr.Failure) { ReleaseCache(); return; }
        _bgW = cw; _bgH = ch; _bgTheme = (int)theme; _bgEco = eco;
    }
    internal void ReleaseCache()
    {
        _bgSource?.Dispose(); _bgTarget?.Dispose(); _bgTex?.Dispose();
        _bgSource = null; _bgTarget = null; _bgTex = null; _bgW = _bgH = 0; _bgTheme = -1; _bgEco = false;
    }
    private bool EnsureBrush(ID2D1DeviceContext ctx)
    {
        if (ctx == null) return false;
        if (_boundCtx == ctx && _brush != null) return true;
        if (_boundCtx != ctx) { ReleaseCache(); ReleaseDevice(); _boundCtx = ctx; }
        _brush = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f), null);
        return _brush != null;
    }
    private void ReleaseDevice()
    {
        foreach (var kv in _formats) kv.Value?.Dispose();
        _formats.Clear(); _brush?.Dispose(); _brush = null; _boundCtx = null;
    }
    public void Dispose()
    {
        ReleaseCache(); ReleaseDevice(); _vfx.Dispose(); HideDockInputWindow();
        if (_dockInputHwnd != IntPtr.Zero) { Native.DestroyWindow(_dockInputHwnd); _dockInputHwnd = IntPtr.Zero; }
    }
    // ------------------------------------------------------------------
    //  动态前景绘制
    // ------------------------------------------------------------------
    private IDWriteTextFormat Fmt(float px, bool bold)
    {
        int k = Math.Max(8, (int)MathF.Round(px)); var key = (Px: k, Bold: bold);
        if (_formats.TryGetValue(key, out var f)) return f;
        var dw = Gfx.WriteFactory; if (dw == null) return null;
        f = dw.CreateTextFormat(Loc.FontFamily, null, bold ? FontWeight.Bold : FontWeight.Normal,
            FontStyle.Normal, FontStretch.Normal, k, Loc.LocaleName);
        f.TextAlignment = TextAlignment.Center; f.ParagraphAlignment = ParagraphAlignment.Center;
        _formats[key] = f; return f;
    }
    private void TextInRect(ID2D1DeviceContext ctx, string text, in RectF r, float px, Color4 col, bool bold)
    {
        if (string.IsNullOrEmpty(text) || r.IsEmpty) return;
        var fmt = Fmt(px, bold); if (fmt == null) return;
        _brush.Color = col;
        ctx.DrawText(text, fmt, new Rect(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY), _brush);
    }
    private void FillRoundCtx(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c)
    {
        if (r.IsEmpty) return;
        float rad = MathF.Max(0f, MathF.Min(radius, MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY) * 0.5f));
        _brush.Color = c;
        ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), _brush);
    }
    private void StrokeRoundCtx(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c, float th)
    {
        if (r.IsEmpty) return;
        float rad = MathF.Max(0f, MathF.Min(radius, MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY) * 0.5f));
        _brush.Color = c;
        ctx.DrawRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), _brush, th);
    }
    internal void Render(ID2D1DeviceContext ctx, InkEngine engine, NoiseMeterLogic logic, int width, int height, DateTime now, bool eco = false)
    {
        if (ctx == null || logic == null || width <= 0 || height <= 0) return;
        if (_boundCtx != ctx || _brush == null) { if (!EnsureBrush(ctx)) return; }
        if (_bgSource == null) return;
        float fw = width, fh = height, u = MathF.Max(engine.UiUnit, 0.01f);
        var screen = new RectF { MinX = 0, MinY = 0, MaxX = fw, MaxY = fh };
        ctx.Transform = Matrix3x2.Identity;
        ctx.DrawBitmap(_bgSource, new RawRectF(0, 0, fw, fh), 1f, InterpolationMode.Linear, null, null);
        bool minimal = logic.Config.IsMinimalMode;
        float frontFade = (!minimal && logic.FinaleActive) ? Math.Clamp(1f - logic.FinaleTimeSec / 0.8f, 0f, 1f) : 1f;
        _vfx.RenderCompanion(ctx, logic, fw, fh, u, frontFade, eco);
        if (!minimal) _vfx.RenderTopBanner(ctx, logic, fw, fh, u, now);
        if (frontFade > 0.002f)
        {
            DrawClockBlock(ctx, logic, fw, fh, u, now, frontFade);
            if (!minimal && NoiseWallpaperVfx.IsReportCardShown(logic)) _vfx.RenderReportCard(ctx, logic, fw, fh, u);
            else
            {
                DrawQuoteBlock(ctx, logic, fw, fh, u, frontFade, out float quoteDivY);
                if (!minimal) _vfx.RenderPledgeLine(ctx, logic, fw, quoteDivY, u, frontFade);
            }
        }
        DrawDock(ctx, logic, screen, u);
    }
    private static Color4 Accent(NoiseWallpaperTheme theme) => theme switch
    {
        NoiseWallpaperTheme.PoetryInk => Hex(0x6EE7B7), NoiseWallpaperTheme.XianxiaScroll => Hex(0xF0B75A),
        NoiseWallpaperTheme.MinimalAurora => Hex(0x5EEAD4), _ => Hex(0xE2C070),
    };
    private void DrawClockBlock(ID2D1DeviceContext ctx, NoiseMeterLogic logic, float w, float h, float u, DateTime now, float fade)
    {
        if (fade <= 0.002f) return;
        var cfg = logic.Config; bool minimal = cfg.IsMinimalMode; Color4 accent = Accent(EffectiveTheme(cfg));
        bool sprint = !minimal && logic.FinalSprintActive && !logic.FinalSprintFailed;
        Color4 barCol = sprint ? Hex(0xFDE047) : accent;
        float clockPx = MathF.Max(44f, 104f * u), clockTop = MathF.Max(172f * u, h * 0.205f);
        var glowRect = new RectF { MinX = w * 0.5f - 360f * u, MinY = clockTop, MaxX = w * 0.5f + 360f * u, MaxY = clockTop + clockPx * 1.55f };
        string clock = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        TextInRect(ctx, clock, glowRect, clockPx + 2f * u, Fade(accent, 0.11f * fade), true);
        TextInRect(ctx, clock, glowRect, clockPx, Hex(0xF7F1E3, 0.95f * fade), true);
        float dateY = clockTop + 156f * u;
        string date = string.Format(CultureInfo.InvariantCulture, "{0}月{1}日 · 周{2}", now.Month, now.Day, WeekNames[(int)now.DayOfWeek]);
        var dateRect = new RectF { MinX = w * 0.5f - 420f * u, MinY = dateY, MaxX = w * 0.5f + 420f * u, MaxY = dateY + 30f * u };
        if (minimal)
        {
            string studyText = date + " · " + Loc.T("已自习 {0}", NoisePowerPolicy.FormatElapsed(logic.MinimalElapsedSec));
            TextInRect(ctx, studyText, dateRect, MathF.Max(10f, 15.5f * u), Hex(0xD9DEE8, 0.80f * fade), false);
            float divW = 72f * u, divY = dateY + 42f * u;
            _brush.Color = Fade(accent, 0.42f * fade);
            ctx.DrawLine(new Vector2(w * 0.5f - divW * 0.5f, divY), new Vector2(w * 0.5f + divW * 0.5f, divY), _brush, MathF.Max(1f, 1.8f * u));
            return;
        }
        string rem = logic.Phase == NoiseSessionPhase.Break ? Loc.T("课间 {0}", FormatTime(logic.ActiveRemainingSeconds))
            : Loc.T("距离下课 {0}", FormatTime(logic.RemainingSeconds));
        TextInRect(ctx, date + " · " + rem, dateRect, MathF.Max(10f, 15f * u), Hex(0xD9DEE8, 0.78f * fade), false);
        float barW = MathF.Min(w - 120f * u, 560f * u), barH = MathF.Max(2.5f, 3f * u), barY = dateY + 42f * u;
        var track = new RectF { MinX = (w - barW) * 0.5f, MinY = barY, MaxX = (w + barW) * 0.5f, MaxY = barY + barH };
        FillRoundCtx(ctx, track, barH * 0.5f, Hex(0xFFFFFF, 0.13f * fade));
        float prog = Math.Clamp(logic.TimeProgress, 0f, 1f);
        if (prog > 0.002f)
        {
            float fw2 = MathF.Max(barH, barW * prog);
            FillRoundCtx(ctx, new RectF { MinX = track.MinX - 2f * u, MinY = track.MinY - 2f * u, MaxX = track.MinX + fw2 + 2f * u, MaxY = track.MaxY + 2f * u }, barH * 1.5f, Fade(barCol, 0.16f * fade));
            FillRoundCtx(ctx, new RectF { MinX = track.MinX, MinY = track.MinY, MaxX = track.MinX + fw2, MaxY = track.MaxY }, barH * 0.5f, Fade(barCol, 0.92f * fade));
        }
    }
    private void DrawQuoteBlock(ID2D1DeviceContext ctx, NoiseMeterLogic logic, float w, float h, float u, float fade, out float divY)
    {
        divY = 0f;
        if (fade <= 0.002f) return;
        var quote = CurrentQuote(EffectiveTheme(logic.Config));
        float top = MathF.Max(h * 0.585f, 540f * u), quotePx = MathF.Max(14f, 22f * u), width = MathF.Max(300f * u, w - 160f * u);
        var box = new RectF { MinX = w * 0.5f - width * 0.5f, MinY = top, MaxX = w * 0.5f + width * 0.5f, MaxY = top + quotePx * 1.7f };
        var shadow = new RectF { MinX = box.MinX, MinY = box.MinY + 2f * u, MaxX = box.MaxX, MaxY = box.MaxY + 2f * u };
        TextInRect(ctx, quote.Text, shadow, quotePx, Hex(0x000000, 0.42f * fade), false);
        TextInRect(ctx, quote.Text, box, quotePx, Hex(0xFBF6EA, 0.94f * fade), false);
        divY = top + quotePx * 1.7f + 6f * u;
        float lineW = 46f * u;
        _brush.Color = Hex(0xE2C07A, 0.55f * fade);
        ctx.DrawLine(new Vector2(w * 0.5f - lineW * 0.5f, divY), new Vector2(w * 0.5f + lineW * 0.5f, divY), _brush, MathF.Max(1f, 1.6f * u));
        var srcRect = new RectF { MinX = w * 0.5f - 360f * u, MinY = divY + 8f * u, MaxX = w * 0.5f + 360f * u, MaxY = divY + 34f * u };
        TextInRect(ctx, "—— " + quote.Source, srcRect, MathF.Max(9f, 14f * u), Hex(0xE8D6AE, 0.72f * fade), false);
    }
    private void DrawDock(ID2D1DeviceContext ctx, NoiseMeterLogic logic, in RectF screen, float u)
    {
        RectF dock = DockRect(screen, u);
        FillRoundCtx(ctx, dock, 17f * u, Hex(0x0B1018, 0.74f));
        StrokeRoundCtx(ctx, dock, 17f * u, Hex(0xFFFFFF, 0.14f), MathF.Max(1f, u));
        bool lecture = logic.LectureActive;
        for (int i = 0; i < 4; i++)
        {
            RectF r = DockButtonRect(screen, u, i); bool active = i == 0 && lecture;
            FillRoundCtx(ctx, r, 14f * u, active ? Hex(0x6366F1, 0.86f) : Hex(0xFFFFFF, 0.055f));
            if (active) StrokeRoundCtx(ctx, r, 14f * u, Hex(0xA5B4FC, 0.75f), MathF.Max(1f, u));
            TextInRect(ctx, DockLabel(i), r, MathF.Max(8f, 11.5f * u), active ? Hex(0xFFFFFF, 0.98f) : Hex(0xE5E7EB, 0.78f), active);
        }
    }
    private static string FormatTime(float seconds)
    {
        int total = Math.Max(0, (int)MathF.Ceiling(seconds));
        return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", total / 60, total % 60);
    }
    // ------------------------------------------------------------------
    //  4 套纯矢量离屏背景
    // ------------------------------------------------------------------
    private static Color4 Hex(uint rgb, float a = 1f)
        => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    private static Color4 Fade(Color4 c, float a) => new(c.R, c.G, c.B, Math.Clamp(c.A * a, 0f, 1f));
    private static BrushProperties Bp(float opacity = 1f) => new() { Opacity = opacity, Transform = Matrix3x2.Identity };
    private static void FillRound(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c)
    {
        if (r.IsEmpty || ctx == null) return;
        float rad = MathF.Max(0f, MathF.Min(radius, MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY) * 0.5f));
        using var brush = ctx.CreateSolidColorBrush(c, null);
        ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), brush);
    }
    private static void StrokeRound(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c, float th)
    {
        if (r.IsEmpty || ctx == null) return;
        float rad = MathF.Max(0f, MathF.Min(radius, MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY) * 0.5f));
        using var brush = ctx.CreateSolidColorBrush(c, null);
        ctx.DrawRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), brush, th);
    }
    private static void FillVerticalGradient(ID2D1DeviceContext ctx, float w, float h, params (float T, Color4 C)[] stops)
    {
        var arr = new GradientStop[stops.Length];
        for (int i = 0; i < stops.Length; i++) arr[i] = new GradientStop(stops[i].T, stops[i].C);
        using var sc = ctx.CreateGradientStopCollection(arr, ExtendMode.Clamp);
        using var br = ctx.CreateLinearGradientBrush(new LinearGradientBrushProperties
        { StartPoint = Vector2.Zero, EndPoint = new Vector2(0f, h) }, Bp(), sc);
        ctx.FillRectangle(new RawRectF(0, 0, w, h), br);
    }
    private static void FillRadial(ID2D1DeviceContext ctx, Vector2 center, float rx, float ry, params (float T, Color4 C)[] stops)
    {
        if (rx <= 0f || ry <= 0f) return;
        var arr = new GradientStop[stops.Length];
        for (int i = 0; i < stops.Length; i++) arr[i] = new GradientStop(stops[i].T, stops[i].C);
        using var sc = ctx.CreateGradientStopCollection(arr, ExtendMode.Clamp);
        using var br = ctx.CreateRadialGradientBrush(new RadialGradientBrushProperties
        { Center = center, GradientOriginOffset = Vector2.Zero, RadiusX = rx, RadiusY = ry }, Bp(), sc);
        ctx.FillEllipse(new Ellipse(center, rx, ry), br);
    }
    private static void FillPolygon(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, Color4 col, Vector2[] pts)
    {
        if (pts == null || pts.Length < 3) return;
        solid.Color = col;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(pts[0], FigureBegin.Filled);
            for (int i = 1; i < pts.Length; i++) sink.AddLine(pts[i]);
            sink.EndFigure(FigureEnd.Closed); sink.Close();
        }
        ctx.FillGeometry(geo, solid);
    }
    private static void FillMountainLayer(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid,
        float w, float h, float baseYFrac, float amp, float seed, Color4 col)
    {
        float y0 = h * baseYFrac; solid.Color = col;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(0f, h), FigureBegin.Filled);
            sink.AddLine(new Vector2(0f, y0 + amp * 0.12f));
            float xPrev = 0f, yPrev = y0; const int segs = 4;
            for (int k = 0; k < segs; k++)
            {
                float xNext = w * (k + 1) / segs;
                float yNext = y0 - amp * (0.34f * MathF.Sin(seed + k * 1.7f) + 0.18f * MathF.Cos(seed * 1.9f + k * 1.3f));
                var c1 = new Vector2(xPrev + (xNext - xPrev) * 0.33f, yPrev + amp * (0.48f * MathF.Sin(seed * 0.7f + k * 2.1f) - 0.18f));
                var c2 = new Vector2(xPrev + (xNext - xPrev) * 0.67f, yNext - amp * (0.40f * MathF.Cos(seed * 1.1f + k * 1.6f)));
                sink.AddBezier(new BezierSegment(c1, c2, new Vector2(xNext, yNext)));
                xPrev = xNext; yPrev = yNext;
            }
            sink.AddLine(new Vector2(w, h)); sink.EndFigure(FigureEnd.Closed); sink.Close();
        }
        ctx.FillGeometry(geo, solid);
    }
    private static void FillAuroraRibbon(ID2D1DeviceContext ctx, float w, float h, float yStart, float yEnd, float thick, Color4 c0, Color4 c1)
    {
        float x0 = 0.04f * w, x1 = 0.96f * w;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(x0, yStart * h), FigureBegin.Filled);
            sink.AddBezier(new BezierSegment(new Vector2(0.34f * w, (yStart - 0.12f) * h),
                new Vector2(0.62f * w, (yEnd - 0.08f) * h), new Vector2(x1, yEnd * h)));
            sink.AddLine(new Vector2(x1, (yEnd + thick) * h));
            sink.AddBezier(new BezierSegment(new Vector2(0.62f * w, (yEnd + thick * 0.88f) * h),
                new Vector2(0.34f * w, (yStart + thick * 0.55f) * h), new Vector2(x0, (yStart + thick) * h)));
            sink.EndFigure(FigureEnd.Closed); sink.Close();
        }
        using var sc = ctx.CreateGradientStopCollection(new[]
        {
            new GradientStop(0f, Fade(c0, 0f)), new GradientStop(0.26f, Fade(c0, 0.18f)),
            new GradientStop(0.55f, Fade(c1, 0.14f)), new GradientStop(0.80f, Fade(c1, 0.10f)), new GradientStop(1f, Fade(c1, 0f)),
        }, ExtendMode.Clamp);
        using var br = ctx.CreateLinearGradientBrush(new LinearGradientBrushProperties
        { StartPoint = new Vector2(x0, yStart * h), EndPoint = new Vector2(x1, yEnd * h) }, Bp(), sc);
        ctx.FillGeometry(geo, br);
    }
    private static void DrawStars(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid,
        float w, float h, int count, uint seed, float maxYFrac, Color4 col, float sizeScale)
    {
        uint s = seed;
        for (int i = 0; i < count; i++)
        {
            s = s * 1664525u + 1013904223u; float x = (s >> 8) / 16777216f * w;
            s = s * 1664525u + 1013904223u; float y = (s >> 8) / 16777216f * h * maxYFrac;
            s = s * 1664525u + 1013904223u; float t = (s >> 8) / 16777216f;
            float r = (0.8f + 1.9f * t) * MathF.Max(0.6f, sizeScale);
            solid.Color = Fade(col, 0.22f + 0.55f * t * Math.Clamp(col.A, 0f, 1f));
            ctx.FillEllipse(new Ellipse(new Vector2(x, y), r, r), solid);
            if (t <= 0.78f) continue;
            solid.Color = Fade(col, 0.12f);
            ctx.FillEllipse(new Ellipse(new Vector2(x, y), r * 3.4f, r * 3.4f), solid);
        }
    }
    private static void DrawRawText(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, string text,
        in RectF r, float px, Color4 col, bool bold = false)
    {
        var dw = Gfx.WriteFactory; if (dw == null || string.IsNullOrEmpty(text)) return;
        using var fmt = dw.CreateTextFormat(Loc.FontFamily, null, bold ? FontWeight.Bold : FontWeight.Normal,
            FontStyle.Normal, FontStretch.Normal, MathF.Max(8f, px), Loc.LocaleName);
        fmt.TextAlignment = TextAlignment.Center; fmt.ParagraphAlignment = ParagraphAlignment.Center;
        solid.Color = col; ctx.DrawText(text, fmt, new Rect(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY), solid);
    }
    private static void DrawBackground(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, NoiseWallpaperTheme theme, float w, float h)
    {
        switch (theme)
        {
            case NoiseWallpaperTheme.PoetryInk: DrawPoetryInk(ctx, solid, w, h); break;
            case NoiseWallpaperTheme.XianxiaScroll: DrawXianxiaScroll(ctx, solid, w, h); break;
            case NoiseWallpaperTheme.MinimalAurora: DrawMinimalAurora(ctx, solid, w, h); break;
            default: DrawMathCosmos(ctx, solid, w, h); break;
        }
    }
    // ---------------- 数海星穹 ----------------
    private static void DrawMathCosmos(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float w, float h)
    {
        float u = MathF.Max(MathF.Min(w / 1920f, h / 1080f), 0.1f);
        FillVerticalGradient(ctx, w, h, (0f, Hex(0x091122)), (0.55f, Hex(0x122140)), (1f, Hex(0x060A14)));
        Color4 cyan = Hex(0x7DD3FC), gold = Hex(0xE8C97A);
        solid.Color = Fade(cyan, 0.045f);
        float step = 96f * u;
        for (float x = step; x < w; x += step) ctx.DrawLine(new Vector2(x, 0), new Vector2(x, h), solid, MathF.Max(1f, u * 0.8f));
        for (float y = step; y < h; y += step) ctx.DrawLine(new Vector2(0, y), new Vector2(w, y), solid, MathF.Max(1f, u * 0.8f));
        DrawSpiral(ctx, solid, new Vector2(w * 0.17f, h * 0.44f), 228f * u, gold, u);
        DrawHyperbola(ctx, solid, new Vector2(w * 0.17f, h * 0.44f), 250f * u, 120f * u, cyan, u);
        DrawSineAndCircle(ctx, solid, w, h, u, cyan, gold);
        DrawNormalCurve(ctx, solid, w * 0.5f, h * 0.885f, w * 0.36f, h * 0.085f, u, gold);
        DrawFormulaWatermarks(ctx, solid, w, h, u);
        DrawStars(ctx, solid, w, h, 55, 20261230u, 0.94f, Hex(0xD8E8FF), u);
    }
    private static void DrawSpiral(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, Vector2 c, float rMax, Color4 col, float u)
    {
        solid.Color = Fade(col, 0.26f); const int n = 72; Vector2 prev = default;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, ang = t * 4.4f * MathF.PI, r = rMax * (0.045f + 0.955f * t * t);
            var cur = new Vector2(c.X + MathF.Cos(ang) * r, c.Y + MathF.Sin(ang) * r * 0.82f);
            if (i > 0) ctx.DrawLine(prev, cur, solid, MathF.Max(1f, 1.7f * u));
            prev = cur;
        }
        solid.Color = Fade(col, 0.34f); ctx.FillEllipse(new Ellipse(c, 3.2f * u, 3.2f * u), solid);
    }
    private static void DrawHyperbola(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, Vector2 c, float a, float b, Color4 col, float u)
    {
        solid.Color = Fade(col, 0.10f);
        ctx.DrawLine(new Vector2(c.X - a * 1.2f, c.Y - b * 1.2f), new Vector2(c.X + a * 1.2f, c.Y + b * 1.2f), solid, MathF.Max(1f, u));
        ctx.DrawLine(new Vector2(c.X - a * 1.2f, c.Y + b * 1.2f), new Vector2(c.X + a * 1.2f, c.Y - b * 1.2f), solid, MathF.Max(1f, u));
        solid.Color = Fade(col, 0.22f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 prev = default;
            for (int i = 0; i <= 28; i++)
            {
                float t = -1.5f + 3.0f * i / 28f, ch = (MathF.Exp(t) + MathF.Exp(-t)) * 0.5f, sh = (MathF.Exp(t) - MathF.Exp(-t)) * 0.5f;
                var cur = new Vector2(c.X + side * a * 0.58f * ch, c.Y + b * 0.52f * sh);
                if (i > 0) ctx.DrawLine(prev, cur, solid, MathF.Max(1f, 1.5f * u));
                prev = cur;
            }
        }
    }
    private static void DrawSineAndCircle(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float w, float h, float u, Color4 cyan, Color4 gold)
    {
        float cx = w * 0.755f, cy = h * 0.43f, r = 68f * u;
        solid.Color = Fade(cyan, 0.24f); ctx.DrawEllipse(new Ellipse(new Vector2(cx, cy), r, r), solid, MathF.Max(1f, 1.6f * u));
        solid.Color = Fade(cyan, 0.13f);
        ctx.DrawLine(new Vector2(cx - r * 1.45f, cy), new Vector2(cx + r * 1.45f, cy), solid, MathF.Max(1f, u));
        ctx.DrawLine(new Vector2(cx, cy - r * 1.45f), new Vector2(cx, cy + r * 1.45f), solid, MathF.Max(1f, u));
        solid.Color = Fade(gold, 0.30f);
        ctx.DrawLine(new Vector2(cx, cy), new Vector2(cx + r * 0.82f, cy - r * 0.57f), solid, MathF.Max(1f, 1.5f * u));
        ctx.DrawLine(new Vector2(cx, cy), new Vector2(cx + r * 0.82f, cy), solid, MathF.Max(1f, 1.2f * u));
        float sx = cx + r * 1.45f, sw = w * 0.185f; solid.Color = Fade(gold, 0.30f); Vector2 prev = default;
        for (int i = 0; i <= 64; i++)
        {
            float t = i / 64f; var cur = new Vector2(sx + t * sw, cy - MathF.Sin(t * 4f * MathF.PI) * r * 0.86f);
            if (i > 0) ctx.DrawLine(prev, cur, solid, MathF.Max(1f, 1.8f * u));
            prev = cur;
        }
    }
    private static void DrawNormalCurve(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float cx, float baseY, float width, float amp, float u, Color4 col)
    {
        const int n = 56; var pts = new Vector2[n + 2];
        pts[0] = new Vector2(cx - width * 0.5f, baseY);
        for (int i = 0; i <= n; i++)
        {
            float t = -3f + 6f * i / n;
            pts[i + 1] = new Vector2(cx + width * 0.5f * (i / (float)n), baseY - amp * MathF.Exp(-0.5f * t * t));
        }
        pts[n + 1] = new Vector2(cx + width * 0.5f, baseY);
        FillPolygon(ctx, solid, Fade(col, 0.14f), pts);
        solid.Color = Fade(col, 0.30f);
        for (int i = 1; i <= n; i++) ctx.DrawLine(pts[i], pts[i + 1], solid, MathF.Max(1f, 1.8f * u));
        solid.Color = Fade(col, 0.16f);
        ctx.DrawLine(new Vector2(cx - width * 0.55f, baseY), new Vector2(cx + width * 0.55f, baseY), solid, MathF.Max(1f, u));
    }
    private static void DrawFormulaWatermarks(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float w, float h, float u)
    {
        (string Text, float X, float Y, float Fx)[] items =
        {
            ("e^(iπ) + 1 = 0", 0.055f, 0.13f, 0.26f), ("sin²θ + cos²θ = 1", 0.70f, 0.10f, 0.26f),
            ("x²/a² + y²/b² = 1", 0.045f, 0.70f, 0.26f), ("lim(1+1/n)^n = e", 0.685f, 0.815f, 0.27f),
            ("S = ½ab·sinC", 0.405f, 0.80f, 0.20f),
        };
        Color4 col = Hex(0xBFE3FF, 0.18f); float px = MathF.Max(12f, 24f * u);
        foreach (var it in items)
        {
            var r = new RectF { MinX = w * it.X, MinY = h * it.Y, MaxX = w * (it.X + it.Fx), MaxY = h * it.Y + px * 1.9f };
            DrawRawText(ctx, solid, it.Text, r, px, col);
        }
    }
    // ---------------- 墨韵青绿 ----------------
    private static void DrawPoetryInk(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float w, float h)
    {
        float u = MathF.Max(MathF.Min(w / 1920f, h / 1080f), 0.1f);
        FillVerticalGradient(ctx, w, h, (0f, Hex(0x0A191C)), (0.55f, Hex(0x143034)), (1f, Hex(0x071113)));
        var moon = new Vector2(w * 0.18f, h * 0.205f); float mr = 96f * u;
        FillRadial(ctx, moon, mr * 2.8f, mr * 2.8f, (0f, Hex(0xCFE8E4, 0.20f)), (0.42f, Hex(0xBFE0DD, 0.08f)), (1f, Hex(0xBFE0DD, 0f)));
        FillRadial(ctx, moon, mr, mr, (0f, Hex(0xF2FBF8, 0.96f)), (0.62f, Hex(0xD8EFEA, 0.88f)), (0.90f, Hex(0xB6DAD4, 0.62f)), (1f, Hex(0xB6DAD4, 0f)));
        FillMountainLayer(ctx, solid, w, h, 0.615f, 150f * u, 1.1f, Hex(0x1E5054, 0.72f));
        DrawMistBand(ctx, w, h, 0.635f, 88f * u, Hex(0xB7E4DD));
        FillMountainLayer(ctx, solid, w, h, 0.705f, 182f * u, 2.5f, Hex(0x153C40, 0.88f));
        DrawMistBand(ctx, w, h, 0.735f, 96f * u, Hex(0xA9DEDA));
        FillMountainLayer(ctx, solid, w, h, 0.805f, 214f * u, 3.8f, Hex(0x0B2225, 0.97f));
        DrawBamboo(ctx, solid, w, h, u);
        DrawSeal(ctx, solid, w * 0.735f, h * 0.265f, 46f * u, u);
    }
    private static void DrawMistBand(ID2D1DeviceContext ctx, float w, float h, float yFrac, float bandH, Color4 col)
    {
        float y = h * yFrac;
        FillRadial(ctx, new Vector2(w * 0.32f, y), w * 0.34f, bandH, (0f, Fade(col, 0.17f)), (0.5f, Fade(col, 0.07f)), (1f, Fade(col, 0f)));
        FillRadial(ctx, new Vector2(w * 0.70f, y + bandH * 0.14f), w * 0.30f, bandH * 0.9f, (0f, Fade(col, 0.14f)), (0.55f, Fade(col, 0.05f)), (1f, Fade(col, 0f)));
    }
    private static void FillLeaf(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, Vector2 c, float angle, float len, float wid, Color4 col)
    {
        var saved = ctx.Transform;
        ctx.Transform = Matrix3x2.CreateRotation(angle) * Matrix3x2.CreateTranslation(c) * saved;
        solid.Color = col; ctx.FillEllipse(new Ellipse(new Vector2(len * 0.5f, 0f), len * 0.5f, wid * 0.5f), solid);
        ctx.Transform = saved;
    }
    private static void DrawBamboo(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float w, float h, float u)
    {
        Color4 stalk = Hex(0x041517, 0.56f), leaf = Hex(0x041517, 0.50f);
        float[] xs = { 0.84f, 0.885f, 0.925f }, tops = { 0.29f, 0.35f, 0.26f };
        for (int k = 0; k < xs.Length; k++)
        {
            float x = w * xs[k], top = h * tops[k], bot = h * 0.99f, lean = (k - 1) * 14f * u;
            solid.Color = stalk;
            ctx.DrawLine(new Vector2(x, top), new Vector2(x + lean, bot), solid, MathF.Max(2f, 6f * u));
            solid.Color = Hex(0x12302E, 0.36f);
            for (int n = 0; n < 6; n++)
            {
                float t = (n + 1) / 7f, y = top + (bot - top) * t, nx = x + lean * t;
                ctx.DrawLine(new Vector2(nx - 4f * u, y), new Vector2(nx + 4f * u, y), solid, MathF.Max(1f, 1.4f * u));
                if (n % 2 != 0) continue;
                float dir = ((k + n) % 2 == 0) ? 1f : -1f;
                FillLeaf(ctx, solid, new Vector2(nx, y), dir * (0.45f + 0.18f * (n % 3)), 42f * u, 8f * u, leaf);
                FillLeaf(ctx, solid, new Vector2(nx, y), dir * (0.90f + 0.12f * (k % 2)), 34f * u, 7f * u, leaf);
            }
        }
    }
    private static void DrawSeal(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float x, float y, float size, float u)
    {
        var r = new RectF { MinX = x, MinY = y, MaxX = x + size, MaxY = y + size };
        FillRound(ctx, r, 5f * u, Hex(0xC8553D, 0.12f)); StrokeRound(ctx, r, 5f * u, Hex(0xE07A5F, 0.48f), MathF.Max(1f, 1.8f * u));
        var inner = new RectF { MinX = r.MinX + 4f * u, MinY = r.MinY + 4f * u, MaxX = r.MaxX - 4f * u, MaxY = r.MaxY - 4f * u };
        StrokeRound(ctx, inner, 3f * u, Hex(0xE07A5F, 0.26f), MathF.Max(1f, u));
        DrawRawText(ctx, solid, "墨", r, size * 0.60f, Hex(0xF6C9B8, 0.55f), true);
    }
    // ---------------- 丹青修仙 ----------------
    private static void DrawXianxiaScroll(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float w, float h)
    {
        float u = MathF.Max(MathF.Min(w / 1920f, h / 1080f), 0.1f);
        FillVerticalGradient(ctx, w, h, (0f, Hex(0x0B0A18)), (0.52f, Hex(0x1A142D)), (1f, Hex(0x07060F)));
        Color4 gold = Hex(0xF0C878);
        FillRadial(ctx, new Vector2(w * 0.5f, h * 1.02f), w * 0.60f, h * 0.34f,
            (0f, Hex(0xF2B75A, 0.30f)), (0.45f, Hex(0xD98B3A, 0.12f)), (1f, Hex(0xD98B3A, 0f)));
        DrawDaoRings(ctx, solid, new Vector2(w * 0.5f, h * 0.47f), 292f * u, gold, u);
        FillMountainLayer(ctx, solid, w, h, 0.80f, 148f * u, 0.8f, Hex(0x1B1832, 0.94f));
        FillMountainLayer(ctx, solid, w, h, 0.875f, 116f * u, 2.2f, Hex(0x100E1E, 0.98f));
        DrawAcademy(ctx, solid, w * 0.165f, h * 0.855f, 248f * u, u);
        DrawFlowingGoldClouds(ctx, solid, w, h, u, gold);
        DrawFireflies(ctx, solid, w, h, u, gold);
    }
    private static void DrawDaoRings(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, Vector2 c, float r, Color4 col, float u)
    {
        solid.Color = Fade(col, 0.11f);
        ctx.DrawEllipse(new Ellipse(c, r, r), solid, MathF.Max(1f, 1.5f * u));
        ctx.DrawEllipse(new Ellipse(c, r * 0.86f, r * 0.86f), solid, MathF.Max(1f, 1.2f * u));
        ctx.DrawEllipse(new Ellipse(c, r * 0.52f, r * 0.52f), solid, MathF.Max(1f, u));
        solid.Color = Fade(col, 0.08f);
        for (int i = 0; i < 12; i++)
        {
            float a = i * MathF.PI / 6f; var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            ctx.DrawLine(new Vector2(c.X + dir.X * r * 0.52f, c.Y + dir.Y * r * 0.52f),
                new Vector2(c.X + dir.X * r * 1.10f, c.Y + dir.Y * r * 1.10f), solid, MathF.Max(1f, u));
        }
        solid.Color = Fade(col, 0.24f);
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.PI / 4f + 0.2f;
            ctx.FillEllipse(new Ellipse(new Vector2(c.X + MathF.Cos(a) * r * 0.86f, c.Y + MathF.Sin(a) * r * 0.86f), 2.4f * u, 2.4f * u), solid);
        }
    }
    private static void FillRoof(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float cx, float eaveY, float width, float rise)
    {
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(cx - width * 0.5f, eaveY), FigureBegin.Filled);
            sink.AddBezier(new BezierSegment(new Vector2(cx - width * 0.27f, eaveY - rise * 0.22f),
                new Vector2(cx - width * 0.15f, eaveY - rise * 0.92f), new Vector2(cx, eaveY - rise)));
            sink.AddBezier(new BezierSegment(new Vector2(cx + width * 0.15f, eaveY - rise * 0.92f),
                new Vector2(cx + width * 0.27f, eaveY - rise * 0.22f), new Vector2(cx + width * 0.5f, eaveY)));
            sink.AddBezier(new BezierSegment(new Vector2(cx + width * 0.24f, eaveY + rise * 0.20f),
                new Vector2(cx - width * 0.24f, eaveY + rise * 0.20f), new Vector2(cx - width * 0.5f, eaveY)));
            sink.EndFigure(FigureEnd.Closed); sink.Close();
        }
        ctx.FillGeometry(geo, solid);
    }
    private static void DrawAcademy(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float cx, float baseY, float s, float u)
    {
        solid.Color = Hex(0x090812, 0.98f);
        ctx.FillRectangle(new RawRectF(cx - s * 0.64f, baseY - s * 0.07f, cx + s * 0.64f, baseY), solid);
        ctx.FillRectangle(new RawRectF(cx - s * 0.46f, baseY - s * 0.33f, cx + s * 0.46f, baseY - s * 0.065f), solid);
        FillRoof(ctx, solid, cx, baseY - s * 0.33f, s * 1.08f, s * 0.23f);
        ctx.FillRectangle(new RawRectF(cx - s * 0.27f, baseY - s * 0.56f, cx + s * 0.27f, baseY - s * 0.46f), solid);
        FillRoof(ctx, solid, cx, baseY - s * 0.56f, s * 0.72f, s * 0.17f);
        solid.Color = Hex(0xF0C97A, 0.20f);
        for (int i = -2; i <= 2; i++)
            ctx.DrawLine(new Vector2(cx + i * s * 0.19f, baseY - s * 0.32f), new Vector2(cx + i * s * 0.19f, baseY - s * 0.10f), solid, MathF.Max(1f, s * 0.014f));
    }
    private static void DrawFlowingGoldClouds(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float w, float h, float u, Color4 gold)
    {
        for (int k = 0; k < 3; k++)
        {
            float baseY = h * (0.60f + k * 0.085f), amp = (16f + k * 5f) * u, phase = 0.55f + k * 1.35f;
            solid.Color = Fade(gold, 0.10f + k * 0.03f); Vector2 prev = default;
            for (int i = 0; i <= 84; i++)
            {
                float t = i / 84f;
                var cur = new Vector2(w * (0.04f + 0.92f * t), baseY - amp * MathF.Sin(t * 8.6f + phase) - amp * 0.42f * MathF.Sin(t * 19f + phase * 1.7f));
                if (i > 0) ctx.DrawLine(prev, cur, solid, MathF.Max(1f, 1.5f * u));
                prev = cur;
            }
        }
    }
    private static void DrawFireflies(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float w, float h, float u, Color4 gold)
    {
        uint s = 0x5EEDC0DEu;
        for (int i = 0; i < 44; i++)
        {
            s = s * 1664525u + 1013904223u; float x = (s >> 8) / 16777216f * w;
            s = s * 1664525u + 1013904223u; float y = h * (0.42f + 0.56f * ((s >> 8) / 16777216f));
            s = s * 1664525u + 1013904223u; float t = (s >> 8) / 16777216f, r = (1.2f + 2.2f * t) * u;
            solid.Color = Fade(gold, 0.20f + 0.48f * t); ctx.FillEllipse(new Ellipse(new Vector2(x, y), r, r), solid);
            solid.Color = Fade(gold, 0.08f + 0.08f * t); ctx.FillEllipse(new Ellipse(new Vector2(x, y), r * 3.2f, r * 3.2f), solid);
        }
    }
    // ---------------- 墨黑极光 ----------------
    private static void DrawMinimalAurora(ID2D1DeviceContext ctx, ID2D1SolidColorBrush solid, float w, float h)
    {
        float u = MathF.Max(MathF.Min(w / 1920f, h / 1080f), 0.1f);
        FillVerticalGradient(ctx, w, h, (0f, Hex(0x090D12)), (0.55f, Hex(0x0A1117)), (1f, Hex(0x090D12)));
        FillAuroraRibbon(ctx, w, h, 0.12f, 0.36f, 0.15f, Hex(0x34D399), Hex(0x38BDF8));
        FillAuroraRibbon(ctx, w, h, 0.44f, 0.68f, 0.13f, Hex(0x818CF8), Hex(0xA78BFA));
        DrawStars(ctx, solid, w, h, 62, 90210u, 0.88f, Hex(0xD8E4FF), u * 0.85f);
    }
    // ------------------------------------------------------------------
    //  穿透态底栏接输入小窗（WS_EX_NOACTIVATE）
    // ------------------------------------------------------------------
    internal bool HitTestReportClose(in RectF screen, float uiUnit, NoiseMeterLogic logic, float x, float y)
        => NoiseWallpaperVfx.IsReportCardShown(logic) && NoiseWallpaperVfx.ReportCloseScreenRect(screen, uiUnit).Contains(x, y);
    internal void SyncReportCloseWindow(InkEngine engine, in RectF screen, float uiUnit, NoiseMeterLogic logic, bool wallpaperVisible)
    {
        bool needed = wallpaperVisible && NoiseWallpaperVfx.IsReportCardShown(logic);
        RectF rect = needed ? NoiseWallpaperVfx.ReportCloseScreenRect(screen, uiUnit) : RectF.Empty;
        _vfx.SyncReportCloseWindow(engine, rect, needed);
    }
    internal void HideReportCloseWindow() => _vfx.HideReportCloseWindow();
    internal bool IsInputWindow(IntPtr h) => h != IntPtr.Zero && (h == _dockInputHwnd || _vfx.IsInputWindow(h));
    internal void SyncDockInputWindow(InkEngine engine, in RectF box, bool needed)
    {
        if (!needed || box.IsEmpty) { HideDockInputWindow(); return; }
        if (_dockInputHwnd == IntPtr.Zero) EnsureDockWindow(engine);
        if (_dockInputHwnd == IntPtr.Zero) return;
        if (_dockInputShown && SameRect(_dockInputRect, box)) return;
        Native.SetWindowPos(_dockInputHwnd, Native.HWND_TOPMOST,
            (int)MathF.Floor(box.MinX), (int)MathF.Floor(box.MinY),
            Math.Max(1, (int)MathF.Ceiling(box.MaxX - box.MinX)), Math.Max(1, (int)MathF.Ceiling(box.MaxY - box.MinY)),
            Native.SWP_NOACTIVATE | (_dockInputShown ? 0 : Native.SWP_SHOWWINDOW));
        _dockInputRect = box; _dockInputShown = true;
    }
    private void EnsureDockWindow(InkEngine engine)
    {
        if (_dockInputHwnd != IntPtr.Zero || engine == null) return;
        long exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED;
        _dockInputHwnd = Native.CreateWindowEx(exStyle, engine._className, "InkTeachNoiseDockInput", 0x80000000L, 0, 0, 1, 1,
            IntPtr.Zero, IntPtr.Zero, engine._hInstance, IntPtr.Zero);
        if (_dockInputHwnd == IntPtr.Zero)
        {
            Console.WriteLine("分贝仪壁纸底栏接输入小窗创建失败: " + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
            return;
        }
        Native.SetLayeredWindowAttributes(_dockInputHwnd, 0, 1, Native.LWA_ALPHA);
        Native.DisableSystemPressAndHold(_dockInputHwnd);
    }
    internal void HideDockInputWindow()
    {
        if (_dockInputHwnd != IntPtr.Zero && _dockInputShown) Native.ShowWindow(_dockInputHwnd, Native.SW_HIDE);
        _dockInputShown = false; _dockInputRect = RectF.Empty; _vfx.HideReportCloseWindow();
    }
    internal void ReassertTopmost(bool forcePromote = false)
    {
        if (_dockInputShown && _dockInputHwnd != IntPtr.Zero)
        {
            if (forcePromote)
                Native.SetWindowPos(_dockInputHwnd, Native.HWND_NOTOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            Native.SetWindowPos(_dockInputHwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }
        _vfx.ReassertTopmost(forcePromote);
    }
    private static bool SameRect(in RectF a, in RectF b)
        => a.MinX == b.MinX && a.MinY == b.MinY && a.MaxX == b.MaxX && a.MaxY == b.MaxY;
}
