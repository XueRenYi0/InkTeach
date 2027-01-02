// [职责] 三件圆锥曲线试点的辅助几何（局部坐标系/准线/开关换向的纯数学），供渲染、熔墨、包围盒、面板共用。
// [测试] --unittest ConicProperties / --conicpaneltest

using System.Numerics;

namespace InkEngine;

internal static class ConicAuxGeometry
{
    /// <summary>这三件试点对象（焦点椭圆 / 双曲线 / 抛物线）。</summary>
    public static bool IsPilot(Stroke s)
        => s != null && s.Kind is StrokeKind.ConicEllipse or StrokeKind.Hyperbola or StrokeKind.Parabola;

    /// <summary>初等函数（反比例 / 指数 / 对数 / 幂函数）同样使用局部坐标系、网格与辅助层。</summary>
    public static bool IsElemFunc(Stroke s) => ElemFuncGeometry.IsElemFunc(s);

    /// <summary>接入统一上下文面板的三角函数：正弦 / 余弦 / 正切。</summary>
    public static bool IsTrig(Stroke s)
        => s != null && s.Kind is StrokeKind.Sine or StrokeKind.Cosine or StrokeKind.Tangent;

    /// <summary>试点圆锥曲线 + 初等函数 + 三角函数：共用局部坐标系/网格/辅助几何的渲染分层。</summary>
    public static bool IsPilotOrFunc(Stroke s) => IsPilot(s) || IsElemFunc(s) || IsTrig(s);

    /// <summary>
    /// 局部坐标系的**两轴方向**（局部坐标，单位向量）：一律标准数学系——
    /// x 轴朝右 `(1,0)`、y 轴朝上 `(0,-1)`（屏幕 y 向下，"朝上"是负 y）。
    ///
    /// 2026-12-23 实机改：以前是"x 轴沿长轴（椭圆）/实轴（双曲线）/开口方向（抛物线），
    /// y 轴 = x 轴顺时针转 90° `(-x.y, x.x)`"——于是横向椭圆 / 横向双曲线画出来
    /// **y 箭头朝下**，纵向椭圆又是 x 朝上、y 朝右，同一个功能好几种朝向，
    /// 用户一眼判"坐标系朝向不对、不像是自适应的"。
    /// 改成固定标准系之后：
    ///   · 椭圆不管横拖竖拖，永远是 x 右 / y 上（竖直椭圆 = 课本"焦点在 y 轴上"的摆法）；
    ///   · 双曲线实轴纵向 = y 轴、抛物线开口向上 = y 轴正方向；
    ///   · 对象被旋转 / 斜放时整个坐标系跟着 <c>Stroke.Transform</c> 一起转（自适应靠这一层）。
    /// 刻度仍按 <see cref="GridUnitLocal"/>（椭圆长半轴 / 双曲线实半轴 / 抛物线 p/2）。
    /// </summary>
    public static (Vector2 xDir, Vector2 yDir) LocalBasis(Stroke s)
        => (new Vector2(1f, 0f), new Vector2(0f, -1f));

    public static Vector2 OriginLocal(Stroke s)
    {
        if (ElemFuncGeometry.IsElemFuncKind(s.Kind)) return ElemFuncGeometry.OriginLocal(s);
        if (IsTrig(s)) return s.CurvePointLocal(0);
        return s.Kind switch
        {
            StrokeKind.ConicEllipse => s.ShapeCenterLocal,
            StrokeKind.Hyperbola or StrokeKind.Parabola => s.CurvePointLocal(0),
            _ => Vector2.Zero,
        };
    }

    /// <summary>
    /// 局部坐标系**1 格的边长**（局部坐标）：
    /// 椭圆 = 半长轴；双曲线 = 实半轴 `a`；抛物线 = `p/2`（焦点 +1 格、准线 −1 格）。
    /// </summary>
    public static float GridUnitLocal(Stroke s)
    {
        if (ElemFuncGeometry.IsElemFuncKind(s.Kind)) return ElemFuncGeometry.GridUnitLocal(s);
        if (s.Kind is StrokeKind.Sine or StrokeKind.Cosine)
            return MathF.Max(0.5f, MathF.Max(s.WaveAmplitudeLocal(), s.WavePeriodLocal() * 0.25f));
        if (s.Kind == StrokeKind.Tangent)
            return MathF.Max(0.5f, s.TangentHalfSpanLocal());
        return s.Kind switch
        {
            StrokeKind.ConicEllipse => MathF.Max(0.5f, MathF.Max(s.SemiAxisALocal, s.SemiAxisBLocal)),
            StrokeKind.Hyperbola => MathF.Max(0.5f, s.HyperbolaRealLocal()),
            StrokeKind.Parabola => MathF.Max(0.5f, s.ParabolaPLocal() * 0.5f),
            _ => 1f,
        };
    }

    /// <summary>主体几何的局部矩形（椭圆用中心 ± 半轴；曲线用曲线框；初等函数用局部裁剪框）。</summary>
    public static RectF BodyBoxLocal(Stroke s)
    {
        if (ElemFuncGeometry.IsElemFuncKind(s.Kind)) return ElemFuncGeometry.BoxLocal(s);
        if (IsTrig(s)) return s.CurveBoxLocal();
        if (s.Kind == StrokeKind.ConicEllipse)
        {
            var c = s.ShapeCenterLocal;
            float a = s.SemiAxisALocal, b = s.SemiAxisBLocal;
            return new RectF { MinX = c.X - a, MinY = c.Y - b, MaxX = c.X + a, MaxY = c.Y + b };
        }
        return s.CurveBoxLocal();
    }

