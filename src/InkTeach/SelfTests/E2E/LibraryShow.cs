using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// `--libraryshow [路径]`：离屏出收藏弹窗的横排 / 竖排 / ⋯ 菜单 / 分类抽屉四张图。
    /// 不依赖合成鼠标，锁屏/远程桌面下也能看布局。
    /// </summary>
    private void LibraryShow(string path)
    {
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-library-show");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        ShapeLibrary.DirOverride = dir;

        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(300);
        if (CurrentUi is InkUi.FullUi ui) ui.SetExpandForTest(1f);
        SettleFrames(300);

        // `--libraryshow <图> --shapes`：只出图形页（42 张档位卡），
        // 用来肉眼核对卡片小样大小 / 留白；不建收藏条目，也不出后续四张图。
        if (Environment.GetCommandLineArgs().Contains("--shapes"))
        {
            OpenLibraryPanel(LibraryTab.Shapes);
            SettleFrames(400);
            var panelShape = LibraryPanelRectNow();
            if (OffscreenFloatingShot(path, panelShape.Inflate(16f)))
                Console.WriteLine($"  已出图：{path}");
            else Console.WriteLine("  出图失败：" + path);
            return;
        }

        for (int i = 0; i < 9; i++)
        {
            var st = new Stroke
            {
                Tool = i % 3 == 0 ? Tool.Rectangle : Tool.Pen,
                Kind = i % 3 == 0 ? StrokeKind.Rectangle : StrokeKind.Freehand,
                Color = new Color4(0.15f + i * 0.08f, 0.35f, 0.8f, 1f),
                Width = 5f,
            };
            if (st.Kind == StrokeKind.Rectangle)
            {
                st.AddPoint(100f + i * 30f, 100f, 1f, 0);
                st.AddPoint(240f + i * 30f, 220f, 1f, 8);
            }
            else
            {
                st.AddPoint(100f + i * 30f, 100f, 1f, 0);
                st.AddPoint(180f + i * 30f, 190f, 1f, 4);
                st.AddPoint(260f + i * 30f, 130f, 1f, 8);
            }
            ShapeLibrary.SaveEx(new[] { st });
        }

        CreateLibraryCategory();
        string catA = LibraryCategoryId;
        CreateLibraryCategory();
        string catB = LibraryCategoryId;
        var list = ShapeLibrary.List();
        for (int i = 0; i < list.Count; i++)
            ShapeLibrary.Move(list[i], i % 3 == 0 ? catA : i % 3 == 1 ? catB : ShapeLibrary.Uncategorized);
        ReloadLibrary();
        SetLibraryCategory(LibraryCategoryIds.All);
        OpenLibraryPanel();
        SettleFrames(500);

        var panel = LibraryPanelRectNow();
        if (OffscreenFloatingShot(path, panel.Inflate(16f)))
            Console.WriteLine($"  已出图：{path}");
        else Console.WriteLine("  出图失败：" + path);

        ToggleLibraryOrientation();
        SettleFrames(400);
        var panelV = LibraryPanelRectNow();
        string vpath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-v" + Path.GetExtension(path));
        if (OffscreenFloatingShot(vpath, panelV.Inflate(16f)))
            Console.WriteLine($"  已出图：{vpath}");
        else Console.WriteLine("  出图失败：" + vpath);

        // 窄面板二级分类下拉（收藏/图形共用）：先缩到 compact，再出图核对。
        SetLibraryPanelWidthForTest(240f);
        SettleFrames(300);
        panelV = LibraryPanelRectNow();
        LibraryCategoryMenuOpen = true;
        LibraryCategoryMenuHover = 1;
        SettleFrames(250);
        string cpath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-cat-menu" + Path.GetExtension(path));
        if (OffscreenFloatingShot(cpath, panelV.Inflate(16f)))
            Console.WriteLine($"  已出图：{cpath}");
        else Console.WriteLine("  出图失败：" + cpath);
        LibraryCategoryMenuOpen = false;
        LibraryCategoryMenuHover = -1;
        ResetLibraryPanelForTest();
        SettleFrames(300);

        LibraryMenu = 4;
        SettleFrames(250);
        string mpath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-menu" + Path.GetExtension(path));
        var panelM = LibraryPanelRectNow();
        if (OffscreenFloatingShot(mpath, panelM.Inflate(16f)))
            Console.WriteLine($"  已出图：{mpath}");
        else Console.WriteLine("  出图失败：" + mpath);

        // 整理：勾选框 / 排序把手 / 操作条。
        LibraryMenu = 0;
        LibrarySelectMode = true;
        LibrarySelected.Clear();
        foreach (var e in LibraryEntries.Take(2)) LibrarySelected.Add(e);
        SettleFrames(300);
        string gpath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-manage" + Path.GetExtension(path));
        var panelG = LibraryPanelRectNow();
        if (OffscreenFloatingShot(gpath, panelG.Inflate(16f)))
            Console.WriteLine($"  已出图：{gpath}");
        else Console.WriteLine("  出图失败：" + gpath);
        LibrarySelectMode = false;
        LibrarySelected.Clear();

        // 分类管理：铅笔 / 垃圾桶 / 删除确认两行文案（覆盖在卡片上，不占布局）。
        LibraryMenu = 0;
        LibraryCategoriesOpen = true;
        LibraryDrawerManage = true;
        LibraryCategoryScroll = 0;
        SetLibraryCategory(LibraryCategoryIds.All);
        LibraryConfirm = "delcat:" + catA;
        SettleFrames(300);
        string dpath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-drawer" + Path.GetExtension(path));
        var panelD = LibraryPanelRectNow();
        if (OffscreenFloatingShot(dpath, panelD.Inflate(16f)))
            Console.WriteLine($"  已出图：{dpath}");
        else Console.WriteLine("  出图失败：" + dpath);

        // 统一面板 2A：图形页（42 张卡，先只显示）。出图用横排，9 列 5 行。
        LibraryMenu = 0;
        LibrarySelectMode = false;
        LibrarySelected.Clear();
        LibraryCategoriesOpen = false;
        LibraryDrawerManage = false;
        if (LibraryMode == LibraryPanelMode.Vertical) ToggleLibraryOrientation();
        OpenLibraryPanel(LibraryTab.Shapes);
        SetToolFromUi(Tool.Line);       // 让第一张卡显示“当前工具”蓝框
        SettleFrames(450);
        string spath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-shapes" + Path.GetExtension(path));
        var panelS = LibraryPanelRectNow();
        if (OffscreenFloatingShot(spath, panelS.Inflate(16f)))
            Console.WriteLine($"  已出图：{spath}");
        else Console.WriteLine("  出图失败：" + spath);

        // 图钉亮 + ∞连续：一眼核对两个开关的“开”态。
        LibraryPinnedShapes = true;
        ShapeRepeatContinuous = true;
        SettleFrames(350);
        string sppath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-shapes-pinned" + Path.GetExtension(path));
        if (OffscreenFloatingShot(sppath, panelS.Inflate(16f)))
            Console.WriteLine($"  已出图：{sppath}");
        else Console.WriteLine("  出图失败：" + sppath);
        LibraryPinnedShapes = false;
        ShapeRepeatContinuous = false;
        SettleFrames(250);

        // 名称不常驻：悬停时在卡片上方浮一条。
        ShapeHoverIndex = 4;
        SettleFrames(350);
        string snpath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-shapes-name" + Path.GetExtension(path));
        if (OffscreenFloatingShot(snpath, panelS.Inflate(16f)))
            Console.WriteLine($"  已出图：{snpath}");
        else Console.WriteLine("  出图失败：" + snpath);
        ShapeHoverIndex = -1;

        // 图形页竖排：4 列 × 5 行，余下的滚轮滚动。
        ToggleLibraryOrientation();
        SettleFrames(450);
        string svpath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-shapes-v" + Path.GetExtension(path));
        var panelSV = LibraryPanelRectNow();
        if (OffscreenFloatingShot(svpath, panelSV.Inflate(16f)))
            Console.WriteLine($"  已出图：{svpath}");
        else Console.WriteLine("  出图失败：" + svpath);

        var psv = LibraryPanelRectNow();
        SetLibraryPanelWidthForTest(240f);
        SettleFrames(300);
        panelSV = LibraryPanelRectNow();
        LibraryCategoryMenuOpen = true;
        LibraryCategoryMenuHover = 2;
        SettleFrames(250);
        string scpath = Path.Combine(Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-shapes-cat-menu" + Path.GetExtension(path));
        if (OffscreenFloatingShot(scpath, panelSV.Inflate(16f)))
            Console.WriteLine($"  已出图：{scpath}");
        else Console.WriteLine("  出图失败：" + scpath);
        LibraryCategoryMenuOpen = false;
        LibraryCategoryMenuHover = -1;

        CloseLibraryPanel();
        ShapeLibrary.DirOverride = null;
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }
        _quit = true;
    }
}
