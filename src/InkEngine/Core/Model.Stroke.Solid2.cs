// [职责] 立体几何第二阶段：辅助几何（高线 / 对角线 / 外接球 / 轴截面 / 截面圆）、贴右母线展开与圆心角手柄、三棱锥高考 4 构型与自由四顶点凸包消隐、3 档视角、正方体规整与 v46 字段复用。
// [测试] --unittest Solid2 / --conicpaneltest / --shapetest

using System;
using System.Collections.Generic;
using System.Numerics;

namespace InkEngine;

internal sealed partial class Stroke
{
    // =====================================================================
    //  2026-12-25 P1 阶段 1：全系立体几何统一上下文面板（默认干净、辅助全关）
    //
    //  持久化（沿用 v46 字节布局、不追加字节、不升 FormatVersion）：
    //    · ShowAsymptotes        → 主辅助开关（棱柱高线 / 长方体体对角线 / 旋转体高线 / 球截面圆）
    //    · ParabolaShowDefinition→ 次辅助开关（底面中心对角线 / 面对角线 / 轴截面）
    //    · FuncShowFormula       → 外接球轮廓
    //    · FuncShowInverse       → 长方体棱中点标记 / 旋转体侧面展开图（两类共用同一位，互不冲突）
    //    · FuncShowAreaRect      → **立体辅助 schema 标记**（老文件里立体恒为 false）：
    //                               旧存档读入时据此丢弃 ShowAsymptotes 等历史含义位并归零，保证旧图 100% 干净不变；
    //                               v47 起的立体对象由 BeginShapeAt / 各 Setter 写 true，之后开关原样往返。
    //    · TrigPeriods (1..3)    → 立体视角档位：1 标准 / 2 偏左 / 3 偏右
    //    · PrismSides (3..6)     → 棱柱 / 棱锥 / 棱台底面边数（沿用 v17 已有字段）
    // =====================================================================

    public const float CuboidCubeDepthRatio = 0.35f;
    /// <summary>圆柱侧面展开图宽度上限 = r × 3.8（防止 2πr 过宽跑出屏幕，同时明显宽于直径）。</summary>
    public const float SolidLateralNetWidthFactor = 3.8f;
    /// <summary>圆台扇环外半径过长时的视觉上限比例（相对立体外接框的长边；超过才同比例轻缩放）。</summary>
    public const float SolidLateralNetFrustumMaxRadiusFactor = 1.6f;

    /// <summary>哪些种类走本阶段的立体辅助几何（四面体仍保持老样子）。</summary>
    public static bool IsSolid2Kind(StrokeKind kind)
        => kind is StrokeKind.Cuboid or StrokeKind.Prism or StrokeKind.Pyramid or StrokeKind.Frustum
            or StrokeKind.Cylinder or StrokeKind.Cone or StrokeKind.ConeFrustum or StrokeKind.Sphere;

    // ---- 立体专属控制点的持久字段复用（复用 FuncParam，不升存档版本）----
    // 旧 .inkb 立体里 FuncParam 恒为 NaN（写端原样写 NaN），所以：
    //   · 圆台：NaN / ≤0 回退 ShapeSpec.FrustumTopScale（0.5，保持旧文件原样）；
    //   · 球截面：NaN 回退 SolidSphereSectionDefaultRatio（0.45，保持旧文件原样），0 是合法赤道截面。
    public const float SolidFrustumMinTopScale = 0.18f;
    public const float SolidFrustumMaxTopScale = 0.92f;
    public const float SolidSphereSectionMinRatio = -0.85f;
    public const float SolidSphereSectionMaxRatio = 0.85f;
    public const float SolidSphereSectionDefaultRatio = 0.45f;

    public const float SolidLateralNetMinTheta = MathF.PI / 6f;          // 30°
    public const float SolidLateralNetMaxTheta = MathF.PI * 11f / 6f;    // 330°
    public const float SolidLateralNetSnapToleranceDegrees = 4f;
    public static readonly float[] SolidLateralNetSnapDegrees =
        { 60f, 90f, 120f, 150f, 180f, 240f, 270f };

    /// <summary>侧面展开图手动圆心角（弧度），复用 FuncParamB；NaN / ≤0 = 自动按真实公式计算。</summary>
    public float SolidLateralNetCustomTheta
        => float.IsFinite(FuncParamB) && FuncParamB > 0f
            ? Math.Clamp(FuncParamB, SolidLateralNetMinTheta, SolidLateralNetMaxTheta)
            : float.NaN;

    public void SetSolidLateralNetTheta(float radians)
    {
        PrepareSolid2Edit();
        SetFuncParamB(Math.Clamp(radians, SolidLateralNetMinTheta, SolidLateralNetMaxTheta));
    }

    public void ResetSolidLateralNetTheta()
    {
        PrepareSolid2Edit();
        SetFuncParamB(float.NaN);
    }

    /// <summary>圆台（ConeFrustum）上底 / 下底半径比例 k；复用 FuncParam 持久化。</summary>
    public float SolidFrustumTopScale
        => float.IsFinite(FuncParam) && FuncParam > 0f
            ? Math.Clamp(FuncParam, SolidFrustumMinTopScale, SolidFrustumMaxTopScale)
            : ShapeSpec.FrustumTopScale;

    public void SetSolidFrustumTopScale(float scale)
    {
        PrepareSolid2Edit();
        SetFuncParam(Math.Clamp(scale, SolidFrustumMinTopScale, SolidFrustumMaxTopScale));
    }

    /// <summary>球截面圆高度 d/R（范围 [-0.85, 0.85]）；复用 FuncParam 持久化。</summary>
    public float SolidSphereSectionRatio
        => float.IsFinite(FuncParam)
            ? Math.Clamp(FuncParam, SolidSphereSectionMinRatio, SolidSphereSectionMaxRatio)
            : SolidSphereSectionDefaultRatio;

    public void SetSolidSphereSectionRatio(float ratio)
    {
        PrepareSolid2Edit();
        SetFuncParam(Math.Clamp(ratio, SolidSphereSectionMinRatio, SolidSphereSectionMaxRatio));
    }

    /// <summary>新格式立体对象标记（复用 FuncShowAreaRect 位）；旧 .inkb 立体为 false。</summary>
    public bool Solid2Schema => FuncShowAreaRect;

    public void MarkSolid2Schema() => FuncShowAreaRect = true;

    /// <summary>
    /// 立体对象进入「新辅助语义」前的一次性清理（幂等）：
    /// 老 .inkb 的立体 schema 标记是 false，ShowAsymptotes 等位可能带着历史噪音（例如 BeginShapeAt 曾对所有
    /// 非函数图形写 true）。读盘**不主动改写旧字段**（保证旧文件 / 隐藏字段往返无损）；只有第一次通过
    /// 立体面板或动作修改它时，才把噪音位归零并打上 schema 标记，之后开关与视角按新语义存取。
    /// 默认渲染也按 schema 门控：旧文件即使 raw 位是 true 也不会凭空冒出辅助线。
    /// </summary>
    public void PrepareSolid2Edit()
    {
        if (Solid2Schema) return;
        ShowAsymptotes = false;
        ParabolaShowDefinition = false;
        FuncShowFormula = false;
        FuncShowInverse = false;
        FuncShowFourCompare = false;   // ShowVertexLabels 复用位：旧文件噪音归零
        TrigPeriods = 1;
        FuncShowAreaRect = true;
    }

    // ---- 语义化开关属性（按族映射到上述复用字段）----

    /// <summary>立体视角档位：0 标准 / 1 偏左 / 2 偏右（存 TrigPeriods 1..3）。</summary>
    public int SolidViewIndex => Math.Clamp(TrigPeriods, 1, 3) - 1;

    /// <summary>棱柱一族三档视角的底面斜二测错切系数（标准档与老画法一致 = 0.5）。</summary>
    public float SolidPrismSkewFactor() => SolidViewIndex switch
    {
        1 => -0.5f,                     // 偏左：纵深轴向左倾、左侧面可见
        2 => 0.85f,                     // 偏右：纵深更长、右侧更开阔
        _ => ShapeSpec.PrismDepthSkew,  // 标准：老画法
    };

    /// <summary>棱柱 / 旋转体：高线开关（= ShowAsymptotes）。</summary>
    public bool SolidHeightOn => ShowAsymptotes;
    /// <summary>棱柱：底面中心/对角线开关（= ParabolaShowDefinition）。</summary>
    public bool SolidBaseDiagOn => ParabolaShowDefinition;
    /// <summary>长方体：体对角线开关（= ShowAsymptotes）。</summary>
    public bool SolidBodyDiagonalOn => ShowAsymptotes;
    /// <summary>长方体：面对角线开关（= ParabolaShowDefinition）。</summary>
    public bool SolidFaceDiagonalOn => ParabolaShowDefinition;
    /// <summary>长方体：12 条棱中点标记开关（= FuncShowInverse）。</summary>
    public bool SolidEdgeMidpointsOn => FuncShowInverse;
    /// <summary>圆柱 / 圆锥 / 圆台：侧面展开图开关（= FuncShowInverse，旋转体此前未使用该位）。</summary>
    public bool SolidLateralNetOn => FuncShowInverse;
    /// <summary>旋转体：轴截面开关（= ParabolaShowDefinition）。</summary>
    public bool SolidAxialSectionOn => ParabolaShowDefinition;
    /// <summary>球：截面圆与 R² = r² + d² 开关（= ShowAsymptotes）。</summary>
    public bool SolidSectionCircleOn => ShowAsymptotes;
    /// <summary>所有立体族：外接球轮廓开关（= FuncShowFormula）。</summary>
    public bool SolidCircumsphereOn => FuncShowFormula;

