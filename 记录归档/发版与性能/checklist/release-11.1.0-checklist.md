# InkTeach 11.1.0 发布检查单

版本：`11.1.0`  
日期：2026-12-25  
类型：重大功能版本（圆锥曲线统一体验 + 初高中 11 大函数图像体系）

## 核心改动

- **圆锥曲线统一体验**：焦点椭圆 / 双曲线 / 抛物线换用图标化上下文面板；焦点实心圆点、局部坐标系与网格、焦点 / 渐近线斜率 / 通径端点等可拖控制点；定义演示与拖动动点描弧。
- **初高中 11 大函数图像体系**：新增反比例、指数、对数、幂函数、一次、二次、对勾函数 7 个初等函数；波浪线升级为一般正弦型 `y = A sin(ωx + φ) + B`；正弦、余弦、正切与新函数共用统一面板、坐标系、控制点与演示交互。
- **统一课堂交互**：坐标轴配角化（中性深灰细线）、四向独立拉轴视野窗口、全曲线组四角等比缩放、辅助点默认按需显示、附近落笔自动吸附同坐标系原点叠画。
- **教学演示与对比**：全部函数描点作图 / 五点作图；指数 / 对数经典四线对比、幂函数人教版五线对比、正弦型原图虚线残影；通用定义域区间最值与值域投影。

## 分支整合说明

- 11.1.0 功能提交（`42e5277`）与回归修复（`8270ad5`）基于 `86f4e50` 开发；正式发版时 `upstream/main` 已发布 11.0.7（`ba3222d` 已运行实例右键打开 PDF 修复、`b6b8411` 更新清单与官网、`f0bfec4` 检查单），两者分叉。
- 已将 `upstream/main` 合并进 `main`（合并提交 `0f0e830`），保留 11.0.7 的 `PrepareAnnotateAfterOpen()` 成功收尾修复。冲突解决：`src\InkTeach\InkTeach.csproj` 取 `11.1.0`；`docs\tree-map.md` / `docs\section-map.md` 用生成脚本重新生成。
- 合并后重新执行 `publish.ps1`（含 `check-all`、AOT 正式包 / 门禁包、三项门禁），发布包与源码提交一致。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1`（合并后最终 build） | **PASS（6/6，23s）** |
| L3 全量功能套件（`Run-FuncSuite.ps1`，47 项） | 首轮 38 PASS / 7 FAIL / 2 SKIP；其中 4 项回归由 `8270ad5` 修复后专项复跑全绿（`seltest` 78/0、`pixelerasetest` 39/0、`shapepaneltest` 55/0、`snaptest` PASS），余 3 项为既有环境基线失败（`rotatetest`、`ghosttest`、`ghosttest-scroll`，见 `记录归档\基线-既有回归失败-2026-12-17.md`），2 项按设计 SKIP（`trailtest`、`qrtest`）→ 等效 **42 PASS / 3 既有基线 FAIL / 2 SKIP** |
| 开发版 `--unittest` | **223 通过 / 0 失败**（2011 ms） |
| 开发版 `--shapepaneltest` | **55 通过 / 0 失败** |
| 开发版 `--shapeaudittest` | **196 通过 / 0 失败** |
| 开发版 `--conicpaneltest` | **208 通过 / 0 失败** |
| 开发版 `--elemfunctest` | **236 通过 / 0 失败** |
| 开发版 `--snaptest` | **PASS** |
| 开发版 `--selftest` | **PASS**（overlay pixels verified on screen，13210 matching pixels） |
| 开发版 `--seltest` | **78 通过 / 0 失败** |
| 开发版 `--pixelerasetest` | **39 通过 / 0 失败** |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：记录平均 **1.09 ms**（最大 1.22 ms），总帧平均 1.39 ms（最大 1.54 ms），fps 119.9–120.1，相对 11.0.6 基线 1.05 ms = **1.04 倍** |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：均值 **11.38 ms**、中位 11.41 ms、P99 12.04 ms、**1.37 个刷新周期**（31 次变色、0 项失败） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.86 ms**，均值 1.75 ms，P99 **8.63 ms**，输入→收到消息 0.14 ms，Present→屏幕亮 10.98 ms，样本 **1359**（门槛 ≥ 100） |

## 本地产物

- 绿色版：`dist\InkTeach-11.1.0-win-x64.zip`（16.4 MB，17,197,503 字节，SHA256 `102B334FA59268C4FA71A1BA465418FE622FCFE006CD6267DBA78044E7F99915`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.1.0.exe`（13.7 MB，14,323,659 字节，SHA256 `C2CC637C32FDB6688B0C6F7F16D978987A921817F3D7C218BE7E2C072F7C8271`）
- AOT 门禁包：`dist\InkTeach-gate-win-x64\InkTeach.exe`（19.0 MB，版本 `11.1.0+0f0e8303af2f857a249043669409a5ab358f0d08`）
- 绿色版根目录条目人工过目：`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；与 11.0.6 一致，无新增散落文件（协议类文件仍在根目录，`publish.ps1` 现状未改，未阻塞本次发版）。

## 发布结果

- 源码提交：`42e5277`（11.1.0 功能）＋ `8270ad5`（修复选择操作条面板与拖动预览空引用回归）＋ `0f0e830`（合并 `upstream/main` 11.0.7）＋ `6f21f74`（11.1.0 更新清单与官网），tag `v11.1.0` 已推 `upstream/main`（指向 `6f21f74`）。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.1.0（7 个附件：版本 zip / Setup、固定名 zip / Setup、full 别名 zip / Setup、update.json）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.1.0（6 个附件上传 `http=200`，`update.json` 已更新为 11.1.0）
- 更新清单：`update.json` version `11.1.0`，`stableVersion` `11.0.7`（稳定包指针沿用 11.0.7，sha256 `1235ca87c07f…`），当前版 SHA256 `102b334fa592…`。
- 官网：`docs\release.json` latest `11.1.0`（2026-12-25）/ 稳定 `11.0.7`（2026-12-22），`docs\index.html` JSON-LD / 首屏兜底与 `docs\sitemap.xml` 已同步；OSS 因缺少 `tools\oss-site.local.json` 跳过。
