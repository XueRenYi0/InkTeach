using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>
/// 引擎侧对 <see cref="IOverlayUi"/> 的实现：持有界面、把界面的请求翻译成
/// 引擎操作，并保证界面永远改不到文档内部。
///
/// 界面可以有多套，但这个宿主只有一个——换界面就是换一个 IOverlayUi 实例。
/// </summary>
internal sealed class UiHost : IUiHost, IEngineCommands
{
    private sealed class Pending
    {
        public bool Quit;
        public bool Clear;
    }

    private readonly InkEngine _engine;
    private RectF _screen;
    private RectF _workArea;
    private readonly float _dpiScale;

    /// <summary>UI 之外的代码要求重画界面时，先记在这里，由主线程消费。</summary>
    private Pending _pending;

    public UiHost(InkEngine engine, RectF screen, float dpiScale, bool isReattach = false)
    {
        _engine = engine;
        _screen = screen;
        // 工作区一开始就从引擎取一次（后面的刷新走 UpdateWorkArea）：
        // 界面的"默认位置"要它，而它在 Attach → Layout 那一刻就要用上。
        // ⚠ **必须与 Screen 同一套单位**（界面逻辑 = 物理 ÷ DPI ÷ 批注栏大小，见
        //   `MainLogicalWorkArea`）——2026-10-16 修：原来取的是只除 DPI 的
        //   `LogicalPrimaryWorkArea`，界面缩放 ≠1 时"居中"整体偏移（用户报
        //   "界面大小调过之后，重启就不居中"：运行中换档会走 SetUiScaleFromUi 重刷
        //   工作区，所以只有**重启后的第一份**是错的）。
        _workArea = engine.MainLogicalWorkArea;
        _dpiScale = dpiScale;
        IsReattach = isReattach;
        Commands = this;
    }

    public IEngineCommands Commands { get; }

    // [10.2.2 P0] 状态快照缓存：**这是全局性能的关键**。
    //
    // 背景：`UiHost.State` 原来是个**每次读都调 `SnapshotState()` 的属性**——
    // 而 `SnapshotState()` 会 new 一个 UiState + 6 次数组 Clone（色板/最近色/文本色）。
    // 全仓有 142 处 `_host.State`，渲染路径（RenderCore / QueryBounds / IsAnimating /
    // ToolbarHidden）每帧要读十几次。
    //
    // 后果（实测，2026-12-08）：10.1.0 因插件进快照退化 2.5 倍（3.4→9.8ms）；
    // 10.2.0 再崩 25 倍（→247ms）。10.2.1 只把最烫的几处挪到字段，模式本身还在。
    //
    // 现在：**状态变了才重建，没变直接返回同一个对象**。
    // 142 个读点全部自动变成 O(1)，不需要改任何 UI 代码。
    //
    // ⚠ 硬性约束（已写进 AGENTS.md）：`UiState` 是**只读快照**，调用方只许读、
    //    不许改。要改状态走 `IEngineCommands`（它会调 `MarkStateDirty`）。
    private UiState _cachedState;
    private bool _stateDirty = true;

    public UiState State
    {
        get
        {
            if (_stateDirty)
            {
                _cachedState = _engine.SnapshotState();
                _stateDirty = false;
            }
            return _cachedState;
        }
    }

    /// <summary>
    /// 标记状态快照过期，下次读 <see cref="State"/> 时重建。
    ///
    /// 由 `InkEngine.NotifyUiStateChanged()`（状态真的变了）和
    /// `InvalidateUi`（界面要重画）调用。**不要**在每个读点手动调。
    /// </summary>
    internal void MarkStateDirty() => _stateDirty = true;

    public RectF Screen => _screen;

    /// <summary>
    /// **主屏工作区**（逻辑像素，屏幕减掉任务栏）。界面算默认位置用它——
    /// 见 <see cref="InkEngine.PrimaryWorkArea"/> 的注释。
    /// </summary>
    public RectF WorkArea => _workArea;

    /// <summary>
    /// 屏幕范围是**逻辑像素**（界面自己的坐标空间），屏幕尺寸/DPI 变化时由
    /// 引擎刷新。早先给的是物理像素，2 倍屏上悬浮条会被算到屏幕外。
    /// </summary>
    internal void UpdateScreen(RectF logicalScreen) => _screen = logicalScreen;

    /// <summary>工作区同理（逻辑像素）。和 <see cref="UpdateScreen"/> 一起由引擎刷。</summary>
    internal void UpdateWorkArea(RectF logicalWorkArea) => _workArea = logicalWorkArea;

