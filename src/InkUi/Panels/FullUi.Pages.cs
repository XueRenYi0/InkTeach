// [职责] 更多面板的各页（启动器 / 设置 / 说明 / 日志 / AI 服务 / 最近文档）：绘制与命中。
// [测试] --paneltest

using System.Numerics;
using InkEngine;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkUi;

public sealed partial class FullUi
{
    /// <summary>
    /// A3：把更多/设置/帮助/日志/AI 服务/最近文档做成有名字的 IPage 类型。
    /// 这一版仍复用 FullUi 现有 Draw/Hit（不在一次改动里搬几千行绘制），
    /// 但 PageHost 栈里已经是具体页面，不再是一袋匿名回调；下一步再逐页搬内容。
    /// </summary>
    internal IUiHost UiHostRef => _host;
    internal Widgets UiWidgets => _widgets;
    internal Color4 UiInkCol => InkCol;
    internal Color4 UiMutedCol => MutedCol;
    internal Color4 UiBorderCol => BorderCol;
    internal Color4 UiHoverCol => HoverCol;
    internal ID2D1SolidColorBrush UiBrush(ID2D1DeviceContext ctx, Color4 c) => Brush(ctx, c);
    internal RectF UiMoreRect() => MoreRect();
    internal RectF UiMoreHeaderRect() => MoreHeaderRect();
    internal float UiMoreLeftX() => MoreLeftX();
    internal float UiMoreContentW() => MoreContentW();
    internal void UiInvalidate() => Invalidate();

    private IPage CreatePage(MorePage page) => page switch
    {
        MorePage.Settings => new SettingsPage(this),
        MorePage.Help => new HelpPage(this),
        MorePage.Log => new LogPage(this),
        MorePage.Api => new ApiPage(this),
        MorePage.Pressure => new PressurePage(this),
        MorePage.Recent => new RecentPage(this),
        MorePage.Plugins => new PluginsPage(this),
        _ => new MoreHomePage(this),
    };

    internal void OpenHelpPageForTest()
    {
        _moreOpen = true;
        EnsurePageHost();
        SetMorePage(MorePage.Home, push: false);
        SetMorePage(MorePage.Help, push: true);
        _moreH.Jump(MoreHelpH());
        _more.Jump(1f);
    }

    internal void OpenHomePageForTest()
    {
        _moreOpen = true;
        EnsurePageHost();
        SetMorePage(MorePage.Home, push: false);
        _moreH.Jump(MoreHomeH());
        _more.Jump(1f);
    }

    // ---- 「最近文档」（2026-11-15 主页那一条）已删除 -------------------------
    // 2026-11-16：主页不再挂「最近文档」条，改成第 7 格的独立页（MorePage.Recent）。
    // 主页高度因此回到固定值；绘制/命中/高度都不再随最近文档条数变化。
    // 页面本身（三组：PDF/图片、PPT、板书）的几何、数据、绘制、命中在 FullUi.MorePanel.cs。

    private abstract class MorePageBase : IPage
    {
        protected readonly FullUi Ui;
        private readonly PageSize _size;

        protected MorePageBase(FullUi ui, string id, string title, PageSize size, bool canBack)
        {
            Ui = ui;
            Id = id;
            Title = title;
            _size = size;
            CanBack = canBack;
        }

        public string Id { get; }
        public string Title { get; }
        public virtual PageSize PreferredSize => _size;
        public bool CanBack { get; }
        public bool Modal => true;
        public bool IsAnimating => false;

        public virtual void OnEnter(PageContext ctx) { }
        public virtual void OnLeave(PageLeaveReason reason, PageResult result) { }
        public virtual void OnPause() { }
        public virtual void OnResume() { }
        public void Layout(in PageFrame frame) { }
        public abstract void Render(ID2D1DeviceContext ctx, in PageFrame frame);

        public PageHit HitTest(float x, float y)
        {
            int code = HitCode(x, y);
            if (code == MoreHitNone) return PageHit.None;
            var t = Ui.HitTargetFromLegacy(code);
            return new PageHit(PageHitKind.Action, t.ActionId, code);
        }

        /// <summary>页面内容命中；返回旧整数码（A3.3 的兼容层）。</summary>
        protected abstract int HitCode(float x, float y);

        public bool PointerDown(in UiPointerEvent e) => false;
        public bool PointerMove(in UiPointerEvent e) => false;
        public bool PointerUp(in UiPointerEvent e) => false;
        public bool Wheel(float x, float y, int delta) => false;
        public bool Key(int vk, bool ctrl, bool shift, bool alt, bool repeat) => false;
    }

    private sealed class MoreHomePage : MorePageBase
    {
        public MoreHomePage(FullUi ui)
            : base(ui, "more.home", "更多", new PageSize(0f, ui.MoreHomeH()), canBack: false) { }

