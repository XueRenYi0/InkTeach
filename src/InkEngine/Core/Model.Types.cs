// [职责] Tool / StrokeKind / CurveAxis / RectF / InkPoint 等基础类型。
// [测试] --unittest

using System;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkEngine;

public enum Tool
{
    Pen = 0,
    Highlighter = 1,
    Laser = 2,
    Eraser = 3,
    Marquee = 4,
    Line = 5,
    Rectangle = 6,
    Ellipse = 7,
    Arrow = 8,
    /// <summary>截图：拖一个框，把屏幕那一块抓成图像对象。</summary>
    Capture = 9,

    /// <summary>
    /// 像素橡皮：擦掉笔迹的**一部分**（一笔被切成两段），和"碰到哪一条就整条删"
    /// 的 <see cref="Eraser"/> 是两种工具，不是同一个工具的两档。
    ///
    /// 落点是**竖着的黄金比例矩形**（高 : 宽 = 1.618，见 Engine.PixelEraser*）：
    /// 实际用法是"从上往下抹一段"（一列板书、一个竖排的字），不是横扫一行。
    /// 同行都有这一档（OneNote 的"笔划橡皮" vs GoodNotes 的"精细橡皮"），
    /// 取舍与调研见 调研-橡皮擦.md。
    /// </summary>
    PixelEraser = 10,

    /// <summary>
    /// 圆（2026-09-19 第二批）：按下 = **圆心**、拖出去 = 半径。
    ///
    /// 和 <see cref="Ellipse"/> 是两个工具，不是"一个工具的两档"：椭圆的定义元素是
    /// **中心 + 两条半轴**（要能分别拉长拉短），圆的定义元素是**圆心 + 半径**（拉哪边都一样）。
    /// 用户看到的也是两件事："画个正圆"和"画个椭圆"。
    /// </summary>
    Circle = 11,

    /// <summary>
    /// 三角形（2026-09-19 第二批第②步）：和其余图形同一套"**一按一拖**"——
    /// 按下拖出一个外框，松手得到"底边水平、左右对称"的三角形（见 <see cref="StrokeKind.Triangle"/>）。
    /// </summary>
    Triangle = 12,

    /// <summary>
    /// 平行四边形（2026-09-19 第二批第②步）：一按一拖出来的底边水平、上边右移 1/4 宽的
    /// 平行四边形（见 <see cref="StrokeKind.Parallelogram"/>）。
    /// </summary>
    Parallelogram = 13,

    /// <summary>
    /// 坐标系（2026-09-19 第三批）：一按一拖定**外框**，得到一个十字轴
    /// （x 轴向右、y 轴向上，正方向端带箭头）＋ 等距刻度线（见 <see cref="StrokeKind.Coordinate"/>）。
    ///
    /// 为什么老师要它：每讲一次函数就要画一次，而且是"画完还得标刻度"的活。
    /// 刻度**数字**这一轮不做（用户 2026-09-19 定："高中数学坐标系画的时候很少会用到这个刻度，
    /// 到时候也会简单标一下"）——所以就没有"往内容层写字"这套地基的负担。
    /// </summary>
    Coordinate = 14,

    /// <summary>
    /// 数轴（2026-09-19 第三批）：一按一拖得到一条**水平**直线（右端带箭头）＋ 等距刻度线。
    /// 初高中的不等式、区间、集合都从数轴开始画（见 <see cref="StrokeKind.NumberLine"/>）。
    /// </summary>
    NumberLine = 15,

    /// <summary>
    /// 抛物线（2026-09-20 第四批）：按下 = **顶点**，拖出去 = **开口控制点**
    /// （一次定下"半宽"和"深度"）。
    ///
    /// **四种开口（上 / 下 / 左 / 右）不是四个工具**，而是对象自己的
    /// <see cref="Stroke.CurveAxis"/> 那一档（见 <see cref="CurveAxis"/> 的注释）：
    /// 四种开口共用的定义元素、手柄、命中、存档全都一模一样，差别只在
    /// "谁是自变量"这一件事上——那就是一个属性，不是一种新图形。
    /// </summary>
    Parabola = 16,

    /// <summary>
    /// 双曲线（2026-09-20 第四批）：按下 = **中心**，拖出去 = **外角点**
    /// （`a = |Δx|`、`b = |Δy|`，和椭圆同一套存法）。
    ///
    /// 方向（实轴沿 x / 沿 y）同样由 <see cref="Stroke.CurveAxis"/> 决定。
    /// **注意方向换了之后实半轴 / 虚半轴的语义会互换**，手柄读数和命名必须跟着换
    /// （见 <see cref="Stroke.HyperbolaALocal"/>）。
    /// </summary>
    Hyperbola = 17,

    /// <summary>
    /// 正弦（2026-09-20 第四批）：**一个周期**的正弦图象。
    ///
    /// 按下 = **图象起点**（第一个零点，也就是老师画的那条 y 轴所在的位置），
    /// 往右拖 = 一个周期宽 ＋ 振幅。他想要两三个周期，就并排画两三条——
    /// 这个对象画出来**就是一个周期**，这正是课本上要的那个形状。
    /// </summary>
    Sine = 18,

    /// <summary>
    /// 余弦（2026-09-20 第四批）：同正弦，只是**起点在峰顶**（`f(0) = 1`）——
    /// 老师把 y 轴画在哪个位置，那个位置就是峰。
    /// </summary>
    Cosine = 19,

    /// <summary>
    /// **圆柱**（2026-09-20 第五批：照 InkClass 的 `case 6` 搬过来）：
    /// 按下 → 拖出**外接矩形**（左右 = 直径、上下 = 母线长），松手就成。
    /// 顶面画整圈、底面只画看得见的下半圈，被挡住的上半圈走**虚线**（辅助几何槽）。
    /// </summary>
    Cylinder = 20,

    /// <summary>
    /// **圆锥**（照 InkClass 的 `case 7`）：同样一次拖出外接矩形，
    /// 顶点 = 矩形**上边中点**，底面椭圆只画下半圈（上半圈虚线），两条母线连到顶点。
    /// </summary>
    Cone = 21,

    /// <summary>
    /// **长方体**（2026-09-20 第五批：照 InkClass 的 `case 9`，**两笔**）：
    /// 第 1 笔拖出**正面矩形**，第 2 笔拖出**深度**（往后上方 45° 退）。
    /// 三个控制点 = 正面矩形两角 ＋ **背面右下角**（它同时把深度记下来，见 `SetCuboidDepth`）。
    /// 背面被挡住的三条棱（背面下横、斜左下、背面左竖）走**虚线**（辅助几何槽）。
    ///
    /// ⚠ **2026-09-20 第十二批：面板入口撤掉了**（用户："四面体／长方体那两格似乎可以
    /// 删除掉了，没用了"）。撤的是**入口**，不是画法：这个工具值、`StrokeKind.Cuboid`
    /// 和整条画法都留着——旧板书里那些长方体要能打开、能选中、能删
    ///（和 2026-09-19 撤「数轴」入口同一条规矩，见 计划-图形工具.md 11.2）。
    /// </summary>
    Cuboid = 22,

