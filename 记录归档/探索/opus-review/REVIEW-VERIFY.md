# 核对报告 · REVIEW-OPUS.md 的逐条验证

> 目的：Opus 的结论不能直接当施工依据。这里逐条对照源码原文，标"成立 / 部分成立 / 不成立"，并给出我据此下的处置。
> 核对范围：`src/InkEngine/Prediction/InkPredictorLinear.cs`、`src/InkEngine/Core/Engine.cs`、`src/InkEngine/Core/Engine.Host.cs`、`src/InkEngine/Input/PenInput.cs`、`src/InkEngine/Input/PointerInput.cs`、`src/InkEngine/Shapes/Engine.ShapeTools.cs`、`src/InkTeach/DevTools/App.Dev.Smooth.cs`、`src/InkTeach/DevTools/PdMetrics.cs`、`src/InkTeach/SelfTests/E2E/PredictLinear.cs`

## 1. 成立的（可直接施工）

| # | Opus 的结论 | 源码证据 | 我的判定 |
|---|---|---|---|
| 1 | `Predict` 不检查 `_hasV`，`dt<=0` 时拿**陈旧速度**外推，而不是"放弃预测" | `InkPredictorLinear.cs:192` 只判 `_count < 2`；`_vx/_vy` 在 `:154-155` 只在新 dt>0 时更新，`Predict` 里 `:221-222` 直接用；`_hasV` 全类只在 `:157/163` 写、无处读 | **成立，且是明确的实现缺陷**（注释 `PenInput.cs:140` 说的"会自动放弃预测"是错的）。P0。 |
| 2 | 显示层 `scale = _tailLen / tipOffLen` 会**放大**预测器当帧给出的偏移 | `Engine.cs:1534` `float scale = _tailLen / tipOffLen;`，`_tailLen` 由 `:1499` 按限速跟随、`retRate` 时 `_tailLen > tipLenRaw` 且无上界钳制；`tipOffLen` 只 `MathF.Max(1e-3f, ...)` | **成立**。门控缩短（`InkPredictorLinear.cs:246-247` 把 cap 缩到 2）和停顿近零速度都会被放大回历史尾长。6px 硬顶仍在，所以不是"甩线"，是"方向不可信时仍画满长度"。P0。 |
| 3 | 地平线兜底不一致：拿不到刷新率时保留 21.3ms | `Engine.Host.cs:1075-1076` 条件是 `_windows.Count == 1 && RefreshPeriodMs > 1.0`，否则不覆盖，保留 `InkPredictorLinear.cs:65` 的 21.3；而限速器 `Engine.cs:1463-1465` 另按 90Hz 兜底 | **成立**。两处兜底不同源，且 21.3 与"宁可少补"口径相反。P0（改动 2 行）。 |
| 4 | 批内同毫秒时方向 EMA 不更新（`dt<=0` 在方向代码之前 return） | `InkPredictorLinear.cs:151` `if (dt <= 0f) return;` 位于 `:165` 方向 EMA 之前 | **成立**。同一批内第 2..n 点既不更新速度也不更新方向。P0（随 T1 一起修）。 |
| 5 | `--tailjumptest` 默认节奏每 4 点一次 60ms 断笔，超过 `MaxGapMs=40` | `App.Dev.Smooth.cs:528` `gaps[i] = noisy ? 6+rnd.Next(36) : (i % 4 == 3 ? 60 : 8)`；`InkPredictorLinear.cs:105` `MaxGapMs = 40`；`:142` 超时 `Reset()` | **成立**。等于这一段测试每 4 点就重置一次预测器，覆盖不到连续书写。P1。 |
| 6 | 急转判据测的是"X 分量"，1.6px ≈ 6·cos75°，不是"旧方向残留" | `App.Dev.Smooth.cs:489-493`：`lastX` 是转后末点 X，`lead = max(pt.X - lastX)`，判据 `lead <= 4f` | **成立**（算术对得上：`6·cos75° = 1.55`）。判据对"旧方向残留"没有分辨力。P1。 |
| 7 | `--pdmetrics` 的吃到率分母只算 `n>0`，门控帧不计入 | `PdMetrics.cs:124` `nErr++` 只在 `n>0` 分支；`:126` 否则 `nUnavail++`；`:140-141` `eat` 用 `sumErr/sumBase`、`supply` 用 `nErr/nPoints`，`nUnavail` 没进任何误差统计 | **成立**。门控越多，"吃到率"越好看。P0（评测台）。 |
| 8 | `CleanWindow>1` 时偏移基准错位（预测器喂原始点，偏移相对净化点算） | `Engine.cs:1389` `_predictor.Add(x, y, t)`（原始）；`:1390-1398` 净化后 `ActiveStroke.AddPoint`；`:1471` `var raw = ActiveStroke.Points[^1];` 再 `:1474` 减 | **成立**，但仅 `--clean N>1` 时触发（默认 `CleanWindow=0`，见 `Engine.Host.cs:464-468`）。降为 P2。 |

