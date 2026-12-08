// [职责] 启动分阶段计时：记录 Run() 各阶段的墙钟耗时，供 --report / 日志排查"启动慢在哪"。
// [测试] --unittest（UnitTests.StartupTrace）；运行时看日志 "[启动]" 行

using System.Diagnostics;

namespace InkEngine;

/// <summary>
/// **启动分阶段计时**（2026-12-08 加）。
///
/// 为什么需要：10.2.0 卡顿排查时最大的障碍是"**不知道启动慢在哪**"——
/// 仓库里只有 `Mem.Stage()` 记内存，**没有一处记时间**；`--startupcheck` 验的是
/// 功能正确性，不测耗时。于是只能靠猜。
///
/// 用法（只在 `Run()` 里用，不进热路径）：
/// <code>
/// StartupTrace.Begin();
/// StartupTrace.Mark("Gfx.Init");
/// ...
/// StartupTrace.Mark("PluginHost");
/// StartupTrace.Dump();     // 打完就停表
/// </code>
///
/// 输出格式（一行一条，便于 grep）：
/// <code>
/// [启动]     0.0 ms  begin
/// [启动]    38.4 ms  Gfx.Init            (+38.4)
/// [启动]   102.1 ms  CreateOverlays      (+63.7)
/// [启动]   102.1 ms  TOTAL
/// </code>
///
/// 设计约束：
/// - **零分配热路径**：只在启动时调用几十次，用 `Stopwatch.GetTimestamp()` 不建对象。
/// - **可关闭**：`Enabled=false` 时 `Mark` 直接返回，开销是一次 bool 判断。
/// - **不抛异常**：计时失败绝不能影响启动。
/// - **不改变控制流**：纯粹旁路观测。
/// </summary>
internal static class StartupTrace
{
    /// <summary>总开关。默认开（启动时几十次调用，代价可忽略）。自检模式也开，便于对比。</summary>
    public static bool Enabled = true;

    private struct Entry
    {
        public string Name;
        public double AtMs;
    }

    private static long _t0;
    private static readonly List<Entry> _marks = new(24);
    private static double _timestampToMs;

    /// <summary>开始计时（重置）。重复调用等于重新开始。</summary>
    public static void Begin()
    {
        if (!Enabled) return;
        try
        {
            _timestampToMs = 1000.0 / Stopwatch.Frequency;
            _t0 = Stopwatch.GetTimestamp();
            _marks.Clear();
            _marks.Add(new Entry { Name = "begin", AtMs = 0 });
        }
        catch { Enabled = false; }
    }

    /// <summary>打一个时间点。<paramref name="name"/> 会原样进日志。</summary>
    public static void Mark(string name)
    {
        if (!Enabled) return;
        try
        {
            double at = (Stopwatch.GetTimestamp() - _t0) * _timestampToMs;
            _marks.Add(new Entry { Name = name ?? "", AtMs = at });
        }
        catch { /* 计时失败不影响启动 */ }
    }

    /// <summary>当前已流逝毫秒（给"首帧可见"这类外部打点用）。</summary>
    public static double ElapsedMs
    {
        get
        {
            try { return (Stopwatch.GetTimestamp() - _t0) * _timestampToMs; }
            catch { return 0; }
        }
    }

    /// <summary>
    /// 把结果打到控制台（会进运行日志）。打完自动关闭，避免后续误调用继续累积。
    /// </summary>
    /// <param name="totalLabel">最后一行总耗时用的标签（比如 "窗口可见" / "进入主循环"）。</param>
    public static void Dump(string totalLabel = "TOTAL")
    {
        if (!Enabled) return;
        try
        {
            Enabled = false;
            if (_marks.Count == 0) return;

            Console.WriteLine("[启动] 分阶段耗时（毫秒）：");
            double prev = 0;
            for (int i = 0; i < _marks.Count; i++)
            {
                var m = _marks[i];
                double delta = m.AtMs - prev;
                prev = m.AtMs;
                // 第一行（begin）不打 delta，其余打
                if (i == 0)
                    Console.WriteLine($"  [启动] {m.AtMs,8:F1}  {m.Name}");
                else
                    Console.WriteLine($"  [启动] {m.AtMs,8:F1}  {m.Name,-28}(+{delta,7:F1})");
            }

            double total = (Stopwatch.GetTimestamp() - _t0) * _timestampToMs;
            Console.WriteLine($"  [启动] {total,8:F1}  {totalLabel}");

            // 顺手挑出最贵的 3 段（排查时先看这几个）
            var worst = new List<(string Name, double Ms)>();
            for (int i = 1; i < _marks.Count; i++)
                worst.Add((_marks[i].Name, _marks[i].AtMs - _marks[i - 1].AtMs));
            worst.Sort((a, b) => b.Ms.CompareTo(a.Ms));
            if (worst.Count > 0)
            {
                var top = worst.Count <= 3 ? worst : worst.GetRange(0, 3);
                var sb = new System.Text.StringBuilder("  [启动] 最贵三段：");
                for (int i = 0; i < top.Count; i++)
                {
                    if (i > 0) sb.Append(" | ");
                    sb.Append(top[i].Name).Append(' ').Append(top[i].Ms.ToString("F1")).Append("ms");
                }
                Console.WriteLine(sb.ToString());
            }
        }
        catch { /* 输出失败不影响启动 */ }
    }

    /// <summary>清空并关闭（自检用：避免跨用例累积）。</summary>
    public static void ResetForTest()
    {
        // 有意忽略：自检清理失败不影响主流程（ADR-005 D5）
        try { _marks.Clear(); _t0 = 0; Enabled = false; } catch { /* 自检清理失败不影响主流程 */ }
    }
}
