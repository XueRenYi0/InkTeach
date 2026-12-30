// [职责] 统一架构收口·阶段 B 单元测试：7 类初等函数 + 正弦/余弦统一演示口径、幂函数五线对比采样/共点/面板撤销。
// [测试] --unittest ElemFuncStageB
using System;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsElemFuncStageB
{
    private static Stroke MakeFunc(Tool tool, StrokeKind kind)
    {
        var s = new Stroke
        {
            Tool = tool,
            Kind = kind,
            Color = new Color4(0.1f, 0.1f, 0.1f, 1f),
            Width = 2f,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.AddPoint(190f, 190f, 1f, 0);
        return s;
    }

    private static Stroke MakeWave(Tool tool, StrokeKind kind)
    {
        var s = new Stroke
        {
            Tool = tool,
            Kind = kind,
            Color = new Color4(0.1f, 0.1f, 0.1f, 1f),
            Width = 2f,
            ShowAxes = true,
            ShowAsymptotes = kind == StrokeKind.Tangent,
        };
        s.AddPoint(300f, 1000f, 1f, 0);
        if (kind == StrokeKind.Tangent)
            s.AddPoint(420f, 860f, 1f, 0);
        else
            s.AddPoint(300f + 40f * ElemFuncTrig.SineCosRightMaxU, 900f, 1f, 0);
        s.SetFuncUnitLocal(40f);
        ElemFuncTrig.ApplyCreationView(s, keepUnit: true);
        return s;
    }

    private static (float u, float v) MathOf(Stroke s, Vector2 local)
    {
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return ((local.X - o.X) / unit, -(local.Y - o.Y) / unit);
    }

    private static bool Near(float a, float b, float tol = 0.0001f) => MathF.Abs(a - b) <= tol;

    private static bool InBox(Stroke s, Vector2 local, float tol = 0.02f)
    {
        var box = ElemFuncGeometry.BoxLocal(s);
        return local.X >= box.MinX - tol && local.X <= box.MaxX + tol
            && local.Y >= box.MinY - tol && local.Y <= box.MaxY + tol;
    }

    [UnitTest]
    internal static void ElemFuncStageB_UnifiedDemo_AllKinds_AndTrig()
    {
        foreach (var kind in new[]
                 {
                     StrokeKind.Reciprocal, StrokeKind.Exponential, StrokeKind.Logarithmic,
                     StrokeKind.PowerFunc, StrokeKind.Linear, StrokeKind.Quadratic,
                     StrokeKind.CheckFunc, StrokeKind.Sine, StrokeKind.Cosine,
                     StrokeKind.Tangent, StrokeKind.Wave,
                 })
            Check.True(ElemFuncDemo.Supports(kind), $"{kind} 应支持统一演示", file: "StageB");
        Check.Equal("描点作图：过定点 (0, 0)",
            ElemFuncDemo.Readout(MakeWave(Tool.Tangent, StrokeKind.Tangent)), file: "StageB");

        var lin = MakeFunc(Tool.Linear, StrokeKind.Linear);
        Check.Equal("描点作图：过定点 (0, 1)", ElemFuncDemo.Readout(lin), file: "StageB");
        lin.FuncParamB = 3.5f;
        Check.Equal("描点作图：过定点 (0, 3.5)", ElemFuncDemo.Readout(lin), file: "StageB");
        lin.FuncParamB = 1f;
        var ls = ElemFuncDemo.PlotSamplePoints(lin);
        Check.True(ls.Count == 5 && ls[0].U == -2f && ls[4].U == 2f
                   && ls.Exists(x => x.IsKey && Near(x.U, 0f, 0.01f) && Near(x.V, 1f, 0.01f))
                   && ls.TrueForAll(x => Near(x.V, x.U + 1f, 0.02f) && InBox(lin, x.Local)),
            $"一次函数描点应取 x∈{{-2..2}} 五点在框内且过 (0,1)，实际 {ls.Count}", file: "StageB");

        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        Check.Equal("描点作图：顶点 (0, -1)", ElemFuncDemo.Readout(quad), file: "StageB");
        quad.FuncParamB = 1f; quad.FuncParamC = 2f;
        Check.Equal("描点作图：顶点 (1, 2)", ElemFuncDemo.Readout(quad), file: "StageB");
        var qs = ElemFuncDemo.PlotSamplePoints(quad);
        Check.True(qs.Count >= 3 && qs.TrueForAll(x => InBox(quad, x.Local))
                   && qs.Exists(x => x.IsKey && Near(x.U, 1f, 0.01f) && Near(x.V, 2f, 0.01f))
                   && qs.TrueForAll(x => Near(x.V, (x.U - 1f) * (x.U - 1f) + 2f, 0.06f)),
            $"二次函数描点应以对称轴 h=1 为中心取框内五点且含顶点 (1,2)，实际 {qs.Count}", file: "StageB");

        var rec = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        Check.Equal("描点作图：双曲线两支", ElemFuncDemo.Readout(rec), file: "StageB");
        var rs = ElemFuncDemo.PlotSamplePoints(rec);
        Check.True(rs.Count == 6 && rs.Exists(x => x.U > 0f) && rs.Exists(x => x.U < 0f)
                   && rs.TrueForAll(x => Near(x.U * x.V, 2f, 0.05f) && InBox(rec, x.Local)),
            $"反比例描点应取 ±√k/±2√k/±0.5√k 六点且两支在框内，实际 {rs.Count}", file: "StageB");
        float lenRec = PolylineLength(ElemFuncDemo.PlotTraceLocal(rec, 0.60f));
        float lenRecFull = PolylineLength(ElemFuncDemo.PlotTraceLocal(rec, 0.94f));
        Check.True(lenRecFull > lenRec && lenRec > 0.1f, "反比例 Phase2 连线进度应单调增长", file: "StageB");
        var recSegs = ElemFuncDemo.PlotTracePolylines(rec, 0.94f);
        Check.Equal(2, recSegs.Count, file: "StageB");

        var pow = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        Check.Equal("描点作图：过定点 (1, 1)", ElemFuncDemo.Readout(pow), file: "StageB");
        var ps2 = ElemFuncDemo.PlotSamplePoints(pow);
        Check.True(ps2.Exists(x => x.IsKey && Near(x.U, 1f, 0.01f) && Near(x.V, 1f, 0.01f))
                   && ps2.TrueForAll(x => Near(x.V, x.U * x.U, 0.06f) && InBox(pow, x.Local)),
            $"幂函数 α=2 描点应满足 y=x² 且双环定点 (1,1)，实际 {ps2.Count}", file: "StageB");
        pow.FuncParam = 0.5f;
        pow.FuncUnitLocal = 20f;   // 放大四向视野让 {0,0.25,1,2,4} 全部落在框内
        pow.InvalidateMetrics();
        var ph = ElemFuncDemo.PlotSamplePoints(pow);
        Check.True(ph.Count == 5 && ph.TrueForAll(x => Near(x.V, MathF.Sqrt(x.U), 0.05f) && InBox(pow, x.Local))
                   && ph.Exists(x => x.IsKey && Near(x.U, 1f, 0.01f) && Near(x.V, 1f, 0.01f)),
            $"幂函数 α≈1/2 描点应取 {{0,0.25,1,2,4}} 五点，实际 {ph.Count}", file: "StageB");
        pow.FuncUnitLocal = float.NaN;
        pow.FuncParam = -1f;
        pow.InvalidateMetrics();
        var pn = ElemFuncDemo.PlotSamplePoints(pow);
        Check.True(pn.Count == 5 && pn.Exists(x => x.U > 0f) && pn.Exists(x => x.U < 0f)
                   && pn.Exists(x => x.IsKey && Near(x.U, 1f, 0.01f) && Near(x.V, 1f, 0.01f))
                   && pn.TrueForAll(x => Near(x.U * x.V, 1f, 0.05f) && InBox(pow, x.Local)),
            $"幂函数 α<0 描点应覆盖两支特征点且双环 (1,1)，实际 {pn.Count}", file: "StageB");

        var chk = MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc);
        Check.Equal("描点作图：拐点 (1, 2)", ElemFuncDemo.Readout(chk), file: "StageB");
        var cs = ElemFuncDemo.PlotSamplePoints(chk);
        Check.True(cs.Count == 6 && cs.Exists(x => x.IsKey && Near(x.U, 1f, 0.02f) && Near(x.V, 2f, 0.05f))
                   && cs.Exists(x => x.U > 0f) && cs.Exists(x => x.U < 0f)
                   && cs.TrueForAll(x => Near(x.V, x.U + 1f / x.U, 0.06f) && InBox(chk, x.Local)),
            $"对勾描点应覆盖两支且双环第一象限拐点 (1,2)，实际 {cs.Count}", file: "StageB");

        foreach (var kind in new[] { StrokeKind.Sine, StrokeKind.Cosine })
        {
            var w = MakeWave(kind == StrokeKind.Sine ? Tool.Sine : Tool.Cosine, kind);
            Check.Equal("五点作图法", ElemFuncDemo.Readout(w), file: "StageB");
            var ws = ElemFuncDemo.PlotSamplePoints(w);
            string[] labels = { "0", "π/2", "π", "3π/2", "2π" };
            Check.Equal(5, ws.Count, file: "StageB");
            for (int i = 0; i < 5; i++)
            {
                float u = i * MathF.PI * 0.5f;
                float v = kind == StrokeKind.Sine ? MathF.Sin(u) : MathF.Cos(u);
                var (mu, mv) = MathOf(w, ws[i].Local);
                Check.True(ws[i].Label == labels[i]
                           && MathF.Abs(mu - u) < 0.02f && MathF.Abs(mv - v) < 0.02f,
                    $"{kind} 第 {i} 个五点样本相位标签/位置应正确", file: "StageB");
            }
            float lenA = PolylineLength(ElemFuncDemo.PlotTraceLocal(w, 0.60f));
            float lenFull = PolylineLength(ElemFuncDemo.PlotTraceLocal(w, 0.94f));
            var traceAll = ElemFuncDemo.PlotTracePolylines(w, 0.94f);
            var main = ElemFuncGeometry.MainPolylines(w);
            Check.True(lenFull > lenA && lenA > 0.1f && traceAll.Count >= 1 && main.Count >= 1
                       && Vector2.Distance(traceAll[0][0], main[0][0]) < 0.05f
                       && Vector2.Distance(traceAll[0][^1], main[0][^1]) < 0.1f,
                $"{kind} 五点作图连线应覆盖可见窗口波形并向右推进，实际 {lenA:F1}->{lenFull:F1}", file: "StageB");
        }

        // Enter/Exit/Advance 统一 3 阶段周期，无撤销字段参与；正弦同样受支持。
        int rev = lin.Revision;
        ElemFuncDemo.Enter(lin);
        Check.True(lin.ConicDemoOn && lin.ConicDemoPlaying && lin.ConicDemoParam == 0f && lin.Revision > rev,
            "统一演示 Enter 从 Phase1 起点开始且抬 Revision", file: "StageB");
        ElemFuncDemo.Advance(lin, 0.55f);
        Check.Near(0.1f, ElemFuncDemo.PlotProgress(lin), 0.002f, file: "StageB");
        ElemFuncDemo.Exit(lin);
        Check.True(!lin.ConicDemoOn && !lin.ConicDemoPlaying, "统一演示 Exit 关闭运行态", file: "StageB");
    }

    [UnitTest]
    internal static void ElemFuncStageB_PowerFiveLines_CompareSamplingAndUndo()
    {
        Check.True(ElemFuncCompare.PowerAlphas.Length == 5
                   && Near(ElemFuncCompare.PowerAlphas[0], 1f) && Near(ElemFuncCompare.PowerAlphas[1], 2f)
                   && Near(ElemFuncCompare.PowerAlphas[2], 3f) && Near(ElemFuncCompare.PowerAlphas[3], 0.5f)
                   && Near(ElemFuncCompare.PowerAlphas[4], -1f),
            "五线对比经典幂指数应为 {1,2,3,1/2,-1}", file: "StageB");
        Check.True(Near(ElemFuncCompare.PowerColors[0].R, 0.27f) && Near(ElemFuncCompare.PowerColors[0].G, 0.35f)
                   && Near(ElemFuncCompare.PowerColors[0].B, 0.39f)
                   && Near(ElemFuncCompare.PowerColors[1].R, 0.10f) && Near(ElemFuncCompare.PowerColors[1].G, 0.45f)
                   && Near(ElemFuncCompare.PowerColors[1].B, 0.91f)
                   && Near(ElemFuncCompare.PowerColors[2].R, 0.85f) && Near(ElemFuncCompare.PowerColors[2].G, 0.19f)
                   && Near(ElemFuncCompare.PowerColors[2].B, 0.15f)
                   && Near(ElemFuncCompare.PowerColors[3].R, 0.09f) && Near(ElemFuncCompare.PowerColors[3].G, 0.50f)
                   && Near(ElemFuncCompare.PowerColors[3].B, 0.22f)
                   && Near(ElemFuncCompare.PowerColors[4].R, 0.48f) && Near(ElemFuncCompare.PowerColors[4].G, 0.12f)
                   && Near(ElemFuncCompare.PowerColors[4].B, 0.64f),
            "五线对比 5 色应为深灰蓝 / 主蓝 / 深红 / 翠绿 / 雅紫", file: "StageB");
        Check.True(ElemFuncCompare.Formula(StrokeKind.PowerFunc, 0) == "y = x"
                   && ElemFuncCompare.Formula(StrokeKind.PowerFunc, 1) == "y = x²"
                   && ElemFuncCompare.Formula(StrokeKind.PowerFunc, 2) == "y = x³"
                   && ElemFuncCompare.Formula(StrokeKind.PowerFunc, 3) == "y = x^(1/2)"
                   && ElemFuncCompare.Formula(StrokeKind.PowerFunc, 4) == "y = x⁻¹",
            "五线对比解析式文案", file: "StageB");
        Check.True(ElemFuncCompare.IsCompareKind(StrokeKind.PowerFunc)
                   && ElemFuncCompare.CurveCountOf(StrokeKind.PowerFunc) == 5
                   && ElemFuncCompare.CurveCountOf(StrokeKind.Exponential) == 4,
            "五线对比曲线数 5 / 四线 4", file: "StageB");

        var p = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        var box = ElemFuncGeometry.BoxLocal(p);
        var curves = ElemFuncCompare.CurvePolylines(p);
        Check.Equal(5, curves.Count, file: "StageB");
        for (int i = 0; i < 5; i++)
        {
            var pts = curves[i];
            Check.True(pts.Count >= 2, $"第 {i} 条五线对比曲线应有采样", file: "StageB");
            foreach (var q in pts)
            {
                Check.True(InBox(p, q), $"第 {i} 条曲线采样应严格在四向框内：{q}", file: "StageB");
                var (u, v) = MathOf(p, q);
                float a = ElemFuncCompare.PowerAlphas[i];
                float want;
                if (MathF.Abs(a - 1f) < 1e-3f) want = u;
                else if (MathF.Abs(a - 2f) < 1e-3f) want = u * u;
                else if (MathF.Abs(a - 3f) < 1e-3f) want = u * u * u;
                else if (MathF.Abs(a - 0.5f) < 1e-3f) want = u >= 0f ? MathF.Sqrt(u) : float.NaN;
                else want = MathF.Abs(u) > 1e-4f ? 1f / u : float.NaN;
                Check.True(float.IsFinite(want) && Near(v, want, 0.06f * MathF.Max(1f, MathF.Abs(want))),
                    $"第 {i} 条曲线应满足 y=x^{a}：({u:F2},{v:F2})", file: "StageB");
            }
        }
        Check.True(!ElemFuncCompare.TryReferenceLineLocal(p, out _, out _), "五线对比没有参照线", file: "StageB");
        var hits = ElemFuncCompare.Intersections(p);
        Check.True(hits.Count == 1 && Near(hits[0].U, 1f, 1e-4f) && Near(hits[0].V, 1f, 1e-4f)
                   && hits[0].InBox
                   && Near(hits[0].Color.R, ElemFuncCompare.PowerColors[1].R, 1e-4f),
            "五线对比共过第一象限定点 (1,1) 且主蓝高亮", file: "StageB");
        var (hu, hv) = MathOf(p, hits[0].Local);
        Check.True(Near(hu, 1f, 0.01f) && Near(hv, 1f, 0.01f), "五线对比共点局部坐标应为数学 (1,1)", file: "StageB");

        int rev0 = p.Revision;
        p.SetFuncShowFourCompare(true);
        Check.True(p.FuncShowFourCompare && p.Revision > rev0, "幂函数 SetFuncShowFourCompare 应抬 Revision", file: "StageB");
        var auxOn = p.AuxLocalBounds();
        Check.True(auxOn.Inflate(0.02f).Contains(box.MinX, box.MinY)
                   && auxOn.Inflate(0.02f).Contains(box.MaxX, box.MaxY),
            "五线对比开启后整框（曲线与标签）计入 AuxLocalBounds", file: "StageB");
        p.SetFuncShowFourCompare(false);
        var auxOff = p.AuxLocalBounds();
        Check.True(auxOff.IsEmpty || !auxOff.Inflate(0.02f).Contains(box.MinX, box.MinY),
            "关闭五线对比后整框不再计入 AuxLocalBounds", file: "StageB");

        Check.Equal("五线对比", UnifiedShapePanel.ToggleLabel(p, ContextItemId.FuncFourCompare), file: "StageB");
        var ex = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        Check.Equal("四线对比", UnifiedShapePanel.ToggleLabel(ex, ContextItemId.FuncFourCompare), file: "StageB");
        Check.Equal("四线对比", UnifiedShapePanel.ToggleLabel(null, ContextItemId.FuncFourCompare), file: "StageB");
        var L = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 700f, MinY = 300f, MaxX = 1100f, MaxY = 500f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.PowerFunc, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 6 && L.MoreIds[0] == ContextItemId.FuncFourCompare
                   && L.MoreIds[5] == ContextItemId.FuncTangent
                   && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0
                   && UnifiedShapePanel.KindOf(ContextItemId.FuncFourCompare) == ContextItemKind.Toggle
                   && UnifiedShapePanel.KindOf(ContextItemId.Demo) == ContextItemKind.Demo,
            "幂函数溢出弹层首行「五线对比」+ 数学区演示按钮（图像变换已前置主行）", file: "StageB");

        var doc = new InkDocument();
        doc.AddStroke(p);
        doc.ClearHistory();
        var act = new SetConicPropAction(p, SetConicPropAction.Prop.FuncShowFourCompare, true);
        Check.True(act.HasChange && !UnifiedShapePanel.IsToggleOn(p, ContextItemId.FuncFourCompare),
            "五线对比初始关、动作应有变化", file: "StageB");
        act.Redo(doc);
        doc.CommitInteractive(act);
        Check.True(p.FuncShowFourCompare && UnifiedShapePanel.IsToggleOn(p, ContextItemId.FuncFourCompare)
                   && UnifiedShapePanel.DisplayOn(p, ContextItemId.FuncFourCompare) && doc.UndoDepth == 1,
            "五线对比开关写入 FuncShowFourCompare、面板点亮、一步撤销", file: "StageB");
        doc.Undo();
        Check.True(!p.FuncShowFourCompare && doc.UndoDepth == 0, "撤销五线对比开关恢复关", file: "StageB");
        doc.Redo();
        Check.True(p.FuncShowFourCompare && doc.UndoDepth == 1, "重做五线对比开关", file: "StageB");
    }

    private static float PolylineLength(System.Collections.Generic.List<Vector2> pts)
    {
        float sum = 0f;
        for (int i = 1; i < pts.Count; i++) sum += Vector2.Distance(pts[i - 1], pts[i]);
        return sum;
    }
}
