// [职责] 第三批优化·阶段 1（重构后）：正弦 / 余弦 / 正切统一四向窗口架构的 L1 回归：默认视野、左右独立拉轴、奇偶性、波峰 / 波谷手柄 A/ω 一步撤销、正切多支与渐近线、描点作图演示、面板无周期下拉、小样、旧三点换算与 v46 序列化占位。
// [测试] --unittest TrigOptimization

using System;
using System.Collections.Generic;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsTrigOptimization
{
    private static Stroke MakeTrig(Tool tool, StrokeKind kind, float unit = 40f)
    {
        var s = new Stroke
        {
            Tool = tool, Kind = kind,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 2f,
            ShowAxes = true,
            ShowAsymptotes = kind == StrokeKind.Tangent,
        };
        s.AddPoint(300f, 1000f, 1f, 0);
        float halfX = kind == StrokeKind.Tangent
            ? unit * ElemFuncTrig.TangentHalfMaxU
            : unit * ElemFuncTrig.SineCosRightMaxU;
        s.AddPoint(300f + halfX, 1000f - unit * 2.5f, 1f, 0);
        s.SetFuncUnitLocal(unit);
        ElemFuncTrig.ApplyCreationView(s, keepUnit: true);
        return s;
    }

    private static bool Near(float a, float b, float tol) => MathF.Abs(a - b) <= tol;

    private static Vector2 LocalOfMath(Stroke s, float u, float v)
    {
        var o = ElemFuncGeometry.OriginLocal(s);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return new Vector2(o.X + u * unit, o.Y - v * unit);
    }

    private static float CountPoints(List<List<Vector2>> branches)
    {
        int n = 0;
        for (int i = 0; i < branches.Count; i++) n += branches[i].Count;
        return n;
    }

    private static bool InBox(Stroke s, Vector2 p)
    {
        var box = ElemFuncGeometry.BoxLocal(s);
        return p.X >= box.MinX - 0.05f && p.X <= box.MaxX + 0.05f
            && p.Y >= box.MinY - 0.05f && p.Y <= box.MaxY + 0.05f;
    }

    [UnitTest]
    internal static void TrigOptimization_SineDefaultView_Range_Parity_AndPeakUndo()
    {
        Check.True(ElemFuncGeometry.IsElemFuncKind(StrokeKind.Sine)
                   && ElemFuncGeometry.IsElemFuncKind(StrokeKind.Cosine)
                   && ElemFuncGeometry.IsElemFuncKind(StrokeKind.Tangent),
            "Sine / Cosine / Tangent 应归入 ElemFunc 体系", file: "TrigOptimization");
        Check.True(Near(ElemFuncGeometry.EffectiveParam(StrokeKind.Sine, float.NaN), 1f, 1e-4f)
                   && Near(ElemFuncGeometry.EffectiveParamB(StrokeKind.Sine, float.NaN), 1f, 1e-4f)
                   && Near(ElemFuncGeometry.EffectiveParam(StrokeKind.Cosine, 0f), 0.15f, 1e-4f)
                   && Near(ElemFuncGeometry.EffectiveParam(StrokeKind.Tangent, -0.05f), -0.15f, 1e-4f)
                   && Near(ElemFuncGeometry.EffectiveParam(StrokeKind.Sine, 99f), 4f, 1e-4f)
                   && Near(ElemFuncGeometry.EffectiveParamB(StrokeKind.Tangent, 0.01f), 0.25f, 1e-4f)
                   && Near(ElemFuncGeometry.EffectiveParamB(StrokeKind.Tangent, 99f), 4f, 1e-4f),
            "A∈[-4,4]\\(-0.15,0.15) 默认 1，ω∈[0.25,4] 默认 1", file: "TrigOptimization");

        // 默认视野：新建时按框宽换算 unit，偏右展示 [-0.5π 附近, 2.2π]。
        var raw = new Stroke { Tool = Tool.Sine, Kind = StrokeKind.Sine };
        raw.AddPoint(300f, 1000f, 1f, 0);
        raw.AddPoint(300f + 440f, 1000f - 100f, 1f, 0);
        ElemFuncTrig.ApplyCreationView(raw, keepUnit: false);
        Check.True(Near(raw.FuncUnitLocal, 440f / ElemFuncTrig.SineCosRightMaxU, 0.01f)
                   && Near(raw.FuncNegHalfX, 440f * ElemFuncTrig.SineCosNegRatio, 0.01f),
            $"正弦新建应设 unit=posX/2.2π、FuncNegHalfX≈0.23×posX，实际 {raw.FuncUnitLocal:F2}/{raw.FuncNegHalfX:F2}",
            file: "TrigOptimization");

        var sine = MakeTrig(Tool.Sine, StrokeKind.Sine, 40f);
        ElemFuncGeometry.LocalFrame4(sine, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        Check.True(Near(maxU, 2.2f * MathF.PI, 0.01f)
                   && minU <= -0.45f * MathF.PI && minU >= -0.56f * MathF.PI
                   && minV < 0f && maxV > 1.5f,
            $"正弦默认窗口应约 [-0.5π, 2.2π]，实际 [{minU / MathF.PI:F2}π, {maxU / MathF.PI:F2}π]",
            file: "TrigOptimization");
        var box = ElemFuncGeometry.BoxLocal(sine);
        Check.True(box.Contains(o.X, o.Y)
                   && o.X + 2f * MathF.PI * unit <= box.MaxX + 0.1f
                   && o.Y - unit >= box.MinY - 0.1f && o.Y + unit <= box.MaxY + 0.1f,
            "默认框应有原点且完整包住 [0, 2π] 与 ±A", file: "TrigOptimization");

        // 采样：每周期 ≥64 点、严格在框内且满足 y = sin x。
        var lines = ElemFuncGeometry.MainPolylines(sine);
        int n0 = (int)CountPoints(lines);
        bool inBox = lines.Count > 0;
        foreach (var line in lines)
            foreach (var p in line)
            {
                inBox &= InBox(sine, p);
                float u = (p.X - o.X) / unit;
                float v = -(p.Y - o.Y) / unit;
                Check.True(MathF.Abs(v - MathF.Sin(u)) <= 0.02f,
                    $"正弦采样应满足 y=sin x：u={u:F3} v={v:F3}", file: "TrigOptimization");
            }
        Check.True(inBox && n0 >= 80, $"正弦默认采样应加密且不越框，实际 {n0} 点", file: "TrigOptimization");

        // 五点标注 / 演示样本：0, π/2, π, 3π/2, 2π。
        var fp = ElemFuncTrig.FivePointsLocal(sine);
        Check.Equal(5, fp.Count, file: "TrigOptimization");
        for (int i = 0; i < 5 && i < fp.Count; i++)
        {
            float eu = i * MathF.PI * 0.5f;
            float ev = MathF.Sin(eu);
            Check.True(Near(fp[i].U, eu, 1e-4f) && Near(fp[i].V, ev, 1e-4f)
                       && Vector2.Distance(fp[i].Local, LocalOfMath(sine, eu, ev)) < 0.05f,
                $"正弦五点第 {i} 点应在 ({eu:F2},{ev:F2})，实际 ({fp[i].U:F2},{fp[i].V:F2})",
                file: "TrigOptimization");
        }
        Check.True(ElemFuncTrig.QuarterKeyPointsLocal(sine).Count >= 5,
            "可见窗口 1/4 周期关键点应至少含 5 个", file: "TrigOptimization");
        var demo = ElemFuncTrig.DemoSamples(sine);
        Check.True(demo.Count == 5 && demo[0].Label == "0" && demo[4].Label == "2π",
            "正弦演示五点样本应带相位标签 0..2π", file: "TrigOptimization");

        // 往左拖 -x：负半轴露出、奇函数 y(-x) = -y(x)。
        var doc = new InkDocument();
        doc.AddStroke(sine);
        doc.ClearHistory();
        var pts = ConicAuxGeometry.CopyPoints(sine);
        bool okLeft = doc.ApplyGeometry(sine, pts, newFuncNegHalfX: 120f);
        ElemFuncGeometry.LocalFrame4(sine, out _, out _, out float minUL, out _,
            out _, out _);
        var leftLines = ElemFuncGeometry.MainPolylines(sine);
        float leftMost = float.MaxValue;
        foreach (var line in leftLines)
            foreach (var p in line) leftMost = MathF.Min(leftMost, p.X);
        Check.True(okLeft && Near(sine.FuncNegHalfX, 120f, 1e-4f)
                   && Near(minUL, -120f / unit, 0.02f)
                   && Near(leftMost, o.X - 120f, 0.8f) && doc.UndoDepth == 1,
            $"往左拉 -x 应只改负半宽并露出负半轴：negX={sine.FuncNegHalfX} minU={minUL:F2} left={leftMost:F1}",
            file: "TrigOptimization");
        Check.True(Near(ElemFuncTrig.ValueAt(sine, -MathF.PI / 2f),
                -ElemFuncTrig.ValueAt(sine, MathF.PI / 2f), 1e-4f)
                   && Near(ElemFuncTrig.ValueAt(sine, -MathF.PI / 3f),
                -ElemFuncTrig.ValueAt(sine, MathF.PI / 3f), 1e-4f),
            "正弦负半轴应满足奇函数 y(-x)=-y(x)", file: "TrigOptimization");
        doc.Undo();
        Check.True(float.IsNaN(sine.FuncNegHalfX)
                   || Near(sine.FuncNegHalfX,
                        unit * ElemFuncTrig.SineCosRightMaxU * ElemFuncTrig.SineCosNegRatio, 0.5f),
            "撤销 -x 应恢复初始偏右负半宽", file: "TrigOptimization");

        SineRightRangeAndPeakChecks(sine, doc, o, unit, minU, n0);
    }

    private static void SineRightRangeAndPeakChecks(Stroke sine, InkDocument doc,
        Vector2 o, float unit, float minU, int n0)
    {
        // 往右拖 +x：不改变 -x，窗口变宽自动续画多周期。
        var ptsRight = ConicAuxGeometry.CopyPoints(sine);
        float negBefore = sine.FuncNegHalfX;
        ptsRight[1] = new Vector2(o.X + unit * 4.2f * MathF.PI, ptsRight[1].Y);
        bool okRight = doc.ApplyGeometry(sine, ptsRight);
        ElemFuncGeometry.LocalFrame4(sine, out _, out _, out float minUR, out float maxUR,
            out _, out _);
        var rightLines = ElemFuncGeometry.MainPolylines(sine);
        int nRight = (int)CountPoints(rightLines);
        Check.True(okRight && Near(maxUR, 4.2f * MathF.PI, 0.02f)
                   && Near(minUR, minU, 0.02f) && Near(sine.FuncNegHalfX, negBefore, 0.01f)
                   && nRight > n0 && doc.UndoDepth == 1,
            $"往右拉 +x 应锁定 -x、窗口变宽续画多周期：maxU={maxUR / MathF.PI:F2}π points {n0}->{nRight}",
            file: "TrigOptimization");
        float lastV = ElemFuncTrig.ValueAt(sine, maxUR);
        Check.True(Near(ElemFuncTrig.ValueAt(sine, 2f * MathF.PI), 0f, 1e-4f)
                   && Near(ElemFuncTrig.ValueAt(sine, 4f * MathF.PI), 0f, 1e-4f)
                   && Near(lastV, MathF.Sin(maxUR), 1e-4f),
            "多周期续画应保持周期 [0,2π] 与函数式", file: "TrigOptimization");
        doc.Undo();

        // 唯一核心数学手柄：默认在第一波峰 (π/2, A)。
        var hs = new ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(sine, hs);
        var crest = SelectionHandles.ShapeHandleLocal(sine, ShapeHandle.FuncParam);
        Check.True(hs[0] == ShapeHandle.FuncParam
                   && Vector2.Distance(crest, LocalOfMath(sine, MathF.PI * 0.5f, 1f)) < 0.1f,
            $"正弦 FuncParam 应在第一波峰 (π/2,1)，实际 ({crest.X:F1},{crest.Y:F1}) hn={hn}",
            file: "TrigOptimization");
        float aNew = ElemFuncHandles.FuncParamFromLocal(sine,
            LocalOfMath(sine, MathF.PI * 0.25f, 2f), true, out float omegaNew, out bool hasOmega);
        Check.True(hasOmega && Near(aNew, 2f, 0.02f) && Near(omegaNew, 2f, 0.02f),
            $"拖波峰到 (π/4,2) 应反解 A=2、ω=2，实际 A={aNew:F2} ω={omegaNew:F2}", file: "TrigOptimization");
        var pBefore = ConicAuxGeometry.CopyPoints(sine);
        bool okParam = doc.ApplyGeometry(sine, pBefore, newFuncParam: aNew, newFuncParamB: omegaNew);
        var crest2 = SelectionHandles.ShapeHandleLocal(sine, ShapeHandle.FuncParam);
        Check.True(okParam && Near(sine.FuncParam, 2f, 0.02f) && Near(sine.FuncParamB, 2f, 0.02f)
                   && ElemFuncGeometry.FormatFormula(sine) == "y = 2sin(2x)" && doc.UndoDepth == 1
                   && Vector2.Distance(crest2, LocalOfMath(sine, MathF.PI * 0.25f, 2f)) < 0.1f,
            $"拖波峰一步撤销：A/ω 落盘、解析式 y = 2sin(2x)、手柄跟随新波峰，实际 {ElemFuncGeometry.FormatFormula(sine)}",
            file: "TrigOptimization");
        doc.Undo();
        Check.True(float.IsNaN(sine.FuncParam) && float.IsNaN(sine.FuncParamB)
                   && ElemFuncGeometry.FormatFormula(sine) == "y = sin x" && doc.UndoDepth == 0,
            "撤销拖波峰应恢复 A/ω 默认与 y = sin x", file: "TrigOptimization");
        float aFlip = ElemFuncHandles.FuncParamFromLocal(sine,
            LocalOfMath(sine, MathF.PI * 0.5f, -1f), true, out _, out _);
        Check.True(Near(aFlip, -1f, 1e-4f), $"A 应可跨 0 翻转为 -1，实际 {aFlip:F3}", file: "TrigOptimization");
    }

    [UnitTest]
    internal static void TrigOptimization_CosineParity_AndTroughUndo()
    {
        var cos = MakeTrig(Tool.Cosine, StrokeKind.Cosine, 40f);
        ElemFuncGeometry.LocalFrame4(cos, out _, out _, out float minU, out float maxU, out _, out _);
        Check.True(Near(maxU, 2.2f * MathF.PI, 0.01f) && minU <= -0.45f * MathF.PI
                   && minU >= -0.56f * MathF.PI,
            $"余弦默认窗口应约 [-0.5π, 2.2π]，实际 [{minU / MathF.PI:F2}π, {maxU / MathF.PI:F2}π]",
            file: "TrigOptimization");
        var lines = ElemFuncGeometry.MainPolylines(cos);
        bool ok = lines.Count > 0;
        var o = ElemFuncGeometry.OriginLocal(cos);
        float unit = ElemFuncGeometry.GridUnitLocal(cos);
        foreach (var line in lines)
            foreach (var p in line)
            {
                ok &= InBox(cos, p);
                float u = (p.X - o.X) / unit;
                float v = -(p.Y - o.Y) / unit;
                Check.True(MathF.Abs(v - MathF.Cos(u)) <= 0.02f,
                    $"余弦采样应满足 y=cos x：(u,v)=({u:F2},{v:F2})", file: "TrigOptimization");
            }
        Check.True(ok, "余弦采样应严格在框内且满足 y=cos x", file: "TrigOptimization");
        var fp = ElemFuncTrig.FivePointsLocal(cos);
        Check.True(fp.Count == 5 && Near(fp[0].V, 1f, 1e-4f) && Near(fp[2].V, -1f, 1e-4f),
            "余弦五点应从波峰 1 到波谷 -1", file: "TrigOptimization");
        ElemFuncInterval.EvaluateExtrema(cos, 0f, MathF.Tau, out var ext);
        Check.True(ext.Valid && Near(ext.MinY, -1f, 0.02f) && Near(ext.MinX, MathF.PI, 0.02f)
                   && Near(ext.MaxY, 1f, 0.02f) && Near(ext.MaxX, 0f, 0.02f)
                   && ext.HighlightSegments.Count > 0,
            $"余弦 [0,2π] 最值应 max=1@0、min=-1@π，实际 max={ext.MaxY:F2}@{ext.MaxX:F2} min={ext.MinY:F2}@{ext.MinX:F2}",
            file: "TrigOptimization");
        Check.True(ElemFuncTrig.FormatFormula(StrokeKind.Sine, -1f, 0.5f) == "y = -sin(0.5x)"
                   && ElemFuncTrig.FormatFormula(StrokeKind.Cosine, -1f, 0.5f) == "y = -cos(0.5x)"
                   && ElemFuncTrig.FormatFormula(StrokeKind.Tangent, -1f, 0.5f) == "y = -tan(0.5x)"
                   && ElemFuncTrig.FormatFormula(StrokeKind.Tangent, 1f, 1f) == "y = tan x",
            "规范解析式应为 y = ±sin/cos/tan(ωx)，ω=1 简写 x", file: "TrigOptimization");

        // 往左拖 -x：负半轴露出、偶函数 y(-x) = y(x)。
        var doc = new InkDocument();
        doc.AddStroke(cos);
        doc.ClearHistory();
        bool left = doc.ApplyGeometry(cos, ConicAuxGeometry.CopyPoints(cos), newFuncNegHalfX: 120f);
        Check.True(left && Near(cos.FuncNegHalfX, 120f, 1e-4f)
                   && Near(ElemFuncTrig.ValueAt(cos, -MathF.PI / 3f),
                        ElemFuncTrig.ValueAt(cos, MathF.PI / 3f), 1e-4f)
                   && Near(ElemFuncTrig.ValueAt(cos, -MathF.PI), ElemFuncTrig.ValueAt(cos, MathF.PI), 1e-4f),
            "余弦往左拉 -x 应露出负半轴且满足偶函数 y(-x)=y(x)", file: "TrigOptimization");
        var segs = ElemFuncGeometry.MainPolylines(cos);
        float leftMost = float.MaxValue;
        foreach (var line in segs)
            foreach (var p in line) leftMost = MathF.Min(leftMost, p.X);
        Check.True(Near(leftMost, o.X - 120f, 0.8f),
            $"余弦负半轴采样应到达新左边界 {o.X - 120f:F1}，实际 {leftMost:F1}", file: "TrigOptimization");
        doc.Undo();

        // 唯一核心数学手柄在第一波谷 (π/ω, -A)。
        var trough = SelectionHandles.ShapeHandleLocal(cos, ShapeHandle.FuncParam);
        Check.True(Vector2.Distance(trough, LocalOfMath(cos, MathF.PI, -1f)) < 0.1f,
            $"余弦 FuncParam 应在第一波谷 (π,-1)，实际 ({trough.X:F1},{trough.Y:F1})", file: "TrigOptimization");
        float aNew = ElemFuncHandles.FuncParamFromLocal(cos,
            LocalOfMath(cos, MathF.PI * 0.5f, -2f), true, out float omegaNew, out bool hasOmega);
        Check.True(hasOmega && Near(aNew, 2f, 0.02f) && Near(omegaNew, 2f, 0.02f),
            $"余弦拖波谷到 (π/2,-2) 应反解 A=2、ω=2，实际 {aNew:F2}/{omegaNew:F2}", file: "TrigOptimization");
        bool applied = doc.ApplyGeometry(cos, ConicAuxGeometry.CopyPoints(cos),
            newFuncParam: aNew, newFuncParamB: omegaNew);
        Check.True(applied && ElemFuncGeometry.FormatFormula(cos) == "y = 2cos(2x)"
                   && Near(cos.FuncParam, 2f, 0.02f) && Near(cos.FuncParamB, 2f, 0.02f)
                   && doc.UndoDepth == 1,
            $"余弦拖波谷一步撤销并同步解析式，实际 {ElemFuncGeometry.FormatFormula(cos)}",
            file: "TrigOptimization");
        doc.Undo();
        Check.True(float.IsNaN(cos.FuncParam) && float.IsNaN(cos.FuncParamB)
                   && ElemFuncGeometry.FormatFormula(cos) == "y = cos x" && doc.UndoDepth == 0,
            "撤销余弦拖波谷应恢复默认与 y = cos x", file: "TrigOptimization");
    }

    [UnitTest]
    internal static void TrigOptimization_TangentMultiBranch_Asymptotes_AndDemo()
    {
        var tan = MakeTrig(Tool.Tangent, StrokeKind.Tangent, 40f);
        var o = ElemFuncGeometry.OriginLocal(tan);
        float unit = ElemFuncGeometry.GridUnitLocal(tan);
        ElemFuncGeometry.LocalFrame4(tan, out _, out _, out float minU, out float maxU,
            out float minV, out float maxV);
        Check.True(Near(minU, -0.55f * MathF.PI, 0.01f)
                   && Near(maxU, 0.55f * MathF.PI, 0.01f)
                   && tan.ShowAsymptotes,
            $"正切默认对称窗口应为 [-0.55π,0.55π] 且默认开渐近线，实际 [{minU:F2},{maxU:F2}] asym={tan.ShowAsymptotes}",
            file: "TrigOptimization");
        var lines = ElemFuncGeometry.MainPolylines(tan);
        Check.True(lines.Count == 1, $"默认正切窗口应只展示主支，实际 {lines.Count} 支", file: "TrigOptimization");
        var box = ElemFuncGeometry.BoxLocal(tan);
        if (lines.Count > 0)
        {
            var seg = lines[0];
            bool inBox = true;
            foreach (var p in seg) inBox &= InBox(tan, p);
            Check.True(inBox && Near(seg[0].Y, box.MaxY, 0.08f) && Near(seg[^1].Y, box.MinY, 0.08f),
                $"正切主支端点应贴齐上下框边：y {seg[0].Y:F2}..{seg[^1].Y:F2} box {box.MinY:F2}..{box.MaxY:F2}",
                file: "TrigOptimization");
        }
        var asym = ElemFuncGeometry.AsymptoteLines(tan);
        Check.True(asym.Count == 2
                   && Near(asym[0].Item1.X, o.X - MathF.PI * 0.5f * unit, 0.1f)
                   && Near(asym[1].Item1.X, o.X + MathF.PI * 0.5f * unit, 0.1f),
            $"正切默认应生成 ±π/2 两条竖直渐近线，实际 {asym.Count} 条", file: "TrigOptimization");

        // 往左右拉长 x 轴：自动按周期 T=π 续画多支（≥3 支）并生成全部竖直渐近线。
        var doc = new InkDocument();
        doc.AddStroke(tan);
        doc.ClearHistory();
        var pts = ConicAuxGeometry.CopyPoints(tan);
        pts[1] = new Vector2(o.X + 200f, pts[1].Y);
        bool ok = doc.ApplyGeometry(tan, pts,
            newFuncNegHalfX: 200f, newFuncNegHalfY: tan.FuncNegHalfY);
        var many = ElemFuncGeometry.MainPolylines(tan);
        var asymMany = ElemFuncGeometry.AsymptoteLines(tan);
        ElemFuncGeometry.LocalFrame4(tan, out _, out _, out float minU2, out float maxU2,
            out _, out _);
        Check.True(ok && many.Count >= 3 && asymMany.Count >= 4
                   && Near(minU2, -200f / unit, 0.02f) && Near(maxU2, 200f / unit, 0.02f)
                   && doc.UndoDepth == 1,
            $"正切拉长左右窗口应自动出 ≥3 支且生成全部渐近线：branches={many.Count} asym={asymMany.Count}",
            file: "TrigOptimization");
        bool independent = true;
        int kExpected = 0;
        for (int k = -2; k <= 2; k++)
        {
            float pole = (k + 0.5f) * MathF.PI * unit + o.X;
            if (pole >= o.X - 200f - 0.1f && pole <= o.X + 200f + 0.1f) kExpected++;
            if (pole < o.X - 200f - 0.1f || pole > o.X + 200f + 0.1f) continue;
            Check.True(asymMany.Exists(a => Near(a.Item1.X, pole, 0.15f) && Near(a.Item2.X, pole, 0.15f)),
                $"渐近线 x={pole:F1}（k={k}）应自动生成", file: "TrigOptimization");
        }
        Check.True(asymMany.Count == kExpected,
            $"渐近线条数应覆盖窗口内全部 (k+0.5)π/ω：期望 {kExpected} 实际 {asymMany.Count}",
            file: "TrigOptimization");
        foreach (var seg in many)
        {
            // 同一支内不得跨越任何竖直渐近线 x 坐标。
            foreach (var a in asymMany)
            {
                float poleX = a.Item1.X;
                bool hasLeft = false, hasRight = false;
                foreach (var p in seg)
                {
                    if (p.X < poleX - 0.5f) hasLeft = true;
                    if (p.X > poleX + 0.5f) hasRight = true;
                }
                if (hasLeft && hasRight) independent = false;
                bool inside = true;
                foreach (var p in seg) inside &= InBox(tan, p);
                if (!inside) independent = false;
            }
        }
        Check.True(independent, "正切每支必须独立采样、绝不跨渐近线连线", file: "TrigOptimization");
        doc.Undo();
        Check.True(Near(tan.FuncNegHalfX, unit * ElemFuncTrig.TangentHalfMaxU, 0.5f),
            $"撤销正切左右拉长应恢复初始负半宽，实际 {tan.FuncNegHalfX:F1}", file: "TrigOptimization");

        // 正切唯一数学手柄在第一象限特征点 (π/4ω, A)。
        var tan2 = MakeTrig(Tool.Tangent, StrokeKind.Tangent, 40f);
        var h = SelectionHandles.ShapeHandleLocal(tan2, ShapeHandle.FuncParam);
        Check.True(Vector2.Distance(h, LocalOfMath(tan2, MathF.PI * 0.25f, 1f)) < 0.1f,
            $"正切 FuncParam 应在 (π/4,1)，实际 ({h.X:F1},{h.Y:F1})", file: "TrigOptimization");
        float aTan = ElemFuncHandles.FuncParamFromLocal(tan2,
            LocalOfMath(tan2, MathF.PI / 8f, 2f), true, out float omegaTan, out bool hasW);
        Check.True(hasW && Near(aTan, 2f, 0.02f) && Near(omegaTan, 2f, 0.02f),
            $"正切拖 (π/8,2) 应反解 A=2、ω=2，实际 {aTan:F2}/{omegaTan:F2}", file: "TrigOptimization");
        Check.Equal("y = 2tan(2x)", ElemFuncTrig.FormatFormula(StrokeKind.Tangent, 2f, 2f),
            file: "TrigOptimization");

        // 描点作图演示：读数、5 个典型点（含关键定点 (0,0)）、连线不跨支。
        Check.True(ElemFuncDemo.Supports(StrokeKind.Tangent)
                   && ElemFuncDemo.Readout(tan2) == "描点作图：过定点 (0, 0)",
            "正切应支持描点作图演示且读数正确", file: "TrigOptimization");
        var samples = ElemFuncDemo.PlotSamplePoints(tan2);
        Check.True(samples.Count == 5
                   && samples.Exists(x => x.IsKey && Near(x.U, 0f, 1e-4f) && Near(x.V, 0f, 1e-4f))
                   && samples.Exists(x => Near(x.U, -MathF.PI / 3f, 0.02f))
                   && samples.Exists(x => Near(x.U, MathF.PI / 3f, 0.02f)),
            $"正切描点应取 -π/3,-π/4,0,π/4,π/3 五点并重点标 (0,0)，实际 {samples.Count}", file: "TrigOptimization");
        ElemFuncDemo.Enter(tan2);
        var part = ElemFuncDemo.PlotTracePolylines(tan2, 0.60f);
        var full = ElemFuncDemo.PlotTracePolylines(tan2, 0.94f);
        float lenPart = PolylineLength(part), lenFull = PolylineLength(full);
        Check.True(tan2.ConicDemoOn && lenFull > lenPart && lenPart > 0.1f,
            $"正切描点连线应按进度增长：{lenPart:F1}->{lenFull:F1}", file: "TrigOptimization");
        ElemFuncDemo.Exit(tan2);
        Check.True(!tan2.ConicDemoOn, "退出正切演示应清理运行态", file: "TrigOptimization");
    }

    private static float PolylineLength(List<List<Vector2>> segs)
    {
        float sum = 0f;
        for (int i = 0; i < segs.Count; i++)
            for (int k = 1; k < segs[i].Count; k++)
                sum += Vector2.Distance(segs[i][k - 1], segs[i][k]);
        return sum;
    }

    [UnitTest]
    internal static void TrigOptimization_PanelNoPeriods_Overflow_AndPreview()
    {
        var sine = MakeTrig(Tool.Sine, StrokeKind.Sine);
        var cos = MakeTrig(Tool.Cosine, StrokeKind.Cosine);
        var tan = MakeTrig(Tool.Tangent, StrokeKind.Tangent);
        Check.True(UnifiedShapePanel.KindOf(sine) == PilotKind.TrigWave
                   && UnifiedShapePanel.KindOf(cos) == PilotKind.TrigWave
                   && UnifiedShapePanel.KindOf(tan) == PilotKind.TrigTangent,
            "KindOf 应识别正弦/余弦=TrigWave、正切=TrigTangent", file: "TrigOptimization");
        Check.Equal(ContextItemId.None, UnifiedShapePanel.DropdownItemFor(PilotKind.TrigWave),
            file: "TrigOptimization");
        Check.Equal(0, UnifiedShapePanel.DropdownOptionCount(PilotKind.TrigWave), file: "TrigOptimization");
        Check.Equal(0, UnifiedShapePanel.DropdownOptionCount(PilotKind.TrigTangent), file: "TrigOptimization");

        var L = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 700f, MinY = 300f, MaxX = 1100f, MaxY = 500f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigWave, frame, 1f, wide, 0, true, true);
        Check.True(L.ItemCount == 10 && L.DropdownCount == 0 && L.DropdownPopup.IsEmpty
                   && UnifiedShapePanel.FindItem(L, ContextItemId.TrigPeriods) < 0
                   && L.Ids[0] == ContextItemId.Collapse
                   && L.Ids[1] == ContextItemId.Axes && L.Ids[2] == ContextItemId.Demo
                   && L.Ids[3] == ContextItemId.FuncTransform
                   && L.Ids[4] == ContextItemId.MoreMath,
            $"正弦/余弦面板应为 [✕][坐标系][▶演示][图像变换][⌄更多] 共 10 条且无周期下拉，实际 items={L.ItemCount} dd={L.DropdownCount}",
            file: "TrigOptimization");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigWave, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 5
                   && L.MoreIds[0] == ContextItemId.TrigKeyPoints
                   && L.MoreIds[1] == ContextItemId.FuncFormula
                   && L.MoreIds[2] == ContextItemId.AxesGrid
                   && L.MoreIds[3] == ContextItemId.FuncInterval
                   && L.MoreIds[4] == ContextItemId.FuncTangent
                   && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0
                   && !L.MorePopup.IsEmpty,
            $"正弦/余弦「更多」= 五点标注/解析式/网格/区间最值/切线，实际 {L.MoreCount}",
            file: "TrigOptimization");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigTangent, frame, 1f, wide, 0, false, true);
        Check.True(L.ItemCount == 10 && L.DropdownCount == 0
                   && L.Ids[1] == ContextItemId.Axes && L.Ids[2] == ContextItemId.Demo
                   && L.Ids[3] == ContextItemId.FuncTransform
                   && L.Ids[4] == ContextItemId.MoreMath,
            "正切面板应为 [✕][坐标系][▶演示][图像变换][⌄更多] 共 10 条", file: "TrigOptimization");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigTangent, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 5
                   && L.MoreIds[0] == ContextItemId.Asymptote
                   && L.MoreIds[1] == ContextItemId.FuncFormula
                   && L.MoreIds[2] == ContextItemId.AxesGrid
                   && L.MoreIds[3] == ContextItemId.FuncInterval
                   && L.MoreIds[4] == ContextItemId.FuncTangent
                   && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0,
            $"正切「更多」= 渐近线/解析式/网格/区间最值/切线，实际 {L.MoreCount}", file: "TrigOptimization");

        // 小样：正弦 / 余弦展示 1 个清晰完整周期；正切展示主支 + 两条竖虚线渐近线。
        foreach (var tool in new[] { Tool.Sine, Tool.Cosine, Tool.Tangent })
        {
            var card = Array.Find(ShapeCatalog.All, p => p.Tool == tool && p.Group == ShapeGroup.Curve);
            Check.True(card != null, $"目录应含 {tool} 卡", file: "ShapePreview");
            var preview = ShapePreview.Create(card);
            Check.True(preview.ShowAxes && preview.PreviewSmooth
                       && Near(preview.PreviewArrowHeadLen, 6f, 1e-4f),
                $"{tool} 小样应开淡十字轴、箭头 6f", file: "ShapePreview");
            if (tool == Tool.Tangent)
            {
                Check.True(preview.ShowAsymptotes && !preview.PreviewNoAux
                           && ElemFuncGeometry.AsymptoteLines(preview).Count == 2,
                    "正切小样应保留两条竖直虚线渐近线", file: "ShapePreview");
            }
            else
            {
                Check.True(preview.PreviewNoAux, $"{tool} 小样不画辅助线与定点", file: "ShapePreview");
                var piv = ElemFuncGeometry.MainPolylines(preview);
                Check.True(piv.Count == 1 && CountPoints(piv) >= 60,
                    $"{tool} 小样应展示 1 个清晰完整周期", file: "ShapePreview");
            }
        }
    }

    [UnitTest]
    internal static void TrigOptimization_SerializerV46_Placeholders_AndLegacyThreePoint()
    {
        var s = MakeTrig(Tool.Sine, StrokeKind.Sine, 40f);
        s.FuncParam = 1.25f;
        s.FuncParamB = 2f;
        s.TrigPeriods = 2;
        s.TrigAxesExtendX = 64.5f;
        s.FuncShowFourCompare = true;
        s.SetFocusTriangle(true);
        s.FuncShowInterval = true;
        s.FuncIntervalA = -0.5f; s.FuncIntervalB = 1.5f;

        var clone = s.Clone();
        Check.True(clone.TrigPeriods == 2 && Near(clone.TrigAxesExtendX, 64.5f, 1e-4f)
                   && clone.FuncShowFourCompare && clone.FocusTriangle
                   && Near(clone.FuncParam, 1.25f, 1e-4f) && Near(clone.FuncParamB, 2f, 1e-4f)
                   && Near(clone.FuncUnitLocal, 40f, 1e-4f)
                   && Near(clone.FuncNegHalfX, s.FuncNegHalfX, 1e-3f),
            "Clone 应复制全部字段（含旧占位周期/延展与四向窗口）", file: "TrigOptimization");

        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.TrigPeriods == 2 && Near(back.TrigAxesExtendX, 64.5f, 1e-4f)
                   && back.FuncShowFourCompare && back.FocusTriangle && back.FuncShowInterval
                   && Near(back.FuncParam, 1.25f, 1e-4f) && Near(back.FuncParamB, 2f, 1e-4f)
                   && Near(back.FuncUnitLocal, 40f, 1e-4f)
                   && Near(back.FuncNegHalfX, s.FuncNegHalfX, 1e-3f)
                   && ElemFuncGeometry.FormatFormula(back) == "y = 1.25sin(2x)",
            "v46 三角函数字段应完整往返且解析式一致", file: "InkSerializer");

        var blank = MakeTrig(Tool.Cosine, StrokeKind.Cosine);
        var blankBack = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { blank }), out _)[0];
        Check.True(blankBack.TrigPeriods == 1 && blankBack.TrigAxesExtendX == 0f
                   && !blankBack.FuncShowFourCompare,
            "v46 默认占位字段应原样往返", file: "InkSerializer");

        var bad = MakeTrig(Tool.Tangent, StrokeKind.Tangent);
        bad.TrigPeriods = 99;
        bad.TrigAxesExtendX = -12f;
        bad.FuncShowFourCompare = true;
        var badBack = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { bad }), out _)[0];
        Check.True(badBack.TrigPeriods == 3 && badBack.TrigAxesExtendX == 0f && badBack.FuncShowFourCompare,
            $"v46 越界周期应夹 1..3、负延展归 0，实际 p={badBack.TrigPeriods} ext={badBack.TrigAxesExtendX}",
            file: "InkSerializer");
        var nan = MakeTrig(Tool.Sine, StrokeKind.Sine);
        nan.TrigPeriods = 0;
        nan.TrigAxesExtendX = float.NaN;
        var nanBack = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { nan }), out _)[0];
        Check.True(nanBack.TrigPeriods == 1 && nanBack.TrigAxesExtendX == 0f && !nanBack.FuncShowFourCompare,
            "v46 0 周期归 1、NaN 延展归 0", file: "InkSerializer");

        // v44 回退：v45(6)+v46(12)+v47(5)=23 字节；截掉并改版本号 44。
        byte[] v44 = blob.AsSpan(0, blob.Length - 23).ToArray();
        BitConverter.GetBytes(44).CopyTo(v44, 4);
        var old = InkSerializer.LoadStrokes(v44, out _)[0];
        Check.True(old.TrigPeriods == 1 && old.TrigAxesExtendX == 0f && !old.FuncShowFourCompare
                   && old.FocusTriangle && old.FuncShowInterval && Near(old.FuncParam, 1.25f, 1e-4f),
            "v44 旧文件读入 v45/v46 字段默认值且既有字段不错位", file: "InkSerializer");

        // 旧三点正余弦无损换算：P0 原点，P1 周期点，P2 波峰点。
        var leg = new Stroke
        {
            Tool = Tool.Sine, Kind = StrokeKind.Sine,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 2f,
        };
        leg.AddPoint(300f, 1000f, 1f, 0);
        leg.AddPoint(300f + 480f, 1000f, 1f, 0);
        leg.AddPoint(300f + 120f, 900f, 1f, 0);
        var lines = ElemFuncGeometry.MainPolylines(leg);
        var lbox = ElemFuncGeometry.BoxLocal(leg);
        bool inside = lines.Count > 0;
        foreach (var line in lines)
            foreach (var p in line) inside &= InBox(leg, p);
        Check.True(inside && lbox.MaxX > 300f + 400f
                   && Near(ElemFuncGeometry.EffectiveParamB(leg), 1f, 1e-4f)
                   && ElemFuncGeometry.EffectiveParam(leg) > 1f
                   && ElemFuncGeometry.FormatFormula(leg).StartsWith("y = "),
            $"旧三点正弦应可无损换算采样，实际 A={ElemFuncGeometry.EffectiveParam(leg):F2} ω={ElemFuncGeometry.EffectiveParamB(leg):F2}",
            file: "TrigOptimization");
    }
}
