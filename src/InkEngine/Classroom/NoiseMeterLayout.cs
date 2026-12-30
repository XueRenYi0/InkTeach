// [职责] 课堂实时分贝仪纯几何排版与命中：统一尺寸徽章、352u 高清晰分组卡片弹层（分段页签/分组卡片/×仅收起/底栏退出悬浮窗）与零重叠命中（零 Win32/D2D 依赖）
// [测试] --unittest NoiseMeter

using System;

namespace InkEngine;

internal enum NoisePopoverTab { Monitor = 0, Effects = 1, Realm = 2 }

internal enum NoiseHitZone
{
    None = 0, BadgeBody, ResizeGrip, TitleCycle, PopLecture, PopPause, PopClose, PopExit, TabMonitor, TabEffects,
    PresetSelfStudy, PresetExam, PresetDiscussion,
    RedMinus, RedPlus, HoldMinus, HoldPlus,
    MicCycle, CalibrateBtn, ToggleScreenFlash, ToggleAutoLecture, ToggleSound,
    ResetExceedCount, ResetDefaults, OpenSystemMic,
    EffectNone, EffectThreeFlowers, EffectFiveElements,
    SchedManual, SchedDaily, StartTimeMinus, StartTimePlus, PeriodMinus, PeriodPlus,
    BreakMinus, BreakPlus,
    DurPreset0, DurPreset1, DurPreset2, DurPreset3,
    DurMinus, DurPlus, ResetEnergy, PreviewFinale, PopoverBody,
    ToggleWallpaper, WallpaperThemeCycle, ToggleFinaleSound,
    TabRealm, CycleYear, CycleSemester, ArchiveYear, RestoreYear0, RestoreYear1, RestoreYear2,
    OpenClassProfile,
}

