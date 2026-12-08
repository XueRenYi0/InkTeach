# Inkeys 为什么"跟手"——底层技术拆解（2026-12-08）

> 用户观察："**快速模式下，InkTeach 能明显看到它距离光标有一段距离；但 Inkeys 非常跟手，
> 和鼠标贴合得非常紧，而且贴合鼠标的地方是比较细的一段（好像有粗细之分）**。"

## 一、结论：它没有用预测

先排除最常见的猜测：**Inkeys 完全没有预测（prediction）**。

全仓搜索 `predict|forecast|extrapol|预判`：**零命中**（`智绘教/*.cpp`）。

那它靠什么跟手？靠 **"渲染路径更短"**，具体是三件事叠加：

| # | 技术 | 效果 |
| --- | --- | --- |
| 1 | **`UpdateLayeredWindowIndirect` 直接提交**（不走 `WM_PAINT`） | 少一次消息往返 + 一次重绘判定 |
| 2 | **每帧只画"上一帧到当前点"这一小段**（`SetImageColor` 清空小画布 + 一次 `DrawLine`） | 绘制量恒定，与笔画长度无关 |
| 3 | **`superDraw` 用 `yield()` 自旋**，不用 `sleep(1)` | 不等调度器，立刻响应 |

而我们（InkTeach）走的是 `WM_POINTER` → `SnapshotState` → 脏区计算 → D2D 分块重绘 →
`Present` → DWM 合成。**链路更长、每段都更"正规"，但每段都有开销。**

## 二、逐条技术细节（带文件行号）

### 2.1 核心：`UpdateLayeredWindowIndirect` 直接提交

`IdtDrawpad.cpp:1914-1918`：

```cpp
SetImageColor(window_background, RGBA(0,0,0,1), true);            // 清空整块
hiex::TransparentImage(&window_background, 0, 0, &drawpad);       // 底图 = 已完成的墨
ulwi.hdcSrc = GetImageHDC(&window_background);
UpdateLayeredWindowIndirect(drawpad_window, &ulwi);                // ★ 一步到位提交
```

**为什么这比我们快**：

| | Inkeys | InkTeach |
| --- | --- | --- |
| 提交方式 | `UpdateLayeredWindowIndirect`（**直接给 DWM 一块位图**） | `Present()` 到 DXGI 交换链 |
| 有没有重绘判定 | 无（无条件全量提交） | 有（脏区计算 + 分块判定） |
| 有没有 `WM_PAINT` | 无 | 有（`BeginPaint`/`EndPaint`） |
| 合成层数 | 1 层（GDI → DWM） | 2~3 层（D2D → 交换链 → DWM） |

`UpdateLayeredWindowIndirect` 是"**把整块位图交给 DWM，立刻生效**"的老 API。
它**没有垂直同步等待**，也没有交换链的 `Present(1)` 阻塞。
代价是：**吃 CPU、每帧拷 14MB**（2560×1440×4），但换来最低延迟。

### 2.2 每帧只画一小段（不是重画整笔）

`IdtDrawpad.cpp:1092-1095`：

```cpp
unique_lock lockMultiStrokeImage(multiStrokeImage->sm);
SetImageColor(*Canvas, RGBA(0,0,0,0), true);        // 清空这张"当前段"小画布
graphics.DrawLine(&pen, pointInfo.previousX, pointInfo.previousY, pointInfo.x, pointInfo.y);
lockMultiStrokeImage.unlock();
```

注意：`Canvas` 是 `prepareCanvasQueue` 里取的**预备画布**（见上一份分析），
每帧**清空它 → 只画一条线**（从上一点到当前点）。

然后渲染线程（`IdtDrawpad.cpp:1934-1954`）做合成：

```cpp
// 1) 底图 = 已完成的所有墨（drawpad 是累积的）
hiex::TransparentImage(&window_background, 0, 0, &drawpad);
// 2) 叠加"还没结束的当前笔"（StrokeImageList 里可能有几笔）
for (currentId ...) {
    hiex::TransparentImage(&window_background, 0, 0, currentStrokeImage->canvas, alpha);
}
// 3) 整块提交
UpdateLayeredWindowIndirect(drawpad_window, &ulwi);
```

**关键设计**：当前这一段单独一张小画布，抬笔时才 `AlphaBlend` 进累积底图
（`IdtDrawpad.cpp:1947-1957` 的 `if (info)` 分支）。

**这意味着"正在写的这一笔"永远只有一个短线段要画**，
不像我们那样每帧要处理整条笔画（几百上千个点）+ 分块脏区计算。

### 2.3 `superDraw`：用 `yield()` 换延迟

`IdtDrawpad.cpp:1075-1076`：

```cpp
if (setlist.performanceSetting.superDraw) this_thread::yield();
else this_thread::sleep_for(chrono::milliseconds(1));
```

`Sleep(1)` 在 Windows 上实际经常被拉到 **3~15ms**（受时钟中断粒度影响）。
`yield()` 只放弃剩余时间片，立刻回来 → 轮询频率可以到几千 Hz。

**这是"快速模式跟手"最直接的开关。**

### 2.4 它也有一个 24fps 的降频保护（说明并非全速）

`IdtDrawpad.cpp:1113-1118`：

```cpp
if (tRecord) {
    int delay = 1000/24 - (clock() - tRecord);      // 限到 24fps
    if (delay > 0) this_thread::sleep_for(chrono::milliseconds(delay));
}
tRecord = clock();
```

