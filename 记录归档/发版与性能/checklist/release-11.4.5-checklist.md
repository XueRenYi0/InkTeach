# InkTeach 11.4.5 发布检查单

版本：`11.4.5`  
日期：2026-12-31  
类型：分贝仪体验升级＋输入/快捷键基础架构优化（输入路由统一、批注键全局作用域、WPS 宿主识别、多屏脏区与配置落盘排期）

## 核心改动

- **分贝仪缩放与全屏壁纸体验升级**（提交 `be1d2b9c`）：
  - [NoiseMeterLayout.cs](../../../src/InkEngine/Classroom/NoiseMeterLayout.cs) / [NoiseMeterSession.cs](../../../src/InkEngine/Classroom/NoiseMeterSession.cs) / [Engine.Cursor.cs](../../../src/InkEngine/Rendering/Engine.Cursor.cs)：修复右下角拖拽缩放方向反转与锚点漂移，改为 **1:1 跟手缩放**，并补齐缩放（`ResizeNWSE`）/ 移动（`Move`）光标。
  - [NoiseMeterRender.cs](../../../src/InkEngine/Classroom/NoiseMeterRender.cs) / [NoisePopoverRender.cs](../../../src/InkEngine/Classroom/NoisePopoverRender.cs) / [NoiseMeterWallpaper.cs](../../../src/InkEngine/Classroom/NoiseMeterWallpaper.cs)：极简分贝与自习修仙统一在徽章右上角常驻 `⛶` 全屏按钮（一键展开全屏壁纸，底栏「退出全屏」缩回徽章），去掉冗余的独立壁纸开关。
  - 同步更新 E2E / 单测：[NoiseMeterTest.cs](../../../src/InkTeach/SelfTests/E2E/NoiseMeterTest.cs)、[NoiseStudyV5Test.cs](../../../src/InkTeach/SelfTests/E2E/NoiseStudyV5Test.cs)、[UnitTests.NoiseMeter.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.NoiseMeter.cs)。
- **输入路由与快捷键全局作用域**（提交 `8af3e8b1`）：
  - 新增 [ShortcutRouting.cs](../../../src/InkEngine/Platform/ShortcutRouting.cs) 统一裸翻页键与 Esc 路由；[Engine.Host.cs](../../../src/InkEngine/Core/Engine.Host.cs) / [Engine.Radial.cs](../../../src/InkEngine/Platform/Engine.Radial.cs) 收口到 `TryRoutePptPagingKey` / `TryForwardPptEscape`，消除更多面板 / 穿透态下的重复翻页与误触发。
  - 所有可编辑批注快捷键支持在设置页单独勾选「全局生效」（`AnnotationGlobal` / `SetAnnotationGlobal`）：[Engine.UiBridge.cs](../../../src/InkEngine/Rendering/Engine.UiBridge.cs) / [Engine.Host.cs](../../../src/InkEngine/Core/Engine.Host.cs) / [Ui.cs](../../../src/InkEngine/Rendering/Ui.cs) / [UiHost.cs](../../../src/InkEngine/Rendering/UiHost.cs) 实现冲突检测、失败回滚与限频重试；设置页 UI 在 [FullUi.Settings.cs](../../../src/InkUi/Panels/FullUi.Settings.cs) / [FullUi.Settings.PenPicker.cs](../../../src/InkUi/Panels/FullUi.Settings.PenPicker.cs)。
- **WPS 放映识别、多屏脏区与配置落盘优化**（提交 `8af3e8b1`）：
  - 放映宿主识别：[Ppt.cs](../../../src/InkEngine/Ppt/Ppt.cs) / [PptComLate.cs](../../../src/InkEngine/Ppt/PptComLate.cs) / [PptComSource.cs](../../../src/InkEngine/Ppt/PptComSource.cs) 优先按真实窗口进程识别 WPS / PowerPoint。
  - 脏区与多屏：[FloatingLayers.cs](../../../src/InkEngine/Rendering/FloatingLayers.cs) 将右缘滚动条并入浮动图元登记表，[Overlay.Content.cs](../../../src/InkEngine/Rendering/Overlay.Content.cs) / [Overlay.Frame.cs](../../../src/InkEngine/Rendering/Overlay.Frame.cs) / [Overlay.cs](../../../src/InkEngine/Rendering/Overlay.cs) 统一滚动条脏区计算；[MultiMonitorSkip.cs](../../../src/InkEngine/Rendering/MultiMonitorSkip.cs) 多屏必画窗口免重复预扫；[Engine.Selection.Gesture.cs](../../../src/InkEngine/Core/Engine.Selection.Gesture.cs) 参数拖动按新旧包围盒双标脏（`MarkDocChanged(previousBounds, nextBounds)`）。
  - 配置落盘排期：[Settings.cs](../../../src/InkEngine/Core/Settings.cs) 增加 `WaitMs` 与失败退避，[Engine.UiBridge.cs](../../../src/InkEngine/Rendering/Engine.UiBridge.cs) / [Engine.Host.cs](../../../src/InkEngine/Core/Engine.Host.cs) 主循环按到期排期自动落盘，[ConfigTransfer.cs](../../../src/InkEngine/Platform/ConfigTransfer.cs) 导入配置后同步重建路由并给出保存失败提示；[Engine.Library.cs](../../../src/InkEngine/Shapes/Engine.Library.cs) 配合收口。
  - 同步更新单测 / E2E：[PanelAndKeys.cs](../../../src/InkTeach/SelfTests/E2E/PanelAndKeys.cs)、[PptStorage.cs](../../../src/InkTeach/SelfTests/E2E/PptStorage.cs)、[SettingsAudit.cs](../../../src/InkTeach/SelfTests/E2E/SettingsAudit.cs)、[UnitTests.Core.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.Core.cs)、[UnitTests.Ppt.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.Ppt.cs)。
