// [职责] 界面接入契约：IOverlayUi / IEngineCommands / UiState。
// [测试] --uitest

using System.Collections.Generic;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>
/// 界面接入点。引擎只认这个接口，不认识任何具体界面。
///
/// 设计要点：
/// 1. 界面**不自己占一层画布**。引擎给界面分配一张位图，界面画到那张位图上；
///    只有界面声明"我变了"（<see cref="IUiHost.InvalidateUi"/>）时才重画。
///    这样界面做多花哨（圆角、毛玻璃、动效）都只影响它自己那一次重绘，
///    不会拖慢每一帧的笔迹渲染。
/// 2. 输入先给界面做命中测试，界面返回 true 表示"这次点击我消费了"，
///    引擎就不会把它变成笔画。
/// 3. 界面要改引擎状态，只能通过 <see cref="IUiHost.Commands"/>，
///    不允许直接动文档，否则撤销栈会乱。
/// </summary>
public interface IOverlayUi
{
    /// <summary>调试/统计用的名字。</summary>
    string Name { get; }

    /// <summary>界面是否显示。隐藏时引擎不画它、也不给它输入。</summary>
    bool Visible { get; }

    /// <summary>
    /// 界面这一刻有没有动画在跑。引擎每帧问一次（和 <see cref="QueryBounds"/> 同一套路）：
    /// 只要有一处返回 true，引擎就持续出帧，直到动画结束自动归零。
    ///
    /// 为什么必须有这个出口：引擎只在"有脏区或有东西在动"时才渲染一帧，
    /// 而"在动"原来只算激光、正在书写、复制闪一下。界面在 <see cref="Render"/>
    /// 里调 <see cref="IUiHost.InvalidateUi"/> 设的那点脏，会被同一帧末尾的
    /// `_dirty = false` 抹掉——**展开动画会停在第一帧**。
    ///
    /// 规矩：动画期间返回 true，**结束时必须自己变成 false**，
    /// 否则空闲时也会一直出帧（那是笔记本电池最恨的一种 bug）。
    /// </summary>
    bool IsAnimating { get; }

    /// <summary>引擎装配时调用一次，界面从这里拿到命令入口与状态。</summary>
    void Attach(IUiHost host);

    /// <summary>
    /// 布局。屏幕尺寸/DPI 变化时调用。
    /// 界面在这里算出自己占用的矩形并返回（引擎据此做命中测试与缓存分配）。
    /// </summary>
    RectF Layout(RectF screen, float dpiScale);

    /// <summary>
    /// 推进一帧界面状态（动画、贴边隐藏、悬停提示……）。
    ///
    /// 引擎在**读取 <see cref="QueryBounds"/> 之前**调用一次。界面必须把"会改变
    /// 自己的位置/占位"的状态推进放在这里，而不是 <see cref="Render"/> 里：
    /// 引擎先用 QueryBounds 算脏区和输入小窗，再画；如果 Render 里才改位置，
    /// 这一帧就会"按新位置画、擦旧位置"，轻则闪一下，重则原地留残影。
    ///
    /// 默认空实现，老界面不受影响。
    /// </summary>
    void PrepareFrame() { }

    /// <summary>
    /// 界面这一刻实际占用的外接矩形（逻辑屏幕坐标）。
    ///
    /// 和 <see cref="Layout"/> 的区别很重要：Layout 只在尺寸/DPI 变化时调用，
    /// 而界面的占位会随它自己的状态变——悬浮条被拖动、展开调色板、折叠收起、
    /// 或者干脆暂时消失。引擎每帧都问这个方法一次，拿到的矩形用来做**绘制裁剪与脏区计算**
    /// （命中测试与接输入小窗用的是 <see cref="QueryInputRects"/>，避免弹层之间取并集
    /// 后把空白也吞成"界面地盘"）。返回空矩形表示"这一刻我不占地方"。
    ///
    /// </summary>
    RectF QueryBounds();

    /// <summary>
    /// 界面**真正能接输入**的矩形（逻辑屏幕坐标，可多块；块与块之间的空白不算）。
    ///
    /// 和 <see cref="QueryBounds"/> 的区别：后者是绘制裁剪/脏区用的外接矩形，可能因为
    /// 属性卡片、取色板、字号菜单同时打开而变成一大块并集；若拿它当输入地盘，弹层周围
    /// 的空地就会写不上。这里只报实际可见、可交互的那几块。默认回退到 QueryBounds，
    /// 老界面不受影响。
    /// </summary>
    void QueryInputRects(List<RectF> into)
    {
        var b = QueryBounds();
        if (!b.IsEmpty) into.Add(b);
    }

    /// <summary>这一点（逻辑屏幕坐标）是不是界面自己的可交互地盘。</summary>
    bool InputHitTest(float x, float y) => QueryBounds().Contains(x, y);

    /// <summary>主条**那一条**（不含上带/弹层）的占用矩形；收藏弹窗默认位置用它算上沿。</summary>
    RectF BarBounds => ChromeBounds;

    /// <summary>主栏 + 退出尾键 + 展开态二级栏（不含临时属性卡片）；旧实现回退 <see cref="ChromeBounds"/>。</summary>
    RectF BarAnchorBounds => ChromeBounds;

    /// <summary>
    /// **主条本身**的占用矩形（不含分类下拉、动作菜单这类临时弹层），逻辑屏幕坐标。
    ///
    /// 收藏面板贴着工具条上沿往上长，位置必须只认"工具条在哪儿"；如果直接读
    /// <see cref="QueryBounds"/>，一开下拉菜单（弹层比工具条高）面板就会跟着往上跳。
    /// 默认实现回退到 <see cref="QueryBounds"/>，老界面不受影响。
    /// </summary>
    RectF ChromeBounds => QueryBounds();

    /// <summary>
    /// 界面**会画到 <see cref="QueryBounds"/> 外面**的那一圈余量（逻辑像素），默认 0。
    ///
    /// 引擎是按 QueryBounds 裁剪界面绘制的。可界面偏偏有"必须画在外面"的东西——
    /// 投影、浮出的预览。不给这一圈，它们会被裁掉：**屏幕上什么都看不见，
    /// 而离屏出图看得见**（那条路不裁剪），于是"图里好好的、真机上是空的"。
    ///
    /// 为什么不干脆把 QueryBounds 放大：那份矩形同时是**命中测试与输入小窗**的矩形，
    /// 放大等于"面板旁边一圈点不动、画不了线"。所以这里把"占地方"和"画出来"分开。
    ///
    /// 给默认实现是为了不打扰已有的界面实现（它们确实没有画到外面的东西）。
    /// </summary>
    float PaintMargin => 0f;

    /// <summary>
    /// 绘制界面内容。坐标系原点 = 界面矩形左上角（引擎已经把画布平移到那里）。
    /// **只在缓存失效时被调用**，界面可以放心在里面做复杂绘制。
    /// </summary>
    void Render(ID2D1DeviceContext ctx, UiTheme theme);

    /// <summary>指针按下。返回 true = 这次输入归界面，引擎不再当笔画处理。</summary>
    bool PointerDown(in UiPointerEvent e);

    /// <summary>指针移动（含悬停）。返回 true 表示界面消费。</summary>
    bool PointerMove(in UiPointerEvent e);

    /// <summary>
    /// 鼠标滚轮。默认不消费，交给画布；打开的面板/说明页可以接过去滚动内部内容。
    /// 坐标是界面逻辑坐标；delta 和 Win32 WM_MOUSEWHEEL 同号（向下为负）。
    /// 只有指针落在界面上时引擎才会调用。
    /// </summary>
    bool Wheel(float x, float y, int delta) => false;

    /// <summary>
    /// 指针离开了界面这一块。
    ///
    /// 为什么必须有这个出口：引擎只会把**落在界面矩形内**的移动转给界面，
    /// 所以"指针什么时候走了"界面自己是算不出来的。而这件事有真实后果——
    /// 贴边隐藏要"移开一会儿才收"、悬停展开要收回去，都靠它。
    /// </summary>
    void PointerLeave();

    /// <summary>系统取消指针捕获，撤销待执行点击和拖动。</summary>
    void PointerCancel() => PointerLeave();

    /// <summary>指针抬起。</summary>
    bool PointerUp(in UiPointerEvent e);

    /// <summary>
    /// **双指纵滑**（2026-11-07）：设置页这类"整页滚动"的界面要接住它。
    /// 坐标是界面逻辑坐标（和 PointerDown/Move 同一套），Dy 是这一次的纵向量（逻辑像素），
    /// Vy 是松手速度（逻辑像素/毫秒）。返回 true = 界面消费，引擎不再滚画布。
    /// </summary>
    bool TouchScroll(in UiTouchScrollEvent e) => false;

    /// <summary>引擎状态变化（工具/颜色/粗细/撤销深度等），界面据此刷新显示。</summary>
    void OnStateChanged(in UiState state);

    /// <summary>
    /// F1 打开/关闭界面自己的使用说明。默认空实现，只有带帮助层的界面需要覆写。
    /// 放在接口上是为了让引擎能把 F1 转给界面，而不需要认识 InkUi 的具体类型。
    /// </summary>
    void ToggleHelp() { }

    /// <summary>
    /// 使用说明打开时优先吃掉键盘（Esc/F1 关闭、左右切页；其它键也不许落到画布）。
    /// 返回 true = 这个按键已被说明层消费。默认 false。
    /// </summary>
    bool HandleHelpKey(int vk) => false;

    /// <summary>
    /// 取色板里的色值输入框优先吃键盘（0-9/A-F、Backspace、Enter、Esc）。
    /// 返回 true = 这个按键已被输入框消费；默认 false，不影响老界面。
    /// </summary>
    bool HandlePickerKey(int vk, bool ctrl) => false;

    /// <summary>当前界面有正在输入文字的控件，翻页键应留给编辑。</summary>
    bool KeyboardTextEditing => false;

    /// <summary>
    /// 设置页「快捷键」正在录入时，已注册的全局热键会以 WM_HOTKEY 到达（没有 WM_KEYDOWN）：
    /// 交给界面按候选组合处理。返回 true = 已消费，引擎不触发原动作。默认 false。
    /// </summary>
    bool HandleUiHotkey(uint modifiers, uint vk) => false;

    /// <summary>
    /// 页面级键盘（Tab/方向键/Enter/Space 等）。只在页面打开时接管；
    /// 返回 true = 这次按键已被页面消费，引擎不再往画布/键位表传。默认 false。
    /// <paramref name="repeat"/> = 按住产生的自动重复（Enter/Space 不应重复执行）。
    /// </summary>
    bool HandleUiKey(int vk, bool ctrl, bool shift, bool alt, bool repeat) => false;

    /// <summary>
    /// Esc：先关最上面那层界面（AI 面板 / 更多 / 色板）。返回 true = 这次 Esc 归界面，
    /// 引擎不再往画布/键位表传。默认 false，给不需要的界面用。
    /// </summary>
    bool HandleEscape() => false;

    /// <summary>
    /// 第二个进程又启动了一次或后台待命被叫醒：退出穿透，并把收起的工具条展开。
    /// 默认空实现，给只需要“提到前面”的界面用。
    /// </summary>
    void Activate() { }

    /// <summary>
    /// 可选：当前界面能否切换到指定 Profile（产品 FullUi 按 profiles 目录校验）。
    /// 默认 false = 不支持运行时 Profile 切换（自检/无界面宿主保持原样）。
    /// </summary>
    bool CanActivateProfile(string id) => false;

    /// <summary>
    /// **托盘兜底入口**：打开「更多 → 设置（常规页）」。
    /// 默认空实现（无界面 / 自检宿主不需要）。
    /// </summary>
    void ShowSettings() { }

    /// <summary>导入配置后热刷新工具栏布局/主题/偏好（默认空实现，避免破坏自检/无界面宿主）。</summary>
    void ReloadFromConfig() { }
}

/// <summary>引擎提供给界面的能力。</summary>
public interface IUiHost
{
    /// <summary>改引擎状态的唯一入口。</summary>
    IEngineCommands Commands { get; }

    /// <summary>引擎当前状态（只读快照）。</summary>
    UiState State { get; }

    /// <summary>屏幕范围（虚拟桌面坐标）。</summary>
    RectF Screen { get; }

    /// <summary>
    /// **主屏的工作区**（逻辑像素）：屏幕减掉任务栏之后剩下的那块矩形。
    /// 界面算"默认位置"用它——见 <c>InkEngine.PrimaryWorkArea</c> 的注释（用户 2026-09-27）。
    /// </summary>
    RectF WorkArea { get; }

    /// <summary>DPI 缩放（纯 DPI；界面逻辑单位→物理像素还要叠 UiScale，见 <see cref="UiScale"/>）。</summary>
    float DpiScale { get; }

    /// <summary>
    /// 当前**界面缩放档**（见 <see cref="UiScalePresets"/>；1 = 标准）。
    /// 设置页那一行显示/循环用它——命令行 `--uiscale` 只覆盖本次运行时也能显示对。
    /// 注意：界面自己的坐标仍然是"界面逻辑像素"，引擎在换算物理像素时会把这个乘数一起带上。
    /// </summary>
    float UiScale { get; }

    /// <summary>
    /// 本进程的界面缩放是否由命令行 `--uiscale` 覆盖（只覆盖本次运行、不落盘）。
    /// 界面启动 Profile 时据此跳运行期推送，避免把 CLI 值写进持久偏好或覆盖 CLI 显示；默认 false。
    /// </summary>
    bool UiScaleFromArg => false;

    /// <summary>
    /// true 表示这是"换回同一个界面"，不是首次接入。界面据此决定要不要重新
    /// 采纳引擎给的屏幕尺寸——重新采纳会把界面摆到按另一套坐标算的位置上。
    /// </summary>
    bool IsReattach { get; }

    /// <summary>
    /// 开机自启且尚未唤醒时，界面 Attach 进入“箭头 + 小球收起”；
    /// 手动启动或唤醒后展开工具条。
    /// </summary>
    bool StartupMode => false;

    /// <summary>
/// 聚焦放大开着吗（「聚焦」格点亮 / 提示文案用）。默认 false。
/// </summary>
bool FocusActive => false;

    /// <summary>聚焦缩放菜单里的拖动平移状态（工具格高亮用）。默认 false。</summary>
    bool FocusPan => false;

    /// <summary>
    /// 文字工厂。界面画图标/标签用它创建 <c>IDWriteTextFormat</c>，
    /// 不必自己再建一套 DirectWrite。
    /// </summary>
    IDWriteFactory TextFactory { get; }

    /// <summary>Direct2D 工厂。界面要画自定义几何（路径）时用它创建。</summary>
    ID2D1Factory1 PathFactory { get; }

    /// <summary>
    /// 一个窗口一个文字输入宿主。默认 null（老界面/自检不受影响）；
    /// 新页面用它 Begin/UpdateRect/Commit/Cancel，不要自己 CreateWindowEx。
    /// </summary>
    ITextInputService TextInput => null;

    /// <summary>
    /// 设置页「AI 服务」的数据入口。默认 null；新页面通过它 Load/Save/Delete/Fetch，
    /// 不直接碰 OcrProviders/OcrClient 内部类型。
    /// </summary>
    IAiApiUiService AiApi => null;

    /// <summary>引擎的单调时钟（毫秒）。动画与"几秒后自动隐藏"用这个。</summary>
    double NowMs { get; }

    /// <summary>
    /// 引擎的实时"正在写"标志（**不走 <see cref="State"/> 快照**）。
    ///
    /// 为什么需要它：`State` 是缓存快照，落笔 / 抬手这种高频动作不一定每次都
    /// 把它打脏；界面读 `State.IsDrawing` 可能拿到上一帧的 false（2026-12-09
    /// 自检实测：写完整整一秒仍是 false，色带冻结 / 写字余温全部失效）。
    /// 这里只是读一个 bool 字段，O(1)、无分配。
    /// </summary>
    bool IsDrawingNow => false;

    /// <summary>
    /// 新加的笔画数量。界面每帧拿它和自己上次看到的值比一下，就能知道
    /// "画布刚变了"，从而立刻刷新按钮的可用状态。
    ///
    /// 为什么需要它：按钮的灰/亮是靠状态回调驱动的，而状态回调只在"工具、颜色、
    /// 粗细"这些设置变化时触发。老师写完一笔时画布变了、但设置没变，清空按钮
    /// 就一直是灰的，得再点一下别的东西才亮——这是实测发现的 bug。
    /// </summary>
    int DocumentVersion { get; }

    /// <summary>
    /// 告诉引擎"我的外观变了，请重画我的缓存"。
    /// 悬停高亮、按钮按下、数值变化时都要调这个。
    /// **不要每帧调**——那就等于每帧重画界面，等于白做缓存。
    /// </summary>
    void InvalidateUi();

