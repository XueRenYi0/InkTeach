# InkTeach 11.3.0 发布检查单

版本：`11.3.0`  
日期：2026-12-30  
类型：里程碑版本（「自习修仙」课堂静修与分贝系统 V1–V5 ＋ 高三自定义函数一体化公式编辑器与导数教学可视化三件套 M4）

## 核心改动

- **「自习修仙」课堂静修与实时分贝系统**：「更多」面板原「AI 出题」位升级为「自习修仙」，支持点击标题在「自习修仙 / 自习神器 / 自习静修」三名间自选记忆；实时分贝监测 + 宝石呼吸灯 + 无缝满屏四边警戒红光；老师讲题免检双保险（落笔 / 展台自动 20 秒 + 手动一键开关）；晚自习作息表与课间循环 + 宽容改错分级结算 + 2.0 史诗「三花聚顶 / 五气朝元」特效；4 套高中励志纯矢量 GPU 动态伴生壁纸（数海星穹星座点亮 / 墨韵青绿流萤 / 丹青修仙灵尘 / 墨黑极光）；九境长线修仙 + 防误触学年执教年谱（5 秒二次确认、永久留存可一键续修）；班级自定义 + 大考倒计时智能冲刺加速（考前 60 / 30 / 14 天阶梯加速 + 临考追赶配速最高 5×，确保大考前稳冲高段位）+ 课间 90 点分贝心电图战报卡 + 9 枚高中成就勋章 + 末段 10 分钟冲刺。
- **高三自定义函数一体化公式编辑器与导数教学可视化三件套**：支持 51 槽位触屏 / 键盘一体化公式浮层编辑器、自然书写容错、母图模板与历史记录；新增导函数 `y = f'(x)` 虚线叠加、零点与极值点自动扫描标注、水平穿线 `y = m` 交点红点与计数胶囊、参数 `a` 实时滑块联动；优化函数变换 2.0 与面板智能避让定位。
- 同步更新 9 语翻译、单元 / E2E 测试、文档索引（state-map / tree-map / section-map / module-map）与版本号 `11.3.0`。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，0 new warnings）**：发布前手动跑 32s，发布脚本内复跑 25s；build/warnings、tree-map（fresh，590 行）、section-map、module-map、headers、structure（baseline holds：78 large files，22 wide fields） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：自动执行记录平均 **1.25 ms**（最大 2.58 ms），总帧平均 1.58 ms（最大 3.05 ms），fps 119.7–120.1，相对 11.2.11 基线 1.20 ms = **1.04 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0；同参数门禁包显式复跑 **12.73 ms / 1.53 个刷新周期 / 0 项失败**（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.96 ms**，均值 1.64 ms，P99 **8.54 ms**，输入→收到消息 0.16 ms，Present→屏幕亮 14.94 ms，样本 **1384**（门槛 ≥ 100） |

> 说明：本次正式发版未传 `-SkipChecks`，`release.ps1` → `publish.ps1` 自动构建干净正式包 + 带真实 `plugins\` 的 AOT 门禁包并自动跑完三项门禁，全部 PASS。按最高原则 1 与本次发版单据，未额外跑 47 项全量自检，也未额外跑专项自检（功能由用户真机体验验收；新增 E2E / 单元测试已随代码提交）。

## 本地产物

- 绿色版：`dist\InkTeach-11.3.0-win-x64.zip`（17.0 MB，17,781,428 字节，SHA256 `FE502126EC1011D34A430F9E32500F70217348692F80B7027F723C54A2D3E56E`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.3.0.exe`（14.0 MB，14,727,103 字节，SHA256 `DD1FC4F4282E313BB31B68955539773B6EABA8920930D9E14CD7D2D719AB1BEA`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无 `SelfTests` / `DevTools` / `.pdb` 残留，无散落文件（`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`、`使用说明.txt` 均在 `使用说明\` 内）。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.3.0-win-x64.zip` 与 `InkTeach-Setup-11.3.0.exe` 两件正式产物。

## 发布结果

- 源码提交：`55d09855515d58a871651e1ee154ebbd2a65c8dc`（11.3.0 功能、9 语翻译、测试、索引与版本号）＋ `702559324b002729cc23b41d47e205c3d221dfb2`（11.3.0 更新清单与官网），tag `v11.3.0` 指向 `702559324b002729cc23b41d47e205c3d221dfb2` 并已推 `upstream/main`；归档提交为 `docs: 11.3.0 发布结果、性能与检查单`（本检查单所在提交）。
- 推送时按发布单据设置代理 `HTTP_PROXY` / `HTTPS_PROXY=http://127.0.0.1:54896`、`NO_PROXY=localhost,127.0.0.1,gitcode.com,api.gitcode.com`，`git push upstream main` 与 tag 均一次成功。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.3.0（3 个附件：`InkTeach-11.3.0-win-x64.zip`、`InkTeach-Setup-11.3.0.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.3.0（2 个附件上传 `http=200`：`InkTeach-11.3.0-win-x64.zip`、`InkTeach-Setup-11.3.0.exe`；镜像 `update.json` 已更新为 11.3.0）
- 更新清单：`update.json` version `11.3.0`，`stableVersion` `11.2.11`；官网 `docs\release.json`（稳定版 11.2.11 / 当前版 11.3.0）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
- jsDelivr 缓存刷新：已执行 `curl.exe --proxy http://127.0.0.1:54896` 刷新 `gh/XueRenYi0/InkTeach@main/update.json`，返回 `status: finished`（CF / FY 均 `true`，id `MiqbgXfVt1GZOsJ7`）。
