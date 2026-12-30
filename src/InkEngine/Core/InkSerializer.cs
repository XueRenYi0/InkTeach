// [职责] .inkb 序列化：笔画/图像/块格式。
// [测试] --savetest / --unittest Serializer

using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>画布块的种类。见计划文档第十二节：冻结截图 / 白板 / 翻页是同一个东西。</summary>
internal enum BlockKind : byte
{
    /// <summary>空白（白板或黑板，底色由文档决定）。</summary>
    Blank = 0,
    /// <summary>冻结的屏幕截图。</summary>
    Screenshot = 1,
}

/// <summary>一块画布。现在是"一页"，将来是纵向序列里的一块。</summary>
internal struct CanvasBlock
{
    public BlockKind Kind;
    /// <summary>这块画布在画布坐标里的范围（纵向排列，所以主要是 Y 在变）。</summary>
    public RectF Area;
    /// <summary>底图引用（文件名或内容哈希）。空白块为空串。</summary>
    public string Source;

    public static CanvasBlock Default => new()
    {
        Kind = BlockKind.Blank,
        Area = new RectF { MinX = 0, MinY = 0, MaxX = 0, MaxY = 0 },
        Source = "",
    };
}

/// <summary>
/// 文档的序列化。**同一份字节既是保存文件，也是剪贴板的私有格式**——
/// 于是"保存"和"复制粘贴"共用一套代码，粘回批注里还是可编辑的对象而不是一张图片。
///
/// 为什么是自定义二进制而不是 JSON：
///   ① 体积和速度。一堂课五百笔约 400 KB，JSON 要两三兆而且慢；
///   ② 不引依赖。System.Text.Json 的反射序列化路径在 NativeAOT 下是雷
///      （见计划文档第二十六节），要用它就得再来一套 source generator；
///   ③ 这个格式将来要直接塞进剪贴板，字节数组最省事。
///
/// **存的就是原始采样点**：笔迹长什么样完全由采样点 + 笔宽决定
/// （引擎只有一条画法：中心线 + D2D 原生描边），
/// 所以文件里不需要、也不该存任何"渲染结果"。
/// </summary>
internal static class InkSerializer
{
    /// <summary>文件头魔数。文件坏了 / 拿错文件时能立刻认出来，不用等解析到一半。</summary>
    private static readonly byte[] Magic = { (byte)'I', (byte)'N', (byte)'K', (byte)'B' };

