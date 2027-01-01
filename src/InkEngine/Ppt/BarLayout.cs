// [职责] 界面浮动条中性布局契约（纯数据）与锚点几何求解（不依赖 InkUi/Tokens）。
// [入口] FullUi 启动/切换 Profile 时经 IEngineCommands.ApplyBarLayout 推入；引擎读缓存。
// [测试] --unittest UiBarLayout / --ppttest / --zoomtest

using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>与 Profile placement.anchor 同名的九宫格锚点；偏移从锚点边向内为正。</summary>
public enum UiBarAnchor
{
    TopLeft = 0,
    TopCenter,
    TopRight,
    MidLeft,
    Center,
    MidRight,
    BottomLeft,
    BottomCenter,
    BottomRight,
}

/// <summary>合并翻页+缩放条的统一 9 档位置（3×3 九宫格含底中）。</summary>
public enum PageZoomBarPosition
{
    BottomLeft = 0,
    BottomRight = 1,
    MidLeft = 2,
    MidRight = 3,
    Symmetric = 4,
    FollowMainBar = 5,
    BottomCorners = 6,
    FollowAbove = 7,
    BottomCenter = 8,
}

/// <summary>翻页条 / 缩放条 / 边缘条认可的动作项（Profile items 映射后的位掩码）。</summary>
[Flags]
public enum UiBarItem
{
    None = 0,
    PagePrev = 1 << 0,
    PagePanel = 1 << 1,
    PageNext = 1 << 2,
    PageFocus = 1 << 3,
    PageMenu = 1 << 4,
    ZoomOut = 1 << 5,
    ZoomPct = 1 << 6,
    ZoomIn = 1 << 7,
    EdgePrev = 1 << 8,
    EdgeNext = 1 << 9,
    PageCore = PagePrev | PagePanel | PageNext | PageMenu,
    ZoomCore = ZoomOut | ZoomPct | ZoomIn,
    EdgeCore = EdgePrev | EdgeNext,
}

/// <summary>一个浮动条 Surface 解析后的中性布局输入（null/未提供 = 沿用旧默认）。</summary>
public sealed class UiBarSurfaceLayout
{
    public bool Enabled = true;
    public UiBarAnchor Anchor;
    public float OffsetX;
    public float OffsetY;
    public UiBarItem Items;
    public bool FollowMainBar;
    public string FollowSide = "auto";
    public float FollowGap = 8f;
}

/// <summary>界面推给引擎的浮动条布局契约；字段 null = 该条走旧几何。</summary>
public sealed class UiBarLayoutProfile
{
    public UiBarSurfaceLayout PptPageBar;
    public UiBarSurfaceLayout DocPageBar;
    public UiBarSurfaceLayout BoardPageBar;
    public UiBarSurfaceLayout DocZoomBar;
    public UiBarSurfaceLayout PageEdge;
    public UiBarSurfaceLayout PageEdgePpt;
    public UiBarSurfaceLayout PageEdgeBoard;
}

/// <summary>纯几何/映射助手：旧 PptBar / PageEdge 常量只作为 legacy 默认值，不另抄一份。</summary>
public static class UiBarLayout
{
    public static bool TryParseAnchor(string anchor, out UiBarAnchor result)
    {
        if (string.IsNullOrEmpty(anchor)) { result = UiBarAnchor.BottomCenter; return true; }
        switch (anchor)
        {
            case "topLeft": result = UiBarAnchor.TopLeft; return true;
            case "topCenter": result = UiBarAnchor.TopCenter; return true;
            case "topRight": result = UiBarAnchor.TopRight; return true;
            case "midLeft": result = UiBarAnchor.MidLeft; return true;
            case "center": result = UiBarAnchor.Center; return true;
            case "midRight": result = UiBarAnchor.MidRight; return true;
            case "bottomLeft": result = UiBarAnchor.BottomLeft; return true;
            case "bottomCenter": result = UiBarAnchor.BottomCenter; return true;
            case "bottomRight": result = UiBarAnchor.BottomRight; return true;
            default: result = default; return false;
        }
    }

