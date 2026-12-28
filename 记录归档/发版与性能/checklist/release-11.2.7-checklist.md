# InkTeach 11.2.7 发布检查单

版本：`11.2.7`  
日期：2026-12-28  
类型：日常小版本（PPT 放映首次拖动工具栏后翻页笔失焦修复）

## 核心改动

- **修复 PPT 放映中首次拖动工具栏后翻页笔（PageDown / PageUp / 方向键）失焦无法翻页的问题**：进入纯放映态时保持覆盖窗 `WS_EX_NOACTIVATE` 不抢前台；工具栏操作收手与捕获取消时安全将焦点归还给放映窗口（切到其他应用时不抢前台）；同时修正放映前台守护的进程 ID 判断逻辑。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，25s，0 new warnings）**：build/warnings（0 new warnings）、tree-map（fresh，558 行）、section-map、module-map、headers、structure（baseline holds：78 large files，22 wide fields） |
| 零窗口单测 `--unittest` | **PASS**：304 passed / 0 failed（4556 ms） |
| L2 专项 `--ppttest` | **PASS**：241 项全通过（隔离 / 页内滚动 / 清除全部墨迹 / 退出写盘 / 再进读回 / 按钮走 PPT / 聚焦放大 / 换演示文稿等） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：显式复跑记录平均 **1.14 ms**（最大 1.69 ms），总帧平均 1.47 ms（最大 2.13 ms），相对 11.2.6 基线 1.25 ms = **0.91 倍**；打包自动门禁 1.16 ms / **0.93 倍**（基线 1.25 ms，门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：均值 **10.15 ms** / **1.22 个刷新周期** / 0 丢失（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **1.01 ms**，均值 1.72 ms，P99 **9.24 ms**，输入→收到消息 0.16 ms，Present→屏幕亮 12.48 ms，样本 **1366**（门槛 ≥ 100） |

> 说明：打包演练运行 `tools\release.ps1 -Notes dist\release-notes-11.2.7.md -DryRun`（未加 `-SkipChecks`，完整产出 AOT 正式包 + 门禁包并跑 perf / photon / latency 三项自动门禁）；随后对 AOT 门禁包显式复跑 `perf-gate.ps1 -Baseline 1.25` 亦 PASS。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.7-win-x64.zip`（16.7 MB，17,486,125 字节，SHA256 `8DCE61C9672C980FCD56986E4D5230E77AA1C4563CAA4F729D0027C97D6DA777`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.7.exe`（13.9 MB，14,528,609 字节，SHA256 `F64E6EFA9167DF858A73FDE1305F68374AF8DA07D00F260D3CF96ED07CD4216B`）
- 绿色版根目录条目人工过目：顶层共 7 个条目——`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无新增散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 7 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.7-win-x64.zip` 与 `InkTeach-Setup-11.2.7.exe` 两件正式产物。

## 发布结果

- 源码提交：`093ef4cf`（11.2.7 功能与修复）＋ `32eb79f3`（11.2.7 更新清单与官网），tag `v11.2.7` 指向 `32eb79f3` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.7（3 个附件：`InkTeach-11.2.7-win-x64.zip`、`InkTeach-Setup-11.2.7.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.7（2 个附件上传 `http=200`：`InkTeach-11.2.7-win-x64.zip`、`InkTeach-Setup-11.2.7.exe`；镜像 `update.json` 已更新为 11.2.7）
- 更新清单：`update.json` version `11.2.7`，`stableVersion` `11.2.6`；官网 `docs\release.json`（稳定版 11.2.6 / 当前版 11.2.7）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步（扫 17 个文件无写死版本号）；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
- jsDelivr 缓存刷新：已执行 `curl.exe` 刷新 `update.json`，返回 `status: finished`（CF / FY 均刷新）。
