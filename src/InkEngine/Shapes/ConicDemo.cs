// [职责] 三件圆锥曲线试点的“定义演示”纯数学与运行时辅助（状态推进/动点/读数/第二行几何）。
// [测试] --unittest ConicProperties / --conicpaneltest

using System.Numerics;

namespace InkEngine;

internal static class ConicDemo
{
    public const float EllipsePeriodSec = 8f;
    public const float HyperbolaPhasePerSec = 0.25f;   // 2 → 一个来回 8 秒
    public const float ParabolaPhasePerSec = 0.35f;

    /// <summary>进入演示（纯运行态：不碰持久开关、不进撤销）。</summary>
    public static void Enter(Stroke s)
    {
        if (s == null || !ConicAuxGeometry.IsPilot(s)) return;
        s.ConicDemoOn = true;
        s.ConicDemoPlaying = true;
        // 静态焦点三角形当前在哪一支，演示就接着从哪一支起手（默认都是支 0）。
        s.ConicDemoBranch = s.Kind == StrokeKind.Hyperbola ? s.HyperbolaFocusPointBranchLocal : 0;
        if (float.IsNaN(s.ConicDemoParam) || s.ConicDemoParam == 0f)
            s.ConicDemoParam = s.Kind switch
            {
                StrokeKind.Hyperbola => 0.82f,
                // 抛物线默认从与通径端点 M 相反的一侧起手（M 在正参数端；P 在负参数端），
                // 免得演示一开场 P 就贴着 M 手柄（实机：两个蓝方块挤在一起分不清）。
                StrokeKind.Parabola => 0.28f,
                _ => -0.65f,
            };
        s.ConicDemoLastMs = 0;
        // 演示态的画法变了：静态焦点三角形 / 焦点点被抑制（见 ConicEllipsePieces / HyperbolaPieces），
        // 所以几何缓存必须作废重建。少了这一句，内容层里还留着进演示前那套静态三角形——画面上
        // 就会同时出现"静态三角形 + 演示三角形"两套、两个 P（2026-12-23 实机实测）。
        s.InvalidateMetrics();
    }

    /// <summary>退出演示：恢复到进入前的持久开关（强制项只在显示层，不改字段）。</summary>
    public static void Exit(Stroke s)
    {
        if (s == null) return;
        s.ConicDemoOn = false;
        s.ConicDemoPlaying = false;
        s.ConicDemoLastMs = 0;
        s.ConicDemoTracing = false;      // 描弧途中被退出：别把半圈留在内容层
        // 同上：退出后静态三角形 / 焦点点要回来，几何缓存作废重建。
        s.InvalidateMetrics();
    }

    // ---- 2026-12-23 演示态手动拖 P：曲线跟着 P 拖过的轨迹逐步描出来（三件试点同一套） ----
    //
    // 描弧坐标（ConicDemoTraceLo/Hi/Cur）按种类记：
    //   · 椭圆   = 参数角（弧度，展开值、跨 ±π 累加；跨度 ≥ 2π 收成整圈）；
    //   · 双曲线 = 当前支上的双曲参数 t（[-T,T]；走满 [-T,T] 收成整支）；
    //   · 抛物线 = 抛物线参数 t（[-span,span]；走满收成整条）。
    // 起手 Lo == Hi → 这一刻曲线本体是空的（只剩焦点 / 准线 / 动点 P 与辅助线）。

    /// <summary>演示参数（<see cref="Stroke.ConicDemoParam"/>）→ 本曲线的描弧坐标（见上面的说明）。</summary>
    private static float TraceCoordOf(Stroke s, float rawParam)
    {
        switch (s.Kind)
        {
            case StrokeKind.Hyperbola:
            {
                float u = UnitPhase(rawParam);
                return (1f - 2f * u) * MathF.Max(1e-3f, s.HyperbolaTMaxLocal());
            }
            case StrokeKind.Parabola:
            {
                float u = UnitPhase(rawParam);
                return (2f * u - 1f) * MathF.Max(1e-3f, s.ParabolaSpanLocal());
            }
            default:
                return rawParam;             // 椭圆：参数角本身就是描弧坐标
        }
    }

    /// <summary>描弧坐标的整段半长（双曲线 = T、抛物线 = span；椭圆按一圈单独处理）。</summary>
    private static float TraceHalfRangeOf(Stroke s) => s.Kind switch
    {
        StrokeKind.Hyperbola => MathF.Max(1e-3f, s.HyperbolaTMaxLocal()),
        StrokeKind.Parabola => MathF.Max(1e-3f, s.ParabolaSpanLocal()),
        _ => MathF.PI,
    };

    /// <summary>起手拖 P：记下起点；Lo == Hi → 这一刻曲线是空的（只剩焦点/准线/动点与三角形）。</summary>
    public static void BeginTrace(Stroke s)
    {
        if (s == null || !ConicAuxGeometry.IsPilot(s)) return;
        s.ConicDemoTracing = true;
        float c = TraceCoordOf(s, s.ConicDemoParam);
        s.ConicDemoTraceLo = s.ConicDemoTraceHi = s.ConicDemoTraceCur = c;
        s.InvalidateMetrics();
    }

