// [职责] 内嵌视频展台会话控制：与 InkEngine 页槽/输入/撤销/白板协同，管理异步摄像头、延时倒计时与相册状态。

using System.Numerics;
using Vortice.Direct2D1;

namespace InkEngine;

internal readonly record struct DocCamRect(float X, float Y, float W, float H)
{
    public float Right => X + W;
    public float Bottom => Y + H;
    public bool Contains(float px, float py) => px >= X && px <= X + W && py >= Y && py <= Y + H;
    public Vortice.RawRectF ToRaw() => new(X, Y, X + W, Y + H);
    public Vortice.Mathematics.Rect ToVorticeRect() => new(X, Y, W, H);
}

internal sealed class DocCamButton
{
    public string Id = "", Label = "", IconKey = "";
    public DocCamRect Rect;
    public bool Primary, Active, Danger, IsTile, SubtleFill;
    /// <summary>画在深色画布上（true）还是白色面板上（false）。影响低调按钮的配色。</summary>
    public bool DarkSurface;
    /// <summary>灰显：功能当前不可用（例如相册为空时的「对比教学」）。参考产品也这么做。</summary>
    public bool Disabled;
    /// <summary>格子右上角的小角标文字（相册张数之类）。空 = 不画。</summary>
    public string Badge = "";
    /// <summary>格子右上角画一个小色圆（批注格显示当前笔色）。null = 不画。</summary>
    public Vortice.Mathematics.Color4? Swatch;
    public Action OnClick;
}

/// <summary>底栏哪个浮层开着（2026-12-06，照参考产品：浮层都贴在对应按钮上方）。</summary>
internal enum DocCamPopover
{
    None = 0,
    /// <summary>色板：笔/荧光笔 + 粗细 + 颜色。</summary>
    Palette = 1,
    /// <summary>橡皮：两种橡皮 + 粗细 + 清空本页。</summary>
    Eraser = 2,
    /// <summary>延时拍照：3/5/10 秒。</summary>
    Delay = 3,
    /// <summary>图形：和主界面「图形带」同一张表（InkPalette.ShapeRows）。</summary>
    Shapes = 4,
}

internal sealed class DocCamSession : IDisposable
{
    private readonly DocCamRender _render = new();
    private InkEngine _host;
    private int _returnPageKey = InkDocument.BoardPageKey;
    private bool _hadReturnBoard;

    public DocCamCamera Camera { get; } = new();
    public List<DocCamDeviceInfo> Devices { get; private set; } = new();
    public int DeviceIndex { get; private set; } = -1;
    public int ResolutionIndex { get; private set; }

    public byte[] LiveRawBgra;
    public int LiveW, LiveH;
    public long LiveSeq;
    public byte[] FrozenBgra;
    public int FrozenW, FrozenH;
    /// <summary>冻结了几次（渲染缓存 key 用它——同一块 buffer 被重新冻结时内容确实变了）。</summary>
    public int FreezeSeq { get; private set; }
    public bool Frozen { get; private set; }
    public bool HandMode { get; private set; }
    public bool Active { get; private set; }
    public bool Connecting { get; private set; }
    public string StatusError { get; private set; } = "";
    private bool _autoFallback;

    public DocCamLayout Layout { get; private set; } = DocCamLayout.Single;
    public int ActivePane { get; set; }
    public DocCamPane[] Panes { get; } = { new(), new(), new(), new() };
    public List<DocCamSnapshot> Snapshots { get; } = new();
    /// <summary>对焦是否在自动档（只在设备支持对焦时有意义）。</summary>
    public bool FocusAuto { get; private set; } = true;
    /// <summary>抽屉列表的滚动量（px，0 = 最新一张贴底）。</summary>
    public float DrawerScroll { get; set; }
    /// <summary>抽屉能滚多远（渲染时按内容高度算）。</summary>
    public float DrawerScrollMax { get; set; }
    /// <summary>下次渲染把列表滚到"最新一张"（拍完照/刚打开相册时）。</summary>
    public bool ScrollToNewest { get; set; }
    private bool _drawerDragging;
    private float _drawerDragStartY, _drawerDragStartScroll, _lastPointerX, _lastPointerY;
    public bool DrawerOpen { get; set; }
    public int DrawerTab { get; set; }
    /// <summary>抽屉当前模式（浏览 / 多选发白板 / 多选保存 / 对比选图）。</summary>
    public DocCamDrawerMode DrawerMode { get; set; } = DocCamDrawerMode.Normal;
    /// <summary>对比教学选中的两张（顺序 = 左、右；最多两张）。</summary>
    public List<int> ComparePickIds { get; } = new();
    public bool CompareMode => DrawerMode == DocCamDrawerMode.Compare;
    public bool SettingsOpen { get; set; }

    private bool _palmErasing;
    private uint _palmPointerId;
    private long _lastPenContactTick;
    private float _fingerSizeLogical;
    private bool _penDown;
    private uint _penPointerId;
    private long _lastPalmLogTick;

    // ---- 双指手势（2026-12-07）：主触摸层在 DocCam 激活时转进来 ----
    private bool _touchGesture;
    private int _touchGesturePane;
    private float _touchZoom0, _touchDist0;
    private Vector2 _touchPan0, _touchMid0;

    /// <summary>
    /// 双指落下（主触摸层在 DocCam 激活时调用）：记住当前窗格的缩放/平移起点。
    /// 只在第一次进入时记；第二根手指被重报/抬起再落时不重置，避免手势中途跳一下。
    /// </summary>
    internal void BeginTouchGesture(TouchGestures.PairView p)
    {
        if (!Active || _touchGesture) return;
        int paneCount = Layout == DocCamLayout.Grid4 ? 4 : (Layout == DocCamLayout.Split2 ? 2 : 1);
        int idx = Math.Clamp(ActivePane, 0, paneCount - 1);
        var rect = PaneRects[idx];
        if (rect.W < 2f || rect.H < 2f) return;      // 还没渲染过，没有窗格可缩放
        _touchGesture = true;
        _touchGesturePane = idx;
        _touchZoom0 = Panes[idx].Zoom;
        _touchPan0 = new Vector2(Panes[idx].PanX, Panes[idx].PanY);
        _touchDist0 = MathF.Max(1f, Vector2.Distance(p.ScreenA, p.ScreenB));
        _touchMid0 = (p.ScreenA + p.ScreenB) * 0.5f;
    }

    /// <summary>
    /// 双指移动：捏合缩放 + 双指拖动平移（同一套手势里同时生效）。
    /// 缩放围绕**两指初始中点**下的画面内容，拖动跟两指中点的位移走；
    /// 和主界面 `DocPinchZoomFromTouch` 的思路一致，只是目标是展台的窗格而不是整页。
    /// </summary>
    internal bool TouchGestureMove(TouchGestures.PairView p, Vector2 midScreen)
    {
        if (!_touchGesture) return false;
        var pane = Panes[_touchGesturePane];
        var rect = PaneRects[_touchGesturePane];
        if (rect.W < 2f || rect.H < 2f) return true;

        float dist = Vector2.Distance(p.ScreenA, p.ScreenB);
        float zoom = Math.Clamp(_touchZoom0 * (dist / _touchDist0), DocCamPane.MinZoom, DocCamPane.MaxZoom);
        var center = new Vector2(rect.X + rect.W * 0.5f, rect.Y + rect.H * 0.5f);
        var off = _touchMid0 - (center + _touchPan0);
        float ratio = zoom / _touchZoom0;
        var pan = _touchMid0 - center - off * ratio + (midScreen - _touchMid0);

        float limX = MathF.Max(120f, rect.W * 0.65f * zoom);
        float limY = MathF.Max(120f, rect.H * 0.65f * zoom);
        pane.PanX = Math.Clamp(pan.X, -limX, limX);
        pane.PanY = Math.Clamp(pan.Y, -limY, limY);
        pane.SetZoom(zoom);          // 缩放到 1 时会把 pan 归零，和手掌双击复位同一口径
        MarkDirty();
        _host?.InvalidateDocCamFrame();
        return true;
    }

    internal void EndTouchGesture()
    {
        if (!_touchGesture) return;
        _touchGesture = false;
        MarkDirty();
    }
    /// <summary>当前浮层（色板 / 橡皮 / 延时）。同一时刻只开一个。</summary>
    public DocCamPopover Popover { get; set; } = DocCamPopover.None;
    internal DocCamRect PopoverRect;
    public int DelaySeconds { get; set; } = 3;
    public long CountdownEndTick { get; private set; }
    public bool CountdownActive => CountdownEndTick > 0;
    public int CountdownRemainingSec => CountdownEndTick <= 0
        ? 0
        : Math.Max(1, (int)Math.Ceiling((CountdownEndTick - Environment.TickCount64) / 1000.0));

    public long VisualEpoch { get; private set; } = 1;
    public bool NeedsFullRedraw { get; private set; }
    public bool WantsFrame => Active && (CountdownActive || NeedsFullRedraw || (!Frozen && Camera.HasNewFrame(LiveSeq)));

    internal readonly List<DocCamButton> Buttons = new();
    internal readonly DocCamRect[] PaneRects = new DocCamRect[4];
    internal DocCamRect PopupRect;
    internal DocCamRect DrawerRect;
    /// <summary>
    /// 底栏三段白条各自的矩形。它们之间的缝是**画面**（能落墨），
    /// 只有这三块白色卡面本身算界面——点在卡面上不该在画面里留下笔迹。
    /// </summary>
    internal readonly List<DocCamRect> DockGroupRects = new();
    internal string HoverBtnId = "";
    /// <summary>指针是不是停在展台自己的工具条/抽屉/浮层上（光标要显示箭头，不能顶着笔尖）。</summary>
    private bool _overChrome;
    public bool PointerOverChrome => _overChrome;