    /// <summary>局部坐标系铺开范围（格单位坐标）：圆锥曲线保留 15% 余量；初等函数 / 三角函数四端收紧（见下）。</summary>
    private static void AxesExtentLocal(Stroke s, float unit, out float minX, out float maxX,
                                        out float minY, out float maxY, bool withTrigExtend = true)
    {
        var o = OriginLocal(s);
        var (xd, yd) = LocalBasis(s);
        var box = BodyBoxLocal(s);

        float lx0 = float.MaxValue, lx1 = float.MinValue;
        float ly0 = float.MaxValue, ly1 = float.MinValue;
        void Project(float px, float py)
        {
            var d = new Vector2(px, py) - o;
            float ux = Vector2.Dot(d, xd), uy = Vector2.Dot(d, yd);
            if (ux < lx0) lx0 = ux;
            if (ux > lx1) lx1 = ux;
            if (uy < ly0) ly0 = uy;
            if (uy > ly1) ly1 = uy;
        }
        if (ElemFuncGeometry.IsElemFuncKind(s.Kind) && s.Points.Count >= 2)
        {
            // 初等函数：四向独立视野窗口 [minU,maxU]×[minV,maxV]（局部坐标）直接作为铺开基准。
            ElemFuncGeometry.LocalFrame4(s, out _, out float funcUnit,
                out float minU, out float maxU, out float minV, out float maxV);
            lx0 = minU * funcUnit; lx1 = maxU * funcUnit;
            ly0 = minV * funcUnit; ly1 = maxV * funcUnit;
        }
        else if (box.IsEmpty) { Project(o.X, o.Y); }
        else
        {
            Project(box.MinX, box.MinY); Project(box.MaxX, box.MinY);
            Project(box.MaxX, box.MaxY); Project(box.MinX, box.MaxY);
        }
        float fMinX = lx0, fMaxX = lx1, fMinY = ly0, fMaxY = ly1;
        bool tightEnds = ElemFuncGeometry.IsElemFuncKind(s.Kind) || IsTrig(s);

        if (s.Kind == StrokeKind.Parabola)
        {
            // 焦点在 +1 格、准线在 −1 格：轴向至少铺到 1.25 格，保证两者都看得见。
            fMinX = MathF.Min(fMinX, -1.25f * unit);
            fMaxX = MathF.Max(fMaxX, 1.25f * unit);
            fMinY = MathF.Min(fMinY, -0.6f * unit);
            fMaxY = MathF.Max(fMaxY, 0.6f * unit);
        }
        else if (s.Kind == StrokeKind.Hyperbola)
        {
            // 实轴顶点在 ±1 格，焦点在 ±e 格（e = c/a）；保证正方向至少到焦点外一格。
            float e = MathF.Sqrt(s.HyperbolaRealLocal() * s.HyperbolaRealLocal()
                               + s.HyperbolaImagLocal() * s.HyperbolaImagLocal())
                      / MathF.Max(0.5f, s.HyperbolaRealLocal());
            fMaxX = MathF.Max(fMaxX, (e + 0.25f) * unit);
            fMinX = MathF.Min(fMinX, -1.25f * unit);
            fMaxY = MathF.Max(fMaxY, 0.6f * unit);
            fMinY = MathF.Min(fMinY, -0.6f * unit);
        }
        else if (!tightEnds)
        {
            fMinX = MathF.Min(fMinX, -1.15f * unit);
            fMaxX = MathF.Max(fMaxX, 1.15f * unit);
            fMinY = MathF.Min(fMinY, -0.6f * unit);
            fMaxY = MathF.Max(fMaxY, 0.6f * unit);
        }

        if (tightEnds)
        {
            // 三角函数 x=0 起笔时轴左留一小截出头；负半轴紧贴框边，正半轴只多伸出箭头+6。
            if (s.Kind is StrokeKind.Sine or StrokeKind.Cosine or StrokeKind.Wave)
                fMinX = MathF.Min(fMinX, -MathF.Min(18f, 0.35f * unit));
            float head = ArrowHeadLen(s, unit), negPad = MathF.Min(6f, 0.04f * unit), posPad = head + 6f;
            fMinX -= negPad; fMinY -= negPad; fMaxX += posPad; fMaxY += posPad;
        }
        else
        {
            // 圆锥曲线保持原来的宽松余量（±1.02 格 + 15% 框宽）——`--conicpaneltest` 零回归。
            float sym = 1.02f * unit;
            fMinX = MathF.Min(fMinX, -sym); fMaxX = MathF.Max(fMaxX, sym);
            fMinY = MathF.Min(fMinY, -sym); fMaxY = MathF.Max(fMaxY, sym);
            float pad = MathF.Max(0.15f * MathF.Max(fMaxX - fMinX, fMaxY - fMinY), 0.15f * unit);
            fMinX -= pad; fMaxX += pad; fMinY -= pad; fMaxY += pad;
        }
        minX = fMinX; maxX = fMaxX; minY = fMinY; maxY = fMaxY;
    }

    /// <summary>局部坐标系箭头长度（局部单位）：轴线铺开与箭头绘制共用同一份算式。</summary>
    private static float ArrowHeadLen(Stroke s, float unit)
        => s.PreviewArrowHeadLen > 0.5f ? s.PreviewArrowHeadLen : Math.Clamp(unit * 0.18f, 6f, 18f);

