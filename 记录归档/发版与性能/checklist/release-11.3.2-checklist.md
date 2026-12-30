# InkTeach 11.3.2 发布检查单

版本：`11.3.2`  
日期：2026-12-30  
类型：功能版本（「自习修仙」新增古风五声音阶仙侠音效与双开关独立控制）

## 核心改动

- **「自习修仙」新增纯内存实时合成古风五声音阶音效**（零外置音频素材、不增大安装包）：
  - **三花聚顶**：D 调古筝五声音阶三段递进泛音 + 编钟圆满暖和弦；降档成两花 / 一花时音阶柔和收敛，未聚顶时轻沉余钟；
  - **五气朝元**：C 调五音（宫商角徵羽）流转琶音 + 浑厚青铜大钟共鸣和弦，按 5~0 气分级变化；
  - **破境成功**：在圆满和弦上叠加清亮玉磬升华高音琶音；
  - **警戒音升级**：超标 5 秒触红提示音由系统音升级为克制温润的轻木鱼双叩。
- **音效双开关独立分离（均持久化记忆）**：
  - 「监测」页签 **「警戒音」** 继续默认关闭（不打扰自习）；
  - 「作息壁纸」页签新增 **「特效音」** 开关并默认开启：正式下课与点「预览圆满特效」即时奏响，停止预览或关闭分贝仪立即静默止音。
- 同步更新 9 语翻译、单元测试、E2E、文档索引（module-map / section-map / tree-map）与版本号 `11.3.2`。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，0 new warnings）**：发布前手动跑 30s，发布脚本内复跑 25s；build/warnings、tree-map（fresh，592 行）、section-map、module-map、headers、structure（baseline holds：78 large files，22 wide fields） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：自动执行记录平均 **1.20 ms**（最大 2.64 ms），总帧平均 1.53 ms（最大 3.00 ms），fps 119.9–120.1，相对 11.3.1 基线 1.21 ms = **0.99 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0；同参数门禁包显式复跑 **10.98 ms / 1.32 个刷新周期 / 0 项失败**（门槛 ≤ 3 个刷新周期；均值 10.98 ms，中位 10.58 ms，P90 11.56 ms，P95 14.86 ms，P99 22.98 ms，最大 22.98 ms，抓到 31 次变色） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.96 ms**，均值 1.66 ms，P99 **8.94 ms**，输入→收到消息 0.16 ms，Present→屏幕亮 10.78 ms，样本 **1389**（门槛 ≥ 100） |
| 功能专项自检（功能阶段已完成） | `--unittest NoiseMeter` **10/10**、`--noisetest` **76/76**、`--langaudit` **9 语 × 802 keys 0 缺失** |

> 说明：本次正式发版未传 `-SkipChecks`，`release.ps1` → `publish.ps1` 自动构建干净正式包 + 带真实 `plugins\` 的 AOT 门禁包并自动跑完三项门禁，全部 PASS。按最高原则 1 与本次发版单据，发版流程未额外跑 47 项全量自检；音效与双开关相关的专项自检与验证已在功能提交前完成。

## 本地产物

- 绿色版：`dist\InkTeach-11.3.2-win-x64.zip`（17.0 MB，17,807,431 字节，SHA256 `0873D7ABAEAF9BCA8102435E243876DEF943C5D72F1CD396690839826A93A7DB`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.3.2.exe`（14.1 MB，14,741,345 字节，SHA256 `A2FD23525EB80FDA7A4D433369BA40982315461BD4D111A6149031CE14A3D94C`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无 `SelfTests` / `DevTools` / `.pdb` 残留，无散落文件（`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`、`使用说明.txt` 均在 `使用说明\` 内）。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.3.2-win-x64.zip` 与 `InkTeach-Setup-11.3.2.exe` 两件正式产物。

## 发布结果

- 源码提交：`d4c4ee521df7e92b35934d0582ffd4eccda362e5`（11.3.2 音效与双开关、9 语翻译、单测/E2E、索引与版本号）＋ `d5a16dfb9b3ac52328db69314e8e7cf45aba5779`（11.3.2 更新清单与官网），tag `v11.3.2` 指向 `d5a16dfb9b3ac52328db69314e8e7cf45aba5779` 并已推 `upstream/main`；归档提交为 `docs: 11.3.2 发布结果、性能与检查单`（本检查单所在提交）。
- 推送时按发布单据设置代理 `HTTP_PROXY` / `HTTPS_PROXY=http://127.0.0.1:54896`、`NO_PROXY=localhost,127.0.0.1,gitcode.com,api.gitcode.com`，`git push upstream main` 与 tag 均一次成功。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.3.2（3 个附件：`InkTeach-11.3.2-win-x64.zip`、`InkTeach-Setup-11.3.2.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.3.2（2 个附件上传 `http=200`：`InkTeach-11.3.2-win-x64.zip`、`InkTeach-Setup-11.3.2.exe`；镜像 `update.json` 已更新为 11.3.2）
- 更新清单：`update.json` version `11.3.2`，`stableVersion` `11.3.1`；官网 `docs\release.json`（稳定版 11.3.1 / 当前版 11.3.2）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
- jsDelivr 缓存刷新：已执行 `curl.exe -s --max-time 25 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`（环境变量代理 `127.0.0.1:54896`），返回 `status: finished`（CF / FY 均 `true`，id `98H3anWcDuMai0Sh`，timestamp `2026-12-30T12:35:56.480Z`）。