    /// <summary>统一 9 档位置键解析（null/空 = 默认 BottomLeft）。</summary>
    public static bool TryParsePageBarPosition(string raw, out PageZoomBarPosition pos)
    {
        if (string.IsNullOrEmpty(raw)) { pos = PageZoomBarPosition.BottomLeft; return true; }
        switch (raw.Trim())
        {
            case "bottomLeft": pos = PageZoomBarPosition.BottomLeft; return true;
            case "bottomCenter": pos = PageZoomBarPosition.BottomCenter; return true;
            case "bottomRight": pos = PageZoomBarPosition.BottomRight; return true;
            case "midLeft": pos = PageZoomBarPosition.MidLeft; return true;
            case "midRight": pos = PageZoomBarPosition.MidRight; return true;
            case "symmetric": pos = PageZoomBarPosition.Symmetric; return true;
            case "followMainBar": pos = PageZoomBarPosition.FollowMainBar; return true;
            case "followSides": pos = PageZoomBarPosition.FollowMainBar; return true;
            case "bottomCorners": pos = PageZoomBarPosition.BottomCorners; return true;
            case "followAbove": pos = PageZoomBarPosition.FollowAbove; return true;
            default: pos = default; return false;
        }
    }

    /// <summary>统一 9 档位置的持久化键名。</summary>
    public static string PageBarPositionKey(PageZoomBarPosition pos) => pos switch
    {
        PageZoomBarPosition.BottomCenter => "bottomCenter",
        PageZoomBarPosition.BottomRight => "bottomRight",
        PageZoomBarPosition.MidLeft => "midLeft",
        PageZoomBarPosition.MidRight => "midRight",
        PageZoomBarPosition.Symmetric => "symmetric",
        PageZoomBarPosition.FollowMainBar => "followMainBar",
        PageZoomBarPosition.BottomCorners => "bottomCorners",
        PageZoomBarPosition.FollowAbove => "followAbove",
        _ => "bottomLeft",
    };

    /// <summary>Profile items 的 ActionId → 中性动作位；未知/不支持返回 false（调用方忽略）。</summary>
    public static bool TryMapActionId(string actionId, out UiBarItem item)
    {
        item = actionId switch
        {
            "page.prev" => UiBarItem.PagePrev,
            "page.panel" => UiBarItem.PagePanel,
            "page.next" => UiBarItem.PageNext,
            "page.menu" => UiBarItem.PageMenu,
            "ppt.focus" => UiBarItem.PageFocus,
            "doc.zoomOut" => UiBarItem.ZoomOut,
            "doc.zoomPct" => UiBarItem.ZoomPct,
            "doc.zoomIn" => UiBarItem.ZoomIn,
            "edge.prev" => UiBarItem.EdgePrev,
            "edge.next" => UiBarItem.EdgeNext,
            _ => UiBarItem.None,
        };
        return item != UiBarItem.None;
    }

    /// <summary>翻页条有效项：缺核心项（或全空）时回退旧默认全集；focus 可选，未知位丢弃。</summary>
    internal static UiBarItem EffectivePageItems(UiBarItem items)
    {
        if ((items & UiBarItem.PageCore) != UiBarItem.PageCore)
            return UiBarItem.PageCore | UiBarItem.PageFocus;
        return items & (UiBarItem.PageCore | UiBarItem.PageFocus);
    }

    // 缩放条 / 边缘条当前不允许减项：缺核心项回退旧全集，齐全时也就是全集。
    internal static UiBarItem EffectiveZoomItems(UiBarItem items) => UiBarItem.ZoomCore;

    internal static UiBarItem EffectiveEdgeItems(UiBarItem items) => UiBarItem.EdgeCore;

    /// <summary>按锚点算左上角（物理像素）。与 UiLayoutSolver.TryPlaceOriginByAnchor 同语义；
    /// 宽度/高度/偏移是逻辑像素，乘 <paramref name="unit"/>（UiUnit）。</summary>
    public static bool TryPlaceTopLeft(UiBarAnchor anchor, float offsetX, float offsetY,
        in RectF area, float barWidth, float barHeight, float unit, out Vector2 topLeft)
    {
        topLeft = default;
        if ((int)anchor < (int)UiBarAnchor.TopLeft || (int)anchor > (int)UiBarAnchor.BottomRight)
            return false;
        float w = barWidth * unit, h = barHeight * unit;
        float ox = offsetX * unit, oy = offsetY * unit;
        float x = anchor switch
        {
            UiBarAnchor.TopLeft or UiBarAnchor.MidLeft or UiBarAnchor.BottomLeft => area.MinX + ox,
            UiBarAnchor.TopCenter or UiBarAnchor.Center or UiBarAnchor.BottomCenter
                => area.MinX + (area.MaxX - area.MinX - w) * 0.5f + ox,
            _ => area.MaxX - ox - w,
        };
        float y = anchor switch
        {
            UiBarAnchor.TopLeft or UiBarAnchor.TopCenter or UiBarAnchor.TopRight => area.MinY + oy,
            UiBarAnchor.MidLeft or UiBarAnchor.Center or UiBarAnchor.MidRight
                => area.MinY + (area.MaxY - area.MinY - h) * 0.5f + oy,
            _ => area.MaxY - oy - h,
        };
        topLeft = new Vector2(x, y);
        return true;
    }

