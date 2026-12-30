// [职责] 初等函数（反比例/指数/对数/幂函数）的持久字段同步、几何/熔墨分片与渲染入口。
// [测试] --unittest ElemFunc

using System;
using System.Collections.Generic;
using System.Numerics;
using Vortice.Direct2D1;

namespace InkEngine;

internal sealed partial class Stroke
{
    // ---- 阶段 2：中国高中数学全系函数「通用图像变换」（默认恒等变换，零副作用） ----

    /// <summary>左右平移 h（左加右减：f(x − h)；h &gt; 0 向右移，h &lt; 0 向左移）。默认 0。</summary>
    public float FuncShiftX;

    /// <summary>上下平移 k（上加下减：f(x) + k）。默认 0。</summary>
    public float FuncShiftY;

    /// <summary>横向伸缩 ω：f(ω·(x − h))。默认 1（面板档位 0.5 / 1 / 2 / 3）。</summary>
    public float FuncScaleX = 1f;

    /// <summary>纵向伸缩 A：A·f(x) + k。默认 1（面板档位 0.5 / 1 / 2 / 3）。</summary>
    public float FuncScaleY = 1f;

    /// <summary>翻折对称位标记：Bit0 |f(x)|、Bit1 f(|x|)、Bit2 关于 x 轴对称 -f(x)、Bit3 关于 y 轴对称 f(-x)、Bit4 先平移后伸缩 f(ωx-h)。默认 0。</summary>
    public byte FuncFlipMask;

    /// <summary>存在非恒等变换时，是否绘制原图淡灰虚线残影做对照。默认 true。</summary>
    public bool FuncShowOrigGhost = true;

    /// <summary>是否存在任一非恒等变换（零开销字段读取；0.0 快照不读它）。</summary>
    public bool HasFuncTransform
        => FuncShiftX != 0f || FuncShiftY != 0f
           || MathF.Abs(FuncScaleX - 1f) > 1e-4f || MathF.Abs(FuncScaleY - 1f) > 1e-4f
           || FuncFlipMask != 0;

    /// <summary>一次写入全部变换参数（非有限值回默认/恒等；抬 Revision 让几何与缓存失效）。</summary>
    public void SetFuncTransform(float shiftX, float shiftY, float scaleX, float scaleY,
        byte flipMask, bool showOrigGhost)
    {
        byte mask = (byte)(flipMask & 0x1F);
        float h = float.IsFinite(shiftX) ? shiftX : 0f;
        float k = float.IsFinite(shiftY) ? shiftY : 0f;
        float w = ElemFuncTransform.SanitizeScale(scaleX);
        float a = ElemFuncTransform.SanitizeScale(scaleY);
        bool ghost = showOrigGhost;
        if (FuncShiftX == h && FuncShiftY == k && FuncScaleX == w && FuncScaleY == a
            && FuncFlipMask == mask && FuncShowOrigGhost == ghost) return;
        FuncShiftX = h; FuncShiftY = k; FuncScaleX = w; FuncScaleY = a;
        FuncFlipMask = mask; FuncShowOrigGhost = ghost;
        Revision++;
    }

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
        if (CustomFuncExpr == next)
        {
            if (!float.IsFinite(CustomFuncParamA)) CustomFuncParamA = ElemFuncCustom.DefaultParamA;
            if (!ElemFuncCustom.IsValidParamRange(CustomFuncParamRange))
                CustomFuncParamRange = ElemFuncCustom.DefaultParamRange;
            return;
        }
        CustomFuncExpr = next;
        // 含参公式接入时，原先参数非法则重置回默认 1 / 5，保证滑块副行立刻可用。
        if (!float.IsFinite(CustomFuncParamA)) CustomFuncParamA = ElemFuncCustom.DefaultParamA;
        if (!ElemFuncCustom.IsValidParamRange(CustomFuncParamRange))
            CustomFuncParamRange = ElemFuncCustom.DefaultParamRange;
        Revision++;
    }

    /// <summary>M3：写入含参函数参数 a 与量程（非有限回默认；a 夹进 [-range, range]；值变化才抬 Revision）。</summary>
    public bool SetCustomFuncParam(float a, float range)
    {
        float r = ElemFuncCustom.NormalizeParamRange(range);
        float na = float.IsFinite(a)
            ? Math.Clamp(a, -r, r) : ElemFuncCustom.DefaultParamA;
        if (CustomFuncParamA == na && CustomFuncParamRange == r) return false;
        CustomFuncParamA = na;
        CustomFuncParamRange = r;
        Revision++;
        return true;
    }

    /// <summary>M4：自定义函数扩展标志位（低 3 位）：Bit0 导函数 f'(x)、Bit1 零点与极值、Bit2 水平穿线 y=m。</summary>
    public const byte CustomFlagDerivative = 1;
    public const byte CustomFlagCriticalPoints = 2;
    public const byte CustomFlagScanLine = 4;

    /// <summary>M4：是否显示导函数 y = f'(x) 虚线叠加。</summary>
    public bool CustomFuncShowDerivative => (CustomFuncFlags & CustomFlagDerivative) != 0;

    /// <summary>M4：是否显示零点 / 极值点 / y 截距自动标注。</summary>
    public bool CustomFuncShowCriticalPoints => (CustomFuncFlags & CustomFlagCriticalPoints) != 0;

    /// <summary>M4：是否显示水平穿线 y = m 及其交点。</summary>
    public bool CustomFuncShowScanLine => (CustomFuncFlags & CustomFlagScanLine) != 0;

    /// <summary>M3/M4：写入自定义函数扩展标志（低 3 位；值变化才抬 Revision）。</summary>
    public bool SetCustomFuncFlags(byte flags)
    {
        byte next = (byte)(flags & 0x07);
        if (CustomFuncFlags == next) return false;
        CustomFuncFlags = next;
        Revision++;
        return true;
    }

    /// <summary>M4：写入自定义函数水平穿线 y = m（NaN = 未启用；值变化才抬 Revision）。</summary>
    public bool SetCustomFuncScanY(float y)
    {
        float next = float.IsFinite(y) ? y : float.NaN;
        if (float.IsNaN(CustomFuncScanY) && float.IsNaN(next)) return false;
        if (CustomFuncScanY == next) return false;
        CustomFuncScanY = next;
        Revision++;
        return true;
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

        // 阶段 2：非恒等变换且开启「原图虚线」时，画变换前原函数淡灰虚线残影（课堂对照）。
        if (FuncShowOrigGhost && ElemFuncTransform.IsActive(this) && !PreviewNoAux)
        {
            foreach (var line in ElemFuncTransform.OriginalPolylines(this))
                if (line.Count >= 2) list.Add(new InkPiece(line, true));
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
