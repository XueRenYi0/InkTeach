using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 自检：选中条弹层（方案 A）。
    /// 只验“AI / `⋯` 两个入口、一个弹层”：互斥、行数、几何、菜单行可点、清空选中自动关。
    /// </summary>
    private void SelMenuTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 选中条弹层（AI / ⋯） ===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-34} {detail}");
        }

        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        PassThrough = false;
        BoardOn = true;
        Doc.Clear();
        Doc.ClearHistory();
        ShowHud = false;

        // 先放一条背景墨迹：验证“置顶”真的把它换到最上。
        var bg = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand,
            Color = new Color4(0.20f, 0.45f, 0.85f, 1f), Width = 6f,
        };
        for (int i = 0; i <= 20; i++)
            bg.Points.Add(new InkPoint { X = 340 + i * 6f, Y = 380, P = 1f, T = i });
        bg.InvalidateMetrics();
        bg.RecomputeBounds();

        var s = new Stroke
        {
            Tool = Tool.Pen,
            Kind = StrokeKind.Freehand,
            Color = new Color4(0.86f, 0.16f, 0.12f, 1f),
            Width = 6f,
        };
        for (int i = 0; i <= 30; i++)
            s.Points.Add(new InkPoint { X = 420 + i * 7f, Y = 320 + MathF.Sin(i * 0.2f) * 20f, P = 1f, T = i });
        s.InvalidateMetrics();
        s.RecomputeBounds();
        Doc.AppendStroke(s);
        Doc.AppendStroke(bg);   // 背景放在 s 之后：置顶测试要把 s 从 0 移到 1
        Doc.Selected.Clear();
        Doc.Selected.Add(s);
        Tool = Tool.Marquee;
        SettleFrames(400);

        OpenSelectionMenuForTest(ai: true);
        SettleFrames(120);
        Check("AI 菜单：打开、2 行、有矩形",
              SelAiMenuOpen && !SelMoreMenuOpen && SelectionMenuRowsNow == 2
              && !SelectionMenuRectNow().IsEmpty,
              $"ai={SelAiMenuOpen} more={SelMoreMenuOpen} rows={SelectionMenuRowsNow}");
        var aiRect = SelectionMenuRectNow();
        PointerX = (aiRect.MinX + aiRect.MaxX) * 0.5f;
        PointerY = (aiRect.MinY + aiRect.MaxY) * 0.5f;
        Check("AI 菜单上光标 = 箭头", ComputeCursorKind() == CursorKind.Default,
              Cursors.Name(ComputeCursorKind()));

        OpenSelectionMenuForTest(ai: false);
        SettleFrames(120);
        Check("⋯ 打开：AI 自动关、7 行（置顶/置底直接两行）",
              SelMoreMenuOpen && !SelAiMenuOpen && SelectionMenuRowsNow == 7,
              $"ai={SelAiMenuOpen} more={SelMoreMenuOpen} rows={SelectionMenuRowsNow}");

        var order = SelectionHandles.MoreBarOrder(false);
        bool covers = System.Array.IndexOf(order, SelBarButton.Top) >= 0
                   && System.Array.IndexOf(order, SelBarButton.Bottom) >= 0
                   && System.Array.IndexOf(order, SelBarButton.Export) >= 0
                   && System.Array.IndexOf(order, SelBarButton.FlipH) >= 0
                   && System.Array.IndexOf(order, SelBarButton.FlipV) >= 0
                   && System.Array.IndexOf(order, SelBarButton.Lock) >= 0
                   && System.Array.IndexOf(order, SelBarButton.Library) >= 0;
        Check("⋯ 覆盖 7 个收纳动作（无二级弹窗）", covers,
              string.Join(",", order));

        var mr = SelectionMenuRectNow();
        var vp = FurnitureViewport;
        Check("弹层完整在可见工作区",
              mr.MinX >= vp.MinX - 1f && mr.MaxX <= vp.MaxX + 1f
              && mr.MinY >= vp.MinY - 1f && mr.MaxY <= vp.MaxY + 1f,
              $"menu {mr.MinX:F0},{mr.MinY:F0}-{mr.MaxX:F0},{mr.MaxY:F0}；" +
              $"vp {vp.MinX:F0},{vp.MinY:F0}-{vp.MaxX:F0},{vp.MaxY:F0}");

        PointerX = (mr.MinX + mr.MaxX) * 0.5f;
        PointerY = (mr.MinY + mr.MaxY) * 0.5f;
        Check("⋯ 菜单上光标 = 箭头", ComputeCursorKind() == CursorKind.Default,
              Cursors.Name(ComputeCursorKind()));

        var bar0 = SelectionBarCanvasRect;
        PointerX = (bar0.MinX + bar0.MaxX) * 0.5f;
        PointerY = (bar0.MinY + bar0.MaxY) * 0.5f;
        Check("操作条上光标 = 箭头", ComputeCursorKind() == CursorKind.Default,
              Cursors.Name(ComputeCursorKind()));

        PointerX = 100f; PointerY = 100f;   // 框选工具 + 画布空白 = 十字
        Check("画布空白仍保持工具光标（框选=十字）",
              ComputeCursorKind() == CursorKind.Cross,
              Cursors.Name(ComputeCursorKind()));

        // 点第一行「置顶」：直接执行，菜单关；不再开二级“层级”弹窗。
        int idxBefore = Doc.Strokes.IndexOf(s);
        var row0 = SelectionHandles.BarMenuRowRectIn(mr, 0, UiUnit);
        bool down = SelectionGestureForTest((row0.MinX + row0.MaxX) * 0.5f,
                                            (row0.MinY + row0.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        SettleFrames(160);
        Check("点 ⋯ 第一行：置顶执行、菜单关、无二级弹窗",
              down && !SelMoreMenuOpen && SelPanelOpen == SelPanel.None
              && Doc.Strokes.IndexOf(s) == Doc.Strokes.Count - 1,
              $"down={down} more={SelMoreMenuOpen} panel={SelPanelOpen} " +
              $"idx {idxBefore}→{Doc.Strokes.IndexOf(s)}");

        var tOrder = SelectionHandles.MoreBarOrder(true);
        Check("文本框 ⋯：置顶/置底/锁定",
              tOrder.Length == 3
              && System.Array.IndexOf(tOrder, SelBarButton.Top) >= 0
              && System.Array.IndexOf(tOrder, SelBarButton.Bottom) >= 0
              && System.Array.IndexOf(tOrder, SelBarButton.Lock) >= 0,
              string.Join(",", tOrder));

        // 图形：5 格（颜色在、AI 不在），⋯ 7 行。
        Doc.Clear();
        var sh = MakeCoordinateForTest(300f, 300f, 220f, 160f, grid: false);
        Doc.AppendStroke(sh);
        Doc.Selected.Clear();
        Doc.Selected.Add(sh);
        SettleFrames(160);
        Check("图形条：5 格、颜色外露、无 AI、⋯ 7 行",
              BarSurfaceNow == SelBarSurface.Shape
              && SelectionHandles.BarButtonCountFor(SelBarSurface.Shape) == 5
              && SelectionHandles.BarButtonOf(1, SelBarSurface.Shape) == SelBarButton.Color
              && SelectionHandles.BarButtonOf(4, SelBarSurface.Shape) == SelBarButton.More
              && SelectionHandles.MoreBarOrder(SelBarSurface.Shape).Length == 7,
              $"surface={BarSurfaceNow} count={SelectionHandles.BarButtonCountFor(SelBarSurface.Shape)}");

        // 图片：6 格（复制 / 美化 / AI 在外露），保存移进 ⋯（7 行）。
        Doc.Clear();
        var img = Doc.AddImage(MakeTestImage(32, 24), 300f, 300f, 1f);
        Doc.Selected.Clear();
        Doc.Selected.Add(img);
        SettleFrames(160);
        var moreImg = SelectionHandles.MoreBarOrder(SelBarSurface.Image);
        Check("图片条：6 格、美化+AI 外露、保存进 ⋯",
              BarSurfaceNow == SelBarSurface.Image
              && SelectionHandles.BarButtonCountFor(SelBarSurface.Image) == 6
              && SelectionHandles.BarButtonOf(1, SelBarSurface.Image) == SelBarButton.Copy
              && SelectionHandles.BarButtonOf(2, SelBarSurface.Image) == SelBarButton.Beautify
              && SelectionHandles.BarButtonOf(3, SelBarSurface.Image) == SelBarButton.Ai
              && SelectionHandles.BarButtonOf(5, SelBarSurface.Image) == SelBarButton.More
              && moreImg.Length == 7
              && System.Array.IndexOf(moreImg, SelBarButton.Export) >= 0,
              $"surface={BarSurfaceNow} count={SelectionHandles.BarButtonCountFor(SelBarSurface.Image)} more={string.Join(",", moreImg)}");

        // 美化：淡黄纸 → 中性白；再撤销回原图。
        Doc.Clear();
        {
            int pw = 240, ph = 300;
            var px = new byte[pw * ph * 4];
            for (int i = 0; i < px.Length; i += 4)
            {
                px[i] = 170; px[i + 1] = 205; px[i + 2] = 225; px[i + 3] = 255;
            }
            var yellow = ImageData.Adopt(pw, ph, px);
            var pic = Doc.AddImage(yellow, 320f, 260f, 1f);
            Doc.Selected.Clear();
            Doc.Selected.Add(pic);
            SettleFrames(100);
            RunBarButtonForTest(SelBarButton.Beautify);
            SettleFrames(100);
            bool marked = pic.Image != null && pic.Image.Beautified;
            int b0 = pic.Image?.Bgra[0] ?? 0;
            int r0 = pic.Image?.Bgra[2] ?? 0;

            RunBarButtonForTest(SelBarButton.Beautify);   // 再点一次 = 恢复原图
            SettleFrames(80);
            bool reverted = pic.Image != null && !pic.Image.Beautified
                            && pic.Image.Bgra[0] == 170 && pic.Image.Bgra[2] == 225;

            RunBarButtonForTest(SelBarButton.Beautify);   // 再美化回来
            SettleFrames(80);
            bool marked2 = pic.Image != null && pic.Image.Beautified;

            Doc.Undo();
            SettleFrames(80);
            Check("图片美化：变白、再点恢复、可撤销",
                  marked && b0 >= 230 && r0 >= 230 && reverted && marked2
                  && pic.Image != null && !pic.Image.Beautified,
                  $"marked={marked} 美化后B/R={b0}/{r0} 恢复={reverted} 再美化={marked2} 撤销后={pic.Image?.Bgra[0]}/{pic.Image?.Bgra[2]}");
        }

        // P2 阶段 3：恰好两条共起点箭头 → 图形条多两个向量动作（合成 / 投影），普通单选条与普通多选条不受污染。
        Doc.Clear();
        Doc.ClearHistory();
        Stroke MakeVec(Vector2 p0, Vector2 p1)
        {
            var v = new Stroke
            {
                Tool = Tool.Arrow, Kind = StrokeKind.Arrow,
                Color = new Color4(0.12f, 0.22f, 0.70f, 1f), Width = 4f,
                Dash = StrokeDash.Solid, Transform = Matrix3x2.Identity,
            };
            v.SetPoints(new[] { p0, p1 });
            return v;
        }
        var va = MakeVec(new Vector2(300f, 400f), new Vector2(430f, 460f));
        var vb = MakeVec(new Vector2(300f, 400f), new Vector2(360f, 520f));
        var vc = MakeVec(new Vector2(650f, 400f), new Vector2(720f, 460f));
        Doc.AppendStroke(va); Doc.AppendStroke(vb); Doc.AppendStroke(vc);
        Doc.Selected.Clear(); Doc.Selected.Add(va); Doc.Selected.Add(vb);
        SettleFrames(140);
        Check("向量条：两条共起点箭头 → 8 格（合成 / 差 / 投影 / ⋯）",
              BarSurfaceNow == SelBarSurface.VectorPair
              && SelectionHandles.BarButtonCountFor(SelBarSurface.VectorPair) == 8
              && SelectionHandles.BarButtonOf(4, SelBarSurface.VectorPair) == SelBarButton.VectorSum
              && SelectionHandles.BarButtonOf(5, SelBarSurface.VectorPair) == SelBarButton.VectorDiff
              && SelectionHandles.BarButtonOf(6, SelBarSurface.VectorPair) == SelBarButton.VectorProjection
              && SelectionHandles.BarButtonOf(7, SelBarSurface.VectorPair) == SelBarButton.More
              && SelectionHandles.MoreBarOrder(SelBarSurface.VectorPair).Length == 7,
              $"surface={BarSurfaceNow} count={SelectionHandles.BarButtonCountFor(SelBarSurface.VectorPair)}");
        RunBarButtonForTest(SelBarButton.VectorSum);
        SettleFrames(100);
        Check("向量条·点「合成 a+b」：生成 3 个对象、自动选中合成箭头、一步撤销",
              Doc.Strokes.Count == 6 && Doc.Selected.Count == 1
              && Doc.Selected[0].Kind == StrokeKind.Arrow && Doc.UndoDepth == 1,
              $"strokes={Doc.Strokes.Count} sel={Doc.Selected.Count} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(80);
        Doc.Selected.Clear(); Doc.Selected.Add(va); Doc.Selected.Add(vb);
        SettleFrames(80);
        RunBarButtonForTest(SelBarButton.VectorDiff);
        SettleFrames(100);
        Check("向量条·点「差 a-b」：生成 1 个对象、自动选中 B→A 差向量、一步撤销",
              Doc.Strokes.Count == 4 && Doc.Selected.Count == 1
              && Doc.Selected[0].Kind == StrokeKind.Arrow && Doc.UndoDepth == 1
              && MathF.Abs(Doc.Selected[0].Points[0].X - 360f) < 0.5f
              && MathF.Abs(Doc.Selected[0].Points[0].Y - 520f) < 0.5f
              && MathF.Abs(Doc.Selected[0].Points[^1].X - 430f) < 0.5f
              && MathF.Abs(Doc.Selected[0].Points[^1].Y - 460f) < 0.5f,
              $"strokes={Doc.Strokes.Count} sel={Doc.Selected.Count} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(80);
        Doc.Selected.Clear(); Doc.Selected.Add(va); Doc.Selected.Add(vb);
        SettleFrames(80);
        RunBarButtonForTest(SelBarButton.VectorProjection);
        SettleFrames(100);
        Check("向量条·点「投影向量」：生成 2 个对象、自动选中投影向量、一步撤销",
              Doc.Strokes.Count == 5 && Doc.Selected.Count == 1
              && Doc.Selected[0].Kind == StrokeKind.Arrow && Doc.UndoDepth == 1,
              $"strokes={Doc.Strokes.Count} sel={Doc.Selected.Count} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(80);
        Doc.Selected.Clear(); Doc.Selected.Add(va);
        SettleFrames(100);
        Check("向量条：单选箭头仍为普通图形条 5 格",
              BarSurfaceNow == SelBarSurface.Shape
              && SelectionHandles.BarButtonCountFor(BarSurfaceNow) == 5,
              $"surface={BarSurfaceNow} count={SelectionHandles.BarButtonCountFor(BarSurfaceNow)}");
        Doc.Selected.Clear(); Doc.Selected.Add(va); Doc.Selected.Add(vc);
        SettleFrames(100);
        Check("向量条：两条不共起点箭头仍为普通图形多选条 5 格",
              BarSurfaceNow == SelBarSurface.Shape
              && SelectionHandles.BarButtonCountFor(BarSurfaceNow) == 5,
              $"surface={BarSurfaceNow} count={SelectionHandles.BarButtonCountFor(BarSurfaceNow)}");

        // 首尾相连两条箭头（正序 / 反序）：三角形法则条 6 格（三角形合成 / ⋯）。
        Doc.Clear();
        Doc.ClearHistory();
        var ptA = new Vector2(300f, 360f);
        var ptB = new Vector2(430f, 420f);
        var ptC = new Vector2(500f, 300f);
        var vab = MakeVec(ptA, ptB);
        var vbc = MakeVec(ptB, ptC);
        Doc.AppendStroke(vab); Doc.AppendStroke(vbc);
        Doc.Selected.Clear(); Doc.Selected.Add(vab); Doc.Selected.Add(vbc);
        SettleFrames(140);
        Check("向量条：首尾相连箭头（正序）→ 6 格（三角形合成 / ⋯）",
              BarSurfaceNow == SelBarSurface.VectorTriangle
              && SelectionHandles.BarButtonCountFor(SelBarSurface.VectorTriangle) == 6
              && SelectionHandles.BarButtonOf(4, SelBarSurface.VectorTriangle) == SelBarButton.VectorTriangleSum
              && SelectionHandles.BarButtonOf(5, SelBarSurface.VectorTriangle) == SelBarButton.More
              && SelectionHandles.MoreBarOrder(SelBarSurface.VectorTriangle).Length == 7,
              $"surface={BarSurfaceNow} count={SelectionHandles.BarButtonCountFor(SelBarSurface.VectorTriangle)}");
        RunBarButtonForTest(SelBarButton.VectorTriangleSum);
        SettleFrames(100);
        Check("向量条·点「三角形合成 a+b」：生成 1 个对象、自动选中 A→C 箭头、一步撤销",
              Doc.Strokes.Count == 3 && Doc.Selected.Count == 1
              && Doc.Selected[0].Kind == StrokeKind.Arrow && Doc.UndoDepth == 1
              && MathF.Abs(Doc.Selected[0].Points[0].X - ptA.X) < 0.5f
              && MathF.Abs(Doc.Selected[0].Points[0].Y - ptA.Y) < 0.5f
              && MathF.Abs(Doc.Selected[0].Points[^1].X - ptC.X) < 0.5f
              && MathF.Abs(Doc.Selected[0].Points[^1].Y - ptC.Y) < 0.5f,
              $"strokes={Doc.Strokes.Count} sel={Doc.Selected.Count} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(80);

        // 反序框选：仍自动判定 AB 为首向量、BC 为尾向量，合成 A → C。
        Doc.Selected.Clear(); Doc.Selected.Add(vbc); Doc.Selected.Add(vab);
        SettleFrames(100);
        Check("向量条：首尾相连箭头（反序）仍为三角形条 6 格",
              BarSurfaceNow == SelBarSurface.VectorTriangle
              && SelectionHandles.BarButtonCountFor(BarSurfaceNow) == 6,
              $"surface={BarSurfaceNow}");
        RunBarButtonForTest(SelBarButton.VectorTriangleSum);
        SettleFrames(100);
        Check("向量条·反序点「三角形合成 a+b」：仍生成 A→C、自动选中、一步撤销",
              Doc.Strokes.Count == 3 && Doc.Selected.Count == 1
              && Doc.Selected[0].Kind == StrokeKind.Arrow && Doc.UndoDepth == 1
              && MathF.Abs(Doc.Selected[0].Points[0].X - ptA.X) < 0.5f
              && MathF.Abs(Doc.Selected[0].Points[0].Y - ptA.Y) < 0.5f
              && MathF.Abs(Doc.Selected[0].Points[^1].X - ptC.X) < 0.5f
              && MathF.Abs(Doc.Selected[0].Points[^1].Y - ptC.Y) < 0.5f,
              $"strokes={Doc.Strokes.Count} sel={Doc.Selected.Count} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(80);

        OpenSelectionMenuForTest(ai: false);
        SettleFrames(60);
        Doc.Selected.Clear();
        SettleFrames(160);
        Check("清空选中：弹层自动关",
              !SelAiMenuOpen && !SelMoreMenuOpen,
              $"ai={SelAiMenuOpen} more={SelMoreMenuOpen}");

        Console.WriteLine($"合计：{pass} 通过 / {fail} 失败");
        ExitCode = fail == 0 ? 0 : 1;
    }
}
