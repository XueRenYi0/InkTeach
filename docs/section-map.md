# 段落地图（自动生成，勿手改）

> 生成：2027-01-02 ／ 脚本：`tools/gen-section-map.ps1` ／ 只列 >= 600 行的文件。
> 用法：``Read`` 大文件前先在这里找段落标题，再只读那一段（行号漂移后重跑脚本即可）。

## src/InkEngine/Ai/AiCard.cs（2,652 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `internal sealed class TextBoxQuestion` |
| 30 | `internal enum TextBoxRole` |
| 47 | `internal sealed class TextBoxColorSpan` |
| 54 | `internal sealed class TextBoxData` |
| 484 | `internal enum TextBoxLineKind` |
| 497 | `internal enum TextBoxInk` |
| 506 | `internal sealed class TextBoxLine` |
| 530 | `internal sealed class TextBoxRun` |
| 550 | `internal static class TextBoxLayout` |
| 1450 | `public partial class InkEngine` |
| 1456 | `private sealed class AiPlotDone` |
| 1646 | `private sealed class ImageCardDone` |
| 1974 | `private sealed class AiTeachingDone` |
| 2201 | `private sealed class CardAnswersDone` |

| 行 | 段落 |
| --- | --- |
| 1644 | 图片 → 题卡（2026-11-10） |
| 1972 | 阶段 4：一键变式题 / 分步讲题与找错（后台异步 + 一步撤销） |
| 2199 | 卡上「生成答案」（按需，默认不跑） |
| 2409 | 命中 / 拖动 |

## src/InkEngine/Classroom/Classroom.cs（1,476 行）

| 行 | 顶层类型 |
| --- | --- |
| 9 | `internal enum TimerZone` |
| 32 | `internal static class WinScale` |
| 82 | `internal static class TimerWin` |
| 488 | `internal sealed class TimerCard : IClassroomCard` |
| 502 | `private struct Run` |
| 1375 | `public partial class InkEngine : IClassroomHost` |

| 行 | 段落 |
| --- | --- |
| 120 | 版式常量（相对卡片左上角；数字后面那行是"凭什么这么定"） |
| 139 | 暂停统计（秒表） |
| 210 | 主区（环 + 数字 + 说明） |
| 235 | 秒表暂停统计 |
| 309 | 底部主按钮（带文字） |
| 348 | 改时长态 |
| 387 | 最小化态 |
| 444 | 文本格式（纯函数） |
| 1111 | 计时窗指针 |
| 1335 | 计时窗接输入小窗（穿透时） |
| 1347 | 自检钩子（开发期用） |
| 1390 | 两张课堂卡片共用的接输入小窗 |

## src/InkEngine/Classroom/ClassroomDraw.cs（721 行）

| 行 | 顶层类型 |
| --- | --- |
| 25 | `internal sealed partial class OverlayWindow` |

| 行 | 段落 |
| --- | --- |
| 80 | 通用小工具（卡片 / 按钮 / 名牌 / 环） |
| 163 | 计时窗 |
| 194 | 顶栏：左边分段（凹槽 + 选中药丸） |
| 224 | 顶栏：右上角三个窗口钮（收起 / 全屏 / 关闭） |
| 358 | 左栏：总时长 + 关键统计 |
| 401 | 右栏：分段表 |
| 479 | 点名窗 |
| 495 | 顶栏：右上角一个 ✕ |
| 500 | 名牌区 |
| 522 | 控制行：人数步进（左）＋ 抽奖（右） |
| 536 | 信息行：不重复池 |
| 541 | 底行：名单 / 学号范围 |
| 567 | 绘制小工具 |

## src/InkEngine/Classroom/NoiseMeterLogic.cs（789 行）

| 行 | 顶层类型 |
| --- | --- |
| 7 | `internal enum NoiseZone { Quiet = 0, Caution = 1, Alert = 2 }` |
| 8 | `internal enum NoisePreset { SelfStudy = 0, Exam = 1, Discussion = 2, Custom = 3 }` |
| 9 | `internal enum NoiseEffectStyle { None = 0, ThreeFlowers = 1, FiveElements = 2 }` |
| 10 | `internal enum NoiseDrainLevel { Mild = 0, Standard = 1, Strict = 2 }` |
| 11 | `internal enum NoiseScheduleMode { ManualCycle = 0, DailySchedule = 1 }` |
| 12 | `internal enum NoiseSessionPhase { Studying = 0, Break = 1 }` |
| 13 | `internal enum NoiseWallpaperTheme { MathCosmos = 0, PoetryInk = 1, XianxiaScroll = 2, MinimalAurora = 3 }` |
| 15 | `internal sealed class NoiseMeterConfig` |
| 144 | `internal sealed class NoiseMeterLogic` |

## src/InkEngine/Classroom/NoiseMeterRender.cs（661 行）

| 行 | 顶层类型 |
| --- | --- |
| 14 | `internal sealed class NoiseMeterRender : IDisposable` |

| 行 | 段落 |
| --- | --- |
| 137 | 渲染入口 |
| 159 | 角落分贝徽章 |

## src/InkEngine/Classroom/NoiseMeterSession.cs（788 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal sealed class NoiseMeterSession : IDisposable` |

## src/InkEngine/Classroom/NoiseMeterWallpaper.cs（779 行）

| 行 | 顶层类型 |
| --- | --- |
| 24 | `internal sealed class NoiseMeterWallpaper : IDisposable` |

| 行 | 段落 |
| --- | --- |
| 116 | 右下角 4 钮底栏布局与命中 |
| 142 | 离屏背景位图缓存（必须在 BeginDraw 之前调用） |
| 198 | 动态前景绘制 |
| 335 | 4 套纯矢量离屏背景 |
| 470 | 数海星穹 |
| 566 | 墨韵青绿 |
| 624 | 丹青修仙 |
| 714 | 墨黑极光 |
| 723 | 穿透态底栏接输入小窗（WS_EX_NOACTIVATE） |

## src/InkEngine/Classroom/NoiseSoundSynth.cs（641 行）

| 行 | 顶层类型 |
| --- | --- |
| 10 | `internal static class NoiseSoundSynth` |

| 行 | 段落 |
| --- | --- |
| 54 | 统一协调与 NativeAOT 安全异步播放 |
| 133 | 四组立体声电影级音效编排（轻量缓存） |
| 303 | 六大物理与电影级 DSP 发声器 |
| 534 | 立体声仙山大殿混响（4-Comb + 2-Allpass）与 44.1kHz Stereo WAV 封装 |

## src/InkEngine/Classroom/RollCall.cs（718 行）

| 行 | 顶层类型 |
| --- | --- |
| 7 | `internal enum RollZone` |
| 29 | `internal static class RollWin` |
| 281 | `internal sealed class RollCard : IClassroomCard` |

| 行 | 段落 |
| --- | --- |
| 58 | 名牌区 |
| 176 | 控制行（人数步进 + 抽奖） |
| 195 | 信息行（不重复池） |
| 206 | 顶栏 / 底行 |
| 228 | 无名单时的学号范围 |
| 661 | 点名名单（Names.txt） |
| 699 | 自检钩子（开发期用） |

## src/InkEngine/Core/Engine.cs（3,492 行）

| 行 | 顶层类型 |
| --- | --- |
| 20 | `public enum SelectMode` |
| 28 | `internal enum PassThroughMode` |
| 45 | `public partial class InkEngine` |
| 683 | `internal enum CaptureDrag { None, Move, L, R, T, B, TL, TR, BL, BR }` |
| 2708 | `internal enum VertexReadoutKind` |
| 2904 | `internal enum AlignSnapKind` |
| 2913 | `private enum AlignLineRole` |
| 2920 | `private struct AlignAxisCandidate` |
| 3025 | `private enum FrameDrive` |

| 行 | 段落 |
| --- | --- |
| 47 | document / interaction state |
| 147 | 自动存档（崩溃恢复） |
| 197 | 板书历史（**白板槽**的快照；见 BoardHistory，2026-10-14 加、10-16 改槽） |
| 362 | 历史清理（墨迹 B）：启动后**首个空闲帧**做一次 |
| 502 | 动态橡皮（8.3.4 起；8.3.6 换形状；8.3.7 定窗口与门槛） |
| 756 | 白板底纹（方格 / 横线） |
| 823 | 「非课件时工具栏」（沿用 "barOnlyPpt" 落盘键，默认 Off） |
| 1395 | 选择手势（框选工具 = 选择工具） |
| 1511 | 停顿成型（手写一笔停一下 → 变成图形）。规格与实测数据见 计划-图形工具.md §四十二。 |
| 1561 | armed（幽灵期）"按住拖动"的两件事（**只给直线用**，见 ArmedStrokeMove） |
| 1639 | `--clean N`：入笔前的净化 |
| 1654 | 湿墨档位（2026-10-13 新增；2026-10-15 精简为两档：应用湿墨层撤除） |
| 1728 | 自绘预测尾（2026-10-15 接入：线性预测，Chromium 同族） |
| 1816 | 长度限速（在"像素"上做，治"跳跃的笔头"） |
| 2078 | 文档缩放（只缩文档，50/75/100/125/150/200/300） |
| 2435 | 交互矢量图的参数滑杆（v2.1） |
| 2483 | 图形定义元素编辑（直线 / 箭头 / 圆 / 椭圆）：和"拖对象"同一条快路 |
| 2893 | 对象吸附（2026-10-18） |
| 3051 | 压感采集与笔迹预测（实现见 Input/PenInput.cs、Prediction/InkPredictorLinear.cs） |
| 3074 | 书写期间的分配 / GC 仪表（低配机排查用） |
| 3159 | perf accounting |
| 3172 | 界面接入口 |
| 3195 | 工具带色位 / 最近颜色（2026-10-23 起；2026-10-28 扩成 8 个可改色位） |
| 3226 | 荧光笔的 8 个色位 / 5 档浓度（2026-12-09：5→8） |
| 3250 | 面板的"接输入小窗"（方案 B，见 计划-底层对接界面.md 4.1） |
| 3338 | 延时探针（见 Latency.cs） |

## src/InkEngine/Core/Engine.Host.cs（4,407 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 19 | Startup |
| 265 | 委托墨迹轨迹（笔 / 鼠标 / 触摸都喂） |
| 275 | 湿墨档位（0..1） |
| 315 | 笔迹预测：三档收口（2026-10-15） |
| 321 | 书写期间的 GC 低延迟档 |
| 334 | 压感 → 粗细 |
| 377 | 用户开关：压感粗细（2026-10-01，「更多 → 设置 → 书写」） |
| 387 | 精细笔迹（2026-10-07 加开关；**2026-10-09 晚用户定：开关撤掉、常开**） |
| 396 | 模拟压力与笔锋：**已全部停用**（2026-10-05，代码保留） |
| 406 | 收笔笔锋（速度尖尾，仿 ClassIn） |
| 426 | 中心线曲线化（过点 Catmull-Rom ＋ 角点保护） |
| 451 | 笔迹运动模型（2026-10-03 对照台 → 2026-10-05 收敛） |
| 583 | D1：亚像素输入（默认开；`--nohimetric` 退回 D0 对照） |
| 592 | 呈现节奏 |
| 721 | 荧光笔的 8 个色位 + 5 档浓度（旧配置 5 个会自动补后 3 个默认） |
| 1195 | 原始输入"被哪道门挡住的"分项计数（诊断，2026-10-07 加） |
| 1210 | "到底有没有中间点可捞"的自适应判据（2026-10-07 加） |
| 1716 | 放映期间的"临时全局热键"（2026-09-30 用户定方案①） |
| 1847 | 桌面批注导航键（独立 id 段 121–124：↑ ↓ PageUp PageDown） |
| 1906 | 定格（钉住笔迹）期间的"临时全局热键"（独立 id 段 141 起） |
| 2096 | Message loop |
| 2457 | 文档高清补丁：每帧同步一次（由引擎挑驱动窗口） |
| 3093 | Window procedure |

## src/InkEngine/Core/Engine.Selection.cs（796 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 18 | 选择手势（框选工具 = 选择工具） |
| 20 | ---- 拖动期收装饰（方案 A）与拖动预览（方案 B） |
| 22 | 拖动期收装饰（方案 A）与拖动预览（方案 B） |

## src/InkEngine/Core/Engine.Selection.Gesture.cs（1,906 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |
| 258 | `private enum AutoSelZone` |

| 行 | 段落 |
| --- | --- |
| 1723 | M3 含参自定义函数参数滑块（副行点击 / 拖动 / 往复动画） |

## src/InkEngine/Core/Engine.Selection.Vertex.cs（2,318 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 19 | 图形端点编辑：起手 / 每帧 / 提交 |
| 681 | 四个轴端：**只改自己那一截**（2026-11-03） |
| 754 | 格距手柄（第 6 颗，开网格才有） |
| 834 | 全系立体几何专属手柄（2026-12-25）：纯算式在模型层，这里只把结果拷进预览点表 |
| 2119 | 全系立体几何专属手柄的实时胶囊读数 |

## src/InkEngine/Core/Engine.SelectionBar.cs（776 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |
| 639 | `internal enum AiMenuKind { PlotOnly, Hand, Image }` |

| 行 | 段落 |
| --- | --- |
| 19 | 操作条（九格）+ 浮动面板 + 提示条：状态与动作 |
| 420 | 自定义取色板（8.2.0：色相条 + 饱和度/明度方块 + 当前色预览） |

## src/InkEngine/Core/InkFile.cs（605 行）

| 行 | 顶层类型 |
| --- | --- |
| 18 | `internal static class InkFileStore` |
| 83 | `internal sealed class InkOpenJob` |
| 109 | `internal sealed class InkOpenGate` |
| 131 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 307 | **异步"打开墨迹"**（2026-11-16）：大 .inkb 不再把界面卡死。 |
| 561 | 「保存…」/「打开…」——2026-10-16 合并入口（原「保存墨迹」＋「保存图片」、 |

## src/InkEngine/Core/InkSerializer.cs（1,204 行）

| 行 | 顶层类型 |
| --- | --- |
| 10 | `internal enum BlockKind : byte` |
| 19 | `internal struct CanvasBlock` |
| 49 | `internal static class InkSerializer` |

| 行 | 段落 |
| --- | --- |
| 263 | 画布块 |
| 388 | v2：图像像素 |
| 403 | v4：擦除区间表 |
| 412 | v5：锁定标记 |
| 415 | v8：线型 |
| 421 | v9：坐标系网格 |
| 424 | v10：这一笔有没有真实压感（见 Stroke.HasPressure） |
| 428 | v11：曲线的朝向（见 Stroke.CurveAxis） |
| 434 | v12：双曲线画不画那两条虚线渐近线（见 Stroke.ShowAsymptotes） |
| 438 | v17：棱柱底面几边形（见 Stroke.PrismSides） |
| 442 | v23：椭圆（带焦点）的两个字段（见 Stroke.FocusTriangle / FocusPointU） |
| 450 | v24：坐标系网格的格距（见 Stroke.AxisGridStep） |
| 456 | v25 / v26：文本框内容（只有 Kind == TextBox 才写；其它对象一个字节都不加） |
| 520 | v34：交互矢量图（只有 Kind == Figure 才写） |
| 525 | v36：精确折线标记（见 Stroke.ExactPolyline） |
| 529 | v37：三件圆锥曲线试点的对象属性 |
| 536 | v38：抛物线静态动点 P 的参数 u（NaN 写出去也是合法 float，读回保留 NaN） |
| 539 | v39：抛物线静态定义图示开关（焦点 / 准线 / PF / PD / PF = PD） |
| 542 | v40：双曲线焦点三角形 P 在哪一支（0 右/上，1 左/下） |
| 545 | v41：初等函数字段（NaN 位模式原样写；flags 三位） |
| 554 | v42：初等函数局部单位格距锁定值（NaN 位模式原样写；旧文件读入默认 NaN） |
| 557 | v43：初等函数第二 / 第三参数 FuncParamB / FuncParamC（NaN 位模式原样写） |
| 561 | v44：通用定义域区间开关 + 左右端点（NaN 位模式原样写） |
| 566 | v45：三角函数周期数 + 坐标系 X 轴延展 + 阶段 2 四线对比预留开关 |
| 572 | v46：初等函数四向视野负半宽/半高 + 阶段 C 预留纵向平移 FuncParamD（NaN 原样写） |
| 577 | v47：通用动切线开关 + 切点横坐标 FuncTangentX（NaN 原样写） |
| 581 | v48：自定义函数表达式字符串（只有 CustomFunc 写，其它笔画零额外字节） |
| 590 | v49：通用图像变换（1 字节标志；有变换时再写 4 float + mask + ghost） |
| 603 | v50：含参函数参数（仅 CustomFunc 写，其它笔画零额外字节，合计 13 字节） |
| 768 | v5：锁定标记（老文件没有这一位，一律"不锁"） |
| 771 | v8：线型（老文件没有这一位，一律"实线"） |
| 779 | v9：坐标系网格（老文件没有这一位，一律"不要网格"） |
| 782 | v10：这一笔有没有真实压感（老文件没有这一位，一律"没有" = 等宽描边） |
| 785 | v11：曲线的朝向（老文件没有这一位，读进来就是字段默认值 0） |
| 801 | v12：渐近线开关（老文件没有这一位，一律"画"） |
| 805 | v17：棱柱底面几边形（老文件没有这一位，一律四棱柱） |
| 814 | v23：椭圆（带焦点）的"画不画焦点三角形" ＋ "P 的参数角" |
| 823 | v24：坐标系网格的**格距**（见 Stroke.AxisGridStep） |
| 834 | v25 / v26：文本框内容（只有 Kind == TextBox 才有） |
| 973 | v34：交互矢量图 |
| 980 | v36：精确折线标记（老文件没有这一位，一律 false = 普通手写笔迹） |
| 983 | v37：三件圆锥曲线试点字段（老文件没有，保持字段默认值） |
| 993 | v38：抛物线静态动点 P 的参数 u（老文件没有这一位 → 保持 NaN = 默认位置） |
| 999 | v39：抛物线静态定义图示开关（老文件没有这一位 → 默认关） |
| 1001 | v40：双曲线 P 支位（老文件没有这一位 → 默认 0 = 右/上支） |
| 1004 | v41：初等函数字段（老文件没有 → 保持 NaN / false 默认） |
| 1017 | v42：初等函数局部单位格距锁定值（老文件没有 → 保持 NaN = 自动） |
| 1024 | v43：初等函数第二 / 第三参数（老文件没有 → 保持 NaN = 默认） |
| 1033 | v44：通用定义域区间开关 + 左右端点（老文件没有 → 默认 false / NaN / NaN） |
| 1043 | v45：三角函数周期数 / 坐标系 X 轴延展 / 阶段 2 四线对比开关 |
| 1052 | v46：初等函数四向视野负半宽/半高 + 阶段 C 预留 FuncParamD（老文件保持 NaN 默认） |
| 1063 | v47：通用动切线开关 + 切点横坐标（老文件保持 false / NaN 默认） |
| 1071 | v48：仅 CustomFunc 读写表达式字符串；旧文件保持默认 x*exp(x) |
| 1079 | v49：通用图像变换；旧文件保持恒等变换 |
| 1091 | v50：含参自定义函数参数（仅 CustomFunc 读写；旧文件保持默认 a=1 / Range=5 / Flags=0 / ScanY=NaN） |
| 1106 | v13：抛物线的第二个点**换了含义**，老文件要迁移一次 |
| 1129 | v14：双曲线**拆成两套半轴**，老文件要把第三个点补出来 |
| 1158 | 立体辅助字段复用（2026-12-25，不追加字节、不升版本） |

