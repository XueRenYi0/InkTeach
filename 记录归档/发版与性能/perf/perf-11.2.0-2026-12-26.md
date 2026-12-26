# InkTeach 11.2.0 性能门禁记录（2026-12-26）

- 被测：`dist\InkTeach-gate-win-x64\InkTeach.exe`（AOT 门禁包，带自检代码；版本 `11.2.0+9f598fc1c8f257ef214229d4e646c593e9806ee1`，19.94 MB）
- 发布产物：`dist\InkTeach-11.2.0-win-x64.zip`（16.6 MB，SHA256 `9752ee5f8999…`）＋ `dist\InkTeach-Setup-11.2.0.exe`（13.8 MB）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.1.0-2026-12-25.md` 记录 **1.09 ms**
- 门禁随 `publish.ps1` 正式打包流程执行：`check-all` PASS（6/6，25s）→ AOT 正式包 + 门禁包 → 三项门禁全部通过

## 性能门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| fps | 119.8–120.1 |
| 记录 平均 | **1.12 ms** |
| 记录 最大 | 1.54 ms |
| 总帧 平均 | 1.42 ms |
| 总帧 最大 | 1.85 ms |
| 相对基线 | **1.03 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- `publish.ps1` 内 `--photongate`：**PASS**。
- 门禁包复跑读数：`photongate: 9.69ms / 1.16 个周期 / 0 项失败`（刷新周期 8.33 ms，门槛 ≤ 3 个周期）。

## 书写延迟门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.89 ms** |
| 合计均值 | 1.47 ms |
| P99 | **8.42 ms** |
| 输入→收到消息 | 0.16 ms |
| Present→屏幕亮 | 9.28 ms |
| 样本数 | **1334**（门槛 ≥ 100） |

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
