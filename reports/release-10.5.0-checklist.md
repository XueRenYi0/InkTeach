# InkTeach 10.5.0 发布检查单

日期：2026-12-14  
版本：`10.5.0`（`src/InkTeach/InkTeach.csproj`）  
主题：带批注导出 PDF（矢量页 + 可回编单文件）；PDF 插件形态不变

## 1. 产物

| 产物 | 路径 | 大小 |
| --- | --- | ---: |
| AOT 精简目录 | `dist/InkTeach-10.5.0-win-x64/` | 12.9 MB |
| 精简 zip | `dist/InkTeach-10.5.0-win-x64.zip` | 6.49 MB |
| 精简安装包 | `dist/InkTeach-Setup-10.5.0.exe` | 6.6 MB |
| AOT 全量目录 | `dist/InkTeach-10.5.0-full-win-x64/` | 33.6 MB |
| 全量 zip | `dist/InkTeach-10.5.0-full-win-x64.zip` | 16.0 MB |
| 全量安装包 | `dist/InkTeach-Setup-10.5.0-full.exe` | 13.4 MB |
| 更新清单 | `update.json` / `dist/update.json` | — |
| 发版说明 | `dist/release-notes-10.5.0.md` | — |

`InkTeach.exe`：**12.62 MB**（10.4.1 为 11.83 MB；PDFsharp 精确 6.2.4 约 +0.8 MB）。  
精简 zip SHA-256：`a17e19066e1634c6d16e491697470d3a7d17c28af9628085bf7280988bf5ab7c`（与 `update.json` 一致）。  
`dist/InkTeach-gate-win-x64` 是带自检代码的门禁包，**不要发给用户**。

## 2. 功能自检

| 项 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS**（build 0 新告警 / tree / section / module / headers / structure） |
| `--unittest` | **83 / 0** |
| `--doctest` | **195 / 0**（文档菜单已更新为 PDF 六项） |
| `--notetest` | **23 / 0** |
| `--pdftest` | **19 / 0**（A 可见 / B 回编 / 页范围 / 附件丢失退 A / 侧车优先 / 矢量路径 / 拒绝覆盖源 PDF） |
| `--ppttest` | **193 / 2**（两项均为既有“聚焦双指捏合触摸注入未收到触点”，与 PDF 无关） |
| 全量 47 项 | **34 PASS / 1 FAIL（即上面 ppttest）/ 12 SKIP**；基线 `37/1/1`，失败仍是同一项触摸注入 |
| `--iotest` | PASS（在 47 项里） |
| `--pdftest`（AOT 门禁包） | **19 / 0**，确认 NativeAOT 下 PDFsharp 可用 |

## 3. 性能与延迟门禁

| 项 | 结果 | 判据 |
| --- | ---: | --- |
| 记录均值 | **0.90 ms** | ≤ 0.81 × 1.5 → **1.11 倍 PASS** |
| 总帧均值 | **1.22 ms** | ≤ 20 ms PASS |
| 上屏延迟 | **15.25 ms / 1.83 周期** | ≤ 3 周期 PASS |
| 书写延迟（样本） | **0 样本（无效）** | 需 ≥100 样本 |

**书写延迟门禁未通过/无效**：本机 AOT 门禁包的合成鼠标 `SendInput` 返回 1 但系统光标不动；
同一份源码的 JIT 构建能采到 204/180/205/761 条样本。判断为本机 AOT 合成输入环境问题，
不是 PDF 导出路径；发布前需在真实交互桌面重跑 `tools/latency-gate.ps1`。

完整记录：`reports/perf/perf-10.5.0-2026-12-14.md`。

## 4. PDF 导出能力

- 文档模式 ☰ → **导出批注 PDF**（仅 PDF 文档显示；图片文档不显示）。
- 范围：全部 / 当前页 / 自定义起止页；清晰度：200 DPI（默认）/ 300 DPI。
- 原 PDF 页克隆为矢量；自由笔迹（含压感、笔锋、荧光笔）写矢量路径；
  图片/文本/AI 图卡/虚线走透明高DPI层。
- 同一 PDF 内嵌 `inkteach.manifest.json` + `inkteach.notes.inkb`；回读校验页数/页尺寸/切片，
  失败自动按 A 版打开。
- 回编后的修改默认保存本机侧车；第三方另存丢附件时仍能看到墨迹，但不可编辑。
- `pdfium` 插件不变、不需要单独更新；PDF 导出代码在主程序。
- 真实 22 页高考卷 300 DPI 出图：`reports/pdf-export-visual-10.5.0.png`（红压感笔 / 黄荧光笔 / 蓝普通线）。

## 5. 已知问题

1. 深色护眼开启时导出会被拒绝，会提示先关闭（浅色墨迹在白纸上不可见）。
2. PDFsharp 6.2.4 精确钉版本；**禁止升级到 6.5+（AGPL/商业许可）**。
3. 全量版不再在 exe 同目录重复放 `pdfium.dll`，只保留 `plugins\pdfium\pdfium.dll`（省 7.5 MB）。
4. 书写延迟门禁的 AOT 合成输入问题见第 3 节。
