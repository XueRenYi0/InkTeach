namespace InkEngine;

public partial class InkEngine
{
    private OverlayLayerManager _overlayLayers;

    /// <summary>
    /// 浮层注册表：library/replay/timer/roll/ppt 的按下、捕获、移动、松手都由
    /// OverlayLayerManager 路由（A4.8 起旧捕获分支与影子路由已清理）；绘制仍留在 Overlay。
    /// </summary>
    internal OverlayLayerManager OverlayLayers
    {
        get
        {
            EnsureOverlayLayers();
            return _overlayLayers;
        }
    }

    private void EnsureOverlayLayers()
    {
        if (_overlayLayers != null) return;
        var m = new OverlayLayerManager();

        m.Register(new LegacyOverlayLayer(
            "library", 800,
            visible: () => LibraryPanelVisibleNow,
            bounds: LibraryLayerBounds,
            hit: LibraryLayerHit,
            down: (x, y, id, type) => LibraryPanelVisibleNow && LibraryPointerDown(x, y, type, id),
            move: (x, y, id) =>
            {
                if (!LibraryPanelVisibleNow) return false;
                if (LibraryPanelPointerMove(x, y, id)) return true;
                return LibraryPanelDragMove(x, y);
            },
            up: (x, y, id) =>
            {
                bool handled = LibraryPanelVisibleNow && LibraryPanelPointerUp(x, y, id);
                if (_libraryDrag != 0)
                {
                    LibraryPanelDragEnd();
                    Native.ReleaseCapture();
                    handled = true;
                }
                return handled;
            },
            dismiss: CloseLibraryPanel,
            dismissPolicy: OverlayDismissPolicy.Escape,
            blocksInputBelow: false));

        m.Register(new LegacyOverlayLayer(
            "replay", 700,
            visible: () => Replay.Active,
            bounds: () => Replay.BarRect(),
            hit: (x, y) => Replay.Active && Replay.BarRect().Contains(x, y),
            down: (x, y, id, type) => Replay.Active && Replay.PointerDown(x, y),
            move: (x, y, id) =>
            {
                if (!Replay.Active) return false;
                Replay.PointerMove(x, y);
                return Replay.Scrubbing;
            },
            up: (x, y, id) =>
            {
                if (!Replay.Active) return false;
                Replay.PointerUp(x, y);
                return true;
            },
            dismiss: () => Replay.Stop("界面"),
            dismissPolicy: OverlayDismissPolicy.Escape));

        m.Register(new LegacyOverlayLayer(
            "docoverview", 610,
            visible: () => DocOverviewVisibleNow,
            bounds: DocOverviewRectNow,
            hit: (x, y) => DocOverviewContains(x, y),
            down: (x, y, id, type) => DocOverviewVisibleNow && DocOverviewPointerDown(x, y),
            move: (x, y, id) => DocOverviewVisibleNow && DocOverviewPointerMove(x, y),
            up: (x, y, id) => DocOverviewVisibleNow && DocOverviewPointerUp(x, y),
            dismiss: () => CloseDocOverview(releaseThumbs: false),
            dismissPolicy: OverlayDismissPolicy.Escape,
            blocksInputBelow: false));

        m.Register(new LegacyOverlayLayer(
            "timer", 600,
            visible: () => Timer.CardOpen,
            bounds: Timer.CardRect,
            hit: (x, y) => Timer.CardOpen && Timer.CardRect().Contains(x, y),
            down: (x, y, id, type) => Timer.CardOpen && Timer.PointerDown(x, y),
            move: (x, y, id) => Timer.CardOpen && Timer.PointerMove(x, y),
            up: (x, y, id) =>
            {
                if (!Timer.CardOpen) return false;
                Timer.PointerUp(x, y);
                return true;
            },
            dismiss: Timer.StopFromUi,
            blocksInputBelow: false));

        m.Register(new LegacyOverlayLayer(
            "roll", 590,
            visible: () => Roll.CardOpen,
            bounds: Roll.CardRect,
            hit: (x, y) => Roll.CardOpen && Roll.CardRect().Contains(x, y),
            down: (x, y, id, type) => Roll.CardOpen && Roll.PointerDown(x, y),
            move: (x, y, id) => Roll.CardOpen && Roll.PointerMove(x, y),
            up: (x, y, id) =>
            {
                if (!Roll.CardOpen) return false;
                Roll.PointerUp(x, y);
                return true;
            },
            dismiss: Roll.CloseFromUi,
            dismissPolicy: OverlayDismissPolicy.Escape,
            blocksInputBelow: false));

        m.Register(new LegacyOverlayLayer(
            "noise", 595,
            visible: () => NoiseMeter.Open,
            bounds: () => NoiseMeter.Open ? NoiseMeter.BoundsScreenRect(this) : RectF.Empty,
            hit: (x, y) => NoiseMeter.HitLayer(this, x, y),
            down: (x, y, id, type) => NoiseMeter.PointerDown(this, x, y),
            move: (x, y, id) => NoiseMeter.PointerMove(this, x, y),
            up: (x, y, id) => NoiseMeter.PointerUp(this, x, y),
            dismiss: () => NoiseMeter.DismissPopover(this),
            dismissPolicy: OverlayDismissPolicy.Escape,
            blocksInputBelow: false));

        m.Register(new LegacyOverlayLayer(
            "ppt", 500,
            visible: () => !PptBarRect().IsEmpty,
            bounds: PptBarRect,
            hit: PptBarContains,
            down: (x, y, id, type) => PptBarPointerDown(x, y),
            move: (x, y, id) => PptBarPointerMove(x, y),
            up: (x, y, id) =>
            {
                PptBarPointerUp(x, y);
                return true;
            },
            dismiss: ExitPptMode,
            dismissPolicy: OverlayDismissPolicy.Escape,
            blocksInputBelow: false));

        // 左右边缘翻页条（2026-11-25，默认关）：**没有 Esc 语义**——它不是浮层菜单，
        // 是一条常驻的控件；按 Esc 不该把它关掉（关它去设置页）。
        // ⚠ bounds 给左边那一块就够：管理器只用它做诊断，命中走 `hit`（两块都认）。
        //    给"两块的外接矩形"会变成横跨整屏的一条带子。
        m.Register(new LegacyOverlayLayer(
            "pageedge", 550,
            visible: () => PageEdgeVisible,
            bounds: () => PageEdgeGroupRect(left: true),
            hit: PageEdgeContains,
            down: (x, y, id, type) => PageEdgePress(x, y, id),
            move: (x, y, id) => PageEdgePointerMove(x, y),
            up: (x, y, id) =>
            {
                // 翻页在按下那一刻就走了；抬手只收"按着"的标记（显形会自然淡回去）。
                _pageEdge.Release();
                return true;
            },
            wantsCapture: false,
            blocksInputBelow: false));

        // 常驻小白点（呼出盘入口，默认关）：命中/拖动归它；穿透下靠接输入小窗。
        m.Register(new LegacyOverlayLayer(
            "assistivedot", 555,
            visible: () => AssistiveDotVisible,
            bounds: () => AssistiveDotVisible ? AssistiveDot.DotRect(ScreenRectPhysical(), UiUnit) : RectF.Empty,
            hit: (x, y) => AssistiveDotVisible && AssistiveDot.Contains(x, y, ScreenRectPhysical(), UiUnit),
            down: (x, y, id, type) => AssistiveDotPress(x, y, id),
            move: (x, y, id) => AssistiveDotPointerMove(x, y),
            up: (x, y, id) => AssistiveDotRelease(x, y),
            wantsCapture: false,
            blocksInputBelow: false));

        // P5.1：截图取景。整屏覆盖，但只接管“取消/确认/调整”这类已被截图吃掉的按下；
        // 没吃掉时 `blocksInputBelow=false`，落回 Tool.Capture 旧分支起新框。
        m.Register(new LegacyOverlayLayer(
            "capture", 850,
            visible: () => CaptureActive,
            bounds: () => ViewportCanvas,
            hit: (x, y) => CaptureActive,
            down: (x, y, id, type) => CaptureActive && CapturePointerDown(x, y),
            move: (x, y, id) =>
            {
                if (!CaptureActive) return false;
                if (CaptureAdjusting) CaptureAdjustMove(x, y);
                else ExtendCaptureTo(x, y);
                return true;
            },
            up: (x, y, id) => CaptureActive,
            dismiss: CancelCapture,
            dismissPolicy: OverlayDismissPolicy.Escape,
            blocksInputBelow: false));

        // P5.0：选择操作条（含收起圆钮 / 挂着的面板 / AI 菜单）。
        // 只切“按下”：命中后调用现有选择手势分流；条本身不需要指针捕获。
        m.Register(new LegacyOverlayLayer(
            "selection", 400,
            visible: () => SelectionBarShown,
            bounds: SelectionLayerBounds,
            hit: SelectionLayerHit,
            down: (x, y, id, type) => SelectionBarShown && SelectionBarPointerDown(x, y),
            wantsCapture: false,
            blocksInputBelow: false));

        _overlayLayers = m;
    }

