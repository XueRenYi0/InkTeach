# InkTeach 11.0.1 发布检查单

版本：`11.0.1`  
日期：2026-12-20  
类型：日常修复小版本（PPT 拆分栏透明小窗吞点击、放映期置顶礼让与运行日志丢失）

## 核心改动

- **修复 PPT 放映下工具栏按钮无响应与无法标注**：拆分翻页/缩放栏在穿透态改用紧贴本体的独立接输入小窗，互不遮挡主工具栏与红色「结束放映」按钮；隐藏翻页条时同步收起接输入小窗；穿透下非命中角透传不吞点击。
- **加固 PPT / WPS 放映期窗口置顶策略**：外部置顶礼让扫描跳过 Windows 任务栏与 `WS_EX_TRANSPARENT` 穿透浮层，遇到 PowerPoint / WPS 放映窗立即截断；前台为放映窗或任务栏时不再错误让路。
- **修复部分环境下导出运行日志缺失**：无控制台重定向时不再覆盖日志流，`inkteach.log` 保留 `[env]` 与 `[PPT]` 关键运行记录。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | PASS（6/6：0 新警告、tree/section/module 索引、headers、structure 基线） |
| AOT 门禁包 `--unittest WindowZOrder` | **1 通过 / 0 失败** |
| AOT 门禁包 `--ppttest` | **PASS：225 项通过 / 0 失败** |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：fps 119.9–120.2，记录平均 **1.09 ms**（最大 1.91 ms），总帧平均 **1.41 ms**（最大 2.22 ms），相对 11.0.0 基线 1.19 ms = **0.92 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：**9.57 ms / 1.15 个刷新周期 / 0 项失败**（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.97 ms**，均值 1.84 ms，P99 **8.54 ms**，样本 **1367** |

## 绿色版根目录核对

`dist\InkTeach-11.0.1-win-x64\` 根目录条目：

- `InkTeach.exe`（13,638,656 字节，第一眼可见）
- `assets\`
- `plugins\`
- `使用说明\`
- `LICENSE.txt`（35,149 字节）
- `PRIVACY.md`（3,535 字节）
- `THIRD-PARTY-NOTICES.md`（17,201 字节）

## 本地产物

- 绿色版：`dist\InkTeach-11.0.1-win-x64.zip`（16.3 MB，SHA256 `cd005c9c0fc86f65ef4e903c9c7e9bc1305e841d543b8c5e315fcd92e289eb1b`）
- 安装包：`dist\InkTeach-Setup-11.0.1.exe`（13.6 MB，SHA256 `ea8704d520d08b9db25869273290d40d818264c302a99276b4395e58a2557710`）
- AOT 门禁包：`dist\InkTeach-gate-win-x64\InkTeach.exe`（17.9 MB）

## 发布结果

- 源码提交：`4daf5e4`（11.0.1 修复）＋ `5eb4016`（更新清单与官网），tag `v11.0.1` 已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.0.1（7 个附件：zip、Setup、固定名副本、`update.json`）。
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.0.1（6 个附件 `http=200` 上传成功，镜像清单已更新为 `11.0.1`）。
- 官网 / OSS：`docs\release.json` 与官网版本已更新并随 `5eb4016` 提交；阿里云 OSS 部署因本机缺少 `tools\oss-site.local.json` 未执行（脚本跳过）。
- 更新清单：`update.json` version `11.0.1`，SHA256 `cd005c9c0fc8`。