    public void SetSolidHeight(bool on)
    {
        PrepareSolid2Edit();
        if (ShowAsymptotes == on) return;
        ShowAsymptotes = on;
        Revision++;
    }

    public void SetSolidBaseDiag(bool on)
    {
        PrepareSolid2Edit();
        if (ParabolaShowDefinition == on) return;
        ParabolaShowDefinition = on;
        Revision++;
    }

    public void SetSolidBodyDiagonal(bool on)
    {
        PrepareSolid2Edit();
        if (ShowAsymptotes == on) return;
        ShowAsymptotes = on;
        Revision++;
    }

    public void SetSolidFaceDiagonal(bool on)
    {
        PrepareSolid2Edit();
        if (ParabolaShowDefinition == on) return;
        ParabolaShowDefinition = on;
        Revision++;
    }

    public void SetSolidEdgeMidpoints(bool on)
    {
        PrepareSolid2Edit();
        if (FuncShowInverse == on) return;
        FuncShowInverse = on;
        Revision++;
    }

    public void SetSolidLateralNet(bool on)
    {
        PrepareSolid2Edit();
        if (FuncShowInverse == on) return;
        FuncShowInverse = on;
        Revision++;
    }

    public void SetSolidAxialSection(bool on)
    {
        PrepareSolid2Edit();
        if (ParabolaShowDefinition == on) return;
        ParabolaShowDefinition = on;
        Revision++;
    }

    public void SetSolidSectionCircle(bool on)
    {
        PrepareSolid2Edit();
        if (ShowAsymptotes == on) return;
        ShowAsymptotes = on;
        Revision++;
    }

    public void SetSolidCircumsphere(bool on)
    {
        PrepareSolid2Edit();
        if (FuncShowFormula == on) return;
        FuncShowFormula = on;
        Revision++;
    }

    /// <summary>设置立体视角档位（0 标准 / 1 偏左 / 2 偏右）：重算紧框并失效几何缓存。</summary>
    public void SetSolidViewIndex(int index)
    {
        PrepareSolid2Edit();
        int next = Math.Clamp(index, 0, 2) + 1;
        if (TrigPeriods == next) return;
        TrigPeriods = next;
        RecomputeBounds();
        Revision++;
    }

    /// <summary>切换棱柱 / 棱锥 / 棱台的底面边数（3..6）：重算紧框并失效几何缓存。</summary>
    public void SetPrismSides(int sides)
    {
        PrepareSolid2Edit();
        int next = Math.Clamp(sides, MinPrismSides, MaxPrismSides);
        if (PrismSides == next) return;
        // 自由四顶点三棱锥切到 4/5/6 棱：自动折回标准底面框 3 点表示。
        if (Kind == StrokeKind.Pyramid && next != MinPrismSides && Points.Count >= 4)
            CollapseFreeTriPyramidToStandard();
        PrismSides = next;
        RecomputeBounds();
        Revision++;
    }

    /// <summary>自由四顶点三棱锥折回标准 3 点（底面框两角 + 锥顶 P）。</summary>
    public Vector2[] CollapseFreeTriPyramidPointsLocal()
    {
        var v = TriPyramidVerticesLocal();
        if (v.Length < 4) return Array.Empty<Vector2>();
        var bb = RectF.Empty;
        for (int i = 0; i < 3; i++) bb.Add(v[i].X, v[i].Y);
        return new[]
        {
            new Vector2(bb.MinX, bb.MinY),
            new Vector2(bb.MaxX, bb.MaxY),
            v[3],
        };
    }

    internal void CollapseFreeTriPyramidToStandard()
    {
        var pts = CollapseFreeTriPyramidPointsLocal();
        if (pts.Length >= 3) SetPoints(pts);
    }

    // =====================================================================
    //  长方体（Cuboid）
    // =====================================================================

