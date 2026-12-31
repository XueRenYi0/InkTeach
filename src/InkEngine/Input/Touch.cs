using System.Numerics;

namespace InkEngine;

/// <summary>触摸手势这一刻在干什么（引擎按它路由移动/抬手）。</summary>
internal enum TouchMode
{
    None = 0,       // 没有触摸手势（鼠标 / 笔，或触摸已经交回普通书写）
    Write = 1,      // 单指写字（同时在等长按）
    Erase = 2,      // ≥3 指擦（松手回原工具）
    Gesture2 = 3,   // 双指：漫游 / 翻页 / 选中变换
    Marquee = 4,    // 长按成立后的框选
    SelDrag = 5,    // 长按 / 两指点选之后的"移动选中对象"
    Roam = 6,       // 单指漫游（给只报一个触点的屏）
    Radial = 7,     // 两指长按 / 轻点呼出的轮盘（方向由触点平均位喂，松手确认）
}

/// <summary>触点落下那一刻的判定（"干净开始"的 150ms 窗口里定角色）。</summary>
internal enum TouchVerdict
{
    Write,      // 单指 → 写字（落到原来的写字那条路）
    Erase,      // **≥3 指一起落下** → 擦（不依赖接触面积）
    Gesture2,   // 双指 → 漫游 / 翻页 / 选中变换
    Roam,       // 单指漫游开关打开
    Ignore,     // 忽略这个触点（不抢正在写的那一笔）
    Select,     // 多指（三指 / 四指）→ 点选 / 框选
    Radial,     // 多指（三指 / 四指）→ 呼出快捷盘
}

/// <summary>
/// 触摸手势层：**多触点跟踪 + "干净开始"的角色判定 + 长按计时**。
///
/// 分工：这一层只回答"这一下是什么"（<see cref="TouchVerdict"/>）和"长按够了吗"；
/// 具体动作（写字 / 擦 / 漫游 / 翻页 / 选中变换）在 Engine 里按 <see cref="TouchMode"/> 路由。
///
/// ## 面积（`rcContact`）：**2026-10-24 起只采样，不参与判定**
///
/// 学校红外屏没有真正的笔，杆子和手指同源；面积触发手掌擦会让同一块屏上
/// “一会画笔、一会橡皮”。现在面积/旧基线只由 TouchStats 记录，三指及以上才是擦。
/// 屏不报面积（`touchMask` 没置位）不影响手势。
///
/// ## 两条纪律
/// ① **三指擦要"干净地开始"**：触点要在 <see cref="CleanMs"/> 里一起落下、
///   而且笔画还没真画出去——写字中途蹭到的掌根一律 <see cref="TouchVerdict.Ignore"/>。
///   **两指手势例外（2026-10-28）**：真机双指滑动时第一指一定先动，所以两指只看
///   时间差 + 落点距离；第一指已画出的那一小笔在升级时撤掉。
/// ② **模式**：`<see cref="Enabled"/>` = 手势模式；关掉 = 单指书写（无任何手势）。
///   多指同时书写留到下一阶段。
/// </summary>
internal sealed class TouchGestures
{
    // ---- 旋钮 ----
    /// <summary>手势模式开关（关掉 = 单指书写，无任何手势）。界面在
    /// 「设置 → 书写 → 触摸模式」，默认开；命令行后门 `--notouch`。
    /// 每条判定都各自读它——见 <see cref="Down"/> / <see cref="Tick"/> 等。</summary>
    public bool Enabled = true;
    /// <summary>命令行 `--notouch` 本次运行强制关闭（不落盘；Profile 应用时也不得重新打开）。</summary>
    public bool DisabledByArg;
    /// <summary>单指拖动档（手指只用来移动画布；给只报一个触点的屏用）。</summary>
    public bool SingleFingerRoam = false;
    /// <summary>长按 = 框选 / 点选（默认开，可在「设置 → 手势与滚轮」关闭）。</summary>
    public bool LongPressSelect = true;
    /// <summary>
    /// 两指轻点入口。当前实现实际是**开轮盘**（不是独立的对象点选）；学校实测
    /// 两指一碰就会开轮盘，且长按逻辑按用户要求保持不变，所以这里保留。
    /// 不再额外实现“两指点选”。
    /// </summary>
    public bool TwoFingerTapSelect = true;
    /// <summary>两指长按 = 呼出盘（2026-10-05；默认开，由 TwoFingerRadial 同步驱动）。</summary>
    public bool TwoFingerHold = true;
    /// <summary>双指轻点 / 长按呼出快捷盘总开关（默认开；与 TwoFingerTapSelect / TwoFingerHold 联动）。</summary>
    public bool TwoFingerRadial = true;
    /// <summary>PPT / 桌面批注双指上下滑动作（默认滚动墨迹；白板 / PDF 用另一个字段）。</summary>
    public TwoFingerVerticalAction TwoFingerVerticalAnno = TwoFingerVerticalAction.Scroll;
    /// <summary>白板 / PDF 双指上下滑动作（默认滚动视野）。</summary>
    public TwoFingerVerticalAction TwoFingerVerticalBoard = TwoFingerVerticalAction.Scroll;
    /// <summary>双指左右滑翻页开关（默认开；桌面批注本身不允许横滑翻页）。</summary>
    public bool TwoFingerHorizontalFlip = true;
    /// <summary>双指捏合（缩放）动作（默认 All：缩放画布与对象）。</summary>
    public TwoFingerPinchAction TwoFingerPinch = TwoFingerPinchAction.All;
    /// <summary>三指手势动作（默认 Erase：临时橡皮擦）。</summary>
    public MultiFingerAction ThreeFingerAction = MultiFingerAction.Erase;
    /// <summary>四指手势动作（默认 Off：关闭）。</summary>
    public MultiFingerAction FourFingerAction = MultiFingerAction.Off;
    /// <summary>兼容旧调用方：三指擦 = 三指手势为 Erase。</summary>
    public bool ThreeFingerErase
    {
        get => ThreeFingerAction == MultiFingerAction.Erase;
        set => ThreeFingerAction = value ? MultiFingerAction.Erase : MultiFingerAction.Off;
    }

