// [测试] --unittest ElemFuncBatch2
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// 初等函数第二批（一次函数 / 二次函数 / 对勾函数）纯逻辑回归：
/// 采样精度与精确裁剪、辅助线 / 对称轴 / 斜渐近线、关键点、公式、手柄反解与一步撤销、
/// 面板布局 / 演示读数 / 强制项、v43 序列化与 v42 回退。
/// </summary>
internal static class UnitTestsElemFuncBatch2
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

    private static bool InBox(Stroke s, Vector2 p, float tol = 0.02f)
    {
        var box = ElemFuncGeometry.BoxLocal(s);
        return p.X >= box.MinX - tol && p.X <= box.MaxX + tol
            && p.Y >= box.MinY - tol && p.Y <= box.MaxY + tol;
    }

    [UnitTest]
    internal static void ElemFuncBatch2_Defaults_LinearAndQuadratic_Sampling()
    {
        Check.Near(1f, ElemFuncGeometry.EffectiveParam(StrokeKind.Linear, float.NaN), 1e-4f, file: "Batch2");
        Check.Near(1f, ElemFuncGeometry.EffectiveParamB(StrokeKind.Linear, float.NaN), 1e-4f, file: "Batch2");
        Check.Near(1f, ElemFuncGeometry.EffectiveParam(StrokeKind.Quadratic, float.NaN), 1e-4f, file: "Batch2");
        Check.Near(0f, ElemFuncGeometry.EffectiveParamB(StrokeKind.Quadratic, float.NaN), 1e-4f, file: "Batch2");
        Check.Near(-1f, ElemFuncGeometry.EffectiveParamC(StrokeKind.Quadratic, float.NaN), 1e-4f, file: "Batch2");
        Check.Near(1f, ElemFuncGeometry.EffectiveParam(StrokeKind.CheckFunc, float.NaN), 1e-4f, file: "Batch2");
        Check.Near(1f, ElemFuncGeometry.EffectiveParamB(StrokeKind.CheckFunc, float.NaN), 1e-4f, file: "Batch2");
        Check.Near(0.1f, ElemFuncGeometry.EffectiveParam(StrokeKind.Quadratic, 0f), 1e-4f, file: "Batch2");
        Check.Near(-0.1f, ElemFuncGeometry.EffectiveParam(StrokeKind.Quadratic, -0.05f), 1e-4f, file: "Batch2");
        Check.Near(-6f, ElemFuncGeometry.EffectiveParam(StrokeKind.Quadratic, -99f), 1e-4f, file: "Batch2");
        Check.Near(12f, ElemFuncGeometry.EffectiveParamB(StrokeKind.Linear, 99f), 1e-4f, file: "Batch2");
        Check.Near(0.2f, ElemFuncGeometry.EffectiveParam(StrokeKind.CheckFunc, 0f), 1e-4f, file: "Batch2");
        Check.Near(12f, ElemFuncGeometry.EffectiveParamB(StrokeKind.CheckFunc, 99f), 1e-4f, file: "Batch2");

        // 一次函数 y = x + 1：单支，满足 v = kx + b，两端严丝合缝落在框边。
        var lin = MakeFunc(Tool.Linear, StrokeKind.Linear);
        var lb = ElemFuncGeometry.MainPolylines(lin);
        Check.Equal(1, lb.Count, file: "Batch2");
        foreach (var p in lb[0])
        {
            var (u, v) = MathOf(lin, p);
            Check.True(Near(v, u + 1f, 0.02f), $"一次函数应满足 y=x+1，实际 u={u:F2} v={v:F2}", file: "Batch2");
            Check.True(InBox(lin, p), "一次函数采样必须落在局部框内", file: "Batch2");
        }
        Check.True(Near(MathOf(lin, lb[0][^1]).v, 3.5f, 0.02f) || Near(MathOf(lin, lb[0][^1]).u, 3.5f, 0.02f),
            "一次函数右端点应贴框边", file: "Batch2");
        var keysL = ElemFuncGeometry.KeyPointsLocal(lin);
        Check.True(keysL.Exists(k => Near(MathOf(lin, k).u, 0f, 0.02f) && Near(MathOf(lin, k).v, 1f, 0.02f))
                   && keysL.Exists(k => Near(MathOf(lin, k).u, -1f, 0.02f) && Near(MathOf(lin, k).v, 0f, 0.02f)),
            "一次函数应标出 y 截距 (0,1) 与 x 截距 (-1,0)", file: "Batch2");

        // 斜率极大、截距越界：严格裁剪，不飞出框。
        lin.FuncParam = 5f;
        lin.FuncParamB = -12f;
        var lb2 = ElemFuncGeometry.MainPolylines(lin);
        Check.True(lb2.Count == 1 && lb2[0].TrueForAll(p => InBox(lin, p)), "一次函数大参数应严格裁剪", file: "Batch2");
        foreach (var p in lb2[0])
        {
            var (u, v) = MathOf(lin, p);
            Check.True(Near(v, 5f * u - 12f, 0.03f), "裁剪后仍应满足解析式", file: "Batch2");
        }
        lin.FuncParam = 0f;
        lin.FuncParamB = 2f;
        var lbFlat = ElemFuncGeometry.MainPolylines(lin);
        Check.True(lbFlat.Count == 1
                   && lbFlat[0].TrueForAll(p => Near(MathOf(lin, p).v, 2f, 0.02f)),
            "k=0 应画水平线 y=b", file: "Batch2");
        Check.True(ElemFuncGeometry.FormatFormula(lin) == "y = 2", "水平线公式应化简为 y = 2", file: "Batch2");

        // 二次函数 y = x^2 - 1：必含顶点 (0,-1) 与零点 (±1,0)，两端不出框。
        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        var qb = ElemFuncGeometry.MainPolylines(quad);
        Check.Equal(1, qb.Count, file: "Batch2");
        bool vertex = false, zeroPos = false, zeroNeg = false;
        foreach (var p in qb[0])
        {
            var (u, v) = MathOf(quad, p);
            Check.True(Near(v, u * u - 1f, 0.04f * MathF.Max(1f, MathF.Abs(v))),
                $"二次函数应满足 y=x²-1，实际 u={u:F2} v={v:F2}", file: "Batch2");
            Check.True(InBox(quad, p), "二次函数采样必须落在局部框内", file: "Batch2");
            if (Near(u, 0f, 0.03f) && Near(v, -1f, 0.03f)) vertex = true;
            if (Near(u, 1f, 0.03f) && Near(v, 0f, 0.03f)) zeroPos = true;
            if (Near(u, -1f, 0.03f) && Near(v, 0f, 0.03f)) zeroNeg = true;
        }
        Check.True(vertex && zeroPos && zeroNeg, "二次函数采样必含顶点与两个零点", file: "Batch2");
        var keysQ = ElemFuncGeometry.KeyPointsLocal(quad);
        Check.True(keysQ.Exists(k => Near(MathOf(quad, k).u, 0f, 0.02f) && Near(MathOf(quad, k).v, -1f, 0.02f))
                   && keysQ.Exists(k => Near(MathOf(quad, k).u, 1f, 0.02f) && Near(MathOf(quad, k).v, 0f, 0.02f)),
            "二次函数关键点应包含顶点与零点", file: "Batch2");

        // 开口向下 / 顶点低于框：精确分段，绝不飞出框（顶点在框下方时拆成两支）。
        quad.FuncParam = 1f;
        quad.FuncParamB = 0f;
        quad.FuncParamC = -10f;
        var qHole = ElemFuncGeometry.MainPolylines(quad);
        Check.True(qHole.Count == 2, $"顶点低于框底的抛物线应分为左右两支，实际 {qHole.Count}", file: "Batch2");
        foreach (var b in qHole)
            Check.True(b.TrueForAll(p => InBox(quad, p)), "分段后的二次函数采样不出框", file: "Batch2");
        quad.FuncParam = -2f;
        quad.FuncParamB = 1f;
        quad.FuncParamC = 1f;
        var qDown = ElemFuncGeometry.MainPolylines(quad);
        Check.True(qDown.Count >= 1, "开口向下二次函数应有采样", file: "Batch2");
        foreach (var b in qDown)
            foreach (var p in b)
            {
                var (u, v) = MathOf(quad, p);
                Check.True(Near(v, -2f * (u - 1f) * (u - 1f) + 1f, 0.05f * MathF.Max(1f, MathF.Abs(v))),
                    "开口向下应满足 y=-2(x-1)²+1", file: "Batch2");
                Check.True(InBox(quad, p), "开口向下采样不出框", file: "Batch2");
            }
    }

    [UnitTest]
    internal static void ElemFuncBatch2_CheckFunc_Sampling_Branches_Aux_AndFormula()
    {
        // 对勾函数 y = x + 1/x：两支独立，绝不跨 x=0。
        var chk = MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc);
        var cb = ElemFuncGeometry.MainPolylines(chk);
        Check.Equal(2, cb.Count, file: "Batch2");
        Check.True(cb[0].TrueForAll(p => MathOf(chk, p).u > 0f), "右支必须严格 x>0", file: "Batch2");
        Check.True(cb[1].TrueForAll(p => MathOf(chk, p).u < 0f), "左支必须严格 x<0", file: "Batch2");
        bool vRight = false, vLeft = false;
        foreach (var b in cb)
        {
            foreach (var p in b)
            {
                var (u, v) = MathOf(chk, p);
                Check.True(InBox(chk, p), "对勾函数采样不出框", file: "Batch2");
                Check.True(Near(v, u + 1f / u, 0.04f * MathF.Max(1f, MathF.Abs(v))),
                    $"对勾函数应满足 y=x+1/x，实际 u={u:F2} v={v:F2}", file: "Batch2");
                if (Near(u, 1f, 0.03f) && Near(v, 2f, 0.03f)) vRight = true;
                if (Near(u, -1f, 0.03f) && Near(v, -2f, 0.03f)) vLeft = true;
            }
        }
        Check.True(vRight && vLeft, "对勾函数应采样到两个极值拐点 (±1,±2)", file: "Batch2");
        var keysC = ElemFuncGeometry.KeyPointsLocal(chk);
        Check.Equal(2, keysC.Count, file: "Batch2");

        // 参数 a=2,b=1：拐点 (±√0.5, ±2√2)（仍在默认 ±3.5 框内）。
        chk.FuncParam = 2f;
        chk.FuncParamB = 1f;
        var cb2 = ElemFuncGeometry.MainPolylines(chk);
        Check.Equal(2, cb2.Count, file: "Batch2");
        float x0 = MathF.Sqrt(1f / 2f), y0 = 2f * MathF.Sqrt(2f);
        bool sawV = false;
        foreach (var p in cb2[0])
        {
            var (u, v) = MathOf(chk, p);
            Check.True(Near(v, 2f * u + 1f / u, 0.08f * MathF.Max(1f, MathF.Abs(v))),
                "对勾函数 a=2,b=1 应满足解析式", file: "Batch2");
            Check.True(InBox(chk, p), "a=2,b=1 采样不出框", file: "Batch2");
            if (Near(u, x0, 0.05f) && Near(v, y0, 0.05f)) sawV = true;
        }
        Check.True(sawV, "a=2,b=1 采样应含第一象限拐点", file: "Batch2");

        // 辅助线：二次函数对称轴 x = h 竖直贯穿；对勾函数两条渐近线（斜 y=ax 裁剪 + 纵 x=0）。
        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        var qAxis = ElemFuncGeometry.AsymptoteLines(quad);
        Check.Equal(1, qAxis.Count, file: "Batch2");
        Check.True(Near(qAxis[0].a.X, quad.Points[0].X, 0.02f) && Near(qAxis[0].b.X, quad.Points[0].X, 0.02f),
            "默认 h=0 对称轴应为 x=0", file: "Batch2");
        quad.FuncParamB = 1.5f;
        var qAxis2 = ElemFuncGeometry.AsymptoteLines(quad);
        float unit = ElemFuncGeometry.GridUnitLocal(quad);
        Check.True(Near(qAxis2[0].a.X, quad.Points[0].X + 1.5f * unit, 0.02f),
            "h=1.5 对称轴应移到 x=1.5", file: "Batch2");

        var chkAux = ElemFuncGeometry.AsymptoteLines(chk);
        Check.Equal(2, chkAux.Count, file: "Batch2");
        bool hasV = false, hasOblique = false;
        var box = ElemFuncGeometry.BoxLocal(chk);
        foreach (var (a, b) in chkAux)
        {
            if (Near(a.X, chk.Points[0].X, 0.02f) && Near(b.X, chk.Points[0].X, 0.02f)) hasV = true;
            else if (a.X >= box.MinX - 0.02f && a.X <= box.MaxX + 0.02f
                     && b.X >= box.MinX - 0.02f && b.X <= box.MaxX + 0.02f
                     && a.Y >= box.MinY - 0.02f && a.Y <= box.MaxY + 0.02f
                     && b.Y >= box.MinY - 0.02f && b.Y <= box.MaxY + 0.02f)
            {
                var (ua, va) = MathOf(chk, a);
                var (ub, vb) = MathOf(chk, b);
                Check.True(Near(va, 2f * ua, 0.02f) && Near(vb, 2f * ub, 0.02f),
                    "斜渐近线应满足 y=ax", file: "Batch2");
                hasOblique = true;
            }
        }
        Check.True(hasV && hasOblique, "对勾函数辅助线 = 纵渐近线 x=0 + 裁剪后的斜渐近线 y=ax", file: "Batch2");

        // 公式格式化。
        Check.Equal("y = x + 1", ElemFuncGeometry.FormatFormula(StrokeKind.Linear, 1f, 1f, float.NaN), file: "Batch2");
        Check.Equal("y = -x", ElemFuncGeometry.FormatFormula(StrokeKind.Linear, -1f, 0f, float.NaN), file: "Batch2");
        Check.Equal("y = 2x - 1", ElemFuncGeometry.FormatFormula(StrokeKind.Linear, 2f, -1f, float.NaN), file: "Batch2");
        Check.Equal("y = x² - 1", ElemFuncGeometry.FormatFormula(StrokeKind.Quadratic, 1f, 0f, -1f), file: "Batch2");
        Check.Equal("y = 2(x - 1)² + 1", ElemFuncGeometry.FormatFormula(StrokeKind.Quadratic, 2f, 1f, 1f), file: "Batch2");
        Check.Equal("y = -(x + 1)²", ElemFuncGeometry.FormatFormula(StrokeKind.Quadratic, -1f, -1f, 0f), file: "Batch2");
        Check.Equal("y = x + 1/x", ElemFuncGeometry.FormatFormula(StrokeKind.CheckFunc, 1f, 1f, float.NaN), file: "Batch2");
        Check.Equal("y = 2x + 3/x", ElemFuncGeometry.FormatFormula(StrokeKind.CheckFunc, 2f, 3f, float.NaN), file: "Batch2");
        Check.Equal("y = 0.5x + 2/x", ElemFuncGeometry.FormatFormula(StrokeKind.CheckFunc, 0.5f, 2f, float.NaN), file: "Batch2");

        quad.FuncParam = 2f;
        quad.FuncParamB = 1f;
        quad.FuncParamC = 1f;
        Check.Equal("y = 2(x - 1)² + 1", ElemFuncGeometry.FormatFormula(quad), file: "Batch2");
        chk.FuncParam = 1f;
        chk.FuncParamB = 1f;
        Check.Equal("y = x + 1/x", ElemFuncGeometry.FormatFormula(chk), file: "Batch2");
    }

    [UnitTest]
    internal static void ElemFuncBatch2_Handles_Positions_And_DragInverse()
    {
        var hs = new ShapeHandle[12];
        // 一次函数：未开坐标系只发 FuncParam(k)、FuncParam2(b)；开坐标系后 + 四轴端。
        var lin = MakeFunc(Tool.Linear, StrokeKind.Linear);
        int n = SelectionHandles.ShapeHandlesOf(lin, hs);
        Check.True(n == 6 && hs[0] == ShapeHandle.FuncParam && hs[1] == ShapeHandle.FuncParam2
                   && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom,
            "一次函数未开坐标系也发 FuncParam/FuncParam2 + 四向裁剪手柄", file: "Batch2");
        lin.ShowAxes = true; lin.Grid = true; lin.InvalidateMetrics();
        n = SelectionHandles.ShapeHandlesOf(lin, hs);
        Check.True(n == 7 && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom
                   && hs[6] == ShapeHandle.Vertex3,
            "一次函数开坐标系四轴端 + 网格 Vertex3", file: "Batch2");
        var hk = MathOf(lin, SelectionHandles.ShapeHandleLocal(lin, ShapeHandle.FuncParam));
        var hb = MathOf(lin, SelectionHandles.ShapeHandleLocal(lin, ShapeHandle.FuncParam2));
        Check.True(Near(hk.u, 1f, 0.02f) && Near(hk.v, 2f, 0.02f), $"一次函数 k 手柄应在 (1,2)：({hk.u:F2},{hk.v:F2})", file: "Batch2");
        Check.True(Near(hb.u, 0f, 0.02f) && Near(hb.v, 1f, 0.02f), $"一次函数 b 手柄应在 (0,1)：({hb.u:F2},{hb.v:F2})", file: "Batch2");
        ElemFuncHandles.FuncParam2FromLocal(lin, LocalOfMath(lin, 0f, 3.47f), true, out float bv, out _, out _);
        Check.True(Near(bv, 3.5f, 0.001f), $"一次函数 b 靠近半整数轻吸附：3.47→{bv:F2}", file: "Batch2");
        ElemFuncHandles.FuncParam2FromLocal(lin, LocalOfMath(lin, 0f, 3.2f), true, out float bv2, out _, out _);
        Check.True(Near(bv2, 3.2f, 0.02f), "一次函数 b 非整数/半整数附近不吸附", file: "Batch2");
        float kFrom = ElemFuncHandles.FuncParamFromLocal(lin, LocalOfMath(lin, 2f, 5f), false);
        Check.Near(2f, kFrom, 0.01f, file: "Batch2");
        float kSnap = ElemFuncHandles.FuncParamFromLocal(lin, LocalOfMath(lin, 2f, 4.9f), true);
        Check.Near(2f, kSnap, 0.001f, file: "Batch2");
        float kZero = ElemFuncHandles.FuncParamFromLocal(lin, LocalOfMath(lin, 2f, 1.02f), true);
        Check.Near(0f, kZero, 0.001f, file: "Batch2");
        float kTinyU = ElemFuncHandles.FuncParamFromLocal(lin, LocalOfMath(lin, 0f, 3f), false);
        Check.True(float.IsFinite(kTinyU) && Near(kTinyU, 5f, 0.1f), "一次函数 u 过小时防除零", file: "Batch2");
        lin.FuncParam = 2f;
        lin.FuncParamB = 10f;
        var oh = SelectionHandles.ShapeHandleLocal(lin, ShapeHandle.FuncParam);
        Check.True(InBox(lin, oh), "一次函数手柄超框应取可见段上点", file: "Batch2");
        Check.True(MathF.Abs(MathOf(lin, oh).u) >= 0.39f, "可见段手柄应满足 |u| ≥ 0.4", file: "Batch2");

        // 二次函数：FuncParam2(顶点), FuncParam(a)；开坐标系加四轴端。
        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        n = SelectionHandles.ShapeHandlesOf(quad, hs);
        Check.True(n == 6 && hs[0] == ShapeHandle.FuncParam2 && hs[1] == ShapeHandle.FuncParam
                   && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom,
            "二次函数默认也发 FuncParam2/FuncParam + 四向裁剪手柄", file: "Batch2");
        quad.ShowAxes = true; quad.InvalidateMetrics();
        n = SelectionHandles.ShapeHandlesOf(quad, hs);
        Check.True(n == 6 && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom,
            "二次函数开坐标系四轴端", file: "Batch2");
        var hv = MathOf(quad, SelectionHandles.ShapeHandleLocal(quad, ShapeHandle.FuncParam2));
        var ha = MathOf(quad, SelectionHandles.ShapeHandleLocal(quad, ShapeHandle.FuncParam));
        Check.True(Near(hv.u, 0f, 0.02f) && Near(hv.v, -1f, 0.02f), $"二次函数顶点手柄应在 (0,-1)：({hv.u:F2},{hv.v:F2})", file: "Batch2");
        Check.True(Near(ha.u, 1f, 0.02f) && Near(ha.v, 0f, 0.02f), $"二次函数 a 手柄应在 (1,0)：({ha.u:F2},{ha.v:F2})", file: "Batch2");
        ElemFuncHandles.FuncParam2FromLocal(quad, LocalOfMath(quad, 2.04f, -1.48f), true, out float hNew, out float kNew, out bool hasC);
        Check.True(hasC && Near(hNew, 2f, 0.001f) && Near(kNew, -1.5f, 0.001f),
            $"二次函数顶点拖动 0.5 轻吸附：({hNew:F2},{kNew:F2})", file: "Batch2");
        float aDown = ElemFuncHandles.FuncParamFromLocal(quad, LocalOfMath(quad, 1f, -1.3f), false);
        float aUp = ElemFuncHandles.FuncParamFromLocal(quad, LocalOfMath(quad, 1f, -0.7f), false);
        Check.True(aDown < -0.1f && aUp > 0.1f, $"二次函数拖 a 跨 0 应切换开口方向：{aDown:F2}/{aUp:F2}", file: "Batch2");
        quad.FuncParam = 5f; quad.FuncParamB = 0f; quad.FuncParamC = 0f;
        var qh = SelectionHandles.ShapeHandleLocal(quad, ShapeHandle.FuncParam);
        Check.True(InBox(quad, qh), "二次函数 a 手柄超框应取可见分支上点", file: "Batch2");

        // 对勾函数：默认只发 FuncParam（第一象限拐点）；开坐标系再加四轴端。
        var chk = MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc);
        n = SelectionHandles.ShapeHandlesOf(chk, hs);
        Check.True(n == 5 && hs[0] == ShapeHandle.FuncParam
                   && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
                   && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom,
            "对勾函数默认也发 FuncParam + 四向裁剪手柄", file: "Batch2");
        chk.ShowAxes = true; chk.InvalidateMetrics();
        n = SelectionHandles.ShapeHandlesOf(chk, hs);
        Check.True(n == 5 && hs[1] == ShapeHandle.AxisRight && hs[2] == ShapeHandle.AxisLeft
                   && hs[3] == ShapeHandle.AxisTop && hs[4] == ShapeHandle.AxisBottom,
            "对勾函数开坐标系手柄顺序 FuncParam + 四轴端", file: "Batch2");
        var hm = MathOf(chk, SelectionHandles.ShapeHandleLocal(chk, ShapeHandle.FuncParam));
        Check.True(Near(hm.u, 1f, 0.02f) && Near(hm.v, 2f, 0.02f), $"对勾函数拐点手柄应在 (1,2)：({hm.u:F2},{hm.v:F2})", file: "Batch2");
        float newA2 = ElemFuncHandles.FuncParamFromLocal(chk, LocalOfMath(chk, 2.04f, 2.96f), true, out float newB2, out bool hasB2);
        Check.True(hasB2 && Near(newA2, 2.96f / (2f * 2.04f), 0.03f) && Near(newB2, 2.04f * 2.96f / 2f, 0.05f),
            $"对勾函数拖拐点反解 a=y0/(2x0)、b=x0y0/2：a={newA2:F2} b={newB2:F2}", file: "Batch2");
        float clampedA = ElemFuncHandles.FuncParamFromLocal(chk, LocalOfMath(chk, -1f, -2f), false, out float clampedB, out _);
        Check.True(clampedA >= 0.2f - 1e-3f && clampedB >= 0.2f - 1e-3f, "对勾函数拖动拐点应夹到 x0≥0.35 / y0≥0.7 并限制参数范围", file: "Batch2");
        chk.FuncParam = 0.2f; chk.FuncParamB = 12f;
        var ch = SelectionHandles.ShapeHandleLocal(chk, ShapeHandle.FuncParam);
        Check.True(InBox(chk, ch), "对勾函数拐点超框应取可见段上点", file: "Batch2");
        Check.Equal("k = 2", ElemFuncHandles.FormatParamReadout(StrokeKind.Linear, 2f), file: "Batch2");
        Check.Equal("a = -0.5", ElemFuncHandles.FormatParamReadout(StrokeKind.Quadratic, -0.5f), file: "Batch2");
        Check.Equal("a = 1", ElemFuncHandles.FormatParamReadout(StrokeKind.CheckFunc, 1f), file: "Batch2");
    }

    [UnitTest]
    internal static void ElemFuncBatch2_RangeHandles_Undo_And_FieldSetters()
    {
        var doc = new InkDocument();
        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        quad.FuncParam = 0.2f;
        quad.FuncParamB = 1f;
        quad.FuncParamC = -1f;
        doc.AddStroke(quad);
        doc.ClearHistory();
        var o = ElemFuncGeometry.OriginLocal(quad);
        float unit0 = ElemFuncGeometry.GridUnitLocal(quad);
        ElemFuncGeometry.LocalFrame(quad, out _, out _, out float maxU0, out float maxV0);
        var hs = new ShapeHandle[12];
        quad.ShowAxes = true; quad.InvalidateMetrics();
        int n = SelectionHandles.ShapeHandlesOf(quad, hs);
        Check.True(n == 6 && hs[2] == ShapeHandle.AxisRight && hs[3] == ShapeHandle.AxisLeft
                   && hs[4] == ShapeHandle.AxisTop && hs[5] == ShapeHandle.AxisBottom,
            "二次函数发四轴端范围手柄", file: "Batch2");

        var ptsX = ConicAuxGeometry.CopyPoints(quad);
        ptsX[1] = ElemFuncHandles.RangeResizeCorner(quad, new Vector2(o.X + 180f, o.Y), true, unit0);
        bool okX = doc.ApplyGeometry(quad, ptsX, null, null, null, null, null, unit0);
        ElemFuncGeometry.LocalFrame(quad, out _, out float uX, out float maxUX, out float maxVX);
        float farRight = float.MinValue;
        foreach (var b in ElemFuncGeometry.MainPolylines(quad))
            foreach (var p in b) farRight = MathF.Max(farRight, p.X);
        Check.True(okX && Near(0.2f, quad.FuncParam, 1e-4f) && Near(1f, quad.FuncParamB, 1e-4f)
                   && Near(-1f, quad.FuncParamC, 1e-4f) && Near(unit0, quad.FuncUnitLocal, 0.001f)
                   && Near(unit0, uX, 0.001f) && Near(maxU0 * 2f, maxUX, 0.03f)
                   && Near(maxV0, maxVX, 0.03f) && farRight > o.X + 120f && doc.UndoDepth == 1,
            $"二次函数 X 范围延展：参数不变、格距锁定、曲线随视野伸展 far={farRight:F1} maxU={maxUX:F2} undo={doc.UndoDepth}",
            file: "Batch2");
        doc.Undo();
        Check.True(float.IsNaN(quad.FuncUnitLocal) && Near(1f, quad.FuncParamB, 0.001f)
                   && Near(0.2f, quad.FuncParam, 0.0001f) && doc.UndoDepth == 0,
            "撤销 X 范围延展恢复点表 / 格距 / 参数", file: "Batch2");

        var ptsY = ConicAuxGeometry.CopyPoints(quad);
        ptsY[1] = ElemFuncHandles.RangeResizeCorner(quad, new Vector2(o.X, o.Y - 180f), false, unit0);
        doc.ApplyGeometry(quad, ptsY, null, null, null, null, null, unit0);
        ElemFuncGeometry.LocalFrame(quad, out _, out _, out float maxUY, out float maxVY);
        Check.True(Near(maxU0, maxUY, 0.03f) && Near(maxV0 * 2f, maxVY, 0.03f),
            "二次函数 Y 范围延展独立于 X", file: "Batch2");
        doc.Undo();

        // 对勾函数 / 一次函数也发范围手柄并支持范围延展。
        foreach (var kind in new[] { StrokeKind.Linear, StrokeKind.CheckFunc })
        {
            var s = MakeFunc(Tool.Linear, kind);
            s.ShowAxes = true; s.InvalidateMetrics();
            n = SelectionHandles.ShapeHandlesOf(s, hs);
            Check.True(n >= 5 && Array.IndexOf(hs.ToArray(), ShapeHandle.AxisRight) >= 0
                       && Array.IndexOf(hs.ToArray(), ShapeHandle.AxisTop) >= 0,
                $"{kind} 应含四轴端", file: "Batch2");
            var c = ElemFuncHandles.RangeResizeCorner(s, new Vector2(o.X + 180f, o.Y), true, unit0);
            Check.True(Near(c.X, o.X + 180f, 0.01f) && Near(c.Y, o.Y - 90f, 0.01f),
                $"{kind} X 范围手柄可外拉", file: "Batch2");
        }

        // FuncParamB / FuncParamC 一步撤销（旧值 NaN 也能还原）。
        var lin = MakeFunc(Tool.Linear, StrokeKind.Linear);
        doc.AddStroke(lin);
        doc.ClearHistory();
        bool applied = doc.ApplyGeometry(lin, ConicAuxGeometry.CopyPoints(lin), null, null, null,
            null, null, null, 3.5f, float.NaN);
        Check.True(applied && Near(lin.FuncParamB, 3.5f, 1e-4f) && doc.UndoDepth == 1,
            "ApplyGeometry 写回 FuncParamB 且一步撤销", file: "Batch2");
        doc.Undo();
        Check.True(float.IsNaN(lin.FuncParamB), "撤销后 FuncParamB 恢复 NaN", file: "Batch2");
        int rev = quad.Revision;
        quad.SetFuncParamB(4f);
        quad.SetFuncParamC(2f);
        Check.True(quad.Revision == rev + 2 && Near(quad.FuncParamB, 4f, 1e-4f) && Near(quad.FuncParamC, 2f, 1e-4f),
            "SetFuncParamB/C 应更新字段并抬 Revision", file: "Batch2");
    }

    [UnitTest]
    internal static void ElemFuncBatch2_Panel_Demo_Forced()
    {
        Check.True(UnifiedShapePanel.KindOf(MakeFunc(Tool.Linear, StrokeKind.Linear)) == PilotKind.Linear
                   && UnifiedShapePanel.KindOf(MakeFunc(Tool.Quadratic, StrokeKind.Quadratic)) == PilotKind.Quadratic
                   && UnifiedShapePanel.KindOf(MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc)) == PilotKind.CheckFunc,
            "KindOf 应识别一次 / 二次 / 对勾函数", file: "Batch2");
        var L = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 700f, MinY = 300f, MaxX = 1100f, MaxY = 500f };

        UnifiedShapePanel.ComputeLayout(L, PilotKind.Linear, frame, 1f, wide, 0, false, true);
        Check.True(L.ItemCount == 10 && UnifiedShapePanel.FindItem(L, ContextItemId.Axes) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.Demo) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.FuncTransform) >= 0
                   && UnifiedShapePanel.FindItem(L, ContextItemId.MoreMath) >= 0,
            $"一次函数面板条目 = 10（含演示与图像变换，实际 {L.ItemCount}）", file: "Batch2");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Linear, frame, 1f, wide, 0, false, true, moreOpen: true);
        Check.True(L.MoreCount == 4 && L.MoreIds[0] == ContextItemId.FuncFormula
                   && L.MoreIds[1] == ContextItemId.AxesGrid
                   && L.MoreIds[2] == ContextItemId.FuncInterval
                   && L.MoreIds[3] == ContextItemId.FuncTangent
                   && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0,
            "一次函数溢出：解析式 / 网格 / 区间最值 / 切线", file: "Batch2");

        foreach (var pk in new[] { PilotKind.Quadratic, PilotKind.CheckFunc })
        {
            UnifiedShapePanel.ComputeLayout(L, pk, frame, 1f, wide, 0, false, true);
            Check.True(L.ItemCount == 10 && UnifiedShapePanel.FindItem(L, ContextItemId.Demo) >= 0
                       && UnifiedShapePanel.FindItem(L, ContextItemId.FuncTransform) >= 0,
                $"{pk} 主面板含演示与图像变换（{L.ItemCount} 条）", file: "Batch2");
            UnifiedShapePanel.ComputeLayout(L, pk, frame, 1f, wide, 0, false, true, moreOpen: true);
            Check.True(L.MoreCount == 5 && L.MoreIds[0] == ContextItemId.Asymptote
                       && L.MoreIds[1] == ContextItemId.FuncFormula
                       && L.MoreIds[2] == ContextItemId.AxesGrid
                       && L.MoreIds[3] == ContextItemId.FuncInterval
                       && L.MoreIds[4] == ContextItemId.FuncTangent
                       && Array.IndexOf(L.MoreIds, ContextItemId.FuncTransform) < 0,
                $"{pk} 溢出：对称轴/渐近线 / 解析式 / 网格 / 区间最值 / 切线", file: "Batch2");
        }
        var quad = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        var chk = MakeFunc(Tool.CheckFunc, StrokeKind.CheckFunc);
        Check.True(UnifiedShapePanel.ToggleLabel(quad, ContextItemId.Asymptote) == "对称轴"
                   && UnifiedShapePanel.ToggleLabel(chk, ContextItemId.Asymptote) == "渐近线"
                   && UnifiedShapePanel.ToggleLabel(ContextItemId.Asymptote) == "渐近线",
            "二次函数溢出项标签应显示「对称轴」", file: "Batch2");

        // 二次函数演示：统一描点作图口径（顶点双环、样本以对称轴为中心）。
        int revQ = quad.Revision;
        ElemFuncDemo.Enter(quad);
        Check.True(quad.ConicDemoOn && quad.ConicDemoPlaying && quad.Revision > revQ, "二次函数进演示", file: "Batch2");
        Check.Equal("描点作图：顶点 (0, -1)", ElemFuncDemo.Readout(quad), file: "Batch2");
        Check.True(!UnifiedShapePanel.IsForcedOnByDemo(quad, ContextItemId.Asymptote)
                   && !UnifiedShapePanel.DisplayOn(quad, ContextItemId.Asymptote)
                   && !UnifiedShapePanel.IsToggleOn(quad, ContextItemId.Asymptote)
                   && !UnifiedShapePanel.IsForcedOnByDemo(quad, ContextItemId.FuncFormula),
            "二次函数演示不再强制对称轴（渐近线槽独立常驻开关）", file: "Batch2");
        var qSamples = ElemFuncDemo.PlotSamplePoints(quad);
        Check.True(qSamples.Count >= 4
                   && qSamples.Exists(x => x.IsKey && Near(x.U, 0f, 0.01f) && Near(x.V, -1f, 0.01f))
                   && qSamples.TrueForAll(x => Near(x.V, x.U * x.U - 1f, 0.05f * MathF.Max(1f, MathF.Abs(x.V)))),
            $"二次函数描点应以对称轴为中心、含顶点 (0,-1)，实际 {qSamples.Count}", file: "Batch2");
        quad.FuncParamB = 2f;
        Check.Equal("描点作图：顶点 (2, -1)", ElemFuncDemo.Readout(quad), file: "Batch2");
        var qSamples2 = ElemFuncDemo.PlotSamplePoints(quad);
        Check.True(qSamples2.Exists(x => x.IsKey && Near(x.U, 2f, 0.01f) && Near(x.V, -1f, 0.01f)),
            "二次函数顶点平移后描点定点跟随 (2,-1)", file: "Batch2");
        ElemFuncDemo.Advance(quad, 0.5f);
        Check.True(ElemFuncDemo.PlotProgress(quad) > 0f, "二次函数演示自动推进", file: "Batch2");
        quad.ShowAsymptotes = false;
        quad.InvalidateMetrics();
        var auxQ = quad.AuxLocalBounds();
        Check.True(auxQ.IsEmpty || !auxQ.Inflate(0.5f).Contains(
                quad.Points[0].X + 2f * ElemFuncGeometry.GridUnitLocal(quad),
                quad.Points[0].Y - 3f * ElemFuncGeometry.GridUnitLocal(quad)),
            "二次函数演示中未开对称轴时 AuxLocalBounds 不计入对称轴", file: "Batch2");
        var doc = new InkDocument();
        doc.AddStroke(quad);
        var pin = new SetConicPropAction(quad, SetConicPropAction.Prop.ShowAsymptotes, true);
        Check.True(pin.HasChange, "二次函数对称轴开关应有变化", file: "Batch2");
        pin.Redo(doc);
        Check.True(quad.ShowAsymptotes && quad.ConicDemoOn
                   && UnifiedShapePanel.IsToggleOn(quad, ContextItemId.Asymptote)
                   && UnifiedShapePanel.DisplayOn(quad, ContextItemId.Asymptote),
            "演示中点对称轴可常驻并按开关点亮", file: "Batch2");
        pin.Undo(doc);
        Check.True(!quad.ShowAsymptotes, "撤销后对称轴常驻恢复关", file: "Batch2");
        ElemFuncDemo.Exit(quad);
        Check.True(!quad.ConicDemoOn && !quad.ConicDemoPlaying, "二次函数退出演示", file: "Batch2");

        // 对勾函数演示：统一描点作图口径（第一象限拐点双环、两支样本）。
        ElemFuncDemo.Enter(chk);
        Check.Equal("描点作图：拐点 (1, 2)", ElemFuncDemo.Readout(chk), file: "Batch2");
        Check.True(!UnifiedShapePanel.IsForcedOnByDemo(chk, ContextItemId.Asymptote),
            "对勾演示不再强制渐近线", file: "Batch2");
        var chkSamples = ElemFuncDemo.PlotSamplePoints(chk);
        Check.True(chkSamples.Exists(x => x.IsKey && Near(x.U, 1f, 0.02f) && Near(x.V, 2f, 0.05f))
                   && chkSamples.Exists(x => x.U > 0f) && chkSamples.Exists(x => x.U < 0f)
                   && chkSamples.TrueForAll(x => Near(x.V, x.U + 1f / x.U, 0.06f * MathF.Max(1f, MathF.Abs(x.V)))),
            $"对勾描点应含两支且双环高亮第一象限拐点 (1,2)，实际 {chkSamples.Count}", file: "Batch2");
        ElemFuncDemo.Advance(chk, 0.5f);
        Check.True(ElemFuncDemo.PlotProgress(chk) > 0f, "对勾演示自动推进", file: "Batch2");
        ElemFuncDemo.Exit(chk);

        // 目录 / 工具名 / 小样。
        foreach (var (tool, label, kind) in new (Tool, string, StrokeKind)[]
                 {
                     (Tool.Linear, "一次函数", StrokeKind.Linear),
                     (Tool.Quadratic, "二次函数", StrokeKind.Quadratic),
                     (Tool.CheckFunc, "对勾函数", StrokeKind.CheckFunc),
                 })
        {
            Check.Equal(label, ToolNames.Of(tool), file: "ToolNames");
            var card = Array.Find(ShapeCatalog.All, x => x.Tool == tool && x.Label == label && x.Group == ShapeGroup.Curve);
            Check.True(card != null, $"图形目录应含「{label}」卡", file: "ShapeCatalog");
            var preview = ShapePreview.Create(card);
            Check.True(preview.Tool == tool && preview.Kind == kind && preview.PreviewNoAux
                       && preview.ShowAxes,
                $"「{label}」小样应为真实笔迹、带淡十字轴且不塞辅助线", file: "ShapePreview");
            Check.True(preview.MeltToInkParts().Count > 0, $"「{label}」小样应能熔墨", file: "ShapePreview");
        }
    }

    [UnitTest]
    internal static void ElemFuncBatch2_SerializerV43_RoundTrip_And_V42Fallback()
    {
        // v43 序列化往返（FuncParamB / FuncParamC）与 v42 回退默认 NaN。
        var q = MakeFunc(Tool.Quadratic, StrokeKind.Quadratic);
        q.FuncParam = 2f;
        q.FuncParamB = 1.5f;
        q.FuncParamC = -0.5f;
        q.FuncUnitLocal = 33.5f;
        q.FuncShowFormula = true;
        var clone = q.Clone();
        Check.True(Near(1.5f, clone.FuncParamB, 1e-4f) && Near(-0.5f, clone.FuncParamC, 1e-4f),
            "Clone 应复制 FuncParamB / FuncParamC", file: "Batch2");
        byte[] blob = InkSerializer.SaveStrokes(new[] { q });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(Near(2f, back.FuncParam, 1e-4f) && Near(1.5f, back.FuncParamB, 1e-4f)
                   && Near(-0.5f, back.FuncParamC, 1e-4f) && Near(33.5f, back.FuncUnitLocal, 1e-4f)
                   && back.FuncShowFormula, "v43 二次函数参数应完整往返", file: "InkSerializer");
        var blank = MakeFunc(Tool.Linear, StrokeKind.Linear);
        var blankBack = InkSerializer.LoadStrokes(InkSerializer.SaveStrokes(new[] { blank }), out _)[0];
        Check.True(float.IsNaN(blankBack.FuncParamB) && float.IsNaN(blankBack.FuncParamC),
            "v43 默认 NaN 应保持 NaN", file: "InkSerializer");
        // v42 回退：v43(8)+v44(9)+v45(6)+v46(12)+v47(5)=40 字节；截掉并改版本号 42。
        byte[] v42 = blob.AsSpan(0, blob.Length - 40).ToArray();
        BitConverter.GetBytes(42).CopyTo(v42, 4);
        var old = InkSerializer.LoadStrokes(v42, out _)[0];
        Check.True(Near(2f, old.FuncParam, 1e-4f) && Near(33.5f, old.FuncUnitLocal, 1e-4f)
                   && old.FuncShowFormula && float.IsNaN(old.FuncParamB) && float.IsNaN(old.FuncParamC),
            "v42 旧文件读入 FuncParamB/C 应回退 NaN 且不错位", file: "InkSerializer");
    }
}
