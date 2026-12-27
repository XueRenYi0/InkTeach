# InkTeach 11.2.2 性能门禁记录（2026-12-27）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.2+bbb7b8981a04a494bc25d30e23d668d7ffab30c3`，22.82 MB，23,932,928 字节）
- 发布产物：`dist\InkTeach-11.2.2-win-x64.zip`（16.6 MB，17,453,605 字节，SHA256 `fdfeb0c32cb1…`）＋ `dist\InkTeach-Setup-11.2.2.exe`（13.8 MB，14,506,551 字节，SHA256 `ecec6feb1489…`）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.1-2026-12-27.md` 记录 **1.14 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds）**；`--unittest` **294/294 PASS**

## 性能门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| fps | 119.9–120.2 |
| 记录 平均 | **1.20 ms** |
| 记录 最大 | 1.76 ms |
| 总帧 平均 | 1.53 ms |
| 总帧 最大 | 2.17 ms |
| 相对基线 | **1.05 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- AOT 门禁包 `--photongate`：**PASS**（`exit=0`，门槛 ≤ 3 个刷新周期）。

## 书写延迟门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.97 ms** |
| 合计均值 | 1.85 ms |
| P99 | **8.83 ms** |
| 输入→收到消息 | 0.15 ms |
| Present→屏幕亮 | 9.93 ms |
| 样本数 | **1349**（门槛 ≥ 100） |

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