/// <summary>弹层内所有视觉分区与可交互控件的矩形快照；RectFor 对非当前页签/非当前计时模式返回 Empty。</summary>
internal readonly struct NoisePopoverRects
{
    public NoisePopoverTab Tab { get; init; }
    public NoiseScheduleMode SchedMode { get; init; }
    public bool ShowSystemMicAction { get; init; }
    public RectF Popover { get; init; }
    public RectF TitleCycle { get; init; }
    public RectF PopLecture { get; init; }
    public RectF PopPause { get; init; }
    public RectF PopClose { get; init; }
    public RectF TabTrack { get; init; }
    public RectF TabMonitor { get; init; }
    public RectF TabEffects { get; init; }
    public RectF TabRealm { get; init; }
    public RectF Card0 { get; init; }
    public RectF Card1 { get; init; }
    public RectF Card2 { get; init; }
    public RectF FooterText { get; init; }
    public RectF PopExit { get; init; }

    public RectF PresetSelfStudy { get; init; }
    public RectF PresetExam { get; init; }
    public RectF PresetDiscussion { get; init; }
    public RectF RedMinus { get; init; }
    public RectF RedPlus { get; init; }
    public RectF HoldMinus { get; init; }
    public RectF HoldPlus { get; init; }
    public RectF MicCycle { get; init; }
    public RectF CalibrateBtn { get; init; }
    public RectF ToggleScreenFlash { get; init; }
    public RectF ToggleAutoLecture { get; init; }
    public RectF ToggleSound { get; init; }
    public RectF ResetExceedCount { get; init; }
    public RectF ResetDefaults { get; init; }
    public RectF OpenSystemMic { get; init; }

    public RectF EffectNone { get; init; }
    public RectF EffectThreeFlowers { get; init; }
    public RectF EffectFiveElements { get; init; }
    public RectF SchedManual { get; init; }
    public RectF SchedDaily { get; init; }
    public RectF StartTimeMinus { get; init; }
    public RectF StartTimePlus { get; init; }
    public RectF PeriodMinus { get; init; }
    public RectF PeriodPlus { get; init; }
    public RectF BreakMinus { get; init; }
    public RectF BreakPlus { get; init; }
    public RectF DurPreset0 { get; init; }
    public RectF DurPreset1 { get; init; }
    public RectF DurPreset2 { get; init; }
    public RectF DurPreset3 { get; init; }
    public RectF DurMinus { get; init; }
    public RectF DurPlus { get; init; }
    public RectF PreviewInfo { get; init; }
    public RectF ToggleWallpaper { get; init; }
    public RectF WallpaperThemeCycle { get; init; }
    public RectF ToggleFinaleSound { get; init; }
    public RectF ResetEnergy { get; init; }
    public RectF PreviewFinale { get; init; }

    public RectF RealmCard { get; init; }
    public RectF BadgeStrip { get; init; }
    public RectF CycleYear { get; init; }
    public RectF CycleSemester { get; init; }
    public RectF RestoreYear0 { get; init; }
    public RectF RestoreYear1 { get; init; }
    public RectF RestoreYear2 { get; init; }
    public RectF CareerSummary { get; init; }
    public RectF OpenClassProfile { get; init; }
    public RectF ArchiveYear { get; init; }

    public RectF RectFor(NoiseHitZone zone)
    {
        bool m = Tab == NoisePopoverTab.Monitor;
        bool e = Tab == NoisePopoverTab.Effects;
        bool r = Tab == NoisePopoverTab.Realm;
        bool daily = SchedMode == NoiseScheduleMode.DailySchedule;
        switch (zone)
        {
            case NoiseHitZone.None: return RectF.Empty;
            case NoiseHitZone.PopoverBody: return Popover;
            case NoiseHitZone.TitleCycle: return TitleCycle;
            case NoiseHitZone.PopLecture: return PopLecture;
            case NoiseHitZone.PopPause: return PopPause;
            case NoiseHitZone.PopClose: return PopClose;
            case NoiseHitZone.PopExit: return PopExit;
            case NoiseHitZone.TabMonitor: return TabMonitor;
            case NoiseHitZone.TabEffects: return TabEffects;
            case NoiseHitZone.TabRealm: return TabRealm;
            case NoiseHitZone.PresetSelfStudy: return m ? PresetSelfStudy : RectF.Empty;
            case NoiseHitZone.PresetExam: return m ? PresetExam : RectF.Empty;
            case NoiseHitZone.PresetDiscussion: return m ? PresetDiscussion : RectF.Empty;
            case NoiseHitZone.RedMinus: return m ? RedMinus : RectF.Empty;
            case NoiseHitZone.RedPlus: return m ? RedPlus : RectF.Empty;
            case NoiseHitZone.HoldMinus: return m ? HoldMinus : RectF.Empty;
            case NoiseHitZone.HoldPlus: return m ? HoldPlus : RectF.Empty;
            case NoiseHitZone.MicCycle: return m ? MicCycle : RectF.Empty;
            case NoiseHitZone.CalibrateBtn: return m ? CalibrateBtn : RectF.Empty;
            case NoiseHitZone.ToggleScreenFlash: return m ? ToggleScreenFlash : RectF.Empty;
            case NoiseHitZone.ToggleAutoLecture: return m ? ToggleAutoLecture : RectF.Empty;
            case NoiseHitZone.ToggleSound: return m ? ToggleSound : RectF.Empty;
            case NoiseHitZone.ResetExceedCount: return m ? ResetExceedCount : RectF.Empty;
            case NoiseHitZone.ResetDefaults: return m ? ResetDefaults : RectF.Empty;
            case NoiseHitZone.OpenSystemMic: return m && ShowSystemMicAction ? OpenSystemMic : RectF.Empty;
            case NoiseHitZone.EffectNone: return e ? EffectNone : RectF.Empty;
            case NoiseHitZone.EffectThreeFlowers: return e ? EffectThreeFlowers : RectF.Empty;
            case NoiseHitZone.EffectFiveElements: return e ? EffectFiveElements : RectF.Empty;
            case NoiseHitZone.SchedManual: return e ? SchedManual : RectF.Empty;
            case NoiseHitZone.SchedDaily: return e ? SchedDaily : RectF.Empty;
            case NoiseHitZone.StartTimeMinus: return e && daily ? StartTimeMinus : RectF.Empty;
            case NoiseHitZone.StartTimePlus: return e && daily ? StartTimePlus : RectF.Empty;
            case NoiseHitZone.PeriodMinus: return e && daily ? PeriodMinus : RectF.Empty;
            case NoiseHitZone.PeriodPlus: return e && daily ? PeriodPlus : RectF.Empty;
            case NoiseHitZone.BreakMinus: return e ? BreakMinus : RectF.Empty;
            case NoiseHitZone.BreakPlus: return e ? BreakPlus : RectF.Empty;
            case NoiseHitZone.DurPreset0: return e && !daily ? DurPreset0 : RectF.Empty;
            case NoiseHitZone.DurPreset1: return e && !daily ? DurPreset1 : RectF.Empty;
            case NoiseHitZone.DurPreset2: return e && !daily ? DurPreset2 : RectF.Empty;
            case NoiseHitZone.DurPreset3: return e && !daily ? DurPreset3 : RectF.Empty;
            case NoiseHitZone.DurMinus: return e ? DurMinus : RectF.Empty;
            case NoiseHitZone.DurPlus: return e ? DurPlus : RectF.Empty;
            case NoiseHitZone.ResetEnergy: return e ? ResetEnergy : RectF.Empty;
            case NoiseHitZone.PreviewFinale: return e ? PreviewFinale : RectF.Empty;
            case NoiseHitZone.ToggleWallpaper: return e ? ToggleWallpaper : RectF.Empty;
            case NoiseHitZone.WallpaperThemeCycle: return e ? WallpaperThemeCycle : RectF.Empty;
            case NoiseHitZone.ToggleFinaleSound: return e ? ToggleFinaleSound : RectF.Empty;
            case NoiseHitZone.CycleYear: return r ? CycleYear : RectF.Empty;
            case NoiseHitZone.CycleSemester: return r ? CycleSemester : RectF.Empty;
            case NoiseHitZone.OpenClassProfile: return r ? OpenClassProfile : RectF.Empty;
            case NoiseHitZone.ArchiveYear: return r ? ArchiveYear : RectF.Empty;
            case NoiseHitZone.RestoreYear0: return r ? RestoreYear0 : RectF.Empty;
            case NoiseHitZone.RestoreYear1: return r ? RestoreYear1 : RectF.Empty;
            case NoiseHitZone.RestoreYear2: return r ? RestoreYear2 : RectF.Empty;
            default: return RectF.Empty;
        }
    }
}

