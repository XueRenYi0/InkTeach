// [职责] 2026-12-23 第二轮实机复测：圆锥曲线拖动回归（双曲线 a/b 手柄配套、椭圆演示拖 P 本体可见）+ 逐帧录屏验证。
// [测试] --conicpaneltest / --conicvideo

using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{

    // =====================================================================================
    // 2026-12-23 实机复测（第二轮）录视频验证：逐帧离屏出图（f000.png…）→ ffmpeg 逐段合 mp4
    // =====================================================================================
    private string _vidDir;
    private RectF _vidRegion;
    private int _vidN;

    /// <summary>准备一场录帧现场：清屏 → 加一条试点 → 选中 → 预热 → 执行 prep 点亮开关 / 进演示。</summary>
    private Stroke VidScene(Stroke s, Action<Stroke> prep)
    {
        Doc.Clear(); Doc.ClearHistory();
        Tool = Tool.Marquee;
        Doc.AddStroke(s); Doc.ClearHistory();
        Doc.SelectOnly(new[] { s });
        SettleFrames(60);
        prep?.Invoke(s);
        Doc.InvalidateAll();
        SettleFrames(90);
        return s;
    }

    /// <summary>取景框 = 让位框（选区 ∪ 辅助）∪ 面板卡片，再给拖动中途留出外扩余量。</summary>
    private RectF VidRegion(Stroke s, float padX, float padTop, float padBottom)
    {
        var region = UnifiedPanelKeepOut(s, LiveSelectionFrame.CanvasAabb);
        var L = UnifiedPanelLayoutNow();
        if (L != null && !L.Card.IsEmpty) region.Add(L.Card);
        region = new RectF { MinX = region.MinX - padX, MinY = region.MinY - padTop, MaxX = region.MaxX + padX, MaxY = region.MaxY + padBottom };
        return region;
    }

    private void VidBegin(string dir, in RectF region)
    {
        _vidDir = dir; _vidRegion = region.Inflate(44f); _vidN = 0;
        Directory.CreateDirectory(dir);
    }

    private void VidFrames(int repeat = 1)
    {
        for (int i = 0; i < repeat; i++)
            OffscreenFloatingShot(Path.Combine(_vidDir, $"f{_vidN++:000}.png"), _vidRegion);
    }

    /// <summary>录一段"拉定义点手柄"：按下 → 分 steps 步走到 (dx,dy) → 松手 → 停几帧。</summary>
    private void VidDragAxis(Stroke s, ShapeHandle h, float dx, float dy, int steps)
    {
        var p0 = SelectionHandles.ShapeHandleCanvasPosition(s, h);
        SelectionGestureForTest(p0.X, p0.Y);
        for (int i = 1; i <= steps; i++)
        {
            float k = i / (float)steps;
            UpdateSelectionGestureForTest(p0.X + dx * k, p0.Y + dy * k);
            SettleFrames(1);
            VidFrames();
        }
        EndSelectionGestureForTest();
        SettleFrames(24);
        VidFrames(4);
    }

    /// <summary>
    /// 视频 A：椭圆·焦点定义演示里手动拖 P（2026-12-23 第三轮改成"亲手描椭圆"）——
    /// 起手椭圆空着，P 沿椭圆拖满一圈，弧跟着拖过的轨迹逐步描出来，绕满一圈整条椭圆出现。
    /// </summary>
    private void ConicVideoEllipseDemo(string dir)
    {
        var e = PanelNewPilot(PilotKind.FocusEllipse);
        VidScene(e, s => { s.SetShowAxes(true); s.SetFocusTriangle(true); ConicPanel.LayoutRevision++; EnterConicDemo(s); s.ConicDemoPlaying = false; });
        VidBegin(dir, VidRegion(e, 20f, 20f, 20f));
        VidFrames(8);
        var o = new Vector2(e.Points[0].X, e.Points[0].Y);
        float rx = e.Points[1].X - o.X, ry = e.Points[1].Y - o.Y;
        var ph = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.FocusPoint);
        float th0 = MathF.Atan2((ph.Y - o.Y) / ry, (ph.X - o.X) / rx);
        SelectionGestureForTest(ph.X, ph.Y);
        const int steps = 96;
        for (int i = 1; i <= steps; i++)
        {
            float th = th0 + MathF.Tau * i / steps;            // 绕一整圈（跨 ±π 不断线）
            UpdateSelectionGestureForTest(o.X + rx * MathF.Cos(th), o.Y + ry * MathF.Sin(th));
            SettleFrames(1);
            VidFrames();
        }
        VidFrames(4);
        EndSelectionGestureForTest();
        SettleFrames(40);
        VidFrames(10);
        Console.WriteLine($"  [视频帧] A 椭圆演示拖 P 描弧：{_vidN} 帧 → {dir}");
    }

    /// <summary>视频 D：椭圆焦点手柄 —— 拖焦点改 c（a 钉住、b 跟着变），读数报 c。</summary>
    private void ConicVideoEllipseFocus(string dir)
    {
        var e = PanelNewPilot(PilotKind.FocusEllipse);
        var c0 = e.ShapeCenterLocal;
        e.SetEnd(c0.X + 300f, c0.Y + 140f);               // 长半轴留出余量
        VidScene(e, s => { s.SetShowAxes(true); ConicPanel.LayoutRevision++; });
        VidBegin(dir, VidRegion(e, 90f, 90f, 150f));
        VidFrames(6);
        VidDragAxis(e, ShapeHandle.ConicFocus, 24f, 0f, 20);    // 焦点往外：b 变短（扁平）
        VidDragAxis(e, ShapeHandle.ConicFocus, -120f, 0f, 24);  // 焦点往里：b 变长（接近圆）
        VidFrames(8);
        Console.WriteLine($"  [视频帧] D 椭圆焦点手柄（拖 c）：{_vidN} 帧 → {dir}");
    }

    /// <summary>视频 B：椭圆拖 a / b 手柄 —— 横向缩成竖直，胶囊读数 a↔b 互换，面板跟着让位。</summary>
    private void ConicVideoEllipseAxes(string dir)
    {
        var e = PanelNewPilot(PilotKind.FocusEllipse);
        VidScene(e, s => { s.SetShowAxes(true); ConicPanel.LayoutRevision++; });
        VidBegin(dir, VidRegion(e, 170f, 170f, 230f));
        VidFrames(6);
        VidDragAxis(e, ShapeHandle.AxisRight, -150f, 0f, 30);   // rx 240 → 90：穿过 ry=140，变竖直
        VidDragAxis(e, ShapeHandle.AxisTop, 0f, -90f, 20);      // ry 140 → 230
        VidDragAxis(e, ShapeHandle.AxisRight, 210f, 0f, 26);    // rx 90 → 300：重新横过来
        VidFrames(8);
        Console.WriteLine($"  [视频帧] B 椭圆 a/b 手柄：{_vidN} 帧 → {dir}");
    }

    /// <summary>视频 C：双曲线拖实轴 / 虚轴手柄（横向 + 切纵向）—— 渐近线虚线始终罩得住曲线。</summary>
    private void ConicVideoHyperbolaAxes(string dir)
    {
        var h = PanelNewPilot(PilotKind.Hyperbola);
        VidScene(h, s => { s.SetShowAxes(true); ConicPanel.LayoutRevision++; });
        VidBegin(dir, VidRegion(h, 200f, 230f, 190f));
        VidFrames(6);
        VidDragAxis(h, ShapeHandle.AxisRight, 140f, 0f, 26);    // 实轴 +
        VidDragAxis(h, ShapeHandle.AxisTop, 0f, -70f, 16);      // 虚轴 +（手柄在中心上方，往上拖）
        h.SetHyperbolaAxis(CurveAxis.TransverseY);
        Doc.InvalidateAll();
        ConicPanel.LayoutRevision++;
        SettleFrames(40);
        VidFrames(8);
        VidDragAxis(h, ShapeHandle.AxisRight, 0f, -110f, 22);   // 纵向实轴 +
        VidDragAxis(h, ShapeHandle.AxisTop, 80f, 0f, 16);       // 纵向虚轴 +
        VidFrames(8);
        Console.WriteLine($"  [视频帧] C 双曲线 a/b 手柄：{_vidN} 帧 → {dir}");
    }

    /// <summary>视频 E（2026-12-23 第四轮）：椭圆坐标系 + 网格，拖格点手柄：先往内变密、再往外变疏，读数报格距。</summary>
    private void ConicVideoEllipseGridStep(string dir)
    {
        var e = PanelNewPilot(PilotKind.FocusEllipse);
        VidScene(e, s => { s.SetShowAxes(true); s.Grid = true; s.InvalidateMetrics(); ConicPanel.LayoutRevision++; });
        VidBegin(dir, VidRegion(e, 70f, 60f, 40f));
        VidFrames(8);
        var o = ConicAuxGeometry.OriginLocal(e);
        float s0 = ConicAuxGeometry.GridStepLocal(e);
        float sMin = ConicAuxGeometry.GridMinStepLocal(e) * 2f;
        float sMax = ConicAuxGeometry.GridMaxStepLocal(e);
        var p0 = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.Vertex3);
        SelectionGestureForTest(p0.X, p0.Y);
        const int steps = 26;
        for (int i = 1; i <= steps; i++)
        {
            float cur = s0 + (sMin - s0) * i / steps;
            UpdateSelectionGestureForTest(o.X + cur, o.Y - cur);   // 手柄 = 原点 + (step, −step)
            SettleFrames(1);
            VidFrames();
        }
        EndSelectionGestureForTest();
        SettleFrames(30);
        VidFrames(8);
        VidDragAxis(e, ShapeHandle.Vertex3, sMax - sMin, -(sMax - sMin), 22);   // 往外拖到上限：变疏
        VidDragAxis(e, ShapeHandle.Vertex3, (s0 * 0.4f) - sMax, -(s0 * 0.4f - sMax), 16); // 再拖回中间密度
        VidFrames(8);
        Console.WriteLine($"  [视频帧] E 椭圆坐标系网格格距手柄：{_vidN} 帧 → {dir}");
    }

    /// <summary>视频 F（2026-12-23 第五轮/用户 v39 改版）：抛物线默认「定义」图示 + 通径端点 M 控开口 p + 动点 P 沿曲线走。</summary>
    private void ConicVideoParabolaControls(string dir)
    {
        var p = PanelNewPilot(PilotKind.Parabola);
        VidScene(p, s => { s.SetShowAxes(true); s.SetParabolaShowDefinition(true); ConicPanel.LayoutRevision++; });
        VidBegin(dir, VidRegion(p, 200f, 170f, 150f));
        VidFrames(8);
        VidDragAxis(p, ShapeHandle.Rim, 56f, 0f, 22);            // 拖末端 Q 横移：横向变宽、纵深不变
        VidDragAxis(p, ShapeHandle.Rim, -30f, 0f, 16);           // 拖回来：横向收窄
        VidDragAxis(p, ShapeHandle.ConicFocus, 0f, -24f, 20);    // 拖焦点 F 沿轴外移：只拉纵向、横向不变
        VidFrames(8);
        Console.WriteLine($"  [视频帧] F 抛物线定义图示 M 控开口 + 动点 P：{_vidN} 帧 → {dir}");
    }

    /// <summary>视频 H（用户 v39 改版）：抛物线「演示定义」里手拖 P 从一侧拖到另一侧——起手空白，随拖动逐步描出整条抛物线。</summary>
    private void ConicVideoParabolaDemo(string dir)
    {
        var p = PanelNewPilot(PilotKind.Parabola);
        VidScene(p, s => { s.SetShowAxes(true); EnterConicDemo(s); s.ConicDemoPlaying = false; ConicPanel.LayoutRevision++; });
        VidBegin(dir, VidRegion(p, 190f, 170f, 150f));
        VidFrames(8);
        var ph = SelectionHandles.ShapeHandleCanvasPosition(p, ShapeHandle.FocusPoint);
        float span = p.ParabolaSpanLocal();
        float u0 = p.ParabolaPointUFromLocal(ConicDemo.PointLocal(p));
        Vector2 CanvasAt(float u) => Vector2.Transform(p.ParabolaPointAt(u), p.Transform);
        SelectionGestureForTest(ph.X, ph.Y);
        const int stepsA = 24, stepsB = 72;
        for (int i = 1; i <= stepsA; i++)
        {
            var q = CanvasAt(u0 + (-span - u0) * i / stepsA);      // 沿曲线先拖到负端
            UpdateSelectionGestureForTest(q.X, q.Y);
            SettleFrames(1);
            VidFrames();
        }
        for (int i = 1; i <= stepsB; i++)
        {
            var q = CanvasAt(-span + 2f * span * i / stepsB);     // 再从负端一路拖到正端：整条描满
            UpdateSelectionGestureForTest(q.X, q.Y);
            SettleFrames(1);
            VidFrames();
        }
        VidFrames(4);
        EndSelectionGestureForTest();
        SettleFrames(40);
        VidFrames(10);
        Console.WriteLine($"  [视频帧] H 抛物线演示拖 P 描弧：{_vidN} 帧 → {dir}");
    }

    /// <summary>视频 G（2026-12-23 第五轮）：双曲线 = 焦点手柄控 c（a 钉住）、渐近线手柄控倾角 θ（a 钉住），P 仍归焦点三角形。</summary>
    private void ConicVideoHyperbolaControls(string dir)
    {
        var h = PanelNewPilot(PilotKind.Hyperbola);
        VidScene(h, s => { s.SetShowAxes(true); s.SetShowAsymptotes(true); s.SetHyperbolaFocusTriangle(true); ConicPanel.LayoutRevision++; });
        VidBegin(dir, VidRegion(h, 230f, 190f, 240f));
        VidFrames(8);
        VidDragAxis(h, ShapeHandle.ConicFocus, 46f, 0f, 22);          // 焦点外拖：c 变大，曲线变扁
        VidDragAxis(h, ShapeHandle.ConicAsymptote, 44f, 0f, 22);      // 渐近线手柄右拖：θ 变小
        VidDragAxis(h, ShapeHandle.ConicAsymptote, -38f, -54f, 22);   // 往上提：θ 变大、变陡
        VidDragAxis(h, ShapeHandle.FocusPoint, -20f, 34f, 18);        // P 只沿曲线走，不改参数
        VidFrames(8);
        Console.WriteLine($"  [视频帧] G 双曲线焦点 c + 渐近线角 θ：{_vidN} 帧 → {dir}");
    }

    /// <summary>`--conicvideo &lt;dir&gt;` 入口：A 椭圆演示拖 P 描弧 / B 椭圆 a·b 手柄 / C 双曲线手柄 / D 椭圆焦点 c 手柄 / E 网格格距手柄。</summary>
    private void ShapeConicVideo(string dir)
    {
        Directory.CreateDirectory(dir);
        PassMode = PassThroughMode.LayeredTransparent;
        PassThrough = false;
        BoardOn = true;
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        Tool = Tool.Marquee;
        ConicVideoEllipseDemo(Path.Combine(dir, "A-ellipse-demo-drag-p"));
        ConicVideoEllipseAxes(Path.Combine(dir, "B-ellipse-axes"));
        ConicVideoHyperbolaAxes(Path.Combine(dir, "C-hyperbola-axes"));
        ConicVideoEllipseFocus(Path.Combine(dir, "D-ellipse-focus"));
        ConicVideoEllipseGridStep(Path.Combine(dir, "E-ellipse-grid-step"));
        ConicVideoParabolaControls(Path.Combine(dir, "F-parabola-controls"));
        ConicVideoHyperbolaControls(Path.Combine(dir, "G-hyperbola-controls"));
        ConicVideoParabolaDemo(Path.Combine(dir, "H-parabola-demo-drag-p"));
        _quit = true;
    }

    /// <summary>竖直焦点椭圆（纵向半轴更长，rx=110 ry=300）：竖直态取景用。</summary>
    private Stroke PanelVerticalEllipse()
    {
        var s = PanelNewPilot(PilotKind.FocusEllipse);
        var c = s.ShapeCenterLocal;
        s.SetEnd(c.X + 110f, c.Y + 300f);
        return s;
    }