    /// <summary>
    /// **展台置顶策略——2026-12-07 讨论后决定"先不做"**。
    ///
    /// 老师提的真实场景：开腾讯会议时展台强制置顶，把会议里学生的小窗盖住了。
    /// 讨论结论（见 `docs/architecture.md` 的「ADR-007 窗口置顶策略」）：
    ///   · 展台里不是必须处理——它是"大屏上的实物投影"，批注时要盖住普通窗口；
    ///   · **真正必须处理的是白板 / PDF**（那两处要长期和会议、PPT 共存）。
    /// 所以这里**不加开关**、保持原状；等做白板/PDF 时按文档那套来。
    /// </summary>
    private int _nextSnapId = 1;
    private bool _draggingPan;
    public bool IsDraggingPan => _draggingPan;
    public bool IsPalmErasing => _palmErasing;
    private float _dragStartX, _dragStartY, _dragOrigPanX, _dragOrigPanY;
    private long _lastHandClickTick;

    /// <summary>图形工具当前选的是哪一种（默认箭头：展台里圈重点最常用）。</summary>
    public Tool ShapeTool { get; private set; } = Tool.Arrow;

    /// <summary>
    /// 「清空本页笔迹」等破坏性动作的两步确认（0 = 没按，&gt;0 = 等第二次确认到这一刻）。
    /// 老师在大屏上手滑一次就清掉一节课的板书是不能接受的（参考产品也都要二次确认）。
    /// </summary>
    public long ClearConfirmUntilTick { get; set; }
    public bool ClearConfirmArmed => ClearConfirmUntilTick > Environment.TickCount64;

    /// <summary>
    /// 开/关「移动」（手掌）模式。**和批注工具互斥**（2026-12-06 用户报
    /// "批注和移动能同时选中"）：开移动就把画笔收起来；点批注/橡皮/图形/选择时，
    /// 调用方先调 <see cref="LeaveHandModeForPen"/> 把它关掉。
    /// </summary>
    public void SetHandMode(InkEngine engine, bool on, bool notify = true)
    {
        if (HandMode == on) return;
        HandMode = on;
        if (!on) _draggingPan = false;
        MarkDirty();
        if (notify && engine != null)
        {
            engine.ShowToast(on ? "手掌拖动：按住可移动画面，双击画面复位（点画笔继续批注）" : "已切回批注工具", 1800);
            engine.NotifyDocCamStateChanged();
            engine.InvalidateDocCamFrame();
        }
    }

    public void ToggleHandMode(InkEngine engine) => SetHandMode(engine, !HandMode, notify: true);

    /// <summary>
    /// 选了书写/擦除/图形类工具 = 现在要用笔，**顺手退出移动模式**（否则按钮两个都亮，
    /// 而且落笔被当成平移）。和主界面"换工具就关穿透"是同一条语义。
    /// </summary>
    public void LeaveHandModeForPen(InkEngine engine)
    {
        if (!HandMode) return;
        HandMode = false;
        _draggingPan = false;
        MarkDirty();
        engine?.NotifyDocCamStateChanged();
    }

    public void ToggleFreeze()
    {
        if (Frozen)
        {
            Frozen = false;
            _host?.ShowToast("已恢复实时摄像头画面", 1600);
            MarkDirty();
            _host?.InvalidateDocCamFrame();
            return;
        }
        if (LiveRawBgra == null || LiveW <= 0 || LiveH <= 0)
        {
            _host?.ShowToast("当前暂无可定格的实时画面", 1800);
            return;
        }
        if (FrozenBgra == null || FrozenBgra.Length != LiveRawBgra.Length)
            FrozenBgra = new byte[LiveRawBgra.Length];
        Buffer.BlockCopy(LiveRawBgra, 0, FrozenBgra, 0, LiveRawBgra.Length);
        FrozenW = LiveW;
        FrozenH = LiveH;
        Frozen = true;
        FreezeSeq++;
        _host?.ShowToast("画面已冻结（可拿走原稿安心批注，再点恢复实时）", 2400);
        MarkDirty();
        _host?.InvalidateDocCamFrame();
    }

    /// <summary>打开/关闭某个浮层（同一时刻只有一个）。</summary>
    public void TogglePopover(InkEngine engine, DocCamPopover which)
    {
        Popover = Popover == which ? DocCamPopover.None : which;
        SettingsOpen = false;
        if (engine != null && Popover != DocCamPopover.None)
        {
            // 笔/图形这类浮层一开就是要动手：先退出「移动」，否则按钮两个都亮、
            // 落笔还被当成平移（用户 2026-12-06 报"批注和移动同时选中"）。
            if (Popover is DocCamPopover.Palette or DocCamPopover.Eraser or DocCamPopover.Shapes)
                LeaveHandModeForPen(engine);
            // 色板要改的是笔，先把工具切到笔（否则点颜色是在改橡皮）
            if (Popover == DocCamPopover.Palette && engine.Tool is not (Tool.Pen or Tool.Highlighter))
                engine.SetToolFromUi(Tool.Pen);
            // 图形浮层**不预切工具**：老师常只是翻开看一眼，点画布外就关掉；
            // 预切成箭头会让"关掉浮层后照常写字"变成画箭头。选卡时才换（SelectShape）。
        }
        MarkDirty();
        engine?.InvalidateDocCamFrame();
    }

    public void ClosePopover()
    {
        if (Popover == DocCamPopover.None) return;
        Popover = DocCamPopover.None;
        MarkDirty();
    }

    /// <summary>
    /// Esc 的收尾顺序（和视觉层级一致，从最上面那层往下收）：
    /// 浮层 → 设置 → 抽屉 → 移动 → 对比（回单屏）。全都没开 = false，
    /// **不退出展台**——上课中途误按 Esc 不该把画面弄没。
    /// </summary>
    public bool HandleEscape(InkEngine engine)
    {
        if (Popover != DocCamPopover.None)
        {
            Popover = DocCamPopover.None;
            ResDropdown = CamDropdown.None;
            MarkDirty();
            engine?.InvalidateDocCamFrame();
            return true;
        }
        if (SettingsOpen)
        {
            SettingsOpen = false;
            ResDropdown = CamDropdown.None;
            MarkDirty();
            engine?.InvalidateDocCamFrame();
            return true;
        }
        if (DrawerOpen)
        {
            DrawerOpen = false;
            // 发白板 / 保存都是"一次性选择"，关抽屉就结束；对比态要留着（分屏还在）。
            if (DrawerMode is DocCamDrawerMode.PickSend or DocCamDrawerMode.PickSave)
                ExitDrawerMode();
            MarkDirty();
            engine?.InvalidateDocCamFrame();
            return true;
        }
        if (HandMode)
        {
            SetHandMode(engine, false);
            return true;
        }
        if (Layout != DocCamLayout.Single)
        {
            if (CompareMode) ExitCompare();
            else SetLayout(DocCamLayout.Single);
            return true;
        }
        return false;
    }

    /// <summary>图形浮层里选一种：当场换成那个工具，浮层收起。</summary>
    public void SelectShape(InkEngine engine, Tool tool)
    {
        ShapeTool = tool;
        Popover = DocCamPopover.None;
        if (engine != null)
        {
            LeaveHandModeForPen(engine);
            engine.SetToolFromUi(tool);
        }
        MarkDirty();
        engine?.InvalidateDocCamFrame();
    }

    /// <summary>展台里认作"图形工具"的那一批（和底栏「图形」格的高亮判据同一份）。</summary>
    public static bool IsShapeToolForDocCam(Tool t)
        => t is Tool.Line or Tool.Rectangle or Tool.Ellipse or Tool.Circle or Tool.Triangle
             or Tool.Arrow or Tool.Parallelogram or Tool.Coordinate or Tool.NumberLine
             or Tool.Parabola or Tool.Hyperbola or Tool.Sine or Tool.Cosine
             or Tool.Wave or Tool.Tangent or Tool.ConicEllipse
             or Tool.Cylinder or Tool.Cone or Tool.Cuboid or Tool.Tetrahedron
             or Tool.Prism or Tool.Pyramid or Tool.Frustum;

    /// <summary>
    /// 破坏性动作的两步确认：第一次按只"上膛"（3 秒内再按才真的执行），
    /// 返回 false = 这次只是上膛。大屏上手滑一下就能毁掉一节课的内容，不能只有一步。
    /// </summary>
    public bool ConfirmDestructive()
    {
        long now = Environment.TickCount64;
        if (ClearConfirmUntilTick > now)
        {
            ClearConfirmUntilTick = 0;
            return true;
        }
        ClearConfirmUntilTick = now + 3000;
        MarkDirty();
        return false;
    }

    /// <summary>橡皮浮层：两种橡皮（像素 / 整笔）+ 粗细；和主界面同一套工具与档位。</summary>
    public void SelectEraser(InkEngine engine, bool pixel)
    {
        if (engine == null) return;
        LeaveHandModeForPen(engine);
        engine.SetToolFromUi(pixel ? Tool.PixelEraser : Tool.Eraser);
        MarkDirty();
        engine.InvalidateDocCamFrame();
    }

