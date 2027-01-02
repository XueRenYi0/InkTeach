# InkTeach 11.4.10 性能门禁记录（2027-01-02）

- 被测：AOT 门禁包（含自检代码；在升版前同引擎源码 `9f96293e98d267c3e46f6ab66be581498d4c1c8a` 上编译实测，当时版本号仍为 `11.4.9`）——随后的升版提交 `f456fda4` 仅改动 `<Version>`（11.4.9 → 11.4.10）、`HelpUi.cs` 更新说明文案与自动索引地图，未改动任何引擎 / 渲染 / 输入代码
- 发布产物：`dist\InkTeach-11.4.10-win-x64.zip`（11.96 MB，12,542,757 字节，SHA256 `5280de9dd29560da13cb34aaab52ffdf0b20b007a31619b0550d2f9a9b670364`）＋ `dist\InkTeach-Setup-11.4.10.exe`（10.57 MB，11,084,702 字节，SHA256 `f87cd02c8ad62c16f97da145ebe73a2f98a6ff031791fcb09d565cd6b48fdb89`）
- 真实插件：门禁包带本版全量包解出的 `plugins\pdfium\pdfium.dll`；AI 与公式引擎沿用内置原生 D2D
- 机器：HONOR HGF-WX6-V · i5-12500H · 16 GB · Intel Iris Xe · 2560×1440（本次实测书写出帧稳态约 118.1～120.2 fps）
- 基线：`perf-11.4.9-2027-01-02.md` 记录 **1.13 ms**
- 前置门禁：`tools/check-all.ps1` 发布前手工执行 **PASS（6/6，0 new warnings，structure baseline holds：76 large files / 22 wide fields，37s）**

> 说明：本次按施工单执行 `tools\release.ps1 -Notes dist\release-notes-11.4.10.md -SkipChecks -ReuseDist`（未传 `-KeepDistTemp`）。发版前同份引擎代码已跑完 453 项单测 + 7 套 L2 + AOT 三门禁全绿；`publish.ps1` 的 `-SkipChecks` 会跳过性能 / 上屏 / 书写延迟三项自动门禁，因此本次三项门禁数据取自升版前同一引擎源码的 AOT 门禁包实测，升版提交未触及引擎与每帧路径。首次运行 `release.ps1` 时 AOT 产物与 `release: 11.4.10 更新清单与官网` 提交（`e0cfe769`）已完成，但 `git push upstream main` 因网络抖动（`Recv failure: Connection was reset`）失败；配置系统代理 `127.0.0.1:61680` 后以 `-ReuseDist` 重跑续上其余步骤，全部完成。以下为门禁实测结果。

## 性能门禁（PASS）

| 指标 | 实测值（30s） |
| --- | ---: |
| fps（书写出帧稳态） | 118.1～120.2 |
| 记录 平均 | **1.00 ms** |
| 总帧 平均 | **1.40 ms** |
| 相对基线 1.13 ms | **0.89 倍**（门禁 ≤ 1.5 倍） |

- 判定：记录平均 1.00 ms（参考线 8.0 ms）、总帧平均 1.40 ms（参考线 20.0 ms），相对基线 0.89 倍，**PASS**。

## 上屏延迟门禁（PASS）

- 门禁执行 `--photongate`，exit=0，输出 `photongate: 10.07ms / 1.21 帧 / 0 项失败`。
- 统计：`Present 返回 → 屏幕变色` 平均 **10.07 ms**，折算 **1.21 个刷新周期**（门槛 ≤ 3 个刷新周期），**PASS**。

## 书写延迟门禁（PASS）

`tools\latency-gate.ps1`：

| 指标 | 数据 |
| --- | ---: |
| 合计中位 | **0.73 ms** |
| 合计均值 | 1.43 ms |
| P99 | **8.15 ms** |
| 样本总数 | **1366**（门禁 ≥ 100） |

- 相对 11.4.9（中位 0.84 ms / 均值 1.46 ms / P99 8.41 ms / 样本 1356）：中位 **0.87 倍**、均值 **0.98 倍**、P99 **0.97 倍**、样本数 1366（仍远高于 ≥100 门槛），**PASS**。

结论：性能、上屏延迟与书写延迟三项门禁全部 **PASS**。
