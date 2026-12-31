# InkTeach 11.4.3 发布检查单

版本：`11.4.3`  
日期：2026-12-31  
类型：小版本缺陷修复（面积擦全图形/折线保护修复、交互矢量图防误熔、矩形选中条统一、坐标系与扇形轮廓修复）

## 核心改动

- **面积擦全图形与折线保护补齐**：
  - [Model.Stroke.Tangent.cs](../../../src/InkEngine/Core/Model.Stroke.Tangent.cs) 在保留 `IsShapeKind` 参数化图形语义不变的前提下，新增 `IsAnyShapeKind(StrokeKind)`（含 `Rectangle` 与全部 42 种 `IsShapeKind`）与 `IsAreaEraserProtected`（涵盖全部 43 种图形与精确折线 `Kind == Freehand && ExactPolyline`）；
  - [Model.InkDocument.cs](../../../src/InkEngine/Core/Model.InkDocument.cs) `EraseRectAt` 改用 `s.IsAreaEraserProtected` 作为默认面积擦保护判据，修复矩形与折线默认被误擦、而椭圆等其余图形受保护的不一致问题；按住 `Alt` 仍可临时熔墨/切片并一步撤销；
  - `EraseRectAt` 同步无条件跳过 `StrokeKind.Figure`（与 `Image` / `TextBox` 同口径），修复面积擦扫到 AI 交互矢量图边框将其熔成 4 条空白矩形线的问题。
- **矩形选中条统一**：
  - [Engine.SelectionBar.cs](../../../src/InkEngine/Core/Engine.SelectionBar.cs) `BarSurfaceNow` 改用 `Stroke.IsAnyShapeKind`，使单选/多选矩形与其他图形一致使用 5 格图形选中条。
- **图形轮廓细节修复**：
  - [Model.Stroke.Tangent.cs](../../../src/InkEngine/Core/Model.Stroke.Tangent.cs) `ShapeOutlineCore` 在 `StrokeKind.Coordinate` 的 x/y 轴之间补上 `OutlineBreak`（消除第一象限虚假斜线），在 `StrokeKind.Sector` 补传 `exact` 给 `SectorOutlinePoints(exact)`（大扇形按 Alt 熔墨走自适应高精度圆弧采样）。
- **版本与更新说明**：
  - [InkTeach.csproj](../../../src/InkTeach/InkTeach.csproj) 升至 `11.4.3`；
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) `ReleaseNotesEntries` 顶部新增 `11.4.3`（`2026-12-31`）条目；
  - 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) 与 [docs/section-map.md](../../../docs/section-map.md)。
- **L1 单测与 E2E 检查**：
  - 新增 [UnitTests.AreaEraserAudit.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.AreaEraserAudit.cs) 并在 [UnitTests.Core.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.Core.cs) / [UnitTestRunner.cs](../../../src/InkTeach/SelfTests/Unit/UnitTestRunner.cs) 注册 2 条全量回归单测，遍历全部 48 种 `StrokeKind` 验证默认保护、Alt 熔墨、Undo 还原、精确折线、卡片对象跳过、坐标系抬笔与大扇形精确采样；
  - [ShapeAudit.cs](../../../src/InkTeach/SelfTests/E2E/ShapeAudit.cs) `EraserProtectSelfTest` 补齐矩形、椭圆、交互矢量图与精确折线检查。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/gen-tree-map.ps1` / `gen-section-map.ps1` | 已重新生成：tree-map 590 行（531 files）、section-map fresh |
| `tools/check-all.ps1` | **PASS（6/6，0 new warnings）**：发布前与发布脚本内（22s）全部 OK；build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds：76 large files，22 wide fields）全绿 |
| Debug 编译 | **0 警告 / 0 错误** |
| `--unittest` | **357 passed / 0 failed / 9289 ms**（含本版全部 2 项 `AreaEraser` 全量 48 种类审计单测） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：16 条 fps 行（119.8–120.2），记录平均 **1.21 ms**（最大 1.52 ms），总帧平均 1.55 ms（最大 1.87 ms），相对 11.4.2 基线 1.21 ms = **1.00 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0；同步 `latency-gate` 实测 `Present→屏幕亮` **9.66 ms**（≈ 1.16 帧，门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.97 ms**，均值 1.48 ms，P99 **8.41 ms**，输入→收到消息 0.14 ms，Present→屏幕亮 9.66 ms，样本 **1369**（门槛 ≥ 100），`--latbench` 耗时 26.1s |

> 说明：本次正式发版未传 `-SkipChecks`，在系统代理（`http://127.0.0.1:54896`）下由 `tools/release.ps1` 一次性跑完打包、三项 AOT 门禁、提交推流、GitHub Release、GitCode 镜像与 `dist\` 清理，全程 3m51s 零中断通过。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.3-win-x64.zip`（11.1 MB，11,641,943 字节，SHA256 `FE2734EAFAFE34C44E77D772305E8A645018EC190C78A7F0B639096A93F174CD`；zip 内 30 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.4.3.exe`（10.0 MB，10,487,326 字节，SHA256 `BD0EAF818C85CFC4F93AAB5730D44DAEAC8F91ACC3DED57E2FD42445965E35E0`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无散落协议文件，无 `SelfTests`、`DevTools`、`.pdb` 残留。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.4.3-win-x64.zip` 与 `InkTeach-Setup-11.4.3.exe` 两件正式产物。

## 发布结果

- 源码提交：`6dc28670a24e838d54176ffbfbebdcf6f2767d03`（fix(11.4.3)）＋ `e509b41d`（release: 11.4.3 更新清单与官网），tag `v11.4.3` 指向 `e509b41d` 并已推 `upstream/main`；归档提交为 `docs: 11.4.3 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.3（zip / Setup / `update.json` 均已上传）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.3（2 个附件上传 `http=200`：`InkTeach-11.4.3-win-x64.zip`、`InkTeach-Setup-11.4.3.exe`；镜像 `update.json` 已更新为 11.4.3）
- 更新清单：`update.json`（1,604 字节，SHA256 `9B0E6B47D94FC72B9FFC5C58AF183B08EFEF037B6EBC2BAC6C4783F77F98523E`）version `11.4.3`，`stableVersion` `11.4.2`；官网 `docs\release.json`、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：已执行 `curl.exe -s --max-time 25 --proxy http://127.0.0.1:54896 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回 `status: finished`（CF / FY 均 `true`，`throttled: false`，id `PgoBJdMo2v9l4AkM`，timestamp `2026-12-31T03:46:49.187Z`）。
