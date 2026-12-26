// [职责] 初等函数（反比例/指数/对数/幂函数）的持久字段同步、几何/熔墨分片与渲染入口。
// [测试] --unittest ElemFunc

using System;
using System.Collections.Generic;
using System.Numerics;
using Vortice.Direct2D1;

namespace InkEngine;

internal sealed partial class Stroke
{
    public static bool IsElemFuncKind(StrokeKind kind) => ElemFuncGeometry.IsElemFuncKind(kind);

    public void SetFuncParam(float value)
    {
        FuncParam = float.IsFinite(value) ? value : float.NaN;
        Revision++;
    }

    public void SetFuncParamB(float value)
    {
        FuncParamB = float.IsFinite(value) ? value : float.NaN;
        Revision++;
    }

    public void SetFuncParamC(float value)
    {
        FuncParamC = float.IsFinite(value) ? value : float.NaN;
        Revision++;
    }

    public void SetFuncPointU(float value)
    {
        FuncPointU = float.IsFinite(value) ? value : float.NaN;
        Revision++;
    }

    /// <summary>设置局部单位格距锁定值（NaN = 解锁回自动）；与其它初等函数字段同一套撤销/重画语义。</summary>
    public void SetFuncUnitLocal(float value)
    {
        FuncUnitLocal = float.IsFinite(value) ? value : float.NaN;
        Revision++;
    }

    /// <summary>设置初等函数两侧不对称视野窗口（负 x / 负 y 半宽半高）；NaN = 对称。</summary>
    public void SetFuncNegHalf(float negX, float negY)
    {
        FuncNegHalfX = float.IsFinite(negX) ? negX : float.NaN;
        FuncNegHalfY = float.IsFinite(negY) ? negY : float.NaN;
        Revision++;
    }

    /// <summary>设置三角函数纵向平移 B（阶段 C 预留）。</summary>
    public void SetFuncParamD(float d)
    {
        FuncParamD = float.IsFinite(d) ? d : float.NaN;
        Revision++;
    }

    public void SetFuncShowFormula(bool on)
    {
        if (IsSolid2Kind(Kind)) PrepareSolid2Edit();
        if (FuncShowFormula == on) return;
        FuncShowFormula = on;
        Revision++;
    }

    public void SetFuncShowInverse(bool on)
    {
        if (IsSolid2Kind(Kind)) PrepareSolid2Edit();
        if (FuncShowInverse == on) return;
        FuncShowInverse = on;
        Revision++;
    }

    public void SetFuncShowAreaRect(bool on)
    {
        if (FuncShowAreaRect == on) return;
        FuncShowAreaRect = on;
        Revision++;
    }

    public void SetFuncShowInterval(bool on)
    {
        if (FuncShowInterval == on) return;
        FuncShowInterval = on;
        Revision++;
    }

    public void SetFuncShowFourCompare(bool on)
    {
        if (FuncShowFourCompare == on) return;
        FuncShowFourCompare = on;
        Revision++;
    }

    public void SetFuncInterval(float a, float b)
    {
        FuncIntervalA = float.IsFinite(a) ? a : float.NaN;
        FuncIntervalB = float.IsFinite(b) ? b : float.NaN;
        Revision++;
    }

    public void SetFuncShowTangent(bool on)
    {
        if (FuncShowTangent == on) return;
        FuncShowTangent = on;
        Revision++;
    }

    public void SetFuncTangentX(float x)
    {
        FuncTangentX = float.IsFinite(x) ? x : float.NaN;
        Revision++;
    }

    /// <summary>设置自定义函数表达式（去首尾空白；空串回默认母图 `x*exp(x)`；抬 Revision 让几何缓存失效）。</summary>
    public void SetCustomFuncExpr(string expr)
    {
        string next = string.IsNullOrWhiteSpace(expr) ? "x*exp(x)" : expr.Trim();
        if (CustomFuncExpr == next) return;
        CustomFuncExpr = next;
        Revision++;
    }

