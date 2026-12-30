// [职责] 课堂自习系统 352u 高清晰分组卡片弹层 Direct2D 渲染器：分段页签栏、分组卡片、状态点开关胶囊、一体化步进条、× 仅收起与底栏退出悬浮窗。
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

internal sealed class NoisePopoverRender : IDisposable
{
    private static readonly Color4 White = new(1f, 1f, 1f, 1f);
    private static readonly Color4 LectureGlow = new(0.388f, 0.400f, 0.945f, 1f);   // #6366F1
    private static readonly Color4 LectureLight = new(0.647f, 0.706f, 0.988f, 1f);  // #A5B4FC
    private static readonly Color4 ToggleOnDot = new(0.133f, 0.773f, 0.369f, 1f);   // #22C55E
    private static readonly Color4 ToggleOnInkLight = new(0.086f, 0.396f, 0.204f, 1f); // #166534
    private static readonly Color4 ToggleOnInkDark = new(0.525f, 0.937f, 0.675f, 1f);  // #86EFAC
    private static readonly Color4 PauseAmber = new(0.961f, 0.620f, 0.043f, 1f);    // #F59E0B
    private static readonly Color4 PauseInkLight = new(0.706f, 0.325f, 0.035f, 1f); // #B45309
    private static readonly Color4 PauseInkDark = new(0.988f, 0.827f, 0.302f, 1f);  // #FCD34D
    private static readonly Color4 ExitRed = new(0.937f, 0.267f, 0.267f, 1f);       // #EF4444
    private static readonly Color4 ExitInkLight = new(0.863f, 0.149f, 0.149f, 1f);  // #DC2626
    private static readonly Color4 ExitInkDark = new(0.988f, 0.647f, 0.647f, 1f);   // #FCA5A5
    private static readonly Color4 AccentInkDark = new(0.576f, 0.773f, 0.992f, 1f); // #93C5FD

    private ID2D1DeviceContext _boundCtx;
    private ID2D1SolidColorBrush _brush;
    private readonly NoiseCultivationRender _cultRender = new();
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

    public void Dispose() { _cultRender.Dispose(); ReleaseDevice(); }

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
        return w <= maxW || w <= 0f ? desired : MathF.Max(8f, desired * maxW / w);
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