    /// <summary>
    /// **四面体**（照 InkClass 的 `case 26`，**两笔**）：第 1 笔拖出**底面三角形**
    ///（底边水平、顶点居中向上），第 2 笔拖出**顶点**。四个控制点 = 底面三点 ＋ 顶点。
    /// 他的画法里**没有虚线棱**（六条棱全实线），我们照旧。
    ///
    /// ⚠ 面板入口同样是 2026-09-20 第十二批撤掉的（和长方体一起）；画法与存档都留着。
    /// 它其实是个**固定的三棱锥**，现在有了「棱锥」那一格（3/4/5/6 ＋ 直/斜），
    /// 想要四面体就画一个三棱锥。
    /// </summary>
    Tetrahedron = 23,

    /// <summary>
    /// **棱柱**（2026-09-20 第十一批，用户提的）：3/4/5/6 棱柱 ＋ 直/斜通吃。
    ///
    /// 画法是**立着**的（和长方体**不是**一个朝向，两者并存，见 计划-图形工具.md §32）：
    ///   · 第 1 笔拖一个框 = **底面投影后的外接框**，底面是内接其中的**正 n 边形**；
    ///   · 第 2 笔拖到**顶面中心**该在的地方（照四面体"拖到哪就是哪"）：
    ///     往上拖 = **直棱柱**（那一笔会被轻微吸附吸到竖直），拖歪 = **斜棱柱**。
    /// 三个控制点 = 底面外接框两角 ＋ **顶面中心**（侧棱向量 = 顶心 − 底心）。
    /// 几边形由 <see cref="Stroke.PrismSides"/> 决定（画之前在图形面板那一格选）。
    /// </summary>
    Prism = 24,

    /// <summary>
    /// **棱锥**（2026-09-20 第十二批，用户提的）：和棱柱**同一套手感**，只是"顶上那个东西"
    /// 从一个面变成一个点——第 1 笔拖**底面外接框**、第 2 笔拖**顶点**该在的地方。
    /// 往上拖 = **直棱锥**（那一笔会被轻微吸附吸到竖直），拖歪 = 斜棱锥。
    /// 三个控制点 = 底面外接框两角 ＋ 顶点；几边形同样由 <see cref="Stroke.PrismSides"/> 定。
    ///
    /// 几何上它和棱柱／棱台是**一族**（底面正 n 边形 ＋ 顶面），差别只在顶面怎么来，
    /// 见 <see cref="Stroke.PrismFamilyEdges"/>。
    /// </summary>
    Pyramid = 25,

    /// <summary>
    /// **棱台**（2026-09-20 第十二批）：棱锥**截掉上面一小截**剩下的那部分——
    /// 上下两个面是**同形的正 n 边形**、下面的比上面大。
    ///
    /// 画法**和棱柱完全一样、也是两笔**（用户定的："上底按固定比例缩，两笔画完"）：
    /// 第 1 笔拖**下底**外接框、第 2 笔拖**上底中心**该在的地方。上底多大不靠拖——
    /// 按固定比例缩出来（<see cref="ShapeSpec.FrustumTopScale"/>），所以少了第三笔。
    ///
    /// ⚠ 因此**拖得越高、看起来越"尖"**是错觉：上底大小由比例定，只跟着下底走。
    /// </summary>
    Frustum = 26,

    /// <summary>
    /// **圆台**（2026-09-20 第十三批，用户："再加一个圆台"）：<see cref="Cone"/> 截掉上面一截。
    ///
    /// 画法和 <see cref="Cylinder"/> / <see cref="Cone"/> **一模一样**：
    /// **拖一个外接矩形，一笔画完**（左右 = 下底直径、上下 = 总高）。上底多大不靠拖——
    /// 按固定比例缩（<see cref="ShapeSpec.FrustumTopScale"/>，和「棱台」同一个数）。
    ///
    /// 所以它是个**一笔**图形（不在 `Engine.PlanOf` 那张多笔表里），
    /// 也没有档位点（和圆柱 / 圆锥一样）。
    /// </summary>
    ConeFrustum = 27,

    /// <summary>
    /// **球**（2026-09-20 第十四批，用户："再加加入球"）：和圆柱 / 圆锥 / 圆台同族，
    /// **拖一个外接矩形、一笔画完**（半径取矩形里内切的正圆，见 `Stroke.SphereLocal`）。
    ///
    /// 它比别的立体多两笔"内部线"：赤道那个椭圆（下半圈实线、上半圈虚线）——
    /// 不然画出来的球和「圆」长得一样（详见 <see cref="StrokeKind.Sphere"/> 那段）。
    /// </summary>
    Sphere = 28,

    /// <summary>
    /// **正切 y = tan x**（2026-09-20 第十五批，用户："可以画正切"）：和正弦 / 余弦放在
    /// 同一行、同一族，但**画法是一笔**（它没有"周期"和"振幅"两个可以分开拖的量）。
    ///
    /// 按下 = 原点（这一支的中心，也是图象和 x 轴的交点）；拖出去 = **以它为中心的框**：
    ///   · 横向 = **半支长** → 左右两条渐近线正好落在框的左右两边；
    ///   · 纵向 = **可视半高** → 曲线冲到那儿就截断（框外的部分不画）。
    /// 横竖**共用一个单位**（见 <see cref="Stroke.TangentUnitLocal"/>），所以它**拖不变形**。
    ///
    /// 一笔图形 → 不在 `Engine.PlanOf` 那张多笔表里；也没有档位点。详见
    /// <see cref="StrokeKind.Tangent"/> 那段。
    /// </summary>
    Tangent = 29,

    /// <summary>
    /// **波浪线**（2026-09-20 第十六批，用户："还有一个另外的很多周期的波浪的弦函数线"）：
    /// 多周期正弦波，**一笔**（和正弦 / 余弦同族，手感也同族）。
    ///
    /// 和「正弦」那一格的分工（用户定的，两格都在曲线那一行）：
    ///   · **正弦** = 框宽就是**一个周期**（讲"一个周期的图象"用）；
    ///   · **波浪线** = 横向拖的是**要画多长**、周期由振幅定
    ///     （讲周期性、多个周期一起看用）。
    /// 详见 <see cref="StrokeKind.Wave"/>。
    /// </summary>
    Wave = 30,

    /// <summary>
    /// **椭圆（带焦点）**（2026-09-22，用户："还有在第二行增加椭圆，要带焦点"）：
    /// 放在**第二行（曲线那一行）**的一格，画出来是一个**圆锥曲线意义上的椭圆**——
    /// 椭圆本身 ＋ **两个焦点**；另有一档"有 / 无焦点三角形"（三角形第三个顶点在椭圆上，
    /// 可以在椭圆上拖着走，用来讲 `|PF₁| + |PF₂| = 2a`）。
    ///
    /// 和第一行那个 <see cref="Tool.Ellipse"/> **两个工具并存**（用户 2026-09-22 拍板：
    /// "新增一格，两格并存"）：那一个是"画个椭圆图形"（只要形状、没有焦点），
    /// 这一个是为了讲焦点 / 焦点三角形的题。
    ///
    /// 定义元素和 <see cref="StrokeKind.Ellipse"/> **完全一样**（中心 ＋ 外角点，
    /// 于是 a = |dx|、b = |dy|），所以画法、两个半轴手柄、紧框**全都共用那一份**
    /// —— 多出来的只有一个"P 在椭圆上的角度"和一个"画不画焦点三角形"的开关。
    /// </summary>
    ConicEllipse = 31,