    /// <summary>
    /// 读一条**界面自己的**偏好（深色主题、贴边隐藏、档位、钉住……）。
    /// 返回 null = 没有存过，界面用自己的默认值。
    ///
    /// 为什么放在引擎这边：配置文件只有一个，读写规则（只写差异、坏了不影响启动）
    /// 已经写在 <see cref="InkSettings"/> 里了，界面不该再自己实现一遍。
    /// **引擎只当仓库**：它不认识这些键的含义，界面说存什么就存什么。
    /// </summary>
    string GetPref(string key);

    /// <summary>
    /// 当前设置文件的完整路径（界面只用来定位同目录的 profiles\，不要直接改它）。
    /// 自检宿主可返回空：界面就跳过 Profile 持久化。默认空。
    /// </summary>
    string SettingsPath => "";

    /// <summary>启动/切换请求指定的 Profile id（`--profile` 或单实例交接）；空 = 按 active.txt/legacy 解析。</summary>
    string RequestedProfileId => "";

    /// <summary>当前是否处于自检/离屏出图模式（仅 Attach 启动时读一次，不进每帧）。</summary>
    bool IsSelfCheck => true;

    /// <summary>读剪贴板纯文本（色值输入框 Ctrl+V 用）。默认没有。</summary>
    string GetClipboardText() => null;

    /// <summary>
    /// 记一条界面偏好。传 null = 回到默认（引擎会把这一项删掉，不会写进配置文件）。
    /// </summary>
    void SetPref(string key, string value);

    /// <summary>
    /// 某个动作**当前生效的键位文本**（如 "Ctrl+P"；没有绑定返回 null）。
    /// 悬停提示用它——键位的唯一起源是引擎的 <c>KeyBindings</c>，界面不自抄一份：
    /// 用户改了 `settings.json`（甚至把某个键取消掉）之后，提示跟着变。
    /// </summary>
    string KeyText(KeyAction action);

    /// <summary>
    /// 设置页「快捷键」按作用域查一项键位只读视图（含是否绑定/是否默认/启动注册失败原因）。
    /// 默认返回未绑定；产品宿主转发引擎的 KeyBindings，不进 SnapshotState。
    /// </summary>
    HotkeyView GetHotkeyView(bool isGlobal, KeyAction action) => default;

    /// <summary>
    /// 界面把自己的**浮层主题**推给引擎：选中操作条、颜色/粗细/层级面板、导出格式面板、
    /// 旋转读数都用它的颜色与投影画。
    ///
    /// 为什么要有这一条：浮层和工具条**必须是同一套颜色与投影**（"操作条和工具条要是一家"），
    /// 而它们分别在两个工程里画。各写一份的下场实测过一次——浅色主题改完，
    /// 工具条有了冷灰描边和五层投影，操作条还是蓝灰描边、**一层投影都没有**，
    /// 挨在一起一眼就能看出不是一套。
    ///
    /// 边界不变：**引擎不解释偏好**。谁该用深色是界面的事，界面换主题就推一次，
    /// 引擎照单画；不推 = 引擎用 <see cref="UiTheme.Default"/> 兜底。
    /// </summary>
    void SetFloatingTheme(UiTheme theme);
}

/// <summary>
/// 课堂计时器的四种模式（「更多 → 课堂」页选，运行卡片画在引擎侧）。
///
/// 各入口彼此独立（2026-10-02 用户拍板）：倒计时有预设与 ±1 分步进，
/// 正计时只有分秒，秒表多两位小数——老师和学生报数时读的是不同的精度。
/// 2026-11-16 追加「时间」：只读本机时钟，不参与计时状态机。
/// </summary>
public enum TimerMode
{
    /// <summary>倒计时：到 0 响一声、闪三下，停在 00:00（再点一下从头开始）。</summary>
    Countdown = 0,
    /// <summary>正计时：从 0 往上（MM:SS / H:MM:SS）。</summary>
    CountUp = 1,
    /// <summary>秒表：从 0 往上，显示到 0.01 秒。</summary>
    Stopwatch = 2,
    /// <summary>时间：只显示本机 <c>HH:mm</c>（24 小时），没有开始/暂停/重置。</summary>
    Clock = 3,
}

/// <summary>
/// 桌面批注「点击箭头」的三种行为（2026-12-27 升级：原二态「箭头清屏」）：
///   · HideInk（默认）= 进穿透并隐藏桌面墨迹；
///   · ClearInk = 进穿透前清空当前桌面这一屏（兼容老配置 clearOnArrow="1"）；
///   · KeepInk = 进穿透但保留桌面墨迹可见（不触发清屏）。
/// 只在桌面批注生效；白板 / PDF / PPT 放映仍按各自既有规则。
/// </summary>
public enum ArrowActionMode
{
    HideInk = 0,
    ClearInk = 1,
    KeepInk = 2,
}

/// <summary>
/// 「点击箭头」行为偏好的解析 / 存储 / 循环（稳定旧键 `clearOnArrow`，兼容老用户）：
///   · 缺失 / "0" / 非法值 → HideInk；
///   · "1" → ClearInk（老版二态开关的"开"）；
///   · "keep" / "2" → KeepInk。
/// </summary>
public static class ArrowActionModePrefs
{
    public const string PrefKey = "clearOnArrow";

    public static ArrowActionMode Parse(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return ArrowActionMode.HideInk;
        return raw.Trim().ToLowerInvariant() switch
        {
            "1" => ArrowActionMode.ClearInk,
            "keep" => ArrowActionMode.KeepInk,
            "2" => ArrowActionMode.KeepInk,
            _ => ArrowActionMode.HideInk,
        };
    }

    public static string Store(ArrowActionMode mode) => mode switch
    {
        ArrowActionMode.ClearInk => "1",
        ArrowActionMode.KeepInk => "keep",
        _ => null,                      // HideInk 是默认值：不写项
    };

    public static ArrowActionMode Next(ArrowActionMode mode)
        => (ArrowActionMode)(((int)mode + 1) % 3);
}

/// <summary>界面对引擎的全部操作能力。刻意做窄，防止界面越权。</summary>
public interface IEngineCommands
{
    void SetTool(Tool tool);

    /// <summary>
    /// 换一档**界面缩放**（工具条 / 色带 / 抽屉 / 设置页的整体大小；档表见 `UiScalePresets`）。
    /// 立刻生效；"该存哪一项"由界面负责（见 FullUi.ActivateRow 的 "uiscale"）。
    /// </summary>
    void SetUiScale(float scale);

    /// <summary>面板点橡皮格：切回上次用的橡皮形态（整笔/面积），顺手关穿透。</summary>
    void SetEraserPreferred();
    /// <summary>
    /// **换下一档抛物线开口方向**（向上 → 向右 → 向下 → 向左 → 向上）。
    ///
    /// 只动"下一笔抛物线朝哪开"，**不改已经画好的那些**——用户 2026-09-20 明确说
    /// "不打算从选中框调朝向"。入口在图形面板：那一格**已经选中抛物线时再点一次**。
    /// </summary>
    void CycleParabolaAxis();
    /// <summary>
    /// **换下一档直线的线型**（实线 → 虚线 → 点线 → 实线）。
    ///
    /// 只动"下一笔直线用什么线型"，**不改已经画好的那些**（那些各存各的，要改走
    /// 选中后的操作条面板）。入口和抛物线同一个位置：图形面板里「直线」那一段
    /// **已经选中直线时再点一次**——用户 2026-09-20 要的就是"省几个空间格"，
    /// 不为虚线直线 / 点线直线各开一格。
    /// </summary>
    void CycleLineDash();

    /// <summary>「点击箭头」三选一行为（只在桌面批注生效，见 <see cref="UiState.ArrowAction"/>）。</summary>
    void SetArrowActionMode(ArrowActionMode mode);
    /// <summary>点箭头时调用：满足条件才清空桌面这一屏（引擎自己判，白板/PPT/文档不动）。</summary>
    void ClearDesktopOnArrow();
    /// <summary>
    /// **换下一档立体**：3 → 4 → 5 → 6 → 3（底面几边形）——只动**当前工具那一格**，
    /// 另外两格的档**不受影响**（各记各的，见 <see cref="UiState.SidesOf"/>）。
    ///
    /// 和 <see cref="CycleLineDash"/> 完全同构：入口是图形面板里那一格
    /// **已经选中它时再点一次**（用户 2026-09-20："做成像直线切换那样切换三四五六"）。
    /// 只动"下一笔用几边形"，**不改已经画好的那些**（它们各存各的）。
    /// </summary>
    void CycleSolidSides();
    /// <summary>
    /// **换下一档"双曲线画不画渐近线"**（有 → 无 → 有）。
    ///
    /// 只动"下一笔双曲线画不画那两条虚线"，**不改已经画好的那些**（它们各存各的）。
    /// 入口和抛物线 / 直线 / 棱柱同一个位置：图形面板里「双曲线」那一段
    /// **已经选中它时再点一次**——用户 2026-09-22 要的就是这个："图标就按照有渐近线和无渐近线"。
    ///
    /// ⚠ 画的过程中**一律画**那两条虚线（它们是画法的向导），松手那一刻才按档收口。
    /// </summary>
    void CycleHyperbolaAsymptotes();
    /// <summary>
    /// **开/关图库面板**（"我的图形"，2026-09-22 用户要的"图像收藏"）。
    ///
    /// 入口：图形面板那一格的**最后一段**「图库」（那一段是动作、不是图形工具，
    /// 见 `FullUi.LibrarySegment`）。面板本身由引擎画（缩略图是现场画笔迹，不是位图），
    /// 所以界面这边只需要这一句开关。
    /// </summary>
    void ToggleLibraryPanel();
    /// <summary>关掉收藏/图形面板（不管当前是收藏页还是图形页）；没开时是空操作。</summary>
    void CloseLibraryPanel();
    /// <summary>图形入口：打开统一面板的「图形」页；已开在图形页则关。</summary>
    void ToggleShapesPanel();

    /// <summary>AI 菜单「识别到文本框」：识别选中内容，放进普通文本框（保留原墨迹）。</summary>
    void RecognizeToTextBox();

    /// <summary>「日志与反馈」：在给定逻辑坐标上开一个原生单行输入框（最多 240 字）。</summary>
    void BeginLogNoteEdit(float x, float y, float w, float h);
    /// <summary>「日志与反馈」：结束输入。accept=false = 放弃这次编辑（保留原文字）。</summary>
    void EndLogNoteEdit(bool accept);

    /// <summary>AI 作图：把自然语言/解析式在后台解析并插入一张函数图。</summary>
    void InsertAiPlot(string prompt);

    /// <summary>
    /// 插入一个**普通文本框**并直接进入输入（中文/输入法交给系统 EDIT）。
    /// 属于文档对象：可选中、拖动、8 手柄改宽高、撤销、保存。
    /// </summary>
    void InsertTextBox();

    /// <summary>文本工具：改字号（选中文本框时改它；没选中时改下一次的默认值）。</summary>
    void AdjustTextFont(float delta);
    /// <summary>文本工具：直接设**下一次输入**的默认字号（色带字号菜单用）。</summary>
    void SetTextFont(float size);
    /// <summary>
    /// 文本工具：改**下一次输入**的默认色，并写回当前选中的文字色位
    /// （取色板 / 最近色 / 屏幕吸管提交时调用）。
    /// </summary>
    void SetTextColor(Color4 color);
    /// <summary>选中文字色带的第 <paramref name="slot"/> 个色位（0..3），不改色位里的颜色。</summary>
    void SelectTextSwatch(int slot);
    /// <summary>打开文字取色板前记下要改的是哪个色位（取色板提交时写回这一格）。</summary>
    void BeginTextColorPick(int slot);
    /// <summary>文本工具：结束当前文字编辑（Ctrl+Enter / 再点文本格 / 点画布外面都走这里）。</summary>
    void CommitTextEdit();

    /// <summary>收藏面板：切到某个分类（`"all"` = 全部）。只改筛选，不搬条目。</summary>
    void SetLibraryCategory(string id);
    /// <summary>收藏面板：新建一个分类（自动命名 第一类/第二类…），并切过去。</summary>
    void CreateLibraryCategory();
    /// <summary>收藏面板：删分类（条目移到未分类，绝不删条目）。</summary>
    void DeleteLibraryCategory(string id);
    /// <summary>清空回收站（永久删除）。返回删了几个。</summary>
    int EmptyLibraryTrash();
    /// <summary>把勾选的条目移到某个分类（回收站 = 软删除）。</summary>
    void MoveLibraryEntry(string categoryId);
    /// <summary>把勾选的条目删掉（收藏里 = 进回收站；回收站里 = 永久）。</summary>
    void DeleteLibrarySelection();
    /// <summary>用画布上当前选中的对象覆盖收藏面板里选中的那一条。</summary>
    void UpdateLibraryEntryFromSelection();
    /// <summary>
    /// **换下一档"椭圆（带焦点）画不画焦点三角形"**（有 → 无 → 有）。
    ///
    /// 两档都是"椭圆 ＋ 两个焦点"，差别只在**连不连** F₁P、F₂P 那两条边
    /// （用户 2026-09-22 定的口径："还是画焦点，只是不连三角形"）。
    /// 入口同上：那一格**已经选中它时再点一次**；只动"下一笔"，不改已经画好的。
    /// </summary>
    void CycleEllipseFocusTriangle();
    void SetColor(Color4 color);
    /// <summary>激光笔自己的颜色（不改笔色 / 荧光笔色）。</summary>
    void SetLaserColor(Color4 color);
    /// <summary>选中激光自己的第 <paramref name="slot"/> 个色位。</summary>
    void SelectLaserSwatch(int slot);
    /// <summary>把颜色写进激光的第 <paramref name="slot"/> 个色位并立即使用。</summary>
    void SetLaserSwatchColor(int slot, Color4 color, bool rememberRecent);
    /// <summary>对激光色位开屏幕吸管。</summary>
    void BeginLaserColorPick(int slot);
    /// <summary>选中工具带里的自定义色（不改变已保存的自定义颜色）。</summary>
    void SelectCustomPenColor();
    /// <summary>把颜色写入自定义槽并立即选中；取色板 / 屏幕吸管提交时调用。</summary>
    void SetCustomPenColor(Color4 color);
    /// <summary>选中笔的第 <paramref name="slot"/> 个色位（0..7），不改色位里的颜色。</summary>
    void SelectPenSwatch(int slot);
    /// <summary>
    /// 把颜色写进笔的第 <paramref name="slot"/> 个色位并立即选中。
    /// <paramref name="rememberRecent"/> = false 时只改色位、不写“最近使用”（固定常用色走这条）。
    /// </summary>
    void SetPenSwatchColor(int slot, Color4 color, bool rememberRecent);
    /// <summary>选中荧光笔的第 <paramref name="slot"/> 个色位（0..4），不改色位内容。</summary>
    void SelectHighlighterSwatch(int slot);
    /// <summary>
    /// 把颜色写进荧光笔的第 <paramref name="slot"/> 个色位，并套这个色位自己的浓度。
    /// <paramref name="normalize"/> = true 先做“高亮化”（HSV/吸管取色）。
    /// </summary>
    void SetHighlighterSwatchColor(int slot, Color4 color, bool rememberRecent, bool normalize);
    /// <summary>改荧光笔第 <paramref name="slot"/> 个色位的浓度档（0..4）。</summary>
    void SetHighlighterOpacity(int slot, int level);
    /// <summary>进入屏幕吸管，并把取到的颜色写回指定色位；-1 = 当前选中/最后一格兜底。</summary>
    void BeginScreenColorPickAt(int slot);
    /// <summary>进入屏幕吸管：冻结当前屏幕，点一下取色，Esc 取消。</summary>
    void BeginScreenColorPick();
    void SetWidth(float logicalPx);
    /// <summary>
    /// **笔的线型**（实线 / 虚线 / 点线）。色带条上那个"虚实线切换"用它——
    /// 只影响**以后新画的笔迹**，不碰已经画好的（那些走选中后的操作条面板）。
    /// </summary>
    void SetDash(StrokeDash dash);
    void Undo();
    void Redo();
    /// <summary>
    /// 清空**当前页 / 当前幻灯片 / 当前这一屏**的墨迹（主条垃圾桶单击 / `Ctrl+Shift+C` /
    /// 呼出盘清屏格，都是一步可撤销）。
    /// 整份文档 / 演示文稿的清空走翻页条菜单，不从这里。
    /// </summary>
    void Clear();
    /// <summary>
    /// 穿透开关（「鼠标 / 让给下层」那一格）。**开** = 点击交给下层程序；
    /// **关** = 回到批注，并直接切回画笔（画笔用得最多，省一次点格，2026-10-24 用户定）。
    /// 退出时恢复进穿透前的白板状态。
    /// **文档模式里用户开不了穿透**（那格变成"手掌"，2026-11-15）：引擎会挡下并给一句提示，
    /// 课堂计时/点名那条内部强制路径不走这里（见引擎的 force）。
    /// </summary>
    void SetPassThrough(bool on);
    /// <summary>桌面定格开/关（锁住笔迹、底下文件可翻页；再调用一次解锁并保持当前工具）。</summary>
    void ToggleFreeze();
    /// <summary>
    /// 文档「手掌」开关（2026-11-15：PDF 模式像放映）。文档开着时主条那格就是它：
    /// 开 = 画布拖动改拖页（上下滚相机，不落墨），关 = 回到当前工具。
    /// 没有文档时是空操作（那一格回到普通穿透格）。
    /// </summary>
    void ToggleDocPan();
    /// <summary>
    /// 文档缩放到指定倍数（1 = 100%，范围 50%~300%；围绕视口中心）。
    /// 文档没开时是空操作。底部条上的百分比档位 / 快捷键走它。
    /// </summary>
    void SetDocZoom(float zoom);
    /// <summary>放大一档（50/75/100/125/150/200）。文档没开时是空操作。</summary>
    void DocZoomIn();
    /// <summary>缩小一档（到 50% 就停）。文档没开时是空操作。</summary>
    void DocZoomOut();
    /// <summary>临时开关批注键盘模式（取色板色值输入框要收键盘）。</summary>
    void SetKeyboardMode(bool on);
    /// <summary>
    /// 打开/关闭“开机自动启动”。写当前用户的 Run 键，不要求管理员。
    /// 失败时保持原状态；真实状态以 <see cref="UiState.AutoStartOn"/> 为准。
    /// </summary>
    void SetAutoStart(bool on);    /// <summary>
    /// 重新读一次自启状态（任务管理器可能在软件运行期间改过开关）。
    /// 设置页打开时调用，不写注册表。
    /// </summary>
    void RefreshAutoStart();

