# InkTeach 11.2.7 性能门禁记录（2026-12-28）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.7+093ef4cf79926eb5b682dd31184f330b8e63c646`）
- 发布产物：`dist\InkTeach-11.2.7-win-x64.zip`（16.7 MB，17,486,125 字节，SHA256 `8dce61c9672c…`）＋ `dist\InkTeach-Setup-11.2.7.exe`（13.9 MB，14,528,609 字节，SHA256 `f64e6efa9167…`）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.6-2026-12-28.md` 记录 **1.25 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6 checks，25s，0 new warnings，structure baseline holds）**；`--unittest` **304/304 PASS（4556 ms）**；`--ppttest` **PASS（241 项）**

## 性能门禁（PASS）

显式复跑命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Baseline 1.25
```

| 指标 | 显式复跑（20s） | 打包自动门禁（30s） |
| --- | ---: | ---: |
| fps（书写出帧稳态） | 112.2–120.0 | 112.3–120.2 |
| 记录 平均 | **1.14 ms** | **1.16 ms** |
| 记录 最大 | 1.69 ms | 1.80 ms |
| 总帧 平均 | 1.47 ms | 1.49 ms |
| 总帧 最大 | 2.13 ms | 2.20 ms |
| 相对基线 1.25 ms | **0.91 倍** | **0.93 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- AOT 门禁包 `--photongate`：**PASS**：Present 返回 → 屏幕变色均值 **10.15 ms**（中位 10.05 ms，P99 15.32 ms），**1.22 个刷新周期 / 0 丢失**（门槛 ≤ 3 个刷新周期）。

## 书写延迟门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **1.01 ms** |
| 合计均值 | 1.72 ms |
| P99 | **9.24 ms** |
| 输入→收到消息 | 0.16 ms |
| Present→屏幕亮 | 12.48 ms |
| 样本数 | **1366**（门槛 ≥ 100） |

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
