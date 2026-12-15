# 展台手势与手掌擦（2026-12-07）

本文记录两项触屏能力的参考来源、照搬的逻辑、以及我们自己的差异。
**手掌擦的代码位置**（2026-12-15 统一后）：`Engine.Input.TryPalmEraseDown` 只负责识别并
触发共享擦除会话 `Engine.TouchGestures.BeginTouchEraseSession`（`TouchMode.Erase`），
与三指擦共用同一张触点表、橡皮种类/尺寸/落点反馈；展台不再单独维护手掌擦状态。

## 1. 参考项目

- **Ink Canvas Ultra**：`https://github.com/muqiu-pika/Ink-Canvas-Ultra`
- 版本：`master`，2026-12-06（仓库 tree `4d9a5bf7346b122f3ef62e7bd208717c476e04ea`）
- 重点文件：
  - `Ink Canvas/MainWindow/MW_TouchEvents.cs`（手掌擦 / 触点擦除）
  - `Ink Canvas/Resources/Settings.cs`（阈值默认值）
  - `Ink Canvas/Helpers/MultiTouchInput.cs`（多指输入）
- 官方文档：`https://doc.muqiu.eu.org/article/features/`
  （原文：“手掌/手背擦除：手掌/手背可作为大面积橡皮擦（按区域擦除），识别速度和精度高，即碰即擦，无需等待。”）

## 2. Ultra 的手掌擦逻辑（原文级）

`MW_TouchEvents.MainWindow_TouchDown / Main_Grid_TouchDown`：

1. 取触点接触宽度：
   - 普通屏：`e.GetTouchPoint(null).Bounds.Width`
   - 四边红外（`IsQuadIR`）：`sqrt(Width * Height)`，避免只取宽边失准。
2. 宽触点判定：`boundWidth > BoundsWidth`
   - `FingerModeBoundsWidth` 默认 **30**（笔模式 `NibModeBoundsWidth` 默认 10）。
3. 手掌误触保护（先于切橡皮）：
   - `ShouldIgnoreTouchAsPalm()` = 当前有笔迹捕获 **或** 最近 500ms 有笔输入；
   - 命中就 `return`，即“用笔写字时，手掌/手指宽触点不切橡皮”。
4. 宽触点分两档：
   - `boundWidth > BoundsWidth * EraserThresholdValue`（默认 **2.5**，即 **75**）：
     - 圆形橡皮 `EllipseStylusShape(boundWidth, boundWidth)`；
     - `EraserSize` 默认 **0.8**，即橡皮直径 = 接触宽度 × 0.8；
     - 特殊屏再乘 `TouchMultiplier`（默认 0.25，四边红外校准用）；
     - 进入 `EraseByPoint`（区域擦）。
   - 否则（30~75）：
     - 5×5 笔形，进入 `EraseByStroke`（整笔擦）；
     - PPT 模式且当前无墨迹时，可能改为 `GestureOnly` 做翻页手势。
5. 一次性手势：
   - `RecordFingerEraserMode()` 记下当前 `EditingMode` / `EraserShape`；
   - 抬起 `EndFingerEraserModeIfNeeded()` 恢复；
   - 如果用户本来已选橡皮（`forceEraser`），保持橡皮，不恢复。
6. 手掌擦只从**画布**触发；点在界面按钮上不算。

默认值（`Settings.cs`）：

| 设置 | 默认 |
| --- | ---: |
| 笔模式宽触点阈值 `NibModeBoundsWidth` | 10 |
| 手指模式宽触点阈值 `FingerModeBoundsWidth` | 30 |
| 区域擦阈值倍数 `…BoundsWidthThresholdValue` | 2.5 |
| 橡皮直径倍数 `…BoundsWidthEraserSize` | 0.8 |
| 特殊屏倍率 `TouchMultiplier` | 0.25 |

## 3. 我们的落地

### 3.1 手掌擦

- 输入：`Engine.Input` 的 `ReadTouchSize` 读 `POINTER_TOUCH_INFO.rcContact`
  （先 `rcContact`，为 0 再退 `rcContactRaw`），取 `max(Width, Height)` 物理像素。
- 换算：`logical = touchSize / DPI`。
- 判定（`PalmDetector.Feed`，主界面与展台共用）：
  - 小于 45 逻辑像素：当作手指样本，EMA 学本机“指纹”；
  - **≥75 逻辑像素**：手掌（照搬 Ultra 的 30 × 2.5）；
  - 45~75：只有明显大于本机基线（>2.5 倍且 >40）才当手掌。
  - 接触面积为 0 的屏直接禁用，不猜。
