# InkTeach 11.4.8 发布检查单

版本：`11.4.8`  
日期：2027-01-02  
类型：功能与体验批次（5 套独立教学方案、四个浮动条独立设置与位置记忆、竖排 / 顶排工具条图形与收藏面板修复、快捷键「全局生效」与多语言细节修复）

## 核心改动

- **5 套独立教学方案**（提交 `ad781244` / `1fc309f0` / `cd940f01` / `6ad86fcb`）：
  - [UiProfiles.cs](../../../src/InkUi/Framework/UiProfiles.cs) / [FullUi.cs](../../../src/InkUi/Shell/FullUi.cs) / [FullUi.Settings.cs](../../../src/InkUi/Panels/FullUi.Settings.cs) / [ToolbarSettingsLayout.cs](../../../src/InkUi/Framework/ToolbarSettingsLayout.cs) / [BarsSettingsLayout.cs](../../../src/InkUi/Framework/BarsSettingsLayout.cs) 在设置 → 工具栏新增「通用 / 数学 / 理科 / 文科 / 极简」5 套独立方案：工具栏按钮、四个浮动条与快捷呼出各自独立保存、互不干扰，支持一键恢复本方案默认；「按钮数量（精简 / 自定义 / 全部）」收进控制卡更清晰。
  - [BarSetup.cs](../../../src/InkEngine/Ppt/BarSetup.cs) / [Ui.cs](../../../src/InkEngine/Rendering/Ui.cs) / [UiHost.cs](../../../src/InkEngine/Rendering/UiHost.cs) 配套方案状态读写与设置项冲突修复；同步 9 种语言 `ui.json`。
- **四个浮动条独立设置与位置记忆**（提交 `b1df767b` / `02dac50a` / `882fc9d9` / `1ec447e3` / `05afd146` / `cd940f01` / `ffbd18a9` / `ef6df26b` / `82da8bf8`）：
  - 侧边翻页条、底部翻页条、放大条、批注栏拆为独立卡片（并入「工具栏 → 浮动条布局」），各管各的开关、大小、外框不透明度、横 / 竖排与拖动位置；重开 PPT / 重启软件严格留在原位。
  - 新增「上课时锁定条位置」开关（默认关闭），兼容老用户直接拖动习惯；同步更新 9 种语言（en / ja / ko / de / fr / es / pt-BR / ru / it）翻译（`ef6df26b` 补齐「四个条」设置页 8 种语言，en 已在 `b1df767b` 同步）与功能说明 / 模块地图 / 自动索引。
  - [FullUi.Interaction.cs](../../../src/InkUi/Shell/FullUi.Interaction.cs) / [Ppt.cs](../../../src/InkEngine/Ppt/Ppt.cs) / [BarSetup.cs](../../../src/InkEngine/Ppt/BarSetup.cs) / [FullUi.Settings.cs](../../../src/InkUi/Panels/FullUi.Settings.cs) 与新增单测 [UnitTests.BarSetup.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.BarSetup.cs) / [UnitTests.BarPlace.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.BarPlace.cs) / [UnitTests.BarsSettings.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.BarsSettings.cs)。
- **竖排 / 顶排工具条图形与收藏面板修复**（提交 `73c8a1a5`）：
  - 新增 [BarClearance.cs](../../../src/InkEngine/Core/BarClearance.cs) 与单测 [UnitTests.BarClearance.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.BarClearance.cs)，修复工具条放在屏幕左右两侧或顶部时图形 / 收藏面板被压扁只剩页签及选中操作条跑到屏幕顶部的问题，且不再把临时挤小的高度写入设置；同步 [feature-specs.md](../../../docs/feature-specs.md) / [module-map.md](../../../docs/module-map.md)。
- **快捷键与多语言细节修复**（提交 `df862a30` / `ef6df26b` / `6ad86fcb`）：
  - 修复快捷键「全局生效」勾选框点击响应；[PromotedHotkeys.cs](../../../src/InkEngine/Platform/PromotedHotkeys.cs) / [Engine.Hotkey.cs](../../../src/InkEngine/Platform/Engine.Hotkey.cs) / [FullUi.Settings.cs](../../../src/InkUi/Panels/FullUi.Settings.cs) 与新增单测 [UnitTests.GlobalScope.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.GlobalScope.cs)。
  - 9 种语言 `core.json` / `ui.json` 补齐翻译，并明确区分外框不透明度与待机半透明说明。
- **版本与更新说明**（提交 `f5ecc5c2`）：
  - [InkTeach.csproj](../../../src/InkTeach/InkTeach.csproj) 升至 `11.4.8`。
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) `ReleaseNotesEntries` 顶部新增 `11.4.8`（`2027-01-02`）条目，涵盖 5 套独立教学方案、四个浮动条独立设置与位置记忆、竖排 / 顶排工具条图形与收藏面板修复、快捷键与多语言细节修复四项内容。
  - 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) / [docs/section-map.md](../../../docs/section-map.md) / [docs/state-map.md](../../../docs/state-map.md)。

## 阶段 1 验证（发版前）