/// <summary>双曲线拖 a/b 手柄：读回曲线自己的实/虚半轴、可见参数范围 tMax、渐近线框是否罩住曲线。</summary>
    private static void PanelCheckHyperbolaShape(string tag, Stroke s, float wantReal, float wantImag, float t0,
                                                 Action<bool, string> check)
    {
        float a = s.HyperbolaRealLocal(), b = s.HyperbolaImagLocal();
        float t = s.HyperbolaTMaxLocal();
        float ca = s.HyperbolaCurveALocal(), cb = s.HyperbolaCurveBLocal();
        var o = s.CurvePointLocal(0);
        var p1 = s.CurvePointLocal(1);
        float fa = MathF.Abs(p1.X - o.X), fb = MathF.Abs(p1.Y - o.Y);
        float ch = MathF.Cosh(t);
        check(MathF.Abs(a - wantReal) < 0.6f && MathF.Abs(b - wantImag) < 0.6f,
              $"{tag} 实/虚半轴 = {a:F1}/{b:F1}，应≈ {wantReal:F1}/{wantImag:F1}");
        check(MathF.Abs(t - t0) < 0.01f, $"{tag} 可见范围 t={t:F3} 应保持 {t0:F3}（一上手不能跳长）");
        check(fa + 0.5f >= ca * ch && fb + 0.5f >= cb * ch,
              $"{tag} 渐近线框 {fa:F0}×{fb:F0} 要罩住曲线端点 {ca * ch:F0}×{cb * ch:F0}");
        check(MathF.Abs(fb / fa - cb / ca) < 1e-2f, $"{tag} 渐近线斜率 {fb / fa:F3} 与曲线 {cb / ca:F3} 一致");
    }

    /// <summary>把当前幽灵预览点（VertexPreviewPoints）装成一条临时 Stroke，供几何断言用。</summary>
    private Stroke PanelGhostStroke(out bool ok)
    {
        var pv = VertexPreviewPoints;
        if (pv == null || pv.Count < 3) { ok = false; return null; }
        var t = new Stroke { Tool = Tool.Hyperbola, Kind = StrokeKind.Hyperbola, Width = 4f };
        for (int i = 0; i < pv.Count; i++) t.AddPoint(pv[i].X, pv[i].Y, 1f, 0);
        ok = true;
        return t;
    }

    /// <summary>
    /// 2026-12-23 第二轮实机回归（双曲线）："长轴、短轴一拖，图像就完全不配套"。
    /// 拖实轴（右/上顶点）与虚轴（虚轴端点）手柄：拖动中幽灵 + 松手后模型都必须
    ///   ① 实/虚半轴按手柄走、另一条不动；② 可见参数范围 t 不跳（同比例伸缩）；
    ///   ③ 渐近线框同斜率放大到罩得住曲线端点（以前框=半轴，曲线从虚线尽头伸出去）。
    /// </summary>
    private (int pass, int fail) PanelHyperbolaDragTests()
    {
        int pass = 0, fail = 0;
        void Check(bool ok, string msg) { if (ok) pass++; else { fail++; Console.WriteLine("      ✗ " + msg); } }

        void Case(string tag, CurveAxis axis, ShapeHandle handle, float dx, float dy, float wantReal, float wantImag)
        {
            var h = PanelNewPilot(PilotKind.Hyperbola);
            if (axis == CurveAxis.TransverseY) h.SetHyperbolaAxis(CurveAxis.TransverseY);
            PanelSelect(h);
            float t0 = h.HyperbolaTMaxLocal();
            var p0 = SelectionHandles.ShapeHandleCanvasPosition(h, handle);
            bool took = SelectionGestureForTest(p0.X, p0.Y);
            Check(took, $"{tag}：按在手柄 ({p0.X:F0},{p0.Y:F0}) 上能抓起拖动");
            UpdateSelectionGestureForTest(p0.X + dx, p0.Y + dy);
            SettleFrames(2);
            var g = PanelGhostStroke(out bool gok);
            Check(gok, $"{tag}：拖动中应有幽灵预览");
            if (gok) PanelCheckHyperbolaShape(tag + "·拖动中", g, wantReal, wantImag, t0, Check);
            EndSelectionGestureForTest();
            SettleFrames(4);
            PanelCheckHyperbolaShape(tag + "·松手后", h, wantReal, wantImag, t0, Check);
        }

        Case("横向拖实轴", CurveAxis.TransverseX, ShapeHandle.AxisRight, 120f, 0f, 268.9f, 103.1f);
        Case("横向拖虚轴", CurveAxis.TransverseX, ShapeHandle.AxisTop, 0f, -70f, 148.9f, 173.1f);
        Case("纵向拖实轴", CurveAxis.TransverseY, ShapeHandle.AxisRight, 0f, -100f, 203.1f, 148.9f);
        Case("纵向拖虚轴", CurveAxis.TransverseY, ShapeHandle.AxisTop, 80f, 0f, 103.1f, 228.9f);
        return (pass, fail);
    }

    /// <summary>
    /// 2026-12-23 第三轮（椭圆演示拖 P → "亲手描椭圆"）：
    /// 起手椭圆空白（摘出内容层、描弧跨度 0、幽灵点表照模型复制）、随拖动弧区间跟着扩、
    /// 往回拖不擦掉已描的弧、跨 ±π 不断线、绕满一圈到 2π、选中框不塌、松手回内容层且收起描弧。
    /// </summary>
    private (int pass, int fail) PanelEllipseDemoDragTests()
    {
        int pass = 0, fail = 0;
        void Check(bool ok, string msg) { if (ok) pass++; else { fail++; Console.WriteLine("      ✗ " + msg); } }
        var e = PanelNewPilot(PilotKind.FocusEllipse);
        PanelSelect(e);
        e.SetShowAxes(true);
        EnterConicDemo(e);
        e.ConicDemoPlaying = false;
        SettleFrames(30);
        var f0 = LiveSelectionFrame.CanvasAabb;
        float u0 = e.ConicDemoParam;
        var o = new Vector2(e.Points[0].X, e.Points[0].Y);
        float rx = e.Points[1].X - o.X, ry = e.Points[1].Y - o.Y;
        var p0 = ConicDemo.PointLocal(e);
        float th0 = MathF.Atan2((p0.Y - o.Y) / ry, (p0.X - o.X) / rx);
        var ph = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.FocusPoint);
        bool took = SelectionGestureForTest(ph.X, ph.Y);
        SettleFrames(2);
        Check(took, "演示态按在 P 上能起拖");
        Check(IsContentDetached(e), "起手：对象摘出内容层（椭圆本体先空着，改由幽灵画描弧）");
        Check(e.ConicDemoTracing && MathF.Abs(e.ConicDemoTraceHi - e.ConicDemoTraceLo) < 1e-4f,
              $"起手：描弧跨度 0（椭圆空白）[{e.ConicDemoTraceLo:F2},{e.ConicDemoTraceHi:F2}]");
        Check(VertexPreviewStroke == e && VertexPreviewPoints != null && VertexPreviewPoints.Count >= 2
              && MathF.Abs(VertexPreviewPoints[0].X - o.X) < 0.01f
              && MathF.Abs(VertexPreviewPoints[1].X - e.Points[1].X) < 0.01f,
              "幽灵点表照模型复制（不再是全 0，弧/焦点/坐标轴都按它算）");
        // ① 沿椭圆拖约 1.6 rad
        int steps = 24;
        for (int i = 1; i <= steps; i++)
        {
            float th = th0 + 1.6f * i / steps;
            UpdateSelectionGestureForTest(o.X + rx * MathF.Cos(th), o.Y + ry * MathF.Sin(th));
        }
        SettleFrames(3);
        float span1 = e.ConicDemoTraceHi - e.ConicDemoTraceLo;
        Check(MathF.Abs(span1 - 1.6f) < 0.06f, $"拖约 1/4 圈：描弧跨度≈1.60 rad（实际 {span1:F2}）");
        Check(MathF.Abs(e.ConicDemoParam - u0) > 0.05f, $"演示参数实时跟随：{u0:F2} → {e.ConicDemoParam:F2}");
        var f1 = LiveSelectionFrame.CanvasAabb;
        Check(MathF.Abs(f1.MinX - f0.MinX) < 0.5f && MathF.Abs(f1.MaxY - f0.MaxY) < 0.5f
              && f1.MaxX - f1.MinX > 100f,
              $"拖 P 中途选中框不塌：({f1.MinX:F0},{f1.MinY:F0})..({f1.MaxX:F0},{f1.MaxY:F0})");
        Check(VertexReadout == VertexReadoutKind.None, $"拖 P 不冒几何读数胶囊（当前 {VertexReadout}）");
        // ② 往回拖一点：已经描出来的弧不许消失（只扩不缩）
        UpdateSelectionGestureForTest(o.X + rx * MathF.Cos(th0 + 1.2f), o.Y + ry * MathF.Sin(th0 + 1.2f));
        SettleFrames(2);
        float spanBack = e.ConicDemoTraceHi - e.ConicDemoTraceLo;
        Check(MathF.Abs(spanBack - span1) < 0.03f, $"往回拖不擦已描弧：{span1:F2} → {spanBack:F2}");
        // ③ 从 th0+1.2 继续绕到 th0+2π+0.1（跨 ±π 折回）
        steps = 60;
        for (int i = 1; i <= steps; i++)
        {
            float th = th0 + 1.2f + (MathF.Tau - 1.1f) * i / steps;
            UpdateSelectionGestureForTest(o.X + rx * MathF.Cos(th), o.Y + ry * MathF.Sin(th));
        }
        SettleFrames(3);
        float span2 = e.ConicDemoTraceHi - e.ConicDemoTraceLo;
        Check(span2 >= MathF.Tau - 2e-3f, $"绕满一圈：描弧跨度到 2π（{span2:F3}）→ 整圈椭圆描完");
        EndSelectionGestureForTest();
        SettleFrames(30);
        Check(e.ConicDemoOn && Doc.Selected.Count == 1 && !IsContentDetached(e), "松手：仍在演示态、对象回内容层");
        Check(!e.ConicDemoTracing, "松手：描弧状态收起（内容层重烘整圈）");
        var f2 = LiveSelectionFrame.CanvasAabb;
        Check(MathF.Abs(f2.MinX - f0.MinX) < 0.5f && MathF.Abs(f2.MaxY - f0.MaxY) < 0.5f, "松手后选中框回到原位");
        return (pass, fail);
    }

    /// <summary>
    /// 2026-12-23 第三轮：「椭圆有 a、b、c 三个参数，焦点也算特殊点」——拖焦点改 c：
    /// a 钉住、b = √(a²−c²) 跟着变；横 / 竖 / 正圆三种起点都成立；夹取到最小短轴不炸；
    /// 读数报 c；撤销一步；松手回内容层。
    /// </summary>
    private (int pass, int fail) PanelEllipseFocusDragTests()
    {
        int pass = 0, fail = 0;
        void Check(bool ok, string msg) { if (ok) pass++; else { fail++; Console.WriteLine("      ✗ " + msg); } }

        var e = PanelNewPilot(PilotKind.FocusEllipse);
        var c0 = e.ShapeCenterLocal;
        e.SetEnd(c0.X + 300f, c0.Y + 140f);          // 起始 a=300, b=140, c=√(300²−140²)=265.33
        PanelSelect(e);
        var f2 = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.ConicFocus);
        float fExpect = MathF.Sqrt(300f * 300f - 140f * 140f);
        Check(MathF.Abs(f2.X - (c0.X + fExpect)) < 0.5f && MathF.Abs(f2.Y - c0.Y) < 0.5f,
              $"焦点手柄落在长轴正方向焦点 F₂：({f2.X:F1},{f2.Y:F1}) 应≈({c0.X + fExpect:F1},{c0.Y:F1})");

        // ① 横向往外拖 +24：c 变大、a 不变、b 变短
        bool took = SelectionGestureForTest(f2.X, f2.Y);
        Check(took, "焦点手柄能抓起");
        UpdateSelectionGestureForTest(f2.X + 24f, f2.Y + 9f);   // 带一点纵向偏移：焦点只取沿长轴的分量
        SettleFrames(3);
        float c1 = MathF.Sqrt(MathF.Max(0f, 300f * 300f - 140f * 140f));
        float bWant = MathF.Sqrt(300f * 300f - (fExpect + 24f) * (fExpect + 24f));
        Check(VertexReadout == VertexReadoutKind.EllipseC && MathF.Abs(VertexReadoutValue - (fExpect + 24f)) < 0.6f,
              $"拖焦点读数报 c：{VertexReadout} = {(VertexReadout == VertexReadoutKind.EllipseC ? VertexReadoutValue : float.NaN):F1}（应≈{fExpect + 24f:F1}）");
        Check(VertexPreviewStroke == e && VertexPreviewPoints != null && VertexPreviewPoints.Count >= 2
              && MathF.Abs((VertexPreviewPoints[1].X - VertexPreviewPoints[0].X) - 300f) < 0.05f
              && MathF.Abs((VertexPreviewPoints[1].Y - VertexPreviewPoints[0].Y) - bWant) < 0.6f,
              $"拖动中预览：a 钉住 300、b→{bWant:F1}（y 忽略不跑偏）");
        EndSelectionGestureForTest();
        SettleFrames(6);
        float a1 = e.SemiAxisALocal, b1 = e.SemiAxisBLocal;
        var (rf1, rf2) = e.ConicEllipseFociLocal();
        Check(MathF.Abs(a1 - 300f) < 0.3f && MathF.Abs(b1 - bWant) < 0.8f,
              $"松手后：a={a1:F1}（应 300）、b={b1:F1}（应≈{bWant:F1}）");
        Check(MathF.Abs(MathF.Abs(rf2.X - rf1.X) * 0.5f - (fExpect + 24f)) < 0.7f,
              $"松手后焦点在 x 轴上离中心 c={(MathF.Abs(rf2.X - rf1.X) * 0.5f):F1}（应≈{fExpect + 24f:F1}）");

        // ② 往中心方向拖回 −120：c 变小、b 变长（不会翻面，仍横向长轴）
        var f2b = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.ConicFocus);
        SelectionGestureForTest(f2b.X, f2b.Y);
        UpdateSelectionGestureForTest(f2b.X - 120f, f2b.Y);
        SettleFrames(3);
        EndSelectionGestureForTest();
        SettleFrames(6);
        float cWant2 = MathF.Abs(fExpect + 24f - 120f);
        float bWant2 = MathF.Sqrt(300f * 300f - cWant2 * cWant2);
        Check(MathF.Abs(e.SemiAxisALocal - 300f) < 0.3f && MathF.Abs(e.SemiAxisBLocal - bWant2) < 1f,
              $"往里拖 −120：a 仍 300、b→{e.SemiAxisBLocal:F1}（应≈{bWant2:F1}）");

        // ③ 拖到远超中心：夹到最小短轴，不炸（不出 NaN / 负 b）
        var f2c = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.ConicFocus);
        SelectionGestureForTest(f2c.X, f2c.Y);
        UpdateSelectionGestureForTest(f2c.X + 5000f, f2c.Y);
        SettleFrames(2);
        EndSelectionGestureForTest();
        SettleFrames(6);
        Check(e.SemiAxisALocal > 0f && e.SemiAxisBLocal > 0f && !float.IsNaN(e.SemiAxisBLocal)
              && e.SemiAxisALocal <= 300.01f && e.SemiAxisBLocal >= ShapeMinAxisLogical * DpiScale - 0.1f,
              $"拖到极限：a={e.SemiAxisALocal:F1} b={e.SemiAxisBLocal:F1}（夹在最小短轴，不炸）");

        // ④ 竖直椭圆：焦点在 y 轴上，拖它改 c；b（长半轴）不动、a（短半轴）变
        var v = PanelNewPilot(PilotKind.FocusEllipse);
        var vc = v.ShapeCenterLocal;
        v.SetEnd(vc.X + 110f, vc.Y + 300f);
        PanelSelect(v);
        var vf = SelectionHandles.ShapeHandleCanvasPosition(v, ShapeHandle.ConicFocus);
        Check(vf.Y > vc.Y + 1f && MathF.Abs(vf.X - vc.X) < 0.5f,
              $"竖直椭圆：焦点手柄在下方焦点 ({vf.X:F1},{vf.Y:F1})");
        SelectionGestureForTest(vf.X, vf.Y);
        UpdateSelectionGestureForTest(vf.X, vf.Y - 60f);       // 往上拖回中心方向 60：c 变小、a 变长
        SettleFrames(2);
        EndSelectionGestureForTest();
        SettleFrames(6);
        float cv0 = MathF.Sqrt(300f * 300f - 110f * 110f);
        float aWantV = MathF.Sqrt(300f * 300f - (cv0 - 60f) * (cv0 - 60f));
        Check(MathF.Abs(v.SemiAxisBLocal - 300f) < 0.3f && MathF.Abs(v.SemiAxisALocal - aWantV) < 1f,
              $"竖直拖焦点 −60：b 仍 300、a→{v.SemiAxisALocal:F1}（应≈{aWantV:F1}）");

        // ⑤ 正圆起手：焦点在圆心；往右拖 → 沿横向变扁（a 仍 200、b 变短）
        var cc = PanelNewPilot(PilotKind.FocusEllipse);
        var cc0 = cc.ShapeCenterLocal;
        cc.SetEnd(cc0.X + 200f, cc0.Y + 200f);
        PanelSelect(cc);
        var cf = SelectionHandles.ShapeHandleCanvasPosition(cc, ShapeHandle.ConicFocus);
        Check(MathF.Abs(cf.X - cc0.X) < 0.5f && MathF.Abs(cf.Y - cc0.Y) < 0.5f, "正圆：焦点手柄在圆心");
        SelectionGestureForTest(cf.X, cf.Y);
        UpdateSelectionGestureForTest(cf.X + 120f, cf.Y);
        SettleFrames(2);
        EndSelectionGestureForTest();
        SettleFrames(6);
        float bCircle = MathF.Sqrt(200f * 200f - 120f * 120f);
        Check(MathF.Abs(cc.SemiAxisALocal - 200f) < 0.3f && MathF.Abs(cc.SemiAxisBLocal - bCircle) < 1f,
              $"正圆拖焦点右移 120：a 仍 200、b→{cc.SemiAxisBLocal:F1}（应≈{bCircle:F1}）");
        Check(Doc.UndoDepth >= 1, $"拖焦点是一步撤销（undo={Doc.UndoDepth}）");
        return (pass, fail);
    }

    /// <summary>
    /// 2026-12-23 第三/四轮：局部坐标系「粗细同曲线、不画刻度、可选网格」+ 网格格距手柄 + 开关坐标系面板不跳。
    /// 轴线只有 x/y 轴 + 两个 V 箭头（4 条 polyline）；网格 = 每 step 一条细实线、不含轴本身、
    /// 落在坐标系范围里；「更多」里勾网格：坐标系没开时顺手把坐标系也打开；
    /// 开网格后坐标系上多一颗「格点」手柄（Vertex3）：拖它改 AxisGridStep（格距），一步撤销。
    /// </summary>
    private (int pass, int fail) PanelAxesGridTests()
    {
        int pass = 0, fail = 0;
        void Check(bool ok, string msg) { if (ok) pass++; else { fail++; Console.WriteLine("      ✗ " + msg); } }
        var e = PanelNewPilot(PilotKind.FocusEllipse);
        e.SetShowAxes(true);
        var ax = ConicAuxGeometry.AxesPolylines(e);
        Check(ax.Count == 4 && ax[0].Count == 2 && ax[2].Count == 2,
              $"轴线只剩 2 条轴 + 2 个箭头（不再画刻度）：{ax.Count} 条");
        Check(ConicAuxGeometry.AxesGridPolylines(e).Count == 0, "没开网格：网格 0 条");
        var hs = new ShapeHandle[8];
        int hnAxesOnly = SelectionHandles.ShapeHandlesOf(e, hs);
        Check(hnAxesOnly == 3 && Array.IndexOf(hs, ShapeHandle.Vertex3, 0, hnAxesOnly) < 0,
              $"只开坐标系没开网格：只有 a/b/焦点 3 颗手柄，不发格点手柄（n={hnAxesOnly}）");
        e.Grid = true;
        e.InvalidateMetrics();
        int hnGrid = SelectionHandles.ShapeHandlesOf(e, hs);
        Check(hnGrid == 4 && hs[3] == ShapeHandle.Vertex3,
              $"开坐标系 + 网格：椭圆多一颗格点手柄 Vertex3（n={hnGrid}）");
        e.FocusTriangle = true;
        e.InvalidateMetrics();
        int hnTri = SelectionHandles.ShapeHandlesOf(e, hs);
        Check(hnTri == 5 && hs[3] == ShapeHandle.FocusPoint && hs[4] == ShapeHandle.Vertex3,
              $"焦点三角形 + 网格：P 与格点两颗都在（n={hnTri}）");
        e.FocusTriangle = false;
        e.InvalidateMetrics();
        var h3 = PanelNewPilot(PilotKind.Hyperbola);
        h3.SetShowAxes(true); h3.Grid = true; h3.InvalidateMetrics();
        int hnH = SelectionHandles.ShapeHandlesOf(h3, hs);
        var p3 = PanelNewPilot(PilotKind.Parabola);
        p3.SetShowAxes(true); p3.Grid = true; p3.InvalidateMetrics();
        int hnP = SelectionHandles.ShapeHandlesOf(p3, hs);
        Check(hnH == 4 && hs[3] == ShapeHandle.Vertex3 && hnP == 2
              && hs[0] == ShapeHandle.Rim && hs[1] == ShapeHandle.Vertex3,
              $"双曲线(a/b/焦点) 开网格多格点手柄；抛物线默认仅 Rim + 格点手柄（双曲线 n={hnH} 抛物线 n={hnP}）");
        p3.SetParabolaShowFocus(true); p3.SetParabolaShowDefinition(true); p3.InvalidateMetrics();
        int hnPFull = SelectionHandles.ShapeHandlesOf(p3, hs);
        Check(hnPFull == 4 && hs[0] == ShapeHandle.Rim && hs[1] == ShapeHandle.ConicFocus
              && hs[2] == ShapeHandle.FocusPoint && hs[3] == ShapeHandle.Vertex3,
              $"抛物线开焦点/定义后 = Rim/焦点/P/格点（n={hnPFull}）");

        // 格点手柄位置 = 原点 + (step, −step)；默认 step = 1 格。
        float unit = ConicAuxGeometry.GridUnitLocal(e);
        float step0 = ConicAuxGeometry.GridStepLocal(e);
        var o0 = ConicAuxGeometry.OriginLocal(e);
        var gh0 = ConicAuxGeometry.GridHandleLocal(e);
        Check(MathF.Abs(step0 - unit) < 0.01f && MathF.Abs(gh0.X - (o0.X + step0)) < 0.01f
              && MathF.Abs(gh0.Y - (o0.Y - step0)) < 0.01f,
              $"格距默认 = 1 格，手柄在第一象限第一格外角（step={step0:F1} unit={unit:F1}）");

        var grid = ConicAuxGeometry.AxesGridPolylines(e);
        var ab = ConicAuxGeometry.AxesBoundsLocal(e);
        bool inside = true, noAxis = true;
        foreach (var ln in grid)
        {
            foreach (var q in ln)
                if (!ab.Inflate(0.5f).Contains(q.X, q.Y)) inside = false;
            // 竖线 x = k·step 或横线 y = k·step（k≠0）：不能贴在轴上
            bool vertical = MathF.Abs(ln[0].X - ln[1].X) < 1e-3f;
            float at = vertical ? ln[0].X - o0.X : ln[0].Y - o0.Y;
            if (MathF.Abs(at) < step0 * 0.5f || MathF.Abs(MathF.Abs(at) - step0) > 0.05f * step0) noAxis = false;
        }
        Check(grid.Count >= 4 && inside && noAxis,
              $"开网格：{grid.Count} 条，全在坐标系范围内、每 step 一条且不含轴（step={step0:F1}）");

        // ---- 拖格点手柄：往内拉 → 格距变小、网格变密；一步撤销；往外拉夹到上限 ----
        PanelSelect(e);
        int gridBefore = ConicAuxGeometry.AxesGridPolylines(e).Count;
        var hp = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.Vertex3);
        var targetLocal = new Vector2(o0.X + 60f, o0.Y - 60f);
        var targetCanvas = Vector2.Transform(targetLocal, e.Transform);
        bool tookGrid = SelectionGestureForTest(hp.X, hp.Y);
        UpdateSelectionGestureForTest(targetCanvas.X, targetCanvas.Y);
        float previewStep = VertexPreviewGridStep;
        bool readGrid = VertexReadout == VertexReadoutKind.GridStep;
        var ghostGrid = VertexPreviewStroke;
        EndSelectionGestureForTest();
        SettleFrames(40);
        int gridAfter = ConicAuxGeometry.AxesGridPolylines(e).Count;
        Check(tookGrid && MathF.Abs(previewStep - 60f) < 1.0f && readGrid,
              $"拖格点往内：预览格距 60、读数报格距（took={tookGrid} preview={previewStep:F1} read={VertexReadout}）");
        Check(ghostGrid != null && MathF.Abs(ghostGrid.AxisGridStep - 60f) < 1.0f,
              $"拖动中幽灵几何同步用新格距（ghost step={ghostGrid?.AxisGridStep:F1}）");
        Check(MathF.Abs(e.AxisGridStep - 60f) < 1.0f && gridAfter > gridBefore + 4 && Doc.UndoDepth == 1,
              $"松手提交：格距 60、网格变密（{gridBefore}→{gridAfter} 条）、一步撤销（undo={Doc.UndoDepth}）");
        // 手柄位置跟着变小
        var gh1 = ConicAuxGeometry.GridHandleLocal(e);
        Check(MathF.Abs(gh1.X - (o0.X + e.AxisGridStep)) < 0.5f && MathF.Abs(gh1.Y - (o0.Y - e.AxisGridStep)) < 0.5f,
              $"格点手柄跟到新位置（step={e.AxisGridStep:F1}）");
        Doc.Undo();
        SettleFrames(30);
        Check(e.AxisGridStep == 0f && ConicAuxGeometry.AxesGridPolylines(e).Count == gridBefore,
              $"撤销：格距回到自动、网格恢复（step={e.AxisGridStep:F1}）");
        // 往外拉到底 → 夹到上限，不会把网格拉没
        var hp2 = SelectionHandles.ShapeHandleCanvasPosition(e, ShapeHandle.Vertex3);
        var farLocal = new Vector2(o0.X + 5000f, o0.Y - 5000f);
        var farCanvas = Vector2.Transform(farLocal, e.Transform);
        SelectionGestureForTest(hp2.X, hp2.Y);
        UpdateSelectionGestureForTest(farCanvas.X, farCanvas.Y);
        float prevFar = VertexPreviewGridStep;
        EndSelectionGestureForTest();
        SettleFrames(30);
        float maxStep = ConicAuxGeometry.GridMaxStepLocal(e);
        int gridCoarse = ConicAuxGeometry.AxesGridPolylines(e).Count;
        Check(MathF.Abs(prevFar - maxStep) < 0.5f && MathF.Abs(e.AxisGridStep - maxStep) < 0.5f
              && gridCoarse >= 4 && maxStep > unit,
              $"往外拉：格距夹在上限 {maxStep:F1}、网格仍可见（{gridCoarse} 条）");

        // ---- 开关坐标系：面板卡片不往上顶 / 往下挤 ----
        var e3 = PanelNewPilot(PilotKind.FocusEllipse);
        PanelSelect(e3);
        bool ClickItem(ContextItemId id)
        {
            var Lc = UnifiedPanelLayoutNow();
            int i = UnifiedShapePanel.FindItem(Lc, id);
            if (i < 0) return false;
            var rc = Lc.Rects[i];
            bool tk = SelectionGestureForTest((rc.MinX + rc.MaxX) * 0.5f, (rc.MinY + rc.MaxY) * 0.5f);
            EndSelectionGestureForTest();
            return tk;
        }
        bool Near(RectF a, RectF b)
            => MathF.Abs(a.MinX - b.MinX) < 0.5f && MathF.Abs(a.MinY - b.MinY) < 0.5f
               && MathF.Abs(a.MaxX - b.MaxX) < 0.5f && MathF.Abs(a.MaxY - b.MaxY) < 0.5f;
        var cardOff = UnifiedPanelLayoutNow().Card;
        bool onTook = ClickItem(ContextItemId.Axes);
        SettleFrames(20);
        bool axesAfterOn = e3.ShowAxes;
        var cardOn = UnifiedPanelLayoutNow().Card;
        bool offTook = ClickItem(ContextItemId.Axes);
        SettleFrames(20);
        var cardOff2 = UnifiedPanelLayoutNow().Card;
        Check(onTook && axesAfterOn && offTook && !e3.ShowAxes && Near(cardOff, cardOn) && Near(cardOn, cardOff2),
              $"开关坐标系：面板卡片原地不动（on={onTook}/{axesAfterOn} off={offTook} {cardOff.MinX:F1},{cardOff.MinY:F1} → {cardOn.MinX:F1},{cardOn.MinY:F1} → {cardOff2.MinX:F1},{cardOff2.MinY:F1}）");

        // 「更多」里勾网格：坐标系没开 → 顺手把坐标系打开 + 网格开；再点一下 → 网格关
        var e2 = PanelNewPilot(PilotKind.FocusEllipse);
        PanelSelect(e2);
        PanelOpenMore();
        bool took = PanelClickMoreRow(ContextItemId.AxesGrid);
        Check(took && e2.ShowAxes && e2.Grid && UnifiedShapePanel.IsToggleOn(e2, ContextItemId.AxesGrid),
              $"点「网格」：坐标系没开时顺手打开坐标系（axes={e2.ShowAxes} grid={e2.Grid}）");
        // 第一下点完「更多」弹层保持打开（可连点），不用再点开（再点一次是把弹层关掉）。
        PanelClickMoreRow(ContextItemId.AxesGrid);
        Check(e2.ShowAxes && !e2.Grid && !UnifiedShapePanel.IsToggleOn(e2, ContextItemId.AxesGrid),
              $"再点一次「网格」：网格关、坐标系保留（axes={e2.ShowAxes} grid={e2.Grid}）");
        Doc.Undo();      // 撤掉"关网格"，回到网格开
        SettleFrames(4);
        Check(e2.Grid, "撤销：网格回到开");
        Doc.Undo();      // 撤掉"开网格"
        SettleFrames(4);
        Check(!e2.Grid && e2.ShowAxes, "再撤销：网格回到关（坐标系还在）");

        // 回归（用户实机）：椭圆 → 坐标系 → 演示定义 → 更多 → 焦点三角形。
        // 演示中焦点三角形是"演示自带"（灰勾 · 演示，静态字段关）；点一下应勾成常驻（蓝勾），
        // 演示不退出、选中不丢、1 步撤销；退出演示后保持勾选，不用自己退出去重新选。
        var e4 = PanelNewPilot(PilotKind.FocusEllipse);
        PanelSelect(e4);
        bool ax4 = ClickItem(ContextItemId.Axes); SettleFrames(8);
        bool demo4 = ClickItem(ContextItemId.Demo); SettleFrames(8);
        bool more4 = PanelOpenMore(); SettleFrames(8);
        var Lm = UnifiedPanelLayoutNow();
        int u0 = Doc.UndoDepth;
        int ftRow = -1;
        for (int i = 0; i < Lm.MoreCount; i++) if (Lm.MoreIds[i] == ContextItemId.FocusTriangle) ftRow = i;
        Check(ax4 && e4.ShowAxes && demo4 && e4.ConicDemoOn && more4 && ftRow >= 0
              && UnifiedShapePanel.IsForcedOnByDemo(e4, ContextItemId.FocusTriangle)
              && UnifiedShapePanel.DisplayOn(e4, ContextItemId.FocusTriangle)
              && !UnifiedShapePanel.IsToggleOn(e4, ContextItemId.FocusTriangle) && Doc.UndoDepth == u0,
              $"演示中·椭圆焦点三角形初始：灰勾（演示自带、静态未选） axes={e4.ShowAxes} demo={e4.ConicDemoOn} more={more4} row={ftRow} display={UnifiedShapePanel.DisplayOn(e4, ContextItemId.FocusTriangle)} static={UnifiedShapePanel.IsToggleOn(e4, ContextItemId.FocusTriangle)}");

        bool pin1 = PanelClickMoreRow(ContextItemId.FocusTriangle); SettleFrames(10);
        Check(pin1 && e4.ConicDemoOn && e4.ShowAxes && e4.FocusTriangle
              && UnifiedShapePanel.IsToggleOn(e4, ContextItemId.FocusTriangle)
              && UnifiedShapePanel.DisplayOn(e4, ContextItemId.FocusTriangle)
              && UnifiedPanelActive && Doc.Selected.Count == 1 && ReferenceEquals(ConicPanel.Owner, e4)
              && ConicPanel.MoreOpen && Doc.UndoDepth == u0 + 1,
              $"演示中·点椭圆焦点三角形：勾成常驻（蓝勾）、演示与选中保留、弹层不关、1 步撤销 took={pin1} demo={e4.ConicDemoOn} static={e4.FocusTriangle} active={UnifiedPanelActive} sel={Doc.Selected.Count} more={ConicPanel.MoreOpen} undo={Doc.UndoDepth}");

        bool pin2 = PanelClickMoreRow(ContextItemId.FocusTriangle); SettleFrames(10);
        Check(pin2 && e4.ConicDemoOn && !e4.FocusTriangle
              && !UnifiedShapePanel.IsToggleOn(e4, ContextItemId.FocusTriangle)
              && UnifiedShapePanel.DisplayOn(e4, ContextItemId.FocusTriangle)
              && UnifiedPanelActive && Doc.Selected.Count == 1 && Doc.UndoDepth == u0 + 2,
              $"演示中·再点一次：取消常驻（静态关），演示期间仍显示、演示不退出、选中不丢 took={pin2} demo={e4.ConicDemoOn} static={e4.FocusTriangle} display={UnifiedShapePanel.DisplayOn(e4, ContextItemId.FocusTriangle)} sel={Doc.Selected.Count} undo={Doc.UndoDepth}");

        bool pin3 = PanelClickMoreRow(ContextItemId.FocusTriangle); SettleFrames(10);
        bool exit4 = ClickItem(ContextItemId.Demo); SettleFrames(12);
        Check(pin3 && exit4 && !e4.ConicDemoOn && e4.ShowAxes && e4.FocusTriangle
              && !UnifiedShapePanel.IsForcedOnByDemo(e4, ContextItemId.FocusTriangle)
              && UnifiedShapePanel.IsToggleOn(e4, ContextItemId.FocusTriangle)
              && UnifiedPanelActive && Doc.Selected.Count == 1 && Doc.UndoDepth == u0 + 3,
              $"退出演示后：焦点三角形保持常驻选中（不用再手动重选） pin3={pin3} exit={exit4} demo={e4.ConicDemoOn} static={e4.FocusTriangle} active={UnifiedPanelActive} sel={Doc.Selected.Count} undo={Doc.UndoDepth}");

        // 回归（用户实机）：统一面板右侧通用区「⋯」点了没反应——菜单状态开了，但统一面板分支没有调 DrawSelectionMenu。
        var e5 = PanelNewPilot(PilotKind.FocusEllipse);
        PanelSelect(e5);
        bool m5 = PanelOpenMore(); SettleFrames(6);
        bool g5 = ClickItem(ContextItemId.GenericMore); SettleFrames(10);
        var menu5 = SelectionMenuRectNow();
        int rows5 = SelectionMenuRowsNow;
        var card5 = UnifiedPanelLayoutNow().Card;
        bool menuNearCard = !menu5.IsEmpty
            && (menu5.MinY - card5.MaxY <= 40f || card5.MinY - menu5.MaxY <= 40f)
            && menu5.MinX < card5.MaxX && menu5.MaxX > card5.MinX;
        Check(g5 && SelMoreMenuOpen && !ConicPanel.MoreOpen && !menu5.IsEmpty
              && rows5 == SelectionHandles.MoreBarOrder(SelBarSurface.Shape).Length && menuNearCard,
              $"点右侧「⋯」：菜单打开且矩形有效、数学弹层收起 took={g5} open={SelMoreMenuOpen} more={ConicPanel.MoreOpen} rows={rows5} menu=({menu5.MinX:F0},{menu5.MinY:F0},{menu5.MaxX:F0},{menu5.MaxY:F0}) cardY={card5.MinY:F0}..{card5.MaxY:F0}");

        bool g5b = ClickItem(ContextItemId.GenericMore); SettleFrames(8);
        Check(g5b && !SelMoreMenuOpen && SelectionMenuRectNow().IsEmpty,
              $"再点右侧「⋯」：菜单收起 took={g5b} open={SelMoreMenuOpen} menu={!SelectionMenuRectNow().IsEmpty}");

        bool g5c = ClickItem(ContextItemId.GenericMore); SettleFrames(8);
        bool m5b = ClickItem(ContextItemId.MoreMath); SettleFrames(8);
        Check(g5c && m5b && !SelMoreMenuOpen && ConicPanel.MoreOpen,
              $"开着「⋯」菜单点数学区「更多」：互斥切换（⋯关、数学更多开） g={g5c} m={m5b} menu={SelMoreMenuOpen} more={ConicPanel.MoreOpen}");

        bool g5d = ClickItem(ContextItemId.GenericMore); SettleFrames(8);
        var menuLock = SelectionMenuRectNow();
        var orderLock = SelectionHandles.MoreBarOrder(BarSurfaceNow);
        int lockRow = Array.IndexOf(orderLock, SelBarButton.Lock);
        bool locked5 = false;
        if (lockRow >= 0 && !menuLock.IsEmpty)
        {
            var lr = SelectionHandles.BarMenuRowRectIn(menuLock, lockRow, FurnitureDpi);
            locked5 = SelectionGestureForTest((lr.MinX + lr.MaxX) * 0.5f, (lr.MinY + lr.MaxY) * 0.5f);
            EndSelectionGestureForTest();
            SettleFrames(8);
        }
        Check(g5d && locked5 && e5.Locked && !SelMoreMenuOpen,
              $"点「⋯」菜单里的「锁定」行：真的锁住并收起菜单 g={g5d} lockedClick={locked5} locked={e5.Locked} menu={SelMoreMenuOpen}");
        return (pass, fail);
    }
}