    // ---- 面积统计（**只统计，不参与判定**）--------------------------------
    // 2026-10-24：学校红外屏没有真正的笔，杆子和手指同源；面积触发橡皮会在
    // 同一块屏上时大时小，导致“一会画笔、一会橡皮”。产品先取消面积橡皮，
    // 只保留三指及以上擦；这里继续采集面积，供以后重新设计。
    /// <summary>旧手掌判定倍数：仅用于日志里计算“按旧规则会不会判成手掌”。</summary>
    public float PalmFactor = 3f;
    /// <summary>手掌大面积擦（默认开；关闭后手掌按普通手指处理，不再触发擦除）。</summary>
    public bool PalmErase = true;

    // ---- 常量 ----
    public const double CleanMs = 150;          // 三指"一起落下"的时间窗（两指另有放宽规则）
    public const float CleanMoveLogical = 10f;  // 还没真画出去（逻辑像素；三指擦仍用它）
    public const double LongPressMs = 500;      // > 停顿成型的 400ms
    public const double TwoFingerHoldMs = 500;  // 两指长按 = 呼出盘（和单指长按同一个时长，触点数天然分开）
    public const float TapSlopLogical = 8f;     // 和 DwellTapLeaveNoInk 同一个数
    // ---- 两指手势的放宽规则（2026-10-28）----
    // 真机日志：第二指 20~60ms 就到了，但第一指已经移动超过 10px，旧规则仍判 Ignore。
    // 两指滑动本来就要先动，所以**不再要求第一指没动**；改为"时间差 + 两指距离"为主，
    // 第一指已经画出去的那一小笔在升级时撤掉（不进撤销栈）。
    public const double TwoFingerJoinMs = 300;  // 第二指最晚多久内可升级为手势
    public const float PairMaxLogical = 420f;   // 两指落下点的最大间距（宽松过滤掌根/另一只手）
    public const float TwoFingerPathLogical = 240f; // 晚到（>CleanMs）时，第一笔最多还能有多长
    public const float DirLockLogical = 14f;    // 两指方向锁（10 太容易在捏合起步被抢锁；2026-12-27 调稳到 14）
    public const float DirRatio = 1.25f;        // 主方向占比（原来 1.5，斜一点会一直不锁）
    public const float PageTurnLogical = 60f;   // 横滑翻页阈值（原来 80）
    /// <summary>双指捏合的门槛：两指距离变化超过 12% 才认"缩放"（2026-11-16）。
    /// 参考 ScaleGestureDetector 的 span slop：横向滑动时两手平行移动，距离基本不变，
    /// 而真捏合一开始就会变；12% 足够挡住"滑动时手指微微张合"的噪声。</summary>
    public const float PinchRatio = 0.12f;
    /// <summary>捏合门槛的**绝对下限**（逻辑像素）：两指靠得近时 12% 只有几像素，
    /// 会被"两个触点的事件先后到达"骗过去；再叠一条 10 逻辑像素的地板。</summary>
    public const float PinchMinLogical = 10f;
    /// <summary>捏合判据的"中点位移占比"：一指不动+另一指收拢时比值 = 0.50，
    /// 旧的 0.35 永远判不成捏合反被抢锁成纵滑（2026-12-27 改为 0.72 + 点积判据）。</summary>
    public const float PinchMidAllowance = 0.72f;

