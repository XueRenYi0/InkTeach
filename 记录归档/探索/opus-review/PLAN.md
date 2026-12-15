# 实施计划 · 底层书写链 / 预测（依据 REVIEW-OPUS.md，经我逐条核对后裁剪）

> 状态：**待施工**（子代理额度暂停中，shell 当前拒绝访问，尚未动一行源码）
> 依据：`REVIEW-OPUS.md`（Opus 5.5）+ `REVIEW-VERIFY.md`（我的核对：哪条成立、哪条被高估、哪条我否掉）

---

## 0. 顺序原则

先"看得见病"，再"改病"，最后"改评测台"。理由是：Opus 的 P0-1 成立与否，取决于**真机投递是否真的同毫秒**；这个用一次诊断就能量出来，比直接重写速度估计省得多。

```
T0 诊断（只加计数，不改行为）→ 看真机数据决定 T1 的窗口参数
T1 预测器时间语义（P0-1）      ← 依赖 T0 的实测批周期
T2 显示层禁止放大（P0-2）      ← 与 T1 无耦合，可并行
T3 地平线兜底同源（P0-3）      ← 独立，最便宜
T4 自检补批量节奏（P1-3）      ← 依赖 T1/T2 落地后才有意义
T5 评测台 v2（P0-4）           ← 最重；不进产品编译，可以最后做
T6 观察项（P2-1 地平线扫参 / P2-2 偏移基准 / P2-3 可信度限速）
```

## 1. 参考实现与照搬清单（AGENTS §0.2 硬要求）

| 参考 | 版本/来源 | 照搬什么 | 不搬什么 / 为什么 |
|---|---|---|---|
| **AOSP `VelocityTracker` LSQ2** | `platform/frameworks/native/libs/input/VelocityTracker.cpp`（`LeastSquaresVelocityTrackerStrategy`，degree=2，`HORIZON=100ms`，`HISTORY_SIZE=20`；另有 `ASSUME_POINTER_STOPPED_TIME=40ms` → 速度直接报 0） | ①**时间窗 + 最小二乘**求速度（不是相邻差分）；②**时间组**概念（同一时刻的点并成一条）；③"窗口内没有跨足够时间就不再给速度"；④**停止判定**（≥40ms 无新点 → 速度 0，不再用陈旧速度外推） | 不搬 degree=2（二次拟合在 16ms 地平线上过拟合，我们只要一阶速度）；不搬 100ms 地平线（那是松手甩动场景，板书要的是 ≤40ms 反应）。**40ms 停止判定照搬**，它正好治 Opus 说的"陈旧速度外推"。 |
| **Chromium `LSQ2_RESTRICTED`** | `ui/events/velocity_tracker/velocity_tracker.cc`（`RESTRICTION_ALIGNED_DIRECTIONS`：当速度方向与参与拟合的各段主方向"足够不同"时，**直接报 0**） | 这个"方向不一致 → 不给速度"的**判据形态**，用来替换我们手搓的 `DirEma/DirAdaptive`（现在的门控是"按转角 EMA 线性收缩"，mature 实现是"方向矛盾就整帧不预测"） | 不搬它的"整帧 0 速度"直接替换门控——我们已经有 6px 弧长硬顶，先保留双保险（T6 再评估）。 |
| **Chromium `linear_predictor.cc`** | 已在用 | 一阶核心 + 我们的弧长安全层，**不动** | — |
| 彭纳的 one-euro filter（Casiez 2012 / `ui/base/prediction/one_euro_filter.cc`） | 仅记录 | — | **本轮不引入**。Opus 说得对：病灶是时间语义不是高频噪声；多一层滤波器会让"手感"多一个不可解释的旋钮。放 T6 观察项。 |

> 结论：T1 的设计 = **AOSP LSQ2 的时间组 + 一阶最小二乘 + 40ms 停止判定**，参数按板书场景缩小窗口。不是我们自己发明的。

## 2. 任务拆分（文件归属不重叠，可并行）

### T0 诊断（30 分钟级，只加计数）—— **先做这个**

- 文件：`src/InkTeach/DevTools/App.Dev.Bench.cs`（或现有 `[笔画]` 统计行）+ `src/InkEngine/Shapes/Engine.ShapeTools.cs` 的 `AppendStrokeSamples`
- 加三个计数（只统计、不改变行为）：
  1. `DtZeroSamples`：喂进预测器时 `dt<=0` 的点数；
  2. `BatchGroups`：`PenSampleBuffer.MeanIntervalMs == 0` 的消息数（= 批内时标全等）；
  3. `VelUnderEst`：当批内点数 n≥2 且时标全等时，按 `1/n` 累加估计的"速度低估倍率"分布。
