# InkTeach 11.4.6 发布检查单

版本：`11.4.6`  
日期：2027-01-01  
类型：群反馈修复批次（多指触摸卡死、全局键提示、WPS / PowerPoint 混用、翻页条 / 缩放条独立开关、共享外框透明度、索引刷新）

## 核心改动

- **修复一体机多指触摸卡死**（提交 `7b161451`）：
  - 新增 [PointerLiveness.cs](../../../src/InkEngine/Input/PointerLiveness.cs) 触点存活校验；[Engine.Input.cs](../../../src/InkEngine/Input/Engine.Input.cs) / [Engine.TouchGestures.cs](../../../src/InkEngine/Input/Engine.TouchGestures.cs) / [Touch.cs](../../../src/InkEngine/Input/Touch.cs) 按指针 ID 精确跟踪抬手与丢失触点，消除多指同时按压翻页键与画布后残留幽灵触点导致整屏点不动的问题。
  - 边缘翻页条与小白点同步接入精确抬手跟踪：[PageEdgeBar.cs](../../../src/InkEngine/Ppt/PageEdgeBar.cs) / [AssistiveDot.cs](../../../src/InkEngine/Platform/AssistiveDot.cs) / [Overlay.Ui.cs](../../../src/InkEngine/Rendering/Overlay.Ui.cs)。
  - 同步新增单测：[UnitTests.TouchGhost.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.TouchGhost.cs)。
- **修复快捷键「全局生效」原因提示**（提交 `2b49b425`）：
  - [FullUi.Settings.cs](../../../src/InkUi/Panels/FullUi.Settings.cs) 在「全局生效」复选框不可勾选时原地显示原因与改键建议；同步 [QuickRadialSettingsLayout.cs](../../../src/InkUi/Framework/QuickRadialSettingsLayout.cs)。
  - 同步新增单测：[UnitTests.CaptureHotkeys.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.CaptureHotkeys.cs)。
- **修复 WPS 与 PowerPoint 混用错乱**（提交 `9976d5da`）：
  - 新增 [PptHostProbe.cs](../../../src/InkEngine/Ppt/PptHostProbe.cs)（窗口进程 → COM 代理 `CoDecodeProxy` → 安装目录多级宿主识别）与 [PptBlindDeck.cs](../../../src/InkEngine/Ppt/PptBlindDeck.cs)（无页码盲翻兜底）。
  - [Ppt.cs](../../../src/InkEngine/Ppt/Ppt.cs) / [PptComSource.cs](../../../src/InkEngine/Ppt/PptComSource.cs) / [PptBar.cs](../../../src/InkEngine/Ppt/PptBar.cs) / [PptLink.cs](../../../src/InkEngine/Ppt/PptLink.cs) / [BarLayout.cs](../../../src/InkEngine/Ppt/BarLayout.cs) / [Overlay.PptBar.cs](../../../src/InkEngine/Rendering/Overlay.PptBar.cs) 收口宿主切换、页码未知时的批注换页与翻页条显示。
  - 同步新增单测：[UnitTests.PptMixed.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.PptMixed.cs)。
- **翻页条 / 缩放条拆分为两个独立开关**（提交 `4601ede2`）：
  - [FullUi.Settings.cs](../../../src/InkUi/Panels/FullUi.Settings.cs) / [UiProfilePreferences.cs](../../../src/InkUi/Framework/UiProfilePreferences.cs) / [FullUi.cs](../../../src/InkUi/Shell/FullUi.cs) / [FullUi.MorePanel.cs](../../../src/InkUi/Panels/FullUi.MorePanel.cs) 将设置 → 课件与白板中的「显示翻页条」「显示缩放条」拆分为两个独立开关；[Overlay.Readout.cs](../../../src/InkEngine/Rendering/Overlay.Readout.cs) / [Overlay.PptBar.cs](../../../src/InkEngine/Rendering/Overlay.PptBar.cs) / [Engine.UiBridge.cs](../../../src/InkEngine/Rendering/Engine.UiBridge.cs) 配合独立显隐与接输入小窗。
  - 同步更新单测：[UnitTests.PageZoomBar.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.PageZoomBar.cs)。