internal static class NoiseMeterLayout
{
    private const float BaseBadgeW = 156f, BaseBadgeH = 78f;
    private const float MaxLogicalWidth = 380f, AlertGrow = 0.55f;
    private const float ScreenMargin = 8f, DefaultMargin = 20f;
    private const float GripSize = 28f;

    internal const float PopWidth = 352f;
    private const float PopPadX = 14f, PopPadTop = 12f, PopPadBottom = 12f;
    private const float HeaderH = 34f, HeaderGap = 8f, TabTrackH = 34f, TabPad = 3f, TabGap = 10f;
    private const float HeaderLectureW = 56f, HeaderPauseW = 56f, HeaderCloseW = 32f, HeaderBtnGap = 5f;
    private const float CardPad = 8f, CardGap = 8f, SecTitleH = 16f, SecTitleGap = 5f;
    private const float RowH = 30f, RowH32 = 32f, RowGap = 6f, ActionH = 34f, InfoH = 20f, PopGapV = 6f;
    private const float FooterGap = 10f, FooterH = 30f, FooterExitW = 92f;

    private const float PopTopBlock = PopPadTop + HeaderH + HeaderGap + TabTrackH + TabGap; // 98
    private const float FooterBlock = FooterGap + FooterH + PopPadBottom; // 52

    // Tab 1（监测）：Card0（噪音警戒标准 145）+ 8 + Card1（麦克风与提醒 141）
    private const float MonitorCard0H = CardPad + SecTitleH + SecTitleGap + 3f * RowH32 + 2f * RowGap + CardPad; // 145
    private const float MonitorCard1H = CardPad + SecTitleH + SecTitleGap + RowH32 + RowGap + RowH + RowGap + RowH + CardPad; // 141
    private const float MonitorHeightNoSystem = PopTopBlock + MonitorCard0H + CardGap + MonitorCard1H + FooterBlock; // 444
    private const float MonitorHeightWithSystem = MonitorHeightNoSystem + CardGap + ActionH; // 486

    // Tab 2（作息壁纸）：Card0（结算特效 69）+ 8 + Card1（晚自习作息 164）+ 8 + Card2（壁纸与操作 88）= 487
    private const float EffectsCard0H = CardPad + SecTitleH + SecTitleGap + RowH32 + CardPad; // 69
    private const float EffectsCard1H = CardPad + SecTitleH + SecTitleGap + 3f * RowH + 2f * RowGap + 5f + InfoH + CardPad; // 164
    private const float EffectsCard2H = CardPad + RowH32 + RowGap + ActionH + CardPad; // 88
    private const float EffectsHeight = PopTopBlock + EffectsCard0H + CardGap + EffectsCard1H + CardGap + EffectsCard2H + FooterBlock; // 487

