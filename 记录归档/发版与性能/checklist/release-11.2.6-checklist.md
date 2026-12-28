# InkTeach 11.2.6 发布检查单

版本：`11.2.6`  
日期：2026-12-28  
类型：日常小版本（穿透态快捷键录入修复 + 画笔线条粗细与不透明度滑条精调）

## 核心改动

- **修复「设置 → 快捷键」在穿透态或非前台时无法录入按键的问题**：录入态临时挂载低级键盘钩子，离开录入态或关闭面板立即卸载，不抢窗口焦点、不引发任务栏闪烁，穿透态也能稳定录入任意组合键。
- **画笔属性卡新增「线条粗细 + 不透明度」内嵌展开精调区**：保留原有 5 档圆点粗细预设，右侧新增 `▾ / ▴` 展开按钮（默认收起，记住展开偏好），展开后提供线条粗细（`1–40 px`）与不透明度（`10%–100%`）滑条及数值胶囊（支持拖动与滚轮微调），并与 4 支笔槽独立联动保存、老配置无损兼容。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，43s，0 new warnings）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds） |
| 零窗口单测 `--unittest` | **PASS**：304 passed / 0 failed（3162 ms） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：显式复跑记录平均 **1.25 ms**（最大 1.84 ms），总帧平均 1.65 ms（最大 2.31 ms），相对 11.2.5 基线 1.42 ms = **0.88 倍**；打包自动门禁 1.20 ms / **0.85 倍**（自动读取 1.48 ms 判定 0.81 倍，门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **1 ms**，均值 1.92 ms，P99 **9.47 ms**，输入→收到消息 0.17 ms，Present→屏幕亮 17.38 ms，样本 **1350**（门槛 ≥ 100） |

> 说明：打包演练运行 `tools\release.ps1 -Notes dist\release-notes-11.2.6.md -DryRun`（未加 `-SkipChecks`，完整产出 AOT 正式包 + 门禁包并跑 perf / photon / latency 三项自动门禁）；随后对 AOT 门禁包显式复跑 `perf-gate.ps1 -Baseline 1.42` 亦 PASS。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.6-win-x64.zip`（16.7 MB，17,485,651 字节，SHA256 `415C905179A3AD73630B30415F24E1882309DDEC8DD242F5810994AE4536AF09`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.6.exe`（13.9 MB，14,528,875 字节，SHA256 `AAA7F9A3B9725B39F28D4E52740E85CC38DEFDE6095321F5572305A7C5CD0BB8`）
- 绿色版根目录条目人工过目：顶层共 7 个条目——`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无新增散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.6-win-x64.zip` 与 `InkTeach-Setup-11.2.6.exe` 两件正式产物。

## 发布结果

- 源码提交：`31d09595`（11.2.6 功能与修复）＋ `206f3be8`（11.2.6 更新清单与官网），tag `v11.2.6` 指向 `206f3be8` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.6（3 个附件：`InkTeach-11.2.6-win-x64.zip`、`InkTeach-Setup-11.2.6.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.6（2 个附件上传 `http=200`：`InkTeach-11.2.6-win-x64.zip`、`InkTeach-Setup-11.2.6.exe`；镜像 `update.json` 已更新为 11.2.6）
- 更新清单：`update.json` version `11.2.6`，`stableVersion` `11.2.5`；官网 `docs\release.json`（稳定版 11.2.5 / 当前版 11.2.6）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步（扫 17 个文件无写死版本号）；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
- jsDelivr 缓存刷新：已执行 `curl.exe` 刷新 `update.json`，返回 `status: finished`（CF / FY 均刷新）。