    /// <summary>
    /// 双指捏合是否主导（纯判据，2026-12-27）：
    /// 两指距离变化超过门槛 <paramref name="need"/>，且两指位移
    /// **不是明显同向平行**：点积 &lt;= 0（反向 / 一指固定）或中点位移占比 &lt;= 0.72。
    /// </summary>
    public static bool PinchSpanDominates(float change, float need, Vector2 vA, Vector2 vB, float midMove)
    {
        if (!(change > need)) return false;
        bool nonParallel = Vector2.Dot(vA, vB) <= 0f;
        return nonParallel || midMove <= change * PinchMidAllowance;
    }

    /// <summary>
    /// 两指是否在**明显同向移动**（纵滑 / 横滑 / 高倍率双指平移的前置条件）：
    /// 两指位移向量都够长、夹角不超过约 60°，且不能是一指几乎不动另一指在动。
    /// 捏合起步（反向 / 一指支点）因此不会被方向锁抢走，严格互斥（2026-12-27）。
    /// </summary>
    public static bool TwoFingersSameDirection(Vector2 vA, Vector2 vB)
    {
        float lenA = vA.Length(), lenB = vB.Length();
        float minLen = MathF.Min(lenA, lenB), maxLen = MathF.Max(lenA, lenB);
        if (minLen <= 1e-3f || minLen < maxLen * 0.15f) return false;
        float dot = Vector2.Dot(vA, vB);
        return dot > 0f && dot >= 0.5f * lenA * lenB;
    }

    /// <summary>
    /// 双指横滑是否允许翻页：白板 / PPT 放映 / 文档模式可以；
    /// **桌面批注禁横滑翻页**（2026-12-27 用户定：桌面只保留纵向滑动，不调 FlipPage）。
    /// </summary>
    public static bool AllowsHorizontalPageFlip(bool boardOn, bool pptMode, bool docOpen)
        => boardOn || pptMode || docOpen;

    /// <summary>双指横滑是否真的可用：设置开关开着，且当前场景允许横滑翻页。</summary>
    public bool TwoFingerHorizontalPageFlipAllowed(bool boardOn, bool pptMode, bool docOpen)
        => TwoFingerHorizontalFlip && AllowsHorizontalPageFlip(boardOn, pptMode, docOpen);