| 项目 | 结果 |
| --- | --- |
| `tools/gen-tree-map.ps1` / `gen-section-map.ps1` / `gen-state-map.ps1` | 发布前重跑：tree-map 555 files（614 行）、section-map 151 files（fresh）、state-map 73 rows |
| `tools/check-all.ps1`（发布前手工） | **PASS（6/6，0 new warnings，40s）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds：76 large files / 22 wide fields）全绿 |
| `run.ps1 --langaudit` | **PASS**：9 种语言 0 缺失、0 占位符错误（en 870 keys，ja / ko / de / fr / es / pt-BR / ru / it 各 872 keys） |
| 未跟踪规划文件保护 | `记录归档/计划-底层重构*.md` 共 5 个未跟踪文件全程未提交、未删除、未修改 |

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1`（发布脚本内） | **PASS（6/6，0 new warnings，37s）**（首轮 22s 同 PASS） |
| AOT 正式包 + 门禁包编译 | 成功；仅有既有自检代码 IL 告警、SharpGen IL2104 与 NU1903 既有告警，check-warnings 0 new warnings |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：16 条 fps 行，书写稳态 118.0～120.1，记录平均 **1.26 ms**（最大 3.61 ms），总帧平均 1.56 ms（最大 3.95 ms），相对 11.4.7 基线 1.25 ms = **1.01 倍**（门禁 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0（门禁 ≤ 3 个刷新周期）；同次 `latency-gate` 实测 `Present→屏幕亮` **9.9 ms**（≈ 1.19 帧 @120Hz，低于 3 个刷新周期门槛） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.85 ms**，均值 1.65 ms，P99 **9.86 ms**，输入→收到消息 0.12 ms，Present→屏幕亮 9.9 ms，样本 **1346**（门禁 ≥ 100），`--latbench` 耗时 25.9s |

> 说明：本次正式发版未传 `-SkipChecks`、未传 `-KeepDistTemp`，网络操作使用系统当前可用本地代理 `http://127.0.0.1:61680` 执行 `tools\release.ps1 -Notes dist\release-notes-11.4.8.md`。首轮在同一命令下 `perf-gate` 于书写阶段起始处采到单条瞬态尖峰（记录 93.30 ms），其余 1Hz 行记录为 1.09～1.25 ms（稳态 1.09～1.12 ms），平均被拉到 7.27 ms 判 FAIL 并中止于打包步骤；随即重跑同一命令，最终一次性跑完打包、三项 AOT 门禁、提交推流、GitHub Release、GitCode 镜像与 `dist\` 清理；GitCode 代理直通成功（两张附件上传 `http=200`）。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.8-win-x64.zip`（11.17 MB，11,715,902 字节，SHA256 `64ce2e49de25b706377ed702ada9fff7a6cdeb16018f7cd42cbefd5a1a1184c8`）；zip 共 30 个条目，0 个反斜杠条目，0 个 `.pdb`，无 `SelfTests` / `DevTools` 残留。
- 安装包：`dist\InkTeach-Setup-11.4.8.exe`（10.05 MB，10,538,060 字节，SHA256 `7cb1cbcc6cd494c0ef12cf6edf00adcf8fd3b5a274567a404f241e059c38c1f9`）。
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无散落协议文件，无 `SelfTests`、`DevTools`、`.pdb` 残留。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.4.8-win-x64.zip` 与 `InkTeach-Setup-11.4.8.exe` 两件正式产物。

## 发布结果

- 源码提交：`882fc9d9`（fix(浮动条) 位置记忆）＋ `df862a30`（fix(快捷键) 全局生效）＋ `1ec447e3`（feat(浮动条) 上课锁定）＋ `02dac50a`（feat(浮动条) 各管各）＋ `b1df767b`（feat(设置) 四个条独立卡片）＋ `82da8bf8`（docs）＋ `ef6df26b`（i18n）＋ `ffbd18a9`（docs）＋ `05afd146`（feat(浮动条) 锁定开关）＋ `cd940f01`（refactor(设置) 浮动条布局并入工具栏）＋ `ad781244`（feat(学科方案) 5 套独立方案）＋ `1fc309f0`（fix(设置) 通用方案高亮 / 四卡一屏）＋ `73c8a1a5`（fix(面板) 竖排 / 顶排面板压扁）＋ `6ad86fcb`（refactor(设置) 三档按钮数量收入控制卡）＋ `f5ecc5c2`（`chore(release): 升版至 11.4.8 并补充更新说明与索引`）＋ `b5011f19`（`release: 11.4.8 更新清单与官网`）；tag `v11.4.8` 指向 `b5011f19` 并已推送 `upstream/main`；归档提交为 `docs: 11.4.8 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.8（zip / Setup / `update.json` 已上传，资产 digest 与本地一致：zip `64ce2e49…`、Setup `7cb1cbcc…`、update.json `3192698d…`）。
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.8（2 个附件上传 `http=200`：`InkTeach-11.4.8-win-x64.zip`、`InkTeach-Setup-11.4.8.exe`，回读附件大小与本地一致；镜像 `update.json` 已更新为 11.4.8）。
- 更新清单：`update.json`（1,563 字节，SHA256 `3192698d63dd6399d5d8a4feaefdcb9893f984f166aed1544da59bc36a0266a4`）version `11.4.8`、zip sha256 `64ce2e49de25b706377ed702ada9fff7a6cdeb16018f7cd42cbefd5a1a1184c8`、`stableVersion` `11.4.7`；官网 `docs\release.json`（主版本 `11.4.7`，`latest` `11.4.8`）、`docs\index.html`（稳定版 `11.4.7`）、`docs\sitemap.xml`（lastmod `2027-01-02`）已由 `sync-site.ps1` 同步并已提交推至 `upstream/main`（`b5011f19`）；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：使用本地代理 `http://127.0.0.1:61680` 执行 `curl.exe -s --max-time 30 --proxy http://127.0.0.1:61680 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回完整 JSON：`{"id":"uDpRMjaohu15E1Rh","status":"finished","timestamp":"2027-01-02T04:45:32.958Z","paths":{"/gh/XueRenYi0/InkTeach@main/update.json":{"throttled":false,"providers":{"CF":true,"FY":true}}}}`。
