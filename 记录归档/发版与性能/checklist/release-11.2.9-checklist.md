# InkTeach 11.2.9 发布检查单

版本：`11.2.9`  
日期：2026-12-28  
类型：日常小版本（红外触摸屏贴边隐藏乱跳 + 翻页条触屏首点变灰修复）

## 核心改动

- **修复红外触摸屏「贴边隐藏」唤出时工具栏乱跳**：隐藏露头态下按住把手只负责唤出，不再触发内部按钮或记录拖动起点；拖动判定与位移改用屏幕坐标，避免展开动画位移被误判成手指移动；真正拖起时冻结贴边隐藏动画。
- **增强触屏模式底部翻页条兼容性与点击响应**：补齐 `WM_LBUTTONDOWN` / `WM_LBUTTONUP` 兜底与 150 ms 指针去重，避免红外一体机首点只变灰不翻页或重复翻页；处理 `WM_POINTERLEAVE` 并在触摸抬起 / 指针离开时立即清除悬停高亮；多指触屏时只响应当前捕获手指的抬起。
- **绿色版根目录合规**：`publish.ps1` 将协议/声明类文件（`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`）收进 `使用说明\`，绿色版根目录只保留 `InkTeach.exe` 与 `assets\`、`plugins\`、`使用说明\` 三个必要目录（符合 `AGENTS.md` §9）。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，28s，0 new warnings）**：build/warnings、tree-map（fresh，558 行）、section-map、module-map、headers、structure（baseline holds：78 large files，22 wide fields） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：显式复跑记录平均 **1.20 ms**（最大 1.61 ms），总帧平均 1.54 ms（最大 1.99 ms），相对 11.2.8 基线 1.25 ms = **0.96 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：显式复跑 **10.01 ms / 1.20 个刷新周期 / 0 项失败**（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.95 ms**，均值 1.81 ms，P99 **8.57 ms**，输入→收到消息 0.14 ms，Present→屏幕亮 10.53 ms，样本 **1327**（门槛 ≥ 100） |

> 说明：按最高原则 1 与本次发布要求，未跑 47 项全量自检，也未额外跑专项自检（功能由用户真机体验验收；新增 E2E 用例已随代码提交）。本次按单据使用 `-SkipChecks`，`publish.ps1` 不会自动构建门禁包，已按 `publish.ps1` 同参数补齐构建 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe` 并带真实 `plugins\` 显式跑 perf / photon / latency 三项门禁均 PASS。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.9-win-x64.zip`（16.7 MB，17,491,409 字节，SHA256 `2468D25408683C7F2B0742340217A5704A84E200606147CCAC71C5143294B479`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.9.exe`（13.9 MB，14,529,110 字节，SHA256 `5C6791CB7BCD5FB231E923109248D9DA617F90AB341A4BAED84F0CE4ABE586DE`）
- 绿色版根目录条目人工过目：顶层共 4 个条目——`InkTeach.exe`、`assets\`、`plugins\`、`使用说明\`；协议/说明文件 `LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`、`使用说明.txt` 均在 `使用说明\` 内；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.9-win-x64.zip` 与 `InkTeach-Setup-11.2.9.exe` 两件正式产物。

## 发布结果

- 源码提交：`9a2cee84`（11.2.9 功能与修复）＋ `2a019994`（11.2.9 更新清单与官网），tag `v11.2.9` 指向 `2a019994` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.9（3 个附件：`InkTeach-11.2.9-win-x64.zip`、`InkTeach-Setup-11.2.9.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.9（2 个附件上传 `http=200`：`InkTeach-11.2.9-win-x64.zip`、`InkTeach-Setup-11.2.9.exe`；镜像 `update.json` 已更新为 11.2.9）
- 更新清单：`update.json` version `11.2.9`，`stableVersion` `11.2.8`；官网 `docs\release.json`（稳定版 11.2.8 / 当前版 11.2.9）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
- jsDelivr 缓存刷新：已执行 `curl.exe` 刷新 `update.json`，返回 `status: finished`（CF / FY 均刷新）。
