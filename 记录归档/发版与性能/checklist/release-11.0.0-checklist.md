# InkTeach 11.0.0 发布检查单

版本：`11.0.0`  
日期：2026-12-19  
类型：大版本里程碑（界面强自定义、小白点与统一呼出盘、翻页条九宫格与待机半透明、白板/PDF 非置顶、笔锋顺滑修复与全链路内存瘦身）

## 核心改动

- **全新悬浮工具栏与一键布局**：横条/竖条自由切换、可选图标文字、二级栏、4 根可拖拽分割线、60px 温润浮雕风格、5 套主流一键布局（希沃经典 / 大屏双侧 / 侧栏授课 / 极简演讲 / 一体跟随）与精简新用户默认。
- **悬浮小白点与新版统一呼出盘**：全屏自由拖动停靠的透明悬浮小白点，一键呼出新版双环 8 扇区呼出盘（与主栏 100% 同源图标、自由替换扇区、可选文字显示、设置页实时预览）。
- **翻页与缩放条升级**：总开关 + 3×3 九宫格位置（含左右对称/底角对称/跟随主栏两侧或上方）；新增**「翻页条待机半透明」**（默认开启可关，零离屏层直乘透明度，待机 42% 不遮底面文字、首点即翻页、稳态 0 FPS）；PPT 聚焦整合进缩放条；白板支持 100% 上下自由平移及放大后四向平移。
- **白板 / PDF 非置顶分层**：白板与 PDF 默认落入普通窗口层，不遮挡腾讯会议学生头像、共享条、录屏浮条与系统截图遮罩；设置页提供可选「白板 / PDF 窗口置顶」开关（默认关）。
- **笔锋顺滑修复与极致内存瘦身**：沿实际渲染点列弧长重算笔锋系数根治快写“针尖/鼠尾”；退出重模式 1.5s 自动归还内存（含 LOH 压缩 + DXGI Trim + 展台相册无感压实 + 空桌面零分块 + Win10 4GB 自适应档 + `GcLatency` 0 FPS 退出修复）。
- **效率与细节**：轻量配置导入导出（`.inkconfig.json`）、独立白板与视频展台桌面快捷图标、历史板书默认 1 年清理、图片复制白底、「更多」面板 4×2 规整布局与统一底栏三键、移除打包残留的废弃原型 `editor\` 目录（安装包瘦身至 13.5 MB）。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | PASS（6/6：0 新警告、tree/section/module 索引、headers、structure 基线） |
| AOT 门禁包 `--unittest` | **159 通过 / 0 失败** |
| AOT 门禁包 `--memreclaimtest` | **5/5 PASS**（WS 427.9 → **7.4 MB / -98.3%**；Private 421.6 → **131.4 MB / -68.8%**；空桌面分块=0） |
| AOT 门禁包 `--tapertest` | **16 通过 / 0 失败** |
| 核心 E2E 回归（JIT） | `--doctest` 195/0、`--ppttest` 208/0、`--profiletest` 166/0、`--settingsaudit` 54/0、`--radialtest` 47/0、`--traytest` 26/0、`--cardtest` 60/0、`--hidetest` 16/0、`--secondarytest` 17/0 |
| 视觉验收图板 `tools/verify.ps1 -Mode visual` | **10/10 PNG + gallery.html PASS**（已人工逐张复核） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：fps 119.8–120.1，记录平均 **1.19 ms**，总帧平均 **1.53 ms**，相对 10.6.4 基线 0.99 ms = **1.20 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：**9.10 ms / 1.09 刷新周期 / 0 项失败** |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **1.02 ms**，均值 1.67 ms，P99 **8.40 ms**，样本 **1350** |

## 本地产物

- 绿色版：`dist\InkTeach-11.0.0-win-x64.zip`（16.3 MB，SHA256 `98e47b2048ec228e5596c0f6af34ec46d2cf1497de91b43de7ec693169017ae5`）
- 安装包：`dist\InkTeach-Setup-11.0.0.exe`（13.5 MB，SHA256 `5b9d54435ef78ecac4ac0f6819b02183e75f591e393963462f5688a5efa7ca50`）
- AOT 门禁包：`dist\InkTeach-gate-win-x64\InkTeach.exe`（17.9 MB）

## 发布结果

- 源码提交：`da16ac2`（11.0.0 核心改动与归档）＋ `06f1e57`（更新清单与官网），tag `v11.0.0`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.0.0（附件含 zip、Setup、固定名副本、`update.json`）。
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.0.0（全部 6 个附件 `http=200` 上传成功，镜像清单已更新为 `11.0.0`）。
- 更新清单：`update.json` version `11.0.0`，SHA256 `98e47b2048ec228e5596c0f6af34ec46d2cf1497de91b43de7ec693169017ae5`。

