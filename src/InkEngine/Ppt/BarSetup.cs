// [职责] 四个浮动条（侧边翻页条 / 底部翻页条 / 放大条 / 批注栏）各自的大小、透明度、方向、开关，以及设置页里用鼠标摆条的手势。
// [入口] 引擎 `Bars`（字段）；界面经 IEngineCommands.SetBarScale / SetBarOpacity / SetBarOn / SetBarVertical / ResetBar；快照 BarsView。
// [读写状态] 只持有自己的设置和这一次手势；位置仍归各条自己（_pptBarX / _docZoomBar / SidePos / 批注栏的 mainBarX）。
// [落盘 Key] bars.*（默认值不写项）；bars.own = "1" 表示已经和「整体大小 / 共用透明度」脱钩。
// [测试] --unittest BarSetup

using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace InkEngine;

/// <summary>老师嘴里的四个条。左右两条侧边翻页条算一个：大小和透明度一起调，开关和位置各管各的。</summary>
public enum BarKind { Side, Page, Zoom, Main }

/// <summary>一个条的大小和外框不透明度（都是 1 = 标准）。</summary>
public readonly record struct BarLook(float Scale, float Opacity);

/// <summary>给界面看的只读快照（值类型，随 UiState 一起推，不分配）。</summary>
public readonly record struct BarsView(BarLook Side, BarLook Page, BarLook Zoom, BarLook Main,
    bool LeftOn, bool RightOn, bool MainOn, bool PageVertical, bool ZoomVertical, bool LockedInClass)
{
    public BarLook Of(BarKind k) => k switch
    {
        BarKind.Side => Side, BarKind.Page => Page, BarKind.Zoom => Zoom, _ => Main,
    };
}

/// <summary>
/// 2027-01-01 学校反馈："四个条独立设置：独立开关、独立大小、独立位置、独立透明度"。
///
/// 以前大小只有一个「整体大小」、透明度只有一档共用、翻页条和放大条常常焊成一条。
/// 两条规矩保证老用户升级后看着不变：
///   · 第一次启动把当时的整体大小 / 共用透明度原样抄给四个条（<see cref="Adopt"/>），之后各管各的；
///   · 翻页条和放大条**谁也没单独动过就还焊在一起**，一动才拆成两条（<see cref="Detached"/>）。
/// </summary>
public sealed class BarSetup
{
    public const float MinScale = 0.7f, MaxScale = 2f, Step = 0.05f;

    private const int Kinds = 4;
    private static readonly string[] Keys = { "side", "page", "zoom", "main" };
    private readonly float[] _scale = { float.NaN, float.NaN, float.NaN, float.NaN };
    private readonly float[] _opacity = { float.NaN, float.NaN, float.NaN, float.NaN };

    /// <summary>已经和「整体大小」脱钩。没脱钩时（自检、`--uiscale` 临时放大）没单独设过的条照旧跟着它。</summary>
    public bool Adopted;
    /// <summary>翻页条和放大条已经各自成条、各停各的位置，不再听九宫格布局的。</summary>
    public bool Detached;
    public bool PageVertical, ZoomVertical;
    /// <summary>上课时锁定条位置（默认关）：开 = 平时防误拖，只有「设置 → 四个条」里能摆；关 = 老习惯，平时直接拖。</summary>
    public bool LockedInClass;
    /// <summary>左 / 右侧边翻页条的开关。空 = 没单独设过，按老规矩（只有「左右对称」布局才出一侧）。</summary>
    public bool? LeftOn, RightOn;
    /// <summary>左 / 右侧边翻页条的位置（相对屏幕左上角，DPI 逻辑像素）；NaN = 默认贴边居中。</summary>
    public readonly Vector2[] SidePos = { Unset, Unset };
    public bool MainOff;
    /// <summary>没单独设过时，布局自动给的方向和侧边条（引擎每帧算好放这儿，快照只读字段）。</summary>
    public bool AutoVertical;
    public int AutoSides;
    /// <summary>每改一次加一：脏检拿它判"要不要重画"，不用逐项比。</summary>
    public int Version;
    /// <summary>这会儿正在画哪个条：条内共用的画法（箭头、数字、光晕）据此取单位和透明度。</summary>
    public BarKind Drawing = BarKind.Page;
    public readonly BarGrip Grip = new();

    public static readonly Vector2 Unset = new(float.NaN, float.NaN);
    public bool SideExplicit => LeftOn.HasValue || RightOn.HasValue;

