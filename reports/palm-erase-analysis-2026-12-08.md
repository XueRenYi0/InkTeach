# 手掌擦只存在于视频展台（2026-12-08 定位）

> 用户反馈：**"学习的机器上视频展台手掌擦可以用，但是不显示橡皮擦"**
> 日志：`log-20261208-152142-DESKTOP-0IOUN0S`（10.2.2 / Win10 19045 / i5-7400 / Intel HD 630 / 1920×1080 / DPI 1.50）

## 一、结论速览

| 问题 | 结论 |
| --- | --- |
| 主界面（全屏批注）能不能手掌擦？ | **不能。这个功能根本没接主界面**——只有视频展台有 |
| 视频展台手掌擦能用吗？ | 能。日志里 58 次触点、9 次判为 `erase` |
| 为什么"不显示橡皮擦"？ | **`HandMode` 开着时，所有工具按钮一律不高亮**（设计如此，但对手掌擦是错的） |

## 二、根因 1：手掌擦只挂在 `DocCam.Active` 上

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

## 三、根因 2："不显示橡皮擦"是 `HandMode` 把高亮全关了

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

## 四、修法（建议）

### 4.1 展台橡皮高亮：让手掌擦自己说话

```csharp
// DocCamRender.cs:343
active: (app.Tool is Tool.Eraser or Tool.PixelEraser)
        && (!s.HandMode || app.IsPalmErasing)     // 手掌擦进行中也要亮
```

`DocCamSession.IsPalmErasing` 已经存在（`Engine.Input.cs:218` 就在读它），不用新增状态。

### 4.2 主条工具格：手掌擦不压暗

```csharp
// FullUi.MorePanel.cs:1272
if ((st.DocPanMode || (st.DocCamActive && st.DocCamHandMode)) && !st.PalmErasing) return false;
```

需要在 `UiState` 里加一个 `PalmErasing`（`Engine.UiBridge.cs:282` 那份快照里
`PalmEraseActive` 是现成的引擎字段，直接搬）。**注意 `UiState` 是每帧读的缓存对象，
只能加字段搬运，不许在 `SnapshotState` 里做计算**（见 AGENTS.md 0.0）。

### 4.3 主界面也支持手掌擦（真正的功能补齐）

这是用户"在别的机器上也想用"的正解，但不是一行改动能解决的：

1. **判定要抽出来**：现在 `IsPalmSized` / `_fingerSizeLogical` 都在 `DocCamSession` 里，
   主界面没有"手指基线"这套自适应。要挪到 `InkEngine` 或一个共用的 `PalmDetector`。
2. **入口要挪**：`Engine.Input.cs:215` 的 `DocCam.Active &&` 要变成
   "展台优先，否则走主界面手掌判定"。
3. **误触保护要一起带过去**：`_penDown` / 最近 500ms 有笔就吞掉——这条在展台里已经验证过，
   主界面同样需要，否则写字时压到手掌会把字擦掉。
4. **`ChromeHit` 要换成主条命中**：展台有 `ChromeHit` 防止手掌压到工具条，
   主界面得换成 `UiContains` / `PptBarContains` / 各卡片。

**建议分两步**：先做 4.1 + 4.2（让现有的展台手掌擦"看得见"，改动小、风险低），
再单独评估 4.3（主界面手掌擦 = 新功能，要真机触摸屏验收）。

## 五、日志佐证（这台机器）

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

## 六、附：用户数量（截至 2026-12-08）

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
