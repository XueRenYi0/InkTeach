// [职责] PPT 批注：放映联动、按页落盘、翻页。
// [测试] --ppttest

using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Vortice.Mathematics;

namespace InkEngine;

// =====================================================================================
//  PPT 模式：引擎侧的状态机与存取
//
//  参考出处（用户 2026-09-26 拍板"完全隔离，参考 InkClass 原味"）：
//    · **InkClass**（GPLv3，本机 `画布测试\Ink-Canvas-Dev\Ink Canvas\MW_PPT.cs`）：
//      进放映装载 / 翻页保存上一页再装下一页 / 退出放映逐页写盘 + 记 Position 的
//      生命周期，全部照它的语义；"清空只清当前页"也来自它（见 Model 的页槽注释）。
//    · **Ink Canvas Ultra**（GPLv3，`MW_PPT.cs`）：页的键用 **SlideID**（插入/删除页
//      后批注不串）、退出放映回桌面批注。
//    · **ICC 社区版**（GPLv3，`PPTInkManager.cs`）：每页一个文件、
//      "退出写盘、进入读回、Position 记上次播到第几页"。
//
//  我们的适配（两处，都是用户点的头）：
//    ① **页槽代替"清空 + 重放"**：切页 O(1)（见 Model.cs 的 PageSlot）；
//       桌面批注天然留在 0 号页，**不需要** Ultra 那套 `_desktopStrokesBackup` 备份/还原；
//    ② **每页记住自己滚到哪**（相机偏移），而且保留"页内自由滚动"（用户：
//       "它们不能上下滚动，我这个依然支持向下滚动"）——相机只挪视野，不改任何坐标。
//
//  许可提醒：上面三份都是 GPLv3。本文件是**按它们的逻辑改写**（不是逐字拷贝），
//  真要闭源分发时应由法务过一遍；出处与许可见本节。
// =====================================================================================

/// <summary>
/// PPT 批注的落盘：**一份演示文稿一个目录、一页一个文件**。
///
/// 目录：`%LOCALAPPDATA%\InkTeach\Ppt\{名字_路径哈希\}\{键}.inkb` ＋ `Position`。
/// 为什么不放"我的文档"（InkClass 的做法）：那是给老师看的目录，而这份数据是
/// "下次进放映自动读回来"的内部缓存；用户要"一键保存到本地"时再另开显式的导出。
/// 目录名带**路径哈希**（参考 ICC 的 `{Name}_{Count}_{Hash}`，但不带页数——
/// 页数是会变的，InkClass 的目录名带页数，插一页批注就找不到）。
/// </summary>
internal static class PptStore
{
    /// <summary>自检用：把根目录指到临时目录，**别动用户真实的 PPT 批注**（同 Recovery 的套路）。</summary>
    public static string RootOverride;

    public static string Root => RootOverride ?? Path.Combine(UserDataPaths.LocalRoot, "Ppt");

    private static readonly NoteStore Store = new(() => Root, "PPT");

    /// <summary>页文件名 = 八位页键。</summary>
    private static string NameOf(int pageKey) => pageKey.ToString("D8", CultureInfo.InvariantCulture);

    /// <summary>进入演示文稿前核对“同路径换文件”。返回 true = 旧稿页已归档，这次从空白开始。</summary>
    public static bool Prepare(string key, string sourcePath)
        => !string.IsNullOrWhiteSpace(sourcePath) && File.Exists(sourcePath)
           && Store.Prepare(key, new[] { sourcePath });

    /// <summary>这一页在盘上到底有没有文件（空页翻页据此**一次磁盘 IO 都不做**，2026-11-23）。</summary>
    public static bool HasPageFile(string key, int pageKey) => Store.Exists(key, NameOf(pageKey));

    /// <summary>自检用：真正排进写盘队列的次数（证明空页翻页没触发写/删）。</summary>
    private static int _diskOps;
    internal static int DiskOpsForTest => _diskOps;
    internal static void ResetDiskOpsForTest() => _diskOps = 0;

    private static void Write(string key, int pageKey, byte[] blob, bool wait)
    {
        try { if (Store.WriteQueued(key, NameOf(pageKey), blob, wait)) _diskOps++; }
        catch { /* 有意忽略：失败不影响主流程（ADR-005 D5） */ }
    }

    /// <summary>写一页，等它落完（翻页 / 退出放映 / 关软件：必须“当场落完才算数”）。空内容 = 删掉这一页。</summary>
    public static void SavePage(string key, int pageKey, byte[] blob)
        => Write(key, pageKey, blob is { Length: > 0 } ? blob : null, wait: true);

    /// <summary>后台写一页（周期自动保存用：慢盘 / 杀软扫描不能卡住画面）。空内容什么都不做。</summary>
    public static void SavePageDeferred(string key, int pageKey, byte[] blob)
    {
        if (blob is { Length: > 0 }) Write(key, pageKey, blob, wait: false);
    }

    /// <summary>删掉某一页的文件（那一页被清空了；没有就算）。走统一写盘队列，
    /// 不会出现“删完之后，在途的旧快照又把它写回来”。</summary>
    public static void DeletePage(string key, int pageKey) => Write(key, pageKey, null, wait: true);

    /// <summary>后台删一页（翻页时“曾经画过、后来整页清空”那条路用；空页没文件时不调）。</summary>
    public static void DeletePageDeferred(string key, int pageKey) => Write(key, pageKey, null, wait: false);

    /// <summary>把这份演示文稿的批注从盘上删掉（“墨迹清空”用；见 <see cref="NoteStore.DeleteAll"/>）。</summary>
    public static void DeleteAll(string key) => Store.DeleteAll(key);

    /// <summary>读一页。</summary>
    public static NoteRead ReadPage(string key, int pageKey, out byte[] blob)
        => Store.Read(key, NameOf(pageKey), out blob);

    /// <summary>读一页，只要字节：没有、读不出来都是 null（自检和不关心原因的地方用）。</summary>
    public static byte[] LoadPage(string key, int pageKey)
    {
        ReadPage(key, pageKey, out var blob);
        return blob;
    }

    /// <summary>这一页没读进内存（解析失败、或自动保存关着没去读）：原文件不许删、不许覆盖。</summary>
    public static void MarkUnreadable(string key, int pageKey) => Store.Protect(key, NameOf(pageKey));

    public static bool IsUnreadable(string key, int pageKey) => Store.IsProtected(key, NameOf(pageKey));

    /// <summary>这份演示文稿已经存了哪几页（文件名就是页键）。</summary>
    public static List<int> ListPageKeys(string key)
    {
        var list = new List<int>();
        try
        {
            var dir = Store.DirOf(key);
            if (!Directory.Exists(dir)) return list;
            foreach (var f in Directory.GetFiles(dir, "*.inkb"))
            {
                string name = Path.GetFileNameWithoutExtension(f);
                if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id != 0)
                    list.Add(id);
            }
        }
        catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        return list;
    }

    /// <summary>记"上次播到第几页"（下次进放映时要用；第一批先只记不跳，见 Ppt.cs 的说明）。</summary>
    public static void SavePosition(string key, int slide)
    {
        try
        {
            var dir = Store.DirOf(key);
            BackgroundSaver.WriteTextAtomic(Path.Combine(dir, "Position"),
                slide.ToString(CultureInfo.InvariantCulture));
        }
        catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
    }

    public static int LoadPosition(string key)
    {
        try
        {
            string path = Path.Combine(Store.DirOf(key), "Position");
            if (!File.Exists(path)) return 0;
            return int.TryParse(File.ReadAllText(path), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int v) ? v : 0;
        }
        catch { return 0; }
    }
}

/// <summary>引擎的 PPT 部分（见文件头：参考出处与我们的两处适配）。</summary>
public partial class InkEngine
{
    private IPptSource _pptSource;
    private PptWatcher _pptWatcher;
    private PptSnapshot _pptSeen;
    private string _pptKey = "";

    /// <summary>
    /// 这一次放映里已经**从盘上读过**的页键。懒加载用：
    /// 进放映只读当前页（2026-12-15：避免一次读几十页把进放映那一下卡住），
    /// 翻到哪页再读哪页；空页也记进来，避免每次经过都做一次 File.Exists。
    /// `ClearPptPageSlots` 会清空它。
    /// </summary>
    private readonly HashSet<int> _pptLoadedPages = new();

    /// <summary>每页记住"滚到哪"（相机偏移）。零成本——相机本来就是我们自己的一个数，
    /// 不像 InkClass 那样要"按页存偏移 + 改坐标"（那正是它注释里记着的坑）。</summary>
    private readonly Dictionary<int, float> _pageScroll = new();

    /// <summary>正在 PPT 模式（页隔离生效、界面显示页码）。</summary>
    internal bool PptMode { get; private set; }

    /// <summary>自检用：直接切放映态（不走 COM 进入/退出），只验证 UI 门控。</summary>
    internal void SetPptModeForTest(bool on)
    {
        if (on) { if (FreezeOn) ExitFreeze(); }
        PptMode = on;
        SyncModeHotkeys();
    }
    /// <summary>放映到第几页（1 起；0 = 没在放映）。</summary>
    internal int PptSlide { get; private set; }
    internal int PptTotal { get; private set; }

    /// <summary>产品启动时是否已经接过 COM 源（自检不接；产品启动 / 开机自启都接）。</summary>
    private bool _pptLinkStarted;

    /// <summary>自检/探针用：轮询线程真的跑了几次（证明"设了不是忘了"）。</summary>
    internal int PptPollCount => _pptWatcher?.PollCount ?? 0;

    /// <summary>当前页的键（0 = 桌面页）——自检直接读它断言"翻页真的换了页"。</summary>
    internal int CurrentPageKey => Doc.PageKey;

    /// <summary>
    /// 产品启动时接上 PPT 联动（**自检 / 基准模式不接**：那要碰 COM，
    /// 判据会变得不确定，而且自检机上多半没装 Office）。
    /// 没装 Office、没开 PPT 时它什么都不做（见 PptComSource 的静默约定）。
    /// </summary>
    internal void StartPptLink()
    {
        if (SelfCheckMode || _pptLinkStarted) return;
        _pptLinkStarted = true;
        AttachPptSource(new PptComSource(), watch: true);
    }

    /// <summary>
    /// 接上页码源。产品：接 COM 源 + 开轮询线程；自检：接假源、**不开线程**
    /// （`StepPpt` 直接向源要一次状态）。两条路走的是同一份状态机。
    /// </summary>
    internal void AttachPptSource(IPptSource src, bool watch)
    {
        _pptSource = src;
        if (!watch || SelfCheckMode) return;
        _pptWatcher = new PptWatcher(src, Native.GetCurrentThreadId());
        _pptWatcher.Start();
    }

    internal void StopPptWatch() => _pptWatcher?.Stop();

    // =================================================================================
    //  聚焦放大（2026-11-30 用户定：点「聚焦」→ 直接截整个屏幕 → 滚轮 / 双指缩放）
    //
    //  为什么不是"让 PPT 自己放大"：PPT 是外部程序，放大只改它自己那一层；我们的笔迹
    //  按画布坐标存，两层会错开。这里把**整屏抓成一张图**当"纸"放进内容层，相机缩放时
    //  图和笔迹一起缩放——笔迹本来就存在画布（= 幻灯片）坐标里，退出后天然对齐。
    // =================================================================================

    /// <summary>聚焦放大开着吗（冻结图 + 相机缩放）。</summary>
    internal bool FocusActive { get; private set; }
    /// <summary>
    /// 聚焦缩放菜单里的拖动平移开关。主条箭头负责结束聚焦并恢复穿透。
    /// </summary>
    internal bool FocusPanActive { get; private set; }
    /// <summary>冻结的整屏图（内容层画在笔迹下面；退出时释放）。</summary>
    private ImageData _focusImage;
    /// <summary>冻结图的画布矩形（抓屏那一刻的虚拟桌面；相机 1:1 时 = 屏幕坐标）。</summary>
    private RectF _focusCanvasRect;
    private float _focusPrevScale, _focusPrevOffX, _focusPrevOffY, _focusPrevDocZoom;
    private bool _focusPrevPassThrough;
    /// <summary>鼠标"空格 + 拖动"平移（触摸走 DocImport.Pan 的双指手势）。</summary>
    private bool _focusPanning;
    private uint _focusPanId;
    private float _focusPanX, _focusPanY;
    /// <summary>进聚焦那一刻的放映窗（`FocusViewportScreen` 读它的矩形当视口；每次进聚焦重新找）。</summary>
    private IntPtr _focusShowHwnd;

    /// <summary>内容层要画的冻结图（没开聚焦时是 null）。</summary>
    internal ImageData FocusImageData => _focusImage;
    internal RectF FocusImageCanvasRect => _focusCanvasRect;
    /// <summary>聚焦缩放的上下限：屏幕分辨率截图，再放大只会更糊。</summary>
    internal const float FocusZoomMax = 4f;

    /// <summary>「聚焦」按钮：开 / 关。只在 PPT 放映里可用（白板/文档有自己的缩放）。</summary>
    internal void ToggleFocus()
    {
        if (FocusActive) { ExitFocus("按钮"); return; }
        if (!PptMode || BoardOn || DocView.IsOpen) return;
        EnterFocus();
    }

    /// <summary>聚焦缩放菜单：开/关拖动平移。</summary>
    internal void ToggleFocusPan()
    {
        if (!FocusActive) return;
        FocusPanActive = !FocusPanActive;
        _dirty = true;
        ApplyCursor();              // 箭头顶着笔尖却拖画面最容易看错：立刻换成手型/笔
        NotifyUiStateChanged();
        SetInkStatus(FocusPanActive ? "聚焦：拖动平移（选择工具或再次切换平移结束）" : "聚焦：回到画笔");
    }

    private void EnterFocus()
    {
        if (FreezeOn) ExitFreeze();
        if (FocusActive || _drawing || ActiveStroke != null) return;
        // 截图 / 吸管 / 图库落点这些整屏模态期间不进聚焦（它们的取景/落点还在跑）。
        if (CaptureActive || ColorPickActive || LibraryPlacementMode) return;
        if (Replay.Active) return;                  // 回放是"当前这页的只读重演"，别冻在半路

        // 条上的浮层先收（它们跟着条走，聚焦时不该悬在放大画面上）。
        PptMenuOpen = false;
        PptPagePanelOpen = false;
        PptZoomMenuOpen = false;
        PptBarHover = -1;
        CancelPptPress();
        if (UiOverlayOpen) return;

        _focusPrevScale = ViewScale;
        _focusPrevOffX = ViewOffsetX;
        _focusPrevOffY = ViewOffsetY;
        _focusPrevDocZoom = DocZoom;
        _focusPrevPassThrough = PassThrough;
        _focusShowHwnd = PptLaunch.FindShowWindow(out _);

        // 抓屏这一刻相机必须是 1:1：图的画布矩形 = 屏幕矩形（否则笔迹和图像对不上）。
        ViewScale = 1f;
        ViewOffsetX = 0f;
        ViewOffsetY = 0f;
        DocZoom = 1f;
        _camAnimating = false;
        if (PassThrough) SetPassThrough(false);   // 聚焦里要能写字：退出穿透（退出聚焦时还原）

        if (!GrabFocusImage())
        {
            RestoreFocusCamera();
            if (_focusPrevPassThrough && PptMode && !PassThrough) SetPassThrough(true);
            _dirty = true;
            NotifyUiStateChanged();
            SetInkStatus("聚焦：抓屏失败，先不放大");
            Console.WriteLine("[PPT] 聚焦：抓屏失败");
            return;
        }

        FocusActive = true;
        FocusPanActive = false;
        SyncFocusHotkey(true);        // Esc 只在聚焦期间被我们接管（不然它会直接结束放映）
        Doc.InvalidateAll();
        RequestFullFrames();
        _dirty = true;
        NotifyUiStateChanged();
        SetInkStatus("聚焦放大：滚轮 / 双指缩放；空格拖动、「选择」工具拖动或双指拖动平移；Esc 退出");
        Console.WriteLine("[PPT] 聚焦放大：整屏已冻结（滚轮/双指缩放，Esc 退出）");
    }

    /// <summary>聚焦期间的临时全局键：**只挂 Esc**（退出聚焦，而不是让 PPT 结束放映）。</summary>
    private const int FocusHotkeyId = 111;

    private void SyncFocusHotkey(bool on)
    {
        if (_windows.Count == 0) return;
        IntPtr h = _windows[0].Hwnd;
        if (on)
        {
            if (!Native.RegisterHotKey(h, FocusHotkeyId, Native.MOD_NOREPEAT, 0x1B /*Esc*/))
                Console.WriteLine($"hotkey 聚焦退出键注册失败，错误 {Marshal.GetLastWin32Error()}");
        }
        else Native.UnregisterHotKey(h, FocusHotkeyId);
    }

    /// <summary>抓一张**不含我们覆盖层**的整屏图（藏窗口那条路：连接输入小窗一起藏）。</summary>
    private bool GrabFocusImage()
    {
        var vs = VirtualScreen;
        int x = (int)MathF.Round(vs.MinX), y = (int)MathF.Round(vs.MinY);
        int w = (int)MathF.Round(vs.MaxX - vs.MinX), h = (int)MathF.Round(vs.MaxY - vs.MinY);
        if (w <= 0 || h <= 0) return false;

        // 藏整层再抓：透明帧（CaptureTransparentFrame）**不藏接输入小窗**——那几块是
        // 1/255 的灰，肉眼看不见，拍进图里却是一层脏。聚焦一次只抓一次，60ms 的闪可以接受。
        byte[] px;
        using (ScreenCapture.HiddenOverlay(OverlayHandles()))
            px = ScreenCapture.Grab(x, y, w, h);
        // 藏过窗口：后缓冲里是旧画面，得整层作废；前台/键盘也要还回来（同截图那条路）。
        Doc.InvalidateAll();
        RegainKeyboardFocus();
        if (px == null) return false;

        _focusImage = ImageData.Adopt(w, h, px);
        if (_focusImage == null) return false;
        _focusCanvasRect = new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
        return true;
    }

    /// <summary>退出聚焦：相机/穿透还原、图释放、整层重画。翻页 / 退出放映 / Esc 都走它。</summary>
    internal void ExitFocus(string why, bool restorePassThrough = true)
    {
        if (!FocusActive) return;
        FocusActive = false;
        FocusPanActive = false;
        PptZoomMenuOpen = false;
        PptBarHover = -1;
        SyncFocusHotkey(false);
        _focusPanning = false;
        _focusImage?.Release();
        _focusImage = null;
        _focusCanvasRect = RectF.Empty;
        RestoreFocusCamera();
        // 进聚焦时退的穿透在这里还回去（只还原它自己，不碰用户偏好）。
        if (restorePassThrough && _focusPrevPassThrough && PptMode && !PassThrough) SetPassThrough(true);
        Doc.InvalidateAll();
        RequestFullFrames();
        _dirty = true;
        ApplyCursor();              // 手型 → 回到当前工具（笔/十字）
        NotifyUiStateChanged();
        Console.WriteLine($"[PPT] 退出聚焦（{why}）");
    }

    private void RestoreFocusCamera()
    {
        ViewScale = _focusPrevScale > 0f ? _focusPrevScale : 1f;
        ViewOffsetX = _focusPrevOffX;
        ViewOffsetY = _focusPrevOffY;
        DocZoom = _focusPrevDocZoom;
        _camAnimating = false;
    }

    /// <summary>滚轮缩放（没按 Ctrl 也是缩放——聚焦里滚轮只干这一件事）。</summary>
    internal void FocusZoomByWheel(int wheelDelta, float screenX, float screenY)
    {
        if (!FocusActive || wheelDelta == 0) return;
        float factor = MathF.Pow(1.15f, wheelDelta / 120f);
        FocusZoomAt(ViewScaleSafe * factor, screenX, screenY);
    }

    /// <summary>HandleWheel 的聚焦分支：指针压在工具条/面板上时不抢。返回 true = 已消费。</summary>
    internal bool FocusWheelFromUi(int wheelDelta, float screenX, float screenY)
    {
        if (!FocusActive || UiOverlayOpen || _textBoxEditing || wheelDelta == 0) return false;
        if (UiContains(screenX, screenY)) return false;
        FocusZoomByWheel(wheelDelta, screenX, screenY);
        return true;
    }

    /// <summary>以屏幕点 (screenX,screenY) 为锚缩放（锚点下那个画布点不动）。</summary>
    internal void FocusZoomAt(float zoom, float screenX, float screenY)
    {
        if (!FocusActive) return;
        if (float.IsNaN(zoom) || float.IsInfinity(zoom)) return;
        zoom = Math.Clamp(zoom, 1f, FocusZoomMax);
        if (MathF.Abs(zoom - ViewScaleSafe) < 0.0005f) return;

        float cx = ScreenToCanvasX(screenX);
        float cy = ScreenToCanvasY(screenY);
        ViewScale = zoom;
        ViewOffsetX = screenX - cx * zoom;
        ViewOffsetY = screenY - cy * zoom;
        FocusClampOffsets();
        _dirty = true;
    }

    // ---- PPT 无感聚焦统一缩放（阶段 3A）：与 PDF 共用同一个 [-][100%▾][+] 组 ----

    private static readonly float[] PptZoomSteps = { 1f, 1.25f, 1.5f, 2f, 3f };
    private static readonly string[] PptZoomPresets =
        { "100%（正常放映）", "125%", "150%", "200%", "300%" };

    /// <summary>统一缩放档位的下一档（纯函数，单测直接验阶梯）。</summary>
    internal static float NextPptZoomStep(float current, int dir)
    {
        if (dir > 0)
        {
            foreach (float z in PptZoomSteps)
                if (z > current + 0.0005f) return z;
            return PptZoomSteps[^1];
        }
        for (int i = PptZoomSteps.Length - 1; i >= 0; i--)
            if (PptZoomSteps[i] < current - 0.0005f) return PptZoomSteps[i];
        return PptZoomSteps[0];
    }

    /// <summary>目标缩放 ≤100%（含 1.005 容差）= 正常放映态，应退出聚焦归位。</summary>
    internal static bool PptZoomTargetIsReset(float targetZoom) => targetZoom <= 1.005f;

    /// <summary>PPT 聚焦统一缩放入口：≤100% 退出聚焦归位；>100% 静默进入聚焦并以放映视口中心缩放。</summary>
    internal void SetPptZoomFromUi(float targetZoom)
    {
        targetZoom = Math.Clamp(targetZoom, 1f, 3f);
        if (PptZoomTargetIsReset(targetZoom))
        {
            if (FocusActive) ExitFocus("缩放归位");
            return;
        }
        if (!PptZoomMode) return;
        if (!FocusActive)
        {
            EnterFocus();
            if (!FocusActive) return;
        }
        var view = FocusViewportScreen();
        float cx = (view.MinX + view.MaxX) * 0.5f;
        float cy = (view.MinY + view.MaxY) * 0.5f;
        FocusZoomAt(targetZoom, cx, cy);
        NotifyUiStateChanged();
    }

    /// <summary>当前缩放格读数（PPT 聚焦态显示 ViewScale，正常放映 = 100%；PDF 显示 DocZoom）。</summary>
    internal float BarZoomValue => PptZoomMode ? (FocusActive ? ViewScaleSafe : 1f) : DocZoom;
    internal string BarZoomPercentText => $"{MathF.Round(BarZoomValue * 100f):F0}%";
    internal bool BarZoomInEnabled => PptZoomMode ? BarZoomValue < 3f - 0.0005f : DocZoomInEnabled;
    internal bool BarZoomOutEnabled => PptZoomMode
        ? (FocusActive && BarZoomValue > 1f + 0.0005f)
        : DocZoomOutEnabled;
    // 白板缩放档位浮层与 PDF 共用同一套 7 档（50~300%，不含「适合整页」）。
    internal int BarZoomPresetCount => PptZoomMode
        ? PptZoomPresets.Length + (FocusActive ? 1 : 0)
        : BoardOn ? DocZoomSteps.Length : DocZoomPresets.Length;

    internal string BarZoomPresetText(int i)
    {
        if (PptZoomMode)
        {
            if (IsFocusPanMenuItem(i)) return "拖动平移";
            return i >= 0 && i < PptZoomPresets.Length ? PptZoomPresets[i] : "";
        }
        if (BoardOn)
            return i >= 0 && i < DocZoomSteps.Length
                ? $"{MathF.Round(DocZoomSteps[i] * 100f):F0}%" : "";
        return DocZoomPresetText(i);
    }

    internal bool BarZoomPresetChecked(int i)
    {
        if (PptZoomMode)
        {
            if (IsFocusPanMenuItem(i)) return FocusPanActive;
            if (i < 0 || i >= PptZoomSteps.Length) return false;
            return MathF.Abs(BarZoomValue - PptZoomSteps[i]) < 0.006f;
        }
        if (BoardOn)
        {
            if (i < 0 || i >= DocZoomSteps.Length) return false;
            return MathF.Abs(BarZoomValue - DocZoomSteps[i]) < 0.006f;
        }
        return DocZoomPresetChecked(i);
    }

    internal void RunBarZoomPreset(int i)
    {
        if (PptZoomMode)
        {
            if (IsFocusPanMenuItem(i))
            {
                ToggleFocusPan();
                return;
            }
            if (i < 0 || i >= PptZoomSteps.Length) return;
            SetPptZoomFromUi(PptZoomSteps[i]);
            return;
        }
        if (BoardOn)
        {
            if (i < 0 || i >= DocZoomSteps.Length) return;
            SetDocZoomFromUi(DocZoomSteps[i]);
            return;
        }
        RunDocZoomPreset(i);
    }

    private bool IsFocusPanMenuItem(int i) => FocusActive && i == PptZoomPresets.Length;

