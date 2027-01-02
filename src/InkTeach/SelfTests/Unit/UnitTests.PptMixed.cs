using InkEngine;

namespace InkTeach;

/// <summary>
/// WPS 与 PowerPoint 混用（2026-12-31 群反馈：页码停在上一份课件、批注残留、翻页条消失，
/// 只有把后台那个软件退掉才好）。
/// </summary>
internal static class UnitTestsPptMixed
{
    private static readonly IntPtr WpsWin = new(0x100), PptWin = new(0x200);

    private static PptSnapshot Read(string key, int slide, int total) => new()
    {
        Connected = true, Showing = true, ShowStateKnown = true, Slide = slide, Total = total, Key = key,
    };

    [UnitTest]
    internal static void PptBlindDeck_OtherHostUnreadable_NeverKeepsOldDeck()
    {
        var b = new PptBlindDeck();
        var s = b.Resolve(Read("作业", 99, 99), WpsWin, PptShowHost.Wps, "作业", 0);
        Check.True(!s.PageUnknown && s.Slide == 99, "读得到就原样交出去");

        // 屏幕换成 PowerPoint，而它读不到：立刻换成页码未知的新课件，不等、不沿用
        s = b.Resolve(default, PptWin, PptShowHost.Office, "数学", 100);
        Check.True(s.Usable && s.PageUnknown && s.Total == 0, "条要留着，但页码标未知");
        Check.True(PptBlindDeck.IsBlindKey(s.Key) && s.Key != "作业", "不能还是上一份课件");
        int first = s.Slide;
        Check.True(InkDocument.IsPptPageKey(-first), "页键要落在合法范围里，批注才放得下");
        b.Moved(+1);
        Check.Equal(first + 1, b.Resolve(default, PptWin, PptShowHost.Office, "数学", 200).Slide);
        b.Moved(-1);
        Check.Equal(first, b.Resolve(default, PptWin, PptShowHost.Office, "数学", 300).Slide);
        Check.True(b.Resolve(default, PptWin, PptShowHost.Office, "数学", 100 + PptBlindDeck.TellAfterMs).UnknownForLong,
            "一直读不到要提示一次");

        // 读到了：真实快照带上临时键，引擎据此把字带过去
        string blind = s.Key;
        s = b.Resolve(Read("数学", 1, 20), PptWin, PptShowHost.Office, "数学", 9000);
        Check.True(!s.PageUnknown && s.Key == "数学" && s.BlindKey == blind);

        // 切回 WPS：和刚才那份临时课件无关，不许把字带过去
        s = b.Resolve(Read("新课", 3, 30), WpsWin, PptShowHost.Wps, "新课", 9100);
        Check.True(string.IsNullOrEmpty(s.BlindKey), "换了一家放映，不带字");
    }

    [UnitTest]
    internal static void PptBlindDeck_SameShowGlitch_WaitsForRecovery()
    {
        var b = new PptBlindDeck();
        // 刚按 F5 读空是正常的：先等，等够了才认
        Check.True(!b.Resolve(default, WpsWin, PptShowHost.Wps, "课", 0).Usable);
        Check.True(!b.Resolve(default, WpsWin, PptShowHost.Wps, "课", PptBlindDeck.FirstWaitMs - 1).Usable);
        Check.True(b.Resolve(default, WpsWin, PptShowHost.Wps, "课", PptBlindDeck.FirstWaitMs).PageUnknown,
            "一直读不到也要给翻页条，不能当成桌面批注");

        // 同一场放映中途读数断了：仍交给引擎等自愈，页码和批注不动
        b.Resolve(Read("课", 7, 30), WpsWin, PptShowHost.Wps, "课", 5000);
        Check.True(!b.Resolve(default, WpsWin, PptShowHost.Wps, "课", 60000).Usable);

        // 明确读到"没在放映"：听它的
        b.Resolve(default, PptWin, PptShowHost.Office, "数学", 60100);
        Check.True(b.Active);
        var off = new PptSnapshot { Connected = true, ShowStateKnown = true, Key = "数学" };
        Check.True(!b.Resolve(off, PptWin, PptShowHost.Office, "数学", 60200).Showing && !b.Active);

        // 放映窗没了：清干净
        b.Resolve(default, PptWin, PptShowHost.Office, "数学", 60300);
        Check.True(!b.Resolve(default, IntPtr.Zero, PptShowHost.None, "", 60400).Usable && !b.Active);
    }