    /// <summary>
    /// 初等函数**主体**：曲线各支（互不相连的 InkPiece）＋（非小样时）定点实心小圆点。
    /// 渲染 BuildElemFunc 与熔墨 ElemFuncPieces 共用；FromPieces 会跳过单点小圆点，
    /// 实心点由 Overlay 按同一半径补画，熔墨则保留成单点笔迹。
    /// </summary>
    private List<InkPiece> ElemFuncMainPieces(float dotUnit = 1f)
    {
        var list = new List<InkPiece>();
        if (Points.Count < 2) return list;
        // 演示态（描点 / 五点作图）：隐藏完整原曲线与静态定点，由叠加层按阶段描点、描线；
        // 坐标系 / 网格 / 辅助虚线走 ElemFuncPieces / 分层几何，照常显示。
        if (MainCurveHiddenByDemo) return list;
        foreach (var line in ElemFuncGeometry.MainPolylines(this))
            if (line.Count >= 2) list.Add(new InkPiece(line, false));
        if (!PreviewNoAux)
        {
            foreach (var kp in ElemFuncGeometry.KeyPointsLocal(this))
                list.Add(new InkPiece(new List<Vector2> { kp }, false, false,
                                      ElemFuncGeometry.KeyDotRadius * MathF.Max(0.5f, dotUnit)));
        }
        return list;
    }

    /// <summary>初等函数**辅助虚线**：渐近线、y=x 与反函数镜像、反比例面积矩形。</summary>
    private List<InkPiece> ElemFuncAuxPieces()
    {
        var list = new List<InkPiece>();
        if (Points.Count < 2) return list;

        bool asymOn = ShowAsymptotes;
        if (asymOn)
        {
            foreach (var (a, b) in ElemFuncGeometry.AsymptoteLines(this))
                list.Add(new InkPiece(new List<Vector2> { a, b }, true));
        }

        if (FuncShowInverse
            && Kind is StrokeKind.Exponential or StrokeKind.Logarithmic)
        {
            if (ElemFuncGeometry.TryDiagonalLocal(this, out var da, out var db))
                list.Add(new InkPiece(new List<Vector2> { da, db }, true));
            foreach (var line in ElemFuncGeometry.InversePolylines(this))
                if (line.Count >= 2) list.Add(new InkPiece(line, true));
        }

        // 正弦型：复用 FuncShowInverse 作为「原图 y = sin x 虚线残影」开关。
        if (FuncShowInverse && Kind == StrokeKind.Wave && !PreviewNoAux)
        {
            foreach (var line in ElemFuncWave.OriginalSinPolylines(this))
                if (line.Count >= 2) list.Add(new InkPiece(line, true));
        }

        // 反比例面积矩形是独立常驻开关：未演示时动点 P 可拖、矩形随幽灵实时跟随；
        // 演示中若常驻开关亮着也按静态 P 画（演示叠加层只画统一描点作图）。
        if (FuncShowAreaRect && Kind == StrokeKind.Reciprocal)
        {
            var rect = ElemFuncGeometry.ReciprocalAreaRectLocal(this);
            if (rect.Count >= 2) list.Add(new InkPiece(rect, true));
        }
        return list;
    }

    /// <summary>全部熔墨分片：主体 + 辅助虚线 + 局部坐标系轴线/网格。</summary>
    private List<InkPiece> ElemFuncPieces(float dotUnit = 1f)
    {
        var list = ElemFuncMainPieces(dotUnit);
        if (Points.Count < 2) return list;
        list.AddRange(ElemFuncAuxPieces());
        AddAxesInkPieces(list);
        return list;
    }

    private ID2D1PathGeometry BuildElemFunc(ID2D1Factory1 factory)
    {
        if (Points.Count < 2) return BuildLine(factory);
        return FromPieces(factory, ElemFuncMainPieces());
    }

    private ID2D1Geometry BuildElemFuncAux(ID2D1Factory1 factory)
    {
        if (Points.Count < 2) return null;
        var pieces = ElemFuncAuxPieces();
        return pieces.Count == 0 ? null : FromPieces(factory, pieces);
    }
}