    /// <summary>Profile 翻页条左上角；spec 为 null 或锚点非法返回 false（调用方走旧默认）。</summary>
    public static bool TryPlacePageBar(UiBarSurfaceLayout spec, in RectF screen, float unit, bool focus,
        out Vector2 topLeft)
    {
        topLeft = default;
        if (spec == null) return false;
        return TryPlaceTopLeft(spec.Anchor, spec.OffsetX, spec.OffsetY, screen,
            PptBar.BarWFor(focus), PptBar.BarH, unit, out topLeft);
    }

    /// <summary>Profile 缩放条左上角；spec 为 null 返回 false。</summary>
    public static bool TryPlaceZoomBar(UiBarSurfaceLayout spec, in RectF screen, float unit,
        out Vector2 topLeft)
    {
        topLeft = default;
        if (spec == null) return false;
        return TryPlaceTopLeft(spec.Anchor, spec.OffsetX, spec.OffsetY, screen,
            PptBar.ZoomBarW, PptBar.BarH, unit, out topLeft);
    }

    /// <summary>Profile 边缘翻页条组左上角：左右各自贴屏幕边、OffsetX 为离边距离，纵向按锚点的上/中/下带。</summary>
    public static bool TryPlacePageEdge(UiBarSurfaceLayout spec, in RectF screen, float unit, bool left,
        out Vector2 topLeft)
    {
        topLeft = default;
        if (spec == null) return false;
        return TryPlacePageEdgeCore(spec.Anchor, spec.OffsetX, spec.OffsetY, screen, unit, left, out topLeft);
    }

    internal static bool TryPlacePageBar(in UiBarPlacementSpec spec, in RectF screen, float unit, bool focus,
        out Vector2 topLeft)
    {
        topLeft = default;
        if (!spec.Valid) return false;
        return TryPlaceTopLeft(spec.Anchor, spec.OffsetX, spec.OffsetY, screen,
            PptBar.BarWFor(focus), PptBar.BarH, unit, out topLeft);
    }

    internal static bool TryPlaceZoomBar(in UiBarPlacementSpec spec, in RectF screen, float unit,
        out Vector2 topLeft)
    {
        topLeft = default;
        if (!spec.Valid) return false;
        return TryPlaceTopLeft(spec.Anchor, spec.OffsetX, spec.OffsetY, screen,
            PptBar.ZoomBarW, PptBar.BarH, unit, out topLeft);
    }

    internal static bool TryPlacePageEdge(in UiBarPlacementSpec spec, in RectF screen, float unit, bool left,
        out Vector2 topLeft)
    {
        topLeft = default;
        if (!spec.Valid) return false;
        return TryPlacePageEdgeCore(spec.Anchor, spec.OffsetX, spec.OffsetY, screen, unit, left, out topLeft);
    }

    private static bool TryPlacePageEdgeCore(UiBarAnchor anchor, float offsetX, float offsetY,
        in RectF screen, float unit, bool left, out Vector2 topLeft)
    {
        topLeft = default;
        if ((int)anchor < (int)UiBarAnchor.TopLeft || (int)anchor > (int)UiBarAnchor.BottomRight)
            return false;
        float c = PageEdge.Cell * unit, h = PageEdge.GroupH * unit;
        float ox = offsetX * unit, oy = offsetY * unit;
        float x = left ? screen.MinX + ox : screen.MaxX - ox - c;
        float y = anchor switch
        {
            UiBarAnchor.TopLeft or UiBarAnchor.TopCenter or UiBarAnchor.TopRight => screen.MinY + oy,
            UiBarAnchor.MidLeft or UiBarAnchor.Center or UiBarAnchor.MidRight
                => (screen.MinY + screen.MaxY) * 0.5f - h * 0.5f + oy,
            _ => screen.MaxY - oy - h,
        };
        topLeft = new Vector2(x, y);
        return true;
    }