    /// <summary>
    /// 点底栏「橡皮」：**默认进像素橡皮**（用户 2026-12-06：（主界面默认也是像素）），
    /// 并把浮层切到「像素 / 整笔」那一张——不是再开一次"滑动清屏"。
    /// 已经是橡皮时只开浮层，不改当前形态（老师切过整笔就一直用整笔）。
    /// </summary>
    public void OpenEraserPopover(InkEngine engine)
    {
        // **先定浮层、再换工具**（2026-12-06 用户报"点橡皮没反应、过一会儿才出来"）：
        // 换工具会走 SwitchTool → ApplyCursor/NotifyUiStateChanged，第一次用像素橡皮时
        // 还要现造光标位图（几十毫秒）。旧顺序是先换工具再设 Popover，这中间的几帧
        // 画出来是"工具换了、浮层还没有"，看着就是"点了没反应"。
        // 现在先把 Popover 摆好，后面无论触发几次重绘，浮层都在。
        bool opening = Popover != DocCamPopover.Eraser;
        Popover = opening ? DocCamPopover.Eraser : DocCamPopover.None;
        SettingsOpen = false;
        MarkDirty();

        if (engine != null)
        {
            LeaveHandModeForPen(engine);
            // 已经是橡皮：不动形态（老师切过整笔就一直用整笔）；不是橡皮：默认像素。
            if (engine.Tool is not (Tool.PixelEraser or Tool.Eraser))
                engine.SetToolFromUi(Tool.PixelEraser);
            engine.ApplyCursor();
        }
        MarkDirty();
        engine?.InvalidateDocCamFrame();
    }

    public void Open(InkEngine engine)
    {
        if (engine == null) return;
        _host = engine;
        if (Active)
        {
            Close(engine, restorePage: true);
            return;
        }

        _hadReturnBoard = engine.BoardOn;
        _returnPageKey = engine.Doc.PageKey;
        engine.SetBoardFromUi(false);
        engine.SetPassThroughFromUi(false, toPen: false);
        if (engine.Doc.PageKey != InkDocument.DocCamPageKey)
            engine.Doc.SwitchPage(InkDocument.DocCamPageKey);

        Active = true;
        HandMode = false;
        Frozen = false;
        SettingsOpen = false;
        DrawerOpen = false;
        DrawerMode = DocCamDrawerMode.Normal;
        DrawerTab = 0;
        PickedSnapshots.Clear();
        ComparePickIds.Clear();
        Layout = DocCamLayout.Single;
        ActivePane = 0;
        for (int i = 0; i < 4; i++) { Panes[i].SnapshotId = null; Panes[i].ResetView(); }
        DrawerScroll = 0f;
        Popover = DocCamPopover.None;
        StatusError = "";
        // 首帧从透明开始淡入，避免"画面突然蹦出来"（2026-12-05）
        FirstFrameFade = 0f;
        _firstFrameAtMs = -1;
        if (engine.Tool is not (Tool.Pen or Tool.Highlighter))
            engine.SetToolFromUi(Tool.Pen);

        MarkDirty();
        engine.NotifyDocCamStateChanged();
        engine.InvalidateDocCamFrame();

        RefreshDevicesAndOpen(autoOpen: true);
    }

    /// <summary>
    /// **出图专用入口**（2026-12-05，`--doccamshow` 用）。
    ///
    /// 为什么不直接调 <see cref="Open"/>：
    /// `Open()` 会 SwitchPage 到展台页、并真的去枚举/打开摄像头；而它的回调全走
    /// `PostUi(...)`，出图模式用的 `SettleFrames` **不抽 UI 队列**，
    /// 结果 `Connecting` 永远停在 true，只能出"正在连接摄像头…"那张。
    ///
    /// 所以这里只做"把状态摆成已打开"，相机与设备列表由调用方按需伪造。
    /// </summary>
    internal void EnterForTest(List<DocCamDeviceInfo> devices = null, int deviceIndex = -1)
    {
        Active = true;
        Connecting = false;
        StatusError = "";
        HandMode = false;
        Frozen = false;
        SettingsOpen = false;
        DrawerOpen = false;
        DrawerMode = DocCamDrawerMode.Normal;
        DrawerTab = 0;
        PickedSnapshots.Clear();
        ComparePickIds.Clear();
        Layout = DocCamLayout.Single;
        ActivePane = 0;
        for (int i = 0; i < 4; i++) { Panes[i].SnapshotId = null; Panes[i].ResetView(); }
        FirstFrameFade = 1f;          // 出图不要淡入，要完整画面
        _firstFrameAtMs = -1;
        if (devices != null) Devices = devices;
        DeviceIndex = deviceIndex;
    }

    /// <summary>出图专用：伪造一路实时画面（BGRA，宽高需与 w/h 一致）。</summary>
    internal void SetFakeLiveForTest(byte[] bgra, int w, int h)
    {
        LiveRawBgra = bgra;
        LiveW = w;
        LiveH = h;
        NeedsFullRedraw = true;
    }

    /// <summary>出图专用：直接改 current 分辨率索引（不真的重开相机）。</summary>
    internal void SetResolutionIndexForTest(int idx) => ResolutionIndex = idx;

    /// <summary>出图专用：模拟"正在连接"态。</summary>
    internal void SetConnectingForTest(bool v) => Connecting = v;

    /// <summary>出图专用：模拟错误文案。</summary>
    internal void SetStatusErrorForTest(string msg) => StatusError = msg ?? "";

    /// <summary>出图专用：直接指定下拉列表的矩形（正常渲染会自己算，出图时由渲染填）。</summary>
    internal void SetDropdownRectForTest(DocCamRect r) => DropdownRect = r;

    /// <summary>
    /// 关展台时把**大块内存**还给系统（2026-12-06）：
    /// 相机双缓冲、冻结帧、缩略图显存、pane 位图/scratch。
    ///
    /// 注意**不动相册**（Snapshots / PickedSnapshots）：用户是"退出展台回白板接着讲"，
    /// 再点进来还要看到刚才拍的几张；相册本身每张只有 1440 长边，24 张封顶。
    /// </summary>
    private void ReleaseMemory()
    {
        LiveRawBgra = null;
        LiveW = 0; LiveH = 0; LiveSeq = 0;
        FrozenBgra = null;
        FrozenW = 0; FrozenH = 0;
        _render.DiscardDeviceResources();
        Camera.ReleaseBuffers();
        FirstFrameFade = 1f;
        _firstFrameAtMs = -1;
    }

    public void Close(InkEngine engine, bool restorePage = true)
    {
        bool wasActive = Active;
        Active = false;
        EndTouchGesture();
        if (_palmErasing)
        {
            _palmErasing = false;
            engine?.PalmEraseEnd();
        }
        HandMode = false;
        Frozen = false;
        Connecting = false;
        CountdownEndTick = 0;
        SettingsOpen = false;
        DrawerOpen = false;
        DrawerMode = DocCamDrawerMode.Normal;
        DrawerTab = 0;
        PickedSnapshots.Clear();
        ComparePickIds.Clear();
        _draggingPan = false;
        Camera.Annotating = false;   // 关掉展台必须解除降帧，否则下次打开会继承批注态
        Camera.Close();

        // **内存还给定**（2026-12-06 用户报"开一会儿内存占很多、退不回去"）：
        // Close 原来只停相机、不释放缓冲区 → 2×14MB 帧缓冲、冻结帧、相册原图
        // 全都还挂着。退出展台就是"这一节课结束"，没有理由继续留着。
        // 必须在 Camera.Close() 之后做：先放掉缓冲，采集线程可能又把它建回来。
        ReleaseMemory();

        if (wasActive && engine != null)
        {
            // **退出必须先离开展台页、并清掉展台批注**（2026-12-06 用户报"退出来批注还在桌面"）。
            //
            // 原因有两层：
            //   1) Esc / 更新这两条路径原来传 restorePage:false，展台页被留在了屏幕上，
            //      批注自然就"留在桌面"；
            //   2) 展台页的笔迹从来不清，下次打开还挂着上一节课的字。
            // 所以这里不再看 restorePage：只要当前是展台页，就清掉并切回原页。
            if (engine.Doc.PageKey == InkDocument.DocCamPageKey)
            {
                engine.Doc.ClearSlotHard(InkDocument.DocCamPageKey);
                if (_hadReturnBoard)
                    engine.SetBoardFromUi(true);
                else if (_returnPageKey != InkDocument.DocCamPageKey)
                    engine.Doc.SwitchPage(_returnPageKey);
            }
            else if (restorePage)
            {
                if (_hadReturnBoard)
                    engine.SetBoardFromUi(true);
                else if (_returnPageKey != InkDocument.DocCamPageKey)
                    engine.Doc.SwitchPage(_returnPageKey);
            }
            NeedsFullRedraw = true;
            engine.NotifyDocCamStateChanged();
            engine.InvalidateDocCamFrame();

            // **退出展台 → 主工具条停在穿透模式**（2026-12-07 用户建议）：
            // 展台通常盖在 PPT / 桌面上用，退出后老师下一步是操作 PPT；
            // 不穿透的话覆盖层会把点击吃掉，看起来像"PPT 点不动"。
            // 仅走"用户退出"这条（restorePage=true）；发白板 / 开白板 / 关机都不碰。
            // 白板恢复时不开（穿透与白板互斥，见 SetPassThrough）。
            if (restorePage && !engine.BoardOn
                && engine.Doc.PageKey != InkDocument.BoardPageKey
                && !engine.DocView.IsOpen)
                engine.SetPassThroughFromUi(true, toPen: false);
        }
    }

    public void MarkDirty()
    {
        VisualEpoch++;
        NeedsFullRedraw = true;
    }

    public bool ConsumeDirty()
    {
        if (!NeedsFullRedraw) return false;
        NeedsFullRedraw = false;
        return true;
    }