    internal void BarZoomIn()
    {
        if (PptZoomMode)
        {
            float next = NextPptZoomStep(BarZoomValue, +1);
            if (next > BarZoomValue + 0.0005f) SetPptZoomFromUi(next);
            return;
        }
        if (DocZoomInEnabled) DocZoomIn();
    }

    internal void BarZoomOut()
    {
        if (PptZoomMode)
        {
            if (!FocusActive || BarZoomValue <= 1f + 0.0005f) return;
            float next = NextPptZoomStep(BarZoomValue, -1);
            SetPptZoomFromUi(next);
            return;
        }
        if (DocZoomOutEnabled) DocZoomOut();
    }

    /// <summary>双指拖动平移（触摸手势分支调它；增量是屏幕像素）。</summary>
    internal void FocusPanBy(float dx, float dy)
    {
        if (!FocusActive) return;
        if (MathF.Abs(dx) < 0.01f && MathF.Abs(dy) < 0.01f) return;
        ViewOffsetX += dx;
        ViewOffsetY += dy;
        FocusClampOffsets();
        _dirty = true;
    }

    /// <summary>
    /// 聚焦放大里的双指判据（<c>DocTouchGestureMove</c> 的聚焦分支）：**触摸屏上不走
    /// "先观察再锁"那一套**（2026-11-30 用户反馈：触摸屏上两指捏合没放大，只有选中对象
    /// 再捏才有反应）。放宽成：两指**距离一变**就是捏合、中点一动就是平移；永远不落到翻页。
    /// 返回：0 = 还没定（继续观察）；1 = 已锁捏合；2 = 这一拍已经在平移。
    /// （放在聚焦这一段，是因为 `Doc/DocImport.Pan.cs` 贴着 800 行上限。）
    /// </summary>
    private int FocusTouchGesture(float d1, float midX, float midY)
    {
        float change = _docTouch.PinchDist0 > 1f ? MathF.Abs(d1 - _docTouch.PinchDist0) : 0f;
        float mdx = midX - _docTouch.StartMidScreen.X, mdy = midY - _docTouch.StartMidScreen.Y;
        float midMove = MathF.Sqrt(mdx * mdx + mdy * mdy);
        float lockPx = 6f * DpiScale;
        if (change > lockPx && change >= midMove)
        {
            _docTouch.Pinch = true;
            _docTouch.PinchDist0 = MathF.Max(1f, d1);
            _docTouch.PinchZoom0 = ViewScale;
            Console.WriteLine($"触摸：聚焦 → 双指捏合（{d1:F0}px 起）");
            return 1;
        }
        if (midMove > lockPx)
        {
            _docTouch.Pan = true;
            DocPanByTouch(mdx, mdy);
            return 2;
        }
        return 0;
    }

    internal void BeginFocusPan(float sx, float sy, uint id)
    {
        if (!FocusActive) return;
        _focusPanning = true;
        _focusPanId = id;
        _focusPanX = sx;
        _focusPanY = sy;
    }

    /// <summary>触摸手势接管（两指捏合 / 平移 / 擦除）：单指平移立刻作废，把移动让给手势层。
    /// 不做的话 `OnPointerMove` 最前面的 FocusPanMove 会先把这一拍吃掉（2026-12-02 用户报：
    /// 聚焦里开了选择只能拖、捏合不放大）。</summary>
    internal void CancelFocusPan() => _focusPanning = false;

    internal bool FocusPanMove(float sx, float sy, uint id)
    {
        if (!_focusPanning || id != _focusPanId) return false;
        if (_touchMode != TouchMode.None) return false;   // 手势已经接管：这一串移动不归平移
        FocusPanBy(sx - _focusPanX, sy - _focusPanY);
        _focusPanX = sx;
        _focusPanY = sy;
        return true;
    }

    internal bool FocusPanUp(uint id)
    {
        if (!_focusPanning || id != _focusPanId) return false;
        _focusPanning = false;
        return true;
    }

    /// <summary>把相机偏移夹在冻结图里：图比视口小 → 居中；比视口大 → 不许拖出图边。</summary>
    private void FocusClampOffsets()
    {
        var img = _focusCanvasRect;
        if (img.IsEmpty) { ViewOffsetX = 0f; ViewOffsetY = 0f; return; }
        var view = FocusViewportScreen();
        float z = ViewScaleSafe;
        ViewOffsetX = ClampFocusAxis(ViewOffsetX, img.MinX, img.MaxX - img.MinX,
                                     view.MinX, view.MaxX, z);
        ViewOffsetY = ClampFocusAxis(ViewOffsetY, img.MinY, img.MaxY - img.MinY,
                                     view.MinY, view.MaxY, z);
    }

    /// <summary>
    /// 单轴夹取（纯函数，`--unittest` 直接测）：
    /// `screen = canvas × scale + offset`。图比视口小 → 居中；比视口大 → 两边贴齐夹住。
    /// </summary>
    internal static float ClampFocusAxis(float offset, float imgMin, float imgSize,
                                         float viewMin, float viewMax, float scale)
    {
        float viewSize = viewMax - viewMin;
        if (scale <= 0f || imgSize <= 0f || viewSize <= 0f) return offset;
        if (imgSize * scale <= viewSize)
            return (viewMin + viewMax) * 0.5f - (imgMin + imgSize * 0.5f) * scale;
        float lo = viewMax - (imgMin + imgSize) * scale;    // 右/下边贴齐
        float hi = viewMin - imgMin * scale;                // 左/上边贴齐
        return Math.Clamp(offset, lo, hi);
    }

    /// <summary>聚焦缩放/居中的视口：放映窗那一块屏（读不到就用整个虚拟桌面）。</summary>
    private RectF FocusViewportScreen()
    {
        if (_focusShowHwnd != IntPtr.Zero && Native.IsWindow(_focusShowHwnd)
            && Native.GetWindowRect(_focusShowHwnd, out var r) && r.Width > 0 && r.Height > 0)
            return new RectF { MinX = r.Left, MinY = r.Top, MaxX = r.Right, MaxY = r.Bottom };
        var vs = VirtualScreen;
        return new RectF { MinX = vs.MinX, MinY = vs.MinY, MaxX = vs.MaxX, MaxY = vs.MaxY };
    }

    // =================================================================================
    //  PPT 直映（2026-10-09）：「打开文档…」里选了 PPT → 借一次前台 → 让系统里现成的
    //  Office/WPS 直接进放映 → 还回去。放映起来之后由上面那套现成的 Watcher 接管。
    // =================================================================================

    /// <summary>
    /// 借前台（和弹对话框同一套手法，见 Engine.BorrowFocusForDialog）→
    /// <see cref="PptLaunch.Run"/> 按默认关联把放映放起来 → 还回去；再开 8 秒
    /// "上线保障"（放映窗若没盖到最前，提到最前，见 <see cref="PptFrontGuardTick"/>）。
    ///
    /// 成功/兜底的话都由状态栏说清（<see cref="PptLaunch.Run"/> 的返回值）；
    /// 返回 null 让 UI 原样收下——**不要再被当成"打开失败"套一层前缀**。
    /// </summary>
    internal string LaunchPptShow(string file)
    {
        if (FreezeOn) ExitFreeze();
        // 进入放映自动解锁已由调用方 / EnterPptMode 兜住；这里保持原提示流程
        string msg;
        BorrowFocusForDialog();
        try { msg = PptLaunch.Run(file); }
        finally { ReturnFocusAfterDialog(); }
        SetInkStatus(msg);
        StartPptFrontGuard();
        Console.WriteLine($"[PPT直映] {msg}");
        return null;
    }

    // ---- "上线保障"：启动放映后的 8 秒里，放映窗起来了却没在前台 → 提一把 ----
    //
    // 为什么需要：系统的"前台规则"只对前台进程启动的窗口放行自动上前；从 COM 叫起的
    // 进程外放映（WPS）不保证吃到这条规则（后台脚本启动实测会被防抢焦拦下，见计划
    // 文档 §十二）。提法 = `PptLaunch.TrySetForeground`（自己用 AttachThreadInput 拿资格；
    // 不借前台——借前台要摘掉覆盖层的置顶再装回去，每提一次闪一下）；
    // 最多提 3 次，提不上就放弃——老师点一下任务栏也能看，别抢交互。
    private double _pptFrontGuardUntilMs;
    private double _pptFrontGuardNextMs;
    private int _pptFrontGuardPulls;

    // "读数断了"的自愈宽限（2026-10-09）：WPS 无窗放映在前台被抢一次后，老连接会
    // 有一段读空期（放映还在放）。一断就收 = 老师看着条突然没了；这里给 10 秒：
    // 期间 PptComSource.TryHealConnection 一直重试，恢复 = 什么都没发生；
    // 放映窗真没了（按了 Esc）= 0.4 秒内正常收场；10 秒过了读数还没回来但放映窗
    // 还在 = 继续等（2026-12-08：到点就收的话工具栏会整个消失、再也回不来）。
    private double _pptExitGraceUntilMs;
    private double _pptExitGraceNextCheckMs;

    private void StartPptFrontGuard()
    {
        _pptFrontGuardUntilMs = NowMs + 8000;
        _pptFrontGuardNextMs = NowMs;      // 立刻试一次：翻页笔可能下一秒就按（晚 600ms 就够丢一页）
        _pptFrontGuardPulls = 0;
    }

    private void PptFrontGuardTick()
    {
        if (_pptFrontGuardUntilMs == 0) return;
        double now = NowMs;
        if (now > _pptFrontGuardUntilMs || _pptFrontGuardPulls >= 3) { _pptFrontGuardUntilMs = 0; return; }
        if (now < _pptFrontGuardNextMs) return;
        _pptFrontGuardNextMs = now + 500;

        var show = PptLaunch.FindShowWindow(out uint showPid);
        if (show == IntPtr.Zero) return;                       // 放映窗还没起，继续等
        var fg = Native.GetForegroundWindow();
        Native.GetWindowThreadProcessId(fg, out uint foregroundPid);
        if (foregroundPid != 0 && foregroundPid == showPid) { _pptFrontGuardUntilMs = 0; return; }
        _pptFrontGuardPulls++;
        // **不借前台**（2026-12-02 个人版用户报"进放映后界面闪三下"）：借前台会摘掉覆盖层的
        // WS_EX_TOPMOST，回来时再装回去——每提一次就闪一下。TrySetForeground 自己用
        // AttachThreadInput，不碰我们的窗口样式，不会闪。
        PptLaunch.TrySetForeground(show);
    }

    /// <summary>工具栏收手时，若批注层仍握着前台，把翻页笔的键盘入口还给放映窗。</summary>
    private void RestorePptForegroundAfterUiInput()
    {
        if (SelfCheckMode || !PptMode || BoardOn || UiOverlayOpen || PptKeyboardEditing
            || CaptureActive || ColorPickActive || LibraryPlacementMode || UiCapturing || _drawing || _touch.Any)
            return;

        var foreground = Native.GetForegroundWindow();
        // 老师已经切到别的应用时不抢前台；只恢复工具栏自己占住或系统暂时丢掉的焦点。
        if (foreground != IntPtr.Zero && !IsOwnWindow(foreground))
        {
            Native.GetWindowThreadProcessId(foreground, out uint foregroundPid);
            if (foregroundPid != (uint)Environment.ProcessId) return;
        }
        var show = PptLaunch.FindShowWindow(out uint pid);
        if (show != IntPtr.Zero && show != foreground && PptLaunch.IsPptShowProcess(pid))
            PptLaunch.TrySetForeground(show);
    }

    /// <summary>
    /// 自愈宽限的每帧结算（见 `_pptExitGraceUntilMs` 的注释）：
    /// 读数恢复 → 取消（什么都没发生）；放映窗没了 → 立即正常收场；
    /// 窗还在 → 一直等，不收工具栏。窗口扫描 400ms 才做一次。
    /// </summary>
    private void PptExitGraceTick()
    {
        var s = _pptWatcher != null ? _pptWatcher.Snapshot() : _pptSource?.Poll() ?? default;
        if (s.Usable)
        {
            _pptExitGraceUntilMs = 0;
            Console.WriteLine("[PPT] 读数恢复（自愈成功），继续放映");
            return;
        }

        if (NowMs >= _pptExitGraceNextCheckMs)
        {
            _pptExitGraceNextCheckMs = NowMs + 400;
            if (PptLaunch.FindShowWindow(out _) == IntPtr.Zero)
            {
                _pptExitGraceUntilMs = 0;
                if (PptMode) ExitPptMode();      // 放映窗都没了：真结束
                return;
            }
        }

        if (NowMs >= _pptExitGraceUntilMs)
        {
            // **放映窗还在就绝不收**（个人维护版 2026-12-08 用户报：托盘打开设置再关掉，
            // 工具栏整个消失、只能重启）。WPS 在前台被抢/被打断时会有一段 `Showing=false`
            // 的读空期；以前 10 秒到点就 ExitPptMode，工具栏跟着藏起来，而 WPS 之后
            // 又不再报 Showing，就再也回不来了。只有放映窗**真的消失**才收场
            //（上面 400ms 的窗口扫描会立刻处理）。
            if (PptLaunch.FindShowWindow(out _) != IntPtr.Zero)
            {
                _pptExitGraceUntilMs = NowMs + 5000;   // 继续等，下次再判
                Console.WriteLine("[PPT] 读数没恢复但放映窗还在：保持工具栏，等窗口消失");
                return;
            }
            _pptExitGraceUntilMs = 0;
            if (PptMode) ExitPptMode();          // 放映窗真没了
        }
    }

    /// <summary>
    /// 状态机走一步。主循环每帧调一次（没变化时只读一个 bool，**不碰 COM**）。
    /// 自检也调它——"测量用的循环和真正的循环必须同源"（这个项目栽过）。
    /// </summary>
    internal void StepPpt()
    {
        if (_pptFrontGuardUntilMs != 0) PptFrontGuardTick();
        if (_pptExitGraceUntilMs != 0) PptExitGraceTick();
        if (_pptSource == null) return;
        if (_pptWatcher != null && !_pptWatcher.TakeDirty()) return;

        var s = _pptWatcher != null ? _pptWatcher.Snapshot() : _pptSource.Poll();
        if (s.SameAs(_pptSeen)) return;
        bool tellUnknown = s.UnknownForLong && !_pptSeen.UnknownForLong;
        _pptSeen = s;
        ApplyPptState(s);
        if (tellUnknown && PptPageUnknown) ShowToast(PageUnknownText, 6000);
    }

    /// <summary>放映窗认出来了、页码却读不到（见 <see cref="PptBlindDeck"/>）：条照用，页码画"–"。</summary>
    internal bool PptPageUnknown => PptMode && PptBlindDeck.IsBlindKey(_pptKey);

    /// <summary>这份演示文稿的批注能不能落盘：没有真实身份的临时课件一律不写、不读、不删。</summary>
    private bool PptKeyOnDisk => _pptKey.Length > 0 && !PptBlindDeck.IsBlindKey(_pptKey);

    private const string PageUnknownText = "读不到这份课件的页码：可以翻页和批注，但这次的批注不会自动保存";

    /// <summary>读到真实页码后，把"页码未知"那几秒写在当前页上的字带过来（那一页原有的批注保留）。</summary>
    private void CarryBlindInk(byte[] ink, int key)
    {
        if (ink == null) return;
        try
        {
            var add = InkSerializer.LoadStrokes(ink, out int maxId);
            var all = new List<Stroke>(Doc.StrokesOf(key) ?? new List<Stroke>());
            if (all.Count > 0) foreach (var s in add) s.Id = 0;      // 重新编号，别和原有的撞上
            all.AddRange(add);
            Doc.LoadPageContent(key, all, maxId);
        }
        catch (Exception ex) { Console.WriteLine("[PPT] 临时课件上的批注没带过来：" + ex.Message); }
    }

    /// <summary>
    /// 页的键：优先 **SlideID**（插页/删页不串，Ultra 的做法）；读不到（0）时用
    /// **负页码**兜底——参考 Ultra 的 `GetStrokeCacheKey`，负号是为了不和真实
    /// SlideID（正整数）撞车。
    /// </summary>
    private static int PageKeyOf(in PptSnapshot s)
        => s.SlideId > 0 ? s.SlideId : PptSlideZipMap.ResolveSlideKey(s.FullName, s.Slide);

    /// <summary>
    /// 放映中换了一份演示文稿：旧 Key 落盘 → 清旧 PPT 页槽 → 新 Key 读回 → 切当前页。
    ///
    /// **PDF 开着也必须先存旧稿、清旧 PPT 页槽**：`SaveAllPptPages` 和
    /// `ClearPptPageSlots` 都已经按 <see cref="InkDocument.IsPptPageKey"/> 过滤，
    /// 不会碰文档页槽。以前这里有个 `!DocView.IsOpen` 条件，恰好把
    /// “PDF + PPT 同时用”这个最常见场景放过去了，上一篇的笔记就留在
    /// 同 SlideID 的页槽里被下一篇继承。
    /// </summary>
    private void SwitchPptDocument(in PptSnapshot s)
    {
        ExitFocus("换演示文稿");
        if (_textBoxEditing) EndTextBoxEditFromUi(true);
        if (!BoardOn) FinishGestureBeforePageSwitch();   // 正写到一半的那笔归旧稿，别丢也别带到新稿
        byte[] blindInk = null;
        if (!string.IsNullOrEmpty(s.BlindKey) && string.Equals(s.BlindKey, _pptKey, StringComparison.Ordinal))
        {
            // 同一场放映，只是刚读到真实页码：先前写的字属于屏幕上这一页。
            var ink = Doc.StrokesOf(BoardOn ? _boardReturnKey : Doc.PageKey);
            if (ink?.Count > 0) blindInk = InkSerializer.SaveStrokes(ink);
        }
        SaveAllPptPages();              // 只写旧稿自己的 PPT 页；PDF/白板/展台不归它
        _pptKey = s.Key ?? "";
        _pptState.FullName = s.FullName ?? "";
        _pptState.SlideMap.Clear();
        _pptState.IndexedKey = "";
        _pptState.IndexedPath = "";
        _pptState.IndexedHasInk = false;
        PptSlide = s.Slide;
        PptTotal = s.Total;
        RecordPptSlideMap(s);
        bool identityChanged = PptKeyOnDisk && PptStore.Prepare(_pptKey, s.FullName);
        CheckPptLineageOnEntry(s);
        PreparePptPagesForEntry(PageKeyOf(s));   // 只读当前页；其它页翻到再读
        CarryBlindInk(blindInk, PageKeyOf(s));
        if (identityChanged) ShowToast("检测到同路径演示文稿已更换：旧稿笔记已归档，不自动加载", 5000);
        if (BoardOn) _boardReturnKey = PageKeyOf(s);
        else GotoPage(PageKeyOf(s));
        NotifyUiStateChanged();
        _dirty = true;
        Console.WriteLine($"[PPT] 换演示文稿：{_pptKey}，第 {s.Slide}/{s.Total} 页");
    }

    /// <summary>
    /// 清掉 PPT 页槽（0 号桌面页 / 白板槽 / 展台槽 / 文档页槽都不动）。
    /// 每个页槽自己的撤销栈随页内容一起清空（官方的撤销栈是按页存的，见 `Doc.SwitchPage`）。
    /// </summary>
    private void ClearPptPageSlots()
    {
        // 当前就停在某个 PPT 页上：选区里挂着的是这些页里的对象，页要整页换掉，先收选区。
        if (InkDocument.IsPptPageKey(Doc.PageKey)) ClearSelectionForNewContext();
        // **整页删掉**而不是装成空页：懒加载后没读过的页不在内存里，
        // 如果只清空槽，它们仍会被 `SaveAllPptPages` 当"已加载的空页"写盘/删除。
        foreach (int key in Doc.PageKeys())
        {
            if (!InkDocument.IsPptPageKey(key)) continue;
            Doc.DropPage(key);
        }
        _pptLoadedPages.Clear();
        Doc.InvalidateAll();
        _dirty = true;
    }

    private void ApplyPptState(in PptSnapshot s)
    {
        if (s.Usable)
        {
            _pptExitGraceUntilMs = 0;        // 读到了就不用再等（换了一家放映也算）
            if (!PptMode)
            {
                EnterPptMode(s);
                return;
            }

            // **换了一份演示文稿**（COM 的 Key 变了）：不能只按 SlideId 当翻页。
            // 页槽键只有 SlideId，两篇 PPT 的第 1 页很容易同键（WPS 读不到 SlideId
            // 时更是恒为 -页码）；旧键不清就会把上一篇的笔记读到这一篇里。
            if (_pptKey.Length > 0 && !string.IsNullOrEmpty(s.Key)
                && !string.Equals(s.Key, _pptKey, StringComparison.Ordinal))
            {
                SwitchPptDocument(s);
                return;
            }

            int want = PageKeyOf(s);
            RecordPptSlideMap(s);
            if (!string.IsNullOrEmpty(s.FullName)) _pptState.FullName = s.FullName;

            // 白板是独立纸：PPT 遥控器翻页只更新背景页码，不切 `Doc`、不关白板、
            // 不把白板笔迹误存成 PPT 页；关白板时再按当前 PPT 键回去。
            if (BoardOn)
            {
                _boardReturnKey = want;
                PptSlide = s.Slide;
                PptTotal = s.Total;
                NotifyUiStateChanged();
                Console.WriteLine($"[PPT] 背景翻到第 {s.Slide}/{s.Total} 页（白板保持）");
                return;
            }

            if (want == Doc.PageKey)
            {
                // 同一页，只是页码数字变了（理论上不该有，兜一下）：只更新界面数字。
                if (PptSlide != s.Slide || PptTotal != s.Total)
                {
                    PptSlide = s.Slide;
                    PptTotal = s.Total;
                    NotifyUiStateChanged();
                }
                return;
            }

            // 翻页：**离开的页先落盘**（参考 ICC "退出时统一存"，这里多一道保险：
            // 一节课中途崩了，前面的页不会丢）。2026-11-23 起改**后台写**：
            // 翻页那一瞬间不能让磁盘/杀软扫描卡住画面（退出放映仍走同步，见 ExitPptMode）。
            // 聚焦放大里翻页：先退出聚焦（冻结图是上一页，留着只会"翻不动"）。
            ExitFocus("外部翻页");
            if (PolylineActive) PolylineFinish();
            FinishGestureBeforePageSwitch();
            SaveCurrentPptPage(deferred: true);
            PptSlide = s.Slide;
            PptTotal = s.Total;
            GotoPage(want);
            NotifyUiStateChanged();
            Console.WriteLine($"[PPT] 第 {s.Slide}/{s.Total} 页（键 {want}）");
        }
        else if (PptMode)
        {
            // **确定读到"不在放映"就立即收**（2026-12-11 用户实测：关掉放映后
            // WPS 编辑窗还在，`SlideShowWindows` 里留着旧窗口，条一直不退）。
            // 只有"COM 读空、但放映窗还在屏幕上"才给自愈宽限（WPS 断线那毛病）。
            if (s.ShowStateKnown || PptLaunch.FindShowWindow(out _) == IntPtr.Zero)
            {
                ExitPptMode();
                return;
            }
            if (_pptExitGraceUntilMs == 0)
            {
                _pptExitGraceUntilMs = NowMs + 10000;
                _pptExitGraceNextCheckMs = NowMs + 400;
                Console.WriteLine("[PPT] 读数断了：给 10 秒自愈宽限（放映窗还在就继续等）");
            }
        }
    }

    /// <summary>
    /// 进放映：读回这份演示文稿的各页 → 切到当前页。
    /// 老师进放映前的桌面批注**留在 0 号页里**（页槽天然就是备份，见文件头 ①）。
    /// </summary>
    private void EnterPptMode(in PptSnapshot s)
    {
        if (FreezeOn) ExitFreeze();        // 进入放映自动解锁笔迹
        Replay.Stop("进放映");
        PptMode = true;
        // 从桌面批注进入放映时，上一模式可能摘掉了 NOACTIVATE；第一下拖主条前就归还样式。
        if (!BoardOn) SetKeyboardMode(KeyboardMode);
        BarTempShown = false;
        PptZoomMenuOpen = false;        // 文档模式的缩放浮层不许跨模式残留（PPT 条没有缩放组）
        SyncModeHotkeys();              // 放映临时全局键：挂上（穿透开着则不挂，见 Engine.PptHotkeys）
        _pptKey = s.Key ?? "";
        _pptState.FullName = s.FullName ?? "";
        _pptState.SlideMap.Clear();
        _pptState.IndexedKey = "";
        _pptState.IndexedPath = "";
        _pptState.IndexedHasInk = false;
        PptSlide = s.Slide;
        PptTotal = s.Total;
        RecordPptSlideMap(s);

        // 开关：每次进放映读一次——自动保存(pptAutoSave)与自动恢复(restoreInk)职责独立。
        NotesAutoSaveOn = GetUiPref(NotesAutoSavePref) != "0";
        PptClearConfirm = false;
        bool identityChanged = PptKeyOnDisk && PptStore.Prepare(_pptKey, s.FullName);
        CheckPptLineageOnEntry(s);
        PreparePptPagesForEntry(PageKeyOf(s));   // 只读当前页（懒加载，见方法注释）
        if (identityChanged) ShowToast("检测到同路径演示文稿已更换：旧稿笔记已归档，不自动加载", 5000);
        // 位置：进放映时读一次（老师上次拖到哪儿，这次还在那儿——用户 2026-09-26 要的）。
        // 放大条也要读：以前只有开文档才读，单纯放 PPT 的老师每次重启它都回默认处。
        LoadBarPositions();
        // 引导：**每次进放映都提示一遍**（约 1.5 秒）——用户 2026-09-27 定、
        // 2026-11-15 改成"点页码跳页，点 ☰ 开菜单"（两颗键各管什么一次说清）。
        //
        // 保留"每次都提示"的理由：两个入口都不是"一眼就知道"的，老师未必会去点
        // 那个数字或那颗三横线；一行 1.5 秒的小字最省事，也不会挡着讲课（用户要的是"一两秒钟"）。
        _pptHintUntilMs = NowMs + PptHintMs;
        if (BoardOn)
        {
            // 白板先开着、后来才进放映：PPT 只作为背景，不切走白板槽。
            _boardReturnKey = PageKeyOf(s);
        }
        else
        {
            GotoPage(PageKeyOf(s));
        }
        NotifyUiStateChanged();
        // 放映轮询认出第一页可能晚于第一次工具栏操作，进入模式时再补一次收尾。
        RestorePptForegroundAfterUiInput();
        Console.WriteLine($"[PPT] 进入放映：{_pptKey}，第 {s.Slide}/{s.Total} 页");
    }