## 2. 部分成立（方向对，结论要打折）

| # | Opus 的说法 | 核对 | 处置 |
|---|---|---|---|
| 9 | "同毫秒批量下速度被低估约 n 倍" | 公式成立：本批首点的 `dt` = 批间隔，位移 = 一个子步 → `v_est ≈ v/n`。**但**这条只在"批内时标确实全等"时成立；`PenSampleBuffer.Read` 已经用 QPC 回推（`PenInput.cs:139-157`），真机到底全等还是差几毫秒**没有实测数据**。 | **先做 T0 诊断**（只加计数），用真机数据决定 T1 是 P0 还是 P2。不凭推断动核心算法。 |
| 10 | "伸展限速 0.20px/ms 等于给预测加 30ms 一阶滞后" | 我原本的怀疑；Opus 反驳"它是斜率限制不是低通，稳态滞后 0"，这**是对的**（每帧方向直接取当帧偏移，`Engine.cs:1474`）。真正的代价只在"熄尾→重长"的 2 帧锯齿。 | 接受 Opus 的反驳。**不动 extRate**。改去修门控稳定性（T1/T2）。 |
| 11 | "锚点在补平滑滞后，6px 一大半没用在延迟上" | 我原本的怀疑；Opus 反驳：尾 = `anchor + (pred − raw)`，是**平移**不是补偿，滞后原样保留。核对 `Engine.cs:1474/1535-1537`：确实平移。且高斯权在 `d > 3σ` 时跳过（`StrokeMotion.cs:397/508`），快写时窗内只剩笔尖，滞后≈0。 | 接受反驳。**不动 `Mean2TipBlendMax`**（改它会动所有用户的笔身手感，而预测默认关）。 |
| 12 | "渲染脏区可能留一帧旧尾" | `Overlay.Frame.cs:380-386` 只加当前尾；但 `:943-945` 把 `_transientNow` + 前两帧历史一起加，且 `TransientHistoryFrames` 默认 2（`Overlay.cs:694`）。 | **不成立**（Opus 自己也标了"未能确认"）。不需要改渲染。 |
| 13 | P1-1 时标改 QPC 绝对值 | `Engine.cs:2596` `_clock = Stopwatch.StartNew()`，Stopwatch 本身就是 QPC 计时器；`Qpc.Ms`/`TicksToMs` 同频。两者只差一个起点，`PenInput.cs:148-150` 已经是"以 nowMs 为锚 + QPC 相对差"，跨批抖动只剩"派发时刻差"。 | **降级为观察项**。收益未证实，改成绝对基准会波及回放/黑匣子/自检的 `NowMs` 语义，风险 > 收益。 |

## 3. 不成立 / 我否掉的

| # | Opus 的说法 | 为什么否 |
|---|---|---|
| 14 | "P3 的 `interval` 兜底 8ms 会让预测点时间轴错位" | 一阶外推下所有预测点共线，末点固定在地平线（`InkPredictorLinear.cs:211-216`），`interval` 只决定线上插几个点；渲染完全不用 `TimeMs`（`Overlay.Ui.cs:476-486` 只用 X/Y）。几何不受影响。**Opus 自己也改口说"不同意这是问题"**，一致。 |
| 15 | §6.1 "v6 是被误杀的" | 论证有价值（v6 判死于 10-15，硬件时标是 10-16 才接入），但**不据此恢复 v6**：那是换算法，违背最小改动；T0 的数据足以定位"病在时间语义"。记为待验结论。 |
| 16 | §6.5 "Google 移植的否决理由不成立" | 与当前施工无关，只是历史记录。不改任何代码。 |
| 17 | 全量评测台 v2（blackbox 直读 / `--scale` 单位换算 / 复刻限速器） | 需要先把 `UpdatePredictTail` 抽成 `TailGovernor.Step` 纯函数（Opus 自估 1h 前置重构），属于独立任务；本轮只做能验证 T1/T2 的最小版。 |

## 4. 成本与产出

| 项 | 值 |
|---|---|
| 模型 | `anthropic/claude-opus-5.5`（OpenRouter） |
| 输入 / 输出 tokens | 61,131 / 35,541（含 19,482 reasoning） |
| 费用 | **$0.9553** |
| 时长 | 379s |
| 首次尝试代价 | $0.5645（`max_tokens=16000` + `effort=high` 被 reasoning 吃光，`finish=length`、正文为空）→ 已纠正为 `40000` + `effort=medium` |

> 结论：单轮评审 + 1 次失败重试，合计 **$1.52**，在 $3 预算内。

## 5. 最终施工清单（已按核对结果重排，详见 PLAN.md）

- **P0**：T0 诊断 → T1 时间组+最小二乘+停止判定 → T2 禁止放大 → T3 地平线同源 → T5(最小版) 评测台
- **P1**：T4 自检补批量节奏 + 修急转判据
- **P2/不做**：偏移基准（仅 `--clean>1`）、QPC 绝对基准、one-euro、v6 复活、Google 重评