## src/InkEngine/Core/Model.EditActions.cs（1,630 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal abstract class EditAction` |
| 47 | `internal static class EditRegion` |
| 57 | `internal sealed class AddStrokesAction : EditAction` |
| 79 | `internal sealed class DwellShapeAction : EditAction` |
| 124 | `internal sealed class CompoundAction : EditAction` |
| 154 | `internal sealed class RemoveStrokesAction : EditAction` |
| 175 | `internal sealed class EraseIntervalsAction : EditAction` |
| 177 | `internal sealed class Item` |
| 285 | `internal sealed class SplitErasedAction : EditAction` |
| 287 | `internal sealed class Item` |
| 352 | `internal sealed class ClearAction : EditAction` |
| 387 | `internal sealed class ClearSlidesAction : EditAction` |
| 431 | `internal sealed class SetStrokePropAction : EditAction` |
| 433 | `public enum Prop { Color, Width, Lock, Dash, Grid }` |
| 610 | `internal sealed class ReplaceImageAction : EditAction` |
| 638 | `internal sealed class ReorderStrokesAction : EditAction` |
| 683 | `internal sealed class TransformObjectsAction : EditAction` |
| 767 | `internal sealed class GlyphEraseAction : EditAction` |
| 802 | `internal sealed class SetStrokeGeometryAction : EditAction` |
| 1032 | `internal sealed class SetFigureParamsAction : EditAction` |
| 1066 | `internal sealed class SetCustomFuncExprAction : EditAction` |
| 1109 | `internal sealed class SetCustomFuncParamAction : EditAction` |
| 1163 | `internal sealed class SetFuncTransformAction : EditAction` |
| 1235 | `internal sealed class SetConicPropAction : EditAction` |
| 1237 | `public enum Prop` |
| 1477 | `internal sealed class SetCuboidRegularizeAction : EditAction` |
| 1535 | `internal sealed class SetSpaceCoordStandard135Action : EditAction` |
| 1594 | `internal sealed class SetConicGeometryAction : EditAction` |

## src/InkEngine/Core/Model.InkDocument.cs（2,200 行）

| 行 | 顶层类型 |
| --- | --- |
| 22 | `internal sealed class PageSlot` |
| 32 | `internal sealed class InkDocument` |

| 行 | 段落 |
| --- | --- |
| 34 | 页（每页一套内容） |
| 185 | 页（每页一套内容） |
| 422 | mutation primitives (no history; the actions below drive these) |
| 525 | user operations |
| 1789 | 属性编辑（颜色 / 粗细 / 锁定）与层级 |

## src/InkEngine/Core/Model.Stroke.cs（1,255 行）

| 行 | 顶层类型 |
| --- | --- |
| 13 | `internal sealed partial class Stroke` |
| 505 | `public sealed class InkPiece` |

| 行 | 段落 |
| --- | --- |
| 635 | 圆：轮廓 ＋ **圆心点**（墨迹本身，见 Overlay.DrawShapeCenterInk） |
| 648 | 椭圆（带焦点）：椭圆本体 ＋ 焦点三角形 ＋ 两个焦点小圆 ＋ 局部坐标系 |
| 656 | 圆柱 / 圆锥 / 圆台 / 球：可见的几笔 ＋ 被挡住的那半圈（细虚线） |
| 666 | 长方体：九条看得见的棱 ＋ 三条被挡住的棱（细虚线） |
| 673 | 棱柱 / 棱锥 / 棱台：看得见的棱 ＋ 被挡住的（细虚线）——实虚由通用判据分 |
| 683 | 四面体：六条棱，全实线 |
| 689 | 坐标系 / 数轴 / 空间坐标系：轴线 ＋ 箭头（＋ 网格） |
| 697 | 双曲线：两支 ＋（焦点三角形开时）焦点三角形/焦点 ＋ 渐近线 ＋ 局部坐标系 |
| 703 | 抛物线：曲线 ＋（焦点开时）焦点小圆点 ＋ 准线虚线 ＋ 局部坐标系 |
| 709 | 初等函数 / 三角函数：曲线各支 ＋ 定点 ＋ 辅助虚线（渐近线/对称轴/反函数/面积矩形）＋ 坐标系 |
| 728 | 其余（直线 / 箭头 / 矩形 / 椭圆 / 圆 / 三角形 / 平行四边形 / |

## src/InkEngine/Core/Model.Stroke.Curves.cs（1,831 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal sealed partial class Stroke` |

| 行 | 段落 |
| --- | --- |
| 13 | 坐标系 / 数轴（2026-09-19 第三批） |
| 257 | 2026-12-25 P1 阶段 2：空间直角坐标系装饰/建系（沿用 v47 字节布局，不追加字节） |
| 417 | 四种曲线（2026-09-20 第四批）：抛物线 / 双曲线 / 正弦 / 余弦 |
| 1091 | 阶段 4 演示态（纯运行态，不存档、不克隆、不进撤销） |
| 1103 | 演示态手动拖 P 的「亲手描曲线」（2026-12-23；纯运行态） |

## src/InkEngine/Core/Model.Stroke.Solid2.cs（1,612 行）

| 行 | 顶层类型 |
| --- | --- |
| 10 | `internal sealed partial class Stroke` |
| 469 | `internal enum TriPyramidPreset` |
| 1362 | `internal struct SolidLateralNetLocal` |
| 1395 | `internal static class Solid2Math` |

| 行 | 段落 |
| --- | --- |
| 12 | 2026-12-25 P1 阶段 1：全系立体几何统一上下文面板（默认干净、辅助全关） |
| 38 | 立体专属控制点的持久字段复用（复用 FuncParam，不升存档版本） |
| 120 | 语义化开关属性（按族映射到上述复用字段） |
| 270 | 长方体（Cuboid） |
| 613 | 棱柱 / 棱锥 / 棱台（Prism / Pyramid / Frustum） |
| 692 | 圆柱 / 圆锥 / 圆台 / 球（旋转体） |
| 1055 | 全系立体专属几何控制点（位置 + 拖动纯算式；渲染与拖动共用） |
| 1265 | 辅助几何局部外接（进脏区 / 擦除 / 导出范围，不进选中框） |

## src/InkEngine/Core/Model.Stroke.Solids.cs（1,025 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal sealed partial class Stroke` |

| 行 | 段落 |
| --- | --- |
| 13 | 立体图形（2026-09-20 第五批：照 InkClass 的 case 6/7 搬过来） |
| 118 | 长方体（两笔：正面矩形 → 深度） |
| 245 | 四面体（两笔：底面三角形 → 顶点） |
| 269 | 棱柱 / 棱锥 / 棱台（两笔：底面正 n 边形 → 顶上那个中心） |

## src/InkEngine/Core/Model.Stroke.Tangent.cs（3,325 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal sealed partial class Stroke` |
| 500 | `public enum GeoLayer { Main, Aux, Light, Grid }` |

| 行 | 段落 |
| --- | --- |
| 13 | **正切 y = tan x**（2026-09-20 第十五批） |
| 2073 | 空间坐标系：三根从原点出发的轴（抬笔分段，避免连出假线） |
| 2110 | 初等函数两批：各支独立（抬笔标记分隔，绝不跨渐近线连线）＋ 定点小圆 |
| 2700 | 书写中：超长单笔的分段增量几何缓存（2026-11-25） |
| 3052 | 空间直角坐标系：原点 → 三个正半轴端点，各带一个箭头 |
| 3076 | 数轴：一条水平线 + 右端一个箭头 |
| 3085 | 坐标系：十字轴 + 两个箭头 |

## src/InkEngine/Core/Model.Types.cs（995 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `public enum Tool` |
| 338 | `public struct RectF` |
| 385 | `internal sealed class DirtyRegion` |
| 464 | `internal enum StrokeKind` |
| 864 | `public enum CurveAxis` |
| 896 | `public enum StrokeDash` |
| 947 | `internal static class PressureWidth` |
| 989 | `internal struct InkPoint` |

## src/InkEngine/Core/Selection.cs（4,439 行）

| 行 | 顶层类型 |
| --- | --- |
| 10 | `internal enum SelHandle` |
| 93 | `internal enum ShapeHandle` |
| 221 | `internal enum SelBarButton` |
| 282 | `public enum SelBarSurface` |
| 302 | `internal enum ShapeSnapKind` |
| 356 | `internal enum SelPanel` |
| 392 | `internal struct SelectionFrame` |
| 450 | `internal static class SelectionHandles` |
| 3614 | `internal enum PickPart` |
| 4069 | `internal enum PanelPart` |

| 行 | 段落 |
| --- | --- |
| 619 | 立体几何四角等比缩放柄：与几何控制点（顶点 / 棱角）错开 |
| 761 | 直线 / 箭头：两个端点手柄 |
| 790 | 图形的**定义元素**手柄（直线 / 箭头 / 圆 / 椭圆） |
| 947 | 全系立体几何专属手柄（2026-12-25）：只发"改形体"的几何柄，四边拉伸改走 Selection.HitTest 隐藏 |
| 1367 | 全系立体几何专属手柄（2026-12-25）：位置由模型当前几何现算 |
| 1985 | 倾斜角 α 与画线吸附 |
| 2253 | 一族"特殊形状"吸附（规格 9.6） |
| 2584 | 读数（规格 9.7）：图形的**姿态角** / 三角形的**内角** / 平行四边形的**夹角** |
| 3162 | 操作条（复制 / 删除 / 左右翻转 / 上下翻转 / 旋转） |
| 3542 | 浮层尺寸 token（8.2.0：三处浮层共用这一套） |
| 3597 | 自定义取色板（8.2.0，色相条 + 饱和度/明度方块）的尺寸（逻辑像素） |
| 4361 | 选中条弹层（AI / `⋯` 共用一套几何，2026-11-08） |

## src/InkEngine/Doc/DocFileSync.cs（658 行）

| 行 | 顶层类型 |
| --- | --- |
| 9 | `internal enum DocSyncPromptKind { None, SourceModified, CopyCandidate }` |
| 12 | `internal sealed class DocSyncState` |
| 47 | `public partial class InkEngine` |
| 67 | `private sealed class ReloadCapture` |

| 行 | 段落 |
| --- | --- |
| 75 | 打开时：快照与旧版笔记对齐 |
| 189 | 变更检测（零每帧成本：只在激活 / 退回事件触发） |
| 264 | 点击「同步更新」：重开最新 PDF + 页面/笔画对齐 |
| 468 | 普通重开：源文件身份变了先看页指纹，是同一 PDF 改版就保笔记对齐 |
| 632 | pages.meta 保存（SaveDocInk 同步调用；首次算页指纹并缓存） |

## src/InkEngine/Doc/DocImport.cs（1,425 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 93 | 底部页码条（"像打开 PPT 一样"——2026-10-07 用户定，见 计划-文档模式-状态模型.md） |
| 224 | 文档页空间（墨迹和桌面板书 / PPT 批注互不污染；相机各自记忆） |
| 391 | 跨路径血缘：改名/移动自动承接 + 复制副本候选 |

## src/InkEngine/Doc/DocImport.Pan.cs（800 行）

| 行 | 顶层类型 |
| --- | --- |
| 9 | `public partial class InkEngine` |
| 242 | `internal sealed class DocTouchState` |
| 277 | `internal sealed class DocPadGestureState` |

| 行 | 段落 |
| --- | --- |
| 11 | 文档「手掌」平移（2026-11-15：PDF 模式像放映） |
| 166 | 真实指针接进来的入口（引擎只看"这一串消息归不归手掌"） |
| 187 | 自检钩子（--doctest / --zoomtest）：拖动 / 抬手直接喂给同一套方法 |
| 228 | 双指：文档捏合缩放 / 放大后平移（2026-11-16） |
| 426 | 触控板捏合缩放（WM_GESTURE / GID_ZOOM，2026-11-16） |
| 537 | 键盘：`H` = 手掌开关；按住 `空格` = 临时手掌（2026-11-16） |
| 580 | 自检钩子（--touchtest）：H / 空格走同一条判据，不另写一套 |
| 584 | 左右边缘整页翻页条（2026-11-25，自研；几何/状态见 Ppt/PageEdge.cs、PageEdgeBar.cs） |

## src/InkEngine/Doc/DocPages.cs（690 行）

| 行 | 顶层类型 |
| --- | --- |
| 31 | `internal sealed class DocPages` |
| 37 | `public sealed class Spec` |
| 77 | `public sealed class Page` |
| 645 | `internal static class DocColorInvert` |

| 行 | 段落 |
| --- | --- |
| 137 | 诊断计数（自检判据；HUD 的补充口径） |
| 147 | 打开 / 关闭 |
| 227 | 后台渲染线程（worker） |
| 334 | 视口窗口：生成与回收 |
| 563 | 查询（翻页 / 相机范围 / 渲染） |

## src/InkEngine/Doc/DocPatch.cs（796 行）

| 行 | 顶层类型 |
| --- | --- |
| 40 | `internal sealed class DocPatchCache : IDisposable` |
| 55 | `internal sealed class Patch` |
| 69 | `private sealed class Request` |

| 行 | 段落 |
| --- | --- |
| 160 | 查询 |
| 230 | 倍率 / 让开 / 关闭 |
| 358 | 每帧同步（UI 线程） |
| 638 | 后台渲染线程 |
| 767 | 几何小工具 |

## src/InkEngine/Doc/Pdfium.cs（677 行）

| 行 | 顶层类型 |
| --- | --- |
| 27 | `internal static class Pdfium` |
| 47 | `private struct FPDF_LIBRARY_CONFIG` |
| 85 | `private struct FS_SIZEF` |
| 593 | `internal sealed class PdfiumDoc : IDisposable` |

| 行 | 段落 |
| --- | --- |
| 31 | FPDFBitmap 格式与渲染标志（fpdfview.h） |
| 39 | 最小接口面 |
| 118 | 内嵌附件（B 方案：可回编笔记数据；fpdf_attachment.h） |
| 134 | 加载与就绪 |
| 300 | 文档 |
| 404 | 给 PdfiumDoc 用的内部帮手（都在锁里，句柄也在锁里查） |

## src/InkEngine/DocCam/DocCamCamera.cs（985 行）

| 行 | 顶层类型 |
| --- | --- |
| 8 | `internal sealed class DocCamDeviceInfo` |
| 21 | `internal enum DocCamBackend` |
| 33 | `internal sealed class DocCamResolution` |

| 行 | 段落 |
| --- | --- |
| 946 | COM Vtable Helpers |

## src/InkEngine/DocCam/DocCamRender.cs（1,434 行）

| 行 | 顶层类型 |
| --- | --- |
| 15 | `internal sealed class DocCamRender` |

| 行 | 段落 |
| --- | --- |
| 328 | 左组：退出 |
| 332 | 中组·批注（6） |
| 357 | 中组·采集（4） |
| 366 | 右组：收起/展开 · 发白板 · 对比教学 · 保存（总宽 = 抽屉宽） |
| 879 | 顶部：标题 + 导入 + 清空（多选模式下只换底部动作条） |
| 893 | 列表：从下往上，**最新的贴底**；列表上方留出「导入」那一条 |
| 929 | 列表底部：＋ 导入本地图片（始终在动作条上方，不随列表滚走） |

## src/InkEngine/DocCam/DocCamSession.cs（1,696 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `internal sealed class DocCamButton` |
| 34 | `internal enum DocCamPopover` |
| 47 | `internal sealed class DocCamSession : IDisposable` |

| 行 | 段落 |
| --- | --- |
| 96 | 双指手势（2026-12-07）：主触摸层在 DocCam 激活时转进来 |

## src/InkEngine/Export/Export.cs（1,446 行）

| 行 | 顶层类型 |
| --- | --- |
| 26 | `internal static class ExportFormats` |
| 88 | `internal static class ExportImages` |
| 162 | `internal static class BmpWriter` |
| 216 | `internal static class JpegWriter` |
| 272 | `internal static class PngWriter` |
| 408 | `internal static class ExportFileDialog` |
| 411 | `private class OpenFileName` |
| 512 | `private struct CREATESTRUCT_W` |

| 行 | 段落 |
| --- | --- |
| 491 | 对话框"第一帧就在中间"：WH_CBT 钩子 |
| 951 | 墨迹文件（.inkb）的保存 / 打开（墨迹 A，2026-10-01） |
| 1377 | "打开文档…"（图片批量 / PDF；2026-10-07，图片与 PDF 导入第一步） |

## src/InkEngine/Export/PdfExport.cs（773 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |
| 292 | `private sealed class PdfPagePlan` |

## src/InkEngine/Input/Engine.Capture.cs（773 行）

| 行 | 顶层类型 |
| --- | --- |
| 18 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 20 | 截图 |
| 564 | 调整阶段 |

## src/InkEngine/Input/Engine.Input.cs（2,664 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 18 | Pointer input |
| 320 | 手掌擦统一入口（2026-12-15） |
| 906 | 停顿成型：计时 / 触发 / 按住调整 / 定型（规格见 计划-图形工具.md §四十二） |
| 1357 | 自检入口（`--dwelltest` 用；四条都是"薄封装"，不含任何逻辑） |
| 1389 | 黑匣子（`--reclive` / `--replayinput`）用的薄钩子 |
| 1750 | 多指擦会话（三指 / 手掌）走 TouchMoveDispatch 的 Erase 分支（在更前面） |
| 2476 | 截屏确认条「贴到白板 ▾」与同页避让（2026-12-28；从 Engine.Capture.cs 移入，保持文件 ≤800 行） |

## src/InkEngine/Input/Engine.TouchGestures.cs（1,259 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 19 | 触摸手势（8.4.0）——规格与调研见 调研-触摸手势-学校大屏.md |
| 113 | 文档捏合 / 放大后平移（2026-11-16） |
| 120 | 双指纵滑的惯性（2026-10-28） |
| 1202 | 自检用：无窗口直接驱动触摸路由（双指映射 / 防误触 / 开关回归） |
| 1236 | 自检用：直接驱动共享擦除会话（不依赖窗口/合成输入） |

## src/InkEngine/Input/GoogleInkSlidingWindow.cs（670 行）

| 行 | 顶层类型 |
| --- | --- |
| 28 | `internal enum GiToolType : byte { Unknown, Mouse, Touch, Stylus }` |
| 31 | `internal struct GiStrokeInput` |
| 62 | `internal sealed class GiStrokeInputBatch` |
| 103 | `internal struct GiModeledStrokeInput` |
| 117 | `internal struct GiInputMetrics` |
| 124 | `internal sealed class GiInputModelerState` |
| 137 | `internal static class GiMath` |
| 177 | `internal interface IGiInputModel` |
| 185 | `internal sealed class GiPassthroughInputModel : IGiInputModel` |
| 233 | `internal sealed class GiSlidingWindowInputModel : IGiInputModel` |
| 237 | `private sealed class Integrals` |
| 299 | `private enum DerivativeField { Position, Velocity }` |
| 567 | `internal enum GiInputModelKind { Passthrough, SlidingWindow }` |
| 569 | `internal sealed class GiStrokeInputModel` |
| 646 | `internal static class GiSlidingWindowConfig` |

| 行 | 段落 |
| --- | --- |
| 6 | google/ink 的 SlidingWindowInputModeler 1:1 移植（C#） |
| 26 | 基础类型（stroke_input.h / modeled_stroke_input.h） |
| 135 | 数学工具（geometry/internal/lerp.h、angle、distance、vec 的用到的部分） |
| 175 | InputModel 接口（input_model_impl.h） |
| 183 | PassthroughInputModeler（1:1） |
| 231 | SlidingWindowInputModeler（1:1） |
| 565 | StrokeInputModeler（1:1，编排层） |

## src/InkEngine/Input/InkStrokeModeler.cs（1,321 行）