    public float DpiScale => _dpiScale;

    /// <summary>当前界面缩放档（见 <see cref="UiScalePresets"/>；设置页显示用）。</summary>
    public float UiScale => _engine.UiScale;

    public bool UiScaleFromArg => _engine.UiScaleArgOverride;

    /// <summary>
    /// true 表示这是"换回同一个界面"，不是首次接入。界面据此决定要不要
    /// 重新采纳引擎给的屏幕尺寸——重新采纳会把界面摆到按另一套坐标算的位置上。
    /// </summary>
    public bool IsReattach { get; }

    /// <summary>当前是否处于自检/离屏出图模式（仅 Attach 启动时读一次，不进每帧）。</summary>
    public bool IsSelfCheck => _engine.SelfCheckMode;

    /// <summary>开机自启后尚未被唤醒，界面 Attach 时才进入后台待命形态。</summary>
    public bool StartupMode => _engine.StartupPassive;

    /// <summary>聚焦放大开着吗（「聚焦」格点亮 / 提示文案用）。</summary>
    public bool FocusActive => _engine.FocusActive;

    /// <summary>聚焦缩放菜单的拖动平移状态。</summary>
    public bool FocusPan => _engine.FocusPanActive;

    public IDWriteFactory TextFactory => Gfx.WriteFactory;

    public ID2D1Factory1 PathFactory => Gfx.D2DFactory;

    public ITextInputService TextInput => _engine.TextInput;

    public IAiApiUiService AiApi => _engine.AiApi;

    public double NowMs => _engine.NowMs;

    /// <summary>
    /// 这一笔是不是真的在写（引擎的实时字段，不走 UiState 快照）。
    ///
    /// 为什么单独开一个口：`UiState` 是**缓存快照**，只在 `MarkStateDirty` 后重建；
    /// 落笔 / 抬手这种高频动作不一定每次都把快照打脏，界面读 `State.IsDrawing`
    /// 可能拿到上一帧的 false（2026-12-09 自检实测：写完整整一秒仍是 false，
    /// 色带冻结 / 写字余温全部失效）。这里只是读一个 bool 字段，O(1)、无分配。
    /// </summary>
    public bool IsDrawingNow => _engine.IsDrawingNow;

    public int DocumentVersion => _engine.Doc.Version;

    public void InvalidateUi() => _engine.InvalidateUi();

    // ---- 界面自己的偏好（引擎只存不解释，落在 settings.json 的 ui 段）----

    public string GetPref(string key) => _engine.GetUiPref(key);
    public string SettingsPath => InkSettings.FilePath;
    public string RequestedProfileId => _engine.ProfileSwitch.RequestedId ?? "";
    public string GetClipboardText() => ClipboardText.Get();
    public void SetPref(string key, string value) => _engine.SetUiPref(key, value);

    /// <summary>某个动作当前的键位文本（悬停提示用；唯一起源见 KeyBindings）。</summary>
    public string KeyText(KeyAction action) => _engine.KeyTextFor(action);

    /// <summary>设置页「快捷键」按作用域查询只读视图（进 SnapshotState 的只有版本号，列表按需取）。</summary>
    public HotkeyView GetHotkeyView(bool isGlobal, KeyAction action)
        => _engine.GetHotkeyViewForUi(isGlobal, action);

    /// <summary>界面把自己的浮层主题推给引擎（见 IOverlayUi / IUiHost 的说明）。</summary>
    public void SetFloatingTheme(UiTheme theme) => _engine.SetFloatingThemeFromUi(theme);

    // ---- IEngineCommands -------------------------------------------------

