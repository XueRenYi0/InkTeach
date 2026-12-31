// [职责] 认出“抬手消息丢了”的指针（幽灵手指）：记每根指针最近一次消息的时刻，静默久了再问系统。
// [测试] --unittest PointerLiveness

namespace InkEngine;

/// <summary>
/// 指针还活着吗。触点表、浮层捕获、界面捕获都按指针 id 记账，**抬手消息一丢，账就永远挂着**：
/// 之后每次按下都被当成“第二根手指”忽略掉，写不了字也点不动按钮。一体机没有鼠标键盘，老师只能注销。
///
/// 抬手会丢的情形我们拦不住（红外屏瞬时丢点、小窗在手指底下被藏掉、系统手势中途抢走触点），
/// 只能在下一次按下时发现。
/// </summary>
internal sealed class PointerLiveness
{
    /// <summary>静默多久才去怀疑（毫秒）。按着不动的手指，触摸屏照样持续报点，正常不会静默这么久。</summary>
    public const double SilentMs = 1500;

    /// <summary>问系统“这根指针还按着吗”。null = 不查（自检喂的假触点系统不认识）。</summary>
    public Func<uint, bool> StillDown;

    private readonly Dictionary<uint, double> _seen = new();

    /// <summary>收到一条它的消息。抬起（不再接触）就不用记了。</summary>
    public void Note(uint id, bool inContact, double nowMs)
    {
        if (inContact) _seen[id] = nowMs;
        else _seen.Remove(id);
    }

    /// <summary>
    /// 账上还挂着、其实已经抬起了吗。两种情形：抬手消息来过，但处理时漏了销账；
    /// 或者静默超过 <see cref="SilentMs"/>，而且系统也说它不在了。
    /// 后一种**两条都要成立**：查询失败不等于抬起（系统可能只是没留着这根指针的消息）。
    /// </summary>
    public bool Lost(uint id, double nowMs)
    {
        if (StillDown == null) return false;
        if (!_seen.TryGetValue(id, out double at)) return true;
        return nowMs - at >= SilentMs && !StillDown(id);
    }
}
