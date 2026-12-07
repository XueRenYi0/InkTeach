# 插件更新与版本规范（施工文档）

> 状态：已完成（2026-12-07），单测 `--unittest Plugin` 14/14 PASS
> 关联：`docs/architecture.md` ADR-006、`docs/ADR-008-plugin-update.md`
> 范围：插件目录解析、PDF 插件 `migrated` 修复、在线安装/更新、`minHostVersion`、UI 状态
> 不在本次范围：插件市场改版、签名、更新通道、PDF 热替换、DocCam 桌面快捷方式

## 1. 问题与证据

### 1.1 现象

用户机器上 PDF 插件反复提示“可更新”，点更新后仍然提示；PDF 功能本身正常。

### 1.2 实测

- 安装目录：
  `C:\Users\LHL-XZX\AppData\Local\Programs\InkTeach\plugins\pdfium\plugin.json`
  `version` 为 `migrated`。
- 用户目录：
  `%LOCALAPPDATA%\InkTeach\plugins\pdfium\plugin.json`
  `version` 为 `157.0.8086.0`。
- 两份 `pdfium.dll` 的 `FileVersion` 都是 `157.0.8086.0`，SHA-256 相同。
- 线上 `plugins.json` 和安装包里的 `plugin.json` 也都是 `157.0.8086.0`。

### 1.3 根因

