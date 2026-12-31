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
    /// 只做几何与对象层，不依赖鼠标/屏幕像素，所以 45 张能在一秒内跑完。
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
                drags[0] = (400f, 500f, 400f, 120f);   // 主方向向上 → 开口上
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
                    Tool.Coordinate => s.Grid == (p.Variant == 0) && !s.ShowAsymptotes,
                    Tool.ConicEllipse => !s.FocusTriangle && !s.ShowAxes,
                    Tool.Hyperbola => s.ShowAsymptotes && !s.HyperbolaFocusTriangle && !s.ShowAxes,
                    Tool.Parabola => s.CurveAxis == CurveAxis.OpenUp
                                     && !s.ParabolaShowDirectrix && !s.ParabolaShowDefinition && !s.ShowAxes,
                    Tool.Prism or Tool.Pyramid or Tool.Frustum => s.PrismSidesClamped == p.Variant,
                    _ => true,
                };
            }
            Check($"{p.Label}：默认 / 档位落对", variantOk,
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

        void CheckBoxShape(string label, StrokeKind kind, float x0, float y0,
                           float x1, float y1, float ex, float ey)
        {
            var shape = new Stroke
            {
                Tool = kind == StrokeKind.Rectangle ? Tool.Rectangle : Tool.Ellipse,
                Kind = kind,
                Color = new Vortice.Mathematics.Color4(0f, 0f, 0f, 1f), Width = 4f,
            };
            shape.AddPoint(x0, y0, 1f, 0);
            shape.SetEnd(x1, y1);
            Doc.Clear();
            Doc.ClearHistory();
            Doc.AddStroke(shape);
            int protect = Doc.EraseRectAt(ex, ey, 30f, 30f, allowShapes: false);
            Check($"面积擦保护图形：{label}完整保留",
                  protect == 0 && Doc.Strokes.Count == 1
                  && ReferenceEquals(Doc.Strokes[0], shape) && Doc.Strokes[0].Kind == kind,
                  $"命中 {protect}，对象 {Doc.Strokes.Count} 个，Kind={Doc.Strokes[0].Kind}");
            int allowed = Doc.EraseRectAt(ex, ey, 30f, 30f, allowShapes: true);
            bool allInk = allowed > 0 && Doc.Strokes.Count > 0;
            foreach (var piece in Doc.Strokes)
                if (piece.Kind != StrokeKind.Freehand || !piece.ExactPolyline) allInk = false;
            Check($"面积擦允许图形：{label}熔成笔迹", allInk,
                  $"命中 {allowed}，对象 {Doc.Strokes.Count} 个，首条 Kind={Doc.Strokes[0].Kind}");
        }
        CheckBoxShape("矩形", StrokeKind.Rectangle, 400f, 400f, 600f, 500f, 500f, 400f);
        CheckBoxShape("椭圆", StrokeKind.Ellipse, 500f, 500f, 650f, 560f, 650f, 500f);

        var figure = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Figure,
            Color = new Vortice.Mathematics.Color4(0f, 0f, 0f, 1f), Width = 4f,
        };
        figure.AddPoint(400f, 400f, 1f, 0);
        figure.AddPoint(600f, 500f, 1f, 0);
        Doc.Clear();
        Doc.ClearHistory();
        Doc.AddStroke(figure);
        int figProtected = Doc.EraseRectAt(500f, 450f, 60f, 60f, allowShapes: false);
        int figAllowed = Doc.EraseRectAt(500f, 450f, 60f, 60f, allowShapes: true);
        Check("面积擦保护对象：交互矢量图（含按 Alt）不擦",
              figProtected == 0 && figAllowed == 0 && Doc.Strokes.Count == 1
              && ReferenceEquals(Doc.Strokes[0], figure)
              && Doc.Strokes[0].Kind == StrokeKind.Figure,
              $"默认命中 {figProtected}，允许命中 {figAllowed}，对象 {Doc.Strokes.Count} 个");

        // 精确折线（Freehand + ExactPolyline，含折线工具产出）：默认保护；按 Alt 才允许擦断。
        var polyline = new Stroke
        {
            Tool = Tool.Polyline, Kind = StrokeKind.Freehand, ExactPolyline = true,
            Color = new Vortice.Mathematics.Color4(0f, 0f, 0f, 1f), Width = 4f,
        };
        polyline.AddPoint(100f, 300f, 1f, 0);
        polyline.AddPoint(250f, 300f, 1f, 8);
        polyline.AddPoint(400f, 300f, 1f, 16);
        Doc.Clear();
        Doc.ClearHistory();
        Doc.AddStroke(polyline);
        int lineProtected = Doc.EraseRectAt(250f, 300f, 30f, 30f, allowShapes: false);
        Check("面积擦保护折线：默认完整保留",
              lineProtected == 0 && Doc.Strokes.Count == 1
              && ReferenceEquals(Doc.Strokes[0], polyline) && Doc.Strokes[0].ExactPolyline,
              $"命中 {lineProtected}，对象 {Doc.Strokes.Count} 个，ExactPolyline={Doc.Strokes[0].ExactPolyline}");
        int lineAllowed = Doc.EraseRectAt(250f, 300f, 30f, 30f, allowShapes: true);
        bool lineSlice = lineAllowed > 0 && Doc.Strokes.Count >= 2;
        foreach (var piece in Doc.Strokes)
            if (piece.Kind != StrokeKind.Freehand || !piece.ExactPolyline) lineSlice = false;
        Check("面积擦允许折线：按 Alt 切成笔迹段", lineSlice,
              $"命中 {lineAllowed}，对象 {Doc.Strokes.Count} 个，首条 Kind={Doc.Strokes[0].Kind}");
        return (pass, fail);
    }

    /// <summary>
    /// `--polylinetest`：零输入直接驱动折线状态机（点击 / 双击 / 闭合 / 退点 / 取消 / 换工具提交）。
    /// 不依赖合成鼠标：窗口起来以后直接调 PolylinePointerDown/Up，判据就是产品那条路。
    /// 2026-12-20 起还卡住"点选做顺手"的几条：落点取按下位置、手指闭合半径、Ctrl+Z 撤点、
    /// 连续画 Esc、清屏 / 切白板前先收尾（⑦–⑫）；⑬ 两条走真实鼠标，环境不给合成输入时 SKIP。
    /// 分三个子方法是为了守住"方法 ≤120 行"（check-structure 的重方法基线）。
    /// </summary>
    internal int PolylineSelfTest()
    {
        var t = new PolylineTally();
        void Check(string name, bool ok, string detail = "") => PolylineCheck(t, name, ok, detail);
        void Click(float x, float y) => PolylineClick(x, y);

        // 真实鼠标那两条（⑬）要合成输入：先探一次环境。探针自己会画一笔再清掉，
        // 所以必须排在所有草稿之前。
        bool synth = !SkipIfNoSyntheticInput("折线：真实鼠标悬停 / 点击两条");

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

        PolylineSelfTestPoints(t);
        PolylineSelfTestModes(t);
        PolylineSelfTestRealMouse(synth, t);

        // 收尾
        Doc.Clear();
        Doc.ClearHistory();
        SetToolFromUi(Tool.Pen);
        Console.WriteLine($"  polylinetest: {t.Pass} 通过 / {t.Fail} 失败"
                          + (t.Skip > 0 ? $" / {t.Skip} 跳过" : ""));
        return t.Fail == 0 ? 0 : 1;
    }

    /// <summary>`--polylinetest` 的计数器：子方法之间传它（本地函数不能捕获 ref 参数）。</summary>
    private sealed class PolylineTally { public int Pass, Fail, Skip; }

    private static void PolylineCheck(PolylineTally t, string name, bool ok, string detail = "")
    {
        if (ok) t.Pass++; else t.Fail++;
        Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-34} {detail}");
    }

    /// <summary>零输入的"点击"：按下 → 立刻抬起，中间不挪。</summary>
    private void PolylineClick(float x, float y)
    {
        PolylinePointerDown(x, y);
        PolylinePointerUp();
    }

    /// <summary>⑦–⑩：落点取按下位置、鼠标 / 手指闭合半径、首点连点两下、Ctrl+Z / Ctrl+Y。</summary>
    private void PolylineSelfTestPoints(PolylineTally t)
    {
        void Check(string name, bool ok, string detail = "") => PolylineCheck(t, name, ok, detail);

        // ---- ⑦ 按下后手抖了：落点仍是**按下时**的位置（以前挪过点选容差这一次点击就作废） ----
        SetToolFromUi(Tool.Polyline);
        Doc.Clear();
        Doc.ClearHistory();
        PolylineClick(300f, 150f);
        PolylinePointerDown(500f, 150f);
        PolylinePointerMove(522f, 166f);           // 按住挪了 20 多像素再抬
        PolylinePointerUp();
        string second = PolylineDraft == null || PolylineDraft.Points.Count < 2
            ? "草稿不足 2 个点"
            : $"第 2 点 = ({PolylineDraft.Points[1].X:F0}, {PolylineDraft.Points[1].Y:F0})，期望 (500, 150)";
        Check("按下后挪动再抬起：落在按下时的位置",
              PolylineActive && PolylineDraft?.Points.Count == 2
              && MathF.Abs(PolylineDraft.Points[1].X - 500f) < 0.01f
              && MathF.Abs(PolylineDraft.Points[1].Y - 150f) < 0.01f, second);

        // ---- ⑧ 点回起点：鼠标 8 / 手指 18 逻辑像素——同一个偏移，鼠标不闭合、手指闭合 ----
        CancelPolyline();
        Doc.Clear();
        Doc.ClearHistory();
        float unit = PolylineSnapRadiusCanvas / 8f;          // 逻辑像素 → 画布单位（随 DPI / 缩放）
        PolylineClick(600f, 600f);
        PolylineClick(900f, 600f);
        PolylineClick(900f, 700f);
        PolylinePointerDown(600f + 12f * unit, 600f + 5f * unit);   // 离起点 13 逻辑像素
        PolylinePointerUp();
        Check("鼠标：离起点 13 逻辑像素不算闭合（半径 8），照常多一个顶点",
              PolylineActive && PolylineDraft?.Points.Count == 4,
              $"草稿={PolylineDraft?.Points.Count ?? 0} 点");
        PolylinePointerDown(600f + 12f * unit, 600f + 5f * unit);
        PolylinePointerUp(touch: true);
        var touchClosed = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("手指：离起点 13 逻辑像素点回 → 闭合多边形（半径 18）",
              !PolylineActive && touchClosed != null && touchClosed.Points.Count == 5,
              touchClosed == null ? "没有对象" : $"{touchClosed.Points.Count} 点");

        // ---- ⑨ 刚落第一个点又点了一下同一个地方：不结束、不留零长度线段 ----
        Doc.Clear();
        Doc.ClearHistory();
        PolylineClick(900f, 150f);
        PolylineClick(900f, 150f);
        Check("第一个点连点两下：草稿还在、还是 1 个点",
              PolylineActive && PolylineDraft?.Points.Count == 1 && Doc.Strokes.Count == 0,
              $"草稿={PolylineDraft?.Points.Count ?? 0} 点，文档 {Doc.Strokes.Count} 条");
        PolylineClick(900f, 300f);
        PolylineFinish();
        var afterDouble = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("接着点第 2 处再结束：一条 2 点的开放折线",
              !PolylineActive && afterDouble != null && afterDouble.Points.Count == 2,
              afterDouble == null ? "没有对象" : $"{afterDouble.Points.Count} 点");

        // ---- ⑩ Ctrl+Z 画到一半 = 撤掉上一个点（不碰文档撤销栈）；Ctrl+Y 不作数 ----
        Doc.Clear();
        Doc.ClearHistory();
        PolylineClick(150f, 620f);
        PolylineClick(450f, 620f);
        PolylineClick(450f, 740f);
        int depth = Doc.UndoDepth;
        RunActionForTest(KeyAction.Undo);
        Check("Ctrl+Z：撤掉最后一个点、草稿还在",
              PolylineActive && PolylineDraft?.Points.Count == 2 && Doc.UndoDepth == depth,
              $"草稿={PolylineDraft?.Points.Count ?? 0} 点，撤销栈 {Doc.UndoDepth} → 期望 {depth}");
        RunActionForTest(KeyAction.Redo);
        Check("Ctrl+Y：草稿期间不作数（还是 2 个点）",
              PolylineActive && PolylineDraft?.Points.Count == 2,
              $"草稿={PolylineDraft?.Points.Count ?? 0} 点");
        Check("折线草稿：工具栏撤销可用、重做禁用",
              Host.State.UndoDepth > 0 && Host.State.RedoDepth == 0);
        UndoFromUi();
        Check("工具栏撤销：与快捷键一样撤掉一个顶点",
              PolylineDraft?.Points.Count == 1 && Doc.UndoDepth == depth);
        RedoFromUi();
        Check("工具栏重做：草稿期间不作数", PolylineDraft?.Points.Count == 1);
        RunActionForTest(KeyAction.Undo);
        Check("Ctrl+Z 撤到只剩一个点 → 整条取消、文档 0 条",
              !PolylineActive && Doc.Strokes.Count == 0, $"文档 {Doc.Strokes.Count} 条");
    }

    /// <summary>⑪–⑫：面板「∞ 连续」下的 Esc；清屏 / 切白板前先收尾。</summary>
    private void PolylineSelfTestModes(PolylineTally t)
    {
        void Check(string name, bool ok, string detail = "") => PolylineCheck(t, name, ok, detail);

        // ---- ⑪ 连续画：画到一半 Esc = 取消这一条；再 Esc = 退出连续、回原工具 ----
        // （以前折线不在"面板图形"的判据里：第二下 Esc 没人接，工具卡在折线上退不出去）
        void PostEsc()
        {
            Native.PostMessage(_windows[0].Hwnd, (uint)Native.WM_KEYDOWN, new IntPtr(0x1B), IntPtr.Zero);
            SettleFrames(200);
        }
        SetToolFromUi(Tool.Pen);
        SetShapeRepeatContinuousFromUi(true);
        ShapePreset polylineCard = null;
        foreach (var p in ShapeCatalog.All)
            if (p.Tool == Tool.Polyline) { polylineCard = p; break; }
        SetShapePresetFromUi(polylineCard);
        Check("连续 + 折线卡：手里是折线、不是单次",
              Tool == Tool.Polyline && ShapeRepeatContinuous && !ShapeOneShotForTest,
              $"工具 {Tool}，连续 {ShapeRepeatContinuous}，单次 {ShapeOneShotForTest}");
        PolylineClick(150f, 300f);
        PolylineClick(450f, 300f);
        PostEsc();
        Check("画到一半 Esc：取消这一条，人还留在折线 / 连续",
              !PolylineActive && Doc.Strokes.Count == 0 && Tool == Tool.Polyline && ShapeRepeatContinuous,
              $"草稿 {PolylineActive}，文档 {Doc.Strokes.Count} 条，工具 {Tool}，连续 {ShapeRepeatContinuous}");
        PostEsc();
        Check("再 Esc：退出连续、回原工具（笔）",
              !ShapeRepeatContinuous && Tool == Tool.Pen,
              $"连续 {ShapeRepeatContinuous}，工具 {Tool}");
        SetShapeRepeatContinuousFromUi(false);

        // ---- ⑫ 清屏 / 切白板：画到一半先收成开放折线（已落的点不丢），落在原来那一页 ----
        SetToolFromUi(Tool.Polyline);
        Doc.Clear();
        Doc.ClearHistory();
        PolylineClick(250f, 520f);
        PolylineClick(550f, 520f);
        ClearCurrentPageFromUi();
        Check("清屏：草稿先收进文档、连同墨迹一起清掉",
              !PolylineActive && Doc.Strokes.Count == 0,
              $"草稿 {PolylineActive}，文档 {Doc.Strokes.Count} 条");
        bool undoOk = Doc.Undo();
        var backFromClear = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("清屏可撤销：一步回来的是那条折线",
              undoOk && backFromClear != null && backFromClear.ExactPolyline,
              backFromClear == null ? "没有对象" : $"{backFromClear.Points.Count} 点");
        Doc.Clear();
        Doc.ClearHistory();

        if (BoardOn)
        {
            Console.WriteLine("  环境：自检启动时白板已经开着 → SKIP: 切白板收尾那一条");
            t.Skip++;
            return;
        }
        int keyBefore = Doc.PageKey;
        PolylineClick(250f, 560f);
        PolylineClick(550f, 560f);
        SetBoardFromUi(true);
        bool finishedByToggle = !PolylineActive;
        SetBoardFromUi(false);
        var backFromBoard = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        Check("切白板：草稿先收尾，落在切之前的那一页",
              finishedByToggle && Doc.PageKey == keyBefore && !BoardOn
              && backFromBoard != null && backFromBoard.Points.Count == 2,
              backFromBoard == null ? "没有对象" : $"{backFromBoard.Points.Count} 点");
    }

    /// <summary>⑬：真实鼠标（合成输入）走 OnPointerMove / OnPointerUp 正式那条路。</summary>
    private void PolylineSelfTestRealMouse(bool synth, PolylineTally t)
    {
        void Check(string name, bool ok, string detail = "") => PolylineCheck(t, name, ok, detail);

        SetToolFromUi(Tool.Polyline);
        if (!synth)
        {
            Console.WriteLine("  环境：合成输入不可用 → SKIP: 真实鼠标悬停 / 点击两条");
            t.Skip += 2;
            return;
        }

        Doc.Clear();
        Doc.ClearHistory();
        float mx = _virtualX + _virtualW * 0.40f, my = _virtualY + _virtualH * 0.35f;
        SendMouse((int)mx, (int)my, 0);
        SettleFrames(150);
        float pressX = PointerX, pressY = PointerY;        // 按下处的画布坐标
        SendMouse((int)mx, (int)my, Native.MOUSEEVENTF_LEFTDOWN);
        SettleFrames(80);
        SendMouse((int)(mx + 40f), (int)(my + 25f), 0);    // 按住挪 40 多像素
        SettleFrames(80);
        SendMouse((int)(mx + 40f), (int)(my + 25f), Native.MOUSEEVENTF_LEFTUP);
        SettleFrames(250);
        var realHit = PolylineDraft != null && PolylineDraft.Points.Count == 1
            ? PolylineDraft.Points[0] : (InkPoint?)null;
        Check("真实鼠标：按下后挪动再抬，点落在按下处",
              PolylineActive && realHit != null
              && MathF.Abs(realHit.Value.X - pressX) < 0.6f
              && MathF.Abs(realHit.Value.Y - pressY) < 0.6f,
              realHit == null ? $"草稿={PolylineDraft?.Points.Count ?? 0} 点"
                              : $"落点 ({realHit.Value.X:F1}, {realHit.Value.Y:F1})，按下处 ({pressX:F1}, {pressY:F1})");

        PolylinePointerMove(pressX, pressY);                // 先把预览末端摆回起点，再看它跟不跟
        SendMouse((int)(mx + 160f), (int)(my + 90f), 0);    // 不按键，只移动
        SettleFrames(250);
        Check("真实鼠标：悬停时橡皮筋末端跟到指针",
              PolylineActive
              && MathF.Abs(PolylineCursor.X - PointerX) < 0.6f
              && MathF.Abs(PolylineCursor.Y - PointerY) < 0.6f
              && Vector2.Distance(PolylineCursor, new Vector2(pressX, pressY)) > 40f,
              $"预览末端 ({PolylineCursor.X:F0}, {PolylineCursor.Y:F0})，指针 ({PointerX:F0}, {PointerY:F0})");
        CancelPolyline();
    }
}