    /// <summary>学科方案隔离的全部 bars.* 键（完整采集/还原/清理用同一份名单）。</summary>
    public static readonly string[] PrefKeys =
    {
        "bars.side.scale", "bars.side.opacity",
        "bars.page.scale", "bars.page.opacity",
        "bars.zoom.scale", "bars.zoom.opacity",
        "bars.main.scale", "bars.main.opacity",
        "bars.own", "bars.split", "bars.side.left", "bars.side.right",
        "bars.side.leftX", "bars.side.leftY", "bars.side.rightX", "bars.side.rightY",
        "bars.main.off", "bars.lock",
    };

    /// <summary>翻页条 / 缩放条拖动位置键（学科方案隔离，归属引擎当前条位置）。</summary>
    public static readonly string[] PositionPrefKeys =
    {
        "pptBarX", "pptBarY", "docZoomBarX", "docZoomBarY",
    };

    public void CaptureTo(Action<string, string> save)
    {
        if (save == null) return;
        var inv = CultureInfo.InvariantCulture;
        for (int i = 0; i < Kinds; i++)
        {
            save("bars." + Keys[i] + ".scale",
                float.IsNaN(_scale[i]) ? null : _scale[i].ToString("0.##", inv));
            save("bars." + Keys[i] + ".opacity",
                float.IsNaN(_opacity[i]) ? null : _opacity[i].ToString("0.##", inv));
        }
        save("bars.own", Adopted ? "1" : null);
        save("bars.split", !Detached ? null : (PageVertical ? "v" : "h") + (ZoomVertical ? "v" : "h"));
        save("bars.side.left", LeftOn is bool l ? (l ? "1" : "0") : null);
        save("bars.side.right", RightOn is bool r ? (r ? "1" : "0") : null);
        for (int s = 0; s < 2; s++)
        {
            bool set = !float.IsNaN(SidePos[s].X) && !float.IsNaN(SidePos[s].Y);
            save(SideKey(s, 'X'), set ? SidePos[s].X.ToString("F1", inv) : null);
            save(SideKey(s, 'Y'), set ? SidePos[s].Y.ToString("F1", inv) : null);
        }
        save("bars.main.off", MainOff ? "1" : null);
        save("bars.lock", LockedInClass ? "1" : null);
    }

    public float Scale(BarKind k, float overall)
        => !float.IsNaN(_scale[(int)k]) ? _scale[(int)k] : Adopted ? 1f : overall;

    public float Opacity(BarKind k, float shared)
        => !float.IsNaN(_opacity[(int)k]) ? _opacity[(int)k] : Adopted ? 1f : shared;

    public static float SnapScale(float v)
        => float.IsNaN(v) ? 1f : Math.Clamp(MathF.Round(v / Step) * Step, MinScale, MaxScale);

    public static float SnapOpacity(float v)
        => float.IsNaN(v) ? 1f : Math.Clamp(MathF.Round(v / Step) * Step, 0f, 1f);

    public bool SetScale(BarKind k, float v, Action<string, string> save)
        => Set(_scale, k, SnapScale(v), ".scale", save);

    public bool SetOpacity(BarKind k, float v, Action<string, string> save)
        => Set(_opacity, k, SnapOpacity(v), ".opacity", save);

    private bool Set(float[] to, BarKind k, float v, string field, Action<string, string> save)
    {
        if (MathF.Abs(to[(int)k] - v) < 0.001f) return false;
        to[(int)k] = v;
        save("bars." + Keys[(int)k] + field, v.ToString("0.##", CultureInfo.InvariantCulture));
        Version++;
        return true;
    }

    /// <summary>第一次启动：把现在看得到的大小和透明度原样抄给四个条，从此「整体大小」只管更多菜单。</summary>
    public void Adopt(float overall, float shared, Action<string, string> save)
    {
        if (Adopted) return;
        for (int i = 0; i < Kinds; i++)
        {
            var k = (BarKind)i;
            if (float.IsNaN(_scale[i]) && MathF.Abs(overall - 1f) > 0.001f) SetScale(k, overall, save);
            if (float.IsNaN(_opacity[i]) && shared < 0.995f) SetOpacity(k, shared, save);
        }
        Adopted = true;
        save("bars.own", "1");
        Version++;
    }