    /// <summary>把 InkTeach 加入/移出 PDF/PPT 的“打开方式”和右键菜单；不改默认关联。</summary>
    void SetFileOpenWith(bool on);
    /// <summary>重读一次打开方式注册状态（安装器/注册表可能在运行期间改过）。</summary>
    void RefreshFileOpenWith();

    /// <summary>在桌面创建/移除「InkTeach / 白板 / 视频展台」三个快捷方式（绿色便携版可用）。</summary>
    void SetDesktopShortcuts(bool on);
    /// <summary>重读一次桌面快捷方式状态（用户可能在运行期间手动增删过）。</summary>
    void RefreshDesktopShortcuts();
    /// <summary>
    /// 白板开关。开=给画布铺一层不透明底色（遮住桌面，像一块白板）；
    /// 关=透明批注，直接写在别的程序上面。
    /// **文档开着时它就是"再来一张纸"**——白板画在文档上面（盖住页图），关掉就回到文档。
    /// </summary>
    void SetBoard(bool on);

    /// <summary>白板的底色（白/绿/黑）。换底色会整层重画，和开关同理。</summary>
    void SetBoardColor(Color4 color);

    /// <summary>
    /// 白板底纹：<paramref name="pattern"/> 0 = 无、1 = 方格、2 = 横线；
    /// <paramref name="stepLogical"/> 是间距（逻辑像素，8～240）。
    /// 和板色一样，它是**画进分块缓存**的：换一次整层重铺一次，平时零开销。
    /// </summary>
    void SetBoardPattern(int pattern, float stepLogical);

    /// <summary>
    /// 截图模式：<paramref name="hideInk"/> true = **隐藏窗口截图**（抓之前把覆盖层藏起来，
    /// 拍到的只有下层内容——屏幕上"我们的笔迹和工具条整个消失"）；false = **截图**
    /// （连板书一起拍，只把我们的取景层藏掉）。参考 InkClass 的两项菜单
    /// （快速截图 / 隐藏界面截图）。
    ///
    /// 它只**换档**、不进取景；真进取景是 <see cref="EnterCapture"/>（8.3.1：
    /// 面板上点哪一段，就用哪种模式进屋）。
    /// </summary>
    void SetCaptureHideInk(bool hideInk);
    /// <summary>下一次进截图直接套满整个虚拟桌面（只生效一次）。</summary>
    void SetCaptureFullScreen(bool full);

    /// <summary>压感曲线的三个参数（轻写倍率 / 重写倍率 / Gamma）。</summary>
    void SetPressureCurve(float min, float max, float gamma);

    /// <summary>
    /// **进入截图取景**（8.3.1，照微信的节奏）：整屏立刻灰下来（遮罩 + 冻结帧当底）、
    /// 系统十字全程跟着、顶部一行提示 + 右上角「✕ 取消」。
    ///
    /// 入口是面板「截屏」格上带里的那两个模式段（点哪段 = 用哪种截法进屋）。
    /// <see cref="SetCaptureHideInk"/> 负责"选哪种"，这一条负责"进屋"。
    /// </summary>
    void EnterCapture();

    /// <summary>
    /// **白板的不透明度**（0.35～1，1 = 实心）。调小 → 下面的题目隐约透出来，
    /// 而**笔迹照样是实的**（半透明只作用于底色那一层）。
    /// </summary>
    void SetBoardOpacity(float opacity);

    /// <summary>
    /// **整个批注窗口的透明度**（2026-11-25）。档位：1 / 0.85 / 0.70 / 0.55 / 0.40。
    ///
    /// 和 <see cref="SetBoardOpacity"/> 的区别：那是**白板底色**半透明（笔迹仍然实），
    /// 这是**合成期**的整体半透明——笔迹、工具栏、面板一起淡出，能透出下面的 PPT / 桌面。
    /// 命中测试、书写、穿透都不受影响。默认 1（不透明）。
    /// </summary>
    void SetWindowOpacity(float opacity);

    // ---- 四个条各自的设置（2027-01-01，见 BarSetup）：侧边翻页条 / 底部翻页条 / 放大条 / 批注栏 ----
    void SetBarScale(BarKind bar, float scale);
    void SetBarOpacity(BarKind bar, float opacity);
    /// <summary>某个条的开关；<paramref name="left"/> 只对侧边翻页条有意义（左右分开开关）。</summary>
    void SetBarOn(BarKind bar, bool left, bool on);
    void SetBarVertical(BarKind bar, bool vertical);
    void ResetBar(BarKind bar);
    /// <summary>第一次用上四条独立设置时把当时的整体大小、共用透明度抄给四个条（只做一次）。</summary>
    void AdoptBars();
    /// <summary>上课时锁定条位置（设置 → 四个条 顶部开关；默认关，落盘 bars.lock）。</summary>
    void SetBarsLockedInClass(bool locked);

    /// <summary>
    /// **屏幕左右边缘的整页翻页条**（2026-11-25，默认关）。开着时 PPT 放映和白板
    /// 会在左右中部各画三条小方块（上翻 / 页码 / 下翻），透明度和工具栏一致，始终可见。
    /// 文档（PDF / 图片）不加：底部已经有翻页条，不再来第二套入口。
    /// </summary>
    void SetPageEdge(bool on);

    /// <summary>白板 / PDF / 展台窗口是否强制置顶（2026-12-20 起默认开；关 = 普通窗口层礼让会议/录屏置顶窗）。</summary>
    void SetCanvasTopmost(bool on);
    /// <summary>翻页/缩放条待机半透明开关（默认开；立即生效并落盘 pageBarIdleFade）。</summary>
    void SetPageBarIdleFade(bool on);
    /// <summary>翻页条开关（设置 → 课件与白板 / 工具栏预设；立即生效并落盘）。</summary>
    void SetPageBarEnabled(bool on);
    /// <summary>缩放条开关（设置 → 课件与白板；立即生效并落盘）。</summary>
    void SetZoomBarEnabled(bool on);
    /// <summary>合并翻页+缩放条 9 档位置（设置 → 工具栏；立即生效并落盘）。</summary>
    void SetPageBarPosition(PageZoomBarPosition pos);
    /// <summary>悬浮呼出圆点（小白点）开关（设置 → 工具栏）。</summary>
    void SetAssistiveDot(bool on);
    /// <summary>「呼出盘」总开关（默认开；关 = 小白点隐藏 + 快捷键 / 两指手势都不呼出；落盘 radialPalette）。</summary>
    void SetRadialPaletteEnabled(bool on);
    /// <summary>呼出盘扇区显示文字开关（设置 → 快捷呼出，默认关＝简洁纯图标）。</summary>
    void SetRadialLabels(bool on);
    /// <summary>设置 8 扇区中第 index 个槽的动作 ID（设置 → 工具栏）。</summary>
    void SetRadialSector(int index, string actionId);
    /// <summary>恢复 8 扇区出厂默认（设置 → 工具栏）。</summary>
    void ResetRadialSectors();

    /// <summary>
    /// **非课件时工具栏**（沿用 "barOnlyPpt" 落盘键，默认 Off）：
    /// Off = 保持显示；StowEdge = 退放映/关文档后收球贴边；PptOnlyTray = 仅 PPT/白板/文档显示，桌面零痕迹并常驻托盘。
    /// </summary>
    void SetBarIdleMode(BarIdleMode mode);

    /// <summary>
    /// **结束放映**（2026-11-26 用户要的那颗"显示器 + 叉"）：放映时主条在「更多」左边
    /// 多出这一格。和翻页条菜单最后一项**同一条命令**——先落盘当前页墨迹，
    /// 再让放映程序退出放映；PPT 文件本身不动。
    /// 不在放映时是空操作（那一格本来也不存在）。
    /// </summary>
    void EndPptShow();

    /// <summary>
    /// **聚焦放大**（2026-11-30）：放映时 PPT 翻页条上的放大镜格（☰ 左边）。
    /// 开 = 把当前整屏抓成一张图、当"纸"交给画布相机（滚轮 / 双指缩放，笔迹照样写）；
    /// 关 = 相机还原、冻结图释放。Esc / 翻页 / 退出放映也会自动退出。
    /// 不在放映时是空操作。
    /// </summary>
    void ToggleFocus();

    /// <summary>聚焦缩放菜单的拖动平移开关。</summary>
    void ToggleFocusPan();

    /// <summary>
    /// 「设置 → 导出日志…」（2026-10-16 用户定）：把运行日志（+环境摘要）打包成 zip，
    /// 走系统"另存为"——存 U 盘 / 发给开发都能用。自检模式不弹对话框。
    /// </summary>
    void ExportLogs(string note, bool includeOlder);

    /// <summary>
    /// 「设置 → 上传日志…」（2026-10-17 用户定）：把运行日志（zip）**一键传到云端**
    /// （日志收集仓；链路与建仓步骤见 `记录归档\日志上传-方案.md`）——老师机器卡了，
    /// 点一下我们就能拿到数据分析。未配置 / 失败时只提示，改用导出。
    /// </summary>
    void UploadLogs(string note, bool includeOlder);

    /// <summary>
    /// **复制一段文字**（2026-11-03：日志页"点一下复制群号"）。
    /// 只做"显式动作"——用户点了才写剪贴板，不做任何自动写入。
    /// </summary>
    void CopyText(string text);

    /// <summary>
    /// **显示反馈群二维码**（2026-11-03）：整屏一张卡片，点一下 / Esc 关闭。
    /// 图片在 `assets/qq-group.jpg`，跟着安装包走。
    /// </summary>
    void ShowFeedbackQr();

    /// <summary>
    /// **粘贴**：剪贴板里有我们的对象就粘成可编辑对象，否则当图粘到视口左上角。
    /// 和批注内的 `Ctrl+V` 是同一个动作——**给没有键盘的触摸屏 / 手写板留的入口**
    /// （用户 2026-09-17："截图要不要增加一个粘贴功能…如果是触摸屏或者手写板可能没有键盘"）。
    /// </summary>
    void Paste();

    /// <summary>
    /// **复制**：把选中对象写进系统剪贴板（对象格式 + 一张图），供「粘贴」或外部程序用。
    /// 触摸屏没有 `Ctrl+C`，入口在「选择」上带的右端（2026-11-03 用户定）。
    /// </summary>
    void Copy();

    /// <summary>框选工具下的选择方式：矩形框（碰到墨就选中）／自由套索（圈住 80% 才选中）。</summary>
    void SetSelectMode(SelectMode mode);

    /// <summary>
    /// **新画的坐标系要不要网格**。界面在启动时把上次的偏好推一次（见 FullUi.LoadPrefs）。
    ///
    /// 它只影响**以后画的**：已经画在板上的坐标系各存各的（见 Stroke.Grid），
    /// 改这个开关不会动它们——对象要自包含，不能长大了还受一个全局开关摆布。
    /// </summary>
    void SetCoordGridDefault(bool on);

    /// <summary>
    /// 「更多」抽屉里"停顿成型"那一行（**默认开**，见 计划-图形工具.md §四十二）。
    /// 它只管"以后画的那些参不参与"，不动已经画在板上的东西。
    /// </summary>
    void SetDwellShape(bool on);

    /// <summary>
    /// 画笔属性卡底部三态（自由 / 停顿成型 / 智能笔）。
    /// 与设置页「停顿成型」开关双向同步：Free = 停顿关，Dwell = 停顿开，Smart = 抬笔即成型。
    /// </summary>
    void SetPenAssistMode(PenAssistMode mode);

    /// <summary>
    /// **压感 → 粗细**的开关（「更多 → 设置 → 书写 → 压感粗细」，2026-10-01 加）。
    ///
    /// 默认**开**；关掉 = **整块板上的压感笔迹立刻等宽**（湿墨也一样），
    /// 手写板的流畅 / 预测 / 采样路径完全不受影响——它只决定"压力参不参与粗细"。
    ///
    /// ⚠ 这是一条**渲染期**开关：文档里每个点存的压力值和每条笔迹的 `HasPressure`
    /// **一个字节都不动**，重新打开就恢复原来的粗细。和 `--nopressure` 是同一条口径
    /// （那个是给对照实验用的命令行版本，它优先）。
    /// </summary>
    void SetPressure(bool on);

    /// <summary>「设置 → 书写 → 收笔笔锋」：无压感笔迹末尾甩速收尖总开关（默认开）。</summary>
    void SetTaper(bool on);

    /// <summary>「设置 → 书写 → 精细笔迹」：原始输入补点总开关（2026-10-07 加）。</summary>
    void SetFineStroke(bool on);

    /// <summary>「设置 → 书写 → 墨迹预测」：自绘预测尾总开关（2026-10-09 加；**默认关**，2026-10-16 用户定）。</summary>
    void SetPredict(bool on);

    /// <summary>
    /// **触摸模式**（「更多 → 设置 → 书写 → 触摸模式」，2026-10-24 恢复两档）。
    ///
    /// true = 手势模式（默认）；false = **单指书写**——双指手势、≥3 指擦、
    /// 长按选择、轮盘全部停用（闸门在 `TouchGestures.Enabled`）。正在跑的手势
    /// 就地中断，当前这一笔照常收尾。面积橡皮已取消，手势模式也不再用面积判定。
    /// </summary>
    void SetTouchGestures(bool on);

    /// <summary>
    /// 应用当前 Profile 的手势 / 滚轮偏好（FullUi 加载 / 切换 Profile / 设置行改值时调）。
    /// 传入 Profile Preferences 原始键值表，由引擎经 TouchGesturePrefs 统一解析并缓存在内存字段；
    /// 缺省键回退旧 `touch.mode` / `touch.palmLevel` 与默认值。只在状态变更时调用，不进每帧路径。
    /// </summary>
    void ApplyGesturePrefs(IReadOnlyDictionary<string, string> prefs);

    /// <summary>
    /// 应用当前 Profile 的浮动条布局契约（翻页条/缩放条/边缘条；启动 / 切换 Profile 时调一次）。
    /// 只传中性数据（锚点/偏移/items），引擎缓存在值类型里，不进每帧路径；字段 null = 走旧默认几何。
    /// 默认空实现 = 不支持 Profile 浮动条布局（自检/无界面宿主保持旧几何）。
    /// </summary>
    void ApplyBarLayout(UiBarLayoutProfile layout) { }

    /// <summary>
    /// 把当前 4 个浮动条设置 + 翻页/缩放条位置坐标完整采集进 target（学科方案隔离持久化）。
    /// 默认空实现 = 不支持 Profile 条偏好的自检/无界面宿主保持旧行为。
    /// </summary>
    void CaptureBarProfilePrefs(IDictionary<string, string> target) { }

    /// <summary>
    /// 按目标学科方案恢复 bars.* 与条位置：缺失键清空后重载 Bars/位置，只动条相关设置，不碰全局项。
    /// 默认空实现 = 不支持 Profile 条偏好的宿主保持旧行为。
    /// </summary>
    void ApplyBarProfilePrefs(IReadOnlyDictionary<string, string> prefs) { }

    /// <summary>设备与性能统计开关（关闭会停止后续上传并尝试删除旧设备卡）。</summary>
    void SetPrivacyConsent(bool on);

