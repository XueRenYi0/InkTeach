// [职责] 统一上下文面板的独立坐标系 2.0 / 智能数轴 / 空间直角坐标系扩展：条目目录、溢出项、标签与悬停提示。
// [测试] --unittest Axis2 / --unittest SpaceCoord2 / --conicpaneltest

namespace InkEngine;

internal static partial class UnifiedShapePanel
{
    // ---- 独立平面坐标系 2.0 ----
    private static readonly ContextItem CoordGridItem =
        new(ContextItemId.CoordGrid, ContextItemKind.Toggle, "网格", IconBtnLogical);
    private static readonly ContextItem CoordTicksItem =
        new(ContextItemId.CoordTicks, ContextItemKind.Toggle, "刻度", IconBtnLogical);
    private static readonly ContextItem Axis2MoreMathItem =
        new(ContextItemId.MoreMath, ContextItemKind.More, "更多", IconBtnLogical);
    private static readonly ContextItem[] CoordinateMath =
    {
        CoordGridItem,
        CoordTicksItem,
        Axis2MoreMathItem,
    };
    private static readonly ContextItemId[] CoordinateOverflow =
    {
        ContextItemId.CoordTickLabels,
        ContextItemId.CoordRefYX,
        ContextItemId.CoordQuadrants,
        ContextItemId.CoordComplex,
    };

    // ---- 智能数轴 ----
    private static readonly ContextItem NumberTicksItem =
        new(ContextItemId.NumberTicks, ContextItemKind.Toggle, "刻度", IconBtnLogical);
    private static readonly ContextItem NumberIntervalItem =
        new(ContextItemId.NumberInterval, ContextItemKind.Toggle, "区间", IconBtnLogical);
    private static readonly ContextItem[] NumberLineMath =
    {
        NumberTicksItem,
        NumberIntervalItem,
        Axis2MoreMathItem,
    };
    private static readonly ContextItemId[] NumberLineOverflow =
    {
        ContextItemId.NumberLeftClosed,
        ContextItemId.NumberRightClosed,
        ContextItemId.NumberModeBounded,
        ContextItemId.NumberModeLeftRay,
        ContextItemId.NumberModeRightRay,
        ContextItemId.NumberTickLabels,
    };

    // ---- 空间直角坐标系（P1 阶段 2）----
    private static readonly ContextItem SpaceLabelsItem =
        new(ContextItemId.SpaceLabels, ContextItemKind.Toggle, "轴标 x/y/z", IconBtnLogical);
    private static readonly ContextItem SpaceXoyPlaneItem =
        new(ContextItemId.SpaceXoyPlane, ContextItemKind.Toggle, "xOy 坐标面", IconBtnLogical);
    private static readonly ContextItem[] SpaceCoordinateMath =
    {
        SpaceLabelsItem,
        SpaceXoyPlaneItem,
        Axis2MoreMathItem,
    };
    private static readonly ContextItemId[] SpaceCoordinateOverflow =
    {
        ContextItemId.SpaceNegAxes,
        ContextItemId.SpaceUnitTicks,
        ContextItemId.SpaceStandard135,
    };

    private static string SpaceToggleLabel(ContextItemId id) => id switch
    {
        ContextItemId.SpaceLabels => "轴标 x/y/z",
        ContextItemId.SpaceXoyPlane => "xOy 坐标面",
        ContextItemId.SpaceNegAxes => "负半轴虚线",
        ContextItemId.SpaceUnitTicks => "单位刻度",
        ContextItemId.SpaceStandard135 => "标准斜二测 135°",
        _ => "",
    };