    /// <summary>长方体 8 个顶点（局部坐标）：前 4 个 = 正面 左上/右上/右下/左下，后 4 个 = 背面同序。</summary>
    public Vector2[] CuboidVerticesLocal()
    {
        var (x0, y0, x1, y1) = CuboidFrontLocal();
        float d = CuboidDepthLocal();
        return new[]
        {
            new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1),
            new Vector2(x0 + d, y0 - d), new Vector2(x1 + d, y0 - d),
            new Vector2(x1 + d, y1 - d), new Vector2(x0 + d, y1 - d),
        };
    }

    /// <summary>长方体 12 条棱的中点（局部坐标）：正面 4 + 背面 4 + 四条深度棱 4。</summary>
    public Vector2[] CuboidEdgeMidpointsLocal()
    {
        var v = CuboidVerticesLocal();
        return new[]
        {
            (v[0] + v[1]) * 0.5f, (v[1] + v[2]) * 0.5f, (v[2] + v[3]) * 0.5f, (v[3] + v[0]) * 0.5f,
            (v[4] + v[5]) * 0.5f, (v[5] + v[6]) * 0.5f, (v[6] + v[7]) * 0.5f, (v[7] + v[4]) * 0.5f,
            (v[0] + v[4]) * 0.5f, (v[1] + v[5]) * 0.5f, (v[2] + v[6]) * 0.5f, (v[3] + v[7]) * 0.5f,
        };
    }

    /// <summary>长方体体心（局部坐标）。</summary>
    public Vector2 CuboidBodyCenterLocal()
    {
        var v = CuboidVerticesLocal();
        return (v[0] + v[6]) * 0.5f;
    }

    /// <summary>两条主 / 副体对角线（局部坐标）：前左上 → 后右下、前右上 → 后左下，均过体心。</summary>
    public (Vector2 A, Vector2 B)[] CuboidBodyDiagonalsLocal()
    {
        var v = CuboidVerticesLocal();
        return new[] { (v[0], v[6]), (v[1], v[7]) };
    }

    /// <summary>经典面对角线（局部坐标）：底面 前左下 → 后右下、右侧面 前右下 → 后右上。</summary>
    public (Vector2 A, Vector2 B)[] CuboidFaceDiagonalsLocal()
    {
        var v = CuboidVerticesLocal();
        return new[] { (v[3], v[6]), (v[2], v[5]) };
    }

    /// <summary>外接球（长方体）：圆心 = 体心，半径 = 体心到最远顶点的距离。</summary>
    public (Vector2 Center, float Radius) CuboidCircumsphereLocal()
    {
        var v = CuboidVerticesLocal();
        var c = CuboidBodyCenterLocal();
        float r = 0f;
        for (int i = 0; i < v.Length; i++) r = MathF.Max(r, Vector2.Distance(c, v[i]));
        return (c, r);
    }

    /// <summary>
    /// 正方体规整目标控制点（局部坐标）：保持正面左上角与宽不动，宽 = 高，
    /// 深度 = 宽 × <see cref="CuboidCubeDepthRatio"/>（标准斜二测视觉等长）。
    /// </summary>
    public Vector2[] CuboidRegularizePointsLocal()
    {
        var (x0, y0, x1, _) = CuboidFrontLocal();
        float w = MathF.Max(CuboidMinDepth, x1 - x0);
        float d = w * CuboidCubeDepthRatio;
        return new[]
        {
            new Vector2(x0, y0),
            new Vector2(x0 + w, y0 + w),
            new Vector2(x0 + w + d, y0 + w - d),
        };
    }

    /// <summary>原地规整为正方体比例（动作层用 <see cref="SetCuboidRegularizeAction"/> 做一步撤销）。</summary>
    public void RegularizeCuboidToCube()
    {
        if (Kind != StrokeKind.Cuboid) return;
        PrepareSolid2Edit();
        SetPoints(CuboidRegularizePointsLocal());
    }

    /// <summary>
    /// 自由四顶点三棱锥：`Kind == Pyramid && PrismSidesClamped == 3 && Points.Count >= 4`
    /// （`Points[0..2] = A, B, C` 底面三顶点、`Points[3] = P` 锥顶）。老 3 点三棱锥原样兼容。
    /// </summary>
    public bool IsFreeTriPyramid
        => Kind == StrokeKind.Pyramid && PrismSidesClamped == 3 && Points.Count >= 4;

    /// <summary>三棱锥四顶点（A, B, C, P）：自由模式直接读 Points；标准 3 点模式由底面框/顶点现推。</summary>
    internal Vector2[] TriPyramidVerticesLocal()
    {
        if (IsFreeTriPyramid)
        {
            return new[]
            {
                new Vector2(Points[0].X, Points[0].Y),
                new Vector2(Points[1].X, Points[1].Y),
                new Vector2(Points[2].X, Points[2].Y),
                new Vector2(Points[3].X, Points[3].Y),
            };
        }
        if (Kind == StrokeKind.Pyramid && PrismSidesClamped == 3 && Points.Count >= 2)
        {
            var b = PrismBaseLocal();
            var p = PrismApexLocal();
            return new[] { b[0], b[1], b[2], p };
        }
        return Array.Empty<Vector2>();
    }

    /// <summary>三棱锥单顶点（0=A / 1=B / 2=C / 3=P），用于手柄位置与拖动。</summary>
    public Vector2 TriPyramidVertexLocal(int index)
    {
        var v = TriPyramidVerticesLocal();
        if (v.Length < 4) return PrismBaseCenterLocal();
        return index >= 0 && index < 4 ? v[index] : v[0];
    }

    /// <summary>
    /// 自由四顶点三棱锥的实虚棱消隐判定（6 条棱顺序：AB, BC, CA, AP, BP, CP；
    /// true = 被遮挡的虚线）。规则：4 点凸包；凸包为四边形时外框 4 边实线、内部两条对角线中
    /// 底边画虚线、侧棱画实线；凸包为三角形时外框 3 边实线，若内部点是底面顶点则连向它的 3 条棱
    /// 全虚线，若内部点是顶点 P 则 3 条侧棱全实线（俯视顶视）。
    /// </summary>
    internal static void FillFreeTriPyramidEdgeHidden(ReadOnlySpan<Vector2> v, Span<bool> hidden6)
    {
        for (int i = 0; i < 6; i++) hidden6[i] = false;
        if (v.Length < 4) return;
        Span<int> hull = stackalloc int[4];
        int hn = Solid2Math.Hull4(v, hull, out int interior);
        if (hn < 3) return;
        Span<bool> onHull = stackalloc bool[6];
        for (int i = 0; i < hn; i++)
        {
            int a = hull[i], b = hull[(i + 1) % hn];
            int e = EdgeIndex(a, b);
            if (e >= 0) onHull[e] = true;
        }
        if (hn == 4)
        {
            // 剩下的两条必为对角线：一条底边 + 一条侧棱；底边在后方画虚线、侧棱在前方画实线。
            for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                {
                    int e = EdgeIndex(a, b);
                    if (e < 0 || onHull[e]) continue;
                    if (a < 3 && b < 3) hidden6[e] = true;   // 底边对角线 → 虚线
                }
        }
        else if (hn == 3)
        {
            // 内部点若是底面顶点：连向它的 3 条棱全部虚线；若是顶点 P：侧棱全实线（不标虚）。
            if (interior >= 0 && interior < 3)
                for (int k = 0; k < 4; k++)
                {
                    if (k == interior) continue;
                    int e = EdgeIndex(interior, k);
                    if (e >= 0) hidden6[e] = true;
                }
        }
    }

    private static int EdgeIndex(int a, int b)
    {
        if (a > b) (a, b) = (b, a);
        return (a, b) switch
        {
            (0, 1) => 0, (1, 2) => 1, (0, 2) => 2,
            (0, 3) => 3, (1, 3) => 4, (2, 3) => 5,
            _ => -1,
        };
    }

    /// <summary>自由四顶点三棱锥的 6 条棱实虚墨迹（渲染 / 熔墨共用）。</summary>
    private List<InkPiece> FreeTriPyramidEdges(bool hidden)
    {
        var list = new List<InkPiece>(3);
        var v = TriPyramidVerticesLocal();
        if (v.Length < 4) return list;
        Span<bool> hidden6 = stackalloc bool[6];
        FillFreeTriPyramidEdgeHidden(v, hidden6);
        ReadOnlySpan<(int A, int B)> edges = stackalloc (int, int)[]
        {
            (0, 1), (1, 2), (2, 0), (0, 3), (1, 3), (2, 3),
        };
        for (int e = 0; e < 6; e++)
        {
            if (hidden6[e] != hidden) continue;
            var (a, b) = edges[e];
            list.Add(new InkPiece(new List<Vector2>(2) { v[a], v[b] }, hidden));
        }
        return list;
    }

    /// <summary>三棱锥高考 4 大构型（一键切换，基于当前外接范围规整）。</summary>
    internal enum TriPyramidPreset
    {
        Regular,               // 正三棱锥：还原标准正三棱锥（3 点标准模式）
        LateralPerpendicular,  // 侧棱垂底 PA⊥面：A 左后、B 前右、C 右后，P 在 A 正上方
        WallCorner,            // 墙角三棱锥：O 为墙角，三条互相垂直棱按斜二测张开
        SideFacePerpendicular, // 侧面垂底 面⊥面：P 在底面后边中点正上方
    }

    /// <summary>生成三棱锥高考构型的控制点（正三棱锥 = 3 点标准模式；其余 = 4 点自由模式）。</summary>
    public Vector2[] TriPyramidPresetPointsLocal(TriPyramidPreset preset)
    {
        var v = TriPyramidVerticesLocal();
        if (v.Length < 4) return Array.Empty<Vector2>();
        var bb = RectF.Empty;
        foreach (var p in v) bb.Add(p.X, p.Y);
        float x0 = bb.MinX, y0 = bb.MinY, x1 = bb.MaxX, y1 = bb.MaxY;
        float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
        float W = MathF.Max(60f, x1 - x0), H = MathF.Max(60f, y1 - y0);
        float topY = y0;

        if (preset == TriPyramidPreset.Regular)
        {
            var baseBox = RectF.Empty;
            if (IsFreeTriPyramid)
            {
                baseBox.Add(v[0].X, v[0].Y);
                baseBox.Add(v[1].X, v[1].Y);
                baseBox.Add(v[2].X, v[2].Y);
            }
            else
            {
                var (bx0, by0, bx1, by1) = PrismBaseBoxLocal();
                baseBox.Add(bx0, by0); baseBox.Add(bx1, by1);
            }
            float apexX = (baseBox.MinX + baseBox.MaxX) * 0.5f;
            float apexY = v[3].Y;
            if (apexY >= baseBox.MinY - 4f)
                apexY = baseBox.MinY - MathF.Max(40f, 0.6f * (baseBox.MaxY - baseBox.MinY));
            return new[]
            {
                new Vector2(baseBox.MinX, baseBox.MinY),
                new Vector2(baseBox.MaxX, baseBox.MaxY),
                new Vector2(apexX, apexY),
            };
        }

        if (preset == TriPyramidPreset.LateralPerpendicular)
        {
            float ay = topY + 0.62f * H;
            var a = new Vector2(cx - 0.42f * W, ay - 0.10f * H);   // 左后
            var b = new Vector2(cx + 0.30f * W, ay + 0.14f * H);   // 前右
            var c = new Vector2(cx + 0.42f * W, ay - 0.08f * H);   // 右后
            var p = new Vector2(a.X, topY);                        // 严格在 A 正上方
            return new[] { a, b, c, p };
        }

        if (preset == TriPyramidPreset.WallCorner)
        {
            float L = MathF.Max(30f, 0.60f * MathF.Min(W, H));
            // 三条棱投影端点总跨度 1 + 0.65/√2 ≈ 1.4596L，按中心对齐原外接框。
            const float diagComp = 0.65f * 0.70710678f;
            float ox = cx - (1f - diagComp) * 0.5f * L;
            float oy = cy + (1f - diagComp) * 0.5f * L;
            var o = new Vector2(ox, oy);
            var a = o + new Vector2(-diagComp * L, diagComp * L);   // 斜向左前
            var b = o + new Vector2(L, 0f);                         // 水平向右
            var c = o + new Vector2(0f, -L);                        // 竖直向上（锥顶 P）
            return new[] { o, a, b, c };
        }

        // SideFacePerpendicular
        float backY = topY + 0.32f * H;
        var bl = new Vector2(cx - 0.40f * W, backY);
        var cr = new Vector2(cx + 0.40f * W, backY);
        var apexP = new Vector2(cx, topY);                          // 后边 BC 中点正上方
        var frontA = new Vector2(cx - 0.06f * W, topY + 0.78f * H);
        return new[] { frontA, bl, cr, apexP };
    }

    /// <summary>
    /// 高线垂足：从顶心 / 顶点向底面所在水平线作垂直投影——与底心同高、横坐标跟顶心。
    /// 直棱柱 / 正棱锥退回底心；斜棱柱 / 斜棱锥同样正确落在底面所在水平线上。
    /// 自由四顶点三棱锥：顶点 P 在某底顶点正上方 → 垂足就是该顶点（PA⊥面）；
    /// 在底边中点正上方 → 垂足就是该中点；否则退回底心同高。
    /// </summary>
    public Vector2 PrismHeightFootLocal()
    {
        if (IsFreeTriPyramid)
        {
            var v = TriPyramidVerticesLocal();
            var apex = v[3];
            const float eps = 0.1f;
            for (int i = 0; i < 3; i++)
                if (MathF.Abs(apex.X - v[i].X) <= eps) return v[i];
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3;
                var mid = (v[i] + v[j]) * 0.5f;
                if (MathF.Abs(apex.X - mid.X) <= eps) return mid;
            }
            return new Vector2(apex.X, PrismBaseCenterLocal().Y);
        }
        return new(PrismApexLocal().X, PrismBaseCenterLocal().Y);
    }

    /// <summary>墙角三棱锥外接球：球心 = 墙角 O 与长方体对角顶点 D 的中点，半径覆盖四顶点。</summary>
    private bool TryWallCornerCircumsphere(out Vector2 center, out float radius)
    {
        center = default; radius = 0f;
        var v = TriPyramidVerticesLocal();
        if (v.Length < 4) return false;
        Span<int> hull = stackalloc int[4];
        int hn = Solid2Math.Hull4(v, hull, out int interior);
        if (hn != 3 || interior < 0 || interior >= 3) return false;
        var o = v[interior];
        Span<Vector2> dirs = stackalloc Vector2[3];
        int dn = 0;
        for (int i = 0; i < 4; i++)
        {
            if (i == interior) continue;
            var d = v[i] - o;
            if (d.LengthSquared() < 1e-6f) return false;
            dirs[dn++] = d;
        }
        bool right = false, up = false, oblique = false;
        for (int i = 0; i < 3; i++)
        {
            var d = dirs[i];
            float len = d.Length();
            if (MathF.Abs(d.Y) <= 0.28f * len && d.X > 0f) right = true;
            if (MathF.Abs(d.X) <= 0.28f * len && d.Y < 0f) up = true;
            if (d.X < -0.15f * len && d.Y > 0.15f * len) oblique = true;
        }
        if (!(right && up && oblique)) return false;
        // D = O + (A-O)+(B-O)+(C-O)，球心 = (O+D)/2 = (A+B+C-O)/2。
        var sum = Vector2.Zero;
        for (int i = 0; i < 4; i++) if (i != interior) sum += v[i];
        center = (sum - o) * 0.5f;
        float maxD = 0f;
        for (int i = 0; i < 4; i++) maxD = MathF.Max(maxD, Vector2.Distance(center, v[i]));
        radius = maxD;
        return true;
    }

    // =====================================================================
    //  棱柱 / 棱锥 / 棱台（Prism / Pyramid / Frustum）
    // =====================================================================

    /// <summary>顶面中心（棱柱 / 棱台）或顶点（棱锥）——即第 2 笔那个中心。</summary>
    public Vector2 PrismTopCenterLocal() => PrismApexLocal();

    /// <summary>底面中心 / 对角线辅助线（局部坐标）：偶数边连相对顶点；奇数边连各顶点到底心。</summary>
    public (Vector2 A, Vector2 B)[] PrismBaseDiagonalsLocal()
    {
        var b = PrismBaseLocal();
        int n = b.Length;
        var c = PrismBaseCenterLocal();
        if ((n & 1) == 0)
        {
            var segs = new (Vector2 A, Vector2 B)[n / 2];
            for (int k = 0; k < segs.Length; k++) segs[k] = (b[k], b[k + n / 2]);
            return segs;
        }
        var odd = new (Vector2 A, Vector2 B)[n];
        for (int k = 0; k < n; k++) odd[k] = (b[k], c);
        return odd;
    }

    /// <summary>棱柱 / 棱锥 / 棱台的棱中点（与 <see cref="ShapeAnchorSnap"/> 的 Midpoint 锚点同一份口径）。</summary>
    public Vector2[] PrismEdgeMidpointsLocal()
    {
        if (Points.Count < 2) return Array.Empty<Vector2>();
        var b = PrismBaseLocal();
        int n = b.Length;
        if (Points.Count < 3)
        {
            var only = new Vector2[n];
            for (int i = 0; i < n; i++) only[i] = (b[i] + b[(i + 1) % n]) * 0.5f;
            return only;
        }
        var top = PrismTopLocal();
        if (Kind == StrokeKind.Pyramid)
        {
            var apex = PrismApexLocal();
            var py = new Vector2[n * 2];
            for (int i = 0; i < n; i++)
            {
                py[i] = (b[i] + b[(i + 1) % n]) * 0.5f;
                py[n + i] = (b[i] + apex) * 0.5f;
            }
            return py;
        }
        var mids = new Vector2[n * 3];
        for (int i = 0; i < n; i++)
        {
            mids[i] = (b[i] + b[(i + 1) % n]) * 0.5f;
            mids[n + i] = (top[i] + top[(i + 1) % n]) * 0.5f;
            mids[n * 2 + i] = (b[i] + top[i]) * 0.5f;
        }
        return mids;
    }

    /// <summary>棱柱 / 棱锥 / 棱台估算外接球；自由四顶点墙角构型按墙角长方体体对角线定球心 / 半径。</summary>
    public (Vector2 Center, float Radius) PrismCircumsphereLocal()
    {
        if (IsFreeTriPyramid)
        {
            if (TryWallCornerCircumsphere(out var cornerCenter, out float cornerR))
                return (cornerCenter, cornerR);
            var fv = TriPyramidVerticesLocal();
            return Solid2Math.MinEnclosingCircle(fv);
        }
        var pts = new List<Vector2>();
        var b = PrismBaseLocal();
        for (int i = 0; i < b.Length; i++) pts.Add(b[i]);
        if (Points.Count >= 3)
        {
            var top = PrismTopLocal();
            for (int i = 0; i < top.Length; i++) pts.Add(top[i]);
        }
        return Solid2Math.MinEnclosingCircle(pts);
    }

    // =====================================================================
    //  圆柱 / 圆锥 / 圆台 / 球（旋转体）
    // =====================================================================

    /// <summary>旋转体高线：上端（圆柱顶心 / 圆锥顶点 / 圆台上底心）与下端（底面圆心）。</summary>
    public (Vector2 Top, Vector2 Bottom) SolidHeightAxisLocal()
    {
        var (cx, topCy, botCy, rx, ry) = SolidEllipsesLocal();
        _ = rx; _ = ry;
        return Kind switch
        {
            StrokeKind.Cone => (ConeApexLocal(), new Vector2(cx, botCy)),
            StrokeKind.ConeFrustum => (ConeFrustumTopLocal().Center, new Vector2(cx, botCy)),
            _ => (new Vector2(cx, topCy), new Vector2(cx, botCy)),
        };
    }

    /// <summary>底面圆心与底面半径端点（向右）。</summary>
    public (Vector2 Center, Vector2 Rim) SolidBaseRadiusLocal()
    {
        var (cx, _, botCy, rx, _) = SolidEllipsesLocal();
        return (new Vector2(cx, botCy), new Vector2(cx + rx, botCy));
    }

    /// <summary>
    /// 轴截面多边形（局部坐标）：
    /// 圆柱 = 矩形、圆锥 = 等腰三角形、圆台 = 等腰梯形。
    /// </summary>
    public Vector2[] SolidAxialSectionPolygonLocal()
    {
        var (cx, topCy, botCy, rx, _) = SolidEllipsesLocal();
        switch (Kind)
        {
            case StrokeKind.Cylinder:
                return new[]
                {
                    new Vector2(cx - rx, topCy), new Vector2(cx + rx, topCy),
                    new Vector2(cx + rx, botCy), new Vector2(cx - rx, botCy),
                };
            case StrokeKind.Cone:
                return new[]
                {
                    ConeApexLocal(), new Vector2(cx + rx, botCy), new Vector2(cx - rx, botCy),
                };
            case StrokeKind.ConeFrustum:
            {
                var (tc, trx, try_) = ConeFrustumTopLocal();
                _ = try_;
                return new[]
                {
                    new Vector2(tc.X - trx, tc.Y), new Vector2(tc.X + trx, tc.Y),
                    new Vector2(cx + rx, botCy), new Vector2(cx - rx, botCy),
                };
            }
            default:
                return Array.Empty<Vector2>();
        }
    }

    /// <summary>外接球赤道椭圆半轴：长半轴 = R，短半轴 = R × SolidEllipseRatio（与球工具同一俯角）。</summary>
    public static (float Rx, float Ry) SolidCircumsphereEquatorRadii(float radius)
        => (radius, MathF.Max(0.5f, radius * SolidEllipseRatio));

    /// <summary>
    /// 旋转体（圆柱 / 圆锥 / 圆台）外接球：形体关于中轴左右对称，球心必在中轴上；
    /// 用解析式求椭圆上最远点，再三分搜索球心纵坐标，保证包住上下底完整椭圆边缘。
    /// </summary>
    public (Vector2 Center, float Radius) RevolutionCircumsphereLocal()
    {
        var (cx, topCy, botCy, rx, ry) = SolidEllipsesLocal();
        var (x0, y0, x1, y1) = SolidRectLocal();
        _ = x0; _ = x1;
        double lo = y0, hi = y1;
        if (!(hi > lo + 1e-4)) hi = lo + 1.0;

        bool hasApex = false; double apexY = 0;
        bool has1 = false; double e1y = 0, e1rx = 0, e1ry = 0;
        bool has2 = false; double e2y = 0, e2rx = 0, e2ry = 0;
        switch (Kind)
        {
            case StrokeKind.Cone:
                hasApex = true; apexY = ConeApexLocal().Y;
                has1 = true; e1y = botCy; e1rx = rx; e1ry = ry;
                break;
            case StrokeKind.ConeFrustum:
            {
                var (tc, trx, try_) = ConeFrustumTopLocal();
                has1 = true; e1y = tc.Y; e1rx = trx; e1ry = try_;
                has2 = true; e2y = botCy; e2rx = rx; e2ry = ry;
                break;
            }
            case StrokeKind.Cylinder:
                has1 = true; e1y = topCy; e1rx = rx; e1ry = ry;
                has2 = true; e2y = botCy; e2rx = rx; e2ry = ry;
                break;
        }

        double l = lo, h = hi;
        for (int i = 0; i < 72; i++)
        {
            double m1 = l + (h - l) / 3.0;
            double m2 = h - (h - l) / 3.0;
            double d1 = Solid2Math.AxisSymmetricMaxDistSq(m1, hasApex, apexY,
                has1, e1y, e1rx, e1ry, has2, e2y, e2rx, e2ry);
            double d2 = Solid2Math.AxisSymmetricMaxDistSq(m2, hasApex, apexY,
                has1, e1y, e1rx, e1ry, has2, e2y, e2rx, e2ry);
            if (d1 <= d2) h = m2; else l = m1;
        }
        double cy = (l + h) * 0.5;
        double maxSq = Solid2Math.AxisSymmetricMaxDistSq(cy, hasApex, apexY,
            has1, e1y, e1rx, e1ry, has2, e2y, e2rx, e2ry);
        return (new Vector2(cx, (float)cy), (float)Math.Sqrt(Math.Max(0.0, maxSq)) + 1e-3f);
    }

    /// <summary>
    /// 外接球半径 R 的示意终点：立体上离球心最远的一个可见顶点 /
    /// 旋转体轮廓点（用于从球心 O 到该点画虚线半径）。
    /// </summary>
    public Vector2 SolidCircumsphereRadiusAnchorLocal()
    {
        switch (Kind)
        {
            case StrokeKind.Cuboid:
            {
                var (c, _) = CuboidCircumsphereLocal();
                var v = CuboidVerticesLocal();
                var best = v[0]; float bd = -1f;
                for (int i = 0; i < v.Length; i++)
                {
                    float d = Vector2.DistanceSquared(v[i], c);
                    if (d > bd) { bd = d; best = v[i]; }
                }
                return best;
            }
            case StrokeKind.Prism:
            case StrokeKind.Pyramid:
            case StrokeKind.Frustum:
            {
                var (c, _) = PrismCircumsphereLocal();
                var best = c; float bd = -1f;
                foreach (var v in PrismBaseLocal())
                {
                    float d = Vector2.DistanceSquared(v, c);
                    if (d > bd) { bd = d; best = v; }
                }
                if (Points.Count >= 3)
                {
                    foreach (var v in PrismTopLocal())
                    {
                        float d = Vector2.DistanceSquared(v, c);
                        if (d > bd) { bd = d; best = v; }
                    }
                }
                return best;
            }
            case StrokeKind.Cylinder:
            case StrokeKind.Cone:
            case StrokeKind.ConeFrustum:
            {
                var (c, _) = RevolutionCircumsphereLocal();
                var (cx, topCy, botCy, rx, ry) = SolidEllipsesLocal();
                var best = c; float bd = -1f;
                void Consider(Vector2 p)
                {
                    float d = Vector2.DistanceSquared(p, c);
                    if (d > bd) { bd = d; best = p; }
                }
                if (Kind == StrokeKind.Cone)
                {
                    Consider(ConeApexLocal());
                    Consider(Solid2Math.FarthestOnEllipse(cx, c.Y, botCy, rx, ry, 0.0, 1.0));
                }
                else if (Kind == StrokeKind.ConeFrustum)
                {
                    var (tc, trx, try_) = ConeFrustumTopLocal();
                    Consider(Solid2Math.FarthestOnEllipse(cx, c.Y, tc.Y, trx, try_, -1.0, 1.0));
                    Consider(Solid2Math.FarthestOnEllipse(cx, c.Y, botCy, rx, ry, 0.0, 1.0));
                }
                else
                {
                    Consider(Solid2Math.FarthestOnEllipse(cx, c.Y, topCy, rx, ry, -1.0, 1.0));
                    Consider(Solid2Math.FarthestOnEllipse(cx, c.Y, botCy, rx, ry, 0.0, 1.0));
                }
                return best;
            }
            default:
                return default;
        }
    }

    /// <summary>
    /// 圆柱 / 圆锥 / 圆台侧面展开图（局部坐标纯解析模型，随立体尺寸实时联动）：
    ///   · 圆柱 = 矩形：贴右母线展开，左边界 = cx + rx（与圆柱右侧母线重合），
    ///     高 = 母线长 h，宽 = min(2πr, 3.8r)，上下边严格对齐母线顶部 / 底部（topCy / botCy）；
    ///   · 圆锥 = 扇形：顶点与圆锥顶点对齐、起始半径边紧贴圆锥右侧母线（重合），向右张开 θ；
    ///   · 圆台 = 扇环：圆心 = 右母线向上延长线与轴线的交点（还原圆锥顶点），
    ///     起始母线边紧贴圆台右侧母线（外弧起点 = 下底右端、内弧起点 = 上底右端），向右张开 θ。
    /// 圆心角默认按真实公式自动计算（θ = 2πr / l），也可由 FuncParamB 存用户手动值（30°..330°）。
    /// 四周半径与角度都按局部坐标 (x 右, y 下)。
    /// </summary>
    public SolidLateralNetLocal SolidLateralNetLocal()
    {
        var net = new SolidLateralNetLocal();
        if (Points.Count < 2) return net;
        float manualTheta = SolidLateralNetCustomTheta;

        switch (Kind)
        {
            case StrokeKind.Cylinder:
            {
                var (cx, topCy, botCy, rx, _) = SolidEllipsesLocal();
                float h = MathF.Max(1f, botCy - topCy);
                float bottomY = botCy > topCy ? botCy : topCy + h;
                float wNet = MathF.Min(2f * MathF.PI * rx, rx * SolidLateralNetWidthFactor);
                // 与圆锥 / 圆台保持同一口径：展开图左边界紧贴圆柱右侧母线（不再留 0.28× 宽的空白间距）。
                float leftX = cx + rx;
                var rect = new RectF { MinX = leftX, MinY = topCy, MaxX = leftX + wNet, MaxY = bottomY };
                net.Kind = Kind;
                net.Rect = rect;
                net.Bounds = rect;
                net.Height = h;
                net.BaseRadius = rx;
                net.Slant = h;
                net.BaseArcLength = 2f * MathF.PI * rx;
                net.TopArcLength = 2f * MathF.PI * rx;
                return net;
            }
            case StrokeKind.Cone:
            {
                var (cx, _, botCy, rx, _) = SolidEllipsesLocal();
                var apex = ConeApexLocal();
                float h = MathF.Max(1f, botCy - apex.Y);
                float r = rx;
                float l = MathF.Sqrt(r * r + h * h);
                float autoTheta = Math.Clamp(2f * MathF.PI * r / l, 0.35f, 2f * MathF.PI - 0.15f);
                float theta = float.IsNaN(manualTheta) ? autoTheta : manualTheta;
                // 右侧母线（顶点 → 下底右端）方向；扇形以该母线为起始边，向右张开。
                float seam = MathF.Atan2(botCy - apex.Y, cx + rx - apex.X);
                float start = seam;
                float end = seam - theta;
                var bb = ArcBounds(apex, l, start, end);
                bb.Add(apex.X, apex.Y);
                net.Kind = Kind;
                net.Apex = apex;
                net.OuterRadius = l;
                net.InnerRadius = 0f;
                net.Theta = theta;
                net.StartAngle = start;
                net.EndAngle = end;
                net.Height = h;
                net.BaseRadius = r;
                net.Slant = l;
                net.BaseArcLength = 2f * MathF.PI * r;
                net.Bounds = bb;
                return net;
            }
            case StrokeKind.ConeFrustum:
            {
                var (cx, _, botCy, rx, _) = SolidEllipsesLocal();
                var (tc, trx, _) = ConeFrustumTopLocal();
                float R = rx;
                float r = trx;
                float h = MathF.Max(1f, botCy - tc.Y);
                float diff = MathF.Max(1e-3f, R - r);
                float l = MathF.Sqrt(diff * diff + h * h);
                // 还原圆锥顶点：右母线（下底右端 → 上底右端）向上延长线与轴线 x = cx 的交点。
                float apexY = botCy - h * R / diff;
                var apex = new Vector2(cx, apexY);
                float outer = l * R / diff;
                float inner = l * r / diff;
                float autoTheta = Math.Clamp(2f * MathF.PI * R / outer, 0.35f, 2f * MathF.PI - 0.15f);
                float theta = float.IsNaN(manualTheta) ? autoTheta : manualTheta;
                float seam = MathF.Atan2(botCy - apex.Y, R);
                float start = seam;
                float end = seam - theta;
                var bb = ArcBounds(apex, outer, start, end);
                if (inner > 0.01f) bb.Add(ArcBounds(apex, inner, start, end));
                else bb.Add(apex.X, apex.Y);
                net.Kind = Kind;
                net.Apex = apex;
                net.OuterRadius = outer;
                net.InnerRadius = inner;
                net.Theta = theta;
                net.StartAngle = start;
                net.EndAngle = end;
                net.Height = h;
                net.BaseRadius = R;
                net.TopRadius = r;
                net.Slant = l;
                net.BaseArcLength = 2f * MathF.PI * R;
                net.TopArcLength = 2f * MathF.PI * r;
                net.Bounds = bb;
                return net;
            }
            default:
                return net;
        }
    }

    /// <summary>圆心角拖动手柄：展开扇形 / 扇环外弧的终止端点（起始边紧贴右母线不动）。</summary>
    public Vector2 SolidLateralNetThetaHandleLocal()
    {
        var net = SolidLateralNetLocal();
        if (!net.Visible || net.Kind == StrokeKind.Cylinder || !(net.OuterRadius > 1e-3f))
            return Vector2.Zero;
        return net.Apex + new Vector2(MathF.Cos(net.EndAngle), MathF.Sin(net.EndAngle)) * net.OuterRadius;
    }

    /// <summary>由指针局部坐标反算展开圆心角（弧度，夹在 30°..330°；默认吸附 60/90/120/150/180/240/270°，容差 ±4°）。</summary>
    public float SolidLateralNetThetaFromPointer(Vector2 pointerLocal, bool snap = true)
    {
        if (Kind is not (StrokeKind.Cone or StrokeKind.ConeFrustum)) return float.NaN;
        var net = SolidLateralNetLocal();
        if (!(net.OuterRadius > 1e-3f)) return float.NaN;
        float a = MathF.Atan2(pointerLocal.Y - net.Apex.Y, pointerLocal.X - net.Apex.X);
        float theta = net.StartAngle - a;
        while (theta < 0f) theta += MathF.Tau;
        while (theta >= MathF.Tau) theta -= MathF.Tau;
        theta = Math.Clamp(theta, SolidLateralNetMinTheta, SolidLateralNetMaxTheta);
        if (snap)
        {
            float deg = theta * 180f / MathF.PI;
            for (int i = 0; i < SolidLateralNetSnapDegrees.Length; i++)
            {
                float target = SolidLateralNetSnapDegrees[i];
                if (MathF.Abs(deg - target) <= SolidLateralNetSnapToleranceDegrees)
                {
                    theta = target * MathF.PI / 180f;
                    break;
                }
            }
        }
        return theta;
    }

    /// <summary>圆弧包围盒（局部坐标，圆心 center）：端点 + 落在弧内的所有 π/2 极值角（支持 start &gt; end / 任意负角）。</summary>
    private static RectF ArcBounds(Vector2 center, float radius, float start, float end)
    {
        var bb = RectF.Empty;
        if (!(radius > 0f)) return bb;
        void AddAt(float a) => bb.Add(center.X + radius * MathF.Cos(a), center.Y + radius * MathF.Sin(a));
        AddAt(start);
        AddAt(end);
        float lo = MathF.Min(start, end), hi = MathF.Max(start, end);
        int k0 = (int)MathF.Ceiling(lo / (MathF.PI * 0.5f));
        int k1 = (int)MathF.Floor(hi / (MathF.PI * 0.5f));
        for (int k = k0; k <= k1; k++) AddAt(k * MathF.PI * 0.5f);
        return bb;
    }

    /// <summary>
    /// 球截面圆几何（局部坐标）：水平截面高度 d 由 <see cref="SolidSphereSectionRatio"/> 决定
    /// （复用 FuncParam 持久化，默认 0.45R，夹在 ±0.85R）。r = √(R² − d²)，O₁ = O + (0, −d)；
    /// 右手端点 P = O₁ + (r, 0) 同时落在球轮廓圆上（OP = R）。d 可为负（截面在球心下方），公式仍成立。
    /// </summary>
    public (Vector2 O, Vector2 O1, float R, float d, float r) SphereSectionLocal()
    {
        var (c, R) = SphereLocal();
        float d = R * SolidSphereSectionRatio;
        float r = MathF.Sqrt(MathF.Max(0f, R * R - d * d));
        return (c, new Vector2(c.X, c.Y - d), R, d, r);
    }

    // =====================================================================
    //  全系立体专属几何控制点（位置 + 拖动纯算式；渲染与拖动共用）
    //
    //  四角等比缩放仍走选区框的四个角，四边中点拉伸隐藏；这里只管"改形体"的几何手柄。
    //  纯算式写成 Fill... 写入调用方提供的 Span（拖动每帧零分配），位置算式喂给 ShapeHandleLocal。
    // =====================================================================

    /// <summary>长方体宽手柄：正面右边中点。</summary>
    public Vector2 CuboidWidthHandleLocal()
    {
        var (_, y0, x1, y1) = CuboidFrontLocal();
        return new Vector2(x1, (y0 + y1) * 0.5f);
    }

    /// <summary>长方体高手柄：正面顶边中点。</summary>
    public Vector2 CuboidHeightHandleLocal()
    {
        var (x0, y0, x1, _) = CuboidFrontLocal();
        return new Vector2((x0 + x1) * 0.5f, y0);
    }

    /// <summary>长方体深手柄：背面右下角（始终在 45° 深度线上）。</summary>
    public Vector2 CuboidDepthHandleLocal()
    {
        var (_, _, x1, y1) = CuboidFrontLocal();
        float d = CuboidDepthLocal();
        return new Vector2(x1 + d, y1 - d);
    }

    /// <summary>长方体顶面中心（「等高」吸附胶囊的锚点）。</summary>
    public Vector2 CuboidTopFaceCenterLocal()
    {
        var (x0, y0, x1, _) = CuboidFrontLocal();
        float d = CuboidDepthLocal();
        return new Vector2((x0 + x1) * 0.5f + d * 0.5f, y0 - d * 0.5f);
    }

    /// <summary>长方体宽手柄拖动：只改正面宽 w，正面左边 / 高度 / 45° 深度不变。</summary>
    internal void FillCuboidWidthHandlePoints(float pointerX, float minWidth, Span<Vector2> dst)
    {
        if (dst.Length < 3) return;
        var (x0, y0, x1, y1) = CuboidFrontLocal();
        float d = CuboidDepthLocal();
        float nx1 = MathF.Max(x0 + MathF.Max(minWidth, 0.5f), pointerX);
        dst[0] = new Vector2(x0, y0);
        dst[1] = new Vector2(nx1, y1);
        dst[2] = new Vector2(nx1 + d, y1 - d);
    }

    /// <summary>长方体高手柄拖动：只改正面高 h；底边与 45° 深度不动。</summary>
    internal void FillCuboidHeightHandlePoints(float pointerY, float minHeight, Span<Vector2> dst)
    {
        if (dst.Length < 3) return;
        var (x0, y0, x1, y1) = CuboidFrontLocal();
        float d = CuboidDepthLocal();
        float ny0 = MathF.Min(pointerY, y1 - MathF.Max(minHeight, 0.5f));
        dst[0] = new Vector2(x0, ny0);
        dst[1] = new Vector2(x1, y1);
        dst[2] = new Vector2(x1 + d, y1 - d);
    }

    /// <summary>长方体深手柄拖动：指针投影到 45° 深度线上，只改 d，前面矩形不动。</summary>
    internal void FillCuboidDepthHandlePoints(Vector2 pointer, float minDepth, Span<Vector2> dst)
    {
        if (dst.Length < 3) return;
        var (x0, y0, x1, y1) = CuboidFrontLocal();
        float d = MathF.Max(MathF.Max(minDepth, 0.5f),
            ((pointer.X - x1) + (y1 - pointer.Y)) * 0.5f);
        dst[0] = new Vector2(x0, y0);
        dst[1] = new Vector2(x1, y1);
        dst[2] = new Vector2(x1 + d, y1 - d);
    }

    /// <summary>圆柱 / 圆锥 / 圆台：底面半径手柄 = 下底椭圆右端点。</summary>
    public Vector2 SolidBaseRadiusHandleLocal() => SolidBaseRadiusLocal().Rim;

    /// <summary>圆柱 / 圆锥 / 圆台：高手柄 = 顶面中心 / 圆锥顶点 / 圆台上底中心。</summary>
    public Vector2 SolidHeightHandleLocal() => SolidHeightAxisLocal().Top;

    /// <summary>圆台上底半径手柄 = 上底椭圆右端点。</summary>
    public Vector2 ConeFrustumTopRadiusHandleLocal()
    {
        var (tc, trx, _) = ConeFrustumTopLocal();
        return new Vector2(tc.X + trx, tc.Y);
    }

    /// <summary>
    /// 旋转体底面半径手柄拖动：以 cx 为轴左右对称改 rx；ry = rx × SolidEllipseRatio 自动保持俯角，
    /// 同时锁定上下椭圆的圆心纵坐标（圆锥锁顶点与下底中心）→ 只改半径，不改高。
    /// </summary>
    internal void FillRevolutionRadiusHandlePoints(float pointerX, float minRadius, Span<Vector2> dst)
    {
        if (dst.Length < 2) return;
        var (x0, y0, x1, y1) = SolidRectLocal();
        float rx0 = MathF.Max(0.5f, (x1 - x0) * 0.5f);
        float ry0 = MathF.Max(0.5f, rx0 * SolidEllipseRatio);
        float cx = (x0 + x1) * 0.5f;
        float rx = MathF.Max(MathF.Max(minRadius, 0.5f), pointerX - cx);
        float ry = MathF.Max(0.5f, rx * SolidEllipseRatio);
        float topCy = y0 + ry0;
        float bottomCy = y1 - ry0;
        float newY0, newY1;
        if (Kind == StrokeKind.Cone)
        {
            newY0 = y0;                       // 圆锥顶点不动
            newY1 = bottomCy + ry;            // 下底椭圆的底边随 ry 外扩，中心不动
        }
        else if (Kind == StrokeKind.ConeFrustum)
        {
            float k = SolidFrustumTopScale;
            float topCenter = y0 + ry0 * k;
            newY0 = topCenter - ry * k;
            newY1 = bottomCy + ry;
        }
        else
        {
            newY0 = topCy - ry;
            newY1 = bottomCy + ry;
        }
        dst[0] = new Vector2(cx - rx, newY0);
        dst[1] = new Vector2(cx + rx, newY1);
    }

    /// <summary>
    /// 旋转体高手柄拖动：只改高度（圆柱 = 顶面中心 y、圆锥 = 顶点 y、圆台 = 上底中心 y），
    /// 底面半径 rx / 扁率 ry 与底边都不动。
    /// </summary>
    internal void FillRevolutionHeightHandlePoints(float pointerY, float minHeight, Span<Vector2> dst)
    {
        if (dst.Length < 2) return;
        var (x0, y0, x1, y1) = SolidRectLocal();
        float rx = MathF.Max(0.5f, (x1 - x0) * 0.5f);
        float ry = MathF.Max(0.5f, rx * SolidEllipseRatio);
        float cx = (x0 + x1) * 0.5f;
        float bottomCy = y1 - ry;
        float limit = bottomCy - MathF.Max(minHeight, 0.5f);
        float y0New;
        if (Kind == StrokeKind.Cone)
            y0New = MathF.Min(pointerY, limit);                 // 顶点 = 外接框 y0
        else if (Kind == StrokeKind.ConeFrustum)
            y0New = MathF.Min(pointerY, limit) - ry * SolidFrustumTopScale; // 上底中心 = y0 + ry*k
        else
            y0New = MathF.Min(pointerY, limit) - ry;            // 圆柱顶心 = y0 + ry
        dst[0] = new Vector2(cx - rx, y0New);
        dst[1] = new Vector2(cx + rx, y1);
    }

    /// <summary>圆台上底半径手柄拖动：由指针 x 反算 k = (x − cx) / rx，夹在 [0.18, 0.92]。</summary>
    internal float ConeFrustumTopScaleFromPointerX(float pointerX)
    {
        var (cx, _, _, rx, _) = SolidEllipsesLocal();
        return Math.Clamp((pointerX - cx) / MathF.Max(0.5f, rx),
            SolidFrustumMinTopScale, SolidFrustumMaxTopScale);
    }

    /// <summary>球截面高度手柄 = 截面圆右端点 O₁ + (r, 0)。</summary>
    public Vector2 SphereSectionHandleLocal()
    {
        var (_, o1, _, _, r) = SphereSectionLocal();
        return new Vector2(o1.X + r, o1.Y);
    }

    /// <summary>球截面高度手柄拖动：由指针 y 反算 d = O.y − pointerY → d/R，夹在 [-0.85, 0.85]。</summary>
    internal float SphereSectionRatioFromPointerY(float pointerY)
    {
        var (c, R) = SphereLocal();
        return Math.Clamp((c.Y - pointerY) / MathF.Max(0.5f, R),
            SolidSphereSectionMinRatio, SolidSphereSectionMaxRatio);
    }

    /// <summary>棱柱 / 棱锥 / 棱台：底面框角点手柄（0 = 左上角 minX/minY、1 = 右下角 maxX/maxY）。</summary>
    public Vector2 PrismBaseCornerLocal(int cornerIndex)
    {
        var (x0, y0, x1, y1) = PrismBaseBoxLocal();
        return cornerIndex <= 0 ? new Vector2(x0, y0) : new Vector2(x1, y1);
    }

    /// <summary>
    /// 棱柱一族底面框角点拖动：只挪当前角，另一边保持；夹住不让两角翻转。
    /// 顶面中心 / 顶点（Points[2]）原样保留。
    /// </summary>
    internal void FillPrismBaseCornerHandlePoints(int cornerIndex, Vector2 pointer, float minExtent,
                                                   Span<Vector2> dst)
    {
        if (dst.Length < 3) return;
        var (x0, y0, x1, y1) = PrismBaseBoxLocal();
        float minE = MathF.Max(minExtent, 0.5f);
        if (cornerIndex <= 0)
        {
            dst[0] = new Vector2(MathF.Min(pointer.X, x1 - minE), MathF.Min(pointer.Y, y1 - minE));
            dst[1] = new Vector2(x1, y1);
        }
        else
        {
            dst[0] = new Vector2(x0, y0);
            dst[1] = new Vector2(MathF.Max(pointer.X, x0 + minE), MathF.Max(pointer.Y, y0 + minE));
        }
        dst[2] = PrismApexLocal();
    }

    /// <summary>棱柱一族顶面中心 / 顶点拖动：底面框不动，只改 Points[2]（可斜可直）。</summary>
    internal void FillPrismApexHandlePoints(Vector2 pointer, Span<Vector2> dst)
    {
        if (dst.Length < 3) return;
        var (x0, y0, x1, y1) = PrismBaseBoxLocal();
        dst[0] = new Vector2(x0, y0);
        dst[1] = new Vector2(x1, y1);
        dst[2] = pointer;
    }

    // =====================================================================
    //  辅助几何局部外接（进脏区 / 擦除 / 导出范围，不进选中框）
    // =====================================================================

    public RectF Solid2AuxBoundsLocal()
    {
        if (Points.Count < 2) return RectF.Empty;
        var r = RectF.Empty;
        VertexLabels.AddLocalBounds(this, ref r);
        if (!Solid2Schema)
            return r.IsEmpty ? r : r.Inflate(14f);
        void AddCircle(Vector2 c, float rad)
        {
            r.Add(c.X - rad, c.Y - rad);
            r.Add(c.X + rad, c.Y + rad);
        }
        switch (Kind)
        {
            case StrokeKind.Prism:
            case StrokeKind.Pyramid:
            case StrokeKind.Frustum:
                if (SolidHeightOn)
                {
                    r.Add(PrismTopCenterLocal().X, PrismTopCenterLocal().Y);
                    r.Add(PrismHeightFootLocal().X, PrismHeightFootLocal().Y);
                }
                if (SolidBaseDiagOn)
                {
                    foreach (var v in PrismBaseLocal()) r.Add(v.X, v.Y);
                    var c0 = PrismBaseCenterLocal();
                    r.Add(c0.X, c0.Y);
                }
                if (SolidCircumsphereOn)
                {
                    var (cc, cr) = PrismCircumsphereLocal();
                    AddCircle(cc, cr);
                }
                break;

            case StrokeKind.Cuboid:
                if (SolidBodyDiagonalOn || SolidFaceDiagonalOn || SolidEdgeMidpointsOn)
                    foreach (var v in CuboidVerticesLocal()) r.Add(v.X, v.Y);
                if (SolidCircumsphereOn)
                {
                    var (cc, cr) = CuboidCircumsphereLocal();
                    AddCircle(cc, cr);
                }
                break;

            case StrokeKind.Cylinder:
            case StrokeKind.Cone:
            case StrokeKind.ConeFrustum:
                if (SolidHeightOn)
                {
                    var (top, bottom) = SolidHeightAxisLocal();
                    var (_, rim) = SolidBaseRadiusLocal();
                    r.Add(top.X, top.Y); r.Add(bottom.X, bottom.Y); r.Add(rim.X, rim.Y);
                }
                if (SolidAxialSectionOn)
                    foreach (var v in SolidAxialSectionPolygonLocal()) r.Add(v.X, v.Y);
                if (SolidCircumsphereOn)
                {
                    var (cc, cr) = RevolutionCircumsphereLocal();
                    AddCircle(cc, cr);
                }
                if (SolidLateralNetOn)
                {
                    var net = SolidLateralNetLocal();
                    if (net.Visible)
                    {
                        // 含教材标注外沿余量，避免重绘 / 紧框裁掉右侧展开图（圆柱贴右母线后同样适用）。
                        r.Add(net.Bounds.MinX - 12f, net.Bounds.MinY - 12f);
                        r.Add(net.Bounds.MaxX + 12f, net.Bounds.MaxY + 12f);
                    }
                }
                break;

            case StrokeKind.Sphere:
                if (SolidSectionCircleOn)
                {
                    var (o, o1, rad, d, sr) = SphereSectionLocal();
                    _ = d;
                    r.Add(o.X, o.Y);
                    r.Add(o1.X + sr, o1.Y);
                    float ery = sr * SolidEllipseRatio;
                    r.Add(o1.X - sr, o1.Y - ery);
                    r.Add(o1.X + sr, o1.Y + ery);
                    r.Add(o1.X, o1.Y - ery);
                    r.Add(o1.X, o1.Y + ery);
                }
                break;
        }
        return r.IsEmpty ? r : r.Inflate(14f);
    }
}

