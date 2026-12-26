# InkTeach 11.2.0 发布检查单

版本：`11.2.0`  
日期：2026-12-26  
类型：重大功能版本（初高中数学图形体系全面升级）

## 核心改动

- **坐标系 2.0 与智能数轴**：独立坐标系合卡回归极简默认，四向独立拉轴，网格 / 刻度 / 数字 / `y = x` / 象限 / 复平面统一面板；智能数轴回归，支持集合区间阴影、开闭端点与射线模式。
- **几何关系吸附 2.0**：直线 / 箭头 / 折线支持垂直垂足（带直角符）、平行、圆相切、共线延长自动吸附。
- **高中立体几何 2.0 与空间建系**：立体面板 17→9 瘦身；长方体统一「先底面后拉高」；全系立体专属几何控制点（隐藏四边拉伸 + 触屏角柄避让）；三维感外接球、高线垂足、轴截面、球截面高度拖动；圆柱 / 圆锥 / 圆台贴右母线实时展开图；高考 4 大奇特三棱锥一键切换；空间直角坐标系 1 秒建系吸附与 `xOy` 坐标面。
- **平面几何 2.0 与高中专题补全**：三角形 / 圆统一面板；单位圆 16 特殊角吸附、彩色正余切线、根式读数；正态分布曲线 `μ/σ` 手柄、`3σ` 标尺与精确区间概率；全系函数通用动切线、三次函数、自定义函数表达式；圆锥曲线焦点弦 / 中点弦；平面向量合成、减法与投影。
- **课堂效率增强**：一键标顶点字母；面板「设为默认样式」开关记忆；收藏库一键导入 6 组初高中数学常用模板。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1`（功能提交前） | **PASS（6/6，29s）** |
| `tools/check-all.ps1`（`publish.ps1` 内） | **PASS（6/6，25s）** |
| 开发版 `--unittest` | **286 通过 / 0 失败**（1698 ms） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：记录平均 **1.12 ms**（最大 1.54 ms），总帧平均 1.42 ms（最大 1.85 ms），fps 119.8–120.1，相对 11.1.0 基线 1.09 ms = **1.03 倍** |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：复跑读数 **9.69 ms / 1.16 个刷新周期 / 0 项失败**（门槛 ≤ 3 个周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.89 ms**，均值 1.47 ms，P99 **8.42 ms**，输入→收到消息 0.16 ms，Present→屏幕亮 9.28 ms，样本 **1334**（门槛 ≥ 100） |

## 本地产物

- 绿色版：`dist\InkTeach-11.2.0-win-x64.zip`（16.6 MB，17,391,065 字节，SHA256 `9752EE5F8999688FDBAB428435792713CE545CE82DBE8948AD0E0A6FD3A9FC34`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.0.exe`（13.8 MB，14,467,104 字节，SHA256 `D16B66EA10D9EF6CCDDC129707B1AC0194DB3BD8C4A78772F02B0D8A7E6081D8`）
- 固定名副本：`dist\InkTeach-win-x64.zip`、`dist\InkTeach-Setup.exe`、`dist\InkTeach-full-win-x64.zip`、`dist\InkTeach-Full-Setup.exe`（与版本产物同字节）
- AOT 门禁包：`dist\InkTeach-gate-win-x64\InkTeach.exe`（19.94 MB，版本 `11.2.0+9f598fc1c8f257ef214229d4e646c593e9806ee1`）
- 绿色版根目录条目人工过目：`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；与 11.1.0 一致，无新增散落文件（协议类文件仍在根目录，`publish.ps1` 现状未改，未阻塞本次发版）。

## 发布结果

- 源码提交：`9f598fc1`（11.2.0 功能）＋ `e3aa689d`（11.2.0 更新清单与官网），tag `v11.2.0` 指向 `e3aa689d` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.0（7 个附件：版本 zip / Setup、固定名 zip / Setup、full 别名 zip / Setup、update.json）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.0（6 个附件上传 `http=200`，镜像 `update.json` 已更新为 11.2.0）
- 更新清单：`update.json` version `11.2.0`，`stableVersion` `11.1.0`（稳定包指针沿用 11.1.0，sha256 `102b334fa592…`），当前版 SHA256 `9752ee5f8999…`。
- 官网：`docs\release.json` latest `11.2.0`（2026-12-26）/ 稳定 `11.1.0`（2026-12-25），`docs\index.html` JSON-LD / 首屏兜底与 `docs\sitemap.xml` 已同步；OSS 因缺少 `tools\oss-site.local.json` 跳过。