        /// <summary>主页高度**固定**（2026-11-16：最近文档搬到独立页后不再随条目变）。</summary>
        public override PageSize PreferredSize => new PageSize(0f, Ui.MoreHomeH());

        public override void Render(ID2D1DeviceContext ctx, in PageFrame frame)
        {
            string[] heads = { "课堂", "墨迹" };
            for (int s = 0; s < 2; s++)
            {
                Ui.DrawMoreGroupHead(ctx, Ui.HubHeadRect(s), heads[s]);
                for (int i = 0; i < Ui.HubCount(s); i++)
                {
                    int code = Ui.HubTileCode(s, i);
                    var info = Ui.HubTileInfo(code);
                    Ui.DrawHubTile(ctx, Ui.HubTileRect(s, i), info.Label, info.Enabled, info.Danger,
                                   MoreHitTile + code);
                }
            }

            // 状态行：命令反馈（保存/打开/更新）——产品里不弹窗，结果都落在这儿。
            // 没有要说的就显示**版本号**（用户 2026-10-08："软件里最好能看到版本号"）。
            var st = Ui._host.State;
            string status = !string.IsNullOrEmpty(Ui._hubHint) ? Ui._hubHint
                          : !string.IsNullOrEmpty(st.InkStatus) ? st.InkStatus
                          : st.UpdateStage != UpdateStage.Idle && !string.IsNullOrEmpty(st.UpdateText) ? st.UpdateText
                          : $"v{ProductInfo.Version}";
            var sr = Ui.HubStatusRect();
            if (status.Length != 0)
                Ui._widgets.Text(ctx, status, sr, 11.5f, Ui.Brush(ctx, Ui.MutedCol), center: false);

            // 底栏固定五格（表在上面，绘制/命中/提示共用）
            for (int i = 0; i < MoreBottomTiles.Length; i++)
                Ui.DrawHubTile(ctx, Ui.HubBottomRect(i), MoreBottomTiles[i].Label, true, MoreBottomTiles[i].Danger,
                               MoreHitBottom + i);

            // 新版本红点：面板已经打开时落在「检查更新」这一格上（主条那颗此时被遮住）。
            if (Ui.UpdateAvailable)
            {
                var tr = Ui.HubBottomRect(2);
                Ui.DrawUpdateDot(ctx, new Vector2(tr.MaxX - 8f, tr.MinY + 8f), 4.5f, 1f);
            }
        }

        protected override int HitCode(float x, float y)
        {
            for (int s = 0; s < 2; s++)
                for (int i = 0; i < Ui.HubCount(s); i++)
                    if (Ui.HubTileRect(s, i).Contains(x, y))
                        return MoreHitTile + Ui.HubTileCode(s, i);
            for (int i = 0; i < MoreBottomTiles.Length; i++)
                if (Ui.HubBottomRect(i).Contains(x, y))
                    return MoreHitBottom + i;
            return MoreHitInside;
        }
    }

    private sealed class SettingsPage : MorePageBase
    {
        public SettingsPage(FullUi ui)
            : base(ui, "more.settings", "设置", new PageSize(0f, ui.MoreSettingsH()), canBack: true) { }

