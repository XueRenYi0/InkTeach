// [职责] 没读进来的笔记文件：登记、禁止覆盖和删除；要写新内容或老师清空时先把原文件挪到一边。
// [测试] --unittest Unreadable

using System.Globalization;

namespace InkEngine;

/// <summary>
/// 笔记文件**在盘上、但没读进内存**：被杀软 / 网盘占用、由更新版本写入、已损坏，
/// 或者打开时“自动保存”关着、压根没去读。
///
/// 这种页在内存里是空的，但空 ≠ 老师清空了。以前按“没有笔记”处理，关文档时会把原文件删掉。
/// 现在两个存储（<see cref="PptStore"/> / <see cref="DocStore"/>）按这里的登记办事：
///   · 保存时发现是空的：什么都不做，原文件留着；
///   · 写新内容 / 老师明确清空：先把原文件挪进同目录的 `unreadable-时间戳`；挪不动就不写。
/// 只在内存里记，下次启动重新读一遍再判断。
/// </summary>
internal static class UnreadableNotes
{
    private static readonly object Gate = new();
    private static readonly HashSet<string> Paths = new(StringComparer.OrdinalIgnoreCase);

    public static void Mark(string path) { lock (Gate) Paths.Add(path); }

    public static void Clear(string path) { lock (Gate) Paths.Remove(path); }

    public static bool Contains(string path) { lock (Gate) return Paths.Contains(path); }

    /// <summary>
    /// 写或清空之前调用。true = 可以动手（没登记过，或原文件已挪开）；
    /// false = 原文件还占着、挪不动，这次别动（内容还在内存里，下次保存再试）。
    /// </summary>
    public static bool SetAside(string path)
    {
        if (!Contains(path)) return true;
        try
        {
            if (File.Exists(path))
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
                string dir = Path.Combine(Path.GetDirectoryName(path) ?? "", "unreadable-" + stamp);
                string dest = Path.Combine(dir, Path.GetFileName(path));
                // 同毫秒写两次可能撞名：给归档目录再加短随机后缀，确保绝不覆盖旧归档。
                if (File.Exists(dest))
                {
                    dir += "-" + Guid.NewGuid().ToString("N")[..4];
                    dest = Path.Combine(dir, Path.GetFileName(path));
                }
                Directory.CreateDirectory(dir);
                File.Move(path, dest);
                Console.WriteLine("[笔记] 没读进来的旧文件已另存：" + dir);
            }
            Clear(path);
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[笔记] 旧文件没读进来、也挪不开，这次先不动它：" + ex.Message);
            return false;
        }
    }
}
