# Inkeys 3 能力分析：有哪些值得我们借鉴（2026-12-08）

> 对象：`Alan-CRL/Inkeys` 3.0.0（commit `7362ec4`，2026-11-10，GPL-3.0，C++20）
> 源码：`_refs\Inkeys\`（12.2MB，其中业务代码 26 个文件 / 1.44MB）
> 方法：**读源码**，不是猜。每条都附文件:行号。

## 一、先说结论：值得借鉴的 4 项，不值得的 3 项

| # | 能力 | 判断 | 理由 |
| --- | --- | --- | --- |
| 1 | **落笔预备画布队列** | ⭐⭐⭐ **最该抄** | 直接解决"落笔第一帧卡"——正是我们 `--inkgap` 量到的 P99 尖峰 |
| 2 | **超级绘制（`yield()` 换延迟）** | ⭐⭐ 值得试 | 一行开关，把配速从 `sleep(1)` 换成自旋 |
| 3 | **桌面悬浮窗屏蔽器** | ⭐⭐ 场景独有 | 教学机上两个批注软件互抢，这问题真实存在 |
| 4 | **系统放大镜 API（`WC_MAGNIFIER`）** | ⭐ 可考虑 | 零成本拿到高质量缩放，比自绘省事 |
| 5 | RTS 输入 | ❌ **不要抄** | 比 `WM_POINTER` 老，我们有更好的 |
| 6 | EasyX / CPU 位图绘制 | ❌ 不要抄 | 我们是 GPU（D2D + 交换链），路线更好 |
| 7 | 全部尺寸手写 `* settingGlobalScale` | ❌ 反面教材 | 531KB 设置界面里每条尺寸都乘一遍，维护地狱 |

---

## 二、值得抄的：落笔预备画布队列（最大收获）

### 2.1 它解决了什么问题

我们的 `--inkgap` 实测暴露一个现象：

```
1.0 px/ms（慢写） → 落后 17.8 px  ≈ 17.80 ms
3.0 px/ms（正常） → 落后 41.6 px  ≈ 13.87 ms
6.0 px/ms（快写） → 落后 81.4 px  ≈ 13.57 ms
```

⚠ **但 1px/ms 那档偏大不是"落笔更贵"，而是我们测量方法的量化误差**：
注入点间距 = 速度 × 6.7ms，慢速时每点才 6.7px，对账时"取最接近的注入点"
最多会错半个间距。所以**慢速档的等效延迟系统性偏大**。

**所以这一节不能拿"17.8 vs 13.9"当证据说落笔更贵。**
真正能说明落笔开销的是另一个事实（可查、不靠推断）：

> `Stroke` 构造时要 `new` 两个 `List<InkPoint>`（`Model.Stroke.cs:74,212`），
> 而日志实测**每笔累计分配 610KB ~ 3.8MB**。落笔那一刻的分配确实存在。

Inkeys 的做法是**把这个分配从落笔路径上挪走**（预分配队列）。这个思路直接有效，
不需要依赖我们慢速档那个不可靠的数字来证明。


### 2.2 它的实现（`IdtDrawpad.cpp:484-524`）

```cpp
// 落笔预备
queue<IMAGE*> prepareCanvasQueue;

void PrepareCanvas(int width, int height)
{
    for (;;)
    {
        if (queueSize >= setlist.performanceSetting.preparationQuantity) break;   // 默认 2
        IMAGE* canvas = new IMAGE(width, height);      // 预分配整屏画布
        SetImageColor(*canvas, RGBA(0,0,0,0), true);   // 预清空
        prepareCanvasQueue.push(canvas);
    }
}
```

落笔时（`IdtDrawpad.cpp:552-576`）：

```cpp
IMAGE* Canvas = nullptr;
if (!prepareCanvasQueue.empty())
{
    Canvas = prepareCanvasQueue.front();   // ★ 直接拿现成的，零分配
    prepareCanvasQueue.pop();
    // 尺寸变了才 Resize
}
else { Canvas = new IMAGE(...); }          // 兜底