        public override void Render(ID2D1DeviceContext ctx, in PageFrame frame)
        {
            Ui.DrawSettingsNav(ctx);

            var vp = Ui.SettingsViewportRect();
            ctx.PushAxisAlignedClip(new Vortice.RawRectF(vp.MinX, vp.MinY, vp.MaxX, vp.MaxY),
                                    AntialiasMode.Aliased);

            // **一整页连续内容**：所有分类按顺序排下来，滚动只移动内容，不换页。
            for (int c = 0; c < SettingsCatNames.Length; c++)
            {
                var cat = (SettingsCategory)c;
                if (!Ui.IsSettingsCategoryVisible(cat)) continue;
                float headY = Ui.SettingsY(Ui.SettingsSectionTop(cat));
                var head = new RectF
                {
                    MinX = Ui.SettingsContentLeft(), MinY = headY,
                    MaxX = Ui.SettingsContentLeft() + Ui.SettingsContentW(),
                    MaxY = headY + MoreGroupHeadH,
                };
                Ui.DrawMoreGroupHead(ctx, head, SettingsCatNames[c]);
                if (cat == SettingsCategory.Toolbar) Ui.DrawResetOrderLink(ctx);

                if (cat == SettingsCategory.Toolbar)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var s = Ui.MoreProfileRect(i);
                        bool active = Ui.ProfileIndex() == i;
                        var rr = new RoundedRectangle(new Vortice.RawRectF(s.MinX, s.MinY, s.MaxX, s.MaxY), 8f, 8f);
                        if (active) ctx.FillRoundedRectangle(rr, Ui.Brush(ctx, Tokens.Accent));
                        else if (Ui._moreHover == MoreHitProfile + i) ctx.FillRoundedRectangle(rr, Ui.Brush(ctx, Ui.HoverCol));
                        ctx.DrawRoundedRectangle(rr, Ui.Brush(ctx, active ? Tokens.Accent : Ui.BorderCol), 1f);
                        Ui._widgets.Text(ctx, FullUi.ProfileName(i), s, 12.5f,
                                      Ui.Brush(ctx, active ? Tokens.AccentInk : Ui.InkCol));
                    }
                    // 宫格：所有档位都显示。完整/极简只排序（不画钉住），自定义才画钉住/取消钉。
                    for (int oi = 1; oi < Ui._order.Order.Length; oi++)
                    {
                        int cell = Ui._order.Order[oi];
                        var cr = Ui.MoreChipRect(cell);
                        bool orderOnly = !Ui.PinControlsShown;
                        bool pinned = Ui._pinned[cell];
                        bool visibleHere = Ui.ChipVisibleInProfile(cell);
                        bool dim = orderOnly ? !visibleHere : !pinned;
                        bool locked = !FullUi.CanUnpin(cell);
                        bool highlight = orderOnly
                            ? (Ui._profile == FullUi.Profile.Mini && visibleHere)
                            : pinned;
                        var rr = new RoundedRectangle(new Vortice.RawRectF(cr.MinX, cr.MinY, cr.MaxX, cr.MaxY), 8f, 8f);
                        if (Ui.CanDragChip(cell) && Ui._moreHover == MoreHitChip + cell)
                            ctx.FillRoundedRectangle(rr, Ui.Brush(ctx, Ui.HoverCol));
                        ctx.DrawRoundedRectangle(rr, Ui.Brush(ctx, highlight ? Tokens.Accent : Ui.BorderCol), 1f);
                        Ui.DrawCellIcon(ctx, cell, cr, Tokens.Icon,
                                     new Color4(Ui.InkCol.R, Ui.InkCol.G, Ui.InkCol.B, dim ? 0.28f : 1f),
                                     highlight, Ui._host.State);
                        if (!orderOnly && !pinned && FullUi.CanUnpin(cell))
                            Ui._widgets.Text(ctx, "+", new RectF { MinX = cr.MaxX - 18f, MinY = cr.MinY + 2f, MaxX = cr.MaxX - 3f, MaxY = cr.MinY + 18f },
                                          12f, Ui.Brush(ctx, Ui.MutedCol));
                        if (!orderOnly && locked) Ui.DrawLockBadge(ctx, cr);
                    }
                    // 拖动换顺序：目标槽高亮 + 跟着指针的虚影（2026-12-01）
                    if (Ui._order.Dragging && Ui._order.PressCell > 0)
                    {
                        if (Ui._order.Drop >= 1 && Ui._order.Drop < Ui._order.Order.Length)
                        {
                            var tr0 = Ui.MoreChipRect(Ui._order.Order[Ui._order.Drop]);
                            ctx.DrawRoundedRectangle(
                                new RoundedRectangle(
                                    new Vortice.RawRectF(tr0.MinX, tr0.MinY, tr0.MaxX, tr0.MaxY),
                                    8f, 8f),
                                Ui.Brush(ctx, Tokens.Accent), 2f);
                        }
                        float side = MoreChipH;
                        var pr = new RectF
                        {
                            MinX = Ui._order.Pointer.X - side * 0.5f,
                            MinY = Ui._order.Pointer.Y - side * 0.5f,
                            MaxX = Ui._order.Pointer.X + side * 0.5f,
                            MaxY = Ui._order.Pointer.Y + side * 0.5f,
                        };
                        Ui.DrawCellIcon(ctx, Ui._order.PressCell, pr, Tokens.Icon,
                            new Color4(Ui.InkCol.R, Ui.InkCol.G, Ui.InkCol.B, 0.75f),
                            false, Ui._host.State);
                    }
                }
                else
                {
                    foreach (var kind in SettingsRows(cat))
                        for (int i = 0; i < Rows.Length; i++)
                            if (Rows[i].Kind == kind) { Ui.DrawMoreRow(ctx, i); break; }
                }
            }

