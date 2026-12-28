# InkTeach 11.2.9 性能门禁记录（2026-12-28）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.9+9a2cee84411365d715c88eadb5000d11f038db9e`）
- 发布产物：`dist\InkTeach-11.2.9-win-x64.zip`（16.7 MB，17,491,409 字节，SHA256 `2468d2540868…`）＋ `dist\InkTeach-Setup-11.2.9.exe`（13.9 MB，14,529,110 字节，SHA256 `5c6791cb7bcd…`）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.8-2026-12-28.md` 记录 **1.25 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6 checks，28s，0 new warnings，structure baseline holds）**

> 说明：本次按发布单据使用 `-SkipChecks`，`publish.ps1` 在该开关下不自动构建门禁包；已按 `publish.ps1` 同参数（`IncludeSelfTests=true`、AOT、`OptimizationPreference=Size` 等）补齐构建 `dist\InkTeach-gate-win-x64\InkTeach.exe` 并复制真实 `plugins\`，随后显式跑下述三项门禁。

## 性能门禁（PASS）

显式复跑命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Baseline 1.25
```

| 指标 | 实测值（20s） |
| --- | ---: |
| fps（书写出帧稳态） | 119.6–120.1（首条预热 112.3） |
| 记录 平均 | **1.20 ms** |
| 记录 最大 | 1.61 ms |
| 总帧 平均 | 1.54 ms |
| 总帧 最大 | 1.99 ms |
| 相对基线 1.25 ms | **0.96 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 显式复跑 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0）
- `photongate: 10.01ms / 1.20 帧 / 0 项失败`（门槛 ≤ 3 个刷新周期；本机刷新周期 8.33 ms）
- 均值 10.01 ms / 中位 9.86 ms / P90 11.06 ms / P95 11.43 ms / P99 14.89 ms

## 书写延迟门禁（PASS）

显式复跑 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.95 ms** |
| 合计均值 | 1.81 ms |
| P99 | **8.57 ms** |
| 输入→收到消息 | 0.14 ms |
| Present→屏幕亮 | 10.53 ms |
| 样本数 | **1327**（门槛 ≥ 100） |

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
