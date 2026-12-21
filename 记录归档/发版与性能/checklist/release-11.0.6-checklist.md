# InkTeach 11.0.6 发布检查单

版本：`11.0.6`  
日期：2026-12-21  
类型：日常修复（视频展台选择/图形/分辨率 + 图形与收藏面板尺寸调整）

## 核心改动

- **视频展台选择工具不再拖走画面**：删掉放大后把 `Marquee` 当平移的条件；放大后拖画面统一走「移动」。
- **视频展台图形功能恢复**：展台模式下主界面 `FullUi` 的可见性/接输入小窗/命中测试全部隐藏，避免隐藏的主界面底栏吃掉展台「图形」格、图形浮层与设置面板点击。
- **视频展台分辨率切换修复**：优先按目标尺寸协商（RGB32 → 原生类型转换 → 目标尺寸 YUY2/NV12 → 不限尺寸兜底）；切换失败或设备实际分辨率不符时自动回退旧档并提示；重复选择当前分辨率直接收起下拉。
- **视频展台清晰度**：默认打开不再固定 1920×1080，改为使用设备最大可用分辨率（2K/4K 展台保留清晰度）。
- **图形页卡片改 56×56**：9 列 × 5 行一次展示 45 张，间距 6，默认面板约 576×394；小样框 34×32、线宽 1.85、圆角 7。
- **收藏页保持 84×92**：缩略图内容区约 72×80 不变；面板宽度按图形卡 `56+6` 统一吸附，切换页签宽度不抖动；`libVer=3` 迁移旧 72×82 尺寸配置。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | PASS（6/6） |
| 开发版 `--unittest` | **166 通过 / 0 失败** |
| 开发版 `--shapepaneltest` | **55 通过 / 0 失败** |
| 开发版 `--shapeaudittest` | **180 通过 / 0 失败** |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：记录平均 **1.05 ms**（最大 1.61 ms），总帧平均 1.32 ms，相对 11.0.5 基线 0.94 ms = **1.12 倍** |
| AOT 上屏延迟门禁 `--photongate` | **PASS** |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.8 ms**，均值 1.33 ms，P99 **8.73 ms**，样本 **1343** |

## 本地产物

- 绿色版：`dist\InkTeach-11.0.6-win-x64.zip`（16.3 MB，SHA256 `8EE4AF2A0C216530040DABC4CD30C354ABBD415429BD798D2C7A1FFCD1DF0786`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.0.6.exe`（13.6 MB，SHA256 `554E323824614055FFF6C9FE1D6DB42D317FA19E38EF287F0E066D2737873C97`）
- AOT 门禁包：`dist\InkTeach-gate-win-x64\InkTeach.exe`（18.0 MB）

## 发布结果

- 源码提交：`588f936`（11.0.6 修复）＋ `5b4eb83`（更新清单与官网），tag `v11.0.6` 已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.0.6
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.0.6（6 个附件 `http=200`）
- 更新清单：`update.json` version `11.0.6`，`stableVersion` `11.0.5`，SHA256 `8ee4af2a0c21…`。
- 官网：`docs\release.json` `latest` 更新为 `11.0.6`；OSS 因缺少 `tools\oss-site.local.json` 跳过。