    /// <summary>
    /// **文本工具**（2026-10-31）：和画笔一样是常驻工具，不是“点一下插一个框”的动作。
    /// 选中后光标变 I-beam；点画布空白 = 在点击处新建文本框并进入编辑，
    /// 点已有文字 = 选中它，点空白以外的地方不会落墨。
    ///
    /// 它和 <see cref="StrokeKind.TextBox"/> 是两件事：这个枚举值是“当前手里拿什么”，
    /// 文本框对象自己仍然以 <see cref="StrokeKind.TextBox"/> 识别；新建的 Stroke.Tool
    /// 仍写 <see cref="Marquee"/>，避免旧程序读到不认识的新工具值。
    /// </summary>
    Text = 32,

    /// <summary>五角星：中心 → 外半径，正五角星；大小/旋转复用选中框。</summary>
    Star = 33,
    /// <summary>梯形：一个框画出默认等腰梯形；四个顶点可调，上下底保持平行。</summary>
    Trapezoid = 34,
    /// <summary>扇形：圆心 → 半径，默认 90°；圆弧端点可调 5°~360°。</summary>
    Sector = 35,
    /// <summary>
    /// 空间直角坐标系（2026-11-03 加）：原点 + 三个正半轴端点。
    /// 只画正半轴；x 向右、z 向上、y 沿立体图的斜二测方向，不带网格和字母。
    /// </summary>
    SpaceCoordinate = 36,

    /// <summary>
    /// **正五边形**（2026-12-12）：按下 = 中心，拖出去 = 外接圆半径；
    /// 默认尖顶朝上。选中后一个顶点手柄可以改半径 / 朝向（始终保持正形）。
    /// 和 <see cref="Tool.Circle"/> 同一套"中心 + 半径"存法。
    /// </summary>
    RegularPentagon = 37,

    /// <summary>**正六边形**（2026-12-12）：同正五边形，默认尖顶朝上（苯环画法）。</summary>
    RegularHexagon = 38,

    /// <summary>**正八边形**（2026-12-12）：同正五边形，默认**平顶平底**（STOP 标志那种）。</summary>
    RegularOctagon = 39,

    /// <summary>
    /// **折线 / 多边形**（2026-12-12）：点击落点、点间自动连线。
    /// 双击 / Enter / 右键结束 = 开放折线；最后一下点回起点附近 = 闭合多边形。
    /// 画出来的对象是"精确折线笔迹"（`ExactPolyline`），不新增 StrokeKind。
    /// </summary>
    Polyline = 40,

    /// <summary>
    /// **反比例函数 y = k/x**（第一批初高中初等函数）：按下 = 原点 O，拖出 = 局部外角点；
    /// 局部框 ±halfX × ±halfY 内严格裁剪，左右两支独立、绝不跨渐近线连线。
    /// </summary>
    Reciprocal = 41,

    /// <summary>**指数函数 y = a^x**（初等函数第一批）：原点 + 外角点定局部框，底数 a 存 FuncParam。</summary>
    Exponential = 42,

    /// <summary>**对数函数 y = log_a x**（初等函数第一批）：同上，按 y 反解 x = a^y 采样。</summary>
    Logarithmic = 43,

    /// <summary>**幂函数 y = x^α**（初等函数第一批）：支持经典 8 档与连续 α，分奇偶/分数幂处理定义域。</summary>
    PowerFunc = 44,

    /// <summary>**一次函数 y = kx + b**（初等函数第二批）：原点 + 外角点定局部框，精确裁剪到框边。</summary>
    Linear = 45,

    /// <summary>**二次函数 y = a(x − h)² + k**（初等函数第二批）：顶点式，对称轴为辅助虚线。</summary>
    Quadratic = 46,

    /// <summary>**对勾函数 y = ax + b/x**（初等函数第二批）：两支独立采样，斜渐近线 + 纵渐近线。</summary>
    CheckFunc = 47,

    /// <summary>
    /// **三次函数 y = a(x − h)³ + p(x − h) + k**（高中导数压轴，拐点中心对称参数化）：
    /// 默认 y = x³ − 3x（极值 (−1, 2) / (1, −2)，对称中心 (0, 0)）。
    /// </summary>
    CubicFunc = 48,

    /// <summary>
    /// **单位圆（三角函数线）**（2026-12-26 P2 阶段 2）：按下 = 圆心、拖出 = 半径（正圆）。
    /// 默认终边角 α = π/4；正弦线 MP / 余弦线 OM / 正切线 AT 默认开启。
    /// </summary>
    UnitCircle = 49,

    /// <summary>
    /// **正态分布曲线** N(μ, σ²)（2026-12-26 P2 阶段 2）：按下 = 原点 O，拖出 = 局部窗口外角；
    /// `FuncParam` 存 σ（默认 1）、`FuncParamB` 存 μ（默认 0），接入 11.1.0 初等函数体系。
    /// </summary>
    NormalDist = 50,

    /// <summary>
    /// **自定义函数 y = f(x)**（2026-12-26 收官增强 2 · 高三导数）：按下 = 原点 O，拖出 = 局部窗口外角，
    /// 表达式存 <see cref="Stroke.CustomFuncExpr"/>（默认高三导数第一母图 y = x·eˣ），
    /// 接入初等函数体系（采样 / 切线 / 区间最值 / 坐标系）。
    /// </summary>
    CustomFunc = 51,
}

/// <summary>An axis-aligned rectangle in virtual-desktop pixels.</summary>
public struct RectF
{
    public float MinX, MinY, MaxX, MaxY;

    public static RectF Empty => new()
    {
        MinX = float.MaxValue, MinY = float.MaxValue,
        MaxX = float.MinValue, MaxY = float.MinValue,
    };

    public bool IsEmpty => MaxX < MinX;

    public void Add(float x, float y)
    {
        if (x < MinX) MinX = x;
        if (y < MinY) MinY = y;
        if (x > MaxX) MaxX = x;
        if (y > MaxY) MaxY = y;
    }

    public void Add(RectF other)
    {
        if (other.IsEmpty) return;
        if (other.MinX < MinX) MinX = other.MinX;
        if (other.MinY < MinY) MinY = other.MinY;
        if (other.MaxX > MaxX) MaxX = other.MaxX;
        if (other.MaxY > MaxY) MaxY = other.MaxY;
    }

    public bool Intersects(RectF o)
        => !IsEmpty && !o.IsEmpty && MinX <= o.MaxX && MaxX >= o.MinX && MinY <= o.MaxY && MaxY >= o.MinY;

    /// <summary>点在不在这个矩形里（点选/操作条这些地方用）。</summary>
    public bool Contains(float x, float y)
        => !IsEmpty && x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;

    public RectF Inflate(float d) => new()
    {
        MinX = MinX - d, MinY = MinY - d, MaxX = MaxX + d, MaxY = MaxY + d,
    };
}

/// <summary>
/// The set of screen regions whose pixels are stale. Tracking regions instead
/// of a single "something changed" flag is what makes erasing and undoing
/// cheap: only the area an edit actually touched is cleared and re-rasterised.
/// </summary>
internal sealed class DirtyRegion
{
    /// <summary>
    /// 脏矩形数量的上限。超过就压缩，但**不会压成一个**（见 Coalesce）。
    /// 取 32：拖 20 个对象会产生 40 个旧位/新位矩形，压到 32 就够用了。
    /// </summary>
    private const int MaxRects = 32;
    private readonly List<RectF> _rects = new();