    /// <summary>
    /// 当前场景下双指手势是否还有任何可用动作（纵滑 / 横滑翻页 / 呼出盘）。
    /// 用来做「双指防误触」：三项全关时第二指直接 Ignore，不撤第一笔。
    /// </summary>
    public bool HasTwoFingerAction(bool boardOn, bool pptMode, bool docOpen, bool radialPaletteEnabled)
    {
        var vertical = (boardOn || docOpen) ? TwoFingerVerticalBoard : TwoFingerVerticalAnno;
        if (vertical != TwoFingerVerticalAction.Off) return true;
        if (TwoFingerHorizontalPageFlipAllowed(boardOn, pptMode, docOpen)) return true;
        return TwoFingerRadial && radialPaletteEnabled;
    }

    // ---- 双指纵滑惯性（2026-10-28；2026-11-07 抽到这里让界面也能用同一套）----
    public const float FlingMaxVy = UiTouchFling.MaxVelocity * 0.75f;      // 2026-12-27 收敛纵滑惯性上限
    public const float FlingStopVy = UiTouchFling.StopVelocity;     // 低于它 = 停
    public const float FlingDecayPerSec = UiTouchFling.DecayPerSecond * 1.3f; // 衰减稍快：轻轻一滑不飞屏
    public const float FlingMaxStepMs = UiTouchFling.MaxStepMs;     // 卡顿后别一跳半屏

    private sealed class Contact
    {
        public uint Id;
        public Vector2 Pos, Down;
        // 屏幕坐标（和 Pos 同时记）：相机变化时**只有被系统更新到的那根**会被重算，
        // 若捏合/平移拿画布坐标算，两根手指就分属不同相机时刻，表观距离会抖（见 DocTouchGestureMove）。
        public Vector2 Screen, ScreenDown;
        public float Size;          // 接触面积（长边，物理像素；0 = 屏不报）——**只给诊断用**
        public double DownMs;
        public bool InWindow;       // 落下时在"一起落下"窗口里
        public bool Moved;          // 路径超过 CleanMoveLogical
        public float Path;          // 走过的路程
    }

    private readonly List<Contact> _c = new();
    private double _gestureStartMs;  // 这一轮手势的起点（全部抬起时清）
    private bool _threeSession;      // 这一轮三指手势已起头（用于四指并入 / 升级）
    private double _threeStartMs;    // 三指手势起头时刻（150ms 窗内四指可升级）

    // ---- 手掌擦的"相对指纹"（2026-10-05）----
    //
    // 为什么不能用绝对阈值：不同屏上报的"接触尺寸"量纲不通、跨机器不可移植
    // （用户实测：学校大屏在隔壁 Ink-Canvas 里要乘 **0.25**；上游 issue #112 里还有要乘 **>1** 的框）。
    // 做法：**这台机器自己的手指基线** = 最近"非手掌"单指尺寸的 EMA；手掌 = 明显大于基线。
    // 基线只喂"判定为手指"的样本，所以手掌不会把它越带越大；换机器自然重新学。
    private float _fingerBaseline;        // 物理像素（0 = 还没学到）
    public float FingerBaseline => _fingerBaseline;      // 诊断：当前手指基线
    public float LastSize { get; private set; }          // 诊断：这次触点长边
    public bool WouldPalm { get; private set; }          // 诊断：按旧面积规则会不会判成手掌
    public int LastContactCount { get; private set; }    // 诊断：这次按下后的触点数

    public readonly record struct ContactView(uint Id, Vector2 Pos, Vector2 Down,
                                              float Size, float Path, bool Moved,
                                              Vector2 Screen, Vector2 ScreenDown);
    /// <summary>两指数据。`A/B` = 画布坐标，`ScreenA/ScreenB` = 屏幕坐标（手势数学用后者）。</summary>
    public readonly record struct PairView(uint IdA, Vector2 A, uint IdB, Vector2 B,
                                          Vector2 ScreenA, Vector2 ScreenB);

