# 性能基线：10.2.1（2026-12-08）

> 按最高原则 0.3：每次发布必跑性能测试并存档。
> 本文件同时记录 **10.2.0 卡顿事故**的完整实测，供以后对照。

## 1. 测试机

- CPU：12th Gen Intel Core i5-12500H（16 逻辑核）
- GPU：Intel Iris Xe（核显，128 MB 共享）
- 内存：16 GB
- 屏幕：2560×1440 @ 120Hz，DPI 150%
- 系统：Windows 11（10.0.26300）
- 插件状态：**完整 `plugins\pdfium\`（含真实 7.5MB pdfium.dll + licenses）**

## 2. 指标口径

从日志的 1Hz 统计行取（`记录` = D2D BeginDraw..EndDraw，`总帧` = 整个 RenderAll）：

```
[  x.xs] fps= xx.x 记录= x.xx 上屏= x.xx ... 总帧= xx.xxms 置顶= x.xxms 脏区=N块/ xx.x% 动因=...
```

## 3. 10.2.0 卡顿事故（基线：坏）

同机、同配置、**同一份源码**（`7210eb7`）编译，只改插件目录状态：

| 条件 | 记录 | 总帧 | 结论 |
| --- | ---: | ---: | --- |
| 无 `plugins\pdfium\pdfium.dll` | 11.2 ms | 15.3 ms | 正常 |
| 空 `plugins\` 目录 | 10.6 ms | 13.9 ms | 正常 |
| 只有 `plugin.json`（无 dll） | 11.2 ms | 15.3 ms | 正常 |
| **有真实 `pdfium.dll`** | **257–382 ms** | **378–485 ms** | **卡顿** |
| 有 `pdfium.dll` 但改名 `.bak` | 12.6 ms | 17.3 ms | 正常 |
| 有 7.5MB 全零假 `pdfium.dll` | 11.5 ms | 15.2 ms | 正常 |

用户机器（清华同方 E500 / i5-11500 / UHD 750 / 1920×1080@60Hz）：
`fps=1.7`、`记录=322ms`、`总帧=322ms`、56.7 秒内 79 帧**全部 ≥150ms**。

### 根因

`SnapshotState()` 每帧被读很多次（实测 **8 秒 934 次**），10.2.0 在它里面新增了
三处「每次真跑」的调用：

| 调用 | 实测单次 | 说明 |
| --- | ---: | --- |
| `PluginHost.SnapshotItems()` | 2.4–4.7 ms（首次 136 ms） | 新建 HashSet/List + 遍历清单 |
| `Pdfium.IsLibraryPresent()` | 2.5 ms | 每次抢 PDFium 全局文档锁 `Gate` |
| `PluginHost.IsInstalled()` | ~0.3 ms | 每次取 `_lock` |

8 秒累计 **2.3 秒**耗在快照上 → 帧时间 5ms → 250–330ms（约 29 倍）。

> 为什么"看起来像 pdfium.dll 的问题"：`IsLibraryPresent()` 会走插件目录探测；
> 把 dll 移走它提前返回 null，掩盖了真正的瓶颈。**裸 exe 测不出来。**

## 4. 10.2.1 修复后（基线：好）

修复分两步，第二步才是关键：

| 步骤 | 改了什么 | 记录 | 总帧 |
| --- | --- | ---: | ---: |
| 10.2.0（坏） | — | 257–326 ms | 378–450 ms |
| 第一步 | `SnapshotItems` / `IsInstalled` / `IsLibraryPresent` 加缓存 | 9.9–16.2 ms | 13.2–27.1 ms |
| **第二步** | **`IsDocCamMode` / `BandSuppressed` 改缓存字段** | **1.09–1.88 ms** | **2.59–3.40 ms** |
| 10.1.0（参照） | — | 1.58 ms | 2.91 ms |

### 为什么第一步不够

`SnapshotItems` 加缓存后仍有 2.5 倍差距。继续查发现**调用次数**才是主因：
8 秒内 `SnapshotState` 被调 **934 次**（10.1.0 只有 231 次）。

多出来的 700 次来自 10.2.0 新增的两个**属性**：

```csharp
private bool IsDocCamMode  => _host != null && _host.State.DocCamActive;
private bool BandSuppressed => _host != null && _host.State.BarSuppressed;
```

`UiHost.State` 是**属性**，每次读都重建整个 `UiState`（含插件列表 + PDF 探测）。
这两个属性在 `Render` 里被调十几次 → 每帧重建十几次快照。

改成缓存字段（由 `OnStateChanged` 推送更新）后，帧时间回到 1.09–1.88ms。

### 结论

- 三条门槛**全部通过**：
  1. 空闲基线：记录 **1.09–1.88 ms**（门槛 8ms）、总帧 **2.59–3.40 ms**（门槛 20ms）✅
  2. 对 10.1.0 劣化比：**0.69–1.19 倍**（门槛 1.5 倍）✅ —— 实际比上一版更快
  3. 真实安装态：带完整 `plugins\pdfium\`（含真实 7.5MB dll）✅
- 冷启动首帧也从 16ms 降到 **5.54ms**。

## 5. 复现命令
```powershell
# 1) 准备真实安装态
Copy-Item '<安装目录>\plugins' '<发布包目录>\' -Recurse -Force

# 2) 启动并采集
$p = Start-Process '<发布包目录>\InkTeach.exe' -PassThru `
       -RedirectStandardOutput "$env:TEMP\perf-out.txt" -RedirectStandardError "$env:TEMP\perf-err.txt"
Start-Sleep -Seconds 16
Get-Content "$env:TEMP\perf-out.txt" | Select-String 'fps=' | Select-Object -Last 6
```

**必看**：第 2 个及以后的 `fps=` 行里的 `记录` 与 `总帧`。
## 6. 后续：P0 根因修复（10.2.2 起，同机实测）

10.2.1 只把最烫的几处挪到字段，**根因还在**——`UiHost.State` 仍是
"每次读都调 `SnapshotState()`"的属性，全仓 142 处读点，每次 new + 6 次数组 Clone。

P0 改成"变更时重建 + 缓存"（`MarkStateDirty` 失效）：

| 阶段 | 记录 | 总帧 | fps |
| --- | ---: | ---: | ---: |
| 9.9.4（历史最优，无插件） | 3.37 ms | 5.96 ms | — |
| 10.1.0 | 9.79 ms | 16.93 ms | — |
| 10.2.0 | 247 ms | 341 ms | 1.5 |
| 10.2.1（止血） | 1.15 ms | 2.32 ms | 120 |
| **P0 之后** | **0.73 ms** | **0.99 ms** | **120** |

> **本版基线（供 `publish.ps1` 自动提取）**：记录 平均 **0.73ms**（AOT 产物，同机 8 秒空闲 + 真实画线）。

**比历史最优 9.9.4 还快 4.6 倍**，且 142 个读点全部 O(1)，不再依赖"记得缓存"。

### 为什么能比 9.9.x 更快

9.9.x 时代每个读点都在重建 `UiState`，只是当时没有插件、重建得便宜。
现在重建只在**状态真的变了**时发生一次，渲染路径全是直接读缓存字段。