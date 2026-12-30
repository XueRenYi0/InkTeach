// [职责] 九境境界年谱第 3 页签与流金破境铭牌渲染：修为名片/周期切换/历届年谱续修/执教汇总/5 秒防误触封存按钮（独立 Direct2D 资源）
// [测试] --noisetest / --noiseshow
using System;
using System.Collections.Generic;
using System.Numerics;
using InkLocalization;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed class NoiseCultivationRender : IDisposable
{
    private static readonly Color4 White = new(1f, 1f, 1f, 1f);
    private ID2D1DeviceContext _boundCtx;
    private ID2D1SolidColorBrush _brush;
    private readonly Dictionary<(int Px, bool Bold), IDWriteTextFormat> _formats = new();
    private readonly Dictionary<(string Text, int Px, bool Bold), float> _widths = new();

    private bool EnsureCtx(ID2D1DeviceContext ctx)
    {
        if (ctx == null) return false;
        if (ReferenceEquals(_boundCtx, ctx) && _brush != null) return true;
        ReleaseDevice();
        _boundCtx = ctx;
        _brush = ctx.CreateSolidColorBrush(White, null);
        return _brush != null;
    }

    private void ReleaseDevice()
    {
        foreach (var kv in _formats) kv.Value?.Dispose();
        _formats.Clear();
        _widths.Clear();
        _brush?.Dispose();
        _brush = null;
        _boundCtx = null;
    }

    public void Dispose() => ReleaseDevice();

    private IDWriteTextFormat Fmt(float px, bool bold)
    {
        int k = Math.Max(8, (int)MathF.Round(px));
        var key = (Px: k, Bold: bold);
        if (_formats.TryGetValue(key, out var f)) return f;
        var dw = Gfx.WriteFactory;
        if (dw == null) return null;
        f = dw.CreateTextFormat(Loc.FontFamily, null, bold ? FontWeight.Bold : FontWeight.Normal,
            FontStyle.Normal, FontStretch.Normal, k, Loc.LocaleName);
        _formats[key] = f;
        return f;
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
        _widths[key] = w;
        return w;
    }

    private float FitPx(string text, bool bold, float desired, float maxW)
    {
        if (string.IsNullOrEmpty(text) || maxW <= 1f) return desired;
        float w = Measure(text, desired, bold);
        return w <= maxW || w <= 0f ? desired : MathF.Max(7f, desired * maxW / w);
    }

    private void Text(ID2D1DeviceContext ctx, string source, in RectF r, float px, Color4 col, bool bold = false,
        TextAlignment align = TextAlignment.Leading)
    {
        if (!string.IsNullOrEmpty(source)) TextRaw(ctx, Loc.Tr(source), r, px, col, bold, align);
    }

    private void TextIn(ID2D1DeviceContext ctx, string s, in RectF r, float px, Color4 col, bool bold,
        float padX, bool raw = false)
    {
        var inner = new RectF { MinX = r.MinX + padX, MinY = r.MinY, MaxX = r.MaxX - padX, MaxY = r.MaxY };
        if (raw) TextRaw(ctx, s, inner, px, col, bold, TextAlignment.Center);
        else Text(ctx, s, inner, px, col, bold, TextAlignment.Center);
    }

    private void TextRaw(ID2D1DeviceContext ctx, string s, in RectF r, float px, Color4 col, bool bold = false,
        TextAlignment align = TextAlignment.Leading)
    {
        if (string.IsNullOrEmpty(s) || r.IsEmpty) return;
        var fmt = Fmt(px, bold);
        if (fmt == null) return;
        fmt.TextAlignment = align;
        fmt.ParagraphAlignment = ParagraphAlignment.Center;
        _brush.Color = col;
        ctx.DrawText(s, fmt, new Rect(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY), _brush);
    }

    private void FillRound(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c)
    {
        if (r.IsEmpty) return;
        float rad = MathF.Max(0f, MathF.Min(radius, MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY) * 0.5f));
        _brush.Color = c;
        ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), _brush);
    }

    private void StrokeRound(ID2D1DeviceContext ctx, in RectF r, float radius, Color4 c, float th)
    {
        if (r.IsEmpty) return;
        float rad = MathF.Max(0f, MathF.Min(radius, MathF.Min(r.MaxX - r.MinX, r.MaxY - r.MinY) * 0.5f));
        _brush.Color = c;
        ctx.DrawRoundedRectangle(new RoundedRectangle(new RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), rad, rad), _brush, th);
    }

    private void FillEllipse(ID2D1DeviceContext ctx, Vector2 c, float rx, float ry, Color4 col)
    {
        _brush.Color = col;
        ctx.FillEllipse(new Ellipse(c, rx, ry), _brush);
    }

    private void StrokeEllipse(ID2D1DeviceContext ctx, Vector2 c, float rx, float ry, Color4 col, float th)
    {
        _brush.Color = col;
        ctx.DrawEllipse(new Ellipse(c, rx, ry), _brush, th);
    }

    private static Color4 FromRgb(uint rgb, float a = 1f)
        => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

    private static Color4 Solid(Color4 c) => new(c.R, c.G, c.B, 1f);

    private static Color4 WithAlpha(Color4 c, float a)
        => new(c.R, c.G, c.B, Math.Clamp(c.A * a, 0f, 1f));

    private static Color4 Lerp(Color4 a, Color4 b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Color4(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
    }

    private static float RelLum(Color4 c) => 0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B;

    // =====================================================================
    //  第 3 页签：境界年谱
    // =====================================================================
    internal void DrawRealmTab(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in NoisePopoverRects rects, float u, double nowMs)
    {
        if (ctx == null || session == null || !EnsureCtx(ctx)) return;
        var store = session.Logic.Cultivation;
        if (store == null) return;
        int idx = Math.Clamp(store.CurrentRealmIndex, 0, NoiseCultivation.Realms.Length - 1);
        var def = NoiseCultivation.Realms[idx];
        Color4 realmCol = FromRgb(def.ColorRgb);
        bool dark = RelLum(theme.Panel) < 0.35f;
        DrawRealmCard(ctx, store, theme, rects.RealmCard, u, dark, def, realmCol);
        DrawBadgeStrip(ctx, store, theme, rects.BadgeStrip, u, dark);
        DrawYearbookCard(ctx, store, theme, rects, u, dark, realmCol, nowMs);
    }

    private void DrawYearbookCard(ID2D1DeviceContext ctx, NoiseCultivationStore store, UiTheme theme,
        in NoisePopoverRects rects, float u, bool dark, Color4 realmCol, double nowMs)
    {
        var card = rects.Card1;
        if (!card.IsEmpty)
        {
            Color4 bg = dark ? Lerp(Solid(theme.Panel), White, 0.045f)
                             : Lerp(Solid(theme.Panel), new Color4(0.918f, 0.937f, 0.969f, 1f), 0.52f);
            Color4 border = dark ? WithAlpha(White, 0.09f) : WithAlpha(theme.PanelBorder, 0.55f);
            FillRound(ctx, card, 10f * u, bg);
            StrokeRound(ctx, card, 10f * u, border, MathF.Max(1f, u));
            var tr = new RectF { MinX = card.MinX + 10f * u, MinY = card.MinY + 7f * u, MaxX = card.MaxX - 10f * u, MaxY = card.MinY + 23f * u };
            string secTitle = Loc.Tr("执教年谱 · 永久留存");
            TextRaw(ctx, secTitle, tr, FitPx(secTitle, true, MathF.Max(9.5f, 10.8f * u), tr.MaxX - tr.MinX),
                WithAlpha(theme.TextMuted, 0.94f), true, TextAlignment.Leading);
        }
        DrawCycleRow(ctx, store, theme, rects, u, dark);
        DrawYearbook(ctx, store, theme, rects, u, dark, realmCol);
        DrawClassProfileButton(ctx, store, theme, rects.OpenClassProfile, u, dark);
        DrawArchiveButton(ctx, store, theme, rects.ArchiveYear, u, nowMs, dark);
    }

    private void DrawRealmCard(ID2D1DeviceContext ctx, NoiseCultivationStore store, UiTheme theme,
        in RectF card, float u, bool dark, NoiseRealmDef def, Color4 realmCol)
    {
        if (card.IsEmpty) return;
        float rad = MathF.Max(6f, 9f * u);
        FillRound(ctx, card, rad, WithAlpha(Lerp(Solid(theme.Panel), realmCol, dark ? 0.10f : 0.06f), 0.94f));
        StrokeRound(ctx, card, rad, WithAlpha(realmCol, dark ? 0.42f : 0.34f), MathF.Max(1f, u));
        var cur = store.Current;
        float pad = 9f * u, capH = 24f * u;
        string realmName = Loc.Tr(def.Name);
        float namePx = MathF.Max(10f, 11.5f * u);
        float maxCap = (card.MaxX - card.MinX) * 0.48f;
        float capW = Measure(realmName, namePx, true) + 20f * u;
        if (capW > maxCap)
        {
            namePx = MathF.Max(8f, namePx * MathF.Max(0.5f, (maxCap - 16f * u) / MathF.Max(1f, Measure(realmName, namePx, true))));
            capW = maxCap;
        }
        capW = Math.Max(52f * u, capW);
        var cap = new RectF { MinX = card.MinX + pad, MinY = card.MinY + 7f * u, MaxX = card.MinX + pad + capW, MaxY = card.MinY + 7f * u + capH };
        Color4 capInk = RelLum(realmCol) > 0.62f ? new Color4(0.07f, 0.10f, 0.14f, 1f) : new Color4(1f, 1f, 1f, 0.98f);
        FillRound(ctx, cap, capH * 0.5f, WithAlpha(realmCol, dark ? 0.86f : 0.92f));
        StrokeRound(ctx, cap, capH * 0.5f, WithAlpha(Lerp(realmCol, White, 0.35f), 0.85f), MathF.Max(1f, u));
        TextRaw(ctx, realmName, cap, namePx, capInk, true, TextAlignment.Center);
        var yearRect = new RectF { MinX = cap.MaxX + 6f * u, MinY = cap.MinY, MaxX = card.MaxX - pad, MaxY = cap.MaxY };
        string topRight = string.IsNullOrWhiteSpace(store.ClassName) ? cur.YearLabel : store.ClassName + " · " + cur.YearLabel;
        float yearPx = FitPx(topRight, false, MathF.Max(9f, 10.5f * u), MathF.Max(10f, yearRect.MaxX - yearRect.MinX));
        TextRaw(ctx, topRight, yearRect, yearPx, WithAlpha(theme.TextMuted, 0.95f), false, TextAlignment.Trailing);
        var subRect = new RectF { MinX = card.MinX + pad, MinY = card.MinY + 34f * u, MaxX = card.MaxX - pad, MaxY = card.MinY + 48f * u };
        var exam = store.GetExamStatus(DateTime.Now);
        string examText = exam.Active
            ? (string.IsNullOrEmpty(exam.BoostLabel) ? exam.CountdownLabel : exam.CountdownLabel + " · " + exam.BoostLabel) : null;
        if (examText != null)
        {
            float examPx = MathF.Max(8.5f, 10f * u);
            float ew = MathF.Min(Measure(examText, examPx, true) + 2f * u, (card.MaxX - card.MinX) * 0.56f);
            var examRect = new RectF { MinX = card.MaxX - pad - ew, MinY = subRect.MinY, MaxX = card.MaxX - pad, MaxY = subRect.MaxY };
            Color4 examCol = exam.DaysLeft <= 14
                ? (dark ? FromRgb(0xFB7185u) : FromRgb(0xE11D48u))
                : (dark ? FromRgb(0xFBBF24u) : FromRgb(0xB45309u));
            TextRaw(ctx, examText, examRect, FitPx(examText, true, examPx, ew), WithAlpha(examCol, 0.96f), true, TextAlignment.Trailing);
            subRect.MaxX = examRect.MinX - 4f * u;
        }
        Text(ctx, def.Subtitle, subRect, MathF.Max(9f, 10.5f * u), WithAlpha(theme.Text, 0.88f), false, TextAlignment.Leading);
        float barH = MathF.Max(3f, 3.5f * u), barX = card.MinX + pad, barW = card.MaxX - card.MinX - pad * 2f, barY = card.MinY + 52f * u;
        var track = new RectF { MinX = barX, MinY = barY, MaxX = barX + barW, MaxY = barY + barH };
        FillRound(ctx, track, barH * 0.5f, WithAlpha(theme.Hover, 0.92f));
        float prog = Math.Clamp(store.CurrentRealmProgress, 0f, 1f);
        if (prog > 0.002f)
        {
            var fill = new RectF { MinX = track.MinX, MinY = track.MinY, MaxX = track.MinX + MathF.Max(barH, barW * prog), MaxY = track.MaxY };
            FillRound(ctx, fill, barH * 0.5f, WithAlpha(Lerp(realmCol, White, dark ? 0.18f : 0.05f), 0.96f));
            if (prog < 0.998f)
                FillEllipse(ctx, new Vector2(track.MinX + barW * prog, barY + barH * 0.5f), 3.4f * u, 3.4f * u,
                    WithAlpha(Lerp(realmCol, White, 0.45f), 0.95f));
        }
        string stats = store.CurrentRealmIndex >= NoiseCultivation.Realms.Length - 1
            ? Loc.T("已静修 {0} 节 · 圆满 {1} 次 · 九境圆满", cur.CompletedSessions, cur.PerfectSessions)
            : Loc.T("已静修 {0} 节 · 圆满 {1} 次 · 距{2}约 {3} 节", cur.CompletedSessions, cur.PerfectSessions,
                Loc.Tr(NoiseCultivation.Realms[store.CurrentRealmIndex + 1].Name), store.SessionsToNextRealm);
        if (cur.CurrentStreak >= 2) stats += " · " + Loc.T("连静 {0} 节", cur.CurrentStreak);
        var statsRect = new RectF { MinX = card.MinX + pad, MinY = card.MinY + 58f * u, MaxX = card.MaxX - pad, MaxY = card.MaxY - 3f * u };
        TextRaw(ctx, stats, statsRect, FitPx(stats, false, MathF.Max(8.5f, 10f * u), statsRect.MaxX - statsRect.MinX), WithAlpha(theme.TextMuted, 0.96f), false, TextAlignment.Leading);
    }

    private void DrawBadgeStrip(ID2D1DeviceContext ctx, NoiseCultivationStore store, UiTheme theme, in RectF r, float u, bool dark)
    {
        if (r.IsEmpty) return;
        int mask = store.Current.UnlockedBadges, unlocked = NoiseBadgeCatalog.CountBits(mask);
        FillRound(ctx, r, 7f * u, WithAlpha(theme.Hover, dark ? 0.34f : 0.42f));
        StrokeRound(ctx, r, 7f * u, WithAlpha(theme.PanelBorder, dark ? 0.34f : 0.28f), MathF.Max(1f, u));
        string label = Loc.T("成就 {0}/9", unlocked);
        float px = MathF.Max(8.5f, 9.5f * u);
        float leftW = MathF.Min(Measure(label, px, true) + 2f * u, (r.MaxX - r.MinX) * 0.46f);
        var labelRect = new RectF { MinX = r.MinX + 8f * u, MinY = r.MinY, MaxX = r.MinX + 8f * u + leftW, MaxY = r.MaxY };
        Color4 labelCol = dark ? FromRgb(0xFDE68A) : FromRgb(0x92400E);
        TextRaw(ctx, label, labelRect, FitPx(label, true, px, leftW), WithAlpha(labelCol, 0.96f), true, TextAlignment.Leading);
        float x0 = labelRect.MaxX + 10f * u, x1 = r.MaxX - 10f * u;
        if (x1 - x0 < 9f * u) return;
        float step = (x1 - x0) / 9f, cy = (r.MinY + r.MaxY) * 0.5f, rad = MathF.Min(3.0f * u, step * 0.30f);
        for (int i = 0; i < NoiseBadgeCatalog.All.Length; i++)
        {
            bool has = ((int)NoiseBadgeCatalog.All[i].Flag & mask) != 0;
            var c = new Vector2(x0 + (i + 0.5f) * step, cy);
            if (has)
            {
                FillEllipse(ctx, c, rad * 2.1f, rad * 2.1f, FromRgb(0xFDE68A, 0.20f));
                FillEllipse(ctx, c, rad, rad, FromRgb(0xFDE047, 0.96f));
                StrokeEllipse(ctx, c, rad + 1.2f * u, rad + 1.2f * u, FromRgb(0xF59E0B, 0.86f), MathF.Max(1f, 1.1f * u));
                FillEllipse(ctx, new Vector2(c.X - rad * 0.28f, c.Y - rad * 0.28f), rad * 0.3f, rad * 0.3f, WithAlpha(White, 0.90f));
            }
            else
            {
                FillEllipse(ctx, c, rad * 0.82f, rad * 0.82f, WithAlpha(theme.TextMuted, dark ? 0.30f : 0.22f));
                StrokeEllipse(ctx, c, rad * 0.95f, rad * 0.95f, WithAlpha(theme.TextMuted, dark ? 0.44f : 0.34f), MathF.Max(1f, u));
            }
        }
    }

    private void DrawClassProfileButton(ID2D1DeviceContext ctx, NoiseCultivationStore store, UiTheme theme, in RectF r, float u, bool dark)
    {
        if (r.IsEmpty) return;
        float rad = 8f * u;
        Color4 bg = dark ? Lerp(Solid(theme.Panel), White, 0.088f) : new Color4(1f, 1f, 1f, 0.96f);
        Color4 defBorder = dark ? WithAlpha(White, 0.13f) : new Color4(0.059f, 0.090f, 0.165f, 0.115f);
        FillRound(ctx, r, rad, bg);
        Color4 border = store.ExamCountdownOn ? FromRgb(dark ? 0xFBBF24u : 0xD97706u, 0.72f) : defBorder;
        StrokeRound(ctx, r, rad, border, MathF.Max(1f, u));
        string label = Loc.Tr("班级与大考…");
        float px = FitPx(label, false, MathF.Max(9f, 11f * u), r.MaxX - r.MinX - 10f * u);
        var inner = new RectF { MinX = r.MinX + 5f * u, MinY = r.MinY, MaxX = r.MaxX - 5f * u, MaxY = r.MaxY };
        TextRaw(ctx, label, inner, px, WithAlpha(theme.Text, 0.94f), false, TextAlignment.Center);
    }

    private void DrawCycleRow(ID2D1DeviceContext ctx, NoiseCultivationStore store, UiTheme theme,
        in NoisePopoverRects rects, float u, bool dark)
    {
        bool year = store.Current.Cycle == NoiseRealmCycle.AcademicYear;
        var track = new RectF { MinX = rects.CycleYear.MinX, MinY = rects.CycleYear.MinY, MaxX = rects.CycleSemester.MaxX, MaxY = rects.CycleYear.MaxY };
        Color4 trackBg = dark ? Lerp(Solid(theme.Panel), new Color4(0f, 0f, 0f, 1f), 0.28f) : new Color4(0.059f, 0.090f, 0.165f, 0.068f);
        FillRound(ctx, track, 8.5f * u, trackBg);
        DrawSegmentChip(ctx, rects.CycleYear, "一学年 · 高考冲刺", year, theme, u, dark, 11f);
        DrawSegmentChip(ctx, rects.CycleSemester, "一学期", !year, theme, u, dark, 11f);
    }

    private void DrawYearbook(ID2D1DeviceContext ctx, NoiseCultivationStore store, UiTheme theme,
        in NoisePopoverRects rects, float u, bool dark, Color4 realmCol)
    {
        float innerLeft = rects.Card1.IsEmpty ? rects.RealmCard.MinX : rects.Card1.MinX + 8f * u;
        float innerRight = rects.Card1.IsEmpty ? rects.RealmCard.MaxX : rects.Card1.MaxX - 8f * u;
        if (store.Archived.Count <= 0)
        {
            var area = new RectF
            {
                MinX = innerLeft + 4f * u, MinY = rects.RestoreYear0.MinY,
                MaxX = innerRight - 4f * u, MaxY = rects.RestoreYear2.MaxY,
            };
            Text(ctx, "本学年修为自动留存，封存开启新学年后可在此回看执教足迹", area,
                MathF.Max(9f, 10.2f * u), WithAlpha(theme.TextMuted, 0.92f), false, TextAlignment.Center);
            return;
        }
        int show = Math.Min(store.Archived.Count, 3);
        Color4 rowBg = dark ? Lerp(Solid(theme.Panel), White, 0.075f) : new Color4(1f, 1f, 1f, 0.90f);
        Color4 rowBorder = dark ? WithAlpha(White, 0.10f) : new Color4(0.059f, 0.090f, 0.165f, 0.09f);
        for (int i = 0; i < show; i++)
        {
            RectF btn = rects.RectFor((NoiseHitZone)((int)NoiseHitZone.RestoreYear0 + i));
            if (btn.IsEmpty) continue;
            var rec = store.Archived[i];
            var row = new RectF { MinX = innerLeft, MinY = btn.MinY, MaxX = innerRight, MaxY = btn.MaxY };
            FillRound(ctx, row, 7.5f * u, rowBg);
            StrokeRound(ctx, row, 7.5f * u, rowBorder, MathF.Max(1f, u));
            int rIdx = Math.Clamp(rec.HighestRealmIndex, 0, NoiseCultivation.Realms.Length - 1);
            string realmName = Loc.Tr(NoiseCultivation.Realms[rIdx].Name);
            string label = Loc.T("{0} · {1} · {2} 节", rec.YearLabel, realmName, rec.CompletedSessions);
            var textRect = new RectF { MinX = row.MinX + 8f * u, MinY = row.MinY, MaxX = btn.MinX - 6f * u, MaxY = row.MaxY };
            TextRaw(ctx, label, textRect, FitPx(label, false, MathF.Max(9f, 10.5f * u), textRect.MaxX - textRect.MinX),
                WithAlpha(theme.Text, 0.94f), false, TextAlignment.Leading);
            FillRound(ctx, btn, 7f * u, WithAlpha(realmCol, dark ? 0.20f : 0.13f));
            StrokeRound(ctx, btn, 7f * u, WithAlpha(realmCol, 0.50f), MathF.Max(1f, u));
            TextIn(ctx, "续修", btn, MathF.Max(9f, 10.8f * u), Lerp(theme.Text, realmCol, 0.42f), true, 3f * u);
        }
    }

    private void DrawArchiveButton(ID2D1DeviceContext ctx, NoiseCultivationStore store, UiTheme theme,
        in RectF r, float u, double nowMs, bool dark)
    {
        if (r.IsEmpty) return;
        bool empty = store.Current.CompletedSessions == 0 && store.Current.TotalPoints == 0;
        float remain = store.ArchiveConfirmRemainSec(nowMs);
        bool armed = store.ArchiveConfirmArmed && remain > 0f;
        if (armed)
        {
            int sec = Math.Clamp((int)MathF.Ceiling(remain), 1, 5);
            Color4 amber = new(0.961f, 0.620f, 0.043f, 1f);
            Color4 amberLight = new(0.992f, 0.749f, 0.141f, 1f);
            float pulse = 0.5f + 0.5f * MathF.Sin((float)(nowMs / 1000.0) * 6.0f);
            FillRound(ctx, r.Inflate(2.5f * u), 10.5f * u, WithAlpha(amber, 0.12f + 0.10f * pulse));
            float rad = 8f * u;
            FillRound(ctx, r, rad, WithAlpha(amber, 0.94f));
            StrokeRound(ctx, r, rad, WithAlpha(amberLight, 0.95f), MathF.Max(1.2f, 1.6f * u));
            string armLabel = Loc.T("再点封存 ({0}s)", sec);
            float armPx = FitPx(armLabel, true, MathF.Max(9f, 11.2f * u), r.MaxX - r.MinX - 8f * u);
            TextRaw(ctx, armLabel, r, armPx, new Color4(0.16f, 0.09f, 0.02f, 0.98f), true, TextAlignment.Center);
            return;
        }
        float dim = empty ? 0.50f : 1f;
        float rad2 = 8f * u;
        Color4 bg = dark ? Lerp(Solid(theme.Panel), White, 0.088f) : new Color4(1f, 1f, 1f, 0.96f);
        Color4 border = dark ? WithAlpha(White, 0.13f) : new Color4(0.059f, 0.090f, 0.165f, 0.115f);
        FillRound(ctx, r, rad2, WithAlpha(bg, dim));
        StrokeRound(ctx, r, rad2, WithAlpha(border, dim), MathF.Max(1f, u));
        string archiveLabel = Loc.Tr("封存开启新学年");
        float arcPx = FitPx(archiveLabel, false, MathF.Max(9f, 11f * u), r.MaxX - r.MinX - 10f * u);
        var inner = new RectF { MinX = r.MinX + 5f * u, MinY = r.MinY, MaxX = r.MaxX - 5f * u, MaxY = r.MaxY };
        TextRaw(ctx, archiveLabel, inner, arcPx, WithAlpha(theme.TextMuted, 0.92f * dim), false, TextAlignment.Center);
    }

    private void DrawSegmentChip(ID2D1DeviceContext ctx, in RectF r, string label, bool active, UiTheme theme,
        float u, bool dark, float px)
    {
        if (r.IsEmpty) return;
        float d = 2f * u;
        var inner = new RectF { MinX = r.MinX + d, MinY = r.MinY + d, MaxX = r.MaxX - d, MaxY = r.MaxY - d };
        float rad = 6.5f * u;
        if (active)
        {
            if (!dark)
                FillRound(ctx, new RectF { MinX = inner.MinX, MinY = inner.MinY + 1f * u, MaxX = inner.MaxX, MaxY = inner.MaxY + 1.5f * u },
                    rad, new Color4(0.059f, 0.090f, 0.165f, 0.09f));
            FillRound(ctx, inner, rad, dark ? Lerp(Solid(theme.Panel), White, 0.165f) : White);
            StrokeRound(ctx, inner, rad, WithAlpha(theme.ActiveBg, dark ? 0.50f : 0.38f), MathF.Max(1f, u));
        }
        Color4 ink = active ? (dark ? new Color4(0.576f, 0.773f, 0.992f, 1f) : theme.ActiveBg) : WithAlpha(theme.TextMuted, 0.94f);
        string s = Loc.Tr(label);
        TextRaw(ctx, s, inner, FitPx(s, active, MathF.Max(9f, px * u), inner.MaxX - inner.MinX - 8f * u), ink, active, TextAlignment.Center);
    }

    // =====================================================================
    //  破境成功：流金铭牌（三花聚顶 / 五气朝元礼赞横幅上方）
    // =====================================================================
    internal void DrawBreakthroughBanner(ID2D1DeviceContext ctx, in RectF screen, int realmIndex, float alpha, float uiUnit)
    {
        if (ctx == null || alpha <= 0.002f || !EnsureCtx(ctx)) return;
        var def = NoiseCultivation.Realms[Math.Clamp(realmIndex, 0, NoiseCultivation.Realms.Length - 1)];
        Color4 realmCol = FromRgb(def.ColorRgb);
        float u = MathF.Max(uiUnit, 0.01f);
        float w = screen.MaxX - screen.MinX, h = screen.MaxY - screen.MinY;
        float boxW = MathF.Min(w * 0.62f, 560f * u), boxH = 46f * u;
        float finaleH = 88f * u, finaleTop = screen.MaxY - finaleH - MathF.Min(140f * u, h * 0.15f);
        float gap = 12f * u, top = finaleTop - gap - boxH;
        float left = (screen.MinX + screen.MaxX - boxW) * 0.5f;
        var box = new RectF { MinX = left, MinY = top, MaxX = left + boxW, MaxY = top + boxH };
        float rad = 10f * u;
        FillRound(ctx, box.Inflate(5f * u), rad + 5f * u, WithAlpha(realmCol, 0.14f * alpha));
        FillRound(ctx, box, rad, new Color4(0.045f, 0.040f, 0.070f, 0.84f * alpha));
        StrokeRound(ctx, box, rad, WithAlpha(realmCol, 0.95f * alpha), MathF.Max(1.4f, 1.8f * u));
        StrokeRound(ctx, box.Inflate(-4f * u), MathF.Max(2f, rad - 3f * u), WithAlpha(realmCol, 0.42f * alpha), MathF.Max(1f, u));
        string title = "✦ " + Loc.T("破境成功 · 晋升「{0}」", Loc.Tr(def.Name)) + " ✦";
        var titleRect = new RectF { MinX = box.MinX + 10f * u, MinY = box.MinY + 2f * u, MaxX = box.MaxX - 10f * u, MaxY = box.MinY + boxH * 0.64f };
        TextRaw(ctx, title, titleRect, MathF.Max(11f, 14.5f * u), new Color4(1f, 0.95f, 0.80f, alpha), true, TextAlignment.Center);
        var subRect = new RectF { MinX = box.MinX + 10f * u, MinY = box.MinY + boxH * 0.56f, MaxX = box.MaxX - 10f * u, MaxY = box.MaxY - 3f * u };
        TextRaw(ctx, Loc.Tr(def.Subtitle), subRect, MathF.Max(8f, 9.5f * u), WithAlpha(Lerp(realmCol, White, 0.45f), alpha), false, TextAlignment.Center);
    }
}
