# InkTeach 10.5.1 发布检查单

日期：2026-12-14  
版本：`10.5.1`  
主题：导出 PDF 回编状态可见 + 自动保存开关不再阻止读取内嵌笔记

## 1. 产物

| 产物 | 路径 | 大小 |
| --- | --- | ---: |
| 精简 zip | `dist/InkTeach-10.5.1-win-x64.zip` | 6.49 MB |
| 精简安装包 | `dist/InkTeach-Setup-10.5.1.exe` | 6.61 MB |
| 全量 zip | `dist/InkTeach-10.5.1-full-win-x64.zip` | 16.0 MB |
| 全量安装包 | `dist/InkTeach-Setup-10.5.1-full.exe` | 13.4 MB |

`InkTeach.exe`：12.63 MB。  
精简 zip SHA-256：`b2306e3d2badb1799d9a5282cfaa2e735a7d47bf2952d35b0e98cbe2d75d066f`（与 `update.json` 一致）。

## 2. 自检

| 项 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS** |
| `--unittest`（AOT） | **83 / 0** |
| `--doctest`（AOT） | **195 / 0** |
| `--notetest`（AOT） | **23 / 0** |
| `--pdftest`（AOT） | **19 / 0** |
| 真实用户导出文件回开 | **8 页 / 恢复 6 个对象**（`reports/pdfreal-user-aot.txt`） |

## 3. 性能门禁

| 指标 | 实测 | 判据 |
| --- | ---: | --- |
| 记录均值 | **0.88 ms** | ≤ 0.81×1.5 → **1.08 倍 PASS** |
| 总帧均值 | **1.22 ms** | ≤ 20 ms PASS |

## 4. 本次改动

- 打开带内嵌批注的 PDF：状态行显示「内嵌可回编 N 笔」，并弹提示「已从 PDF 内嵌数据恢复 N 个可编辑批注」。
- 有内嵌附件但校验不过：提示具体原因（页数/页尺寸/切片），不再静默退 A。
- `自动保存墨迹` 关闭时：仍读取 PDF 内嵌笔记；只关闭本机侧车读写。
- 普通 PDF 无内嵌笔记：不弹提示。

## 5. 已知项

- 书写延迟门禁仍受本机 AOT 合成输入影响（0 样本；同源码 JIT 正常），与 10.5.0 记录相同。
- `pdfium` 插件不变、不需要单独更新。
