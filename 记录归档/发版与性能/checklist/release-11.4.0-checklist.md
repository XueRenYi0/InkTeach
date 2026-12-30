# InkTeach 11.4.0 发布检查单

版本：`11.4.0`  
日期：2026-12-30  
类型：AI 教学体系全面重构里程碑版本（独立 AI 底座 + ClassIn 拆分按钮 + AI 作图直出 v11.3 原生图形 + 纯 D2D 矢量公式引擎减重 13.4 MB + 自动裁图/变式题/分步讲题）

## 核心改动

- **阶段 1：独立 AI 模块底座与 ClassIn 风格拆分按钮**
  - 新增 [AiHttpClient.cs](../../../src/InkEngine/Ai/AiHttpClient.cs) 与 [AiRegistry.cs](../../../src/InkEngine/Ai/AiRegistry.cs)，统一 OpenAI / DashScope 请求链路与 `enable_thinking: false` 禁思考提速；DashScope 默认 OCR 升级至 `qwen3.5-ocr`。
  - 选中条 AI 按钮升级为**左主区 + 右 `▾` 拆分按钮**，按选区类型（手写 / 图片 / 文本与题卡）分别记忆上次选择并实时切换主图标，状态持久化于 `settings.json` 且不进入 `SnapshotState()`。
  - 清理历史未接入主流程的死代码（`FullUi.Ai.cs` / `FullUi.AiMenu.cs` / `HandwritingReplace.cs` / `HandwritingBlocks.cs` 等）。
- **阶段 2：AI 识别作图全面接入 v11.3 原生数学引擎**
  - 新增 [AiPlotMapper.cs](../../../src/InkEngine/Ai/AiPlotMapper.cs)，彻底移除失效旧 `PlotRenderer` 空桩；识别结果直出原生可交互 `CustomFunc`（支持单参 `a` 自动滑块、多曲线共轴、分段函数）、圆锥曲线（椭圆/双曲线/抛物线）、`Solid2` 3D 立体几何与 `PlaneGeom2` 平面几何，全部支持一步撤销。
- **阶段 3：纯 Direct2D 矢量公式引擎上线，减重 13.4 MB**
  - 新增 [D2dMathEngine.cs](../../../src/InkEngine/Text/D2dMathEngine.cs) + [D2dMathRenderer.cs](../../../src/InkEngine/Text/D2dMathRenderer.cs)，纯 Direct2D / DirectWrite 矢量直绘中学数学公式（零 SkiaSharp、零 CSharpMath、零 NamedPipe 跨进程 IPC）。
  - 删除 `src/Plugins/InkPlugin.Ai/`，`PluginHost` 将 `"ai"` 标记为宿主内置原生，`publish.ps1` 与 `tools/publish-plugin.ps1` 停止打包 `plugins\ai\`；普通文本输入框不受影响。
- **阶段 4：高频教学 AI 新能力**
  - 新增 [AiTeachingClient.cs](../../../src/InkEngine/Ai/AiTeachingClient.cs)：识题卡自动纯内存 BGRA 裁切原图配图（`[FIG: x0,y0,x1,y1]`）、**✨ 生成变式题**、**💡 分步讲题**，全部接入 `AiRegistry` 与 5 套拆分按钮矢量图标。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，0 new warnings）**：发布前手动跑 25s，发布脚本内复跑 67s；build/warnings、tree-map（fresh，588 行）、section-map、module-map、headers、structure（baseline holds：76 large files，22 wide fields） |
| 全量单元测试 `--unittest` | **339 passed / 0 failed**（含新增 6 组 AI 专项单测：`AiHttpClient` / `AiRegistry` / `AiSplitButton` / `AiPlotMapper` / `D2dMathEngine` / `AiTeachingClient`） |
| AI 题卡与文本框端到端 `--aitest` | **全部通过**（折叠展开、存档读回、撤销重做、普通文本框字面显示与 8 手柄缩放） |
| 运行期截图人工视觉验收 | **通过**：ClassIn 拆分按钮切换与图标变化、AI 作图直出含参函数/3D 立体几何/平面几何、纯 D2D 矢量公式题卡展开态与普通文本框均高清核验 |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：18 条 fps 行（119.5–120.1），记录平均 **1.00 ms**（最大 1.55 ms），总帧平均 1.40 ms（最大 1.99 ms），相对 11.3.3 基线 1.30 ms = **0.77 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0 |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.93 ms**，均值 1.63 ms，P99 **9.27 ms**，输入→收到消息 0.17 ms，样本 **1382**（门槛 ≥ 100） |

## 本地产物

- 绿色版：`dist\InkTeach-11.4.0-win-x64.zip`（**11.1 MB**，11,613,824 字节，SHA256 `5563BE8D503146D67695CB1E0FE831A7B99152B6867878DF4B681CB4F2E1733B`）
- 安装包：`dist\InkTeach-Setup-11.4.0.exe`（**10.0 MB**，10,471,163 字节，SHA256 `884C3CB348EDA7F4843EBD3DC62A287D4D9E9AB8DECD68CE4162EC7BA55C76D3`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无 `SelfTests` / `DevTools` / `.pdb` / `plugins\ai\` 残留。
- `dist\` 清理确认：已按 `AGENTS.md §9.1` 清理所有中间目录与历史版本，仅保留 `InkTeach-11.4.0-win-x64.zip` 与 `InkTeach-Setup-11.4.0.exe` 两件正式产物。

## 发布结果

- 源码提交：`bc333da245bababa457801c909937c8ceab65370`（合入 4 阶段 AI 重构与 11.4.0 升版）＋ `188bb4d312d2d9bfda51e42a36068588071e2836`（11.4.0 更新清单与官网），tag `v11.4.0` 指向 `188bb4d312d2d9bfda51e42a36068588071e2836` 并已推 `upstream/main`；归档提交为 `docs: 11.4.0 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.0（3 个附件：`InkTeach-11.4.0-win-x64.zip`、`InkTeach-Setup-11.4.0.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.0（2 个附件上传 `http=200`：`InkTeach-11.4.0-win-x64.zip`、`InkTeach-Setup-11.4.0.exe`；镜像 `update.json` 已更新为 11.4.0）
- 更新清单：`update.json` version `11.4.0`，`stableVersion` `11.3.3`；官网 `docs\release.json`（稳定版 11.3.3 / 当前版 11.4.0）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：已执行 `curl.exe -s --max-time 25 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回 `status: finished`（CF / FY 均 `true`，id `7YHBnnyGp0L5xbGM`，timestamp `2026-12-30T14:55:12.981Z`）。