| 行 | 顶层类型 |
| --- | --- |
| 37 | `internal struct InkVec2 : IEquatable<InkVec2>` |
| 77 | `internal enum InkEventType` |
| 85 | `internal struct InkInput : IEquatable<InkInput>` |
| 114 | `internal struct InkResult` |
| 133 | `internal struct InkTipState` |
| 142 | `internal struct InkStylusState` |
| 153 | `internal sealed class InkStrokeModelException : Exception` |
| 163 | `internal sealed class InkLoopContractionMitigationParams` |
| 174 | `internal sealed class InkPositionModelerParams` |
| 182 | `internal sealed class InkSamplingParams` |
| 192 | `internal sealed class InkStylusStateModelerParams` |
| 198 | `internal sealed class InkWobbleSmootherParams` |
| 207 | `internal enum InkPredictionKind` |
| 215 | `internal sealed class InkStrokeModelParams` |
| 325 | `internal static class InkModelMath` |
| 457 | `internal sealed class InkWobbleSmoother` |
| 459 | `private struct Sample` |
| 468 | `private sealed class State` |
| 555 | `internal sealed class InkPositionModeler` |
| 663 | `internal sealed class InkLoopContractionMitigationModeler` |
| 665 | `private struct SpeedSample` |
| 739 | `internal struct InkRawInputProjection` |
| 749 | `internal sealed class InkStylusStateModeler` |
| 751 | `private sealed class ModelerState` |
| 986 | `internal interface IInkInputPredictor` |
| 995 | `internal sealed class InkStrokeEndPredictor : IInkInputPredictor` |
| 1039 | `internal sealed class InkStrokeModel` |
| 1041 | `private struct InputAndCorrectedPosition` |

| 行 | 段落 |
| --- | --- |
| 6 | ink-stroke-modeler 的 1:1 移植（C#） |
| 32 | types.h / types.cc |
| 158 | params.h |
| 321 | internal/utils.h / utils.cc（数学工具） |
| 449 | internal/wobble_smoother.h / .cc |
| 550 | internal/position_modeler.h / .cc |
| 655 | internal/loop_contraction_mitigation_modeler.h / .cc |
| 734 | internal/stylus_state_modeler.h / .cc |
| 982 | internal/prediction/input_predictor.h + stroke_end_predictor.h / .cc |
| 1030 | stroke_modeler.h / .cc（总装） |

## src/InkEngine/Input/StrokeMotion.cs（846 行）

| 行 | 顶层类型 |
| --- | --- |
| 26 | `internal enum StrokeMotionMode` |
| 40 | `internal static class StrokeMotion` |
| 123 | `private struct GaussEvent` |
| 130 | `private sealed class MotionCache` |
| 322 | `internal sealed class OneEuroAxis` |

| 行 | 段落 |
| --- | --- |
| 76 | 参数（命令行可调；默认值分别来自各自上游/文献） |
| 93 | M6g（2026-10-08 新增）：高斯权 + 速度自适应 σ |
| 117 | 静态复用输出缓冲 |
| 129 | 每笔缓存 |
| 272 | M2：google/ink 滑动窗 |
| 319 | M4：1€ 滤波 |
| 371 | M5：固定窗口算术平均（Xournal++/GIMP 思路的自实现） |
| 391 | M5+（mean2）：距离窗平均 + 收笔追赶 |
| 479 | 速度：最近 ~6 点的路径速度（px/ms）→ σ、λ 的目标值 |
| 510 | 高斯权平均 |
| 524 | 可选：向原始末点混一点（λ 随速度） |
| 533 | M7：Xournal++ VelocityGaussian（速度高斯权重平均 + 收笔二次样条） |
| 704 | 输出缓冲与时间轴 |
| 783 | 命令行 |
| 798 | M6g（2026-10-08）：高斯权 + 速度自适应 |

## src/InkEngine/Platform/DiagLog.cs（1,295 行）

| 行 | 顶层类型 |
| --- | --- |
| 31 | `internal static class DiagLog` |
| 535 | `sealed class Tee : TextWriter` |
| 649 | `struct MEMORYSTATUSEX` |
| 668 | `public struct PerfSnapshot` |
| 1035 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 33 | 自检的口子（同 Recovery / BoardHistory 那套套路） |
| 53 | 环境 / 会话（2026-10-17 加：日志从"只有文本"升级成"可机读"） |
| 226 | 导出（「更多 → 设置 → 导出日志…」走这里） |
| 397 | 内部：行装配 / 限流 / 落盘 |
| 533 | tee：接住 Console 输出（原样转发 + 记一份） |
| 592 | 本机信息 / 性能快照（2026-10-17 用户定） |
| 665 | 性能快照（写进日志，排查"卡顿"用） |
| 759 | session.json（zip 里给分析工具读的机读摘要） |
| 830 | 设备卡（台数 / 型号 / 活跃统计；老师零操作） |
| 1000 | 异步上传（2026-10-17）：点「日志」时界面绝不能被网络卡住 |
| 1066 | 日志上云（2026-10-17 用户定） |

## src/InkEngine/Platform/Engine.Hotkey.cs（743 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 18 | Hotkeys |
| 238 | 连续微调会话（2026-10-05） |
| 627 | 快捷键录入：临时 WH_KEYBOARD_LL 低级键盘钩子 |
| 629 | 实现在 Engine.Update.cs（热键分类回归 < --keytest）：进入录入态挂钩，完成 / Esc / |

## src/InkEngine/Platform/Engine.Keyboard.cs（767 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `public partial class InkEngine` |
| 181 | `private sealed class KeyGesture` |

| 行 | 段落 |
| --- | --- |
| 18 | 批注键盘模式 |
| 165 | 工具键的"手势"状态机 |
| 360 | 荧光笔的 5 个色位 / 5 档浓度（2026-10-28） |
| 433 | 笔的 8 个色位 / 最近颜色（2026-10-23 起；2026-10-28 扩成可改色位） |
| 486 | 激光自己的 8 个色位（2026-12-11 用户要"激光也有自己的色板"） |
| 595 | 滚轮 / ↑↓：同一类"阅读视野"输入（放在键盘这一份，避免再开 partial） |

## src/InkEngine/Platform/Engine.Radial.cs（799 行）

| 行 | 顶层类型 |
| --- | --- |
| 15 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 17 | 呼出盘（Ctrl+Alt+Shift+Q）：按住 → 划向扇区 → 松手 |
| 19 | 来龙去脉：《调研-笔键方案.md》附录 C/D（键盘呼出版；笔身键版留待真机实测硬件）。 |
| 535 | 呼出盘自检钩子（--radialtest / --radialshow） |

## src/InkEngine/Platform/Engine.Update.cs（1,884 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 19 | 自动更新（2026-09-29） |
| 21 | 分工：**网络全在后台线程**，主线程只做两件事——把结果变成状态文字、 |
| 1166 | 面板的"接输入小窗"（方案 B） |
| 1168 | 界面回调的统一入口：**都是防弹的** |
| 1757 | 快捷键录入：临时 WH_KEYBOARD_LL 低级键盘钩子 |
| 1759 | 问题（2026-12-28）：主覆盖层与 _uiInputHwnd 都带 WS_EX_NOACTIVATE；穿透态 / 焦点在 |

## src/InkEngine/Platform/KeyBindings.cs（672 行）

| 行 | 顶层类型 |
| --- | --- |
| 20 | `internal enum KeyScope` |
| 33 | `public enum KeyAction` |
| 261 | `internal sealed class KeyMap` |
| 263 | `internal sealed class Binding` |

| 行 | 段落 |
| --- | --- |
| 572 | 应用内：原有那一批（编辑类 + 翻页 + 微调） |
| 606 | 应用内：2026-09-19 从全局**降下来**的那一批 |
| 621 | 五个主工具键：对齐 PowerPoint 放映那一套（用户 2026-09-29 定） |

## src/InkEngine/Platform/Native.cs（1,842 行）

| 行 | 顶层类型 |
| --- | --- |
| 8 | `internal static class Native` |
| 190 | `public struct TRACKMOUSEEVENT` |
| 199 | `public struct ICONINFO` |
| 253 | `public struct DEVMODE` |
| 275 | `public struct CHARFORMAT2W` |
| 301 | `public struct PARAFORMAT2` |
| 331 | `public struct RECT` |
| 339 | `public struct POINT` |
| 345 | `public struct GUITHREADINFO` |
| 377 | `public struct CHARRANGE` |
| 386 | `public struct MONITORINFO` |
| 395 | `public struct WNDCLASSEX` |
| 412 | `public struct MSG` |
| 423 | `public struct POINTER_INFO` |
| 444 | `public struct POINTER_PEN_INFO` |
| 465 | `public struct POINTER_TOUCH_INFO` |
| 767 | `public struct GESTURECONFIG` |
| 780 | `public struct POINTS` |
| 789 | `public struct GESTUREINFO` |
| 890 | `public struct RAWINPUTDEVICE` |
| 917 | `public struct RAWINPUTHEADER` |
| 926 | `public struct RAWMOUSE` |
| 944 | `public struct RAWINPUT` |
| 1014 | `public struct PROCESS_MEMORY_COUNTERS_EX2` |
| 1044 | `public struct KBDLLHOOKSTRUCT` |
| 1076 | `public struct COPYDATASTRUCT` |
| 1107 | `public struct NOTIFYICONDATA` |
| 1316 | `public struct PAINTSTRUCT` |
| 1550 | `public struct POINTER_TYPE_INFO` |
| 1718 | `public struct POINTER_DEVICE_INFO` |
| 1764 | `public struct MOUSEINPUT` |
| 1772 | `public struct INPUT` |
| 1794 | `public struct KEYBDINPUT` |
| 1802 | `public struct INPUT_KBD` |
| 1821 | `public struct BITMAPINFOHEADER` |
| 1837 | `public struct BITMAPINFO` |

| 行 | 段落 |
| --- | --- |
| 10 | window messages |
| 112 | window styles |
| 145 | hotkey modifiers |
| 151 | pointer |
| 269 | dpi |
| 272 | structs |
| 479 | user32 |
| 642 | 系统手势：在本窗口内关掉"按住不动 = 右键" |
| 675 | 系统触摸反馈圈（2026-12-12） |
| 731 | 系统手势：WM_GESTURE / GID_* / GC_* |
| 875 | pointer input |
| 880 | 原始输入（Raw Input）：`--rawprobe` 用来数"设备到底报了多少条" |
| 976 | kernel32 |
| 1038 | keyboard/mouse state (used for modifier checks) |
| 1042 | WH_KEYBOARD_LL（临时快捷键录入钩子；NativeAOT 用函数指针安装） |
| 1083 | 系统托盘（Shell_NotifyIcon；「仅 PPT 显示」桌面零痕迹时的兜底入口） |
| 1199 | 线程消息（PPT 轮询线程 → 主线程的唤醒） |
| 1211 | 子窗口排查（导出对话框探针用） |
| 1313 | painting |
| 1332 | screen capture (verification only) |
| 1421 | 剪贴板（截图落到剪贴板、粘贴图片） |
| 1482 | DWM：合成配速 |
| 1510 | 合成笔输入（仅开发期实验用） |
| 1512 | 目的：验证"委托墨迹轨迹"（IDCompositionDelegatedInkTrail）这条通道到底 |
| 1569 | 真实触摸注入（只给自检用；产品不走这条路） |
| 1601 | 注册表（只读，用来诊断"系统笔设置"） |
| 1754 | synthetic input (used by the automated input-path test) |
| 1781 | 合成键盘输入（自检用：验证全局热键真的能"按"出来） |

## src/InkEngine/Platform/Update.cs（1,009 行）

| 行 | 顶层类型 |
| --- | --- |
| 12 | `public enum UpdateStage` |
| 54 | `internal static class UpdateFeed` |
| 256 | `private sealed class Probe` |
| 584 | `internal sealed class Manifest` |
| 993 | `public static class ProductInfo` |

| 行 | 段落 |
| --- | --- |
| 177 | 同时发出，谁先答完谁先被处理（完成顺序 = 响应快慢） |
| 219 | 下载候选排序（2026-10-03 起"优先国内"） |
| 645 | 版本比较 |
| 679 | 取清单 |
| 799 | 下载与校验 |

## src/InkEngine/Plugins/PluginHost.cs（651 行）

| 行 | 顶层类型 |
| --- | --- |
| 8 | `internal sealed class PluginHost` |

## src/InkEngine/Plugins/PluginRegistry.cs（792 行）

| 行 | 顶层类型 |
| --- | --- |
| 12 | `internal static class PluginRegistry` |

## src/InkEngine/Ppt/BarLayout.cs（639 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `public enum UiBarAnchor` |
| 25 | `public enum PageZoomBarPosition` |
| 40 | `public enum UiBarItem` |
| 59 | `public sealed class UiBarSurfaceLayout` |
| 72 | `public sealed class UiBarLayoutProfile` |
| 84 | `public static class UiBarLayout` |
| 403 | `internal sealed class BarLayoutRuntime` |
| 475 | `public partial class InkEngine` |

## src/InkEngine/Ppt/BarSetup.cs（685 行）

| 行 | 顶层类型 |
| --- | --- |
| 14 | `public enum BarKind { Side, Page, Zoom, Main }` |
| 37 | `public sealed class BarSetup` |
| 207 | `public sealed class BarGrip` |
| 280 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 282 | 四个条各自的大小 / 透明度 / 开关 / 位置（2027-01-01，状态见 BarSetup） |
| 607 | 设置页里用鼠标摆条：角上圆点改大小、侧边条按住挪（翻页 / 放大条的挪动在 Ppt.cs） |

## src/InkEngine/Ppt/Ppt.cs（4,174 行）

| 行 | 顶层类型 |
| --- | --- |
| 43 | `internal static class PptStore` |
| 155 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 12 | PPT 模式：引擎侧的状态机与存取 |
| 223 | 聚焦放大（2026-11-30 用户定：点「聚焦」→ 直接截整个屏幕 → 滚轮 / 双指缩放） |
| 434 | PPT 无感聚焦统一缩放（阶段 3A）：与 PDF 共用同一个 [-][100%▾][+] 组 |
| 678 | PPT 直映（2026-10-09）：「打开文档…」里选了 PPT → 借一次前台 → 让系统里现成的 |
| 705 | "上线保障"：启动放映后的 8 秒里，放映窗起来了却没在前台 → 提一把 |
| 1159 | 存取（参考 ICC：进入读回、退出写盘；我们多一条"翻页就先存上一页"） |
| 1326 | 跨路径血缘：改名/移动自动承接 + 复制副本候选 |
| 1554 | 翻页命令（给底部那条 + 菜单用） |
| 1589 | 底部那一条（PptBar）：翻页 / 页码 / 菜单 |
| 1601 | ---- 位置（可拖动 + 持久化） |
| 1603 | 位置（可拖动 + 持久化） |
| 1671 | 交互状态 |
| 1875 | 穿透模式下的"接输入小窗"（条那一块） |
| 1922 | 菜单里的开关与确认 |
| 1999 | 文档缩放档位浮层（2026-11-16）：点百分比格弹出来 |
| 2611 | 白板背景二级浮层（2026-12-10） |
| 2786 | PPT 历史墨迹二级浮层 |
| 3098 | 设置页里摆条 / 默认未锁定时直接拖：按下之后移动够了 = 拖走，不用先长按。 |
| 3124 | 拖动中：条跟着指针走 |
| 3134 | 缩放条：同一套"点击 vs 拖动"（百分比格按住拖 = 挪缩放条） |
| 3137 | 悬停高亮（给绘制用） |
| 3371 | 穿透模式下"PPT 条那一块"的接输入小窗 |
| 4103 | 位置的持久化 |

## src/InkEngine/Ppt/PptBar.cs（693 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal enum PptBarZone` |
| 62 | `internal static class PptBar` |
| 685 | `internal sealed class ZoomBarState` |

| 行 | 段落 |
| --- | --- |
| 19 | 下面三档只在文档模式（PDF / 图片）那条**独立的缩放条**里有 |
| 64 | 尺度（逻辑像素） |
| 81 | 文档模式的缩放条（2026-11-16）：`[−] [100% ▾] [+]`，独立一条 |
| 93 | 页号面板（点页码格直接进来） |
| 100 | 菜单（**点最右 ☰** 弹出来的那张） |
| 112 | 缩放档位浮层（点百分比弹出来的那张） |
| 251 | 文档模式的缩放条（`bar` 参数一律是**它自己的矩形**，不是翻页条） |
| 398 | 合并翻页 + 缩放条（阶段 3A）：☰ 在翻页组与缩放组正中间，两端各 1px 分隔线 |
| 569 | 菜单（**点 ☰** 弹出来的那张） |
| 623 | 页号面板 |

## src/InkEngine/Ppt/PptComSource.cs（1,434 行）

| 行 | 顶层类型 |
| --- | --- |
| 28 | `internal sealed class PptComSource : IPptSource` |
| 186 | `private enum ShowViewState { Unknown, NotShowing, Showing }` |
| 841 | `private enum InvokeOutcome { Ok, Busy, NoTarget, Failed }` |

| 行 | 段落 |
| --- | --- |
| 3 | PPT 放映联动：真实 COM 源（AOT 安全版） |
| 44 | 命令回执（2026-12-16）：每次命令尝试/兜底/最终失败都留痕，不再静默 |
| 50 | 身份 / 页号缓存（2026-11-23：削减 200ms 轮询的跨进程 RPC） |
| 1124 | 连接自愈（2026-10-09 真机实测所加，见文件头） |
| 1214 | ROT 扫描（和原版同一套优先级：ActivePresentation=1 ＜ 有 SlideShowWindow=2 |
| 1423 | 只留一个纯 Win32 的 P/Invoke（CLSID 查询是 blittable 的，AOT 直接支持） |

## src/InkEngine/Rendering/CanvasTiles.cs（737 行）

| 行 | 顶层类型 |
| --- | --- |
| 43 | `internal sealed class CanvasTileCache : IDisposable` |
| 146 | `internal sealed class Tile` |

| 行 | 段落 |
| --- | --- |
| 173 | 诊断用（性能面板 / 自检） |
| 191 | 分帧时间预算（2026-11-25） |
| 246 | 视口外一圈的预取（诊断 / 调度） |

## src/InkEngine/Rendering/ConicGlyphs.cs（1,247 行）

| 行 | 顶层类型 |
| --- | --- |
| 10 | `internal static class ConicGlyphs` |

| 行 | 段落 |
| --- | --- |
| 34 | 立体几何辅助图标（2026-12-25 P1 阶段 1）：线段 / 圆弧自绘，无字体依赖 |
| 49 | 空间直角坐标系图标（2026-12-25 P1 阶段 2） |
| 55 | 平面几何 2.0 图标（2026-12-26 P2 阶段 1）：三角形 / 圆，线段与圆弧自绘 |
| 69 | P2 阶段 2 图标（2026-12-26）：单位圆三角函数线与正态分布曲线，纯线段 / 圆自绘 |
| 78 | P2 阶段 3 图标（2026-12-26）：圆锥曲线焦点弦（过焦点弦 AB + 中点 M） |
| 80 | 收官增强 1：顶点字母 / 设为默认样式（书签丝带） |
| 83 | 收官增强 2：编辑公式（曲线 + 铅笔） |
| 837 | 平面几何 2.0：三角形 / 圆图标（线段与圆弧自绘，不依赖字体） |
| 1115 | P2 阶段 2：单位圆 / 正态分布辅助图标（纯线段 / 圆自绘，无字体依赖） |

## src/InkEngine/Rendering/Engine.Cursor.cs（891 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `public partial class InkEngine` |
| 33 | `internal enum ToolCursorShape` |

| 行 | 段落 |
| --- | --- |
| 18 | 指针形状（光标） |
| 553 | 滚动条（拖动 + 悬停） |
| 604 | 整屏翻页（"一屏 = 一页"） |

## src/InkEngine/Rendering/Engine.UiBridge.cs（1,559 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 18 | 界面接入（引擎边界） |
| 331 | 自检钩子（测试要驱动"换工具/操作条按钮/拖动中移动"这些私有路径） |
| 1067 | 浮层主题（选中操作条 / 小面板用它画） |
| 1085 | 界面偏好的存取（引擎只当仓库，不解释内容） |
| 1341 | 「设置 → 快捷键」：可视化改键 / 清空 / 恢复默认 + 实时双层冲突检测 |

## src/InkEngine/Rendering/FloatingLayers.cs（645 行）