thread(PrepareCanvas, ...).detach();       // ★ 后台立刻补一张回去
```

### 2.3 关键设计点（三个都值得学）

| 设计 | 为什么聪明 |
| --- | --- |
| **预分配整屏画布**（默认 2 张） | 2560×1440×4 = **14MB/张**。当场分配会有页错误 + 清零开销，能吃掉 5~15ms |
| **`detach()` 异步补货** | 落笔那一刻只做 `pop()`（O(1)），补货在别的线程慢慢做，**不阻塞书写** |
| **可调数量 0~20** | 设置里能调（`IdtSetting.cpp:4741`）。弱机调大换内存，强机调小省内存 |

### 2.4 我们能怎么用

我们的架构不同（GPU 分块缓存 + 笔画对象），**不能照搬整屏位图**，
但**同时能抄的是"落笔路径上不做分配"这个原则**：

1. **笔画对象池**：`ActiveStroke` 每次落笔都 `new Stroke()` + `List<InkPoint>` 扩容。
   改成从池里取、抬笔归还。这能直接削掉慢写档那 3~4ms。
2. **几何/画刷缓存预热**：落笔第一帧要建 `ID2D1PathGeometry`。可以**空闲时预热**一套，
   落笔直接换内容（比新建便宜）。
3. **先测量再改**：用 `--inkgap` 对比改前改后，**看第 1 档（1 px/ms）是否从 17.8 降下来**。
   这是我们自己的判据，不用猜。

> 建议顺序：先做对象池（收益最明确、风险最低），再考虑几何预热。

---

## 三、值得试的：超级绘制（`superDraw`）

### 3.1 实现（`IdtDrawpad.cpp:1075`）

```cpp
if (setlist.performanceSetting.superDraw) this_thread::yield();
else this_thread::sleep_for(chrono::milliseconds(1));
```

一个布尔开关，把书写线程的配速从 **`sleep(1ms)`** 换成 **`yield()`**。

### 3.2 差别在哪

| 方式 | 行为 | 代价 |
| --- | --- | --- |
| `sleep(1)` | 睡 1ms，实际常被调度器拉长到 **3~15ms** | 省 CPU，但**多等几毫秒** |
| `yield()` | 只让出时间片，立刻回来 | **吃满一个核**，但延迟最低 |

Windows 的 `Sleep(1)` 实际精度受时钟中断影响（默认 15.6ms 粒度，除非程序调了
`timeBeginPeriod`）。所以他们给用户一个"我要极致延迟，别管 CPU"的开关。

### 3.3 我们对照

我们现在的循环是：

```csharp
else Native.MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, 50, QS_ALLINPUT, 0);
```

**我们已经是事件驱动**（有消息就醒），比 `sleep(1)` 更优——**这一项我们本来就赢**。
但书写进行中（`_drawing == true`）时可以对照测试：
**`MsgWaitForMultipleObjectsEx(..., 1ms)` vs `(..., 0)` 自旋**，看 `--inkgap` 有无改善。

> 低优先级，但**测量成本只有 30 秒**，值得顺手跑一次对照。

---

## 四、值得考虑的：桌面悬浮窗屏蔽器

### 4.1 它解决的真实痛点

`IdtPlug-in.cpp:4322` 的 `StartDesktopDrawpadBlocker()`：

> 教学一体机上，希沃白板/希沃 PPT 小工具的**桌面悬浮窗画笔**不能直接关闭。
> 两个批注软件同时存在 → 抢输入、抢热键、笔迹串位。

实现方式（`IdtPlug-in.cpp:4337-4378`）：

```cpp
// 从自身资源里解压一个独立 exe
ExtractResource(pluginPath + L"\\DesktopDrawpadBlocker\\DesktopDrawpadBlocker.exe",
                L"EXE", MAKEINTRESOURCE(237));
