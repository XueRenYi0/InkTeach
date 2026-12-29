// [职责] L1 纯逻辑测试：课堂工具（计时卡 / 点名卡 / 自动穿透），不建窗口，用假的 IClassroomHost。
// [测试] --unittest Classroom

using InkEngine;

namespace InkTeach;

/// <summary>计时、点名搬出引擎之后，靠假的宿主就能把时间往前拨，不用真等、也不用开窗口。</summary>
internal static class UnitTestsClassroom
{
    [UnitTest]
    internal static void Classroom_Timer_FinishesWhileOnAnotherTab()
    {
        var host = new FakeClassroomHost();
        host.Prefs["timerSound"] = "0";                       // 自检别响铃
        var room = new ClassroomTools(host);
        room.Timer.LoadPrefs();

        room.Timer.OpenFromUi();
        room.Timer.StartFromUi(TimerMode.Countdown, 3f);
        room.Timer.StartFromUi(TimerMode.Stopwatch, 0f);      // 切走，倒计时在后台继续跑
        host.NowMs += 3500;
        room.Timer.Step();
        Check.True(room.Timer.Kind == TimerMode.Stopwatch && room.Timer.ValueMs == 3500f, "秒表应当走了 3.5 秒");
        Check.True(room.Timer.WantsFrame, "还有计时在跑，应当继续要帧");

        room.Timer.PauseFromUi();
        host.NowMs += 10_000;
        room.Timer.Step();
        Check.True(room.Timer.ValueMs == 3500f, "暂停后不该再走");

        room.Timer.StopFromUi();
        room.Timer.OpenFromUi();
        Check.True(!room.Timer.Active && !room.Timer.WantsFrame, "重新打开应当是待机");
    }

    [UnitTest]
    internal static void Classroom_Timer_DragOnlyWhileCaptured()
    {
        var host = new FakeClassroomHost();
        var room = new ClassroomTools(host);
        room.Timer.OpenFromUi();
        var box = room.Timer.CardRect();
        float x = box.MinX + 3f, y = box.MinY + 3f;           // 卡片边角的空白处

        Check.True(room.Timer.PointerDown(x, y), "按在卡片上应当归卡片");
        room.Timer.PointerMove(x + 60f, y + 40f);
        Check.True(room.Timer.CardRect().Equals(box), "没立起捕获时移动，不许拖走卡片");

        room.Timer.Capturing = true;
        room.Timer.PointerMove(x + 60f, y + 40f);
        Check.True(MathF.Abs(room.Timer.CardRect().MinX - box.MinX - 60f) < 1f, "拖动后卡片没跟上");
        room.Timer.CancelPress();
        room.Timer.PointerMove(x + 200f, y);
        Check.True(MathF.Abs(room.Timer.CardRect().MinX - box.MinX - 60f) < 1f, "捕获被拿走后还在拖");
    }

    [UnitTest]
    internal static void Classroom_Roll_NoRepeatUntilPoolIsEmpty()
    {
        string old = RollCard.NamesPathOverride;
        RollCard.NamesPathOverride = Path.Combine(SelfTestTemp.Root, "inkteach-unittest", "no-such-names.txt");
        try
        {
            var host = new FakeClassroomHost();
            var room = new ClassroomTools(host);
            room.Roll.SetSeedForTest(7);
            room.Roll.OpenFromUi();
            room.Roll.SetMaxForTest(5);                       // 没有名单：按学号 1..5 抽
            var seen = new HashSet<string>();
            for (int i = 0; i < 5; i++)
            {
                room.Roll.StartFromUi();
                host.NowMs += 1000;
                room.Roll.Step();
                Check.True(room.Roll.ResultNow.Length == 1, "滚完应当出一个结果");
                seen.Add(room.Roll.ResultNow[0]);
            }
            Check.True(seen.Count == 5, "一轮没抽完就出现了重复");

            room.Roll.OpenOneFromUi();                        // 「随机一人」：出结果 1.5 秒后自己关
            host.NowMs += 1000; room.Roll.Step();
            Check.True(room.Roll.CardOpen, "刚出结果就关了");
            host.NowMs += 1600; room.Roll.Step();
            Check.True(!room.Roll.CardOpen, "「随机一人」没有自动关");
        }
        finally { RollCard.NamesPathOverride = old; }
    }

    [UnitTest]
    internal static void Classroom_PassThrough_RestoredByLastCard()
    {
        string old = RollCard.NamesPathOverride;
        RollCard.NamesPathOverride = Path.Combine(SelfTestTemp.Root, "inkteach-unittest", "no-such-names.txt");
        try
        {
            var host = new FakeClassroomHost();
            var room = new ClassroomTools(host);
            room.Timer.OpenFromUi();
            room.Roll.OpenFromUi();
            Check.True(host.PassThrough, "桌面上开课堂卡片应当自动穿透");
            room.Timer.StopFromUi();
            Check.True(host.PassThrough, "点名卡还开着，不该提前关穿透");
            room.Roll.CloseFromUi();
            Check.True(!host.PassThrough, "最后一张卡片关掉后应当恢复原状态");

            host.InDocument = true;
            room.Timer.OpenFromUi();
            Check.True(!host.PassThrough, "开着文档时不许强制穿透，否则文档页会消失");
        }
        finally { RollCard.NamesPathOverride = old; }
    }

    private sealed class FakeClassroomHost : IClassroomHost
    {
        public readonly Dictionary<string, string> Prefs = new();
        public double NowMs { get; set; } = 1000;
        public float UiUnit => 1f;
        public float DpiScale => 1f;
        public RectF ScreenRect => new() { MinX = 0, MinY = 0, MaxX = 1920, MaxY = 1080 };
        public bool PassThrough { get; private set; }
        public bool InDocument { get; set; }
        public void SetPassThroughFromUi(bool on, bool force) => PassThrough = on;
        public string GetUiPref(string key) => Prefs.GetValueOrDefault(key);
        public void SetUiPref(string key, string value) { if (value == null) Prefs.Remove(key); else Prefs[key] = value; }
        public void NotifyUiStateChanged() { }
        public void RequestFrame() { }
        public bool EnsureCardInputWindow(CardInputWindow input) => false;
    }
}
