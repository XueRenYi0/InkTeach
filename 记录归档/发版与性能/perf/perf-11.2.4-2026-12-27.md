# InkTeach 11.2.4 性能门禁记录（2026-12-27）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.4+c230cc7d1c115c6d67f9fb83c5b645410828b441`）
- 发布产物：`dist\InkTeach-11.2.4-win-x64.zip`（16.6 MB，17,456,837 字节，SHA256 `2204ee623fbe…`）＋ `dist\InkTeach-Setup-11.2.4.exe`（13.8 MB，14,504,636 字节，SHA256 `7e050fcee32a…`）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.3-2026-12-27.md` 记录 **1.22 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，19s，0 new warnings，structure baseline holds）**；`--unittest` **298/298 PASS（3016 ms）**

## 性能门禁（PASS）

显式复跑命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Baseline 1.22
```

| 指标 | 显式复跑（20s） | 打包自动门禁（30s） |
| --- | ---: | ---: |
| fps（采样稳态） | 117.9–120.1 | 119.8–120.1 |
| 记录 平均 | **1.22 ms** | **1.19 ms** |
| 记录 最大 | 1.62 ms | 1.86 ms |
| 总帧 平均 | 1.57 ms | 1.53 ms |
| 总帧 最大 | 2.00 ms | 2.30 ms |
| 相对基线 1.22 ms | **1.00 倍** | **0.97 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- AOT 门禁包 `--photongate`：**PASS**（门槛 ≤ 3 个刷新周期）。

## 书写延迟门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.95 ms** |
| 合计均值 | 1.56 ms |
| P99 | **8.42 ms** |
| 输入→收到消息 | 0.15 ms |
| Present→屏幕亮 | 9.63 ms |
| 样本数 | **1341**（门槛 ≥ 100） |

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
