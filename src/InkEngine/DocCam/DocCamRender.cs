// [职责] 内嵌视频展台的希沃大屏高对比 Direct2D 渲染器：实时多屏画面底图、贴底三段条（与主条间隔 20dp）、白色设置浮窗与右侧全高抽屉。

using System.Numerics;
using System.Runtime.InteropServices;
using InkLocalization;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed class DocCamRender
{
    /// <summary>相册卡片缩略图的最长边（1280 宽的抽屉里卡片只有 ~280×104，512 足够清）。</summary>
    public const int ThumbSide = 512;

    /// <summary>右侧抽屉的宽度（逻辑像素）。背景裁画面 / 画抽屉共用一个值，别各写一份。</summary>
    public const float DrawerWidthLogical = 280f;

    private static readonly Color4 CanvasBg = new(0.20f, 0.20f, 0.20f, 1f);
    /// <summary>底栏三段白条的底色：和主界面 `Tokens.PanelLight` 同一份（0.984 / 0.94 透明）。</summary>
    private static readonly Color4 DockBg = new(0.984f, 0.984f, 0.992f, 0.94f);
    private static readonly Color4 DockBorder = new(0.78f, 0.80f, 0.84f, 1f);
    private static readonly Color4 DrawerBg = new(0.875f, 0.875f, 0.89f, 1f);
    private static readonly Color4 PopupBg = new(1f, 1f, 1f, 1f);
    private static readonly Color4 Blue = new(0.00f, 0.584f, 0.910f, 1f);
    private static readonly Color4 BlueSoft = new(0.00f, 0.584f, 0.910f, 0.14f);
    private static readonly Color4 BlueMutedFill = new(0.55f, 0.79f, 0.94f, 1f);
    private static readonly Color4 Ink = new(0.16f, 0.18f, 0.21f, 1f);
    private static readonly Color4 Muted = new(0.45f, 0.48f, 0.53f, 1f);
    private static readonly Color4 Danger = new(0.84f, 0.22f, 0.22f, 1f);
    private static readonly Color4 Hover = new(0f, 0f, 0f, 0.06f);
    private static readonly Color4 White = new(1f, 1f, 1f, 1f);

    private ID2D1DeviceContext _boundCtx;
    private readonly ID2D1Bitmap[] _paneBitmaps = new ID2D1Bitmap[4];
    private readonly long[] _paneRenderedKey = new long[4];
    private readonly byte[][] _paneScratch = new byte[4][];
    private readonly Dictionary<int, ID2D1Bitmap> _thumbBitmaps = new();
    /// <summary>本帧底栏各格的矩形（浮层按它找锚点，见 <see cref="Tile"/>）。</summary>
    private readonly Dictionary<string, DocCamRect> _tileRects = new();

    private IDWriteTextFormat _fontXs, _fontSm, _fontMd, _fontCount;
    private float _fontScale;

    public void RemoveThumb(int id)
    {
        if (_thumbBitmaps.Remove(id, out var bmp)) bmp?.Dispose();
    }

    public void DiscardDeviceResources()
    {
        for (int i = 0; i < _paneBitmaps.Length; i++)
        {
            _paneBitmaps[i]?.Dispose();
            _paneBitmaps[i] = null;
            _paneRenderedKey[i] = 0;
        }
        foreach (var kv in _thumbBitmaps) kv.Value?.Dispose();
        _thumbBitmaps.Clear();
        _boundCtx = null;
    }

    private void EnsureCtxAndFonts(ID2D1DeviceContext ctx, float scale)
    {
        if (!ReferenceEquals(_boundCtx, ctx))
        {
            DiscardDeviceResources();
            _boundCtx = ctx;
        }
        if (_fontXs != null && MathF.Abs(_fontScale - scale) < 0.02f) return;
        _fontXs?.Dispose(); _fontSm?.Dispose(); _fontMd?.Dispose(); _fontCount?.Dispose();
        var dw = Gfx.WriteFactory;
        if (dw == null) return;
        _fontScale = scale;
        _fontXs = dw.CreateTextFormat(Loc.FontFamily, null, FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, 11f * scale, Loc.LocaleName);
        _fontSm = dw.CreateTextFormat(Loc.FontFamily, null, FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, 12.5f * scale, Loc.LocaleName);
        _fontMd = dw.CreateTextFormat(Loc.FontFamily, null, FontWeight.Medium, FontStyle.Normal, FontStretch.Normal, 14f * scale, Loc.LocaleName);
        _fontCount = dw.CreateTextFormat(Loc.FontFamily, null, FontWeight.Bold, FontStyle.Normal, FontStretch.Normal, 54f * scale, Loc.LocaleName);
    }

    public void RenderBackground(ID2D1DeviceContext ctx, InkEngine app, DocCamSession s, float w, float h, float scale)
    {
        EnsureCtxAndFonts(ctx, scale);
        using var brBg = ctx.CreateSolidColorBrush(CanvasBg);
        ctx.FillRectangle(new RawRectF(0, 0, w, h), brBg);

        float canvasW = w;
        // **满屏**（用户 2026-12-06）：画面铺满整个窗口，底栏悬浮在画面之上，
        // 不再留一圈深灰边——参考产品的"全屏感"就是这一条。
        // 画面区：对比模式打开抽屉时，**左右两格都让到抽屉左边**
        // （否则第二张的右半边被抽屉盖住；单屏仍铺满整屏，和原来一样）。
        float stageW = s.DrawerOpen && s.Layout != DocCamLayout.Single
            ? MathF.Max(320f * scale, w - DrawerWidthLogical * scale)
            : w;
        var stage = new DocCamRect(0f, 0f, stageW, h);
        ComputePaneRects(stage, s.Layout, s.PaneRects, 10f * scale);

        // **没在用的 pane 立刻释放**（2026-12-06 内存）：单屏 → 双屏 → 单屏来回切时，
        // 旧代码会把 4 份全幅位图 / 全幅 scratch 一直留着（最多 4×14MB 显存 + 4×14MB 内存），
        // 用户看到的就是"用一会儿内存涨上去、退不回"。
        int activePanes = s.Layout == DocCamLayout.Grid4 ? 4 : (s.Layout == DocCamLayout.Split2 ? 2 : 1);
        for (int i = activePanes; i < 4; i++)
        {
            _paneBitmaps[i]?.Dispose();
            _paneBitmaps[i] = null;
            _paneRenderedKey[i] = 0;
            _paneScratch[i] = null;
        }

        bool hasVisual = (s.LiveRawBgra != null && s.LiveW > 0 && s.LiveH > 0)
                      || (s.Frozen && s.FrozenBgra != null && s.FrozenW > 0)
                      || s.Snapshots.Count > 0;
        if (!hasVisual)
        {
            using var brMuted = ctx.CreateSolidColorBrush(new Color4(0.75f, 0.77f, 0.80f, 1f));
            string devHint = s.DeviceIndex >= 0 && s.DeviceIndex < s.Devices.Count ? $"（{s.Devices[s.DeviceIndex].Name}）" : "";
            string msg = s.Connecting ? $"正在连接摄像头{devHint}，请稍候…"
                : (!string.IsNullOrEmpty(s.StatusError) ? s.StatusError : "未检测到 USB 视频展台 / 摄像头");
            // 空态不再画左上角相机图标：它是"装饰"，但位置在角落容易被当成可点的按钮（出图实测）。
            // 但画面正中的大相机图标要有——参考产品也这么做，它明确告诉老师"这里本该有画面"。
            using (var brEmptyIcon = ctx.CreateSolidColorBrush(new Color4(0.55f, 0.58f, 0.63f, 1f)))
                DocCamIcons.Draw(ctx, "camera", stage.X + stage.W * 0.5f, stage.Y + stage.H * 0.40f - 52f * scale, 2.1f * scale, brEmptyIcon);
            DrawText(ctx, msg, new DocCamRect(stage.X + 40f * scale, stage.Y + stage.H * 0.40f, stage.W - 80f * scale, 32f * scale), _fontMd, brMuted, false);
            return;
        }

        using var brBorder = ctx.CreateSolidColorBrush(DockBorder);
        using var brBlue = ctx.CreateSolidColorBrush(Blue);
        int paneCount = s.Layout == DocCamLayout.Grid4 ? 4 : (s.Layout == DocCamLayout.Split2 ? 2 : 1);

        // **画面淡入**（2026-12-05，用户报"打开展台会卡动一下"）。
        //
        // 卡动的真实来源：界面早就画好了，但摄像头首帧要等 300~700ms 才到，
        // 到的那一刻是一次 2560×1440 整幅重绘 + 14MB 上传，视觉上就是"突然一卡"。
        // 直接硬切更难看（白屏 → 突然整块照片）。
        //
        // 这里让首帧用 ~220ms 淡入：画面主动动画起来，人的感知就从"卡了一下"
        // 变成"画面浮现出来"。淡入期间界面持续要帧（见 WantsFrame），所以不会停住。
        float fade = s.FirstFrameFade;
        if (fade < 0.999f)
            ctx.PushLayer(new LayerParameters1 { Opacity = fade }, null);

        for (int i = 0; i < paneCount; i++)
            DrawPane(ctx, s, i, s.PaneRects[i], paneCount > 1 && i == s.ActivePane, brBorder, brBlue, scale);

        if (fade < 0.999f)
            ctx.PopLayer();

        // 左上角的相机小标：只在**画面没有铺满**时当装饰，
        // 现在画面已经贴到 8px 边，再摆个图标反而像"贴纸"（2026-12-05 去掉）。
        _ = app;
    }

    public void RenderChrome(ID2D1DeviceContext ctx, InkEngine app, DocCamSession s, float w, float h, float scale)
    {
        EnsureCtxAndFonts(ctx, scale);
        s.Buttons.Clear();
        s.PopupRect = default;
        s.DrawerRect = default;

        using var brDock = ctx.CreateSolidColorBrush(DockBg);
        using var brDrawer = ctx.CreateSolidColorBrush(DrawerBg);
        using var brBorder = ctx.CreateSolidColorBrush(DockBorder);
        using var brWhite = ctx.CreateSolidColorBrush(PopupBg);
        using var brInk = ctx.CreateSolidColorBrush(Ink);
        using var brMuted = ctx.CreateSolidColorBrush(Muted);
        using var brBlue = ctx.CreateSolidColorBrush(Blue);
        using var brBlueSoft = ctx.CreateSolidColorBrush(BlueSoft);
        using var brBlueMuted = ctx.CreateSolidColorBrush(BlueMutedFill);
        using var brHover = ctx.CreateSolidColorBrush(Hover);
        using var brDanger = ctx.CreateSolidColorBrush(Danger);

        float barH = 64f * scale, barY = h - barH, drawerW = DrawerWidthLogical * scale;
        float canvasW = s.DrawerOpen ? MathF.Max(320f * scale, w - drawerW) : w;

        // 空态下的快捷恢复区（重连 / 切换设备 / 系统相机权限设置）
        bool hasVisual = (s.LiveRawBgra != null && s.LiveW > 0) || (s.Frozen && s.FrozenBgra != null) || s.Snapshots.Count > 0;
        if (!hasVisual && !s.Connecting)
        {
            float baseY = h * 0.40f + 42f * scale;
            float bw1 = 148f * scale, bw2 = 148f * scale, gap = 10f * scale, bh = 36f * scale;
            float sx = (canvasW - (bw1 + gap + bw2)) * 0.5f;
            AddBtn(s, sx, baseY, bw1, bh, "empty.rescan", "重新连接摄像头", () => s.RefreshDevicesAndOpen(true), primary: true);
            AddBtn(s, sx + bw1 + gap, baseY, bw2, bh, "empty.priv", "系统相机权限设置", () => s.OpenPrivacySettings(app), subtleFill: true, darkSurface: true);
            if (s.Devices.Count > 1)
                AddBtn(s, (canvasW - 180f * scale) * 0.5f, baseY + 46f * scale, 180f * scale, 32f * scale, "empty.sw", "切换其他摄像头 ▾", s.SwitchDevice, subtleFill: true, darkSurface: true);
        }

        DrawTopStatusBanner(s, canvasW, scale);

        if (s.DrawerOpen)
        {
            s.DrawerRect = new DocCamRect(w - drawerW, 0f, drawerW, barY);
            DrawRightDrawer(ctx, app, s, w - drawerW, drawerW, barY, scale, brDrawer, brWhite, brBorder, brInk, brMuted, brBlue);
        }

        // 底栏：三段悬浮白条（2026-12-06 二版，参照参考产品）
        // 白条底色用 **DockBg（= 主界面 PanelLight，0.94 透明）**，不是纯白：
        // 用户 2026-12-06 "底栏白色再透一点，和主界面一致"。
        DrawBottomBar(ctx, app, s, w, drawerW, barY, barH, scale, brDock, brBorder);
        float centerX = (w - (s.DrawerOpen ? drawerW : 0)) * 0.5f;

        if (s.SettingsOpen)
        {
            var anchor = _tileRects.TryGetValue("dock.settings", out var sr) ? sr : new DocCamRect(centerX, barY, 62f * scale, barH);
            s.PopupRect = DrawSettingsPopup(ctx, app, s, anchor.X + anchor.W * 0.5f, barY - 6f * scale, canvasW, scale, brWhite, brBorder, brInk, brMuted);
        }
        else if (s.Popover != DocCamPopover.None)
        {
            DrawPopover(ctx, app, s, barY - 6f * scale, canvasW, scale, brWhite, brBorder);
        }

        DrawCountdown(ctx, s, canvasW, barY, scale, brBlue, brWhite);
        DrawAllButtons(ctx, s, scale, brBlue, brHover, brBlueSoft, brBlueMuted, brBorder, brWhite, brDanger, brInk, brMuted);

        // 下拉列表最后画：盖住设置面板里所有行（包括已经画好的按钮），
        // 不然「画质」那排按钮会从下拉列表中间透出来（2026-12-06 修）。
        if (s.SettingsOpen)
        {
            using var brPick = ctx.CreateSolidColorBrush(BlueSoft);
            DrawDropdown(ctx, s, 30f * scale, scale, brWhite, brBorder, brInk, brPick);
        }
    }

    private void DrawTopStatusBanner(DocCamSession s, float canvasW, float sc)
    {
        if (s.Frozen)
        {
            float pw = 290f * sc, ph = 32f * sc;
            AddBtn(s, (canvasW - pw) * 0.5f, 14f * sc, pw, ph, "top.unfreeze", "画面已冻结（可拿走原稿批注） · 点击恢复实时", s.ToggleFreeze, primary: true);
        }
        else if (s.Layout == DocCamLayout.Single && s.Panes[0].SnapshotId.HasValue)
        {
            float pw = 280f * sc, ph = 32f * sc;
            AddBtn(s, (canvasW - pw) * 0.5f, 14f * sc, pw, ph, "top.backlive", $"正在查看快拍 #{s.Panes[0].SnapshotId.Value} · 点击回到摄像头",
                () => { s.Panes[0].SnapshotId = null; s.MarkDirty(); }, primary: true);
        }
        else if (s.Layout != DocCamLayout.Single)
        {
            float pw = 340f * sc, ph = 32f * sc;
            AddBtn(s, (canvasW - pw) * 0.5f, 14f * sc, pw, ph, "top.exitsplit",
                s.CompareMode ? "对比教学：第一张在左、第二张在右 · 退出对比"
                              : $"{DocCamFilters.LayoutLabel(s.Layout)}（点相册填入第 {s.ActivePane + 1} 格） · 退出对比",
                () => { if (s.CompareMode) s.ExitCompare(); else s.SetLayout(DocCamLayout.Single); }, primary: true);
        }
        else
        {
            // **倍率提示**（老师视角补的）：滚轮放大后画面上没有任何反馈，
            // 老师不知道已经放到多少、也不知道怎么退回去（手掌双击复位是隐藏手势）。
            // 放大时给一条"当前 180% · 点复位"，平时不出现。
            var pane = s.Panes[s.ActivePane];
            if (pane.Zoom > 1.02f)
            {
                float pw = 208f * sc, ph = 32f * sc;
                AddBtn(s, (canvasW - pw) * 0.5f, 14f * sc, pw, ph, "top.zoomreset",
                    $"已放大 {pane.Zoom * 100f:F0}% · 点复位",
                    () => { pane.ResetView(); s.MarkDirty(); }, primary: true);
            }
            else if (pane.Zoom < 0.98f)
            {
                float pw = 208f * sc, ph = 32f * sc;
                AddBtn(s, (canvasW - pw) * 0.5f, 14f * sc, pw, ph, "top.zoomreset",
                    $"已缩小 {pane.Zoom * 100f:F0}% · 点复位",
                    () => { pane.ResetView(); s.MarkDirty(); }, primary: true);
            }
        }
    }

    /// <summary>
    /// **底栏：三段悬浮白条**（2026-12-06 三版，参照希沃展台；2026-12-07 右侧改四格）。
    ///
    /// 用户定稿：
    ///   · 左 1  = 退出（「菜单」整格已删：里面的「重新检测设备」在设置里已有，
    ///             「退出」左边已有，打开照片目录又被置顶窗口挡住——三个入口全是重复）
    ///   · 中 10 = 移动 批注 橡皮 选择 图形 撤销 ｜ 拍照 冻结 延时拍照 设置
    ///   · 右 4  = 收起/展开 · 发白板 · 对比教学 · 保存
    ///
    /// 2026-12-07 用户把「发白板」从相册动作条拿回底栏：右侧四格正好和**展开的抽屉同宽**，
    /// 抽屉在时底栏右组和抽屉对齐，不再有"右边缺一块"的观感。
    ///
    /// 三段独立圆角块浮在画面上：画面不会被一条实心横条切断，视觉上更轻。
    /// </summary>
    private void DrawBottomBar(ID2D1DeviceContext ctx, InkEngine app, DocCamSession s, float w, float drawerW, float barY, float barH, float sc, ID2D1SolidColorBrush brWhite, ID2D1SolidColorBrush brBorder)
    {
        _tileRects.Clear();
        s.DockGroupRects.Clear();
        float tileH = 54f * sc, tileW = 62f * sc, padX = 5f * sc, gapInGroup = 12f * sc;
        float edge = 8f * sc, groupGap = 10f * sc;

        // 右侧四格**总宽 = 抽屉宽**（RenderChrome 传进来的 drawerW）：展开抽屉时底栏右组和它上下对齐。
        float rightW = drawerW;
        // 窄屏（1366 一体机是学校主力）先压格子宽度，别让中组和右组叠在一起。
        // 左 1 + 中 10 + 右（恰好抽屉宽）+ 3 组内边距 + 组间缝；超了就等比缩左/中格子。
        float needed = 11f * tileW + rightW + 6f * padX + gapInGroup + 2f * groupGap;
        float avail = MathF.Max(320f * sc, w - 2f * edge);
        if (needed > avail)
        {
            float f = avail / needed;
            tileW *= f;
            padX *= f;
            gapInGroup *= f;
        }
        float y = barY + (barH - tileH) * 0.5f;

        float leftW = 1 * tileW + padX * 2;
        float centerW = 10 * tileW + gapInGroup + padX * 2;
        float rightTileW = (rightW - padX * 2) / 4f;

        float leftX = edge;
        float rightX = w - edge - rightW;
        // 中组在"左组右沿"和"右组左沿"之间居中（不是按整屏/画布居中）：
        // 右侧现在是 4 格，按画布居中会在中组和右组之间留一大块空。
        float minCenterX = leftX + leftW + groupGap;
        float centerX = Math.Clamp((leftX + leftW + rightX) * 0.5f - centerW * 0.5f, minCenterX,
            MathF.Max(minCenterX, rightX - groupGap - centerW));

        DrawDockGroup(ctx, leftX, y, leftW, tileH, sc, brWhite, brBorder);
        DrawDockGroup(ctx, centerX, y, centerW, tileH, sc, brWhite, brBorder);
        DrawDockGroup(ctx, rightX, y, rightW, tileH, sc, brWhite, brBorder);
        s.DockGroupRects.Add(new DocCamRect(leftX, y, leftW, tileH));
        s.DockGroupRects.Add(new DocCamRect(centerX, y, centerW, tileH));
        s.DockGroupRects.Add(new DocCamRect(rightX, y, rightW, tileH));

        // ---------- 左组：退出 ----------
        float x = leftX + padX;
        Tile(s, ref x, y, tileW, tileH, "dock.exit", "退出", "exit", () => s.Close(app, true));

        // ---------- 中组·批注（6） ----------
        x = centerX + padX;
        bool shapeActive = DocCamSession.IsShapeToolForDocCam(app.Tool);
        Tile(s, ref x, y, tileW, tileH, "dock.hand", "移动", "hand",
            () => { if (!s.HandMode) s.ClosePopover(); s.ToggleHandMode(app); }, active: s.HandMode);
        Tile(s, ref x, y, tileW, tileH, "dock.pen", "批注", "pen",
            () => s.TogglePopover(app, DocCamPopover.Palette),
            active: (app.Tool is Tool.Pen or Tool.Highlighter) && !s.HandMode,
            swatch: app.CurrentColor);
        Tile(s, ref x, y, tileW, tileH, "dock.eraser", "橡皮", "eraser",
            () => s.OpenEraserPopover(app),
            // ⚠ 2026-12-08：手掌擦进行中也要亮。手掌擦内部会把 Tool 切成 PixelEraser，
            //   但 HandMode 仍为 true（它本来就是"手掌/移动"那一档开的），
            //   于是 `!s.HandMode` 把所有工具格压暗 → 用户看到"擦得掉但橡皮不亮"。
            //   手掌擦本质就是一次以橡皮身份擦，点亮它才对得上手上的动作。
            active: (app.Tool is Tool.Eraser or Tool.PixelEraser)
                    && (!s.HandMode || s.IsPalmErasing));
        Tile(s, ref x, y, tileW, tileH, "dock.select", "选择", "select",
            () => { s.LeaveHandModeForPen(app); app.SetToolFromUi(Tool.Marquee); s.ClosePopover(); },
            active: app.Tool == Tool.Marquee && !s.HandMode);
        Tile(s, ref x, y, tileW, tileH, "dock.shapes", "图形", "shapes",
            () => s.TogglePopover(app, DocCamPopover.Shapes), active: shapeActive && !s.HandMode);
        Tile(s, ref x, y, tileW, tileH, "dock.undo", "撤销", "undo", () => app.UndoFromUi());

        // 批注 / 采集之间留一道缝，不画竖线（参考产品用间距分隔）
        x += gapInGroup;

        // ---------- 中组·采集（4） ----------
        bool hasVisual = (s.LiveRawBgra != null && s.LiveW > 0) || (s.Frozen && s.FrozenBgra != null) || s.Snapshots.Count > 0;
        Tile(s, ref x, y, tileW, tileH, "dock.snap", "拍照", "snap", () => s.TakeSnapshot(app), disabled: !hasVisual);
        Tile(s, ref x, y, tileW, tileH, "dock.freeze", "冻结", "freeze", s.ToggleFreeze, active: s.Frozen, disabled: !hasVisual);
        Tile(s, ref x, y, tileW, tileH, "dock.timer", "延时", "timer",
            () => s.TogglePopover(app, DocCamPopover.Delay), active: s.CountdownActive, disabled: !hasVisual);
        Tile(s, ref x, y, tileW, tileH, "dock.settings", "设置", "settings",
            () => { s.SettingsOpen = !s.SettingsOpen; s.ClosePopover(); }, active: s.SettingsOpen);

        // ---------- 右组：收起/展开 · 发白板 · 对比教学 · 保存（总宽 = 抽屉宽） ----------
        x = rightX + padX;
        // 用户 2026-12-06：这一格就是"展开/收起"抽屉，不再叫相册（相册是抽屉里的标签）
        Tile(s, ref x, y, rightTileW, tileH, "dock.album", s.DrawerOpen ? "收起" : "展开",
            s.DrawerOpen ? "collapse" : "expand",
            () =>
            {
                // 发白板 / 保存是"一次性选择"：关掉抽屉就把选择收掉；对比态保留（分屏还在）。
                if (s.DrawerOpen && s.DrawerMode is DocCamDrawerMode.PickSend or DocCamDrawerMode.PickSave)
                    s.ExitDrawerMode();
                s.DrawerOpen = !s.DrawerOpen;
                if (s.DrawerOpen) s.ScrollToNewest = true;
                s.SettingsOpen = false;
                s.ClosePopover();
            },
            active: s.DrawerOpen,
            badge: s.Snapshots.Count > 0 && !s.DrawerOpen ? s.Snapshots.Count.ToString() : "");
        // 2026-12-07 用户把「发白板」从相册动作条拿回底栏，和「对比教学 / 保存」一样：
        // 点它 = 进选择态（相册出现勾选圈），勾完在相册底部点「发白板（N 张）」。
        // 不再一点就直接发当前画面——三个动作的操作逻辑统一。
        Tile(s, ref x, y, rightTileW, tileH, "dock.sendboard", "发白板", "board",
            () =>
            {
                if (s.DrawerMode == DocCamDrawerMode.PickSend) return;
                s.EnterSendPick();
            }, active: s.DrawerMode == DocCamDrawerMode.PickSend, disabled: !hasVisual);
        Tile(s, ref x, y, rightTileW, tileH, "dock.compare", "对比教学", "compare",
            () => s.ToggleCompare(), active: s.CompareMode, disabled: s.Snapshots.Count == 0);
        Tile(s, ref x, y, rightTileW, tileH, "dock.save", "保存", "save", () => s.EnterSaveMode(),
            active: s.DrawerMode == DocCamDrawerMode.PickSave);
    }

    /// <summary>一段悬浮底栏：白色圆角块 + 一点投影，和参考产品一致。</summary>
    private static void DrawDockGroup(ID2D1DeviceContext ctx, float x, float y, float w, float h, float sc, ID2D1SolidColorBrush white, ID2D1SolidColorBrush border)
    {
        using var brShadow = ctx.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 0.13f));
        var shadow = new RoundedRectangle(new RawRectF(x, y + 2f * sc, x + w, y + h + 3f * sc), 10f * sc, 10f * sc);
        ctx.FillRoundedRectangle(shadow, brShadow);
        var rr = new RoundedRectangle(new RawRectF(x, y, x + w, y + h), 10f * sc, 10f * sc);
        ctx.FillRoundedRectangle(rr, white);
        ctx.DrawRoundedRectangle(rr, border, 1f);
    }

    /// <summary>摆一格底栏按钮：登记命中区，记下位置给浮层当锚点。</summary>
    private void Tile(DocCamSession s, ref float x, float y, float w, float h, string id, string label, string icon, Action click, bool active = false, bool disabled = false, string badge = "", Vortice.Mathematics.Color4? swatch = null)
    {
        AddTile(s, x, y, w, h, id, label, icon, click, active: active, disabled: disabled, badge: badge, swatch: swatch);
        _tileRects[id] = new DocCamRect(x, y, w, h);
        x += w;
    }


    /// <summary>
    /// 「菜单」只留**真正属于展台**的两件事（2026-12-06 精简）：
    ///   · 重新检测设备——现场插拔高拍仪后唯一能自救的入口；
    ///   · 退出展台——和左边「退出」同一个动作，兜底。
    /// 删掉的两项：
    ///   · 「打开照片目录」——窗口是置顶全屏的，打开资源管理器也看不见，纯多余；
    ///   · 「退出」重复项——左边已经有退出。
    /// </summary>
    /// <summary>
    /// 「菜单」整格在 2026-12-06 三版**已删除**（用户："这个菜单现在有点多余，它里面的功能都是没有用的"）：
    ///   · 「重新检测设备」——设置浮窗顶栏与空态画面都有同一个按钮；
    ///   · 「退出视频展台」——底栏左边就有「退出」；
    ///   · 「打开照片目录」——窗口置顶全屏，打开资源管理器根本看不见。
    /// 三个入口全是重复的，所以格子和这个弹窗一起删掉，不留兜底。
    /// </summary>
    private void DrawPopover(ID2D1DeviceContext ctx, InkEngine app, DocCamSession s, float bottomY, float maxCanvasX, float sc, ID2D1SolidColorBrush brWhite, ID2D1SolidColorBrush brBorder)
    {
        string anchorId = s.Popover switch
        {
            DocCamPopover.Palette => "dock.pen",
            DocCamPopover.Shapes => "dock.shapes",
            DocCamPopover.Eraser => "dock.eraser",
            _ => "dock.timer",
        };
        if (!_tileRects.TryGetValue(anchorId, out var anchor))
            anchor = new DocCamRect(8f * sc, bottomY, 62f * sc, 54f * sc);

        using var brInk = ctx.CreateSolidColorBrush(Ink);
        using var brMuted = ctx.CreateSolidColorBrush(Muted);
        using var brBlue = ctx.CreateSolidColorBrush(Blue);
        using var brSoft = ctx.CreateSolidColorBrush(BlueSoft);
        using var brChip = ctx.CreateSolidColorBrush(new Color4(0.93f, 0.94f, 0.96f, 1f));

        switch (s.Popover)
        {
            case DocCamPopover.Palette:
            {
                bool pen = app.Tool != Tool.Highlighter;
                // 颜色：**展台 10 色**（两行满配，5×2）/ 荧光笔 5 色
                var colors = pen ? InkPalette.DocCamPenBand : InkPalette.HighlighterBand;
                int colorRows = (colors.Length + 4) / 5;
                float w = 268f * sc, h = (108f + colorRows * 38f + 12f) * sc;
                float x = Math.Clamp(anchor.X - 8f * sc, 8f * sc, MathF.Max(8f * sc, maxCanvasX - w - 8f * sc));
                float y = MathF.Max(8f * sc, bottomY - h);
                s.PopoverRect = PopoverFrame(ctx, x, y, w, h, sc, brWhite, brBorder);

                DrawText(ctx, "批注", new DocCamRect(x + 14f * sc, y + 8f * sc, 80f * sc, 22f * sc), _fontSm, brInk, true);
                // 关闭：一个干净的 ×（参考产品没有蓝底方块）
                float xc = x + w - 22f * sc, yc = y + 20f * sc;
                ctx.DrawLine(new Vector2(xc - 5f * sc, yc - 5f * sc), new Vector2(xc + 5f * sc, yc + 5f * sc), brMuted, 1.6f * sc);
                ctx.DrawLine(new Vector2(xc + 5f * sc, yc - 5f * sc), new Vector2(xc - 5f * sc, yc + 5f * sc), brMuted, 1.6f * sc);
                AddBtn(s, xc - 14f * sc, yc - 14f * sc, 28f * sc, 28f * sc, "pal.close", "", () => s.ClosePopover());

                AddBtn(s, x + 14f * sc, y + 36f * sc, 112f * sc, 28f * sc, "pal.pen", "画笔",
                    () => app.SetToolFromUi(Tool.Pen), primary: pen);
                AddBtn(s, x + 132f * sc, y + 36f * sc, 112f * sc, 28f * sc, "pal.hl", "荧光笔",
                    () => app.SetToolFromUi(Tool.Highlighter), primary: !pen);

                DrawText(ctx, "粗细", new DocCamRect(x + 14f * sc, y + 70f * sc, 46f * sc, 26f * sc), _fontXs, brMuted, true);
                float curW = pen ? app.PenWidthLogical : app.HighlighterWidthLogical;
                // 五档：2/3/5/8/12（笔）——3 是主界面默认，保留；1 太细、9 顶档不够粗，
                // 所以把范围拉到 2~12（近似 1.5 倍递增），薄能写小字、厚能划重点。
                float[] widths = pen
                    ? new[] { 2f, 3f, 5f, 8f, 12f }
                    : new[] { 12f, 16f, 24f, 36f, 52f };
                int curIdx = 0;
                float best = float.MaxValue;
                for (int i = 0; i < widths.Length; i++)
                {
                    float d = MathF.Abs(curW - widths[i]);
                    if (d < best) { best = d; curIdx = i; }
                }
                for (int i = 0; i < widths.Length; i++)
                {
                    float cx = x + 80f * sc + i * 32f * sc, cy = y + 83f * sc;
                    float r = (3.5f + i * 2.3f) * sc;
                    var dot = new RoundedRectangle(new RawRectF(cx - 14f * sc, cy - 14f * sc, cx + 14f * sc, cy + 14f * sc), 14f * sc, 14f * sc);
                    bool sel = curIdx == i;
                    if (sel)
                    {
                        ctx.FillRoundedRectangle(dot, brSoft);
                        ctx.DrawRoundedRectangle(dot, brBlue, 1.5f * sc);
                    }
                    ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), r, r), brInk);
                    int idx = i;
                    AddBtn(s, cx - 14f * sc, cy - 14f * sc, 28f * sc, 28f * sc, $"pal.w{idx}", "", () => app.SetWidthFromUi(widths[idx]));
                }

                // 颜色：和主界面色带同一张表，5 个一行
                for (int i = 0; i < colors.Length; i++)
                {
                    int col = i % 5, row = i / 5;
                    float sx = x + 14f * sc + col * 38f * sc, sy = y + 108f * sc + row * 38f * sc;
                    var (_, c) = colors[i];
                    bool sel = MathF.Abs(c.R - app.CurrentColor.R) < 0.02f
                            && MathF.Abs(c.G - app.CurrentColor.G) < 0.02f
                            && MathF.Abs(c.B - app.CurrentColor.B) < 0.02f;
                    using var brColor = ctx.CreateSolidColorBrush(c);
                    var cell = new RoundedRectangle(new RawRectF(sx, sy, sx + 30f * sc, sy + 30f * sc), 6f * sc, 6f * sc);
                    ctx.FillRoundedRectangle(cell, brColor);
                    using var brEdge = ctx.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 0.14f));
                    ctx.DrawRoundedRectangle(cell, brEdge, 1f);
                    if (sel)
                    {
                        ctx.DrawRoundedRectangle(new RoundedRectangle(new RawRectF(sx + 2f * sc, sy + 2f * sc, sx + 28f * sc, sy + 28f * sc), 4f * sc, 4f * sc), brBlue, 2.5f * sc);
                        ctx.DrawLine(new Vector2(sx + 9f * sc, sy + 16f * sc), new Vector2(sx + 14f * sc, sy + 21f * sc), brWhite, 2f * sc);
                        ctx.DrawLine(new Vector2(sx + 14f * sc, sy + 21f * sc), new Vector2(sx + 22f * sc, sy + 11f * sc), brWhite, 2f * sc);
                    }
                    int ci = i;
                    AddBtn(s, sx, sy, 30f * sc, 30f * sc, $"pal.c{ci}", "", () => app.SetCustomPenColorFromUi(c));
                }
                break;
            }

            case DocCamPopover.Shapes:
            {
                // **只保留第一行常用图形**（2026-12-07 用户）：直线 / 矩形 / 椭圆 / 圆 /
                // 三角形 / 平行四边形 / 箭头 / 坐标系。曲线、立体图形在主界面图形带里；
                // 展台浮层不铺 3 行，避免把相机画面盖掉大半。
                float cell = 38f * sc, gap = 6f * sc;
                var rowTools = InkPalette.ShapeRows[0];
                float w = rowTools.Length * cell + (rowTools.Length - 1) * gap + 24f * sc;
                float h = cell + 24f * sc;
                float x = Math.Clamp(anchor.X + anchor.W * 0.5f - w * 0.5f, 8f * sc, MathF.Max(8f * sc, maxCanvasX - w - 8f * sc));
                float y = MathF.Max(8f * sc, bottomY - h);
                s.PopoverRect = PopoverFrame(ctx, x, y, w, h, sc, brWhite, brBorder);

                float rowW = rowTools.Length * cell + (rowTools.Length - 1) * gap;
                float rx0 = x + (w - rowW) * 0.5f;
                float ry = y + 12f * sc;
                for (int cIdx = 0; cIdx < rowTools.Length; cIdx++)
                {
                    var tool = rowTools[cIdx];
                    float cx = rx0 + cIdx * (cell + gap);
                    bool sel = app.Tool == tool;
                    var chip = new RoundedRectangle(new RawRectF(cx, ry, cx + cell, ry + cell), 7f * sc, 7f * sc);
                    if (sel)
                    {
                        ctx.FillRoundedRectangle(chip, brSoft);
                        ctx.DrawRoundedRectangle(chip, brBlue, 1.5f * sc);
                    }
                    else
                    {
                        ctx.FillRoundedRectangle(chip, brChip);
                    }
                    DocCamIcons.Draw(ctx, InkPalette.ShapeIconFor(tool), cx + cell * 0.5f, ry + cell * 0.5f, 0.95f * sc, sel ? brBlue : brInk);
                    AddBtn(s, cx, ry, cell, cell, $"shape.0.{cIdx}", "", () => s.SelectShape(app, tool));
                }
                break;
            }

            case DocCamPopover.Delay:
            {
                float w = 208f * sc, h = 64f * sc;
                float x = Math.Clamp(anchor.X + anchor.W * 0.5f - w * 0.5f, 8f * sc, MathF.Max(8f * sc, maxCanvasX - w - 8f * sc));
                float y = MathF.Max(8f * sc, bottomY - h);
                s.PopoverRect = PopoverFrame(ctx, x, y, w, h, sc, brWhite, brBorder);
                int[] secs = { 3, 5, 10 };
                for (int i = 0; i < secs.Length; i++)
                {
                    int sec = secs[i];
                    bool sel = s.DelaySeconds == sec;
                    AddBtn(s, x + 12f * sc + i * 64f * sc, y + 16f * sc, 56f * sc, 32f * sc, $"delay.{sec}", $"{sec} 秒",
                        () => { s.DelaySeconds = sec; s.Popover = DocCamPopover.None; s.StartOrCancelCountdown(); }, primary: sel);
                }
                break;
            }

            case DocCamPopover.Eraser:
            {
                // **和主界面橡皮同一套东西**（2026-12-06 用户报"展台里没有像素/比例橡皮"）：
                //   · 两种形态：像素橡皮（擦到哪儿抹哪儿）/ 整笔橡皮（碰到的整笔删除）；
                //   · 各自的档位表原样搬过来，默认像素橡皮；
                //   · 拖动中"越快越大"是引擎的动态橡皮，不用在这里另做一份。
                bool pixel = app.Tool != Tool.Eraser;
                float w = 286f * sc, h = 132f * sc;
                float x = Math.Clamp(anchor.X + anchor.W * 0.5f - w * 0.5f, 8f * sc, MathF.Max(8f * sc, maxCanvasX - w - 8f * sc));
                float y = MathF.Max(8f * sc, bottomY - h);
                s.PopoverRect = PopoverFrame(ctx, x, y, w, h, sc, brWhite, brBorder);

                DrawText(ctx, "橡皮", new DocCamRect(x + 14f * sc, y + 8f * sc, 80f * sc, 22f * sc), _fontSm, brInk, true);
                AddBtn(s, x + 14f * sc, y + 32f * sc, 124f * sc, 28f * sc, "era.pixel", "像素橡皮",
                    () => s.SelectEraser(app, pixel: true), primary: pixel);
                AddBtn(s, x + 146f * sc, y + 32f * sc, 124f * sc, 28f * sc, "era.whole", "整笔橡皮",
                    () => s.SelectEraser(app, pixel: false), primary: !pixel);

                DrawText(ctx, "粗细", new DocCamRect(x + 14f * sc, y + 68f * sc, 46f * sc, 26f * sc), _fontXs, brMuted, true);
                // 档位直接取引擎那两张表：像素橡皮是"横边"、整笔橡皮是"落点半径"，
                // 各取三档（细/中/粗），和主界面滑条落在同一批数值上。
                float[] pixelPicks = { 46f, 93f, 150f };
                float[] wholePicks = { 12f, 22f, 34f };
                float[] picks = pixel ? pixelPicks : wholePicks;
                float curW = pixel ? app.PixelEraserWidthLogical : app.EraserRadiusLogical;
                for (int i = 0; i < 3; i++)
                {
                    float cx = x + 86f * sc + i * 52f * sc, cy = y + 82f * sc;
                    float r = (pixel ? 7f + i * 3.5f : 4f + i * 2.6f) * sc;
                    bool sel = MathF.Abs(curW - picks[i]) < (pixel ? 12f : 2.5f);
                    var dotBox = new RoundedRectangle(new RawRectF(cx - 16f * sc, cy - 16f * sc, cx + 16f * sc, cy + 16f * sc), 16f * sc, 16f * sc);
                    if (sel)
                    {
                        ctx.FillRoundedRectangle(dotBox, brSoft);
                        ctx.DrawRoundedRectangle(dotBox, brBlue, 1.5f * sc);
                    }
                    // 像素橡皮画"竖长块"、整笔画"圆"，形状本身就在告诉老师擦出来是什么样子。
                    if (pixel)
                    {
                        var bar = new RoundedRectangle(new RawRectF(cx - r * 0.62f, cy - r, cx + r * 0.62f, cy + r), r * 0.62f, r * 0.62f);
                        ctx.FillRoundedRectangle(bar, brInk);
                    }
                    else
                    {
                        ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), r, r), brInk);
                    }
                    int idx = i;
                    AddBtn(s, cx - 16f * sc, cy - 16f * sc, 32f * sc, 32f * sc, $"era.r{idx}", "", () =>
                    {
                        // 先切到要调的那种橡皮，再设粗细——SetWidthFromUi 按**当前工具**路由，
                        // 顺序反了就会改到笔宽上（主界面曾经踩过这个坑）。
                        s.SelectEraser(app, pixel);
                        app.SetWidthFromUi(picks[idx]);
                    });
                }

                AddBtn(s, x + 14f * sc, y + 104f * sc, w - 28f * sc, 22f * sc, "era.clear",
                    "清空本页笔迹（可撤销）",
                    () =>
                    {
                        // 橡皮这里的清屏**不做二次确认**（2026-12-07 用户）：
                        // ClearCurrentPageFromUi 本身进撤销栈，误点一下 Ctrl+Z 就回来。
                        app.ClearCurrentPageFromUi();
                        s.Popover = DocCamPopover.None;
                        s.MarkDirty();
                    }, subtleFill: true);
                break;
            }
        }
    }

    private static DocCamRect PopoverFrame(ID2D1DeviceContext ctx, float x, float y, float w, float h, float sc, ID2D1SolidColorBrush white, ID2D1SolidColorBrush border)
    {
        var rr = new RoundedRectangle(new RawRectF(x, y, x + w, y + h), 10f * sc, 10f * sc);
        using var brShadow = ctx.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 0.16f));
        var shadow = new RoundedRectangle(new RawRectF(x, y + 3f * sc, x + w, y + h + 5f * sc), 10f * sc, 10f * sc);
        ctx.FillRoundedRectangle(shadow, brShadow);
        ctx.FillRoundedRectangle(rr, white);
        ctx.DrawRoundedRectangle(rr, border, 1f);
        return new DocCamRect(x, y, w, h);
    }


    private DocCamRect DrawSettingsPopup(ID2D1DeviceContext ctx, InkEngine hostEngine, DocCamSession s, float anchorX, float bottomY, float maxCanvasX, float sc, ID2D1SolidColorBrush brWhite, ID2D1SolidColorBrush brBorder, ID2D1SolidColorBrush brInk, ID2D1SolidColorBrush brMuted)
    {
        // 4 行：信号源/画质/分辨率/画面调节；设备支持对焦时多一行「对焦」
        // 相机属性（白平衡/曝光）按用户意见 2026-12-06 整块取消：老师看不懂，也几乎不调。
        s.SyncFocusFromCamera();
        var focusProp = s.FocusProp;
        bool hasFocus = focusProp != null;
        // 4 行：信号源 / 画质 / 分辨率 / 画面调节；设备支持对焦时多一行
        float rows = hasFocus ? 5f : 4f;
        float w = 372f * sc, h = ((rows * 40f) + 58f + 14f) * sc;
        float x = Math.Clamp(anchorX - w * 0.5f, 12f * sc, MathF.Max(12f * sc, maxCanvasX - w - 12f * sc));
        var panel = new DocCamRect(x, MathF.Max(12f * sc, bottomY - h), w, h);
        var rr = new RoundedRectangle(panel.ToRaw(), 8f * sc, 8f * sc);
        ctx.FillRoundedRectangle(rr, brWhite);
        ctx.DrawRoundedRectangle(rr, brBorder, 1f);

        DrawText(ctx, "设置", new DocCamRect(panel.X + 18f * sc, panel.Y + 14f * sc, 100f * sc, 24f * sc), _fontMd, brInk, true);
        AddBtn(s, panel.Right - 96f * sc, panel.Y + 13f * sc, 80f * sc, 26f * sc, "set.rescan", "+ 重新检测", () => s.RefreshDevicesAndOpen(true), subtleFill: true);
        using (var brSep = ctx.CreateSolidColorBrush(new Color4(0.92f, 0.93f, 0.95f, 1f)))
            ctx.DrawLine(new Vector2(panel.X + 16f * sc, panel.Y + 46f * sc), new Vector2(panel.Right - 16f * sc, panel.Y + 46f * sc), brSep, 1f);

        float rx = panel.X + 86f * sc, rw = w - 104f * sc, cy = panel.Y + 58f * sc, rh = 30f * sc;
        DrawText(ctx, "信号源", new DocCamRect(panel.X + 18f * sc, cy, 62f * sc, rh), _fontSm, brMuted, true);
        string srcName = s.DeviceIndex >= 0 && s.DeviceIndex < s.Devices.Count ? Truncate(s.Devices[s.DeviceIndex].Name, 16) : "未检测到设备（点击重检）";
        // 下拉：一次看清全部设备，点哪项是哪项（第 3 项）
        // ⚠ 下拉位置要先算成局部变量：lambda 捕获的是 cy 这个"变量"，不是当时的值，
        //   直接在 lambda 里用 cy 会拿到循环结束后的 926，列表会跑到面板外面（实测）。
        float srcDropX = rx, srcDropW = rw, srcDropY = cy + rh + 2f * sc;
        AddBtn(s, rx, cy, rw, rh, "set.src", srcName + " ▾", () =>
        {
            if (s.Devices.Count == 0) { s.RefreshDevicesAndOpen(true); return; }
            s.ResDropdown = s.ResDropdown == CamDropdown.Device ? CamDropdown.None : CamDropdown.Device;
            s.DropdownRect = new DocCamRect(srcDropX, srcDropY, srcDropW, Math.Min(s.Devices.Count, 6) * rh);
        }, primary: s.ResDropdown == CamDropdown.Device);
        cy += 40f * sc;

        if (hasFocus)
        {
            DrawText(ctx, "对焦", new DocCamRect(panel.X + 18f * sc, cy, 62f * sc, rh), _fontSm, brMuted, true);
            float half = (rw - 4f * sc) * 0.5f;
            AddBtn(s, rx, cy, half, rh, "set.focus.lock", "锁定", () => s.SetFocusAuto(false),
                primary: !s.FocusAuto, disabled: !focusProp.Usable);
            AddBtn(s, rx + half + 4f * sc, cy, half, rh, "set.focus.auto", "自动", () => s.SetFocusAuto(true),
                primary: s.FocusAuto, disabled: !focusProp.SupportsAuto);
            cy += 40f * sc;
        }

        DrawText(ctx, "画质", new DocCamRect(panel.X + 18f * sc, cy, 62f * sc, rh), _fontSm, brMuted, true);
        var pane = s.Panes[s.ActivePane];
        var flts = new (DocCamFilterMode M, string N)[] { (DocCamFilterMode.Original, "原图"), (DocCamFilterMode.DocumentEnhance, "文档增强"), (DocCamFilterMode.HighContrastBw, "黑白试卷"), (DocCamFilterMode.Invert, "反色") };
        float fw = rw / 4f;
        for (int i = 0; i < 4; i++)
        {
            var f = flts[i];
            AddBtn(s, rx + i * fw, cy, fw - 2f * sc, rh, $"set.flt.{i}", f.N, () => { pane.Filter = f.M; s.MarkDirty(); }, primary: pane.Filter == f.M);
        }
        cy += 40f * sc;

        DrawText(ctx, "分辨率", new DocCamRect(panel.X + 18f * sc, cy, 62f * sc, rh), _fontSm, brMuted, true);
        // 空设备时也要有可读文案（原来 resLabel 为空 → 按钮整个空白）
        string resLabel = s.Camera.IsRunning
            ? $"{s.Camera.CurrentWidth}×{s.Camera.CurrentHeight} ▾"
            : (s.Devices.Count > 0 ? "点此选择分辨率 ▾" : "无设备");
        // 同上：位置先落到局部变量，避免 lambda 捕获被后续 cy += 改掉的变量。
        float resDropX = rx, resDropW = rw, resDropY = cy + rh + 2f * sc;
        AddBtn(s, rx, cy, rw, rh, "set.res", resLabel, () =>
        {
            var list = s.Camera.Resolutions;
            if (list == null || list.Count == 0) { s.RefreshDevicesAndOpen(true); return; }
            s.ResDropdown = s.ResDropdown == CamDropdown.Resolution ? CamDropdown.None : CamDropdown.Resolution;
            s.DropdownRect = new DocCamRect(resDropX, resDropY, resDropW, Math.Min(list.Count, 6) * rh);
        }, active: s.ResDropdown == CamDropdown.Resolution, subtleFill: !s.Camera.IsRunning);
        cy += 40f * sc;

        DrawText(ctx, "画面调节", new DocCamRect(panel.X + 18f * sc, cy, 62f * sc, rh), _fontSm, brMuted, true);
        var adj = new (string Id, string Txt, bool On, Action Act)[]
        {
            ("set.rot", "旋转", pane.RotationDeg != 0, () => { pane.RotateBy(90); s.MarkDirty(); }),
            ("set.mir", "镜像", pane.MirrorHorizontal, () => { pane.MirrorHorizontal = !pane.MirrorHorizontal; s.MarkDirty(); }),
            ("set.zout", "缩小", false, () => { pane.SetZoom(pane.Zoom / 1.25f); s.MarkDirty(); }),
            ("set.zin", "放大", pane.Zoom > 1.02f, () => { pane.SetZoom(pane.Zoom * 1.25f); s.MarkDirty(); }),
            ("set.rst", "复位", false, () => { pane.ResetView(); s.MarkDirty(); }),
        };
        float aw = (rw - 16f * sc) / 5f;
        for (int i = 0; i < adj.Length; i++)
            AddBtn(s, rx + i * (aw + 4f * sc), cy, aw, rh, adj[i].Id, adj[i].Txt, adj[i].Act, active: adj[i].On);

        // 下拉列表由 RenderChrome 在**所有按钮之后**单独画（见 DrawDropdown 的注释）

        return panel;
    }

    /// <summary>
    /// 设置里的下拉列表。画在面板顶端之上，条目点击直接切换。
    /// 最多显示 6 项（再多就要滚动，展台很少见）。
    /// </summary>
    private void DrawDropdown(ID2D1DeviceContext ctx, DocCamSession s, float rowH, float sc,
        ID2D1SolidColorBrush brWhite, ID2D1SolidColorBrush brBorder, ID2D1SolidColorBrush brInk, ID2D1SolidColorBrush brBlueSoft)
    {
        if (s.ResDropdown == CamDropdown.None) return;
        var r = s.DropdownRect;
        if (r.W <= 1f || r.H <= 1f) return;

        var rr = new RoundedRectangle(r.ToRaw(), 6f * sc, 6f * sc);
        ctx.FillRoundedRectangle(rr, brWhite);
        ctx.DrawRoundedRectangle(rr, brBorder, 1f);

        if (s.ResDropdown == CamDropdown.Device)
        {
            int n = Math.Min(s.Devices.Count, 6);
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var item = new DocCamRect(r.X, r.Y + i * rowH, r.W, rowH);
                bool cur = s.DeviceIndex == idx;
                if (cur) ctx.FillRectangle(item.ToRaw(), brBlueSoft);
                AddBtn(s, item.X + 4f * sc, item.Y + 2f * sc, item.W - 8f * sc, item.H - 4f * sc,
                    $"set.devpick.{idx}", "", () => s.SelectDevice(idx), active: cur);
                DrawText(ctx, Truncate(s.Devices[idx].Name, 22), item, _fontSm, brInk, true);
            }
        }
        else
        {
            var list = s.Camera.Resolutions;
            int n = Math.Min(list?.Count ?? 0, 6);
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var item = new DocCamRect(r.X, r.Y + i * rowH, r.W, rowH);
                bool cur = s.ResolutionIndex == idx;
                if (cur) ctx.FillRectangle(item.ToRaw(), brBlueSoft);
                string label = $"{list[idx].Width}×{list[idx].Height}" + (list[idx].Fps > 0 ? $" @{list[idx].Fps}fps" : "");
                AddBtn(s, item.X + 4f * sc, item.Y + 2f * sc, item.W - 8f * sc, item.H - 4f * sc,
                    $"set.respick.{idx}", "", () => s.SelectResolution(idx), active: cur);
                DrawText(ctx, label, item, _fontSm, brInk, true);
            }
        }
    }

    /// <summary>
    /// 抽屉（2026-12-06 三版，用户定稿）：
    ///   · **覆盖在画面上**，不再挤压相机画面（打开抽屉时画面保持原尺寸）；
    ///   · 标签页「相册 / 展台」放**最下面**，大屏上离手近；
    ///   · 内容**从下往上**排：第 1 张在最下面，第 2 张往上叠。
    /// </summary>
    private void DrawRightDrawer(ID2D1DeviceContext ctx, InkEngine app, DocCamSession s, float x, float w, float barY, float sc, ID2D1SolidColorBrush brDrawer, ID2D1SolidColorBrush brWhite, ID2D1SolidColorBrush brBorder, ID2D1SolidColorBrush brInk, ID2D1SolidColorBrush brMuted, ID2D1SolidColorBrush brBlue)
    {
        // 抽屉盖满右侧（从顶部一直到工具条上沿）
        ctx.FillRectangle(new RawRectF(x, 0f, x + w, barY), brDrawer);
        ctx.DrawLine(new Vector2(x, 0f), new Vector2(x, barY), brBorder, 1f);

        float tabH = 44f * sc, halfW = w * 0.5f;
        float tabY = barY - tabH;
        float contentBottom = tabY - 8f * sc;

        // 标签上方一条细分隔线
        using var brSep = ctx.CreateSolidColorBrush(new Color4(0.86f, 0.87f, 0.89f, 1f));
        ctx.DrawLine(new Vector2(x + 10f * sc, tabY), new Vector2(x + w - 10f * sc, tabY), brSep, 1f * sc);

        ctx.PushAxisAlignedClip(new RawRectF(x, 0f, x + w, tabY - 1f), AntialiasMode.Aliased);
        if (s.DrawerTab == 0) DrawAlbumTab(ctx, app, s, x, w, contentBottom, sc, brWhite, brBorder, brInk, brMuted, brBlue);
        else DrawBoothTab(ctx, s, x, w, contentBottom, sc, brWhite, brBorder, brInk, brMuted, brBlue);
        ctx.PopAxisAlignedClip();

        // 标签在底部（选中 = 整块蓝底白字）
        DrawTab(ctx, s, x, tabY, halfW, tabH, sc, "相册", s.Snapshots.Count > 0 ? $" ({s.Snapshots.Count})" : "",
            0, brInk, brMuted, brBorder, brBlue);
        DrawTab(ctx, s, x + halfW, tabY, halfW, tabH, sc, "展台", "", 1, brInk, brMuted, brBorder, brBlue);
    }

    /// <summary>抽屉里的一个标签页：选中态 = 整块蓝底白字（参考产品同款）。</summary>
    private void DrawTab(ID2D1DeviceContext ctx, DocCamSession s, float x, float y, float w, float h, float sc,
        string label, string suffix, int index, ID2D1SolidColorBrush brInk, ID2D1SolidColorBrush brMuted,
        ID2D1SolidColorBrush brBorder, ID2D1SolidColorBrush brBlue)
    {
        bool cur = s.DrawerTab == index;
        string text = label + suffix;
        var r = new DocCamRect(x, y, w, h);
        using var brOnBlue = ctx.CreateSolidColorBrush(White);
        if (cur) ctx.FillRectangle(r.ToRaw(), brBlue);
        DrawText(ctx, text, r, cur ? _fontMd : _fontSm, cur ? brOnBlue : brMuted, false);
        if (!cur) ctx.DrawLine(new Vector2(r.Right, y + 10f * sc), new Vector2(r.Right, y + h - 10f * sc), brBorder, 1f);
        AddBtn(s, x, y, w, h, $"drw.tab.{index}", "", () => s.DrawerTab = index);
    }

    /// <summary>
    /// 相册页（2026-12-06 五改）：**"＋ 导入本地图片"**（用户对照希沃：相册里要有加号）。
    ///   · 空态：正中一块虚线大卡片，点它导入——和希沃那张"或从本地导入图片"一个意思；
    ///   · 有照片：列表底部（最新那张下面）一行"＋ 导入本地图片"，不打断从下往上翻的顺序；
    ///   · 每张照片的操作放进图片里（保存 / 删除小圆钮压在缩略图上），不再占卡片外一行；
    ///   · 点缩略图 = 看这张（填入当前格）；
    ///   · 多选 / 发白板放在**抽屉底部**（86 寸大屏最下面最好点），顶部只留标题 + 清空；
    ///   · **最新的照片贴底**（下方点击最容易；iPhone 相册也是最新的在下方）。
    /// </summary>
    private void DrawAlbumTab(ID2D1DeviceContext ctx, InkEngine app, DocCamSession s, float x, float w, float contentBottom, float sc, ID2D1SolidColorBrush brWhite, ID2D1SolidColorBrush brBorder, ID2D1SolidColorBrush brInk, ID2D1SolidColorBrush brMuted, ID2D1SolidColorBrush brBlue)
    {
        if (s.Snapshots.Count == 0)
        {
            // 空态照希沃：上面一句"怎么进来"，下面一块虚线大加号卡片点它导入。
            float cardH = 92f * sc;
            float cardY = contentBottom - cardH - 76f * sc;
            DrawAlbumImportCard(ctx, s, app, x + 14f * sc, cardY, w - 28f * sc, cardH, sc, brMuted, brBlue);
            DrawText(ctx, "还没有快拍照片\n\n点底部「拍照」把作业收进来，\n或点下面加号导入本地图片",
                new DocCamRect(x + 18f * sc, cardY - 92f * sc, w - 36f * sc, 84f * sc), _fontSm, brMuted, false);
            return;
        }

        using var brWhiteIcon = ctx.CreateSolidColorBrush(White);
        using var brScrim = ctx.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 0.42f));

        // ---- 顶部：标题 + 导入 + 清空（多选模式下只换底部动作条）----
        DrawText(ctx, $"最近照片 ({s.Snapshots.Count})", new DocCamRect(x + 16f * sc, 10f * sc, 150f * sc, 26f * sc), _fontSm, brInk, true);
        AddBtn(ctx, s, x + w - 108f * sc, 11f * sc, 44f * sc, 26f * sc, "drw.import", "＋导入",
            () => s.PickLocalImage(app), subtleFill: true);
        AddBtn(ctx, s, x + w - 62f * sc, 11f * sc, 50f * sc, 26f * sc, "drw.clear",
            s.ClearConfirmArmed ? "再点一次" : "清空",
            () =>
            {
                if (!s.ConfirmDestructive()) return;
                s.ClearSnapshots();
            }, danger: true);

        float actionY = DrawAlbumActionBar(ctx, app, s, x, w, contentBottom, sc);

        // ---- 列表：从下往上，**最新的贴底**；列表上方留出「导入」那一条 ----
        int n = s.Snapshots.Count;
        const float gap = 8f;
        float importH = 36f * sc;
        float listTop = 46f * sc;
        float listBottom = actionY - 6f * sc - importH - 8f * sc;
        float availH = MathF.Max(80f * sc, listBottom - listTop);
        // 照片少的时候卡片**长大**（老师在大屏上要看清作业），但不拉伸变形：
        // 上限按"卡片宽度 × 0.62"卡住（16:9 相机画面放进去基本不走形）。
        float cardW = w - 24f * sc;
        float ch = Math.Clamp(availH / n - gap * sc, 76f * sc, cardW * 0.62f);
        float listH = n * ch + Math.Max(0, n - 1) * gap * sc;
        s.DrawerScrollMax = MathF.Max(0f, listH - availH);
        if (s.ScrollToNewest)
        {
            // 最新的贴在底部 = 列表的"起点"，滚到 0 就看到它。
            s.DrawerScroll = 0f;
            s.ScrollToNewest = false;
        }
        s.DrawerScroll = Math.Clamp(s.DrawerScroll, 0f, s.DrawerScrollMax);
        float scroll = s.DrawerScroll;

        ctx.PushAxisAlignedClip(new RawRectF(x, listTop - 4f * sc, x + w, listBottom + 4f * sc), AntialiasMode.Aliased);
        for (int i = 0; i < n; i++)
        {
            // i=0 → 最新一张（Snapshots[0]），放在最下面；i 越大越旧、越往上。
            var snap = s.Snapshots[i];
            float y = listBottom - (i + 1) * ch - i * gap * sc + scroll;
            bool interactive = y >= listTop - 0.5f && y + ch <= listBottom + 0.5f;
            if (!interactive) continue;

            DrawAlbumCard(ctx, s, snap, new DocCamRect(x + 14f * sc, y, w - 24f * sc, ch), sc,
                brWhite, brBorder, brInk, brBlue, brWhiteIcon, brScrim);
        }
        ctx.PopAxisAlignedClip();

        // ---- 列表底部：＋ 导入本地图片（始终在动作条上方，不随列表滚走）----
        DrawAlbumImportRow(ctx, s, app, x + 14f * sc, listBottom + 4f * sc, w - 28f * sc, importH, sc, brMuted, brBlue);
    }

    /// <summary>相册空态那块虚线加号卡片（照着希沃那张"或从本地导入图片"做的）。</summary>
    private void DrawAlbumImportCard(ID2D1DeviceContext ctx, DocCamSession s, InkEngine app,
        float x, float y, float w, float h, float sc, ID2D1SolidColorBrush brMuted, ID2D1SolidColorBrush brBlue)
    {
        AddBtn(ctx, s, x, y, w, h, "drw.import.big", "", () => s.PickLocalImage(app));
        // 虚线框：D2D 没有原生虚线圆角矩形，用一条短划线画一圈（够用，也不重）。
        using var brDash = ctx.CreateSolidColorBrush(new Color4(0.62f, 0.64f, 0.68f, 0.9f));
        const float dash = 7f, gap = 5f;
        void HLine(float x0, float x1, float yy)
        {
            for (float t = x0; t < x1; t += (dash + gap) * sc)
                ctx.DrawLine(new Vector2(t, yy), new Vector2(MathF.Min(t + dash * sc, x1), yy), brDash, 1.2f * sc);
        }
        void VLine(float yy0, float yy1, float xx)
        {
            for (float t = yy0; t < yy1; t += (dash + gap) * sc)
                ctx.DrawLine(new Vector2(xx, t), new Vector2(xx, MathF.Min(t + dash * sc, yy1)), brDash, 1.2f * sc);
        }
        HLine(x, x + w, y);
        HLine(x, x + w, y + h);
        VLine(y, y + h, x);
        VLine(y, y + h, x + w);

        // 大加号 + 一行小字
        float cx = x + w * 0.5f, cy = y + h * 0.5f - 6f * sc;
        ctx.DrawLine(new Vector2(cx - 12f * sc, cy), new Vector2(cx + 12f * sc, cy), brBlue, 2.2f * sc);
        ctx.DrawLine(new Vector2(cx, cy - 12f * sc), new Vector2(cx, cy + 12f * sc), brBlue, 2.2f * sc);
        DrawText(ctx, "导入本地图片", new DocCamRect(x, cy + 14f * sc, w, 22f * sc), _fontXs, brMuted, false);
    }

    /// <summary>相册列表底部那条「＋ 导入本地图片」（有照片时用，不抢列表的点击区域）。</summary>
    private void DrawAlbumImportRow(ID2D1DeviceContext ctx, DocCamSession s, InkEngine app,
        float x, float y, float w, float h, float sc, ID2D1SolidColorBrush brMuted, ID2D1SolidColorBrush brBlue)
    {
        using var brBg = ctx.CreateSolidColorBrush(new Color4(0.955f, 0.965f, 0.975f, 1f));
        ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(x, y, x + w, y + h), 8f * sc, 8f * sc), brBg);
        float cx = x + 18f * sc, cy = y + h * 0.5f;
        ctx.DrawLine(new Vector2(cx - 6f * sc, cy), new Vector2(cx + 6f * sc, cy), brBlue, 1.8f * sc);
        ctx.DrawLine(new Vector2(cx, cy - 6f * sc), new Vector2(cx, cy + 6f * sc), brBlue, 1.8f * sc);
        DrawText(ctx, "导入本地图片", new DocCamRect(x + 32f * sc, y, w - 40f * sc, h), _fontSm, brMuted, true);
        AddBtn(ctx, s, x, y, w, h, "drw.import", "", () => s.PickLocalImage(app));
    }

    /// <summary>相册底部动作条（普通：不自动保存提示；发白板/保存：全选/动作/取消；对比：收起/已选/退出对比）。返回它的上沿 Y，列表按它收底。</summary>
    private float DrawAlbumActionBar(ID2D1DeviceContext ctx, InkEngine app, DocCamSession s,
        float x, float w, float contentBottom, float sc)
    {
        float actionH = 38f * sc;
        float actionY = contentBottom - actionH;
        var actionRect = new DocCamRect(x + 12f * sc, actionY, w - 24f * sc, actionH);
        using (var brActionBg = ctx.CreateSolidColorBrush(new Color4(0.94f, 0.95f, 0.96f, 1f)))
            ctx.FillRoundedRectangle(new RoundedRectangle(actionRect.ToRaw(), 8f * sc, 8f * sc), brActionBg);

        int pickedCount = s.PickedSnapshots.Count;
        if (s.DrawerMode is DocCamDrawerMode.PickSend or DocCamDrawerMode.PickSave)
        {
            // 发送白板 / 保存共用同一套选择操作（照希沃图一）：全选 ○ | 发白板/保存（N） | 取消
            bool sending = s.DrawerMode == DocCamDrawerMode.PickSend;
            using (var brAll = ctx.CreateSolidColorBrush(Blue))
            using (var brAllWhite = ctx.CreateSolidColorBrush(White))
            using (var brEdge = ctx.CreateSolidColorBrush(new Color4(0.55f, 0.58f, 0.62f, 1f)))
            {
                var circle = new Vector2(actionRect.X + 18f * sc, actionY + 19f * sc);
                if (s.AllPicked)
                {
                    ctx.FillEllipse(new Ellipse(circle, 9f * sc, 9f * sc), brAll);
                    DocCamIcons.Draw(ctx, "check", circle.X, circle.Y, 0.6f * sc, brAllWhite);
                }
                else
                {
                    ctx.DrawEllipse(new Ellipse(circle, 9f * sc, 9f * sc), brEdge, 1.5f * sc);
                }
            }
            AddBtn(ctx, s, actionRect.X + 4f * sc, actionY + 5f * sc, 64f * sc, 28f * sc, "drw.pickall", "",
                () => s.TogglePickAll());
            using (var brText = ctx.CreateSolidColorBrush(Ink))
                DrawText(ctx, "全选", new DocCamRect(actionRect.X + 28f * sc, actionY + 5f * sc, 40f * sc, 28f * sc), _fontXs, brText, true);

            float cancelW = 56f * sc, mainW = 106f * sc;
            AddBtn(ctx, s, actionRect.Right - 4f * sc - cancelW, actionY + 5f * sc, cancelW, 28f * sc,
                "drw.pickcancel", "取消", () => s.ExitDrawerMode(), subtleFill: true);
            AddBtn(ctx, s, actionRect.Right - 10f * sc - cancelW - mainW, actionY + 5f * sc, mainW, 28f * sc,
                sending ? "drw.picksend" : "drw.savedo",
                pickedCount > 0 ? $"{(sending ? "发白板" : "保存")}（{pickedCount} 张）" : (sending ? "发白板" : "保存"),
                () => { if (sending) s.SendPickedToBoard(app); else s.SavePickedToFiles(app); },
                primary: pickedCount > 0, disabled: pickedCount == 0);
        }
        else if (s.DrawerMode == DocCamDrawerMode.Compare)
        {
            // 对比页（照希沃图二）：收起 | 已选 X/2 | 退出对比
            AddBtn(ctx, s, actionRect.X + 4f * sc, actionY + 5f * sc, 64f * sc, 28f * sc, "drw.cmpcollapse",
                "收起", () => { s.DrawerOpen = false; s.MarkDirty(); }, subtleFill: true);
            using (var brCmp = ctx.CreateSolidColorBrush(Ink))
                DrawText(ctx, $"已选 {s.ComparePickIds.Count}/2",
                    new DocCamRect(actionRect.X + 72f * sc, actionY, actionRect.W - 168f * sc, actionH), _fontSm, brCmp, false);
            AddBtn(ctx, s, actionRect.Right - 4f * sc - 88f * sc, actionY + 5f * sc, 88f * sc, 28f * sc,
                "drw.cmpexit", "退出对比", () => s.ExitCompare(), subtleFill: true);
        }
        else
        {
            // 「发本屏」/「多选」都不再占相册动作条：发送统一走右下底栏「发白板」，
            // 点它进选择态（和保存 / 对比教学同一个操作逻辑），这里只留一句提醒。
            using (var brNote = ctx.CreateSolidColorBrush(Muted))
                DrawText(ctx, "照片不自动保存，点底栏「发白板」发送",
                    new DocCamRect(actionRect.X + 10f * sc, actionY + 5f * sc, actionRect.W - 20f * sc, 28f * sc),
                    _fontXs, brNote, true);
        }
        return actionY;
    }

    /// <summary>相册里的一张卡片：缩略图铺满、序号标签、删除钮、多选勾选圈 / 对比左·右标。</summary>
    private void DrawAlbumCard(ID2D1DeviceContext ctx, DocCamSession s, DocCamSnapshot snap, DocCamRect card, float sc,
        ID2D1SolidColorBrush brWhite, ID2D1SolidColorBrush brBorder, ID2D1SolidColorBrush brInk,
        ID2D1SolidColorBrush brBlue, ID2D1SolidColorBrush brWhiteIcon, ID2D1SolidColorBrush brScrim)
    {
        int shownPane = -1;
        int pCount = s.Layout == DocCamLayout.Grid4 ? 4 : (s.Layout == DocCamLayout.Split2 ? 2 : 1);
        for (int p = 0; p < pCount; p++)
            if (s.Panes[p].SnapshotId == snap.Id) { shownPane = p; break; }
        bool active = shownPane >= 0;
        bool picked = s.PickedSnapshots.Contains(snap.Id);
        int compareAt = s.ComparePickIds.IndexOf(snap.Id);
        bool comparePicked = compareAt >= 0;
        bool selected = s.DrawerMode is DocCamDrawerMode.PickSend or DocCamDrawerMode.PickSave
            ? picked
            : s.DrawerMode == DocCamDrawerMode.Compare && comparePicked;
        // 对比选满两张后，没选中的那张压暗（希沃图二的效果），一眼看出"在比哪两张"。
        bool dimmed = s.DrawerMode == DocCamDrawerMode.Compare
                      && s.ComparePickIds.Count >= 2 && !comparePicked;

        // 缩略图铺满整张卡（操作做成浮层压在图上，省掉外面那一行按钮）
        ctx.PushAxisAlignedClip(card.ToRaw(), AntialiasMode.Aliased);
        var tb = EnsureThumb(ctx, snap);
        if (tb != null)
            ctx.DrawBitmap(tb, card.ToVorticeRect(), 1f, BitmapInterpolationMode.Linear, null);
        else
            ctx.FillRectangle(card.ToRaw(), brWhite);
        if (dimmed)
            ctx.FillRectangle(card.ToRaw(), brScrim);
        ctx.PopAxisAlignedClip();

        ctx.DrawRoundedRectangle(new RoundedRectangle(card.ToRaw(), 6f * sc, 6f * sc),
            (active || selected) ? brBlue : brBorder, (active || selected) ? 2f * sc : 1f);

        // 序号压左上（用快拍自身编号：列表顺序变了也不会串号）
        var no = new DocCamRect(card.X + 6f * sc, card.Y + 6f * sc, 26f * sc, 22f * sc);
        ctx.FillRoundedRectangle(new RoundedRectangle(no.ToRaw(), 4f * sc, 4f * sc), brScrim);
        DrawText(ctx, $"{snap.Id}", no, _fontXs, brWhiteIcon, false);

        // 正在查看的那张：缩略图底部给一句「再次点击，回到摄像头」（希沃同款，2026-12-07 用户要）。
        if (active && s.DrawerMode == DocCamDrawerMode.Normal)
        {
            var hint = new DocCamRect(card.X + 4f * sc, card.Bottom - 28f * sc, card.W - 8f * sc, 24f * sc);
            using var brHint = ctx.CreateSolidColorBrush(new Color4(0.10f, 0.12f, 0.16f, 0.78f));
            ctx.FillRoundedRectangle(new RoundedRectangle(hint.ToRaw(), 5f * sc, 5f * sc), brHint);
            DrawText(ctx, "再次点击，回到摄像头", hint, _fontXs, brWhiteIcon, false);
        }

        // **先登记整张卡片、再登记右上角 ×**：
        // 命中测试是倒序遍历（OnPointerDown / OnPointerMove 都从后往前走），
        // 后登记的按钮优先。原来 × 先登记，点叉号实际命中的是卡片 → "点叉号没反应"。
        AddBtn(s, card.X, card.Y, card.W, card.H, $"drw.use.{snap.Id}", "", () =>
        {
            if (s.DrawerMode is DocCamDrawerMode.PickSend or DocCamDrawerMode.PickSave)
            {
                if (!s.PickedSnapshots.Remove(snap.Id)) s.PickedSnapshots.Add(snap.Id);
                s.MarkDirty();
                return;
            }
            if (s.DrawerMode == DocCamDrawerMode.Compare)
            {
                s.ToggleComparePick(snap);
                return;
            }
            if (shownPane >= 0)
            {
                // 再点一次 = 回到摄像头（不是重新打开那张图）
                s.Panes[shownPane].SnapshotId = null;
                s.Panes[shownPane].ResetView();
                s.MarkDirty();
                return;
            }
            s.AssignSnapshotToPane(snap);
        });

        // 右上：删除（浮在缩略图上；相册只放在内存里，删掉不会碰用户的文件）
        float btn = 32f * sc;
        AddBtn(s, card.Right - btn - 6f * sc, card.Y + 6f * sc, btn, btn, $"drw.del.{snap.Id}", "×",
            () => s.DeleteSnapshot(snap.Id), subtleFill: true);

        if (s.DrawerMode != DocCamDrawerMode.Normal)
        {
            bool on = s.DrawerMode == DocCamDrawerMode.Compare ? comparePicked : picked;
            var dot = new DocCamRect(card.Right - 34f * sc, card.Bottom - 32f * sc, 26f * sc, 26f * sc);
            var center = new Vector2(dot.X + 13f * sc, dot.Y + 13f * sc);
            if (on)
            {
                ctx.FillEllipse(new Ellipse(center, 12f * sc, 12f * sc), brBlue);
                DocCamIcons.Draw(ctx, "check", center.X, center.Y, 0.75f * sc, brWhiteIcon);
            }
            else
            {
                ctx.FillEllipse(new Ellipse(center, 12f * sc, 12f * sc), brScrim);
                ctx.DrawEllipse(new Ellipse(center, 12f * sc, 12f * sc), brWhiteIcon, 1.5f * sc);
            }
        }

        // 对比选中的那张标「左 / 右」：老师一眼知道哪张会放在哪一边。
        if (s.DrawerMode == DocCamDrawerMode.Compare && comparePicked)
        {
            var badge = new DocCamRect(card.X + 6f * sc, card.Bottom - 32f * sc, 34f * sc, 24f * sc);
            using var brBadge = ctx.CreateSolidColorBrush(Blue);
            ctx.FillRoundedRectangle(new RoundedRectangle(badge.ToRaw(), 5f * sc, 5f * sc), brBadge);
            DrawText(ctx, compareAt == 0 ? "左" : "右", badge, _fontXs, brWhiteIcon, false);
        }
    }

    private void DrawBoothTab(ID2D1DeviceContext ctx, DocCamSession s, float x, float w, float contentBottom, float sc, ID2D1SolidColorBrush brWhite, ID2D1SolidColorBrush brBorder, ID2D1SolidColorBrush brInk, ID2D1SolidColorBrush brMuted, ID2D1SolidColorBrush brBlue)
    {
        if (s.Devices.Count == 0)
        {
            DrawText(ctx, "未检测到 USB 摄像头 / 展台", new DocCamRect(x + 20f * sc, contentBottom - 160f * sc, w - 40f * sc, 28f * sc), _fontSm, brMuted, false);
            AddBtn(ctx, s, x + 65f * sc, contentBottom - 122f * sc, w - 130f * sc, 34f * sc, "booth.rescan", "重新检测设备", () => s.RefreshDevicesAndOpen(true), primary: true);
            return;
        }

        // 设备同样**从下往上**：第 1 台贴底，第 2 台往上叠。
        const float cardH = 106f, gap = 10f;
        float ch = cardH * sc;
        for (int i = 0; i < s.Devices.Count; i++)
        {
            int idx = i;
            bool isMain = s.DeviceIndex == i;
            float y = contentBottom - (i + 1) * ch - i * gap * sc;
            if (y + ch < 10f * sc) break;

            DrawText(ctx, $"{i + 1}", new DocCamRect(x + 2f * sc, y, 22f * sc, ch), _fontSm, isMain ? brBlue : brMuted, false);
            if (isMain) ctx.DrawLine(new Vector2(x + 1.5f * sc, y), new Vector2(x + 1.5f * sc, y + ch), brBlue, 3f * sc);

            var card = new DocCamRect(x + 24f * sc, y, w - 34f * sc, ch);
            using var brCard = ctx.CreateSolidColorBrush(isMain ? new Color4(0.45f, 0.46f, 0.48f, 1f) : brWhite.Color);
            ctx.FillRectangle(card.ToRaw(), brCard);
            ctx.DrawRectangle(card.ToRaw(), isMain ? brBlue : brBorder, isMain ? 2f : 1f);

            if (isMain)
            {
                var badge = new DocCamRect(card.Right - 56f * sc, card.Y + 6f * sc, 50f * sc, 20f * sc);
                using var brTag = ctx.CreateSolidColorBrush(new Color4(0.24f, 0.25f, 0.27f, 0.9f));
                ctx.FillRoundedRectangle(new RoundedRectangle(badge.ToRaw(), 4f * sc, 4f * sc), brTag);
                DrawText(ctx, "主展台", badge, _fontXs, brWhite, false);
            }
            DocCamIcons.Draw(ctx, "cam_badge", card.X + card.W * 0.5f, card.Y + 42f * sc, sc, isMain ? brWhite : brMuted);
            DrawText(ctx, Truncate(s.Devices[i].Name, 16), new DocCamRect(card.X + 10f * sc, card.Y + 72f * sc, card.W - 20f * sc, 24f * sc), _fontSm, isMain ? brWhite : brInk, true);
            AddBtn(ctx, s, card.X, card.Y, card.W, card.H, $"booth.{i}", "", () => s.SelectDevice(idx));
        }
    }

    private void DrawPane(ID2D1DeviceContext ctx, DocCamSession s, int idx, DocCamRect rect, bool selected, ID2D1SolidColorBrush brBorder, ID2D1SolidColorBrush brBlue, float sc)
    {
        var pane = s.Panes[idx];
        if (s.TryResolvePaneRaw(pane, out var src, out int w, out int h))
        {
            // 位图缓存 key **只跟"这张图会不会变"有关**（2026-12-06 带宽修复）：
            // 原来无条件掺进 LiveSeq，于是"左边实时 + 右边快拍"或"冻结画面"时，
            // 不会变的那几格也每帧重传一遍 14MB 到 GPU。
            long key;
            if (pane.SnapshotId.HasValue)
                key = (pane.SnapshotId.Value << 40) ^ (long)pane.Filter;
            else if (s.Frozen)
                key = (1L << 38) ^ (s.FreezeSeq << 8) ^ (long)pane.Filter;
            else
                key = (s.LiveSeq << 16) ^ (long)pane.Filter;
            if (_paneBitmaps[idx] == null || _paneRenderedKey[idx] != key || _paneBitmaps[idx].PixelSize.Width != w || _paneBitmaps[idx].PixelSize.Height != h)
            {
                // **原图模式不再先拷一份**（2026-12-06 内存/带宽）：原来每帧都
                // BlockCopy 一整幅 14MB 进 scratch，只为让上传有个稳定来源。
                // D2D 的 CreateBitmap/CopyFromMemory 是**同步拷贝**，相机双缓冲也不会
                // 在拷贝中途改这一页，所以直接拿相机/快拍的数组上传就行。
                if (pane.Filter == DocCamFilterMode.Original)
                {
                    UpdateOrCreateBgraBitmap96(ctx, ref _paneBitmaps[idx], src, w, h);
                    _paneScratch[idx] = null;   // 切回原图就把滤镜用的全幅缓冲还给 GC
                }
                else
                {
                    int need = w * h * 4;
                    if (_paneScratch[idx] == null || _paneScratch[idx].Length != need) _paneScratch[idx] = new byte[need];
                    DocCamFilters.ApplyFilter(src, _paneScratch[idx], w, h, pane.Filter);
                    UpdateOrCreateBgraBitmap96(ctx, ref _paneBitmaps[idx], _paneScratch[idx], w, h);
                }
                _paneRenderedKey[idx] = key;
            }

            var bmp = _paneBitmaps[idx];
            if (bmp != null)
            {
                ctx.PushAxisAlignedClip(rect.ToRaw(), AntialiasMode.PerPrimitive);
                bool swap = pane.RotationDeg == 90 || pane.RotationDeg == 270;
                float fit = MathF.Min(rect.W / (swap ? h : w), rect.H / (swap ? w : h));
                float zoom = fit * pane.Zoom;
                var m = Matrix3x2.CreateTranslation(-w * 0.5f, -h * 0.5f)
                      * Matrix3x2.CreateScale(pane.MirrorHorizontal ? -zoom : zoom, zoom)
                      * Matrix3x2.CreateRotation(pane.RotationDeg * MathF.PI / 180f)
                      * Matrix3x2.CreateTranslation(rect.X + rect.W * 0.5f + pane.PanX, rect.Y + rect.H * 0.5f + pane.PanY);
                var prev = ctx.Transform;
                ctx.Transform = m * prev;
                ctx.DrawBitmap(bmp, new Vortice.Mathematics.Rect(0, 0, w, h), 1f, BitmapInterpolationMode.Linear, null);
                ctx.Transform = prev;
                ctx.PopAxisAlignedClip();
            }
        }
        if (selected) ctx.DrawRoundedRectangle(new RoundedRectangle(rect.ToRaw(), 6f * sc, 6f * sc), brBlue, 2f * sc);
        else if (s.Layout != DocCamLayout.Single) ctx.DrawRoundedRectangle(new RoundedRectangle(rect.ToRaw(), 6f * sc, 6f * sc), brBorder, 1f);
    }

    private void DrawCountdown(ID2D1DeviceContext ctx, DocCamSession s, float canvasW, float barY, float sc, ID2D1SolidColorBrush brBlue, ID2D1SolidColorBrush brWhite)
    {
        if (!s.CountdownActive) return;
        float cx = canvasW * 0.5f, cy = barY * 0.45f;
        using var brBg = ctx.CreateSolidColorBrush(new Color4(0.08f, 0.10f, 0.14f, 0.82f));
        ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), 64f * sc, 64f * sc), brBg);
        ctx.DrawEllipse(new Ellipse(new Vector2(cx, cy), 64f * sc, 64f * sc), brBlue, 3.5f * sc);
        DrawText(ctx, $"{s.CountdownRemainingSec}", new DocCamRect(cx - 50f * sc, cy - 36f * sc, 100f * sc, 72f * sc), _fontCount, brWhite, false);
        var pill = new DocCamRect(cx - 86f * sc, cy + 76f * sc, 172f * sc, 30f * sc);
        ctx.FillRoundedRectangle(new RoundedRectangle(pill.ToRaw(), 15f * sc, 15f * sc), brBg);
        DrawText(ctx, "延时拍照中 · 再点取消", pill, _fontXs, brWhite, false);
    }

    private void DrawAllButtons(ID2D1DeviceContext ctx, DocCamSession s, float sc, ID2D1SolidColorBrush brBlue, ID2D1SolidColorBrush brHover, ID2D1SolidColorBrush brBlueSoft, ID2D1SolidColorBrush brBlueMuted, ID2D1SolidColorBrush brBorder, ID2D1SolidColorBrush brWhite, ID2D1SolidColorBrush brDanger, ID2D1SolidColorBrush brInk, ID2D1SolidColorBrush brMuted)
    {
        foreach (var btn in s.Buttons)
        {
            if (string.IsNullOrEmpty(btn.Label)) continue;
            bool hover = btn.Id == s.HoverBtnId && !btn.Disabled;
            var rr = new RoundedRectangle(btn.Rect.ToRaw(), 6f * sc, 6f * sc);
            if (btn.IsTile)
            {
                // 选中态：圆角整格填蓝 + 白色图标文字（参考产品同款）
                var inner = new DocCamRect(btn.Rect.X + 1.5f * sc, btn.Rect.Y + 1.5f * sc, btn.Rect.W - 3f * sc, btn.Rect.H - 3f * sc);
                var trr = new RoundedRectangle(inner.ToRaw(), 8f * sc, 8f * sc);
                if (btn.Active) ctx.FillRoundedRectangle(trr, brBlue);
                else if (hover) ctx.FillRoundedRectangle(trr, brHover);

                ID2D1SolidColorBrush fg;
                if (btn.Active) fg = brWhite;
                else if (btn.Disabled) fg = brMuted;
                else fg = brInk;

                DocCamIcons.Draw(ctx, btn.IconKey, btn.Rect.X + btn.Rect.W * 0.5f, btn.Rect.Y + 20f * sc, sc, fg);
                DrawText(ctx, btn.Label, new DocCamRect(btn.Rect.X, btn.Rect.Y + 34f * sc, btn.Rect.W, 16f * sc), _fontXs, fg, false);
                // 角标（相册张数）：画在格子右上，小蓝点白字——一眼看到"里面有几张"。
                if (!string.IsNullOrEmpty(btn.Badge))
                {
                    float bw = MathF.Max(16f * sc, (btn.Badge.Length * 7f + 8f) * sc);
                    var b = new DocCamRect(btn.Rect.X + btn.Rect.W - bw - 2f * sc, btn.Rect.Y + 3f * sc, bw, 14f * sc);
                    using var brBadge = ctx.CreateSolidColorBrush(new Color4(0.00f, 0.584f, 0.910f, 1f));
                    ctx.FillRoundedRectangle(new RoundedRectangle(b.ToRaw(), 7f * sc, 7f * sc), brBadge);
                    DrawText(ctx, btn.Badge, b, _fontXs, brWhite, false);
                }
                // 色点（批注格显示当前笔色）：白圈 + 实色心 + 一圈淡边，
                // 蓝底、白底、以及"笔色是白的"三种情况都读得出来。
                if (btn.Swatch.HasValue)
                {
                    var c = new Vector2(btn.Rect.X + btn.Rect.W - 12f * sc, btn.Rect.Y + 11f * sc);
                    using var brRing = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.95f));
                    ctx.FillEllipse(new Ellipse(c, 5.5f * sc, 5.5f * sc), brRing);
                    using var brSw = ctx.CreateSolidColorBrush(btn.Swatch.Value);
                    ctx.FillEllipse(new Ellipse(c, 4f * sc, 4f * sc), brSw);
                    using var brSwEdge = ctx.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 0.22f));
                    ctx.DrawEllipse(new Ellipse(c, 5.5f * sc, 5.5f * sc), brSwEdge, 1f);
                }
                continue;
            }
            if (btn.Primary)
            {
                ctx.FillRoundedRectangle(rr, brBlue);
                DrawText(ctx, btn.Label, btn.Rect, _fontSm, brWhite, false);
            }
            else if (btn.SubtleFill)
            {
                // 低调按钮：**深色画布上**用半透明深底+白字；
                // **白色面板上**用浅蓝底+深字（否则白字糊在白底上，出图实测"重新检测"整个空白）。
                if (btn.DarkSurface)
                {
                    using var brSubtleBg = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.14f));
                    ctx.FillRoundedRectangle(rr, brSubtleBg);
                    ctx.DrawRoundedRectangle(rr, brBorder, 1f);
                    DrawText(ctx, btn.Label, btn.Rect, _fontXs, brWhite, false);
                }
                else
                {
                    using var brLightBg = ctx.CreateSolidColorBrush(new Color4(0.90f, 0.94f, 0.99f, 1f));
                    ctx.FillRoundedRectangle(rr, brLightBg);
                    ctx.DrawRoundedRectangle(rr, brBorder, 1f);
                    DrawText(ctx, btn.Label, btn.Rect, _fontXs, brBlue, false);
                }
            }
            else
            {
                using var brGhost = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.08f));
                if (btn.Active) ctx.FillRoundedRectangle(rr, brBlueSoft);
                else if (hover) ctx.FillRoundedRectangle(rr, brHover);
                else ctx.FillRoundedRectangle(rr, brGhost);
                ctx.DrawRoundedRectangle(rr, btn.Active ? brBlue : brBorder, 1f);
                DrawText(ctx, btn.Label, btn.Rect, _fontXs, btn.Danger ? brDanger : (btn.Active ? brWhite : brInk), false);
            }
        }
    }

    private ID2D1Bitmap EnsureThumb(ID2D1DeviceContext ctx, DocCamSnapshot snap)
    {
        if (snap == null) return null;
        if (_thumbBitmaps.TryGetValue(snap.Id, out var tb) && tb != null) return tb;
        // **缩略图按卡片大小缩一次再上显存**（2026-12-06 内存修复）：
        // 原来直接拿 1600 长边的快拍建位图——每张 5.5MB 显存，24 张就是 130MB+，
        // 而它最后只画在 280×104 的卡片里。ThumbBgra 是拍照时一次缩好的
        // （最长边 512 ≈ 0.5MB），发白板/看快拍仍用原数组，画质不受影响。
        if (snap.ThumbBgra != null && snap.ThumbWidth > 0 && snap.ThumbHeight > 0)
            tb = CreateBgraBitmap96(ctx, snap.ThumbBgra, snap.ThumbWidth, snap.ThumbHeight);
        else if (snap.Bgra != null && snap.Width > 0 && snap.Height > 0)
        {
            var (thumb, tw, th) = DocCamFilters.Downscale(snap.Bgra, snap.Width, snap.Height, DocCamRender.ThumbSide);
            if (thumb != null && tw > 0 && th > 0)
                tb = CreateBgraBitmap96(ctx, thumb, tw, th);
        }
        if (tb != null) _thumbBitmaps[snap.Id] = tb;
        return tb;
    }

    private static void UpdateOrCreateBgraBitmap96(ID2D1DeviceContext ctx, ref ID2D1Bitmap slot, byte[] bgra, int w, int h)
    {
        if (ctx == null || bgra == null || w <= 0 || h <= 0) return;
        if (slot != null && slot.PixelSize.Width == w && slot.PixelSize.Height == h)
        {
            var hPin = GCHandle.Alloc(bgra, GCHandleType.Pinned);
            try { slot.CopyFromMemory(hPin.AddrOfPinnedObject(), (uint)(w * 4)); return; }
            catch { slot.Dispose(); slot = null; }
            finally { hPin.Free(); }
        }
        slot?.Dispose();
        slot = CreateBgraBitmap96(ctx, bgra, w, h);
    }

    private static ID2D1Bitmap CreateBgraBitmap96(ID2D1DeviceContext ctx, byte[] bgra, int w, int h)
    {
        if (ctx == null || bgra == null || w <= 0 || h <= 0) return null;
        var props = new BitmapProperties1(
            new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            96f, 96f, BitmapOptions.None);
        var handle = GCHandle.Alloc(bgra, GCHandleType.Pinned);
        try
        {
            return ctx.CreateBitmap(new SizeI(w, h), handle.AddrOfPinnedObject(), (uint)(w * 4), props);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DocCam] CreateBitmap 失败: {ex.Message}");
            return null;
        }
        finally { handle.Free(); }
    }

    private static void DrawFlushBg(ID2D1DeviceContext ctx, DocCamRect dock, float sc, ID2D1SolidColorBrush brDock, ID2D1SolidColorBrush brBorder)
    {
        var rr = new RoundedRectangle(new RawRectF(dock.X, dock.Y, dock.Right, dock.Bottom + 8f * sc), 6f * sc, 6f * sc);
        ctx.FillRoundedRectangle(rr, brDock);
        ctx.DrawRoundedRectangle(rr, brBorder, 1f);
    }

    private static void ComputePaneRects(DocCamRect s, DocCamLayout layout, DocCamRect[] dst, float gap)
    {
        if (layout == DocCamLayout.Single) { dst[0] = s; return; }
        float pw = (s.W - gap) * 0.5f;
        if (layout == DocCamLayout.Split2) { dst[0] = new(s.X, s.Y, pw, s.H); dst[1] = new(s.X + pw + gap, s.Y, pw, s.H); return; }
        float ph = (s.H - gap) * 0.5f;
        dst[0] = new(s.X, s.Y, pw, ph); dst[1] = new(s.X + pw + gap, s.Y, pw, ph);
        dst[2] = new(s.X, s.Y + ph + gap, pw, ph); dst[3] = new(s.X + pw + gap, s.Y + ph + gap, pw, ph);
    }

    private static void AddTile(DocCamSession s, float x, float y, float w, float h, string id, string label, string icon, Action click, bool primary = false, bool active = false, bool disabled = false, string badge = "", Vortice.Mathematics.Color4? swatch = null)
        => s.Buttons.Add(new DocCamButton { Id = id, Label = label, IconKey = icon, Rect = new(x, y, w, h), Primary = primary, Active = active, Disabled = disabled, IsTile = true, Badge = badge, Swatch = swatch, OnClick = click });

    private static void AddBtn(ID2D1DeviceContext _, DocCamSession s, float x, float y, float w, float h, string id, string label, Action click, bool primary = false, bool active = false, bool danger = false, bool subtleFill = false, bool darkSurface = false, bool disabled = false)
        => s.Buttons.Add(new DocCamButton { Id = id, Label = label, Rect = new(x, y, w, h), Primary = primary, Active = active, Danger = danger, SubtleFill = subtleFill, DarkSurface = darkSurface, Disabled = disabled, OnClick = click });

    private static void AddBtn(DocCamSession s, float x, float y, float w, float h, string id, string label, Action click, bool primary = false, bool active = false, bool danger = false, bool subtleFill = false, bool darkSurface = false, bool disabled = false)
        => s.Buttons.Add(new DocCamButton { Id = id, Label = label, Rect = new(x, y, w, h), Primary = primary, Active = active, Danger = danger, SubtleFill = subtleFill, DarkSurface = darkSurface, Disabled = disabled, OnClick = click });

    private static void DrawText(ID2D1DeviceContext ctx, string text, DocCamRect r, IDWriteTextFormat fmt, ID2D1SolidColorBrush brush, bool leftAlign)
    {
        if (string.IsNullOrEmpty(text) || fmt == null) return;
        fmt.TextAlignment = leftAlign ? TextAlignment.Leading : TextAlignment.Center;
        fmt.ParagraphAlignment = ParagraphAlignment.Center;
        ctx.DrawText(text, fmt, r.ToRaw(), brush);
    }

    private static string Truncate(string s, int max) => string.IsNullOrEmpty(s) ? "" : (s.Length <= max ? s : s[..(max - 1)] + "…");
}
