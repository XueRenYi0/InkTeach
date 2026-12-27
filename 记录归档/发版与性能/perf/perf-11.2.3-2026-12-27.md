# InkTeach 11.2.3 性能门禁记录（2026-12-27）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.3+60270e3811375ddc1a3541dd3446d4664f638ede`，20.17 MB）
- 发布产物：`dist\InkTeach-11.2.3-win-x64.zip`（16.6 MB，17,456,735 字节，SHA256 `aa9852b7507f…`）＋ `dist\InkTeach-Setup-11.2.3.exe`（13.8 MB，14,504,583 字节，SHA256 `f66d3ce0245e…`）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.2-2026-12-27.md` 记录 **1.20 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds）**；`--unittest` **298/298 PASS**

## 性能门禁（PASS）

显式复跑命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Baseline 1.20
```

| 指标 | 显式复跑（20s） | 打包自动门禁（30s） |
| --- | ---: | ---: |
| fps（采样稳态） | 112.1–120.5 | 119.8–120.4 |
| 记录 平均 | **1.22 ms** | **1.17 ms** |
| 记录 最大 | 1.62 ms | 1.44 ms |
| 总帧 平均 | 1.55 ms | 1.50 ms |
| 总帧 最大 | 2.02 ms | 1.82 ms |
| 相对基线 1.20 ms | **1.01 倍** | **0.97 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- AOT 门禁包 `--photongate`：**PASS**（`exit=0`，门槛 ≤ 3 个刷新周期）。

## 书写延迟门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.98 ms** |
| 合计均值 | 1.63 ms |
| P99 | **8.52 ms** |
| 输入→收到消息 | 0.14 ms |
| Present→屏幕亮 | 16.07 ms |
| 样本数 | **1359**（门槛 ≥ 100） |

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