| 行 | 顶层类型 |
| --- | --- |
| 9 | `internal sealed class FloatingRects` |
| 46 | `internal static class FloatingLayers` |

| 行 | 段落 |
| --- | --- |
| 108 | 书写与指针 |
| 256 | 面板、条与卡片 |
| 364 | 选中对象 |
| 579 | 画图过程中的提示 |

## src/InkEngine/Rendering/Overlay.Capture.cs（884 行）

| 行 | 顶层类型 |
| --- | --- |
| 21 | `internal sealed partial class OverlayWindow` |

| 行 | 段落 |
| --- | --- |
| 23 | 截图模式（8.3.0）：遮罩/挖洞（洞里是冻结帧）/取景框/准线/读数/调整手柄 |
| 52 | ⓪ 底：**冻结帧铺满整屏**（8.3.1）。 |
| 72 | ① 遮罩：42% 黑铺满整个屏幕，框里挖洞（EvenOdd） |
| 99 | ② 全屏准线（8.3.1：**不再自绘小十字**——系统十字在外面跟着， |
| 142 | ③ 取景框：白垫 + 琥珀线 + 四角小方块（有框才画） |
| 160 | ④ 尺寸读数：框右下角外侧（贴边翻到上方/夹进屏幕）； |
| 189 | ⑤ 顶部提示（模式名 + 怎么操作） |
| 205 | ⑥ 调整阶段：8 个手柄 + 「✕ 取消 / 贴到白板 / ✓ 完成」；待机/拖框中：右上角「✕ 取消」 |
| 340 | 跟着鼠标的预览：放大格在上，色块/HEX 在下 |
| 408 | 冻结帧位图缓存（每个窗口一份，按 buffer 引用判"换没换"） |
| 566 | 触点诊断浮层（8.3.3，默认关） |
| 617 | 橡皮读数浮层（8.3.7，默认关；调参用） |

## src/InkEngine/Rendering/Overlay.Content.cs（794 行）

| 行 | 顶层类型 |
| --- | --- |
| 21 | `internal sealed partial class OverlayWindow` |
| 651 | `private enum PillPlace` |

| 行 | 段落 |
| --- | --- |
| 23 | Content layer |

## src/InkEngine/Rendering/Overlay.cs（1,440 行）

| 行 | 顶层类型 |
| --- | --- |
| 20 | `internal static class Mem` |
| 52 | `internal static class Gfx` |
| 270 | `internal sealed partial class OverlayWindow : IDisposable` |
| 342 | `internal struct ScrollBarLayout` |

| 行 | 段落 |
| --- | --- |
| 430 | 内容层（画布空间分块缓存） |
| 474 | 界面缓存 |
| 489 | 脏区上屏状态 |
| 727 | 延时探针 |
| 792 | 委托墨迹轨迹（微软的低延迟湿墨通道） |

## src/InkEngine/Rendering/Overlay.Frame.cs（1,981 行）

| 行 | 顶层类型 |
| --- | --- |
| 21 | `internal sealed partial class OverlayWindow` |

| 行 | 段落 |
| --- | --- |
| 23 | Frame |
| 1045 | 几何关系吸附反馈（2026-12-25，阶段 2） |
| 1848 | 全系立体几何专属手柄读数 |

## src/InkEngine/Rendering/Overlay.PptBar.cs（784 行）

| 行 | 顶层类型 |
| --- | --- |
| 20 | `internal sealed partial class OverlayWindow` |

| 行 | 段落 |
| --- | --- |
| 377 | 回放（墨迹 C） |

## src/InkEngine/Rendering/Overlay.Radial.cs（800 行）

| 行 | 顶层类型 |
| --- | --- |
| 20 | `internal sealed partial class OverlayWindow` |

| 行 | 段落 |
| --- | --- |
| 22 | 呼出盘（Ctrl+Q）：按住 → 划向扇区 → 松手 |
| 24 | 和落点反馈一样画在**浮动层**、坐标和指针同源（画布坐标 + CanvasToWindow）， |

## src/InkEngine/Rendering/Overlay.Readout.cs（2,058 行）

| 行 | 顶层类型 |
| --- | --- |
| 22 | `internal sealed partial class OverlayWindow` |

| 行 | 段落 |
| --- | --- |
| 24 | 多边形读数（规格 9.7）：三角形的三个内角 / 平行四边形的两个夹角 |
| 1467 | 文档恢复提示卡（"上次看到第 N 页 · 55%" / 继续 / 从头） |
| 1703 | 透明度：四个条各有各的一档（设置 → 四个条；正在画哪个条见 BarSetup.Drawing） |

## src/InkEngine/Rendering/Overlay.SelectionBar.cs（2,355 行）

| 行 | 顶层类型 |
| --- | --- |
| 22 | `internal sealed partial class OverlayWindow` |

| 行 | 段落 |
| --- | --- |
| 719 | ① 粗细滑条（连续；拖动实时数值；右端笔尖预览） |
| 794 | ②③ 线型：实线 / 虚线 / 点线 |
| 835 | ④ 色板 |
| 937 | ① 饱和度（横）／明度（纵）方块 |
| 952 | ② 竖直色相条 |
| 969 | ③ 当前色预览 |
| 985 | 取色板两张缓存位图（色相/尺寸变了才重画） |
| 2071 | M2：一体化数学软键盘公式编辑器浮层（绘制与命中同源：读取 FuncExprRects） |

## src/InkEngine/Rendering/Overlay.Ui.cs（2,341 行）

| 行 | 顶层类型 |
| --- | --- |
| 21 | `internal sealed partial class OverlayWindow` |

| 行 | 段落 |
| --- | --- |
| 23 | 界面层 |

## src/InkEngine/Rendering/Ui.cs（2,361 行）

| 行 | 顶层类型 |
| --- | --- |
| 24 | `public interface IOverlayUi` |
| 232 | `public interface IUiHost` |
| 401 | `public enum TimerMode` |
| 420 | `public enum ArrowActionMode` |
| 433 | `public static class ArrowActionModePrefs` |
| 461 | `public interface IEngineCommands` |
| 1168 | `public static class InkPalette` |
| 1406 | `public static class Hsv` |
| 1458 | `public static class ShapeSpec` |
| 1671 | `public static class HotkeyMods` |
| 1695 | `public static class LibraryCategoryIds` |
| 1703 | `public enum BarIdleMode { Off = 0, StowEdge = 1, PptOnlyTray = 2 }` |
| 2166 | `public sealed class PluginUiItem` |
| 2219 | `public enum UiTouchScrollPhase` |
| 2255 | `public static class UiTouchFling` |
| 2347 | `public sealed class NullUi : IOverlayUi` |

| 行 | 段落 |
| --- | --- |
| 731 | 四个条各自的设置（2027-01-01，见 BarSetup）：侧边翻页条 / 底部翻页条 / 放大条 / 批注栏 |
| 1598 | 正多边形（2026-12-12） |

## src/InkEngine/Shapes/ConicAuxGeometry.cs（800 行）

| 行 | 顶层类型 |
| --- | --- |
| 8 | `internal static class ConicAuxGeometry` |

## src/InkEngine/Shapes/ElemFuncAnalysis.cs（608 行）

| 行 | 顶层类型 |
| --- | --- |
| 12 | `internal enum CriticalKind` |
| 40 | `internal static partial class ElemFuncAnalysis` |
| 102 | `private sealed class CachedAnalysis` |
| 363 | `private sealed class CriticalScan` |

| 行 | 段落 |
| --- | --- |
| 145 | 统一有效函数 / 导数入口（兼容含参 a 与通用图像变换） |
| 186 | 1) 导函数曲线采样 y = f'(x)（按 Revision 惰性缓存） |
| 337 | 2) 零点 & 极值点自动扫描（按 Revision 惰性缓存） |

## src/InkEngine/Shapes/ElemFuncBatch2.cs（613 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal static class ElemFuncBatch2` |

| 行 | 段落 |
| --- | --- |
| 86 | 一次函数 y = kx + b |
| 121 | 二次函数 y = a(x - h)^2 + k |
| 227 | 对勾函数 y = ax + b/x |
| 292 | 辅助虚线 |
| 318 | 关键点 |
| 363 | 手柄位置 |
| 445 | 拖动手柄反解 |
| 515 | 解析式格式化 |
| 568 | 内部小工具 |

## src/InkEngine/Shapes/ElemFuncCustom.cs（622 行）

| 行 | 顶层类型 |
| --- | --- |
| 13 | `internal static partial class ElemFuncCustom` |
| 32 | `private sealed class Compiled` |

| 行 | 段落 |
| --- | --- |
| 56 | 解析 / 缓存（NativeAOT 零反射；每帧只查表，不重复解析） |
| 111 | 四向视野窗口采样：自适应加密 + 断崖 / 渐近线断枝 + 精确裁剪 |
| 337 | 新建默认视野（拖动期每帧按当前外框宽重算格距，绝不首帧锁死） |
| 356 | 区间 [x1, x2] 默认范围与求值 |
| 405 | 解析式美化（y = x·eˣ / y = ln(x)/x / y = \|x² - 2x\|） |

## src/InkEngine/Shapes/ElemFuncGeometry.cs（623 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal static partial class ElemFuncGeometry` |

| 行 | 段落 |
| --- | --- |
| 471 | 解析式格式化 |

## src/InkEngine/Shapes/ElemFuncHandles.cs（604 行）

| 行 | 顶层类型 |
| --- | --- |
| 10 | `internal static class ElemFuncHandles` |

## src/InkEngine/Shapes/Engine.Library.cs（1,138 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `public partial class InkEngine` |
| 29 | `internal enum LibraryFeedbackKind` |

| 行 | 段落 |
| --- | --- |
| 18 | 图库（"我的图形"）：把选中的对象存起来，之后从图形面板最后那一段取回来 |
| 193 | 整理模式的框选 / 排序 |
| 206 | 触摸上下滚动（单指拖卡片区；点一下仍是选中） |
| 215 | 页签拖动 / 滚动 |

## src/InkEngine/Shapes/Engine.Library.Input.cs（1,051 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |

| 行 | 段落 |
| --- | --- |
| 488 | 整理模式 |
| 525 | 回收站（使用态） |
| 633 | 指针移动 / 抬起（整理、页签、滚动条） |
| 815 | 页签拖动 / 点击 |
| 883 | 整理模式：点击 / 框选 |
| 944 | 整理模式：拖把手排序 |

## src/InkEngine/Shapes/Engine.Library.Layout.cs（630 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |

## src/InkEngine/Shapes/Engine.Library.Pair.cs（642 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `public partial class InkEngine` |

## src/InkEngine/Shapes/Engine.ShapeTools.cs（2,177 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `public partial class InkEngine` |
| 81 | `private sealed class StepPlan` |

| 行 | 段落 |
| --- | --- |
| 18 | 图形工具：直线 / 矩形 / 椭圆 / 箭头 |
| 1174 | 鼠标 / 触摸：同一个道理，读 POINTER_INFO 的合并点 |
| 1213 | 读不到合并点：退回"一个消息一个点"的老路（行为与以前完全一致） |
| 1935 | 折线 / 多边形（2026-12-12） |

## src/InkEngine/Shapes/ShapeAnchorSnap.cs（668 行）

| 行 | 顶层类型 |
| --- | --- |
| 9 | `internal enum ShapeAnchorKind` |
| 35 | `internal static class ShapeAnchorSnap` |

## src/InkEngine/Shapes/ShapeLibrary.cs（826 行）

| 行 | 顶层类型 |
| --- | --- |
| 27 | `internal static class ShapeLibrary` |
| 54 | `public sealed class Category` |
| 213 | `public sealed class ImportResult` |
| 426 | `public sealed class Entry` |
| 448 | `public sealed class SaveResult` |
| 457 | `public sealed class ReplaceResult` |

| 行 | 段落 |
| --- | --- |
| 685 | 边车 / 迁移 |

## src/InkEngine/Shapes/ShapeRecognize.cs（4,398 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `internal struct ShapeGuess` |
| 121 | `internal static class ShapeRecognize` |

| 行 | 段落 |
| --- | --- |
| 123 | 门槛常量。**每个数都要能说出出处**（写死一个"看着差不多"的数， |
| 889 | 对外入口 |
| 1020 | 主判据。**顺序是有讲究的**，每条都说明为什么排在这儿。 |
| 1273 | 单笔箭头（2026-12-27） |
| 1554 | 三角形规整（2026-12-31） |
| 1886 | 菱形（平行四边形等边分支，2026-12-27） |
| 2025 | 梯形（2026-12-27） |
| 2186 | 扇形（2026-12-27） |
| 2437 | 折线 / 直角（2026-12-27） |
| 2743 | 二次函数（四种开口）—— 计划 §43.4.4（一），用户 2026-09-24 定的第一族 |
| 2789 | 正弦 / 余弦（计划-图形工具.md §43.4.4 三） |
| 3640 | 几何工具（每个都短小、可单独解释） |

## src/InkEngine/Shapes/ShapeRelationSnap.cs（639 行）

| 行 | 顶层类型 |
| --- | --- |
| 9 | `internal enum ShapeRelationKind` |
| 41 | `internal static class ShapeRelationSnap` |
| 98 | `private struct Candidate` |

| 行 | 段落 |
| --- | --- |
| 43 | 当前吸附结果（画布坐标） |
| 78 | 阈值（逻辑像素换算成画布单位后使用） |
| 90 | 静态复用缓冲（每帧都调，严禁 new 集合） |
| 318 | 参考几何提取：线段（直线 / 箭头 / 三角形 / 矩形 / 平行四边形 / 梯形 / |
| 451 | 四种几何关系 |

## src/InkEngine/Shapes/UnifiedShapePanel.cs（1,055 行）

| 行 | 顶层类型 |
| --- | --- |
| 8 | `internal enum PilotKind` |
| 30 | `internal enum ContextItemId` |
| 133 | `internal enum ContextItemKind { Collapse, Toggle, Dropdown, Demo, Action, Separator, Generic, More }` |
| 150 | `internal enum ContextHitKind { None = 0, CardItem, CardBlank, DropdownRow, DropdownBlank, MoreRow, MoreBlank, FuncTransformItem, FuncTransformBlank, FuncExprEditorItem, FuncExprEditorBlank, Outside }` |
| 165 | `internal sealed class ContextPanelLayout` |
| 222 | `internal static partial class UnifiedShapePanel` |

| 行 | 段落 |
| --- | --- |
| 224 | 尺寸 token（逻辑像素） |
| 256 | 条目目录（顺序 = 从左到右；数学区在前、通用区在后） |
| 297 | 溢出弹层（不常用的辅助显示项，按图形分） |

## src/InkEngine/Text/HandwritingOptimize.cs（669 行）

| 行 | 顶层类型 |
| --- | --- |
| 20 | `public partial class InkEngine` |
| 22 | `private enum HandOcrMode { TextBox, Plot }` |
| 24 | `private sealed class HandOcrDone` |

## src/InkEngine/Text/TextBoxEditing.cs（2,648 行）

| 行 | 顶层类型 |
| --- | --- |
| 18 | `public partial class InkEngine` |
| 2502 | `internal sealed class TextBoxTextAction : EditAction` |
| 2597 | `internal sealed class TextBoxAnswersAction : EditAction` |

| 行 | 段落 |
| --- | --- |
| 578 | 触摸拖动 + 惯性 |

## src/InkEngine/Text/WindowlessTextControl.cs（1,098 行）

| 行 | 顶层类型 |
| --- | --- |
| 69 | `private struct HostObject` |
| 76 | `private struct RECTL` |
| 82 | `private struct SIZEL` |
| 88 | `private struct CHARFORMATW` |
| 103 | `private struct PARAFORMAT` |
| 119 | `private struct CREATESTRUCTW` |

| 行 | 段落 |
| --- | --- |
| 598 | window proc |
| 726 | ITextHost vtable |
| 1075 | native helpers |

## src/InkTeach/DevTools/App.Dev.Bench.cs（661 行）

| 行 | 顶层类型 |
| --- | --- |
| 18 | `internal sealed partial class App` |

## src/InkTeach/DevTools/App.Dev.Geometry.cs（709 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 62 | 第一行：抛物线的四种开口（**先选朝向，再用"顶点 + 经过点"两点画**） |
| 80 | 第二行：双曲线两个方向 ＋ 正弦 / 余弦各一个周期 |
| 132 | 第三行：立体图形（2026-09-20 第五批，照 InkClass 的 case 6/7） |
| 205 | 上排：双曲线两档（**同一个几何**，只差那两条虚线在不在） |
| 218 | 下排：椭圆（带焦点）两档（**同一个椭圆**，只差那两条边在不在） |
| 470 | 合成触摸（自检注入用） |
| 566 | 真实触摸注入（自检 `--touchtest` 用） |

## src/InkTeach/DevTools/App.Dev.Metrics.cs（621 行）

| 行 | 顶层类型 |
| --- | --- |
| 15 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 17 | Measurement report |
| 258 | 4K layer memory probe |
| 285 | per-stroke-count measurements |
| 318 | eraser: correctness, then cost |
| 323 | interactive path: cost of committing one new stroke |
| 466 | laser cost on top of 10k cached strokes |
| 504 | pass-through rendering check |

## src/InkTeach/DevTools/App.Dev.PageShow.cs（862 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `internal sealed partial class App` |

## src/InkTeach/DevTools/App.Dev.Smooth.cs（765 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `internal sealed partial class App` |

## src/InkTeach/DevTools/DwellProbe.cs（817 行）

| 行 | 顶层类型 |
| --- | --- |
| 23 | `internal static class DwellProbe` |

## src/InkTeach/DevTools/RecoProbe.cs（2,188 行）

| 行 | 顶层类型 |
| --- | --- |
| 34 | `internal static class RecoProbe` |
| 46 | `private struct Case` |

| 行 | 段落 |
| --- | --- |
| 662 | 语料：合成"手画的"笔迹 |
| 1600 | 语料工具 |
| 1659 | 多笔语料 |
| 1710 | 两笔 → 双曲线：语料与辅助量（2026-09-26 三轮实测用的） |
| 1992 | 小工具 |

## src/InkTeach/Host/App.Modes.Sys.cs（608 行）

| 行 | 顶层类型 |
| --- | --- |
| 15 | `internal sealed partial class App` |

## src/InkTeach/Host/Program.cs（669 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal static class ScreenProbe` |
| 263 | `internal static class Program` |
| 407 | `private sealed class ConsoleWideWriter : TextWriter` |

## src/InkTeach/SelfTests/E2E/AppClassroomTests.cs（813 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

