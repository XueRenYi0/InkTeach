using InkEngine;
using System.Numerics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 图形面板 **45 张卡逐张仿真**（2026-11-03 用户："把所有图形全部挨个仿真检测"）。
    ///
    /// 每张卡都走正式路径：`SetShapePresetFromUi(p)` 设工具 / 档位 → 按
    /// `ShapeStepCount` 拖 1~2 笔 → 检查 `StrokeKind`、档位、紧框、轮廓、手柄、卡片小样。
    /// 只做几何与对象层，不依赖鼠标/屏幕像素，所以 39 张能在一秒内跑完。
    /// </summary>
    private void ShapeAuditTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 图形面板 · 45 张卡逐张仿真 ===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            if (!ok) Console.WriteLine($"  失败  {name,-18} {detail}");
        }

        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        PassThrough = false;

        int noHandles = 0, noRotate = 0;
        Span<ShapeHandle> hs = stackalloc ShapeHandle[8];
        foreach (var p in ShapeCatalog.All)
        {
            // 折线不是"拖一笔"的图形（见 --polylinetest）：这里只验卡片小样。
            if (p.Tool == Tool.Polyline)
            {
                var pvLine = ShapePreview.Create(p);
                Check($"{p.Label}：卡片小样",
                      pvLine.Kind == StrokeKind.Freehand && pvLine.ExactPolyline
                      && pvLine.Points.Count >= 3,
                      $"{pvLine.Kind}，{pvLine.Points.Count} 点");
                continue;
            }

            Doc.Clear();
            Doc.ClearHistory();
            SetShapePresetFromUi(p);

            int steps = ShapeStepCount(p.Tool);
            var drags = new (float Ax, float Ay, float Bx, float By)[steps];
            if (p.Tool == Tool.Parabola)
                drags[0] = p.Variant == 0
                    ? (400f, 500f, 400f, 120f)    // 开口上
                    : (200f, 300f, 600f, 300f);   // 开口右
            else
                drags[0] = (200f, 200f, 620f, 460f);
            for (int k = 1; k < steps; k++)
                drags[k] = (300f, 220f, 520f, 160f);   // 第 2 笔：方向 / 顶点 / 深度
            ShapeStepsForTest(p.Tool, drags);

            var s = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
            var wantKind = KindOfShapeTool(p.Tool);
            Check($"{p.Label}：画出来是 {wantKind}",
                  s != null && s.Kind == wantKind,
                  s == null ? $"对象 {Doc.Strokes.Count} 个" : $"Kind={s.Kind}");

            bool variantOk = true;
            if (s != null)
            {
                variantOk = p.Tool switch
                {
                    Tool.Coordinate => s.Grid == (p.Variant == 0),
                    Tool.ConicEllipse => s.FocusTriangle == (p.Variant == 0),
                    Tool.Hyperbola => s.ShowAsymptotes == (p.Variant == 0),
                    Tool.Parabola => s.CurveAxis == (p.Variant == 0 ? CurveAxis.OpenUp : CurveAxis.OpenRight),
                    Tool.Prism or Tool.Pyramid or Tool.Frustum => s.PrismSidesClamped == p.Variant,
                    _ => true,
                };
            }
            Check($"{p.Label}：档位 {p.Variant} 落对", variantOk,
                  s == null ? "没有对象" : $"Kind={s.Kind} V={p.Variant}");

            if (s != null)
            {
                var b = s.WorldInkBounds;
                bool finite = float.IsFinite(b.MinX) && float.IsFinite(b.MinY)
                           && float.IsFinite(b.MaxX) && float.IsFinite(b.MaxY)
                           && b.MaxX > b.MinX && b.MaxY > b.MinY;
                int outline = 0;
                foreach (var q in s.ShapeOutline())
                    if (float.IsFinite(q.X) && float.IsFinite(q.Y)) outline++;
                Check($"{p.Label}：紧框/轮廓有效", finite && outline > 0,
                      $"框 {b.MinX:F0},{b.MinY:F0}..{b.MaxX:F0},{b.MaxY:F0}，点 {outline}");

                int hn = SelectionHandles.ShapeHandlesOf(s, hs);
                if (hn == 0) noHandles++;
                if (!SelectionHandles.RotateHandleVisible(s)) noRotate++;
                Console.WriteLine($"  {p.Label,-10} {s.Kind,-15} handles={hn} "
                                + $"rot={(SelectionHandles.RotateHandleVisible(s) ? "Y" : "N")} "
                                + $"outline={outline}");
            }

            var pv = ShapePreview.Create(p);
            Check($"{p.Label}：卡片小样", pv.Kind == wantKind && pv.Points.Count > 0,
                  $"{pv.Kind}，{pv.Points.Count} 点");
        }

        Console.WriteLine();
        Console.WriteLine($"  无特殊手柄（走通用八手柄）的卡：{noHandles} 张");
        Console.WriteLine($"  无旋转柄的卡：{noRotate} 张");

        // 正多边形：存档往返（Kind / 两个定义元素）。它是"枚举追加、不升版本"的新种类，
        // 这条专门钉住"存下去还读得回来"。
        Doc.Clear();
        Doc.ClearHistory();
        var penta = Array.Find(ShapeCatalog.All, x => x.Tool == Tool.RegularPentagon);
        SetShapePresetFromUi(penta);
        ShapeStepsForTest(Tool.RegularPentagon, new[] { (200f, 200f, 500f, 200f) });
        var poly = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        var blob = InkSerializer.Save(Doc);
        var backDoc = new InkDocument();
        InkSerializer.LoadInto(backDoc, blob);
        var polyBack = backDoc.Strokes.Count > 0 ? backDoc.Strokes[0] : null;
        Check("正五边形：存档往返",
              poly != null && polyBack != null
              && polyBack.Kind == StrokeKind.RegularPentagon && polyBack.Points.Count == 2,
              polyBack == null ? "没有对象" : $"{polyBack.Kind}，{polyBack.Points.Count} 点");

        var (epPass, epFail) = EraserProtectSelfTest();
        pass += epPass; fail += epFail;

        Console.WriteLine($"图形全量仿真：通过 {pass} 项，失败 {fail} 项");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }

    /// <summary>面积擦保护图形（2026-12-12）：默认不碰图形，显式允许才熔成笔迹。</summary>
    private (int Pass, int Fail) EraserProtectSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        Doc.Clear();
        Doc.ClearHistory();
        var probeCircle = new Stroke
        {
            Tool = Tool.Circle, Kind = StrokeKind.Circle,
            Color = new Vortice.Mathematics.Color4(0f, 0f, 0f, 1f), Width = 4f,
        };
        probeCircle.AddPoint(500f, 500f, 1f, 0);
        probeCircle.SetEnd(600f, 500f);
        Doc.AddStroke(probeCircle);
        int protectedHit = Doc.EraseRectAt(550f, 500f, 90f, 90f, allowShapes: false);
        Check("面积擦保护图形：圆完整保留",
              protectedHit == 0 && Doc.Strokes.Count == 1
              && Doc.Strokes[0].Kind == StrokeKind.Circle,
              $"命中 {protectedHit}，对象 {Doc.Strokes.Count} 个，Kind={Doc.Strokes[0].Kind}");
        int allowedHit = Doc.EraseRectAt(550f, 500f, 90f, 90f, allowShapes: true);
        Check("面积擦允许图形：熔成笔迹",
              allowedHit > 0 && Doc.Strokes.Count > 0
              && Doc.Strokes[0].Kind != StrokeKind.Circle,
              $"命中 {allowedHit}，首条 Kind={Doc.Strokes[0].Kind}");
        return (pass, fail);
    }

    /// <summary>
    /// `--polylinetest`：零输入直接驱动折线状态机（点击 / 双击 / 闭合 / 退点 / 取消 / 换工具提交）。
    /// 不依赖合成鼠标：窗口起来以后直接调 PolylinePointerDown/Up，判据就是产品那条路。
    /// </summary>
    internal int PolylineSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-34} {detail}");
        }

        void Click(float x, float y)
        {
            PolylinePointerDown(x, y);
            PolylinePointerUp(x, y);
        }

        Doc.Clear();
        Doc.ClearHistory();
        SetToolFromUi(Tool.Polyline);

        // ---- ① 开放折线：三点，Enter/结束 → 一条精确折线笔迹 ----
        Click(100f, 100f);
        Click(400f, 100f);
        Click(400f, 300f);
        Check("画到一半：草稿在、还没进文档",
              PolylineActive && Doc.Strokes.Count == 0 && PolylineDraft?.Points.Count == 3,
              $"草稿={PolylineDraft?.Points.Count ?? 0} 点，文档 {Doc.Strokes.Count}");
        Check("预览包围盒非空", !PolylineDraftBounds().IsEmpty);

        PolylineFinish();
        var open = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("结束：进文档 1 条、状态收干净", open != null && !PolylineActive);
        Check("对象 = 精确折线笔迹（3 点、不闭合）",
              open != null && open.Kind == StrokeKind.Freehand && open.ExactPolyline
              && open.Points.Count == 3,
              open == null ? "没有对象" : $"{open.Kind}，{open.Points.Count} 点");
        Check("一步撤销", Doc.UndoDepth >= 1 && Doc.Undo());

        // ---- ② 闭合多边形：最后一下点回起点 → 首尾同点 ----
        Doc.Clear();
        Doc.ClearHistory();
        Click(200f, 200f);
        Click(500f, 200f);
        Click(500f, 450f);
        Click(202f, 202f);                    // 回到起点附近
        var closed = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("点回起点：闭合多边形、不进第二条对象",
              closed != null && !PolylineActive && closed.Points.Count == 4,
              closed == null ? "没有对象" : $"{closed.Points.Count} 点");
        Check("闭合：首尾同点",
              closed != null && MathF.Abs(closed.Points[0].X - closed.Points[^1].X) < 0.01f
              && MathF.Abs(closed.Points[0].Y - closed.Points[^1].Y) < 0.01f);
        Doc.Undo();

        // ---- ③ 双击 = 结束开放折线 ----
        Doc.Clear();
        Doc.ClearHistory();
        Click(300f, 500f);
        Click(600f, 500f);
        Click(600f, 500f);                    // 同一位置快速第二下
        var dbl = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("双击：结束开放折线（不重复建点）",
              dbl != null && !PolylineActive && dbl.Points.Count == 2,
              dbl == null ? "没有对象" : $"{dbl.Points.Count} 点");
        Doc.Undo();

        // ---- ④ Backspace：撤点，撤到只剩一个点就整条取消 ----
        Doc.Clear();
        Doc.ClearHistory();
        Click(100f, 600f);
        Click(400f, 600f);
        PolylineBackspace();
        Check("Backspace：撤掉上一个点、草稿还在",
              PolylineActive && PolylineDraft?.Points.Count == 1,
              $"草稿={PolylineDraft?.Points.Count ?? 0}");
        PolylineBackspace();
        Check("再 Backspace：整条取消、不留对象",
              !PolylineActive && Doc.Strokes.Count == 0);

        // ---- ⑤ Esc / 取消：一个点都不落 ----
        Click(150f, 650f);
        Click(450f, 650f);
        CancelPolyline();
        Check("取消：草稿清掉、文档 0 条", !PolylineActive && Doc.Strokes.Count == 0);

        // ---- ⑥ 换工具 = 把已落点收成开放折线（不丢） ----
        Click(200f, 700f);
        Click(500f, 700f);
        SetToolFromUi(Tool.Pen);
        Check("换工具：自动提交成开放折线",
              !PolylineActive && Doc.Strokes.Count == 1 && Tool == Tool.Pen,
              $"文档 {Doc.Strokes.Count} 条，工具 {Tool}");

        // 收尾
        Doc.Clear();
        Doc.ClearHistory();
        SetToolFromUi(Tool.Pen);
        Console.WriteLine($"  polylinetest: {pass} 通过 / {fail} 失败");
        return fail == 0 ? 0 : 1;
    }
}
