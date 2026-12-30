# InkTeach 11.3.3 性能门禁记录（2026-12-30）

- 被测：AOT 门禁包（含自检代码；版本 `11.3.3+70650dc1af042f8c1708f60a5e9a59c0680d2442`）
- 发布产物：`dist\InkTeach-11.3.3-win-x64.zip`（17.0 MB，17,825,054 字节，SHA256 `E0A6F4244B2745689993CE764738C1375AB8BE94E7F79D21AAE214BC685770CF`）＋ `dist\InkTeach-Setup-11.3.3.exe`（14.1 MB，14,756,380 字节，SHA256 `0231A9A7E70D7893680008BE2289E6A2E05BFFE485D67C32C0383A2EB6A561AF`）
- 真实插件：门禁包 `plugins\`（pdfium + ai，来自本版全量包；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.3.2-2026-12-30.md` 记录 **1.20 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds）**（发布前手动跑 16s，发布脚本内复跑 38s）

> 说明：本次正式发版**未传 `-SkipChecks`**，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，全部 PASS。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.20
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 17 |
| fps（书写出帧稳态） | 119.7–120.2（首条书写出帧 119.9） |
| 记录 平均 | **1.30 ms** |
| 记录 最大 | 2.86 ms |
| 总帧 平均 | 1.69 ms |
| 总帧 最大 | 3.25 ms |
| 相对基线 1.20 ms | **1.08 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0，门槛 ≤ 3 个刷新周期）。
- 同步 `latency-gate` 实测 `Present→屏幕亮`：**10.29 ms**（120Hz 交换链刷新周期 8.33 ms ≈ **1.24 帧**）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.97 ms** |
| 合计均值 | 1.87 ms |
| P99 | **8.49 ms** |
| 输入→收到消息 | 0.15 ms |
| Present→屏幕亮 | 10.29 ms |
| 样本总数 | **1398**（门槛 ≥ 100） |

- `--latbench` 用时 26.1s 完成，报告写到 `reports\latency-gate\latency-2026-12-30.md`（已忽略目录）。
- 相对 11.3.2（中位 0.96 ms / P99 8.94 ms）：中位 **1.01 倍**，P99 **0.95 倍**，均在门槛内。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
