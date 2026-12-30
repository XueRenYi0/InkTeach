// [职责] 自习修仙 V5 壁纸动态伴生特效（四主题星象/流萤/灵尘/极光）、顶部状态集群胶囊、破境约定、课间 90 点分贝心电图战报卡与穿透态关闭键接输入小窗
// [测试] --unittest NoiseMeter / --noisetest / --noiseshow
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using InkLocalization;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
namespace InkEngine;
internal sealed class NoiseWallpaperVfx : IDisposable
{
    private static readonly (float X, float Y)[] LeftWing =
    {
        (0.060f, 0.32f), (0.100f, 0.20f), (0.160f, 0.26f), (0.220f, 0.18f),
        (0.240f, 0.36f), (0.160f, 0.45f), (0.080f, 0.56f),
    };
    private static readonly (float X, float Y)[] RightWing =
    {
        (0.940f, 0.32f), (0.900f, 0.20f), (0.840f, 0.26f), (0.780f, 0.18f),
        (0.760f, 0.36f), (0.840f, 0.45f), (0.920f, 0.56f),
    };
    private ID2D1DeviceContext _boundCtx;
    private ID2D1SolidColorBrush _brush;
    private const int MaxGlowBrushes = 12;
    private readonly Dictionary<(uint C0, uint C1), ID2D1RadialGradientBrush> _glowBrushes = new();
    private readonly Dictionary<(int Px, bool Bold), IDWriteTextFormat> _formats = new();
    private readonly Dictionary<(string Text, int Px, bool Bold), float> _widths = new();
    private IntPtr _reportCloseHwnd;
    private bool _reportCloseShown;
    private RectF _reportCloseRect = RectF.Empty;
    public void Dispose()
    {
        ReleaseDevice(); HideReportCloseWindow();
        if (_reportCloseHwnd != IntPtr.Zero) { Native.DestroyWindow(_reportCloseHwnd); _reportCloseHwnd = IntPtr.Zero; }
    }
    private bool EnsureCtx(ID2D1DeviceContext ctx)
    {
        if (ctx == null) return false;
        if (ReferenceEquals(_boundCtx, ctx) && _brush != null) return true;
        ReleaseDevice(); _boundCtx = ctx; _brush = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f), null);
        return _brush != null;
    }
    private void ReleaseDevice()
    {
        foreach (var kv in _formats) kv.Value?.Dispose();
        _formats.Clear(); _widths.Clear(); _brush?.Dispose(); _brush = null; _boundCtx = null;
        foreach (var kv in _glowBrushes) kv.Value?.Dispose();
        _glowBrushes.Clear();
    }
    private IDWriteTextFormat Fmt(float px, bool bold)
    {
        int k = Math.Max(8, (int)MathF.Round(px)); var key = (Px: k, Bold: bold);
        if (_formats.TryGetValue(key, out var f)) return f;
        var dw = Gfx.WriteFactory; if (dw == null) return null;
        f = dw.CreateTextFormat(Loc.FontFamily, null, bold ? FontWeight.Bold : FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, k, Loc.LocaleName);
        _formats[key] = f; return f;
    }
    private float Measure(string s, float px, bool bold)
    {
        if (string.IsNullOrEmpty(s)) return 0f;
        var key = (s, Math.Max(8, (int)MathF.Round(px)), bold);
        if (_widths.TryGetValue(key, out float w)) return w;
        w = 0f;
        if (Gfx.WriteFactory != null)
        {
            try { using var layout = Gfx.WriteFactory.CreateTextLayout(s, Fmt(px, bold), 4096f, 1024f); w = layout.Metrics.Width; }
            catch (Exception) { /* 有意忽略：量宽失败退回字宽估算（ADR-005 D5） */ }
        }
        if (w <= 0f) w = s.Length * px * (bold ? 0.58f : 0.56f);
        _widths[key] = w; return w;
    }
    private float FitPx(string text, bool bold, float desired, float maxW)
    {
        if (string.IsNullOrEmpty(text) || maxW <= 1f) return desired;
        float w = Measure(text, desired, bold);
        return w <= maxW || w <= 0f ? desired : MathF.Max(6f, desired * maxW / w);
    }
    private void Text(ID2D1DeviceContext ctx, string source, in RectF r, float px, Color4 col, bool bold = false,
        TextAlignment align = TextAlignment.Leading)
    { if (!string.IsNullOrEmpty(source)) TextRaw(ctx, Loc.Tr(source), r, px, col, bold, align); }
    private void TextRaw(ID2D1DeviceContext ctx, string s, in RectF r, float px, Color4 col, bool bold = false, TextAlignment align = TextAlignment.Leading)
    {
        if (string.IsNullOrEmpty(s) || r.IsEmpty) return;
        var fmt = Fmt(px, bold); if (fmt == null) return;
        fmt.TextAlignment = align; fmt.ParagraphAlignment = ParagraphAlignment.Center; _brush.Color = col;
        ctx.DrawText(s, fmt, new Rect(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY), _brush);
    }
    private float Rad(in RectF r, float radius) => MathF.Max(0f, MathF.Min(radius, MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY) * 0.5f));
    private void FillRound(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c)
    {
        if (r.IsEmpty) return; float rad = Rad(r, radius); _brush.Color = c;
        ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), _brush);
    }
    private void StrokeRound(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c, float th)
    {
        if (r.IsEmpty) return; float rad = Rad(r, radius); _brush.Color = c;
        ctx.DrawRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), _brush, th);
    }
    private static RectF Make(float x, float y, float w, float h) => new() { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    private static RectF Inset(in RectF r, float d) => new() { MinX = r.MinX + d, MinY = r.MinY + d, MaxX = r.MaxX - d, MaxY = r.MaxY - d };
    private static Color4 Hex(uint rgb, float a = 1f) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    private static Color4 Alpha(Color4 c, float a) => new(c.R, c.G, c.B, Math.Clamp(a, 0f, 1f));
    private static Color4 Lerp(Color4 a, Color4 b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Color4(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
    }
    private static BrushProperties Bp(float opacity = 1f) => new() { Opacity = opacity, Transform = Matrix3x2.Identity };
    private static float Frac(float v) => v - MathF.Floor(v);
    private static float Hash(int i, int salt = 0) => Frac(MathF.Abs(MathF.Sin((i + 1) * 12.9898f + salt * 7.233f) * 43758.5453f));
    private static uint PackRgb(Color4 c)
        => ((uint)Math.Clamp((int)MathF.Round(Math.Clamp(c.R, 0f, 1f) * 255f), 0, 255) << 16)
         | ((uint)Math.Clamp((int)MathF.Round(Math.Clamp(c.G, 0f, 1f) * 255f), 0, 255) << 8)
         | (uint)Math.Clamp((int)MathF.Round(Math.Clamp(c.B, 0f, 1f) * 255f), 0, 255);
    private ID2D1RadialGradientBrush EnsureGlowBrush(ID2D1DeviceContext ctx, Color4 c0, Color4 c1)
    {
        var key = (PackRgb(c0), PackRgb(c1));
        if (_glowBrushes.TryGetValue(key, out var cached)) return cached;
        if (_glowBrushes.Count >= MaxGlowBrushes)
        {
            foreach (var kv in _glowBrushes) kv.Value?.Dispose();
            _glowBrushes.Clear();
        }
        using var stops = ctx.CreateGradientStopCollection(new[]
        {
            new GradientStop(0f, Alpha(c0, 1f)), new GradientStop(0.52f, Alpha(c1, 0.42f)), new GradientStop(1f, Alpha(c1, 0f)),
        }, ExtendMode.Clamp);
        var brush = ctx.CreateRadialGradientBrush(new RadialGradientBrushProperties
        { Center = Vector2.Zero, GradientOriginOffset = Vector2.Zero, RadiusX = 1f, RadiusY = 1f }, Bp(), stops);
        if (brush == null) return null;
        _glowBrushes[key] = brush;
        return brush;
    }
    private void DrawDualGlow(ID2D1DeviceContext ctx, float cx, float cy, float rx, float ry, Color4 c0, Color4 c1, float alpha)
    {
        if (rx <= 1f || ry <= 1f || alpha <= 0.001f) return;
        var brush = EnsureGlowBrush(ctx, c0, c1);
        if (brush == null) return;
        brush.Opacity = Math.Clamp(alpha, 0f, 1f);
        brush.Transform = Matrix3x2.CreateScale(rx, ry) * Matrix3x2.CreateTranslation(cx, cy);
        ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), rx, ry), brush);
    }
    // ---------------- 1. 实时动态伴生 ----------------
    internal void RenderCompanion(ID2D1DeviceContext ctx, NoiseMeterLogic logic, float w, float h, float u, float fade, bool eco = false)
    {
        if (ctx == null || logic == null || w <= 1f || h <= 1f || fade <= 0.002f || !EnsureCtx(ctx)) return;
        float t = logic.BreathPhase;
        float energy = logic.Config.IsMinimalMode ? 0.55f : Math.Clamp(logic.Energy, 0f, 1f);
        bool alert = logic.InAlert, lecture = logic.LectureActive && logic.Phase != NoiseSessionPhase.Break;
        float uw = MathF.Max(u, 0.01f);
        switch (NoiseMeterWallpaper.EffectiveTheme(logic.Config))
        {
            case NoiseWallpaperTheme.PoetryInk: DrawPoetryInkCompanion(ctx, w, h, uw, t, energy, alert, lecture, fade, eco); break;
            case NoiseWallpaperTheme.XianxiaScroll: DrawXianxiaCompanion(ctx, w, h, uw, t, energy, alert, lecture, fade, eco); break;
            case NoiseWallpaperTheme.MinimalAurora: DrawMinimalAuroraCompanion(ctx, w, h, uw, t, energy, alert, lecture, fade, eco); break;
            default: DrawMathCosmosCompanion(ctx, w, h, uw, t, energy, alert, lecture, fade, eco); break;
        }
    }
    private void DrawMathCosmosCompanion(ID2D1DeviceContext ctx, float w, float h, float u, float t,
        float energy, bool alert, bool lecture, float fade, bool eco)
    {
        int lit = Math.Clamp((int)MathF.Floor(energy * 14f + 0.001f), 0, 14);
        Color4 gold = alert ? Lerp(Hex(0xFDE68A), Hex(0xFB7185), 0.72f) : Hex(0xFDE68A);
        Color4 halo = alert ? Lerp(Hex(0x7DD3FC), Hex(0xFB7185), 0.62f) : Hex(0x7DD3FC);
        DrawConstellationWing(ctx, LeftWing, 0, lit, w, h, u, t, gold, halo, alert, lecture, fade, eco);
        DrawConstellationWing(ctx, RightWing, 7, lit, w, h, u, t, gold, halo, alert, lecture, fade, eco);
    }
    private void DrawConstellationWing(ID2D1DeviceContext ctx, (float X, float Y)[] pts, int baseIdx, int lit,
        float w, float h, float u, float t, Color4 gold, Color4 halo, bool alert, bool lecture, float fade, bool eco)
    {
        float dim = (alert ? 0.72f : 1f) * (lecture ? 0.86f : 1f);
        for (int i = 0; i < pts.Length; i++)
        {
            int gi = baseIdx + i;
            float x = pts[i].X * w, y = pts[i].Y * h, flick = 0.78f + 0.22f * MathF.Sin(t * 1.4f + gi * 1.1f);
            if (gi >= lit)
            {
                _brush.Color = Alpha(Hex(0x94A3B8), 0.18f * fade);
                ctx.FillEllipse(new Ellipse(new Vector2(x, y), 1.5f * u, 1.5f * u), _brush);
                continue;
            }
            if (i + 1 < pts.Length && gi + 1 < lit)
            {
                float la = (0.26f + 0.18f * (0.5f + 0.5f * MathF.Sin(t * 0.9f + gi))) * fade * dim;
                _brush.Color = Alpha(alert ? Hex(0xFB7185) : Hex(0xFDE68A), Math.Clamp(la, 0.18f, 0.44f));
                ctx.DrawLine(new Vector2(x, y), new Vector2(pts[i + 1].X * w, pts[i + 1].Y * h), _brush, MathF.Max(1f, 1.2f * u));
            }
            var c = new Vector2(x, y);
            if (!eco) { _brush.Color = Alpha(halo, 0.22f * flick * fade * dim); ctx.FillEllipse(new Ellipse(c, 7.6f * u, 7.6f * u), _brush); }
            _brush.Color = Alpha(gold, 0.96f * flick * fade * dim); ctx.FillEllipse(new Ellipse(c, 2.7f * u, 2.7f * u), _brush);
            _brush.Color = Hex(0xFFFFFF, 0.86f * flick * fade * dim); ctx.FillEllipse(new Ellipse(c, 1.15f * u, 1.15f * u), _brush);
            if ((gi & 1) != 0) continue;
            _brush.Color = Alpha(gold, 0.20f * flick * fade * dim);
            ctx.DrawLine(new Vector2(x - 5f * u, y), new Vector2(x + 5f * u, y), _brush, MathF.Max(1f, u));
            ctx.DrawLine(new Vector2(x, y - 5f * u), new Vector2(x, y + 5f * u), _brush, MathF.Max(1f, u));
        }
    }
    private void DrawPoetryInkCompanion(ID2D1DeviceContext ctx, float w, float h, float u, float t,
        float energy, bool alert, bool lecture, float fade, bool eco)
    {
        Color4 halo = alert ? Lerp(Hex(0x6EE7B7), Hex(0xFB7185), 0.55f) : Hex(0x6EE7B7);
        Color4 core = alert ? Lerp(Hex(0xFEF08A), Hex(0xFB7185), 0.42f) : Hex(0xFEF08A);
        if (alert) DrawDualGlow(ctx, w * 0.5f, h * 0.66f, w * 0.44f, h * 0.11f, Hex(0xFB7185), Hex(0xFB7185), 0.07f * fade);
        int count = Math.Clamp(4 + (int)(energy * 10f), 4, 14);
        if (eco) count = Math.Max(3, (int)MathF.Round(count * 0.6f));
        float dim = (alert ? 0.52f : 1f) * (lecture ? 0.88f : 1f);
        for (int i = 0; i < count; i++)
        {
            int kind = i % 4;
            float fx = kind == 0 ? 0.5f - (0.44f + 0.05f * MathF.Sin(t * 0.27f + i * 1.7f))
                : kind == 3 ? 0.5f + (0.44f + 0.05f * MathF.Sin(t * 0.25f + i * 1.3f))
                : 0.5f + 0.38f * MathF.Sin(t * (0.19f + 0.013f * (i % 5)) + i * 1.45f);
            float fy = 0.64f + 0.18f * MathF.Sin(t * (0.27f + 0.017f * (i % 3)) + i * 2.3f + 0.7f);
            var c = new Vector2(Math.Clamp(fx, 0.02f, 0.98f) * w, Math.Clamp(fy, 0.46f, 0.86f) * h);
            float flick = 0.72f + 0.28f * MathF.Sin(t * 2.1f + i * 1.4f), r = (2.0f + 0.7f * (i % 3)) * u;
            if (!eco) { _brush.Color = Alpha(halo, 0.15f * flick * fade * dim); ctx.FillEllipse(new Ellipse(c, r * 3.9f, r * 3.9f), _brush); }
            _brush.Color = Alpha(halo, 0.30f * flick * fade * dim); ctx.FillEllipse(new Ellipse(c, r * 1.9f, r * 1.9f), _brush);
            _brush.Color = Alpha(core, 0.92f * flick * fade * dim); ctx.FillEllipse(new Ellipse(c, r, r), _brush);
        }
    }
    private void DrawXianxiaCompanion(ID2D1DeviceContext ctx, float w, float h, float u, float t,
        float energy, bool alert, bool lecture, float fade, bool eco)
    {
        var center = new Vector2(w * 0.5f, h * 0.47f); float radius = 292f * u;
        float breath = 0.5f + 0.5f * MathF.Sin(t * 0.8f);
        float glowA = (0.055f + 0.06f * energy + 0.03f * breath + (lecture ? 0.02f : 0f)) * fade;
        Color4 gold = alert ? Lerp(Hex(0xF0C878), Hex(0xFB7185), 0.55f) : Hex(0xF0C878);
        DrawDualGlow(ctx, center.X, center.Y, radius * 1.22f, radius * 1.22f, gold, Lerp(gold, Hex(0xFFF3CF), 0.35f), glowA);
        float ringPulse = 0.75f + 0.25f * breath;
        _brush.Color = Alpha(gold, (0.10f + 0.15f * energy) * ringPulse * fade);
        ctx.DrawEllipse(new Ellipse(center, radius, radius), _brush, MathF.Max(1f, 1.4f * u));
        _brush.Color = Alpha(Hex(0xFDE68A), (0.06f + 0.10f * energy) * ringPulse * fade);
        ctx.DrawEllipse(new Ellipse(center, radius * 0.52f, radius * 0.52f), _brush, MathF.Max(1f, 1.1f * u));
        int count = Math.Clamp(6 + (int)(energy * 12f), 6, 18);
        if (eco) count = Math.Max(3, (int)MathF.Round(count * 0.6f));
        float dim = (alert ? 0.42f : 1f) * fade;
        Color4 dust = alert ? Lerp(Hex(0xF0C878), Hex(0xFB7185), 0.55f) : Hex(0xF0C878);
        for (int i = 0; i < count; i++)
        {
            bool right = (i & 1) == 0;
            float baseX = right ? 0.78f + 0.16f * Hash(i, 1) : 0.06f + 0.16f * Hash(i, 2);
            float phase = Frac(t * (0.055f + 0.018f * (i % 4)) + i * 0.173f);
            float x = w * (baseX + 0.022f * MathF.Sin(t * 0.5f + i * 1.9f));
            float y = h * (0.87f - 0.56f * phase + 0.012f * MathF.Sin(t * 0.9f + i * 2.3f));
            float a = dim * MathF.Sin(phase * MathF.PI) * Math.Clamp(0.65f + 0.35f * MathF.Sin(t * 2.4f + i * 1.1f), 0.2f, 1f);
            float r = (1.1f + 0.12f * (i % 5)) * u; var c = new Vector2(x, y);
            if (!eco) { _brush.Color = Alpha(dust, 0.13f * a); ctx.FillEllipse(new Ellipse(c, r * 4.2f, r * 4.2f), _brush); }
            _brush.Color = Alpha(Lerp(dust, Hex(0xFFF7D6), 0.45f), 0.88f * a); ctx.FillEllipse(new Ellipse(c, r, r), _brush);
        }
    }
    private void DrawMinimalAuroraCompanion(ID2D1DeviceContext ctx, float w, float h, float u, float t,
        float energy, bool alert, bool lecture, float fade, bool eco)
    {
        float b1 = 0.5f + 0.5f * MathF.Sin(t * 0.65f), b2 = 0.5f + 0.5f * MathF.Sin(t * 0.65f + 2.1f);
        float baseA = (0.28f + 0.72f * energy + (lecture ? 0.08f : 0f)) * fade;
        Color4 c0 = alert ? Lerp(Hex(0x34D399), Hex(0xFB7185), 0.5f) : Hex(0x34D399);
        Color4 c1 = alert ? Lerp(Hex(0x818CF8), Hex(0xFB7185), 0.45f) : Hex(0x818CF8);
        DrawDualGlow(ctx, w * 0.18f, h * 0.22f, w * 0.46f, h * 0.42f, c0, Hex(0x38BDF8), (0.14f + 0.10f * b1) * baseA);
        DrawDualGlow(ctx, w * 0.84f, h * 0.56f, w * 0.43f, h * 0.40f, c1, Hex(0x5EEAD4), (0.13f + 0.10f * b2) * baseA);
        float starDim = alert ? 0.62f : 1f;
        for (int i = 0; i < 10; i++)
        {
            float x = (0.08f + 0.84f * Hash(i, 3)) * w, y = (0.06f + 0.54f * Hash(i, 5)) * h;
            float tw = 0.35f + 0.65f * (0.5f + 0.5f * MathF.Sin(t * 0.33f + i * 1.7f));
            float a = (0.28f + 0.46f * tw) * fade * starDim; var c = new Vector2(x, y);
            if (!eco) { _brush.Color = Alpha(Hex(0xBFDBFE), a * 0.20f); ctx.FillEllipse(new Ellipse(c, 4.8f * u, 4.8f * u), _brush); }
            _brush.Color = Alpha(Hex(0xD8E4FF), a); ctx.FillEllipse(new Ellipse(c, 1.35f * u, 1.35f * u), _brush);
        }
    }
    // ---------------- 2. 顶部状态集群 ----------------
    internal void RenderTopBanner(ID2D1DeviceContext ctx, NoiseMeterLogic logic, float w, float h, float u, DateTime now)
    {
        if (ctx == null || logic == null || w <= 1f || !EnsureCtx(ctx)) return;
        float uw = MathF.Max(u, 0.01f);
        DrawMainBanner(ctx, logic, w, uw); DrawSubBanner(ctx, logic, w, uw, now);
    }
    private void DrawMainBanner(ID2D1DeviceContext ctx, NoiseMeterLogic logic, float w, float u)
    {
        string text; Color4 bg, border, ink;
        if (logic.LectureActive && logic.Phase != NoiseSessionPhase.Break)
        {
            text = Loc.Tr("老师讲题免检中 · 安心听讲");
            bg = Hex(0x6366F1, 0.30f); border = Hex(0x818CF8, 0.62f); ink = Hex(0xE0E7FF, 0.96f);
        }
        else if (logic.Phase == NoiseSessionPhase.Break)
        {
            text = Loc.Tr("课间休息 · 放松一下");
            bg = Hex(0x38BDF8, 0.18f); border = Hex(0x7DD3FC, 0.45f); ink = Hex(0xBAE6FD, 0.94f);
        }
        else
        {
            int realmIdx = Math.Clamp(logic.Cultivation.CurrentRealmIndex, 0, NoiseCultivation.Realms.Length - 1);
            string realm = Loc.Tr(NoiseCultivation.Realms[realmIdx].Name), cls = logic.Cultivation.ClassName;
            text = !string.IsNullOrWhiteSpace(cls) ? Loc.T("{0} · {1} · 第 {2} 节", cls, realm, logic.CurrentPeriodIndex)
                : Loc.T("自习修仙 · {0} · 第 {1} 节", realm, logic.CurrentPeriodIndex);
            bg = Hex(0x0B1220, 0.52f); border = Hex(0xE2C070, 0.38f); ink = Hex(0xF3E7C8, 0.92f);
        }
        float px = MathF.Max(10f, 13.5f * u), textW = Measure(text, px, true);
        float maxW = MathF.Max(120f * u, MathF.Min(w - 400f * u, 560f * u));
        float pillW = Math.Clamp(textW + 44f * u, MathF.Min(260f * u, maxW), maxW), pillH = 34f * u;
        var pill = Make((w - pillW) * 0.5f, 68f * u, pillW, pillH);
        FillRound(ctx, pill, pillH * 0.5f, bg); StrokeRound(ctx, pill, pillH * 0.5f, border, MathF.Max(1f, u));
        TextRaw(ctx, text, pill, FitPx(text, true, px, pillW - 28f * u), ink, true, TextAlignment.Center);
    }
    private void DrawSubBanner(ID2D1DeviceContext ctx, NoiseMeterLogic logic, float w, float u, DateTime now)
    {
        var exam = logic.Cultivation.GetExamStatus(now); bool coral = exam.DaysLeft <= 14;
        string t1 = exam.Active ? (string.IsNullOrEmpty(exam.BoostLabel) ? exam.CountdownLabel : exam.CountdownLabel + " · " + exam.BoostLabel) : null;
        int streak = logic.Cultivation.Current.CurrentStreak;
        string t2 = streak >= 2 ? "✦ " + Loc.T("连静 {0} 节", streak) : null;
        string t3 = logic.FinalSprintActive && !logic.FinalSprintFailed ? Loc.Tr("末段冲刺 · 零触红 +20 灵气") : null;
        int count = (t1 != null ? 1 : 0) + (t2 != null ? 1 : 0) + (t3 != null ? 1 : 0);
        if (count == 0) return;
        float px = MathF.Max(8.5f, 10.5f * u), rowH = 26f * u, gap = 8f * u, padX = 13f * u;
        float PW(string s, float p) => string.IsNullOrEmpty(s) ? 0f : Measure(s, p, true) + padX * 2f;
        float Total(float p) => PW(t1, p) + PW(t2, p) + PW(t3, p) + gap * (count - 1);
        float total = Total(px), maxRow = MathF.Max(120f * u, w - 80f * u);
        if (total > maxRow) { px = MathF.Max(7.5f * u, px * maxRow / total); total = Total(px); }
        float x = (w - total) * 0.5f, y = 110f * u;
        void Pill(string s, Color4 bg, Color4 border, Color4 ink)
        {
            if (string.IsNullOrEmpty(s)) return;
            float pw = PW(s, px); var r = Make(x, y, pw, rowH);
            FillRound(ctx, r, rowH * 0.5f, bg); StrokeRound(ctx, r, rowH * 0.5f, border, MathF.Max(1f, u));
            TextRaw(ctx, s, r, px, ink, true, TextAlignment.Center); x += pw + gap;
        }
        Pill(t1, coral ? Hex(0xFB7185, 0.20f) : Hex(0xF59E0B, 0.16f), coral ? Hex(0xFB7185, 0.78f) : Hex(0xF59E0B, 0.70f),
            coral ? Hex(0xFFE4E6, 0.96f) : Hex(0xFEF3C7, 0.95f));
        Pill(t2, Hex(0x10B981, 0.18f), Hex(0x6EE7B7, 0.64f), Hex(0xD1FAE5, 0.96f));
        Pill(t3, Hex(0xFACC15, 0.16f), Hex(0xFDE047, 0.75f), Hex(0xFEF9C3, 0.97f));
    }
    // ---------------- 3. 破境约定 ----------------
    internal void RenderPledgeLine(ID2D1DeviceContext ctx, NoiseMeterLogic logic, float w, float divY, float u, float fade)
    {
        if (ctx == null || logic == null || fade <= 0.002f || !EnsureCtx(ctx)) return;
        string reward = logic.Cultivation.MilestoneReward; if (string.IsNullOrWhiteSpace(reward)) return;
        string text = "✦ " + Loc.T("破境约定：{0}", reward);
        float px = MathF.Max(9f, 12.5f * u), maxW = 860f * u - 20f * u, fit = FitPx(text, true, px, maxW);
        var r = new RectF { MinX = w * 0.5f - 430f * u, MinY = divY + 42f * u, MaxX = w * 0.5f + 430f * u, MaxY = divY + 42f * u + 24f * u };
        var shadow = new RectF { MinX = r.MinX, MinY = r.MinY + 1.5f * u, MaxX = r.MaxX, MaxY = r.MaxY + 1.5f * u };
        TextRaw(ctx, text, shadow, fit, Hex(0x000000, 0.28f * fade), true, TextAlignment.Center);
        TextRaw(ctx, text, r, fit, Hex(0xF5D98B, 0.82f * fade), true, TextAlignment.Center);
    }
    // ---------------- 4. 课间静修战报卡 + 90 点心电图 ----------------
    internal static bool IsReportCardShown(NoiseMeterLogic logic)
        => logic != null && logic.Phase == NoiseSessionPhase.Break && logic.ReportCardVisible && logic.LastPeriodReport != null && !logic.FinaleActive;
    internal static RectF ReportCardRect(float w, float h, float u)
    {
        float uw = MathF.Max(u, 0.01f), cw = MathF.Min(w - 80f * uw, 560f * uw), ch = 304f * uw;
        float top = MathF.Min(MathF.Max(h * 0.422f, 452f * uw), h - 140f * uw - ch), left = (w - cw) * 0.5f;
        return new RectF { MinX = left, MinY = top, MaxX = left + cw, MaxY = top + ch };
    }
    internal static RectF ReportCloseRect(float w, float h, float u)
    {
        float uw = MathF.Max(u, 0.01f); RectF card = ReportCardRect(w, h, uw);
        return new RectF { MinX = card.MaxX - 40f * uw, MinY = card.MinY + 12f * uw, MaxX = card.MaxX - 12f * uw, MaxY = card.MinY + 40f * uw };
    }
    internal static RectF ReportCloseScreenRect(in RectF screen, float u)
    {
        RectF r = ReportCloseRect(screen.MaxX - screen.MinX, screen.MaxY - screen.MinY, u);
        return new RectF { MinX = screen.MinX + r.MinX, MinY = screen.MinY + r.MinY, MaxX = screen.MinX + r.MaxX, MaxY = screen.MinY + r.MaxY };
    }
    internal void RenderReportCard(ID2D1DeviceContext ctx, NoiseMeterLogic logic, float w, float h, float u)
    {
        if (ctx == null || logic == null || !IsReportCardShown(logic) || !EnsureCtx(ctx)) return;
        var r = logic.LastPeriodReport; float uw = MathF.Max(u, 0.01f);
        RectF card = ReportCardRect(w, h, uw); if (card.IsEmpty) return;
        FillRound(ctx, card.Inflate(7f * uw), 22f * uw, Hex(0xFDE68A, 0.10f));
        FillRound(ctx, card.Inflate(3f * uw), 18f * uw, Hex(0xE2C070, 0.07f));
        FillRound(ctx, card, 16f * uw, Hex(0x0B1220, 0.88f));
        StrokeRound(ctx, card, 16f * uw, Hex(0xE2C070, 0.62f), MathF.Max(1f, 1.3f * uw));
        StrokeRound(ctx, Inset(card, 4f * uw), 12f * uw, Hex(0xE2C070, 0.16f), MathF.Max(1f, uw));
        DrawReportHeader(ctx, r, card, w, h, uw);
        DrawReportPills(ctx, r, card, uw);
        RectF chart = Make(card.MinX + 18f * uw, card.MinY + 96f * uw, card.MaxX - card.MinX - 36f * uw, 126f * uw);
        DrawReportChart(ctx, r, chart, uw);
        DrawReportBottom(ctx, logic, r, card, uw);
    }
    private void DrawReportHeader(ID2D1DeviceContext ctx, NoisePeriodReport r, in RectF card, float w, float h, float u)
    {
        float pad = 18f * u, top = card.MinY + 14f * u;
        RectF emblem = Make(card.MinX + pad, top, 42f * u, 42f * u);
        DrawGradeEmblem(ctx, emblem, r.Grade, u);
        float tx = emblem.MaxX + 10f * u, right = card.MaxX - 56f * u;
        string finale = NoiseMeterLogic.FinaleTitle(r.Style, r.StageCount);
        string title = string.IsNullOrEmpty(finale) ? Loc.Tr("本节静修战报") : Loc.T("本节静修战报 · {0}", Loc.Tr(finale));
        var titleRect = new RectF { MinX = tx, MinY = top, MaxX = right, MaxY = top + 22f * u };
        TextRaw(ctx, title, titleRect, FitPx(title, true, MathF.Max(10f, 13.5f * u), MathF.Max(40f, right - tx)), Hex(0xF8E7BC, 0.97f), true, TextAlignment.Leading);
        string sub = Loc.T("安静专注 {0}%", (int)MathF.Round(r.QuietPercent));
        if (r.DeltaQuietPercent.HasValue)
        {
            int d = (int)MathF.Round(r.DeltaQuietPercent.Value);
            sub += " (" + Loc.T("{0}% 较上节", (d >= 0 ? "+" : "") + d.ToString(CultureInfo.InvariantCulture)) + ")";
        }
        sub += " · " + Loc.T("触红 {0} 次", r.RedAlertCount);
        var subRect = new RectF { MinX = tx, MinY = top + 23f * u, MaxX = right, MaxY = top + 41f * u };
        TextRaw(ctx, sub, subRect, FitPx(sub, false, MathF.Max(8.5f, 10.5f * u), MathF.Max(40f, right - tx)), Hex(0xCBD5E1, 0.86f), false, TextAlignment.Leading);
        RectF close = ReportCloseRect(w, h, u);
        FillRound(ctx, close, 14f * u, Hex(0xFFFFFF, 0.06f));
        StrokeRound(ctx, close, 14f * u, Hex(0xFFFFFF, 0.18f), MathF.Max(1f, u));
        TextRaw(ctx, "×", close, MathF.Max(12f, 16f * u), Hex(0xE5E7EB, 0.86f), true, TextAlignment.Center);
    }
    private void DrawGradeEmblem(ID2D1DeviceContext ctx, in RectF box, string grade, float u)
    {
        Color4 col = grade switch
        {
            "S" => Hex(0xFDE047), "A" => Hex(0x34D399), "B" => Hex(0x38BDF8),
            "C" => Hex(0xF59E0B), "D" => Hex(0xFB7185), _ => Hex(0x94A3B8),
        };
        var c = new Vector2((box.MinX + box.MaxX) * 0.5f, (box.MinY + box.MaxY) * 0.5f);
        float rad = MathF.Min(box.MaxX - box.MinX, box.MaxY - box.MinY) * 0.5f;
        _brush.Color = Alpha(col, 0.18f); ctx.FillEllipse(new Ellipse(c, rad + 4f * u, rad + 4f * u), _brush);
        _brush.Color = Alpha(col, 0.24f); ctx.FillEllipse(new Ellipse(c, rad, rad), _brush);
        _brush.Color = Alpha(col, 0.94f); ctx.DrawEllipse(new Ellipse(c, rad, rad), _brush, MathF.Max(1.2f, 2f * u));
        TextRaw(ctx, string.IsNullOrEmpty(grade) ? "D" : grade, box, MathF.Max(14f, 22f * u), Lerp(col, Hex(0xFFFFFF), 0.24f), true, TextAlignment.Center);
    }
    private void DrawReportPills(ID2D1DeviceContext ctx, NoisePeriodReport r, in RectF card, float u)
    {
        float pad = 18f * u, gap = 8f * u, padX = 11f * u, rowH = 24f * u;
        string pts = Loc.T("+{0} 灵气", r.EarnedPoints);
        if (r.ExamBoostMultiplier > 1.01f) pts += " ×" + r.ExamBoostMultiplier.ToString("0.#", CultureInfo.InvariantCulture);
        if (r.SprintBonusEarned) pts += " · " + Loc.Tr("冲刺+20");
        string streak = r.CurrentStreak >= 1 ? Loc.T("连静 {0} 节", r.CurrentStreak) : null, breakthrough = null;
        if (r.BreakthroughRealm >= 0)
            breakthrough = Loc.T("晋升「{0}」", Loc.Tr(NoiseCultivation.Realms[Math.Clamp(r.BreakthroughRealm, 0, NoiseCultivation.Realms.Length - 1)].Name));
        int count = 1 + (streak != null ? 1 : 0) + (breakthrough != null ? 1 : 0);
        float PW(string s, float p) => string.IsNullOrEmpty(s) ? 0f : Measure(s, p, true) + padX * 2f;
        float avail = card.MaxX - card.MinX - pad * 2f, px = MathF.Max(8f, 10.2f * u);
        float total = PW(pts, px) + PW(streak, px) + PW(breakthrough, px) + gap * (count - 1);
        if (total > avail) px = MathF.Max(7.5f * u, px * avail / total);
        float x = card.MinX + pad, y = card.MinY + 64f * u;
        void Pill(string s, Color4 bg, Color4 border, Color4 ink)
        {
            if (string.IsNullOrEmpty(s)) return;
            var rect = Make(x, y, PW(s, px), rowH);
            FillRound(ctx, rect, rowH * 0.5f, bg);
            StrokeRound(ctx, rect, rowH * 0.5f, border, MathF.Max(1f, u));
            TextRaw(ctx, s, rect, px, ink, true, TextAlignment.Center);
            x += PW(s, px) + gap;
        }
        Pill(pts, Hex(0xF59E0B, 0.16f), Hex(0xF59E0B, 0.56f), Hex(0xFDE68A, 0.96f));
        Pill(streak, Hex(0x10B981, 0.16f), Hex(0x34D399, 0.56f), Hex(0xA7F3D0, 0.95f));
        Pill(breakthrough, Hex(0xFDE047, 0.16f), Hex(0xFDE047, 0.68f), Hex(0xFEF08A, 0.98f));
    }
    private void DrawReportChart(ID2D1DeviceContext ctx, NoisePeriodReport r, in RectF chart, float u)
    {
        FillRound(ctx, chart, 10f * u, Hex(0x060A14, 0.66f));
        StrokeRound(ctx, chart, 10f * u, Hex(0xFFFFFF, 0.08f), MathF.Max(1f, u));
        var plot = new RectF { MinX = chart.MinX + 31f * u, MinY = chart.MinY + 10f * u, MaxX = chart.MaxX - 48f * u, MaxY = chart.MaxY - 20f * u };
        if (plot.MaxX <= plot.MinX || plot.MaxY <= plot.MinY) return;
        float YOf(float db) => plot.MaxY - Math.Clamp((db - 20f) / 70f, 0f, 1f) * (plot.MaxY - plot.MinY);
        float labelPx = MathF.Max(7.5f, 8.5f * u); int[] axVals = { 75, 55, 35 };
        foreach (int v in axVals)
        {
            var lr = new RectF { MinX = chart.MinX + 2f * u, MinY = YOf(v) - 7f * u, MaxX = plot.MinX - 3f * u, MaxY = YOf(v) + 7f * u };
            TextRaw(ctx, v.ToString(CultureInfo.InvariantCulture), lr, labelPx, Hex(0x94A3B8, 0.72f), false, TextAlignment.Center);
        }
        float yYellow = YOf(r.YellowDb), yRed = YOf(r.RedDb);
        DrawDashedLine(ctx, plot.MinX, plot.MaxX, yYellow, Hex(0xFBBF24, 0.46f), MathF.Max(1f, 1.1f * u), 6f * u, 4f * u);
        DrawDashedLine(ctx, plot.MinX, plot.MaxX, yRed, Hex(0xFB7185, 0.58f), MathF.Max(1f, 1.2f * u), 0f, 0f);
        DrawRefLabel(ctx, plot, chart, yYellow, Loc.T("黄 {0}", r.YellowDb), Hex(0xFBBF24, 0.82f), labelPx, u);
        DrawRefLabel(ctx, plot, chart, yRed, Loc.T("红 {0}", r.RedDb), Hex(0xFB7185, 0.86f), labelPx, u);
        byte[] data = r.Sparkline ?? Array.Empty<byte>();
        if (data.Length < 2)
            TextRaw(ctx, Loc.Tr("本节采样点不足 · 暂无分贝心电图"), plot, MathF.Max(8.5f, 10f * u), Hex(0x94A3B8, 0.78f), false, TextAlignment.Center);
        else DrawSparkline(ctx, r, data, plot, YOf, u);
        float footY = chart.MaxY - 17f * u, footPx = MathF.Max(7.5f, 8.8f * u);
        TextRaw(ctx, Loc.Tr("开场"), new RectF { MinX = chart.MinX + 10f * u, MinY = footY, MaxX = chart.MinX + 120f * u, MaxY = footY + 15f * u }, footPx, Hex(0x94A3B8, 0.72f), false, TextAlignment.Leading);
        TextRaw(ctx, Loc.Tr("全程分贝心电图"), new RectF { MinX = chart.MinX + 120f * u, MinY = footY, MaxX = chart.MaxX - 120f * u, MaxY = footY + 15f * u }, footPx, Hex(0x94A3B8, 0.72f), false, TextAlignment.Center);
        TextRaw(ctx, Loc.Tr("下课"), new RectF { MinX = chart.MaxX - 120f * u, MinY = footY, MaxX = chart.MaxX - 10f * u, MaxY = footY + 15f * u }, footPx, Hex(0x94A3B8, 0.72f), false, TextAlignment.Trailing);
    }
    private void DrawRefLabel(ID2D1DeviceContext ctx, in RectF plot, in RectF chart, float y, string text, Color4 col, float px, float u)
    {
        if (y <= plot.MinY - 2f * u || y >= plot.MaxY + 2f * u) return;
        var lr = new RectF { MinX = plot.MaxX + 2f * u, MinY = y - 7f * u, MaxX = chart.MaxX - 2f * u, MaxY = y + 7f * u };
        TextRaw(ctx, text, lr, FitPx(text, false, px, lr.MaxX - lr.MinX), col, false, TextAlignment.Leading);
    }
    private void DrawDashedLine(ID2D1DeviceContext ctx, float x0, float x1, float y, Color4 col, float th, float dash, float gap)
    {
        _brush.Color = col;
        if (dash <= 0f) { ctx.DrawLine(new Vector2(x0, y), new Vector2(x1, y), _brush, th); return; }
        for (float x = x0; x < x1; x += dash + gap) ctx.DrawLine(new Vector2(x, y), new Vector2(MathF.Min(x1, x + dash), y), _brush, th);
    }
    private void DrawSparkline(ID2D1DeviceContext ctx, NoisePeriodReport r, byte[] data, in RectF plot, Func<float, float> yOf, float u)
    {
        int n = Math.Min(data.Length, 90); if (n < 2) return;
        var pts = new Vector2[n]; float span = plot.MaxX - plot.MinX;
        for (int i = 0; i < n; i++) pts[i] = new Vector2(plot.MinX + span * i / (n - 1f), yOf(Math.Clamp((float)data[i], 20f, 90f)));
        using (var geo = Gfx.D2DFactory.CreatePathGeometry())
        {
            using (var sink = geo.Open())
            {
                sink.BeginFigure(new Vector2(pts[0].X, plot.MaxY), FigureBegin.Filled);
                for (int i = 0; i < n; i++) sink.AddLine(pts[i]);
                sink.AddLine(new Vector2(pts[n - 1].X, plot.MaxY)); sink.EndFigure(FigureEnd.Closed); sink.Close();
            }
            using var stops = ctx.CreateGradientStopCollection(new[]
            { new GradientStop(0f, Hex(0x34D399, 0.24f)), new GradientStop(0.55f, Hex(0x38BDF8, 0.10f)), new GradientStop(1f, Hex(0x34D399, 0f)) }, ExtendMode.Clamp);
            using var fill = ctx.CreateLinearGradientBrush(new LinearGradientBrushProperties
            { StartPoint = new Vector2(plot.MinX, plot.MinY), EndPoint = new Vector2(plot.MinX, plot.MaxY) }, Bp(), stops);
            ctx.FillGeometry(geo, fill);
        }
        float th = MathF.Max(1.5f, 2.1f * u);
        for (int i = 0; i + 1 < n; i++)
        {
            float db = (data[i] + data[i + 1]) * 0.5f;
            _brush.Color = db < r.YellowDb ? Hex(0x34D399) : db < r.RedDb ? Hex(0xFBBF24) : Hex(0xFB7185);
            ctx.DrawLine(pts[i], pts[i + 1], _brush, th);
        }
        _brush.Color = Hex(0xFFFFFF, 0.82f);
        ctx.FillEllipse(new Ellipse(pts[n - 1], 2.4f * u, 2.4f * u), _brush);
    }
    private void DrawReportBottom(ID2D1DeviceContext ctx, NoiseMeterLogic logic, NoisePeriodReport r, in RectF card, float u)
    {
        float pad = 18f * u, w = card.MaxX - card.MinX - pad * 2f;
        RectF area = Make(card.MinX + pad, card.MinY + 252f * u, w, 36f * u);
        if (r.NewlyUnlockedBadges != 0)
        {
            string text = "✦ " + Loc.T("新解锁成就：{0}", TranslatedBadgeNames(r.NewlyUnlockedBadges, 3));
            FillRound(ctx, area, 18f * u, Hex(0xFDE68A, 0.14f));
            StrokeRound(ctx, area, 18f * u, Hex(0xFDE68A, 0.62f), MathF.Max(1f, 1.1f * u));
            TextRaw(ctx, text, area, FitPx(text, true, MathF.Max(10f, 12.8f * u), w - 30f * u), Hex(0xFEF08A, 0.98f), true, TextAlignment.Center);
            return;
        }
        int unlocked = NoiseBadgeCatalog.CountBits(logic.Cultivation.Current.UnlockedBadges);
        string rest = Loc.T("本学年已解锁 {0}/9 枚成就 · 下节继续稳住节奏", unlocked);
        FillRound(ctx, area, 18f * u, Hex(0xFFFFFF, 0.04f));
        StrokeRound(ctx, area, 18f * u, Hex(0xFFFFFF, 0.10f), MathF.Max(1f, u));
        TextRaw(ctx, rest, area, FitPx(rest, false, MathF.Max(9f, 11f * u), w - 24f * u), Hex(0xCBD5E1, 0.82f), false, TextAlignment.Center);
    }
    private static string TranslatedBadgeNames(int mask, int maxCount)
    {
        if (mask == 0 || maxCount <= 0) return "";
        var sb = new StringBuilder(); int taken = 0; bool truncated = false;
        for (int i = 0; i < NoiseBadgeCatalog.All.Length; i++)
        {
            if (((int)NoiseBadgeCatalog.All[i].Flag & mask) == 0) continue;
            if (taken >= maxCount) { truncated = true; break; }
            if (taken > 0) sb.Append(Loc.Tr("、"));
            sb.Append(Loc.Tr(NoiseBadgeCatalog.All[i].Name)); taken++;
        }
        if (truncated) sb.Append("…");
        return sb.ToString();
    }
    // ---------------- 5. 穿透态战报关闭键接输入小窗 ----------------
    internal bool ReportCloseShownForTest => _reportCloseShown;
    internal bool IsInputWindow(IntPtr h) => h != IntPtr.Zero && h == _reportCloseHwnd;
    internal void SyncReportCloseWindow(InkEngine engine, in RectF closeRect, bool needed)
    {
        if (!needed || closeRect.IsEmpty) { HideReportCloseWindow(); return; }
        if (_reportCloseHwnd == IntPtr.Zero) EnsureReportWindow(engine);
        if (_reportCloseHwnd == IntPtr.Zero) return;
        if (_reportCloseShown && SameRect(_reportCloseRect, closeRect)) return;
        Native.SetWindowPos(_reportCloseHwnd, Native.HWND_TOPMOST,
            (int)MathF.Floor(closeRect.MinX), (int)MathF.Floor(closeRect.MinY),
            Math.Max(1, (int)MathF.Ceiling(closeRect.MaxX - closeRect.MinX)),
            Math.Max(1, (int)MathF.Ceiling(closeRect.MaxY - closeRect.MinY)),
            Native.SWP_NOACTIVATE | (_reportCloseShown ? 0 : Native.SWP_SHOWWINDOW));
        _reportCloseRect = closeRect; _reportCloseShown = true;
    }
    private void EnsureReportWindow(InkEngine engine)
    {
        if (_reportCloseHwnd != IntPtr.Zero || engine == null) return;
        long exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED;
        _reportCloseHwnd = Native.CreateWindowEx(exStyle, engine._className, "InkTeachNoiseReportCloseInput",
            0x80000000L, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, engine._hInstance, IntPtr.Zero);
        if (_reportCloseHwnd == IntPtr.Zero)
        { Console.WriteLine("分贝仪壁纸战报关闭键接输入小窗创建失败: " + System.Runtime.InteropServices.Marshal.GetLastWin32Error()); return; }
        Native.SetLayeredWindowAttributes(_reportCloseHwnd, 0, 1, Native.LWA_ALPHA);
        Native.DisableSystemPressAndHold(_reportCloseHwnd);
    }
    internal void HideReportCloseWindow()
    {
        if (_reportCloseHwnd != IntPtr.Zero && _reportCloseShown) Native.ShowWindow(_reportCloseHwnd, Native.SW_HIDE);
        _reportCloseShown = false; _reportCloseRect = RectF.Empty;
    }
    internal void ReassertTopmost(bool forcePromote = false)
    {
        if (!_reportCloseShown || _reportCloseHwnd == IntPtr.Zero) return;
        if (forcePromote)
            Native.SetWindowPos(_reportCloseHwnd, Native.HWND_NOTOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        Native.SetWindowPos(_reportCloseHwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }
    private static bool SameRect(in RectF a, in RectF b) => a.MinX == b.MinX && a.MinY == b.MinY && a.MaxX == b.MaxX && a.MaxY == b.MaxY;
}
