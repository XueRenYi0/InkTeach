// [职责] 笔记仓库：PPT 批注和文档批注共用的落盘规则（目录、认源文件、归档、读写删、没读进来的保护）。
// [测试] --unittest NoteStore

using System.Globalization;
using System.Text;

namespace InkEngine;

/// <summary>读一份笔记的三种结果。**“没有”和“读失败”必须分开**：后者的原文件不许删、不许覆盖。</summary>
internal enum NoteRead { Missing, Loaded, Unreadable }

/// <summary>
/// 一类笔记的落盘仓库：`{根}\{键}\{名}.inkb`，同目录放 `identity.txt`（认源文件）和归档子目录。
///
/// <see cref="PptStore"/>（一页一个文件）和 <see cref="DocStore"/>（整份一个文件）以前各写一套，
/// 同一个错误要修两遍。现在规则都在这里，那两个类只管“键和文件名怎么来”。
/// 根目录仍然分开：文档和演示文稿的生命周期不同，单独清理、迁移都方便。
/// </summary>
internal sealed class NoteStore
{
    private const string Pattern = "*.inkb";
    private readonly Func<string> _root;
    private readonly string _tag;

    /// <param name="root">根目录（每次现取：自检会把它指到临时目录）。</param>
    /// <param name="tag">日志前缀，如“PPT”“文档”。</param>
    public NoteStore(Func<string> root, string tag)
    {
        _root = root;
        _tag = tag;
    }

    public string DirOf(string key) => Path.Combine(_root(), SafeName(key));

    public string FileOf(string key, string name) => Path.Combine(DirOf(key), name + ".inkb");

    /// <summary>把键洗成一个合法目录名（路径里那些 <c>\/:*?"&lt;&gt;|</c> 全换掉）。</summary>
    private static string SafeName(string key)
    {
        if (string.IsNullOrEmpty(key)) return "unnamed";
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(key.Length);
        foreach (char c in key) sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        return sb.ToString();
    }

    // ---- 认源文件 ----------------------------------------------------------

    /// <summary>
    /// 打开前核对源文件。返回 true = **同路径换了另一份文件**，旧笔记已归档到 `stale-*`，这次从空白开始。
    ///
    /// 内容变了不等于换了文件：Office / WPS 正常保存就会重写字节，所以再用
    /// <see cref="NoteSourceIdentity.SameDocument"/> 认一次，改过再保存的同一份保留笔记。
    /// 旧版本目录没有 identity.txt 时，用“源文件创建时间晚于笔记最后写入”做保守判断；
    /// 正常同一份文件（先有文件、后有笔记）不会被误判。
    /// </summary>
    public bool Prepare(string key, IReadOnlyList<string> sources)
    {
        if (string.IsNullOrEmpty(key) || sources == null || sources.Count == 0) return false;
        bool changed = false;
        try
        {
            string current = NoteSourceIdentity.Of(sources);
            if (current.Length == 0) return false;

            string dir = DirOf(key);
            string idPath = Path.Combine(dir, "identity.txt");
            bool rebind = false;
            if (File.Exists(idPath))
            {
                changed = !string.Equals(File.ReadAllText(idPath), current, StringComparison.Ordinal);
                if (changed && NoteSourceIdentity.SameDocument(dir, sources))
                {
                    changed = false;
                    rebind = true;
                    Log("源文件改过、仍是同一份：笔记保留");
                }
            }
            else if (NewestWriteUtc(dir) is { } newest)
            {
                changed = NoteSourceIdentity.AnySourceCreatedAfter(sources, newest);
            }

            if (changed)
            {
                Archive(dir);
                Log($"检测到同路径文件已更换（{NoteSourceIdentity.Describe(sources)}）：旧笔记已归档，不自动加载");
            }

            // 首次打开 / 换过文件才写；同一份文件反复打开不产生无意义的 IO。
            rebind |= changed || !File.Exists(idPath);
            if (rebind)
            {
                Directory.CreateDirectory(dir);
                BackgroundSaver.WriteTextAtomic(idPath, current);
            }
            NoteSourceIdentity.SaveLineage(dir, sources, force: rebind);
        }
        catch (Exception ex)
        {
            // 读不到 / 写不了身份不能挡住老师打开文件，只是失去这一道保险。
            Log("源文件身份核对失败（继续打开）：" + ex.Message);
        }
        return changed;
    }