    /// <summary>
    /// 局部坐标系的**轴线 + 箭头**（按现有「坐标系」工具的样子来：两条轴 ＋ 各自末端一个 V 形箭头，
    /// **不画刻度**——2026-12-23 用户："粗细要和椭圆一样"；刻度取消后刻度线不再混进轴线里，
    /// 线宽/颜色整条由渲染层按对象自己的笔宽与颜色画）。
    /// 每条 = 一个 polyline：`[0]` x 轴、`[1]` x 箭头、`[2]` y 轴、`[3]` y 箭头。
    /// </summary>
    public static List<List<Vector2>> AxesPolylines(Stroke s)
    {
        var list = new List<List<Vector2>>();
        if (!IsPilotOrFunc(s) || s.Points.Count == 0) return list;

        var o = OriginLocal(s);
        var (xd, yd) = LocalBasis(s);
        float unit = GridUnitLocal(s);
        AxesExtentLocal(s, unit, out float minX, out float maxX, out float minY, out float maxY);

        float head = ArrowHeadLen(s, unit);
        // 两条轴线（正方向末端画箭头，箭头朝 + 方向）。
        list.Add(new List<Vector2> { o + xd * minX, o + xd * maxX });
        list.Add(ArrowV(o + xd * maxX, xd, head));
        list.Add(new List<Vector2> { o + yd * minY, o + yd * maxY });
        list.Add(ArrowV(o + yd * maxY, yd, head));
        return list;
    }

    /// <summary>局部坐标系网格每个方向最多画几条（防病态对象生成上万条线）。</summary>
    private const int AxesGridMaxEachSide = 24;

    /// <summary>
    /// 格距允许拖到的最小值（局部坐标）：至少 {每格} 的 1/12，且不小于笔迹格距下限。
    /// 最大铺 24 条/侧，再小也画得下。
    /// </summary>
    public static float GridMinStepLocal(Stroke s)
    {
        float unit = GridUnitLocal(s);
        return MathF.Max(Stroke.AxisMinGridStepLocal, unit / 12f);
    }

    /// <summary>
    /// 格距允许拖到的最大值（局部坐标）：保证 x / y 两个方向都还落得进至少一对网格线
    ///（网格铺在 <see cref="AxesExtentLocal"/> 的范围内；超过就会整张网消失）。
    /// </summary>
    public static float GridMaxStepLocal(Stroke s)
    {
        float unit = GridUnitLocal(s);
        if (!(unit > 1e-3f)) return 1f;
        AxesExtentLocal(s, unit, out float minX, out float maxX, out float minY, out float maxY);
        float mx = MathF.Min(MathF.Min(-minX, maxX), MathF.Min(-minY, maxY));
        return MathF.Max(GridMinStepLocal(s), mx * 0.98f);
    }

    /// <summary>
    /// 局部坐标系网格的**实际格距**（局部坐标）：
    /// `Stroke.AxisGridStep > 0` 用老师拖过的值（夹到允许范围），否则自动 = 1 格（<see cref="GridUnitLocal"/>）。
    /// 参照现有坐标系工具：自动档跟着图形缩放走，拖过就钉住这一档。
    /// </summary>
    public static float GridStepLocal(Stroke s)
    {
        float unit = GridUnitLocal(s);
        float min = GridMinStepLocal(s);
        float max = MathF.Max(min, GridMaxStepLocal(s));
        float want = s.AxisGridStep > 0f ? s.AxisGridStep : unit;
        return Math.Clamp(want, min, max);
    }

    /// <summary>
    /// 格距手柄（局部坐标）：第一象限第一格的外角 = 原点 + xDir·step + yDir·step
    /// = 原点 + (step, −step)（与现有「坐标系」工具的格点手柄同一位置逻辑）。
    /// 只在开了坐标系且开了网格时发出来。
    /// </summary>
    public static Vector2 GridHandleLocal(Stroke s)
    {
        var o = OriginLocal(s);
        float step = GridStepLocal(s);
        return new Vector2(o.X + step, o.Y - step);
    }

    /// <summary>三角函数正 x 轴右端手柄位置（局部坐标）：原点 + 当前轴范围 maxX（含 TrigAxesExtendX）。</summary>
    public static Vector2 TrigAxisRightHandleLocal(Stroke s)
    {
        var o = OriginLocal(s);
        float unit = GridUnitLocal(s);
        AxesExtentLocal(s, unit, out _, out float maxX, out _, out _);
        return new Vector2(o.X + maxX, o.Y);
    }

    /// <summary>三角函数坐标系正 x 轴的基础右端距离（不含 TrigAxesExtendX），供拖动反解延展量。</summary>
    public static float TrigAxesBaseMaxXLocal(Stroke s)
    {
        float unit = GridUnitLocal(s);
        AxesExtentLocal(s, unit, out _, out float maxX, out _, out _, withTrigExtend: false);
        return maxX;
    }

    /// <summary>
    /// 局部坐标系的**可选网格**（开 <see cref="Stroke.Grid"/> 且在开坐标系时才有）：
    /// 每 `step`（<see cref="GridStepLocal"/>：自动 = 1 格，拖过格点手柄后按新格距）一条贯穿轴范围的细实线，
    /// 跳过 0（那两条是轴本身）。
    /// 风格照现有「坐标系」工具的网格：细一半、淡一半的实线，只起底纹作用。
    /// </summary>
    public static List<List<Vector2>> AxesGridPolylines(Stroke s)
    {
        var list = new List<List<Vector2>>();
        if (!IsPilotOrFunc(s) || !s.ShowAxes || !s.Grid || s.Points.Count == 0) return list;

        var o = OriginLocal(s);
        var (xd, yd) = LocalBasis(s);
        float unit = GridUnitLocal(s);
        if (!(unit > 1e-3f)) return list;
        float step = GridStepLocal(s);
        if (!(step > 1e-3f)) return list;
        AxesExtentLocal(s, unit, out float minX, out float maxX, out float minY, out float maxY);
        float eps = 0.01f;

        // 竖线（平行 y 轴）：x = k·step
        int kx0 = Math.Max(-AxesGridMaxEachSide, (int)MathF.Ceiling(minX / step));
        int kx1 = Math.Min(AxesGridMaxEachSide, (int)MathF.Floor(maxX / step));
        for (int k = kx0; k <= kx1; k++)
        {
            if (k == 0) continue;
            float at = k * step;
            if (at < minX - eps || at > maxX + eps) continue;
            list.Add(new List<Vector2>
            {
                o + xd * at + yd * minY,
                o + xd * at + yd * maxY,
            });
        }
        // 横线（平行 x 轴）：y = k·step
        int ky0 = Math.Max(-AxesGridMaxEachSide, (int)MathF.Ceiling(minY / step));
        int ky1 = Math.Min(AxesGridMaxEachSide, (int)MathF.Floor(maxY / step));
        for (int k = ky0; k <= ky1; k++)
        {
            if (k == 0) continue;
            float at = k * step;
            if (at < minY - eps || at > maxY + eps) continue;
            list.Add(new List<Vector2>
            {
                o + xd * minX + yd * at,
                o + xd * maxX + yd * at,
            });
        }
        return list;
    }