    // Tab 3（境界年谱）：RealmCard(84) + 5 + BadgeStrip(28) + 8 + Card1(周期+年谱+双钮 212) = 487（与 Tab 2 等高零跳动）
    private const float RealmCardH = 84f, BadgeStripH = 28f, YearRowH = 31f, YearRowGap = 4f;
    private const float RealmCard1H = CardPad + SecTitleH + SecTitleGap + RowH + RowGap + (3f * YearRowH + 2f * YearRowGap) + RowGap + RowH32 + CardPad; // 212
    private const float RealmHeight = PopTopBlock + RealmCardH + 5f + BadgeStripH + CardGap + RealmCard1H + FooterBlock; // 487

    private static readonly NoiseHitZone[] MonitorZones =
    {
        NoiseHitZone.TitleCycle, NoiseHitZone.PopLecture, NoiseHitZone.PopPause, NoiseHitZone.PopClose, NoiseHitZone.PopExit,
        NoiseHitZone.TabMonitor, NoiseHitZone.TabEffects, NoiseHitZone.TabRealm,
        NoiseHitZone.PresetSelfStudy, NoiseHitZone.PresetExam, NoiseHitZone.PresetDiscussion,
        NoiseHitZone.RedMinus, NoiseHitZone.RedPlus, NoiseHitZone.HoldMinus, NoiseHitZone.HoldPlus,
        NoiseHitZone.MicCycle, NoiseHitZone.CalibrateBtn, NoiseHitZone.ToggleScreenFlash, NoiseHitZone.ToggleAutoLecture, NoiseHitZone.ToggleSound,
        NoiseHitZone.ResetExceedCount, NoiseHitZone.ResetDefaults, NoiseHitZone.OpenSystemMic,
    };

    private static readonly NoiseHitZone[] EffectsZones =
    {
        NoiseHitZone.TitleCycle, NoiseHitZone.PopLecture, NoiseHitZone.PopPause, NoiseHitZone.PopClose, NoiseHitZone.PopExit,
        NoiseHitZone.TabMonitor, NoiseHitZone.TabEffects, NoiseHitZone.TabRealm,
        NoiseHitZone.EffectNone, NoiseHitZone.EffectThreeFlowers, NoiseHitZone.EffectFiveElements,
        NoiseHitZone.SchedManual, NoiseHitZone.SchedDaily,
        NoiseHitZone.StartTimeMinus, NoiseHitZone.StartTimePlus, NoiseHitZone.PeriodMinus, NoiseHitZone.PeriodPlus,
        NoiseHitZone.BreakMinus, NoiseHitZone.BreakPlus,
        NoiseHitZone.DurPreset0, NoiseHitZone.DurPreset1, NoiseHitZone.DurPreset2, NoiseHitZone.DurPreset3,
        NoiseHitZone.DurMinus, NoiseHitZone.DurPlus, NoiseHitZone.ResetEnergy, NoiseHitZone.PreviewFinale,
        NoiseHitZone.ToggleWallpaper, NoiseHitZone.WallpaperThemeCycle, NoiseHitZone.ToggleFinaleSound,
    };

    private static readonly NoiseHitZone[] RealmZones =
    {
        NoiseHitZone.TitleCycle, NoiseHitZone.PopLecture, NoiseHitZone.PopPause, NoiseHitZone.PopClose, NoiseHitZone.PopExit,
        NoiseHitZone.TabMonitor, NoiseHitZone.TabEffects, NoiseHitZone.TabRealm,
        NoiseHitZone.CycleYear, NoiseHitZone.CycleSemester,
        NoiseHitZone.RestoreYear0, NoiseHitZone.RestoreYear1, NoiseHitZone.RestoreYear2,
        NoiseHitZone.OpenClassProfile, NoiseHitZone.ArchiveYear,
    };

    internal static NoiseHitZone[] ZonesFor(NoisePopoverTab tab)
        => tab == NoisePopoverTab.Effects ? EffectsZones : tab == NoisePopoverTab.Realm ? RealmZones : MonitorZones;

    internal static float PopoverLogicalHeight(NoisePopoverTab tab, bool showSystemMicAction)
    {
        if (tab == NoisePopoverTab.Effects) return EffectsHeight;
        if (tab == NoisePopoverTab.Realm) return RealmHeight;
        return showSystemMicAction ? MonitorHeightWithSystem : MonitorHeightNoSystem;
    }

