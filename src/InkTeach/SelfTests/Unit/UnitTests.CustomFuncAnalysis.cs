// [职责] M3 含参函数参数滑块与 M4 导数教学三件套纯逻辑回归：a 检测 / 量程 / 滑块几何吸附反解、导函数采样缓存、零点极值扫描、水平穿线 y=m 交点与手柄、动作撤销与存档。
// [测试] --unittest CustomFuncAndTemplates

using System;
using System.Collections.Generic;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsCustomFuncAnalysis
{
    private static Stroke MakeCustom(string expr = null, float ox = 100f, float oy = 100f, float half = 90f)
        => UnitTestsCustomFuncAndTemplates.MakeCustom(expr, ox, oy, half);

    private static (float u, float v) MathOf(Stroke s, Vector2 p)
        => UnitTestsCustomFuncAndTemplates.MathOf(s, p);

    private static bool Near(float a, float b, float tol = 1e-3f)
        => UnitTestsCustomFuncAndTemplates.Near(a, b, tol);

    [UnitTest]
    internal static void ParamA_Eval_Derivative_Transform_AndMisjudge()
    {
        // ---- 含参表达式全部合法；自然写法 ax / 2a 也能编译 ----
        foreach (string expr in new[]
                 {
                     "exp(x)-a*x-1", "ln(x)-a*x", "x^3-3*a*x", "a*x^2-2*x",
                     "x*exp(x)-a", "exp(x)-ax-1", "ln(x)-ax",
                 })
        {
            Check.True(ElemFuncCustom.Validate(expr, out string err),
                $"含参表达式应合法：{expr}（{err}）", file: "CustomFunc");
            Check.True(ElemFuncCustom.UsesParamA(expr), $"{expr} 应激活参数滑块", file: "CustomFunc");
        }
        Check.True(!ElemFuncCustom.UsesParamA("abs(x)+tan(x)+atan(x)"),
            "abs/tan/atan 零误判不激活滑块", file: "CustomFunc");
        Check.True(!ElemFuncCustom.UsesParamA("x*exp(x)"), "普通函数不激活滑块", file: "CustomFunc");
        Check.True(ElemFuncCustom.UsesParamA("exp(x)-ax-1"),
            "自然写法 exp(x)-ax-1 应识别参数 a", file: "CustomFunc");
        Check.Near(MathF.Exp(1f) - 3f, ElemFuncCustom.Eval("exp(x)-ax-1", 1f, 2.0), 1e-3f,
            file: "CustomFunc");

        // ---- exp(x)-a*x-1：a=2 在 x=1 处 f=e-3、f'=e-2；a=1.5 时公式带 (a = 1.5) ----
        var sExp = MakeCustom("exp(x)-a*x-1");
        sExp.SetCustomFuncParam(1.5f, 5f);
        Check.Equal("y = eˣ - ax - 1  (a = 1.5)", ElemFuncCustom.FormatFormula(sExp), file: "CustomFunc");
        sExp.SetCustomFuncParam(2f, 5f);
        Check.Equal("y = eˣ - ax - 1  (a = 2)", ElemFuncCustom.FormatFormula(sExp), file: "CustomFunc");
        Check.Equal("y = eˣ - ax - 1", ElemFuncCustom.FormatFormula("exp(x)-a*x-1"),
            file: "CustomFunc");
        Check.Near(MathF.Exp(1f) - 3f, ElemFuncCustom.Eval(sExp, 1f), 1e-3f, file: "CustomFunc");
        Check.True(ElemFuncCustom.TryDerivative("exp(x)-a*x-1", 1.0, 2.0, out double dExp)
                   && Math.Abs(dExp - (Math.E - 2.0)) < 1e-3,
            $"含参中心差分求导 exp(x)-a*x-1 a=2：{dExp:F4}", file: "CustomFunc");
        Check.True(ElemFuncTangent.TryValueAndSlope(sExp, 1f, out float expY, out float expK)
                   && Near(MathF.Exp(1f) - 3f, expY, 1e-3f) && Near(MathF.Exp(1f) - 2f, expK, 3e-3f),
            $"切线联动含参求值求导 y={expY:F4} k={expK:F4}", file: "CustomFunc");

        // ---- ln(x)-a*x：a=1.5 在 x=2 处 f=ln2-3、f'=0.5-1.5 ----
        var sLn = MakeCustom("ln(x)-a*x");
        sLn.SetCustomFuncParam(1.5f, 5f);
        Check.Near(MathF.Log(2f) - 3f, ElemFuncCustom.Eval(sLn, 2f), 1e-3f, file: "CustomFunc");
        Check.True(ElemFuncTangent.TryValueAndSlope(sLn, 2f, out float lnY, out float lnK)
                   && Near(MathF.Log(2f) - 3f, lnY, 1e-3f) && Near(-1f, lnK, 3e-3f),
            $"ln(x)-a*x 切线联动 y={lnY:F4} k={lnK:F4}", file: "CustomFunc");

        // ---- x^3-3*a*x：a=1.5, x=2 处 f=-1、f'=7.5；再叠加通用图像变换 h=1 k=2 ω=2 A=0.5 ----
        var sCub = MakeCustom("x^3-3*a*x");
        sCub.SetCustomFuncParam(1.5f, 5f);
        Check.Near(-1f, ElemFuncCustom.Eval(sCub, 2f), 1e-3f, file: "CustomFunc");
        Check.True(ElemFuncTangent.TryValueAndSlope(sCub, 2f, out float cubY, out float cubK)
                   && Near(-1f, cubY, 1e-3f) && Near(7.5f, cubK, 3e-3f),
            $"x^3-3*a*x 切线联动 y={cubY:F4} k={cubK:F4}", file: "CustomFunc");
        sCub.SetFuncTransform(1f, 2f, 2f, 0.5f, 0, false);
        Check.True(ElemFuncTransform.IsActive(sCub), "含参函数叠加图像变换", file: "CustomFunc");
        Check.True(ElemFuncTransform.TryEvaluate(sCub, 2f, out float trY) && Near(1.5f, trY, 3e-3f),
            $"变换后求值 u=2(x-1) f=-1 → A·f+k=1.5：{trY:F4}", file: "CustomFunc");
        Check.True(ElemFuncTransform.TryDerivative(sCub, 2f, out float trY2, out float trK)
                   && Near(1.5f, trY2, 3e-3f) && Near(7.5f, trK, 6e-3f),
            $"变换后求导 A·ω·f'(u)=7.5：y={trY2:F4} k={trK:F4}", file: "CustomFunc");
        Check.True(ElemFuncTangent.TryValueAndSlope(sCub, 2f, out float trTanY, out float trTanK)
                   && Near(1.5f, trTanY, 3e-3f) && Near(7.5f, trTanK, 8e-3f),
            "含参 + 变换 + 切线三者同步", file: "CustomFunc");
        Check.Near(1.5f, ElemFuncInterval.EvalAt(sCub, 2f), 3e-3f, file: "CustomFunc");
        Check.True(ElemFuncGeometry.MainPolylines(sCub).Count >= 1, "含参 + 变换可采样", file: "CustomFunc");
        Check.True(ElemFuncTransform.OriginalPolylines(sCub).Count >= 1, "变换前原图虚线可采样", file: "CustomFunc");
        Check.True(ElemFuncGeometry.FormatFormula(sCub).Contains("(a = 1.5)"),
            "变换后解析式仍附参数值标签：" + ElemFuncGeometry.FormatFormula(sCub), file: "CustomFunc");
    }

    [UnitTest]
    internal static void Param_V50_Action_Undo_And_Clamp()
    {
        // ---- v50 存档往返：a / Range / Flags / ScanY ----
        var saved = MakeCustom("exp(x)-a*x-1");
        saved.SetCustomFuncParam(1.5f, 10f);
        saved.SetCustomFuncFlags(0x05);
        saved.SetCustomFuncScanY(1.25f);
        byte[] blob = InkSerializer.SaveStrokes(new[] { saved });
        Check.Equal(50, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Kind == StrokeKind.CustomFunc && back.CustomFuncExpr == "exp(x)-a*x-1"
                   && Near(1.5f, back.CustomFuncParamA, 1e-6f)
                   && Near(10f, back.CustomFuncParamRange, 1e-6f)
                   && back.CustomFuncFlags == 0x05
                   && Near(1.25f, back.CustomFuncScanY, 1e-6f),
            "v50 CustomFunc 含参字段完整往返", file: "InkSerializer");
        var cloned = back.Clone();
        Check.True(Near(1.5f, cloned.CustomFuncParamA, 1e-6f)
                   && Near(10f, cloned.CustomFuncParamRange, 1e-6f)
                   && cloned.CustomFuncFlags == 0x05 && Near(1.25f, cloned.CustomFuncScanY, 1e-6f),
            "Clone 携带含参 / M4 预置字段", file: "CustomFunc");

        // v49 兼容：去掉 v50 尾部 13 字节、改头版本 49 → 表达式保留、含参字段回默认值
        byte[] v49Blob = blob.AsSpan(0, blob.Length - 13).ToArray();
        BitConverter.GetBytes(49).CopyTo(v49Blob, 4);
        var old = InkSerializer.LoadStrokes(v49Blob, out _)[0];
        Check.True(old.Kind == StrokeKind.CustomFunc && old.CustomFuncExpr == "exp(x)-a*x-1"
                   && old.CustomFuncParamA == 1f && old.CustomFuncParamRange == 5f
                   && old.CustomFuncFlags == 0 && float.IsNaN(old.CustomFuncScanY),
            "v49 旧文件读入保持含参字段默认值", file: "InkSerializer");

        // 非 CustomFunc 笔画 0 额外字节：v49 头直接可读；若再裁 13 字节必然损坏（证明没写 v50 尾巴）
        var line = new Stroke
        {
            Tool = Tool.Line, Kind = StrokeKind.Line,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 2f,
        };
        line.AddPoint(10f, 10f, 1f, 0);
        line.SetEnd(80f, 50f);
        byte[] lineBlob = InkSerializer.SaveStrokes(new[] { line });
        byte[] lineV49 = (byte[])lineBlob.Clone();
        BitConverter.GetBytes(49).CopyTo(lineV49, 4);
        var lineBack = InkSerializer.LoadStrokes(lineV49, out _)[0];
        Check.True(lineBack.Kind == StrokeKind.Line && lineBack.Points.Count == 2,
            "非 CustomFunc 笔画零额外字节，v49 头原样可读", file: "InkSerializer");
        bool truncatedThrows = false;
        try
        {
            byte[] cut = lineBlob.AsSpan(0, lineBlob.Length - 13).ToArray();
            BitConverter.GetBytes(49).CopyTo(cut, 4);
            InkSerializer.LoadStrokes(cut, out _);
        }
        catch (Exception)
        {
            truncatedThrows = true;
        }
        Check.True(truncatedThrows, "非 CustomFunc 笔画末尾没有 v50 的 13 字节", file: "InkSerializer");

        // ---- SetCustomFuncParamAction 一步撤销 / 重做 + 拖动起止构造 ----
        var sAct = MakeCustom("exp(x)-a*x-1");
        var doc = new InkDocument();
        doc.AddStroke(sAct);
        doc.ClearHistory();
        var act = new SetCustomFuncParamAction(sAct, 1.5f, 10f);
        Check.True(act.HasChange, "改参数应有变化", file: "CustomFunc");
        act.Redo(doc);
        doc.CommitInteractive(act);
        Check.True(Near(1.5f, sAct.CustomFuncParamA, 1e-5f)
                   && Near(10f, sAct.CustomFuncParamRange, 1e-5f) && doc.UndoDepth == 1,
            "参数/量程修改进撤销栈", file: "CustomFunc");
        Check.True(doc.Undo() && sAct.CustomFuncParamA == 1f && sAct.CustomFuncParamRange == 5f
                   && doc.UndoDepth == 0, "Ctrl+Z 一步回默认 a=1 / ±5", file: "CustomFunc");
        Check.True(doc.Redo() && Near(1.5f, sAct.CustomFuncParamA, 1e-5f)
                   && Near(10f, sAct.CustomFuncParamRange, 1e-5f) && doc.UndoDepth == 1,
            "重做回 a=1.5 / ±10", file: "CustomFunc");
        Check.True(!new SetCustomFuncParamAction(sAct, 1.5f, 10f).HasChange,
            "同参数不产生重复动作", file: "CustomFunc");
        var dragAct = new SetCustomFuncParamAction(sAct, 1.5f, 10f, 2.5f, 10f);
        Check.True(dragAct.HasChange, "拖动起止参数有变化", file: "CustomFunc");
        dragAct.Redo(doc);
        doc.CommitInteractive(dragAct);
        Check.True(Near(2.5f, sAct.CustomFuncParamA, 1e-5f) && doc.UndoDepth == 2,
            "拖动结束提交一条历史", file: "CustomFunc");
        Check.True(doc.Undo() && Near(1.5f, sAct.CustomFuncParamA, 1e-5f)
                   && Near(10f, sAct.CustomFuncParamRange, 1e-5f),
            "撤销拖动回起手值 1.5", file: "CustomFunc");
        Check.True(doc.Redo() && Near(2.5f, sAct.CustomFuncParamA, 1e-5f), "重做拖动到 2.5", file: "CustomFunc");
        // 量程切换夹紧
        var rangeAct = new SetCustomFuncParamAction(sAct, UnifiedShapePanel.ClampParamA(2.5f, 2f), 2f);
        rangeAct.Redo(doc);
        doc.CommitInteractive(rangeAct);
        Check.True(Near(2f, sAct.CustomFuncParamA, 1e-5f) && Near(2f, sAct.CustomFuncParamRange, 1e-5f),
            "量程切 ±2 自动夹紧 a=2", file: "CustomFunc");
        doc.Undo();
        Check.True(Near(2.5f, sAct.CustomFuncParamA, 1e-5f) && Near(10f, sAct.CustomFuncParamRange, 1e-5f),
            "撤销量程切换恢复 ±10 / a=2.5", file: "CustomFunc");

        // 值变化才抬 Revision
        var sRev = MakeCustom("exp(x)-a*x-1");
        int rev = sRev.Revision;
        Check.True(!sRev.SetCustomFuncParam(1f, 5f) && sRev.Revision == rev, "同值不抬 Revision", file: "CustomFunc");
        Check.True(sRev.SetCustomFuncParam(2f, 5f) && sRev.Revision == rev + 1, "改参数抬 Revision", file: "CustomFunc");
        rev = sRev.Revision;
        Check.True(!sRev.SetCustomFuncFlags(0) && sRev.Revision == rev, "同 flags 不抬 Revision", file: "CustomFunc");
        Check.True(sRev.SetCustomFuncFlags(0x07) && sRev.CustomFuncFlags == 0x07 && sRev.Revision == rev + 1,
            "改 flags 抬 Revision", file: "CustomFunc");
        rev = sRev.Revision;
        Check.True(!sRev.SetCustomFuncScanY(float.NaN) && sRev.Revision == rev, "NaN scanY 同值不抬 Revision", file: "CustomFunc");
        Check.True(sRev.SetCustomFuncScanY(1.5f) && Near(1.5f, sRev.CustomFuncScanY, 1e-5f)
                   && sRev.Revision == rev + 1, "改 scanY 抬 Revision", file: "CustomFunc");
    }

    [UnitTest]
    internal static void CustomFunc_M4_Derivative_CriticalPoints_And_ScanLine()
    {
        AssertM4DerivativeAndCache();
        AssertM4CriticalPointScan();
        AssertM4HorizontalScanAndSnap();
    }

    private static void AssertM4DerivativeAndCache()
    {
        // ================= 1) 导函数采样：x*e^x 导数在 -1 过 0、0 过 1 =================
        var s = MakeCustom("x*exp(x)");
        Check.True(ElemFuncAnalysis.TryDerivativeEffective(s, -1f, out float yAtM1, out float dAtM1)
                   && Near(-1f / MathF.E, yAtM1, 2e-3f) && Near(0f, dAtM1, 5e-3f),
            $"x·eˣ 在 x=-1：f=-1/e、f'=0（实际 y={yAtM1:F4} k={dAtM1:F5}）", file: "CustomFunc");
        Check.True(ElemFuncAnalysis.TryDerivativeEffective(s, 0f, out float yAt0, out float dAt0)
                   && Near(0f, yAt0, 1e-4f) && Near(1f, dAt0, 3e-3f),
            $"x·eˣ 在 x=0：f=0、f'=1（实际 y={yAt0:F4} k={dAt0:F5}）", file: "CustomFunc");

        var deriv = ElemFuncAnalysis.DerivativePolylines(s);
        Check.True(deriv.Count >= 1 && deriv[0].Count >= 16,
            $"导函数曲线应采样为可见折线，实际 {deriv.Count} 支 / {deriv.Count} 组", file: "CustomFunc");
        bool derivNearZeroAtMin = false;
        int derivChecked = 0;
        foreach (var line in deriv)
        {
            foreach (var p in line)
            {
                var (u, v) = MathOf(s, p);
                Check.True(u >= -3.501f && u <= 3.501f && v >= -3.501f && v <= 3.501f,
                    $"导函数采样应裁剪在窗口内：({u:F2},{v:F2})", file: "CustomFunc");
                if (ElemFuncAnalysis.TryDerivativeEffective(s, u, out _, out float trueDy)
                    && trueDy > -3.5f && trueDy < 3.5f)
                {
                    derivChecked++;
                    Check.True(MathF.Abs(v - trueDy) <= 0.15f + MathF.Abs(trueDy) * 0.08f,
                        $"导函数采样贴住 f'(x)：u={u:F2} v={v:F3} 真值 {trueDy:F3}", file: "CustomFunc");
                }
                if (MathF.Abs(u + 1f) < 0.1f && MathF.Abs(v) < 0.18f) derivNearZeroAtMin = true;
            }
        }
        Check.True(derivNearZeroAtMin, "导函数曲线应在 x=-1 附近穿过 y=0", file: "CustomFunc");
        Check.True(derivChecked >= 8, $"导函数采样至少应有足够可见点校验（{derivChecked}）", file: "CustomFunc");
        Check.True(ElemFuncAnalysis.TryDerivativeLabelAnchor(s, out var labelAnchor)
                   && float.IsFinite(labelAnchor.X) && float.IsFinite(labelAnchor.Y),
            "导函数标签锚点应有限", file: "CustomFunc");

        // 同 Revision 命中 O(1) 缓存；仅改开关抬 Revision 也不重算。
        var derivAgain = ElemFuncAnalysis.DerivativePolylines(s);
        Check.True(ReferenceEquals(deriv, derivAgain), "同 Revision 导函数采样复用缓存", file: "CustomFunc");
        s.SetCustomFuncFlags(Stroke.CustomFlagDerivative);
        Check.True(ReferenceEquals(deriv, ElemFuncAnalysis.DerivativePolylines(s)),
            "仅开关变化（数学输入未变）仍复用导函数缓存", file: "CustomFunc");
        s.SetCustomFuncFlags(0);

        // 含参 exp(x)-a*x-1 随 a 变化同步更新（a=2 → e-2；a=3 → e-3）。
        var sp = MakeCustom("exp(x)-a*x-1");
        sp.SetCustomFuncParam(2f, 5f);
        Check.True(ElemFuncAnalysis.TryDerivativeEffective(sp, 1f, out _, out float dA2)
                   && Near(MathF.E - 2f, dA2, 5e-3f),
            $"exp(x)-a*x-1 a=2 在 x=1 导数应为 e-2：{dA2:F4}", file: "CustomFunc");
        var linesA2 = ElemFuncAnalysis.DerivativePolylines(sp);
        sp.SetCustomFuncParam(3f, 5f);
        Check.True(ElemFuncAnalysis.TryDerivativeEffective(sp, 1f, out _, out float dA3)
                   && Near(MathF.E - 3f, dA3, 5e-3f),
            $"exp(x)-a*x-1 a=3 在 x=1 导数应为 e-3：{dA3:F4}", file: "CustomFunc");
        var linesA3 = ElemFuncAnalysis.DerivativePolylines(sp);
        Check.True(!ReferenceEquals(linesA2, linesA3), "含参 a 变化后导函数缓存应失效重算", file: "CustomFunc");
        Check.True(linesA3.Count >= 1 && linesA3[0].Count >= 8, "含参函数导函数曲线可渲染", file: "CustomFunc");

        // 图像变换兼容：有效入口与 ElemFuncTransform 完全同源。
        sp.SetCustomFuncParam(1.5f, 5f);
        sp.SetFuncTransform(1f, 2f, 2f, 0.5f, 0, true);
        Check.True(ElemFuncAnalysis.TryEvalEffective(sp, 2f, out float effY)
                   && ElemFuncTransform.TryEvaluate(sp, 2f, out float trY) && Near(effY, trY, 1e-5f),
            "TryEvalEffective 在变换开启时走 ElemFuncTransform.TryEvaluate", file: "CustomFunc");
        Check.True(ElemFuncAnalysis.TryDerivativeEffective(sp, 2f, out _, out float effD)
                   && ElemFuncTransform.TryDerivative(sp, 2f, out _, out float trD) && Near(effD, trD, 1e-5f),
            "TryDerivativeEffective 在变换开启时走 ElemFuncTransform.TryDerivative", file: "CustomFunc");
        Check.True(ElemFuncAnalysis.DerivativePolylines(sp).Count >= 1, "带变换函数可采样导函数", file: "CustomFunc");
    }

        static CriticalPoint? FindCritical(List<CriticalPoint> list, CriticalKind kind, float nearX,
            float tol = 0.08f, float nearY = float.NaN)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var cp = list[i];
                if (cp.Kind != kind) continue;
                if (MathF.Abs(cp.MathX - nearX) > tol) continue;
                if (!float.IsNaN(nearY) && MathF.Abs(cp.MathY - nearY) > tol) continue;
                return cp;
            }
            return null;
        }

    private static void AssertM4CriticalPointScan()
    {
        var s = MakeCustom("x*exp(x)");
        // x*e^x：极小 (-1, -1/e) 与零点 (0, 0)
        var ptsX = ElemFuncAnalysis.AnalyzeCriticalPoints(s);
        Check.True(ReferenceEquals(ptsX, ElemFuncAnalysis.AnalyzeCriticalPoints(s)),
            "同 Revision 零点/极值扫描复用缓存", file: "CustomFunc");
        var minX = FindCritical(ptsX, CriticalKind.LocalMin, -1f, 0.05f, -1f / MathF.E);
        Check.True(minX.HasValue && Near(-1f / MathF.E, minX.Value.MathY, 3e-3f),
            $"x·eˣ 检出极小 (-1, -1/e)：{minX?.MathX:F3}, {minX?.MathY:F3}", file: "CustomFunc");
        Check.Equal("极小 (-1, -0.37)", minX?.Label ?? "", file: "CustomFunc");
        var zeroX = FindCritical(ptsX, CriticalKind.Zero, 0f, 0.05f, 0f);
        Check.True(zeroX.HasValue && Near(0f, zeroX.Value.MathX, 0.03f) && Near(0f, zeroX.Value.MathY, 0.02f),
            $"x·eˣ 检出零点 (0, 0)：{zeroX?.MathX:F3}, {zeroX?.MathY:F3}", file: "CustomFunc");
        Check.Equal("零点 (0, 0)", zeroX?.Label ?? "", file: "CustomFunc");

        // ln(x)/x：极大 (e, 1/e) 与零点 (1, 0)
        var sLn = MakeCustom("ln(x)/x");
        var ptsLn = ElemFuncAnalysis.AnalyzeCriticalPoints(sLn);
        var maxLn = FindCritical(ptsLn, CriticalKind.LocalMax, MathF.E, 0.06f, 1f / MathF.E);
        Check.True(maxLn.HasValue && Near(MathF.E, maxLn.Value.MathX, 0.03f)
                   && Near(1f / MathF.E, maxLn.Value.MathY, 3e-3f),
            $"ln(x)/x 检出极大 (e, 1/e)：{maxLn?.MathX:F3}, {maxLn?.MathY:F3}", file: "CustomFunc");
        Check.Equal("极大 (e, 0.37)", maxLn?.Label ?? "", file: "CustomFunc");
        var zeroLn = FindCritical(ptsLn, CriticalKind.Zero, 1f, 0.05f, 0f);
        Check.True(zeroLn.HasValue && Near(1f, zeroLn.Value.MathX, 0.03f),
            $"ln(x)/x 检出零点 (1, 0)：{zeroLn?.MathX:F3}, {zeroLn?.MathY:F3}", file: "CustomFunc");
        Check.Equal("零点 (1, 0)", zeroLn?.Label ?? "", file: "CustomFunc");

        // x^3-3x：极大 (-1, 2)、极小 (1, -2) 与 3 个零点
        var sCub = MakeCustom("x^3-3*x");
        var ptsCub = ElemFuncAnalysis.AnalyzeCriticalPoints(sCub);
        var maxCub = FindCritical(ptsCub, CriticalKind.LocalMax, -1f, 0.05f, 2f);
        var minCub = FindCritical(ptsCub, CriticalKind.LocalMin, 1f, 0.05f, -2f);
        Check.True(maxCub.HasValue && Near(-1f, maxCub.Value.MathX, 0.03f) && Near(2f, maxCub.Value.MathY, 0.03f)
                   && maxCub.Value.Label == "极大 (-1, 2)",
            $"x³-3x 检出极大 (-1, 2)：{maxCub?.MathX:F3}, {maxCub?.MathY:F3} {maxCub?.Label}", file: "CustomFunc");
        Check.True(minCub.HasValue && Near(1f, minCub.Value.MathX, 0.03f) && Near(-2f, minCub.Value.MathY, 0.03f)
                   && minCub.Value.Label == "极小 (1, -2)",
            $"x³-3x 检出极小 (1, -2)：{minCub?.MathX:F3}, {minCub?.MathY:F3} {minCub?.Label}", file: "CustomFunc");
        var zNeg = FindCritical(ptsCub, CriticalKind.Zero, -MathF.Sqrt(3f), 0.06f, 0f);
        var zMid = FindCritical(ptsCub, CriticalKind.Zero, 0f, 0.05f, 0f);
        var zPos = FindCritical(ptsCub, CriticalKind.Zero, MathF.Sqrt(3f), 0.06f, 0f);
        Check.True(zNeg.HasValue && zMid.HasValue && zPos.HasValue,
            $"x³-3x 应检出 3 个零点：neg={zNeg.HasValue} mid={zMid.HasValue} pos={zPos.HasValue}", file: "CustomFunc");
        Check.True(Near(-MathF.Sqrt(3f), zNeg?.MathX ?? 0f, 0.04f)
                   && Near(MathF.Sqrt(3f), zPos?.MathX ?? 0f, 0.04f),
            $"x³-3x 两侧零点应为 ±√3：{zNeg?.MathX:F3} / {zPos?.MathX:F3}", file: "CustomFunc");

        // 偶重零点（切于 x 轴）：x^2 在 (0, 0)
        var ptsEven = ElemFuncAnalysis.AnalyzeCriticalPoints(MakeCustom("x^2"));
        Check.True(FindCritical(ptsEven, CriticalKind.Zero, 0f, 0.05f, 0f).HasValue,
            "x² 应检出切于 x 轴的偶重零点 (0, 0)", file: "CustomFunc");

        // 垂直渐近线不误判为零点：1/x
        var ptsInv = ElemFuncAnalysis.AnalyzeCriticalPoints(MakeCustom("1/x"));
        bool invHasZero = false;
        for (int i = 0; i < ptsInv.Count; i++)
            if (ptsInv[i].Kind == CriticalKind.Zero) invHasZero = true;
        Check.True(!invHasZero, "1/x 在 x=0 的渐近线不得误报零点", file: "CustomFunc");

        // y 轴截距：exp(x) → (0, 1)
        var ptsExp = ElemFuncAnalysis.AnalyzeCriticalPoints(MakeCustom("exp(x)"));
        var yInt = FindCritical(ptsExp, CriticalKind.YIntercept, 0f, 0.01f, 1f);
        Check.True(yInt.HasValue && yInt.Value.Label == "y 截距 (0, 1)",
            $"exp(x) 应检出 y 截距 (0, 1)：{yInt?.Label}", file: "CustomFunc");

        // 图像变换兼容：x*e^x 右移 1 个单位 → 极小在 (0, -1/e)、零点在 (1, 0)
        var sShift = MakeCustom("x*exp(x)");
        sShift.SetFuncTransform(1f, 0f, 1f, 1f, 0, true);
        var ptsShift = ElemFuncAnalysis.AnalyzeCriticalPoints(sShift);
        Check.True(FindCritical(ptsShift, CriticalKind.LocalMin, 0f, 0.08f, -1f / MathF.E).HasValue
                   && FindCritical(ptsShift, CriticalKind.Zero, 1f, 0.08f, 0f).HasValue,
            "图像变换后零点/极值扫描随变换同步", file: "CustomFunc");
    }

    private static void AssertM4HorizontalScanAndSnap()
    {
        // ================= 3) 水平穿线 y=m 交点计数、相切重根与吸附 =================
        var sScan = MakeCustom("x*exp(x)");
        Check.Equal(0, ElemFuncAnalysis.SolveHorizontalIntersections(sScan, -1f).Count, file: "CustomFunc");
        var tanHits = ElemFuncAnalysis.SolveHorizontalIntersections(sScan, -1f / MathF.E);
        Check.True(tanHits.Count == 1 && tanHits[0].IsTangent && Near(-1f, tanHits[0].MathX, 0.04f)
                   && Near(-1f / MathF.E, tanHits[0].MathY, 0.03f),
            $"y=-1/e 应 1 个相切重根 (-1,-1/e)：count={tanHits.Count} x={tanHits[0].MathX:F3}", file: "CustomFunc");
        var twoHits = ElemFuncAnalysis.SolveHorizontalIntersections(sScan, -0.2f);
        Check.True(twoHits.Count == 2 && twoHits[0].MathX < twoHits[1].MathX
                   && MathF.Abs(ElemFuncCustom.Eval(sScan, twoHits[0].MathX) + 0.2f) < 0.02f
                   && MathF.Abs(ElemFuncCustom.Eval(sScan, twoHits[1].MathX) + 0.2f) < 0.02f,
            $"y=-0.2 应 2 个交点且升序：count={twoHits.Count}", file: "CustomFunc");
        var oneHit = ElemFuncAnalysis.SolveHorizontalIntersections(sScan, 0.5f);
        Check.True(oneHit.Count == 1 && !oneHit[0].IsTangent && oneHit[0].MathX > 0f
                   && Near(0.5f, oneHit[0].MathY, 0.03f),
            $"y=0.5 应 1 个交点：count={oneHit.Count} x={oneHit[0].MathX:F3}", file: "CustomFunc");

        // 默认穿线高度：优先首个非零极值的一半（x*e^x → -1/(2e)）。
        float defScan = ElemFuncAnalysis.EffectiveScanY(sScan);
        Check.True(float.IsFinite(defScan) && defScan > -3.5f && defScan < 3.5f
                   && Near(-0.5f / MathF.E, defScan, 0.05f),
            $"默认穿线高度应为首个极值一半 -1/(2e)：{defScan:F3}", file: "CustomFunc");
        Check.True(ElemFuncAnalysis.SolveHorizontalIntersections(sScan, defScan).Count == 2,
            "默认穿线高度打开即有 2 个交点", file: "CustomFunc");
        sScan.SetCustomFuncScanY(0.5f);
        Check.True(Near(0.5f, ElemFuncAnalysis.EffectiveScanY(sScan), 1e-5f), "显式穿线高度保留", file: "CustomFunc");
        sScan.SetCustomFuncScanY(99f);
        ElemFuncGeometry.LocalFrame4(sScan, out _, out _, out _, out _, out _, out float maxV0);
        Check.True(Near(maxV0, ElemFuncAnalysis.EffectiveScanY(sScan), 1e-4f), "穿线高度夹紧到可见窗口上界", file: "CustomFunc");
        sScan.SetCustomFuncScanY(float.NaN);
        Check.True(Near(defScan, ElemFuncAnalysis.EffectiveScanY(sScan), 0.05f), "NaN 穿线回到默认值", file: "CustomFunc");

        // 手柄位置：靠近 maxU 稍内侧，y = m。
        ElemFuncGeometry.LocalFrame4(sScan, out var oScan, out float unitScan, out float minU0,
            out float maxU0, out float minV0, out float maxV0b);
        var handle = ElemFuncAnalysis.ScanHandleLocal(sScan, 0.5f);
        var (hu, hv) = MathOf(sScan, handle);
        Check.True(hu > maxU0 - 0.6f && hu <= maxU0 && Near(0.5f, hv, 0.02f),
            $"穿线手柄应在右端稍内侧：({hu:F2},{hv:F2})", file: "CustomFunc");

        // 拖动吸附：极值相切 / y=0 / 自由 0.1 取整 / 夹紧。
        float midXScan = (minU0 + maxU0) * 0.5f;
        float tolSnap = MathF.Max((maxV0b - minV0) * 0.03f, 10f / unitScan);
        Vector2 ScanPtr(float yMath) => ElemFuncGeometry.ToLocal(oScan, unitScan,
            minU0, maxU0, minV0, maxV0b, midXScan, yMath);
        float mSnapMin = ElemFuncAnalysis.ScanYFromLocal(sScan,
            ScanPtr(-1f / MathF.E + tolSnap * 0.35f), out bool snappedMin, out string hintMin);
        Check.True(snappedMin && hintMin == "相切极小" && Near(-1f / MathF.E, mSnapMin, 2e-3f),
            $"靠近极小值应自动吸附相切极小：snapped={snappedMin} hint={hintMin} m={mSnapMin:F4}", file: "CustomFunc");
        float mSnapZero = ElemFuncAnalysis.ScanYFromLocal(sScan,
            ScanPtr(tolSnap * 0.35f), out bool snappedZero, out string hintZero);
        Check.True(snappedZero && hintZero == "y = 0" && Near(0f, mSnapZero, 1e-5f),
            $"靠近 y=0 应吸附并提示 y = 0：snapped={snappedZero} hint={hintZero} m={mSnapZero:F4}", file: "CustomFunc");
        float mFree = ElemFuncAnalysis.ScanYFromLocal(sScan,
            ScanPtr(1.23f), out bool snappedFree, out string hintFree);
        Check.True(!snappedFree && hintFree.Length == 0 && Near(1.2f, mFree, 1e-4f),
            $"自由拖动按 0.1 取整：snapped={snappedFree} m={mFree:F3}", file: "CustomFunc");
        float mClampLow = ElemFuncAnalysis.ScanYFromLocal(sScan,
            new Vector2(oScan.X, oScan.Y + 999f * unitScan), out bool snappedLow, out _);
        Check.True(Near(minV0, mClampLow, 1e-4f), $"向上拖出窗口夹紧到 minV：{mClampLow:F2}", file: "CustomFunc");

        Check.Equal("y = -0.37 · 1 个交点（相切）",
            ElemFuncAnalysis.FormatScanReadout(-1f / MathF.E, 1, true, "相切极小"), file: "CustomFunc");
        Check.Equal("y = 0.50 · 2 个交点",
            ElemFuncAnalysis.FormatScanReadout(0.5f, 2, false, ""), file: "CustomFunc");
        Check.True(ElemFuncAnalysis.SnapHintOfValue(sScan, -1f / MathF.E, out string snapHintVal)
                   && snapHintVal == "相切极小", "极值处静态读数识别相切", file: "CustomFunc");
        Check.True(ElemFuncAnalysis.SnapHintOfValue(sScan, 0f, out string snapHintZero)
                   && snapHintZero == "y = 0", "y=0 静态读数识别吸附", file: "CustomFunc");
    }


    [UnitTest]
    internal static void CustomFunc_M4_Actions_Flags_Handles_And_Persistence()
    {
        // ---- 标志位常量与便捷属性 ----
        Check.Equal((byte)1, Stroke.CustomFlagDerivative, file: "CustomFunc");
        Check.Equal((byte)2, Stroke.CustomFlagCriticalPoints, file: "CustomFunc");
        Check.Equal((byte)4, Stroke.CustomFlagScanLine, file: "CustomFunc");

        // ---- 三个开关 SetConicPropAction 一步撤销 / 重做，互不覆盖 ----
        var s = MakeCustom("x*exp(x)");
        var doc = new InkDocument();
        doc.AddStroke(s);
        doc.ClearHistory();
        var actDeriv = new SetConicPropAction(s, SetConicPropAction.Prop.CustomFuncShowDerivative, true);
        Check.True(actDeriv.HasChange, "开启导函数开关应有变化", file: "CustomFunc");
        actDeriv.Redo(doc);
        doc.CommitInteractive(actDeriv);
        Check.True(s.CustomFuncShowDerivative && !s.CustomFuncShowCriticalPoints && !s.CustomFuncShowScanLine
                   && s.CustomFuncFlags == Stroke.CustomFlagDerivative && doc.UndoDepth == 1,
            $"导函数开关进撤销栈：flags={s.CustomFuncFlags} undo={doc.UndoDepth}", file: "CustomFunc");
        Check.True(!new SetConicPropAction(s, SetConicPropAction.Prop.CustomFuncShowDerivative, true).HasChange,
            "同值开关不产生重复动作", file: "CustomFunc");
        Check.True(doc.Undo() && s.CustomFuncFlags == 0 && !s.CustomFuncShowDerivative && doc.UndoDepth == 0,
            "Ctrl+Z 一步关导函数", file: "CustomFunc");
        Check.True(doc.Redo() && s.CustomFuncShowDerivative && s.CustomFuncFlags == 1, "重做开导函数", file: "CustomFunc");

        var actCrit = new SetConicPropAction(s, SetConicPropAction.Prop.CustomFuncShowCriticalPoints, true);
        actCrit.Redo(doc); doc.CommitInteractive(actCrit);
        var actScan = new SetConicPropAction(s, SetConicPropAction.Prop.CustomFuncShowScanLine, true);
        actScan.Redo(doc); doc.CommitInteractive(actScan);
        Check.True(s.CustomFuncFlags == 0x07 && s.CustomFuncShowDerivative
                   && s.CustomFuncShowCriticalPoints && s.CustomFuncShowScanLine && doc.UndoDepth == 3,
            $"三开关全开 flags={s.CustomFuncFlags} undo={doc.UndoDepth}", file: "CustomFunc");
        Check.True(doc.Undo() && s.CustomFuncFlags == 0x03 && !s.CustomFuncShowScanLine, "撤销只关穿线", file: "CustomFunc");
        Check.True(doc.Undo() && s.CustomFuncFlags == 0x01 && !s.CustomFuncShowCriticalPoints, "撤销只关零点极值", file: "CustomFunc");
        Check.True(doc.Redo() && doc.Redo() && s.CustomFuncFlags == 0x07, "重做恢复三开关", file: "CustomFunc");

        // ---- CustomFuncScanY 拖动 = SetStrokeGeometryAction 一步撤销 / 重做 ----
        var pts = new List<Vector2>
        {
            new(s.Points[0].X, s.Points[0].Y),
            new(s.Points[1].X, s.Points[1].Y),
        };
        Check.True(float.IsNaN(s.CustomFuncScanY), "默认穿线高度字段为 NaN", file: "CustomFunc");
        var dragScan = new SetStrokeGeometryAction(s, pts, newFuncScanY: 0.5f);
        dragScan.Redo(doc);
        doc.CommitInteractive(dragScan);
        Check.True(Near(0.5f, s.CustomFuncScanY, 1e-5f) && doc.UndoDepth == 4,
            $"穿线拖动提交一步撤销：scanY={s.CustomFuncScanY} undo={doc.UndoDepth}", file: "CustomFunc");
        Check.True(doc.Undo() && float.IsNaN(s.CustomFuncScanY) && doc.UndoDepth == 3,
            "撤销穿线拖动回到默认 NaN", file: "CustomFunc");
        Check.True(doc.Redo() && Near(0.5f, s.CustomFuncScanY, 1e-5f), "重做穿线拖动回 0.5", file: "CustomFunc");
        var dragScan2 = new SetStrokeGeometryAction(s, pts, newFuncScanY: -0.25f);
        dragScan2.Redo(doc);
        doc.CommitInteractive(dragScan2);
        Check.True(Near(-0.25f, s.CustomFuncScanY, 1e-5f) && doc.UndoDepth == 5, "第二次拖动再记一步", file: "CustomFunc");
        Check.True(doc.Undo() && Near(0.5f, s.CustomFuncScanY, 1e-5f), "撤销第二次拖动回 0.5", file: "CustomFunc");
        doc.Redo();

        // ---- v50 存档往返 + Clone ----
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.Equal(50, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Kind == StrokeKind.CustomFunc
                   && back.CustomFuncFlags == 0x07
                   && back.CustomFuncShowDerivative && back.CustomFuncShowCriticalPoints && back.CustomFuncShowScanLine
                   && Near(-0.25f, back.CustomFuncScanY, 1e-6f),
            $"v50 往返保留 M4 三开关与穿线高度：flags={back.CustomFuncFlags} scanY={back.CustomFuncScanY}",
            file: "CustomFunc");
        var cloned = back.Clone();
        Check.True(cloned.CustomFuncFlags == 0x07 && cloned.CustomFuncShowScanLine
                   && Near(-0.25f, cloned.CustomFuncScanY, 1e-6f),
            "Clone 携带 M4 开关标志与穿线高度", file: "CustomFunc");

        // ---- 面板条目 / 标签 / Kind / IsToggleOn ----
        Check.Equal(ContextItemKind.Toggle, UnifiedShapePanel.KindOf(ContextItemId.FuncDerivative), file: "CustomFunc");
        Check.Equal(ContextItemKind.Toggle, UnifiedShapePanel.KindOf(ContextItemId.FuncCriticalPoints), file: "CustomFunc");
        Check.Equal(ContextItemKind.Toggle, UnifiedShapePanel.KindOf(ContextItemId.FuncScanLine), file: "CustomFunc");
        Check.Equal("导函数 f'(x)", UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncDerivative), file: "CustomFunc");
        Check.Equal("零点与极值", UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncCriticalPoints), file: "CustomFunc");
        Check.Equal("水平穿线 y=m", UnifiedShapePanel.ToggleLabel(s, ContextItemId.FuncScanLine), file: "CustomFunc");
        Check.True(UnifiedShapePanel.IsToggleOn(s, ContextItemId.FuncDerivative)
                   && UnifiedShapePanel.IsToggleOn(s, ContextItemId.FuncCriticalPoints)
                   && UnifiedShapePanel.IsToggleOn(s, ContextItemId.FuncScanLine),
            "IsToggleOn 读取三开关属性", file: "CustomFunc");
        Check.True(UnifiedShapePanel.TooltipNote(ContextItemId.FuncDerivative).Length > 0
                   && UnifiedShapePanel.TooltipNote(ContextItemId.FuncCriticalPoints).Length > 0
                   && UnifiedShapePanel.TooltipNote(ContextItemId.FuncScanLine).Length > 0,
            "三开关悬停说明齐全", file: "CustomFunc");

        // ---- 手柄：开穿线追加 FuncScanLine；互译 / 位置有效 ----
        var sh = MakeCustom("x*exp(x)");
        sh.ShowAxes = false;
        sh.FuncShowTangent = false;
        sh.FuncShowInterval = false;
        sh.Grid = false;
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        sh.SetCustomFuncFlags(Stroke.CustomFlagScanLine);
        int nOn = SelectionHandles.ShapeHandlesOf(sh, hs);
        bool hasScan = false;
        for (int i = 0; i < nOn; i++) if (hs[i] == ShapeHandle.FuncScanLine) hasScan = true;
        Check.True(nOn == 5 && hasScan, $"穿线开启追加 FuncScanLine 手柄：n={nOn}", file: "CustomFunc");
        Check.Equal(ShapeHandle.FuncScanLine, SelectionHandles.HandleOf(sh, SelHandle.FuncScanLine), file: "CustomFunc");
        var scanPos = SelectionHandles.ShapeHandleCanvasPosition(sh, ShapeHandle.FuncScanLine);
        Check.True(float.IsFinite(scanPos.X) && float.IsFinite(scanPos.Y), "穿线手柄位置有限", file: "CustomFunc");
        sh.SetCustomFuncFlags(0);
        Check.Equal(ShapeHandle.None, SelectionHandles.HandleOf(sh, SelHandle.FuncScanLine), file: "CustomFunc");
        int nOff = SelectionHandles.ShapeHandlesOf(sh, hs);
        Check.Equal(4, nOff, file: "CustomFunc");
    }

    [UnitTest]
    internal static void Param_SliderGeometry_Snap_And_Inverse()
    {
        // ---- 参数滑块纯几何布局 + 命中同源 + 轨道坐标反解吸附 ----
        var extra = new RectF { MinX = 100f, MinY = 200f, MaxX = 436f, MaxY = 236f }; // 336×36dp
        var lay = UnifiedShapePanel.ComputeParamSlider(extra, 1f, 5f);
        Check.True(!lay.IsEmpty
                   && Near(30f, lay.Play.MaxX - lay.Play.MinX, 0.01f)
                   && Near(28f, lay.Play.MaxY - lay.Play.MinY, 0.01f)
                   && Near(26f, lay.Minus.MaxX - lay.Minus.MinX, 0.01f)
                   && Near(26f, lay.Plus.MaxX - lay.Plus.MinX, 0.01f)
                   && Near(28f, lay.Track.MaxY - lay.Track.MinY, 0.01f)
                   && Near(38f, lay.Range.MaxX - lay.Range.MinX, 0.01f)
                   && lay.Track.MaxX - lay.Track.MinX >= 110f - 0.01f,
            $"336dp 卡片：播放 30×28 / 步进 26×28 / 轨道宽 {lay.Track.MaxX - lay.Track.MinX:F1}≥110dp / 量程 38",
            file: "CustomFunc");
        Check.True(lay.Play.MaxX <= lay.Value.MinX && lay.Value.MaxX <= lay.Minus.MinX
                   && lay.Minus.MaxX <= lay.Track.MinX && lay.Track.MaxX <= lay.Plus.MinX
                   && lay.Plus.MaxX <= lay.Range.MinX
                   && lay.Range.MaxX <= extra.MaxX + 0.01f,
            "副行槽位从左到右不重叠且不越界", file: "CustomFunc");
        float CX(in RectF r) => (r.MinX + r.MaxX) * 0.5f;
        float CY(in RectF r) => (r.MinY + r.MaxY) * 0.5f;
        Check.Equal(ParamSliderSlot.Play, UnifiedShapePanel.ParamSlotAt(lay, CX(lay.Play), CY(lay.Play)), file: "CustomFunc");
        Check.Equal(ParamSliderSlot.Minus, UnifiedShapePanel.ParamSlotAt(lay, CX(lay.Minus), CY(lay.Minus)), file: "CustomFunc");
        Check.Equal(ParamSliderSlot.Track, UnifiedShapePanel.ParamSlotAt(lay, CX(lay.Track), CY(lay.Track)), file: "CustomFunc");
        Check.Equal(ParamSliderSlot.Plus, UnifiedShapePanel.ParamSlotAt(lay, CX(lay.Plus), CY(lay.Plus)), file: "CustomFunc");
        Check.Equal(ParamSliderSlot.Range, UnifiedShapePanel.ParamSlotAt(lay, CX(lay.Range), CY(lay.Range)), file: "CustomFunc");
        Check.Equal(ParamSliderSlot.None, UnifiedShapePanel.ParamSlotAt(lay, extra.MinX + 1f, extra.MinY + 1f), file: "CustomFunc");

        Check.Near(-5f, UnifiedShapePanel.ParamAFromX(lay, lay.TrackX0, 5f), 1e-4f, file: "CustomFunc");
        Check.Near(5f, UnifiedShapePanel.ParamAFromX(lay, lay.TrackX1, 5f), 1e-4f, file: "CustomFunc");
        Check.Near(0f, UnifiedShapePanel.ParamAFromX(lay, UnifiedShapePanel.ParamXOfValue(lay, 0f, 5f), 5f), 1e-4f, file: "CustomFunc");
        Check.Near(1f, UnifiedShapePanel.ParamAFromX(lay, UnifiedShapePanel.ParamXOfValue(lay, 1f, 5f), 5f), 1e-4f, file: "CustomFunc");
        Check.Near(-1f, UnifiedShapePanel.ParamAFromX(lay, UnifiedShapePanel.ParamXOfValue(lay, -1f, 5f), 5f), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.E, UnifiedShapePanel.ParamAFromX(lay, UnifiedShapePanel.ParamXOfValue(lay, MathF.E, 5f), 5f), 1e-4f, file: "CustomFunc");
        Check.Near(-MathF.E, UnifiedShapePanel.ParamAFromX(lay, UnifiedShapePanel.ParamXOfValue(lay, -MathF.E, 5f), 5f), 1e-4f, file: "CustomFunc");

        Check.Near(0f, UnifiedShapePanel.SnapParamA(0.03f, 5f), 1e-5f, file: "CustomFunc");
        Check.Near(1f, UnifiedShapePanel.SnapParamA(1.06f, 5f), 1e-5f, file: "CustomFunc");
        Check.Near(-2f, UnifiedShapePanel.SnapParamA(-1.95f, 5f), 1e-5f, file: "CustomFunc");
        Check.Near(MathF.E, UnifiedShapePanel.SnapParamA(2.7f, 5f), 1e-5f, file: "CustomFunc");
        Check.Near(MathF.E, UnifiedShapePanel.SnapParamA(2.72f, 5f), 1e-4f, file: "CustomFunc");
        Check.Near(-MathF.E, UnifiedShapePanel.SnapParamA(-2.72f, 5f), 1e-4f, file: "CustomFunc");
        Check.Near(2f, UnifiedShapePanel.SnapParamA(2.7f, 2f), 1e-5f, file: "CustomFunc");
        Check.Near(3.1f, UnifiedShapePanel.SnapParamA(3.06f, 5f), 1e-4f, file: "CustomFunc");
        Check.Near(0.1f, UnifiedShapePanel.SnapParamA(0.13f, 5f), 1e-4f, file: "CustomFunc");

        Check.Near(10f, UnifiedShapePanel.NextParamRange(5f), 1e-5f, file: "CustomFunc");
        Check.Near(2f, UnifiedShapePanel.NextParamRange(10f), 1e-5f, file: "CustomFunc");
        Check.Near(5f, UnifiedShapePanel.NextParamRange(2f), 1e-5f, file: "CustomFunc");
        Check.Near(10f, UnifiedShapePanel.NextParamRange(float.NaN), 1e-5f, file: "CustomFunc");
        Check.Near(2f, UnifiedShapePanel.ClampParamA(5f, 2f), 1e-5f, file: "CustomFunc");
        Check.Near(-10f, UnifiedShapePanel.ClampParamA(-12f, 10f), 1e-5f, file: "CustomFunc");
        Check.Near(1.1f, UnifiedShapePanel.StepParamA(1f, 5f, 1), 1e-4f, file: "CustomFunc");
        Check.Near(0.9f, UnifiedShapePanel.StepParamA(1f, 5f, -1), 1e-4f, file: "CustomFunc");
        Check.Near(5f, UnifiedShapePanel.StepParamA(5f, 5f, 1), 1e-4f, file: "CustomFunc");
        Check.Near(-5f, UnifiedShapePanel.StepParamA(-5f, 5f, -1), 1e-4f, file: "CustomFunc");

        // 1.3 倍缩放：所有槽位等比放大，轨道仍 ≥110dp
        var extraDpi = new RectF { MinX = 100f, MinY = 200f, MaxX = 100f + 336f * 1.3f, MaxY = 200f + 36f * 1.3f };
        var layDpi = UnifiedShapePanel.ComputeParamSlider(extraDpi, 1.3f, 5f);
        Check.True(Near(30f * 1.3f, layDpi.Play.MaxX - layDpi.Play.MinX, 0.05f)
                   && Near(28f * 1.3f, layDpi.Track.MaxY - layDpi.Track.MinY, 0.05f)
                   && layDpi.Track.MaxX - layDpi.Track.MinX >= 110f * 1.3f - 0.05f,
            $"1.3 缩放：轨道宽 {layDpi.Track.MaxX - layDpi.Track.MinX:F1}", file: "CustomFunc");
    }
}
