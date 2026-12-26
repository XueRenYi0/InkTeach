// [职责] 统一架构收口·阶段 A 单元测试：四向独立视野窗口、v46 序列化往返与 v45 回退。
// [测试] --unittest ElemFuncStageA

using System;
using System.Collections.Generic;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsElemFuncStageA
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

    private static bool Near(float a, float b, float tol) => MathF.Abs(a - b) <= tol;

    [UnitTest]
    internal static void ElemFuncStageA_FourWindow_FrameSamplingAndUndo()
    {
        var s = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        s.FuncParam = 2f;
        var o = ElemFuncGeometry.OriginLocal(s);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        int rev = s.Revision;
        s.SetFuncNegHalf(180f, 150f);
        Check.True(s.Revision == rev + 1 && Near(s.FuncNegHalfX, 180f, 1e-4f)
                   && Near(s.FuncNegHalfY, 150f, 1e-4f),
            "SetFuncNegHalf 应写入负半宽/半高并抬 Revision", file: "ElemFuncStageA");

        ElemFuncGeometry.LocalFrame4(s, out var lo, out float lu, out float minU, out float maxU,
            out float minV, out float maxV);
        var box = ElemFuncGeometry.BoxLocal(s);
        Check.True(lo == o && Near(lu, unit, 1e-4f) && Near(minU, -180f / unit, 1e-3f)
                   && Near(maxU, 90f / unit, 1e-3f) && Near(minV, -150f / unit, 1e-3f)
                   && Near(maxV, 90f / unit, 1e-3f),
            $"LocalFrame4 应为 minU={-180f / unit:F2}..{90f / unit:F2}, minV={-150f / unit:F2}..{90f / unit:F2}，实际 {minU:F2}..{maxU:F2}, {minV:F2}..{maxV:F2}",
            file: "ElemFuncStageA");
        Check.True(Near(box.MinX, o.X - 180f, 1e-3f) && Near(box.MaxX, o.X + 90f, 1e-3f)
                   && Near(box.MinY, o.Y - 90f, 1e-3f) && Near(box.MaxY, o.Y + 150f, 1e-3f),
            $"BoxLocal 应为四向非对称框，实际 ({box.MinX:F1},{box.MinY:F1})-({box.MaxX:F1},{box.MaxY:F1})",
            file: "ElemFuncStageA");

        foreach (var kind in new[]
                 {
                     StrokeKind.Reciprocal, StrokeKind.Exponential, StrokeKind.Logarithmic,
                     StrokeKind.PowerFunc, StrokeKind.Linear, StrokeKind.Quadratic, StrokeKind.CheckFunc,
                 })
        {
            var f = MakeFunc(Tool.Reciprocal, kind);
            f.SetFuncNegHalf(180f, 150f);
            var fb = ElemFuncGeometry.BoxLocal(f);
            var lines = ElemFuncGeometry.MainPolylines(f);
            bool inside = lines.Count > 0;
            foreach (var line in lines)
                foreach (var p in line)
                    inside &= p.X >= fb.MinX - 0.05f && p.X <= fb.MaxX + 0.05f
                              && p.Y >= fb.MinY - 0.05f && p.Y <= fb.MaxY + 0.05f;
            Check.True(inside, $"{kind} 四向采样必须严格落在四向框内", file: "ElemFuncStageA");
        }

        var rp = ElemFuncGeometry.MainPolylines(s);
        float leftMost = float.MaxValue;
        foreach (var b in rp)
            foreach (var p in b) leftMost = MathF.Min(leftMost, p.X);
        Check.True(Near(leftMost, o.X - 180f, 0.5f),
            $"反比例左支应触及负 x 边界 {o.X - 180f:F1}，实际 {leftMost:F1}", file: "ElemFuncStageA");

        // 区间端点按四向 minU..maxU 裁剪，而不是固定对称。
        var lin = MakeFunc(Tool.Linear, StrokeKind.Linear);
        lin.SetFuncNegHalf(200f, 150f);
        lin.SetFuncShowInterval(true);
        lin.SetFuncInterval(-100f, 100f);
        ElemFuncInterval.EffectiveInterval(lin, out float x1, out float x2);
        ElemFuncGeometry.LocalFrame4(lin, out _, out _, out float lMinU, out float lMaxU, out _, out _);
        Check.True(Near(x1, lMinU, 0.02f) && Near(x2, lMaxU, 0.02f),
            $"区间端点应裁剪到四向窗口 [{lMinU:F2},{lMaxU:F2}]，实际 [{x1:F2},{x2:F2}]", file: "ElemFuncStageA");

        // 拖负轴端写回 + 一步撤销（含 NaN 旧值恢复）。
        var s2 = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        var doc = new InkDocument();
        doc.AddStroke(s2);
        doc.ClearHistory();
        bool ok = doc.ApplyGeometry(s2, ConicAuxGeometry.CopyPoints(s2),
            newFuncNegHalfX: 200f, newFuncNegHalfY: 120f);
        Check.True(ok && Near(s2.FuncNegHalfX, 200f, 1e-4f) && Near(s2.FuncNegHalfY, 120f, 1e-4f)
                   && doc.UndoDepth == 1,
            "ApplyGeometry 应写回 FuncNegHalfX/Y 且一步撤销", file: "ElemFuncStageA");
        doc.Undo();
        Check.True(float.IsNaN(s2.FuncNegHalfX) && float.IsNaN(s2.FuncNegHalfY) && doc.UndoDepth == 0,
            "撤销应恢复 FuncNegHalfX/Y = NaN", file: "ElemFuncStageA");
        doc.Redo();
        Check.True(Near(s2.FuncNegHalfX, 200f, 1e-4f) && Near(s2.FuncNegHalfY, 120f, 1e-4f),
            "重做应恢复负半宽/半高", file: "ElemFuncStageA");

        s.SetShowAxes(true);
        var axes = ConicAuxGeometry.AxesBoundsLocal(s);
        Check.True(axes.MinX <= box.MinX && axes.MaxX >= box.MaxX
                   && axes.MinY <= box.MinY && axes.MaxY >= box.MaxY,
            $"坐标系外接应覆盖四向框，实际 axis=({axes.MinX:F1},{axes.MinY:F1})-({axes.MaxX:F1},{axes.MaxY:F1})",
            file: "ElemFuncStageA");
    }

    /// <summary>
    /// 2026-12-25 实机：初等函数 / 三角函数的局部坐标系四端露头收紧——
    ///   · 负半轴端（-x、-y，无箭头）只留极小收口余量（紧贴框边）；
    ///   · 正半轴端（+x、+y，有箭头）只多伸出「箭头长度 + 6」刚好完整露出箭头；
    ///   · PaddedBounds 完整包住箭头与延展端；圆锥曲线仍保留宽松余量（零回归）。
    /// </summary>
    [UnitTest]
    internal static void ElemFuncStageA_AxesExtentsTightEnds_ArrowCovered()
    {
        var s = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        s.FuncParam = 2f;
        s.SetFuncNegHalf(240f, 180f);
        s.ShowAxes = true; s.Grid = true; s.InvalidateMetrics();
        var box = ElemFuncGeometry.BoxLocal(s);
        var ax = ConicAuxGeometry.AxesBoundsLocal(s);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        float head = Math.Clamp(unit * 0.18f, 6f, 18f);
        float negPad = MathF.Min(6f, 0.04f * unit);
        float posPad = head + 6f;
        Check.True(Near(ax.MinX, box.MinX - negPad, 0.15f) && Near(ax.MaxY, box.MaxY + negPad, 0.15f),
            $"初等函数负半轴应收紧到框边（只留 {negPad:F2}）：ax=({ax.MinX:F2},{ax.MaxY:F2}) box=({box.MinX:F2},{box.MaxY:F2})",
            file: "ElemFuncStageA");
        Check.True(Near(ax.MaxX, box.MaxX + posPad, 0.15f) && Near(ax.MinY, box.MinY - posPad, 0.15f),
            $"初等函数正半轴应只多伸出箭头+6（{posPad:F2}）：ax=({ax.MaxX:F2},{ax.MinY:F2}) box=({box.MaxX:F2},{box.MinY:F2})",
            file: "ElemFuncStageA");
        var pb = s.PaddedBounds;
        foreach (var line in ConicAuxGeometry.AxesPolylines(s))
            foreach (var q in line)
                Check.True(pb.MinX <= q.X + 0.01f && pb.MaxX >= q.X - 0.01f
                           && pb.MinY <= q.Y + 0.01f && pb.MaxY >= q.Y - 0.01f,
                    $"PaddedBounds 必须完整包住轴线与箭头点 ({q.X:F1},{q.Y:F1})", file: "ElemFuncStageA");

        var sine = new Stroke { Tool = Tool.Sine, Kind = StrokeKind.Sine, Color = new Color4(0f, 0f, 0f, 1f), Width = 2f, ShowAxes = true, Grid = true };
        sine.AddPoint(300f, 1000f, 1f, 0);
        sine.AddPoint(500f, 900f, 1f, 0);
        sine.SetFuncUnitLocal(40f);
        sine.SetFuncNegHalf(80f, float.NaN);
        sine.InvalidateMetrics();
        var sbox = ElemFuncGeometry.BoxLocal(sine);
        var sax = ConicAuxGeometry.AxesBoundsLocal(sine);
        float su = ElemFuncGeometry.GridUnitLocal(sine);
        float shead = Math.Clamp(su * 0.18f, 6f, 18f);
        float sneg = MathF.Min(6f, 0.04f * su);
        float sspread = shead * 0.45f;
        float sNegAllow = MathF.Max(sneg, sspread);
        Check.True(sbox.MinX - sax.MinX > -0.01f && sbox.MinX - sax.MinX <= sNegAllow + 0.2f
                   && sax.MaxY - sbox.MaxY > -0.01f && sax.MaxY - sbox.MaxY <= sNegAllow + 0.2f,
            $"正弦负半轴应紧贴框边（只留收口/箭头翼 {sNegAllow:F2} 以内）：ax=({sax.MinX:F2},{sax.MaxY:F2}) box=({sbox.MinX:F2},{sbox.MaxY:F2})",
            file: "ElemFuncStageA");
        Check.True(Near(sax.MaxX, sbox.MaxX + shead + 6f, 0.2f) && Near(sax.MinY, sbox.MinY - shead - 6f, 0.2f),
            $"正弦正半轴只伸出箭头+6：ax=({sax.MaxX:F2},{sax.MinY:F2}) box=({sbox.MaxX:F2},{sbox.MinY:F2})",
            file: "ElemFuncStageA");
        var spb = sine.PaddedBounds;
        foreach (var line in ConicAuxGeometry.AxesPolylines(sine))
            foreach (var q in line)
                Check.True(spb.MinX <= q.X + 0.01f && spb.MaxX >= q.X - 0.01f
                           && spb.MinY <= q.Y + 0.01f && spb.MaxY >= q.Y - 0.01f,
                    $"正弦 PaddedBounds 包住箭头与延展端 ({q.X:F1},{q.Y:F1})", file: "ElemFuncStageA");

        var el = new Stroke
        {
            Tool = Tool.ConicEllipse, Kind = StrokeKind.ConicEllipse,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 2f, ShowAxes = true,
        };
        el.AddPoint(100f, 100f, 1f, 0); el.SetEnd(320f, 190f); el.InvalidateMetrics();
        var ebox = ConicAuxGeometry.BodyBoxLocal(el);
        var eax = ConicAuxGeometry.AxesBoundsLocal(el);
        float eu = ConicAuxGeometry.GridUnitLocal(el);
        Check.True(ebox.MinX - eax.MinX > 0.1f * eu && eax.MaxX - ebox.MaxX > 0.1f * eu
                   && ebox.MinY - eax.MinY > 0.1f * eu && eax.MaxY - ebox.MaxY > 0.1f * eu,
            $"圆锥曲线仍保留宽松四端余量：eax=({eax.MinX:F1},{eax.MinY:F1})-({eax.MaxX:F1},{eax.MaxY:F1})",
            file: "ElemFuncStageA");
    }

    /// <summary>
    /// 2026-12-25：描点作图 / 五点作图演示态隐藏主体完整原曲线（7 类初等函数 + Wave + 正弦/余弦），
    /// 坐标系 / 网格仍在；退出演示后主体几何完整恢复。
    /// </summary>
    [UnitTest]
    internal static void ElemFuncStageA_DemoHidesOriginalCurve_AndRestoresOnExit()
    {
        var elemKinds = new[]
        {
            (Tool.Reciprocal, StrokeKind.Reciprocal), (Tool.Exponential, StrokeKind.Exponential),
            (Tool.Logarithmic, StrokeKind.Logarithmic), (Tool.PowerFunc, StrokeKind.PowerFunc),
            (Tool.Linear, StrokeKind.Linear), (Tool.Quadratic, StrokeKind.Quadratic),
            (Tool.CheckFunc, StrokeKind.CheckFunc), (Tool.Wave, StrokeKind.Wave),
        };
        foreach (var (tool, kind) in elemKinds)
        {
            var s = MakeFunc(tool, kind);
            s.FuncParam = 2f;
            int before = s.MeltToInkParts().Count;
            Check.True(before > 0 && !s.MainCurveHiddenByDemo, $"{kind} 静态态主体曲线可见", file: "ElemFuncStageA");
            ElemFuncDemo.Enter(s);
            int during = s.MeltToInkParts().Count;
            Check.True(s.ConicDemoOn && s.MainCurveHiddenByDemo && during == 0,
                $"{kind} 描点演示中主体几何跳过完整曲线（melt {before} → {during}）", file: "ElemFuncStageA");
            ElemFuncDemo.Exit(s);
            int after = s.MeltToInkParts().Count;
            Check.True(!s.ConicDemoOn && !s.MainCurveHiddenByDemo && after == before,
                $"{kind} 退出演示恢复原曲线（melt {during} → {after}）", file: "ElemFuncStageA");
        }
        foreach (var (tool, kind) in new[]
                 {
                     (Tool.Sine, StrokeKind.Sine), (Tool.Cosine, StrokeKind.Cosine),
                     (Tool.Tangent, StrokeKind.Tangent),
                 })
        {
            var s = new Stroke
            {
                Tool = tool, Kind = kind,
                Color = new Color4(0f, 0f, 0f, 1f), Width = 2f,
                ShowAsymptotes = kind == StrokeKind.Tangent,
            };
            s.AddPoint(300f, 1000f, 1f, 0);
            s.AddPoint(kind == StrokeKind.Tangent ? 300f + 120f : 300f + 320f, 900f, 1f, 0);
            s.SetFuncUnitLocal(kind == StrokeKind.Tangent ? 40f : 40f);
            ElemFuncTrig.ApplyCreationView(s, keepUnit: true);
            ElemFuncDemo.Enter(s);
            Check.True(s.ConicDemoOn && s.MainCurveHiddenByDemo,
                $"{kind} 演示隐藏原曲线主体", file: "ElemFuncStageA");
            ElemFuncDemo.Exit(s);
            Check.True(!s.ConicDemoOn && !s.MainCurveHiddenByDemo,
                $"{kind} 退出演示恢复原曲线", file: "ElemFuncStageA");
        }
    }

    [UnitTest]
    internal static void ElemFuncStageA_SerializerV46_RoundTrip_And_V45Fallback()
    {
        var s = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        s.FuncParam = 2f;
        s.FuncShowFormula = true;
        s.FuncNegHalfX = 180f;
        s.FuncNegHalfY = 120f;
        s.FuncParamD = 3.5f;

        var clone = s.Clone();
        Check.True(Near(clone.FuncNegHalfX, 180f, 1e-4f) && Near(clone.FuncNegHalfY, 120f, 1e-4f)
                   && Near(clone.FuncParamD, 3.5f, 1e-4f),
            "Clone 应复制 FuncNegHalfX/Y 与 FuncParamD", file: "ElemFuncStageA");

        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(Near(back.FuncNegHalfX, 180f, 1e-4f) && Near(back.FuncNegHalfY, 120f, 1e-4f)
                   && Near(back.FuncParamD, 3.5f, 1e-4f) && Near(back.FuncParam, 2f, 1e-4f)
                   && back.FuncShowFormula && Near(back.Points[1].X, 190f, 1e-3f),
            "v46 四向字段应与既有字段完整往返", file: "ElemFuncStageA");

        var blank = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        var blankBack = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { blank }), out _)[0];
        Check.True(float.IsNaN(blankBack.FuncNegHalfX) && float.IsNaN(blankBack.FuncNegHalfY)
                   && float.IsNaN(blankBack.FuncParamD),
            "v46 默认 NaN 应保持往返", file: "ElemFuncStageA");

        // v45 回退：截掉末尾 v46 追加的 12 字节 + v47 追加的 5 字节 = 17 字节，并改版本号 45。
        byte[] v45 = blob.AsSpan(0, blob.Length - 17).ToArray();
        BitConverter.GetBytes(45).CopyTo(v45, 4);
        var old = InkSerializer.LoadStrokes(v45, out _)[0];
        Check.True(float.IsNaN(old.FuncNegHalfX) && float.IsNaN(old.FuncNegHalfY)
                   && float.IsNaN(old.FuncParamD) && Near(old.FuncParam, 2f, 1e-4f)
                   && old.FuncShowFormula && Near(old.Points[1].X, 190f, 1e-3f),
            "v45 旧文件读入 v46 字段默认 NaN 且既有字段不错位", file: "ElemFuncStageA");

        s.SetFuncParamD(4.25f);
        Check.True(Near(s.FuncParamD, 4.25f, 1e-4f), "SetFuncParamD 应写入预留纵向平移",
            file: "ElemFuncStageA");
    }

    [UnitTest]
    internal static void ElemFuncStageA_SpatialGridRefreshesOnRangeExtend()
    {
        Stroke MakeSine()
        {
            var w = new Stroke
            {
                Tool = Tool.Sine, Kind = StrokeKind.Sine,
                Color = new Color4(0f, 0f, 0f, 1f), Width = 2f,
                ShowAxes = true, Grid = true,
            };
            w.AddPoint(300f, 1000f, 1f, 0);
            w.AddPoint(500f, 900f, 1f, 0);
            w.SetFuncUnitLocal(40f);
            w.SetFuncNegHalf(80f, float.NaN);
            w.InvalidateMetrics();
            return w;
        }

        var wave = MakeSine();
        var doc = new InkDocument();
        doc.AddStroke(wave);
        doc.ClearHistory();
        var o = ElemFuncGeometry.OriginLocal(wave);
        var pts = ConicAuxGeometry.CopyPoints(wave);
        pts[1] = new Vector2(o.X + 300f, pts[1].Y);
        bool ok = doc.ApplyGeometry(wave, pts);
        var ax = ConicAuxGeometry.AxesBoundsLocal(wave);
        var tipRect = new RectF
        {
            MinX = ax.MaxX - 8f, MaxX = ax.MaxX + 8f,
            MinY = o.Y - 8f, MaxY = o.Y + 8f,
        };
        var hits = new List<Stroke>();
        int n = doc.QueryGrid(tipRect, hits);
        Check.True(ok && n > 0 && hits.Contains(wave),
            "拉长 +x 窗口后空间索引必须覆盖新 x 轴右端与箭头", file: "ElemFuncStageA");
        doc.Undo();
        hits.Clear();
        n = doc.QueryGrid(tipRect, hits);
        Check.True(!hits.Contains(wave), "撤销 +x 拉长后空间索引应移除旧右端范围", file: "ElemFuncStageA");

        var right = MakeSine();
        var doc2 = new InkDocument();
        doc2.AddStroke(right);
        doc2.ClearHistory();
        var pts2 = ConicAuxGeometry.CopyPoints(right);
        pts2[1] = new Vector2(o.X + 300f, pts2[1].Y);
        doc2.ApplyGeometry(right, pts2);
        var rightRect = new RectF
        {
            MinX = o.X + 210f, MaxX = o.X + 260f,
            MinY = o.Y - 40f, MaxY = o.Y + 40f,
        };
        hits.Clear();
        int n2 = doc2.QueryGrid(rightRect, hits);
        Check.True(n2 > 0 && hits.Contains(right),
            "+x 拉长后空间索引必须覆盖新增的右半周期区域", file: "ElemFuncStageA");
    }
}