    public static RectF BadgeRect(in RectF screen, float uiUnit, float anchorX, float anchorY, float userScale, float alertAnim, bool hasEnergyBar)
    {
        float u = MathF.Max(uiUnit, 0.01f);
        float baseW = BaseBadgeW, baseH = BaseBadgeH;
        float scale = MathF.Max(0.05f, userScale);
        float alert = Math.Clamp(alertAnim, 0f, 1f);
        float baseFactor = MathF.Min(scale, MaxLogicalWidth / baseW);
        float bw = baseW * baseFactor * u, bh = baseH * baseFactor * u;
        float bx, by;
        if (float.IsNaN(anchorX) || float.IsNaN(anchorY))
        {
            bx = screen.MaxX - DefaultMargin * u - bw;
            by = screen.MinY + DefaultMargin * u;
        }
        else { bx = anchorX; by = anchorY; }
        float scx = (screen.MinX + screen.MaxX) * 0.5f, scy = (screen.MinY + screen.MaxY) * 0.5f;
        bool anchorRight = bx + bw * 0.5f >= scx;
        bool anchorBottom = by + bh * 0.5f >= scy;
        float factor = MathF.Min(scale * (1f + AlertGrow * alert), MaxLogicalWidth / baseW);
        float w = baseW * factor * u, h = baseH * factor * u;
        float left = anchorRight ? bx + bw - w : bx;
        float top = anchorBottom ? by + bh - h : by;
        float m = ScreenMargin * u;
        float minX = screen.MinX + m, maxX = MathF.Max(minX, screen.MaxX - m - w);
        float minY = screen.MinY + m, maxY = MathF.Max(minY, screen.MaxY - m - h);
        return new RectF { MinX = Math.Clamp(left, minX, maxX), MinY = Math.Clamp(top, minY, maxY),
            MaxX = Math.Clamp(left, minX, maxX) + w, MaxY = Math.Clamp(top, minY, maxY) + h };
    }

    public static RectF ResizeGripRect(in RectF badge, float uiUnit)
    {
        float g = GripSize * MathF.Max(uiUnit, 0.01f);
        float w = MathF.Min(g, MathF.Max(0f, badge.MaxX - badge.MinX));
        float h = MathF.Min(g, MathF.Max(0f, badge.MaxY - badge.MinY));
        return new RectF { MinX = badge.MaxX - w, MinY = badge.MaxY - h, MaxX = badge.MaxX, MaxY = badge.MaxY };
    }

    public static RectF PopoverRect(in RectF screen, in RectF badge, float uiUnit, NoisePopoverTab tab, bool showSystemMicAction)
    {
        float u = MathF.Max(uiUnit, 0.01f);
        float w = PopWidth * u;
        float h = PopoverLogicalHeight(tab, showSystemMicAction) * u;
        float margin = ScreenMargin * u;
        float left = badge.MaxX - w;
        if (left < screen.MinX + margin) left = badge.MinX;
        float maxLeft = MathF.Max(screen.MinX + margin, screen.MaxX - margin - w);
        left = Math.Clamp(left, screen.MinX + margin, maxLeft);
        float gap = PopGapV * u;
        float belowTop = badge.MaxY + gap, aboveTop = badge.MinY - gap - h;
        float top = belowTop + h <= screen.MaxY - margin ? belowTop
            : aboveTop >= screen.MinY + margin ? aboveTop : belowTop;
        float maxTop = MathF.Max(screen.MinY + margin, screen.MaxY - margin - h);
        top = Math.Clamp(top, screen.MinY + margin, maxTop);
        return new RectF { MinX = left, MinY = top, MaxX = left + w, MaxY = top + h };
    }

    public static NoisePopoverRects BuildPopover(in RectF screen, in RectF badge, float uiUnit, NoisePopoverTab tab,
        NoiseScheduleMode schedMode, bool showSystemMicAction)
    {
        float u = MathF.Max(uiUnit, 0.01f);
        RectF pop = PopoverRect(screen, badge, u, tab, showSystemMicAction);
        return tab == NoisePopoverTab.Monitor
            ? BuildMonitorRects(pop, u, schedMode, showSystemMicAction)
            : tab == NoisePopoverTab.Effects
                ? BuildEffectsRects(pop, u, schedMode, showSystemMicAction)
                : BuildRealmRects(pop, u, schedMode, showSystemMicAction);
    }

    private static RectF Make(float x, float y, float w, float h)
        => new() { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };

