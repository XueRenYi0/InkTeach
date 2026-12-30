// [职责] 自定义函数与收藏库 6 组数学模板纯逻辑回归：表达式解析 / 隐式乘号 / 四向采样断枝 / 中心差分求导 / 区间最值 / 对话框预设 / 一步撤销 / v48 存档，以及模板程序化生成与指纹去重导入。
// [测试] --unittest CustomFuncAndTemplates

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsCustomFuncAndTemplates
{
    internal static Stroke MakeCustom(string expr = null, float ox = 100f, float oy = 100f, float half = 90f)
    {
        var s = new Stroke
        {
            Tool = Tool.CustomFunc, Kind = StrokeKind.CustomFunc,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 2f,
            ShowAxes = true,
        };
        if (expr != null) s.CustomFuncExpr = expr;
        s.AddPoint(ox, oy, 1f, 0);
        s.AddPoint(ox + half, oy + half, 1f, 0);
        return s;
    }

    internal static (float u, float v) MathOf(Stroke s, Vector2 p)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        return ((p.X - o.X) / unit, -(p.Y - o.Y) / unit);
    }

    internal static float F(Stroke s, float x) => ElemFuncCustom.Eval(s.CustomFuncExpr, x);

    internal static bool Near(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;

    private static void AssertCustomParsingAndFormula()
    {
        foreach (string expr in new[]
                 {
                     "x*exp(x)", "ln(x)/x", "abs(x^2-2*x)", "2x", "2x^2-4x",
                     "x*e^x", "xe^x", "2(x+1)", "(x+1)(x-1)", "sin(x)+cos(x)+tan(x)",
                     "sqrt(abs(x))", "pi*x/2", "y = x*exp(x)", "x**2",
                 })
        {
            Check.True(ElemFuncCustom.Validate(expr, out string err),
                $"表达式应合法：{expr}（{err}）", file: "CustomFunc");
        }
        Check.True(!ElemFuncCustom.Validate("sin(x", out string e1) && e1.Length > 0,
            "缺右括号应报语法错误", file: "CustomFunc");
        Check.True(!ElemFuncCustom.Validate("foo(x)", out string e2) && e2.Length > 0,
            "未知标识符应报语法错误", file: "CustomFunc");
        Check.True(!ElemFuncCustom.Validate("1/", out _), "残缺运算符应报错", file: "CustomFunc");

        Check.Near(6f, ElemFuncCustom.Eval("2x", 3), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.E, ElemFuncCustom.Eval("xe^x", 1), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.E, ElemFuncCustom.Eval("2e^x", 1) / 2f, 1e-4f, file: "CustomFunc");
        Check.Near(-1f / MathF.E, ElemFuncCustom.Eval("x*exp(x)", -1f), 1e-4f, file: "CustomFunc");
        Check.Near(0.75f, ElemFuncCustom.Eval("abs(x^2-2*x)", 0.5f), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.Log(2f) / 2f, ElemFuncCustom.Eval("ln(x)/x", 2f), 1e-4f, file: "CustomFunc");
        Check.True(float.IsNaN(ElemFuncCustom.Eval("ln(x)", -1f)), "ln 负半轴返回 NaN", file: "CustomFunc");
        // 一元负号比乘方松：-x^2 = -(x^2)；指数里的负号与右结合不受影响。
        Check.Near(-4f, ElemFuncCustom.Eval("-x^2", 2f), 1e-4f, file: "CustomFunc");
        Check.Near(0f, ElemFuncCustom.Eval("-x^2+4", 2f), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.Exp(-4f), ElemFuncCustom.Eval("exp(-x^2)", 2f), 1e-5f, file: "CustomFunc");
        Check.Near(4f, ElemFuncCustom.Eval("(-x)^2", 2f), 1e-4f, file: "CustomFunc");
        Check.Near(0.25f, ElemFuncCustom.Eval("2^-x", 2f), 1e-5f, file: "CustomFunc");
        Check.Near(-12f, ElemFuncCustom.Eval("3*-x^2", 2f), 1e-4f, file: "CustomFunc");
        Check.Near(512f, ElemFuncCustom.Eval("2^3^x", 2f), 1e-2f, file: "CustomFunc");
        Check.Near(-4f, ElemFuncCustom.Eval("-x²", 2f), 1e-4f, file: "CustomFunc");
        Check.Near(1f / 16f, ElemFuncCustom.Eval("2^-x^2", 2f), 1e-5f, file: "CustomFunc");
        Check.True(float.IsNaN(ElemFuncCustom.Eval("1/x", 0f)), "1/0 返回 NaN", file: "CustomFunc");

        Check.Equal("y = x·eˣ", ElemFuncCustom.FormatFormula("x*exp(x)"), file: "CustomFunc");
        Check.Equal("y = ln(x)/x", ElemFuncCustom.FormatFormula("ln(x)/x"), file: "CustomFunc");
        Check.Equal("y = |x² - 2x|", ElemFuncCustom.FormatFormula("abs(x^2-2*x)"), file: "CustomFunc");
        Check.Equal("y = eˣ - x - 1", ElemFuncCustom.FormatFormula("exp(x)-x-1"), file: "CustomFunc");
        Check.Equal("y = x/eˣ", ElemFuncCustom.FormatFormula("x/exp(x)"), file: "CustomFunc");
        var def = MakeCustom();
        Check.Equal("y = x·eˣ", ElemFuncGeometry.FormatFormula(def), file: "CustomFunc");

        Check.Equal(5, CustomFuncExprDialog.Presets.Length, file: "CustomFunc");
        Check.Equal("x*exp(x)", CustomFuncExprDialog.Presets[0].Expr, file: "CustomFunc");
        Check.Equal("ln(x)/x", CustomFuncExprDialog.Presets[1].Expr, file: "CustomFunc");
        Check.Equal("abs(x^2-2*x)", CustomFuncExprDialog.Presets[2].Expr, file: "CustomFunc");
        Check.Equal("exp(x)-x-1", CustomFuncExprDialog.Presets[3].Expr, file: "CustomFunc");
        Check.Equal("x/exp(x)", CustomFuncExprDialog.Presets[4].Expr, file: "CustomFunc");
    }

    [UnitTest]
    internal static void CustomFunc_ExpressionParsing_Sampling_AndBranchGuard()
    {
        // ---- 解析 / 隐式乘号 / 容错语法 / 解析式格式化 / 对话框预设 ----
        AssertCustomParsingAndFormula();

        // ---- 默认母图 y = x·eˣ：单支、过原点、极值在 (-1, -1/e) ----
        var s = MakeCustom();
        var branches = ElemFuncGeometry.MainPolylines(s);
        Check.True(branches.Count == 1 && branches[0].Count >= 32,
            $"x·eˣ 应为单支且采样充分，实际 {branches.Count} 支", file: "CustomFunc");
        bool sawZero = false, sawNegDip = false;
        foreach (var p in branches[0])
        {
            Check.True(float.IsFinite(p.X) && float.IsFinite(p.Y), "采样点不得含 NaN / Infinity", file: "CustomFunc");
            var (u, v) = MathOf(s, p);
            Check.True(u >= -3.501f && u <= 3.501f && v >= -3.501f && v <= 3.501f,
                $"采样点应严格裁剪在四向窗口内，实际 ({u:F2},{v:F2})", file: "CustomFunc");
            float truth = F(s, u);
            if (MathF.Abs(v) < 3.2f && MathF.Abs(u) < 1.08f)
            {
                float tol = 0.06f + MathF.Abs(truth) * 0.05f;
                Check.True(MathF.Abs(v - truth) <= tol,
                    $"采样应贴住 y = x·eˣ：u={u:F2} v={v:F3} 真值 {truth:F3}", file: "CustomFunc");
            }
            if (MathF.Abs(u) < 0.03f && MathF.Abs(v) < 0.08f) sawZero = true;
            if (u < -0.9f && u > -1.1f && MathF.Abs(v + 1f / MathF.E) < 0.08f) sawNegDip = true;
        }
        Check.True(sawZero, "曲线应经过原点 (0, 0)", file: "CustomFunc");
        Check.True(sawNegDip, "曲线应在 x = -1 附近下探 -1/e", file: "CustomFunc");

        // ---- 四向独立视野窗口（负半宽 / 负半高不对称）----
        var asym = MakeCustom();
        asym.FuncUnitLocal = 20f;
        asym.SetPoint(1, new Vector2(asym.Points[0].X + 80f, asym.Points[0].Y + 80f));
        asym.FuncNegHalfX = 30f;
        asym.FuncNegHalfY = 150f;
        var asymLines = ElemFuncGeometry.MainPolylines(asym);
        Check.True(asymLines.Count >= 1, "四向窗口应有曲线", file: "CustomFunc");
        foreach (var line in asymLines)
            foreach (var p in line)
            {
                var (u, v) = MathOf(asym, p);
                Check.True(u >= -1.51f && u <= 4.01f && v >= -7.51f && v <= 4.01f,
                    $"四向窗口裁剪越界 ({u:F2},{v:F2})", file: "CustomFunc");
            }

        // ---- 渐近线 / 断崖断枝：1/x 不跨 x = 0；ln(x) 只有正半轴 ----
        var inv = MakeCustom("1/x");
        var invBranches = ElemFuncGeometry.MainPolylines(inv);
        Check.True(invBranches.Count >= 2, $"1/x 应断成 >=2 支，实际 {invBranches.Count}", file: "CustomFunc");
        bool invLeft = false, invRight = false;
        foreach (var b in invBranches)
        {
            float firstU = MathOf(inv, b[0]).u;
            bool neg = firstU < 0f;
            foreach (var p in b)
            {
                var (u, v) = MathOf(inv, p);
                Check.True((u < 0f) == neg && MathF.Abs(u) > 1e-4f,
                    $"1/x 分支不得跨过 x = 0（u={u:F3}）", file: "CustomFunc");
                Check.True(MathF.Abs(v * u - 1f) < 0.15f,
                    $"1/x 采样应满足 xy≈1：u={u:F3} v={v:F3}", file: "CustomFunc");
            }
            if (neg) invLeft = true; else invRight = true;
        }
        Check.True(invLeft && invRight, "1/x 左右两支都应画出", file: "CustomFunc");

        var ln = MakeCustom("ln(x)");
        var lnBranches = ElemFuncGeometry.MainPolylines(ln);
        Check.True(lnBranches.Count >= 1, "ln(x) 正半轴应有曲线", file: "CustomFunc");
        foreach (var b in lnBranches)
            foreach (var p in b)
            {
                var (u, v) = MathOf(ln, p);
                Check.True(u > 0f, $"ln(x) 负半轴必须断开（u={u:F3}）", file: "CustomFunc");
                Check.True(MathF.Abs(v - MathF.Log(u)) < 0.08f,
                    $"ln(x) 采样应贴住真值：u={u:F3} v={v:F3}", file: "CustomFunc");
            }

        var absCurve = MakeCustom("abs(x^2-2*x)");
        var absBranches = ElemFuncGeometry.MainPolylines(absCurve);
        Check.True(absBranches.Count >= 1 && absBranches[0].Count >= 32,
            "|x²-2x| 应有连续采样（含尖点）", file: "CustomFunc");
        foreach (var p in absBranches[0])
        {
            var (u, v) = MathOf(absCurve, p);
            float truth = MathF.Abs(u * u - 2f * u);
            if (truth < 3.2f && MathF.Abs(v) < 3.2f)
                Check.True(MathF.Abs(v - truth) < 0.1f + truth * 0.08f,
                    $"|x²-2x| 采样偏差：u={u:F2} v={v:F3} 真值 {truth:F3}", file: "CustomFunc");
        }
    }

    [UnitTest]
    internal static void CustomFunc_Derivative_CreationDrag_Interval_Action_AndSerializer()
    {
        // ---- 中心差分求导精度（x·eˣ 在 x=-1 处导数 ≈ 0）----
        var s = MakeCustom();
        Check.True(ElemFuncTangent.Supports(StrokeKind.CustomFunc), "自定义函数接入通用动切线", file: "CustomFunc");
        Check.True(ElemFuncTangent.TryValueAndSlope(s, -1f, out float yM1, out float slopeM1),
            "x·eˣ 在 x=-1 可求值求导", file: "CustomFunc");
        Check.Near(-1f / MathF.E, yM1, 1e-3f, file: "CustomFunc");
        Check.Near(0f, slopeM1, 2e-3f, file: "CustomFunc");
        Check.True(ElemFuncTangent.TryValueAndSlope(s, 0f, out float y0, out float slope0)
                   && Near(0f, y0, 1e-4f) && Near(1f, slope0, 2e-3f),
            "x·eˣ 在 x=0：f=0、f'=1", file: "CustomFunc");
        Check.True(ElemFuncTangent.TryValueAndSlope(s, 1f, out float y1, out float slope1)
                   && Near(MathF.E, y1, 1e-3f) && Near(2f * MathF.E, slope1, 3e-3f),
            "x·eˣ 在 x=1：f=e、f'=2e", file: "CustomFunc");
        s.ShowAxes = true;
        s.FuncShowTangent = true;
        s.FuncTangentX = -1f;
        Check.True(ElemFuncTangent.TryGetGeometry(s, out var tg) && tg.Valid
                   && Near(0f, tg.Slope, 2e-3f),
            "切线几何有效且极值处斜率为 0", file: "CustomFunc");
        Check.True(ElemFuncTangent.TryValueAndSlope(MakeCustom("ln(x)"), 1f, out float lny, out float lnSlope)
                   && Near(0f, lny, 1e-4f) && Near(1f, lnSlope, 2e-3f),
            "ln(x) 在 x=1 导数为 1", file: "CustomFunc");
        Check.True(!ElemFuncTangent.TryValueAndSlope(MakeCustom("ln(x)"), -1f, out _, out _),
            "定义域外不产生切线", file: "CustomFunc");
        // 定义域边界退化为单侧差分：sqrt(x) 在 x=0 处中心点 f(0±h) 一侧非有限。
        Check.True(ElemFuncTangent.TryValueAndSlope(MakeCustom("sqrt(x)"), 0f, out float sqY, out float sqSlope),
            "sqrt(x) 在边界 x=0 退化为单侧差分", file: "CustomFunc");
        Check.Near(0f, sqY, 1e-5f, file: "CustomFunc");
        Check.Near(100f, sqSlope, 1f, file: "CustomFunc");

        // ---- 四向区间最值（[x₁, x₂] 内近似最大 / 最小）----
        var quad = MakeCustom("x^2-2*x");
        quad.FuncShowInterval = true;
        quad.FuncIntervalA = -1f;
        quad.FuncIntervalB = 3f;
        ElemFuncInterval.EffectiveInterval(quad, out float ix1, out float ix2);
        Check.True(Near(-1f, ix1, 1e-3f) && Near(3f, ix2, 1e-3f), "区间端点按设置保留", file: "CustomFunc");
        ElemFuncInterval.EvaluateExtrema(quad, ix1, ix2, out var ext);
        Check.True(ext.Valid && ext.HighlightSegments.Count >= 1, "自定义函数区间高亮有效", file: "CustomFunc");
        Check.Near(-1f, ext.MinY, 0.04f, file: "CustomFunc");
        Check.Near(1f, ext.MinX, 0.05f, file: "CustomFunc");
        Check.Near(3f, ext.MaxY, 0.06f, file: "CustomFunc");
        Check.True(Near(-1f, ext.MaxX, 0.08f) || Near(3f, ext.MaxX, 0.08f), "最大值在区间端点", file: "CustomFunc");
        // 端点拖动手柄与吸附。
        ElemFuncInterval.EffectiveInterval(MakeCustom("x*exp(x)"), out float dx1, out float dx2);
        Check.True(dx1 < -0.9f && dx2 > 2f, $"默认区间应覆盖极值点，实际 [{dx1:F2},{dx2:F2}]", file: "CustomFunc");

        AssertCustomCreationAndPersistence();
    }

    private static void AssertCustomCreationAndPersistence()
    {
        // ---- 多帧拖动新建：格距每帧重算、绝不首帧锁死 ----
        var drag = new Stroke
        {
            Tool = Tool.CustomFunc, Kind = StrokeKind.CustomFunc,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 2f, ShowAxes = true,
        };
        drag.AddPoint(100f, 160f, 1f, 0);
        void Frame(float dx, float dy)
        {
            drag.SetEnd(100f + dx, 160f - dy);
            ElemFuncCustom.ApplyCreationView(drag, keepUnit: false);
        }
        Frame(6f, 6f);
        float u1 = drag.FuncUnitLocal;
        Check.True(u1 < 10f, $"首帧短拖格距应小且不锁死：{u1:F2}", file: "CustomFunc");
        Frame(40f, 30f);
        float u2 = drag.FuncUnitLocal;
        Check.True(u2 > u1 * 2f, $"第二帧格距应随外框宽增长：{u1:F2} → {u2:F2}", file: "CustomFunc");
        Frame(350f, 160f);
        float u3 = drag.FuncUnitLocal;
        Check.Near(350f / ElemFuncCustom.DefaultHalfXUnits, u3, 0.05f, file: "CustomFunc");
        ElemFuncGeometry.LocalFrame4(drag, out _, out float dragUnit,
            out float minU, out float maxU, out float minV, out float maxV);
        Check.Near(-3.5f, minU, 0.01f, file: "CustomFunc");
        Check.Near(3.5f, maxU, 0.01f, file: "CustomFunc");
        Check.True(dragUnit > 80f && minV < 0f && maxV > 0f, "拖动新建视野归一有效", file: "CustomFunc");
        Check.True(ElemFuncGeometry.MainPolylines(drag).Count >= 1, "拖动后的曲线可渲染", file: "CustomFunc");

        // ---- 公式修改一步撤销（Ctrl+Z 回旧公式）----
        var stroke = MakeCustom();
        var doc = new InkDocument();
        doc.AddStroke(stroke);
        doc.ClearHistory();
        var act = new SetCustomFuncExprAction(stroke, "ln(x)/x");
        Check.True(act.HasChange, "换公式应有变化", file: "CustomFunc");
        act.Redo(doc);
        doc.CommitInteractive(act);
        Check.True(stroke.CustomFuncExpr == "ln(x)/x" && doc.UndoDepth == 1,
            "公式修改进撤销栈", file: "CustomFunc");
        Check.Equal("y = ln(x)/x", ElemFuncGeometry.FormatFormula(stroke), file: "CustomFunc");
        Check.True(ElemFuncGeometry.MainPolylines(stroke).Count >= 1, "新公式几何即时重算", file: "CustomFunc");
        Check.True(doc.Undo() && stroke.CustomFuncExpr == "x*exp(x)" && doc.UndoDepth == 0,
            "Ctrl+Z 一步回旧公式", file: "CustomFunc");
        Check.Equal("y = x·eˣ", ElemFuncGeometry.FormatFormula(stroke), file: "CustomFunc");
        Check.True(doc.Redo() && stroke.CustomFuncExpr == "ln(x)/x" && doc.UndoDepth == 1,
            "重做回新公式", file: "CustomFunc");
        Check.True(!new SetCustomFuncExprAction(stroke, "ln(x)/x").HasChange, "同公式不产生重复动作", file: "CustomFunc");

        // ---- v48 存档往返 + 旧版兼容 ----
        var saved = MakeCustom("ln(x)/x");
        saved.FuncShowFormula = true;
        saved.FuncShowTangent = true;
        saved.FuncTangentX = 1.5f;
        byte[] blob = InkSerializer.SaveStrokes(new[] { saved });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        Check.Equal(50, InkSerializer.FormatVersion, file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Kind == StrokeKind.CustomFunc && back.CustomFuncExpr == "ln(x)/x"
                   && back.FuncShowFormula && back.FuncShowTangent && Near(1.5f, back.FuncTangentX),
            "v48+ 自定义函数表达式完整往返", file: "InkSerializer");
        Check.True(back.Clone().CustomFuncExpr == "ln(x)/x", "Clone 携带表达式", file: "CustomFunc");

        // 非 CustomFunc 笔画 v48 不追加任何字节：与 v47 头长度一致（改头版本即可读）。
        var line = new Stroke
        {
            Tool = Tool.Line, Kind = StrokeKind.Line,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 2f,
        };
        line.AddPoint(10f, 10f, 1f, 0);
        line.SetEnd(80f, 50f);
        byte[] lineBlob = InkSerializer.SaveStrokes(new[] { line });
        var lineV47 = (byte[])lineBlob.Clone();
        BitConverter.GetBytes(47).CopyTo(lineV47, 4);
        var lineBack = InkSerializer.LoadStrokes(lineV47, out _)[0];
        Check.True(lineBack.Kind == StrokeKind.Line && lineBack.Points.Count == 2,
            "非自定义函数笔画零额外字节，v47 头原样可读", file: "InkSerializer");

        // 真 v47 旧文件（裁掉 v50 13 字节 + v49 变换标志 1 字节 + 表达式 1 字节长度前缀 + 7 字节 = 22 字节，改头版本 47）→ 默认母图。
        byte[] customV47 = blob.AsSpan(0, blob.Length - 22).ToArray();
        BitConverter.GetBytes(47).CopyTo(customV47, 4);
        var fallback = InkSerializer.LoadStrokes(customV47, out _)[0];
        Check.True(fallback.Kind == StrokeKind.CustomFunc
                   && fallback.CustomFuncExpr == ElemFuncCustom.DefaultExpression
                   && fallback.CustomFuncParamA == 1f && fallback.CustomFuncParamRange == 5f
                   && fallback.CustomFuncFlags == 0 && float.IsNaN(fallback.CustomFuncScanY),
            "v47 旧文件读入自定义函数保持默认 x*exp(x) 与默认含参字段", file: "InkSerializer");
    }

    [UnitTest]
    internal static void CustomFunc_Card_Panel_AndPreviews()
    {
        var curve = ShapeCatalog.ForCategory("curve");
        int ci = Array.FindIndex(curve, x => x.Tool == Tool.CustomFunc);
        Check.True(ci == 0, $"自定义函数卡应在曲线组第 1 位（ci={ci} len={curve.Length}）", file: "ShapeCatalog");
        Check.Equal("自定义函数", curve[ci].Label, file: "ShapeCatalog");
        Check.Equal("自定义函数", ToolNames.Of(Tool.CustomFunc), file: "ToolNames");
        Check.Equal("自定义函数", ShapeDefaultPrefs.NameOf(StrokeKind.CustomFunc), file: "CustomFunc");

        var pv = ShapePreview.Create(curve[ci]);
        Check.True(pv.Kind == StrokeKind.CustomFunc && pv.PreviewNoAux && pv.ShowAxes
                   && pv.PreviewSmooth && pv.Points.Count == 2
                   && pv.CustomFuncExpr == "x*exp(x)"
                   && !pv.FuncShowFormula && !pv.FuncShowTangent && !pv.FuncShowInterval,
            "卡片小样：极简淡十字轴 + x·eˣ 轮廓，无文字无定点", file: "ShapePreview");
        Check.True(ElemFuncGeometry.MainPolylines(pv).Count >= 1, "卡片小样曲线可采样", file: "ShapePreview");
        Check.True(pv.MeltToInkParts().Count > 0, "自定义函数卡小样可熔墨", file: "ShapePreview");

        var s = MakeCustom();
        Check.True(UnifiedShapePanel.KindOf(s) == PilotKind.CustomFunc
                   && UnifiedShapePanel.TryGetPilot(s, out var pk) && pk == PilotKind.CustomFunc,
            "PilotKind 映射", file: "CustomFunc");
        Check.Equal(ContextItemKind.Action, UnifiedShapePanel.KindOf(ContextItemId.FuncEditExpr), file: "CustomFunc");
        Check.Equal("编辑公式", UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncEditExpr), file: "CustomFunc");
        Check.Equal("编辑公式", UnifiedShapePanel.TooltipTitle(ContextItemId.FuncEditExpr), file: "CustomFunc");
        Check.True(UnifiedShapePanel.TooltipNote(ContextItemId.FuncEditExpr).Length > 0, "编辑公式有悬停说明", file: "CustomFunc");

        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1200f, MaxY = 800f };
        var frame = new RectF { MinX = 320f, MinY = 300f, MaxX = 520f, MaxY = 440f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.CustomFunc, frame, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: true, stroke: s);
        ContextItemId[] wantMain =
        {
            ContextItemId.Collapse, ContextItemId.Axes, ContextItemId.FuncEditExpr,
            ContextItemId.FuncTransform, ContextItemId.MoreMath, ContextItemId.Separator,
            ContextItemId.GenericColor, ContextItemId.GenericCopy,
            ContextItemId.GenericDelete, ContextItemId.GenericMore,
        };
        Check.Equal(wantMain.Length, L.ItemCount, file: "CustomFunc");
        for (int i = 0; i < wantMain.Length; i++)
            Check.Equal(wantMain[i], L.Ids[i], file: "CustomFunc");
        ContextItemId[] wantOverflow =
        {
            ContextItemId.FuncDerivative, ContextItemId.FuncCriticalPoints, ContextItemId.FuncScanLine,
            ContextItemId.FuncTangent, ContextItemId.FuncFormula, ContextItemId.AxesGrid,
            ContextItemId.FuncInterval,
        };
        var ov = UnifiedShapePanel.OverflowItemsOf(PilotKind.CustomFunc, s);
        Check.Equal(wantOverflow.Length, ov.Length, file: "CustomFunc");
        for (int i = 0; i < wantOverflow.Length; i++)
            Check.Equal(wantOverflow[i], ov[i], file: "CustomFunc");
        Check.True(L.MoreCount == 7 && L.MoreFooterId == ContextItemId.SaveAsDefault
                   && !L.MorePopup.IsEmpty && !L.MoreFooterRect.IsEmpty,
            "更多溢出项 + 底部「设为默认样式」布局完整", file: "CustomFunc");

        // 手柄：无函数参数手柄；切线 / 四向视野 / 区间端点 / 格距按开关出现。
        s.ShowAxes = false;
        s.FuncShowTangent = false;
        s.FuncShowInterval = false;
        s.Grid = false;
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        Check.Equal(4, SelectionHandles.ShapeHandlesOf(s, hs), file: "CustomFunc");
        Check.True(hs[0] == ShapeHandle.AxisRight && hs[1] == ShapeHandle.AxisLeft
                   && hs[2] == ShapeHandle.AxisTop && hs[3] == ShapeHandle.AxisBottom,
            "自定义函数隐藏坐标系仍发四向裁剪手柄", file: "CustomFunc");
        s.ShowAxes = true;
        s.FuncShowTangent = true;
        s.FuncShowInterval = true;
        s.Grid = true;
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check.Equal(8, hn, file: "CustomFunc");
        bool hasParam = false, hasTangent = false, hasInterval = false;
        for (int i = 0; i < hn; i++)
        {
            if (hs[i] == ShapeHandle.FuncParam || hs[i] == ShapeHandle.FuncParam2) hasParam = true;
            if (hs[i] == ShapeHandle.FuncTangent) hasTangent = true;
            if (hs[i] == ShapeHandle.FuncIntervalA || hs[i] == ShapeHandle.FuncIntervalB) hasInterval = true;
        }
        Check.True(!hasParam && hasTangent && hasInterval, "手柄集合不含函数参数手柄", file: "CustomFunc");
        var th = ElemFuncTangent.HandleLocal(s);
        Check.True(float.IsFinite(th.X) && float.IsFinite(th.Y), "切线手柄位置有限", file: "CustomFunc");

        // 选中框 / 包围盒走四向窗口；清除参数仍可正确计算。
        var bounds = s.PaddedBounds;
        Check.True(!bounds.IsEmpty && bounds.MaxX > bounds.MinX && bounds.MaxY > bounds.MinY,
            "PaddedBounds 有效", file: "CustomFunc");
    }

    [UnitTest]
    internal static void MathTemplates_SixGroups_AndLibraryImportDedup()
    {
        var groups = MathTemplates.BuildAll();
        Check.Equal(6, groups.Count, file: "MathTemplates");
        string[] titles =
        {
            "正方体+建系", "韦恩图（两集合）", "韦恩图（三集合）",
            "正弦余弦对比", "指对反函数对称", "频率分布直方图",
        };
        AssertMathTemplateBasics(groups, titles);

        // 1. 正方体 + 建系：正方体带顶点字母，空间坐标系原点吸附在 D 点。
        var cubeGroup = groups[0];
        var cube = cubeGroup.Strokes.Find(x => x.Kind == StrokeKind.Cuboid);
        var axes = cubeGroup.Strokes.Find(x => x.Kind == StrokeKind.SpaceCoordinate);
        Check.True(cube != null && axes != null, "正方体+建系含长方体与空间坐标系", file: "MathTemplates");
        Check.True(cube.ShowVertexLabels, "正方体默认开顶点字母 A..D, A₁..D₁", file: "MathTemplates");
        var verts = cube.CuboidVerticesLocal();
        Check.Equal(8, verts.Length, file: "MathTemplates");
        Check.True(Near(cube.CuboidHeightLocal(), cube.CuboidFrontLocal().X1 - cube.CuboidFrontLocal().X0, 0.01f),
            "正方体高 = 宽", file: "MathTemplates");
        Check.True(axes.ShowAxes, "空间坐标系显示轴标", file: "MathTemplates");
        var axesPts = axes.SpaceAxisPointsLocal();
        Check.Equal(4, axesPts.Length, file: "MathTemplates");
        Check.True(Vector2.Distance(axesPts[0], verts[7]) < 1e-3f,
            $"建系原点应吸附背面左下角 D 点，实际 {axesPts[0]} vs {verts[7]}", file: "MathTemplates");

        // 2 / 3. 韦恩图：两 / 三个两两相交的正圆，颜色柔和对比。
        var v2 = groups[1].Strokes;
        Check.True(v2.Count == 2 && v2.All(x => x.Kind == StrokeKind.Circle), "两集合韦恩图为两个圆", file: "MathTemplates");
        var c2a = new Vector2(v2[0].Points[0].X, v2[0].Points[0].Y);
        var c2b = new Vector2(v2[1].Points[0].X, v2[1].Points[0].Y);
        float r2a = v2[0].CircleRadiusLocal, r2b = v2[1].CircleRadiusLocal;
        Check.True(Near(r2a, r2b, 0.01f) && Vector2.Distance(c2a, c2b) > 0.5f * r2a
                   && Vector2.Distance(c2a, c2b) < r2a + r2b, "两圆标准正圆且相交", file: "MathTemplates");
        Check.True(v2[0].Color != v2[1].Color, "两圆颜色区分", file: "MathTemplates");

        var v3 = groups[2].Strokes;
        Check.True(v3.Count == 3 && v3.All(x => x.Kind == StrokeKind.Circle), "三集合韦恩图为三个圆", file: "MathTemplates");
        for (int i = 0; i < 3; i++)
        {
            float ri = v3[i].CircleRadiusLocal;
            Check.True(Near(ri, v3[(i + 1) % 3].CircleRadiusLocal, 0.01f), "三圆等半径", file: "MathTemplates");
            for (int j = i + 1; j < 3; j++)
            {
                var pi = new Vector2(v3[i].Points[0].X, v3[i].Points[0].Y);
                var pj = new Vector2(v3[j].Points[0].X, v3[j].Points[0].Y);
                Check.True(Vector2.Distance(pi, pj) < ri + v3[j].CircleRadiusLocal,
                    $"三集合圆 {i}-{j} 应两两相交", file: "MathTemplates");
            }
        }

        // 4. 正弦余弦对比：同原点 / 同视野 / 蓝红两色。
        var sc = groups[3].Strokes;
        var sin = sc.Find(x => x.Kind == StrokeKind.Sine);
        var cos = sc.Find(x => x.Kind == StrokeKind.Cosine);
        Check.True(sin != null && cos != null, "正弦余弦对比含 sin 与 cos", file: "MathTemplates");
        Check.True(sin.Color != cos.Color, "sin / cos 颜色区分", file: "MathTemplates");
        Check.True(Vector2.Distance(new Vector2(sin.Points[0].X, sin.Points[0].Y),
                new Vector2(cos.Points[0].X, cos.Points[0].Y)) < 1e-3f, "sin / cos 同原点", file: "MathTemplates");
        ElemFuncGeometry.LocalFrame4(sin, out _, out float su, out float sminU, out float smaxU, out float sminV, out float smaxV);
        ElemFuncGeometry.LocalFrame4(cos, out _, out float cu, out float cminU, out float cmaxU, out float cminV, out float cmaxV);
        Check.True(Near(su, cu, 0.01f) && Near(sminU, cminU, 0.01f) && Near(smaxU, cmaxU, 0.01f)
                   && Near(sminV, cminV, 0.01f) && Near(smaxV, cmaxV, 0.01f),
            "sin / cos 共视野窗口", file: "MathTemplates");
        Check.True(sin.ShowAxes || cos.ShowAxes, "至少一条显示共享坐标系", file: "MathTemplates");
        Check.True(ElemFuncGeometry.MainPolylines(sin).Count >= 1 && ElemFuncGeometry.MainPolylines(cos).Count >= 1,
            "sin / cos 模板可采样", file: "MathTemplates");

        // 5. 指对反函数对称：y=2^x、log₂x 与开 y=x 参照线的坐标系同原点。
        var el = groups[4].Strokes;
        var exp = el.Find(x => x.Kind == StrokeKind.Exponential);
        var log = el.Find(x => x.Kind == StrokeKind.Logarithmic);
        var coord = el.Find(x => x.Kind == StrokeKind.Coordinate);
        Check.True(exp != null && log != null && coord != null, "指对反函数对称含指数/对数/坐标系", file: "MathTemplates");
        Check.True(coord.CoordShowRefYX, "坐标系开启 y = x 参照线", file: "MathTemplates");
        Check.Near(2f, ElemFuncGeometry.EffectiveParam(exp), 1e-4f, file: "MathTemplates");
        Check.Near(2f, ElemFuncGeometry.EffectiveParam(log), 1e-4f, file: "MathTemplates");
        var eo = new Vector2(exp.Points[0].X, exp.Points[0].Y);
        var lo = new Vector2(log.Points[0].X, log.Points[0].Y);
        var co = coord.AxisOriginLocal();
        Check.True(Vector2.Distance(eo, lo) < 1e-3f && Vector2.Distance(eo, co) < 1e-3f, "三对象同原点", file: "MathTemplates");
        Check.True(exp.Color != log.Color, "指数/对数颜色区分", file: "MathTemplates");
        Check.True(ElemFuncGeometry.MainPolylines(exp).Count >= 1 && ElemFuncGeometry.MainPolylines(log).Count >= 1,
            "指对模板可采样", file: "MathTemplates");

        // 6. 频率分布直方图：坐标轴 + 5 根高低错落矩形。
        var hist = groups[5].Strokes;
        Check.True(hist.Count == 6 && hist[0].Kind == StrokeKind.Coordinate
                   && hist.Skip(1).All(x => x.Kind == StrokeKind.Rectangle),
            "直方图 = 1 坐标系 + 5 矩形", file: "MathTemplates");
        var barHeights = hist.Skip(1).Select(x =>
        {
            var bb = x.InkBounds;
            return bb.MaxY - bb.MinY;
        }).ToList();
        Check.Equal(5, barHeights.Count, file: "MathTemplates");
        Check.True(barHeights.Distinct().Count() >= 4 && barHeights.Max() > barHeights.Min() * 2.5f,
            "5 根直方图矩形高低错落", file: "MathTemplates");
        float baseline = hist[1].Points[1].Y;
        Check.True(hist.Skip(1).All(x => Near(x.Points[1].Y, baseline, 1e-3f)), "5 根矩形同底边", file: "MathTemplates");

        AssertMathTemplateImport(titles, groups);
    }

    private static void AssertMathTemplateBasics(List<MathTemplateGroup> groups, string[] titles)
    {
        for (int i = 0; i < titles.Length; i++)
        {
            Check.Equal(titles[i], groups[i].Title, file: "MathTemplates");
            Check.True(groups[i].Strokes != null && groups[i].Strokes.Count >= 2, $"{titles[i]} 应含原生笔画组合", file: "MathTemplates");
            foreach (var st in groups[i].Strokes)
            {
                Check.True(st != null && st.Points.Count >= 2, $"{titles[i]} 每个对象定义完整", file: "MathTemplates");
                Check.True(st.Clone() != null, "模板对象可克隆", file: "MathTemplates");
                byte[] b = InkSerializer.SaveStrokes(new[] { st });
                Check.True(b.Length > 32 && InkSerializer.LoadStrokes(b, out _).Count == 1,
                    "模板对象可存档往返", file: "MathTemplates");
            }
        }
    }



    private static void AssertMathTemplateImport(string[] titles, List<MathTemplateGroup> groups)
    {
        // ---- 导入收藏库：分类「数学模板」、6 项、重复导入指纹去重零重复、不覆盖用户原有收藏 ----
        string oldDir = ShapeLibrary.DirOverride;
        string tmp = Path.Combine(Path.GetTempPath(), "inkteach-math-tpl-" + Guid.NewGuid().ToString("N"));
        ShapeLibrary.DirOverride = tmp;
        try
        {
            var user = new Stroke
            {
                Tool = Tool.Line, Kind = StrokeKind.Line,
                Color = new Color4(0.2f, 0.2f, 0.2f, 1f), Width = 2f,
            };
            user.AddPoint(0f, 0f, 1f, 0);
            user.SetEnd(40f, 30f);
            var savedUser = ShapeLibrary.SaveEx(new[] { user });
            Check.True(savedUser.Success && !savedUser.Duplicate, "用户原有收藏先存一份", file: "MathTemplates");

            var r1 = MathTemplates.ImportAll();
            Check.Equal(6, r1.Imported, file: "MathTemplates");
            Check.Equal(0, r1.Existing, file: "MathTemplates");
            var cats = ShapeLibrary.ListCategories();
            var cat = cats.Find(c => c.Name == MathTemplates.CategoryName);
            Check.True(cat != null, "自动建立「数学模板」分类", file: "MathTemplates");
            var all1 = ShapeLibrary.List();
            var tplEntries = all1.FindAll(e => e.CategoryId == cat.Id);
            Check.Equal(6, tplEntries.Count, file: "MathTemplates");
            Check.Equal(6, tplEntries.Select(e => e.Title).Distinct().Count(), file: "MathTemplates");
            foreach (string title in titles)
                Check.True(tplEntries.Exists(e => e.Title == title), $"分类应含模板「{title}」", file: "MathTemplates");
            Check.True(all1.Exists(e => e.Title == "直线"), "导入不覆盖用户原有收藏", file: "MathTemplates");
            Check.Equal(7, ShapeLibrary.List(includeTrash: true).Count, file: "MathTemplates");
            foreach (var e in tplEntries)
            {
                var loaded = ShapeLibrary.Load(e.Path);
                int srcGroup = Array.FindIndex(titles, t => t == e.Title);
                Check.True(loaded != null && loaded.Count == groups[srcGroup].Strokes.Count,
                    $"模板「{e.Title}」可读回原对象数", file: "MathTemplates");
            }

            // 重复点击：全部命中指纹去重，不产生重复卡片，不重复建分类。
            var r2 = MathTemplates.ImportAll();
            Check.Equal(0, r2.Imported, file: "MathTemplates");
            Check.Equal(6, r2.Existing, file: "MathTemplates");
            Check.Equal(7, ShapeLibrary.List(includeTrash: true).Count, file: "MathTemplates");
            Check.True(ShapeLibrary.ListCategories().FindAll(c => c.Name == MathTemplates.CategoryName).Count == 1,
                "重复导入不重复建分类", file: "MathTemplates");

            // 删掉其中 1 个模板再导入：只补缺失项（1 组），不覆盖其余。
            ShapeLibrary.Delete(tplEntries[0].Path);
            var r3 = MathTemplates.ImportAll();
            Check.Equal(1, r3.Imported, file: "MathTemplates");
            Check.Equal(5, r3.Existing, file: "MathTemplates");
            Check.True(ShapeLibrary.List().FindAll(e => e.CategoryId == cat.Id).Count == 6,
                "只补缺失项，分类仍 6 组", file: "MathTemplates");
        }
        finally
        {
            ShapeLibrary.DirOverride = oldDir;
            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, recursive: true); } catch { /* 清理失败不影响主流程 */ }
        }
    }
}