    public void Load(Func<string, string> get)
    {
        for (int i = 0; i < Kinds; i++)
        {
            _scale[i] = Num(get("bars." + Keys[i] + ".scale"), SnapScale);
            _opacity[i] = Num(get("bars." + Keys[i] + ".opacity"), SnapOpacity);
        }
        Adopted = get("bars.own") == "1";
        string split = get("bars.split");           // 两个字母：翻页条、放大条各自 h 横 / v 竖
        Detached = split is { Length: 2 };
        PageVertical = Detached && split[0] == 'v';
        ZoomVertical = Detached && split[1] == 'v';
        LeftOn = Flag(get("bars.side.left"));
        RightOn = Flag(get("bars.side.right"));
        MainOff = get("bars.main.off") == "1";
        LockedInClass = get("bars.lock") == "1";
        for (int s = 0; s < 2; s++)
        {
            float x = Num(get(SideKey(s, 'X')), v => v), y = Num(get(SideKey(s, 'Y')), v => v);
            SidePos[s] = float.IsNaN(x) || float.IsNaN(y) ? Unset : new Vector2(x, y);
        }
        Version++;
    }

    public void SaveLayout(Action<string, string> save)
    {
        save("bars.split", !Detached ? null : (PageVertical ? "v" : "h") + (ZoomVertical ? "v" : "h"));
        save("bars.side.left", LeftOn is bool l ? (l ? "1" : "0") : null);
        save("bars.side.right", RightOn is bool r ? (r ? "1" : "0") : null);
        save("bars.main.off", MainOff ? "1" : null);
        save("bars.lock", LockedInClass ? "1" : null);
        for (int s = 0; s < 2; s++)
        {
            bool set = !float.IsNaN(SidePos[s].X);
            save(SideKey(s, 'X'), set ? SidePos[s].X.ToString("F1", CultureInfo.InvariantCulture) : null);
            save(SideKey(s, 'Y'), set ? SidePos[s].Y.ToString("F1", CultureInfo.InvariantCulture) : null);
        }
        Version++;
    }

    private static string SideKey(int side, char axis) => (side == 0 ? "bars.side.left" : "bars.side.right") + axis;

    private static bool? Flag(string raw) => raw switch { "1" => true, "0" => false, _ => null };

    private static float Num(string raw, Func<float, float> snap)
        => float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v)
            ? snap(v) : float.NaN;
}

/// <summary>
/// 设置页里摆条的手势：抓角上的圆点 = 改大小；抓侧边条 = 挪位置（翻页条、放大条、批注栏的挪动还走它们自己那条路）。
/// </summary>
public sealed class BarGrip
{
    public bool Active, Resizing;
    public BarKind Kind;
    /// <summary>抓的是左侧还是右侧那条（只对 <see cref="BarKind.Side"/> 有意义）。</summary>
    public bool Left;
    public Vector2 Grab;          // 挪动：按下点相对条左上角
    public Vector2 Fixed;         // 改大小：不动的那个角
    public Vector2 Diagonal;      // 改大小：按下时从不动角指到手柄
    public float StartScale;
    public RectF StartRect;       // 改大小：按下时条在哪（松手后判断有没有盖住旁边那条）

    /// <summary>圆点半径 / 手指能点中的半径（DPI 逻辑像素）。</summary>
    public const float DotR = 9f, HitR = 20f;

    /// <summary>
    /// 手柄放在**朝屏幕中间**的那个角：条靠着屏幕边，往中间拉才有地方变大，
    /// 靠边的那个角不动，贴底的条放大后还贴底。
    /// </summary>
    public static Vector2 HandleAt(in RectF bar, in RectF screen)
    {
        bool right = bar.MinX + bar.MaxX > screen.MinX + screen.MaxX;
        bool low = bar.MinY + bar.MaxY > screen.MinY + screen.MaxY;
        return new Vector2(right ? bar.MinX : bar.MaxX, low ? bar.MinY : bar.MaxY);
    }

    public static Vector2 FixedCorner(in RectF bar, in Vector2 handle)
        => new(handle.X == bar.MinX ? bar.MaxX : bar.MinX, handle.Y == bar.MinY ? bar.MaxY : bar.MinY);

    /// <summary>
    /// 不是用手柄、而是滚轮 / 设置里加减大小时：贴边的那边还贴着，居中的还居中，中间的按比例——
    /// 放大几下再缩回来，正好回到原处，不会越挪越偏。
    /// </summary>
    public static Vector2 KeepPlace(in RectF old, in RectF now, in RectF screen) => KeepPlace(old, now, screen, screen);

    /// <summary>可摆放的范围前后不一样时用（批注栏离屏幕边要留的缝也跟着它的大小走）。</summary>
    public static Vector2 KeepPlace(in RectF old, in RectF now, in RectF was, in RectF area)
    {
        static float Axis(float lo, float hi, float a, float b, float size, float nlo, float nhi)
        {
            float free = (a - lo) + (hi - b);
            return free < 1f ? nlo : nlo + Math.Clamp((a - lo) / free, 0f, 1f) * (nhi - nlo - size);
        }
        return new Vector2(Axis(was.MinX, was.MaxX, old.MinX, old.MaxX, now.MaxX - now.MinX, area.MinX, area.MaxX),
                           Axis(was.MinY, was.MaxY, old.MinY, old.MaxY, now.MaxY - now.MinY, area.MinY, area.MaxY));
    }