    /// <summary>跟随主栏条几何：优先按 FollowSide/主栏方向贴外侧，不重叠不出屏；无法放置返回 false。</summary>
    internal static bool TryPlaceFollowingMainBar(in UiBarPlacementSpec spec, in RectF mainBarPhys,
        in RectF screen, float barWidth, float barHeight, float unit, out Vector2 topLeft)
    {
        topLeft = default;
        if (mainBarPhys.IsEmpty) return false;
        float sw = screen.MaxX - screen.MinX, sh = screen.MaxY - screen.MinY;
        if (sw <= 0f || sh <= 0f) return false;
        if ((mainBarPhys.MaxX - mainBarPhys.MinX) >= sw * 0.8f
            && (mainBarPhys.MaxY - mainBarPhys.MinY) >= sh * 0.8f)
            return false;
        float w = barWidth * unit, h = barHeight * unit;
        float gap = (spec.FollowGap > 0f ? spec.FollowGap : 8f) * unit;
        if (w <= 0f || h <= 0f) return false;
        bool vertical = (mainBarPhys.MaxY - mainBarPhys.MinY) > (mainBarPhys.MaxX - mainBarPhys.MinX) * 1.15f;
        bool childVertical = h > w * 1.15f;
        int preferred = spec.FollowSideCode;
        if (preferred > 4) preferred = 0;

        Span<int> sides = stackalloc int[4];
        if (vertical && childVertical)
        {
            // 主栏竖 + 子条竖：优先对齐主栏上方/下方，放不下再贴主栏内侧。
            bool leftHalf = (mainBarPhys.MinX + mainBarPhys.MaxX) * 0.5f < (screen.MinX + screen.MaxX) * 0.5f;
            int inner = leftHalf ? 4 : 3;
            sides[0] = 1; sides[1] = 2; sides[2] = inner; sides[3] = inner == 4 ? 3 : 4;
        }
        else if (!vertical && !childVertical)
        {
            // 主栏横 + 子条横：优先左右并排，放不下再上/下。
            int first = preferred is 3 or 4 ? preferred : 3;
            sides[0] = first; sides[1] = first == 3 ? 4 : 3; sides[2] = 1; sides[3] = 2;
        }
        else
        {
            if (preferred == 0)
            {
                if (vertical)
                {
                    bool leftHalf = (mainBarPhys.MinX + mainBarPhys.MaxX) * 0.5f < (screen.MinX + screen.MaxX) * 0.5f;
                    preferred = leftHalf ? 4 : 3;
                }
                else preferred = 3;
            }
            sides[0] = preferred;
            sides[1] = preferred == 4 ? 3 : 4;
            sides[2] = 1; // top
            sides[3] = 2; // bottom
        }
        bool stacked = vertical && childVertical;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < 4; i++)
            {
                float x, y;
                float centerX = (mainBarPhys.MinX + mainBarPhys.MaxX - w) * 0.5f;
                float centerY = (mainBarPhys.MinY + mainBarPhys.MaxY - h) * 0.5f;
                switch (sides[i])
                {
                    case 1:
                        x = stacked ? mainBarPhys.MinX : centerX;
                        y = mainBarPhys.MinY - gap - h;
                        break;
                    case 2:
                        x = stacked ? mainBarPhys.MinX : centerX;
                        y = mainBarPhys.MaxY + gap;
                        break;
                    case 3:
                        x = mainBarPhys.MinX - gap - w;
                        y = centerY;
                        break;
                    default:
                        x = mainBarPhys.MaxX + gap;
                        y = centerY;
                        break;
                }
                if (pass == 1)
                {
                    x = Math.Clamp(x, screen.MinX, MathF.Max(screen.MinX, screen.MaxX - w));
                    y = Math.Clamp(y, screen.MinY, MathF.Max(screen.MinY, screen.MaxY - h));
                }
                else if (x < screen.MinX || y < screen.MinY || x + w > screen.MaxX || y + h > screen.MaxY)
                    continue;
                if (Overlaps(mainBarPhys, x, y, w, h)) continue;
                topLeft = new Vector2(x, y);
                return true;
            }
        }
        return false;
    }

    private static bool Overlaps(in RectF a, float x, float y, float w, float h)
        => a.MinX < x + w && x < a.MaxX && a.MinY < y + h && y < a.MaxY;
}

