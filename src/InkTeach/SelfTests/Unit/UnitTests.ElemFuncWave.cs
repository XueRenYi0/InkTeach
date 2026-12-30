// [职责] 统一架构收口·阶段 C 单元测试：正弦型函数 y = A sin(ωx + φ) + B 的参数有效值、四向窗口采样精确裁剪、原图 y = sin x 残影、规范解析式、双数学手柄拖改与一步撤销、四向延展/区间最值/五点作图演示、v46 序列化往返与统一面板。
// [测试] --unittest ElemFuncWave

using System;
using System.Collections.Generic;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsElemFuncWave
{
    private static Stroke MakeWave(float unit = 20f, float halfX = 200f, float halfY = 100f)
    {
        var s = new Stroke
        {
            Tool = Tool.Wave,
            Kind = StrokeKind.Wave,
            Color = new Color4(0.1f, 0.1f, 0.1f, 1f),
            Width = 2f,
            ShowAxes = true,
        };
        s.AddPoint(300f, 1000f, 1f, 0);
        s.AddPoint(300f + halfX, 1000f + halfY, 1f, 0);
        if (float.IsFinite(unit) && unit > 0f) s.SetFuncUnitLocal(unit);
        return s;
    }

    private static (float u, float v) MathOf(Stroke s, Vector2 local)
    {
        var o = ElemFuncGeometry.OriginLocal(s);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return ((local.X - o.X) / unit, -(local.Y - o.Y) / unit);
    }

    private static Vector2 LocalOfMath(Stroke s, float u, float v)
    {
        var o = ElemFuncGeometry.OriginLocal(s);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return new Vector2(o.X + u * unit, o.Y - v * unit);
    }

    private static bool Near(float a, float b, float tol = 0.001f) => MathF.Abs(a - b) <= tol;

    private static int CountPoints(List<List<Vector2>> branches)
    {
        int n = 0;
        for (int i = 0; i < branches.Count; i++) n += branches[i].Count;
        return n;
    }

    [UnitTest]
    internal static void ElemFuncWave_ParamsSamplingClipGhost()
    {
        Check.True(ElemFuncGeometry.IsElemFuncKind(StrokeKind.Wave)
                   && ElemFuncGeometry.IsElemFunc(MakeWave()),
            "StrokeKind.Wave 应归入初等函数体系", file: "ElemFuncWave");
        Check.True(Near(ElemFuncGeometry.EffectiveParam(StrokeKind.Wave, float.NaN), 1f)
                   && Near(ElemFuncGeometry.EffectiveParamB(StrokeKind.Wave, float.NaN), 1f)
                   && Near(ElemFuncGeometry.EffectiveParamC(StrokeKind.Wave, float.NaN), 0f)
                   && Near(ElemFuncGeometry.EffectiveParamD(StrokeKind.Wave, float.NaN), 0f),
            "正弦型默认参数应为 A=1、ω=1、φ=0、B=0", file: "ElemFuncWave");
        Check.True(Near(ElemFuncGeometry.EffectiveParam(StrokeKind.Wave, 0f), 0.15f)
                   && Near(ElemFuncGeometry.EffectiveParam(StrokeKind.Wave, -0.05f), -0.15f)
                   && Near(ElemFuncGeometry.EffectiveParam(StrokeKind.Wave, 99f), 4f)
                   && Near(ElemFuncGeometry.EffectiveParamB(StrokeKind.Wave, 0.01f), 0.25f)
                   && Near(ElemFuncGeometry.EffectiveParamB(StrokeKind.Wave, 99f), 4f)
                   && Near(ElemFuncGeometry.EffectiveParamC(StrokeKind.Wave, 10f), MathF.PI)
                   && Near(ElemFuncGeometry.EffectiveParamD(StrokeKind.Wave, -99f), -4f),
            "参数有效范围应夹取 A∈[-4,4]\\(-0.15,0.15)、ω∈[0.25,4]、φ∈[-π,π]、B∈[-4,4]",
            file: "ElemFuncWave");

        // y = 2sin(2x + π/3) + 1：采样点满足解析式且严格在框内。
        var s = MakeWave();
        s.FuncParam = 2f; s.FuncParamB = 2f; s.FuncParamC = MathF.PI / 3f; s.FuncParamD = 1f;
        var lines = ElemFuncGeometry.MainPolylines(s);
        var box = ElemFuncGeometry.BoxLocal(s);
        int total = CountPoints(lines);
        bool inside = lines.Count > 0;
        foreach (var line in lines)
            foreach (var p in line)
            {
                inside &= p.X >= box.MinX - 0.05f && p.X <= box.MaxX + 0.05f
                       && p.Y >= box.MinY - 0.05f && p.Y <= box.MaxY + 0.05f;
                var (u, v) = MathOf(s, p);
                float want = 2f * MathF.Sin(2f * u + MathF.PI / 3f) + 1f;
                Check.True(MathF.Abs(v - want) <= 0.02f,
                    $"采样点应满足 y=2sin(2x+π/3)+1：u={u:F3} v={v:F3} want={want:F3}", file: "ElemFuncWave");
            }
        Check.True(inside && total >= 100 && total <= ElemFuncWave.MaxPoints,
            $"正弦型采样应加密、不越框且总点数≤520，实际 {total}", file: "ElemFuncWave");

        // 纵向出界：A=4、B=2（窗口 ±5）必与上下边界精确求交并断开为多支。
        var clip = MakeWave();
        clip.FuncParam = 4f; clip.FuncParamB = 2f; clip.FuncParamC = 0f; clip.FuncParamD = 2f;
        var segs = ElemFuncGeometry.MainPolylines(clip);
        var cbox = ElemFuncGeometry.BoxLocal(clip);
        bool clipIn = segs.Count >= 2, hitTop = false;
        foreach (var seg in segs)
            foreach (var p in seg)
            {
                clipIn &= p.X >= cbox.MinX - 0.05f && p.X <= cbox.MaxX + 0.05f
                       && p.Y >= cbox.MinY - 0.05f && p.Y <= cbox.MaxY + 0.05f;
                if (MathF.Abs(p.Y - cbox.MinY) <= 0.08f) hitTop = true;
            }
        Check.True(clipIn && hitTop,
            $"超出 [minV,maxV] 时应在边界精确插值裁剪并断开，实际支数 {segs.Count}", file: "ElemFuncWave");

        // 原图 y = sin x 残影：同一四向窗口独立于主曲线参数。
        var ghostSrc = MakeWave();
        ghostSrc.FuncParam = 2f; ghostSrc.FuncParamB = 2f; ghostSrc.FuncParamC = 1f; ghostSrc.FuncParamD = 1f;
        var ghost = ElemFuncWave.OriginalSinPolylines(ghostSrc);
        Check.True(ghost.Count >= 1, "原图 y=sin x 残影应有采样支", file: "ElemFuncWave");
        foreach (var line in ghost)
            foreach (var p in line)
            {
                var (u, v) = MathOf(ghostSrc, p);
                Check.True(MathF.Abs(v - MathF.Sin(u)) <= 0.02f,
                    $"残影应满足 y=sin x：u={u:F3} v={v:F3}", file: "ElemFuncWave");
            }
        var ghostOther = MakeWave();
        ghostOther.FuncParam = -1f; ghostOther.FuncParamB = 3f;
        ghostOther.FuncParamC = -1f; ghostOther.FuncParamD = 2f;
        var ghost2 = ElemFuncWave.OriginalSinPolylines(ghostOther);
        Check.True(ghost.Count == ghost2.Count && Near(ghost[0][0].X, ghost2[0][0].X, 1e-3f)
                   && Near(ghost[0][0].Y, ghost2[0][0].Y, 1e-3f),
            "原图残影只依赖四向窗口，拖 A/ω/φ/B 时原地不动", file: "ElemFuncWave");
    }

    [UnitTest]
    internal static void ElemFuncWave_FormulaAndCatalogPreview()
    {
        var s = MakeWave();
        Check.Equal("y = sin x", ElemFuncGeometry.FormatFormula(s), file: "ElemFuncWave");
        s.FuncParam = 2f; s.FuncParamB = 2f; s.FuncParamC = MathF.PI / 3f; s.FuncParamD = 1f;
        Check.Equal("y = 2sin(2x + π/3) + 1", ElemFuncGeometry.FormatFormula(s), file: "ElemFuncWave");
        s.FuncParam = -1f; s.FuncParamB = 1f; s.FuncParamC = -MathF.PI / 6f; s.FuncParamD = -1f;
        Check.Equal("y = -sin(x - π/6) - 1", ElemFuncGeometry.FormatFormula(s), file: "ElemFuncWave");
        s.FuncParam = 0.5f; s.FuncParamB = 0.5f; s.FuncParamC = 0f; s.FuncParamD = 0f;
        Check.Equal("y = 0.5sin(0.5x)", ElemFuncGeometry.FormatFormula(s), file: "ElemFuncWave");
        Check.Equal("y = 2sin(2x + π/3) + 1",
            ElemFuncGeometry.FormatFormula(StrokeKind.Wave, 2f, 2f, MathF.PI / 3f, 1f),
            file: "ElemFuncWave");

        Check.Equal("正弦型", ToolNames.Of(Tool.Wave), file: "ElemFuncWave");
        var card = Array.Find(ShapeCatalog.All,
            p => p.Tool == Tool.Wave && p.Label == "正弦型" && p.Group == ShapeGroup.Curve);
        Check.True(card != null, "图形目录应含「正弦型」卡", file: "ElemFuncWave");
        var pv = ShapePreview.Create(card);
        Check.True(pv.Tool == Tool.Wave && pv.Kind == StrokeKind.Wave && pv.ShowAxes
                   && pv.PreviewNoAux && Near(pv.PreviewArrowHeadLen, 6f, 1e-4f)
                   && Near(pv.FuncParamB, 2f, 1e-4f),
            $"正弦型小样应开淡十字轴、ω=2、箭头 6f，实际 axes={pv.ShowAxes} ω={pv.FuncParamB}",
            file: "ElemFuncWave");
        Check.True(pv.MeltToInkParts().Count > 0, "正弦型小样应能熔墨", file: "ElemFuncWave");
    }

    [UnitTest]
    internal static void ElemFuncWave_HandlesDragAndUndo()
    {
        var s = MakeWave();
        var o = ElemFuncGeometry.OriginLocal(s);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        var eq = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.FuncParam2);
        var peak = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.FuncParam);
        Check.True(Near(eq.X, o.X, 0.05f) && Near(eq.Y, o.Y, 0.05f),
            $"(x₀, B) 平衡/初相手柄默认应在原点，实际 ({eq.X:F1},{eq.Y:F1})", file: "ElemFuncWave");
        Check.True(Near(peak.X, o.X + MathF.PI * 0.5f * unit, 0.05f)
                   && Near(peak.Y, o.Y - unit, 0.05f),
            $"(x₀+π/2ω, B+A) 波峰手柄默认应在 (π/2, 1)，实际 ({peak.X:F1},{peak.Y:F1})",
            file: "ElemFuncWave");
        var handles = new ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(s, handles);
        Check.True(hn == 6 && handles[0] == ShapeHandle.FuncParam2
                   && handles[1] == ShapeHandle.FuncParam
                   && handles[2] == ShapeHandle.AxisRight && handles[3] == ShapeHandle.AxisLeft
                   && handles[4] == ShapeHandle.AxisTop && handles[5] == ShapeHandle.AxisBottom,
            $"正弦型默认应发 2 颗数学手柄 + 四端轴手柄，实际 hn={hn}", file: "ElemFuncWave");

        // 平衡/初相点：左右改 φ（经典角轻吸附），上下改 B（0.5 步长轻吸附）。
        var eqLocal = LocalOfMath(s, -MathF.PI / 3f + 0.04f, 1.04f);
        ElemFuncHandles.FuncParam2FromLocal(s, eqLocal, true,
            out float nb, out float nc, out bool hasC, out float nd, out bool hasD);
        Check.True(float.IsNaN(nb) && hasC && hasD
                   && Near(nc, MathF.PI / 3f, 1e-4f) && Near(nd, 1f, 1e-4f),
            $"拖平衡手柄应改 φ→π/3、B→1.0，实际 φ={nc:F3} B={nd:F3}", file: "ElemFuncWave");
        Check.Equal("φ = π/3, B = 1.0", ElemFuncWave.FormatPhaseReadout(nc, nd),
            file: "ElemFuncWave");
        Check.Equal("π/6", ElemFuncWave.FormatClassicPhi(MathF.PI / 6f), file: "ElemFuncWave");

        // 波峰点：上下改 A（避开 |A|<0.15、可跨 0 翻转），左右改 ω（经典档轻吸附）。
        float aVert = ElemFuncHandles.FuncParamFromLocal(s,
            LocalOfMath(s, MathF.PI / 2f, 2.03f), true, out float omega, out bool hasOmega);
        Check.True(hasOmega && Near(aVert, 2f, 1e-4f) && Near(omega, 1f, 1e-4f),
            $"拖波峰点应改 A→2.0、ω→1.0，实际 A={aVert:F3} ω={omega:F3}", file: "ElemFuncWave");
        Check.Equal("A = 2.0, ω = 1.0", ElemFuncWave.FormatPeakReadout(aVert, omega),
            file: "ElemFuncWave");
        float aHoriz = ElemFuncHandles.FuncParamFromLocal(s,
            LocalOfMath(s, MathF.PI / 4f, 1f), true, out float omega2, out _);
        Check.True(Near(aHoriz, 1f, 1e-4f) && Near(omega2, 2f, 1e-4f),
            $"水平拖波峰点应改 ω→2.0，实际 A={aHoriz:F3} ω={omega2:F3}", file: "ElemFuncWave");
        float aNeg = ElemFuncWave.PeakFromLocal(s, LocalOfMath(s, MathF.PI / 2f, -1f), true, out _);
        Check.True(Near(aNeg, -1f, 1e-4f), $"A 应可跨 0 翻转为 -1，实际 {aNeg:F3}", file: "ElemFuncWave");
        float aGap = ElemFuncWave.PeakFromLocal(s, LocalOfMath(s, MathF.PI / 2f, 0.02f), false, out _);
        Check.True(Near(aGap, ElemFuncWave.AGap, 1e-4f),
            $"|A|<0.15 应被避开到 0.15，实际 {aGap:F3}", file: "ElemFuncWave");

        // 一步撤销：A/ω/φ/B 同时写入且撤销回 NaN 默认、重做恢复。
        var doc = new InkDocument();
        doc.AddStroke(s);
        doc.ClearHistory();
        bool ok = doc.ApplyGeometry(s, ConicAuxGeometry.CopyPoints(s),
            newFuncParam: 2f, newFuncParamB: 2f,
            newFuncParamC: MathF.PI / 3f, newFuncParamD: 1f);
        Check.True(ok && doc.UndoDepth == 1 && Near(s.FuncParam, 2f, 1e-4f)
                   && Near(s.FuncParamB, 2f, 1e-4f) && Near(s.FuncParamC, MathF.PI / 3f, 1e-4f)
                   && Near(s.FuncParamD, 1f, 1e-4f),
            "ApplyGeometry 应写回 A/ω/φ/B 且一步撤销", file: "ElemFuncWave");
        doc.Undo();
        Check.True(float.IsNaN(s.FuncParam) && float.IsNaN(s.FuncParamB)
                   && float.IsNaN(s.FuncParamC) && float.IsNaN(s.FuncParamD) && doc.UndoDepth == 0,
            "撤销应恢复 A/ω/φ/B 全为 NaN 默认", file: "ElemFuncWave");
        doc.Redo();
        Check.True(Near(s.FuncParamD, 1f, 1e-4f) && Near(s.FuncParamC, MathF.PI / 3f, 1e-4f)
                   && doc.UndoDepth == 1,
            "重做应恢复 A/ω/φ/B", file: "ElemFuncWave");
    }

    [UnitTest]
    internal static void ElemFuncWave_FourWindowIntervalAndFivePointDemo()
    {
        // 负 x 轴独立延展：窗口变宽自动续画更多周期，左侧曲线触及新边界。
        var ext = MakeWave(20f, 200f, 100f);
        var o = ElemFuncGeometry.OriginLocal(ext);
        int before = CountPoints(ElemFuncGeometry.MainPolylines(ext));
        float leftBefore = float.MaxValue;
        foreach (var line in ElemFuncGeometry.MainPolylines(ext))
            foreach (var p in line) leftBefore = MathF.Min(leftBefore, p.X);
        ext.SetFuncNegHalf(600f, 100f);
        var afterLines = ElemFuncGeometry.MainPolylines(ext);
        int after = CountPoints(afterLines);
        float leftAfter = float.MaxValue;
        bool afterInBox = true;
        var ebox = ElemFuncGeometry.BoxLocal(ext);
        foreach (var line in afterLines)
            foreach (var p in line)
            {
                leftAfter = MathF.Min(leftAfter, p.X);
                afterInBox &= p.X >= ebox.MinX - 0.05f && p.X <= ebox.MaxX + 0.05f
                           && p.Y >= ebox.MinY - 0.05f && p.Y <= ebox.MaxY + 0.05f;
            }
        Check.True(after > before && afterInBox && leftBefore < o.X - 180f
                   && Near(leftAfter, o.X - 600f, 0.8f),
            $"负 x 延展到 600 应自动续画更多周期并贴到新左边界，点数 {before}->{after} 左界 {leftAfter:F1}/{o.X - 600f:F1}",
            file: "ElemFuncWave");

        // 区间最值：y=2sin x 在 [-2,2] 最大值 2（π/2）、最小值 -2（-π/2）。
        var iv = MakeWave();
        iv.FuncParam = 2f; iv.FuncParamB = 1f; iv.FuncParamC = 0f; iv.FuncParamD = 0f;
        iv.SetFuncShowInterval(true);
        iv.SetFuncInterval(-2f, 2f);
        ElemFuncInterval.EffectiveInterval(iv, out float x1, out float x2);
        ElemFuncInterval.EvaluateExtrema(iv, x1, x2, out var extrema);
        Check.True(Near(x1, -2f, 0.01f) && Near(x2, 2f, 0.01f) && extrema.Valid
                   && Near(extrema.MaxY, 2f, 0.02f) && Near(extrema.MinY, -2f, 0.02f)
                   && Near(extrema.MaxX, MathF.PI * 0.5f, 0.02f)
                   && Near(extrema.MinX, -MathF.PI * 0.5f, 0.02f)
                   && extrema.HighlightSegments.Count > 0,
            $"区间 [-2,2] 最值应为 max=2@π/2、min=-2@-π/2，实际 max={extrema.MaxY:F2}@{extrema.MaxX:F2} min={extrema.MinY:F2}@{extrema.MinX:F2}",
            file: "ElemFuncWave");

        // 五点作图法：五个关键点 + 坐标胶囊；演示 Phase1/2/3 与读数。
        var demoS = MakeWave();
        var fp = ElemFuncWave.FivePointsLocal(demoS);
        Check.Equal(5, fp.Count, file: "ElemFuncWave");
        for (int i = 0; i < 5; i++)
        {
            float eu = i * MathF.PI * 0.5f;
            float ev = MathF.Sin(eu);
            Check.True(Near(fp[i].U, eu, 1e-4f) && Near(fp[i].V, ev, 1e-4f)
                       && fp[i].Label == ElemFuncWave.FormatPointLabel(eu, ev),
                $"五点作图第 {i} 点应为 ({eu:F3},{ev:F3})，实际 ({fp[i].U:F3},{fp[i].V:F3}) {fp[i].Label}",
                file: "ElemFuncWave");
        }
        Check.Equal("(0, 0)", fp[0].Label, file: "ElemFuncWave");
        Check.True(ElemFuncDemo.Supports(StrokeKind.Wave) && ElemFuncDemo.Handles(demoS)
                   && ElemFuncDemo.Readout(demoS) == "五点作图法",
            "正弦型应支持统一五点作图演示且读数为「五点作图法」", file: "ElemFuncWave");
        var samples = ElemFuncDemo.PlotSamplePoints(demoS);
        Check.True(samples.Count == 5 && samples[0].IsKey
                   && Vector2.Distance(samples[0].Local, fp[0].Local) < 1e-3f
                   && samples[4].Label == fp[4].Label,
            "演示样本应为 FivePointsLocal 的 5 个关键点及坐标标签", file: "ElemFuncWave");
        ElemFuncDemo.Enter(demoS);
        Check.True(demoS.ConicDemoOn && demoS.ConicDemoPlaying
                   && ElemFuncDemo.PlotPhase(0f) == 1
                   && ElemFuncDemo.PlotPhase(0.50f) == 2
                   && ElemFuncDemo.PlotPhase(0.95f) == 3
                   && ElemFuncDemo.VisiblePlotSampleCount(5, 0.12f) == 2,
            "正弦型演示应走 Phase1/2/3 周期", file: "ElemFuncWave");
        var fullTrace = ElemFuncDemo.PlotTracePolylines(demoS, 0.94f);
        var partTrace = ElemFuncDemo.PlotTracePolylines(demoS, 0.60f);
        float fullLen = PolylineLength(fullTrace), partLen = PolylineLength(partTrace);
        Check.True(fullTrace.Count >= 1 && fullTrace[0].Count >= 2 && fullLen > partLen && partLen > 0.1f,
            $"Phase2 曲线应由左向右沿可见窗口逐段描出，长度 {partLen:F1}->{fullLen:F1}", file: "ElemFuncWave");
        Check.True(Near(fullTrace[0][0].X, ElemFuncGeometry.BoxLocal(demoS).MinX, 0.8f)
                   && Near(fullTrace[0][^1].X, ElemFuncGeometry.BoxLocal(demoS).MaxX, 0.8f),
            "五点作图 Phase2/3 应覆盖整个可见窗口", file: "ElemFuncWave");
        ElemFuncDemo.Exit(demoS);
        Check.True(!demoS.ConicDemoOn && !demoS.ConicDemoPlaying, "退出演示应清理运行态", file: "ElemFuncWave");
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
    internal static void ElemFuncWave_SerializerV46AndPanel()
    {
        var s = MakeWave(20f, 200f, 100f);
        s.FuncParam = 2f; s.FuncParamB = 2f; s.FuncParamC = MathF.PI / 3f; s.FuncParamD = 1f;
        s.FuncShowInverse = true; s.FocusTriangle = true; s.FuncShowFormula = true;
        s.FuncShowInterval = true; s.Grid = true;
        s.FuncNegHalfX = 300f; s.FuncNegHalfY = 120f;
        s.FuncIntervalA = -1f; s.FuncIntervalB = 2f;
        var clone = s.Clone();
        Check.True(clone.Kind == StrokeKind.Wave && Near(clone.FuncParamD, 1f, 1e-4f)
                   && Near(clone.FuncParamB, 2f, 1e-4f) && Near(clone.FuncNegHalfX, 300f, 1e-4f),
            "Clone 应复制正弦型全部复用字段", file: "ElemFuncWave");

        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Tool == Tool.Wave && back.Kind == StrokeKind.Wave
                   && Near(back.FuncParam, 2f, 1e-4f) && Near(back.FuncParamB, 2f, 1e-4f)
                   && Near(back.FuncParamC, MathF.PI / 3f, 1e-4f) && Near(back.FuncParamD, 1f, 1e-4f)
                   && back.FuncShowInverse && back.FocusTriangle && back.FuncShowFormula
                   && back.FuncShowInterval && back.Grid
                   && Near(back.FuncNegHalfX, 300f, 1e-4f) && Near(back.FuncNegHalfY, 120f, 1e-4f)
                   && Near(back.FuncUnitLocal, 20f, 1e-4f)
                   && Near(back.FuncIntervalA, -1f, 1e-4f) && Near(back.FuncIntervalB, 2f, 1e-4f),
            "v46 正弦型字段应完整往返", file: "InkSerializer");

        // 面板：PilotKind.SineWave、单行数学区 3 项 + 收起/通用区、溢出 5 行顺序。
        Check.True(UnifiedShapePanel.KindOf(s) == PilotKind.SineWave
                   && UnifiedShapePanel.IsElemFuncPilot(PilotKind.SineWave),
            "KindOf(Wave) 应为 PilotKind.SineWave 且按初等函数面板处理", file: "ElemFuncWave");
        Check.Equal("原图 sin x", UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncInverse),
            file: "ElemFuncWave");
        Check.Equal("五点标注", UnifiedShapePanel.ToggleLabel(s, ContextItemId.TrigKeyPoints),
            file: "ElemFuncWave");
        var L = new ContextPanelLayout();
        var frame = new RectF { MinX = 0f, MinY = 0f, MaxX = 800f, MaxY = 600f };
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 1600f, MaxY = 900f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SineWave, frame, 1f, wide, 0, false, true);
        Check.True(!L.TwoRows && L.ItemCount == 10
                   && UnifiedShapePanel.FindItem(L, ContextItemId.Axes) == 1
                   && UnifiedShapePanel.FindItem(L, ContextItemId.Demo) == 2
                   && UnifiedShapePanel.FindItem(L, ContextItemId.FuncTransform) == 3
                   && UnifiedShapePanel.FindItem(L, ContextItemId.MoreMath) == 4
                   && UnifiedShapePanel.FindItem(L, ContextItemId.FuncInverse) == -1,
            $"正弦型数学区应单行 [✕][坐标系][▶演示][图像变换][⌄更多]，实际 items={L.ItemCount} twoRows={L.TwoRows}",
            file: "ElemFuncWave");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SineWave, frame, 1f, wide, 0, false, true,
            moreOpen: true);
        var wantMore = new[]
        {
            ContextItemId.FuncInverse, ContextItemId.TrigKeyPoints, ContextItemId.FuncFormula,
            ContextItemId.AxesGrid, ContextItemId.FuncInterval, ContextItemId.FuncTangent,
        };
        bool moreOk = L.MoreCount == 6 && !L.MorePopup.IsEmpty;
        for (int i = 0; i < wantMore.Length && moreOk; i++) moreOk &= L.MoreIds[i] == wantMore[i];
        Check.True(moreOk, $"正弦型溢出弹层应为 6 行（原图 sin x/五点标注/解析式/网格/区间最值/切线），实际 {L.MoreCount}",
            file: "ElemFuncWave");
    }
}
