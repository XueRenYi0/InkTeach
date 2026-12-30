# InkTeach 11.3.1 性能门禁记录（2026-12-30）

- 被测：AOT 门禁包（含自检代码；版本 `11.3.1+b4ec1b0b246b2b1a6f75006346e97c499f8400d0`）
- 发布产物：`dist\InkTeach-11.3.1-win-x64.zip`（17.0 MB，17,797,027 字节，SHA256 `F122501BF3FBB567807D96BE065CCEA852C6934069C7302F16F50DBF98FE9591`）＋ `dist\InkTeach-Setup-11.3.1.exe`（14.0 MB，14,735,252 字节，SHA256 `802D6AF9FB21F79C8906DF248141D33CE589F1F1F2E332C70F420DA73C68CC0A`）
- 真实插件：门禁包 `plugins\`（pdfium + ai，来自本版全量包；perf-gate 读取到安装目录 `plugins\`，pdfium.dll 确认存在）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.3.0-2026-12-30.md` 记录 **1.25 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds）**（发布前手动跑 21s，发布脚本内复跑 23s）

> 说明：本次正式发版**未传 `-SkipChecks`**，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，全部 PASS。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.25
```

| 指标 | 实测值（30s） |
| --- | ---: |
| fps（书写出帧稳态） | 119.9–120.4（首条书写出帧 119.9） |
| 记录 平均 | **1.21 ms** |
| 记录 最大 | 2.73 ms |
| 总帧 平均 | 1.54 ms |
| 总帧 最大 | 3.09 ms |
| 相对基线 1.25 ms | **0.97 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0；该次终端输出明细行未被 PowerShell 捕获，发布脚本仍按退出码判定通过）
- 用同参数 AOT 门禁包（`IncludeSelfTests=true`、AOT、`OptimizationPreference=Size` 等，重建于 `%TEMP%\inkteach-gate-11.3.1`，源码与门禁包一致：当前 main `3d7b7079` 仅比 `b4ec1b0b` 多更新清单与站点文件，未改代码）显式复跑 `--photongate`：**PASS**（exit=0）
- `photongate: 10.44ms / 1.25 帧 / 0 项失败`（门槛 ≤ 3 个刷新周期；本机交换链刷新周期 8.33 ms）
- 均值 10.44 ms / 中位 10.18 ms / P90 11.25 ms / P95 11.26 ms / P99 22.39 ms / 最大 22.39 ms / 标准差 2.34 ms（抓到 31 次变色）

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.9 ms** |
| 合计均值 | 1.76 ms |
| P99 | **9.47 ms** |
| 输入→收到消息 | 0.15 ms |
| Present→屏幕亮 | 10.24 ms |
| 样本数 | **1391**（门槛 ≥ 100） |

- `--latbench` 用时 26.0s 完成，报告写到 `reports\latency-gate\latency-2026-12-30.md`（已忽略目录）。
- 相对 11.3.0（中位 0.96 ms / P99 8.54 ms）：中位 **0.94 倍**，P99 **1.11 倍**，均在门槛内（发布脚本调用 latency-gate 时未传 `-BaselineFile`，此处为按两份实测记录对比）。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