    /// <summary>
    /// 「设置 → 墨迹 → 备份全部数据…」：收藏 / 历史板书 / 设置 / 课件批注打包成 zip。
    /// 不含 PDF / PPT 原文件。弹系统另存为；打包在后台线程做。
    /// </summary>
    void BackupAllData();

    /// <summary>「设置 → 墨迹 → 从备份恢复…」：校验备份包后换入；提示重启。</summary>
    void RestoreFromBackup();

    /// <summary>「设置 → 数据与隐私 → 导出配置…」：仅导出工具栏布局/呼出盘/快捷键/偏好（.inkconfig.json）。</summary>
    void ExportConfig();

    /// <summary>「设置 → 数据与隐私 → 导入配置…」：导入 .inkconfig.json 并热生效。</summary>
    void ImportConfig();

    /// <summary>
    /// 「设置 → 通用 → 界面配置编辑器…」：打开独立 Avalonia 编辑器（与 InkTeach.exe 同目录的
    /// InkTeachProfileEditor.exe），并传入产品 settings 同目录下的 profiles 根目录。
    /// 找不到 / 启动失败只写日志，不抛异常、不影响批注。
    /// </summary>
    void OpenProfileEditor() { }

    /// <summary>界面全屏层（更多 / 说明）开合：收藏弹窗只藏不销毁，关掉恢复。</summary>
    void SetUiOverlay(bool open);
    /// <summary>课堂实时分贝仪：开/关角落分贝悬浮监测（关闭时立即释放麦克风）。</summary>
    void ToggleNoiseMeter();
    /// <summary>
    /// 全屏面板（更多 / 设置）关闭后，界面立刻请引擎刷新一次覆盖层 Z 序与任务栏全屏登记：
    /// 白板/PDF 非置顶态重新拿前台并刷新 MarkFullscreen；桌面/穿透态把覆盖层与接输入小窗抬回任务栏之上。
    /// </summary>
    void RefreshOverlayZOrder();

    /// <summary>设置页实时预览：翻页/缩放合并条（含左右对称对侧条）。</summary>
    void SetPageBarPreview(bool on);

    /// <summary>设置页实时预览：快捷呼出圆盘（on + 选中扇区；-1 = 中央当前工具）。</summary>
    void SetRadialPreview(bool on, int sector = -1);

    // [删除 2026-10-05] `SetPredict(bool)`：墨迹预测开关随老预测系统移除。
    // 恢复见 `已停用-渲染实验.md`。

    /// <summary>
    /// 「更多」抽屉里"坐标系网格"那一行被点了一下。
    /// **选中了坐标系就改它们，没选中就翻"新画的默认值"**（语义见 Engine.ToggleSelectionGrid）。
    /// 返回改了几个对象（0 = 改的是默认值，界面据此决定要不要把偏好落盘）。
    /// </summary>
    int ToggleCoordGrid();

    /// <summary>全选（引擎会顺手把工具切到框选，免得用户以为没生效）。</summary>
    void SelectAll();

    /// <summary>
    /// 整屏翻页：<paramref name="down"/> = 往下翻一屏。
    /// "一屏 = 一页"——相机正好走一个视口高，翻完屏幕上不留半行字；
    /// 往下永远翻得动（画布下面永远多一屏），到顶了往上翻就不动。
    /// </summary>
    void FlipPage(bool down);

    /// <summary>
    /// 重启软件。**先把板书暂存**，再拉起新进程、退出自己，新进程启动时读回来。
    /// 和"界面崩了自动重启"走的是同一条路（见 Recovery）：重启的前提是不丢东西。
    /// 教室里没有键盘的机器上，这是"感觉不对就重开一次"的唯一入口。
    /// </summary>
    /// <summary>
    /// 「更多」抽屉里的「检查更新」被点了一下。
    /// **手动检查最新版通道**；后台静默检查走稳定版通道（落后最新版一版）。
    /// **没配更新源就什么都不做**（只把状态文字改成"未配置更新源"）——这是默认状态，完全正常。
    /// 检查在**后台线程**做（网络最长 15 秒），所以界面绝不会卡。
    /// </summary>
    void CheckUpdate();

    /// <summary>
    /// 已经查到新版本了，再点一下就**下载 → 校验 sha256 → 换壳重启**。
    /// 下载也在后台线程；下完由引擎拉起换壳脚本并自己退出（脚本等我们退了才换文件）。
    /// 校验不过一律不装（宁可留在旧版本）。
    /// </summary>
    void ApplyUpdate();

    void Restart();

    /// <summary>切换语言后重启：**保留当前板书**（先写会话暂存，新进程读回），
    /// 和“重启软件”那条“不恢复本次板书”的语义不同。</summary>
    void RestartForLanguage();

    void Quit();

    /// <summary>
    /// **保存墨迹到 .inkb**（墨迹 A，2026-10-01）：弹系统"另存为"，写整块白板。
    ///
    /// 白板模式有效；**放映中不响应**（`Save(doc)` 只写当前页，手动保存整份 PPT 批注
    /// 是"批注包"的活，见 计划 6.4.1）。结果写进 <see cref="UiState.InkStatus"/>。
    /// </summary>
    void SaveInkFile();

    /// <summary>
    /// **从 .inkb 打开墨迹**（墨迹 A）：弹系统"打开"，**装进白板槽并切到白板**
    /// （2026-10-16 用户定："打开的板书就是白板"；桌面 / 文档 / PPT 的槽不动）。
    ///
    /// 打开前**自动写一份"打开前备份"**（白板槽那 5 份轮转）；失败不动文档、不弹窗，
    /// 结果写进 <see cref="UiState.InkStatus"/>。放映中不响应。
    /// </summary>
    void OpenInkFile();

    /// <summary>
    /// **历史板书**（2026-10-14，用户定）：打开"打开墨迹"那条路的对话框，
    /// **起始目录 = 板书历史目录**（`%LOCALAPPDATA%\InkTeach\History\`）。
    ///
    /// 板书历史是引擎自动留的**白板槽**快照：停手 ≥1.5 秒 + 退出时各留一份，
    /// **不含图片**，总量 1 GB 轮转。从历史里载入和普通"打开墨迹"走同一条路
    /// （先备份当前板书 → 校验 → 替换），所以载入一次不会丢当前这一份。
    /// </summary>
    void OpenInkHistory();

    /// <summary>
    /// 最新的 <paramref name="max"/> 份**板书历史**（最新在前；目录不存在 = 空列表）。
    /// 「最近文档」页的「板书」组用它（每组最多 4 条）；界面不再自己扫盘。
    /// </summary>
    List<(string Path, DateTime LocalTime, long Bytes)> GetBoardHistory(int max);

    /// <summary>
    /// 打开**一条**板书历史（不弹对话框；走"打开墨迹"同一条路：先备份当前白板 → 校验 → 替换）。
    /// 文件已经不在了只写 <see cref="UiState.InkStatus"/>，不崩、不动当前板书。
    /// </summary>
    void OpenBoardHistoryEntry(string path);

    /// <summary>
    /// **保存图片**（2026-10-02「更多 → 墨迹 → 保存图片」）：把**整块板书**渲染成图片
    /// 存盘（默认 JPEG 白底，好发微信/邮件），走系统"另存为"（透明 PNG / JPEG 白底 /
    /// PNG 白底 / BMP 四种照旧）。
    ///
    /// 与选中操作条「导出」的分工：导出只导**选中的**、默认透明底（贴课件/抠图）；
    /// 这里导**整块板书**、默认白底（发学生）。空板书 / 放映中不响应；
    /// 不碰选区、不写剪贴板。结果写进 <see cref="UiState.InkStatus"/>。
    /// </summary>
    void SaveBoardImage();

    /// <summary>
    /// **保存…**（2026-10-16 合并入口：原「保存墨迹」＋「保存图片」，用户定 7→5）：
    /// 一条"另存为"，类型栏三条（图片 JPG / 图片 PNG / 板书 .inkb），**按扩展名分派**：
    /// .inkb → 整份板书文件；图片 → 整块板书出图（白底）。空板书 / 放映中不响应；
    /// 结果写进 <see cref="UiState.InkStatus"/>。
    /// </summary>
    void SaveBoardAny();

    /// <summary>
    /// **打开文档**（图片可多选 / PDF 一份；2026-10-07）：把文件铺成"一叠页"——
    /// 纵向排、可按页翻，笔迹照旧写在上面（页图不进笔迹：不存档、不导出、不回放）。
    /// 弹系统多选对话框；结果写进 <see cref="UiState.InkStatus"/>；放映中不响应。
    /// </summary>
    void OpenDocument();

    /// <summary>
    /// **打开…**（2026-10-16 合并入口：原「打开墨迹」＋「打开文档」，用户定 7→5）：
    /// 一条"打开"收全——板书 .inkb / 图片 / PDF / PPT，**按扩展名分派**（单独 .inkb →
    /// 替换板书、先备份；图片可多选铺页；PPT 直接放映）。放映中不响应；
    /// 结果写进 <see cref="UiState.InkStatus"/>。
    /// </summary>
    void OpenBoardAny();

    /// <summary>
    /// 「更多 → 最近文档」点某一行：按上次那批完整路径**直接重开**（不弹对话框）。
    /// 文件没了就跳过；全没了只回一句提示。返回 true = 已经发起打开。
    /// </summary>
    bool OpenRecentDocument(string[] paths);

    /// <summary>
    /// **关闭文档**：页位图 / 解码缓存 / PDF 文档全放（**批注留在画布上**，不跟着走）。
    /// 当前没有文档时只回一句提示。
    /// </summary>
    void CloseDocument();

    /// <summary>
    /// **开始墨迹回放**（墨迹 C）：按当时的速度重演**当前一屏**的笔迹。
    ///
    /// 只读模式：不动文档/撤销栈/选中；相机锁定；点画布暂停/继续（不落墨）、
    /// 控制条上有播放/暂停、四档倍速、进度、关闭。开始时会顺手关掉穿透。
    /// 这一屏没有笔迹 / 截图取景中 / 放映中（D 之前）都不响应。
    /// </summary>
    void StartReplay();

    /// <summary>停掉回放（退出后一切复原）。</summary>
    void StopReplay();

    /// <summary>
    /// 打开**计时器窗口**（启动器「课堂 → 计时器」）：1:1 复刻 InkClass 的独立居中窗
    /// （浅色面板 + 环形进度 + 开始/重置/最小化/全屏/关闭；倒计时可点数字改时长）。
    /// </summary>
    void OpenTimerCard();

    /// <summary>
    /// 打开**点名窗口**（启动器「课堂 → 点名」）：900×500 居中窗，左结果 / 右人数与抽奖；
    /// 名单读 `%APPDATA%\InkTeach\Names.txt`，抽过的不重复（抽完自动重置）。
    /// </summary>
    void OpenRollCard();

    /// <summary>「随机一人」：自动抽 1 人、出结果 1.5 秒后自动关（InkClass 快捷态）。</summary>
    void OpenRollOne();

    /// <summary>「更多 → 插件」：刷新在线插件清单。</summary>
    void RefreshPlugins() { }

    /// <summary>「更多 → 组件」：只重扫本地已装组件（不联网）。</summary>
    void RescanPlugins() { }

    /// <summary>「更多 → 插件」：下载并安装指定插件。</summary>
    void InstallPlugin(string id) { }

    /// <summary>「更多 → 插件」：卸载指定插件。</summary>
    void UninstallPlugin(string id) { }

    /// <summary>「更多 → 插件」：弹文件框选择本地离线插件包 (.zip) 并安装。</summary>
    void ImportPluginZip() { }

    /// <summary>「更多 → 插件」：拉起并显示已安装的独立进程插件。</summary>
    void LaunchPlugin(string id) { }

    /// <summary>打开/关闭内嵌视频展台模式。</summary>
    void OpenDocCam() { }
    /// <summary>切换内嵌视频展台「手掌拖动画面」模式。</summary>
    void ToggleDocCamHand() { }

    /// <summary>「设置 → 快捷键」录入：两层冲突检测通过才生效、注册并写盘。</summary>
    bool TrySetHotkey(bool isGlobal, KeyAction action, uint modifiers, uint vk, out string error);
    /// <summary>「设置 → 快捷键」清空一项（显式未绑定，落盘 "None"）。</summary>
    bool ClearHotkey(bool isGlobal, KeyAction action, out string error);
    bool SetAnnotationGlobal(KeyAction action, bool enabled, out string error);
    /// <summary>给批注键换一个组合键，并同时让它全局生效；两件事一起成或一起不成。</summary>
    bool TrySetAnnotationGlobalHotkey(KeyAction action, uint modifiers, uint vk, out string error);
    /// <summary>「设置 → 快捷键」恢复某项默认（全局键走真实占用探测）。</summary>
    bool ResetHotkey(bool isGlobal, KeyAction action, out string error);
    /// <summary>「设置 → 快捷键」全部恢复默认。</summary>
    void ResetAllHotkeys();
    /// <summary>
    /// 设置页「快捷键」进入/退出录入态：true = 安装临时 WH_KEYBOARD_LL 钩子（穿透态 /
    /// 焦点在下层窗口时也能收到按键）；false = 立即卸载（稳态零钩子）。
    /// </summary>
    void SetHotkeyCaptureActive(bool active);

    /// <summary>
    /// 画笔属性卡精调区：连续笔宽（1～40 逻辑像素，取整）。和 <see cref="SetWidth"/> 的档位吸附不同，
    /// 只改当前笔宽（不改荧光笔/激光/橡皮）；点 5 个圆点预设仍走 <see cref="SetWidth"/>。
    /// </summary>
    void SetPenWidthFine(float logicalPx);

    /// <summary>
    /// 画笔不透明度（0.10～1.00，默认 1.00）。只作用于画笔新落下的笔画颜色 alpha；
    /// 不改荧光笔 / 激光笔 / 文本框等其它工具，切色板颜色不会重置它。
    /// </summary>
    void SetPenOpacity(float opacity);
}

/// <summary>课堂常用色。界面直接拿它画色板，保证多套界面配色一致。</summary>
public static class InkPalette
{
    /// <summary>默认笔色：正红。屏幕上最醒目，也是老师批改最常用的颜色。</summary>
    public static readonly Color4 PenDefault = new(0.95f, 0.18f, 0.18f, 1f);

    /// <summary>默认荧光笔色：黄。</summary>
    public static readonly Color4 HighlighterDefault = new(1f, 0.85f, 0.15f, 0.32f);

    /// <summary>荧光笔 5 档透明度，从淡到浓；第 3 档 0.32 是旧版手感。</summary>
    public static readonly float[] HighlighterOpacityLevels = { 0.15f, 0.22f, 0.32f, 0.45f, 0.60f };

    /// <summary>
    /// 文本框常用字号档（ClassIn 2026-11-01 实测的六档：10/14/18/24/48/64）。
    /// **引擎和界面共用这一份**：色带字号菜单、文字操作条字号下拉都读它，
    /// 各写一份迟早出现"色带里能选 64、操作条里没有"。
    /// </summary>
    public static readonly float[] TextFontSizes = { 10f, 14f, 18f, 24f, 48f, 64f };

    /// <summary>笔的色板。荧光笔用的是同一组基色，只把透明度调低。</summary>
    public static readonly (string Name, Color4 Color)[] Presets =
    {
        ("红", new Color4(0.95f, 0.18f, 0.18f, 1f)),
        ("橙", new Color4(0.98f, 0.55f, 0.09f, 1f)),
        ("黄", new Color4(0.98f, 0.82f, 0.12f, 1f)),
        ("绿", new Color4(0.13f, 0.70f, 0.33f, 1f)),
        ("青", new Color4(0.10f, 0.72f, 0.78f, 1f)),
        ("蓝", new Color4(0.13f, 0.45f, 0.90f, 1f)),
        ("紫", new Color4(0.55f, 0.28f, 0.86f, 1f)),
        ("黑", new Color4(0.11f, 0.12f, 0.15f, 1f)),
        ("白", new Color4(1f, 1f, 1f, 1f)),
    };

    /// <summary>把笔色换算成荧光笔色：保留色相，降低不透明度。</summary>
    public static Color4 ToHighlighter(Color4 pen) => ToHighlighter(pen, 0.32f);

    /// <summary>
    /// **图形面板的三行**（2026-12-06 从 FullUi 搬到引擎）。
    ///
    /// 搬家的原因：展台底栏的「图形」要和主界面用**同一份**图形表——各写一份的话，
    /// 加一种图形就会漏掉一处（这条教训仓库里吃过好几次）。
    /// 顺序和分组一条都没改：① 高频 8 个（位置冻结）② 4 种曲线 ③ 6 个立体。
    /// </summary>
    public static readonly Tool[][] ShapeRows =
    {
        new[]
        {
            Tool.Line, Tool.Rectangle, Tool.Ellipse, Tool.Circle,
            Tool.Triangle, Tool.Parallelogram, Tool.Arrow,
            Tool.Coordinate,
        },
        new[]
        {
            Tool.ConicEllipse, Tool.Hyperbola, Tool.Parabola,
            Tool.Sine, Tool.Cosine, Tool.Wave, Tool.Tangent,
        },
        new[]
        {
            Tool.Cylinder, Tool.Cone, Tool.ConeFrustum, Tool.Sphere,
            Tool.Prism, Tool.Pyramid, Tool.Frustum,
        },
    };

