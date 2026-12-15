# InkTeach 10.4.0 发布检查单

版本：`10.4.0`（`src/InkTeach/InkTeach.csproj`）  
日期：2026-12-12  
发布：GitHub `XueRenYi0/InkTeach` + GitCode，tag `v10.4.0`  
状态：**已发布（2026-12-12）**

- GitHub：https://github.com/XueRenYi0/InkTeach/releases/tag/v10.4.0
- GitCode：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v10.4.0
- 核对：GitHub Release 13 个附件齐全；`update.json` 的 sha256 与 zip 一致；
  官网 `release.json` / 首页 / sitemap 已更新到 10.4.0；GitCode 附件下载 200。

## 1. 产物

| 项 | 位置 |
| --- | --- |
| 精简版 AOT 目录 | `dist/InkTeach-10.4.0-win-x64/` |
| 精简版 zip | `dist/InkTeach-10.4.0-win-x64.zip` |
| 安装包 | `dist/InkTeach-Setup-10.4.0.exe` |
| 全量版目录 | `dist/InkTeach-10.4.0-full-win-x64/` |
| 全量版 zip / 安装包 | `dist/InkTeach-10.4.0-full-win-x64.zip` / `dist/InkTeach-Setup-10.4.0-full.exe` |
| 发版说明 | `dist/release-notes-10.4.0.md` |
| 门禁包（不发布） | `dist/InkTeach-gate-win-x64/` |

## 2. 功能自检

| 项 | 结果 | 说明 |
| --- | --- | --- |
| `--shapeaudittest` | **180 / 0** | 含正五边形存档、面积擦保护图形 |
| `--settingsaudit` | **51 / 0** | 压感子页、书写列、截图 |
| `--polylinetest` | **12 / 0** | 折线 / 多边形状态机 |
| `--unittest` | **81 / 0** | 零窗口纯逻辑 |
| `--hidetest` | **12 / 0** | 贴边隐藏 |
| `check-all.ps1` | **PASS（6 项）** | build/warnings + tree/section/module map + headers + structure |
| 全量 `Run-FuncSuite.ps1` | **34 通过 / 0 失败 / 12 环境 SKIP** | 46 项 |

## 3. 性能 / 延迟门禁

| 门禁 | 结果 | 数据 |
| --- | --- | --- |
| 性能 `perf-gate.ps1`（30s，带 plugins/pdfium） | **PASS** | 记录均值 0.81ms，总帧均值 1.12ms，120fps；对比 10.3.0 的 0.95ms = **0.85×** |
| 上屏 `--photongate` | **PASS** | 15.52ms / 1.86 个刷新周期（门槛 3.0） |
| 书写延迟 `--penlive 20 --board`（真实手写笔） | **本次免测（用户确认）** | 用户 2026-12-12 明确表示此前实测体验没问题，本次不必再拿笔测试 |
| 自动 `latency-gate.ps1`（合成注入） | **0 样本 / 无效** | 本机已知环境限制（和 10.3.0 相同），不当作通过 |

性能数据存档：`reports/perf/perf-10.4.0-2026-12-12.md`。

### 书写延迟

按用户 2026-12-12 的指示，本次**不重复真笔测试**：用户此前已实测体验正常；
且 10.4.0 没有改「笔尖采样 → Present」的渲染链路（只改了笔迹宽度参数与设置入口）。
最近一次真笔基线：10.3.0 合计中位 4.29 ms、P99 8.66 ms
（`reports/latency-gate/penlive-2026-12-11.md`）。

## 4. 与本版改动相关的自检

- 正五 / 六 / 八边形：`--shapeaudittest` 的存档往返与几何判定
- 折线 / 多边形：`--polylinetest` 12 项（点击 / 双击 / 闭合 / 退点 / 取消 / 换工具）
- 压感曲线子页：`--settingsaudit` 打开子页、滑条命中、拖动到 3.00、出图
- 面积擦保护图形：`--shapeaudittest` “圆完整保留 / 允许时熔成笔迹”
- 触摸反馈圈：`--hidetest` 12/0，启动日志确认 `SetWindowFeedbackSetting` 已关闭
- `check-all.ps1`：6/6 PASS

## 5. 已知问题

- `latency-gate.ps1` 的合成注入在本机长期 0 样本（10.3.0 已确认），以 `--penlive` 为准。
- `--paneltest` / `--shapetooltest` / `--capturetest` 等依赖合成输入的项在无人值守时可能 SKIP/FAIL；
  本次改动相关的零输入自检已覆盖。