/// <summary>旋转体侧面展开图的纯解析几何（局部坐标；Visible = 该对象有展开图模型）。</summary>
internal struct SolidLateralNetLocal
{
    public StrokeKind Kind;
    /// <summary>圆柱展开矩形的准确范围（MinX/MaxY 与母线等高对齐）。</summary>
    public RectF Rect;
    /// <summary>展开图几何整体外接（不含标注外沿）。</summary>
    public RectF Bounds;
    /// <summary>圆锥 / 圆台展开扇形的圆心（还原圆锥顶点）。</summary>
    public Vector2 Apex;
    /// <summary>圆锥 = 母线 l；圆台 = 外扇半径 L₂（过长时已同比例缩放）。</summary>
    public float OuterRadius;
    /// <summary>圆锥 = 0；圆台 = 内扇半径 L₁（与 L₂ 同比例缩放）。</summary>
    public float InnerRadius;
    /// <summary>圆心角 / 张角（弧度，已 clamp 0.35 .. 2π−0.15）。</summary>
    public float Theta;
    /// <summary>起始 / 终止极角：关于 π/2（竖直向下）对称，开口朝下。</summary>
    public float StartAngle;
    public float EndAngle;
    public float Height;
    /// <summary>圆柱 / 圆锥 = 下底半径 r；圆台 = 下底半径 R。</summary>
    public float BaseRadius;
    /// <summary>圆台上底半径 r'（其余族无意义）。</summary>
    public float TopRadius;
    /// <summary>母线（圆柱 = 高 h；圆锥 / 圆台 = √(⋯)）。</summary>
    public float Slant;
    /// <summary>教材标注用长度：下弧 / 底边 2πr（圆台 2πR）与上弧 2πr'。</summary>
    public float BaseArcLength;
    public float TopArcLength;