    public bool Full { get; private set; }
    public IReadOnlyList<RectF> Rects => _rects;

    public void Add(RectF r)
    {
        if (Full || r.IsEmpty) return;

        // Merge into any overlapping rectangle, then keep merging until stable,
        // so a long erase drag collapses into a handful of boxes instead of
        // growing without bound.
        for (int i = 0; i < _rects.Count; i++)
        {
            if (!_rects[i].Intersects(r)) continue;
            var merged = _rects[i];
            merged.Add(r);
            _rects.RemoveAt(i);
            r = merged;
            i = -1;
        }

        _rects.Add(r);
        if (_rects.Count > MaxRects)
        {
            // 超上限：把**刚加进来的这一个**并进"并起来最小"的那个已有矩形，
            // 而不是跑一遍全局合并。
            //
            // 为什么：Add 可能每帧被调上万次（拖动一万个对象 = 2 万次旧位/新位）。
            // 全局合并是 O(k³)，每帧上万次就是上亿次运算——直接把帧率打死。
            // 上一版就是这么错的：Coalesce 从 O(k) 改成 O(k³) 之后没能塌缩成
            // 一个矩形，于是超限之后的每次 Add 都触发一遍。这里改成 O(k)。
            MergeIntoCheapest(r);
        }
    }

    /// <summary>
    /// 把一个矩形并进"并起来面积最小"的那个已有矩形。O(k)，k ≤ MaxRects。
    /// 合并而不是丢弃：丢掉的区域就永远不会被重画，屏幕上会留下擦不掉的残影。
    /// </summary>
    private void MergeIntoCheapest(RectF r)
    {
        _rects.RemoveAt(_rects.Count - 1);      // 刚加进来的那个，重新分配

        int best = 0;
        float bestArea = float.MaxValue;
        for (int i = 0; i < _rects.Count; i++)
        {
            var u = _rects[i];
            u.Add(r);
            float area = (u.MaxX - u.MinX) * (u.MaxY - u.MinY);
            if (area < bestArea) { bestArea = area; best = i; }
        }
        var merged = _rects[best];
        merged.Add(r);
        _rects[best] = merged;
    }

    public void MarkFull()
    {
        Full = true;
        _rects.Clear();
    }

    public void Reset()
    {
        Full = false;
        _rects.Clear();
    }

}

internal enum StrokeKind
{
    Freehand = 0,
    Line = 1,
    Rectangle = 2,
    Ellipse = 3,
    Arrow = 4,
    /// <summary>图像对象（截图 / 粘贴）。像素挂在 <see cref="Stroke.Image"/> 上。</summary>
    Image = 5,

    /// <summary>
    /// 圆（2026-09-19 加）。
    ///
    /// 和直线**同构**：`Points` = **圆心 ＋ 圆周点**（就 2 个点）。
    /// 于是存档 / 变换 / 剪贴板 / 撤销 / "改几何"那条动作全部白拿——这也是规格里
    /// 选这个存法的理由（见 计划-图形工具.md 9.2）。
    /// 半径 = 这两点的距离；圆心 = 第一个点。
    /// </summary>
    Circle = 6,

    /// <summary>
    /// 三角形（2026-09-19 第二批第②步）。
    ///
    /// `Points` = **三个顶点**，顺序固定为 **上中 / 下左 / 下右**（见 计划-图形工具.md 9.4）：
    /// 画出来是"底边水平、左右对称"的形状，之后拖顶点精调成任意三角形。
    /// 三个点都是**真的顶点**（不是"外框的两个对角点"那种参数），所以紧框、轮廓折线、
    /// 顶点手柄三处直接读它们，不需要再做任何换算。
    /// </summary>
    Triangle = 7,

    /// <summary>
    /// 平行四边形（2026-09-19 第二批第②步）。
    ///
    /// `Points` = **三个顶点**（底左 / 底右 / 顶左），**第四个 = `第2 + 第3 − 第1`**
    /// ——自动推导、**不存**（用户定，见 计划-图形工具.md 9.5）。
    /// 于是"永远不可能是歪的四边形"这件事是**存法本身**保证的，不是拖动时去校正的；
    /// 代价是第四个角没有手柄（它是算出来的，拖它没有意义）。
    /// </summary>
    Parallelogram = 8,

    /// <summary>
    /// 坐标系（2026-09-19 第三批）。
    ///
    /// `Points` = **三个定义元素**：
    ///   · `[0]` **外框的一角**
    ///   · `[1]` **外框的对角**
    ///   · `[2]` **原点 O**
    ///
    /// **为什么外框要占两个点、不能"以原点为中心推"**：推的话拖原点就会把整个框带着走，
    /// 而老师最常用的动作恰恰是"框画完之后把原点挪到左下角，只留第一象限"。
    /// 范围和原点两样东西互相独立，所以各占一个定义元素。
    ///
    /// 画出来：x 轴过 O 水平贯穿外框、y 轴过 O 竖直贯穿外框，正方向端各一个箭头。
    /// **没有刻度**（用户 2026-09-19 定："数轴和坐标系上面的刻度太多了……不需要刻度"）
    /// ——早先那一版有刻度、还多一个"单位长度点"，刻度撤掉之后那个点就没有任何
    /// 可见作用了（拖了看不出变化），于是**一起撤掉**：画都不画的东西不该还占个手柄。
    /// 仍然保留的是那个**可选网格**（默认关，见 <see cref="Stroke.Grid"/>），
    /// 它的间距**现算**（外框短边 ÷ 4，见 <see cref="AxisGridStepLocal"/>），不再存。
    ///
    /// **不给旋转柄**（把坐标系转歪了不是老师要的东西，见 RotateHandleVisible）。
    /// </summary>
    Coordinate = 9,

    /// <summary>
    /// 数轴（2026-09-19 第三批）。
    ///
    /// `Points` = **两个定义元素**：`[0]` 左端、`[1]` 右端，而且**两点 y 恒相等**
    /// （拖端点只改 x，见 <see cref="SetAxisBox"/>）——数轴歪了就不是数轴了。
    ///
    /// 画出来：一条水平线 ＋ 右端一个箭头。**没有刻度**（用户 2026-09-19 定）。
    /// 早先那一版是四个点（左右端 + 零点 + 单位长度点）＋ 等距刻度，刻度撤掉之后
    /// "零点"和"单位长度点"就都没有可见作用了，于是缩回两个点。
    ///
    /// 于是它和"箭头工具"的差别只剩一条，但正是要害的那一条：**永远水平**。
    /// 不等式的解集、区间这些场景里，老师要的就是"一条不会画歪的轴"。
    /// </summary>
    NumberLine = 10,

    /// <summary>
    /// 抛物线（2026-09-20 第四批）。
    ///
    /// `Points` = **两个定义元素**：
    ///   · `[0]` **顶点 V**（"开口那个尖"，也是位置的锚点）；
    ///   · `[1]` **开口控制点 C**（它落在曲线的一个端点上，一次定下"半宽"和"深度"）。
    ///
    /// **朝上 / 朝下 / 朝左 / 朝右**由 <see cref="Stroke.CurveAxis"/> 决定，不是四个种类
    /// （理由见 <see cref="CurveAxis"/> 的注释）。两种开口共用的东西：
    ///   · 定义元素永远只有这两个点，`C` 一律被夹进"它该在的那个象限"（见 SetCurveBox），
    ///     所以几何里可以直接用带符号的差值，不需要到处判方向；
    ///   · 紧框 = "顶点 ↔ 控制点"那个矩形（开口朝上时它正好是曲线的最小外接）。
    /// </summary>
    Parabola = 11,

