// [职责] 初等函数第二批（一次函数 / 二次函数 / 对勾函数 / 区间最值标尺 / 三角函数统一面板）专项 E2E 回归（--elemfunctest）与离屏出图（--elemfuncshow）。
// [测试] --elemfunctest / --elemfuncshow

using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    private sealed class ElemBatch2Drag
    {
        public bool Took, Dragging, SameStroke;
        public VertexReadoutKind Readout;
        public float Value, Secondary, Param, ParamB, ParamC, ParamD, IntervalA, IntervalB;
    }

    private ElemBatch2Drag ElemBatch2PressDrag(Stroke s, ShapeHandle h, Vector2 targetLocal)
    {
        var p0 = SelectionHandles.ShapeHandleCanvasPosition(s, h);
        bool took = SelectionGestureForTest(p0.X, p0.Y);
        var pc = Vector2.Transform(targetLocal, s.Transform);
        UpdateSelectionGestureForTest(pc.X, pc.Y);
        return new ElemBatch2Drag
        {
            Took = took, Dragging = VertexDragging, SameStroke = ReferenceEquals(VertexPreviewStroke, s),
            Readout = VertexReadout, Value = VertexReadoutValue, Secondary = VertexReadoutSecondary,
            Param = VertexPreviewFuncParam, ParamB = VertexPreviewFuncParamB, ParamC = VertexPreviewFuncParamC,
            ParamD = VertexPreviewFuncParamD,
            IntervalA = VertexPreviewFuncIntervalA, IntervalB = VertexPreviewFuncIntervalB,
        };
    }

    private Stroke ElemBatch2Wave(Tool tool, StrokeKind kind, float length, float height)
    {
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var s = new Stroke
        {
            Tool = tool, Kind = kind, Color = new Color4(0.12f, 0.15f, 0.22f, 1f),
            Width = 4f, ShowAxes = false,
            ShowAsymptotes = kind == StrokeKind.Tangent,
        };
        s.AddPoint(cx, cy, 1f, 0);
        if (kind == StrokeKind.Tangent) s.AddPoint(cx + length, cy + height, 1f, 0);
        else s.AddPoint(cx + length, cy - height, 1f, 0);
        float unit = kind == StrokeKind.Tangent
            ? length / ElemFuncTrig.TangentHalfMaxU
            : length / ElemFuncTrig.SineCosRightMaxU;
        s.SetFuncUnitLocal(unit);
        ElemFuncTrig.ApplyCreationView(s, keepUnit: true);
        return s;
    }

    // ===================== 一次函数 =====================
    private (int pass, int fail) ElemFuncBatch2LinearTests()
    {
        var c = new ElemCheck();
        var s = ElemPilot(Tool.Linear, StrokeKind.Linear);
        ElemSelect(s);
        var dk = ElemBatch2PressDrag(s, ShapeHandle.FuncParam, ElemLocalOfMath(s, 2f, 5f));
        string kRead = ElemFuncHandles.FormatParamReadout(StrokeKind.Linear, dk.Value);
        string kGhost = ElemFuncGeometry.FormatFormula(StrokeKind.Linear, dk.Param, 1f, float.NaN);
        c.Ok("一次函数·拖 k 1→2：读数 k = 2、幽灵公式同步",
            dk.Took && dk.Dragging && dk.SameStroke && dk.Readout == VertexReadoutKind.FuncLinearK
            && ElemNear(dk.Value, 2f, 0.02f) && ElemNear(dk.Param, 2f, 0.02f)
            && kRead == "k = 2" && kGhost == "y = 2x + 1",
            $"took={dk.Took} read={dk.Readout} v={dk.Value:F2} prev={dk.Param:F2} text={kRead} ghost={kGhost}");
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("一次函数·拖 k 松手落盘、一步撤销",
            ElemNear(s.FuncParam, 2f, 0.02f) && ElemNear(ElemFuncGeometry.EffectiveParam(s), 2f, 0.02f)
            && float.IsNaN(s.FuncParamB) && ElemFuncGeometry.FormatFormula(s) == "y = 2x + 1"
            && Doc.UndoDepth == 1 && Doc.Selected.Count == 1,
            $"k={s.FuncParam:F2} b={s.FuncParamB} formula={ElemFuncGeometry.FormatFormula(s)} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("一次函数·撤销 k：回 NaN/1、撤销栈清空",
            float.IsNaN(s.FuncParam) && ElemNear(ElemFuncGeometry.EffectiveParam(s), 1f, 0.01f)
            && Doc.UndoDepth == 0, $"k={s.FuncParam} b={s.FuncParamB} undo={Doc.UndoDepth}");
        var db = ElemBatch2PressDrag(s, ShapeHandle.FuncParam2, ElemLocalOfMath(s, 0f, 3.47f));
        string bRead = "b = " + ElemFuncBatch2.FormatShort(db.Value);
        string bGhost = ElemFuncGeometry.FormatFormula(StrokeKind.Linear, 1f, db.ParamB, float.NaN);
        c.Ok("一次函数·拖 b（0,1）→3.47 轻吸附 3.5：读数 b = 3.5、幽灵同步",
            db.Took && db.Dragging && db.SameStroke && db.Readout == VertexReadoutKind.FuncLinearB
            && ElemNear(db.Value, 3.5f, 0.02f) && ElemNear(db.ParamB, 3.5f, 0.02f)
            && bRead == "b = 3.5" && bGhost == "y = x + 3.5",
            $"took={db.Took} read={db.Readout} v={db.Value:F2} prevB={db.ParamB:F2} text={bRead} ghost={bGhost}");
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("一次函数·拖 b 松手：FuncParamB=3.5、一步撤销",
            ElemNear(s.FuncParamB, 3.5f, 0.02f) && float.IsNaN(s.FuncParam)
            && ElemFuncGeometry.FormatFormula(s) == "y = x + 3.5" && Doc.UndoDepth == 1,
            $"b={s.FuncParamB:F2} k={s.FuncParam} formula={ElemFuncGeometry.FormatFormula(s)} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("一次函数·撤销 b：回 NaN/1、撤销栈清空",
            float.IsNaN(s.FuncParamB) && ElemNear(ElemFuncGeometry.EffectiveParamB(s), 1f, 0.01f)
            && Doc.UndoDepth == 0, $"k={s.FuncParam} b={s.FuncParamB} undo={Doc.UndoDepth}");
        return c.Done();
    }

    // ===================== 二次函数：拖动 + 演示 =====================
    private (int pass, int fail) ElemFuncBatch2QuadraticDragTests()
    {
        var c = new ElemCheck();
        var s = ElemPilot(Tool.Quadratic, StrokeKind.Quadratic);
        ElemSelect(s);
        var dv = ElemBatch2PressDrag(s, ShapeHandle.FuncParam2, ElemLocalOfMath(s, 2.04f, -1.48f));
        string vRead = $"顶点 ({ElemFuncBatch2.FormatShort(dv.Value)}, {ElemFuncBatch2.FormatShort(dv.Secondary)})";
        string vGhost = ElemFuncGeometry.FormatFormula(StrokeKind.Quadratic, 1f, dv.ParamB, dv.ParamC);
        c.Ok("二次函数·拖 FuncParam2 顶点 (0,-1)→(2,-1.5)：读数/幽灵同步",
            dv.Took && dv.Dragging && dv.SameStroke && dv.Readout == VertexReadoutKind.FuncQuadraticVertex
            && ElemNear(dv.Value, 2f, 0.02f) && ElemNear(dv.Secondary, -1.5f, 0.02f)
            && ElemNear(dv.ParamB, 2f, 0.02f) && ElemNear(dv.ParamC, -1.5f, 0.02f)
            && vRead == "顶点 (2, -1.5)" && vGhost == "y = (x - 2)² - 1.5",
            $"took={dv.Took} read={dv.Readout} v=({dv.Value:F2},{dv.Secondary:F2}) prevB={dv.ParamB:F2} prevC={dv.ParamC:F2} text={vRead} ghost={vGhost}");
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("二次函数·顶点松手：FuncParamB=2 / FuncParamC=-1.5、一步撤销",
            ElemNear(s.FuncParamB, 2f, 0.02f) && ElemNear(s.FuncParamC, -1.5f, 0.02f)
            && float.IsNaN(s.FuncParam) && ElemFuncGeometry.FormatFormula(s) == "y = (x - 2)² - 1.5"
            && Doc.UndoDepth == 1,
            $"a={s.FuncParam} h={s.FuncParamB:F2} k={s.FuncParamC:F2} formula={ElemFuncGeometry.FormatFormula(s)} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("二次函数·撤销顶点拖动：h/k 回 NaN → 默认顶点 (0,-1)",
            float.IsNaN(s.FuncParamB) && float.IsNaN(s.FuncParamC)
            && ElemNear(ElemFuncGeometry.EffectiveParamB(s), 0f, 0.01f)
            && ElemNear(ElemFuncGeometry.EffectiveParamC(s), -1f, 0.01f) && Doc.UndoDepth == 0,
            $"h={s.FuncParamB} k={s.FuncParamC} undo={Doc.UndoDepth}");
        float a0 = ElemFuncGeometry.EffectiveParam(s);
        var da = ElemBatch2PressDrag(s, ShapeHandle.FuncParam, ElemLocalOfMath(s, 1f, -1.5f));
        string aRead = ElemFuncHandles.FormatParamReadout(StrokeKind.Quadratic, da.Value);
        string aGhost = ElemFuncGeometry.FormatFormula(StrokeKind.Quadratic, da.Param, float.NaN, float.NaN);
        c.Ok("二次函数·拖 a 跨 a=0（1→-0.5）：开口翻转、读数/幽灵同步",
            da.Took && da.Dragging && da.SameStroke && da.Readout == VertexReadoutKind.FuncQuadraticA
            && ElemNear(a0, 1f, 0.01f) && ElemNear(da.Value, -0.5f, 0.02f) && da.Value * a0 < 0f
            && ElemNear(da.Param, -0.5f, 0.02f) && aRead == "a = -0.5" && aGhost == "y = -0.5x² - 1",
            $"took={da.Took} read={da.Readout} a0={a0:F2} v={da.Value:F2} prev={da.Param:F2} text={aRead} ghost={aGhost}");
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("二次函数·拖 a 松手：FuncParam=-0.5（开口向下）、一步撤销",
            ElemNear(s.FuncParam, -0.5f, 0.02f) && ElemNear(ElemFuncGeometry.EffectiveParam(s), -0.5f, 0.02f)
            && ElemFuncGeometry.FormatFormula(s) == "y = -0.5x² - 1" && Doc.UndoDepth == 1,
            $"a={s.FuncParam:F2} formula={ElemFuncGeometry.FormatFormula(s)} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("二次函数·撤销 a：回 NaN/1、开口恢复向上、撤销清空",
            float.IsNaN(s.FuncParam) && ElemNear(ElemFuncGeometry.EffectiveParam(s), 1f, 0.01f)
            && Doc.UndoDepth == 0, $"a={s.FuncParam} eff={ElemFuncGeometry.EffectiveParam(s):F2} undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncBatch2QuadraticDemoTests()
    {
        var c = new ElemCheck();
        var s = ElemPilot(Tool.Quadratic, StrokeKind.Quadratic);
        ElemSelect(s);
        bool demo = ElemClickItem(ContextItemId.Demo); SettleFrames(25);
        var L = UnifiedPanelLayoutNow();
        bool forced = UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.Asymptote);
        var samples = ElemFuncDemo.PlotSamplePoints(s);
        bool samplesOk = samples.Count >= 4 && samples.Exists(x => x.IsKey
            && ElemNear(x.U, 0f, 0.02f) && ElemNear(x.V, -1f, 0.02f));
        c.Ok("二次函数·进演示：统一描点读数「顶点 (0, -1)」、不强制对称轴、样本就绪、0 撤销",
            demo && s.ConicDemoOn && s.ConicDemoPlaying && ElemFuncDemo.Readout(s) == "描点作图：顶点 (0, -1)"
            && !forced && !UnifiedShapePanel.DisplayOn(s, ContextItemId.Asymptote)
            && !UnifiedShapePanel.IsToggleOn(s, ContextItemId.Asymptote) && !s.ShowAsymptotes
            && samplesOk && L != null && !L.ExtraRect.IsEmpty && Doc.UndoDepth == 0
            && UnifiedPanelActive && Doc.Selected.Count == 1,
            $"demo={s.ConicDemoOn} read={ElemFuncDemo.Readout(s)} forced={forced} samples={samples.Count} extra={(L != null && !L.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        s.ConicDemoPlaying = false; SettleFrames(20);
        bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
        var Lm = UnifiedPanelLayoutNow();
        int asymRow = -1;
        if (Lm != null) for (int i = 0; i < Lm.MoreCount; i++) if (Lm.MoreIds[i] == ContextItemId.Asymptote) asymRow = i;
        c.Ok("二次函数·演示中「更多」行首为对称轴",
            more && Lm != null && Lm.MoreCount == 5 && asymRow == 0
            && UnifiedShapePanel.ToggleLabel(s, ContextItemId.Asymptote) == "对称轴",
            Lm == null ? "layout null" : $"more={more} rows={Lm.MoreCount} row={asymRow} label={UnifiedShapePanel.ToggleLabel(s, ContextItemId.Asymptote)}");
        bool pin = ElemClickMoreRow(ContextItemId.Asymptote); SettleFrames(10);
        var Lp = UnifiedPanelLayoutNow();
        c.Ok("二次函数·演示中「更多→对称轴」钉为常驻、不退出演示、弹层保持、一步撤销",
            pin && s.ConicDemoOn && s.ShowAsymptotes
            && UnifiedShapePanel.IsToggleOn(s, ContextItemId.Asymptote)
            && UnifiedShapePanel.DisplayOn(s, ContextItemId.Asymptote)
            && !UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.Asymptote)
            && ConicPanel.MoreOpen && Doc.UndoDepth == 1 && Doc.Selected.Count == 1
            && Lp != null && !Lp.ExtraRect.IsEmpty && UnifiedPanelActive,
            $"pin={pin} demo={s.ConicDemoOn} asym={s.ShowAsymptotes} moreOpen={ConicPanel.MoreOpen} undo={Doc.UndoDepth} extra={(Lp != null && !Lp.ExtraRect.IsEmpty)}");
        s.SetFuncParamB(2f);
        var qSamples = ElemFuncDemo.PlotSamplePoints(s);
        c.Ok("二次函数·顶点平移后演示读数跟随为「顶点 (2, -1)」且描点定点跟随",
            ElemFuncDemo.Readout(s) == "描点作图：顶点 (2, -1)"
            && qSamples.Exists(x => x.IsKey && ElemNear(x.U, 2f, 0.02f) && ElemNear(x.V, -1f, 0.02f)),
            ElemFuncDemo.Readout(s));
        return c.Done();
    }

    // ===================== 对勾函数：拖动 + 演示 =====================
    private (int pass, int fail) ElemFuncBatch2CheckDragTests()
    {
        var c = new ElemCheck();
        var s = ElemPilot(Tool.CheckFunc, StrokeKind.CheckFunc);
        ElemSelect(s);
        var d = ElemBatch2PressDrag(s, ShapeHandle.FuncParam, ElemLocalOfMath(s, 2.04f, 2.96f));
        string read = $"拐点 ({ElemFuncBatch2.FormatShort(d.Value)}, {ElemFuncBatch2.FormatShort(d.Secondary)})";
        string ghost = ElemFuncGeometry.FormatFormula(StrokeKind.CheckFunc, d.Param, d.ParamB, float.NaN);
        c.Ok("对勾函数·拖拐点 (1,2)→(2.04,2.96) 反解 a/b：读数/幽灵解析式同步",
            d.Took && d.Dragging && d.SameStroke && d.Readout == VertexReadoutKind.FuncCheckVertex
            && ElemNear(d.Param, 0.7255f, 0.01f) && ElemNear(d.ParamB, 3.0192f, 0.03f)
            && ElemNear(d.Value, 2.04f, 0.03f) && ElemNear(d.Secondary, 2.96f, 0.03f)
            && read == "拐点 (2.04, 2.96)" && ghost == "y = 0.725x + 3.019/x",
            $"took={d.Took} read={d.Readout} a={d.Param:F4} b={d.ParamB:F4} v=({d.Value:F2},{d.Secondary:F2}) text={read} ghost={ghost}");
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("对勾函数·拐点松手：FuncParam/FuncParamB 落盘、一步撤销",
            ElemNear(s.FuncParam, 0.7255f, 0.01f) && ElemNear(s.FuncParamB, 3.0192f, 0.03f)
            && Doc.UndoDepth == 1 && Doc.Selected.Count == 1,
            $"a={s.FuncParam:F4} b={s.FuncParamB:F4} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("对勾函数·撤销拐点拖动：a/b 回 NaN/1、撤销清空",
            float.IsNaN(s.FuncParam) && float.IsNaN(s.FuncParamB)
            && ElemNear(ElemFuncGeometry.EffectiveParam(s), 1f, 0.01f)
            && ElemNear(ElemFuncGeometry.EffectiveParamB(s), 1f, 0.01f) && Doc.UndoDepth == 0,
            $"a={s.FuncParam} b={s.FuncParamB} undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncBatch2CheckDemoTests()
    {
        var c = new ElemCheck();
        var s = ElemPilot(Tool.CheckFunc, StrokeKind.CheckFunc);
        ElemSelect(s);
        bool demo = ElemClickItem(ContextItemId.Demo); SettleFrames(25);
        var L = UnifiedPanelLayoutNow();
        var lines = ElemFuncGeometry.AsymptoteLines(s);
        var o = ElemFuncGeometry.OriginLocal(s);
        bool hasV = false, hasOblique = false;
        foreach (var (a, b) in lines)
        {
            if (ElemNear(a.X, o.X, 0.02f) && ElemNear(b.X, o.X, 0.02f)) hasV = true;
            else
            {
                var ma = ElemMathOfPoint(s, a); var mb = ElemMathOfPoint(s, b);
                if (ElemNear(ma.v, ma.u, 0.03f) && ElemNear(mb.v, mb.u, 0.03f)) hasOblique = true;
            }
        }
        c.Ok("对勾函数·进演示：统一描点读数「拐点 (1, 2)」、不强制渐近线、0 撤销",
            demo && s.ConicDemoOn && s.ConicDemoPlaying && ElemFuncDemo.Readout(s) == "描点作图：拐点 (1, 2)"
            && !UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.Asymptote)
            && !UnifiedShapePanel.DisplayOn(s, ContextItemId.Asymptote)
            && !UnifiedShapePanel.IsToggleOn(s, ContextItemId.Asymptote) && !s.ShowAsymptotes
            && lines.Count == 2 && hasV && hasOblique
            && L != null && !L.ExtraRect.IsEmpty && Doc.UndoDepth == 0 && UnifiedPanelActive,
            $"demo={s.ConicDemoOn} read={ElemFuncDemo.Readout(s)} lines={lines.Count} v={hasV} oblique={hasOblique} extra={(L != null && !L.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        var cs = ElemFuncDemo.PlotSamplePoints(s);
        c.Ok("对勾函数·描点样本覆盖左右两支且含第一象限拐点 (1,2)",
            cs.Count >= 4 && cs.Exists(x => x.IsKey && ElemNear(x.U, 1f, 0.03f) && ElemNear(x.V, 2f, 0.05f))
            && cs.Exists(x => x.U > 0f) && cs.Exists(x => x.U < 0f),
            $"samples={cs.Count}");
        bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
        var Lm = UnifiedPanelLayoutNow();
        int asymRow = -1;
        if (Lm != null) for (int i = 0; i < Lm.MoreCount; i++) if (Lm.MoreIds[i] == ContextItemId.Asymptote) asymRow = i;
        bool pin = ElemClickMoreRow(ContextItemId.Asymptote); SettleFrames(10);
        c.Ok("对勾函数·演示中「更多→渐近线」常驻、不退出演示、弹层保持、一步撤销",
            more && asymRow == 0 && pin && s.ConicDemoOn && s.ShowAsymptotes
            && UnifiedShapePanel.IsToggleOn(s, ContextItemId.Asymptote)
            && ConicPanel.MoreOpen && Doc.UndoDepth == 1 && Doc.Selected.Count == 1,
            $"more={more} row={asymRow} pin={pin} demo={s.ConicDemoOn} asym={s.ShowAsymptotes} moreOpen={ConicPanel.MoreOpen} undo={Doc.UndoDepth}");
        bool closeMore = ElemClickItem(ContextItemId.MoreMath); SettleFrames(6);
        bool exit = ElemClickItem(ContextItemId.Demo); SettleFrames(25);
        c.Ok("对勾函数·退出演示：常驻渐近线保留、演示态干净",
            closeMore && exit && !s.ConicDemoOn && !s.ConicDemoPlaying && s.ShowAsymptotes
            && !UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.Asymptote)
            && UnifiedShapePanel.IsToggleOn(s, ContextItemId.Asymptote) && Doc.UndoDepth == 1,
            $"close={closeMore} exit={exit} demo={s.ConicDemoOn} asym={s.ShowAsymptotes} undo={Doc.UndoDepth}");
        bool more2 = ElemClickItem(ContextItemId.MoreMath); SettleFrames(6);
        bool off = ElemClickMoreRow(ContextItemId.Asymptote); SettleFrames(10);
        c.Ok("对勾函数·「渐近线」开关关闭：斜渐近线 + 纵渐近线同时收起、一步撤销",
            more2 && off && !s.ShowAsymptotes
            && !UnifiedShapePanel.IsToggleOn(s, ContextItemId.Asymptote)
            && !UnifiedShapePanel.DisplayOn(s, ContextItemId.Asymptote) && Doc.UndoDepth == 2,
            $"off={off} asym={s.ShowAsymptotes} display={UnifiedShapePanel.DisplayOn(s, ContextItemId.Asymptote)} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(8);
        c.Ok("对勾函数·撤销关闭渐近线：两条渐近线开关恢复、撤销栈回 1",
            s.ShowAsymptotes && UnifiedShapePanel.IsToggleOn(s, ContextItemId.Asymptote)
            && UnifiedShapePanel.DisplayOn(s, ContextItemId.Asymptote) && Doc.UndoDepth == 1
            && ElemFuncGeometry.AsymptoteLines(s).Count == 2,
            $"asym={s.ShowAsymptotes} undo={Doc.UndoDepth} lines={ElemFuncGeometry.AsymptoteLines(s).Count}");
        return c.Done();
    }

    // ===================== 区间最值标尺 =====================
    private (int pass, int fail) ElemFuncBatch2IntervalTests()
    {
        var c = new ElemCheck();
        var s = ElemPilot(Tool.Quadratic, StrokeKind.Quadratic);
        ElemSelect(s);
        var hs = new ShapeHandle[12];
        int n0 = SelectionHandles.ShapeHandlesOf(s, hs);
        bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
        var Lm = UnifiedPanelLayoutNow();
        int row = -1;
        if (Lm != null) for (int i = 0; i < Lm.MoreCount; i++) if (Lm.MoreIds[i] == ContextItemId.FuncInterval) row = i;
        bool took = ElemClickMoreRow(ContextItemId.FuncInterval); SettleFrames(12);
        int n1 = SelectionHandles.ShapeHandlesOf(s, hs);
        var L1 = UnifiedPanelLayoutNow();
        c.Ok("区间最值·「更多→区间最值」开启：追加 FuncIntervalA/B 手柄、一步撤销",
            n0 == 6 && more && row == 3 && took && s.FuncShowInterval
            && UnifiedShapePanel.IsToggleOn(s, ContextItemId.FuncInterval)
            && n1 == 8 && hs[6] == ShapeHandle.FuncIntervalA && hs[7] == ShapeHandle.FuncIntervalB
            && ConicPanel.MoreOpen && L1 != null && L1.MoreCount == 5 && Doc.UndoDepth == 1,
            $"n0={n0} more={more} row={row} took={took} interval={s.FuncShowInterval} n1={n1} moreOpen={ConicPanel.MoreOpen} undo={Doc.UndoDepth}");
        bool closed = ElemClickItem(ContextItemId.MoreMath); SettleFrames(6);
        ElemFuncInterval.EffectiveInterval(s, out float x1, out float x2);
        c.Ok("区间最值·默认区间 [-1,1.8]、左右手柄落在 x 轴 (x₁,0)/(x₂,0)",
            closed && ElemNear(x1, -1f, 0.02f) && ElemNear(x2, 1.8f, 0.02f)
            && ElemNear(ElemMathOfPoint(s, ElemFuncInterval.HandleLocal(s, true)).u, x1, 0.01f)
            && ElemNear(ElemMathOfPoint(s, ElemFuncInterval.HandleLocal(s, false)).u, x2, 0.01f),
            $"closed={closed} interval=[{x1:F2},{x2:F2}]");
        var da = ElemBatch2PressDrag(s, ShapeHandle.FuncIntervalA, ElemLocalOfMath(s, -0.5f, 0f));
        string ra = ElemFuncInterval.FormatReadout(true, da.Value);
        c.Ok("区间最值·拖左边界 x₁ -1→-0.5：读数 x₁ = -0.5、幽灵同步",
            da.Took && da.Dragging && da.SameStroke && da.Readout == VertexReadoutKind.FuncIntervalA
            && ElemNear(da.Value, -0.5f, 0.02f) && ElemNear(da.IntervalA, -0.5f, 0.02f)
            && float.IsNaN(da.IntervalB) && ra == "x₁ = -0.5",
            $"took={da.Took} read={da.Readout} v={da.Value:F2} prevA={da.IntervalA:F2} text={ra}");
        EndSelectionGestureForTest(); SettleFrames(12);
        ElemFuncInterval.EffectiveInterval(s, out x1, out x2);
        c.Ok("区间最值·左边界松手：FuncIntervalA=-0.5、区间 [-0.5,1.8]、一步撤销",
            ElemNear(s.FuncIntervalA, -0.5f, 0.02f) && float.IsNaN(s.FuncIntervalB)
            && ElemNear(x1, -0.5f, 0.02f) && ElemNear(x2, 1.8f, 0.02f) && Doc.UndoDepth == 2,
            $"A={s.FuncIntervalA:F2} B={s.FuncIntervalB} interval=[{x1:F2},{x2:F2}] undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        ElemFuncInterval.EffectiveInterval(s, out x1, out x2);
        c.Ok("区间最值·撤销左边界：回默认 [-1,1.8]、撤销栈回 1",
            float.IsNaN(s.FuncIntervalA) && ElemNear(x1, -1f, 0.02f) && ElemNear(x2, 1.8f, 0.02f) && Doc.UndoDepth == 1,
            $"A={s.FuncIntervalA} interval=[{x1:F2},{x2:F2}] undo={Doc.UndoDepth}");
        var db = ElemBatch2PressDrag(s, ShapeHandle.FuncIntervalB, ElemLocalOfMath(s, 2.5f, 0f));
        string rb = ElemFuncInterval.FormatReadout(false, db.Value);
        c.Ok("区间最值·拖右边界 x₂ 1.8→2.5：读数 x₂ = 2.5、幽灵同步",
            db.Took && db.Dragging && db.SameStroke && db.Readout == VertexReadoutKind.FuncIntervalB
            && ElemNear(db.Value, 2.5f, 0.02f) && ElemNear(db.IntervalB, 2.5f, 0.02f)
            && rb == "x₂ = 2.5",
            $"took={db.Took} read={db.Readout} v={db.Value:F2} prevB={db.IntervalB:F2} text={rb}");
        EndSelectionGestureForTest(); SettleFrames(12);
        ElemFuncInterval.EffectiveInterval(s, out x1, out x2);
        c.Ok("区间最值·右边界松手：FuncIntervalB=2.5、区间 [-1,2.5]、一步撤销",
            ElemNear(s.FuncIntervalB, 2.5f, 0.02f) && float.IsNaN(s.FuncIntervalA)
            && ElemNear(x1, -1f, 0.02f) && ElemNear(x2, 2.5f, 0.02f) && Doc.UndoDepth == 2,
            $"A={s.FuncIntervalA} B={s.FuncIntervalB:F2} interval=[{x1:F2},{x2:F2}] undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        ElemFuncInterval.EffectiveInterval(s, out x1, out x2);
        c.Ok("区间最值·撤销右边界：回默认 [-1,1.8]、撤销栈回 1",
            float.IsNaN(s.FuncIntervalB) && ElemNear(x1, -1f, 0.02f) && ElemNear(x2, 1.8f, 0.02f) && Doc.UndoDepth == 1,
            $"B={s.FuncIntervalB} interval=[{x1:F2},{x2:F2}] undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncBatch2IntervalClampTests()
    {
        var c = new ElemCheck();
        var s = ElemPilot(Tool.Quadratic, StrokeKind.Quadratic);
        ElemSelect(s);
        bool on = ElemClickItem(ContextItemId.MoreMath) && ElemClickMoreRow(ContextItemId.FuncInterval); SettleFrames(10);
        bool closed = ElemClickItem(ContextItemId.MoreMath); SettleFrames(6);
        var da = ElemBatch2PressDrag(s, ShapeHandle.FuncIntervalA, ElemLocalOfMath(s, 3f, 0f));
        EndSelectionGestureForTest(); SettleFrames(12);
        ElemFuncInterval.EffectiveInterval(s, out float x1, out float x2);
        c.Ok("区间最值·左边界拖过右边界：夹到 x₂−0.15、始终保持 x₁ < x₂、一步撤销",
            on && closed && da.Took && da.Readout == VertexReadoutKind.FuncIntervalA
            && ElemNear(da.Value, 1.65f, 0.02f) && ElemNear(s.FuncIntervalA, 1.65f, 0.02f)
            && x1 < x2 && ElemNear(x2 - x1, 0.15f, 0.02f) && Doc.UndoDepth == 2,
            $"A={s.FuncIntervalA:F2} interval=[{x1:F2},{x2:F2}] undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        ElemFuncInterval.EffectiveInterval(s, out x1, out x2);
        c.Ok("区间最值·撤销越界左边界：回默认 [-1,1.8]",
            float.IsNaN(s.FuncIntervalA) && ElemNear(x1, -1f, 0.02f) && ElemNear(x2, 1.8f, 0.02f) && Doc.UndoDepth == 1,
            $"interval=[{x1:F2},{x2:F2}] undo={Doc.UndoDepth}");
        var db = ElemBatch2PressDrag(s, ShapeHandle.FuncIntervalB, ElemLocalOfMath(s, -2.5f, 0f));
        EndSelectionGestureForTest(); SettleFrames(12);
        ElemFuncInterval.EffectiveInterval(s, out x1, out x2);
        c.Ok("区间最值·右边界拖过左边界：夹到 x₁+0.15、始终保持 x₁ < x₂、一步撤销",
            db.Took && db.Readout == VertexReadoutKind.FuncIntervalB
            && ElemNear(db.Value, -0.85f, 0.02f) && ElemNear(s.FuncIntervalB, -0.85f, 0.02f)
            && x1 < x2 && ElemNear(x2 - x1, 0.15f, 0.02f) && Doc.UndoDepth == 2,
            $"B={s.FuncIntervalB:F2} interval=[{x1:F2},{x2:F2}] undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        ElemFuncInterval.EffectiveInterval(s, out x1, out x2);
        c.Ok("区间最值·撤销越界右边界：回默认 [-1,1.8]",
            float.IsNaN(s.FuncIntervalB) && ElemNear(x1, -1f, 0.02f) && ElemNear(x2, 1.8f, 0.02f) && Doc.UndoDepth == 1,
            $"interval=[{x1:F2},{x2:F2}] undo={Doc.UndoDepth}");
        return c.Done();
    }

    // ===================== 三角函数统一面板 =====================
    private (int pass, int fail) ElemFuncBatch2TrigPanelTests()
    {
        var c = new ElemCheck();
        var sine = ElemBatch2Wave(Tool.Sine, StrokeKind.Sine, 480f, 100f);
        ElemSelect(sine);
        var L0 = UnifiedPanelLayoutNow();
        c.Ok("三角函数·正弦接入统一面板：[✕][坐标系][▶演示][图像变换][⌄更多] 10 条、无 [T▾] 周期下拉",
            UnifiedPanelActive && L0 != null && L0.Kind == PilotKind.TrigWave && L0.ItemCount == 10
            && UnifiedShapePanel.FindItem(L0, ContextItemId.Axes) == 1
            && UnifiedShapePanel.FindItem(L0, ContextItemId.Demo) == 2
            && UnifiedShapePanel.FindItem(L0, ContextItemId.FuncTransform) == 3
            && UnifiedShapePanel.FindItem(L0, ContextItemId.MoreMath) == 4
            && UnifiedShapePanel.FindItem(L0, ContextItemId.TrigPeriods) < 0
            && UnifiedShapePanel.DropdownItemFor(PilotKind.TrigWave) == ContextItemId.None,
            L0 == null ? "layout null" : $"active={UnifiedPanelActive} kind={L0.Kind} items={L0.ItemCount}");
        bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
        var Lm = UnifiedPanelLayoutNow();
        c.Ok("正弦·「更多」= 五点标注 / 解析式 / 网格 / 区间最值 / 切线 5 行",
            more && ConicPanel.MoreOpen && Lm != null && Lm.MoreCount == 5
            && Lm.MoreIds[0] == ContextItemId.TrigKeyPoints
            && Lm.MoreIds[1] == ContextItemId.FuncFormula
            && Lm.MoreIds[2] == ContextItemId.AxesGrid
            && Lm.MoreIds[3] == ContextItemId.FuncInterval
            && Lm.MoreIds[4] == ContextItemId.FuncTangent,
            Lm == null ? "layout null" : $"more={more} open={ConicPanel.MoreOpen} rows={Lm.MoreCount}");
        bool key = ElemClickMoreRow(ContextItemId.TrigKeyPoints); SettleFrames(10);
        var dots = true;
        var aux = sine.AuxLocalBounds();
        var keys = ElemFuncTrig.QuarterKeyPointsLocal(sine);
        if (keys.Count < 5) dots = false;
        foreach (var q in keys)
            dots &= aux.Inflate(0.5f).Contains(q.X, q.Y);
        c.Ok("正弦·更多→五点标注：FocusTriangle 开、可见窗口关键点入辅助范围、弹层保持、一步撤销",
            key && sine.FocusTriangle && UnifiedShapePanel.IsToggleOn(sine, ContextItemId.TrigKeyPoints)
            && UnifiedShapePanel.DisplayOn(sine, ContextItemId.TrigKeyPoints)
            && dots && keys.Count >= 5 && ConicPanel.MoreOpen && Doc.UndoDepth == 1,
            $"key={key} tri={sine.FocusTriangle} keys={keys.Count} dots={dots} moreOpen={ConicPanel.MoreOpen} undo={Doc.UndoDepth}");
        bool grid = ElemClickMoreRow(ContextItemId.AxesGrid); SettleFrames(10);
        var hs = new ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(sine, hs);
        int lines = ConicAuxGeometry.AxesGridPolylines(sine).Count;
        c.Ok("正弦·更多→网格：坐标系自动开、网格线生成、FuncParam/四轴端/Vertex3 出现、一步撤销×2",
            grid && sine.ShowAxes && sine.Grid
            && UnifiedShapePanel.IsToggleOn(sine, ContextItemId.AxesGrid)
            && lines > 0 && hn == 6 && hs[0] == ShapeHandle.FuncParam
            && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
            && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom
            && hs[5] == ShapeHandle.Vertex3
            && ConicPanel.MoreOpen && Doc.UndoDepth == 3,
            $"grid={grid} axes={sine.ShowAxes} gridField={sine.Grid} lines={lines} hn={hn} moreOpen={ConicPanel.MoreOpen} undo={Doc.UndoDepth}");
        bool closed = ElemClickItem(ContextItemId.MoreMath); SettleFrames(6);
        var c0 = UnifiedPanelLayoutNow().Card;
        bool off = ElemClickItem(ContextItemId.Axes); SettleFrames(15);
        var c1 = UnifiedPanelLayoutNow().Card;
        int linesOff = ConicAuxGeometry.AxesGridPolylines(sine).Count;
        bool offOk = off && !sine.ShowAxes && !UnifiedShapePanel.IsToggleOn(sine, ContextItemId.Axes)
            && !UnifiedShapePanel.IsToggleOn(sine, ContextItemId.AxesGrid) && linesOff == 0;
        bool on = ElemClickItem(ContextItemId.Axes); SettleFrames(15);
        var c2 = UnifiedPanelLayoutNow().Card;
        bool onOk = on && sine.ShowAxes && UnifiedShapePanel.IsToggleOn(sine, ContextItemId.Axes)
            && UnifiedShapePanel.IsToggleOn(sine, ContextItemId.AxesGrid) && sine.Grid
            && ConicAuxGeometry.AxesGridPolylines(sine).Count > 0;
        c.Ok("正弦·开关坐标系面板不跳：卡片矩形完全一致、网格同步启停",
            closed && offOk && onOk && ElemRectNear(c0, c1) && ElemRectNear(c1, c2) && Doc.UndoDepth == 5,
            $"closed={closed} off={offOk} on={onOk} c0=({c0.MinX:F2},{c0.MinY:F2}) c1=({c1.MinX:F2},{c1.MinY:F2}) c2=({c2.MinX:F2},{c2.MinY:F2}) undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncBatch2TangentPanelTests()
    {
        var c = new ElemCheck();
        var tan = ElemBatch2Wave(Tool.Tangent, StrokeKind.Tangent, 120f, 140f);
        ElemSelect(tan);
        var L0 = UnifiedPanelLayoutNow();
        c.Ok("三角函数·正切接入统一面板：Kind=TrigTangent、10 条、含演示按钮、无周期下拉",
            UnifiedPanelActive && L0 != null && L0.Kind == PilotKind.TrigTangent && L0.ItemCount == 10
            && UnifiedShapePanel.FindItem(L0, ContextItemId.Axes) == 1
            && UnifiedShapePanel.FindItem(L0, ContextItemId.Demo) == 2
            && UnifiedShapePanel.FindItem(L0, ContextItemId.FuncTransform) == 3
            && UnifiedShapePanel.FindItem(L0, ContextItemId.MoreMath) == 4
            && UnifiedShapePanel.FindItem(L0, ContextItemId.TrigPeriods) < 0,
            L0 == null ? "layout null" : $"active={UnifiedPanelActive} kind={L0.Kind} items={L0.ItemCount}");
        bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
        var Lm = UnifiedPanelLayoutNow();
        c.Ok("正切·「更多」= 渐近线 / 解析式 / 网格 / 区间最值 / 切线 5 行",
            more && ConicPanel.MoreOpen && Lm != null && Lm.MoreCount == 5
            && Lm.MoreIds[0] == ContextItemId.Asymptote
            && Lm.MoreIds[1] == ContextItemId.FuncFormula
            && Lm.MoreIds[2] == ContextItemId.AxesGrid
            && Lm.MoreIds[3] == ContextItemId.FuncInterval
            && Lm.MoreIds[4] == ContextItemId.FuncTangent,
            Lm == null ? "layout null" : $"more={more} rows={Lm.MoreCount}");
        var asym = ElemFuncGeometry.AsymptoteLines(tan);
        var aux0 = tan.AuxLocalBounds().Inflate(0.5f);
        bool inAux0 = asym.Count == 2;
        foreach (var (a, b) in asym)
            inAux0 &= aux0.Contains(a.X, a.Y) && aux0.Contains(b.X, b.Y);
        bool off = ElemClickMoreRow(ContextItemId.Asymptote); SettleFrames(10);
        c.Ok("正切·新建默认开渐近线；更多→渐近线关闭：辅助范围收起、弹层保持、一步撤销",
            off && !tan.ShowAsymptotes
            && !UnifiedShapePanel.IsToggleOn(tan, ContextItemId.Asymptote)
            && !UnifiedShapePanel.DisplayOn(tan, ContextItemId.Asymptote)
            && tan.AuxLocalBounds().IsEmpty && inAux0 && ConicPanel.MoreOpen && Doc.UndoDepth == 1,
            $"off={off} asym={tan.ShowAsymptotes} empty={tan.AuxLocalBounds().IsEmpty} inAux0={inAux0} moreOpen={ConicPanel.MoreOpen} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("正切·撤销渐近线关闭：ShowAsymptotes 恢复开、两条渐近线回辅助范围",
            tan.ShowAsymptotes && UnifiedShapePanel.IsToggleOn(tan, ContextItemId.Asymptote)
            && ElemFuncGeometry.AsymptoteLines(tan).Count == 2 && Doc.UndoDepth == 0,
            $"asym={tan.ShowAsymptotes} undo={Doc.UndoDepth}");
        return c.Done();
    }

    // ===================== 三角函数：多周期下拉 + 坐标系 X 轴延展 =====================
    private bool ElemClickDropdownRow(int row)
    {
        var L = UnifiedPanelLayoutNow();
        if (L == null || row < 0 || row >= L.DropdownCount) return false;
        var r = L.DropdownRows[row];
        bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        return took;
    }

    private (int pass, int fail) ElemFuncBatch2TrigPeriodsExtendTests()
    {
        var c = new ElemCheck();
        var sine = ElemBatch2Wave(Tool.Sine, StrokeKind.Sine, 480f, 100f);
        sine.ShowAxes = true;
        sine.InvalidateMetrics();
        ElemSelect(sine);
        var L0 = UnifiedPanelLayoutNow();
        c.Ok("正弦·面板确认无 [T▾] 周期下拉（10 条）",
            UnifiedPanelActive && L0 != null && L0.Kind == PilotKind.TrigWave && L0.ItemCount == 10
            && UnifiedShapePanel.FindItem(L0, ContextItemId.TrigPeriods) < 0
            && UnifiedShapePanel.DropdownItemFor(PilotKind.TrigWave) == ContextItemId.None
            && UnifiedShapePanel.DropdownOptionCount(PilotKind.TrigWave) == 0,
            L0 == null ? "layout null" : $"items={L0.ItemCount} ddItem={UnifiedShapePanel.DropdownItemFor(PilotKind.TrigWave)}");

        sine.Grid = true;
        sine.InvalidateMetrics();
        ElemSelect(sine);
        var hs = new ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(sine, hs);
        var o = ElemFuncGeometry.OriginLocal(sine);
        float unit = ElemFuncGeometry.GridUnitLocal(sine);
        var h0 = SelectionHandles.ShapeHandleCanvasPosition(sine, ShapeHandle.AxisRight);
        var hLocal = SelectionHandles.ShapeHandleLocal(sine, ShapeHandle.AxisRight);
        var target = new Vector2(o.X + 660f, o.Y);
        var targetCanvas = Vector2.Transform(target, sine.Transform);
        float end0 = 0f;
        foreach (var p in ElemFuncGeometry.MainPolylines(sine)[0]) end0 = MathF.Max(end0, p.X);
        bool took = SelectionGestureForTest(h0.X, h0.Y);
        UpdateSelectionGestureForTest(targetCanvas.X, targetCanvas.Y);
        c.Ok("正弦·拖 +x 范围手柄：读数 +x=660/unit、幽灵字段同步",
            hn == 6 && hs[0] == ShapeHandle.FuncParam
            && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
            && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom
            && hs[5] == ShapeHandle.Vertex3
            && took && VertexDragging && VertexReadout == VertexReadoutKind.FuncRangeX
            && ElemNear(VertexReadoutValue, 660f / unit, 0.05f)
            && ElemNear(VertexPreviewPoints[1].X, o.X + 660f, 0.5f)
            && VertexPreviewStroke != null && VertexPreviewStroke.ShowAxes && VertexPreviewStroke.Grid,
            $"hn={hn} took={took} read={VertexReadout} v={VertexReadoutValue:F2}/{660f / unit:F2} px={VertexPreviewPoints?[1].X:F1}");
        EndSelectionGestureForTest(); SettleFrames(12);
        var linesAfter = ElemFuncGeometry.MainPolylines(sine);
        float end1 = 0f;
        foreach (var p in linesAfter[0]) end1 = MathF.Max(end1, p.X);
        c.Ok("正弦·松手落盘 +x 窗口：曲线续画到新右边界、一步撤销",
            ElemNear(sine.Points[1].X, o.X + 660f, 0.5f) && Doc.UndoDepth == 1
            && ElemNear(end1, o.X + 660f, 1.5f) && end1 > end0 + 100f
            && ElemNear(sine.FuncUnitLocal, unit, 0.01f),
            $"x={sine.Points[1].X:F1} end={end1:F1}/{o.X + 660f:F1} unit={sine.FuncUnitLocal:F2} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("正弦·撤销 +x 拖动：点表恢复、曲线恢复、撤销清空",
            ElemNear(sine.Points[1].X, o.X + 480f, 0.1f) && Doc.UndoDepth == 0,
            $"x={sine.Points[1].X:F1} undo={Doc.UndoDepth}");

        // 往左拖 -x：只改负半宽，露出负半轴。
        var hl = SelectionHandles.ShapeHandleCanvasPosition(sine, ShapeHandle.AxisLeft);
        bool tookL = SelectionGestureForTest(hl.X, hl.Y);
        var tgtL = Vector2.Transform(new Vector2(o.X - 100f, o.Y), sine.Transform);
        UpdateSelectionGestureForTest(tgtL.X, tgtL.Y);
        float readL = VertexReadoutValue;
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("正弦·拖 -x 范围手柄：负半轴露出、+x 视野不变、一步撤销",
            tookL && VertexReadout == VertexReadoutKind.FuncRangeX
            && ElemNear(readL, -100f / unit, 0.05f)
            && ElemNear(sine.FuncNegHalfX, 100f, 1.0f)
            && ElemNear(sine.Points[1].X, o.X + 480f, 0.1f) && Doc.UndoDepth == 1,
            $"took={tookL} read=-x {readL:F2} negX={sine.FuncNegHalfX:F1} x={sine.Points[1].X:F1} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        return c.Done();
    }

    // ===================== --elemfuncshow 第二批离屏出图 =====================
    private void ShapeElemFuncBatch2Show(string dir)
    {
        Directory.CreateDirectory(dir);
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var ink = new Color4(0.12f, 0.15f, 0.22f, 1f);
        Stroke Lin() => ElemShotStroke(Tool.Linear, StrokeKind.Linear, cx, cy, 220f, 170f, ink);
        Stroke Quad() => ElemShotStroke(Tool.Quadratic, StrokeKind.Quadratic, cx, cy, 220f, 170f, ink);
        Stroke Chk() => ElemShotStroke(Tool.CheckFunc, StrokeKind.CheckFunc, cx, cy, 220f, 170f, ink);
        Stroke RecExt() => ElemShotStroke(Tool.Reciprocal, StrokeKind.Reciprocal, cx, cy, 315.7143f, 170f, ink);
        Stroke Sine() => ElemShotStroke(Tool.Sine, StrokeKind.Sine, cx, cy, 480f, -100f, ink);
        Stroke Tan() => ElemShotStroke(Tool.Tangent, StrokeKind.Tangent, cx, cy, 120f, 140f, ink);

        ElemShot(dir, "elem2-reciprocal-range-ext", RecExt(), s =>
        {
            s.SetFuncParam(2f); s.SetFuncShowFormula(true); s.Grid = true; s.InvalidateMetrics();
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem2-linear-default", Lin(), s =>
        {
            s.SetFuncParam(1f); s.SetFuncParamB(1f); s.SetFuncShowFormula(true);
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem2-quadratic-demo", Quad(), s =>
        {
            s.SetFuncParam(1f); s.SetFuncParamB(0f); s.SetFuncParamC(-1f); s.SetFuncShowFormula(true);
            EnterConicDemo(s); s.ConicDemoPlaying = false; s.ConicDemoParam = 0.4f;
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem2-quadratic-interval", Quad(), s =>
        {
            s.SetFuncParam(1f); s.SetFuncParamB(0.5f); s.SetFuncParamC(-1.5f);
            s.SetFuncShowFormula(true); s.SetFuncShowInterval(true); s.SetFuncInterval(float.NaN, float.NaN);
            ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem2-check-demo", Chk(), s =>
        {
            s.SetFuncShowFormula(true);
            EnterConicDemo(s); s.ConicDemoPlaying = false; s.ConicDemoParam = 0.38f;
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem2-check-interval", Chk(), s =>
        {
            s.SetFuncShowFormula(true); s.SetFuncShowInterval(true); s.SetFuncInterval(float.NaN, float.NaN);
            s.Grid = true; s.InvalidateMetrics();
            ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem2-sine-panel-5pt", Sine(), s =>
        {
            s.ShowAxes = true; s.SetFocusTriangle(true); s.Grid = true; s.InvalidateMetrics();
            ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem2-tangent-panel", Tan(), s =>
        {
            s.ShowAxes = true; s.SetShowAsymptotes(true); s.InvalidateMetrics();
            ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++;
        });
    }
}