    public bool Visible => Kind is StrokeKind.Cylinder or StrokeKind.Cone or StrokeKind.ConeFrustum;
}

/// <summary>立体辅助几何的纯解析小工具（最小外接圆 / 椭圆采样）；无分配池、全静态、AOT 安全。</summary>
internal static class Solid2Math
{
    /// <summary>
    /// 四个点的 2D 凸包与内部点判定（自由四顶点三棱锥消隐用）：
    /// 返回凸包顶点数（3 = 第 4 点落在三角形内/上，interior = 该点下标；4 = 四边形，interior = −1），
    /// <paramref name="hull"/> 按环序写入凸包下标。
    /// </summary>
    public static int Hull4(ReadOnlySpan<Vector2> v, Span<int> hull, out int interior)
    {
        interior = -1;
        if (v.Length < 4 || hull.Length < 4) return 0;
        for (int k = 0; k < 4; k++)
        {
            int a = -1, b = -1, c = -1;
            for (int i = 0; i < 4; i++)
            {
                if (i == k) continue;
                if (a < 0) a = i; else if (b < 0) b = i; else c = i;
            }
            if (PointInTriangleInclusive(v[k], v[a], v[b], v[c]))
            {
                interior = k;
                hull[0] = a; hull[1] = b; hull[2] = c;
                SortIndicesByAngle(hull[..3], v);
                return 3;
            }
        }
        for (int i = 0; i < 4; i++) hull[i] = i;
        SortIndicesByAngle(hull[..4], v);
        return 4;
    }

