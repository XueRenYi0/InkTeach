# InkTeach 11.4.7 性能门禁记录（2027-01-01）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.7+9b40da381c52463ed8e423def87ab4897d23b17b`）
- 发布产物：`dist\InkTeach-11.4.7-win-x64.zip`（11.13 MB，11,668,140 字节，SHA256 `9ffe3d235e2616f3bbecd42db8a40af9c7bdcaccd7a3c8a5247a86c0070643a0`）＋ `dist\InkTeach-Setup-11.4.7.exe`（10.01 MB，10,500,752 字节，SHA256 `bac98f6b969d7bddfc84fd959bb44054335a69d8d2161a1c29fb3f0ee502ccdc`）
- 真实插件：门禁包 `plugins\`（`pdfium.dll` 来自本版全量包；AI 与公式引擎沿用内置原生 D2D；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440（本次实测书写出帧稳态约 90 fps）
- 基线：`perf-11.4.6-2027-01-01.md` 记录 **1.29 ms**
- 前置门禁：`tools/check-all.ps1` 发布前手工执行 **PASS（6/6，0 new warnings，structure baseline holds：76 large files / 22 wide fields，40s）**；发布脚本内复跑 **PASS（6/6，0 new warnings，24s）**

> 说明：本次正式发版**未传 `-SkipChecks`**、**未传 `-KeepDistTemp`**，`release.ps1` 经 `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，一次全过。本次形状识别改动（[ShapeRecognize.cs](../../../src/InkEngine/Shapes/ShapeRecognize.cs)）在 AOT 正式包与门禁包编译中无裁剪/封送报错。
>
> 首轮执行时任务指定的本地代理 `http://127.0.0.1:54896` 未监听（GitHub 推送失败），随后改用系统当前可用本地代理 `http://127.0.0.1:61680` 重跑同一命令（未加 `-SkipChecks` / `-KeepDistTemp`），以下数据为最终重跑结果。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.29
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 16 |
| fps（书写出帧稳态） | 90.0～90.1（脚本展示最近 8 条：90.1 / 90.1 / 90.0 / 90.0 / 90.1 / 90.1 / 90.1 / 90.0） |
| 记录 平均 | **1.25 ms** |
| 记录 最大 | 2.97 ms |
| 总帧 平均 | 1.55 ms |
| 总帧 最大 | 3.32 ms |
| 相对基线 1.29 ms | **0.97 倍**（门禁 ≤ 1.5 倍） |

- 判定：记录平均 1.25 ms（参考线 8.0 ms）、总帧平均 1.55 ms（参考线 20.0 ms），相对基线 0.97 倍，**PASS**。
- 原始日志：`C:\Users\LHL-XZX\AppData\Local\Temp\perf-gate-f974159f.out`（临时目录）。

## 上屏延迟门禁（PASS）

- 发布脚本以 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate` 测得 **PASS**（exit=0，门禁 ≤ 3 个刷新周期；发布脚本 stdout 仅回显“上屏延迟门禁：PASS”，未回显具体 ms/帧行）。
- 同步 `latency-gate` 实测 `Present→屏幕亮` 为 **14.3 ms**（仍远低于 3 个刷新周期门槛）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数据 |
| --- | ---: |
| 合计中位 | **0.79 ms** |
| 合计均值 | 1.5 ms |
| P99 | **11.09 ms** |
| 输入→收到消息 | 0.16 ms |
| Present→屏幕亮 | 14.3 ms |
| 样本总数 | **1328**（门禁 ≥ 100） |

- `--latbench` 用时 26.9s 完成，报告写入 `reports\latency-gate\latency-2027-01-01.md`（已忽略目录）。
- 相对 11.4.6（中位 1.03 ms / 均值 1.62 ms / P99 8.61 ms / Present→屏幕亮 9.66 ms / 样本 1368）：中位 **0.77 倍**、均值 **0.93 倍**、P99 **1.29 倍**、样本数 1328（仍远高于 ≥100 门槛）；本次 `latency-gate.ps1` 未传 `-BaselineFile`，脚本按样本数 ≥100 判定 PASS。

结论：性能、上屏延迟与书写延迟三项门禁全部 **PASS**。
