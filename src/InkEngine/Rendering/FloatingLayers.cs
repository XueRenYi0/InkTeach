// [职责] 浮动图元登记表：画在内容层之上、不进分块缓存的每样东西，这一帧占窗口里哪几块。
// [测试] --unittest FloatingLayers

using System.Numerics;

namespace InkEngine;

/// <summary>一帧里浮动图元占的矩形（窗口坐标）。空矩形不收；复用同一份 List，不分配。</summary>
internal sealed class FloatingRects
{
    public readonly List<RectF> Items = new();
    public void Add(RectF r) { if (!r.IsEmpty) Items.Add(r); }
    public void Clear() => Items.Clear();

    /// <summary>外接框（只给 Trace 打印用）。</summary>
    public RectF Bounds
    {
        get
        {
            var b = RectF.Empty;
            foreach (var r in Items) b.Add(r);
            return b;
        }
    }
}

/// <summary>
/// 登记表里的一行。<paramref name="Id"/> 和 <see cref="OverlayLayerManager"/> 里管输入的那份同名；
/// <paramref name="Collect"/> 把它**这一帧**占的矩形加进清单（含投影、描边的外扩），不显示就什么都不加。
/// </summary>
internal readonly record struct FloatingLayer(
    string Id, Action<InkEngine, OverlayWindow, FloatingRects> Collect);

/// <summary>
/// 浮动图元登记表。脏区（<c>Overlay.ComputeTransientBounds</c>）和多屏跳帧
/// （<see cref="WindowSkipScheduler"/>）都只读这一张表：新加一个浮层，在 <see cref="All"/> 里加一行就够。
///
/// 三条纪律：
///   · 矩形一律**窗口坐标**：画布上的过 <c>CanvasRectToWindow</c>，屏幕上的过 <c>ScreenRectToWindow</c>；
///   · 只报**当前**位置。移走 / 关掉之后的旧位置由窗口自己的最近两帧历史擦（<c>_transientHistory</c>），
///     不要在浮层状态里另存“上一帧矩形”——那份状态多个窗口共用，双屏时会互相覆盖；
///   · 每样东西各报一块，不并成大盒子：左上角一个框 + 右下角一条，并起来就等于整屏。
///
/// 滚动条也单独登记一块，由每窗的双缓冲历史统一清理。
/// </summary>
internal static class FloatingLayers
{
    internal static readonly FloatingLayer[] All =
    {
        new("ink", ActiveInk),
        new("polyline", PolylineDraft),
        new("radial", RadialPalette),
        new("assistivedot", AssistiveDot),
        new("laser", Laser),
        new("cursor", ToolCursor),
        new("toucherase", TouchErase),
        new("alignpulse", AlignPulse),
        new("marquee", Marquee),
        new("capture", FullWindowModal),
        new("library", LibraryPanel),
        new("libraryghost", LibraryGhost),
        new("ppt", PageBar),
        new("pageedge", PageEdges),
        new("scrollbar", ScrollBar),
        new("replay", Replay),
        new("timer", TimerCard),
        new("roll", RollCard),
        new("noise", NoiseMeter),
        new("docresume", DocResumeCard),
        new("docoverview", DocOverviewSidebar),
        new("tooltip", Tooltip),
        new("toast", Toast),
        new("selection", SelectionFrame),
        new("selectionbar", SelectionBar),
        new("selectiondemo", SelectionDemo),
        new("selectionpopup", SelectionPopups),
        new("selectionreadout", SelectionReadouts),
        new("vertexghost", VertexGhost),
        new("inclination", Inclination),
        new("stepsnap", StepSnap),
        new("anchorsnap", AnchorSnap),
        new("relationsnap", RelationSnap),
        new("hud", Huds),
    };

    /// <summary>把这一帧所有浮动图元在 <paramref name="w"/> 里占的矩形收进 <paramref name="into"/>（先清空）。</summary>
    internal static void CollectAll(InkEngine app, OverlayWindow w, FloatingRects into)
    {
        into.Clear();
        foreach (var layer in All) layer.Collect(app, w, into);
    }