    /// <summary>
    /// 退放映：逐页写盘（含 Position）→ 切回**进入放映前所在的那张纸**。
    ///
    /// “那张纸”不永远是桌面页：PDF 开着进放映时，必须回文档页槽。
    /// 固定 `GotoPage(0)` 会让 `DocStoreKey` 还指着 PDF、当前页却是 0，
    /// 之后任何文档保存 / 清空都会把桌面内容写进 PDF。
    /// </summary>
    private void ExitPptMode()
    {
        PptMode = false;
        ExitFocus("退出放映");
        SyncModeHotkeys();              // 放映临时全局键：注销（平时一个键都不多占）
        // **把键盘/前台要回来**：放映时前台是 WPS，退出后如果不管，我们的窗口还是非前台，
        // 应用内快捷键（Ctrl+P 等）就一直是死的（用户 2026-09-30 实测："退出放映后 Ctrl+P
        // 也没用了"）。`SetKeyboardMode` 里那句 SetForegroundWindow 正是干这个的，
        // 顺手把窗口样式也重新落一遍（两种状态都是幂等的）。
        if (_windows.Count > 0) SetKeyboardMode(KeyboardMode);

        // 条的状态跟着收场：菜单/页号面板还开着、或者正被拿在手里的话，退出放映后
        // 它们就成了"看不见却还在吃输入"的孤儿（和界面"收起不清临时状态"是同一个坑）。
        PptMenuOpen = false;
        PptHistoryOpen = false;
        PptPagePanelOpen = false;
        PptZoomMenuOpen = false;
        PptClearConfirm = false;
        _pptHintUntilMs = 0;
        PptBarHover = -1;
        CancelPptPress();

        SaveAllPptPages();
        PptSlide = 0;
        PptTotal = 0;

        // “进入放映前的那张纸”：PDF 还开着就回它的页槽；否则才回桌面。
        int backKey = DocView.IsOpen && DocStoreKey.Length > 0
                    ? DocStore.SlotOf(DocStoreKey)
                    : 0;
        if (BoardOn)
        {
            // 白板不跟着 PPT 退场；只把“关白板后回到哪里”改回它该回的纸。
            _boardReturnKey = backKey;
            _dirty = true;
        }
        else
        {
            GotoPage(backKey);
            // **回到桌面才交还鼠标**（2026-11-23）：放映期间我们盖在 WPS 上，
            // 收场后如果还留着"穿透关"的全屏透明窗，下层程序谁也点不到。
            // 回到 PDF 时不要顺手进穿透——文档模式本身要能点能写。
            if (backKey == 0 && !PassThrough) SetPassThrough(true);
        }
        NotifyUiStateChanged();
        // 退出 PPT 放映 = 退出重模式：1.5s 后延迟归还内存。
        RequestPostModeMemoryReclaim("退PPT");
        Console.WriteLine(BoardOn
            ? $"[PPT] 退出放映；白板保持不动，关白板后回 {(backKey == 0 ? "桌面" : "文档")}"
            : backKey != 0
                ? "[PPT] 退出放映，已回到原文档"
                : "[PPT] 退出放映，已回到桌面批注");
    }

    /// <summary>
    /// 切到某一页：**只动相机与脏区**。
    /// 页的内容由 `Doc` 的页槽管（切页 O(1)）；相机是"每页一个数"，
    /// 翻回某页时老师还停在原来滚到的位置（参考 ICC/InkClass"记住每页滚动位置"的语义）。
    /// </summary>
    private bool GotoPage(int key)
    {
        if (FreezeOn) ExitFreeze();
        // 聚焦放大里换页：先把相机还回去（否则放大用的 offset 会被存成这一页的滚动位置）。
        ExitFocus("换页");
        // 文本编辑中换页（遥控器 / 放映翻页 / 页号面板）：先提交文本框，
        // 否则编辑宿主会挂在上一页的框上，下一页继续输入就写错对象。
        if (_textBoxEditing) EndTextBoxEditFromUi(true);
        // 折线画到一半换页：草稿先收成开放折线，落在换页前的那一页（已落的点不能丢）。
        if (PolylineActive) PolylineFinish();
        // 任何换页（翻页键 / 点箭头 / 页号面板 / 进退出放映）都先让回放退场：
        // 回放是"当前这一页的只读重演"，页一换它就失去意义（用户 2026-10-01 拍板）。
        Replay.Stop("翻页");
        int from = Doc.PageKey;
        if (key != from) SaveDocIfOnOwnPage();   // 离开 PDF 页槽前先保存这份文档
        if (PptMode && InkDocument.IsPptPageKey(key)) LoadPptPage(key);   // 懒加载：翻到哪页读哪页
        if (!Doc.SwitchPage(key)) return false;
        if (BoardOn) BoardOn = false;   // 切去非白板页：白板自动让位（白板槽内容原样留着）

        _pageScroll[from] = ViewOffsetY;
        ViewOffsetY = _pageScroll.TryGetValue(key, out var v) ? v : 0f;
        ClampViewOffset();
        _camAnimating = false;

        Doc.InvalidateAll();       // 内容全换：分块缓存必须整层作废（否则旧页像素会留在新页上）
        _dirty = true;
        return true;
    }

    // ---- 存取（参考 ICC：进入读回、退出写盘；我们多一条"翻页就先存上一页"）--------

    /// <summary>
    /// 进放映 / 换稿时**只读当前页**，其它页翻到再读（2026-12-15 懒加载）。
    ///
    /// 为什么改：旧版 `LoadPptPages` 会枚举并读完这份演示文稿的**所有**页文件，
    /// 几十页有批注的课件在进放映那一瞬间同步读几十个文件——正好撞上工具栏从
    /// 托盘隐藏态恢复，用户看到的就是"进放映卡一下、工具栏上下跳"。
    /// </summary>
    private void PreparePptPagesForEntry(int currentKey)
    {
        ClearPptPageSlots();
        var policy = PptSessionStore.ResolveEntryPolicy(NotesAutoSaveOn, RestoreInkOnStartup);
        _pptState.AutoRestoreThisSession = policy.ShouldAutoRestore;
        _pptState.SessionId = null;
        if (PptKeyOnDisk)
        {
            foreach (var kv in PptSessionStore.LoadSlideMap(_pptKey))
                _pptState.SlideMap.TryAdd(kv.Key, kv.Value);
        }
        if (policy.ShouldArchiveAndClearRoot && PptKeyOnDisk)
        {
            // 关闭自动恢复但开启自动保存：把之前的活动墨迹归档为独立历史场次后再开空白页，
            // 既不自动铺回旧墨迹，也不覆盖丢失历史板书。
            PptSessionStore.ArchiveActiveRootIfNeeded(_pptKey, _pptState.SlideMap, clearRoot: true);
        }
        if (!_pptState.AutoRestoreThisSession)
        {
            Console.WriteLine("[PPT] 自动恢复上次板书关着：不自动加载旧墨迹（历史板书已保留，可从菜单手动调取）");
            return;
        }
        LoadPptPage(currentKey);
    }

    /// <summary>读一页（同一页只读一次；没有文件也记住，避免反复 IO）。</summary>
    private void LoadPptPage(int key)
    {
        if (!PptKeyOnDisk || !InkDocument.IsPptPageKey(key)) return;
        if (_pptLoadedPages.Contains(key)) return;
        if (!_pptState.AutoRestoreThisSession)
        {
            // 本次关闭自动恢复：不自动加载旧页（需要时由老师从「历史墨迹…」手动加载）。
            return;
        }
        // 还没读过、内存里却已经有内容（上次没读进来，老师又写了新的）：不再读，免得盖掉。
        if (Doc.StrokesOf(key)?.Count > 0) return;

        try
        {
            if (PptStore.ReadPage(_pptKey, key, out var blob) == NoteRead.Unreadable)
            {
                // 不记进 _pptLoadedPages：下次翻到这一页再试一次（多半只是临时被占用）。
                ShowToast("这一页以前的批注没读出来，原文件已保留", 4000);
                return;
            }
            _pptLoadedPages.Add(key);
            if (blob == null) return;
            var strokes = InkSerializer.LoadStrokes(blob, out int maxId);
            Doc.LoadPageContent(key, strokes, maxId);
        }
        catch (Exception ex)
        {
            // 读坏了只提示、照常进放映（批注读不回来比"功能不可用"轻得多）；原文件不许动。
            PptStore.MarkUnreadable(_pptKey, key);
            Console.WriteLine("读 PPT 批注失败（原文件保留）：" + ex.Message);
            ShowToast("这一页以前的批注没读出来，原文件已保留", 4000);
        }
    }

    /// <summary>把当前这一页写盘（键 0 是桌面页，不归它管）。
    /// `deferred`（2026-10-15）= 后台写（"周期自动保存"那条路用）。</summary>
    private void SaveCurrentPptPage(bool deferred = false) => SavePageToDisk(Doc.PageKey, deferred);

    private void SavePageToDisk(int key, bool deferred = false, bool updateIndex = true)
    {
        // **只允许 PPT 页槽**：0 / 白板 / 展台 / PDF 文档页都不归演示文稿管。
        // 尤其是 `MaybeAutoSave` 的 PPT 分支在“白板盖在 PPT 上”时当前页是
        // BoardPageKey——少了这一句就会把白板笔迹写成 PPT 页文件。
        if (!InkDocument.IsPptPageKey(key) || !PptKeyOnDisk) return;
        if (!NotesAutoSaveOn) return;              // 关着就一个字都不写（"不碰盘"的语义在这里兑现）
        var strokes = Doc.StrokesOf(key);
        if (strokes == null) return;
        try
        {
            // 空页**不写空文件**：把已有文件删掉就完了（同 InkClass 的 `length > 8` 那个判断）。
            // 不这么写的话，"清空"之后再退出放映会在盘上留一串 0 字节文件——下次读回来还是空的，
            // 但目录里一堆空文件很难看，也让"盘上还剩几页"这个诊断失去意义。
            //
            // 2026-11-23：**盘上本来就没这一页时一次 IO 都不做**。翻页经过的空页占绝大多数，
            // 以前每翻一页都排一次删除（同步等在途写盘），慢盘上就是可感知的顿挫。
            bool changed = false;
            if (strokes.Count > 0)
            {
                var blob = InkSerializer.SaveStrokes(strokes);
                if (deferred) PptStore.SavePageDeferred(_pptKey, key, blob);
                else PptStore.SavePage(_pptKey, key, blob);
                // 写进去了 = 盘上就是内存这一份，以后不用再读。
                if (!PptStore.IsUnreadable(_pptKey, key)) _pptLoadedPages.Add(key);
                changed = true;
            }
            else if (!PptStore.IsUnreadable(_pptKey, key) && PptStore.HasPageFile(_pptKey, key))
            {
                // 只有"曾经画过并落盘、后来整页清空"的极少数情况才真删。
                if (deferred) PptStore.DeletePageDeferred(_pptKey, key);
                else PptStore.DeletePage(_pptKey, key);
                changed = true;
            }
            if (updateIndex && changed) UpsertPptLineageIndex(HasPptInkForIndex());
        }
        catch (Exception ex) { Console.WriteLine("PPT 批注写盘失败：" + ex.Message); }
    }

    private void SaveAllPptPages()
    {
        // 换稿、退放映或退出软件都先完成当前 PPT 页上的草稿，再保存旧 Key。
        // 白板 / 文档上的草稿与 PPT 无关，不在这里提前结束。
        if (PolylineActive && InkDocument.IsPptPageKey(Doc.PageKey)) PolylineFinish();
        if (!PptKeyOnDisk) return;
        int saved = 0;
        foreach (int key in Doc.PageKeys())
        {
            // 只写这份演示文稿的页槽。旧写法只跳过 0 / 白板，结果会把
            // PDF 文档槽、展台槽，以及上一份演示文稿残留的页一起写进当前 key。
            if (!InkDocument.IsPptPageKey(key)) continue;
            SavePageToDisk(key, updateIndex: false);
            saved++;
        }
        if (NotesAutoSaveOn)
        {
            PptSessionStore.SaveSlideMap(_pptKey, _pptState.SlideMap);
            SaveCurrentPptSessionSnapshot();
        }
        try { PptStore.SavePosition(_pptKey, PptSlide); } catch { /* 有意忽略：失败不影响主流程（ADR-005 D5） */ }
        if (PptKeyOnDisk) UpsertPptLineageIndex(HasPptInkForIndex());
        if (saved > 0) Console.WriteLine($"[PPT] 已保存 {saved} 页批注");
    }

    private void RecordPptSlideMap(in PptSnapshot s)
    {
        if (s.Slide > 0) _pptState.SlideMap[PageKeyOf(s)] = s.Slide;
    }

    private void SaveCurrentPptSessionSnapshot()
    {
        if (!PptKeyOnDisk || !NotesAutoSaveOn) return;
        var pages = new Dictionary<int, byte[]>();
        foreach (int key in Doc.PageKeys())
        {
            if (!InkDocument.IsPptPageKey(key)) continue;
            var strokes = Doc.StrokesOf(key);
            if (strokes is { Count: > 0 })
                pages[key] = InkSerializer.SaveStrokes(strokes);
        }
        if (_pptState.AutoRestoreThisSession)
        {
            // 自动恢复开启时，懒加载未翻到的旧页仍在活动目录，一并纳入完整快照
            foreach (int key in PptStore.ListPageKeys(_pptKey))
            {
                if (pages.ContainsKey(key) || _pptLoadedPages.Contains(key)) continue;
                byte[] blob = PptStore.LoadPage(_pptKey, key);
                if (blob is { Length: > 0 }) pages[key] = blob;
            }
        }
        if (pages.Count > 0)
            _pptState.SessionId = PptSessionStore.SaveSessionSnapshot(_pptKey, pages, _pptState.SlideMap, _pptState.SessionId);
    }

    // ---- 跨路径血缘：改名/移动自动承接 + 复制副本候选 -------------------------

    private static bool PptKeyHasInk(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        try
        {
            if (PptStore.ListPageKeys(key).Count > 0) return true;
            return PptSessionStore.ListSessions(key).Count > 0;
        }
        catch { return false; /* 读不到按没有板书处理 */ }
    }

    private bool HasPptInkForIndex()
    {
        if (!PptKeyOnDisk) return false;
        if (PptStore.ListPageKeys(_pptKey).Count > 0) return true;
        if (PptSessionStore.ListSessions(_pptKey).Count > 0) return true;
        foreach (int key in Doc.PageKeys())
            if (InkDocument.IsPptPageKey(key) && Doc.StrokesOf(key)?.Count > 0) return true;
        return false;
    }

    private void UpsertPptLineageIndex(bool hasInk, bool force = false)
    {
        if (!PptKeyOnDisk) return;
        string path = _pptState.FullName;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        if (!force && _pptState.IndexedKey == _pptKey && _pptState.IndexedPath == path
            && _pptState.IndexedHasInk == hasInk) return;
        try
        {
            var fi = new FileInfo(path);
            var entry = new NoteLineageIndex.Entry
            {
                Key = _pptKey,
                SourcePath = path,
                FileName = Path.GetFileName(path),
                FileSize = fi.Exists ? fi.Length : 0,
                QuickHash = NoteLineageIndex.ContentFingerprintOf(path),
                Lineage = NoteLineageIndex.BuildPptLineage(path),
                PageCount = Math.Max(PptTotal, PptStore.ListPageKeys(_pptKey).Count),
                UpdatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                HasInk = hasInk,
            };
            if (!NoteLineageIndex.Upsert(PptStore.Root, entry)) return;
            _pptState.IndexedKey = _pptKey;
            _pptState.IndexedPath = path;
            _pptState.IndexedHasInk = hasInk;
        }
        catch (Exception ex) { Console.WriteLine("[PPT] 更新课件血缘索引失败：" + ex.Message); }
    }