    public void SetTool(Tool tool) => _engine.SetToolFromUi(tool);
    public void SetUiScale(float scale) => _engine.SetUiScaleFromUi(scale);
    public void SetEraserPreferred() => _engine.SetEraserPreferredFromUi();
    public void CycleParabolaAxis() => _engine.CycleParabolaAxis();
    public void CycleLineDash() => _engine.CycleLineDash();
    public void SetArrowActionMode(ArrowActionMode mode) => _engine.SetArrowActionModeFromUi(mode);
    public void ClearDesktopOnArrow() => _engine.ClearDesktopOnArrowFromUi();
    public void CycleSolidSides() => _engine.CycleSolidSides();
    public void CycleHyperbolaAsymptotes() => _engine.CycleHyperbolaAsymptotes();
    public void ToggleLibraryPanel() => _engine.ToggleLibraryPanel();
    public void CloseLibraryPanel() => _engine.CloseLibraryPanel();
    public void ToggleShapesPanel() => _engine.ToggleShapesPanel();
    public void RecognizeToTextBox() => _engine.RecognizeToTextBoxFromUi();
    public void BeginLogNoteEdit(float x, float y, float w, float h)
        => _engine.BeginLogNoteEditFromUi(x, y, w, h);
    public void EndLogNoteEdit(bool accept) => _engine.EndLogNoteEditFromUi(accept);
    internal void SetLogNoteTextForTest(string text) => _engine.SetLogNoteTextForTest(text);
    public void InsertAiPlot(string prompt) => _engine.InsertAiPlotFromUi(prompt);
    public void InsertTextBox() => _engine.InsertTextBoxFromUi();
    public void AdjustTextFont(float delta) => _engine.AdjustTextFontFromUi(delta);
    public void SetTextFont(float size) => _engine.SetTextFontFromUi(size);
    public void SetTextColor(Color4 color) => _engine.SetTextColorFromUi(color);
    public void SelectTextSwatch(int slot) => _engine.SelectTextSwatchFromUi(slot);
    public void BeginTextColorPick(int slot) => _engine.BeginTextColorPickFromUi(slot);
    public void CommitTextEdit() => _engine.CommitTextEditFromUi();
    internal void SetTextBoxEditTextForTest(string text) => _engine.SetTextBoxEditTextForTest(text);
    public void SetLibraryCategory(string id) => _engine.SetLibraryCategory(id);
    public void CreateLibraryCategory() => _engine.CreateLibraryCategory();
    public void DeleteLibraryCategory(string id) => _engine.DeleteLibraryCategory(id);
    public int EmptyLibraryTrash() => _engine.EmptyLibraryTrash();
    public void MoveLibraryEntry(string categoryId) => _engine.MoveLibraryEntry(categoryId);
    public void DeleteLibrarySelection() => _engine.DeleteLibrarySelection();
    public void UpdateLibraryEntryFromSelection() => _engine.UpdateLibraryEntryFromSelection();
    public void CycleEllipseFocusTriangle() => _engine.CycleEllipseFocusTriangle();
    public void SetColor(Color4 color) => _engine.SetColorFromUi(color);
    public void SetLaserColor(Color4 color) => _engine.SetLaserColorFromUi(color);
    public void SelectLaserSwatch(int slot) => _engine.SelectLaserSwatchFromUiBridge(slot);
    public void SetLaserSwatchColor(int slot, Color4 color, bool rememberRecent)
        => _engine.SetLaserSwatchColorFromUi(slot, color, rememberRecent);
    public void BeginLaserColorPick(int slot) => _engine.BeginLaserColorPickFromUi(slot);
    public void SelectCustomPenColor() => _engine.SelectCustomPenColorFromUi();
    public void SetCustomPenColor(Color4 color) => _engine.SetCustomPenColorFromUi(color);
    public void SelectPenSwatch(int slot) => _engine.SelectPenSwatchFromUi(slot);
    public void SetPenSwatchColor(int slot, Color4 color, bool rememberRecent)
        => _engine.SetPenSwatchColorFromUi(slot, color, rememberRecent);
    public void SelectHighlighterSwatch(int slot) => _engine.SelectHighlighterSwatchFromUi(slot);
    public void SetHighlighterSwatchColor(int slot, Color4 color, bool rememberRecent, bool normalize)
        => _engine.SetHighlighterSwatchColorFromUi(slot, color, rememberRecent, normalize);
    public void SetHighlighterOpacity(int slot, int level)
        => _engine.SetHighlighterOpacityFromUi(slot, level);
    public void BeginScreenColorPick() => _engine.BeginScreenColorPickFromUi();
    public void BeginScreenColorPickAt(int slot) => _engine.BeginScreenColorPickFromUi(slot);
    public void SetWidth(float logicalPx) => _engine.SetWidthFromUi(logicalPx);
    public void SetDash(StrokeDash dash) => _engine.SetDashFromUi(dash);
    public void Undo() => _engine.UndoFromUi();
    public void Redo() => _engine.RedoFromUi();
    public void Clear() => _engine.ClearCurrentPageFromUi();
    public void SetPassThrough(bool on) => _engine.SetPassThroughFromUi(on, toPen: !on);
    public void ToggleFreeze() => _engine.ToggleFreezeFromUi();
    public void ToggleDocPan() => _engine.ToggleDocPanFromUi();
    public void SetDocZoom(float zoom) => _engine.SetDocZoomFromUi(zoom);
    public void DocZoomIn() => _engine.DocZoomIn();
    public void DocZoomOut() => _engine.DocZoomOut();
    public void SetKeyboardMode(bool on) => _engine.SetKeyboardMode(on);
    public void SetAutoStart(bool on) => _engine.SetAutoStartFromUi(on);
    public void RefreshAutoStart() => _engine.RefreshAutoStartFromUi();
    public void SetFileOpenWith(bool on) => _engine.SetFileOpenWithFromUi(on);
    public void RefreshFileOpenWith() => _engine.RefreshFileOpenWithFromUi();
    public void SetDesktopShortcuts(bool on) => _engine.SetDesktopShortcutsFromUi(on);
    public void RefreshDesktopShortcuts() => _engine.RefreshDesktopShortcutsFromUi();
    public void SetBoard(bool on) => _engine.SetBoardFromUi(on);
    public void SetBoardColor(Color4 color) => _engine.SetBoardColorFromUi(color);
    public void SetSelectMode(SelectMode mode) => _engine.SetSelectModeFromUi(mode);
    public void SelectAll() => _engine.SelectAllFromUi();
    public void FlipPage(bool down) => _engine.FlipPageFromUi(down);