    public bool Tick(InkEngine engine)
    {
        if (!Active) return false;
        bool changed = false;

        // **批注降帧**（第 1 项优化，2026-12-05）：
        // 拿着笔准备/正在批注时，采集线程降到 12fps，把核让给笔迹渲染。
        // 判据用"当前工具是笔类"而不是"正在落笔"——老师抬笔看题、落笔写字交替，
        // 按"落笔"切换会让帧率在 12/30 之间反复跳，画面一冲一冲反而更难受。
        // 用完笔（切回手掌/选择/冻结）立刻恢复 30fps。
        Camera.Annotating = ShouldThrottleForAnnotation(engine);

        if (!Frozen && Camera.IsRunning && Camera.TryCopyLatestFrame(ref LiveSeq, ref LiveRawBgra, out int nw, out int nh))
        {
            LiveW = nw;
            LiveH = nh;
            NeedsFullRedraw = true;
            changed = true;

            // 首帧淡入的起点：第一次真正拿到画面时开始计时
            if (_firstFrameAtMs < 0) _firstFrameAtMs = _host?.NowMs ?? 0;
        }

        // 首帧淡入推进（~220ms）。这期间持续要帧，所以界面不会"停住再蹦"。
        if (_firstFrameAtMs >= 0 && FirstFrameFade < 1f)
        {
            double now = _host?.NowMs ?? 0;
            float t = (float)Math.Clamp((now - _firstFrameAtMs) / 220.0, 0, 1);
            FirstFrameFade = t;
            NeedsFullRedraw = true;
            changed = true;
        }

        if (CountdownEndTick > 0)
        {
            if (Environment.TickCount64 >= CountdownEndTick)
            {
                CountdownEndTick = 0;
                TakeSnapshot(engine);
            }
            NeedsFullRedraw = true;
            changed = true;
        }
        return changed;
    }

    /// <summary>
    /// 首帧淡入进度（0~1）。1 = 完全不透明，正常显示。
    /// 打开展台时画面不是"突然出现"，而是 220ms 淡入——把"卡了一下"变成"画面浮现"。
    /// </summary>
    public float FirstFrameFade { get; private set; } = 1f;

    /// <summary>首帧到达的时刻（-1 = 还没到）。</summary>
    private double _firstFrameAtMs = -1;

    /// <summary>
    /// 现在该不该把采集帧率降下来。
    ///
    /// 三个前提缺一不可：
    /// 1. 不是在冻结/看快拍（那时根本不需要实时帧）；
    /// 2. 相机在跑（没跑就无所谓）；
    /// 3. 当前工具是**会给画面落墨的笔类**——手掌拖动、选择、截图都不落墨，不该降帧。
    /// </summary>
    private bool ShouldThrottleForAnnotation(InkEngine engine)
    {
        if (engine == null || Frozen || !Camera.IsRunning) return false;
        var tool = engine.Tool;
        return tool is Tool.Pen or Tool.Highlighter;
    }

    public void RefreshDevicesAndOpen(bool autoOpen)
    {
        Connecting = true;
        StatusError = "";
        MarkDirty();
        _host?.InvalidateDocCamFrame();

        Task.Run(() =>
        {
            List<DocCamDeviceInfo> list;
            try { list = DocCamCamera.EnumerateDevices(); }
            catch (Exception ex)
            {
                Console.WriteLine($"[DocCam] 枚举设备异常: {ex.Message}");
                list = new List<DocCamDeviceInfo>();
            }
            _host?.PostUi(() =>
            {
                Devices = list;
                if (list.Count == 0)
                {
                    DeviceIndex = -1;
                    Connecting = false;
                    Camera.Close();
                    StatusError = "未检测到 USB 视频展台或摄像头";
                    _host?.ShowToast("未检测到 USB 摄像头，请连接后点击重检", 2800);
                    MarkDirty();
                    _host?.InvalidateDocCamFrame();
                    return;
                }
                if (DeviceIndex < 0 || DeviceIndex >= list.Count) DeviceIndex = 0;
                if (autoOpen) { _autoFallback = true; OpenCurrentDevice(); }
                else Connecting = false;
            });
        });
    }

    public void OpenCurrentDevice(int prefW = 1920, int prefH = 1080)
    {
        if (DeviceIndex < 0 || DeviceIndex >= Devices.Count) return;
        var dev = Devices[DeviceIndex];
        Frozen = false;
        Connecting = true;
        StatusError = "";
        MarkDirty();
        _host?.InvalidateDocCamFrame();

        Camera.OpenAsync(
            dev.SymbolicLink, prefW, prefH,
            onOpened: () => _host?.PostUi(() =>
            {
                Connecting = false;
                _autoFallback = false;
                ResolutionIndex = 0;
                for (int i = 0; i < Camera.Resolutions.Count; i++)
                {
                    if (Camera.Resolutions[i].Width == Camera.CurrentWidth &&
                        Camera.Resolutions[i].Height == Camera.CurrentHeight)
                    {
                        ResolutionIndex = i;
                        break;
                    }
                }
                _host?.ShowToast($"已连接：{dev.Name}（{Camera.CurrentWidth}×{Camera.CurrentHeight}）", 2000);
                MarkDirty();
                _host?.InvalidateDocCamFrame();
            }),
            onError: err => _host?.PostUi(() =>
            {
                if (_autoFallback && DeviceIndex + 1 < Devices.Count)
                {
                    DeviceIndex++;
                    OpenCurrentDevice(prefW, prefH);
                    return;
                }
                _autoFallback = false;
                Connecting = false;
                StatusError = err ?? "打开摄像头失败";
                _host?.ShowToast(StatusError, 3200);
                MarkDirty();
                _host?.InvalidateDocCamFrame();
            }),
            onFrame: () => _host?.WakeMainLoop());
    }

    public void SwitchDevice()
    {
        var list = DocCamCamera.EnumerateDevices();
        Devices = list;
        if (list.Count == 0) { _host?.ShowToast("未检测到摄像头设备", 2200); return; }
        DeviceIndex = (DeviceIndex + 1) % list.Count;
        OpenCurrentDevice();
    }

    public void SelectDevice(int idx)
    {
        if (idx < 0 || idx >= Devices.Count) return;
        DeviceIndex = idx;
        ResDropdown = CamDropdown.None;
        OpenCurrentDevice();
    }

    /// <summary>按分辨率项直接切换（下拉用）。</summary>
    public void SelectResolution(int idx)
    {
        var list = Camera.Resolutions;
        if (list == null || idx < 0 || idx >= list.Count) return;
        ResolutionIndex = idx;
        ResDropdown = CamDropdown.None;
        var r = list[idx];
        OpenCurrentDevice(r.Width, r.Height);
    }

    public void SwitchResolution()
    {
        var list = Camera.Resolutions;
        if (list == null || list.Count <= 1) { _host?.ShowToast("当前设备仅支持单一分辨率", 1800); return; }
        ResolutionIndex = (ResolutionIndex + 1) % list.Count;
        var r = list[ResolutionIndex];
        OpenCurrentDevice(r.Width, r.Height);
    }

    /// <summary>
    /// **下拉栏**（第 3 项，2026-12-05）。原来信号源/分辨率都是"点一下切下一个"，
    /// 设备 3 个、分辨率 6 档时要连点好几次，而且看不见还有哪些选项。
    /// 改成下拉：一次看清全部，点哪项是哪项——和希沃、VisualCam 的做法对齐。
    /// </summary>
    public CamDropdown ResDropdown { get; set; } = CamDropdown.None;

    /// <summary>下拉展开时占用的矩形（渲染时填、命中测试时读）。</summary>
    internal DocCamRect DropdownRect;

    /// <summary>相机属性翻页（设置页一屏只放 3 项，多了靠它翻）。</summary>
    public int CamPropPage { get; set; }

    /// <summary>
    /// **拍照进相册**（2026-12-07 用户定：**不再自动落盘、不再显示历史**）。
    ///
    /// 以前每拍一张就写一份到「图片\InkTeach展台」，下次打开展台还会扫盘把过去 30 天
    /// 的照片读回来；老师反馈"展台不用保存历史"。现在相册只活在这一次展台会话里，
    /// 要留档走底栏「保存」→ 自己选路径（见 <see cref="SavePickedToFiles"/>）。
    ///
    /// 内存口径不变：只留最长边 <see cref="SnapshotMemorySide"/> 的版本 + 512 缩略图，
    /// 发白板 / 相册卡片都够用。
    /// </summary>
    public void TakeSnapshot(InkEngine engine)
    {
        var pane = Panes[ActivePane];
        if (!TryResolvePaneRaw(pane, out var src, out int sw, out int sh))
        {
            engine?.ShowToast("当前无画面可拍照", 2000);
            return;
        }
        var (bgra, w, h) = DocCamFilters.TransformBgra(src, sw, sh, pane.RotationDeg, pane.MirrorHorizontal, pane.Filter);
        int id = _nextSnapId++;
        var (memBgra, memW, memH) = DocCamFilters.Downscale(bgra, w, h, SnapshotMemorySide);
        // 缩略图**拍照时一次缩好**：相册每帧都要画这些卡片，不能每帧都从 1440 原图采样。
        var (thumbBgra, thumbW, thumbH) = DocCamFilters.Downscale(bgra, w, h, DocCamRender.ThumbSide);
        var item = new DocCamSnapshot
        {
            Id = id,
            Title = $"快拍 #{id}",
            CapturedAt = DateTime.Now,
            Width = memW,
            Height = memH,
            Bgra = memBgra,
            ThumbBgra = thumbBgra,
            ThumbWidth = thumbW,
            ThumbHeight = thumbH,
        };

        Snapshots.Insert(0, item);
        ScrollToNewest = true;
        TrimSessionSnapshots();
        int sessionCount = Snapshots.Count;
        engine?.ShowToast($"已拍照并存入相册（本次 {sessionCount} 张）", 2000);
        MarkDirty();
    }

