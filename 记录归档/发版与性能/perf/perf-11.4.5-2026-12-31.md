# InkTeach 11.4.5 性能门禁记录（2026-12-31）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.5+82f6f2f2494bab2a32c34f88b30e9e3a72264118`）
- 发布产物：`dist\InkTeach-11.4.5-win-x64.zip`（11.1 MB，11,656,234 字节，SHA256 `31EDDEE0807276CB448368F3E26DC6C4FBD132EDE19406B2BD9855CB1E60E7A2`）＋ `dist\InkTeach-Setup-11.4.5.exe`（10.0 MB，10,497,237 字节，SHA256 `4B9E1F3B2A4A0E4934B715075F36A44C4D6722DF884A2A5C8CD7D5554AA8B2E7`）
- 真实插件：门禁包 `plugins\`（`pdfium.dll` 来自本版全量包；AI 与公式引擎沿用内置原生 D2D；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.4.4-2026-12-31.md` 记录 **1.19 ms**
- 前置门禁：`tools/check-all.ps1` 发布前手工执行 **PASS（6/6，0 new warnings，structure baseline holds：76 large files，22 wide fields）**（22s）；发布脚本内复跑 **PASS（6/6，0 new warnings）**（22s）

> 说明：本次正式发版**未传 `-SkipChecks`**、**未传 `-KeepDistTemp`**，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，一次全过。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.19
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 16 |
| fps（书写出帧稳态） | 119.6–120.5（展示的最后 8 条：119.7 / 120.5 / 119.6 / 119.8 / 120.0 / 120.0 / 119.9 / 119.9） |
| 记录 平均 | **1.19 ms** |
| 记录 最大 | 1.66 ms |
| 总帧 平均 | 1.51 ms |
| 总帧 最大 | 2.07 ms |
| 相对基线 1.19 ms | **1.00 倍**（门槛 ≤ 1.5 倍） |

- 判定：记录均值 1.19 ms（参考线 8.0 ms）、总帧均值 1.51 ms（参考线 20.0 ms），相对基线 1.00 倍，**PASS**。
- 原始日志：`C:\Users\LHL-XZX\AppData\Local\Temp\perf-gate-2d89b96c.out`（临时目录）。

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0，门槛 ≤ 3 个刷新周期；发布脚本 stdout 仅回显“上屏延迟门禁：PASS”，未回显具体 ms/帧行）。
- 同步 `latency-gate` 实测 `Present→屏幕亮`：**17.46 ms**（120Hz 刷新周期 8.33 ms ≈ **2.10 帧**，仍在 3 个刷新周期门槛内）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **1.06 ms** |
| 合计均值 | 1.88 ms |
| P99 | **8.55 ms** |
| 输入→收到消息 | 0.19 ms |
| Present→屏幕亮 | 17.46 ms |
| 样本总数 | **1358**（门槛 ≥ 100） |

- `--latbench` 用时 26.9s 完成，报告写到 `reports\latency-gate\latency-2026-12-31.md`（已忽略目录）。
- 相对 11.4.4（中位 0.97 ms / 均值 1.49 ms / P99 8.37 ms / Present→屏幕亮 17.81 ms / 样本 1354）：中位 **1.09 倍**、均值 **1.26 倍**、P99 **1.02 倍**、样本数 1358（仍远高于 ≥100 门槛）；`Present→屏幕亮` 17.46 ms，较上版 17.81 ms 略有下降，仍为 ≈2.10 帧，低于 3 个刷新周期门槛。本次 `latency-gate.ps1` 未传 `-BaselineFile`，脚本按样本数 ≥100 判定 PASS。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