    /// <summary>目录里最新一份笔记的写入时间；一份都没有 = null。</summary>
    private static DateTime? NewestWriteUtc(string dir)
    {
        if (!Directory.Exists(dir)) return null;
        DateTime? newest = null;
        foreach (var f in Directory.GetFiles(dir, Pattern))
        {
            var t = File.GetLastWriteTimeUtc(f);
            if (newest == null || t > newest) newest = t;
        }
        return newest;
    }

    /// <summary>把旧笔记（和“上次播到第几页”）移进 `stale-时间戳`。</summary>
    private void Archive(string dir)
    {
        if (!Directory.Exists(dir)) return;
        var files = Directory.GetFiles(dir, Pattern).ToList();
        string position = Path.Combine(dir, "Position");
        if (File.Exists(position)) files.Add(position);
        if (files.Count == 0) return;

        string stale = Path.Combine(dir, "stale-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(stale);
        foreach (var f in files)
        {
            try { File.Move(f, Path.Combine(stale, Path.GetFileName(f))); }
            catch (Exception ex) { Log("归档旧笔记失败：" + ex.Message); }
        }
    }

    // ---- 读 ----------------------------------------------------------------

    /// <summary>读一份。读不出来会登记保护（见 <see cref="UnreadableNotes"/>），读成功就解除。</summary>
    public NoteRead Read(string key, string name, out byte[] blob)
    {
        blob = null;
        var path = FileOf(key, name);
        try
        {
            blob = BackgroundSaver.ReadBytesWithRetry(path);
            UnreadableNotes.Clear(path);
            return blob == null ? NoteRead.Missing : NoteRead.Loaded;
        }
        catch (Exception ex)
        {
            Log($"批注文件 {name} 读不出来（原文件保留）：{ex.Message}");
            UnreadableNotes.Mark(path);
            return NoteRead.Unreadable;
        }
    }

    public bool Exists(string key, string name)
    {
        try { return File.Exists(FileOf(key, name)); }
        catch { return false; }
    }

    /// <summary>字节读到了、但解析失败（更新版本写的 / 已损坏）：同样按“读不出来”保护。</summary>
    public void Protect(string key, string name) => UnreadableNotes.Mark(FileOf(key, name));

    public bool IsProtected(string key, string name) => UnreadableNotes.Contains(FileOf(key, name));

    // ---- 写和删 ------------------------------------------------------------

    /// <summary>走统一写盘队列写一份（<paramref name="blob"/> 为 null = 删）。
    /// <paramref name="wait"/> = 等它落完才返回。返回 false = 没有排进队列（旧文件没读进来、又挪不开）。</summary>
    public bool WriteQueued(string key, string name, byte[] blob, bool wait)
    {
        var path = FileOf(key, name);
        bool wasProtected = UnreadableNotes.Contains(path);
        if (!UnreadableNotes.SetAside(path)) return false;
        if (blob == null && wasProtected) return false;      // 原文件已挪开，没有东西可删
        if (wait) BackgroundSaver.WriteBlocking(_tag + " 批注", path, blob);
        else BackgroundSaver.Post(_tag + " 批注", path, blob);
        return true;
    }

    /// <summary>当场写完，失败抛异常（调用方要告诉老师“没存上”）。先写 .tmp 再换名，断电不留坏文件。</summary>
    public void WriteNow(string key, string name, byte[] blob)
    {
        var path = FileOf(key, name);
        if (!UnreadableNotes.SetAside(path)) throw new IOException("旧批注文件被占用，暂不覆盖");
        Directory.CreateDirectory(DirOf(key));
        string tmp = path + ".tmp";
        File.WriteAllBytes(tmp, blob);
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>
    /// 老师明确清空：把这份文件的笔记从盘上删掉。不能指望“写一份空内容”那条间接路——
    /// 自动保存关着时它不走，老师会发现“我清了，怎么还有”。
    /// 归档和 `Position` 留着；没读进来的文件只挪开、不删。
    /// </summary>
    public void DeleteAll(string key)
    {
        try
        {
            var dir = DirOf(key);
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir, Pattern))
                if (!UnreadableNotes.Contains(f)) File.Delete(f);
                else UnreadableNotes.SetAside(f);
            foreach (var f in Directory.GetFiles(dir, Pattern + ".tmp")) File.Delete(f);
        }
        catch (Exception ex) { Log("删批注失败：" + ex.Message); }
    }

    private void Log(string message) => Console.WriteLine($"[{_tag}] {message}");
}
