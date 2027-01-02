# InkTeach 11.4.9 发布检查单

版本：`11.4.9`  
日期：2027-01-02  
类型：功能与体验批次（三角函数默认周期/吸附与手写识别升级、文档概览缩略图侧栏与双屏副屏穿透、导出批注 PDF 目录/文件名优化、PPT 自动保存与恢复拆分 / 多场次归档 / 另存为带板书 PPT、自动更新修复）

## 核心改动

- **三角函数与手写识别**（提交 `cd97fc70`）：
  - [ElemFuncTrig.cs](../../../src/InkEngine/Shapes/ElemFuncTrig.cs) / [ElemFuncGeometry.cs](../../../src/InkEngine/Shapes/ElemFuncGeometry.cs) / [ElemFuncGeometry.Window.cs](../../../src/InkEngine/Shapes/ElemFuncGeometry.Window.cs) / [ElemFuncHandles.cs](../../../src/InkEngine/Shapes/ElemFuncHandles.cs) / [ShapeRecognize.cs](../../../src/InkEngine/Shapes/ShapeRecognize.cs) / [ShapePreview.cs](../../../src/InkEngine/Shapes/ShapePreview.cs) / [Engine.ShapeTools.cs](../../../src/InkEngine/Shapes/Engine.ShapeTools.cs)：正弦 / 余弦 / 正弦型新建默认 1 个周期 `[0, 2π]` 并防止横拉削顶；曲线轴端支持归零、`-x` 归零、π/2 轻吸附与 π 制读数；手写识别正余弦 / 波浪线适配新版四向模型，精准贴合原墨迹。
  - 单测 [UnitTests.TrigOptimization.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.TrigOptimization.cs) / [UnitTests.ShapeRecognize.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.ShapeRecognize.cs)。
- **文档概览侧栏、双屏副屏穿透与导出批注 PDF 优化**（提交 `20dd418b`）：
  - 新增 [DocOverview.cs](../../../src/InkEngine/Doc/DocOverview.cs) / [DocOverviewLayout.cs](../../../src/InkEngine/Doc/DocOverviewLayout.cs) / [DocOverviewRenderer.cs](../../../src/InkEngine/Doc/DocOverviewRenderer.cs) / [DocOverviewThumbnails.cs](../../../src/InkEngine/Doc/DocOverviewThumbnails.cs)：文档模式新增「文档概览」页面缩略图侧栏，支持滚轮 / 滚动条浏览与点击跳页；9 种语言新增 `doc-overview.json`。
  - 新增 [DocSecondaryScreen.cs](../../../src/InkEngine/Rendering/DocSecondaryScreen.cs) 与 [Overlay.cs](../../../src/InkEngine/Rendering/Overlay.cs) / [Engine.Host.cs](../../../src/InkEngine/Core/Engine.Host.cs) 等：双屏文档模式副屏自动透明并鼠标穿透，不再遮挡副屏内容；单测 [UnitTests.DocSecondaryScreen.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.DocSecondaryScreen.cs)。
  - [PdfExport.cs](../../../src/InkEngine/Export/PdfExport.cs) / [DocImport.cs](../../../src/InkEngine/Doc/DocImport.cs) / [Tooltip.cs](../../../src/InkEngine/Platform/Tooltip.cs)：导出批注 PDF 默认优先保存到原 PDF 所在目录，默认文件名改为「原名-InkTeach 批注.pdf」。
- **PPT 墨迹自动保存 / 恢复与带板书 PPT 导出**（提交 `f368fcd2` / `7739770e`）：
  - [Ppt.cs](../../../src/InkEngine/Ppt/Ppt.cs) / 新增 [PptSessionStore.cs](../../../src/InkEngine/Ppt/PptSessionStore.cs)：解耦「自动保存」与「自动恢复」，新增多场次历史墨迹归档与菜单调取；单测 [UnitTests.PptSession.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.PptSession.cs) / E2E [PptStorage.cs](../../../src/InkTeach/SelfTests/E2E/PptStorage.cs)。
  - 新增 [PptInkExport.cs](../../../src/InkEngine/Export/PptInkExport.cs) / [PptInkExportXml.cs](../../../src/InkEngine/Export/PptInkExportXml.cs) / [Export.cs](../../../src/InkEngine/Export/Export.cs)：新增「另存为带板书 PPT」，合并全历史场次写入原生矢量 InkML；单测 [UnitTests.PptInkExport.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.PptInkExport.cs)。
