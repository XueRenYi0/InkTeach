# InkTeach 11.2.3 发布检查单

版本：`11.2.3`  
日期：2026-12-27  
类型：日常小版本（桌面批注箭头三选一穿透 + 工具栏三区拖动修复 + PPT 页码自愈 + 双指手势优化）

## 核心改动

- **桌面批注「点击箭头」升级为三选一**：支持「隐藏墨迹」「清除墨迹」「保留墨迹穿透」，可以保留批注直接点击底层应用；老配置自动兼容。
- **修复自定义工具栏拖动排序与跨区拖放**：拖动虚影实时跟手，彻底解决拖动被误识别成单击跳区的问题。
- **修复 PPT 批注页码异常与翻页失灵**：切换课件自动清缓存，COM 异常时自愈重连，避免页码停留在上一份课件进度。
- **双指手势防误触与防飞屏**：修复单指支点捏合误判为纵滑，保持 1:1 跟手；桌面批注禁用误触左右翻页，并新增整屏墨迹双指缩放与 100% 磁吸吸附。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，18s，0 new warnings）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds） |
| 零窗口单测 `--unittest` | **PASS**：298 passed / 0 failed（2822 ms） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：显式复跑记录平均 **1.22 ms**（最大 1.62 ms），总帧平均 1.55 ms（最大 2.02 ms），相对 11.2.2 基线 1.20 ms = **1.01 倍**；打包自动门禁 1.17 ms / 0.97 倍（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**（`exit=0`，门槛 ≤ 3 个周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.98 ms**，均值 1.63 ms，P99 **8.52 ms**，输入→收到消息 0.14 ms，Present→屏幕亮 16.07 ms，样本 **1359**（门槛 ≥ 100） |

> 说明：打包演练运行 `tools\release.ps1 -Notes dist\release-notes-11.2.3.md -DryRun`（未加 `-SkipChecks`：当前脚本会把 `-SkipChecks` 透传给 `publish.ps1`，从而跳过门禁包构建与 perf/photon/latency 三项自动门禁；前置 `check-all` 已单独 PASS）。门禁包与正式包均按 11.2.3 重建。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.3-win-x64.zip`（16.6 MB，17,456,735 字节，SHA256 `AA9852B7507FB9AC2DC590BA8C0EB31148AC30A6BF2E90FCA145471A5E8B8933`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.3.exe`（13.8 MB，14,504,583 字节，SHA256 `F66D3CE0245EEDABBB693C9091DA89E83BE1AC7FE33EB8D6B3DAF2DFE5B9F05D`）
- 绿色版根目录条目人工过目：顶层共 7 个条目——`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无新增散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.3-win-x64.zip` 与 `InkTeach-Setup-11.2.3.exe` 两件正式产物。

## 发布结果

- 源码提交：`60270e38`（11.2.3 功能）＋ `1b529c83`（11.2.3 更新清单与官网），tag `v11.2.3` 指向 `1b529c83` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.3（3 个附件：`InkTeach-11.2.3-win-x64.zip`、`InkTeach-Setup-11.2.3.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.3（2 个附件上传 `http=200`：`InkTeach-11.2.3-win-x64.zip`、`InkTeach-Setup-11.2.3.exe`；镜像 `update.json` 已更新为 11.2.3）
- 更新清单：`update.json` version `11.2.3`，`stableVersion` `11.2.2`；官网 `docs\release.json`（稳定版 11.2.2 / 当前版 11.2.3）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步（扫 17 个文件无写死版本号）。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