    private static bool PointInTriangleInclusive(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float area = Cross(a, b, c);
        if (MathF.Abs(area) < 1e-3f) return false;
        float d1 = Cross(a, b, p);
        float d2 = Cross(b, c, p);
        float d3 = Cross(c, a, p);
        bool hasNeg = d1 < -1e-4f || d2 < -1e-4f || d3 < -1e-4f;
        bool hasPos = d1 > 1e-4f || d2 > 1e-4f || d3 > 1e-4f;
        return !(hasNeg && hasPos);
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 c)
        => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static void SortIndicesByAngle(Span<int> idx, ReadOnlySpan<Vector2> v)
    {
        var c = Vector2.Zero;
        for (int i = 0; i < idx.Length; i++) c += v[idx[i]];
        c /= idx.Length;
        Span<float> keys = stackalloc float[4];
        for (int i = 0; i < idx.Length; i++)
            keys[i] = MathF.Atan2(v[idx[i]].Y - c.Y, v[idx[i]].X - c.X);
        for (int i = 1; i < idx.Length; i++)
        {
            int id = idx[i];
            float key = keys[i];
            int j = i - 1;
            while (j >= 0 && keys[j] > key)
            {
                idx[j + 1] = idx[j];
                keys[j + 1] = keys[j];
                j--;
            }
            idx[j + 1] = id;
            keys[j + 1] = key;
        }
    }

