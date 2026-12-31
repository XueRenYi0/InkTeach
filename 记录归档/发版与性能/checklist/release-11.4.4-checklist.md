# InkTeach 11.4.4 发布检查单

版本：`11.4.4`  
日期：2026-12-31  
类型：底层解耦重构＋3 项稳定性 / 交互修复（放映快捷键、翻页不串笔、函数滑块实时重画）

## 核心改动

- **放映快捷键立即生效**：
  - [Engine.Host.cs](../../../src/InkEngine/Core/Engine.Host.cs) 新增 `SyncModeHotkeys()` 统一入口，模式切换后的放映 / 桌面导航 / 定格三组临时全局键**先摘旧键再挂新键**，修复桌面批注态直接进入 PPT 放映时同一键未释放导致部分放映快捷键未挂上的问题（默认键位 26 个放映键全部挂上）；[Engine.Hotkey.cs](../../../src/InkEngine/Platform/Engine.Hotkey.cs) 等调用点同步收口到该入口（提交 `7dbd8177`）。
- **翻页不串笔与函数滑块实时重画**：
  - [Model.InkDocument.cs](../../../src/InkEngine/Core/Model.InkDocument.cs) 在换页前触发 `BeforePageSwitch`，[Engine.cs](../../../src/InkEngine/Core/Engine.cs) 挂接 [Engine.Input.cs](../../../src/InkEngine/Input/Engine.Input.cs) 的 `FinishGestureBeforePageSwitch()`：书写 / 擦除 / 拖动中途翻页时先把当前手势收在旧页，避免半截笔迹或撤销记录带到新页；[DocImport.cs](../../../src/InkEngine/Doc/DocImport.cs) 与 [Ppt.cs](../../../src/InkEngine/Ppt/Ppt.cs) 的换页 / 存盘入口同步先收尾（提交 `7277bbe5`，补充单测 `UnitTestsPerf.InkDocument_PageSwitchMidErase_KeepsUndoOnOldPage` 与 E2E `Touch` 双指翻页断言）。
  - [Engine.Selection.Gesture.cs](../../../src/InkEngine/Core/Engine.Selection.Gesture.cs) 拖动含参函数滑块与播放参数动画时改走 `MarkDocChanged`，把结构变化一并标出，修复分块缓存下曲线只补画新笔画、拖到松手才更新的延迟刷新问题（提交 `0ce3dcab`，E2E `ShapeContextPanel` 增加“拖动中曲线所在的块标成要重画”断言）。
- **底层解耦与多屏稳定性提升**：
  - 浮动图元统一登记：[FloatingLayers.cs](../../../src/InkEngine/Rendering/FloatingLayers.cs) 收进一张登记表，[Overlay.Frame.cs](../../../src/InkEngine/Rendering/Overlay.Frame.cs) / [Overlay.cs](../../../src/InkEngine/Rendering/Overlay.cs) 的脏区只读这张表；[MultiMonitorSkip.cs](../../../src/InkEngine/Rendering/MultiMonitorSkip.cs) 的副屏跳帧改为读同一登记表，删除手写的第二份清单，消除多屏残影与漏刷（提交 `1b13531c`、`e3de4e54`）。
  - 统一笔记仓库：[NoteStore.cs](../../../src/InkEngine/Core/NoteStore.cs) 供 PPT 与文档批注共用，读取结果明确区分“没有 / 读到 / 读不出来”；[Ppt.cs](../../../src/InkEngine/Ppt/Ppt.cs)、[DocStore.cs](../../../src/InkEngine/Doc/DocStore.cs) 等接入统一仓库（提交 `68ff22dd`）。
  - 回放会话独立：[ReplaySession.cs](../../../src/InkEngine/Replay/ReplaySession.cs) 自己持有状态，只通过 `IReplayHost` 使用引擎（提交 `217ce2b5`）。
  - 课堂卡片独立：[Classroom.cs](../../../src/InkEngine/Classroom/Classroom.cs) 的计时卡、点名卡搬出引擎类，[RollCall.cs](../../../src/InkEngine/Classroom/RollCall.cs) / [ClassroomTools.cs](../../../src/InkEngine/Classroom/ClassroomTools.cs) 自持状态并只通过 `IClassroomHost` 使用引擎；计时与点名的接输入小窗合成一份（提交 `cd42aea0`、`4056a39e`）。
  - 文档变更收口：[Model.EditActions.cs](../../../src/InkEngine/Core/Model.EditActions.cs) / [Model.InkDocument.cs](../../../src/InkEngine/Core/Model.InkDocument.cs) / [TextBoxEditing.cs](../../../src/InkEngine/Text/TextBoxEditing.cs) 等修改对象统一走 `MarkChanged`，不再分别手写脏区、结构标志和版本号（提交 `3ec2f359`）。
  - 主循环与输入捕获收口：[Engine.Host.cs](../../../src/InkEngine/Core/Engine.Host.cs) 的主循环与 `RenderAll` 两份 18 步合成两张单子（提交 `dd8c1deb`）；[Engine.Input.cs](../../../src/InkEngine/Input/Engine.Input.cs) 的浮层接管与放开指针各收成一个方法（提交 `6759fc33`）。
