// [职责] 课堂自习系统 Direct2D 徽章渲染器：宝石级呼吸灯珠徽章、宝石光晕卡片、微型三花/五气，并将弹层渲染委托给 NoisePopoverRender。
// [测试] --noisetest
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using InkLocalization;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
namespace InkEngine;
internal sealed class NoiseMeterRender : IDisposable
{
    private static readonly Color4 White = new(1f, 1f, 1f, 1f);
    private static readonly Color4 RedAlert = new(0.863f, 0.149f, 0.149f, 1f);       // #DC2626
    private static readonly Color4 RedGlow = new(0.937f, 0.267f, 0.267f, 1f);        // #EF4444
    private static readonly Color4 QuietGlow = new(0.133f, 0.773f, 0.369f, 1f);      // #22C55E
    private static readonly Color4 QuietLight = new(0.082f, 0.502f, 0.239f, 1f);     // #15803D
    private static readonly Color4 QuietDark = new(0.290f, 0.871f, 0.502f, 1f);      // #4ADE80
    private static readonly Color4 CautionGlow = new(0.961f, 0.686f, 0.043f, 1f);    // #F59E0B
    private static readonly Color4 CautionLight = new(0.706f, 0.325f, 0.035f, 1f);   // #B45309
    private static readonly Color4 CautionDark = new(0.984f, 0.749f, 0.141f, 1f);    // #FBBF24
    private static readonly Color4 BreakGlow = new(0.220f, 0.741f, 0.973f, 1f);      // #38BDF8
    private static readonly Color4 BreakLight = new(0.008f, 0.518f, 0.780f, 1f);     // #0284C7
    private static readonly Color4 BreakDark = new(0.220f, 0.741f, 0.973f, 1f);      // #38BDF8
    private static readonly Color4 Gold = new(0.961f, 0.761f, 0.220f, 1f);
    private static readonly Color4 LectureGlow = new(0.388f, 0.400f, 0.945f, 1f); // #6366F1
    private static readonly Color4 LectureDark = new(0.647f, 0.706f, 0.988f, 1f); // #A5B4FC
    private static readonly Color4 LectureLight = new(0.310f, 0.275f, 0.898f, 1f); // #4F46E5
    private static readonly Color4[] FlowerColors =
    {
        new(0.063f, 0.725f, 0.506f, 1f), new(0.961f, 0.620f, 0.043f, 1f), new(0.659f, 0.333f, 0.969f, 1f),
    };
    private static readonly Color4[] OrbColors =
    {
        new(0.133f, 0.773f, 0.369f, 1f), new(0.937f, 0.267f, 0.267f, 1f), new(0.918f, 0.702f, 0.031f, 1f),
        new(0.886f, 0.910f, 0.941f, 1f), new(0.220f, 0.741f, 0.973f, 1f),
    };
    private static readonly float[] HaloInflate = { 10f, 6.5f, 3.5f, 1.5f };
    private static readonly float[] HaloAlpha = { 0.035f, 0.065f, 0.11f, 0.17f };
    private ID2D1DeviceContext _boundCtx;
    private ID2D1SolidColorBrush _brush;
    private readonly NoisePopoverRender _popoverRender = new();
    private readonly Dictionary<(int Px, bool Bold), IDWriteTextFormat> _formats = new();
    private readonly Dictionary<(string Text, int Px, bool Bold), float> _widths = new();
    private bool EnsureCtx(ID2D1DeviceContext ctx)
    { if (ctx == null) return false; if (ReferenceEquals(_boundCtx, ctx) && _brush != null) return true; ReleaseDevice(); _boundCtx = ctx; _brush = ctx.CreateSolidColorBrush(White, null); return true; }
    private void ReleaseDevice()
    {
        foreach (var kv in _formats) kv.Value?.Dispose();
        _formats.Clear(); _widths.Clear(); _brush?.Dispose(); _brush = null; _boundCtx = null;
    }
    public void Dispose() { _popoverRender.Dispose(); ReleaseDevice(); }
    private IDWriteTextFormat Fmt(float px, bool bold)
    {
        int k = Math.Max(8, (int)MathF.Round(px)); var key = (Px: k, Bold: bold);
        if (_formats.TryGetValue(key, out var f)) return f;
        var dw = Gfx.WriteFactory; if (dw == null) return null;
        f = dw.CreateTextFormat(Loc.FontFamily, null, bold ? FontWeight.Bold : FontWeight.Normal,
            FontStyle.Normal, FontStretch.Normal, k, Loc.LocaleName);
        _formats[key] = f; return f;
    }
    private float Measure(string s, float px, bool bold)
    {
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
    private void Text(ID2D1DeviceContext ctx, string s, in RectF r, float px, Color4 col, bool bold = false,
        TextAlignment align = TextAlignment.Leading)
    { if (!string.IsNullOrEmpty(s)) TextRaw(ctx, Loc.Tr(s), r, px, col, bold, align); }
    private void TextRaw(ID2D1DeviceContext ctx, string s, in RectF r, float px, Color4 col, bool bold = false,
        TextAlignment align = TextAlignment.Leading)
    {
        if (string.IsNullOrEmpty(s) || r.IsEmpty) return;
        var fmt = Fmt(px, bold); if (fmt == null) return;
        fmt.TextAlignment = align; fmt.ParagraphAlignment = ParagraphAlignment.Center; _brush.Color = col;
        ctx.DrawText(s, fmt, new Rect(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY), _brush);
    }
    private void TextIn(ID2D1DeviceContext ctx, string s, in RectF r, float px, Color4 col, bool bold,
        float padX, bool raw = false)
    {
        var inner = new RectF { MinX = r.MinX + padX, MinY = r.MinY, MaxX = r.MaxX - padX, MaxY = r.MaxY };
        if (raw) TextRaw(ctx, s, inner, px, col, bold, TextAlignment.Center);
        else Text(ctx, s, inner, px, col, bold, TextAlignment.Center);
    }
    private void FillRound(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c)
    {
        if (r.IsEmpty) return;
        float rad = MathF.Max(0f, MathF.Min(radius, MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY) * 0.5f));
        _brush.Color = c; ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), _brush);
    }
    private void StrokeRound(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c, float th)
    {
        if (r.IsEmpty) return;
        float rad = MathF.Max(0f, MathF.Min(radius, MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY) * 0.5f));
        _brush.Color = c; ctx.DrawRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), _brush, th);
    }
    private void FillEllipse(ID2D1DeviceContext ctx, Vector2 c, float rx, float ry, Color4 col)
    { _brush.Color = col; ctx.FillEllipse(new Ellipse(c, rx, ry), _brush); }
    private void StrokeEllipse(ID2D1DeviceContext ctx, Vector2 c, float rx, float ry, Color4 col, float th)
    { _brush.Color = col; ctx.DrawEllipse(new Ellipse(c, rx, ry), _brush, th); }
    private void FillRotatedEllipse(ID2D1DeviceContext ctx, Vector2 center, float angle, float offset,
        float rx, float ry, Color4 col)
    {
        var saved = ctx.Transform; ctx.Transform = Matrix3x2.CreateRotation(angle, center) * saved;
        FillEllipse(ctx, new Vector2(center.X + offset, center.Y), rx, ry, col); ctx.Transform = saved;
    }
    private void StrokeRotatedEllipse(ID2D1DeviceContext ctx, Vector2 center, float angle, float offset,
        float rx, float ry, Color4 col, float th)
    {
        var saved = ctx.Transform; ctx.Transform = Matrix3x2.CreateRotation(angle, center) * saved;
        StrokeEllipse(ctx, new Vector2(center.X + offset, center.Y), rx, ry, col, th); ctx.Transform = saved;
    }
    private static Color4 Solid(Color4 c) => new(c.R, c.G, c.B, 1f);
    private static Color4 Lerp(Color4 a, Color4 b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Color4(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
    }
    private static Color4 WithAlpha(Color4 c, float a) => new(c.R, c.G, c.B, Math.Clamp(c.A * a, 0f, 1f));
    private static float RelLum(Color4 c) => 0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B;
    private static RectF ScreenRect(InkEngine engine) => new()
    {
        MinX = engine._virtualX, MinY = engine._virtualY,
        MaxX = engine._virtualX + engine._virtualW, MaxY = engine._virtualY + engine._virtualH,
    };
    // =====================================================================
    //  渲染入口
    // =====================================================================
    internal void RenderChrome(ID2D1DeviceContext ctx, InkEngine engine, in RectF clipScreen)
    {
        var session = engine.NoiseMeter;
        if (!session.Open || !EnsureCtx(ctx)) return;
        var theme = engine.FloatingTheme;
        var screen = ScreenRect(engine);
        var badge = session.BadgeRectNow(engine);
        float u = MathF.Max(engine.UiUnit, 0.01f);
        bool dark = RelLum(theme.Panel) < 0.35f;
        if (clipScreen.Intersects(badge.Inflate(28f * u)))
            DrawBadge(ctx, session, theme, badge, u, dark, session.WallpaperVisibleNow(engine));
        if (session.PopoverOpen)
        {
            var rects = NoiseMeterLayout.BuildPopover(screen, badge, u, session.ActiveTab,
                session.Logic.Config.ScheduleMode, session.ShowSystemMicActionNow, session.Logic.Config.IsMinimalMode);
            if (clipScreen.Intersects(rects.Popover.Inflate(28f * u)))
                _popoverRender.DrawPopover(ctx, session, theme, rects, u, dark, engine.NowMs);
        }
    }
    // =====================================================================
    //  角落分贝徽章
    // =====================================================================
    private void DrawBadge(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF badge, float u, bool dark, bool fullscreen)
    {
        var logic = session.Logic;
        float alert = LectureState(session) ? 0f : Math.Clamp(logic.AlertAnim, 0f, 1f);
        DrawBadgeGlows(ctx, session, badge, u);
        DrawBadgeCard(ctx, session, theme, badge, u, dark, alert);
        DrawBadgeTop(ctx, session, theme, badge, u, dark, alert);
        DrawBadgeBottom(ctx, session, theme, badge, u, dark, alert);
        DrawFullscreenButton(ctx, badge, u, dark, alert, fullscreen);
        if (session.ShowResizeGrip) DrawResizeGrip(ctx, badge, u, alert);
    }
    private static bool BreakState(NoiseMeterSession session)
        => session.Logic.Config.EffectStyle != NoiseEffectStyle.None
           && session.Logic.Phase == NoiseSessionPhase.Break;
    private static bool LectureState(NoiseMeterSession session)
        => session.Logic.LectureActive && !session.Logic.Paused && !BreakState(session) && ProblemText(session) == null;
    private static float Breath(float phase, float period)
        => 0.25f + 0.75f * (0.5f + 0.5f * MathF.Sin(phase * 2f * MathF.PI / period));
    private void DrawHaloLayers(ID2D1DeviceContext ctx, in RectF badge, float rad, float u, Color4 col, float scale)
    {
        if (scale <= 0.002f) return;
        for (int i = 0; i < HaloInflate.Length; i++)
        { float inf = HaloInflate[i] * u; FillRound(ctx, badge.Inflate(inf), rad + inf, WithAlpha(col, HaloAlpha[i] * scale)); }
    }
    private void DrawBadgeGlows(ID2D1DeviceContext ctx, NoiseMeterSession session, in RectF badge, float u)
    {
        if (ProblemText(session) != null) return;
        var logic = session.Logic;
        float alert = Math.Clamp(logic.AlertAnim, 0f, 1f);
        float rad = 12f * u;
        if (alert > 0.01f)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(logic.BreathPhase * 2f * MathF.PI / 0.95f);
            DrawHaloLayers(ctx, badge, rad, u, RedGlow, Math.Clamp(pulse * alert * 1.35f, 0f, 1f));
        }
        if (alert >= 0.999f) return;
        bool lecture = LectureState(session), breakState = BreakState(session);
        bool caution = !lecture && !breakState && logic.Zone == NoiseZone.Caution;
        Color4 glow = lecture ? LectureGlow : breakState ? BreakGlow : caution ? CautionGlow : QuietGlow;
        float period = lecture ? 2.4f : breakState ? 3.6f : caution ? 1.5f : 3.2f;
        float breath = Breath(logic.BreathPhase, period);
        DrawHaloLayers(ctx, badge, rad, u, glow, breath * (1f - alert));
    }
    private void DrawBadgeCard(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF badge, float u, bool dark, float alert)
    {
        float rad = 12f * u;
        if (theme.Shadow != null)
            foreach (var sh in theme.Shadow)
            {
                var sr = new RectF
                {
                    MinX = badge.MinX - sh.Inflate * u, MinY = badge.MinY + sh.Dy * u - sh.Inflate * u,
                    MaxX = badge.MaxX + sh.Inflate * u, MaxY = badge.MaxY + sh.Dy * u + sh.Inflate * u,
                };
                FillRound(ctx, sr, rad + sh.Inflate * u, sh.Color);
            }
        Color4 bg = Lerp(Solid(theme.Panel), RedAlert, alert); FillRound(ctx, badge, rad, bg);
        if (ProblemText(session) != null)
        {
            StrokeRound(ctx, badge, rad, new Color4(theme.PanelBorder.R, theme.PanelBorder.G, theme.PanelBorder.B, 0.9f),
                MathF.Max(1f, u));
            return;
        }
        var logic = session.Logic;
        bool lecture = LectureState(session), breakState = BreakState(session);
        bool caution = !lecture && !breakState && logic.Zone == NoiseZone.Caution;
        Color4 glow = lecture ? LectureGlow : breakState ? BreakGlow : caution ? CautionGlow : QuietGlow;
        float period = lecture ? 2.4f : breakState ? 3.6f : caution ? 1.5f : 3.2f;
        float breath = Breath(logic.BreathPhase, period);
        if (alert > 0.01f)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(logic.BreathPhase * 2f * MathF.PI / 0.95f);
            glow = Lerp(glow, White, alert);
            breath = breath + (0.5f + 0.5f * pulse - breath) * alert;
        }
        Color4 border = alert > 0.5f ? WithAlpha(White, 0.42f) : WithAlpha(glow, 0.32f + 0.58f * breath);
        float th = alert > 0.5f ? MathF.Max(1f, u) : MathF.Max(1f, (1.5f + 0.7f * breath) * u);
        StrokeRound(ctx, badge, rad, border, th);
        Color4 sheen = WithAlpha(glow, 0.07f * breath);
        var glass = new RectF
        {
            MinX = badge.MinX + 12f * u, MinY = badge.MinY + 3f * u,
            MaxX = badge.MaxX - 12f * u, MaxY = badge.MinY + 5.2f * u,
        };
        FillRound(ctx, glass, 1.1f * u, sheen);
    }
    private static string ProblemText(NoiseMeterSession session)
    {
        var logic = session.Logic;
        if (logic.Paused) return Loc.Tr("已暂停");
        if (session.HasSimulatedSample) return null;
        var status = session.EffectiveCaptureStatus;
        if (status == NoiseCaptureStatus.AccessDenied) return Loc.Tr("无麦权限");
        if (status == NoiseCaptureStatus.NoDevice) return Loc.Tr("无麦克风");
        if (status == NoiseCaptureStatus.DeviceLost) return Loc.Tr("麦克风已断开");
        if (status == NoiseCaptureStatus.Error) return Loc.Tr("麦克风异常");
        if (status == NoiseCaptureStatus.Stopped) return Loc.Tr("未在监测");
        return null;
    }
    private void DrawBadgeTop(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF badge, float u, bool dark, float alert)
    {
        var logic = session.Logic;
        float w = badge.MaxX - badge.MinX, h = badge.MaxY - badge.MinY;
        string problem = ProblemText(session);
        float pad = MathF.Max(8f * u, h * 0.10f);
        if (problem != null)
        {
            DrawProblemTop(ctx, session, theme, badge, u, problem);
            return;
        }
        bool energyStyle = logic.Config.EffectStyle != NoiseEffectStyle.None;
        bool lecture = LectureState(session), breakState = BreakState(session);
        bool caution = !lecture && !breakState && logic.Zone == NoiseZone.Caution;
        Color4 textCol = lecture ? (dark ? LectureDark : LectureLight)
            : breakState ? (dark ? BreakDark : BreakLight)
            : caution ? (dark ? CautionDark : CautionLight) : (dark ? QuietDark : QuietLight);
        Color4 glowCol = lecture ? LectureGlow : breakState ? BreakGlow : caution ? CautionGlow : QuietGlow;
        textCol = Lerp(textCol, White, alert);
        glowCol = Lerp(glowCol, White, alert * 0.5f);
        float period = lecture ? 2.4f : breakState ? 3.6f : caution ? 1.5f : 3.2f;
        float breath = Breath(logic.BreathPhase, period);
        if (alert > 0.01f)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(logic.BreathPhase * 2f * MathF.PI / 0.95f);
            breath = breath + (0.5f + 0.5f * pulse - breath) * alert;
        }
        DrawLedBead(ctx, badge, h, glowCol, breath, alert);
        float numPx = MathF.Max(16f, h * (energyStyle ? 0.42f : 0.46f));
        float dbPx = MathF.Max(9f, h * 0.16f);
        string db = logic.DisplayDb.ToString(CultureInfo.InvariantCulture);
        float gap = MathF.Max(1.5f * u, numPx * 0.05f);
        float centerX = badge.MinX + w * 0.435f;
        float rightEdge = NoiseMeterLayout.FullscreenButtonRect(badge, u).MinX - 4f * u;
        float timerLeft = BadgeTimerLeft(session, u, h, breakState, rightEdge);
        float beadR = MathF.Max(2.8f * h / 78f, h * 0.065f);
        float leftLimit = badge.MinX + h * 0.255f + beadR + 3f * u, rightLimit = timerLeft - 4f * u;
        float numW = Measure(db, numPx, true), unitW = Measure("dB", dbPx, true);
        float total = numW + gap + unitW, avail = MathF.Max(8f * u, rightLimit - leftLimit);
        bool showUnit = !lecture && !breakState;
        if (!showUnit)
        {
            numPx = MathF.Max(10f, numPx * MathF.Min(1f, avail / MathF.Max(1f, numW)) * 0.98f);
            numW = Measure(db, numPx, true); total = numW;
        }
        else if (total > avail)
        {
            if (avail / MathF.Max(1f, numW) < 0.82f)
            {
                showUnit = false;
                numPx = MathF.Max(10f, numPx * MathF.Min(1f, avail / MathF.Max(1f, numW)) * 0.98f);
                numW = Measure(db, numPx, true); total = numW;
            }
            else
            {
                float fit = MathF.Min(1f, avail / total) * 0.98f;
                numPx = MathF.Max(10f, numPx * fit); dbPx = MathF.Max(8f, dbPx * fit);
                gap = MathF.Max(1.2f * u, numPx * 0.05f);
                numW = Measure(db, numPx, true); unitW = Measure("dB", dbPx, true);
                total = numW + gap + unitW;
            }
        }
        float leftX = Math.Clamp(centerX - total * 0.5f, leftLimit, MathF.Max(leftLimit, rightLimit - total));
        float numTop = badge.MinY + 5f * u;
        float numBottom = badge.MinY + (energyStyle ? h * 0.66f : h * 0.82f);
        var numberRect = new RectF
        {
            MinX = leftX - 4f * u, MinY = numTop, MaxX = leftX + numW + 0.5f, MaxY = numBottom,
        };
        TextRaw(ctx, db, numberRect, numPx, textCol, true, TextAlignment.Trailing);
        if (showUnit)
        {
            var unitRect = new RectF
            {
                MinX = leftX + numW + gap, MinY = numBottom - dbPx * 1.55f,
                MaxX = leftX + numW + gap + unitW + 8f * u, MaxY = numBottom - 2f * u,
            };
            TextRaw(ctx, "dB", unitRect, dbPx, WithAlpha(textCol, 0.9f), true, TextAlignment.Leading);
        }
        DrawBadgeTimer(ctx, session, theme, badge, u, h, dark, alert, breakState);
    }
    private void DrawProblemTop(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF badge, float u, string problem)
    {
        var logic = session.Logic;
        float h = badge.MaxY - badge.MinY;
        float pad = MathF.Max(8f * u, h * 0.10f);
        Color4 muted = WithAlpha(theme.TextMuted, 0.85f);
        float iconR = MathF.Max(5f * u, h * 0.13f);
        var ic = new Vector2(badge.MinX + pad + iconR, badge.MinY + h * 0.42f);
        StrokeEllipse(ctx, ic, iconR, iconR, muted, MathF.Max(1.2f, 1.5f * u));
        if (logic.Paused)
        {
            float bw = MathF.Max(1.5f, iconR * 0.26f), bh = iconR * 0.85f;
            FillRound(ctx, new RectF { MinX = ic.X - iconR * 0.34f - bw, MinY = ic.Y - bh * 0.5f,
                MaxX = ic.X - iconR * 0.34f, MaxY = ic.Y + bh * 0.5f }, bw * 0.5f, muted);
            FillRound(ctx, new RectF { MinX = ic.X + iconR * 0.34f, MinY = ic.Y - bh * 0.5f,
                MaxX = ic.X + iconR * 0.34f + bw, MaxY = ic.Y + bh * 0.5f }, bw * 0.5f, muted);
        }
        else
        {
            TextRaw(ctx, "!", new RectF { MinX = ic.X - iconR, MinY = ic.Y - iconR,
                MaxX = ic.X + iconR, MaxY = ic.Y + iconR }, iconR * 1.5f, muted, true, TextAlignment.Center);
        }
        var numRect = new RectF { MinX = badge.MinX + pad * 2f + iconR * 2f, MinY = badge.MinY + h * 0.08f,
            MaxX = badge.MaxX - pad, MaxY = badge.MinY + h * 0.66f };
        TextRaw(ctx, "--", numRect, MathF.Max(16f, h * 0.42f), muted, true, TextAlignment.Center);
        var msgRect = new RectF { MinX = badge.MinX + 4f * u, MinY = badge.MaxY - h * 0.26f,
            MaxX = badge.MaxX - 4f * u, MaxY = badge.MaxY - 4f * u };
        TextRaw(ctx, problem, msgRect, MathF.Max(10f, h * 0.14f), muted, false, TextAlignment.Center);
    }
    private void DrawLedBead(ID2D1DeviceContext ctx, in RectF badge, float h, Color4 glow, float breath, float alert)
    {
        float r = MathF.Max(2.8f * h / 78f, h * 0.065f);
        var c = new Vector2(badge.MinX + h * 0.255f, badge.MinY + h * 0.40f);
        float halo = r * (1.8f + 1.5f * Math.Clamp((breath - 0.25f) / 0.75f, 0f, 1f));
        FillEllipse(ctx, c, halo, halo, WithAlpha(glow, 0.14f * breath));
        FillEllipse(ctx, c, halo * 0.72f, halo * 0.72f, WithAlpha(glow, 0.20f * breath));
        FillEllipse(ctx, c, r * 1.55f, r * 1.55f, WithAlpha(glow, 0.30f * breath));
        Color4 bead = alert >= 0.999f ? White : Lerp(glow, White, 0.16f + 0.10f * breath);
        FillEllipse(ctx, c, r, r, bead);
        FillEllipse(ctx, new Vector2(c.X - r * 0.18f, c.Y - r * 0.18f), r * 0.55f, r * 0.55f,
            WithAlpha(White, 0.14f + 0.26f * breath));
        FillEllipse(ctx, new Vector2(c.X - r * 0.34f, c.Y - r * 0.34f), r * 0.30f, r * 0.30f, WithAlpha(White, 0.94f));
    }
    private float BadgeTimerLeft(NoiseMeterSession session, float u, float h, bool breakState, float rightEdge)
    {
        var logic = session.Logic;
        if (LectureState(session))
        {
            string ltxt = logic.ManualLectureOn ? Loc.Tr("讲题免检")
                : Loc.T("讲题 {0}s", Math.Max(0, (int)MathF.Ceiling(logic.AutoLectureRemainSec)));
            float lpx = MathF.Max(8.5f, h * 0.135f);
            return rightEdge - Measure(ltxt, lpx, true) - 12f * u;
        }
        float rpx = MathF.Max(8.5f, h * (breakState ? 0.125f : 0.145f));
        string text = logic.Config.EffectStyle == NoiseEffectStyle.None
            ? NoisePowerPolicy.FormatElapsed(logic.MinimalElapsedSec)
            : breakState
                ? Loc.T("课间 {0}", FormatTime(logic.ActiveRemainingSeconds))
                : FormatTime(logic.RemainingSeconds);
        float tw = Measure(text, rpx, breakState);
        return breakState ? rightEdge - tw - 14f * u : rightEdge - tw;
    }
    private void DrawBadgeTimer(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF badge, float u, float h, bool dark, float alert, bool breakState)
    {
        var logic = session.Logic;
        var fsBtn = NoiseMeterLayout.FullscreenButtonRect(badge, u);
        float rightEdge = fsBtn.MinX - 4f * u;
        float fsCenterY = (fsBtn.MinY + fsBtn.MaxY) * 0.5f;
        float rpx = MathF.Max(8.5f, h * (breakState ? 0.125f : 0.145f));
        if (LectureState(session))
        {
            string ltxt = logic.ManualLectureOn ? Loc.Tr("讲题免检")
                : Loc.T("讲题 {0}s", Math.Max(0, (int)MathF.Ceiling(logic.AutoLectureRemainSec)));
            float lpx = MathF.Max(8.5f, h * 0.135f), ltw = Measure(ltxt, lpx, true);
            float capH = lpx * 1.6f, ltop = fsCenterY - capH * 0.5f;
            var cap = new RectF { MinX = rightEdge - ltw - 12f * u, MinY = ltop, MaxX = rightEdge, MaxY = ltop + capH };
            FillRound(ctx, cap, capH * 0.5f, WithAlpha(LectureGlow, dark ? 0.24f : 0.16f));
            StrokeRound(ctx, cap, capH * 0.5f, WithAlpha(LectureGlow, 0.62f), MathF.Max(1f, u));
            var lr = new RectF { MinX = cap.MinX + 3f * u, MinY = cap.MinY, MaxX = cap.MaxX - 3f * u, MaxY = cap.MaxY };
            TextRaw(ctx, ltxt, lr, lpx, dark ? LectureDark : LectureLight, true, TextAlignment.Center);
            return;
        }
        string text = logic.Config.EffectStyle == NoiseEffectStyle.None
            ? NoisePowerPolicy.FormatElapsed(logic.MinimalElapsedSec)
            : breakState
                ? Loc.T("课间 {0}", FormatTime(logic.ActiveRemainingSeconds))
                : FormatTime(logic.RemainingSeconds);
        float tw = Measure(text, rpx, breakState);
        if (breakState)
        {
            float capH = rpx * 1.6f, ctop = fsCenterY - capH * 0.5f;
            var cap = new RectF { MinX = rightEdge - tw - 14f * u, MinY = ctop, MaxX = rightEdge, MaxY = ctop + capH };
            FillRound(ctx, cap, capH * 0.5f, WithAlpha(BreakGlow, dark ? 0.22f : 0.18f));
            StrokeRound(ctx, cap, capH * 0.5f, WithAlpha(BreakGlow, 0.52f), MathF.Max(1f, u));
            var tr = new RectF { MinX = cap.MinX + 4f * u, MinY = cap.MinY, MaxX = cap.MaxX - 4f * u, MaxY = cap.MaxY };
            TextRaw(ctx, text, tr, rpx, dark ? BreakDark : BreakLight, true, TextAlignment.Center);
            return;
        }
        float remH = rpx * 1.6f, top = fsCenterY - remH * 0.5f;
        var rem = new RectF
        {
            MinX = rightEdge - tw - 4f * u, MinY = top, MaxX = rightEdge, MaxY = top + remH,
        };
        TextRaw(ctx, text, rem, rpx, WithAlpha(Lerp(theme.TextMuted, White, alert), 0.92f),
            false, TextAlignment.Trailing);
    }
    private void DrawBadgeBottom(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF badge, float u, bool dark, float alert)
    {
        var logic = session.Logic;
        float w = badge.MaxX - badge.MinX, h = badge.MaxY - badge.MinY;
        float pad = MathF.Max(8f * u, h * 0.10f);
        bool problem = ProblemText(session) != null;
        bool energyStyle = logic.Config.EffectStyle != NoiseEffectStyle.None;
        if (!problem && energyStyle)
        {
            var mini = new RectF
            {
                MinX = badge.MinX + pad, MinY = badge.MaxY - (alert > 0.5f ? h * 0.39f : h * 0.30f),
                MaxX = badge.MaxX - pad, MaxY = badge.MaxY - (alert > 0.5f ? h * 0.20f : 8.5f * u),
            };
            DrawMiniMeters(ctx, session, theme, mini, u, dark, alert);
        }
        if (alert > 0.02f && !problem)
        {
            string msg = logic.EnergyDraining && energyStyle
                ? "能量流失 · 请保持安静" : "请保持安静";
            var mr = new RectF { MinX = badge.MinX + 4f * u, MinY = badge.MaxY - h * 0.22f,
                MaxX = badge.MaxX - 4f * u, MaxY = badge.MaxY - 4f * u };
            Text(ctx, msg, mr, MathF.Max(10f, h * 0.135f), WithAlpha(White, 0.96f), true, TextAlignment.Center);
            return;
        }
        if (problem || alert > 0.02f) return;
        float progress = Math.Clamp(logic.ExceedProgress, 0f, 1f);
        if (progress <= 0.001f)
        {
            if (!energyStyle) DrawLiveMicroBar(ctx, session, theme, badge, u, dark);
            return;
        }
        float inset = 10f * u;
        float barW = MathF.Max(8f, w - inset * 2f), barH = MathF.Max(2.5f, 3.5f * u);
        var track = new RectF { MinX = badge.MinX + inset, MinY = badge.MaxY - 2f * u - barH,
            MaxX = badge.MinX + inset + barW, MaxY = badge.MaxY - 2f * u };
        FillRound(ctx, track, barH * 0.5f, WithAlpha(theme.Hover, 0.9f));
        float full = barW * progress;
        const int segs = 6;
        for (int i = 0; i < segs; i++)
        {
            float s0 = full * i / segs, s1 = full * (i + 1) / segs;
            if (s1 - s0 < 0.2f) continue;
            var seg = new RectF { MinX = track.MinX + s0, MinY = track.MinY, MaxX = track.MinX + s1, MaxY = track.MaxY };
            FillRound(ctx, seg, barH * 0.5f, Lerp(CautionDark, RedAlert, (i + 0.5f) / segs));
        }
    }
    private void DrawLiveMicroBar(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF badge, float u, bool dark)
    {
        var logic = session.Logic;
        float pad = MathF.Max(8f * u, (badge.MaxY - badge.MinY) * 0.10f), barH = 2.5f * u;
        var track = new RectF { MinX = badge.MinX + pad, MinY = badge.MaxY - 7f * u - barH,
            MaxX = badge.MaxX - pad, MaxY = badge.MaxY - 7f * u };
        if (track.MaxX - track.MinX < 4f) return;
        bool lecture = LectureState(session), breakState = BreakState(session);
        bool caution = !lecture && !breakState && logic.Zone == NoiseZone.Caution;
        Color4 glow = lecture ? LectureGlow : breakState ? BreakGlow : caution ? CautionGlow : QuietGlow;
        float breath = Breath(logic.BreathPhase, lecture ? 2.4f : breakState ? 3.6f : caution ? 1.5f : 3.2f);
        FillRound(ctx, track, barH * 0.5f, WithAlpha(theme.Hover, 0.55f));
        float level = Math.Clamp(logic.NormalizedLevel, 0f, 1f);
        if (level <= 0.001f) return;
        float barW = MathF.Max(barH, (track.MaxX - track.MinX) * level);
        var fill = new RectF { MinX = track.MinX, MinY = track.MinY, MaxX = track.MinX + barW, MaxY = track.MaxY };
        var glowRect = new RectF { MinX = fill.MinX - 1.5f * u, MinY = fill.MinY - 1.5f * u,
            MaxX = fill.MaxX + 1.5f * u, MaxY = fill.MaxY + 1.5f * u };
        FillRound(ctx, glowRect, barH, WithAlpha(glow, (0.16f + 0.12f * breath) * 0.65f));
        FillRound(ctx, fill, barH * 0.5f, WithAlpha(Lerp(glow, White, 0.12f), 0.82f + 0.14f * breath));
    }
    private void DrawMiniMeters(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF area, float u, bool dark, float alert)
    {
        if (area.IsEmpty) return;
        if (session.Logic.Config.EffectStyle == NoiseEffectStyle.ThreeFlowers)
            DrawMiniFlowers(ctx, session, theme, area, u, alert);
        else if (session.Logic.Config.EffectStyle == NoiseEffectStyle.FiveElements)
            DrawMiniOrbs(ctx, session, theme, area, u, alert);
    }
    private void DrawMiniFlowers(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF area, float u, float alert)
    {
        var logic = session.Logic;
        float slotW = (area.MaxX - area.MinX) / 3f;
        float cy = (area.MinY + area.MaxY) * 0.5f;
        float r = MathF.Max(2.5f * u, MathF.Min(slotW * 0.22f, (area.MaxY - area.MinY) * 0.42f));
        float pulse = logic.StagePulseAnim;
        Color4 muted = WithAlpha(theme.TextMuted, 0.45f);
        for (int slot = 0; slot < 3; slot++)
        {
            float fill = Math.Clamp(logic.SlotFill(slot), 0f, 1f);
            Color4 col = FlowerColors[slot];
            var c = new Vector2(area.MinX + (slot + 0.5f) * slotW, cy);
            if (fill >= 0.999f)
            {
                float glow = 0.16f + 0.10f * MathF.Sin(logic.BreathPhase * 2f + slot);
                FillEllipse(ctx, c, r * 2.4f, r * 2.0f, WithAlpha(col, glow));
            }
            if (pulse > 0.001f && slot == Math.Max(0, logic.CurrentStageCount - 1) && fill >= 0.999f)
            {
                float rr = r * (1.2f + (1f - pulse) * 1.6f);
                StrokeEllipse(ctx, c, rr, rr * 0.85f, WithAlpha(Lerp(col, White, 0.35f), pulse * 0.65f),
                    MathF.Max(1f, 1.4f * u));
            }
            float rot = logic.BreathPhase * 0.25f + slot * 0.45f;
            var petalCol = fill <= 0.02f ? muted : WithAlpha(Lerp(col, White, 0.12f), 0.28f + 0.62f * fill);
            for (int k = 0; k < 5; k++)
            {
                float ang = rot + k * MathF.PI * 2f / 5f;
                if (fill <= 0.02f)
                    StrokeRotatedEllipse(ctx, c, ang, r * 0.55f, r * 0.52f, r * 0.25f, petalCol, MathF.Max(1f, 1.1f * u));
                else
                    FillRotatedEllipse(ctx, c, ang, r * 0.55f, r * 0.52f, r * 0.25f, petalCol);
            }
            FillEllipse(ctx, c, r * 0.28f, r * 0.28f,
                WithAlpha(Lerp(Gold, White, 0.35f), fill <= 0.02f ? 0.35f : 0.55f + 0.4f * fill));
            if (logic.EnergyDraining && fill > 0.02f) DrawDrainSpecks(ctx, c, r, logic.BreathPhase, slot, u);
        }
    }
    private void DrawDrainSpecks(ID2D1DeviceContext ctx, Vector2 center, float r, float phase, int slot, float u)
    {
        var col = new Color4(0.67f, 0.11f, 0.11f, 0.8f);
        for (int k = 0; k < 3; k++)
        {
            float a = phase * (1.8f + k * 0.6f) + slot * 1.7f + k * 2.1f;
            float rad = r * (1.25f + 0.25f * k) + MathF.Sin(a * 2.3f) * r * 0.25f;
            var p = new Vector2(center.X + MathF.Cos(a) * rad, center.Y + MathF.Sin(a) * rad * 0.8f);
            FillEllipse(ctx, p, MathF.Max(0.8f * u, r * 0.10f), MathF.Max(0.8f * u, r * 0.10f), col);
        }
    }
    private void DrawMiniOrbs(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF area, float u, float alert)
    {
        var logic = session.Logic;
        float w = area.MaxX - area.MinX;
        float cy = (area.MinY + area.MaxY) * 0.5f;
        float r = MathF.Max(2.2f * u, MathF.Min(w / 12f, (area.MaxY - area.MinY) * 0.34f));
        var first = new Vector2(area.MinX + r * 1.2f, cy);
        var last = new Vector2(area.MaxX - r * 1.2f, cy);
        _brush.Color = WithAlpha(theme.TextMuted, 0.28f);
        ctx.DrawLine(first, last, _brush, MathF.Max(1f, 1.2f * u));
        float pulse = logic.StagePulseAnim;
        for (int i = 0; i < 5; i++)
        {
            float fill = Math.Clamp(logic.SlotFill(i), 0f, 1f);
            Color4 col = OrbColors[i];
            var c = new Vector2(area.MinX + w * (i + 0.5f) / 5f, cy);
            StrokeEllipse(ctx, c, r, r, WithAlpha(theme.TextMuted, 0.42f), MathF.Max(1f, 1.1f * u));
            if (fill > 0.02f)
            {
                if (fill >= 0.999f)
                    FillEllipse(ctx, c, r * 1.9f, r * 1.9f, WithAlpha(col, 0.16f + 0.08f * MathF.Sin(logic.BreathPhase * 2f + i)));
                FillEllipse(ctx, c, r * (0.35f + 0.65f * fill), r * (0.35f + 0.65f * fill),
                    WithAlpha(Lerp(col, White, 0.18f), 0.45f + 0.5f * fill));
            }
            if (pulse > 0.001f && i == Math.Max(0, logic.CurrentStageCount - 1) && fill >= 0.999f)
            {
                float rr = r * (1.25f + (1f - pulse) * 1.5f);
                StrokeEllipse(ctx, c, rr, rr, WithAlpha(Lerp(col, White, 0.3f), pulse * 0.65f), MathF.Max(1f, 1.3f * u));
            }
        }
    }
    private void DrawFullscreenButton(ID2D1DeviceContext ctx, in RectF badge, float u, bool dark, float alert, bool fullscreen)
    {
        RectF r = NoiseMeterLayout.FullscreenButtonRect(badge, u);
        if (r.IsEmpty) return;
        bool alertOn = alert > 0.5f;
        Color4 ink = alertOn ? WithAlpha(White, 0.84f)
            : dark ? WithAlpha(White, 0.56f) : new Color4(0.25f, 0.29f, 0.35f, 0.56f);
        Color4 bg = alertOn ? WithAlpha(White, 0.14f)
            : dark ? WithAlpha(White, 0.08f) : new Color4(0.25f, 0.29f, 0.35f, 0.06f);
        FillRound(ctx, r, 6f * u, bg);
        float cx = (r.MinX + r.MaxX) * 0.5f, cy = (r.MinY + r.MaxY) * 0.5f;
        float s = MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY);
        float d = s * 0.25f, len = d * 0.56f, th = MathF.Max(1.15f, 1.35f * u);
        _brush.Color = ink;
        for (int i = 0; i < 4; i++)
        {
            float sx = (i & 1) == 0 ? -1f : 1f, sy = (i & 2) == 0 ? -1f : 1f;
            float off = fullscreen ? d - len : d;
            float dir = fullscreen ? 1f : -1f;
            var v = new Vector2(cx + sx * off, cy + sy * off);
            ctx.DrawLine(v, new Vector2(v.X + sx * dir * len, v.Y), _brush, th);
            ctx.DrawLine(v, new Vector2(v.X, v.Y + sy * dir * len), _brush, th);
        }
    }
    private void DrawResizeGrip(ID2D1DeviceContext ctx, in RectF badge, float u, float alert)
    {
        var grip = NoiseMeterLayout.ResizeGripRect(badge, u);
        Color4 col = alert > 0.5f ? WithAlpha(White, 0.78f) : new Color4(0.25f, 0.29f, 0.35f, 0.58f);
        float th = MathF.Max(1f, 1.4f * u);
        _brush.Color = col;
        for (int k = 0; k < 3; k++)
        {
            float off = 4f * u + k * 4f * u;
            var a = new Vector2(grip.MaxX - off, grip.MaxY - 4f * u);
            var b = new Vector2(grip.MaxX - 4f * u, grip.MaxY - off);
            ctx.DrawLine(a, b, _brush, th);
        }
    }
    private static string FormatTime(float seconds)
    {
        int total = Math.Max(0, (int)MathF.Ceiling(seconds));
        int h = total / 3600, m = (total % 3600) / 60, s = total % 60;
        return h > 0
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", h, m, s)
            : string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", m, s);
    }
}
