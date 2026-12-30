# InkTeach 11.4.1 发布检查单

版本：`11.4.1`  
日期：2026-12-31  
类型：修复与体验升级版本（基于 `v11.4.0` AI 教学重构基线合入：WPS/PowerPoint 跨宿主串页与卡翻页修复、批注栏外框透明度与防误拖、极简分贝双阈值与正计时、快捷键独立换色与批注态防抢占、更新说明页）

## 核心改动

- **修复 WPS 与 PowerPoint 切换放映串页、卡翻页与换页批注残留**：
  - [PptLaunch.cs](../../../src/InkEngine/Ppt/PptLaunch.cs) 新增 `PptShowHost` 宿主分类与带宿主过滤的 `FindShowWindow`（优先前台放映窗）；
  - [PptComSource.cs](../../../src/InkEngine/Ppt/PptComSource.cs) 新增原生 PowerPoint CLSID 绕开 WPS 劫持、跨宿主仲裁与冲突重绑，杜绝后台旧宿主（如 WPS）页码盖住前台 PowerPoint 放映进度。
- **批注栏外框透明度、自适应对比度光晕与防误拖**：
  - [WindowOpacityPresets.cs](../../../src/InkEngine/Platform/WindowOpacityPresets.cs) 扩至 `{ 1, 0.85, 0.70, 0.55, 0.40, 0.20, 0 }`；
  - [Overlay.Frame.cs](../../../src/InkEngine/Rendering/Overlay.Frame.cs) 根视觉透明度固定 `1f`，笔迹、湿墨、弹层永不淡化；
  - [FullUi.MorePanel.cs](../../../src/InkUi/Panels/FullUi.MorePanel.cs) 外框卡片/收边/凹槽/尾按钮/副栏接入 `BarFrameOpacity`（0% 无框跳过卡片与分隔线）；低透明度下启用 5 偏移轻量光晕（浅色白晕 `0.90` / 深色暗晕 `0.72`，禁用图标/文字保留 50% 柔和光晕，零 `GaussianBlur`，默认 100% 零开销）；
  - [Tokens.cs](../../../src/InkUi/Design/Tokens.cs) 与 [FullUi.Interaction.cs](../../../src/InkUi/Shell/FullUi.Interaction.cs) 新增 `BarDragThreshold = 8f`（鼠标）/ `BarDragThresholdTouch = 14f`（触控笔）防误拖；设置项更名为「批注栏外框透明度」。
- **极简分贝独立双阈值与自动正计时**：
  - 保留「极简分贝」（默认）与「自习修仙」双档切换（[NoiseMeterLayout.cs](../../../src/InkEngine/Classroom/NoiseMeterLayout.cs)、[NoisePopoverRender.cs](../../../src/InkEngine/Classroom/NoisePopoverRender.cs)），极简分贝新增黄区 / 红区独立 dB 调节与打开即开始的自习正计时（[NoiseMeterLogic.cs](../../../src/InkEngine/Classroom/NoiseMeterLogic.cs)、[NoiseMeterRender.cs](../../../src/InkEngine/Classroom/NoiseMeterRender.cs)、[NoiseMeterWallpaper.cs](../../../src/InkEngine/Classroom/NoiseMeterWallpaper.cs)）。
- **批注态快捷键防抢占与独立「切换颜色」键位**：
  - [KeyBindings.cs](../../../src/InkEngine/Platform/KeyBindings.cs)、[Engine.Keyboard.cs](../../../src/InkEngine/Platform/Engine.Keyboard.cs)、[Engine.Hotkey.cs](../../../src/InkEngine/Platform/Engine.Hotkey.cs) 新增 `KeyAction.CycleColor`（三态：默认跟随画笔键 / 独立绑定 / 显式清空禁用）；
  - [Engine.Host.cs](../../../src/InkEngine/Core/Engine.Host.cs) 等扩大 `BuildPptHotkeys` 与 `AnnotationTempHotkeysWantedNow`，批注模式下快捷键优先于底层软件、穿透时归还底层；设置页分组标题与「穿透开关（退出回画笔）」文案更新。
