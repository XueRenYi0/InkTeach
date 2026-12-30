# InkTeach 11.3.0 性能门禁记录（2026-12-30）

- 被测：AOT 门禁包（含自检代码；版本 `11.3.0+55d09855515d58a871651e1ee154ebbd2a65c8dc`）
- 发布产物：`dist\InkTeach-11.3.0-win-x64.zip`（17.0 MB，17,781,428 字节，SHA256 `fe502126ec10…`）＋ `dist\InkTeach-Setup-11.3.0.exe`（14.0 MB，14,727,103 字节，SHA256 `dd1fc4f4282e…`）
- 真实插件：门禁包 `plugins\`（pdfium + ai，来自本版全量包；perf-gate 读取到安装目录 `plugins\`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.11-2026-12-29.md` 记录 **1.20 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds）**（发布前手动跑 32s，发布脚本内复跑 25s）

> 说明：本次正式发版**未传 `-SkipChecks`**，`publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，全部 PASS。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.20
```

| 指标 | 实测值（30s） |
| --- | ---: |
| fps（书写出帧稳态） | 119.7–120.1（首条出帧 119.9） |
| 记录 平均 | **1.25 ms** |
| 记录 最大 | 2.58 ms |
| 总帧 平均 | 1.58 ms |
| 总帧 最大 | 3.05 ms |
| 相对基线 1.20 ms | **1.04 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0；该次终端输出明细行未被 PowerShell 捕获，发布脚本仍按退出码判定通过）
- 用同参数 AOT 门禁包显式复跑 `--photongate`：**PASS**（exit=0）
- `photongate: 12.73ms / 1.53 帧 / 0 项失败`（门槛 ≤ 3 个刷新周期；本机交换链刷新周期 8.33 ms）
- 均值 12.73 ms / 中位 11.61 ms / P90 16.06 ms / P95 18.44 ms / P99 19.55 ms / 最大 19.55 ms（抓到 31 次变色）

> 说明：显式复跑用的门禁包按 `publish.ps1` 同参数（`IncludeSelfTests=true`、AOT、`OptimizationPreference=Size` 等）重建，源码与发布门禁包一致（当前 main `70255932`，发布提交仅含 `update.json` 与 `docs`，未改代码）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.96 ms** |
| 合计均值 | 1.64 ms |
| P99 | **8.54 ms** |
| 输入→收到消息 | 0.16 ms |
| Present→屏幕亮 | 14.94 ms |
| 样本数 | **1384**（门槛 ≥ 100） |

- `--latbench` 中的 photon 段：抓到 39 次变色，Present→屏幕亮均值 14.94 ms（1.79 个刷新周期，刷新周期 8.33 ms），中位 13.97 ms。
- 相对 11.2.11（中位 0.98 ms / P99 8.71 ms）：中位 **0.98 倍**，P99 **0.98 倍**，均在门槛内（发布脚本调用 latency-gate 时未传 `-BaselineFile`，此处为按两份实测记录对比）。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