    /// <summary>
    /// **「＋ 导入本地图片」**（2026-12-06，用户对照希沃：相册空态和列表底部都要有加号）。
    ///
    /// 希沃那套的做法（参考产品）：相册不只收"本机拍的"，本地已有图片也能进来一起讲。
    /// 我们照搬它的语义，但**不做对话框**——老师在大屏上用笔点，系统文件框太难用；
    /// 直接把"导入"做成引擎能力，由界面决定怎么触发（目前是相册里的加号）。
    ///
    /// 一张图进来走和拍照**完全同一条链路**：
    ///   · 内存里留最长边 <see cref="SnapshotMemorySide"/> 的版本（发白板 / 放进格子里用）；
    ///   · 缩略图一次缩好（相册卡片用）；
    ///   · **不写回磁盘**（不是我们拍的，不该复制到用户自己的目录里）。
    /// </summary>
    public DocCamSnapshot ImportImage(InkEngine engine, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var loaded = ImageFile.LoadThumb(path, MaxImportSide);
        if (!loaded.Success)
        {
            engine?.ShowToast($"导入失败：{loaded.Error}", 2600);
            return null;
        }

        // ImageFile 给的是**预乘 alpha** 的 BGRA，而展台上传走 CreateBgraBitmap96 的
        // `AlphaMode.Premultiplied`——两边口径一致，**不做反预乘**（做了反而会把
        // 半透明边缘提亮成一圈白边）。这里只做缩放。
        var (memBgra, memW, memH) = DocCamFilters.Downscale(loaded.Bgra, loaded.Width, loaded.Height, SnapshotMemorySide);
        var (thumbBgra, thumbW, thumbH) = DocCamFilters.Downscale(loaded.Bgra, loaded.Width, loaded.Height, DocCamRender.ThumbSide);

        int id = _nextSnapId++;
        var item = new DocCamSnapshot
        {
            Id = id,
            Title = $"{Path.GetFileNameWithoutExtension(path)}",
            CapturedAt = DateTime.Now,
            Width = memW,
            Height = memH,
            Bgra = memBgra,
            ThumbBgra = thumbBgra,
            ThumbWidth = thumbW,
            ThumbHeight = thumbH,
        };

        Snapshots.Insert(0, item);
        ScrollToNewest = true;
        TrimSessionSnapshots();
        engine?.ShowToast($"已导入 {item.Title}", 2000);
        MarkDirty();
        engine?.InvalidateDocCamFrame();
        return item;
    }

    /// <summary>导入图片的最长边上限（和拍照的内存口径对齐，别把 8000px 的扫描件硬塞进内存）。</summary>
    private const int MaxImportSide = 2048;

    /// <summary>拍/导入的本次课快拍超过 24 张就把最旧的丢掉（相册只在本次会话里用）。</summary>
    private void TrimSessionSnapshots()
    {
        if (Snapshots.Count <= 24) return;
        var dead = Snapshots[^1];
        Snapshots.RemoveAt(Snapshots.Count - 1);
        _render.RemoveThumb(dead.Id);
        PickedSnapshots.Remove(dead.Id);
        ComparePickIds.Remove(dead.Id);
        for (int i = 0; i < 4; i++)
            if (Panes[i].SnapshotId == dead.Id) Panes[i].SnapshotId = null;
        if (CompareMode) ApplyComparePanes();
    }


