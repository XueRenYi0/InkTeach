// [职责] 初等函数第一批 阶段 2 纯逻辑回归：专属手柄位置/反解/经典吸附、统一面板布局与下拉、演示读数与强制项常驻、同坐标系原点吸附、FuncParam/FuncPointU 一步撤销、四线对比开关与一步撤销。
// [测试] --unittest ElemFuncPanel
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// 初等函数第一批 阶段 2 纯逻辑回归：专属手柄位置/反解/经典吸附、统一面板布局与下拉、
/// 演示读数与强制项常驻、同坐标系原点吸附、FuncParam/FuncPointU 一步撤销。
/// </summary>
internal static class UnitTestsElemFuncPanel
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
    internal static void ElemFunc_Handles_Positions_And_Inverse()
    {
        // ---- 反比例：k 手柄 + 常驻 P，开网格多格距柄 ----
        var r = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        var hs = new ShapeHandle[12];
        int n = SelectionHandles.ShapeHandlesOf(r, hs);
        Check.True(n == 5 && hs[0] == ShapeHandle.FuncParam
                   && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
                   && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom,
            "反比例默认（未开坐标系/面积矩形）发 FuncParam + 四向裁剪手柄，P 不发放", file: "ElemFuncPanel");
        r.FuncShowAreaRect = true;
        r.ShowAxes = true; r.Grid = true; r.InvalidateMetrics();
        n = SelectionHandles.ShapeHandlesOf(r, hs);
        Check.True(n == 7 && hs[0] == ShapeHandle.FuncParam && hs[1] == ShapeHandle.FocusPoint
                   && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom
                   && hs[6] == ShapeHandle.Vertex3,
            "反比例开面积矩形+坐标系+网格：FuncParam/FocusPoint/四轴端/Vertex3", file: "ElemFuncPanel");

        float unit = ElemFuncGeometry.GridUnitLocal(r);
        var hp = SelectionHandles.ShapeHandleLocal(r, ShapeHandle.FuncParam);
        var pm = MathOf(r, hp);
        Check.True(Near(pm.u, MathF.Sqrt(2f), 0.02f) && Near(pm.v, MathF.Sqrt(2f), 0.02f),
            $"反比例 k=2 手柄应在 (√2,√2)，实际 ({pm.u:F2},{pm.v:F2})", file: "ElemFuncPanel");
        Check.Near(2f, ElemFuncHandles.FuncParamFromLocal(r, hp), 0.03f, file: "ElemFuncPanel");

        var hf = SelectionHandles.ShapeHandleLocal(r, ShapeHandle.FocusPoint);
        Check.True(Vector2.Distance(hf, hp) > unit * 0.25f, "默认常驻动点 P 应避开参数手柄不重叠", file: "ElemFuncPanel");
        var fm = MathOf(r, hf);
        Check.True(Near(fm.u * fm.v, 2f, 0.05f), "常驻 P 应落在曲线上（xy=k）", file: "ElemFuncPanel");
        Check.True(Near(ElemFuncHandles.ReciprocalPointUFromLocal(r, LocalOfMath(r, -1.5f, 0f)), -1.5f, 0.01f),
            "反比例 P 反解带分支符号", file: "ElemFuncPanel");
        r.FuncPointU = -2f;
        var fm2 = MathOf(r, SelectionHandles.ShapeHandleLocal(r, ShapeHandle.FocusPoint));
        Check.True(Near(fm2.u, -2f, 0.05f) && Near(fm2.u * fm2.v, 2f, 0.05f),
            $"FuncPointU=-2 时 P 落在左支曲线上 ({fm2.u:F2},{fm2.v:F2})", file: "ElemFuncPanel");

        // 反比例跨象限改 k：第二象限 (u<0,v>0) → k<0；第一象限 → k>0。
        float kNeg = ElemFuncHandles.FuncParamFromLocal(r, LocalOfMath(r, -1.5f, 2f));
        float kPos = ElemFuncHandles.FuncParamFromLocal(r, LocalOfMath(r, 2f, 2f));
        Check.True(Near(kNeg, -3f, 0.01f) && Near(kPos, 4f, 0.01f),
            $"反比例拖动手柄可跨象限改 k：负/正 = {kNeg:F2}/{kPos:F2}", file: "ElemFuncPanel");

        // ---- 指数：默认 (1,a)，a 超框时夹到曲线可见点；拖 v 反解 a，跨 1 平滑 ----
        var e = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        n = SelectionHandles.ShapeHandlesOf(e, hs);
        Check.True(n == 5 && hs[0] == ShapeHandle.FuncParam
                   && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
                   && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom,
            "指数默认也发 FuncParam + 四向裁剪手柄", file: "ElemFuncPanel");
        e.ShowAxes = true; e.Grid = true; e.InvalidateMetrics();
        n = SelectionHandles.ShapeHandlesOf(e, hs);
        Check.True(n == 6 && hs[0] == ShapeHandle.FuncParam && hs[1] == ShapeHandle.AxisRight
                   && hs[2] == ShapeHandle.AxisLeft && hs[3] == ShapeHandle.AxisTop
                   && hs[4] == ShapeHandle.AxisBottom && hs[5] == ShapeHandle.Vertex3,
            "指数开坐标系四轴端 + 网格 Vertex3", file: "ElemFuncPanel");
        var he = ElemFuncHandles.ParamHandleLocal(e);
        var em = MathOf(e, he);
        Check.True(Near(em.u, 1f, 0.01f) && Near(em.v, 2f, 0.01f),
            $"指数默认 a=2 手柄应在 (1,2)，实际 ({em.u:F2},{em.v:F2})", file: "ElemFuncPanel");
        e.FuncParam = 10f;
        var he10 = ElemFuncHandles.ParamHandleLocal(e);
        var e10m = MathOf(e, he10);
        Check.True(e10m.u <= 3.51f && e10m.v <= 3.51f && Near(e10m.v, MathF.Pow(10f, e10m.u), 0.15f),
            $"指数 a=10 手柄应夹到可见曲线上 ({e10m.u:F2},{e10m.v:F2})", file: "ElemFuncPanel");
        float baseFromV = ElemFuncHandles.FuncParamFromLocal(e, LocalOfMath(e, 1f, 2.5f));
        Check.Near(2.5f, baseFromV, 0.01f, file: "ElemFuncPanel");
        float below = ElemFuncHandles.FuncParamFromLocal(e, LocalOfMath(e, 1f, 0.99f));
        float above = ElemFuncHandles.FuncParamFromLocal(e, LocalOfMath(e, 1f, 1.01f));
        Check.True(below <= 0.9201f && above >= 1.0799f && float.IsFinite(below + above),
            $"指数底数跨 1 应落回递减/递增两侧：{below:F2}/{above:F2}", file: "ElemFuncPanel");

        // ---- 对数：默认 (a,1)；拖 u 反解 a；同样跨 1 ----
        var l = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        l.ShowAxes = true; l.InvalidateMetrics();
        n = SelectionHandles.ShapeHandlesOf(l, hs);
        Check.True(n == 5 && hs[0] == ShapeHandle.FuncParam
                   && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
                   && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom,
            "对数开坐标系手柄 = FuncParam + 四轴端", file: "ElemFuncPanel");
        var hl = ElemFuncHandles.ParamHandleLocal(l);
        var lm = MathOf(l, hl);
        Check.True(Near(lm.u, 2f, 0.01f) && Near(lm.v, 1f, 0.01f),
            $"对数默认 a=2 手柄应在 (2,1)，实际 ({lm.u:F2},{lm.v:F2})", file: "ElemFuncPanel");
        Check.Near(4f, ElemFuncHandles.FuncParamFromLocal(l, LocalOfMath(l, 4f, 1f)), 0.01f, file: "ElemFuncPanel");
        float logBelow = ElemFuncHandles.FuncParamFromLocal(l, LocalOfMath(l, 0.99f, 1f));
        float logAbove = ElemFuncHandles.FuncParamFromLocal(l, LocalOfMath(l, 1.01f, 1f));
        Check.True(logBelow <= 0.9201f && logAbove >= 1.0799f,
            $"对数底数跨 1：{logBelow:F2}/{logAbove:F2}", file: "ElemFuncPanel");
        l.FuncParam = 10f;
        var l10 = MathOf(l, ElemFuncHandles.ParamHandleLocal(l));
        Check.True(l10.u <= 3.51f && l10.v <= 3.51f && Near(l10.u, MathF.Pow(10f, l10.v), 0.2f),
            $"对数 a=10 手柄应夹到可见曲线上 ({l10.u:F2},{l10.v:F2})", file: "ElemFuncPanel");
    }

    [UnitTest]
    internal static void ElemFunc_PowerHandle_Readout_AndHit()
    {
        // ---- 幂函数：第一象限 u>1.15；拖 (u,v) 反解 α，近经典档轻吸附 ----
        var pw = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        var hs = new ShapeHandle[12];
        pw.ShowAxes = true; pw.InvalidateMetrics();
        int n = SelectionHandles.ShapeHandlesOf(pw, hs);
        Check.True(n == 5 && hs[0] == ShapeHandle.FuncParam
                   && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
                   && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom,
            "幂函数开坐标系手柄 = FuncParam + 四轴端", file: "ElemFuncPanel");
        var hw = ElemFuncHandles.ParamHandleLocal(pw);
        var pmw = MathOf(pw, hw);
        Check.True(pmw.u > 1.15f && pmw.u <= 3.51f && pmw.v <= 3.51f
                   && Near(pmw.v, MathF.Pow(pmw.u, 2f), 0.08f),
            $"幂函数默认 α=2 手柄在可见曲线上且 u>1.15：({pmw.u:F2},{pmw.v:F2})", file: "ElemFuncPanel");
        pw.FuncParam = 3f;
        var pw3 = MathOf(pw, ElemFuncHandles.ParamHandleLocal(pw));
        Check.True(pw3.u > 1.15f && pw3.v <= 3.51f, $"幂函数 α=3 手柄 u>1.15：({pw3.u:F2},{pw3.v:F2})", file: "ElemFuncPanel");
        pw.FuncParam = -1f;
        var pwn = MathOf(pw, ElemFuncHandles.ParamHandleLocal(pw));
        Check.True(Near(pwn.u, 2f, 0.02f) && Near(pwn.v, 0.5f, 0.03f),
            $"幂函数 α=-1 手柄在 (2,0.5)：({pwn.u:F2},{pwn.v:F2})", file: "ElemFuncPanel");

        float snapHalf = ElemFuncHandles.FuncParamFromLocal(pw, LocalOfMath(pw, 2f, MathF.Sqrt(2f)));
        float snapThird = ElemFuncHandles.FuncParamFromLocal(pw, LocalOfMath(pw, 2f, MathF.Pow(2f, 1f / 3f)));
        float noSnap = ElemFuncHandles.FuncParamFromLocal(pw, LocalOfMath(pw, 2f, 1.1f));
        Check.True(Near(snapHalf, 0.5f, 0.0005f) && Near(snapThird, 1f / 3f, 0.0005f),
            $"幂函数经典档轻吸附：1/2→{snapHalf:F3}，1/3→{snapThird:F3}", file: "ElemFuncPanel");
        Check.True(Near(noSnap, MathF.Log(1.1f) / MathF.Log(2f), 0.002f),
            $"幂函数非经典附近不吸附：{noSnap:F3}", file: "ElemFuncPanel");
        Check.Equal("k = 2.0", ElemFuncHandles.FormatParamReadout(StrokeKind.Reciprocal, 2f), file: "ElemFuncPanel");
        Check.Equal("a = e", ElemFuncHandles.FormatParamReadout(StrokeKind.Exponential, MathF.E), file: "ElemFuncPanel");
        Check.Equal("a = 2", ElemFuncHandles.FormatParamReadout(StrokeKind.Logarithmic, 2f), file: "ElemFuncPanel");
        Check.Equal("α = 1/2", ElemFuncHandles.FormatParamReadout(StrokeKind.PowerFunc, 0.5f), file: "ElemFuncPanel");
        Check.Equal("α = 1/3", ElemFuncHandles.FormatParamReadout(StrokeKind.PowerFunc, 1f / 3f), file: "ElemFuncPanel");
        Check.Equal("α = -1", ElemFuncHandles.FormatParamReadout(StrokeKind.PowerFunc, -1f), file: "ElemFuncPanel");
        Check.Equal("α = 2", ElemFuncHandles.FormatParamReadout(StrokeKind.PowerFunc, 2f), file: "ElemFuncPanel");
        Check.Equal("α = 0.75", ElemFuncHandles.FormatParamReadout(StrokeKind.PowerFunc, 0.75f), file: "ElemFuncPanel");
        Check.True(SelectionHandles.HitTest(
            SelectionHandles.ShapeHandleCanvasPosition(pw, ShapeHandle.FuncParam).X,
            SelectionHandles.ShapeHandleCanvasPosition(pw, ShapeHandle.FuncParam).Y,
            new[] { pw }, SelectionHandles.FrameOf(new[] { pw }), 1f) == SelHandle.FuncParam,
            "FuncParam 手柄能被最近者优先命中", file: "ElemFuncPanel");
    }

    [UnitTest]
    internal static void ElemFunc_PanelLayout_Dropdown_Forced_Toggle()
    {
        Check.True(UnifiedShapePanel.KindOf(MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal)) == PilotKind.Reciprocal
                   && UnifiedShapePanel.KindOf(MakeFunc(Tool.Exponential, StrokeKind.Exponential)) == PilotKind.Exponential
                   && UnifiedShapePanel.KindOf(MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic)) == PilotKind.Logarithmic
                   && UnifiedShapePanel.KindOf(MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc)) == PilotKind.PowerFunc,
            "KindOf 应识别 4 类初等函数", file: "ElemFuncPanel");
        Check.Equal(8, ContextPanelLayout.MaxDropdownRows, file: "ElemFuncPanel");

        var L = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 700f, MinY = 300f, MaxX = 1100f, MaxY = 500f };

        UnifiedShapePanel.ComputeLayout(L, PilotKind.Reciprocal, frame, 1f, wide, 0, false, true);
        Check.True(L.ItemCount == 10 && UnifiedShapePanel.FindItem(L, ContextItemId.Axes) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.Demo) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.FuncTransform) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.MoreMath) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.FuncBasePreset) < 0,
            $"反比例面板条目：收起+坐标系+演示+图像变换+更多+分隔+通用 4 = 10（实际 {L.ItemCount}）", file: "ElemFuncPanel");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Reciprocal, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 6 && L.MoreIds[0] == ContextItemId.FuncAreaRect
                   && L.MoreIds[1] == ContextItemId.Asymptote
                   && L.MoreIds[2] == ContextItemId.FuncFormula
                   && L.MoreIds[3] == ContextItemId.AxesGrid
                   && L.MoreIds[4] == ContextItemId.FuncInterval
                   && L.MoreIds[5] == ContextItemId.FuncTangent
                   && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0,
            "反比例溢出 6 行：面积矩形 / 渐近线 / 解析式 / 网格 / 区间最值 / 切线", file: "ElemFuncPanel");

        foreach (var kind in new[] { PilotKind.Exponential, PilotKind.Logarithmic })
        {
            UnifiedShapePanel.ComputeLayout(L, kind, frame, 1f, wide, 0, false, true);
            Check.True(L.ItemCount == 11 && UnifiedShapePanel.FindItem(L, ContextItemId.FuncBasePreset) >= 0
                       && UnifiedShapePanel.FindItem(L, ContextItemId.Demo) >= 0
                       && UnifiedShapePanel.FindItem(L, ContextItemId.FuncTransform) >= 0,
                $"{kind} 主面板含底数下拉 + 演示 + 图像变换（{L.ItemCount} 条）", file: "ElemFuncPanel");
            UnifiedShapePanel.ComputeLayout(L, kind, frame, 1f, wide, 0, false, true, moreOpen: true);
            Check.True(L.MoreCount == 7 && L.MoreIds[0] == ContextItemId.FuncInverse
                       && L.MoreIds[1] == ContextItemId.FuncFourCompare
                       && L.MoreIds[2] == ContextItemId.Asymptote
                       && L.MoreIds[3] == ContextItemId.FuncFormula
                       && L.MoreIds[4] == ContextItemId.AxesGrid
                       && L.MoreIds[5] == ContextItemId.FuncInterval
                       && L.MoreIds[6] == ContextItemId.FuncTangent
                       && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0,
                $"{kind} 溢出 7 行：反函数镜像 / 四线对比 / 渐近线 / 解析式 / 网格 / 区间最值 / 切线", file: "ElemFuncPanel");
            UnifiedShapePanel.ComputeLayout(L, kind, frame, 1f, wide, 0, true, true);
            Check.True(L.DropdownCount == 5 && L.DropdownRows[4].MaxY <= L.DropdownPopup.MaxY + 0.01f,
                $"{kind} 底数下拉 5 行", file: "ElemFuncPanel");
            var last = L.DropdownRows[4];
            var hd = UnifiedShapePanel.HitTest(L, (last.MinX + last.MaxX) * 0.5f, (last.MinY + last.MaxY) * 0.5f);
            Check.True(hd.Kind == ContextHitKind.DropdownRow && hd.Row == 4, "底数下拉行命中", file: "ElemFuncPanel");
        }

        UnifiedShapePanel.ComputeLayout(L, PilotKind.PowerFunc, frame, 1f, wide, 0, false, true);
        Check.True(L.ItemCount == 11 && UnifiedShapePanel.FindItem(L, ContextItemId.FuncPowerPreset) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.Demo) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.FuncTransform) >= 0,
            $"幂函数主面板含档位下拉 + 演示 + 图像变换（{L.ItemCount} 条）", file: "ElemFuncPanel");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.PowerFunc, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 6 && L.MoreIds[0] == ContextItemId.FuncFourCompare
                   && L.MoreIds[1] == ContextItemId.Asymptote
                   && L.MoreIds[2] == ContextItemId.FuncFormula && L.MoreIds[3] == ContextItemId.AxesGrid
                   && L.MoreIds[4] == ContextItemId.FuncInterval && L.MoreIds[5] == ContextItemId.FuncTangent
                   && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0,
            "幂函数溢出 6 行：五线对比 / 渐近线 / 解析式 / 网格 / 区间最值 / 切线", file: "ElemFuncPanel");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.PowerFunc, frame, 1f, wide, 0, true, true);
        Check.True(L.DropdownCount == 8 && L.DropdownCount <= ContextPanelLayout.MaxDropdownRows,
            $"幂函数经典 8 档下拉全部容下（{L.DropdownCount}）", file: "ElemFuncPanel");
        var r7 = L.DropdownRows[7];
        var h7 = UnifiedShapePanel.HitTest(L, (r7.MinX + r7.MaxX) * 0.5f, (r7.MinY + r7.MaxY) * 0.5f);
        Check.True(h7.Kind == ContextHitKind.DropdownRow && h7.Row == 7, "第 8 档下拉行命中", file: "ElemFuncPanel");
        Check.True(UnifiedShapePanel.DropdownOptionLabel(PilotKind.PowerFunc, 0) == "α = 3"
                   && UnifiedShapePanel.DropdownOptionLabel(PilotKind.PowerFunc, 7) == "α = -2"
                   && UnifiedShapePanel.DropdownOptionLabel(PilotKind.Exponential, 0) == "a = 2"
                   && UnifiedShapePanel.DropdownOptionLabel(PilotKind.Exponential, 2) == "a = e",
            "预设下拉文案顺序", file: "ElemFuncPanel");
        Check.True(UnifiedShapePanel.DropdownOptionValue(PilotKind.PowerFunc, 0) == 3f
                   && Near(UnifiedShapePanel.DropdownOptionValue(PilotKind.Exponential, 2), MathF.E, 1e-4f),
            "预设下拉参数值", file: "ElemFuncPanel");
        // 预设顺序 3,2,1,1/2,1/3,-1/2,-1,-2：默认 α=2 是索引 1；α=-1 是索引 6。
        var pDefault = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        Check.Equal(1, UnifiedShapePanel.DropdownOpenIndex(pDefault, ContextItemId.FuncPowerPreset), file: "ElemFuncPanel");
        pDefault.FuncParam = -1f;
        Check.Equal(6, UnifiedShapePanel.DropdownOpenIndex(pDefault, ContextItemId.FuncPowerPreset), file: "ElemFuncPanel");
        var eDefault = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        Check.Equal(0, UnifiedShapePanel.DropdownOpenIndex(eDefault, ContextItemId.FuncBasePreset), file: "ElemFuncPanel");
    }

    [UnitTest]
    internal static void ElemFunc_PanelForced_ToggleAndStable()
    {
        var L = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 700f, MinY = 300f, MaxX = 1100f, MaxY = 500f };

        // 开关坐标系面板不跳：PanelKeepOutLocal 恒含坐标轴，卡片矩形不变。
        var ax = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        ax.ShowAxes = true; ax.InvalidateMetrics();
        var keepOn = ConicAuxGeometry.PanelKeepOutLocal(ax);
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Exponential, frame, 1f, wide, 0, false, true,
            keepOut: keepOn);
        var cardOn = L.Card;
        ax.SetShowAxes(false);
        var keepOff = ConicAuxGeometry.PanelKeepOutLocal(ax);
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Exponential, frame, 1f, wide, 0, false, true,
            keepOut: keepOff);
        bool sameKeep = Near(keepOn.MinX, keepOff.MinX, 0.05f) && Near(keepOn.MaxX, keepOff.MaxX, 0.05f)
                        && Near(keepOn.MinY, keepOff.MinY, 0.05f) && Near(keepOn.MaxY, keepOff.MaxY, 0.05f);
        Check.True(sameKeep && Near(cardOn.MinX, L.Card.MinX, 0.01f) && Near(cardOn.MinY, L.Card.MinY, 0.01f)
                   && Near(cardOn.MaxX, L.Card.MaxX, 0.01f) && Near(cardOn.MaxY, L.Card.MaxY, 0.01f),
            "开关坐标系：PanelKeepOutLocal 不变、面板卡片原地不动", file: "ElemFuncPanel");

        // 演示不再强制点亮初等函数辅助项：反比例面积矩形 / 指数反函数镜像都只按自身常驻开关显示。
        var doc = new InkDocument();
        var r = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        doc.AddStroke(r);
        r.ConicDemoOn = true;
        Check.True(!UnifiedShapePanel.IsForcedOnByDemo(r, ContextItemId.FuncAreaRect)
                   && !UnifiedShapePanel.DisplayOn(r, ContextItemId.FuncAreaRect)
                   && !UnifiedShapePanel.IsToggleOn(r, ContextItemId.FuncAreaRect)
                   && UnifiedShapePanel.ForcedSuffix(r, ContextItemId.FuncAreaRect) == ""
                   && !UnifiedShapePanel.IsForcedOnByDemo(r, ContextItemId.FuncFormula),
            "反比例演示不强制面积矩形（仅「⌄更多」独立常驻开关），解析式同样不强制", file: "ElemFuncPanel");
        var pin = new SetConicPropAction(r, SetConicPropAction.Prop.FuncShowAreaRect, true);
        Check.True(pin.HasChange, "面积矩形开关应有变化", file: "ElemFuncPanel");
        pin.Redo(doc);
        Check.True(r.FuncShowAreaRect && r.ConicDemoOn && UnifiedShapePanel.IsToggleOn(r, ContextItemId.FuncAreaRect)
                   && UnifiedShapePanel.DisplayOn(r, ContextItemId.FuncAreaRect),
            "演示中点面积矩形：静态常驻开、按开关点亮、演示不退出", file: "ElemFuncPanel");
        pin.Undo(doc);
        Check.True(!r.FuncShowAreaRect, "撤销后静态面积矩形恢复关", file: "ElemFuncPanel");

        var e = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        e.ConicDemoOn = true;
        Check.True(!UnifiedShapePanel.IsForcedOnByDemo(e, ContextItemId.FuncInverse)
                   && !UnifiedShapePanel.DisplayOn(e, ContextItemId.FuncInverse)
                   && !UnifiedShapePanel.IsForcedOnByDemo(e, ContextItemId.FuncAreaRect)
                   && !UnifiedShapePanel.IsForcedOnByDemo(e, ContextItemId.FuncFormula),
            "指数演示不再强制反函数镜像（独立常驻开关）", file: "ElemFuncPanel");
        doc.AddStroke(e);
        var pinInv = new SetConicPropAction(e, SetConicPropAction.Prop.FuncShowInverse, true);
        pinInv.Redo(doc);
        Check.True(e.FuncShowInverse && e.ConicDemoOn, "反函数镜像可点成常驻", file: "ElemFuncPanel");
        pinInv.Undo(doc);
        Check.True(!e.FuncShowInverse, "撤销反函数镜像", file: "ElemFuncPanel");
    }

    [UnitTest]
    internal static void ElemFunc_Demo_Readout_And_ForcedBounds()
    {
        // ---- 反比例演示：统一描点作图口径（双曲线两支，读数与样本就绪） ----
        var r = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        int rev0 = r.Revision;
        ElemFuncDemo.Enter(r);
        Check.True(r.ConicDemoOn && r.ConicDemoPlaying && r.Revision > rev0,
            "反比例进演示：运行态开、Revision 抬升", file: "ElemFuncPanel");
        Check.Equal("描点作图：双曲线两支", ElemFuncDemo.Readout(r), file: "ElemFuncPanel");
        var rs = ElemFuncDemo.PlotSamplePoints(r);
        var rbox = ElemFuncGeometry.BoxLocal(r);
        Check.True(rs.Count >= 4 && rs.Exists(x => x.U > 0f) && rs.Exists(x => x.U < 0f),
            $"反比例描点应覆盖左右两支，实际 {rs.Count}", file: "ElemFuncPanel");
        foreach (var sm in rs)
        {
            var (u, v) = MathOf(r, sm.Local);
            Check.True(MathF.Abs(u * v - 2f) < 0.05f * MathF.Max(1f, MathF.Abs(v))
                       && sm.Local.X >= rbox.MinX - 0.01f && sm.Local.X <= rbox.MaxX + 0.01f
                       && sm.Local.Y >= rbox.MinY - 0.01f && sm.Local.Y <= rbox.MaxY + 0.01f,
                $"反比例样本应在框内且满足 xy=k：({sm.U:F2},{sm.V:F2})", file: "ElemFuncPanel");
        }
        float raw0 = r.ConicDemoParam;
        ElemFuncDemo.Advance(r, 0.5f);
        Check.True(r.ConicDemoParam > raw0
                   && ElemFuncDemo.PlotPhase(ElemFuncDemo.PlotProgress(r)) == 1,
            "反比例演示自动推进：统一描点进度从 0 向前走", file: "ElemFuncPanel");

        var rn = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        rn.FuncParam = -2f;
        ElemFuncDemo.Enter(rn);
        var rns = ElemFuncDemo.PlotSamplePoints(rn);
        Check.True(rns.Count >= 4 && rns.Exists(x => x.U > 0f && x.V < 0f)
                   && rns.Exists(x => x.U < 0f && x.V > 0f),
            $"k<0 反比例样本仍在第二/四象限两支上（{rns.Count} 点）", file: "ElemFuncPanel");
        int revExit = rn.Revision;
        ElemFuncDemo.Exit(rn);
        Check.True(!rn.ConicDemoOn && !rn.ConicDemoPlaying && rn.Revision > revExit,
            "退出演示：运行态关、Revision 抬升", file: "ElemFuncPanel");

        // ---- 指数 / 对数演示：描点作图读数（过定点），不再强制反函数镜像 ----
        var e = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        ElemFuncDemo.Enter(e);
        Check.Equal("描点作图：过定点 (0, 1)", ElemFuncDemo.Readout(e), file: "ElemFuncPanel");
        var ep = MathOf(e, ElemFuncDemo.PointLocal(e));
        var epi = MathOf(e, ElemFuncDemo.InversePointLocal(e));
        Check.True(Near(ep.v, MathF.Pow(2f, ep.u), 0.05f)
                   && Near(epi.u, ep.v, 0.01f) && Near(epi.v, ep.u, 0.01f),
            $"指数演示对称点对：P=({ep.u:F2},{ep.v:F2}) P′=({epi.u:F2},{epi.v:F2})", file: "ElemFuncPanel");
        ElemFuncDemo.Advance(e, 0.4f);
        var ep2 = MathOf(e, ElemFuncDemo.PointLocal(e));
        Check.True(Vector2.Distance(new Vector2(ep.u, ep.v), new Vector2(ep2.u, ep2.v)) > 0.05f
                   && Near(ep2.v, MathF.Pow(2f, ep2.u), 0.05f),
            "指数演示自动推进且仍在曲线上", file: "ElemFuncPanel");

        var l = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        ElemFuncDemo.Enter(l);
        Check.Equal("描点作图：过定点 (1, 0)", ElemFuncDemo.Readout(l), file: "ElemFuncPanel");
        var lp = MathOf(l, ElemFuncDemo.PointLocal(l));
        var lpi = MathOf(l, ElemFuncDemo.InversePointLocal(l));
        Check.True(Near(lp.u, MathF.Pow(2f, lp.v), 0.05f)
                   && Near(lpi.u, lp.v, 0.01f) && Near(lpi.v, lp.u, 0.01f),
            $"对数演示对称点对：P=({lp.u:F2},{lp.v:F2}) P′=({lpi.u:F2},{lpi.v:F2})", file: "ElemFuncPanel");

        // ---- 演示不再强制点亮任何初等函数辅助几何：未开面积矩形时 AuxLocalBounds 为空 ----
        var rAux = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        rAux.FuncShowAreaRect = false;
        var beforeAux = rAux.AuxLocalBounds();
        Check.True(beforeAux.IsEmpty, "反比例未开面积矩形时无辅助外接", file: "ElemFuncPanel");
        rAux.ConicDemoOn = true;
        rAux.InvalidateMetrics();
        var demoAux = rAux.AuxLocalBounds();
        Check.True(demoAux.IsEmpty, "反比例演示不再强制面积矩形：未开开关时 AuxLocalBounds 仍为空", file: "ElemFuncPanel");
        rAux.SetFuncShowAreaRect(true);
        rAux.InvalidateMetrics();
        var afterAux = rAux.AuxLocalBounds();
        foreach (var q in ElemFuncGeometry.ReciprocalAreaRectLocal(rAux))
            Check.True(afterAux.Contains(q.X, q.Y), "开启面积矩形后矩形应计入 AuxLocalBounds", file: "ElemFuncPanel");

        var eAux = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        eAux.FuncShowInverse = false;
        eAux.ConicDemoOn = true;
        eAux.InvalidateMetrics();
        var eAuxBounds = eAux.AuxLocalBounds();
        Check.True(ElemFuncGeometry.TryDiagonalLocal(eAux, out var da, out var db)
                   && !eAuxBounds.Inflate(0.01f).Contains(da.X, da.Y)
                   && !eAuxBounds.Inflate(0.01f).Contains(db.X, db.Y),
            "演示不再强制反函数镜像：未开开关时 y=x 不计入 AuxLocalBounds", file: "ElemFuncPanel");
        eAux.SetFuncShowInverse(true);
        eAux.InvalidateMetrics();
        var eAuxOn = eAux.AuxLocalBounds();
        var invBranch = ElemFuncGeometry.InversePolylines(eAux);
        Check.True(eAuxOn.Inflate(0.01f).Contains(da.X, da.Y)
                   && eAuxOn.Inflate(0.01f).Contains(db.X, db.Y)
                   && invBranch.Count >= 1 && invBranch[0].Count >= 2
                   && eAuxOn.Inflate(0.01f).Contains(invBranch[0][0].X, invBranch[0][0].Y),
            "开启反函数镜像常驻开关后 y=x 与镜像应计入 AuxLocalBounds", file: "ElemFuncPanel");
    }

    [UnitTest]
    internal static void ElemFunc_OriginSnap_And_FuncUndo()
    {
        var doc = new InkDocument();
        var target = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        target.ShowAxes = true;
        doc.AddStroke(target);
        float unit = ElemFuncGeometry.GridUnitLocal(target);

        bool hit = ShapeAnchorSnap.TrySnapElemFuncOrigin(doc, null, new Vector2(112f, 105f), 16f,
            out var snapped, out float matched);
        Check.True(hit && Near(snapped.X, 100f, 0.01f) && Near(snapped.Y, 100f, 0.01f),
            $"命中函数原点：({snapped.X:F1},{snapped.Y:F1})", file: "ElemFuncPanel");
        Check.Near(unit, matched, 0.05f, file: "ElemFuncPanel");
        Check.True(!ShapeAnchorSnap.TrySnapElemFuncOrigin(doc, null, new Vector2(117f, 100f), 16f, out _, out _),
            "距离超过阈值不吸附", file: "ElemFuncPanel");
        Check.True(!ShapeAnchorSnap.TrySnapElemFuncOrigin(doc, target, new Vector2(101f, 101f), 16f, out _, out _),
            "排除自身对象", file: "ElemFuncPanel");

        var coord = new Stroke { Tool = Tool.Coordinate, Kind = StrokeKind.Coordinate, Width = 2f };
        coord.AddPoint(500f, 400f, 1f, 0);
        coord.SetAxisBox(500f, 400f, 600f, 500f);
        doc.AddStroke(coord);
        bool hitCoord = ShapeAnchorSnap.TrySnapElemFuncOrigin(doc, null, new Vector2(510f, 405f), 16f,
            out var snapCoord, out float coordUnit);
        Check.True(hitCoord && Near(snapCoord.X, 500f, 0.01f) && Near(snapCoord.Y, 400f, 0.01f)
                   && Near(coordUnit, 50f, 0.05f),
            $"坐标系原点与格距可吸附：({snapCoord.X:F1},{snapCoord.Y:F1}) step={coordUnit:F1}", file: "ElemFuncPanel");

        // 圆锥曲线原点也能作为吸附目标。
        var conic = new Stroke { Tool = Tool.ConicEllipse, Kind = StrokeKind.ConicEllipse, Width = 2f };
        conic.AddPoint(800f, 600f, 1f, 0);
        conic.SetEnd(920f, 680f);
        doc.AddStroke(conic);
        bool hitConic = ShapeAnchorSnap.TrySnapElemFuncOrigin(doc, null, new Vector2(795f, 604f), 16f,
            out var snapConic, out float conicUnit);
        Check.True(hitConic && Near(snapConic.X, 800f, 0.01f) && Near(snapConic.Y, 600f, 0.01f)
                   && Near(conicUnit, 120f, 0.05f),
            $"圆锥曲线原点与参考格距可吸附：({snapConic.X:F1},{snapConic.Y:F1}) unit={conicUnit:F1}", file: "ElemFuncPanel");

        // 最近目标优先：第一个在 100（距离 18 超阈值），第二个在 130（距离 12 命中）。
        var nearB = new InkDocument();
        nearB.AddStroke(target);
        var second = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        second.SetPoints(new[] { new Vector2(130f, 100f), new Vector2(220f, 190f) });
        nearB.AddStroke(second);
        bool nearHit = ShapeAnchorSnap.TrySnapElemFuncOrigin(nearB, null, new Vector2(118f, 100f), 16f,
            out var nearSnap, out _);
        Check.True(nearHit && Near(nearSnap.X, 130f, 0.01f), "命中阈值内最近目标", file: "ElemFuncPanel");

        // FuncParam / FuncPointU 一步撤销（旧值 NaN 也能恢复）。
        var f = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        var doc2 = new InkDocument();
        doc2.AddStroke(f);
        doc2.ClearHistory();
        bool applied = doc2.ApplyGeometry(f, ConicAuxGeometry.CopyPoints(f), null, null, null, 3.5f, 0.75f);
        Check.True(applied && Near(f.FuncParam, 3.5f, 1e-4f) && Near(f.FuncPointU, 0.75f, 1e-4f)
                   && doc2.UndoDepth == 1,
            "ApplyGeometry 写回 FuncParam / FuncPointU 且一步撤销", file: "ElemFuncPanel");
        doc2.Undo();
        Check.True(float.IsNaN(f.FuncParam) && float.IsNaN(f.FuncPointU) && doc2.UndoDepth == 0,
            "撤销恢复 NaN 默认参数", file: "ElemFuncPanel");
        Check.True(float.IsNaN(f.FuncUnitLocal), "撤销后未锁定的 FuncUnitLocal 仍为 NaN", file: "ElemFuncPanel");
    }

    [UnitTest]
    internal static void ElemFunc_RangeHandles_And_UnitLock_Undo()
    {
        var r = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        r.FuncParam = 2f;
        r.ShowAxes = true; r.InvalidateMetrics();
        float unit0 = ElemFuncGeometry.GridUnitLocal(r);
        var o = ElemFuncGeometry.OriginLocal(r);
        var hs = new ShapeHandle[12];

        // X/Y 范围手柄位置：正 x 轴与右边界交点 / 正 y 轴与上边界交点。
        var hx = SelectionHandles.ShapeHandleLocal(r, ShapeHandle.AxisRight);
        var hy = SelectionHandles.ShapeHandleLocal(r, ShapeHandle.AxisTop);
        Check.True(Near(hx.X, o.X + 90f, 0.01f) && Near(hx.Y, o.Y, 0.01f),
            $"X 范围手柄应在正 x 轴与右边界交点，实际 ({hx.X:F1},{hx.Y:F1})", file: "ElemFuncPanel");
        Check.True(Near(hy.X, o.X, 0.01f) && Near(hy.Y, o.Y - 90f, 0.01f),
            $"Y 范围手柄应在正 y 轴与上边界交点，实际 ({hy.X:F1},{hy.Y:F1})", file: "ElemFuncPanel");

        // 初等函数开坐标系发四轴端（+x/-x/+y/-y）。
        foreach (var kind in new[]
                 {
                     StrokeKind.Exponential, StrokeKind.Logarithmic, StrokeKind.PowerFunc,
                 })
        {
            var s = MakeFunc(Tool.Exponential, kind);
            s.ShowAxes = true; s.InvalidateMetrics();
            int n = SelectionHandles.ShapeHandlesOf(s, hs);
            Check.True(n == 5 && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
                       && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom,
                $"{kind} 应含四轴端", file: "ElemFuncPanel");
        }

        // 拖动反解：半宽夹到 [max(4, unit*1.2), unit*20]；外拉 2 倍保持另一半宽。
        var c2x = ElemFuncHandles.RangeResizeCorner(r, new Vector2(o.X + 180f, o.Y), true, unit0);
        Check.True(Near(c2x.X, o.X + 180f, 0.01f) && Near(c2x.Y, o.Y - 90f, 0.01f),
            $"AxisRight 外拉 2 倍反解 corner={c2x}", file: "ElemFuncPanel");
        var cMin = ElemFuncHandles.RangeResizeCorner(r, new Vector2(o.X, o.Y), true, unit0);
        var cMax = ElemFuncHandles.RangeResizeCorner(r, new Vector2(o.X + 99999f, o.Y), true, unit0);
        float minHalf = MathF.Max(ElemFuncGeometry.MinHalfLocal, unit0 * ElemFuncHandles.RangeMinUnits);
        float maxHalf = unit0 * ElemFuncHandles.RangeMaxUnits;
        Check.True(Near(cMin.X - o.X, minHalf, 0.01f) && Near(cMax.X - o.X, maxHalf, 0.01f),
            $"范围夹取 [{minHalf:F2}, {maxHalf:F2}]，实际 [{cMin.X - o.X:F2}, {cMax.X - o.X:F2}]",
            file: "ElemFuncPanel");

        // 应用 AxisRight：参数不变、格距锁定、maxU 翻倍、最远采样到达新边界；一步撤销完整还原。
        var doc = new InkDocument();
        doc.AddStroke(r);
        doc.ClearHistory();
        var ptsX = ConicAuxGeometry.CopyPoints(r);
        ptsX[1] = c2x;
        bool okX = doc.ApplyGeometry(r, ptsX, null, null, null, null, null, unit0);
        ElemFuncGeometry.LocalFrame(r, out _, out float ux, out float maxUx, out float maxVx);
        var farX = float.MinValue;
        foreach (var b in ElemFuncGeometry.MainPolylines(r))
            foreach (var p in b) farX = MathF.Max(farX, p.X);
        Check.True(okX && doc.UndoDepth == 1 && Near(2f, r.FuncParam, 1e-4f)
                   && Near(unit0, r.FuncUnitLocal, 0.001f) && Near(unit0, ux, 0.001f)
                   && Near(7f, maxUx, 0.02f) && Near(3.5f, maxVx, 0.02f)
                   && Near(o.X + 180f, farX, 0.2f),
            $"AxisRight 外拉 2 倍：k={r.FuncParam} unit={r.FuncUnitLocal:F2}/{unit0:F2} "
            + $"maxU={maxUx:F2} maxV={maxVx:F2} farX={farX:F1}/{o.X + 180f:F1} undo={doc.UndoDepth}",
            file: "ElemFuncPanel");
        Check.Equal("+x = 7.0", ElemFuncHandles.FormatRangeReadout(true, maxUx),
            file: "ElemFuncPanel");
        doc.Undo();
        ElemFuncGeometry.LocalFrame(r, out _, out _, out float maxUBack, out float maxVBack);
        Check.True(float.IsNaN(r.FuncUnitLocal) && Near(3.5f, maxUBack, 0.02f)
                   && Near(3.5f, maxVBack, 0.02f)
                   && Near(r.Points[1].X, o.X + 90f, 0.01f) && Near(r.Points[1].Y, o.Y + 90f, 0.01f)
                   && doc.UndoDepth == 0,
            "撤销 AxisRight 拖动恢复点表 / 自动格距 / 视野", file: "ElemFuncPanel");

        // 应用 AxisTop：maxV 翻倍、maxU 与单位格距不变、最上方采样到新边界；一步撤销恢复。
        var ptsY = ConicAuxGeometry.CopyPoints(r);
        ptsY[1] = ElemFuncHandles.RangeResizeCorner(r, new Vector2(o.X, o.Y - 180f), false, unit0);
        bool okY = doc.ApplyGeometry(r, ptsY, null, null, null, null, null, unit0);
        ElemFuncGeometry.LocalFrame(r, out _, out float uy, out float maxUy, out float maxVy);
        var farTop = float.MaxValue;
        foreach (var b in ElemFuncGeometry.MainPolylines(r))
            foreach (var p in b) farTop = MathF.Min(farTop, p.Y);
        Check.True(okY && Near(2f, r.FuncParam, 1e-4f) && Near(unit0, r.FuncUnitLocal, 0.001f)
                   && Near(unit0, uy, 0.001f) && Near(3.5f, maxUy, 0.02f) && Near(7f, maxVy, 0.02f)
                   && Near(o.Y - 180f, farTop, 0.2f),
            $"AxisTop 外拉 2 倍：k={r.FuncParam} maxU={maxUy:F2} maxV={maxVy:F2} "
            + $"farTop={farTop:F1}/{o.Y - 180f:F1}", file: "ElemFuncPanel");
        Check.Equal("+y = 7.0", ElemFuncHandles.FormatRangeReadout(false, maxVy),
            file: "ElemFuncPanel");
        doc.Undo();
        Check.True(float.IsNaN(r.FuncUnitLocal) && Near(r.Points[1].X, o.X + 90f, 0.01f)
                   && Near(r.Points[1].Y, o.Y + 90f, 0.01f) && doc.UndoDepth == 0,
            "撤销 AxisTop 拖动恢复点表 / 自动格距", file: "ElemFuncPanel");

        // 锁定格距真正生效：非正方形框里拉高后，自动格距本会变大，锁定值必须保持不变。
        var tall = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        tall.SetPoints(new[] { new Vector2(100f, 100f), new Vector2(240f, 160f) }); // half 140×60
        float unitL = ElemFuncGeometry.GridUnitLocal(tall);
        var docL = new InkDocument();
        docL.AddStroke(tall);
        docL.ClearHistory();
        var ptsL = ConicAuxGeometry.CopyPoints(tall);
        ptsL[1] = ElemFuncHandles.RangeResizeCorner(tall, new Vector2(100f, 100f - 120f), false, unitL);
        docL.ApplyGeometry(tall, ptsL, null, null, null, null, null, unitL);
        ElemFuncGeometry.LocalFrame(tall, out _, out float lockedUnit, out float maxUL, out float maxVL);
        Check.True(Near(unitL, lockedUnit, 0.001f) && Near(140f / unitL, maxUL, 0.02f)
                   && Near(7f, maxVL, 0.02f),
            $"锁定格距不随拉高改变：unit={lockedUnit:F2}/{unitL:F2} maxU={maxUL:F2} maxV={maxVL:F2}",
            file: "ElemFuncPanel");
        docL.Undo();
        Check.True(float.IsNaN(tall.FuncUnitLocal), "撤销后锁定格距回 NaN", file: "ElemFuncPanel");
    }

    [UnitTest]
    internal static void ElemFuncPanel_SerializerV42_RoundTrip_And_V41Fallback()
    {
        var s = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        s.FuncParam = 2f;
        s.FuncUnitLocal = 31.25f;
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(Near(31.25f, back.FuncUnitLocal, 1e-4f) && Near(2f, back.FuncParam, 1e-4f),
            "v42 FuncUnitLocal 往返", file: "ElemFuncPanel");
        // v41 回退：v42(4)+v43(8)+v44(9)+v45(6)+v46(12)+v47(5)=44 字节；截掉并改版本号 41，模拟 v41 文件。
        byte[] v41 = blob.AsSpan(0, blob.Length - 44).ToArray();
        BitConverter.GetBytes(41).CopyTo(v41, 4);
        var old = InkSerializer.LoadStrokes(v41, out _)[0];
        Check.True(float.IsNaN(old.FuncUnitLocal) && Near(2f, old.FuncParam, 1e-4f),
            "v41 旧文件回退 FuncUnitLocal = NaN", file: "ElemFuncPanel");
    }

    [UnitTest]
    internal static void ElemFunc_Compare_FourLines_Reference_Intersections_And_Undo()
    {
        Check.True(ElemFuncCompare.Bases.Length == 4
                   && Near(3f, ElemFuncCompare.Bases[0], 1e-4f)
                   && Near(2f, ElemFuncCompare.Bases[1], 1e-4f)
                   && Near(0.5f, ElemFuncCompare.Bases[2], 1e-4f)
                   && Near(1f / 3f, ElemFuncCompare.Bases[3], 1e-4f),
            "四线对比 4 个经典底数应为 3 / 2 / 1/2 / 1/3", file: "ElemFuncPanel");
        Check.True(Near(0.85f, ElemFuncCompare.Colors[0].R, 1e-4f)
                   && Near(0.19f, ElemFuncCompare.Colors[0].G, 1e-4f)
                   && Near(0.15f, ElemFuncCompare.Colors[0].B, 1e-4f)
                   && Near(0.10f, ElemFuncCompare.Colors[1].R, 1e-4f)
                   && Near(0.45f, ElemFuncCompare.Colors[1].G, 1e-4f)
                   && Near(0.91f, ElemFuncCompare.Colors[1].B, 1e-4f)
                   && Near(0.09f, ElemFuncCompare.Colors[2].R, 1e-4f)
                   && Near(0.50f, ElemFuncCompare.Colors[2].G, 1e-4f)
                   && Near(0.22f, ElemFuncCompare.Colors[2].B, 1e-4f)
                   && Near(0.48f, ElemFuncCompare.Colors[3].R, 1e-4f)
                   && Near(0.12f, ElemFuncCompare.Colors[3].G, 1e-4f)
                   && Near(0.64f, ElemFuncCompare.Colors[3].B, 1e-4f),
            "四线对比 4 种教学色应为深红 / 主蓝 / 翠绿 / 雅紫", file: "ElemFuncPanel");
        Check.Equal("y = 3^x", ElemFuncCompare.Formula(StrokeKind.Exponential, 0), file: "ElemFuncPanel");
        Check.Equal("y = (1/2)^x", ElemFuncCompare.Formula(StrokeKind.Exponential, 2), file: "ElemFuncPanel");
        Check.Equal("y = log₃x", ElemFuncCompare.Formula(StrokeKind.Logarithmic, 0), file: "ElemFuncPanel");
        Check.Equal("y = log_(1/2)x", ElemFuncCompare.Formula(StrokeKind.Logarithmic, 2), file: "ElemFuncPanel");
        Check.Equal("y = log_(1/3)x", ElemFuncCompare.Formula(StrokeKind.Logarithmic, 3), file: "ElemFuncPanel");

        foreach (var kind in new[] { StrokeKind.Exponential, StrokeKind.Logarithmic })
        {
            var s = MakeFunc(kind == StrokeKind.Exponential ? Tool.Exponential : Tool.Logarithmic, kind);
            var box = ElemFuncGeometry.BoxLocal(s);
            var curves = ElemFuncCompare.CurvePolylines(s);
            Check.Equal(4, curves.Count, file: "ElemFuncPanel");
            for (int i = 0; i < 4; i++)
            {
                var pts = curves[i];
                Check.True(pts.Count >= 2, $"{kind} 第 {i} 条四线对比曲线应有采样", file: "ElemFuncPanel");
                bool allInside = true, allOnCurve = true;
                foreach (var p in pts)
                {
                    allInside &= p.X >= box.MinX - 0.01f && p.X <= box.MaxX + 0.01f
                                 && p.Y >= box.MinY - 0.01f && p.Y <= box.MaxY + 0.01f;
                    var (u, v) = MathOf(s, p);
                    float b = ElemFuncCompare.Bases[i];
                    if (kind == StrokeKind.Exponential)
                        allOnCurve &= MathF.Abs(v - MathF.Pow(b, u)) < 0.02f * MathF.Max(1f, v);
                    else
                        allOnCurve &= MathF.Abs(u - MathF.Pow(b, v)) < 0.02f * MathF.Max(1f, u);
                }
                Check.True(allInside && allOnCurve,
                    $"{kind} 第 {i} 条曲线应严格裁剪在框内且满足 y=b^x / x=b^y", file: "ElemFuncPanel");
            }

            Check.True(ElemFuncCompare.TryReferenceLineLocal(s, out var ra, out var rb),
                $"{kind} 应有参照线", file: "ElemFuncPanel");
            var (au, av) = MathOf(s, ra);
            var (bu, bv) = MathOf(s, rb);
            if (kind == StrokeKind.Exponential)
                Check.True(Near(au, 1f, 0.01f) && Near(bu, 1f, 0.01f)
                           && Near(av, -3.5f, 0.02f) && Near(bv, 3.5f, 0.02f),
                    $"指数参照线应为贯穿框上下的竖直虚线 x=1，实际 ({au:F2},{av:F2})-({bu:F2},{bv:F2})",
                    file: "ElemFuncPanel");
            else
                Check.True(Near(av, 1f, 0.01f) && Near(bv, 1f, 0.01f)
                           && Near(au, -3.5f, 0.02f) && Near(bu, 3.5f, 0.02f),
                    $"对数参照线应为贯穿框左右的水平虚线 y=1，实际 ({au:F2},{av:F2})-({bu:F2},{bv:F2})",
                    file: "ElemFuncPanel");

            var hits = ElemFuncCompare.Intersections(s);
            Check.Equal(4, hits.Count, file: "ElemFuncPanel");
            for (int i = 0; i < 4; i++)
            {
                float b = ElemFuncCompare.Bases[i];
                float wantU = kind == StrokeKind.Exponential ? 1f : b;
                float wantV = kind == StrokeKind.Exponential ? b : 1f;
                var (hu, hv) = MathOf(s, hits[i].Local);
                Check.True(hits[i].InBox && Near(hits[i].U, wantU, 0.001f) && Near(hits[i].V, wantV, 0.001f)
                           && Near(hu, wantU, 0.01f) && Near(hv, wantV, 0.01f)
                           && Near(hits[i].Color.R, ElemFuncCompare.Colors[i].R, 1e-4f)
                           && Near(hits[i].Color.G, ElemFuncCompare.Colors[i].G, 1e-4f)
                           && Near(hits[i].Color.B, ElemFuncCompare.Colors[i].B, 1e-4f),
                    $"{kind} 第 {i} 个交点应精确为 ({wantU},{wantV}) 且用对应色", file: "ElemFuncPanel");
            }

            int rev0 = s.Revision;
            s.SetFuncShowFourCompare(true);
            Check.True(s.FuncShowFourCompare && s.Revision > rev0,
                $"{kind} SetFuncShowFourCompare 应抬 Revision", file: "ElemFuncPanel");
            var auxOn = s.AuxLocalBounds();
            Check.True(auxOn.Inflate(0.01f).Contains(ra.X, ra.Y)
                       && auxOn.Inflate(0.01f).Contains(rb.X, rb.Y),
                $"{kind} 四线对比参照线应计入 AuxLocalBounds", file: "ElemFuncPanel");
            foreach (var hit in hits)
                Check.True(auxOn.Inflate(0.01f).Contains(hit.Local.X, hit.Local.Y),
                    $"{kind} 四线对比交点应计入 AuxLocalBounds", file: "ElemFuncPanel");
            s.SetFuncShowFourCompare(false);
            var auxOff = s.AuxLocalBounds();
            Check.True(!auxOff.Inflate(0.01f).Contains(hits[0].Local.X, hits[0].Local.Y),
                $"{kind} 关闭四线对比后交点不再计入 AuxLocalBounds", file: "ElemFuncPanel");
        }
    }

    [UnitTest]
    internal static void ElemFunc_Compare_PanelToggle_Undo_AndSpacing()
    {
        Check.Equal("四线对比", UnifiedShapePanel.ToggleLabel(null, ContextItemId.FuncFourCompare),
            file: "ElemFuncPanel");
        var L = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 700f, MinY = 300f, MaxX = 1100f, MaxY = 500f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Exponential, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 7 && L.MoreIds[1] == ContextItemId.FuncFourCompare
                   && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0
                   && UnifiedShapePanel.KindOf(ContextItemId.FuncFourCompare) == ContextItemKind.Toggle,
            "溢出弹层应在反函数镜像之后、渐近线之前挂「四线对比」开关", file: "ElemFuncPanel");

        // 面板开关一步撤销：开 → 关 → 撤销回开。
        var doc = new InkDocument();
        var ex = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        doc.AddStroke(ex);
        doc.ClearHistory();
        var act = new SetConicPropAction(ex, SetConicPropAction.Prop.FuncShowFourCompare, true);
        Check.True(act.HasChange && !UnifiedShapePanel.IsToggleOn(ex, ContextItemId.FuncFourCompare),
            "四线对比初始关、动作应有变化", file: "ElemFuncPanel");
        act.Redo(doc);
        doc.CommitInteractive(act);
        Check.True(ex.FuncShowFourCompare && UnifiedShapePanel.IsToggleOn(ex, ContextItemId.FuncFourCompare)
                   && UnifiedShapePanel.DisplayOn(ex, ContextItemId.FuncFourCompare)
                   && doc.UndoDepth == 1,
            "四线对比开关写入 FuncShowFourCompare、面板点亮、一步撤销", file: "ElemFuncPanel");
        doc.Undo();
        Check.True(!ex.FuncShowFourCompare && !UnifiedShapePanel.IsToggleOn(ex, ContextItemId.FuncFourCompare)
                   && doc.UndoDepth == 0,
            "撤销四线对比开关恢复关", file: "ElemFuncPanel");
        doc.Redo();
        Check.True(ex.FuncShowFourCompare && doc.UndoDepth == 1, "重做四线对比开关", file: "ElemFuncPanel");

        // 标签防叠：纵向最小间距顺推后任意相邻不小于 minGap。
        var ys = new float[] { 10f, 11f, 12f, 13f };
        ElemFuncCompare.SpaceLabels(ys, 20f);
        Check.True(Near(ys[1] - ys[0], 20f, 0.01f) && Near(ys[2] - ys[1], 20f, 0.01f)
                   && Near(ys[3] - ys[2], 20f, 0.01f),
            "四线对比标签纵向最小间距应保证不叠字", file: "ElemFuncPanel");
    }
}