    public void SetCoordGridDefault(bool on) => _engine.SetCoordGridDefaultFromUi(on);
    public void SetDwellShape(bool on) => _engine.SetDwellShapeFromUi(on);
    public void SetPenAssistMode(PenAssistMode mode) => _engine.SetPenAssistModeFromUi(mode);
    public void SetPressure(bool on) => _engine.SetPressureFromUi(on);
    public void SetTaper(bool on) => _engine.SetTaperFromUi(on);
    public void SetFineStroke(bool on) => _engine.SetFineStrokeFromUi(on);
    /// <summary>「设置 → 书写 → 墨迹预测」：自绘预测尾总开关（默认关，2026-10-16 起）。</summary>
    public void SetPredict(bool on) => _engine.SetPredictFromUi(on);
    /// <summary>触摸手势总开关（默认开；关掉只剩单指书写）。</summary>
    public void SetTouchGestures(bool on) => _engine.SetTouchGesturesFromUi(on);
    /// <summary>Profile 手势 / 滚轮偏好：启动 / 切换 Profile / 设置改值时应用（纯映射与状态更新在引擎侧）。</summary>
    public void ApplyGesturePrefs(IReadOnlyDictionary<string, string> prefs)
        => _engine.ApplyTouchGesturePrefs(prefs);
    /// <summary>Profile 浮动条布局契约：启动 / 切换 Profile 时推一次（无每帧成本）。</summary>
    public void ApplyBarLayout(UiBarLayoutProfile layout) => _engine.ApplyBarLayoutFromUi(layout);
    /// <summary>学科方案隔离：完整采集 4 条设置 + 翻页/缩放条位置到目标字典。</summary>
    public void CaptureBarProfilePrefs(IDictionary<string, string> target)
        => _engine.CaptureBarProfilePrefs(target);
    /// <summary>学科方案隔离：按目标方案恢复 bars.* 与条位置（缺失键清空）。</summary>
    public void ApplyBarProfilePrefs(IReadOnlyDictionary<string, string> prefs)
        => _engine.ApplyBarProfilePrefs(prefs);
    public void SetPrivacyConsent(bool on) => _engine.SetPrivacyConsentFromUi(on);
    public void BackupAllData() => _engine.BackupAllDataFromUi();
    public void RestoreFromBackup() => _engine.RestoreAllDataFromUi();
    public void ExportConfig() => _engine.ExportConfigFromUi();
    public void ImportConfig() => _engine.ImportConfigFromUi();
    public bool TrySetHotkey(bool isGlobal, KeyAction action, uint modifiers, uint vk, out string error)
        => _engine.TrySetHotkeyFromUi(isGlobal, action, modifiers, vk, out error);
    public bool SetAnnotationGlobal(KeyAction action, bool enabled, out string error)
        => _engine.SetAnnotationGlobalFromUi(action, enabled, out error);
    public bool TrySetAnnotationGlobalHotkey(KeyAction action, uint modifiers, uint vk, out string error)
        => _engine.TrySetAnnotationGlobalHotkeyFromUi(action, modifiers, vk, out error);
    public bool ClearHotkey(bool isGlobal, KeyAction action, out string error)
        => _engine.ClearHotkeyFromUi(isGlobal, action, out error);
    public bool ResetHotkey(bool isGlobal, KeyAction action, out string error)
        => _engine.ResetHotkeyFromUi(isGlobal, action, out error);
    public void ResetAllHotkeys() => _engine.ResetAllHotkeysFromUi();
    public void SetHotkeyCaptureActive(bool active) => _engine.SetHotkeyCaptureActiveFromUi(active);
    public void SetPenWidthFine(float logicalPx) => _engine.SetPenWidthFineFromUi(logicalPx);
    public void SetPenOpacity(float opacity) => _engine.SetPenOpacityFromUi(opacity);