    /// <summary>
    /// 双曲线（2026-09-20 第四批）。
    ///
    /// `Points` = **两个定义元素**，和椭圆**完全同构**：
    ///   · `[0]` **中心 O**；
    ///   · `[1]` **外角点 E**，`a = |E.x − O.x|`、`b = |E.y − O.y|`（都夹成非负，见 SetCurveBox）。
    ///
    /// 实轴沿 x / 沿 y 由 <see cref="Stroke.CurveAxis"/> 决定：
    ///   · <see cref="CurveAxis.TransverseX"/>：`x²/a² − y²/b² = 1`，两支左右张开，顶点在 `(±a, 0)`；
    ///   · <see cref="CurveAxis.TransverseY"/>：`y²/a² − x²/b² = 1`，两支上下张开，顶点在 `(0, ±a)`。
    ///
    /// **两个朝向里 `a` / `b` 的角色会互换**（一个永远是"实半轴"、另一个是"虚半轴"）：
    ///   · 几何只认"**x 方向的半宽 = a**、**y 方向的半高 = b**"这一套坐标事实，不认虚实；
    ///   · "谁叫实半轴"只在**读数文案**里体现（见 Engine 的 UpdateVertexReadout）——
    ///     几何与命名各归各的，是这里最容易出错的地方（自检里专门钉了这条）。
    ///
    /// 画出来的两支**有截断**：`|t| ≤ asinh 2`，即每支画到 `|y| = 2b`（横向）或
    /// `|x| = 2b`（纵向）为止——双曲线是无限延伸的，不截断就没法存包围盒、也没法估脏区。
    /// **渐近线这一批不画**（要"一条几何两种线型"，属渲染地基，见 计划-图形工具.md 11.4）。
    /// </summary>
    Hyperbola = 12,

    /// <summary>
    /// 正弦 / 余弦的**一个周期**（2026-09-20 第四批，两个种类共用一套画法）。
    ///
    /// `Points` = **三个定义元素**：
    ///   · `[0]` **起点 P0**（余弦是峰顶、正弦是零点——也就是老师画的那条竖线所在处）；
    ///   · `[1]` **周期末端 P1**（一个周期之后回到同一条水平线上，所以 `P1.y == P0.y`）；
    ///   · `[2]` **极值点 P2**：正弦取**峰**、余弦取**谷**。
    ///
    /// 三个点各管一个量，所以三个手柄的语义是单值的：
    ///   · 拖 P0 = 整条平移；拖 P1 = **只改周期**；拖 P2 = **只改振幅**。
    ///
    /// 为什么不像椭圆那样"中心 ＋ 外角点"（2026-09-20 用户改的口径）：
    /// 老师是**从 y 轴起笔**画这条曲线的，中心法会让曲线先往左伸出一截、
    /// 起笔的位置也不是曲线的起点，画出来"不是他按下的那个样子"。
    /// </summary>
    Sine = 13,

    /// <summary>余弦：同 <see cref="Sine"/>，只是起点在峰顶（`f(0) = 1`，见那里的注释）。</summary>
    Cosine = 14,

    /// <summary>
    /// **圆柱**（2026-09-20 第五批）：两个控制点 = **外接矩形的两个角**（拖到哪就是哪）。
    ///
    /// 和椭圆一样是"外框定形"的一族，但它的几何是**三个图元**：
    ///   ① 顶面椭圆（整圈，实线）；② 底面椭圆的下半圈（实线）；③ 两条母线（实线）。
    /// 底面被挡住的上半圈走**虚线**——那就是辅助几何槽（`Geometry2`）的第二个用户
    ///（第一个是双曲线的渐近线）：一个对象两种线，见 计划-图形工具.md §11.4。
    /// </summary>
    Cylinder = 15,

    /// <summary>圆锥：同 <see cref="Cylinder"/> 的一族（外接矩形定形），只是没有顶面、顶点在上边中点。</summary>
    Cone = 16,

    /// <summary>
    /// **长方体**（2026-09-20 第五批）：三个控制点 = 正面矩形两角 ＋ 背面右下角
    ///（见 <see cref="SetCuboidDepth"/>——存这个角而不是"指针原样"，是为了让
    /// **控制点外接正好就是画出来的范围**，包围盒不用另算一份）。
    ///
    /// 两笔：正面矩形 → 深度。背面被挡住的三条棱是虚线（辅助几何槽）。
    /// ⚠ 面板入口 2026-09-20 第十二批撤掉了（画法与存档都留着，见 `Tool.Cuboid`）。
    /// </summary>
    Cuboid = 17,

    /// <summary>
    /// **字形填充对象**（2026-11-06）。
    ///
    /// `Points` = 若干条闭合轮廓（**首点 `P = -1` 作分段标记**，其余点 `P = 1`），
    /// 渲染时走 even-odd 填充，内孔自动空出来。
    /// 刻意**不加新字段、不升存档版本号**：老客户端仍能打开文件（只是不画这个对象）。
    /// </summary>
    Glyph = 32,

    /// <summary>四面体：四个控制点 = 底面三角形三点 ＋ 顶点；六条棱全实线（照 InkClass）。
    /// ⚠ 面板入口 2026-09-20 第十二批撤掉了（想要它就画一个**三棱锥**）。</summary>
    Tetrahedron = 18,

    /// <summary>
    /// **棱柱**（2026-09-20）：三个控制点 = 底面外接框两角 ＋ **顶面中心**
    ///（侧棱向量 = 顶心 − 底心）。3~6 边形由 <see cref="Stroke.PrismSides"/> 这一档决定。
    /// 被挡住的底边与侧棱走辅助几何槽（细虚线，判据见 `Stroke.PrismFamilyEdges`）。
    /// </summary>
    Prism = 19,

    /// <summary>
    /// **棱锥**：控制点和 <see cref="Prism"/> **一模一样**（底面外接框两角 ＋ 顶点），
    /// 唯一的差别是"顶上那 n 个点**全都落在顶点上**"——顶面退化成一个点，于是没有顶面那一圈。
    /// 被挡住的棱走辅助几何槽（判据和棱柱共用，见 `Stroke.PrismFamilyEdges`）。
    /// </summary>
    Pyramid = 20,

    /// <summary>
    /// **棱台**：控制点也和 <see cref="Prism"/> 一样（底面外接框两角 ＋ 上底中心），
    /// 差别是顶面**从顶点按固定比例缩回来**（不是平移过去，所以侧棱会"收"）。
    /// 上下两面都是 n 边形，所以底面一圈、顶面一圈、n 条侧棱都在。
    /// </summary>
    Frustum = 21,