    public void BeginResize(BarKind kind, bool left, in RectF bar, in Vector2 handle, float scale)
    {
        Active = Resizing = true;
        Kind = kind; Left = left;
        Fixed = FixedCorner(bar, handle);
        Diagonal = handle - Fixed;
        StartScale = scale;
        StartRect = bar;
    }

    /// <summary>手柄拖到 p 时该是几倍：只看沿对角线走了多远，歪着拖也不会忽大忽小。</summary>
    public float ScaleAt(in Vector2 p)
    {
        float d = Diagonal.LengthSquared();
        return d < 1f ? StartScale : BarSetup.SnapScale(StartScale * Vector2.Dot(p - Fixed, Diagonal) / d);
    }

    /// <summary>不动的角钉住，条变成 now 那么大以后左上角在哪。</summary>
    public Vector2 TopLeftFor(in RectF now)
        => new(Diagonal.X > 0f ? Fixed.X : Fixed.X - (now.MaxX - now.MinX),
               Diagonal.Y > 0f ? Fixed.Y : Fixed.Y - (now.MaxY - now.MinY));

    public void End() { Active = false; Resizing = false; }
}

/// <summary>引擎这一侧：按四个条各自的设置出单位、摆位置、接设置页的改动和摆条手势。</summary>
public partial class InkEngine
{
    // ---- 四个条各自的大小 / 透明度 / 开关 / 位置（2027-01-01，状态见 BarSetup）------------

    internal readonly BarSetup Bars = new();

    internal float SideUnit => DpiScale * Bars.Scale(BarKind.Side, UiScale);
    internal float PageUnit => DpiScale * Bars.Scale(BarKind.Page, UiScale);
    internal float ZoomUnit => DpiScale * Bars.Scale(BarKind.Zoom, UiScale);
    /// <summary>界面自己的逻辑单位：FullUi 按批注栏的大小排版，「更多」面板再在里面按整体大小换算。</summary>
    internal float MainUnit => DpiScale * MainScale;
    internal float MainScale => Bars.Scale(BarKind.Main, UiScale);

    /// <summary>正在画的那个条的单位 / 外框不透明度（条内共用画法读它，见 Overlay.PptBar.cs）。</summary>
    internal float BarUnit => DpiScale * Bars.Scale(Bars.Drawing, UiScale);
    internal float BarOpacity => Bars.Opacity(Bars.Drawing, WindowOpacity);

    /// <summary>
    /// ⚠ 只许读字段：它在 UiState 快照里，而"批注栏现在横着还是竖着"要问界面、界面又要读快照——
    /// 在这里现算会一圈圈绕到栈溢出。跟着批注栏走的两样（方向、对侧那一条在哪边）由每帧的
    /// <see cref="StepBarsAuto"/> 先算好放着。
    /// </summary>
    internal BarsView BarsSnapshot()
    {
        BarLook Look(BarKind k) => new(Bars.Scale(k, UiScale), Bars.Opacity(k, WindowOpacity));
        int mask = Bars.SideExplicit ? (Bars.LeftOn == true ? 1 : 0) | (Bars.RightOn == true ? 2 : 0) : Bars.AutoSides;
        bool side = Bars.SideExplicit || (BarLayout.PageBarEnabled && _pageEdge.Enabled);
        return new BarsView(Look(BarKind.Side), Look(BarKind.Page), Look(BarKind.Zoom), Look(BarKind.Main),
            side && (mask & 1) != 0, side && (mask & 2) != 0, !Bars.MainOff,
            Bars.Detached ? Bars.PageVertical : Bars.AutoVertical, Bars.Detached ? Bars.ZoomVertical : Bars.AutoVertical,
            Bars.LockedInClass);
    }

    /// <summary>每帧：布局自动决定的方向 / 侧边条变了就记下来，并让设置页跟着刷新。</summary>
    private void StepBarsAuto()
    {
        int sides = SyncPageEdgeSideMask();
        bool vertical = PptBarVertical;
        if (sides == Bars.AutoSides && vertical == Bars.AutoVertical) return;
        Bars.AutoSides = sides; Bars.AutoVertical = vertical;
        NotifyUiStateChanged();
    }

