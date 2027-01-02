// [职责] 界面命中、开合、换页、贴边隐藏。
// [测试] --paneltest

using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using InkEngine;
using InkLocalization;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace InkUi;

/// <summary>
/// 完整界面：收起态是**一个球**，点开是一条**按钮带**；球就是带子最左那一格。
///
/// 这是第一版，刻意只做"按钮 ＋ 命中测试"（色带、粗细滑块、「更多」抽屉都还没有）：
/// 先把**坐标 / DPI / 脏区 / 输入拦截**这四件最容易出错的事验对，
/// 后面搬色带和抽屉都只是堆代码（见 计划-底层对接界面.md 阶段 2）。
///
/// 它只认引擎的三个接口：画自己、解释点击、改状态走命令。
/// </summary>

public sealed partial class FullUi
{
    private bool _settingsBarDrag;
    private Vector2 _dragStart;
    private Vector2 _dragOrigin;
    private bool _dragMoved;

    // ---- 启动器几何（方案 B：紧凑壳 + 4×2 图标格 + 底部系统栏）----------------

    private const int PluginsTileCode = 12;
    private const int DocCamTileCode = 13;
    private const int NoiseTileCode = 14;
    private const int HubGridCols = 4;
    private const float HubTileH = 98f;
    private const float HubTileGap = 14f;
    private const float HubSysPrimaryH = 44f;
    private const float HubSysPrimaryGap = 12f;
    private const float HubSysUtilityH = 36f;
    private const float HubSysUtilityGap = 10f;
    /// <summary>启动器格子编号上界（0..14；含移除的 3/6/10、系统栏的 8/12 与分贝仪 14）。</summary>
    private const int HubTileTotal = 15;

    private static readonly int[] HomeGridCodesWithDocCam =
        { 0, 1, 2, NoiseTileCode, DocCamTileCode, 4, 7, 5 };
    private static readonly int[] HomeGridCodesNoDocCam =
        { 0, 1, 2, NoiseTileCode, 4, 7, 5 };

    /// <summary>主页 4×2 主格顺序（固定 8 格；极端情况下没有视频展台就按 4 列排 7 格）。</summary>
    private int[] HomeGridCodes => DocCamTileVisible ? HomeGridCodesWithDocCam : HomeGridCodesNoDocCam;

    private bool DocCamTileVisible => _host != null && _host.State.DocCamPluginInstalled;

    private int HubRows(int section)
    {
        if (section != 0) return 1;
        int count = HomeGridCodes.Length;
        return Math.Max(1, (count + HubGridCols - 1) / HubGridCols);
    }

    /// <summary>主页唯一的组头（「快捷工具」）起点：页头下方 12px 留白。</summary>
    private float HubSec0Y() => MoreRect().MinY + MorePad + MoreHeaderH + 12f;

    private RectF HubHeadRect()
    {
        float top = HubSec0Y();
        return new RectF
        {
            MinX = HubLeftX(), MinY = top,
            MaxX = HubLeftX() + HubContentW(), MaxY = top + MoreGroupHeadH,
        };
    }

    private float HubGridTopY() => HubSec0Y() + MoreGroupHeadH + 6f;

    private float HubGridBottomY()
    {
        int rows = HubRows(0);
        return HubGridTopY() + rows * HubTileH + Math.Max(0, rows - 1) * HubTileGap;
    }

    /// <summary>主格矩形：4 列满宽均分（每格宽 = (内容宽 − 3×格距) / 4）。</summary>
    private RectF HubGridTileRect(int index)
    {
        if (index < 0) return RectF.Empty;
        int col = index % HubGridCols, row = index / HubGridCols;
        float tileW = (HubContentW() - (HubGridCols - 1) * HubTileGap) / HubGridCols;
        float x = HubLeftX() + col * (tileW + HubTileGap);
        float y = HubGridTopY() + row * (HubTileH + HubTileGap);
        return new RectF { MinX = x, MinY = y, MaxX = x + tileW, MaxY = y + HubTileH };
    }

    /// <summary>版本/状态行：位于 4×2 网格下方分隔线之后（分隔线上 12px、下 12px 呼吸感）。</summary>
    private RectF HubStatusRect() => new()
    {
        MinX = HubLeftX(), MinY = HubGridBottomY() + 24f,
        MaxX = HubLeftX() + HubContentW(), MaxY = HubGridBottomY() + 24f + MoreStatusH,
    };

    private float HubSysPrimaryTopY() => HubStatusRect().MaxY + 10f;

