// [职责] 属性卡片独立状态：每张卡自己的开/锁/绝对位置/Z；位置只记本次进程。
// [测试] --cardstacktest（独立锁定 / 独立位置 / 穿透恢复 / 重启复位）

using System.Collections.Generic;
using System.Numerics;

namespace InkUi;

/// <summary>一张属性卡片的状态。Cell 就是工具格编号（3=笔 … 9=截屏）。</summary>
internal sealed class BandCardState
{
    public int Cell;
    public bool Open;
    public bool Pinned;

    /// <summary>拖动过才为真；位置是**绝对屏幕坐标**（逻辑像素，卡片左上角）。</summary>
    public bool HasCustomPos;
    public Vector2 Pos;

    /// <summary>叠放顺序：点谁谁最大，画的时候从小到大。</summary>
    public long Z;
}

/// <summary>
/// 本次运行内的卡片位置记忆。**刻意不写 settings.json**：
/// 用户 2026-12-11 定"本次软件内记，重启复位"。
/// 用进程级静态表，UI 万一被重建（且进程还在）也还能记住。
/// </summary>
internal static class BandCardSession
{
    private static readonly Dictionary<int, Vector2> _pos = new();

    public static bool TryGetPos(int cell, out Vector2 pos) => _pos.TryGetValue(cell, out pos);

    public static void SetPos(int cell, Vector2 pos) => _pos[cell] = pos;

    public static void Clear() => _pos.Clear();
}
