// [职责] 课堂自习系统 2.0 全屏视觉特效：四边红光暗角、电影感玄金暗幕、真尖瓣三花聚顶史诗特效与五气朝元共享基础设施（零每帧堆分配）。
// [测试] --noisetest

using System;
using System.Numerics;
using InkLocalization;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed class NoiseMeterEffects : IDisposable
{
    internal const int ParticleCount = 108;
    internal const float FinaleSec = 7.5f;
    internal struct Particle { public float A, B, C, D; }
    private static readonly Color4 RedEdge = new(0.8627f, 0.1490f, 0.1490f, 1f);
    private static readonly Color4 VeilColor = new(0.039f, 0.047f, 0.102f, 1f);
    private static readonly Color4 White = new(1f, 1f, 1f, 1f);
    private static readonly Color4 Gold = new(0.9608f, 0.7608f, 0.2196f, 1f);
    private static readonly Color4 Jade = new(0.0627f, 0.7255f, 0.5059f, 1f);
    private static readonly Color4 Amber = new(0.9608f, 0.6196f, 0.0431f, 1f);
    private static readonly Color4 Purple = new(0.6588f, 0.3333f, 0.9686f, 1f);
    private static readonly Color4 Silver = new(0.72f, 0.76f, 0.82f, 1f);
    private static readonly Color4[] FlowerColors = { Jade, Amber, Purple };
    private readonly Particle[] _particles = new Particle[ParticleCount];
    private readonly NoiseMeterFiveVfx _fiveVfx = new();
    private readonly NoiseCultivationRender _cultRender = new();
    private ID2D1DeviceContext _boundCtx;
    private ID2D1SolidColorBrush _brush;
    private ID2D1GradientStopCollection _stops, _veilStops, _pillarStops;
    private ID2D1LinearGradientBrush _gradLeft, _gradRight, _gradTop, _gradBottom, _gradPillar;
    private ID2D1RadialGradientBrush _veilBrush;
    private ID2D1PathGeometry _trapTop, _trapBottom, _trapLeft, _trapRight, _petalGeo;
    private RectF _trapScreen = RectF.Empty;
    private float _trapFeather = -1f;
    private IDWriteTextFormat _fmtTitle, _fmtSub, _fmtSeal;
    private float _fmtUnit = -1f;

    public NoiseMeterEffects()
    {
        uint s = 0x9E3779B9u;
        for (int i = 0; i < ParticleCount; i++)
        {
            s = s * 1664525u + 1013904223u; _particles[i].A = (s >> 8) / 16777216f;
            s = s * 1664525u + 1013904223u; _particles[i].B = (s >> 8) / 16777216f;
            s = s * 1664525u + 1013904223u; _particles[i].C = 0.55f + 0.75f * ((s >> 8) / 16777216f);
            s = s * 1664525u + 1013904223u; _particles[i].D = 0.25f + 0.75f * ((s >> 8) / 16777216f);
        }
    }

    private bool EnsureCtx(ID2D1DeviceContext ctx)
    {
        if (ctx == null) return false;
        if (ReferenceEquals(_boundCtx, ctx) && _brush != null) return true;
        DisposeResources();
        _boundCtx = ctx;
        _brush = ctx.CreateSolidColorBrush(White, null);
        var stops = new[]
        {
            new GradientStop(0f, RedEdge), new GradientStop(0.32f, Alpha(RedEdge, 0.42f)),
            new GradientStop(0.68f, Alpha(RedEdge, 0.10f)), new GradientStop(1f, Alpha(RedEdge, 0f)),
        };
        _stops = ctx.CreateGradientStopCollection(stops, ExtendMode.Clamp);
        var bp = new BrushProperties { Opacity = 1f, Transform = Matrix3x2.Identity };
        var lh = new LinearGradientBrushProperties { StartPoint = Vector2.Zero, EndPoint = new Vector2(1f, 0f) };
        _gradLeft = ctx.CreateLinearGradientBrush(lh, bp, _stops);
        _gradRight = ctx.CreateLinearGradientBrush(lh, bp, _stops);
        var lv = new LinearGradientBrushProperties { StartPoint = Vector2.Zero, EndPoint = new Vector2(0f, 1f) };
        _gradTop = ctx.CreateLinearGradientBrush(lv, bp, _stops);
        _gradBottom = ctx.CreateLinearGradientBrush(lv, bp, _stops);
        _veilStops = ctx.CreateGradientStopCollection(new[]
        {
            new GradientStop(0f, Alpha(VeilColor, 0.44f)), new GradientStop(0.55f, Alpha(VeilColor, 0.24f)),
            new GradientStop(1f, Alpha(VeilColor, 0f)),
        }, ExtendMode.Clamp);
        _veilBrush = ctx.CreateRadialGradientBrush(
            new RadialGradientBrushProperties { Center = Vector2.Zero, GradientOriginOffset = Vector2.Zero, RadiusX = 1f, RadiusY = 1f },
            new BrushProperties { Opacity = 1f, Transform = Matrix3x2.Identity }, _veilStops);
        _pillarStops = ctx.CreateGradientStopCollection(new[]
        {
            new GradientStop(0f, Alpha(Gold, 0f)), new GradientStop(0.5f, Alpha(Lerp(Gold, White, 0.25f), 0.34f)),
            new GradientStop(1f, Alpha(Gold, 0f)),
        }, ExtendMode.Clamp);
        _gradPillar = ctx.CreateLinearGradientBrush(lh, bp, _pillarStops);
        return true;
    }

    private void EnsureFormats(float uiUnit)
    {
        float unit = MathF.Max(uiUnit, 0.01f);
        if (_fmtTitle != null && MathF.Abs(_fmtUnit - unit) < 0.02f) return;
        _fmtTitle?.Dispose(); _fmtSub?.Dispose(); _fmtSeal?.Dispose();
        _fmtUnit = unit;
        var dw = Gfx.WriteFactory;
        if (dw == null) { _fmtTitle = _fmtSub = _fmtSeal = null; return; }
        _fmtTitle = dw.CreateTextFormat(Loc.FontFamily, null, FontWeight.Bold, FontStyle.Normal,
            FontStretch.Normal, MathF.Max(16f, 30f * unit), Loc.LocaleName);
        _fmtSub = dw.CreateTextFormat(Loc.FontFamily, null, FontWeight.Normal, FontStyle.Normal,
            FontStretch.Normal, MathF.Max(10f, 15f * unit), Loc.LocaleName);
        _fmtSeal = dw.CreateTextFormat(Loc.FontFamily, null, FontWeight.Bold, FontStyle.Normal,
            FontStretch.Normal, MathF.Max(18f, 64f * unit), Loc.LocaleName);
        _fmtTitle.TextAlignment = TextAlignment.Center; _fmtTitle.ParagraphAlignment = ParagraphAlignment.Center;
        _fmtSub.TextAlignment = TextAlignment.Center; _fmtSub.ParagraphAlignment = ParagraphAlignment.Center;
        _fmtSeal.TextAlignment = TextAlignment.Center; _fmtSeal.ParagraphAlignment = ParagraphAlignment.Center;
    }

    private void DisposeResources()
    {
        DisposeOrNull(_gradLeft); DisposeOrNull(_gradRight); DisposeOrNull(_gradTop); DisposeOrNull(_gradBottom);
        DisposeOrNull(_gradPillar); DisposeOrNull(_veilBrush); DisposeOrNull(_veilStops); DisposeOrNull(_pillarStops);
        DisposeOrNull(_petalGeo); DisposeOrNull(_trapTop); DisposeOrNull(_trapBottom); DisposeOrNull(_trapLeft);
        DisposeOrNull(_trapRight); DisposeOrNull(_stops); DisposeOrNull(_brush);
        DisposeOrNull(_fmtTitle); DisposeOrNull(_fmtSub); DisposeOrNull(_fmtSeal);
        _gradLeft = _gradRight = _gradTop = _gradBottom = _gradPillar = null;
        _veilBrush = null; _veilStops = _pillarStops = null; _petalGeo = null;
        _trapTop = _trapBottom = _trapLeft = _trapRight = null;
        _trapScreen = RectF.Empty; _trapFeather = -1f;
        _stops = null; _brush = null; _fmtTitle = _fmtSub = _fmtSeal = null;
        _boundCtx = null; _fmtUnit = -1f;
    }

    private static void DisposeOrNull(IDisposable d) => d?.Dispose();
    public void Dispose() { DisposeResources(); _cultRender.Dispose(); }
    internal ID2D1SolidColorBrush Set(Color4 c) { _brush.Color = c; return _brush; }
    internal static Color4 Alpha(Color4 c, float a) => new(c.R, c.G, c.B, Math.Clamp(c.A * a, 0f, 1f));
    internal static Color4 Lerp(Color4 a, Color4 b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Color4(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
    }
    internal Particle ParticleAt(int i) => _particles[i];

    // =====================================================================
    //  1. 四边警戒红光暗角呼吸
    // =====================================================================
    internal void RenderRedEdgeGlow(ID2D1DeviceContext ctx, NoiseMeterSession session, float uiUnit, in RectF screen)
    {
        if (!EnsureCtx(ctx)) return;
        var logic = session.Logic;
        float pulse = 0.5f + 0.5f * MathF.Sin(logic.BreathPhase * 2f * MathF.PI * 1.1f);
        float alert = Math.Clamp(logic.AlertAnim, 0f, 1f);
        float alpha = (0.26f + 0.34f * pulse) * alert;
        if (alpha <= 0.002f) return;
        float u = MathF.Max(uiUnit, 0.01f);
        float w = screen.MaxX - screen.MinX, h = screen.MaxY - screen.MinY;
        float feather = MathF.Min(140f * u, MathF.Min(w, h) * 0.28f);
        if (feather <= 0.5f) return;
        float cx = (screen.MinX + screen.MaxX) * 0.5f, cy = (screen.MinY + screen.MaxY) * 0.5f;
        EnsureTrapezoids(screen, feather);
        _gradTop.StartPoint = new Vector2(cx, screen.MinY); _gradTop.EndPoint = new Vector2(cx, screen.MinY + feather);
        _gradTop.Opacity = alpha; ctx.FillGeometry(_trapTop, _gradTop);
        _gradBottom.StartPoint = new Vector2(cx, screen.MaxY); _gradBottom.EndPoint = new Vector2(cx, screen.MaxY - feather);
        _gradBottom.Opacity = alpha; ctx.FillGeometry(_trapBottom, _gradBottom);
        _gradLeft.StartPoint = new Vector2(screen.MinX, cy); _gradLeft.EndPoint = new Vector2(screen.MinX + feather, cy);
        _gradLeft.Opacity = alpha; ctx.FillGeometry(_trapLeft, _gradLeft);
        _gradRight.StartPoint = new Vector2(screen.MaxX, cy); _gradRight.EndPoint = new Vector2(screen.MaxX - feather, cy);
        _gradRight.Opacity = alpha; ctx.FillGeometry(_trapRight, _gradRight);
        float edge = MathF.Max(1.5f, 3f * u);
        _brush.Color = Alpha(RedEdge, (0.45f + 0.40f * pulse) * alert);
        float half = edge * 0.5f;
        ctx.DrawRectangle(new RawRectF(screen.MinX + half, screen.MinY + half,
            screen.MaxX - half, screen.MaxY - half), _brush, edge);
    }

    private void EnsureTrapezoids(in RectF screen, float feather)
    {
        if (_trapTop != null && _trapScreen.MinX == screen.MinX && _trapScreen.MinY == screen.MinY
            && _trapScreen.MaxX == screen.MaxX && _trapScreen.MaxY == screen.MaxY
            && MathF.Abs(_trapFeather - feather) < 0.01f) return;
        DisposeOrNull(_trapTop); DisposeOrNull(_trapBottom); DisposeOrNull(_trapLeft); DisposeOrNull(_trapRight);
        _trapScreen = screen; _trapFeather = feather;
        float l = screen.MinX, t = screen.MinY, r = screen.MaxX, b = screen.MaxY, f = feather;
        _trapTop = BuildTrapezoid(new Vector2(l, t), new Vector2(r, t), new Vector2(r - f, t + f), new Vector2(l + f, t + f));
        _trapBottom = BuildTrapezoid(new Vector2(l, b), new Vector2(r, b), new Vector2(r - f, b - f), new Vector2(l + f, b - f));
        _trapLeft = BuildTrapezoid(new Vector2(l, t), new Vector2(l, b), new Vector2(l + f, b - f), new Vector2(l + f, t + f));
        _trapRight = BuildTrapezoid(new Vector2(r, t), new Vector2(r, b), new Vector2(r - f, b - f), new Vector2(r - f, t + f));
    }

    private static ID2D1PathGeometry BuildTrapezoid(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(a, FigureBegin.Filled);
            sink.AddLine(b); sink.AddLine(c); sink.AddLine(d);
            sink.EndFigure(FigureEnd.Closed); sink.Close();
        }
        return geo;
    }

    // =====================================================================
    //  2. 共享基础设施：暗幕 / 真尖瓣几何 / 双金框横幅 / 粒子工具
    // =====================================================================
    internal void DrawCinematicVeil(ID2D1DeviceContext ctx, in RectF screen, float fade)
    {
        if (fade <= 0.002f || _veilBrush == null) return;
        float w = screen.MaxX - screen.MinX, h = screen.MaxY - screen.MinY;
        float cx = (screen.MinX + screen.MaxX) * 0.5f, cy = (screen.MinY + screen.MaxY) * 0.5f;
        var saved = ctx.Transform;
        ctx.Transform = Matrix3x2.CreateScale(w * 0.70f, h * 0.70f) * Matrix3x2.CreateTranslation(cx, cy) * saved;
        _veilBrush.Opacity = Math.Clamp(fade, 0f, 1f);
        ctx.FillEllipse(new Ellipse(Vector2.Zero, 1f, 1f), _veilBrush);
        ctx.Transform = saved;
    }

    private ID2D1PathGeometry EnsurePetalGeometry()
    {
        if (_petalGeo != null) return _petalGeo;
        var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(0f, 0f), FigureBegin.Filled);
            sink.AddBezier(new BezierSegment(new Vector2(0.18f, -0.52f), new Vector2(0.62f, -0.46f), new Vector2(1f, 0f)));
            sink.AddBezier(new BezierSegment(new Vector2(0.62f, 0.46f), new Vector2(0.18f, 0.52f), new Vector2(0f, 0f)));
            sink.EndFigure(FigureEnd.Closed); sink.Close();
        }
        _petalGeo = geo;
        return geo;
    }

    internal void FillPetal(ID2D1DeviceContext ctx, Vector2 pos, float angle, float len, float wid, Color4 col)
    {
        var geo = EnsurePetalGeometry();
        var saved = ctx.Transform;
        ctx.Transform = Matrix3x2.CreateScale(len, wid) * Matrix3x2.CreateRotation(angle)
            * Matrix3x2.CreateTranslation(pos) * saved;
        ctx.FillGeometry(geo, Set(col));
        ctx.Transform = saved;
    }

    private void DrawDiamond(ID2D1DeviceContext ctx, Vector2 c, float r, Color4 col)
    {
        var saved = ctx.Transform;
        ctx.Transform = Matrix3x2.CreateRotation(MathF.PI * 0.25f) * Matrix3x2.CreateTranslation(c) * saved;
        ctx.FillRectangle(new RawRectF(-r * 0.72f, -r * 0.72f, r * 0.72f, r * 0.72f), Set(col));
        ctx.Transform = saved;
        ctx.FillEllipse(new Ellipse(c, r * 0.26f, r * 0.26f), Set(Alpha(White, col.A * 0.75f)));
    }

    internal void DrawFinaleBanner(ID2D1DeviceContext ctx, in RectF screen, NoiseEffectStyle style, int stages,
        float alpha, float uiUnit, bool isFive)
    {
        string title = Loc.Tr(NoiseMeterLogic.FinaleTitle(style, stages));
        string sub = Loc.Tr(NoiseMeterLogic.FinaleSubtitle(style, stages));
        if (string.IsNullOrEmpty(title)) return;
        float u = MathF.Max(uiUnit, 0.01f);
        float w = screen.MaxX - screen.MinX, h = screen.MaxY - screen.MinY;
        float boxW = MathF.Min(w * 0.58f, (isFive ? 680f : 720f) * u), boxH = 88f * u;
        float left = (screen.MinX + screen.MaxX - boxW) * 0.5f;
        float top = screen.MaxY - boxH - MathF.Min(140f * u, h * 0.15f);
        float rad = 12f * u;
        var halo = new RoundedRectangle(new RawRectF(left - 8f * u, top - 6f * u,
            left + boxW + 8f * u, top + boxH + 10f * u), rad + 6f * u, rad + 6f * u);
        ctx.FillRoundedRectangle(halo, Set(new Color4(0.04f, 0.035f, 0.06f, 0.45f * alpha)));
        var rr = new RoundedRectangle(new RawRectF(left, top, left + boxW, top + boxH), rad, rad);
        ctx.FillRoundedRectangle(rr, Set(new Color4(0.055f, 0.045f, 0.075f, 0.82f * alpha)));
        Color4 goldOuter = Alpha(new Color4(0.95f, 0.78f, 0.38f, 1f), alpha * 0.95f);
        ctx.DrawRoundedRectangle(rr, Set(goldOuter), MathF.Max(1.4f, 2.2f * u));
        float ins = 5f * u, inRad = MathF.Max(2f, rad - 4f * u);
        var inner = new RoundedRectangle(new RawRectF(left + ins, top + ins, left + boxW - ins, top + boxH - ins), inRad, inRad);
        ctx.DrawRoundedRectangle(inner, Set(Alpha(goldOuter, 0.58f)), MathF.Max(1f, 1.1f * u));
        DrawDiamond(ctx, new Vector2(left + 20f * u, top + boxH * 0.5f), 7f * u, Alpha(Gold, alpha * 0.95f));
        DrawDiamond(ctx, new Vector2(left + boxW - 20f * u, top + boxH * 0.5f), 7f * u, Alpha(Gold, alpha * 0.95f));
        float titleH = boxH * 0.58f;
        if (_fmtTitle != null)
            ctx.DrawText(title, _fmtTitle, new Rect(left + boxW * 0.10f, top + 2f * u, boxW * 0.80f, titleH - 2f * u),
                Set(new Color4(1f, 0.94f, 0.78f, alpha)));
        if (_fmtSub != null && !string.IsNullOrEmpty(sub))
            ctx.DrawText(sub, _fmtSub, new Rect(left + boxW * 0.10f, top + titleH - 4f * u, boxW * 0.80f, boxH - titleH + 2f * u),
                Set(Alpha(goldOuter, 0.95f)));
    }

    internal void DrawBreakthroughBanner(ID2D1DeviceContext ctx, in RectF screen, int realmIndex, float alpha, float uiUnit)
        => _cultRender.DrawBreakthroughBanner(ctx, screen, realmIndex, alpha, uiUnit);

    internal void DrawGlyph(ID2D1DeviceContext ctx, string text, Vector2 center, Color4 col)
    {
        if (_fmtSeal == null || string.IsNullOrEmpty(text)) return;
        float half = 80f * MathF.Max(_fmtUnit, 0.01f);
        ctx.DrawText(text, _fmtSeal, new Rect(center.X - half, center.Y - half, half * 2f, half * 2f), Set(col));
    }

    internal void DrawSpark(ID2D1DeviceContext ctx, Vector2 pos, float size, Color4 col, bool petal, float phase)
    {
        if (petal)
        {
            var saved = ctx.Transform;
            ctx.Transform = Matrix3x2.CreateRotation(phase * 1.4f, pos) * saved;
            ctx.FillEllipse(new Ellipse(pos, size * 1.3f, size * 0.55f), Set(col));
            ctx.Transform = saved;
            return;
        }
        ctx.DrawLine(new Vector2(pos.X - size, pos.Y), new Vector2(pos.X + size, pos.Y), Set(col), MathF.Max(1f, size * 0.45f));
        ctx.DrawLine(new Vector2(pos.X, pos.Y - size), new Vector2(pos.X, pos.Y + size), Set(col), MathF.Max(1f, size * 0.45f));
        ctx.FillEllipse(new Ellipse(pos, size * 0.45f, size * 0.45f), Set(col));
        ctx.DrawLine(new Vector2(pos.X - size * 0.45f, pos.Y - size * 0.45f),
            new Vector2(pos.X + size * 0.45f, pos.Y + size * 0.45f), Set(Alpha(col, 0.45f)), MathF.Max(1f, size * 0.22f));
        ctx.DrawLine(new Vector2(pos.X - size * 0.45f, pos.Y + size * 0.45f),
            new Vector2(pos.X + size * 0.45f, pos.Y - size * 0.45f), Set(Alpha(col, 0.45f)), MathF.Max(1f, size * 0.22f));
    }

    // =====================================================================
    //  3. 三花聚顶 2.0 史诗特效
    // =====================================================================
    internal void RenderThreeFlowersFinale(ID2D1DeviceContext ctx, NoiseMeterSession session, in RectF screen, float uiUnit)
    {
        if (!EnsureCtx(ctx)) return;
        float t = session.Logic.FinaleTimeSec;
        if (t < 0f || t > FinaleSec) return;
        EnsureFormats(uiUnit);
        float fade = t <= 5.8f ? 1f : Math.Clamp(1f - (t - 5.8f) / 1.7f, 0f, 1f);
        if (fade <= 0.002f) return;
        int stages = Math.Clamp(session.Logic.FinaleStageCount, 0, 3);
        float w = screen.MaxX - screen.MinX, h = screen.MaxY - screen.MinY;
        float u = MathF.Max(uiUnit, 0.01f);
        float cx = (screen.MinX + screen.MaxX) * 0.5f, cy = screen.MinY + h * 0.40f;
        float r = MathF.Min(w, h) * 0.11f;
        DrawCinematicVeil(ctx, screen, fade * Math.Clamp(t / 0.5f, 0f, 1f));
        if (t <= 2.0f && stages > 0)
        {
            float rise = Math.Clamp(t / 1.6f, 0f, 1f);
            float ribbonFade = t <= 1.7f ? 1f : Math.Clamp(1f - (t - 1.7f) / 0.3f, 0f, 1f);
            DrawSpiritRibbons(ctx, screen, cx, cy, r, stages, t, rise, fade * ribbonFade, u);
        }
        float bloomIn = Math.Clamp((t - 1.4f) / 0.6f, 0f, 1f);
        float bloomAlpha = bloomIn * fade;
        if (bloomAlpha <= 0.002f) return;
        if (stages == 3)
        {
            DrawPillar(ctx, screen, cx, cy, r, t, bloomAlpha * Math.Clamp((t - 1.2f) / 0.8f, 0f, 1f), u);
            DrawDoubleDaoRings(ctx, cx, cy, r, t, bloomAlpha, u);
        }
        for (int slot = 0; slot < 3; slot++)
        {
            Vector2 pos = FlowerSlotCenter(cx, cy, r, slot);
            if (slot < stages) DrawEpicLotus(ctx, pos, r * (slot == 2 ? 0.96f : 0.84f), FlowerColors[slot], t, bloomAlpha, u, slot);
            else DrawSilverBud(ctx, pos, r * 0.58f, bloomAlpha, u);
        }
        if (stages == 3) DrawGoldParticles(ctx, screen, cx, cy, r, t, bloomAlpha, u);
        DrawFinaleBanner(ctx, screen, NoiseEffectStyle.ThreeFlowers, stages, bloomAlpha, uiUnit, false);
        if (session.Logic.LastBreakthroughRealm >= 0)
            _cultRender.DrawBreakthroughBanner(ctx, screen, session.Logic.LastBreakthroughRealm, bloomAlpha, uiUnit);
    }

    private static Vector2 FlowerSlotCenter(float cx, float cy, float r, int slot)
        => slot == 0 ? new Vector2(cx - r * 1.30f, cy + r * 0.62f)
         : slot == 1 ? new Vector2(cx + r * 1.30f, cy + r * 0.62f)
         : new Vector2(cx, cy - r * 1.02f);

    private static Vector2 Cubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float m = 1f - t, a = m * m * m, b = 3f * m * m * t, c = 3f * m * t * t, d = t * t * t;
        return new Vector2(a * p0.X + b * p1.X + c * p2.X + d * p3.X, a * p0.Y + b * p1.Y + c * p2.Y + d * p3.Y);
    }

    private void DrawSpiritRibbons(ID2D1DeviceContext ctx, in RectF screen, float cx, float cy, float r,
        int stages, float t, float rise, float alpha, float u)
    {
        float w = screen.MaxX - screen.MinX;
        for (int i = 0; i < stages; i++)
        {
            Color4 col = FlowerColors[i];
            Vector2 p3 = FlowerSlotCenter(cx, cy, r, i);
            Vector2 p0 = new(cx + (i - 1) * w * 0.13f, screen.MaxY + r * 0.35f);
            Vector2 p1 = new(cx + (i - 1) * w * 0.19f, screen.MaxY - (screen.MaxY - cy) * 0.32f);
            Vector2 p2 = new(cx + (i - 1) * r * 2.7f + MathF.Sin(i * 1.9f) * r * 0.9f, cy + r * 2.15f);
            const int segs = 24;
            Vector2 prev = Cubic(p0, p1, p2, p3, 0f);
            for (int k = 1; k <= segs; k++)
            {
                float a = rise * k / segs;
                Vector2 cur = Cubic(p0, p1, p2, p3, a);
                if (a > 0.001f)
                {
                    ctx.DrawLine(prev, cur, Set(Alpha(col, alpha * 0.26f)), MathF.Max(2f, 11f * u));
                    ctx.DrawLine(prev, cur, Set(Alpha(Lerp(col, White, 0.55f), alpha * 0.72f)), MathF.Max(1.2f, 3.0f * u));
                    ctx.DrawLine(prev, cur, Set(Alpha(White, alpha * 0.65f)), MathF.Max(0.8f, 1.2f * u));
                }
                prev = cur;
            }
            for (int d = 0; d < 5; d++)
            {
                float da = Math.Clamp((t * 0.52f + d * 0.19f + i * 0.13f) % 1f, 0f, 1f) * rise;
                if (da <= 0.01f) continue;
                Vector2 dp = Cubic(p0, p1, p2, p3, da);
                float sz = MathF.Max(1.4f * u, (3.2f + 2.2f * MathF.Sin(t * 4f + d)) * u);
                ctx.FillEllipse(new Ellipse(dp, sz * 2.2f, sz * 2.2f), Set(Alpha(col, alpha * 0.30f)));
                ctx.FillEllipse(new Ellipse(dp, sz, sz), Set(Alpha(Lerp(col, White, 0.65f), alpha * 0.92f)));
            }
            ctx.FillEllipse(new Ellipse(p3, r * 0.18f, r * 0.18f), Set(Alpha(Lerp(col, White, 0.5f), alpha * 0.45f)));
        }
    }

    private void DrawPillar(ID2D1DeviceContext ctx, in RectF screen, float cx, float cy, float r,
        float t, float alpha, float u)
    {
        if (_gradPillar == null) return;
        float pw = r * 3.0f, left = cx - pw * 0.5f, right = cx + pw * 0.5f;
        float top = screen.MinY, bottom = cy + r * 1.35f;
        if (bottom <= top) return;
        _gradPillar.StartPoint = new Vector2(left, top); _gradPillar.EndPoint = new Vector2(right, top);
        const int bands = 16;
        for (int i = 0; i < bands; i++)
        {
            float f0 = i / (float)bands, f1 = (i + 1) / (float)bands;
            float y0 = top + (bottom - top) * f0, y1 = top + (bottom - top) * f1;
            float k = (f0 + f1) * 0.5f;
            float pulse = 0.86f + 0.14f * MathF.Sin(t * 2.4f + k * 3f);
            _gradPillar.Opacity = alpha * (0.15f + 0.85f * k * k) * pulse;
            ctx.FillRectangle(new RawRectF(left, y0, right, y1 + 0.5f), _gradPillar);
        }
    }

    private void DrawDoubleDaoRings(ID2D1DeviceContext ctx, float cx, float cy, float r, float t, float alpha, float u)
    {
        var c = new Vector2(cx, cy);
        float pulse = 0.78f + 0.22f * MathF.Sin(t * 2.2f);
        float r1 = r * 2.25f, r2 = r * 1.72f;
        ctx.DrawEllipse(new Ellipse(c, r1, r1), Set(Alpha(Lerp(Gold, White, 0.25f), alpha * 0.34f * pulse)), MathF.Max(1.5f, 2.2f * u));
        ctx.DrawEllipse(new Ellipse(c, r1 * 1.10f, r1 * 1.10f), Set(Alpha(Gold, alpha * 0.15f * pulse)), MathF.Max(1f, 1.2f * u));
        ctx.DrawEllipse(new Ellipse(c, r2, r2), Set(Alpha(Lerp(Gold, White, 0.15f), alpha * 0.26f * pulse)), MathF.Max(1f, 1.4f * u));
        float rot1 = t * 0.35f;
        for (int k = 0; k < 24; k++)
        {
            float ang = rot1 + k * MathF.PI * 2f / 24f;
            bool longTick = (k & 1) == 0;
            float outer = r1 * (longTick ? 1.12f : 1.07f);
            var a = new Vector2(cx + MathF.Cos(ang) * r1, cy + MathF.Sin(ang) * r1);
            var b = new Vector2(cx + MathF.Cos(ang) * outer, cy + MathF.Sin(ang) * outer);
            ctx.DrawLine(a, b, Set(Alpha(Gold, alpha * (longTick ? 0.38f : 0.24f) * pulse)),
                MathF.Max(1f, (longTick ? 1.8f : 1.1f) * u));
        }
        float rot2 = -t * 0.5f;
        for (int k = 0; k < 8; k++)
        {
            float a0 = rot2 + k * MathF.PI * 2f / 8f, a1 = rot2 + (k + 3) * MathF.PI * 2f / 8f;
            Vector2 p0 = new(cx + MathF.Cos(a0) * r2, cy + MathF.Sin(a0) * r2);
            Vector2 p1 = new(cx + MathF.Cos(a1) * r2, cy + MathF.Sin(a1) * r2);
            ctx.DrawLine(p0, p1, Set(Alpha(Lerp(Gold, White, 0.3f), alpha * 0.20f * pulse)), MathF.Max(1f, 1.2f * u));
            ctx.FillEllipse(new Ellipse(p0, r * 0.035f, r * 0.035f),
                Set(Alpha(Lerp(Gold, White, 0.4f), alpha * 0.55f * pulse)));
        }
    }

    private void DrawEpicLotus(ID2D1DeviceContext ctx, Vector2 pos, float radius, Color4 color,
        float t, float alpha, float u, int slot)
    {
        if (slot == 2) color = Lerp(color, Gold, 0.20f);
        float pulse = 0.86f + 0.14f * MathF.Sin(t * 2.0f + slot * 1.3f);
        ctx.FillEllipse(new Ellipse(pos, radius * 1.18f, radius * 1.18f), Set(Alpha(color, alpha * 0.09f * pulse)));
        ctx.FillEllipse(new Ellipse(pos, radius * 0.88f, radius * 0.88f), Set(Alpha(color, alpha * 0.18f * pulse)));
        ctx.FillEllipse(new Ellipse(pos, radius * 0.58f, radius * 0.58f), Set(Alpha(Lerp(color, White, 0.16f), alpha * 0.28f * pulse)));
        float rot = t * 0.34f + slot * 0.55f;
        for (int k = 0; k < 12; k++)
        {
            float ang = rot + k * MathF.PI * 2f / 12f;
            FillPetal(ctx, pos, ang, radius * 1.00f, radius * 0.42f, Alpha(Lerp(color, White, 0.12f), alpha * 0.50f));
        }
        for (int k = 0; k < 8; k++)
        {
            float ang = -rot * 1.35f + (k + 0.5f) * MathF.PI * 2f / 8f;
            FillPetal(ctx, pos, ang, radius * 0.82f, radius * 0.44f, Alpha(Lerp(color, White, 0.34f), alpha * 0.72f));
        }
        for (int k = 0; k < 6; k++)
        {
            float ang = rot * 1.6f + slot + k * MathF.PI * 2f / 6f;
            FillPetal(ctx, pos, ang, radius * 0.58f, radius * 0.34f, Alpha(Lerp(color, White, 0.70f), alpha * 0.88f));
        }
        ctx.FillEllipse(new Ellipse(pos, radius * 0.36f, radius * 0.36f), Set(Alpha(Gold, alpha * 0.16f)));
        ctx.FillEllipse(new Ellipse(pos, radius * 0.21f, radius * 0.21f), Set(Alpha(Gold, alpha * 0.52f)));
        ctx.FillEllipse(new Ellipse(pos, radius * 0.11f, radius * 0.11f), Set(Alpha(Lerp(Gold, White, 0.55f), alpha * 0.96f)));
        float sr = radius * 0.32f;
        for (int k = 0; k < 8; k++)
        {
            float ang = rot * 2f + k * MathF.PI * 2f / 8f;
            var a = new Vector2(pos.X + MathF.Cos(ang) * radius * 0.13f, pos.Y + MathF.Sin(ang) * radius * 0.13f);
            var b = new Vector2(pos.X + MathF.Cos(ang) * sr, pos.Y + MathF.Sin(ang) * sr);
            ctx.DrawLine(a, b, Set(Alpha(Lerp(Gold, White, 0.4f), alpha * 0.55f)), MathF.Max(1f, 1.2f * u));
            ctx.FillEllipse(new Ellipse(b, MathF.Max(1f, radius * 0.045f), MathF.Max(1f, radius * 0.045f)),
                Set(Alpha(Lerp(Gold, White, 0.65f), alpha * 0.85f)));
        }
    }

    private void DrawSilverBud(ID2D1DeviceContext ctx, Vector2 pos, float radius, float alpha, float u)
    {
        ctx.FillEllipse(new Ellipse(pos, radius * 1.05f, radius * 1.05f), Set(Alpha(Silver, alpha * 0.06f)));
        FillPetal(ctx, pos, -MathF.PI * 0.5f - 0.48f, radius * 0.96f, radius * 0.36f, Alpha(Silver, alpha * 0.16f));
        FillPetal(ctx, pos, -MathF.PI * 0.5f + 0.48f, radius * 0.96f, radius * 0.36f, Alpha(Silver, alpha * 0.16f));
        FillPetal(ctx, pos, -MathF.PI * 0.5f, radius * 1.18f, radius * 0.46f, Alpha(Silver, alpha * 0.22f));
        FillPetal(ctx, pos, -MathF.PI * 0.5f, radius * 0.82f, radius * 0.28f, Alpha(Lerp(Silver, White, 0.4f), alpha * 0.30f));
        ctx.FillEllipse(new Ellipse(pos, radius * 0.22f, radius * 0.26f), Set(Alpha(Silver, alpha * 0.20f)));
        ctx.DrawLine(new Vector2(pos.X, pos.Y + radius * 0.55f), new Vector2(pos.X, pos.Y + radius * 1.0f),
            Set(Alpha(Silver, alpha * 0.35f)), MathF.Max(1f, 1.4f * u));
    }

    private void DrawGoldParticles(ID2D1DeviceContext ctx, in RectF screen, float cx, float cy, float r,
        float t, float alpha, float u)
    {
        float w = screen.MaxX - screen.MinX, h = screen.MaxY - screen.MinY;
        for (int i = 0; i < ParticleCount; i++)
        {
            Particle p = _particles[i];
            float cycle = (p.A + t * 0.16f * p.C) % 1f;
            float edge = MathF.Sin(cycle * MathF.PI);
            float a = alpha * (0.16f + 0.72f * edge);
            if (a <= 0.01f) continue;
            float px = cx + (p.B - 0.5f) * w * 0.88f + MathF.Sin(t * 1.1f + i * 1.7f) * r * 0.32f;
            float py = screen.MinY + h * 0.06f + cycle * h * 0.78f;
            float size = MathF.Max(2f * u, (3.5f + p.D * 7.5f) * u * (0.35f + 0.65f * edge));
            FillPetal(ctx, new Vector2(px, py), t * (0.8f + p.C) + i * 1.13f, size * 1.8f, size * 0.82f,
                Alpha(Lerp(Gold, White, 0.28f), a));
        }
        for (int c = 0; c < 4; c++)
        {
            float sx = (c & 1) == 0 ? screen.MinX + 52f * u : screen.MaxX - 52f * u;
            float sy = c < 2 ? screen.MinY + 52f * u : screen.MaxY - 52f * u;
            float pulse = 0.6f + 0.4f * MathF.Sin(t * 2.6f + c * 1.6f);
            var pos = new Vector2(sx, sy);
            ctx.FillEllipse(new Ellipse(pos, 20f * u * pulse, 20f * u * pulse), Set(Alpha(Gold, alpha * 0.08f)));
            DrawSpark(ctx, pos, 11f * u * pulse, Alpha(Lerp(Gold, White, 0.55f), alpha * 0.82f), false, t + c);
        }
        for (int i = 0; i < 30; i++)
        {
            Particle p = _particles[(i * 5) % ParticleCount];
            float rise = (t * (0.14f + 0.12f * p.D) + p.A) % 1f;
            float a = alpha * (1f - rise) * 0.55f;
            if (a <= 0.01f) continue;
            float px = cx + (p.B - 0.5f) * w * 0.78f + MathF.Sin(t * 0.8f + i * 1.9f) * r * 0.35f;
            float py = screen.MaxY - rise * h * 0.72f;
            float sz = MathF.Max(1.2f * u, 2.6f * u * (1f - 0.5f * rise));
            var pos = new Vector2(px, py);
            ctx.FillEllipse(new Ellipse(pos, sz * 2.2f, sz * 2.2f), Set(Alpha(Gold, a * 0.22f)));
            ctx.FillEllipse(new Ellipse(pos, sz, sz), Set(Alpha(Lerp(Gold, White, 0.45f), a)));
        }
    }

    // =====================================================================
    //  4. 五气朝元 2.0 史诗特效（委托独立 NoiseMeterFiveVfx）
    // =====================================================================
    internal void RenderFiveElementsFinale(ID2D1DeviceContext ctx, NoiseMeterSession session, in RectF screen, float uiUnit)
    {
        if (!EnsureCtx(ctx)) return;
        float t = session.Logic.FinaleTimeSec;
        if (t < 0f || t > FinaleSec) return;
        EnsureFormats(uiUnit);
        _fiveVfx.Render(ctx, session, screen, uiUnit, this);
    }
}