    /// <summary>
    /// 拖到新参数：把本帧的描弧坐标接到上一帧的连续轨迹上（椭圆跨 ±π 折回时不断线；双曲线 /
    /// 抛物线是线性参数、不折回），只扩不缩——走回头路不擦掉已经描出来的那一段；走满整段收成整条。
    /// 调用前 <see cref="Stroke.ConicDemoParam"/> 还是上一帧的值（调用方在这之后才写新值）。
    /// </summary>
    public static void TraceTo(Stroke s, float nextParam)
    {
        if (s == null || !ConicAuxGeometry.IsPilot(s) || !s.ConicDemoTracing) return;
        if (s.Kind == StrokeKind.ConicEllipse)
        {
            float d = nextParam - s.ConicDemoParam;
            while (d > MathF.PI) d -= MathF.Tau;
            while (d <= -MathF.PI) d += MathF.Tau;
            float cur = s.ConicDemoTraceCur + d;
            s.ConicDemoTraceCur = cur;
            s.ConicDemoTraceLo = MathF.Min(s.ConicDemoTraceLo, cur);
            s.ConicDemoTraceHi = MathF.Max(s.ConicDemoTraceHi, cur);
            if (s.ConicDemoTraceHi - s.ConicDemoTraceLo > MathF.Tau)
            {
                // 已经绕满一圈：把区间收成整圈
                if (s.ConicDemoTraceHi == cur) s.ConicDemoTraceLo = s.ConicDemoTraceHi - MathF.Tau;
                else s.ConicDemoTraceHi = s.ConicDemoTraceLo + MathF.Tau;
            }
            s.InvalidateMetrics();
            return;
        }
        float half = TraceHalfRangeOf(s);
        float next = TraceCoordOf(s, nextParam);
        s.ConicDemoTraceCur = next;
        s.ConicDemoTraceLo = Math.Clamp(MathF.Min(s.ConicDemoTraceLo, next), -half, half);
        s.ConicDemoTraceHi = Math.Clamp(MathF.Max(s.ConicDemoTraceHi, next), -half, half);
        if (s.ConicDemoTraceHi - s.ConicDemoTraceLo >= 2f * half - 0.002f * MathF.Max(1f, 2f * half))
        {
            // 已经走满整段（整支 / 整条）：把区间收成完整范围
            s.ConicDemoTraceLo = -half;
            s.ConicDemoTraceHi = half;
        }
        s.InvalidateMetrics();
    }

    /// <summary>松手：收起描弧状态（内容层重烘后恢复整条曲线）。</summary>
    public static void EndTrace(Stroke s)
    {
        if (s == null || !s.ConicDemoTracing) return;
        s.ConicDemoTracing = false;
        s.ConicDemoTraceLo = s.ConicDemoTraceHi = s.ConicDemoTraceCur = 0f;
        s.InvalidateMetrics();
    }

    /// <summary>
    /// 把演示动点 P 拖到的**局部坐标**折成 <see cref="Stroke.ConicDemoParam"/>（纯运行态：不写文档、不进撤销）。
    /// 与 <see cref="PointLocal"/> 互为逆运算——拖到哪，P 就停在哪。
    /// </summary>
    public static float ParamFromLocal(Stroke s, Vector2 local)
    {
        if (s == null) return 0f;
        switch (s.Kind)
        {
            case StrokeKind.ConicEllipse:
                return s.ConicEllipseAngleOf(local);
            case StrokeKind.Hyperbola:
            {
                // PointLocal: t = (1 − 2u)·T（演示动点走满整支可见范围，手动拖 P 才能把整支描完）。
                float limit = MathF.Max(1e-3f, s.HyperbolaTMaxLocal());
                float t = s.HyperbolaFocusPointTFromLocal(local, s.ConicDemoBranch);
                return Math.Clamp((1f - t / limit) * 0.5f, 0f, 1f);
            }
            case StrokeKind.Parabola:
            {
                // PointLocal: t = (2u − 1)·span，且 ParabolaPointAt(t) 的横跨偏移 = t·p。
                float span = MathF.Max(1e-3f, s.ParabolaSpanLocal());
                float p = MathF.Max(1e-3f, s.ParabolaPLocal());
                var (_, perp) = s.ParabolaBasisLocal();
                float t = Vector2.Dot(local - s.CurvePointLocal(0), perp) / p;
                return Math.Clamp((t / span + 1f) * 0.5f, 0f, 1f);
            }
            default:
                return 0f;
        }
    }

    public static bool Toggle(Stroke s)
    {
        if (s == null) return false;
        if (s.ConicDemoOn) Exit(s); else Enter(s);
        return s.ConicDemoOn;
    }