    private static List<Vector2> ArrowV(Vector2 tip, Vector2 dir, float head)
    {
        var root = tip - dir * head;
        var n = new Vector2(-dir.Y, dir.X);
        float spread = head * 0.45f;
        return new List<Vector2> { root + n * spread, tip, root - n * spread };
    }

    /// <summary>
    /// 统一面板的让位范围（局部坐标）：和 <see cref="AuxLocalBounds"/> 相同，但**坐标系的轴范围
    /// 不管 ShowAxes 开没开都算进去**。开关坐标系只改变画什么，不改变面板该躲在哪——
    /// 否则每点一次「坐标系」面板就被顶上去 / 挤下来一下（2026-12-23 用户实机）。
    /// </summary>
    public static RectF PanelKeepOutLocal(Stroke s)
    {
        var r = s.AuxLocalBounds();
        if (!IsPilotOrFunc(s)) return r;
        // 抛物线的准线也和坐标轴同一口径：开关只改画什么，不让位框变 → 面板不会上下跳。
        if (s.Kind == StrokeKind.Parabola)
        {
            var (a, b) = ParabolaDirectrixLocal(s);
            r.Add(a.X, a.Y); r.Add(b.X, b.Y);
        }
        if (s.ShowAxes) return r;
        foreach (var line in AxesPolylines(s))
            foreach (var p in line) r.Add(p.X, p.Y);
        return r;
    }

    /// <summary>局部坐标系所有线段的外接矩形（局部坐标；空 = 没开坐标系 / 不可用）。</summary>
    public static RectF AxesBoundsLocal(Stroke s)
    {
        if (!s.ShowAxes) return RectF.Empty;
        var r = RectF.Empty;
        foreach (var line in AxesPolylines(s))
            foreach (var p in line) r.Add(p.X, p.Y);
        return r;
    }

    /// <summary>
    /// 抛物线**准线**（局部坐标）：过顶点反向 `p/2`、垂直于对称轴；
    /// 半长 = 曲线横向投影半宽 × 1.15（至少 `0.6p` 再 × 1.15），左右各留余量。
    /// 渲染、熔墨、包围盒、范围共用这一份。
    /// </summary>
    /// <summary>
    /// 抛物线开口手柄 M（通径端点 / 可见曲线上的固定参数点）：默认取 u=1 的通径端点
    /// `(p/2, p)`；当可见半宽 span&lt;1 时取曲线端点（仍保证手柄落在曲线上）。
    /// </summary>
    public static Vector2 ParabolaOpeningHandleLocal(Stroke s)
    {
        float u = MathF.Min(1f, MathF.Max(0.05f, s.ParabolaSpanLocal()));
        return s.ParabolaPointAt(u);
    }

    /// <summary>
    /// 抛物线焦点手柄（局部坐标）= 焦点 F 点本身（p/2 处）。
    /// 2026-12-23 用户："焦点也要是特殊点"——与椭圆 / 双曲线一致，焦点单独发一颗可拖手柄。
    /// </summary>
    public static Vector2 ParabolaFocusHandleLocal(Stroke s) => s.ParabolaFocusLocal();

    /// <summary>
    /// 抛物线端点 Q 手柄（= 原来定义抛物线的经过点 / 可见曲线末端）拖动后的新本地点表：
    /// 顶点与开口方向不动，按指针在 (dir, perp) 里的两个分量直接定纵深 D 和半宽 W；
    /// 因此左右拖只改横向宽度、上下拖只改纵向深度，焦点 / p / span 自动重算。
    /// 纵深夹下限（不低于 minDepth），避免拖过顶点后退化或 Q 跑到曲线反侧。
    /// </summary>
    public static Vector2[] ParabolaEndpointResizePoints(Stroke s, Vector2 local, float minDepth)
    {
        var pts = CopyPoints(s);
        if (pts.Length < 2) return pts;
        var v = pts[0];
        var (dir, perp) = Stroke.ParabolaBasis(s.EffectiveAxis);
        var d = local - v;
        float depth = MathF.Max(minDepth, Vector2.Dot(d, dir));
        float across = Vector2.Dot(d, perp);
        pts[1] = v + dir * depth + perp * across;
        return pts;
    }

