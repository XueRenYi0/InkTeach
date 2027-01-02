# InkTeach 语义索引（跨文件流程）

> **结构看 `docs/tree-map.md`**（自动生成：目录 = 功能域、文件名 = 功能块、行数、文件头职责）。
> 本文只记树答不了的那一层：**用户需求 → 首读哪 1 个文件 → 下一跳**。
> 不列全部文件、不写行号；行号看 `docs/section-map.md`，或直接 `grep -n`。
>
> 维护：只在新功能、入口换文件、跨文件关系变化时改本文；纯改方法内部不动。

## 1. 先看哪一层

```
需求/功能词
  → docs/tree-map.md     找“大概在哪个目录、有多大”（自动、零维护）
  → 本文                  找“先读哪个文件、下一跳是谁”（人工、30 条）
  → section-map / grep    找“文件内哪一段”
```

分层：`InkLocalization ← InkEngine ← InkUi ← InkTeach`。界面只认
`IOverlayUi / IUiHost / IEngineCommands`（`InkEngine/Ui.cs`），不碰文档模型。

## 2. 跨文件流程（32 条）

| 需求 / 功能 | 首读 | 下一跳 | 测试 |
| --- | --- | --- | --- |
| 新增/修改自检模式 | `InkTeach/Host/App.Modes.<域>.cs`（Dev/Doc/Ink/Shape/Sys/Ui） | `App.Modes.Catalog.cs`（总表）· `--list-modes` | 该模式自身 |
| 操作条颜色/粗细/线型 | `InkEngine/Core/Engine.SelectionBar.cs` | 外观 `InkEngine/Rendering/Overlay.SelectionBar.cs` | `--seltest` |
| 操作条按钮动作 | `InkEngine/Core/Engine.SelectionBar.Actions.cs` | `Engine.SelectionBar.cs` | `--seltest` |
| 框选/套索/拖动/对齐 | `InkEngine/Core/Engine.Selection.Gesture.cs` | `InkEngine/Core/Selection.cs` | `--seltest` / `--lassotest` |
| 图形端点编辑/吸附 | `InkEngine/Core/Engine.Selection.Vertex.cs` | `Model.Stroke.Curves.cs` · `Model.Stroke.Tangent.cs` · `Model.Stroke.Solids.cs` | `--handletest` |
| 图形绘制期吸附/正比例/步骤引导 | `InkEngine/Shapes/Engine.ShapeTools.cs` | `InkEngine/Shapes/ShapeAnchorSnap.cs`（关键点吸附）· `ShapeAspectLock.cs`（Shift 1:1）· `Rendering/Overlay.Frame.cs`（小圆环） | `--unittest Shape` / `--shapetest` |
| 图片美化 | `InkEngine/Core/Engine.Selection.Beautify.cs` | `InkEngine/Export/PhotoBeautify.cs` | `--inkbeautify` |
| 收藏拖拽排序 | `InkEngine/Shapes/Engine.Library.Input.cs` | `ShapeLibrary.cs::ReorderBefore` | `--librarytest` |
| 收藏面板/菜单/布局 | `InkEngine/Shapes/Engine.Library.cs` | `Engine.Library.Menu.cs` · `Engine.Library.Layout.cs` · 让开工具条：`Core/BarClearance.cs` | `--librarytest` / `--unittest BarClearance` |
| 收藏存储/分类/回收站 | `InkEngine/Shapes/ShapeLibrary.cs` | `LibraryLayout.cs` · `CollectionFingerprint.cs` | `--librarytest` |
| 截图取景框/读数 | `InkEngine/Rendering/Overlay.Capture.cs` | 同文件 `DrawCaptureOverlay` 段 | `--capturetest` |
| 截图确认/数据 | `InkEngine/Input/Engine.Capture.cs` | `InkEngine/Export/ScreenCapture.cs` | `--capturetest` |
| 停顿成型 | `InkEngine/Input/Engine.Input.cs` | `InkEngine/Input/DwellAssist.cs` | `--dwelltest` |
| 触摸手势 | `InkEngine/Input/Engine.TouchGestures.cs` | `InkEngine/Input/Touch.cs` · `InkEngine/Input/TouchGesturePrefs.cs`（gestures.* / input.wheel.* 纯映射与默认值） · `InkEngine/Doc/DocImport.Pan.cs`（文档捏合缩放 / 放大后两轴平移 / 触控板 GID_ZOOM 缩放；手势开关在 `Platform/Native.cs::DisableSystemPressAndHold` + `Core/Engine.Host.cs` 的 `WM_GESTURE`） | `--touchtest` / `--ppttouchtest`（PPT 工具栏混合触摸、捕获丢失回归） |
| 指针输入/橡皮 | `InkEngine/Input/Engine.Input.cs` | `InkEngine/Input/PenInput.cs` · `PointerInput.cs` | `--inputtest` / `--erasertest` |
| 导出/剪贴板 | `InkEngine/Input/Engine.Clipboard.cs` | `InkEngine/Export/Export.cs` · `Clipboard*.cs` | `--iotest` |
| 自动存档/恢复 | `InkEngine/Core/Recovery.cs` | `InkEngine/Core/Engine.cs` 自动存档段 | `--recoverytest` |
| 板书历史 | `InkEngine/Core/BoardHistory.cs` | `InkEngine/Core/Engine.cs` 板书历史段 | `--recoverytest` |
| 文档页（PDF/图片） | `InkEngine/Doc/DocImport.cs` | `DocPages.cs`（1× 底图） · `DocPatch.cs`（可见区高清补丁；每帧由 `Engine.Host.cs` 的 `SyncDocPatch` 挑压着页的窗口驱动） · `Pdfium.cs` · `DocStore.cs` · `Core/UnreadableNotes.cs`（没读进来的批注原文件保护） · `DocResumeStore.cs`（上次看到第几页） | `--doctest` / `--zoomtest` / `--docmem` |
| 文档/课件跨路径改名·复制候选 | `InkEngine/Core/NoteLineageIndex.cs` | `Doc/DocFileSync.cs`（PDF 改名承接与复制提示） · `Doc/DocImport.cs`（PDF 导入） · `Ppt/Ppt.cs`（PPT 承接与历史候选） · `Ppt/PptSlideZipMap.cs`（WPS 稳定页键） | `--unittest NoteLineage` / `--unittest PptSlideZipMap` / `--unittest DocPageSync` |
| 课堂计时 / 点名 | `InkEngine/Classroom/Classroom.cs`（计时） · `Classroom/RollCall.cs`（点名） | `Classroom/ClassroomTools.cs`（总成、自动穿透、对引擎的接口） · `Classroom/ClassroomDraw.cs`（绘制） · `Doc/DocImport.cs` 的 `StartDocView`（文档打开后自动挂回「时间」挂钟） | `--timertest` / `--rolltest` |
| 课堂分贝仪 | `InkEngine/Classroom/NoiseMeterSession.cs` | `NoiseAudioCapture.cs` · `NoiseMeterLogic.cs` · `NoiseCultivation.cs` · `NoiseStudyExtras.cs` · `NoiseMeterLayout.cs` · `NoiseMeterRender.cs` · `NoisePopoverRender.cs` · `NoiseSoundSynth.cs` · `NoiseCultivationRender.cs` · `NoiseMeterEffects.cs` · `NoiseMeterFiveVfx.cs` · `NoiseMeterWallpaper.cs` · `NoiseWallpaperVfx.cs` · `NoiseClassProfileDialog.cs` · `InkUi/Shell/FullUi.Interaction.cs` | `--unittest NoiseMeter` / `--noisetest` / `--noiseshow`（`InkTeach/SelfTests/E2E/NoiseStudyV5Test.cs`） |
| PPT 批注 | `InkEngine/Ppt/Ppt.cs` | `PptLaunch.cs` · `PptLink.cs`（`PptWatcher` 命令执行/结束放映复核重试） · `PptComSource.cs`（`InvokeView` COM 忙重试→强制重绑→放映窗按键兜底） · `PptComLate.cs`（`Invoke0Ex` 回传 HRESULT） · `Core/UnreadableNotes.cs`（没读进来的批注原文件保护） · `Core/Engine.Host.cs` 的 `PptHotkeys`（放映期临时全局键：工具键 + PageUp/PageDown/方向键统一走翻页条） · `InkEngine/Platform/ShortcutRouting.cs`（裸翻页键表、注册组）与 `Engine.Host.cs`（Esc、批注快捷键全局作用域、常驻/临时注册优先级） · WndProc 放映期对 `WM_MOUSEACTIVATE` / `WM_POINTERACTIVATE` 一并答 NOACTIVATE（鼠标、笔 / 手指都不把前台从放映程序手里拿走） · `Engine.Keyboard.cs` 的 `SetKeyboardMode` 保持纯放映窗 NOACTIVATE，`Engine.Update.cs` 的 `FinishUiPointer` / `CancelUiPointerCapture` 经 `Ppt.cs::RestorePptForegroundAfterUiInput` 收尾恢复被批注层占住的放映焦点 | `--ppttest` |
| 聚焦放大（放映时冻结整屏、滚轮/双指缩放批注） | `InkEngine/Ppt/Ppt.cs` 的 `ToggleFocus` / `EnterFocus`（状态机 + 相机夹取 `ClampFocusAxis`） | 入口 = PPT 翻页条 `PptBar.FocusCell` / `ZoneAt`，绘制见 `Rendering/Overlay.Ui.cs` 的 `DrawPptFocusButton` · 冻结图画在内容层：`InkEngine/Rendering/Overlay.Ui.cs` 的 `DrawFocusImage` · 滚轮：`InkEngine/Platform/Engine.Hotkey.cs` 的 `FocusWheelFromUi` · 空格拖动 / 抬手：`InkEngine/Input/Engine.Input.cs` 的 `BeginFocusPan` / `FocusPanMove` · 双指缩放平移：`InkEngine/Doc/DocImport.Pan.cs` 的 `DocPinchPanEligible` · 聚焦里触摸单指先喂 `InkEngine/Input/Engine.TouchGestures.cs` 的 `TouchDownDispatch`，两指 / 擦 / 漫游接管时 `CancelFocusPan` 让位 · 聚焦里箭头格退出聚焦并穿透：`InkEngine/Platform/Engine.Hotkey.cs` 的 `SetPassThrough` 先调用 `ExitFocus` · 拖动平移入口在缩放百分比菜单：`Ppt.cs` 的 `ToggleFocusPan`（换工具自动退出）· 主条外面的「结束放映」独立尾按钮：`InkUi/Shell/FullUi.cs` 的 `TailRect` / `DrawTailEndShow`（不参与 `_order` / 钉住 / 密度） | `--unittest PptFocus` / `--ppttest` |
| 工具栏格子的顺序 / 钉住（所有档位都可排序） | `InkUi/Shell/FullUi.cs` 的 `ToolbarOrderState`（顺序表 `_order.Order`）与 `LoadCellOrder` | 设置页宫格拖动换顺序：`InkUi/Shell/FullUi.Interaction.cs` 的 `MoveChipTo` / `ChipSlotAt` · 拖动虚影画在 `InkUi/Panels/FullUi.Pages.cs` · 顺序落 `cellOrder`（稳定 key，默认顺序不写）、取消钉住落 `unpinned` · 完整/极简只排序（极简只拖可见 5 格），自定义才画钉住 · 「更多」固定最后；「重置顺序」只清 `cellOrder`，不动档位/钉住 | `--paneltest` |
| 回放 | `InkEngine/Replay/Replay.cs` | `Rendering/Overlay.Readout.cs` 回放段 | `--replaytest` |
| AI 题卡 | `InkEngine/Ai/AiCard.cs` | `AiQuestionClient.cs` · `Shapes/FigureRenderer.cs` | `--imgcardtest` |
| 左右边缘翻页条 | `InkEngine/Ppt/PageEdge.cs`（几何，绘制 / 命中 / 脏区共用一份） | `InkEngine/Ppt/PageEdgeBar.cs`（悬停高亮 + 穿透下的两块接输入小窗） · `Doc/DocImport.Pan.cs` 的 `PageEdgeVisible` / `PageEdgePress` · 绘制在 `Rendering/Overlay.Readout.cs` 的 `DrawPageEdges` · 脏区在 `Rendering/Overlay.Frame.cs` · 每条形状的开关落 `ui.pageEdge`（2026-12-16 起默认开；关写 `"0"`） | `--ppttest` |
| 四个条（侧边翻页条 / 底部翻页条 / 放大条 / 批注栏）各自的开关、大小、外框不透明度、横竖、位置 | `InkEngine/Ppt/BarSetup.cs`（设置、落盘 `bars.*`、摆条手势、`MainUnit` / `PageUnit` 等各自的单位） | 设置页几何 `InkUi/Framework/BarsSettingsLayout.cs`，绘制 / 命中 / 执行在 `InkUi/Panels/FullUi.Settings.cs` 的 `DrawBarsSection` / `ActivateBarPart` · 批注栏的大小与封顶：`InkUi/Shell/FullUi.Interaction.cs` 的 `ScaleBar` / `BarScaleCap` · 条上数字收字号：`InkEngine/Rendering/BarTextFormats.cs` · 圆点手柄：`Rendering/Overlay.Readout.cs` 的 `DrawBarGrips` · `windowOpacity` / `uiscale` 只在第一次启动时抄给四个条（`AdoptBars`） | `--unittest Bar` / `--ppttest` / `--settingsaudit` |
| 非课件时工具栏（收球贴边 / 仅 PPT 显示+托盘） | `InkEngine/Core/Engine.cs` 的 `BarIdleMode` | `InkEngine/Platform/TrayIcon.cs`（系统托盘） · `InkUi/Shell/FullUi.cs` / `FullUi.Interaction.cs`（两阶段收球贴边 + `BarSuppressed` 桌面零痕迹） · 落 `barOnlyPpt` | `--traytest` |
| **窗口置顶 / 让位给会议小窗** | `InkEngine/Core/Engine.Host.cs` 的 `ReassertTopmost`（每 250ms 重申层级）+ `SyncOverlayZOrder`（状态切换时按 `Platform/WindowZOrderPolicy.cs` 归位） | 桌面批注 / PPT 放映**始终置顶**；白板 / PDF / 展台跟着「白板 / PDF 窗口置顶」偏好走——**2026-12-20 起默认开 = 强制置顶**（任务栏有时盖在白板上，用户反馈），关 = 普通全屏应用窗礼让会议 / 录屏置顶窗。策略见 **`docs/architecture.md` ADR-007** · 临时让位 `EnterSystemDialogMode(ms)` · 样式在 `Rendering/Overlay.cs` 的 `Create` | `--topmosttest` · `--unittest WindowZOrder` / `UiProfile` · 真机：开置顶的会议小窗 + 普通窗口各一个对照 |
| OCR / 手写优化 | `InkEngine/Ai/OcrClient.cs` | `InkEngine/Text/HandwritingOptimize.cs` | `--handocr` / `--handreplace` |
| 文本框 / 公式 | `InkEngine/Text/TextBoxEditing.cs` | `MathRenderer.cs` · `LatexCompat.cs` | `--textboxsim` |
| 图形识别 | `InkEngine/Shapes/ShapeRecognize.cs` | `PointCloudRecognizer.cs` | `--inktest` |
| 图形卡 / 图形库 | `InkEngine/Shapes/ShapeCatalog.cs` | `ShapePreview.cs` | `--shapepaneltest` |
| 图形面积擦除（熔墨零变形） | `InkEngine/Core/Model.Stroke.cs`（`InkPieces` / `MeltToInkParts`） | `Model.Stroke.Tangent.cs`（`ShapeOutlineCore`）· `Model.Stroke.Solids.cs`（`BuildCenterlineCore`）· `Model.InkDocument.cs`（`ApplyErase`） | `--shapemelttest` / `--pixelerasetest` |
| 设置页 | `InkUi/Panels/FullUi.Settings.cs` | `InkEngine/Core/Settings.cs`（`TrySave` 成败 + 原因） · `InkEngine/Rendering/Engine.UiBridge.cs`（`SettingsGate` 排期与失败提示、`Engine.Host.cs` 空闲唤醒 / 关机 `WM_QUERYENDSESSION` 兜底） · `InkUi/Framework/GestureWheelSettingsLayout.cs`（手势与滚轮布局） | `--settingsaudit` |
| 更多面板 / 日志页 / 更新说明页 | `InkUi/Panels/FullUi.MorePanel.cs` · `InkUi/Panels/HelpUi.cs` | `InkUi/Shell/FullUi.Interaction.cs` | `--paneltest` / `--settingsaudit` |
| 最近文档（更多 → 最近文档） | `InkUi/Panels/FullUi.Pages.cs`（那一小条） | `InkEngine/Doc/DocImport.cs` 打开成功时记一条 · `Doc/DocStore.cs` 的 `RecentDocs` 线格式 | `--paneltest` / `--doctest` |
| 键位 / 热键 | `InkEngine/Platform/KeyBindings.cs` | `InkEngine/Platform/ShortcutRouting.cs` · `InkEngine/Core/Engine.Host.cs`（输入分发与注册） · `InkEngine/Platform/Engine.Hotkey.cs`（动作执行） · 文档 `H` / 按住 `空格`（不在键位表）在 `InkEngine/Doc/DocImport.Pan.cs` | `--keytest` |
| 自动更新（有清单的文件级事务） | `InkEngine/Platform/Update.cs` | `InkEngine/Platform/UpdateInstall.cs` · `InkEngine/Platform/UpdateSafety.cs`（历史备份只读提示） · `InkEngine/Platform/Engine.Update.cs` · `publish.ps1` · `installer/InkTeach.iss` | `--updatetest` |
| 启动 / 默认箭头 / 后台待命 | `InkTeach/Host/App.cs` | `InkEngine/Core/StartupArgs.cs` · `InkEngine/Core/Engine.Host.cs`（首次显示前设置穿透） · `InkEngine/Platform/Engine.Update.cs` 的 `ActivateFromExternal`（唤醒只展开工具条） | `--startupcheck` |
| 用户数据根目录 / 学校还原卡 | `InkEngine/Core/UserDataPaths.cs` | `InkEngine/Core/Engine.Host.cs`（启动选定根） · `InkEngine/Core/Settings.cs` · `InkEngine/Platform/Backup.cs` · `installer/InkTeach.iss` | `--unittest UserDataPaths` · `--datapathprobe`（`InkTeach/SelfTests/E2E/DataPathProbe.cs`，exe 放非系统盘连跑两次） |
| 界面 Profile（`--profile` / active.txt / 单实例切换） | `InkEngine/Core/StartupArgs.cs` · `InkEngine/Core/ProfileSwitch.cs` | `InkUi/Shell/FullUi.cs`（`EnsureProfileSnapshot` / `CanActivateProfile`）· `InkTeach/Host/Program.cs`（WM_COPYDATA 交接）· `InkEngine/Platform/Engine.Update.cs`（`PumpProfileSwitch`） | `--unittest UiProfile` / `--profiletest` |
| 本地化 | `InkLocalization/Loc.cs` | `Locales/*/core.json` | `--langaudit` |

