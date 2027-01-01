# InkTeach 11.4.7 发布检查单

版本：`11.4.7`  
日期：2027-01-01  
类型：形状识别修复（手绘多边形识别容差放宽、扇形圆弧鼓度校验防略弯三角形误判）

## 核心改动

- **手绘多边形识别优化**（提交 `ee212918`）：
  - [ShapeRecognize.cs](../../../src/InkEngine/Shapes/ShapeRecognize.cs) 放宽折线类收口缺口（`LooseCloseGapRatio` 0.35 → 0.38）、边直度（`EdgeStraightRatio` 0.06 → 0.10）与角点转向下限（`CornerTurnMinDeg` 28 → 24）；新增多边形专用拟合容差 `PolygonFitTol` 用于三角形、矩形、平行四边形、菱形、梯形，减少略歪手绘不成型的问题（手画矩形识别率提升至 100%）。
  - 扇形半径边单独保持原严格边直度（`SectorRadiusStraightRatio` 0.06），不随多边形放宽。
  - 同步重新生成 [docs/tree-map.md](../../../docs/tree-map.md) / [docs/section-map.md](../../../docs/section-map.md)。
- **防止略弯三角形误判成扇形**（提交 `ee212918`）：
  - 扇形弧径向圆度 `SectorArcRadialTol` 由 0.12 收严至 0.06；新增同张角圆弧鼓度校验 `SectorArcBowedLikeCircle`（鼓度 ≥ 70% 真圆弧鼓度 `CircularArcBowRatio`），边画略弯的三角形不再被误识别成扇形。
  - 修复 `InkNearOutline` 提前跳出导致最大偏离失真的问题。
- **版本与更新说明**（提交 `cca68e15`）：
  - [InkTeach.csproj](../../../src/InkTeach/InkTeach.csproj) 升至 `11.4.7`。
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) `ReleaseNotesEntries` 顶部新增 `11.4.7`（`2027-01-01`）条目，涵盖手绘多边形识别优化与防止略弯三角形误判成扇形两项内容。
  - 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) 与 [docs/section-map.md](../../../docs/section-map.md)。

## 阶段 1 验证（发版前）

| 项目 | 结果 |
| --- | --- |
| 形状识别补丁提交 | `ee212918 fix(图形识别): 放宽手绘多边形识别容差并收紧扇形圆弧鼓度防误判`（仅 `ShapeRecognize.cs` / `tree-map.md` / `section-map.md`） |
| `tools/gen-tree-map.ps1` / `gen-section-map.ps1` | 发布前重跑：tree-map 544 files / 603 行、section-map 149 files，fresh |
| `tools/check-all.ps1`（发布前手工） | **PASS（6/6，0 new warnings，40s）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds：76 large files / 22 wide fields）全绿 |
| 未跟踪规划文件保护 | `记录归档/计划-底层重构*.md` 共 5 个未跟踪文件全程未提交、未删除、未修改 |

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1`（发布脚本内） | **PASS（6/6，0 new warnings，24s）** |
| AOT 正式包 + 门禁包编译 | 成功；`ShapeRecognize.cs` 改动无 AOT 裁剪/封送报错；仅有既有自检代码与 SharpGen 的既有 IL 告警，check-warnings 0 new warnings |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：16 条 fps 行，书写稳态 90.0～90.1，记录平均 **1.25 ms**（最大 2.97 ms），总帧平均 1.55 ms（最大 3.32 ms），相对 11.4.6 基线 1.29 ms = **0.97 倍**（门禁 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0（门禁 ≤ 3 个刷新周期）；同次 `latency-gate` 实测 `Present→屏幕亮` **14.3 ms**（低于 3 个刷新周期门槛） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.79 ms**，均值 1.5 ms，P99 **11.09 ms**，输入→收到消息 0.16 ms，Present→屏幕亮 14.3 ms，样本 **1328**（门禁 ≥ 100），`--latbench` 耗时 26.9s |

> 说明：本次正式发版未传 `-SkipChecks`、未传 `-KeepDistTemp`。首轮按任务指定代理 `http://127.0.0.1:54896` 执行 `tools/release.ps1 -Notes dist\release-notes-11.4.7.md` 时，构建与三项门禁已通过，但 Step 3 推送 GitHub 失败（该端口未监听）；改用系统当前可用本地代理 `http://127.0.0.1:61680` 重跑同一命令，一次性跑完打包、三项 AOT 门禁、提交推流、GitHub Release、GitCode 镜像与 `dist\` 清理；GitCode 代理直通成功（两张附件上传 `http=200`）。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.7-win-x64.zip`（11.13 MB，11,668,140 字节，SHA256 `9ffe3d235e2616f3bbecd42db8a40af9c7bdcaccd7a3c8a5247a86c0070643a0`）；zip 共 30 个条目，0 个反斜杠条目，0 个 `.pdb`，无 `SelfTests` / `DevTools` 残留。
- 安装包：`dist\InkTeach-Setup-11.4.7.exe`（10.01 MB，10,500,752 字节，SHA256 `bac98f6b969d7bddfc84fd959bb44054335a69d8d2161a1c29fb3f0ee502ccdc`）。
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无散落协议文件，无 `SelfTests`、`DevTools`、`.pdb` 残留。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.4.7-win-x64.zip` 与 `InkTeach-Setup-11.4.7.exe` 两件正式产物。

## 发布结果

- 源码提交：`ee212918`（fix(图形识别)）＋ `cca68e15`（`chore(release): 升版至 11.4.7 并补充更新说明与索引`）＋ `9b40da38`（`release: 11.4.7 更新清单与官网`，官网 release.json / index.html / update.json）＋ `e2f3f380`（`release: 11.4.7 更新清单与官网`，重跑后最终 zip SHA 回填 update.json）；tag `v11.4.7` 指向 `e2f3f380` 并已推送 `upstream/main`；归档提交为 `docs: 11.4.7 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.7（zip / Setup / `update.json` 已上传）。
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.7（2 个附件上传 `http=200`：`InkTeach-11.4.7-win-x64.zip`、`InkTeach-Setup-11.4.7.exe`；镜像 `update.json` 已更新为 11.4.7）。
- 更新清单：`update.json`（1,527 字节，文件 SHA256 `7251ae537a84655bd3e356a8005b97cdef321b6fb9c983568640e47f9eb541e9`）version `11.4.7`、zip sha256 `9ffe3d235e2616f3bbecd42db8a40af9c7bdcaccd7a3c8a5247a86c0070643a0`、`stableVersion` `11.4.6`；官网 `docs\release.json`（主版本 `11.4.6`，`latest` `11.4.7`）、`docs\index.html`（稳定版 11.4.6）、`docs\sitemap.xml`（lastmod `2027-01-01`，无版本号字段）已由 `sync-site.ps1` 同步并已提交推至 `upstream/main`（`e2f3f380`）；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：任务指定的 `127.0.0.1:54896` 不可用，改用当前本地代理 `http://127.0.0.1:61680` 执行 `curl.exe -s --max-time 25 --proxy http://127.0.0.1:61680 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回 `status: finished`（CF / FY 均 `true`，`throttled: false`，id `TxbfljINm0c371ch`，timestamp `2027-01-01T12:29:03.000Z`）。