    /// <summary>
    /// **圆台**（2026-09-20 第十三批，用户："再加一个圆台"）：圆锥**截掉上面一截**剩下的部分——
    /// 上下两个面都是圆、下面的比上面大。
    ///
    /// 和 <see cref="Cylinder"/> / <see cref="Cone"/> 同一族（都是一次拖出**外接矩形**、
    /// 一笔画完），所以它**没有多笔**、也没进 `Engine.PlanOf` 那张表。
    /// 上下底各是一个椭圆，画法与实虚也**和圆柱 / 圆锥共用一份**（见 <see cref="SolidPieces"/>）：
    /// 上底整圈实线 ＋ 下底下半圈实线 ＋ 两条母线（收进去），**被挡住的是下底的上半圈**（虚线）——
    /// 这些和圆柱完全一样，唯一的差别是"上底小一圈"。
    ///
    /// ⚠ 值**只能追加在末尾**：`Kind` 是要写进存档的（见 InkSerializer），
    /// 插在中间会把老文件里所有后面的种类改成别的意思。
    /// </summary>
    ConeFrustum = 22,

    /// <summary>
    /// **球**（2026-09-20 第十四批，用户："再加加入球"）：和圆柱 / 圆锥 / 圆台同一族——
    /// **拖一个外接矩形、一笔画完**。
    ///
    /// 三件事和别的立体**不一样**，都是"球"这个东西本身的约束：
    ///   · 投影永远是**圆**（不像别的立体分 rx / ry）→ 取矩形里能内切的**正圆**
    ///     （半径 = min(半宽, 半高)，见 <see cref="SphereLocal"/>）：拖成方的就是标准球，
    ///     拖长了也不会画出一个"扁球"；
    ///   · 只画轮廓会**和「圆」一模一样**，所以必须把**赤道**那个椭圆画出来
    ///     （见 <see cref="SphereEquatorLocal"/>），它才是"这是个球"的唯一线索；
    ///   · 赤道的**近侧（下半圈）是实线、远侧（上半圈）是虚线**——近的那半圈露在球面上、
    ///     远的那半圈被球自己挡住。和圆柱底圈那条判据**同一个口径**（"屏幕上方 = 远处"）。
    ///
    /// 值同样只能追加在末尾。
    /// </summary>
    Sphere = 23,

    /// <summary>
    /// **正切 y = tan x**（2026-09-20 第十五批，用户："可以画正切"）：画**一支**。
    ///
    /// 一支的定义域是 `(−π/2, π/2)`、两端冲到无穷，所以画法单独定了一套
    ///（见 <see cref="SetTangentBox"/>）：**按下 = 原点**（这一支的中心，
    /// 也就是图象与 x 轴相交的那个点），**拖出 = 以原点为中心的框**：
    ///   · **横向 = 半支长** → 两条**渐近线**就落在框的左右边上；
    ///   · **纵向 = 可视半高** → 曲线冲到框的上下边就**截断**（课本就这么画）。
    ///
    /// ⚠ 和正弦 / 余弦**不一样的地方**：正切的横竖**共用一个单位**
    ///（π/2 个单位 = 半支长，见 <see cref="TangentUnitLocal"/>），所以它**不会被拖变形**——
    /// "纵向拖多高"只是决定"看得见多少"（显示范围是可以挑的），
    /// 而正弦 / 余弦的"周期 : 振幅"是数学事实，才需要一个固定比例。
    ///
    /// 值同样只能追加在末尾。
    /// </summary>
    Tangent = 24,

    /// <summary>
    /// **波浪线**（2026-09-20 第十六批，用户："还有一个另外的很多周期的波浪的弦函数线"）：
    /// 就是**多周期的正弦波**——和 <see cref="Sine"/> 是同一条曲线，差别只在**这一拖管什么**：
    ///   · 正弦：框宽 = **一个周期**（拖多宽就是一个周期，用来讲"一个周期的图象"）；
    ///   · 波浪线：框宽 = **要画多长**（拖多长画多长，可以好几个周期），
    ///     周期由**振幅**定（`WavePeriodPerAmplitude`，见 <see cref="Stroke.WavePeriodLocal"/>）。
    ///
    /// **为什么要分成两种**（用户 2026-09-20 定的）：课堂上这两件事是分开讲的——
    /// "正弦函数的图象（一个周期）"和"周期性的波浪线（很多个周期）"，
    /// 各占面板一格比"一格两种含义、靠拖多长暗中决定"更好懂（也更好选）。
    ///
    /// 值同样只能追加在末尾。
    /// </summary>
    Wave = 25,

    /// <summary>
    /// **椭圆（带焦点）**（2026-09-22，见 <see cref="Tool.ConicEllipse"/>）。
    ///
    /// `Points` = **两个定义元素**，和 <see cref="Ellipse"/> **完全一样**：
    ///   · `[0]` **中心 O**；`[1]` **外角点 E**，`a = |E.x − O.x|`、`b = |E.y − O.y|`。
    ///
    /// 多出来的两件事都**不是"点"**，所以没有占 `Points`（占的话，紧框 / 存档 /
    /// 变换那一套全得为它多写一份"这条点不算定义元素"的规矩）：
    ///   · <see cref="Stroke.FocusTriangle"/> = 画不画焦点三角形（对象自己的档，进存档）；
    ///   · <see cref="Stroke.FocusPointU"/> = 焦点三角形第三个顶点 P **在椭圆上的参数角**
    ///     （P 由它现算，见 <see cref="Stroke.ConicEllipsePointLocal"/>）——
    ///     存角不存点，于是"拖半轴把它拉扁"之后 P **自动还在椭圆上**（不必再校正一次）。
    ///
    /// 两个焦点由长短轴现算（`c = √(a² − b²)`，见 <see cref="Stroke.ConicEllipseFociLocal"/>），
    /// 不存：它们是椭圆的**函数**，存下来就会跟半轴对不上（老毛病："同一个量存两份"）。
    ///
    /// 值同样只能追加在末尾。
    /// </summary>
    ConicEllipse = 26,

    /// <summary>
    /// **AI 题卡**（2026-10-30）：结构化卡片对象，不是一张截图。
    ///
    /// `Points` 只存卡片左上角（第二个点是"左上角 + 宽高"，给包围盒/命中用）；
    /// 内容、颜色、折叠状态都在 <see cref="Stroke.TextBox"/> 里。渲染由
    /// `Overlay.DrawTextBox` 用 DirectWrite 逐行画，所以变宽、折叠、改字号都不需要
    /// 重新截图；后面换公式渲染器也只换卡片里的片段，不动对象本身。
    ///
    /// 值只能追加在末尾（见 <see cref="InkSerializer"/> 的版本说明）。
    /// </summary>
    TextBox = 27,

    /// <summary>五角星：Points = 10 个外/内顶点；几何直接连成闭合星形。</summary>
    Star = 28,
    /// <summary>梯形：Points = 左下/右下/右上/左上；上下底保持水平。</summary>
    Trapezoid = 29,
    /// <summary>扇形：Points = 圆心/起始半径端点/圆弧端点；半径与张角由三点现算。</summary>
    Sector = 30,
    /// <summary>
    /// **空间直角坐标系**（2026-11-03）：`Points` = 原点 O / +x 端 / +y 端 / +z 端。
    /// 只画正半轴；y 的方向跟随立体图的斜二测（<see cref="ShapeSpec.PrismDepthSkew"/>），
    /// 不带网格、不写字母。
    /// </summary>
    SpaceCoordinate = 31,

