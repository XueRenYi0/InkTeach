# InkTeach 11.4.10 发布检查单

版本：`11.4.10`
日期：2027-01-02
类型：功能与修复批次（PDF 无锁读取与变更热同步、页级指纹对齐与孤儿页保护、跨路径改名 / 复制识别与 WPS 稳定页键、文档多场次历史墨迹与导出带板书图片、文档概览与多语言修复）

## 核心改动

- **PDF 无锁读取与变更热同步**（随 `988fe80c` / `9f96293e` 合入）：
  - 64MB 以内 PDF 打开不再锁死原文件，外部修改保存后切回自动弹出顶部「同步更新」卡片，一键同步最新页面；同时防止导出 PDF 的干净底页被外部修改后误覆盖。
- **PDF 页级指纹对齐与孤儿页保护**（`9f96293e`）：
  - 基于去页眉页脚视觉指纹与保序 / 调序算法，PDF 插页、删页、调序或跨分辨率缩放时原板书自动精准对齐；被删旧页的板书收进「历史墨迹…」，可一键贴到当前页。
- **跨路径改名 / 复制识别与 WPS 稳定页键**（`9f96293e`）：
  - PDF / PPT 改名或移动目录自动关联原板书；复制副本默认空白，防止分班串板书并支持一键独立导入；WPS 放映缺失 SlideID 时自动读取 pptx 稳定页键，增删页不再串页。
- **文档多场次历史墨迹与导出带板书图片**（`988fe80c`）：
  - 文档模式接入多场次历史墨迹归档与手动调取；文档与 PPT 新增「导出 / 另存为带板书图片」；导出批注 PDF 支持合并全部历史场次。
- **文档概览与多语言修复**（`988fe80c`）：
  - 修复文档概览缩略图外观切换竞态，补齐 9 种语言翻译。
- **版本与更新说明**（提交 `f456fda4`）：
  - [InkTeach.csproj](../../../src/InkTeach/InkTeach.csproj) 升至 `11.4.10`。
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) `ReleaseNotesEntries` 顶部新增 `11.4.10`（`2027-01-02`）条目，涵盖上述五项内容。
  - 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) / [docs/section-map.md](../../../docs/section-map.md) / [docs/state-map.md](../../../docs/state-map.md)。

## 阶段 1 验证（发版前）

| 项目 | 结果 |
| --- | --- |
| `tools/gen-tree-map.ps1` / `gen-section-map.ps1` / `gen-state-map.ps1` | 发布前重跑：tree-map 577 files、section-map 156 files、state-map 73 rows |
| `tools/check-all.ps1`（发布前手工） | **PASS（6/6，0 new warnings，37s）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds：76 large files / 22 wide fields）全过 |
| 发布说明 | 新建 `dist\release-notes-11.4.10.md`，含本次 5 项更新要点 |
| 未跟踪规划文件保护 | `记录归档/计划-底层重构*.md` 共 5 个未跟踪文件全程未暂存、未提交、未删除、未修改 |

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| 发版前单测 / L2 / AOT 门禁 | 同份引擎代码 `9f96293e` 已跑完 453 项单测 + 7 套 L2 + AOT 三门禁全绿（数据见 `perf-11.4.10-2027-01-02.md`；升版提交仅改 `<Version>` 与更新文案） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：书写稳态 118.1～120.2 fps，记录平均 **1.00 ms**，总帧平均 1.40 ms，相对 11.4.9 基线 1.13 ms = **0.89 倍**（门禁 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：`photongate: 10.07ms / 1.21 帧 / 0 项失败`（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.73 ms**，均值 1.43 ms，P99 **8.15 ms**，样本 **1366**（门禁 ≥ 100） |

