// [职责] 初等函数（反比例 / 指数 / 对数 / 幂函数）阶段 1 纯逻辑回归：默认参数与采样数学精度、严格框内裁剪、解析式文案、v41 存档往返与 v40 回退、辅助几何接入、描点作图动画与四线对比数学。
// [测试] --unittest ElemFunc
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// 初等函数第一批（反比例 / 指数 / 对数 / 幂函数）的阶段 1 纯逻辑回归：
/// 默认参数与采样数学精度、严格框内裁剪、解析式文案、v41 存档往返与 v40 回退、辅助几何接入。
/// </summary>
internal static class UnitTestsElemFunc
{
    private static Stroke MakeFunc(Tool tool, StrokeKind kind)
    {
        var s = new Stroke
        {
            Tool = tool,
            Kind = kind,
            Color = new Color4(0f, 0f, 0f, 1f),
            Width = 2f,
        };
        // 默认局部框：半宽 = 半高 = 90，unit = 90/3.5 ≈ 25.714，视野正好 [-3.5, 3.5]。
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

    [UnitTest]
    internal static void ElemFunc_DefaultsAndMathSampling()
    {
        foreach (var kind in new[]
                 {
                     StrokeKind.Reciprocal, StrokeKind.Exponential,
                     StrokeKind.Logarithmic, StrokeKind.PowerFunc,
                 })
        {
            Check.Near(2f, ElemFuncGeometry.EffectiveParam(kind, float.NaN),
                       0.0001f, file: "ElemFunc");
            Check.Near(2f, ElemFuncGeometry.EffectiveParam(kind, 2f), 0.0001f, file: "ElemFunc");
        }
        var blank = new Stroke();
        Check.True(float.IsNaN(blank.FuncParam) && float.IsNaN(blank.FuncPointU)
                   && float.IsNaN(blank.FuncUnitLocal)
                   && !blank.FuncShowFormula && !blank.FuncShowInverse && !blank.FuncShowAreaRect,
            "新字段默认值应为 NaN / NaN / NaN / false", file: "ElemFunc");

        // 反比例 y = 2/x：左右两支独立、不跨 x=0。
        var r = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        var rb = ElemFuncGeometry.MainPolylines(r);
        Check.Equal(2, rb.Count, file: "ElemFunc");
        // 采样先右支后左支；每支整体在一侧。
        Check.True(rb[0].TrueForAll(p => MathOf(r, p).u > 0f), "右支应全部 x>0", file: "ElemFunc");
        Check.True(rb[1].TrueForAll(p => MathOf(r, p).u < 0f), "左支应全部 x<0", file: "ElemFunc");
        foreach (var b in rb)
            foreach (var p in b)
            {
                var (u, v) = MathOf(r, p);
                Check.True(MathF.Abs(u * v - 2f) < 0.05f, $"反比例应满足 xy≈2，实际 {u}*{v}", file: "ElemFunc");
            }

        // 指数 y = 2^x：过 (0,1) 与 (1,2)。
        var e = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        var eb = ElemFuncGeometry.MainPolylines(e);
        Check.Equal(1, eb.Count, file: "ElemFunc");
        bool near01 = false, near12 = false;
        foreach (var p in eb[0])
        {
            var (u, v) = MathOf(e, p);
            Check.True(v > 0f, "指数函数值域应恒正", file: "ElemFunc");
            Check.True(MathF.Abs(v - MathF.Pow(2f, u)) < 0.02f * MathF.Max(1f, v),
                $"指数采样点应满足 y=2^x，u={u} v={v}", file: "ElemFunc");
            if (Vector2.Distance(new Vector2(u, v), new Vector2(0f, 1f)) < 0.02f) near01 = true;
            if (Vector2.Distance(new Vector2(u, v), new Vector2(1f, 2f)) < 0.15f) near12 = true;
        }
        Check.True(near01, "指数采样应经过定点 (0,1)", file: "ElemFunc");
        Check.True(near12, "指数采样应经过 (1,2)", file: "ElemFunc");

        // 对数 y = log₂x：过 (1,0) 与 (2,1)。
        var l = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        var lb = ElemFuncGeometry.MainPolylines(l);
        Check.Equal(1, lb.Count, file: "ElemFunc");
        bool nearLog10 = false, nearLog21 = false;
        foreach (var p in lb[0])
        {
            var (u, v) = MathOf(l, p);
            Check.True(u > 0f, "对数函数定义域应 x>0", file: "ElemFunc");
            Check.True(MathF.Abs(u - MathF.Pow(2f, v)) < 0.02f * MathF.Max(1f, u),
                $"对数采样点应满足 x=2^y，u={u} v={v}", file: "ElemFunc");
            if (Vector2.Distance(new Vector2(u, v), new Vector2(1f, 0f)) < 0.02f) nearLog10 = true;
            if (Vector2.Distance(new Vector2(u, v), new Vector2(2f, 1f)) < 0.15f) nearLog21 = true;
        }
        Check.True(nearLog10, "对数采样应经过定点 (1,0)", file: "ElemFunc");
        Check.True(nearLog21, "对数采样应经过 (2,1)", file: "ElemFunc");
        AssertPowerSampling();
    }

    private static void AssertPowerSampling()
    {
        // 幂函数 y = x^(1/3)：全实数域，覆盖负半轴，用 y 反解 x = y³。
        var cube = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        cube.FuncParam = 1f / 3f;
        var cb = ElemFuncGeometry.MainPolylines(cube);
        Check.Equal(1, cb.Count, file: "ElemFunc");
        bool neg = false, pos = false;
        foreach (var p in cb[0])
        {
            var (u, v) = MathOf(cube, p);
            Check.True(MathF.Abs(u - v * v * v) < 0.02f * MathF.Max(1f, MathF.Abs(u)) + 0.002f,
                $"立方根采样应满足 x=y³，u={u} v={v}", file: "ElemFunc");
            if (u < -0.2f) neg = true;
            if (u > 0.2f) pos = true;
        }
        Check.True(neg && pos, "x^(1/3) 应覆盖正负半轴", file: "ElemFunc");

        // 幂函数 y = x^(1/2)：仅非负。
        var sqrt = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        sqrt.FuncParam = 0.5f;
        var sb = ElemFuncGeometry.MainPolylines(sqrt);
        Check.Equal(1, sb.Count, file: "ElemFunc");
        foreach (var p in sb[0])
        {
            var (u, v) = MathOf(sqrt, p);
            Check.True(u >= -0.002f && v >= -0.002f, "x^(1/2) 应仅非负", file: "ElemFunc");
            Check.True(MathF.Abs(u - v * v) < 0.02f * MathF.Max(1f, u),
                $"平方根采样应满足 x=y²，u={u} v={v}", file: "ElemFunc");
        }

        // 幂函数 y = x^(-1)：两支分离，绝不跨 x=0。
        var inv = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        inv.FuncParam = -1f;
        var ib = ElemFuncGeometry.MainPolylines(inv);
        Check.Equal(2, ib.Count, file: "ElemFunc");
        bool sawRight = false, sawLeft = false;
        foreach (var b in ib)
        {
            bool allPos = b.TrueForAll(p => MathOf(inv, p).u > 0f);
            bool allNeg = b.TrueForAll(p => MathOf(inv, p).u < 0f);
            Check.True(allPos || allNeg, "x^(-1) 每支只能在一侧", file: "ElemFunc");
            sawRight |= allPos; sawLeft |= allNeg;
            foreach (var p in b)
            {
                var (u, v) = MathOf(inv, p);
                Check.True(MathF.Abs(u * v - 1f) < 0.05f,
                    $"x^(-1) 采样应满足 xy≈1，u={u} v={v}", file: "ElemFunc");
            }
        }
        Check.True(sawRight && sawLeft, "x^(-1) 应同时有左右两支", file: "ElemFunc");

        // 默认幂函数 y = x²：全实数域、偶函数（y>=0）。
        var sq = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        var sqb = ElemFuncGeometry.MainPolylines(sq);
        Check.Equal(1, sqb.Count, file: "ElemFunc");
        bool sqNeg = false, sqPos = false;
        foreach (var p in sqb[0])
        {
            var (u, v) = MathOf(sq, p);
            Check.True(v >= -0.01f, "x² 值域应非负", file: "ElemFunc");
            Check.True(MathF.Abs(v - u * u) < 0.05f * MathF.Max(1f, v),
                $"x² 采样应满足 y=x²，u={u} v={v}", file: "ElemFunc");
            if (u < -0.2f) sqNeg = true;
            if (u > 0.2f) sqPos = true;
        }
        Check.True(sqNeg && sqPos, "x² 应覆盖左右两侧", file: "ElemFunc");
    }

    [UnitTest]
    internal static void ElemFunc_ClippingStrictInsideBox_AndParamRanges()
    {
        // 参数边界：k 极值、a 两端与禁区、α 两端与分数值。
        Check.Near(0.25f, ElemFuncGeometry.EffectiveParam(StrokeKind.Reciprocal, 0f), 1e-4f, file: "ElemFunc");
        Check.Near(-12f, ElemFuncGeometry.EffectiveParam(StrokeKind.Reciprocal, -99f), 1e-4f, file: "ElemFunc");
        float belowOne = ElemFuncGeometry.EffectiveParam(StrokeKind.Exponential, 0.95f);
        float aboveOne = ElemFuncGeometry.EffectiveParam(StrokeKind.Exponential, 1.05f);
        Check.True(belowOne <= 0.92f + 1e-5f && aboveOne >= 1.08f - 1e-5f,
            $"底数应避开 [0.92,1.08]，实际 {belowOne} / {aboveOne}", file: "ElemFunc");
        Check.Near(10f, ElemFuncGeometry.EffectiveParam(StrokeKind.Logarithmic, 99f), 1e-4f, file: "ElemFunc");
        Check.Near(4f, ElemFuncGeometry.EffectiveParam(StrokeKind.PowerFunc, 9f), 1e-4f, file: "ElemFunc");

        var cases = new (Tool Tool, StrokeKind Kind, float Param)[]
        {
            (Tool.Reciprocal, StrokeKind.Reciprocal, 12f),
            (Tool.Reciprocal, StrokeKind.Reciprocal, -12f),
            (Tool.Reciprocal, StrokeKind.Reciprocal, 0.25f),
            (Tool.Reciprocal, StrokeKind.Reciprocal, -0.25f),
            (Tool.Exponential, StrokeKind.Exponential, 10f),
            (Tool.Exponential, StrokeKind.Exponential, 0.1f),
            (Tool.Exponential, StrokeKind.Exponential, 0.92f),
            (Tool.Exponential, StrokeKind.Exponential, 1.08f),
            (Tool.Logarithmic, StrokeKind.Logarithmic, 10f),
            (Tool.Logarithmic, StrokeKind.Logarithmic, 0.1f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, 3.4f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, 4f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, -3f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, -2f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, -1f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, -0.5f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, 1f / 3f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, 0.5f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, 0.7f),
            (Tool.PowerFunc, StrokeKind.PowerFunc, -0.7f),
        };
        foreach (var c in cases)
        {
            var s = MakeFunc(c.Tool, c.Kind);
            s.FuncParam = c.Param;
            var box = ElemFuncGeometry.BoxLocal(s);
            var branches = ElemFuncGeometry.MainPolylines(s);
            Check.True(branches.Count >= 1, $"{c.Kind} param={c.Param} 应有采样", file: "ElemFunc");
            foreach (var b in branches)
            {
                Check.True(b.Count >= 2, $"{c.Kind} param={c.Param} 每支至少两点", file: "ElemFunc");
                foreach (var p in b)
                {
                    Check.True(float.IsFinite(p.X) && float.IsFinite(p.Y),
                        $"{c.Kind} param={c.Param} 不允许 NaN/Inf", file: "ElemFunc");
                    Check.True(p.X >= box.MinX - 1e-2f && p.X <= box.MaxX + 1e-2f
                               && p.Y >= box.MinY - 1e-2f && p.Y <= box.MaxY + 1e-2f,
                        $"{c.Kind} param={c.Param} 采样点越出局部框：{p} box={box.MinX},{box.MinY}-{box.MaxX},{box.MaxY}",
                        file: "ElemFunc");
                }
            }
            if (c.Kind == StrokeKind.Reciprocal)
            {
                Check.Equal(2, branches.Count, file: "ElemFunc");
                Check.True(branches[0].TrueForAll(p => MathOf(s, p).u > 0f)
                           && branches[1].TrueForAll(p => MathOf(s, p).u < 0f),
                    $"反比例 param={c.Param} 两支应分居 x=0 两侧", file: "ElemFunc");
            }
        }
    }

    [UnitTest]
    internal static void ElemFunc_FormulaFormatting()
    {
        Check.Equal("y = 2/x", ElemFuncGeometry.FormatFormula(StrokeKind.Reciprocal, float.NaN),
            file: "ElemFunc");
        Check.Equal("y = -3/x", ElemFuncGeometry.FormatFormula(StrokeKind.Reciprocal, -3f),
            file: "ElemFunc");
        Check.Equal("y = 2^x", ElemFuncGeometry.FormatFormula(StrokeKind.Exponential, 2f),
            file: "ElemFunc");
        Check.Equal("y = (1/2)^x", ElemFuncGeometry.FormatFormula(StrokeKind.Exponential, 0.5f),
            file: "ElemFunc");
        Check.Equal("y = e^x", ElemFuncGeometry.FormatFormula(StrokeKind.Exponential, MathF.E),
            file: "ElemFunc");
        Check.Equal("y = log₂x", ElemFuncGeometry.FormatFormula(StrokeKind.Logarithmic, 2f),
            file: "ElemFunc");
        Check.Equal("y = log_(1/2) x",
            ElemFuncGeometry.FormatFormula(StrokeKind.Logarithmic, 0.5f), file: "ElemFunc");
        Check.Equal("y = ln x", ElemFuncGeometry.FormatFormula(StrokeKind.Logarithmic, MathF.E),
            file: "ElemFunc");
        Check.Equal("y = x²", ElemFuncGeometry.FormatFormula(StrokeKind.PowerFunc, 2f),
            file: "ElemFunc");
        Check.Equal("y = x^(1/2)", ElemFuncGeometry.FormatFormula(StrokeKind.PowerFunc, 0.5f),
            file: "ElemFunc");
        Check.Equal("y = x^(1/3)", ElemFuncGeometry.FormatFormula(StrokeKind.PowerFunc, 1f / 3f),
            file: "ElemFunc");
        Check.Equal("y = x⁻¹", ElemFuncGeometry.FormatFormula(StrokeKind.PowerFunc, -1f),
            file: "ElemFunc");
        Check.Equal("y = x⁻²", ElemFuncGeometry.FormatFormula(StrokeKind.PowerFunc, -2f),
            file: "ElemFunc");
        Check.Equal("y = x³", ElemFuncGeometry.FormatFormula(StrokeKind.PowerFunc, 3f),
            file: "ElemFunc");

        var s = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        s.FuncParam = float.NaN;
        Check.Equal("y = log₂x", ElemFuncGeometry.FormatFormula(s), file: "ElemFunc");
    }

    [UnitTest]
    internal static void ElemFunc_SerializerV41_RoundTrip_And_V40Fallback_And_Clone()
    {
        var s = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        s.ShowAxes = true;
        s.ShowAsymptotes = false;
        s.FuncParam = 3.25f;
        s.FuncPointU = 0.75f;
        s.FuncShowFormula = true;
        s.FuncShowInverse = true;
        s.FuncShowAreaRect = false;

        var clone = s.Clone();
        Check.True(clone.ShowAxes && !clone.ShowAsymptotes
                   && MathF.Abs(clone.FuncParam - 3.25f) < 1e-4f
                   && MathF.Abs(clone.FuncPointU - 0.75f) < 1e-4f
                   && clone.FuncShowFormula && clone.FuncShowInverse && !clone.FuncShowAreaRect,
            "Clone 应复制初等函数 5 个字段与 ShowAxes/ShowAsymptotes", file: "ElemFunc");

        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Tool == Tool.Exponential && back.Kind == StrokeKind.Exponential
                   && back.ShowAxes && !back.ShowAsymptotes
                   && back.FuncShowFormula && back.FuncShowInverse && !back.FuncShowAreaRect,
            "v41 初等函数属性应完整往返", file: "InkSerializer");
        Check.Near(3.25f, back.FuncParam, 0.0001f, file: "InkSerializer");
        Check.Near(0.75f, back.FuncPointU, 0.0001f, file: "InkSerializer");

        // 另一组 flags：只开面积矩形；NaN 动点参数原样往返。
        var s2 = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        s2.FuncParam = -4.5f;
        s2.FuncPointU = float.NaN;
        s2.FuncShowFormula = false;
        s2.FuncShowInverse = false;
        s2.FuncShowAreaRect = true;
        var back2 = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { s2 }), out _)[0];
        Check.True(back2.FuncShowAreaRect && !back2.FuncShowFormula && !back2.FuncShowInverse,
            "v41 flags 单独位应往返", file: "InkSerializer");
        Check.Near(-4.5f, back2.FuncParam, 0.0001f, file: "InkSerializer");
        Check.True(float.IsNaN(back2.FuncPointU), "v41 NaN 动点参数应保持 NaN", file: "InkSerializer");

        // 默认 NaN / false 也原样往返。
        var s3 = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        var back3 = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { s3 }), out _)[0];
        Check.True(float.IsNaN(back3.FuncParam) && float.IsNaN(back3.FuncPointU)
                   && !back3.FuncShowFormula && !back3.FuncShowInverse && !back3.FuncShowAreaRect,
            "v41 默认 NaN / false 应往返", file: "InkSerializer");

        // v40 回退：v41(9)+v42(4)+v43(8)+v44(9)+v45(6)+v46(12)+v47(5)=53 字节；截掉并改版本号 40，模拟 v40 文件。
        byte[] v40 = blob.AsSpan(0, blob.Length - 53).ToArray();
        BitConverter.GetBytes(40).CopyTo(v40, 4);
        var old = InkSerializer.LoadStrokes(v40, out _)[0];
        Check.True(old.Tool == Tool.Exponential && old.Kind == StrokeKind.Exponential
                   && old.ShowAxes && !old.ShowAsymptotes,
            "v40 旧文件既有字段应不错位", file: "InkSerializer");
        Check.True(float.IsNaN(old.FuncParam) && float.IsNaN(old.FuncPointU)
                   && float.IsNaN(old.FuncUnitLocal)
                   && !old.FuncShowFormula && !old.FuncShowInverse && !old.FuncShowAreaRect,
            "v40 旧文件读到的初等函数新字段应回退 NaN / false", file: "InkSerializer");
    }

    [UnitTest]
    internal static void ElemFunc_SerializerV42_RoundTrip_And_V41Fallback()
    {
        var s = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        s.FuncParam = 2f;
        s.FuncUnitLocal = 37.5f;
        s.FuncShowFormula = true;

        var clone = s.Clone();
        Check.Near(37.5f, clone.FuncUnitLocal, 0.0001f, file: "ElemFunc");
        Check.Near(2f, clone.FuncParam, 0.0001f, file: "ElemFunc");

        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        int version = BitConverter.ToInt32(blob, 4);
        Check.Equal(InkSerializer.FormatVersion, version, file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.Near(37.5f, back.FuncUnitLocal, 0.0001f, file: "InkSerializer");
        Check.Near(2f, back.FuncParam, 0.0001f, file: "InkSerializer");
        Check.True(back.FuncShowFormula, "v42 往返保留初等函数 flags", file: "InkSerializer");

        // 未锁定（NaN）原样往返。
        var s2 = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        var back2 = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { s2 }), out _)[0];
        Check.True(float.IsNaN(back2.FuncUnitLocal), "v42 未锁定 NaN 应保持 NaN", file: "InkSerializer");

        // v41 回退：v42(4)+v43(8)+v44(9)+v45(6)+v46(12)+v47(5)=44 字节；截掉并改版本号 41，模拟 v41 文件。
        byte[] v41 = blob.AsSpan(0, blob.Length - 44).ToArray();
        BitConverter.GetBytes(41).CopyTo(v41, 4);
        var old = InkSerializer.LoadStrokes(v41, out _)[0];
        Check.True(old.Kind == StrokeKind.Reciprocal && old.FuncShowFormula
                   && MathF.Abs(old.FuncParam - 2f) < 1e-4f,
            "v41 旧文件既有字段应不错位", file: "InkSerializer");
        Check.True(float.IsNaN(old.FuncUnitLocal),
            "v41 旧文件读到的 FuncUnitLocal 应回退 NaN（自动格距）", file: "InkSerializer");
    }

    [UnitTest]
    internal static void ElemFunc_AuxGeometry_AndAxesSupport()
    {
        var e = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        e.ShowAxes = true;
        e.Grid = true;
        e.ShowAsymptotes = true;
        e.FuncShowInverse = true;

        Check.True(ConicAuxGeometry.IsElemFunc(e) && ConicAuxGeometry.IsPilotOrFunc(e)
                   && !ConicAuxGeometry.IsPilot(e), "初等函数应接入辅助几何但不算圆锥试点", file: "ElemFunc");
        var axes = ConicAuxGeometry.AxesPolylines(e);
        Check.True(axes.Count >= 4, "开坐标系应有两条轴 + 双 V 箭头", file: "ElemFunc");
        Check.True(ConicAuxGeometry.AxesGridPolylines(e).Count > 0, "开网格应有格线", file: "ElemFunc");
        Check.True(ElemFuncGeometry.AsymptoteLines(e).Count == 1, "指数函数渐近线应为 y=0", file: "ElemFunc");
        Check.True(ElemFuncGeometry.InversePolylines(e).Count == 1, "指数函数应能采样同底反函数", file: "ElemFunc");
        Check.True(ElemFuncGeometry.TryDiagonalLocal(e, out var da, out var db)
                   && MathF.Abs((da.X - e.Points[0].X) + (da.Y - e.Points[0].Y)) < 0.01f,
            "y=x 对角线端点应满足屏幕坐标 x 增量与 y 增量相反", file: "ElemFunc");

        var invBranches = ElemFuncGeometry.InversePolylines(e);
        foreach (var p in invBranches[0])
        {
            var (u, v) = MathOf(e, p);
            Check.True(MathF.Abs(u - MathF.Pow(2f, v)) < 0.05f * MathF.Max(1f, u),
                "指数反函数镜像应满足 x=2^y", file: "ElemFunc");
        }

        // 反比例面积矩形：由 P 向两轴作垂线，面积 = |k| = 2。
        var r = MakeFunc(Tool.Reciprocal, StrokeKind.Reciprocal);
        r.FuncParam = 2f;
        r.ShowAsymptotes = true;
        r.FuncShowAreaRect = true;
        Check.True(ElemFuncGeometry.AsymptoteLines(r).Count == 2, "反比例渐近线应为两轴", file: "ElemFunc");
        var rect = ElemFuncGeometry.ReciprocalAreaRectLocal(r);
        Check.Equal(5, rect.Count, file: "ElemFunc");
        Check.True(Vector2.Distance(rect[0], rect[4]) < 0.001f, "面积矩形应闭合", file: "ElemFunc");
        var pMath = MathOf(r, ElemFuncGeometry.PointLocal(r));
        float area = MathF.Abs(pMath.u * pMath.v);
        Check.Near(2f, area, 0.05f, file: "ElemFunc");

        // 幂函数负 α：渐近线两轴；正 α：没有渐近线。
        var neg = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        neg.FuncParam = -1f;
        Check.Equal(2, ElemFuncGeometry.AsymptoteLines(neg).Count, file: "ElemFunc");
        var pos = MakeFunc(Tool.PowerFunc, StrokeKind.PowerFunc);
        pos.FuncParam = 2f;
        Check.Equal(0, ElemFuncGeometry.AsymptoteLines(pos).Count, file: "ElemFunc");

        // PanelKeepOutLocal 恒包含坐标轴范围：ShowAxes 开/关两个 bounds 一致（面板不跳）。
        var pinned = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        pinned.ShowAxes = true;
        pinned.FuncShowInverse = true;
        var unpinned = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        unpinned.ShowAxes = false;
        unpinned.FuncShowInverse = true;
        var k1 = ConicAuxGeometry.PanelKeepOutLocal(pinned);
        var k2 = ConicAuxGeometry.PanelKeepOutLocal(unpinned);
        Check.Near(k1.MinX, k2.MinX, 0.05f, file: "ElemFunc");
        Check.Near(k1.MaxX, k2.MaxX, 0.05f, file: "ElemFunc");
        Check.Near(k1.MinY, k2.MinY, 0.05f, file: "ElemFunc");
        Check.Near(k1.MaxY, k2.MaxY, 0.05f, file: "ElemFunc");

        // 辅助层外接应覆盖超出局部框的渐近线；熔墨与轮廓均可产出。
        var aux = e.AuxLocalBounds();
        var box = ElemFuncGeometry.BoxLocal(e);
        Check.True(!aux.IsEmpty && aux.MaxX > box.MaxX - 0.01f && aux.MaxY > box.MaxY - 0.01f,
            "辅助层外接应含渐近线超出框边的部分", file: "ElemFunc");
        var pieces = e.MeltToInkParts();
        Check.True(pieces.Count > 0, "初等函数应能熔墨", file: "ElemFunc");
        Check.True(pieces.TrueForAll(m => m.ExactPolyline), "熔墨片段应全部 ExactPolyline", file: "ElemFunc");
        Check.True(e.ShapeOutline().Count > 0, "初等函数应能产出轮廓折线", file: "ElemFunc");
    }

    [UnitTest]
    internal static void ElemFunc_CatalogCards_AndToolNames()
    {
        var labels = new (Tool Tool, string Label)[]
        {
            (Tool.Reciprocal, "反比例函数"),
            (Tool.Exponential, "指数函数"),
            (Tool.Logarithmic, "对数函数"),
            (Tool.PowerFunc, "幂函数"),
        };
        foreach (var (tool, label) in labels)
        {
            Check.Equal(label, ToolNames.Of(tool), file: "ToolNames");
            var card = Array.Find(ShapeCatalog.All,
                p => p.Tool == tool && p.Label == label && p.Group == ShapeGroup.Curve);
            Check.True(card != null, $"图形目录应含「{label}」卡", file: "ShapeCatalog");
            var preview = ShapePreview.Create(card);
            StrokeKind kind = tool switch
            {
                Tool.Reciprocal => StrokeKind.Reciprocal,
                Tool.Exponential => StrokeKind.Exponential,
                Tool.Logarithmic => StrokeKind.Logarithmic,
                Tool.PowerFunc => StrokeKind.PowerFunc,
                _ => StrokeKind.Freehand,
            };
            Check.True(preview.Tool == tool && preview.Kind == kind && preview.PreviewNoAux,
                $"「{label}」小样应为对应工具的真实笔迹且不塞辅助线", file: "ShapePreview");
            Check.True(preview.MeltToInkParts().Count > 0, $"「{label}」小样应能熔墨", file: "ShapePreview");
        }
    }

    private static float PolylineLengthOf(List<Vector2> pts)
    {
        float sum = 0f;
        for (int i = 1; i < pts.Count; i++) sum += Vector2.Distance(pts[i - 1], pts[i]);
        return sum;
    }

    [UnitTest]
    internal static void ElemFunc_PlotDemo_Samples_TraceProgress_And_Clamping()
    {
        // ---- 指数 y=2^x：样本 (-2,0.25)(-1,0.5)(0,1)(1,2)，(2,4) 越出局部框被过滤 ----
        var e = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        var eb = ElemFuncGeometry.BoxLocal(e);
        var es = ElemFuncDemo.PlotSamplePoints(e);
        Check.True(es.Count == 4, $"指数描点应为 4 个框内样本，实际 {es.Count}", file: "ElemFunc");
        bool eKey = false, eNeg1 = false, ePos1 = false;
        foreach (var sm in es)
        {
            var (mu, mv) = MathOf(e, sm.Local);
            Check.True(MathF.Abs(mu - sm.U) < 0.01f && MathF.Abs(mv - sm.V) < 0.01f,
                $"指数样本 Local 应为数学点 ({sm.U},{sm.V}) 的映射，实际 ({mu:F2},{mv:F2})", file: "ElemFunc");
            Check.True(sm.Local.X >= eb.MinX - 0.01f && sm.Local.X <= eb.MaxX + 0.01f
                       && sm.Local.Y >= eb.MinY - 0.01f && sm.Local.Y <= eb.MaxY + 0.01f
                       && MathF.Abs(sm.U) <= 3.501f && sm.V <= 3.501f,
                $"指数样本应在局部框内：({sm.U},{sm.V})", file: "ElemFunc");
            Check.True(MathF.Abs(sm.V - MathF.Pow(2f, sm.U)) < 0.02f * MathF.Max(1f, sm.V),
                $"指数样本应满足 y=2^x：({sm.U},{sm.V})", file: "ElemFunc");
            if (sm.IsKey)
            {
                eKey = true;
                Check.True(MathF.Abs(sm.U) < 1e-4f && MathF.Abs(sm.V - 1f) < 1e-4f
                           && sm.Label == "(0, 1)",
                    "指数定点应为 (0,1) 且坐标文案干净", file: "ElemFunc");
            }
            if (sm.Label == "(-1, 0.5)") eNeg1 = true;
            if (sm.Label == "(1, 2)") ePos1 = true;
        }
        Check.True(eKey && eNeg1 && ePos1, "指数样本必含定点 (0,1)，含 (-1, 0.5) / (1, 2)", file: "ElemFunc");

        // ---- 指数 a=1/2：递减一侧样本也在框内且过定点 ----
        var eh = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        eh.FuncParam = 0.5f;
        var ehs = ElemFuncDemo.PlotSamplePoints(eh);
        Check.True(ehs.Count >= 3 && ehs.Exists(x => x.IsKey && MathF.Abs(x.U) < 1e-4f),
            "a=1/2 描点应含定点 (0,1)", file: "ElemFunc");
        foreach (var sm in ehs)
            Check.True(MathF.Abs(sm.V - MathF.Pow(0.5f, sm.U)) < 0.02f * MathF.Max(1f, sm.V),
                $"a=1/2 样本应满足 y=(1/2)^x：({sm.U},{sm.V})", file: "ElemFunc");

        // ---- 对数 y=log₂x：按 y=-2,-1,0,1 取 (0.25,-2)(0.5,-1)(1,0)(2,1)，(4,2) 越框 ----
        var l = MakeFunc(Tool.Logarithmic, StrokeKind.Logarithmic);
        var ls = ElemFuncDemo.PlotSamplePoints(l);
        Check.True(ls.Count == 4, $"对数描点应为 4 个框内样本，实际 {ls.Count}", file: "ElemFunc");
        bool lKey = false, lFirst = false, lLast = false;
        for (int i = 0; i < ls.Count; i++)
        {
            var sm = ls[i];
            Check.True(MathF.Abs(sm.U - MathF.Pow(2f, sm.V)) < 0.02f * MathF.Max(1f, sm.U)
                       && sm.U >= -0.01f && sm.U <= 3.501f && MathF.Abs(sm.V) <= 3.501f,
                $"对数样本应满足 x=2^y 且不越界：({sm.U},{sm.V})", file: "ElemFunc");
            if (i > 0) Check.True(ls[i - 1].V < sm.V, "对数描点应按 y 递增排列", file: "ElemFunc");
            if (sm.IsKey)
            {
                lKey = true;
                Check.True(MathF.Abs(sm.U - 1f) < 1e-4f && MathF.Abs(sm.V) < 1e-4f
                           && sm.Label == "(1, 0)",
                    "对数定点应为 (1,0) 且坐标文案干净", file: "ElemFunc");
            }
            if (sm.Label == "(0.25, -2)") lFirst = true;
            if (sm.Label == "(2, 1)") lLast = true;
        }
        Check.True(lKey && lFirst && lLast, "对数样本必含定点 (1,0)，含 (0.25,-2) / (2,1)", file: "ElemFunc");

        // ---- 动画进度：Phase1 逐点、Phase2 连线比例、Phase3 成图 ----
        Check.Equal(1, ElemFuncDemo.PlotPhase(0f), file: "ElemFunc");
        Check.Equal(2, ElemFuncDemo.PlotPhase(0.48f), file: "ElemFunc");
        Check.Equal(3, ElemFuncDemo.PlotPhase(0.92f), file: "ElemFunc");
        Check.Equal(1, ElemFuncDemo.VisiblePlotSampleCount(4, 0f), file: "ElemFunc");
        Check.Equal(2, ElemFuncDemo.VisiblePlotSampleCount(4, 0.12f), file: "ElemFunc");
        Check.Equal(3, ElemFuncDemo.VisiblePlotSampleCount(4, 0.24f), file: "ElemFunc");
        Check.Equal(4, ElemFuncDemo.VisiblePlotSampleCount(4, 0.36f), file: "ElemFunc");
        Check.Equal(4, ElemFuncDemo.VisiblePlotSampleCount(4, 0.48f), file: "ElemFunc");
        Check.Near(0.5f, ElemFuncDemo.PlotTraceRatio(0.70f), 0.001f, file: "ElemFunc");
        Check.Near(1f, ElemFuncDemo.PlotTraceRatio(0.92f), 0.001f, file: "ElemFunc");

        Check.Equal(0, ElemFuncDemo.PlotTraceLocal(e, 0.2f).Count, file: "ElemFunc");
        var tStart = ElemFuncDemo.PlotTraceLocal(e, 0.48f);
        var tA = ElemFuncDemo.PlotTraceLocal(e, 0.60f);
        var tB = ElemFuncDemo.PlotTraceLocal(e, 0.80f);
        var tFull = ElemFuncDemo.PlotTraceLocal(e, 0.92f);
        float lenA = PolylineLengthOf(tA), lenB = PolylineLengthOf(tB), lenFull = PolylineLengthOf(tFull);
        Check.True(tStart.Count == 1 && lenA > 0.05f && lenB > lenA && lenFull > lenB,
            $"指数连线进度应单调增长：{lenA:F2} < {lenB:F2} < {lenFull:F2}", file: "ElemFunc");
        var expFull = ElemFuncGeometry.MainPolylines(e)[0];
        Check.True(tFull.Count == expFull.Count
                   && Vector2.Distance(tFull[0], expFull[0]) < 0.01f
                   && Vector2.Distance(tFull[tFull.Count - 1], expFull[expFull.Count - 1]) < 0.01f,
            "Phase3 指数连线应覆盖整条主曲线", file: "ElemFunc");
        var (e0u, _) = MathOf(e, tFull[0]);
        var (e1u, _) = MathOf(e, tFull[tFull.Count - 1]);
        Check.True(e1u > e0u, "指数连线应从左向右描", file: "ElemFunc");

        var lFull = ElemFuncDemo.PlotTraceLocal(l, 0.92f);
        var logFull = ElemFuncGeometry.MainPolylines(l)[0];
        Check.True(lFull.Count == logFull.Count, "Phase3 对数连线应覆盖整条主曲线", file: "ElemFunc");
        float logLenA = PolylineLengthOf(ElemFuncDemo.PlotTraceLocal(l, 0.60f));
        float logLenB = PolylineLengthOf(ElemFuncDemo.PlotTraceLocal(l, 0.80f));
        Check.True(logLenB > logLenA && logLenA > 0.05f, "对数连线进度应单调增长", file: "ElemFunc");
        var (_, l0v) = MathOf(l, lFull[0]);
        var (_, l1v) = MathOf(l, lFull[lFull.Count - 1]);
        Check.True(l1v > l0v, "对数连线应从下向上描", file: "ElemFunc");

        Check.Near(0.25f, ElemFuncDemo.Wrap01(1.25f), 1e-4f, file: "ElemFunc");
        Check.Near(0.75f, ElemFuncDemo.Wrap01(-0.25f), 1e-4f, file: "ElemFunc");
        var adv = MakeFunc(Tool.Exponential, StrokeKind.Exponential);
        int rev = adv.Revision;
        ElemFuncDemo.Enter(adv);
        Check.True(adv.ConicDemoOn && adv.Revision > rev && adv.ConicDemoParam < 0.01f,
            "指数进演示从描点起点开始且 Revision 抬升", file: "ElemFunc");
        ElemFuncDemo.Advance(adv, 0.55f);
        Check.Near(0.1f, adv.ConicDemoParam, 0.01f, file: "ElemFunc");
        adv.ConicDemoParam = 0.99f;
        ElemFuncDemo.Advance(adv, 0.55f);
        Check.Near(0.09f, adv.ConicDemoParam, 0.01f, file: "ElemFunc");
    }
}