    /// <summary>
    /// 拖抛物线焦点手柄：横向宽度 W 锁住，只沿轴方向改纵深 D / p / 焦点位置
    /// （2026-12-23 用户："拖焦点只把纵向拉伸，横坐标长度不变"）。
    /// W = 经过点横向分量；p = 2·焦点距顶点；D = W²/(2p)。
    /// </summary>
    public static Vector2[] ParabolaFocusResizePoints(Stroke s, Vector2 local)
    {
        var pts = CopyPoints(s);
        if (pts.Length < 2) return pts;
        var v = pts[0];
        var (dir, perp) = Stroke.ParabolaBasis(s.EffectiveAxis);
        float along = MathF.Abs(Vector2.Dot(local - v, dir));
        float p = MathF.Max(Stroke.ParabolaMinP, 2f * along);
        float across = Vector2.Dot(pts[1] - v, perp);
        float w = MathF.Abs(across);
        float depth = w > 1e-3f
            ? MathF.Max(Stroke.ParabolaMinP * 0.5f, w * w / (2f * p))
            : Stroke.ParabolaMinP * 0.5f;
        pts[1] = v + perp * across + dir * depth;
        return pts;
    }

    /// <summary>拖抛物线 M 手柄：按横向分量改 p（开口大小）；span 保持不变，松手一步撤销。</summary>
    public static Vector2[] ParabolaOpeningResizePoints(Stroke s, Vector2 local)
    {
        var pts = CopyPoints(s);
        if (pts.Length < 2) return pts;
        var v = pts[0];
        var (dir, perp) = Stroke.ParabolaBasis(s.EffectiveAxis);
        float span = MathF.Max(0.05f, s.ParabolaSpanLocal());
        float uH = MathF.Max(0.05f, MathF.Min(1f, span));
        float across = MathF.Abs(Vector2.Dot(local - v, perp));
        float p = MathF.Max(Stroke.ParabolaMinP, across / uH);
        pts[1] = v + perp * (span * p) + dir * (span * span * p * 0.5f);
        return pts;
    }

    /// <summary>双曲线实轴正方向（和 a 手柄/第一支同侧：横向向右，纵向向上）。</summary>
    public static Vector2 HyperbolaRealPositiveDir(Stroke s)
    {
        var real = Stroke.HyperbolaBasis(s.EffectiveAxis).real;
        return s.EffectiveAxis == CurveAxis.TransverseY ? -real : real;
    }

    /// <summary>双曲线焦点手柄位置：第一支那一侧的焦点 F（a 不变，拖它改 c）。</summary>
    public static Vector2 HyperbolaFocusHandleLocal(Stroke s)
    {
        float a = s.HyperbolaRealLocal(), b = s.HyperbolaImagLocal();
        float c = MathF.Sqrt(a * a + b * b);
        return s.CurvePointLocal(0) + HyperbolaRealPositiveDir(s) * c;
    }

    /// <summary>拖双曲线焦点手柄：a 钉住，c = 指针到中心沿实轴的距离，b = √(c²−a²)。</summary>
    public static Vector2[] HyperbolaFocusResizePoints(Stroke s, Vector2 local)
    {
        var o = s.CurvePointLocal(0);
        float a = s.HyperbolaRealLocal();
        var real = Stroke.HyperbolaBasis(s.EffectiveAxis).real;
        float cRaw = MathF.Abs(Vector2.Dot(local - o, real));
        float cMin = MathF.Sqrt(a * a + Stroke.HyperbolaMinA * Stroke.HyperbolaMinA);
        float c = MathF.Max(cRaw, cMin);
        float b = MathF.Sqrt(MathF.Max(0f, c * c - a * a));
        return HyperbolaResizePoints(s, a, b);
    }

    /// <summary>双曲线渐近线倾角安全范围（从实轴起算，度）：不吸附特殊角，只防退化成轴。</summary>
    public const float HyperbolaAsymptoteMinDeg = 15f;
    public const float HyperbolaAsymptoteMaxDeg = 75f;

    /// <summary>双曲线渐近线手柄位置：第一象限那一支上、渐近线框中段 55% 处（避开中心/顶点/焦点，也避开演示点 P）。</summary>
    public static Vector2 HyperbolaAsymptoteHandleLocal(Stroke s)
    {
        var o = s.CurvePointLocal(0);
        float A = MathF.Abs(s.HyperbolaALocal()), B = MathF.Abs(s.HyperbolaBLocal());
        return o + new Vector2(A * 0.55f, -B * 0.55f);
    }

    /// <summary>
    /// 拖双曲线渐近线手柄：钉住 a，按指针方向算倾角 θ（从实轴起，夹在 15°–75°），
    /// b = a·tanθ，整条曲线/焦点/两条渐近线随 HyperbolaResizePoints 配套更新。
    /// </summary>
    public static Vector2[] HyperbolaAsymptoteResizePoints(Stroke s, Vector2 local)
    {
        var o = s.CurvePointLocal(0);
        var (real, imag) = Stroke.HyperbolaBasis(s.EffectiveAxis);
        var d = local - o;
        float along = MathF.Abs(Vector2.Dot(d, real));
        float across = MathF.Abs(Vector2.Dot(d, imag));
        float deg = MathF.Atan2(across, MathF.Max(1e-4f, along)) * 180f / MathF.PI;
        deg = Math.Clamp(deg, HyperbolaAsymptoteMinDeg, HyperbolaAsymptoteMaxDeg);
        float a = s.HyperbolaRealLocal();
        float b = a * MathF.Tan(deg * MathF.PI / 180f);
        return HyperbolaResizePoints(s, a, b);
    }

    /// <summary>从预览/当前点表算双曲线 c = √(a²+b²)。</summary>
    public static float HyperbolaCFromPoints(Stroke s, IReadOnlyList<Vector2> pts)
    {
        float a = HyperbolaRealOfPoints(s, pts), b = HyperbolaImagOfPoints(s, pts);
        return MathF.Sqrt(a * a + b * b);
    }