- **批注栏、翻页条与缩放条共用一档外框透明度**（提交 `54e2063c`）：
  - [WindowOpacityPresets.cs](../../../src/InkEngine/Platform/WindowOpacityPresets.cs) 新增光晕强度（0% 低透明自动加可读光晕）；[Overlay.Readout.cs](../../../src/InkEngine/Rendering/Overlay.Readout.cs) / [Overlay.PptBar.cs](../../../src/InkEngine/Rendering/Overlay.PptBar.cs) / [Overlay.Frame.cs](../../../src/InkEngine/Rendering/Overlay.Frame.cs) / [FloatingLayers.cs](../../../src/InkEngine/Rendering/FloatingLayers.cs) / [Ui.cs](../../../src/InkEngine/Rendering/Ui.cs) 共用同一档「工具条外框透明度」。
  - 同步更新单测：[UnitTests.UiProfilePrefs.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.UiProfilePrefs.cs)（外框透明度分档与光晕断言）。
- **多语言与索引**：
  - 4 / 5 号补丁同步更新 9 种语言（en / ja / ko / de / fr / es / pt-BR / ru / it）的 `core.json` / `ui.json` 新增 key。
  - 提交 `70c302eb` 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) / [docs/section-map.md](../../../docs/section-map.md) / [docs/state-map.md](../../../docs/state-map.md)（第 6 个补丁在 Windows 上因行号/排序差异重跑生成器后 `git commit --amend --no-edit` 刷新）。
- **版本与更新说明**（提交 `addae151`）：
  - [InkTeach.csproj](../../../src/InkTeach/InkTeach.csproj) 升至 `11.4.6`。
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) `ReleaseNotesEntries` 顶部新增 `11.4.6`（`2027-01-01`）条目，涵盖一体机多指触摸卡死修复、WPS 与 PowerPoint 混用修复、翻页条/缩放条独立开关 + 共享外框透明度 + 全局键提示三项内容。
  - 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) 与 [docs/section-map.md](../../../docs/section-map.md)。

## 阶段 1 验证（发版前）

