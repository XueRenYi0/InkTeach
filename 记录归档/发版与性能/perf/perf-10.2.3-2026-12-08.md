# 性能记录 10.2.3（2026-12-08）

> 本次改动主题：**自检基础设施修复**（`%TEMP%` 不可写时的兜底）+ 若干自检判据修正
> + `FullUi.Settings.cs` 拆分 + 文档地图。
>
> **没有触及任何每帧路径**（`SnapshotState` / `NeedsFrame` / `RenderFrame` /
> `RenderAll` / `Tick` / `Step*` 一个都没改）。仍按要求跑了性能门禁。

## 一、结论

| 项 | 结果 |
| --- | --- |
| `perf-gate.ps1`（AOT 产物） | **PASS**，记录 平均 **0.85ms**（1.17 倍 @ 基线 0.73ms） |
| 总帧 | 平均 **1.16ms**（参考线 20ms） |
| fps | 120（跑满） |
| 与 10.2.2 发布包同版本对比（AOT vs AOT） | 0.85ms vs 0.80ms，**差 6%，在测量波动内** |

> 下一版 `publish.ps1` 会自动从本文件抓「记录 平均 0.85ms」当新基线。

## 二、一个必须记住的坑：**JIT 构建不能和 AOT 发布包比性能**

本次一度以为引入 26% 劣化，实测数据：

| 被测产物 | 记录均值 |
| --- | ---: |
| 本地 `dotnet build -c Release`（JIT） | **1.04–1.07 ms** |
| `dist\InkTeach-10.2.2-win-x64\InkTeach.exe`（NativeAOT） | **0.78–0.83 ms** |
| 本次代码 NativeAOT 构建 | **0.84–0.85 ms** |

结论：**1.04 vs 0.82 的差距全部来自 JIT vs AOT，不是代码劣化**。
换成同一种编译方式后只差 6%。

**以后跑 `perf-gate.ps1` 必须用 AOT 产物**（`publish.ps1` 的默认产物），
别拿 `dotnet build` 出来的 exe 当被测对象——启动方式、JIT 预热、内联策略全都不一样。

**已在工具层堵住这个坑**（2026-12-08 修 `tools/perf-gate.ps1`）：

- 被测 exe < 2MB → 判为 JIT apphost，**直接报错退出**，提示改用 AOT 产物
  （确实要测 JIT 得显式加 `-AllowJit`，并自行承担不可比的风险）；
- 自动找 exe 时的候选顺序改成 **AOT 发布包优先**，JIT 构建放最后
  （原来 `bin\Release\...` 排第一，默认就会挑到 JIT）。

## 三、本次改动为什么不会是性能问题

改动清单（全部在**非每帧路径**上）：

| 文件 | 改动 | 是否每帧 |
| --- | --- | --- |
| `InkEngine/Core/TempRoot.cs` | 新增，临时目录可写性探测（**首次访问才探测，结果缓存**） | ❌ 只在启动/自检路径 |
| `InkEngine/Core/Recovery.cs` | 自动存档改原子写 | ❌ 落盘时 |
| `InkEngine/Input/Engine.Clipboard.cs` | 导出改原子写 | ❌ 用户点导出时 |
| `InkEngine/Core/Engine.Host.cs` | `--nosettings` 路径改 `TempRoot.Combine` | ❌ 启动阶段 |
| `InkTeach/Host/App.cs` | 自检隔离路径改 `TempRoot.Combine` | ❌ 启动阶段 |
| `InkTeach/Host/Program.cs` | 无人值守时不弹 MessageBox | ❌ 崩溃路径 |
| `InkUi/Panels/FullUi.Settings.PenPicker.cs` | 从 Settings.cs 拆出（**纯搬移，零逻辑改动**） | ❌ 设置页 |
| `SelfTests/**` | 临时目录与判据修正 | ❌ 不进发布包 |

`TempRoot.Path_` 是 `static` 惰性属性 + `lock` + 字段缓存，**只在第一次读时探测**，
之后是纯字段读取。它也不在 `SnapshotState` 里。

## 四、复现命令

```powershell
# 必须用 AOT 产物
powershell -NoProfile -ExecutionPolicy Bypass -File publish.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/perf-gate.ps1 `
    -Exe "dist\InkTeach-10.2.3-win-x64\InkTeach.exe" `
    -Baseline 0.73
```

## 五、机器信息

- HONOR HGF-WX6-V · 12th Gen Intel Core i5-12500H · RAM 16G
- GPU：Intel Iris Xe（软渲染 0）· VRAM 128MB · 120Hz · DPI 144（1.50×）
- 屏幕：2560×1440