/// <summary>引擎缓存的单个 bar 锚点 spec；Valid=false 表示没有 Profile 输入，走旧默认。</summary>
internal readonly struct UiBarPlacementSpec
{
    public readonly bool Valid;
    public readonly UiBarAnchor Anchor;
    public readonly float OffsetX, OffsetY;
    public readonly UiBarItem Items;
    public readonly bool FollowMainBar;
    public readonly byte FollowSideCode;
    public readonly float FollowGap;

    public UiBarPlacementSpec(bool valid, UiBarAnchor anchor, float offsetX, float offsetY, UiBarItem items)
        : this(valid, anchor, offsetX, offsetY, items, false, 0, 8f)
    {
    }

    public UiBarPlacementSpec(bool valid, UiBarAnchor anchor, float offsetX, float offsetY, UiBarItem items,
        bool followMainBar, byte followSideCode, float followGap)
    {
        Valid = valid; Anchor = anchor; OffsetX = offsetX; OffsetY = offsetY; Items = items;
        FollowMainBar = followMainBar; FollowSideCode = followSideCode; FollowGap = followGap;
    }

    public bool SameAnchor(in UiBarPlacementSpec other)
    {
        if (Valid != other.Valid) return false;
        if (!Valid) return true;
        return Anchor == other.Anchor && OffsetX == other.OffsetX && OffsetY == other.OffsetY
            && FollowMainBar == other.FollowMainBar && FollowSideCode == other.FollowSideCode
            && FollowGap == other.FollowGap;
    }
}

/// <summary>引擎的浮动条布局缓存（组合对象；首次 Apply 复制成值类型，热路径无分配）。</summary>
internal sealed class BarLayoutRuntime
{
    public UiBarPlacementSpec PptPageBar, DocPageBar, BoardPageBar, DocZoomBar;
    public UiBarPlacementSpec PageEdge, PageEdgePpt, PageEdgeBoard;
    public bool PptBarPinned, DocZoomBarPinned;
    public bool PptAutoUsed, DocZoomAutoUsed;
    public bool PptAutoFocus;
    public UiBarPlacementSpec PptAutoSpec, DocZoomAutoSpec;
    public PageZoomBarPosition PageBarPosition = PageZoomBarPosition.BottomLeft;
    public bool PageBarPositionExplicit;
    public bool PageBarEnabled = true;
    /// <summary>缩放条自己的开关（2026-12-31：原来和翻页条绑在一起，老师只想留翻页）。</summary>
    public bool ZoomBarEnabled = true;
    public bool PreviewActive;

    /// <summary>合并条方向：中左/中右/对称固定竖排；跟随主栏/主栏上方看主栏方向；其余横排。</summary>
    public bool ResolveMergedBarOrientation(bool mainBarVertical) => PageBarPosition switch
    {
        PageZoomBarPosition.MidLeft or PageZoomBarPosition.MidRight or PageZoomBarPosition.Symmetric => true,
        PageZoomBarPosition.FollowMainBar or PageZoomBarPosition.FollowAbove => mainBarVertical,
        _ => false,
    };

    /// <summary>对称模式：主栏偏左超过 15% 屏宽 → 完整条放右侧；居中死区内固定放左侧。</summary>
    public bool SymmetricFullOnRight(in RectF mainBarPhys, in RectF screen)
    {
        if (mainBarPhys.IsEmpty) return false;
        float sw = screen.MaxX - screen.MinX;
        if (sw <= 0f) return false;
        float mainCx = (mainBarPhys.MinX + mainBarPhys.MaxX) * 0.5f;
        float scrCx = (screen.MinX + screen.MaxX) * 0.5f;
        return mainCx < scrCx - sw * 0.15f;
    }

    public void Apply(UiBarLayoutProfile p)
    {
        PptPageBar = From(p?.PptPageBar);
        DocPageBar = From(p?.DocPageBar);
        BoardPageBar = From(p?.BoardPageBar);
        DocZoomBar = From(p?.DocZoomBar);
        PageEdge = From(p?.PageEdge);
        PageEdgePpt = p?.PageEdgePpt != null ? From(p.PageEdgePpt) : PageEdge;
        PageEdgeBoard = p?.PageEdgeBoard != null ? From(p.PageEdgeBoard) : PageEdge;
    }

    public void ResetPptAuto() { PptAutoUsed = false; PptBarPinned = false; PptAutoFocus = false; PptAutoSpec = default; }
    public void ResetDocZoomAuto() { DocZoomAutoUsed = false; DocZoomBarPinned = false; DocZoomAutoSpec = default; }