    /// <summary>
    /// **交互矢量图**（2026-11-09，AI 作图 v2）：
    /// `Points[0]` = 图卡左上角，`Points[1]` = 右下角（局部坐标 1100×760）；
    /// 表达式 / 参数 / 圆锥参数存在 <see cref="Stroke.Figure"/>，渲染走 D2D。
    /// 和 Image 一样可选中/移动/缩放/擦除/撤销/存档；区别是缩放不糊、参数可改。
    /// 值只能追加在末尾。
    /// </summary>
    Figure = 33,

    /// <summary>
    /// **正五边形**（2026-12-12）：`Points` = **中心 ＋ 第一个顶点**（和圆同构）。
    /// 半径 = 两点距离；朝向 = 第一个顶点的角度。边数由 Kind 固定（5）。
    /// 存两个点而不是 n 个顶点：拖顶点手柄时只需要改第二个点，
    /// 正形由"中心 + 半径 + n 均分"这一份算式保证。
    /// </summary>
    RegularPentagon = 34,

    /// <summary>**正六边形**（2026-12-12）：同 <see cref="RegularPentagon"/>，边数 6。</summary>
    RegularHexagon = 35,

    /// <summary>**正八边形**（2026-12-12）：同 <see cref="RegularPentagon"/>，边数 8。</summary>
    RegularOctagon = 36,

    /// <summary>
    /// **反比例函数 y = k/x**（初等函数第一批）：`Points[0]` = 原点 O，`Points[1]` = 外角点；
    /// 局部框 `[-halfX, halfX] × [-halfY, halfY]` 内严格裁剪，左右两支独立采样。
    /// `FuncParam` = k（NaN → 2），`FuncPointU` = 动点参数，`FuncShowAreaRect` = 面积矩形。
    /// 值只能追加在末尾。
    /// </summary>
    Reciprocal = 37,

    /// <summary>**指数函数 y = a^x**（初等函数第一批）：同上；`FuncShowInverse` 画 y=x 与对数镜像。</summary>
    Exponential = 38,

    /// <summary>**对数函数 y = log_a x**（初等函数第一批）：同上；`FuncShowInverse` 画 y=x 与指数镜像。</summary>
    Logarithmic = 39,

    /// <summary>**幂函数 y = x^α**（初等函数第一批）：同上；连续 α 与经典 8 档。</summary>
    PowerFunc = 40,

    /// <summary>**一次函数 y = kx + b**（初等函数第二批）：`FuncParam` = k、`FuncParamB` = b。</summary>
    Linear = 41,

    /// <summary>**二次函数 y = a(x − h)² + k**（初等函数第二批）：`FuncParam` = a、`FuncParamB` = h、`FuncParamC` = k。</summary>
    Quadratic = 42,

    /// <summary>**对勾函数 y = ax + b/x**（初等函数第二批）：`FuncParam` = a、`FuncParamB` = b。</summary>
    CheckFunc = 43,

    /// <summary>
    /// **三次函数 y = a(x − h)³ + p(x − h) + k**（初等函数第三批 / 高中导数）：
    /// `FuncParam` = a（默认 1）、`FuncParamB` = h（0）、`FuncParamC` = k（0）、`FuncParamD` = p（默认 −3）。
    /// 值只能追加在末尾。
    /// </summary>
    CubicFunc = 44,

    /// <summary>
    /// **单位圆（三角函数线）**（2026-12-26 P2 阶段 2）：
    /// `Points[0]` = 圆心 O、`Points[1]` = 圆周点（半径）；`FuncParam` = 终边角 α（弧度，NaN = π/4）。
    /// 辅助开关复用既有持久位：ShowAsymptotes = 三角函数线（默认开）、ParabolaShowDefinition = 弧度模式、
    /// FuncShowFormula = 特殊角刻点、FuncShowInverse = 象限符号、FocusTriangle = 点 P 坐标；
    /// FuncShowAreaRect = 单位圆 schema 标记。值只能追加在末尾。
    /// </summary>
    UnitCircle = 45,

    /// <summary>
    /// **正态分布曲线 N(μ, σ²)**（2026-12-26 P2 阶段 2，接入初等函数体系）：
    /// `FuncParam` = σ（标准差，默认 1，范围 [0.4, 3]）、`FuncParamB` = μ（均值，默认 0，范围 [-8, 8]）；
    /// 纵轴视觉放大 `ElemFuncNormal.VisualYScale` 只用于绘制，数学读数 / 导数 / 概率按标准密度计算。
    /// FocusTriangle 复用为 3σ 区间开关、FuncShowAreaRect 复用为对称轴开关、FuncShowInterval 复用为区间概率。
    /// 值只能追加在末尾。
    /// </summary>
    NormalDist = 46,

    /// <summary>
    /// **自定义函数 y = f(x)**（2026-12-26 收官增强 2 · 高三导数）：
    /// `Points[0]` = 原点 O、`Points[1]` = 四向视野外角；表达式存
    /// <see cref="Stroke.CustomFuncExpr"/>（默认 `"x*exp(x)"`，v48 仅本 Kind 追加表达式字符串）。
    /// 切线 / 区间最值 / 解析式 / 网格复用既有初等函数持久位。值只能追加在末尾。
    /// </summary>
    CustomFunc = 47,
}

/// <summary>
/// **曲线的朝向**（2026-09-20 第四批：抛物线的四种开口 / 双曲线的两个方向）。
///
/// 为什么是一个**属性**，不是四个 `Kind`、也不是四个工具：
///   · 同一族的四种开口共用全部东西——定义元素、手柄、命中、存档、几何构建，
///     差别只有"谁是自变量"这一件事，而这正好是属性的形状；
///   · 它**必须跟着对象走**（进存档）：存到文件、复制粘贴、发给别人之后朝向都不该变
///     （和 <see cref="StrokeDash"/>、<see cref="Stroke.Grid"/> 是同一条理由：
///     对象要自包含，全局开关换个机器就全变样了）；
///   · 四个 `Kind` 的话，加一种开口就要重走一遍"存档升版 ＋ 手柄名单 ＋ 图标"，
///     而它们其实是同一件事的四档。
///
/// 取值就是存档里的字节（见 InkSerializer v11）。读端**只认下面这几个值**，
/// 读到别的值一律退到 `OpenUp`——一个坏字节不该让整条曲线画成说不清的东西。
/// </summary>
public enum CurveAxis
{
    /// <summary>抛物线：**开口向上**（`y = ax²`，a &gt; 0 那一支，屏幕上是个"∪"）。默认值。</summary>
    OpenUp = 0,
    /// <summary>抛物线：**开口向下**（"∩"）。</summary>
    OpenDown = 1,
    /// <summary>抛物线：**开口向右**（课本里的 `y² = 2px`，p &gt; 0 就是它）。</summary>
    OpenRight = 2,
    /// <summary>抛物线：**开口向左**（`y² = −2px`）。</summary>
    OpenLeft = 3,

    /// <summary>双曲线：**实轴沿 x**（`x²/a² − y²/b² = 1`），两支左右张开。默认值。</summary>
    TransverseX = 4,
    /// <summary>双曲线：**实轴沿 y**（`y²/a² − x²/b² = 1`），两支上下张开。</summary>
    TransverseY = 5,
}

