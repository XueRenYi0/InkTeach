// [职责] M4 高三导数教学可视化纯数学核心：有效函数/导数求值、导函数采样（按 Stroke 引用 + Revision 惰性缓存）、零点/极值点自动扫描（零反射，NativeAOT 友好）。
// [测试] --unittest CustomFuncAndTemplates / --conicpaneltest

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace InkEngine;

/// <summary>极值 / 零点分类（CriticalPoint.Kind）。</summary>
internal enum CriticalKind
{
    Zero = 0,
    LocalMax = 1,
    LocalMin = 2,
    YIntercept = 3,
}

/// <summary>自动扫描出的零点 / 极值点 / y 轴截距（数学坐标 + 本地坐标 + 精简标签）。</summary>
internal readonly struct CriticalPoint
{
    public readonly CriticalKind Kind;
    public readonly float MathX, MathY;
    public readonly Vector2 LocalPos;
    public readonly string Label;

    public CriticalPoint(CriticalKind kind, float mathX, float mathY, Vector2 localPos, string label)
    {
        Kind = kind; MathX = mathX; MathY = mathY; LocalPos = localPos; Label = label;
    }
}

/// <summary>
/// 导函数 / 零点极值 / 水平穿线的统一数学分析。
/// 缓存按 ConditionalWeakTable&lt;Stroke, CachedAnalysis&gt; 挂载，命中 Revision 即 O(1) 返回；
/// 若 Revision 被非数学字段（开关 / 穿线预览等）抬高但函数几何输入未变，也会按输入指纹复用，
/// 保证拖动水平穿线时只重算交点、不每帧重扫导函数与极值点。
/// </summary>
internal static partial class ElemFuncAnalysis
{
    public const int DerivativeSteps = 260;
    public const int CriticalScanSteps = 240;
    public const int ScanLineSteps = 280;
    public const int RootIterations = 20;

    public const float ZeroValueTolerance = 1e-2f;
    public const float EvenZeroTolerance = 1.5e-2f;
    public const float SameKindDedupX = 0.05f;
    public const float IntersectionDedupX = 0.04f;
    public const int MaxCriticalPoints = 12;

    private readonly struct AnalysisKey
    {
        public readonly StrokeKind Kind;
        public readonly string Expr;
        public readonly float ParamA;
        public readonly float FuncParam, FuncParamB, FuncParamC, FuncParamD;
        public readonly float ShiftX, ShiftY, ScaleX, ScaleY;
        public readonly byte FlipMask;
        public readonly float OriginX, OriginY, CornerX, CornerY;
        public readonly float UnitLocal, NegHalfX, NegHalfY;
        public readonly int PointCount;

        public AnalysisKey(Stroke s)
        {
            Kind = s.Kind;
            Expr = s.CustomFuncExpr ?? "";
            ParamA = s.CustomFuncParamA;
            FuncParam = s.FuncParam; FuncParamB = s.FuncParamB;
            FuncParamC = s.FuncParamC; FuncParamD = s.FuncParamD;
            ShiftX = s.FuncShiftX; ShiftY = s.FuncShiftY;
            ScaleX = s.FuncScaleX; ScaleY = s.FuncScaleY;
            FlipMask = s.FuncFlipMask;
            PointCount = s.Points.Count;
            if (PointCount >= 1) { OriginX = s.Points[0].X; OriginY = s.Points[0].Y; }
            else { OriginX = OriginY = 0f; }
            if (PointCount >= 2) { CornerX = s.Points[1].X; CornerY = s.Points[1].Y; }
            else { CornerX = CornerY = 0f; }
            UnitLocal = s.FuncUnitLocal;
            NegHalfX = s.FuncNegHalfX;
            NegHalfY = s.FuncNegHalfY;
        }

        private static bool SameF(float a, float b)
            => a == b || (float.IsNaN(a) && float.IsNaN(b));

        public bool SameAs(in AnalysisKey o)
            => Kind == o.Kind && PointCount == o.PointCount
               && SameF(ParamA, o.ParamA)
               && SameF(FuncParam, o.FuncParam) && SameF(FuncParamB, o.FuncParamB)
               && SameF(FuncParamC, o.FuncParamC) && SameF(FuncParamD, o.FuncParamD)
               && SameF(ShiftX, o.ShiftX) && SameF(ShiftY, o.ShiftY)
               && SameF(ScaleX, o.ScaleX) && SameF(ScaleY, o.ScaleY) && FlipMask == o.FlipMask
               && SameF(OriginX, o.OriginX) && SameF(OriginY, o.OriginY)
               && SameF(CornerX, o.CornerX) && SameF(CornerY, o.CornerY)
               && SameF(UnitLocal, o.UnitLocal) && SameF(NegHalfX, o.NegHalfX)
               && SameF(NegHalfY, o.NegHalfY)
               && string.Equals(Expr, o.Expr, StringComparison.Ordinal);
    }

