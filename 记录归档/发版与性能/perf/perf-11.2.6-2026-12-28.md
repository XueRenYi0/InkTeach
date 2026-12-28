# InkTeach 11.2.6 性能门禁记录（2026-12-28）

- 被测：AOT 门禁包（含自检代码；版本 `11.2.6+31d09595e4d9de6c005d20968d17343186059fea`）
- 发布产物：`dist\InkTeach-11.2.6-win-x64.zip`（16.7 MB，17,485,651 字节，SHA256 `415c905179a3…`）＋ `dist\InkTeach-Setup-11.2.6.exe`（13.9 MB，14,528,875 字节，SHA256 `aaa7f9a3b972…`）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.2.5-2026-12-28.md` 记录 **1.42 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，43s，0 new warnings，structure baseline holds）**；`--unittest` **304/304 PASS（3162 ms）**

## 性能门禁（PASS）

显式复跑命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Baseline 1.42
```

| 指标 | 显式复跑（20s） | 打包自动门禁（30s） |
| --- | ---: | ---: |
| fps（采样稳态） | 118.0–120.5 | 118.0–120.4 |
| 记录 平均 | **1.25 ms** | **1.20 ms** |
| 记录 最大 | 1.84 ms | 1.44 ms |
| 总帧 平均 | 1.65 ms | 1.58 ms |
| 总帧 最大 | 2.31 ms | 1.76 ms |
| 相对基线 1.42 ms | **0.88 倍** | **0.85 倍**（门槛 ≤ 1.5 倍）¹ |

¹ 打包自动门禁自动读取上一版记录均值 1.48 ms，按该值判定 0.81 倍，同样 PASS。

## 上屏延迟门禁（PASS）

- AOT 门禁包 `--photongate`：**PASS**（门槛 ≤ 3 个刷新周期）。

## 书写延迟门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **1 ms** |
| 合计均值 | 1.92 ms |
| P99 | **9.47 ms** |
| 输入→收到消息 | 0.17 ms |
| Present→屏幕亮 | 17.38 ms |
| 样本数 | **1350**（门槛 ≥ 100） |

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