**注意**：这是"防止写锁过快导致无法读锁"的补丁（注释原文"待修改"）。
说明它的架构有**读写锁竞争隐患**：画得太快，渲染线程拿不到锁。

> 这一点其实是它比我们**弱**的地方：我们用脏区 + 不可变快照，没有这类竞争。

### 2.5 关于"贴合鼠标处比较细"

**它没有按速度改笔宽**（全仓搜 `speed|velocity|taper` 与 `width` 的交集，零命中）。
唯一的笔宽设置是 `SetPenWidth`（`IdtState.cpp:13`），是**固定值**。

那为什么看起来"细"？最可能是**视觉错觉 + 抗锯齿**：

1. 它的线是 **GDI+ `DrawLine` + `LineCapRound`**（`IdtDrawpad.cpp:1086-1089`），
   每个线段**单独画**。相邻线段在端点处会**重复叠加**，
   而 GDI+ 的抗锯齿在**重复叠加处显得更实、更粗**，
   在**新画的那一段（还没被后一段覆盖）显得更细更淡**。
2. 快速移动时，每帧只画一长段，**这一段是"新鲜的"**，边缘抗锯齿更明显 = 看着细。
3. 而 InkTeach 是**整条笔画统一重新构形**（D2D 几何 + 描边），
   所以整条粗细一致，反而显得"从头到尾一样粗"，
   视觉上就更凸显"墨末端离笔尖有一段距离"。

**结论**：这个"细"不是功能，是**渲染方式的副作用**（分段独立绘制 vs 整笔统一构形）。
它不代表延迟更低——只是**视觉上把注意力集中在"最新那一段"**。

## 三、我们能不能抄？

| 技术 | 能不能抄 | 说明 |
| --- | --- | --- |
| **`superDraw`（yield 自旋）** | ✅ **能，成本极低** | 我们在 `MsgWaitForMultipleObjectsEx(..., 1ms)` 那一处加个"书写中自旋"分支即可 |
| **每帧只画一小段** | ⚠ 部分能 | 我们已有湿墨段的概念，但可以更彻底：**当前笔画只在"新增段"上重绘**，而不是整笔 |
| **`UpdateLayeredWindowIndirect`** | ❌ **不建议** | 那是 GDI 时代的方案，每帧 14MB 拷贝。我们用 DXGI 是对的，问题不在这条路上 |
| **24fps 降频保护** | ❌ 不要抄 | 那是它读写锁竞争的补丁，我们没有这个问题 |

### 3.1 最值得做的一件事：`superDraw` 等价物

我们现在的循环（`Engine.Host.cs`）：

```csharp
else Native.MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, 50, Native.QS_ALLINPUT, 0);
```

书写进行中（`_drawing == true`）时可以改成：

```csharp
// 书写中：超时给 0（等于"有消息就立刻处理，没消息立刻返回"），
// 由外层循环自旋；空闲时恢复 50ms 省 CPU。
uint timeout = _drawing ? 0u : 50u;
Native.MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, timeout, Native.QS_ALLINPUT, 0);
```

**风险**：书写时吃满一个核。所以要**可开关**（设置里加一项，或跟随"性能模式"）。

**验证方式**：`--inkgap` 3/6 档对比（不看 1px/ms 档）。

### 3.2 第二件：当前笔画的"增量重绘"

我们现在每帧对当前笔画**整体重构图元 + 整体重绘**。
Inkeys 只画"上一帧到这一帧"的一小段。

改法（思路，不是照抄）：
- 当前笔画维护"已上屏到的参数位置"；
- 每帧只把 `[已上屏, 现在]` 这一段画进一个**临时小纹理**；
- 抬笔时再整体合成进正式图层。

**收益**：绘制量与笔画长度解耦。**这正是我们快速书写时落后的可能原因之一。**

但**风险高**（涉及湿墨/收尖/撤销的一致性），建议先做 3.1 测效果，再决定要不要动。

## 四、必须说明的：这次对比的局限

用户已决定**不做真机手写板对比**（因为无法 AI 自动化）。
所以上述结论全部基于**源码分析 + 合成输入实测**，不是真笔实测。

**能确定的**：
- Inkeys 没有预测；
- 它用 `UpdateLayeredWindowIndirect` 直提 + 分段重绘 + `yield()` 自旋；
- 我们链路更长（`WM_POINTER` → 脏区 → D2D 分块 → `Present` → DWM）。

**不能确定的**：
- 真实体感差距到底多少（合成输入测不出"跟手"这种主观感受）；
- 那个"细"到底是不是抗锯齿错觉（需要 240fps 慢动作验证）。

## 五、附：为什么"跟手"和"延迟 ms"不是一回事

用户说"Inkeys 很跟手"，但我们测出来两者延迟几乎一样（10.4ms）。

**这两件事确实可以同时成立**，因为"跟手"还取决于：

1. **墨的末端是否被"强调"**：Inkeys 每一段都新鲜、边缘清晰；
   我们整笔统一构形，末端反而不显眼。
2. **有没有"拖影"**：我们整笔重绘，如果有人眼能感知的重复绘制，
   会觉得"墨在追"。
3. **粗细一致性**：Inkeys 分段画，接缝处更实，看着"更贴近笔尖"。

**所以"跟手"是感知问题，不完全是延迟问题。**
这也是为什么单纯把 ms 压下去，用户可能仍然觉得"不跟手"。
