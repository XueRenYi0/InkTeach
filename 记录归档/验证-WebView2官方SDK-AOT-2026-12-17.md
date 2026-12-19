# 验证：WebView2 官方 SDK 的 NativeAOT 崩溃（2026-12-17）

> 目的：确认试点中的崩溃是我们的宿主代码问题，还是官方 SDK 在 NativeAOT 下的已知限制。
> 结论：**不是宿主代码问题，官方托管 SDK 在 NativeAOT 下暂不支持 classic COM 互操作；同样的宿主在 JIT 下正常。**

## 一、复测对象

- 宿主：`spikes/WebView2SettingsSpike` 同源的**裸 Win32 HWND** 最小探针（无 WinForms / WPF / Avalonia）。
- 代码路径：`CoreWebView2Environment.CreateAsync` → `CreateCoreWebView2ControllerAsync(HWND)` → `NavigateToString`。
- .NET SDK：10.0.401；运行时：10.0.12；OS：Windows 10.0.26300。
- WebView2 Runtime：159.0.4402.55。
- 官方 SDK：分别测试
  - `Microsoft.Web.WebView2` **1.0.3719.77**（试点初始版本）
  - `Microsoft.Web.WebView2` **1.0.4402.50**（本次验证时最新稳定版）

## 二、结果矩阵

| 配置 | 官方 SDK 1.0.3719.77 | 官方 SDK 1.0.4402.50 |
| --- | --- | --- |
| JIT + 不裁剪 + 自包含 | ✅ 可创建环境/控制器并导航 | ✅ 可创建环境/控制器并导航 |
| JIT + 裁剪 + 单文件 | ❌ `TypeLoadException` | ❌ `TypeLoadException` |
| **NativeAOT** | ❌ `NotSupportedException` | ❌ `NotSupportedException` |
| 社区 `WebView2Aot` + NativeAOT | ✅ 通过（试点实现） | ✅ 本试点继续使用 1.7.0 绑定 |

### 最新稳定版 NativeAOT 的完整错误

```text
System.NotSupportedException: COM Interop requires ComWrapper instance registered for marshalling.
   at System.Runtime.InteropServices.ComWrappers.ComInterfaceForObject(Object)
   at Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateCoreWebView2EnvironmentWithOptions(...)
   at Microsoft.Web.WebView2.Core.CoreWebView2Environment.<CreateAsync>d__102.MoveNext()
```

### 同一版本 JIT 不裁剪的结果

```text
ver=159.0.4402.55
env ok
controller ok
navcomplete=True
exit rv=0
```

因此：**同一份宿主代码、同一台机器、同一运行时，JIT 正常，NativeAOT 崩溃**；问题定位在
“官方托管 SDK 的 COM 互操作 + NativeAOT”，不是窗口/线程/消息循环/WebView2 运行时安装问题。

## 三、官方资料与 issue

1. **.NET NativeAOT 官方限制**
   - https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot
   - 明确列出：*Windows: No built-in COM.*
2. **IL3052 官方诊断**
   - https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/warnings/il3052
   - *Built-in COM is not supported with Native AOT compilation. Use COM wrappers instead.*
3. **WebView2 ComWrappers feature request #1490**
   - https://github.com/MicrosoftEdge/WebView2Feedback/issues/1490
   - 2021 年提出；2024 年标记 completed/closed，但历史评论明确提到 trimming 会关闭 built-in COM；
     后续评论指向 #4800，而 #4800 是 **WinAppSDK/CsWinRT 投影** 的 AOT 问题，不等同于 raw Win32 的 classic COM 支持。
4. **WebView2Feedback #4800**
   - https://github.com/MicrosoftEdge/WebView2Feedback/issues/4800
   - WinAppSDK + CsWinRT 2.1.1 的 NativeAOT 投影问题，2024-09 修复；不覆盖本试点的 raw Win32 classic COM 路径。
5. **WebView2Feedback #4866**
   - https://github.com/MicrosoftEdge/WebView2Feedback/issues/4866
   - WinForms + WebView2 + `PublishAot` 不显示，2024-10 创建，**目前仍 open**；与本次“官方托管 SDK 无 AOT COM 支持”结论一致。
6. **社区 AOT 绑定**
   - https://github.com/smourier/WebView2Aot
   - NuGet `WebView2Aot` 1.7.0（MIT，最新版即 1.7.0）；仓库活跃（2026-12 仍有提交），
     但这是第三方绑定，不是微软官方支持。

## 四、结论

- **不是“官方在普通使用下不稳定”**：官方 SDK 的 JIT 使用正常、页面可导航。
- **是官方托管 SDK 在 NativeAOT 下的明确限制**：它依赖 built-in COM，NativeAOT 不提供 built-in COM；
  不注册自定义 `ComWrappers` 就会在 `CreateAsync` 崩溃。
- 官方只修复了部分 **WinAppSDK/WinRT 投影**场景，不等于修复了 raw Win32 C# 宿主。
- 若产品坚持 4MB 级 AOT 设置中心，当前可行路径是：
  1. 固定并审计 `WebView2Aot`（MIT），或内部维护生成绑定；
  2. 退回 C++/Win32 原生宿主（体积也小，但 C# 业务层要跨进程/桥接）；
  3. 改用 JIT 自包含（70.87MB），放弃体积优势；
  4. 改用 Avalonia（零 WebView2 依赖，37.2MB）。

**维护策略**：升级 WebView2 SDK 时，先跑本文件的四项矩阵；只要官方 SDK 仍不支持 raw Win32 NativeAOT，
就继续固定 `WebView2Aot` 版本并保留回退方案。