    /// <summary>
    /// 图形 → 图标名（和主界面 `ShapeIconFor` 同一张表，展台直接调这里）。
    /// 名字对不上的那几张是自绘的，见 `IconAtlas.Draw`。
    /// </summary>
    public static string ShapeIconFor(Tool t) => t switch
    {
        Tool.Rectangle => "square",
        Tool.Ellipse => "oval",
        Tool.Circle => "circle",
        Tool.Triangle => "triangle",
        Tool.Trapezoid => "trapezoid",
        Tool.Sector => "sector",
        Tool.Star => "star",
        Tool.Parallelogram => "parallelogram",
        Tool.RegularPentagon => "pentagon",
        Tool.RegularHexagon => "hexagon",
        Tool.RegularOctagon => "octagon",
        Tool.Polyline => "polyline",
        Tool.Coordinate => "axes",
        Tool.SpaceCoordinate => "spaceaxes",
        Tool.NumberLine => "numberline",
        Tool.Parabola => "parabola",
        Tool.Hyperbola => "hyperbola",
        Tool.ConicEllipse => "ovalFocus",
        Tool.Sine => "sine",
        Tool.Cosine => "cosine",
        Tool.Wave => "wave",
        Tool.Tangent => "tangent",
        Tool.Cylinder => "cylinder",
        Tool.Cone => "cone",
        Tool.ConeFrustum => "conefrustum",
        Tool.Sphere => "sphere",
        Tool.Cuboid => "cuboid",
        Tool.Tetrahedron => "tetrahedron",
        Tool.Prism => "prism4",
        Tool.Pyramid => "pyramid4",
        Tool.Frustum => "frustum4",
        Tool.Arrow => "arrowRight",
        Tool.Line => "line",
        _ => "lineWeight",
    };

    /// <summary>同上，但透明度由调用方给（荧光笔 5 档）。</summary>
    public static Color4 ToHighlighter(Color4 pen, float alpha)
        => new(pen.R, pen.G, pen.B, Math.Clamp(alpha, 0.02f, 1f));

    /// <summary>
    /// 把任意颜色“高亮化”：色相不动，主要把太暗的颜色提亮；饱和度只做很轻的上限，
    /// 避免把现有荧光黄/橙改浅（它们的 S 本来就在 0.85 左右）。
    /// 用于荧光笔的 HSV / 吸管取色——深色直接加 alpha 会变成脏灰/脏棕。
    /// </summary>
    public static Color4 HighlighterBase(Color4 c)
    {
        var (h, s, v) = Hsv.FromRgb(c);
        s = MathF.Min(s, 0.88f);
        v = MathF.Max(v, 0.86f);
        return Hsv.ToRgb(h, s, v);
    }

    /// <summary>
    /// **把基色套到某个对象上**：荧光笔（半透明墨）走 <see cref="ToHighlighter"/>，
    /// 其余原样。判据是"这条墨自己的 alpha"。**只有这一份**——原来这条规则在
    /// `SetSelectionColor` 里手写了一遍，自定义取色板又要用（8.2.0），
    /// 抄第二遍就等着哪天两边不一致。
    /// </summary>
    internal static Color4 ForStroke(Color4 baseColor, Stroke s)
        => s.Color.A < 0.99f ? ToHighlighter(baseColor) : baseColor;

    /// <summary>
    /// **笔的色带顺序**（和界面上那排色片一一对应）。放在引擎层是因为**热键换色要用它**
    /// （Ctrl+P 连按 = 换下一个颜色、按住 1 秒 = 回第一个），见 Engine.CycleBandColor。
    /// 界面那边的 `InkUi.Tokens.Palette` 就是**指向这张表**（别各写一份，会飘）。
    ///
    /// 顺序 = 点笔格切色的顺序：常用的排前面（黑红蓝绿黄橙紫白），深色「包边」垫后。
    /// </summary>
    public static readonly (string Name, Color4 Color)[] PenBand =
    {
        // 2026-09-30 砍到 **8 格**（用户定）：删掉原来的 4 个"深色包边"（深蓝/墨绿/酒红/藏青）——
        // 它们是给"浅底上用白笔包边"做的，老师日常用不到，混在循环里只会让人觉得"越转越暗"。
        // 现在绕一圈 8 下（比 12 下快三分之一），而且全是投影上亮得起来的颜色。
        ("黑", new Color4(0.11f, 0.12f, 0.15f, 1f)),
        ("红", new Color4(0.95f, 0.18f, 0.18f, 1f)),
        ("蓝", new Color4(0.13f, 0.45f, 0.90f, 1f)),
        ("绿", new Color4(0.13f, 0.70f, 0.33f, 1f)),
        ("黄", new Color4(0.98f, 0.82f, 0.12f, 1f)),
        ("橙", new Color4(0.98f, 0.55f, 0.09f, 1f)),
        ("紫", new Color4(0.55f, 0.28f, 0.86f, 1f)),
        ("白", new Color4(1.00f, 1.00f, 1.00f, 1f)),
    };

    /// <summary>
    /// **展台批注的 10 色**（2026-12-07）：两行刚好排满（5×2）。
    /// 和 <see cref="PenBand"/> 的 8 色错开是有意的——主界面色带固定 8 片，
    /// 展台这边多补"青 / 粉"两种课堂常用色；主界面布局不受影响。
    /// 顺序：黑红蓝绿黄（第一行）／橙紫青粉白（第二行）。
    /// </summary>
    public static readonly (string Name, Color4 Color)[] DocCamPenBand =
    {
        ("黑", new Color4(0.11f, 0.12f, 0.15f, 1f)),
        ("红", new Color4(0.95f, 0.18f, 0.18f, 1f)),
        ("蓝", new Color4(0.13f, 0.45f, 0.90f, 1f)),
        ("绿", new Color4(0.13f, 0.70f, 0.33f, 1f)),
        ("黄", new Color4(0.98f, 0.82f, 0.12f, 1f)),
        ("橙", new Color4(0.98f, 0.55f, 0.09f, 1f)),
        ("紫", new Color4(0.55f, 0.28f, 0.86f, 1f)),
        ("青", new Color4(0.10f, 0.72f, 0.78f, 1f)),
        ("粉", new Color4(0.98f, 0.55f, 0.68f, 1f)),
        ("白", new Color4(1.00f, 1.00f, 1.00f, 1f)),
    };

    /// <summary>
    /// **荧光笔的色带顺序**（界面上的 `Tokens.HighlighterPalette` 指向它）。
    /// 表里存的是**基色**，画的时候要过一遍 <see cref="ToHighlighter"/>（`SwitchTool` 里做）。
    /// ⚠ 第一个「荧光黄」的基色必须等于 <see cref="HighlighterDefault"/> 的 RGB——
    /// 否则启动时那个色片不会亮（高亮是按颜色值比的）。
    /// </summary>
    public static readonly (string Name, Color4 Color)[] HighlighterBand =
    {
        ("荧光黄", new Color4(1.00f, 0.85f, 0.15f, 1f)),
        ("荧光绿", new Color4(0.47f, 0.94f, 0.47f, 1f)),
        ("荧光青", new Color4(0.43f, 0.92f, 0.96f, 1f)),
        ("荧光粉", new Color4(1.00f, 0.51f, 0.71f, 1f)),
        ("荧光橙", new Color4(1.00f, 0.67f, 0.27f, 1f)),
        // 2026-12-09：从 5 色扩到 8 色，和画笔一样排 4×2；这 3 个是新加的荧光色。
        ("荧光紫", new Color4(0.72f, 0.53f, 1.00f, 1f)),
        ("荧光蓝", new Color4(0.35f, 0.73f, 1.00f, 1f)),
        ("荧光红", new Color4(1.00f, 0.40f, 0.40f, 1f)),
    };

    /// <summary>
    /// 白板的六种底色（2026-12-10 从 3 色扩到 6 色）：白 / 绿 / 黑 / 深蓝 / 浅灰 / 米黄。
    /// 参照 ICU / Inkeys 的取舍：**低饱和中性色，久看不刺眼**；不用纯红纯绿。
    /// 前 3 个保持旧顺序（旧配置的索引不变），后 3 个是新增。
    /// </summary>
    public static readonly (string Name, Color4 Color)[] BoardPresets =
    {
        ("白板", new Color4(0.99f, 0.99f, 0.98f, 1f)),
        ("绿板", new Color4(0.13f, 0.36f, 0.24f, 1f)),
        ("黑板", new Color4(0.10f, 0.11f, 0.13f, 1f)),
        ("深蓝", new Color4(0.10f, 0.20f, 0.36f, 1f)),
        ("浅灰", new Color4(0.86f, 0.88f, 0.90f, 1f)),
        ("米黄", new Color4(0.96f, 0.93f, 0.82f, 1f)),
    };

    /// <summary>
    /// **选中框属性面板**的色板（2026-09-16 加）：4 列排布 —— 中性一行、
    /// 暖色一行、冷色一行、末格"自定义取色"（占位，本轮禁用）。
    ///
    /// 为什么不直接用上面的 <see cref="Presets"/>：那 9 色是上带 / 假面板在用的，
    /// 改它会把假面板的色片布局一起牵动。这里独立一张，互不影响。
    /// </summary>
    public static readonly (string Name, Color4 Color)[] SelectionSwatches =
    {
        ("白",   new Color4(1.00f, 1.00f, 1.00f, 1f)),
        ("浅灰", new Color4(0.72f, 0.75f, 0.78f, 1f)),
        ("深灰", new Color4(0.36f, 0.38f, 0.42f, 1f)),
        ("黑",   new Color4(0.11f, 0.12f, 0.15f, 1f)),
        ("红",   new Color4(0.95f, 0.18f, 0.18f, 1f)),
        ("橙",   new Color4(0.98f, 0.55f, 0.09f, 1f)),
        ("黄",   new Color4(0.98f, 0.82f, 0.12f, 1f)),
        ("浅绿", new Color4(0.55f, 0.85f, 0.30f, 1f)),
        ("青",   new Color4(0.10f, 0.72f, 0.78f, 1f)),
        ("蓝",   new Color4(0.13f, 0.45f, 0.90f, 1f)),
        ("紫",   new Color4(0.55f, 0.28f, 0.86f, 1f)),
        ("粉",   new Color4(0.98f, 0.55f, 0.68f, 1f)),
        ("自定义", new Color4(0f, 0f, 0f, 0f)),      // 8.2.0 起：这一格点开**内置 HSV 小色板**（见 Overlay.DrawPickPanel）
    };
}

/// <summary>
/// **HSV ↔ RGB**（0..1，8.2.0 的自定义取色板用）。
///
/// 为什么放在引擎、只有这一份：色相条和饱和度/明度方块本来就是 HSV 空间的东西，
/// 而引擎其余地方一律 RGB；这个转换只在"取色板进 / 出"两处用，所以给一个十行的
/// 极简实现就够，不引第三方色彩库（和仓库"能用系统/自带就不加依赖"的口径一致）。
/// </summary>
public static class Hsv
{
    /// <summary>HSV → RGB。h/s/v 都夹在 0..1。</summary>
    public static Color4 ToRgb(float h, float s, float v)
    {
        h = h - MathF.Floor(h);
        s = Math.Clamp(s, 0f, 1f);
        v = Math.Clamp(v, 0f, 1f);
        float c = v * s;
        float hp = h * 6f;
        float x = c * (1f - MathF.Abs(hp % 2f - 1f));
        float r1, g1, b1;
        switch ((int)MathF.Floor(hp) % 6)
        {
            case 0: r1 = c; g1 = x; b1 = 0f; break;
            case 1: r1 = x; g1 = c; b1 = 0f; break;
            case 2: r1 = 0f; g1 = c; b1 = x; break;
            case 3: r1 = 0f; g1 = x; b1 = c; break;
            case 4: r1 = x; g1 = 0f; b1 = c; break;
            default: r1 = c; g1 = 0f; b1 = x; break;
        }
        float m = v - c;
        return new Color4(r1 + m, g1 + m, b1 + m, 1f);
    }

    /// <summary>RGB → HSV。h 在 0..1（环形），灰度色 h = 0。</summary>
    public static (float H, float S, float V) FromRgb(in Color4 c)
    {
        float r = Math.Clamp(c.R, 0f, 1f), g = Math.Clamp(c.G, 0f, 1f), b = Math.Clamp(c.B, 0f, 1f);
        float max = MathF.Max(r, MathF.Max(g, b));
        float min = MathF.Min(r, MathF.Min(g, b));
        float d = max - min;
        float h = 0f;
        if (d > 1e-6f)
        {
            if (max == r) h = ((g - b) / d + 6f) % 6f;
            else if (max == g) h = (b - r) / d + 2f;
            else h = (r - g) / d + 4f;
            h /= 6f;
        }
        float s = max <= 1e-6f ? 0f : d / max;
        return (h, s, max);
    }
}

/// <summary>
/// **图形学上那几个"界面也要用"的规则**住在这一份公开的地方。
///
/// 为什么需要它：`Stroke` / `SelectionHandles` 都是引擎**内部**类型，InkUi 看不到
/// （只对 InkTeach 开了 InternalsVisibleTo）。所以凡是"引擎和界面都必须用同一条规则"
/// 的东西，就放到这里——**只有一份实现**，两边都调它，不许各写一份。
/// </summary>
public static class ShapeSpec
{
    /// <summary>
    /// 棱柱底面的**错切量**：相对"底面半高"的比例——**"远处"那一侧往右挪这么多**，
    /// 就是斜二测画法里那条 45° 的纵深轴（这里取一半，稍稍错开一点就够）。
    ///
    /// 它**不是装饰**，是两个真问题的解（用户 2026-09-20 出图时一眼看出来的）：
    ///   · **前后两半完全对齐**：对称压扁的投影下，六棱柱后面那两条被挡住的竖棱
    ///     正好落在前面两条实线的正后方——**完全被挡住，看不见**；
    ///   · **四棱柱没有水平边**：对称投影下它的底面是"正着放的正方形"（左右两条边
    ///     与视线平行 = edge-on），整条立体塌成一块平板。
    /// 错开一点之后：四棱柱的底面成了**前边水平、后边也水平**的平行四边形
    ///（课本上那个样子），六棱柱的虚线也从实线之间露出来了。
    /// </summary>
    public const float PrismDepthSkew = 0.5f;

    /// <summary>
    /// 棱柱**底面顶点的起始角**（度）：`90° + 180°/n`——**正前方（屏幕下方）正好是一条边**。
    /// 三棱柱因此是课本那个帐篷形；偶数边则**恰好有两条水平边**（前边与后边）。
    ///
    /// 画布上（`Stroke.PrismBaseLocal`）和图标上（`IconAtlas.DrawPrism`）**都读它**，
    /// 两边不一致的话，图标画的和画出来的就不是一个东西。
    /// </summary>
    public static int PrismBaseOffsetDegrees(int sides) => 90 + 180 / Math.Max(3, sides);

    /// <summary>
    /// 底面在画面里用的两个尺度：<paramref name="rxUse"/>（横向半边，已经让出错切的位置）
    /// 与 <paramref name="skew"/>（错切量）。**只有这一处实现**——
    /// 顶点位置（`PrismBasePointOffset`）和"哪个侧面看得见"（`PrismFaceVisible`）都从它出发。
    /// </summary>
    public static void PrismFrame(float rx, float ry, out float rxUse, out float skew)
        => PrismFrame(rx, ry, PrismDepthSkew, out rxUse, out skew);

    /// <summary>
    /// 立体视角三档（标准 / 偏左 / 偏右）复用的错切系数版本：标准档 = <see cref="PrismDepthSkew"/>，
    /// 与老行为逐点一致；偏左 / 偏右只改错切量的符号与大小（见 `Stroke.SolidPrismSkewFactor`）。
    /// 半宽扣减用绝对值，负错切不会把底面撑出外接框。
    /// </summary>
    public static void PrismFrame(float rx, float ry, float skewFactor, out float rxUse, out float skew)
    {
        skew = skewFactor * ry;
        rxUse = MathF.Max(0.5f, rx - MathF.Abs(skew) * 0.5f);
    }

    /// <summary>
    /// 一个底面顶点**相对底心**的偏移（画面坐标）：输入是它的参数角余弦 / 正弦
    ///（底面上那个**正** n 边形的坐标）＋ 底面外接框的两个半边长。
    ///
    /// 两步，就是一张很朴素的斜二测：
    ///   ① **压扁**：纵向乘 `ry`（底面是"俯视"看的）；
    ///   ② **错切**：越远（`sin` 越负 = 越靠上）越往右挪 `PrismDepthSkew × ry`。
    ///
    /// **只有这一份实现**：画布与图标共用（见 <see cref="PrismBaseOffsetDegrees"/> 那段）。
    /// </summary>
    public static System.Numerics.Vector2 PrismBasePointOffset(float cosT, float sinT, float rx, float ry)
        => PrismBasePointOffset(cosT, sinT, rx, ry, PrismDepthSkew);

