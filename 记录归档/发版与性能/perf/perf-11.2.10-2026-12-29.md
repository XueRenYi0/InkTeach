# InkTeach 11.2.10 性能门禁记录（2026-12-29）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.10+d641422d9160a0d31f6d3b2fc7ac218b746f46f1`）
- 发布产物：`dist\InkTeach-11.2.10-win-x64.zip`（16.7 MB，17,504,478 字节，SHA256 `e256f5cb629a…`）＋ `dist\InkTeach-Setup-11.2.10.exe`（13.9 MB，14,542,520 字节，SHA256 `53a97e0a2f75…`）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.9-2026-12-28.md` 记录 **1.20 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6 checks，33s，0 new warnings，structure baseline holds）**

> 说明：本次按发布单据使用 `-SkipChecks`，`publish.ps1` 在该开关下不自动构建门禁包；已按 `publish.ps1` 同参数（`IncludeSelfTests=true`、AOT、`OptimizationPreference=Size` 等）补齐构建 `dist\InkTeach-gate-win-x64\InkTeach.exe` 并复制真实 `plugins\`，随后显式跑下述三项门禁。

## 性能门禁（PASS）

显式复跑命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Baseline 1.20
```

| 指标 | 实测值（20s） |
| --- | ---: |
| fps（书写出帧稳态） | 118.2–120.1（首条预热 114.2） |
| 记录 平均 | **1.17 ms** |
| 记录 最大 | 1.46 ms |
| 总帧 平均 | 1.51 ms |
| 总帧 最大 | 1.86 ms |
| 相对基线 1.20 ms | **0.97 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 显式复跑 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0）
- `photongate: 10.75ms / 1.29 帧 / 0 项失败`（门槛 ≤ 3 个刷新周期；本机刷新周期 8.33 ms）
- 均值 10.75 ms / 中位 10.73 ms / P90 11.57 ms / P95 12.87 ms / P99 15.32 ms

## 书写延迟门禁（PASS）

显式复跑 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.93 ms** |
| 合计均值 | 1.59 ms |
| P99 | **9.22 ms** |
| 输入→收到消息 | 0.16 ms |
| Present→屏幕亮 | 11.11 ms |
| 样本数 | **1357**（门槛 ≥ 100） |

相对 11.2.9（中位 0.95 ms / P99 8.57 ms）：中位 0.98 倍，P99 1.08 倍，均在门槛内。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