- **「使用说明」升级为单列卡片时间线「更新说明」页**：
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) 重构为简洁卡片时间线（收录 `11.4.1`、`11.4.0` 与 `11.3.0–11.3.3`，发现新版本顶部高亮摘要）；[Engine.Host.cs](../../../src/InkEngine/Core/Engine.Host.cs) 更新后首次启动给出 6s Toast 入口提示；
  - [publish.ps1](../../../publish.ps1) 新增 `-NotesFile`，用简洁 `使用说明\更新说明.txt` 替代旧版冗长 `使用说明.txt` 并写入 `update.json` / `update-mirror.json` 的 `notes` 摘要（保留 `使用说明\` 目录存放隐私与许可文件）。
- 完整保留 `v11.4.0` AI 教学引擎重构特性（纯 D2D 矢量公式、轻量无 `plugins\ai\` 包体 ~11.1 MB、拆分按钮、原生作图、自动裁图与变式题/分步讲题），同步更新 9 语翻译、单元/E2E 自检与文档索引。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，0 new warnings）**：发布前手动跑 43s，发布脚本内复跑 42s；build/warnings、tree-map（fresh，588 行）、section-map、module-map、headers、structure（baseline holds：76 large files，22 wide fields） |
| `--langaudit` | **9 语 × 838 keys，0 缺失、0 占位符错误** |
| `--unittest` | **344 passed / 0 failed / 8077 ms**（含 `11.4.0` 全部 6 组 AI 单测与本版全部 5 条新增单测） |
| 定向 E2E 回归 | `--settingsaudit` **87/87**、`--paneltest` **346/346**、`--ppttest` **249/249**、`--noisetest` **76/76**、`--updatetest` **61/61**、`--aitest` **全部通过** |
| 高清截图验收 | `verify-1134` 7 张 + `verify-1141` 3 张（0% 无框浅/深色、快捷键页、外观页、更多主页、更新说明页浅/深色），全部零裁切零重叠 |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：16 条 fps 行（119.7–120.1），记录平均 **1.23 ms**（最大 2.28 ms），总帧平均 1.58 ms（最大 2.81 ms），相对 11.4.0 基线 1.00 ms = **1.23 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0；同步 `latency-gate` 实测 `Present→屏幕亮` **9.57 ms**（≈ 1.15 帧，门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.92 ms**，均值 1.72 ms，P99 **8.52 ms**，输入→收到消息 0.15 ms，Present→屏幕亮 9.57 ms，样本 **1380**（门槛 ≥ 100） |

> 说明：本次正式发版未传 `-SkipChecks`，`release.ps1` → `publish.ps1` 自动构建干净正式包 + 带真实 `plugins\` 的 AOT 门禁包并自动跑完三项门禁，全部 PASS。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.1-win-x64.zip`（11.1 MB，11,637,416 字节，SHA256 `039510BD2E44DB061267AE7A0BBEADAC85AA91F7E4C9816FE5551602CF6C618E`；zip 内 30 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.4.1.exe`（10.0 MB，10,480,762 字节，SHA256 `59E4AAC6E8BEAB5929B09B7F47241364CA591895AA34F629F7E00417C1C52671`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；`使用说明/更新说明.txt` 存在且无 `使用说明/使用说明.txt`；无 `plugins/ai/`、`SelfTests`、`DevTools`、`.pdb` 残留。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 13 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.4.1-win-x64.zip` 与 `InkTeach-Setup-11.4.1.exe` 两件正式产物。

## 发布结果

- 源码提交：`16abe9aed5f3977edf44d03db6650df872f5de37`（合入 11.4.1 全部改动、9 语翻译、测试、文档索引与版本号）＋ `83e97aab24706a12dbbf2ea1690b0bc5ef47ff98`（11.4.1 更新清单与官网），tag `v11.4.1` 指向 `83e97aab24706a12dbbf2ea1690b0bc5ef47ff98` 并已推 `upstream/main`；归档提交为 `docs: 11.4.1 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.1（3 个附件：`InkTeach-11.4.1-win-x64.zip`、`InkTeach-Setup-11.4.1.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.1（2 个附件上传 `http=200`：`InkTeach-11.4.1-win-x64.zip`、`InkTeach-Setup-11.4.1.exe`；镜像 `update.json` 已更新为 11.4.1）
- 更新清单：`update.json` version `11.4.1`，`stableVersion` `11.4.0`，`notes` 长度 160 字；官网 `docs\release.json`（稳定版 11.4.0 / 当前版 11.4.1）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：已执行 `curl.exe -s --max-time 25 --proxy http://127.0.0.1:54896 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回 `status: finished`（CF / FY 均 `true`，id `ibi6ftHGnKbZUcgu`，timestamp `2026-12-30T16:45:36.879Z`）。