    private Vector2 ClampSide(in Vector2 at, in RectF screen)
    {
        float w = PageEdge.Cell * SideUnit, h = PageEdge.GroupH * SideUnit;
        return new Vector2(Math.Clamp(at.X, screen.MinX, MathF.Max(screen.MinX, screen.MaxX - w)),
                           Math.Clamp(at.Y, screen.MinY, MathF.Max(screen.MinY, screen.MaxY - h)));
    }

    private void BarsChanged()
    {
        _dirty = true;
        NotifyUiStateChanged();
    }

    /// <summary>
    /// 翻页条和放大条从此各归各：**现在在哪就留在哪**，方向也定住，之后不再听九宫格布局。
    /// 返回 true = 这一下真的拆了（原来焊着的那条，翻页留在原地，放大挨着它右边 / 下边）。
    /// </summary>
    internal bool DetachBars()
    {
        if (Bars.Detached) return false;
        bool merged = !BarSplitMode, vert = PptBarVertical;
        var screen = ScreenRectPhysical();
        var (mw, mh) = PptBar.MergedSize(merged, vert);
        Vector2 page, zoom;
        if (merged)
        {
            page = BarLayout.PptBarPinned && !float.IsNaN(_pptBarX) ? new Vector2(_pptBarX, _pptBarY)
                : ResolveMergedBarTopLeft(BarLayout.PageBarPosition, ActivePageBarSpec(), screen, PageUnit, mw, mh);
            var (pw, ph) = PptBar.MergedSize(false, vert);
            var (zw, zh) = PptBar.ZoomBarSize(vert);
            float gap = PptBar.MenuGapW * PageUnit;
            float need = vert ? ph * PageUnit + gap + zh * ZoomUnit : pw * PageUnit + gap + zw * ZoomUnit;
            // 两条加一道缝比原来焊着的那条略长：靠右、靠底时整体往回收，不让放大条顶出屏幕
            if (vert) page.Y = Math.Clamp(page.Y, screen.MinY, MathF.Max(screen.MinY, screen.MaxY - need));
            else page.X = Math.Clamp(page.X, screen.MinX, MathF.Max(screen.MinX, screen.MaxX - need));
            zoom = vert ? new Vector2(page.X, page.Y + ph * PageUnit + gap) : new Vector2(page.X + pw * PageUnit + gap, page.Y);
        }
        else
        {
            var p = PptBarRect(); var z = DocZoomBarRect();
            page = new Vector2(p.MinX, p.MinY);
            if (DocZoomBar) zoom = new Vector2(z.MinX, z.MinY);
            else ResolveSplitBarsTopLeft(screen, out _, out zoom);
        }
        StepBarsAuto();
        var view = BarsSnapshot();
        if (view.LeftOn || view.RightOn)
        {
            var (l, r) = PageEdgeOrigins(PageEdgeScreenRect());
            Bars.LeftOn = view.LeftOn; Bars.RightOn = view.RightOn;
            if (view.LeftOn) KeepSide(true, l);
            if (view.RightOn) KeepSide(false, r);
        }
        Bars.PageVertical = Bars.ZoomVertical = vert;
        Bars.Detached = true;
        _pptBarX = page.X; _pptBarY = page.Y;
        _docZoomBar.X = zoom.X; _docZoomBar.Y = zoom.Y;
        SavePptBarPos();
        SaveDocZoomBarPos();
        Bars.SaveLayout(SetUiPref);
        BarsChanged();
        return true;
    }

    private void KeepSide(bool left, in Vector2 at)
    {
        var s = PageEdgeScreenRect();
        Bars.SidePos[left ? 0 : 1] = new Vector2(at.X - s.MinX, at.Y - s.MinY) / DpiScale;
    }

    /// <summary>选了一整套摆法（一键方案 / 九宫格）：条回到那套摆法里，大小、透明度照旧。</summary>
    internal void DropOwnLayout(PageZoomBarPosition pos)
    {
        Bars.Detached = false;
        Bars.SidePos[0] = Bars.SidePos[1] = BarSetup.Unset;
        Bars.LeftOn = Bars.RightOn = null;   // 其余摆法不带侧边条：整套切换后清掉上一套的左右开关残留
        Bars.MainOff = false;                // 整套切换不沿用上一套把批注栏藏起来的状态
        Bars.SaveLayout(SetUiPref);
    }