## src/InkTeach/SelfTests/E2E/BoardAndLaser.cs（1,453 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 116 | 代价：只有"换底纹那一下"要整层重铺，之后每帧都不花钱 |
| 147 | 白板透明度（用户 2026-09-17："隐约看见下面的题目，但是书写有干净"） |
| 269 | ① 一直写：整条留着，最早那个点不许被淘汰 |
| 288 | ② 松手：先停 2 秒（一点不淡），之后才开始淡，再淡完就没 |
| 333 | ③ 多条并存 ＋ **整批共用一个计时**（用户 2026-09-27 报的那个 bug） |
| 366 | ④ 粗细滑条真的管用：量屏幕上那条红带多宽 |
| 396 | ⑤ 不是笔迹 |
| 408 | ⑥ 真按一遍鼠标：按下 → 拖 → 抬手（走引擎那条真路） |
| 435 | 出图：摆样好不好看，自检判不了（摆三笔不同粗细，给人看） |
| 540 | 默认档（2026-10-16 用户拍板）：**三支笔一律系统斜笔** |
| 559 | 以下整段按**退回档**跑（`--nosyscursor`）：藏光标＋自绘落点逐条保持原样 |
| 562 | 输入设备 × 工具 |
| 601 | 笔尾橡皮（倒持的笔）：悬停就要按橡皮显示（用户 2026-09-27 报的） |
| 640 | 截图 vs 框选/图形：光标怎么分 |
| 661 | 书写中：**手写板的光标不能消失**（用户 2026-09-27 报的手感 bug） |
| 691 | 粗细 → 落点反馈 |
| 747 | 切粗细改的是**当前工具**那一档（这条是 bug 回归） |
| 772 | 选中框：八个手柄 + 旋转 + 整体拖动 + 操作条 |
| 815 | 操作条**整块**都是"界面"（用户 2026-09-17 报的） |
| 858 | 图库面板（自绘界面块）：光标**不许取决于"来路"**（2026-09-27 修） |
| 890 | 拖拽中：用按下那一刻的语义，不重新命中测试 |
| 904 | 滚动条 / 穿透 |
| 913 | 自绘光标能不能真的建出来 |
| 920 | 斜笔（系统 IDC_PEN）：句柄能取到、热点真在笔尖 |
| 935 | 光标"设过就不重设"的缓存**必须会被作废**（用户 2026-09-27 报的 bug） |
| 971 | 恢复默认档（三支笔系统斜笔）：后面的用例按产品默认路径走 |
| 1070 | 1) 粗横线压在横向块边界上 |
| 1079 | 2) 粗竖线压在纵向块边界上 |
| 1086 | 3) 跨块的长笔画：一整条都得在 |
| 1114 | 4) 滚下去再滚回来：墨量必须一模一样，而且回程不重画 |
| 1128 | 5) 常驻块数不超过预算 |
| 1132 | 6) 缩放手势中（相机倍率 ≠ 块纹理倍率、走 Linear 拉伸）块边不出网格线 |
| 1382 | Self test |

## src/InkTeach/SelfTests/E2E/Diagnostics.cs（3,312 行）

| 行 | 顶层类型 |
| --- | --- |
| 20 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 308 | 真拖一笔（和 --predicttailtest 同一套注入） |
| 337 | ③ 超时退回：等过保持窗口，并持续渲染（Tick 挂在每帧渲染里） |
| 353 | 合成笔（自检注入用） |
| 834 | 延时实测：笔尖动 → 像素亮 |
| 836 | 为什么要一个专门的模式：性能面板上的"输入到上屏"是一个 EMA，看得见趋势 |
| 903 | 时间轴口径（纯函数，先钉死再进会话） |
| 931 | ① 时间轴：开始 / 各时刻的"出完条数 + 前缀进度" |
| 1005 | ② 暂停 / 倍速 / 播完自动停 |
| 1036 | ③ 只读 ＋ 点画布 = 暂停/继续（不落墨） |
| 1052 | ④ 控制条：逐热区 |
| 1093 | ⑤ 编辑动作 / 翻页：先退出回放 |
| 1099 | ⑥ PPT 回放（当前页）＋ 与 PPT 条/菜单的冲突 |
| 1262 | 签名：往返一致要比"每一条的对象"逐项相同，不是只数条数 |
| 1356 | 保存 → 清空 → 打开：逐项一致 |
| 1369 | 打开前备份：改一下再打开，备份里必须是"打开前"那一份 |
| 1392 | 坏文件 / 版本过新：明确失败、文档一个字节不动 |
| 1410 | 空板书：保存被拒（不产生空文件） |
| 1417 | 备份轮转：最多 5 份 |
| 1421 | 历史清理（墨迹 B）：按保留期清缓存；**永不动当前板书** |
| 1473 | 放映中：两条都置灰（PPT 有自己的存取） |
| 1492 | 「保存…/打开…」的分派（2026-10-16 合并入口）：按扩展名走对路 |
| 1569 | ① 映射：纯函数先钉死 |
| 1638 | ② 上屏：对齐用户在 WPF 里画的那三条线 |
| 1709 | 下面四条是**对着用户那三条线**比的（这就是"和 Windows Ink 对齐了没有"） |
| 1753 | ②.5 压感开关（2026-10-01，批次 0.2） |
| 1816 | ③ 命中与回退：按"这一笔自己的最粗处"算 |
| 1879 | ④ 存档：v10 往返 + 真·v9 老文件 |
| 2255 | ① 画法：真机拖一个外框 |
| 2297 | ② 手柄：四轴端 + 原点、无旋转柄、不留后门 |
| 2324 | ③ 屏幕：轴真的上屏、框里是空的 |
| 2336 | 拖原点：**整组平移**（2026-11-03 用户确认；四根半轴长度一个都不变） |
| 2378 | 四个轴端：各自只改自己那一截（正负半轴可以不一样长） |
| 2442 | 紧框就是"定义点的外接 + 半笔宽"（**刻度取消之后不该再虚报那一截**） |
| 2455 | ③b 原点吸附：画布中心 / 边（2026-11-03） |
| 2533 | ④ 网格：开着比关着**屏幕上真的多了那些格线** |
| 2567 | ⑤ 数轴：水平锁 + 右端箭头 |
| 2625 | ⑤ 格距手柄（**开网格才有**）：拖动 / 夹范围 / 一步撤销 |
| 2708 | ⑥ 存档：v9 往返 + 真·v8 老文件 |
| 3130 | ⑥ 运行日志（2026-10-16 用户定） |

## src/InkTeach/SelfTests/E2E/DocMem.cs（792 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `internal sealed partial class App` |
| 24 | `private sealed class DocMemSample` |
| 55 | `private sealed class DocMemPeakSampler : IDisposable` |

| 行 | 段落 |
| --- | --- |
| 19 | 数据结构 |
| 116 | 主流程 |
| 300 | 读数 |
| 424 | 报告 |
| 775 | 小工具 |

## src/InkTeach/SelfTests/E2E/Documents.cs（1,591 行）

| 行 | 顶层类型 |
| --- | --- |
| 25 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 230 | ⚠ 探针读的是**屏幕合成结果**。老版这里靠"开白板当不透明底"—— |
| 319 | 造一张 100×50 的"左红右蓝"旗子：好认旋转方向。 |
| 768 | 深色护眼（2026-11-23）：菜单第 2 项开 / 关 |
| 1201 | 契约（用户 2026-11-15 定）：文档模式 = 放映—— |
| 1293 | 真机数据（122MB 扫描型 PDF）：一页要 270~900ms。这条线程就是为那种页存在的。 |

## src/InkTeach/SelfTests/E2E/Erasers.cs（1,004 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 112 | 0. 精细档（2026-11-03）：两种橡皮的最前面各多一档 |
| 122 | 0. 形状与落点反馈 |
| 142 | 1. 一条横线抹一下：应该变成两段，切口停在框外 |
| 183 | 2. 撤销 / 重做：同一个对象，区间表清空 / 回来 |
| 196 | 2b. 同一笔擦两刀 / 重复擦已经擦过的地方 |
| 229 | 3. 整条在框里 / 完全没碰到 |
| 254 | 4. 图形：碰到就**熔成笔迹再切**（用户 2026-09-15 定：断开也要单独算） |
| 294 | 4b. 图形的"熔"必须是**一整组、外形逐笔不变** |
| 340 | 4c. 双曲线：两支之间**不许连出假线**，渐近线熔完还是虚线 |
| 382 | 4d. 圆柱：熔出来是 5 笔（顶圈 / 下半圈 / 两条母线 / 虚线半圈） |
| 408 | 4e. 擦在**空白处**（轮廓够不着）→ 图形原封不动，连熔都不熔 |
| 428 | 4b. **双曲线的渐近线：橡皮必须擦得到**（用户 2026-09-21 报的 bug） |
| 471 | 5. 一次拖拽扫过 5 条 = 一步撤销 |
| 499 | 6. 上屏像素 |
| 500 | 6. 擦断之后是两条独立对象（**已知取舍：自交处会叠色**） |
| 537 | 7. 上屏像素（抓屏拍不到我们这层时会跳过） |
| 575 | 8. 手测台（--eraserlab）的记录链路：写进去的必须是"能算的数" |
| 600 | 9. 擦断之后"两截各自独立"（用户 2026-09-15 定的语义） |
| 662 | 10. 图像：两种橡皮都不碰（原则：图像是"内容"，不是笔画） |
| 706 | ① 曲线（下限 0.7 / 死区到 0.8 / 斜坡 / 封顶 2.5） |
| 718 | ② 后门：--eraserfixed 关掉动态 → 系数恒 1 |
| 725 | ②b 慢速/常规速度不忽大忽小（用户两轮反馈） |
| 743 | ②c 速度窗口：逐次估法很抖，窗口算出来要稳 |
| 763 | ②d 真拖那三条的"逻辑版"（不依赖鼠标/抓屏，跑哪儿都验） |
| 781 | ②e 停住 → 缓释（用户报的"停住不回落、再轻动一下猛变小"） |
| 814 | ③ 看的框 = 擦的范围（同一份尺寸：拖动中跟速度、悬停回基准） |
| 828 | ③④⑤ 真机拖动（合成鼠标，走产品的指针路径） |
| 923 | ⑤ 整笔擦不受速度影响 |
| 951 | ⑥ 严丝合缝：框有多大，墨就擦到哪儿（系数钉成 2.5，不受手速影响） |

## src/InkTeach/SelfTests/E2E/InkMotion.cs（2,584 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 62 | ① 画法：真机**一笔拖**画一条抛物线 |
| 112 | ② 几何算式（直接摆点，不走工具） |
| 116 | 抛物线：顶点 (400,400)、**开口向上**、经过点 (700,250) → p = 300 |
| 156 | 双曲线：中心 (1200,500)，第一步"拖出渐近线框 (320,240)" |
| 228 | 正弦：起点 (300,1000)；拖出 **480 宽 × 100 高 = 一个周期 + 振幅** |
| 262 | 余弦：起点 (300,1400)（**峰顶**）；拖出 480 宽 × 200 高 = 一个周期 |
| 288 | 波浪线（2026-09-20 第十六批，用户："还有一个另外的很多周期的波浪的弦函数线"） |
| 340 | 正切（2026-09-20 第十五批，用户："可以画正切"） |
| 405 | 不变形：**同一个比例放大一倍** → 曲线逐点也放大一倍（形状一个字不变） |
| 448 | 圆柱 / 圆锥（2026-09-20 第五批：照 InkClass 的 case 6/7） |
| 486 | 圆台（2026-09-20 第十三批，用户："再加一个圆台"） |
| 520 | 球（2026-09-20 第十四批，用户："在加入球"） |
| 558 | 长方体 / 四面体（2026-09-20 第五批：照 InkClass 的 case 9/26，**两笔**） |
| 598 | ③ 手柄：四种曲线走**常规操作**（2026-09-20 第五批） |
| 651 | ④ 编辑：曲线走**通用框**（只动变换，不动几何） |
| 870 | ⑤b 四种开口：**真机拖出来**（用户 2026-09-20 问"是不是应该有四种"） |
| 925 | ⑤c. 正切：真机一笔拖出来 |
| 974 | ⑤d. 波浪线：真机一笔拖出来（拖多长画多长） |
| 1010 | ⑤e. 椭圆（带焦点）：真机一笔 ＋ 焦点 ＋ 拖 P |
| 1059 | ② 两个焦点：c² = a² − b²，且落在**长轴**上 |
| 1067 | ③ P 在椭圆上：\|PF₁\| + \|PF₂\| = 2a（椭圆的定义） |
| 1087 | ⑤ 主几何笔数：默认 3 笔；对象打开焦点三角形后 4 笔；都不走辅助槽 |
| 1101 | ④ 拖 P：模型里的角变了、"和"照样 2a、一步撤销回得去 |
| 1142 | ⑥ 存档：往返 ＋ 真 v11 老文件 |
| 1291 | ⑦ 删除 / 换方向之后不留残影（用户 2026-09-20 报的） |
| 1380 | ⑧ 双曲线**两笔拖动式** |
| 1499 | 换工具 = 半成品作废：那条画了一半的必须**当场丢掉** |
| 1520 | 换工具之后重新画 = **新的一条**（不是接着上一条的大小改） |
| 1531 | 第 2 笔拖到"更竖"的位置 → **上下双曲线**（焦点在 y 轴） |
| 2073 | 湿墨延时对照（--lagtest） |
| 2353 | 手机 120Hz 录像对照（--camlag） |

## src/InkTeach/SelfTests/E2E/InkShape.cs（1,562 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 390 | 墨不能超出脏区（残影防线） |
| 405 | 兜底：90° 折角在屏幕上真的画出来了（白板 + 拐角窗口） |
| 477 | ① 单击：一个采样点 → 一个圆 |
| 488 | ② 短拖（2 个采样点）：两端都是半圆 |
| 509 | ③ 起笔连报重复坐标：方向不能翻车 |
| 525 | ④ 真的画到屏幕上再数一遍像素 |
| 708 | ① 屏幕层：三种线型上屏后的墨量 |
| 750 | ② 交互层：面板那一行真的能改、该跳过的会跳过 |
| 794 | 点那一行：**全程走真路** |
| 869 | ②b 画布上点一条线能不能选中（实线 / 虚线都试） |
| 894 | ②c 笔的线型开关：画之前选 vs 画之后改 |
| 939 | ③ 存档层：写文件读回来线型还在 |
| 1016 | 棱柱自检（2026-09-20 第十一批，用户提的，见 计划-图形工具.md §32） |
| 1101 | ①②③ 数学层：四个 n 各造一个 |
| 1155 | 用户 2026-09-20 要求的三条（每一条都是一个"看着不对"的现场） |
| 1191 | ④ 棱锥 / 棱台：和棱柱**同族**，只换"顶面怎么来" |
| 1214 | 顶面那一份点 |
| 1242 | 棱的条数：棱锥少一圈顶面，所以是 2n 而不是 3n |
| 1251 | 被挡住的条数：和棱柱**同一张定值表**（判据是同一条） |
| 1257 | ⑤ 真机：第 2 笔的直 / 斜 |
| 1321 | 棱锥 / 棱台：**同一套动作、同一个吸附**，只是胶囊上的字和"顶上那点"不同 |
| 1364 | ⑥ 档位 ＋ 长方体没被碰 |
| 1461 | 棱柱出图（2026-09-20 第十一批）：`--prismshow <路径>` |

## src/InkTeach/SelfTests/E2E/Navigation.cs（1,154 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 22 | 直角掉色自检 |
| 201 | ① 页高 |
| 208 | ② 翻一屏 = 相机正好走一屏 |
| 221 | ③ 往下永远还有一屏（连翻 6 次都成） |
| 232 | ④ 回来；到顶后再上翻必须"什么都不做" |
| 242 | ⑤ 翻页前后，文档里一个坐标都不变（证明"没做分页"） |
| 288 | ⑥ 滚轮仍是细粒度（一格 72 逻辑像素，不是一格一屏） |
| 302 | ⑥.5 ←→：**没选中时也是翻页**（2026-10-05 用户定） |
| 319 | ⑦ 翻完屏幕上真的换了内容（屏幕取点） |
| 383 | ⑧ 清空之后**留在原地**（用户 2026-09-17 问："如果我的焦点在第 12 页， |
| 911 | 上一笔 A：左侧场景是"一竖"（跨过第一列分块边界 x=256，带小摆动）， |
| 937 | 基准：A 落定之后的整块区域 |
| 952 | 【关键】两缓冲比对：同一块**静止**内容，强制渲染两帧（连续两次 Present |
| 974 | 下一笔 B：默认从 A 的左上斜穿到右下；左侧场景在 A 左边再竖写一条 |
| 1078 | 滚动阶段（--left）：内容垫够两屏 → 滚 5 格，按"S 像素整体平移"逐行对； |

## src/InkTeach/SelfTests/E2E/NoiseMeterTest.cs（796 行）

| 行 | 顶层类型 |
| --- | --- |
| 14 | `internal static class NoiseMeterTest` |

| 行 | 段落 |
| --- | --- |
| 27 | --noisetest |
| 485 | --noiseshow |

