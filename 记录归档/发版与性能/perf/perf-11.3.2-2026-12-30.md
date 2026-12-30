# InkTeach 11.3.2 性能门禁记录（2026-12-30）

- 被测：AOT 门禁包（含自检代码；版本 `11.3.2+d4c4ee521df7e92b35934d0582ffd4eccda362e5`）
- 发布产物：`dist\InkTeach-11.3.2-win-x64.zip`（17.0 MB，17,807,431 字节，SHA256 `0873D7ABAEAF9BCA8102435E243876DEF943C5D72F1CD396690839826A93A7DB`）＋ `dist\InkTeach-Setup-11.3.2.exe`（14.1 MB，14,741,345 字节，SHA256 `A2FD23525EB80FDA7A4D433369BA40982315461BD4D111A6149031CE14A3D94C`）
- 真实插件：门禁包 `plugins\`（pdfium + ai，来自本版全量包；perf-gate 读取到安装目录 `plugins\`，pdfium.dll 确认存在）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.3.1-2026-12-30.md` 记录 **1.21 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds）**（发布前手动跑 30s，发布脚本内复跑 25s）

> 说明：本次正式发版**未传 `-SkipChecks`**，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，全部 PASS。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.21
```

| 指标 | 实测值（30s） |
| --- | ---: |
| fps（书写出帧稳态） | 119.9–120.1（首条书写出帧 120.0） |
| 记录 平均 | **1.20 ms** |
| 记录 最大 | 2.64 ms |
| 总帧 平均 | 1.53 ms |
| 总帧 最大 | 3.00 ms |
| 相对基线 1.21 ms | **0.99 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0；该次终端输出明细行未被 PowerShell 捕获，发布脚本仍按退出码判定通过）
- 用同参数 AOT 门禁包（`IncludeSelfTests=true`、AOT、`OptimizationPreference=Size` 等，重建于 `%TEMP%\inkteach-gate-11.3.2`，源码与门禁包一致：当前 main `d5a16dfb` 仅比 `d4c4ee52` 多更新清单与站点文件，未改代码）显式复跑 `--photongate`：**PASS**（exit=0）
- `photongate: 10.98ms / 1.32 帧 / 0 项失败`（门槛 ≤ 3 个刷新周期；本机交换链刷新周期 8.33 ms）
- 均值 10.98 ms / 中位 10.58 ms / P90 11.56 ms / P95 14.86 ms / P99 22.98 ms / 最大 22.98 ms / 标准差 2.47 ms（抓到 31 次变色）

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.96 ms** |
| 合计均值 | 1.66 ms |
| P99 | **8.94 ms** |
| 输入→收到消息 | 0.16 ms |
| Present→屏幕亮 | 10.78 ms |
| 样本数 | **1389**（门槛 ≥ 100） |

- `--latbench` 用时 26.0s 完成，报告写到 `reports\latency-gate\latency-2026-12-30.md`（已忽略目录）。
- 相对 11.3.1（中位 0.9 ms / P99 9.47 ms）：中位 **1.07 倍**，P99 **0.94 倍**，均在门槛内（发布脚本调用 latency-gate 时未传 `-BaselineFile`，此处为按两份实测记录对比）。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