    /// <summary>悬停提示标题（统一面板主行 / 弹层共用）。</summary>
    public static string TooltipTitle(ContextItemId id) => id switch
    {
        ContextItemId.Collapse => "收起",
        ContextItemId.CoordGrid => "网格",
        ContextItemId.CoordTicks => "刻度",
        ContextItemId.SpaceLabels => "轴标 x/y/z/O",
        ContextItemId.SpaceXoyPlane => "xOy 坐标面",
        ContextItemId.SpaceNegAxes => "负半轴虚线",
        ContextItemId.SpaceUnitTicks => "单位刻度",
        ContextItemId.SpaceStandard135 => "标准斜二测 135°",
        ContextItemId.NumberTicks => "刻度",
        ContextItemId.NumberInterval => "区间",
        ContextItemId.SolidPrismSides => "棱数",
        ContextItemId.SolidTriPresetRegular => "正三棱锥",
        ContextItemId.SolidTriPresetLateralPerp => "侧棱垂底 (PA⊥面)",
        ContextItemId.SolidTriPresetWallCorner => "墙角三棱锥 (两两垂直)",
        ContextItemId.SolidTriPresetSidePerp => "侧面垂底 (面⊥面)",
        ContextItemId.TriangleAltitude => "高线",
        ContextItemId.TriangleCircumcircle => "外接圆",
        ContextItemId.TriangleMedian => "中线与重心",
        ContextItemId.TriangleBisector => "角平分线",
        ContextItemId.TriangleIncircle => "内切圆",
        ContextItemId.TriangleAnnotate => "直角/角度标注",
        ContextItemId.TriangleRegRight => "规整：直角三角形",
        ContextItemId.TriangleRegIsosceles => "规整：等腰三角形",
        ContextItemId.TriangleRegEquilateral => "规整：等边三角形",
        ContextItemId.CircleCenterDiameter => "圆心与直径",
        ContextItemId.CircleTangent => "切线",
        ContextItemId.CircleChord => "弦与垂径",
        ContextItemId.CircleInscribedAngle => "圆周角演示",
        ContextItemId.UnitTrigLines => "三角函数线",
        ContextItemId.UnitUseRadian => "弧度/角度",
        ContextItemId.UnitSpecialAngles => "特殊角刻点",
        ContextItemId.UnitQuadrantSigns => "象限符号",
        ContextItemId.UnitCoordLabel => "点 P 坐标",
        ContextItemId.NormalSigma3 => "3σ 区间",
        ContextItemId.NormalAxis => "对称轴 x=μ",
        ContextItemId.NormalInterval => "区间概率",
        ContextItemId.ConicFocalChord => "焦点弦",
        ContextItemId.VertexLabels => "顶点字母",
        ContextItemId.SaveAsDefault => "设为默认样式",
        ContextItemId.FuncEditExpr => "编辑公式",
        ContextItemId.FuncTransform => "图像变换",
        ContextItemId.MoreMath => "更多",
        ContextItemId.GenericColor => "颜色",
        ContextItemId.GenericCopy => "复制",
        ContextItemId.GenericDelete => "删除",
        ContextItemId.GenericMore => "更多",
        _ => ToggleLabel(id),
    };