    /// <summary>「设置 → 通用 → 界面配置编辑器…」：拉起同目录独立编辑器并指向产品 profiles 根目录。</summary>
    public void OpenProfileEditor()
    {
        string profilesRoot = ProfileEditorLauncher.ResolveProfilesRoot(SettingsPath);
        string exePath = ProfileEditorLauncher.ResolveExePath();
        ProfileEditorLauncher.TryLaunch(exePath, profilesRoot, out _, msg => Console.WriteLine(msg));
    }
    public void SetUiOverlay(bool open) => _engine.SetUiOverlayFromUi(open);
    public void ToggleNoiseMeter() => _engine.NoiseMeter.Toggle(_engine);
    public void RefreshOverlayZOrder() => _engine.RefreshOverlayZOrderAfterUiClosed();
    public void SetPageBarPreview(bool on) => _engine.SetPageBarPreviewFromUi(on);
    public void SetRadialPreview(bool on, int sector = -1) => _engine.SetRadialPreviewFromUi(on, sector);
    public int ToggleCoordGrid() => _engine.ToggleSelectionGrid();

    public void SetBoardPattern(int pattern, float stepLogical)
        => _engine.SetBoardPatternFromUi(pattern, stepLogical);

    public void SetCaptureHideInk(bool hideInk) => _engine.SetCaptureHideInkFromUi(hideInk);
    public void SetCaptureFullScreen(bool full) => _engine.SetCaptureFullScreenFromUi(full);
        public void SetPressureCurve(float min, float max, float gamma)
        => _engine.SetPressureCurveFromUi(min, max, gamma);
    public void EnterCapture() => _engine.BeginCaptureModeFromUi();

    public void SetBoardOpacity(float opacity) => _engine.SetBoardOpacityFromUi(opacity);

    public void SetWindowOpacity(float opacity) => _engine.SetWindowOpacityFromUi(opacity);
    public void SetBarScale(BarKind bar, float scale) => _engine.SetBarScaleFromUi(bar, scale);
    public void SetBarOpacity(BarKind bar, float opacity) => _engine.SetBarOpacityFromUi(bar, opacity);
    public void SetBarOn(BarKind bar, bool left, bool on) => _engine.SetBarOnFromUi(bar, left, on);
    public void SetBarVertical(BarKind bar, bool vertical) => _engine.SetBarVerticalFromUi(bar, vertical);
    public void ResetBar(BarKind bar) => _engine.ResetBarFromUi(bar);
    public void AdoptBars() => _engine.AdoptBarsFromUi();
    public void SetBarsLockedInClass(bool locked) => _engine.SetBarsLockedInClassFromUi(locked);
    public void SetPageEdge(bool on) => _engine.PageEdgeOn = on;
    public void SetCanvasTopmost(bool on) => _engine.SetCanvasTopmostFromUi(on);
    public void SetPageBarIdleFade(bool on) => _engine.SetPageBarIdleFadeFromUi(on);
    public void SetPageBarEnabled(bool on) => _engine.PageBarEnabled = on;
    public void SetZoomBarEnabled(bool on) => _engine.ZoomBarEnabled = on;
    public void SetPageBarPosition(PageZoomBarPosition pos) => _engine.PageBarPosition = pos;
    public void SetAssistiveDot(bool on) => _engine.AssistiveDotOn = on;
    public void SetRadialPaletteEnabled(bool on) => _engine.RadialPaletteEnabled = on;
    public void SetRadialLabels(bool on) => _engine.RadialLabelsOn = on;
    public void SetRadialSector(int index, string actionId) => _engine.SetRadialSectorFromUi(index, actionId);
    public void ResetRadialSectors() => _engine.ResetRadialSectorsFromUi();
    public void SetBarIdleMode(BarIdleMode mode) => _engine.SetBarIdleModeFromUi(mode);