    private void TextFit(ID2D1DeviceContext ctx, string text, in RectF r, float desiredPx, Color4 col,
        bool bold, TextAlignment align, float padX, bool raw = false)
    {
        if (string.IsNullOrEmpty(text) || r.IsEmpty) return;
        string s = raw ? text : Loc.Tr(text);
        var inner = new RectF { MinX = r.MinX + padX, MinY = r.MinY, MaxX = r.MaxX - padX, MaxY = r.MaxY };
        float maxW = MathF.Max(8f, inner.MaxX - inner.MinX);
        TextRaw(ctx, s, inner, FitPx(s, bold, desiredPx, maxW), col, bold, align);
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
    { _brush.Color = col; ctx.FillEllipse(new Ellipse(c, rx, ry), _brush); }

    private void StrokeEllipse(ID2D1DeviceContext ctx, Vector2 c, float rx, float ry, Color4 col, float th)
    { _brush.Color = col; ctx.DrawEllipse(new Ellipse(c, rx, ry), _brush, th); }

    private static Color4 Solid(Color4 c) => new(c.R, c.G, c.B, 1f);
    private static Color4 WithAlpha(Color4 c, float a) => new(c.R, c.G, c.B, Math.Clamp(c.A * a, 0f, 1f));
    private static Color4 Lerp(Color4 a, Color4 b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Color4(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
    }

    // 统一浅/深主题表面色阶：面板 < 分组卡片 < 控件表面 < 选中凸起卡片
    private static Color4 CardBg(UiTheme theme, bool dark)
        => dark ? Lerp(Solid(theme.Panel), White, 0.045f)
                : Lerp(Solid(theme.Panel), new Color4(0.918f, 0.937f, 0.969f, 1f), 0.52f);

    private static Color4 CardBorder(UiTheme theme, bool dark)
        => dark ? WithAlpha(White, 0.09f) : WithAlpha(theme.PanelBorder, 0.55f);

    private static Color4 TrackBg(UiTheme theme, bool dark)
        => dark ? Lerp(Solid(theme.Panel), new Color4(0f, 0f, 0f, 1f), 0.28f)
                : new Color4(0.059f, 0.090f, 0.165f, 0.068f);

    private static Color4 ControlBg(UiTheme theme, bool dark)
        => dark ? Lerp(Solid(theme.Panel), White, 0.088f) : new Color4(1f, 1f, 1f, 0.96f);

    private static Color4 ControlBorder(UiTheme theme, bool dark)
        => dark ? WithAlpha(White, 0.13f) : new Color4(0.059f, 0.090f, 0.165f, 0.115f);

    private static Color4 ElevatedBg(UiTheme theme, bool dark)
        => dark ? Lerp(Solid(theme.Panel), White, 0.165f) : White;

    // =====================================================================
    //  弹层总入口
    // =====================================================================
    internal void DrawPopover(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in NoisePopoverRects rects, float u, bool dark, double nowMs)
    {
        if (ctx == null || session == null || !EnsureCtx(ctx)) return;
        float rad = MathF.Max(11f * u, theme.CornerRadius * u);
        var pop = rects.Popover;
        if (theme.Shadow != null)
            foreach (var sh in theme.Shadow)
            {
                var sr = new RectF
                {
                    MinX = pop.MinX - sh.Inflate * u, MinY = pop.MinY + sh.Dy * u - sh.Inflate * u,
                    MaxX = pop.MaxX + sh.Inflate * u, MaxY = pop.MaxY + sh.Dy * u + sh.Inflate * u,
                };
                FillRound(ctx, sr, rad + sh.Inflate * u, sh.Color);
            }
        FillRound(ctx, pop, rad, Solid(theme.Panel));
        StrokeRound(ctx, pop, rad, dark ? WithAlpha(White, 0.14f) : theme.PanelBorder, MathF.Max(1f, u));
        DrawHeader(ctx, session, theme, rects, u, dark);
        if (!rects.MinimalMode) DrawSegmentedTabs(ctx, session, theme, rects, u, dark);
        if (rects.MinimalMode || rects.Tab == NoisePopoverTab.Monitor) DrawMonitorTab(ctx, session, theme, rects, u, dark);
        else if (rects.Tab == NoisePopoverTab.Effects) DrawEffectsTab(ctx, session, theme, rects, u, dark);
        else _cultRender.DrawRealmTab(ctx, session, theme, rects, u, nowMs);
        DrawFooter(ctx, session, theme, rects, u, dark);
    }

    internal void DrawBreakthroughBanner(ID2D1DeviceContext ctx, in RectF screen, int realmIndex, float alpha, float uiUnit)
        => _cultRender.DrawBreakthroughBanner(ctx, screen, realmIndex, alpha, uiUnit);

    // =====================================================================
    //  顶栏 + 分段页签栏 + 共享底栏
    // =====================================================================
    private void DrawHeader(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in NoisePopoverRects rects, float u, bool dark)
    {
        var track = rects.ModeTrack;
        if (!track.IsEmpty)
        {
            FillRound(ctx, track, 9.5f * u, TrackBg(theme, dark));
            StrokeRound(ctx, track, 9.5f * u, WithAlpha(CardBorder(theme, dark), 0.72f), MathF.Max(1f, u));
            DrawSegmentItem(ctx, rects.ModeMinimal, "极简分贝", rects.MinimalMode, theme, u, dark, 11.5f, isTab: false);
            DrawSegmentItem(ctx, rects.ModeXianxia, "自习修仙", !rects.MinimalMode, theme, u, dark, 11.5f, isTab: false);
        }
        DrawLectureButton(ctx, session, theme, rects.PopLecture, u, dark);
        DrawPauseButton(ctx, session, theme, rects.PopPause, u, dark);
        DrawCollapseCloseButton(ctx, theme, rects.PopClose, u, dark);
    }

    private void DrawLectureButton(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF r, float u, bool dark)
    {
        if (r.IsEmpty) return;
        float rad = 9f * u;
        if (!session.Logic.ManualLectureOn) { DrawOutlineButton(ctx, r, "讲题", theme, u, dark, 11.5f); return; }
        FillRound(ctx, r, rad, WithAlpha(LectureGlow, 0.90f));
        StrokeRound(ctx, r, rad, WithAlpha(LectureLight, 0.72f), MathF.Max(1f, u));
        TextFit(ctx, "讲题", r, MathF.Max(9f, 11.5f * u), White, true, TextAlignment.Center, 4f * u);
    }

    private void DrawPauseButton(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF r, float u, bool dark)
    {
        if (r.IsEmpty) return;
        if (!session.Logic.Paused) { DrawOutlineButton(ctx, r, "暂停", theme, u, dark, 11.5f); return; }
        float rad = 9f * u;
        FillRound(ctx, r, rad, WithAlpha(PauseAmber, dark ? 0.22f : 0.14f));
        StrokeRound(ctx, r, rad, WithAlpha(PauseAmber, dark ? 0.65f : 0.55f), MathF.Max(1f, u));
        TextFit(ctx, "继续", r, MathF.Max(9f, 11.5f * u), dark ? PauseInkDark : PauseInkLight, true, TextAlignment.Center, 4f * u);
    }

    private void DrawCollapseCloseButton(ID2D1DeviceContext ctx, UiTheme theme, in RectF r, float u, bool dark)
    {
        if (r.IsEmpty) return;
        float rad = 9f * u;
        FillRound(ctx, r, rad, CardBg(theme, dark));
        StrokeRound(ctx, r, rad, CardBorder(theme, dark), MathF.Max(1f, u));
        float cx = (r.MinX + r.MaxX) * 0.5f, cy = (r.MinY + r.MaxY) * 0.5f, s = 4.6f * u;
        _brush.Color = WithAlpha(theme.Text, 0.78f);
        float th = MathF.Max(1.3f, 1.6f * u);
        ctx.DrawLine(new Vector2(cx - s, cy - s), new Vector2(cx + s, cy + s), _brush, th);
        ctx.DrawLine(new Vector2(cx - s, cy + s), new Vector2(cx + s, cy - s), _brush, th);
    }

    private void DrawSegmentedTabs(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in NoisePopoverRects rects, float u, bool dark)
    {
        FillRound(ctx, rects.TabTrack, 10f * u, TrackBg(theme, dark));
        StrokeRound(ctx, rects.TabTrack, 10f * u, WithAlpha(CardBorder(theme, dark), 0.7f), MathF.Max(1f, u));
        var tab = session.ActiveTab;
        DrawSegmentItem(ctx, rects.TabMonitor, "监测", tab == NoisePopoverTab.Monitor, theme, u, dark, 12f, isTab: true);
        DrawSegmentItem(ctx, rects.TabEffects, "作息壁纸", tab == NoisePopoverTab.Effects, theme, u, dark, 12f, isTab: true);
        DrawSegmentItem(ctx, rects.TabRealm, "境界年谱", tab == NoisePopoverTab.Realm, theme, u, dark, 12f, isTab: true);
    }

    private void DrawFooter(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in NoisePopoverRects rects, float u, bool dark)
    {
        var ft = rects.FooterText;
        var exit = rects.PopExit;
        if (ft.IsEmpty || exit.IsEmpty) return;
        float lineY = ft.MinY - 5f * u;
        _brush.Color = WithAlpha(CardBorder(theme, dark), 0.85f);
        ctx.DrawLine(new Vector2(ft.MinX, lineY), new Vector2(exit.MaxX, lineY), _brush, MathF.Max(1f, u));

        string info;
        bool showEcoDot = false;
        if (!rects.MinimalMode && rects.Tab == NoisePopoverTab.Realm && session.Logic.Cultivation != null)
        {
            var store = session.Logic.Cultivation;
            info = Loc.T("已陪伴 {0} 学年 · 累计静修 {1} 节", store.TotalYearsTaught, store.CareerSessions);
        }
        else if (session.EcoActiveNow)
        {
            info = Loc.Tr("低配自动省电中");
            showEcoDot = true;
        }
        else if (rects.MinimalMode || rects.Tab == NoisePopoverTab.Monitor)
        {
            info = Loc.Tr(session.ActiveDeviceName);
        }
        else
        {
            info = Loc.Tr("下课自动结算 · 课间休息免打扰");
        }
        var textRect = ft;
        if (showEcoDot)
        {
            float cy = (ft.MinY + ft.MaxY) * 0.5f;
            FillEllipse(ctx, new Vector2(ft.MinX + 4.5f * u, cy), 3.2f * u, 3.2f * u, ToggleOnDot);
            textRect.MinX += 11f * u;
        }
        TextFit(ctx, info, textRect, MathF.Max(9.5f, 10.5f * u), WithAlpha(theme.TextMuted, 0.94f),
            false, TextAlignment.Leading, 0f, raw: true);

        float rad = 8f * u;
        FillRound(ctx, exit, rad, WithAlpha(ExitRed, dark ? 0.16f : 0.085f));
        StrokeRound(ctx, exit, rad, WithAlpha(ExitRed, dark ? 0.45f : 0.36f), MathF.Max(1f, u));
        TextFit(ctx, "退出悬浮窗", exit, MathF.Max(9.5f, 11f * u), dark ? ExitInkDark : ExitInkLight,
            true, TextAlignment.Center, 5f * u);
    }

    // =====================================================================
    //  页签 1：监测（噪音警戒标准 + 麦克风与提醒）
    // =====================================================================
    private void DrawMonitorTab(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in NoisePopoverRects rects, float u, bool dark)
    {
        var cfg = session.Logic.Config;
        DrawSectionCard(ctx, rects.Card0, "噪音警戒标准", theme, u, dark);
        DrawSegmentedGroup3(ctx, rects.PresetSelfStudy, rects.PresetExam, rects.PresetDiscussion,
            "安静自习", "考试午休", "小组讨论",
            cfg.Preset == NoisePreset.SelfStudy ? 0 : cfg.Preset == NoisePreset.Exam ? 1 : cfg.Preset == NoisePreset.Discussion ? 2 : -1,
            theme, u, dark, 11.5f);
        DrawFramedStepper(ctx, rects.YellowMinus, rects.YellowPlus,
            Loc.T("黄区 {0} dB", cfg.YellowDb), theme, u, dark, 11.5f, bold: true);
        DrawFramedStepper(ctx, rects.RedMinus, rects.RedPlus,
            Loc.T("红区 {0} dB", cfg.RedDb), theme, u, dark, 11.5f, bold: true);
        DrawFramedStepper(ctx, rects.HoldMinus, rects.HoldPlus,
            Loc.T("持续 {0} 秒触红", cfg.HoldSeconds), theme, u, dark, 12f, bold: false);

        DrawSectionCard(ctx, rects.Card1, "麦克风与提醒", theme, u, dark);
        DrawOutlineButton(ctx, rects.MicCycle, "麦：切换", theme, u, dark, 11.5f);
        DrawCalibrateButton(ctx, session, theme, rects.CalibrateBtn, u, dark);
        DrawTogglePill(ctx, rects.ToggleScreenFlash, "全屏红光", cfg.ScreenFlashOn, theme, u, dark, 11f);
        DrawTogglePill(ctx, rects.ToggleAutoLecture, "落笔免检", cfg.AutoLectureOn, theme, u, dark, 11f);
        DrawTogglePill(ctx, rects.ToggleSound, "警戒音", cfg.SoundAlertOn, theme, u, dark, 11f);
        DrawOutlineButton(ctx, rects.ResetExceedCount,
            Loc.T("超标 {0} 次 · 清零", session.Logic.ExceedCount), theme, u, dark, 11f, raw: true);
        DrawOutlineButton(ctx, rects.ResetDefaults, "恢复默认", theme, u, dark, 11f);
        if (rects.MinimalMode && !rects.Card2.IsEmpty)
        {
            DrawSectionCard(ctx, rects.Card2, "励志自习壁纸", theme, u, dark);
            DrawTogglePill(ctx, rects.ToggleWallpaper, "自习壁纸", cfg.WallpaperOn, theme, u, dark, 11.5f);
            DrawOutlineButton(ctx, rects.WallpaperThemeCycle,
                NoiseMeterWallpaper.ThemeName(NoiseMeterWallpaper.EffectiveTheme(cfg)) + " ▾", theme, u, dark, 11.5f, raw: true);
        }

        if (rects.ShowSystemMicAction)
        {
            string label = session.EffectiveCaptureStatus == NoiseCaptureStatus.AccessDenied
                ? "去开启麦克风权限" : "打开声音设置";
            DrawPrimaryButton(ctx, rects.OpenSystemMic, label, theme, u, 12.5f);
        }
    }

    // =====================================================================
    //  页签 2：作息壁纸（下课结算特效 + 晚自习作息 + 壁纸与主操作）
    // =====================================================================
    private void DrawEffectsTab(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in NoisePopoverRects rects, float u, bool dark)
    {
        var logic = session.Logic;
        var cfg = logic.Config;
        DrawSectionCard(ctx, rects.Card0, "下课结算特效", theme, u, dark);
        DrawSegmentedGroup2(ctx, rects.EffectThreeFlowers, rects.EffectFiveElements,
            "三花聚顶", "五气朝元", cfg.EffectStyle == NoiseEffectStyle.FiveElements ? 1 : 0, theme, u, dark, 12f);

        DrawSectionCard(ctx, rects.Card1, "晚自习作息", theme, u, dark);
        bool daily = cfg.ScheduleMode == NoiseScheduleMode.DailySchedule;
        float dim = 1f;
        DrawSegmentedGroup2(ctx, rects.SchedManual, rects.SchedDaily,
            "立即计时", "晚自习作息表", daily ? 1 : 0, theme, u, dark, 11.5f, dim);
        if (daily)
        {
            DrawFramedStepper(ctx, rects.StartTimeMinus, rects.StartTimePlus,
                Loc.T("首节 {0}", NoiseMeterLogic.FormatMinuteOfDay(cfg.ScheduleStartMinuteOfDay)),
                theme, u, dark, 11.5f, bold: false, dim: dim);
            DrawFramedStepper(ctx, rects.PeriodMinus, rects.PeriodPlus,
                Loc.T("共 {0} 节", cfg.SchedulePeriodCount), theme, u, dark, 11.5f, bold: false, dim: dim);
        }
        else
        {
            for (int i = 0; i < NoiseMeterConfig.QuickMinutes.Length && i < 4; i++)
            {
                int minutes = NoiseMeterConfig.QuickMinutes[i];
                var r = rects.RectFor((NoiseHitZone)((int)NoiseHitZone.DurPreset0 + i));
                DrawSelectablePill(ctx, r, Loc.T("{0}分", minutes), cfg.TargetMinutes == minutes,
                    theme, u, dark, 11.5f, raw: true, dim: dim);
            }
        }
        DrawFramedStepper(ctx, rects.DurMinus, rects.DurPlus,
            Loc.T("上课 {0} 分", cfg.TargetMinutes), theme, u, dark, 11.5f, bold: false, dim: dim);
        DrawFramedStepper(ctx, rects.BreakMinus, rects.BreakPlus,
            Loc.T("课间 {0} 分", cfg.BreakMinutes), theme, u, dark, 11.5f, bold: false, dim: dim);
        DrawPreviewInfo(ctx, logic, theme, rects.PreviewInfo, u, dark);

        DrawSectionCard(ctx, rects.Card2, null, theme, u, dark);
        DrawTogglePill(ctx, rects.ToggleWallpaper, "自习壁纸", cfg.WallpaperOn, theme, u, dark, 11.5f);
        DrawOutlineButton(ctx, rects.WallpaperThemeCycle,
            NoiseMeterWallpaper.ThemeName(cfg.WallpaperTheme) + " ▾", theme, u, dark, 11.5f, raw: true);
        DrawOutlineButton(ctx, rects.ResetEnergy, "重置本节", theme, u, dark, 11f);
        DrawTogglePill(ctx, rects.ToggleFinaleSound, "特效音", cfg.FinaleSoundOn, theme, u, dark, 11f);
        bool preview = logic.FinaleActive && logic.FinaleIsPreview;
        DrawPrimaryButton(ctx, rects.PreviewFinale, preview ? "停止预览" : "预览圆满特效", theme, u, 12.5f);
    }

    // =====================================================================
    //  高清晰组件库（分组卡片 / 分段条 / 状态点开关 / 一体化步进条 / 主按钮）
    // =====================================================================
    private void DrawSectionCard(ID2D1DeviceContext ctx, in RectF card, string title,
        UiTheme theme, float u, bool dark)
    {
        if (card.IsEmpty) return;
        float rad = 10f * u;
        FillRound(ctx, card, rad, CardBg(theme, dark));
        StrokeRound(ctx, card, rad, CardBorder(theme, dark), MathF.Max(1f, u));
        if (string.IsNullOrEmpty(title)) return;
        var tr = new RectF
        {
            MinX = card.MinX + 10f * u, MinY = card.MinY + 7f * u,
            MaxX = card.MaxX - 10f * u, MaxY = card.MinY + 23f * u,
        };
        TextFit(ctx, title, tr, MathF.Max(9.5f, 10.8f * u), WithAlpha(theme.TextMuted, 0.94f),
            true, TextAlignment.Leading, 0f);
    }

    private void DrawSegmentedGroup3(ID2D1DeviceContext ctx, in RectF r0, in RectF r1, in RectF r2,
        string l0, string l1, string l2, int activeIdx, UiTheme theme, float u, bool dark, float px, float dim = 1f)
    {
        var track = new RectF { MinX = r0.MinX, MinY = r0.MinY, MaxX = r2.MaxX, MaxY = r0.MaxY };
        FillRound(ctx, track, 8.5f * u, WithAlpha(TrackBg(theme, dark), dim));
        DrawSegmentItem(ctx, Inset(r0, 2f * u), l0, activeIdx == 0, theme, u, dark, px, isTab: false, dim: dim);
        DrawSegmentItem(ctx, Inset(r1, 2f * u), l1, activeIdx == 1, theme, u, dark, px, isTab: false, dim: dim);
        DrawSegmentItem(ctx, Inset(r2, 2f * u), l2, activeIdx == 2, theme, u, dark, px, isTab: false, dim: dim);
    }

    private void DrawSegmentedGroup2(ID2D1DeviceContext ctx, in RectF r0, in RectF r1,
        string l0, string l1, int activeIdx, UiTheme theme, float u, bool dark, float px, float dim = 1f)
    {
        var track = new RectF { MinX = r0.MinX, MinY = r0.MinY, MaxX = r1.MaxX, MaxY = r0.MaxY };
        FillRound(ctx, track, 8.5f * u, WithAlpha(TrackBg(theme, dark), dim));
        DrawSegmentItem(ctx, Inset(r0, 2f * u), l0, activeIdx == 0, theme, u, dark, px, isTab: false, dim: dim);
        DrawSegmentItem(ctx, Inset(r1, 2f * u), l1, activeIdx == 1, theme, u, dark, px, isTab: false, dim: dim);
    }

    private void DrawSegmentItem(ID2D1DeviceContext ctx, in RectF r, string label, bool active,
        UiTheme theme, float u, bool dark, float px, bool isTab, float dim = 1f)
    {
        if (r.IsEmpty) return;
        float rad = (isTab ? 7.5f : 6.5f) * u;
        if (active)
        {
            if (!dark)
            {
                var sh = new RectF { MinX = r.MinX, MinY = r.MinY + 1f * u, MaxX = r.MaxX, MaxY = r.MaxY + 1.5f * u };
                FillRound(ctx, sh, rad, new Color4(0.059f, 0.090f, 0.165f, 0.09f * dim));
            }
            FillRound(ctx, r, rad, WithAlpha(ElevatedBg(theme, dark), dim));
            Color4 border = isTab
                ? (dark ? WithAlpha(White, 0.20f) : new Color4(0.059f, 0.090f, 0.165f, 0.10f))
                : WithAlpha(theme.ActiveBg, dark ? 0.50f : 0.38f);
            StrokeRound(ctx, r, rad, WithAlpha(border, dim), MathF.Max(1f, u));
        }
        Color4 ink = active
            ? (isTab ? theme.Text : (dark ? AccentInkDark : theme.ActiveBg))
            : WithAlpha(theme.TextMuted, 0.94f);
        TextFit(ctx, label, r, MathF.Max(9f, px * u), WithAlpha(ink, dim), active, TextAlignment.Center, 4f * u);
    }

    private void DrawSelectablePill(ID2D1DeviceContext ctx, in RectF r, string label, bool active,
        UiTheme theme, float u, bool dark, float px, bool raw = false, float dim = 1f)
    {
        if (r.IsEmpty) return;
        float rad = 8f * u;
        Color4 bg = active
            ? WithAlpha(theme.ActiveBg, (dark ? 0.22f : 0.12f) * dim)
            : WithAlpha(ControlBg(theme, dark), dim);
        Color4 border = active
            ? WithAlpha(theme.ActiveBg, (dark ? 0.65f : 0.52f) * dim)
            : WithAlpha(ControlBorder(theme, dark), dim);
        FillRound(ctx, r, rad, bg);
        StrokeRound(ctx, r, rad, border, MathF.Max(1f, u));
        Color4 ink = active ? (dark ? AccentInkDark : theme.ActiveBg) : theme.Text;
        TextFit(ctx, label, r, MathF.Max(9f, px * u), WithAlpha(ink, dim), active, TextAlignment.Center, 3f * u, raw);
    }

    private void DrawTogglePill(ID2D1DeviceContext ctx, in RectF r, string label, bool on,
        UiTheme theme, float u, bool dark, float px)
    {
        if (r.IsEmpty) return;
        float rad = 8f * u;
        Color4 bg = on
            ? WithAlpha(ToggleOnDot, dark ? 0.16f : 0.105f)
            : ControlBg(theme, dark);
        Color4 border = on
            ? WithAlpha(ToggleOnDot, dark ? 0.52f : 0.44f)
            : ControlBorder(theme, dark);
        FillRound(ctx, r, rad, bg);
        StrokeRound(ctx, r, rad, border, MathF.Max(1f, u));

        string s = Loc.Tr(label);
        float dotR = 3.2f * u, dotGap = 5f * u, padX = 6f * u;
        float availW = MathF.Max(10f, r.MaxX - r.MinX - padX * 2f - dotR * 2f - dotGap);
        float fpx = FitPx(s, on, MathF.Max(9f, px * u), availW);
        float tw = MathF.Min(availW, Measure(s, fpx, on));
        float totalW = dotR * 2f + dotGap + tw;
        float startX = (r.MinX + r.MaxX - totalW) * 0.5f;
        float cy = (r.MinY + r.MaxY) * 0.5f;
        var dotC = new Vector2(startX + dotR, cy);
        if (on)
        {
            FillEllipse(ctx, dotC, dotR * 1.75f, dotR * 1.75f, WithAlpha(ToggleOnDot, 0.22f));
            FillEllipse(ctx, dotC, dotR, dotR, ToggleOnDot);
        }
        else
        {
            StrokeEllipse(ctx, dotC, dotR * 0.9f, dotR * 0.9f, WithAlpha(theme.TextMuted, 0.55f), MathF.Max(1f, 1.3f * u));
        }
        var tr = new RectF { MinX = startX + dotR * 2f + dotGap, MinY = r.MinY, MaxX = r.MaxX - padX, MaxY = r.MaxY };
        Color4 ink = on ? (dark ? ToggleOnInkDark : ToggleOnInkLight) : WithAlpha(theme.TextMuted, 0.94f);
        TextRaw(ctx, s, tr, fpx, ink, on, TextAlignment.Leading);
    }

    private void DrawFramedStepper(ID2D1DeviceContext ctx, in RectF minus, in RectF plus, string label,
        UiTheme theme, float u, bool dark, float px, bool bold, float dim = 1f)
    {
        if (minus.IsEmpty || plus.IsEmpty) return;
        var frame = new RectF { MinX = minus.MinX, MinY = minus.MinY, MaxX = plus.MaxX, MaxY = minus.MaxY };
        float rad = 8f * u;
        FillRound(ctx, frame, rad, WithAlpha(ControlBg(theme, dark), dim));
        StrokeRound(ctx, frame, rad, WithAlpha(ControlBorder(theme, dark), dim), MathF.Max(1f, u));
        float padV = 6f * u;
        _brush.Color = WithAlpha(ControlBorder(theme, dark), 0.9f * dim);
        ctx.DrawLine(new Vector2(minus.MaxX, frame.MinY + padV), new Vector2(minus.MaxX, frame.MaxY - padV), _brush, MathF.Max(1f, u));
        ctx.DrawLine(new Vector2(plus.MinX, frame.MinY + padV), new Vector2(plus.MinX, frame.MaxY - padV), _brush, MathF.Max(1f, u));
        Color4 signCol = WithAlpha(theme.Text, 0.84f * dim);
        TextRaw(ctx, "−", minus, MathF.Max(12f, 15.5f * u), signCol, false, TextAlignment.Center);
        TextRaw(ctx, "+", plus, MathF.Max(12f, 15.5f * u), signCol, false, TextAlignment.Center);
        var mid = new RectF { MinX = minus.MaxX + 3f * u, MinY = frame.MinY, MaxX = plus.MinX - 3f * u, MaxY = frame.MaxY };
        TextFit(ctx, label, mid, MathF.Max(9.5f, px * u), WithAlpha(theme.Text, dim), bold, TextAlignment.Center, 2f * u, raw: true);
    }

    private void DrawOutlineButton(ID2D1DeviceContext ctx, in RectF r, string label, UiTheme theme,
        float u, bool dark, float px, bool raw = false, float dim = 1f)
    {
        if (r.IsEmpty) return;
        float rad = 8f * u;
        FillRound(ctx, r, rad, WithAlpha(ControlBg(theme, dark), dim));
        StrokeRound(ctx, r, rad, WithAlpha(ControlBorder(theme, dark), dim), MathF.Max(1f, u));
        TextFit(ctx, label, r, MathF.Max(9f, px * u), WithAlpha(theme.Text, dim), false, TextAlignment.Center, 5f * u, raw);
    }

    private void DrawPrimaryButton(ID2D1DeviceContext ctx, in RectF r, string label, UiTheme theme, float u, float px)
    {
        if (r.IsEmpty) return;
        float rad = 8.5f * u;
        FillRound(ctx, r, rad, theme.ActiveBg);
        StrokeRound(ctx, r, rad, WithAlpha(Lerp(theme.ActiveBg, White, 0.25f), 0.72f), MathF.Max(1f, u));
        TextFit(ctx, label, r, MathF.Max(9.5f, px * u), theme.ActiveText, true, TextAlignment.Center, 5f * u);
    }

    private void DrawCalibrateButton(ID2D1DeviceContext ctx, NoiseMeterSession session, UiTheme theme,
        in RectF r, float u, bool dark)
    {
        var logic = session.Logic;
        if (!logic.Calibrating) { DrawOutlineButton(ctx, r, "一键安静校准", theme, u, dark, 11.5f); return; }
        float rad = 8f * u;
        FillRound(ctx, r, rad, ControlBg(theme, dark));
        float p = Math.Clamp(logic.CalibrateProgress, 0f, 1f);
        if (p > 0.001f)
        {
            var fr = new RectF { MinX = r.MinX, MinY = r.MinY, MaxX = r.MinX + MathF.Max(rad, (r.MaxX - r.MinX) * p), MaxY = r.MaxY };
            FillRound(ctx, fr, rad, WithAlpha(theme.ActiveBg, 0.26f));
        }
        StrokeRound(ctx, r, rad, WithAlpha(theme.ActiveBg, 0.60f), MathF.Max(1f, u));
        TextFit(ctx, Loc.T("校准中 {0}%", (int)MathF.Round(p * 100f)), r,
            MathF.Max(9.5f, 11.5f * u), dark ? AccentInkDark : theme.ActiveBg, true, TextAlignment.Center, 4f * u, raw: true);
    }

    private void DrawPreviewInfo(ID2D1DeviceContext ctx, NoiseMeterLogic logic, UiTheme theme, in RectF r, float u, bool dark)
    {
        if (r.IsEmpty) return;
        bool minimal = logic.Config.EffectStyle == NoiseEffectStyle.None;
        string text = minimal
            ? Loc.Tr("极简模式仅显分贝 · 可点下方预览特效")
            : logic.FormatSchedulePreview();
        FillRound(ctx, r, 6f * u, WithAlpha(TrackBg(theme, dark), 0.72f));
        Color4 col = minimal ? WithAlpha(theme.Text, 0.80f) : WithAlpha(theme.TextMuted, 0.96f);
        TextFit(ctx, text, r, MathF.Max(9f, 10.5f * u), col, false, TextAlignment.Center, 6f * u, raw: true);
    }

    private static RectF Inset(in RectF r, float d)
        => new() { MinX = r.MinX + d, MinY = r.MinY + d, MaxX = r.MaxX - d, MaxY = r.MaxY - d };
}
