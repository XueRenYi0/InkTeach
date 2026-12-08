# 手掌擦只存在于视频展台（2026-12-08 定位）

> 用户反馈：**"学习的机器上视频展台手掌擦可以用，但是不显示橡皮擦"**
> 日志：`log-20261208-152142-DESKTOP-0IOUN0S`（10.2.2 / Win10 19045 / i5-7400 / Intel HD 630 / 1920×1080 / DPI 1.50）

## 一、结论速览

| 问题 | 结论 |
| --- | --- |
| "不显示橡皮擦"指什么？ | **是擦的时候那个动态橡皮光标看不见**（不是工具图标），确实擦掉了 |
| 光标为什么看不见？ | 手掌擦不经过 `_touchMode` 状态机 → `_drawing`/`_touchMode`/`LastPointerType` 三个判据全不成立 |
| 工具图标为什么也不亮？ | `HandMode` 开着时所有工具格一律压暗（`DocCamRender.cs:343`），和手掌擦撞了 |
| 以前能不能在主界面手掌擦？ | **不能**，入口被 `DocCam.Active &&` 包住 |
| 现在呢？ | **全部已修 + 主界面已支持**，误触保护按展台的四条原样搬过来 |

## 二、先前定位（方向正确，但"不显示橡皮擦"的解释要更正）

一开始以为是工具图标不亮，查下来是**两个独立问题叠加**：

1. **落点光标**（用户真正在问的"橡皮擦"）——见第 4.1 节，根因在 `DrawnCursor`；
2. **工具图标**——见第 4.2 节，`HandMode` 误伤。

## 三、手掌擦原先只挂在 `DocCam.Active` 上

`Engine.Input.cs` 的 `OnPointerDown` 里，触摸面积只在**展台激活**时才读、才往下传：

```csharp
// Engine.Input.cs:214
float touchSize = ptype == Native.PT_TOUCH ? ReadTouchSize(id, out touchW, out touchH) : 0f;
// Engine.Input.cs:215  ← 唯一的手掌擦入口
if (DocCam.Active && (DocCam.OnPointerDown(this, screenX, screenY, id, ptype, touchSize, x, y) || PassThrough))
```

`PalmEraseBegin/Move/End` 全仓的调用点只有 `DocCamSession`：

| 调用点 | 文件 |
| --- | --- |
| `engine.PalmEraseBegin(...)` | `DocCamSession.cs:1611` |
| `engine.PalmEraseMove(...)` | `DocCamSession.cs:1637` |
| `engine.PalmEraseEnd()` | `DocCamSession.cs:558` / `1448` / `1691` |

**主界面一条都没有**。所以：
- 视频展台里（`DocCam.Active == true`）→ 手掌擦正常；
- 关掉展台、直接在桌面批注 → 手掌落下去只会被当成一根手指写字，**永远擦不了**。

用户那句"视频展台手掌擦可以用"，反过来正是"别的地方不行"的证据。

## 四、根因 2："不显示橡皮擦"是 `HandMode` 把高亮全关了

展台工具条（`DocCamRender.cs:335-348`）每个按钮的 `active` 都带 `&& !s.HandMode`：

```csharp
// DocCamRender.cs:343 —— 橡皮
Tile(..., "dock.eraser", "橡皮", ...,
    active: (app.Tool is Tool.Eraser or Tool.PixelEraser) && !s.HandMode);
```

对比一下手掌擦内部做了什么（`Engine.Input.cs:1963`）：

```csharp
if (Tool != Tool.PixelEraser) SetToolFromUi(Tool.PixelEraser);   // 工具真的切成了像素橡皮
```

于是手掌擦进行中：`Tool == PixelEraser`（真的在擦）但 `HandMode == true`（按钮被判不高亮）
→ **"擦是擦了，橡皮擦图标不亮"**，正是用户看到的现象。

主条那边同理（`FullUi.MorePanel.cs:1272`）：

```csharp
if (st.DocPanMode || (st.DocCamActive && st.DocCamHandMode)) return false;  // 所有工具格都不高亮
```

### 为什么原来要写 `!HandMode`

`HandMode`（移动/手掌）是"我不写字，我要拖画面"的模式，那时把批注工具全压暗是**对的**——
避免老师以为自己在写字。**但它和"手掌擦"撞了**：手掌擦是一次临时的橡皮手势，
不是"进入移动模式"。这两件事共用了一个 `HandMode` 开关，于是高亮被误伤。

## 五、修法（2026-12-08 已实现）

### 5.1 看不见橡皮擦 —— 真因是**落点光标**没画（已修）

用户说的"没有橡皮擦"**不是工具图标**，是**擦的时候那个动态橡皮光标**
（随速度变大小的圆圈/方块）。确实擦掉了，但屏幕上没有反馈。

两处判据把它挡住了（`Engine.Cursor.cs` 的 `DrawnCursor`）：

```csharp
bool touchEraserCursor = LastPointerType == Native.PT_TOUCH
                         && _drawing && _touchMode == TouchMode.Write
                         && (EffectiveTool == Tool.Eraser || EffectiveTool == Tool.PixelEraser);
```

手掌擦由 `DocCamSession` 在**它自己的** `OnPointerDown` 里接管，
根本不经过 `Engine.Input.OnPointerDown`，所以：

1. `_drawing` 一直是 `false`、`_touchMode` 一直是 `None` → 第一个条件不成立；
2. `LastPointerType` 不会被刷新，上一笔是笔的话还停在 `PT_PEN` → 第二个条件也不成立。

**修复**（两处，缺一不可）：

