# 发版对账清单（v10.6.2 → 43b8ec1，2026-12-15）

> 规矩：**发新版前逐项核对**——代码行为变了的，对应 MD 文档必须先同步（见 记录归档\优化记录\发版历史.md 顶部），对完再打包。

## 区间提交（3 条）

- 43b8ec1 fix(10.6.3): 设置合并数据与隐私/撤定格动作行，InkTrail 默认开 + 版本号
- 9f32b24 feat: 设置合并数据与隐私/撤定格动作行，InkTrail 默认开并自动降级
- d6395b0 docs: 10.6.2 发布结果、性能与检查单

## 代码改动（23 个文件）→ 建议逐项核对以下文档

### src/InkEngine/Rendering*（2 个文件）
- `src/InkEngine/Rendering/Engine.UiBridge.cs`
- `src/InkEngine/Rendering/Overlay.cs`
  → **核对**：记录归档/调研-系统墨迹两条路线-委托轨迹与桌面宿主.md；记录归档/实测-委托墨迹轨迹-2026-10-11.md

### src/InkEngine*（6 个文件）
- `src/InkEngine/Core/Engine.Host.cs`
- `src/InkEngine/Core/Engine.cs`
- `src/InkEngine/Platform/DiagLog.cs`
- `src/InkEngine/Platform/KeyBindings.cs`
- `src/InkEngine/Rendering/Engine.UiBridge.cs`
- `src/InkEngine/Rendering/Overlay.cs`
  → **核对**：记录归档/延时-实测与优化.md；记录归档/对标-微软墨迹栈与我们的架构.md；记录归档/优化记录/发版历史.md

### src/InkTeach*（4 个文件）
- `src/InkTeach/Host/App.cs`
- `src/InkTeach/InkTeach.csproj`
- `src/InkTeach/SelfTests/E2E/PanelAndKeys.cs`
- `src/InkTeach/SelfTests/E2E/SettingsAudit.cs`
  → **核对**：README.md（使用说明 / 快捷键 / 数据目录）；记录归档/开发笔记.md

### src/InkUi*（4 个文件）
- `src/InkUi/Panels/FullUi.Settings.cs`
- `src/InkUi/Panels/HelpUi.cs`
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

- `docs/architecture.md`
- `docs/feature-specs.md`
- `docs/section-map.md`
- `docs/tree-map.md`
- `记录归档/发版与性能/checklist/doc-audit-10.6.2.md`
- `记录归档/发版与性能/checklist/release-10.6.2-checklist.md`
- `记录归档/发版与性能/perf/perf-10.6.2-2026-12-15.md`
- `记录归档/发版与性能/release-notes/release-notes-10.6.3.md`

## 其他文件改动（14 个）

- `docs/download.html`
- `docs/i18n/de.js`
- `docs/i18n/en.js`
- `docs/i18n/es.js`
- `docs/i18n/fr.js`
- `docs/i18n/it.js`
- `docs/i18n/ja.js`
- `docs/i18n/ko.js`
- `docs/i18n/pt-BR.js`
- `docs/i18n/ru.js`
- `docs/i18n/zh-CN.js`
- `docs/index.html`
- `docs/privacy.html`
- `docs/release.json`