    /// <summary>结束放映（主条外面的独立尾按钮 / 翻页条菜单）：同一条命令。</summary>
    public void EndPptShow() => _engine.PptExitFromUi();

    /// <summary>聚焦放大：开 / 关（PPT 翻页条上的放大镜格）。</summary>
    public void ToggleFocus() => _engine.ToggleFocus();

    /// <summary>聚焦缩放菜单：开 / 关拖动平移。</summary>
    public void ToggleFocusPan() => _engine.ToggleFocusPan();

    /// <summary>「设置 → 导出日志…」：运行日志打包 zip（2026-10-16）。</summary>
    public void ExportLogs(string note, bool includeOlder)
        => _engine.ExportLogsFromUi(note, includeOlder);

    /// <summary>「设置 → 上传日志…」：日志一键传云端（2026-10-17）。</summary>
    public void UploadLogs(string note, bool includeOlder)
        => _engine.UploadLogsFromUi(note, includeOlder);

    public void Paste() => _engine.PasteFromClipboard();
    public void Copy() => _engine.CopySelectionToClipboard();
    public void CopyText(string text) => ClipboardText.Set(text);
    public void ShowFeedbackQr() => _engine.ToggleFeedbackQr();
    public void Restart() => _engine.RestartFromUi();
    public void RestartForLanguage() => _engine.RestartForLanguageFromUi();
    public void Quit() => _engine.QuitFromUi();
    public void SaveInkFile() => _engine.SaveInkFileFromUi();
    public void OpenInkFile() => _engine.OpenInkFileFromUi();
    /// <summary>「历史板书」：起始目录落在历史目录里的"打开墨迹"。</summary>
    public void OpenInkHistory() => _engine.OpenInkHistoryFromUi();
    public List<(string Path, DateTime LocalTime, long Bytes)> GetBoardHistory(int max)
        => BoardHistory.ListRecent(max);
    public void OpenBoardHistoryEntry(string path) => _engine.OpenBoardHistoryEntryFromUi(path);
    public void SaveBoardImage() => _engine.SaveBoardImageFromUi();
    public void SaveBoardAny() => _engine.SaveBoardAnyFromUi();
    public void OpenDocument() => _engine.OpenDocumentFromUi();
    public void OpenBoardAny() => _engine.OpenBoardAnyFromUi();
    public bool OpenRecentDocument(string[] paths) => _engine.OpenRecentDocumentFromUi(paths);
    public void CloseDocument() => _engine.CloseDocumentFromUi();
    public void StartReplay() => _engine.StartReplay();
    public void StopReplay() => _engine.Replay.Stop("界面");
    public void OpenTimerCard() => _engine.Timer.OpenFromUi();
    public void OpenRollCard() => _engine.Roll.OpenFromUi();
    public void OpenRollOne() => _engine.Roll.OpenOneFromUi();
    public void CheckUpdate() => _engine.CheckUpdateFromUi();
    public void ApplyUpdate() => _engine.ApplyUpdateFromUi();
    public void RefreshPlugins() => PluginHost.Shared.RefreshCatalogAsync();
    public void RescanPlugins() => PluginHost.Shared.RefreshInstalled();
    public void InstallPlugin(string id) => PluginHost.Shared.InstallAsync(id);
    public void UninstallPlugin(string id) => PluginHost.Shared.Uninstall(id);
    public void ImportPluginZip() => _engine.ImportPluginZipFromUi();
    public void LaunchPlugin(string id) => PluginHost.Shared.LaunchAsync(id);
    public void OpenDocCam() => _engine.OpenDocCamFromUi();
    public void ToggleDocCamHand() => _engine.ToggleDocCamHandFromUi();

    /// <summary>
    /// 把跨线程请求合并成"退出"和"清空"两个标志，主线程在下一帧开头消费。
    /// 这样界面可以从任何线程调命令，不会踩到引擎的单线程状态。
    /// </summary>
    internal void PostQuit()
    {
        var p = (_pending ??= new Pending());
        p.Quit = true;
    }

    internal void PostClear()
    {
        var p = (_pending ??= new Pending());
        p.Clear = true;
    }

    internal void FlushPending()
    {
        var p = _pending;
        if (p == null) return;
        _pending = null;

        if (p.Clear) _engine.ClearCurrentPageFromUi();
        if (p.Quit) _engine.QuitFromUi();
    }
}
