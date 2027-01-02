// [职责] PPT 按场次历史墨迹存储与 SlideID→页码映射：支持关闭自动恢复后保留历次板书并手动调取。
// [测试] --unittest PptSessionStore_

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace InkEngine;

/// <summary>
/// 每次 PPT 放映会话的墨迹快照存储（落在 <c>PptStore.Root/&lt;key&gt;/sessions/&lt;yyyyMMdd-HHmmss-fff&gt;/</c>）。
///
/// 职责：
/// 1. 「自动保存开 + 自动恢复关」时，新开 PPT 不自动加载旧墨迹，同时把之前落盘的旧墨迹
///    归档成独立场次快照，避免新会话按 SlideID 覆盖掉前几节课的板书。
/// 2. 给 PPT 菜单「历史墨迹…」提供带时间戳的场次列表，让老师按需手动加载某一次墨迹。
/// 3. 给「另存为带板书 PPT」提供按时间正序排列的全部历史场次与 SlideID→页码映射。
/// </summary>
internal static class PptSessionStore
{
    internal const string SessionsDirName = "sessions";
    internal const string MetaFileName = "meta.txt";
    internal const string SlideMapFileName = "slidemap.txt";

    /// <summary>进放映时根据两个独立开关得出的读写策略（抽成纯函数便于单测）。</summary>
    internal readonly record struct EntryPolicy(
        bool ShouldAutoRestore,
        bool ShouldSave,
        bool ShouldArchiveAndClearRoot);

    /// <summary>
    /// 明确拆分「自动保存」与「自动恢复」两项开关的职责：
    /// - autoRestoreOn = true：打开 PPT 时自动加载上次墨迹；
    /// - autoRestoreOn = false：打开 PPT 时从空白开始，绝不自动铺回旧墨迹；
    ///   若同时开启了 autoSaveOn，须先把活动目录里的旧墨迹归档成历史场次再清空活动目录，
    ///   确保旧板书不会丢失、也不会混进新会话。
    /// </summary>
    internal static EntryPolicy ResolveEntryPolicy(bool autoSaveOn, bool autoRestoreOn)
        => new(
            ShouldAutoRestore: autoRestoreOn,
            ShouldSave: autoSaveOn,
            ShouldArchiveAndClearRoot: !autoRestoreOn && autoSaveOn);

    internal sealed class SessionInfo
    {
        public string Id = "";
        public string Dir = "";
        public DateTime CreatedUtc;
        public int PageCount;
        public int StrokeCount;
        public string Fingerprint = "";
        public Dictionary<int, int> SlideMap = new();

        public string TimeOverride = "";
        public string DetailOverride = "";

