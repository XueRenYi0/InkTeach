# InkTeach 11.4.9 性能门禁记录（2027-01-02）

- 被测：AOT 门禁包（含自检代码；版本 `11.4.9+fd9c8a939ea8c8ddc0fa24be86258149988116a9`）
- 发布产物：`dist\InkTeach-11.4.9-win-x64.zip`（11.87 MB，12,448,177 字节，SHA256 `cac396a15f227a48748dfc52ad69ca88ae62c179f94303630d678261aec87157`）＋ `dist\InkTeach-Setup-11.4.9.exe`（10.52 MB，11,026,900 字节，SHA256 `cb817c302d2626788ab4c63945fee20ea4ca831f92b0d8afc80d22b7d82c594c`）
- 真实插件：perf-gate 确认有真实 `pdfium.dll`（脚本默认优先选用已安装目录 `C:\Users\LHL-XZX\AppData\Local\Programs\InkTeach\plugins\pdfium\pdfium.dll`；门禁包内也带本版全量包解出的 `plugins\pdfium\pdfium.dll`）；AI 与公式引擎沿用内置原生 D2D
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440（本次实测书写出帧稳态约 119.9～120.1 fps）
- 基线：`perf-11.4.8-2027-01-02.md` 记录 **1.26 ms**
- 前置门禁：`tools/check-all.ps1` 发布前手工执行 **PASS（6/6，0 new warnings，structure baseline holds：76 large files / 22 wide fields，40s）**

> 说明：本次按施工单执行 `tools\release.ps1 -Notes dist\release-notes-11.4.9.md -SkipChecks`（未传 `-KeepDistTemp`；步骤 1 已手工跑过 `check-all.ps1`）。`publish.ps1` 的 `-SkipChecks` 同时会跳过性能 / 上屏 / 书写延迟三项门禁（见 `publish.ps1` 第 673 行），且 `release.ps1` Step 7 会清理门禁包；因此在正式产物发布完成后，按 `publish.ps1` 相同 AOT 参数（`IncludeSelfTests=true`、`PublishAot=true`、同套裁剪参数、先清 `src\InkTeach\obj|bin` 与关闭 build server）重建临时门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe`，并从本版全量 zip 解出 `plugins\pdfium\` 放入门禁包，补跑三项门禁，全部 PASS；临时门禁包随后已删除，`dist\` 仍只保留两件正式产物。另：`4a6009be` 误删了 `tools/release.ps1` 的 UTF-8 BOM，Windows PowerShell 5.1 直接执行会解析中文报错，发版前已用单独提交 `2efe6438` 恢复 BOM（未改动脚本逻辑）。以下数据为补跑实测结果。

## 性能门禁（PASS）

等价命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\perf-gate.ps1 `
    -Exe dist\InkTeach-gate-win-x64\InkTeach.exe -Seconds 30 -Baseline 1.26
```

| 指标 | 实测值（30s） |
| --- | ---: |
| 采到 fps 行数 | 16 |
| fps（书写出帧稳态） | 119.9～120.1（脚本展示最近 8 条：119.9 / 120.0 / 119.9 / 119.9 / 120.1 / 120.0 / 120.0 / 120.1） |
| 记录 平均 | **1.13 ms** |
| 记录 最大 | 1.96 ms |
| 总帧 平均 | 1.42 ms |
| 总帧 最大 | 2.30 ms |
| 相对基线 1.26 ms | **0.90 倍**（门禁 ≤ 1.5 倍） |

- 判定：记录平均 1.13 ms（参考线 8.0 ms）、总帧平均 1.42 ms（参考线 20.0 ms），相对基线 0.90 倍，**PASS**。
- 原始日志：`C:\Users\LHL-XZX\AppData\Local\Temp\perf-gate-bab41b2a.out`（临时目录）。

## 上屏延迟门禁（PASS）

- 门禁执行 `dist\InkTeach-gate-win-x64\InkTeach.exe --photongate`，exit=0，输出 `photongate: 10.48ms / 1.26 帧 / 0 项失败`。
- 统计：抓取 31 次变色；现场刷新周期 8.33 ms；`Present 返回 → 屏幕变色` 均值 **10.48 ms**、中位 10.60 ms、P90 10.89 ms、P95 10.98 ms、P99 11.05 ms、最大 11.05 ms、标准差 0.47 ms。
- 折算 **1.26 个刷新周期**（门槛 ≤ 3 个刷新周期），**PASS**。

## 书写延迟门禁（PASS）

`tools\latency-gate.ps1 -Exe dist\InkTeach-gate-win-x64\InkTeach.exe`：

| 指标 | 数据 |
| --- | ---: |
| 合计中位 | **0.84 ms** |
| 合计均值 | 1.46 ms |
| P99 | **8.41 ms** |
| 输入→收到消息 | 0.12 ms |
| Present→屏幕亮 | 10.16 ms |
| 样本总数 | **1356**（门禁 ≥ 100） |

- `--latbench` 用时 26.0s 完成，报告写入 `reports\latency-gate\latency-2027-01-02.md`（已忽略目录）。
- 相对 11.4.8（中位 0.85 ms / 均值 1.65 ms / P99 9.86 ms / Present→屏幕亮 9.9 ms / 样本 1346）：中位 **0.99 倍**、均值 **0.88 倍**、P99 **0.85 倍**、Present→屏幕亮 **1.03 倍**、样本数 1356（仍远高于 ≥100 门槛）；本次 `latency-gate.ps1` 未传 `-BaselineFile`，脚本按样本数 ≥100 判定 PASS。

结论：性能、上屏延迟与书写延迟三项门禁全部 **PASS**。