    /// <summary>当前触点（只读；Engine 拿它算双指增量）。</summary>
    public IReadOnlyList<ContactView> Views
    {
        get
        {
            var list = new List<ContactView>(_c.Count);
            foreach (var k in _c)
                list.Add(new ContactView(k.Id, k.Pos, k.Down, k.Size, k.Path, k.Moved,
                                         k.Screen, k.ScreenDown));
            return list;
        }
    }

    public int Count => _c.Count;
    public bool Any => _c.Count > 0;
    /// <summary>除了 <paramref name="id"/> 还有别的触点吗。</summary>
    public bool AnyOther(uint id)
    {
        foreach (var k in _c) if (k.Id != id) return true;
        return false;
    }

    /// <summary>指针是否还活着（销“抬手消息丢了”的账用）。</summary>
    public readonly PointerLiveness Life = new();
    /// <summary>找一根抬手消息丢了的触点；没有返回 false。</summary>
    public bool TryFindLost(double nowMs, uint exceptId, out uint lostId)
    {
        lostId = 0;
        foreach (var k in _c)
        {
            if (k.Id == exceptId || !Life.Lost(k.Id, nowMs)) continue;
            lostId = k.Id;
            return true;
        }
        return false;
    }

    /// <summary>这个触点还在表里吗？（"幽灵 up"——合成注入补发 / 系统丢 up 后补发——
    /// 靠它和"最后一次真抬手"区分开，见 Engine.TouchUpDispatch 的 Erase 分支。）</summary>
    public bool Contains(uint id)
    {
        foreach (var k in _c) if (k.Id == id) return true;
        return false;
    }
    public int MaxSeen { get; private set; }      // 这块屏最多同时报过几个触点（诊断用）
    public bool SawArea { get; private set; }     // 这块屏报过非零面积吗（**只给诊断**）
    public bool LongPressFired { get; private set; }
    public bool TwoFingerHoldFired { get; private set; }
    public void ClearLongPress() { LongPressFired = false; TwoFingerHoldFired = false; }

    public void Reset()
    {
        _c.Clear();
        LongPressFired = false;
        TwoFingerHoldFired = false;
        _gestureStartMs = 0;
        _threeSession = false;
        _threeStartMs = 0;
    }

    /// <summary>两指数据（不够两个返回 false）。</summary>
    public bool TryPair(out PairView pair)
    {
        pair = default;
        if (_c.Count < 2) return false;
        pair = new PairView(_c[0].Id, _c[0].Pos, _c[1].Id, _c[1].Pos,
                            _c[0].Screen, _c[1].Screen);
        return true;
    }

    /// <summary>
    /// 指定两根触点的数据（**双指手势"钉 id"用**，2026-10-09）。
    ///
    /// 为什么需要：`TryPair()` 取的是"表里前两个"——表里混进第三触点（掌根）或
    /// 手指抬-落被重报、追加到表尾之后，"前两个"就会换人：中点在两对触点之间来回跳，
    /// 真机表现就是**双指上下滑"嘟嘟地上下抖"**。钉住 id 后，手掌/杂触点一律不参与。
    /// </summary>
    public bool TryPair(uint idA, uint idB, out PairView pair)
    {
        pair = default;
        Contact a = null, b = null;
        foreach (var k in _c)
        {
            if (k.Id == idA) a = k;
            else if (k.Id == idB) b = k;
        }
        if (a == null || b == null) return false;
        pair = new PairView(a.Id, a.Pos, b.Id, b.Pos, a.Screen, b.Screen);
        return true;
    }