    /// <summary>
    /// 格式版本。**读的时候必须按它分支**：以后加字段就升版本，老文件永远能读。
    /// 否则用户存了一学期的批注会因为一次升级全部打不开。
    /// </summary>
    /// <summary>
    /// 格式版本。读的时候按版本分支，老文件永远能读。
    ///   · v1：最初的样子；
    ///   · v2：对象可以带**图像像素**（截图 / 粘贴的图）；
    ///   · v3：去掉了每条笔画的"笔锋预设"字节（手写美化整层已删除，
    ///         但读 v1/v2 时仍要把那个字节消费掉，否则后面的字段会错位）。
    ///   · v4：每条笔画多一段**擦除区间表**（像素橡皮擦掉了哪几段，见 Stroke.Erased）。
    ///         这是"一条笔迹上记区间"而不是把笔迹拆成几个对象的关键——
    ///         存下来之后，一块被擦掉中间一段的板书重开还是**一条**笔迹。
    ///   · v5：每条笔画多一个**锁定标记**（见 Stroke.Locked）。老文件（≤ v4）读进来
    ///         一律"不锁"，所以版本闸只往上抬、不需要迁移代码。
    ///   · v6：新增**圆**这个图形种类（`StrokeKind.Circle`，2026-09-19）。
    ///         它和直线同构（`Points` = 圆心 + 圆周点），**格式本身没变**——
    ///         `Kind` 一直是一个字节，多一个取值不需要加字段。
    ///         升版本是因为：含圆的文件在 v5 的老程序里会画不出来（它不认识 6），
    ///         抬一版让老程序直接说"请升级程序"，比让它画出个四不像好。
    ///   · v7：新增**三角形 / 平行四边形**（2026-09-19 第二批第②步）。
    ///         同样**格式本身没变**：三角形是三个顶点、平行四边形是三个顶点
    ///         （第四个现推），都只是 `Points` 里多一个点和一个新的 `Kind` 取值。
    ///         升版本的理由和 v6 一模一样：老程序不认识 7 / 8，会画出个残缺的形状。
    ///         **读老文件不受影响**（≤ v6 的文件里不会出现这两个 Kind）。
    ///   · v8：每条笔画多一个**线型**字节（实线 / 虚线 / 点线，见 StrokeDash）。
    ///         这是 v5 之后**第一次真的往每条笔画后面追加字段**——所以读的时候
    ///         必须卡在 `version >= 8` 上，否则读 v7 的文件会去读下一个字节（越界/错位）。
    ///         老文件（≤ v7）读进来一律"实线"，正是它们本来的样子，不需要迁移代码。
    ///   · v9：新增**坐标系 / 数轴**两个种类，每条笔画再多一个**"坐标系网格"字节**
    ///         （见 Stroke.Grid；别的种类恒 0）。网格为什么跟着对象走、
    ///         而不是做成一个全局开关，见 Stroke.Grid 的注释——一句话：对象要自包含，
    ///         存到文件 / 复制粘贴 / 发给别人之后，样子都不该变。
    ///         同样是**只在 `version >= 9` 时读那一位**，老文件的闸门错一档就整体错位。
    ///   · v10：每条笔画多一个**"这一笔有真实压感"标记**（见 Stroke.HasPressure，2026-09-20）。
    ///         存它是因为渲染要按它分流：有压感 + 实线走 D2D 原生变宽墨迹，没有就走等宽描边。
    ///         不存的话会出现最难解释的一种 bug——**当场看着是好的，存盘重开就变等宽了**
    ///         （压力值本来就逐点存着，所以只差这一位"设备报没报压力"）。
    ///         老文件（≤ v9）读进来一律 false = 等宽，正是它们本来的样子。
    ///   · v11：新增**四种曲线**（抛物线 / 双曲线 / 正弦 / 余弦，`StrokeKind` 11~14），
    ///         并且每条笔画多一个**"曲线朝向"字节**（见 <see cref="Stroke.CurveAxis"/>；
    ///         别的种类恒 0）。
    ///         加字段的理由和 v8 / v9 一样：只在 `version >= 11` 时读那一位，
    ///         老文件少读一位就会整体错位。
    ///         升版本本身的理由和 v6 / v7 一样：老程序不认识 11~14 这几个 `Kind`，
    ///         会画出个残缺的形状（抛物线画成一条线），直接说"请升级"比装作看得懂好。
    ///         **读老文件不受影响**（≤ v10 的文件里不会出现这几个 Kind，也没有那一位）。
    ///   · v12：双曲线多一个**"画不画渐近线"字节**（<see cref="Stroke.ShowAsymptotes"/>，
    ///         默认画：课本上双曲线就是要配两条虚线渐近线）。
    ///         加字段的理由同 v11；升版本的理由同 v6 / v7——v11 的程序读到 v12 的
    ///         文件不会报错，但它会把渐近线那一位当成下一条笔画的起点，
    ///         **整个文件从第一条之后全错位**，所以必须说"请升级"。
    ///   · v13：抛物线的**第二个点换了含义**（用户 2026-09-20 的口径："先设定开口，
    ///         再用两点画出来"）：老文件里它是"**张口点**"（落在对称轴上）、
    ///         新写法里它是"**曲线经过的一个点**"（`p` 由它反解）。
    ///         **这一版没往笔画后面加任何字节**，格式长度和 v12 一样——
    ///         但**必须升版本号**：v12 的程序读到 v13 的文件不会报错，
    ///         却会把新含义的点当成"张口点"，画出一条**又短又瘪**的抛物线，
    ///         而且看不出哪里错了（比"报错"难查得多）。
    ///         读老文件时见下面的迁移（`version &lt;= 12` 的抛物线要把那个点换掉）。
    ///   · v14：双曲线**把一个点拆成两个**（用户 2026-09-20 深夜："渐近线画好以后大小完全
    ///         不动，长度也不动……我画图的时候感觉很不适应"）：老写法里"渐近线框"和
    ///         "曲线半轴"是同一件事（渐近线画到 `±2a、±2b`），所以第二个点一变、
    ///         渐近线就跟着变；新写法把它拆成**渐近线框（第二个点，锁定后不动）**
    ///         ＋ **曲线经过的点（第三个点）**。
    ///         同样**没加字节**（`Points` 本来是变长的，多用一格而已），
    ///         同样必须升版本——老程序会把第三个点当成"多出来的怪点"。
    ///         读老文件时见下面的迁移（补第三个点）。
    ///   · v15：新增两种**立体图形**（圆柱 / 圆锥，用户 2026-09-20："
    ///         他那边的立体图形也可以搬过来了"）。`Kind` 是多出来的两个取值
    ///         （15 / 16），**没加字段、也没改任何已有字节**。
    ///         升版本的理由同前面几条：老程序读到这两个值会当成"不认识的种类"
    ///         掉进自由笔迹那条兜底（画出来是一坨线），不如直接让它说"请升级"。
    ///         读老文件**不需要迁移**（老文件里本来就没有这两种）。
    ///   · v16：同上，再加两种**立体图形**（长方体 / 四面体，取值 17 / 18）。
    ///         同样没加字节、同样不用迁移。
    ///   · v17：新增**棱柱**（取值 19），并且每条笔画多一个
    ///         **"底面几边形"字节**（见 <see cref="Stroke.PrismSides"/>；别的种类恒 4）。
    ///         加字段的理由同 v8 / v9 / v11：**必须卡在 `version >= 17` 上读那一位**，
    ///         否则读 v16 的文件会去读下一个字节（整体错位）。
    ///         升版本的理由同 v6 / v7 / v15：老程序不认识 19 这个 `Kind`。
    ///         读老文件**不需要迁移**（≤ v16 的文件里既没有棱柱、也没有那一位）。
    ///   · v18：新增**棱锥 / 棱台**（取值 20 / 21）。`Kind` 多两个取值，
    ///         **没加任何字节**——它们和棱柱是同一族，共用 v17 就已经有的那个
    ///         "底面几边形"字节（写端本来就是无条件写的，所以这里一行都不用改）。
    ///         升版本的理由同前面几条：老程序读到 20 / 21 会当成"不认识的种类"
    ///         掉进自由笔迹那条兜底（画出来是一坨线），不如直接让它说"请升级"。
    ///         读老文件**不需要迁移**（老文件里本来就没有这两种）。
    ///   · v19：新增**圆台**（取值 22）。同样**没加任何字节**（它是一笔画完的旋转体，
    ///         和圆柱 / 圆锥一样只有两个控制点），升版本的理由也同上。
    ///         读老文件同样**不需要迁移**。
    ///   · v20：新增**球**（取值 23）。同样没加字节、同样不用迁移
    ///         （和圆台一样是一笔画完的旋转体）。
    ///   · v21：新增**正切**（取值 24）。同样没加字节、同样不用迁移
    ///         （它和正弦 / 余弦一样是两个控制点：起手点 ＋ 拖出去那个角点）。
    ///   · v22：新增**波浪线**（取值 25）。同样没加字节、同样不用迁移
    ///         （它和正弦同一套"起点 ＋ 终点"）。
    ///   · v23：新增**椭圆（带焦点）**（取值 26），并且每条笔画多**两个字段**：
    ///         一个字节的"画不画焦点三角形"（<see cref="Stroke.FocusTriangle"/>）
    ///         ＋ 4 字节的"焦点三角形顶点 P 的参数角"（<see cref="Stroke.FocusPointU"/>）。
    ///         加字段的理由同 v8 / v9 / v11 / v17：**必须卡在 `version >= 23` 上读**，
    ///         否则读 v22 的文件会去读下一个字节（整体错位）。
    ///         升版本的理由同 v6 / v7 / v15：老程序不认识 26 这个 `Kind`。
    ///         读老文件**不需要迁移**（≤ v22 的文件里既没有这种椭圆、也没有这两位）。
    ///
    /// ⚠ **面板入口可以撤，`Kind` 的取值一个都不许删**（2026-09-20 第十二批撤了长方体 /
    /// 四面体的入口）：存档里存的是**一个字节**，删了就是"打开旧板书少一条"
    /// （同 2026-09-19 撤「数轴」入口那条规矩，见 计划-图形工具.md 11.2）。
    ///
    /// **v24（2026-09-24）：坐标系网格的格距**（<see cref="Stroke.AxisGridStep"/>，1 个 float）。
    /// 加字段的理由同 v8 / v9 / v11 / v17 / v23：**必须卡在 `version >= 24` 上读**，
    /// 否则读 v23 的文件会去读下一个字节（整体错位）。
    /// 读老文件**不需要迁移**：v23 及以前没有这一位，读进来是 0 = 自动（短边 ÷ 4），
    /// 正好就是加这一位之前的行为。升版本号的理由同 v6 / v7 / v15 / v23：
    /// 老程序读 v24 的文件会在"这一位是不是格距"上错位，所以得让它明确报"版本太新"。
    ///
    /// v25（2026-10-30）：新增 **AI 题卡**（`StrokeKind.TextBox = 27`），
    /// 并在卡片的笔画后面追加：标题、副标题、DPI 单位、宽度、折叠状态、题目数，
    /// 以及每道题的题干/答案/解析（都是长度前缀 UTF-8 字符串）。
    /// 读端卡在 `version >= 25 && Kind == TextBox`；老文件没有这些字段，
    /// 不会多读一个字节。升版本的理由同前面几条：老程序不认识 27。
    ///
    /// v26（2026-10-30）：同一个 Kind 正式变成**通用文本框**。
    /// 在 v25 字段前面追加：角色（普通/ AI 题卡）、普通文本、高度、自动高度、字号。
    /// v25 的旧题卡读进来按 `Role = AiQuestion` 处理；普通文本框用 `Role = Normal`。
    ///
    /// v27（2026-11-02）：文本框追加一位 **AutoWidth**（是否还跟着字长自动变宽）。
    /// v26 及以前没有这一位：普通文本框按自动宽迁移（老版本没有手动改宽这回事），
    /// AI 题卡按固定宽；读端必须卡在 `version >= 27`。
    /// </summary>
    /// <summary>
    /// v28（2026-11-06）：文本框末尾追加一位 **Paper**（识别到文本框的纸面背景）。
    /// v29（2026-11-06）：再追加 **字体档 / 行距 / 逐行墨色**（识别结果按行保留红蓝）。
    /// v30（2026-11-06）：再追加 **逐字墨色 span**（编辑时选中一段改色）。
    /// v36（2026-11-25）：每条笔画多一个 **精确折线标记**（<see cref="Stroke.ExactPolyline"/>）：
    /// 图形面积擦除熔出来的墨 = 已经算好的精确折线，**存盘重开也必须继续按折线渲染**，
    /// 否则又被手写平滑 / 运动模型重新解释一遍（直角变圆角、大圆变多边形）。
    /// 老文件（≤ v35）读进来 false，正是普通手写笔迹本来的样子。
    /// v37（2026-12-22）：三件圆锥曲线试点字段——局部坐标系开关、双曲线焦点三角形与 P 参数、
    /// 抛物线焦点 / 准线开关（追加在每条笔画末尾；旧文件读进来全部默认关 / NaN）。
    /// v38（2026-12-23）：抛物线常驻动点 P 的参数 u（<see cref="Stroke.ParabolaPointU"/>，1 个 float，
    /// 追加在每条笔画末尾；旧文件读进来 NaN = 默认位置）。
    /// v39（2026-12-23）：抛物线静态定义图示开关（<see cref="Stroke.ParabolaShowDefinition"/>，
    /// 1 字节，追加在每条笔画末尾；旧文件读进来 false = 默认不显示定义图示）。
    /// v40（2026-12-23）：双曲线焦点三角形 P 的支位（<see cref="Stroke.HyperbolaFocusPointBranch"/>，
    /// 1 字节，追加在每条笔画末尾；旧文件读进来 0 = 右支/上支，与旧行为一致）。
    /// v41（2026-12-24）：初等函数（反比例 / 指数 / 对数 / 幂函数）持久字段——
    /// <see cref="Stroke.FuncParam"/>（float）、<see cref="Stroke.FuncPointU"/>（float）、
    /// 1 字节 flags（bit0 = FuncShowFormula / bit1 = FuncShowInverse / bit2 = FuncShowAreaRect），
    /// 追加在每条笔画末尾；≤ v40 旧文件读进来保持 NaN / false（默认参数与关闭）。
    /// v42（2026-12-24）：初等函数局部单位格距锁定值 <see cref="Stroke.FuncUnitLocal"/>
    /// （1 个 float，NaN = 自动），追加在每条笔画末尾；≤ v41 旧文件读进来默认 NaN（继续保持自动格距）。
    /// v43（2026-12-24）：初等函数第二 / 第三参数 <see cref="Stroke.FuncParamB"/> /
    /// <see cref="Stroke.FuncParamC"/>（2 个 float，NaN = 默认），追加在每条笔画末尾。
    /// v44（2026-12-24）：通用定义域区间 <see cref="Stroke.FuncShowInterval"/>（1 字节开关）＋
    /// <see cref="Stroke.FuncIntervalA"/> / <see cref="Stroke.FuncIntervalB"/>（2 个 float，NaN = 默认区间），
    /// 追加在每条笔画末尾；≤ v43 旧文件读进来默认 false / NaN / NaN。
    /// v45（2026-12-24）：三角函数多周期与坐标系延展 <see cref="Stroke.TrigPeriods"/>（1 字节，夹 1..3）、
    /// <see cref="Stroke.TrigAxesExtendX"/>（float，非有限或 &lt; 0 归 0）、
    /// 阶段 2 预留 <see cref="Stroke.FuncShowFourCompare"/>（1 字节开关），
    /// 追加在每条笔画末尾；≤ v44 旧文件读进来默认 1 / 0f / false。
    /// v46 内扩展（2026-12-26 收官增强 1）：<see cref="Stroke.ShowVertexLabels"/>（三角形 / 长方体 / 棱锥 / 棱柱 / 棱台 / 圆 / 球）
    /// **复用 FuncShowFourCompare 这一位**（这些图形不使用四线对比位）：不追加字节、不升版本，
    /// 旧 .inkb 读入默认 false，Golden Master 字节不变；新文件写入 true 时老程序只会忽略该位。
    /// v46（2026-12-24）：初等函数四向独立视野与阶段 C 预留——<see cref="Stroke.FuncNegHalfX"/>、
    /// <see cref="Stroke.FuncNegHalfY"/>、<see cref="Stroke.FuncParamD"/>（3 个 float，NaN = 对称 / 默认），
    /// 追加在每条笔画末尾；≤ v45 旧文件读进来默认 NaN / NaN / NaN。
    ///
    /// v46 内新增（2026-12-25，独立坐标系 2.0 / 智能数轴）：**不追加字节、不升版本**——
    /// 新功能全部复用上面已无条件读写的字段（映射表见 <see cref="Stroke"/> 的 Model.Stroke.Axis2.cs：
    /// ShowAsymptotes=刻度线、ParabolaShowDefinition=刻度数字（数轴取反相，默认显示）、FuncShowFormula/Inverse/AreaRect=
    /// y=x/象限/复平面或区间端点开闭、FuncShowInterval+FuncIntervalA/B=数轴区间、FuncUnitLocal=数轴单位格距、
    /// TrigPeriods=区间形态）。旧 .inkb 原样可读、Golden Master 字节不变。
    /// v47（2026-12-25）：初等 / 三角函数通用「动切线」——<see cref="Stroke.FuncShowTangent"/>（1 字节开关）＋
    /// <see cref="Stroke.FuncTangentX"/>（float，NaN = 默认切点），追加在每条笔画末尾；
    /// ≤ v46 旧文件读进来默认 false / NaN。三次函数复用已有 FuncParam~FuncParamD，不另加字段。
    /// v48（2026-12-26 收官增强 2）：新增 <see cref="StrokeKind.CustomFunc"/>（47）与
    /// <see cref="Stroke.CustomFuncExpr"/> 表达式字符串；**仅当 Kind == CustomFunc 时**在末尾追加该字符串，
    /// 其它笔画零额外字节（体积不变）；≤ v47 旧文件读入保持默认表达式 `"x*exp(x)"`。
    /// v49（2026-12-26 阶段 2）：通用「图像变换」——每条笔画末尾追加 1 字节 hasTransform 标志；
    /// 仅当为 1 时再追加 FuncShiftX/FuncShiftY/FuncScaleX/FuncScaleY（4 float）+ FuncFlipMask（1 byte）
    /// + FuncShowOrigGhost（1 byte）。≤ v48 旧文件读入保持恒等变换（0/0/1/1/mask 0/ghost true）。
    /// v50（2026-12-29 M3）：含参函数动态参数滑块——**仅当 Kind == CustomFunc 时**末尾追加
    /// <see cref="Stroke.CustomFuncParamA"/>（float）、<see cref="Stroke.CustomFuncParamRange"/>（float）、
    /// <see cref="Stroke.CustomFuncFlags"/>（1 byte，预留 M4：导数/极值点/扫描线）、
    /// <see cref="Stroke.CustomFuncScanY"/>（float，预留 M4 水平穿线 y=m），合计 13 字节；
    /// 非 CustomFunc 笔画零额外字节。≤ v49 旧文件读入保持默认值（a=1, Range=5, Flags=0, ScanY=NaN）。
    /// </summary>
    public const int FormatVersion = 50;