    /// <summary>椭圆（局部轴对齐）上的均匀采样点。</summary>
    public static List<Vector2> EllipsePoints(Vector2 center, float rx, float ry, int count = 32)
    {
        int n = Math.Max(8, count);
        var pts = new List<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            float a = i * MathF.Tau / n;
            pts.Add(new Vector2(center.X + rx * MathF.Cos(a), center.Y + ry * MathF.Sin(a)));
        }
        return pts;
    }

    /// <summary>
    /// 点集的最小外接圆（确定性暴力枚举，点集 ≤ 13，O(n⁴) 也只是一瞬）：
    /// 枚举两点直径圆与三点外接圆，取能包住全部点的最小者。
    /// </summary>
    public static (Vector2 Center, float Radius) MinEnclosingCircle(IReadOnlyList<Vector2> src)
    {
        if (src == null || src.Count == 0) return (default, 0f);
        var pts = new List<Vector2>(src.Count);
        for (int i = 0; i < src.Count; i++)
        {
            var v = src[i];
            bool dup = false;
            for (int k = 0; k < pts.Count; k++)
                if (Vector2.DistanceSquared(pts[k], v) < 1e-6f) { dup = true; break; }
            if (!dup) pts.Add(v);
        }
        int n = pts.Count;
        if (n == 1) return (pts[0], 0f);

        bool found = false;
        Vector2 bestC = default;
        float bestR = float.MaxValue;

        void Consider(Vector2 c, float rad)
        {
            if (rad >= bestR) return;
            float tol = 1e-4f * MathF.Max(1f, rad);
            for (int i = 0; i < n; i++)
                if (Vector2.Distance(pts[i], c) > rad + tol) return;
            bestR = rad; bestC = c; found = true;
        }

        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                var c = (pts[i] + pts[j]) * 0.5f;
                Consider(c, Vector2.Distance(pts[i], pts[j]) * 0.5f);
            }

        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                for (int k = j + 1; k < n; k++)
                    if (TryCircumcircle(pts[i], pts[j], pts[k], out var c, out float rad))
                        Consider(c, rad);

        if (found)
        {
            // 用"到全部点的最大距离"作为最终半径：候选圆允许 1e-4 容差，这里补成严格包住。
            float cover = 0f;
            for (int i = 0; i < n; i++) cover = MathF.Max(cover, Vector2.Distance(pts[i], bestC));
            return (bestC, MathF.Max(bestR, cover));
        }

        var bb = RectF.Empty;
        for (int i = 0; i < n; i++) bb.Add(pts[i].X, pts[i].Y);
        var fb = new Vector2((bb.MinX + bb.MaxX) * 0.5f, (bb.MinY + bb.MaxY) * 0.5f);
        float fr = 0f;
        for (int i = 0; i < n; i++) fr = MathF.Max(fr, Vector2.Distance(fb, pts[i]));
        return (fb, fr);
    }

    /// <summary>
    /// 关于竖直中轴左右对称的立体（旋转体）在球心纵坐标 <paramref name="cy"/> 时，
    /// 到全部组成元素（顶点 + 椭圆）的最大距离平方。
    /// </summary>
    public static double AxisSymmetricMaxDistSq(double cy, bool hasApex, double apexY,
        bool has1, double e1y, double e1rx, double e1ry,
        bool has2, double e2y, double e2rx, double e2ry)
    {
        double m = 0.0;
        if (hasApex)
        {
            double dy = apexY - cy;
            m = Math.Max(m, dy * dy);
        }
        if (has1) m = Math.Max(m, MaxEllipseDistSq(e1rx, e1ry, e1y - cy));
        if (has2) m = Math.Max(m, MaxEllipseDistSq(e2rx, e2ry, e2y - cy));
        return m;
    }

    /// <summary>轴对齐椭圆上点到轴上一点 (0, cy) 的最大距离平方（解析极值，s = sinθ）。</summary>
    private static double MaxEllipseDistSq(double rx, double ry, double dy)
    {
        if (!(rx > 0.0) || !(ry > 0.0)) return dy * dy;
        double denom = rx * rx - ry * ry;
        double s;
        if (denom > 1e-12)
        {
            // f(s) = rx²(1−s²) + (dy + ry·s)² 为开口向下的二次式，顶点 s* = dy·ry/(rx²−ry²)。
            s = Math.Clamp(dy * ry / denom, -1.0, 1.0);
        }
        else
        {
            s = dy >= 0.0 ? 1.0 : -1.0;
        }
        double x = rx * Math.Sqrt(Math.Max(0.0, 1.0 - s * s));
        double yv = dy + ry * s;
        return x * x + yv * yv;
    }

    /// <summary>
    /// 椭圆上离轴上一点 (cx, cyAxis) 最远的点（可取可见 s = sinθ 区间，例如下半圈 [0,1]）。
    /// 与 <see cref="MaxEllipseDistSq"/> 同一解析极值，用于外接球半径示意终点。
    /// </summary>
    public static Vector2 FarthestOnEllipse(float cx, float cyAxis, float ey, float rx, float ry,
                                            double sMin, double sMax)
    {
        double dy = ey - cyAxis;
        double denom = (double)rx * rx - (double)ry * ry;
        double s;
        if (denom > 1e-9)
            s = dy * ry / denom;
        else
            s = dy >= 0.0 ? sMax : sMin;
        s = Math.Clamp(s, sMin, sMax);
        double x = rx * Math.Sqrt(Math.Max(0.0, 1.0 - s * s));
        return new Vector2(cx + (float)x, ey + (float)(ry * s));
    }

    private static bool TryCircumcircle(Vector2 a, Vector2 b, Vector2 c, out Vector2 center, out float radius)
    {
        center = default; radius = 0f;
        double ax = a.X, ay = a.Y, bx = b.X, by = b.Y, cx = c.X, cy = c.Y;
        double d = 2.0 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by));
        if (Math.Abs(d) < 1e-7) return false;
        double aa = ax * ax + ay * ay, bb = bx * bx + by * by, cc = cx * cx + cy * cy;
        double ux = (aa * (by - cy) + bb * (cy - ay) + cc * (ay - by)) / d;
        double uy = (aa * (cx - bx) + bb * (ax - cx) + cc * (bx - ax)) / d;
        var ctr = new Vector2((float)ux, (float)uy);
        center = ctr;
        radius = Vector2.Distance(ctr, a);
        return float.IsFinite(radius);
    }
}
