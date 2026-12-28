# InkTeach 11.2.8 性能门禁记录（2026-12-28）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.8+3ea8253d2d3a4fc85f674a19b9bbac5c641f0306`）
- 发布产物：`dist\InkTeach-11.2.8-win-x64.zip`（16.7 MB，17,490,206 字节，SHA256 `a09a3bb58e10…`）＋ `dist\InkTeach-Setup-11.2.8.exe`（13.9 MB，14,530,826 字节，SHA256 `5d866e17915d…`）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.7-2026-12-28.md` 记录 **1.14 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6 checks，22s，0 new warnings，structure baseline holds）**；`--unittest` **304/304 PASS（3347 ms）**；`--freezetest` **42/42 PASS**；`--keytest` **PASS**；`--ppttest` **241 项 PASS**

## 性能门禁（PASS）

显式复跑命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Baseline 1.14
```

| 指标 | 显式复跑（20s） | 打包自动门禁（30s） |
| --- | ---: | ---: |
| fps（书写出帧稳态） | 118.0–120.1 | 119.9–120.2 |
| 记录 平均 | **1.25 ms** | **1.25 ms** |
| 记录 最大 | 1.61 ms | 1.87 ms |
| 总帧 平均 | 1.60 ms | 1.60 ms |
| 总帧 最大 | 1.90 ms | 2.27 ms |
| 相对基线 1.14 ms | **1.10 倍** | **1.09 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 打包自动门禁 `--photongate`：**PASS**。
- 显式复跑 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：`photongate: 9.44ms / 1.13 帧 / 0 项失败`（门槛 ≤ 3 个刷新周期）。

## 书写延迟门禁（PASS）

打包自动门禁 `latency-gate.ps1`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.88 ms** |
| 合计均值 | 1.45 ms |
| P99 | **8.27 ms** |
| 输入→收到消息 | 0.15 ms |
| Present→屏幕亮 | 9.26 ms |
| 样本数 | **1365**（门槛 ≥ 100） |

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
