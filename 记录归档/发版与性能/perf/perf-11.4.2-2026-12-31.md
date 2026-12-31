# InkTeach 11.4.2 性能门禁记录（2026-12-31）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.2+c0e99cc84c4151e152d7104b97a4d3aa94cb168d`）
- 发布产物：`dist\InkTeach-11.4.2-win-x64.zip`（11.1 MB，11,641,064 字节，SHA256 `05958999436E5A096D499B979D824DAEFCA50E335CBDA0A6C05D76A5C7203FD8`）＋ `dist\InkTeach-Setup-11.4.2.exe`（10.0 MB，10,482,820 字节，SHA256 `1D04F55CE704D0EA758FE224D9D65A2F1368B5470981E416C5C455BE6C23585D`）
- 真实插件：门禁包 `plugins\`（`pdfium.dll` 来自本版全量包；AI 与公式引擎沿用 11.4.0 内置原生 D2D；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.4.1-2026-12-31.md` 记录 **1.23 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds：76 large files，22 wide fields）**（发布前手动跑 58s，发布脚本内复跑 123s）

> 说明：本次正式发版**未传 `-SkipChecks`**，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，全部 PASS。三项门禁 PASS 后首次推送 `upstream main` 因直连 GitHub 被重置连接（exit=128），改用系统代理（`HTTPS_PROXY`/`HTTP_PROXY=http://127.0.0.1:54896`）并以 `-ReuseDist` 续跑完成推送/tag/GitHub Release/GitCode/`dist\` 清理；续跑未重建产物，也未跳过任何检查。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.23
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 16 |
| fps（书写出帧稳态） | 118.0–120.2（展示的 8 条：119.9 / 120.0 / 119.9 / 119.6 / 118.0 / 120.2 / 120.0 / 119.7） |
| 记录 平均 | **1.21 ms** |
| 记录 最大 | 1.72 ms |
| 总帧 平均 | 1.56 ms |
| 总帧 最大 | 2.09 ms |
| 相对基线 1.23 ms | **0.98 倍**（门槛 ≤ 1.5 倍） |

- 判定：记录均值 1.21 ms（参考线 8.0 ms）、总帧均值 1.56 ms（参考线 20.0 ms），相对基线 0.98 倍，**PASS**。
- 原始日志：`C:\Users\LHL-XZX\AppData\Local\Temp\perf-gate-d2ed71d8.out`（临时目录）。

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0，门槛 ≤ 3 个刷新周期）。
- 同步 `latency-gate` 实测 `Present→屏幕亮`：**14.37 ms**（120Hz 刷新周期 8.33 ms ≈ **1.72 帧**）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **1 ms** |
| 合计均值 | 1.96 ms |
| P99 | **8.65 ms** |
| 输入→收到消息 | 0.16 ms |
| Present→屏幕亮 | 14.37 ms |
| 样本总数 | **1348**（门槛 ≥ 100） |

- `--latbench` 用时 26.7s 完成，报告写到 `reports\latency-gate\latency-2026-12-31.md`（已忽略目录）。
- 相对 11.4.1（中位 0.92 ms / 均值 1.72 ms / P99 8.52 ms / Present→屏幕亮 9.57 ms / 样本 1380）：中位 **1.09 倍**、P99 **1.02 倍**（均未超过 1.5 倍门槛）；本次 `latency-gate.ps1` 未传 `-BaselineFile`，脚本按样本数 ≥100 判定 PASS。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
