// [职责] 课堂实时分贝仪纯几何排版与命中：统一尺寸徽章、精简双页签弹层（课堂监测/自习作息与特效）、控件矩形与互不重叠命中（零 Win32/D2D 依赖）
// [测试] --unittest NoiseMeter

using System;

namespace InkEngine;

internal enum NoisePopoverTab { Monitor = 0, Effects = 1, Realm = 2 }

internal enum NoiseHitZone
{
    None = 0, BadgeBody, ResizeGrip, TitleCycle, PopLecture, PopPause, PopClose, TabMonitor, TabEffects,
    PresetSelfStudy, PresetExam, PresetDiscussion,
    RedMinus, RedPlus, HoldMinus, HoldPlus,
    MicCycle, CalibrateBtn, ToggleScreenFlash, ToggleAutoLecture, ToggleSound,
    ResetExceedCount, ResetDefaults, OpenSystemMic,
    EffectNone, EffectThreeFlowers, EffectFiveElements,
    SchedManual, SchedDaily, StartTimeMinus, StartTimePlus, PeriodMinus, PeriodPlus,
    BreakMinus, BreakPlus,
    DurPreset0, DurPreset1, DurPreset2, DurPreset3,
    DurMinus, DurPlus, ResetEnergy, PreviewFinale, PopoverBody,
    ToggleWallpaper, WallpaperThemeCycle,
    TabRealm, CycleYear, CycleSemester, ArchiveYear, RestoreYear0, RestoreYear1, RestoreYear2, OpenClassProfile, ToggleFinaleSound,
}