    /// <summary>从预览/当前点表算渐近线倾角（度，从实轴起算；b/a = imag/real）。</summary>
    public static float HyperbolaAngleDegFromPoints(Stroke s, IReadOnlyList<Vector2> pts)
    {
        float a = HyperbolaRealOfPoints(s, pts), b = HyperbolaImagOfPoints(s, pts);
        return MathF.Atan2(b, MathF.Max(1e-4f, a)) * 180f / MathF.PI;
    }

    public static (Vector2 from, Vector2 to) ParabolaDirectrixLocal(Stroke s)
    {
        var v = s.CurvePointLocal(0);
        float p = s.ParabolaPLocal();
        var (dir, perp) = s.ParabolaBasisLocal();
        var c = v - dir * (p * 0.5f);

        float half = 0f;
        var box = BodyBoxLocal(s);
        if (!box.IsEmpty)
        {
            static void Add(ref float h, Vector2 q, Vector2 c0, Vector2 perp0)
            {
                float d = MathF.Abs(Vector2.Dot(q - c0, perp0));
                if (d > h) h = d;
            }
            Add(ref half, new Vector2(box.MinX, box.MinY), c, perp);
            Add(ref half, new Vector2(box.MaxX, box.MinY), c, perp);
            Add(ref half, new Vector2(box.MaxX, box.MaxY), c, perp);
            Add(ref half, new Vector2(box.MinX, box.MaxY), c, perp);
        }
        half = MathF.Max(half, p * 0.6f) * 1.15f;
        if (half < 1f) half = 1f;
        return (c - perp * half, c + perp * half);
    }

