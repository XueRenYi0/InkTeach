# InkTeach 11.2.5 发布检查单

版本：`11.2.5`  
日期：2026-12-28  
类型：日常小版本（快捷键可视化自定义与全局呼出 + 截屏贴白板下拉记忆与同页自动避让）

## 核心改动

- **新增「设置 → 快捷键」可视化自定义与双层冲突检测**：老用户批注内默认快捷键（`Ctrl+P` 画笔、`Ctrl+E` 橡皮等）保持不变；全局热键新增默认 `Ctrl+Alt+Shift+P`（呼出画笔）、`Ctrl+Alt+Shift+E`（呼出橡皮）及可按需录入的全局白板 / 截图槽位，穿透态下随时一键唤醒；支持点击录入、清空禁用、单项与全部恢复默认，实时检测内部撞键及外部软件占用（冲突拒绝并保留原键，绝不静默失效）。
- **截屏「贴到白板 ▾」支持贴到当前白板页与自动避让**：保持 4 颗按钮紧凑布局，点 `▾` 可切换并记忆「贴到新白板页（默认）」或「贴到当前白板页」，老用户习惯零变化；贴到当前页时自动避让已有板书与图片并默认选中，方便多张截图拼在同一页白板里直接拖挪缩放。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，30s，0 new warnings）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds） |
| 零窗口单测 `--unittest` | **PASS**：301 passed / 0 failed（2800 ms） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：显式复跑记录平均 **1.48 ms**（最大 2.50 ms），总帧平均 2.02 ms（最大 3.20 ms），相对 11.2.4 基线 1.22 ms = **1.22 倍**；打包自动门禁 1.42 ms / **1.16 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **1.12 ms**，均值 2.12 ms，P99 **9.95 ms**，输入→收到消息 0.17 ms，Present→屏幕亮 10.97 ms，样本 **1353**（门槛 ≥ 100） |

> 说明：打包演练运行 `tools\release.ps1 -Notes dist\release-notes-11.2.5.md -DryRun`（未加 `-SkipChecks`，完整产出 AOT 正式包 + 门禁包并跑 perf / photon / latency 三项自动门禁）。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.5-win-x64.zip`（16.7 MB，17,474,727 字节，SHA256 `0617D78D8512E6BD369C292DBCE5C5FBED6957DC8A6A242B8FC5AF0DF8BC2F16`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.5.exe`（13.9 MB，14,522,973 字节，SHA256 `FC107A1BD9552A643345215917C9FFFAD608619AF0FDEED9E4D3566A2F43DE06`）
- 绿色版根目录条目人工过目：顶层共 7 个条目——`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无新增散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.5-win-x64.zip` 与 `InkTeach-Setup-11.2.5.exe` 两件正式产物。

## 发布结果

- 源码提交：`a9f63de4`（11.2.5 功能）＋ `91560c47`（11.2.5 更新清单与官网），tag `v11.2.5` 指向 `91560c47` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.5（3 个附件：`InkTeach-11.2.5-win-x64.zip`、`InkTeach-Setup-11.2.5.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.5（2 个附件上传 `http=200`：`InkTeach-11.2.5-win-x64.zip`、`InkTeach-Setup-11.2.5.exe`；镜像 `update.json` 已更新为 11.2.5）
- 更新清单：`update.json` version `11.2.5`，`stableVersion` `11.2.4`；官网 `docs\release.json`（稳定版 11.2.4 / 当前版 11.2.5）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步（扫 17 个文件无写死版本号）。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