    internal void SetBarScaleFromUi(BarKind kind, float scale)
    {
        scale = BarSetup.SnapScale(scale);
        if (kind is BarKind.Page or BarKind.Zoom) DetachBars();
        var screen = kind == BarKind.Side ? PageEdgeScreenRect() : ScreenRectPhysical();
        RectF Rect(bool left) => kind switch
        {
            BarKind.Side => PageEdge.GroupRectAt(PageEdgeOrigin(screen, left).X, PageEdgeOrigin(screen, left).Y, SideUnit),
            BarKind.Page => PptBarRect(), BarKind.Zoom => DocZoomBarRect(), _ => RectF.Empty,
        };
        RectF a = Rect(true), b = Rect(false);
        if (!Bars.SetScale(kind, scale, SetUiPref)) return;
        if (kind == BarKind.Main) { UiScaleChanged(); BarsChanged(); return; }
        PlaceBar(kind, true, BarGrip.KeepPlace(a, Rect(true), screen));
        if (kind == BarKind.Side)
            PlaceBar(kind, false, BarGrip.KeepPlace(b, Rect(false), screen));
        SaveBarPlace(kind);
        MakeRoom(kind, a);
        BarsChanged();
    }

    /// <summary>
    /// 翻页条、放大条常常紧挨着：一条变大 / 转向后盖住了另一条，就把另一条推到旁边，别让它点不着。
    /// 变之前就压着的不管——那是老师自己放的。
    /// </summary>
    private void MakeRoom(BarKind kind, in RectF before)
    {
        if (kind is not (BarKind.Page or BarKind.Zoom)) return;
        var other = kind == BarKind.Page ? BarKind.Zoom : BarKind.Page;
        var was = EditableBarRect(other, false);
        if (was.IsEmpty || was.Intersects(before)) return;
        var to = PptBar.KeepClear(was, EditableBarRect(kind, false), ScreenRectPhysical(), DpiScale);
        if (to.MinX == was.MinX && to.MinY == was.MinY) return;
        PlaceBar(other, false, new Vector2(to.MinX, to.MinY));
        SaveBarPlace(other);
    }

    private void PlaceBar(BarKind kind, bool left, in Vector2 at)
    {
        var screen = kind == BarKind.Side ? PageEdgeScreenRect() : ScreenRectPhysical();
        switch (kind)
        {
            case BarKind.Side: KeepSide(left, ClampSide(at, screen)); break;
            case BarKind.Page:
                var p = PptBar.ClampMergedTopLeft(at.X, at.Y, screen, PageUnit, PageBarHasInlineZoom, PptBarVertical, 0f);
                _pptBarX = p.X; _pptBarY = p.Y; BarLayout.PptBarPinned = true; break;
            case BarKind.Zoom:
                var z = PptBar.ClampZoomBarTopLeft(at.X, at.Y, screen, ZoomUnit, DocZoomBarVertical, 0f);
                _docZoomBar.X = z.X; _docZoomBar.Y = z.Y; BarLayout.DocZoomBarPinned = true; break;
        }
        _dirty = true;
    }

    private void SaveBarPlace(BarKind kind)
    {
        if (kind == BarKind.Page) SavePptBarPos();
        else if (kind == BarKind.Zoom) SaveDocZoomBarPos();
        else if (kind == BarKind.Side) Bars.SaveLayout(SetUiPref);
    }

    internal void SetBarOpacityFromUi(BarKind kind, float opacity)
    {
        if (kind is BarKind.Page or BarKind.Zoom) DetachBars();
        if (Bars.SetOpacity(kind, opacity, SetUiPref)) BarsChanged();
    }

    /// <summary>四个条各自的开关（侧边条左右分开）。批注栏关掉以后从托盘图标叫回来。</summary>
    internal void SetBarOnFromUi(BarKind kind, bool left, bool on)
    {
        switch (kind)
        {
            case BarKind.Side:
                StepBarsAuto();
                var v = BarsSnapshot();
                Bars.LeftOn = left ? on : v.LeftOn;
                Bars.RightOn = left ? v.RightOn : on;
                if (!on) _pageEdge.HideInputWindows();
                break;
            case BarKind.Page: DetachBars(); PageBarEnabled = on; return;
            case BarKind.Zoom: DetachBars(); ZoomBarEnabled = on; return;
            case BarKind.Main:
                Bars.MainOff = !on; BarTempShown = false;
                // 栏没了就没有「穿透」按钮可点：先把鼠标还给下面的软件，别让人卡在批注里
                if (!on && !PassThrough && !BoardOn && !DocView.IsOpen) SetPassThrough(true);
                break;
        }
        Bars.SaveLayout(SetUiPref);
        BarsChanged();
    }

