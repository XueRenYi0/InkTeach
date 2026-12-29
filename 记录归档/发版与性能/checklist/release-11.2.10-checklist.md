# InkTeach 11.2.10 发布检查单

版本：`11.2.10`  
日期：2026-12-29  
类型：日常小版本（手势与滚轮全项自定义 + 设置页 8 分类卡片分页重排）

## 核心改动

- **新增「手势与滚轮」独立设置页**：支持按场景自定义鼠标滚轮（PPT 放映默认直接翻页，白板 / 桌面批注可自由切换或关闭）及全部触控手势（单指长按、双指捏合缩放、双指上下 / 左右滑、双指呼出盘、三指手势、四指手势、手掌大面积擦）；三指 / 四指可自由重映射为橡皮擦、点选 / 框选、呼出快捷盘或关闭；所有配置随 Profile 保存并支持一键恢复默认。
- **设置页全面重排**：重排为稳定 8 分类，采用现代圆角分组卡片 + 左侧单分类分页显示；工具栏行为归位，「AI 识别 API」常驻「外观与常规 → 系统与扩展」（未装插件时可直达组件页）；支持浅色 / 深色主题与多档缩放。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，33s，0 new warnings）**：build/warnings、tree-map（fresh，561 行）、section-map、module-map、headers、structure（baseline holds：78 large files，22 wide fields） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：显式复跑记录平均 **1.17 ms**（最大 1.46 ms），总帧平均 1.51 ms（最大 1.86 ms），相对 11.2.9 基线 1.20 ms = **0.97 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：显式复跑 **10.75 ms / 1.29 个刷新周期 / 0 项失败**（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.93 ms**，均值 1.59 ms，P99 **9.22 ms**，输入→收到消息 0.16 ms，Present→屏幕亮 11.11 ms，样本 **1357**（门槛 ≥ 100） |

> 说明：按最高原则 1 与本次发布要求，未跑 47 项全量自检，也未额外跑专项自检（功能由用户真机体验验收；新增 E2E 用例已随代码提交）。本次按单据使用 `-SkipChecks`，`publish.ps1` 不会自动构建门禁包，已按 `publish.ps1` 同参数补齐构建 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe` 并带真实 `plugins\` 显式跑 perf / photon / latency 三项门禁均 PASS。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.10-win-x64.zip`（16.7 MB，17,504,478 字节，SHA256 `E256F5CB629AC4725DFC0A819053FB5B8B6FE4FC5C6241C50DB00561B3631404`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.10.exe`（13.9 MB，14,542,520 字节，SHA256 `53A97E0A2F75803AB2F12B26527F437DF73F9C37739051D74649A7C32BBF3C0C`）
- 绿色版根目录条目人工过目：顶层共 4 个条目——`InkTeach.exe`、`assets\`、`plugins\`、`使用说明\`；协议/说明文件 `LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`、`使用说明.txt` 均在 `使用说明\` 内；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.10-win-x64.zip` 与 `InkTeach-Setup-11.2.10.exe` 两件正式产物。

## 发布结果

- 源码提交：`d641422d`（11.2.10 功能、本地化、测试、索引与版本号）＋ `700b763d`（11.2.10 更新清单与官网），tag `v11.2.10` 指向 `700b763d` 并已推 `upstream/main`。
- 推 GitHub 时首次直连超时，按上版方式使用本机代理 `127.0.0.1:54896` 完成 `git push upstream main`、tag 推送与 GitHub Release 发布。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.10（3 个附件：`InkTeach-11.2.10-win-x64.zip`、`InkTeach-Setup-11.2.10.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.10（2 个附件上传 `http=200`：`InkTeach-11.2.10-win-x64.zip`、`InkTeach-Setup-11.2.10.exe`；镜像 `update.json` 已更新为 11.2.10）
- 更新清单：`update.json` version `11.2.10`，`stableVersion` `11.2.9`；官网 `docs\release.json`（稳定版 11.2.9 / 当前版 11.2.10）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
- jsDelivr 缓存刷新：已执行 `curl.exe` 刷新 `update.json`，返回 `status: finished`（CF / FY 均刷新）。