## src/InkTeach/SelfTests/E2E/PanelAndKeys.cs（6,630 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 61 | 投影曲线：**没有"袋状"硬边**（用户 2026-10-01 报的"菜单栏周围半透明黑影袋子"） |
| 93 | ⓪ 贴边隐藏 + **刚启动**：不许一上来就收（用户 2026-09-17） |
| 136 | 露头状态下"写一笔"：面板**不许自己蹦回来**（用户 2026-09-18 报的） |
| 160 | 反过来那一半也要钉住：**面板开着的时候写字，不许它自己收** |
| 196 | 贴边隐藏**只认底边**（用户 2026-09-30："只要拖动到底边或者离底边很近才贴边隐"） |
| 294 | 回归（2026-12-28）：贴边隐藏露头态触摸按把手唤出，不许误判拖动 / 锚点跳动 |
| 381 | ① 启动默认态：**展开 ＋ 贴屏幕底边、水平居中** |
| 415 | ①b 收起态：球真的在屏幕上，而且是个 Tokens.Ball 的方（圆） |
| 422 | 收起球里那两个比例：**笔图标不许碰到色圈** |
| 458 | ② 点球展开：动画期间必须连续出帧 |
| 482 | ③ 展开后的尺寸：算出来的宽，不是一个拍脑袋的数 |
| 509 | ④ 点"笔"那一格：引擎状态真的变了（走的是命令通道） |
| 516 | ⑤ 输入拦截：面板内不落墨，面板外照常落墨 |
| 531 | ⑥ 属性卡片：笔的色片 / 粗细 / 线型（2026-12-09） |
| 627 | ⑥.0 自定义色槽（2026-10-23）：白色格换成可持久化的自定义色 |
| 784 | ⑥.2 橡皮卡片：类型 2 段 + 5 档大小；改橡皮不动笔宽 |
| 845 | ⑥.3g "两张纸"（2026-10-09）：文档开着时白板格 = 开板/关板，板盖在文档上面 |
| 908 | ⑥.3b 主条那几格"选中显示选中什么"（2026-09-26） |
| 1010 | ⑥.4 截图那一格真的接上了（用户 2026-09-17："截图功能还没有接进来"） |
| 1093 | ⑥.5 主条垃圾桶（清空当前页）与选择条的全选 |
| 1188 | ⑥.6 撤销/重做的**灰度**（用户 2026-09-17："撤销重做灰度"） |
| 1223 | ⑥.8 白板 ☰ →「白板背景…」二级浮层（2026-12-10） |
| 1324 | ⑥.10 白板格：**纯开关**（2026-12-10 起，两下循环） |
| 1367 | ⑥.11 笔 / 荧光笔：**已经是它了，再点一下换下一个颜色**（用户 2026-09-27 定） |
| 1416 | 荧光笔：独立的那张亮色表（8 色，卡片） |
| 1467 | ⑥.12 选择格：**已经是它了，再点一下换下一档** ＋ **双击 = 全选**（用户 2026-09-27 定） |
| 1539 | 双击 = 全选 |
| 1573 | ⑥.7 白板和穿透**互斥**（用户 2026-09-17 问："鼠标和白板是不是也应该互斥"） |
| 1592 | ⑥.7b 退出穿透时的板态恢复（2026-09-30 用户拍板） |
| 1626 | ⑥.7c 穿透模式下工具键一律不响应（2026-09-30 用户拍板） |
| 1693 | ⑥.6 放映时白板那一格**仍然只管白板**（用户 2026-09-26 更正： |
| 1699 | ⑥.5 进放映那一刻：面板**自动展开**；没定过位置的回默认处（2026-09-27 定，2027-01-01 改） |
| 1791 | ⑦ 「更多」面板：开合、页签、深色主题、贴边隐藏 |
| 1823 | 启动器：格子/底栏逐格点得通（"加一格漏一处"用这条兜住） |
| 1870 | 「最近文档」：主页那条已删除，改成第 7 格的独立页 |
| 1976 | 分类 + 每组最多 4 条 + 行命中 |
| 2025 | 板书组：点一行 = 关面板并打开那份 .inkb |
| 2345 | ⑦.1 模态的收口：新版设置页点面板外不关闭（方便预览/拖动）， |
| 2405 | ⑦.15 球贴左/右边：那里**藏不动**，所以必须还是球（不是纯色把手） |
| 2465 | ⑦.5 界面档位与钉住 |
| 2695 | ⑥ 收起来，然后空闲必须 0 帧 |
| 2715 | ⑥.6 悬停提示（Tooltip；2026-10-02） |
| 2754 | 收窄后的清单不变量：该有的有、该没有的没有（2026-10-02 第二轮） |
| 2799 | 触摸长按（2026-10-02 第二轮）：主流四步手势 |
| 2864 | ⑦ 拖动**不吸附**（用户 2026-09-30："拖到任务栏下面自动靠底边这种不用了"） |
| 2900 | ⑦.2 锚点：**球不动、带子往右长**；顶到右边就整条夹回屏幕内 |
| 2983 | ⑧ 「更多」面板里的「重启软件」：先暂存板书，再拉起新进程（这里只记一笔，不真拉） |
| 2987 | ⑨ 偏好落盘：改过的写进 settings.json，重开界面读得回来 |
| 3303 | 课堂实时分贝仪：更多第 1 排第 4 格（14）入口开关闭环；AI 面板仍从自检入口直接打开 |
| 3392 | 文本工具：橡皮前入口、点画布输入、自动换行、空框清理、更多兜底 |
| 4058 | A. 每一段都点得到 |
| 4135 | 指针停在**任何一行**上，带子都得留得住（不许收） |
| 4213 | 名单一致性：三份"图形"判据必须一一对应 |
| 4288 | A2. 抛物线那格：**合并卡，画前不再切档** |
| 4328 | A3. 直线那一段：**再点一次 = 换一档线型** |
| 4428 | A4. 焦点椭圆 / 双曲线：**合并成一张卡，默认态直接画** |
| 4556 | 焦点椭圆：合并卡，默认只带两颗焦点点、焦点三角形关 |
| 4617 | A5. 坐标系那格：**再点一次 = 换一档（带网格 / 不带网格）** |
| 4710 | B. 图形**一个热键都没有**（用户 2026-09-19 定） |
| 4745 | C. **每一个有入口的图形**都真拖一笔，画出来就是那一种 |
| 4799 | D. 主条那一格的图标跟着种类变 |
| 4817 | D2. 没选中图形工具时，这一格画的是**通用图标** |
| 4954 | ① 悬停要能到界面 |
| 4961 | ② 悬停坐标必须是"逻辑屏幕"，不能是画布坐标 |
| 4978 | ③ 不穿透：面板内点击归界面，且不许画出一笔 |
| 4992 | ④ 不穿透：界面"看见了但不吃"的那一半也不该落墨 |
| 4999 | ⑤ 不穿透：面板外照常画线 |
| 5008 | ⑥ 穿透：面板内点击必须由界面收下（这就是这次要修的那条） |
| 5028 | ⑥.5 重新武装（2026-10-09 收编老红） |
| 5037 | ⑦ 穿透：面板是界面的地盘，"看见但不吃"也不许漏给下层 |
| 5048 | ⑧ 穿透：面板外交下层 |
| 5057 | ⑨ 界面驱动的动画必须拿到连续帧，停下之后必须回到零帧 |
| 5088 | ⑩ 命令通道：新加的三条命令走一遍，状态读得回来 |
| 5115 | ⑪ 界面看到的"屏幕"必须和 IUiHost.Screen 是同一个 |
| 5126 | ⑫ 界面抛异常不许留死局：重建 → 重启 → 兜底，而且板书不许丢 |
| 5190 | 诊断（不计红绿）：穿透的两种实现方式各自牺牲了什么 |
| 5270 | 1. 默认表 |
| 5295 | 1.5 2026-10-05 新增键位：白板开关 / 选中缩放 / 重做别名 |
| 5314 | 截图键 2026-10-16 用户定：`Ctrl+S`（全世界的"保存"）→ `Ctrl+Shift+A` |
| 5375 | 2. 按键解析 |
| 5388 | 3. 冲突检测 |
| 5412 | 4. 落盘 / 读回 / 坏文件 |
| 5453 | 5. 真机注册结果 |
| 5459 | 6. 快捷键总表：文档不许落后于代码 |
| 5471 | 6. 动作路由：id ↔ 动作 ↔ 键 一一对应 |
| 5488 | 7. 批注内真按一次键（走窗口消息 → 键盘模式 → 动作） |
| 5524 | 8. 白板开关 Ctrl+B：和点白板格同一条命令（含"开板顺手退穿透"） |
| 5550 | 8.5 白板滚轮三态：平滑滚动 / 整页翻页 / 关闭 |
| 5602 | 9. 设置→快捷键：可视化改键 / 两层冲突检测 / 清空落盘 / 穿透态全局唤醒 |
| 5985 | ① 基线：还没截图，键盘在我们这儿 |
| 5990 | ② 隐藏窗口截图：进屋那一瞬藏过窗口（漏要前台的正是这一步） |
| 6002 | ③ 隐藏窗口截图：拖框 + 真按 Enter 确认 |
| 6018 | ④ 截图（连批注）：同一套 |
| 6029 | ⑤ 焦点被抢走 → 回到批注态要得回来 |
| 6049 | ⑥ 真按 Ctrl+=：OEM 等号键 + 选中缩放（2026-10-05 新增） |
| 6211 | ① 打开：盘心 = 按下那一刻的指针 |
| 6218 | ② 死区（没移动）松手 = 取消 |
| 6228 | ③ 划向正东 =「下一色」：红 → 蓝 |
| 6241 | ④ 在别的工具上点北（常用色，默认 = 红）= 切回笔 + 那个颜色 |
| 6253 | ⑤ 北格 = 常用色：已经是它时再点，还是这个色（不循环） |
| 6262 | ⑥ 其余扇区（v3：东北=荧光、南=橡皮、西=上一色、东南=框选、西北=撤销） |
| 6290 | ⑥.1 西北 = 撤销一步 |
| 6311 | ⑥.2 西南 = 清屏：单击即清（不再要按住 0.8s；只清当前页、一步可撤销） |
| 6357 | ⑥.5 v3 排序与扇面几何（2026-10-25 定稿；2026-11-16 北格改名常用色） |
| 6373 | ⑥.6 活色带（2026-11-16）：盘上的颜色格跟主条那排色片走 |
| 6418 | ⑦ 跨扇区滞回：出界 9° 以内不跳扇区 |
| 6432 | ⑧ 穿透里照样能呼出：这是"把笔从下层抢回来"的入口（2026-10-04 用户定） |
| 6472 | ⑨ 写字中（笔尖在屏上）不响应 |
| 6479 | ⑩ 松键轮询：放映那条路没有 KeyUp，靠每帧 GetAsyncKeyState |
| 6487 | ⑪ 呼出盘现在是常驻全局键（Ctrl+Alt+Shift+Q），放映临时表里不重复挂 |
| 6500 | ⑫ 真键盘 + 真鼠标：全局热键那条路（RegisterHotKey → WM_HOTKEY → 打开） |
| 6536 | ⑬ 真键盘：先松修饰键（盘还在）→ 松开 Alt/Shift 后按 Esc 取消 |
| 6561 | ⑭ 真键盘 + 穿透：开着穿透按 Ctrl+Alt+Shift+Q 也能调出笔来 |
| 6583 | ⑮ 真键盘：西南清屏，松手即清（2026-11-16：不再要按住 0.8 秒） |

## src/InkTeach/SelfTests/E2E/PdfExportTest.cs（794 行）

| 行 | 顶层类型 |
| --- | --- |
| 15 | `internal sealed partial class App` |

## src/InkTeach/SelfTests/E2E/PptStorage.cs（3,013 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 458 | ① 进放映 |
| 469 | ①.1 空页翻页：**一次盘都不碰**（2026-11-23 卡顿收口） |
| 484 | ①.2 危险顺序：**面板先开着，PptMode 才打开**——第一次定位不许被顶走 |
| 519 | ①.5 放映临时全局键 × 穿透：穿透期间让给下层（用户 2026-09-30 定） |
| 574 | ①.6 悬停提示：页码格 / ◀ / ☰ / 菜单（2026-10-02，2026-11-15 加 ☰） |
| 627 | ② 每页一套 + 页内滚动 + 鼠标滚轮三态 |
| 712 | ③b 橡皮「清空墨迹」= 只清**当前页**（2026-10-25 用户定） |
| 735 | ④ 清除全部墨迹 = 清掉**所有页** + 一步撤销（2026-10-14 用户定的统一口径） |
| 748 | 撤销栈仍按页（参考 InkClass 的 TimeMachineHistories[页]） |
| 769 | ⑥ 退出放映：写盘 + 回桌面 |
| 784 | ⑨ 没有 PPT 时：一个字都不发生 |
| 796 | ⑦ 再进放映：从盘里读回（模拟关掉软件再打开） |
| 807 | ⑧ 界面按钮那条路：命令走 PPT、页跟着变 |
| 817 | ⑧.2 放映 + 未开白板：**↑↓←→ 全部给 PPT 翻页**（兼容翻页笔，2026-11-23） |
| 873 | ⑧.5 PPT 控件条（PptBar）：2026-09-26 定形态，2026-11-15 拆出 ☰ |
| 964 | P3.4c Profile 锚点 opt-in（pptPageBar）：锚点/偏移/items(focus) 驱动几何， |
| 1031 | 回归（2026-12-28）：触摸首点箭头即翻页，抬起后悬停高亮清零（不卡灰） |
| 1097 | 页号面板：**每一个格子的悬停都要准**（用户 2026-09-27 报的） |
| 1294 | **拖起来了，松手就不许弹菜单**（用户 2026-09-27 报过"拖页码时弹菜单"） |
| 1313 | PPT 浮层（条 / 菜单 / 页号面板）上的光标：一律箭头 |
| 1334 | 菜单：**点最右 ☰ 开**（2026-11-15）；七项逐项点一遍 |
| 1372 | 穿透开着时，条仍然归我们 |
| 1413 | 回归（2026-12-28）：接输入小窗 WM_LBUTTONDOWN 兜底（首触降级成左键） |
| 1471 | 回归（2026-12-28）：主覆盖层 WM_LBUTTONDOWN 兜底（非穿透 + 条可见） |
| 1588 | ⑦.1 主条外面的「结束放映」独立尾按钮（2026-12-13） |
| 1624 | 兜底：读不到 SlideID 时用负页码当键（参考 Ultra 的 GetStrokeCacheKey） |
| 1631 | 白板独立纸 × PPT：背景翻页 / 结束放映都不打断白板 |
| 1815 | ⑩ 左右边缘翻页条（做法 1：九宫格严格所见即所得；仅左右对称档保留对侧精简条） |
| 1883 | P3.4c Profile 锚点 opt-in（pageEdge）：对侧贴边 + 纵向锚点；清空恢复旧几何 |
| 2056 | 聚焦放大：开 = 冻结整屏 + 相机 1:1；缩放/平移夹在冻结图里；退出 = 相机还原 |
| 2248 | 放映期间笔 / 手指按下不抢前台 |
| 2268 | WPS 读空期：放映窗还在就绝不收工具栏 |
| 2295 | 放映中换了一份演示文稿（COM 的 Key 变了） |
| 2332 | 折线草稿必须在旧页保存、旧稿页槽清空之前提交 |
| 2369 | 白板背景二级浮层必须进脏区 |
| 2387 | 拆分条接输入小窗（希沃经典底角对称 / 一体跟随）：穿透下不得盖住主工具条与红色尾按钮 |
| 2682 | 老文件兼容：v2（每条笔画多一个"笔锋预设"字节）必须还能打开 |
| 2805 | 0. 没选中时不该动剪贴板 |
| 2811 | 1. 造三条要复制的东西 |
| 2838 | 2. 复制 → 读回对象 |
| 2870 | 3. 同一份剪贴板里那张图（给外部程序的兜底） |
| 2898 | 4. 智能粘贴：有对象 → 粘成对象 |
| 2940 | 4.5 翻到别处再粘：落在当前屏，不把人拽回原件（2026-11-03） |
| 2958 | 5. 只有图（没有对象格式）→ 退回"当图粘" |

## src/InkTeach/SelfTests/E2E/ProfileTest.cs（873 行）

| 行 | 顶层类型 |
| --- | --- |
| 13 | `internal static class ProfileTest` |
| 767 | `internal sealed class ProfileTestHost : IUiHost` |

| 行 | 段落 |
| --- | --- |
| 86 | P3.3b2：active.txt 驱动启动主条/副栏；保存时保留 Profile 其它表面/偏好 |
| 88 | P4a：Profile Preferences 承载界面偏好（优先/回退/写回/legacy 守卫） |
| 90 | P3.4c-part2：三区运行时 override（mode 切换/覆盖合并/回退/禁用/持久化） |
| 92 | S1 收尾：竖条/主栏文字/副栏纯图标/拖动后切档回锚点/mode override 还原 |
| 94 | R5 P2：新老用户分流默认界面（全新用户黄金默认 / 老用户 100% legacy） |

## src/InkTeach/SelfTests/E2E/Selection.cs（3,245 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 656 | 方案 A 的另一半：旋转中**留**旋转柄与度数标签 |
| 708 | 多选拖动：框是**轴对齐并集**，拖动中同样要跟着内容走 |
| 736 | 缩放手势也走同一条"摘出去"的路，但**装饰不收** |
| 760 | 单选一个**转过角度**的对象：框也必须是轴对齐的正矩形 |
| 823 | 操作条第二轮（2026-09-16）：九格 / 收起 / 提示条 / 颜色面板 / 锁定 / 层级 |
| 1098 | 选中逻辑三连测（用户点名要的）：一条 / 多条 / 里面混着图片 |
| 1184 | ⑩ 键盘微调 / 缩放（2026-10-05）：连续动作合并成一步撤销 |
| 1321 | ② 现在的拖动路径（方案 B：拖动预览） |
| 1427 | 0. 切换方式 |
| 1436 | 1. 80% 边界（79% 不选 / 81% 选） |
| 1471 | 2. 贴边＝无限延伸 |
| 1492 | 3. 图形按**轮廓**判，不按两个端点 |
| 1519 | 4. 图像按四个角判 |
| 1531 | 5. 被擦掉的那一段不算墨 |
| 1546 | 6. Shift 加选 / Alt 减选 |
| 1563 | 7. 引擎那条路（按下 → 拖 → 松手） |
| 1578 | 8. 拽着不放时屏幕上真有那根线（差分判据，抓屏拍不到就跳过） |
| 1636 | 9. 切回矩形：同一个手势变成"碰到就选" |
| 1739 | 旋转 90°：宽高应该互换 |
| 1757 | 操作条命中 |
| 1776 | 导出：**点一下直接走导出，不再开自己的格式面板** |
| 1877 | 小对象：最小操作框（2026-10-05 用户："太小还用这么大的点不合适"） |
| 1919 | 四角拖动：锚点不动，被拖的角跟手 |
| 1937 | 边中点：只动一个轴（这就是"左右拉伸 / 上下拉伸"） |
| 1944 | 拖过头：停在**最小尺寸**（12 逻辑像素短边），不翻转、不缩成小点 |
| 1955 | Shift 等比 |
| 1960 | 旋转：绕选区中心转，长度不变 |
| 1969 | 旋转吸附 |
| 1978 | 镜像：只能从矩阵入口来 |
| 2015 | A. 数学层 |
| 2099 | B. 真机层 |
| 2212 | C. 方向 + 不设上限（用户 2026-09-15 定的） |
| 2634 | 0. 进入取景（8.3.1，照微信）：点格子只出模式条；点模式段 = 进屋 |
| 2662 | 0b 右上角「✕ 取消」：触摸屏没有 Esc / 右键，得有颗点得到的出口 |
| 2746 | ①b Esc = 退出取景、**还给进来之前的工具**（不落图，8.3.1） |
| 2758 | ①c 调整：拖右下角手柄 → 确认出来的图就是框最后的大小 |
| 2774 | ①d 双击框内 = 完成（微信的手感，8.3.1） |
| 2791 | ①e 方向键微调框（8.3.1；投影上鼠标很难微调一格） |
| 2802 | ② 第二种模式：**截图**（连批注一起拍） |
| 2847 | ③ 贴到白板（2026-11-22）：单题摘录批注的主路径 |
| 2916 | ③b 回归：停在第 1 页、后面几页已有内容时，贴到白板必须真的落到新页 |
| 2964 | 全屏截图：一进来就套满整个虚拟桌面（还能拖边角改） |
| 2980 | 保存截图：编码/写盘（自检不弹另存为） |
| 2993 | 截图模式跨重启记忆（2026-12-26） |
| 3058 | ④ 截屏确认条「贴到白板 ▾」下拉记忆 + 贴当前页不翻页 + 默认选中（2026-12-28） |

## src/InkTeach/SelfTests/E2E/SettingsAudit.cs（776 行）

| 行 | 顶层类型 |
| --- | --- |
| 23 | `internal static class SettingsAudit` |
| 622 | `internal sealed class AuditHost : IUiHost` |
| 699 | `private class AuditCommands : DispatchProxy` |
| 718 | `private sealed class AuditAiApi : IAiApiUiService` |
| 762 | `private class NoopCommands : DispatchProxy` |

## src/InkTeach/SelfTests/E2E/ShapeConicVerify.cs（755 行）

| 行 | 顶层类型 |
| --- | --- |
| 10 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 13 | 2026-12-23 实机复测（第二轮）录视频验证：逐帧离屏出图（f000.png…）→ ffmpeg 逐段合 mp4 |
| 586 | 拖格点手柄：往内拉 → 格距变小、网格变密；一步撤销；往外拉夹到上限 |
| 629 | 开关坐标系：面板卡片不往上顶 / 往下挤 |

## src/InkTeach/SelfTests/E2E/ShapeContextPanel.cs（3,116 行）

| 行 | 顶层类型 |
| --- | --- |
| 10 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 767 | 竖直椭圆：把上端点往上拖，越过长半轴后读数从 b 变 a |
| 801 | 坐标系朝向：一律 x 右 / y 上 |
| 817 | 纵向双曲线：实半轴手柄在**上**顶点（实轴正方向 = 屏幕上） |
| 969 | 智能数轴 |
| 1046 | 坐标系·四向独立拉轴 + 网格步长锁定 |
| 1092 | P1 阶段 1：全系立体几何统一上下文面板 E2E（2026-12-25） |
| 1528 | P1 阶段 2：空间直角坐标系统一上下文面板 E2E（2026-12-25） |
| 1636 | P2 阶段 1：平面几何 2.0 三角形 & 圆统一上下文面板 E2E（2026-12-26） |
| 1882 | P2 阶段 2：高中「单位圆（三角函数线）」+ 概率统计「正态分布曲线」统一上下文面板 E2E（2026-12-26） |
| 2266 | 收官增强 2：高三导数「自定义函数表达式」统一面板 E2E（默认态 / 主行与溢出 / 开关撤销 / 手柄 / 几何） |
| 2444 | M2：一体化公式编辑器浮层（主行打开 / 384 宽 / 槽位 ≥36dp / 页签母图 / 触控键盘 / 实体键盘直通 / 一步撤销） |
| 2549 | M3：含参自定义函数 $f(x; a)$ 参数滑块副行 E2E |
| 2580 | 1) 含参公式 → 卡片下方自动出现参数滑块副行（≥336dp、轨道 ≥110dp） |
| 2623 | 2) [−]/[+] 步进 ±0.1，一步撤销 |
| 2638 | 3) 量程 [±5] 循环 ±5→±10→±2，并自动夹紧当前 a |
| 2661 | 4) [▶/⏸] 播放往复动画：不产生撤销历史；暂停后值保持 |
| 2684 | 5) 轨道拖动：跟手、一步撤销、绝不带动整个函数移动 |
| 2723 | 6) 公式编辑器选入含参模板提交：a 非法回 1、副行自动出现 |
| 2766 | 图像变换 2.0：13 类函数主行直达 + 单卡独立浮层 E2E |
| 2931 | 收官增强 1：统一面板「更多」最底部「设为默认样式」E2E（保存偏好 / 全关恢复极简 / 关闭弹层 / Toast） |

