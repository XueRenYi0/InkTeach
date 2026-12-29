# InkTeach 11.2.11 性能门禁记录（2026-12-29）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.11+de9a38bb8d24c67bb060fb64861dda17a35763c5`）
- 发布产物：`dist\InkTeach-11.2.11-win-x64.zip`（16.7 MB，17,507,503 字节，SHA256 `fcce2e58e637…`）＋ `dist\InkTeach-Setup-11.2.11.exe`（13.9 MB，14,553,855 字节，SHA256 `f4217833f872…`）
- 真实插件：门禁包 `plugins\`（pdfium + ai，来自本版全量包；perf-gate 读取到安装目录 `plugins\`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.10-2026-12-29.md` 记录 **1.17 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，61s，0 new warnings，structure baseline holds）**

> 说明：本次按发布单据使用 `-SkipChecks`，`publish.ps1` 在该开关下不自动构建门禁包；已按 `publish.ps1` 同参数（`IncludeSelfTests=true`、AOT、`OptimizationPreference=Size` 等）补齐构建 `dist\InkTeach-gate-win-x64\InkTeach.exe` 并复制真实 `plugins\`，随后显式跑下述三项门禁。

## 性能门禁（PASS）

显式复跑命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Baseline 1.17
```

| 指标 | 实测值（20s） |
| --- | ---: |
| fps（书写出帧稳态） | 118.1–120.3（首条出帧 119.9） |
| 记录 平均 | **1.20 ms** |
| 记录 最大 | 1.69 ms |
| 总帧 平均 | 1.55 ms |
| 总帧 最大 | 2.10 ms |
| 相对基线 1.17 ms | **1.02 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 显式复跑 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0）
- `photongate: 9.48ms / 1.14 帧 / 0 项失败`（门槛 ≤ 3 个刷新周期；本机刷新周期 8.33 ms）
- 均值 9.48 ms / 中位 9.35 ms / P90 10.68 ms / P95 12.42 ms / P99 13.75 ms

## 书写延迟门禁（PASS）

显式复跑 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.98 ms** |
| 合计均值 | 1.96 ms |
| P99 | **8.71 ms** |
| 输入→收到消息 | 0.15 ms |
| Present→屏幕亮 | 9.18 ms |
| 样本数 | **1363**（门槛 ≥ 100） |

相对 11.2.10（中位 0.93 ms / P99 9.22 ms）：中位 1.05 倍，P99 0.94 倍，均在门槛内。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
