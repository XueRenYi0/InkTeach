# InkTeach 11.0.2 基础功能修复与 Windows 验证交接

## 1. 当前任务与工作区

用户要求修复基础功能，按项验证，**此次只测试，不发版**。当前用户要求交给下一位 Agent 接手。不要执行 `publish.ps1`、生成发行包、更新线上清单、提交或推送，除非用户之后另行授权。

- Linux 工作区 `/home/nickxue/Inkteach-official`，分支 `main`，底层 Git 基线 `e61cdda`（11.0.1）。
- 当前实际工作区源码版本为 11.0.2。11.0.2 来源是 `/home/nickxue/Downloads/InkTeach-src-v11.0.1-20261220.zip`（文件名是 11.0.1，但内部 csproj 为 11.0.2）。已经合入源码，与原有安全更新修复一起保存在**未提交的工作区改动**中。不能用 `git reset --hard`、`git clean` 或直接覆盖工作区。
- 用户之前要求在 11.0.2 内保留针对 Desktop/Downloads 误删事故的完整安全更新修复，现已保留。旧交接资料见 `记录归档/发版与性能/analysis/方案-11.0.2安全更新合并交接.md`。旧自动更新通道仍需暂停，未经验证不要发布。
- 项目开发规范先看 `AGENTS.md`、`docs/README.md`、`docs/tree-map.md`、`docs/module-map.md`、`docs/section-map.md`，私有字段变更参考 `docs/state-map.md`。日常修复只跑相关专项。此次不需要发布性能门禁。
- **2026-12-20 接手后新增的改动同样全在未提交的工作区里**（接手后的自检 / 文档改动见 2.4；同一天用户反馈的三条——折线、置顶默认开、呼出盘总开关——见第 6 节，**这三条改了产品逻辑**）：没有提交、没有推送、没有发布；`main` 仍停在 `e61cdda`。

## 2. 本轮已修改的三项功能

### 2.1 默认启动箭头与开机自启

用户反馈普通启动和开机自启都可能直接进入画笔，造成误触。原 11.0.2 虽有 `StartupArgs.ShouldStartInPassThrough`，但箭头状态在窗口创建之后才设置，而且 `ActivateFromExternal()` 在第二个实例唤醒时会主动退出穿透、切换画笔。

本轮调整：

- `src/InkEngine/Core/Engine.Host.cs` 在首个覆盖层显示前决定箭头穿透状态；`Rendering/Overlay.cs` 在 DirectComposition 资源创建完成、显示窗口之前设置穿透样式。
- `Platform/Engine.Hotkey.cs` 共享穿透窗口样式；`Platform/Engine.Keyboard.cs` 避免箭头启动抢前台。
- `Platform/Engine.Update.cs` 的 `ActivateFromExternal()` 唤醒已有实例时展开主条，保留当前工具/穿透。后台待命唤醒后不因界面重新 Attach 而再次收球。主动选笔时退出穿透并恢复键盘模式。
- `Core/Engine.cs`、`Rendering/UiHost.cs`、`Rendering/Ui.cs`、`InkUi/Shell/FullUi.cs` 同步待命与界面语义；重启时仅真正尚未唤醒的待命状态保留 `--startup`。
- 明确打开白板、PDF、视频展台或恢复白板等交互入口有自身的工具语义，普通桌面启动保持箭头。
- 扩展 `src/InkTeach/SelfTests/E2E/Startup.cs`，覆盖开机待命、重复唤醒仍箭头及主动选择画笔。

### 2.2 学校还原卡与非系统盘数据保留

用户反馈 C 盘重启自动还原，D 盘的软件本体能保留，但 InkTeach 的设置、Profile 与批注原来都默认写 C 盘 AppData。