- `Engine.Cursor.cs`：判据加 `|| _palmEraseActive`（手掌擦本来就是以橡皮身份擦）；
- `Engine.Input.cs` / `PalmEraseBegin`：开头显式 `LastPointerType = Native.PT_TOUCH`，
  不能指望"上次刚好是触摸"。

> 单元测试 `PalmErase_ShowsEraserCursor_WhileErasing` 钉住这条：
> 手掌擦一开始 `DrawnCursor` 必须是 `Rect`、`PixelEraseDragging` 必须为真（动态尺寸生效）。

### 5.2 工具图标不亮 —— `HandMode` 误伤（已修）

`DocCamRender.cs:343` 橡皮按钮的 `active` 是
`(Tool is Eraser or PixelEraser) && !s.HandMode`。手掌擦内部把 Tool 切成了
`PixelEraser`，但 `HandMode` 仍为 true（它是"手掌/移动"那一档开的）→ 图标不亮。

```csharp
// 现在
active: (app.Tool is Tool.Eraser or Tool.PixelEraser)
        && (!s.HandMode || s.IsPalmErasing)     // 手掌擦进行中也要亮
```

`HandMode` 原本是"我要拖画面、不写字"，那时压暗工具是对的；
但它和"手掌擦"（一次临时橡皮手势）共用了同一个开关，高亮被误伤。

### 5.3 所有地方都能手掌擦（已实现）

原先入口被 `DocCam.Active &&` 包住，主界面完全没有。
现在 `Engine.Input.OnPointerDown` 在展台之后加了 `TryPalmEraseDown(...)`。

**判定抽成共用类** `InkEngine/Input/PalmDetector.cs`（展台和主界面调同一份阈值），
展台原先私有的 `_fingerSizeLogical` 基线逻辑也搬了进去。

#### 误触保护 —— 用户点名的红线

用户原话：**"别像之前明明是要批注，但是橡皮擦出来了"**。
所以主界面不是"看到宽触点就擦"，而是把展台里验证过的保护**一条不少**搬过来：

| 保护 | 作用 |
| --- | --- |
| `ptype != PT_TOUCH` → 直接返回 | 笔/鼠标永远不走手掌擦 |
| `touchSize <= 0` → 返回 | 面积不可信的屏（部分红外/驱动）不猜 |
| `_penDownForPalm` → 返回 | 笔正压着屏幕时不擦 |
| `now - _lastPenContactTick < 500ms` → 返回 | **最关键**：刚写完字抬笔后 500ms 内不擦 |
| 命中界面/PPT 条/计时卡/浮层 → 返回 | 手掌压在工具条上不当擦除，也不吞这一下 |

最后一条对应展台的 `ChromeHit`。第 4 条是最容易漏的：只看"当下笔有没有压着"
是不够的——老师写完一个字、抬笔、手掌紧跟着落下，这一下就会被当成手掌擦，
把刚写的字擦掉。

> 单元测试 `PalmErase_GuardWindow_BlocksRightAfterPen` 与
> `PalmDetector_Thresholds_MatchReferenceProduct` 钉住这两块。


## 六、日志佐证（这台机器）

```
session.json
  touch.downs = 58
  touch.contacts = { one:30, two:12, three:9, fourPlus:7, max:6 }
  touch.verdict = { write:30, gesture:11, erase:9, ignore:8 }
  touch.size = { min:11, max:84, avg:29.1, hist:[22,26,9,1,0,0] }
  touch.wouldPalm = 1
  touch.modes = { gesture:58, single:0 }
```

- **`verdict.erase = 9`**：手掌擦确实触发了 9 次（不是"完全没反应"）；
- 但 `inkteach.log` 里 **`[DocCam]` 一次都没有**，`[touch] 汇总 0 次触点` 出现两次
  → 这 58 次触摸**全部发生在主界面**，没有一次走展台那条路。

⚠ 这里有个矛盾值得后续查：`session.json` 的 `touch` 段有 58 次，
而日志里 `[touch] 汇总 0 次触点`。两处统计口径不同（`session.json` 那个是
`TouchDiagFeed` 在 `OnPointerDown` 一开始就记的，日志那个汇总大概是另一条路径），
**本次不作结论**，但下次改手掌擦时一并核对。

另外这台机器 `perf.fps = 2.3`、`avgMs = 4.55`、`maxMs = 90.8`、`slow150 = 0`——
`maxMs` 90.8 但 `slow150=0` 说明是偶发单帧，不是持续卡顿。Intel HD 630 属于弱 GPU，
这个数字不意外，先不动。

## 七、附：用户数量（截至 2026-12-08）

来源 `tools/device-stats.ps1`（GitCode 私有仓 `devices/*.json`，用户可在设置里关掉，
所以是"愿意上报"的下限）：

| 指标 | 数量 |
| --- | ---: |
| **设备卡总数（安装量下限）** | **296** |
| 最近 0 天启动 | 21（7%） |
| 最近 1 天启动 | 31（10%） |
| 最近 7 天启动 | 64（22%） |
| 最近 30 天启动 | 154（52%） |
| 首次安装 2026-10 | 150 |
| 首次安装 2026-11 | 110 |
| 首次安装 2026-12 | 36 |

地区：CN 102、SG 2、HK 1、RU 1、US 1、未知 189。
机型 Top3：HONOR HGF-WX6-V（23，开发机同款）、SEEWO MT71A-SHG（13）、SEEWO MT81A-SHA（9）。

版本分布里 **9.2.9 还有 63 台**（最大单一版本），10.2.2 尚未成为主力——
说明大部分用户没升级，改手掌擦的收益面要先考虑这一点。