    private RectF LibraryLayerBounds()
    {
        if (!LibraryPanelVisibleNow) return RectF.Empty;
        var r = LibraryPanelRectNow();
        if (LibraryMenu != 0) r.Add(LibraryMenuRect());
        if (LibraryCategoriesOpen) r.Add(LibraryDrawerRectNow());
        return r;
    }

    private bool LibraryLayerHit(float x, float y)
    {
        if (!LibraryPanelVisibleNow) return false;
        if (LibraryLayout.Contains(LibraryPanelRectNow(), x, y)) return true;
        if (LibraryMenu != 0 && LibraryLayout.Contains(LibraryMenuRect(), x, y)) return true;
        if (LibraryCategoriesOpen && LibraryLayout.Contains(LibraryDrawerRectNow(), x, y)) return true;
        return false;
    }

    /// <summary>
    /// Phase 5.0：选择操作条这一块（整条 / 收起圆钮 / 挂着的面板 / AI 菜单）是否命中。
    /// 判据和 <see cref="TryBeginSelectionGesture"/> 的 ⓪ 段一致；只用于浮层路由。
    /// </summary>
    private RectF SelectionLayerBounds()
    {
        if (!SelectionBarShown) return RectF.Empty;
        if (BarDrawnCollapsed) return SelectionDotCanvasRect;
        var r = SelectionBarCanvasRect;
        var menu = SelectionMenuRectNow();
        if (!menu.IsEmpty) r.Add(menu);
        if (UnifiedPanelActive)
        {
            var layout = UnifiedPanelLayoutNow();
            if (layout != null && !layout.DropdownPopup.IsEmpty) r.Add(layout.DropdownPopup);
            if (layout != null && !layout.MorePopup.IsEmpty) r.Add(layout.MorePopup);
            if (layout != null && !layout.FuncTransformPopup.IsEmpty) r.Add(layout.FuncTransformPopup);
            if (layout != null && !layout.FuncExprEditorPopup.IsEmpty) r.Add(layout.FuncExprEditorPopup);
        }
        return r;
    }

