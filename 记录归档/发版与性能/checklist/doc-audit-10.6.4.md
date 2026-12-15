# 发版对账清单（v10.6.3 → 61127f9，2026-12-15）

> 规矩：**发新版前逐项核对**——代码行为变了的，对应 MD 文档必须先同步（见 记录归档\优化记录\发版历史.md 顶部），对完再打包。

## 区间提交（1 条）

- 61127f9 fix(10.6.4): PDF 椤靛澧ㄨ抗鍥炵紪/澶嶅鍑轰慨澶嶏紙manifest v3 鍏煎锛?367dcaa docs: 10.6.3 鍙戝竷缁撴灉銆佹€ц兘涓庢鏌ュ崟锛堝苟鎶婃敞閲婃棩鏈熸牎鍒?2026-12-15锛?

## 代码改动（13 个文件）→ 建议逐项核对以下文档

### src/InkEngine/Rendering*（1 个文件）
- `src/InkEngine/Rendering/Overlay.cs`
  → **核对**：记录归档/调研-系统墨迹两条路线-委托轨迹与桌面宿主.md；记录归档/实测-委托墨迹轨迹-2026-10-11.md

### src/InkEngine*（8 个文件）
- `src/InkEngine/Core/Engine.Host.cs`
- `src/InkEngine/Core/Engine.cs`
- `src/InkEngine/Export/PdfCleanBase.cs`
- `src/InkEngine/Export/PdfExport.Bleed.cs`
- `src/InkEngine/Export/PdfExport.Vector.cs`
- `src/InkEngine/Export/PdfExport.cs`
- `src/InkEngine/Export/PdfNotePackage.cs`
- `src/InkEngine/Rendering/Overlay.cs`
  → **核对**：记录归档/延时-实测与优化.md；记录归档/对标-微软墨迹栈与我们的架构.md；记录归档/优化记录/发版历史.md

### src/InkTeach*（4 个文件）
- `src/InkTeach/InkTeach.csproj`
- `src/InkTeach/SelfTests/E2E/PanelAndKeys.cs`
- `src/InkTeach/SelfTests/E2E/PdfExportTest.Extra.cs`
- `src/InkTeach/SelfTests/E2E/PdfExportTest.cs`
  → **核对**：README.md（使用说明 / 快捷键 / 数据目录）；记录归档/开发笔记.md

### src/InkUi*（1 个文件）
- `src/InkUi/Panels/FullUi.Settings.cs`
  → **核对**：README.md（界面 / 设置页）；记录归档/开发笔记.md

## 文档改动（7 份）

- `docs/feature-specs.md`
- `docs/section-map.md`
- `docs/tree-map.md`
- `璁板綍褰掓。/鍙戠増涓庢€ц兘/checklist/doc-audit-10.6.3.md`
- `璁板綍褰掓。/鍙戠増涓庢€ц兘/checklist/release-10.6.3-checklist.md`
- `璁板綍褰掓。/鍙戠増涓庢€ц兘/perf/perf-10.6.3-2026-12-15.md`
- `璁板綍褰掓。/鍙戠増涓庢€ц兘/release-notes/release-notes-10.6.4.md`
