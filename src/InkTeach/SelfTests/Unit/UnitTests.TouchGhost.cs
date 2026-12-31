using InkEngine;

namespace InkTeach;

/// <summary>
/// 幽灵手指（2026-12-31 一体机反馈：一手点翻页键、一手碰画布，之后整块屏点不动，只能注销）。
/// 根因是抬手被别的浮层吃掉或消息丢失，触点表里永远多一根手指。
/// </summary>
internal static class UnitTestsTouchGhost
{
    [UnitTest]
    internal static void PointerLiveness_OnlyLostWhenSilentAndSystemAgrees()
    {
        var life = new PointerLiveness();
        life.Note(7, inContact: true, nowMs: 1000);
        Check.True(!life.Lost(7, 99999), "没有接系统查询（自检）时一律不判丢");

        bool down = true;
        life.StillDown = _ => down;
        Check.True(!life.Lost(7, 1000 + PointerLiveness.SilentMs + 1), "静默很久但系统说还按着：不算丢");
        down = false;
        Check.True(!life.Lost(7, 1000 + PointerLiveness.SilentMs - 1), "查询失败但刚刚还有消息：不算丢");
        Check.True(life.Lost(7, 1000 + PointerLiveness.SilentMs), "静默够久 + 系统说不在了：丢了");

        life.Note(7, inContact: true, nowMs: 5000);
        Check.True(!life.Lost(7, 5100), "又来消息：重新计时");
        life.Note(7, inContact: false, nowMs: 5200);
        Check.True(life.Lost(7, 5200), "抬手消息来过、账还挂着：立即算丢");
    }

    [UnitTest]
    internal static void TouchGestures_TryFindLost_SkipsNewestAndLiveFingers()
    {
        var t = new TouchGestures();
        var still = new HashSet<uint> { 2 };
        t.Life.StillDown = still.Contains;
        foreach (uint id in new uint[] { 1, 2 })
        {
            t.Life.Note(id, true, 0);
            t.Down(id, 100 * id, 100, 0f, 0, 1f);
        }
        Check.True(t.AnyOther(1) && t.AnyOther(9), "还有别的触点");
        double late = PointerLiveness.SilentMs + 1;
        Check.True(t.TryFindLost(late, 0, out uint lost) && lost == 1, "丢的是 1 号，2 号还按着");
        Check.True(!t.TryFindLost(late, 1, out _), "正在按下的这根不查");
        t.Up(1);
        Check.True(!t.TryFindLost(late, 0, out _), "销账之后没有了");
        Check.True(!t.AnyOther(2), "只剩自己");
    }

    [UnitTest]
    internal static void LayerPress_OnlyTheFingerThatPressedOwnsIt()
    {
        var bar = new PageEdgeBar();
        bar.Press(10, 10, default, default, 1f, id: 41);
        Check.True(bar.Owns(41), "按下的那根");
        Check.True(!bar.Owns(42), "别的手指先抬，不能替它收尾");
        bar.Release();
        Check.True(!bar.Owns(41), "松手后不再归谁");

        var dot = new AssistiveDotBar { Pressed = true, PressId = 41 };
        Check.True(dot.Owns(41) && !dot.Owns(42) && dot.Held, "小白点同一条规矩");
        dot.CancelGesture();
        Check.True(!dot.Held, "取消后放开");
    }
}