    private bool SelectionLayerHit(float x, float y)
    {
        if (!SelectionBarShown) return false;
        if (BarDrawnCollapsed) return SelectionDotCanvasRect.Contains(x, y);

        var aabb = LiveSelectionFrame.CanvasAabb;
        float ui = FurnitureDpi;       // 家具尺度：和绘制 / 手势同一把尺子
        if (SelectionBarCanvasRect.Contains(x, y)) return true;
        var menu = SelectionMenuRectNow();
        if (!menu.IsEmpty && menu.Contains(x, y)) return true;
        if (UnifiedPanelActive)
        {
            var layout = UnifiedPanelLayoutNow();
            if (layout != null)
            {
                if (!layout.DropdownPopup.IsEmpty && layout.DropdownPopup.Contains(x, y)) return true;
                if (!layout.MorePopup.IsEmpty && layout.MorePopup.Contains(x, y)) return true;
                if (!layout.FuncTransformPopup.IsEmpty && layout.FuncTransformPopup.Contains(x, y)) return true;
                if (!layout.FuncExprEditorPopup.IsEmpty && layout.FuncExprEditorPopup.Contains(x, y)) return true;
            }
        }
        var bar = SelectionPanelBarAnchor(aabb);
        if (CustomColorOpen
            && SelectionHandles.PickContains(x, y, aabb, ui, FurnitureViewport,
                                             SelectionHandles.SwatchCount, SingleTextBoxSelection, bar))
            return true;
        if (SelPanelOpen != SelPanel.None
            && SelectionHandles.PanelContains(x, y, aabb, ui, FurnitureViewport,
                                              SelPanelOpen, SelectionHandles.SwatchCount,
                                              SingleTextBoxSelection, bar))
            return true;
        return false;
    }

    /// <summary>Phase 5.0：条上的按下仍走原来的选择手势分流（按钮 / 面板 / 圆钮）。</summary>
    private bool SelectionBarPointerDown(float x, float y)
        => TryBeginSelectionGesture(x, y, shift: false, alt: false);

    internal bool SelectionLayerHitForTest(float x, float y) => SelectionLayerHit(x, y);
}