    /// <summary>
    /// 触点落下 → 定角色（"干净开始"规则）。`sizePx` 只用来给诊断记数，**不参与判定**。
    /// `screenX/screenY` = 相机换算**之前**的屏幕点；双指手势的距离/中点必须用它
    /// （不传时退回画布坐标，只给"直接问判定"的自检用）。
    /// </summary>
    public TouchVerdict Down(uint id, float x, float y, float sizePx, double nowMs, float dpi,
                             float screenX = float.NaN, float screenY = float.NaN,
                             bool forceErase = false, bool suppressTwoFinger = false)
    {
        if (float.IsNaN(screenX)) screenX = x;
        if (float.IsNaN(screenY)) screenY = y;
        _c.RemoveAll(k => k.Id == id);          // 防"TouchUp 丢了 → 永远多一根手指"
        if (_c.Count == 0) _gestureStartMs = nowMs;

        bool inWindow = nowMs - _gestureStartMs <= CleanMs;
        var c = new Contact
        {
            Id = id, Pos = new Vector2(x, y), Down = new Vector2(x, y),
            Screen = new Vector2(screenX, screenY), ScreenDown = new Vector2(screenX, screenY),
            Size = sizePx, DownMs = nowMs, InWindow = inWindow,
        };
        _c.Add(c);
        if (_c.Count > MaxSeen) MaxSeen = _c.Count;
        if (sizePx > 0f) SawArea = true;        // 诊断读数

        // ---- 面积只记账，不参与角色判定（2026-10-24 起）----
        // 以前这里会把“明显大于手指基线”的单触点判成手掌并返回 Erase；学校
        // 红外屏的杆子/手指同源，面积抖动让同一支笔时而写、时而擦。现在：
        //   · 单指/多指仍然照常写字（面积不拦）；
        //   · 只有三指及以上才擦（见下面角色判定）；
        //   · 面积、基线、旧规则会判成手掌的结果都留给 TouchStats 采样。
        LastSize = sizePx;
        WouldPalm = false;
        LastContactCount = _c.Count;
        // 手掌擦 / 擦除会话中的追加触点：直接按擦除进会话，不参与“几指算擦”的角色判定，
        // 也不污染手指基线（手掌面积很大，学进去会把以后的手指也当手掌）。
        if (forceErase) return TouchVerdict.Erase;
        if (sizePx > 0f)
        {
            if (_fingerBaseline <= 0f)
                _fingerBaseline = sizePx;
            else
            {
                WouldPalm = sizePx > _fingerBaseline * PalmFactor;
                _fingerBaseline += (sizePx - _fingerBaseline) * 0.25f;
            }
        }

        // ---- 角色判定 ----
        // 三指 / 四指走"干净开始"：时间窗 + 第一指没画出去，避免掌根晚到变擦。
        // 两指手势**放宽**（2026-10-28）：真机双指滑动时第一指一定先动，
        // 旧规则 `!_c[0].Moved` 会把第二指判成 Ignore，第一指继续落墨。
        // 现在只看两指落下的时间差和落点距离；第一指已经画出的那一小笔
        // 由 Engine 在切到 Gesture2 时撤掉（CancelTouchStroke，不进撤销栈）。
        if (_c.Count >= 3)
        {
            if (!Enabled) return TouchVerdict.Ignore;
            bool clean = inWindow && !_c[0].Moved;
            if (_c.Count >= 4)
            {
                // 4 指：四指动作可用且干净开始（含"刚起头尚未展开的三指手势 150ms 窗内"）→ 映射四指。
                bool fourClean = clean
                    || (_threeSession && nowMs - _threeStartMs <= CleanMs && !_c[0].Moved);
                if (FourFingerAction != MultiFingerAction.Off && fourClean)
                    return MultiFingerVerdict(FourFingerAction);

                // 否则（四指关，或四指与三指同为 Erase）：
                // 已在三指会话中，或三指动作可用且干净开始 → 走三指动作；否则 Ignore。
                if (ThreeFingerAction != MultiFingerAction.Off)
                {
                    // 三指和四指都选 Erase：第 4 指并入当前擦除会话，绝不中断。
                    if (ThreeFingerAction == MultiFingerAction.Erase && (_threeSession || clean))
                        return TouchVerdict.Erase;
                    // 已在三指选 / 盘会话：第 4 指只是并入，不要重复触发。
                    if (_threeSession) return TouchVerdict.Ignore;
                    if (clean)
                    {
                        _threeSession = true;
                        _threeStartMs = nowMs;
                        return MultiFingerVerdict(ThreeFingerAction);
                    }
                }
                return TouchVerdict.Ignore;
            }

            // 3 指：三指动作关闭时只返回 Ignore，触点**保留在表里**，
            // 以便 150ms 窗内第 4 指到达时 _c.Count==4 能顺利触发 FourFingerAction；
            // 也不能抢走正在写的那一笔（直到真的落满 4 指才升级撤笔）。
            if (ThreeFingerAction != MultiFingerAction.Off && clean)
            {
                _threeSession = true;
                _threeStartMs = nowMs;
                return MultiFingerVerdict(ThreeFingerAction);
            }
            return TouchVerdict.Ignore;
        }

        if (_c.Count == 2)
        {
            if (!Enabled) return TouchVerdict.Ignore;
            // 双指防误触：当前场景下纵滑 / 横滑翻页 / 呼出盘全关且无选中对象、非展台 / 文档时，
            // 第二根手指直接忽略（不升级 Gesture2，连第一笔都不撤）。
            if (suppressTwoFinger) return TouchVerdict.Ignore;

            // 以**落下时刻**认第一/第二指，不依赖列表顺序（防重报/乱序）。
            var first = _c[0].DownMs <= _c[1].DownMs ? _c[0] : _c[1];
            var second = ReferenceEquals(first, _c[0]) ? _c[1] : _c[0];
            double joinMs = second.DownMs - first.DownMs;
            float pairDist = Vector2.Distance(first.ScreenDown, second.ScreenDown);
            bool pairNear = pairDist <= PairMaxLogical * dpi;
            // 150ms 内：只要两指落点别太远就认（快速双指滑动，第一指已经动也算）。
            // 150~300ms：第一笔还没画长才认，避免写字中途晚到的掌根把字撤掉。
            bool early = joinMs <= CleanMs;
            bool lateOk = joinMs <= TwoFingerJoinMs
                          && first.Path <= TwoFingerPathLogical * dpi;
            return pairNear && (early || lateOk)
                ? TouchVerdict.Gesture2
                : TouchVerdict.Ignore;
        }

        return SingleVerdict();
    }