    public void NotePptAuto(in UiBarPlacementSpec spec, bool focus) { PptAutoUsed = true; PptAutoFocus = focus; PptAutoSpec = spec; }
    public void NoteDocZoomAuto(in UiBarPlacementSpec spec) { DocZoomAutoUsed = true; DocZoomAutoSpec = spec; }

    private static UiBarPlacementSpec From(UiBarSurfaceLayout s)
    {
        if (s == null) return default;
        if ((int)s.Anchor < (int)UiBarAnchor.TopLeft || (int)s.Anchor > (int)UiBarAnchor.BottomRight)
            return default;
        bool follow = s.FollowMainBar;
        byte sideCode = follow ? SideCode(s.FollowSide) : (byte)0;
        float gap = s.FollowGap > 0f ? s.FollowGap : 8f;
        return new UiBarPlacementSpec(true, s.Anchor, s.OffsetX, s.OffsetY, s.Items, follow, sideCode, gap);
    }

    private static byte SideCode(string side) => side switch
    {
        "top" => 1,
        "bottom" => 2,
        "left" => 3,
        "right" => 4,
        _ => 0,
    };
}

public partial class InkEngine
{
    internal readonly BarLayoutRuntime BarLayout = new();

    /// <summary>界面推入 Profile 浮动条布局（启动 / 切换 Profile 时一次，不进每帧路径）。</summary>
    internal void ApplyBarLayoutFromUi(UiBarLayoutProfile layout)
    {
        BarLayout.Apply(layout);
        _dirty = true;
    }

    private UiBarPlacementSpec ActivePageBarSpec()
    {
        if (BoardOn) return BarLayout.BoardPageBar;
        if (!PptMode && DocView.IsOpen) return BarLayout.DocPageBar;
        if (PptMode) return BarLayout.PptPageBar;
        return default;
    }

    private UiBarPlacementSpec ActivePageEdgeSpec()
    {
        UiBarPlacementSpec s = BoardOn ? BarLayout.PageEdgeBoard : (PptMode ? BarLayout.PageEdgePpt : BarLayout.PageEdge);
        return s.Valid ? s : BarLayout.PageEdge;
    }

    private (Vector2 Left, Vector2 Right) PageEdgeOrigins(in RectF screen)
        => (PageEdgeOrigin(screen, true), PageEdgeOrigin(screen, false));

    private RectF PageEdgeGroupRectAt(in RectF screen, bool left)
    {
        if (!_pageEdge.SideActive(left)) return RectF.Empty;
        var o = PageEdgeOrigin(screen, left);
        return PageEdge.GroupRectAt(o.X, o.Y, SideUnit);
    }

    private RectF PageEdgeCellRectAt(in RectF screen, bool left, int index)
    {
        if (!_pageEdge.SideActive(left)) return RectF.Empty;
        var o = PageEdgeOrigin(screen, left);
        return PageEdge.CellRectAt(o.X, o.Y, index, SideUnit);
    }

    private bool PageEdgeSideHit(float x, float y, in Vector2 origin, bool left)
    {
        if (!_pageEdge.SideActive(left)) return false;
        var rect = PageEdge.GroupRectAt(origin.X, origin.Y, SideUnit);
        return !rect.IsEmpty && rect.Contains(x, y);
    }

    private bool PageEdgeContainsAt(float x, float y)
    {
        if (!PageEdgeVisible) return false;
        var (left, right) = PageEdgeOrigins(PageEdgeScreenRect());
        return PageEdgeSideHit(x, y, left, true) || PageEdgeSideHit(x, y, right, false);
    }