    public static System.Numerics.Vector2 PrismBasePointOffset(float cosT, float sinT, float rx, float ry, float skewFactor)
    {
        PrismFrame(rx, ry, skewFactor, out float rxUse, out float skew);
        return new System.Numerics.Vector2(rxUse * cosT - skew * sinT, ry * sinT);
    }

    /// <summary>
    /// **底面上第 k 个侧面看得见吗**（决定那一条底边和两条竖棱画实线还是虚线）。
    ///
    /// 判据是几何事实："**侧面的外法向朝向观察者**"。底面（半径归一成 1 的圆）上，
    /// 弧段中点在 `(midCos, midSin)` 的那个侧面，外法向就是 `(midCos, midSin)` 方向；
    /// 而**观察者在底面坐标里不是正的**——它是 `(错切比, 1)` 方向：
    ///   ① `1` 是"朝观察者"（底面是俯视压扁的，`sin > 0` 那一半离观察者近）；
    ///   ② 那个 `错切比` 是**斜二测带来的水平偏移**，不能漏——正是它让"斜二测的四棱柱"
    ///      **右侧**那个面看得见（和课本上的长方体一模一样：前面 ＋ 右面可见、
    ///      后面 ＋ 左面虚掉，虚掉的三条棱正好是"背面下横 / 左下斜 / 背面左竖"）。
    /// 漏掉它的话，四棱柱会退化成"只有正面看得见"，看着像个空壳子。
    ///
    /// 画布（`Stroke.PrismFamilyEdges`）和图标（`IconAtlas.DrawPrism`）**都调它**。
    /// </summary>
    public static bool PrismFaceVisible(float midCos, float midSin, float rx, float ry)
        => PrismFaceVisible(midCos, midSin, rx, ry, PrismDepthSkew);

    public static bool PrismFaceVisible(float midCos, float midSin, float rx, float ry, float skewFactor)
    {
        PrismFrame(rx, ry, skewFactor, out float rxUse, out float skew);
        return midCos * (skew / rxUse) + midSin > 0f;
    }

    /// <summary>
    /// **棱台的上底缩到多大**（相对下底的比例，按半宽 / 半高一起缩——同形）。
    ///
    /// 用户 2026-09-20 定的口径："上底按**固定比例**缩，**两笔**画完"——
    /// 意思是上底大小**不靠第三笔拖**，画的时候只定它**在哪儿**（第 2 笔那个中心）。
    /// 好处是棱台和棱柱**手感一模一样**（都是两笔），代价是上底大小不能单独调。
    ///
    /// 0.5 是照课本上正四棱台的常见画法取的（上底看起来约是下底的一半）。
    /// 想让上底更大 / 更小，只改这一个数——**画布和图标都读它**（同一份实现）。
    /// </summary>
    public const float FrustumTopScale = 0.5f;

    /// <summary>
    /// 这个工具**是不是"底面有几边形"那一族**（棱柱 / 棱锥 / 棱台）：那一格都
    /// "再点一次换一档 3→4→5→6→3"，但**三格各记各的档**（见 <see cref="UiState.SidesOf"/>）。
    ///
    /// **界面上凡是"按这一族分支"的地方都该问它**（现在有两处：那一格画几个档位点、
    /// 再点一次要不要换档）——各写一份名单的话，加一种立体图形就会漏掉一处
    /// （这次加棱锥 / 棱台时正是一次要改三处：这里、图标的档位名、引擎的 PlanOf）。
    /// </summary>
    public static bool HasSideCount(Tool tool)
        => tool is Tool.Prism or Tool.Pyramid or Tool.Frustum;

    /// <summary>
    /// **「椭圆（带焦点）」那一格的默认顶点位置**：椭圆左上方那个点
    /// （参数角 **−120°**，也就是 `P = O + (−a/2, −√3·b/2)`；局部坐标里 **+y 朝下**，
    /// 所以"负的 sin"才是**上面**）。
    ///
    /// 它是"焦点三角形第三个顶点 P 还没被拖过"时摆的地方，所以**画布和图标读的是同一个数**
    /// （图标层看不到 `Stroke`，那里是引擎内部类型——这一条和 <see cref="SolidEllipseRatio"/>
    /// 同一个理由，只能放在这个公开的规则层里）。
    ///
    /// 为什么是"左上方"而不是"正上方"（看起来最上面）：
    ///   · 正上方 `(0, −b)` 正好是椭圆**上端点手柄**待的地方，P 压上去会把那个手柄**抢走**
    ///     （命中倒着找，后画的 P 先中）——"想拉长半轴，结果拖走的是 P"；
    ///   · 左上这个角离上端点 / 右端点两个手柄都够远，而且**两种朝向的椭圆都适用**
    ///     （横椭圆竖椭圆都是"左上方"，不用按 a / b 谁大分两支）；
    ///   · 它的 x 分量 ≠ 0，所以**永远不和两个焦点共线**（三角形不会退化成一条线段）。
    /// </summary>
    public const float FocusPointDefaultU = -2f * MathF.PI / 3f;     // −120°（左上方）

    /// <summary>
    /// 立体图形里椭圆的**扁率**（短半轴 / 长半轴）：照 InkClass 的 `2.646`。
    ///
    /// 它是"从上往下看"的那个**俯角**——所以一个画面里所有圆都该用同一个：
    /// 圆柱 / 圆锥 / 圆台的底面椭圆、**球的赤道**、以及**图标上那几个椭圆**。
    ///
    /// **为什么放在这里**：图标层（InkUi）看不到 `Stroke`（引擎内部类型），
    /// 而图标上那个椭圆必须和画布上用**同一个俯角**，否则图标比画出来的"躺得更平"。
    /// 所以它是"引擎和界面都要用的那一条规则"，按这个类开头的规矩放这儿、**只有一份**；
    /// `Stroke.SolidEllipseRatio` 只是转发给它（老代码仍然读得到那个名字）。
    /// </summary>
    public const float SolidEllipseRatio = 1f / 2.646f;

    // ---- 正多边形（2026-12-12）--------------------------------------------

    /// <summary>是不是"正 n 边形"那一族（五 / 六 / 八）。</summary>
    internal static bool IsRegularPolygon(StrokeKind kind)
        => kind is StrokeKind.RegularPentagon or StrokeKind.RegularHexagon or StrokeKind.RegularOctagon;

    /// <summary>正多边形边数（5 / 6 / 8；不是这一族返回 0）。**几何、图标、自检都读这一份**。</summary>
    internal static int RegularPolygonSides(StrokeKind kind) => kind switch
    {
        StrokeKind.RegularPentagon => 5,
        StrokeKind.RegularHexagon => 6,
        StrokeKind.RegularOctagon => 8,
        _ => 0,
    };

    /// <summary>
    /// 正多边形的**默认朝向**（第一个顶点的角度，度）：
    ///   · 五 / 六边形 = −90°（尖顶朝上，底边水平）；
    ///   · 八边形 = −67.5°（**平顶平底**，STOP 标志那种，最好认）。
    /// 画的时候拖只定半径、不改朝向；选中后拖顶点手柄才旋转。
    /// </summary>
    internal static float RegularPolygonStartDegrees(StrokeKind kind)
        => kind == StrokeKind.RegularOctagon ? -67.5f : -90f;

    /// <summary>
    /// 正多边形的 n 个顶点（局部坐标）：中心 + 第一个顶点 → n 个均分点。
    /// 画布、轮廓折线、紧框、熔墨**共用这一份**，免得各算一份把朝向算歪。
    /// </summary>
    internal static void RegularPolygonVertices(System.Numerics.Vector2 center,
                                                System.Numerics.Vector2 rim,
                                                int sides,
                                                System.Span<System.Numerics.Vector2> dst)
    {
        if (sides < 3 || dst.Length < sides) return;
        float r = System.Numerics.Vector2.Distance(center, rim);
        float a0 = System.MathF.Atan2(rim.Y - center.Y, rim.X - center.X);
        float step = System.MathF.Tau / sides;
        for (int k = 0; k < sides; k++)
        {
            float a = a0 + k * step;
            dst[k] = new System.Numerics.Vector2(
                center.X + System.MathF.Cos(a) * r,
                center.Y + System.MathF.Sin(a) * r);
        }
    }
}

/// <summary>
/// 「设置 → 快捷键」一项键位的只读视图（每次按需查询，不进 UiState 每帧快照）。
/// </summary>
public readonly struct HotkeyView
{
    public bool IsGlobal { get; init; }
    public bool AnnotationGlobal { get; init; }
    /// <summary>现在为什么勾不上「全局生效」（空 = 可以勾）。写在勾选框旁边，别让人以为是点不动。</summary>
    public string GlobalBlocked { get; init; }
    /// <summary>勾上以后别的软件会少掉哪个键（空 = 基本没影响）。勾之前就要看得见。</summary>
    public string GlobalCost { get; init; }
    /// <summary>上面那组里同一个动作已经占着同一个键：等于已经全局生效，不用再录。</summary>
    public bool AlreadyGlobal { get; init; }
    public KeyAction Action { get; init; }
    public bool IsBound { get; init; }
    public string ChordText { get; init; }
    public bool IsDefault { get; init; }
    public bool HasFailure { get; init; }
    public string Failure { get; init; }
    /// <summary>未绑定时展示的文字（普通动作“未绑定”，CycleColor 默认跟随态“同画笔键”）。</summary>
    public string UnboundText { get; init; }
    /// <summary>清空按钮（✕）是否可点（CycleColor 在默认“同画笔键”态也可点清空关闭）。</summary>
    public bool CanClear { get; init; }
}

/// <summary>界面录键时传给引擎的修饰键位（与 Windows / KeyChord 的 0x0001/0x0002/0x0004 对齐）。</summary>
public static class HotkeyMods
{
    public const uint Alt = 0x0001;
    public const uint Ctrl = 0x0002;
    public const uint Shift = 0x0004;
}

/// <summary>
/// 收藏分类的只读快照（界面画分类片/下拉用）。
/// `Id` 用 `"all"` 表示虚拟的「全部」；其他是 `ShapeLibrary` 的分类 id。
/// </summary>
public readonly struct LibraryCategoryInfo
{
    public string Id { get; init; }
    public string Name { get; init; }
    public int Count { get; init; }
    /// <summary>常用分类（页签排最前、带星）。</summary>
    public bool Pinned { get; init; }
}

/// <summary>
/// 收藏分类表里的固定 id。界面判断「全部 / 未分类 / 回收站」时读这里，
/// **不要各自抄字符串**（抄错了会静默少一档，且编译期查不出来）。
/// </summary>
public static class LibraryCategoryIds
{
    public const string All = "all";
    public const string Uncategorized = ShapeLibrary.Uncategorized;
    public const string Trash = ShapeLibrary.TrashCategory;
}

/// <summary>非课件（桌面态）时工具栏的显隐策略。</summary>
public enum BarIdleMode { Off = 0, StowEdge = 1, PptOnlyTray = 2 }