- **自动更新修复**（提交 `4a6009be`）：
  - [Update.cs](../../../src/InkEngine/Platform/Update.cs) / [Engine.Update.cs](../../../src/InkEngine/Platform/Engine.Update.cs)：修复加速站前缀拼接、多源探测提前截断与清单防缓存（查询串 + no-cache 请求头），并补全推库后刷新 CDN；单测 [UnitTests.Update.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.Update.cs)。
- **版本与更新说明**（提交 `0ea72ad9`）：
  - [InkTeach.csproj](../../../src/InkTeach/InkTeach.csproj) 升至 `11.4.9`。
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) `ReleaseNotesEntries` 顶部新增 `11.4.9`（`2027-01-02`）条目，涵盖三角函数新建与手写识别、文档概览侧栏、双屏副屏穿透、导出批注 PDF 目录与文件名、PPT 自动保存与另存为带板书 PPT、自动更新修复六项内容。
  - 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) / [docs/section-map.md](../../../docs/section-map.md) / [docs/state-map.md](../../../docs/state-map.md)。
- **发版工具修复**（提交 `2efe6438`）：
  - 恢复 [tools/release.ps1](../../../tools/release.ps1) 被 `4a6009be` 误删的 UTF-8 BOM（按仓库规范 `.ps1` 含中文须存 UTF-8 with BOM，否则 Windows PowerShell 5.1 按 ANSI 读取导致解析中文报错），未改动脚本逻辑；该提交随本版一起推送。

## 阶段 1 验证（发版前）