    /// <summary>边缘翻页条组左上角（物理像素）：有 Profile 契约按锚点，否则旧默认几何。</summary>
    private Vector2 PageEdgeOrigin(in RectF screen, bool left)
    {
        float dpi = SideUnit;
        var own = Bars.SidePos[left ? 0 : 1];
        if (!float.IsNaN(own.X)) return ClampSide(own * DpiScale + new Vector2(screen.MinX, screen.MinY), screen);
        var spec = ActivePageEdgeSpec();
        Vector2 pos;
        if (spec.Valid && UiBarLayout.TryPlacePageEdge(spec, screen, dpi, left, out var tl))
        {
            float cw = PageEdge.Cell * dpi, gh = PageEdge.GroupH * dpi;
            float maxX = MathF.Max(screen.MinX, screen.MaxX - cw);
            float maxY = MathF.Max(screen.MinY, screen.MaxY - gh);
            pos = new Vector2(Math.Clamp(tl.X, screen.MinX, maxX), Math.Clamp(tl.Y, screen.MinY, maxY));
        }
        else
        {
            pos = PageEdge.LegacyTopLeft(screen, left, dpi);
        }

        if (BarLayout.PageBarPosition == PageZoomBarPosition.Symmetric)
        {
            var mainBar = MainBarRectPhysical();
            if (!mainBar.IsEmpty && !UiLooksFullscreen(mainBar, screen))
            {
                float cw = PageEdge.Cell * dpi;
                if (RectsOverlap(PageEdge.GroupRectAt(pos.X, pos.Y, dpi), mainBar))
                {
                    float nx = left ? mainBar.MaxX + 8f * dpi : mainBar.MinX - 8f * dpi - cw;
                    pos = new Vector2(Math.Clamp(nx, screen.MinX, MathF.Max(screen.MinX, screen.MaxX - cw)), pos.Y);
                }
            }
        }
        return pos;
    }

    /// <summary>设置页那个开关（"ui.pageEdge"；2026-12-16 起**默认开**：开不落盘、关写 "0"）。</summary>
    internal bool PageEdgeOn
    {
        get => _pageEdge.Enabled;
        set
        {
            if (_pageEdge.Enabled == value) return;
            _pageEdge.Enabled = value;
            _pageEdge.EnabledExplicit = true;
            SetUiPref("pageEdge", value ? null : "0");
            if (!value) _pageEdge.HideInputWindows();
            _dirty = true;
            NotifyUiStateChanged();
        }
    }

    /// <summary>测试/设置显式覆盖边缘翻页条开关（标记显式，避免被默认隐藏规则压掉）。</summary>
    internal bool PageEdgeEnabled
    {
        get => _pageEdge.Enabled;
        set
        {
            _pageEdge.Enabled = value;
            _pageEdge.EnabledExplicit = true;
            if (!value) _pageEdge.HideInputWindows();
            _dirty = true;
        }
    }

    /// <summary>
    /// 按当前统一位置刷新旧 PageEdge 活跃侧位掩码（做法 1：九宫格严格所见即所得）。
    /// 仅「左右对称」模式保留单侧精简边缘翻页条（对侧）；其余 8 档一律收起，不凭空多出旧左右边缘条。
    /// </summary>
    private int SyncPageEdgeSideMask()
    {
        var pos = BarLayout.PageBarPosition;
        if (Bars.SideExplicit)      // 老师自己开关过：左右各听各的，和布局、和底部翻页条的开关都没关系
            _pageEdge.ActiveSideMask = (Bars.LeftOn == true ? 1 : 0) | (Bars.RightOn == true ? 2 : 0);
        else if (pos == PageZoomBarPosition.Symmetric)
        {
            bool fullOnRight = BarLayout.SymmetricFullOnRight(MainBarRectPhysical(), ScreenRectPhysical());
            _pageEdge.ActiveSideMask = fullOnRight ? 1 : 2;
        }
        else
        {
            _pageEdge.ActiveSideMask = 0;
        }
        return _pageEdge.ActiveSideMask;
    }

    /// <summary>条这一刻该不该画 / 该不该点得到（PPT/白板旧行为；对称模式 PPT/PDF/白板均允许对侧精简条）。</summary>
    internal bool PageEdgeVisible
    {
        get
        {
            bool own = Bars.SideExplicit;
            if (!own && !BarLayout.PageBarEnabled) return false;
            int mask = SyncPageEdgeSideMask();
            if (mask == 0) return false;
            bool symmetric = own || BarLayout.PageBarPosition == PageZoomBarPosition.Symmetric;
            if (BarLayout.PreviewActive && UiOverlayOpen && symmetric) return true;
            bool modeOk = symmetric
                ? (BoardOn || PptMode || DocView.IsOpen)
                : (BoardOn || (PptMode && !DocView.IsOpen));
            return (own || _pageEdge.Enabled)
                && modeOk
                && !Replay.Active && !CaptureActive && !ColorPickActive
                && !LibraryPlacementMode && !FeedbackQrVisible && !_textBoxEditing
                && (PptMode || !PassThrough)
                && !UiLooksFullscreen(UiRectPhysical(), ScreenRectPhysical());
        }
    }
}
