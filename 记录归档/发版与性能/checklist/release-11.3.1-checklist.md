# InkTeach 11.3.1 发布检查单

版本：`11.3.1`  
日期：2026-12-30  
类型：修复版本（课件改字保存保留旧批注、损坏/占用批注保护、修复 `-x²` 负号优先级、PPT 放映自动保存、关机前笔迹落盘 5 条核心修复）

## 核心改动

- **课件改字再保存不丢旧批注**：通过 `.pptx` 幻灯片 `creationId` / 内容 CRC 与 `.pdf` 永久 `/ID` 识别同一份课件的二次编辑保存，不再误判为“换了文件”而归档隐藏旧批注；真正换成同名新课件时仍自动归档隔离。
- **损坏或被占用批注文件绝不误删覆盖**：读盘增加瞬态重试（抗杀软/网盘短暂占用）；文件确实读不出时不再当作空页覆盖或删除，而是保留原文件并提示；再次写入或明确清空时自动将原文件安全另存至 `unreadable-*` 目录，清空也不误删归档。
- **修复函数作图 `-x²` 开口画反问题**：修正一元负号与乘方优先级，`-x²` / `-x^2` 正确按 `-(x^2)` 绘制，同时保持 `(-x)^2`、`2^-x`、`2^3^x` 运算符合标准数学规则。
- **修复关闭「恢复上次板书」后 PPT 放映不定时保存**：PPT 放映中的周期自动保存独立跟随「自动保存墨迹」开关，不再受白板「恢复上次板书」开关牵连，且停笔空闲无新帧时也会按时落盘。
- **关机或注销前自动保存全部笔迹**：响应系统 `WM_ENDSESSION`，除保存设置外同步完成文本框提交、文档/PPT 批注、阅读进度、白板自动存档与历史快照落盘（3 秒写盘上限兜底）。
- 同步更新 9 语翻译、单元测试、文档索引（state-map / tree-map / section-map / module-map）与版本号 `11.3.1`。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，0 new warnings）**：发布前手动跑 21s，发布脚本内复跑 23s；build/warnings、tree-map（fresh，591 行）、section-map、module-map、headers、structure（baseline holds：78 large files，22 wide fields） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：自动执行记录平均 **1.21 ms**（最大 2.73 ms），总帧平均 1.54 ms（最大 3.09 ms），fps 119.9–120.4，相对 11.3.0 基线 1.25 ms = **0.97 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0；同参数门禁包显式复跑 **10.44 ms / 1.25 个刷新周期 / 0 项失败**（门槛 ≤ 3 个刷新周期；均值 10.44 ms，中位 10.18 ms，P90 11.25 ms，P95 11.26 ms，P99 22.39 ms，最大 22.39 ms，抓到 31 次变色） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.9 ms**，均值 1.76 ms，P99 **9.47 ms**，输入→收到消息 0.15 ms，Present→屏幕亮 10.24 ms，样本 **1391**（门槛 ≥ 100） |
| 真机回归 / 专项自检（修复阶段已完成） | `--unittest` **333/333**、`--notetest` **23/23**、`--ppttest` **249/249**、`--conicpaneltest` **469/469**、`--recoverytest` **18/18**、`--langaudit` **9 语 0 缺失** |

> 说明：本次正式发版未传 `-SkipChecks`，`release.ps1` → `publish.ps1` 自动构建干净正式包 + 带真实 `plugins\` 的 AOT 门禁包并自动跑完三项门禁，全部 PASS。按最高原则 1 与本次发版单据，发版流程未额外跑 47 项全量自检；5 条修复的真机回归与上述专项测试已在修复提交前完成。

## 本地产物

- 绿色版：`dist\InkTeach-11.3.1-win-x64.zip`（17.0 MB，17,797,027 字节，SHA256 `F122501BF3FBB567807D96BE065CCEA852C6934069C7302F16F50DBF98FE9591`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.3.1.exe`（14.0 MB，14,735,252 字节，SHA256 `802D6AF9FB21F79C8906DF248141D33CE589F1F1F2E332C70F420DA73C68CC0A`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；无 `SelfTests` / `DevTools` / `.pdb` 残留，无散落文件（`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`、`使用说明.txt` 均在 `使用说明\` 内）。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.3.1-win-x64.zip` 与 `InkTeach-Setup-11.3.1.exe` 两件正式产物。

## 发布结果

- 源码提交：`b4ec1b0b246b2b1a6f75006346e97c499f8400d0`（11.3.1 5 条修复、9 语翻译、单测、索引与版本号）＋ `3d7b707961895137ea37877bc2c5b7aa273a9fc5`（11.3.1 更新清单与官网），tag `v11.3.1` 指向 `3d7b707961895137ea37877bc2c5b7aa273a9fc5` 并已推 `upstream/main`；归档提交为 `docs: 11.3.1 发布结果、性能与检查单`（本检查单所在提交）。
- 推送时按发布单据设置代理 `HTTP_PROXY` / `HTTPS_PROXY=http://127.0.0.1:54896`、`NO_PROXY=localhost,127.0.0.1,gitcode.com,api.gitcode.com`，`git push upstream main` 与 tag 均一次成功。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.3.1（3 个附件：`InkTeach-11.3.1-win-x64.zip`、`InkTeach-Setup-11.3.1.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.3.1（2 个附件上传 `http=200`：`InkTeach-11.3.1-win-x64.zip`、`InkTeach-Setup-11.3.1.exe`；镜像 `update.json` 已更新为 11.3.1）
- 更新清单：`update.json` version `11.3.1`，`stableVersion` `11.3.0`；官网 `docs\release.json`（稳定版 11.3.0 / 当前版 11.3.1）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
- jsDelivr 缓存刷新：已执行 `curl.exe --proxy http://127.0.0.1:54896`（环境变量代理方式）刷新 `gh/XueRenYi0/InkTeach@main/update.json`，返回 `status: finished`（CF / FY 均 `true`，id `q8iyepDVV8xhMTfT`，timestamp `2026-12-30T10:20:34.865Z`）。