    /// <summary>推进演示参数（dt 秒）。</summary>
    public static void Advance(Stroke s, float dtSec)
    {
        if (s == null || !s.ConicDemoOn || !s.ConicDemoPlaying || dtSec <= 0f) return;
        if (s.Kind == StrokeKind.ConicEllipse)
        {
            float p = s.ConicDemoParam + MathF.Tau * dtSec / EllipsePeriodSec;
            if (p >= MathF.Tau) p -= MathF.Tau;
            s.ConicDemoParam = p;
        }
        else
        {
            float p = s.ConicDemoParam + dtSec * (s.Kind == StrokeKind.Parabola
                ? ParabolaPhasePerSec : HyperbolaPhasePerSec);
            if (p >= 2f) p -= 2f;
            s.ConicDemoParam = p;
        }
    }

    public static float UnitPhase(float raw)
    {
        float p = raw % 2f;
        if (p < 0f) p += 2f;
        return p <= 1f ? p : 2f - p;
    }

    /// <summary>演示动点 P（局部坐标）。</summary>
    public static Vector2 PointLocal(Stroke s)
    {
        if (s == null) return Vector2.Zero;
        switch (s.Kind)
        {
            case StrokeKind.ConicEllipse:
            {
                var c = s.ShapeCenterLocal;
                float a = s.SemiAxisALocal, b = s.SemiAxisBLocal;
                return new Vector2(c.X + MathF.Cos(s.ConicDemoParam) * a,
                                   c.Y + MathF.Sin(s.ConicDemoParam) * b);
            }
            case StrokeKind.Hyperbola:
            {
                float u = UnitPhase(s.ConicDemoParam);
                float t = (1f - 2f * u) * s.HyperbolaTMaxLocal();
                return Stroke.HyperbolaPoint(s.CurvePointLocal(0), s.HyperbolaCurveALocal(),
                    s.HyperbolaCurveBLocal(), s.EffectiveAxis, s.ConicDemoBranch, t);
            }
            case StrokeKind.Parabola:
            {
                float u = UnitPhase(s.ConicDemoParam);
                float span = s.ParabolaSpanLocal();
                return s.ParabolaPointAt((2f * u - 1f) * span);
            }
            default:
                return Vector2.Zero;
        }
    }

    /// <summary>
    /// 演示第二行读数文案（与 overlay 共用）：只写课本上的定义等式，不再追加 `= 2.00` 这类数值尾巴
    ///（2026-12-23 用户："不需要等于 2，就写个 PF₁ + PF₂ = 2a 就可以了"；双曲线 / 抛物线同理）。
    /// 点 P 始终按定义落在曲线上，等式本身恒成立。
    /// </summary>
    public static string Readout(Stroke s)
    {
        if (s == null) return "";
        if (ElemFuncDemo.Handles(s)) return ElemFuncDemo.Readout(s);
        return s.Kind switch
        {
            StrokeKind.ConicEllipse => "PF₁ + PF₂ = 2a",
            StrokeKind.Hyperbola => "|PF₁ − PF₂| = 2a",
            StrokeKind.Parabola => "PF = PD",
            _ => "",
        };
    }

    public static RectF PlayRect(in ContextPanelLayout L, float dpi)
    {
        var r = L.ExtraRect;
        if (r.IsEmpty) return RectF.Empty;
        return new RectF { MinX = r.MinX + 8f * dpi, MinY = r.MinY + 2f * dpi,
                           MaxX = r.MinX + 50f * dpi, MaxY = r.MaxY - 2f * dpi };
    }

    public static RectF SwapRect(in ContextPanelLayout L, float dpi)
    {
        var r = L.ExtraRect;
        if (r.IsEmpty || L.Kind != PilotKind.Hyperbola) return RectF.Empty;
        return new RectF { MinX = r.MaxX - 74f * dpi, MinY = r.MinY + 4f * dpi,
                           MaxX = r.MaxX - 10f * dpi, MaxY = r.MaxY - 4f * dpi };
    }

    /// <summary>演示元素画布外接（脏区用，含辅助几何范围）。</summary>
    public static RectF BoundsCanvas(Stroke s, float dpi)
    {
        var r = RectF.Empty;
        var body = ConicAuxGeometry.BodyBoxLocal(s);
        var aux = s.AuxLocalBounds();
        void AddCorners(RectF box)
        {
            if (box.IsEmpty) return;
            foreach (var p in new[]
            {
                new Vector2(box.MinX, box.MinY), new Vector2(box.MaxX, box.MinY),
                new Vector2(box.MaxX, box.MaxY), new Vector2(box.MinX, box.MaxY),
            })
            {
                var q = Vector2.Transform(p, s.Transform);
                r.Add(q.X, q.Y);
            }
        }
        AddCorners(body);
        AddCorners(aux);
        if (r.IsEmpty) r.Add(s.CurvePointLocal(0).X, s.CurvePointLocal(0).Y);
        return r.Inflate(30f * dpi);
    }
}
