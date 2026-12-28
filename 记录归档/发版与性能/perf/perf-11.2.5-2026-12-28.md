# InkTeach 11.2.5 性能门禁记录（2026-12-28）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.5+a9f63de450ef9340545e166f9ca5d2e5c678bc57`）
- 发布产物：`dist\InkTeach-11.2.5-win-x64.zip`（16.7 MB，17,474,727 字节，SHA256 `0617d78d8512…`）＋ `dist\InkTeach-Setup-11.2.5.exe`（13.9 MB，14,522,973 字节，SHA256 `fc107a1bd955…`）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.4-2026-12-27.md` 记录 **1.22 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，30s，0 new warnings，structure baseline holds）**；`--unittest` **301/301 PASS（2800 ms）**

## 性能门禁（PASS）

显式复跑命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Baseline 1.22
```

| 指标 | 显式复跑（20s） | 打包自动门禁（30s） |
| --- | ---: | ---: |
| fps（采样稳态） | 114.0–118.8 | 117.8–120.2 |
| 记录 平均 | **1.48 ms** | **1.42 ms** |
| 记录 最大 | 2.50 ms | 2.92 ms |
| 总帧 平均 | 2.02 ms | 1.92 ms |
| 总帧 最大 | 3.20 ms | 3.42 ms |
| 相对基线 1.22 ms | **1.22 倍** | **1.16 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- AOT 门禁包 `--photongate`：**PASS**（门槛 ≤ 3 个刷新周期）。

## 书写延迟门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **1.12 ms** |
| 合计均值 | 2.12 ms |
| P99 | **9.95 ms** |
| 输入→收到消息 | 0.17 ms |
| Present→屏幕亮 | 10.97 ms |
| 样本数 | **1353**（门槛 ≥ 100） |

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