    /// <summary>带投影的卡片往外让多少：4px 余量 + 投影最远半径；unit = 逻辑 → 物理的倍数。</summary>
    private static float CardPad(InkEngine app, float unit)
        => (4f + app.FloatingTheme.ShadowReachLogical) * unit;

    /// <summary>屏幕坐标的卡片：余量固定 4 像素，投影按这扇窗的 DPI 放大。</summary>
    private static void AddScreenCard(InkEngine app, OverlayWindow w, FloatingRects r, in RectF screenRect)
    {
        if (screenRect.IsEmpty) return;
        r.Add(w.ScreenRectToWindow(screenRect)
            .Inflate(4f + app.FloatingTheme.ShadowReachLogical * w.Dpi / 96f));
    }

    private static void ScrollBar(InkEngine app, OverlayWindow w, FloatingRects r)
        => r.Add(w.ScrollBarDirtyBounds(app));

    // ---- 书写与指针 ------------------------------------------------------

    /// <summary>正在写的那一笔 + 预测尾（尾巴伸在笔尖前面，漏了会被裁掉）。</summary>
    private static void ActiveInk(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.ActiveStroke != null)
        {
            r.Add(w.CanvasRectToWindow(app.ActiveStroke.PaddedBounds));
            // B4（2026-10-08）：预测尾又回来了——它**伸在笔尖前面**，必须算进脏区，
            // 否则被裁剪（那正是"尾巴在画、屏幕上看不见"的根因）。
            if (app.PredictTailActive)
            {
                var tb = RectF.Empty;
                foreach (var p in app.PredictTailPoints) tb.Add(p.X, p.Y);
                if (!tb.IsEmpty)
                    r.Add(w.CanvasRectToWindow(tb.Inflate(MathF.Max(2f, app.PredictTailWidth))));
            }
        }
    }

    /// <summary>折线草稿。</summary>
    private static void PolylineDraft(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        // 折线草稿：已落点 ∪ 指针（末段预览跟着指针走，每一帧都要擦旧画新）。
        if (app.PolylineActive)
        {
            var pb = app.PolylineDraftBounds();
            if (!pb.IsEmpty) r.Add(w.CanvasRectToWindow(pb));
        }
    }

    /// <summary>呼出盘。</summary>
    private static void RadialPalette(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        // 呼出盘（Ctrl+Q）：固定画在盘心，但轨迹线跟着指针、内容随扇区变——
        // 脏区按"盘 ＋ 投影 ＋ 盘下那行字 ∪ 当前指针"给（盘一转、线一动，旧像素才擦得掉）。
        if (app.RadialPaletteActive)
        {
            float rad = (96f + app.FloatingTheme.ShadowReachLogical + 4f) * app.DpiScale;
            var box = RectF.Empty;
            box.Add(app.RadialCenterX - rad, app.RadialCenterY - rad);
            box.Add(app.RadialCenterX + rad, app.RadialCenterY + rad);
            box.Add(app.RadialCenterX, app.RadialCenterY + rad + 56f * app.DpiScale);  // 悬停字条
            box.Add(app.PointerX, app.PointerY);
            r.Add(w.CanvasRectToWindow(box));
        }
    }

    /// <summary>常驻小白点。</summary>
    private static void AssistiveDot(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (!app.AssistiveDotVisible) return;
        r.Add(w.ScreenRectToWindow(app.AssistiveDot.DotRect(app.AssistiveDotScreenRect(), app.UiUnit))
            .Inflate(8f * app.UiUnit));
    }

    /// <summary>激光轨迹。</summary>
    private static void Laser(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        var laser = app.Laser;
        if (laser.Visible)
        {
            // 轨迹只有红边 + 白芯，最外半径就是 0.5 × 主带直径；再加 12px
            // 兜住抗锯齿、圆帽和转向处的斜接。以前那圈 1.6d 的柔光已经撤掉，
            // 不能再按旧系数留 —— 那样会把脏区白放大两三倍，长轨迹时反而拖慢。
            float d = MathF.Max(6f, laser.MaxWidthLogical * app.DpiScale);
            float pad = d * 0.5f + 12f;
            var b = RectF.Empty;
            foreach (var s in laser.Strokes)
                foreach (var p in s.Points) b.Add(p.X, p.Y);
            if (!b.IsEmpty) r.Add(w.CanvasRectToWindow(b.Inflate(pad)));
        }
    }

    /// <summary>自绘的落点反馈（橡皮方框 / 圆环、笔尖环、荧光笔圆盘）：跟着笔迹走，所以是画布坐标。</summary>
    private static void ToolCursor(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.DrawnCursor == InkEngine.ToolCursorShape.None) return;
        float rad = app.DrawnCursorRadius;
        var c = RectF.Empty;
        c.Add(app.PointerX - rad, app.PointerY - rad);
        c.Add(app.PointerX + rad, app.PointerY + rad);
        r.Add(w.CanvasRectToWindow(c));
    }

    /// <summary>多指擦（三指 / 手掌）的落点反馈：以所有触点的中心为准。</summary>
    private static void TouchErase(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (!app.TouchEraseSessionActive || !app.TouchEraseCenter(out var ec)) return;
        float pad = app.TouchEraseSessionPixel
            ? MathF.Max(app.PixelEraserCursorHalfWidthPx, app.PixelEraserCursorHalfHeightPx) + 8f
            : app.EraserRadius * 1.35f + 10f;
        var box = RectF.Empty;
        box.Add(ec.X - pad, ec.Y - pad);
        box.Add(ec.X + pad, ec.Y + pad);
        r.Add(w.CanvasRectToWindow(box));
    }

    /// <summary>对象吸附的短亮。</summary>
    private static void AlignPulse(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        // 对象吸附的短亮：吸附瞬间只在目标处亮 220ms，不写字、不常驻。
        if (app.AlignSnapPulseActive && app.AlignSnapPulseKind != InkEngine.AlignSnapKind.None)
        {
            float dpi = app.DpiScale;
            var p = app.AlignSnapPulsePoint;
            var b = RectF.Empty;
            if (app.AlignSnapPulseKind == InkEngine.AlignSnapKind.Point)
            {
                b.Add(p.X - 24f * dpi, p.Y - 24f * dpi);
                b.Add(p.X + 24f * dpi, p.Y + 24f * dpi);
            }
            else if (app.AlignSnapPulseKind == InkEngine.AlignSnapKind.Horizontal)
            {
                float h = app.AlignSnapPulseHalfLen + 8f * dpi;
                b.Add(p.X - h, p.Y - 8f * dpi);
                b.Add(p.X + h, p.Y + 8f * dpi);
            }
            else
            {
                float h = app.AlignSnapPulseHalfLen + 8f * dpi;
                b.Add(p.X - 8f * dpi, p.Y - h);
                b.Add(p.X + 8f * dpi, p.Y + h);
            }
            r.Add(w.CanvasRectToWindow(b));
        }
    }

    /// <summary>框选矩形。</summary>
    private static void Marquee(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.MarqueeActive)
        {
            var m = RectF.Empty;
            m.Add(app.MqMinX, app.MqMinY);
            m.Add(app.MqMaxX, app.MqMaxY);
            m = w.CanvasRectToWindow(m);       // 框选矩形是画布坐标，脏区要窗口坐标
            r.Add(m.Inflate(3f));
        }
    }

    /// <summary>截图取景、屏幕吸管、反馈群二维码：遮罩铺满整窗、每帧都在动，整窗都算。</summary>
    private static void FullWindowModal(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.CaptureActive || app.ColorPickActive || app.FeedbackQrVisible)
            r.Add(w.FullWindowRect);
    }

    // ---- 面板、条与卡片 --------------------------------------------------

    /// <summary>图库面板（含抽屉和菜单）。</summary>
    private static void LibraryPanel(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        // 图库面板：开合、悬停高亮、勾选都会变。
        if (app.LibraryPanelVisibleNow && !app.LibraryPlacementMode)
        {
            float pad = CardPad(app, app.UiUnit);
            r.Add(w.CanvasRectToWindow(app.LibraryPanelRectNow()).Inflate(pad));
            if (app.LibraryCategoriesOpen)
                r.Add(w.CanvasRectToWindow(app.LibraryDrawerRectNow()).Inflate(pad));
            if (app.LibraryMenu != 0)
                r.Add(w.CanvasRectToWindow(app.LibraryMenuRect()).Inflate(pad));
        }
    }

    /// <summary>拿起收藏时跟着指针的虚影。</summary>
    private static void LibraryGhost(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        // 跟随鼠标的收藏虚影：它每帧都在动，必须和光标圈同一套脏区，
        // 否则只会画在上一块脏区里（表现为“虚影只能在屏幕某一块矩形里移动”）。
        if (app.LibraryGhostVisibleNow && app.LibraryUseSelected?.Strokes != null)
        {
            var box = EditRegion.Of(app.LibraryUseSelected.Strokes);
            if (!box.IsEmpty)
            {
                var move = app.LibraryPlacementMatrix(app.LibraryUseSelected.Strokes,
                                                      app.PointerX, app.PointerY);
                var world = new RectF
                {
                    MinX = box.MinX + move.M31, MinY = box.MinY + move.M32,
                    MaxX = box.MaxX + move.M31, MaxY = box.MaxY + move.M32,
                };
                r.Add(w.CanvasRectToWindow(world).Inflate(8f * app.DpiScale));
            }
        }
    }

    /// <summary>底部页码条，含它上面的页号面板、菜单和白板背景浮层（几何统一在 PptChromeBounds）。</summary>
    private static void PageBar(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.AnyPageBarVisible) AddScreenCard(app, w, r, app.PptChromeBounds());
    }

    /// <summary>左右边缘翻页条。**左右分开报**：合成一块会变成横跨整屏的带子。</summary>
    private static void PageEdges(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (!app.PageEdgeVisible) return;
        AddScreenCard(app, w, r, app.PageEdgeGroupRect(left: true));
        AddScreenCard(app, w, r, app.PageEdgeGroupRect(left: false));
    }

    /// <summary>回放控制条 + 正在“长”的那一条笔迹。</summary>
    private static void Replay(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (!app.Replay.Active) return;
        AddScreenCard(app, w, r, app.Replay.BarRect());
        int idx = app.Replay.CurrentIndex;
        if (idx >= 0 && idx < app.Replay.Strokes.Count)
            r.Add(w.CanvasRectToWindow(app.Replay.Strokes[idx].PaddedBounds.Inflate(4f * w.Dpi / 96f)));
    }

    /// <summary>课堂计时卡片。</summary>
    private static void TimerCard(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.Timer.CardOpen) AddScreenCard(app, w, r, app.Timer.CardRect());
    }

    /// <summary>课堂点名卡片。</summary>
    private static void RollCard(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.Roll.CardOpen) AddScreenCard(app, w, r, app.Roll.CardRect());
    }

    /// <summary>课堂分贝仪：角落徽章 + 弹层；全屏特效和壁纸开着时就是整屏（几何统一在 BoundsScreenRect，余量已含）。</summary>
    private static void NoiseMeter(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        var b = app.NoiseMeter.BoundsScreenRect(app);
        if (!b.IsEmpty) r.Add(w.ScreenRectToWindow(b));
    }

    /// <summary>文档恢复提示卡。</summary>
    private static void DocResumeCard(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.DocSync.PromptVisible && app.DocView.IsOpen)
            AddScreenCard(app, w, r, app.DocSyncCardRect());
        else if (app.DocResumeVisible && app.DocView.IsOpen)
            AddScreenCard(app, w, r, app.DocResumeCardRect());
    }

    private static void DocOverviewSidebar(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.DocOverviewVisibleNow) AddScreenCard(app, w, r, app.DocOverviewRectNow());
    }

    /// <summary>引擎侧悬停提示。</summary>
    private static void Tooltip(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.TooltipShown) AddScreenCard(app, w, r, w.TooltipCardRect(app));
    }

    /// <summary>轻提示。<c>ToastRect</c> 给的已经是窗口坐标。</summary>
    private static void Toast(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.ToastVisible) r.Add(w.ToastRect(app).Inflate(4f * w.Dpi / 96f));
    }

    // ---- 选中对象 --------------------------------------------------------

    /// <summary>选中框、手柄和旋转柄。**不能只算对象自己的包围盒**：光晕、手柄都伸在框外。</summary>
    private static void SelectionFrame(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.Doc.Selected.Count == 0) return;
        // 拖动预览期间框是"实时"的（模型还没动，见 LiveSelectionFrame）：
        // 脏区必须跟着它走，否则框和手柄会在新位置上留下擦不掉的残影。
        var frame = app.LiveSelectionFrame;
        var sb = frame.CanvasAabb;
        float dpi = app.FurnitureDpi;      // 手柄 / 条 / 面板 / 读数：屏幕恒定
        float margin = SelectionHandles.VisualSizeLogical * 0.5f * dpi + 6f * dpi;
        // 手柄画在**最小操作框**上（小对象时比真实框大一圈），脏区也按它算。
        var ui = SelectionHandles.UiBox(sb, dpi).Inflate(margin);

        // **特殊点手柄可能落在选区外**（双曲线虚轴端点 / 焦点、抛物线焦点等在框外时）：
        // 2026-12-23 实机："有时候选中以后再点击一下才出来特殊点"——漏算这一块，手柄会被脏区裁掉，
        // 要等下一次点击（重新算脏区）才出现。把所有定义元素手柄的外接也并进脏区。
        if (app.Doc.Selected.Count == 1
            && SelectionHandles.ShapeEditable(app.Doc.Selected, out var shapeSel))
        {
            Span<ShapeHandle> shs = stackalloc ShapeHandle[12];
            int sn = SelectionHandles.ShapeHandlesOf(shapeSel, shs);
            float hr = SelectionHandles.VisualSizeLogical * 0.5f * dpi + 4f * dpi;
            // 拖动预览（整体移动 / 旋转 / 四角等比缩放）：数学手柄实时跟着 DragPreviewMatrix 走，
            // 脏区两块（旧位 ∪ 新位）都算进来，否则放大时手柄在旧位置留残影。
            Matrix3x2? hPrev = app.DragPreviewActive ? app.DragPreviewMatrix : null;
            for (int i = 0; i < sn; i++)
            {
                var oldHp = SelectionHandles.ShapeHandleCanvasPosition(shapeSel, shs[i]);
                ui.Add(oldHp.X - hr, oldHp.Y - hr);
                ui.Add(oldHp.X + hr, oldHp.Y + hr);
                var hp = OverlayWindow.ShapeHandleDrawPosition(shapeSel, shs[i], hPrev);
                ui.Add(hp.X - hr, hp.Y - hr);
                ui.Add(hp.X + hr, hp.Y + hr);
            }
            // 立体几何四角等比缩放柄：撞到几何控制点时会被外扩到框外（见 SolidCornerGripPosition），
            // 脏区必须把外扩后的新旧位置都收进来，否则平移 / 缩放后框角外侧会留下残影。
            if (Stroke.UsesCornerGrips(shapeSel.Kind))
            {
                float cr = 3.8f * dpi + 2.5f * dpi;
                Span<SelHandle> solidCorners = stackalloc SelHandle[]
                {
                    SelHandle.TopLeft, SelHandle.TopRight,
                    SelHandle.BottomLeft, SelHandle.BottomRight,
                };
                var oldFrame = SelectionHandles.FrameOf(app.Doc.Selected);
                for (int i = 0; i < solidCorners.Length; i++)
                {
                    var curGrip = SelectionHandles.SolidCornerGripPosition(
                        shapeSel, solidCorners[i], frame, dpi, hPrev);
                    ui.Add(curGrip.X - cr, curGrip.Y - cr);
                    ui.Add(curGrip.X + cr, curGrip.Y + cr);
                    var prevGrip = SelectionHandles.SolidCornerGripPosition(
                        shapeSel, solidCorners[i], oldFrame, dpi);
                    ui.Add(prevGrip.X - cr, prevGrip.Y - cr);
                    ui.Add(prevGrip.X + cr, prevGrip.Y + cr);
                }
            }
        }

        var rot = SelectionHandles.CanvasPosition(SelHandle.Rotate, frame, dpi);
        float grip = SelectionHandles.RotateGripLogical * 0.5f * dpi + 3f * dpi;
        ui.Add(rot.X - grip, rot.Y - grip);
        ui.Add(rot.X + grip, rot.Y + grip);
        if (OverlayWindow.IsHiddenFuncClipDrag(app))
        {
            var clipFrame = w.HiddenAxesClipFrameCanvas(app);
            if (!clipFrame.IsEmpty)
            {
                var c = clipFrame.Inflate(8f * dpi);
                ui.Add(c.MinX, c.MinY);
                ui.Add(c.MaxX, c.MaxY);
            }
        }
        r.Add(w.CanvasRectToWindow(ui));   // 选中框也是画布坐标（它跟着墨迹走）
    }

    /// <summary>选中操作条、收起态的圆钮、打开着的面板。</summary>
    private static void SelectionBar(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.Doc.Selected.Count == 0) return;
        var sb = app.LiveSelectionFrame.CanvasAabb;
        float dpi = app.FurnitureDpi;
        float cardPad = CardPad(app, dpi);
        // 操作条在选中框下方，也必须算进来，否则它自己会留下残影。
        // **余量 = 4 ＋ 投影最远伸出多少**：操作条现在带投影（主题给的），
        // 只放 4 像素的话投影会被脏区切掉、在屏幕上留一条印子。
        r.Add(w.CanvasRectToWindow(app.SelectionBarCanvasRect.Inflate(cardPad)));

        // 收起态的圆钮 / 打开的面板 / 提示条：都是"每帧都在变"的浮动层，
        // 漏一块就在屏幕上留一块擦不掉的残影（这条踩过好几次了）。
        r.Add(w.CanvasRectToWindow(app.SelectionDotCanvasRect.Inflate(cardPad)));
        var barAnchor = app.SelectionPanelBarAnchor(sb);
        if (app.SelPanelOpen == SelPanel.Ink)
        {
            r.Add(w.CanvasRectToWindow(SelectionHandles
                .PanelRect(sb, dpi, app.FurnitureViewport, SelectionHandles.SwatchCount,
                           app.SingleTextBoxSelection, barAnchor)
                .Inflate(cardPad + 2f * dpi)));
            if (app.CustomColorOpen)
                r.Add(w.CanvasRectToWindow(SelectionHandles
                    .CustomPanelRect(sb, dpi, app.FurnitureViewport, SelectionHandles.SwatchCount,
                                     app.SingleTextBoxSelection, barAnchor)
                    .Inflate(cardPad + 2f * dpi)));
        }
        else if (app.SelPanelOpen == SelPanel.Layer)
            r.Add(w.CanvasRectToWindow(SelectionHandles.LayerPanelRect(sb, dpi, app.FurnitureViewport,
                    app.SingleTextBoxSelection)
                .Inflate(cardPad + 2f * dpi)));
        else if (app.SelPanelOpen == SelPanel.FontSize && app.SingleTextBoxSelection)
            r.Add(w.CanvasRectToWindow(SelectionHandles.FontPanelRect(sb, dpi, app.FurnitureViewport)
                .Inflate(cardPad + 2f * dpi)));
    }

    /// <summary>圆锥曲线 / 初等函数的演示叠加层，和交互矢量图的参数滑杆。</summary>
    private static void SelectionDemo(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.Doc.Selected.Count != 1) return;
        var sb = app.LiveSelectionFrame.CanvasAabb;
        float dpi = app.FurnitureDpi;
        var ds = app.Doc.Selected[0];
        if (ds.ConicDemoOn)
        {
            Matrix3x2? demoExtra = app.DragPreviewActive ? app.DragPreviewMatrix : null;
            var demoBounds = ElemFuncDemo.Handles(ds)
                ? ElemFuncDemo.BoundsCanvas(ds, app.DpiScale)
                : ConicDemo.BoundsCanvas(ds, app.DpiScale);
            r.Add(w.CanvasRectToWindow(OverlayWindow.DemoBoundsCanvas(demoBounds, demoExtra)));
        }
        else if (ds.Kind == StrokeKind.Parabola && ds.ParabolaShowDefinition)
        {
            r.Add(w.CanvasRectToWindow(ConicDemo.BoundsCanvas(ds, app.DpiScale)));
        }

        // 交互矢量图的参数滑杆：浮在选中框上方，**必须每帧算进脏区**，
        // 否则拖动参数时曲线变了、滑杆却停在旧值（2026-11-09 v2.1 实测踩到）。
        if (ds.Kind == StrokeKind.Figure && !ds.Locked)
        {
            var keys = FigureParamBar.Keys(ds);
            if (keys.Count > 0)
            {
                var pr = FigureParamBar.PanelRect(sb, dpi, app.FurnitureViewport, keys.Count);
                r.Add(w.CanvasRectToWindow(pr.Inflate(4f * dpi)));
            }
        }
    }

    /// <summary>选中条上的弹层：AI / `⋯` 菜单、方向下拉、“更多”、图像变换、公式编辑器、字体下拉。</summary>
    private static void SelectionPopups(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.Doc.Selected.Count == 0) return;
        float dpi = app.FurnitureDpi;
        float cardPad = CardPad(app, dpi);

        var menu = app.SelectionMenuRectNow();
        if (!menu.IsEmpty) r.Add(w.CanvasRectToWindow(menu.Inflate(cardPad)));

        if (app.UnifiedPanelActive && app.UnifiedPanelLayoutNow() is { } layout)
        {
            if (!layout.DropdownPopup.IsEmpty) r.Add(w.CanvasRectToWindow(layout.DropdownPopup.Inflate(cardPad)));
            if (!layout.MorePopup.IsEmpty) r.Add(w.CanvasRectToWindow(layout.MorePopup.Inflate(cardPad)));
            if (!layout.FuncTransformPopup.IsEmpty)
                r.Add(w.CanvasRectToWindow(layout.FuncTransformPopup.Inflate(cardPad)));
            if (!layout.FuncExprEditorPopup.IsEmpty)
                r.Add(w.CanvasRectToWindow(layout.FuncExprEditorPopup.Inflate(cardPad)));
        }

        // 字体下拉：整块都要算，否则右边那一截不重画，看起来就是“显示不全”。
        var fonts = app.FontListRectNow();
        if (!fonts.IsEmpty) r.Add(w.CanvasRectToWindow(fonts.Inflate(cardPad + 4f * dpi)));
    }

    /// <summary>拖动时的读数：旋转角、拖端点的胶囊、多边形角标。**文案和绘制用同一个函数**，否则宽度对不上。</summary>
    private static void SelectionReadouts(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.Doc.Selected.Count == 0) return;
        if (app.SelRotating)
        {
            float dpi = app.FurnitureDpi;
            r.Add(w.CanvasRectToWindow(w.RotationReadoutRect(
                app.LiveSelectionFrame, dpi, OverlayWindow.CurrentRotationReadout(app)).Inflate(3f * dpi)));
        }

        if (app.VertexDragging || app.ShapeSnapKind != ShapeSnapKind.None)
        {
            var pill = w.VertexPillRect(app);
            if (!pill.IsEmpty) r.Add(w.CanvasRectToWindow(pill.Inflate(3f)));
        }

        w.AddAnglePillRects(app, r);
    }

    /// <summary>拖定义元素时的临时几何（辅助线会伸到选区框外）。</summary>
    private static void VertexGhost(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        // 拖定义元素时的**临时几何**（ghost）比选区框大的那一圈：试点圆锥曲线（焦点椭圆 / 双曲线 /
        // 抛物线）开着坐标系 / 焦点三角形时，辅助几何伸到主体框外面（坐标系轴到 1.495a）。
        // 选中框那一块只按选区框（主体）算——不补这一块，拖 a 手柄的过程中轴会被脏区裁掉一截、
        // 外面留着旧轴（2026-12-23 实机："拖完轴不刷新、开关一次坐标系才对"）。
        if (app.VertexDragging && app.VertexPreviewStroke is { } vps
            && (ConicAuxGeometry.IsPilotOrFunc(vps) || Stroke.IsSolid2Kind(vps.Kind)
                || Stroke.IsPlaneGeom2Kind(vps.Kind) || Stroke.IsUnitCircleKind(vps.Kind)))
        {
            var g = w.ConfigureVertexGhost(app);
            if (g != null)
            {
                var pb = g.PaddedBounds;
                if (!pb.IsEmpty) r.Add(w.CanvasRectToWindow(pb));
                if (g.ConicDemoOn && ElemFuncDemo.Handles(g))
                    r.Add(w.CanvasRectToWindow(ElemFuncDemo.BoundsCanvas(g, app.DpiScale)));
            }
        }
    }

    // ---- 画图过程中的提示 ------------------------------------------------

    /// <summary>画线过程中的 α 读数（这时没有选中对象）。</summary>
    private static void Inclination(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (!app.ShapeInclinationActive) return;
        r.Add(w.CanvasRectToWindow(w.InclinationReadoutRect(
            app.ShapeInclinationAnchor, app.DpiScale, OverlayWindow.ShapeLineReadout(app)).Inflate(3f)));
    }

    /// <summary>多笔图形“这一笔吸到了什么”的胶囊（现在只有直棱柱）。</summary>
    private static void StepSnap(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.StepSnap == ShapeSnapKind.None) return;
        var pill = w.StepSnapPillRect(app);
        if (!pill.IsEmpty) r.Add(w.CanvasRectToWindow(pill.Inflate(3f)));
    }

    /// <summary>关键点吸附的小圆环。</summary>
    private static void AnchorSnap(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (ShapeAnchorSnap.Active)
        {
            var box = w.ShapeAnchorSnapBoxCanvas(app.FurnitureDpi);
            if (!box.IsEmpty) r.Add(w.CanvasRectToWindow(box));
        }
    }

    /// <summary>几何关系吸附的反馈：直角方框、相切双环、半径虚线、双斜杠、延长虚线。</summary>
    private static void RelationSnap(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (ShapeRelationSnap.Active && ShapeRelationSnap.Kind != ShapeRelationKind.None)
        {
            var box = ShapeRelationSnap.BoundsCanvas(app.FurnitureDpi);
            if (!box.IsEmpty) r.Add(w.CanvasRectToWindow(box));
        }
    }

    /// <summary>调试读数：性能面板、触点诊断、橡皮读数（都是窗口坐标）。</summary>
    private static void Huds(InkEngine app, OverlayWindow w, FloatingRects r)
    {
        if (app.ShowHud)
        {
            // 面板区域每帧都要进脏区：后缓冲里躺着的是两帧前的画面，不重贴就会闪。
            // 窗口坐标（面板本来就画在窗口局部的 (m, m)；以前这里加了原点，副屏上对不上）。
            float m = OverlayWindow.HudMarginLogical * w.HudScale;
            var h = RectF.Empty;
            h.Add(m - 2, m - 2);
            h.Add(m + w.HudWidthPx + 2, m + w.HudHeightPx + 2);
            r.Add(h);
        }

        if (app.TouchHud)
        {
            // 触点诊断（8.3.3）：左下角的小浮层，同性能面板的道理——每帧都要进脏区。
            var h = w.TouchHudRect(app);
            if (!h.IsEmpty) r.Add(h);
        }

        if (app.EraserHud)
        {
            // 橡皮读数（8.3.7）：同一角落，每帧都要进脏区（数字一直在变）。
            var h = w.EraserHudRect(app);
            if (!h.IsEmpty) r.Add(h);
        }
    }
}