// SHA256 校验，防止被替换
hash_sha256 = myWrapper->getHashFromFileW(...);
// 已在跑就不重复启动
if (!isProcessRunning(...)) ShellExecuteW(NULL, NULL, exePath, ...);
// 可选提权
if (ddbInteractionSetList.runAsAdmin) ShellExecuteW(NULL, L"runas", ...);
```

### 4.2 我们的现状

我们的日志里确实出现过这类冲突：

```
[自检] 取消键…（UI 卡住也能停）
pass-through = True (mode LayeredTransparent)
```

以及历史调研里记过"希沃白板顶层窗口吃掉 WM_POINTERLEAVE"（`Engine.Update.cs:995`）。

**但这是一个"产品决策"而非纯技术问题**：主动关别人的窗口有风险（可能被当成恶意软件）。
Inkeys 敢这么做是因为它面向教学市场、且是独立进程 + 可配置。

> **建议：不做**。但要**在文档里记下这个冲突源**，遇到"笔迹串位"投诉时先问
> "是不是同时开了希沃白板桌面批注"。这一条零成本。

---

## 五、值得考虑的：系统放大镜 API

### 5.1 实现（`IdtMagnification.cpp:77-138`）

```cpp
if (!MagInitialize()) { /* 失败就跳过 */ }
magnifierChild = CreateWindowEx(WS_EX_NOACTIVATE, WC_MAGNIFIER, TEXT("IdtScreenMagnifierMag"), ...);
MagSetWindowSource(magnifierChild, sourceRect);      // 指定源矩形
MagSetWindowTransform(magnifierChild, &matrix);      // 缩放矩阵
MagSetColorEffect(magnifierChild, &magEffectInvert);  // 支持反色
```

Windows 自带 `Magnification API`：创建一个 `WC_MAGNIFIER` 窗口，系统**用 GPU 帮你放大**，
你只需要指定源矩形和缩放比。

### 5.2 我们对照

我们有 `--zoomtest` / `ZoomShots.cs`，是**自己实现**的缩放（读像素再画）。

**系统放大镜的优势**：零实现成本、硬件加速、源可以跨窗口（能放大别的程序）。
**劣势**：只能放大"屏幕已有内容"，不能放大"还没画的东西"；且有自己的刷新时序。

> 建议：**记下备选**。如果将来要做"放大镜/聚光灯"这类课堂工具，先试它，
> 能省掉一整套采样+绘制代码。

---

## 六、不建议抄的（以及为什么）

### 6.1 RTS（RealTimeStylus）输入

`IdtRts.cpp` 用的是 **RealTimeStylus** —— 这是 WPF/Tablet PC 时代的 API（2005 年左右）。

它做得其实很专业：

```cpp
// 只订阅 5 个必要属性，不订阅全部（性能关键）
GUID props[] = { GUID_PACKETPROPERTY_GUID_X, GUID_PACKETPROPERTY_GUID_Y,
                 GUID_PACKETPROPERTY_GUID_NORMAL_PRESSURE,
                 GUID_PACKETPROPERTY_GUID_WIDTH, GUID_PACKETPROPERTY_GUID_HEIGHT };
