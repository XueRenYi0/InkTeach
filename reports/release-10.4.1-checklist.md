# InkTeach 10.4.1 发布检查单

日期：2026-12-13  
版本：`10.4.1`（`src/InkTeach/InkTeach.csproj`）  
主题：合并 10.4.0 ＋ 个人版聚焦入口 / 结束放映尾按钮 / 工具栏宫格排序与重置

## 1. 产物

| 产物 | 路径 | 大小 |
| --- | --- | ---: |
| AOT 全量目录 | `dist/InkTeach-10.4.1-full-win-x64/` | 32.8 MB |
| 全量离线 zip | `dist/InkTeach-10.4.1-full-win-x64.zip` | 15.6 MB |
| 全量安装包 | `dist/InkTeach-Setup-10.4.1-full.exe` | 13.0 MB |
| AOT 精简目录 | `dist/InkTeach-10.4.1-win-x64/` | 12.1 MB |
| 精简 zip | `dist/InkTeach-10.4.1-win-x64.zip` | 6.1 MB |
| 精简安装包 | `dist/InkTeach-Setup-10.4.1.exe` | 6.3 MB |
| 更新清单 | `update.json` / `dist/update.json` | — |
| 发版说明 | `dist/release-notes-10.4.1.md` | — |

`InkTeach.exe` 版本：`10.4.1.0`，AOT 单文件。  
精简 zip SHA-256：`fcf8c59504c7086c96fbae0f09906f4f71e07f3180f006899483c72ff86d9f74`
（与 `update.json` 一致）。  
`dist/InkTeach-gate-*` 是带自检代码的门禁包，**不要发给用户**。

## 2. 功能自检

| 项 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS**（build 0 新告警 / 4 个索引 / 结构基线） |
| `--unittest` | **82 / 0** |
| `--settingsaudit` | **53 / 0** |
| `--ppttest` | **194 项 PASS**（含 PPT 条聚焦、尾按钮结束放映） |
| `--paneltest` | **332 / 7**（7 项与 10.4.0 基线逐条相同：旧 48px 断言 2、撤销压暗 2、假文档 1、提示停留 1、拖边 1） |
| `--shapeaudittest` | **180 / 0** |
| `--polylinetest` | **12 / 0** |
| 离屏出图 | `reports/feature-shots-10.4.1-personal/`（PPT 条普通态 / 聚焦态、设置宫格） |

## 3. 性能与延迟门禁

| 项 | 全量版 | 精简版 | 判据 |
| --- | ---: | ---: | ---: |
| 记录均值 | **0.79 ms** | **0.82 ms** | ≤ 上一版 0.81 × 1.5 |
| 总帧均值 | 1.07 ms | 1.12 ms | ≤ 20 ms |
| 对比基线 | **0.97 倍** | **1.01 倍** | ≤ 1.5 倍 |
| 书写延迟中位 | **0.97 ms** | **0.94 ms** | 上一版 0.92 ms |
| 书写延迟 P99 | 8.36 ms | 8.43 ms | — |
| 样本数 | 1347 | 1342 | ≥ 100 |
| 上屏延迟 | PASS | PASS | 3 个刷新周期 |

完整记录：`reports/perf/perf-10.4.1-2026-12-13.md`。

## 4. 合并范围

- 10.4.0 全部功能：正多边形 / 折线、压感曲线、面积擦保护图形、触摸反馈圈、主栏 56 高。
- 个人版功能：PPT 翻页条聚焦、主栏外「结束放映」尾按钮、宫格全档位排序、极简档仅 5 格可拖、重置顺序、更多固定最后。
