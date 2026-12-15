# 发版对账清单（v10.6.0 → c243b4e，2026-12-15）

> 规矩：**发新版前逐项核对**——代码行为变了的，对应 MD 文档必须先同步（见 记录归档\优化记录\发版历史.md 顶部），对完再打包。

## 区间提交（5 条）

- c243b4e fix(10.6.1): 课堂实测修整（定格/翻页条/PPT 懒加载/PDF 页外墨迹）
- 60f7690 revert: 去掉下压强制贴边，保留色带常开清理
- 1fca003 feat: 下压贴边收起，删除色带常开死选项
- d8931e9 fix: 更新多源取最高版本，图形卡图标缩到 44x38
- b22664c docs: 10.6.0 全模式定格发布结果

## 代码改动（39 个文件）→ 建议逐项核对以下文档

### src/InkEngine/Input*（1 个文件）
- `src/InkEngine/Input/Engine.Capture.cs`
  → **核对**：记录归档/调研-压感数据与墨迹预测.md；记录归档/调研-输入栈与RTS可行性.md

### src/InkEngine/Rendering*（3 个文件）
- `src/InkEngine/Rendering/Engine.UiBridge.cs`
- `src/InkEngine/Rendering/Overlay.Readout.cs`
- `src/InkEngine/Rendering/Ui.cs`
  → **核对**：记录归档/调研-系统墨迹两条路线-委托轨迹与桌面宿主.md；记录归档/实测-委托墨迹轨迹-2026-10-11.md

### src/InkEngine/Shapes*（1 个文件）
- `src/InkEngine/Shapes/Engine.ShapeTools.cs`
  → **核对**：记录归档/计划-图形工具.md；记录归档/优化记录/发版历史.md

### src/InkEngine*（20 个文件）
- `src/InkEngine/Core/Engine.Host.cs`
- `src/InkEngine/Core/Engine.cs`
- `src/InkEngine/Core/Model.InkDocument.cs`
- `src/InkEngine/Doc/DocImport.Pan.cs`
- `src/InkEngine/Doc/DocImport.cs`
- `src/InkEngine/Export/PdfExport.Bleed.cs`
- `src/InkEngine/Export/PdfExport.cs`
- `src/InkEngine/Input/Engine.Capture.cs`
- `src/InkEngine/Platform/Engine.Keyboard.cs`
- `src/InkEngine/Platform/Engine.Update.cs`
- `src/InkEngine/Platform/Update.cs`
- `src/InkEngine/Platform/UpdateProbe.cs`
- `src/InkEngine/Ppt/PageEdge.cs`
- `src/InkEngine/Ppt/PageEdgeBar.cs`
- `src/InkEngine/Ppt/Ppt.cs`
- `src/InkEngine/Ppt/PptLink.cs`
- `src/InkEngine/Rendering/Engine.UiBridge.cs`
- `src/InkEngine/Rendering/Overlay.Readout.cs`
- `src/InkEngine/Rendering/Ui.cs`
- `src/InkEngine/Shapes/Engine.ShapeTools.cs`
  → **核对**：记录归档/延时-实测与优化.md；记录归档/对标-微软墨迹栈与我们的架构.md；记录归档/优化记录/发版历史.md

### src/InkTeach*（6 个文件）
- `src/InkTeach/Host/App.Modes.Ui.cs`
- `src/InkTeach/InkTeach.csproj`
- `src/InkTeach/SelfTests/E2E/FreezeTest.cs`
- `src/InkTeach/SelfTests/E2E/LibraryShow.cs`
- `src/InkTeach/SelfTests/E2E/PdfExportTest.cs`
- `src/InkTeach/SelfTests/E2E/PptStorage.cs`
  → **核对**：README.md（使用说明 / 快捷键 / 数据目录）；记录归档/开发笔记.md

### src/InkUi*（4 个文件）
- `src/InkUi/Panels/FullUi.MorePanel.cs`
- `src/InkUi/Panels/FullUi.Settings.cs`
- `src/InkUi/Shell/FullUi.Interaction.cs`
- `src/InkUi/Shell/FullUi.cs`
  → **核对**：README.md（界面 / 设置页）；记录归档/开发笔记.md

### 其他
- `src/InkLocalization/Locales/de/core.json`
- `src/InkLocalization/Locales/en/core.json`
- `src/InkLocalization/Locales/es/core.json`
- `src/InkLocalization/Locales/fr/core.json`
- `src/InkLocalization/Locales/it/core.json`
- `src/InkLocalization/Locales/ja/core.json`
- `src/InkLocalization/Locales/ko/core.json`
- `src/InkLocalization/Locales/pt-BR/core.json`
- `src/InkLocalization/Locales/ru/core.json`

## 文档改动（8 份）

- `README.md`
- `docs/feature-specs.md`
- `docs/module-map.md`
- `docs/section-map.md`
- `docs/tree-map.md`
- `reports/release-10.6.0-checklist.md`
- `记录归档/10.5.4-定格与发布收口计划.md`
- `记录归档/研究-更新先升中间版本与图形卡图标-2026-12-14.md`

## 其他文件改动（1 个）

- `docs/release.json`

## ⚠ 未提交改动（77 项）—— 发布前确认要不要一并提交

- ` M docs/index.html`
- ` M docs/release.json`
- ` M docs/sitemap.xml`
- `?? reports/-1051-aot.txt`
- `?? reports/-1051-aot.txt.err`
- `?? reports/aot-case.txt`
- `?? reports/aot-case.txt.err`
- `?? reports/aot-final.txt`
- `?? reports/aot-final.txt.err`
- `?? reports/aot-inspect-v1.txt`
- `?? reports/aot-inspect-v1.txt.err`
- `?? reports/aot-pdfreal-v2.txt`
- `?? reports/aot-pdfreal-v2.txt.err`
- `?? reports/doctest-1051-aot.txt`
- `?? reports/doctest-1051-aot.txt.err`
- `?? reports/doctest-1051.txt`
- `?? reports/doctest-1051.txt.err`
- `?? reports/doctest-1051b.txt`
- `?? reports/doctest-1051b.txt.err`
- `?? reports/freezetest-restore.txt`
