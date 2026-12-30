# InkTeach 11.4.1 性能门禁记录（2026-12-31）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.1+16abe9aed5f3977edf44d03db6650df872f5de37`）
- 发布产物：`dist\InkTeach-11.4.1-win-x64.zip`（11.1 MB，11,637,416 字节，SHA256 `039510BD2E44DB061267AE7A0BBEADAC85AA91F7E4C9816FE5551602CF6C618E`）＋ `dist\InkTeach-Setup-11.4.1.exe`（10.0 MB，10,480,762 字节，SHA256 `59E4AAC6E8BEAB5929B09B7F47241364CA591895AA34F629F7E00417C1C52671`）
- 真实插件：门禁包 `plugins\`（`pdfium` 来自本版全量包；AI 与公式引擎沿用 11.4.0 内置原生 D2D；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.4.0-2026-12-30.md` 记录 **1.00 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds：76 large files，22 wide fields）**（发布前手动跑 43s，发布脚本内复跑 42s）

> 说明：本次正式发版**未传 `-SkipChecks`**，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，全部 PASS。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.00
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 16 |
| fps（书写出帧稳态） | 119.7–120.1（首条书写出帧 120.1） |
| 记录 平均 | **1.23 ms** |
| 记录 最大 | 2.28 ms |
| 总帧 平均 | 1.58 ms |
| 总帧 最大 | 2.81 ms |
| 相对基线 1.00 ms | **1.23 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0，门槛 ≤ 3 个刷新周期）。
- 同步 `latency-gate` 实测 `Present→屏幕亮`：**9.57 ms**（120Hz 刷新周期 8.33 ms ≈ **1.15 帧**）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.92 ms** |
| 合计均值 | 1.72 ms |
| P99 | **8.52 ms** |
| 输入→收到消息 | 0.15 ms |
| Present→屏幕亮 | 9.57 ms |
| 样本总数 | **1380**（门槛 ≥ 100） |

- `--latbench` 用时 26.0s 完成，报告写到 `reports\latency-gate\latency-2026-12-31.md`（已忽略目录）。
- 相对 11.4.0（中位 0.93 ms / P99 9.27 ms / Present→屏幕亮 15.76 ms）：中位 **0.99 倍**、P99 **0.92 倍**，均优于基线。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