    private static void RebindPptIdentity(string key, string fullName)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrWhiteSpace(fullName)) return;
        try
        {
            string dir = Path.Combine(PptStore.Root, key);
            Directory.CreateDirectory(dir);
            string id = NoteSourceIdentity.Of(new[] { fullName });
            if (id.Length > 0)
                BackgroundSaver.WriteTextAtomic(Path.Combine(dir, "identity.txt"), id);
            NoteSourceIdentity.SaveLineage(dir, new[] { fullName }, force: true);
        }
        catch (Exception ex) { Console.WriteLine("[PPT] 重写课件身份失败：" + ex.Message); }
    }

    private static void CopyPptDeckData(string sourceKey, string targetKey, bool includeSessions)
    {
        if (string.IsNullOrWhiteSpace(sourceKey) || string.IsNullOrWhiteSpace(targetKey)
            || string.Equals(sourceKey, targetKey, StringComparison.OrdinalIgnoreCase)) return;
        string srcDir = Path.Combine(PptStore.Root, sourceKey);
        if (!Directory.Exists(srcDir)) return;
        string dstDir = Path.Combine(PptStore.Root, targetKey);
        Directory.CreateDirectory(dstDir);
        foreach (string f in Directory.GetFiles(srcDir, "*.inkb"))
        {
            try
            {
                string dst = Path.Combine(dstDir, Path.GetFileName(f));
                string tmp = dst + ".tmp";
                File.Copy(f, tmp, overwrite: true);
                File.Move(tmp, dst, overwrite: true);
            }
            catch (Exception ex) { Console.WriteLine("[PPT] 深拷贝板书失败：" + ex.Message); }
        }
        string mapSrc = Path.Combine(srcDir, PptSessionStore.SlideMapFileName);
        if (File.Exists(mapSrc))
        {
            try
            {
                string mapDst = Path.Combine(dstDir, PptSessionStore.SlideMapFileName);
                string tmp = mapDst + ".tmp";
                File.Copy(mapSrc, tmp, overwrite: true);
                File.Move(tmp, mapDst, overwrite: true);
            }
            catch (Exception ex) { Console.WriteLine("[PPT] 复制页码映射失败：" + ex.Message); }
        }
        if (includeSessions)
            CopyPptDirectoryDeep(Path.Combine(srcDir, PptSessionStore.SessionsDirName),
                                 Path.Combine(dstDir, PptSessionStore.SessionsDirName));
    }

    private static void CopyPptDirectoryDeep(string src, string dst)
    {
        if (!Directory.Exists(src)) return;
        Directory.CreateDirectory(dst);
        foreach (string sub in Directory.GetDirectories(src))
            CopyPptDirectoryDeep(sub, Path.Combine(dst, Path.GetFileName(sub)));
        foreach (string f in Directory.GetFiles(src))
        {
            try
            {
                string dstFile = Path.Combine(dst, Path.GetFileName(f));
                string tmp = dstFile + ".tmp";
                File.Copy(f, tmp, overwrite: true);
                File.Move(tmp, dstFile, overwrite: true);
            }
            catch (Exception ex) { Console.WriteLine("[PPT] 深拷贝历史文件失败：" + ex.Message); }
        }
    }

    /// <summary>进放映/换稿且新键为空时查血缘索引：原路径消失自动承接；原路径仍在记复制候选。</summary>
    private void CheckPptLineageOnEntry(in PptSnapshot s)
    {
        _pptState.CopyCandidateKey = "";
        _pptState.CopyCandidateName = "";
        if (!PptKeyOnDisk || string.IsNullOrWhiteSpace(s.FullName)) return;
        if (!File.Exists(s.FullName)) return;
        if (PptStore.ListPageKeys(_pptKey).Count > 0) return;
        if (PptSessionStore.ListSessions(_pptKey).Count > 0) return;
        if (!NoteLineageIndex.HasIndex(PptStore.Root)) return;
        string contentFp = NoteLineageIndex.ContentFingerprintOf(s.FullName);
        string lineage = NoteLineageIndex.BuildPptLineage(s.FullName);
        var match = NoteLineageIndex.FindBestCandidate(PptStore.Root, _pptKey, s.FullName,
            contentFp, lineage, null, PptKeyHasInk);
        if (match == null) return;
        if (!match.OldStillExists)
        {
            CopyPptDeckData(match.Entry.Key, _pptKey, includeSessions: true);
            RebindPptIdentity(_pptKey, s.FullName);
            UpsertPptLineageIndex(true);
            Console.WriteLine($"[PPT] 检测到原课件《{match.Entry.FileName}》改名/移动：已自动关联板书（旧键 {match.Entry.Key}）");
            if (RestoreInkOnStartup)
                ShowToast($"已自动关联原课件《{match.Entry.FileName}》的板书", 4000);
            return;
        }
        _pptState.CopyCandidateKey = match.Entry.Key;
        _pptState.CopyCandidateName = match.Entry.FileName;
        ShowToast($"检测到原件《{match.Entry.FileName}》有板书，可在「历史墨迹…」导入", 4000);
        Console.WriteLine($"[PPT] 检测到原件《{match.Entry.FileName}》有板书（副本默认空白，可从历史墨迹导入）");
    }

    private bool ImportPptCopyCandidate(string sourceKey)
    {
        if (string.IsNullOrWhiteSpace(sourceKey) || !PptKeyOnDisk)
        {
            ShowToast("该次历史墨迹为空或已失效", 3000);
            return false;
        }
        if (string.Equals(sourceKey, _pptKey, StringComparison.OrdinalIgnoreCase) || !PptKeyHasInk(sourceKey))
        {
            ShowToast("原件板书为空或已失效", 3000);
            return false;
        }
        if (PptStore.ListPageKeys(_pptKey).Count > 0)
            PptSessionStore.ArchiveActiveRootIfNeeded(_pptKey, _pptState.SlideMap, clearRoot: true);
        CopyPptDeckData(sourceKey, _pptKey, includeSessions: false);
        if (PptStore.ListPageKeys(_pptKey).Count == 0)
        {
            var sessions = PptSessionStore.ListSessions(sourceKey);
            if (sessions.Count > 0)
            {
                var pages = PptSessionStore.LoadSessionPages(sourceKey, sessions[0].Id);
                foreach (var kv in pages) PptStore.SavePage(_pptKey, kv.Key, kv.Value);
            }
        }
        ClearPptPageSlots();
        int loaded = 0;
        foreach (int key in PptStore.ListPageKeys(_pptKey))
        {
            byte[] blob = PptStore.LoadPage(_pptKey, key);
            if (blob is not { Length: > 0 }) continue;
            try
            {
                var strokes = InkSerializer.LoadStrokes(blob, out int maxId);
                Doc.LoadPageContent(key, strokes, maxId);
                _pptLoadedPages.Add(key);
                loaded++;
            }
            catch (Exception ex) { Console.WriteLine($"[PPT 历史] 读取页 {key} 失败：{ex.Message}"); }
        }
        if (loaded == 0)
        {
            ShowToast("原件板书为空或已失效", 3000);
            return false;
        }
        int currentKey = PageKeyOf(_pptSeen);
        if (BoardOn) _boardReturnKey = currentKey;
        else GotoPage(currentKey);
        Doc.InvalidateAll();
        _dirty = true;
        UpsertPptLineageIndex(true);
        string name = _pptState.CopyCandidateName;
        _pptState.CopyCandidateKey = "";
        _pptState.CopyCandidateName = "";
        ShowToast(string.IsNullOrEmpty(name)
            ? "已导入原件板书（与原稿独立）"
            : $"已从《{name}》导入原件板书（与原件独立）", 3500);
        Console.WriteLine($"[PPT 历史] 从原件 {sourceKey} 深拷贝导入 {loaded} 页");
        return true;
    }

    /// <summary>
    /// 丢掉这份演示文稿已存的所有页（自检/探针用；产品里没有"删除"这条路——
    /// 清空一页会把它存成空文件）。
    /// </summary>
    internal void ClearPptStoreForTest()
    {
        try
        {
            var dir = Path.Combine(PptStore.Root, _pptKey);
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
        catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
    }

    // ---- 翻页命令（给底部那条 + 菜单用）----------------------------------------
    //
    // **命令走 PPT、不走我们**（参考 InkClass/ICC）：老师用遥控器翻页和点我们画的那两条
    // 是同一条路——页永远跟着 PPT 的放映状态走，不会出现"两套页号"打架。
    //
    // ⚠ 它们**不在 `IEngineCommands` 里**（界面契约）：底部那两条由引擎自己画自己命中
    // （见 PptBar.cs），所以界面不需要这三个入口。曾经给界面的白板格用过一版，
    // 用户 2026-09-26 更正"白板区不需要 ppt 翻页"之后就没有界面消费者了。

    // 聚焦放大里翻页 = 先退出聚焦（冻结的还是上一页；继续翻会让人以为没翻动）。
    internal void PptNextFromUi() { ExitFocus("翻页"); PostPptCommand(0); }
    internal void PptPrevFromUi() { ExitFocus("翻页"); PostPptCommand(1); }
    internal void PptExitFromUi() { ExitFocus("结束放映"); PostPptCommand(2); }

    private void PostPptCommand(byte cmd, int arg = 0)
    {
        if (_pptSource == null)
        {
            // 没有页码源却还挂着放映态（异常兜底）：至少让“结束放映”收得掉，别让按钮成了死键。
            if (cmd == 2 && PptMode) ExitPptMode();
            return;
        }
        if (_pptWatcher != null)
        {
            _pptWatcher.Post(cmd, arg);      // 产品：交给轮询线程执行（COM 只在那一线程上碰）
            return;
        }
        // 自检（假源）：直接执行 + 立刻走一步状态机，不等轮询。
        if (cmd == 0) _pptSource.Next();
        else if (cmd == 1) _pptSource.Prev();
        else if (cmd == 2) _pptSource.ExitShow();
        else if (cmd == 3) _pptSource.GotoSlide(arg);
        StepPpt();
    }

    // =================================================================================
    //  底部那一条（PptBar）：翻页 / 页码 / 菜单
    //
    //  用户 2026-09-26 拍板："模仿 Inkeys 显示在外部"（贴在 PPT 页面上、不跟工具条走），
    //  位置 = 默认屏幕左下角、可拖、位置落盘。
    //
    //  手势分工（2026-11-15 第五轮拆分后，四块各管一件事；判据 = PptBar.ZoneAt）：
    //    · 箭头：**点一下 = 翻一页**（按下即翻）；
    //    · 页码格：**点一下 = 页号面板**（点哪页跳哪页）、**按下后移动 = 拖条**；没有长按；
    //    · ☰（最右）：**点一下 = 开 / 收菜单**（三种模式共用同一张菜单壳）；
    //    · 页码组与 ☰ 之间的 8 宽分隔带：不是热区，指针落上去什么也不做。
    //  几何在 PptBar.cs，绘制在 Overlay.DrawPptBar（浮层，和选中操作条同一套）。
    // =================================================================================

    // ---- 位置（可拖动 + 持久化）--------------------------------------------
    //
    // 用户 2026-09-26 定的两条：
    //   · 初始默认位置 = **屏幕左下角**（"因为 PPT 本来的工具就在这里"）；
    //   · **重启以后还在这个位置**（记住，但不碰 PPT 的任何设置，只记我们自己的）。

    /// <summary>条的左上角（**物理像素**）。NaN = 还没定过 → 用默认位置。</summary>
    private float _pptBarX = float.NaN, _pptBarY = float.NaN;

    /// <summary>位置存盘的键。存的是"相对屏幕左上角的偏移"（换分辨率不会跑到屏幕外），
    /// 放在界面偏好那本仓库里（引擎只存不解释，见 <see cref="GetUiPref"/>）。</summary>
    private const string PptBarXPref = "pptBarX";
    private const string PptBarYPref = "pptBarY";

    /// <summary>
    /// 文档模式**缩放条**（`[−][100% ▾][+]`）自己的状态：位置 + 单击/拖动判定。
    /// 和翻页条完全独立（各有各的位置、各有各的拖动），裹成一个对象见 ADR-005 D1。
    /// </summary>
    private readonly PptBar.ZoomBarState _docZoomBar = new();

    /// <summary>缩放条位置存盘的键（同样是相对屏幕左上角的逻辑偏移）。</summary>
    private const string DocZoomBarXPref = "docZoomBarX";
    private const string DocZoomBarYPref = "docZoomBarY";

    /// <summary>自检专用：等同"设置页开着、正在摆条"（只有这时候条才拖得动，见 <see cref="BarsMovable"/>）。</summary>
    internal void EditBarsForTest(bool on)
    {
        UiOverlayOpen = on;
        BarLayout.PreviewActive = on;
    }

    /// <summary>自检用：把位置清回"未定"，下一次问位置时重新用默认值（模拟刚开软件）。</summary>
    internal void ResetPptBarPosForTest()
    {
        _pptBarX = float.NaN; _pptBarY = float.NaN;
        BarLayout.ResetPptAuto();
    }

    /// <summary>自检用：缩放条位置清回"未定"（默认 = 右下角）。</summary>
    internal void ResetDocZoomBarPosForTest()
    {
        _docZoomBar.X = float.NaN; _docZoomBar.Y = float.NaN;
        BarLayout.ResetDocZoomAuto();
    }

    /// <summary>出图用：直接开菜单（boardBg = 连白板背景二级浮层一起开）。</summary>
    internal void OpenPptMenuForTest(bool boardBg = false)
    {
        PptMenuOpen = true;
        PptBoardBgOpen = boardBg;
        PptPagePanelOpen = false;
        PptZoomMenuOpen = false;
        PptClearConfirm = false;
        _dirty = true;
    }

    /// <summary>自检用：关掉菜单/二级浮层（不动白板本身）。</summary>
    internal void ClosePptMenuForTest()
    {
        PptMenuOpen = false;
        PptBoardBgOpen = false;
        PptHistoryOpen = false;
        PptPagePanelOpen = false;
        PptZoomMenuOpen = false;
        PptClearConfirm = false;
        _dirty = true;
    }

    // ---- 交互状态 ------------------------------------------------------------

    /// <summary>菜单开着的（点最右 ☰ 开 / 收；点菜单外 = 先收起、这一下照常往下走）。</summary>
    internal bool PptMenuOpen { get; private set; }

    /// <summary>白板 ☰ 里的「白板背景…」二级浮层开着吗（只会在 <see cref="PptMenuOpen"/> 时有效）。</summary>
    internal bool PptBoardBgOpen { get; private set; }

    /// <summary>PPT ☰ 里的「历史墨迹…」二级浮层开着吗（用于关闭自动恢复后手动选择历史场次）。</summary>
    internal bool PptHistoryOpen
    {
        get => _pptState.HistoryOpen;
        private set => _pptState.HistoryOpen = value;
    }

    private readonly PptSessionState _pptState = new();

    private List<PptSessionStore.SessionInfo> ActiveHistorySessions
        => !PptMode && DocView.IsOpen ? DocHistorySessions : _pptState.Sessions;

    internal int PptHistoryVisibleCount => Math.Min(8, ActiveHistorySessions.Count);
    internal PptSessionStore.SessionInfo PptHistorySessionAt(int index)
        => index >= 0 && index < ActiveHistorySessions.Count ? ActiveHistorySessions[index] : null;

    /// <summary>缩放档位浮层开着的（点百分比格开 / 收；三层浮层互不并存）。</summary>
    internal bool PptZoomMenuOpen { get; private set; }

    /// <summary>合并条是否带缩放组（PPT 放映 / PDF 文档 / 白板三者统一）。</summary>
    internal bool BarHasZoom => BarLayout.ZoomBarEnabled && (BarLayout.PreviewActive
        || BoardOn || DocView.IsOpen || (PptMode && !DocCam.Active));

    /// <summary>拆分对称模式（底角对称 / 主栏两侧 / 主栏上方）：翻页条与缩放条各自独立。</summary>
    internal bool BarSplitMode => Bars.Detached || BarLayout.PageBarPosition is PageZoomBarPosition.BottomCorners
        or PageZoomBarPosition.FollowMainBar or PageZoomBarPosition.FollowAbove;

    /// <summary>主条内是否嵌缩放组（拆分模式下不嵌；翻页条关着时缩放自成一条）。</summary>
    internal bool PageBarHasInlineZoom => BarHasZoom && !BarSplitMode && BarLayout.PageBarEnabled;

    /// <summary>PPT 放映态（非白板/文档/展台）走聚焦统一缩放。</summary>
    internal bool PptZoomMode => !BoardOn && PptMode && !DocView.IsOpen && !DocCam.Active;

    /// <summary>合并条当前是否竖排。</summary>
    internal bool PptBarVertical => Bars.Detached ? Bars.PageVertical : BarLayout.ResolveMergedBarOrientation(MainBarIsVerticalForBarLayout());

    /// <summary>PPT 翻页条上不再单独画放大镜（聚焦完全由统一缩放组控制）。</summary>
    internal bool PptFocusBar => false;

    /// <summary>缩放条单独成一条：拆分模式，或者翻页条关着、只留了缩放条。</summary>
    internal bool DocZoomBar => PageBarContext && BarHasZoom && (BarSplitMode || !BarLayout.PageBarEnabled);

    /// <summary>独立缩放条是否竖排：各自成条以后自己定，否则和翻页条同一个方向。</summary>
    internal bool DocZoomBarVertical => Bars.Detached ? Bars.ZoomVertical : PptBarVertical;

    /// <summary>主栏方向安全判断（全屏模态时回退横条 -> false）。</summary>
    private bool MainBarIsVerticalForBarLayout()
    {
        var ui = MainBarRectPhysical();
        var screen = ScreenRectPhysical();
        if (ui.IsEmpty || UiLooksFullscreen(ui, screen)) return false;
        float w = ui.MaxX - ui.MinX, h = ui.MaxY - ui.MinY;
        if (w <= 0f || h <= 0f) return false;
        return h > w;
    }

    private const string PageBarPosPref = "pageBarPos";
    private const string PageBarEnabledPref = "pageBarEnabled";
    private const string ZoomBarEnabledPref = "zoomBarEnabled";

    /// <summary>翻页条开关（设置 → 课件与白板 / 工具栏预设）：关 = 翻页条和对侧边缘条隐藏，缩放条看自己的开关。</summary>
    internal bool PageBarEnabled
    {
        get => BarLayout.PageBarEnabled;
        set
        {
            if (BarLayout.PageBarEnabled == value) return;
            BarLayout.PageBarEnabled = value;
            if (!value)
            {
                ClosePptMenuForTest();
                _pageEdge.HideInputWindows();
            }
            SaveBarSwitchPrefs();
            _dirty = true;
            NotifyUiStateChanged();
        }
    }

    /// <summary>缩放条开关：关 = 合并条去掉缩放组、独立缩放条隐藏。</summary>
    internal bool ZoomBarEnabled
    {
        get => BarLayout.ZoomBarEnabled;
        set
        {
            if (BarLayout.ZoomBarEnabled == value) return;
            BarLayout.ZoomBarEnabled = value;
            if (!value) CloseDocZoomBarUi();
            SaveBarSwitchPrefs();
            _dirty = true;
            NotifyUiStateChanged();
        }
    }

    /// <summary>缩放条的键不写 = 和翻页条一样。老版本只有一个开关，关着的人升级后不该多出一条缩放条。</summary>
    private void SaveBarSwitchPrefs()
    {
        SetUiPref(PageBarEnabledPref, BarLayout.PageBarEnabled ? null : "0");
        SetUiPref(ZoomBarEnabledPref, BarLayout.ZoomBarEnabled == BarLayout.PageBarEnabled ? null
            : BarLayout.ZoomBarEnabled ? "1" : "0");
    }

    internal bool PageBarPreviewActive => BarLayout.PreviewActive;

    /// <summary>
    /// 翻页条 / 放大条现在能不能拖：**只有设置页开着、正在摆条的时候能**。
    /// 上课时一律拖不动（2027-01-01 学校反馈：点页码、点百分比时手一滑就把条拖跑了）。
    /// </summary>
    internal bool BarsMovable => UiOverlayOpen && PageBarPreviewActive;

    /// <summary>
    /// 平时能不能按住条拖：默认（未锁定）照老习惯直接拖；开了「上课时锁定条位置」后平时锁死，
    /// 只有「设置 → 四个条」这一页（<see cref="BarsMovable"/>）照常能摆。
    /// </summary>
    internal bool CanDragBarNow => BarsMovable || !Bars.LockedInClass;

    internal void SetPageBarPreviewFromUi(bool on)
    {
        if (BarLayout.PreviewActive == on) return;
        BarLayout.PreviewActive = on;
        // 预览要照着**真实位置**摆：开一次设置就把老师拖好的条弹回默认处，等于看一眼就改一次。
        if (!BarLayout.PptBarPinned) { _pptBarX = float.NaN; _pptBarY = float.NaN; }
        LoadBarPositions();
        _dirty = true;
    }

    /// <summary>合并条统一 6 档位置（设置页 / 持久化调用）：清旧拖动位置并落盘。</summary>
    internal PageZoomBarPosition PageBarPosition
    {
        get => BarLayout.PageBarPosition;
        set
        {
            BarLayout.PageBarPosition = value;
            BarLayout.PageBarPositionExplicit = true;
            DropOwnLayout(value);                  // 选了整套摆法 = 不要各摆各的了
            _pptBarX = float.NaN; _pptBarY = float.NaN;
            BarLayout.ResetPptAuto();
            BarLayout.ResetDocZoomAuto();
            _docZoomBar.X = float.NaN; _docZoomBar.Y = float.NaN;
            _pptZoomPressed = false;
            SetUiPref(PptBarXPref, null);
            SetUiPref(PptBarYPref, null);
            SetUiPref(DocZoomBarXPref, null);
            SetUiPref(DocZoomBarYPref, null);
            SetUiPref(PageBarPosPref, UiBarLayout.PageBarPositionKey(value));
            _dirty = true;
            NotifyUiStateChanged();
        }
    }

    /// <summary>引擎初始化时读统一位置偏好（兼容旧 Profile：无 pageBarPos 保持 BottomLeft 默认）。</summary>
    internal void LoadPageBarPositionPref()
    {
        BarLayout.PageBarEnabled = GetUiPref(PageBarEnabledPref) != "0";
        var zoom = GetUiPref(ZoomBarEnabledPref);
        BarLayout.ZoomBarEnabled = zoom == null ? BarLayout.PageBarEnabled : zoom != "0";
        var raw = GetUiPref(PageBarPosPref);
        if (raw == null) return;
        if (!UiBarLayout.TryParsePageBarPosition(raw, out var pos)) return;
        BarLayout.PageBarPosition = pos;
        BarLayout.PageBarPositionExplicit = true;
        _pptBarX = float.NaN; _pptBarY = float.NaN;
    }


    /// <summary>页号面板开着的（**点页码格直接进来**，见 PptBar.PanelRect）。</summary>
    internal bool PptPagePanelOpen { get; private set; }

    /// <summary>悬停的块：100＋i = 菜单第 i 项，200＋i = 面板第 i 格，否则 = <see cref="PptBarZone"/> 的值；
    /// -1 = 没悬停。绘制拿它画高亮（和 `SelBarHover` 同一个套路）。</summary>
    internal int PptBarHover = -1;

    /// <summary>
    /// 正在拖这条（**按下之后移动够了就算**，不用先长按——用户 2026-09-26 定的
    /// "点中页码那一块直接拖动就能走"）。绘制据此把整条画成"拿在手里"的样子。
    /// </summary>
    internal bool PptBarDragging { get; private set; }

    private float _pptPressX, _pptPressY;       // 按下时的指针位置（判拖动阈值用）
    /// <summary>页码格被按下、还没决定是"单击"还是"拖动"。
    /// 没动过 = 单击（开页号面板）、移动超阈值 = 拖条。</summary>
    private bool _pptPressed;
    /// <summary>按下的是合并条百分比格（抬起未拖动 = 开缩放浮层；拖动同样移动整条）。</summary>
    private bool _pptZoomPressed;
    private float _pptGrabDX, _pptGrabDY;       // 拿起那一刻指针相对条左上角的偏移（拖动手感）

    /// <summary>这一次按下被条吃掉了（引擎在 <c>OnPointerUp</c> 里据此把收尾交回来）。
    /// 少了它会漏掉 ReleaseCapture——那会让**整台机器的鼠标都挂在我们窗口上**。</summary>
    private bool _pptCapturing;

    /// <summary>
    /// 最近一次 WM_POINTERDOWN 的引擎时钟（ms）。部分红外一体机把首触按下降级成
    /// WM_LBUTTONDOWN；若同一按同时来了指针消息和鼠标左键消息，靠它去重防双翻。
    /// </summary>
    private double _lastPptPointerDownMs = double.NegativeInfinity;

    // ---- 穿透模式下的"接输入小窗"（条那一块）-------------------------------
    //
    // 为什么需要它（用户 2026-09-27 报的："我在穿透模式下，PPT 翻页就不管用了"）：
    //   穿透是靠给覆盖层加 **WS_EX_TRANSPARENT** 实现的（见 Engine.ApplyPassThroughStyle），
    //   而这个样式让系统**跳过命中测试**——Engine.WndProc 的 WM_NCHITTEST 里那句
    //   "PPT 条也算我的地盘"根本执行不到，于是穿透下整条是死的（连悬停高亮都没有）。
    //   界面面板（方案 B）早就用"独立的 1/255 透明小窗 + HTCLIENT"解决过同一个问题，
    //   这里**参考它**，一块一块地补：条、以及长在条上方的菜单 / 页号面板。
    //
    // 为什么是三块合一：菜单和页号面板都长在条的正上方（菜单比条窄、外缘对齐），
    // 三块按**外接矩形**铺一块就够（多出来的角落是 1/255 透明，看不见）。
    //
    // 为什么只在"放映 + 穿透"时显示：不穿透时覆盖层本来就能收消息（那条路已经验过），
    // 多一个小窗只会多一处"谁吃这一下"的歧义；不显示时必须**立刻收掉**，
    // 不然它会一直盖在屏幕上吃点击。

    private IntPtr _pptInputHwnd;
    private RectF _pptInputRect;
    private bool _pptInputShown;
    private IntPtr _pptZoomInputHwnd;
    private RectF _pptZoomInputRect;
    private bool _pptZoomInputShown;

    /// <summary>自检用：穿透那块接输入小窗这一刻铺着吗（用量它的矩形代替"点一下试试"）。</summary>
    internal bool PptInputWindowShown => _pptInputShown;

    /// <summary>自检用：接输入小窗这一刻的矩形（物理屏幕坐标）。没铺出来时返回空矩形。</summary>
    internal void PptInputWindowRect(out RectF rect) => rect = _pptInputRect;

    /// <summary>自检用：独立缩放条的接输入小窗这一刻铺着吗。</summary>
    internal bool PptZoomInputWindowShown => _pptZoomInputShown;

    /// <summary>自检用：独立缩放条接输入小窗这一刻的矩形（物理屏幕坐标）。</summary>
    internal void PptZoomInputWindowRect(out RectF rect) => rect = _pptZoomInputRect;

    /// <summary>自检用：这一刻 PPT 条是否占着捕获。</summary>
    internal bool PptCapturingForTest => _pptCapturing;

    /// <summary>自检用：模拟"刚刚收到过 WM_POINTERDOWN"（去重判据）。</summary>
    internal void MarkPptPointerDownForTest() => _lastPptPointerDownMs = NowMs;

    /// <summary>自检用：PPT 条接输入小窗的句柄（向它发真实 WM_LBUTTONDOWN/UP 验证兜底）。</summary>
    internal IntPtr PptInputWindowHandleForTest => _pptInputHwnd;

    /// <summary>自检 / 出图用：把引导按下去（它每次进放映都出现，会和菜单压在同一处）。</summary>
    internal void PptHintSuppressForTest() => _pptHintUntilMs = 0;

    // ---- 菜单里的开关与确认 --------------------------------------------------

    /// <summary>
    /// 自动保存墨迹（**默认开**）。语义只有一条：
    /// **关 = 这次放映完全不碰盘上的东西**（不读也不写，盘上原样留着）。
    ///
    /// 为什么不做成"加载/保存"两个开关：那个组合里有一个**会丢东西**的档——
    /// "加载关 + 保存开"会把这节课的墨迹**按页覆盖**掉上节课的（键是 SlideID，同页就覆盖同页），
    /// 老师上节课的板书就没了。想永久清掉用「墨迹清空」，两件事各管各的。
    /// </summary>
    internal bool NotesAutoSaveOn { get; private set; } = true;
    private const string NotesAutoSavePref = "pptAutoSave";

    /// <summary>"墨迹清空"点过一次、正等着确认（3 秒内再点才真清）。</summary>
    internal bool PptClearConfirm { get; private set; }
    private double _pptClearConfirmAt;
    private const double PptConfirmMs = 3000;

    /// <summary>引导显示到什么时候（`NowMs` 基准，0 = 不显示）。
    /// 用户 2026-09-27 定："每次播放都要提示一次，大概一两秒钟吧"——
    /// **每次进放映**都显示，时长见 <see cref="PptHintMs"/>（不再记偏好，见 EnterPptMode）。</summary>
    private double _pptHintUntilMs;

    /// <summary>引导停留时长（毫秒）。1.5 秒：够看清"点页码跳页，点 ☰ 开菜单"这一行，
    /// 又不至于挡着讲课（用户要的是"一两秒钟"）。</summary>
    private const double PptHintMs = 1500;

    /// <summary>自检用 / 绘制用：这一刻该不该显示引导。</summary>
    internal bool PptHintVisible => PptMode && _pptHintUntilMs > 0 && NowMs < _pptHintUntilMs;

    /// <summary>
    /// 菜单的项。**只有这一张表**：绘制、命中、执行都读它——
    /// "同一个名单写在多处必漏一处"的教训见 架构-分层与规则.md 五-7。
    ///
    /// **一律六个字**。沿革：先是四项各不同（会左右参差），2026-09-26 用户先要"四字对齐"，
    /// 又把三条重新起名成"自动保存墨迹 / 清空所有墨迹 / 结束本次放映"——正好都是六字，
    /// 对齐照样成立，而多出来的那两个字把没说清的地方补齐了：
    /// **所有**（清的是这一份 PPT 的全部，不是当前页）、**自动**（不用手动存）、
    /// **本次**（结束的是这一场放映，不是改 PPT 本身）。
    /// 2026-10-01 用户提议加上"回放本页墨迹"。**2026-10-02 第五轮**：取消长按入口，
    /// 改成"点页码 = 菜单"，并把原来的页号面板降为第一项"**指定页码跳转**"。
    /// **2026-11-15 第五轮**：菜单搬到自己那颗 **☰** 上、页码格回归"点一下 = 页号面板"，
    /// 于是第一项「指定页码跳转」**删掉**（同一个入口不许有两处，见 AGENTS.md §1）；
    /// 剩下四项：存 / 放 / 清 / 退。分组 = [存/放] | [清空] | [结束]。
    /// **2026-10-14**：第 3 项由"清空所有墨迹"改名成"**清除全部墨迹**"（依旧六字，对齐不变）——
    /// 和橡皮带那个按钮、文档模式那一项统一成一个名字、一个动作（见 ClearAllPptMarks）。
    /// </summary>
    private static readonly string[] PptMenuItems =
        { "自动保存墨迹", "回放本页墨迹", "历史墨迹…", "另存为带板书 PPT", "另存为带板书图片", "清除全部墨迹", "结束本次放映" };

    /// <summary>
    /// 白板打开时底部页码条的菜单。和 PPT/文档菜单共用同一个壳（同一份分隔规则），
    /// 2026-12-10 起第一项是「白板背景…」：点开**二级浮层**（6 个板色 3×2 + 3 档底纹），
    /// 不再把板色/底纹挂在白板色带上。其余仍是：播放本屏、清空整个白板槽、历史板书、退出白板。
    /// 退出放最后：和 PPT/文档菜单的"退出/关闭"末位保持一致。
    /// </summary>
    private static readonly string[] BoardMenuItems =
        { "白板背景…", "播放本屏墨迹", "清空白板全部墨迹", "历史板书", "退出白板" };

    /// <summary>文档模式的菜单：和 PPT 差两处文案（"这一屏" / "退出文档"）＋一个「深色护眼」开关，
    /// 所以单独一张表，而不是在 <see cref="PptMenuItemText"/> 里写 switch
    /// （两个名单并存时，改一边漏一边的坑见 2026-10-14 那次改名）。
    ///
    /// **2026-11-23 加「深色护眼」**（第 2 项）：白底 PDF 在教室大屏上刺眼，
    /// 一键换"柔和深灰黑底 + 保色反色"。它只对文档有意义，所以只在文档这张表里。
    /// 分组 = [保存/护眼] | [回放] | [清空] | [退出]（分隔线见 <see cref="PptMenuDividerBefore"/>）。</summary>
    private static readonly string[] DocMenuItems =
        { "自动保存墨迹", "深色护眼", "文档概览", "回放这一屏墨迹", "历史墨迹…", "导出带板书图片", "清除全部墨迹", "退出文档" };

    /// <summary>
    /// 文档菜单的 **PDF 版**：只在当前确实是 PDF 文档时出现「导出批注 PDF」。
    /// 图片文档不显示（没有原 PDF 矢量页可保留，也不属于“PDF 那一组”）。
    /// 索引：0 自动保存 / 1 深色护眼 / 2 文档概览 / 3 回放 / 4 历史墨迹 / 5 导出批注 PDF / 6 导出带板书图片 / 7 清除 / 8 退出。
    /// </summary>
    private static readonly string[] DocMenuItemsPdf =
        { "自动保存墨迹", "深色护眼", "文档概览", "回放这一屏墨迹", "历史墨迹…", "导出批注 PDF", "导出带板书图片", "清除全部墨迹", "退出文档" };

    // =================================================================================
    //  文档缩放档位浮层（2026-11-16）：点百分比格弹出来
    //
    //  参考：Acrobat / Edge / Chrome 的 PDF 阅读器缩放菜单——第一组是"适合宽度 / 适合整页"，
    //  第二组是固定百分比。我们照搬这套顺序（先"整页/整宽"、再数值），档位止于 300%
    //  （2026-11-16 加回：页位图恒 1× + 视口补丁，补丁大小与倍率无关）。
    //  **名单只有这一张**：绘制、命中、执行、自检都读它。
    // =================================================================================

    /// <summary>浮层的条目文字（9 项：适合×2 + 50~300 共七档，含 300%）。</summary>
    private static readonly string[] DocZoomPresets =
    {
        "适合宽度（100%）", "适合整页",
        "50%", "75%", "100%", "125%", "150%", "200%", "300%",
    };

    /// <summary>条目对应的缩放值；-1 = "适合整页"（按当前页现算）。</summary>
    private static readonly float[] DocZoomPresetZooms =
        { 1f, -1f, 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f, 3f };

    internal static int DocZoomPresetCount => DocZoomPresets.Length;

    /// <summary>百分比格上的读数（**四舍五入的实际倍数**；"适合整页"算出的 40% 要如实显示）。</summary>
    internal string DocZoomPercentText => $"{MathF.Round(DocZoom * 100f):F0}%";

    /// <summary>还能不能再放大 / 缩小（到头就置灰，点了不动）。</summary>
    internal bool DocZoomInEnabled => DocZoom < DocZoomMax - 0.0005f;
    internal bool DocZoomOutEnabled => DocZoom > DocZoomMin + 0.0005f;

    /// <summary>浮层第 i 项的文字。</summary>
    internal string DocZoomPresetText(int i)
        => i >= 0 && i < DocZoomPresets.Length ? DocZoomPresets[i] : "";

    /// <summary>第 i 项是不是当前档（画右侧对勾）。</summary>
    internal bool DocZoomPresetChecked(int i)
    {
        if (i < 0 || i >= DocZoomPresets.Length) return false;
        float eps = 0.006f;
        if (i == 0) return MathF.Abs(DocZoom - 1f) < eps;          // 适合宽度 = 100% 复位
        if (i == 1)
        {
            // "适合整页"只在**确实缩到 100% 以下**时算当前档：100% 时对勾归"适合宽度"。
            float fit = DocFitPageZoom();
            return fit < 1f - eps && MathF.Abs(DocZoom - fit) < eps;
        }
        if (MathF.Abs(DocZoom - 1f) < eps) return false;           // 100% 归"适合宽度"，不重复打勾
        return MathF.Abs(DocZoom - DocZoomPresetZooms[i]) < eps;
    }

    /// <summary>执行第 i 项（命中 / 自检共用）。</summary>
    internal void RunDocZoomPreset(int i)
    {
        if (i < 0 || i >= DocZoomPresets.Length) return;
        if (i == 1) { FitDocPageToView(); return; }
        SetDocZoomFromUi(DocZoomPresetZooms[i]);
    }

    /// <summary>
    /// 菜单这一刻有几项。**实例属性**（不是常量）：文档那张表五项、PPT / 白板四项。
    /// 绘制、命中、悬停、菜单矩形全部读它——写死 4 的话文档菜单最后一项会被裁掉
    /// （矩形按 4 行算高、第 5 项落在面板外面）。
    /// </summary>
    internal int PptMenuItemCount => MenuItemsNow.Length;

    /// <summary>这一模式下的菜单名单（绘制、命中、执行都从这里取）。</summary>
    private string[] MenuItemsNow
    {
        get
        {
            if (BoardOn) return BoardMenuItems;
            if (!PptMode && DocView.IsOpen) return PdfExportReady ? DocMenuItemsPdf : DocMenuItems;
            return PptMenuItems;
        }
    }

    /// <summary>文档菜单里有没有「导出批注 PDF」这一项（决定清除/退出的下标）。</summary>
    private bool DocMenuHasPdfExport
        => !BoardOn && !PptMode && DocView.IsOpen && PdfExportReady;

    private int DocMenuImageExportIndex => DocMenuHasPdfExport ? 6 : 5;
    private int DocMenuClearIndex => DocMenuHasPdfExport ? 7 : 6;
    private int DocMenuExitIndex => DocMenuHasPdfExport ? 8 : 7;

    /// <summary>菜单项之间画分隔线的位置（在第 i 项**之前**画）。</summary>
    internal bool PptMenuDividerBefore(int i)
    {
        if (BoardOn) return i is 1 or 3 or 4;   // [背景] | [播放/清空] | [历史] | [退出]
        bool doc = !BoardOn && !PptMode && DocView.IsOpen;
        if (doc) return DocMenuHasPdfExport ? i is 3 or 7 or 8 : i is 3 or 6 or 7;
        return i is 5 or 6;
    }

    /// <summary>"清除全部墨迹"是第几项（白板 2，PPT 5，文档按是否含 PDF 导出算）。</summary>
    internal int PptMenuDangerIndex
        => BoardOn ? 2 : (!PptMode && DocView.IsOpen ? DocMenuClearIndex : 5);

    /// <summary>这一项是危险动作吗（"清除全部墨迹"）——绘制据此上强调色（等确认时也用它）。</summary>
    internal bool PptMenuItemDanger(int i) => i == PptMenuDangerIndex;

    /// <summary>第 i 项这一刻显示的文字（"清空"等确认时变成"再点确认"）。文档 / 白板各用自己的名单。</summary>
    internal string PptMenuItemText(int i)
    {
        var items = MenuItemsNow;
        if (i < 0 || i >= items.Length) return "";
        return i == PptMenuDangerIndex && PptClearConfirm ? "再点确认" : items[i];
    }

    /// <summary>第 i 项右边的状态文字（开关 = 开/关；回放 = N 笔）。其余返回 null。
    /// 文档菜单：0 自动保存、1 深色护眼（都是开关）、2 回放；PPT：0 保存、1 回放。</summary>
    internal string PptMenuItemStatus(int i)
    {
        if (BoardOn) return i == 1 ? $"{BoardScreenStrokeCount()} 笔" : null;
        if (!PptMode && DocView.IsOpen)
            return i switch
            {
                0 => NotesAutoSaveOn ? "开" : "关",
                1 => DocDarkEye ? "开" : "关",
                2 => DocOverview.Open ? "开" : "关",
                3 => $"{Doc.Strokes.Count} 笔",
                4 => $"{DocHistoryCount} 次",
                5 when DocMenuHasPdfExport => $"{DocView.Count} 页",
                _ => null,
            };
        return i == 0 ? (NotesAutoSaveOn ? "开" : "关")
             : i == 1 ? $"{Doc.Strokes.Count} 笔"
             : i == 2 ? $"{_pptState.Sessions.Count} 次"
             : null;
    }

    /// <summary>当前白板屏（视口）里的笔数。菜单的"播放本屏"只回放这些笔，
    /// 不能拿整个白板槽的总笔数误导老师（别的屏有字、这一屏是空的）。</summary>
    private int BoardScreenStrokeCount()
    {
        if (!BoardOn) return 0;
        var vp = ViewportCanvas;
        int n = 0;
        foreach (var s in Doc.Strokes)
            if (s.PaddedBounds.Intersects(vp)) n++;
        return n;
    }

    /// <summary>这一项这一刻能不能点。"回放本页墨迹"没笔迹时**置灰**——
    /// 点是老师最自然的动作，"点了没反应"最伤人（右邻的"0 笔"顺便把原因说清）。
    /// 文档菜单回放在第 2 项（前面多了「深色护眼」）。</summary>
    internal bool PptMenuItemEnabled(int i)
    {
        if (BoardOn) return i != 1 || BoardScreenStrokeCount() > 0;
        if (!PptMode && DocView.IsOpen)
        {
            if (i == 4) return DocStoreKey.Length > 0 && DocHistoryCount > 0;
            if (i == 5 && DocMenuHasPdfExport) return !_pdfExporting && DocView.Count > 0;
            if (i == DocMenuImageExportIndex) return DocView.Count > 0;
            return i != 3 || Doc.Strokes.Count > 0;
        }
        if (i == 1) return Doc.Strokes.Count > 0;
        if (i == 2) return PptKeyOnDisk && _pptState.Sessions.Count > 0;
        if (i == 3) return PptKeyOnDisk && !_pptState.Exporting && !string.IsNullOrWhiteSpace(_pptState.FullName);
        if (i == 4) return PptMode && _windows.Count > 0;
        return true;
    }

    /// <summary>虚拟桌面矩形（物理像素）。</summary>
    private RectF ScreenRectPhysical() => new()
    {
        MinX = _virtualX, MinY = _virtualY,
        MaxX = _virtualX + _virtualW, MaxY = _virtualY + _virtualH,
    };

    /// <summary>两个矩形相交吗（避让界面用）。</summary>
    private static bool RectsOverlap(in RectF a, in RectF b)
        => a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY;

    /// <summary>
    /// 界面矩形是不是"**全屏模态**"（盖住屏幕 80% 宽和 80% 高）。
    ///
    /// 为什么要有它：`PptBarRect` 第一次定位时会避让工具条（界面和条重叠就把条往上挪），
    /// 而「更多」面板打开时界面占的是**整块屏幕**——照常避让就会把条顶到屏幕顶部。
    ///
    /// 为什么用"矩形大小"而不是问"面板开没开"：引擎不认识界面的内部状态，它只看到
    /// `QueryBounds`（分层纪律，见 架构-分层与规则.md）。全屏模态在矩形上就是这个特征，
    /// 从矩形判最解耦。阈值 80% 很宽松：工具条再宽也只是贴底的一条（高度远小于 80%），
    /// 正常界面不会被误判。
    /// </summary>
    internal static bool UiLooksFullscreen(in RectF ui, in RectF screen)
    {
        float sw = screen.MaxX - screen.MinX, sh = screen.MaxY - screen.MinY;
        if (sw <= 0f || sh <= 0f) return false;
        return (ui.MaxX - ui.MinX) >= sw * 0.8f && (ui.MaxY - ui.MinY) >= sh * 0.8f;
    }

    /// <summary>界面的矩形（物理像素）。界面没挂 / 不可见 / 报错时是空矩形。</summary>
    private RectF UiRectPhysical()
    {
        if (!UiVisibleNow) return RectF.Empty;
        RectF r = RectF.Empty;
        if (!UiGuard("QueryBounds", () => { r = Ui.QueryBounds(); return true; }, false))
            return RectF.Empty;
        if (r.IsEmpty) return RectF.Empty;
        return new RectF
        {
            MinX = r.MinX * MainUnit, MinY = r.MinY * MainUnit,
            MaxX = r.MaxX * MainUnit, MaxY = r.MaxY * MainUnit,
        };
    }

    /// <summary>主工具条本身（不含全屏设置遮罩与弹层）的物理矩形；跟随主栏、左右对称与方向判断读它。</summary>
    private RectF MainBarRectPhysical()
    {
        if (!UiVisibleNow) return RectF.Empty;
        RectF r = RectF.Empty;
        if (!UiGuard("BarBounds", () => { r = Ui.BarBounds; return true; }, false))
            return RectF.Empty;
        return UiRectToPhysical(r);
    }

    private RectF UiRectToPhysical(RectF r)
        => r.IsEmpty ? RectF.Empty : new RectF
        {
            MinX = r.MinX * MainUnit, MinY = r.MinY * MainUnit,
            MaxX = r.MaxX * MainUnit, MaxY = r.MaxY * MainUnit,
        };

    /// <summary>主栏 + 退出尾键（不含临时弹层）的物理矩形。</summary>
    private RectF MainBarWithTailPhysical()
    {
        if (!UiVisibleNow) return RectF.Empty;
        RectF r = RectF.Empty;
        if (!UiGuard("ChromeBounds", () => { r = Ui.ChromeBounds; return true; }, false))
            return RectF.Empty;
        return UiRectToPhysical(r);
    }

    /// <summary>主栏 + 退出尾键 + 展开态二级栏（不含临时属性卡片）的物理矩形。</summary>
    private RectF MainBarWithSecondaryPhysical()
    {
        if (!UiVisibleNow) return RectF.Empty;
        RectF r = RectF.Empty;
        if (!UiGuard("BarAnchorBounds", () => { r = Ui.BarAnchorBounds; return true; }, false))
            return RectF.Empty;
        return UiRectToPhysical(r);
    }

    /// <summary>合并条 6 档位置左上角计算（物理像素）。</summary>
    private Vector2 ResolveMergedBarTopLeft(PageZoomBarPosition pos, in UiBarPlacementSpec spec,
        in RectF screen, float dpi, float mw, float mh)
    {
        float m = PptBar.EdgeMargin * dpi, w = mw * dpi, h = mh * dpi;
        float left = screen.MinX + m, right = screen.MaxX - m - w;
        float bottom = screen.MaxY - m - h;
        float centerY = (screen.MinY + screen.MaxY - h) * 0.5f;

        PageZoomBarPosition effective = pos;
        if (pos == PageZoomBarPosition.Symmetric)
        {
            bool fullOnRight = BarLayout.SymmetricFullOnRight(MainBarRectPhysical(), screen);
            effective = fullOnRight ? PageZoomBarPosition.MidRight : PageZoomBarPosition.MidLeft;
        }
        switch (effective)
        {
            case PageZoomBarPosition.BottomCenter:
                return BottomCenterMergedTopLeft(screen, MainBarWithTailPhysical(), dpi, mw, mh, m);
            case PageZoomBarPosition.BottomRight: return new Vector2(right, bottom);
            case PageZoomBarPosition.MidLeft:
            {
                float x = left;
                var mainBar = MainBarRectPhysical();
                var candidate = new RectF { MinX = x, MinY = centerY, MaxX = x + w, MaxY = centerY + h };
                if (!mainBar.IsEmpty && !UiLooksFullscreen(mainBar, screen) && RectsOverlap(candidate, mainBar))
                    x = mainBar.MaxX + 8f * dpi;
                return new Vector2(x, centerY);
            }
            case PageZoomBarPosition.MidRight:
            {
                float x = right;
                var mainBar = MainBarRectPhysical();
                var candidate = new RectF { MinX = x, MinY = centerY, MaxX = x + w, MaxY = centerY + h };
                if (!mainBar.IsEmpty && !UiLooksFullscreen(mainBar, screen) && RectsOverlap(candidate, mainBar))
                    x = mainBar.MinX - 8f * dpi - w;
                return new Vector2(x, centerY);
            }
            case PageZoomBarPosition.FollowMainBar:
            {
                var ui = MainBarRectPhysical();
                var fspec = spec.Valid && spec.FollowMainBar
                    ? spec
                    : new UiBarPlacementSpec(true, UiBarAnchor.TopLeft, 0f, 0f, UiBarItem.None, true, 0, 8f);
                if (!ui.IsEmpty && !UiLooksFullscreen(ui, screen)
                    && UiBarLayout.TryPlaceFollowingMainBar(fspec, ui, screen, mw, mh, dpi, out var tl))
                    return tl;
                return new Vector2(left, bottom);
            }
            default: return new Vector2(left, bottom);
        }
    }

    /// <summary>底中档纯几何（含与主栏避让）：横排居中贴底；主栏也在底中时自动上让到主栏上方。</summary>
    internal static Vector2 BottomCenterMergedTopLeft(in RectF screen, in RectF mainBar,
        float dpi, float mw, float mh, float m)
    {
        float w = mw * dpi, h = mh * dpi;
        float bottom = screen.MaxY - m - h;
        float cx = screen.MinX + (screen.MaxX - screen.MinX - w) * 0.5f;
        float y = bottom;
        var candidate = new RectF { MinX = cx, MinY = y, MaxX = cx + w, MaxY = y + h };
        if (!mainBar.IsEmpty && !UiLooksFullscreen(mainBar, screen) && RectsOverlap(candidate, mainBar))
        {
            float above = mainBar.MinY - 8f * dpi - h;
            if (above >= screen.MinY + m) y = above;
        }
        return new Vector2(cx, y);
    }

    /// <summary>拆分对称模式：翻页条与独立缩放条的左上角（物理像素）。</summary>
    private void ResolveSplitBarsTopLeft(in RectF screen, out Vector2 pageTL, out Vector2 zoomTL)
    {
        bool vert = PptBarVertical;
        var (pw, ph) = PptBar.MergedSize(false, vert);
        var (zw, zh) = PptBar.ZoomBarSize(vert);
        pw *= PageUnit; ph *= PageUnit;       // 两个条可以一大一小：先各自换成物理像素，下面不再乘单位
        zw *= ZoomUnit; zh *= ZoomUnit;
        float gap = 8f * PageUnit, m = PptBar.EdgeMargin * PageUnit;
        var cornerPage = new Vector2(screen.MinX + m, screen.MaxY - m - ph);
        var cornerZoom = new Vector2(screen.MaxX - m - zw, screen.MaxY - m - zh);

        // 各自成条以后，"恢复默认位置"就是回各自的角，不再去追批注栏。
        var pos = Bars.Detached ? PageZoomBarPosition.BottomCorners : BarLayout.PageBarPosition;
        if (pos == PageZoomBarPosition.FollowMainBar)
        {
            var anchor = MainBarWithTailPhysical();
            if (anchor.IsEmpty || UiLooksFullscreen(anchor, screen))
            {
                pageTL = cornerPage;
                zoomTL = cornerZoom;
                return;
            }
            if (!vert)
            {
                float cy = (anchor.MinY + anchor.MaxY - ph) * 0.5f;
                float pageX = anchor.MinX - gap - pw;
                float zoomX = anchor.MaxX + gap;
                if ((pageX >= screen.MinX + m || !BarLayout.PageBarEnabled)
                    && (!BarHasZoom || zoomX + zw <= screen.MaxX - m))
                {
                    pageTL = new Vector2(pageX, cy);
                    zoomTL = new Vector2(zoomX, (anchor.MinY + anchor.MaxY - zh) * 0.5f);
                    return;
                }
                ResolveFollowAboveSplitBars(screen, out pageTL, out zoomTL);
                return;
            }
            float cx = (anchor.MinX + anchor.MaxX - pw) * 0.5f;
            float pageY = anchor.MinY - gap - ph;
            float zoomY = anchor.MaxY + gap;
            if ((pageY >= screen.MinY + m || !BarLayout.PageBarEnabled) && (!BarHasZoom || zoomY + zh <= screen.MaxY - m))
            {
                pageTL = new Vector2(cx, pageY);
                zoomTL = new Vector2((anchor.MinX + anchor.MaxX - zw) * 0.5f, zoomY);
                return;
            }
            ResolveFollowAboveSplitBars(screen, out pageTL, out zoomTL);
            return;
        }
        if (pos == PageZoomBarPosition.FollowAbove)
        {
            ResolveFollowAboveSplitBars(screen, out pageTL, out zoomTL);
            return;
        }
        pageTL = cornerPage;
        zoomTL = cornerZoom;
    }

    /// <summary>「主栏上方 / 内侧」拆分布局：含展开态二级栏让位（不读临时属性卡片）。</summary>
    private void ResolveFollowAboveSplitBars(in RectF screen, out Vector2 pageTL, out Vector2 zoomTL)
    {
        bool vert = PptBarVertical;
        var (pw, ph) = PptBar.MergedSize(false, vert);
        var (zw, zh) = PptBar.ZoomBarSize(vert);
        pw *= PageUnit; ph *= PageUnit;       // 两个条可以一大一小：先各自换成物理像素，下面不再乘单位
        zw *= ZoomUnit; zh *= ZoomUnit;
        float gap = 8f * PageUnit, m = PptBar.EdgeMargin * PageUnit;
        pageTL = new Vector2(screen.MinX + m, screen.MaxY - m - ph);
        zoomTL = new Vector2(screen.MaxX - m - zw, screen.MaxY - m - zh);

        var anchor = MainBarWithSecondaryPhysical();
        if (anchor.IsEmpty || UiLooksFullscreen(anchor, screen)) return;

        if (!BarLayout.PageBarEnabled) { pw = ph = 0f; gap = 0f; }   // 只剩缩放条：不给翻页条留空位
        bool hasZoom = BarHasZoom;
        if (!vert)
        {
            bool lowerHalf = (anchor.MinY + anchor.MaxY) * 0.5f >= (screen.MinY + screen.MaxY) * 0.5f;
            float y = lowerHalf ? anchor.MinY - gap - ph : anchor.MaxY + gap;
            float zy = lowerHalf ? anchor.MinY - gap - zh : y;
            if (hasZoom)
            {
                float needW = pw + zw + gap;
                float pageX, zoomX;
                if (anchor.MaxX - anchor.MinX >= needW)
                {
                    pageX = anchor.MinX;
                    zoomX = anchor.MaxX - zw;
                }
                else
                {
                    float startX = (anchor.MinX + anchor.MaxX - pw - zw - gap) * 0.5f;
                    pageX = startX;
                    zoomX = startX + pw + gap;
                }
                pageTL = new Vector2(pageX, y);
                zoomTL = new Vector2(zoomX, zy);
            }
            else
            {
                pageTL = new Vector2((anchor.MinX + anchor.MaxX - pw) * 0.5f, y);
                zoomTL = new Vector2(pageTL.X + pw + gap, zy);
            }
            return;
        }
        bool leftHalf = (anchor.MinX + anchor.MaxX) * 0.5f < (screen.MinX + screen.MaxX) * 0.5f;
        float x = leftHalf ? anchor.MaxX + gap : anchor.MinX - gap - pw;
        float zx = leftHalf ? x : anchor.MinX - gap - zw;
        if (hasZoom)
        {
            float totalH = ph + gap + zh;
            float pageY, zoomY;
            if (anchor.MaxY - anchor.MinY >= totalH)
            {
                pageY = anchor.MinY;
                zoomY = anchor.MaxY - zh;
            }
            else
            {
                float startY = (anchor.MinY + anchor.MaxY - totalH) * 0.5f;
                pageY = startY;
                zoomY = startY + ph + gap;
            }
            pageTL = new Vector2(x, pageY);
            zoomTL = new Vector2(zx, zoomY);
        }
        else
        {
            float pageY = (anchor.MinY + anchor.MaxY - ph) * 0.5f;
            pageTL = new Vector2(x, pageY);
            zoomTL = new Vector2(zx, pageY + ph + gap);
        }
    }

    internal RectF PptBarRect()
    {
        var screen = ScreenRectPhysical();
        float dpi = PageUnit;
        bool hasZoom = PageBarHasInlineZoom;
        bool vertical = PptBarVertical;
        var (mw, mh) = PptBar.MergedSize(hasZoom, vertical);
        var spec = ActivePageBarSpec();

        if (BarSplitMode && !BarLayout.PptBarPinned)
        {
            ResolveSplitBarsTopLeft(screen, out var pageTL, out _);
            var pp = PptBar.ClampMergedTopLeft(pageTL.X, pageTL.Y, screen, dpi, hasZoom, vertical);
            _pptBarX = pp.X; _pptBarY = pp.Y;
            return PptBar.MergedRectAt(pp.X, pp.Y, dpi, hasZoom, vertical);
        }

        if ((BarLayout.PageBarPositionExplicit
             || BarLayout.PageBarPosition != PageZoomBarPosition.BottomLeft)
            && !BarLayout.PptBarPinned)
        {
            var tl = ResolveMergedBarTopLeft(BarLayout.PageBarPosition, spec, screen, dpi, mw, mh);
            var pp = PptBar.ClampMergedTopLeft(tl.X, tl.Y, screen, dpi, hasZoom, vertical);
            _pptBarX = pp.X; _pptBarY = pp.Y;
            return PptBar.MergedRectAt(pp.X, pp.Y, dpi, hasZoom, vertical);
        }

        bool focus = PptFocusBar;
        if (spec.Valid && spec.FollowMainBar && !BarLayout.PptBarPinned)
        {
            var ui = MainBarRectPhysical();
            if (!ui.IsEmpty && !UiLooksFullscreen(ui, screen)
                && UiBarLayout.TryPlaceFollowingMainBar(spec, ui, screen, mw, mh, dpi, out var tl))
            {
                var fp = PptBar.ClampMergedTopLeft(tl.X, tl.Y, screen, dpi, hasZoom, vertical);
                _pptBarX = fp.X; _pptBarY = fp.Y;
                BarLayout.NotePptAuto(spec, focus);
                return PptBar.MergedRectAt(fp.X, fp.Y, dpi, hasZoom, vertical);
            }
            _pptBarX = float.NaN; _pptBarY = float.NaN;
        }

        bool first = float.IsNaN(_pptBarX);
        if (!first && !BarLayout.PptBarPinned
            && (!BarLayout.PptAutoUsed || BarLayout.PptAutoFocus != focus
                || !BarLayout.PptAutoSpec.SameAnchor(spec)))
        {
            _pptBarX = float.NaN; _pptBarY = float.NaN;
            first = true;
        }
        if (first)
        {
            var d = PptBar.DefaultTopLeft(screen, dpi);
            if (spec.Valid && UiBarLayout.TryPlaceTopLeft(spec.Anchor, spec.OffsetX, spec.OffsetY,
                    screen, mw, mh, dpi, out var tl))
                d = tl;
            _pptBarX = d.X; _pptBarY = d.Y;
            BarLayout.NotePptAuto(spec, focus);
        }
        var p = PptBar.ClampMergedTopLeft(_pptBarX, _pptBarY, screen, dpi, hasZoom, vertical,
            BarLayout.PptBarPinned ? 0f : PptBar.EdgeMargin);      // 老师要贴到最底边就让他贴

        if (first)
        {
            var ui = UiRectPhysical();
            if (!ui.IsEmpty && !UiLooksFullscreen(ui, screen)
                && RectsOverlap(PptBar.MergedRectAt(p.X, p.Y, dpi, hasZoom, vertical), ui))
            {
                float above = ui.MinY - 8f * dpi - mh * dpi;
                p = PptBar.ClampMergedTopLeft(p.X, above, screen, dpi, hasZoom, vertical);
            }
        }

        // 老师定下的位置不许被夹取改写：条临时变宽、换到小屏再换回来，原位置还得在。
        if (!BarLayout.PptBarPinned) { _pptBarX = p.X; _pptBarY = p.Y; }
        return PptBar.MergedRectAt(p.X, p.Y, dpi, hasZoom, vertical);
    }

    /// <summary>拆分模式下的独立缩放条矩形（未拆分时兼容返回合并条矩形）。</summary>
    internal RectF DocZoomBarRect()
    {
        if (!DocZoomBar) return PptBarRect();
        var screen = ScreenRectPhysical();
        float dpi = ZoomUnit;
        bool vertical = DocZoomBarVertical;
        Vector2 at;
        if (!BarLayout.DocZoomBarPinned || float.IsNaN(_docZoomBar.X) || float.IsNaN(_docZoomBar.Y))
        {
            Vector2 zoomTL;
            if (BarSplitMode) ResolveSplitBarsTopLeft(screen, out _, out zoomTL);
            else
            {
                // 翻页条关着、只留缩放条：放在合并条原来的位置。
                var (zw, zh) = PptBar.ZoomBarSize(vertical);
                zoomTL = ResolveMergedBarTopLeft(BarLayout.PageBarPosition, ActivePageBarSpec(), screen, dpi, zw, zh);
            }
            at = PptBar.ClampZoomBarTopLeft(zoomTL.X, zoomTL.Y, screen, dpi, vertical);
            _docZoomBar.X = at.X; _docZoomBar.Y = at.Y;
        }
        else at = PptBar.ClampZoomBarTopLeft(_docZoomBar.X, _docZoomBar.Y, screen, dpi, vertical, 0f);
        var rect = PptBar.ZoomBarRectAt(at.X, at.Y, dpi, vertical);
        // 翻页条会跟着主栏挪、也能被拖走，压到缩放条上时缩放条让开（正拿在手里拖的时候不抢）。
        // 只改这一次画在哪，不动老师拖好的位置：翻页条挪开就自己回去。
        // 各自成条以后位置全听老师的，叠着也不许自己跑。
        if (Bars.Detached) return rect;
        if (PageBarVisible && !_docZoomBar.Dragging && !PptBarDragging)
            rect = PptBar.KeepClear(rect, PptBarRect(), screen, dpi);
        else if (!PageBarVisible && !BarLayout.DocZoomBarPinned && !_docZoomBar.Dragging)
        {
            var main = MainBarRectPhysical();
            if (!UiLooksFullscreen(main, screen)) rect = PptBar.KeepClear(rect, main, screen, dpi);
        }
        return rect;
    }

    /// <summary>缩放条正在被拖动（绘制据此把整条描边变强调色）。</summary>
    internal bool DocZoomBarDragging => _docZoomBar.Dragging;

    /// <summary>
    /// 页码条这一组浮层的外接矩形（脏区用）：条 + 缩放条 + 页号面板 + 菜单 + 白板背景浮层。
    /// 抽出来是为了让「白板背景…」也进脏区——2026-12-11 用户截图里它只上屏了和菜单重叠的一小条。
    /// 返回**物理屏幕坐标**；调用方再转窗口坐标。
    /// </summary>
    internal RectF PptChromeBounds()
    {
        var cur = RectF.Empty;
        if (!AnyPageBarVisible) return cur;
        if (PageBarVisible) cur = PptBarRect();
        if (DocZoomBar) cur.Add(DocZoomBarRect());
        if (PptPagePanelOpen) { PptPanelRect(out var pp); cur.Add(pp.MinX, pp.MinY); cur.Add(pp.MaxX, pp.MaxY); }
        if ((!BoardOn && PptMode && PptHintVisible) || PptMenuOpen)
        { PptMenuRect(out var pm); cur.Add(pm.MinX, pm.MinY); cur.Add(pm.MaxX, pm.MaxY); }
        if (PptMenuOpen && PptBoardBgOpen)
        { PptBoardBgRect(out var bg); cur.Add(bg.MinX, bg.MinY); cur.Add(bg.MaxX, bg.MaxY); }
        if (PptMenuOpen && PptHistoryOpen)
        { PptHistoryRect(out var hr); cur.Add(hr.MinX, hr.MinY); cur.Add(hr.MaxX, hr.MaxY); }
        if (PptZoomMenuOpen)
        { PptZoomMenuRect(out var zm); cur.Add(zm.MinX, zm.MinY); cur.Add(zm.MaxX, zm.MaxY); }
        return cur;
    }

    /// <summary>菜单矩形。</summary>
    internal void PptMenuRect(out RectF rect)
        => rect = PptBar.MenuRect(PptBarRect(), PptMenuItemCount, PageUnit, ScreenRectPhysical());

    /// <summary>缩放档位浮层矩形（点百分比格弹出来那张；拆分时锚独立缩放条，否则锚合并条）。</summary>
    internal void PptZoomMenuRect(out RectF rect)
        => rect = PptBar.ZoomMenuRect(DocZoomBar ? DocZoomBarRect() : PptBarRect(), BarZoomPresetCount,
            DocZoomBar ? ZoomUnit : PageUnit, ScreenRectPhysical());

    /// <summary>缩放档位浮层第 <paramref name="index"/> 行（绘制 / 命中 / 悬停读同一份）。</summary>
    internal void PptZoomMenuItemRectAt(int index, out RectF rect)
    {
        PptZoomMenuRect(out var menu);
        rect = PptBar.ZoomMenuItemRect(menu, index, DocZoomBar ? ZoomUnit : PageUnit);
    }

    /// <summary>菜单里第 <paramref name="index"/> 行的矩形。**绘制、命中、悬停都读它**
    /// （三处各算一遍的话迟早差几个像素——"看得见却点不中"就是这么来的）。</summary>
    internal void PptMenuItemRectAt(int index, out RectF rect)
    {
        PptMenuRect(out var menu);
        rect = PptBar.MenuItemRect(menu, index, PageUnit);
    }

    // ---- 白板背景二级浮层（2026-12-10）--------------------------------------
    //
    // 白板 ☰ 里的「白板背景…」点开这张小卡：6 个板色 3×2 + 4 档底纹。
    // 它**挂在菜单旁边**（菜单在屏幕右半就开在左边，反之亦然），
    // 不改变主菜单"纯文字"的结构，也不会把菜单撑高。

    private const float BoardBgW = 200f;
    private const float BoardBgH = 326f;
    private const float BoardBgGap = 8f;
    private const float BoardBgPad = 12f;
    private const float BoardBgColorCell = 44f;
    private const float BoardBgColorGap = 6f;
    private const float BoardBgPatternW = 38f;   // 4 档要塞进 200 宽的面板（原 48 只够 3 档）
    private const float BoardBgPatternH = 36f;
    private const float BoardBgPatternGap = 6f;
    private const float BoardBgChoiceW = 32f;
    private const float BoardBgChoiceH = 30f;
    private const float BoardBgChoiceGap = 4f;

    /// <summary>不透明度 5 档（引擎范围 0.35~1.0；0.40 是给"最透"留的整档）。</summary>
    private static readonly float[] BoardBgOpacities = { 1f, 0.85f, 0.70f, 0.55f, 0.40f };
    /// <summary>底纹间距 5 档（和旧色带的 20/30/40/64/96 一致）。</summary>
    private static readonly float[] BoardBgSteps = { 20f, 30f, 40f, 64f, 96f };

    /// <summary>二级浮层矩形（菜单旁边，夹进屏幕）。</summary>
    internal void PptBoardBgRect(out RectF rect)
    {
        PptMenuRect(out var menu);
        float dpi = PageUnit, w = BoardBgW * dpi, h = BoardBgH * dpi, gap = BoardBgGap * dpi;
        var screen = ScreenRectPhysical();
        bool menuInRightHalf = (menu.MinX + menu.MaxX) * 0.5f > (screen.MinX + screen.MaxX) * 0.5f;
        float x = menuInRightHalf ? menu.MinX - gap - w : menu.MaxX + gap;
        // 底边和菜单对齐：浮层比菜单高时向上长，不会压到下面的条。
        float y = menu.MaxY - h;
        float m = PptBar.MenuMargin * dpi;
        float minX = screen.MinX + m, maxX = screen.MaxX - m - w;
        if (maxX < minX) maxX = minX;
        x = Math.Clamp(x, minX, maxX);
        float minY = screen.MinY + m, maxY = screen.MaxY - m - h;
        if (maxY < minY) maxY = minY;
        y = Math.Clamp(y, minY, maxY);
        rect = new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    /// <summary>6 个板色格（3×2，44 见方）。</summary>
    internal void PptBoardBgColorRectAt(int index, out RectF rect)
    {
        PptBoardBgRect(out var bg);
        float dpi = PageUnit;
        float cell = BoardBgColorCell * dpi, gap = BoardBgColorGap * dpi;
        float gridW = cell * 3f + gap * 2f;
        float left = (bg.MinX + bg.MaxX) * 0.5f - gridW * 0.5f;
        int col = index % 3, row = index / 3;
        float x = left + col * (cell + gap);
        float y = bg.MinY + 30f * dpi + row * (cell + gap);
        rect = new RectF { MinX = x, MinY = y, MaxX = x + cell, MaxY = y + cell };
    }

    /// <summary>4 档底纹格（空白 / 横线 / 网格 / 点阵）。</summary>
    internal void PptBoardBgPatternRectAt(int index, out RectF rect)
    {
        PptBoardBgRect(out var bg);
        float dpi = PageUnit;
        float w = BoardBgPatternW * dpi, h = BoardBgPatternH * dpi, gap = BoardBgPatternGap * dpi;
        float rowW = w * 4f + gap * 3f;
        float left = (bg.MinX + bg.MaxX) * 0.5f - rowW * 0.5f;
        float x = left + index * (w + gap);
        float y = bg.MinY + 152f * dpi;
        rect = new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    /// <summary>第 i 个不透明度档（100 / 85 / 70 / 55 / 40%）。</summary>
    internal void PptBoardBgOpacityRectAt(int index, out RectF rect)
    {
        PptBoardBgRect(out var bg);
        float dpi = PageUnit;
        float w = BoardBgChoiceW * dpi, h = BoardBgChoiceH * dpi, gap = BoardBgChoiceGap * dpi;
        float rowW = w * 5f + gap * 4f;
        float left = (bg.MinX + bg.MaxX) * 0.5f - rowW * 0.5f;
        float x = left + index * (w + gap);
        float y = bg.MinY + 216f * dpi;
        rect = new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    /// <summary>第 i 个底纹间距档（20 / 30 / 40 / 64 / 96）。</summary>
    internal void PptBoardBgSpacingRectAt(int index, out RectF rect)
    {
        PptBoardBgRect(out var bg);
        float dpi = PageUnit;
        float w = BoardBgChoiceW * dpi, h = BoardBgChoiceH * dpi, gap = BoardBgChoiceGap * dpi;
        float rowW = w * 5f + gap * 4f;
        float left = (bg.MinX + bg.MaxX) * 0.5f - rowW * 0.5f;
        float x = left + index * (w + gap);
        float y = bg.MinY + 280f * dpi;
        rect = new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    /// <summary>这一档底纹在浮层里是不是选中（空白=0 / 横线=2 / 网格=1 / 点阵=3）。</summary>
    internal bool PptBoardBgPatternChecked(int index)
        => BoardPattern == (index == 0 ? 0 : index == 1 ? 2 : index == 2 ? 1 : 3);

    private static int NearestBoardBgIndex(float[] values, float v)
    {
        int best = 0;
        float bestD = float.MaxValue;
        for (int i = 0; i < values.Length; i++)
        {
            float d = MathF.Abs(values[i] - v);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    /// <summary>当前不透明度离哪一档最近（实际值可以不是整档，画面上亮最近那档）。</summary>
    internal bool PptBoardBgOpacityChecked(int index)
        => index == NearestBoardBgIndex(BoardBgOpacities, BoardOpacity);

    /// <summary>当前底纹间距离哪一档最近。</summary>
    internal bool PptBoardBgSpacingChecked(int index)
        => index == NearestBoardBgIndex(BoardBgSteps, BoardPatternStepLogical);

    /// <summary>点二级浮层：命中色块 / 底纹就应用；点空白吃掉；点外面收起并放行。</summary>
    private bool PptBoardBgPress(float x, float y)
    {
        PptBoardBgRect(out var bg);
        if (!bg.Contains(x, y)) return false;   // 点外面交给主菜单/画布处理（二级浮层由菜单开合兜底）
        for (int i = 0; i < InkPalette.BoardPresets.Length; i++)
        {
            PptBoardBgColorRectAt(i, out var r);
            if (!r.Contains(x, y)) continue;
            SetBoardColorFromUi(InkPalette.BoardPresets[i].Color);
            _dirty = true;
            return true;
        }
        for (int i = 0; i < 4; i++)
        {
            PptBoardBgPatternRectAt(i, out var r);
            if (!r.Contains(x, y)) continue;
            int pattern = i == 0 ? 0 : i == 1 ? 2 : i == 2 ? 1 : 3;   // 空白 / 横线 / 网格 / 点阵
            SetBoardPatternFromUi(pattern, BoardPatternStepLogical);
            _dirty = true;
            return true;
        }
        for (int i = 0; i < BoardBgOpacities.Length; i++)
        {
            PptBoardBgOpacityRectAt(i, out var r);
            if (!r.Contains(x, y)) continue;
            SetBoardOpacityFromUi(BoardBgOpacities[i]);
            _dirty = true;
            return true;
        }
        for (int i = 0; i < BoardBgSteps.Length; i++)
        {
            PptBoardBgSpacingRectAt(i, out var r);
            if (!r.Contains(x, y)) continue;
            SetBoardPatternFromUi(BoardPattern, BoardBgSteps[i]);
            _dirty = true;
            return true;
        }
        return true;
    }

    /// <summary>页号面板矩形（点页码弹出来的那张）。</summary>
    internal void PptPanelRect(out RectF rect)
        => rect = PptBar.PanelRect(PptBarRect(), Math.Max(1, BarTotal), PageUnit, ScreenRectPhysical());

    /// <summary>面板里第 <paramref name="index"/> 个格子的矩形（index 从 0 起 = 第 1 页）。</summary>
    internal void PptPanelCellRectAt(int index, out RectF rect)
    {
        PptPanelRect(out var panel);
        rect = PptBar.CellRect(panel, index, PageUnit);
    }

    /// <summary>这一块归不归底部那两条（**穿透豁免**与命中都要用同一份判据——
    /// "看得见的一块"和"点得到的一块"必须是同一个）。PPT 放映 / 白板 / 文档共用这一条。</summary>
    // ---- PPT 历史墨迹二级浮层 -----------------------------------------------

    private const float PptHistoryW = 228f;
    private const float PptHistoryHeaderH = 30f;
    private const float PptHistoryRowH = 34f;
    private const float PptHistoryPad = 8f;

    internal void PptHistoryRect(out RectF rect)
    {
        PptMenuRect(out var menu);
        float dpi = PageUnit;
        int rows = Math.Max(1, PptHistoryVisibleCount);
        float w = PptHistoryW * dpi;
        float h = (PptHistoryHeaderH + rows * PptHistoryRowH + PptHistoryPad) * dpi;
        float gap = BoardBgGap * dpi;
        var screen = ScreenRectPhysical();
        bool menuInRightHalf = (menu.MinX + menu.MaxX) * 0.5f > (screen.MinX + screen.MaxX) * 0.5f;
        float x = menuInRightHalf ? menu.MinX - gap - w : menu.MaxX + gap;
        float y = menu.MaxY - h;
        float m = PptBar.MenuMargin * dpi;
        float minX = screen.MinX + m, maxX = Math.Max(minX, screen.MaxX - m - w);
        float minY = screen.MinY + m, maxY = Math.Max(minY, screen.MaxY - m - h);
        rect = new RectF
        {
            MinX = Math.Clamp(x, minX, maxX),
            MinY = Math.Clamp(y, minY, maxY),
            MaxX = Math.Clamp(x, minX, maxX) + w,
            MaxY = Math.Clamp(y, minY, maxY) + h,
        };
    }

    internal void PptHistoryItemRectAt(int index, out RectF rect)
    {
        PptHistoryRect(out var panel);
        float dpi = PageUnit;
        float y = panel.MinY + PptHistoryHeaderH * dpi + index * PptHistoryRowH * dpi;
        rect = new RectF
        {
            MinX = panel.MinX + 4f * dpi,
            MinY = y,
            MaxX = panel.MaxX - 4f * dpi,
            MaxY = y + PptHistoryRowH * dpi,
        };
    }

    private bool PptHistoryPress(float x, float y)
    {
        PptHistoryRect(out var panel);
        if (!panel.Contains(x, y)) return false;
        int count = PptHistoryVisibleCount;
        for (int i = 0; i < count; i++)
        {
            PptHistoryItemRectAt(i, out var row);
            if (!row.Contains(x, y)) continue;
            var info = PptHistorySessionAt(i);
            if (info != null)
            {
                if (!PptMode && DocView.IsOpen) LoadDocHistorySession(info);
                else LoadPptHistorySession(info);
            }
            PptHistoryOpen = false;
            PptMenuOpen = false;
            PptClearConfirm = false;
            _dirty = true;
            return true;
        }
        return true;
    }

    internal void RefreshPptHistoryList()
    {
        if (!PptMode || !PptKeyOnDisk) { _pptState.Sessions = new List<PptSessionStore.SessionInfo>(); return; }
        // 若活动目录有尚未归档的历史墨迹（例如之前版本保存的），归档但不清根目录，让列表中能直接看到
        if (!_pptState.AutoRestoreThisSession)
            PptSessionStore.ArchiveActiveRootIfNeeded(_pptKey, _pptState.SlideMap, clearRoot: false);
        _pptState.Sessions = PptSessionStore.ListSessions(_pptKey);
        if (!string.IsNullOrEmpty(_pptState.CopyCandidateKey)
            && PptKeyHasInk(_pptState.CopyCandidateKey))
        {
            _pptState.Sessions.Insert(0, new PptSessionStore.SessionInfo
            {
                Id = "copy:" + _pptState.CopyCandidateKey,
                TimeOverride = $"原件·{_pptState.CopyCandidateName}",
                DetailOverride = "复制导入原件板书",
            });
        }
    }

    /// <summary>手动加载某一次历史墨迹场次到当前 PPT 各页槽（仅在老师主动选择时触发）。</summary>
    internal bool LoadPptHistorySession(PptSessionStore.SessionInfo info)
    {
        if (info == null || !PptKeyOnDisk) return false;
        if (info.Id != null && info.Id.StartsWith("copy:", StringComparison.Ordinal))
            return ImportPptCopyCandidate(info.Id.Substring("copy:".Length));
        var pages = PptSessionStore.LoadSessionPages(_pptKey, info.Id);
        if (pages.Count == 0)
        {
            ShowToast("该次历史墨迹为空或已失效", 3000);
            return false;
        }
        ClearPptPageSlots();
        int loadedPages = 0;
        foreach (var kv in pages)
        {
            if (!InkDocument.IsPptPageKey(kv.Key)) continue;
            try
            {
                var strokes = InkSerializer.LoadStrokes(kv.Value, out int maxId);
                Doc.LoadPageContent(kv.Key, strokes, maxId);
                _pptLoadedPages.Add(kv.Key);
                loadedPages++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PPT 历史] 读取页 {kv.Key} 失败：{ex.Message}");
            }
        }
        Doc.InvalidateAll();
        _dirty = true;
        ShowToast($"已加载历史墨迹（{info.TimeLabel}，{loadedPages} 页）", 3500);
        Console.WriteLine($"[PPT 历史] 手动加载场次 {info.Id}：{loadedPages} 页");
        return loadedPages > 0;
    }

    internal bool PptBarContains(float x, float y)
    {
        if (!AnyPageBarVisible) return false;
        if (PageBarVisible && PptBarRect().Contains(x, y)) return true;
        if (DocZoomBar && DocZoomBarRect().Contains(x, y)) return true;
        if (PptMenuOpen) { PptMenuRect(out var menu); if (menu.Contains(x, y)) return true; }
        if (PptMenuOpen && PptBoardBgOpen) { PptBoardBgRect(out var bg); if (bg.Contains(x, y)) return true; }
        if (PptMenuOpen && PptHistoryOpen) { PptHistoryRect(out var hr); if (hr.Contains(x, y)) return true; }
        if (PptPagePanelOpen) { PptPanelRect(out var panel); if (panel.Contains(x, y)) return true; }
        if (PptZoomMenuOpen) { PptZoomMenuRect(out var zm); if (zm.Contains(x, y)) return true; }
        return false;
    }

    /// <summary>合并条的命中判据。引擎里所有 <see cref="PptBar.MergedZoneAt"/> 都从这里走。</summary>
    private PptBarZone BarZoneAt(float x, float y)
        => PageBarVisible
            ? PptBar.MergedZoneAt(PptBarRect(), x, y, PageUnit, PageBarHasInlineZoom, PptBarVertical) : PptBarZone.None;

    /// <summary>缩放条的命中判据（未显示独立缩放条时一律 None）。</summary>
    private PptBarZone ZoomBarZoneAt(float x, float y)
        => DocZoomBar ? PptBar.ZoomBarZoneAt(DocZoomBarRect(), x, y, ZoomUnit, DocZoomBarVertical) : PptBarZone.None;

    /// <summary>
    /// 按下：**返回 true = 这一下归它**（引擎不再当笔画处理）。
    ///
    /// 判定顺序（两条条 ＋ 三层浮层，写死在这里）：
    ///   ① 缩放浮层 → 菜单 → 面板（先问最上面那几层浮层）；
    ///   ② 翻页条：箭头**按下即翻页**、☰ **按下即开 / 收菜单**、页码格先只记录；
    ///   ③ 缩放宽条：− / ＋ **按下即一档**、百分比格先只记录（单击开浮层 / 拖动挪条）。
    /// 两条条不重叠（几何见 <see cref="DocZoomBarRect"/>），所以先后问不影响判定。
    /// </summary>
    internal bool PptBarPointerDown(float x, float y)
    {
        if (BarsMovable && BarGripDown(x, y)) return true;      // 摆条时：角上的圆点、侧边条
        if (!AnyPageBarVisible) return false;
        if (PptBarContains(x, y)) PageBarFade.Host.NotifyInteraction(NowMs, fromTap: true);
        if (BarsMovable)
        {
            var previewBar = PptBarRect();
            if (PageBarVisible && previewBar.Contains(x, y))
            {
                _pptPressX = x; _pptPressY = y;
                _pptPressed = true;
                _pptZoomPressed = BarZoneAt(x, y) == PptBarZone.ZoomPct;
                _dirty = true;
                return true;
            }
            return DocZoomBarPress(x, y);
        }
        if (PptZoomMenuOpen && ZoomMenuPress(x, y)) return true;
        if (PptMenuOpen && PptBoardBgOpen && PptBoardBgPress(x, y)) return true;
        if (PptMenuOpen && PptHistoryOpen && PptHistoryPress(x, y)) return true;
        if (PptMenuOpen && MainMenuPress(x, y)) return true;
        if (PptPagePanelOpen && PagePanelPress(x, y)) return true;
        if (DocBarPress(x, y)) return true;
        return DocZoomBarPress(x, y);
    }

    /// <summary>缩放浮层开着：命中项就执行并收起；点外面收起；点回百分比格 = 再点一次收起。</summary>
    private bool ZoomMenuPress(float x, float y)
    {
        for (int i = 0; i < BarZoomPresetCount; i++)
        {
            PptZoomMenuItemRectAt(i, out var item);
            if (!item.Contains(x, y)) continue;
            RunBarZoomPreset(i);
            PptZoomMenuOpen = false;
            _dirty = true;
            return true;
        }
        PptZoomMenuOpen = false;
        _dirty = true;
        return BarZoneAt(x, y) == PptBarZone.ZoomPct || ZoomBarZoneAt(x, y) == PptBarZone.ZoomPct;
    }

    /// <summary>菜单开着：命中项执行并吃掉；点外面先收起（这一下照常往下走）。</summary>
    private bool MainMenuPress(float x, float y)
    {
        for (int i = 0; i < PptMenuItemCount; i++)
        {
            PptMenuItemRectAt(i, out var item);
            if (!item.Contains(x, y)) continue;
            // 置灰的项：**这一下吃掉，但不执行**（菜单留着，右侧"0 笔"就是原因）
            if (PptMenuItemEnabled(i)) RunPptMenuItem(i);
            _dirty = true;
            return true;
        }
        PptMenuOpen = false;
        PptHistoryOpen = false;
        PptClearConfirm = false;               // 菜单关了，"等确认"也一起放掉
        _dirty = true;
        // 点回页码格 / ☰ = "再点一次收起"：吃掉它，别再打开（不收就成了点不掉的鬼打墙）。
        var z = BarZoneAt(x, y);
        return z is PptBarZone.Page or PptBarZone.Menu;
    }

    /// <summary>页号面板开着：格子跳页（面板留着）；面板里的空白吃掉；点外面先收起。</summary>
    private bool PagePanelPress(float x, float y)
    {
        PptPanelRect(out var panel);
        if (panel.Contains(x, y))
        {
            int total = Math.Max(1, BarTotal);
            for (int i = 0; i < total; i++)
            {
                PptPanelCellRectAt(i, out var cell);
                if (!cell.Contains(x, y)) continue;
                int page = i + 1;
                if (page != BarPageNow) BarGoto(page);   // 文档：跳页顶；PPT：命令它跳页
                // **跳完不关面板**（2026-10-09 用户定）：点错了可以接着点下一格；
                // 高亮每帧读 BarPageNow、自己会跟过去。只有点"别的地方"才收。
                _dirty = true;
                return true;
            }
            return true;                       // 面板里的空白：吃掉，别穿透到画布
        }
        PptPagePanelOpen = false;
        _dirty = true;
        // 点回页码格 = 收起但不重开（同菜单那一条）。
        return BarZoneAt(x, y) == PptBarZone.Page;
    }

    /// <summary>合并条七格；分隔带不是热区，但必须吃掉（漏下去就变成画布上的一笔）。</summary>
    private bool DocBarPress(float x, float y)
    {
        if (!PageBarVisible) return false;
        var bar = PptBarRect();
        var zone = BarZoneAt(x, y);
        if (zone == PptBarZone.None) return bar.Contains(x, y);
        if (zone == PptBarZone.LeftArrow) { BarPrev(); return true; }
        if (zone == PptBarZone.RightArrow) { BarNext(); return true; }
        if (zone == PptBarZone.Focus) { ToggleFocus(); return true; }
        if (zone == PptBarZone.ZoomOut) { BarZoomOut(); return true; }
        if (zone == PptBarZone.ZoomIn) { BarZoomIn(); return true; }
        if (zone == PptBarZone.Menu)
        {
            // 三层浮层**不并存**：开菜单就把另外两层收掉（每颗键各管一层）。
            PptMenuOpen = true;
            PptBoardBgOpen = false;      // 新开菜单 = 二级浮层先收起
            PptHistoryOpen = false;
            if (PptMode && !BoardOn) RefreshPptHistoryList();
        else if (!BoardOn && DocView.IsOpen) RefreshDocHistoryList();
            PptPagePanelOpen = false;
            PptZoomMenuOpen = false;
            PptClearConfirm = false;
            _dirty = true;
            Console.WriteLine($"[{(BoardOn ? "白板" : PptMode ? "PPT" : "文档")}] 菜单打开（共 {BarTotal} 页）");
            return true;
        }
        // 页码格 / 百分比格：**先只记录，松手再决定**——松手还在这一格里 = 开面板 / 缩放浮层，
        // 滑出去了 = 不算（见 PptBarPointerUp）。
        _pptPressX = x; _pptPressY = y;
        _pptPressed = true;
        _pptZoomPressed = zone == PptBarZone.ZoomPct;
        _dirty = true;
        return true;
    }

    /// <summary>缩放条的三格：− / ＋ 按下即一档；百分比格先记录，松手还在格里才开浮层。</summary>
    private bool DocZoomBarPress(float x, float y)
    {
        if (!DocZoomBar) return false;
        if (BarsMovable)
        {
            var previewBar = DocZoomBarRect();
            if (!previewBar.Contains(x, y)) return false;
            _docZoomBar.PressX = x; _docZoomBar.PressY = y;
            _docZoomBar.Pressed = true;
            _dirty = true;
            return true;
        }
        var bar = DocZoomBarRect();
        var zone = PptBar.ZoomBarZoneAt(bar, x, y, ZoomUnit, DocZoomBarVertical);
        if (zone == PptBarZone.ZoomOut) { if (BarZoomOutEnabled) BarZoomOut(); return true; }
        if (zone == PptBarZone.ZoomIn) { if (BarZoomInEnabled) BarZoomIn(); return true; }
        if (zone != PptBarZone.ZoomPct) return bar.Contains(x, y);
        _docZoomBar.PressX = x; _docZoomBar.PressY = y;
        _docZoomBar.Pressed = true;
        _dirty = true;
        return true;
    }

    /// <summary>移动：返回 true = 这一下归它（拖动中 / 悬停在条上）。</summary>
    internal bool PptBarPointerMove(float x, float y)
    {
        if (Bars.Grip.Active) { BarGripMove(x, y); return true; }
        if (!AnyPageBarVisible) return false;

        // ---- 设置页里摆条 / 默认未锁定时直接拖：按下之后移动够了 = 拖走，不用先长按。
        // 开了「上课时锁定条位置」后平时不拖：手滑出页码格再松手 = 这一下不算，
        // 滑一滑又回到格里 = 照常开面板（见 PptBarPointerUp 里按松手位置判）。
        float moved = Math.Abs(x - _pptPressX) + Math.Abs(y - _pptPressY);
        if (CanDragBarNow && _pptPressed && !PptBarDragging && moved > PptBar.DragSlop * DpiScale)
        {
            // 拖起来了就不再是"单击"：把按下标记清掉（松手时不会再弹面板）。
            bool onZoom = _pptZoomPressed;
            _pptPressed = false;
            _pptZoomPressed = false;
            // 还焊在一起时，抓哪一半就只挪哪一半：从这一刻起翻页条和放大条各归各。
            if (PageBarHasInlineZoom && DetachBars() && onZoom)
            {
                _docZoomBar.PressX = _pptPressX; _docZoomBar.PressY = _pptPressY;
                _docZoomBar.Pressed = true;
                return DocZoomBarDrag(x, y);
            }
            PptBarDragging = true;
            // 抓起那一刻记下"指针相对条左上角的偏移"：拖动时条才抓在指针原来按的那个点上
            var b0 = PptBarRect();
            _pptGrabDX = _pptPressX - b0.MinX;
            _pptGrabDY = _pptPressY - b0.MinY;
            // 从这一刻起位置归手指：不先认下来，底角对称 / 主栏两侧这些布局每帧都会把它摆回去，第一次怎么拖都不动。
            BarLayout.PptBarPinned = true;
        }

        // ---- 拖动中：条跟着指针走 ----
        if (PptBarDragging)
        {
            var sp = PptBar.ClampMergedTopLeft(x - _pptGrabDX, y - _pptGrabDY, ScreenRectPhysical(),
                PageUnit, PageBarHasInlineZoom, PptBarVertical, 0f);
            _pptBarX = sp.X; _pptBarY = sp.Y;
            _dirty = true;
            return true;                           // 拖动中吃掉所有移动，别去落墨
        }

        // ---- 缩放条：同一套"点击 vs 拖动"（百分比格按住拖 = 挪缩放条）----
        if (DocZoomBarDrag(x, y)) return true;

        // ---- 悬停高亮（给绘制用）----
        // **顺序与按下分派一致：缩放浮层 → 菜单 → 面板 → 条**（见 PptBarPointerDown 的判定顺序）。
        // 页数多、面板被夹到屏幕顶时，面板底部会压到条上——那时"看得见的格子"必须
        // 比条优先，否则就是"格子悬停不亮、按下去却真跳页"。
        //（2026-09-27 自检复现过：400 页时第 171 格 hover 被条抢成 1，期望 370。）
        int hover = -1;
        if (PptZoomMenuOpen)
        {
            for (int i = 0; i < BarZoomPresetCount; i++)
            {
                PptZoomMenuItemRectAt(i, out var item);
                if (item.Contains(x, y)) { hover = 300 + i; break; }
            }
        }
        if (hover < 0 && PptMenuOpen && PptHistoryOpen)
        {
            for (int i = 0; i < PptHistoryVisibleCount; i++)
            {
                PptHistoryItemRectAt(i, out var row);
                if (row.Contains(x, y)) { hover = 400 + i; break; }
            }
        }
        if (hover < 0 && PptMenuOpen)
        {
            for (int i = 0; i < PptMenuItemCount; i++)
            {
                PptMenuItemRectAt(i, out var item);
                // 置灰的项不给悬停高亮（高亮 = "能点"，点了没反应就更奇怪）
                if (item.Contains(x, y)) { hover = PptMenuItemEnabled(i) ? 100 + i : -1; break; }
            }
        }
        if (hover < 0 && PptPagePanelOpen)
        {
            int total = Math.Max(1, BarTotal);
            for (int i = 0; i < total; i++)
            {
                PptPanelCellRectAt(i, out var cell);
                if (cell.Contains(x, y)) { hover = 200 + i; break; }
            }
        }
        if (hover < 0)
        {
            var zone = BarZoneAt(x, y);
            if (zone == PptBarZone.None) zone = ZoomBarZoneAt(x, y);
            if (zone != PptBarZone.None) hover = (int)zone;
        }
        if (hover != PptBarHover)
        {
            if (PptBarHover >= 0 || hover >= 0)
                PageBarFade.Host.NotifyInteraction(NowMs, fromTap: false);
            PptBarHover = hover;
            _dirty = true;
        }

        return PptBarHover >= 0;
    }

    /// <summary>
    /// 缩放条的拖动判定（和翻页条逐句同构）：移动超 <see cref="PptBar.DragSlop"/> = 拖条，
    /// 没动过松手 = 单击百分比格（开档位浮层）。拖动中吃掉所有移动，别去落墨。
    /// </summary>
    private bool DocZoomBarDrag(float x, float y)
    {
        if (!DocZoomBar) return false;
        float moved = Math.Abs(x - _docZoomBar.PressX) + Math.Abs(y - _docZoomBar.PressY);
        if (CanDragBarNow && _docZoomBar.Pressed && !_docZoomBar.Dragging && moved > PptBar.DragSlop * DpiScale)
        {
            _docZoomBar.Pressed = false;
            _docZoomBar.Dragging = true;
            var b0 = DocZoomBarRect();
            _docZoomBar.GrabDX = _docZoomBar.PressX - b0.MinX;
            _docZoomBar.GrabDY = _docZoomBar.PressY - b0.MinY;
            BarLayout.DocZoomBarPinned = true;     // 理由同翻页条
        }
        if (!_docZoomBar.Dragging) return false;
        var sp = PptBar.ClampZoomBarTopLeft(x - _docZoomBar.GrabDX, y - _docZoomBar.GrabDY,
                                            ScreenRectPhysical(), ZoomUnit, DocZoomBarVertical, 0f);
        _docZoomBar.X = sp.X; _docZoomBar.Y = sp.Y;
        _dirty = true;
        return true;
    }

    /// <summary>
    /// 抬起。松手这一刻才决定"这一次按下"到底是什么：
    ///   · 拖过 → **放下**（存位置，重启还在）；
    ///   · 没动过 + 在页码格上 → **开页号面板**（2026-11-15 第五轮：菜单搬去 ☰ 之后，
    ///     页码格回归"直接跳页"这个本职）；
    ///   · 缩放条同理：没动过 + 在百分比格上 → **开缩放档位浮层**。
    /// </summary>
    internal void PptBarPointerUp(float x, float y)
    {
        void ClearTouchHover()
        {
            if (LastPointerType == Native.PT_TOUCH && PptBarHover != -1)
            {
                PptBarHover = -1;
                _dirty = true;
            }
        }

        if (Bars.Grip.Active) { BarGripUp(); ClearTouchHover(); return; }
        if (!AnyPageBarVisible) return;
        if (PptBarContains(x, y) || PptBarDragging || _docZoomBar.Dragging)
            PageBarFade.Host.NotifyInteraction(NowMs, fromTap: true);
        if (_docZoomBar.Dragging)
        {
            DocZoomBarRect();                      // 先把"避让翻页条"的结果落进状态
            SaveDocZoomBarPos();
            _docZoomBar.Dragging = false;
            _dirty = true;
            ClearTouchHover();
            Console.WriteLine($"[文档] 缩放条已挪到 ({_docZoomBar.X / DpiScale:F0}, "
                              + $"{_docZoomBar.Y / DpiScale:F0}) 逻辑像素");
            return;
        }
        if (_docZoomBar.Pressed)
        {
            _docZoomBar.Pressed = false;
            if (!BarsMovable && ZoomBarZoneAt(x, y) == PptBarZone.ZoomPct)
                OpenDocZoomMenu();
        }

        if (PptBarDragging)
        {
            var p = PptBar.ClampMergedTopLeft(_pptBarX, _pptBarY, ScreenRectPhysical(), PageUnit,
                PageBarHasInlineZoom, PptBarVertical, 0f);
            _pptBarX = p.X; _pptBarY = p.Y;
            SavePptBarPos();                       // 记住（下次打开还在）
            PptBarDragging = false;
            _dirty = true;
            ClearTouchHover();
            Console.WriteLine($"[PPT] 条已挪到 ({p.X / DpiScale:F0}, {p.Y / DpiScale:F0}) 逻辑像素");
            return;
        }

        // 设置页预览：松手未拖动时拦截真实翻页 / 开菜单 / 退出演示 / 缩放修改。
        if (BarsMovable)
        {
            _docZoomBar.Pressed = false;
            _docZoomBar.Dragging = false;
            PptBarDragging = false;
            _pptPressed = false;
            _pptZoomPressed = false;
            _dirty = true;
            ClearTouchHover();
            return;
        }

        // 单击（没拖动过）：页码格 = 开页号面板；缩放百分比格 = 开缩放档位浮层。
        if (_pptPressed)
        {
            bool zoomPressed = _pptZoomPressed;
            _pptPressed = false;
            _pptZoomPressed = false;
            var zone = BarZoneAt(x, y);
            if (!zoomPressed && zone == PptBarZone.Page && !BoardOn && PptPageUnknown)
            {
                ShowToast(PageUnknownText, 4000);      // 不知道有几页，格子无从画起
            }
            else if (!zoomPressed && zone == PptBarZone.Page)
            {
                PptPagePanelOpen = true;
                PptMenuOpen = false;               // 三层浮层不并存
                PptZoomMenuOpen = false;
                PptClearConfirm = false;
                _dirty = true;
                Console.WriteLine($"[{(BoardOn ? "白板" : PptMode ? "PPT" : "文档")}] 页号面板打开（共 {BarTotal} 页）");
            }
            else if (zoomPressed && zone == PptBarZone.ZoomPct)
            {
                OpenDocZoomMenu();
            }
        }
        // 触摸抬起：箭头/格子的悬停高亮立刻清掉，否则红外一体机上首点后箭头永久卡灰。
        ClearTouchHover();
    }

    /// <summary>开缩放档位浮层（三层浮层不并存：它开就把菜单 / 面板收掉）。</summary>
    private void OpenDocZoomMenu()
    {
        PptZoomMenuOpen = true;
        PptMenuOpen = false;
        PptPagePanelOpen = false;
        PptClearConfirm = false;
        _dirty = true;
        Console.WriteLine($"[文档] 缩放档位浮层打开（当前 {BarZoomPercentText}）");
    }

    /// <summary>取消这一次"按下"（指针丢了 / 退出放映）：按下标记和拖动状态一起清掉。</summary>
    private void CancelPptPress()
    {
        Bars.Grip.End();
        _docZoomBar.Pressed = false;
        _docZoomBar.Dragging = false;
        if (!_pptPressed && !PptBarDragging && !_pptZoomPressed) return;
        _pptPressed = false;
        _pptZoomPressed = false;
        PptBarDragging = false;
        _dirty = true;
    }

    /// <summary>
    /// 每帧推进（2026-10-02 第五轮起**没有长按**了）：只做两件到点的事——
    /// 引导卡过期、清空"再点确认"过期。接输入小窗的同步也在这里。
    /// 另外：**条一收（退出放映 / 关文档 / 进白板 / 穿透）就收缩放浮层和拖动状态**，
    /// 不留一个飘在屏幕上吃点击的孤儿浮层（用户 2026-11-16 明确要求）。
    /// </summary>
    internal void StepPptBar()
    {
        // 穿透那块"接输入小窗"每帧对一次（该显示时铺上、不该显示时收掉）。
        // 放在 `!PageBarVisible` 早退**之前**：退出放映也要能看到"该收了"。
        SyncPptInputWindow();

        if (!AnyPageBarVisible || !BarHasZoom) CloseDocZoomBarUi();
        if (!AnyPageBarVisible) return;

        // 引导到点就擦掉（它只显示那么一两秒）
        if (_pptHintUntilMs > 0 && NowMs >= _pptHintUntilMs) { _pptHintUntilMs = 0; _dirty = true; }

        // "再点确认"超时就复原（不然菜单会一直挂着一个"确认中"的状态）
        if (PptClearConfirm && NowMs - _pptClearConfirmAt > PptConfirmMs)
        {
            PptClearConfirm = false;
            _dirty = true;
        }
    }

    /// <summary>缩放条不可见时把它的浮层 / 按下 / 拖动状态一起收干净（每帧调，无变化不标脏）。</summary>
    internal void CloseDocZoomBarUi()
    {
        if (PptZoomMenuOpen) { PptZoomMenuOpen = false; _dirty = true; }
        if (_docZoomBar.Pressed || _docZoomBar.Dragging) { _docZoomBar.Pressed = false; _docZoomBar.Dragging = false; _dirty = true; }
    }

    // =====================================================================
    //  穿透模式下"PPT 条那一块"的接输入小窗
    //
    //  背景见 `_pptInputHwnd` 那一段注释：穿透给覆盖层加了 WS_EX_TRANSPARENT，
    //  系统**跳过命中测试**，于是条在穿透下彻底是死的。这里参考界面面板的"方案 B"
    //  （独立的 1/255 透明小窗）：它在命中测试里是实实在在的一块，消息直接进
    //  `PptInputWndProc`，喂给 PptBar 那三个手势。
    // =====================================================================

    /// <summary>
    /// 同步小窗：需要时铺在"条 ∪ 菜单 ∪ 页号面板"上，不需要时收掉。
    /// 每帧调一次（见 <see cref="StepPptBar"/>），有变化才真的动窗口。
    /// </summary>
    private void SyncPptInputWindow()
    {
        if (!PptMode || !PassThrough || !AnyPageBarVisible) { HidePptInputWindow(); return; }
        if (!PageBarVisible)
        {
            HidePptInputWindow();          // 只留了缩放条：翻页条那块小窗不铺
            SyncPptZoomInputWindow();
            return;
        }

        EnsurePptInputWindow();
        if (_pptInputHwnd != IntPtr.Zero)
        {
            // 翻页条本体及其附着浮层（都是**物理屏幕坐标**）：小窗只罩这一块。
            // 拆分模式下的独立缩放条另有自己的接输入小窗——以前把两者合成一个外接矩形，
            // 会横跨整屏底部、盖住居中主工具条和红色「结束放映」尾按钮（11.0.0 回归）。
            var box = RectF.Empty;
            box.Add(PptBarRect());
            if (PptMenuOpen) { PptMenuRect(out var menu); box.Add(menu); }
            if (PptMenuOpen && PptHistoryOpen) { PptHistoryRect(out var hr); box.Add(hr); }
            if (PptPagePanelOpen) { PptPanelRect(out var panel); box.Add(panel); }
            if (PptZoomMenuOpen && !DocZoomBar) { PptZoomMenuRect(out var zm); box.Add(zm); }

            if (!(_pptInputShown && box.Equals(_pptInputRect)))
            {
                Native.SetWindowPos(_pptInputHwnd, Native.HWND_TOPMOST,
                    (int)MathF.Floor(box.MinX), (int)MathF.Floor(box.MinY),
                    Math.Max(1, (int)MathF.Ceiling(box.MaxX - box.MinX)),
                    Math.Max(1, (int)MathF.Ceiling(box.MaxY - box.MinY)),
                    Native.SWP_NOACTIVATE | (_pptInputShown ? 0 : Native.SWP_SHOWWINDOW));
                _pptInputRect = box;
                _pptInputShown = true;
            }
        }

        SyncPptZoomInputWindow();
    }

    /// <summary>拆分模式下独立缩放条的接输入小窗：只罩缩放条本体与它自己的缩放浮层。</summary>
    private void SyncPptZoomInputWindow()
    {
        if (!DocZoomBar) { HidePptZoomInputWindow(); return; }

        EnsurePptZoomInputWindow();
        if (_pptZoomInputHwnd == IntPtr.Zero) return;

        var zoomBox = RectF.Empty;
        zoomBox.Add(DocZoomBarRect());
        if (PptZoomMenuOpen) { PptZoomMenuRect(out var zm); zoomBox.Add(zm); }

        if (_pptZoomInputShown && zoomBox.Equals(_pptZoomInputRect)) return;

        Native.SetWindowPos(_pptZoomInputHwnd, Native.HWND_TOPMOST,
            (int)MathF.Floor(zoomBox.MinX), (int)MathF.Floor(zoomBox.MinY),
            Math.Max(1, (int)MathF.Ceiling(zoomBox.MaxX - zoomBox.MinX)),
            Math.Max(1, (int)MathF.Ceiling(zoomBox.MaxY - zoomBox.MinY)),
            Native.SWP_NOACTIVATE | (_pptZoomInputShown ? 0 : Native.SWP_SHOWWINDOW));
        _pptZoomInputRect = zoomBox;
        _pptZoomInputShown = true;
    }

    private void HidePptInputWindow()
    {
        HidePptZoomInputWindow();
        if (_pptInputHwnd != IntPtr.Zero && _pptInputShown)
        {
            Native.ShowWindow(_pptInputHwnd, Native.SW_HIDE);
            // 收掉窗口时系统会自己收走捕获，这里把状态对上，免得下次按下被当成"接着上次拖"
            _pptCapturing = false;
            PptBarDragging = false;
        }
        _pptInputShown = false;
    }

    private void HidePptZoomInputWindow()
    {
        if (_pptZoomInputHwnd != IntPtr.Zero && _pptZoomInputShown)
            Native.ShowWindow(_pptZoomInputHwnd, Native.SW_HIDE);
        _pptZoomInputShown = false;
    }

    private void EnsurePptInputWindow()
    {
        if (_pptInputHwnd != IntPtr.Zero) return;

        long exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW
                     | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED;
        _pptInputHwnd = Native.CreateWindowEx(exStyle, _className, "InkTeachPptInput",
            0x80000000L /*WS_POPUP*/, 0, 0, 1, 1,
            IntPtr.Zero, IntPtr.Zero, _hInstance, IntPtr.Zero);

        if (_pptInputHwnd == IntPtr.Zero)
        {
            Console.WriteLine("PPT 条接输入小窗创建失败: " + Marshal.GetLastWin32Error()
                              + "（穿透模式下 PPT 条会点不动）");
            return;
        }

        // 1/255 的不透明度：肉眼看不见，但对命中测试来说它**实实在在地在这**（同界面那块）。
        Native.SetLayeredWindowAttributes(_pptInputHwnd, 0, 1, Native.LWA_ALPHA);
        Native.DisableSystemPressAndHold(_pptInputHwnd);
    }

    private void EnsurePptZoomInputWindow()
    {
        if (_pptZoomInputHwnd != IntPtr.Zero) return;

        long exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW
                     | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED;
        _pptZoomInputHwnd = Native.CreateWindowEx(exStyle, _className, "InkTeachPptZoomInput",
            0x80000000L /*WS_POPUP*/, 0, 0, 1, 1,
            IntPtr.Zero, IntPtr.Zero, _hInstance, IntPtr.Zero);

        if (_pptZoomInputHwnd == IntPtr.Zero)
        {
            Console.WriteLine("PPT 缩放条接输入小窗创建失败: " + Marshal.GetLastWin32Error()
                              + "（穿透模式下 PPT 缩放条会点不动）");
            return;
        }

        Native.SetLayeredWindowAttributes(_pptZoomInputHwnd, 0, 1, Native.LWA_ALPHA);
        Native.DisableSystemPressAndHold(_pptZoomInputHwnd);
    }

    /// <summary>
    /// 小窗的消息。**只喂 PptBar 那三个手势**（按下 / 移动 / 抬起），不喂界面
    /// ——界面有它自己那块小窗（见 Engine.UiInputWndProc）。
    ///
    /// 坐标口径和覆盖层那条路**逐句对齐**（容易错，所以照抄 Engine.OnPointerDown/Move/Up
    /// 里 PPT 那一段）：
    ///   · `PptBar*` 收的是**物理屏幕坐标**（条的位置按屏幕算的）；
    ///   · `PointerX/PointerY` 要的是**画布坐标**（光标 / 落点反馈读它）。
    /// 两条路各写一遍最容易出现"穿透下点得中、但光标和落点偏一块"。
    /// </summary>
    private IntPtr PptInputWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        // 指针在屏幕上的位置 → 画布坐标（和 OnPointerMove 同一句）
        void SetPointerCanvas(float sx, float sy)
        {
            float cx = sx, cy = sy;
            ScreenToCanvas(ref cx, ref cy);
            PointerX = cx; PointerY = cy; PointerInside = true;
        }

        switch (msg)
        {
            // 兜底防线：即使外接矩形存在空角，也不吞掉下层主工具条 / 尾部退出按钮的点击。
            case Native.WM_NCHITTEST:
            {
                _cntNcHitTest++;
                HitTestPoint(lParam, out float hitX, out float hitY);
                if (!PptBarContains(hitX, hitY))
                    return new IntPtr(Native.HTTRANSPARENT);
                _cntNcHitClient++;
                return new IntPtr(Native.HTCLIENT);
            }

            // 点条不许把下层程序的焦点抢走（老师点一下翻页，PPT 还得是前台）。
            case Native.WM_MOUSEACTIVATE:
                return new IntPtr(Native.MA_NOACTIVATE);

            // 笔 / 手指点条不走 WM_MOUSEACTIVATE，同样不许激活接输入小窗。
            case Native.WM_POINTERACTIVATE:
                return new IntPtr(Native.PA_NOACTIVATE);

            // 光标：和覆盖层那条路**问同一份判据**（指针在条上 = 箭头）。
            // 不答这一条的话系统会拿**类光标**兜底，而类光标是 NULL——
            // 表现就是"指针进了条里却顶着上一步的光标（笔 / 圆圈）"，
            // 或者干脆一个转圈（Engine.WndProc 的 WM_SETCURSOR 那条注释记着这个坑）。
            case Native.WM_SETCURSOR:
                ApplyCursor(force: true);
                return new IntPtr(1);

            case Native.WM_ERASEBKGND:
                return new IntPtr(1);

            case Native.WM_PAINT:
                Native.BeginPaint(hWnd, out var ps);
                Native.EndPaint(hWnd, ref ps);
                return IntPtr.Zero;

            case Native.WM_POINTERDOWN:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (!ReadPointer(id, out float sx, out float sy, out _, out _, out uint ptype))
                    return IntPtr.Zero;
                StampInput(); _cntDown++;
                LastPointerType = ptype;
                _lastPptPointerDownMs = NowMs;
                SetPointerCanvas(sx, sy); DropLostPointers(id);
                if (PptBarPointerDown(sx, sy))
                {
                    _drawing = false;
                    _pptCapturing = true;        // 这一次归它：松手时由它收尾
                    Native.SetCapture(hWnd);     // 拖动要持续收到消息（会拖到小窗之外）
                }
                _dirty = true;
                ApplyCursor();
                return IntPtr.Zero;
            }

            case Native.WM_POINTERUPDATE:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (!ReadPointer(id, out float sx, out float sy, out _, out _, out uint ptype))
                    return IntPtr.Zero;
                StampInput(); _cntMove++;
                LastPointerType = ptype;
                SetPointerCanvas(sx, sy);
                // 悬停高亮 / 拖动跟手都在这一个函数里（它自己按 `_pptPressAtMs` 分辨）
                PptBarPointerMove(sx, sy);
                _dirty = true;
                ApplyCursor();
                return IntPtr.Zero;
            }

            case Native.WM_POINTERUP:
            {
                uint id = (uint)(wParam.ToInt64() & 0xFFFF);
                if (ReadPointer(id, out float sx, out float sy, out _, out _, out _))
                {
                    StampInput(); _cntUp++;
                    SetPointerCanvas(sx, sy);
                    if (_pptCapturing)
                    {
                        _pptCapturing = false;
                        PptBarPointerUp(sx, sy);
                    }
                }
                // **必须无条件放开捕获**（按下那一刻 SetCapture 过），而且要在
                // `if (ReadPointer)` **之外**：ReadPointer 偶尔会失败（老指针 / 合成事件），
                // 放在里面的话那一次就漏掉释放——后果不是"按钮卡住"，而是**整台机器的
                // 鼠标事件都还挂在我们这个 1/255 透明的小窗上**（同 Engine.OnPointerUp 的注释）。
                Native.ReleaseCapture();
                _drawing = false;
                _dirty = true;
                ApplyCursor();
                return IntPtr.Zero;
            }

            // 捕获被别人抢走（窗口被藏、被顶掉）：状态跟着放掉，别留下"一直按着"。
            case Native.WM_POINTERCAPTURECHANGED:
                _cntCaptureLost++;
                _pptCapturing = false; CancelPptPress();
                _dirty = true;
                return IntPtr.Zero;

            case Native.WM_POINTERLEAVE: return PptInputPointerLeave();
            case Native.WM_LBUTTONDOWN: return PptInputLeftButtonDown(hWnd, lParam);
            case Native.WM_LBUTTONUP: return PptInputLeftButtonUp(hWnd, lParam);

            default:
                return Native.DefWindowProc(hWnd, msg, wParam, lParam);
        }
    }

    /// <summary>指针离开接输入小窗：清掉条上的悬停高亮，别让箭头一直灰着。</summary>
    private IntPtr PptInputPointerLeave()
    {
        if (PptBarHover != -1)
        {
            PptBarHover = -1;
            _dirty = true;
            ApplyCursor();
        }
        return IntPtr.Zero;
    }

    /// <summary>
    /// WM_LBUTTONDOWN 兜底：部分红外一体机首触先来 WM_POINTERUPDATE（只高亮变灰），
    /// 按下却降级成鼠标左键。最近 150ms 内刚有 WM_POINTERDOWN 就跳过，防同一按翻两次。
    /// </summary>
    private IntPtr PptInputLeftButtonDown(IntPtr hWnd, IntPtr lParam)
    {
        if (NowMs - _lastPptPointerDownMs < 150) return IntPtr.Zero;
        ClientLParamToScreen(hWnd, lParam, out float sx, out float sy);
        if (PptBarPointerDown(sx, sy))
        {
            _drawing = false;
            _pptCapturing = true;
            Native.SetCapture(hWnd);
        }
        _dirty = true;
        ApplyCursor();
        return IntPtr.Zero;
    }

    /// <summary>WM_LBUTTONUP 兜底：只有按下归过条（_pptCapturing）才收尾并放开捕获。</summary>
    private IntPtr PptInputLeftButtonUp(IntPtr hWnd, IntPtr lParam)
    {
        if (!_pptCapturing) return IntPtr.Zero;
        _pptCapturing = false;
        ClientLParamToScreen(hWnd, lParam, out float sx, out float sy);
        PptBarPointerUp(sx, sy);
        Native.ReleaseCapture();
        _drawing = false;
        _dirty = true;
        ApplyCursor();
        return IntPtr.Zero;
    }

    /// <summary>
    /// 执行菜单第 <paramref name="index"/> 项。
    /// 两处**故意不关菜单**：
    ///   · 开关项（墨迹保存）——老师点一下要**看见状态变了**，菜单关了就等于没反馈；
    ///   · "墨迹清空"的第一次点——那一下只是"进入等确认"，菜单得留着他点第二次。
    /// 其余（回放 / 结束）都是**先收菜单再执行**。
    /// </summary>
    private void RunPptMenuItem(int index)
    {
        // **白板优先**：白板盖在 PPT / 文档 / 桌面上时，底部页码条执行白板动作，
        // 不能被下面的 DocView / PptMode 抢走。
        if (BoardOn) { RunBoardBarMenuItem(index); return; }

        // 文档模式：同一套菜单壳，四项按文档的语义执行（见 RunDocBarMenuItem）。
        if (!PptMode && DocView.IsOpen) { RunDocBarMenuItem(index); return; }

        switch (index)
        {
            case 0:                                  // 墨迹保存（开关）
                ToggleNotesAutoSave();
                return;                              // 菜单留着，让老师看见"开 → 关"
            case 1:                                  // 回放本页墨迹（收起菜单，起当前页回放）
                PptMenuOpen = false;
                PptHistoryOpen = false;
                PptClearConfirm = false;             // 菜单关了，"等确认"一起放掉
                _dirty = true;
                StartReplay();                       // 与中央面板「墨迹回放」同一个入口
                return;
            case 2:                                  // 历史墨迹（二级浮层：手动选择历史场次）
                RefreshPptHistoryList();
                PptHistoryOpen = !PptHistoryOpen;
                PptClearConfirm = false;
                _dirty = true;
                return;
            case 3:                                  // 另存为带板书 PPT（全历史场次合并到新文件，不改原稿）
                PptHistoryOpen = false;
                PptMenuOpen = false;
                PptClearConfirm = false;
                _dirty = true;
                ExportPptWithInkFromUi();
                return;
            case 4:                                  // 另存为带板书图片（可选合并板书与全部历史场次）
                PptHistoryOpen = false;
                PptMenuOpen = false;
                PptClearConfirm = false;
                _dirty = true;
                ExportPptImageFromUi();
                return;
            case 5:                                  // 墨迹清空（两段确认）
                if (!PptClearConfirm)
                {
                    PptClearConfirm = true;
                    _pptClearConfirmAt = NowMs;
                    _dirty = true;
                    Console.WriteLine("[PPT] 再点一次「再点确认」才真的清空");
                    return;                              // 菜单留着
                }
                PptClearConfirm = false;
                ClearAllPptMarks();
                PptHistoryOpen = false;
                PptMenuOpen = false;
                _dirty = true;
                return;
            case 6:                                  // 结束放映
                PptHistoryOpen = false;
                PptMenuOpen = false;
                PptExitFromUi();
                return;
        }
    }

    /// <summary>「墨迹保存」开关：翻了就存偏好（**开是默认值，所以"开"就不记**——配置里只留和默认不一样的）。
    /// PPT 和文档**共用一个开关**：老师心里"自动保存"就是一件事。</summary>
    private void ToggleNotesAutoSave()
    {
        NotesAutoSaveOn = !NotesAutoSaveOn;
        SetUiPref(NotesAutoSavePref, NotesAutoSaveOn ? null : "0");
        _dirty = true;
        Console.WriteLine($"[{(PptMode ? "PPT" : "文档")}] 自动保存墨迹 → {(NotesAutoSaveOn ? "开" : "关")}");
    }

    /// <summary>
    /// 「另存为带板书 PPT」：把当前 PPT 全部历史场次 + 当前会话的板书按时间正序合并进一份新 .pptx，
    /// 原 PPT 文件保持原样不动。
    /// </summary>
    internal void ExportPptWithInkFromUi()
    {
        if (_pptState.Exporting) { ShowToast("正在导出带板书 PPT，请稍候…", 3000); return; }
        if (!PptMode) { ShowToast("当前未在 PPT 放映中，无法另存为带板书 PPT", 4000); return; }
        if (!PptKeyOnDisk) { ShowToast("未识别到当前 PPT 文件身份，请先用 PowerPoint / WPS 打开已保存的 .pptx 文件", 5000); return; }
        if (!ExportDialogEnabled) { SetInkStatus("自检模式不弹对话框"); return; }
        string srcPath = _pptState.FullName;
        if (string.IsNullOrWhiteSpace(srcPath) || !File.Exists(srcPath))
        {
            ShowToast("未获取到当前 PPT 文件路径，无法另存为带板书 PPT", 4000);
            return;
        }
        if (!srcPath.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase))
        {
            ShowToast("旧版 .ppt 请先在 PowerPoint / WPS 中另存为 .pptx 后再导出带板书版本", 5000);
            return;
        }

        string suggested = PptInkExport.SuggestedFileName(srcPath);
        string initDir = Path.GetDirectoryName(srcPath);
        string destPath;
        BorrowFocusForDialog();
        ExportDialogOpen = true;
        try
        {
            destPath = ExportFileDialog.AskForPptxSave(OwnerHwnd(), suggested, initDir);
        }
        catch (Exception ex)
        {
            ShowToast("打开另存为对话框失败：" + ex.Message, 4000);
            return;
        }
        finally
        {
            ExportDialogOpen = false;
            ReturnFocusAfterDialog();
        }
        if (string.IsNullOrWhiteSpace(destPath)) return;
        destPath = PptInkExport.EnsurePptxExtension(destPath);
        if (PptInkExport.IsSameFilePath(srcPath, destPath))
        {
            ShowToast("不能覆盖原 PPT，请另存为新文件", 4000);
            return;
        }

        // 在主线程快照当前内存 PPT 页与页码映射，避免后台线程并发触碰 Doc
        var liveBlobs = new Dictionary<int, byte[]>();
        foreach (int key in Doc.PageKeys())
        {
            if (!InkDocument.IsPptPageKey(key)) continue;
            var strokes = Doc.StrokesOf(key);
            if (strokes is { Count: > 0 }) liveBlobs[key] = InkSerializer.SaveStrokes(strokes);
        }
        var slideMapCopy = new Dictionary<int, int>(_pptState.SlideMap);
        string pptKey = _pptKey;
        var (originX, originY, canvasW, canvasH) = ResolvePptExportScreenRect();

        _pptState.Exporting = true;
        ShowToast("正在合并全部历史板书并另存为新 PPT…", 3000);

        var th = new Thread(() =>
        {
            try
            {
                var livePages = new Dictionary<int, List<Stroke>>();
                foreach (var kv in liveBlobs)
                    livePages[kv.Key] = InkSerializer.LoadStrokes(kv.Value, out _);

                var merged = PptInkExport.CollectAllHistoricalStrokes(pptKey, livePages, slideMapCopy);
                var res = PptInkExport.MergeIntoPptx(srcPath, destPath, merged, canvasW, canvasH, originX, originY);
                if (res.Ok && File.Exists(destPath))
                {
                    Console.WriteLine($"[PPT 导出] 成功：{destPath}（{res.MergedSlides} 页，{res.MergedStrokes} 笔，{res.SessionCount} 次记录）");
                    string okMsg = $"已另存为带板书 PPT：{Path.GetFileName(destPath)}（{res.MergedSlides} 页 · {res.MergedStrokes} 笔，原文件未修改）";
                    PostUi(() => { ShowToast(okMsg, 6000); SetInkStatus(okMsg); _dirty = true; });
                }
                else
                {
                    string errMsg = res.Error ?? "导出带板书 PPT 失败：未能生成目标文件";
                    Console.WriteLine("[PPT 导出] 失败：" + errMsg);
                    PostUi(() => { ShowToast(errMsg, 7000); SetInkStatus(errMsg); _dirty = true; });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[PPT 导出] 异常：" + ex.Message);
                string errMsg = "导出带板书 PPT 失败：" + ex.Message;
                PostUi(() => { ShowToast(errMsg, 7000); SetInkStatus(errMsg); _dirty = true; });
            }
            finally
            {
                _pptState.Exporting = false;
            }
        })
        { IsBackground = true, Name = "InkTeach-Ppt-Export" };
        th.Start();
    }

    /// <summary>解析当前 PPT 放映所在显示器的原点与尺寸（多屏下绝不能传整个虚拟桌面，否则笔迹偏移裁切）。</summary>
    private (double OriginX, double OriginY, double Width, double Height) ResolvePptExportScreenRect()
    {
        IntPtr show = PptLaunch.FindShowWindow(out _);
        if (show == IntPtr.Zero && _focusShowHwnd != IntPtr.Zero && Native.IsWindow(_focusShowHwnd))
            show = _focusShowHwnd;
        if (show != IntPtr.Zero && Native.GetWindowRect(show, out var sr) && sr.Width > 0 && sr.Height > 0)
        {
            double cx = (sr.Left + sr.Right) * 0.5;
            double cy = (sr.Top + sr.Bottom) * 0.5;
            foreach (var w in _windows)
            {
                if (cx >= w.OriginX && cx < w.OriginX + w.Width
                    && cy >= w.OriginY && cy < w.OriginY + w.Height)
                    return (w.OriginX, w.OriginY, w.Width, w.Height);
            }
            return (sr.Left, sr.Top, sr.Width, sr.Height);
        }

        foreach (var w in _windows)
        {
            if (w.OriginX <= 0 && w.OriginX + w.Width > 0
                && w.OriginY <= 0 && w.OriginY + w.Height > 0)
                return (w.OriginX, w.OriginY, w.Width, w.Height);
        }
        if (_windows.Count > 0)
            return (_windows[0].OriginX, _windows[0].OriginY, _windows[0].Width, _windows[0].Height);
        return (0, 0, _virtualW > 0 ? _virtualW : 1920, _virtualH > 0 ? _virtualH : 1080);
    }

    /// <summary>
    /// 白板专用菜单：0 白板背景… / 1 播放本屏 / 2 清空整个白板槽 / 3 历史板书 / 4 退出白板。
    /// 所有动作只碰白板槽，不碰下面的文档 / PPT。
    /// </summary>
    private void RunBoardBarMenuItem(int index)
    {
        switch (index)
        {
            case 0:
                PptBoardBgOpen = !PptBoardBgOpen;   // 二级浮层：菜单留着，方便连着调色
                _dirty = true;
                return;
            case 1:
                PptMenuOpen = false;
                PptBoardBgOpen = false;
                PptClearConfirm = false;
                _dirty = true;
                StartReplay();                    // 只取当前视口内的白板笔迹
                return;
            case 2:
                if (!PptClearConfirm)
                {
                    PptClearConfirm = true;
                    _pptClearConfirmAt = NowMs;
                    _dirty = true;
                    Console.WriteLine("[白板] 再点一次「再点确认」才清空整个白板槽");
                    return;
                }
                PptClearConfirm = false;
                ClearAllInkFromUi();              // BoardOn 分支：只清白板槽、回第 1 屏
                PptMenuOpen = false;
                PptBoardBgOpen = false;
                _dirty = true;
                return;
            case 3:
                PptMenuOpen = false;
                PptBoardBgOpen = false;
                PptClearConfirm = false;
                _dirty = true;
                OpenInkHistoryFromUi();
                return;
            case 4:
                PptMenuOpen = false;
                PptBoardBgOpen = false;
                PptClearConfirm = false;
                _dirty = true;
                SetBoardFromUi(false);             // 只退出白板，不关文档/PPT/软件
                return;
        }
    }

    /// <summary>
    /// 文档模式的菜单五项（*同一套壳、换名换动作*，2026-10-07 用户定；见 计划-文档模式-状态模型.md §2；
    /// 2026-11-23 插入第 2 项「深色护眼」）：
    ///   0 自动保存墨迹 / 1 深色护眼 / 2 回放这一屏墨迹 / 3 清除全部墨迹（两段确认）/ 4 退出文档。
    /// 三处**故意不关菜单**的理由同 PPT 版（开关要看状态变化；清空要等第二次点；护眼同理）。
    /// </summary>
    private void RunDocBarMenuItem(int index)
    {
        if (index == 0)
        {
            ToggleNotesAutoSave();
            return;                                  // 菜单留着，让老师看见"开 → 关"
        }
        if (index == 1)
        {
            ToggleDocDarkEye();
            return;                                  // 同上：菜单留着，让老师看见"关 → 开"
        }
        if (index == 2)
        {
            PptMenuOpen = false;
            PptClearConfirm = false;
            ToggleDocOverviewFromUi();
            return;
        }
        if (index == 3)
        {
            PptMenuOpen = false;
            PptClearConfirm = false;
            _dirty = true;
            StartReplay();                           // 与中央面板「墨迹回放」同一个入口
            return;
        }
        if (index == 4)
        {
            RefreshDocHistoryList();
            PptHistoryOpen = !PptHistoryOpen;
            PptClearConfirm = false;
            _dirty = true;
            return;
        }
        if (index == 5 && DocMenuHasPdfExport)
        {
            PptHistoryOpen = false;
            PptMenuOpen = false;
            PptClearConfirm = false;
            _dirty = true;
            ExportPdfFromUi();
            return;
        }
        if (index == DocMenuImageExportIndex)
        {
            PptHistoryOpen = false;
            PptMenuOpen = false;
            PptClearConfirm = false;
            _dirty = true;
            ExportDocImageFromUi();
            return;
        }
        if (index == DocMenuClearIndex)
        {
            if (!PptClearConfirm)
            {
                PptClearConfirm = true;
                _pptClearConfirmAt = NowMs;
                _dirty = true;
                Console.WriteLine("[文档] 再点一次「再点确认」才真的清空");
                return;                              // 菜单留着
            }
            PptClearConfirm = false;
            ClearDocMarks();
            PptMenuOpen = false;
            _dirty = true;
            return;
        }
        if (index == DocMenuExitIndex)
        {
            PptMenuOpen = false;
            CloseDocumentFromUi();
            return;
        }
    }

    /// <summary>
    /// 「深色护眼」开关（文档菜单第 2 项）：白底 PDF / 图片换"柔和深灰黑底 + 保色反色"。
    ///
    /// 三件事必须一起做，少一件屏幕上就是"新旧外观叠着"：
    ///   ① 页位图整层作废（<see cref="DocPages.InvalidateForAppearance"/>：放位图 + 整层脏 + 代次 +1）；
    ///   ② 高清补丁换外观并放掉旧块（<see cref="DocPatchCache.SetInvert"/> 之后再来一次
    ///      <see cref="DocPatchCache.ReleaseAll"/> 是幂等的保护：没开高清补丁时它什么都不做）；
    ///   ③ 分块缓存整层作废（<see cref="InkDocument.InvalidateAll"/>）——缓存里烘着旧像素。
    ///
    /// **黑笔防隐身**：深底上黑笔等于没写，所以开启时当前笔色若偏暗就自动换白（老师不用自己找）。
    /// 偏好落盘用 `docDarkEye`（"1" = 开；关就不写键，配置只留和默认不一样的）。
    /// </summary>
    private void ToggleDocDarkEye()
    {
        DocDarkEye = !DocDarkEye;
        SetUiPref("docDarkEye", DocDarkEye ? "1" : null);

        bool penToWhite = false;
        if (DocDarkEye)
        {
            float penLuma = 0.299f * CurrentColor.R + 0.587f * CurrentColor.G + 0.114f * CurrentColor.B;
            if (penLuma < 0.25f)
            {
                SetColorFromUi(new Color4(1f, 1f, 1f, 1f));
                penToWhite = true;
            }
        }

        DocView.InvalidateForAppearance();
        DocOverview.Thumbs?.InvalidateAppearance();
        DocPatch?.SetInvert(DocDarkEye);
        DocPatch?.ReleaseAll();
        Doc.InvalidateAll();
        _dirty = true;
        NotifyUiStateChanged();

        if (DocDarkEye)
            SetInkStatus(penToWhite ? "深色护眼：已开启（黑笔已自动切为白色）" : "深色护眼：已开启");
        else
            SetInkStatus("深色护眼：已关闭");
        Console.WriteLine($"[文档] 深色护眼 → {(DocDarkEye ? "开" : "关")}");
    }

    /// <summary>
    /// 「墨迹清空」：把**这份演示文稿的批注**全部清掉（内存 ＋ 盘）。
    ///
    /// 为什么必须**连盘一起删**：墨迹是进放映时从盘读进内存的，只清内存的话——
    /// 自动保存开着时会被"写空内容"顺带删掉（碰巧对），**关着时盘上原样留着、下次又冒出来**
    ///（老师："我明明清了啊？"）。所以走显式删盘，不依赖保存那条路。
    ///
    /// **不动桌面批注**（0 号页）：那是另一回事，清课件的批注不能顺手抹掉老师的桌面板书。
    /// 也**不动 `Position`**（"上次播到第几页"不是墨迹，下次接着讲还有用）。
    /// </summary>
    private void ClearAllPptMarks()
    {
        if (_pptKey.Length == 0) return;
        // 懒加载后内存里可能只有当前页：**清空前先把所有页读回来**，
        // 否则 `ClearAllSlides` 只能撤销已加载的那几页，盘上其它页被删就救不回来。
        if (PptKeyOnDisk) foreach (int key in PptStore.ListPageKeys(_pptKey)) LoadPptPage(key);
        // 2026-10-14：改成**一步撤销**的跨页清空（见 ClearSlidesAction）——
        // 用户定的口径是"清除全部墨迹在哪儿点都得能撤销"。
        var (pages, strokes) = Doc.ClearAllSlides();
        if (PptKeyOnDisk) PptStore.DeleteAll(_pptKey);
        UpsertPptLineageIndex(false);
        Doc.InvalidateAll();
        _dirty = true;
        Console.WriteLine(pages == 0
            ? "[PPT] 清除全部墨迹：本来就没有批注（盘上缓存已清）"
            : $"[PPT] 已清除全部墨迹（{pages} 页 / {strokes} 个对象，含盘上的文件；可撤销）");
    }

    // ---- 位置的持久化 ---------------------------------------------------------
    //
    // 存的是**相对屏幕左上角的偏移**（逻辑像素）：老师换分辨率、换显示器之后，
    // 位置还在相对差不多的地儿，而且读回来一律夹进屏幕（见 PptBar.ClampTopLeft），
    // 不会出现"换了小屏、条跑到屏幕外找不回来"。

    private void SavePptBarPos()
    {
        if (float.IsNaN(_pptBarX)) return;
        BarLayout.PptBarPinned = true;
        var screen = ScreenRectPhysical();
        // 位置偏好仍按 DPI 逻辑坐标存：这是跨版本/跨界面大小档兼容的老格式；
        // 尺寸跟 UiScale 变，位置只做夹紧，不把用户拖好的位置整体放大。
        SetUiPref(PptBarXPref, ((_pptBarX - screen.MinX) / DpiScale)
            .ToString("F1", CultureInfo.InvariantCulture));
        SetUiPref(PptBarYPref, ((_pptBarY - screen.MinY) / DpiScale)
            .ToString("F1", CultureInfo.InvariantCulture));
    }

    /// <summary>翻页条和放大条一起读：放映 / 白板 / 文档 / 设置预览进场都走这一条，不再各读各的。</summary>
    internal void LoadBarPositions()
    {
        LoadPptBarPos();
        LoadDocZoomBarPos();
    }

    /// <summary>读位置。没有 / 读坏了都退回默认（**坏配置不许让程序起不来**，
    /// 所以这里只静默忽略，不抛）。</summary>
    internal void LoadPptBarPos()
    {
        var sx = GetUiPref(PptBarXPref);
        var sy = GetUiPref(PptBarYPref);
        if (sx == null || sy == null) return;
        if (!float.TryParse(sx, NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) return;
        if (!float.TryParse(sy, NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) return;
        var screen = ScreenRectPhysical();
        _pptBarX = screen.MinX + x * DpiScale;
        _pptBarY = screen.MinY + y * DpiScale;
        BarLayout.PptBarPinned = true;
    }

    /// <summary>缩放条位置落盘（同 <see cref="SavePptBarPos"/> 的口径：相对屏幕左上角的逻辑偏移）。</summary>
    private void SaveDocZoomBarPos()
    {
        if (float.IsNaN(_docZoomBar.X)) return;
        BarLayout.DocZoomBarPinned = true;
        var screen = ScreenRectPhysical();
        SetUiPref(DocZoomBarXPref, ((_docZoomBar.X - screen.MinX) / DpiScale)
            .ToString("F1", CultureInfo.InvariantCulture));
        SetUiPref(DocZoomBarYPref, ((_docZoomBar.Y - screen.MinY) / DpiScale)
            .ToString("F1", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 读缩放条位置：**每次打开文档读一次**（老师上次把它放哪儿，这次还在那儿）。
    /// 没有 / 读坏了 = 保持 NaN → 下一次问位置时回右下角默认（坏配置不能拖垮启动）。
    /// 自检也走这一条（`--zoomtest` 验"重启后位置还在"）。
    /// </summary>
    internal void LoadDocZoomBarPos()
    {
        var sx = GetUiPref(DocZoomBarXPref);
        var sy = GetUiPref(DocZoomBarYPref);
        if (sx == null || sy == null) return;
        if (!float.TryParse(sx, NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) return;
        if (!float.TryParse(sy, NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) return;
        var screen = ScreenRectPhysical();
        _docZoomBar.X = screen.MinX + x * DpiScale;
        _docZoomBar.Y = screen.MinY + y * DpiScale;
        BarLayout.DocZoomBarPinned = true;
    }
}

