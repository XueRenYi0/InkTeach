// [职责] 阶段 2 通用函数图像变换纯逻辑回归：13 类支持范围、6 大变换求值顺序与精度、锐利折点采样、三角 π/4 步进、解析式包装、动切线/区间最值联动、一步撤销与 v49 存档往返 / 旧版回退。
// [测试] --unittest FuncTransform

using System;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsFuncTransform
{
    private static Stroke MakeFunc(Tool tool, StrokeKind kind)
    {
        var s = new Stroke
        {
            Tool = tool,
            Kind = kind,
            Color = new Color4(0.1f, 0.12f, 0.15f, 1f),
            Width = 3f,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.AddPoint(190f, 190f, 1f, 0);
        return s;
    }

    private static bool Near(float a, float b, float tol) => MathF.Abs(a - b) <= tol;

    private static (float u, float v) MathOf(Stroke s, Vector2 p)
    {
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        float unit = ElemFuncGeometry.GridUnitLocal(s);
        return ((p.X - o.X) / unit, -(p.Y - o.Y) / unit);
    }

    private static void Set(Stroke s, float h, float k, float w, float a, byte mask, bool ghost = true)
        => s.SetFuncTransform(h, k, w, a, mask, ghost);

    [UnitTest]
    internal static void FuncTransform_Defaults_AndOrderedEvaluation()
    {
        var e = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        Check.True(!e.HasFuncTransform && e.FuncShiftX == 0f && e.FuncShiftY == 0f
                   && e.FuncScaleX == 1f && e.FuncScaleY == 1f && e.FuncFlipMask == 0
                   && e.FuncShowOrigGhost, "默认恒等变换零副作用", file: "FuncTransform");
        Check.True(Near(1f, ElemFuncTransform.Evaluate(e, 0f), 1e-5f)
                   && Near(2f, ElemFuncTransform.Evaluate(e, 1f), 1e-5f), "恒等 y=2^x", file: "FuncTransform");

        // 左右平移 h：左加右减 f(x − h)
        Set(e, 1f, 0f, 1f, 1f, 0);
        Check.True(e.HasFuncTransform && Near(1f, ElemFuncTransform.Evaluate(e, 1f), 1e-5f)
                   && Near(2f, ElemFuncTransform.Evaluate(e, 2f), 1e-5f)
                   && Near(0.5f, ElemFuncTransform.Evaluate(e, 0f), 1e-5f),
            "左右平移 h=1：y=2^(x−1) 向右移", file: "FuncTransform");

        // 上下平移 k：上加下减 f(x)+k
        Set(e, 0f, 1f, 1f, 1f, 0);
        Check.True(Near(2f, ElemFuncTransform.Evaluate(e, 0f), 1e-5f), "上加下减 k=1", file: "FuncTransform");
        Set(e, 0f, -1f, 1f, 1f, 0);
        Check.True(Near(0f, ElemFuncTransform.Evaluate(e, 0f), 1e-5f), "向下平移 1", file: "FuncTransform");

        // 横向伸缩 ω：f(ωx)
        Set(e, 0f, 0f, 2f, 1f, 0);
        Check.True(Near(4f, ElemFuncTransform.Evaluate(e, 1f), 1e-4f)
                   && Near(0.25f, ElemFuncTransform.Evaluate(e, -1f), 1e-4f), "横向 ω=2：2^(2x)", file: "FuncTransform");
        Set(e, 0f, 0f, 0.5f, 1f, 0);
        Check.True(Near(MathF.Sqrt(2f), ElemFuncTransform.Evaluate(e, 1f), 1e-4f), "横向 ω=½", file: "FuncTransform");

        // 纵向伸缩 A：A·f(x)
        Set(e, 0f, 0f, 1f, 2f, 0);
        Check.True(Near(2f, ElemFuncTransform.Evaluate(e, 0f), 1e-5f), "纵向 A=2", file: "FuncTransform");
        Set(e, 0f, 0f, 1f, 0.5f, 0);
        Check.True(Near(0.5f, ElemFuncTransform.Evaluate(e, 0f), 1e-5f), "纵向 A=½", file: "FuncTransform");

        // 整体绝对值 |f(x)|：先向下移 1 再整体取绝对值，精确 |2^x − 1|
        Set(e, 0f, -1f, 1f, 1f, ElemFuncTransform.MaskAbsOuter);
        Check.True(Near(0.5f, ElemFuncTransform.Evaluate(e, -1f), 1e-5f)
                   && Near(0f, ElemFuncTransform.Evaluate(e, 0f), 1e-5f)
                   && Near(1f, ElemFuncTransform.Evaluate(e, 1f), 1e-5f)
                   && Near(3f, ElemFuncTransform.Evaluate(e, 2f), 1e-4f),
            "整体绝对值 |2^x − 1| 去下翻上", file: "FuncTransform");

        // 横坐标绝对值 f(|x|)：2^|x| 偶函数，且优先于 f(-x)
        Set(e, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskAbsInner);
        Check.True(Near(4f, ElemFuncTransform.Evaluate(e, -2f), 1e-4f)
                   && Near(4f, ElemFuncTransform.Evaluate(e, 2f), 1e-4f)
                   && Near(1f, ElemFuncTransform.Evaluate(e, 0f), 1e-5f), "f(|x|) 留右翻左成偶函数", file: "FuncTransform");
        Set(e, 0f, 0f, 1f, 1f, (byte)(ElemFuncTransform.MaskAbsInner | ElemFuncTransform.MaskFlipYAxis));
        Check.True(Near(4f, ElemFuncTransform.Evaluate(e, -2f), 1e-4f), "f(|x|) 与 f(-x) 同时开时 f(|x|) 优先", file: "FuncTransform");

        // 关于 x 轴对称 -f(x) / 关于 y 轴对称 f(-x)
        Set(e, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskFlipXAxis);
        Check.True(Near(-1f, ElemFuncTransform.Evaluate(e, 0f), 1e-5f)
                   && Near(-2f, ElemFuncTransform.Evaluate(e, 1f), 1e-5f), "-f(x) 关于 x 轴对称", file: "FuncTransform");
        Set(e, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskFlipYAxis);
        Check.True(Near(0.5f, ElemFuncTransform.Evaluate(e, 1f), 1e-5f)
                   && Near(2f, ElemFuncTransform.Evaluate(e, -1f), 1e-5f), "f(-x) 关于 y 轴对称", file: "FuncTransform");

        // 组合顺序：x1=|x| → u=ω(x1−h) → y0=f(u) → A·y0+k → -y → |y|
        Set(e, 1f, -1f, 2f, 2f, (byte)(ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis), true);
        Check.True(Near(1f, ElemFuncTransform.Evaluate(e, 1f), 1e-4f)
                   && Near(0.5f, ElemFuncTransform.Evaluate(e, 0f), 1e-4f)
                   && Near(0.875f, ElemFuncTransform.Evaluate(e, -1f), 1e-4f),
            "复合变换严格按教材顺序求值（A·y+k → -y → |y|）", file: "FuncTransform");
    }

    [UnitTest]
    internal static void FuncTransform_SharpSampling_AndBranchGuards()
    {
        // 整体绝对值 |2^x − 1|：零点 x=0 必须精确插入 (0,0)，V 字尖点不圆钝
        var exp = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        Set(exp, 0f, -1f, 1f, 1f, ElemFuncTransform.MaskAbsOuter);
        var branches = ElemFuncGeometry.MainPolylines(exp);
        Check.True(branches.Count >= 1, "|2^x − 1| 采样非空", file: "FuncTransform");
        bool cusp = false;
        bool leftOk = false, rightOk = false;
        foreach (var b in branches)
            foreach (var p in b)
            {
                var (u, v) = MathOf(exp, p);
                if (MathF.Abs(u) < 2e-3f && MathF.Abs(v) < 1e-3f) cusp = true;
                if (MathF.Abs(u + 1f) < 0.04f && MathF.Abs(v - 0.5f) < 0.02f) leftOk = true;
                if (MathF.Abs(u - 1f) < 0.04f && MathF.Abs(v - 1f) < 0.03f) rightOk = true;
            }
        Check.True(cusp && leftOk && rightOk, "|2^x − 1| 采样精确穿过 V 尖点 (0,0) 且两侧正确", file: "FuncTransform");

        // 横坐标绝对值：sin|x| 偶函数
        var sin = MakeFunc(Tool.Sine, StrokeKind.Sine);
        Set(sin, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskAbsInner);
        Check.True(Near(1f, ElemFuncTransform.Evaluate(sin, -MathF.PI * 0.5f), 1e-4f)
                   && Near(ElemFuncTransform.Evaluate(sin, 3.2f), ElemFuncTransform.Evaluate(sin, -3.2f), 1e-5f),
            "sin|x| 留右翻左偶函数", file: "FuncTransform");

        // ln|x|：x=0 是渐近线，左右两支干净断开、绝不跨 0 连线
        var log = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        Set(log, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskAbsInner);
        var lb = ElemFuncGeometry.MainPolylines(log);
        Check.True(lb.Count >= 2, $"ln|x| 应分左右两支（count={lb.Count}）", file: "FuncTransform");
        Check.True(lb.Count >= 2, $"ln|x| 应分左右两支（count={lb.Count}）", file: "FuncTransform");
        bool hasPosBranch = false, hasNegBranch = false;
        foreach (var b in lb)
        {
            bool pos = false, neg = false;
            foreach (var p in b)
            {
                var (u, _) = MathOf(log, p);
                if (u > 0f) pos = true; else if (u < 0f) neg = true;
                if (u == 0f) { pos = true; neg = true; }
            }
            Check.True(!(pos && neg), "分支不得跨 x=0", file: "FuncTransform");
            if (pos && !neg) hasPosBranch = true;
            if (neg && !pos) hasNegBranch = true;
        }
        Check.True(hasPosBranch && hasNegBranch, "ln|x| 左右两支均存在", file: "FuncTransform");

        // 1/|x|：0 处断开，不跨 0
        var rec = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        Set(rec, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskAbsInner);
        var rb = ElemFuncGeometry.MainPolylines(rec);
        Check.True(rb.Count >= 2, $"1/|x| 应分左右两支（count={rb.Count}）", file: "FuncTransform");
        foreach (var b in rb)
        {
            bool pos = false, neg = false;
            foreach (var p in b)
            {
                var (u, _) = MathOf(rec, p);
                if (u > 0f) pos = true; else if (u < 0f) neg = true;
            }
            Check.True(!(pos && neg), "1/|x| 分支不跨 0", file: "FuncTransform");
        }
        // 严格裁剪在四向窗口内（原点 (100,100) ± 半宽 90 → 画布 [10,190]）
        foreach (var b in rb)
            foreach (var p in b)
                Check.True(p.X >= 9.5f && p.X <= 190.5f && p.Y >= 9.5f && p.Y <= 190.5f,
                    "采样点严格裁剪在局部框内", file: "FuncTransform");
    }

    [UnitTest]
    internal static void FuncTransform_TrigAndStepShift()
    {
        var sin = MakeFunc(Tool.Sine, StrokeKind.Sine);
        Check.Equal(ElemFuncTransform.ShiftStepOf(StrokeKind.Sine), MathF.PI / 4f, file: "FuncTransform");
        Check.Equal(ElemFuncTransform.ShiftStepOf(StrokeKind.Linear), 1f, file: "FuncTransform");
        Set(sin, MathF.PI / 4f, 0f, 1f, 1f, 0);
        Check.True(Near(1f, ElemFuncTransform.Evaluate(sin, 3f * MathF.PI / 4f), 1e-4f)
                   && Near(0f, ElemFuncTransform.Evaluate(sin, MathF.PI / 4f), 1e-5f),
            "sin(x − π/4) 向右平移 π/4", file: "FuncTransform");
        float h = 0f;
        for (int i = 0; i < 4; i++)
        {
            sin.SetFuncTransform(h, 0f, 1f, 1f, 0, true);
            h = ElemFuncTransform.StepShiftX(sin, 1);
        }
        Check.True(Near(MathF.PI, h, 1e-4f), $"三角函数平移步长 π/4，四次到 π（实际 {h}）", file: "FuncTransform");
        Check.Equal("+π/4", ElemFuncTransform.FormatShiftX(sin, MathF.PI / 4f), file: "FuncTransform");
        Check.Equal("-π/2", ElemFuncTransform.FormatShiftX(sin, -MathF.PI / 2f), file: "FuncTransform");
        Check.Equal("+1", ElemFuncTransform.FormatShiftX(MakeFunc(Tool.Linear, StrokeKind.Linear), 1f), file: "FuncTransform");
        Check.Equal("0", ElemFuncTransform.FormatShiftX(sin, 0f), file: "FuncTransform");

        var cos = MakeFunc(Tool.Cosine, StrokeKind.Cosine);
        Set(cos, 0f, 1f, 1f, 1f, 0);
        Check.True(Near(2f, ElemFuncTransform.Evaluate(cos, 0f), 1e-5f)
                   && Near(0f, ElemFuncTransform.Evaluate(cos, MathF.PI), 1e-4f),
            "cos x + 1 上加下减", file: "FuncTransform");

        var tan = MakeFunc(Tool.Tangent, StrokeKind.Tangent);
        Set(tan, 0f, 0f, 2f, 1f, 0);
        Check.True(Near(1f, ElemFuncTransform.Evaluate(tan, MathF.PI / 8f), 1e-4f),
            "tan(2x) 横向 ω=2", file: "FuncTransform");
        Check.True(float.IsNaN(ElemFuncTransform.Evaluate(tan, MathF.PI / 4f)),
            "tan(2x) 渐近线 x=π/4 处安全断枝", file: "FuncTransform");

        var wave = MakeFunc(Tool.Wave, StrokeKind.Wave);
        wave.FuncParam = 2f;                  // A=2
        wave.FuncParamB = 1f;                 // ω=1
        wave.FuncParamC = 0f;                 // φ=0
        wave.FuncParamD = 0f;                 // B=0
        Set(wave, 1f, 0f, 1f, 1f, ElemFuncTransform.MaskAbsOuter);
        Check.True(Near(2f * MathF.Abs(MathF.Sin(1f)), ElemFuncTransform.Evaluate(wave, 2f), 1e-4f)
                   && Near(2f * MathF.Abs(MathF.Sin(-1f)), ElemFuncTransform.Evaluate(wave, 0f), 1e-4f),
            "Wave 通用变换与整体绝对值", file: "FuncTransform");

        var custom = MakeFunc(Tool.CustomFunc, StrokeKind.CustomFunc);
        custom.SetCustomFuncExpr("x^2");
        Set(custom, 1f, 2f, 1f, 1f, 0);
        Check.True(Near(3f, ElemFuncTransform.Evaluate(custom, 2f), 1e-4f),
            "自定义函数 (x−1)^2+2 通用变换", file: "FuncTransform");
    }

    [UnitTest]
    internal static void FuncTransform_Formula_Tangent_Interval()
    {
        var sin = MakeFunc(Tool.Sine, StrokeKind.Sine);
        Set(sin, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskAbsOuter);
        Check.Equal("y = |sin x|", ElemFuncGeometry.FormatFormula(sin), file: "FuncTransform");
        Set(sin, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskAbsInner);
        Check.Equal("y = sin|x|", ElemFuncGeometry.FormatFormula(sin), file: "FuncTransform");
        Set(sin, MathF.PI / 4f, 0f, 1f, 1f, 0);
        Check.Equal("y = sin(x - π/4)", ElemFuncGeometry.FormatFormula(sin), file: "FuncTransform");
        Set(sin, 0f, 1f, 1f, 2f, 0);
        Check.Equal("y = 2·sin x + 1", ElemFuncGeometry.FormatFormula(sin), file: "FuncTransform");
        Set(sin, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskFlipXAxis);
        Check.Equal("y = -sin x", ElemFuncGeometry.FormatFormula(sin), file: "FuncTransform");

        var exp = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        Set(exp, 0f, -1f, 1f, 1f, ElemFuncTransform.MaskAbsOuter);
        Check.Equal("y = |2^x - 1|", ElemFuncGeometry.FormatFormula(exp), file: "FuncTransform");
        Set(exp, 1f, 1f, 1f, 2f, 0);
        Check.Equal("y = 2·2^(x - 1) + 1", ElemFuncGeometry.FormatFormula(exp), file: "FuncTransform");
        Set(exp, 0f, 0f, 1f, 1f, ElemFuncTransform.MaskFlipYAxis);
        Check.Equal("y = 2^(-x)", ElemFuncGeometry.FormatFormula(exp), file: "FuncTransform");

        var custom = MakeFunc(Tool.CustomFunc, StrokeKind.CustomFunc);
        custom.SetCustomFuncExpr("x*exp(x)");
        Set(custom, 1f, 0f, 1f, 1f, 0);
        Check.Equal("y = (x - 1)·e^(x - 1)", ElemFuncGeometry.FormatFormula(custom), file: "FuncTransform");

        // 动切线联动：f(x)=2^(x−1) 在 x=1 处 y=1，斜率 = ln 2
        var tanS = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        Set(tanS, 1f, 0f, 1f, 1f, 0);
        tanS.FuncShowTangent = true;
        tanS.FuncTangentX = 1f;
        Check.True(ElemFuncTangent.TryGetGeometry(tanS, out var tg) && tg.Valid
                   && Near(1f, tg.Y0, 1e-3f) && Near(MathF.Log(2f), tg.Slope, 2e-3f),
            $"变换后动切线：2^(x−1) 在 x=1 斜率 ln2（实际 y={tg.Y0}, k={tg.Slope}）", file: "FuncTransform");

        // 尖点处切线安全有限
        var cusp = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        Set(cusp, 0f, -1f, 2f, 1f, ElemFuncTransform.MaskAbsOuter);
        Check.True(ElemFuncTangent.TryValueAndSlope(cusp, 0f, out float cy, out float cs)
                   && Near(0f, cy, 1e-5f) && float.IsFinite(cs) && MathF.Abs(cs) < 1e-2f,
            $"|2^(2x) − 1| 尖点 x=0 处安全有限斜率（k={cs}）", file: "FuncTransform");

        // 区间最值与投影：线性 y=x−1 在 [0,2] 最小 −1、最大 1
        var line = MakeFunc(Tool.Linear, StrokeKind.Linear);
        line.FuncParamB = 0f;
        Set(line, 1f, 0f, 1f, 1f, 0);
        line.FuncIntervalA = 0f;
        line.FuncIntervalB = 2f;
        Check.True(Near(-1f, ElemFuncInterval.EvalAt(line, 0f), 1e-4f)
                   && Near(1f, ElemFuncInterval.EvalAt(line, 2f), 1e-4f), "EvalAt 走变换后函数", file: "FuncTransform");
        ElemFuncInterval.EffectiveInterval(line, out float x1, out float x2);
        ElemFuncInterval.EvaluateExtrema(line, x1, x2, out var ext);
        Check.True(ext.Valid && Near(-1f, ext.MinY, 1e-3f) && Near(1f, ext.MaxY, 1e-3f)
                   && Near(2f, ext.MaxX, 0.05f),
            $"区间最值在变换后函数上求值并投影值域（min={ext.MinY:F3}, max={ext.MaxY:F3}）", file: "FuncTransform");
    }

    [UnitTest]
    internal static void FuncTransform_UndoRedo_AndSerializerV49()
    {
        var doc = new InkDocument();
        var s = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        doc.AddStroke(s);
        doc.ClearHistory();
        var act = new SetFuncTransformAction(s, 1f, -1f, 2f, 2f,
            ElemFuncTransform.MaskAbsOuter, false);
        Check.True(act.HasChange, "变换动作有变化", file: "FuncTransform");
        act.Redo(doc);
        doc.CommitInteractive(act);
        Check.True(s.HasFuncTransform && Near(1f, s.FuncShiftX, 1e-5f) && Near(-1f, s.FuncShiftY, 1e-5f)
                   && Near(2f, s.FuncScaleX, 1e-5f) && Near(2f, s.FuncScaleY, 1e-5f)
                   && s.FuncFlipMask == ElemFuncTransform.MaskAbsOuter && !s.FuncShowOrigGhost
                   && doc.UndoDepth == 1, "变换动作 Redo + 一步撤销入栈", file: "FuncTransform");
        Check.True(doc.Undo() && !s.HasFuncTransform && s.FuncShowOrigGhost && doc.UndoDepth == 0,
            "Ctrl+Z 一步回恒等变换", file: "FuncTransform");
        Check.True(doc.Redo() && s.HasFuncTransform && s.FuncFlipMask == ElemFuncTransform.MaskAbsOuter,
            "重做回变换", file: "FuncTransform");
        var reset = SetFuncTransformAction.Reset(s);
        Check.True(reset.HasChange, "一键复位动作有变化", file: "FuncTransform");
        reset.Redo(doc);
        doc.CommitInteractive(reset);
        Check.True(!s.HasFuncTransform && s.FuncShowOrigGhost && doc.UndoDepth == 2,
            "一键复位回恒等 + 原图虚线默认 true，一步撤销", file: "FuncTransform");
        Check.True(doc.Undo() && s.HasFuncTransform && Near(2f, s.FuncScaleY, 1e-5f),
            "撤销复位回旧变换", file: "FuncTransform");

        // v49 存档往返
        Check.Equal(49, InkSerializer.FormatVersion, file: "InkSerializer");
        s.SetFuncTransform(1.5f, -2f, 3f, 0.5f,
            (byte)(ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskAbsInner
                   | ElemFuncTransform.MaskFlipXAxis | ElemFuncTransform.MaskFlipYAxis), false);
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Kind == StrokeKind.Exponential && back.HasFuncTransform
                   && Near(1.5f, back.FuncShiftX, 1e-5f) && Near(-2f, back.FuncShiftY, 1e-5f)
                   && Near(3f, back.FuncScaleX, 1e-5f) && Near(0.5f, back.FuncScaleY, 1e-5f)
                   && back.FuncFlipMask == 15 && !back.FuncShowOrigGhost,
            "v49 变换字段完整往返", file: "InkSerializer");
        Check.True(s.Clone().HasFuncTransform && Near(1.5f, s.Clone().FuncShiftX, 1e-5f)
                   && s.Clone().FuncFlipMask == 15 && !s.Clone().FuncShowOrigGhost,
            "Clone 复制变换字段与残影开关", file: "FuncTransform");

        // 恒等变换：v49 只多 1 字节标记，读回仍恒等
        var plain = MakeFunc(Tool.Sine, StrokeKind.Sine);
        var plainBack = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { plain }), out _)[0];
        Check.True(!plainBack.HasFuncTransform && plainBack.FuncShowOrigGhost
                   && plainBack.FuncFlipMask == 0 && Near(1f, plainBack.FuncScaleX, 1e-5f),
            "v49 恒等变换零副作用往返", file: "InkSerializer");

        // 旧版 <49 回退：去掉 v49 尾部（flag 1 + 4 float + mask + ghost = 19 字节），改版本 48 → 恒等变换
        byte[] oldBlob = blob.AsSpan(0, blob.Length - 19).ToArray();
        BitConverter.GetBytes(48).CopyTo(oldBlob, 4);
        var old = InkSerializer.LoadStrokes(oldBlob, out _)[0];
        Check.True(old.Kind == StrokeKind.Exponential && !old.HasFuncTransform
                   && old.FuncShiftX == 0f && old.FuncShiftY == 0f
                   && old.FuncScaleX == 1f && old.FuncScaleY == 1f
                   && old.FuncFlipMask == 0 && old.FuncShowOrigGhost,
            "v48 旧文件无损读取且默认恒等变换", file: "InkSerializer");
    }

    [UnitTest]
    internal static void FuncTransform_PanelLayout_Overflow_AndNextState()
    {
        Check.Equal(ContextItemKind.Action, UnifiedShapePanel.KindOf(ContextItemId.FuncTransform), file: "FuncTransform");
        Check.Equal("图像变换 ▸", UnifiedShapePanel.ToggleLabel(ContextItemId.FuncTransform), file: "FuncTransform");
        Check.Equal("图像变换", UnifiedShapePanel.TooltipTitle(ContextItemId.FuncTransform), file: "FuncTransform");
        var supported = new[]
        {
            PilotKind.Reciprocal, PilotKind.Exponential, PilotKind.Logarithmic, PilotKind.PowerFunc,
            PilotKind.Linear, PilotKind.Quadratic, PilotKind.CubicFunc, PilotKind.CheckFunc,
            PilotKind.SineWave, PilotKind.TrigWave, PilotKind.TrigTangent, PilotKind.CustomFunc,
        };
        foreach (var pk in supported)
        {
            var ov = UnifiedShapePanel.OverflowItemsOf(pk);
            Check.True(Array.IndexOf(ov, ContextItemId.FuncTransform) >= 0
                       && ov.Length <= ContextPanelLayout.MaxMoreRows,
                $"{pk} 的「更多」包含图像变换且不超行数", file: "FuncTransform");
        }
        Check.True(Array.IndexOf(UnifiedShapePanel.OverflowItemsOf(PilotKind.NormalDist),
            ContextItemId.FuncTransform) < 0, "正态分布保持干净不接图像变换", file: "FuncTransform");

        var s = MakeFunc(Tool.Sine, StrokeKind.Sine);
        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1200f, MaxY = 800f };
        var frame = new RectF { MinX = 300f, MinY = 280f, MaxX = 520f, MaxY = 460f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SineWave, frame, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: true, stroke: s, funcTransformOpen: true);
        Check.True(!L.MorePopup.IsEmpty && !L.FuncTransformPopup.IsEmpty
                   && Near(UnifiedShapePanel.FuncTransformWidthLogical,
                       L.FuncTransformPopup.MaxX - L.FuncTransformPopup.MinX, 0.5f)
                   && L.FuncTransformPopup.MinX >= vp.MinX && L.FuncTransformPopup.MaxX <= vp.MaxX
                   && L.FuncTransformPopup.MinY >= vp.MinY && L.FuncTransformPopup.MaxY <= vp.MaxY,
            "图像变换浮层宽 248 且夹进可见工作区", file: "FuncTransform");
        for (int i = 0; i < UnifiedShapePanel.FuncTransformSlotCount; i++)
        {
            if (!UnifiedShapePanel.IsFuncTransformClickable((FuncTransformSlot)i)) continue;
            var r = L.FuncTransformRects[i];
            Check.True(r.MaxY - r.MinY >= 32f - 0.01f, $"槽位 {i} 高度 ≥ 32 逻辑像素", file: "FuncTransform");
        }
        var absOuter = L.FuncTransformRects[(int)FuncTransformSlot.AbsOuter];
        var hit = UnifiedShapePanel.HitTest(L, (absOuter.MinX + absOuter.MaxX) * 0.5f,
            (absOuter.MinY + absOuter.MaxY) * 0.5f);
        Check.True(hit.Kind == ContextHitKind.FuncTransformItem && hit.Row == (int)FuncTransformSlot.AbsOuter,
            "HitTest 命中图像变换子面板槽位", file: "FuncTransform");

        UnifiedShapePanel.TryNextFuncTransform(s, FuncTransformSlot.AbsOuter, out var hx, out var hy,
            out var sx, out var sy, out var mask, out var ghost);
        Check.True(mask == ElemFuncTransform.MaskAbsOuter, "点 |f(x)| 切换 Bit0", file: "FuncTransform");
        s.SetFuncTransform(hx, hy, sx, sy, mask, ghost);
        s.Kind = StrokeKind.Linear;
        s.SetFuncTransform(0f, 0f, 1f, 1f, 0, true);
        UnifiedShapePanel.TryNextFuncTransform(s, FuncTransformSlot.ShiftXPlus, out hx, out hy, out sx, out sy, out mask, out ghost);
        Check.True(Near(1f, hx, 1e-5f), "普通函数左/右平移步长 1", file: "FuncTransform");
        s.Kind = StrokeKind.Sine;
        s.SetFuncTransform(0f, 0f, 1f, 1f, 0, true);
        UnifiedShapePanel.TryNextFuncTransform(s, FuncTransformSlot.ShiftXPlus, out hx, out hy, out sx, out sy, out mask, out ghost);
        Check.True(Near(MathF.PI / 4f, hx, 1e-5f), "三角函数左右平移步长 π/4", file: "FuncTransform");
        UnifiedShapePanel.TryNextFuncTransform(s, FuncTransformSlot.ShiftYMinus, out hx, out hy, out sx, out sy, out mask, out ghost);
        Check.True(Near(-1f, hy, 1e-5f), "上下平移步长 1", file: "FuncTransform");
        UnifiedShapePanel.TryNextFuncTransform(s, FuncTransformSlot.ScaleXHalf, out hx, out hy, out sx, out sy, out mask, out ghost);
        Check.True(Near(0.5f, sx, 1e-5f), "横向伸缩档位 ½", file: "FuncTransform");
        UnifiedShapePanel.TryNextFuncTransform(s, FuncTransformSlot.ScaleYThree, out hx, out hy, out sx, out sy, out mask, out ghost);
        Check.True(Near(3f, sy, 1e-5f), "纵向伸缩档位 3", file: "FuncTransform");
        UnifiedShapePanel.TryNextFuncTransform(s, FuncTransformSlot.GhostToggle, out hx, out hy, out sx, out sy, out mask, out ghost);
        Check.True(!ghost, "原图虚线开关取反", file: "FuncTransform");
        UnifiedShapePanel.TryNextFuncTransform(s, FuncTransformSlot.Reset, out hx, out hy, out sx, out sy, out mask, out ghost);
        Check.True(hx == 0f && hy == 0f && sx == 1f && sy == 1f && mask == 0 && ghost,
            "复位恢复恒等变换与默认原图虚线", file: "FuncTransform");
    }
}