    /// <summary>
    /// 已开启的**辅助元素**（坐标系 / 准线 / 渐近线 / 焦点三角形等）在局部坐标里的外接。
    /// 只用于脏区 / 擦除 / 导出范围；选中框仍用主体几何，不因这些开关跳。
    /// </summary>
    public static RectF AuxLocalBounds(Stroke s)
    {
        var r = RectF.Empty;
        if (!IsPilotOrFunc(s)) return r;
        // P2 阶段 3：三件圆锥曲线「焦点弦 / 中点弦」开启时，弦 AB / 中点 M / OM 虚线（含 A/B/M 文字余量）计入辅助外接。
        if (ConicFocalChord.IsConicKind(s) && s.ConicFocalChordOn && !s.PreviewNoAux && !s.PreviewSmooth
            && !s.PreviewFocusDots && ConicFocalChord.TrySolve(s, out var fg) && fg.Valid)
        {
            var fr = RectF.Empty;
            fr.Add(fg.A.X, fg.A.Y); fr.Add(fg.B.X, fg.B.Y); fr.Add(fg.Mid.X, fg.Mid.Y);
            if (fg.HasCenter) fr.Add(fg.Center.X, fg.Center.Y);
            r.Add(fr.Inflate(18f));
        }
        if (s.ShowAxes) r.Add(AxesBoundsLocal(s));
        // 演示态（ConicDemoOn）是"强制点亮"焦点三角形 / 焦点 / 准线的（字段本身不改，见
        // UnifiedShapePanel.IsForcedOnByDemo）：这里也必须把它们算进来，否则演示中分块失效
        // （DetachForDrag / Enter/Exit / 拖 P 提交）用的 PaddedBounds 漏掉这几样，
        // 退出演示或拖完松手后那块像素留在分块里变成残影（2026-12-23）。
        bool demo = s.ConicDemoOn;

        if (s.Kind == StrokeKind.Hyperbola)
        {
            if (s.ShowAsymptotes)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var (a, b) = s.HyperbolaAsymptoteLocal(side);
                    r.Add(a.X, a.Y); r.Add(b.X, b.Y);
                }
            }
            // 两个焦点始终画（选中框不因它们跳；脏区 / 导出范围要跟着它们走）。
            var (f1, f2) = s.HyperbolaFociLocal();
            float dr = MathF.Max(Stroke.FocusDotRadius, s.ConicDotRadius());
            void AddDot(Vector2 q) { r.Add(q.X - dr, q.Y - dr); r.Add(q.X + dr, q.Y + dr); }
            AddDot(f1); AddDot(f2);
            if (s.HyperbolaFocusTriangle || demo)
            {
                var p = s.HyperbolaFocusPointLocal(s.ConicDemoOn ? s.ConicDemoBranch : s.HyperbolaFocusPointBranchLocal);
                AddDot(p);
            }
        }
        else if (s.Kind == StrokeKind.ConicEllipse)
        {
            if (s.FocusTriangle || demo)
            {
                var (f1, f2) = s.ConicEllipseFociLocal();
                var p = s.ConicEllipsePointLocal();
                float dr = MathF.Max(Stroke.FocusDotRadius, s.ConicDotRadius());
                foreach (var q in new[] { f1, f2, p })
                {
                    r.Add(q.X - dr, q.Y - dr); r.Add(q.X + dr, q.Y + dr);
                }
            }
        }
        else if (s.Kind == StrokeKind.Parabola)
        {
            // 默认极致干净：焦点只在焦点开关 / 定义图示 / 演示 / 焦点弦任一开启时计入；
            // 准线由准线开关或定义图示 / 演示强制显示；动点 P 只在定义图示 / 演示时出现。
            float dr = MathF.Max(Stroke.FocusDotRadius, s.ConicDotRadius());
            if (s.ParabolaFocusVisible)
            {
                var f = s.ParabolaFocusLocal();
                r.Add(f.X - dr, f.Y - dr); r.Add(f.X + dr, f.Y + dr);
            }
            if (s.ParabolaPointPVisible && !s.ConicDemoOn)
            {
                var p = s.ParabolaPointLocal();
                r.Add(p.X - dr, p.Y - dr); r.Add(p.X + dr, p.Y + dr);
            }
            if (s.ParabolaShowDirectrix || s.ParabolaShowDefinition || demo)
            {
                var (a, b) = ParabolaDirectrixLocal(s);
                r.Add(a.X, a.Y); r.Add(b.X, b.Y);
            }
        }
        else if (ElemFuncGeometry.IsElemFuncKind(s.Kind))
        {
            // 正态分布：3σ 标签 / 区间概率文字 / 对称轴标注可能略伸出局部框，外扩进辅助外接防残影。
            if (s.Kind == StrokeKind.NormalDist && !s.PreviewNoAux)
            {
                var nb = ElemFuncGeometry.BoxLocal(s);
                if (!nb.IsEmpty) r.Add(nb.Inflate(34f));
            }
            // 初等函数辅助层：渐近线 / 对称轴 / y=x 与反函数镜像 / 反比例面积矩形 / 定点。
            // 全部按各自的常驻开关画；演示态（ConicDemoOn）不强制点亮任何辅助项。
            if (s.ShowAsymptotes)
            {
                foreach (var (a, b) in ElemFuncGeometry.AsymptoteLines(s))
                {
                    r.Add(a.X, a.Y); r.Add(b.X, b.Y);
                }
            }
            if (s.FuncShowInverse && s.Kind is StrokeKind.Exponential or StrokeKind.Logarithmic)
            {
                if (ElemFuncGeometry.TryDiagonalLocal(s, out var da, out var db))
                {
                    r.Add(da.X, da.Y); r.Add(db.X, db.Y);
                }
                foreach (var line in ElemFuncGeometry.InversePolylines(s))
                    foreach (var q in line) r.Add(q.X, q.Y);
            }
            if (s.Kind == StrokeKind.Wave) ElemFuncWave.AddAuxBounds(ref r, s);
            if (s.Kind is StrokeKind.Sine or StrokeKind.Cosine) ElemFuncTrig.AddAuxBounds(ref r, s);
            ElemFuncTangent.AddAuxBounds(ref r, s);
            AddFourCompareBounds(ref r, s);
            if (s.FuncShowAreaRect && s.Kind == StrokeKind.Reciprocal)
            {
                foreach (var q in ElemFuncGeometry.ReciprocalAreaRectLocal(s))
                    r.Add(q.X, q.Y);
            }
            if (!s.PreviewNoAux)
            {
                float dr = ElemFuncGeometry.KeyDotRadius;
                foreach (var kp in ElemFuncGeometry.KeyPointsLocal(s))
                {
                    r.Add(kp.X - dr, kp.Y - dr); r.Add(kp.X + dr, kp.Y + dr);
                }
            }
        }
        return r;
    }

    /// <summary>四 / 五线对比：对比曲线在局部框内；参照线（指数/对数）、交点与端部标签一并计入辅助外接，刷新无残影。</summary>
    private static void AddFourCompareBounds(ref RectF r, Stroke s)
    {
        if (!s.FuncShowFourCompare || s.PreviewNoAux
            || s.Kind is not (StrokeKind.Exponential or StrokeKind.Logarithmic or StrokeKind.PowerFunc))
            return;
        if (s.Kind is StrokeKind.Exponential or StrokeKind.Logarithmic
            && ElemFuncCompare.TryReferenceLineLocal(s, out var ra, out var rb))
        {
            r.Add(ra.X, ra.Y); r.Add(rb.X, rb.Y);
        }
        const float drc = 5f;
        foreach (var hit in ElemFuncCompare.Intersections(s))
        {
            if (!hit.InBox) continue;
            r.Add(hit.Local.X - drc, hit.Local.Y - drc);
            r.Add(hit.Local.X + drc, hit.Local.Y + drc);
        }
        if (s.Kind == StrokeKind.PowerFunc)
        {
            // 五线对比的解析式标签限制在框内四角附近；整框计入，保证缩放/拖动无残影。
            var box = ElemFuncGeometry.BoxLocal(s);
            if (!box.IsEmpty)
            {
                r.Add(box.MinX, box.MinY); r.Add(box.MaxX, box.MaxY);
            }
        }
        foreach (var line in ElemFuncCompare.CurvePolylines(s))
            foreach (var q in line) r.Add(q.X, q.Y);
    }

    /// <summary>
    /// 双曲线**切换实轴方向**后的本地点表（中心 / 渐近线框不动；保持曲线 x/y 半宽与可见参数范围）。
    /// 与 `Stroke.SetHyperbolaAxis` 同一条数学；返回点表供撤销动作构造（不改对象）。
    /// </summary>
    public static Vector2[] HyperbolaAxisSwitchPoints(Stroke s, CurveAxis axis)
    {
        var pts = CopyPoints(s);
        var next = Stroke.NormalizeAxis(StrokeKind.Hyperbola, axis);
        if (s.Points.Count < 3 || next == s.EffectiveAxis) return pts;
        var o = new Vector2(pts[0].X, pts[0].Y);
        float ax = s.HyperbolaCurveALocal(), by = s.HyperbolaCurveBLocal();
        float t = s.HyperbolaTMaxLocal();
        pts[2] = Stroke.HyperbolaPoint(o, ax, by, next, 0, t);
        return pts;
    }

    /// <summary>
    /// 抛物线**换开口方向**后的本地点表：把经过点从旧基转到新基，保 p 与 span 比例
    /// （和 `Stroke.SetParabolaAxis` 同一条算式；返回点表供撤销动作构造）。
    /// </summary>
    public static Vector2[] ParabolaAxisSwitchPoints(Stroke s, CurveAxis axis)
    {
        var pts = CopyPoints(s);
        var next = Stroke.NormalizeAxis(StrokeKind.Parabola, axis);
        if (s.Points.Count < 2 || next == s.EffectiveAxis) return pts;
        var old = s.EffectiveAxis;
        var v = new Vector2(pts[0].X, pts[0].Y);
        var d = new Vector2(pts[1].X, pts[1].Y) - v;
        var (oldDir, oldPerp) = Stroke.ParabolaBasis(old);
        float along = Vector2.Dot(d, oldDir), across = Vector2.Dot(d, oldPerp);
        var (newDir, newPerp) = Stroke.ParabolaBasis(next);
        pts[1] = v + newDir * along + newPerp * across;
        return pts;
    }

    public static Vector2[] CopyPoints(Stroke s)
    {
        var pts = new Vector2[s.Points.Count];
        for (int i = 0; i < pts.Length; i++)
            pts[i] = new Vector2(s.Points[i].X, s.Points[i].Y);
        return pts;
    }

    /// <summary>
    /// 双曲线定义点手柄（a / b）拖动后的新本地点表：中心与实轴朝向不动，
    /// 只改目标实/虚半轴，并把渐近线框与经过点同步到与曲线真实斜率一致。
    ///
    /// 两处必须一起守住的量（2026-12-23 实机："长轴、短轴一拖，图像就完全不配套"）：
    ///   · **画多长不变**：保留当前的可见参数范围 t（= 原来的 <see cref="Stroke.HyperbolaTMaxLocal"/>），
    ///     经过点按同一个 t 摆回去 —— 于是曲线跟着手柄**同比例伸缩**，不会一上手就突然变长；
    ///   · **渐近线要罩得住曲线**：渐近线框按曲线半轴 × cosh(t) × 余量同比例放大
    ///     （比值 B/A 不变 → 斜率还是那条渐近线），虚线永远画到曲线端点之外。
    ///     框若只取半轴本身，t=1 时曲线端点在 cosh(1)·a 处，会从虚线尽头伸出去。
    /// </summary>
    public static Vector2[] HyperbolaResizePoints(Stroke s, float real, float imag)
    {
        var src = CopyPoints(s);
        int n = Math.Max(src.Length, 3);
        var pts = new Vector2[n];
        for (int i = 0; i < src.Length && i < n; i++) pts[i] = src[i];
        var axis = s.EffectiveAxis;
        var o = s.CurvePointLocal(0);
        float r = MathF.Max(Stroke.HyperbolaMinA, real);
        float i2 = MathF.Max(Stroke.HyperbolaMinA, imag);
        // 曲线自己的 x / y 半宽半高（两种朝向只是把实/虚半轴换个位置）
        float ax = axis == CurveAxis.TransverseX ? r : i2;
        float by = axis == CurveAxis.TransverseX ? i2 : r;
        float t = s.HyperbolaTMaxLocal();
        float k = MathF.Cosh(t) * HyperbolaAsymptoteMargin;
        pts[0] = o;
        pts[1] = o + new Vector2(ax * k, by * k);     // 渐近线框角点：与曲线同斜率、够长
        pts[2] = Stroke.HyperbolaPoint(o, ax, by, axis, 0, t);
        return pts;
    }

    /// <summary>渐近线虚线要画到曲线端点之外的那一点余量（见 <see cref="HyperbolaResizePoints"/>）。</summary>
    public const float HyperbolaAsymptoteMargin = 1.06f;

    /// <summary>按预览点表反算双曲线实半轴（拖 a 手柄时读数用，模型尚未改）。</summary>
    public static float HyperbolaRealOfPoints(Stroke s, IReadOnlyList<Vector2> pts)
    {
        if (pts == null || pts.Count < 3) return s.HyperbolaRealLocal();
        var o = pts[0];
        float A = MathF.Abs(pts[1].X - o.X), B = MathF.Abs(pts[1].Y - o.Y);
        float curveA = Stroke.HyperbolaCurveAThroughPoint(o, new Vector2(pts[2].X, pts[2].Y), A, B, s.EffectiveAxis);
        float curveB = curveA * (A > 1e-4f ? B / A : 1f);
        return s.EffectiveAxis == CurveAxis.TransverseX ? curveA : curveB;
    }

    /// <summary>按预览点表反算双曲线虚半轴（拖 b 手柄时读数用）。</summary>
    public static float HyperbolaImagOfPoints(Stroke s, IReadOnlyList<Vector2> pts)
    {
        if (pts == null || pts.Count < 3) return s.HyperbolaImagLocal();
        var o = pts[0];
        float A = MathF.Abs(pts[1].X - o.X), B = MathF.Abs(pts[1].Y - o.Y);
        float curveA = Stroke.HyperbolaCurveAThroughPoint(o, new Vector2(pts[2].X, pts[2].Y), A, B, s.EffectiveAxis);
        float curveB = curveA * (A > 1e-4f ? B / A : 1f);
        return s.EffectiveAxis == CurveAxis.TransverseX ? curveB : curveA;
    }

    /// <summary>拖双曲线 P 手柄：把局部位置折成支上参数并夹在可见范围内（与 SetHyperbolaFocusPointFromLocal 同式）。</summary>
    public static float HyperbolaFocusTFromLocal(Stroke s, Vector2 local)
    {
        var o = s.CurvePointLocal(0);
        float a = s.HyperbolaCurveALocal(), b = s.HyperbolaCurveBLocal();
        float across = s.EffectiveAxis == CurveAxis.TransverseY ? local.X - o.X : local.Y - o.Y;
        float denom = s.EffectiveAxis == CurveAxis.TransverseY ? a : b;
        float t = MathF.Asinh(across / MathF.Max(1e-3f, denom));
        return Math.Clamp(t, -s.HyperbolaTMaxLocal(), s.HyperbolaTMaxLocal());
    }
}