## src/InkTeach/SelfTests/E2E/ShapeElemFuncVerify.Batch2.cs（643 行）

| 行 | 顶层类型 |
| --- | --- |
| 10 | `internal sealed partial class App` |
| 12 | `private sealed class ElemBatch2Drag` |

| 行 | 段落 |
| --- | --- |
| 55 | 一次函数 |
| 99 | 二次函数：拖动 + 演示 |
| 193 | 对勾函数：拖动 + 演示 |
| 287 | 区间最值标尺 |
| 390 | 三角函数统一面板 |
| 503 | 三角函数：多周期下拉 + 坐标系 X 轴延展 |
| 585 | --elemfuncshow 第二批离屏出图 |

## src/InkTeach/SelfTests/E2E/ShapeElemFuncVerify.cs（800 行）

| 行 | 顶层类型 |
| --- | --- |
| 7 | `internal sealed partial class App` |
| 11 | `private sealed class ElemCheck` |

| 行 | 段落 |
| --- | --- |
| 9 | 公共小工具 |
| 88 | 专项自检总入口 |
| 129 | 默认态 / 面板条目 |
| 255 | 手柄拖动 / 一步撤销 / 下拉 |
| 404 | 网格与格距手柄 |
| 459 | 演示态（重点防回归） |
| 614 | 弹层互斥 |
| 652 | 同坐标系原点吸附 |
| 706 | --elemfuncshow 离屏出图 |

## src/InkTeach/SelfTests/E2E/ShapeLibrary.cs（4,541 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 255 | A. 画一个矩形，把它存进图库 |
| 310 | B. 从主条「收藏」格打开面板（更多里不再放重复入口） |
| 327 | C. 面板里的缩略图真的画出来了吗（数屏幕像素） |
| 346 | D. 使用态：点卡=选中，点画布=放置 |
| 509 | E. 整理模式：勾选、删除、回收站 |
| 566 | F. 分类管理：改名 / 删除 / 新建 |
| 653 | G. 内容滚动（36 条，不再分页） |
| 726 | H. 收藏只留在主条；取消钉住后更多里不再有重复入口 |
| 750 | I. 页签 / 拖动 / 缩放 / 2×2 |
| 982 | J. 整理：整组移动 / 拖把手排序 / 全屏隐藏 |
| 1095 | K. 框选 |
| 1118 | L. 导入透明图片 / 贴纸（保留 alpha，往返不二次预乘） |
| 1175 | M. 收藏面板 ⋯「导入数学常用模板」：6 组入「数学模板」分类、切分类 + Toast、重复去重 |
| 1246 | A. 四种工具各拖一次 |
| 1300 | A2. 画完自动选中 ＋ 那个框只"收起来"，别的都不变 |
| 1436 | B. 拖动太短不产生对象 |
| 1463 | C. 吸附（数学层） |
| 1516 | 展开角（可以超过 180°、也可以是负数）的吸附：特殊角按 180° 周期 |
| 1566 | D. 拖端点（真机层） |
| 1657 | D2. 只点一下端点手柄（不移动）：线不许从屏幕上消失 |
| 1689 | D3. 拖端点中的框：与静止态**同一口径**（每边不再多 2 像素） |
| 1762 | E. 旋转过的直线：端点仍落在指针位置 |
| 1808 | F. 画线过程中也显示 α（真机层） |
| 1859 | G. 单选直线拖旋转柄：读数是 α（不是 Δ） |
| 1942 | 「可以无限转下去」那一组（用户 2026-09-18 澄清） |
| 2103 | G2. 姿态角（图形）：提取 / 吸附 0-90 / 矩阵与标签同角 |
| 2186 | 真机①：一个**转过 8° 的矩形**拖旋转柄 → 吸到 0°（水平） |
| 2226 | 真机②：一个**转过 52° 的椭圆**拖旋转柄 → 吸到 90°（竖的） |
| 2259 | 镜像过的图形：读数仍然以**眼睛看到的**为准（和矩阵同一个角） |
| 2288 | 直线仍然读 α（不是姿态角）；圆连姿态角这一档都进不去 |
| 2339 | 图像 / 笔迹 / 多选：仍然读转过的 Δ，而且**通用旋转的 ±3° 口径一个字没改** |
| 2409 | H. 直线/箭头的选中框：紧框（端点口径） |
| 2445 | 一条 **45° 斜线**，四个姿态：0°（没转过）/ 30° / 60° / 90° |
| 2504 | 上一轮那个现场那组数（同一条线、同一个角） |
| 2534 | 箭头：框必须包住头部的两个翅膀尖（它们不在两端之间） |
| 2565 | 不变的：矩形 / 图像（各转 30°） |
| 2596 | I. 圆：画法 / 手柄 / 紧框 / 命中 |
| 2604 | 画一个圆（真机：按下拖出半径） |
| 2637 | 造一个已知的圆，验手柄 / 紧框 / 命中 |
| 2686 | 拖圆内（含圆心位置）= 平移；圆心手柄已删，这里走的是框内整体拖动 |
| 2707 | 拖圆周点 = 只改半径（圆心逐位不变） |
| 2737 | J. 椭圆：画法变更 / 四个轴端点 / 紧框公式 |
| 2746 | 画一个椭圆（真机：按下=中心，横纵一起定半轴） |
| 2778 | 造一个已知的椭圆：手柄 / 只改一条半轴 / 最小值 / 紧框 |
| 2856 | 旋转 30° 后的紧框 = 参数化外接公式 |
| 2900 | K. 三角形：画法 / 三个顶点手柄 / 紧框 / 命中 |
| 2909 | 画一个三角形（真机：按下外框左上角 → 拖到右下角） |
| 2946 | 造一个已知的三角形：手柄 / 紧框 / 命中 / 拖顶点 |
| 3007 | 拖一个顶点：只动它、走快路、一步撤销 |
| 3047 | L. 平行四边形：三个顶点 / 第四个现推 / 紧框 / 命中 |
| 3056 | 画一个平行四边形（真机） |
| 3103 | 造一个已知的平行四边形：手柄 / 第四个角没有手柄 / 紧框 / 命中 |
| 3159 | 拖一个顶点：只动它，第四个角**仍逐位等于公式** |
| 3198 | L2. 读数：三角形三个内角 / 平行四边形两个夹角（规格 9.7） |
| 3222 | 数学层：一个**已知角度**的 30/60/90 三角形 |
| 3256 | 数学层：平行四边形两个夹角（互补） |
| 3273 | 真机：三角形**也改成"只在拖顶点时显示"**（用户 2026-09-20 定） |
| 3376 | 真机：平行四边形只**拖顶点时**显示两个夹角 |
| 3420 | M. 一族"特殊形状"吸附（规格 9.6） |
| 3441 | 三角形 · 等腰 |
| 3469 | 三角形 · 等边 |
| 3501 | 三角形 · 直角（被拖的那个角） |
| 3532 | 三角形 · 直角（**固定的**那个角） |
| 3545 | 椭圆 · 正圆 |
| 3562 | 平行四边形 · 菱形 |
| 3589 | 平行四边形 · 矩形（邻边垂直） |
| 3616 | 矩形 · 正方形（拖四角：改的是矩阵，不是点） |
| 3699 | 真机层：吸住时接在那条路上，而且提交的几何**精确**满足约束 |
| 3700 | 三角形拖顶点（真机）：等腰 |
| 3737 | 椭圆拖轴端点（真机）：正圆 |
| 3769 | 矩形拖四角（真机）：正方形 |
| 3799 | 整体移动 / 旋转**不吸**（规格 9.6 第一条硬要求） |
| 3900 | N. 存档：圆 / 椭圆 / 三角形 / 平行四边形读回来逐位一致 |
| 4018 | O. 拉伸中的形体完整性（缺块 / 残影） |
| 4224 | 顺手检查：三角形 / 平行四边形拖顶点、矩形拖角，有没有同类问题 |
| 4428 | E. 圆的圆心点：是墨迹，始终存在；圆只留圆周点手柄；椭圆没有圆心点 |

## src/InkTeach/SelfTests/E2E/ShapePanel.cs（846 行）

| 行 | 顶层类型 |
| --- | --- |
| 15 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 736 | 图形页：拖窄 + 拖矮（故意低于 5 行） |
| 769 | 收藏页：高度是另一份；缩到 1 行后照样记得 |
| 798 | 两页高度各一份：切回图形页仍是刚才的矮档 |
| 817 | 白板滚动后切页签：面板必须还钉在屏幕同一位置 |

## src/InkTeach/SelfTests/E2E/Touch.cs（2,745 行）

| 行 | 顶层类型 |
| --- | --- |
| 19 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 41 | ⓪ 手势 / 滚轮独立映射与双指防误触（无窗口直喂，先于合成输入可用性检查） |
| 348 | ⓪-1 三指关 + 四指橡皮擦：3 指不擦、4 指开擦且一步撤销 |
| 384 | ⓪-2 三指和四指都选橡皮擦：3 指开擦、第 4 指无缝并入不断批 |
| 419 | ⓪-3 三指选框选 + 四指选橡皮擦：150ms 内未移动升级为四指擦 |
| 451 | ⓪-4 四指点选 / 框选：命中对象拖动（最后一指抬起才提交） & 空白拉框出选区 |
| 519 | ⓪-5 四指呼出快捷盘 |
| 545 | ⓪-6 双指捏合 All / SelectionOnly / Off：画布、对象、聚焦路由 |
| 606 | ⓪-7 手掌大面积擦开关 |
| 707 | ① 不报面积的屏：单指一律当"写"（不误擦） |
| 716 | ② 双指纵滑 = 漫游：相机动、墨迹坐标一个没变 |
| 748 | ③ 桌面批注禁双指横滑翻页（不调 FlipPage、不误判成捏合） |
| 768 | ③b 白板双指横滑 = 翻页（一次手势只翻一页） |
| 798 | ④ 写字中途晚到的掌根（>300ms）= 忽略 |
| 814 | ④b 第一指已经画出去，第二指仍能升级（真机日志的主场景） |
| 836 | ④c 第二指 250ms 晚到、第一笔还短 → 仍升级（旧规则会 Ignore） |
| 855 | ⑤ 快速两指 = 手势：刚起头那一小笔被撤掉 |
| 874 | ⑥ 角色判定表（**面积不参与**）：1 指写 / 2 指手势 / ≥3 指擦 |
| 894 | ⑦ 三指一起落下 = 擦（不依赖面积；鼠标那把橡皮：整笔擦；落点 = 三指中心） |
| 916 | ⑧ 长按 0.5 秒 = 进入选择（长按在对象上 = 点选它） |
| 957 | ⑨ 选中后：双指 = **只缩放**（不含平移、不含旋转；旋转走拖手柄，见 ⑲） |
| 991 | ⑩ 单指漫游已取消：单指仍然是写字，不再拖动画布 |
| 1014 | ⑪ 收场干净：全抬起后状态复位，接着单指还能写 |
| 1022 | ⑫ 总开关关掉：只剩单指书写（内核开关还在；设置里那一行 2026-10-09 晚已撤， |
| 1061 | ⑬ 两指长按 = 呼出盘；划向右松手 = 红笔 |
| 1086 | ⑭ 两指轻点 = 呼出盘（留在盘上）；点东南扇区 = 蓝笔并关闭 |
| 1110 | ⑮ 手掌擦：进入共享擦除会话（2026-12-15 统一，与三指擦同一套） |
| 1167 | ⑯ 触摸 + 橡皮工具：落点反馈 = 鼠标同款（按着出现、松手消失） |
| 1196 | ⑰ 选中后：双指放在**别处**也能变换（真机反馈的场景） |
| 1281 | ⑱ 长按选中后：再按住选中的东西拖 = 移动；按框外拖 = 照常写字 |
| 1331 | ⑲ 选中后：拖**旋转手柄** = 旋转（触摸走鼠标同一条路，带度数胶囊） |
| 1375 | ⑳ 三指擦 + 面积橡皮 = 动态大小（快扫变大、松手回基准） |
| 1425 | ㉑ 文档模式（PDF / 图片）：双指捏合缩放 / 100% 翻页 / 200% 平移 / H · 空格 |
| 1724 | ㉒ 触控板捏合（WM_GESTURE / GID_ZOOM）：合成手势喂同一套判据 |
| 1847 | ㉓ 真实触摸注入（InitializeTouchInjection / InjectTouchInput） |
| 2190 | 压感采集与笔迹预测的自检 |
| 2343 | 预测尾（鼠标 / 触摸那条路） |
| 2381 | ① / ② 几何与模型：不依赖任何输入设备 |
| 2413 | ③ 压感变宽那条渲染路（ID2D1Ink）也要带上尾 |
| 2456 | ④ / ⑤ 真鼠标拖一笔 |
| 2548 | B 组：关掉预测，同一套动作再来一次 |
| 2630 | ① 单指按下，看它是不是以 PT_TOUCH 进来 |
| 2639 | ①b 触点诊断（8.3.3）：数得到触点数 |
| 2645 | ② 走一段（预测尾已随老预测系统删除，这里只验点在往里进） |
| 2659 | ④ 第二根手指按下：正在写的那一笔不许被换掉 |
| 2684 | 收尾：两根一起抬，交进文档 |

## src/InkTeach/SelfTests/E2E/Zoom.cs（799 行）

| 行 | 顶层类型 |
| --- | --- |
| 15 | `internal sealed partial class App` |

## src/InkTeach/SelfTests/E2E/ZoomShots.cs（778 行）

| 行 | 顶层类型 |
| --- | --- |
| 14 | `internal sealed partial class App` |

| 行 | 段落 |
| --- | --- |
| 310 | J 组：高清补丁（PDF >100% 的可见区设备分辨率小图） |
| 556 | J2 组：驱动窗口 / 换倍率不闪 / 渲到一半关文档（2026-11-16 评审 P0/P1） |

## src/InkTeach/SelfTests/Unit/UnitTestRunner.cs（800 行）

| 行 | 顶层类型 |
| --- | --- |
| 26 | `internal sealed class UnitTestAttribute : Attribute` |
| 34 | `internal static class Check` |
| 56 | `internal static class UnitTestRunner` |

## src/InkTeach/SelfTests/Unit/UnitTests.ConicProperties.cs（685 行）

| 行 | 顶层类型 |
| --- | --- |
| 13 | `internal static partial class UnitTestsConicProperties` |

## src/InkTeach/SelfTests/Unit/UnitTests.Core.cs（718 行）

| 行 | 顶层类型 |
| --- | --- |
| 13 | `internal static class UnitTestsCore` |

| 行 | 段落 |
| --- | --- |
| 111 | raw 补点分段校准（关 ink 快写乱画的回归哨兵） |
| 195 | 截图框选条：四颗按钮的布局 / 贴到白板的落图位置 |
| 248 | 呼出盘色带轮切：重复色不能打转（2026-11-23 修的真 bug） |
| 353 | 锁定对象不参与框选 / 套索 / 全选，也不与未锁定对象混选（2026-12-03） |
| 382 | 框选：只选未锁定的两条 |
| 387 | 套索：同样只选未锁定的 |
| 397 | 点选：锁定与未锁定重叠时，优先命中未锁定的 |
| 401 | 直接点锁定对象（该处没有未锁定）→ 能单选，以便解锁 |
| 408 | Shift 加选：绝不把锁定对象混进未锁定选区 |
| 416 | 反过来：选区里只有锁定对象时加选未锁定 → 先清空，再只留未锁定 |
| 424 | 两条未锁定之间加选仍然正常（没被上面的规则误伤） |
| 431 | Clone / 反序列化：压感保留 + 包围盒重算（2026-12-03） |
| 503 | 收藏贴图落点：顶部工具条 / 竖排工具条 / 超高内容 / 高DPI 都不许把顶部推出屏幕 |
| 555 | 原子写盘 + 杀软/句柄瞬态占用重试（2026-12-04） |
| 589 | 扇形包围盒：圆弧必须算进来（2026-12-13） |
| 624 | 设置落盘：排期 + 失败可见（2026-12-16） |

## src/InkTeach/SelfTests/Unit/UnitTests.CustomFuncAnalysis.cs（630 行）

| 行 | 顶层类型 |
| --- | --- |
| 12 | `internal static class UnitTestsCustomFuncAnalysis` |

| 行 | 段落 |
| --- | --- |
| 26 | 含参表达式全部合法；自然写法 ax / 2a 也能编译 |
| 45 | exp(x)-a*x-1：a=2 在 x=1 处 f=e-3、f'=e-2；a=1.5 时公式带 (a = 1.5) |
| 61 | ln(x)-a*x：a=1.5 在 x=2 处 f=ln2-3、f'=0.5-1.5 |
| 69 | x^3-3*a*x：a=1.5, x=2 处 f=-1、f'=7.5；再叠加通用图像变换 h=1 k=2 ω=2 A=0.5 |
| 96 | v50 存档往返：a / Range / Flags / ScanY |
| 152 | SetCustomFuncParamAction 一步撤销 / 重做 + 拖动起止构造 |
| 216 | 1) 导函数采样：x*e^x 导数在 -1 过 0、0 过 1 |
| 380 | 3) 水平穿线 y=m 交点计数、相切重根与吸附 |
| 455 | 标志位常量与便捷属性 |
| 460 | 三个开关 SetConicPropAction 一步撤销 / 重做，互不覆盖 |
| 489 | CustomFuncScanY 拖动 = SetStrokeGeometryAction 一步撤销 / 重做 |
| 511 | v50 存档往返 + Clone |
| 526 | 面板条目 / 标签 / Kind / IsToggleOn |
| 542 | 手柄：开穿线追加 FuncScanLine；互译 / 位置有效 |
| 566 | 参数滑块纯几何布局 + 命中同源 + 轨道坐标反解吸附 |

## src/InkTeach/SelfTests/Unit/UnitTests.CustomFuncAndTemplates.cs（607 行）

| 行 | 顶层类型 |
| --- | --- |
| 14 | `internal static class UnitTestsCustomFuncAndTemplates` |

| 行 | 段落 |
| --- | --- |
| 96 | 解析 / 隐式乘号 / 容错语法 / 解析式格式化 / 对话框预设 |
| 99 | 默认母图 y = x·eˣ：单支、过原点、极值在 (-1, -1/e) |
| 124 | 四向独立视野窗口（负半宽 / 负半高不对称） |
| 140 | 渐近线 / 断崖断枝：1/x 不跨 x = 0；ln(x) 只有正半轴 |
| 190 | 中心差分求导精度（x·eˣ 在 x=-1 处导数 ≈ 0） |
| 220 | 四向区间最值（[x₁, x₂] 内近似最大 / 最小） |
| 242 | 多帧拖动新建：格距每帧重算、绝不首帧锁死 |
| 270 | 公式修改一步撤销（Ctrl+Z 回旧公式） |
| 290 | v48 存档往返 + 旧版兼容 |
| 547 | 导入收藏库：分类「数学模板」、6 项、重复导入指纹去重零重复、不覆盖用户原有收藏 |

## src/InkTeach/SelfTests/Unit/UnitTests.ElemFunc.cs（605 行）

| 行 | 顶层类型 |
| --- | --- |
| 13 | `internal static class UnitTestsElemFunc` |

| 行 | 段落 |
| --- | --- |
| 490 | 指数 y=2^x：样本 (-2,0.25)(-1,0.5)(0,1)(1,2)，(2,4) 越出局部框被过滤 |
| 519 | 指数 a=1/2：递减一侧样本也在框内且过定点 |
| 529 | 对数 y=log₂x：按 y=-2,-1,0,1 取 (0.25,-2)(0.5,-1)(1,0)(2,1)，(4,2) 越框 |
| 553 | 动画进度：Phase1 逐点、Phase2 连线比例、Phase3 成图 |

## src/InkTeach/SelfTests/Unit/UnitTests.ElemFuncPanel.cs（777 行）

