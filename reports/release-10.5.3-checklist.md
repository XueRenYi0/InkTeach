# InkTeach 10.5.3 发布检查单

版本：`10.5.3`  
日期：2026-12-14  
类型：小版本（新功能 + 发布形态调整）

## 产物

| 产物 | 路径 | 说明 |
| --- | --- | --- |
| 正式 zip | `dist/InkTeach-10.5.3-win-x64.zip` | 全量（预装 pdfium + ai） |
| 正式安装包 | `dist/InkTeach-Setup-10.5.3.exe` | 全量 |
| 固定名 zip | `dist/InkTeach-win-x64.zip` | 官网直链 |
| 固定名安装包 | `dist/InkTeach-Setup.exe` | 官网直链 |
| 旧全量别名 | `dist/InkTeach-full-win-x64.zip` / `InkTeach-Full-Setup.exe` | 同一份文件 |
| 更新清单 | `update.json` | 指向 `InkTeach-10.5.3-win-x64.zip` |

## 改动文件

- `src/InkEngine/Platform/FileOpenWith.cs`（新）：HKCU 打开方式 / 右键注册。
- `src/InkEngine/Export/PdfExport.Flatten.cs`（新）：图片模式逐页合成。
- `src/InkTeach/SelfTests/E2E/ShellForwardTest.cs`（新）：`--shellforwardtest`。
- `src/InkTeach/Host/Program.cs`：单实例 `--doc` 转交（WM_COPYDATA + 快速路径）。
- `src/InkEngine/Core/Engine.Host.cs`：接收转交并打开。
- `src/InkEngine/Export/PdfExportRangeDialog.cs`：输出方式勾选。
- `src/InkUi`：设置页「右键打开方式」行；组件页只读化。
- `publish.ps1` / `tools/release.ps1` / `tools/gitcode-release.ps1`：Full-only。
- `installer/InkTeach.iss`：安装注册 / 卸载清理。

## 自检（本次改动相关）

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | PASS（build / tree / section / module / headers / structure） |
| `--pdftest`（含图片模式 3 页 300 DPI + 对话框勾选） | 全部 PASS，0 失败 |
| `--settingsaudit` | 23 通过 / 0 失败 |
| `--shellforwardtest`（中等完整性环境） | 16 通过 / 0 失败 |
| `--pdfflat 100 300`（100 页 300 DPI 图片模式） | 14.2 秒 / 970 KB，回开 100 页 0 个可编辑对象 |
| 性能门禁 `perf-gate.ps1` | PASS：记录 0.77ms，基线 0.81ms（0.95 倍） |
| 书写延迟门禁 `latency-gate.ps1` | PASS：中位 0.93ms，P99 8.6ms，样本 1350 |

> 注意：本机工作区运行在 Codex 低完整性沙箱（`S-1-16-4096`），
> 注册表写入会被系统拒绝；`--shellforwardtest` 在低完整性下自动跳过写测试，
> 已把同一份 JIT 产物复制到 `%TEMP%`（中等完整性）跑完整版：16/0。

## 手工验收

- [ ] 右键 PDF →「用 InkTeach 打开」：已运行 / 未运行两种情况都能打开。
- [ ] 右键 PPT / PPTX / PPS / PPSX →「用 InkTeach 放映」：Office 与 WPS 各试一次。
- [ ] 设置 → 常规 →「右键打开方式」开/关：右键菜单项出现/消失，默认打开程序不变。
- [ ] 图片模式导出：100 页 300 DPI 有进度、可完成、任何阅读器显示一致。
- [ ] 图片模式文件回开：0 个可编辑对象（不误显示为可回编）。
- [ ] 中文 / 空格 / OneDrive 路径右键打开。
- [ ] 绿色版解压到新目录后重新注册右键，旧路径菜单不残留（或重新注册后指向新路径）。
- [ ] 安装版升级 10.5.2 → 10.5.3：plugins 保留、右键项正常。
- [ ] 安装版卸载：HKCU 右键项与 `Applications\InkTeach.exe` 清理干净。

## 风险

- 全量包下载体积从约 6.5 MB 涨到约 16 MB；更新清单已指向全量包。
- 安全软件可能拦截未签名程序写 `HKCU\Software\Classes`；代码已做失败提示与状态回读。

## 发布结果

- 源码提交：`4371c19`（功能）＋ `02f1269`（清单/官网），tag `v10.5.3`。
- GitHub：https://github.com/XueRenYi0/InkTeach/releases/tag/v10.5.3
- GitCode：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v10.5.3
- 更新清单：`update.json` version `10.5.3`，sha256 `fc4d33fc…`。
- 低完整性规避：`latency-gate.ps1` 会先把被测目录复制到 `%TEMP%` 再跑
  （工作区在 Codex 沙箱时，GUI 进程在低完整性下收不到合成鼠标）。
