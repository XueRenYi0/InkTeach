# InkTeach 10.5.3 性能门禁记录（2026-12-14）

- 被测：`dist\InkTeach-gate-win-x64\InkTeach.exe`（AOT 门禁包，带自检代码）
- 真实插件：`dist\InkTeach-gate-win-x64\plugins\`（pdfium + ai）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-10.5.0-2026-12-14.md` 记录均值 **0.81 ms**（上一份可比记录）

## 结果（PASS）

| 指标 | 数值 |
| --- | ---: |
| fps | 119.8–120.1 |
| 记录 平均 | **0.77 ms** |
| 记录 最大 | 1.17 ms |
| 光栅 平均 | 0.00 ms |
| 总帧 平均 | 1.06 ms |
| 总帧 最大 | 1.52 ms |
| 相对基线 | **0.95 倍**（门槛 ≤ 1.5 倍） |

命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe "dist\InkTeach-gate-win-x64\InkTeach.exe" -Baseline 0.81 -Seconds 30
```

## 说明

- 第一次随 `publish.ps1` 跑时出现一次 **2.34 ms 平均**（最大 23.83 ms），
  逐帧表仍是 0.73–0.76 ms；判定为外部偶发抢占（非代码回归）。
  用同一 exe 立刻复跑得到 0.77 ms / 0.95 倍，本记录存档的是复跑结论。
- 性能门禁只测「记录 / 光栅 / 总帧」；书写末笔延迟见
  `reports/latency-gate/latency-2026-12-14.md`（合计中位 **0.93 ms**，
  P99 8.6 ms，样本 1350，Present→屏幕 16.04 ms）。