- 收笔时打一行：`[投递] 批内时标全等 12/40 条（30%），批内点均 2.4，dt=0 占比 41%`
- **判据**：真机（Win10 学生机 / 手写板没开 Ink / 学校大屏）各写 2 分钟，看这一行。
  - 若"时标全等"占比 <5% → T1 降级为 P2（仍然做，因为它同时治"陈旧速度"）；
  - 若 >20% → T1 是 P0，按计划做。
- **验收**：`InkTeach.exe --reclive <文件>` 正常写出，日志出现上述一行；`--replayinput` 读回不报错。

### T1 预测器：时间组 + 最小二乘速度 + 停止判定（`InkPredictorLinear.cs` 单文件）

- 只改这一个文件，**保持公开 API 不变**（`Add` / `Predict` / `Reset` / `Count` / `TipX` / `TipY` / `Speed` / `DirEma`），这样 `--pdmetrics`、`--predlinetest`、引擎接线全不用动。
- 新增字段（带默认值，全部可从自检里改）：
  ```csharp
  public double TieMs = 0.5;          // 与上一时间组差 < TieMs → 并入同一组（只更新位置）
  public double VelWindowMs = 24;     // 最小二乘窗口（板书：24ms ≈ 60Hz 1.5 批）
  public double StopMs = 40;          // 与 MaxGapMs 同源：超时 → 速度清零（AOSP 同口径）
  public int    VelMaxGroups = 4;     // 窗口内最多几组（防慢写时被 20 组线性化拉平）
  ```
- 行为：
  1. `Add` 里按 `TieMs` 分**时间组**；组内后到的点覆盖位置（同 AOSP 把同一 eventTime 的点当一条）；
  2. 速度 = 窗口内各组的**一阶加权最小二乘**斜率（权重 `1/(1+i)`，i = 距最新组的组序，越新权重越大）；
  3. 窗口必须**跨 ≥2 组且跨度 ≥ VelWindowMs 的一半**，否则 `_hasV=false`；
  4. `_hasV=false` 时 **`Predict` 返回 0**（补掉 Opus 指出的旧缺陷：现在会拿陈旧速度外推）；
  5. `StopMs` 超时 → 速度清零（不是 Reset 整条轨迹，保留 `Count` 供诊断）。
- 不动：弧长截断、径向限幅、方向门控公式、地平线、`MaxPoints`、`MaxGapMs`。
- **回退**：`VelWindowMs = 0` → 走原两点分支（两个分支都留，加自检钉子）。
- **验收**：
  1. `--predlinetest` 原 12 项全 PASS（不许改判据，除非参数含义变了要写明）；
  2. 新增 3 项：①3 点同时标后方向 = 批级方向且 `|v|` 误差 <20%（旧实现会低估 ~n 倍，**这一项在旧代码上必须 FAIL**）；②`_hasV=false` 时 `Predict` 返回 0；③4ms 真实间隔下与旧算法末点差 <0.5px（证明没把好机器改坏）；
  3. `--tailjumptest` 默认 + `--noisy` 两档判据不变（回缩 ≤2 / 明确回退 ≤2）。

### T2 显示层：禁止放大 + 零偏移护栏（`Core/Engine.cs::UpdatePredictTail` 单函数）

- 改两处：
  ```csharp
  _tailLen += Math.Clamp(tipLenRaw - _tailLen, -rate, rate);
  if (_tailLen > tipLenRaw) _tailLen = tipLenRaw;   // 只许慢伸，不许放大当帧预测
  ...
  if (tipOffLen < 0.5f) return;                     // 方向不可信 / 零偏移：不画（治"笔头冒圆点"）
  float scale = MathF.Min(1f, _tailLen / tipOffLen);
  ```
- 保留 `_wetPredScale`（湿墨退场）逻辑，它乘在 offsets 上、与 scale 正交。
- **回退**：`--tailscaleup` 恢复旧行为（保留两个分支，命令行开关进 `Engine.Host.cs` 参数解析）。
- **验收**：`--tailjumptest` 判据不变；新增"停顿抖动"用例（±1px、200ms）尾长 ≤ `v·H + 0.5px`。

### T3 地平线兜底同源（`Engine.Host.cs` + `InkPredictorLinear.cs` 默认值）

- 出厂值 `HorizonMs`：21.3 → **10.0**（注释保留"21.3 = 曾经的实测端到端延迟，仅作参考"）；
- 删掉 `Engine.Host.cs` 1075-1076 的"仅首屏、仅一次"覆盖，改为在 `UpdatePredictTail` 里每帧：
  `_predictor.HorizonMs = Math.Clamp(0.6 * frameMs, 4.0, 10.0);`