    private sealed class CachedAnalysis
    {
        public int Revision = int.MinValue;
        public AnalysisKey Key;
        public bool HasKey;

        public int DerivativeRevision = int.MinValue;
        public bool DerivativeValid;
        public List<List<Vector2>> DerivativePolylines = new();
        public Vector2 DerivativeLabelAnchor;
        public bool HasDerivativeLabel;

        public int CriticalRevision = int.MinValue;
        public bool CriticalValid;
        public List<CriticalPoint> CriticalPoints = new();
    }

    private static readonly ConditionalWeakTable<Stroke, CachedAnalysis> Cache = new();

    private static CachedAnalysis CreateCache(Stroke s) => new();

    private static CachedAnalysis CacheOf(Stroke s) => Cache.GetValue(s, CreateCache);

    /// <summary>按引用 + Revision 命中；Revision 变了但数学输入未变时复用旧分析并更新 Revision；
    /// 数学输入变了则立刻让导数 / 极值缓存失效。</summary>
    private static CachedAnalysis SyncCache(Stroke s)
    {
        var c = CacheOf(s);
        if (c.Revision == s.Revision && c.HasKey) return c;
        var key = new AnalysisKey(s);
        if (c.HasKey && c.Key.SameAs(in key))
        {
            c.Revision = s.Revision;
            return c;
        }
        c.Key = key;
        c.HasKey = true;
        c.Revision = s.Revision;
        c.DerivativeValid = false;
        c.CriticalValid = false;
        return c;
    }

    // =====================================================================
    //  统一有效函数 / 导数入口（兼容含参 a 与通用图像变换）
    // =====================================================================

    public static bool TryEvalEffective(Stroke s, float x, out float y)
    {
        y = float.NaN;
        if (s == null || !float.IsFinite(x)) return false;
        if (ElemFuncTransform.IsActive(s)) return ElemFuncTransform.TryEvaluate(s, x, out y);
        if (s.Kind == StrokeKind.CustomFunc)
        {
            y = ElemFuncCustom.Eval(s, x);
            return float.IsFinite(y);
        }
        if (ElemFuncGeometry.IsElemFuncKind(s.Kind))
        {
            y = ElemFuncInterval.EvalAt(s, x);
            return float.IsFinite(y);
        }
        return false;
    }

    public static bool TryDerivativeEffective(Stroke s, float x, out float y, out float dy)
    {
        y = 0f; dy = 0f;
        if (s == null || !float.IsFinite(x)) return false;
        if (ElemFuncTransform.IsActive(s))
            return ElemFuncTransform.TryDerivative(s, x, out y, out dy);
        if (s.Kind == StrokeKind.CustomFunc)
            return ElemFuncCustom.TryValueAndSlope(s, x, out y, out dy);
        if (!TryEvalEffective(s, x, out y)) return false;
        float h = 1e-4f * MathF.Max(1f, MathF.Abs(x));
        bool okP = TryEvalEffective(s, x + h, out float yp);
        bool okM = TryEvalEffective(s, x - h, out float ym);
        if (okP && okM) dy = (yp - ym) / (2f * h);
        else if (okP) dy = (yp - y) / h;
        else if (okM) dy = (y - ym) / h;
        else return false;
        return float.IsFinite(dy) && MathF.Abs(dy) < 1e12f;
    }

    // =====================================================================
    //  1) 导函数曲线采样 y = f'(x)（按 Revision 惰性缓存）
    // =====================================================================

    /// <summary>导函数曲线（本地坐标折线列表，严格裁剪在四向可见窗口内）。</summary>
    public static List<List<Vector2>> DerivativePolylines(Stroke s)
    {
        if (s == null) return new List<List<Vector2>>();
        var c = SyncCache(s);
        EnsureDerivative(s, c);
        return c.DerivativePolylines;
    }

