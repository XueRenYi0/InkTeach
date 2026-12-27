// [职责] 2026-12-23 第五轮：抛物线 M 控开口 / 常驻 P、双曲线焦点 c / 渐近线 θ 与辅助线配套的 E2E。
// [测试] --conicpaneltest

using System.Numerics;
using InkEngine;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 2026-12-23 第五轮：抛物线/双曲线按高中数学补控制点。
    /// 抛物线：通径端点 M 改 p（span 不变）+ 常驻动点 P（只沿曲线走、静态参数持久化、PF=PD 成立）；
    /// 双曲线：焦点手柄（a 钉住改 c/b）+ 渐近线手柄（a 钉住改 θ/b、不吸附特殊角、安全夹角）；
    /// 三件曲线手柄统一最近优先、拖动幽灵/读数/一步撤销配套。
    /// </summary>
    private (int pass, int fail) HighSchoolControlsTests()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-44} {detail}");
        }
        (bool took, VertexReadoutKind ro, float rv, Stroke ghost) Drag(Stroke s, ShapeHandle h, Vector2 targetLocal)
        {
            var p0 = SelectionHandles.ShapeHandleCanvasPosition(s, h);
            bool took = SelectionGestureForTest(p0.X, p0.Y);
            var pc = Vector2.Transform(targetLocal, s.Transform);
            UpdateSelectionGestureForTest(pc.X, pc.Y);
            var ro = VertexReadout; float rv = VertexReadoutValue; var ghost = VertexPreviewStroke;
            EndSelectionGestureForTest();
            return (took, ro, rv, ghost);
        }

        // ================= 抛物线：默认只留末端 Q；开焦点出 F；开定义图示出动点 P =================
        var p = PanelNewPilot(PilotKind.Parabola);
        PanelSelect(p);
        var ph = new ShapeHandle[8];
        int np = SelectionHandles.ShapeHandlesOf(p, ph);
        Check("抛物线·默认只留 1 颗末端 Q(Rim) 手柄（焦点/动点 P 默认隐藏）",
              np == 1 && ph[0] == ShapeHandle.Rim,
              $"n={np} h0={ph[0]}");
        p.SetParabolaShowFocus(true);
        p.InvalidateMetrics();
        int npFocus = SelectionHandles.ShapeHandlesOf(p, ph);
        Check("抛物线·开焦点后手柄 = 末端 Q(Rim) + 焦点(F)",
              npFocus == 2 && ph[0] == ShapeHandle.Rim && ph[1] == ShapeHandle.ConicFocus,
              $"n={npFocus} {ph[0]}/{ph[1]}");
        float p0 = p.ParabolaPLocal(), span0 = p.ParabolaSpanLocal();
        var v0 = p.CurvePointLocal(0);
        var (pqDir, pqPerp) = p.ParabolaBasisLocal();
        var q0 = p.CurvePointLocal(1);
        float depth0 = Vector2.Dot(q0 - v0, pqDir);
        float width0 = MathF.Abs(Vector2.Dot(q0 - v0, pqPerp));
        Check("抛物线·末端 Q 在曲线末端（参数 u=span）",
              Vector2.Distance(q0, p.ParabolaPointAt(span0)) < 0.08f,
              $"span={span0:F2} Q=({q0.X:F1},{q0.Y:F1})");
        var dQ = Drag(p, ShapeHandle.Rim, q0 + pqPerp * 70f);
        Check("抛物线·拖末端 Q 横移：只改横向宽度、纵深保持、p 变大",
              dQ.took && dQ.ro == VertexReadoutKind.ParabolaP && dQ.rv > p0 + 1f
              && dQ.ghost != null && dQ.ghost.ParabolaPLocal() > p0 + 1f
              && MathF.Abs(Vector2.Dot(dQ.ghost.CurvePointLocal(1) - v0, pqDir) - depth0) < 0.08f,
              $"took={dQ.took} ro={dQ.ro} rv={dQ.rv:F1} depth={Vector2.Dot(dQ.ghost?.CurvePointLocal(1) ?? q0, pqDir) - Vector2.Dot(v0, pqDir):F1}/{depth0:F1}");
        float pUp = p.ParabolaPLocal();
        Check("抛物线·松手 Q：p 变大、顶点/焦点配套、一步撤销",
              pUp > p0 + 1f && Vector2.Distance(p.CurvePointLocal(0), v0) < 0.01f
              && MathF.Abs(Vector2.Distance(p.ParabolaFocusLocal(), p.CurvePointLocal(0)) - pUp * 0.5f) < 0.05f
              && Doc.UndoDepth == 1,
              $"p={pUp:F1}/{p0:F1} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(20);
        Check("抛物线·撤销 Q：p / span / 外形恢复",
              MathF.Abs(p.ParabolaPLocal() - p0) < 0.05f && MathF.Abs(p.ParabolaSpanLocal() - span0) < 0.05f,
              $"p={p.ParabolaPLocal():F1} span={p.ParabolaSpanLocal():F2}");

        // 焦点手柄：沿轴外拖 → p 变大、横向宽度 W 保持（只拉纵向）
        var f0 = p.ParabolaFocusLocal();
        var dF0 = Drag(p, ShapeHandle.ConicFocus, f0 + pqDir * 40f);
        Check("抛物线·拖焦点 F 沿轴外移：读数报 p、p 变大、横向宽度保持",
              dF0.took && dF0.ro == VertexReadoutKind.ParabolaP && dF0.rv > p0 + 1f
              && dF0.ghost != null
              && MathF.Abs(MathF.Abs(Vector2.Dot(dF0.ghost.CurvePointLocal(1) - v0, pqPerp)) - width0) < 0.08f
              && Doc.UndoDepth == 1,
              $"took={dF0.took} rv={dF0.rv:F1} width={MathF.Abs(Vector2.Dot(dF0.ghost?.CurvePointLocal(1) ?? q0, pqPerp) - Vector2.Dot(v0, pqPerp)):F1}/{width0:F1}");
        Doc.Undo(); SettleFrames(20);
        Check("抛物线·撤销焦点手柄：回到原 p", MathF.Abs(p.ParabolaPLocal() - p0) < 0.05f, $"p={p.ParabolaPLocal():F1}");

        // 动点 P 手柄需开「定义」图示（与椭圆/双曲线 FocusTriangle 同口径）。
        p.SetParabolaShowDefinition(true);
        p.InvalidateMetrics();
        int npDef = SelectionHandles.ShapeHandlesOf(p, ph);
        Check("抛物线·开定义后手柄 = Q(Rim) + F(ConicFocus) + P(FocusPoint)",
              npDef == 3 && ph[0] == ShapeHandle.Rim && ph[1] == ShapeHandle.ConicFocus
              && ph[2] == ShapeHandle.FocusPoint,
              $"n={npDef} {ph[0]}/{ph[1]}/{ph[2]}");
        // 常驻动点 P：拖到曲线另一侧，只改参数 u；p / span / 焦点 / 准线全不动
        float focusBeforeP = Vector2.Distance(p.ParabolaFocusLocal(), p.CurvePointLocal(0));
        var pStatic0 = p.ParabolaPointLocal();
        var targetPU = -0.82f * p.ParabolaSpanLocal();
        var targetPLocal = p.ParabolaPointAt(targetPU);
        var dP = Drag(p, ShapeHandle.FocusPoint, targetPLocal);
        float uAfterP = p.ParabolaPointU;
        bool pStaticMoved = Vector2.Distance(p.ParabolaPointLocal(), pStatic0) > 5f;
        Check("抛物线·拖常驻 P：只沿曲线走、无读数、不改 p / 焦点",
              dP.took && dP.ro == VertexReadoutKind.None && pStaticMoved
              && float.IsFinite(uAfterP) && MathF.Abs(uAfterP - targetPU) < 0.03f
              && MathF.Abs(p.ParabolaPLocal() - p0) < 0.05f
              && MathF.Abs(p.ParabolaSpanLocal() - span0) < 0.05f
              && MathF.Abs(Vector2.Distance(p.ParabolaFocusLocal(), p.CurvePointLocal(0)) - focusBeforeP) < 0.05f
              && dP.ghost != null && MathF.Abs(dP.ghost.ParabolaPointU - targetPU) < 0.03f
              && Doc.UndoDepth == 1,
              $"ro={dP.ro} u={uAfterP:F3}/{targetPU:F3} p={p.ParabolaPLocal():F1}/{p0:F1} undo={Doc.UndoDepth}");
        // 点 P 与焦点/准线：PF = PD、D 在准线上
        var pNow = p.ParabolaPointLocal();
        var fNow = p.ParabolaFocusLocal();
        var dFoot = p.ParabolaDirectrixFootLocal(pNow);
        var (dl0, dl1) = ConicAuxGeometry.ParabolaDirectrixLocal(p);
        float pdLen = Vector2.Distance(pNow, dFoot);
        float pfLen = Vector2.Distance(pNow, fNow);
        float dOnLine = MathF.Abs(Vector2.Dot(dFoot - (dl0 + dl1) * 0.5f, pqDir));
        Check("抛物线·静态 P：PF = PD 且垂足落在准线上",
              MathF.Abs(pfLen - pdLen) < 0.08f && dOnLine < 0.05f,
              $"PF={pfLen:F2} PD={pdLen:F2} D到准线={dOnLine:F3}");
        Doc.Undo(); SettleFrames(20);
        Check("抛物线·撤销 P：静态参数回到 NaN（默认位置）、p 不变",
              float.IsNaN(p.ParabolaPointU) && MathF.Abs(p.ParabolaPLocal() - p0) < 0.05f,
              $"u={(float.IsNaN(p.ParabolaPointU) ? "NaN" : p.ParabolaPointU.ToString("F3"))} p={p.ParabolaPLocal():F1}");

        // 焦点 / 准线开关打开后拖 P，辅助线随 P 更新（静态 P 点仍跟着走）
        p.SetParabolaShowFocus(true); p.SetParabolaShowDirectrix(true);
        Doc.InvalidateAll(); SettleFrames(30);
        var dPF = Drag(p, ShapeHandle.FocusPoint, p.ParabolaPointAt(0.4f * p.ParabolaSpanLocal()));
        Check("抛物线·焦点/准线开着拖 P：仍只改 P 参数、一步撤销",
              dPF.took && float.IsFinite(p.ParabolaPointU)
              && MathF.Abs(p.ParabolaPLocal() - p0) < 0.05f && Doc.UndoDepth == 1,
              $"took={dPF.took} u={p.ParabolaPointU:F3} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(20);

        // 换开口方向：p 保持、P 的归一化参数不变（仍在对应侧曲线上）
        p.ParabolaPointU = 0.8f * p.ParabolaSpanLocal();
        float pSwitch0 = p.ParabolaPLocal(), spanSwitch0 = p.ParabolaSpanLocal(), uSwitch0 = p.ParabolaPointU;
        p.SetParabolaAxis(CurveAxis.OpenRight);
        Check("抛物线·换开口向右：p / span / 静态 P 参数保持、焦点在顶点右侧",
              MathF.Abs(p.ParabolaPLocal() - pSwitch0) < 0.05f
              && MathF.Abs(p.ParabolaSpanLocal() - spanSwitch0) < 0.05f
              && MathF.Abs(p.ParabolaPointU - uSwitch0) < 1e-4f
              && p.ParabolaFocusLocal().X > p.CurvePointLocal(0).X,
              $"axis={p.EffectiveAxis} p={p.ParabolaPLocal():F1} u={p.ParabolaPointU:F3}");

        // ================= 双曲线：焦点手柄（改 c）+ 渐近线手柄（改 θ） =================
        var h = PanelNewPilot(PilotKind.Hyperbola);
        PanelSelect(h);
        var hh = new ShapeHandle[8];
        int nh0 = SelectionHandles.ShapeHandlesOf(h, hh);
        Check("双曲线·默认三颗手柄 = a / b / 焦点（渐近线默认关）",
              nh0 == 3 && hh[0] == ShapeHandle.AxisRight && hh[1] == ShapeHandle.AxisTop
              && hh[2] == ShapeHandle.ConicFocus,
              $"n={nh0} {hh[0]}/{hh[1]}/{hh[2]}");
        h.SetShowAsymptotes(true);
        int nhAsym = SelectionHandles.ShapeHandlesOf(h, hh);
        Check("双曲线·开渐近线：多一颗渐近线手柄（a/b/焦点/渐近线）",
              nhAsym == 4 && hh[3] == ShapeHandle.ConicAsymptote,
              $"n={nhAsym}");
        h.SetHyperbolaFocusTriangle(true);
        int nhTri = SelectionHandles.ShapeHandlesOf(h, hh);
        Check("双曲线·再开焦点三角形：多 P 手柄（共 5 颗）",
              nhTri == 5 && hh[4] == ShapeHandle.FocusPoint, $"n={nhTri}");
        h.SetHyperbolaFocusTriangle(false);
        h.InvalidateMetrics();
        Doc.InvalidateAll(); SettleFrames(30);

        float a0 = h.HyperbolaRealLocal(), b0 = h.HyperbolaImagLocal();
        float c0 = MathF.Sqrt(a0 * a0 + b0 * b0);
        var ho = h.CurvePointLocal(0);
        var hPosReal = ConicAuxGeometry.HyperbolaRealPositiveDir(h);
        var fHandle0 = ConicAuxGeometry.HyperbolaFocusHandleLocal(h);
        Check("双曲线·焦点手柄落在第一支焦点上（离中心 = c）",
              MathF.Abs(Vector2.Distance(fHandle0, ho) - c0) < 0.05f,
              $"dist={Vector2.Distance(fHandle0, ho):F1} c={c0:F1}");
        var dF = Drag(h, ShapeHandle.ConicFocus, ho + hPosReal * (c0 + 60f));
        float aF = h.HyperbolaRealLocal(), bF = h.HyperbolaImagLocal();
        float cF = MathF.Sqrt(aF * aF + bF * bF);
        Check("双曲线·拖焦点外移：读数报 c、a 钉住、b=√(c²−a²)、幽灵配套",
              dF.took && dF.ro == VertexReadoutKind.HyperbolaC && MathF.Abs(dF.rv - (c0 + 60f)) < 0.8f
              && dF.ghost != null && MathF.Abs(dF.ghost.HyperbolaRealLocal() - a0) < 0.1f
              && MathF.Abs(dF.ghost.HyperbolaImagLocal() - MathF.Sqrt(MathF.Max(0f, (c0 + 60f) * (c0 + 60f) - a0 * a0))) < 1.0f,
              $"took={dF.took} ro={dF.ro} rv={dF.rv:F1} wantC={c0 + 60f:F1} ghostA={dF.ghost?.HyperbolaRealLocal():F1}");
        Check("双曲线·松手落盘：a 不变、c+60、b 配套、点仍在曲线上、一步撤销",
              MathF.Abs(aF - a0) < 0.1f && MathF.Abs(cF - (c0 + 60f)) < 0.8f
              && MathF.Abs(bF - MathF.Sqrt(MathF.Max(0f, cF * cF - aF * aF))) < 0.1f
              && MathF.Abs(ConicAuxGeometry.HyperbolaRealOfPoints(h, ConicAuxGeometry.CopyPoints(h)) - aF) < 0.1f
              && Doc.UndoDepth == 1,
              $"a={aF:F1}/{a0:F1} c={cF:F1}/{(c0 + 60f):F1} b={bF:F1} undo={Doc.UndoDepth}");
        Doc.Undo(); SettleFrames(20);
        Check("双曲线·撤销焦点手柄：a/b/c 恢复",
              MathF.Abs(h.HyperbolaRealLocal() - a0) < 0.1f && MathF.Abs(h.HyperbolaImagLocal() - b0) < 0.1f,
              $"a={h.HyperbolaRealLocal():F1} b={h.HyperbolaImagLocal():F1}");

        // 往中心拖：b 夹在最小值，不会退化
        var dFIn = Drag(h, ShapeHandle.ConicFocus, ho + hPosReal * (a0 * 0.25f));
        float bMinNow = h.HyperbolaImagLocal();
        Check("双曲线·焦点往内拖：b 夹在最小值、c 仍 √(a²+b²)、不翻折",
              dFIn.took && dFIn.ro == VertexReadoutKind.HyperbolaC
              && MathF.Abs(bMinNow - Stroke.HyperbolaMinA) < 0.1f
              && MathF.Abs(h.HyperbolaRealLocal() - a0) < 0.1f
              && dFIn.rv > a0,
              $"ro={dFIn.ro} b={bMinNow:F1} a={h.HyperbolaRealLocal():F1} rvC={dFIn.rv:F1}");
        Doc.Undo(); SettleFrames(20);

        // 渐近线手柄：先核对它落在第一象限渐近线上
        float asymA = MathF.Abs(h.HyperbolaALocal()), asymB = MathF.Abs(h.HyperbolaBLocal());
        var ah0 = ConicAuxGeometry.HyperbolaAsymptoteHandleLocal(h);
        Check("双曲线·渐近线手柄在渐近线上（第一象限 55% 处）",
              MathF.Abs(ah0.X - (ho.X + asymA * 0.55f)) < 0.05f
              && MathF.Abs(ah0.Y - (ho.Y - asymB * 0.55f)) < 0.05f,
              $"h=({ah0.X:F1},{ah0.Y:F1})");
        var (hReal, hImag) = Stroke.HyperbolaBasis(h.EffectiveAxis);
        float hDeg0 = MathF.Atan2(b0, a0) * 180f / MathF.PI;
        Vector2 PointAtAngle(float deg)
        {
            float rad = deg * MathF.PI / 180f;
            var d0 = ah0 - ho;
            float alongS = MathF.Sign(Vector2.Dot(d0, hReal));
            float acrossS = MathF.Sign(Vector2.Dot(d0, hImag));
            float L = MathF.Max(80f, d0.Length());
            return ho + hReal * (alongS * L * MathF.Cos(rad)) + hImag * (acrossS * L * MathF.Sin(rad));
        }
        var dAs = Drag(h, ShapeHandle.ConicAsymptote, PointAtAngle(37f));
        float aAs = h.HyperbolaRealLocal(), bAs = h.HyperbolaImagLocal();
        float degAs = MathF.Atan2(bAs, aAs) * 180f / MathF.PI;
        Check("双曲线·拖渐近线到 37°：读数报 θ、a 钉住、b=a·tanθ、不吸附 30/45",
              dAs.took && dAs.ro == VertexReadoutKind.HyperbolaAngle && MathF.Abs(dAs.rv - 37f) < 0.6f
              && MathF.Abs(aAs - a0) < 0.2f && MathF.Abs(degAs - 37f) < 0.5f
              && MathF.Abs(degAs - 30f) > 2f && MathF.Abs(degAs - 45f) > 2f
              && dAs.ghost != null && MathF.Abs(ConicAuxGeometry.HyperbolaAngleDegFromPoints(h, ConicAuxGeometry.CopyPoints(dAs.ghost)) - 37f) < 0.6f
              && Doc.UndoDepth == 1,
              $"ro={dAs.ro} rv={dAs.rv:F2} deg={degAs:F2} a={aAs:F1}/{a0:F1} undo={Doc.UndoDepth}");
        // 焦点与渐近线框配套：F2 = (c,0)，角点斜率 = b/a
        var (hf1, hf2) = h.HyperbolaFociLocal();
        float cAs = MathF.Sqrt(aAs * aAs + bAs * bAs);
        var hCorner = h.HyperbolaCornerLocal() - h.CurvePointLocal(0);
        Check("双曲线·旋转渐近线：焦点/另一支/角点斜率同步",
              MathF.Abs(Vector2.Distance(hf2, h.CurvePointLocal(0)) - cAs) < 1.0f
              && MathF.Abs(MathF.Abs(hCorner.Y) / MathF.Max(1f, MathF.Abs(hCorner.X)) - bAs / aAs) < 0.01f,
              $"c={cAs:F1} corner={h.HyperbolaCornerLocal()} ratio={MathF.Abs(hCorner.Y) / MathF.Max(1f, MathF.Abs(hCorner.X)):F4} b/a={bAs / aAs:F4}");
        Doc.Undo(); SettleFrames(20);
        Check("双曲线·撤销渐近线：θ/b/焦点恢复",
              MathF.Abs(h.HyperbolaRealLocal() - a0) < 0.2f && MathF.Abs(h.HyperbolaImagLocal() - b0) < 0.3f,
              $"a={h.HyperbolaRealLocal():F1} b={h.HyperbolaImagLocal():F1}/{b0:F1}");

        // 角度夹紧：靠实轴 → 15°，靠虚轴 → 75°
        var dMin = Drag(h, ShapeHandle.ConicAsymptote, PointAtAngle(4f));
        float degMin = MathF.Atan2(h.HyperbolaImagLocal(), h.HyperbolaRealLocal()) * 180f / MathF.PI;
        Check("双曲线·逼近实轴：倾角夹在 15°、不退化",
              dMin.took && MathF.Abs(dMin.rv - 15f) < 0.8f && MathF.Abs(degMin - 15f) < 0.8f,
              $"rv={dMin.rv:F2} deg={degMin:F2}");
        Doc.Undo(); SettleFrames(20);
        var dMax = Drag(h, ShapeHandle.ConicAsymptote, PointAtAngle(88f));
        float degMax = MathF.Atan2(h.HyperbolaImagLocal(), h.HyperbolaRealLocal()) * 180f / MathF.PI;
        Check("双曲线·逼近虚轴：倾角夹在 75°、不退化",
              dMax.took && MathF.Abs(dMax.rv - 75f) < 0.8f && MathF.Abs(degMax - 75f) < 0.8f,
              $"rv={dMax.rv:F2} deg={degMax:F2}");
        Doc.Undo(); SettleFrames(20);

        // 纵向双曲线：焦点 / 渐近线手柄仍按实轴方向算角度
        var hv = PanelNewPilot(PilotKind.Hyperbola);
        hv.SetHyperbolaAxis(CurveAxis.TransverseY);
        hv.SetShowAsymptotes(true);
        hv.InvalidateMetrics();
        PanelSelect(hv);
        float hva = hv.HyperbolaRealLocal(), hvb = hv.HyperbolaImagLocal();
        float hvc = MathF.Sqrt(hva * hva + hvb * hvb);
        var hvO = hv.CurvePointLocal(0);
        var hvPos = ConicAuxGeometry.HyperbolaRealPositiveDir(hv);
        Check("纵向双曲线·焦点手柄在上方焦点（离中心 = c）",
              MathF.Abs(Vector2.Distance(ConicAuxGeometry.HyperbolaFocusHandleLocal(hv), hvO) - hvc) < 0.05f
              && ConicAuxGeometry.HyperbolaFocusHandleLocal(hv).Y < hvO.Y,
              $"pos={ConicAuxGeometry.HyperbolaFocusHandleLocal(hv)} o={hvO}");
        var dHvF = Drag(hv, ShapeHandle.ConicFocus, hvO + hvPos * (hvc + 55f));
        Check("纵向双曲线·拖焦点：a 钉住、c+55、b 配套",
              dHvF.took && dHvF.ro == VertexReadoutKind.HyperbolaC
              && MathF.Abs(hv.HyperbolaRealLocal() - hva) < 0.2f
              && MathF.Abs(MathF.Sqrt(hv.HyperbolaRealLocal() * hv.HyperbolaRealLocal()
                                     + hv.HyperbolaImagLocal() * hv.HyperbolaImagLocal()) - (hvc + 55f)) < 1.0f,
              $"ro={dHvF.ro} rv={dHvF.rv:F1} want={hvc + 55f:F1} a={hv.HyperbolaRealLocal():F1}/{hva:F1}");
        Doc.Undo(); SettleFrames(20);
        var hvr = Stroke.HyperbolaBasis(hv.EffectiveAxis).real;
        var hvi = Stroke.HyperbolaBasis(hv.EffectiveAxis).imag;
        var hva0 = ConicAuxGeometry.HyperbolaAsymptoteHandleLocal(hv) - hvO;
        float hvsR = MathF.Sign(Vector2.Dot(hva0, hvr)), hvsI = MathF.Sign(Vector2.Dot(hva0, hvi));
        float rad50 = 50f * MathF.PI / 180f;
        var hvTarget = hvO + hvr * (hvsR * hva0.Length() * MathF.Cos(rad50)) + hvi * (hvsI * hva0.Length() * MathF.Sin(rad50));
        var dHvA = Drag(hv, ShapeHandle.ConicAsymptote, hvTarget);
        float hvd50 = MathF.Atan2(hv.HyperbolaImagLocal(), hv.HyperbolaRealLocal()) * 180f / MathF.PI;
        Check("纵向双曲线·拖渐近线到 50°：θ 从实轴起算、a 钉住",
              dHvA.took && dHvA.ro == VertexReadoutKind.HyperbolaAngle
              && MathF.Abs(dHvA.rv - 50f) < 0.7f && MathF.Abs(hvd50 - 50f) < 0.6f
              && MathF.Abs(hv.HyperbolaRealLocal() - hva) < 0.2f,
              $"ro={dHvA.ro} rv={dHvA.rv:F2} deg={hvd50:F2} a={hv.HyperbolaRealLocal():F1}/{hva:F1}");
        Doc.Undo(); SettleFrames(20);

        // P 手柄：只在焦点三角形/演示出现；聚焦三角形开着时拖 P 只改参数、不动 a/b/c
        var hp = PanelNewPilot(PilotKind.Hyperbola);
        hp.SetHyperbolaFocusTriangle(true);
        PanelSelect(hp);
        float hpa0 = hp.HyperbolaRealLocal(), hpb0 = hp.HyperbolaImagLocal();
        float hpu0 = hp.HyperbolaFocusPointU;
        var hpP0 = hp.HyperbolaFocusPointLocal(0);
        var hpLocal = hpP0 + new Vector2(22f, 28f);
        var dHp = Drag(hp, ShapeHandle.FocusPoint, hpLocal);
        bool hpMoved = Vector2.Distance(hp.HyperbolaFocusPointLocal(0), hpP0) > 2f;
        Check("双曲线·焦点三角形开着拖 P：只沿分支走、a/b/c 不动、一步撤销",
              dHp.took && dHp.ro == VertexReadoutKind.None && float.IsFinite(hp.HyperbolaFocusPointU)
              && hpMoved && float.IsNaN(hpu0)
              && MathF.Abs(hp.HyperbolaRealLocal() - hpa0) < 0.05f
              && MathF.Abs(hp.HyperbolaImagLocal() - hpb0) < 0.05f
              && Doc.UndoDepth == 1,
              $"ro={dHp.ro} u={hpu0:F2}->{hp.HyperbolaFocusPointU:F2} a={hp.HyperbolaRealLocal():F1} b={hp.HyperbolaImagLocal():F1}");
        Doc.Undo(); SettleFrames(20);

        return (pass, fail);
    }
}