    [UnitTest]
    internal static void PptMode_PageUnknown_SwapsInkAndCarriesIt()
    {
        var e = new InkEngine.InkEngine();
        // 新语义（2026-12-31）：自动恢复默认关；本测试专门验"换稿/盲页时墨迹跟着走、切回旧稿读得回"，
        // 因此显式打开自动恢复（否则旧页被刻意不自动加载）。
        e.SetUiPref("restoreInk", "1");
        var src = new PptFakeSource { Showing = true, Slide = 99, Total = 99, SlideId = 0, Key = "混用-作业" };
        e.AttachPptSource(src, watch: false);
        PptLaunch.NoShowWindowForTest = true;
        string root0 = PptStore.RootOverride;
        string root = Directory.CreateTempSubdirectory("inkteach-mixed").FullName;
        PptStore.RootOverride = root;
        try
        {
            e.StepPpt();
            e.Doc.Strokes.Add(Line());
            Check.Equal("99", e.BarPageText.Now);

            // 换到读不到页码的另一家
            src.PageUnknown = true; src.Total = 0; src.Slide = PptBlindDeck.FirstPage; src.Key = "?Office_1";
            e.StepPpt();
            Check.True(e.PptMode && e.PageBarVisible, "翻页条要留着");
            Check.Equal(0, e.Doc.Strokes.Count, "上一份课件的批注要收走");
            Check.Equal("–", e.BarPageText.Now);
            e.Doc.Strokes.Add(Line());
            Check.Equal(1, Directory.GetDirectories(root).Length, "临时课件不许落盘");

            // 读到真实页码：刚写的字跟过去
            src.PageUnknown = false; src.Total = 20; src.Slide = 1; src.Key = "混用-数学"; src.BlindKey = "?Office_1";
            e.StepPpt();
            Check.Equal(1, e.Doc.Strokes.Count, "读到页码后刚写的字要还在");
            Check.Equal("1", e.BarPageText.Now);

            // 切回作业：那一页的批注回来
            src.Key = "混用-作业"; src.Slide = 99; src.Total = 99; src.BlindKey = "";
            e.StepPpt();
            Check.Equal(1, e.Doc.Strokes.Count, "原课件的批注要读得回来");
        }
        finally
        {
            PptStore.RootOverride = root0;
            PptLaunch.NoShowWindowForTest = false;
            Directory.Delete(root, recursive: true);
        }

        static Stroke Line()
        {
            var s = new Stroke();
            s.Points.Add(new InkPoint { X = 10f, Y = 10f, P = 0.5f });
            s.Points.Add(new InkPoint { X = 90f, Y = 40f, P = 0.5f });
            return s;
        }
    }

    [UnitTest]
    internal static void PptHost_InstallDir_TellsWpsFromOffice()
    {
        string dir = Directory.CreateTempSubdirectory("inkteach-host").FullName;
        try
        {
            Check.Equal(PptShowHost.None, PptHostProbe.HostOfInstallDir(dir));
            Check.Equal(PptShowHost.None, PptHostProbe.HostOfInstallDir(""));
            File.WriteAllText(Path.Combine(dir, "wpp.exe"), "");
            Check.Equal(PptShowHost.Wps, PptHostProbe.HostOfInstallDir(dir));
            File.WriteAllText(Path.Combine(dir, "POWERPNT.EXE"), "");
            Check.Equal(PptShowHost.None, PptHostProbe.HostOfInstallDir(dir), "两家都在：不下结论");
            File.Delete(Path.Combine(dir, "wpp.exe"));
            Check.Equal(PptShowHost.Office, PptHostProbe.HostOfInstallDir(dir));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
