// [职责] 文档概览页面缩略图的惰性后台渲染与 LRU 缓存（离热渲染路径，大 PDF 不卡顿）。
// [测试] --unittest DocOverview

using System;
using System.Collections.Generic;
using System.Threading;

namespace InkEngine;

/// <summary>
/// 文档概览缩略图缓存：只按需在后台线程渲染可见页附近（±2 页）的小图，
/// 主线程渲染只做 O(1) 字典查找，绝不碰 PDFium 锁或磁盘 IO。
/// 淘汰或替换下来的位图统一排入延迟释放队列，仅在 UI/调用线程释放 COM 资源。
/// </summary>
internal sealed class DocThumbnailCache : IDisposable
{
    public const int DefaultCapacity = 64;

    private readonly int _capacity;
    private readonly object _lock = new();
    private readonly AutoResetEvent _signal = new(false);
    private readonly Dictionary<int, LinkedListNode<(int Page, ImageData Image)>> _map = new();
    private readonly LinkedList<(int Page, ImageData Image)> _lru = new();
    private readonly HashSet<int> _failed = new();
    private readonly List<ImageData> _pendingRelease = new();

    private Thread _worker;
    private volatile bool _disposed;
    private volatile int _generation;

    private int _pageCount;
    private int _wantFirst = -1;
    private int _wantLast = -1;
    private Func<int, (int W, int H)> _sizeAt;
    private Func<int, int, int, byte[]> _generator;
    private Action _onReady;

    public DocThumbnailCache(int capacity = DefaultCapacity)
    {
        _capacity = Math.Max(4, capacity);
    }

    public int CachedCount { get { lock (_lock) return _map.Count; } }

    /// <summary>尚未在 UI 线程释放的待回收位图数量（供单测核验延迟释放）。</summary>
    public int PendingReleaseCount { get { lock (_lock) return _pendingRelease.Count; } }

    /// <summary>在 UI/渲染线程集中释放后台线程淘汰或替换下来的缩略图位图。</summary>
    public int DrainPendingReleases()
    {
        List<ImageData> list;
        lock (_lock)
        {
            if (_pendingRelease.Count == 0) return 0;
            list = new List<ImageData>(_pendingRelease);
            _pendingRelease.Clear();
        }
        ReleaseImages(list);
        return list.Count;
    }

    /// <summary>绑定新文档并准备后台缩略图渲染器（不立刻渲染，等侧栏请求可见区间）。</summary>
    public void Open(int pageCount, Func<int, (int W, int H)> sizeAt,
                     Func<int, int, int, byte[]> generator, Action onReady)
    {
        List<ImageData> toRelease;
        lock (_lock)
        {
            _generation++;
            toRelease = DrainAllLocked();
            _failed.Clear();
            _pageCount = Math.Max(0, pageCount);
            _sizeAt = sizeAt;
            _generator = generator;
            _onReady = onReady;
            _wantFirst = -1;
            _wantLast = -1;
        }
        ReleaseImages(toRelease);
    }

    /// <summary>外观变化（如深色护眼开关）：作废全部缩略图缓存，等下一次渲染请求可见区间时再重渲。</summary>
    public void InvalidateAppearance()
    {
        List<ImageData> toRelease;
        lock (_lock)
        {
            _generation++;
            toRelease = DrainAllLocked();
            _failed.Clear();
            // 清掉待渲区间：避免旧 worker 刚被唤醒就在本帧立刻回填，导致“作废后仍读到旧代次”。
            _wantFirst = -1;
            _wantLast = -1;
        }
        ReleaseImages(toRelease);
    }

    /// <summary>通知缓存当前需要哪些页（已含预取余量）；有缺页时唤醒后台线程。</summary>
    public void RequestRange(int first, int last)
    {
        if (_disposed || _pageCount <= 0) return;
        first = Math.Clamp(first, 0, _pageCount - 1);
        last = Math.Clamp(last, first, _pageCount - 1);
        bool needWake = false;
        lock (_lock)
        {
            _wantFirst = first;
            _wantLast = last;
            for (int i = first; i <= last; i++)
            {
                if (!_map.ContainsKey(i) && !_failed.Contains(i)) { needWake = true; break; }
            }
            if (needWake && _worker == null && !_disposed && _generator != null)
            {
                _worker = new Thread(WorkerLoop)
                {
                    IsBackground = true,
                    Priority = ThreadPriority.BelowNormal,
                    Name = "InkTeach-DocThumb",
                };
                _worker.Start();
            }
        }
        if (needWake) SignalWorkerSafe();
    }