    /// <summary>注册到系统的剪贴板格式名（RegisterClipboardFormat）。</summary>
    public const string ClipboardFormatName = "InkTeach.InkObjects";

    /// <summary>建议的文件扩展名。</summary>
    public const string FileExtension = ".inkb";

    // =====================================================================
    //  写
    // =====================================================================

    public static byte[] Save(InkDocument doc)
    {
        using var ms = new MemoryStream(64 * 1024);
        using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(Magic);
            w.Write(FormatVersion);
            w.Write(0);                       // flags，留给以后

            // ---- 画布块 ----
            // 现在只写一块，但**按多块的结构写**：以后加页、加白板不用改格式。
            w.Write(doc.Blocks.Count);
            foreach (var b in doc.Blocks)
            {
                w.Write((byte)b.Kind);
                w.Write(b.Area.MinX); w.Write(b.Area.MinY);
                w.Write(b.Area.MaxX); w.Write(b.Area.MaxY);
                w.Write(b.Source ?? "");
            }

            // ---- 对象 ----
            w.Write(doc.Strokes.Count);
            foreach (var s in doc.Strokes) WriteStroke(w, s);
        }
        return ms.ToArray();
    }

    /// <summary>
    /// 把**一页**的对象序列化成字节（PPT 模式"每页一个文件"用，见 PptStore）。
    ///
    /// 格式与 <see cref="Save"/> 完全一致（只是块固定一个空白块）——
    /// **刻意不发明第二套格式**：解析、版本迁移、老文件兼容全部共用一条路，
    /// 而且这种字节将来直接塞进剪贴板/被别的工具读都不会有歧义。
    /// </summary>
    public static byte[] SaveStrokes(IReadOnlyList<Stroke> strokes)
    {
        // 一次开够容量（见 EstimateStrokesBytes）：几千笔的板书如果从 64KB 反复翻倍，
        // 每次 >85KB 的旧数组都进 LOH，自动存档时就是一次可见的扩容尖峰。
        using var ms = new MemoryStream(EstimateStrokesBytes(strokes));
        using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(Magic);
            w.Write(FormatVersion);
            w.Write(0);                       // flags
            w.Write(1);                       // 一个块（空白；页的底图以后再说）
            w.Write((byte)BlockKind.Blank);
            w.Write(0f); w.Write(0f); w.Write(0f); w.Write(0f);
            w.Write("");
            w.Write(strokes.Count);
            foreach (var s in strokes) WriteStroke(w, s);
        }
        return ms.ToArray();
    }

    /// <summary>读一页的字节，返回对象表（PPT 模式装载某一页用）。</summary>
    public static List<Stroke> LoadStrokes(byte[] data, out int maxId)
        => ParseCore(data, out _, out maxId);

    /// <summary>
    /// 估算一批笔画序列化后的**近似上界**字节数，给 <see cref="MemoryStream"/> 一次开够容量。
    ///
    /// 目的不是精确，而是消掉 LOH 反复翻倍：MemoryStream 的旧缓冲一旦超过 85KB 就落在
    /// LOH，扩容 = 新分配 + 整段拷贝 + 旧数组等回收。按"笔画头 + 点 + 擦除区间 + 图像 +
    /// 文本/矢量字段"估出来，偶尔少估一点点也只会再长一次（文本题卡那种少数对象），
    /// 点数 / 图片这两个大头一定落在一次分配里。
    ///
    /// 上限 256MB：再大就让 MemoryStream 自己长（先保底不因一次拼错的长度抛 OOM）。
    /// </summary>
    private static int EstimateStrokesBytes(IReadOnlyList<Stroke> strokes)
    {
        long n = 64 * 1024 + 64;                  // 文件头 + 空白块
        if (strokes != null)
        {
            foreach (var s in strokes)
            {
                if (s == null) { n += 128; continue; }
                n += 128;                         // 固定头（Id/颜色/变换/各版本小字段的余量）
                n += (long)s.Points.Count * 16;   // X/Y/P/T
                n += (long)s.Erased.Count * 8;
                if (s.Image?.Bgra != null) n += s.Image.Bgra.Length;

                var tb = s.TextBox;
                if (tb != null)
                {
                    n += 1024;                    // 其余固定字段 + 题目结构余量
                    n += (long)(tb.Text?.Length ?? 0) * 3;
                    n += (long)(tb.Title?.Length ?? 0) * 3;
                    n += (long)(tb.Meta?.Length ?? 0) * 3;
                    foreach (var q in tb.Questions)
                    {
                        n += (long)((q.Stem?.Length ?? 0) + (q.Answer?.Length ?? 0)
                                    + (q.Analysis?.Length ?? 0)) * 3;
                        if (q.Figure?.Bgra != null) n += q.Figure.Bgra.Length;
                    }
                }
                if (s.Figure != null) n += 2048;   // 一行 JSON 的余量
                if (s.Kind == StrokeKind.CustomFunc)
                    n += (long)(s.CustomFuncExpr?.Length ?? 0) * 3 + 32 + 16;   // v48 表达式 + v50 含参 13 字节余量
            }
        }
        return (int)Math.Clamp(n, 64 * 1024, 256L * 1024 * 1024);
    }

    private static void WriteStroke(BinaryWriter w, Stroke s)
    {
        w.Write(s.Id);
        w.Write((byte)s.Tool);
        w.Write((byte)s.Kind);

        w.Write(s.Color.R); w.Write(s.Color.G); w.Write(s.Color.B); w.Write(s.Color.A);
        w.Write(s.Width);

        // 变换：6 个数。**绝对不把变换烘焙进点坐标**——存进去的话，
        // 反复保存/打开的缩放会累积误差，而且"放大再缩小"回不到原样。
        w.Write(s.Transform.M11); w.Write(s.Transform.M12);
        w.Write(s.Transform.M21); w.Write(s.Transform.M22);
        w.Write(s.Transform.M31); w.Write(s.Transform.M32);

        w.Write(s.Points.Count);
        if (s.Points.Count > 0)
        {
            // 时间戳存"相对第一个点的毫秒偏移"，32 位够用：一笔最长也就几分钟。
            // 绝对时间戳要 8 字节，占整条点数据的 40%，而渲染根本不用它。
            double t0 = s.Points[0].T;
            w.Write(t0);
            foreach (var p in s.Points)
            {
                w.Write(p.X);
                w.Write(p.Y);
                w.Write(p.P);
                w.Write((float)(p.T - t0));
            }
        }

        // ---- v2：图像像素 ----
        // 有图就写 1 + 尺寸 + 原始 BGRA。**不压缩**：
        //   · 教室场景里一块截图约 1~3MB，一节课几十张，文件几十兆——可接受；
        //   · 压缩要引编码器（见 ImageData 的注释：核心不引依赖），
        //     而"保存"这条路现在还没有界面在用。等真要用的时候，
        //     格式里已经留好了长度字段，加一层压缩不会破坏兼容。
        w.Write((byte)(s.Image != null ? 1 : 0));
        if (s.Image != null)
        {
            w.Write(s.Image.Width);
            w.Write(s.Image.Height);
            w.Write(s.Image.Bgra.Length);
            w.Write(s.Image.Bgra);
        }

        // ---- v4：擦除区间表 ----
        // 参数 = 点序号（可以带小数），成对写。绝大多数笔画是 0 对，所以只多 4 个字节。
        w.Write(s.Erased.Count);
        foreach (var (a, b) in s.Erased)
        {
            w.Write(a);
            w.Write(b);
        }

        // ---- v5：锁定标记 ----
        w.Write((byte)(s.Locked ? 1 : 0));

        // ---- v8：线型 ----
        // 一个字节，存的就是 <see cref="StrokeDash"/> 的取值（0 实线 / 1 虚线 / 2 点线）。
        // 只有"图形"用得上，自由笔迹恒为 0——**照样写**：写一位比"按 Kind 判断要不要写"
        // 省事得多，而且读的时候不用再复现一遍同样的判断（两处判断迟早会不一致）。
        w.Write((byte)s.Dash);

        // ---- v9：坐标系网格 ----
        w.Write((byte)(s.Grid ? 1 : 0));

        // ---- v10：这一笔有没有真实压感（见 Stroke.HasPressure）----
        // 只写一位，读端卡在 `version >= 10`：老文件没有这一位，读进来是等宽（本来的样子）。
        w.Write((byte)(s.HasPressure ? 1 : 0));

        // ---- v11：曲线的朝向（见 Stroke.CurveAxis）----
        // 一个字节。**现在只有双曲线用得上**（实轴沿 x / 沿 y；抛物线的朝向已由
        // "焦点在顶点哪一侧"现推），别的种类恒 0——照样写，理由和线型那一位一样：
        // 写一位比"按 Kind 判断要不要写"省事，读端也不用再复现一遍同样的判断。
        w.Write((byte)s.CurveAxis);

        // ---- v12：双曲线画不画那两条虚线渐近线（见 Stroke.ShowAsymptotes）----
        // 同样一个字节、同样不按 Kind 判断要不要写。
        w.Write((byte)(s.ShowAsymptotes ? 1 : 0));

        // ---- v17：棱柱底面几边形（见 Stroke.PrismSides）----
        // 一个字节（3~6；别的种类恒 DefaultPrismSides）。读端卡在 `version >= 17`。
        w.Write((byte)s.PrismSidesClamped);

        // ---- v23：椭圆（带焦点）的两个字段（见 Stroke.FocusTriangle / FocusPointU）----
        // 一个字节 ＋ 一个 float。同样**不按 Kind 判断要不要写**（理由同上面几位：
        // 写起来省事，读端也不用再复现一遍同样的判断）。
        // ⚠ `FocusPointU` 可能是 **NaN**（= "P 还没被拖过、按短半轴那一端自动摆"，
        // 见那个字段的注释）——float 的位模式原样写出去就好，不要在这里做任何"清洗"。
        w.Write((byte)(s.FocusTriangle ? 1 : 0));
        w.Write(s.FocusPointU);

        // ---- v24：坐标系网格的格距（见 Stroke.AxisGridStep）----
        // 一个 float。**0 = 自动**（短边 ÷ 4，加这一位之前的行为）——所以只拖过格点手柄的
        // 那些坐标系才非零，老板书原样读回来还是老密度，不用迁移。
        // 同样**不按 Kind 判断要不要写**（理由同上面几位：写起来省事，读端也不用再复现判断）。
        w.Write(s.AxisGridStep);

        // ---- v25 / v26：文本框内容（只有 Kind == TextBox 才写；其它对象一个字节都不加）----
        if (s.Kind == StrokeKind.TextBox)
        {
            var c = s.TextBox ?? new TextBoxData();
            // v26 前缀：角色 / 普通文本 / 高度 / 自动高度 / 字号
            w.Write((byte)c.Role);
            w.Write(c.Text ?? "");
            w.Write(c.Height);
            w.Write((byte)(c.AutoHeight ? 1 : 0));
            w.Write(c.FontSize);
            // v25 起的 AI 题卡字段（普通文本框也照样写，保持同一段结构）
            w.Write(c.Title ?? "");
            w.Write(c.Meta ?? "");
            w.Write(c.Unit);
            w.Write(c.Width);
            w.Write((byte)(c.ShowAnswers ? 1 : 0));
            w.Write(c.Questions.Count);
            foreach (var q in c.Questions)
            {
                w.Write(q.Stem ?? "");
                w.Write(q.Answer ?? "");
                w.Write(q.Analysis ?? "");
                // v33：题目配图。
                w.Write(q.Figure != null);
                if (q.Figure != null) WriteImage(w, q.Figure);
            }
            // v27：是否仍处于"自动宽"（没手动拖过左右竖线/四角）。
            w.Write((byte)(c.AutoWidth ? 1 : 0));
            // v28：识别到文本框的纸面背景。
            w.Write((byte)(c.Paper ? 1 : 0));
            // v29：字体档 / 行距 / 逐行墨色。
            w.Write((byte)c.Face);
            w.Write(c.LineSpacing);
            w.Write(c.LineColors.Count);
            foreach (var ink in c.LineColors)
            {
                w.Write(ink.R);
                w.Write(ink.G);
                w.Write(ink.B);
            }
            // v30：逐字/逐段墨色。
            w.Write(c.ColorSpans.Count);
            foreach (var span in c.ColorSpans)
            {
                w.Write(span.Start);
                w.Write(span.Length);
                w.Write(span.Color.R);
                w.Write(span.Color.G);
                w.Write(span.Color.B);
            }
            // v31：只读富文本卡（OCR）：是否按 Markdown/公式排版、是否禁止编辑。
            w.Write((byte)(c.Rich ? 1 : 0));
            w.Write((byte)(c.ReadOnly ? 1 : 0));
            // v32：背景样式（Fill/Border 含 alpha、圆角）。
            w.Write(c.Fill.R); w.Write(c.Fill.G); w.Write(c.Fill.B); w.Write(c.Fill.A);
            w.Write(c.Border.R); w.Write(c.Border.G); w.Write(c.Border.B); w.Write(c.Border.A);
            w.Write(c.Radius);
            // v33：卡片整体配图（OCR 结果卡用）。
            w.Write(c.Figure != null);
            if (c.Figure != null) WriteImage(w, c.Figure);
            // v35：具体系统字体家族名（“更多…”下拉选的）；空 = 用枚举档。
            w.Write(c.FaceName ?? "");
        }

        // ---- v34：交互矢量图（只有 Kind == Figure 才写） ----
        // 一行 JSON；表达式/参数/圆锥参数都在这。旧文件没有这一段，读端按版本号跳过。
        if (s.Kind == StrokeKind.Figure)
            w.Write(s.Figure != null ? PlotSpecJson.Write(s.Figure) : "");

        // ---- v36：精确折线标记（见 Stroke.ExactPolyline）----
        // 无条件写一位：熔墨产物存盘重开必须继续走"精确折线"，否则变形会复发。
        w.Write((byte)(s.ExactPolyline ? 1 : 0));

        // ---- v37：三件圆锥曲线试点的对象属性 ----
        w.Write((byte)(s.ShowAxes ? 1 : 0));
        w.Write((byte)(s.HyperbolaFocusTriangle ? 1 : 0));
        w.Write(s.HyperbolaFocusPointU);
        w.Write((byte)(s.ParabolaShowFocus ? 1 : 0));
        w.Write((byte)(s.ParabolaShowDirectrix ? 1 : 0));

        // ---- v38：抛物线静态动点 P 的参数 u（NaN 写出去也是合法 float，读回保留 NaN） ----
        w.Write(s.ParabolaPointU);

        // ---- v39：抛物线静态定义图示开关（焦点 / 准线 / PF / PD / PF = PD） ----
        w.Write((byte)(s.ParabolaShowDefinition ? 1 : 0));

        // ---- v40：双曲线焦点三角形 P 在哪一支（0 右/上，1 左/下） ----
        w.Write((byte)(s.HyperbolaFocusPointBranch == 1 ? 1 : 0));

        // ---- v41：初等函数字段（NaN 位模式原样写；flags 三位） ----
        w.Write(s.FuncParam);
        w.Write(s.FuncPointU);
        byte funcFlags = 0;
        if (s.FuncShowFormula) funcFlags |= 1;
        if (s.FuncShowInverse) funcFlags |= 2;
        if (s.FuncShowAreaRect) funcFlags |= 4;
        w.Write(funcFlags);

        // ---- v42：初等函数局部单位格距锁定值（NaN 位模式原样写；旧文件读入默认 NaN） ----
        w.Write(s.FuncUnitLocal);

        // ---- v43：初等函数第二 / 第三参数 FuncParamB / FuncParamC（NaN 位模式原样写） ----
        w.Write(s.FuncParamB);
        w.Write(s.FuncParamC);

        // ---- v44：通用定义域区间开关 + 左右端点（NaN 位模式原样写） ----
        w.Write((byte)(s.FuncShowInterval ? 1 : 0));
        w.Write(s.FuncIntervalA);
        w.Write(s.FuncIntervalB);

        // ---- v45：三角函数周期数 + 坐标系 X 轴延展 + 阶段 2 四线对比预留开关 ----
        // 收官增强 1 起：三角形 / 圆 / 立体族把该位复用为 ShowVertexLabels（见 Stroke.ShowVertexLabels）。
        w.Write((byte)Math.Clamp(s.TrigPeriods, 1, 3));
        w.Write(float.IsFinite(s.TrigAxesExtendX) && s.TrigAxesExtendX > 0f ? s.TrigAxesExtendX : 0f);
        w.Write((byte)(s.FuncShowFourCompare ? 1 : 0));

        // ---- v46：初等函数四向视野负半宽/半高 + 阶段 C 预留纵向平移 FuncParamD（NaN 原样写） ----
        w.Write(s.FuncNegHalfX);
        w.Write(s.FuncNegHalfY);
        w.Write(s.FuncParamD);

        // ---- v47：通用动切线开关 + 切点横坐标 FuncTangentX（NaN 原样写） ----
        w.Write((byte)(s.FuncShowTangent ? 1 : 0));
        w.Write(s.FuncTangentX);

        // ---- v48：自定义函数表达式字符串（只有 CustomFunc 写，其它笔画零额外字节） ----
        if (s.Kind == StrokeKind.CustomFunc)
        {
            string expr = s.CustomFuncExpr ?? ElemFuncCustom.DefaultExpression;
            if (expr.Length > ElemFuncCustom.ExpressionMaxLength)
                expr = expr[..ElemFuncCustom.ExpressionMaxLength];
            w.Write(expr);
        }

        // ---- v49：通用图像变换（1 字节标志；有变换时再写 4 float + mask + ghost） ----
        bool hasFuncTransform = s.HasFuncTransform;
        w.Write((byte)(hasFuncTransform ? 1 : 0));
        if (hasFuncTransform)
        {
            w.Write(s.FuncShiftX);
            w.Write(s.FuncShiftY);
            w.Write(s.FuncScaleX);
            w.Write(s.FuncScaleY);
            w.Write(s.FuncFlipMask);
            w.Write((byte)(s.FuncShowOrigGhost ? 1 : 0));
        }

        // ---- v50：含参函数参数（仅 CustomFunc 写，其它笔画零额外字节，合计 13 字节） ----
        if (s.Kind == StrokeKind.CustomFunc)
        {
            w.Write(ElemFuncCustom.EffectiveParamA(s));
            w.Write(ElemFuncCustom.NormalizeParamRange(s.CustomFuncParamRange));
            w.Write((byte)(s.CustomFuncFlags & 0x07));
            w.Write(float.IsFinite(s.CustomFuncScanY) ? s.CustomFuncScanY : float.NaN);
        }
    }

    // =====================================================================
    //  读
    // =====================================================================

    /// <summary>只检查文件头，用来判断"这堆字节是不是我们的格式"（剪贴板上会有别人的数据）。</summary>
    public static bool LooksLikeInk(byte[] data)
    {
        if (data == null || data.Length < 8) return false;
        for (int i = 0; i < Magic.Length; i++)
            if (data[i] != Magic[i]) return false;
        return true;
    }

    /// <summary>
    /// 把字节读进文档（**清空原有内容与撤销历史**——这是一份新文档）。
    ///
    /// 失败要明确：格式不对就抛 <see cref="InvalidDataException"/>，由调用方决定
    /// 怎么提示。而且要**先全部解析成功、再动文档**，否则会留下一个半截的文档。
    /// </summary>
    public static void LoadInto(InkDocument doc, byte[] data)
    {
        var strokes = ParseCore(data, out var blocks, out int maxId);
        // 走到这里才算读成功——中途抛异常时文档原样不动。
        doc.ReplaceAll(blocks, strokes, maxId);
    }

    /// <summary>
    /// **只校验、不改文档**：给「打开」用——先把"这份文件能不能读"问清楚，
    /// 再决定要不要写"打开前备份"、要不要动当前文档。
    /// 与 <see cref="LoadInto"/> 共用 <see cref="ParseCore"/>，两条路对格式的理解不可能跑偏。
    /// </summary>
    internal static void Validate(byte[] data) => ParseCore(data, out _, out _);

    /// <summary>
    /// 把字节解析成"块 ＋ 对象 ＋ id 水位"。**只解析、不碰文档**——
    /// <see cref="LoadInto"/>（整份文档）和 <see cref="LoadStrokes"/>（一页）
    /// 共用这一份，两条路对格式的理解不可能跑偏（那是最难查的一类 bug）。
    /// </summary>
    private static List<Stroke> ParseCore(byte[] data, out List<CanvasBlock> blocks, out int maxId)
    {
        if (!LooksLikeInk(data))
            throw new InvalidDataException("不是 InkTeach 的批注数据（文件头不对）。");

        using var ms = new MemoryStream(data, writable: false);
        using var r = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true);

        r.ReadBytes(Magic.Length);
        int version = r.ReadInt32();
        if (version <= 0 || version > FormatVersion)
            throw new InvalidDataException(
                $"批注数据版本是 {version}，这个程序只认到 {FormatVersion}。请升级程序再打开。");
        r.ReadInt32();                        // flags

        int blockCount = r.ReadInt32();
        if (blockCount < 0 || blockCount > 1_000_000)
            throw new InvalidDataException($"画布块数量不合理：{blockCount}。");

        blocks = new List<CanvasBlock>(blockCount);
        for (int i = 0; i < blockCount; i++)
        {
            blocks.Add(new CanvasBlock
            {
                Kind = (BlockKind)r.ReadByte(),
                Area = new RectF
                {
                    MinX = r.ReadSingle(), MinY = r.ReadSingle(),
                    MaxX = r.ReadSingle(), MaxY = r.ReadSingle(),
                },
                Source = ReadString(r),
            });
        }

        int objCount = r.ReadInt32();
        if (objCount < 0 || objCount > 10_000_000)
            throw new InvalidDataException($"对象数量不合理：{objCount}。");

        var strokes = new List<Stroke>(objCount);
        maxId = 0;
        for (int i = 0; i < objCount; i++)
        {
            var s = ReadStroke(r, version);
            if (s.Id > maxId) maxId = s.Id;
            strokes.Add(s);
        }
        return strokes;
    }

    private static Stroke ReadStroke(BinaryReader r, int version)
    {
        var s = new Stroke
        {
            Id = r.ReadInt32(),
            Tool = (Tool)r.ReadByte(),
            Kind = (StrokeKind)r.ReadByte(),
        };

        s.Color = new Color4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        s.Width = r.ReadSingle();
        // v1/v2 在这里还有"笔锋预设"一个字节。那一层已经删了，但**必须读掉**，
        // 否则后面的变换、点数据全部错位——老文件就打不开了。
        if (version < 3) r.ReadByte();

        s.Transform = new Matrix3x2(
            r.ReadSingle(), r.ReadSingle(),
            r.ReadSingle(), r.ReadSingle(),
            r.ReadSingle(), r.ReadSingle());

        int n = r.ReadInt32();
        if (n < 0 || n > 10_000_000)
            throw new InvalidDataException($"笔画点数不合理：{n}。");
        if (n > 0)
        {
            double t0 = r.ReadDouble();
            for (int i = 0; i < n; i++)
            {
                float x = r.ReadSingle();
                float y = r.ReadSingle();
                float p = r.ReadSingle();
                float dt = r.ReadSingle();
                s.AddPoint(x, y, p, t0 + dt);
            }
        }

        if (version >= 2)
        {
            byte hasImage = r.ReadByte();
            if (hasImage != 0)
            {
                int iw = r.ReadInt32();
                int ih = r.ReadInt32();
                int len = r.ReadInt32();
                // 长度要核对：坏文件里的长度字段会让我们分配几个 G（和 ReadString 同一条教训）。
                if (iw <= 0 || ih <= 0 || len < 0 || (long)iw * ih * 4 != len)
                    throw new InvalidDataException($"图像尺寸与像素长度对不上：{iw}×{ih} / {len}。");
                var pix = r.ReadBytes(len);
                if (pix.Length != len) throw new InvalidDataException("图像像素数据不完整。");
                // 文件里的像素在写入前已经预乘过，读回来不能再预乘一次。
                s.Image = ImageData.AdoptPremultiplied(iw, ih, pix);
            }
        }

        if (version >= 4)
        {
            int nErased = r.ReadInt32();
            if (nErased < 0 || nErased > 1_000_000)
                throw new InvalidDataException($"擦除区间数量不合理：{nErased}。");
            for (int i = 0; i < nErased; i++)
            {
                float a = r.ReadSingle();
                float b = r.ReadSingle();
                if (b < a) (a, b) = (b, a);
                s.Erased.Add((a, b));       // 文件里的表本来就是有序的，原样收下
            }
        }

        // ---- v5：锁定标记（老文件没有这一位，一律"不锁"）----
        if (version >= 5) s.Locked = r.ReadByte() != 0;

        // ---- v8：线型（老文件没有这一位，一律"实线"）----
        // 越界值当实线处理而不是抛异常：线型只是**外观**，一个坏字节不值得让整个文件读不进来。
        if (version >= 8)
        {
            byte d = r.ReadByte();
            s.Dash = d is 1 or 2 ? (StrokeDash)d : StrokeDash.Solid;
        }

        // ---- v9：坐标系网格（老文件没有这一位，一律"不要网格"）----
        if (version >= 9) s.Grid = r.ReadByte() != 0;

        // ---- v10：这一笔有没有真实压感（老文件没有这一位，一律"没有" = 等宽描边）----
        if (version >= 10) s.HasPressure = r.ReadByte() != 0;

        // ---- v11：曲线的朝向（老文件没有这一位，读进来就是字段默认值 0）----
        // 两道处理：
        //   · 越界值退到 0（理由和线型那一位一样：朝向只是"这一条怎么长"，
        //     一个坏字节不该让整个文件读不进来）；
        //   · **再按种类归一**（<see cref="Stroke.NormalizeAxis"/>）。这一条**不分版本**：
        //     `CurveAxis` 是抛物线和双曲线共用的一位，0 对双曲线来说是"另一族"的值——
        //     不归一的话，"一条老文件里的双曲线"会带着 0 进来，几何按"没有定义的那一档"去算
        //     （自检里就是这么抓到的：v10 老文件读进来朝向是 OpenUp）。
        //     `Kind` 在本函数开头已经读过了，所以这里拿得到种类。
        if (version >= 11)
        {
            byte ca = r.ReadByte();
            s.CurveAxis = ca <= (byte)CurveAxis.TransverseY ? (CurveAxis)ca : CurveAxis.OpenUp;
        }
        s.CurveAxis = Stroke.NormalizeAxis(s.Kind, s.CurveAxis);

        // ---- v12：渐近线开关（老文件没有这一位，一律"画"）----
        // 默认值就是 true，所以老文件读进来正好是"像课本那样画出渐近线"。
        if (version >= 12) s.ShowAsymptotes = r.ReadByte() != 0;

        // ---- v17：棱柱底面几边形（老文件没有这一位，一律四棱柱）----
        // 越界值退到默认档（理由同线型 / 朝向那两位：一个坏字节不该让整个文件读不进来）。
        if (version >= 17)
        {
            byte ps = r.ReadByte();
            s.PrismSides = ps >= Stroke.MinPrismSides && ps <= Stroke.MaxPrismSides
                ? ps : Stroke.DefaultPrismSides;
        }

        // ---- v23：椭圆（带焦点）的"画不画焦点三角形" ＋ "P 的参数角"----
        // 老文件没有这两位：三角形那个字节默认 true（画），参数角默认 **NaN**
        //（= 还没定过，P 按短半轴那一端自动摆）——两个默认值正好就是"没拖过"的状态。
        if (version >= 23)
        {
            s.FocusTriangle = r.ReadByte() != 0;
            s.FocusPointU = r.ReadSingle();
        }

        // ---- v24：坐标系网格的**格距**（见 Stroke.AxisGridStep）----
        // 老文件没有这一位：读进来是 0 = **自动**（短边 ÷ 4），正好就是加这一位之前的行为，
        // 所以**不用迁移**——老板书打开之后格子还是原来那个密度。
        // 越界值（负数 / NaN）也一律退成 0（理由同线型 / 朝向那几位：它只是"格子多大"，
        // 一个坏字节不该让整个文件读不进来；而且负数会让 AxisGridStepLocal 算出个负格子）。
        if (version >= 24)
        {
            float gs = r.ReadSingle();
            s.AxisGridStep = float.IsFinite(gs) && gs > 0f ? gs : 0f;
        }

        // ---- v25 / v26：文本框内容（只有 Kind == TextBox 才有）----
        // v25 只有 AI 题卡字段；v26 前面多了角色/普通文本/高度/自动高度/字号。
        if (version >= 25 && s.Kind == StrokeKind.TextBox)
        {
            var c = new TextBoxData();
            if (version >= 26)
            {
                c.Role = (TextBoxRole)r.ReadByte();
                if (c.Role != TextBoxRole.Normal && c.Role != TextBoxRole.AiQuestion)
                    c.Role = TextBoxRole.Normal;
                c.Text = ReadString(r, 65536);
                float h = r.ReadSingle();
                c.Height = float.IsFinite(h) && h >= 1f ? h : 120f;
                c.AutoHeight = r.ReadByte() != 0;
                float fs = r.ReadSingle();
                c.FontSize = float.IsFinite(fs) ? Math.Clamp(fs, 8f, 72f) : 14.5f;
            }
            else
            {
                c.Role = TextBoxRole.AiQuestion;
                c.AutoHeight = true;
                c.FontSize = 14.5f;
            }

            c.Title = ReadString(r, 65536);
            c.Meta = ReadString(r, 65536);
            float unit = r.ReadSingle();
            c.Unit = float.IsFinite(unit) && unit >= 0.5f && unit <= 8f ? unit : 1f;
            float width = r.ReadSingle();
            float minW = c.Role == TextBoxRole.Normal ? 40f * c.Unit : 180f;
            float fallbackW = c.Role == TextBoxRole.Normal ? 240f * c.Unit : 560f * c.Unit;
            c.Width = float.IsFinite(width) && width >= 1f
                ? MathF.Max(width, minW)
                : fallbackW;
            c.ShowAnswers = r.ReadByte() != 0;
            int qn = r.ReadInt32();
            if (qn < 0 || qn > 200)
                throw new InvalidDataException($"题卡题目数量不合理：{qn}。");
            for (int qi = 0; qi < qn; qi++)
            {
                var q = new TextBoxQuestion
                {
                    Stem = ReadString(r, 65536),
                    Answer = ReadString(r, 65536),
                    Analysis = ReadString(r, 65536),
                };
                if (version >= 33 && r.ReadByte() != 0) q.Figure = ReadImage(r);
                c.Questions.Add(q);
            }
            // v27 起：普通文本记住"自动宽"状态。
            // v26 及以前没有这个字段——那些文本框默认按**自动宽**迁移：老版本的
            // 文本框没有"手动改宽"这回事，用户双击编辑时本来就期望它跟着字长。
            if (version >= 27) c.AutoWidth = r.ReadByte() != 0;
            else if (c.Role == TextBoxRole.Normal) c.AutoWidth = true;
            if (version >= 28) c.Paper = r.ReadByte() != 0;
            if (version >= 29)
            {
                int face = r.ReadByte();
                c.Face = face >= 0 && face < TextBoxFaces.All.Length
                    ? (TextBoxFace)face : TextBoxFace.YaHei;
                float spacing = r.ReadSingle();
                c.LineSpacing = TextBoxFaces.ClampSpacing(spacing);
                int colors = r.ReadInt32();
                if (colors < 0 || colors > 4096)
                    throw new InvalidDataException($"文本框逐行颜色数量不合理：{colors}。");
                for (int ci = 0; ci < colors; ci++)
                {
                    float cr = r.ReadSingle();
                    float cg = r.ReadSingle();
                    float cb = r.ReadSingle();
                    c.LineColors.Add(new Color4(
                        float.IsFinite(cr) ? Math.Clamp(cr, 0f, 1f) : 0f,
                        float.IsFinite(cg) ? Math.Clamp(cg, 0f, 1f) : 0f,
                        float.IsFinite(cb) ? Math.Clamp(cb, 0f, 1f) : 0f,
                        1f));
                }
                if (version >= 30)
                {
                    int spans = r.ReadInt32();
                    if (spans < 0 || spans > 8192)
                        throw new InvalidDataException($"文本框逐字颜色数量不合理：{spans}。");
                    for (int si = 0; si < spans; si++)
                    {
                        int start = r.ReadInt32();
                        int len = r.ReadInt32();
                        float sr = r.ReadSingle();
                        float sg = r.ReadSingle();
                        float sb = r.ReadSingle();
                        if (start < 0 || len <= 0) continue;
                        c.ColorSpans.Add(new TextBoxColorSpan
                        {
                            Start = start,
                            Length = len,
                            Color = new Color4(
                                float.IsFinite(sr) ? Math.Clamp(sr, 0f, 1f) : 0f,
                                float.IsFinite(sg) ? Math.Clamp(sg, 0f, 1f) : 0f,
                                float.IsFinite(sb) ? Math.Clamp(sb, 0f, 1f) : 0f,
                                1f),
                        });
                    }
                }
                if (version >= 31)
                {
                    c.Rich = r.ReadByte() != 0;
                    c.ReadOnly = r.ReadByte() != 0;
                }
                if (version >= 32)
                {
                    float fr = r.ReadSingle(), fg = r.ReadSingle();
                    float fb = r.ReadSingle(), fa = r.ReadSingle();
                    float br = r.ReadSingle(), bgc = r.ReadSingle();
                    float bb = r.ReadSingle(), ba = r.ReadSingle();
                    c.Fill = new Color4(
                        float.IsFinite(fr) ? Math.Clamp(fr, 0f, 1f) : 0f,
                        float.IsFinite(fg) ? Math.Clamp(fg, 0f, 1f) : 0f,
                        float.IsFinite(fb) ? Math.Clamp(fb, 0f, 1f) : 0f,
                        float.IsFinite(fa) ? Math.Clamp(fa, 0f, 1f) : 0f);
                    c.Border = new Color4(
                        float.IsFinite(br) ? Math.Clamp(br, 0f, 1f) : 0f,
                        float.IsFinite(bgc) ? Math.Clamp(bgc, 0f, 1f) : 0f,
                        float.IsFinite(bb) ? Math.Clamp(bb, 0f, 1f) : 0f,
                        float.IsFinite(ba) ? Math.Clamp(ba, 0f, 1f) : 0f);
                    float rad = r.ReadSingle();
                    c.Radius = float.IsFinite(rad) ? Math.Clamp(rad, 0f, 40f) : 12f;
                }
                if (version >= 33 && r.ReadByte() != 0) c.Figure = ReadImage(r);
                // v35：具体系统字体家族名（“更多…”下拉选的）；空 = 用枚举档。
                if (version >= 35) c.FaceName = ReadString(r, 256);
            }
            s.TextBox = c;
            c.Ink = s.Color;
            c.InvalidateLayout();
            _ = c.EnsureLayout();
            s.SyncTextBoxBounds();
            // 普通文本框：高度永远自动（2026-11-01 新规则）。
            // 老文件里存的 false 一并迁移成 true；固定高/内部滚动只留给 AI 题卡。
            if (c.Role == TextBoxRole.Normal) c.AutoHeight = true;
        }

        // ---- v34：交互矢量图 ----
        if (version >= 34 && s.Kind == StrokeKind.Figure)
        {
            string plotJson = ReadString(r, 1_000_000);
            s.Figure = PlotSpecJson.Read(plotJson);
        }

        // ---- v36：精确折线标记（老文件没有这一位，一律 false = 普通手写笔迹）----
        if (version >= 36) s.ExactPolyline = r.ReadByte() != 0;

        // ---- v37：三件圆锥曲线试点字段（老文件没有，保持字段默认值）----
        if (version >= 37)
        {
            s.ShowAxes = r.ReadByte() != 0;
            s.HyperbolaFocusTriangle = r.ReadByte() != 0;
            float hu = r.ReadSingle();
            s.HyperbolaFocusPointU = float.IsInfinity(hu) ? float.NaN : hu;
            s.ParabolaShowFocus = r.ReadByte() != 0;
            s.ParabolaShowDirectrix = r.ReadByte() != 0;
        }
        // ---- v38：抛物线静态动点 P 的参数 u（老文件没有这一位 → 保持 NaN = 默认位置） ----
        if (version >= 38)
        {
            float pu = r.ReadSingle();
            s.ParabolaPointU = float.IsInfinity(pu) ? float.NaN : pu;
        }
        // ---- v39：抛物线静态定义图示开关（老文件没有这一位 → 默认关） ----
        if (version >= 39) s.ParabolaShowDefinition = r.ReadByte() != 0;
        // ---- v40：双曲线 P 支位（老文件没有这一位 → 默认 0 = 右/上支） ----
        if (version >= 40) s.HyperbolaFocusPointBranch = r.ReadByte() == 1 ? 1 : 0;

        // ---- v41：初等函数字段（老文件没有 → 保持 NaN / false 默认） ----
        if (version >= 41)
        {
            float fp = r.ReadSingle();
            s.FuncParam = float.IsInfinity(fp) ? float.NaN : fp;
            float fu = r.ReadSingle();
            s.FuncPointU = float.IsInfinity(fu) ? float.NaN : fu;
            byte ff = r.ReadByte();
            s.FuncShowFormula = (ff & 1) != 0;
            s.FuncShowInverse = (ff & 2) != 0;
            s.FuncShowAreaRect = (ff & 4) != 0;
        }

        // ---- v42：初等函数局部单位格距锁定值（老文件没有 → 保持 NaN = 自动） ----
        if (version >= 42)
        {
            float funcUnit = r.ReadSingle();
            s.FuncUnitLocal = float.IsFinite(funcUnit) ? funcUnit : float.NaN;
        }

        // ---- v43：初等函数第二 / 第三参数（老文件没有 → 保持 NaN = 默认） ----
        if (version >= 43)
        {
            float funcB = r.ReadSingle();
            s.FuncParamB = float.IsInfinity(funcB) ? float.NaN : funcB;
            float funcC = r.ReadSingle();
            s.FuncParamC = float.IsInfinity(funcC) ? float.NaN : funcC;
        }

        // ---- v44：通用定义域区间开关 + 左右端点（老文件没有 → 默认 false / NaN / NaN） ----
        if (version >= 44)
        {
            s.FuncShowInterval = r.ReadByte() != 0;
            float ia = r.ReadSingle();
            s.FuncIntervalA = float.IsInfinity(ia) ? float.NaN : ia;
            float ib = r.ReadSingle();
            s.FuncIntervalB = float.IsInfinity(ib) ? float.NaN : ib;
        }

        // ---- v45：三角函数周期数 / 坐标系 X 轴延展 / 阶段 2 四线对比开关 ----
        if (version >= 45)
        {
            s.TrigPeriods = Math.Clamp((int)r.ReadByte(), 1, 3);
            float te = r.ReadSingle();
            s.TrigAxesExtendX = float.IsFinite(te) && te >= 0f ? te : 0f;
            s.FuncShowFourCompare = r.ReadByte() != 0;
        }

        // ---- v46：初等函数四向视野负半宽/半高 + 阶段 C 预留 FuncParamD（老文件保持 NaN 默认） ----
        if (version >= 46)
        {
            float nx = r.ReadSingle();
            s.FuncNegHalfX = float.IsInfinity(nx) ? float.NaN : nx;
            float ny = r.ReadSingle();
            s.FuncNegHalfY = float.IsInfinity(ny) ? float.NaN : ny;
            float pd = r.ReadSingle();
            s.FuncParamD = float.IsInfinity(pd) ? float.NaN : pd;
        }

        // ---- v47：通用动切线开关 + 切点横坐标（老文件保持 false / NaN 默认） ----
        if (version >= 47)
        {
            s.FuncShowTangent = r.ReadByte() != 0;
            float tx = r.ReadSingle();
            s.FuncTangentX = float.IsInfinity(tx) ? float.NaN : tx;
        }

        // ---- v48：仅 CustomFunc 读写表达式字符串；旧文件保持默认 x*exp(x) ----
        if (version >= 48 && s.Kind == StrokeKind.CustomFunc)
        {
            string expr = ReadString(r, 4096);
            s.CustomFuncExpr = string.IsNullOrWhiteSpace(expr)
                ? ElemFuncCustom.DefaultExpression : expr.Trim();
        }

        // ---- v49：通用图像变换；旧文件保持恒等变换 ----
        if (version >= 49 && r.ReadByte() != 0)
        {
            float shiftX = r.ReadSingle();
            float shiftY = r.ReadSingle();
            float scaleX = r.ReadSingle();
            float scaleY = r.ReadSingle();
            byte flipMask = r.ReadByte();
            bool ghost = r.ReadByte() != 0;
            s.SetFuncTransform(shiftX, shiftY, scaleX, scaleY, flipMask, ghost);
        }

        // ---- v50：含参自定义函数参数（仅 CustomFunc 读写；旧文件保持默认 a=1 / Range=5 / Flags=0 / ScanY=NaN） ----
        if (version >= 50 && s.Kind == StrokeKind.CustomFunc)
        {
            float paramA = r.ReadSingle();
            float paramRange = r.ReadSingle();
            byte flags = r.ReadByte();
            float scanY = r.ReadSingle();
            float range = ElemFuncCustom.NormalizeParamRange(paramRange);
            s.CustomFuncParamRange = range;
            s.CustomFuncParamA = float.IsFinite(paramA)
                ? Math.Clamp(paramA, -range, range) : ElemFuncCustom.DefaultParamA;
            s.CustomFuncFlags = (byte)(flags & 0x07);
            s.CustomFuncScanY = float.IsFinite(scanY) ? scanY : float.NaN;
        }

        // ---- v13：抛物线的第二个点**换了含义**，老文件要迁移一次 ----
        //
        //   · v12 及以前：`Points[1]` 是"**张口点**"——它**落在对称轴上**，
        //     旧算法是 `p = 2 × |顶点→张口点|`；
        //   · v13 起：`Points[1]` 是"**曲线经过的一个点**"，`p` 由它反解
        //     （`p = t²/(2s)`，`t` 是它到对称轴的距离）。
        //
        // 不迁移会出事，而且**不会报错**：老那个点正在对称轴上（`t = 0`），
        // 反解的分母里有 `t`，于是张口解不出来、曲线缩到最小值
        // ——用户看到的是"我的抛物线一存一读就瘪了"。
        //
        // 迁移办法：拿**旧的 `p`** 反算一个真的落在曲线上的点换上（取 `u = 1` 那个点，
        // 也就是通径端点：`s = p/2、t = p` → 反解回来**还是这个 p**）。
        // 于是形状一模一样，只是表示法换了一套。
        if (version <= 12 && s.Kind == StrokeKind.Parabola && s.Points.Count >= 2)
        {
            var v = new Vector2(s.Points[0].X, s.Points[0].Y);
            var c = new Vector2(s.Points[1].X, s.Points[1].Y);
            float p = 2f * Vector2.Distance(v, c);                    // 旧算法
            var (dir, perp) = Stroke.ParabolaBasis(s.CurveAxis);      // 朝向上面已经归一过了
            s.SetPoint(1, v + perp * p + dir * (p * 0.5f));
        }

        // ---- v14：双曲线**拆成两套半轴**，老文件要把第三个点补出来 ----
        //
        // v13 及以前：双曲线只有两个控制点（中心 ＋ 外角点），而那个外角点**同时**是
        // "渐近线框"和"曲线半轴"——两者本来就是同一件事（渐近线画到 `±2a、±2b`），
        // 所以"定曲线大小"那一步会顺手把渐近线也改了。
        // 从 v14 起：第二个点专管**渐近线框**（`±A × ±B`，锁定后不动），
        // 第三个点才是"**曲线经过的点**"（半轴由它反解）。
        //
        // 不迁移会出事，而且**不报错**：老对象只有两个点，"曲线经过的点"取不到，
        // 曲线会退化成"顶到框的默认大小"（见 `HyperbolaCurveALocal` 的兜底）——
        // 形状跟你当初画的**不一样**，但看上去仍是一条正常的双曲线，最难查的那一类。
        //
        // 迁移办法（**保住老文件的视觉**）：
        //   · 渐近线框取 `A = 2a、B = 2b` —— 老文件里那两条虚线画的正是 `±(2a, 2b)`，一模一样；
        //   · 曲线经过的点取**曲线上 `u = 1` 处那个点**（`HyperbolaPoint(..., t: 1)`），
        //     反解回来 `a` 恰好还是原来的 `a`（`cosh²1 − sinh²1 = 1`）→ 曲线形状一模一样。
        if (version <= 13 && s.Kind == StrokeKind.Hyperbola && s.Points.Count >= 2)
        {
            var o = new Vector2(s.Points[0].X, s.Points[0].Y);
            var e = new Vector2(s.Points[1].X, s.Points[1].Y);
            float a = MathF.Abs(e.X - o.X), b = MathF.Abs(e.Y - o.Y);
            if (s.Points.Count < 3)
            {
                var q = Stroke.HyperbolaPoint(o, a, b, s.EffectiveAxis, 0, 1f);
                s.AddPoint(q.X, q.Y, 1f, 0);
            }
            s.SetPoint(1, new Vector2(o.X + 2f * a, o.Y + 2f * b));
        }

        // ---- 立体辅助字段复用（2026-12-25，不追加字节、不升版本）----
        // 读盘不改写旧字段：旧 .inkb 的立体 raw 位原样保留，但无 schema 标记时不进入新辅助语义
        // （渲染 / 面板 / 外接范围均按 Solid2Schema 门控）；首次编辑时由 Stroke.PrepareSolid2Edit 归零。

        // 2026-12-03：读回来的 `Bounds` 不能只靠逐点累加——曲线 / 棱柱 / 长方体 /
        // 坐标系的真实几何会伸出控制点外接框（见 RecomputeBounds）。不重算，
        // 收藏贴出来顶部会被裁掉一截（用户报的"顶部消失一部分"）。
        s.RecomputeBounds();
        return s;
    }

    /// <summary>题目配图：和图片对象同一套 BGRA 存储，读回走 AdoptPremultiplied 避免二次预乘。</summary>
    private static void WriteImage(BinaryWriter w, ImageData img)
    {
        w.Write(img.Width);
        w.Write(img.Height);
        w.Write(img.Bgra.Length);
        w.Write(img.Bgra);
    }

    private static ImageData ReadImage(BinaryReader r)
    {
        int w = r.ReadInt32();
        int h = r.ReadInt32();
        if (w <= 0 || h <= 0 || (long)w * h > 16_000_000)
            throw new InvalidDataException($"题目配图尺寸不合理：{w}×{h}。");
        long need = (long)w * h * 4;
        int len = r.ReadInt32();
        if (len != need || len > 64_000_000)
            throw new InvalidDataException($"题目配图像素长度不合理：{len}。");
        var px = r.ReadBytes(len);
        return ImageData.AdoptPremultiplied(w, h, px);
    }

    /// <summary>
    /// 读长度前缀字符串，但**带长度上限**。
    /// 直接用 BinaryReader.ReadString 的话，一个损坏的长度字段会让它试图分配
    /// 几个 G——坏文件不该把程序拖死，只该被拒绝。
    /// </summary>
    private static string ReadString(BinaryReader r, int maxLen = 4096)
    {
        int n = r.Read7BitEncodedInt();
        if (n < 0 || n > maxLen)
            throw new InvalidDataException($"字符串长度不合理：{n}。");
        return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n));
    }
}