1. 自动更新迁移脚本把旧 `pdfium.dll` 搬进 `plugins\pdfium\` 时，写死 `"version":"migrated"`。
2. `CompareVersions("157.0.8086.0", "migrated")` 把 `migrated` 解析成 0，永远判定可更新。
3. `ScanInstalled` 先扫用户目录、再扫 exe 同级目录，后者覆盖前者；`FindInstalledEntry` 也优先 exe 同级。
4. 更新永远装到用户目录，但实际生效的是 exe 同级目录，所以更新不生效。

结论：不是 PDFium 发版太勤，是**版本账本 + 目录优先级 + 安装目标**三处不一致。

## 2. 目标与不变量

### 2.1 目标

- 同一插件任何时刻只有一个“生效副本”，扫描、加载、更新、卸载都用它。
- 版本号必须能表达“插件自己的版本”和“底层引擎版本”，不再把引擎版本当插件版本硬比。
- 迁移产生的 `migrated` 能自动得到真实版本，不再产生假更新。
- 安装/更新要么完整生效，要么保持旧版；不允许“提示成功但实际没换”。
- 不兼容当前宿主版本的插件不能安装、不能启动，并给出明确原因。

### 2.2 不变量

1. `plugins\` 根目录下的 `.staging-*`、`.old-*` 目录永远不参与扫描。
2. 安装暂存目录必须和目标目录在同一卷，保证 `Directory.Move` 可原子替换。
3. 任何失败路径都不能删除唯一的旧版本。
4. 更新成功后必须回读目标 `plugin.json`，id、版本、入口文件三项都对才算成功。
5. 低版本不能覆盖高版本；用户手动装的更高版本不能被目录更新降级。
6. 便携目录和用户目录版本相同时，便携目录优先（保留 U 盘携带语义）。

## 3. 版本模型

`PluginManifestItem` 新增可选字段：

```csharp
public string PluginVersion { get; set; } = "";
```

| 字段 | 含义 | PDF 示例 | AI/展台示例 |
| --- | --- | --- | --- |
| `Version` | 内容/引擎版本；旧清单里也是插件版本 | `157.0.8086.0` | `1.0.0` |
| `PluginVersion` | 我们自己的插件发布版本；空 = 旧清单 | `1.0.0` | 空 |

规则：

- 新旧清单都兼容：没有 `PluginVersion` 时继续按 `Version` 比较。
- 两边都有 `PluginVersion` 时，先比 `PluginVersion`；相等再比 `Version`（引擎补丁也要能更新）。
- 已安装 `PluginVersion` 更高时，不降级。
- 旧清单没有 `PluginVersion`、但内容版本可读时，按 `1.0.0` 基线归一化；
  目录发布版高于 1.0.0 时会提示一次升级来采用 `PluginVersion`。
- `migrated` 这类非数字版本，读取入口文件的 `FileVersion` 作为有效内容版本；读不到才按 0 处理。

### 3.1 更新判断真值表

设：

- `Cv` = 目录 `Version`，`Cp` = 目录 `PluginVersion`
- `Iv` = 已安装有效内容版本，`Ip` = 已安装有效插件版本
- `contentNewer = Cv > Iv`
- `pluginCmp = Cp vs Ip`

| 条件 | 结果 |
| --- | --- |
| `Cv < Iv` | 不更新（内容不降级） |
| `Cp` 和 `Ip` 都非空，`pluginCmp > 0` | 可更新 |
| `Cp` 和 `Ip` 都非空，`pluginCmp < 0` | 不更新（不降级） |
| `Cp` 和 `Ip` 都非空，`pluginCmp == 0` | `contentNewer` |
| `Cp` 为空 | `contentNewer` |
| `Ip` 为空 | `contentNewer` |

`Ip` 的推导：

1. 清单有 `PluginVersion`，直接用。
2. 没有，但有效内容版本是数字，按第一个发布基线 `1.0.0` 归一化。
3. 内容版本也读不出来，则为空，回退到内容版本比较。

### 3.2 显示

- 目录卡片：`v1.0.0 · 引擎 157.0.8086.0`（没有 `PluginVersion` 时只显示 `v157.0.8086.0`）。
- 已安装：`已安装 v1.0.0 · 引擎 157.0.8086.0`。
- 可更新：`可更新 v1.0.0 · 引擎 157 → v1.0.1 · 引擎 158`。
- 不兼容：`需要 InkTeach ≥ 10.2（当前 10.1.0）`。

## 4. 生效目录规则

候选目录：

1. `<InkTeach.exe 同级>\plugins\<id>`（便携/内置，`IsPortable=true`）
2. `%LOCALAPPDATA%\InkTeach\plugins\<id>`（用户，`IsPortable=false`）

候选必须同时满足：

- 目录存在；
- `plugin.json` 存在且能解析；
- `id` 合法；
- `Entry` 非空时入口文件存在。

排序（从优到劣）：

1. 有效内容版本高者；
2. 内容版本相同，有 `PluginVersion` 者优先；
3. 都非空时，`PluginVersion` 高者优先；
4. 仍相同，便携目录优先。

所有入口共用这一套排序：

- `PluginPaths.ScanInstalled()`：字典里每个 id 只保留最优候选。
- `PluginPaths.ResolveInstalledDir(id)`：返回最优候选目录。
- `PluginPaths.FindInstalledEntry(id, entry)`：先解析最优目录，再拼入口。
- `PluginRegistry.Uninstall`：只删用户目录；便携目录仍按“内置/便携版”拒绝删除。
- `PluginRegistry` 安装目标：优先写当前生效目录；没有生效副本时，若便携目录存在则修便携目录，否则写用户目录。

这样：

- 旧便携版不会压住新用户版；
- 新用户版会正常生效；
- 同版本仍保留便携优先；
- PDF 加载和插件页显示永远指向同一份。

## 5. 安装/更新状态机

```
校验目录参数
  -> 下载 zip 到临时目录
  -> SHA-256 校验
  -> 解压到目标同卷的 .staging-*
  -> 读取 plugin.json
  -> 校验 id / version / pluginVersion / entry / minHostVersion
  -> 目标存在？移到 .old-<id>-<guid>
  -> .staging-* 移到目标
  -> 回读 plugin.json + entry
  -> 成功：删除 .old-*
  -> 失败：删除新目标，恢复 .old-*，返回错误
