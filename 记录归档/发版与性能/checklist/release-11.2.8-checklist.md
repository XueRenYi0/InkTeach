# InkTeach 11.2.8 发布检查单

版本：`11.2.8`  
日期：2026-12-28  
类型：日常小版本（定格改为钉住笔迹 + 桌面翻页键挪动笔迹层）

## 核心改动

- **定格改为「钉住笔迹」**：不再抓屏冻结画面，而是锁住画布视野、缩放与笔迹位置；鼠标 / 笔仍可在上层写画，键盘焦点让给底层文件，PPT / WPS 翻页与 Excel 打字原生生效；打开白板 / 文档 / 放映 / 展台 / 回放 / 穿透时自动解锁，当前工具保持不变。
- **桌面翻页键挪动笔迹层**：纯桌面批注下全局接管 `↑` `↓` `PageUp` `PageDown`（不依赖覆盖层抢焦点），上下挪动画布（有选中对象时改为微调位置），按住可连续挪动；进入定格、文本框编辑、白板、穿透、放映、文档、展台、回放或整页界面时自动注销，离开后恢复。
- **滚动与翻页转发底层窗口**：定格期间滚轮 / 方向键 / 翻页键原样转发给指针下方（滚轮）或 Z 序下方（键盘）的底层顶层窗口及其焦点子控件；不再因为点穿透、滚轮或翻页而意外退出定格。
- **与 11.2.7 PPT 拖动工具栏防失焦修复零冲突**：合并时 `Engine.Keyboard.cs` 同时保留「定格 / 纯放映态 `WS_EX_NOACTIVATE` 不抢前台」与「工具栏收手归还放映窗焦点」，`Ppt.cs` / `Engine.Update.cs` 同时保留 `RestorePptForegroundAfterUiInput`、`EnterPptMode` 焦点样式同步与定格自动解锁 / 转发逻辑。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，22s，0 new warnings）**：build/warnings、tree-map（fresh，558 行）、section-map、module-map、headers、structure（baseline holds：78 large files，22 wide fields） |
| 零窗口单测 `--unittest` | **PASS**：304 passed / 0 failed（3347 ms） |
| 专项 `--freezetest` | **PASS**：42 通过 / 0 失败（定格自动解锁 5 场景、锁画布与导航键、转发底层键、滚轮锁死与解锁恢复等） |
| 专项 `--keytest` | **PASS**：键位表、冲突检测、落盘读回、真机注册与批注内按键（含 `Ctrl+Q` 定格文案）正确 |
| L2 专项 `--ppttest` | **PASS**：241 项全通过（与 11.2.7 PPT 首次拖工具栏失焦修复零冲突） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：显式复跑记录平均 **1.25 ms**（最大 1.61 ms），总帧平均 1.60 ms（最大 1.90 ms），相对 11.2.7 基线 1.14 ms = **1.10 倍**；打包自动门禁 1.25 ms（最大 1.87 ms）/ **1.09 倍**（总帧平均 1.60 ms / 最大 2.27 ms，基线 1.14 ms，门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：打包自动门禁 PASS；显式复跑 **9.44 ms / 1.13 个刷新周期 / 0 项失败**（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.88 ms**，均值 1.45 ms，P99 **8.27 ms**，输入→收到消息 0.15 ms，Present→屏幕亮 9.26 ms，样本 **1365**（门槛 ≥ 100） |

> 说明：正式打包运行 `powershell -NoProfile -ExecutionPolicy Bypass -File publish.ps1`（未加 `-Label` / `-SkipChecks`，完整产出 AOT 正式包 + 门禁包并跑 perf / photon / latency 三项自动门禁均 PASS）；随后对 AOT 门禁包显式复跑 `perf-gate.ps1 -Baseline 1.14` 与 `--photongate` 均 PASS。专项自检按最高原则 1 仅跑命中的 4 项（`--unittest`、`--freezetest`、`--keytest`、`--ppttest`），未跑 47 项全量。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.8-win-x64.zip`（16.7 MB，17,490,206 字节，SHA256 `A09A3BB58E1010D482F4BA54E397030A4AF3F93FF73E32B628B3EEF5E8D72789`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.8.exe`（13.9 MB，14,530,826 字节，SHA256 `5D866E17915DE441513C6A3FD1EB012BEE6ACFAF0F74469145D13FB677120A34`）
- 绿色版根目录条目人工过目：顶层共 7 个条目——`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无新增散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.8-win-x64.zip` 与 `InkTeach-Setup-11.2.8.exe` 两件正式产物。

## 发布结果

- 源码提交：`3ea8253d`（11.2.8 功能与修复）＋ `30d57edf`（11.2.8 更新清单与官网），tag `v11.2.8` 指向 `30d57edf` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.8（3 个附件：`InkTeach-11.2.8-win-x64.zip`、`InkTeach-Setup-11.2.8.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.8（2 个附件上传 `http=200`：`InkTeach-11.2.8-win-x64.zip`、`InkTeach-Setup-11.2.8.exe`；镜像 `update.json` 已更新为 11.2.8）
- 更新清单：`update.json` version `11.2.8`，`stableVersion` `11.2.7`；官网 `docs\release.json`（稳定版 11.2.7 / 当前版 11.2.8）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步（扫 17 个文件无写死版本号）；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
- jsDelivr 缓存刷新：已执行 `curl.exe` 刷新 `update.json`，返回 `status: finished`（CF / FY 均刷新）。
