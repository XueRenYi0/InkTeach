# InkTeach 10.5.4 发布检查单

版本：`10.5.4`  
日期：2026-12-14  
类型：热修（右键入口自动补注册）

## 改动

- `Engine.Host` 启动对账 `ReconcileFileOpenWithOnStartup()`。
- `ui.fileOpenWith=1/0` 记住用户意愿；安装版无偏好时默认开，绿色版保持关。
- 设置页提示补 Win11「显示更多选项」。
- `--shellforwardtest` 不再误删其他路径的注册。

## 自检

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | PASS |
| `--shellforwardtest`（干净注册表） | 18 通过 / 0 失败 |
| `--shellforwardtest`（已有安装版注册） | 8 通过 / 0 失败，且注册未被删除 |
| 模拟安装版首次启动 | 自动写注册表，`--doc "%1"`、5 种扩展、pref=1 |
| Win11 Shell `Verbs()` | 出现「用 InkTeach 打开」，调用后安装版进程启动 |
| 性能门禁 `perf-gate.ps1` | 发布时补填 |
| 书写延迟门禁 `latency-gate.ps1` | 发布时补填 |

## 手工验收

- [ ] 10.5.3 自动更新到 10.5.4 后首次启动：右键 PDF 出现（Win11 在「显示更多选项」）。
- [ ] 设置里关/开：菜单消失/回来，升级后不擅自重开。
- [ ] 已运行 InkTeach 时右键另一个 PDF：转交给已运行实例打开。
- [ ] 右键 PPTX：Office / WPS 各放映一次。
- [ ] 卸载：HKCU 右键项清理。

## 发布结果

（发布后补填）
