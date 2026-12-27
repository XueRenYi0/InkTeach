// [职责] 初等函数第二批·子阶段 1：X/Y 视野范围独立延展手柄的 E2E 回归（--elemfunctest）。
// [测试] --elemfunctest

using System.Numerics;
using InkEngine;

namespace InkTeach;

internal sealed partial class App
{
    private (int pass, int fail) ElemFuncRangeDragTests()
    {
        var c = new ElemCheck();

        // ---- 反比例 y = 2/x：拖 AxisRight 外拉 2 倍（halfX 160 → 320） ----
        var r = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal);
        r.FuncParam = 2f;
        ElemSelect(r);
        var o = ElemFuncGeometry.OriginLocal(r);
        var corner0 = new Vector2(r.Points[1].X, r.Points[1].Y);
        ElemFuncGeometry.LocalFrame(r, out _, out float unit0, out float maxU0, out float maxV0);
        float gridUnit0 = ElemFuncGeometry.GridUnitLocal(r);
        var hx = SelectionHandles.ShapeHandleCanvasPosition(r, ShapeHandle.AxisRight);
        bool tookX = SelectionGestureForTest(hx.X, hx.Y);
        var targetX = Vector2.Transform(new Vector2(o.X + 320f, o.Y), r.Transform);
        UpdateSelectionGestureForTest(targetX.X, targetX.Y);
        var readX = VertexReadout;
        float valX = VertexReadoutValue;
        float previewUnitX = VertexPreviewFuncUnit;
        var rp = VertexPreviewPoints;
        bool previewX = VertexDragging && VertexPreviewStroke == r && rp != null && rp.Count >= 2
            && ElemNear(rp[1].X, o.X + 320f, 0.2f) && ElemNear(rp[1].Y, o.Y - 120f, 0.2f)
            && ElemNear(previewUnitX, gridUnit0, 0.01f);
        string labelX = ElemFuncHandles.FormatRangeReadout(true, valX);
        EndSelectionGestureForTest();
        SettleFrames(12);
        ElemFuncGeometry.LocalFrame(r, out _, out float unit1, out float maxU1, out float maxV1);
        float farX = float.MinValue;
        foreach (var b in ElemFuncGeometry.MainPolylines(r))
            foreach (var p in b) farX = MathF.Max(farX, p.X);
        c.Ok("反比例·拖 AxisRight 外拉 2 倍：格距锁定、k 不变、maxU 翻倍、曲线伸展到新范围",
            tookX && previewX && readX == VertexReadoutKind.FuncRangeX
            && ElemNear(valX, maxU0 * 2f, 0.03f) && labelX == $"+x = {maxU0 * 2f:F1}"
            && ElemNear(r.FuncParam, 2f, 1e-4f) && ElemNear(r.FuncUnitLocal, gridUnit0, 0.01f)
            && ElemNear(ElemFuncGeometry.GridUnitLocal(r), gridUnit0, 0.01f)
            && ElemNear(unit1, gridUnit0, 0.01f)
            && ElemNear(maxU1, maxU0 * 2f, 0.03f) && ElemNear(maxV1, maxV0, 0.03f)
            && ElemNear(farX, o.X + 320f, 0.3f) && Doc.UndoDepth == 1,
            $"took={tookX} preview={previewX} read={readX} v={valX:F2} label={labelX} "
            + $"k={r.FuncParam} unit={r.FuncUnitLocal:F2}/{gridUnit0:F2} "
            + $"maxU={maxU0:F2}->{maxU1:F2} maxV={maxV1:F2} farX={farX:F1}/{o.X + 320f:F1} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(10);
        ElemFuncGeometry.LocalFrame(r, out _, out _, out float maxUR, out float maxVR);
        c.Ok("反比例·撤销 AxisRight：点表 / FuncUnitLocal(NaN) / 视野完整恢复",
            float.IsNaN(r.FuncUnitLocal) && ElemNear(r.Points[1].X, corner0.X, 0.01f)
            && ElemNear(r.Points[1].Y, corner0.Y, 0.01f)
            && ElemNear(maxUR, maxU0, 0.02f) && ElemNear(maxVR, maxV0, 0.02f)
            && ElemNear(ElemFuncGeometry.GridUnitLocal(r), gridUnit0, 0.01f) && Doc.UndoDepth == 0,
            $"unit={r.FuncUnitLocal} pt=({r.Points[1].X:F1},{r.Points[1].Y:F1}) "
            + $"maxU={maxUR:F2} maxV={maxVR:F2} undo={Doc.UndoDepth}");

        // ---- 反比例 y = 2/x：拖 AxisTop 外拉 2 倍（halfY 120 → 240，自动格距本会变，必须被锁住） ----
        var t = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal);
        t.FuncParam = 2f;
        ElemSelect(t);
        var o2 = ElemFuncGeometry.OriginLocal(t);
        var cornerT0 = new Vector2(t.Points[1].X, t.Points[1].Y);
        ElemFuncGeometry.LocalFrame(t, out _, out float unitT0, out float maxUT0, out float maxVT0);
        float gridUnitT0 = ElemFuncGeometry.GridUnitLocal(t);
        var hy = SelectionHandles.ShapeHandleCanvasPosition(t, ShapeHandle.AxisTop);
        bool tookY = SelectionGestureForTest(hy.X, hy.Y);
        var targetY = Vector2.Transform(new Vector2(o2.X, o2.Y - 240f), t.Transform);
        UpdateSelectionGestureForTest(targetY.X, targetY.Y);
        var readY = VertexReadout;
        float valY = VertexReadoutValue;
        float previewUnitY = VertexPreviewFuncUnit;
        var tp = VertexPreviewPoints;
        bool previewY = VertexDragging && VertexPreviewStroke == t && tp != null && tp.Count >= 2
            && ElemNear(tp[1].X, o2.X + 160f, 0.2f) && ElemNear(tp[1].Y, o2.Y - 240f, 0.2f)
            && ElemNear(previewUnitY, gridUnitT0, 0.01f);
        string labelY = ElemFuncHandles.FormatRangeReadout(false, valY);
        EndSelectionGestureForTest();
        SettleFrames(12);
        ElemFuncGeometry.LocalFrame(t, out _, out float unitT1, out float maxUT1, out float maxVT1);
        float farTop = float.MaxValue;
        foreach (var b in ElemFuncGeometry.MainPolylines(t))
            foreach (var p in b) farTop = MathF.Min(farTop, p.Y);
        c.Ok("反比例·拖 AxisTop 外拉 2 倍：maxV 翻倍、maxU 与锁定格距不变、曲线伸展到上边界",
            tookY && previewY && readY == VertexReadoutKind.FuncRangeY
            && ElemNear(valY, maxVT0 * 2f, 0.03f) && labelY == $"+y = {maxVT0 * 2f:F1}"
            && ElemNear(t.FuncParam, 2f, 1e-4f) && ElemNear(t.FuncUnitLocal, gridUnitT0, 0.01f)
            && ElemNear(ElemFuncGeometry.GridUnitLocal(t), gridUnitT0, 0.01f)
            && ElemNear(unitT1, unitT0, 0.01f)
            && ElemNear(maxUT1, maxUT0, 0.03f) && ElemNear(maxVT1, maxVT0 * 2f, 0.03f)
            && ElemNear(farTop, o2.Y - 240f, 0.3f) && Doc.UndoDepth == 1,
            $"took={tookY} preview={previewY} read={readY} v={valY:F2} label={labelY} "
            + $"k={t.FuncParam} unit={t.FuncUnitLocal:F2}/{gridUnitT0:F2} "
            + $"maxU={maxUT1:F2}/{maxUT0:F2} maxV={maxVT0:F2}->{maxVT1:F2} "
            + $"farTop={farTop:F1}/{o2.Y - 240f:F1} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(10);
        ElemFuncGeometry.LocalFrame(t, out _, out _, out float maxUTR, out float maxVTR);
        c.Ok("反比例·撤销 AxisTop：点表 / FuncUnitLocal(NaN) / 视野完整恢复",
            float.IsNaN(t.FuncUnitLocal) && ElemNear(t.Points[1].X, cornerT0.X, 0.01f)
            && ElemNear(t.Points[1].Y, cornerT0.Y, 0.01f)
            && ElemNear(maxUTR, maxUT0, 0.02f) && ElemNear(maxVTR, maxVT0, 0.02f)
            && ElemNear(ElemFuncGeometry.GridUnitLocal(t), gridUnitT0, 0.01f) && Doc.UndoDepth == 0,
            $"unit={t.FuncUnitLocal} pt=({t.Points[1].X:F1},{t.Points[1].Y:F1}) "
            + $"maxU={maxUTR:F2} maxV={maxVTR:F2} undo={Doc.UndoDepth}");

        // ---- 隐藏坐标系：仍发四向裁剪手柄；拖右裁剪柄报 x ∈ [min,max]、单位格距不变、曲线只留局部、一步撤销 ----
        var q = ElemPilot(Tool.Quadratic, StrokeKind.Quadratic);
        q.SetShowAxes(false);
        q.InvalidateMetrics();
        ElemSelect(q);
        SettleFrames(10);
        var qh = new ShapeHandle[12];
        int qhn = SelectionHandles.ShapeHandlesOf(q, qh);
        bool four = false, hasR = false, hasL = false, hasT = false, hasB = false;
        for (int i = 0; i < qhn; i++)
        {
            if (qh[i] == ShapeHandle.AxisRight) hasR = true;
            if (qh[i] == ShapeHandle.AxisLeft) hasL = true;
            if (qh[i] == ShapeHandle.AxisTop) hasT = true;
            if (qh[i] == ShapeHandle.AxisBottom) hasB = true;
        }
        four = hasR && hasL && hasT && hasB;
        var oq = ElemFuncGeometry.OriginLocal(q);
        var cornerQ = new Vector2(q.Points[1].X, q.Points[1].Y);
        float unitQ = ElemFuncGeometry.GridUnitLocal(q);
        float negXQ = MathF.Max(ElemFuncGeometry.MinHalfLocal, MathF.Abs(cornerQ.X - oq.X));
        var hxq = SelectionHandles.ShapeHandleCanvasPosition(q, ShapeHandle.AxisRight);
        bool tookQ = SelectionGestureForTest(hxq.X, hxq.Y);
        var tq = Vector2.Transform(new Vector2(oq.X + 120f, oq.Y), q.Transform);
        UpdateSelectionGestureForTest(tq.X, tq.Y);
        var readQ = VertexReadout;
        string textQ = VertexReadoutText;
        var ghostQ = VertexPreviewStroke;
        string wantTextQ = ElemFuncHandles.FormatClipRange(true, -negXQ / unitQ, 120f / unitQ);
        bool previewQ = VertexDragging && ghostQ == q && !ghostQ.ShowAxes
            && ElemNear(VertexPreviewFuncUnit, unitQ, 0.01f);
        EndSelectionGestureForTest();
        SettleFrames(12);
        ElemFuncGeometry.LocalFrame4(q, out _, out float unitQ1, out float minUQ1,
            out float maxUQ1, out _, out _);
        float farXQ = float.MinValue;
        foreach (var b in ElemFuncGeometry.MainPolylines(q))
            foreach (var p in b) farXQ = MathF.Max(farXQ, p.X);
        c.Ok("二次函数·隐藏坐标系仍发四向裁剪手柄；拖右裁剪柄报 x 区间、格距锁定、曲线只留局部",
            four && qhn == 6 && tookQ && previewQ && readQ == VertexReadoutKind.FuncClipRange
            && textQ == wantTextQ && textQ.Contains("∈ [")
            && ElemNear(q.FuncUnitLocal, unitQ, 0.01f) && ElemNear(unitQ1, unitQ, 0.01f)
            && ElemNear(maxUQ1, 120f / unitQ, 0.03f) && ElemNear(minUQ1, -negXQ / unitQ, 0.03f)
            && farXQ <= oq.X + 120f + 0.3f && farXQ > oq.X + 60f && Doc.UndoDepth == 1,
            $"hn={qhn} four={four} took={tookQ} read={readQ} text={textQ} want={wantTextQ} "
            + $"unit={q.FuncUnitLocal:F2}/{unitQ:F2} maxU={maxUQ1:F2} minU={minUQ1:F2} "
            + $"farX={farXQ:F1}/{oq.X + 120f:F1} undo={Doc.UndoDepth}");
        Doc.Undo();
        SettleFrames(10);
        c.Ok("隐藏坐标系裁剪·撤销一步恢复点表 / 格距 / 视野",
            float.IsNaN(q.FuncUnitLocal) && ElemNear(q.Points[1].X, cornerQ.X, 0.01f)
            && ElemNear(q.Points[1].Y, cornerQ.Y, 0.01f) && Doc.UndoDepth == 0,
            $"unit={q.FuncUnitLocal} pt=({q.Points[1].X:F1},{q.Points[1].Y:F1}) undo={Doc.UndoDepth}");
        return c.Done();
    }
}