    /// <summary>导函数曲线小标 f'(x) 的锚点（本地坐标）；无可见曲线返回 false。</summary>
    public static bool TryDerivativeLabelAnchor(Stroke s, out Vector2 anchor)
    {
        anchor = Vector2.Zero;
        if (s == null) return false;
        var c = SyncCache(s);
        EnsureDerivative(s, c);
        if (!c.HasDerivativeLabel) return false;
        anchor = c.DerivativeLabelAnchor;
        return true;
    }

    private static void EnsureDerivative(Stroke s, CachedAnalysis c)
    {
        if (c.DerivativeValid && c.DerivativeRevision == s.Revision) return;
        // 数学输入未变、仅 Revision 被无关字段抬高（SyncCache 已复用）时不重算。
        if (c.DerivativeValid)
        {
            c.DerivativeRevision = s.Revision;
            return;
        }
        c.DerivativeRevision = s.Revision;
        c.DerivativeValid = true;
        c.DerivativePolylines = new List<List<Vector2>>();
        c.HasDerivativeLabel = false;
        c.DerivativeLabelAnchor = Vector2.Zero;
        if (s.Points.Count < 2 || !ElemFuncGeometry.IsElemFuncKind(s.Kind)) return;

        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (!(maxU > minU) || !(maxV > minV) || !(unit > 1e-4f)) return;
        float height = maxV - minV;
        float dx = (maxU - minU) / DerivativeSteps;
        var values = new float[DerivativeSteps + 1];
        for (int i = 0; i <= DerivativeSteps; i++)
        {
            float x = minU + dx * i;
            if (i == DerivativeSteps) x = maxU;
            values[i] = TryDerivativeEffective(s, x, out _, out float dy) && float.IsFinite(dy)
                ? dy : float.NaN;
        }

        var result = c.DerivativePolylines;
        var cur = new List<Vector2>(64);
        void Flush()
        {
            if (cur.Count >= 2) result.Add(new List<Vector2>(cur));
            cur.Clear();
        }

        bool havePrev = false;
        float prevX = 0f, prevY = 0f;
        for (int i = 0; i <= DerivativeSteps; i++)
        {
            float xi = minU + dx * i;
            if (i == DerivativeSteps) xi = maxU;
            float yi = values[i];
            if (!float.IsFinite(yi))
            {
                Flush();
                havePrev = false;
                continue;
            }
            if (!havePrev)
            {
                prevX = xi; prevY = yi;
                havePrev = true;
                continue;
            }
            if (ShouldBreakDerivative(s, prevX, prevY, xi, yi, minV, maxV, height))
            {
                Flush();
                prevX = xi; prevY = yi;
                continue;
            }
            if (!ClipSegment(prevX, prevY, xi, yi, minU, maxU, minV, maxV,
                    out double ax, out double ay, out double bx, out double by))
            {
                Flush();
                prevX = xi; prevY = yi;
                continue;
            }
            var qa = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, (float)ax, (float)ay);
            var qb = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, (float)bx, (float)by);
            if (cur.Count == 0)
            {
                cur.Add(qa);
            }
            else if (Vector2.DistanceSquared(cur[^1], qa) > 0.04f)
            {
                Flush();
                cur.Add(qa);
            }
            cur.Add(qb);
            prevX = xi; prevY = yi;
        }
        Flush();

        // 标签锚点取可见折线最右端的那个点（曲线末端旁画 f'(x) 小标）。
        float bestX = float.NegativeInfinity;
        for (int i = 0; i < result.Count; i++)
        {
            var line = result[i];
            if (line.Count < 2) continue;
            var end = line[^1];
            if (end.X >= bestX)
            {
                bestX = end.X;
                c.DerivativeLabelAnchor = end;
                c.HasDerivativeLabel = true;
            }
        }
    }

    private static bool ShouldBreakDerivative(Stroke s, float x0, float y0, float x1, float y1,
        float minV, float maxV, float height)
    {
        if (!float.IsFinite(y0) || !float.IsFinite(y1)) return true;
        if (height <= 1e-5f) return false;
        bool y0Out = y0 < minV - 1e-4f || y0 > maxV + 1e-4f;
        bool y1Out = y1 < minV - 1e-4f || y1 > maxV + 1e-4f;
        bool opposite = (y0 < 0f) != (y1 < 0f);
        if (opposite && y0Out && y1Out
            && MathF.Abs(y0) > height * 0.75f && MathF.Abs(y1) > height * 0.75f)
            return true;
        if (MathF.Abs(y1 - y0) > height * 0.75f)
        {
            float xm = (x0 + x1) * 0.5f;
            if (!TryDerivativeEffective(s, xm, out _, out float ym) || !float.IsFinite(ym)) return true;
            if (opposite && MathF.Abs(ym)
                > MathF.Max(MathF.Abs(y0), MathF.Abs(y1)) * 1.35f + height)
                return true;
            if (MathF.Abs(ym) > 4f * (MathF.Max(MathF.Abs(y0), MathF.Abs(y1)) + height))
                return true;
        }
        return false;
    }

    // =====================================================================
    //  2) 零点 & 极值点自动扫描（按 Revision 惰性缓存）
    // =====================================================================

    public static List<CriticalPoint> AnalyzeCriticalPoints(Stroke s)
    {
        if (s == null) return new List<CriticalPoint>();
        var c = SyncCache(s);
        if (c.CriticalValid && c.CriticalRevision == s.Revision) return c.CriticalPoints;
        if (c.CriticalValid)
        {
            c.CriticalRevision = s.Revision;
            return c.CriticalPoints;
        }
        c.CriticalRevision = s.Revision;
        c.CriticalValid = true;
        c.CriticalPoints = BuildCriticalPoints(s);
        return c.CriticalPoints;
    }

    private static List<CriticalPoint> BuildCriticalPoints(Stroke s)
    {
        var scan = new CriticalScan(s);
        return scan.Valid ? scan.Build() : new List<CriticalPoint>();
    }

    private sealed class CriticalScan
    {
        private readonly Stroke _s;
        private Vector2 _o;
        private float _unit, _minU, _maxU, _minV, _maxV, _height, _dx;
        private readonly float[] _ys = new float[CriticalScanSteps + 1];
        private readonly float[] _dys = new float[CriticalScanSteps + 1];
        private readonly List<CriticalPoint> _points = new();

        public bool Valid { get; private set; }

        public CriticalScan(Stroke s)
        {
            _s = s;
            if (s.Points.Count < 2 || !ElemFuncGeometry.IsElemFuncKind(s.Kind)) return;
            ElemFuncGeometry.LocalFrame4(s, out _o, out _unit, out _minU, out _maxU, out _minV, out _maxV);
            if (!(_maxU > _minU) || !(_maxV > _minV) || !(_unit > 1e-4f)) return;
            Valid = true;
            _height = _maxV - _minV;
            _dx = (_maxU - _minU) / CriticalScanSteps;
            for (int i = 0; i <= CriticalScanSteps; i++)
            {
                float x = i == CriticalScanSteps ? _maxU : _minU + _dx * i;
                _ys[i] = TryEvalEffective(s, x, out float y) && float.IsFinite(y) ? y : float.NaN;
                _dys[i] = TryDerivativeEffective(s, x, out _, out float d) && float.IsFinite(d)
                    ? d : float.NaN;
            }
        }

        public List<CriticalPoint> Build()
        {
            AddGridZeros();
            AddBisectedZeros();
            AddDerivativeExtrema();
            AddEvenZeros();
            AddYIntercept();
            return Finish();
        }

        private Vector2 LocalAt(float x, float y)
            => ElemFuncGeometry.ToLocal(_o, _unit, _minU, _maxU, _minV, _maxV, x, y);

        private void Add(CriticalKind kind, float x, float y, float localY)
            => _points.Add(new CriticalPoint(kind, x, y, LocalAt(x, localY), FormatLabel(kind, x, y)));

        private void AddGridZeros()
        {
            for (int i = 0; i <= CriticalScanSteps; i++)
            {
                float yi = _ys[i];
                if (!float.IsFinite(yi)) continue;
                if (MathF.Abs(yi) <= 1e-4f && InVisibleV(yi, _minV, _maxV))
                {
                    float x = i == CriticalScanSteps ? _maxU : _minU + _dx * i;
                    Add(CriticalKind.Zero, x, yi, yi);
                }
            }
        }

        private void AddBisectedZeros()
        {
            for (int i = 1; i <= CriticalScanSteps; i++)
            {
                float y0 = _ys[i - 1], y1 = _ys[i];
                if (!float.IsFinite(y0) || !float.IsFinite(y1)) continue;
                if (!(y0 * y1 < 0f)) continue;
                // 两侧都远离窗口且跨度极大：多半是垂直渐近线断崖，交二分验证兜底。
                if (MathF.Abs(y0) > _height * 4f && MathF.Abs(y1) > _height * 4f
                    && MathF.Abs(y1 - y0) > _height * 8f)
                    continue;
                float x0 = _minU + _dx * (i - 1);
                float x1 = i == CriticalScanSteps ? _maxU : _minU + _dx * i;
                if (!TryBisectRoot(_s, x0, x1, y0, out float xr, out float yr, 0f)) continue;
                if (MathF.Abs(yr) >= ZeroValueTolerance || !InVisibleV(yr, _minV, _maxV)) continue;
                Add(CriticalKind.Zero, xr, yr, yr);
            }
        }

        private void AddDerivativeExtrema()
        {
            for (int i = 1; i <= CriticalScanSteps; i++)
            {
                float d0 = _dys[i - 1], d1 = _dys[i];
                if (!float.IsFinite(d0) || !float.IsFinite(d1)) continue;
                if (!(d0 * d1 < 0f)) continue;
                if (MathF.Abs(d0) > 1e12f || MathF.Abs(d1) > 1e12f) continue;
                float x0 = _minU + _dx * (i - 1);
                float x1 = i == CriticalScanSteps ? _maxU : _minU + _dx * i;
                if (!TryBisectDerivative(_s, x0, x1, d0, out float xr)) continue;
                if (!TryValidateExtremum(_s, xr, d0 > 0f, _minU, _maxU, _minV, _maxV, _height,
                        out float y, out CriticalKind kind))
                    continue;
                Add(kind, xr, y, y);
            }
            for (int i = 0; i <= CriticalScanSteps; i++)
            {
                float d = _dys[i];
                if (!float.IsFinite(d) || MathF.Abs(d) > 1e-4f) continue;
                int li = i - 1;
                while (li >= 0 && (!float.IsFinite(_dys[li]) || MathF.Abs(_dys[li]) <= 1e-4f)) li--;
                int ri = i + 1;
                while (ri <= CriticalScanSteps
                       && (!float.IsFinite(_dys[ri]) || MathF.Abs(_dys[ri]) <= 1e-4f))
                    ri++;
                if (li < 0 || ri > CriticalScanSteps) continue;
                float dl = _dys[li], dr = _dys[ri];
                if (!float.IsFinite(dl) || !float.IsFinite(dr) || !(dl * dr < 0f)) continue;
                float x = i == CriticalScanSteps ? _maxU : _minU + _dx * i;
                if (!TryValidateExtremum(_s, x, dl > 0f, _minU, _maxU, _minV, _maxV, _height,
                        out float y, out CriticalKind kind))
                    continue;
                Add(kind, x, y, y);
            }
        }

        private void AddEvenZeros()
        {
            // 切于 x 轴的偶重零点：极值点处 |f(x*)| < 1.5e-2。
            int extremaCount = _points.Count;
            for (int i = 0; i < extremaCount; i++)
            {
                var cp = _points[i];
                if (cp.Kind is not (CriticalKind.LocalMax or CriticalKind.LocalMin)) continue;
                if (MathF.Abs(cp.MathY) >= EvenZeroTolerance) continue;
                Add(CriticalKind.Zero, cp.MathX, 0f, 0f);
            }
        }

        private void AddYIntercept()
        {
            if (!(_minU < 0f && _maxU > 0f && TryEvalEffective(_s, 0f, out float yInt0))
                || !float.IsFinite(yInt0) || !InVisibleV(yInt0, _minV, _maxV))
                return;
            for (int i = 0; i < _points.Count; i++)
            {
                float ddx = _points[i].MathX;
                float ddy = _points[i].MathY - yInt0;
                if (MathF.Sqrt(ddx * ddx + ddy * ddy) <= 0.08f) return;
            }
            Add(CriticalKind.YIntercept, 0f, yInt0, yInt0);
        }

        private List<CriticalPoint> Finish()
        {
            // 按 x 升序 + 相邻同类 |dx| < 0.05 去重 + 最多 12 个。
            _points.Sort((a, b) =>
            {
                int c = a.MathX.CompareTo(b.MathX);
                return c != 0 ? c : a.Kind.CompareTo(b.Kind);
            });
            var result = new List<CriticalPoint>(_points.Count);
            for (int i = 0; i < _points.Count; i++)
            {
                var cp = _points[i];
                bool dup = false;
                for (int k = 0; k < result.Count; k++)
                {
                    if (result[k].Kind == cp.Kind
                        && MathF.Abs(result[k].MathX - cp.MathX) < SameKindDedupX)
                    {
                        dup = true;
                        break;
                    }
                }
                if (!dup) result.Add(cp);
                if (result.Count >= MaxCriticalPoints) break;
            }
            return result;
        }
    }

    private static bool InVisibleV(float y, float minV, float maxV)
        => y >= minV - 1e-4f && y <= maxV + 1e-4f;

    /// <summary>在 [x0, x1] 上对 g = f - target 二分（g0 与 g1 异号）求根。</summary>
    private static bool TryBisectRoot(Stroke s, float x0, float x1, float g0, out float xr,
        out float yr, float target)
    {
        xr = 0f; yr = 0f;
        float a = x0, b = x1, ga = g0;
        for (int i = 0; i < RootIterations; i++)
        {
            float mid = (a + b) * 0.5f;
            if (!TryEvalEffective(s, mid, out float ym) || !float.IsFinite(ym)) return false;
            float gm = ym - target;
            if (gm == 0f) { a = b = mid; break; }
            if ((ga < 0f) == (gm < 0f)) { a = mid; ga = gm; }
            else b = mid;
        }
        float x = (a + b) * 0.5f;
        if (!TryEvalEffective(s, x, out float y) || !float.IsFinite(y)) return false;
        if (MathF.Abs(y - target) > 0.05f + MathF.Abs(target) * 0.002f + 1e-3f) return false;
        xr = x; yr = y;
        return true;
    }

    private static bool TryBisectDerivative(Stroke s, float x0, float x1, float d0, out float xr)
    {
        xr = 0f;
        float a = x0, b = x1, da = d0;
        for (int i = 0; i < RootIterations; i++)
        {
            float mid = (a + b) * 0.5f;
            if (!TryDerivativeEffective(s, mid, out _, out float dm) || !float.IsFinite(dm)) return false;
            if (dm == 0f) { a = b = mid; break; }
            if ((da < 0f) == (dm < 0f)) { a = mid; da = dm; }
            else b = mid;
        }
        xr = (a + b) * 0.5f;
        return float.IsFinite(xr);
    }

    private static bool TryValidateExtremum(Stroke s, float x, bool leftPositive,
        float minU, float maxU, float minV, float maxV, float height,
        out float y, out CriticalKind kind)
    {
        y = 0f;
        kind = leftPositive ? CriticalKind.LocalMax : CriticalKind.LocalMin;
        if (!TryEvalEffective(s, x, out y) || !float.IsFinite(y)) return false;
        if (!InVisibleV(y, minV, maxV)) return false;
        float span = maxU - minU;
        float h = MathF.Max(1e-4f, span * 2e-5f);
        if (!TryDerivativeEffective(s, x - h, out float yL, out float dL)
            || !TryDerivativeEffective(s, x + h, out float yR, out float dR))
            return false;
        if (!float.IsFinite(dL) || !float.IsFinite(dR)) return false;
        // 不可导尖点（如 |x|）左右导数存在有限跳变；真极值点左右导数都趋于 0。
        float jump = MathF.Abs(dR - dL);
        float mag = MathF.Abs(dL) + MathF.Abs(dR);
        if (jump > 0.35f * mag + 0.08f) return false;
        // 连续性兜底：极值点两侧近邻的函数值必须贴近 f(x*)。
        float delta = MathF.Max(h * 8f, span * 0.002f);
        bool okL = TryEvalEffective(s, x - delta, out float fL);
        bool okR = TryEvalEffective(s, x + delta, out float fR);
        if (okL && okR && height > 1e-5f)
        {
            float tolVal = MathF.Max(0.05f, height * 0.02f);
            if (!float.IsFinite(fL) || !float.IsFinite(fR)
                || MathF.Abs(fL - y) > tolVal || MathF.Abs(fR - y) > tolVal)
                return false;
            if (kind == CriticalKind.LocalMax && (y < fL - tolVal || y < fR - tolVal)) return false;
            if (kind == CriticalKind.LocalMin && (y > fL + tolVal || y > fR + tolVal)) return false;
        }
        return true;
    }
}
