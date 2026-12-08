// [职责] 可写临时目录解析：%TEMP% 不可写时自动退到程序数据目录 / 工作目录。
// [测试] --unittest（TempRootTests）、--iotest / --doctest 的临时落盘

using System.IO;

namespace InkEngine;

/// <summary>
/// 进程内统一的「可写临时目录」解析器（2026-12-08 新增）。
///
/// **为什么需要**：整个程序（含自检、导出、自动存档）大量用
/// <see cref="Path.GetTempPath"/>。它是**纯环境变量读取**，不验证可写性——
/// 一旦执行环境限制 `%TEMP%` 写入，就会在很深的调用点抛
/// <c>UnauthorizedAccessException: Access to the path ... is denied</c>：
///
/// <list type="bullet">
/// <item>自检：`--doctest` / `--passtest` / `--keytest` 直接 FATAL 或卡死</item>
/// <item>产品：导出图片、自动存档、会话恢复全部写不进去</item>
/// </list>
///
/// **退路顺序**（第一次访问时探测一次并缓存）：
/// <list type="number">
/// <item>`%TEMP%`——正常机器，99% 走这里；</item>
/// <item>`%LOCALAPPDATA%\InkTeach\Temp`——程序本来就在这个目录写自动存档和日志；</item>
/// <item>`<当前工作目录>\reports\_selftest-tmp`——某些沙箱整片封掉 `%USERPROFILE%`，
///   但放行工作目录（2026-12-08 本机实测）。</item>
/// </list>
///
/// **仅供自检 / 探针使用**。产品真实路径（用户选的导出目录、`%LOCALAPPDATA%\InkTeach`
/// 的正式存档）**不要**走这里：那些位置写不进去就必须如实报错，不能偷偷换地方。
/// </summary>
internal static class TempRoot
{
    private static string s_root;
    private static readonly object s_gate = new();

    /// <summary>可写的临时根目录（带尾部分隔符）。首次访问探测并缓存。</summary>
    public static string Path_
    {
        get
        {
            if (s_root != null) return s_root;
            lock (s_gate)
            {
                if (s_root != null) return s_root;

                var systemTemp = Path.GetTempPath();
                if (CanWrite(systemTemp)) { s_root = systemTemp; return s_root; }

                var appTemp = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "InkTeach", "Temp");
                if (TryUse(appTemp)) return s_root;

                var cwdTemp = Path.Combine(Environment.CurrentDirectory, "reports", "_selftest-tmp");
                if (TryUse(cwdTemp)) return s_root;

                // 全都不可写：仍然返回 %TEMP%，让真正的失败在调用点暴露（不在这里吞）。
                Console.WriteLine($"[临时目录] 警告：%TEMP% / {appTemp} / {cwdTemp} 都不可写");
                s_root = systemTemp;
                return s_root;

                bool TryUse(string dir)
                {
                    try
                    {
                        Directory.CreateDirectory(dir);
                        if (!CanWrite(dir)) return false;
                        Console.WriteLine($"[临时目录] %TEMP% 不可写，改用：{dir}");
                        s_root = dir;
                        return true;
                    }
                    catch { return false; }
                }
            }
        }
    }

    /// <summary>在可写临时根下拼一个子路径（不创建目录）。</summary>
    public static string Combine(string name) => Path.Combine(Path_, name);

    /// <summary>
    /// 真写一个探针文件来验证可写性。
    /// **必须真写**：只查 ACL 会被继承规则、AppContainer 能力、文件系统虚拟化骗过去。
    /// </summary>
    private static bool CanWrite(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return false;
        string probe = Path.Combine(dir, $"inkteach-probe-{Environment.ProcessId}-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var fs = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
                fs.WriteByte(0);
            }
            return true;
        }
        catch
        {
            // 探针文件可能已经创建成功、只是 DeleteOnClose 清理失败；尽力删掉，删不掉也没关系
            // （文件名带进程号 + 随机后缀，不会和下一次探针撞）。
            try { if (File.Exists(probe)) File.Delete(probe); } catch { /* 有意忽略：清理失败不影响可写性结论 */ }
            return false;
        }
    }
}
