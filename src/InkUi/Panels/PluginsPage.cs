// [职责] 「更多 → 插件与组件」独立页面：展示清单、在线下载、离线导入与卸载。

using InkEngine;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkUi;

internal sealed class PluginsPage : IPage
{
    private readonly FullUi _ui;
    private float _scroll;
    private int _hoverHit = -1;
    private int _pressHit = -1;

    private const float RowH = 74f;
    private const float RowGap = 10f;
    private const float FooterH = 62f;
    private const float BtnW = 84f;
    private const float BtnH = 30f;

    private const int HitRefresh = 1;
    private const int HitImport = 2;
    private const int HitPrimaryBase = 100;
    private const int HitUninstallBase = 200;

    public PluginsPage(FullUi ui) => _ui = ui;

    public string Id => "more.plugins";
    public string Title => "插件与组件";
    public PageSize PreferredSize => new(0f, CalcPreferredHeight());
    public bool CanBack => true;
    public bool Modal => true;
    public bool IsAnimating => false;

    public void OnEnter(PageContext ctx)
    {
        _scroll = 0f;
        _hoverHit = -1;
        _pressHit = -1;
    }

    public void OnLeave(PageLeaveReason reason, PageResult result) { }
    public void OnPause() { }
    public void OnResume() { }
    public void Layout(in PageFrame frame) { }
    public PageHit HitTest(float x, float y) => PageHit.None;
    public bool Key(int vk, bool ctrl, bool shift, bool alt, bool repeat) => false;

    public void Render(ID2D1DeviceContext ctx, in PageFrame frame)
    {
        var items = Items;
        var vp = ViewportRect();
        _scroll = Math.Clamp(_scroll, 0f, MaxScroll(items.Count, vp));

        ctx.PushAxisAlignedClip(new Vortice.RawRectF(vp.MinX, vp.MinY, vp.MaxX, vp.MaxY), AntialiasMode.Aliased);
        if (items.Count == 0)
        {
            _ui.UiWidgets.Text(ctx, "暂无可用插件，可点击下方「刷新清单」或「导入离线包」", vp, 12.5f,
                _ui.UiBrush(ctx, _ui.UiMutedCol));
        }
        else
        {
            for (int i = 0; i < items.Count; i++)
            {
                var r = CardRect(i, vp);
                if (r.MaxY < vp.MinY || r.MinY > vp.MaxY) continue;
                DrawCard(ctx, i, items[i], r);
            }
        }
        ctx.PopAxisAlignedClip();

        DrawFooter(ctx);
    }

    private void DrawCard(ID2D1DeviceContext ctx, int index, PluginUiItem item, in RectF r)
    {
        var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 10f, 10f);
        ctx.FillRoundedRectangle(rr, _ui.UiBrush(ctx, _ui.UiHoverCol));
        ctx.DrawRoundedRectangle(rr, _ui.UiBrush(ctx, _ui.UiBorderCol), 1f);

        bool hasSecondary = item.Status == 1 && item.CanLaunch && !item.IsPortable;
        float buttonsLeft = PrimaryBtnRect(r).MinX - (hasSecondary ? BtnW + 8f : 0f) - 12f;

        string head = $"{item.Name}  [{item.KindLabel}]";
        if (!string.IsNullOrEmpty(item.Version)) head += $"  v{item.Version}";
        if (!string.IsNullOrEmpty(item.SizeText)) head += $"  · {item.SizeText}";
        _ui.UiWidgets.TextLeftMiddle(ctx, head,
            new RectF { MinX = r.MinX + 12f, MinY = r.MinY + 6f, MaxX = buttonsLeft, MaxY = r.MinY + 28f },
            13f, _ui.UiBrush(ctx, _ui.UiInkCol));

        _ui.UiWidgets.TextLeftMiddle(ctx, item.Description,
            new RectF { MinX = r.MinX + 12f, MinY = r.MinY + 27f, MaxX = buttonsLeft, MaxY = r.MinY + 47f },
            11f, _ui.UiBrush(ctx, _ui.UiMutedCol));

        Color4 statusCol = item.Status == 5
            ? new Color4(0.85f, 0.25f, 0.25f, 1f)
            : (item.Status == 1 ? Tokens.Accent : _ui.UiMutedCol);
        _ui.UiWidgets.TextLeftMiddle(ctx, item.StatusText,
            new RectF { MinX = r.MinX + 12f, MinY = r.MinY + 47f, MaxX = buttonsLeft, MaxY = r.MaxY - 4f },
            11f, _ui.UiBrush(ctx, statusCol));