/// <summary>弹层内所有可交互控件的矩形快照；RectFor 对非当前页签/非当前计时模式返回 Empty。</summary>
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
    public RectF TabMonitor { get; init; }
    public RectF TabEffects { get; init; }
    public RectF TabRealm { get; init; }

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
    public RectF ResetEnergy { get; init; }
    public RectF ToggleFinaleSound { get; init; }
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
        bool daily = SchedMode == NoiseScheduleMode.DailySchedule;
        switch (zone)
        {
            case NoiseHitZone.None: return RectF.Empty;
            case NoiseHitZone.PopoverBody: return Popover;
            case NoiseHitZone.TitleCycle: return TitleCycle;
            case NoiseHitZone.PopLecture: return PopLecture;
            case NoiseHitZone.PopPause: return PopPause;
            case NoiseHitZone.PopClose: return PopClose;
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
            case NoiseHitZone.ToggleFinaleSound: return e ? ToggleFinaleSound : RectF.Empty;
            case NoiseHitZone.PreviewFinale: return e ? PreviewFinale : RectF.Empty;
            case NoiseHitZone.ToggleWallpaper: return e ? ToggleWallpaper : RectF.Empty;
            case NoiseHitZone.WallpaperThemeCycle: return e ? WallpaperThemeCycle : RectF.Empty;
            case NoiseHitZone.CycleYear: return Tab == NoisePopoverTab.Realm ? CycleYear : RectF.Empty;
            case NoiseHitZone.CycleSemester: return Tab == NoisePopoverTab.Realm ? CycleSemester : RectF.Empty;
            case NoiseHitZone.ArchiveYear: return Tab == NoisePopoverTab.Realm ? ArchiveYear : RectF.Empty;
            case NoiseHitZone.OpenClassProfile: return Tab == NoisePopoverTab.Realm ? OpenClassProfile : RectF.Empty;
            case NoiseHitZone.RestoreYear0: return Tab == NoisePopoverTab.Realm ? RestoreYear0 : RectF.Empty;
            case NoiseHitZone.RestoreYear1: return Tab == NoisePopoverTab.Realm ? RestoreYear1 : RectF.Empty;
            case NoiseHitZone.RestoreYear2: return Tab == NoisePopoverTab.Realm ? RestoreYear2 : RectF.Empty;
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

    private const float PopWidth = 308f;
    private const float PopPadX = 14f, PopPadTop = 10f, PopPadBottom = 10f;
    private const float HeaderH = 32f, HeaderGap = 4f, TabH = 30f, TabGap = 6f;
    private const float RowH = 30f, RowGap = 4f, PrimaryH = 32f, ActionH = 34f, InfoH = 24f, InfoGap = 8f, PopGapV = 6f;
    private const float HeaderPauseW = 50f, HeaderPauseGap = 4f, HeaderCloseW = 30f, HeaderLectureW = 50f;
    private const float PopTopBlock = PopPadTop + HeaderH + HeaderGap + TabH + TabGap; // 82
    private const float MonitorHeightNoSystem = PopTopBlock + 5f * RowH + PrimaryH + 5f * RowGap + PopPadBottom; // 294
    private const float MonitorHeightWithSystem = MonitorHeightNoSystem + RowGap + ActionH; // 332
    private const float EffectsHeight = PopTopBlock + 5f * RowH + InfoH + ActionH + 5f * RowGap + InfoGap + PopPadBottom; // 328
    private const float RealmCardH = 74f, BadgeStripH = 22f, YearRowH = 28f, YearRowGap = 3f, CareerH = 16f;
    private const float RealmHeight = PopTopBlock + RealmCardH + 4f + BadgeStripH + 4f + RowH + 4f + (3f * YearRowH + 2f * YearRowGap) + 4f + CareerH + 4f + RowH + PopPadBottom; // 374

    private static readonly NoiseHitZone[] MonitorZones =
    {
        NoiseHitZone.TitleCycle, NoiseHitZone.PopLecture, NoiseHitZone.PopPause, NoiseHitZone.PopClose, NoiseHitZone.TabMonitor, NoiseHitZone.TabEffects, NoiseHitZone.TabRealm,
        NoiseHitZone.PresetSelfStudy, NoiseHitZone.PresetExam, NoiseHitZone.PresetDiscussion,
        NoiseHitZone.RedMinus, NoiseHitZone.RedPlus, NoiseHitZone.HoldMinus, NoiseHitZone.HoldPlus,
        NoiseHitZone.MicCycle, NoiseHitZone.CalibrateBtn, NoiseHitZone.ToggleScreenFlash, NoiseHitZone.ToggleAutoLecture, NoiseHitZone.ToggleSound,
        NoiseHitZone.ResetExceedCount, NoiseHitZone.ResetDefaults, NoiseHitZone.OpenSystemMic,
    };

    private static readonly NoiseHitZone[] EffectsZones =
    {
        NoiseHitZone.TitleCycle, NoiseHitZone.PopLecture, NoiseHitZone.PopPause, NoiseHitZone.PopClose, NoiseHitZone.TabMonitor, NoiseHitZone.TabEffects, NoiseHitZone.TabRealm,
        NoiseHitZone.EffectNone, NoiseHitZone.EffectThreeFlowers, NoiseHitZone.EffectFiveElements,
        NoiseHitZone.SchedManual, NoiseHitZone.SchedDaily,
        NoiseHitZone.StartTimeMinus, NoiseHitZone.StartTimePlus, NoiseHitZone.PeriodMinus, NoiseHitZone.PeriodPlus,
        NoiseHitZone.BreakMinus, NoiseHitZone.BreakPlus,
        NoiseHitZone.DurPreset0, NoiseHitZone.DurPreset1, NoiseHitZone.DurPreset2, NoiseHitZone.DurPreset3,
        NoiseHitZone.DurMinus, NoiseHitZone.DurPlus, NoiseHitZone.ResetEnergy, NoiseHitZone.ToggleFinaleSound, NoiseHitZone.PreviewFinale,
        NoiseHitZone.ToggleWallpaper, NoiseHitZone.WallpaperThemeCycle,
    };

    private static readonly NoiseHitZone[] RealmZones =
    {
        NoiseHitZone.TitleCycle, NoiseHitZone.PopLecture, NoiseHitZone.PopPause, NoiseHitZone.PopClose,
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

    /// <summary>
    /// 统一徽章几何：所有特效模式均为 156×78，乘 userScale 与警戒放大（1+0.55·alert），逻辑宽封顶 380。
    /// 默认右上距边 20u；按基础框中心所在半屏锁定靠边一侧，放大只向屏内生长，四边 8u 夹紧。
    /// </summary>
    public static RectF BadgeRect(in RectF screen, float uiUnit, float anchorX, float anchorY, float userScale, float alertAnim, bool hasEnergyBar)
    {
        float u = MathF.Max(uiUnit, 0.01f);
        float baseW = BaseBadgeW, baseH = BaseBadgeH;
        float scale = MathF.Max(0.05f, userScale);
        float alert = Math.Clamp(alertAnim, 0f, 1f);
        float baseFactor = MathF.Min(scale, MaxLogicalWidth / baseW);
        float bw = baseW * baseFactor * u;
        float bh = baseH * baseFactor * u;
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
        float w = baseW * factor * u;
        float h = baseH * factor * u;
        float left = anchorRight ? bx + bw - w : bx;
        float top = anchorBottom ? by + bh - h : by;
        float m = ScreenMargin * u;
        float minX = screen.MinX + m, maxX = MathF.Max(minX, screen.MaxX - m - w);
        float minY = screen.MinY + m, maxY = MathF.Max(minY, screen.MaxY - m - h);
        left = Math.Clamp(left, minX, maxX);
        top = Math.Clamp(top, minY, maxY);
        return new RectF { MinX = left, MinY = top, MaxX = left + w, MaxY = top + h };
    }

    /// <summary>右下角 28u×28u 缩放热区（夹在徽章内部）。</summary>
    public static RectF ResizeGripRect(in RectF badge, float uiUnit)
    {
        float g = GripSize * MathF.Max(uiUnit, 0.01f);
        float w = MathF.Min(g, MathF.Max(0f, badge.MaxX - badge.MinX));
        float h = MathF.Min(g, MathF.Max(0f, badge.MaxY - badge.MinY));
        return new RectF { MinX = badge.MaxX - w, MinY = badge.MaxY - h, MaxX = badge.MaxX, MaxY = badge.MaxY };
    }

    /// <summary>弹层外框：宽 308u、高 294u（含系统权限行 332u）；优先贴徽章下方右对齐，下方不够翻到上方，四周 8u 夹紧。</summary>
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
        float belowTop = badge.MaxY + gap;
        float aboveTop = badge.MinY - gap - h;
        float top;
        if (belowTop + h <= screen.MaxY - margin) top = belowTop;
        else if (aboveTop >= screen.MinY + margin) top = aboveTop;
        else top = belowTop;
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

    private static (RectF Title, RectF Lecture, RectF Pause, RectF Close, RectF TabMonitor, RectF TabEffects, RectF TabRealm) FrameRects(RectF pop, float u)
    {
        float x0 = pop.MinX + PopPadX * u;
        float innerW = (PopWidth - 2f * PopPadX) * u;
        float headerY = pop.MinY + PopPadTop * u;
        float headerH = HeaderH * u;
        RectF close = Make(pop.MaxX - PopPadX * u - HeaderCloseW * u, headerY, HeaderCloseW * u, headerH);
        RectF pause = Make(close.MinX - HeaderPauseGap * u - HeaderPauseW * u, headerY, HeaderPauseW * u, headerH);
        RectF lecture = Make(pause.MinX - HeaderPauseGap * u - HeaderLectureW * u, headerY, HeaderLectureW * u, headerH);
        RectF title = Make(x0, headerY, MathF.Max(0f, lecture.MinX - 6f * u - x0), headerH);
        float tabY = headerY + headerH + HeaderGap * u;
        float tabW = (innerW - 2f * RowGap * u) / 3f;
        RectF tm = Make(x0, tabY, tabW, TabH * u);
        RectF te = Make(x0 + tabW + RowGap * u, tabY, tabW, TabH * u);
        return (title, lecture, pause, close, tm, te, Make(x0 + 2f * (tabW + RowGap * u), tabY, tabW, TabH * u));
    }

    private static NoisePopoverRects BuildMonitorRects(RectF pop, float u, NoiseScheduleMode schedMode, bool showSystemMicAction)
    {
        var fr = FrameRects(pop, u);
        float x0 = pop.MinX + PopPadX * u;
        float innerW = (PopWidth - 2f * PopPadX) * u;
        float rh = RowH * u, gap = RowGap * u;
        float y = pop.MinY + PopTopBlock * u;
        float pw = (innerW - 2f * gap) / 3f;
        RectF preset0 = Make(x0, y, pw, rh), preset1 = Make(x0 + pw + gap, y, pw, rh);
        RectF preset2 = Make(x0 + 2f * (pw + gap), y, pw, rh);
        y += rh + gap;
        float sw = 44f * u;
        RectF redMinus = Make(x0, y, sw, rh), redPlus = Make(x0 + innerW - sw, y, sw, rh);
        y += rh + gap;
        RectF holdMinus = Make(x0, y, sw, rh), holdPlus = Make(x0 + innerW - sw, y, sw, rh);
        y += rh + gap;
        float ch = PrimaryH * u, sep = 6f * u, usable = innerW - sep, thirdW = (innerW - 2f * gap) / 3f;
        RectF mic = Make(x0, y, usable * 0.54f, ch);
        RectF calib = Make(x0 + usable * 0.54f + sep, y, usable * 0.46f, ch);
        y += ch + gap;
        float halfW = (innerW - sep) * 0.5f;
        RectF flash = Make(x0, y, thirdW, rh), autoLecture = Make(x0 + thirdW + gap, y, thirdW, rh);
        RectF sound = Make(x0 + 2f * (thirdW + gap), y, thirdW, rh);
        y += rh + gap;
        RectF resetExceed = Make(x0, y, halfW, rh), resetDefaults = Make(x0 + halfW + sep, y, halfW, rh);
        y += rh + gap;
        RectF openSystem = showSystemMicAction ? Make(x0, y, innerW, ActionH * u) : RectF.Empty;
        return new NoisePopoverRects
        {
            Tab = NoisePopoverTab.Monitor, SchedMode = schedMode, ShowSystemMicAction = showSystemMicAction, Popover = pop,
            TitleCycle = fr.Title, PopLecture = fr.Lecture, PopPause = fr.Pause, PopClose = fr.Close, TabMonitor = fr.TabMonitor, TabEffects = fr.TabEffects, TabRealm = fr.TabRealm,
            PresetSelfStudy = preset0, PresetExam = preset1, PresetDiscussion = preset2,
            RedMinus = redMinus, RedPlus = redPlus, HoldMinus = holdMinus, HoldPlus = holdPlus,
            MicCycle = mic, CalibrateBtn = calib, ToggleScreenFlash = flash, ToggleAutoLecture = autoLecture, ToggleSound = sound,
            ResetExceedCount = resetExceed, ResetDefaults = resetDefaults, OpenSystemMic = openSystem,
        };
    }

    private static NoisePopoverRects BuildEffectsRects(RectF pop, float u, NoiseScheduleMode schedMode, bool showSystemMicAction)
    {
        var fr = FrameRects(pop, u);
        float x0 = pop.MinX + PopPadX * u;
        float innerW = (PopWidth - 2f * PopPadX) * u;
        float rh = RowH * u, gap = RowGap * u;
        float y = pop.MinY + PopTopBlock * u;
        float ew = (innerW - 2f * gap) / 3f;
        RectF effectNone = Make(x0, y, ew, rh), effectThree = Make(x0 + ew + gap, y, ew, rh);
        RectF effectFive = Make(x0 + 2f * (ew + gap), y, ew, rh);
        y += rh + gap;
        float halfW = (innerW - gap) * 0.5f;
        RectF schedManual = Make(x0, y, halfW, rh), schedDaily = Make(x0 + halfW + gap, y, halfW, rh);
        y += rh + gap;
        RectF stMinus = RectF.Empty, stPlus = RectF.Empty, pMinus = RectF.Empty, pPlus = RectF.Empty;
        RectF d0 = RectF.Empty, d1 = RectF.Empty, d2 = RectF.Empty, d3 = RectF.Empty;
        if (schedMode == NoiseScheduleMode.DailySchedule)
        {
            float sw = 30f * u;
            stMinus = Make(x0, y, sw, rh);
            stPlus = Make(x0 + halfW - sw, y, sw, rh);
            pMinus = Make(x0 + halfW + gap, y, sw, rh);
            pPlus = Make(x0 + innerW - sw, y, sw, rh);
        }
        else
        {
            float qw = (innerW - 3f * gap) / 4f;
            d0 = Make(x0, y, qw, rh);
            d1 = Make(x0 + qw + gap, y, qw, rh);
            d2 = Make(x0 + 2f * (qw + gap), y, qw, rh);
            d3 = Make(x0 + 3f * (qw + gap), y, qw, rh);
        }
        y += rh + gap;
        float sw2 = 30f * u;
        RectF durMinus = Make(x0, y, sw2, rh), durPlus = Make(x0 + halfW - sw2, y, sw2, rh);
        RectF breakMinus = Make(x0 + halfW + gap, y, sw2, rh), breakPlus = Make(x0 + innerW - sw2, y, sw2, rh);
        y += rh + gap;
        RectF info = Make(x0, y, innerW, InfoH * u);
        y += InfoH * u + InfoGap * u;
        float wpW = (innerW - 6f * u) * 0.46f;
        RectF toggleWallpaper = Make(x0, y, wpW, rh);
        RectF wallpaperTheme = Make(x0 + wpW + 6f * u, y, innerW - wpW - 6f * u, rh);
        y += rh + gap;
        float actionUsable = innerW - 8f * u;
        float actionGap = 4f * u;
        RectF resetEnergy = Make(x0, y, actionUsable * 0.27f, ActionH * u);
        RectF toggleFinaleSound = Make(resetEnergy.MaxX + actionGap, y, actionUsable * 0.27f, ActionH * u);
        RectF preview = Make(toggleFinaleSound.MaxX + actionGap, y, actionUsable * 0.46f, ActionH * u);
        return new NoisePopoverRects
        {
            Tab = NoisePopoverTab.Effects, SchedMode = schedMode, ShowSystemMicAction = showSystemMicAction, Popover = pop,
            TitleCycle = fr.Title, PopLecture = fr.Lecture, PopPause = fr.Pause, PopClose = fr.Close, TabMonitor = fr.TabMonitor, TabEffects = fr.TabEffects, TabRealm = fr.TabRealm,
            EffectNone = effectNone, EffectThreeFlowers = effectThree, EffectFiveElements = effectFive,
            SchedManual = schedManual, SchedDaily = schedDaily,
            StartTimeMinus = stMinus, StartTimePlus = stPlus, PeriodMinus = pMinus, PeriodPlus = pPlus,
            BreakMinus = breakMinus, BreakPlus = breakPlus,
            DurPreset0 = d0, DurPreset1 = d1, DurPreset2 = d2, DurPreset3 = d3,
            DurMinus = durMinus, DurPlus = durPlus, PreviewInfo = info,
            ToggleWallpaper = toggleWallpaper, WallpaperThemeCycle = wallpaperTheme,
            ResetEnergy = resetEnergy, ToggleFinaleSound = toggleFinaleSound, PreviewFinale = preview,
        };
    }

    private static NoisePopoverRects BuildRealmRects(RectF pop, float u, NoiseScheduleMode schedMode, bool showSystemMicAction)
    {
        var fr = FrameRects(pop, u);
        float x0 = pop.MinX + PopPadX * u;
        float innerW = (PopWidth - 2f * PopPadX) * u;
        float gap = RowGap * u;
        float y = pop.MinY + PopTopBlock * u;
        RectF card = Make(x0, y, innerW, RealmCardH * u);
        y += RealmCardH * u + 4f * u;
        RectF badgeStrip = Make(x0, y, innerW, BadgeStripH * u);
        y += BadgeStripH * u + 4f * u;
        float halfW = (innerW - gap) * 0.5f;
        RectF cycleYear = Make(x0, y, halfW, RowH * u);
        RectF cycleSemester = Make(x0 + halfW + gap, y, halfW, RowH * u);
        y += RowH * u + 4f * u;
        float rowH = YearRowH * u, rowGap = YearRowGap * u, btnW = 56f * u;
        RectF row0 = Make(x0, y, innerW, rowH);
        RectF btn0 = Make(row0.MaxX - btnW, y, btnW, rowH);
        y += rowH + rowGap;
        RectF row1 = Make(x0, y, innerW, rowH);
        RectF btn1 = Make(row1.MaxX - btnW, y, btnW, rowH);
        y += rowH + rowGap;
        RectF row2 = Make(x0, y, innerW, rowH);
        RectF btn2 = Make(row2.MaxX - btnW, y, btnW, rowH);
        y += rowH + 4f * u;
        RectF summary = Make(x0, y, innerW, CareerH * u);
        y += CareerH * u + 4f * u;
        float btnUsable = innerW - 6f * u;
        RectF openClass = Make(x0, y, btnUsable * 0.44f, RowH * u);
        RectF archive = Make(x0 + btnUsable * 0.44f + 6f * u, y, btnUsable * 0.56f, RowH * u);
        return new NoisePopoverRects
        {
            Tab = NoisePopoverTab.Realm, SchedMode = schedMode, ShowSystemMicAction = showSystemMicAction, Popover = pop,
            TitleCycle = fr.Title, PopLecture = fr.Lecture, PopPause = fr.Pause, PopClose = fr.Close,
            TabMonitor = fr.TabMonitor, TabEffects = fr.TabEffects, TabRealm = fr.TabRealm,
            RealmCard = card, BadgeStrip = badgeStrip, CycleYear = cycleYear, CycleSemester = cycleSemester,
            RestoreYear0 = btn0, RestoreYear1 = btn1, RestoreYear2 = btn2,
            CareerSummary = summary, OpenClassProfile = openClass, ArchiveYear = archive,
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