    /// <summary>主线程热路径读取已缓存的缩略图（不阻塞、不触发渲染，并顺手回收待释放位图）。</summary>
    public bool TryGet(int pageIndex, out ImageData image)
    {
        List<ImageData> pending = null;
        image = null;
        bool hit = false;
        lock (_lock)
        {
            if (_pendingRelease.Count > 0)
            {
                pending = new List<ImageData>(_pendingRelease);
                _pendingRelease.Clear();
            }
            if (_map.TryGetValue(pageIndex, out var node))
            {
                if (node != _lru.First)
                {
                    _lru.Remove(node);
                    _lru.AddFirst(node);
                }
                image = node.Value.Image;
                hit = image != null;
            }
        }
        ReleaseImages(pending);
        return hit;
    }

    private void WorkerLoop()
    {
        while (!_disposed)
        {
            int page = -1;
            int gen;
            Func<int, (int W, int H)> sizeAt;
            Func<int, int, int, byte[]> genFn;
            Action onReady;

            lock (_lock)
            {
                gen = _generation;
                sizeAt = _sizeAt;
                genFn = _generator;
                onReady = _onReady;
                if (genFn != null && _wantFirst >= 0 && _wantLast >= _wantFirst)
                {
                    for (int i = _wantFirst; i <= _wantLast && i < _pageCount; i++)
                    {
                        if (!_map.ContainsKey(i) && !_failed.Contains(i))
                        {
                            page = i;
                            break;
                        }
                    }
                }
            }

            if (page < 0)
            {
                try { _signal.WaitOne(500); }
                catch (ObjectDisposedException) { return; }
                continue;
            }

            var (pw, ph) = sizeAt != null ? sizeAt(page) : (0, 0);
            var (tw, th) = DocOverviewLayout.ThumbPixelSize(pw, ph);
            byte[] buf = null;
            try { buf = genFn(page, tw, th); }
            catch (Exception ex) { Console.WriteLine($"[文档概览] 第 {page + 1} 页缩略图失败：{ex.Message}"); }

            if (_disposed || gen != _generation) continue;

            bool committed = false;
            var img = buf != null ? ImageData.Adopt(tw, th, buf, hasAlpha: false) : null;
            lock (_lock)
            {
                if (_disposed || gen != _generation)
                {
                    if (img != null) _pendingRelease.Add(img);
                }
                else if (img == null)
                {
                    _failed.Add(page);
                }
                else
                {
                    if (_map.TryGetValue(page, out var old))
                    {
                        if (old.Value.Image != null) _pendingRelease.Add(old.Value.Image);
                        _lru.Remove(old);
                        _map.Remove(page);
                    }
                    var node = new LinkedListNode<(int, ImageData)>((page, img));
                    _lru.AddFirst(node);
                    _map[page] = node;
                    if (_lru.Count > _capacity && _lru.Last != null)
                    {
                        var tail = _lru.Last;
                        _lru.RemoveLast();
                        _map.Remove(tail.Value.Page);
                        if (tail.Value.Image != null) _pendingRelease.Add(tail.Value.Image);
                    }
                    committed = true;
                }
            }
            if (committed) onReady?.Invoke();
        }
    }

    private void SignalWorkerSafe()
    {
        try { _signal.Set(); }
        catch (ObjectDisposedException) { /* 已销毁时忽略 */ }
    }

    private List<ImageData> DrainAllLocked()
    {
        int total = _lru.Count + _pendingRelease.Count;
        if (total == 0) return null;
        var list = new List<ImageData>(total);
        foreach (var item in _lru) list.Add(item.Image);
        _lru.Clear();
        _map.Clear();
        list.AddRange(_pendingRelease);
        _pendingRelease.Clear();
        return list;
    }

    private static void ReleaseImages(List<ImageData> list)
    {
        if (list == null) return;
        foreach (var img in list) img?.Release();
    }

    /// <summary>停掉后台线程并释放全部缩略图位图（必须在 PdfiumDoc.Dispose 之前调用）。</summary>
    public void Dispose()
    {
        _disposed = true;
        _generation++;
        SignalWorkerSafe();
        var w = _worker;
        _worker = null;
        bool exited = w == null || !w.IsAlive || w.Join(1500);
        List<ImageData> toRelease;
        lock (_lock)
        {
            toRelease = DrainAllLocked();
            _failed.Clear();
            _pageCount = 0;
            _sizeAt = null;
            _generator = null;
            _onReady = null;
        }
        ReleaseImages(toRelease);
        if (exited) _signal.Dispose();
    }
}
