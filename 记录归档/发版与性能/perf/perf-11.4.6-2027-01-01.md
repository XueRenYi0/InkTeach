# InkTeach 11.4.6 性能门禁记录（2027-01-01）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.6+addae1517083c07b23790164edd4d4208481a4a6`）
- 发布产物：`dist\InkTeach-11.4.6-win-x64.zip`（11.1 MB，11,667,390 字节，SHA256 `a7849fe8d165dae16b54802675cfd5219975126f3387832636ff00decb5ea2f4`）＋ `dist\InkTeach-Setup-11.4.6.exe`（10.0 MB，10,503,667 字节，SHA256 `4da354e77e6e20e09a6b1c1926ba2836edc407dc442b84ae87b308dba31b7b28`）
- 真实插件：门禁包 `plugins\`（`pdfium.dll` 来自本版全量包；AI 与公式引擎沿用内置原生 D2D；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.4.5-2026-12-31.md` 记录 **1.19 ms**
- 前置门禁：`tools/check-all.ps1` 发布前手工执行 **PASS（6/6，0 new warnings，structure baseline holds：76 large files / 22 wide fields，20s）**；发布脚本内复跑 **PASS（6/6，0 new warnings，25s）**

> 说明：本次正式发版**未传 `-SkipChecks`**、**未传 `-KeepDistTemp`**，`release.ps1` 经 `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，一次全过。新增 [PptHostProbe.cs](../../../src/InkEngine/Ppt/PptHostProbe.cs) 的 `CoDecodeProxy` / `AccessibleObjectFromWindow` 在 AOT 正式包与门禁包编译中无裁剪/封送报错。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.19
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 16 |
| fps（书写出帧稳态） | 119.6～120.3（脚本展示最近 8 条：119.8 / 120.3 / 120.0 / 120.0 / 120.0 / 120.0 / 119.9 / 120.1） |
| 记录 平均 | **1.29 ms** |
| 记录 最大 | 2.89 ms |
| 总帧 平均 | 1.66 ms |
| 总帧 最大 | 3.35 ms |
| 相对基线 1.19 ms | **1.09 倍**（门禁 ≤ 1.5 倍） |

- 判定：记录平均 1.29 ms（参考线 8.0 ms）、总帧平均 1.66 ms（参考线 20.0 ms），相对基线 1.09 倍，**PASS**。
- 原始日志：`C:\Users\LHL-XZX\AppData\Local\Temp\perf-gate-b5a5730c.out`（临时目录）。

## 上屏延迟门禁（PASS）

- 发布脚本以 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate` 测得 **PASS**（exit=0，门禁 ≤ 3 个刷新周期；发布脚本 stdout 仅回显“上屏延迟门禁：PASS”，未回显具体 ms/帧行）。
- 同步 `latency-gate` 实测 `Present→屏幕亮` 为 **9.66 ms**（120Hz 刷新周期 8.33 ms ≈ **1.16 帧**，仍远低于 3 个刷新周期门槛）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数据 |
| --- | ---: |
| 合计中位 | **1.03 ms** |
| 合计均值 | 1.62 ms |
| P99 | **8.61 ms** |
| 输入→收到消息 | 0.16 ms |
| Present→屏幕亮 | 9.66 ms |
| 样本总数 | **1368**（门禁 ≥ 100） |

- `--latbench` 用时 26.1s 完成，报告写入 `reports\latency-gate\latency-2027-01-01.md`（已忽略目录）。
- 相对 11.4.5（中位 1.06 ms / 均值 1.88 ms / P99 8.55 ms / Present→屏幕亮 17.46 ms / 样本 1358）：中位 **0.97 倍**、均值 **0.86 倍**、P99 **1.01 倍**、样本数 1368（仍远高于 ≥100 门槛）；`Present→屏幕亮` 9.66 ms，较上版 17.46 ms 明显下降，约 1.16 帧，低于 3 个刷新周期门槛。本次 `latency-gate.ps1` 未传 `-BaselineFile`，脚本按样本数 ≥100 判定 PASS。

结论：性能、上屏延迟与书写延迟三项门禁全部 **PASS**。