/// <summary>
/// 线型（2026-09-19 加，用户定：**做成属性，不做成工具**）。
///
/// **为什么不做成工具**（不像 InkClass 那样"虚线直线""虚线圆"各占一个图标）：
/// InkClass 里一切都是笔迹、**画完就改不了**，线型必须在落笔前选好，所以只能一种线型一个图标；
/// 我们的图形是**对象**，线型事后能改，一个工具就够——上带仍然 7 段，不多占格子。
///
/// **范围**：一开始只是"图形"（直线/箭头/矩形/圆/椭圆/三角形/平行四边形/坐标系），
/// 2026-09-19 之后**自由笔迹也有**：用户要求"笔的色带条上要有虚实线切换"，
/// 并且报"选中一条笔迹再点虚线毫无反应"（那正是引擎里 `Freehand` 被跳过造成的）。
/// 于是"画之前选"（色带条上的按钮 → <c>Engine.PenDash</c>）和"画之后改"
/// （操作条面板 → <c>SetSelectionDash</c>）两条路对笔迹都通了。
///
/// 取值就是存档里的字节（见 InkSerializer v8），**不要改已有的 0/1/2 编号**。
/// </summary>
public enum StrokeDash
{
    /// <summary>实线。也是 ≤ v7 老存档的取值（老文件读进来一律实线）。</summary>
    Solid = 0,
    /// <summary>虚线（辅助线、渐近线、延长线最常用）。</summary>
    Dashed = 1,
    /// <summary>点线（比虚线更轻，画"参考用"的线）。</summary>
    Dotted = 2,
}

/// <summary>
/// **压力 → 笔宽** 的映射（2026-09-20 加）。**全引擎唯一一份**：
/// 渲染（逐点半径）、湿墨轨迹（逐点半径）、紧框 / 命中 / 橡皮（按最粗处）都问它。
///
/// 口径**对齐 WPF / Windows Ink**，而且是**从实测图上反推**出来的——
/// 用户在同一个程序的同一支笔下画了三条线（鼠标 / 轻轻描 / 重重压），我们逐像素量的：
///
/// ```
/// 宽度 = 档位宽度 × clamp(Max × 压力, Min, Max)      // 默认 Max = 2.0、Min = 0.10、线性
/// ```
///
/// | 线 | 实测宽度 | 相对鼠标 | 反推压力 |
/// |---|---|---|---|
/// | 鼠标（无压感） | 18.0 px | 1.00× | **0.50** |
/// | 笔·轻轻描 | 6.0 px | **0.33×** | ≈ 0.17 |
/// | 笔·重重压 | 31.0 px | **1.72×** | ≈ 0.86 |
/// | （满压外推） | ≈36 px | **≈2.00×** | 1.00 |
///
/// 三条推理依据：
///   ① **鼠标那条落在压力 0.5 处**：WPF 官方文档对 `StylusPoint.PressureFactor` 写得很死
///      ——"**The default value is 0.5**"，无压感设备（鼠标）就用这个中值。
///      所以"鼠标画的那条线"是**一半压力**的参照物，**不是满压**；
///   ② 于是 **满压 ≈ 2 × 鼠标宽度**：重压那条实测就是鼠标的 1.72 倍（对应压力 0.86），
///      反推 p = 1 时是 2.0 倍——**上限必须大于 1**，否则"重压比鼠标粗"这件事根本画不出来；
///   ③ **没有 50% 地板**：上一张图里重写的两笔从 30 px 一路**收成尖**，
///      0.5 的地板（= 半个标称宽）会把它截在 18 px 上，收不出尖。
///
/// **被排除的口径**：一开始抄的是老的 Tablet PC（`Microsoft.Ink`）文档那句
/// "最大压力 = 150%、最小 = 50%"。那是**另一套栈**：上限 1.5 倍 < 实测的 1.72 倍，
/// 而且 p = 0.5 处是"最粗"的，解释不了"鼠标那条比重压细"。
/// 抄文档没错——**错在抄错了是哪一套栈**：`System.Windows.Ink`（WPF）
/// 不是 `Microsoft.Ink`（Tablet PC / `InkCollector` 那一套）。
///
/// 三个可调项（都从命令行来，见 Engine 的 `--pressrange` / `--nopressure`）：
///   · <see cref="Min"/> / <see cref="Max"/>：动态范围（两个都取 1 = 压感不改变粗细）；
///   · <see cref="Gamma"/>：曲线（1 = 线性；&gt;1 把轻压区间压扁 = 更"压得住"）。
///
/// 处理顺序照调研的结论：**阈值 → 曲线 → 平滑**。平滑不在这一层做——它是"按点序列"的事，
/// 放在渲染取点那一步（<c>Overlay.DrawPressureInk</c>），这样**存档里留的是原始压力**，
/// 重开之后再画也是同一个样子。
/// </summary>
internal static class PressureWidth
{
    /// <summary>
    /// **地板**（档位的这个倍数起，不再往下细）。这一条是**我们加的**、不是学谁：真到 0 压力时
    /// D2D 会渲成一片几乎透明的灰（等于画不出墨）。
    ///
    /// ⚠ **2026-10-08 从 0.10 抬到 0.22**（用户真机样本：轻点=压力爬到 0.33、起写=掉回 0.03）：
    /// 0.10 倍在真笔轻写段已经是"发丝线"，观感是"点一个圆 → 一开写圆消失、变尖尖的笔锋"，
    /// 甚至看起来断成两截；抬到 0.22 后轻写段仍远细于半压（1.0 倍），但不再"消失"。
    /// **不影响标定**：轻描 0.17 → 0.34 倍、半压 1.0 倍、重压 1.72 倍、满压 2.0 倍都不变。
    /// </summary>
    public static float Min = 0.22f;
    /// <summary>
    /// **满压时的宽度倍数 = 2.0**：从那张三线图反推出来的（重压实测 1.72 倍 ↔ 压力 0.86）。
    ///
    /// 于是 **p = 0.5 时正好 = 1.0 倍 = 档位宽度**（也就是"无压感那支笔"的粗细）——
    /// 这也是**档位语义没变**的原因：档位仍然是"正常用力写出来的那条线有多粗"。
    /// </summary>
    public static float Max = 2.0f;
    /// <summary>压力曲线指数（1 = 线性，和 WPF 一致；&gt;1 把轻压区间压扁）。</summary>
    public static float Gamma = 1f;
    /// <summary>压感要不要参与渲染（`--nopressure` 关掉，用来做"有/无"对照）。</summary>
    public static bool Enabled = true;

    /// <summary>
    /// 压力（0..1）→ 宽度倍数：**正比于压力**（WPF 的口径）= `Max × p`，再夹到 [Min, Max]。
    ///
    /// 两个特征点：**p = 0.5（无压感设备的默认值）→ 1.0 倍 = 档位宽度**；
    /// **p = 1 → 2 倍**（"比鼠标那条粗一倍"，就是用户在 WPF 里看到的观感）。
    /// </summary>
    public static float Factor(float p)
    {
        float t = Math.Clamp(p, 0f, 1f);
        if (Gamma != 1f) t = MathF.Pow(t, Gamma);
        return Math.Clamp(Max * t, Min, Max);
    }

    /// <summary>某一点的**半宽**（画布 / 局部像素，和标称宽度同一个尺度）。</summary>
    public static float HalfWidth(float nominalWidth, float p)
        => nominalWidth * 0.5f * Factor(p);
}

internal struct InkPoint
{
    public float X, Y;      // virtual-desktop pixels
    public float P;         // pressure 0..1
    public double T;        // ms timestamp
}