| 项目 | 结果 |
| --- | --- |
| `tools/gen-tree-map.ps1` / `gen-section-map.ps1` / `gen-state-map.ps1` | 发布前重跑：tree-map 567 files（626 行）、section-map 153 files（fresh）、state-map 73 rows |
| `tools/check-all.ps1`（发布前手工） | **PASS（6/6，0 new warnings，40s）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds：76 large files / 22 wide fields）全绿 |
| 发布说明 | 新建 `dist\release-notes-11.4.9.md`，含本次 6 项更新要点与说明 |
| 未跟踪规划文件保护 | `记录归档/计划-底层重构*.md` 共 5 个未跟踪文件全程未暂存、未提交、未删除、未修改 |

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1`（发布前手工） | **PASS（6/6，0 new warnings，40s）** |
| AOT 正式包 + 门禁包编译 | 正式包编译成功（GUI 子系统，剔除 SelfTests / DevTools）；补建门禁包（`IncludeSelfTests=true` + AOT 同套参数）exit=0，仅有既有 NU1903 / SharpGen IL2104 告警，check-all 0 new warnings |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：16 条 fps 行，书写稳态 119.9～120.1，记录平均 **1.13 ms**（最大 1.96 ms），总帧平均 1.42 ms（最大 2.30 ms），相对 11.4.8 基线 1.26 ms = **0.90 倍**（门禁 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：exit=0，`photongate: 10.48ms / 1.26 帧 / 0 项失败`（均值 10.48 ms，中位 10.60 ms，P99 11.05 ms；约 1.26 个刷新周期，门禁 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.84 ms**，均值 1.46 ms，P99 **8.41 ms**，输入→收到消息 0.12 ms，Present→屏幕亮 10.16 ms，样本 **1356**（门禁 ≥ 100），`--latbench` 耗时 26.0s |

> 说明：本次按施工单执行 `tools\release.ps1 -Notes dist\release-notes-11.4.9.md -SkipChecks`（未传 `-KeepDistTemp`），系统代理 `127.0.0.1:61680` 可用，`tools\oss-site.local.json` 未配置，OSS 部署按脚本跳过。`-SkipChecks` 在 `publish.ps1` 中同时跳过三项 AOT 门禁，且 `release.ps1` Step 7 会清理门禁包；因此正式产物发布完成后按相同 AOT 参数补建临时门禁包并补跑三项门禁，全部 PASS（详见 `perf-11.4.9-2027-01-02.md`），临时门禁包已删除。发版前另修复了 `tools/release.ps1` 被 `4a6009be` 误删的 UTF-8 BOM（`2efe6438`），否则 Windows PowerShell 5.1 无法解析脚本。脚本外层管线对 `git commit` 的 CRLF 提示产生一次警告，但脚本实际走完全部步骤，远端 `main` / tag / GitHub Release / GitCode 均已核验。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.9-win-x64.zip`（11.87 MB，12,448,177 字节，SHA256 `cac396a15f227a48748dfc52ad69ca88ae62c179f94303630d678261aec87157`）；zip 共 30 个条目，0 个反斜杠条目，0 个 `.pdb`，无 `SelfTests` / `DevTools` 残留。
- 安装包：`dist\InkTeach-Setup-11.4.9.exe`（10.52 MB，11,026,900 字节，SHA256 `cb817c302d2626788ab4c63945fee20ea4ca831f92b0d8afc80d22b7d82c594c`）。
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无散落协议文件，无 `SelfTests`、`DevTools`、`.pdb` 残留。`使用说明/` 内含 `LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`、`更新说明.txt`。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 8 项中间文件/目录；补跑门禁用的临时门禁包 `dist\InkTeach-gate-win-x64\` 随后也已删除，当前 `dist\` 仅保留 `InkTeach-11.4.9-win-x64.zip` 与 `InkTeach-Setup-11.4.9.exe` 两件正式产物。

## 发布结果

- 源码提交：`4a6009be`（fix(更新) 加速站前缀 / 多源截断 / 清单防缓存）＋ `f368fcd2`（feat(PPT) 自动保存与恢复拆分 / 多场次归档）＋ `7739770e`（feat(PPT导出) 另存为带板书 PPT）＋ `93070aea`（docs 自动索引地图）＋ `cd97fc70`（fix(三角函数) 默认单周期 / 防削顶 / 吸附 / 手写识别）＋ `20dd418b`（feat(文档) 双屏副屏穿透 / 文档概览 / 导出批注 PDF 优化）＋ `0ea72ad9`（`chore(release): 升版至 11.4.9 并补充更新说明与索引`）＋ `2efe6438`（`fix(工具): 恢复 release.ps1 的 UTF-8 BOM 修复 PowerShell 5.1 解析`）＋ `fd9c8a93`（`release: 11.4.9 更新清单与官网`）；tag `v11.4.9` 指向 `fd9c8a93` 并已推送 `upstream/main`；归档提交为 `docs: 11.4.9 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.9（zip / Setup / `update.json` 已上传，资产 digest 与本地一致：zip `cac396a1…`、Setup `cb817c30…`、update.json `24584e79…`；直链下载核验 HTTP 200）。
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.9（2 个附件上传 `http=200`：`InkTeach-11.4.9-win-x64.zip`、`InkTeach-Setup-11.4.9.exe`，直链下载核验 HTTP 200；镜像 `update.json` 已更新为 11.4.9）。
- 更新清单：`update.json`（1,550 字节，SHA256 `24584e797f928d4def7bab319ae2b5304cc8266fed94da1163716900aea2708f`）version `11.4.9`、zip sha256 `cac396a15f227a48748dfc52ad69ca88ae62c179f94303630d678261aec87157`、`stableVersion` `11.4.8`；官网 `docs\release.json`（主版本 `11.4.8`，`latest` `11.4.9`）、`docs\index.html`（稳定版 `11.4.8`）、`docs\sitemap.xml`（lastmod `2027-01-02`，同日无需变更）已由 `sync-site.ps1` 同步并已提交推至 `upstream/main`（`fd9c8a93`）；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：`release.ps1` Step 3 推库后已自动 purge；另执行 `curl.exe -s --max-time 30 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"` 返回完整 JSON：`{"id":"Ki5YmgQ4n6UbbEPM","status":"finished","timestamp":"2027-01-02T10:17:50.035Z","paths":{"/gh/XueRenYi0/InkTeach@main/update.json":{"throttled":false,"providers":{"CF":true,"FY":true}}}}`。
