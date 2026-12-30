// [职责] 统一上下文面板的初等函数扩展（条目目录、溢出项、下拉档位与最近档位索引），与主文件同属 UnifiedShapePanel。
// [测试] --unittest ElemFunc / --conicpaneltest

using System;

namespace InkEngine;

internal static partial class UnifiedShapePanel
{
    private static readonly ContextItem FuncBasePresetItem =
        new(ContextItemId.FuncBasePreset, ContextItemKind.Dropdown, "底数", DropdownWidthLogical);
    private static readonly ContextItem FuncPowerPresetItem =
        new(ContextItemId.FuncPowerPreset, ContextItemKind.Dropdown, "幂指数", DropdownWidthLogical);

    private static readonly ContextItem[] ReciprocalMath =
    {
        AxesItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] ExponentialMath =
    {
        AxesItem,
        FuncBasePresetItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] PowerFuncMath =
    {
        AxesItem,
        FuncPowerPresetItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] LinearMath =
    {
        AxesItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] QuadraticMath =
    {
        AxesItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] CubicMath =
    {
        AxesItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] CheckFuncMath =
    {
        AxesItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    // 正弦型 y = A sin(ωx + φ) + B（StrokeKind.Wave）：数学区单行 [✕] [坐标系] [▶演示] [图像变换] [⌄更多]。
    private static readonly ContextItem[] SineWaveMath =
    {
        AxesItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    // 三角函数（正弦 / 余弦 / 正切）：与正弦型 / 7 类初等函数统一数学区 [✕][坐标系][▶演示][图像变换][⌄更多]，
    // 取消 [T ▾] 周期数下拉；更多溢出 4 行（五点标注/解析式/网格/区间最值 或 渐近线/解析式/网格/区间最值）。
    private static readonly ContextItem[] TrigWaveMath =
    {
        AxesItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] TrigTangentMath =
    {
        AxesItem,
        DemoItem,
        FuncTransformItem,
        MoreMathItem,
    };

    private static readonly ContextItemId[] ReciprocalOverflow =
    {
        ContextItemId.FuncAreaRect, ContextItemId.Asymptote, ContextItemId.FuncFormula, ContextItemId.AxesGrid,
        ContextItemId.FuncInterval, ContextItemId.FuncTangent,
    };

    private static readonly ContextItemId[] ExpLogOverflow =
    {
        ContextItemId.FuncInverse, ContextItemId.FuncFourCompare, ContextItemId.Asymptote,
        ContextItemId.FuncFormula, ContextItemId.AxesGrid, ContextItemId.FuncInterval,
        ContextItemId.FuncTangent,
    };

    private static readonly ContextItemId[] PowerFuncOverflow =
    {
        ContextItemId.FuncFourCompare, ContextItemId.Asymptote, ContextItemId.FuncFormula,
        ContextItemId.AxesGrid, ContextItemId.FuncInterval, ContextItemId.FuncTangent,
    };

    private static readonly ContextItemId[] LinearOverflow =
    {
        ContextItemId.FuncFormula, ContextItemId.AxesGrid,
        ContextItemId.FuncInterval, ContextItemId.FuncTangent,
    };

    private static readonly ContextItemId[] CurveAxisOverflow =
    {
        ContextItemId.Asymptote, ContextItemId.FuncFormula, ContextItemId.AxesGrid,
        ContextItemId.FuncInterval, ContextItemId.FuncTangent,
    };

    private static readonly ContextItemId[] TrigWaveOverflow =
    {
        ContextItemId.TrigKeyPoints, ContextItemId.FuncFormula,
        ContextItemId.AxesGrid, ContextItemId.FuncInterval, ContextItemId.FuncTangent,
    };

    // 正弦型：原图 sin x（复用 FuncInverse）/ 五点标注（复用 TrigKeyPoints）/ 解析式 / 网格 / 区间最值 / 切线。
    private static readonly ContextItemId[] SineWaveOverflow =
    {
        ContextItemId.FuncInverse, ContextItemId.TrigKeyPoints, ContextItemId.FuncFormula,
        ContextItemId.AxesGrid, ContextItemId.FuncInterval, ContextItemId.FuncTangent,
    };

    private static readonly ContextItemId[] TrigTangentOverflow =
    {
        ContextItemId.Asymptote, ContextItemId.FuncFormula,
        ContextItemId.AxesGrid, ContextItemId.FuncInterval, ContextItemId.FuncTangent,
    };

    // 三次函数：极值/拐点（复用 TrigKeyPoints / FocusTriangle）、切线、解析式、网格、区间最值。
    private static readonly ContextItemId[] CubicOverflow =
    {
        ContextItemId.TrigKeyPoints, ContextItemId.FuncTangent, ContextItemId.FuncFormula,
        ContextItemId.AxesGrid, ContextItemId.FuncInterval,
    };

    /// <summary>指数 / 对数常用底数档位（面板顺序）。</summary>
    public static readonly float[] FuncBasePresetValues =
        { 2f, 3f, MathF.E, 0.5f, 1f / 3f };

    /// <summary>幂函数经典 8 档（面板顺序：3, 2, 1, 1/2, 1/3, -1/2, -1, -2）。</summary>
    public static readonly float[] FuncPowerPresetValues =
        { 3f, 2f, 1f, 0.5f, 1f / 3f, -0.5f, -1f, -2f };

    private static readonly string[] FuncBasePresetLabels =
        { "a = 2", "a = 3", "a = e", "a = 1/2", "a = 1/3" };

    private static readonly string[] FuncPowerPresetLabels =
        { "α = 3", "α = 2", "α = 1", "α = 1/2", "α = 1/3", "α = -1/2", "α = -1", "α = -2" };

    public static bool IsElemFuncPilot(PilotKind kind)
        => kind is PilotKind.Reciprocal or PilotKind.Exponential
                or PilotKind.Logarithmic or PilotKind.PowerFunc
                or PilotKind.Linear or PilotKind.Quadratic or PilotKind.CubicFunc
                or PilotKind.CheckFunc
                or PilotKind.SineWave;

    private static string FuncToggleLabel(ContextItemId id) => id switch
    {
        ContextItemId.FuncAreaRect => "面积矩形",
        ContextItemId.FuncInverse => "反函数镜像",
        ContextItemId.FuncFourCompare => "四线对比",
        ContextItemId.FuncFormula => "解析式",
        ContextItemId.FuncInterval => "区间最值",
        ContextItemId.FuncTangent => "切线",
        ContextItemId.FuncDerivative => "导函数 f'(x)",
        ContextItemId.FuncCriticalPoints => "零点与极值",
        ContextItemId.FuncScanLine => "水平穿线 y=m",
        _ => "",
    };

    private static string FuncToggleLabel(Stroke s, ContextItemId id)
    {
        if (id == ContextItemId.FuncFourCompare && s != null && s.Kind == StrokeKind.PowerFunc)
            return "五线对比";
        if (id == ContextItemId.FuncInverse && s != null && s.Kind == StrokeKind.Wave)
            return "原图 sin x";
        return FuncToggleLabel(id);
    }

    private static string FuncDropdownText(Stroke s, ContextItemId id)
    {
        if (id == ContextItemId.FuncBasePreset)
            return "底数 " + ElemFuncHandles.FormatBaseShort(ElemFuncGeometry.EffectiveParam(s));
        if (id == ContextItemId.FuncPowerPreset)
        {
            float alpha = ElemFuncGeometry.EffectiveParam(s);
            if (ElemFuncHandles.TryPowerClassicLabel(alpha, out string label)) return "α = " + label;
            return "α = " + alpha.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        }
        return "";
    }

    private static int FuncDropdownOpenIndex(Stroke s, ContextItemId id)
    {
        if (s == null) return -1;
        float current = ElemFuncGeometry.EffectiveParam(s);
        if (id == ContextItemId.FuncBasePreset)
        {
            int best = -1;
            float bestD = 0.12f;
            for (int i = 0; i < FuncBasePresetValues.Length; i++)
            {
                float d = MathF.Abs(current - FuncBasePresetValues[i]);
                if (d > bestD) continue;
                bestD = d;
                best = i;
            }
            return best;
        }
        if (id == ContextItemId.FuncPowerPreset)
        {
            int best = -1;
            float bestD = 0.12f;
            for (int i = 0; i < FuncPowerPresetValues.Length; i++)
            {
                float d = MathF.Abs(current - FuncPowerPresetValues[i]);
                if (d > bestD) continue;
                bestD = d;
                best = i;
            }
            return best;
        }
        return -1;
    }

    private static string FuncDropdownOptionLabel(PilotKind kind, int i)
    {
        if (kind is PilotKind.Exponential or PilotKind.Logarithmic)
            return i >= 0 && i < FuncBasePresetLabels.Length ? FuncBasePresetLabels[i] : "";
        if (kind == PilotKind.PowerFunc)
            return i >= 0 && i < FuncPowerPresetLabels.Length ? FuncPowerPresetLabels[i] : "";
        return "";
    }

    private static float FuncDropdownOptionValue(PilotKind kind, int i)
    {
        if (kind is PilotKind.Exponential or PilotKind.Logarithmic)
            return i >= 0 && i < FuncBasePresetValues.Length ? FuncBasePresetValues[i] : float.NaN;
        if (kind == PilotKind.PowerFunc)
            return i >= 0 && i < FuncPowerPresetValues.Length ? FuncPowerPresetValues[i] : float.NaN;
        return float.NaN;
    }

    public static ContextItemKind KindOf(ContextItemId id) => id switch
    {
        ContextItemId.Collapse => ContextItemKind.Collapse,
        ContextItemId.Asymptote or ContextItemId.FocusTriangle or ContextItemId.Axes
            or ContextItemId.AxesGrid or ContextItemId.Focus or ContextItemId.Directrix
            or ContextItemId.Definition or ContextItemId.FuncAreaRect
            or ContextItemId.FuncInverse or ContextItemId.FuncFourCompare or ContextItemId.FuncFormula
            or ContextItemId.FuncInterval or ContextItemId.FuncTangent or ContextItemId.TrigKeyPoints
            or ContextItemId.FuncDerivative or ContextItemId.FuncCriticalPoints
            or ContextItemId.FuncScanLine
            or ContextItemId.CoordGrid or ContextItemId.CoordTicks or ContextItemId.CoordTickLabels
            or ContextItemId.CoordRefYX or ContextItemId.CoordQuadrants or ContextItemId.CoordComplex
            or ContextItemId.SpaceLabels or ContextItemId.SpaceXoyPlane
            or ContextItemId.SpaceNegAxes or ContextItemId.SpaceUnitTicks
            or ContextItemId.NumberTicks or ContextItemId.NumberInterval
            or ContextItemId.NumberLeftClosed or ContextItemId.NumberRightClosed
            or ContextItemId.NumberModeBounded or ContextItemId.NumberModeLeftRay
            or ContextItemId.NumberModeRightRay or ContextItemId.NumberTickLabels
            or ContextItemId.SolidHeight or ContextItemId.SolidBaseDiag or ContextItemId.SolidCircumsphere
            or ContextItemId.SolidBodyDiagonal or ContextItemId.SolidFaceDiagonal
            or ContextItemId.SolidEdgeMidpoints or ContextItemId.SolidAxialSection
            or ContextItemId.SolidSectionCircle or ContextItemId.SolidViewStandard
            or ContextItemId.SolidViewLeft or ContextItemId.SolidViewRight
            or ContextItemId.SolidLateralNet
            or ContextItemId.TriangleAltitude or ContextItemId.TriangleCircumcircle
            or ContextItemId.TriangleMedian or ContextItemId.TriangleBisector
            or ContextItemId.TriangleIncircle or ContextItemId.TriangleAnnotate
            or ContextItemId.CircleCenterDiameter or ContextItemId.CircleTangent
            or ContextItemId.CircleChord or ContextItemId.CircleInscribedAngle
            or ContextItemId.UnitTrigLines or ContextItemId.UnitUseRadian
            or ContextItemId.UnitSpecialAngles or ContextItemId.UnitQuadrantSigns
            or ContextItemId.UnitCoordLabel
            or ContextItemId.NormalSigma3 or ContextItemId.NormalAxis or ContextItemId.NormalInterval
            or ContextItemId.ConicFocalChord or ContextItemId.VertexLabels
            => ContextItemKind.Toggle,
        ContextItemId.TransverseAxis or ContextItemId.OpenDirection
            or ContextItemId.FuncBasePreset or ContextItemId.FuncPowerPreset
            or ContextItemId.SolidPrismSides => ContextItemKind.Dropdown,
        ContextItemId.Demo => ContextItemKind.Demo,
        ContextItemId.SolidCuboidRegularize or ContextItemId.SpaceStandard135
            or ContextItemId.SolidTriPresetRegular or ContextItemId.SolidTriPresetLateralPerp
            or ContextItemId.SolidTriPresetWallCorner or ContextItemId.SolidTriPresetSidePerp
            or ContextItemId.TriangleRegRight or ContextItemId.TriangleRegIsosceles
            or ContextItemId.TriangleRegEquilateral
            or ContextItemId.SaveAsDefault
            or ContextItemId.FuncEditExpr
            or ContextItemId.FuncTransform
            => ContextItemKind.Action,
        ContextItemId.MoreMath => ContextItemKind.More,
        ContextItemId.Separator => ContextItemKind.Separator,
        _ => ContextItemKind.Generic,
    };

    public static SelBarButton GenericButtonOf(ContextItemId id) => id switch
    {
        ContextItemId.GenericColor => SelBarButton.Color,
        ContextItemId.GenericCopy => SelBarButton.Copy,
        ContextItemId.GenericDelete => SelBarButton.Delete,
        ContextItemId.GenericMore => SelBarButton.More,
        _ => SelBarButton.Collapse,
    };

    /// <summary>是否属于通用操作区（命中不串格用）。</summary>
    public static bool IsGenericItem(ContextItemId id)
        => id is ContextItemId.GenericColor or ContextItemId.GenericCopy
             or ContextItemId.GenericDelete or ContextItemId.GenericMore;
    /// <summary>卡片摆放结果（左上角 + 是否按"下方"语义排主行 / 读数行）。</summary>
    private readonly struct CardSpot
    {
        public readonly float X, Y;
        public readonly bool Below;
        public CardSpot(float x, float y, bool below) { X = x; Y = y; Below = below; }
    }

    /// <summary>
    /// 在"不压住选区 / 图形"的前提下给卡片挑位置（2026-12-23 实机：演示态拖 P 时悬浮条压住图形）。
    ///
    /// 以前"低位可达优先"的吸带把上方候选无条件往下拉到 58% 线，拉下来就盖在图形上——
    /// 现在**拉进触达带的前提是拉完仍不碰让位框**（上方候选：整张卡底 ≤ 让位框上沿与旋转柄；
    /// 下方候选：整张卡顶 ≥ 让位框下沿）。上下都不行就改左右侧放；再不行才挑重叠少的一侧。
    /// </summary>
    private static CardSpot PlaceCard(in RectF avoid, in RectF viewport, float cardW, float totalH,
                                      float gap, float margin, float gripTop, float centeredX)
    {
        float vpMinY = viewport.IsEmpty ? float.MinValue : viewport.MinY + margin;
        float vpMaxY = viewport.IsEmpty ? float.MaxValue : viewport.MaxY - margin;
        bool frameLow = !viewport.IsEmpty
            && (avoid.MinY + avoid.MaxY) * 0.5f >= (viewport.MinY + viewport.MaxY) * 0.5f;
        float belowY = avoid.MaxY + gap;
        float aboveBottom = MathF.Min(avoid.MinY - gap, gripTop);
        float aboveY = aboveBottom - totalH;
        float reachTop = viewport.IsEmpty ? float.MinValue
            : viewport.MinY + (viewport.MaxY - viewport.MinY) * (1f - ReachBandRatio);
        float maxCardY = viewport.IsEmpty ? float.MaxValue : MathF.Max(vpMinY, vpMaxY - totalH);
        float minX = viewport.IsEmpty ? float.MinValue : viewport.MinX + margin;
        float maxX = viewport.IsEmpty ? float.MaxValue : viewport.MaxX - margin;

        bool noVp = viewport.IsEmpty;
        // 上方候选：拉进触达带的前提是拉完仍在让位框 + 旋转柄之上（不压图形）。
        float aboveFinal = aboveY < reachTop && reachTop + totalH <= aboveBottom + 0.01f ? reachTop : aboveY;
        // 下方候选：拉进触达带时仍须整张落在让位框下方。
        float belowFinal = belowY < reachTop && reachTop >= avoid.MaxY + gap - 0.01f ? reachTop : belowY;
        bool aboveOk = noVp || (aboveFinal >= vpMinY - 0.01f && aboveFinal + totalH <= vpMaxY + 0.01f);
        bool belowOk = noVp || (belowFinal >= vpMinY - 0.01f && belowFinal + totalH <= vpMaxY + 0.01f);
        if (aboveOk && (frameLow || !belowOk)) return new CardSpot(centeredX, aboveFinal, below: false);
        if (belowOk) return new CardSpot(centeredX, belowFinal, below: true);
        if (aboveOk) return new CardSpot(centeredX, aboveFinal, below: false);

        // 上下都放不下：改左右侧放（不与选区相交），优先空间更大的一侧。
        float leftX = avoid.MinX - gap - cardW, rightX = avoid.MaxX + gap;
        bool rightOk = rightX + cardW <= maxX + 0.01f, leftOk = leftX >= minX - 0.01f;
        if (rightOk || leftOk)
        {
            bool right = rightOk && (!leftOk || maxX - rightX >= leftX - minX);
            float sx = right ? MathF.Min(rightX, MathF.Max(minX, maxX - cardW)) : MathF.Max(leftX, minX);
            float sy = Math.Clamp((avoid.MinY + avoid.MaxY) * 0.5f - totalH * 0.5f, vpMinY, maxCardY);
            return new CardSpot(sx, sy, below: true);
        }
        // 实在放不下（对象比视口还大）：上下各夹进视口，取与让位框纵向重叠更少的那一侧。
        float cyA = Math.Clamp(aboveFinal, vpMinY, maxCardY);
        float cyB = Math.Clamp(belowFinal, vpMinY, maxCardY);
        return OverlapHeight(cyA, totalH, avoid) <= OverlapHeight(cyB, totalH, avoid)
            ? new CardSpot(centeredX, cyA, below: false)
            : new CardSpot(centeredX, cyB, below: true);
    }

    private static float OverlapHeight(float y, float h, in RectF r)
        => MathF.Max(0f, MathF.Min(y + h, r.MaxY) - MathF.Max(y, r.MinY));

    /// <summary>浮层定位：默认在锚点下方；下方放不下优先翻到上方，仍不行再夹进可见区（下拉 / 溢出弹层同一套）。</summary>
    private static void PlaceFloatingPopup(in RectF viewport, float margin, float gap, float w, float h,
                                           in RectF anchor, ref float x, ref float y)
    {
        if (viewport.IsEmpty) return;
        float minX = viewport.MinX + margin;
        x = Math.Clamp(x, minX, MathF.Max(minX, viewport.MaxX - margin - w));
        float yTop = viewport.MinY + margin;
        float yBot = viewport.MaxY - margin;
        if (y + h > yBot)
        {
            float dropAboveY = anchor.MinY - gap - h;
            if (dropAboveY >= yTop) y = dropAboveY;
            else y = MathF.Max(yTop, yBot - h);
        }
        y = Math.Clamp(y, yTop, MathF.Max(yTop, yBot - h));
    }

}
