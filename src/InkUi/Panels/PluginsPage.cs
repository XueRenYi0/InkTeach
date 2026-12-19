// [职责] 「更多 → 组件」独立页面：只读展示预装组件状态（10.5.3 起全量发布，取消下载/导入/卸载）。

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

    private const int HitPrimaryBase = 100;

    public PluginsPage(FullUi ui) => _ui = ui;

    public string Id => "more.plugins";
    public string Title => "组件";
    public PageSize PreferredSize => new(0f, CalcPreferredHeight());
    public bool CanBack => true;
    public bool Modal => true;
    public bool IsAnimating => false;

    public void OnEnter(PageContext ctx)
    {
        _scroll = 0f;
        _hoverHit = -1;
        _pressHit = -1;
        // 只读页：进入时重扫一次**本地**组件状态（用户可能手工删过 plugins\ 下的目录）。
        // 不调用 RefreshPlugins()：那会联网拉插件清单，10.5.3 起用户侧不再需要插件下载。
        _ui.UiHostRef?.Commands.RescanPlugins();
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
            _ui.UiWidgets.Text(ctx, "组件信息暂不可用；重新启动 InkTeach 后再看", vp, 12.5f,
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

        float buttonsLeft = PrimaryBtnRect(r).MinX - 12f;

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
        }
        else if (item.Status == 1)
        {
            DrawButton(ctx, pRect, item.KindLabel == "内置" ? "已内置" : "已预装", -1, primary: false, enabled: false);
        }
        else if (item.Status == 3 || item.Status == 4)
        {
            DrawButton(ctx, pRect, "安装中…", -1, primary: false, enabled: false);
        }
        else
        {
            DrawButton(ctx, pRect, "需重装", -1, primary: false, enabled: false);
        }
    }

    private void DrawFooter(ID2D1DeviceContext ctx)
    {
        string notice = _ui.UiHostRef?.State.PluginNotice ?? "";
        if (string.IsNullOrEmpty(notice))
            notice = "组件已随安装包预装，无需下载；若显示“需重装”，请重新运行安装包覆盖安装。";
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

        var items = Items;
        if (hit >= HitPrimaryBase && hit < HitPrimaryBase + items.Count)
        {
            var item = items[hit - HitPrimaryBase];
            if (item.Status == 1 && item.CanLaunch) cmds.LaunchPlugin(item.Id);
        }
    }

    private int HitAt(float x, float y)
    {
        var items = Items;
        var vp = ViewportRect();
        if (!vp.Contains(x, y)) return -1;
        for (int i = 0; i < items.Count; i++)
        {
            var r = CardRect(i, vp);
            if (r.MaxY < vp.MinY || r.MinY > vp.MaxY) continue;
            var item = items[i];
            if (item.Status == 1 && item.CanLaunch && PrimaryBtnRect(r).Contains(x, y))
                return HitPrimaryBase + i;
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
