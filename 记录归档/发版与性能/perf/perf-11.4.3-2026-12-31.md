# InkTeach 11.4.3 性能门禁记录（2026-12-31）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.3+6dc28670a24e838d54176ffbfbebdcf6f2767d03`）
- 发布产物：`dist\InkTeach-11.4.3-win-x64.zip`（11.1 MB，11,641,943 字节，SHA256 `FE2734EAFAFE34C44E77D772305E8A645018EC190C78A7F0B639096A93F174CD`）＋ `dist\InkTeach-Setup-11.4.3.exe`（10.0 MB，10,487,326 字节，SHA256 `BD0EAF818C85CFC4F93AAB5730D44DAEAC8F91ACC3DED57E2FD42445965E35E0`）
- 真实插件：门禁包 `plugins\`（`pdfium.dll` 来自本版全量包；AI 与公式引擎沿用内置原生 D2D；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.4.2-2026-12-31.md` 记录 **1.21 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds：76 large files，22 wide fields）**（发布脚本内复跑 22s）

> 说明：本次正式发版**未传 `-SkipChecks`**，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，一次全过（全程 3m51s）。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.21
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 16 |
| fps（书写出帧稳态） | 119.8–120.2（展示的 8 条：119.9 / 120.1 / 119.8 / 120.0 / 119.9 / 120.2 / 120.0 / 120.1） |
| 记录 平均 | **1.21 ms** |
| 记录 最大 | 1.52 ms |
| 总帧 平均 | 1.55 ms |
| 总帧 最大 | 1.87 ms |
| 相对基线 1.21 ms | **1.00 倍**（门槛 ≤ 1.5 倍） |

- 判定：记录均值 1.21 ms（参考线 8.0 ms）、总帧均值 1.55 ms（参考线 20.0 ms），相对基线 1.00 倍，**PASS**。
- 原始日志：`C:\Users\LHL-XZX\AppData\Local\Temp\perf-gate-208d64ae.out`（临时目录）。

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0，门槛 ≤ 3 个刷新周期）。
- 同步 `latency-gate` 实测 `Present→屏幕亮`：**9.66 ms**（120Hz 刷新周期 8.33 ms ≈ **1.16 帧**）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.97 ms** |
| 合计均值 | 1.48 ms |
| P99 | **8.41 ms** |
| 输入→收到消息 | 0.14 ms |
| Present→屏幕亮 | 9.66 ms |
| 样本总数 | **1369**（门槛 ≥ 100） |

- `--latbench` 用时 26.1s 完成，报告写到 `reports\latency-gate\latency-2026-12-31.md`（已忽略目录）。
- 相对 11.4.2（中位 1 ms / 均值 1.96 ms / P99 8.65 ms / Present→屏幕亮 14.37 ms / 样本 1348）：中位 **0.97 倍**、P99 **0.97 倍**（均优于上版且远低于 1.5 倍门槛）；本次 `latency-gate.ps1` 未传 `-BaselineFile`，脚本按样本数 ≥100 判定 PASS。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