/// <summary>
/// 引擎状态的只读快照，界面拿来显示。
///
/// 用 init 属性而不是十几个位置参数：这个快照只会越加越多（每加一个界面要显示的东西
/// 就多一项），位置参数到了十来个以后，"谁在第几位"就是纯粹的踩雷。
/// 构造点只有引擎里那一处（<c>SnapshotState</c>）。
/// </summary>
public readonly struct UiState
{
    /// <summary>显式无参构造：让下面的属性初始值在 `new UiState()` 时生效（默认停顿成型）。</summary>
    public UiState() { }
    public Tool Tool { get; init; }

    /// <summary>
    /// **正在 PPT 放映中**（`InkEngine.PptMode` 的转发）。
    ///
    /// 界面用它做一件事（用户 2026-09-27 定）：**进放映的那一刻**把悬浮条展开、
    /// 并摆回"工作区底边居中"——老师一放片，笔就自己出来了。
    /// ⚠ 只在**边沿**做，不能每次状态变化都摆（否则他拖走的面板会被翻页之类的
    /// 无关状态变化拽回去）。
    /// </summary>
    public bool PptMode { get; init; }
    /// <summary>**当前有没有打开文档**（图片/PDF 页层，2026-10-07）。"关闭文档"那格按它亮/灰。</summary>
    public bool DocOpen { get; init; }
    /// <summary>
    /// 文档「手掌」开着吗（2026-11-15：PDF 模式像放映——主条那格在文档开着时是手）。
    ///
    /// 开着 = 画布按下/拖动是**拖页**（相机跟随手指；放大到 >100% 时横竖都能拖，
    /// ≤100% 只走纵向），不落墨；
    /// 主条那一格按它亮/暗，鼠标指针按它换成手型。
    /// 只在文档开着时有意义：关文档 / 换工具 / 进穿透都会把它关掉（见引擎）。
    /// </summary>
    public bool DocPanMode { get; init; }
    /// <summary>
    /// 文档缩放档（1 = 100%，范围 50%~300%；"适合整页"可到 40%）。**只在文档开着时有意义**，关文档回到 1。
    ///
    /// 界面 / 文档条用它显示当前百分比（条上的 `[−] [100% ▾] [+]`，2026-11-16）。
    /// </summary>
    public float DocZoom { get; init; }
    /// <summary>
    /// 「上次看到第 N 页」恢复卡现在可见吗（文档模式、跨会话打开时才有）。
    /// 界面 / 自检读它；没有文档时恒为 false（`--panel*` 出图不会多出一张卡）。
    /// </summary>
    public bool DocResumeVisible { get; init; }
    /// <summary>白板开着（板面模式）。界面用它判断“箭头清屏”这条设置现在生效不生效。</summary>
    public bool BoardOn { get; init; }
    /// <summary>设置项「点击箭头」当前行为档位（隐藏墨迹 / 清除墨迹 / 保留墨迹）。</summary>
    public ArrowActionMode ArrowAction { get; init; }
    /// <summary>此刻点箭头会不会真的清屏（ClearInk 档 + 桌面批注；白板/PPT/文档时不生效）。</summary>
    public bool ClearOnArrowActive { get; init; }
    /// <summary>此刻穿透会不会保留桌面墨迹（KeepInk 档 + 桌面批注；白板/PPT/文档时仍让开）。</summary>
    public bool KeepInkInPassThrough { get; init; }
    /// <summary>文档描述（"椭圆错题.pdf · 2 页"；没文档时空串）。提示行用。</summary>
    public string DocInfo { get; init; }
    /// <summary>当前工具实际用的颜色（荧光笔是半透明的）。</summary>
    public Color4 Color { get; init; }
    /// <summary>
    /// 当前颜色的"基色"，永远是不透明的。荧光笔的色相与它一致，
    /// 界面的色板用它来判定"选中的是哪个色块"。
    /// </summary>
    public Color4 PaletteBase { get; init; }
    /// <summary>
    /// 画笔自己的底色（不随当前工具变）。属性卡片锁定后切到橡皮/荧光笔等工具时，
    /// 画笔卡片仍要显示"画笔自己的颜色"，不能读当前工具的 <see cref="PaletteBase"/>。
    /// </summary>
    public Color4 PenColor { get; init; }
    /// <summary>
    /// 工具带里**自定义色片**保存的颜色（默认白色）。它和当前色分开：
    /// 用户切到红/蓝时，自定义槽仍保留原来的颜色，方便随时切回。
    /// </summary>
    public Color4 CustomPenColor { get; init; }
    /// <summary>当前笔色是“自定义槽”而不是固定预设色。色片高亮按这个判，不按颜色值猜。</summary>
    public bool CustomPenSelected { get; init; }
    /// <summary>笔的 8 个色位（每个都可以被用户改色）；和 <see cref="PenSwatchSelected"/> 一起用。</summary>
    public Color4[] PenSwatchColors { get; init; }
    /// <summary>当前笔色来自第几个色位；-1 = 颜色不是从色带选的。</summary>
    public int PenSwatchSelected { get; init; }
    /// <summary>最近使用过的自定义颜色，最新的在前；取色板里显示，重启后恢复。</summary>
    public Color4[] RecentPenColors { get; init; }
    /// <summary>当前工具的宽度（笔/荧光笔/激光各记各的）。</summary>
    public float Width { get; init; }
    /// <summary>下面这几个是"按工具取"的原始值：滑块要用它们，否则切工具时会跳。</summary>
    public float PenWidth { get; init; }
    /// <summary>画笔不透明度（0.10～1.00，默认 1.00）；纯字段搬运，SnapshotState 零开销。</summary>
    public float PenOpacity { get; init; } = 1f;
    public float HighlighterWidth { get; init; }
    public Color4 HighlighterColor { get; init; }
    /// <summary>荧光笔 8 个色位的基色（不透明）；实际画的时候按 <see cref="HighlighterSwatchOpacity"/> 加 alpha。</summary>
    public Color4[] HighlighterSwatchColors { get; init; }
    /// <summary>荧光笔 5 个色位各自的透明度档位下标（0..4，对应 15/22/32/45/60%）。</summary>
    public int[] HighlighterSwatchOpacity { get; init; }
    /// <summary>当前荧光色来自第几个色位；-1 = 外部改色。</summary>
    public int HighlighterSwatchSelected { get; init; }
    /// <summary>荧光笔的最近自定义颜色（基色，不透明），最新的在前。</summary>
    public Color4[] RecentHighlighterColors { get; init; }
    public float LaserWidth { get; init; }
    /// <summary>激光笔自己的颜色（和笔色分开）。</summary>
    public Color4 LaserColor { get; init; }
    /// <summary>激光自己的 8 个色位。</summary>
    public Color4[] LaserSwatchColors { get; init; }
    /// <summary>激光当前色来自第几个色位；-1 = 外部改色。</summary>
    public int LaserSwatchSelected { get; init; }
    /// <summary>
    /// 文本工具：**下一次输入**的默认字号（选中文本框时**不**变成它的字号——
    /// 当前选中文字的字号在文字操作条上改，色带永远只表态"下一段文字"）。
    /// </summary>
    public float TextFontSize { get; init; }
    /// <summary>文本工具：**下一次输入**的默认文字颜色（同上，选中文字改的是操作条）。</summary>
    public Color4 TextColor { get; init; }
    /// <summary>
    /// 文字的 8 个色位（红 / 黑 / 白 / 自定义 ＋ 绿 / 黄 / 橙 / 紫），和笔一样各自独立保存。
    /// 编辑中的旧色带按宽度只取前 3 或 4 个；属性卡片显示全部 8 个。
    /// 点已选中的色位再点一次 = 换这个色位的颜色。
    /// </summary>
    public Color4[] TextSwatchColors { get; init; }
    /// <summary>文本工具：正在编辑文字（界面据此隐藏选中框 / 操作条；编辑态不再有底部色带）。</summary>
    public bool TextBoxEditing { get; init; }
    /// <summary>
    /// **笔的线型**（实线 / 虚线 / 点线）。界面色带条上那个"虚实线切换"按它显示当前档。
    ///
    /// 注意它是"**下一笔**用哪种"，不是"板子上那些笔迹现在是什么"——
    /// 那些各存各的，选中之后在操作条的线型面板里改（那边读的是
    /// <c>SelectionHandles.DashOfSelection</c>）。
    /// </summary>
    public StrokeDash Dash { get; init; }
    /// <summary>
    /// **抛物线工具当前的开口方向**（用户 2026-09-20 定：画**之前**定好，不在选中框里改）。
    /// 界面用它把图形面板那一格的图标**转成这个朝向**——不转的话，老师看不出
    /// 下一笔会朝哪开（那格点第二下的作用就是换它）。
    /// </summary>
    public CurveAxis ParabolaAxis { get; init; }
    /// <summary>
    /// **直线工具当前的线型**（用户 2026-09-20 定：图形面板里"直线"那一段
    /// **再点一次换一档**：实线 → 虚线 → 点线 → 实线，这样不用为虚线直线单开格子）。
    /// 界面用它把那一格的图标换成当前档——不换的话，老师看不出"点第二下到底有没有生效"。
    ///
    /// 和 <see cref="Dash"/>（笔的线型）是**两件事**：那一个是笔的色带条管着的，
    /// 这一个只管直线那一格。两个都只作用于"下一笔画出来的"。
    /// </summary>
    public StrokeDash LineDash { get; init; }
    /// <summary>
    /// **立体那一格当前的档**：底面几边形（3~6）。用户 2026-09-20 定：
    /// "我想想能不能做成像直线切换那样切换三四五六"——界面拿它把那一格的图标
    /// 换成三/四/五/六棱柱，并在右边点出**4 个档位点**（和直线那格同一套）。
    ///
    /// ⚠ **棱柱 / 棱锥 / 棱台各一个数，不是一个共享的数**：三格各有各的档位点，
    /// 点谁都只动它自己（用户上手就发现"切一个另外两个也动"是 bug）。
    /// 要哪一个问 <see cref="SidesOf"/>——别自己在界面那边按工具写 switch。
    /// </summary>
    public int PrismSides { get; init; }
    /// <summary>棱锥那一格当前的档（含义同 <see cref="PrismSides"/>，只是各记各的）。</summary>
    public int PyramidSides { get; init; }
    /// <summary>棱台那一格当前的档（含义同上）。</summary>
    public int FrustumSides { get; init; }

    /// <summary>
    /// 某个立体工具当前那一档（界面画档位点、选图标都用它）。
    /// **判据只有这一处**：三格的名字散在界面各处就又会"加一种立体漏一处"。
    /// </summary>
    public int SidesOf(Tool tool) => tool switch
    {
        Tool.Pyramid => PyramidSides,
        Tool.Frustum => FrustumSides,
        _ => PrismSides,
    };

    /// <summary>
    /// 立体档位的**上下限**（3 / 6）。界面要知道"这一格一共几档"才能画档位点，
    /// 而 `Stroke` 是引擎内部类型、InkUi 看不到——所以把这两个数**随状态一起推上去**
    ///（不在界面那边写死一份 3/6：档位范围以后要改成 3~8 的话，那种写法必漏一处）。
    /// </summary>
    public int SolidMinSides { get; init; }
    public int SolidMaxSides { get; init; }
    /// <summary>
    /// **双曲线那一格当前的档**：画不画那两条虚线渐近线（2026-09-22 加，见
    /// <c>Engine.HyperbolaAsymptotes</c>）。界面拿它把那一格的图标在"有渐近线 / 无渐近线"
    /// 两张之间换，并在右边点出**2 个档位点**。
    ///
    /// 注意它是"**下一笔**画不画"，不是"板上那些双曲线现在有没有"——那些各存各的
    /// （见 <c>Stroke.ShowAsymptotes</c>）。和 <see cref="LineDash"/> 是同一条口径。
    /// </summary>
    public bool HyperbolaAsymptotes { get; init; }
    /// <summary>
    /// **椭圆（带焦点）那一格当前的档**：画不画焦点三角形（2026-09-22 加，见
    /// <c>Engine.EllipseFocusTriangle</c>）。两档**都画两个焦点**，差别只在连不连那两条边。
    /// 界面拿它换图标 + 点 2 个档位点。同 <see cref="HyperbolaAsymptotes"/>：只管"下一笔"。
    /// </summary>
    public bool EllipseFocusTriangle { get; init; }
    public bool PassThrough { get; init; }
    /// <summary>批注键盘模式（覆盖层能不能收到按键）。色值输入框临时借用它。</summary>
    public bool KeyboardMode { get; init; }
    /// <summary>屏幕吸管正在冻结取色（界面据此在取完色后把取色板放回来）。</summary>
    public bool ColorPickActive { get; init; }
    /// <summary>
    /// 开机自动启动当前是否真的生效（HKCU Run 有值，且没被任务管理器禁用）。
    /// 设置页那一行的开关读它；写它只走 <see cref="IEngineCommands.SetAutoStart"/>。
    /// </summary>
    public bool AutoStartOn { get; init; }
    /// <summary>
    /// 当前用户是否已把 InkTeach 注册到 PDF/PPT 的“打开方式/右键菜单”。
    /// 设置页开关读它；写它只走 <see cref="IEngineCommands.SetFileOpenWith"/>。
    /// </summary>
    public bool FileOpenWithOn { get; init; }
    /// <summary>
    /// 桌面上是否已有「InkTeach / 白板 / 视频展台」3 个快捷方式。
    /// 设置页开关读它；写它只走 <see cref="IEngineCommands.SetDesktopShortcuts"/>。
    /// </summary>
    public bool DesktopShortcutsOn { get; init; }
    /// <summary>桌面定格中（钉住笔迹、底下文件可翻页；工具栏高亮读它）。</summary>
    public bool FreezeOn { get; init; }
    /// <summary>是否处于白板模式（画布有不透明底色）。</summary>
    public bool Board { get; init; }
    /// <summary>白板底色（界面用它高亮"现在是哪种板"）。</summary>
    public Color4 BoardColor { get; init; }
    /// <summary>白板底纹：0 = 无，1 = 方格，2 = 横线，3 = 点阵（界面用它高亮当前那一档）。</summary>
    public int BoardPattern { get; init; }
    /// <summary>底纹间距（逻辑像素）。</summary>
    public float BoardPatternStep { get; init; }
    /// <summary>白板的不透明度（1 = 实心；调小能隐约看见下面的题目）。</summary>
    public float BoardOpacity { get; init; }
    /// <summary>
    /// **整个批注窗口的透明度**（1 = 不透明；设置页用它显示当前百分比）。
    /// 合成期属性：笔迹 / 浮层 / 界面一起淡出，命中测试与书写都不受影响。
    /// ⚠ 这是 struct，不能带字段初始值；无窗口的宿主自己给初值（见 SettingsAudit.AuditHost）。
    /// </summary>
    public float WindowOpacity { get; init; }
    /// <summary>四个条各自的大小、透明度、开关、方向。</summary>
    public BarsView Bars { get; init; } = new(new(1f, 1f), new(1f, 1f), new(1f, 1f), new(1f, 1f),
        false, false, true, false, false, false);

    /// <summary>「非课件时工具栏」当前档位（Off / StowEdge / PptOnlyTray）。</summary>
    public BarIdleMode BarIdleMode { get; init; }

    /// <summary>「仅 PPT 显示」下工具栏这一刻是否处于桌面零痕迹隐藏态。</summary>
    public bool BarSuppressed { get; init; }

    /// <summary>
    /// 屏幕左右边缘的整页翻页条开着吗（2026-11-25；**默认关**，老用户升级后完全无感）。
    /// 只有 PPT 放映和白板会画它（文档底部本来就有翻页条，不再加第二套）。
    /// </summary>
    public bool PageEdgeOn { get; init; }
    /// <summary>「白板 / PDF 窗口置顶」开关状态（2026-12-20 起默认开；关 = 白板/PDF/展台礼让会议与录屏置顶窗）。</summary>
    public bool CanvasTopmostOn { get; init; }
    /// <summary>翻页/缩放条待机半透明开关（默认开：未操作自动 42%，移入或点击立刻变实）。</summary>
    public bool PageBarIdleFadeOn { get; init; }
    /// <summary>翻页条开关（设置 → 课件与白板 / 工具栏预设用）。</summary>
    public bool PageBarEnabled { get; init; }
    /// <summary>缩放条开关（设置 → 课件与白板用）。</summary>
    public bool ZoomBarEnabled { get; init; }
    /// <summary>合并翻页+缩放条当前 9 档位置（设置 → 工具栏高亮用）。</summary>
    public PageZoomBarPosition PageBarPosition { get; init; }
    /// <summary>悬浮呼出圆点（小白点）开关状态（设置 → 工具栏）。</summary>
    public bool AssistiveDotOn { get; init; }
    /// <summary>「呼出盘」总开关状态（默认开；关的时候 <see cref="AssistiveDotOn"/> 那一行在设置里变灰）。</summary>
    public bool RadialPaletteOn { get; init; }
    /// <summary>呼出盘扇区显示文字开关状态（设置 → 快捷呼出，默认关）。</summary>
    public bool RadialLabelsOn { get; init; }
    /// <summary>自定义 8 扇区动作 ID（逗号拼接；null = 出厂默认），直接缓存字符串引用，零分配 O(1)。</summary>
    public string RadialSectorsRaw { get; init; }
    /// <summary>截图模式：true = 隐藏批注截取（只有下层内容），false = 直接截取（连板书一起拍）。</summary>
    public bool CaptureHideInk { get; init; }
    /// <summary>下一次截图直接套满整个虚拟桌面（「全屏截图」那一格）。</summary>
    public bool CaptureFullScreen { get; init; }
    /// <summary>框选的选择方式（界面用它高亮"矩形/套索"那一格）。</summary>
    public SelectMode SelectMode { get; init; }
    /// <summary>
    /// **新画的坐标系要不要网格**（界面用它显示抽屉里那一行"坐标系网格：开/关"）。
    /// 注意它是"默认值"，不是"板子上那些坐标系现在有没有格"——那些各存各的。
    /// </summary>
    public bool CoordGridDefault { get; init; }
    /// <summary>**停顿成型**开着吗（界面用它显示抽屉里那一行的开关）。
    /// 默认开；关掉只是"以后画的那些不参与"，不影响已经变出来的图形。</summary>
    public bool DwellShapeOn { get; init; }
    /// <summary>画笔识别三态（自由 / 停顿成型 / 智能笔）：属性卡和主条 ✦ 角标直接读值类型枚举。</summary>
    public PenAssistMode PenAssistMode { get; init; } = global::InkEngine.PenAssistMode.Dwell;
    /// <summary>
    /// **压感粗细**开着吗（界面用它显示「设置 → 书写 → 压感粗细」那一行的开关）。
    /// 默认开；关掉 = 整块板等宽（渲染期语义，文档里的压力数据不动）。
    /// </summary>
    public bool PressureOn { get; init; }

    /// <summary>「设置 → 书写 → 收笔笔锋」开着吗（默认开）。</summary>
    public bool TaperOn { get; init; }
    /// <summary>压感曲线的当前参数（界面显示 / 子页滑条）。</summary>
    public float PressureMin { get; init; }
    public float PressureMax { get; init; }
    public float PressureGamma { get; init; }

    /// <summary>「精细笔迹」（原始输入补点）总开关的状态（默认开）。</summary>
    public bool FineStrokeOn { get; init; }
    /// <summary>「墨迹预测」（自绘预测尾）总开关的状态（默认关，2026-10-16 起）。</summary>
    public bool PredictTailOn { get; init; }
    /// <summary>
    /// **湿墨档位**（内部/命令行保留）：0 = 原路径 / 1 = 系统委托轨迹。
    /// 2026-10-19 起设置页和快捷键不再暴露它；默认使用系统轨迹，失败回软件自绘。
    /// </summary>
    public int WetMode { get; init; }

    /// <summary>
    /// **板书历史有几份**（2026-10-14 加；2026-11-16 起只作统计，格子本身始终可用）。
    /// 要列文件名走 <see cref="IEngineCommands.GetBoardHistory"/>——界面不需要知道目录在哪。
    /// </summary>
    public int HistoryCount { get; init; }
    /// <summary>
    /// 触摸模式：true = 手势，false = 单指书写（双指 / 三指 / 长按 / 轮盘全部停用）。
    /// </summary>
    public bool TouchGesturesOn { get; init; } = true;
    /// <summary>鼠标滚轮：PPT 放映（默认翻页 / 滚动墨迹 / 关闭）。</summary>
    public WheelAction WheelPpt { get; init; } = WheelAction.PageFlip;
    /// <summary>鼠标滚轮：白板（默认平滑滚动 / 整页翻页 / 关闭）。</summary>
    public WheelAction WheelBoard { get; init; } = WheelAction.Scroll;
    /// <summary>鼠标滚轮：桌面批注（默认滚动墨迹 / 关闭）。</summary>
    public WheelAction WheelDesktop { get; init; } = WheelAction.Scroll;
    /// <summary>双指上下滑：PPT / 桌面批注（默认滚动墨迹 / 翻页 / 关闭）。</summary>
    public TwoFingerVerticalAction TwoFingerVerticalAnno { get; init; } = TwoFingerVerticalAction.Scroll;
    /// <summary>双指上下滑：白板 / PDF（默认滚动视野 / 整页翻页 / 关闭）。</summary>
    public TwoFingerVerticalAction TwoFingerVerticalBoard { get; init; } = TwoFingerVerticalAction.Scroll;
    /// <summary>双指左右滑翻页开关（默认开）。</summary>
    public bool TwoFingerHorizontalFlip { get; init; } = true;
    /// <summary>双指轻点 / 长按呼出快捷盘开关（默认开；同步驱动点按与长按）。</summary>
    public bool TwoFingerRadial { get; init; } = true;
    /// <summary>三指滑动临时橡皮擦开关（默认开）。</summary>
    public bool ThreeFingerEraseOn { get; init; } = true;
    /// <summary>单指长按点选 / 框选开关（默认开）。</summary>
    public bool LongPressSelectOn { get; init; } = true;
    /// <summary>双指捏合（缩放）动作（默认 All：缩放画布与对象）。</summary>
    public TwoFingerPinchAction TwoFingerPinch { get; init; } = TwoFingerPinchAction.All;
    /// <summary>三指手势动作（默认 Erase：临时橡皮擦）。</summary>
    public MultiFingerAction ThreeFingerAction { get; init; } = MultiFingerAction.Erase;
    /// <summary>四指手势动作（默认 Off：关闭）。</summary>
    public MultiFingerAction FourFingerAction { get; init; } = MultiFingerAction.Off;
    /// <summary>手掌大面积擦开关（默认开）。</summary>
    public bool PalmEraseOn { get; init; } = true;

    /// <summary>匿名设备统计是否开启（设置页那一行的开关）。</summary>
    public bool PrivacyConsentOn { get; init; }

    // [删除 2026-10-05] `PredictOn`（墨迹预测开关的状态）：随老预测系统移除。
    /// <summary>现在在第几屏（1 起）。界面用它显示"第 N 屏"。</summary>
    public int ScreenIndex { get; init; }
    /// <summary>还能不能往上翻（到顶了就不行）。"下一屏"永远可用。</summary>
    public bool CanFlipPageUp { get; init; }

    /// <summary>
    /// 老师这一刻是不是正在写。界面用它判断"别在人家写字的时候动界面"——
    /// 比如贴边隐藏：手正在写，界面突然收起来或者浮出来，都会打断。
    /// </summary>
    public bool IsDrawing { get; init; }
    /// <summary>可撤销步数——界面的"撤销"按钮据此变灰。</summary>
    public int UndoDepth { get; init; }
    public int RedoDepth { get; init; }
    public int StrokeCount { get; init; }
    /// <summary>画布上当前选中的对象数（收藏面板「用当前选中更新」按它判断）。</summary>
    public int SelectionCount { get; init; }

    /// <summary>
    /// **自动更新的状态**（2026-09-29 加）。「更多」抽屉里的「检查更新」那一行：
    /// 显示什么文字、点一下做什么，全部看它 + <see cref="UpdateText"/>。
    /// 状态由引擎在后台线程算好、在主线程推进（界面永远不会卡在网络上）。
    /// </summary>
    public UpdateStage UpdateStage { get; init; }
    /// <summary>自动更新的一行状态文字（"未配置更新源" / "检查中…" / "已是最新" / "下载 42%" …）。</summary>
    public string UpdateText { get; init; }
    /// <summary>发现新版本时清单里的简要更新说明（来自 update.json 的 notes）。</summary>
    public string UpdateNotes { get; init; }

    /// <summary>
    /// 「墨迹」页的状态行（上次保存/打开的结果；没做过事就是空串）。
    /// 保存成功 / 打开成功（含是否备份）/ 各种失败都写在这儿——产品里不弹窗。
    /// </summary>
    public string InkStatus { get; init; }

    /// <summary>回放中吗（界面用它把「墨迹回放」那一行显示成"停"）。</summary>
    public bool ReplayActive { get; init; }
    /// <summary>回放正在播吗（暂停时为 false；界面据此显示 ▶/⏸）。</summary>
    public bool ReplayPlaying { get; init; }
    /// <summary>回放倍速（0.5 / 1 / 2 / 4）。</summary>
    public float ReplaySpeed { get; init; }

    /// <summary>计时器在跑/暂停中；停下后为 false。</summary>
    public bool TimerActive { get; init; }
    /// <summary>计时器暂停中（界面据此显示"继续"）。倒计时到点后为 false（继续显示超时）。</summary>
    public bool TimerPaused { get; init; }
    /// <summary>倒计时跑到 0 了（继续正计时显示超时 `+00:27`）。</summary>
    public bool TimerFinished { get; init; }
    /// <summary>计时器模式。</summary>
    public TimerMode TimerMode { get; init; }
    /// <summary>计时器当前值（毫秒）：倒计时 = 剩余，正计时/秒表 = 已过。</summary>
    public float TimerValueMs { get; init; }
    /// <summary>计时卡片开着吗（设置态或运行态）。</summary>
    public bool TimerCardOpen { get; init; }
    /// <summary>卡片在设置态吗（false = 运行态）。</summary>
    public bool TimerSettingsOpen { get; init; }
    /// <summary>大字（双击放大的）形态开着吗。</summary>
    public bool TimerExpanded { get; init; }
    /// <summary>点名卡片开着吗；<see cref="RollSettingsOpen"/> = 设置态。</summary>
    public bool RollCardOpen { get; init; }
    public bool RollSettingsOpen { get; init; }

    /// <summary>本次启动前 settings.json 是否已经存在（老用户 / 新安装的迁移判据）。</summary>
    public bool IsFirstRun { get; init; }

    /// <summary>收藏面板开着吗（界面据此把上带切到收藏条 / 高亮收藏格）。</summary>
    public bool LibraryOpen { get; init; }
    /// <summary>统一面板当前是不是「图形」页（false = 我的收藏）。</summary>
    public bool LibraryShapesTab { get; init; }
    /// <summary>勾选了几条（标题栏动作 / 整组拖动按它走）。</summary>
    public int LibrarySelectionCount { get; init; }
    /// <summary>当前收藏筛选：`"all"` = 全部，其他是分类 id。</summary>
    public string LibraryCategoryId { get; init; }
    /// <summary>分类快照（第一项永远是「全部」；后面是未分类/第一类…）。</summary>
    public LibraryCategoryInfo[] LibraryCategories { get; init; }

    /// <summary>
    /// 点名名单（`%APPDATA%\InkTeach\Names.txt`，一行一个；空数组 = 没名单、用学号）。
    /// 每次装载给整份快照——点名全在界面层做，引擎只负责读盘与推送。
    /// </summary>
    public string[] Names { get; init; }

    /// <summary>AI 识别是否正在执行（状态行显示进度）。</summary>
    public bool AiBusy { get; init; }
    /// <summary>AI 识别最近一次状态（“识别中…” / “已识别 N 行” / 失败原因）。</summary>
    public string AiStatus { get; init; }

    /// <summary>AI 识别 API 是否已配置（设置页入口据此显示"去配置/管理"）。
    /// ⚠ 不再显示"已配置"：保存过 DeepSeek 后仍要能继续添加/切换服务商。</summary>
    public bool AiApiConfigured { get; init; }
    /// <summary>当前配置的模型名（只用于设置页摘要）。</summary>
    public string AiApiModel { get; init; }

    /// <summary>「日志与反馈」里用户写的问题描述（上传/导出时进 zip 的 问题.txt）。</summary>
    public string LogNote { get; init; }
    /// <summary>日志问题输入框是否正在编辑。</summary>
    public bool LogNoteEditing { get; init; }
    /// <summary>是否已允许上传运行日志（设备统计已同意时也视为 true）。</summary>
    public bool LogUploadConsentOn { get; init; }

    /// <summary>插件与按需组件清单快照（供「更多 → 插件」页展示）。</summary>
    public IReadOnlyList<PluginUiItem> Plugins { get; init; }

    /// <summary>插件中心底部状态提示文本。</summary>
    public string PluginNotice { get; init; }

    /// <summary>是否已安装 AI 助手插件（未安装时主界面隐藏 AI 入口与设置分类）。</summary>
    public bool AiPluginInstalled { get; init; }
    public bool DocCamPluginInstalled { get; init; }
    /// <summary>PDF 是否可用（插件目录、旧版根目录或开发目录能找到 pdfium.dll）。</summary>
    public bool PdfPluginInstalled { get; init; }
    /// <summary>内嵌视频展台是否已打开（打开时主工具条固定贴底、不可拖动并切换为展台专属固定图标）。</summary>
    public bool DocCamActive { get; init; }
    public bool DocCamHandMode { get; init; }
    /// <summary>课堂实时分贝仪是否开启（「更多」主页分贝仪格高亮用；只读无锁 bool）。</summary>
    public bool NoiseMeterOpen { get; init; }
    /// <summary>分贝仪三名自选标题风格（0 = 自习修仙 / 1 = 自习神器 / 2 = 自习静修；只读值拷贝）。</summary>
    public int NoiseMeterTitleStyle { get; init; }

    /// <summary>键位表版本号（改键/清空/重置/导入时递增；界面据此刷新快捷键页，不含列表对象）。</summary>
    public int HotkeyVersion { get; init; }
}