        var pRect = PrimaryBtnRect(r);
        if (item.Status == 1 && item.CanLaunch)
        {
            DrawButton(ctx, pRect, "打开", HitPrimaryBase + index, primary: true, enabled: true);
            if (!item.IsPortable)
                DrawButton(ctx, SecondaryBtnRect(r), "卸载", HitUninstallBase + index, primary: false, enabled: true);
        }
        else if (item.Status == 1)
        {
            if (item.IsPortable)
                DrawButton(ctx, pRect, "便携版", -1, primary: false, enabled: false);
            else
                DrawButton(ctx, pRect, "卸载", HitUninstallBase + index, primary: false, enabled: true);
        }
        else if (item.Status == 3 || item.Status == 4)
        {
            DrawButton(ctx, pRect, "安装中…", -1, primary: false, enabled: false);
        }
        else
        {
            string label = !item.CanInstall
                ? "不兼容"
                : (item.Status == 2 ? "更新" : (item.Status == 5 ? "重试" : "下载安装"));
            DrawButton(ctx, pRect, label, item.CanInstall ? HitPrimaryBase + index : -1,
                primary: item.CanInstall, enabled: item.CanInstall);
        }
    }

    private void DrawFooter(ID2D1DeviceContext ctx)
    {
        var refRect = RefreshBtnRect();
        var impRect = ImportBtnRect();
        DrawButton(ctx, refRect, "刷新清单", HitRefresh, primary: false, enabled: true);
        DrawButton(ctx, impRect, "导入离线包 (.zip)", HitImport, primary: false, enabled: true);

        string notice = _ui.UiHostRef?.State.PluginNotice ?? "";
        if (string.IsNullOrEmpty(notice))
            notice = "更新写入当前生效目录；绿色版放同级 plugins\\，同版本便携优先";
        _ui.UiWidgets.TextLeftMiddle(ctx, notice, NoticeRect(), 11f, _ui.UiBrush(ctx, _ui.UiMutedCol));
    }

    private void DrawButton(ID2D1DeviceContext ctx, in RectF r, string text, int hitCode, bool primary, bool enabled)
    {
        var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f);
        bool hot = enabled && hitCode >= 0 && _hoverHit == hitCode;
        if (primary)
        {
            ctx.FillRoundedRectangle(rr, _ui.UiBrush(ctx, Tokens.Accent));
            _ui.UiWidgets.Text(ctx, text, r, 12f, _ui.UiBrush(ctx, Tokens.AccentInk));
            return;
        }
        if (hot) ctx.FillRoundedRectangle(rr, _ui.UiBrush(ctx, _ui.UiHoverCol));
        ctx.DrawRoundedRectangle(rr, _ui.UiBrush(ctx, hot ? Tokens.Accent : _ui.UiBorderCol), 1f);
        Color4 ink = enabled ? _ui.UiInkCol : new Color4(_ui.UiMutedCol.R, _ui.UiMutedCol.G, _ui.UiMutedCol.B, 0.5f);
        _ui.UiWidgets.Text(ctx, text, r, 12f, _ui.UiBrush(ctx, ink));
    }

    public bool PointerDown(in UiPointerEvent e)
    {
        _pressHit = HitAt(e.X, e.Y);
        _ui.UiInvalidate();
        return true;
    }

    public bool PointerMove(in UiPointerEvent e)
    {
        int h = HitAt(e.X, e.Y);
        if (h != _hoverHit)
        {
            _hoverHit = h;
            _ui.UiInvalidate();
        }
        return true;
    }

    public bool PointerUp(in UiPointerEvent e)
    {
        int hit = HitAt(e.X, e.Y);
        int pressed = _pressHit;
        _pressHit = -1;
        if (pressed >= 0 && hit == pressed)
            Activate(pressed);
        _ui.UiInvalidate();
        return true;
    }

    public bool Wheel(float x, float y, int delta)
    {
        var vp = ViewportRect();
        if (!vp.Contains(x, y)) return true;
        float max = MaxScroll(Items.Count, vp);
        _scroll = Math.Clamp(_scroll - delta / 120f * 36f, 0f, max);
        _ui.UiInvalidate();
        return true;
    }

    private void Activate(int hit)
    {
        var cmds = _ui.UiHostRef?.Commands;
        if (cmds == null) return;
        if (hit == HitRefresh) { cmds.RefreshPlugins(); return; }
        if (hit == HitImport) { cmds.ImportPluginZip(); return; }

        var items = Items;
        if (hit >= HitPrimaryBase && hit < HitPrimaryBase + items.Count)
        {
            var item = items[hit - HitPrimaryBase];
            if (item.Status == 1 && item.CanLaunch) cmds.LaunchPlugin(item.Id);
            else if (item.CanInstall && item.Status != 1 && item.Status != 3 && item.Status != 4)
                cmds.InstallPlugin(item.Id);
            return;
        }
        if (hit >= HitUninstallBase && hit < HitUninstallBase + items.Count)
        {
            var item = items[hit - HitUninstallBase];
            if (item.Status == 1 && !item.IsPortable) cmds.UninstallPlugin(item.Id);
        }
    }

    private int HitAt(float x, float y)
    {
        if (RefreshBtnRect().Contains(x, y)) return HitRefresh;
        if (ImportBtnRect().Contains(x, y)) return HitImport;

        var items = Items;
        var vp = ViewportRect();
        if (!vp.Contains(x, y)) return -1;
        for (int i = 0; i < items.Count; i++)
        {
            var r = CardRect(i, vp);
            if (r.MaxY < vp.MinY || r.MinY > vp.MaxY) continue;
            var item = items[i];
            if (item.Status == 1 && item.CanLaunch)
            {
                if (PrimaryBtnRect(r).Contains(x, y)) return HitPrimaryBase + i;
                if (!item.IsPortable && SecondaryBtnRect(r).Contains(x, y)) return HitUninstallBase + i;
            }
            else if (item.Status == 1 && !item.IsPortable)
            {
                if (PrimaryBtnRect(r).Contains(x, y)) return HitUninstallBase + i;
            }
            else if (item.Status != 1 && item.Status != 3 && item.Status != 4)
            {
                if (item.CanInstall && PrimaryBtnRect(r).Contains(x, y)) return HitPrimaryBase + i;
            }
        }
        return -1;
    }

    private IReadOnlyList<PluginUiItem> Items
        => _ui.UiHostRef?.State.Plugins ?? Array.Empty<PluginUiItem>();

    private float CalcPreferredHeight()
    {
        int count = Math.Clamp(Items.Count, 1, 4);
        return 20f * 2f + 44f + 10f + count * RowH + Math.Max(0, count - 1) * RowGap + FooterH + 14f;
    }

    private RectF ViewportRect()
    {
        var mr = _ui.UiMoreRect();
        var hr = _ui.UiMoreHeaderRect();
        return new RectF
        {
            MinX = _ui.UiMoreLeftX(),
            MinY = hr.MaxY + 10f,
            MaxX = _ui.UiMoreLeftX() + _ui.UiMoreContentW(),
            MaxY = mr.MaxY - 20f - FooterH,
        };
    }

    private RectF CardRect(int i, in RectF vp)
    {
        float y = vp.MinY + i * (RowH + RowGap) - _scroll;
        return new RectF { MinX = vp.MinX, MinY = y, MaxX = vp.MaxX, MaxY = y + RowH };
    }

    private static RectF PrimaryBtnRect(in RectF card) => new()
    {
        MinX = card.MaxX - 12f - BtnW,
        MinY = card.MinY + (card.MaxY - card.MinY - BtnH) * 0.5f,
        MaxX = card.MaxX - 12f,
        MaxY = card.MinY + (card.MaxY - card.MinY - BtnH) * 0.5f + BtnH,
    };

    private static RectF SecondaryBtnRect(in RectF card) => new()
    {
        MinX = card.MaxX - 12f - BtnW * 2f - 8f,
        MinY = card.MinY + (card.MaxY - card.MinY - BtnH) * 0.5f,
        MaxX = card.MaxX - 12f - BtnW - 8f,
        MaxY = card.MinY + (card.MaxY - card.MinY - BtnH) * 0.5f + BtnH,
    };

    private RectF RefreshBtnRect()
    {
        var mr = _ui.UiMoreRect();
        float y = mr.MaxY - 20f - BtnH - 22f;
        return new RectF { MinX = _ui.UiMoreLeftX(), MinY = y, MaxX = _ui.UiMoreLeftX() + 92f, MaxY = y + BtnH };
    }

    private RectF ImportBtnRect()
    {
        var rf = RefreshBtnRect();
        return new RectF { MinX = rf.MaxX + 10f, MinY = rf.MinY, MaxX = rf.MaxX + 150f, MaxY = rf.MaxY };
    }

    private RectF NoticeRect()
    {
        var mr = _ui.UiMoreRect();
        return new RectF
        {
            MinX = _ui.UiMoreLeftX(),
            MinY = mr.MaxY - 20f - 18f,
            MaxX = _ui.UiMoreLeftX() + _ui.UiMoreContentW(),
            MaxY = mr.MaxY - 20f,
        };
    }

    private static float MaxScroll(int count, in RectF vp)
    {
        float content = count <= 0 ? 0f : count * RowH + (count - 1) * RowGap;
        return MathF.Max(0f, content - (vp.MaxY - vp.MinY));
    }
}
