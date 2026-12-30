// [职责] 初等函数第一批（反比例/指数/对数/幂函数）阶段 3：专项 E2E 回归（--elemfunctest）与离屏出图（--elemfuncshow）。
// [测试] --elemfunctest / --elemfuncshow
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;
namespace InkTeach;
internal sealed partial class App
{
    // ===================== 公共小工具 =====================
    private static bool ElemNear(float a, float b, float tol = 0.02f) => MathF.Abs(a - b) <= tol;
    private sealed class ElemCheck
    {
        public int Pass, Fail;
        public void Ok(string name, bool ok, string detail = "")
        {
            if (ok) Pass++; else Fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-46} {detail}");
        }
        public (int pass, int fail) Done() => (Pass, Fail);
    }
    private static bool ElemRectNear(in RectF a, in RectF b, float tol = 0.01f)
        => ElemNear(a.MinX, b.MinX, tol) && ElemNear(a.MinY, b.MinY, tol)
           && ElemNear(a.MaxX, b.MaxX, tol) && ElemNear(a.MaxY, b.MaxY, tol);
    private Stroke ElemPilot(Tool tool, StrokeKind kind, float hx = 160f, float hy = 120f,
                             float ox = 0f, float oy = 0f)
    {
        float cx = _virtualX + 760f + ox, cy = _virtualY + 520f + oy;
        var s = new Stroke
        {
            Tool = tool, Kind = kind, Color = new Color4(0.12f, 0.15f, 0.22f, 1f),
            Width = 4f, ShowAxes = true,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.AddPoint(cx + hx, cy + hy, 1f, 0);
        return s;
    }
    private static Vector2 ElemLocalOfMath(Stroke s, float u, float v)
    {
        var o = ElemFuncGeometry.OriginLocal(s);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return new Vector2(o.X + u * unit, o.Y - v * unit);
    }
    private static (float u, float v) ElemMathOfPoint(Stroke s, Vector2 local)
    {
        var o = ElemFuncGeometry.OriginLocal(s);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return ((local.X - o.X) / unit, -(local.Y - o.Y) / unit);
    }
    private void ElemSelect(Stroke s)
    {
        CloseSelectionMenu();
        ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
        ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
        ConicPanel.FuncTransformOpen = false; ConicPanel.FuncTransformStroke = null;
        ConicPanel.HoverDropdownRow = -1; ConicPanel.HoverMoreRow = -1; ConicPanel.HoverFuncTransform = -1;
        Doc.Clear(); Doc.ClearHistory();
        Tool = Tool.Marquee;
        Doc.AddStroke(s); Doc.ClearHistory();
        Doc.SelectOnly(new[] { s });
        Doc.InvalidateAll();
        SettleFrames(50);
    }
    private bool ElemClickItem(ContextItemId id)
    {
        var L = UnifiedPanelLayoutNow();
        if (L == null) return false;
        int i = UnifiedShapePanel.FindItem(L, id);
        if (i < 0) return false;
        var r = L.Rects[i];
        bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
        EndSelectionGestureForTest();
        return took;
    }
    private bool ElemClickMoreRow(ContextItemId id)
    {
        var L = UnifiedPanelLayoutNow();
        if (L == null) return false;
        for (int i = 0; i < L.MoreCount; i++)
        {
            if (L.MoreIds[i] != id) continue;
            var r = L.MoreRows[i];
            bool took = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
            EndSelectionGestureForTest();
            return took;
        }
        return false;
    }
    // ===================== 专项自检总入口 =====================
    private void ShapeElemFuncTest()
    {
        PassMode = PassThroughMode.LayeredTransparent;
        PassThrough = false;
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        Tool = Tool.Marquee;
        Doc.Clear(); Doc.ClearHistory();
        int pass = 0, fail = 0;
        void Run((int pass, int fail) r) { pass += r.pass; fail += r.fail; }
        Run(ElemFuncNewDefaultsAndPanelTests());
        Run(ElemFuncAxesStableTests());
        Run(ElemFuncReciprocalDragTests());
        Run(ElemFuncExpLogDragTests());
        Run(ElemFuncPowerDragTests());
        Run(ElemFuncGridTests());
        Run(ElemFuncReciprocalDemoDragTests());
        Run(ElemFuncReciprocalDemoPinTests());
        Run(ElemFuncExpLogDemoTests());
        Run(ElemFuncMutexTests());
        Run(ElemFuncOriginSnapTests());
        Run(ElemFuncRangeDragTests());
        Run(ElemFuncBatch2LinearTests()); Run(ElemFuncBatch2QuadraticDragTests()); Run(ElemFuncBatch2QuadraticDemoTests()); Run(ElemFuncBatch2CheckDragTests());
        Run(ElemFuncBatch2CheckDemoTests()); Run(ElemFuncBatch2IntervalTests()); Run(ElemFuncBatch2IntervalClampTests()); Run(ElemFuncBatch2TrigPanelTests()); Run(ElemFuncBatch2TangentPanelTests());
        Run(ElemFuncBatch2TrigPeriodsExtendTests());
        Run(ElemFuncFourWindowTests());
        Run(ElemFuncSineAxesBoundsTests());
        Run(ElemFuncSineHandlesDragTests());
        Run(ElemFuncCurveCornerScaleTests());
        Run(ElemFuncAxesTightAndRotationAnchorTests());
        Run(ElemFuncHyperbolaSolidFociTests());
        Run(ElemFuncStageBPlotDemoTests());
        Run(ElemFuncStageBPowerFiveLinesTests());
        Run(ElemFuncStageDWaveTests());
        Run(ElemFuncStageDWavePanelDemoTests());
        Run(ElemFuncStageDTrigSineCosTests()); Run(ElemFuncStageDTrigTangentTests()); Run(ElemFuncStageDTrigOverflowRowsTests());
        Console.WriteLine($"  初等函数专项（第一批+第二批）：通过 {pass} 项，失败 {fail} 项");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }
    // ===================== 默认态 / 面板条目 =====================
    private (int pass, int fail) ElemFuncNewDefaultsAndPanelTests()
    {
        var c = new ElemCheck();
        var specs = new (Tool Tool, StrokeKind Kind, PilotKind Pk, int Items, int More, int Dd, float MathW)[]
        {
            (Tool.Reciprocal, StrokeKind.Reciprocal, PilotKind.Reciprocal, 10, 6, 0, 160f),
            (Tool.Exponential, StrokeKind.Exponential, PilotKind.Exponential, 11, 7, 5, 204f),
            (Tool.Logarithmic, StrokeKind.Logarithmic, PilotKind.Logarithmic, 11, 7, 5, 204f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, PilotKind.PowerFunc, 11, 6, 8, 204f),
        };
        foreach (var sp in specs)
        {
            CloseSelectionMenu();
            ConicPanel.DropdownOpen = false; ConicPanel.MoreOpen = false;
            Doc.Clear(); Doc.ClearHistory(); Tool = Tool.Marquee;
            float x = _virtualX + 660f, y = _virtualY + 460f;
            SetToolFromUi(sp.Tool);
            ShapeDragForTest(x, y, x + 180f, y + 140f);
            Tool = Tool.Marquee;
            var s = Doc.Strokes.Count == 1 ? Doc.Strokes[0] : null;
            c.Ok($"{sp.Kind}·新建默认态", s != null && s.Tool == sp.Tool && s.Kind == sp.Kind
                  && s.ShowAxes && !s.ShowAsymptotes && !s.Grid && float.IsNaN(s.FuncParam)
                  && ElemNear(ElemFuncGeometry.EffectiveParam(s), 2f, 0.001f),
                  s == null ? "no stroke" : $"axes={s.ShowAxes} asym={s.ShowAsymptotes} grid={s.Grid} param={s.FuncParam}");
            if (s == null) continue;
            Doc.SelectOnly(new[] { s }); Doc.ClearHistory(); Doc.InvalidateAll(); SettleFrames(60);
            float dpi = FurnitureDpi;
            var L = UnifiedPanelLayoutNow();
            bool active = UnifiedPanelActive;
            float cardW = L != null ? L.Card.MaxX - L.Card.MinX : -1f;
            float cardH = L != null ? L.Card.MaxY - L.Card.MinY : -1f;
            bool layoutOk = L != null && active && L.Kind == sp.Pk && !L.TwoRows && L.ItemCount == sp.Items
                && ElemNear(cardW, (225f + sp.MathW) * dpi, 0.6f) && ElemNear(cardH, 40f * dpi, 0.6f)
                && L.ExtraRect.IsEmpty && L.DropdownPopup.IsEmpty && L.MorePopup.IsEmpty;
            int iAxes = L != null ? UnifiedShapePanel.FindItem(L, ContextItemId.Axes) : -1;
            int iDemo = L != null ? UnifiedShapePanel.FindItem(L, ContextItemId.Demo) : -1;
            int iMore = L != null ? UnifiedShapePanel.FindItem(L, ContextItemId.MoreMath) : -1;
            int iBase = L != null ? UnifiedShapePanel.FindItem(L, ContextItemId.FuncBasePreset) : -1;
            int iPow = L != null ? UnifiedShapePanel.FindItem(L, ContextItemId.FuncPowerPreset) : -1;
            int iColor = L != null ? UnifiedShapePanel.FindItem(L, ContextItemId.GenericColor) : -1;
            int iMoreG = L != null ? UnifiedShapePanel.FindItem(L, ContextItemId.GenericMore) : -1;
            bool wantDemo = true;
            int presetIndex = iBase >= 0 ? iBase : iPow;
            bool iconsOk = iAxes == 1 && iColor == sp.Items - 4 && iMore == iColor - 2
                && UnifiedShapePanel.FindItem(L, ContextItemId.Separator) == iColor - 1
                && UnifiedShapePanel.FindItem(L, ContextItemId.GenericCopy) == iColor + 1
                && UnifiedShapePanel.FindItem(L, ContextItemId.GenericDelete) == iColor + 2 && iMoreG == iColor + 3
                && iDemo == (wantDemo ? (presetIndex >= 0 ? presetIndex + 1 : 2) : -1)
                && iBase == (sp.Pk is PilotKind.Exponential or PilotKind.Logarithmic ? 2 : -1)
                && iPow == (sp.Pk == PilotKind.PowerFunc ? 2 : -1);
            bool iconSizeOk = false;
            if (L != null && iAxes >= 0 && iMore >= 0)
            {
                float wA = L.Rects[iAxes].MaxX - L.Rects[iAxes].MinX;
                float wM = L.Rects[iMore].MaxX - L.Rects[iMore].MinX;
                iconSizeOk = ElemNear(wA, 40f * dpi, 0.3f) && ElemNear(wM, 40f * dpi, 0.3f);
                int iDd = iBase >= 0 ? iBase : iPow;
                if (iDd >= 0) iconSizeOk &= ElemNear(L.Rects[iDd].MaxX - L.Rects[iDd].MinX, 44f * dpi, 0.3f);
            }
            c.Ok($"{sp.Kind}·面板布局/条目/图标宽度", layoutOk && iconsOk && iconSizeOk,
                  L == null ? "layout null" : $"active={active} items={L.ItemCount} twoRows={L.TwoRows} card={cardW:F1}x{cardH:F1} base={iAxes} demo={iDemo} more={iMore} base={iBase} pow={iPow} color={iColor}");
            string ddText = sp.Pk == PilotKind.Reciprocal ? "无"
                : UnifiedShapePanel.DropdownText(s, sp.Pk == PilotKind.PowerFunc
                    ? ContextItemId.FuncPowerPreset : ContextItemId.FuncBasePreset);
            bool ddLabelOk = sp.Pk switch
            {
                PilotKind.Exponential or PilotKind.Logarithmic => ddText == "底数 2",
                PilotKind.PowerFunc => ddText == "α = 2",
                _ => ddText == "无",
            };
            c.Ok($"{sp.Kind}·下拉/图标默认文案", ddLabelOk, ddText);
            bool moreTook = ElemClickItem(ContextItemId.MoreMath); SettleFrames(10);
            var Lm = UnifiedPanelLayoutNow();
            ContextItemId[] over = sp.Pk switch
            {
                PilotKind.Reciprocal => new[] { ContextItemId.FuncAreaRect, ContextItemId.Asymptote, ContextItemId.FuncFormula, ContextItemId.AxesGrid, ContextItemId.FuncInterval, ContextItemId.FuncTangent },
                PilotKind.PowerFunc => new[] { ContextItemId.FuncFourCompare, ContextItemId.Asymptote, ContextItemId.FuncFormula, ContextItemId.AxesGrid, ContextItemId.FuncInterval, ContextItemId.FuncTangent },
                _ => new[] { ContextItemId.FuncInverse, ContextItemId.FuncFourCompare, ContextItemId.Asymptote, ContextItemId.FuncFormula, ContextItemId.AxesGrid, ContextItemId.FuncInterval, ContextItemId.FuncTangent },
            };
            bool overOk = moreTook && ConicPanel.MoreOpen && Lm != null && Lm.MoreCount == sp.More && !Lm.MorePopup.IsEmpty;
            for (int i = 0; overOk && i < over.Length; i++) overOk &= Lm.MoreIds[i] == over[i];
            c.Ok($"{sp.Kind}·更多溢出弹层行数/顺序", overOk,
                  Lm == null ? "layout null" : $"took={moreTook} open={ConicPanel.MoreOpen} rows={Lm.MoreCount} popup={!Lm.MorePopup.IsEmpty}");
            ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
            if (sp.Dd > 0)
            {
                ContextItemId ddId = sp.Pk == PilotKind.PowerFunc ? ContextItemId.FuncPowerPreset : ContextItemId.FuncBasePreset;
                bool ddTook = ElemClickItem(ddId); SettleFrames(10);
                var Ld = UnifiedPanelLayoutNow();
                bool ddOk = ddTook && ConicPanel.DropdownOpen && Ld != null && Ld.DropdownCount == sp.Dd
                    && !Ld.DropdownPopup.IsEmpty && Ld.DropdownRows[sp.Dd - 1].MaxY <= Ld.DropdownPopup.MaxY + 0.01f;
                c.Ok($"{sp.Kind}·下拉弹层 {sp.Dd} 行", ddOk,
                      Ld == null ? "layout null" : $"took={ddTook} open={ConicPanel.DropdownOpen} rows={Ld.DropdownCount}");
                ElemClickItem(ddId); SettleFrames(8);
                c.Ok($"{sp.Kind}·再点下拉图标收起", !ConicPanel.DropdownOpen, $"open={ConicPanel.DropdownOpen}");
            }
        }
        return c.Done();
    }
    private (int pass, int fail) ElemFuncAxesStableTests()
    {
        var c = new ElemCheck();
        var kinds = new (Tool Tool, StrokeKind Kind, PilotKind Pk)[]
        {
            (Tool.Reciprocal, StrokeKind.Reciprocal, PilotKind.Reciprocal),
            (Tool.Exponential, StrokeKind.Exponential, PilotKind.Exponential),
            (Tool.Logarithmic, StrokeKind.Logarithmic, PilotKind.Logarithmic),
            (Tool.PowerFunc, StrokeKind.PowerFunc, PilotKind.PowerFunc),
        };
        foreach (var k in kinds)
        {
            var s = ElemPilot(k.Tool, k.Kind); ElemSelect(s);
            var c0 = UnifiedPanelLayoutNow().Card;
            bool off = ElemClickItem(ContextItemId.Axes); SettleFrames(15);
            var L1 = UnifiedPanelLayoutNow(); var c1 = L1 != null ? L1.Card : default;
            bool offState = off && !s.ShowAxes && !UnifiedShapePanel.IsToggleOn(s, ContextItemId.Axes);
            bool on = ElemClickItem(ContextItemId.Axes); SettleFrames(15);
            var L2 = UnifiedPanelLayoutNow(); var c2 = L2 != null ? L2.Card : default;
            bool onState = on && s.ShowAxes && UnifiedShapePanel.IsToggleOn(s, ContextItemId.Axes);
            c.Ok($"{k.Pk}·开关坐标系：面板卡片矩形完全一致（不跳）",
                offState && onState && ElemRectNear(c0, c1) && ElemRectNear(c1, c2) && Doc.UndoDepth == 2,
                $"off={offState} on={onState} c0=({c0.MinX:F2},{c0.MinY:F2}) c1=({c1.MinX:F2},{c1.MinY:F2}) c2=({c2.MinX:F2},{c2.MinY:F2})");
        }
        return c.Done();
    }
    // ===================== 手柄拖动 / 一步撤销 / 下拉 =====================
    private (int pass, int fail) ElemFuncReciprocalDragTests()
    {
        var c = new ElemCheck();
        var r = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal); ElemSelect(r);
        r.FuncShowAreaRect = true; r.InvalidateMetrics();
        var d = ElemPressDrag(r, ShapeHandle.FuncParam, ElemLocalOfMath(r, -1.5f, 2f));
        bool ghost = d.Dragging && VertexPreviewStroke == r && VertexPreviewPoints != null
            && ElemNear(d.PreviewParam, -3f, 0.05f)
            && ElemFuncGeometry.FormatFormula(StrokeKind.Reciprocal, d.PreviewParam) == "y = -3/x";
        string read = ElemFuncHandles.FormatParamReadout(StrokeKind.Reciprocal, d.Value);
        c.Ok("反比例·拖 k 跨象限 2→-3：读数 k = ...、幽灵同步",
            d.Took && d.Readout == VertexReadoutKind.FuncK && ElemNear(d.Value, -3f, 0.05f)
            && read.StartsWith("k = -3") && ghost,
            $"took={d.Took} read={d.Readout} value={d.Value:F2} text={read} ghost={ghost}");
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("反比例·拖 k 松手落盘、一步撤销",
            ElemNear(r.FuncParam, -3f, 0.05f) && ElemNear(ElemFuncGeometry.EffectiveParam(r), -3f, 0.05f)
            && Doc.UndoDepth == 1 && Doc.Selected.Count == 1,
            $"param={r.FuncParam:F2} k={ElemFuncGeometry.EffectiveParam(r):F2} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("反比例·撤销 k：回 NaN/2、撤销栈清空",
            float.IsNaN(r.FuncParam) && ElemNear(ElemFuncGeometry.EffectiveParam(r), 2f, 0.01f) && Doc.UndoDepth == 0,
            $"param={r.FuncParam} k={ElemFuncGeometry.EffectiveParam(r):F2} undo={Doc.UndoDepth}");
        float k0 = ElemFuncGeometry.EffectiveParam(r);
        var dp = ElemPressDrag(r, ShapeHandle.FocusPoint, ElemLocalOfMath(r, -1.8f, -1.1f));
        bool pGhost = dp.Dragging && VertexPreviewStroke == r && ElemNear(dp.PreviewPointU, -1.8f, 0.03f);
        c.Ok("反比例·拖常驻 P：只改 FuncPointU、无读数、幽灵同步",
            dp.Took && dp.Readout == VertexReadoutKind.None && pGhost
            && float.IsNaN(dp.PreviewParam) && ElemNear(ElemFuncGeometry.EffectiveParam(r), k0, 1e-4f),
            $"took={dp.Took} read={dp.Readout} u={dp.PreviewPointU:F2} k={ElemFuncGeometry.EffectiveParam(r):F2}");
        EndSelectionGestureForTest(); SettleFrames(12);
        var pm = ElemMathOfPoint(r, ElemFuncGeometry.PointLocal(r));
        c.Ok("反比例·松手 P：FuncPointU 落盘、k 不变、一步撤销",
            ElemNear(r.FuncPointU, -1.8f, 0.03f) && float.IsNaN(r.FuncParam)
            && ElemNear(ElemFuncGeometry.EffectiveParam(r), k0, 0.001f) && pm.u < 0f
            && ElemNear(pm.u * pm.v, k0, 0.05f) && Doc.UndoDepth == 1,
            $"u={r.FuncPointU:F2} k={ElemFuncGeometry.EffectiveParam(r):F2} pm=({pm.u:F2},{pm.v:F2}) undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("反比例·撤销 P：FuncPointU 回 NaN、k 与撤销栈原样",
            float.IsNaN(r.FuncPointU) && float.IsNaN(r.FuncParam) && Doc.UndoDepth == 0,
            $"u={r.FuncPointU} k={r.FuncParam} undo={Doc.UndoDepth}");
        return c.Done();
    }
    private (int pass, int fail) ElemFuncExpLogDragTests()
    {
        var c = new ElemCheck();
        foreach (var (tag, tool, kind, target, formula) in new[]
        {
            ("指数", Tool.Exponential, StrokeKind.Exponential, new Vector2(1f, 0.5f), "y = (1/2)^x"),
            ("对数", Tool.Logarithmic, StrokeKind.Logarithmic, new Vector2(0.5f, 1f), "y = log_(1/2) x"),
        })
        {
            var s = ElemPilot(tool, kind); ElemSelect(s);
            var d = ElemPressDrag(s, ShapeHandle.FuncParam, ElemLocalOfMath(s, target.X, target.Y));
            bool ghost = d.Dragging && VertexPreviewStroke == s && d.Readout == VertexReadoutKind.FuncBase
                && ElemNear(d.PreviewParam, 0.5f, 0.02f)
                && ElemFuncGeometry.FormatFormula(kind, d.PreviewParam) == formula;
            string read = ElemFuncHandles.FormatParamReadout(kind, d.Value);
            c.Ok($"{tag}·拖底数跨 a=1（2→0.5）：读数/幽灵同步",
                d.Took && ghost && ElemNear(d.Value, 0.5f, 0.02f) && read == "a = 0.5",
                $"took={d.Took} read={d.Readout} value={d.Value:F2} text={read} prev={d.PreviewParam:F2} ghost={ghost}");
            EndSelectionGestureForTest(); SettleFrames(12);
            c.Ok($"{tag}·拖底数松手：FuncParam=0.5、一步撤销",
                ElemNear(s.FuncParam, 0.5f, 0.02f) && ElemNear(ElemFuncGeometry.EffectiveParam(s), 0.5f, 0.02f)
                && Doc.UndoDepth == 1,
                $"param={s.FuncParam:F2} a={ElemFuncGeometry.EffectiveParam(s):F2} undo={Doc.UndoDepth}");
            Doc.Undo(); SettleFrames(10);
            c.Ok($"{tag}·撤销底数拖动：回 NaN/2、撤销清空",
                float.IsNaN(s.FuncParam) && ElemNear(ElemFuncGeometry.EffectiveParam(s), 2f, 0.01f) && Doc.UndoDepth == 0,
                $"param={s.FuncParam} a={ElemFuncGeometry.EffectiveParam(s):F2} undo={Doc.UndoDepth}");
            bool ddOpen = ElemClickItem(ContextItemId.FuncBasePreset); SettleFrames(10);
            var L = UnifiedPanelLayoutNow();
            bool rows5 = L != null && L.DropdownCount == 5 && ConicPanel.DropdownOpen;
            bool picked = false;
            if (L != null && L.DropdownCount > 2)
            {
                var r2 = L.DropdownRows[2];
                picked = SelectionGestureForTest((r2.MinX + r2.MaxX) * 0.5f, (r2.MinY + r2.MaxY) * 0.5f);
                EndSelectionGestureForTest(); SettleFrames(12);
            }
            c.Ok($"{tag}·下拉选 a = e：生效、收起、一步撤销",
                ddOpen && rows5 && picked && ElemNear(ElemFuncGeometry.EffectiveParam(s), MathF.E, 0.02f)
                && ElemNear(s.FuncParam, MathF.E, 0.02f) && !ConicPanel.DropdownOpen
                && UnifiedShapePanel.DropdownText(s, ContextItemId.FuncBasePreset) == "底数 e" && Doc.UndoDepth == 1,
                $"open={ddOpen} rows5={rows5} pick={picked} a={ElemFuncGeometry.EffectiveParam(s):F2} undo={Doc.UndoDepth} text={UnifiedShapePanel.DropdownText(s, ContextItemId.FuncBasePreset)}");
            Doc.Undo(); SettleFrames(10);
            c.Ok($"{tag}·撤销 a = e：回 a=2、文案底数 2",
                float.IsNaN(s.FuncParam) && ElemNear(ElemFuncGeometry.EffectiveParam(s), 2f, 0.01f)
                && Doc.UndoDepth == 0 && UnifiedShapePanel.DropdownText(s, ContextItemId.FuncBasePreset) == "底数 2",
                $"param={s.FuncParam} a={ElemFuncGeometry.EffectiveParam(s):F2} undo={Doc.UndoDepth}");
        }
        return c.Done();
    }
    private (int pass, int fail) ElemFuncPowerDragTests()
    {
        var c = new ElemCheck();
        var s = ElemPilot(Tool.PowerFunc, StrokeKind.PowerFunc); ElemSelect(s);
        float vRaw = MathF.Pow(2f, 0.54f);          // raw α≈0.54 → 轻吸附到 1/2
        var d = ElemPressDrag(s, ShapeHandle.FuncParam, ElemLocalOfMath(s, 2f, vRaw));
        bool ghost = d.Dragging && VertexPreviewStroke == s && d.Readout == VertexReadoutKind.FuncAlpha
            && ElemNear(d.Value, 0.5f, 1e-3f) && ElemNear(d.PreviewParam, 0.5f, 1e-3f)
            && ElemFuncGeometry.FormatFormula(StrokeKind.PowerFunc, d.PreviewParam) == "y = x^(1/2)";
        c.Ok("幂函数·拖 α 吸附经典档 0.54→1/2：读数/幽灵同步",
            d.Took && ghost && ElemFuncHandles.FormatParamReadout(StrokeKind.PowerFunc, d.Value) == "α = 1/2",
            $"took={d.Took} read={d.Readout} value={d.Value:F3} prev={d.PreviewParam:F3} ghost={ghost}");
        EndSelectionGestureForTest(); SettleFrames(12);
        c.Ok("幂函数·松手：FuncParam 落盘 1/2、一步撤销",
            ElemNear(s.FuncParam, 0.5f, 1e-3f) && Doc.UndoDepth == 1,
            $"param={s.FuncParam:F3} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("幂函数·撤销拖动：回 NaN/α=2",
            float.IsNaN(s.FuncParam) && ElemNear(ElemFuncGeometry.EffectiveParam(s), 2f, 1e-4f) && Doc.UndoDepth == 0,
            $"param={s.FuncParam} a={ElemFuncGeometry.EffectiveParam(s):F3} undo={Doc.UndoDepth}");
        var vals = UnifiedShapePanel.FuncPowerPresetValues;
        string[] labels = { "α = 3", "α = 2", "α = 1", "α = 1/2", "α = 1/3", "α = -1/2", "α = -1", "α = -2" };
        for (int i = 0; i < vals.Length; i++)
        {
            float prev = i == 1 ? 3f : 2f;          // 保证每一档都与当前值不同
            s.SetFuncParam(prev); Doc.InvalidateAll(); SettleFrames(4);
            bool open = ElemClickItem(ContextItemId.FuncPowerPreset); SettleFrames(8);
            var L = UnifiedPanelLayoutNow();
            bool rows8 = L != null && L.DropdownCount == 8 && ConicPanel.DropdownOpen;
            bool picked = false;
            if (L != null && L.DropdownCount == 8)
            {
                var r = L.DropdownRows[i];
                picked = SelectionGestureForTest((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
                EndSelectionGestureForTest(); SettleFrames(10);
            }
            bool ok = open && rows8 && picked && !ConicPanel.DropdownOpen
                && ElemNear(ElemFuncGeometry.EffectiveParam(s), vals[i], 1e-3f)
                && ElemNear(s.FuncParam, vals[i], 1e-3f)
                && UnifiedShapePanel.DropdownText(s, ContextItemId.FuncPowerPreset) == labels[i]
                && Doc.UndoDepth == 1;
            c.Ok($"幂函数·下拉第 {i + 1} 档 {labels[i]}：生效、收起、一步撤销", ok,
                  $"open={open} rows8={rows8} pick={picked} a={ElemFuncGeometry.EffectiveParam(s):F3}/{vals[i]:F3} undo={Doc.UndoDepth} text={UnifiedShapePanel.DropdownText(s, ContextItemId.FuncPowerPreset)}");
            Doc.Undo(); SettleFrames(6);
            c.Ok($"幂函数·撤销第 {i + 1} 档：回 {prev}", ElemNear(ElemFuncGeometry.EffectiveParam(s), prev, 1e-3f)
                  && Doc.UndoDepth == 0, $"a={ElemFuncGeometry.EffectiveParam(s):F3} undo={Doc.UndoDepth}");
        }
        c.Ok("幂函数·8 档含 1/3 / 1/2 / -1 / -2 且顺序正确",
            vals.Length == 8 && ElemNear(vals[4], 1f / 3f) && ElemNear(vals[3], 0.5f)
            && ElemNear(vals[6], -1f) && ElemNear(vals[7], -2f)
            && UnifiedShapePanel.DropdownOptionLabel(PilotKind.PowerFunc, 4) == "α = 1/3"
            && UnifiedShapePanel.DropdownOptionLabel(PilotKind.PowerFunc, 7) == "α = -2",
            $"[{string.Join(", ", labels)}]");
        return c.Done();
    }
    // ===================== 网格与格距手柄 =====================
    private (int pass, int fail) ElemFuncGridTests()
    {
        var c = new ElemCheck();
        var kinds = new (Tool Tool, StrokeKind Kind)[]
        {
            (Tool.Reciprocal, StrokeKind.Reciprocal), (Tool.Exponential, StrokeKind.Exponential),
            (Tool.Logarithmic, StrokeKind.Logarithmic), (Tool.PowerFunc, StrokeKind.PowerFunc),
        };
        foreach (var (tool, kind) in kinds)
        {
            var s = ElemPilot(tool, kind); ElemSelect(s);
            int rowWant = kind == StrokeKind.PowerFunc ? 3 : kind == StrokeKind.Reciprocal ? 3 : 4;
            bool moreOpen = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
            var Lm = UnifiedPanelLayoutNow();
            int row = -1;
            if (Lm != null) for (int i = 0; i < Lm.MoreCount; i++) if (Lm.MoreIds[i] == ContextItemId.AxesGrid) row = i;
            bool gridClick = ElemClickMoreRow(ContextItemId.AxesGrid); SettleFrames(10);
            var hs = new ShapeHandle[12];
            int hn = SelectionHandles.ShapeHandlesOf(s, hs);
            int gridLines = ConicAuxGeometry.AxesGridPolylines(s).Count;
            bool hasV3 = hn == 6 && hs[0] == ShapeHandle.FuncParam
                && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
                && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom
                && hs[5] == ShapeHandle.Vertex3;
            c.Ok($"{kind}·更多→网格：网格开、弹层保持、Vertex3 出现",
                moreOpen && row == rowWant && gridClick && ConicPanel.MoreOpen && s.Grid && s.ShowAxes
                && UnifiedShapePanel.IsToggleOn(s, ContextItemId.AxesGrid) && hasV3
                && gridLines > 0 && ConicAuxGeometry.AxesPolylines(s).Count == 4 && Doc.UndoDepth == 1,
                $"more={moreOpen} row={row} click={gridClick} grid={s.Grid} hn={hn} lines={gridLines} undo={Doc.UndoDepth}");
            bool closed = ElemClickItem(ContextItemId.MoreMath); SettleFrames(6);
            var o = ElemFuncGeometry.OriginLocal(s);
            float unit = ElemFuncGeometry.GridUnitLocal(s);
            float want = unit * 0.5f;
            var dh = SelectionHandles.ShapeHandleCanvasPosition(s, ShapeHandle.Vertex3);
            bool took = SelectionGestureForTest(dh.X, dh.Y);
            var tc = Vector2.Transform(new Vector2(o.X + want, o.Y - want), s.Transform);
            UpdateSelectionGestureForTest(tc.X, tc.Y);
            var ro = VertexReadout; float rv = VertexReadoutValue; float pg = VertexPreviewGridStep;
            bool drag = VertexDragging && VertexPreviewStroke == s;
            EndSelectionGestureForTest(); SettleFrames(15);
            int lines2 = ConicAuxGeometry.AxesGridPolylines(s).Count;
            c.Ok($"{kind}·拖格距手柄改格距：读数/幽灵、落盘、一步撤销",
                closed && took && drag && ro == VertexReadoutKind.GridStep && ElemNear(rv, want, 0.8f)
                && ElemNear(pg, want, 0.8f) && ElemNear(s.AxisGridStep, want, 0.8f)
                && lines2 != gridLines && Doc.UndoDepth == 2,
                $"closed={closed} took={took} ro={ro} rv={rv:F1} pg={pg:F1} step={s.AxisGridStep:F1} lines={gridLines}->{lines2} undo={Doc.UndoDepth}");
            Doc.Undo(); SettleFrames(10);
            c.Ok($"{kind}·撤销格距拖动：回自动档、网格恢复",
                s.AxisGridStep == 0f && MathF.Abs(ConicAuxGeometry.GridStepLocal(s) - unit) < 0.01f
                && ConicAuxGeometry.AxesGridPolylines(s).Count == gridLines && Doc.UndoDepth == 1,
                $"step={s.AxisGridStep} auto={ConicAuxGeometry.GridStepLocal(s):F1} undo={Doc.UndoDepth}");
        }
        return c.Done();
    }
    // ===================== 演示态（重点防回归） =====================
    private (int pass, int fail) ElemFuncReciprocalDemoDragTests()
    {
        var c = new ElemCheck();
        var r = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal); ElemSelect(r);
        bool demo = ElemClickItem(ContextItemId.Demo); SettleFrames(30);
        var L = UnifiedPanelLayoutNow();
        bool forced = UnifiedShapePanel.IsForcedOnByDemo(r, ContextItemId.FuncAreaRect);
        var samples = ElemFuncDemo.PlotSamplePoints(r);
        bool samplesOk = samples.Count >= 4 && samples.Exists(x => x.U > 0f) && samples.Exists(x => x.U < 0f)
            && samples.TrueForAll(x => ElemNear(x.U * x.V, 2f, 0.05f));
        c.Ok("反比例·进演示：统一描点作图读数「双曲线两支」、不强制面积矩形、样本就绪、第二行、0 撤销",
            demo && r.ConicDemoOn && r.ConicDemoPlaying && ElemFuncDemo.Readout(r) == "描点作图：双曲线两支"
            && !forced && !UnifiedShapePanel.DisplayOn(r, ContextItemId.FuncAreaRect)
            && !UnifiedShapePanel.IsToggleOn(r, ContextItemId.FuncAreaRect)
            && !r.FuncShowAreaRect && samplesOk && L != null && !L.ExtraRect.IsEmpty
            && Doc.UndoDepth == 0 && UnifiedPanelActive && Doc.Selected.Count == 1,
            $"demo={r.ConicDemoOn} read={ElemFuncDemo.Readout(r)} forced={forced} samples={samples.Count} extra={(L != null && !L.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        r.ConicDemoPlaying = false; SettleFrames(20);
        float raw0 = r.ConicDemoParam;
        bool tick = ElemClickItem(ContextItemId.Demo); SettleFrames(20);
        var Lex = UnifiedPanelLayoutNow();
        c.Ok("反比例·退出演示：演示态干净、参数保留、0 撤销、第二行收起",
            tick && !r.ConicDemoOn && !r.ConicDemoPlaying && !r.ConicDemoPlaying
            && ElemNear(r.ConicDemoParam, raw0, 0.02f) && Doc.UndoDepth == 0
            && Lex != null && Lex.ExtraRect.IsEmpty && UnifiedPanelActive && Doc.Selected.Count == 1,
            $"exit={tick} demo={r.ConicDemoOn} param={r.ConicDemoParam:F2}/{raw0:F2} extra={(Lex != null && !Lex.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        return c.Done();
    }
    private (int pass, int fail) ElemFuncReciprocalDemoPinTests()
    {
        var c = new ElemCheck();
        var r = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal); ElemSelect(r);
        bool demo = ElemClickItem(ContextItemId.Demo); SettleFrames(25);
        r.ConicDemoPlaying = false; SettleFrames(20);
        bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
        var Lm = UnifiedPanelLayoutNow();
        int areaRow = -1;
        if (Lm != null) for (int i = 0; i < Lm.MoreCount; i++) if (Lm.MoreIds[i] == ContextItemId.FuncAreaRect) areaRow = i;
        bool pin = ElemClickMoreRow(ContextItemId.FuncAreaRect); SettleFrames(10);
        c.Ok("反比例·演示中「更多→面积矩形」钉为常驻、不退出演示、弹层保持、1 步撤销",
            demo && more && areaRow == 0 && pin && r.ConicDemoOn && r.FuncShowAreaRect
            && UnifiedShapePanel.IsToggleOn(r, ContextItemId.FuncAreaRect)
            && UnifiedShapePanel.DisplayOn(r, ContextItemId.FuncAreaRect)
            && !UnifiedShapePanel.IsForcedOnByDemo(r, ContextItemId.FuncAreaRect)
            && ConicPanel.MoreOpen && Doc.UndoDepth == 1 && Doc.Selected.Count == 1,
            $"demo={demo} more={more} row={areaRow} pin={pin} areaRect={r.FuncShowAreaRect} on={r.ConicDemoOn} forced={UnifiedShapePanel.IsForcedOnByDemo(r, ContextItemId.FuncAreaRect)} moreOpen={ConicPanel.MoreOpen} undo={Doc.UndoDepth}");
        bool closeMore = ElemClickItem(ContextItemId.MoreMath); SettleFrames(6);
        int v0 = Doc.Version;
        bool exit = ElemClickItem(ContextItemId.Demo); SettleFrames(30);
        var Lex = UnifiedPanelLayoutNow();
        var rect = ElemFuncGeometry.ReciprocalAreaRectLocal(r);
        var aux = r.AuxLocalBounds();
        bool rectInAux = rect.Count == 5 && aux.Inflate(0.5f).Contains(rect[0].X, rect[0].Y)
            && aux.Inflate(0.5f).Contains(rect[1].X, rect[1].Y) && aux.Inflate(0.5f).Contains(rect[2].X, rect[2].Y)
            && aux.Inflate(0.5f).Contains(rect[3].X, rect[3].Y);
        bool retained = r.FuncShowAreaRect && UnifiedShapePanel.IsToggleOn(r, ContextItemId.FuncAreaRect)
            && UnifiedShapePanel.DisplayOn(r, ContextItemId.FuncAreaRect)
            && !UnifiedShapePanel.IsForcedOnByDemo(r, ContextItemId.FuncAreaRect)
            && ElemFuncGeometry.MainPolylines(r).Count == 2 && r.MeltToInkParts().Count >= 7 && rectInAux;
        c.Ok("反比例·退出演示：曲线与常驻面积矩形完整保留、演示态干净、无额外撤销",
            closeMore && exit && !r.ConicDemoOn && !r.ConicDemoPlaying && retained
            && Doc.UndoDepth == 1 && Doc.Version > v0 && Doc.Selected.Count == 1 && UnifiedPanelActive
            && Lex != null && Lex.ExtraRect.IsEmpty,
            $"close={closeMore} exit={exit} demo={r.ConicDemoOn} areaRect={r.FuncShowAreaRect} retained={retained} extra={(Lex != null && !Lex.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        c.Ok("反比例·撤销常驻面积矩形：回关、曲线与选中保留",
            !r.FuncShowAreaRect && !r.ConicDemoOn && Doc.UndoDepth == 0
            && ElemFuncGeometry.MainPolylines(r).Count == 2 && Doc.Selected.Count == 1,
            $"areaRect={r.FuncShowAreaRect} undo={Doc.UndoDepth}");
        return c.Done();
    }
    private (int pass, int fail) ElemFuncExpLogDemoTests()
    {
        var c = new ElemCheck();
        foreach (var (tag, tool, kind, target, formula) in new[]
        {
            ("指数", Tool.Exponential, StrokeKind.Exponential, new Vector2(1f, 0.5f), "y = (1/2)^x"),
            ("对数", Tool.Logarithmic, StrokeKind.Logarithmic, new Vector2(0.5f, 1f), "y = log_(1/2) x"),
        })
        {
            var s = ElemPilot(tool, kind); ElemSelect(s);
            bool demo = ElemClickItem(ContextItemId.Demo); SettleFrames(25);
            var L = UnifiedPanelLayoutNow();
            string wantRead = kind == StrokeKind.Exponential
                ? "描点作图：过定点 (0, 1)" : "描点作图：过定点 (1, 0)";
            var samples = ElemFuncDemo.PlotSamplePoints(s);
            bool auxOk = samples.Count >= 3 && samples.Exists(x => x.IsKey)
                && ElemFuncGeometry.MainPolylines(s).Count == 1;
            // 2026-12-25：演示态主体几何必须跳过完整原曲线与静态定点（只留坐标轴等辅助），
            // 叠加层按 Phase1 逐点 → Phase2 描线 → Phase3 成图；数据本身 MainPolylines 不动。
            var piecesInDemo = s.InkPieces();
            bool mainHidden = s.MainCurveHiddenByDemo && s.ConicDemoOn
                && !piecesInDemo.Exists(pc => pc.IsDot
                    || (!pc.Aux && !pc.Grid && !pc.Axes && pc.Pts.Count > 50));
            bool forced = UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.FuncInverse)
                || UnifiedShapePanel.DisplayOn(s, ContextItemId.FuncInverse)
                || UnifiedShapePanel.IsToggleOn(s, ContextItemId.FuncInverse) || s.FuncShowInverse;
            c.Ok($"{tag}·进演示：读数「{wantRead}」、不强制反函数镜像、描点样本就绪、原曲线主体已隐藏、0 撤销",
                demo && s.ConicDemoOn && ElemFuncDemo.Readout(s) == wantRead && !forced && auxOk && mainHidden
                && L != null && !L.ExtraRect.IsEmpty && Doc.UndoDepth == 0 && UnifiedPanelActive,
                $"demo={s.ConicDemoOn} read={ElemFuncDemo.Readout(s)} forced={forced} aux={auxOk} hidden={mainHidden} extra={(L != null && !L.ExtraRect.IsEmpty)}");
            s.ConicDemoPlaying = false; SettleFrames(20);
            var d = ElemPressDrag(s, ShapeHandle.FuncParam, ElemLocalOfMath(s, target.X, target.Y));
            bool ghost = d.Dragging && VertexPreviewStroke == s && d.Readout == VertexReadoutKind.FuncBase
                && ElemNear(d.Value, 0.5f, 0.02f) && ElemNear(d.PreviewParam, 0.5f, 0.02f)
                && ElemFuncGeometry.FormatFormula(kind, d.PreviewParam) == formula
                && VertexPreviewPoints != null && VertexPreviewPoints.Count == s.Points.Count;
            EndSelectionGestureForTest(); SettleFrames(12);
            c.Ok($"{tag}·演示中拖底数 a 2→0.5：读数/幽灵同步、仍在演示、一步撤销",
                d.Took && ghost && s.ConicDemoOn && !s.ConicDemoPlaying
                && ElemNear(s.FuncParam, 0.5f, 0.02f) && Doc.UndoDepth == 1 && UnifiedPanelActive,
                $"took={d.Took} ghost={ghost} demo={s.ConicDemoOn} play={s.ConicDemoPlaying} param={s.FuncParam:F2} undo={Doc.UndoDepth}");
            Doc.Undo(); SettleFrames(10);
            c.Ok($"{tag}·撤销底数拖动：回 a=2、仍在演示、撤销清空",
                s.ConicDemoOn && float.IsNaN(s.FuncParam)
                && ElemNear(ElemFuncGeometry.EffectiveParam(s), 2f, 0.02f) && Doc.UndoDepth == 0,
                $"demo={s.ConicDemoOn} param={s.FuncParam} a={ElemFuncGeometry.EffectiveParam(s):F2} undo={Doc.UndoDepth}");
            bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
            var Lm = UnifiedPanelLayoutNow();
            int invRow = -1;
            if (Lm != null) for (int i = 0; i < Lm.MoreCount; i++) if (Lm.MoreIds[i] == ContextItemId.FuncInverse) invRow = i;
            bool pin = ElemClickMoreRow(ContextItemId.FuncInverse); SettleFrames(10);
            c.Ok($"{tag}·演示中「更多→反函数镜像」钉为常驻、不退出演示、弹层保持、1 步撤销",
                more && invRow == 0 && pin && s.ConicDemoOn && s.FuncShowInverse
                && UnifiedShapePanel.IsToggleOn(s, ContextItemId.FuncInverse)
                && UnifiedShapePanel.DisplayOn(s, ContextItemId.FuncInverse)
                && ConicPanel.MoreOpen && Doc.UndoDepth == 1 && Doc.Selected.Count == 1,
                $"more={more} row={invRow} pin={pin} demo={s.ConicDemoOn} inverse={s.FuncShowInverse} moreOpen={ConicPanel.MoreOpen} undo={Doc.UndoDepth}");
            bool closeMore = ElemClickItem(ContextItemId.MoreMath); SettleFrames(6);
            int v0 = Doc.Version;
            bool exit = ElemClickItem(ContextItemId.Demo); SettleFrames(30);
            var Lex = UnifiedPanelLayoutNow();
            bool stillAux = ElemFuncGeometry.TryDiagonalLocal(s, out var da2, out var db2)
                && s.AuxLocalBounds().Inflate(0.5f).Contains(da2.X, da2.Y)
                && s.AuxLocalBounds().Inflate(0.5f).Contains(db2.X, db2.Y)
                && ElemFuncGeometry.InversePolylines(s)[0].TrueForAll(q => s.AuxLocalBounds().Inflate(0.5f).Contains(q.X, q.Y));
            bool retained = s.FuncShowInverse && UnifiedShapePanel.IsToggleOn(s, ContextItemId.FuncInverse)
                && UnifiedShapePanel.DisplayOn(s, ContextItemId.FuncInverse)
                && !UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.FuncInverse)
                && ElemFuncGeometry.MainPolylines(s).Count == 1 && s.MeltToInkParts().Count >= 6 && stillAux
                && !s.MainCurveHiddenByDemo
                && s.InkPieces().Exists(pc => !pc.Aux && !pc.Grid && !pc.Axes && pc.Pts.Count > 50);
            c.Ok($"{tag}·退出演示：反函数镜像/对称曲线保留、原曲线主体恢复、演示态干净、无额外撤销",
                closeMore && exit && !s.ConicDemoOn && !s.ConicDemoPlaying && retained
                && Doc.UndoDepth == 1 && Doc.Version > v0 && Doc.Selected.Count == 1 && UnifiedPanelActive
                && Lex != null && Lex.ExtraRect.IsEmpty,
                $"close={closeMore} exit={exit} demo={s.ConicDemoOn} inverse={s.FuncShowInverse} retained={retained} extra={(Lex != null && !Lex.ExtraRect.IsEmpty)} undo={Doc.UndoDepth}");
            Doc.Undo(); SettleFrames(8);
            c.Ok($"{tag}·撤销常驻反函数镜像：回关、曲线保留",
                !s.FuncShowInverse && !s.ConicDemoOn && ElemFuncGeometry.MainPolylines(s).Count == 1 && Doc.UndoDepth == 0,
                $"inverse={s.FuncShowInverse} undo={Doc.UndoDepth}");
        }
        return c.Done();
    }
    // ===================== 弹层互斥 =====================
    private (int pass, int fail) ElemFuncMutexTests()
    {
        var c = new ElemCheck();
        var s = ElemPilot(Tool.Exponential, StrokeKind.Exponential); ElemSelect(s);
        bool dd = ElemClickItem(ContextItemId.FuncBasePreset); SettleFrames(8);
        var Ld = UnifiedPanelLayoutNow();
        c.Ok("弹层互斥·下拉开：只有下拉开",
            dd && ConicPanel.DropdownOpen && !ConicPanel.MoreOpen && !SelMoreMenuOpen
            && Ld != null && Ld.DropdownCount == 5,
            $"dd={ConicPanel.DropdownOpen} more={ConicPanel.MoreOpen} menu={SelMoreMenuOpen}");
        bool more = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
        var Lm = UnifiedPanelLayoutNow();
        c.Ok("弹层互斥·点「更多」：下拉关、数学更多开、⋯关",
            more && ConicPanel.MoreOpen && !ConicPanel.DropdownOpen && !SelMoreMenuOpen
            && Lm != null && Lm.MoreCount == 7,
            $"dd={ConicPanel.DropdownOpen} more={ConicPanel.MoreOpen} menu={SelMoreMenuOpen}");
        bool gm = ElemClickItem(ContextItemId.GenericMore); SettleFrames(8);
        var menu = SelectionMenuRectNow();
        c.Ok("弹层互斥·点「⋯」：数学更多关、⋯开、菜单矩形有效",
            gm && SelMoreMenuOpen && !ConicPanel.MoreOpen && !ConicPanel.DropdownOpen
            && !menu.IsEmpty && SelectionMenuRowsNow > 0,
            $"dd={ConicPanel.DropdownOpen} more={ConicPanel.MoreOpen} menu={SelMoreMenuOpen} rect={!menu.IsEmpty}");
        bool more2 = ElemClickItem(ContextItemId.MoreMath); SettleFrames(8);
        c.Ok("弹层互斥·开「⋯」再点「更多」：⋯关、数学更多开、下拉关",
            more2 && ConicPanel.MoreOpen && !SelMoreMenuOpen && !ConicPanel.DropdownOpen,
            $"dd={ConicPanel.DropdownOpen} more={ConicPanel.MoreOpen} menu={SelMoreMenuOpen}");
        bool dd2 = ElemClickItem(ContextItemId.FuncBasePreset); SettleFrames(8);
        c.Ok("弹层互斥·开「更多」再点下拉：更多关、下拉开、⋯关",
            dd2 && ConicPanel.DropdownOpen && !ConicPanel.MoreOpen && !SelMoreMenuOpen,
            $"dd={ConicPanel.DropdownOpen} more={ConicPanel.MoreOpen} menu={SelMoreMenuOpen}");
        bool gm2 = ElemClickItem(ContextItemId.GenericMore); SettleFrames(8);
        c.Ok("弹层互斥·开下拉再点「⋯」：下拉关、⋯开、数学更多关",
            gm2 && SelMoreMenuOpen && !ConicPanel.DropdownOpen && !ConicPanel.MoreOpen,
            $"dd={ConicPanel.DropdownOpen} more={ConicPanel.MoreOpen} menu={SelMoreMenuOpen}");
        CloseSelectionMenu();
        return c.Done();
    }
    // ===================== 同坐标系原点吸附 =====================
    private (int pass, int fail) ElemFuncOriginSnapTests()
    {
        var c = new ElemCheck();
        CloseSelectionMenu();
        ConicPanel.DropdownOpen = false; ConicPanel.MoreOpen = false;
        Doc.Clear(); Doc.ClearHistory(); Tool = Tool.Marquee;
        var host = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal, 160f, 120f);
        var origin = ElemFuncGeometry.OriginLocal(host);
        float unit = ElemFuncGeometry.GridUnitLocal(host);
        Doc.AddStroke(host); Doc.ClearHistory();
        bool allow0 = ShapeAnchorSnap.AllowInSelfCheck;
        ShapeAnchorSnap.AllowInSelfCheck = true;
        try
        {
            SetToolFromUi(Tool.Exponential);
            ShapeDragForTest(origin.X + 6f, origin.Y - 8f, origin.X + 160f, origin.Y + 120f);
            Tool = Tool.Marquee; SettleFrames(20);
        }
        finally { ShapeAnchorSnap.AllowInSelfCheck = allow0; }
        var second = Doc.Strokes.Count == 2 ? Doc.Strokes[1] : null;
        var o2 = second != null ? ElemFuncGeometry.OriginLocal(second) : default;
        c.Ok("同坐标系原点吸附·画：原点 10px 内起笔自动对齐已有原点、带参考格距",
            second != null && second.Kind == StrokeKind.Exponential && second.ShowAxes
            && ElemNear(o2.X, origin.X, 0.01f) && ElemNear(o2.Y, origin.Y, 0.01f)
            && ElemNear(second.AxisGridStep, unit, 0.05f)
            && ElemNear(second.FuncUnitLocal, unit, 0.05f),
            $"o=({o2.X:F2},{o2.Y:F2}) want=({origin.X:F2},{origin.Y:F2}) step={second?.AxisGridStep:F2}/{unit:F2}");
        Doc.Clear(); Doc.ClearHistory();
        var host2 = ElemPilot(Tool.Reciprocal, StrokeKind.Reciprocal, 160f, 120f);
        var origin2 = ElemFuncGeometry.OriginLocal(host2);
        var mover = ElemPilot(Tool.Logarithmic, StrokeKind.Logarithmic, 160f, 120f, 9f, -4f);
        Doc.AddStroke(host2); Doc.AddStroke(mover); Doc.ClearHistory();
        Tool = Tool.Marquee; Doc.SelectOnly(new[] { mover }); Doc.InvalidateAll(); SettleFrames(50);
        var start = ElemFuncGeometry.OriginLocal(mover);
        bool held = SelectionGestureForTest(start.X, start.Y);
        UpdateSelectionGestureForTest(start.X - 3f, start.Y + 10f);   // 未吸时原点 = host 原点 +(6,6)
        bool snapOn = ShapeAnchorSnap.Active && ShapeAnchorSnap.Kind == ShapeAnchorKind.Origin
            && ElemNear(ShapeAnchorSnap.Point.X, origin2.X, 0.01f) && ElemNear(ShapeAnchorSnap.Point.Y, origin2.Y, 0.01f);
        var snapKind = ShapeAnchorSnap.Kind;
        var dm = DragPreviewMatrix;
        EndSelectionGestureForTest(); SettleFrames(15);
        var movedOrigin = Vector2.Transform(ElemFuncGeometry.OriginLocal(mover), mover.Transform);
        c.Ok("同坐标系原点吸附·拖：10px 内整体拖动吸附到已有原点、一步撤销",
            held && snapOn && ElemNear(movedOrigin.X, origin2.X, 0.01f) && ElemNear(movedOrigin.Y, origin2.Y, 0.01f)
            && ElemNear(dm.M31, -9f, 0.05f) && ElemNear(dm.M32, 4f, 0.05f) && Doc.UndoDepth == 1,
            $"held={held} snap={snapOn} kind={snapKind} moved=({movedOrigin.X:F2},{movedOrigin.Y:F2}) want=({origin2.X:F2},{origin2.Y:F2}) dm=({dm.M31:F2},{dm.M32:F2}) undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(10);
        var backOrigin = Vector2.Transform(ElemFuncGeometry.OriginLocal(mover), mover.Transform);
        c.Ok("同坐标系原点吸附·撤销拖动：回原原点",
            ElemNear(backOrigin.X, start.X, 0.01f) && ElemNear(backOrigin.Y, start.Y, 0.01f) && Doc.UndoDepth == 0,
            $"origin=({backOrigin.X:F2},{backOrigin.Y:F2}) start=({start.X:F2},{start.Y:F2})");
        return c.Done();
    }
    // ===================== --elemfuncshow 离屏出图 =====================
    private static Stroke ElemShotStroke(Tool tool, StrokeKind kind, float cx, float cy, float hx, float hy,
                                        Color4 color)
    {
        var s = new Stroke { Tool = tool, Kind = kind, Color = color, Width = 4f, ShowAxes = true };
        s.AddPoint(cx, cy, 1f, 0);
        s.AddPoint(cx + hx, cy + hy, 1f, 0);
        return s;
    }
    private void ElemShot(string dir, string name, Stroke s, Action<Stroke> prep = null)
    {
        Doc.Clear(); Doc.ClearHistory();
        Tool = Tool.Marquee; CloseSelectionMenu();
        ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
        ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
        Doc.AddStroke(s); Doc.ClearHistory();
        Doc.SelectOnly(new[] { s });
        SettleFrames(120);
        prep?.Invoke(s);
        Doc.InvalidateAll();
        SettleFrames(100);
        var L = UnifiedPanelLayoutNow();
        var region = UnifiedPanelKeepOut(s, LiveSelectionFrame.CanvasAabb);
        if (s.ConicDemoOn) region.Add(ElemFuncDemo.BoundsCanvas(s, DpiScale));
        if (L != null)
        {
            region.Add(L.Card);
            if (!L.ExtraRect.IsEmpty) region.Add(L.ExtraRect);
            if (!L.DropdownPopup.IsEmpty) region.Add(L.DropdownPopup);
            if (!L.MorePopup.IsEmpty) region.Add(L.MorePopup);
            if (!L.FuncTransformPopup.IsEmpty) region.Add(L.FuncTransformPopup); if (!L.FuncExprEditorPopup.IsEmpty) region.Add(L.FuncExprEditorPopup); var sm = SelectionMenuRectNow();
            if (!sm.IsEmpty) region.Add(sm);
        }
        if (region.IsEmpty) return;
        string path = Path.Combine(dir, name + ".png");
        // 演示截图按"播放中"这一帧拍：隐藏静态数学编辑手柄（画面只留坐标轴 / 样本点 / 描线与胶囊），
        // 但不再推进时钟（离屏渲染是同步的，不改 ConicDemoParam）。
        bool demoWasPlaying = s.ConicDemoPlaying;
        if (s.ConicDemoOn) s.ConicDemoPlaying = true;
        bool ok = OffscreenFloatingShot(path, region.Inflate(50f));
        if (s.ConicDemoOn) s.ConicDemoPlaying = demoWasPlaying;
        Console.WriteLine($"  {name}: {(ok ? "OK" : "失败")}  {path}");
    }
    private void ShapeElemFuncShow(string dir)
    {
        Directory.CreateDirectory(dir);
        PassMode = PassThroughMode.LayeredTransparent;
        PassThrough = false;
        BoardOn = true;
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        Tool = Tool.Marquee;
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var ink = new Color4(0.12f, 0.15f, 0.22f, 1f);
        Stroke R() => ElemShotStroke(Tool.Reciprocal, StrokeKind.Reciprocal, cx, cy, 220f, 170f, ink);
        Stroke E() => ElemShotStroke(Tool.Exponential, StrokeKind.Exponential, cx, cy, 220f, 170f, ink);
        Stroke L() => ElemShotStroke(Tool.Logarithmic, StrokeKind.Logarithmic, cx, cy, 220f, 170f, ink);
        Stroke P() => ElemShotStroke(Tool.PowerFunc, StrokeKind.PowerFunc, cx, cy, 220f, 170f, ink);
        ElemShot(dir, "elem-reciprocal-default", R());
        ElemShot(dir, "elem-reciprocal-demo", R(), s => { s.SetFuncShowFormula(true); EnterConicDemo(s); s.ConicDemoPlaying = false; s.ConicDemoParam = 0.56f; ConicPanel.LayoutRevision++; });
        ElemShot(dir, "elem-reciprocal-neg-grid", R(), s => { s.SetFuncParam(-3f); s.SetShowAsymptotes(true); s.SetFuncShowFormula(true); s.Grid = true; s.InvalidateMetrics(); ConicPanel.LayoutRevision++; });
        ElemShot(dir, "elem-exp-default", E());
        ElemShot(dir, "elem-exp-demo-inverse", E(), s => { s.SetFuncShowFormula(true); EnterConicDemo(s); s.ConicDemoPlaying = false; s.ConicDemoParam = 0.42f; ConicPanel.LayoutRevision++; });
        ElemShot(dir, "elem-exp-dropdown", E(), s => { ConicPanel.DropdownOpen = true; ConicPanel.DropdownStroke = s; ConicPanel.LayoutRevision++; });
        ElemShot(dir, "elem-log-decay-more", L(), s => { s.SetFuncParam(0.5f); s.SetShowAsymptotes(true); s.SetFuncShowFormula(true); ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++; });
        ElemShot(dir, "elem-power-dropdown", P(), s => { ConicPanel.DropdownOpen = true; ConicPanel.DropdownStroke = s; ConicPanel.LayoutRevision++; });
        ElemShot(dir, "elem-power-cbrt-grid", P(), s => { s.SetFuncParam(1f / 3f); s.SetFuncShowFormula(true); s.Grid = true; s.InvalidateMetrics(); ConicPanel.LayoutRevision++; });
        ElemShot(dir, "elem-power-neg1", P(), s => { s.SetFuncParam(-1f); s.SetShowAsymptotes(true); s.SetFuncShowFormula(true); ConicPanel.LayoutRevision++; });
        // 多函数同图：同原点、同格距（min 半宽都取 200），不同颜色，各带解析式（右上角错开不叠字）。
        Doc.Clear(); Doc.ClearHistory(); CloseSelectionMenu();
        ConicPanel.DropdownOpen = false; ConicPanel.MoreOpen = false; Tool = Tool.Marquee;
        var exp = ElemShotStroke(Tool.Exponential, StrokeKind.Exponential, cx, cy, 260f, 200f, new Color4(0.82f, 0.24f, 0.22f, 1f));
        exp.ShowAxes = false; exp.SetFuncShowFormula(true);
        var log = ElemShotStroke(Tool.Logarithmic, StrokeKind.Logarithmic, cx, cy, 200f, 260f, new Color4(0.12f, 0.44f, 0.78f, 1f));
        log.ShowAxes = false; log.SetFuncShowFormula(true);
        var pow = ElemShotStroke(Tool.PowerFunc, StrokeKind.PowerFunc, cx, cy, 200f, 320f, new Color4(0.13f, 0.56f, 0.33f, 1f));
        pow.SetFuncShowFormula(true);
        Doc.AddStroke(exp); Doc.AddStroke(log); Doc.AddStroke(pow); Doc.ClearHistory();
        Doc.SelectOnly(Array.Empty<Stroke>()); Doc.InvalidateAll(); SettleFrames(120);
        RectF region = RectF.Empty;
        foreach (var s in new[] { exp, log, pow })
        {
            var b = ElemFuncGeometry.BoxLocal(s);
            region.Add(UnifiedPanelKeepOut(s, b));
            var f = SelectionHandles.FrameOf(new[] { s }).CanvasAabb;
            if (!f.IsEmpty) region.Add(f);
        }
        string multiPath = Path.Combine(dir, "elem-multi-snapped.png");
        bool multiOk = !region.IsEmpty && OffscreenFloatingShot(multiPath, region.Inflate(50f));
        Console.WriteLine($"  elem-multi-snapped: {(multiOk ? "OK" : "失败")}  {multiPath}");
        ShapeElemFuncBatch2Show(dir); ShapeElemFuncBatch3Show(dir); ShapeElemFuncStageDShow(dir); ShapeElemFuncM1ToM4Show(dir);
        Tool = Tool.Marquee;
        _quit = true;
    }
}