    /// <summary>主系统行 3 格（设置 / 组件 / 更新说明），满宽三等分，间距 12。</summary>
    private RectF HubPrimarySysRect(int col)
    {
        float w = (HubContentW() - 2f * HubSysPrimaryGap) / 3f;
        float x = HubLeftX() + col * (w + HubSysPrimaryGap);
        float y = HubSysPrimaryTopY();
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + HubSysPrimaryH };
    }

    /// <summary>底端轻量工具行 4 格，满宽四等分，间距 10。</summary>
    private RectF HubUtilityRect(int col)
    {
        float w = (HubContentW() - 3f * HubSysUtilityGap) / 4f;
        float x = HubLeftX() + col * (w + HubSysUtilityGap);
        float y = HubSysPrimaryTopY() + HubSysPrimaryH + 12f;
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + HubSysUtilityH };
    }

    /// <summary>底栏 5 格：0 = 主系统行「设置」，1..4 = 底端工具行（日志/更新/重启/退出）。</summary>
    private RectF HubBottomRect(int i)
    {
        if (i == 0) return HubPrimarySysRect(0);
        if (i >= 1 && i <= 4) return HubUtilityRect(i - 1);
        return RectF.Empty;
    }

    // ---- 设置子页几何 --------------------------------------------------------

    private float SetToolHeadY() => SettingsY(0f);

    private RectF MoreProfileRect(int i)
    {
        var g = EnsureToolbarSettingsGeometry();
        int idx = Math.Clamp(i, 0, g.Profiles.Length - 1);
        return RectFromUi(g.Profiles[idx]);
    }

    /// <summary>
    /// 分组区芯片矩形（主栏 / 二级栏 / 未显示三区同一数据源）：供绘制、命中、拖动虚影与自检共用。
    /// 不在任何分组区（0 号球）或越界返回空矩形。
    /// </summary>
    private RectF MoreChipRect(int cell)
    {
        var g = EnsureToolbarSettingsGeometry();
        if (cell <= 0 || cell >= g.Chips.Length || !g.HasChip[cell]) return RectF.Empty;
        return RectFromUi(g.Chips[cell]);
    }

    /// <summary>
    /// 主栏 / 二级栏 / 未显示三区拖动落点：优先芯片（返回目标格身份），
    /// 否则落在区域卡片（含空区卡片）末尾，返回 <see cref="ToolbarSettingsLayout.DropZoneCode"/>；
    /// 都不在返回 -1。绘制、命中、松手三处共用这一份判据。
    /// </summary>
    private int ChipSlotAt(float x, float y)
    {
        var g = EnsureToolbarSettingsGeometry();
        int cell = ToolbarChipAt(x, y);
        if (cell > 0) return cell;
        for (int z = 0; z < 3; z++)
        {
            var zone = (ToolbarSettingsZone)z;
            if (zone == ToolbarSettingsZone.Secondary && !g.SecondaryEnabled) continue;
            var card = RectFromUi(g.Cards[z]);
            if (!card.IsEmpty && card.Contains(x, y))
                return ToolbarSettingsLayout.DropZoneCode(zone);
        }
        return -1;
    }

    /// <summary>
    /// 设置页三区芯片拖动落盘（<paramref name="drop"/>：目标芯片格 &gt;0 / 区域卡片末尾码 -2~-4）：
    ///   · 落到同区另一芯片 → 调整该区顺序；
    ///   · 落到另一区芯片或卡片 → 把该芯片直接移到目标区（目标芯片前或区末尾）；
    ///   · 未显示区顺序写在回退顺序 _order.Order；落盘后立即 CommitToolbarSettingsChange。
    /// </summary>
    private void MoveChipTo(int cell, int drop)
    {
        if (cell <= 0 || cell >= ToolbarSettingsLayout.TotalChipSlotCount
            || ToolbarSettingsLayout.IsLockedCell(cell) || drop == cell) return;
        if (drop > 0 && drop >= ToolbarSettingsLayout.TotalChipSlotCount) return;
        if (drop < -4 || drop == -1 || drop == 0) return;
        var main = ReadToolbarSurface("mainBar");
        var sec = ReadToolbarSurface("secondaryBar");
        var mainItems = new List<string>(main?.Items ?? new List<string>());
        var secItems = new List<string>(sec?.Items ?? new List<string>());
        bool secOn = sec?.Enabled == true;
        var plan = ToolbarSettingsLayout.ComputeGroups(mainItems, secItems, secOn, _order.Order);
        if (!plan.TryZoneOf(cell, out var sourceZone)) return;
        ToolbarSettingsZone targetZone;
        int targetCell = 0;
        if (drop > 0)
        {
            if (!plan.TryZoneOf(drop, out targetZone)) return;
            targetCell = drop;
        }
        else if (!ToolbarSettingsLayout.TryDropZone(drop, out targetZone)) return;
        if (targetZone == ToolbarSettingsZone.Secondary && !secOn) return;
        string cellId = ToolbarSettingsLayout.ActionIdForCell(cell);
        if (string.IsNullOrEmpty(cellId)) return;
        if (ToolbarSettingsLayout.IsDividerCell(cell) && targetZone == ToolbarSettingsZone.Secondary)
            return;                                  // 分割线只能留主栏 / 未显示
        string targetId = targetCell > 0 ? ToolbarSettingsLayout.ActionIdForCell(targetCell) : null;
        if (ToolbarSettingsLayout.IsDividerCell(cell) || ToolbarSettingsLayout.IsDividerCell(targetCell))
            EnsureToolbarProfileSnapshot().Preferences[UiProfilePreferences.KeyCustomDividers] = "1";

        bool wasMain = mainItems.Remove(cellId);
        if (!wasMain && sourceZone == ToolbarSettingsZone.Main) return;
        secItems.Remove(cellId);
        if (targetZone == ToolbarSettingsZone.Main)
        {
            int idx = targetId != null ? mainItems.IndexOf(targetId) : -1;
            if (idx < 0)
            {
                idx = mainItems.IndexOf(UiActionIds.PanelMore);
                if (idx < 0) idx = mainItems.IndexOf(UiActionIds.BarExpand);
                if (idx < 0) idx = mainItems.Count;
            }
            mainItems.Insert(idx, cellId);
            _toolbarUi.SyncLegacyMain = true;
        }
        else if (targetZone == ToolbarSettingsZone.Secondary)
        {
            ToolbarSettingsLayout.MoveListItem(secItems, cellId, targetId);
            if (wasMain) _toolbarUi.SyncLegacyMain = true;
        }
        else
        {
            if (wasMain) _toolbarUi.SyncLegacyMain = true;
            ToolbarSettingsLayout.MoveIntInOrder(_order.Order, cell,
                targetCell > 0 && targetCell != cell ? targetCell : 0, (int)Cell.More);
        }
        ToolbarNormalizeMainItems(mainItems, secOn ? secItems.Count : 0);
        WriteToolbarMainItems(mainItems);
        WriteToolbarItems("secondaryBar", secItems);
        _order.PressCell = -1;
        _order.PressId = 0;
        _order.Dragging = false;
        _order.Moved = false;
        _order.Drop = -1;
        CommitToolbarSettingsChange();
    }

    /// <summary>
    /// 行在当前分类页里的位置（单分类分页，2026-12-29 方案 B）：
    /// 只返回属于当前 `_settingsCat` 的行；隐藏分类的行返回空矩形（不绘制、不命中）。
    /// </summary>
    private RectF MoreRowRect(int i)
    {
        if (i < 0 || i >= Rows.Length) return RectF.Empty;
        var kind = Rows[i].Kind;
        int rowCat = SettingsRowCategory(kind);
        if (rowCat < 0 || (SettingsCategory)rowCat != _settingsCat) return RectF.Empty;
        switch (_settingsCat)
        {
            case SettingsCategory.Toolbar:
                if (_toolbarUi.SubTab != 0) return RectF.Empty;
                return SettingsGroupRowRect(SettingsToolbarGroupsTopContent(), SettingsToolbarGroups, kind);
            case SettingsCategory.Courseware:
                return SettingsGroupRowRect(MoreGroupHeadH, SettingsCoursewareGroups, kind);
            case SettingsCategory.Writing:
                return SettingsGroupRowRect(MoreGroupHeadH, SettingsWritingGroups, kind);
            case SettingsCategory.General:
                return SettingsGroupRowRect(MoreGroupHeadH, SettingsGeneralGroups, kind);
            case SettingsCategory.Backup:
                return SettingsGroupRowRect(MoreGroupHeadH, SettingsBackupGroups, kind);
            case SettingsCategory.GesturesWheel:
            {
                int slot = Array.IndexOf(SettingsGestureRows, kind);
                if (slot < 0) return RectF.Empty;
                return RectFromUi(EnsureGestureWheelGeometry().Rows[slot]);
            }
            default:
                return RectF.Empty;
        }
    }

    /// <summary>自检用：只在当前分类页里按行类型找矩形（跨分类需先切到所属分类）。</summary>
    private RectF SettingsRowRectFor(Row kind)
    {
        for (int i = 0; i < Rows.Length; i++)
            if (Rows[i].Kind == kind) return MoreRowRect(i);
        return RectF.Empty;
    }

    private RectF MoreSwitchRect(int i)
    {
        var row = MoreRowRect(i);
        float cy = (row.MinY + row.MaxY) * 0.5f;
        return new RectF
        {
            MinX = row.MaxX - SettingsCardPadX - MoreSwitchW,
            MinY = cy - MoreSwitchH * 0.5f,
            MaxX = row.MaxX - SettingsCardPadX,
            MaxY = cy + MoreSwitchH * 0.5f,
        };
    }

    // ---- 语言下拉（几何 / 命中 / 开合）--------------------------------------

    /// <summary>设置页“语言”行当前显示 / 下拉里打勾的那一项（未显式选过就按启动时的选择）。</summary>
    private string PendingLangPref => _host?.GetPref("lang") ?? Loc.PrefCode;

    /// <summary>选中项和启动语言不同才允许“重启以应用”，避免点一下做无意义的重启。</summary>
    private bool LangMenuApplyEnabled
        => !string.Equals(Loc.DisplayName(PendingLangPref), Loc.DisplayName(Loc.PrefCode),
                          StringComparison.Ordinal);

    /// <summary>
    /// 下拉卡片：右边缘对齐“语言”行，优先开在行下方；下面放不下就翻到上方。
    /// 卡片可以伸出设置面板（QueryBounds 在“更多”打开时就是整屏），只夹在屏幕内。
    /// </summary>
    private RectF LangMenuRect()
    {
        var row = MoreRowRect(RowIndex(Row.Language));
        float w = MathF.Min(LangMenuW, PanelScreen.MaxX - PanelScreen.MinX - 16f);
        float h = LangMenuH;
        // 右边缘让开设置页滚动条 10px：否则下拉自己的细滚动条和蓝色页面滚动条挨在一起。
        float x = row.MaxX - 10f - w;
        float y = row.MaxY + 6f;
        const float m = 8f;
        if (y + h > PanelScreen.MaxY - m) y = row.MinY - 6f - h;
        y = Math.Clamp(y, PanelScreen.MinY + m, MathF.Max(PanelScreen.MinY + m, PanelScreen.MaxY - m - h));
        // 翻到上方时会压住标题栏右侧的 ✕：整体左移一点，把关闭按钮让出来。
        if (y < MoreHeaderRect().MaxY)
        {
            float safeRight = MoreCloseRect().MinX - 8f;
            if (x + w > safeRight) x = safeRight - w;
        }
        x = Math.Clamp(x, PanelScreen.MinX + m, MathF.Max(PanelScreen.MinX + m, PanelScreen.MaxX - m - w));
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    private RectF LangMenuHeaderRect()
    {
        var r = LangMenuRect();
        return new RectF
        {
            MinX = r.MinX + LangMenuPad, MinY = r.MinY + LangMenuPad,
            MaxX = r.MaxX - LangMenuPad, MaxY = r.MinY + LangMenuPad + LangMenuHeadH,
        };
    }

    private RectF LangMenuItemsRect()
    {
        var head = LangMenuHeaderRect();
        return new RectF
        {
            MinX = head.MinX, MinY = head.MaxY + 2f,
            MaxX = head.MaxX, MaxY = head.MaxY + 2f + LangMenuRows * LangMenuItemH,
        };
    }

    private RectF LangMenuItemRect(int slot)
    {
        var list = LangMenuItemsRect();
        float y = list.MinY + slot * LangMenuItemH;
        return new RectF { MinX = list.MinX, MinY = y, MaxX = list.MaxX, MaxY = y + LangMenuItemH };
    }

    private RectF LangMenuFooterRect()
    {
        var r = LangMenuRect();
        return new RectF
        {
            MinX = r.MinX + LangMenuPad, MinY = r.MaxY - LangMenuPad - LangMenuFootH,
            MaxX = r.MaxX - LangMenuPad, MaxY = r.MaxY - LangMenuPad,
        };
    }

    /// <summary>命中：MoreHitLangItem+绝对下标 / MoreHitLangApply / MoreHitInside（菜单内空白）/ None。</summary>
    private int LangMenuHit(float x, float y)
    {
        if (!_langMenuOpen) return MoreHitNone;
        if (!LangMenuRect().Contains(x, y)) return MoreHitNone;
        if (LangMenuApplyEnabled && LangMenuFooterRect().Contains(x, y)) return MoreHitLangApply;
        var list = LangMenuItemsRect();
        if (list.Contains(x, y))
        {
            int slot = (int)((y - list.MinY) / LangMenuItemH);
            int i = LangMenuScrollTop + slot;
            if (slot >= 0 && slot < LangMenuRows && i >= 0 && i < LangMenuCount)
                return MoreHitLangItem + i;
        }
        return MoreHitInside;
    }

    private void OpenLangMenu()
    {
        var codes = Loc.PrefCodes;
        string pending = PendingLangPref;
        int sel = -1;
        for (int i = 0; i < codes.Count; i++)
            if (string.Equals(Loc.DisplayName(codes[i]), Loc.DisplayName(pending), StringComparison.Ordinal))
            { sel = i; break; }
        _langMenuScroll = sel >= 0
            ? Math.Clamp(sel - LangMenuRows + 1, 0, LangMenuScrollMax)
            : 0;
        _langMenuOpen = true;
        _langMenuHover = -1;
        _langMenuPress = -1;
        _langMenuDragged = false;
        _moreHover = MoreHitNone;
        _morePress = -1;
        HideTip();
        CancelTipHold();
        Invalidate();
    }

    private void CloseLangMenu()
    {
        if (!_langMenuOpen) return;
        _langMenuOpen = false;
        _langMenuHover = -1;
        _langMenuPress = -1;
        _langMenuDragged = false;
        Invalidate();
    }

    private void SelectLangMenu(int index)
    {
        var codes = Loc.PrefCodes;
        if (index < 0 || index >= codes.Count) return;
        // **system 也显式写下来**：否则“跟随系统”会被安装器语言顶掉（见 Engine 的优先级）。
        _host?.SetPref("lang", codes[index]);
        SavePrefs();
        Invalidate();
    }

    private void ScrollLangMenu(int deltaRows)
    {
        int next = Math.Clamp(_langMenuScroll + deltaRows, 0, LangMenuScrollMax);
        if (next == _langMenuScroll) return;
        _langMenuScroll = next;
        Invalidate();
    }

    private void ApplyLangMenu()
    {
        if (!LangMenuApplyEnabled) return;
        CloseLangMenu();
        _host?.Commands.RestartForLanguage();
    }

    /// <summary>历史清理那一行右侧的值。</summary>
    private string HistoryDaysName(string pref) => pref switch
    {
        "0" or "forever" => "永久",
        "90" => "90 天",
        "30" => "30 天",
        "7" => "7 天",
        _ => "1 年",
    };

    // ---- 命中 ----------------------------------------------------------------

    private int MoreHitAt(float x, float y)
    {
        if (!_moreOpen) return MoreHitNone;
        // 下拉可以伸出设置面板，必须先于“面板外 = 空白”判断。
        if (_langMenuOpen)
        {
            int lang = LangMenuHit(x, y);
            if (lang != MoreHitNone) return lang;
        }
        if (!MoreRect().Contains(x, y)) return MoreHitNone;
        if (MoreCloseRect().Contains(x, y)) return MoreHitClose;
        if (_morePage != MorePage.Home && MoreBackRect().Contains(x, y)) return MoreHitBack;

        // A3.3：页面内容命中交给当前 IPage；返回值仍是旧整数码（input 层暂时不改）。
        var pageHit = _pageHost?.Current?.HitTest(x, y) ?? PageHit.None;
        return pageHit.Kind == PageHitKind.None ? MoreHitInside : pageHit.Index;
    }

    // ---- 稳定命中目标（A0，2026-11-08）------------------------------------
    // 先做“旧整数 → 稳定 HitTarget”的适配层：几何仍然只有 MoreHitAt 一份，
    // 新代码用 ActionId，旧代码继续用整数；双跑通过后再把 MoreHitAt 删掉。

    internal HitTarget MoreHitTargetAt(float x, float y)
        => HitTargetFromLegacy(MoreHitAt(x, y));

    private HitTarget HitTargetFromLegacy(int hit)
    {
        if (hit == MoreHitNone) return HitTarget.None;
        if (hit == MoreHitInside) return new HitTarget(HitKind.Inside, "page.surface");
        if (hit == MoreHitClose) return new HitTarget(HitKind.PageClose, "page.close");
        if (hit == MoreHitBack) return new HitTarget(HitKind.PageBack, "page.back");

        if (_morePage == MorePage.Settings
            && hit >= MoreHitProfile && hit < MoreHitProfile + 3)
        {
            int i = hit - MoreHitProfile;
            return new HitTarget(HitKind.SettingsProfile, $"settings.toolbar.profile{i}", i);
        }

        if (_morePage == MorePage.Settings && IsToolbarSettingsHit(hit))
            return new HitTarget(HitKind.SettingsRow, ToolbarControlActionId(hit), hit);

        if (_morePage == MorePage.Settings
            && hit >= MoreHitChip && hit < MoreHitChip + ToolbarSettingsLayout.TotalChipSlotCount)
        {
            int cell = hit - MoreHitChip;
            return new HitTarget(HitKind.SettingsChip, $"settings.toolbar.chip{cell}", cell);
        }

        if (hit >= MoreHitRow && hit < MoreHitRow + Rows.Length)
        {
            int i = hit - MoreHitRow;
            return new HitTarget(HitKind.SettingsRow, RowActionId(Rows[i].Kind), i);
        }

        if (_morePage == MorePage.Settings && IsHotkeySettingsHit(hit))
            return new HitTarget(HitKind.SettingsRow, HotkeyActionId(hit), hit);

        if (hit == MoreHitGesturesResetWheel)
            return new HitTarget(HitKind.SettingsRow, "settings.gestures.resetWheel", hit);
        if (hit == MoreHitGesturesResetTouch)
            return new HitTarget(HitKind.SettingsRow, "settings.gestures.resetTouch", hit);

        if (hit >= MoreHitTile && hit < MoreHitTile + HubTileTotal)
        {
            int code = hit - MoreHitTile;
            return new HitTarget(HitKind.HubTile, HubActionId(code), code);
        }

        if (hit >= MoreHitRecentPageRow && hit < MoreHitRecentPageRow + RecentPageMax * RecentPageGroups)
        {
            int slot = hit - MoreHitRecentPageRow;
            return new HitTarget(HitKind.RecentDoc,
                $"more.recent.slot{slot / RecentPageMax}.{slot % RecentPageMax}", slot);
        }

        if (hit >= MoreHitBottom && hit < MoreHitBottom + MoreBottomTiles.Length)
        {
            int i = hit - MoreHitBottom;
            return new HitTarget(HitKind.BottomTile, BottomActionId(i), i);
        }

        if (hit >= MoreHitSettingsNav && hit < MoreHitSettingsNav + SettingsCatNames.Length)
        {
            int i = hit - MoreHitSettingsNav;
            return new HitTarget(HitKind.SettingsNav, SettingsNavActionId(i), i);
        }

        if (hit == MoreHitSettingsScroll)
            return new HitTarget(HitKind.SettingsScroll, "more.settings.scroll");

        if (hit >= MoreHitLangItem && hit < MoreHitLangItem + LangMenuCount)
        {
            int i = hit - MoreHitLangItem;
            return new HitTarget(HitKind.PopupItem, $"settings.general.language.item{i}", i);
        }
        if (hit == MoreHitLangApply)
            return new HitTarget(HitKind.PopupItem, "settings.general.language.apply");

        if (hit >= ApiHitProvider && hit <= ApiHitKeyLink)
        {
            string id = hit switch
            {
                ApiHitProvider => "api.provider",
                ApiHitBase => "api.base",
                ApiHitKey => "api.key",
                ApiHitModel => "api.model",
                ApiHitFetch => "api.fetchModels",
                ApiHitSave => "api.save",
                ApiHitCancel => "api.cancel",
                ApiHitDelete => "api.delete",
                ApiHitKeyLink => "api.keyUrl",
                _ => "api.control",
            };
            return new HitTarget(HitKind.PopupItem, id, hit);
        }
        if (hit == ApiHitProviderMenu)
            return new HitTarget(HitKind.PopupItem, "api.provider.menu", hit);
        if (hit >= ApiHitProviderItemBase)
            return new HitTarget(HitKind.PopupItem, $"api.provider.item{hit - ApiHitProviderItemBase}",
                                 hit - ApiHitProviderItemBase);

        string logId = LogActionId(hit);
        if (logId != null)
            return new HitTarget(HitKind.LogButton, logId);

        return new HitTarget(HitKind.Unknown, $"legacy.{hit}", hit);
    }

    private static string HubActionId(int code)
    {
        switch (code)
        {
            case 0: return "more.home.timer";
            case 1: return "more.home.rollCard";
            case 2: return "more.home.rollOne";
            case 3: return "more.home.save";
            case 4: return "more.home.open";
            case 5: return "more.home.replay";
            case 6: return "more.home.closeDocument";
            case 7: return "more.home.recent";
        }
        if (code == NoiseTileCode) return "more.home.noise";
        if (code == DocCamTileCode) return "more.home.doccam";
        if (code == HelpTileCode) return "more.home.help";
        if (code == PluginsTileCode) return "more.home.plugins";
        return $"more.home.tile{code}";
    }

    private static string BottomActionId(int i) => i switch
    {
        0 => "more.bottom.settings",
        1 => "more.bottom.log",
        2 => "more.bottom.checkUpdate",
        3 => "more.bottom.restart",
        4 => "more.bottom.quit",
        _ => $"more.bottom.{i}",
    };

    private static string SettingsNavActionId(int i) => i switch
    {
        0 => "more.settings.nav.toolbar",
        1 => "more.settings.nav.courseware",
        2 => "more.settings.nav.writing",
        3 => "more.settings.nav.gesturesWheel",
        4 => "more.settings.nav.quickradial",
        5 => "more.settings.nav.hotkeys",
        6 => "more.settings.nav.general",
        7 => "more.settings.nav.backup",
        _ => $"more.settings.nav.{i}",
    };

    private static string LogActionId(int hit) => hit switch
    {
        MoreHitLogNote => "more.log.note",
        MoreHitLogUpload => "more.log.upload",
        MoreHitLogExport => "more.log.export",
        MoreHitLogOlder => "more.log.older",
        MoreHitLogGroup => "more.log.group",
        MoreHitLogGroupUrl => "more.log.groupUrl",
        MoreHitLogQr => "more.log.qr",
        _ => null,
    };

    // ---- 开/关与换页 ---------------------------------------------------------

    /// <summary>打开面板（入口只有主条「…」那一格）。</summary>
    private void OpenMore()
    {
        CancelHotkeyRecording();
        _quickDiscOpen = false;
        // 模态互斥：更多面板打开前无条件关掉收藏/图形面板（未开时是空操作）。
        // 放在这里而不是只写在“更多”格里，保证以后从别处打开更多也不会两个模态叠着。
        _host?.Commands.CloseLibraryPanel();
        // 任务管理器可能在运行期间把自启关掉/打开；每次打开抽屉重读一次。
        _host?.Commands.RefreshAutoStart();
        _host?.Commands.RefreshFileOpenWith();
        _host?.Commands.RefreshDesktopShortcuts();
        _railHover = false;
        _rail.To(0f, Tokens.RailMs);

        _moreOpen = true;
        SetMorePage(MorePage.Home, push: false);   // 每次打开都回启动器（肌肉记忆：底栏永远同一处）
        _settingsScroll = 0f;
        _settingsScrollDrag = false;
        ResetSettingsTouch();
        ResetSettingsFocus();
        _moreHover = MoreHitNone;
        _morePress = -1;
        _hubHint = "";
        _more.Jump(0f);
        _more.To(1f, Tokens.MoreOpenMs);
        _moreH.Jump(MoreTargetH());
        Invalidate();
        _host?.Commands.RefreshOverlayZOrder();
    }

    /// <summary>关闭面板。动画期间 QueryBounds 仍报整屏（遮罩要淡出去）。</summary>
    private void CloseMore()
    {
        if (!_moreOpen) return;
        CloseLangMenu();
        CancelHotkeyRecording();
        _host?.TextInput?.Commit();
        if (_host?.State.LogNoteEditing == true) _host.Commands.EndLogNoteEdit(true);
        _moreOpen = false;
        _host?.Commands.SetPageBarPreview(false);
        _moreHover = MoreHitNone;
        _morePress = -1;
        _order.PressCell = -1;
        _order.PressId = 0;
        _order.Dragging = false;
        _order.Drop = -1;
        _settingsScrollDrag = false;
        _settingsBarDrag = false;
        ResetSettingsTouch();
        ResetSettingsFocus();
        HideTip();              // 面板里的提示跟着收（触摸长按候选也作废）
        CancelTipHold();
        _more.To(0f, Tokens.MoreCloseMs);
        Invalidate();
        // 立即请引擎刷新一次 Z 序：白板/PDF 关闭置顶时重新拿前台 + 刷新任务栏全屏登记；
        // 桌面批注/穿透置顶态时立刻把主覆盖层和接输入小窗抬回任务栏之上（不等 250ms 定时器）。
        _host?.Commands.RefreshOverlayZOrder();
    }

    /// <summary>关闭动画结束后再清 PageHost，避免淡出时闪回 Home 内容。</summary>
    private void FinishMoreCloseIfDone()
    {
        if (_moreOpen || _more.Running) return;
        if (_pageHost == null || _pageHost.Count == 0) return;
        _pageHost.Close(animate: false);
    }

    private void UpdateMoreHeight()
    {
        float target = MoreTargetH();
        if (MathF.Abs(_moreH.Value - target) > 0.5f) _moreH.To(target, 167);
    }

    /// <summary>画面板：遮罩（全屏）＋ 卡片 ＋ 按页切内容。**最后画**，压住一切。</summary>
    private void DrawMorePanel(ID2D1DeviceContext ctx)
    {
        float a = Math.Clamp(_more.Value, 0f, 1f);
        if (a <= 0.003f) return;
        UpdateMoreHeight();

        var scrim = _dark ? Tokens.ScrimDark : Tokens.ScrimLight;
        var shade = Brush(ctx, new Color4(scrim.R, scrim.G, scrim.B, QA(scrim.A * a)));
        if (EditingBars) DrawScrimAroundBar(ctx, shade);      // 正在摆条：批注栏要看得清，不压暗
        else ctx.FillRectangle(
            new Vortice.RawRectF(_screen.MinX, _screen.MinY, _screen.MaxX, _screen.MaxY), shade);

        // 面板（更多 / 设置 / 说明…）按「整体大小」排版，批注栏按自己的大小：这里换一次单位，里面照旧。
        var saved = ctx.Transform;
        var panelSpace = Matrix3x2.CreateScale(PanelK) * saved;
        var r = MoreRect();
        float k = 0.97f + 0.03f * a;
        var c = new Vector2((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        ctx.Transform = Matrix3x2.CreateTranslation(-c.X, -c.Y)
                      * Matrix3x2.CreateScale(k, k)
                      * Matrix3x2.CreateTranslation(c.X, c.Y)
                      * panelSpace;
        try { DrawMorePanelCore(ctx); }
        finally { ctx.Transform = saved; }
    }

    private void DrawMorePanelCore(ID2D1DeviceContext ctx)
    {
        var r = MoreRect();
        var card = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 20f, 20f);
        ctx.FillRoundedRectangle(card, Brush(ctx, _dark ? Tokens.PopoverPanelDark : Tokens.PopoverPanelLight));
        ctx.DrawRoundedRectangle(card, Brush(ctx, BorderCol), 1f);

        // 标题（启动器「更多」/ 子页「设置」「使用说明」）＋ 返回 ＋ 关闭
        string title = _morePage switch
        {
            MorePage.Home => "更多",
            MorePage.Settings => "设置",
            MorePage.Log => "日志与反馈",
            MorePage.Api => "AI 服务",
            MorePage.Recent => "最近文档",
            MorePage.Plugins => "组件",
            MorePage.Pressure => "压感曲线",
            _ => "更新说明",
        };
        bool showBack = _morePage != MorePage.Home;
        _widgets.Text(ctx, title,
                      new RectF { MinX = MoreHeaderRect().MinX + (showBack ? MoreCloseSize + 8f : 0f),
                                  MinY = MoreHeaderRect().MinY, MaxX = MoreHeaderRect().MaxX, MaxY = MoreHeaderRect().MaxY },
                      17f, Brush(ctx, InkCol), center: false);
        if (showBack)
        {
            _widgets.Text(ctx, "‹", MoreBackRect(), 24f,
                          Brush(ctx, _moreHover == MoreHitBack ? InkCol : MutedCol));
        }
        _widgets.Text(ctx, "✕", MoreCloseRect(), 15f,
                      Brush(ctx, _moreHover == MoreHitClose ? InkCol : MutedCol));

        if (_pageHost?.Current != null)
            _pageHost.Render(ctx);

        // 下拉必须压在页面内容之上（它可能伸出设置面板）。
        if (_langMenuOpen) DrawLangMenu(ctx);
    }

    /// <summary>
    /// 语言下拉（参考 WinUI 3 ComboBox flyout）：表头 + 11 项（8 行可见，可滚）+ 底部重启按钮。
    /// 当前项用强调色 + 左侧竖条 + 对勾，别只靠颜色区分。
    /// </summary>
    private void DrawLangMenu(ID2D1DeviceContext ctx)
    {
        var r = LangMenuRect();
        var shadow = new RoundedRectangle(
            new Vortice.RawRectF(r.MinX + 1f, r.MinY + 5f, r.MaxX + 1f, r.MaxY + 5f), 12f, 12f);
        ctx.FillRoundedRectangle(shadow, Brush(ctx, new Color4(0f, 0f, 0f, _dark ? 0.34f : 0.14f)));

        var card = new RoundedRectangle(
            new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 12f, 12f);
        // 下拉是浮在设置页上的，必须**完全不透明**：PopoverPanel 的 0.98 alpha 会让
        // 底下的蓝色档位按钮透出来，看着像菜单里多了一块高亮。
        var panelCol = _dark ? Tokens.PopoverPanelDark : Tokens.PopoverPanelLight;
        ctx.FillRoundedRectangle(card, Brush(ctx, new Color4(panelCol.R, panelCol.G, panelCol.B, 1f)));
        ctx.DrawRoundedRectangle(card, Brush(ctx, BorderCol), 1f);

        var sep = new Color4(InkCol.R, InkCol.G, InkCol.B, 0.10f);
        var head = LangMenuHeaderRect();
        _widgets.TextLeftMiddle(ctx, "语言",
            new RectF { MinX = head.MinX + 10f, MinY = head.MinY, MaxX = head.MaxX - 10f, MaxY = head.MaxY },
            12f, Brush(ctx, MutedCol));
        ctx.DrawLine(new Vector2(r.MinX + LangMenuPad, head.MaxY + 1f),
                     new Vector2(r.MaxX - LangMenuPad, head.MaxY + 1f), Brush(ctx, sep), 1f);

        var codes = Loc.PrefCodes;
        string pending = PendingLangPref;
        for (int slot = 0; slot < LangMenuRows; slot++)
        {
            int i = LangMenuScrollTop + slot;
            if (i < 0 || i >= codes.Count) break;
            var ir = LangMenuItemRect(slot);
            bool selected = string.Equals(Loc.DisplayName(codes[i]), Loc.DisplayName(pending),
                                          StringComparison.Ordinal);
            if (_langMenuHover == i)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(ir.MinX + 2f, ir.MinY + 1f,
                                                             ir.MaxX - 2f, ir.MaxY - 1f), 6f, 6f),
                    Brush(ctx, HoverCol));
            if (selected)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(ir.MinX + 2f, ir.MinY + 9f,
                                                             ir.MinX + 4f, ir.MaxY - 9f), 1f, 1f),
                    Brush(ctx, Tokens.Accent));

            string name = codes[i] == Loc.SystemCode ? "跟随系统" : Loc.DisplayName(codes[i]);
            _widgets.TextLeftMiddle(ctx, name,
                new RectF { MinX = ir.MinX + 12f, MinY = ir.MinY, MaxX = ir.MaxX - 34f, MaxY = ir.MaxY },
                12.5f, Brush(ctx, selected ? Tokens.Accent : InkCol));

            if (selected)
            {
                // 对勾用两笔画：不依赖字体里有没有 ✓（和 ✕ 一样走线条更稳）。
                float cx = ir.MaxX - 16f, cy = (ir.MinY + ir.MaxY) * 0.5f;
                var pen = Brush(ctx, Tokens.Accent);
                ctx.DrawLine(new Vector2(cx - 5f, cy), new Vector2(cx - 1.5f, cy + 3.5f), pen, 1.6f);
                ctx.DrawLine(new Vector2(cx - 1.5f, cy + 3.5f), new Vector2(cx + 5f, cy - 4f), pen, 1.6f);
            }
        }

        // 11 项只露 8 行：右侧细滚动条（滚轮 / 按住上下拖都能滚）。
        if (LangMenuScrollMax > 0)
        {
            var list = LangMenuItemsRect();
            float trackX = r.MaxX - 5f;
            float top = list.MinY + 2f, bottom = list.MinY + LangMenuRows * LangMenuItemH - 2f;
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(trackX, top, trackX + 2f, bottom), 1f, 1f),
                Brush(ctx, new Color4(InkCol.R, InkCol.G, InkCol.B, 0.10f)));
            float thumbH = MathF.Max(18f, (bottom - top) * LangMenuRows / LangMenuCount);
            float t = (float)LangMenuScrollTop / LangMenuScrollMax;
            float y0 = top + (bottom - top - thumbH) * t;
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(trackX - 0.5f, y0, trackX + 2.5f, y0 + thumbH), 1.5f, 1.5f),
                Brush(ctx, new Color4(InkCol.R, InkCol.G, InkCol.B, 0.28f)));
        }

        var foot = LangMenuFooterRect();
        ctx.DrawLine(new Vector2(r.MinX + LangMenuPad, foot.MinY - 1f),
                     new Vector2(r.MaxX - LangMenuPad, foot.MinY - 1f), Brush(ctx, sep), 1f);
        bool on = LangMenuApplyEnabled;
        if (on && _langMenuHover == MoreHitLangApply)
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(foot.MinX + 2f, foot.MinY + 1f,
                                                         foot.MaxX - 2f, foot.MaxY - 1f), 6f, 6f),
                Brush(ctx, HoverCol));
        _widgets.Text(ctx, "重启以应用", foot, 12.5f,
                      Brush(ctx, on ? Tokens.Accent : MutedCol), center: true);
    }

    // ---- 启动器绘制 ----------------------------------------------------------

    /// <summary>
    /// 启动器格子的表：`Hint` **不再画在格子里**（2026-10-02 第二批：搬进悬停/长按提示），
    /// 但它是提示的**唯一文案来源**——绘制、命中、提示都读这一份。
    /// 格子编号：课堂 0..2（计时 / 点名 / 随机一人）、AI 9（AI 出题）、墨迹 3..7（保存… / 打开… /
    /// 墨迹回放 / 关闭文档 / 最近文档——2026-11-16 合并成独立页）。
    /// </summary>
    private (string Label, string Hint, bool Enabled, bool Danger) HubTileInfo(int code) => code switch
    {
        0 => ("计时器", "倒计时 / 正计时 / 秒表 / 时间；卡片可拖动、双击放大", true, false),
        1 => ("点名", "全名单，抽过的不重复；范围可设", true, false),
        2 => ("随机一人", "自动抽一个，1.5 秒自动关", true, false),
        3 => ("保存…", "整份板书存成 .inkb，或存成图片（jpg / png，好发微信）", _host != null && !_host.State.PptMode && _host.State.StrokeCount > 0, false),
        4 => ("打开…", _host?.State.PdfPluginInstalled == true
                  ? "打开板书(.inkb) / 图片 / PDF / PPT；图片可多选"
                  : "打开板书(.inkb) / 图片 / PPT；图片可多选",
              _host != null && !_host.State.PptMode, false),
        5 => ("墨迹回放", "把这一屏的板书重演一遍（只读，不动板书）", _host != null && (_host.State.ReplayActive || _host.State.StrokeCount > 0), false),
        6 => ("关闭文档",
              _host != null && _host.State.DocOpen
                  ? $"关掉《{_host.State.DocInfo}》；批注留在画布上"
                  : "关掉当前文档；批注留在画布上",
              _host != null && _host.State.DocOpen, false),
        // 最近文档（2026-11-16 合并入口）：原来的「历史板书」格改名，点开一个独立页
        // （PDF/图片 / PPT / 板书 三组），不再直接弹系统对话框。**始终可用**：
        // 两份列表都空时页里给空态；置灰会让用户以为功能没了。
        7 => ("最近文档",
              _host?.State.PdfPluginInstalled == true
                  ? "PDF / PPT / 板书历史；最近用过的都在这儿"
                  : "PPT / 板书历史；最近用过的都在这儿",
              true, false),
        NoiseTileCode => ((_host?.State.NoiseMeterTitleStyle ?? 0) == 1 ? "自习修仙" : "极简分贝",
              "实时分贝悬浮监测；极简分贝与自习修仙双档随心切换",
              true, false),
        DocCamTileCode => ("视频展台",
              "高拍仪 / 摄像头高清展示、多图对比，并可一键发到白板或叠加批注",
              true, false),
        HelpTileCode => ("更新说明",
              "查看本版及近期版本的简要更新内容",
              true, false),
        PluginsTileCode => ("组件",
              "查看已预装组件；AI 助手从这里打开（组件随安装包提供，无需下载）",
              true, false),
        _ => ("", "", false, false),
    };

    /// <summary>底栏「检查更新」格随状态换文案：查 → 检查更新，查到待装 → 安装更新。</summary>
    private string BottomTileLabel(int idx)
    {
        if (idx != 2 || _host == null) return MoreBottomTiles[idx].Label;
        return _host.State.UpdateStage switch
        {
            UpdateStage.Available => "安装更新",
            UpdateStage.Downloading => "下载中",
            UpdateStage.Ready => "重启更新",
            _ => MoreBottomTiles[idx].Label,
        };
    }

    /// <summary>
    /// 底栏五格的唯一一份表（2026-10-02 第二批：小字搬进提示，格子上只留标题；
    /// 2026-10-17 加「日志」——放在「设置」后面，上传/导出合并成它一个入口）。
    /// 绘制、命中、提示都读它。
    /// </summary>
    private static readonly (string Label, string Hint, bool Danger)[] MoreBottomTiles =
    {
        ("设置", "外观 / 书写 / 墨迹 / 工具条，都在里面", false),
        ("日志", "上传运行日志给开发；加群反馈也在这里", false),
        ("检查更新", "当前 v{0}；后台只提示稳定版更新，主动点这里可检查最新版", false),
        ("重启软件", "像电脑重启：不恢复本次板书（自动存档还在）", false),
        ("退出", "关掉批注（会先把键位落盘）", true),
    };

    /// <summary>
    /// 画一个主格大卡片（R8 舒展启动台）：14 圆角柔和实体底 + 发丝描边 + 40×40 柔光图标圆底托
    /// + 下方 13.5px 标签。悬停淡主色底 + 微亮描边；禁用态图标、圆底托与文字同步淡化。
    /// </summary>
    private void DrawHubTile(ID2D1DeviceContext ctx, in RectF t, string label, bool enabled, bool danger, int hitCode)
    {
        int code = hitCode - MoreHitTile;
        bool hot = _moreHover == hitCode;
        bool noiseOn = code == NoiseTileCode && _host?.State.NoiseMeterOpen == true;
        var rr = new RoundedRectangle(new Vortice.RawRectF(t.MinX, t.MinY, t.MaxX, t.MaxY), 14f, 14f);
        Color4 fill = noiseOn
            ? (_dark ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.20f)
                     : new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.12f))
            : _dark
            ? (hot ? new Color4(0.43f, 0.72f, 1f, 0.16f)
                   : new Color4(1f, 1f, 1f, 0.06f))
            : (hot ? new Color4(0.906f, 0.949f, 0.996f, 1f)
                   : new Color4(0.957f, 0.964f, 0.978f, 1f));
        Color4 border = noiseOn
            ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, _dark ? 0.78f : 0.68f)
            : _dark
            ? (hot ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.52f)
                   : new Color4(1f, 1f, 1f, 0.085f))
            : (hot ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.42f)
                   : new Color4(0f, 0f, 0f, 0.065f));
        ctx.FillRoundedRectangle(rr, Brush(ctx, fill));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, border), noiseOn ? 1.6f : 1f);

        Color4 ink = !enabled ? new Color4(InkCol.R, InkCol.G, InkCol.B, 0.38f)
                   : danger ? new Color4(0.84f, 0.22f, 0.22f, 1f)
                   : InkCol;

        var center = new Vector2((t.MinX + t.MaxX) * 0.5f, t.MinY + 35f);
        float fade = enabled ? 1f : 0.55f;
        var disc = new Ellipse(center, 20f, 20f);
        Color4 discFill = _dark
            ? new Color4(1f, 1f, 1f, 0.08f * fade)
            : new Color4(1f, 1f, 1f, 0.92f * fade);
        Color4 discEdge = _dark
            ? new Color4(1f, 1f, 1f, 0.05f * fade)
            : new Color4(0f, 0f, 0f, 0.05f * fade);
        ctx.FillEllipse(disc, Brush(ctx, discFill));
        ctx.DrawEllipse(disc, Brush(ctx, discEdge), 1f);

        var iconBox = new RectF
        {
            MinX = center.X - 20f, MinY = center.Y - 20f,
            MaxX = center.X + 20f, MaxY = center.Y + 20f,
        };
        DrawHubIcon(ctx, code, iconBox, Brush(ctx, ink));
        var labelBox = new RectF
        {
            MinX = t.MinX + 4f, MinY = t.MinY + 62f,
            MaxX = t.MaxX - 4f, MaxY = t.MaxY - 10f,
        };
        _widgets.Text(ctx, label, labelBox, 13.5f, Brush(ctx, ink));
    }

    /// <summary>主格 22px 图标（优先复用 IconAtlas 已有图标，其余是 hub* 自绘矢量图）。</summary>
    private void DrawHubIcon(ID2D1DeviceContext ctx, int code, in RectF box, ID2D1Brush brush)
    {
        string icon = code switch
        {
            0 => "hubTimer",
            1 => "hubRoll",
            2 => "laserSparkle",
            NoiseTileCode => "hubNoise",
            DocCamTileCode => "camera",
            4 => "hubFolder",
            7 => "hubRecent",
            5 => "hubReplay",
            _ => "more",
        };
        IconAtlas.DrawCentered(ctx, icon, box, 22f, brush);
    }

    /// <summary>
    /// 底部系统栏（两行）：1px 极淡分隔线 + 版本/状态行 + 主行 3 胶囊（设置/组件/更新说明）
    /// + 底端轻量工具行 4 格（日志/检查更新/重启软件/退出）。绘制与命中共用几何函数。
    /// </summary>
    private void DrawHubSystemBar(ID2D1DeviceContext ctx)
    {
        float divY = HubGridBottomY() + 12f;
        var sep = new Color4(BorderCol.R, BorderCol.G, BorderCol.B, 0.24f);
        ctx.DrawLine(new Vector2(HubLeftX(), divY),
                     new Vector2(HubLeftX() + HubContentW(), divY),
                     Brush(ctx, sep), 1f);

        var st = _host.State;
        string status = !string.IsNullOrEmpty(_hubHint) ? _hubHint
                      : !string.IsNullOrEmpty(st.InkStatus) ? st.InkStatus
                      : st.UpdateStage != UpdateStage.Idle && !string.IsNullOrEmpty(st.UpdateText) ? st.UpdateText
                      : $"v{ProductInfo.Version}";
        if (status.Length != 0)
            _widgets.Text(ctx, status, HubStatusRect(), 11.5f, Brush(ctx, MutedCol), center: false);

        DrawHubPrimaryPill(ctx, HubPrimarySysRect(0), MoreBottomTiles[0].Label, "settings",
                           MoreHitBottom + 0, accent: false);
        DrawHubPrimaryPill(ctx, HubPrimarySysRect(1), HubTileInfo(PluginsTileCode).Label, "apps",
                           MoreHitTile + PluginsTileCode, accent: false);
        DrawHubPrimaryPill(ctx, HubPrimarySysRect(2), HubTileInfo(HelpTileCode).Label, "hubGuide",
                           MoreHitTile + HelpTileCode, accent: false);

        for (int i = 1; i < MoreBottomTiles.Length; i++)
            DrawHubUtilityButton(ctx, HubBottomRect(i), BottomTileLabel(i),
                                 MoreHitBottom + i, MoreBottomTiles[i].Danger);

        if (UpdateAvailable)
        {
            var tr = HubBottomRect(2);
            DrawUpdateDot(ctx, new Vector2(tr.MaxX - 10f, tr.MinY + 8f), 4.5f, 1f);
        }
    }

    /// <summary>主系统行胶囊：高 44、圆角 12，17px 图标 + 13.5px 标签居中成组。</summary>
    private void DrawHubPrimaryPill(ID2D1DeviceContext ctx, in RectF r, string label, string icon,
                                    int hitCode, bool accent)
    {
        bool hot = _moreHover == hitCode;
        var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 12f, 12f);
        Color4 fill, border, ink;
        Color4 accentInk = _dark ? new Color4(0.43f, 0.72f, 1f, 1f) : Tokens.Accent;
        if (accent)
        {
            fill = new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B,
                _dark ? (hot ? 0.28f : 0.18f) : (hot ? 0.17f : 0.10f));
            border = new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B,
                _dark ? (hot ? 0.48f : 0.38f) : (hot ? 0.36f : 0.26f));
            ink = accentInk;
        }
        else
        {
            fill = _dark
                ? (hot ? new Color4(0.43f, 0.72f, 1f, 0.16f)
                       : new Color4(1f, 1f, 1f, 0.06f))
                : (hot ? new Color4(0.906f, 0.949f, 0.996f, 1f)
                       : new Color4(0.957f, 0.964f, 0.978f, 1f));
            border = _dark
                ? (hot ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.52f)
                       : new Color4(1f, 1f, 1f, 0.085f))
                : (hot ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.42f)
                       : new Color4(0f, 0f, 0f, 0.065f));
            ink = InkCol;
        }
        ctx.FillRoundedRectangle(rr, Brush(ctx, fill));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, border), 1f);

        const float size = 13.5f, iconSize = 17f, gap = 7f;
        float labelW = accent ? _widgets.MeasureSemiBold(label, size) : _widgets.Measure(label, size);
        float total = iconSize + gap + labelW;
        float x = (r.MinX + r.MaxX - total) * 0.5f;
        float cy = (r.MinY + r.MaxY) * 0.5f;
        var iconBox = new RectF
        {
            MinX = x, MinY = cy - iconSize * 0.5f,
            MaxX = x + iconSize, MaxY = cy + iconSize * 0.5f,
        };
        IconAtlas.DrawCentered(ctx, icon, iconBox, iconSize, Brush(ctx, ink));
        // 宽度多给 4（左右各 2 留量），避免 DirectWrite 因浮点测量误差把两字标签折行；中心不变。
        var labelBox = new RectF
        {
            MinX = x + iconSize + gap - 2f, MinY = r.MinY,
            MaxX = x + iconSize + gap + labelW + 2f, MaxY = r.MaxY,
        };
        if (accent) _widgets.TextSemiBold(ctx, label, labelBox, size, Brush(ctx, ink), center: true);
        else _widgets.Text(ctx, label, labelBox, size, Brush(ctx, ink), center: true);
    }

    /// <summary>底端轻量工具按钮：高 36、圆角 10、平时透明无框，悬停浮现淡底（退出为淡红底）。</summary>
    private void DrawHubUtilityButton(ID2D1DeviceContext ctx, in RectF r, string label,
                                      int hitCode, bool danger)
    {
        bool hot = _moreHover == hitCode;
        if (hot)
        {
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 10f, 10f);
            Color4 bg = danger
                ? new Color4(0.86f, 0.22f, 0.22f, 0.11f)
                : HoverCol;
            ctx.FillRoundedRectangle(rr, Brush(ctx, bg));
        }
        Color4 ink = danger
            ? new Color4(0.84f, 0.22f, 0.22f, 1f)
            : (hot ? InkCol : MutedCol);
        _widgets.Text(ctx, label, r, 13f, Brush(ctx, ink));
    }

    /// <summary>日志页右侧的二维码卡片：白底（扫码要对比度）、图 + 一行小字。</summary>
    private void DrawLogQrCard(ID2D1DeviceContext ctx)
    {
        var card = LogQrCardRect();
        var rr = new RoundedRectangle(
            new Vortice.RawRectF(card.MinX, card.MinY, card.MaxX, card.MaxY), 12f, 12f);
        ctx.FillRoundedRectangle(rr, Brush(ctx, new Color4(1f, 1f, 1f, 1f)));
        ctx.DrawRoundedRectangle(rr,
            Brush(ctx, _moreHover == MoreHitLogQr ? Tokens.Accent : BorderCol),
            _moreHover == MoreHitLogQr ? 1.6f : 1f);

        EnsureQrBitmap(ctx);
        float pad = 10f;
        float capH = 22f;
        float side = MathF.Min(card.MaxX - card.MinX - pad * 2f,
                               card.MaxY - card.MinY - pad * 2f - capH);
        side = MathF.Max(40f, side);
        float cx = (card.MinX + card.MaxX) * 0.5f;
        float x0 = cx - side * 0.5f, y0 = card.MinY + pad;
        if (_qrBmp != null)
            ctx.DrawBitmap(_qrBmp, new Vortice.RawRectF(x0, y0, x0 + side, y0 + side),
                           1f, Vortice.Direct2D1.InterpolationMode.HighQualityCubic, null, null);
        else
            _widgets.Text(ctx, "二维码缺失", new RectF { MinX = card.MinX, MinY = y0,
                                                        MaxX = card.MaxX, MaxY = y0 + side },
                          11f, Brush(ctx, new Color4(0.85f, 0.22f, 0.22f, 1f)));

        _widgets.Text(ctx, $"扫码加群 {ProductInfo.FeedbackQQGroup}",
            new RectF { MinX = card.MinX + 6f, MinY = y0 + side + 2f,
                        MaxX = card.MaxX - 6f, MaxY = y0 + side + 2f + capH },
            10.5f, Brush(ctx, new Color4(0.25f, 0.28f, 0.33f, 1f)));
    }

    // 二维码位图（2026-11-03）：只建一次；899×899 的 PNG 换成 GPU 位图约 3.2MB。
    private ID2D1Bitmap _qrBmp;
    private bool _qrBmpTried;

    private void EnsureQrBitmap(ID2D1DeviceContext ctx)
    {
        if (_qrBmp != null || _qrBmpTried) return;
        _qrBmpTried = true;
        string path = Path.Combine(AppContext.BaseDirectory, "assets", "qq-group-qr.png");
        if (!UiImageBytes.TryLoad(path, out int w, out int h, out byte[] bgra)) return;
        var props = new BitmapProperties1(
            new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            96f, 96f, BitmapOptions.None);
        var handle = GCHandle.Alloc(bgra, GCHandleType.Pinned);
        try
        {
            _qrBmp = ctx.CreateBitmap(new SizeI(w, h), handle.AddrOfPinnedObject(),
                                      (uint)(w * 4), props);
        }
        catch (Exception ex)
        {
            Console.WriteLine("二维码位图创建失败：" + ex.Message);
        }
        finally { handle.Free(); }
    }

    private void DrawMoreGroupHead(ID2D1DeviceContext ctx, RectF r, string label)
        => _widgets.Text(ctx, label, r, 12.5f, Brush(ctx, MutedCol), center: false);

    // ---- 设置子页绘制 --------------------------------------------------------

    private void DrawSettingsScrollbar(ID2D1DeviceContext ctx)
    {
        if (SettingsScrollMax() <= 0.5f) return;
        var bar = SettingsScrollbarRect();
        var track = new RoundedRectangle(new Vortice.RawRectF(bar.MinX + 1.5f, bar.MinY, bar.MaxX - 1.5f, bar.MaxY), 2f, 2f);
        ctx.FillRoundedRectangle(track, Brush(ctx, new Color4(BorderCol.R, BorderCol.G, BorderCol.B, 0.25f)));
        var thumb = SettingsScrollThumbRect();
        if (thumb.IsEmpty) return;
        var tr = new RoundedRectangle(new Vortice.RawRectF(thumb.MinX, thumb.MinY, thumb.MaxX, thumb.MaxY), 3f, 3f);
        ctx.FillRoundedRectangle(tr, Brush(ctx, new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.55f)));
    }

    private void DrawSettingsNav(ID2D1DeviceContext ctx)
    {
        var selBg = new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.08f);
        for (int i = 0; i < SettingsCatNames.Length; i++)
        {
            if (!IsSettingsCategoryVisible((SettingsCategory)i)) continue;
            var r = SettingsNavItemRect(i);
            bool active = (int)_settingsCat == i;
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f);
            if (active)
            {
                ctx.FillRoundedRectangle(rr, Brush(ctx, selBg));
                // 左侧强调竖条：比整块高饱和蓝更轻，和 WinUI NavigationView 一致。
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(
                        new Vortice.RawRectF(r.MinX + 2f, r.MinY + 8f, r.MinX + 5f, r.MaxY - 8f), 1.5f, 1.5f),
                    Brush(ctx, Tokens.Accent));
            }
            else if (_moreHover == MoreHitSettingsNav + i)
            {
                ctx.FillRoundedRectangle(rr, Brush(ctx, HoverCol));
            }
            _widgets.TextLeftMiddle(ctx, SettingsCatNames[i],
                new RectF
                {
                    MinX = r.MinX + SettingsNavTextInset, MinY = r.MinY,
                    MaxX = r.MaxX - 8f, MaxY = r.MaxY,
                },
                12.5f, Brush(ctx, active ? Tokens.Accent : InkCol));
        }
    }

    /// <summary>
    /// 自定义档里**核心格**（鼠标、更多）右上角的小锁：它们不能取消钉住，
    /// 不画锁的话点一下没反应会被当成 bug。锁用线条画，不依赖图标资源。
    /// </summary>
    private void DrawLockBadge(ID2D1DeviceContext ctx, RectF chip)
    {
        var c = new Color4(InkCol.R, InkCol.G, InkCol.B, 0.55f);
        float x = chip.MaxX - 15f, y = chip.MinY + 5f;
        // 先画锁梁（半圆），再用锁身盖住下半截。
        ctx.DrawEllipse(new Ellipse(new Vector2(x + 4.5f, y + 3.5f), 3.2f, 3.6f),
                        Brush(ctx, c), 1.2f);
        ctx.FillRoundedRectangle(
            new RoundedRectangle(new Vortice.RawRectF(x, y + 4f, x + 9f, y + 13f), 2f, 2f),
            Brush(ctx, c));
    }

    private void DrawMoreRow(ID2D1DeviceContext ctx, int i)
    {
        var r = MoreRowRect(i);
        if (r.IsEmpty) return;
        if (_moreHover == MoreHitRow + i)
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(
                    r.MinX + 6f, r.MinY + 2f, r.MaxX - 6f, r.MaxY - 2f), 7f, 7f),
                Brush(ctx, HoverCol));

        Color4 ink = Rows[i].Dangerous ? new Color4(0.85f, 0.22f, 0.22f, 1f) : InkCol;
        bool aiMissing = Rows[i].Kind == Row.AiApi && _host?.State.AiPluginInstalled != true;

        // 右侧的"值"（历史清理 / 界面大小）：**和标签同一行**、按实测宽度贴右。
        // ⚠ 画它必须 `center: false`——Widgets.Text 的居中参数是**两轴都居中**，
        //   值垂直也居中、而标签是顶部对齐，看起来就像"掉到第二行"
        //   （用户 2026-10-10 指出，顺手把"历史清理"的"永久"也归位）。
        string value = RowValueText(i);
        // 语言这一行做成“下拉框”的样子：值右边带 ▾，和常见设置页一致。
        float chevronW = Rows[i].Kind == Row.Language ? 14f : 0f;
        float valueW = value != null ? _widgets.Measure(value, 12.5f) : 0f;
        float padX = SettingsCardPadX;

        var label = new RectF
        {
            MinX = r.MinX + padX, MinY = r.MinY,
            MaxX = r.MaxX - (IsToggleRow(i) ? MoreSwitchW + padX + 8f
                             : value != null ? valueW + padX + 8f + chevronW : padX),
            MaxY = r.MaxY,
        };
        // 2026-10-02 第二批：行下那行 11px 小灰字（Hint）**不再画**——搬进悬停/长按提示；
        // 行上只留标签，整行一条线，清爽。Hint 仍是提示的文案来源（Rows 表那一份）。
        // **垂直居中**（TextLeftMiddle）：右侧开关是居中的，标签贴顶就会差半行
        //（用户 2026-10-10 报的"不在一条线上"）。
        _widgets.TextLeftMiddle(ctx, Rows[i].Label, label, 13f, Brush(ctx, ink));
        if (IsToggleRow(i)) DrawSwitch(ctx, MoreSwitchRect(i), IsOn(i));
        else if (value != null)
        {
            float right = r.MaxX - padX - chevronW;
            _widgets.TextLeftMiddle(ctx, value,
                          new RectF { MinX = right - valueW, MinY = r.MinY, MaxX = right, MaxY = r.MaxY },
                          12.5f, Brush(ctx, aiMissing ? MutedCol : InkCol));
            if (chevronW > 0f)
                _widgets.Text(ctx, "▾",
                              new RectF { MinX = right, MinY = r.MinY, MaxX = r.MaxX - padX, MaxY = r.MaxY },
                              10f, Brush(ctx, MutedCol), center: true);
        }
    }

    private string RowValueText(int i)
    {
        switch (Rows[i].Kind)
        {
            case Row.HistoryDays: return HistoryDaysName(_host.GetPref("historyDays"));
            case Row.UiSize: return UiScalePresets.Name(_host.UiScale);
            case Row.BarOnlyPpt: return BarIdleModeName(_host.State.BarIdleMode);
            case Row.Language: return Loc.DisplayName(PendingLangPref);
            case Row.TouchMode: return GestureRowValue(Row.TouchMode, _host?.State ?? default);
            case Row.ClearOnArrow: return _host.State.ArrowAction switch
            {
                ArrowActionMode.KeepInk => "保留墨迹（穿透）",
                ArrowActionMode.ClearInk => "清除墨迹",
                _ => "隐藏墨迹",
            };
            case Row.AiApi:
                return _host?.State.AiPluginInstalled == true ? "管理…" : "未安装插件";
            case Row.PressureCurve: return "调节…";
            default: return null;
        }
    }

    private static string BarIdleModeName(BarIdleMode mode) => mode switch
    {
        BarIdleMode.StowEdge => "收球贴边",
        BarIdleMode.PptOnlyTray => "隐藏到托盘",
        _ => "保持显示",
    };

    private void ActivateHub(int code)
    {
        switch (code)
        {
            case 0: CloseMore(); _host.Commands.OpenTimerCard(); break;
            case 1: CloseMore(); _host.Commands.OpenRollCard(); break;
            case 2: CloseMore(); _host.Commands.OpenRollOne(); break;
            case 3: CloseMore(); _host.Commands.SaveBoardAny(); break;    // 保存…（2026-10-16 合并入口）
            case 4: CloseMore(); _host.Commands.OpenBoardAny(); break;    // 打开…（2026-10-16 合并入口）
            case 5:
                CloseMore();
                if (_host.State.ReplayActive) _host.Commands.StopReplay();
                else _host.Commands.StartReplay();
                break;
            case 6:                                   // 关闭文档
                CloseMore();
                _host.Commands.CloseDocument();
                break;
            case 7:                                   // 最近文档（2026-11-16：原「历史板书」格）
                // 和其他 More 子页一样留在面板里换页：DPI、遮罩、命中、返回都沿用一套。
                // ⚠ 不要在这里弹系统对话框——"点开一个列表"才是这个入口的语义。
                SetMorePage(MorePage.Recent, push: true);
                _moreHover = MoreHitNone;
                _morePress = -1;
                _moreH.To(MoreRecentPageH(), Tokens.MoreOpenMs);
                Invalidate();
                break;
            case HelpTileCode:                        // 更新说明（原使用说明页位，2026-12-31 切换）
                // 和「设置」一样留在 More 面板里换页，不另开一层——DPI、遮罩、
                // 命中、居中都沿用 More，200% 缩放下不会再错位。
                SetMorePage(MorePage.Help, push: true);
                _moreHover = MoreHitNone;
                _morePress = -1;
                _helpScroll = 0f;
                _moreH.To(MoreHelpH(), Tokens.MoreOpenMs);
                Invalidate();
                break;
            case NoiseTileCode:                       // 课堂实时分贝仪
                CloseMore();
                _host?.Commands.ToggleNoiseMeter();
                break;
            case PluginsTileCode:                     // 组件状态（10.5.3 起只读；本地重扫由页面进入时做）
                SetMorePage(MorePage.Plugins, push: true);
                _moreHover = MoreHitNone;
                _morePress = -1;
                _moreH.To(MoreTargetH(), Tokens.MoreOpenMs);
                Invalidate();
                break;
            case DocCamTileCode:                      // 视频展台（内嵌模式，毫秒级直开）
                CloseMore();
                _host?.Commands.OpenDocCam();
                break;
        }
        Invalidate();
    }

    private void ActivateLog(int hit)
    {
        var st = _host?.State;
        if (st == null) return;

        if (hit == MoreHitLogOlder)
        {
            _logIncludeOlder = !_logIncludeOlder;
            Invalidate();
            return;
        }

        if (hit == MoreHitLogNote)
        {
            if (_host.State.LogNoteEditing)
            {
                _host.Commands.EndLogNoteEdit(true);
                return;
            }
            var r = LogNoteRect();
            _hubHint = "";
            _host.Commands.BeginLogNoteEdit(r.MinX, r.MinY, r.MaxX - r.MinX, r.MaxY - r.MinY);
            return;
        }

        if (_host.State.LogNoteEditing) _host.Commands.EndLogNoteEdit(true);
        string note = _host.State.LogNote ?? "";

        if (hit == MoreHitLogUpload)
        {
            _hubHint = "";
            _host.Commands.UploadLogs(note, _logIncludeOlder);
            Invalidate();
        }
        else if (hit == MoreHitLogExport)
        {
            _hubHint = "";
            _host.Commands.ExportLogs(note, _logIncludeOlder);
            Invalidate();
        }
        else if (hit == MoreHitLogGroup)
        {
            // 2026-11-03：点一下复制群号——触摸屏不用手抄。
            _host.Commands.CopyText(ProductInfo.FeedbackQQGroup);
            _hubHint = $"群号已复制：{ProductInfo.FeedbackQQGroup}";
            Invalidate();
        }
        else if (hit == MoreHitLogGroupUrl)
        {
            // 加群短链：手机点开能直接唤起 QQ；大屏上复制到微信 / 手机更实际。
            _host.Commands.CopyText(ProductInfo.FeedbackQQUrl);
            _hubHint = "加群链接已复制，粘到 QQ / 微信里就能打开";
            Invalidate();
        }
        else if (hit == MoreHitLogQr)
        {
            // 整屏二维码：学生用手机扫，老师不用打字。
            _hubHint = "";
            CloseMore();
            _host.Commands.ShowFeedbackQr();
        }
    }

    private void ActivateBottom(int i)
    {
        switch (i)
        {
            case 0: SetMorePage(MorePage.Settings, push: true); _settingsCat = SettingsCategory.Toolbar;
                _toolbarUi.SubTab = 0;
                _settingsScroll = 0f;
                _settingsScrollDrag = false;
                StopSettingsFling();
                SyncPageBarPreview();
                _moreHover = MoreHitNone;
                _moreH.To(MoreSettingsH(), Tokens.MoreOpenMs);
                Invalidate(); break;
            // 「日志」（2026-11-02）：先打开「日志与反馈」页，让用户可选填一句问题；
            // 空着也能直接上传，上传/导出都在这一页完成，状态行就在下面。
            case 1:
                SetMorePage(MorePage.Log, push: true);
                _moreHover = MoreHitNone;
                _morePress = -1;
                _hubHint = "";
                _moreH.To(MoreLogH(), Tokens.MoreOpenMs);
                Invalidate();
                break;
            case 2:
                var stage = _host.State.UpdateStage;
                if (stage == UpdateStage.Available) _host.Commands.ApplyUpdate();
                else if (stage != UpdateStage.Downloading && stage != UpdateStage.Ready)
                    _host.Commands.CheckUpdate();
                Invalidate();
                break;
            case 3: _host.Commands.Restart(); break;   // 像电脑重启：不写会话暂存，板书不接回来（引擎语义见 RestartFromUi）
            case 4: _host.Commands.Quit(); break;
        }
    }


    // ---- 贴边隐藏 -----------------------------------------------------------

    /// <summary>整块（主条 ＋ 上带 ＋ 尾部独立按钮）**未平移**的矩形。</summary>
    private RectF UnionRect()
    {
        var panel = PanelRect();
        return TailShown ? Union(panel, TailRect()) : panel;
    }

    private static RectF Union(in RectF a, in RectF b) => new()
    {
        MinX = Math.Min(a.MinX, b.MinX), MinY = Math.Min(a.MinY, b.MinY),
        MaxX = Math.Max(a.MaxX, b.MaxX), MaxY = Math.Max(a.MaxY, b.MaxY),
    };

    /// <summary>
    /// 贴边隐藏的位移：**只有"贴底"才藏**（用户 2026-09-30 定，两轮收紧后的现行口径）。
    ///
    /// 现行规则（2026-09-30 下午）：**面板底边离屏幕底边 ≤ `DockHideDistance`(10)** 才藏；
    /// 其他边（左右、上）一律不藏；连**工作区底（任务栏上沿）也不算**——
    /// 默认位置离屏幕底 52（任务栏 48 + 离任务栏 4），不触发；要藏就得把它拖到屏幕最底下。
    ///
    /// 沿革：最早四条边都判（收起态四边藏、展开态上下藏）→ 上午改成"只认底边、离工作区底 ≤40"
    /// → 下午用户点名"改成到屏幕底边 ≤10，其他不变"。
    ///
    /// 位移量照样按**屏幕**底边算：覆盖层是全屏置顶的，不推出屏幕就藏不掉
    ///（露头必须落在屏幕最底那 8 像素上，这也是用户要的"保持现状"）。
    ///
    /// 收不收由 `_peek` 那个状态机管（见 <see cref="UpdatePeek"/>）；这里只回答
    /// "该不该移动、往哪移"。
    /// </summary>
    /// <summary>这一帧的贴边位移（单帧快照；没有快照时现算一次，供 Layout/自检用）。</summary>
    private Vector2 Shift() => _frameShiftValid ? _frameShift : ComputeShift();

    private Vector2 ComputeShift()
    {
        if (BandSuppressed) return Vector2.Zero;
        // 面板开着（或开合动画中）一律不平移：模态面板必须纹丝不动，
        // 而且它此刻占的就是整块屏幕——跟着贴边位移会立刻被夹回，看着会跳。
        // 全屏模态（更多 / 使用说明页）不做贴边隐藏的平移：命中矩形和绘制都按屏幕坐标算。
        if (_moreOpen || _more.Running) return Vector2.Zero;
        if (!EffectiveAutoHide) return Vector2.Zero;
        float t = 1f - _peek.Value;
        if (t <= 0.001f) return Vector2.Zero;

        var edge = ResolveDockEdge();
        if (edge == DockEdge.None) return Vector2.Zero; // 不够近：不藏

        var u = UnionRect();
        float w = u.MaxX - u.MinX, h = u.MaxY - u.MinY;
        // 位移量按**屏幕**边缘算（见上面那段论证）。
        switch (edge)
        {
            case DockEdge.Bottom:
            {
                float sb = _screen.MaxY - u.MaxY;
                return new Vector2(0f, (h - Tokens.DockPeek + sb) * t);
            }
            case DockEdge.Top:
            {
                float st = u.MinY - _screen.MinY;
                return new Vector2(0f, -(h - Tokens.DockPeek + st) * t);
            }
            case DockEdge.Left:
            {
                float sl = u.MinX - _screen.MinX;
                return new Vector2(-(w - Tokens.DockPeek + sl) * t, 0f);
            }
            case DockEdge.Right:
            {
                float sr = _screen.MaxX - u.MaxX;
                return new Vector2((w - Tokens.DockPeek + sr) * t, 0f);
            }
        }
        return Vector2.Zero;
    }

    /// <summary>
    /// 每帧更新"该不该收起来"。写得像个小状态机，因为规则就三条：
    /// 写字中不许动、指针在里面/正按着/「更多」面板开着不许收、刚离开要等一会儿（防误触）。
    /// </summary>
    /// <summary>
    /// 贴边隐藏："真的在等收合"才继续要帧。
    ///
    /// ⚠ **为什么不能直接用 `! _hoverInside && _peek.Value > 0`**（2026-10-07 修）：
    /// 那条在"**面板根本不会收**"的时候也成立，于是**永远要帧**——
    /// 最典型的一种：开了贴边隐藏但指针**还没碰过面板**（`_peekArmed == false`，
    /// 见 `UpdatePeek` 开头，此时面板按设计保持全开、`_peek.Value == 1`）。
    /// 实测后果：**待机 45.5 fps 持续渲染、单核 4~5%，永不停止**——
    /// 关掉这个开关或删掉设置就是 0 fps。笔记本上就是一直耗电、一直发热。
    ///
    /// 现在只有"armed 之后、且当前不处于 keepOpen、且没在写字"才算"在等收合"：
    /// 三种情况都会收敛到 0 —— 收（`_peek.Value → 0`）、或 keepOpen（`_peekPendingCollapse`
    /// 立刻变假）、或没 arm（同样为假）。
    /// </summary>
    private bool _peekPendingCollapse;

    private void UpdatePeek()
    {
        if (!EffectiveAutoHide)
        {
            _peekIgnoreHoverUntilMs = 0;
            if (!(_peek.Running && _peek.Target >= 0.99f)) _peek.To(1f, 0);
            _peekPendingCollapse = false;
            return;
        }
        if (_autoStowPendingPeek)
        {
            _peekPendingCollapse = false;
            if (_expand.Running)
            {
                _peek.To(1f, 0);
                return;
            }
            _autoStowPendingPeek = false;
            _leftAtMs = double.NegativeInfinity;
            _peek.To(0f, Tokens.SnapMs);
            return;
        }
        // 主栏未靠近屏幕边缘时不会贴边位移：保持完整展开，不跑 700ms 隐藏倒计时，
        // 避免主栏原地不动却把独立退出尾按钮藏掉。
        if (!DockNearAnyEdge)
        {
            if (!(_peek.Running && _peek.Target >= 0.99f)) _peek.To(1f, 0);
            _peekPendingCollapse = false;
            return;
        }

        // **启动之后先不藏**（用户 2026-09-17："在贴边隐藏的情况下，刚启动软件的时候不要隐藏"）。
        //
        // 理由很实在：`_leftAtMs` 初值是负无穷，所以第一帧就满足"离开够久了"——
        // 一开机面板立刻收成屏幕底边那条 8 像素的露头（而且露头正好压在任务栏上），
        // 老师根本找不到它。现在改成：**先露着**，等指针碰过面板一次（`_peekArmed`）
        // 才允许"离开就收"——那时候他已经知道东西在哪儿了。
        if (!_peekArmed) { _peek.To(1f, 0); _peekPendingCollapse = false; return; }

        // **色板打开期间锁住贴边隐藏**（用户 2026-10-28："打开色板的时候如果主条贴边
        // 隐藏了，也会色板原地残留残影"）。色板是挂在工具带上的模态 popover：
        // 指针会移到卡片里（那里不在工具带的 hover 判定区），不锁的话 700ms 后整条
        // 面板带着色板一起下沉——画在新位置、脏区还按旧位置算，就在原地留下半张色板。
        // 这里**原地冻结**：Shift() 在色板打开期间保持这一刻的值，既不继续收，
        // 也不弹回全展开——工具条和色板的位置一动不动。
        if (_penPickerOpen)
        {
            _peek.Jump(_peek.Value);
            _peekPendingCollapse = false;
            _leftAtMs = _host.NowMs;
            return;
        }

        // **写字中：什么都不做**（原样返回），不是"强制展开"。
        //
        // 这条规则的本意一直是"写字的时候不许收"——老师写到屏幕边上，工具条不能自己缩回去。
        // 但它原来和下面 `keepOpen` 用的是同一句 `_peek.To(1f)`，于是"不许收"变成了"必须展开"：
        // **藏好的露头一落笔就被拽出来**（用户 2026-09-18 报的"贴边隐藏以后我一写它就取消贴边了"）。
        // 现在单独拎出来**原样返回**：本来只剩露头就继续露头，本来就开着就继续开着。
        if (_host.IsDrawingNow)
        {
            // 写字这段时间不算"离开"，写完还要等满 700 毫秒才允许收（防误触那条规则照旧）。
            _leftAtMs = _host.NowMs;
            _peekPendingCollapse = false;
            return;
        }

        bool keepOpen = _hoverInside || _press != -1 || _sliderDragging || _moreOpen
                        || _host.NowMs < _peekHoldUntilMs
                        || (HasUnpinnedOpenCard && !CardsHidden) || _textFontMenuOpen;
        _peekPendingCollapse = !keepOpen && _peek.Value > 0f;   // 只有这一档才需要继续要帧
        if (keepOpen)
        {
            _leftAtMs = _host.NowMs;
            _peek.To(1f, Tokens.SnapMs);
            return;
        }
        if (_host.NowMs - _leftAtMs < 700) return;               // 刚离开：再等等（防误触）
        _peek.To(0f, Tokens.SnapMs);
    }

    /// <summary>
    /// 贴边隐藏的"指针还在面板上吗"判定（**防抖迟滞**，2026-10-05 修"贴边翻页时闪跳"）：
    ///
    ///   · 完全收起时：只认露头那一条（指针扫过"面板本来的位置"不会凭空召唤它）；
    ///   · 展开/收起/动画期间：判定区取 **目标展开后的完整面板 ∪ 当前可见范围**。
    ///
    /// 为什么不能用"当前动画中的矩形"（原来就是）：面板一边长、判定区一边跟着跑，
    /// 指针会被"甩出"判定区 → 收起 → 露头又回到指针下面 → 再展开……一帧一帧地跳。
    /// 这和 Windows 任务栏自动隐藏的迟滞是同一个道理：**展开后的地盘先算进来**，
    /// 隐藏再慢一步（见 Tokens.RailHideDelayMs 与本类的 700ms 防误触）。
    /// </summary>
    private bool HoverInsideForPeek(float x, float y)
    {
        if (_peek.Value > 0.01f)
        {
            var full = UnionRect();
            // `UnionRect` 是**局部坐标**，指针事件是**屏幕坐标**：贴边下沉时两者差一个
            // Shift。以前这里没加，半收起状态下判定区整体偏上，指针明明在面板上
            // 也会被判成"离开"。
            var sh = Shift();
            full = new RectF
            {
                MinX = full.MinX + sh.X, MinY = full.MinY + sh.Y,
                MaxX = full.MaxX + sh.X, MaxY = full.MaxY + sh.Y,
            };
            float pad = Tokens.RailHoverPad;
            if (x >= full.MinX - pad && x <= full.MaxX + pad
                && y >= full.MinY - pad && y <= full.MaxY + pad) return true;
        }
        // 未锁定属性卡开着时：鼠标移进卡片调色不算离开面板，避免触发贴边收起的倒计时。
        if (CardAnyOpen && !CardsHidden)
        {
            int savedCtx = _cardCtx;
            foreach (var s in _cards.Values)
            {
                if (!s.Open || s.Pinned) continue;
                _cardCtx = s.Cell;
                if (CardRect().Contains(x, y)) { _cardCtx = savedCtx; return true; }
            }
            _cardCtx = savedCtx;
        }
        return QueryBounds().Contains(x, y);
    }

    // ---- 输入 ---------------------------------------------------------------

    /// <summary>Esc：语言下拉 → 更多 → 色板，从最上面那层往下关。</summary>
    public bool HandleEscape()
    {
        if (_langMenuOpen) { CloseLangMenu(); return true; }
        if (_moreOpen)
        {
            if (_morePage == MorePage.Api) { GoBackMorePage(); return true; }
            CloseMore();
            return true;
        }
        if (_penPickerOpen) { ClosePenColorPicker(); return true; }
        return false;
    }

    public bool PointerDown(in UiPointerEvent e)
    {
        if (BandSuppressed && !_moreOpen) return false;
        if (IsDocCamMode && !_moreOpen && !_more.Running) return false;
        var p = Local(e);
        _settingsFocusVisible = false;        // 鼠标/触摸一按，键盘焦点环先让位（保留 FocusedId）
        _pressId = e.PointerId;                // 这一按是谁按的（长按期间挡别的指针）
        _press = -1;
        _dragging = false;
        _penPickerDismissUp = false;           // 新按下：上一次"关色板"的收尾不再延续
        HideTip();                         // 按下 = 新动作开始，提示先收
        CancelTipHold();                   // 上一次的长按候选也作废（新按下重新计时）
        // **"按下了"不等于"按在面板上"**。引擎会把**每一次**按下都转给界面
        // （界面有权决定吃不吃），所以这里必须自己判一次位置。
        // 无条件置 true 的后果（用户 2026-09-18 报的"贴边隐藏以后我一写它就取消贴边了"）：
        // 在画布上落笔 → 这里置 true、随后返回 false（这一笔归画布）→ 但 true 留了下来，
        // 而**写字期间引擎不转发 PointerMove**（那一笔已经归画布了），没人去把它改回来 →
        // `UpdatePeek` 一直以为"指针还在面板上" → 把藏好的露头重新拽出来。
        _hoverInside = HoverInsideForPeek(e.X, e.Y);
        _peekArmed = true;                 // 碰过了 → 之后允许"离开就收"
        _peekIgnoreHoverUntilMs = 0; // 用户又主动碰它了：恢复正常悬停判定
        _leftAtMs = _host.NowMs;
        _pressPos = p;
        _pressScreenPos = new Vector2(e.X, e.Y);
        // 隐藏露头态纯唤出拦截：条还没滑出来时，按在把手上的这一下只负责把它叫出来，
        // 不触发里面的格/按钮，也不记 _press 进入拖动判定（否则动画位移会误判成拖动）。
        if (!_moreOpen && DockHideEngaged && _peek.Value < 0.95f && _hoverInside)
        {
            _peekArmed = true;
            _peekIgnoreHoverUntilMs = 0;
            _leftAtMs = _host.NowMs;
            _peekHoldUntilMs = _host.NowMs + (e.FromTouch || e.FromPen ? 3000 : 1200);
            _peek.To(1f, Tokens.SnapMs);
            Invalidate();
            return true;
        }
        // 快捷圆盘：折叠态点小圆钮展开；展开态点格执行/点外关闭并吃掉这一下（不落墨）。
        if (QuickDiscPointerDown(p.X, p.Y)) return true;
        // 取色板先判：卡片开着时，取色板是从卡片里长出来的浮层，压在卡片上方。
        // 点它的那一下不能被当成"点卡片外面"（否则一碰取色板卡片就关了）。
        // 点取色板外：只关取色板并把这一下**还给底层**（卡片 / 主条 / 画布），
        // 否则"打开调色板后直接落笔"的第一笔会被当成关闭点击吃掉（用户 2026-12-21 报）。
        if (_penPickerOpen)
            return PenPickerPointerDown(p.X, p.Y);
        // 属性卡片（2026-12-09）：浮层，压在画布和主条上方。
        // 点卡片外会被"关掉但不吞这一下"（见 CardPointerDown），所以老师点画布照样能画。
        if (CardPointerDown(p.X, p.Y, e.FromTouch || e.FromPen)) return true;
        if (_textFontMenuOpen)
        {
            int fi = HitTextFontCell(p.X, p.Y);
            if (fi >= 0)
            {
                _host.Commands.SetTextFont(TextFontSizes[fi]);
                CloseTextFontMenu();
                return true;
            }
            // 菜单内部的空白/标题：吃掉并关闭（旧行为）。
            if (TextFontMenuRect().Contains(p.X, p.Y))
            {
                CloseTextFontMenu();
                return true;
            }
            // 点菜单外：关闭但不吞这一下；若点的正是"字号按钮"本身则吃掉，
            // 免得下面的按钮分支又用"已经关掉了"的状态把它重新打开。
            bool onSizeBtn = BandOpen() && BandHasTextSize
                             && TextSizeButtonRect().Contains(p.X, p.Y);
            CloseTextFontMenu();
            return onSizeBtn;
        }
        // 拖动记的是**左上角**（和 RawAnchor 同一套语义：锚"带子的左端"）
        _dragStartAnchor = Anchor();

        // **按下也算"焦点在面板上"**：手写笔和触摸没有悬停那一段，
        // 只在 PointerMove 里更新 _railHover 的话，老师用笔点面板时设置条根本不会张开
        // （鼠标能张开、笔不能——这类"只在一种设备上坏"的 bug 最难查）。
        _railHover = !_host.State.PassThrough && BandVisible() && RailHoverZone().Contains(p.X, p.Y);
        _railHoverStamp = _host.NowMs;    // 位置更新打时间戳（写字后"离开一次"的判据用）
        bool touchLike = e.FromTouch || e.FromPen;   // 手指/笔接触（鼠标不参与长按）

        // 贴边隐藏的**触屏节奏**（2026-10-05）：手指/笔把面板按出来后，给一段"够得着"的
        // 停留时间（松手后别 0.7s 就收——手指还得再点一下工具；2500ms 是"看一眼点得中"的量级）。
        // 顺手把**设置条**也带出来：触摸没有悬停，点工具格 = 想看这个工具的设置条。
        if (touchLike && _hoverInside)
        {
            _peekHoldUntilMs = _host.NowMs + 2500;
            _railTouchHoldUntilMs = _host.NowMs + 2500;
        }

        // 「更多」面板：全屏模态，先于一切其它命中（它盖住整块屏幕）。
        // 点面板外 = 关闭，而且这一下**不落墨**（消费掉；这也是自检要钉的一条）。
        if (_moreOpen)
        {
            var bar = p;                       // 批注栏自己的单位（按住它拖位置时用）
            var pe = ToPanel(e);
            _pressPos = p = new Vector2(pe.X, pe.Y);
            // 录入快捷键时点面板别处：先退出录入态（点另一个胶囊会重新进入）。
            if (_morePage == MorePage.Settings && _hotkeyRecordIndex >= 0)
                CancelHotkeyRecording();
            // 语言下拉先吃：选项按下只记候选，抬起还在同一项才选中；
            // 点下拉外面 = 只收起（不顺手执行下面那一行）。
            if (_langMenuOpen)
            {
                int lh = LangMenuHit(p.X, p.Y);
                if ((lh >= MoreHitLangItem && lh < MoreHitLangItem + LangMenuCount)
                    || lh == MoreHitLangApply)
                {
                    _langMenuPress = lh;
                    _langMenuPressPos = p;
                    _langMenuScrollAtPress = _langMenuScroll;
                    _langMenuDragged = false;
                    Invalidate();
                    return true;
                }
                if (lh == MoreHitInside) return true;
                CloseLangMenu();
                return true;
            }
            if (SettingsTouchDown(pe, p)) return true;

            // **关闭判定加固**（2026-12-05 用户报"点叉号和空白关不掉、移鼠标才关"）。
            //
            // 原来只靠 `MoreHitAt()` 的返回值判断，而它内部是
            // `if (!MoreRect().Contains(x, y)) return MoreHitNone;` —— 一层间接。
            // 一旦 MoreRect() 在开合动画中取到一个"正在变化的高度"，或者输入坐标
            // 与面板坐标有半像素偏差，就会落进 `return true; // 面板里的空白：吃掉，但不关`
            // 那条分支，表现正是"点了没反应，动一下鼠标才关掉"。
            //
            // 这里改成**先直接判几何**，再谈具体命中：
            //   · 点在关闭叉号上 → 关
            //   · 点在面板矩形外 → 关（并且吃掉这一下，不落墨）
            // 两条都不依赖 MoreHitAt 的返回值，任何输入设备（鼠标/触摸/笔）行为一致。
            if (MoreCloseRect().Contains(p.X, p.Y)) { CloseMore(); return true; }
            if (!MoreRect().Contains(p.X, p.Y))
            {
                if (_morePage == MorePage.Settings)
                {
                    if (BarGripPress(e)) return true;
                    if (BarRect().Contains(bar.X, bar.Y))
                    {
                        _settingsBarDrag = true;
                        _dragStart = bar;
                        _dragOrigin = Anchor();
                        _dragMoved = false;
                        return true;
                    }
                    return false;
                }
                CloseMore();
                return true;
            }

            int hit = MoreHitAt(p.X, p.Y);
            if (hit == MoreHitClose || (hit == MoreHitNone && _morePage != MorePage.Settings))
            {
                CloseMore();
                return true;
            }
            if (hit == MoreHitBack)
            {
                if (_host?.State.LogNoteEditing == true) _host.Commands.EndLogNoteEdit(true);
                GoBackMorePage();
                _moreHover = MoreHitNone;
                Invalidate();
                return true;
            }
            if (_morePage == MorePage.Pressure)
            {
                PressurePointerDown(hit, p.X, p.Y);
                return true;
            }
            if (_morePage == MorePage.Api)
            {
                ApiPointerDown(hit, p.X, p.Y);
                return true;
            }
            if (_morePage == MorePage.Plugins && _pageHost?.Current is PluginsPage pluginsDown)
            {
                pluginsDown.PointerDown(pe);
                return true;
            }
            if (hit >= MoreHitSettingsNav && hit < MoreHitSettingsNav + SettingsCatNames.Length)
            {
                var cat = (SettingsCategory)(hit - MoreHitSettingsNav);
                _moreHover = hit;
                ScrollSettingsToCategory(cat);
                _moreH.To(MoreSettingsH(), Tokens.MoreOpenMs);
                return true;
            }
            if (hit == MoreHitSettingsScroll)
            {
                _settingsScrollDrag = true;
                DragSettingsScrollbar(p.Y);
                return true;
            }
            if (hit == MoreHitResetOrder)
            {
                _morePress = hit;
                return true;
            }
            if (IsGestureWheelResetHit(hit))
            {
                _morePress = hit;
                Invalidate();
                return true;
            }
            if (_morePage == MorePage.Settings && IsToolbarSettingsHit(hit))
            {
                _morePress = hit;
                Invalidate();
                return true;
            }
            if (_morePage == MorePage.Settings && IsHotkeySettingsHit(hit))
            {
                _morePress = hit;
                Invalidate();
                return true;
            }
            if (_morePage == MorePage.Log
                && hit >= MoreHitLogNote && hit <= MoreHitLogQr)
            {
                ActivateLog(hit);
                return true;
            }
            if (hit >= MoreHitProfile && hit < MoreHitProfile + 3)
            { SetProfile((Profile)(hit - MoreHitProfile)); return true; }
            // 区间必须**按表的长度收口**：宫格 30+1..30+12、行 60+0..60+8、启动器格子 140+0..140+5。
            // 写宽了就会串段——历史上宫格写成 +32 吃过行的 60/61（TogglePin 越界抛异常，自检当场红）。
            // 分组区芯片（主栏 / 二级栏 / 未显示同一套命中）：按下记录候选；
            // 锁定项（箭头、更多）点按无效；主栏可拖排序，其余整格单击循环移区。
            if (hit >= MoreHitChip && hit <= MoreHitChip + ToolbarSettingsLayout.TotalChipSlotCount - 1)
            {
                int cell = hit - MoreHitChip;
                if (cell <= 0 || cell >= ToolbarSettingsLayout.TotalChipSlotCount
                    || ToolbarSettingsLayout.IsLockedCell(cell)) return true;
                _order.PressCell = cell;
                _order.PressId = e.PointerId;
                _order.PressPos = p;
                _order.Pointer = p;
                _order.Dragging = false;
                _order.Moved = false;
                _order.Drop = -1;
                Invalidate();
                return true;
            }
            // 行/格子按下时**存原始命中码**，抬起时比对同一个码（同一套手感）。
            // 触摸/笔按住不动 = 长按候选（到点出提示、松手不执行）；鼠标照旧。
            bool pressRow = false;
            if (hit >= MoreHitRow && hit <= MoreHitRow + Rows.Length - 1)
            { _morePress = hit; pressRow = true; }
            if (hit >= MoreHitTile && hit < MoreHitBottom)
            { _morePress = hit; pressRow = true; }
            if (hit >= MoreHitRecentPageRow && hit <= MoreHitRecentPageRow + RecentPageMax * RecentPageGroups - 1)
            { _morePress = hit; pressRow = true; }
            if (hit >= MoreHitBottom && hit <= MoreHitBottom + MoreBottomTiles.Length - 1)
            { _morePress = hit; pressRow = true; }
            if (pressRow)
            {
                if (touchLike && TipContent(1000 + hit).Title != null) ArmTipHold(1000 + hit);
                Invalidate();
                return true;
            }
            return true;                    // 面板里的空白：吃掉，但不关
        }

        // 副栏（P2.4b）：打开时优先吃掉副栏矩形里的按下；工具/命令点击后自动收起。
        if (SecondaryPointerDown(p.X, p.Y)) return true;

        if (_expand.Value < 0.5f)
        {
            if (!BallRect().Contains(p.X, p.Y)) return false;
            _press = -2;                    // 球
            return true;
        }

        // ---- 触摸/笔长按（2026-10-02 第二轮）----
        //
        // 鼠标**不走这里**（鼠标按住 = 拖动/划滑条，语义一个字不变）。这一块只服务
        // "按下即生效、必须改成'按住候选、抬起生效'才能长按"的几个：虚实线格、
        // 图形段的 22 格。别的元素各自有安排：
        //   · 工具格本来就在抬起时执行（见 PointerUp），在下面 idx 分支武装；
        //   · 清屏 = 主条垃圾桶单击（不长按）、滑条 = 拖动、PPT 页码格 = 长按菜单 → **排除**；
        //   · 色片 / 文字段没有提示（收窄清单）→ 不武装，按下即生效照旧。
        if (touchLike && BandOpen())
        {
            int holdTarget = -1;
            if (HitDashToggle(p.X, p.Y)) holdTarget = 500;
            else if (_bandCell == ShapeCell)
            {
                int sg = HitSegment(p.X, p.Y);
                if (sg >= 0) holdTarget = 200 + sg;
            }
            if (holdTarget >= 0 && TipContent(holdTarget).Title != null)
            {
                ArmTipHold(holdTarget);
                return true;      // 抬起才执行；中途长按出提示则这次不执行
            }
        }

        // **滑条要排在工具格前面**：它在面板最下沿，和工具格的矩形是重叠的。
        // 排在后面的话，按最下沿那一条会被当成"点了某个工具"（假面板里 groove 也是先判的）。
        // 动作按钮（清空/全选/复制/粘贴）排在最前面：它贴在上带最外沿，和谁都挨着。
        int actIdx = BandOpen() ? ActionHitAt(p.X, p.Y) : -1;
        if (actIdx >= 0)
        {
            HandleBandAction(actIdx);
            Invalidate();
            return true;
        }

        if (BandOpen() && BandHasTextSize)
        {
            if (TextSizeButtonRect().Contains(p.X, p.Y))
            {
                if (_textFontMenuOpen) CloseTextFontMenu();
                else OpenTextFontMenu();
                Invalidate();
                return true;
            }
        }
        if (BandOpen() && BandHasWidthButton && HitWidthButton(p.X, p.Y))
        {
            CycleWidthGrade();
            return true;
        }
        if (BandOpen() && BandHasSlider && Widgets.SliderHit(SliderRect()).Contains(p.X, p.Y))
        {
            _sliderDragging = true;
            DragSlider(p.X);       // 按下即跳到该位置（引擎吸附到最近一档），可接着拖
            return true;
        }

        int idx = HitCell(p.X, p.Y);
        if (idx >= 0)
        {
            _press = idx;
            // 工具格：抬起执行；触摸/笔按住不动 = 长按候选（鼠标不武装）
            if (touchLike && TipContent(idx).Title != null) ArmTipHold(idx);
            return true;
        }

        // 主条外面的「结束放映」独立尾按钮：不参与拖动，抬起执行。
        if (TailShown && TailRect().Contains(p.X, p.Y))
        {
            _press = -4;
            return true;
        }

        // 主条上的空白（格间缝、两端内边距）也允许拖动整条：
        // 16 格之后整条中心不一定落在组间缝里，从中心按下拖不走会被当成"面板坏了"。
        if (BarRect().Contains(p.X, p.Y))
        {
            _press = -3;
            return true;
        }

        // 上带：色片 / 分段（滑条已经在上面判过了）
        if (BandOpen())
        {
            // 虚实线那一格：**按下即生效**（和色片同一个手感——点一下就该看见结果，
            // 不用等抬手；抬手那一下还要给"拖动面板"让路）。
            if (HitDashToggle(p.X, p.Y)) { CycleDash(); return true; }
            int sw = HitSwatch(p.X, p.Y);
            if (sw >= 0) { ActivateSwatch(sw); return true; }
            int sg = HitSegment(p.X, p.Y);
            if (sg >= 0) { ActivateSegment(sg); return true; }
        }

        // 收起的色线：**点一下就张开**（2026-10-09 方案 A①，见 调研-色带-全盘复查与优化.md）。
        // 明确动作立即响应——跳过悬停延迟、写字余温、"离开一次"这三道门槛；
        // 悬停那条路保持"慢一步"的沉稳（240ms + 余温，一个字不动）。
        // 穿透里除外（口径同 UpdateRail：收起；普通工具没有上带）。
        // ⚠ 命中用**当前上带的矩形**（普通工具零高，只有图形格 34），不能用 RailZone
        //    （那是"张开后全高"，图形格能到 ~110px——会把面板正上方画布上的落笔也吃掉）。
        if (!BandOpen() && !_host.State.PassThrough && BandVisible())
        {
            var bandNow = BandRect();
            var bandHit = new RectF
            {
                MinX = bandNow.MinX, MinY = bandNow.MinY - Tokens.RailHoverPad,
                MaxX = bandNow.MaxX, MaxY = bandNow.MaxY + Tokens.RailHoverPad,
            };
            if (bandHit.Contains(p.X, p.Y) && !UsesCard(_bandCell))
            {
                // 普通工具的底边细线只是装饰，不再当开关；只有图形那一格还靠这条窄带开旧上带。
                _railRequireLeave = false;
                _railEnterAtMs = double.NegativeInfinity;
                _rail.To(1f, Tokens.RailMs);
                return true;
            }
        }

        return false;                       // 带子/上带里的空白（两端内边距）：不吃，引擎按"地盘"吞掉
    }

    /// <summary>屏幕坐标 → "没有平移过的"布局坐标（贴边隐藏会整体平移一次）。</summary>
    /// <summary>
    /// 批注栏单位 → 面板单位：两者一个跟批注栏自己的大小、一个跟「整体大小」（2027-01-01 起各管各的）。
    /// 没单独调过批注栏大小时就是 1，走的还是原来那套数。
    /// </summary>
    private float PanelK
    {
        get
        {
            float bar = _host?.State.Bars.Main.Scale ?? 0f, overall = _host?.UiScale ?? 0f;
            return bar > 0f && overall > 0f ? overall / bar : 1f;
        }
    }

    // ---- 设置页里摆批注栏：角上圆点 / 滚轮改大小（按住条身挪位置见 `_settingsBarDrag`）----

    private readonly BarGrip _barGrip = new();

    /// <summary>设置页正停在「工具栏 → 浮动条布局」子页签、批注栏也开着：画边框和圆点，滚轮归条。</summary>
    private bool EditingBars => _moreOpen && _morePage == MorePage.Settings && BarsSectionShown()
                                && !BandSuppressed && !IsDocCamMode;

    private static RectF Times(in RectF r, float k)
        => new() { MinX = r.MinX * k, MinY = r.MinY * k, MaxX = r.MaxX * k, MaxY = r.MaxY * k };

    private bool BarGripPress(in UiPointerEvent e)
    {
        if (!EditingBars) return false;
        // 手柄要跟着手指走，而手指拖的时候条自己的单位一直在变：一律换成 DPI 逻辑像素来算
        var bar = Times(BarRect(), BarScale);
        var at = BarGrip.HandleAt(bar, Times(_screen, BarScale));
        if (Vector2.Distance(new Vector2(e.X, e.Y) * BarScale, at) > BarGrip.HitR) return false;
        _barGrip.BeginResize(BarKind.Main, false, bar, at, BarScale);
        return true;
    }

    /// <summary>批注栏改大小。贴边的那边还贴着、居中的还居中；没定过位置的照旧走默认位置。</summary>
    private void ScaleBar(float scale, bool byGrip = false)
    {
        float k = BarScale, cap = BarScaleCap();
        scale = BarSetup.SnapScale(scale > k ? MathF.Min(scale, MathF.Max(k, cap)) : scale);
        if (_host == null || !(k > 0f) || MathF.Abs(scale - k) < 0.001f) return;
        var bar = BarRect();
        // 按老师放的地方算，不按眼下画的地方：结束放映的尾按钮会把条临时往左挤一点，
        // 拿挤过的位置去存，放大再缩回来就回不到原处了。
        var old = Times(bar, k);
        if (!byGrip)
        {
            var push = (RawAnchor() - Anchor()) * k;
            old = new RectF { MinX = old.MinX + push.X, MinY = old.MinY + push.Y, MaxX = old.MaxX + push.X, MaxY = old.MaxY + push.Y };
        }
        var now = new RectF { MaxX = (bar.MaxX - bar.MinX) * scale, MaxY = (bar.MaxY - bar.MinY) * scale };
        var screen = Times(_screen, k);
        if (byGrip || SavedBarPlace() != null)
        {
            var at = byGrip ? _barGrip.TopLeftFor(now) : BarGrip.KeepPlace(old, now,
                Times(_screen, k).Inflate(-Tokens.DockGap * k), Times(_screen, k).Inflate(-Tokens.DockGap * scale));
            var anchor = Anchor() - new Vector2(bar.MinX, bar.MinY);      // 存的是锚点，不一定是条的左上角
            WriteBarPlace(at - new Vector2(screen.MinX, screen.MinY) + anchor * scale);
        }
        _host.Commands.SetBarScale(BarKind.Main, scale);
        Layout(_host.Screen, _host.DpiScale);      // 单位变了，当场按新单位摆好，别等下一帧跳一下
        Invalidate();
    }

    /// <summary>
    /// 批注栏在这块屏幕上最多放到几倍：整条（工具多的时候很长）不许伸出屏幕；
    /// 也得给贴着它弹出来的调色板、笔属性留下够用的高和宽（1.3 倍是老版本本来就有的档，一直放得下）。
    /// </summary>
    private float BarScaleCap()
    {
        float k = BarScale, w = (_screen.MaxX - _screen.MinX) * k, h = (_screen.MaxY - _screen.MinY) * k;
        var bar = BarRect();
        float gap = Tokens.DockGap * 2f + TailGap;       // 尾按钮（结束放映 / 退出白板）不管这会儿在不在，都先留好它的地方
        bool vert = _barPlan.IsVertical;
        float fit = MathF.Min(w / (bar.MaxX - bar.MinX + gap + (vert ? 0f : TailHorizontalWidth())),
                              h / (bar.MaxY - bar.MinY + gap + (vert ? TailVerticalHeight() : 0f)));
        float cap = MathF.Min(fit, MathF.Max(1.3f, MathF.Min(w / 1050f, h / 590f)));
        return Math.Clamp(MathF.Floor(cap / BarSetup.Step + 0.001f) * BarSetup.Step, BarSetup.MinScale, BarSetup.MaxScale);
    }

    internal float BarScaleCapForTest => BarScaleCap();
    internal void ScaleBarForTest(float scale) => ScaleBar(scale);

    /// <summary>压暗整屏，唯独把批注栏那一块让出来，再给它描边、加改大小的圆点。</summary>
    private void DrawScrimAroundBar(ID2D1DeviceContext ctx, ID2D1Brush shade)
    {
        var b = BarRect();
        ctx.FillRectangle(new Vortice.RawRectF(_screen.MinX, _screen.MinY, _screen.MaxX, b.MinY), shade);
        ctx.FillRectangle(new Vortice.RawRectF(_screen.MinX, b.MaxY, _screen.MaxX, _screen.MaxY), shade);
        ctx.FillRectangle(new Vortice.RawRectF(_screen.MinX, b.MinY, b.MinX, b.MaxY), shade);
        ctx.FillRectangle(new Vortice.RawRectF(b.MaxX, b.MinY, _screen.MaxX, b.MaxY), shade);

        float u = 1f / BarScale;             // 手柄大小跟 DPI 走，不跟着条一起变大变小
        var accent = Brush(ctx, Tokens.Accent);
        var o = b.Inflate(3f * u);
        ctx.DrawRoundedRectangle(new RoundedRectangle(new Vortice.RawRectF(o.MinX, o.MinY, o.MaxX, o.MaxY),
            14f * u, 14f * u), accent, 1.5f * u);
        var at = BarGrip.HandleAt(b, _screen);
        float r = BarGrip.DotR * u;
        ctx.FillEllipse(new Ellipse(at, r, r), accent);
        bool down = (at.X > (b.MinX + b.MaxX) * 0.5f) == (at.Y > (b.MinY + b.MaxY) * 0.5f);
        var d = new Vector2(0.45f * r, down ? 0.45f * r : -0.45f * r);
        ctx.DrawLine(at - d, at + d, Brush(ctx, new Color4(1f, 1f, 1f, 1f)), 1.6f * u);
    }

    private RectF PanelScreen => ToPanel(_screen);
    private RectF PanelWork => ToPanel(_work);

    private RectF ToPanel(in RectF r)
    {
        float k = PanelK;
        return new RectF { MinX = r.MinX / k, MinY = r.MinY / k, MaxX = r.MaxX / k, MaxY = r.MaxY / k };
    }

    private UiPointerEvent ToPanel(in UiPointerEvent e)
        => new(e.X / PanelK, e.Y / PanelK, e.Pressure, e.FromPen, e.IsEraserTip, e.FromTouch, e.PointerId);

    private Vector2 Local(in UiPointerEvent e)
    {
        var s = Shift();
        return new Vector2(e.X - s.X, e.Y - s.Y);
    }

    public bool PointerMove(in UiPointerEvent e)
    {
        if (BandSuppressed && !_moreOpen)
        {
            if (_hover != -1) { _hover = -1; Invalidate(); }
            HideTip();
            return false;
        }
        if (IsDocCamMode && !_moreOpen && !_more.Running)
        {
            if (_hover != -1) { _hover = -1; Invalidate(); }
            HideTip();
            return false;
        }
        if (_barGrip.Active)
        {
            ScaleBar(_barGrip.ScaleAt(new Vector2(e.X, e.Y) * BarScale), byGrip: true);
            return true;
        }
        if (_settingsBarDrag)
        {
            var dragP = Local(e);
            if (!_dragMoved && Vector2.Distance(dragP, _dragStart) > Tokens.DragThreshold)
                _dragMoved = true;
            _anchor = Clamp(_dragOrigin + (dragP - _dragStart), Width(), TotalHeight());
            Invalidate();
            return true;
        }
        // 触摸长按计时 / 提示停留期间：**别的指针**（停着的鼠标、笔悬停）的移动不许搅局。
        // 引擎会把窗口收到的所有移动都转给界面（UiCapturing 分支），少了这一道，
        // 鼠标随手动一下就被当成"手指滑走了"（2026-10-02 自检实测 569px 假移动）。
        if ((_tipHoldStart > double.NegativeInfinity || _tipHoldFired)
            && e.PointerId != _pressId)
            return true;
        bool insidePeek = HoverInsideForPeek(e.X, e.Y);
        bool ignoreHover = _host.NowMs < _peekIgnoreHoverUntilMs;
        if (ignoreHover && insidePeek) insidePeek = false;   // 松手后补来的假悬停
        _hoverInside = insidePeek;
        if (_hoverInside) _peekArmed = true;   // 指针进过面板 → 之后允许"离开就收"
        if (!ignoreHover) _leftAtMs = _host.NowMs;
        var p = Local(e);
        // 属性卡片（2026-12-09）：拖动标题栏 / 拖滑条 / 更新悬停。
        // 排在取色板之前——卡片开着时，取色板是从卡片里长出来的，两者会同时存在；
        // 取色板的命中在它自己那一段判，这里只处理卡片本体。
        if (CardAnyOpen && !_penPickerOpen && CardPointerMove(p.X, p.Y)) return true;
        if (_penPickerOpen)
        {
            PenPickerPointerMove(p.X, p.Y);
            return true;
        }
        _railHover = !_host.State.PassThrough && BandVisible() && RailHoverZone().Contains(p.X, p.Y);
        _railHoverStamp = _host.NowMs;    // 位置更新打时间戳（写字后"离开一次"的判据用）

        // 「更多」面板开着时，指针只喂给面板：更新悬停、别再碰主条的悬停/拖动状态
        if (_moreOpen)
        {
            var pe = ToPanel(e);
            p = new Vector2(pe.X, pe.Y);
            if (_langMenuOpen)
            {
                if (_langMenuPress >= MoreHitLangItem
                    && _langMenuPress < MoreHitLangItem + LangMenuCount)
                {
                    // 手指/鼠标按住上下拖 = 滚列表（11 项里常显示 8 项）。
                    if (!_langMenuDragged
                        && MathF.Abs(p.Y - _langMenuPressPos.Y) > 6f)
                        _langMenuDragged = true;
                    if (_langMenuDragged)
                    {
                        float rows = (_langMenuPressPos.Y - p.Y) / LangMenuItemH;
                        int s = Math.Clamp(_langMenuScrollAtPress + (int)MathF.Round(rows),
                                           0, LangMenuScrollMax);
                        if (s != _langMenuScroll) { _langMenuScroll = s; Invalidate(); }
                    }
                    return true;
                }
                int lh = LangMenuHit(p.X, p.Y);
                int langHover = lh >= MoreHitLangItem && lh < MoreHitLangItem + LangMenuCount
                    ? lh - MoreHitLangItem
                    : lh == MoreHitLangApply ? MoreHitLangApply : -1;
                if (langHover != _langMenuHover) { _langMenuHover = langHover; Invalidate(); }
                HideTip();
                return true;
            }
            // 宫格拖动：压住某一格后移动过阈值 = 换顺序（不滚设置页、不喂悬停）。
            // **只认按下那根指针**：红外触摸屏常把另一根手指/手掌也报进来，别人的移动
            // 不能把虚影拽走（2026-12-01 希沃触屏报障）。
            if (_order.PressCell > 0 && e.PointerId == _order.PressId)
            {
                if (Vector2.Distance(p, _order.PressPos) > Tokens.DragThreshold)
                    _order.Moved = true;
                if (!CanDragToolbarChip(_order.PressCell)) return true;
                if (!_order.Dragging && _order.Moved)
                    _order.Dragging = true;
                if (_order.Dragging)
                {
                    CancelTipHold();
                    _order.Pointer = p;
                    _order.Drop = ChipSlotAt(p.X, p.Y);
                    // 虚影每帧跟手：不管落点变没变都要重画（以前只在 drop 变化时才刷新）。
                    Invalidate();
                    return true;
                }
            }
            if (SettingsTouchMove(pe, p)) return true;
            if (_morePage == MorePage.Pressure)
            {
                PressurePointerMove(p.X, p.Y);
                return true;
            }
            if (_morePage == MorePage.Api)
            {
                ApiPointerMove(p.X, p.Y);
                return true;
            }
            if (_morePage == MorePage.Plugins && _pageHost?.Current is PluginsPage pluginsMove)
            {
                pluginsMove.PointerMove(pe);
                return true;
            }
            if (_settingsScrollDrag && _morePage == MorePage.Settings)
            {
                DragSettingsScrollbar(p.Y);
                return true;
            }
            int hit = MoreHitAt(p.X, p.Y);
            if (hit != _moreHover) { _moreHover = hit; Invalidate(); }
            // 面板里的提示：鼠标悬停出、手指/笔长按也出（2026-10-02 第二批）
            SetTipTarget(MoreTipTargetAt(hit));
            // 长按候选：在面板上滑走（超过拖动阈值）就取消
            if (_tipHoldStart > double.NegativeInfinity
                && Vector2.Distance(p, _pressPos) > Tokens.DragThreshold)
                CancelTipHold();
            return true;
        }

        if (_sliderDragging)
        {
            HideTip();                 // 拖滑条时"粗细预览"那张卡在画，别叠提示
            DragSlider(p.X);
            return true;
        }

        // 副栏悬停：格子底加深（哨兵编号 SecondaryHoverBase - i，不与主条/尾部冲突）。
        if (SecondaryPanelVisible())
        {
            var srect = SecondaryPanelRect();
            if (srect.Contains(p.X, p.Y))
            {
                int tile = SecondaryHitTile(p.X, p.Y);
                int shover = tile >= 0 ? SecondaryHoverBase - tile : -1;
                if (shover != _hover) { _hover = shover; Invalidate(); }
                HideTip();
                return true;
            }
        }

        if (_press != -1)
        {
            // 触摸/笔长按已经弹过提示：这一次按下作废——不拖动、也不执行（等松手）。
            if (_tipHoldFired) return true;
            // **上课时锁定条位置**（2027-01-01 学校反馈；2027-01-02 起做成开关，默认关）：
            // 没开锁定时照老习惯直接拖批注栏；开了锁定后平时拖不动，要挪位置去「工具栏 → 浮动条布局」设置页
            // （设置开着时按住条拖，见 `_settingsBarDrag`；`_barPlan.FreeDrag` 只给自检用）。
            bool draggable = (_barPlan.FreeDrag || !(_host?.State.Bars.LockedInClass ?? false))
                             && _press != -4 && _press < 1000 && !IsDocCamMode;
            // 拖动判定一律用**屏幕坐标**：贴边隐藏展开时 `Shift()` 在变，`Local(e)` 跟着变，
            // 手指没动也会被算成移动 > 阈值（红外屏按住露头把手必现"工具栏乱跳"）。
            var screenPos = new Vector2(e.X, e.Y);
            float dragThreshold = (e.FromTouch || e.FromPen)
                ? Tokens.BarDragThresholdTouch : Tokens.BarDragThreshold;
            bool slid = Vector2.Distance(screenPos, _pressScreenPos) > dragThreshold;
            if (slid) CancelTipHold();       // 手指滑走了：不是长按看提示（松手时也不执行，见 StillOnPressed）
            if (draggable && !_dragging && slid)
            {
                _dragging = true;
                _peek.Jump(1f);          // 拖起来了：冻结贴边隐藏动画，别和拖动打架
            }
            if (_dragging)
            {
                _anchor = _dragStartAnchor + (screenPos - _pressScreenPos);
                Invalidate();               // 位置一变就要重画；引擎那边每帧都会加进脏区
            }
            return true;
        }

        // 触摸长按已经弹过提示（段/线型/关板那条路）：按住期间移动什么都不做。
        if (_tipHoldFired) return true;
        // 触摸长按还在计时，但手指已经滑走：这次按下不执行、也不弹提示（重新按）。
        if (_tipHoldStart > double.NegativeInfinity
            && Vector2.Distance(p, _pressPos) > Tokens.DragThreshold)
        {
            CancelTipHold();
            Invalidate();
            return true;
        }

        int hover = _expand.Value < 0.5f
            ? (BallRect().Contains(p.X, p.Y) ? -2 : -1)
            : HoverAt(p.X, p.Y);
        if (hover == -1 && TailShown && TailRect().Contains(p.X, p.Y)) hover = -4;
        if (hover != _hover)
        {
            _hover = hover;
            Invalidate();
        }
        SetTipTarget(hover);
        // **整块界面都算"界面"**（2026-10-17 用户报"图库那行有的图标箭头、有的十字"）：
        // 原来只认"正好压在某个可点元素上"，格子之间 / 带子右侧的空白就落回画布光标
        //（图形工具是十字）——同一块面板里两种光标。现在主条和上带的矩形内一律箭头。
        if (hover != -1) return true;
        return PanelRect().Contains(p.X, p.Y)
            || (BandVisible() && BandRect().Contains(p.X, p.Y));
    }

    /// <summary>
    /// 面板打开时吃掉滚轮：说明页内部滚动；其他 More 页也吃掉，避免滚轮把
    /// 遮罩后的画布滚走。没开面板才交还给引擎。
    /// </summary>
    public bool Wheel(float x, float y, int delta)
    {
        // 打开的属性卡片：精调滑条 / 读数胶囊上滚轮微调（粗细 ±1px、不透明度 ±5%），
        // 其它卡片区域也吞掉，避免滚轮漏到画布把白板/文档滚走。
        if (CardAnyOpen && !CardsHidden && !_penPickerOpen)
        {
            var sh = Shift();
            if (CardWheel(x - sh.X, y - sh.Y, delta)) return true;
        }
        if (!_moreOpen) return false;
        if (EditingBars && BarRect().Contains(x, y) && !MoreRect().Contains(x / PanelK, y / PanelK))
        {
            ScaleBar(BarScale + (delta > 0 ? BarSetup.Step : -BarSetup.Step));
            return true;
        }
        x /= PanelK; y /= PanelK;
        if (_langMenuOpen)
        {
            if (LangMenuRect().Contains(x, y))
            {
                ScrollLangMenu(delta > 0 ? -1 : 1);
                return true;
            }
            CloseLangMenu();
            return true;          // 滚轮在下拉外面 = 只收起，别把设置页一起滚走
        }
        if (_morePage == MorePage.Api && _apiModelMenuOpen && ApiModelMenuRect().Contains(x, y))
        {
            int max = Math.Max(0, _apiModels.Count - ApiModelVisibleCount);
            if (max > 0)
            {
                _apiModelScroll = Math.Clamp(_apiModelScroll + (delta > 0 ? -1 : 1), 0, max);
                Invalidate();
            }
            return true;
        }
        if (_morePage == MorePage.Settings && SettingsViewportRect().Contains(x, y))
        {
            StopSettingsFling();
            // 设置页比画布更"细"：一格 48 逻辑像素，滚轮/触控板不会一下从书写冲到最底。
            ScrollSettingsTo(_settingsScroll - delta / 120f * 48f);
            return true;
        }
        if (_morePage == MorePage.Help && MoreRect().Contains(x, y))
            ScrollHelp(-delta / 120f * 48f);
        if (_morePage == MorePage.Plugins && _pageHost?.Current is PluginsPage pluginsWheel)
            pluginsWheel.Wheel(x, y, delta);
        return true;
    }

    public void PointerCancel()
    {
        _press = -1;
        _pressId = 0;
        _dragging = false;
        _sliderDragging = false;
        _settingsBarDrag = false;
        _barGrip.End();
        _settingsScrollDrag = false;
        _dragMoved = false;
        _penPickerDismissUp = false;
        _penPickDragging = false;
        CardPointerUp();
        ResetSettingsTouch();
        CancelTipHold();
        HideTip();
        PointerLeave();
        Invalidate();
    }

    public void PointerLeave()
    {
        // 触摸长按：手指还按着的时候，"离开"多半是小窗/主窗切换的假动作——
        // 按住计时 / 已经弹出的提示**不在这里收**（松手或停留到期自会收）。
        // 松手后处于 TipLingerMs 停留窗口时同理：触摸抬起常紧跟着一个 pointer-leave，
        // 不能让 2.5 秒停留提示在这里被立刻抹掉（2026-12-15 自检暴露）。
        bool tipLingering = _tipShown && _tipLingerUntil > 0 && _host.NowMs < _tipLingerUntil;
        if (!tipLingering && _tipHoldStart == double.NegativeInfinity && !_tipHoldFired)
        {
            HideTip();
            CancelTipHold();
        }
        // 鼠标移出界面：画笔属性卡 ⓘ 的悬停气泡立刻收起（触屏轻点的粘滞气泡不受影响）。
        if (_cardHover != -1 || _cardHoverCell != -1)
        {
            _cardHover = -1;
            _cardHoverCell = -1;
            Invalidate();
        }
        // 面板开着时指针只会"离开整块屏幕"（占用 = 全屏）：把面板的悬停/按下也清掉
        if (_moreOpen)
        {
            _moreHover = MoreHitNone;
            _morePress = -1;
            _order.PressCell = -1;
            _order.PressId = 0;
            _order.Dragging = false;
            _order.Drop = -1;
            _langMenuHover = -1;
            _langMenuPress = -1;
            _langMenuDragged = false;
            _settingsScrollDrag = false;
            Invalidate();
        }
        if (!_hoverInside) return;
        _hoverInside = false;
        _peekIgnoreHoverUntilMs = 0;
        _railHover = false;              // 指针离开面板 = 焦点不在了，设置条该收（走 ExitDelay）
        _leftAtMs = _host?.NowMs ?? 0;
        Invalidate();
    }

    /// <summary>
    /// 这一刻指针落在什么上面。上带里的东西用偏移的编号：
    /// 100＋色片下标、200＋分段下标、300 = 滑条。**画与命中同源**，
    /// 不这么编号的话"悬停态"和"命中"会各写一份判断，然后慢慢不一致。
    /// </summary>
    private int HoverAt(float x, float y)
    {
        if (_textFontMenuOpen)
        {
            int fi = HitTextFontCell(x, y);
            if (fi >= 0) return 620 + fi;
            if (TextFontMenuRect().Contains(x, y)) return 619;
        }
        int idx = HitCell(x, y);
        if (idx >= 0) return idx;
        if (!BandOpen()) return -1;
        // 动作按钮：编号 400 + 第几个，和色片 100、分段 200、滑条 300 排成一套
        if (RailOpen && ActionCount > 0)
        {
            int act = ActionHitAt(x, y);
            if (act >= 0) return 400 + act;
        }
        if (BandHasTextSize && RailOpen)
        {
            if (TextSizeButtonRect().Contains(x, y)) return 610;
        }
        if (BandHasWidthButton && HitWidthButton(x, y)) return 501;
        if (BandHasSlider && Widgets.SliderHit(SliderRect()).Contains(x, y)) return 300;
        if (HitDashToggle(x, y)) return 500;                       // 虚实线那一格
        int sw = HitSwatch(x, y);
        if (sw >= 0) return 100 + sw;
        int sg = HitSegment(x, y);
        if (sg >= 0) return 200 + sg;
        return -1;
    }

    public bool PointerUp(in UiPointerEvent e)
    {
        if (BandSuppressed && !_moreOpen)
        {
            _press = -1;
            _morePress = -1;
            _dragging = false;
            _sliderDragging = false;
            CancelTipHold();
            return false;
        }
        if (_barGrip.Active)
        {
            _barGrip.End();
            SettingsTouchUp(e);
            SaveBarPlace();
            SavePrefs();
            return true;
        }
        if (_settingsBarDrag)
        {
            _settingsBarDrag = false;
            SettingsTouchUp(e);
            bool moved = _dragMoved;
            _dragMoved = false;
            if (moved)
            {
                // **松手不吸附**（用户 2026-09-30 定）：拖到哪儿就停在哪儿，也就是以后的位置
                //（重开 PPT、重启软件都还在这儿）。拖动过程已经夹在屏幕内，不会找不回来。
                SaveBarPlace();
                SavePrefs();
            }
            Invalidate();
            return true;
        }
        // 色板在这一按里被关掉了：抬起也归它，不再走普通工具条路径。
        if (_penPickerDismissUp)
        {
            _penPickerDismissUp = false;
            _penPickDragging = false;
            _press = -1;
            _dragging = false;
            Invalidate();
            return true;
        }
        if (_penPickerOpen)
        {
            PenPickerPointerUp();
            return true;
        }
        // 属性卡片（2026-12-09）：收尾拖动状态。**不吃这一下**（返回 false 让调用方照常收尾，
        // 和旧上带"抬起不吃"同一个口径——按下那一下已经把动作做完了）。
        CardPointerUp();
        // 触摸长按/提示停留期间，只有**按下的那根手指**的抬起才算数（别的指针抬起忽略）。
        if ((_tipHoldStart > double.NegativeInfinity || _tipHoldFired)
            && e.PointerId != _pressId)
            return true;
        // 「更多」面板：按下和抬起落在**同一行**才算一次执行（和抽屉同一套手感）
        if (_moreOpen)
        {
            var pe = ToPanel(e);
            // **触摸账本最先行销账**（2026-12-01 用户报：希沃触屏上拖一次图标后整块
            // 面板"卡死"——只能滑动、连 ✕ 都点不掉）。根因：宫格拖动那次抬起在
            // `_order.PressCell` 分支里提前 return，`SettingsTouchUp` 没跑到，
            // `_settingsTouches` 里留下"幽灵手指"；下一根手指按下就被当成"第二根"，
            // `SettingsTouchDown` 从此把**所有**点击都当双指手势吃掉，只剩滑动。
            // 所以销账必须放在所有分支之前，双指手势的抬起也不许再执行点击。
            bool touchGestureUp = SettingsTouchUp(pe);
            if (touchGestureUp)
            {
                // 双指是滚页，不是排序：拖动中的宫格无条件作废，不换顺序也不钉住。
                _order.PressCell = -1;
                _order.Dragging = false;
                _order.Drop = -1;
                return true;
            }
            if (_langMenuOpen || _langMenuPress >= 0)
            {
                int langPressed = _langMenuPress;
                _langMenuPress = -1;
                if (_langMenuOpen && !_langMenuDragged && langPressed >= 0)
                {
                    int lh = LangMenuHit(pe.X, pe.Y);
                    if (lh == langPressed)
                    {
                        if (langPressed == MoreHitLangApply) ApplyLangMenu();
                        else if (langPressed >= MoreHitLangItem) SelectLangMenu(langPressed - MoreHitLangItem);
                    }
                }
                _langMenuDragged = false;
                Invalidate();
                return true;
            }
            // 分组区芯片：拖过 = 同区排序 / 跨区拖放；没拖 = 原地轻点才循环移区。
            // 只要按下后位移曾超过阈值（哪怕不可拖或没落到有效目标），松手一律取消拖动，
            // **绝不**走 CycleToolbarChipZone（以前一拖就被误当单击跳区，2026-12-27 修）。
            // **只认按下那根指针的抬起**：红外触摸屏会把另一根手指/手掌也报进来，
            // 别人的抬手不能替这次拖动"松手"（2026-12-01 希沃触屏报障）。
            if (_order.PressCell > 0 && pe.PointerId == _order.PressId)
            {
                int cell = _order.PressCell;
                bool moved = _order.Moved || _order.Dragging
                             || Vector2.Distance(Local(pe), _order.PressPos) > Tokens.DragThreshold;
                int drop = _order.Drop;
                _order.PressCell = -1;
                _order.PressId = 0;
                _order.Dragging = false;
                _order.Moved = false;
                _order.Drop = -1;
                if (moved)
                {
                    if (CanDragToolbarChip(cell) && (drop > 0 || (drop <= -2 && drop >= -4)))
                        MoveChipTo(cell, drop);
                }
                else CycleToolbarChipZone(cell);
                Invalidate();
                return true;
            }
            if (_morePage == MorePage.Pressure)
            {
                PressurePointerUp();
                return true;
            }
            if (_morePage == MorePage.Api) { _morePress = -1; return true; }
            if (_morePage == MorePage.Plugins && _pageHost?.Current is PluginsPage pluginsUp)
            {
                _morePress = -1;
                pluginsUp.PointerUp(pe);
                return true;
            }
            if (_settingsScrollDrag)
            {
                _settingsScrollDrag = false;
                Invalidate();
                return true;
            }
            // 触摸/笔长按已经弹过提示：这一次松手**不执行**（提示停一会儿自己收）——
            // 和主条上那条规则完全一致（Windows/Material 惯例：长按是"看"不是"点"）。
            if (_tipHoldFired)
            {
                CancelTipHold();
                _tipLingerUntil = _host.NowMs + Tokens.TipLingerMs;
                _morePress = -1;
                Invalidate();
                return true;
            }
            int hit = MoreHitAt(pe.X, pe.Y);
            int pressed = _morePress;
            _morePress = -1;
            if (pressed == MoreHitResetOrder)
            {
                if (hit == MoreHitResetOrder) ResetToolOrder();
                Invalidate();
                return true;
            }
            if (IsGestureWheelResetHit(pressed))
            {
                if (hit == pressed)
                    ResetGestureWheelGroup(pressed == MoreHitGesturesResetWheel ? 0 : 1);
                Invalidate();
                return true;
            }
            if (IsToolbarSettingsHit(pressed))
            {
                if (hit == pressed) ActivateToolbarSettingsControl(pressed);
                Invalidate();
                return true;
            }
            if (IsHotkeySettingsHit(pressed))
            {
                if (hit == pressed) ActivateHotkeyHit(pressed);
                Invalidate();
                return true;
            }
            if (pressed >= MoreHitRow && pressed <= MoreHitRow + Rows.Length - 1 && hit == pressed)
                ActivateRow(pressed - MoreHitRow);
            else if (pressed >= MoreHitTile && pressed < MoreHitBottom && hit == pressed)
                ActivateHub(pressed - MoreHitTile);
            else if (pressed >= MoreHitRecentPageRow
                     && pressed <= MoreHitRecentPageRow + RecentPageMax * RecentPageGroups - 1
                     && hit == pressed)
                ActivateRecentPageRow(pressed - MoreHitRecentPageRow);
            else if (pressed >= MoreHitBottom && pressed <= MoreHitBottom + MoreBottomTiles.Length - 1 && hit == pressed)
                ActivateBottom(pressed - MoreHitBottom);
            Invalidate();
            return true;
        }
        if (_morePress >= 0) { _morePress = -1; return true; }   // 面板刚关掉的那一下：已消化

        if (_sliderDragging)
        {
            _sliderDragging = false;
            return true;
        }

        // ---- 触摸/笔长按的收尾（2026-10-02 第二轮）----
        if (_tipHoldFired)
        {
            // 长按已经弹过提示：这一次松手**不执行任何功能**（Windows/Material 惯例：
            // 长按是"看"不是"点"）；提示继续停留 TipLingerMs 后自动收。
            CancelTipHold();
            _tipLingerUntil = _host.NowMs + Tokens.TipLingerMs;
            _press = -1;
            _dragging = false;
            _sliderDragging = false;
            Invalidate();
            return true;
        }
        if (_press == -1 && _tipHoldStart > double.NegativeInfinity)
        {
            // "按下即生效"的那几格，触摸/笔改成**抬起才生效**（中途长按出提示则不生效）：
            // 虚实线格、图形段、关闭白板 ✕。
            int target = _tipHoldTarget;
            CancelTipHold();
            if (target == 500) CycleDash();
            else if (target == 400)
            {
                if (_host.State.Board)
                {
                    _host.Commands.SetBoard(false);
                    _actionFlashUntil = _host.NowMs + 260;
                }
            }
            else if (target >= 200 && target < 200 + BandSegmentCount)
                ActivateSegment(target - 200);
            Invalidate();
            return true;
        }
        CancelTipHold();        // 工具格那条路：候选作废，原样走抬起执行

        int idx = _press;
        bool dragged = _dragging;
        _press = -1;
        _dragging = false;
        if (idx == -1) return false;
        if (idx == -3) return true;              // 主条空白：点一下不执行功能
        // 按住滑出这一格再松手 = 不想点了。以前滑出去会变成拖条，现在不拖，更不能照样执行。
        if (!dragged && !StillOnPressed(idx, e)) { Invalidate(); return true; }

        if (dragged)
        {
            SaveBarPlace();
            SavePrefs();
            return true;
        }

        if (idx == -4)
        {
            switch (ActiveTailExitKind())
            {
                case 1: _host.Commands.SetBoard(false); break;   // 尾部：退出白板
                case 2: _host.Commands.EndPptShow(); break;      // 尾部：结束放映
                case 3: _host.Commands.CloseDocument(); break;   // 尾部：关闭文档
            }
            return true;
        }                                             // 尾部：统一退出按钮
        if (idx == -2) { Toggle(); return true; }        // 点球：展开
        if (idx == 0) { Toggle(); return true; }         // 点带子最左那格：收起
        if (idx == ExpandSlot) { ToggleSecondary(); return true; } // 副栏开合
        Activate(idx);
        return true;
    }

    /// <summary>自检专用：残影 / 锚点 / 夹取这些用例要让条真的动起来，就不必每次先开设置页。</summary>
    internal bool FreeDragForTest { set => _barPlan.FreeDrag = value; }

    /// <summary>松手的地方还在按下的那一格上吗（手指在格子里抖一抖照样算）。</summary>
    private bool StillOnPressed(int idx, in UiPointerEvent e)
    {
        // 先比屏幕坐标：贴边隐藏展开时整条在平移，手指没动、布局坐标也会变。
        if (Vector2.Distance(new Vector2(e.X, e.Y), _pressScreenPos) <= Tokens.BarDragThresholdTouch) return true;
        var p = Local(e);
        if (idx == -2) return BallRect().Contains(p.X, p.Y);
        if (idx == -4) return TailRect().Contains(p.X, p.Y);
        return HitCell(p.X, p.Y) == idx;
    }

    private int HitCell(float x, float y)
    {
        EnsureBarPlan();
        for (int k = 0; k < _barPlan.Count; k++)
        {
            int cell = _barPlan.Cells[k];
            if (ToolbarSettingsLayout.IsDividerCell(cell)) continue;
            if (CellRect(k).Contains(x, y)) return cell;
        }
        return -1;
    }

    private void Toggle()
    {
        bool collapse = _expand.Value > 0.5f;
        if (!collapse)
        {
            if (_autoStowed) _anchor = SavedBarPlace();
            _autoStowed = false;
            _autoStowPendingPeek = false;
            if (_peek.Value < 0.99f) _peek.To(1f, Tokens.SnapMs);
        }
        // 系统关掉动画时直接跳终态（教室里老机器上很常见）
        _expand.To(collapse ? 0f : 1f, collapse ? Tokens.CollapseMs : Tokens.ExpandMs);

        // **收起时必须把临时状态清干净**：面板、悬停、按下的格、在拖的滑条。
        // 不清的话，缩回一个球之后那些状态还挂在那儿，下次展开时会自己冒出来
        //（假面板当年就是栽在这条上："点更多→点收起→再展开，抽屉自己冒出来"）。
        if (collapse)
        {
            // 面板理论上打不开（它要主条展开才有入口），但状态机收口时一并清掉，
            // 免得以后哪天加了别的入口，缩球时面板还挂在那儿。
            CloseLangMenu();
            CancelHotkeyRecording();
            _moreOpen = false;
            _more.Jump(0f);
            _moreHover = MoreHitNone;
            _morePress = -1;
            _secondaryOpen = false;
            _secondaryCache.Valid = false;
            _quickDiscOpen = false;
            _hover = -1;
            _press = -1;
            _dragging = false;
            _sliderDragging = false;
            CancelTipHold();
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            _host?.Commands.RefreshOverlayZOrder();
        }
        Invalidate();
    }

    /// <summary>
    /// 点某一格。**只走命令通道**：界面不许直接改引擎状态（撤销栈、空间索引、
    /// 脏区都靠引擎维护，越权就会破坏这些不变量）。
    /// </summary>
    private void Activate(int idx)
    {
        CloseTextFontMenu();
        var cmd = _host.Commands;
        var st = _host.State;

        // **点之前**上带停在哪一格。笔 / 荧光笔那一格要用它判"这一下是切色、还是只是把设置条拿过来"
        //（`_bandCell` 在下面 `HasBand` 那一块里会被改成 idx，改完就问不出"原来在哪"了）。
        int prevBand = _bandCell;
        // **点之前是不是在穿透**：穿透下点笔 / 荧光笔格 = "我要回来写字"，这一次**不许顺手换色**
        //（和键盘 Ctrl+P 同一条：穿透先退出、第二步才谈换色。2026-10-05 用户报的 bug）。
        bool wasPassThrough = st.PassThrough;
        bool wasDocPan = st.DocPanMode || (st.DocCamActive && st.DocCamHandMode);

        // **点了别的格子 = 选择格那次"双击"序列到此为止**。
        // 不这么做的话，"选择格 →（200ms）笔格 →（200ms）选择格"会被算成对选择格的双击，
        // 于是老师只是在两个格子之间来回看一眼，就被全选了。
        if (idx != 8) _lastSelCellClickMs = double.NegativeInfinity;

        // 点工具格时，上带跟着换成这个工具的设置（"上带＝这个按钮的设置条"），
        // 并且**钉住展开**——不钉的话指针一移开就收了，选项来不及选。
        //
        // 再点一次**同一个**工具 = 收起它自己的设置条（假面板的用法，也是各家通例）。
        if (HasBand(idx))
        {
            // 设置条显示**这一格的设置**：点白板就看板色＋翻页，点橡皮就看整笔擦/面积擦。
            //
            // 这里以前还有一套"点一次钉住、再点同一个工具收起"的状态（照假面板抄的）。
            // 2026-09-17 用户定了新的语义：**张不张开只看焦点在不在面板上**
            // （见 RailHoverZone）。于是"再点一次收起"这一支必须删掉——
            // 指针还停在面板上，收下去会立刻又张开，是两个规则打架。
            // 指针一离开面板它自己就收（走 800 毫秒的退出延迟），不用老师再点一次。
            //
            // 2026-10-09 方案 A②：点工具格 = **那格的设置条立即张开**（明确动作立即响应，
            // 见 调研-色带-全盘复查与优化.md）。旧代码这里把 `_railEnterAtMs` 重置成 -∞，
            // 注释写"不用再等开门那 120 毫秒"，实际效果却是**倒计时从头再来**——
            // 快速点格反而比只悬停更晚亮，与注释意图相反。
            _bandCell = idx;
            _railEnterAtMs = double.NegativeInfinity;
            // 用属性卡片的格**不再张开上带**：它的属性在卡片里；工具条底边细线只是装饰。
            if (!UsesCard(idx)) _rail.To(1f, Tokens.RailMs);
        }

        switch (idx)
        {
            case 1:
                // 聚焦放大时点鼠标：退出放大再穿透，让 PPT 自己处理滚轮翻页。
                // 拖动放大画面仍可从缩放百分比菜单、选择工具或手势进入。
                if (_host.FocusActive)
                {
                    HideCardsForChrome();
                    cmd.SetPassThrough(true);
                    break;
                }
                // 展台 / 文档手掌是模式切换，卡片全收；穿透只收临时卡，锁定卡隐藏、退出后回来。
                if (st.DocCamActive || st.DocOpen) CloseAllBandCards();
                else HideCardsForChrome();
                if (st.DocCamActive)
                {
                    cmd.ToggleDocCamHand();
                    break;
                }
                // 文档 / 白板模式（2026-11-15；2026-12-18 加入白板）：这一格是**拖动**——点它 = 开/关拖动。
                // 用户入口在这里**不进穿透**（引擎也有兜底，见 BlockUserPassThroughInDoc）。
                if (st.DocOpen || st.Board)
                {
                    cmd.ToggleDocPan();
                    break;
                }
                // 进穿透前先清屏（设置开着 + 桌面批注才真的清；引擎自己判）。
                if (!st.PassThrough) cmd.ClearDesktopOnArrow();
                cmd.SetPassThrough(!st.PassThrough);
                break;
            // 白板那一格：**点三下是一个来回**（用户 2026-09-27 第三次定的）。
            //
            //   ① 板关着               → 开板（顺手把设置条拿过来）
            //   ② 板开着、色带在别处     → **只把色带拿过来，板一动不动**
            //   ③ 板开着、色带也在这一格 → **关板**
            //   ④ 再点一下 → 又回到 ①（开板），往后就这三下循环
            //
            // 为什么要改（用户原话："那个白板我试了几遍，感觉单独弄一个开关还是不习惯"）：
            // 上一版把"关板"挪去了设置条最右端的 ✕，格子上怎么点都关不掉——用起来
            // 反而别扭。现在这一个格子自己就是那个开关，✕ 留着当"一眼看得见的关板键"。
            //
            // 同时**去掉了"再点一下换下一个板色"**（用户："单击切换上面的白板颜色，
            // 我感觉不需要了"）：换板色色带上就摆着三格（白/绿/黑），一点就到；
            // 而这一个格子到底是"开"还是"关"才是大家点它的本意。
            //
            // ② 那条判据必须带 `prevBand == 2`：老师从图形面板点回白板那一格，
            // 意思是"把板拿回来用"，那时候不该顺手把它关掉（同笔 / 荧光笔 / 图形那几格）。
            case 2:
                CloseUnpinnedCards();          // 开/关板：临时卡收，锁定卡留着
                // 白板格 **只做开关**（2026-12-10 白板属性搬进 ☰ 后，不再有"把色带拿过来"这一档）：
                // 点一下开板，再点一下关板。板色/底纹/透明度/间距都在 PptBar 的「白板背景…」里。
                cmd.SetBoard(!st.Board);
                break;
            // 定格（10.6.0；2026-12-28 钉住笔迹）：桌面批注专用；点一下锁住笔迹让底下文件可翻页，
            // 再点解锁并保持当前工具不变。
            case 16:
                CloseUnpinnedCards();
                cmd.ToggleFreeze();
                break;
            // 笔 / 荧光笔那两格：**已经是它、而且色带本来就在这一格 → 换下一个颜色**
            //（用户 2026-09-27 定的"已经是它了，点击切换颜色"）。
            //
            // ⚠ 判据必须带上前一提"色带本来就在这一格"：老师从图形面板点回笔那一格，
            //   意思是"把笔拿回来"，那时候不能悄悄把颜色也换了；而老师一直在用笔时
            //   色带本来就停在笔那一格，连点就是连着换色——正好是想要的手感。
            //
            // ⚠ **切色那条路上也要走一次 `SetTool`**：引擎的 `SwitchTool` 里还兼着
            //   "顺手把穿透关掉"（穿透和工具互斥，见 Engine.SwitchTool）。漏了它就会出现
            //   "点笔格换了色、但还在穿透"——自检里"点工具格＝顺手关掉穿透"那两条当场就红。
            //   `SetTool` 是幂等的（工具没变时只做清理），重复调没有副作用。
            case 3:
                // 2026-12-09：笔改用**属性卡片**。
                //   · 第一次点（工具不是笔）→ 只切工具；
                //   · 再点一次（已经在笔上）→ 开 / 关卡片。
                // 旧的"再点一次循环换色"在这里**去掉**（用户 2026-12-09 定）——
                // 快捷键 Ctrl+P 连按换色保留（Engine.CycleBandColor），那条路不受影响。
                cmd.SetTool(Tool.Pen);
                if (prevBand == 3 && !wasPassThrough && !wasDocPan) ToggleBandCard();
                break;
            case 4:
                // 2026-12-09：荧光笔也改用属性卡片；再点一次开/关卡片，
                // 不再"再点循环换色"（卡片里 8 个色位直接点）。
                cmd.SetTool(Tool.Highlighter);
                if (prevBand == 4 && !wasPassThrough && !wasDocPan) ToggleBandCard();
                break;
            case 5:
                // 2026-12-09：激光也改用属性卡片；第二下开/关卡片。
                cmd.SetTool(Tool.Laser);
                if (prevBand == 5 && !wasPassThrough && !wasDocPan) ToggleBandCard();
                break;
            case 6:
                // [2026-10-05 用户定] 橡皮子类型不再"点一下换一次"：点这一格 = 进橡皮
                //（上一次用整笔就整笔、用面积就面积）；整笔/面积去卡片里选。
                // 2026-12-10：再点一次开/关属性卡片（类型 + 5 档大小）。
                cmd.SetEraserPreferred();
                if (prevBand == 6 && !wasPassThrough && !wasDocPan) ToggleBandCard();
                break;
            case 7:
                // 文本：和画笔一样是常驻工具；点画布输入，点已有文字编辑。
                // 再点一次这一格 = 开/关属性卡片（正在输入时这一下仍是"完成"）。
                if (st.TextBoxEditing) cmd.CommitTextEdit();
                else
                {
                    cmd.SetTool(Tool.Text);
                    if (prevBand == 7 && !wasPassThrough && !wasDocPan) ToggleBandCard();
                }
                break;
            case 8:
                // 选择那一格：**不再"再点一下换档"**（矩形/套索去上带那两段里选，2026-10-05）。
                //
                // **双击 = 全选**（500ms 内两击，照 InkClass 那个经典交互）。
                // 没有"再点换档"之后，两击的净效果就是"选中工具 + 全选"——比原来更直白。
                if (_host.NowMs - _lastSelCellClickMs < SelectDoubleClickMs)
                {
                    _lastSelCellClickMs = double.NegativeInfinity;
                    cmd.SetTool(Tool.Marquee);
                    cmd.SetSelectMode(_selModeBeforeDoubleClick);
                    cmd.SelectAll();
                    _actionFlashUntil = _host.NowMs + 260;
                    break;
                }
                _lastSelCellClickMs = _host.NowMs;
                _selModeBeforeDoubleClick = st.SelectMode;
                cmd.SetTool(Tool.Marquee);
                // 2026-12-10：选择也改用属性卡片；第二下开/关（双击全选仍保留，
                // 见上面的分支：双击的第一下会开卡片，第二下执行全选，卡片留着）。
                if (prevBand == 8 && !wasPassThrough && !wasDocPan) ToggleBandCard();
                break;
            case 9:
                // 2026-12-10：截屏也改用属性卡片；第二下开/关。
                cmd.SetTool(Tool.Capture);
                if (prevBand == 9 && !wasPassThrough && !wasDocPan) ToggleBandCard();
                break;
            case 10: cmd.ToggleShapesPanel(); break;
            case 11:
                // 收藏：打开/关闭收藏弹窗；色带保持当前工具的色线，不参与收藏。
                cmd.ToggleLibraryPanel();
                break;
            case 12: cmd.Undo(); break;
            case 13: cmd.Redo(); break;
            case 14:
                // 「更多」：打开屏幕中央的面板（2026-10-01 起；抽屉从产品路径退场）
                OpenMore();
                break;
            case 15:
                // 垃圾桶：清空当前页 / 当前幻灯片 / 当前这一屏。**不换工具、不收设置条**；
                // 引擎侧 ClearCurrentPageFromUi 可一步撤销，快捷键沿用 Ctrl+Shift+C。
                cmd.Clear();
                _trashFlashUntil = _host.NowMs + 260;
                break;
        }
        Invalidate();
    }

    /// <summary>哪些格子有上带。没有的（后撤/重做/更多/截屏）点了不长出一条空带子。</summary>
    private static bool HasBand(int cell) => cell is >= 3 and <= 9;

    /// <summary>当前工具对应的格子——键盘换工具时用它把上带掰回来。</summary>
    private static int CellForTool(Tool t)
    {
        // 图形共用第 10 格（哪一种是哪一段由上带里的高亮标出来）。
        // 判据走 HasShapeEntry 而不是再列一遍图形名字：加一种图形只改 ShapeRows。
        if (HasShapeEntry(t)) return 10;
        return t switch
        {
            Tool.Highlighter => 4,
            Tool.Laser => 5,
            Tool.Eraser or Tool.PixelEraser => 6,
            Tool.Text => 7,
            Tool.Marquee => 8,
            Tool.Capture => 9,
            _ => 3,
        };
    }

    public void OnStateChanged(in UiState state)
    {
        // [10.2.1 修复] 缓存展台开关，避免渲染路径反复重建整份 UiState（见 IsDocCamMode 的注释）。
        bool wasSuppressed = _bandSuppressed;
        _docCamMode = state.DocCamActive;
        _bandSuppressed = state.BarSuppressed;
        // P3.4c-part2：按缓存状态推进三区 mode（ppt/pdf/whiteboard/base）；同 mode 只做 O(1) 比较。
        ApplyRuntimeMode(UiRuntimeMode.FromState(state.PptMode, state.DocOpen, state.Board));
        // 回放一开始：把「更多」面板收掉。它是**全屏模态**，开着会挡住控制条和画布；
        if (state.ReplayActive && _moreOpen) CloseMore();
        if (state.PassThrough && _penPickerOpen) ClosePenColorPicker();

        // 从取色板里点吸管：等 ColorPickActive 真的起来（armed），再等它落下，
        // 然后把取色板放回同一个色位——比“取完就没了、还要再点一次色片”顺手。
        if (_pickerReturnAfterPick)
        {
            if (state.ColorPickActive)
                _pickerReturnArmed = true;
            else if (_pickerReturnArmed)
            {
                _pickerReturnAfterPick = false;
                _pickerReturnArmed = false;
                bool wantHl = _pickerReturnHighlighter;
                bool wantLaser = _pickerReturnLaser;
                _pickerReturnLaser = false;
                if (wantLaser && state.Tool == Tool.Laser)
                    OpenLaserColorPicker(_pickerReturnSlot);
                else if ((wantHl && state.Tool == Tool.Highlighter)
                    || (!wantHl && !wantLaser && state.Tool == Tool.Pen))
                {
                    if (wantHl) OpenHighlighterColorPicker(_pickerReturnSlot);
                    else OpenPenColorPicker(_pickerReturnSlot);
                }
            }
        }

        // **工具变了就跟着换上带**（键盘热键是老师更常用的那条路）。
        // 判据是"工具真的换了"，不是"当前带子对不对"：点白板之后带子显示的是板色，
        // 那时工具没变、带子也不该被掰走；而一旦换成别的工具，带子必须跟上，
        // 不然会出现"手里是橡皮、上带还是色板"。
        if (!_penShelfLoaded) EnsurePenShelf(state);
        SyncPenShelf(state);

        if (state.Tool != _lastTool)
        {
            _lastTool = state.Tool;
            if (state.Tool != Tool.Text) CloseTextFontMenu();
            int cell = CellForTool(state.Tool);
            if (HasBand(cell)) _bandCell = cell;
            else if (HasShapeEntry(state.Tool))
            {
                // 图形不再有上带：从面板/快捷键选图形时，把旧带子收掉，
                // 否则会留着上一把工具（比如笔）的设置条。
                _bandCell = -1;
                _railHover = false;
                _rail.To(0f, Tokens.RailMs);
            }
            // 属性卡片（2026-12-09）：**换成没有卡片的工具就关**，锁定也不例外。
            // 锁定的语义是"卡片别自己消失"（点画布也不关），不是"把笔的属性挂在橡皮上"——
            // 内容要跟着工具走（同 ICU / SMART）。
            // 2026-12-10 晚：没钉住时**从主条换工具就关**（第一下只切工具，卡片先不开）；
            // 卡片内部控件引起的换工具（橡皮的像素/整笔段）例外，卡片留着。
            bool fromCard = _cardToolChangeFromCard;
            _cardToolChangeFromCard = false;
            // 2026-12-11：锁定卡不跟工具走；临时卡换工具就关。
            // 卡片内部控件引起的换工具（橡皮像素/整笔）保留当前这张。
            if (fromCard) CloseUnpinnedCards(except: _bandCell);
            else CloseUnpinnedCards();
            if (_penPickerOpen)
            {
                var pickerTool = _pickerHighlighter ? Tool.Highlighter
                               : _pickerText ? Tool.Text : Tool.Pen;
                if (state.Tool != pickerTool) ClosePenColorPicker();
            }
        }

        // ---- 编辑文本框：**不再有编辑态色带**（2026-12-10 用户定：文本框只做简单输入）----
        // 输入时只留光标；结束靠点画布外面 / 再点文本格 / Esc / Ctrl+Enter。
        if (state.TextBoxEditing != _lastTextBoxEditing)
        {
            _lastTextBoxEditing = state.TextBoxEditing;
            _railHover = false;
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            HideCardsForChrome();
            if (_rail.Value >= 0.001f) _rail.To(0f, Tokens.RailMs);
            Invalidate();
        }

        // ---- 收藏弹窗开合：**不切换、不展开色带** ----
        // 打开时把设置条收回那条笔色线（同穿透）；关闭后恢复当前工具的悬停行为。
        if (state.LibraryOpen != _lastLibraryOpen)
        {
            _lastLibraryOpen = state.LibraryOpen;
            _railHover = false;
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            if (state.LibraryOpen) _rail.To(0f, Tokens.RailMs);
            Invalidate();
        }

        // ---- 穿透开的那一刻：上带收起（普通工具本来就没有上带）----
        //
        // 用户原话（第二次澄清）："点击穿透以后，色带是横起来的（收起来）。不是说我点了个
        // 穿透，色带就完全没有了。我说的色带消失，就是把它折叠起来，而不是像其他一样，
        // 点过来以后还是展开的。"——所以：**面板高度不变**（贴边隐藏露出来的还是工具条），
        // 只是把设置条收回去、而且穿透期间不许再张开（没有设置可放）。
        // **不动 `_bandCell`**：这里只负责把设置条收起来。退出后带子停在哪一格，
        // 由 `state.Tool` 那一支跟着工具走——2026-10-24 起"用户主动退出穿透 = 画笔"，
        // 所以退回来带子会落在笔格，而不是进穿透前那个工具格。
        //
        // "指针还停在面板上"也必须收：老师刚点的就是穿透格，不清悬停意图的话，120 毫秒后
        // 旧设置条又自己弹开（自检里钉着它）。
        if (state.PassThrough != _lastPass)
        {
            _lastPass = state.PassThrough;
            if (state.PassThrough)
            {
                _railHover = false;
                _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
                _rail.To(0f, Tokens.RailMs);     // 设置条 → 收起
                Invalidate();
            }
        }

        // ---- 进放映的那一刻：**展开，位置用老师定的那个**----
        //
        // 2026-09-27 定的是"展开 + 回默认位置"（"PPT 开始播放以后，把它打开放到居中靠底部"）：
        // 一放片笔就自己出来，不用先去找那颗球。
        // 2027-01-01 学校反馈改了后半句：老师把条拖到一体机最底下定好了，关掉再开 PPT 它又抬起来
        //（默认位离底 10、拖到底是离底 2）。所以**定过位置就严格用那个**，没定过才回底部居中。
        //
        // ⚠ **只在边沿做一次**：写成"放映中就摆位"的话，翻一页就会和正在拖的手抢。
        // ⚠ **退出放映不还原**（用户 2026-09-27 选的）：面板保持展开、位置不动。
        // 理由是他刚用完笔，回桌面还要接着写板书，再收起来等于多一步。
        if (state.PptMode && !_lastPpt)
        {
            _autoStowed = false;
            _autoStowPendingPeek = false;
            _anchor = SavedBarPlace();            // 没定过 = null = 默认位置（底边居中）
            _peek.Jump(1f);                       // 贴边隐藏开着的话，也先完整露出来
            _leftAtMs = _host.NowMs;              // 这次"露面"重新计离开时间
            // 从「仅 PPT 显示」的托盘隐藏态进来：工具栏是**凭空出现**的，
            // 不能再播开合/归位动画——2026-12-15 学校实测"进放映瞬间工具栏上下跳"。
            // 直接落到终态，只画一帧。
            if (wasSuppressed) _expand.Jump(1f);
            else if (_expand.Value < 0.5f) _expand.To(1f, Tokens.ExpandMs);
            else _expand.Jump(1f);
        }
        else if (state.DocCamActive && !_lastDocCamActive)
        {
            _autoStowed = false;
            _autoStowPendingPeek = false;
            _dragging = false;
            _peek.Jump(1f);
            _expand.Jump(1f);
        }
        else if ((state.DocOpen && !_lastDocOpen) || (state.Board && !_lastBoardOn))
        {
            bool needReveal = _autoStowed || _expand.Value < 0.5f || _peek.Value < 0.99f;
            if (_autoStowed) _anchor = SavedBarPlace();
            _autoStowed = false;
            _autoStowPendingPeek = false;
            if (needReveal)
            {
                if (_peek.Value < 0.99f) _peek.To(1f, Tokens.SnapMs);
                if (_expand.Value < 0.5f) _expand.To(1f, Tokens.ExpandMs);
                _leftAtMs = _host.NowMs;
            }
        }
        else if (state.BarIdleMode != BarIdleMode.StowEdge && _autoStowed)
        {
            _anchor = SavedBarPlace();
            _autoStowed = false;
            _autoStowPendingPeek = false;
            if (!_hideEnabled) _peek.To(1f, Tokens.SnapMs);
        }
        else if (((!state.PptMode && _lastPpt) || (!state.DocOpen && _lastDocOpen))
                 && state.BarIdleMode == BarIdleMode.StowEdge
                 && !state.PptMode && !state.DocOpen && !state.Board && !state.DocCamActive)
        {
            _autoStowed = true;
            _autoStowPendingPeek = true;
            _peekArmed = true;
            _anchor = null;                          // 临时归到底边保证能藏；存盘的位置不动，露面时放回
            _railHover = false;
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            _rail.To(0f, Tokens.RailMs);
            _penPickerOpen = false;
            _textFontMenuOpen = false;
            if (_expand.Value > 0.01f) _expand.To(0f, Tokens.CollapseMs);
            else _expand.Jump(0f);
        }
        if (state.BarSuppressed)
        {
            _penPickerOpen = false;
            _textFontMenuOpen = false;
            _railHover = false;
        }
        _lastPpt = state.PptMode;
        _lastDocOpen = state.DocOpen;
        _lastBoardOn = state.Board;
        _lastDocCamActive = state.DocCamActive;

        Invalidate();
    }

}