    private TouchVerdict SingleVerdict()
        => (Enabled && SingleFingerRoam) ? TouchVerdict.Roam : TouchVerdict.Write;

    private static TouchVerdict MultiFingerVerdict(MultiFingerAction action) => action switch
    {
        MultiFingerAction.Erase => TouchVerdict.Erase,
        MultiFingerAction.Select => TouchVerdict.Select,
        MultiFingerAction.Radial => TouchVerdict.Radial,
        _ => TouchVerdict.Ignore,
    };

    /// <summary>触点移动：更新路径 / 位置（画布 + 屏幕两套）。</summary>
    public void Move(uint id, float x, float y, float dpi,
                     float screenX = float.NaN, float screenY = float.NaN)
    {
        var c = _c.Find(k => k.Id == id);
        if (c == null) return;
        var nextScreen = !float.IsNaN(screenX) && !float.IsNaN(screenY)
            ? new Vector2(screenX, screenY)
            : new Vector2(x, y);
        float d = Vector2.Distance(nextScreen, c.Screen);
        c.Path += d;
        c.Pos = new Vector2(x, y);
        c.Screen = nextScreen;
        if (!c.Moved && c.Path > CleanMoveLogical * dpi) c.Moved = true;
    }

    public void Up(uint id) => _c.RemoveAll(k => k.Id == id);

