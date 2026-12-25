// [职责] 统一架构收口·阶段 B E2E：7 类初等函数 + 正弦/余弦统一描点/五点演示、幂函数五线对比面板开关与一步撤销。
// [测试] --elemfunctest
using System;
using System.Numerics;
using InkEngine;

namespace InkTeach;

internal sealed partial class App
{
    private (int pass, int fail) ElemFuncStageBPlotDemoTests()
    {
        var c = new ElemCheck();
        var cases = new (string Tag, Tool Tool, StrokeKind Kind, PilotKind Pk, string Readout)[]
        {
            ("反比例", Tool.Reciprocal, StrokeKind.Reciprocal, PilotKind.Reciprocal, "描点作图：双曲线两支"),
            ("指数", Tool.Exponential, StrokeKind.Exponential, PilotKind.Exponential, "描点作图：过定点 (0, 1)"),
            ("对数", Tool.Logarithmic, StrokeKind.Logarithmic, PilotKind.Logarithmic, "描点作图：过定点 (1, 0)"),
            ("幂函数", Tool.PowerFunc, StrokeKind.PowerFunc, PilotKind.PowerFunc, "描点作图：过定点 (1, 1)"),
            ("一次函数", Tool.Linear, StrokeKind.Linear, PilotKind.Linear, "描点作图：过定点 (0, 1)"),
            ("二次函数", Tool.Quadratic, StrokeKind.Quadratic, PilotKind.Quadratic, "描点作图：顶点 (0, -1)"),
            ("对勾函数", Tool.CheckFunc, StrokeKind.CheckFunc, PilotKind.CheckFunc, "描点作图：拐点 (1, 2)"),
        };
        foreach (var cs in cases)
        {
            var s = ElemPilot(cs.Tool, cs.Kind);
            ElemSelect(s);
            bool demoItem = ElemClickItem(ContextItemId.Demo); SettleFrames(25);
            var L = UnifiedPanelLayoutNow();
            var samples = ElemFuncDemo.PlotSamplePoints(s);
            bool keyOk = cs.Kind == StrokeKind.Reciprocal
                ? samples.Count >= 4 && samples.Exists(x => x.U > 0f) && samples.Exists(x => x.U < 0f)
                : samples.Exists(x => x.IsKey);
            bool forcedOff = !UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.FuncAreaRect)
                && !UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.FuncInverse)
                && !UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.Asymptote);
            c.Ok($"{cs.Tag}·▶ 演示：统一读数「{cs.Readout}」、样本就绪、不强制辅助项、0 撤销",
                demoItem && s.ConicDemoOn && s.ConicDemoPlaying && ElemFuncDemo.Supports(s)
                && UnifiedShapePanel.KindOf(s) == cs.Pk
                && ElemFuncDemo.Readout(s) == cs.Readout && keyOk && forcedOff
                && L != null && !L.ExtraRect.IsEmpty && Doc.UndoDepth == 0
                && UnifiedPanelActive && Doc.Selected.Count == 1,
                $"demo={s.ConicDemoOn} read={ElemFuncDemo.Readout(s)} samples={samples.Count} key={keyOk} "
                + $"extra={(L != null && !L.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
            bool moreProbe = ElemClickItem(ContextItemId.MoreMath); SettleFrames(6);
            ElemClickItem(ContextItemId.MoreMath); SettleFrames(4);
            bool exitDemo = ElemClickItem(ContextItemId.Demo); SettleFrames(20);
            var Le = UnifiedPanelLayoutNow();
            c.Ok($"{cs.Tag}·退出演示：运行态干净、第二行收起、0 额外撤销",
                moreProbe && exitDemo && !s.ConicDemoOn && !s.ConicDemoPlaying
                && Le != null && Le.ExtraRect.IsEmpty && Doc.UndoDepth == 0 && Doc.Selected.Count == 1,
                $"exit={exitDemo} demo={s.ConicDemoOn} extra={(Le != null && !Le.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        }

        foreach (var (tag, tool, kind) in new[]
                 {
                     ("正弦", Tool.Sine, StrokeKind.Sine),
                     ("余弦", Tool.Cosine, StrokeKind.Cosine),
                 })
        {
            var w = ElemBatch2Wave(tool, kind, 480f, 100f);
            ElemSelect(w);
            bool demo = ElemClickItem(ContextItemId.Demo); SettleFrames(25);
            var L = UnifiedPanelLayoutNow();
            var samples = ElemFuncDemo.PlotSamplePoints(w);
            string[] labels = { "0", "π/2", "π", "3π/2", "2π" };
            bool sampleOk = samples.Count == 5;
            for (int i = 0; i < 5 && sampleOk; i++)
            {
                float u = i * MathF.PI * 0.5f;
                float v = kind == StrokeKind.Sine ? MathF.Sin(u) : MathF.Cos(u);
                var (mu, mv) = ElemMathOfPoint(w, samples[i].Local);
                sampleOk &= samples[i].Label == labels[i]
                    && ElemNear(mu, u, 0.03f) && ElemNear(mv, v, 0.03f);
            }
            c.Ok($"{tag}·▶ 演示：五点作图法读数、5 个相位点就绪、第二行、0 撤销",
                demo && w.ConicDemoOn && w.ConicDemoPlaying && ElemFuncDemo.Supports(w)
                && ElemFuncDemo.Readout(w) == "五点作图法" && sampleOk
                && L != null && !L.ExtraRect.IsEmpty && Doc.UndoDepth == 0 && UnifiedPanelActive,
                $"demo={w.ConicDemoOn} read={ElemFuncDemo.Readout(w)} samples={samples.Count} extra={(L != null && !L.ExtraRect.IsEmpty)}");
            var segs = ElemFuncDemo.PlotTracePolylines(w, 0.94f);
            var main = ElemFuncGeometry.MainPolylines(w);
            c.Ok($"{tag}·五点作图连线：Phase2 覆盖可见窗口并从左→右推进",
                segs.Count >= 1 && main.Count >= 1 && segs[0].Count >= 2
                && Vector2.Distance(segs[0][0], main[0][0]) < 0.05f
                && Vector2.Distance(segs[0][segs[0].Count - 1], main[0][^1]) < 0.1f,
                $"segments={segs.Count} pts={(segs.Count > 0 ? segs[0].Count : 0)}");
            bool exit = ElemClickItem(ContextItemId.Demo); SettleFrames(20);
            c.Ok($"{tag}·退出演示：演示态干净、第二行收起、0 撤销",
                exit && !w.ConicDemoOn && !w.ConicDemoPlaying && Doc.UndoDepth == 0,
                $"exit={exit} demo={w.ConicDemoOn} undo={Doc.UndoDepth}");
        }

        // 正弦演示中拖波峰手柄改 A/ω：幽灵同步、落盘一步撤销、退出演示后无残影态重置。
        var sine = ElemBatch2Wave(Tool.Sine, StrokeKind.Sine, 480f, 200f);
        ElemSelect(sine);
        bool sDemo = ElemClickItem(ContextItemId.Demo); SettleFrames(20);
        sine.ConicDemoPlaying = false; SettleFrames(10);
        var drag = ElemBatch2PressDrag(sine, ShapeHandle.FuncParam,
            ElemLocalOfMath(sine, MathF.PI * 0.25f, 2f));
        EndSelectionGestureForTest(); SettleFrames(15);
        c.Ok("正弦·演示中拖波峰改 A/ω：幽灵预览同步、仍处演示、一步撤销",
            sDemo && drag.Took && drag.Dragging && drag.SameStroke && sine.ConicDemoOn
            && ElemNear(sine.FuncParam, 2f, 0.05f) && ElemNear(sine.FuncParamB, 2f, 0.05f)
            && ElemFuncGeometry.FormatFormula(sine) == "y = 2sin(2x)"
            && Doc.UndoDepth == 1 && UnifiedPanelActive && Doc.Selected.Count == 1,
            $"demo={sine.ConicDemoOn} A={sine.FuncParam:F2} w={sine.FuncParamB:F2} dragging={drag.Dragging} undo={Doc.UndoDepth}");
        bool exit2 = ElemClickItem(ContextItemId.Demo); SettleFrames(20);
        c.Ok("正弦·演示中拖波峰后退出：演示态干净、撤销栈保留",
            exit2 && !sine.ConicDemoOn && Doc.UndoDepth == 1,
            $"exit={exit2} demo={sine.ConicDemoOn} undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncStageBPowerFiveLinesTests()
    {
        var c = new ElemCheck();
        var p = ElemPilot(Tool.PowerFunc, StrokeKind.PowerFunc);
        ElemSelect(p);
        bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(10);
        var Lm = UnifiedPanelLayoutNow();
        int row = -1;
        if (Lm != null) for (int i = 0; i < Lm.MoreCount; i++)
            if (Lm.MoreIds[i] == ContextItemId.FuncFourCompare) row = i;
        c.Ok("幂函数·「更多」溢出首行「五线对比」、标签按种类显示",
            more && ConicPanel.MoreOpen && Lm != null && Lm.MoreCount == 5 && row == 0
            && UnifiedShapePanel.ToggleLabel(p, ContextItemId.FuncFourCompare) == "五线对比"
            && UnifiedShapePanel.KindOf(ContextItemId.FuncFourCompare) == ContextItemKind.Toggle,
            Lm == null ? "layout null" : $"more={more} rows={Lm.MoreCount} row={row} label={UnifiedShapePanel.ToggleLabel(p, ContextItemId.FuncFourCompare)}");
        bool on = ElemClickMoreRow(ContextItemId.FuncFourCompare); SettleFrames(12);
        c.Ok("幂函数·点「五线对比」：开关亮、弹层保持、一步撤销、曲线采样 5 条且共过 (1,1)",
            on && p.FuncShowFourCompare && UnifiedShapePanel.IsToggleOn(p, ContextItemId.FuncFourCompare)
            && UnifiedShapePanel.DisplayOn(p, ContextItemId.FuncFourCompare)
            && !UnifiedShapePanel.IsForcedOnByDemo(p, ContextItemId.FuncFourCompare)
            && ConicPanel.MoreOpen && Doc.UndoDepth == 1
            && ElemFuncCompare.CurvePolylines(p).Count == 5
            && ElemFuncCompare.Intersections(p).Count == 1
            && ElemFuncCompare.Intersections(p)[0].InBox,
            $"on={on} field={p.FuncShowFourCompare} more={ConicPanel.MoreOpen} undo={Doc.UndoDepth} curves={ElemFuncCompare.CurvePolylines(p).Count}");
        var aux = p.AuxLocalBounds();
        var box = ElemFuncGeometry.BoxLocal(p);
        c.Ok("幂函数·五线对比开启后曲线与标签整框计入 AuxLocalBounds",
            aux.Inflate(0.5f).Contains(box.MinX, box.MinY)
            && aux.Inflate(0.5f).Contains(box.MaxX, box.MaxY)
            && aux.Inflate(0.5f).Contains(ElemFuncCompare.Intersections(p)[0].Local.X, ElemFuncCompare.Intersections(p)[0].Local.Y),
            $"aux=({aux.MinX:F1},{aux.MinY:F1})-({aux.MaxX:F1},{aux.MaxY:F1}) box=({box.MinX:F1},{box.MinY:F1})-({box.MaxX:F1},{box.MaxY:F1})");
        Doc.Undo(); SettleFrames(10);
        c.Ok("幂函数·撤销五线对比：回关、曲线/选中保留、撤销清空",
            !p.FuncShowFourCompare && !UnifiedShapePanel.DisplayOn(p, ContextItemId.FuncFourCompare)
            && Doc.UndoDepth == 0 && Doc.Selected.Count == 1 && UnifiedPanelActive,
            $"field={p.FuncShowFourCompare} undo={Doc.UndoDepth}");
        Doc.Redo(); SettleFrames(10);
        c.Ok("幂函数·重做五线对比：恢复开启、一步撤销",
            p.FuncShowFourCompare && Doc.UndoDepth == 1, $"field={p.FuncShowFourCompare} undo={Doc.UndoDepth}");
        return c.Done();
    }
}
