// [职责] 统一架构收口·阶段 A E2E：四向独立视野延展、正弦轴范围完整、圆锥曲线/初等函数/正弦四角等比缩放。
// [测试] --elemfunctest

using System;
using System.Numerics;
using InkEngine;

namespace InkTeach;

internal sealed partial class App
{
    private (bool Took, VertexReadoutKind Readout, float Value, float PreviewParam,
             float PreviewPointU, float PreviewGrid, bool Dragging)
        ElemPressDrag(Stroke s, ShapeHandle h, Vector2 targetLocal)
    {
        var p0 = SelectionHandles.ShapeHandleCanvasPosition(s, h);
        bool took = SelectionGestureForTest(p0.X, p0.Y);
        var pc = Vector2.Transform(targetLocal, s.Transform);
        UpdateSelectionGestureForTest(pc.X, pc.Y);
        return (took, VertexReadout, VertexReadoutValue, VertexPreviewFuncParam,
                VertexPreviewFuncPointU, VertexPreviewGridStep, VertexDragging);
    }

    private (int pass, int fail) ElemFuncFourWindowTests()
    {
        var c = new ElemCheck();
        var r = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal);
        r.FuncParam = 2f;
        ElemSelect(r);
        var defH = new ShapeHandle[12];
        int pnDef = SelectionHandles.ShapeHandlesOf(r, defH);
        bool noDefaultP = pnDef > 0 && defH[0] == ShapeHandle.FuncParam
            && Array.IndexOf(defH, ShapeHandle.FocusPoint, 0, pnDef) < 0;
        r.FuncShowAreaRect = true; r.InvalidateMetrics();
        int pnArea = SelectionHandles.ShapeHandlesOf(r, defH);
        bool hasPWithArea = pnArea > 1 && defH[1] == ShapeHandle.FocusPoint;
        r.FuncShowAreaRect = false; r.InvalidateMetrics();
        c.Ok("反比例·默认态不发 FocusPoint，开面积矩形后才发 P",
            noDefaultP && hasPWithArea,
            $"nDef={pnDef} nArea={pnArea} h1={(pnDef > 1 ? defH[1].ToString() : "-")}");
        var o = ElemFuncGeometry.OriginLocal(r);
        var corner0 = new Vector2(r.Points[1].X, r.Points[1].Y);
        float unit = ElemFuncGeometry.GridUnitLocal(r);
        ElemFuncGeometry.LocalFrame4(r, out _, out _, out float minU0, out float maxU0,
            out float minV0, out float maxV0);

        // ---- 拖 AxisLeft：只改负 x，正侧半宽/点表不动；曲线与坐标轴同步；一步撤销 ----
        var hl = SelectionHandles.ShapeHandleCanvasPosition(r, ShapeHandle.AxisLeft);
        bool tookL = SelectionGestureForTest(hl.X, hl.Y);
        var tgtL = Vector2.Transform(new Vector2(o.X - 200f, o.Y), r.Transform);
        UpdateSelectionGestureForTest(tgtL.X, tgtL.Y);
        var readL = VertexReadout;
        float valL = VertexReadoutValue;
        bool prevL = VertexDragging && VertexPreviewFuncNegHalfXDrag
            && !VertexPreviewFuncNegHalfYDrag && ElemNear(VertexPreviewFuncNegHalfX, 200f, 0.5f);
        EndSelectionGestureForTest(); SettleFrames(12);
        ElemFuncGeometry.LocalFrame4(r, out _, out _, out float minUL, out float maxUL,
            out _, out float maxVL);
        float leftMost = float.MaxValue;
        foreach (var b in ElemFuncGeometry.MainPolylines(r))
            foreach (var p in b) leftMost = MathF.Min(leftMost, p.X);
        var axesL = ConicAuxGeometry.AxesBoundsLocal(r);
        string labL = ElemFuncHandles.FormatRangeReadout(true, valL);
        c.Ok("四向·拖 -x：只改 FuncNegHalfX，+x 点表/视野不动，曲线与 x 轴同步拉长，一步撤销",
            tookL && prevL && readL == VertexReadoutKind.FuncRangeX
            && ElemNear(valL, -200f / unit, 0.05f) && labL == $"-x = {valL:F1}"
            && ElemNear(r.FuncNegHalfX, 200f, 0.5f) && float.IsNaN(r.FuncNegHalfY)
            && ElemNear(r.Points[1].X, corner0.X, 0.01f)
            && ElemNear(r.Points[1].Y, corner0.Y, 0.01f)
            && ElemNear(maxUL, maxU0, 0.03f) && ElemNear(minUL, -200f / unit, 0.05f)
            && ElemNear(maxVL, maxV0, 0.03f)
            && ElemNear(leftMost, o.X - 200f, 0.6f)
            && axesL.MinX <= o.X - 199f && Doc.UndoDepth == 1,
            $"took={tookL} prev={prevL} read={readL} v={valL:F2} lab={labL} negX={r.FuncNegHalfX:F1} "
            + $"maxU={maxU0:F2}->{maxUL:F2} minU={minUL:F2} left={leftMost:F1}/{o.X - 200f:F1} "
            + $"axisMin={axesL.MinX:F1} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        ElemFuncGeometry.LocalFrame4(r, out _, out _, out float minUBack, out float maxUBack,
            out _, out _);
        c.Ok("四向·撤销 -x：FuncNegHalfX 回 NaN，窗口与点表恢复对称",
            float.IsNaN(r.FuncNegHalfX) && ElemNear(minUBack, minU0, 0.02f)
            && ElemNear(maxUBack, maxU0, 0.02f) && ElemNear(r.Points[1].X, corner0.X, 0.01f)
            && Doc.UndoDepth == 0,
            $"negX={r.FuncNegHalfX} minU={minUBack:F2} maxU={maxUBack:F2} undo={Doc.UndoDepth}");

