// [职责] P2 阶段 2 纯逻辑回归：单位圆（特殊角吸附 / 根式读数 / 正余弦正切线解析坐标 / 渐近线防护 / 存档与面板）与正态分布（密度 / 拐点 / σ 峰值 / Erf 概率 / 导数 / 采样 / 手柄 / 存档与面板）。
// [测试] --unittest UnitCircleAndNormal

using System;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsUnitCircleAndNormal
{
    private static bool Near(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;

    private static Stroke MakeUnitCircle(float cx, float cy, float r)
    {
        var s = new Stroke
        {
            Tool = Tool.UnitCircle, Kind = StrokeKind.UnitCircle,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(cx, cy, 1f, 0);
        s.AddPoint(cx + r, cy, 1f, 0);
        s.MarkUnitCircleDefaults();
        return s;
    }

    private static Stroke MakeNormal(float sigma = float.NaN, float mu = float.NaN)
    {
        var s = new Stroke
        {
            Tool = Tool.NormalDist, Kind = StrokeKind.NormalDist,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 2f,
            ShowAxes = true,
            FuncParam = sigma, FuncParamB = mu,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.AddPoint(190f, 190f, 1f, 0);
        return s;
    }

    private static (float u, float v) MathOf(Stroke s, Vector2 p)
    {
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        return ((p.X - o.X) / unit, -(p.Y - o.Y) / unit);
    }

    [UnitTest]
    internal static void UnitCircle_SpecialAngles_Radicals_Geometry_AndAsymptoteGuard()
    {
        var s = MakeUnitCircle(100f, 80f, 120f);
        Check.True(s.UnitCircleSchema && s.UnitShowTrigLinesOn && !s.UnitUseRadian
                   && !s.UnitShowSpecialAnglesOn && !s.UnitShowQuadrantSignsOn && !s.UnitShowCoordLabelOn,
            "单位圆新建默认：schema 标记 + 三角函数线开，其余开关关", file: "UnitCircle");
        Check.Near(UnitCircleGeom.DefaultAngleRad, s.UnitCircleAngleRad, 1e-5f, file: "UnitCircle");
        Check.Near(MathF.PI / 4f, s.UnitCircleAngleRad, 1e-5f, file: "UnitCircle");

        // 16 个特殊角 ±3.5° 吸附；Alt（snap=false）保留自由角。
        Check.Near(30f, UnitCircleGeom.RadToDeg(UnitCircleGeom.SnapAngleRad(31f * UnitCircleGeom.DegToRad(1f), true)),
            1e-3f, file: "UnitCircle");
        Check.Near(30f, UnitCircleGeom.RadToDeg(UnitCircleGeom.SnapAngleRad(28f * UnitCircleGeom.DegToRad(1f), true)),
            1e-3f, file: "UnitCircle");
        Check.Near(45f, UnitCircleGeom.RadToDeg(UnitCircleGeom.SnapAngleRad(46.5f * UnitCircleGeom.DegToRad(1f), true)),
            1e-3f, file: "UnitCircle");
        Check.Near(50f, UnitCircleGeom.RadToDeg(UnitCircleGeom.SnapAngleRad(50f * UnitCircleGeom.DegToRad(1f), true)),
            1e-3f, file: "UnitCircle");
        Check.Near(330f, UnitCircleGeom.RadToDeg(UnitCircleGeom.SnapAngleRad(328f * UnitCircleGeom.DegToRad(1f), true)),
            1e-3f, file: "UnitCircle");
        Check.Near(0f, UnitCircleGeom.RadToDeg(UnitCircleGeom.SnapAngleRad(358f * UnitCircleGeom.DegToRad(1f), true)),
            1e-3f, file: "UnitCircle");
        Check.Near(31f, UnitCircleGeom.RadToDeg(UnitCircleGeom.SnapAngleRad(31f * UnitCircleGeom.DegToRad(1f), false)),
            1e-3f, file: "UnitCircle");
        Check.Equal(16, UnitCircleGeom.SpecialDegrees.Length, file: "UnitCircle");
        Check.Equal(12, UnitCircleGeom.DotDegrees.Length, file: "UnitCircle");

        // 根式胶囊读数：特殊角精确、一般角两位小数。
        Check.Equal("α = 30° (π/6)  sin=1/2  cos=√3/2",
            UnitCircleGeom.FormatCapsule(30f * UnitCircleGeom.DegToRad(1f)), file: "UnitCircle");
        Check.Equal("α = 45° (π/4)  sin=√2/2  cos=√2/2",
            UnitCircleGeom.FormatCapsule(45f * UnitCircleGeom.DegToRad(1f)), file: "UnitCircle");
        Check.Equal("α = 90° (π/2)  sin=1  cos=0",
            UnitCircleGeom.FormatCapsule(90f * UnitCircleGeom.DegToRad(1f)), file: "UnitCircle");
        Check.Equal("α = 225° (5π/4)  sin=-√2/2  cos=-√2/2",
            UnitCircleGeom.FormatCapsule(225f * UnitCircleGeom.DegToRad(1f)), file: "UnitCircle");
        string gen = UnitCircleGeom.FormatCapsule(10f * UnitCircleGeom.DegToRad(1f));
        Check.True(gen.Contains("sin=0.17") && gen.Contains("cos=0.98"),
            $"一般角给两位小数：{gen}", file: "UnitCircle");

        // 拖 P 反解：30° 附近吸到 30°，Alt 不吸。
        var c = new Vector2(100f, 80f);
        var at31 = UnitCircleGeom.MathToLocal(c, 120f, MathF.Cos(31f * UnitCircleGeom.DegToRad(1f)),
            MathF.Sin(31f * UnitCircleGeom.DegToRad(1f)));
        Check.Near(30f, UnitCircleGeom.RadToDeg(UnitCircleGeom.FromLocal(s, at31, true)), 0.01f, file: "UnitCircle");
        Check.Near(31f, UnitCircleGeom.RadToDeg(UnitCircleGeom.FromLocal(s, at31, false)), 0.01f, file: "UnitCircle");

        // α = 30°：P / M / A / T 解析坐标。
        s.SetUnitCircleAngle(30f * UnitCircleGeom.DegToRad(1f));
        var g = UnitCircleGeom.Of(s);
        Check.True(g.Valid, "单位圆几何有效", file: "UnitCircle");
        Check.True(Near(g.M.X, c.X + 120f * MathF.Cos(MathF.PI / 6f), 0.02f) && Near(g.M.Y, c.Y, 0.02f),
            "垂足 M(cosα, 0) 在 x 轴上", file: "UnitCircle");
        Check.True(Near(g.P.X, g.M.X, 0.02f) && Near(g.P.Y, c.Y - 60f, 0.02f),
            "点 P = (cos30·R, sin30·R) 即屏幕上方 60px", file: "UnitCircle");
        Check.True(Near(Vector2.Distance(g.O, g.M), 120f * MathF.Cos(MathF.PI / 6f), 0.02f),
            "余弦线 OM 长 = R·cosα", file: "UnitCircle");
        Check.True(Near(Vector2.Distance(g.M, g.P), 60f, 0.02f), "正弦线 MP 长 = R·sinα", file: "UnitCircle");
        float tan30 = MathF.Tan(MathF.PI / 6f);
        Check.True(Near(g.A.X, c.X + 120f, 0.02f) && Near(g.T.X, g.A.X, 0.02f)
                   && Near(g.T.Y, c.Y - tan30 * 120f, 0.05f),
            "正切线交点 T(1, tan30°) 在 x=1 竖线上", file: "UnitCircle");
        Check.True(!g.TanClipped && g.TanDefined, "30° 正切未截断", file: "UnitCircle");
        Check.Equal("P(√3/2, 1/2)", UnitCircleGeom.FormatCoordLabel(MathF.PI / 6f), file: "UnitCircle");

        // 接近 90° 渐近线防护：|tan| > 2.8 截断、不出 NaN / 不飞出边界；精确 90° 视为不存在。
        s.SetUnitCircleAngle((90f - 0.01f) * UnitCircleGeom.DegToRad(1f));
        var gNear = UnitCircleGeom.Of(s);
        Check.True(gNear.TanClipped && gNear.TanDefined && Near(gNear.TanClamped, UnitCircleGeom.TanClamp, 1e-4f),
            "89.99°：tan 截断到 2.8", file: "UnitCircle");
        Check.True(float.IsFinite(gNear.T.X) && float.IsFinite(gNear.T.Y)
                   && Near(gNear.T.Y, c.Y - UnitCircleGeom.TanClamp * 120f, 0.05f),
            "T 被平滑截断在 y = -2.8R", file: "UnitCircle");
        s.SetUnitCircleAngle(MathF.PI / 2f);
        var g90 = UnitCircleGeom.Of(s);
        Check.True(g90.TanClipped && !g90.TanDefined && float.IsFinite(g90.T.X) && float.IsFinite(g90.T.Y),
            "90°：不产生 NaN / 无穷，按截断处理", file: "UnitCircle");
        s.SetUnitCircleAngle(0f);
        var g0 = UnitCircleGeom.Of(s);
        Check.True(g0.TanDefined && Near(g0.TanRaw, 0f, 1e-5f) && Near(g0.T.Y, c.Y, 0.01f),
            "0°：tan = 0，T 与 A 重合", file: "UnitCircle");

        // 手柄：Rim + UnitCircleP；SelHandle 翻译；手柄位置 = P。
        Span<ShapeHandle> hs = stackalloc ShapeHandle[8];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check.True(hn == 2 && hs[0] == ShapeHandle.Rim && hs[1] == ShapeHandle.UnitCircleP,
            "单位圆两颗手柄：圆周点 Rim + 动点 UnitCircleP", file: "UnitCircle");
        s.SetUnitCircleAngle(MathF.PI / 4f);
        var pLocal = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.UnitCircleP);
        var g45 = UnitCircleGeom.Of(s);
        Check.True(Near(pLocal.X, g45.P.X, 0.01f) && Near(pLocal.Y, g45.P.Y, 0.01f),
            "UnitCircleP 手柄位置 = 点 P", file: "UnitCircle");
        Check.True(SelectionHandles.SelHandleOf(ShapeHandle.UnitCircleP) == SelHandle.FuncParam
                   && SelectionHandles.HandleOf(s, SelHandle.FuncParam) == ShapeHandle.UnitCircleP,
            "UnitCircleP ↔ SelHandle.FuncParam 互译", file: "UnitCircle");
        Check.True(Stroke.UsesCornerGrips(StrokeKind.UnitCircle)
                   && !SelectionHandles.RotateHandleVisible(s),
            "单位圆隐藏四边非等比拉伸（走四角等比角柄），不给旋转柄", file: "UnitCircle");

        // 四角等比角柄：α=45° 时正切线顶点 T=(1,1) 恰在原右上框角——
        // 四个角柄统一外扩 14*ui（左上等角验证 14），右上再因贴 T 继续推到与 T / P 均 ≥ 28*ui。
        var fU = SelectionHandles.FrameOf(new[] { s });
        var trBase = SelectionHandles.CanvasPosition(SelHandle.TopRight, fU, 1f);
        var trGrip = SelectionHandles.SolidCornerGripPosition(s, SelHandle.TopRight, fU, 1f);
        var tlBase = SelectionHandles.CanvasPosition(SelHandle.TopLeft, fU, 1f);
        var tlGrip = SelectionHandles.SolidCornerGripPosition(s, SelHandle.TopLeft, fU, 1f);
        var tCanvas45 = Vector2.Transform(g45.T, s.Transform);
        var pCanvas45 = Vector2.Transform(g45.P, s.Transform);
        float dT = Vector2.Distance(trGrip, tCanvas45), dP = Vector2.Distance(trGrip, pCanvas45);
        float tlShift = Vector2.Distance(tlBase, tlGrip), trShift = Vector2.Distance(trBase, trGrip);
        float baseToT = Vector2.Distance(trBase, tCanvas45);
        Check.True(baseToT <= 4f
                   && dT >= SelectionHandles.UnitCircleCornerGripSeparationLogical - 1e-3f
                   && dP >= SelectionHandles.UnitCircleCornerGripSeparationLogical - 1e-3f
                   && Near(tlShift, SelectionHandles.UnitCircleCornerGripOffsetLogical, 0.05f)
                   && trShift >= SelectionHandles.UnitCircleCornerGripOffsetLogical - 0.05f,
            $"单位圆角柄避让 T/P：45° 原框角距 T={baseToT:F1}（半笔宽），"
            + $"右上外扩 {trShift:F1} 后距 T={dT:F1}、距 P={dP:F1}（≥{SelectionHandles.UnitCircleCornerGripSeparationLogical}）；"
            + $"左上统一外扩 {tlShift:F1}",
            file: "UnitCircle");
        Check.Equal("单位圆", ToolNames.Of(Tool.UnitCircle), file: "ToolNames");

        // 拖动 P 参数（FuncParam）一步撤销 + 存档往返。
        var doc = new InkDocument();
        doc.AddStroke(s);
        doc.ClearHistory();
        s.SetUnitCircleAngle(MathF.PI / 4f);
        var pts = new[] { new Vector2(s.Points[0].X, s.Points[0].Y), new Vector2(s.Points[1].X, s.Points[1].Y) };
        Check.True(doc.ApplyGeometry(s, pts, null, null, null, 30f * UnitCircleGeom.DegToRad(1f))
                   && doc.UndoDepth == 1 && Near(s.UnitCircleAngleRad, 30f * UnitCircleGeom.DegToRad(1f), 1e-4f),
            "拖 P 提交：一步撤销写入终边角", file: "EditAction");
        Check.True(doc.Undo() && Near(s.UnitCircleAngleRad, MathF.PI / 4f, 1e-4f), "撤销拖 P 回 45°", file: "EditAction");
        Check.True(doc.Redo() && Near(s.UnitCircleAngleRad, 30f * UnitCircleGeom.DegToRad(1f), 1e-4f),
            "重做拖 P 回 30°", file: "EditAction");

        s.UnitUseRadian = true;
        s.UnitShowSpecialAnglesOn = true;
        s.UnitShowQuadrantSignsOn = true;
        s.UnitShowCoordLabelOn = true;
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.True(BitConverter.ToInt32(blob, 4) == InkSerializer.FormatVersion, "单位圆沿用 v47 字节布局", file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Kind == StrokeKind.UnitCircle && back.UnitCircleSchema && back.UnitShowTrigLinesOn
                   && back.UnitUseRadian && back.UnitShowSpecialAnglesOn && back.UnitShowQuadrantSignsOn
                   && back.UnitShowCoordLabelOn && Near(back.UnitCircleAngleRad, 30f * UnitCircleGeom.DegToRad(1f), 1e-4f),
            "单位圆开关与终边角存档往返", file: "InkSerializer");
        var clone = s.Clone();
        Check.True(clone.UnitCircleSchema && clone.UnitShowSpecialAnglesOn && clone.UnitShowQuadrantSignsOn
                   && clone.UnitShowCoordLabelOn && clone.UnitUseRadian
                   && Near(clone.UnitCircleAngleRad, 30f * UnitCircleGeom.DegToRad(1f), 1e-4f),
            "Clone 复制单位圆开关与角度", file: "UnitCircle");

        // 辅助外接：包含正切线 T 与坐标轴外延 → PaddedBounds 覆盖（脏区 / 导出不裁）。
        s.SetUnitCircleAngle(30f * UnitCircleGeom.DegToRad(1f));
        var gAux = UnitCircleGeom.Of(s);
        var aux = s.AuxLocalBounds();
        Check.True(aux.Contains(gAux.T.X, gAux.T.Y) && s.PaddedBounds.Contains(gAux.T.X, gAux.T.Y),
            "辅助外接 / PaddedBounds 覆盖正切线 T", file: "UnitCircle");
    }

    [UnitTest]
    internal static void UnitCircle_Card_Panel_AndPreviewClean()
    {
        var curve = ShapeCatalog.ForCategory("curve");
        int ti = Array.FindIndex(curve, x => x.Tool == Tool.Tangent);
        int ui = Array.FindIndex(curve, x => x.Tool == Tool.UnitCircle);
        int ni = Array.FindIndex(curve, x => x.Tool == Tool.NormalDist);
        Check.True(ti >= 0 && ui == ti + 1, $"单位圆卡紧跟正切之后（ti={ti} ui={ui}）", file: "ShapeCatalog");
        Check.True(ni == curve.Length - 2, $"正态分布卡位于曲线组倒数第二（ni={ni} len={curve.Length}）", file: "ShapeCatalog");
        Check.Equal("单位圆", curve[ui].Label, file: "ShapeCatalog");
        Check.Equal("正态分布", curve[ni].Label, file: "ShapeCatalog");
        Check.Equal("正态分布", ToolNames.Of(Tool.NormalDist), file: "ToolNames");

        var uc = ShapePreview.Create(curve[ui]);
        Check.True(uc.Kind == StrokeKind.UnitCircle && uc.PreviewNoAux && uc.Points.Count == 2
                   && !uc.ShowAsymptotes && !uc.FuncShowFormula && !uc.FuncShowInverse && !uc.FocusTriangle,
            "单位圆卡小样：仅主几何极简十字轴 + 圆 + 45° 射线，无辅助 / 无文字", file: "ShapePreview");
        Check.True(uc.MeltToInkParts().Count > 0, "单位圆卡小样可熔墨", file: "ShapePreview");

        var nd = ShapePreview.Create(curve[ni]);
        Check.True(nd.Kind == StrokeKind.NormalDist && nd.PreviewNoAux && nd.ShowAxes && nd.Points.Count == 2
                   && !nd.FocusTriangle && !nd.FuncShowInterval && !nd.FuncShowTangent && !nd.FuncShowFormula,
            "正态分布卡小样：极简淡十字轴 + 钟形曲线，无文字无阴影", file: "ShapePreview");
        Check.Equal("X ~ N(0, 1²)", ElemFuncGeometry.FormatFormula(nd), file: "ShapePreview");
        Check.True(nd.MeltToInkParts().Count > 0, "正态分布卡小样可熔墨", file: "ShapePreview");

        var ucS = MakeUnitCircle(0f, 0f, 100f);
        var ndS = MakeNormal();
        Check.True(UnifiedShapePanel.KindOf(ucS) == PilotKind.UnitCircle
                   && UnifiedShapePanel.KindOf(ndS) == PilotKind.NormalDist,
            "PilotKind 映射", file: "UnitCircleAndNormal");

        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1200f, MaxY = 800f };
        var frame = new RectF { MinX = 320f, MinY = 300f, MaxX = 520f, MaxY = 440f };
        void Expect(string name, PilotKind kind, ContextItemId[] main, ContextItemId[] overflow)
        {
            UnifiedShapePanel.ComputeLayout(L, kind, frame, 1f, vp, 0, false, rotateVisible: true, moreOpen: true);
            Check.True(L.ItemCount == main.Length, $"{name}：主行条目数 {L.ItemCount}", file: "UnitCircleAndNormal");
            for (int i = 0; i < main.Length; i++)
                Check.True(L.Ids[i] == main[i], $"{name}：主行第 {i} 项 {L.Ids[i]}", file: "UnitCircleAndNormal");
            var ov = UnifiedShapePanel.OverflowItemsOf(kind);
            Check.True(ov.Length == overflow.Length, $"{name}：溢出项数 {ov.Length}", file: "UnitCircleAndNormal");
            for (int i = 0; i < overflow.Length; i++)
                Check.True(ov[i] == overflow[i], $"{name}：溢出第 {i} 项 {ov[i]}", file: "UnitCircleAndNormal");
            Check.True(L.MoreCount == overflow.Length && !L.Card.IsEmpty && !L.MorePopup.IsEmpty,
                $"{name}：更多弹层完整可见", file: "UnitCircleAndNormal");
        }
        var ucMain = new[]
        {
            ContextItemId.Collapse, ContextItemId.UnitTrigLines, ContextItemId.UnitUseRadian,
            ContextItemId.MoreMath, ContextItemId.Separator,
            ContextItemId.GenericColor, ContextItemId.GenericCopy, ContextItemId.GenericDelete, ContextItemId.GenericMore,
        };
        var ucOv = new[] { ContextItemId.UnitSpecialAngles, ContextItemId.UnitQuadrantSigns, ContextItemId.UnitCoordLabel };
        var ndMain = new[]
        {
            ContextItemId.Collapse, ContextItemId.Axes, ContextItemId.NormalSigma3,
            ContextItemId.MoreMath, ContextItemId.Separator,
            ContextItemId.GenericColor, ContextItemId.GenericCopy, ContextItemId.GenericDelete, ContextItemId.GenericMore,
        };
        var ndOv = new[]
        {
            ContextItemId.NormalAxis, ContextItemId.NormalInterval, ContextItemId.FuncTangent,
            ContextItemId.FuncFormula, ContextItemId.AxesGrid,
        };
        Expect("单位圆", PilotKind.UnitCircle, ucMain, ucOv);
        Expect("正态分布", PilotKind.NormalDist, ndMain, ndOv);

        Check.True(UnifiedShapePanel.KindOf(ContextItemId.UnitTrigLines) == ContextItemKind.Toggle
                   && UnifiedShapePanel.KindOf(ContextItemId.NormalSigma3) == ContextItemKind.Toggle,
            "新面板条目均为 Toggle", file: "UnitCircleAndNormal");
        Check.True(UnifiedShapePanel.TooltipTitle(ContextItemId.UnitTrigLines) == "三角函数线"
                   && UnifiedShapePanel.TooltipNote(ContextItemId.UnitTrigLines).Length > 0
                   && UnifiedShapePanel.ToggleLabel(ContextItemId.NormalSigma3) == "3σ 区间"
                   && UnifiedShapePanel.ToggleLabel(ucS, ContextItemId.UnitUseRadian) == "弧度/角度"
                   && UnifiedShapePanel.TooltipTitle(ContextItemId.NormalInterval) == "区间概率"
                   && UnifiedShapePanel.TooltipNote(ContextItemId.NormalInterval).Length > 0,
            "新条目悬停提示与标签齐全", file: "UnitCircleAndNormal");
        Check.True(UnifiedShapePanel.IsToggleOn(ucS, ContextItemId.UnitTrigLines)
                   && !UnifiedShapePanel.IsToggleOn(ucS, ContextItemId.UnitSpecialAngles)
                   && UnifiedShapePanel.IsToggleOn(ndS, ContextItemId.Axes)
                   && !UnifiedShapePanel.IsToggleOn(ndS, ContextItemId.NormalSigma3),
            "开关状态映射与默认值一致", file: "UnitCircleAndNormal");
    }

    [UnitTest]
    internal static void NormalDist_Density_Inflection_SigmaPeak_AndErfProbability()
    {
        Check.True(ElemFuncNormal.IsKind(StrokeKind.NormalDist)
                   && ElemFuncGeometry.IsElemFuncKind(StrokeKind.NormalDist)
                   && ElemFuncTangent.Supports(StrokeKind.NormalDist),
            "正态分布接入初等函数 / 切线体系", file: "NormalDist");
        Check.Near(1f, ElemFuncNormal.EffectiveSigma(StrokeKind.NormalDist, float.NaN), 1e-5f, file: "NormalDist");
        Check.Near(0f, ElemFuncNormal.EffectiveMu(StrokeKind.NormalDist, float.NaN), 1e-5f, file: "NormalDist");
        Check.Near(0.4f, ElemFuncNormal.EffectiveSigma(StrokeKind.NormalDist, 0.01f), 1e-5f, file: "NormalDist");
        Check.Near(3f, ElemFuncNormal.EffectiveSigma(StrokeKind.NormalDist, 99f), 1e-5f, file: "NormalDist");
        Check.Near(-8f, ElemFuncNormal.EffectiveMu(StrokeKind.NormalDist, -99f), 1e-5f, file: "NormalDist");
        Check.Near(8f, ElemFuncNormal.EffectiveMu(StrokeKind.NormalDist, 99f), 1e-5f, file: "NormalDist");

        // 标准正态密度 f(0) = 1/√(2π)；f(±1) = 0.2419707。
        Check.Near(0.39894228f, ElemFuncNormal.Density(1f, 0f, 0f), 1e-5f, file: "NormalDist");
        Check.Near(0.24197072f, ElemFuncNormal.Density(1f, 0f, 1f), 1e-5f, file: "NormalDist");
        Check.Near(0.24197072f, ElemFuncNormal.Density(1f, 0f, -1f), 1e-5f, file: "NormalDist");
        // N(2, 0.5²)：峰值在 μ = 2，f(2) = 2 × 0.39894228 = 0.79788456。
        Check.Near(0.79788456f, ElemFuncNormal.Density(0.5f, 2f, 2f), 1e-5f, file: "NormalDist");
        // σ 越小越瘦高：峰值 × σ 守恒。
        Check.Near(0.39894228f, ElemFuncNormal.Density(0.5f, 0f, 0f) * 0.5f, 1e-5f, file: "NormalDist");
        Check.Near(0.39894228f, ElemFuncNormal.Density(3f, 0f, 0f) * 3f, 1e-5f, file: "NormalDist");
        Check.True(ElemFuncNormal.VisualValue(1f, 0f, 0f) > ElemFuncNormal.VisualValue(2f, 0f, 0f),
            "σ 增大峰值视觉高度降低（矮胖）", file: "NormalDist");

        // 拐点在 μ ± σ：导数 f'(μ)=0，f'(μ±σ) 取极值；数值差分验证。
        Check.Near(0f, ElemFuncNormal.Derivative(1f, 0f, 0f), 1e-5f, file: "NormalDist");
        Check.Near(-0.24197072f, ElemFuncNormal.Derivative(1f, 0f, 1f), 1e-5f, file: "NormalDist");
        Check.Near(0.24197072f, ElemFuncNormal.Derivative(1f, 0f, -1f), 1e-5f, file: "NormalDist");
        float peakSlope = ElemFuncNormal.Derivative(1f, 0f, 1f);
        Check.True(MathF.Abs(peakSlope) > MathF.Abs(ElemFuncNormal.Derivative(1f, 0f, 1f - 1e-3f))
                   && MathF.Abs(peakSlope) > MathF.Abs(ElemFuncNormal.Derivative(1f, 0f, 1f + 1e-3f)),
            "|f'(μ±σ)| 在拐点处取极大（二阶导为 0）", file: "NormalDist");
        const float h = 1e-3f;
        float num = (ElemFuncNormal.Density(1f, 0f, 1.2f + h) - ElemFuncNormal.Density(1f, 0f, 1.2f - h)) / (2f * h);
        Check.Near(ElemFuncNormal.Derivative(1f, 0f, 1.2f), num, 1e-4f, file: "NormalDist");

        // Erf 精确积分：±1σ ≈ 0.6827、±2σ ≈ 0.9545、±3σ ≈ 0.9973。
        Check.Near(0.6826895f, ElemFuncNormal.Probability(-1f, 1f, 0f, 1f), 2e-4f, file: "NormalDist");
        Check.Near(0.9544997f, ElemFuncNormal.Probability(-2f, 2f, 0f, 1f), 2e-4f, file: "NormalDist");
        Check.Near(0.9973002f, ElemFuncNormal.Probability(-3f, 3f, 0f, 1f), 2e-4f, file: "NormalDist");
        Check.Near(0.3413447f, ElemFuncNormal.Probability(0f, 1f, 0f, 1f), 2e-4f, file: "NormalDist");
        // 平移 / 缩放不变性：P(μ-σ ≤ X ≤ μ+σ) 与 μ、σ 取值无关。
        Check.Near(0.6826895f, ElemFuncNormal.Probability(1.5f, 2.5f, 2f, 0.5f), 2e-4f, file: "NormalDist");
        Check.Near(0.6826895f, ElemFuncNormal.Probability(-2f, 4f, 1f, 3f), 2e-4f, file: "NormalDist");
        Check.Near(1f, ElemFuncNormal.Probability(-50f, 50f, 0f, 1f), 1e-4f, file: "NormalDist");
        Check.True(Near(ElemFuncNormal.Probability(0f, 2f, 1f, 1f),
                ElemFuncNormal.Probability(-1f, 1f, 0f, 1f), 2e-4f),
            "概率关于 μ 平移不变（[μ-σ, μ+σ] 恒为 0.6827）", file: "NormalDist");
        Check.Equal("68.3%", ElemFuncNormal.FormatSigmaPercent(1), file: "NormalDist");
        Check.Equal("95.4%", ElemFuncNormal.FormatSigmaPercent(2), file: "NormalDist");
        Check.Equal("99.7%", ElemFuncNormal.FormatSigmaPercent(3), file: "NormalDist");
    }

    [UnitTest]
    internal static void NormalDist_Handles_Sampling_Tangent_Interval_AndPersistence()
    {
        var s = MakeNormal();
        Check.True(s.ShowAxes && !s.FocusTriangle && !s.FuncShowAreaRect && !s.FuncShowInterval
                   && !s.FuncShowTangent && !s.FuncShowFormula,
            "正态分布默认开启坐标系、其它辅助关", file: "NormalDist");
        Check.Equal("X ~ N(0, 1²)", ElemFuncGeometry.FormatFormula(s), file: "NormalDist");
        s.FuncParam = 0.5f; s.FuncParamB = 1.5f;
        Check.Equal("X ~ N(1.5, 0.5²)", ElemFuncGeometry.FormatFormula(s), file: "NormalDist");
        s.FuncParam = float.NaN; s.FuncParamB = float.NaN;

        // 峰值 / 右侧拐点手柄位置 = 曲线上的 μ 与 μ+σ（纵轴视觉放大 VisualYScale）。
        var muH = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.NormalDistMu);
        var sigH = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.NormalDistSigma);
        var (uu, vv) = MathOf(s, muH);
        var (su, sv) = MathOf(s, sigH);
        Check.True(Near(uu, 0f, 0.01f) && Near(vv, ElemFuncNormal.VisualValue(1f, 0f, 0f), 0.02f),
            $"μ 手柄位于峰顶 (μ, f(μ)·VisualYScale)，实际 ({uu:F2},{vv:F2})", file: "NormalDist");
        Check.True(Near(su, 1f, 0.01f) && Near(sv, ElemFuncNormal.VisualValue(1f, 0f, 1f), 0.02f),
            $"σ 手柄位于右侧拐点 (μ+σ, f(μ+σ)·VisualYScale)，实际 ({su:F2},{sv:F2})", file: "NormalDist");

        // 拖动反解：μ 吸附 0.5；σ 吸附 0.1 且夹在 [0.4, 3]。
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out _, out _, out _, out _);
        var muLocal = new Vector2(o.X + 1.26f * unit, o.Y);
        Check.Near(1.5f, ElemFuncNormal.MuFromLocal(s, muLocal, true), 1e-4f, file: "NormalDist");
        Check.Near(1.26f, ElemFuncNormal.MuFromLocal(s, muLocal, false), 1e-4f, file: "NormalDist");
        var sigLocal = new Vector2(o.X + 1.06f * unit, o.Y);
        Check.Near(1.1f, ElemFuncNormal.SigmaFromLocal(s, sigLocal, true), 1e-4f, file: "NormalDist");
        Check.Near(1.06f, ElemFuncNormal.SigmaFromLocal(s, sigLocal, false), 1e-4f, file: "NormalDist");
        Check.Near(0.4f, ElemFuncNormal.SigmaFromLocal(s, new Vector2(o.X + 0.1f * unit, o.Y), true),
            1e-4f, file: "NormalDist");
        Check.Near(3f, ElemFuncNormal.SigmaFromLocal(s, new Vector2(o.X + 9f * unit, o.Y), true), 1e-4f,
            file: "NormalDist");

        // 采样：曲线点满足 v = VisualValue(sigma, mu, u)，峰值适中（不趴 x 轴），σ 变大峰变矮。
        var curves = ElemFuncGeometry.MainPolylines(s);
        Check.True(curves.Count == 1 && curves[0].Count >= 32, $"正态采样应为单支，点数 {curves.Count}/{curves[0].Count}",
            file: "NormalDist");
        float maxV = 0f;
        foreach (var p in curves[0])
        {
            var (u, v) = MathOf(s, p);
            maxV = MathF.Max(maxV, v);
            Check.True(Near(v, ElemFuncNormal.VisualValue(1f, 0f, u), 0.03f),
                $"采样点应满足视觉密度 v=VisualValue(u)，u={u:F2} v={v:F3}", file: "NormalDist");
        }
        Check.True(Near(maxV, ElemFuncNormal.VisualValue(1f, 0f, 0f), 0.03f),
            $"峰值 ≈ {ElemFuncNormal.VisualValue(1f, 0f, 0f):F2}（饱满不趴轴），实际 {maxV:F2}", file: "NormalDist");
        var sWide = MakeNormal(2f, 0f);
        float peakWide = 0f;
        foreach (var p in ElemFuncGeometry.MainPolylines(sWide)[0])
            peakWide = MathF.Max(peakWide, MathOf(sWide, p).v);
        Check.True(peakWide < maxV * 0.6f, $"σ=2 峰值（{peakWide:F2}）明显矮于 σ=1（{maxV:F2}）",
            file: "NormalDist");

        // 新建默认视野：横向 ±3.5 格、纵向足够饱满；下视野放宽到 -0.9 格（原 -0.25），
        // 给 3σ 三层跨度指示线与底部 -y 拉轴手柄留出清晰间距。
        var created = new Stroke { Tool = Tool.NormalDist, Kind = StrokeKind.NormalDist, Width = 2f, ShowAxes = true };
        created.AddPoint(100f, 100f, 1f, 0);
        created.SetEnd(500f, 220f);
        ElemFuncNormal.ApplyCreationView(created, keepUnit: false);
        ElemFuncGeometry.LocalFrame4(created, out _, out _, out float cMinU, out float cMaxU,
            out float cMinV, out float cMaxV);
        Check.True(Near(cMinU, -3.5f, 0.01f) && Near(cMaxU, 3.5f, 0.01f)
                   && Near(cMinV, -0.9f, 0.01f) && cMaxV >= 1.75f && cMaxV <= 2.5f,
            $"新建默认视野 x∈[-3.5,3.5], y∈[-0.9,≥1.75]（轴下放宽 0.65 格），实际 [{cMinU:F2},{cMaxU:F2}]×[{cMinV:F2},{cMaxV:F2}]",
            file: "NormalDist");
        // 小图画布：下视野有 64 逻辑像素兜底，保证 3σ 标尺仍放得下。
        var tiny = new Stroke { Tool = Tool.NormalDist, Kind = StrokeKind.NormalDist, Width = 2f, ShowAxes = true };
        tiny.AddPoint(100f, 100f, 1f, 0);
        tiny.SetEnd(120f, 104f);
        ElemFuncNormal.ApplyCreationView(tiny, keepUnit: false);
        ElemFuncGeometry.LocalFrame4(tiny, out _, out float tUnit, out _, out _, out _, out _);
        Check.True(tUnit > 4f && Near(tiny.FuncNegHalfY, ElemFuncNormal.CreationBottomMinPx, 0.01f),
            $"小图下视野兜底 {ElemFuncNormal.CreationBottomMinPx} 逻辑像素（unit={tUnit:F2}, negY={tiny.FuncNegHalfY:F1}）",
            file: "NormalDist");

        // 切线：数学读数 / 导数按标准密度（不是视觉放大）；切线几何落点仍贴合放大后的曲线。
        Check.True(ElemFuncTangent.TryValueAndSlope(s, 0f, out float ty0, out float sl0)
                   && Near(ty0, 0.39894228f, 1e-4f) && Near(sl0, 0f, 1e-4f),
            "正态分布切线读数按标准密度（f(0)=0.39894, k=0）", file: "NormalDist");
        Check.True(ElemFuncTangent.TryValueAndSlope(s, 1f, out float ty1, out float sl1)
                   && Near(ty1, 0.24197072f, 1e-4f) && Near(sl1, -0.24197072f, 1e-4f),
            "σ=1 x=1 拐点切线斜率 = -0.24197", file: "NormalDist");
        Check.Near(1.5f, ElemFuncTangent.PreferredDefaultX0(s), 1e-4f, file: "NormalDist");
        Check.Near(1f, ElemFuncTangent.SnapX(s, 1.05f, -3.5f, 3.5f, -3.5f, 3.5f), 1e-4f, file: "NormalDist");
        s.FuncShowTangent = true;
        s.FuncTangentX = 1f;               // 切点取拐点 x=1，验证切点在视觉放大曲线上
        Check.True(ElemFuncTangent.TryGeometryLocal(s, out bool hasLine, out var tPoint,
                       out var ta, out var tb, out float tx0, out float tSlope) && hasLine,
            "正态分布切线几何有效", file: "NormalDist");
        var (tu, tv) = MathOf(s, tPoint);
        Check.True(Near(tu, 1f, 0.01f) && Near(tv, ElemFuncNormal.VisualValue(1f, 0f, 1f), 0.03f)
                   && Near(tSlope, -0.24197072f, 1e-4f),
            "切线几何切点在视觉放大曲线上，标签斜率仍为数学导数", file: "NormalDist");

        // 区间：默认 [μ-σ, μ+σ]，端点拖动反解 + 精确概率文案。
        ElemFuncInterval.EffectiveInterval(s, out float ix1, out float ix2);
        Check.True(Near(ix1, -1f, 0.01f) && Near(ix2, 1f, 0.01f),
            $"默认区间 [μ-σ, μ+σ]=[-1,1]，实际 [{ix1:F2},{ix2:F2}]", file: "NormalDist");
        float draggedA = ElemFuncInterval.EndpointFromLocal(s, new Vector2(o.X - 1.04f * unit, o.Y),
            isA: true, snap: true);
        Check.Near(-1f, draggedA, 1e-4f, file: "NormalDist");
        s.FuncShowInterval = true;
        s.SetFuncInterval(-1f, 1f);
        Check.Equal("P(-1.00 ≤ X ≤ 1.00) = 0.6827",
            ElemFuncNormal.FormatIntervalProbability(-1f, 1f, 0f, 1f), file: "NormalDist");

        // 手柄：μ / σ + 四轴端（开坐标系）+ 切线 + 区间两端；SelHandle 互译。
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check.True(hn == 9 && hs[0] == ShapeHandle.NormalDistMu && hs[1] == ShapeHandle.NormalDistSigma
                   && hs[2] == ShapeHandle.FuncTangent && hs[3] == ShapeHandle.AxisRight
                   && hs[7] == ShapeHandle.FuncIntervalA && hs[8] == ShapeHandle.FuncIntervalB,
            $"正态分布手柄名单与顺序（{hn} 颗）", file: "NormalDist");
        Check.True(SelectionHandles.HandleOf(s, SelHandle.FuncParam2) == ShapeHandle.NormalDistMu
                   && SelectionHandles.HandleOf(s, SelHandle.FuncParam) == ShapeHandle.NormalDistSigma
                   && SelectionHandles.HandleOf(s, SelHandle.FuncIntervalA) == ShapeHandle.FuncIntervalA,
            "SelHandle → ShapeHandle 互译", file: "NormalDist");

        // 拖 μ / σ / 区间端点 = 一步撤销（SetStrokeGeometryAction 写 FuncParamB / FuncParam / FuncInterval）。
        var doc = new InkDocument();
        doc.AddStroke(s);
        doc.ClearHistory();
        var pts = new[] { new Vector2(s.Points[0].X, s.Points[0].Y), new Vector2(s.Points[1].X, s.Points[1].Y) };
        Check.True(doc.ApplyGeometry(s, pts, null, null, null, null, null, null, 1.5f, null)
                   && doc.UndoDepth == 1 && Near(s.FuncParamB, 1.5f, 1e-4f),
            "拖 μ：FuncParamB 一步撤销写入", file: "EditAction");
        Check.True(doc.Undo() && Near(ElemFuncNormal.EffectiveMu(s), 0f, 1e-4f), "撤销拖 μ 回 0", file: "EditAction");
        Check.True(doc.Redo() && Near(ElemFuncNormal.EffectiveMu(s), 1.5f, 1e-4f), "重做拖 μ 回 1.5", file: "EditAction");
        Check.True(doc.ApplyGeometry(s, pts, null, null, null, 0.5f)
                   && Near(ElemFuncNormal.EffectiveSigma(s), 0.5f, 1e-4f), "拖 σ：FuncParam 一步撤销写入",
            file: "EditAction");
        Check.True(doc.Undo() && Near(ElemFuncNormal.EffectiveSigma(s), 1f, 1e-4f), "撤销拖 σ 回 1", file: "EditAction");
        Check.True(doc.ApplyGeometry(s, pts, null, null, null, 0.8f, null, null, 0.5f, null)
                   && doc.ApplyGeometry(s, pts, null, null, null, null, null, null, null, null,
                       newFuncIntervalA: -0.5f, newFuncIntervalB: 2f)
                   && Near(s.FuncIntervalA, -0.5f, 1e-4f) && Near(s.FuncIntervalB, 2f, 1e-4f),
            "拖区间端点写 FuncIntervalA/B", file: "EditAction");

        // 3σ / 对称轴 / 区间 / 切线 / 解析式 / 网格 + 存档往返 + Clone。
        s.FuncParam = 0.5f; s.FuncParamB = 1.5f;
        s.ShowAsymptotes = false;
        s.FocusTriangle = true;            // 3σ 区间
        s.FuncShowAreaRect = true;         // 对称轴 x=μ
        s.FuncShowFormula = true;          // 解析式
        s.FuncShowTangent = true;
        s.FuncShowInterval = true;
        s.Grid = true;
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.True(BitConverter.ToInt32(blob, 4) == InkSerializer.FormatVersion, "正态分布沿用 v47 字节布局", file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Kind == StrokeKind.NormalDist && nearParams(back)
                   && back.FocusTriangle && back.FuncShowAreaRect && back.FuncShowFormula
                   && back.FuncShowTangent && back.FuncShowInterval && back.Grid
                   && Near(back.FuncIntervalA, -0.5f, 1e-4f) && Near(back.FuncIntervalB, 2f, 1e-4f),
            "正态分布 σ / μ / 开关 / 区间存档往返", file: "InkSerializer");
        var clone = s.Clone();
        Check.True(clone.Kind == StrokeKind.NormalDist && nearParams(clone)
                   && clone.FocusTriangle && clone.FuncShowAreaRect && clone.FuncShowFormula
                   && clone.FuncShowTangent && clone.FuncShowInterval && clone.Grid,
            "Clone 复制正态分布全部字段", file: "NormalDist");

        static bool nearParams(Stroke st)
            => Near(ElemFuncNormal.EffectiveSigma(st), 0.5f, 1e-4f)
               && Near(ElemFuncNormal.EffectiveMu(st), 1.5f, 1e-4f);
    }

    [UnitTest]
    internal static void NormalDist_CreationDrag_MultiFrame_UnitRecalculated_AndPeakFull()
    {
        // 回归：拖动新建正态分布时，第 1 帧只拖了 10px 就把 FuncUnitLocal 锁死成极小值，
        // 后续拖到 350px 仍沿用旧格距，钟形曲线峰值只剩十几像素、贴在 x 轴上。
        var s = new Stroke { Tool = Tool.NormalDist, Kind = StrokeKind.NormalDist, Width = 2f, ShowAxes = true };
        const float ox = 100f, oy = 100f;
        s.AddPoint(ox, oy, 1f, 0);

        // 第 1 帧：拖动 10px（模拟 UpdateShapePreview：先 SetEnd 当前指针，再 ApplyCreationView）。
        s.SetEnd(ox + 10f, oy - 8f);
        ElemFuncNormal.ApplyCreationView(s, keepUnit: false);
        Check.True(s.FuncUnitLocal < 10f, $"首帧短拖只得到小格距（且不锁死），实际 unit={s.FuncUnitLocal:F2}", file: "NormalDist");

        // 第 2 帧：继续拖到 350px 宽（指针纵坐标只拉了 60px，不应影响纵向归一视野）。
        s.SetEnd(ox + 350f, oy - 60f);
        ElemFuncNormal.ApplyCreationView(s, keepUnit: false);

        float expectUnit = 350f / ElemFuncNormal.CreationHalfXUnits;   // = 100px
        Check.Near(expectUnit, s.FuncUnitLocal, 0.01f, file: "NormalDist");
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        Check.Near(-3.5f, minU, 0.01f, file: "NormalDist");
        Check.Near(3.5f, maxU, 0.01f, file: "NormalDist");
        Check.Near(ElemFuncNormal.CreationTopUnits, maxV, 0.01f, file: "NormalDist");
        Check.True(unit > 0f && minV < 0f, "视野归一有效", file: "NormalDist");

        // 曲线峰值像素高度 = 原点到最高采样点；应 ≥100px，且占上半视野约 65%~75%。
        var lines = ElemFuncGeometry.MainPolylines(s);
        Check.True(lines.Count == 1 && lines[0].Count >= 32, $"正态采样应为单支，点数 {lines.Count}/{lines[0].Count}", file: "NormalDist");
        float topY = float.MaxValue;
        foreach (var p in lines[0]) topY = MathF.Min(topY, p.Y);
        float peakPx = o.Y - topY;
        Check.True(peakPx >= 100f, $"拖 350px 后钟形峰值应 ≥100px 饱满不扁，实际 {peakPx:F1}px（unit={unit:F1}）", file: "NormalDist");
        float peakRatio = peakPx / (maxV * unit);
        Check.True(peakRatio >= 0.65f && peakRatio <= 0.75f,
            $"峰值应占上半视野约 65%~75%，实际 {peakRatio * 100f:F1}%", file: "NormalDist");

        // 叠画（keepUnit=true）仍保留参考格距，不被拖拽宽度改掉。
        var overlay = new Stroke { Tool = Tool.NormalDist, Kind = StrokeKind.NormalDist, Width = 2f, ShowAxes = true };
        overlay.AddPoint(ox, oy, 1f, 0);
        overlay.SetFuncUnitLocal(40f);
        overlay.SetEnd(ox + 350f, oy - 60f);
        ElemFuncNormal.ApplyCreationView(overlay, keepUnit: true);
        Check.Near(40f, overlay.FuncUnitLocal, 1e-4f, file: "NormalDist");
    }
}
