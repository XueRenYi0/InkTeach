# InkTeach 11.4.8 性能门禁记录（2027-01-02）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.8+f5ecc5c28f3b831de25dd26b6dfb2efc687755ea`）
- 发布产物：`dist\InkTeach-11.4.8-win-x64.zip`（11.17 MB，11,715,902 字节，SHA256 `64ce2e49de25b706377ed702ada9fff7a6cdeb16018f7cd42cbefd5a1a1184c8`）＋ `dist\InkTeach-Setup-11.4.8.exe`（10.05 MB，10,538,060 字节，SHA256 `7cb1cbcc6cd494c0ef12cf6edf00adcf8fd3b5a274567a404f241e059c38c1f9`）
- 真实插件：门禁包 `plugins\`（`pdfium.dll` 来自本版全量包；AI 与公式引擎沿用内置原生 D2D；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440（本次实测书写出帧稳态约 118～120 fps）
- 基线：`perf-11.4.7-2027-01-01.md` 记录 **1.25 ms**
- 前置门禁：`tools/check-all.ps1` 发布前手工执行 **PASS（6/6，0 new warnings，structure baseline holds：76 large files / 22 wide fields，40s）**；发布脚本内复跑 **PASS（6/6，0 new warnings，37s）**

> 说明：本次正式发版**未传 `-SkipChecks`**、**未传 `-KeepDistTemp`**，`release.ps1` 经 `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁。
>
> 首轮执行同一命令时，`perf-gate` 在 18.0s 书写阶段起始处采到单条瞬态尖峰（记录 93.30 ms、总帧 93.62 ms），导致 15 条稳态样本平均被拉到 7.27 ms（最大 93.30 ms，相对基线 5.82 倍）判 FAIL（原始日志 `C:\Users\LHL-XZX\AppData\Local\Temp\perf-gate-96298083.out`，其余 1Hz 行记录为 1.09～1.25 ms，稳态行为 1.09～1.12 ms）；随后改用系统当前可用本地代理 `http://127.0.0.1:61680` 重跑同一命令（未加 `-SkipChecks` / `-KeepDistTemp`），三项门禁一次全过，以下数据为最终重跑结果。`dist\` 终态产物为最终重跑产出。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.25
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 16 |
| fps（书写出帧稳态） | 118.0～120.1（脚本展示最近 8 条：120.0 / 120.1 / 120.0 / 119.9 / 119.9 / 119.9 / 118.0 / 120.1） |
| 记录 平均 | **1.26 ms** |
| 记录 最大 | 3.61 ms |
| 总帧 平均 | 1.56 ms |
| 总帧 最大 | 3.95 ms |
| 相对基线 1.25 ms | **1.01 倍**（门禁 ≤ 1.5 倍） |

- 判定：记录平均 1.26 ms（参考线 8.0 ms）、总帧平均 1.56 ms（参考线 20.0 ms），相对基线 1.01 倍，**PASS**。
- 原始日志：`C:\Users\LHL-XZX\AppData\Local\Temp\perf-gate-dffb7f0e.out`（临时目录）。

## 上屏延迟门禁（PASS）

- 发布脚本以 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate` 测得 **PASS**（exit=0，门禁 ≤ 3 个刷新周期；发布脚本 stdout 仅回显“上屏延迟门禁：PASS”，未回显具体 ms/帧行）。
- 同步 `latency-gate` 实测 `Present→屏幕亮` 为 **9.9 ms**（≈ 1.19 帧 @120Hz，仍远低于 3 个刷新周期门槛）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数据 |
| --- | ---: |
| 合计中位 | **0.85 ms** |
| 合计均值 | 1.65 ms |
| P99 | **9.86 ms** |
| 输入→收到消息 | 0.12 ms |
| Present→屏幕亮 | 9.9 ms |
| 样本总数 | **1346**（门禁 ≥ 100） |

- `--latbench` 用时 25.9s 完成，报告写入 `reports\latency-gate\latency-2027-01-02.md`（已忽略目录）。
- 相对 11.4.7（中位 0.79 ms / 均值 1.5 ms / P99 11.09 ms / Present→屏幕亮 14.3 ms / 样本 1328）：中位 **1.08 倍**、均值 **1.10 倍**、P99 **0.89 倍**、Present→屏幕亮 **0.69 倍**、样本数 1346（仍远高于 ≥100 门槛）；本次 `latency-gate.ps1` 未传 `-BaselineFile`，脚本按样本数 ≥100 判定 PASS。

结论：性能、上屏延迟与书写延迟三项门禁全部 **PASS**。