## 3. 容易走错的同名/近名文件

| 需求 | 认准 | 不要误读 |
| --- | --- | --- |
| 产品选择框 | `InkEngine/Core/Selection.cs` | `InkTeach/SelfTests/E2E/Selection.cs`（自检） |
| 截图三件套 | `Overlay.Capture.cs`（画）/ `Engine.Capture.cs`（状态）/ `ScreenCapture.cs`（抓屏） | 三个都叫 Capture，先按“画/状态/抓屏”分 |
| 收藏存储 vs 面板 | `Shapes/ShapeLibrary.cs`（数据）/ `Shapes/Engine.Library.cs`（面板） | 不要从 `ShapeLibrary` 找 UI |
| 引擎图标 vs 界面图标 | `Rendering/Icons.Paths.cs` / `InkUi/Design/Icons.g.cs` | 一个引擎操作条，一个界面 |
| 宿主主文件 | `InkTeach/Host/App.cs` | `Host/App.Dev.*`、`DevTools/App.Dev.*` 是开发工具 |

## 4. 找代码的顺序

1. `tree-map.md` 定位目录和文件；
2. 本表拿“首读 + 下一跳”；
3. `section-map.md` 或 `grep -n "段落标题"` 拿行号；
4. `Read(offset, limit=250)` 只读那一段；跨层只追 1 跳；
5. 改完跑对应 L1/L2（见 `docs/test-playbook.md`）。

## 5. 维护规则

- 本文只维护“跨文件/易混淆”的 30 条；新增文件先看 `tree-map`，不要往这里加全量清单。
- 新增/改名/换入口：改对应 1 行 + 重跑 `tools/gen-tree-map.ps1`。
- 只改方法内部：本文、tree-map、section-map 都不用动。
- 校验（发版前一起跑）：
  - `tools/check-tree-map.ps1`（树是否过期）
  - `tools/check-section-map.ps1`（行数是否过期）
  - `tools/check-module-map.ps1`（本文引用的文件是否存在）

## 6. 命名与文件头

- partial 拆文件：`<主类型>.<功能>.cs`（`Engine.SelectionBar.cs`、`Overlay.Capture.cs`）。
- 避免 `Misc` / `More` / `Actions` 这类不说明产品功能的尾词；确实没有更好名字时才用。
- 关键文件头 3 行：`// [职责] ...` / `// [测试] ...`；`tree-map` 会自动摘出职责。
- 单文件 800–2,000 行；已低于 2,000 行的文件不要再拆；同一个私有状态机不许拆两处。
