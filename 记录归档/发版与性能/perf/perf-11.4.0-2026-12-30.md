# InkTeach 11.4.0 性能门禁记录（2026-12-30）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.0+bc333da245bababa457801c909937c8ceab65370`）
- 发布产物：`dist\InkTeach-11.4.0-win-x64.zip`（11.1 MB，11,613,824 字节，SHA256 `5563BE8D503146D67695CB1E0FE831A7B99152B6867878DF4B681CB4F2E1733B`）＋ `dist\InkTeach-Setup-11.4.0.exe`（10.0 MB，10,471,163 字节，SHA256 `884C3CB348EDA7F4843EBD3DC62A287D4D9E9AB8DECD68CE4162EC7BA55C76D3`）
- 体积变化（相对 11.3.3）：绿色版目录 35.7 MB → **22.3 MB（-13.4 MB）**，压缩包 17.0 MB → **11.1 MB（-34.7%）**，安装包 14.1 MB → **10.0 MB（-29.1%）**（移除 `InkPlugin.Ai.exe` + `libSkiaSharp.dll`）
- 真实插件：门禁包 `plugins\`（`pdfium` 来自本版全量包；AI 与公式引擎已内置主程序原生 D2D；perf-gate 确认有真实 `pdfium.dll`）
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440 @ 120Hz
- 基线：`perf-11.3.3-2026-12-30.md` 记录 **1.30 ms**
- 前置门禁：`tools/check-all.ps1` **PASS（6/6，0 new warnings，structure baseline holds）**（发布前手动跑 25s，发布脚本内复跑 67s）

> 说明：本次正式发版**未传 `-SkipChecks`**，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并把全量包的真实 `plugins\` 复制进门禁包，随后自动执行 `perf-gate.ps1`、`--photongate`、`latency-gate.ps1` 三项门禁，全部 PASS。

## 性能门禁（PASS）

`publish.ps1` 自动执行（等价命令）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.30
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 18 |
| fps（书写出帧稳态） | 119.5–120.1（首条书写出帧 120.0） |
| 记录 平均 | **1.00 ms** |
| 记录 最大 | 1.55 ms |
| 总帧 平均 | 1.40 ms |
| 总帧 最大 | 1.99 ms |
| 相对基线 1.30 ms | **0.77 倍**（门槛 ≤ 1.5 倍） |

## 上屏延迟门禁（PASS）

- 发布脚本内 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`：**PASS**（exit=0，门槛 ≤ 3 个刷新周期）。

## 书写延迟门禁（PASS）

`publish.ps1` 自动执行 `tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数值 |
| --- | ---: |
| 合计中位 | **0.93 ms** |
| 合计均值 | 1.63 ms |
| P99 | **9.27 ms** |
| 输入→收到消息 | 0.17 ms |
| Present→屏幕亮 | 15.76 ms |
| 样本总数 | **1382**（门槛 ≥ 100） |

- `--latbench` 用时 26.5s 完成，报告写到 `reports\latency-gate\latency-2026-12-30.md`（已忽略目录）。
- 相对 11.3.3（中位 0.97 ms / 均值 1.87 ms）：中位 **0.96 倍**、均值 **0.87 倍**，均优于基线。

结论：性能、上屏延迟与书写延迟三项门禁全部 PASS。