> 说明：本次按施工单执行 `tools\release.ps1 -Notes dist\release-notes-11.4.10.md -SkipChecks`（未传 `-KeepDistTemp`）。首次执行完成 AOT 发布与提交 `e0cfe769`（`release: 11.4.10 更新清单与官网`）后，`git push upstream main` 因网络抖动（`Recv failure: Connection was reset`）失败；为当前 shell 配置系统代理 `127.0.0.1:61680` 后以 `-ReuseDist` 重跑续上，完成 main / tag 推送、GitHub Release、GitCode 镜像、jsDelivr purge 与 `dist\` 清理，未跳过任何失败步骤。`tools\oss-site.local.json` 未配置，OSS 部署按脚本跳过。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.10-win-x64.zip`（11.96 MB，**12,542,757 字节**，SHA256 `5280de9dd29560da13cb34aaab52ffdf0b20b007a31619b0550d2f9a9b670364`）；zip 共 30 个条目，0 个反斜杠条目、0 个 `.pdb`，无 `SelfTests` / `DevTools` 残留。
- 安装包：`dist\InkTeach-Setup-11.4.10.exe`（10.57 MB，**11,084,702 字节**，SHA256 `f87cd02c8ad62c16f97da145ebe73a2f98a6ff031791fcb09d565cd6b48fdb89`）。
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无散落协议文件，无 `SelfTests`、`DevTools`、`.pdb` 残留。`使用说明/` 内含 `LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`、`更新说明.txt`；根目录仅 `InkTeach.exe` 一个文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动删除 8 项中间文件 / 目录；当前 `dist\` 仅保留 `InkTeach-11.4.10-win-x64.zip` 与 `InkTeach-Setup-11.4.10.exe` 两件正式产物。

## 发布结果

- 源码提交：`988fe80c`（feat: 合入文档多历史场次 / 导出带板书图片 / PDF 合并选项并修复审查隐患）＋ `fb501568`（docs: 刷新 tree-map / section-map / state-map 自动索引）＋ `9f96293e`（feat(文档/PPT): PDF无锁热同步、页级指纹对齐、跨路径血缘识别与WPS稳定页键）＋ `f456fda4`（`chore(release): 升版至 11.4.10 并补充更新说明与索引`）＋ `e0cfe769`（`release: 11.4.10 更新清单与官网`）；tag `v11.4.10` 指向 `e0cfe769b4e52aff956e676dc82c9922ec7572b3` 并已推送至 `upstream/main`；本检查单与性能记录随 `docs: 11.4.10 发布结果、性能与检查单` 提交归档并推送。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.10 （zip / Setup / `update.json` 三资产已上传，资产 digest 与本地一致：zip `5280de9d…`、Setup `f87cd02c…`、update.json `07173847…`；直链下载核验均 HTTP 200，zip 下载字节数 12,542,757 与本地一致；`gh release view v11.4.10` 正常列出三项资产）。
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.10 （2 个附件上传成功 `http=200`：`InkTeach-11.4.10-win-x64.zip`、`InkTeach-Setup-11.4.10.exe`，两条直链下载核验均 HTTP 200；镜像 `update.json` 已更新为 11.4.10）。
- 更新清单：`update.json`（**1,563 字节**，SHA256 `0717384709feb436b2959b6e63ce74fd36f7d2a73d226117732f4d9e538e7414`）version `11.4.10`、zip sha256 `5280de9dd29560da13cb34aaab52ffdf0b20b007a31619b0550d2f9a9b670364`、`stableVersion` `11.4.9`；官网 `docs\release.json`（`version` `11.4.9`，`latest` `11.4.10`）、`docs\index.html` 已由 `sync-site.ps1` 同步并随 `e0cfe769` 提交推至 `upstream/main`；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：`release.ps1` Step 3 推库后已自动 purge；另执行 `curl.exe -s --max-time 30 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"` 返回完整 JSON：`{"id":"3MrehjIee3IEvVTN","status":"finished","timestamp":"2027-01-02T14:22:01.149Z","paths":{"/gh/XueRenYi0/InkTeach@main/update.json":{"throttled":false,"providers":{"CF":true,"FY":true}}}}`。