| 项目 | 结果 |
| --- | --- |
| 6 个补丁应用 | `git am` 一次成功（`7b161451`、`2b49b425`、`9976d5da`、`4601ede2`、`54e2063c`、`70c302eb`）；临时目录 `D:\LHL-XZX\codeink\.tmp-patch-1146` 已删除 |
| `tools/check-all.ps1`（首次） | 6 项中 5 项 PASS，仅 `tree-map` 因第 6 个补丁在 Windows 下行号/排序差异过期；重跑 `gen-tree-map.ps1` / `gen-section-map.ps1` / `gen-state-map.ps1` 并 amend 第 6 个提交后复跑 |
| `tools/check-all.ps1`（复跑 / 发布前） | **PASS（6/6，0 new warnings，41s）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds：76 large files / 22 wide fields）全绿 |
| `run.ps1 --langaudit` | **PASS**：9 种语言各 841 keys，缺失 0，占位符错 0 |
| `run.ps1 --unittest` | **PASS：376 passed / 0 failed / 8937 ms**；新增注册的 10 条单测全部通过：`PromotedHotkey_BlockReason_TellsWhatToDo`、`PointerLiveness_OnlyLostWhenSilentAndSystemAgrees`、`TouchGestures_TryFindLost_SkipsNewestAndLiveFingers`、`LayerPress_OnlyTheFingerThatPressedOwnsIt`、`PptBlindDeck_OtherHostUnreadable_NeverKeepsOldDeck`、`PptBlindDeck_SameShowGlitch_WaitsForRecovery`、`PptMode_PageUnknown_SwapsInkAndCarriesIt`、`PptHost_InstallDir_TellsWpsFromOffice`、`PageZoomBar_TwoSwitches_WorkSeparately`、`PageZoomBar_ZoomKeepsClearOfPageBar`（另有扩展的 `UiProfilePrefs_WindowOpacityTiers_LowTiersAndSnap` 通过） |
| `run.ps1 --startupcheck` | **PASS：8 通过 / 0 失败**（exit=0） |
| `run.ps1 --ppttest` | **PASS：253 项通过 / 0 失败**（exit=0，含翻页条/缩放条独立开关与接输入小窗检查） |
| `run.ps1 --keytest` | **PASS：键位表、冲突检测、落盘读回、真机注册与批注内按键全部通过（0 失败）**（exit=0） |
| `run.ps1 --settingsaudit` | **PASS：89 通过 / 0 失败**（exit=0，覆盖课件与白板双开关、外框透明度行、快捷键全局生效原因提示） |
| `run.ps1 --touchtest` | **PASS：触摸手势全通（75 项）**（exit=0；其中合成触摸注入子项因本机无触摸数字化仪/焦点条件报 SKIP，不判失败） |

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/gen-tree-map.ps1` / `gen-section-map.ps1` | 发布前重跑：tree-map 544 files / 603 行、section-map 149 files，fresh |
| `tools/check-all.ps1`（发布前手工） | **PASS（6/6，0 new warnings，20s）** |
| `tools/check-all.ps1`（发布脚本内） | **PASS（6/6，0 new warnings，25s）** |
| AOT 正式包 + 门禁包编译 | 成功；新增 `PptHostProbe.cs`（`CoDecodeProxy` / `AccessibleObjectFromWindow`）无 AOT 裁剪/封送报错；仅有既有自检代码与 SharpGen 的既有 IL 告警，check-warnings 0 new warnings |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：16 条 fps 行，书写稳态 119.6～120.3，记录平均 **1.29 ms**（最大 2.89 ms），总帧平均 1.66 ms（最大 3.35 ms），相对 11.4.5 基线 1.19 ms = **1.09 倍**（门禁 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0（门禁 ≤ 3 个刷新周期）；同次 `latency-gate` 实测 `Present→屏幕亮` **9.66 ms**（≈ 1.16 帧，低于 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **1.03 ms**，均值 1.62 ms，P99 **8.61 ms**，输入→收到消息 0.16 ms，Present→屏幕亮 9.66 ms，样本 **1368**（门禁 ≥ 100），`--latbench` 耗时 26.1s |

> 说明：本次正式发版未传 `-SkipChecks`、未传 `-KeepDistTemp`，在系统代理（`http://127.0.0.1:54896`）下执行 `tools/release.ps1 -Notes dist\release-notes-11.4.6.md`，一次性跑完打包、三项 AOT 门禁、提交推流、GitHub Release、GitCode 镜像与 `dist\` 清理；GitCode 代理直通成功（两张附件上传 `http=200`）。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.6-win-x64.zip`（11.1 MB，11,667,390 字节，SHA256 `a7849fe8d165dae16b54802675cfd5219975126f3387832636ff00decb5ea2f4`）；zip 共 30 个条目，0 个反斜杠条目，0 个 `.pdb`，无 `SelfTests` / `DevTools` 残留。
- 安装包：`dist\InkTeach-Setup-11.4.6.exe`（10.0 MB，10,503,667 字节，SHA256 `4da354e77e6e20e09a6b1c1926ba2836edc407dc442b84ae87b308dba31b7b28`）。
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无散落协议文件，无 `SelfTests`、`DevTools`、`.pdb` 残留。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.4.6-win-x64.zip` 与 `InkTeach-Setup-11.4.6.exe` 两件正式产物。

## 发布结果

- 源码提交：`7b161451`（fix(触摸)）＋ `2b49b425`（fix(快捷键)）＋ `9976d5da`（fix(PPT)）＋ `4601ede2`（feat(翻页条)）＋ `54e2063c`（feat(透明度)）＋ `70c302eb`（docs 索引刷新）＋ `addae151`（`chore(release): 升版至 11.4.6 并补充更新说明与索引`）＋ `1ff29ae3`（`release: 11.4.6 更新清单与官网`）；tag `v11.4.6` 指向 `1ff29ae3` 并已推送 `upstream/main`；归档提交为 `docs: 11.4.6 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.6（zip / Setup / `update.json` 已上传）。
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.6（2 个附件上传 `http=200`：`InkTeach-11.4.6-win-x64.zip`、`InkTeach-Setup-11.4.6.exe`；镜像 `update.json` 已更新为 11.4.6）。
- 更新清单：`update.json`（1,537 字节，SHA256 `6a79443a9669a5dc166cd2440b075bb4e18f9eff752427ac90e46d6964b987a1`）version `11.4.6`，`stableVersion` `11.4.5`；官网 `docs\release.json`、`docs\index.html`、`docs\sitemap.xml` 已由 `sync-site.ps1` 同步（稳定版 11.4.5，`latest` 11.4.6）；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：已执行 `curl.exe -s --max-time 25 --proxy http://127.0.0.1:54896 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回 `status: finished`（CF / FY 均 `true`，`throttled: false`，id `0hPk15tBPYIEo7cK`，timestamp `2027-01-01T02:11:53.799Z`）。
