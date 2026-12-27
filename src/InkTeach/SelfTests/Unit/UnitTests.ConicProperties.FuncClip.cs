// [职责] 圆锥曲线试点阶段 3 扩展回归（拆分）：全部函数隐藏坐标系四向裁剪手柄、拖动局部裁剪与一步撤销。
// [测试] --unittest ConicProperties

using System;
using System.Numerics;
using InkEngine;
using Vortices = Vortice.Mathematics;

namespace InkTeach;

internal static partial class UnitTestsConicProperties
{
    /// <summary>
    /// 2026-12-26：全部函数（初等/三角/三次/正态/自定义）在坐标系隐藏时仍发放四向裁剪手柄，
    /// 位置在虚拟裁剪框四边中点；拖动左右裁剪柄后曲线精确只保留局部区间、单位格距不变、一步撤销恢复。
    /// </summary>
    [UnitTest]
    internal static void ElemFunc_HiddenAxes_FourClipHandles_DragAndUndo()
    {
        var kinds = new (Tool Tool, StrokeKind Kind)[]
        {
            (Tool.Reciprocal, StrokeKind.Reciprocal),
            (Tool.Exponential, StrokeKind.Exponential),
            (Tool.Logarithmic, StrokeKind.Logarithmic),
            (Tool.PowerFunc, StrokeKind.PowerFunc),
            (Tool.Linear, StrokeKind.Linear),
            (Tool.Quadratic, StrokeKind.Quadratic),
            (Tool.CubicFunc, StrokeKind.CubicFunc),
            (Tool.CheckFunc, StrokeKind.CheckFunc),
            (Tool.Sine, StrokeKind.Sine),
            (Tool.Cosine, StrokeKind.Cosine),
            (Tool.Wave, StrokeKind.Wave),
            (Tool.Tangent, StrokeKind.Tangent),
            (Tool.NormalDist, StrokeKind.NormalDist),
            (Tool.CustomFunc, StrokeKind.CustomFunc),
        };
        var hs = new ShapeHandle[12];
        foreach (var (tool, kind) in kinds)
        {
            var s = new Stroke
            {
                Tool = tool, Kind = kind,
                Color = new Vortices.Color4(0.1f, 0.1f, 0.1f, 1f), Width = 2f, ShowAxes = false,
            };
            s.AddPoint(100f, 100f, 1f, 0);
            s.AddPoint(190f, 190f, 1f, 0);
            int n = SelectionHandles.ShapeHandlesOf(s, hs);
            bool hasR = false, hasL = false, hasT = false, hasB = false;
            for (int i = 0; i < n; i++)
            {
                if (hs[i] == ShapeHandle.AxisRight) hasR = true;
                if (hs[i] == ShapeHandle.AxisLeft) hasL = true;
                if (hs[i] == ShapeHandle.AxisTop) hasT = true;
                if (hs[i] == ShapeHandle.AxisBottom) hasB = true;
            }
            Check.True(hasR && hasL && hasT && hasB,
                $"{kind} 隐藏坐标系仍发放四向裁剪手柄（n={n}）", file: "FuncClip");
            var box = ElemFuncGeometry.BoxLocal(s);
            float midX = (box.MinX + box.MaxX) * 0.5f;
            float midY = (box.MinY + box.MaxY) * 0.5f;
            var pR = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.AxisRight);
            var pL = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.AxisLeft);
            var pT = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.AxisTop);
            var pB = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.AxisBottom);
            Check.True(MathF.Abs(pR.X - box.MaxX) < 0.01f && MathF.Abs(pR.Y - midY) < 0.01f
                       && MathF.Abs(pL.X - box.MinX) < 0.01f && MathF.Abs(pL.Y - midY) < 0.01f
                       && MathF.Abs(pT.X - midX) < 0.01f && MathF.Abs(pT.Y - box.MinY) < 0.01f
                       && MathF.Abs(pB.X - midX) < 0.01f && MathF.Abs(pB.Y - box.MaxY) < 0.01f,
                $"{kind} 隐藏坐标系裁剪手柄贴四边中点", file: "FuncClip");
        }

        // 二次函数隐藏坐标系：拖右 / 左裁剪柄，单位格距与形状锁定、曲线严格只留局部区间、一步撤销恢复。
        var doc = new InkDocument();
        var q = new Stroke
        {
            Tool = Tool.Quadratic, Kind = StrokeKind.Quadratic,
            Color = new Vortices.Color4(0.1f, 0.1f, 0.1f, 1f), Width = 2f, ShowAxes = false,
        };
        q.AddPoint(100f, 100f, 1f, 0);
        q.AddPoint(190f, 190f, 1f, 0);
        doc.AddStroke(q);
        doc.ClearHistory();
        float unit0 = ElemFuncGeometry.GridUnitLocal(q);
        var o = ElemFuncGeometry.OriginLocal(q);

        var ptsR = ConicAuxGeometry.CopyPoints(q);
        ptsR[1] = ElemFuncHandles.RangeResizeCorner(q, new Vector2(o.X + 120f, o.Y), true, unit0);
        bool okR = doc.ApplyGeometry(q, ptsR, null, null, null, null, null, unit0,
            newFuncNegHalfX: 90f);
        ElemFuncGeometry.LocalFrame4(q, out _, out float unitR, out float minUR, out float maxUR,
            out _, out _);
        Check.True(okR && Near(unit0, q.FuncUnitLocal, 0.001f) && Near(unit0, unitR, 0.001f)
                   && Near(120f / unit0, maxUR, 0.03f) && Near(-90f / unit0, minUR, 0.03f)
                   && Near(1f, ElemFuncGeometry.EffectiveParam(q), 1e-4f),
            $"二次函数拖右裁剪柄：单位格距不变、x 范围收窄到 [{minUR:F2},{maxUR:F2}]、参数不变", file: "FuncClip");
        bool clippedR = true;
        var branchesR = ElemFuncGeometry.MainPolylines(q);
        foreach (var b in branchesR)
            foreach (var pt in b)
                if (pt.X > o.X + 120f + 0.5f) clippedR = false;
        Check.True(branchesR.Count > 0 && clippedR,
            "拖右裁剪柄后曲线采样精确只保留局部区间（不越过右边界）", file: "FuncClip");

        bool shapeOk = true;
        foreach (var b in branchesR)
            foreach (var pt in b)
            {
                float u = (pt.X - o.X) / unit0;
                float v = -(pt.Y - o.Y) / unit0;
                if (MathF.Abs(v - (u * u - 1f)) > 0.05f) shapeOk = false;
            }
        Check.True(shapeOk, "隐藏坐标系裁剪后曲线形状（单位格距/函数式）严格不变形", file: "FuncClip");
        Check.True(doc.Undo() && doc.UndoDepth == 0 && float.IsNaN(q.FuncUnitLocal)
                   && Near(o.X + 90f, q.Points[1].X, 0.01f) && Near(o.Y + 90f, q.Points[1].Y, 0.01f),
            "撤销右裁剪柄：点表 / 格距 / 视野一步恢复", file: "FuncClip");

        var ptsL = ConicAuxGeometry.CopyPoints(q);
        float newNegX = ElemFuncHandles.RangeResizeNegHalf(q, new Vector2(o.X - 60f, o.Y), true, unit0);
        bool okL = doc.ApplyGeometry(q, ptsL, null, null, null, null, null, unit0,
            newFuncNegHalfX: newNegX, newFuncNegHalfY: 90f);
        ElemFuncGeometry.LocalFrame4(q, out _, out float unitL, out float minUL, out float maxUL,
            out _, out _);
        bool clippedL = true;
        var branchesL = ElemFuncGeometry.MainPolylines(q);
        foreach (var b in branchesL)
            foreach (var pt in b)
                if (pt.X < o.X - newNegX - 0.5f) clippedL = false;
        Check.True(okL && doc.UndoDepth == 1 && Near(unit0, q.FuncUnitLocal, 0.001f)
                   && Near(unit0, unitL, 0.001f) && Near(-newNegX / unit0, minUL, 0.03f)
                   && Near(3.5f, maxUL, 0.03f) && branchesL.Count > 0 && clippedL,
            $"二次函数拖左裁剪柄：格距不变、x 范围收窄到 [{minUL:F2},{maxUL:F2}]、曲线只留局部", file: "FuncClip");
        Check.True(doc.Undo() && doc.UndoDepth == 0 && float.IsNaN(q.FuncUnitLocal)
                   && float.IsNaN(q.FuncNegHalfX) && float.IsNaN(q.FuncNegHalfY)
                   && Near(o.X + 90f, q.Points[1].X, 0.01f) && Near(o.Y + 90f, q.Points[1].Y, 0.01f),
            "撤销左裁剪柄：负半宽 / 格距 / 点表一步恢复", file: "FuncClip");
    }
}