- 同步改钉子：`--predlinetest` ⑦ 的 21.3 断言 → 10.0，并**新增一项"拿不到刷新率时地平线 ≠ 21.3"**。
- **回退**：无风险，还原两行即可。
- **验收**：`--predlinetest` 全 PASS；启动诊断行打印的地平线与当前帧周期一致（60Hz 打 10.0）。

### T4 自检补真实节奏（`SelfTests/E2E/PredictLinear.cs` + `DevTools/App.Dev.Smooth.cs`）

- `--tailjumptest --batch`：纯引擎（不走合成鼠标），每 16.6ms 喂 3 个**同时标**点；含急转 75° + 停顿抖动；
- 急转判据追加**垂距**（尾端到转后路径直线的距离 ≤1px）与**夹角**（≤20°）；原 `lead` 判据保留（它仍能抓 >4px 的粗残留，但不是"旧方向残留"的证据，注释要改）；
- 停顿判据：尾长 ≤ `v·H + 0.5px`；
- 顺手修过期注释（`App.Dev.Smooth.cs:441` 的 `MaxGapMs(20ms)` → 40；`:528` 的 60ms 断笔说明）。
- **验收**：`--batch` 在 T1/T2 之前 **FAIL**、之后 **PASS**（自证）。

### T5 评测台 v2（`DevTools/PdMetrics.cs`，不进产品路径）

按 Opus §3 的清单裁剪，**只做能验证 T1/T2 的部分**（全量版太重）：
- `--deliver clean|batch:B`，`--tie exact|real`，`--hz 60`；
- 门控帧计入误差（`err = base`），修掉"门控越多吃到率越好看"的偏差；
- 按 速度（<0.3 / 0.3~1 / >1 px·ms⁻¹）× 转角（<30° / 30~75° / >75°）分档；
- 参照组 `none` / `oracle`（真相点同样过 6px 弧长截断）。
- **不做**（成本原因，写进文档待后续）：`--blackbox` 直读、`--scale` 单位换算、`Wait`/限速器复刻。
- **验收**：`oracle ≥ current ≥ none` 且 `oracle` 偏离 max ≤6px；`--deliver batch:16.6 --tie exact` 下拐角档角度 p95 明显劣于 `clean`（若劣不出来，说明 T0 的结论是"真机不同毫秒"，T1 降级）。

### T6 观察项（不做，只记录）

- 地平线扫参 8/10/14/18ms（依赖 T5）；
- `CleanWindow>1` 时偏移基准改 `_predictor.TipX/TipY`（一行，但默认档不触发，收益不明）；
- 可信度驱动限速 / one-euro 导数。

## 3. 我这边的监察规则（验收口径）

1. **每个任务一个 commit 边界**，diff 只碰它列的文件；`Core/Engine.cs` / `Engine.Host.cs` / `SelfTests` 由我串行合并，不让子代理并行写同一文件。
2. **改动前后跑同一条命令**，贴输出对比（`--predlinetest`、`--tailjumptest`、`--pdmetrics`）。
3. 只跑相关自检（AGENTS §0.1），**不跑全量**；`check-all.ps1` 只在合并后跑一次（约 15 秒，算结构底线）。
4. 任何"顺手优化"一律退回。参数改动必须在注释里写清"依据 + 实测数字"。
5. 真机手感仍由用户终验；我不拿离线数字替代真机结论。

## 4. 我否掉 / 降级的 Opus 建议

| Opus | 我的处置 | 理由 |
|---|---|---|
| P1-1 时标改 QPC 绝对值换算 | **降级为观察项** | `_clock` 是 `Stopwatch.StartNew()`（Engine.cs:2596），而 QPC 也是同一频率计时器，两者同源，只差一个起点；换算收益（跨批抖动）远小于风险（时钟基准改动波及回放/黑匣子/自检的 `NowMs` 语义）。等 T0 实测出"跨批抖动 ≥3ms"再说。 |
| T5 全量评测台（blackbox/scale/限速复刻） | **裁剪** | 需要 `TailGovernor` 小重构（Opus 自己也标了 1h 前置），属于"评测台重构"，与本轮"修预测链"不是一个任务；先做能验证 T1/T2 的最小版。 |
| P2-3 可信度驱动 / one-euro | **不做** | 新增滤波层；产品口径是"宁可少补"，先看 T1 之后还差不差。 |
| §6.1 "v6 被误杀" | **记为待验结论，不据此恢复 v6** | 论证成立（v6 判死时还没硬件时标），但恢复 v6 = 换算法，违背"最小改动"；T0 的数据足以判断"病在时间语义"而不必复活 v6。 |