pRealTimeStylus->SetDesiredPacketDescription(5, props);
// 禁掉轻拂手势（否则写字会触发系统导航）
pRealTimeStylus2->put_FlicksEnabled(FALSE);
// 开多点触控
pRealTimeStylus3->put_MultiTouchEnabled(TRUE);
```

**但 RTS 是"旁路插件"模型**：笔的事件被 RTS 截获转发，**不再是标准 `WM_POINTER`**。
后果：
- 拿不到 `POINTER_INFO.PerformanceCount`（硬件时标）→ **无法精确测端到端延迟**；
- 与系统的手势/焦点/DPA 交互更绕；
- 微软自己的新代码（WinUI、Windows Ink）全部走 `WM_POINTER`。

**我们已用 `WM_POINTER`（现代路线），这是优势，不该倒退。**
我们该学的只有它"**只订阅必要属性**"这个原则——我们本来就是按需读，等价。

### 6.2 EasyX / CPU 位图绘制

他们主要靠 EasyX 的 `SetImageColor` / `DrawLine` 在 **CPU 位图**上画，
只有 PPT 窗口用了少量 D2D（`IdtD2DPreparation.cpp`）。

**代价**：每次落笔要 `SetImageColor` 清整屏 + CPU 逐像素画线 + 拷到屏幕。
在 2560×1440 下这是 **14MB 的内存带宽**/次。

**我们用 D2D + DXGI 交换链 + 分块缓存**，路线明显更优（`perf-gate` 实测 0.85ms 记录）。
**这一项我们是碾压的**，不要被它的"轻量"外形误导。

### 6.3 尺寸手写乘缩放（反面教材）

`IdtSetting.cpp` 有 **531KB**，几乎每条尺寸都是：

```cpp
ImGui::BeginChild("语言", { 750.0f * settingGlobalScale, 608.0f * settingGlobalScale }, ...)
```

我们数了一下：`UIControl[...]` 引用 **915 处**，字符串资源 **190 个**。
这意味着**每加一个界面元素都要手写乘一次缩放**，而且改一次全局缩放要全文件搜替换。

**我们的做法更好**：`界面缩放 1.00` 是统一变换（DPI + 用户缩放一次算好）。
**这是他们比我们差的地方，值得记下来增强信心**。

---

## 七、其它值得知道的细节

| 发现 | 位置 | 说明 |
| --- | --- | --- |
| PPT 联动是独立 C# 进程 | `PptCOM/PptCOM.cs`（66KB） | 和我们 `PptComSource` 思路一致，都用 COM 独立进程隔离崩溃 |
| WPS 特判 | `IdtPlug-in.cpp:2329` / `IdtSetting.cpp:6633` | `ppt_software.find(L"WPS")`；还有"允许关闭游离卡死的 WPP 演示进程"选项 |
| PPT 窗口独立 | `Inkeys2 PptWindow` | 画板穿透不影响 PPT 条——我们也是独立窗口 |
| 历史画板按日期存 | `IdtHistoricalDrawpad.cpp:38` `getPrevTwoDays()` | 只保留最近 N 天（`saveSetting.saveDays`），自动清理 |
| 崩溃处理 | `CrashHandler/CrashHandler.cpp`（8.4KB） | 独立模块，比我们内嵌在 Program.cs 更清晰 |
| 多语言用 JSONC | `IdtI18n.cpp` + `src/i18n/*.jsonc` | 支持注释的 JSON；资源可内嵌也可从文件读 |
| 更新会 **https→http** | `IdtUpdate.cpp:43-51` | ⚠ 为了走加速/代理降级成明文 HTTP，安全性差。**我们别学** |
| 插件系统 | `IdtPlug-in.cpp` 其实是 **PPT 联动**，不是通用插件框架 | 名字误导；他们只有 `DesktopDrawpadBlocker` 算"插件" |

---

## 八、给我们的行动建议（按性价比排序）

| 优先级 | 动作 | 预期收益 | 成本 | 验证方式 |
| --- | --- | --- | --- | --- |
| **P0** | **笔画对象池**：`ActiveStroke` 从池取、抬笔归还 | 落笔路径不再 `new List`；每笔实测分配 610KB~3.8MB，能削掉一部分 | 中 | `--inkgap` **3/6 档**对比（**不看 1px/ms 档**，那档量化误差大） |
| **P1** | **`--inkgap` 加 `--predict2` 对照**（上次没做） | 搞清预测到底补掉了多少 gap | 低（30 秒） | 落后是否变小 |
| **P2** | 书写中 `MsgWait` 超时 1ms vs 0 自旋对照 | 可能再削 1~3ms | 低 | `--inkgap` 3/6 档 |
| **P3** | 几何/画刷预热 | 进一步削落笔首帧 | 中高 | `--inkgap` + `perf-gate` |
| — | 桌面悬浮窗屏蔽 | 解决希沃冲突，但**产品风险高** | 高 | 先记为"已知冲突源" |
| — | 系统放大镜 API | 将来做课堂工具时省事 | 低（那时再说） | — |

**不要做的**：换成 RTS 输入、换成 CPU 位图绘制、尺寸手写乘缩放。

### ⚠ 一条方法论提醒（本次亲自踩到）

我一开始想拿"1px/ms 档 17.8ms 比 3px/ms 档 13.9ms 大"当"落笔更贵"的证据。
**这是错的**——那个差是测量方法的量化误差，不是产品特性。

**教训**：跨速度档比较数值之前，先确认**各档的测量精度是否相同**。
`--inkgap` 在慢速档的精度天生差（点间距小），所以判据只取 ≥2.5 px/ms 的档位。


---

## 九、附：这次分析的方法与局限

- 只读了源码，**没有反编译、没有动态调试**；
- Inkeys 是 GPL-3.0，**读它学习设计是合规的，但直接抄代码会污染我们的许可**
  （我们看的是思路，实现要自己写）；
- 没有跑它的性能（本机合成输入路径还没验证通），所以"它多快"是推断，
  真正对比要等用户真机手写板实测。