    internal void SetBarVerticalFromUi(BarKind kind, bool vertical)
    {
        if (kind is not (BarKind.Page or BarKind.Zoom)) return;
        DetachBars();
        var screen = ScreenRectPhysical();
        var old = kind == BarKind.Page ? PptBarRect() : DocZoomBarRect();
        if (kind == BarKind.Page) Bars.PageVertical = vertical; else Bars.ZoomVertical = vertical;
        var now = kind == BarKind.Page ? PptBarRect() : DocZoomBarRect();
        PlaceBar(kind, false, BarGrip.KeepPlace(old, now, screen));
        SaveBarPlace(kind);
        MakeRoom(kind, old);
        Bars.SaveLayout(SetUiPref);
        BarsChanged();
    }

    /// <summary>这个条恢复出厂：标准大小、不透明、横排（侧边条本来就竖）、回默认位置；开关不动。</summary>
    internal void ResetBarFromUi(BarKind kind)
    {
        if (kind is BarKind.Page or BarKind.Zoom) DetachBars();
        Bars.SetScale(kind, 1f, SetUiPref);
        Bars.SetOpacity(kind, 1f, SetUiPref);
        switch (kind)
        {
            case BarKind.Side: Bars.SidePos[0] = Bars.SidePos[1] = BarSetup.Unset; break;
            case BarKind.Page:
                Bars.PageVertical = false;
                ResolveSplitBarsTopLeft(ScreenRectPhysical(), out var p, out _);
                PlaceBar(kind, false, p); SavePptBarPos(); break;
            case BarKind.Zoom:
                Bars.ZoomVertical = false;
                ResolveSplitBarsTopLeft(ScreenRectPhysical(), out _, out var z);
                PlaceBar(kind, false, z); SaveDocZoomBarPos(); break;
            case BarKind.Main: UiScaleChanged(); break;
        }
        Bars.SaveLayout(SetUiPref);
        BarsChanged();
    }

    /// <summary>第一次用上四条独立设置：把现在的整体大小和共用透明度抄给四个条，之后「整体大小」只管更多菜单。</summary>
    internal void AdoptBarsFromUi()
    {
        if (Bars.Adopted || UiScaleArgOverride) return;
        Bars.Adopt(UiScale, WindowOpacity, SetUiPref);
        BarsChanged();
    }

    /// <summary>「设置 → 四个条」顶部的「上课时锁定条位置」：默认关；改了就落盘并刷新界面。</summary>
    internal void SetBarsLockedInClassFromUi(bool locked)
    {
        if (Bars.LockedInClass == locked) return;
        Bars.LockedInClass = locked;
        Bars.SaveLayout(SetUiPref);
        NotifyUiStateChanged();
        _dirty = true;
    }

    /// <summary>把当前 4 条设置 + 翻页/缩放条位置坐标完整导进字典（学科方案 Profile 隔离持久化用）。</summary>
    internal void CaptureBarProfilePrefs(IDictionary<string, string> target)
    {
        if (target == null) return;
        foreach (var key in BarSetup.PrefKeys) target.Remove(key);
        foreach (var key in BarSetup.PositionPrefKeys) target.Remove(key);
        Bars.CaptureTo((key, value) =>
        {
            if (value == null) target.Remove(key);
            else target[key] = value;
        });
        var screen = ScreenRectPhysical();
        var inv = CultureInfo.InvariantCulture;
        if (!float.IsNaN(_pptBarX) && !float.IsNaN(_pptBarY))
        {
            target[PptBarXPref] = ((_pptBarX - screen.MinX) / DpiScale).ToString("F1", inv);
            target[PptBarYPref] = ((_pptBarY - screen.MinY) / DpiScale).ToString("F1", inv);
        }
        else
        {
            // 还没进过 PPT / 文档时内存字段为 NaN：位置仍在 UiPrefs 里，按偏好采集别把当前方案的位置清空。
            string sx = GetUiPref(PptBarXPref), sy = GetUiPref(PptBarYPref);
            if (sx != null && sy != null) { target[PptBarXPref] = sx; target[PptBarYPref] = sy; }
        }
        if (!float.IsNaN(_docZoomBar.X) && !float.IsNaN(_docZoomBar.Y))
        {
            target[DocZoomBarXPref] = ((_docZoomBar.X - screen.MinX) / DpiScale).ToString("F1", inv);
            target[DocZoomBarYPref] = ((_docZoomBar.Y - screen.MinY) / DpiScale).ToString("F1", inv);
        }
        else
        {
            string zx = GetUiPref(DocZoomBarXPref), zy = GetUiPref(DocZoomBarYPref);
            if (zx != null && zy != null) { target[DocZoomBarXPref] = zx; target[DocZoomBarYPref] = zy; }
        }
    }

