// [职责] 自检专用临时目录：转调 InkEngine.TempRoot（%TEMP% 不可写时自动退到可写目录）。
// [测试] 无（被 doctest / passtest / keytest / iotest 等调用）

using System.IO;

namespace InkTeach;

/// <summary>
/// 自检用的临时目录入口（2026-12-08 新增）。
///
/// **真正的探测与退路逻辑在 <see cref="InkEngine.TempRoot"/>**——产品侧（自动存档、
/// 导出、自检隔离路径）也要用同一套，放在引擎里才能被两边共用。
/// 这里只做一个短名字的转发，让 42 处调用点读起来干净
/// （`SelfTestTemp.Root` 比 `InkEngine.TempRoot.Path_` 直观）。
///
/// **背景**：自检里 40 处直接用 <see cref="Path.GetTempPath"/> 建目录/写文件。
/// 一旦进程所在的执行环境限制 `%TEMP%` 写入（Windows App Container、学校管控机、
/// 沙箱），就会抛 <c>UnauthorizedAccessException</c>：
///
/// <code>
/// FATAL: System.UnauthorizedAccessException: Access to the path
///        'C:\Users\...\Temp\inkteach-doctest-images' is denied.
/// </code>
///
/// 这种失败**和被测功能毫无关系**，但会让用例判红，还会让开发以为代码坏了。
/// 实测代价（2026-12-08）：`--doctest` / `--passtest` / `--keytest` 各挂满
/// 180 秒超时，一轮全量自检白等 9 分钟。
/// </summary>
internal static class SelfTestTemp
{
    /// <summary>可写的临时根目录（带尾部分隔符，语义同 <see cref="Path.GetTempPath"/>）。</summary>
    public static string Root => InkEngine.TempRoot.Path_;

    /// <summary>在临时根下拼一个子路径（不创建）。</summary>
    public static string Path_(string name) => InkEngine.TempRoot.Combine(name);

    /// <summary>尽力清理一个自检产生的目录（失败不抛）。</summary>
    public static void TryDelete(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch { /* 有意忽略：清理失败不影响用例结论（ADR-005 D5） */ }
    }
}
