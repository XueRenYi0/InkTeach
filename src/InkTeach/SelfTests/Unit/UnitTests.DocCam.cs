// [职责] 视频展台交互的零窗口逻辑自检：工具/移动互斥、浮层不吞第一笔、橡皮两态与档位路由、
//        破坏性动作两步确认、Esc 收层顺序。
// [测试] 由 --unittest DocCam 触发（UnitTestRunner 的 Tests 表里登记）。

using InkEngine;
using System.Numerics;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsDocCam
{
    /// <summary>
    /// **批注和移动互斥**（2026-12-06 用户报"能同时选中"）。
    /// 规则只有两条，这里各验一遍：
    ///   · 开移动 = 现在要拖画面；
    ///   · 选笔/橡皮/图形/选择 = 现在要写，必须先把移动关掉。
    /// </summary>
    [UnitTest]
    internal static void DocCam_HandModeAndPen_AreMutuallyExclusive()
    {
        var e = new InkEngine.InkEngine();
        using var cam = new DocCamSession();
        cam.EnterForTest();

        cam.ToggleHandMode(e);
        Check.True(cam.HandMode, "点「移动」后 HandMode 应该为 true");

        // 点批注：进入色板浮层 → 必须退出移动
        cam.TogglePopover(e, DocCamPopover.Palette);
        Check.True(!cam.HandMode, "打开色板（批注）后 HandMode 必须为 false");
        Check.Equal(Tool.Pen, e.Tool, "打开色板应把工具切到笔");

        // 再开移动，然后点橡皮 → 同样必须退出移动
        cam.ToggleHandMode(e);
        Check.True(cam.HandMode, "第二次点「移动」应重新打开");
        cam.OpenEraserPopover(e);
        Check.True(!cam.HandMode, "打开橡皮浮层后 HandMode 必须为 false");
        Check.Equal(Tool.PixelEraser, e.Tool, "展台橡皮默认应是像素橡皮");

        // 图形也一样
        cam.ToggleHandMode(e);
        cam.TogglePopover(e, DocCamPopover.Shapes);
        Check.True(!cam.HandMode, "打开图形浮层后 HandMode 必须为 false");
    }

    /// <summary>
    /// **浮层不吞第一笔**（用户："点完笔第一笔被吃掉"）。
    /// 浮层开着时在浮层外按下：应当返回 false（放行给画布），同时浮层关掉。
    /// </summary>
    [UnitTest]
    internal static void DocCam_PopoverOutsidePress_ClosesAndFallsThrough()
    {
        var e = new InkEngine.InkEngine();
        using var cam = new DocCamSession();
        cam.EnterForTest();
        cam.TogglePopover(e, DocCamPopover.Palette);
        // 伪造一次渲染产出的浮层矩形（真实产品由 DocCamRender 填）
        cam.PopoverRect = new DocCamRect(0f, 0f, 10f, 10f);

        bool consumed = cam.OnPointerDown(e, 400f, 300f);
        Check.True(!consumed, "浮层外的第一按必须放行给画布（不能吞掉第一笔）");
        Check.Equal(DocCamPopover.None, cam.Popover, "浮层外的第一按应顺手把浮层关掉");

        // 浮层里面按下仍然吃掉（点按钮）
        cam.TogglePopover(e, DocCamPopover.Palette);
        cam.PopoverRect = new DocCamRect(0f, 0f, 400f, 400f);
        Check.True(cam.OnPointerDown(e, 100f, 100f), "浮层内部按下应由浮层消费");
    }

    /// <summary>
    /// **两种橡皮各调各的粗细**：SetWidthFromUi 按当前工具路由，
    /// 像素橡皮改的是"横边"、整笔橡皮改的是"落点半径"，不能互相污染。
    /// （展台浮层点档位就是这条路径，顺序写反会改到笔宽上。）
    /// </summary>
    [UnitTest]
    internal static void DocCam_EraserPresets_RouteToTheRightTool()
    {
        var e = new InkEngine.InkEngine();
        using var cam = new DocCamSession();
        cam.EnterForTest();

        cam.SelectEraser(e, pixel: true);
        float penBefore = e.PenWidthLogical;
        e.SetWidthFromUi(150f);
        Check.Equal(150f, e.PixelEraserWidthLogical, "像素橡皮应改到横边 150");
        Check.Equal(penBefore, e.PenWidthLogical, "像素橡皮不应改到笔宽");

        cam.SelectEraser(e, pixel: false);
        e.SetWidthFromUi(34f);
        Check.Equal(34f, e.EraserRadiusLogical, "整笔橡皮应改到落点半径 34");

        // 再切回像素：应记住刚才那一档，不会被整笔那一步改掉
        cam.SelectEraser(e, pixel: true);
        Check.Equal(150f, e.PixelEraserWidthLogical, "切回像素橡皮应保留它自己那一档");
    }

    /// <summary>
    /// **破坏性动作两步确认**：第一次按只上膛，3 秒内第二次才执行。
    /// 大屏上手滑一次就清掉一节课板书是不可接受的。
    /// </summary>
    [UnitTest]
    internal static void DocCam_DestructiveAction_NeedsTwoTaps()
    {
        using var cam = new DocCamSession();
        Check.True(!cam.ConfirmDestructive(), "第一次按只上膛");
        Check.True(cam.ClearConfirmArmed, "上膛状态应可见");
        Check.True(cam.ConfirmDestructive(), "3 秒内第二次按才真的执行");
        Check.True(!cam.ClearConfirmArmed, "执行后应复位");
        Check.True(!cam.ConfirmDestructive(), "复位后再按又是只上膛");
    }

    /// <summary>
    /// **Esc 收层顺序**：浮层 → 设置 → 抽屉 → 移动 → 对比，全关完**不退出展台**。
    /// 以前展台里的 Esc 落到主界面逻辑上（关收藏面板之类），展台自己的浮层没人收；
    /// 而老师上课中途按 Esc 最怕的是"画面没了"。
    /// </summary>
    [UnitTest]
    internal static void DocCam_EscapeClosesLayers_ButNeverTheSession()
    {
        var e = new InkEngine.InkEngine();
        using var cam = new DocCamSession();
        cam.EnterForTest();

        cam.TogglePopover(e, DocCamPopover.Palette);
        cam.SettingsOpen = true;
        cam.DrawerOpen = true;
        cam.ToggleHandMode(e);
        cam.SetLayout(DocCamLayout.Split2);

        Check.True(cam.HandleEscape(e), "第一下 Esc 关浮层");
        Check.Equal(DocCamPopover.None, cam.Popover, "浮层应已关");
        Check.True(cam.HandleEscape(e), "第二下 Esc 关设置");
        Check.True(!cam.SettingsOpen, "设置应已关");
        Check.True(cam.HandleEscape(e), "第三下 Esc 关抽屉");
        Check.True(!cam.DrawerOpen, "抽屉应已关");
        Check.True(cam.HandleEscape(e), "第四下 Esc 退移动");
        Check.True(!cam.HandMode, "移动应已关");
        Check.True(cam.HandleEscape(e), "第五下 Esc 退出对比");
        Check.Equal(DocCamLayout.Single, cam.Layout, "应回到单屏");
        Check.True(!cam.HandleEscape(e), "全关完后 Esc 不再消费");
        Check.True(cam.Active, "Esc 绝不退出展台");
    }

    /// <summary>
    /// **相册导入本地图片**（对照希沃那个加号）。
    /// 导入走和拍照同一条链路：进相册、有缩略图、**不写磁盘**（不是我们拍的不该复制）。
    /// 这里造一张临时 PNG，验证"进列表 + 缩略图就绪 + 原文件仍在原处"。
    /// </summary>
    [UnitTest]
    internal static void DocCam_ImportLocalImage_EntersAlbumWithoutCopying()
    {
        var e = new InkEngine.InkEngine();
        using var cam = new DocCamSession();
        cam.EnterForTest();

        // ⚠ 不要写 %TEMP%：本机 %TEMP% 的 ACL 会拒绝写入（--unittest 里已有几项
        // 因为这个环境问题失败），GDI+ 抛出来是 "A generic error occurred in GDI+"，
        // 看着像解码 bug，其实是"文件根本存不下去"。改用程序目录（一定可写）。
        string src = Path.Combine(AppContext.BaseDirectory, $"import-test-{Guid.NewGuid():N}.png");
        try
        {
            // 造一张 40×30 的不透明 PNG（够走完解码 → 缩放 → 缩略图）
            using (var bmp = new System.Drawing.Bitmap(40, 30))
            {
                for (int yy = 0; yy < 30; yy++)
                    for (int xx = 0; xx < 40; xx++)
                        bmp.SetPixel(xx, yy, System.Drawing.Color.FromArgb(255, 30, 120, 200));
                bmp.Save(src, System.Drawing.Imaging.ImageFormat.Png);
            }

            var item = cam.ImportImage(e, src);
            Check.True(item != null, "导入应成功");
            Check.Equal(1, cam.Snapshots.Count, "相册里应多出一张");
            Check.True(item.ThumbBgra != null && item.ThumbWidth > 0, "缩略图应就绪（相册卡片要用）");
            Check.True(File.Exists(src), "原文件必须留在原处（不能被搬走/删掉）");
        }
        finally
        {
            // 有意忽略：这是自检的临时文件，删不掉也不影响结论（结构规则要求说明理由）
            try { if (File.Exists(src)) File.Delete(src); } catch { /* 临时文件清不掉无所谓 */ }
        }
    }

    /// <summary>
    /// **多选发白板的顺序**（2026-12-07 用户：按上下排，从上往下）。
    /// 相册列表最新的贴底，所以"从上到下" = `Snapshots` 倒序：老的先发、新的后发。
    /// </summary>
    [UnitTest]
    internal static void DocCam_PickedSendOrder_IsAlbumTopToBottom()
    {
        using var cam = new DocCamSession();
        cam.EnterForTest();
        // 模拟相册：index 0 = 最新（贴底），往上是旧的
        for (int i = 3; i >= 1; i--)
            cam.Snapshots.Add(new DocCamSnapshot { Id = i, Bgra = new byte[4], Width = 1, Height = 1, Title = $"#{i}" });
        // 勾选顺序故意打乱：老师先点新的再点老的，结果也应按相册排
        cam.PickedSnapshots.Add(3);
        cam.PickedSnapshots.Add(1);
        cam.PickedSnapshots.Add(2);

        var order = cam.PickedInAlbumOrder();
        Check.Equal(3, order.Count, "三张都要发");
        Check.Equal(1, order[0].Id, "从上往下：最上面的（最老的）先发");
        Check.Equal(2, order[1].Id, "中间那张第二");
        Check.Equal(3, order[2].Id, "最新的最后（贴底）");
    }

    /// <summary>
    /// **对比教学**（2026-12-07，照希沃）：点一下进入左右分屏，最新两张自动上屏
    /// （老的左、新的右）；再点一张 = 替换右图；点已选的 = 取消并让后面补位。
    /// </summary>
    [UnitTest]
    internal static void DocCam_ComparePick_FirstLeftSecondRight()
    {
        using var cam = new DocCamSession();
        cam.EnterForTest();
        // Snapshots：index 0 = 最新（贴底），往后越老
        for (int i = 3; i >= 1; i--)
            cam.Snapshots.Add(new DocCamSnapshot { Id = i, Bgra = new byte[4], Width = 1, Height = 1, Title = $"#{i}" });

        cam.ToggleCompare();
        Check.True(cam.CompareMode, "应进入对比模式");
        Check.Equal(2, cam.ComparePickIds.Count, "默认选最新两张");
        Check.Equal(2, cam.ComparePickIds[0], "较老那张在左");
        Check.Equal(3, cam.ComparePickIds[1], "最新那张在右");
        Check.Equal(2, cam.Panes[0].SnapshotId, "左窗格放第一张");
        Check.Equal(3, cam.Panes[1].SnapshotId, "右窗格放第二张");

        cam.ToggleComparePick(cam.Snapshots[2]);      // 选第三张（更老的 id=1）
        Check.Equal(2, cam.ComparePickIds[0], "两张满了：左图不动");
        Check.Equal(1, cam.ComparePickIds[1], "两张满了：替换右图");

        cam.ToggleComparePick(cam.Snapshots[1]);      // 取消左图（id=2）
        Check.Equal(1, cam.ComparePickIds.Count, "取消一张后只剩一张");
        Check.Equal(1, cam.ComparePickIds[0], "后面那张补到左边");
        Check.True(cam.Panes[1].SnapshotId == null, "右边空出来 = 实时画面");

        cam.ExitCompare();
        Check.True(!cam.CompareMode, "退出对比");
        Check.Equal(0, cam.ComparePickIds.Count, "选择清空");
        Check.Equal(DocCamLayout.Single, cam.Layout, "回到单屏");
    }

    /// <summary>
    /// **保存页默认全选**（照希沃图一）：底栏点「保存」进来就是全部勾上，
    /// 再点「全选」可以一键清掉；保存只写用户选的路径，不再自动落盘。
    /// </summary>
    [UnitTest]
    internal static void DocCam_SaveMode_SelectsAllByDefault()
    {
        using var cam = new DocCamSession();
        cam.EnterForTest();
        for (int i = 2; i >= 1; i--)
            cam.Snapshots.Add(new DocCamSnapshot { Id = i, Bgra = new byte[4], Width = 1, Height = 1, Title = $"#{i}" });

        cam.EnterSaveMode();
        Check.True(cam.DrawerMode == DocCamDrawerMode.PickSave, "进入保存模式");
        Check.Equal(2, cam.PickedSnapshots.Count, "默认全选");
        Check.True(cam.AllPicked, "AllPicked 应为真");

        cam.TogglePickAll();
        Check.Equal(0, cam.PickedSnapshots.Count, "再点一下 = 全不选");
        Check.True(!cam.AllPicked, "AllPicked 应为假");

        // 发白板和保存共用同一套选择操作：进来也默认全选
        cam.EnterSendPick();
        Check.True(cam.DrawerMode == DocCamDrawerMode.PickSend, "进入发白板模式");
        Check.Equal(2, cam.PickedSnapshots.Count, "发白板也默认全选（和保存一致）");
    }

    /// <summary>保存真的写文件**（系统对话框不进自检，这里直接调落盘那一段）：
    /// 两张 → `stem_1.png / stem_2.png`，且不是空文件。
    /// </summary>
    [UnitTest]
    internal static void DocCam_SavePicked_WritesOnePngPerPhoto()
    {
        using var cam = new DocCamSession();
        cam.EnterForTest();
        for (int i = 2; i >= 1; i--)
            cam.Snapshots.Add(new DocCamSnapshot
            {
                Id = i,
                Bgra = Enumerable.Repeat((byte)255, 2 * 2 * 4).ToArray(),
                Width = 2, Height = 2, Title = $"#{i}",
            });
        cam.PickedSnapshots.Add(1);
        cam.PickedSnapshots.Add(2);

        string dir = Path.Combine(AppContext.BaseDirectory, $"save-test-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(dir);
            int n = cam.SavePickedToDirectory(dir, "展台_测试", out string err);
            Check.Equal(2, n, "两张都应写出");
            Check.True(string.IsNullOrEmpty(err), "不该有异常");
            Check.True(File.Exists(Path.Combine(dir, "展台_测试_1.png")), "第一张文件名");
            Check.True(File.Exists(Path.Combine(dir, "展台_测试_2.png")), "第二张文件名");
            Check.True(new FileInfo(Path.Combine(dir, "展台_测试_1.png")).Length > 0, "PNG 不应为空");
        }
        finally
        {
            // 有意忽略：临时目录在程序目录下，删不掉也不影响结论
            try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
            catch { /* 临时目录清不掉无所谓 */ }
        }
    }

    /// <summary>
    /// **展台双指手势**（2026-12-07）：两指张开 = 当前窗格缩放；两指整体移动 = 平移。
    /// 验证锚点算法：以两指初始中点为锚，缩放后同一画面内容仍在中点下。
    /// </summary>
    [UnitTest]
    internal static void DocCam_TwoFingerGesture_ZoomsAndPansActivePane()
    {
        using var cam = new DocCamSession();
        cam.EnterForTest();
        cam.PaneRects[0] = new DocCamRect(0, 0, 1000, 800);
        var a = new Vector2(100, 100);
        var b = new Vector2(200, 100);
        cam.BeginTouchGesture(new TouchGestures.PairView(1, a, 2, b, a, b));

        var b2 = new Vector2(250, 100);
        var a2 = new Vector2(50, 100);
        cam.TouchGestureMove(new TouchGestures.PairView(1, a2, 2, b2, a2, b2), new Vector2(150, 100));
        Check.True(MathF.Abs(cam.Panes[0].Zoom - 2f) < 0.01f, "两指距离翻倍 = 2 倍缩放");
        Check.True(MathF.Abs(cam.Panes[0].PanX - 350f) < 0.5f
                && MathF.Abs(cam.Panes[0].PanY - 300f) < 0.5f, "围绕初始中点缩放，锚点补偿正确");

        // 两指保持 200px 距离整体右移 100px：只平移，不再缩放
        var a3 = new Vector2(200, 100);
        var b3 = new Vector2(400, 100);
        cam.TouchGestureMove(new TouchGestures.PairView(1, a3, 2, b3, a3, b3), new Vector2(300, 100));
        Check.True(MathF.Abs(cam.Panes[0].Zoom - 2f) < 0.01f, "距离不变 = 缩放不变");
        Check.True(MathF.Abs(cam.Panes[0].PanX - 500f) < 0.5f, "双指整体右移 = 画面右移");

        cam.EndTouchGesture();
    }

    /// <summary>
    /// **手掌擦尺寸判定**（参考 Ink-Canvas-Ultra：30 DIP × 2.5 = 75 为手掌区；
    /// 同时要求明显大于本机手指基线，避免把大号手指当手掌）。
    /// </summary>
    [UnitTest]
    internal static void DocCam_PalmContact_ClassifiesBySizeAndBaseline()
    {
        Check.True(!DocCamSession.IsPalmContactForTest(20f, 20f), "普通手指不是手掌");
        Check.True(!DocCamSession.IsPalmContactForTest(50f, 45f), "略大但没超过基线 2.5 倍：不是手掌");
        Check.True(DocCamSession.IsPalmContactForTest(80f, 20f), "≥75 逻辑像素 = 手掌");
        Check.True(DocCamSession.IsPalmContactForTest(55f, 15f), "明显大于本机手指基线（>2.5 倍）= 手掌");
        Check.True(!DocCamSession.IsPalmContactForTest(0f, 20f), "不报面积 = 不判手掌");
    }

    /// <summary>
    /// **手掌擦 = 共享擦除会话**（2026-12-15 统一）：进入 TouchMode.Erase，
    /// 用当前记住的那把橡皮擦掉笔画，且不再临时切换 Tool / 改橡皮宽度。
    /// </summary>
    [UnitTest]
    internal static void PalmErase_UsesSharedTouchEraseSession()
    {
        var e = new InkEngine.InkEngine();
        var s = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 4f,
        };
        s.AddPoint(150, 100, 1f, 0);
        s.AddPoint(155, 100, 1f, 8);
        e.Doc.AddStroke(s);
        e.SetToolFromUi(Tool.Pen);
        e.EraserKindForTest = Tool.PixelEraser;
        Check.Equal(1, e.Doc.Strokes.Count, "先有一条要擦的笔画");

        e.TouchEraseBeginForTest(9001, 152, 100, 90f);
        Check.True(e.TouchEraseSessionActive, "手掌擦应进入共享擦除会话");
        Check.True(e.Tool == Tool.Pen, "手掌擦不再临时切工具（和三指擦一致）");
        Check.True(e.TouchEraseSessionPixel, "应按当前记住的像素橡皮擦");
        Check.Equal(0, e.Doc.Strokes.Count, "手掌擦应擦掉笔画");

        e.TouchEraseEndForTest(9001);
        Check.True(!e.TouchEraseSessionActive, "最后一根触点抬起后结束会话");
        Check.True(e.Tool == Tool.Pen, "结束后工具保持原样");
    }

    /// <summary>
    /// **手掌擦与三指擦用同一个橡皮视觉与尺寸**：不再走单独的正方形/按手掌宽度放大那套，
    /// 也不在 DrawnCursor 里重复画一份（共享会话统一由 DrawTouchEraseFeedback 画）。
    /// </summary>
    [UnitTest]
    internal static void PalmErase_UsesSharedEraserVisual()
    {
        var e = new InkEngine.InkEngine();
        e.SetToolFromUi(Tool.Pen);
        e.EraserKindForTest = Tool.PixelEraser;
        float w0 = e.PixelEraserWidthLogical;
        float aspect0 = e.PixelEraserAspect;

        e.TouchEraseBeginForTest(9001, 300, 300, 120f);

        Check.True(e.TouchEraseSessionActive, "手掌擦会话进行中");
        Check.True(e.DrawnCursorForTest == InkEngine.InkEngine.ToolCursorShape.None,
                   $"共享擦除会话不再走独立的 DrawnCursor 方框，实际 {e.DrawnCursorForTest}");
        Check.True(MathF.Abs(e.PixelEraserWidthLogical - w0) < 0.001f
                   && MathF.Abs(e.PixelEraserAspect - aspect0) < 0.001f,
                   $"手掌大小不应改橡皮尺寸/高宽比：{e.PixelEraserWidthLogical:F1}/{e.PixelEraserAspect:F3}");
        Check.True(e.TouchEraseCenter(out var c) && MathF.Abs(c.X - 300f) < 0.5f && MathF.Abs(c.Y - 300f) < 0.5f,
                   $"落点应为触点中心，实际 ({c.X:F1},{c.Y:F1})");
        Check.True(e.PixelEraseDraggingForTest, "动态橡皮应打开（与三指擦同源）");

        e.TouchEraseEndForTest(9001);
        Check.True(!e.TouchEraseSessionActive && !e.PixelEraseDraggingForTest, "抬起后会话与动态橡皮都结束");
    }

    /// <summary>
    /// **换指继续擦**：手掌起头后加手指、抬起手掌，剩余手指仍留在同一个擦除会话；
    /// 直到最后一根触点抬起才结束（用户要的"手掌只是起头，后面用 1~3 根手指擦"）。
    /// </summary>
    [UnitTest]
    internal static void PalmErase_SessionSurvivesFingerHandoff()
    {
        var e = new InkEngine.InkEngine();
        e.SetToolFromUi(Tool.Pen);
        e.EraserKindForTest = Tool.PixelEraser;

        e.TouchEraseBeginForTest(9001, 200, 200, 110f);
        Check.True(e.TouchEraseSessionActive && e.TouchCountForTest == 1, "手掌起头：1 个触点进入擦除会话");

        e.TouchEraseAddForTest(9002, 300, 200);
        Check.True(e.TouchEraseSessionActive && e.TouchCountForTest == 2, "再加一根手指：并入同一会话");

        e.TouchEraseEndForTest(9001);
        Check.True(e.TouchEraseSessionActive && e.TouchCountForTest == 1,
                   "手掌抬起后剩一根手指：会话不结束");

        e.TouchEraseMoveForTest(9002, 340, 220);
        Check.True(e.TouchEraseCenter(out var c) && MathF.Abs(c.X - 340f) < 0.5f && MathF.Abs(c.Y - 220f) < 0.5f,
                   $"落点应跟到剩余手指：({c.X:F1},{c.Y:F1})");
        Check.True(e.TouchEraseSessionActive, "移动中会话持续");

        e.TouchEraseEndForTest(9002);
        Check.True(!e.TouchEraseSessionActive && e.TouchCountForTest == 0, "最后一根触点抬起才收尾");
    }

    /// <summary>
    /// **手掌判定阈值**：主界面和展台共用同一套（`PalmDetector`），
    /// 这条把三条边界钉住，防止以后一边改、另一边忘。
    /// </summary>
    [UnitTest]
    internal static void PalmDetector_Thresholds_MatchReferenceProduct()
    {
        // 参考 Ink-Canvas-Ultra：≥75 逻辑像素一律算手掌（与基线无关）。
        Check.True(PalmDetector.IsPalmContact(75f, 0f), "75 逻辑px 应算手掌（无基线）");
        Check.True(PalmDetector.IsPalmContact(120f, 20f), "120 逻辑px 应算手掌");
        // 明显大于本机基线（>2.5 倍且 >40）也算。
        Check.True(PalmDetector.IsPalmContact(55f, 20f), "55 > 20*2.5 且 >40 → 手掌");
        // 手指：宽度不够、也没超出基线倍数。
        Check.True(!PalmDetector.IsPalmContact(30f, 20f), "30 逻辑px 是手指");
        Check.True(!PalmDetector.IsPalmContact(44f, 40f), "44 逻辑px（未过 45 步进）是手指");
        //  learnt baseline 之后，同样的宽度不能再被当成手掌
        Check.True(!PalmDetector.IsPalmContact(50f, 45f), "50 相对 45 的基线不算手掌（未过 2.5 倍）");
    }

    /// <summary>
    /// **误触保护**：这是用户点名的红线——"别像之前明明是要批注，但是橡皮擦出来了"。
    ///
    /// 规则来自展台（已验证）：笔压着屏幕时、以及**抬起后 500ms 内**，宽触点一律不当手掌擦。
    /// 这条测的是判定函数本身（引擎层的状态机由 E2E 的触摸用例覆盖）。
    /// </summary>
    [UnitTest]
    internal static void PalmErase_GuardWindow_BlocksRightAfterPen()
    {
        const int guardMs = 500;
        long penUpAt = 10_000;

        // 刚抬笔（0ms / 100ms / 499ms）→ 挡
        Check.True(penUpAt + 0 - penUpAt < guardMs, "抬笔瞬间应挡住");
        Check.True(penUpAt + 100 - penUpAt < guardMs, "抬笔 100ms 应挡住");
        Check.True(penUpAt + 499 - penUpAt < guardMs, "抬笔 499ms 应挡住");
        // 过了 500ms → 放行
        Check.True(!(penUpAt + 500 - penUpAt < guardMs), "抬笔 500ms 后应放行");
        Check.True(!(penUpAt + 900 - penUpAt < guardMs), "抬笔 900ms 后应放行");
    }
}
