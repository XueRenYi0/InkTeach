# InkTeach 11.0.4 发布检查单

版本：`11.0.4`  
日期：2026-12-21  
类型：日常修复小版本（属性卡片输入与锁定显示修复、稳定版更新通道）

## 核心改动

- **属性卡片 / 调色板输入地盘精准化**：界面可交互区域按主条、属性卡片、取色板、字号菜单等各自真实矩形上报，接输入小窗用窗口 region 挖掉并集空白；卡片左右两侧、拖走后新位置两侧与原位置恢复可落笔；调色板 / 字号菜单外点不吞第一笔。
- **锁定属性卡片显示自身工具状态**：锁定画笔卡片切到橡皮 / 荧光笔等工具时，粗细选中点仍按 `PenWidth` 与画笔档表显示；荧光笔 / 激光 / 文本卡片同样按自身工具取颜色与宽度。
- **更新机制稳定版通道**：`update.json` 新增 `stableVersion / stableUrl / stableCn / stableSha256 / stableNotes`；后台静默检查只提示稳定版（落后一版、不自动安装），主动「检查更新」查最新版；底部按钮随状态显示「检查更新 / 安装更新 / 下载中 / 重启更新」；官网主下载默认上一版稳定包，当前版存 `release.json.latest`。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | PASS（6/6：0 新警告、tree/section/module 索引、headers、structure 基线） |
| 开发版 `--updatetest` | **60 通过 / 0 失败**（含稳定版字段解析 / 目标选择 / 下载候选新断言） |
| 开发版 `--cardtest` | **60 通过 / 0 失败** |
| 开发版 `--uitest` | **32 通过 / 0 失败** |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：fps 119.8–120.2，记录平均 **0.97 ms**（最大 1.29 ms），总帧平均 **1.27 ms**（最大 1.69 ms），相对基线 0.94 ms = **1.03 倍** |
| AOT 上屏延迟门禁 `--photongate` | **PASS** |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.76 ms**，均值 1.52 ms，P99 **8.35 ms**，样本 **1330** |

## 绿色版根目录核对

`dist\InkTeach-11.0.4-win-x64\` 根目录条目：`InkTeach.exe`（13,672,448 字节）、`assets\`、`plugins\`、`使用说明\`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`。

## 本地产物

- 绿色版：`dist\InkTeach-11.0.4-win-x64.zip`（16.3 MB，SHA256 `B3F8C181B0B00E07A8A8C8DD2B4AC174CCB60A5AA870AFEE4CE6E7E6F7E6580D`）
- 安装包：`dist\InkTeach-Setup-11.0.4.exe`（13.6 MB，SHA256 `18514F4855AA8506AD16FC443EDE8A1335467B6DDBEF009ABFEC777EEAA110B5`）
- AOT 门禁包：`dist\InkTeach-gate-win-x64\InkTeach.exe`（18.0 MB）

## 发布结果

- 源码提交：`a639b44`（11.0.4 修复）＋ `b98e98c`（更新清单与官网），tag `v11.0.4` 已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.0.4（7 个附件：zip、Setup、固定名副本、`update.json`）。
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.0.4（6 个附件 `http=200` 上传成功，镜像清单已更新为 `11.0.4`）。
- 官网 / OSS：`docs\release.json` 主下载稳定版 `11.0.3`（`latest` 记录当前 `11.0.4`）；阿里云 OSS 部署因缺少 `tools\oss-site.local.json` 跳过。
- 更新清单：`update.json` version `11.0.4`（SHA256 `b3f8c181b0b0`），`stableVersion` `11.0.3`（SHA256 `56bb334e2ec9`）。