- **版本与更新说明**：
  - [InkTeach.csproj](../../../src/InkTeach/InkTeach.csproj) 升至 `11.4.4`；
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) `ReleaseNotesEntries` 顶部新增 `11.4.4`（`2026-12-31`）条目，概括放映快捷键、翻页不串笔 / 函数滑块实时重画、底层解耦与多屏稳定性三项内容；
  - 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) 与 [docs/section-map.md](../../../docs/section-map.md)（提交 `a953ca95`）。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/gen-tree-map.ps1` / `gen-section-map.ps1` | 已重新生成：tree-map 538 files（597 行）、section-map 148 files，fresh |
| `tools/check-all.ps1`（发布前手工） | **PASS（6/6，0 new warnings，48s）**：build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds：76 large files，22 wide fields）全绿 |
| `tools/check-all.ps1`（发布脚本内） | **PASS（6/6，0 new warnings，24s）** |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：16 条 fps 行，书写出帧稳态 12 条 119.5–120.2，记录平均 **1.19 ms**（最大 1.78 ms），总帧平均 1.51 ms（最大 2.11 ms），相对 11.4.3 基线 1.21 ms = **0.98 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0（门槛 ≤ 3 个刷新周期）；同步 `latency-gate` 实测 `Present→屏幕亮` **17.81 ms**（≈ 2.14 帧，仍在 3 个刷新周期内） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.97 ms**，均值 1.49 ms，P99 **8.37 ms**，输入→收到消息 0.15 ms，Present→屏幕亮 17.81 ms，样本 **1354**（门槛 ≥ 100），`--latbench` 耗时 27.1s |

> 说明：本次正式发版未传 `-SkipChecks`、未传 `-KeepDistTemp`，在系统代理（`http://127.0.0.1:54896`）下由 `tools/release.ps1 -Notes dist\release-notes-11.4.4.md` 一次性跑完打包、三项 AOT 门禁、提交推流、GitHub Release、GitCode 镜像与 `dist\` 清理；GitCode 代理直通成功（两张附件均 `http=200`），无需无代理补跑。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.4-win-x64.zip`（11.1 MB，11,640,881 字节，SHA256 `00902B92476C828194596E9BF1971F2309AE613CA78F07F42DA511F3CFCACA31`；zip 内 30 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.4.4.exe`（10.0 MB，10,491,140 字节，SHA256 `AE79D604292B9F81375CDBDB14CEF7D6FD71F52C5D07D439FDBFEA910B775FB9`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无散落协议文件，无 `SelfTests`、`DevTools`、`.pdb` 残留。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.4.4-win-x64.zip` 与 `InkTeach-Setup-11.4.4.exe` 两件正式产物。

## 发布结果

- 源码提交：`a953ca95`（`chore(release): 升版至 11.4.4 并补充更新说明与索引`）＋ `58333981`（`release: 11.4.4 更新清单与官网`），tag `v11.4.4` 指向 `58333981` 并已推 `upstream/main`；归档提交为 `docs: 11.4.4 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.4（zip / Setup / `update.json` 均已上传，附件大小 11,640,881 / 10,491,140 / 1,629 字节）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.4（2 个附件上传 `http=200`：`InkTeach-11.4.4-win-x64.zip`、`InkTeach-Setup-11.4.4.exe`；镜像 `update.json` 已更新为 11.4.4）
- 更新清单：`update.json`（1,629 字节，SHA256 `9BE89204584D99E8A8EECE689F923169BF57E2797FF6E865AE06580990AC3611`）version `11.4.4`，`stableVersion` `11.4.3`；官网 `docs\release.json`、`docs\index.html` 已由 `sync-site.ps1` 同步（主下载稳定版 11.4.3，`latest` 11.4.4）；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：已执行 `curl.exe -s --max-time 25 --proxy http://127.0.0.1:54896 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回 `status: finished`（CF / FY 均 `true`，`throttled: false`，id `EYz0DzZk7rKQRVPF`，timestamp `2026-12-31T07:55:41.258Z`）。
- `private` remote 查询：`private` 远端 `main` 为 `796b5e9d`（2026-12-08，`docs: 拆解 Inkeys 为什么“跟手”…`），是本地 `main` 的祖先，落后 174 个提交；按任务要求仅查询、未强推。
