// [职责] 初等函数通用定义域区间 [x₁, x₂] 与三角函数统一上下文面板的 L1 回归：最值精度、端点手柄反解与一步撤销、布局/开关、v44 序列化。
// [测试] --unittest ElemFuncInterval

using System;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsElemFuncInterval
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
        // 原点 (100,100)、外角 (190,190)：half=90、unit=90/3.5≈25.714、视野 [-3.5,3.5]。
        s.AddPoint(100f, 100f, 1f, 0);
        s.AddPoint(190f, 190f, 1f, 0);
        return s;
    }

    private static Stroke MakeWave(Tool tool, StrokeKind kind)
    {
        var s = new Stroke
        {
            Tool = tool, Kind = kind,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 2f,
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

    private static (float u, float v) MathOf(Stroke s, Vector2 p)
    {
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return ((p.X - o.X) / unit, -(p.Y - o.Y) / unit);
    }

    private static Vector2 LocalOfMath(Stroke s, float u, float v)
    {
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return new Vector2(o.X + u * unit, o.Y - v * unit);
    }

    private static bool Near(float a, float b, float tol) => MathF.Abs(a - b) <= tol;

    [UnitTest]
    internal static void ElemFuncInterval_Extrema_Quadratic_And_CheckFunc()
    {
        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        ElemFuncInterval.EffectiveInterval(quad, out float qa, out float qb);
        Check.True(Near(qa, -1f, 0.02f) && Near(qb, 1.8f, 0.02f),
            $"二次函数默认区间应为 [h-1, h+1.8] = [-1, 1.8]，实际 [{qa:F2}, {qb:F2}]", file: "ElemFuncInterval");

        // y = x² - 1 在 [-1, 2]：最小值顶点 (0,-1)、最大值右端 (2,3)。
        ElemFuncInterval.EvaluateExtrema(quad, -1f, 2f, out var res);
        Check.True(res.Valid && Near(res.MinX, 0f, 0.02f) && Near(res.MinY, -1f, 0.02f)
                   && Near(res.MaxX, 2f, 0.02f) && Near(res.MaxY, 3f, 0.02f),
            $"x²-1 在 [-1,2] 最值应为 min(0,-1) / max(2,3)，实际 ({res.MinX:F2},{res.MinY:F2}) ({res.MaxX:F2},{res.MaxY:F2})",
            file: "ElemFuncInterval");
        var minM = MathOf(quad, res.MinPoint);
        var maxM = MathOf(quad, res.MaxPoint);
        Check.True(Near(minM.u, 0f, 0.02f) && Near(minM.v, -1f, 0.02f)
                   && Near(maxM.u, 2f, 0.02f) && Near(maxM.v, 3f, 0.02f),
            "最值点局部坐标应等于数学点 (0,-1)/(2,3)", file: "ElemFuncInterval");

        // 区间 [1, 2]：顶点不在区间内，最小值在左端 (1,0)。
        ElemFuncInterval.EvaluateExtrema(quad, 1f, 2f, out var res2);
        Check.True(res2.Valid && Near(res2.MinX, 1f, 0.02f) && Near(res2.MinY, 0f, 0.02f)
                   && Near(res2.MaxX, 2f, 0.02f) && Near(res2.MaxY, 3f, 0.02f),
            $"x²-1 在 [1,2] 最小值应在左端 (1,0)，实际 ({res2.MinX:F2},{res2.MinY:F2})", file: "ElemFuncInterval");

        // 对勾函数 y = x + 1/x 在 [0.5, 2]：最小值在拐点 (1,2)。
        var chk = MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc);
        ElemFuncInterval.EvaluateExtrema(chk, 0.5f, 2f, out var cres);
        Check.True(cres.Valid && Near(cres.MinX, 1f, 0.02f) && Near(cres.MinY, 2f, 0.02f)
                   && Near(cres.MaxY, 2.5f, 0.03f),
            $"x+1/x 在 [0.5,2] 最小值应在拐点 (1,2)，实际 ({cres.MinX:F2},{cres.MinY:F2}) maxY={cres.MaxY:F2}",
            file: "ElemFuncInterval");

        // 成立区间始终有效：x₁ < x₂ − 0.15；对数 x₁ ≥ 0.05；对勾必包住 x₀ = √(b/a)。
        ElemFuncInterval.EffectiveInterval(chk, out float ca, out float cb);
        Check.True(ca <= 1f && cb >= 1f && cb - ca > 0.15f, "对勾默认区间应包住拐点 x₀=1", file: "ElemFuncInterval");
        var chk2 = MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc);
        chk2.FuncParam = 4f; chk2.FuncParamB = 0.2f;
        float x0 = MathF.Sqrt(0.2f / 4f);
        ElemFuncInterval.EffectiveInterval(chk2, out float c2a, out float c2b);
        Check.True(c2a <= x0 + 1e-4f && c2b >= x0 - 1e-4f && c2b - c2a > 0.15f,
            $"对勾 a=4,b=0.2 区间应包住 x₀={x0:F3}，实际 [{c2a:F2},{c2b:F2}]", file: "ElemFuncInterval");

        var log = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        ElemFuncInterval.EffectiveInterval(log, out float la, out float lb);
        Check.True(la >= 0.05f - 1e-4f && lb > la + 0.15f && Near(la, 0.5f, 0.01f) && Near(lb, 2.5f, 0.01f),
            $"对数默认区间 [0.5,2.5] 且 x₁≥0.05，实际 [{la:F2},{lb:F2}]", file: "ElemFuncInterval");

        var recipNeg = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        recipNeg.FuncParam = -2f;
        ElemFuncInterval.EffectiveInterval(recipNeg, out float ra, out float rb);
        Check.True(Near(ra, -2.5f, 0.01f) && Near(rb, -0.6f, 0.01f), "反比例 k<0 默认区间 [-2.5,-0.6]", file: "ElemFuncInterval");
        var powerSqrt = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        powerSqrt.FuncParam = 0.5f;
        ElemFuncInterval.EffectiveInterval(powerSqrt, out float pa, out float pb);
        Check.True(Near(pa, 0.5f, 0.01f) && Near(pb, 2.2f, 0.01f), "幂函数 α=1/2 默认区间 [0.5,2.2]", file: "ElemFuncInterval");
        var lin = MakeFunc(Tool.Linear, StrokeKind.Linear);
        ElemFuncInterval.EffectiveInterval(lin, out float lna, out float lnb);
        Check.True(Near(lna, -1.5f, 0.01f) && Near(lnb, 2f, 0.01f), "一次函数默认区间 [-1.5,2.0]", file: "ElemFuncInterval");
        var exp = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        ElemFuncInterval.EffectiveInterval(exp, out float ea, out float eb);
        Check.True(Near(ea, -1f, 0.01f) && Near(eb, 1.5f, 0.01f), "指数函数默认区间 [-1.0,1.5]", file: "ElemFuncInterval");
    }

    [UnitTest]
    internal static void ElemFuncInterval_Handles_DragInverse_And_Undo()
    {
        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        var hs = new ShapeHandle[12];
        int n = SelectionHandles.ShapeHandlesOf(quad, hs);
        Check.True(n == 6 && hs[0] == ShapeHandle.FuncParam2 && hs[1] == ShapeHandle.FuncParam
                   && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom,
            $"未开坐标系/区间时二次函数也发 2 颗数学手柄 + 4 颗四向裁剪手柄，实际 {n}", file: "ElemFuncInterval");

        quad.SetFuncShowInterval(true);
        n = SelectionHandles.ShapeHandlesOf(quad, hs);
        Check.True(n == 8 && hs[6] == ShapeHandle.FuncIntervalA && hs[7] == ShapeHandle.FuncIntervalB,
            $"开启区间后应追加 FuncIntervalA/B，实际 n={n}", file: "ElemFuncInterval");
        quad.ShowAxes = true; quad.Grid = true; quad.InvalidateMetrics();
        n = SelectionHandles.ShapeHandlesOf(quad, hs);
        Check.True(n == 9 && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom
                   && hs[6] == ShapeHandle.FuncIntervalA && hs[7] == ShapeHandle.FuncIntervalB
                   && hs[8] == ShapeHandle.Vertex3,
            $"四轴端 + 区间 + 网格共 9 颗手柄，实际 {n}", file: "ElemFuncInterval");

        ElemFuncInterval.EffectiveInterval(quad, out float x1, out float x2);
        var ha = SelectionHandles.ShapeHandleLocal(quad, ShapeHandle.FuncIntervalA);
        var hb = SelectionHandles.ShapeHandleLocal(quad, ShapeHandle.FuncIntervalB);
        var ma = MathOf(quad, ha);
        var mb = MathOf(quad, hb);
        Check.True(Near(ma.u, x1, 0.01f) && Near(ma.v, 0f, 0.01f)
                   && Near(mb.u, x2, 0.01f) && Near(mb.v, 0f, 0.01f),
            $"区间手柄应落在 x 轴 (x₁,0)/(x₂,0)，实际 A=({ma.u:F2},{ma.v:F2}) B=({mb.u:F2},{mb.v:F2})",
            file: "ElemFuncInterval");

        // 拖动反解：左端点拖过右端点被夹在 x₂ − 0.15；右端点拖过左端点被夹在 x₁ + 0.15。
        float dragA = ElemFuncInterval.EndpointFromLocal(quad, LocalOfMath(quad, x2 + 1f, 0f), isA: true);
        Check.True(dragA <= x2 - 0.15f + 1e-4f && Near(dragA, x2 - 0.15f, 0.01f),
            $"左端拖过右端应夹在 x₂−0.15={x2 - 0.15f:F2}，实际 {dragA:F2}", file: "ElemFuncInterval");
        float dragB = ElemFuncInterval.EndpointFromLocal(quad, LocalOfMath(quad, x1 - 1f, 0f), isA: false);
        Check.True(Near(dragB, x1 + 0.15f, 0.01f), $"右端拖过左端应夹在 x₁+0.15={x1 + 0.15f:F2}，实际 {dragB:F2}", file: "ElemFuncInterval");
        float snapHit = ElemFuncInterval.EndpointFromLocal(quad, LocalOfMath(quad, 1.04f, 0f), isA: true, snap: true);
        float snapMiss = ElemFuncInterval.EndpointFromLocal(quad, LocalOfMath(quad, 1.1f, 0f), isA: true, snap: true);
        float free = ElemFuncInterval.EndpointFromLocal(quad, LocalOfMath(quad, 1.04f, 0f), isA: true, snap: false);
        Check.True(Near(snapHit, 1f, 1e-4f) && Near(snapMiss, 1.1f, 0.02f) && Near(free, 1.04f, 0.02f),
            $"0.5 步长轻吸附容差 0.06：hit={snapHit:F3} miss={snapMiss:F3} free={free:F3}", file: "ElemFuncInterval");
        Check.Equal("x₁ = 1", ElemFuncInterval.FormatReadout(true, 1f), file: "ElemFuncInterval");
        Check.Equal("x₂ = 1.8", ElemFuncInterval.FormatReadout(false, 1.8f), file: "ElemFuncInterval");

        // 拖动提交：通过 SetStrokeGeometryAction 一步撤销（点表不变）。
        var doc = new InkDocument();
        doc.AddStroke(quad);
        doc.ClearHistory();
        var pts = ConicAuxGeometry.CopyPoints(quad);
        quad.SetFuncShowInterval(true);
        float beforeA = quad.FuncIntervalA, beforeB = quad.FuncIntervalB;
        bool ok = doc.ApplyGeometry(quad, pts, null, null, null, null, null, null, null, null,
            newFuncIntervalA: 1.25f);
        Check.True(ok && Near(quad.FuncIntervalA, 1.25f, 1e-4f) && nearNaNB(quad.FuncIntervalB) && doc.UndoDepth == 1,
            $"ApplyGeometry 写回 FuncIntervalA 且一步撤销：A={quad.FuncIntervalA} B={quad.FuncIntervalB} undo={doc.UndoDepth}",
            file: "ElemFuncInterval");
        doc.Undo();
        Check.True(quad.FuncIntervalA.Equals(beforeA) && quad.FuncIntervalB.Equals(beforeB) && doc.UndoDepth == 0,
            "撤销后区间端点恢复 NaN 默认", file: "ElemFuncInterval");
        bool ok2 = doc.ApplyGeometry(quad, pts, null, null, null, null, null, null, null, null,
            newFuncIntervalA: 0.8f, newFuncIntervalB: 1.6f);
        Check.True(ok2 && Near(quad.FuncIntervalA, 0.8f, 1e-4f) && Near(quad.FuncIntervalB, 1.6f, 1e-4f)
                   && doc.UndoDepth == 1, "ApplyGeometry 同时写回左右端点", file: "ElemFuncInterval");
        doc.Undo();
        Check.True(nearNaNB(quad.FuncIntervalA) && nearNaNB(quad.FuncIntervalB), "一步撤销回到 NaN", file: "ElemFuncInterval");

        // 开关一步撤销。
        var toggle = new SetConicPropAction(quad, SetConicPropAction.Prop.FuncShowInterval, false);
        Check.True(toggle.HasChange, "区间最值开关应有变化", file: "ElemFuncInterval");
        toggle.Redo(doc);
        Check.True(!quad.FuncShowInterval, "Redo 关闭 FuncShowInterval", file: "ElemFuncInterval");
        toggle.Undo(doc);
        Check.True(quad.FuncShowInterval, "Undo 恢复 FuncShowInterval", file: "ElemFuncInterval");

        // 显式端点被保留，并始终保 x₁ < x₂ − 0.15。
        quad.SetFuncInterval(3.4f, 3.45f);
        ElemFuncInterval.EffectiveInterval(quad, out float cx1, out float cx2);
        Check.True(cx1 < cx2 - 0.149f, $"非法/过窄端点应收敛到最小间距，实际 [{cx1:F2},{cx2:F2}]", file: "ElemFuncInterval");
    }

    private static bool nearNaNB(float v) => float.IsNaN(v);

    [UnitTest]
    internal static void ElemFuncInterval_TrigPanel_Layout_And_Toggles()
    {
        var sine = MakeWave(Tool.Sine, StrokeKind.Sine);
        var cosine = MakeWave(Tool.Cosine, StrokeKind.Cosine);
        var tangent = MakeWave(Tool.Tangent, StrokeKind.Tangent);
        Check.True(UnifiedShapePanel.KindOf(sine) == PilotKind.TrigWave
                   && UnifiedShapePanel.KindOf(cosine) == PilotKind.TrigWave
                   && UnifiedShapePanel.KindOf(tangent) == PilotKind.TrigTangent,
            "KindOf 应识别正弦/余弦=TrigWave、正切=TrigTangent", file: "ElemFuncInterval");
        Check.True(!UnifiedShapePanel.IsElemFuncPilot(PilotKind.TrigWave)
                   && !UnifiedShapePanel.IsElemFuncPilot(PilotKind.TrigTangent),
            "三角函数不属于初等函数下拉面板族", file: "ElemFuncInterval");

        var L = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 700f, MinY = 300f, MaxX = 1100f, MaxY = 500f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigWave, frame, 1f, wide, 0, false, true);
        Check.True(L.ItemCount == 10 && UnifiedShapePanel.FindItem(L, ContextItemId.Axes) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.TrigPeriods) < 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.Demo) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.FuncTransform) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.MoreMath) >= 0,
            $"正弦/余弦面板 = 收起+坐标系+演示+图像变换+更多+分隔+通用4 = 10 且无周期下拉，实际 {L.ItemCount}", file: "ElemFuncInterval");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigWave, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 5 && L.MoreIds[0] == ContextItemId.TrigKeyPoints
                   && L.MoreIds[1] == ContextItemId.FuncFormula
                   && L.MoreIds[2] == ContextItemId.AxesGrid
                   && L.MoreIds[3] == ContextItemId.FuncInterval
                   && L.MoreIds[4] == ContextItemId.FuncTangent
                   && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0,
            "正弦/余弦「更多」= 五点标注/解析式/网格/区间最值/切线", file: "ElemFuncInterval");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigTangent, frame, 1f, wide, 0, false, true);
        Check.True(L.ItemCount == 10 && UnifiedShapePanel.FindItem(L, ContextItemId.Axes) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.Demo) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.FuncTransform) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.TrigPeriods) < 0,
            $"正切面板条目 = 10 且含演示、无周期下拉，实际 {L.ItemCount}", file: "ElemFuncInterval");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigTangent, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 5 && L.MoreIds[0] == ContextItemId.Asymptote
                   && L.MoreIds[1] == ContextItemId.FuncFormula
                   && L.MoreIds[2] == ContextItemId.AxesGrid
                   && L.MoreIds[3] == ContextItemId.FuncInterval
                   && L.MoreIds[4] == ContextItemId.FuncTangent
                   && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0,
            "正切「更多」= 渐近线/解析式/网格/区间最值/切线", file: "ElemFuncInterval");

        Check.Equal("区间最值", UnifiedShapePanel.ToggleLabel(ContextItemId.FuncInterval), file: "ElemFuncInterval");
        Check.Equal("五点标注", UnifiedShapePanel.ToggleLabel(ContextItemId.TrigKeyPoints), file: "ElemFuncInterval");
        Check.True(UnifiedShapePanel.KindOf(ContextItemId.FuncInterval) == ContextItemKind.Toggle
                   && UnifiedShapePanel.KindOf(ContextItemId.TrigKeyPoints) == ContextItemKind.Toggle,
            "新增条目均为开关行", file: "ElemFuncInterval");

        // 五点标注复用 FocusTriangle；正切渐近线复用 ShowAsymptotes（新建默认开）。
        Check.True(!UnifiedShapePanel.IsToggleOn(sine, ContextItemId.TrigKeyPoints), "默认不标五点", file: "ElemFuncInterval");
        sine.SetFocusTriangle(true);
        Check.True(UnifiedShapePanel.IsToggleOn(sine, ContextItemId.TrigKeyPoints), "FocusTriangle 驱动五点标注", file: "ElemFuncInterval");
        Check.True(UnifiedShapePanel.IsToggleOn(tangent, ContextItemId.Asymptote), "正切新建默认开渐近线", file: "ElemFuncInterval");
        var doc = new InkDocument();
        doc.AddStroke(tangent);
        var act = new SetConicPropAction(tangent, SetConicPropAction.Prop.ShowAsymptotes, false);
        act.Redo(doc);
        Check.True(!UnifiedShapePanel.IsToggleOn(tangent, ContextItemId.Asymptote), "ShowAsymptotes=false 开关生效", file: "ElemFuncInterval");
        act.Undo(doc);
        Check.True(UnifiedShapePanel.IsToggleOn(tangent, ContextItemId.Asymptote), "撤销恢复 ShowAsymptotes", file: "ElemFuncInterval");

        // 开关坐标系面板不跳：PanelKeepOutLocal 含轴，卡片矩形不变。
        sine.SetShowAxes(true);
        var keepOn = ConicAuxGeometry.PanelKeepOutLocal(sine);
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigWave, frame, 1f, wide, 0, false, true, keepOut: keepOn);
        var cardOn = L.Card;
        sine.SetShowAxes(false);
        var keepOff = ConicAuxGeometry.PanelKeepOutLocal(sine);
        UnifiedShapePanel.ComputeLayout(L, PilotKind.TrigWave, frame, 1f, wide, 0, false, true, keepOut: keepOff);
        bool sameKeep = Near(keepOn.MinX, keepOff.MinX, 0.05f) && Near(keepOn.MaxX, keepOff.MaxX, 0.05f)
                        && Near(keepOn.MinY, keepOff.MinY, 0.05f) && Near(keepOn.MaxY, keepOff.MaxY, 0.05f);
        Check.True(sameKeep && Near(cardOn.MinX, L.Card.MinX, 0.01f) && Near(cardOn.MinY, L.Card.MinY, 0.01f)
                   && Near(cardOn.MaxX, L.Card.MaxX, 0.01f) && Near(cardOn.MaxY, L.Card.MaxY, 0.01f),
            "正弦开关坐标系：PanelKeepOutLocal 不变、面板卡片不跳", file: "ElemFuncInterval");
        Check.True(!keepOn.IsEmpty, "三角函数 PanelKeepOutLocal 恒含坐标轴范围", file: "ElemFuncInterval");

        // 标准数学系：原点 / 格距 / 轴与网格；开网格追加 Vertex3 格距手柄。
        Check.True(ConicAuxGeometry.OriginLocal(sine) == new Vector2(300f, 1000f), "正弦原点取 Points[0]", file: "ElemFuncInterval");
        Check.True(ConicAuxGeometry.OriginLocal(tangent) == new Vector2(300f, 1000f), "正切原点取 Points[0]", file: "ElemFuncInterval");
        Check.True(Near(ConicAuxGeometry.GridUnitLocal(sine), 40f, 0.1f),
            $"正弦格距取锁定 unit=40，实际 {ConicAuxGeometry.GridUnitLocal(sine):F2}", file: "ElemFuncInterval");
        Check.True(Near(ConicAuxGeometry.GridUnitLocal(tangent), 40f, 0.1f),
            $"正切格距取锁定 unit=40，实际 {ConicAuxGeometry.GridUnitLocal(tangent):F2}", file: "ElemFuncInterval");
        Check.True(ConicAuxGeometry.AxesPolylines(sine).Count == 4, "正弦坐标系轴线 2 轴 + 2 箭头", file: "ElemFuncInterval");
        sine.ShowAxes = true; sine.Grid = true; sine.InvalidateMetrics();
        Check.True(ConicAuxGeometry.AxesGridPolylines(sine).Count > 0, "正弦网格线可生成", file: "ElemFuncInterval");
        Check.True(UnifiedShapePanel.IsToggleOn(sine, ContextItemId.AxesGrid), "坐标系+网格开关为真", file: "ElemFuncInterval");
        var hs = new ShapeHandle[12];
        int n = SelectionHandles.ShapeHandlesOf(sine, hs);
        Check.True(n == 6 && hs[0] == ShapeHandle.FuncParam
                   && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
                   && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom
                   && hs[5] == ShapeHandle.Vertex3,
            $"正弦开坐标系+网格：FuncParam/四轴端/Vertex3 六颗手柄，实际 n={n}", file: "ElemFuncInterval");
        Check.True(Near(SelectionHandles.ShapeHandleLocal(sine, ShapeHandle.AxisRight).X,
                ElemFuncHandles.RangeXHandleLocal(sine).X, 0.01f)
                && Near(SelectionHandles.ShapeHandleLocal(sine, ShapeHandle.AxisRight).Y,
                ConicAuxGeometry.OriginLocal(sine).Y, 0.01f),
            "AxisRight 手柄位置 = 正 x 轴右端（窗口右边界）", file: "ElemFuncInterval");
        Check.True(Near(SelectionHandles.ShapeHandleLocal(sine, ShapeHandle.Vertex3).X,
                ConicAuxGeometry.GridHandleLocal(sine).X, 0.01f),
            "Vertex3 手柄位置 = GridHandleLocal", file: "ElemFuncInterval");
        Check.True(!UnifiedShapePanel.IsToggleOn(MakeWave(Tool.Tangent, StrokeKind.Tangent), ContextItemId.AxesGrid),
            "默认未开网格", file: "ElemFuncInterval");
    }

    [UnitTest]
    internal static void ElemFuncInterval_SerializerV44_RoundTrip_And_V43Fallback()
    {
        var s = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        s.FuncParam = 2f; s.FuncParamB = 1.5f; s.FuncParamC = -0.5f;
        s.FuncShowFormula = true;
        s.FuncShowInterval = true;
        s.FuncIntervalA = 1.25f;
        s.FuncIntervalB = 2.5f;

        var clone = s.Clone();
        Check.True(clone.FuncShowInterval && Near(clone.FuncIntervalA, 1.25f, 1e-4f)
                   && Near(clone.FuncIntervalB, 2.5f, 1e-4f),
            "Clone 应复制 FuncShowInterval / FuncIntervalA/B", file: "ElemFuncInterval");

        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.FuncShowInterval && Near(back.FuncIntervalA, 1.25f, 1e-4f)
                   && Near(back.FuncIntervalB, 2.5f, 1e-4f) && Near(back.FuncParam, 2f, 1e-4f)
                   && Near(back.FuncParamB, 1.5f, 1e-4f) && Near(back.FuncParamC, -0.5f, 1e-4f)
                   && back.FuncShowFormula,
            "v44 区间字段与既有初等函数字段完整往返", file: "InkSerializer");

        var blank = MakeFunc(Tool.Linear, StrokeKind.Linear);
        var blankBack = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { blank }), out _)[0];
        Check.True(!blankBack.FuncShowInterval && float.IsNaN(blankBack.FuncIntervalA)
                   && float.IsNaN(blankBack.FuncIntervalB),
            "v44 默认 false / NaN / NaN 保持往返", file: "InkSerializer");

        // v43 回退：掉末尾 v44(1+4+4=9) + v45(1+4+1=6) + v46(12) + v47(5) = 32 字节并改版本号为 43，模拟 v43 旧文件。
        byte[] v43 = blob.AsSpan(0, blob.Length - 32).ToArray();
        BitConverter.GetBytes(43).CopyTo(v43, 4);
        var old = InkSerializer.LoadStrokes(v43, out _)[0];
        Check.True(Near(2f, old.FuncParam, 1e-4f) && Near(1.5f, old.FuncParamB, 1e-4f)
                   && Near(-0.5f, old.FuncParamC, 1e-4f) && old.FuncShowFormula
                   && !old.FuncShowInterval && float.IsNaN(old.FuncIntervalA) && float.IsNaN(old.FuncIntervalB),
            "v43 旧文件既有字段不错位，区间字段回退 false / NaN / NaN", file: "InkSerializer");
    }
}