    /// <summary>悬停提示补充说明（可为空）。</summary>
    public static string TooltipNote(ContextItemId id) => id switch
    {
        ContextItemId.CoordGrid => "显示/隐藏背景网格；开网格后拖第一象限格点改格距",
        ContextItemId.CoordTicks => "显示/隐藏轴上的短刻度线",
        ContextItemId.CoordTickLabels => "在刻度旁标注整数（过密时自动跳标）",
        ContextItemId.CoordRefYX => "经过原点斜率为 1 的淡灰虚线参照线",
        ContextItemId.CoordQuadrants => "四角淡色标注 Ⅰ / Ⅱ / Ⅲ / Ⅳ",
        ContextItemId.CoordComplex => "轴标签改为 Re / Im，适合复数教学",
        ContextItemId.SpaceLabels => "在三个箭头外侧标 x / y / z 与原点 O（缩略图不画）",
        ContextItemId.SpaceXoyPlane => "在 x 轴与 y 轴张成的平行四边形内铺极淡底色与 3×3 稀疏网格",
        ContextItemId.SpaceNegAxes => "沿 −x / −y / −z 反向延展约 40% 长度的淡虚线",
        ContextItemId.SpaceUnitTicks => "按当前轴长在 x / y / z 正半轴上自动画均匀轻巧短刻度",
        ContextItemId.SpaceStandard135 => "一键规整为人教版标准右手斜二测：y 右 / z 上 / x 左下 135°（0.65×），一步撤销",
        ContextItemId.NumberTicks => "显示/隐藏数轴上的短竖刻度线",
        ContextItemId.NumberInterval => "在数轴上方画区间图形，可拖端点并吸附 0.5",
        ContextItemId.NumberLeftClosed => "勾选 = 左端实心 ●（闭），取消 = 空心 ○（开）",
        ContextItemId.NumberRightClosed => "勾选 = 右端实心 ●（闭），取消 = 空心 ○（开）",
        ContextItemId.NumberModeBounded => "有界区间 [a, b]",
        ContextItemId.NumberModeLeftRay => "向左射线 (-∞, a]",
        ContextItemId.NumberModeRightRay => "向右射线 [b, +∞)",
        ContextItemId.NumberTickLabels => "在刻度旁标注整数（过密时自动跳标）",
        ContextItemId.SolidPrismSides => "切换底面边数 3 / 4 / 5 / 6（一步撤销）",
        ContextItemId.SolidHeight => "顶心 / 顶点到底面的垂线（虚线）＋ 垂足实心点与直角符",
        ContextItemId.SolidBaseDiag => "底面中心点与底面对角线（偶数边）或底心连线（奇数边）",
        ContextItemId.SolidCircumsphere => "估算外接球球心与最小外接圆，画淡灰虚线轮廓",
        ContextItemId.SolidBodyDiagonal => "两条体对角线（虚线）并标出体心实心点",
        ContextItemId.SolidFaceDiagonal => "底面与侧面的经典面对角线（讲异面直线 / 线面角）",
        ContextItemId.SolidEdgeMidpoints => "12 条棱中点轻巧小圆点提示（同时也是吸附锚点）",
        ContextItemId.SolidAxialSection => "用淡色半透明填充轴截面（矩形 / 三角形 / 梯形）",
        ContextItemId.SolidSectionCircle => "球内截面圆、球心 O、截面圆心 O₁ 与 R² = r² + d²",
        ContextItemId.SolidLateralNet => "在立体右侧贴合右母线展开侧面：圆锥扇形、圆台扇环（可拖外弧端点调圆心角），圆柱保持矩形，标注 2πr 与母线 l",
        ContextItemId.SolidCuboidRegularize => "规整为正方体比例（宽 = 高，深度 = 0.35 × 宽，一步撤销）",
        ContextItemId.SolidViewStandard => "标准斜二测视角（老画法）",
        ContextItemId.SolidViewLeft => "偏左视角：纵深轴向左倾，左侧面可见",
        ContextItemId.SolidViewRight => "偏右视角：纵深轴更长，右侧面更开阔",
        ContextItemId.SolidTriPresetRegular => "还原标准正三棱锥：底面正三角形、顶点在底心正上方（回到 3 点标准模式，一步撤销）",
        ContextItemId.SolidTriPresetLateralPerp => "侧棱垂底：底面 ABC 斜二测三角形，顶点 P 在 A 正上方，PA⊥底面（一步撤销）",
        ContextItemId.SolidTriPresetWallCorner => "墙角三棱锥：O 为墙角，三条棱两两垂直按斜二测张开，内部棱自动虚线（一步撤销）",
        ContextItemId.SolidTriPresetSidePerp => "侧面垂底：顶点 P 在底面后边中点正上方，适合讲面面垂直（一步撤销）",
        ContextItemId.TriangleAltitude => "三条高线（钝角时延长对边虚线）：垂足白边实心点 + 直角小方框，并标垂心 H",
        ContextItemId.TriangleCircumcircle => "外心 O 与淡色细虚线外接圆（钝角三角形圆心在形外也完整显示）",
        ContextItemId.TriangleMedian => "三条中线（淡虚线）、重心 G 与三边中点",
        ContextItemId.TriangleBisector => "三条内角平分线至对边并标出内心 I",
        ContextItemId.TriangleIncircle => "内心 I 与淡色细虚线内切圆",
        ContextItemId.TriangleAnnotate => "约 90° 内角自动画直角小方框；其余标角度读数与三边长度比",
        ContextItemId.TriangleRegRight => "把最接近 90° 的内角（顶角或底角）规整为恰好直角，保持底边稳定（一步撤销）",
        ContextItemId.TriangleRegIsosceles => "规整为等腰三角形：AB = AC，顶点落在底边中垂线上（一步撤销）",
        ContextItemId.TriangleRegEquilateral => "规整为等边三角形：三边等长，底边位置保持稳定（一步撤销）",
        ContextItemId.CircleCenterDiameter => "标出圆心 O（白边实心点 + O）与一条水平直径淡虚线并标 d",
        ContextItemId.CircleTangent => "圆周上挂切点 P（可拖，吸附 15° 倍数）：过 P 画暖橙切线、半径 OP 虚线与直角符",
        ContextItemId.CircleChord => "水平弦 AB + 弦心距 OM 垂线（直角符）+ 半径 OA/OB，可上下拖 M 演示 R² = d² + (L/2)²",
        ContextItemId.CircleInscribedAngle => "固定底弧 AB，上半圆可拖 P：实时显示圆心角 ∠AOB 与圆周角 ∠APB，恒为一半",
        ContextItemId.UnitTrigLines => "显示正弦线 MP（红）· 余弦线 OM（蓝）· 正切线 AT（绿，|tan|>2.8 自动截断淡出）",
        ContextItemId.UnitUseRadian => "在角度制（°）与弧度制（π 分数）之间切换角度弧标注",
        ContextItemId.UnitSpecialAngles => "在圆周上轻巧标出 12 个特殊角（30° 整数倍）小点",
        ContextItemId.UnitQuadrantSigns => "四角淡色标注口诀：一全正 / 二正弦 / 三正切 / 四余弦",
        ContextItemId.UnitCoordLabel => "在动点 P 旁标注坐标 P(cosα, sinα)，特殊角用精确根式",
        ContextItemId.NormalSigma3 => "三层递进半透明填充 [μ±σ] / [μ±2σ] / [μ±3σ]，标注 68.3% / 95.4% / 99.7%",
        ContextItemId.NormalAxis => "画虚线对称轴 x = μ 并标注数值",
        ContextItemId.NormalInterval => "在 [x₁, x₂] 下方填充阴影并用精确误差函数标注概率 P(a ≤ X ≤ b)",
        ContextItemId.ConicFocalChord => "过焦点作倾角 θ 的弦 AB，标中点 M 与 OM 虚线（点差法）；可拖 A 处手柄旋转，自动吸附 30°/45°/60°/90°（通径）/120°/135°/150°",
        ContextItemId.VertexLabels => "在顶点外侧标教材字母：三角形 A/B/C、长方体 A–D 与 A₁–D₁、棱锥 P 与底面字母、棱柱/棱台上下底、圆/球 O（随图形实时联动）",
        ContextItemId.SaveAsDefault => "把当前所有显示开关记为同种新图形的默认样式；全部关闭时点击恢复极简默认",
        ContextItemId.FuncEditExpr => "编辑函数表达式：支持 + - * / ^、sin/cos/tan/exp/ln/log/abs/sqrt/pi/e；内置 5 个高三导数母图一键填充，确认后一步撤销",
        ContextItemId.FuncTransform => "翻折对称 / 左右上下平移 / 横纵伸缩 / |f(x)| 与 f(|x|)：带原图淡灰虚线对照，所有点击一步撤销",
        ContextItemId.FuncDerivative => "虚线叠加导函数 y = f'(x)，直观看到极值点处 f'(x) = 0",
        ContextItemId.FuncCriticalPoints => "自动扫描并标注零点 / 极大 / 极小 / y 截距，极值点向 x 轴作垂直投影",
        ContextItemId.FuncScanLine => "水平穿线 y = m：右端手柄可拖动并自动吸附极值相切临界值，实时播报交点个数",
        _ => "",
    };
}