| 行 | 顶层类型 |
| --- | --- |
| 13 | `internal static class UnitTestsElemFuncPanel` |

| 行 | 段落 |
| --- | --- |
| 49 | 反比例：k 手柄 + 常驻 P，开网格多格距柄 |
| 90 | 指数：默认 (1,a)，a 超框时夹到曲线可见点；拖 v 反解 a，跨 1 平滑 |
| 119 | 对数：默认 (a,1)；拖 u 反解 a；同样跨 1 |
| 145 | 幂函数：第一象限 u>1.15；拖 (u,v) 反解 α，近经典档轻吸附 |
| 342 | 反比例演示：统一描点作图口径（双曲线两支，读数与样本就绪） |
| 379 | 指数 / 对数演示：描点作图读数（过定点），不再强制反函数镜像 |
| 403 | 演示不再强制点亮任何初等函数辅助几何：未开面积矩形时 AuxLocalBounds 为空 |

## src/InkTeach/SelfTests/Unit/UnitTests.FuncTransform.cs（739 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal static class UnitTestsFuncTransform` |

## src/InkTeach/SelfTests/Unit/UnitTests.NoiseCultivation.cs（726 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal static class UnitTestsNoiseCultivation` |

## src/InkTeach/SelfTests/Unit/UnitTests.NoiseMeter.cs（799 行）

| 行 | 顶层类型 |
| --- | --- |
| 7 | `internal static class UnitTestsNoiseMeter` |

## src/InkTeach/SelfTests/Unit/UnitTests.NoteLineageAndPptMap.cs（636 行）

| 行 | 顶层类型 |
| --- | --- |
| 14 | `internal static class UnitTestsNoteLineageAndPptMap` |
| 32 | `private sealed class TempRoots : IDisposable` |

| 行 | 段落 |
| --- | --- |
| 63 | PDF 仿真材料 |
| 139 | PPTX 仿真材料 |
| 187 | 1. PDF 改名（原路径删除）自动承接 |
| 232 | 2. PDF 改名 + 头部插页 |
| 274 | 3. PDF 复制副本：默认空白 + 一键导入，清空副本不影响原件 |
| 337 | 4. PDF 页外批注（距离页边 80px）跟随对应页 |
| 376 | 5. PDF 文档概览打开时热同步：缩略图安全重绑 |
| 407 | 5b. ComputeForPdf maxPages 上限 + 连续 SaveDocInk 幂等索引 |
| 462 | 6. WPS PPTX 稳定页键 |
| 498 | 7. PPT 改名（原路径删除）自动承接 |
| 558 | 8. PPT 复制副本：默认空白 + 历史候选导入独立 |

## src/InkTeach/SelfTests/Unit/UnitTests.Perf.cs（656 行）

| 行 | 顶层类型 |
| --- | --- |
| 14 | `internal static class UnitTestsPerf` |
| 72 | `private sealed class FakeReplayHost : IReplayHost` |

| 行 | 段落 |
| --- | --- |
| 16 | 1. 多屏按窗跳帧 |
| 177 | 2. 高压保险丝 |
| 254 | 3. 三段式首尾冻结无损抽稀 |
| 265 | 构造：200 点模拟笔画 |
| 319 | ① 笔锋判据完全相等（差 0） |
| 326 | ①.5 慢写抬笔：StrokeMotion 缓存必须随抽稀重建，不许留旧 200 点 |
| 329 | ② 尾段冻结区逐点完全一致 |
| 355 | ③ 不许造出 > 35ms 的人为时间空洞 |
| 361 | ④ 拐角与压感波峰必须还在 |
| 369 | ⑤ 位置误差上界（0.25px 阈值 → 实际误差必须同量级） |
| 374 | 短笔画 / 非自由笔迹：原样不动 |
| 380 | 测试辅助 |
| 459 | 4. 图形面积擦除"零变形"：精确折线熔墨 |
| 473 | ① 自适应圆弧段数：r=300 整圆 ≥ 80 段，且弦高真的 ≤ 0.2px |
| 483 | ② 39 / 41 张图形卡逐张熔墨：全部带精确折线标记 |
| 507 | ③ 存档往返：ExactPolyline 必须活下来 |
| 529 | 5. 阶段 2：顶点 / 圆心 / 中点 / 原点吸附 + Shift 正比例 |
| 545 | ① 矩形：四个角 + 中心 |
| 563 | ② 圆心 |
| 573 | ③ 坐标系原点（O 是第三个定义元素） |
| 583 | ④ 直线中点（优先级最低，但仍要能吸到） |
| 593 | ⑤ 熔墨精确折线：首尾两端给锚点，中间采样点不给 |
| 608 | ⑥ 超出半径：不吸，而且状态要清干净 |
| 615 | ⑦ exclude 自己不自吸 |

## src/InkTeach/SelfTests/Unit/UnitTests.Plugins.cs（664 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal static class UnitTestsPlugins` |

## src/InkTeach/SelfTests/Unit/UnitTests.Solid2.cs（1,618 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `internal static class UnitTestsSolid2` |

## src/InkTeach/SelfTests/Unit/UnitTests.TangentAndCubic.cs（797 行）

| 行 | 顶层类型 |
| --- | --- |
| 17 | `internal static partial class UnitTestsTangentAndCubic` |

| 行 | 段落 |
| --- | --- |
| 87 | 支持面：恰好 12 类初等 / 三角函数 |
| 112 | 12 类解析求导 + 数值差分校验 |
| 184 | 定义域边界防护 |
| 275 | 四向窗口精确裁剪（Liang–Barsky 等价） |
| 292 | 默认切点选择（按函数类型 + 四向窗口可见性） |
| 343 | TryGetGeometry：默认三次函数切点 = 右极值 (1,-2)，k=0 水平线贯穿窗口 |
| 386 | 斜率标签 / 胶囊读数 |
| 395 | 切点手柄位置 / 拖动 / 吸附 |
| 433 | 辅助外接：开切线计入、预览小样不计入 |
| 449 | 一步撤销：拖切点只改 FuncTangentX |
| 470 | 参数默认与夹取 |
| 502 | 精确采样：默认 y=x³−3x 单支、三关键点、严格不出框 |
| 512 | 精确采样：默认 y=x³−3x 单支、三关键点、严格不出框 |
| 563 | 极值 / 拐点关键点 |
| 591 | 手柄列表 / 位置 |
| 631 | 拐点手柄拖动反解（0.5 吸附） |
| 645 | 形态手柄拖动反解：双极值 ↔ 单调切换 |
| 687 | 规范解析式 |
| 698 | 描点作图演示 + 区间最值接线 |
| 732 | 存档往返 + Clone + v46 兼容回退 |

## src/InkTeach/SelfTests/Unit/UnitTests.TrigOptimization.cs（775 行）

| 行 | 顶层类型 |
| --- | --- |
| 12 | `internal static class UnitTestsTrigOptimization` |

## src/InkTeach/SelfTests/Unit/UnitTests.UiProfile.cs（1,144 行）

| 行 | 顶层类型 |
| --- | --- |
| 9 | `internal static class UnitTestsUiProfile` |

## src/InkUi/Ai/FullUi.ApiSettings.cs（757 行）

| 行 | 顶层类型 |
| --- | --- |
| 13 | `public sealed partial class FullUi` |

| 行 | 段落 |
| --- | --- |
| 15 | AI 服务页（A2.1） |
| 729 | A2.1 自检钩子 |

## src/InkUi/Design/IconAtlas.cs（2,368 行）

| 行 | 顶层类型 |
| --- | --- |
| 24 | `internal static class IconAtlas` |

| 行 | 段落 |
| --- | --- |
| 926 | 四种曲线的图标（2026-09-20 第五批，全部自绘） |
| 1552 | 2026-09-26 定稿（用户挑的 A′）：**一支大笔 ＋ 两道明显断开的虚线 ＋ 一个点** |
| 1568 | 2026-09-27：照 ClassIn 的"**笔头 ＋ 一个发光提示**" |

## src/InkUi/Framework/UiProfiles.cs（750 行）

| 行 | 顶层类型 |
| --- | --- |
| 9 | `internal sealed class UiPlacement` |
| 25 | `internal sealed class UiSurfaceConfig` |
| 47 | `internal sealed class UiSurfaceOverride` |
| 69 | `internal sealed class UiProfile` |
| 139 | `internal static class UiRuntimeMode` |
| 164 | `internal static class UiProfileJson` |
| 413 | `internal static class UiProfileTemplates` |

## src/InkUi/Panels/FullUi.BandCard.cs（950 行）

| 行 | 顶层类型 |
| --- | --- |
| 15 | `public sealed partial class FullUi` |

| 行 | 段落 |
| --- | --- |
| 70 | 命中码（避开 _hover 已有的 100+/200+/300+ 段） |
| 389 | 命中（实现在 FullUi.BandCard.Hit.cs） |

## src/InkUi/Panels/FullUi.BandCard.Hit.cs（606 行）

| 行 | 顶层类型 |
| --- | --- |
| 14 | `public sealed partial class FullUi` |

| 行 | 段落 |
| --- | --- |
| 121 | 每张卡自己的状态 / 开关辅助（从主文件拆出来，保持 <800 行） |
| 268 | 自检 / 出图出口 |
| 333 | 画笔属性卡三态（自由/停顿成型/智能笔）＋ ⓘ 帮助气泡 ＋ 主条 ✦ 角标 |

## src/InkUi/Panels/FullUi.BandCard.Test.cs（800 行）

| 行 | 顶层类型 |
| --- | --- |
| 12 | `public sealed partial class FullUi` |
| 14 | `private sealed class CardStackChecks` |

| 行 | 段落 |
| --- | --- |
| 52 | 几何 / 命中 / 布局（拆到 CardLayoutSelfTest，避免本方法超过 120 行） |
| 58 | 点外面 = 关（未锁定） |
| 63 | 锁定：点画布不关 |
| 69 | 点面板自己身上不算"外面"（否则点笔格关不掉） |
| 82 | 4 支笔槽：点第 3 支，颜色/粗细/线型一起换 |
| 102 | 图钉：切换锁定，不动画笔属性 |
| 114 | 关闭：只关卡片，不改属性；位置保留（本次会话） |
| 131 | 5 档粗细：点最粗档，宽度到引擎全档表最后一档 |
| 141 | 其余工具卡片（激光 / 文本 / 橡皮 / 选择 / 截屏 / 荧光笔） |
| 316 | 命中分区 |
| 332 | 布局：4×2 网格 / 48 见方 / 内容不出卡片 |

## src/InkUi/Panels/FullUi.MorePanel.cs（3,770 行）

| 行 | 顶层类型 |
| --- | --- |
| 27 | `public sealed partial class FullUi` |
| 2961 | `private sealed class SecondaryPanelCache` |
| 3417 | `private sealed class QuickDiscCache` |

| 行 | 段落 |
| --- | --- |
| 105 | 内容是**两段式**的：形状先长，内容再交叉换 |
| 178 | 颜色（深色主题只是一整套换过来，形状一个都不动） |
| 1272 | 悬停提示（Tooltip；2026-10-02） |
| 1438 | 「更多」面板（编号 = 1000 + 命中码；2026-10-02 第二批） |
| 1680 | 自检钩子（开发期用；产品代码不碰） |
| 1859 | A0 动作表/稳定命中的自检钩子（2026-11-08） |
| 1894 | A1 PageHost 自检钩子（2026-11-08） |
| 2030 | 设置页连续滚动的自检钩子（2026-11-07） |
| 2226 | 自检用：悬停提示 |
| 2457 | 「最近文档」页（2026-11-16：原主页那一条 ＋ 「历史板书」格合并成一个有名字的页） |
| 2843 | 「最近文档」页自检 / 出图钩子 |
| 3394 | 快捷圆盘（P3.4b）：Profile quickDisc 运行时 |

## src/InkUi/Panels/FullUi.Pages.cs（671 行）

| 行 | 顶层类型 |
| --- | --- |
| 11 | `public sealed partial class FullUi` |
| 67 | `private abstract class MorePageBase : IPage` |
| 113 | `private sealed class MoreHomePage : MorePageBase` |
| 152 | `private sealed class SettingsPage : MorePageBase` |
| 257 | `private sealed class HelpPage : MorePageBase` |
| 291 | `private sealed class LogPage : MorePageBase` |
| 401 | `private sealed class ApiPage : MorePageBase` |
| 417 | `private sealed class RecentPage : MorePageBase` |
| 657 | `private sealed class PressurePage : MorePageBase` |

| 行 | 段落 |
| --- | --- |
| 62 | 「最近文档」（2026-11-15 主页那一条）已删除 |
| 440 | 压感曲线子页（2026-12-12） |

## src/InkUi/Panels/FullUi.PenShelf.cs（680 行）

| 行 | 顶层类型 |
| --- | --- |
| 16 | `public sealed partial class FullUi` |
| 23 | `private struct PenPreset` |
| 32 | `private sealed class PenFineState` |

| 行 | 段落 |
| --- | --- |
| 47 | 画笔精调区（2026-12-28：线条粗细 1~40 / 不透明度 10%~100%） |
| 90 | 载入 / 落盘 |
| 256 | 应用 / 同步 |
| 310 | 布局 / 命中 |
| 428 | 画笔属性卡精调区（展开/收起 + 两行滑条 + 实时笔槽预览） |
| 660 | 自检钩子 |

## src/InkUi/Panels/FullUi.Settings.cs（5,141 行）

| 行 | 顶层类型 |
| --- | --- |
| 26 | `public sealed partial class FullUi` |
| 40 | `private enum BandAction { None = 0, SelectAll, Copy, Paste, PasteImage }` |
| 1845 | `private enum SettingsCategory` |
| 1917 | `private sealed class HotkeyFeedback` |
| 2044 | `private enum MorePage { Home = 0, Settings = 1, Help = 2, Log = 3, Api = 4, Recent = 5, Plugins = 6, Pressure = 7 }` |
| 2942 | `private sealed class ToolbarSettingsUiState` |

| 行 | 段落 |
| --- | --- |
| 28 | 上带右端的"动作"按钮（照假面板） |
| 263 | 粗细预览：数字 ＋ **真实大小** |
| 467 | 写字与色带的边界（2026-10-09 二轮定稿，用户原话： |
| 809 | 设置页键盘焦点（A0，2026-11-08） |
| 1053 | 右栏：常用色 + 最近（荧光笔再多一段 5 档浓度） |
| 1224 | 档位与钉住（「更多」面板「工具条」那一组在用） |
| 1299 | UI 动作表：设置行（A0） |
| 1869 | 设置页分组卡片尺度（逻辑像素，2026-12-29 方案 B） |
| 1876 | 设置 → 快捷键（可视化改键） |
| 1956 | UI 动作表（A0，2026-11-08） |
| 2032 | 语言下拉（2026-11-13） |
| 2166 | A1：PageHost 适配（现有绘制/命中仍读 _morePage） |
| 2256 | 日志与反馈页 |
| 2725 | 设置页双指纵滑（UI 自己记两根手指；见字段注释） |
| 2913 | 原生「设置 → 工具栏」：状态 / 布局缓存 / 交互 / 绘制 |
| 3744 | 统一分组卡片视觉（浅色 / 深色双适配，2026-12-29 方案 B） |
| 4318 | 设置 → 手势与滚轮（2026-12-29） |
| 4520 | 自检钩子 |
| 4590 | 设置 → 快捷键（可视化自定义 + 实时双层冲突检测 + 录入态） |
| 5090 | 设置 → 手势与滚轮：自检钩子（2026-12-29） |

## src/InkUi/Panels/FullUi.Settings.PenPicker.cs（700 行）

| 行 | 顶层类型 |
| --- | --- |
| 24 | `public sealed partial class FullUi` |

| 行 | 段落 |
| --- | --- |
| 449 | 卡片外：先看是不是色片，再关 |

## src/InkUi/Shell/FullUi.cs（3,476 行）

| 行 | 顶层类型 |
| --- | --- |
| 27 | `public sealed partial class FullUi : IOverlayUi` |
| 48 | `private enum Cell` |
| 138 | `private enum Profile { Mini = 0, Custom = 1, Full = 2 }` |
| 174 | `private sealed class ToolbarOrderState` |
| 188 | `private sealed class BarPlanCache` |
| 245 | `private sealed class ResolvedModeSurfaces` |
| 366 | `private enum BandDensity { Minimal = 0, Compact = 1, Regular = 2, Full = 3 }` |
| 589 | `private enum Row { DarkTheme, AutoHide, UiSize, Language, Pressure, PressureCurve, Taper, Predict, TouchMode, ClearOnArrow, Privacy, RestoreInk, PptAutoSave, HistoryDays, BackupAll, RestoreAll, ExportConfig, ImportConfig, AutoStart, FileOpenWith, DesktopShortcuts, AiApi, PageEdge, BarOnlyPpt, PageBarIdleFade, CanvasTopmost, WheelPpt, WheelBoard, WheelDesktop, TwoFingerVerticalAnno, TwoFingerVerticalBoard, TwoFingerHorizontal, TwoFingerRadial, ThreeFingerAction, LongPressSelect, TwoFingerPinch, FourFingerAction, PalmErase }` |
| 1082 | `private sealed class ProfileStartupContext` |
| 2328 | `private enum DockEdge { None = 0, Bottom = 1, Top = 2, Left = 3, Right = 4 }` |

| 行 | 段落 |
| --- | --- |
| 29 | 性能归因开关（开发期） |
| 42 | 按钮表 |
| 128 | 界面档位 |
| 234 | P3.4c-part2：三区运行时 override 缓存 |
| 435 | 悬停提示（Tooltip；2026-10-02） |
| 456 | 工具带自定义色取色板（2026-10-23） |
| 531 | 笔的虚实线切换（用户 2026-09-19 第 2 件） |
| 671 | 手势与滚轮（2026-12-29）新增行；追加在表尾，老行下标保持不变 |
| 694 | 静态底缓存：**想清楚了再做，现在没做** |
| 895 | 界面自己的偏好（存哪儿、怎么存由引擎负责，这里只管键的含义） |
| 1341 | P3.4c-part2：三区运行时 override 解析/缓存/应用 |
| 2417 | 主条外面的统一退出尾按钮（白板 / PPT / PDF 共用） |
| 2798 | 主栏位置存盘 |
| 2903 | 上带（当前工具的设置条） |
| 3071 | 白板那一格的色带（2026-09-27 重排） |
| 3133 | 字号菜单（点按钮弹出） |

## src/InkUi/Shell/FullUi.Interaction.cs（3,376 行）

| 行 | 顶层类型 |
| --- | --- |
| 26 | `public sealed partial class FullUi` |

| 行 | 段落 |
| --- | --- |
| 33 | 启动器几何（方案 B：紧凑壳 + 4×2 图标格 + 底部系统栏） |
| 132 | 设置子页几何 |
| 303 | 语言下拉（几何 / 命中 / 开合） |
| 479 | 稳定命中目标（A0，2026-11-08） |
| 645 | 开/关与换页 |
| 879 | 启动器绘制 |
| 1202 | 设置子页绘制 |
| 1497 | 贴边隐藏 |
| 2009 | 触摸/笔长按（2026-10-02 第二轮） |
| 2143 | 设置页里摆批注栏：角上圆点 / 滚轮改大小（按住条身挪位置见 `_settingsBarDrag`） |
| 2815 | 触摸/笔长按的收尾（2026-10-02 第二轮） |
| 3247 | 编辑文本框：**不再有编辑态色带**（2026-12-10 用户定：文本框只做简单输入） |
| 3259 | 收藏弹窗开合：**不切换、不展开色带** |
| 3270 | 穿透开的那一刻：上带收起（普通工具本来就没有上带） |
| 3294 | 进放映的那一刻：**展开，位置用老师定的那个** |

---

共 156 个文件。重跑：`powershell -ExecutionPolicy Bypass -File tools/gen-section-map.ps1`
