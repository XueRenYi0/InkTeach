// [职责] 屏幕上在放映、但读不到页码时的"临时课件"：保住翻页条，绝不沿用上一份课件的页码和批注。
// [测试] --unittest（PptBlindDeck_*）
// =====================================================================================
//  WPS 与 PowerPoint 混用时，从一家切到另一家，新的那家偶尔要等一会儿才读得到，
//  个别机器上一直读不到。以前这时有两种结果，都不对：
//    · 继续显示上一份课件的页码，批注也留在新画面上；
//    · 当成"没在放映"，翻页条整个消失。
//
//  这里改成：认得出放映窗属于另一家，就先当成一份**页码未知的新课件**——
//  旧批注按原课件存好收走、翻页条留着、页码显示"–"。用我们的按钮 / 快捷键翻页时
//  跟着换一张空白纸。读到真实页码后自动转正，这期间写的字带过去。
//
//  同一家只是读数断了一下（WPS 前台被抢那个老毛病）不走这里，仍由引擎等它自愈。
// =====================================================================================

namespace InkEngine;

internal sealed class PptBlindDeck
{
    /// <summary>键的前缀。'?' 不能出现在文件名里，所以不会和真实课件的目录撞上，也绝不落盘。</summary>
    private const char KeyMark = '?';

    /// <summary>从中间起数：往回翻也有余地（负页码键的合法范围是 -1..-9999）。</summary>
    internal const int FirstPage = 5000;

    /// <summary>从来没读到过这一家时，先等这么久再认（刚按 F5 那一瞬间读空是正常的）。</summary>
    internal const int FirstWaitMs = 2500;

    /// <summary>读不到超过这么久，才值得告诉老师一声。</summary>
    internal const int TellAfterMs = 4000;

    private PptShowHost _readHost;      // 上一次真读到页码的是哪家、哪个放映窗
    private IntPtr _readWindow;
    private bool _active;
    private PptShowHost _host;
    private string _key = "";
    private int _page = FirstPage;
    private long _unreadSinceMs = -1;

    internal bool Active => _active;

    internal static bool IsBlindKey(string key) => !string.IsNullOrEmpty(key) && key[0] == KeyMark;

    /// <summary>
    /// 每次轮询过一遍。<paramref name="read"/> 是从 PowerPoint / WPS 读到的结果，
    /// 后面几项是屏幕上那个放映窗；返回交给引擎的快照。
    /// </summary>
    internal PptSnapshot Resolve(in PptSnapshot read, IntPtr showWindow, PptShowHost showHost,
        string title, long nowMs)
    {
        if (showWindow == IntPtr.Zero || showHost == PptShowHost.None)
        {
            // 放映窗都没了：下一次放映从头认起。
            _active = false;
            _key = "";
            _readHost = PptShowHost.None;
            _readWindow = IntPtr.Zero;
            _unreadSinceMs = -1;
            return read;
        }

        if (read.Showing && read.Total > 0)
        {
            string before = _key;
            if (showHost != _host) { before = ""; _key = ""; }   // 换了一家：和刚才那份临时课件无关
            _active = false;
            _readHost = showHost;
            _readWindow = showWindow;
            _unreadSinceMs = -1;
            return before.Length == 0 ? read : read.WithBlindKey(before);
        }

        // 明确读到"这一家没在放映"：听它的，不硬说在放。
        if (read.ShowStateKnown && !read.Showing)
        {
            _active = false;
            _unreadSinceMs = -1;
            return read;
        }

        if (_unreadSinceMs < 0) _unreadSinceMs = nowMs;
        long waited = nowMs - _unreadSinceMs;
        if (!_active || showHost != _host)
        {
            bool sameShow = showHost == _readHost && showWindow == _readWindow;
            if (sameShow) return read;                                  // 同一场放映断了一下：等它自愈
            bool switched = _readHost != PptShowHost.None && showHost != _readHost;
            if (!switched && !_active && waited < FirstWaitMs) return read;
        }

        string key = KeyOf(showHost, title);
        if (key != _key) { _key = key; _page = FirstPage; }
        if (showHost != _host) { _host = showHost; _unreadSinceMs = nowMs; waited = 0; }
        _active = true;
        return new PptSnapshot
        {
            Connected = true, Showing = true, ShowStateKnown = true, PageUnknown = true,
            UnknownForLong = waited >= TellAfterMs, Slide = _page, Key = _key, FullName = "",
        };
    }

    /// <summary>我们发出去一次翻页：临时课件跟着换一张纸。</summary>
    internal void Moved(int step)
    {
        if (_active) _page = Math.Clamp(_page + step, 1, 9999);
    }

    private static string KeyOf(PptShowHost host, string title)
    {
        uint h = 2166136261u;
        foreach (char c in title ?? "") { h ^= c; h *= 16777619u; }
        return $"{KeyMark}{host}_{h:x8}";
    }
}
