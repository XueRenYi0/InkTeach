// [职责] 文档（PDF/图片）多场次历史墨迹归档与全历史按时间正序去重合并（镜像 PptSessionStore）。
// [测试] --unittest DocSessionStore_

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace InkEngine;

/// <summary>
/// 文档模式（PDF / 图片）的按场次历史墨迹存档：
///   · 与 PPT 共用 <see cref="PptSessionStore.ResolveEntryPolicy"/> 策略：
///     「自动保存开 + 自动恢复关」时，打开文档先归档旧活动墨迹再开空白页，不覆盖丢失历史板书；
///   · 菜单「历史墨迹…」可手动选择任意一次保存的场次加载；
///   · 导出批注 PDF 或带板书图片时，可将全部历史场次 + 当前内存按时间正序去重合并。
/// </summary>
internal static class DocSessionStore
{
    private const string SessionsDirName = "sessions";
    private const string NotesFileName = "notes.inkb";
    private const string MetaFileName = "meta.txt";

    internal static string DocDir(string storeKey) => Path.Combine(DocStore.Root, storeKey ?? "");
    internal static string SessionsDir(string storeKey) => Path.Combine(DocDir(storeKey), SessionsDirName);

    /// <summary>若活动文档侧车（<c>DocStore</c>）存在且有墨迹，将其归档为一条独立历史场次；可选清除活动文件。</summary>
    internal static string ArchiveActiveIfNeeded(string storeKey, bool clearActive)
    {
        if (string.IsNullOrWhiteSpace(storeKey)) return null;
        if (DocStore.Read(storeKey, out var blob) != NoteRead.Loaded || blob == null) return null;

        int strokeCount = CountStrokesSafe(blob);
        if (strokeCount <= 0)
        {
            if (clearActive) DocStore.Delete(storeKey);
            return null;
        }

        string archivedId = null;
        try
        {
            if (!HasIdenticalLatestSession(storeKey, blob))
            {
                string activePath = Path.Combine(DocDir(storeKey), "0.inkb");
                DateTime mtime = File.Exists(activePath) ? File.GetLastWriteTime(activePath) : DateTime.Now;
                string sid = MakeUniqueSessionId(storeKey, mtime);
                WriteSessionBlob(storeKey, sid, mtime, blob, strokeCount);
                archivedId = sid;
            }
            if (clearActive) DocStore.Delete(storeKey);
        }
        catch (Exception ex)
        {
            Console.WriteLine("[文档 历史] 归档旧墨迹失败：" + ex.Message);
        }
        return archivedId;
    }

    /// <summary>保存或更新本次文档会话的历史快照；返回本次会话 ID。</summary>
    internal static string SaveSessionSnapshot(string storeKey, IReadOnlyList<Stroke> strokes, string existingSessionId)
    {
        if (string.IsNullOrWhiteSpace(storeKey) || strokes == null || strokes.Count == 0)
            return existingSessionId;
        try
        {
            byte[] blob = InkSerializer.SaveStrokes(strokes);
            DateTime now = DateTime.Now;
            string sid = string.IsNullOrWhiteSpace(existingSessionId)
                ? MakeUniqueSessionId(storeKey, now)
                : existingSessionId;
            WriteSessionBlob(storeKey, sid, now, blob, strokes.Count);
            return sid;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[文档 历史] 保存场次快照失败：" + ex.Message);
            return existingSessionId;
        }
    }

    /// <summary>列出该文档全部历史场次（按时间倒序，最新在前，供「历史墨迹…」菜单展示）。</summary>
    internal static List<PptSessionStore.SessionInfo> ListSessions(string storeKey)
    {
        var list = ListSessionsChronological(storeKey);
        list.Reverse();
        return list;
    }

    /// <summary>按时间正序（从早到晚）列出全部历史场次，供导出合并。</summary>
    internal static List<PptSessionStore.SessionInfo> ListSessionsChronological(string storeKey)
    {
        var list = new List<PptSessionStore.SessionInfo>();
        if (string.IsNullOrWhiteSpace(storeKey)) return list;
        string sdir = SessionsDir(storeKey);
        if (!Directory.Exists(sdir)) return list;

        foreach (string dir in Directory.GetDirectories(sdir))
        {
            string id = Path.GetFileName(dir);
            string notesPath = Path.Combine(dir, NotesFileName);
            if (!File.Exists(notesPath)) continue;

            DateTime savedAt = ParseTimestampFromId(id, File.GetLastWriteTime(notesPath));
            int strokes = ReadMetaStrokeCount(Path.Combine(dir, MetaFileName));
            if (strokes < 0)
            {
                try { strokes = CountStrokesSafe(File.ReadAllBytes(notesPath)); }
                catch { strokes = 0; }
            }
            if (strokes <= 0) continue;
            list.Add(new PptSessionStore.SessionInfo
            {
                Id = id,
                Dir = dir,
                CreatedUtc = savedAt.ToUniversalTime(),
                PageCount = 1,
                StrokeCount = strokes,
            });
        }
        list.Sort((a, b) =>
        {
            int c = a.CreatedUtc.CompareTo(b.CreatedUtc);
            return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
        });
        return list;
    }

