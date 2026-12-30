# InkTeach 11.3.3 发布检查单

版本：`11.3.3`  
日期：2026-12-30  
类型：体验与性能打磨版本（「自习修仙」2.0 立体声音效、352u 高清晰分组设置面板与低配后台全自动省电）

## 核心改动

- **「自习修仙」2.0 立体声物理建模音效（44.1 kHz Stereo，纯内存零外置文件）**：
  - **三花聚顶**：Karplus-Strong 古筝滑音起手 + 玉质风铃微鸣 + SVF 仙气扫频涌动 + 左/右/中三花声场绽放 + Schroeder 殿堂混响，圆满收官叠加低频金光冲击波与星光碎铃；
  - **五气朝元**：木/火/土/金/水五音在立体声场盘旋流转，叠加双拍频青铜大钟余韵；破境成功叠加清亮升华玉磬；
  - **警戒音**：升级为立体声温润木鱼双叩（仍默认关闭）。
- **设置面板高清晰重构（`352u` 分组卡片设计）**：
  - **防误关交互**：顶栏右上角 **`×`** 改为**只收起下方设置面板**（保留角落实时分贝徽章继续运行）；所有 3 个页签共享底栏，右下角提供清晰珊瑚红 **`退出悬浮窗`** 按钮用于彻底关闭分贝监测；
  - **清晰视觉层次**：新建 [NoisePopoverRender.cs](../../../src/InkEngine/Classroom/NoisePopoverRender.cs)，采用凹槽分段页签栏、分组卡片小标题、柔和状态点开关胶囊（`●` 开 / `○` 关）、一体化步进条与唯一主按钮；第 2、3 页签严格等高（`487u`）切换零跳动。
- **低配机与 4K 屏 100% 后台全自动省电**：
  - 移除手动「省电：自动/开/关」按钮，面板只留课堂直接调节项；低内存、帧高压或 4K 屏下自动降帧（壁纸 200ms / 4K 125ms）并启用 4K 半分辨率静态壁纸缓存（显存省 75%），同时将壁纸伴生光晕画刷改为单位圆零分配缓存。
- 同步更新 9 语翻译、单元测试、E2E、文档索引（module-map / section-map / tree-map）与版本号 `11.3.3`。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，0 new warnings）**：发布前手动跑 16s，发布脚本内复跑 38s；build/warnings、tree-map（fresh，593 行）、section-map、module-map、headers、structure（baseline holds：78 large files，22 wide fields） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：17 条 fps 行（119.7–120.2），记录平均 **1.30 ms**（最大 2.86 ms），总帧平均 1.69 ms（最大 3.25 ms），相对 11.3.2 基线 1.20 ms = **1.08 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0；同步 `latency-gate` 实测 `Present→屏幕亮` **10.29 ms**（≈ 1.24 帧，门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.97 ms**，均值 1.87 ms，P99 **8.49 ms**，输入→收到消息 0.15 ms，Present→屏幕亮 10.29 ms，样本 **1398**（门槛 ≥ 100） |
| 功能专项自检（发版前已完成） | `--unittest NoiseMeter` **10/10**、`--noisetest` **77/77**、`--langaudit` **9 语 × 812 keys 0 缺失**、`--noiseshow` **24 张 PNG 全量出图并高清审图** |

> 说明：本次正式发版未传 `-SkipChecks`，`release.ps1` → `publish.ps1` 自动构建干净正式包 + 带真实 `plugins\` 的 AOT 门禁包并自动跑完三项门禁，全部 PASS。

## 本地产物

- 绿色版：`dist\InkTeach-11.3.3-win-x64.zip`（17.0 MB，17,825,054 字节，SHA256 `E0A6F4244B2745689993CE764738C1375AB8BE94E7F79D21AAE214BC685770CF`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.3.3.exe`（14.1 MB，14,756,380 字节，SHA256 `0231A9A7E70D7893680008BE2289E6A2E05BFFE485D67C32C0383A2EB6A561AF`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无 `SelfTests` / `DevTools` / `.pdb` 残留。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.3.3-win-x64.zip` 与 `InkTeach-Setup-11.3.3.exe` 两件正式产物。

## 发布结果

- 源码提交：`70650dc1af042f8c1708f60a5e9a59c0680d2442`（11.3.3 音效 2.0、352u 分组面板重构、后台全自动省电、9 语翻译、测试、索引与版本号）＋ `72f07a169a85e65c91ccccab4045a9520bbfce57`（11.3.3 更新清单与官网），tag `v11.3.3` 指向 `72f07a169a85e65c91ccccab4045a9520bbfce57` 并已推 `upstream/main`；归档提交为 `docs: 11.3.3 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.3.3（3 个附件：`InkTeach-11.3.3-win-x64.zip`、`InkTeach-Setup-11.3.3.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.3.3（2 个附件上传 `http=200`：`InkTeach-11.3.3-win-x64.zip`、`InkTeach-Setup-11.3.3.exe`；镜像 `update.json` 已更新为 11.3.3）
- 更新清单：`update.json` version `11.3.3`，`stableVersion` `11.3.2`；官网 `docs\release.json`（稳定版 11.3.2 / 当前版 11.3.3）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：已执行 `curl.exe -s --max-time 25 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回 `status: finished`（CF / FY 均 `true`，id `7r0Gnu6LoUfJPbdZ`，timestamp `2026-12-30T14:13:12.394Z`）。