- **版本与更新说明**：
  - [InkTeach.csproj](../../../src/InkTeach/InkTeach.csproj) 升至 `11.4.5`；
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) `ReleaseNotesEntries` 顶部新增 `11.4.5`（`2026-12-31`）条目，涵盖分贝仪缩放与全屏壁纸体验升级、输入路由与快捷键全局作用域、WPS 放映识别 / 多屏脏区 / 配置落盘优化三项内容；
  - 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) 与 [docs/section-map.md](../../../docs/section-map.md)（提交 `82f6f2f2`）。

## 阶段 1 验证（发版前）

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1`（合并两批改动后） | **PASS（6/6，0 new warnings，41s）**：build/warnings、tree-map、section-map、module-map、headers、structure 全绿 |
| `--unittest`（全量 L1） | **PASS：366 passed / 0 failed / 9265 ms** |
| `--startupcheck` | **PASS：8 通过 / 0 失败** |
| `--keytest` | **PASS：键位表、冲突检测、落盘读回、真机注册与批注内按键全部通过（0 失败）** |
| `--ppttest` | **PASS：252 项通过（0 失败）** |
| `--settingsaudit` | **PASS：89 通过 / 0 失败** |
| `--overlayaudit` | 检查结果 **11 通过 / 0 失败**；进程退出时出现既有 .NET 10 CLR shutdown assert（`Attempt to execute managed code after the .NET runtime thread state has been destroyed`），在 `5d53231b` 基线同样复现，非本版改动引入 |
| `--conicpaneltest` | 首次 469 通过 / 1 项偶发失败（图像变换顶部拖动挪位），复跑 **470 通过 / 0 失败，exit=0** |
| `--noisetest` | **PASS：79 通过 / 0 失败** |

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/gen-tree-map.ps1` / `gen-section-map.ps1` | 已重新生成：tree-map 539 files（598 行）、section-map 149 files，fresh |
| `tools/check-all.ps1`（发布前手工） | **PASS（6/6，0 new warnings，22s）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds：76 large files，22 wide fields）全绿 |
| `tools/check-all.ps1`（发布脚本内） | **PASS（6/6，0 new warnings，22s）** |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：16 条 fps 行，书写出帧稳态 119.6–120.5，记录平均 **1.19 ms**（最大 1.66 ms），总帧平均 1.51 ms（最大 2.07 ms），相对 11.4.4 基线 1.19 ms = **1.00 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0（门槛 ≤ 3 个刷新周期）；同步 `latency-gate` 实测 `Present→屏幕亮` **17.46 ms**（≈ 2.10 帧，仍在 3 个刷新周期内） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **1.06 ms**，均值 1.88 ms，P99 **8.55 ms**，输入→收到消息 0.19 ms，Present→屏幕亮 17.46 ms，样本 **1358**（门槛 ≥ 100），`--latbench` 耗时 26.9s |

> 说明：本次正式发版未传 `-SkipChecks`、未传 `-KeepDistTemp`，在系统代理（`http://127.0.0.1:54896`）下由 `tools/release.ps1 -Notes dist\release-notes-11.4.5.md` 一次性跑完打包、三项 AOT 门禁、提交推流、GitHub Release、GitCode 镜像与 `dist\` 清理；GitCode 代理直通成功（两张附件均 `http=200`），无需无代理补跑。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.5-win-x64.zip`（11.1 MB，11,656,234 字节，SHA256 `31EDDEE0807276CB448368F3E26DC6C4FBD132EDE19406B2BD9855CB1E60E7A2`；zip 内 30 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.4.5.exe`（10.0 MB，10,497,237 字节，SHA256 `4B9E1F3B2A4A0E4934B715075F36A44C4D6722DF884A2A5C8CD7D5554AA8B2E7`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无散落协议文件，无 `SelfTests`、`DevTools`、`.pdb` 残留。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.4.5-win-x64.zip` 与 `InkTeach-Setup-11.4.5.exe` 两件正式产物。

## 发布结果

- 源码提交：`be1d2b9c`（分贝仪改进）＋ `8af3e8b1`（合作伙伴基础架构优化补丁）＋ `82f6f2f2`（`chore(release): 升版至 11.4.5 并补充更新说明与索引`）＋ `591570a2`（`release: 11.4.5 更新清单与官网`），tag `v11.4.5` 指向 `591570a2` 并已推 `upstream/main`；归档提交为 `docs: 11.4.5 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.5（zip / Setup / `update.json` 均已上传，附件大小 11,656,234 / 10,497,237 / 1,629 字节）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.5（2 个附件上传 `http=200`：`InkTeach-11.4.5-win-x64.zip`、`InkTeach-Setup-11.4.5.exe`；镜像 `update.json` 已更新为 11.4.5）
- 更新清单：`update.json`（1,629 字节，SHA256 `FD654F65E01DFD99F91658A52F43B5EDC23BD21E4E322A444B2145188A2ABA68`）version `11.4.5`，`stableVersion` `11.4.4`；官网 `docs\release.json`、`docs\index.html` 已由 `sync-site.ps1` 同步（主下载稳定版 11.4.4，`latest` 11.4.5）；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：已执行 `curl.exe -s --max-time 25 --proxy http://127.0.0.1:54896 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回 `status: finished`（CF / FY 均 `true`，`throttled: false`，id `8yvoBhc8reXINNWa`，timestamp `2026-12-31T10:57:56.601Z`）。