    /// <summary>读取某一历史场次的全部墨迹。</summary>
    internal static List<Stroke> LoadSessionStrokes(string storeKey, string sessionId, out int maxId)
    {
        maxId = 0;
        if (string.IsNullOrWhiteSpace(storeKey) || string.IsNullOrWhiteSpace(sessionId))
            return new List<Stroke>();
        string notesPath = Path.Combine(SessionsDir(storeKey), sessionId, NotesFileName);
        if (!File.Exists(notesPath)) return new List<Stroke>();
        try
        {
            return InkSerializer.LoadStrokes(File.ReadAllBytes(notesPath), out maxId);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[文档 历史] 读取场次 {sessionId} 失败：{ex.Message}");
            return new List<Stroke>();
        }
    }

    /// <summary>
    /// 按时间正序收集并去重合并该文档的全部历史墨迹（历史归档场次 → 活动侧车 → 当前内存）。
    /// </summary>
    internal static List<Stroke> CollectAllHistoricalStrokes(
        string storeKey, IReadOnlyList<Stroke> liveStrokes, out int sessionCount)
    {
        var merged = new List<Stroke>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        sessionCount = 0;

        void Append(IEnumerable<Stroke> list)
        {
            if (list == null) return;
            foreach (var s in list)
            {
                if (s == null) continue;
                if (seen.Add(PptInkExport.StrokeSignature(s)))
                    merged.Add(s);
            }
        }

        if (!string.IsNullOrWhiteSpace(storeKey))
        {
            var sessions = ListSessionsChronological(storeKey);
            foreach (var sess in sessions)
            {
                var ss = LoadSessionStrokes(storeKey, sess.Id, out _);
                if (ss.Count > 0)
                {
                    Append(ss);
                    sessionCount++;
                }
            }

            if (DocStore.Read(storeKey, out var activeBlob) == NoteRead.Loaded && activeBlob != null)
            {
                try
                {
                    var active = InkSerializer.LoadStrokes(activeBlob, out _);
                    if (active.Count > 0) Append(active);
                }
                catch { /* 损坏侧车不阻塞导出 */ }
            }
        }

        if (liveStrokes != null && liveStrokes.Count > 0)
            Append(liveStrokes);

        return merged;
    }

    /// <summary>删除该文档的全部历史场次（老师明确执行「清除全部墨迹」时调用）。</summary>
    internal static void DeleteAllSessions(string storeKey)
    {
        if (string.IsNullOrWhiteSpace(storeKey)) return;
        string sdir = SessionsDir(storeKey);
        if (!Directory.Exists(sdir)) return;
        try { Directory.Delete(sdir, recursive: true); }
        catch (Exception ex) { Console.WriteLine("[文档 历史] 清理历史目录失败：" + ex.Message); }
    }

    private static void WriteSessionBlob(string storeKey, string sessionId, DateTime savedAt, byte[] blob, int strokeCount)
    {
        string dir = Path.Combine(SessionsDir(storeKey), sessionId);
        Directory.CreateDirectory(dir);
        string dst = Path.Combine(dir, NotesFileName);
        string tmp = dst + ".tmp";
        File.WriteAllBytes(tmp, blob);
        File.Move(tmp, dst, overwrite: true);

        string metaPath = Path.Combine(dir, MetaFileName);
        File.WriteAllText(metaPath,
            $"savedAt={savedAt.ToString("O", CultureInfo.InvariantCulture)}\nstrokes={strokeCount}\n");
    }

    private static bool HasIdenticalLatestSession(string storeKey, byte[] activeBlob)
    {
        var sessions = ListSessions(storeKey);
        if (sessions.Count == 0) return false;
        string latestPath = Path.Combine(SessionsDir(storeKey), sessions[0].Id, NotesFileName);
        if (!File.Exists(latestPath)) return false;
        try
        {
            byte[] prev = File.ReadAllBytes(latestPath);
            return prev.Length == activeBlob.Length && prev.AsSpan().SequenceEqual(activeBlob);
        }
        catch { return false; }
    }

    private static string MakeUniqueSessionId(string storeKey, DateTime at)
    {
        string baseId = at.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string sdir = SessionsDir(storeKey);
        string id = baseId;
        int n = 1;
        while (Directory.Exists(Path.Combine(sdir, id)))
            id = $"{baseId}-{n++}";
        return id;
    }

    private static DateTime ParseTimestampFromId(string id, DateTime fallback)
    {
        if (id != null && id.Length >= 15
            && DateTime.TryParseExact(id[..15], "yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt;
        return fallback;
    }

    private static int ReadMetaStrokeCount(string metaPath)
    {
        if (!File.Exists(metaPath)) return -1;
        try
        {
            foreach (string line in File.ReadAllLines(metaPath))
            {
                if (line.StartsWith("strokes=", StringComparison.Ordinal)
                    && int.TryParse(line[8..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                    return n;
            }
        }
        catch { /* 忽略 */ }
        return -1;
    }

    private static int CountStrokesSafe(byte[] blob)
    {
        if (blob == null || blob.Length == 0) return 0;
        try { return InkSerializer.LoadStrokes(blob, out _).Count; }
        catch { return 0; }
    }
}