    private static (RectF Title, RectF Lecture, RectF Pause, RectF Close, RectF TabTrack,
        RectF TabMonitor, RectF TabEffects, RectF TabRealm, RectF FooterText, RectF PopExit) FrameRects(RectF pop, float u)
    {
        float x0 = pop.MinX + PopPadX * u;
        float innerW = (PopWidth - 2f * PopPadX) * u;
        float headerY = pop.MinY + PopPadTop * u, headerH = HeaderH * u;
        RectF close = Make(pop.MaxX - PopPadX * u - HeaderCloseW * u, headerY, HeaderCloseW * u, headerH);
        RectF pause = Make(close.MinX - HeaderBtnGap * u - HeaderPauseW * u, headerY, HeaderPauseW * u, headerH);
        RectF lecture = Make(pause.MinX - HeaderBtnGap * u - HeaderLectureW * u, headerY, HeaderLectureW * u, headerH);
        RectF title = Make(x0, headerY, MathF.Max(0f, lecture.MinX - 8f * u - x0), headerH);
        float tabY = headerY + headerH + HeaderGap * u;
        RectF track = Make(x0, tabY, innerW, TabTrackH * u);
        float tp = TabPad * u, th = (TabTrackH - 2f * TabPad) * u, tg = 3f * u;
        float tw = (innerW - 2f * tp - 2f * tg) / 3f;
        RectF tm = Make(x0 + tp, tabY + tp, tw, th);
        RectF te = Make(tm.MaxX + tg, tabY + tp, tw, th);
        RectF tr = Make(te.MaxX + tg, tabY + tp, tw, th);
        float footerY = pop.MaxY - PopPadBottom * u - FooterH * u;
        RectF exit = Make(pop.MaxX - PopPadX * u - FooterExitW * u, footerY, FooterExitW * u, FooterH * u);
        RectF ftext = Make(x0, footerY, MathF.Max(0f, exit.MinX - 8f * u - x0), FooterH * u);
        return (title, lecture, pause, close, track, tm, te, tr, ftext, exit);
    }

    private static NoisePopoverRects BuildMonitorRects(RectF pop, float u, NoiseScheduleMode schedMode, bool showSystemMicAction)
    {
        var fr = FrameRects(pop, u);
        float x0 = pop.MinX + PopPadX * u, innerW = (PopWidth - 2f * PopPadX) * u;
        float pad = CardPad * u, cx = x0 + pad, cw = innerW - 2f * pad, gap = RowGap * u;
        float y = pop.MinY + PopTopBlock * u;
        RectF card0 = Make(x0, y, innerW, MonitorCard0H * u);
        float cy = y + pad + (SecTitleH + SecTitleGap) * u;
        float rh32 = RowH32 * u, rh30 = RowH * u, pw = (cw - 2f * 4f * u) / 3f;
        RectF p0 = Make(cx, cy, pw, rh32), p1 = Make(p0.MaxX + 4f * u, cy, pw, rh32), p2 = Make(p1.MaxX + 4f * u, cy, pw, rh32);
        cy += rh32 + gap;
        float sw = 42f * u;
        RectF redM = Make(cx, cy, sw, rh32), redP = Make(cx + cw - sw, cy, sw, rh32);
        cy += rh32 + gap;
        RectF holdM = Make(cx, cy, sw, rh32), holdP = Make(cx + cw - sw, cy, sw, rh32);

        y = card0.MaxY + CardGap * u;
        RectF card1 = Make(x0, y, innerW, MonitorCard1H * u);
        cy = y + pad + (SecTitleH + SecTitleGap) * u;
        float sep = 6f * u, usable2 = cw - sep;
        RectF mic = Make(cx, cy, usable2 * 0.52f, rh32), calib = Make(cx + usable2 * 0.52f + sep, cy, usable2 * 0.48f, rh32);
        cy += rh32 + gap;
        float thirdW = (cw - 2f * 5f * u) / 3f;
        RectF flash = Make(cx, cy, thirdW, rh30), autoL = Make(flash.MaxX + 5f * u, cy, thirdW, rh30), sound = Make(autoL.MaxX + 5f * u, cy, thirdW, rh30);
        cy += rh30 + gap;
        float halfW = usable2 * 0.5f;
        RectF resetE = Make(cx, cy, halfW, rh30), resetD = Make(cx + halfW + sep, cy, halfW, rh30);
        RectF openSys = showSystemMicAction ? Make(x0, card1.MaxY + CardGap * u, innerW, ActionH * u) : RectF.Empty;
        return new NoisePopoverRects
        {
            Tab = NoisePopoverTab.Monitor, SchedMode = schedMode, ShowSystemMicAction = showSystemMicAction, Popover = pop,
            TitleCycle = fr.Title, PopLecture = fr.Lecture, PopPause = fr.Pause, PopClose = fr.Close, PopExit = fr.PopExit,
            TabTrack = fr.TabTrack, TabMonitor = fr.TabMonitor, TabEffects = fr.TabEffects, TabRealm = fr.TabRealm,
            Card0 = card0, Card1 = card1, FooterText = fr.FooterText,
            PresetSelfStudy = p0, PresetExam = p1, PresetDiscussion = p2,
            RedMinus = redM, RedPlus = redP, HoldMinus = holdM, HoldPlus = holdP,
            MicCycle = mic, CalibrateBtn = calib, ToggleScreenFlash = flash, ToggleAutoLecture = autoL, ToggleSound = sound,
            ResetExceedCount = resetE, ResetDefaults = resetD, OpenSystemMic = openSys,
        };
    }

