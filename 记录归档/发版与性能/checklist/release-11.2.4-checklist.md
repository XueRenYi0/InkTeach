# InkTeach 11.2.4 发布检查单

版本：`11.2.4`  
日期：2026-12-27  
类型：日常小版本（任务栏闪现回归修复 + 白板 / PDF 窗口置顶策略收口）

## 核心改动

- **修复任务栏闪现**：桌面批注与 PPT 放映下点击箭头（进出穿透）时，不再出现系统任务栏闪现。
- **收口「白板 / PDF 窗口置顶」策略**：开启置顶时窗口全程稳居置顶层，不再触发 Shell 全屏重排，也不再反复显隐输入小窗，切换白板 / PDF / 桌面 / 穿透时任务栏零闪烁；未开启置顶时继续保留标准全屏应用窗，正常礼让会议 / 录屏等置顶小窗。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，19s，0 new warnings）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds） |
| 零窗口单测 `--unittest` | **PASS**：298 passed / 0 failed（3016 ms） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：显式复跑记录平均 **1.22 ms**（最大 1.62 ms），总帧平均 1.57 ms（最大 2.00 ms），相对 11.2.3 基线 1.22 ms = **1.00 倍**；打包自动门禁 1.19 ms / 0.97 倍（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.95 ms**，均值 1.56 ms，P99 **8.42 ms**，输入→收到消息 0.15 ms，Present→屏幕亮 9.63 ms，样本 **1341**（门槛 ≥ 100） |

> 说明：打包演练运行 `tools\release.ps1 -Notes dist\release-notes-11.2.4.md -DryRun`（未加 `-SkipChecks`，完整产出 AOT 正式包 + 门禁包并跑 perf / photon / latency 三项自动门禁）。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.4-win-x64.zip`（16.6 MB，17,456,837 字节，SHA256 `2204EE623FBEC2E5B498038DE1B72A15D83DD27306EE514E589ADFCBE15EEF22`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.4.exe`（13.8 MB，14,504,636 字节，SHA256 `7E050FCEE32A3E60FA0B3CB470BC1A0DC315347536772DBE8EE800D4C9AD550C`）
- 绿色版根目录条目人工过目：顶层共 7 个条目——`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无新增散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.4-win-x64.zip` 与 `InkTeach-Setup-11.2.4.exe` 两件正式产物。

## 发布结果

- 源码提交：`c230cc7d`（11.2.4 修复）＋ `008b4ef7`（11.2.4 更新清单与官网），tag `v11.2.4` 指向 `008b4ef7` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.4（3 个附件：`InkTeach-11.2.4-win-x64.zip`、`InkTeach-Setup-11.2.4.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.4（2 个附件上传 `http=200`：`InkTeach-11.2.4-win-x64.zip`、`InkTeach-Setup-11.2.4.exe`；镜像 `update.json` 已更新为 11.2.4）
- 更新清单：`update.json` version `11.2.4`，`stableVersion` `11.2.3`；官网 `docs\release.json`（稳定版 11.2.3 / 当前版 11.2.4）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步（扫 17 个文件无写死版本号）。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