            ctx.PopAxisAlignedClip();
            if (Ui._settingsFocusVisible) Ui.DrawSettingsFocusRing(ctx);
            Ui.DrawSettingsScrollbar(ctx);
        }

        protected override int HitCode(float x, float y)
        {
            int nav = Ui.SettingsNavAt(x, y);
            if (nav >= 0) return MoreHitSettingsNav + nav;

            // 滚动条在内容右侧的留白里（不在视口矩形内），要先判它。
            if (Ui.SettingsScrollMax() > 0.5f && Ui.SettingsScrollbarHitRect().Contains(x, y))
                return MoreHitSettingsScroll;

            // 右侧是一整页连续内容：先限制在视口里，再按滚动后的矩形命中。
            if (!Ui.SettingsViewportRect().Contains(x, y)) return MoreHitInside;

            if (!Ui.OrderIsDefault() && Ui.ResetOrderRect().Contains(x, y)) return MoreHitResetOrder;

            for (int i = 0; i < 3; i++)
                if (Ui.MoreProfileRect(i).Contains(x, y)) return MoreHitProfile + i;
            if (Ui.OrderGridShown)
                for (int oi = 1; oi < Ui._order.Order.Length; oi++)
                {
                    int cell = Ui._order.Order[oi];
                    if (FullUi.CanMoveChip(cell) && Ui.MoreChipRect(cell).Contains(x, y))
                        return MoreHitChip + cell;
                }

            for (int i = 0; i < Rows.Length; i++)
            {
                if (Rows[i].Kind == Row.AiApi && !Ui.IsSettingsCategoryVisible(SettingsCategory.Ai)) continue;
                if (Ui.MoreRowRect(i).Contains(x, y)) return MoreHitRow + i;
            }
            return MoreHitInside;
        }
    }

    private sealed class HelpPage : MorePageBase
    {
        public HelpPage(FullUi ui)
            : base(ui, "more.help", "使用说明", new PageSize(0f, ui.MoreHelpH()), canBack: true) { }

        public override void Render(ID2D1DeviceContext ctx, in PageFrame frame)
        {
            for (int i = 0; i < HelpTabCount; i++)
            {
                var tab = Ui.HelpTabRect(i);
                bool active = i == Ui._helpTab;
                bool hot = Ui._moreHover == HelpHitTabBase + i;
                var rr = new RoundedRectangle(
                    new Vortice.RawRectF(tab.MinX, tab.MinY, tab.MaxX, tab.MaxY), 11f, 11f);
                if (active) ctx.FillRoundedRectangle(rr, Ui.Brush(ctx, Tokens.Accent));
                else if (hot) ctx.FillRoundedRectangle(rr, Ui.Brush(ctx, Ui.HoverCol));
                ctx.DrawRoundedRectangle(rr, Ui.Brush(ctx, active ? Tokens.Accent : Ui.BorderCol), 1f);
                Ui._widgets.Text(ctx, HelpTabNames[i], tab, HelpTabFont,
                              Ui.Brush(ctx, active ? Tokens.AccentInk : Ui.InkCol));
            }

            var viewport = Ui.HelpViewportRect();
            Ui._helpScroll = Math.Clamp(Ui._helpScroll, 0f, Ui.HelpMaxScroll());
            ctx.PushAxisAlignedClip(
                new Vortice.RawRectF(viewport.MinX, viewport.MinY, viewport.MaxX, viewport.MaxY),
                AntialiasMode.Aliased);
            var content = Ui.HelpFullContentRect();
            switch (Ui._helpTab)
            {
                case 0: Ui.DrawHelpQuick(ctx, content); break;
                case 1: Ui.DrawHelpGestures(ctx, content); break;
                default: Ui.DrawHelpShortcuts(ctx, content); break;
            }
            ctx.PopAxisAlignedClip();

            // 内容超过视口时，右侧给一条很轻的滚动提示；不抢面板内容。
            float maxScroll = Ui.HelpMaxScroll();
            if (maxScroll > 0.5f)
            {
                float trackX = viewport.MaxX + 5f;
                float h = viewport.MaxY - viewport.MinY;
                float thumbH = MathF.Max(28f, h * h / (h + maxScroll));
                float t = maxScroll <= 0.01f ? 0f : Ui._helpScroll / maxScroll;
                float top = viewport.MinY + (h - thumbH) * t;
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(trackX, top, trackX + 3f, top + thumbH), 1.5f, 1.5f),
                    Ui.Brush(ctx, Ui._dark ? new Color4(1f, 1f, 1f, 0.28f) : new Color4(0f, 0f, 0f, 0.22f)));
            }
        }

        protected override int HitCode(float x, float y)
        {
            for (int i = 0; i < HelpTabCount; i++)
                if (Ui.HelpTabRect(i).Contains(x, y)) return HelpHitTabBase + i;
            return MoreHitInside;
        }
    }

    private sealed class LogPage : MorePageBase
    {
        public LogPage(FullUi ui)
            : base(ui, "more.log", "日志与反馈", new PageSize(0f, ui.MoreLogH()), canBack: true) { }

        public override void Render(ID2D1DeviceContext ctx, in PageFrame frame)
        {
            var st = Ui._host?.State;
            string note = st?.LogNote ?? "";
            bool editing = st?.LogNoteEditing ?? false;

            Ui._widgets.Text(ctx, "刚才遇到了什么问题？（选填）",
                new RectF
                {
                    MinX = Ui.MoreLeftX(), MinY = Ui.MoreHeaderRect().MaxY + 6f,
                    MaxX = Ui.LogLeftRight(), MaxY = Ui.MoreHeaderRect().MaxY + 26f,
                },
                12.5f, Ui.Brush(ctx, Ui.MutedCol), center: false);

            var nr = Ui.LogNoteRect();
            var nrr = new RoundedRectangle(new Vortice.RawRectF(nr.MinX, nr.MinY, nr.MaxX, nr.MaxY), 10f, 10f);
            ctx.FillRoundedRectangle(nrr, Ui.Brush(ctx, Ui.HoverCol));
            ctx.DrawRoundedRectangle(nrr,
                Ui.Brush(ctx, editing || Ui._moreHover == MoreHitLogNote ? Tokens.Accent : Ui.BorderCol),
                editing ? 1.6f : 1f);
            string noteText = editing
                ? "正在输入…（回车确认 / Esc 取消）"
                : (note.Length > 0 ? note : "例如：清屏后屏幕底部还剩一条黑线");
            Ui._widgets.TextLeftMiddle(ctx, noteText,
                new RectF { MinX = nr.MinX + 12f, MinY = nr.MinY, MaxX = nr.MaxX - 12f, MaxY = nr.MaxY },
                13.5f, Ui.Brush(ctx, note.Length > 0 || editing ? Ui.InkCol : Ui.MutedCol));

            string scope = Ui._logIncludeOlder
                ? "将上传：最多 4 份运行日志（≤8MB）、环境摘要、这段描述。"
                : "将上传：最近 2 份运行日志（≤4MB）、环境摘要、这段描述。";
            if (st?.LogUploadConsentOn != true) scope += " 首次上传会先征求同意。";
            Ui._widgets.TextLeftMiddle(ctx, scope, Ui.LogScopeRect(), 11f, Ui.Brush(ctx, Ui.MutedCol));

            var tr = Ui.LogToggleRect();
            Ui._widgets.TextLeftMiddle(ctx, "包含更早日志（最多 4 份 / 8MB）",
                new RectF { MinX = tr.MinX, MinY = tr.MinY, MaxX = tr.MaxX - MoreSwitchW - 12f, MaxY = tr.MaxY },
                12.5f, Ui.Brush(ctx, Ui.InkCol));
            var sw = new RectF
            {
                MinX = tr.MaxX - MoreSwitchW,
                MinY = tr.MinY + (tr.MaxY - tr.MinY - MoreSwitchH) * 0.5f,
                MaxX = tr.MaxX,
                MaxY = tr.MinY + (tr.MaxY - tr.MinY - MoreSwitchH) * 0.5f + MoreSwitchH,
            };
            Ui.DrawSwitch(ctx, sw, Ui._logIncludeOlder);

            var ur = Ui.LogUploadRect();
            var urr = new RoundedRectangle(new Vortice.RawRectF(ur.MinX, ur.MinY, ur.MaxX, ur.MaxY), 10f, 10f);
            ctx.FillRoundedRectangle(urr, Ui.Brush(ctx, Tokens.Accent));
            Ui._widgets.Text(ctx, "上传日志", ur, 14f, Ui.Brush(ctx, Tokens.AccentInk));

            var er = Ui.LogExportRect();
            var err = new RoundedRectangle(new Vortice.RawRectF(er.MinX, er.MinY, er.MaxX, er.MaxY), 10f, 10f);
            ctx.DrawRoundedRectangle(err,
                Ui.Brush(ctx, Ui._moreHover == MoreHitLogExport ? Tokens.Accent : Ui.BorderCol), 1f);
            Ui._widgets.Text(ctx, "只导出 zip", er, 12.5f,
                Ui.Brush(ctx, Ui._moreHover == MoreHitLogExport ? Tokens.Accent : Ui.InkCol));

            string status = !string.IsNullOrEmpty(Ui._hubHint) ? Ui._hubHint
                          : !string.IsNullOrEmpty(st?.InkStatus) ? (st?.InkStatus ?? "")
                          : "日志不会自动上传；上传成功后会显示编号。";
            Ui._widgets.TextLeftMiddle(ctx, status,
                new RectF
                {
                    MinX = Ui.MoreLeftX(), MinY = ur.MaxY + 10f,
                    MaxX = Ui.LogLeftRight(), MaxY = ur.MaxY + 10f + MoreStatusH,
                },
                11f, Ui.Brush(ctx, Ui.MutedCol));

            // 右侧二维码卡片（2026-11-03）：一直可见，学生拿手机就能扫；点它整屏放大。
            Ui.DrawLogQrCard(ctx);

            // 加群反馈（2026-11-03）：整行可点，点一下把群号复制走——触摸屏不用手抄。
            var gr = Ui.LogGroupRect();
            var grr = new RoundedRectangle(new Vortice.RawRectF(gr.MinX, gr.MinY, gr.MaxX, gr.MaxY), 10f, 10f);
            bool groupHover = Ui._moreHover == MoreHitLogGroup;
            bool urlHover = Ui._moreHover == MoreHitLogGroupUrl;
            bool anyHover = groupHover || urlHover;
            ctx.FillRoundedRectangle(grr, Ui.Brush(ctx, Ui.HoverCol));
            ctx.DrawRoundedRectangle(grr, Ui.Brush(ctx, anyHover ? Tokens.Accent : Ui.BorderCol),
                                     anyHover ? 1.5f : 1f);
            var cr = Ui.LogGroupCopyRect();
            var lr = Ui.LogGroupUrlRect();
            Ui._widgets.TextLeftMiddle(ctx, $"遇到问题？加 QQ 群 {ProductInfo.FeedbackQQGroup}",
                new RectF { MinX = gr.MinX + 12f, MinY = gr.MinY, MaxX = cr.MinX - 10f, MaxY = gr.MaxY },
                12.5f, Ui.Brush(ctx, Ui.InkCol));
            Ui._widgets.Text(ctx, "复制群号", cr, 11.5f,
                          Ui.Brush(ctx, groupHover ? Tokens.Accent : Ui.MutedCol));
            Ui._widgets.Text(ctx, "复制链接", lr, 11.5f,
                          Ui.Brush(ctx, urlHover ? Tokens.Accent : Ui.MutedCol));
        }

        protected override int HitCode(float x, float y)
        {
            if (Ui.LogNoteRect().Contains(x, y)) return MoreHitLogNote;
            if (Ui.LogUploadRect().Contains(x, y)) return MoreHitLogUpload;
            if (Ui.LogExportRect().Contains(x, y)) return MoreHitLogExport;
            if (Ui.LogToggleRect().Contains(x, y)) return MoreHitLogOlder;
            if (Ui.LogQrCardRect().Contains(x, y)) return MoreHitLogQr;
            if (Ui.LogGroupUrlRect().Contains(x, y)) return MoreHitLogGroupUrl;
            if (Ui.LogGroupRect().Contains(x, y)) return MoreHitLogGroup;
            return MoreHitInside;
        }
    }

    private sealed class ApiPage : MorePageBase
    {
        public ApiPage(FullUi ui)
            : base(ui, "more.api", "AI 服务", new PageSize(0f, ui.MoreApiH()), canBack: true) { }

        public override void Render(ID2D1DeviceContext ctx, in PageFrame frame)
            => Ui.DrawApiPage(ctx);

        protected override int HitCode(float x, float y) => Ui.ApiHitAt(x, y);
    }

    /// <summary>
    /// 「最近文档」页（2026-11-16）：三组（PDF/图片、PPT、板书），每组最多 4 条；
    /// 空组保留组头 + 一行「暂无」，三组全空给居中空态。点一行 = 关面板并打开。
    /// 几何/数据/绘制都在 FullUi.MorePanel.cs（纯格式化 + 列表缓存那一块）。
    /// </summary>
    private sealed class RecentPage : MorePageBase
    {
        public RecentPage(FullUi ui)
            : base(ui, "more.recent", "最近文档", new PageSize(0f, ui.MoreRecentPageH()), canBack: true) { }

        /// <summary>条数变了（打开过文档 / 历史新增）高度跟着变：每次布局都重新问。</summary>
        public override PageSize PreferredSize => new PageSize(0f, Ui.MoreRecentPageH());

        public override void Render(ID2D1DeviceContext ctx, in PageFrame frame) => Ui.DrawRecentPage(ctx);

        protected override int HitCode(float x, float y)
        {
            for (int s = 0; s < RecentPageGroups; s++)
            {
                int n = Ui.RecentPageClickableCount(s);   // 只认真画出来、有内容的行；「暂无」不可点
                for (int i = 0; i < n; i++)
                    if (Ui.RecentPageRowRect(s, i).Contains(x, y))
                        return MoreHitRecentPageRow + s * RecentPageMax + i;
            }
            return MoreHitInside;
        }
    }

    // ---- 压感曲线子页（2026-12-12）----------------------------------------
    //
    // 入口：设置 → 书写 →「压感曲线…」。三行滑条 + 实时预览 + 三个预设。
    // 旧笔迹按新曲线一起重画（用户 2026-12-12 确认）；滑条拖动时只更新预览，
    // **松手才提交给引擎**，避免拖一次把整块板反复作废。

    private const int MoreHitPressureBase = 360;        // 360..362：轻写 / 重写 / 曲线
    private const int MoreHitPressurePresetBase = 363;  // 363..365：标准 / 轻写 / 重写

    private float _pressureMin = 0.22f, _pressureMax = 2.00f, _pressureGamma = 1.00f;
    private int _pressureDrag = -1;

    private float MorePressureH() => 404f;
    private float PressureTop() => MoreHeaderRect().MaxY + 18f;

    private RectF PressurePreviewRect()
    {
        float top = PressureTop();
        return new RectF
        {
            MinX = MoreLeftX(), MinY = top,
            MaxX = MoreLeftX() + MoreContentW(), MaxY = top + 88f,
        };
    }

    private RectF PressureSliderRow(int i)
    {
        float y = PressurePreviewRect().MaxY + 22f + i * 46f;
        return new RectF
        {
            MinX = MoreLeftX(), MinY = y,
            MaxX = MoreLeftX() + MoreContentW(), MaxY = y + 38f,
        };
    }

    private RectF PressureLabelRect(int i) => new()
    {
        MinX = PressureSliderRow(i).MinX, MinY = PressureSliderRow(i).MinY,
        MaxX = PressureSliderRow(i).MinX + 92f, MaxY = PressureSliderRow(i).MaxY,
    };

    private RectF PressureSliderRect(int i) => new()
    {
        MinX = PressureSliderRow(i).MinX + 100f, MinY = PressureSliderRow(i).MinY + 8f,
        MaxX = PressureSliderRow(i).MaxX - 58f, MaxY = PressureSliderRow(i).MaxY - 8f,
    };

    private RectF PressureValueRect(int i) => new()
    {
        MinX = PressureSliderRow(i).MaxX - 52f, MinY = PressureSliderRow(i).MinY,
        MaxX = PressureSliderRow(i).MaxX, MaxY = PressureSliderRow(i).MaxY,
    };

    private RectF PressurePresetRect(int i)
    {
        float y = PressureSliderRow(2).MaxY + 12f;
        float w = 88f, gap = 10f;
        float x = MoreLeftX() + i * (w + gap);
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + 34f };
    }

    private static (float Min, float Max, float Gamma) PressurePreset(int i) => i switch
    {
        1 => (0.18f, 1.50f, 0.90f),     // 轻写
        2 => (0.22f, 1.30f, 0.80f),     // 重写
        _ => (0.22f, 2.00f, 1.00f),     // 标准
    };

    private float PressureT(int i)
    {
        float v = i == 0 ? _pressureMin : i == 1 ? _pressureMax : _pressureGamma;
        return i switch
        {
            0 => Math.Clamp((v - 0.10f) / 0.90f, 0f, 1f),
            1 => Math.Clamp((v - 1.00f) / 2.00f, 0f, 1f),
            _ => Math.Clamp((v - 0.20f) / 2.80f, 0f, 1f),
        };
    }

    private void EnterPressurePage()
    {
        _pressureMin = Math.Clamp(_host.State.PressureMin, 0.10f, 1.00f);
        _pressureMax = Math.Clamp(_host.State.PressureMax, 1.00f, 3.00f);
        _pressureGamma = Math.Clamp(_host.State.PressureGamma, 0.20f, 3.00f);
        _pressureDrag = -1;
        Invalidate();
    }

    private void PressureSetFromX(float x, int i)
    {
        var box = PressureSliderRect(i);
        float left = box.MinX + Tokens.SliderKnob * 0.5f;
        float right = box.MaxX - Tokens.SliderKnob * 0.5f;
        float t = Math.Clamp((x - left) / MathF.Max(1f, right - left), 0f, 1f);
        if (i == 0) _pressureMin = 0.10f + 0.90f * t;
        else if (i == 1) _pressureMax = 1.00f + 2.00f * t;
        else _pressureGamma = 0.20f + 2.80f * t;
        if (_pressureMax < _pressureMin + 0.05f) _pressureMax = _pressureMin + 0.05f;
        Invalidate();
    }

    private void PressureApply()
    {
        if (_host == null) return;
        _host.Commands.SetPressureCurve(_pressureMin, _pressureMax, _pressureGamma);
    }

    private int PressureHitAt(float x, float y)
    {
        for (int i = 0; i < 3; i++)
            if (Widgets.SliderHit(PressureSliderRect(i)).Contains(x, y))
                return MoreHitPressureBase + i;
        for (int i = 0; i < 3; i++)
            if (PressurePresetRect(i).Contains(x, y)) return MoreHitPressurePresetBase + i;
        return MoreHitInside;
    }

    private void PressurePointerDown(int hit, float x, float y)
    {
        if (hit >= MoreHitPressureBase && hit < MoreHitPressureBase + 3)
        {
            _pressureDrag = hit - MoreHitPressureBase;
            PressureSetFromX(x, _pressureDrag);
            return;
        }
        if (hit >= MoreHitPressurePresetBase && hit < MoreHitPressurePresetBase + 3)
        {
            var (pmin, pmax, pg) = PressurePreset(hit - MoreHitPressurePresetBase);
            _pressureMin = pmin; _pressureMax = pmax; _pressureGamma = pg;
            PressureApply();
            Invalidate();
        }
    }

    private void PressurePointerMove(float x, float y)
    {
        if (_pressureDrag >= 0) PressureSetFromX(x, _pressureDrag);
    }

    private void PressurePointerUp()
    {
        if (_pressureDrag < 0) return;
        _pressureDrag = -1;
        PressureApply();
        Invalidate();
    }

    private float PressurePreviewFactor(float p)
    {
        float t = Math.Clamp(p, 0f, 1f);
        if (_pressureGamma != 1f) t = MathF.Pow(t, _pressureGamma);
        return Math.Clamp(_pressureMax * t, _pressureMin, _pressureMax);
    }

    private void DrawPressurePage(ID2D1DeviceContext ctx)
    {
        var ink = InkCol;
        var muted = MutedCol;
        var accent = Tokens.Accent;

        // 预览卡：三条示例线（轻 / 中 / 重），宽度就是当前曲线换算出来的。
        var pv = PressurePreviewRect();
        var rr = new RoundedRectangle(new Vortice.RawRectF(pv.MinX, pv.MinY, pv.MaxX, pv.MaxY), 10f, 10f);
        ctx.FillRoundedRectangle(rr, Brush(ctx, _dark ? Tokens.PopoverPanelDark : Tokens.PopoverPanelLight));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, BorderCol), 1f);

        float[] ps = { 0.15f, 0.50f, 1.00f };
        string[] labels = { "轻", "中", "重" };
        for (int i = 0; i < 3; i++)
        {
            float y = pv.MinY + 22f + i * 22f;
            float w = MathF.Max(1f, 5f * PressurePreviewFactor(ps[i]));
            _widgets.Text(ctx, labels[i], new RectF
            {
                MinX = pv.MinX + 14f, MinY = y - 10f,
                MaxX = pv.MinX + 36f, MaxY = y + 10f,
            }, 11.5f, Brush(ctx, muted), center: false);
            ctx.DrawLine(new Vector2(pv.MinX + 44f, y),
                         new Vector2(pv.MaxX - 18f, y),
                         Brush(ctx, ink), w);
        }

        string[] names = { "轻写粗细", "重写粗细", "曲线" };
        for (int i = 0; i < 3; i++)
        {
            _widgets.Text(ctx, names[i], PressureLabelRect(i), 11.5f, Brush(ctx, ink), center: false);
            _widgets.Slider(ctx, PressureSliderRect(i), PressureT(i),
                            Brush(ctx, muted), Brush(ctx, accent), Brush(ctx, ink));
            string val = i == 0 ? _pressureMin.ToString("F2")
                       : i == 1 ? _pressureMax.ToString("F2")
                       : _pressureGamma.ToString("F2");
            _widgets.Text(ctx, val, PressureValueRect(i), 11.5f, Brush(ctx, ink));
        }

        string[] presets = { "标准", "轻写", "重写" };
        for (int i = 0; i < 3; i++)
        {
            var r = PressurePresetRect(i);
            var (pmin, pmax, pg) = PressurePreset(i);
            bool active = MathF.Abs(_pressureMin - pmin) < 0.005f
                       && MathF.Abs(_pressureMax - pmax) < 0.005f
                       && MathF.Abs(_pressureGamma - pg) < 0.005f;
            var pr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f);
            if (active) ctx.FillRoundedRectangle(pr, Brush(ctx, accent));
            ctx.DrawRoundedRectangle(pr, Brush(ctx, active ? accent : BorderCol), 1f);
            _widgets.Text(ctx, presets[i], r, 11.5f,
                          Brush(ctx, active ? Tokens.AccentInk : ink));
        }

        _widgets.Text(ctx, "调整后整块板上的压感笔迹一起变；松手生效",
            new RectF
            {
                MinX = MoreLeftX(), MinY = PressurePresetRect(0).MaxY + 12f,
                MaxX = MoreLeftX() + MoreContentW(), MaxY = PressurePresetRect(0).MaxY + 34f,
            }, 10.5f, Brush(ctx, muted), center: false);
    }

    private sealed class PressurePage : MorePageBase
    {
        public PressurePage(FullUi ui)
            : base(ui, "more.pressure", "压感曲线", new PageSize(0f, ui.MorePressureH()), canBack: true) { }

        public override void OnEnter(PageContext ctx) => Ui.EnterPressurePage();
        public override void OnLeave(PageLeaveReason reason, PageResult result) => Ui.PressureApply();

        public override void Render(ID2D1DeviceContext ctx, in PageFrame frame)
            => Ui.DrawPressurePage(ctx);

        protected override int HitCode(float x, float y) => Ui.PressureHitAt(x, y);
    }
}