    private static NoisePopoverRects BuildEffectsRects(RectF pop, float u, NoiseScheduleMode schedMode, bool showSystemMicAction)
    {
        var fr = FrameRects(pop, u);
        float x0 = pop.MinX + PopPadX * u, innerW = (PopWidth - 2f * PopPadX) * u;
        float pad = CardPad * u, cx = x0 + pad, cw = innerW - 2f * pad, gap = RowGap * u;
        float rh30 = RowH * u, rh32 = RowH32 * u;
        float y = pop.MinY + PopTopBlock * u;
        RectF card0 = Make(x0, y, innerW, EffectsCard0H * u);
        float cy = y + pad + (SecTitleH + SecTitleGap) * u;
        float ew = (cw - 8f * u) / 3f;
        RectF e0 = Make(cx, cy, ew, rh32), e1 = Make(e0.MaxX + 4f * u, cy, ew, rh32), e2 = Make(e1.MaxX + 4f * u, cy, ew, rh32);

        y = card0.MaxY + CardGap * u;
        RectF card1 = Make(x0, y, innerW, EffectsCard1H * u);
        cy = y + pad + (SecTitleH + SecTitleGap) * u;
        float halfW = (cw - 6f * u) * 0.5f;
        RectF sMan = Make(cx, cy, halfW, rh30), sDay = Make(cx + halfW + 6f * u, cy, halfW, rh30);
        cy += rh30 + gap;
        RectF stM = RectF.Empty, stP = RectF.Empty, pM = RectF.Empty, pP = RectF.Empty;
        RectF d0 = RectF.Empty, d1 = RectF.Empty, d2 = RectF.Empty, d3 = RectF.Empty;
        float sw = 32f * u;
        if (schedMode == NoiseScheduleMode.DailySchedule)
        {
            stM = Make(cx, cy, sw, rh30); stP = Make(cx + halfW - sw, cy, sw, rh30);
            pM = Make(cx + halfW + 6f * u, cy, sw, rh30); pP = Make(cx + cw - sw, cy, sw, rh30);
        }
        else
        {
            float qw = (cw - 15f * u) / 4f;
            d0 = Make(cx, cy, qw, rh30); d1 = Make(d0.MaxX + 5f * u, cy, qw, rh30);
            d2 = Make(d1.MaxX + 5f * u, cy, qw, rh30); d3 = Make(d2.MaxX + 5f * u, cy, qw, rh30);
        }
        cy += rh30 + gap;
        RectF durM = Make(cx, cy, sw, rh30), durP = Make(cx + halfW - sw, cy, sw, rh30);
        RectF brkM = Make(cx + halfW + 6f * u, cy, sw, rh30), brkP = Make(cx + cw - sw, cy, sw, rh30);
        cy += rh30 + 5f * u;
        RectF info = Make(cx, cy, cw, InfoH * u);

        y = card1.MaxY + CardGap * u;
        RectF card2 = Make(x0, y, innerW, EffectsCard2H * u);
        cy = y + pad;
        float wpGap = 6f * u, wpUsable = cw - wpGap;
        RectF toggleWp = Make(cx, cy, wpUsable * 0.46f, rh32);
        RectF wpTheme = Make(toggleWp.MaxX + wpGap, cy, wpUsable * 0.54f, rh32);
        cy += rh32 + gap;
        float actGap = 5f * u, actUsable = cw - 2f * actGap;
        RectF resetE = Make(cx, cy, actUsable * 0.27f, ActionH * u);
        RectF finSnd = Make(resetE.MaxX + actGap, cy, actUsable * 0.28f, ActionH * u);
        RectF preview = Make(finSnd.MaxX + actGap, cy, actUsable * 0.45f, ActionH * u);
        return new NoisePopoverRects
        {
            Tab = NoisePopoverTab.Effects, SchedMode = schedMode, ShowSystemMicAction = showSystemMicAction, Popover = pop,
            TitleCycle = fr.Title, PopLecture = fr.Lecture, PopPause = fr.Pause, PopClose = fr.Close, PopExit = fr.PopExit,
            TabTrack = fr.TabTrack, TabMonitor = fr.TabMonitor, TabEffects = fr.TabEffects, TabRealm = fr.TabRealm,
            Card0 = card0, Card1 = card1, Card2 = card2, FooterText = fr.FooterText,
            EffectNone = e0, EffectThreeFlowers = e1, EffectFiveElements = e2,
            SchedManual = sMan, SchedDaily = sDay,
            StartTimeMinus = stM, StartTimePlus = stP, PeriodMinus = pM, PeriodPlus = pP,
            BreakMinus = brkM, BreakPlus = brkP,
            DurPreset0 = d0, DurPreset1 = d1, DurPreset2 = d2, DurPreset3 = d3,
            DurMinus = durM, DurPlus = durP, PreviewInfo = info,
            ToggleWallpaper = toggleWp, WallpaperThemeCycle = wpTheme, ToggleFinaleSound = finSnd,
            ResetEnergy = resetE, PreviewFinale = preview,
        };
    }