- 新类 `src/InkEngine/Core/UserDataPaths.cs` 统一长期用户数据根目录。系统盘安装保留传统 `%APPDATA%\InkTeach` / `%LOCALAPPDATA%\InkTeach` 行为；程序位于非系统盘时采用 `InkTeach.exe` 同级 `InkTeach-data`，可写性检查失败则提示回落到原配置目录。`--data-dir <目录>` 显式覆盖优先，自检不自动启用便携数据。
- 首次便携数据初始化将旧 `settings.json`、`install-language.txt`、界面 Profile 及 active 文件复制过去，只补缺失文件，保留来源；迁移标记防止重复导入。旧批注、收藏、AI 密钥等没有自动搬迁，用户可使用既有备份/恢复功能；之后新产生的数据走新路径。
- Settings、Recovery、PptStore、DocStore、DocResumeStore、BoardHistory、InkFileStore、ShapeLibrary、课堂名单、OCR 配置、用户插件、AppBackup、ProfileStore、日志、更新下载目录等已接入统一根路径。
- `installer/InkTeach.iss` 恢复安装目录选择页，非系统盘可选例如 `D:\InkTeach-Safe`。依然要求专用 `InkTeach-Safe` 目录、拒绝重解析点，现有安装须通过所有权清单与哈希校验；仅含 `InkTeach-data` 的目录可重新安装。卸载保留用户数据，不递归删除安装根目录。
- `publish.ps1` 在旧产物删除/覆盖以及打包前阻断存在 `InkTeach-data` 的输出目录，防止本地试用时的真实数据被删或带入发布包。本轮禁止执行此脚本。
- `UnitTests.Core.cs` 增加 `UserDataPaths_NonSystemDrive_AndConfigurationMigration`，并在 UnitTestRunner 注册；`docs/app-run.md`、`docs/module-map.md` 已更新。
- 非系统盘实测（2026-12-20 补）：新增真进程探针 `--datapathprobe`，在虚拟机 `E:\InkTeach-probe-<id>\app\` 连跑两次全过（选目录、写入、重启读回、系统盘旧配置不动），见 3.2。**仍然没做的是「正式模式从非系统盘完整启动一次」**：在这台虚拟机上这么做会把已安装版的开机自启项改指到测试程序（见 3.3），所以是有意不做的，不是遗漏。
- 安装器尚未编译或实装验收。用户本轮要求不发版，因此安装包测试应在获得后续授权后进行。

### 2.3 PPT 聚焦放大、箭头穿透和滚轮翻页

用户具体解释：放大后点鼠标箭头应该退出放大，让滚轮重新交给 PPT 翻页。原聚焦模式把箭头改成平移开关，而且底层 `SetPassThrough(true)` 在 `FocusActive` 时直接 return。

- `Platform/Engine.Hotkey.cs` 的 `SetPassThrough` 在进入穿透时先调用 `ExitFocus("穿透", restorePassThrough: false)`，恢复相机、释放冻结图、退出平移、撤销 Esc 聚焦热键，再继续进入穿透；避免 ExitFocus 的旧穿透恢复导致重复切换。
- `Ppt/Ppt.cs` 的 `ExitFocus` 增加可选参数，关闭缩放菜单与悬停状态；保留正常 Esc、翻页、退出放映等原有恢复行为。
- `InkUi/Shell/FullUi.Interaction.cs` 的鼠标格在聚焦中直接请求穿透，`InkUi/Panels/FullUi.MorePanel.cs` 修改高亮与提示（箭头代表穿透）。原拖动平移作为聚焦缩放百分比菜单的一项保留，菜单有选中状态；空格、选择工具、双指平移仍可用。
- `Ppt.cs` 统一菜单项的数量、文本、选中状态、动作；`Rendering/Overlay.PptBar.cs` 分组绘制；UI 动作说明与模块地图已更新。
- `PptStorage.cs` 新增从穿透开/关两种状态进入聚焦后再切穿透的回归，同时检查冻结图释放、比例回到 100%、滚轮不再被聚焦消费。`PanelAndKeys.cs` 新增真实点击箭头退出聚焦的回归。

### 2.4 接手后新增的改动（2026-12-20）

只动自检和文档，**没有改任何产品逻辑**：

- **`src/InkTeach/SelfTests/E2E/PptStorage.cs` ⑦.1「结束放映」尾按钮断言换了参照物**。原来拿 `PptBarRect()`（左下角翻页条，物理坐标）当"主条右缘"比：11.0.0 起主条贴底留 10、翻页条留 16，100% 缩放下底边差 6px，这条恒红（原始 11.0.2 同环境对照同样失败）。现在改比 `UiBarBoundsNow()`（主工具条本身，和尾按钮同一份界面逻辑坐标），并要求上下沿都对齐（±1px）——比原来更严，不是放宽。实测输出 `尾按钮=1334..1394 × 827..887 主条=1324 右 / 827..887`。
- **新增真进程探针 `--datapathprobe`**：`src/InkTeach/SelfTests/E2E/DataPathProbe.cs` + `Program.cs` 里一个早退分支（和 `--profiletest` 同类，在 `INCLUDE_SELFTESTS` 内，发布包不含）。验非系统盘时 `UserDataPaths.Configure` 的自动选择、设置 / PPT 批注 / 板书历史写入、第二次启动读回、系统盘旧配置不动。详见 3.2。
- 文档：`docs/app-run.md`（数据目录一节加探针用法和"别用正式模式测"的警告）、`docs/module-map.md`（用户数据目录一行补探针）、`docs/test-playbook.md`（L2 表加一行）；`tree-map` / `section-map` / `state-map` 三份索引已重新生成。

## 3. Windows 验证现状

已进入 Windows 10 虚拟机执行实际编译和交互自检。虚拟机系统为 `DESKTOP-CCJ7LCT`，SSH 别名 `vm252`，IP `192.168.252.128`。登录方式与旧虚拟机交接文档一致：`/home/nickxue/Private/test/虚拟机环境交接.md`。

**重要：本轮使用独立工作树，原有个人版项目未被覆盖。**

- Windows 测试源码根：`C:\Users\Nickxue\inkport-scratch\foundation-1102-lxy4s94p`
- 编译后的 exe：`C:\Users\Nickxue\inkport-scratch\foundation-1102-lxy4s94p\src\InkTeach\bin\Release\net10.0-windows\InkTeach.exe`
- 测试日志根：`C:\Users\Nickxue\inkport-scratch\foundation-1102-lxy4s94p\validation`
- 自动运行脚本：`C:\Users\Nickxue\inkport-scratch\foundation-1102-lxy4s94p\taskrun-foundation.ps1`（整套：check-all + 两条单测 + startupcheck + profiletest + ppttest + paneltest + updatetest）；单跑几条用同目录的 `run-modes.ps1`（主机侧入口见第 5 节）
- 虚拟机 .NET SDK 11.0.100，目标仍是 net10.0-windows。第一次 NuGet 还原遇到 PDFsharp 6.2.4 超时，用户已自行开启代理并成功还原。首次编译发现 7 个新增自检断言的参数/枚举引用问题，已在本地修正并同步；下面的最终编译已通过。当前代码与测试副本的修正源码、目录/段落索引同步完成。
- **这一节的"最终构建"指 2026-12-20 19:00 左右（虚拟机时间）在虚拟机上的那一次编译**：包含第 2 节和 2.4 的改动，还不含第 6 节的三条反馈；主机工作区与测试树的 557 个源文件按路径 + 大小逐个核对一致。**现在的最终构建是同一天 20:15 的那一次，整套结果见 6.4。**

下面是第一轮**最终构建**上的整套结果（同一轮连续跑完，每条交互自检用全新的 `--data-dir`）：

| 检查或自检 | 实际结果 |
| --- | --- |
| Windows Release 完整编译 | **成功，0 警告、0 错误** |
| `tools/check-all.ps1` | **6/6 通过**（build/warnings、tree、section、module、headers、structure） |
| `--unittest`（全量 L1） | **163 通过 / 0 失败** |
| `--unittest Args_ShouldStartInPassThrough` | **1/1 通过** |
| `--startupcheck`（Windows 交互桌面计划任务） | **8/8 通过**，待命/重复唤醒保持穿透，主动选笔进入批注 |
| `--unittest UserDataPaths` | **1/1 通过** |
| `--profiletest`（独立目录） | **168/168 通过** |
| `--ppttest` | **236 项通过 / 0 失败** |
| `--paneltest` | **344 项通过 / 0 失败**（前提：exe 旁有 `pdfium.dll`，见 3.1） |
| `--updatetest` | **56/56 通过，0 失败**；正常更新、个人文件/插件/卸载程序/旧备份保护与四次故障注入回滚均通过 |
| `--datapathprobe`（非系统盘数据目录探针） | C 盘输出目录：**2 通过 / 0 失败 / 1 跳过**；`E:\` 第一次启动 **8/8**，第二次启动 **10/10**（见 3.2） |
| 安装器、完整发版、AOT 性能 | 本轮未执行 |

`ppttest.log` 里的本轮新增检查均已通过：

- 缩放菜单包含拖动平移入口、勾选状态正常。
- 从原穿透关/开两种状态进入 2× 聚焦，然后切穿透，均得到 `穿透=True 聚焦=False 平移=False 倍率=1.00`。
- 退出后滚轮不再被放大功能消费。

`paneltest.log` 里本轮真实点击鼠标箭头的回归通过（`穿透=True 聚焦=False 箭头格=True`）。

### 3.1 交接时 6 个失败项：同环境基线对照与处置（已结案）

把原始 11.0.2 源码包推到虚拟机另一棵独立树（`C:\Users\Nickxue\inkport-scratch\baseline-1102-a7f3k2`），同机、同跑法、同样干净的 `--data-dir` 跑了一遍：

| 模式 | 原始 11.0.2 | 本轮工作区（接手时） | 最终构建 |
| --- | --- | --- | --- |
| `--ppttest` | 228 通过 / **1 失败** | 235 通过 / **1 失败** | **236 通过 / 0 失败** |
| `--paneltest`，exe 旁没有 `pdfium.dll` | 338 通过 / **5 失败** | 339 通过 / **5 失败** | 没有重跑（见下，是环境前提） |
| `--paneltest`，exe 旁有 `pdfium.dll` | 没跑 | 344 通过 / **0 失败** | **344 通过 / 0 失败** |

失败项的名称和数值逐字相同；逐行 diff 两边日志，除了本轮新增 / 改名的聚焦断言和像素计数、帧数这类瞬时值，没有任何状态变化。**结论：本轮没有引入新失败。**

- **`放映中：主条外面有独立「结束放映」尾按钮`**——断言的参照物不对，不是产品问题。尾按钮挂在**主工具条**右侧（实测主条 364..1324、尾按钮 1334..1394、同一行 827..887，和设计一致），断言却拿左下角的**翻页条**（右缘 417、贴底留 16，主条留 10）去比，100% 缩放下必红。11.0.1 发布检查单里这条是绿的，是因为开发机 DPI 缩放 ≠100% 时两边单位不一致反而"歪过"。已把参照物换成主工具条并要求上下沿都对齐（见 2.4）。
- **`最近文档：…` 5 项**——环境前提不成立，不是产品问题。这 5 项种了 5 个 `.pdf` 假文件、要求「PDF / 图片」组显示 4 条、提示含 "PDF"；而产品逻辑是 `Pdfium.IsLibraryPresent()` 为假时不显示 PDF、提示文案也去掉 PDF。虚拟机的干净测试树里没有 `pdfium.dll`（开发者机器靠 `vendor\pdfium-win-x64\bin\` 兜底），所以 PDF 组 0 条、提示是「PPT / 板书历史；…」。把已安装版 `plugins\pdfium\pdfium.dll` 拷到测试树 exe 旁边后 344/0。**这 5 条断言没有改**；想让它们在没有 PDF 组件的机器上报 SKIP 而不是 FAIL，是个可选的后续改进。

虚拟机已安装的旧版本占用全局热键，`ppttest.log` 可见少量注册错误 1409，已知环境现象，和上面任何一项都无关。

### 3.2 非系统盘数据目录：真进程探针

把最终构建的输出目录整个拷到 `E:\InkTeach-probe-<id>\app\`，`InkTeach.exe --datapathprobe` 连跑两次；先在 C 盘输出目录跑了一次作对照。探针在调用 `UserDataPaths.Configure` **之前**先把迁移标记写进目标目录，所以不会把虚拟机里真实的旧配置拷进来，也不会读它。

| 运行 | 退出码 | 结果 |
| --- | --- | --- |
| C 盘输出目录直接跑 | 0 | 显式目录 2 项通过；自动选择 1 项 SKIP（exe 在系统盘，按设计沿用 AppData） |
| E 盘，第一次启动 | 0 | **8/8**：数据根 = `E:\…\app\InkTeach-data`（漫游 / 本地同一个根，不在系统盘）；`settings.json`、PPT 批注页 + 放映位置、板书历史都写了进去 |
| E 盘，第二次启动 | 0 | **10/10**：设置标记、PPT 页和放映位置、板书历史全部读回 |
| 系统盘旧配置 | — | `settings.json` 指纹（长度 + 最后写入时间）前后一致；没往旧的 PPT 批注目录写；没把 `install-language.txt` 拷进数据目录 |
| 开机自启 | — | HKCU Run 的 `InkTeach` 值跑前、跑后一字不差，仍指向已安装版 |

E 盘数据目录最后只有 5 个文件：`.configuration-migrated-v1`、`settings.json`、`History\板书-….inkb`、`Ppt\数据目录探针\00004321.inkb`、`Ppt\数据目录探针\Position`。探针目录跑完已删，`E:\` 上其它东西没动。

**这一步没覆盖到的**（如实列出）：

- 正式模式从非系统盘完整启动一次（原因见 3.3）。
- "首次启用时真的把旧 `settings.json` / Profile 拷过来"这一步——只有 `--unittest UserDataPaths` 用临时目录验过，探针是故意跳过它的。
- 图形库、AI 密钥、插件、更新下载目录这些消费方：代码上都读 `UserDataPaths` 的两个根，但没有在非系统盘上逐个跑。
- 安装器（`installer/InkTeach.iss` 的目录选择页、`InkTeach-data` 目录校验、卸载保留数据）。

### 3.3 这台虚拟机上的测试前提与坑

- **`--paneltest` 的「最近文档」5 项要求 exe 旁有 `pdfium.dll`**。测试树 `src\InkTeach\bin\Release\net10.0-windows\` 里现在放了一份（从已安装版 `%LOCALAPPDATA%\Programs\InkTeach\plugins\pdfium\` 拷的）。`dotnet build` 不会删它；清空或重新 publish 输出目录后要再拷一份，否则这 5 项会红。
- **不要以正式模式从别的目录启动 `InkTeach.exe` 来测**（包括带 `--data-dir` 的正式模式）：启动段 `AutoStart.EnsureCurrentPath` 发现 Run 值里的路径和当前 exe 不一样就改写成当前 exe。虚拟机的 Run 值指向已安装的个人版，改坏后要等已安装版下次启动才修得回来。要测数据目录用 `--datapathprobe`，它是 `Program.Main` 的早退分支，引擎启动段整段不跑。
- 三份自动索引要在**虚拟机的 Windows PowerShell 5.1** 上生成（`~/.cache/foundation/fregen.sh` 已经这么做）。主机上的 pwsh 7 `Sort-Object` 不稳定，`tools/gen-state-map.ps1` 连跑两次行序和截断边界都会变，`state-map.md` 会出无意义的 diff。这是上游生成器的问题，没有改它。
- 送上虚拟机的 `.ps1` 必须存成 **UTF-8 带 BOM**：Windows PowerShell 5.1 把无 BOM 文件按 GBK 读，中文注释能把语法弄坏（报莫名的括号错误）。
- 早退探针用 `Start-Process -RedirectStandardOutput` 起的时候没挂控制台，日志是 GBK；计划任务里 `cmd > log` 的窗口化自检日志是 UTF-8。日志里可能夹 NUL 字节，读之前 `tr -d '\000'`。

## 4. 下一位 Agent 的接手步骤

1. **当前状态**：测试队列已全部结束；两种前缀的计划任务（`InkTeachFoundation-lxy4s94p-<模式>`、`InkTeachRun-<标识>-<模式>`）都已注销；已安装的个人版 InkTeach 一直在跑，没被碰过。重跑时只停本轮的任务，不要杀已安装版。
2. **改代码后的固定流程**（都在主机操作，编译和自检在虚拟机）：改 `~/Inkteach-official` → `~/.cache/foundation/fregen.sh`（同步 + 重新生成三份索引 + 取回）→ `~/.cache/foundation/fbuild.sh`（Release 编译 + check-all）→ `~/.cache/foundation/frun.sh <标识> <每条超时秒> <模式,模式...>` 跑交互自检（它会自己把 `vmrunner/run-modes.ps1` 送到测试树；`模式=参数` 可以带一个 ASCII 参数）→ 全量单测 `ssh vm252 "powershell -NoProfile -ExecutionPolicy Bypass -File C:\Users\Nickxue\inkport-scratch\unittest-all.ps1"`（顺带打印残留计划任务、InkTeach 进程、开机自启值）。跑完用 `fsync.sh --dry` 确认主机和测试树没有差异。两条经验：**交互自检不要同时跑两条**（共用一个桌面和合成输入）；全量单测不开窗口，可以趁交互自检空等的时候跑。
3. **需要用户拍板、这次没做的**：
   - 安装器编译和实装验收（要授权；现在不发版）。
   - 正式模式从非系统盘完整启动一次的验收：要在一台**没有安装过 InkTeach**的机器或账号上做，否则会改开机自启项。
   - 2.4 的三处改动（尾按钮断言修正、`--datapathprobe`、文档）留在未提交的工作区里，提交与否、怎么拆提交由用户定。
   - 第 6 节三条反馈的改动同样在未提交的工作区里：真机验收清单、发版说明要写的两句、提交怎么拆，见 6.5。
   - 可选改进：`--paneltest` 在没有 PDF 组件时把那 5 项报成 SKIP 而不是 FAIL。
4. 保留旧更新安全逻辑（`UpdateInstall.cs` / `UpdateSafety.cs` / `Update.cs` / `UpdateProbe.cs`，`--updatetest` 56/56）。旧自动更新通道仍暂停。
5. **不要发布、不要推送、不要提交**，除非用户另行授权。

常用只读状态命令（从 Linux 主机执行）：

```bash
ssh -F /home/nickxue/.ssh/config -o BatchMode=yes vm252 'chcp 65001 >nul & hostname & query user'
~/.cache/foundation/peek.sh paneltest        # 看 validation\paneltest.log 的进度 / 结果
~/.cache/foundation/peek.sh ppttest baseline # 看基线对照树上的同名日志
```

虚拟机内直接编译命令（依赖已还原）：

```powershell
cd C:\Users\Nickxue\inkport-scratch\foundation-1102-lxy4s94p
dotnet build src\InkTeach\InkTeach.csproj -c Release -m:1 -nodeReuse:false --no-restore
powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-all.ps1
```

如果虚拟机被用户关闭，先确认状态；其 VMware 配置文件是 `/home/nickxue/vmware/Windows 10 x64/Windows 10 x64.vmx`。用户此前已开机用于测试。若启动后无交互桌面登录，需登录 Windows 才能运行窗口自检。不要使用旧 `sync.sh` 覆盖 `C:\Users\Nickxue\Inkteach-official`，那是此前个人版工作树。

## 5. 主机侧脚本与产物

| 位置 | 内容 |
| --- | --- |
| `~/.cache/foundation/fsync.sh [--dry]` | 主机工作区 → 虚拟机测试树的增量同步。两边都没有 `.git`，所以按"相对路径 + 内容 MD5"比对（2026-12-20 起不再只比大小——出过一次字节数恰好相同、改动没推上去的事故）；只推不删，虚拟机独有的文件只报告 |
| `~/.cache/foundation/frun.sh <标识> <超时秒> <模式,模式...>` | 交互桌面跑窗口化自检的入口：把 `run-modes.ps1` 送到测试树再执行，逐条建计划任务、判完成、注销；日志在测试树 `validation\<模式>.log` |
| `~/.cache/foundation/fregen.sh` | 同步 → 虚拟机上用 Windows PowerShell 5.1 生成 tree-map / section-map / state-map → 取回主机（统一 LF、去 BOM）→ 再同步一次 |
| `~/.cache/foundation/fbuild.sh [--build]` | 虚拟机测试树 Release 编译（`validation\build.log`）+ check-all（`validation\check-all.log`） |
| `~/.cache/foundation/peek.sh <模式> [foundation\|baseline]` | 看虚拟机上一条自检日志的大小、通过 / 失败数、结尾、相关计划任务 |
| `~/.cache/foundation/vmrunner/` | 送上虚拟机用的 `.ps1`：`run-modes.ps1`（通用交互自检运行器）、`treelist.ps1`、`peeklog.ps1`、`fbuild.ps1`、`datapathprobe-run.ps1`、`unittest-all.ps1`。都带 BOM |
| `~/.cache/foundation/validation/`、`validation-final/`、`validation-baseline/` | 各轮日志副本：接手时那一轮、最终构建那一轮、原始 11.0.2 基线 |
| 虚拟机 `C:\Users\Nickxue\inkport-scratch\baseline-1102-a7f3k2\` | 原始 11.0.2 基线对照树（已编译）。以后还要做 A/B 就留着，不需要可以整个删 |
| 虚拟机 `C:\Users\Nickxue\inkport-scratch\foundation-1102-lxy4s94p\validation\` | 测试树上的日志原件；`*-data.run1` / `*-data.prev` 是之前几轮留下的测试数据目录，可以删 |

环境相关的更多细节（盘符、已装工具、GBK 坑等）在 `/home/nickxue/Private/test/虚拟机环境交接.md`，第 9 节是这条线的。

## 6. 第二轮（2026-12-20 晚）：用户反馈的三条

三条反馈的原文：

1. **折线**：点第 1 个位置、抬起，再点第 2 个位置就连一条线段，点第 3 个位置接上第 2 个位置……最后再点回第 1 个位置就闭合成多边形。
2. **白板 / PDF 默认置顶**：任务栏有时会盖住白板；应该在设置里**默认开启**「窗口置顶」，个别用腾讯会议上课的老师自己关掉。
3. **"直接加一个关闭开启圆盘吧"**——用户后来明确：**指的是呼出盘**（小白点、`Ctrl+Alt+Shift+Q`、两指轻点 / 长按呼出的 8 扇区盘）。以前设置里只能隐藏小白点，快捷键和手势照样能呼出。

三条都改了产品代码（和第一轮不同），全部在未提交的工作区里。

### 6.1 折线：点选建模本来就有，修的是"点不准 / 没反馈 / 收不了尾"

原始 11.0.2 的 `Tool.Polyline` 已经是"一次点击落一个点、点回起点闭合"的模型。这一轮按用户描述逐条核对，修的是让这套操作在真实课堂里不好用的几处：

| 现象 | 原因 | 改动（文件） |
| --- | --- | --- |
| 点了没反应 | 落点取的是**抬起**位置，而且按下后挪动超过点选容差就把这次点击废掉 | `PolylinePointerUp` 改为按**按下**位置落点，不再作废点击（`Shapes/Engine.ShapeTools.cs`） |
| 两次点击之间看不到下一段会画到哪 | 悬停路径不通知折线 | `Input/Engine.Input.cs` 悬停分支调用 `PolylinePointerMove`（橡皮筋跟指针），`Rendering/Overlay.Frame.cs` 闭合提示圈半径随画布缩放 |
| 触屏上点一下被长按抢走 | 长按 300ms 触发点选 / 框选 | `Input/Engine.TouchGestures.cs`：折线时不做长按升级；手指闭合半径放大到 18 逻辑像素（鼠标仍是 8） |
| 点回起点难闭合 | 闭合半径只有 8，手指点不中 | 同上，`PolylineTouchSnapLogical = 18` |
| 双击在起点结束留下零长度段 | 双击判定先加了重复点 | 双击 / 点回起点判定先于落点，不足 2 点按取消提示 |
| 画到一半没法只撤上一个点 | `Ctrl+Z` 走文档撤销 | `Platform/Engine.Hotkey.cs`：折线进行中 `Ctrl+Z` / `Backspace` 撤掉上一个点，`Esc` 整条取消 |
| 换工具 / 换页 / 清屏 / 切白板 / 开展台 / 进穿透后草稿悬空 | 没有收尾 | 各入口统一先 `PolylineFinish()` 收成开放折线：`Engine.Hotkey.cs`（`SwitchTool` / `SetPassThrough`）、`Ppt/Ppt.cs` `GotoPage`、`Rendering/Engine.UiBridge.cs` `ClearCurrentPageFromUi`、`Platform/Engine.Update.cs` `SetBoardFromUi`、`DocCam/DocCamSession.cs` |
| 面板"单次 / 连续"对折线不生效 | `IsShapeTool(Tool) \|\| Tool == Tool.Polyline` 漏了折线 | `Shapes/Engine.Library.cs`、`Platform/Engine.Radial.cs` |

新增自检 `--polylinetest`（`SelfTests/E2E/ShapeAudit.cs` 的 `PolylineSelfTest`，28 条，含真实合成鼠标两次点击的落点验证）；`--polylineshow <路径>` 出草稿预览图（橡皮筋、闭合提示圈）。截图存 `reports/2026-12-20-用户反馈三条-截图/折线草稿预览-*.png`。`--shapetooltest` 在虚拟机上恒红（7 条 FAIL + 崩一次），原始 11.0.2 基线树同环境逐行一致（33 通过 / 10 失败），是合成鼠标 4 像素落点误差的环境问题，不是本轮引入。

### 6.2 白板 / PDF 窗口置顶：默认值翻转为开

- 存储口径沿用 `pageEdge` 的写法：**开不写项，关才写 `"0"`**。读取处三处统一成 `GetUiPref("canvasTopmost") != "0"`：`Core/Engine.Host.cs`（`CanvasTopmostOn`）、`InkUi/Framework/UiProfilePreferences.cs`、`Platform/ConfigTransfer.cs`（导入配置后立即同步引擎）。
- 设置页「课件与白板」→「白板 / PDF 窗口置顶」开关默认显示为开，提示语改为："开启时白板与 PDF 始终盖在任务栏之上；用腾讯会议、录屏上课时可关闭，让会议头像框、录屏条显示在前面"（`InkUi/Shell/FullUi.cs`）。
- 顺带修了一个关掉置顶后的残留 bug：`Input/Engine.Clipboard.cs` 的 `ReturnFocusAfterDialog` 在弹框关闭后无条件把覆盖层抬回 `HWND_TOPMOST`；现在按 `WindowZOrderPolicy.ShouldUseTopmost(...)` 决定，关掉置顶时只把普通层窗口抬到普通层最上面。
- 行为边界（`Platform/WindowZOrderPolicy.cs`）：白板 / PDF / **视频展台**跟着这个开关走；桌面批注和 PPT 放映**始终置顶**，不受影响。
- **升级注意**：11.0.0 / 11.0.1 里手动关过置顶的用户，`settings.json` 里有 `canvasTopmost: "0"`，升级后会保持"关"。这是"尊重已有偏好"的口径；如果发版说明想写"默认开"，可以提一句"以前关过的请到设置里再关一次"，或者由用户决定要不要迁移（目前没做迁移）。
- 新增自检 `--topmosttest`（`SelfTests/E2E/Topmost.cs`，13 条：默认开、开不写项、白板置顶、关掉 → 非置顶 + `WS_EX_APPWINDOW` + 落盘 `"0"`、弹框借还焦点不残留置顶、桌面仍置顶、再开恢复）。单测改名 `WindowZOrderPolicy_BoardPdfFollowPref_DesktopPptTopmost`，新增 `UiProfilePreferences_CanvasTopmost_DefaultOn_OffWritesZero`。截图 `设置-课件与白板-置顶默认开.png`。
- **这台虚拟机测不到的**（自检模式不跑任务栏 COM，也没有腾讯会议）：真实任务栏是否还被盖住、腾讯会议头像框 / 录屏条在关掉后是否显示在前面、副屏任务栏、Alt+Tab 切换。要真机确认。

### 6.3 呼出盘总开关

- 引擎侧（`Platform/Engine.Hotkey.cs`）：新属性 `RadialPaletteEnabled`（默认 `true`），落盘键 `radialPalette`（开不写项，关写 `"0"`）。关掉时：正在显示的盘立刻收掉（提示"呼出盘已关闭"），小白点隐藏（`Platform/AssistiveDot.cs` 的 `IsVisible` 加了这个条件），`Ctrl+Alt+Shift+Q` 不响应（`RunAction` 的 `RadialPalette` 分支），两指轻点 / 长按手势不呼出（`Input/Engine.TouchGestures.cs`）；**小白点自己的开关和扇区设置都保留**，重新打开即恢复。
- 设置页「快捷呼出」：在小白点一行上面新增「呼出盘（圆盘快捷菜单）」总开关（命中 id `479`，`InkUi/Panels/FullUi.Settings.cs`）。总开关关着时小白点那一行变灰、不可点，提示"呼出盘已关闭：小白点隐藏，快捷键和两指手势都不再呼出；下面的扇区设置会保留"（`InkUi/Framework/QuickRadialSettingsLayout.cs` 加 `MasterRow` / `MasterSwitch` 与布局）。
- 新增自检 `--radialmastertest`（`SelfTests/E2E/RadialMasterTest.cs`，20 条，含真实指针路径点总开关、出图 `reports/settings-quickradial-off.png`）。单测新增 `ToolbarSettings_QuickRadialMasterRow_AboveDotRow`、`UiProfilePreferences_RadialPalette_DefaultOn_OffWritesZero`；`ProfileTest` 的假宿主和 `SettingsAudit` 的假宿主补了默认值。截图 `设置-快捷呼出-呼出盘总开关默认开.png`、`设置-快捷呼出-总开关关掉后小白点一行变灰.png`。
- `Platform/Engine.Radial.cs` 改完**正好 800 行**（新文件行数上限），总开关属性放在 `Engine.Hotkey.cs`。**下次再往 `Engine.Radial.cs` 加东西要先腾行数。**

### 6.4 最终构建（2026-12-20 20:15 虚拟机时间）整套结果

包含 6.1–6.3 三条反馈。编译 `0 警告 / 0 错误`，`tools/check-all.ps1` **6/6 PASS**，主机与测试树 559 个文件按路径 + MD5 一致（`fsync.sh --dry` 待推送 0、仅虚拟机有 0）。每条交互自检用独立 `--data-dir`，日志副本在 `~/.cache/foundation/validation-final2/`。

| 自检 | 结果 |
| --- | --- |
| `--unittest`（全量 L1） | **166 通过 / 0 失败** |
| `--polylinetest` | **28 通过 / 0 失败** |
| `--topmosttest` | **13 通过 / 0 失败** |
| `--radialmastertest` | **20 通过 / 0 失败** |
| `--quickdisctest`（设置页快捷呼出回归） | **17 passed / 0 failed** |
| `--settingsaudit`（设置页 8.7 节新增 5 条） | **59 通过 / 0 失败** |
| `--startupcheck` | **8 通过 / 0 失败** |
| `--shapeaudittest` | **180 通过 / 0 失败** |
| `--shapepaneltest` | **55 通过 / 0 失败** |
| `--profiletest` | **168 passed / 0 failed** |
| `--paneltest`（exe 旁有 `pdfium.dll`） | **344 项通过 / 0 失败** |
| `--ppttest` | **236 项通过 / 0 失败** |
| `--doctest` | **194 通过 / 1 失败**；失败项「第 2 页画上屏 0/10000 像素」与原始 11.0.2 基线同环境对照**逐项相同**（基线同样 194/1） |

**`--doctest` 第一遍跑出 193/2，多了一条「穿透：板上的墨也让开」**：查了截图，不是产品回归——穿透时覆盖层全透明，屏幕露出的是虚拟机桌面，计划任务自带的黑色 `cmd.exe` 控制台窗口正好压在探针区，探针数"近黑像素"把控制台数成了板墨（让开前 1776 → 让开中 11620，窗口位置不压住时是 0）。已改运行器用 `conhost.exe --headless` 起任务（桌面上不再出现控制台窗口，见 6.5 和虚拟机交接文档 §9），改后连跑三遍都是 194/1。测试代码没动。

### 6.5 需要用户拍板 / 真机确认的

- **真机验收**（虚拟机测不了）：
  - 白板 / PDF 打开后任务栏不再盖住白板；关掉置顶后腾讯会议头像框、录屏条能显示在前面；副屏任务栏；Alt+Tab。
  - 触屏一体机上手指逐点画折线、点回起点闭合（手指闭合半径 18 逻辑像素的手感）；两指轻点 / 长按呼出盘在关闭总开关后确实不呼出。
  - 呼出盘总开关关着时 `Ctrl+Alt+Shift+Q` 的提示语（状态条"呼出盘已在设置里关闭"）在真机上是否看得清。
- **发版说明要写的两句**：①「白板 / PDF 窗口置顶」现在默认开启，以前手动关过的保持关闭；②「快捷呼出」里新增「呼出盘」总开关。
- **提交**：三条反馈的改动 + 第一轮的改动都在未提交的工作区里；怎么拆提交由用户定（建议按三条反馈各一个 commit，外加自检/文档）。
- **可选的后续**：折线 / 梯形 / 正多边形这些"只在图形页目录里出现"的卡片，点中后主条「图形」格不会高亮（`FullUi.HasShapeEntry` 只认 `IsShapeTool`）——11.0.2 本来就这样，这轮没动。
- **运行器**：`~/.cache/foundation/vmrunner/run-modes.ps1` 已改两处（见 6.4 和虚拟机交接文档 §9）：`Get-ScheduledTaskInfo.LastRunTime` 秒数不可靠导致无 `shutdown complete` 的模式要等满超时；`conhost --headless` 隐藏控制台窗口。

### 6.6 本轮改动的文件

产品代码：

- 折线：`InkEngine/Shapes/Engine.ShapeTools.cs`、`InkEngine/Input/Engine.Input.cs`、`InkEngine/Input/Engine.TouchGestures.cs`、`InkEngine/Platform/Engine.Hotkey.cs`、`InkEngine/Rendering/Overlay.Frame.cs`、`InkEngine/Rendering/Engine.UiBridge.cs`、`InkEngine/Platform/Engine.Update.cs`、`InkEngine/Ppt/Ppt.cs`、`InkEngine/DocCam/DocCamSession.cs`、`InkEngine/Shapes/Engine.Library.cs`、`InkEngine/Platform/Engine.Radial.cs`（Esc 回退分支的折线判断）
- 置顶：`InkEngine/Core/Engine.Host.cs`、`InkEngine/Input/Engine.Clipboard.cs`、`InkEngine/Platform/ConfigTransfer.cs`、`InkEngine/Platform/WindowZOrderPolicy.cs`（注释）、`InkEngine/Rendering/Ui.cs`（注释）、`InkUi/Framework/UiProfilePreferences.cs`、`InkUi/Shell/FullUi.cs`
- 呼出盘：`InkEngine/Platform/Engine.Hotkey.cs`、`InkEngine/Platform/Engine.Radial.cs`、`InkEngine/Platform/AssistiveDot.cs`、`InkEngine/Input/Engine.TouchGestures.cs`、`InkEngine/Rendering/Ui.cs`、`InkEngine/Rendering/UiHost.cs`、`InkEngine/Rendering/Engine.UiBridge.cs`、`InkUi/Framework/UiProfilePreferences.cs`、`InkUi/Framework/QuickRadialSettingsLayout.cs`、`InkUi/Panels/FullUi.Settings.cs`、`InkUi/Shell/FullUi.cs`

自检与模式入口：

- 新增：`InkTeach/SelfTests/E2E/Topmost.cs`（`--topmosttest`）、`InkTeach/SelfTests/E2E/RadialMasterTest.cs`（`--radialmastertest`）
- 修改：`InkTeach/SelfTests/E2E/ShapeAudit.cs`（`PolylineSelfTest`）、`InkTeach/SelfTests/E2E/SettingsAudit.cs`（8.7 节 + `RenderSettingsPng` 改 internal）、`InkTeach/SelfTests/E2E/ProfileTest.cs`（假宿主）、`InkTeach/SelfTests/Unit/UnitTests.Overlay.cs`、`UnitTests.UiProfilePrefs.cs`、`UnitTests.ToolbarSettings.cs`、`UnitTests.UiProfile.cs`、`UnitTestRunner.cs`、`InkTeach/DevTools/App.Dev.Geometry.cs`、`InkTeach/Host/App.Modes.Shape.cs`、`App.Modes.Sys.cs`、`App.Modes.Ui.cs`

文档与索引：`docs/module-map.md`、`docs/architecture.md`（ADR-007 补记）、`docs/test-playbook.md`（三行）、`docs/tree-map.md`、`docs/section-map.md`、`docs/state-map.md`（重新生成）。

截图：`reports/2026-12-20-用户反馈三条-截图/`（5 张）。

主机脚本（不在仓库里）：`~/.cache/foundation/fsync.sh`（MD5 比对）、`frun.sh`（新增）、`vmrunner/run-modes.ps1`（结束判定 + `conhost --headless`）、`vmrunner/treelist.ps1`（输出 MD5）。

### 6.7 审查后修复（2026-12-20 晚第二轮，4 条）与验证

用户源码审查提出 4 条（2 个 P1、2 个 P2），修复都在未提交的工作区里：

| # | 问题 | 修复 |
| --- | --- | --- |
| P1-1 | PPT 退出放映 / 换页 / 换稿时先保存再 `GotoPage` 提交折线草稿，草稿可能丢；换稿还可能把上一份的折线写进别的页槽 | `Ppt/Ppt.cs`：`SaveAllPptPages` 开头先 `PolylineFinish()`（仅当当前页是 PPT 页键）；外部翻页先 `PolylineFinish` 再 `SaveCurrentPptPage`；`SwitchPptDocument` 走 `SaveAllPptPages` |
| P1-2 | 误在真实安装目录跑 `--datapathprobe` 会直接写真实的 `InkTeach-data` | `SelfTests/E2E/DataPathProbe.cs`：自动探针要求数据目录为空或带所有权标记 `.datapath-probe-owned-v1`（内容 `InkTeach DataPathProbe v1`），否则拒绝并中止；显式目录也加了一条"拒绝没有所有权标记的已有数据目录"断言 |
| P2-3 | 工具栏撤销按钮不认折线草稿（`Ctrl+Z` 认） | `Rendering/Engine.UiBridge.cs` 的 `UndoFromUi` / `RedoFromUi` 与 `Engine.Hotkey.cs` 快捷键同一句：草稿期间撤掉上一个点、重做不作数；`UndoDepth` 草稿期间取顶点数 |
| P2-4 | 呼出盘 / 置顶两项默认开的键在 Profile 里缺键时继承旧全局镜像（Profile A 关 → 切到 B 也关） | `InkUi/Framework/UiProfilePreferences.cs` 的 `Resolve`：启用 Profile 偏好时，`canvasTopmost` / `radialPalette` 缺键取默认开（`true`），不再从旧 `settings` 继承；未启用 Profile 偏好时保持旧行为 |

回归断言已补：`--polylinetest` 新增"折线草稿：工具栏撤销可用、重做禁用 / 工具栏撤销：与快捷键一样撤掉一个顶点 / 工具栏重做：草稿期间不作数"（28 → **31** 条）；`--ppttest` 新增"折线翻页：上一页落盘时已收尾 / 折线换稿：旧稿批注已保存、新稿无旧折线 / 折线退出放映：最后一页已保存、桌面没有混入笔迹"（236 → **239** 项）；`UiProfilePreferences_RadialPalette_DefaultOn_OffWritesZero` 补"A Profile 关闭两项后，B Profile 缺键仍默认开启"；`--datapathprobe` 补所有权拒绝断言。

**第二轮最终构建（2026-12-20 21:15 虚拟机时间）验证结果**：编译 0 警告 / 0 错误，`check-all` 6/6 PASS；`--unittest` **166/0**；`--polylinetest` **31/0**；`--ppttest` **239/0**；`--topmosttest` 13/0；`--radialmastertest` 20/0；`--quickdisctest` 17/0；`--settingsaudit` 59/0；`--startupcheck` 8/0；`--shapeaudittest` 180/0；`--shapepaneltest` 55/0；`--profiletest` 168/0；`--paneltest` 344/0；`--doctest` 194/1（仅剩与基线相同的「第 2 页画上屏」）。

`--datapathprobe`（E 盘临时目录，跑完已删）：

| 场景 | 结果 |
| --- | --- |
| C 盘输出目录直接跑 | 3 通过 / 0 失败 / 1 跳过（新增"自动探针拒绝没有所有权标记的已有数据目录"通过） |
| E 盘全新目录第一次（写入） | **9/0**（新增 1 条断言） |
| E 盘全新目录第二次（读回） | **11/0** |
| E 盘预先放一份真实 `InkTeach-data\settings.json`（无所有权标记） | 退出码 1，**拒绝并中止**（3 通过 / 1 失败，失败项"安全检查：拒绝使用已有的真实数据目录"）；真实 `settings.json` 指纹跑前跑后一致、目录里没新增文件；HKCU Run 值未变 |

本轮日志归档在 `~/.cache/foundation/validation-fix1/`（探针日志已从 GBK 转 UTF-8）。收尾核对：无残留计划任务，已安装版 InkTeach PID 8656 未动，开机自启值未变，`fsync.sh --dry` 主机与测试树 559 个文件 0 差异。仍不提交、不推送、不发版。