- 流程（2026-12-15 改为与三指擦同一个会话）：
  1. 手掌落在画布（主界面/展台，避开界面按钮与展台浮层）：`_palm.Feed` 判为手掌后进入共享
     `TouchMode.Erase` 会话；正在用笔/触摸写字时不抢笔（含 500ms 笔保护与 `_drawing` 守卫）；
  2. 不再切 Tool、不改橡皮宽度/高宽比：直接用当前记住的那把橡皮（整笔擦 = 圆环、像素擦 =
     金比例矩形）与用户自己的尺寸，落点反馈统一走 `DrawTouchEraseFeedback`；
  3. 之后换 1~3 根手指继续擦：触点都进同一张表，落点 = 全部触点中心；中途抬起手掌/部分手指
     会话不断，直到最后一根触点抬起才 `EndErase()`（一次手势 = 一步撤销）；
  4. 移动继续走动态橡皮的“越快越大”（`UpdateDynamicEraser`）；
  5. 结束后 Tool 保持原样（本就没切过）。
- 与 Ultra 的差异：
  - **不做 30~75 的“整笔擦”档**：展台里宽手指擦会误伤，保留手掌/手背的大面积擦即可；
  - 不做特殊屏 `TouchMultiplier`：改用本机手指基线自适应；
  - 手掌压在工具栏/抽屉/浮层上时**吞掉**，既不点击也不擦除（Ultra 在画布外也不处理）；
  - 手掌只负责“起头”，不绑定单个 pointer id（换指继续擦）。

### 3.2 双指缩放 / 拖动

- 复用主软件的双指手势识别（`Engine.TouchGestures` 的 `TouchMode.Gesture2`），
  只在 `DocCam.Active` 时把两指数据转给 `DocCamSession`：
  - `BeginTouchGesture` 记下当前窗格的 zoom / pan / 两指距离 / 中点；
  - `TouchGestureMove`：
    - `zoom = clamp(z0 × dist/dist0, 1, 6)`；
    - 以两指初始中点为锚，补偿 `PanX/PanY`，保证缩放时手指下的画面内容不跑；
    - 再叠加两指中点的位移 = 双指拖动；
    - pan 限制和单指拖动同一套（`0.65 × 窗格宽 × zoom`）；
  - `EndTouchGesture` 收尾。
- 目标窗格 = `ActivePane`（第一根手指落点所在格；对比模式就是左/右格）。
- 不进入主软件的双指“选区变换 / 翻页 / 轮盘”，展台里两指只做缩放+平移。
- 限制：
  - 擦除会话优先于双指：手掌/三指一旦成立，后续触点都并入擦除会话；
  - `移动`（HandMode）下第一根手指被单指拖动接走，双指缩放不触发；
    要缩放请用批注态双指，或单手拖动。
  - 旋转/镜像的窗格：锚点补偿按未旋转近似计算（画面仍可缩放/平移，只是锚点不绝对精确）。

### 3.3 缩放范围（2026-12-07）

- 范围改为 **50%～600%**（`DocCamPane.MinZoom = 0.5`，`MaxZoom = 6`）。
- 主流视频展台/文档相机软件普遍支持“缩小看全貌”，但再小（25%）在 65 寸屏上已经看不清纸面字；
  **50% 足够“整页 + 留边”，再小没有教学意义**。
- `≤100%` 时一律居中（`PanX/PanY` 归零）；滚轮、双指捏合、设置里的「缩小」都走同一个下限。
- 缩小状态顶部会出现「已缩小 XX% · 点复位」，点一下回 100%。

## 4. 验收方法

手掌擦/手势必须真机触屏验收，离屏出图测不了：

1. 打开展台，用**手写笔**写一行字，同时让手掌压屏：
   - 不应切橡皮、不应擦掉正在写的字（500ms 笔保护）。
2. 手掌（或手背）直接压屏并拖动：
   - 落点橡皮与三指擦同一个（形状/尺寸/当前橡皮种类一致），不是单独的正方形；
   - 擦过区域消失；抬起后 Tool 保持原来的笔（没切过）；
   - 手掌起头后换 1~3 根手指继续擦，会话不断，最后一根触点抬起才收尾；
   - `Ctrl+Z` 一次撤销整段手掌擦。
3. 双指在画面上：
   - 张开/捏合 = 画面放大/缩小（1~6 倍）；
   - 两指整体拖动 = 画面平移；
   - 两指中点下的内容在缩放时保持不跑。
4. 双指轻点不应呼出主界面的轮盘（展台里禁用）。
5. 接触面积不报的屏幕（`touchSize=0`）：手掌擦自动禁用，普通手指照常写字。
