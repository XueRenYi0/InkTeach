# InkTeach 10.5.4 性能门禁记录（2026-12-14）

- 被测：`dist\InkTeach-gate-win-x64\InkTeach.exe`（AOT 门禁包，带自检代码）
- 真实插件：安装目录 `plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-10.5.3-2026-12-14.md` 记录 **0.81 ms**

## 性能门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| fps | 119.7–120.4 |
| 记录 平均 | **0.80 ms** |
| 记录 最大 | 1.22 ms |
| 总帧 平均 | 1.11 ms |
| 相对基线 | **0.98 倍**（门槛 ≤ 1.5 倍） |

## 书写延迟门禁（PASS）

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.97 ms** |
| 合计均值 | 1.64 ms |
| P99 | 9.34 ms |
| 输入→收到消息 | 0.15 ms |
| Present→屏幕亮 | 16.07 ms |
| 样本总数 | **1337**（门槛 ≥ 100） |

命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe "dist\InkTeach-gate-win-x64\InkTeach.exe" -Baseline 0.81 -Seconds 30
powershell -NoProfile -ExecutionPolicy Bypass -File tools\latency-gate.ps1 `
    -Exe "dist\InkTeach-gate-win-x64\InkTeach.exe"
```

说明：本版只改启动时的注册表对账，不涉及每帧路径；数据与 10.5.3 基本持平。
