// [职责] 统一架构收口·阶段 D E2E：正弦型 y = A sin(ωx + φ) + B 默认绘制 / 双参数手柄 / 溢出开关 / 五点作图演示回归，及阶段 C/D 终版验收离屏出图。
// [测试] --elemfunctest / --elemfuncshow

using System;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    // ===================== 阶段 D E2E：正弦型全链路回归 =====================
    private (int pass, int fail) ElemFuncStageDWaveTests()
    {
        var c = new ElemCheck();
        CloseSelectionMenu();
        ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
        ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
        Doc.Clear(); Doc.ClearHistory(); Tool = Tool.Marquee;
        float x = _virtualX + 660f, y = _virtualY + 460f;
        SetToolFromUi(Tool.Wave);
        ShapeDragForTest(x, y, x + 480f, y + 200f);
        Tool = Tool.Marquee;
        var w = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        string f0 = w != null ? ElemFuncWave.FormatFormula(w) : "";
        c.Ok("正弦型·Tool.Wave 一笔拖出默认 ShowAxes=true、A=1 ω=1 φ=0 B=0、解析式 y = sin x",
            w != null && w.Tool == Tool.Wave && w.Kind == StrokeKind.Wave && w.ShowAxes
            && !w.ShowAsymptotes && !w.Grid && float.IsNaN(w.FuncParam)
            && ElemNear(ElemFuncWave.EffectiveA(w), 1f, 1e-4f)
            && ElemNear(ElemFuncWave.EffectiveOmega(w), 1f, 1e-4f)
            && ElemNear(ElemFuncWave.EffectivePhi(w), 0f, 1e-4f)
            && ElemNear(ElemFuncWave.EffectiveB(w), 0f, 1e-4f) && f0 == "y = sin x",
            w == null ? "no stroke" : $"tool={w.Tool} kind={w.Kind} axes={w.ShowAxes} asym={w.ShowAsymptotes} grid={w.Grid} f={f0}");
        if (w == null) return c.Done();
        ElemSelect(w);
        var L0 = UnifiedPanelLayoutNow();
        c.Ok("正弦型·默认选中面板：PilotKind.SineWave 单行 [坐标系][▶演示][图像变换][⌄更多]",
            UnifiedPanelActive && L0 != null && L0.Kind == PilotKind.SineWave && !L0.TwoRows
            && UnifiedShapePanel.FindItem(L0, ContextItemId.Axes) == 1
            && UnifiedShapePanel.FindItem(L0, ContextItemId.Demo) == 2
            && UnifiedShapePanel.FindItem(L0, ContextItemId.FuncTransform) == 3
            && UnifiedShapePanel.FindItem(L0, ContextItemId.MoreMath) == 4,
            L0 == null ? "layout null" : $"active={UnifiedPanelActive} kind={L0.Kind} twoRows={L0.TwoRows}");

        // ---- 拖 FuncParam2（平衡/初相点）：改 φ, B ----
        Vector2 phaseTarget = ElemLocalOfMath(w, -MathF.PI / 2f, 1f);
        var dPhase = ElemBatch2PressDrag(w, ShapeHandle.FuncParam2, phaseTarget);
        string phaseReadout = ElemFuncWave.FormatPhaseReadout(dPhase.Value, dPhase.Secondary);
        EndSelectionGestureForTest(); SettleFrames(12);
        string fPhase = ElemFuncWave.FormatFormula(w);
        c.Ok("正弦型·拖 FuncParam2：读数「φ = π/2, B = 1.0」、落盘 φ=π/2 B=1、解析式同步、一步撤销",
            dPhase.Took && dPhase.Dragging && dPhase.SameStroke
            && dPhase.Readout == VertexReadoutKind.FuncWavePhase
            && ElemNear(dPhase.ParamC, MathF.PI / 2f, 0.02f) && ElemNear(dPhase.ParamD, 1f, 0.02f)
            && phaseReadout == "φ = π/2, B = 1.0"
            && ElemNear(w.FuncParamC, MathF.PI / 2f, 0.02f) && ElemNear(w.FuncParamD, 1f, 0.02f)
            && fPhase == "y = sin(x + π/2) + 1" && Doc.UndoDepth == 1,
            $"took={dPhase.Took} read={dPhase.Readout} {phaseReadout} C={w.FuncParamC:F3} D={w.FuncParamD:F2} f={fPhase} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("正弦型·撤销 FuncParam2：φ / B 回 0、解析式回 y = sin x",
            ElemNear(ElemFuncWave.EffectivePhi(w), 0f, 1e-4f)
            && ElemNear(ElemFuncWave.EffectiveB(w), 0f, 1e-4f)
            && ElemFuncWave.FormatFormula(w) == "y = sin x" && Doc.UndoDepth == 0,
            $"C={w.FuncParamC} D={w.FuncParamD} undo={Doc.UndoDepth}");

        // ---- 拖 FuncParam（波峰点）：改 A, ω ----
        Vector2 peakTarget = ElemLocalOfMath(w, MathF.PI / 4f, 2f);
        var dPeak = ElemBatch2PressDrag(w, ShapeHandle.FuncParam, peakTarget);
        string peakReadout = ElemFuncWave.FormatPeakReadout(dPeak.Value, dPeak.Secondary);
        EndSelectionGestureForTest(); SettleFrames(12);
        string fPeak = ElemFuncWave.FormatFormula(w);
        c.Ok("正弦型·拖 FuncParam：读数「A = 2.0, ω = 2.0」、落盘 A=2 ω=2、解析式同步、一步撤销",
            dPeak.Took && dPeak.Dragging && dPeak.SameStroke
            && dPeak.Readout == VertexReadoutKind.FuncWavePeak
            && ElemNear(dPeak.Value, 2f, 0.02f) && ElemNear(dPeak.Secondary, 2f, 0.02f)
            && ElemNear(dPeak.Param, 2f, 0.02f) && ElemNear(dPeak.ParamB, 2f, 0.02f)
            && peakReadout == "A = 2.0, ω = 2.0"
            && ElemNear(w.FuncParam, 2f, 0.02f) && ElemNear(w.FuncParamB, 2f, 0.02f)
            && fPeak == "y = 2sin(2x)" && Doc.UndoDepth == 1,
            $"took={dPeak.Took} read={dPeak.Readout} {peakReadout} A={w.FuncParam:F2} w={w.FuncParamB:F2} f={fPeak} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("正弦型·撤销 FuncParam：A / ω 回 1、解析式回 y = sin x",
            ElemNear(ElemFuncWave.EffectiveA(w), 1f, 1e-4f)
            && ElemNear(ElemFuncWave.EffectiveOmega(w), 1f, 1e-4f)
            && ElemFuncWave.FormatFormula(w) == "y = sin x" && Doc.UndoDepth == 0,
            $"A={w.FuncParam} w={w.FuncParamB} undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncStageDWavePanelDemoTests()
    {
        var c = new ElemCheck();
        var w = ElemBatch2Wave(Tool.Wave, StrokeKind.Wave, 480f, 200f);
        w.ShowAxes = true;
        w.InvalidateMetrics();
        ElemSelect(w);

        // ---- 更多溢出：原图 sin x / 五点标注 / 解析式 / 区间最值 各生效 + 一步撤销 ----
        bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(10);
        var Lm = UnifiedPanelLayoutNow();
        var wantMore = new[]
        {
            (ContextItemId.FuncInverse, "原图 sin x"),
            (ContextItemId.TrigKeyPoints, "五点标注"),
            (ContextItemId.FuncFormula, "解析式"),
            (ContextItemId.AxesGrid, "网格"),
            (ContextItemId.FuncInterval, "区间最值"),
            (ContextItemId.FuncTangent, "切线"),
        };
        bool moreOk = more && ConicPanel.MoreOpen && Lm != null && Lm.MoreCount == 6 && !Lm.MorePopup.IsEmpty;
        for (int i = 0; i < wantMore.Length && moreOk; i++)
            moreOk &= Lm.MoreIds[i] == wantMore[i].Item1
                && UnifiedShapePanel.ToggleLabel(w, wantMore[i].Item1) == wantMore[i].Item2
                && UnifiedShapePanel.KindOf(wantMore[i].Item1) == ContextItemKind.Toggle;
        c.Ok("正弦型·「更多」溢出 6 行顺序与标签：原图 sin x / 五点标注 / 解析式 / 网格 / 区间最值 / 切线",
            moreOk,
            Lm == null ? "layout null" : $"more={more} rows={Lm.MoreCount} open={ConicPanel.MoreOpen}");

        var toggles = new (ContextItemId Id, string Label, Func<Stroke, bool> On)[]
        {
            (ContextItemId.FuncInverse, "原图 sin x", s => s.FuncShowInverse),
            (ContextItemId.TrigKeyPoints, "五点标注", s => s.FocusTriangle),
            (ContextItemId.FuncFormula, "解析式", s => s.FuncShowFormula),
            (ContextItemId.FuncInterval, "区间最值", s => s.FuncShowInterval),
        };
        foreach (var t in toggles)
        {
            if (!ConicPanel.MoreOpen) { ElemClickItem(ContextItemId.MoreMath); SettleFrames(6); }
            bool took = ElemClickMoreRow(t.Id); SettleFrames(10);
            bool on = took && t.On(w) && UnifiedShapePanel.IsToggleOn(w, t.Id)
                && UnifiedShapePanel.DisplayOn(w, t.Id)
                && !UnifiedShapePanel.IsForcedOnByDemo(w, t.Id)
                && ConicPanel.MoreOpen && Doc.UndoDepth == 1;
            Doc.Undo(); ConicPanel.LayoutRevision++; SettleFrames(10);
            bool undone = !t.On(w) && !UnifiedShapePanel.IsToggleOn(w, t.Id)
                && !UnifiedShapePanel.DisplayOn(w, t.Id)
                && Doc.UndoDepth == 0 && Doc.Selected.Count == 1 && UnifiedPanelActive;
            c.Ok($"正弦型·更多→{t.Label}：生效、弹层保持、一步撤销",
                on && undone,
                $"took={took} on={on} off={!t.On(w)} undo={Doc.UndoDepth}");
        }

        // ---- ▶ 五点作图法演示：进入读数与退出干净 ----
        if (ConicPanel.MoreOpen) { ElemClickItem(ContextItemId.MoreMath); SettleFrames(6); }
        bool demo = ElemClickItem(ContextItemId.Demo); SettleFrames(25);
        var Ld = UnifiedPanelLayoutNow();
        var fp = ElemFuncWave.FivePointsLocal(w);
        var samples = ElemFuncDemo.PlotSamplePoints(w);
        bool sampleOk = fp.Count == 5 && samples.Count == 5 && samples[0].IsKey
            && Vector2.Distance(samples[0].Local, fp[0].Local) < 0.01f
            && samples[4].Label == fp[4].Label;
        c.Ok("正弦型·▶ 五点作图法演示：读数「五点作图法」、5 个关键点就绪、原曲线主体隐藏、第二行展示、0 撤销",
            demo && w.ConicDemoOn && w.ConicDemoPlaying && ElemFuncDemo.Supports(w)
            && ElemFuncDemo.Readout(w) == "五点作图法" && sampleOk
            && w.MainCurveHiddenByDemo
            && !w.InkPieces().Exists(pc => !pc.Aux && !pc.Grid && !pc.Axes && pc.Pts.Count > 50)
            && Ld != null && !Ld.ExtraRect.IsEmpty && Doc.UndoDepth == 0
            && UnifiedPanelActive && Doc.Selected.Count == 1,
            $"demo={w.ConicDemoOn} hidden={w.MainCurveHiddenByDemo} read={ElemFuncDemo.Readout(w)} fp={fp.Count} samples={samples.Count} "
            + $"extra={(Ld != null && !Ld.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        bool exit = ElemClickItem(ContextItemId.Demo); SettleFrames(20);
        var Le = UnifiedPanelLayoutNow();
        c.Ok("正弦型·退出五点作图演示：原曲线主体恢复、运行态干净、第二行收起、0 撤销",
            exit && !w.ConicDemoOn && !w.ConicDemoPlaying && !w.MainCurveHiddenByDemo
            && Le != null && Le.ExtraRect.IsEmpty && Doc.UndoDepth == 0 && Doc.Selected.Count == 1,
            $"exit={exit} demo={w.ConicDemoOn} hidden={w.MainCurveHiddenByDemo} extra={(Le != null && !Le.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        return c.Done();
    }

    /// <summary>
    /// 2026-12-25 双曲线实心焦点 E2E：两颗静态焦点是单点实心圆片（非空心环），半径与线宽协调，
    /// 熔墨保留成实心单点笔迹。
    /// </summary>
    private (int pass, int fail) ElemFuncHyperbolaSolidFociTests()
    {
        var c = new ElemCheck();
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var red = new Color4(0.86f, 0.18f, 0.16f, 1f);
        var h = new Stroke
        {
            Tool = Tool.Hyperbola, Kind = StrokeKind.Hyperbola, Color = red, Width = 2f, ShowAxes = true,
        };
        h.AddPoint(cx, cy, 1f, 0);
        h.SetHyperbolaFromAsymptote(cx, cy, cx + 160f, cy + 110f, 8f);
        h.SetHyperbolaThroughPoint(cx + 200f, cy + 80f);
        ElemSelect(h);
        var (f1, f2) = h.HyperbolaFociLocal();
        var pieces = h.InkPieces();
        bool Dot(Vector2 f) => pieces.Exists(p => p.IsDot && p.Pts.Count == 1
            && Vector2.Distance(p.Pts[0], f) < 0.01f);
        bool Ring(Vector2 f) => pieces.Exists(p => !p.IsDot && p.Pts.Count >= 6 && p.Pts.Count <= 12
            && p.Pts.TrueForAll(q => Vector2.Distance(q, f) <= Stroke.FocusDotRadius + 0.01f));
        var melt = h.MeltToInkParts();
        bool MeltDot(Vector2 f) => melt.Exists(m => m.Points.Count == 1
            && Vector2.Distance(new Vector2(m.Points[0].X, m.Points[0].Y), f) < 0.01f
            && m.Width >= h.ConicDotRadius() * 2f - 0.01f);
        float wantR = MathF.Max(2.6f, h.Width * 1.15f);
        c.Ok("双曲线·实心焦点：两颗焦点是单点实心圆片（非空心环）、半径与线宽协调、熔墨保留单点笔迹",
            Dot(f1) && Dot(f2) && !Ring(f1) && !Ring(f2) && MeltDot(f1) && MeltDot(f2)
            && ElemNear(h.ConicDotRadius(), wantR, 0.01f),
            $"f1=({f1.X:F1},{f1.Y:F1}) f2=({f2.X:F1},{f2.Y:F1}) r={h.ConicDotRadius():F2} dots={pieces.FindAll(p => p.IsDot).Count}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncStageDTrigSineCosTests()
    {
        var c = new ElemCheck();
        Doc.Clear(); Doc.ClearHistory(); Tool = Tool.Marquee;
        float x = _virtualX + 660f, y = _virtualY + 560f;
        SetToolFromUi(Tool.Sine);
        ShapeDragForTest(x, y, x + 480f, y + 200f);
        Tool = Tool.Marquee;
        var w = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        if (w == null) { c.Ok("正弦·新建成功", false, "no stroke"); return c.Done(); }
        ElemFuncGeometry.LocalFrame4(w, out var o, out float unit, out float minU, out float maxU,
            out _, out _);
        c.Ok("正弦·Tool.Sine 一笔拖出：默认 ShowAxes、A=1 ω=1、偏右 [-0.5π,2.2π] 含原点与 [0,2π]",
            w.Tool == Tool.Sine && w.Kind == StrokeKind.Sine && w.ShowAxes && !w.ShowAsymptotes
            && ElemNear(ElemFuncGeometry.EffectiveParam(w), 1f, 1e-4f)
            && ElemNear(ElemFuncGeometry.EffectiveParamB(w), 1f, 1e-4f)
            && ElemNear(maxU, 2.2f * MathF.PI, 0.03f)
            && minU <= -0.46f * MathF.PI && minU >= -0.55f * MathF.PI
            && ElemFuncGeometry.FormatFormula(w) == "y = sin x",
            $"axes={w.ShowAxes} minU={minU / MathF.PI:F2}π maxU={maxU / MathF.PI:F2}π f={ElemFuncGeometry.FormatFormula(w)}");
        ElemSelect(w);
        var L0 = UnifiedPanelLayoutNow();
        c.Ok("正弦·面板无 [T▾] 周期下拉：[✕][坐标系][▶演示][图像变换][⌄更多] 10 条",
            UnifiedPanelActive && L0 != null && L0.Kind == PilotKind.TrigWave && L0.ItemCount == 10
            && UnifiedShapePanel.FindItem(L0, ContextItemId.FuncTransform) == 3
            && UnifiedShapePanel.FindItem(L0, ContextItemId.MoreMath) == 4
            && L0.DropdownCount == 0 && L0.DropdownPopup.IsEmpty
            && UnifiedShapePanel.FindItem(L0, ContextItemId.TrigPeriods) < 0
            && UnifiedShapePanel.DropdownItemFor(PilotKind.TrigWave) == ContextItemId.None,
            L0 == null ? "layout null" : $"active={UnifiedPanelActive} items={L0.ItemCount} dd={L0.DropdownCount}");

        var hl = SelectionHandles.ShapeHandleCanvasPosition(w, ShapeHandle.AxisLeft);
        bool tookL = SelectionGestureForTest(hl.X, hl.Y);
        var tgtL = Vector2.Transform(new Vector2(o.X - 220f, o.Y), w.Transform);
        UpdateSelectionGestureForTest(tgtL.X, tgtL.Y);
        bool lDrag = VertexDragging && VertexReadout == VertexReadoutKind.FuncRangeX;
        EndSelectionGestureForTest(); SettleFrames(12);
        ElemFuncGeometry.LocalFrame4(w, out _, out _, out float minUL, out _,
            out float minVL, out float maxVL);
        float leftMost = float.MaxValue;
        foreach (var line in ElemFuncGeometry.MainPolylines(w))
            foreach (var p in line) leftMost = MathF.Min(leftMost, p.X);
        c.Ok("正弦·往左拉 -x：露出负半轴（奇函数 y(-π/2)≈-A）、曲线抵新左边界、一步撤销",
            tookL && lDrag && ElemNear(w.FuncNegHalfX, 220f, 2f)
            && ElemNear(minUL, -220f / unit, 0.05f)
            && ElemNear(leftMost, o.X - 220f, 2f)
            && minVL < -0.99f && maxVL > 0.99f
            && ElemNear(ElemFuncTrig.ValueAt(w, -MathF.PI * 0.5f), -1f, 0.02f)
            && ElemNear(ElemFuncTrig.ValueAt(w, MathF.PI * 0.5f), 1f, 0.02f)
            && Doc.UndoDepth == 1,
            $"took={tookL} negX={w.FuncNegHalfX:F1} minU={minUL:F2} left={leftMost:F1}/{o.X - 220f:F1} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);

        var hr = SelectionHandles.ShapeHandleCanvasPosition(w, ShapeHandle.AxisRight);
        bool tookR = SelectionGestureForTest(hr.X, hr.Y);
        var tgtR = Vector2.Transform(new Vector2(o.X + 1000f, o.Y), w.Transform);
        UpdateSelectionGestureForTest(tgtR.X, tgtR.Y);
        EndSelectionGestureForTest(); SettleFrames(12);
        ElemFuncGeometry.LocalFrame4(w, out _, out _, out _, out float maxUR, out _, out _);
        var many = ElemFuncGeometry.MainPolylines(w);
        int ptsAfter = 0;
        foreach (var line in many) ptsAfter += line.Count;
        c.Ok("正弦·往右拉 +x：窗口变宽续画多周期（含 2π/4π 零点）、一步撤销",
            tookR && ElemNear(w.Points[1].X, o.X + 1000f, 1f)
            && ElemNear(maxUR, 1000f / unit, 0.05f)
            && ElemNear(ElemFuncTrig.ValueAt(w, MathF.PI * 2f), 0f, 0.02f)
            && ElemNear(ElemFuncTrig.ValueAt(w, MathF.PI * 4f), 0f, 0.02f)
            && ptsAfter > 150 && Doc.UndoDepth == 1,
            $"x={w.Points[1].X:F1}/{o.X + 1000f:F1} maxU={maxUR / MathF.PI:F2}π pts={ptsAfter} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);

        var crest = SelectionHandles.ShapeHandleCanvasPosition(w, ShapeHandle.FuncParam);
        bool tookH = SelectionGestureForTest(crest.X, crest.Y);
        var target = Vector2.Transform(ElemLocalOfMath(w, MathF.PI * 0.25f, 2f), w.Transform);
        UpdateSelectionGestureForTest(target.X, target.Y);
        var read = VertexReadout; float va = VertexReadoutValue, vw = VertexReadoutSecondary;
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("正弦·拖第一波峰 FuncParam：读数 A=2.0/ω=2.0、解析式 y = 2sin(2x)、一步撤销",
            tookH && read == VertexReadoutKind.FuncWavePeak
            && ElemNear(va, 2f, 0.05f) && ElemNear(vw, 2f, 0.05f)
            && ElemNear(w.FuncParam, 2f, 0.05f) && ElemNear(w.FuncParamB, 2f, 0.05f)
            && ElemFuncGeometry.FormatFormula(w) == "y = 2sin(2x)" && Doc.UndoDepth == 1,
            $"took={tookH} read={read} v={va:F2}/{vw:F2} A={w.FuncParam:F2} w={w.FuncParamB:F2} f={ElemFuncGeometry.FormatFormula(w)} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);

        // 余弦：同样默认视野；左拉露出负半轴（偶函数）；拖第一波谷改 A/ω 一步撤销。
        Doc.Clear(); Doc.ClearHistory(); Tool = Tool.Marquee;
        SetToolFromUi(Tool.Cosine);
        ShapeDragForTest(x, y, x + 480f, y + 200f);
        Tool = Tool.Marquee;
        var cos = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        if (cos == null) { c.Ok("余弦·新建成功", false, "no stroke"); return c.Done(); }
        ElemSelect(cos);
        ElemFuncGeometry.LocalFrame4(cos, out var oc, out float unitc, out float minUc, out float maxUc,
            out _, out _);
        c.Ok("余弦·默认窗口约 [-0.5π,2.2π]、ShowAxes、A=1 ω=1、y = cos x",
            cos.ShowAxes && ElemNear(maxUc, 2.2f * MathF.PI, 0.03f)
            && minUc <= -0.46f * MathF.PI && minUc >= -0.55f * MathF.PI
            && ElemFuncGeometry.FormatFormula(cos) == "y = cos x",
            $"minU={minUc / MathF.PI:F2}π maxU={maxUc / MathF.PI:F2}π");
        var cl = SelectionHandles.ShapeHandleCanvasPosition(cos, ShapeHandle.AxisLeft);
        bool tookCL = SelectionGestureForTest(cl.X, cl.Y);
        var clt = Vector2.Transform(new Vector2(oc.X - 220f, oc.Y), cos.Transform);
        UpdateSelectionGestureForTest(clt.X, clt.Y);
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("余弦·往左拉 -x：负半轴露出且偶函数 y(-π/3)=y(π/3)",
            tookCL && ElemNear(cos.FuncNegHalfX, 220f, 2f)
            && ElemNear(ElemFuncTrig.ValueAt(cos, -MathF.PI / 3f),
                ElemFuncTrig.ValueAt(cos, MathF.PI / 3f), 0.02f)
            && Doc.UndoDepth == 1,
            $"negX={cos.FuncNegHalfX:F1} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        var trough = SelectionHandles.ShapeHandleCanvasPosition(cos, ShapeHandle.FuncParam);
        bool tookCT = SelectionGestureForTest(trough.X, trough.Y);
        var ct = Vector2.Transform(ElemLocalOfMath(cos, MathF.PI * 0.5f, -2f), cos.Transform);
        UpdateSelectionGestureForTest(ct.X, ct.Y);
        var readC = VertexReadout; float cva = VertexReadoutValue, cvw = VertexReadoutSecondary;
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("余弦·拖第一波谷 FuncParam：读数 A=2.0/ω=2.0、y = 2cos(2x)、一步撤销",
            tookCT && readC == VertexReadoutKind.FuncWavePeak
            && ElemNear(cva, 2f, 0.05f) && ElemNear(cvw, 2f, 0.05f)
            && ElemNear(cos.FuncParam, 2f, 0.05f) && ElemNear(cos.FuncParamB, 2f, 0.05f)
            && ElemFuncGeometry.FormatFormula(cos) == "y = 2cos(2x)" && Doc.UndoDepth == 1,
            $"took={tookCT} read={readC} v={cva:F2}/{cvw:F2} A={cos.FuncParam:F2} w={cos.FuncParamB:F2} f={ElemFuncGeometry.FormatFormula(cos)} undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncStageDTrigTangentTests()
    {
        var c = new ElemCheck();
        Doc.Clear(); Doc.ClearHistory(); Tool = Tool.Marquee;
        float x = _virtualX + 660f, y = _virtualY + 520f;
        SetToolFromUi(Tool.Tangent);
        ShapeDragForTest(x, y, x + 120f, y + 140f);
        Tool = Tool.Marquee;
        var tan = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
        if (tan == null) { c.Ok("正切·新建成功", false, "no stroke"); return c.Done(); }
        ElemFuncGeometry.LocalFrame4(tan, out var o, out float unit, out float minU, out float maxU,
            out _, out _);
        c.Ok("正切·Tool.Tangent 一笔拖出：默认 ShowAxes + ShowAsymptotes、对称 [-0.55π,0.55π]、y = tan x",
            tan.Tool == Tool.Tangent && tan.Kind == StrokeKind.Tangent
            && tan.ShowAxes && tan.ShowAsymptotes
            && ElemNear(ElemFuncGeometry.EffectiveParam(tan), 1f, 1e-4f)
            && ElemNear(ElemFuncGeometry.EffectiveParamB(tan), 1f, 1e-4f)
            && ElemNear(minU, -0.55f * MathF.PI, 0.02f)
            && ElemNear(maxU, 0.55f * MathF.PI, 0.02f)
            && ElemFuncGeometry.FormatFormula(tan) == "y = tan x",
            $"axes={tan.ShowAxes} asym={tan.ShowAsymptotes} [{minU:F2},{maxU:F2}] f={ElemFuncGeometry.FormatFormula(tan)}");
        ElemSelect(tan);
        var L0 = UnifiedPanelLayoutNow();
        c.Ok("正切·面板：TrigTangent、10 条、含 ▶演示、无 [T▾] 周期下拉",
            UnifiedPanelActive && L0 != null && L0.Kind == PilotKind.TrigTangent && L0.ItemCount == 10
            && UnifiedShapePanel.FindItem(L0, ContextItemId.Demo) == 2
            && UnifiedShapePanel.FindItem(L0, ContextItemId.FuncTransform) == 3
            && UnifiedShapePanel.FindItem(L0, ContextItemId.MoreMath) == 4
            && UnifiedShapePanel.FindItem(L0, ContextItemId.TrigPeriods) < 0,
            L0 == null ? "layout null" : $"items={L0.ItemCount} demo={UnifiedShapePanel.FindItem(L0, ContextItemId.Demo)}");
        var asym0 = ElemFuncGeometry.AsymptoteLines(tan);
        c.Ok("正切·默认窗口生成 ±π/2 两条竖直渐近线并计入辅助范围",
            asym0.Count == 2
            && ElemNear(asym0[0].Item1.X, o.X - MathF.PI * 0.5f * unit, 0.3f)
            && ElemNear(asym0[1].Item1.X, o.X + MathF.PI * 0.5f * unit, 0.3f),
            $"count={asym0.Count} x={asym0[0].Item1.X:F1}/{asym0[1].Item1.X:F1}");

        // 左右拉长 x 轴 → 自动多支 + 全部竖直渐近线。
        var hl = SelectionHandles.ShapeHandleCanvasPosition(tan, ShapeHandle.AxisLeft);
        bool tookL = SelectionGestureForTest(hl.X, hl.Y);
        UpdateSelectionGestureForTest(Vector2.Transform(new Vector2(o.X - 350f, o.Y), tan.Transform).X,
            Vector2.Transform(new Vector2(o.X - 350f, o.Y), tan.Transform).Y);
        EndSelectionGestureForTest(); SettleFrames(10);
        var hr = SelectionHandles.ShapeHandleCanvasPosition(tan, ShapeHandle.AxisRight);
        bool tookR = SelectionGestureForTest(hr.X, hr.Y);
        var tr = Vector2.Transform(new Vector2(o.X + 350f, o.Y), tan.Transform);
        UpdateSelectionGestureForTest(tr.X, tr.Y);
        EndSelectionGestureForTest(); SettleFrames(12);
        var many = ElemFuncGeometry.MainPolylines(tan);
        var asymMany = ElemFuncGeometry.AsymptoteLines(tan);
        ElemFuncGeometry.LocalFrame4(tan, out _, out _, out float minU2, out float maxU2,
            out _, out _);
        int poleCount = 0;
        for (int k = -4; k <= 4; k++)
        {
            float u = (k + 0.5f) * MathF.PI;
            if (u < minU2 - 1e-3f || u > maxU2 + 1e-3f) continue;
            poleCount++;
            float px = o.X + u * unit;
            if (!asymMany.Exists(a => ElemNear(a.Item1.X, px, 0.3f) && ElemNear(a.Item2.X, px, 0.3f)))
                poleCount = -999;
        }
        bool noBridge = true;
        foreach (var seg in many)
            foreach (var a in asymMany)
            {
                bool left = false, right = false;
                foreach (var p in seg)
                {
                    if (p.X < a.Item1.X - 0.8f) left = true;
                    if (p.X > a.Item1.X + 0.8f) right = true;
                }
                if (left && right) noBridge = false;
            }
        c.Ok("正切·左右拉长 x 轴：自动出 ≥3 支且生成全部对应竖直渐近线、不跨渐近线连线",
            tookL && tookR && ElemNear(minU2, -350f / unit, 0.03f)
            && ElemNear(maxU2, 350f / unit, 0.03f)
            && many.Count >= 3 && asymMany.Count >= 4 && poleCount == asymMany.Count
            && noBridge && Doc.UndoDepth == 2,
            $"branches={many.Count} asym={asymMany.Count}/poles={poleCount} noBridge={noBridge} undo={Doc.UndoDepth}");
        Doc.Undo(); Doc.Undo(); SettleFrames(10);

        // 描点作图演示：5 点含关键 (0,0)、读数、原曲线隐藏、对象笔色描出、0 撤销。
        bool demo = ElemClickItem(ContextItemId.Demo); SettleFrames(25);
        var Ld = UnifiedPanelLayoutNow();
        var samples = ElemFuncDemo.PlotSamplePoints(tan);
        var tracePart = ElemFuncDemo.PlotTracePolylines(tan, 0.60f);
        var traceFull = ElemFuncDemo.PlotTracePolylines(tan, 0.94f);
        float lenPart = 0f, lenFull = 0f;
        foreach (var s in tracePart) for (int i = 1; i < s.Count; i++) lenPart += Vector2.Distance(s[i - 1], s[i]);
        foreach (var s in traceFull) for (int i = 1; i < s.Count; i++) lenFull += Vector2.Distance(s[i - 1], s[i]);
        c.Ok("正切·▶ 描点作图演示：读数「描点作图：过定点 (0, 0)」、5 点含关键 (0,0)、原曲线隐藏、0 撤销",
            demo && tan.ConicDemoOn && tan.ConicDemoPlaying
            && ElemFuncDemo.Readout(tan) == "描点作图：过定点 (0, 0)"
            && samples.Count == 5
            && samples.Exists(s => s.IsKey && ElemNear(s.U, 0f, 1e-4f) && ElemNear(s.V, 0f, 1e-4f))
            && tan.MainCurveHiddenByDemo && lenFull > lenPart && lenPart > 0.1f
            && Ld != null && !Ld.ExtraRect.IsEmpty && Doc.UndoDepth == 0
            && UnifiedPanelActive && Doc.Selected.Count == 1,
            $"demo={tan.ConicDemoOn} read={ElemFuncDemo.Readout(tan)} samples={samples.Count} len={lenPart:F1}->{lenFull:F1} undo={Doc.UndoDepth}");
        bool exit = ElemClickItem(ContextItemId.Demo); SettleFrames(20);
        var Le = UnifiedPanelLayoutNow();
        c.Ok("正切·退出演示：原曲线恢复、运行态干净、第二行收起、0 撤销",
            exit && !tan.ConicDemoOn && !tan.ConicDemoPlaying && !tan.MainCurveHiddenByDemo
            && Le != null && Le.ExtraRect.IsEmpty && Doc.UndoDepth == 0,
            $"exit={exit} demo={tan.ConicDemoOn} extra={(Le != null && !Le.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncStageDTrigOverflowRowsTests()
    {
        var c = new ElemCheck();
        var sine = ElemBatch2Wave(Tool.Sine, StrokeKind.Sine, 480f, 100f);
        ElemSelect(sine);
        bool moreS = ElemClickItem(ContextItemId.MoreMath); SettleFrames(10);
        var Ls = UnifiedPanelLayoutNow();
        c.Ok("正弦·更多溢出 5 行：五点标注 / 解析式 / 网格 / 区间最值 / 切线",
            moreS && ConicPanel.MoreOpen && Ls != null && Ls.MoreCount == 5
            && Ls.MoreIds[0] == ContextItemId.TrigKeyPoints
            && Ls.MoreIds[1] == ContextItemId.FuncFormula
            && Ls.MoreIds[2] == ContextItemId.AxesGrid
            && Ls.MoreIds[3] == ContextItemId.FuncInterval
            && Ls.MoreIds[4] == ContextItemId.FuncTangent
            && UnifiedShapePanel.ToggleLabel(sine, ContextItemId.FuncInterval) == "区间最值",
            Ls == null ? "layout null" : $"more={moreS} rows={Ls.MoreCount}");
        var tan = ElemBatch2Wave(Tool.Tangent, StrokeKind.Tangent, 120f, 140f);
        ElemSelect(tan);
        bool moreT = ElemClickItem(ContextItemId.MoreMath); SettleFrames(10);
        var Lt = UnifiedPanelLayoutNow();
        c.Ok("正切·更多溢出 5 行：渐近线 / 解析式 / 网格 / 区间最值 / 切线",
            moreT && ConicPanel.MoreOpen && Lt != null && Lt.MoreCount == 5
            && Lt.MoreIds[0] == ContextItemId.Asymptote
            && Lt.MoreIds[1] == ContextItemId.FuncFormula
            && Lt.MoreIds[2] == ContextItemId.AxesGrid
            && Lt.MoreIds[3] == ContextItemId.FuncInterval
            && Lt.MoreIds[4] == ContextItemId.FuncTangent
            && UnifiedShapePanel.ToggleLabel(tan, ContextItemId.Asymptote) == "渐近线",
            Lt == null ? "layout null" : $"more={moreT} rows={Lt.MoreCount}");
        return c.Done();
    }

    // ===================== 阶段 D 终版验收离屏出图 =====================
    private void ShapeElemFuncStageDShow(string dir)
    {
        Directory.CreateDirectory(dir);
        bool pageBar0 = BarLayout.PageBarEnabled, zoomBar0 = BarLayout.ZoomBarEnabled;
        BarLayout.PageBarEnabled = BarLayout.ZoomBarEnabled = false;
        ShapeElemFuncStageDWaveShots(dir);
        ShapeElemFuncStageDPowerCurveShots(dir);
        BarLayout.PageBarEnabled = pageBar0;
        BarLayout.ZoomBarEnabled = zoomBar0;
    }

    private void ShapeElemFuncStageDWaveShots(string dir)
    {
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var red = new Color4(0.86f, 0.18f, 0.16f, 1f);
        var ink = new Color4(0.12f, 0.15f, 0.22f, 1f);
        Stroke RedRec() => ElemShotStroke(Tool.Reciprocal, StrokeKind.Reciprocal, cx, cy, 220f, 170f, red);
        Stroke RedSine() => ElemShotStroke(Tool.Sine, StrokeKind.Sine, cx, cy, 480f, -100f, red);
        Stroke RedHyperbola()
        {
            var s = new Stroke { Tool = Tool.Hyperbola, Kind = StrokeKind.Hyperbola, Color = red, Width = 4f, ShowAxes = true };
            s.AddPoint(cx, cy, 1f, 0);
            s.SetHyperbolaFromAsymptote(cx, cy, cx + 170f, cy + 120f, 8f);
            s.SetHyperbolaThroughPoint(cx + 210f, cy + 88f);
            return s;
        }
        Stroke SineDemo() => ElemShotStroke(Tool.Sine, StrokeKind.Sine, cx, cy, 480f, -100f, ink);
        Stroke Wave() => ElemShotStroke(Tool.Wave, StrokeKind.Wave, cx, cy, 320f, 220f, ink);

        ElemShot(dir, "elem4-hyperbola-solid-foci", RedHyperbola(), s =>
        {
            s.ShowAxes = true; s.ShowAsymptotes = false; s.InvalidateMetrics();
            ConicPanel.LayoutRevision++;
        });

        ElemShot(dir, "elem4-red-reciprocal-grey-axes", RedRec(), s =>
        {
            s.SetFuncParam(2f);
            s.InvalidateMetrics();
            var o = ElemFuncGeometry.OriginLocal(s);
            ElemPressDrag(s, ShapeHandle.AxisRight, new Vector2(o.X + 315.7143f, o.Y));
            EndSelectionGestureForTest();
            Doc.InvalidateAll();
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem4-red-sine-clean-handles", RedSine(), s =>
        {
            s.ShowAxes = true;
            s.SetTrigPeriods(2);
            s.SetTrigAxesExtendX(200f);
            s.InvalidateMetrics();
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem4-sine-5pt-demo", SineDemo(), s =>
        {
            s.ShowAxes = true;
            s.InvalidateMetrics();
            EnterConicDemo(s); s.ConicDemoPlaying = false; s.ConicDemoParam = 0.72f;
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem4-wave-transform", Wave(), s =>
        {
            s.ShowAxes = true;
            s.SetFuncParam(2f); s.SetFuncParamB(2f);
            s.SetFuncParamC(MathF.PI / 3f); s.SetFuncParamD(1f);
            s.SetFuncShowInverse(true); s.SetFuncShowFormula(true);
            s.Grid = true; s.InvalidateMetrics();
            ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem4-wave-5pt-demo", Wave(), s =>
        {
            s.ShowAxes = true;
            s.SetFuncParam(2f); s.SetFuncParamB(2f);
            s.SetFuncParamC(MathF.PI / 3f); s.SetFuncParamD(1f);
            s.InvalidateMetrics();
            EnterConicDemo(s); s.ConicDemoPlaying = false; s.ConicDemoParam = 0.72f;
            ConicPanel.LayoutRevision++;
        });
    }

    private void ShapeElemFuncStageDPowerCurveShots(string dir)
    {
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var ink = new Color4(0.12f, 0.15f, 0.22f, 1f);
        Stroke PowerFive() => ElemShotStroke(Tool.PowerFunc, StrokeKind.PowerFunc, cx, cy, 220f, 170f, ink);
        ElemShot(dir, "elem4-power-plot-demo", PowerFive(), s =>
        {
            s.ShowAxes = true; s.SetFuncParam(2f); s.InvalidateMetrics();
            EnterConicDemo(s); s.ConicDemoPlaying = false; s.ConicDemoParam = 0.72f;
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem4-power-5compare", PowerFive(), s =>
        {
            s.ShowAxes = true; s.SetFuncParam(2f); s.SetFuncShowFourCompare(true);
            s.Grid = true; s.InvalidateMetrics();
            ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++;
        });
        ShapeElemFuncStageDCurvePanel(dir);
    }

    /// <summary>「曲线」分类页 18 张卡终版总览：真实 ShapePreview.Create + 面板卡片圆角框，7 列 × 3 行。</summary>
    private void ShapeElemFuncStageDCurvePanel(string dir)
    {
        Doc.Clear(); Doc.ClearHistory();
        Tool = Tool.Marquee; CloseSelectionMenu();
        ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
        ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
        Doc.SelectOnly(Array.Empty<Stroke>()); Doc.InvalidateAll();
        ResetLibraryPanelForTest();
        OpenLibraryPanel(LibraryTab.Shapes);
        SetShapeCategory("curve");
        SetLibraryPanelWidthForTest(452f, 208f);
        SettleFrames(400);
        var panel = LibraryPanelRectNow();
        string path = Path.Combine(dir, "elem4-curve-panel-final.png");
        bool ok = !panel.IsEmpty && ShapeCatalog.CountFor("curve") == 18
            && OffscreenFloatingShot(path, panel.Inflate(16f));
        Console.WriteLine($"  elem4-curve-panel-final: {(ok ? "OK" : "失败")}  {path}");
        CloseLibraryPanel();
        ResetLibraryPanelForTest();
    }
}
