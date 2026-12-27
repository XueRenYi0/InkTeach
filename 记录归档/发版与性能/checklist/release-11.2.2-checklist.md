# InkTeach 11.2.2 发布检查单

版本：`11.2.2`  
日期：2026-12-27  
类型：日常小版本（手写停顿识别升级与智能笔模式 + 三态窗口置顶防任务栏遮挡 + 右键打开方式默认开启 + 设置页精简）

## 核心改动

- **手写停顿识别升级 & 新增「智能笔」模式**：新增单笔箭头（含长直线末端小回钩精准识别）、梯形（等腰 / 直角规整）、菱形、2～3 段折线（直角自动吸正）与扇形识别；停顿成型后支持不抬笔直接拖拉微调并联动几何吸附；画笔属性卡底部新增紧凑单行三态 `[ 自由 | 停顿成型 | 智能笔 ]` 与 `ⓘ` 全部 16 项可识别图形说明；智能笔抬笔即成型并在主条画笔格左上角亮起高清矢量 `✦` 角标。
- **三态窗口置顶与系统任务栏遮挡彻底修复**：开置顶白板 / PDF / 展台严格稳居最顶层并持久化 `MarkFullscreen(true)`；关置顶白板 / PDF / 展台对齐 PPT 标准全屏应用窗且失活不撤销全屏标记；白板 / PDF / 展台下收起多余的 `_uiInputHwnd`，桌面穿透下全屏遮罩顶边自动内缩 1px 避开 Shell 精确全屏惩罚，全部辅助输入窗补齐 `WM_POINTERACTIVATE -> PA_NOACTIVATE`，并新增 `IsBelowSystemTaskbar()` + 600ms 快速守护自愈。
- **PDF / PPT 右键打开方式默认开启**：首次运行自动为当前用户注册右键菜单（免管理员权限），手动关闭后记住偏好。
- **设置页精简**：移除与画笔属性卡重复的「停顿成型」开关，保留唯一清晰入口；老配置自动迁移兼容。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，71s）**：build/warnings（0 new warnings）、tree-map、section-map、module-map、headers、structure（baseline holds） |
| 零窗口单测 `--unittest` | **PASS**：294 passed / 0 failed（含 `WindowZOrderPolicy` 新增 4 项策略断言） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：记录平均 **1.20 ms**（最大 1.76 ms），总帧平均 1.53 ms（最大 2.17 ms），fps 119.9–120.2，相对 11.2.1 基线 1.14 ms = **1.05 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**（`exit=0`，门槛 ≤ 3 个周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.97 ms**，均值 1.85 ms，P99 **8.83 ms**，输入→收到消息 0.15 ms，Present→屏幕亮 9.93 ms，样本 **1349**（门槛 ≥ 100） |

## 本地产物

- 绿色版：`dist\InkTeach-11.2.2-win-x64.zip`（16.6 MB，17,453,605 字节，SHA256 `FDFEB0C32CB18D22B067EAAC749050BF45AE15DC67A99C498407F1253CC47899`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.2.exe`（13.8 MB，14,506,551 字节，SHA256 `ECEC6FEB1489D73F1AC328F1EA10E2DC5F8EF247763D4184474C9B5D9B40A0A4`）
- 绿色版根目录条目人工过目：顶层共 7 个条目——`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无新增散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 8 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.2-win-x64.zip` 与 `InkTeach-Setup-11.2.2.exe` 两件正式产物。

## 发布结果

- 源码提交：`c3478b77`（11.2.2 功能）＋ `bbb7b898`（11.2.2 更新清单与官网），tag `v11.2.2` 指向 `bbb7b898` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.2（3 个附件：`InkTeach-11.2.2-win-x64.zip`、`InkTeach-Setup-11.2.2.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.2（2 个附件上传 `http=200`：`InkTeach-11.2.2-win-x64.zip`、`InkTeach-Setup-11.2.2.exe`；镜像 `update.json` 已更新为 11.2.2）
- 更新清单：`update.json` version `11.2.2`，`stableVersion` `11.2.1`；官网 `docs\release.json`、`docs\index.html`、`docs\sitemap.xml` 已同步（扫 17 个文件无写死版本号）。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