    /// <summary>
    /// 相册里点「＋ 导入本地图片」：弹系统打开框 → 选一张 → 走 <see cref="ImportImage"/>。
    ///
    /// 弹框期间的纪律和"打开文档"那一套**完全一致**（借焦点 / 摘置顶 / 自检不弹）：
    /// 我们是全屏置顶覆盖层，不这么处理的话文件框会被自己盖住。
    /// </summary>
    public void PickLocalImage(InkEngine engine)
    {
        if (engine == null) return;
        if (!engine.ExportDialogEnabled) { engine.ShowToast("自检模式不弹对话框", 1600); return; }

        string dir = engine.GetUiPref("docDir");
        engine.BorrowFocusForDialog();
        engine.ExportDialogOpen = true;
        string path;
        try { path = ExportFileDialog.AskForImageOpen(engine.OwnerHwndForDialog, dir); }
        catch (Exception ex) { engine.ShowToast($"打开图片失败：{ex.Message}", 2600); return; }
        finally { engine.ExportDialogOpen = false; engine.ReturnFocusAfterDialog(); }

        if (string.IsNullOrEmpty(path)) return;
        var dirOf = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dirOf)) engine.SetUiPref("docDir", dirOf);
        ImportImage(engine, path);
    }

    /// <summary>快拍在**内存**里保留的最长边。1280 时每张约 3.7MB；24 张上限约 90MB。</summary>
    private const int SnapshotMemorySide = 1280;

    /// <summary>抽屉里每张照片是否被勾选（多选发白板 / 多选保存共用）。</summary>
    public HashSet<int> PickedSnapshots { get; } = new();

    /// <summary>进入"多选发白板"：右下底栏「发白板」进；默认全选（和保存同一套选择操作）。</summary>
    public void EnterSendPick() => EnterPick(DocCamDrawerMode.PickSend);

    /// <summary>进入"多选保存"：底栏「保存」进；默认全选（保存整节课的照片最快）。</summary>
    public void EnterSaveMode() => EnterPick(DocCamDrawerMode.PickSave);

    private void EnterPick(DocCamDrawerMode mode)
    {
        if (Snapshots.Count == 0)
        {
            _host?.ShowToast("相册里还没有照片，先拍照或导入", 2200);
            return;
        }
        // 对比态和保存/发白板是两套选择：先进其中一个，先把对比收掉（单屏、清左右标）。
        if (CompareMode) ExitCompare(quiet: true);
        DrawerMode = mode;
        PickedSnapshots.Clear();
        if (mode is DocCamDrawerMode.PickSave or DocCamDrawerMode.PickSend)
            foreach (var s in Snapshots) PickedSnapshots.Add(s.Id);
        DrawerOpen = true;
        DrawerTab = 0;
        ScrollToNewest = true;
        MarkDirty();
        _host?.InvalidateDocCamFrame();
    }

    /// <summary>退出多选（发白板 / 保存）；对比态不受影响。</summary>
    public void ExitDrawerMode()
    {
        if (DrawerMode is DocCamDrawerMode.PickSend or DocCamDrawerMode.PickSave)
            DrawerMode = DocCamDrawerMode.Normal;
        PickedSnapshots.Clear();
        MarkDirty();
    }

    /// <summary>「全选」当前是否全选（保存模式那颗圆圈）。</summary>
    public bool AllPicked => Snapshots.Count > 0 && PickedSnapshots.Count >= Snapshots.Count;

    public void TogglePickAll()
    {
        bool all = AllPicked;
        PickedSnapshots.Clear();
        if (!all) foreach (var s in Snapshots) PickedSnapshots.Add(s.Id);
        MarkDirty();
    }

    /// <summary>
    /// **多选统一发白板**（2026-12-06 立，2026-12-07 改排法）。
    ///
    /// 原来把选中的照片拼成一张 2×2 的图（`ComposeSheet`），老师反馈"合起来了"。
    /// 现在**照搬截图「贴到白板」的逻辑**：一张一屏、从上往下排
    /// （当前屏有内容就翻下一屏、图贴顶部居中，见 `AdvanceToCleanBoardScreen`）。
    /// 顺序 = 相册里**从上到下**（列表最新的贴底，所以按 `Snapshots` 倒序）。
    /// </summary>
    public void SendPickedToBoard(InkEngine engine)
    {
        if (engine == null) return;
        var picked = PickedInAlbumOrder();
        if (picked.Count == 0) { engine.ShowToast("先勾选要发的照片", 1800); return; }

        var imgs = new List<ImageData>(picked.Count);
        foreach (var s in picked)
        {
            var img = ImageData.Adopt(s.Width, s.Height, (byte[])s.Bgra.Clone(), hasAlpha: false);
            if (img != null) imgs.Add(img);
        }
        if (imgs.Count == 0) { engine.ShowToast("图像转换失败", 2000); return; }

        int n = imgs.Count;
        PickedSnapshots.Clear();
        DrawerMode = DocCamDrawerMode.Normal;
        Close(engine, restorePage: false);
        if (n == 1)
        {
            engine.InsertDocCamImageToBoard(imgs[0], null, default);
            engine.ShowToast("已发送 1 张照片到白板", 2200);
        }
        else
        {
            int placed = engine.InsertDocCamImagesToBoard(imgs);
            engine.ShowToast(placed == n
                ? $"已发送 {n} 张照片到白板（从上往下排）"
                : $"已发送 {placed}/{n} 张照片到白板", 2400);
        }
    }

    /// <summary>
    /// 多选发白板的顺序：**相册从上到下** = `Snapshots` 倒序（列表里最新的贴底）。
    /// 单拆出来给单元测试直接验证顺序（引擎落图那段要真窗口，测不了）。
    /// </summary>
    internal List<DocCamSnapshot> PickedInAlbumOrder()
        => Snapshots.Where(s => PickedSnapshots.Contains(s.Id) && s.Bgra != null).Reverse().ToList();

    /// <summary>
    /// **多选保存到磁盘**（2026-12-07）：底栏「保存」→ 勾选 → 弹系统另存为 → 写 PNG。
    /// 一张 = 用用户选的文件名；多张 = 在用户选的目录里按 `名字_1.png …` 排。
    /// 保存的是**内存里 1280 长边**的那份（和发白板同口径），不是原始 2560 大图。
    /// </summary>
    public void SavePickedToFiles(InkEngine engine)
    {
        if (engine == null) return;
        var picked = PickedInAlbumOrder();
        if (picked.Count == 0) { engine.ShowToast("先勾选要保存的照片", 1800); return; }
        if (!engine.ExportDialogEnabled) { engine.ShowToast("自检模式不弹对话框", 1600); return; }

        string suggested = $"展台_{DateTime.Now:yyyyMMdd_HHmm}.png";
        string dir = engine.GetUiPref("doccam.saveDir");
        string path = null;
        engine.BorrowFocusForDialog();
        engine.ExportDialogOpen = true;
        try { path = ExportFileDialog.AskForPhotoSave(engine.OwnerHwndForDialog, suggested, dir); }
        catch (Exception ex) { engine.ShowToast($"保存失败：{ex.Message}", 2600); return; }
        finally { engine.ExportDialogOpen = false; engine.ReturnFocusAfterDialog(); }
        if (string.IsNullOrEmpty(path)) return;

        string folder = Path.GetDirectoryName(path) ?? "";
        int saved = SavePickedToDirectory(folder, Path.GetFileNameWithoutExtension(path), out string err);
        var dirOf = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dirOf)) engine.SetUiPref("doccam.saveDir", dirOf);

        if (saved > 0)
        {
            ExitDrawerMode();
            engine.ShowToast(saved == 1 ? "已保存照片" : $"已保存 {saved} 张照片", 2200);
        }
        else
        {
            engine.ShowToast(string.IsNullOrEmpty(err) ? "保存失败" : $"保存失败：{err}", 2800);
        }
    }

    /// <summary>
    /// 把勾选的照片写成 PNG（**单拆出来给单元测试**：系统对话框在自检里不弹）。
    /// 返回成功张数；<paramref name="error"/> 是第一条异常文案（没异常为空）。
    /// </summary>
    internal int SavePickedToDirectory(string folder, string stem, out string error)
    {
        error = "";
        var picked = PickedInAlbumOrder();
        if (picked.Count == 0 || string.IsNullOrEmpty(folder)) return 0;
        int saved = 0;
        try
        {
            for (int i = 0; i < picked.Count; i++)
            {
                string file = picked.Count == 1
                    ? Path.Combine(folder, stem + ".png")
                    : Path.Combine(folder, $"{stem}_{i + 1}.png");
                // 预乘 alpha → 铺白底再编码（导入的 PNG 有透明边缘时不会发灰发黑）
                var flat = ExportImages.OverWhiteBgra(picked[i].Bgra, picked[i].Width, picked[i].Height)
                           ?? picked[i].Bgra;
                var png = DocCamFilters.EncodePng(flat, picked[i].Width, picked[i].Height);
                if (png.Length == 0) continue;
                File.WriteAllBytes(file, png);
                saved++;
            }
        }
        catch (Exception ex) { error = ex.Message; }
        return saved;
    }

    /// <summary>
    /// **对比教学**（2026-12-07，照希沃）：点底栏「对比教学」进入左右分屏，
    /// 默认拿最新的两张（老的放左、新的放右）；也可以再点相册换图。
    /// 再点一次 = 退出对比。
    /// </summary>
    public void ToggleCompare()
    {
        if (CompareMode) { ExitCompare(); return; }
        if (Snapshots.Count == 0)
        {
            _host?.ShowToast("相册里还没有照片，先拍照或导入", 2200);
            DrawerOpen = true;
            DrawerTab = 0;
            MarkDirty();
            return;
        }

        DrawerMode = DocCamDrawerMode.Compare;
        PickedSnapshots.Clear();
        ComparePickIds.Clear();
        // 列表最新在前：取两张再倒过来 = 老的左、新的右（和相册"从上到下"一致）
        foreach (var s in Snapshots.Where(x => x.Bgra != null).Take(2).Reverse())
            ComparePickIds.Add(s.Id);

        Layout = DocCamLayout.Split2;
        ActivePane = 0;
        ApplyComparePanes();
        DrawerOpen = true;
        DrawerTab = 0;
        ScrollToNewest = true;
        _host?.ShowToast("对比教学：点相册换图（第一张在左，第二张在右）", 2600);
        MarkDirty();
        _host?.InvalidateDocCamFrame();
    }

    /// <summary>退出对比教学：回到单屏实时画面（相册保留）。<paramref name="quiet"/> = 内部切换时不弹提示。</summary>
    public void ExitCompare(bool quiet = false)
    {
        ComparePickIds.Clear();
        if (DrawerMode == DocCamDrawerMode.Compare) DrawerMode = DocCamDrawerMode.Normal;
        for (int i = 0; i < 4; i++) { Panes[i].SnapshotId = null; Panes[i].ResetView(); }
        Layout = DocCamLayout.Single;
        ActivePane = 0;
        MarkDirty();
        if (!quiet) _host?.ShowToast("已退出对比教学", 1600);
        _host?.InvalidateDocCamFrame();
    }

    /// <summary>
    /// 对比选图：点一张没选过的 → 先左后右；两张都满 → 替换右图；
    /// 点已选的那张 → 取消（后面的那张自然补到左边）。
    /// </summary>
    public void ToggleComparePick(DocCamSnapshot snap)
    {
        if (snap == null || !CompareMode) return;
        int at = ComparePickIds.IndexOf(snap.Id);
        if (at >= 0) ComparePickIds.RemoveAt(at);
        else if (ComparePickIds.Count < 2) ComparePickIds.Add(snap.Id);
        else ComparePickIds[1] = snap.Id;
        ApplyComparePanes();
        MarkDirty();
        _host?.InvalidateDocCamFrame();
    }

    /// <summary>把选中的两张按"左、右"放进两个窗格；空出来的一侧保持实时画面。</summary>
    private void ApplyComparePanes()
    {
        for (int i = 0; i < 2; i++)
        {
            Panes[i].SnapshotId = i < ComparePickIds.Count ? ComparePickIds[i] : (int?)null;
            Panes[i].ResetView();
        }
    }
    public CamProp FocusProp
    {
        get
        {
            var p = Camera.Properties?.FirstOrDefault(x => x.Id == CamControls.Focus && (x.Usable || x.SupportsAuto));
            return p ?? Camera.UsableProperties?.FirstOrDefault(x => x.Id == CamControls.Focus && (x.Usable || x.SupportsAuto));
        }
    }

    /// <summary>画对焦行前同步驱动状态：自动/手动以相机当前 flags 为准（用户点完 Set 后会更新）。</summary>
    public void SyncFocusFromCamera()
    {
        var p = FocusProp;
        if (p != null && p.CurrentFlags != 0) FocusAuto = p.IsAuto;
    }

    /// <summary>对焦：自动 / 锁定。只对支持对焦的设备生效；驱动拒绝时界面不假装成功。</summary>
    public void SetFocusAuto(bool auto)
    {
        var p = FocusProp;
        if (p == null) return;
        bool ok;
        if (auto)
        {
            if (!p.SupportsAuto) { _host?.ShowToast("该相机不支持自动对焦", 2000); return; }
            ok = Camera.SetPropertyAuto(p);
        }
        else
        {
            if (!p.Usable) { _host?.ShowToast("该相机不支持锁定对焦", 2000); return; }
            // 先读"当前"对焦位置再锁：探测时的 Current 可能早就过时，直接用会让画面跳一下。
            Camera.RefreshProperty(p);
            ok = Camera.SetProperty(p, p.Current);
        }
        if (!ok) { _host?.ShowToast("相机拒绝了对焦设置", 2000); return; }
        FocusAuto = auto;
        MarkDirty();
        _host?.InvalidateDocCamFrame();
    }

    public void StartOrCancelCountdown()
    {
        if (CountdownActive)
        {
            CountdownEndTick = 0;
            _host?.ShowToast("已取消延时拍照", 1600);
            MarkDirty();
            return;
        }
        if (!TryResolvePaneRaw(Panes[ActivePane], out _, out _, out _))
        {
            _host?.ShowToast("当前无画面可拍照", 2000);
            return;
        }
        CountdownEndTick = Environment.TickCount64 + DelaySeconds * 1000L;
        _host?.ShowToast($"将在 {DelaySeconds} 秒后自动拍照…", 1800);
        MarkDirty();
    }

    /// <summary>
    /// 打开系统"相机隐私"设置页。
    ///
    /// **必须先把我们自己的置顶让开**（2026-12-06 用户报"点了没反应"）：
    /// 覆盖层是 WS_EX_TOPMOST + 铺满整屏，系统设置窗口弹出来会被它整个盖住，
    /// 用户看到的"没反应"其实就是设置页藏在我们后面。
    /// 做法和导出文件对话框一样：调 <see cref="InkEngine.EnterSystemDialogMode"/> 让出一段时间。
    /// </summary>
    public void OpenPrivacySettings(InkEngine engine)
    {
        engine?.EnterSystemDialogMode(8000);
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:privacy-webcam")
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            _host?.ShowToast($"打不开系统设置：{ex.Message}", 2600);
        }
    }

    public void SetLayout(DocCamLayout target)
    {
        Layout = target;
        int maxPanes = Layout == DocCamLayout.Grid4 ? 4 : (Layout == DocCamLayout.Split2 ? 2 : 1);
        if (ActivePane >= maxPanes) ActivePane = 0;
        if (Layout == DocCamLayout.Single)
        {
            Panes[0].SnapshotId = null;
        }
        else if (Snapshots.Count > 0)
        {
            for (int i = 1; i < maxPanes; i++)
                if (Panes[i].SnapshotId == null && i - 1 < Snapshots.Count)
                    Panes[i].SnapshotId = Snapshots[i - 1].Id;
        }
        _host?.ShowToast("当前视图：" + (Layout == DocCamLayout.Single ? "单屏实时展台" : DocCamFilters.LayoutLabel(Layout)), 1800);
        MarkDirty();
    }

    public void AssignSnapshotToPane(DocCamSnapshot snap)
    {
        if (snap == null) return;
        if (Layout == DocCamLayout.Single)
        {
            Panes[0].SnapshotId = snap.Id;
            Panes[0].ResetView();
            _host?.ShowToast($"正在查看 {snap.Title}（再点一下缩略图回到摄像头）", 2400);
        }
        else
        {
            int maxPanes = Layout == DocCamLayout.Grid4 ? 4 : 2;
            int putIdx = ActivePane;
            Panes[putIdx].SnapshotId = snap.Id;
            Panes[putIdx].ResetView();
            ActivePane = (ActivePane + 1) % maxPanes;
            _host?.ShowToast($"分屏 {putIdx + 1} 已放入 {snap.Title}", 1800);
        }
        MarkDirty();
    }

    public void CycleLayout() => SetLayout((DocCamLayout)(((int)Layout + 1) % 3));

    public void DeleteSnapshot(int id)
    {
        Snapshots.RemoveAll(s => s.Id == id);
        PickedSnapshots.Remove(id);
        ComparePickIds.Remove(id);
        _render.RemoveThumb(id);
        for (int i = 0; i < 4; i++) if (Panes[i].SnapshotId == id) Panes[i].SnapshotId = null;
        if (Snapshots.Count == 0 && CompareMode) ExitCompare();
        else if (CompareMode) ApplyComparePanes();
        if (Snapshots.Count == 0 && DrawerMode is DocCamDrawerMode.PickSend or DocCamDrawerMode.PickSave)
            DrawerMode = DocCamDrawerMode.Normal;
        MarkDirty();
    }

    public void ClearSnapshots()
    {
        foreach (var s in Snapshots)
            _render.RemoveThumb(s.Id);
        Snapshots.Clear();
        PickedSnapshots.Clear();
        ComparePickIds.Clear();
        DrawerMode = DocCamDrawerMode.Normal;
        DrawerScroll = 0f;
        for (int i = 0; i < 4; i++) Panes[i].SnapshotId = null;
        if (Layout != DocCamLayout.Single) { Layout = DocCamLayout.Single; ActivePane = 0; }
        MarkDirty();
    }

    public void SendToBoard(InkEngine engine, DocCamSnapshot singleSnap = null)
    {
        if (engine == null) return;
        byte[] bgra; int w, h;
        if (singleSnap?.Bgra != null)
        {
            bgra = (byte[])singleSnap.Bgra.Clone();
            w = singleSnap.Width;
            h = singleSnap.Height;
        }
        else
        {
            int count = Layout == DocCamLayout.Grid4 ? 4 : (Layout == DocCamLayout.Split2 ? 2 : 1);
            var parts = new List<(byte[] Bgra, int Width, int Height)>(count);
            for (int i = 0; i < count; i++)
            {
                var p = Panes[i];
                if (!TryResolvePaneRaw(p, out var src, out int sw, out int sh)) continue;
                parts.Add(DocCamFilters.TransformBgra(src, sw, sh, p.RotationDeg, p.MirrorHorizontal, p.Filter));
            }
            if (parts.Count == 0) { engine.ShowToast("暂无可发送的画面", 2000); return; }
            (bgra, w, h) = DocCamFilters.ComposeGrid(parts, Layout);
        }

        var img = ImageData.Adopt(w, h, bgra, hasAlpha: false);
        if (img == null) { engine.ShowToast("图像转换失败", 2000); return; }

        List<Stroke> carryStrokes = null;
        DocCamRect srcVis = default;
        if (singleSnap == null && Layout == DocCamLayout.Single && engine.Doc.Strokes.Count > 0 && w > 0 && h > 0)
        {
            var r0 = PaneRects[0];
            float fit = MathF.Min(r0.W / w, r0.H / h) * Panes[0].Zoom;
            float vw = w * fit, vh = h * fit;
            srcVis = new DocCamRect(r0.X + (r0.W - vw) * 0.5f + Panes[0].PanX, r0.Y + (r0.H - vh) * 0.5f + Panes[0].PanY, vw, vh);
            carryStrokes = new List<Stroke>(engine.Doc.Strokes.Count);
            foreach (var st in engine.Doc.Strokes) carryStrokes.Add(st.Clone());
        }

        Close(engine, restorePage: false);
        engine.InsertDocCamImageToBoard(img, carryStrokes, srcVis);
    }

    public bool TryResolvePaneRaw(DocCamPane pane, out byte[] bgra, out int w, out int h)
    {
        if (pane.SnapshotId.HasValue)
        {
            var snap = Snapshots.FirstOrDefault(s => s.Id == pane.SnapshotId.Value);
            if (snap?.Bgra != null) { bgra = snap.Bgra; w = snap.Width; h = snap.Height; return true; }
            pane.SnapshotId = null;
        }
        if (Frozen && FrozenBgra != null && FrozenW > 0 && FrozenH > 0)
        {
            bgra = FrozenBgra; w = FrozenW; h = FrozenH; return true;
        }
        if (LiveRawBgra != null && LiveW > 0 && LiveH > 0)
        {
            bgra = LiveRawBgra; w = LiveW; h = LiveH; return true;
        }
        bgra = null; w = 0; h = 0; return false;
    }

    /// <summary>
    /// 手掌/笔的按下前置处理：笔接触打点（500ms 误触保护）、手掌擦接管、手掌擦进行中吞掉其它触点。
    /// 返回 true = 这一下已经被处理，调用方直接 return。
    /// </summary>
    private bool TryPalmTouchDown(InkEngine engine, float sx, float sy,
        uint pointerId, uint pointerType, float touchSize, float canvasX, float canvasY)
    {
        // 最近一次笔接触（手掌误触保护用）：Ultra 的规则是"最近 500ms 有笔，
        // 手掌/宽触点一律吞掉，不当橡皮"。
        if (pointerType == Native.PT_PEN)
        {
            _lastPenContactTick = Environment.TickCount64;
            _penDown = true;
            _penPointerId = pointerId;
            if (_palmErasing)
            {
                _palmErasing = false;
                engine?.PalmEraseEnd();
            }
        }
        if (_palmErasing) return true;      // 手掌擦进行中：其它触点不落墨、不抢

        // 手掌擦（参考 Ink-Canvas-Ultra）：只在设置里的「手势」档启用；
        // 「单指书写」档一根手指永远写字、多余触点忽略（面积差不会再参与判定）。
        if (pointerType == Native.PT_TOUCH && touchSize > 0f
            && engine?.TouchGesturesOn == true && IsPalmSized(engine, touchSize))
        {
            if (_penDown || Environment.TickCount64 - _lastPenContactTick < 500) return true;
            if (ChromeHit(sx, sy)) return true;
            StartPalmErase(engine, canvasX, canvasY, touchSize, pointerId);
            return true;
        }
        return false;
    }

    public bool OnPointerDown(InkEngine engine, float sx, float sy,
        uint pointerId = 0, uint pointerType = 0, float touchSize = 0f,
        float canvasX = 0f, float canvasY = 0f)
    {
        if (!Active) return false;
        _overChrome = false;
        if (TryPalmTouchDown(engine, sx, sy, pointerId, pointerType, touchSize, canvasX, canvasY)) return true;

        for (int i = Buttons.Count - 1; i >= 0; i--)
        {
            if (Buttons[i].Rect.Contains(sx, sy))
            {
                _overChrome = true;
                // 下拉展开时，点到下拉之外就收起（不穿透到下面的按钮，避免误触）
                if (ResDropdown != CamDropdown.None && !DropdownRect.Contains(sx, sy)
                    && !Buttons[i].Id.StartsWith("set.devpick", StringComparison.Ordinal)
                    && !Buttons[i].Id.StartsWith("set.respick", StringComparison.Ordinal))
                {
                    ResDropdown = CamDropdown.None;
                    MarkDirty();
                    return true;
                }
                Buttons[i].OnClick?.Invoke();
                MarkDirty();
                return true;
            }
        }        if (Popover != DocCamPopover.None)
        {
            if (PopoverRect.Contains(sx, sy))
            {
                _overChrome = true;
                return true;
            }
            // 点在浮层外 = 收起浮层，**但这一下不吞**：
            // 用户报"点完笔第一笔被吃掉"——旧代码在这里 return true，
            // 于是收起浮层的这一次按下不会落墨，得再抬笔重按。现在 fall through，
            // 同一按既能关浮层也能开始画（和主界面点面板外"关掉并照常落笔"一致）。
            ClosePopover();
        }
        if (SettingsOpen)
        {
            if (PopupRect.Contains(sx, sy))
            {
                _overChrome = true;
                return true;
            }
            // 和浮层同一条：点设置面板外 = 收起，但这一下**继续给画布**（别吞第一笔）。
            SettingsOpen = false;
            MarkDirty();
        }
        if (DrawerOpen && DrawerRect.Contains(sx, sy))
        {
            _overChrome = true;
            _drawerDragging = true;
            _drawerDragStartY = sy;
            _drawerDragStartScroll = DrawerScroll;
            return true;
        }
        // 底栏三块白卡面本身：算界面，别让笔在卡面上留下一道
        //（卡面之间的缝仍是画面，照常落墨——参考产品也是这样）。
        foreach (var g in DockGroupRects)
        {
            if (g.Contains(sx, sy))
            {
                _overChrome = true;
                return true;
            }
        }

        int paneCount = Layout == DocCamLayout.Grid4 ? 4 : (Layout == DocCamLayout.Split2 ? 2 : 1);
        for (int i = 0; i < paneCount; i++)
        {
            if (PaneRects[i].Contains(sx, sy))
            {
                if (ActivePane != i) { ActivePane = i; MarkDirty(); }

                if (HandMode || (engine.Tool == Tool.Marquee && Panes[i].Zoom > 1.02f))
                {
                    long now = Environment.TickCount64;
                    if (HandMode && now - _lastHandClickTick < 320)
                    {
                        Panes[i].ResetView();
                        _lastHandClickTick = 0;
                        engine?.ShowToast("画面已复位至 100%", 1400);
                        MarkDirty();
                        return true;
                    }
                    _lastHandClickTick = now;
                    _draggingPan = true;
                    _dragStartX = sx;
                    _dragStartY = sy;
                    _dragOrigPanX = Panes[i].PanX;
                    _dragOrigPanY = Panes[i].PanY;
                    return true;
                }
                break;
            }
        }
        return false; // 放行给 InkTeach 原生画笔/橡皮/图形直接书写批注
    }

    /// <summary>
    /// 手掌尺寸判定（参考 Ink-Canvas-Ultra 的 BoundsWidth / ThresholdValue）：
    ///   · 手指基线：&lt;45 逻辑像素的触点当作手指样本，EMA 学习这台屏的"指纹"；
    ///   · 手掌：≥75 逻辑像素（= Ultra 的 30 × 2.5），或明显大于本机基线（&gt;2.5 倍且 &gt;40）。
    /// 接触面积为 0 的屏（部分红外/驱动）直接禁用，绝不按坐标猜。
    /// </summary>
    private bool IsPalmSized(InkEngine engine, float touchSizePx)
    {
        float dpi = MathF.Max(1f, engine?.DpiScale ?? 1f);
        float logical = touchSizePx / dpi;
        if (logical <= 0f) return false;
        float baseline = _fingerSizeLogical;

        if (logical < 45f)
        {
            _fingerSizeLogical = baseline <= 0f ? logical : baseline * 0.75f + logical * 0.25f;
            return false;
        }
        bool palm = IsPalmContactForTest(logical, _fingerSizeLogical);
        long nowTick = Environment.TickCount64;
        if (nowTick - _lastPalmLogTick >= 1000)
        {
            _lastPalmLogTick = nowTick;
            Console.WriteLine($"[DocCam] 宽触点 {logical:F0} 逻辑px（手指基线 {_fingerSizeLogical:F0}）→ {(palm ? "手掌擦" : "按手指处理")}");
        }
        return palm;
    }

    /// <summary>纯判定（单元测试用）：接触宽度（逻辑px）是否按手掌处理。</summary>
    internal static bool IsPalmContactForTest(float logical, float baseline)
        => logical >= 75f || (baseline > 0f && logical > 40f && logical > baseline * 2.5f);

    private void StartPalmErase(InkEngine engine, float canvasX, float canvasY, float touchSizePx, uint pointerId)
    {
        if (engine == null) return;
        float dpi = MathF.Max(1f, engine.DpiScale);
        float logical = touchSizePx / dpi;
        _palmErasing = true;
        _palmPointerId = pointerId;
        // 手掌擦开始 = 进入书写上下文：收起浮层/设置，避免压在面板上还留着
        Popover = DocCamPopover.None;
        SettingsOpen = false;
        ResDropdown = CamDropdown.None;
        // Ultra 的 EraserSize 默认 0.8：橡皮直径 = 接触宽度 × 0.8。
        engine.PalmEraseBegin(canvasX, canvasY, Math.Clamp(logical * 0.8f, 24f, 320f));
        Console.WriteLine($"[DocCam] 手掌擦：接触 {touchSizePx:F0}px → 橡皮 {Math.Clamp(logical * 0.8f, 24f, 320f):F0} 逻辑px");
        MarkDirty();
    }

    /// <summary>手掌压在工具栏/抽屉/浮层上时不能触发擦除，也不能当点击（大屏上手掌压到按钮很常见）。</summary>
    private bool ChromeHit(float sx, float sy)
    {
        for (int i = Buttons.Count - 1; i >= 0; i--)
            if (Buttons[i].Rect.Contains(sx, sy)) return true;
        if (Popover != DocCamPopover.None && PopoverRect.Contains(sx, sy)) return true;
        if (SettingsOpen && PopupRect.Contains(sx, sy)) return true;
        if (DrawerOpen && DrawerRect.Contains(sx, sy)) return true;
        foreach (var g in DockGroupRects) if (g.Contains(sx, sy)) return true;
        return false;
    }

    public bool OnPointerMove(InkEngine engine, float sx, float sy,
        uint pointerId = 0, uint pointerType = 0, float canvasX = 0f, float canvasY = 0f)
    {
        if (!Active) return false;
        if (pointerType == Native.PT_PEN) _lastPenContactTick = Environment.TickCount64;
        if (_palmErasing)
        {
            if (pointerId == _palmPointerId || pointerId == 0)
            {
                engine?.PalmEraseMove(canvasX, canvasY);
                MarkDirty();
            }
            return true;
        }
        _lastPointerX = sx;
        _lastPointerY = sy;
        if (_drawerDragging)
        {
            DrawerScroll = Math.Clamp(_drawerDragStartScroll + (sy - _drawerDragStartY), 0f, MathF.Max(0f, DrawerScrollMax));
            MarkDirty();
            return true;
        }
        if (_draggingPan)
        {
            var p = Panes[ActivePane];
            var r = PaneRects[ActivePane];
            float limX = MathF.Max(120f, r.W * 0.65f * p.Zoom);
            float limY = MathF.Max(120f, r.H * 0.65f * p.Zoom);
            p.PanX = Math.Clamp(_dragOrigPanX + (sx - _dragStartX), -limX, limX);
            p.PanY = Math.Clamp(_dragOrigPanY + (sy - _dragStartY), -limY, limY);
            MarkDirty();
            return true;
        }
        string hit = "";
        for (int i = Buttons.Count - 1; i >= 0; i--)
            if (Buttons[i].Rect.Contains(sx, sy)) { hit = Buttons[i].Id; break; }
        if (hit != HoverBtnId) { HoverBtnId = hit; MarkDirty(); }
        bool overGroup = false;
        foreach (var g in DockGroupRects) if (g.Contains(sx, sy)) { overGroup = true; break; }
        _overChrome = hit.Length > 0 || overGroup
            || (DrawerOpen && DrawerRect.Contains(sx, sy))
            || (SettingsOpen && PopupRect.Contains(sx, sy))
            || (Popover != DocCamPopover.None && PopoverRect.Contains(sx, sy));
        _ = engine;
        return hit.Length > 0 || overGroup
            || (DrawerOpen && DrawerRect.Contains(sx, sy))
            || (SettingsOpen && PopupRect.Contains(sx, sy))
            || (Popover != DocCamPopover.None && PopoverRect.Contains(sx, sy));
    }

    public bool OnPointerUp(InkEngine engine, uint pointerId = 0, uint pointerType = 0)
    {
        if (pointerId != 0 && pointerId == _penPointerId)
        {
            _penDown = false;
            _lastPenContactTick = Environment.TickCount64;
        }
        if (pointerType == Native.PT_PEN) _lastPenContactTick = Environment.TickCount64;
        if (_palmErasing)
        {
            if (pointerId == _palmPointerId || pointerId == 0)
            {
                _palmErasing = false;
                engine?.PalmEraseEnd();
                MarkDirty();
            }
            return true;
        }
        if (_drawerDragging)
        {
            _drawerDragging = false;
            return true;
        }
        if (!_draggingPan) return false;
        _draggingPan = false;
        return true;
    }

    public bool OnWheel(InkEngine engine, int delta)
    {
        if (!Active) return false;
        if (DrawerOpen && DrawerRect.Contains(_lastPointerX, _lastPointerY))
        {
            DrawerScroll = Math.Clamp(DrawerScroll + (delta > 0 ? 120f : -120f), 0f, MathF.Max(0f, DrawerScrollMax));
            MarkDirty();
            return true;
        }
        var p = Panes[ActivePane];
        p.SetZoom(delta > 0 ? p.Zoom * 1.18f : p.Zoom / 1.18f);
        MarkDirty();
        engine?.InvalidateDocCamFrame();
        return true;
    }



    public void RenderBackground(ID2D1DeviceContext ctx, InkEngine app, float w, float h, float scale)
        => _render.RenderBackground(ctx, app, this, w, h, scale);

    public void RenderChrome(ID2D1DeviceContext ctx, InkEngine app, float w, float h, float scale)
        => _render.RenderChrome(ctx, app, this, w, h, scale);

    public void DiscardGpuResources() => _render.DiscardDeviceResources();

    public void Dispose()
    {
        Camera.Dispose();
        _render.DiscardDeviceResources();
    }
}