```

### 5.1 版本校验

- zip 清单 `id` 必须等于目录项 `id`。
- zip 清单 `Version` 必须和目录项 `Version` 数值相等；不一致直接拒绝，不静默安装。
- 目录项有 `PluginVersion` 时：
  - zip 清单为空：允许，安装前补写目录项的值（旧包兼容）；
  - zip 清单非空：必须相等。
- `Entry` 必须存在。
- zip 清单 `minHostVersion` 必须兼容当前宿主。

### 5.2 回读

安装完成后重新读取目标 `plugin.json`，并检查：

- `id` 一致；
- `Version` 一致；
- `PluginVersion` 一致（目录项要求时）；
- `Entry` 文件存在。

任何一项不满足都按失败处理并回滚。

### 5.3 失败处理

| 失败点 | 处理 |
| --- | --- |
| 下载失败 / 超时 | 状态 `Failed`，旧版不动 |
| SHA 不符 | 状态 `Failed`，旧版不动 |
| 解压越界 / 缺清单 | 拒绝，旧版不动 |
| id / 版本 / 入口不符 | 拒绝，旧版不动 |
| 目标被占用（PDF DLL） | 返回“关闭 PDF 并重启后重试”，旧版不动 |
| 移动目标失败 | 恢复旧版，状态 `Failed` |
| 回读不符 | 删除新目录，恢复旧版，状态 `Failed` |
| 旧版备份删除失败 | 忽略；`.old-*` 不参与扫描，下次可清理 |

### 5.4 进程插件

安装前调用 `PluginProcessManager.StopPlugin(id)`，避免 EXE 被占用。停不下来就按“目标被占用”失败处理。

## 6. 迁移修复

### 6.1 新迁移

- 自动更新脚本和 `UpdateFeed.MigrateFromOldBackups` 不再写 `"migrated"`。
- 写入入口 DLL 的 `FileVersion`；读不到写 `0.0.0`。
- 同时写 `PluginVersion = "1.0.0"`（当前 PDF 包装基线）。

### 6.2 历史 `migrated`

- 扫描时按入口文件 `FileVersion` 计算有效内容版本；
- 目录项 `Version` 与目录 `Version` 相等时，有效插件版本取目录 `PluginVersion`；
- 不强制改磁盘文件；下次正常更新会写入新清单。
- 如果 `FileVersion` 读不到，仍按旧逻辑提示更新；更新一次即可修复。

## 7. minHostVersion

- 目录项 `minHostVersion` 非空时，和 `UpdateFeed.CurrentVersion` 比较。
- 当前宿主低于要求：不显示“安装/更新”可点按钮，状态文字说明所需版本。
- 已安装但不兼容：不启动进程插件，仍允许卸载。
- 安装任务开始时再校验一次；zip 清单再校验一次，防止目录清单和包不一致。
- `minHostVersion` 格式非法时按兼容处理（fail-open），避免旧清单写错导致全部不可用。

## 8. UI 行为

- 插件卡片标题显示目录插件版本；状态行显示已安装/可更新/不兼容。
- `PluginUiItem` 新增 `CanInstall`；不可安装时主按钮禁用并显示“不兼容”。
- 已安装进程插件不兼容时 `CanLaunch=false`，主按钮变为卸载（便携版仍不可卸载）。
- 便携版状态保留“便携版”前缀。
- 安装成功提示写清版本；失败提示写清原因，不显示“已安装”。

### 8.1 PDF 入口门控（2026-12-07 补充）

- `UiState.PdfPluginInstalled` 取 `Pdfium.IsLibraryPresent()`：插件目录、旧版根目录、开发 vendor 任一可用即为 true。
- 未安装时：
  - 「打开…」过滤器和混合过滤器不出现 `*.pdf`，也不出现 PDF 子项；
  - 「最近文档」不显示 PDF 记录，分组标题从 `PDF / 图片` 变成 `图片`；
  - 手动通过“所有文件”选 PDF 时，`OpenPdfDocument` 直接提示去插件页安装，不再走 PDFium。
- PDF 已打开（`Pdfium.IsLoaded`）时，安装/更新/卸载都直接提示“关闭文档并重启”，避免 DLL 被占用后出现半成功。
- 装完/卸载后由 `RaiseChanged` 刷新 UI；最近文档缓存键带上 PDF 可用状态，避免 2 秒内仍显示旧入口。

## 9. 测试计划

只跑相关自检：`--unittest Plugin` + 结构/地图检查。

新增/调整单测：

1. 版本比较真值表：
   - 旧清单 `157` + 目录 `157/1.0.0` -> 不更新；
   - 旧清单 `156` + 目录 `157/1.0.0` -> 更新；
   - 新清单 `157/1.0.0` + 目录 `157/1.0.0` -> 不更新；
   - 新清单 `157/1.0.0` + 目录 `158/1.0.0` -> 更新；
   - 新清单 `157/1.0.1` + 目录 `157/1.0.0` -> 不更新；
   - `migrated` 从入口文件版本归一化。
2. 目录排序：
   - 同版本便携优先；
   - 用户版本高时用户优先；
   - 便携版本高时便携优先；
   - 同内容版本，有 `PluginVersion` 的优先。
3. 安装目标：
   - 只有用户目录 -> 用户；
   - 只有便携目录 -> 便携；
   - 用户版本更高 -> 用户。
4. 离线导入：
   - 合法 zip 成功；
   - 缺入口 / 越界路径拒绝；
   - 旧 zip 无 `pluginVersion` 时允许并按目录项补写。
5. `minHostVersion`：
   - 空 / 低版本 -> 兼容；
   - 高于当前 -> 不兼容。
6. 迁移脚本：
   - 不再包含 `"version":"migrated"`；
   - 包含 `FileVersion` 读取和 `pluginVersion`。

## 10. 施工清单

- [x] `PluginManifestItem.PluginVersion`
- [x] `PluginVersioning`：有效版本、更新判断、宿主兼容、显示
- [x] `PluginPaths`：候选校验、最优目录、安装目标、入口解析统一
- [x] `PluginRegistry`：目标目录参数、暂存/备份/回滚、版本回读、minHostVersion
- [x] `PluginHost`：状态文字、`CanInstall`、安装前停进程、安装后验证
- [x] `PluginsPage`：禁用按钮与点击拦截
- [x] `UpdateFeed`：迁移脚本不再写 `migrated`
- [x] `PluginRegistry.BuiltinCatalog` + `plugins.json` + `publish-plugin.ps1`：`pluginVersion`
- [x] 单测与注册
- [x] 文档/地图同步（tree/section map 已重新生成）

### 10.1 施工记录（与文档的差异）

- 目录选择最终采用“内容版本高者优先；同内容版本有 `PluginVersion` 者优先；仍相同便携优先”，
  比最初“便携目录永远优先”更稳：旧便携版不会再压住新用户版。
- 旧清单的 `PluginVersion` 不写盘，只在内存里按 `1.0.0` 基线归一化；
  如果目录发布版已经高于 1.0.0，会提示一次升级来采用新版本字段。
- `pdfium` 的 `Version` 继续保存引擎版本（157.0.8086.0），`PluginVersion` 保存我们的 1.0.0；
  没有改成“只用插件版本”，避免旧用户升级时无法比较。
- PDF 被占用时本次不做延迟替换，直接报“关闭 PDF 并重启后重试”，旧版保持不动。
- 增加了启动时的中断恢复：如果上次在“旧目录已移走、新目录未就位”之间崩溃，
  下次 `EnsureInitialized` 会把 `.old-*` 备份搬回正式目录。
- 单测从 12 条增至 14 条（新增中断恢复、PDF 过滤器门控）。

## 11. 已知限制

- PDFium 是进程内加载，不能热替换；更新时若 DLL 被占用，只能提示重启，不做延迟替换。
- 市场目录仍是“多个源谁先成功用谁”，镜像可能短暂返回旧清单；本次不改。
- SHA-256 只校验包完整性，不校验来源签名；本次不改。
- 便携目录被手动改成只读时，更新会失败并提示路径；不自动改用户目录再强制覆盖。