        public DateTime CreatedLocal => CreatedUtc.ToLocalTime();
        public string TimeLabel => string.IsNullOrEmpty(TimeOverride)
            ? CreatedLocal.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture) : TimeOverride;
        public string DetailLabel => string.IsNullOrEmpty(DetailOverride)
            ? $"{PageCount}页 · {StrokeCount}笔" : DetailOverride;
    }

    internal static string DeckDir(string key) => Path.Combine(PptStore.Root, key);
    internal static string SessionsRoot(string key) => Path.Combine(DeckDir(key), SessionsDirName);

    /// <summary>把 SlideID→1基页码 映射持久化到课件目录，供历史加载与带板书导出使用。</summary>
    internal static void SaveSlideMap(string key, IReadOnlyDictionary<int, int> slideMap)
    {
        if (string.IsNullOrWhiteSpace(key) || slideMap == null || slideMap.Count == 0) return;
        try
        {
            var merged = LoadSlideMap(key);
            foreach (var kv in slideMap)
                if (kv.Value > 0) merged[kv.Key] = kv.Value;

            Directory.CreateDirectory(DeckDir(key));
            var sb = new StringBuilder();
            foreach (var kv in merged.OrderBy(x => x.Value).ThenBy(x => x.Key))
                sb.Append(kv.Key.ToString(CultureInfo.InvariantCulture))
                  .Append('=')
                  .Append(kv.Value.ToString(CultureInfo.InvariantCulture))
                  .AppendLine();
            string path = Path.Combine(DeckDir(key), SlideMapFileName);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception ex) { Console.WriteLine("[PPT 历史] 保存页码映射失败：" + ex.Message); }
    }

    /// <summary>读取课件的 SlideID→1基页码 映射。</summary>
    internal static Dictionary<int, int> LoadSlideMap(string key)
    {
        var map = new Dictionary<int, int>();
        if (string.IsNullOrWhiteSpace(key)) return map;
        try
        {
            string path = Path.Combine(DeckDir(key), SlideMapFileName);
            if (!File.Exists(path)) return map;
            foreach (string raw in File.ReadAllLines(path))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                if (int.TryParse(raw.AsSpan(0, eq), NumberStyles.Integer, CultureInfo.InvariantCulture, out int pk)
                    && int.TryParse(raw.AsSpan(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx)
                    && idx > 0)
                    map[pk] = idx;
            }
        }
        catch { /* 映射读取失败按空表处理，不阻塞主流程 */ }
        return map;
    }

    /// <summary>
    /// 把活动目录（<c>PptStore.Root/&lt;key&gt;/*.ink</c>）中尚未归档的旧墨迹保存为一条历史场次；
    /// 若 <paramref name="clearRoot"/> 为 true，归档完成后清理活动目录，避免新空白会话覆盖或混杂旧页。
    /// </summary>
    internal static string ArchiveActiveRootIfNeeded(string key, IReadOnlyDictionary<int, int> slideMap, bool clearRoot)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var pages = new Dictionary<int, byte[]>();
        DateTime latestUtc = DateTime.MinValue;
        try
        {
            string dir = DeckDir(key);
            if (!Directory.Exists(dir)) return null;
            foreach (int pk in PptStore.ListPageKeys(key))
            {
                byte[] blob = PptStore.LoadPage(key, pk);
                if (blob is not { Length: > 0 }) continue;
                pages[pk] = blob;
                string f = Path.Combine(dir, pk.ToString("D8", CultureInfo.InvariantCulture) + ".ink");
                if (File.Exists(f))
                {
                    DateTime wt = File.GetLastWriteTimeUtc(f);
                    if (wt > latestUtc) latestUtc = wt;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PPT 历史] 扫描活动目录失败：" + ex.Message);
            return null;
        }

        string archivedId = null;
        if (pages.Count > 0)
        {
            var map = MergeSlideMaps(LoadSlideMap(key), slideMap);
            DateTime stampUtc = latestUtc > DateTime.MinValue ? latestUtc : DateTime.UtcNow;
            archivedId = SaveSessionSnapshot(key, pages, map, existingSessionId: null, createdUtcOverride: stampUtc);
        }

        if (clearRoot && pages.Count > 0)
        {
            foreach (int pk in pages.Keys)
                PptStore.DeletePage(key, pk);
        }
        return archivedId;
    }

    /// <summary>保存或更新一条历史场次快照；若与最新场次内容完全一致则跳过，避免重复条目。</summary>
    internal static string SaveSessionSnapshot(
        string key,
        IReadOnlyDictionary<int, byte[]> pages,
        IReadOnlyDictionary<int, int> slideMap,
        string existingSessionId = null,
        DateTime? createdUtcOverride = null)
    {
        if (string.IsNullOrWhiteSpace(key) || pages == null || pages.Count == 0) return existingSessionId;
        var nonEmpty = new Dictionary<int, byte[]>();
        foreach (var kv in pages)
            if (kv.Value is { Length: > 0 }) nonEmpty[kv.Key] = kv.Value;
        if (nonEmpty.Count == 0) return existingSessionId;

        string fp = ComputeFingerprint(nonEmpty);
        if (string.IsNullOrWhiteSpace(existingSessionId))
        {
            var existing = ListSessions(key);
            if (existing.Count > 0 && string.Equals(existing[0].Fingerprint, fp, StringComparison.Ordinal))
                return existing[0].Id;
        }

        DateTime createdUtc = createdUtcOverride ?? DateTime.UtcNow;
        string id = string.IsNullOrWhiteSpace(existingSessionId)
            ? AllocateSessionId(key, createdUtc)
            : existingSessionId;

        try
        {
            string dir = Path.Combine(SessionsRoot(key), id);
            Directory.CreateDirectory(dir);

            // 若是更新本场次快照，先移除已不再存在的页文件
            foreach (string old in Directory.GetFiles(dir, "*.ink"))
            {
                string stem = Path.GetFileNameWithoutExtension(old);
                if (!int.TryParse(stem, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pk)
                    || !nonEmpty.ContainsKey(pk))
                {
                    try { File.Delete(old); } catch { /* 忽略清理失败 */ }
                }
            }

            int totalStrokes = 0;
            foreach (var kv in nonEmpty)
            {
                string path = Path.Combine(dir, kv.Key.ToString("D8", CultureInfo.InvariantCulture) + ".ink");
                string tmp = path + ".tmp";
                File.WriteAllBytes(tmp, kv.Value);
                File.Move(tmp, path, overwrite: true);
                totalStrokes += CountStrokesSafe(kv.Value);
            }

            var mergedMap = MergeSlideMaps(LoadSlideMap(key), slideMap);
            WriteMeta(dir, createdUtc, nonEmpty.Count, totalStrokes, fp, mergedMap);
            return id;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[PPT 历史] 写入场次快照失败：" + ex.Message);
            return existingSessionId;
        }
    }

    /// <summary>按时间倒序（最新在前）列出该 PPT 的所有历史场次（供手动加载 UI 使用）。</summary>
    internal static List<SessionInfo> ListSessions(string key)
    {
        var list = ListSessionsChronological(key);
        list.Reverse();
        return list;
    }

    /// <summary>按时间正序（最早在前）列出该 PPT 的所有历史场次（供全历史合并导出使用）。</summary>
    internal static List<SessionInfo> ListSessionsChronological(string key)
    {
        var list = new List<SessionInfo>();
        if (string.IsNullOrWhiteSpace(key)) return list;
        string root = SessionsRoot(key);
        if (!Directory.Exists(root)) return list;
        try
        {
            foreach (string dir in Directory.GetDirectories(root))
            {
                var info = ReadSessionInfo(dir);
                if (info != null && info.PageCount > 0) list.Add(info);
            }
            list.Sort((a, b) =>
            {
                int c = a.CreatedUtc.CompareTo(b.CreatedUtc);
                return c != 0 ? c : StringComparer.Ordinal.Compare(a.Id, b.Id);
            });
        }
        catch (Exception ex) { Console.WriteLine("[PPT 历史] 枚举场次失败：" + ex.Message); }
        return list;
    }

    /// <summary>读取指定历史场次的全部页数据。</summary>
    internal static Dictionary<int, byte[]> LoadSessionPages(string key, string sessionId)
    {
        var pages = new Dictionary<int, byte[]>();
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(sessionId)) return pages;
        string dir = Path.Combine(SessionsRoot(key), sessionId);
        if (!Directory.Exists(dir)) return pages;
        try
        {
            foreach (string f in Directory.GetFiles(dir, "*.ink"))
            {
                string stem = Path.GetFileNameWithoutExtension(f);
                if (!int.TryParse(stem, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pk)) continue;
                byte[] bytes = File.ReadAllBytes(f);
                if (bytes.Length > 0) pages[pk] = bytes;
            }
        }
        catch (Exception ex) { Console.WriteLine("[PPT 历史] 读取场次失败：" + ex.Message); }
        return pages;
    }

    private static string AllocateSessionId(string key, DateTime createdUtc)
    {
        string baseId = createdUtc.ToLocalTime().ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        string root = SessionsRoot(key);
        if (!Directory.Exists(Path.Combine(root, baseId))) return baseId;
        for (int i = 1; i < 1000; i++)
        {
            string candidate = $"{baseId}-{i:D2}";
            if (!Directory.Exists(Path.Combine(root, candidate))) return candidate;
        }
        return baseId + "-" + Guid.NewGuid().ToString("N")[..6];
    }

    private static SessionInfo ReadSessionInfo(string dir)
    {
        try
        {
            string id = Path.GetFileName(dir);
            var inkFiles = Directory.GetFiles(dir, "*.ink");
            if (inkFiles.Length == 0) return null;

            var info = new SessionInfo
            {
                Id = id,
                Dir = dir,
                CreatedUtc = Directory.GetLastWriteTimeUtc(dir),
                PageCount = inkFiles.Length,
            };

            string metaPath = Path.Combine(dir, MetaFileName);
            if (File.Exists(metaPath))
            {
                foreach (string raw in File.ReadAllLines(metaPath))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw[..eq].Trim();
                    string v = raw[(eq + 1)..].Trim();
                    switch (k)
                    {
                        case "createdUtc":
                            if (DateTime.TryParse(v, CultureInfo.InvariantCulture,
                                    DateTimeStyles.RoundtripKind, out var dt))
                                info.CreatedUtc = dt.ToUniversalTime();
                            break;
                        case "pages":
                            if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pc))
                                info.PageCount = pc;
                            break;
                        case "strokes":
                            if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sc))
                                info.StrokeCount = sc;
                            break;
                        case "fingerprint":
                            info.Fingerprint = v;
                            break;
                        case "slideMap":
                            ParseSlideMapInline(v, info.SlideMap);
                            break;
                    }
                }
            }
            if (info.StrokeCount == 0)
            {
                int total = 0;
                foreach (string f in inkFiles)
                    total += CountStrokesSafe(File.ReadAllBytes(f));
                info.StrokeCount = total;
            }
            return info;
        }
        catch { return null; /* 坏目录跳过，不影响其他历史场次 */ }
    }

    private static void WriteMeta(string dir, DateTime createdUtc, int pages, int strokes,
                                  string fingerprint, IReadOnlyDictionary<int, int> slideMap)
    {
        var sb = new StringBuilder();
        sb.Append("createdUtc=").Append(createdUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)).AppendLine();
        sb.Append("pages=").Append(pages.ToString(CultureInfo.InvariantCulture)).AppendLine();
        sb.Append("strokes=").Append(strokes.ToString(CultureInfo.InvariantCulture)).AppendLine();
        sb.Append("fingerprint=").Append(fingerprint).AppendLine();
        if (slideMap is { Count: > 0 })
        {
            sb.Append("slideMap=");
            bool first = true;
            foreach (var kv in slideMap.OrderBy(x => x.Value).ThenBy(x => x.Key))
            {
                if (!first) sb.Append(',');
                sb.Append(kv.Key.ToString(CultureInfo.InvariantCulture))
                  .Append(':')
                  .Append(kv.Value.ToString(CultureInfo.InvariantCulture));
                first = false;
            }
            sb.AppendLine();
        }
        string path = Path.Combine(dir, MetaFileName);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
        File.Move(tmp, path, overwrite: true);
    }

    private static void ParseSlideMapInline(string text, Dictionary<int, int> dest)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            int col = part.IndexOf(':');
            if (col <= 0) continue;
            if (int.TryParse(part.AsSpan(0, col), NumberStyles.Integer, CultureInfo.InvariantCulture, out int pk)
                && int.TryParse(part.AsSpan(col + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx)
                && idx > 0)
                dest[pk] = idx;
        }
    }

    private static Dictionary<int, int> MergeSlideMaps(Dictionary<int, int> baseMap, IReadOnlyDictionary<int, int> overlay)
    {
        var merged = new Dictionary<int, int>(baseMap);
        if (overlay != null)
            foreach (var kv in overlay)
                if (kv.Value > 0) merged[kv.Key] = kv.Value;
        return merged;
    }

    private static string ComputeFingerprint(IReadOnlyDictionary<int, byte[]> pages)
    {
        using var sha = SHA256.Create();
        foreach (var kv in pages.OrderBy(x => x.Key))
        {
            byte[] keyBytes = BitConverter.GetBytes(kv.Key);
            sha.TransformBlock(keyBytes, 0, keyBytes.Length, null, 0);
            byte[] lenBytes = BitConverter.GetBytes(kv.Value.Length);
            sha.TransformBlock(lenBytes, 0, lenBytes.Length, null, 0);
            sha.TransformBlock(kv.Value, 0, kv.Value.Length, null, 0);
        }
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash!).ToLowerInvariant();
    }

    private static int CountStrokesSafe(byte[] blob)
    {
        try { return InkSerializer.LoadStrokes(blob, out _).Count; }
        catch { return 0; /* 损坏文件不阻塞列表统计 */ }
    }
}

/// <summary>
/// PPT 场次历史 / 页码映射 / 带板书导出 / 历史浮层的运行时状态聚合。
/// <see cref="InkEngine"/> 只挂一个实例字段，避免把多个 _ppt* 字段散落在主类上，
/// 也避免新增字段扩大跨文件状态爆炸半径（ADR-005 D1）。
/// </summary>
internal sealed class PptSessionState
{
    public string FullName = "";
    public readonly Dictionary<int, int> SlideMap = new();
    public string SessionId;
    public bool AutoRestoreThisSession;
    public List<PptSessionStore.SessionInfo> Sessions = new();
    public volatile bool Exporting;
    public bool HistoryOpen;
    public string CopyCandidateKey = "";
    public string CopyCandidateName = "";

    // 血缘索引 O(1) 缓存：同一键/路径/HasInk 时不重复读 128KB 哈希与解压整份 .pptx。
    public string IndexedKey = "";
    public string IndexedPath = "";
    public bool IndexedHasInk;
}
