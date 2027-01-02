using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>
/// 图形卡上的**真实墨迹小样**：用画布同一套 <see cref="Stroke"/> 几何造一条预览对象，
/// 再由 <see cref="Overlay"/> 用 <see cref="Overlay.DrawStroke"/> 的正式渲染路径画出来。
///
/// 为什么不再手绘图标：手绘只能近似；真实小样自带虚线、渐近线、焦点三角、3~6 边棱柱，
/// 和老师画到画布上的东西是同一条几何。预览对象在 100×100 的局部坐标里造一次，
/// 绘制时用矩阵缩到卡片，**线宽不跟着缩**（和画布上的图形同一条规则）。
/// </summary>
internal static class ShapePreview
{
    /// <summary>预览局部坐标的边长；卡片的图标区域按这个比例缩放。</summary>
    public const float Size = 100f;

    public static Stroke Create(ShapePreset p)
    {
        var s = new Stroke
        {
            // 折线不是"图形种类"：它画出来是精确折线笔迹（Freehand + ExactPolyline）。
            Tool = p.Tool == Tool.Polyline ? Tool.Pen : p.Tool,
            Kind = p.Tool == Tool.Polyline ? StrokeKind.Freehand : InkEngine.KindOfShapeTool(p.Tool),
            Color = new Color4(0f, 0f, 0f, 1f),
            Width = 2.4f,
            Dash = p.Tool == Tool.Line ? (StrokeDash)p.Variant : StrokeDash.Solid,
            Grid = p.Tool == Tool.Coordinate && p.Variant == 0,
            CurveAxis = p.Tool == Tool.Hyperbola ? CurveAxis.TransverseX : CurveAxis.OpenUp,
            PrismSides = p.Tool is Tool.Prism or Tool.Pyramid or Tool.Frustum
                ? p.Variant : Stroke.DefaultPrismSides,
            FocusTriangle = false,
            ShowAsymptotes = p.Tool is Tool.Hyperbola or Tool.Tangent,
            ExactPolyline = p.Tool == Tool.Polyline,
        };
        s.PreviewSmooth = p.Tool != Tool.Polyline;
        // 7 类初等函数 + 正弦 / 余弦 / 正切小样：淡十字轴标出象限与截距关系
        //（Overlay 对 PreviewNoAux 小样只画极轻轴）；正切小样保留两条竖直虚线渐近线。
        bool trigPreview = p.Tool is Tool.Sine or Tool.Cosine or Tool.Tangent;
        bool elemFuncPreview = (p.Tool is Tool.Reciprocal or Tool.Exponential or Tool.Logarithmic
            or Tool.PowerFunc or Tool.Linear or Tool.Quadratic or Tool.CubicFunc
            or Tool.CheckFunc or Tool.Wave or Tool.NormalDist or Tool.CustomFunc)
            || trigPreview;
        s.ShowAxes = elemFuncPreview;
        if (elemFuncPreview) s.PreviewArrowHeadLen = 6f;
        // 2026-12-23：三件圆锥曲线卡片只留「曲线本体 + 焦点小点」；焦点三角形 / 渐近线 / 准线 /
        // 定义线段 / P 点全部不进小样，图标才干净（焦点小点在 Overlay 里统一画成 1.3px 实心点）。
        s.PreviewFocusDots = p.Tool is Tool.ConicEllipse or Tool.Hyperbola or Tool.Parabola;
        // 2026-12-25：坐标系卡片只画极简十字带箭头轴（不画刻度 / x y O 轴标）；
        // 数轴卡片只画水平带右箭头直线 + 3 根轻巧短刻度（不标数字）——
        // 两者都由 Overlay 的 PreviewNoAux 小样分支接管，不套用正式画布上的辅助刻度 / 标签。
        s.PreviewNoAux = p.Tool is Tool.Hyperbola or Tool.Parabola
            or Tool.Coordinate or Tool.NumberLine or Tool.SpaceCoordinate
            or Tool.Reciprocal or Tool.Exponential or Tool.Logarithmic or Tool.PowerFunc
            or Tool.Linear or Tool.Quadratic or Tool.CubicFunc or Tool.CheckFunc or Tool.Wave
            or Tool.Sine or Tool.Cosine
            or Tool.UnitCircle or Tool.NormalDist or Tool.CustomFunc;

        const float pad = 12f;
        const float lo = pad, hi = Size - pad, mid = Size * 0.5f;
        switch (p.Tool)
        {
            case Tool.Line:
            case Tool.Arrow:
                s.AddPoint(lo, hi, 1f, 0);
                s.SetEnd(hi, lo);
                break;
            case Tool.Rectangle:
                s.AddPoint(lo, lo, 1f, 0);
                s.SetEnd(hi, hi);
                break;
            case Tool.Ellipse:
                s.AddPoint(mid, mid, 1f, 0);
                s.SetEnd(hi, mid + 22f);
                break;
            case Tool.ConicEllipse:
                s.AddPoint(mid, mid, 1f, 0);
                s.SetEnd(hi, mid + 22f);
                // 焦点三角形的顶点放在椭圆正上方：两条边对称地落在卡片里，
                // 不会被卡片边缘裁成一条斜线。
                s.SetConicEllipsePointAngle(-MathF.PI * 0.5f);
                break;
            case Tool.Circle:
                s.AddPoint(mid, mid, 1f, 0);
                s.SetEnd(hi, mid);
                break;
            case Tool.UnitCircle:
                // 极简小样：主几何 = 十字轴 + 正圆 + 第一象限 45° 终边小射线（不画文字 / 三角函数线）。
                s.AddPoint(mid, mid, 1f, 0);
                s.SetEnd(hi, mid);
                break;
            case Tool.NormalDist:
                // 饱满钟形小样：x ±2.27 格、视觉 y ∈ [-0.2, 1.47] 格，N(0,1) 峰值 ≈ 1.2 视觉格（无文字无阴影）。
                s.AddPoint(mid, mid, 1f, 0);
                s.SetEnd(mid + 34f, mid - 22f);
                s.SetFuncUnitLocal(15f);
                s.SetFuncNegHalf(34f, 3f);
                s.InvalidateMetrics();
                break;
            case Tool.CustomFunc:
                // 极简小样：淡十字轴 + 经典 y = x·eˣ 轮廓（x ±3.5 格，y 上 4 格 / 下 0.95 格），无文字无定点。
                s.AddPoint(40f, 70f, 1f, 0);
                s.SetEnd(84f, 20f);
                s.SetFuncUnitLocal(44f / ElemFuncCustom.DefaultHalfXUnits);
                s.SetFuncNegHalf(44f, 12f);
                s.InvalidateMetrics();
                break;
            case Tool.Triangle:
            case Tool.Parallelogram:
                s.AddPoint(lo, lo, 1f, 0);
                s.SetShapeBox(lo, lo, hi, hi);
                break;
            case Tool.Star:
                s.AddPoint(mid, mid, 1f, 0);
                s.SetStarFromCenter(mid, mid, hi, mid);
                break;
            case Tool.Trapezoid:
                s.AddPoint(lo, lo, 1f, 0);
                s.SetTrapezoidBox(lo, lo, hi, hi);
                break;
            case Tool.Sector:
                s.AddPoint(mid, mid, 1f, 0);
                s.SetSectorFromCenter(mid, mid, hi, mid, 90f);
                break;
            case Tool.RegularPentagon:
            case Tool.RegularHexagon:
            case Tool.RegularOctagon:
                s.AddPoint(mid, mid, 1f, 0);
                s.SetRegularPolygonFromCenter(mid, mid, hi, mid);
                break;
            case Tool.Polyline:
                s.SetPoints(new[]
                {
                    new Vector2(lo, hi), new Vector2(34f, 36f),
                    new Vector2(58f, 70f), new Vector2(hi, 30f),
                });
                break;
            case Tool.Coordinate:
                s.AddPoint(mid, mid, 1f, 0);
                // 原点就是卡片中心，四条轴臂等长；不这么写会偏到右下角。
                s.SetAxisBox(mid, mid, hi, lo);
                // 小样里的箭头不能按画布线宽 5 倍算：卡片缩到 44px 后会变成大三角。
                s.PreviewArrowHeadLen = 8.5f;
                break;
            case Tool.NumberLine:
                s.AddPoint(lo, mid, 1f, 0);
                s.SetAxisBox(lo, mid, hi, mid);
                s.PreviewArrowHeadLen = 8.5f;   // 卡片小样：水平线 + 右箭头 + 3 根极简短刻度
                break;
            case Tool.Parabola:
                // 合并成一张卡后，卡样固定开口向上；实际画的时候方向跟拖动主方向走。
                s.AddPoint(mid, hi, 1f, 0);
                s.SetParabolaVertex(mid, hi);
                s.SetParabolaThroughPoint(hi, lo);
                break;
            case Tool.Reciprocal:
            case Tool.Exponential:
            case Tool.Logarithmic:
            case Tool.PowerFunc:
            case Tool.Linear:
            case Tool.Quadratic:
            case Tool.CubicFunc:
            case Tool.CheckFunc:
                // 初等函数小样：按下点 = 局部原点（卡片中心），外角点定默认视野 ±3.5 格。
                s.AddPoint(mid, mid, 1f, 0);
                s.SetEnd(mid + 36f, mid + 36f);
                // 幂函数小样改用经典 y = x³（过原点 S 形），与二次函数 / 抛物线的 U 形区分开；
                // 画到画布上新建时仍保持默认 α=2 不变（仅卡片小样改这一份预览对象）。
                if (p.Tool == Tool.PowerFunc) s.SetFuncParam(3f);
                break;
            case Tool.Hyperbola:
                s.AddPoint(mid, mid, 1f, 0);
                s.SetHyperbolaFromAsymptote(mid, mid, hi, lo, 2f);
                // 经过点要**离开横轴**，否则 a = 到中心的距离、t = 0，两支会缩成两个小竖点。
                // 取靠近渐近线的点，让两支真正伸到卡片上下边，而不是中间两段小括号。
                s.SetHyperbolaThroughPoint(80f, 22f);
                s.PreviewAuxWidthScale = 0.5f;
                s.PreviewAuxAlpha = 0.75f;
                s.PreviewAsymptoteScale = 0.8f;
                break;
            case Tool.Sine:
            case Tool.Cosine:
            {
                // 一个清晰完整周期 [0, 2π]：原点在左，振幅 1（unit 按精确 2π 的右侧窗口换算）；
                // 左边界 0 干净起笔，坐标轴左侧由 AxesExtentLocal 补小出头。
                s.AddPoint(14f, mid, 1f, 0);
                s.SetEnd(90f, mid - 26f);
                s.SetFuncUnitLocal(76f / ElemFuncTrig.SineCosRightMaxU);
                s.SetFuncNegHalf(0f, float.NaN);
                s.InvalidateMetrics();
                break;
            }
            case Tool.Wave:
            {
                // 正弦型小样：同样收敛到 [0, 2π] 一个完整周期窗口，ω = 2 展示两个清晰波峰波谷。
                s.AddPoint(14f, mid, 1f, 0);
                s.SetEnd(90f, mid - 26f);
                s.SetFuncUnitLocal(76f / ElemFuncTrig.SineCosRightMaxU);
                s.SetFuncNegHalf(0f, float.NaN);
                s.SetFuncParam(1f);
                s.SetFuncParamB(2f);
                s.SetFuncParamC(0f);
                s.SetFuncParamD(0f);
                s.InvalidateMetrics();
                break;
            }
            case Tool.Tangent:
            {
                // 正切小样：中心对称窗口 [-0.55π, 0.55π]，完整主支 + 左右两条竖直虚线渐近线（x=±π/2）。
                s.AddPoint(mid, mid, 1f, 0);
                s.SetEnd(mid + 34f, mid - 34f);
                s.SetFuncUnitLocal(34f / ElemFuncTrig.TangentHalfMaxU);
                s.SetFuncNegHalf(34f, 34f);
                s.ShowAsymptotes = true;
                s.InvalidateMetrics();
                break;
            }
            case Tool.SpaceCoordinate:
                s.AddPoint(16f, 86f, 1f, 0);
                s.SetSpaceAxisBox(16f, 86f, 86f, 16f);
                s.PreviewArrowHeadLen = 8.5f;
                s.PreviewNoAux = true;      // 44×44 小图标只留干净三轴，不画轴标/刻度/面
                break;
            case Tool.Cuboid:
                // 标准斜二测长方体小样：宽=高=48、深度=0.35×48=16.8（干净课本比例、无任何辅助）。
                s.AddPoint(24f, 30f, 1f, 0);
                s.SetCuboidFront(24f, 30f, 72f, 78f);
                s.SetCuboidDepth(72f, 13.2f);
                break;
            case Tool.Cylinder:
            case Tool.Cone:
            case Tool.ConeFrustum:
            case Tool.Sphere:
                s.AddPoint(20f, 14f, 1f, 0);
                s.SetSolidBox(20f, 14f, 80f, 86f);
                break;
            case Tool.Prism:
            case Tool.Pyramid:
            case Tool.Frustum:
                // 三兄弟是两笔定义：底面框 → 顶点；只给外框会变成一张平的多边形。
                // 2026-12-25 起面板收口为单卡默认 3 棱，小样也只画干净的三棱（不再堆档位文字）。
                s.AddPoint(20f, 74f, 1f, 0);
                s.SetPrismBase(20f, 62f, 80f, 82f);
                s.SetPrismApex(50f, 12f);
                break;
            default:
                s.AddPoint(lo, hi, 1f, 0);
                s.SetEnd(hi, lo);
                break;
        }
        return s;
    }
}