/// <summary>「更多 → 插件」页展示的单条插件/组件只读视图。</summary>
public sealed class PluginUiItem
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Version { get; init; } = "";
    public string InstalledVersion { get; init; } = "";
    public string KindLabel { get; init; } = "";
    public string Description { get; init; } = "";
    public string SizeText { get; init; } = "";
    public int Status { get; init; }
    public string StatusText { get; init; } = "";
    public bool IsPortable { get; init; }
    public bool CanLaunch { get; init; }
    public bool CanInstall { get; init; } = true;
}

/// <summary>
/// 给界面的指针事件。坐标是**逻辑屏幕坐标**（物理坐标 ÷ DPI 缩放），
/// 和 <see cref="IUiHost.Screen"/>、<see cref="IOverlayUi.Layout"/> 同一套坐标系，
/// 界面不用关心 DPI。
/// </summary>
public readonly struct UiPointerEvent
{
    public UiPointerEvent(float x, float y, float pressure, bool fromPen, bool isEraserTip,
                          bool fromTouch = false, uint pointerId = 0)
    {
        X = x; Y = y; Pressure = pressure; FromPen = fromPen; IsEraserTip = isEraserTip;
        FromTouch = fromTouch;
        PointerId = pointerId;
    }

    public float X { get; }
    public float Y { get; }
    public float Pressure { get; }
    public bool FromPen { get; }
    public bool IsEraserTip { get; }

    /// <summary>
    /// 这一下是**手指**（PT_TOUCH）。给"触摸长按出提示"用（2026-10-02）——
    /// 界面据此区分"鼠标按住"（= 拖动）和"手指按住"（= 长按候选）。
    /// 笔接触不算触摸（笔有自己的 <see cref="FromPen"/>；长按候选 = FromTouch || FromPen）。
    /// </summary>
    public bool FromTouch { get; }

    /// <summary>
    /// 系统给的指针 id（同一根手指/鼠标在整个"按下 → 移动 → 抬起"里不变）。
    /// 触摸长按期间用它挡掉**别的指针**的移动：引擎会把窗口收到的所有移动都转给界面，
    /// 停着的鼠标随便动一下就会被当成"手指滑走了"（2026-10-02 自检实测：长按被搅黄）。
    /// </summary>
    public uint PointerId { get; }
}

/// <summary>双指纵滑的阶段。Begin/Move/End 一次手势；Cancel = 被滚轮/按下打断。</summary>
public enum UiTouchScrollPhase
{
    Begin = 0,
    Move = 1,
    End = 2,
    Cancel = 3,
}

/// <summary>
/// 双指纵滑事件（2026-11-07）。坐标/距离都是**界面逻辑像素**，和 UiPointerEvent 同源；
/// Vy 是松手速度（逻辑像素/毫秒），用于接住引擎同一套惯性衰减。
/// </summary>
public readonly struct UiTouchScrollEvent
{
    public UiTouchScrollEvent(UiTouchScrollPhase phase, float x, float y, float dy, float vy, double nowMs)
    {
        Phase = phase;
        X = x;
        Y = y;
        Dy = dy;
        Vy = vy;
        NowMs = nowMs;
    }

    public UiTouchScrollPhase Phase { get; }
    public float X { get; }
    public float Y { get; }
    public float Dy { get; }
    public float Vy { get; }
    public double NowMs { get; }
}

/// <summary>
/// 双指纵滑的惯性参数（2026-11-07 从 Engine 私有常量抽出来）：
/// 画布和界面**用同一套**，避免"白板惯性大、设置惯性小"。
/// </summary>
public static class UiTouchFling
{
    public const float MaxVelocity = 1.8f;        // 逻辑像素/ms，约 1800px/s
    public const float StopVelocity = 0.02f;      // 约 20px/s
    public const float DecayPerSecond = 3.5f;     // 指数衰减；越小惯性越大
    public const float MaxStepMs = 80f;           // 卡顿后别一跳半屏
}

/// <summary>
/// 浮层主题里的一层投影：**往外胀多少**（四边同时胀，负值＝往里缩）、**往下挪多少**、
/// 什么颜色。和界面那边 `Tokens.ShadowLayer` 是同一个东西——那个类型在 `InkUi` 里，
/// 引擎看不见它，所以这里再声明一个同样形状的，由界面在推主题时搬过来。
/// </summary>
public readonly record struct UiShadowLayer(float Inflate, float Dy, Color4 Color);

/// <summary>
/// 引擎给界面/浮层用的配色。界面应当只用这些颜色，保证多套界面观感一致。
/// 浅色/深色两套），由界面推上来见 <see cref="IUiHost.SetFloatingTheme"/>。
/// </summary>
public readonly struct UiTheme
{
    public UiTheme(Color4 panel, Color4 panelBorder, Color4 text, Color4 textMuted,
                   Color4 hover, Color4 activeBg, Color4 activeText, float cornerRadius,
                   Color4 edgeBottom = default, UiShadowLayer[] shadow = null,
                   Color4 topSheen = default)
    {
        Panel = panel; PanelBorder = panelBorder; Text = text; TextMuted = textMuted;
        Hover = hover; ActiveBg = activeBg; ActiveText = activeText; CornerRadius = cornerRadius;
        EdgeBottom = edgeBottom;
        TopSheen = topSheen;
        Shadow = shadow ?? Array.Empty<UiShadowLayer>();
    }

    public Color4 Panel { get; }
    public Color4 PanelBorder { get; }
    public Color4 Text { get; }
    public Color4 TextMuted { get; }
    public Color4 Hover { get; }
    public Color4 ActiveBg { get; }
    public Color4 ActiveText { get; }
    public float CornerRadius { get; }

    /// <summary>底沿那道内阴影（"卷边"，方案 A 浅色暗线 / 深色暗线）。默认全透明 = 不画。</summary>
    public Color4 EdgeBottom { get; }

    /// <summary>顶沿那道内高光（方案 A 实体浮雕：浅色白 80% / 深色白 14%）。默认全透明 = 不画。</summary>
    public Color4 TopSheen { get; }

    /// <summary>投影层，逐层往外胀；**空数组 = 不画投影**。</summary>
    public UiShadowLayer[] Shadow { get; }

    /// <summary>
    /// 投影**最远能盖到形状外面多少**（逻辑像素）＝ 各层"胀幅 ＋ 下挪"的最大值。
    ///
    /// 脏区必须按这个往外放：浮层一移动（拖选区、开合面板），旧投影要能被擦掉。
    /// 不放大就是"浮层旁边留一条擦不掉的印子"——和工具条那次（`IOverlayUi.PaintMargin`）
    /// 是同一个坑，只是那边是引擎裁掉了投影、这边是脏区没盖住。
    /// </summary>
    public float ShadowReachLogical
    {
        get
        {
            float m = 0f;
            foreach (var s in Shadow) m = MathF.Max(m, s.Inflate + s.Dy);
            return MathF.Max(0f, m);
        }
    }

    /// <summary>
    /// 默认主题：**没有界面挂上来时的兜底**（自检宿主、无界面模式用）。
    ///
    /// 注意它**不是**产品的浅色主题——产品的浅色/深色两套在 `InkUi.Tokens` 里，
    /// 界面 `Attach` 时会用 <see cref="IUiHost.SetFloatingTheme"/> 推上来。
    /// 数字保持原样（白 94% ＋ 蓝灰描边 ＋ 两层很淡的投影），这样老出图看起来没变。
    /// </summary>
    public static UiTheme Default => new(
        panel: new Color4(0.98f, 0.98f, 0.99f, 0.94f),
        panelBorder: new Color4(0.75f, 0.78f, 0.84f, 0.9f),
        text: new Color4(0.16f, 0.18f, 0.22f, 1f),
        textMuted: new Color4(0.45f, 0.48f, 0.54f, 1f),
        hover: new Color4(0.90f, 0.93f, 0.98f, 1f),
        activeBg: new Color4(0.13f, 0.45f, 0.85f, 1f),
        activeText: new Color4(1f, 1f, 1f, 1f),
        cornerRadius: 10f,
        shadow: new[]
        {
            new UiShadowLayer(0f, 1.5f, new Color4(0f, 0f, 0f, 0.045f)),
            new UiShadowLayer(0f, 3.0f, new Color4(0f, 0f, 0f, 0.090f)),
        });
}

/// <summary>不显示任何界面的空实现。切边界时用它验证"引擎不依赖界面"。</summary>
public sealed class NullUi : IOverlayUi
{
    public string Name => "（无界面）";
    public bool Visible => false;
    public bool IsAnimating => false;
    public void Attach(IUiHost host) { }
    public RectF Layout(RectF screen, float dpiScale) => RectF.Empty;
    public RectF QueryBounds() => RectF.Empty;
    public void Render(ID2D1DeviceContext ctx, UiTheme theme) { }
    public bool PointerDown(in UiPointerEvent e) => false;
    public bool PointerMove(in UiPointerEvent e) => false;
    public void PointerLeave() { }
    public bool PointerUp(in UiPointerEvent e) => false;
    public void OnStateChanged(in UiState state) { }
}
