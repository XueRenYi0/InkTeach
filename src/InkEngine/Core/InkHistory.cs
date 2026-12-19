namespace InkEngine;

/// <summary>
/// 历史清理（墨迹 B，2026-10-01）：按"保留期"清掉**过期缓存**。
///
/// 三条边界（用户拍板，见 计划-更多面板与课堂工具.md 6.4.2）：
///   · **默认保留 1 年（365 天）**（偏好不写 = 365 天），"0" = 永久一份都不删；
///   · 只清三类**缓存**：`Ppt\{课件}\` / `Doc\{文档}\`（下次进放映/打开会按需重读的批注）与
///     `Backup\*.inkb`（"打开前备份"，本来就只留最近 5 份）；
///   · **永不动"当前板书"**：`autosave.ink` / `inkteach-session.ink` 根本不在上面
///     这些目录里——"不在扫描范围"就是它们最可靠的保护，不靠判断。
/// </summary>
internal static class InkHistory
{
    /// <summary>保留期偏好（`ui.historyDays`）→ 天数；缺省默认 365 天（1 年），"0" = 永久。</summary>
    public static int RetentionDays(string pref) => pref switch
    {
        "0" or "forever" => 0,
        "90" => 90,
        "30" => 30,
        "7" => 7,
        "365" or null or "" => 365,
        _ => 365,
    };

    /// <summary>
    /// 清一次。返回（删掉的文件数、删掉的空目录数）。
    /// 时间基准用**最后写盘时间**（UTC），和用户"什么时候用的"一致。
    /// </summary>
    public static (int Files, int Dirs) Sweep(int days)
    {
        if (days <= 0) return (0, 0);              // 永久：一份都不删
        var cutoff = DateTime.UtcNow.AddDays(-days);
        int files = 0, dirs = 0;

        // ---- PPT 缓存：一份演示文稿一个目录 ----
        try
        {
            if (Directory.Exists(PptStore.Root))
            {
                foreach (var dir in Directory.GetDirectories(PptStore.Root))
                {
                    try
                    {
                        foreach (var f in Directory.GetFiles(dir))
                        {
                            if (File.GetLastWriteTimeUtc(f) >= cutoff) continue;
                            File.Delete(f);
                            files++;
                        }
                        // 文件清光的课件目录也删掉（留一堆空目录会让诊断失去意义）
                        if (Directory.GetFiles(dir).Length == 0
                            && Directory.GetDirectories(dir).Length == 0)
                        {
                            Directory.Delete(dir);
                            dirs++;
                        }
                    }
                    catch (Exception ex) { Console.WriteLine($"历史清理跳过 {dir}：{ex.Message}"); }
                }
            }
        }
        catch (Exception ex) { Console.WriteLine("历史清理（PPT 缓存）失败：" + ex.Message); }

        // ---- 文档批注缓存：一份文档一个目录（与 PPT 缓存同构）----
        SweepDocCache(cutoff, ref files, ref dirs);

        // ---- 打开前备份 ----
        try
        {
            if (Directory.Exists(InkFileStore.BackupDir))
            {
                foreach (var f in Directory.GetFiles(InkFileStore.BackupDir, "*.inkb"))
                {
                    if (File.GetLastWriteTimeUtc(f) >= cutoff) continue;
                    File.Delete(f);
                    files++;
                }
            }
        }
        catch (Exception ex) { Console.WriteLine("历史清理（备份）失败：" + ex.Message); }

        // ---- 板书历史（2026-10-14 加）----
        // 它自己另有一条**总量 1 GB 的轮转**（见 BoardHistory.Enforce）；这里叠加的是
        // 用户选的"保留多少天"——两个上限取更严的那个。扫描范围仍然只有我们自己的目录。
        try
        {
            if (Directory.Exists(BoardHistory.Dir))
            {
                foreach (var f in Directory.GetFiles(BoardHistory.Dir, "*.inkb"))
                {
                    if (File.GetLastWriteTimeUtc(f) >= cutoff) continue;
                    File.Delete(f);
                    files++;
                }
            }
        }
        catch (Exception ex) { Console.WriteLine("历史清理（板书历史）失败：" + ex.Message); }
        BoardHistory.InvalidateCountCache();

        return (files, dirs);
    }

    /// <summary>清理过期文档批注缓存：只删早于 cutoff 的文件，清光的目录一并删掉。</summary>
    private static void SweepDocCache(DateTime cutoff, ref int files, ref int dirs)
    {
        try
        {
            if (!Directory.Exists(DocStore.Root)) return;
            foreach (var dir in Directory.GetDirectories(DocStore.Root))
            {
                try
                {
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        if (File.GetLastWriteTimeUtc(f) >= cutoff) continue;
                        File.Delete(f);
                        files++;
                    }
                    if (Directory.GetFiles(dir).Length == 0
                        && Directory.GetDirectories(dir).Length == 0)
                    {
                        Directory.Delete(dir);
                        dirs++;
                    }
                }
                catch (Exception ex) { Console.WriteLine($"历史清理跳过 {dir}：{ex.Message}"); }
            }
        }
        catch (Exception ex) { Console.WriteLine("历史清理（文档批注缓存）失败：" + ex.Message); }
    }
}