    /// <summary>
    /// 40ms 心跳（引擎在笔画进行中本来就有一颗定时器）：长按判定。
    /// 判据和"点一下不留墨"同一个数（路径 ≤8 逻辑像素），所以**和停顿成型互斥**：
    /// 停顿成型要"已经画出东西"（点数 ≥3 + 识别器最短长度），长按要"从头到尾没画出去"。
    /// </summary>
    public void Tick(double nowMs, float dpi)
    {
        if (!Enabled) return;                    // 总开关关掉：只剩单指书写，长按也不判

        // **两指长按 = 呼出盘**（2026-10-05）：两根手指都"从头到尾没动"才算。
        // 和单指长按各判各的（触点数不同，天然分开）；判据复用 TapSlop（和"点一下不留墨"同一个数）。
        if (_c.Count == 2)
        {
            if (!TwoFingerHold || TwoFingerHoldFired) return;
            if (_c[0].Moved || _c[1].Moved) return;
            if (_c[0].Path > TapSlopLogical * dpi || _c[1].Path > TapSlopLogical * dpi) return;
            if (nowMs - _c[0].DownMs < TwoFingerHoldMs || nowMs - _c[1].DownMs < TwoFingerHoldMs) return;
            TwoFingerHoldFired = true;
            Console.WriteLine("触摸：两指长按成立 → 呼出盘");
            return;
        }

        if (_c.Count != 1) return;
        var c = _c[0];
        if (c.Moved || !LongPressSelect) return;
        if (nowMs - c.DownMs < LongPressMs) return;
        if (c.Path > TapSlopLogical * dpi) return;
        if (LongPressFired) return;
        LongPressFired = true;
        Console.WriteLine("触摸：长按成立 → 选择（框选 / 点选）");
    }

    /// <summary>两指点按（松手时问一次）：两个触点都没动、都刚落下。</summary>
    public bool TwoFingerTap(double nowMs, float dpi, out Vector2 mid)
    {
        mid = default;
        if (!Enabled || !TwoFingerTapSelect || _c.Count != 2) return false;
        if (_c[0].Moved || _c[1].Moved) return false;
        if (_c[0].Path > TapSlopLogical * dpi || _c[1].Path > TapSlopLogical * dpi) return false;
        if (nowMs - _c[0].DownMs > 300 || nowMs - _c[1].DownMs > 300) return false;
        mid = (_c[0].Pos + _c[1].Pos) * 0.5f;
        return true;
    }

    /// <summary>触点的包围盒（画布坐标），外扩一圈。</summary>
    public RectF ContactBounds(float inflate)
    {
        var r = RectF.Empty;
        foreach (var k in _c) r.Add(k.Pos.X, k.Pos.Y);
        if (r.IsEmpty) return r;
        return r.Inflate(inflate);
    }
}

/// <summary>
/// 双指捏合的「100% 磁吸吸附」纯逻辑（2026-12-27）：
///   · 未吸附时，原始目标倍率进入 [0.95, 1.05] → 锁定精确 1.0；
///   · 已吸附时，原始倍率仍在滞回带 [0.92, 1.08] 内 → 保持 1.0；
///   · 原始倍率超出 [0.92, 1.08] → 脱离吸附，交给 raw 继续平滑缩放。
/// 白板 / PDF / 桌面批注 / 聚焦共用；`snapped` 是这一轮手势的吸附状态。
/// </summary>
internal static class TouchZoomSnap
{
    public const float EnterMin = 0.95f, EnterMax = 1.05f;
    public const float ReleaseMin = 0.92f, ReleaseMax = 1.08f;

    public static float Apply(float rawZoom, ref bool snapped)
    {
        if (float.IsNaN(rawZoom) || float.IsInfinity(rawZoom)) return rawZoom;
        if (snapped)
        {
            if (rawZoom >= ReleaseMin && rawZoom <= ReleaseMax) return 1f;
            snapped = false;
            return rawZoom;
        }
        if (rawZoom >= EnterMin && rawZoom <= EnterMax)
        {
            snapped = true;
            return 1f;
        }
        return rawZoom;
    }
}