    /// <summary>按目标学科方案同步 bars.* 与位置键；缺失键清空，防止上一条方案的设置残留污染。</summary>
    internal void ApplyBarProfilePrefs(IReadOnlyDictionary<string, string> prefs)
    {
        bool wasAdopted = Bars.Adopted;
        bool hadOwn = prefs != null && prefs.ContainsKey("bars.own");
        foreach (var key in BarSetup.PrefKeys)
            SetUiPref(key, prefs != null && prefs.TryGetValue(key, out var v) ? v : null);
        foreach (var key in BarSetup.PositionPrefKeys)
            SetUiPref(key, prefs != null && prefs.TryGetValue(key, out var v) ? v : null);
        Bars.Load(GetUiPref);
        if (wasAdopted && !hadOwn) Bars.Adopted = true;   // 老/自定义方案漏写 own：不把全局整体大小/透明度混进条里
        _pptBarX = _pptBarY = float.NaN;
        _docZoomBar.X = _docZoomBar.Y = float.NaN;
        BarLayout.ResetPptAuto();
        BarLayout.ResetDocZoomAuto();
        LoadPptBarPos();
        LoadDocZoomBarPos();
        _dirty = true;
        UiScaleChanged();
        BarsChanged();
    }

    // ---- 设置页里用鼠标摆条：角上圆点改大小、侧边条按住挪（翻页 / 放大条的挪动在 Ppt.cs）----

    /// <summary>这个条现在在屏幕上吗、在哪（画手柄和命中共用）。</summary>
    internal RectF EditableBarRect(BarKind kind, bool left) => kind switch
    {
        BarKind.Side => PageEdgeVisible ? PageEdgeGroupRect(left) : RectF.Empty,
        BarKind.Page => PageBarVisible ? PptBarRect() : RectF.Empty,
        BarKind.Zoom => DocZoomBar ? DocZoomBarRect() : RectF.Empty,
        _ => RectF.Empty,
    };

    internal static readonly (BarKind Kind, bool Left)[] EditableBars =
        { (BarKind.Zoom, false), (BarKind.Page, false), (BarKind.Side, true), (BarKind.Side, false) };

    internal Vector2 BarHandle(BarKind kind, in RectF bar)
        => BarGrip.HandleAt(bar, kind == BarKind.Side ? PageEdgeScreenRect() : ScreenRectPhysical());

    private bool BarGripDown(float x, float y)
    {
        var at = new Vector2(x, y);
        foreach (var (kind, left) in EditableBars)
        {
            var r = EditableBarRect(kind, left);
            if (r.IsEmpty) continue;
            var h = BarHandle(kind, r);
            if (Vector2.Distance(at, h) > BarGrip.HitR * DpiScale) continue;
            if (kind == BarKind.Page && PageBarHasInlineZoom)
            {
                DetachBars();
                r = PptBarRect();
                h = BarHandle(kind, r);
            }
            Bars.Grip.BeginResize(kind, left, r, h, Bars.Scale(kind, UiScale));
            return true;
        }
        foreach (bool left in new[] { true, false })
        {
            var r = EditableBarRect(BarKind.Side, left);
            if (r.IsEmpty || !r.Contains(x, y)) continue;
            Bars.Grip.Active = true; Bars.Grip.Resizing = false;
            Bars.Grip.Kind = BarKind.Side; Bars.Grip.Left = left;
            Bars.Grip.Grab = new Vector2(x - r.MinX, y - r.MinY);
            return true;
        }
        return false;
    }

    private void BarGripMove(float x, float y)
    {
        var g = Bars.Grip;
        if (!g.Resizing) { PlaceBar(g.Kind, g.Left, new Vector2(x, y) - g.Grab); return; }
        Bars.SetScale(g.Kind, g.ScaleAt(new Vector2(x, y)), SetUiPref);
        PlaceBar(g.Kind, g.Left, g.TopLeftFor(EditableBarRect(g.Kind, g.Left)));
    }

    private void BarGripUp()
    {
        var g = Bars.Grip;
        bool resized = g.Resizing;
        g.End();
        SaveBarPlace(g.Kind);
        if (resized) MakeRoom(g.Kind, g.StartRect);
        BarsChanged();
    }

    /// <summary>摆条时在某个条上滚轮 = 这个条大一点 / 小一点。返回 false = 不在条上，照旧给界面滚动。</summary>
    internal bool BarWheel(float x, float y, int delta)
    {
        if (!BarsMovable || delta == 0) return false;
        foreach (var (kind, left) in EditableBars)
        {
            var r = EditableBarRect(kind, left);
            if (r.IsEmpty || !r.Contains(x, y)) continue;
            SetBarScaleFromUi(kind, Bars.Scale(kind, UiScale) + (delta > 0 ? BarSetup.Step : -BarSetup.Step));
            return true;
        }
        return false;
    }
}
