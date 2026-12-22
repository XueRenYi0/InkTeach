# InkTeach 11.0.7 发布检查单

版本：`11.0.7`  
日期：2026-12-22  
类型：日常修复（已运行状态下右键打开 PDF 不显示内容）

## 核心改动

- **已运行实例右键打开 PDF 正常显示**：`WM_COPYDATA` 单实例文件转交入口在 `OpenDocuments()` 成功后补调 `PrepareAnnotateAfterOpen()`，与界面「打开…」保持一致；在桌面穿透待命态时自动退出穿透并切回画笔，PDF 内容立即上屏。
- 根因与细节见 `记录归档/发版与性能/analysis/right-click-running-open-pdf-2026-12-22.md`。

## 验证

| 项目 | 结果 |
| --- | --- |
| `dotnet build src/InkTeach/InkTeach.csproj -c Release` | **0 警告 / 0 错误** |
| 测试包真机体验 | 用户确认已运行状态下右键批注 PDF →「用 InkTeach 打开」正常显示内容 |
| 自检 / 性能门禁 | **按用户要求免测**（本次未跑 `check-all` / 单元测试 / `perf-gate` / `latency-gate`） |

## 本地产物

- 绿色版：`dist\InkTeach-11.0.7-win-x64.zip`（16.3 MB，SHA256 `1235CA87C07F69B503743A89F5F06414BA1A00F56396055CAD733E9A09901178`；包内 33 个文件）
- 安装包：`dist\InkTeach-Setup-11.0.7.exe`（13.6 MB，SHA256 `498A9C76BD15EAEC289AE498D5241C5B3180DE0CF64F7CA6D5F987E57AF95B31`）

## 发布结果

- 源码提交：`ba3222d`（11.0.7 修复）＋ `b6b8411`（更新清单与官网），tag `v11.0.7` 已推 `upstream/main`。
- 分支：`fix/11.0.6-open-pdf-running`（自 `v11.0.6` 开出；`main` 上图形优化的未提交改动保持不动，后续再合并）。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.0.7（7 个附件：版本 zip / Setup、固定名 zip / Setup、full 别名 zip / Setup、update.json）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.0.7（6 个附件上传 `http=200`，`update.json` 已更新为 11.0.7）
- 更新清单：`update.json` version `11.0.7`，`stableVersion` `11.0.6`，SHA256 `1235ca87c07f…`。
- 官网：`docs\release.json` latest `11.0.7` / 稳定 `11.0.6`；OSS 因缺少 `tools\oss-site.local.json` 跳过。
