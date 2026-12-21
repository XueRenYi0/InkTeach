# InkTeach 11.0.5 发布检查单

版本：`11.0.5`  
日期：2026-12-21  
类型：紧急修复（反斜杠 ZIP 条目导致自动更新失败 + 隐藏旧备份 Toast）

## 核心改动

- **修复自动更新失败 `Invalid relative path: assets\InkTeach-Board.ico`**：根因是 Windows PowerShell 5.1 的 `Compress-Archive` 把 zip 条目名写成反斜杠，旧换壳脚本安全路径校验要求正斜杠；`publish.ps1` 改为手动 `ZipArchive` 压缩并统一正斜杠条目；换壳脚本同时兼容反斜杠归一化。
- **紧急稳定通道**：本版 `update.json` 的 `stableVersion` 直接等于 `11.0.5`，让 11.0.3 / 11.0.4 用户通过后台稳定提示或主动检查都能直接升到 11.0.5；下一版起恢复正常落后一版。
- **隐藏旧备份 Toast**：不再显示“检测到旧更新备份，已原样保留…”提示。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | PASS（6/6） |
| 开发版 `--updatetest` | **61 通过 / 0 失败**（新增反斜杠 ZIP 条目更新回归） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：记录平均 **0.94 ms**（最大 1.36 ms），总帧平均 1.22 ms，相对 11.0.4 基线 0.97 ms = **0.96 倍** |
| AOT 上屏延迟门禁 `--photongate` | **PASS** |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.83 ms**，均值 1.63 ms，P99 **8.47 ms**，样本 **1340** |

## 本地产物

- 绿色版：`dist\InkTeach-11.0.5-win-x64.zip`（16.3 MB，SHA256 `E4674E50067F5FA8B21A76EEF80928C141B6ADA22E525F050E9CB61A5B57B4C6`；zip 内 0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.0.5.exe`（13.6 MB，SHA256 `65E56DA5F3376187A96271BC8EEC8F4AD9DDD32F6F569B1B6E13F4608F3B15EB`）
- AOT 门禁包：`dist\InkTeach-gate-win-x64\InkTeach.exe`（18.0 MB）

## 发布结果

- 源码提交：`3d92818`（11.0.5 修复）＋ `2464130`（更新清单与官网），tag `v11.0.5` 已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.0.5
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.0.5（6 个附件 `http=200`，镜像清单更新为 `11.0.5`）
- 更新清单：`update.json` version `11.0.5`，`stableVersion` `11.0.5`（紧急稳定指针），SHA256 `e4674e50067f`。
- 官网：`docs\release.json` 更新为 `11.0.5`；OSS 因缺少 `tools\oss-site.local.json` 跳过。