        // ---- 拖 AxisBottom：只改负 y，正侧不动；一步撤销 ----
        var hb = SelectionHandles.ShapeHandleCanvasPosition(r, ShapeHandle.AxisBottom);
        bool tookB = SelectionGestureForTest(hb.X, hb.Y);
        var tgtB = Vector2.Transform(new Vector2(o.X, o.Y + 180f), r.Transform);
        UpdateSelectionGestureForTest(tgtB.X, tgtB.Y);
        var readB = VertexReadout;
        float valB = VertexReadoutValue;
        bool prevB = VertexDragging && VertexPreviewFuncNegHalfYDrag
            && ElemNear(VertexPreviewFuncNegHalfY, 180f, 0.5f);
        EndSelectionGestureForTest(); SettleFrames(12);
        ElemFuncGeometry.LocalFrame4(r, out _, out _, out _, out float maxUB,
            out float minVB, out float maxVB);
        string labB = ElemFuncHandles.FormatRangeReadout(false, valB);
        c.Ok("四向·拖 -y：只改 FuncNegHalfY，+y 点表/视野不动，一步撤销",
            tookB && prevB && readB == VertexReadoutKind.FuncRangeY
            && ElemNear(valB, -180f / unit, 0.05f) && labB == $"-y = {valB:F1}"
            && ElemNear(r.FuncNegHalfY, 180f, 0.5f) && float.IsNaN(r.FuncNegHalfX)
            && ElemNear(r.Points[1].Y, corner0.Y, 0.01f)
            && ElemNear(maxUB, maxU0, 0.03f) && ElemNear(maxVB, maxV0, 0.03f)
            && ElemNear(minVB, -180f / unit, 0.05f) && Doc.UndoDepth == 1,
            $"took={tookB} prev={prevB} read={readB} v={valB:F2} lab={labB} negY={r.FuncNegHalfY:F1} "
            + $"maxV={maxV0:F2}->{maxVB:F2} minV={minVB:F2} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);

        // ---- 拖 +x：不动 -x（原本 NaN → 锁定为拖动前 halfX）----
        var hr = SelectionHandles.ShapeHandleCanvasPosition(r, ShapeHandle.AxisRight);
        bool tookR = SelectionGestureForTest(hr.X, hr.Y);
        var tgtR = Vector2.Transform(new Vector2(o.X + 320f, o.Y), r.Transform);
        UpdateSelectionGestureForTest(tgtR.X, tgtR.Y);
        EndSelectionGestureForTest(); SettleFrames(12);
        ElemFuncGeometry.LocalFrame4(r, out _, out _, out float minUR, out float maxUR,
            out _, out _);
        float lockedNeg = corner0.X - o.X;
        c.Ok("四向·拖 +x：-x 锁定原 halfX 不动、+x 独立拉长，一步撤销",
            tookR && ElemNear(r.FuncNegHalfX, lockedNeg, 0.01f)
            && ElemNear(r.Points[1].X, o.X + 320f, 0.2f)
            && ElemNear(minUR, minU0, 0.03f) && ElemNear(maxUR, 320f / unit, 0.05f)
            && Doc.UndoDepth == 1,
            $"negX={r.FuncNegHalfX:F1}/{lockedNeg:F1} ptX={r.Points[1].X:F1} "
            + $"minU={minUR:F2}/{minU0:F2} maxU={maxUR:F2} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("四向·撤销 +x：负侧锁定值回 NaN、点表恢复",
            float.IsNaN(r.FuncNegHalfX) && ElemNear(r.Points[1].X, corner0.X, 0.01f)
            && Doc.UndoDepth == 0,
            $"negX={r.FuncNegHalfX} ptX={r.Points[1].X:F1} undo={Doc.UndoDepth}");

        // ---- 显式负侧 + 拖 +x / +y：负侧保持原值不变 ----
        var r2 = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal);
        r2.FuncParam = 2f;
        r2.SetFuncNegHalf(240f, 150f);
        r2.SetShowAxes(true);
        ElemSelect(r2);
        var o2 = ElemFuncGeometry.OriginLocal(r2);
        var hr2 = SelectionHandles.ShapeHandleCanvasPosition(r2, ShapeHandle.AxisRight);
        bool tookR2 = SelectionGestureForTest(hr2.X, hr2.Y);
        var tgtR2 = Vector2.Transform(new Vector2(o2.X + 320f, o2.Y), r2.Transform);
        UpdateSelectionGestureForTest(tgtR2.X, tgtR2.Y);
        EndSelectionGestureForTest(); SettleFrames(12);
        var ht2 = SelectionHandles.ShapeHandleCanvasPosition(r2, ShapeHandle.AxisTop);
        bool tookT2 = SelectionGestureForTest(ht2.X, ht2.Y);
        var tgtT2 = Vector2.Transform(new Vector2(o2.X, o2.Y - 240f), r2.Transform);
        UpdateSelectionGestureForTest(tgtT2.X, tgtT2.Y);
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("四向·拖 +x / +y 均不改变已锁定的 -x / -y 半宽半高，各一步撤销",
            tookR2 && tookT2 && ElemNear(r2.FuncNegHalfX, 240f, 0.01f)
            && ElemNear(r2.FuncNegHalfY, 150f, 0.01f)
            && ElemNear(r2.Points[1].X, o2.X + 320f, 0.2f)
            && ElemNear(r2.Points[1].Y, o2.Y - 240f, 0.2f)
            && Doc.UndoDepth == 2,
            $"neg=({r2.FuncNegHalfX:F1},{r2.FuncNegHalfY:F1}) pt=({r2.Points[1].X:F1},{r2.Points[1].Y:F1}) undo={Doc.UndoDepth}");
        Doc.Undo(); Doc.Undo(); SettleFrames(10);
        c.Ok("四向·两步撤销 +x/+y 回到原对象状态",
            ElemNear(r2.FuncNegHalfX, 240f, 0.01f) && ElemNear(r2.FuncNegHalfY, 150f, 0.01f)
            && Doc.UndoDepth == 0,
            $"neg=({r2.FuncNegHalfX:F1},{r2.FuncNegHalfY:F1}) undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncSineAxesBoundsTests()
    {
        var c = new ElemCheck();
        var sine = ElemBatch2Wave(Tool.Sine, StrokeKind.Sine, 480f, 100f);
        sine.SetShowAxes(true);
        sine.Grid = true;
        sine.InvalidateMetrics();
        var axis = ConicAuxGeometry.AxesBoundsLocal(sine);
        var pb = sine.PaddedBounds;
        var box = ElemFuncGeometry.BoxLocal(sine);
        float unit = ElemFuncGeometry.GridUnitLocal(sine);
        float head = Math.Clamp(unit * 0.18f, 6f, 18f);
        float gridMaxX = float.MinValue, gridMaxY = float.MinValue;
        foreach (var line in ConicAuxGeometry.AxesGridPolylines(sine))
            foreach (var p in line)
            {
                gridMaxX = MathF.Max(gridMaxX, p.X);
                gridMaxY = MathF.Max(gridMaxY, p.Y);
            }
        c.Ok("正弦·四向窗口 + 紧致坐标轴：箭头/网格都进 PaddedBounds",
            ElemNear(axis.MaxX, box.MaxX + head + 6f, 0.3f)
            && pb.MaxX >= axis.MaxX && pb.MaxY >= gridMaxY && pb.MaxX >= gridMaxX
            && ConicAuxGeometry.AuxLocalBounds(sine).MaxX >= axis.MaxX - 0.01f,
            $"pb=({pb.MinX:F1},{pb.MinY:F1})-({pb.MaxX:F1},{pb.MaxY:F1}) axisMaxX={axis.MaxX:F1} grid=({gridMaxX:F1},{gridMaxY:F1})");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncSineHandlesDragTests()
    {
        var c = new ElemCheck();
        var sine = ElemBatch2Wave(Tool.Sine, StrokeKind.Sine, 480f, 200f);
        sine.SetShowAxes(true);
        sine.InvalidateMetrics();
        ElemSelect(sine);
        var hs = new ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(sine, hs);
        var crest = SelectionHandles.ShapeHandleLocal(sine, ShapeHandle.FuncParam);
        var o = ElemFuncGeometry.OriginLocal(sine);
        c.Ok("正弦·数学手柄：唯一核心 FuncParam 在第一波峰 (π/2, A)，加四轴端",
            hn == 5 && hs[0] == ShapeHandle.FuncParam && hs[1] == ShapeHandle.AxisRight
            && hs[2] == ShapeHandle.AxisLeft && hs[3] == ShapeHandle.AxisTop
            && hs[4] == ShapeHandle.AxisBottom
            && ElemNear(crest.X, o.X + MathF.PI * 0.5f * ElemFuncGeometry.GridUnitLocal(sine), 0.3f)
            && ElemNear(crest.Y, o.Y - ElemFuncGeometry.GridUnitLocal(sine), 0.3f),
            $"hn={hn} h=({crest.X:F1},{crest.Y:F1}) o=({o.X:F1},{o.Y:F1})");
        var d = ElemBatch2PressDrag(sine, ShapeHandle.FuncParam,
            ElemLocalOfMath(sine, MathF.PI * 0.25f, 2f));
        bool read = d.Dragging && d.Readout == VertexReadoutKind.FuncWavePeak
            && ElemNear(d.Value, 2f, 0.05f) && ElemNear(d.Secondary, 2f, 0.05f);
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("正弦·拖波峰改 A/ω：读数 A=2/ω=2、落盘、解析式 y = 2sin(2x)、一步撤销",
            d.Took && read && ElemNear(sine.FuncParam, 2f, 0.05f)
            && ElemNear(sine.FuncParamB, 2f, 0.05f)
            && ElemFuncGeometry.FormatFormula(sine) == "y = 2sin(2x)" && Doc.UndoDepth == 1,
            $"took={d.Took} read={d.Readout} A={sine.FuncParam:F2} w={sine.FuncParamB:F2} f={ElemFuncGeometry.FormatFormula(sine)} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("正弦·撤销波峰拖动：A/ω 回默认、解析式回 y = sin x、撤销清空",
            float.IsNaN(sine.FuncParam) && float.IsNaN(sine.FuncParamB)
            && ElemFuncGeometry.FormatFormula(sine) == "y = sin x" && Doc.UndoDepth == 0,
            $"A={sine.FuncParam} w={sine.FuncParamB} undo={Doc.UndoDepth}");
        return c.Done();
    }

    private (int pass, int fail) ElemFuncCurveCornerScaleTests()
    {
        var c = new ElemCheck();
        var sine = ElemBatch2Wave(Tool.Sine, StrokeKind.Sine, 480f, 100f);
        sine.SetShowAxes(true);
        sine.InvalidateMetrics();
        var cases = new (string Tag, Stroke S)[]
        {
            ("圆锥曲线", ElemPilot(Tool.ConicEllipse, StrokeKind.ConicEllipse, 220f, 140f)),
            ("初等函数", ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal, 160f, 120f)),
            ("正弦", sine),
        };
        foreach (var (tag, s) in cases)
        {
            if (s.Kind == StrokeKind.Reciprocal) s.FuncParam = 2f;
            ElemSelect(s);
            var frame = SelectionHandles.FrameOf(Doc.Selected);
            float dpi = DpiScale;
            var br = SelectionHandles.CanvasPosition(SelHandle.BottomRight, frame, dpi);
            var tl = SelectionHandles.CanvasPosition(SelHandle.TopLeft, frame, dpi);
            var hit = SelectionHandles.HitTest(br.X, br.Y, Doc.Selected, frame, dpi);
            bool took = SelectionGestureForTest(br.X, br.Y);
            var target = tl + (br - tl) * 1.5f;
            UpdateSelectionGestureForTest(target.X, target.Y);
            var dm = DragPreviewMatrix;
            bool previewUniform = dm.M11 > 1.1f && ElemNear(dm.M11, dm.M22, 0.02f)
                && ElemNear(dm.M12, 0f, 0.02f) && ElemNear(dm.M21, 0f, 0.02f);
            // 2026-12-25：四角等比缩放预览中，数学特殊手柄必须乘 DragPreviewMatrix 实时跟随曲线，
            // 不能留在旧位置、松手才跳过去（绘制与脏区都用 OverlayWindow.ShapeHandleDrawPosition）。
            var shs = new ShapeHandle[12];
            int shn = SelectionHandles.ShapeHandlesOf(s, shs);
            var hOld = SelectionHandles.ShapeHandleCanvasPosition(s, shs[0]);
            var hDraw = OverlayWindow.ShapeHandleDrawPosition(s, shs[0], dm);
            var hWant = Vector2.Transform(hOld, dm);
            bool previewFollow = shn > 0 && Vector2.Distance(hDraw, hWant) < 0.05f
                && Vector2.Distance(hDraw, hOld) > 1f
                && Vector2.Distance(OverlayWindow.ShapeHandleDrawPosition(s, shs[0], null), hOld) < 1e-4f;
            c.Ok($"{tag}·四角缩放预览：数学手柄乘 DragPreviewMatrix 实时跟随曲线",
                previewFollow,
                $"n={shn} old=({hOld.X:F1},{hOld.Y:F1}) draw=({hDraw.X:F1},{hDraw.Y:F1}) want=({hWant.X:F1},{hWant.Y:F1})");
            EndSelectionGestureForTest(); SettleFrames(12);
            var t = s.Transform;
            c.Ok($"{tag}·选中态命中四角缩放柄（BottomRight）并等比缩放 1.5×、一步撤销",
                hit == SelHandle.BottomRight && took && previewUniform
                && ElemNear(t.M11, 1.5f, 0.03f) && ElemNear(t.M22, 1.5f, 0.03f)
                && ElemNear(t.M12, 0f, 0.02f) && ElemNear(t.M21, 0f, 0.02f)
                && Doc.UndoDepth == 1,
                $"hit={hit} took={took} dm=({dm.M11:F2},{dm.M22:F2}) t=({t.M11:F2},{t.M12:F2},{t.M21:F2},{t.M22:F2}) undo={Doc.UndoDepth}");
            Doc.Undo(); SettleFrames(10);
            c.Ok($"{tag}·撤销四角缩放：变换恢复单位阵、撤销清空",
                ElemNear(s.Transform.M11, 1f, 0.001f) && ElemNear(s.Transform.M22, 1f, 0.001f)
                && ElemNear(s.Transform.M12, 0f, 0.001f) && ElemNear(s.Transform.M21, 0f, 0.001f)
                && Doc.UndoDepth == 0,
                $"M=({s.Transform.M11:F3},{s.Transform.M12:F3},{s.Transform.M21:F3},{s.Transform.M22:F3}) undo={Doc.UndoDepth}");
        }
        return c.Done();
    }

    /// <summary>
    /// 2026-12-25 实机两项：
    ///   ① 局部坐标系四端露头收紧：初等函数负半轴紧贴框边、正半轴只留箭头+6，PaddedBounds 包住箭头；
    ///   ② 非对称框（FuncNegHalfX != halfX）下旋转手柄连线挂到选区框顶边中点，严格竖直不微斜。
    /// </summary>
    private (int pass, int fail) ElemFuncAxesTightAndRotationAnchorTests()
    {
        var c = new ElemCheck();
        var r = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal, 220f, 170f);
        r.FuncParam = 2f;
        r.SetFuncNegHalf(330f, 240f);
        r.SetShowAxes(true);
        r.InvalidateMetrics();
        ElemSelect(r);
        var box = ElemFuncGeometry.BoxLocal(r);
        var ax = ConicAuxGeometry.AxesBoundsLocal(r);
        float unit = ElemFuncGeometry.GridUnitLocal(r);
        float head = Math.Clamp(unit * 0.18f, 6f, 18f);
        float negPad = MathF.Min(6f, 0.04f * unit);
        float posPad = head + 6f;
        var pb = r.PaddedBounds;
        var axesLines = ConicAuxGeometry.AxesPolylines(r);
        bool arrowCovered = true;
        foreach (var line in axesLines)
            foreach (var q in line)
                arrowCovered &= pb.MinX <= q.X + 0.01f && pb.MaxX >= q.X - 0.01f
                                && pb.MinY <= q.Y + 0.01f && pb.MaxY >= q.Y - 0.01f;
        c.Ok("轴露头收紧·反比例非对称框：负半轴紧贴框边、正半轴只留箭头+6、PaddedBounds 包住箭头",
            ElemNear(ax.MinX, box.MinX - negPad, 0.2f) && ElemNear(ax.MaxY, box.MaxY + negPad, 0.2f)
            && ElemNear(ax.MaxX, box.MaxX + posPad, 0.2f) && ElemNear(ax.MinY, box.MinY - posPad, 0.2f)
            && arrowCovered,
            $"ax=({ax.MinX:F1},{ax.MinY:F1})-({ax.MaxX:F1},{ax.MaxY:F1}) box=({box.MinX:F1},{box.MinY:F1})-({box.MaxX:F1},{box.MaxY:F1}) neg={negPad:F1} pos={posPad:F1} covered={arrowCovered}");

        var sine = ElemBatch2Wave(Tool.Sine, StrokeKind.Sine, 480f, 100f);
        sine.SetShowAxes(true);
        sine.InvalidateMetrics();
        var sbox = ElemFuncGeometry.BoxLocal(sine);
        var sax = ConicAuxGeometry.AxesBoundsLocal(sine);
        float su = ElemFuncGeometry.GridUnitLocal(sine);
        float shead = Math.Clamp(su * 0.18f, 6f, 18f);
        float sneg = MathF.Min(6f, 0.04f * su);
        float sNegAllow = MathF.Max(sneg, shead * 0.45f);
        var spb = sine.PaddedBounds;
        bool sArrowCovered = true;
        foreach (var line in ConicAuxGeometry.AxesPolylines(sine))
            foreach (var q in line)
                sArrowCovered &= spb.MinX <= q.X + 0.01f && spb.MaxX >= q.X - 0.01f
                                 && spb.MinY <= q.Y + 0.01f && spb.MaxY >= q.Y - 0.01f;
        c.Ok("轴露头收紧·正弦四向窗口：负半轴紧贴框、正半轴只留箭头+6、PaddedBounds 包住箭头",
            sbox.MinX - sax.MinX > -0.01f && sbox.MinX - sax.MinX <= sNegAllow + 0.25f
            && sax.MaxY - sbox.MaxY > -0.01f && sax.MaxY - sbox.MaxY <= sNegAllow + 0.25f
            && ElemNear(sax.MaxX, sbox.MaxX + shead + 6f, 0.25f)
            && ElemNear(sax.MinY, sbox.MinY - shead - 6f, 0.25f) && sArrowCovered,
            $"ax=({sax.MinX:F1},{sax.MinY:F1})-({sax.MaxX:F1},{sax.MaxY:F1}) box=({sbox.MinX:F1},{sbox.MinY:F1})-({sbox.MaxX:F1},{sbox.MaxY:F1}) covered={sArrowCovered}");

        // 非对称框旋转手柄连线：直接挂选区框顶边中点，与旋转柄 X 严格一致。
        var frame = SelectionHandles.FrameOf(Doc.Selected);
        float dpi = FurnitureDpi;
        var top = SelectionHandles.CanvasPosition(SelHandle.Top, frame, dpi);
        var rot = SelectionHandles.CanvasPosition(SelHandle.Rotate, frame, dpi);
        var anchor = OverlayWindow.RotationGripLineAnchor(r, true, frame, dpi);
        var oldOrigin = Vector2.Transform(ElemFuncGeometry.OriginLocal(r), r.Transform);
        c.Ok("非对称框旋转手柄连线：初等函数挂选区框顶边中点，严格竖直不微斜",
            Vector2.Distance(anchor, top) < 0.01f && MathF.Abs(anchor.X - rot.X) < 0.01f
            && MathF.Abs(oldOrigin.X - top.X) > 1f,
            $"anchor=({anchor.X:F1},{anchor.Y:F1}) top=({top.X:F1},{top.Y:F1}) rotX={rot.X:F1} originX={oldOrigin.X:F1}");
        return c.Done();
    }
}

