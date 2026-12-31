# InkTeach 11.4.4 性能门禁记录（2026-12-31）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.4+a953ca957a55502ef7f54dac351604f018a204ef`）
- 发布产物：`dist\InkTeach-11.4.4-win-x64.zip`（11.1 MB，11,640,881 字节，SHA256 `00902B92476C828194596E9BF1971F2309AE613CA78F07F42DA511F3CFCACA31`）＋ `dist\InkTeach-Setup-11.4.4.exe`（10.0 MB，10,491,140 字节，SHA256 `AE79D604292B9F81375CDBDB14CEF7D6FD71F52C5D07D439FDBFEA910B775FB9`）
- 真实插件：门禁包 `plugins\`（`pdfium.dll` 来自本版全量包；AI 与公式引擎沿用内置原生 D2D；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.4.3-2026-12-31.md` 记录 **1.21 ms**
- 前置门禁：`tools/check-all.ps1` 发布前手工执行 **PASS（6/6，0 new warnings，structure baseline holds：76 large files，22 wide fields）**（48s）；发布脚本内复跑 **PASS（6/6，0 new warnings）**（24s）

> 说明：本次正式发版**未传 `-SkipChecks`**、**未传 `-KeepDistTemp`**，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，一次全过。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.21
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 16 |
| fps（书写出帧稳态） | 119.5–120.2（12 条；展示的最后 8 条：119.9 / 119.9 / 119.9 / 119.5 / 119.6 / 120.2 / 119.9 / 120.0） |
| 记录 平均 | **1.19 ms** |
| 记录 最大 | 1.78 ms |
| 总帧 平均 | 1.51 ms |
| 总帧 最大 | 2.11 ms |
| 相对基线 1.21 ms | **0.98 倍**（门槛 ≤ 1.5 倍） |

- 判定：记录均值 1.19 ms（参考线 8.0 ms）、总帧均值 1.51 ms（参考线 20.0 ms），相对基线 0.98 倍，**PASS**。
- 原始日志：`C:\Users\LHL-XZX\AppData\Local\Temp\perf-gate-336862e7.out`（临时目录）。

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0，门槛 ≤ 3 个刷新周期；发布脚本 stdout 仅回显“上屏延迟门禁：PASS”，未回显具体 ms/帧行）。
- 同步 `latency-gate` 实测 `Present→屏幕亮`：**17.81 ms**（120Hz 刷新周期 8.33 ms ≈ **2.14 帧**，仍在 3 个刷新周期门槛内）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.97 ms** |
| 合计均值 | 1.49 ms |
| P99 | **8.37 ms** |
| 输入→收到消息 | 0.15 ms |
| Present→屏幕亮 | 17.81 ms |
| 样本总数 | **1354**（门槛 ≥ 100） |

- `--latbench` 用时 27.1s 完成，报告写到 `reports\latency-gate\latency-2026-12-31.md`（已忽略目录）。
- 相对 11.4.3（中位 0.97 ms / 均值 1.48 ms / P99 8.41 ms / Present→屏幕亮 9.66 ms / 样本 1369）：中位 **1.00 倍**、均值 **1.01 倍**、P99 **0.995 倍**、样本数 1354（仍远高于 ≥100 门槛）；`Present→屏幕亮` 较上版上升（17.81 ms vs 9.66 ms），但仍为 ≈2.14 帧，低于 3 个刷新周期门槛。本次 `latency-gate.ps1` 未传 `-BaselineFile`，脚本按样本数 ≥100 判定 PASS。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