    private static NoisePopoverRects BuildRealmRects(RectF pop, float u, NoiseScheduleMode schedMode, bool showSystemMicAction)
    {
        var fr = FrameRects(pop, u);
        float x0 = pop.MinX + PopPadX * u, innerW = (PopWidth - 2f * PopPadX) * u;
        float pad = CardPad * u, cx = x0 + pad, cw = innerW - 2f * pad, gap = RowGap * u;
        float y = pop.MinY + PopTopBlock * u;
        RectF realmCard = Make(x0, y, innerW, RealmCardH * u);
        y += RealmCardH * u + 5f * u;
        RectF badgeStrip = Make(x0, y, innerW, BadgeStripH * u);
        y += BadgeStripH * u + CardGap * u;
        RectF card1 = Make(x0, y, innerW, RealmCard1H * u);
        float cy = y + pad + (SecTitleH + SecTitleGap) * u;
        float halfW = (cw - 6f * u) * 0.5f;
        RectF cycYear = Make(cx, cy, halfW, RowH * u), cycSem = Make(cx + halfW + 6f * u, cy, halfW, RowH * u);
        cy += RowH * u + gap;
        float rowH = YearRowH * u, rowGap = YearRowGap * u, btnW = 60f * u;
        RectF btn0 = Make(cx + cw - btnW, cy, btnW, rowH);
        cy += rowH + rowGap;
        RectF btn1 = Make(cx + cw - btnW, cy, btnW, rowH);
        cy += rowH + rowGap;
        RectF btn2 = Make(cx + cw - btnW, cy, btnW, rowH);
        cy += rowH + gap;
        float sep = 6f * u, usable = cw - sep, leftW = usable * 0.44f;
        RectF openClass = Make(cx, cy, leftW, RowH32 * u);
        RectF archive = Make(cx + leftW + sep, cy, usable - leftW, RowH32 * u);
        return new NoisePopoverRects
        {
            Tab = NoisePopoverTab.Realm, SchedMode = schedMode, ShowSystemMicAction = showSystemMicAction, Popover = pop,
            TitleCycle = fr.Title, PopLecture = fr.Lecture, PopPause = fr.Pause, PopClose = fr.Close, PopExit = fr.PopExit,
            TabTrack = fr.TabTrack, TabMonitor = fr.TabMonitor, TabEffects = fr.TabEffects, TabRealm = fr.TabRealm,
            Card1 = card1, FooterText = fr.FooterText, CareerSummary = fr.FooterText,
            RealmCard = realmCard, BadgeStrip = badgeStrip, CycleYear = cycYear, CycleSemester = cycSem,
            RestoreYear0 = btn0, RestoreYear1 = btn1, RestoreYear2 = btn2,
            OpenClassProfile = openClass, ArchiveYear = archive,
        };
    }

    public static NoiseHitZone HitTestBadge(in RectF badge, float uiUnit, float x, float y)
    {
        if (!badge.Contains(x, y)) return NoiseHitZone.None;
        return ResizeGripRect(badge, uiUnit).Contains(x, y) ? NoiseHitZone.ResizeGrip : NoiseHitZone.BadgeBody;
    }

    public static NoiseHitZone HitTestPopover(in NoisePopoverRects rects, float x, float y)
    {
        var zones = ZonesFor(rects.Tab);
        for (int i = 0; i < zones.Length; i++)
        {
            RectF r = rects.RectFor(zones[i]);
            if (!r.IsEmpty && r.Contains(x, y)) return zones[i];
        }
        return rects.Popover.Contains(x, y) ? NoiseHitZone.PopoverBody : NoiseHitZone.None;
    }
}
