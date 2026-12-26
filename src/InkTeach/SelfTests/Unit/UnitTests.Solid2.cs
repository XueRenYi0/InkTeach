// [职责] P1 立体几何纯逻辑回归：阶段 1（9 张卡目录 / 棱数 3..6 / 3 档视角消隐 / 长方体锚点与规整 / 旋转体与球辅助几何）+ 阶段 2（圆锥圆台贴右母线展开与圆心角手柄 / 三棱锥 4 大高考构型、自由四顶点与凸包消隐）。
// [测试] --unittest Solid2

using System.Numerics;
using System.Text;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsSolid2
{
    private static bool Near(float a, float b, float tol) => MathF.Abs(a - b) <= tol;

    private static Stroke MakePrism(StrokeKind kind = StrokeKind.Prism, int sides = 4, float dx = 0f)
    {
        var s = new Stroke
        {
            Tool = kind == StrokeKind.Pyramid ? Tool.Pyramid : kind == StrokeKind.Frustum ? Tool.Frustum : Tool.Prism,
            Kind = kind,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f),
            Width = 4f,
        };
        s.AddPoint(100f, 300f, 1f, 0);
        s.SetPrismBase(100f, 300f, 400f, 420f);
        s.SetPrismApex(250f + dx, 130f);
        s.SetPrismSides(sides);   // 同时写入 Solid2 schema 标记
        return s;
    }

    private static Stroke MakeCuboid(float w = 260f, float h = 160f, float depth = 90f)
    {
        var s = new Stroke
        {
            Tool = Tool.Cuboid, Kind = StrokeKind.Cuboid,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.SetCuboidFront(100f, 100f, 100f + w, 100f + h);
        s.SetCuboidDepth(100f + w, 100f - depth);
        s.SetSolidBodyDiagonal(false);   // 默认关，同时写入 Solid2 schema 标记
        return s;
    }

    private static Stroke MakeRevolution(StrokeKind kind)
    {
        var s = new Stroke
        {
            Tool = kind == StrokeKind.Cylinder ? Tool.Cylinder
                 : kind == StrokeKind.Cone ? Tool.Cone : Tool.ConeFrustum,
            Kind = kind,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(120f, 90f, 1f, 0);
        s.SetSolidBox(120f, 90f, 360f, 330f);
        s.SetSolidHeight(false);         // 默认关 + schema 标记
        return s;
    }

    private static Stroke MakeSphere()
    {
        var s = new Stroke
        {
            Tool = Tool.Sphere, Kind = StrokeKind.Sphere,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.SetSolidBox(100f, 100f, 320f, 320f);
        s.SetSolidSectionCircle(false);
        return s;
    }

    private static string EdgeSignature(List<Stroke.InkPiece> pieces)
    {
        var sb = new StringBuilder();
        foreach (var pc in pieces)
        {
            sb.Append(pc.Pts.Count).Append(':');
            foreach (var p in pc.Pts)
                sb.Append((int)MathF.Round(p.X * 10f)).Append(',').Append((int)MathF.Round(p.Y * 10f)).Append(';');
            sb.Append('|');
        }
        return sb.ToString();
    }

    [UnitTest]
    internal static void Solid2_ShapeCatalog_SolidGridNineCardsAndCleanPreviews()
    {
        Check.Equal(45, ShapeCatalog.All.Length, file: "ShapeCatalog");
        Check.Equal(18, ShapeCatalog.CountFor("common"), file: "ShapeCatalog");
        Check.Equal(18, ShapeCatalog.CountFor("curve"), file: "ShapeCatalog");
        Check.Equal(9, ShapeCatalog.CountFor("solid"), file: "ShapeCatalog");

        var solid = ShapeCatalog.ForCategory("solid");
        var want = new (Tool Tool, string Label, int Variant)[]
        {
            (Tool.SpaceCoordinate, "空间坐标系", 0),
            (Tool.Cuboid, "长方体", 0),
            (Tool.Cylinder, "圆柱", 0),
            (Tool.Cone, "圆锥", 0),
            (Tool.ConeFrustum, "圆台", 0),
            (Tool.Sphere, "球", 0),
            (Tool.Prism, "棱柱", 3),
            (Tool.Pyramid, "棱锥", 3),
            (Tool.Frustum, "棱台", 3),
        };
        Check.Equal(want.Length, solid.Length, file: "ShapeCatalog");
        for (int i = 0; i < want.Length; i++)
        {
            Check.Equal(want[i].Tool, solid[i].Tool, file: "ShapeCatalog");
            Check.Equal(want[i].Label, solid[i].Label, file: "ShapeCatalog");
            Check.Equal(want[i].Variant, solid[i].Variant, file: "ShapeCatalog");
            var pv = ShapePreview.Create(solid[i]);
            Check.True(pv.Kind == global::InkEngine.InkEngine.KindOfShapeTool(solid[i].Tool) && pv.Points.Count > 0,
                $"{want[i].Label}：卡片小样种类正确且有控制点", file: "ShapePreview");
            Check.True(!pv.Solid2Schema && !pv.ShowAsymptotes && !pv.ParabolaShowDefinition
                       && !pv.FuncShowFormula && !pv.FuncShowInverse && pv.TrigPeriods == 1,
                $"{want[i].Label}：卡片小样辅助全关、彻底干净", file: "ShapePreview");
        }
        var cuboidPv = ShapePreview.Create(solid[1]);
        Check.True(cuboidPv.Points.Count == 3 && cuboidPv.Kind == StrokeKind.Cuboid,
            "长方体卡片小样应为标准斜二测 3 控制点", file: "ShapePreview");
        var (cx0, cy0, cx1, cy1) = cuboidPv.CuboidFrontLocal();
        Check.True(Near(cx1 - cx0, cy1 - cy0, 0.5f)
                   && Near(cuboidPv.CuboidDepthLocal(), (cx1 - cx0) * 0.35f, 1.0f),
            "长方体卡片小样接近正方体比例（宽=高，深度≈0.35×宽）", file: "ShapePreview");
        for (int i = 6; i < 9; i++)
            Check.Equal(3, ShapePreview.Create(solid[i]).PrismSidesClamped, file: "ShapePreview");
    }

    [UnitTest]
    internal static void Solid2_PrismSides_SwitchEdgesBoundsAndUndo()
    {
        var doc = new InkDocument();
        foreach (var kind in new[] { StrokeKind.Prism, StrokeKind.Pyramid, StrokeKind.Frustum })
        {
            var s = MakePrism(kind, 4);
            doc.Clear();
            doc.ClearHistory();
            doc.AddStroke(s);
            doc.ClearHistory();

            Check.Equal(4, s.PrismBaseLocal().Length, file: "Solid2");
            var act = new SetConicPropAction(s, SetConicPropAction.Prop.PrismSides, 6);
            Check.True(act.HasChange, "棱数 4→6 应有变更", file: "EditAction");
            act.Redo(doc);
            doc.CommitInteractive(act);
            Check.Equal(6, s.PrismSidesClamped, file: "Solid2");
            Check.Equal(6, s.PrismBaseLocal().Length, file: "Solid2");
            Check.Equal(6, s.PrismTopLocal().Length, file: "Solid2");
            int total = s.PrismFamilyEdges(false).Count + s.PrismFamilyEdges(true).Count;
            int wantTotal = kind == StrokeKind.Pyramid ? 12 : 18;
            Check.Equal(wantTotal, total, file: "Solid2");
            var hits = new List<Stroke>();
            Check.True(doc.QueryGrid(s.PaddedBounds, hits) > 0 && hits.Contains(s),
                $"{kind}：棱数切换后空间索引能在新包围盒查到对象", file: "SpatialGrid");
            Check.True(doc.Undo(), "撤销棱数切换", file: "EditAction");
            Check.Equal(4, s.PrismSidesClamped, file: "Solid2");
            int undoEdges = kind == StrokeKind.Pyramid ? 8 : 12;
            Check.Equal(undoEdges, s.PrismFamilyEdges(false).Count + s.PrismFamilyEdges(true).Count, file: "Solid2");
            Check.True(doc.Redo(), "重做棱数切换", file: "EditAction");
            Check.Equal(6, s.PrismSidesClamped, file: "Solid2");
            doc.Undo();
        }
    }

    [UnitTest]
    internal static void Solid2_PrismViews_ThreePresets_HiddenVisibilityAndUndo()
    {
        var s = MakePrism(StrokeKind.Prism, 4);
        Check.Equal(0, s.SolidViewIndex, file: "Solid2");
        string stdHidden = EdgeSignature(s.PrismFamilyEdges(true));
        string stdVisible = EdgeSignature(s.PrismFamilyEdges(false));
        var bStd = s.PrismBaseLocal();
        int stdHiddenCount = s.PrismFamilyEdges(true).Count;

        var doc = new InkDocument();
        doc.AddStroke(s);
        doc.ClearHistory();

        var actLeft = new SetConicPropAction(s, SetConicPropAction.Prop.SolidView, 2);
        Check.True(actLeft.HasChange, "视角 标准→偏左 应有变更", file: "EditAction");
        actLeft.Redo(doc);
        doc.CommitInteractive(actLeft);
        Check.Equal(1, s.SolidViewIndex, file: "Solid2");
        Check.Equal(2, s.TrigPeriods, file: "Solid2");
        string leftHidden = EdgeSignature(s.PrismFamilyEdges(true));
        var bLeft = s.PrismBaseLocal();
        Check.True(leftHidden != stdHidden, "偏左视角应重算消隐（被挡棱几何不同）", file: "Solid2");
        Check.True(Vector2.Distance(bLeft[0], bStd[0]) > 0.5f, "偏左视角底面顶点位置应变化", file: "Solid2");
        Check.True(s.PrismFamilyEdges(true).Count == 3, "四棱柱偏左仍按通用判据隐藏 3 条棱", file: "Solid2");

        var actRight = new SetConicPropAction(s, SetConicPropAction.Prop.SolidView, 3);
        actRight.Redo(doc);
        doc.CommitInteractive(actRight);
        Check.Equal(2, s.SolidViewIndex, file: "Solid2");
        string rightHidden = EdgeSignature(s.PrismFamilyEdges(true));
        string rightVisible = EdgeSignature(s.PrismFamilyEdges(false));
        Check.True(rightHidden != stdHidden && rightHidden != leftHidden,
            "偏右视角隐藏棱几何应区别于标准与偏左", file: "Solid2");
        Check.True(rightVisible != stdVisible, "偏右视角可见棱几何应随视角变化", file: "Solid2");

        Check.True(doc.Undo(), "撤销视角切换", file: "EditAction");
        Check.Equal(1, s.SolidViewIndex, file: "Solid2");
        Check.True(doc.Undo(), "再次撤销回标准", file: "EditAction");
        Check.Equal(0, s.SolidViewIndex, file: "Solid2");
        Check.True(EdgeSignature(s.PrismFamilyEdges(true)) == stdHidden,
            "撤销回标准视角应恢复原消隐几何", file: "Solid2");
        Check.Equal(stdHiddenCount, s.PrismFamilyEdges(true).Count, file: "Solid2");
    }

    [UnitTest]
    internal static void Solid2_Cuboid_Anchors_Regularize_Geometry()
    {
        var s = MakeCuboid(260f, 160f, 90f);
        var anchors = new List<(Vector2 Pos, ShapeAnchorKind Kind)>();
        ShapeAnchorSnap.CollectAnchors(s, anchors);
        int nVertex = anchors.FindAll(a => a.Kind == ShapeAnchorKind.Vertex).Count;
        int nMid = anchors.FindAll(a => a.Kind == ShapeAnchorKind.Midpoint).Count;
        int nCenter = anchors.FindAll(a => a.Kind == ShapeAnchorKind.Center).Count;
        Check.Equal(8, nVertex, file: "ShapeAnchorSnap");
        Check.Equal(12, nMid, file: "ShapeAnchorSnap");
        Check.Equal(1, nCenter, file: "ShapeAnchorSnap");

        var verts = s.CuboidVerticesLocal();
        var mids = s.CuboidEdgeMidpointsLocal();
        Check.Equal(8, verts.Length, file: "Solid2");
        Check.Equal(12, mids.Length, file: "Solid2");
        var bc = s.CuboidBodyCenterLocal();
        Check.True(Near(bc.X, 100f + 130f + 45f, 0.01f) && Near(bc.Y, 100f + 80f - 45f, 0.01f),
            "体心应为前后两面中心的连线中点", file: "Solid2");

        var bodyDiag = s.CuboidBodyDiagonalsLocal();
        Check.Equal(2, bodyDiag.Length, file: "Solid2");
        foreach (var (a, b) in bodyDiag)
        {
            Check.True(Vector2.Distance((a + b) * 0.5f, bc) < 0.01f, "体对角线应过体心", file: "Solid2");
            Check.True(Array.Exists(verts, v => Vector2.Distance(v, a) < 0.01f)
                       && Array.Exists(verts, v => Vector2.Distance(v, b) < 0.01f),
                "体对角线端点应为长方体顶点", file: "Solid2");
        }
        Check.Equal(2, s.CuboidFaceDiagonalsLocal().Length, file: "Solid2");

        var (cc, cr) = s.CuboidCircumsphereLocal();
        Check.True(Vector2.Distance(cc, bc) < 0.01f, "外接球球心=体心", file: "Solid2");
        float maxD = 0f;
        foreach (var v in verts) maxD = MathF.Max(maxD, Vector2.Distance(cc, v));
        Check.True(cr > 0f && Near(cr, maxD, 0.01f), "外接球半径=体心到最远顶点距离", file: "Solid2");

        var doc = new InkDocument();
        doc.AddStroke(s);
        doc.ClearHistory();
        var reg = new SetCuboidRegularizeAction(s);
        Check.True(reg.HasChange, "非正方体应有规整变更", file: "EditAction");
        reg.Redo(doc);
        doc.CommitInteractive(reg);
        var (x0, y0, x1, y1) = s.CuboidFrontLocal();
        float w = x1 - x0, h = y1 - y0, d = s.CuboidDepthLocal();
        Check.True(Near(w, 260f, 0.01f) && Near(w, h, 0.01f) && Near(d, w * Stroke.CuboidCubeDepthRatio, 0.01f),
            $"正方体规整：宽 {w:F1} 高 {h:F1} 深度 {d:F1}（期望 宽=高，深度=0.35×宽）", file: "Solid2");
        Check.True(!new SetCuboidRegularizeAction(s).HasChange, "已规整的正方体再规整应无变更", file: "EditAction");
        Check.True(doc.Undo(), "撤销正方体规整", file: "EditAction");
        var (_, uy0, _, uy1) = s.CuboidFrontLocal();
        Check.True(Near(uy1 - uy0, 160f, 0.01f) && Near(s.CuboidDepthLocal(), 90f, 0.01f),
            "撤销后恢复原高 160 / 深度 90", file: "Solid2");
        Check.True(doc.Redo(), "重做正方体规整", file: "EditAction");
        Check.True(Near(s.CuboidDepthLocal(), 260f * Stroke.CuboidCubeDepthRatio, 0.01f),
            "重做后深度恢复为 0.35×宽", file: "Solid2");
    }

    [UnitTest]
    internal static void Solid2_Revolution_HeightAxialSection_Circumsphere()
    {
        var cases = new (StrokeKind Kind, int AxialVerts)[]
        {
            (StrokeKind.Cylinder, 4), (StrokeKind.Cone, 3), (StrokeKind.ConeFrustum, 4),
        };
        foreach (var (kind, axialVerts) in cases)
        {
            var s = MakeRevolution(kind);
            var (top, bottom) = s.SolidHeightAxisLocal();
            var (bc, rim) = s.SolidBaseRadiusLocal();
            Check.True(Vector2.Distance(bottom, bc) < 0.01f, $"{kind}：高线底端=底面圆心", file: "Solid2");
            Check.True(Vector2.Distance(top, bottom) > 1f, $"{kind}：高线长度应大于 0", file: "Solid2");
            Check.True(Near(bottom.X, top.X, 0.01f) || kind == StrokeKind.Cone,
                $"{kind}：直旋转体高线竖直（圆锥顶点在轴线上）", file: "Solid2");
            Check.True(rim.X > bc.X && Near(rim.Y, bc.Y, 0.01f), $"{kind}：底面半径水平向右", file: "Solid2");

            var poly = s.SolidAxialSectionPolygonLocal();
            Check.Equal(axialVerts, poly.Length, file: "Solid2");
            float area = 0f;
            for (int i = 0; i < poly.Length; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Length];
                area += a.X * b.Y - b.X * a.Y;
            }
            Check.True(MathF.Abs(area) > 1f, $"{kind}：轴截面多边形面积应大于 0", file: "Solid2");

            var (cc, cr) = s.RevolutionCircumsphereLocal();
            Check.True(float.IsFinite(cc.X) && float.IsFinite(cc.Y) && cr > 1f,
                $"{kind}：外接球心 / 半径应有限且大于 0", file: "Solid2");
            var (cx, topCy, botCy, rx, ry) = s.SolidEllipsesLocal();
            float maxPtD = 0f;
            foreach (var p in Solid2Math.EllipsePoints(new Vector2(cx, botCy), rx, ry, 24))
                maxPtD = MathF.Max(maxPtD, Vector2.Distance(p, cc));
            Check.True(maxPtD <= cr + 0.3f,
                $"{kind}：外接圆应包住底面轮廓点（cr={cr:F2} 最远点={maxPtD:F2}）",
                file: "Solid2");
            if (kind == StrokeKind.Cone)
                Check.True(Vector2.Distance(s.ConeApexLocal(), cc) <= cr + 0.3f,
                    "圆锥外接圆应包住顶点", file: "Solid2");
        }
    }

    [UnitTest]
    internal static void Solid2_Sphere_SectionCircle_Math()
    {
        var s = MakeSphere();
        var (o, R) = s.SphereLocal();
        var (so, o1, sR, d, r) = s.SphereSectionLocal();
        Check.True(Vector2.Distance(so, o) < 0.01f && Near(sR, R, 0.001f), "截面圆应以球心 O 与 R 为基准", file: "Solid2");
        Check.True(o1.Y < o.Y && Near(o1.X, o.X, 0.001f) && Near(o.Y - o1.Y, d, 0.001f),
            "截面圆心 O₁ 在球心正上方距离 d", file: "Solid2");
        Check.True(Near(r, MathF.Sqrt(R * R - d * d), 0.001f) && Near(r * r + d * d, R * R, 0.001f),
            "R² = r² + d² 应严格成立", file: "Solid2");
        var p = new Vector2(o1.X + r, o1.Y);
        Check.True(Near(Vector2.Distance(o, p), R, 0.001f), "OP = R（截面右端点恰在球轮廓圆上）", file: "Solid2");
        Check.True(Near(Vector2.Distance(o1, p), r, 0.001f), "O₁P = r", file: "Solid2");
        var v1 = o - o1;
        var v2 = p - o1;
        Check.True(MathF.Abs(v1.X * v2.X + v1.Y * v2.Y) < 1e-3f, "d ⊥ r（右侧直角符成立）", file: "Solid2");

        Check.True(s.Solid2AuxBoundsLocal().IsEmpty, "截面圆关闭时辅助外接为空", file: "Solid2");
        s.SetSolidSectionCircle(true);
        var aux = s.Solid2AuxBoundsLocal();
        Check.True(!aux.IsEmpty && aux.Contains(o1.X, o1.Y) && aux.Contains(p.X, p.Y),
            "截面圆开启后辅助外接覆盖 O₁ 与截面右端点", file: "Solid2");
        Check.True(s.PaddedBounds.Contains(o1.X, o1.Y), "PaddedBounds 应纳入已开启的球截面辅助范围", file: "Solid2");
    }

    [UnitTest]
    internal static void Solid2_Persistence_RoundTrip_LegacyNormalization_Clone_AndToggles()
    {
        var s = MakePrism(StrokeKind.Prism, 4);
        s.SetSolidHeight(true);
        s.SetSolidBaseDiag(true);
        s.SetSolidCircumsphere(true);
        s.SetSolidViewIndex(2);
        Check.True(s.Solid2Schema && s.ShowAsymptotes && s.ParabolaShowDefinition && s.FuncShowFormula,
            "立体辅助开关应映射到复用持久位且写入 schema 标记", file: "Solid2");

        var clone = s.Clone();
        Check.True(clone.Solid2Schema && clone.SolidHeightOn && clone.SolidBaseDiagOn
                   && clone.SolidCircumsphereOn && clone.SolidViewIndex == 2 && clone.PrismSidesClamped == 4,
            "Clone 应复制立体辅助全部复用位", file: "Solid2");

        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.True(BitConverter.ToInt32(blob, 4) == InkSerializer.FormatVersion, "沿用 v47 字节布局，不升版本", file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Solid2Schema && back.SolidHeightOn && back.SolidBaseDiagOn
                   && back.SolidCircumsphereOn && back.SolidViewIndex == 2 && back.PrismSidesClamped == 4,
            "立体辅助开关 / 视角应随既有字段完整往返", file: "InkSerializer");

        // 旧立体存档：schema 标记 false，raw 字段原样保留（往返无损），但新辅助语义 / 外接范围一律视为关闭。
        var legacy = MakePrism(StrokeKind.Prism, 5);
        legacy.FuncShowAreaRect = false;
        legacy.ShowAsymptotes = true;
        legacy.ParabolaShowDefinition = true;
        legacy.FuncShowFormula = true;
        legacy.FuncShowInverse = true;
        legacy.TrigPeriods = 3;
        byte[] oldBlob = InkSerializer.SaveStrokes(new[] { legacy });
        var oldBack = InkSerializer.LoadStrokes(oldBlob, out _)[0];
        Check.True(!oldBack.Solid2Schema && oldBack.ShowAsymptotes && oldBack.ParabolaShowDefinition
                   && oldBack.FuncShowFormula && oldBack.FuncShowInverse && oldBack.TrigPeriods == 3
                   && oldBack.PrismSidesClamped == 5,
            "旧 .inkb 立体：raw 历史字段原样可读（不丢字节语义）、棱数保留", file: "InkSerializer");
        Check.True(oldBack.Solid2AuxBoundsLocal().IsEmpty
                   && !UnifiedShapePanel.IsToggleOn(oldBack, ContextItemId.SolidHeight)
                   && !UnifiedShapePanel.IsToggleOn(oldBack, ContextItemId.SolidLateralNet)
                   && UnifiedShapePanel.IsToggleOn(oldBack, ContextItemId.SolidViewStandard),
            "旧 .inkb 立体：无 schema 标记 → 默认干净（辅助全关、视角标准、不产生外接范围）", file: "Solid2");
        var legacyDoc = new InkDocument();
        legacyDoc.AddStroke(oldBack);
        legacyDoc.ClearHistory();
        var cleanAct = new SetConicPropAction(oldBack, SetConicPropAction.Prop.ShowAsymptotes, true);
        Check.True(cleanAct.HasChange, "旧立体首次点开高线应视为关→开的有效变更", file: "EditAction");
        cleanAct.Redo(legacyDoc);
        legacyDoc.CommitInteractive(cleanAct);
        Check.True(oldBack.Solid2Schema && oldBack.ShowAsymptotes
                   && !oldBack.ParabolaShowDefinition && !oldBack.FuncShowFormula
                   && !oldBack.FuncShowInverse && oldBack.TrigPeriods == 1,
            "旧立体首次编辑：噪音位归零 + 打上 schema 标记 + 只保留本次点开的辅助", file: "Solid2");
        Check.True(!oldBack.Solid2AuxBoundsLocal().IsEmpty, "旧立体首次编辑后辅助范围生效", file: "Solid2");

        // 开关一步撤销 / 重做（SetConicPropAction 复用）。
        var doc = new InkDocument();
        var p = MakePrism(StrokeKind.Prism, 4);
        doc.AddStroke(p);
        doc.ClearHistory();
        var actH = new SetConicPropAction(p, SetConicPropAction.Prop.ShowAsymptotes, true);
        Check.True(actH.HasChange, "高线默认关 → 开应有变更", file: "EditAction");
        actH.Redo(doc);
        doc.CommitInteractive(actH);
        Check.True(p.SolidHeightOn && doc.UndoDepth == 1, "高线开关一步撤销入栈", file: "Solid2");
        var hits = new List<Stroke>();
        Check.True(doc.QueryGrid(p.PaddedBounds, hits) > 0, "辅助开关变更后空间索引保持有效", file: "SpatialGrid");
        Check.True(doc.Undo() && !p.SolidHeightOn, "撤销高线回关", file: "EditAction");
        Check.True(doc.Redo() && p.SolidHeightOn, "重做高线回开", file: "EditAction");
    }

    [UnitTest]
    internal static void Solid2_UnifiedPanel_LayoutAndOverflow()
    {
        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1100f, MaxY = 800f };
        var frame = new RectF { MinX = 300f, MinY = 300f, MaxX = 500f, MaxY = 420f };

        void Expect(string name, PilotKind kind, ContextItemId[] ids, ContextItemId[] overflow)
        {
            UnifiedShapePanel.ComputeLayout(L, kind, frame, 1f, vp, 0, false, true);
            Check.True(ids.Length == L.ItemCount, $"{name}：主行条目数", file: "Solid2");
            for (int i = 0; i < ids.Length; i++)
                Check.True(ids[i] == L.Ids[i], $"{name}：主行第 {i} 项", file: "Solid2");
            static bool Overlap(in RectF a, in RectF b)
                => !(a.MaxX <= b.MinX || a.MinX >= b.MaxX || a.MaxY <= b.MinY || a.MinY >= b.MaxY);
            Check.True(!L.Card.IsEmpty && !Overlap(L.Card, frame)
                       && L.Card.MinX >= vp.MinX && L.Card.MaxX <= vp.MaxX
                       && L.Card.MinY >= vp.MinY && L.Card.MaxY <= vp.MaxY,
                $"{name}：卡片在可见区内且不压住选区", file: "Solid2");
            var ov = UnifiedShapePanel.OverflowItemsOf(kind);
            Check.True(overflow.Length == ov.Length, $"{name}：溢出项数", file: "Solid2");
            for (int i = 0; i < overflow.Length; i++)
                Check.True(overflow[i] == ov[i], $"{name}：溢出第 {i} 项", file: "Solid2");
        }

        Expect("棱柱", PilotKind.SolidPrism, new[]
        {
            ContextItemId.Collapse, ContextItemId.SolidPrismSides, ContextItemId.SolidHeight,
            ContextItemId.MoreMath, ContextItemId.Separator,
            ContextItemId.GenericColor, ContextItemId.GenericCopy, ContextItemId.GenericDelete, ContextItemId.GenericMore,
        }, new[]
        {
            ContextItemId.SolidBaseDiag, ContextItemId.SolidCircumsphere,
            ContextItemId.SolidViewStandard, ContextItemId.SolidViewLeft, ContextItemId.SolidViewRight,
            ContextItemId.VertexLabels,
        });

        Expect("长方体", PilotKind.SolidCuboid, new[]
        {
            ContextItemId.Collapse, ContextItemId.SolidCuboidRegularize, ContextItemId.SolidBodyDiagonal,
            ContextItemId.MoreMath, ContextItemId.Separator,
            ContextItemId.GenericColor, ContextItemId.GenericCopy, ContextItemId.GenericDelete, ContextItemId.GenericMore,
        }, new[]
        {
            ContextItemId.SolidFaceDiagonal, ContextItemId.SolidCircumsphere, ContextItemId.SolidEdgeMidpoints,
            ContextItemId.VertexLabels,
        });

        Expect("旋转体", PilotKind.SolidRevolution, new[]
        {
            ContextItemId.Collapse, ContextItemId.SolidHeight, ContextItemId.SolidAxialSection,
            ContextItemId.MoreMath, ContextItemId.Separator,
            ContextItemId.GenericColor, ContextItemId.GenericCopy, ContextItemId.GenericDelete, ContextItemId.GenericMore,
        }, new[]
        {
            ContextItemId.SolidCircumsphere,
            ContextItemId.SolidLateralNet,
        });

        Expect("球", PilotKind.SolidSphere, new[]
        {
            ContextItemId.Collapse, ContextItemId.SolidSectionCircle, ContextItemId.MoreMath,
            ContextItemId.Separator,
            ContextItemId.GenericColor, ContextItemId.GenericCopy, ContextItemId.GenericDelete, ContextItemId.GenericMore,
        }, new[] { ContextItemId.VertexLabels });

        Check.Equal(4, UnifiedShapePanel.DropdownOptionCount(PilotKind.SolidPrism), file: "Solid2");
        Check.Equal(ContextItemId.SolidPrismSides, UnifiedShapePanel.DropdownItemFor(PilotKind.SolidPrism), file: "Solid2");
        Check.Equal("3 条棱", UnifiedShapePanel.DropdownOptionLabel(PilotKind.SolidPrism, 0), file: "Solid2");
        Check.Equal("6 条棱", UnifiedShapePanel.DropdownOptionLabel(PilotKind.SolidPrism, 3), file: "Solid2");
        var s = MakePrism(StrokeKind.Prism, 4);
        Check.Equal(1, UnifiedShapePanel.DropdownOpenIndex(s, ContextItemId.SolidPrismSides), file: "Solid2");

        foreach (var id in new[]
        {
            ContextItemId.SolidPrismSides, ContextItemId.SolidHeight, ContextItemId.SolidBaseDiag,
            ContextItemId.SolidCircumsphere, ContextItemId.SolidCuboidRegularize, ContextItemId.SolidBodyDiagonal,
            ContextItemId.SolidFaceDiagonal, ContextItemId.SolidEdgeMidpoints, ContextItemId.SolidAxialSection,
            ContextItemId.SolidSectionCircle, ContextItemId.SolidViewStandard, ContextItemId.SolidViewLeft,
            ContextItemId.SolidViewRight, ContextItemId.SolidLateralNet,
        })
            Check.True(UnifiedShapePanel.TooltipTitle(id).Length > 0 && UnifiedShapePanel.TooltipNote(id).Length > 0,
                $"立体面板条目 {id} 应有悬停提示标题与说明", file: "Tooltip");
    }

    [UnitTest]
    internal static void Solid2_Circumsphere_Equator_AndBoundsCoverage()
    {
        // 长方体：赤道椭圆参数 + 半径锚点 + 辅助外接 / 面板让位完整覆盖外接球。
        var cub = MakeCuboid(260f, 160f, 90f);
        cub.SetSolidCircumsphere(true);
        var (cc, cr) = cub.CuboidCircumsphereLocal();
        var (eqRx, eqRy) = Stroke.SolidCircumsphereEquatorRadii(cr);
        Check.True(Near(eqRx, cr, 1e-4f) && Near(eqRy, MathF.Max(0.5f, cr * Stroke.SolidEllipseRatio), 1e-4f)
                   && eqRy < eqRx,
            "外接球赤道椭圆 rx = R、ry = R×SolidEllipseRatio（与球工具同一俯角）", file: "Solid2");

        var cubAnchor = cub.SolidCircumsphereRadiusAnchorLocal();
        var cubVerts = cub.CuboidVerticesLocal();
        float cubMaxD = 0f;
        foreach (var v in cubVerts) cubMaxD = MathF.Max(cubMaxD, Vector2.Distance(v, cc));
        Check.True(Near(cubMaxD, cr, 0.01f) && Array.Exists(cubVerts, v => Vector2.Distance(v, cubAnchor) < 0.01f)
                   && Near(Vector2.Distance(cubAnchor, cc), cr, 0.05f),
            "长方体：外接球半径包住全部顶点，半径锚点取最远顶点", file: "Solid2");
        var cubAux = cub.Solid2AuxBoundsLocal();
        Check.True(cubAux.Contains(cc.X - cr, cc.Y) && cubAux.Contains(cc.X + cr, cc.Y)
                   && cubAux.Contains(cc.X, cc.Y - cr) && cubAux.Contains(cc.X, cc.Y + cr),
            "长方体：辅助外接完整覆盖外接球四向极值", file: "Solid2");
        var frame = new RectF { MinX = 100f, MinY = 100f, MaxX = 500f, MaxY = 400f };
        var keep = InkEngine.InkEngine.UnifiedPanelKeepOut(cub, frame);
        Check.True(keep.Contains(cc.X - cr, cc.Y + cr) && keep.Contains(cc.X + cr, cc.Y - cr)
                   && cub.PaddedBounds.Contains(cc.X + cr, cc.Y),
            "多面体：UnifiedPanelKeepOut / PaddedBounds 覆盖完整外接球", file: "Solid2");

        // 棱柱 / 棱锥 / 棱台：全部顶点精确落在球内，锚点为最远顶点。
        foreach (var kind in new[] { StrokeKind.Prism, StrokeKind.Pyramid, StrokeKind.Frustum })
            for (int sides = Stroke.MinPrismSides; sides <= Stroke.MaxPrismSides; sides++)
            {
                var s = MakePrism(kind, sides);
                s.SetSolidCircumsphere(true);
                var (c, r) = s.PrismCircumsphereLocal();
                float maxD = 0f;
                foreach (var v in s.PrismBaseLocal()) maxD = MathF.Max(maxD, Vector2.Distance(v, c));
                if (s.Points.Count >= 3)
                    foreach (var v in s.PrismTopLocal()) maxD = MathF.Max(maxD, Vector2.Distance(v, c));
                var anchor = s.SolidCircumsphereRadiusAnchorLocal();
                Check.True(maxD <= r + 0.01f && Near(maxD, r, 0.01f)
                           && Near(Vector2.Distance(anchor, c), maxD, 0.02f),
                    $"{kind}·{sides}边：外接球精确包住全部顶点，锚点为最远顶点", file: "Solid2");
            }

        // 旋转体：上下底完整椭圆边缘全部落在球内；外接范围覆盖整圆。
        foreach (var kind in new[] { StrokeKind.Cylinder, StrokeKind.Cone, StrokeKind.ConeFrustum })
        {
            var s = MakeRevolution(kind);
            s.SetSolidCircumsphere(true);
            var (c, r) = s.RevolutionCircumsphereLocal();
            var (cx, topCy, botCy, rx, ry) = s.SolidEllipsesLocal();
            float maxD = 0f;
            void SampleEllipse(Vector2 ec, float erx, float ery, int start = 0, int count = 360)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = (start + i) * MathF.Tau / 360f;
                    var p = new Vector2(ec.X + erx * MathF.Cos(a), ec.Y + ery * MathF.Sin(a));
                    maxD = MathF.Max(maxD, Vector2.Distance(p, c));
                }
            }
            SampleEllipse(new Vector2(cx, botCy), rx, ry);
            if (kind == StrokeKind.Cone)
            {
                maxD = MathF.Max(maxD, Vector2.Distance(s.ConeApexLocal(), c));
            }
            else if (kind == StrokeKind.ConeFrustum)
            {
                var (tc, trx, try_) = s.ConeFrustumTopLocal();
                SampleEllipse(tc, trx, try_);
            }
            else
            {
                SampleEllipse(new Vector2(cx, topCy), rx, ry);
            }
            Check.True(maxD <= r + 0.02f, $"{kind}：外接球精确包住上下底连续椭圆边缘（max={maxD:F2} R={r:F2}）", file: "Solid2");
            var anchor = s.SolidCircumsphereRadiusAnchorLocal();
            Check.True(Vector2.Distance(anchor, c) <= r + 0.02f && Near(Vector2.Distance(anchor, c), r, 0.05f),
                $"{kind}：半径示意锚点落在最远可见轮廓上", file: "Solid2");
            var aux = s.Solid2AuxBoundsLocal();
            Check.True(aux.Contains(c.X - r, c.Y) && aux.Contains(c.X + r, c.Y)
                       && aux.Contains(c.X, c.Y - r) && aux.Contains(c.X, c.Y + r),
                $"{kind}：辅助外接覆盖旋转体外接球", file: "Solid2");
        }
    }

    [UnitTest]
    internal static void Solid2_LateralNet_Formulas_BoundsPersistenceAndUndo()
    {
        // 圆柱：矩形展开 = 贴右母线（左边界 = cx+r，与圆锥/圆台同一口径）× 母线等高对齐 × min(2πr, 3.8r)。
        var cyl = MakeRevolution(StrokeKind.Cylinder);
        var (cylCx, cylTop, cylBot, cylR, _) = cyl.SolidEllipsesLocal();
        float cylH = cylBot - cylTop;
        var net = cyl.SolidLateralNetLocal();
        Check.True(net.Visible && net.Kind == StrokeKind.Cylinder, "圆柱应有矩形侧面展开模型", file: "Solid2");
        Check.True(Near(net.Rect.MinY, cylTop, 0.01f) && Near(net.Rect.MaxY, cylBot, 0.01f)
                   && Near(net.Rect.MaxY - net.Rect.MinY, cylH, 0.01f),
            "圆柱展开矩形上下边与右母线顶部/底部严格等高对齐（高 = h）", file: "Solid2");
        float wantW = MathF.Min(2f * MathF.PI * cylR, cylR * Stroke.SolidLateralNetWidthFactor);
        Check.True(Near(net.Rect.MaxX - net.Rect.MinX, wantW, 0.01f)
                   && net.Rect.MaxX - net.Rect.MinX > 2f * cylR,
            "圆柱展开矩形宽 = min(2πr, 3.8r)，明显宽于直径", file: "Solid2");
        Check.True(Near(net.Rect.MinX, cylCx + cylR, 0.01f),
            "圆柱展开矩形左侧边紧贴右侧母线（leftX = cx + rx，无空白间距）", file: "Solid2");
        Check.True(Near(net.BaseArcLength, 2f * MathF.PI * cylR, 0.01f) && Near(net.Slant, cylH, 0.01f),
            "圆柱标注长度：底边 2πr、右侧母线 l = h", file: "Solid2");
        cyl.SetSolidLateralNet(true);
        var cylAux = cyl.Solid2AuxBoundsLocal();
        Check.True(!cylAux.IsEmpty
                   && cylAux.Contains(net.Rect.MinX, net.Rect.MinY)
                   && cylAux.Contains(net.Rect.MinX, net.Rect.MaxY)
                   && cylAux.Contains(net.Rect.MaxX, net.Rect.MinY)
                   && cylAux.Contains(net.Rect.MaxX, net.Rect.MaxY),
            "圆柱侧面展开图纳入辅助外接（贴右母线后不裁剪矩形四角）", file: "Solid2");
        cyl.SetSolidLateralNet(false);

        // 圆锥：扇形顶点 = 圆锥顶点，起始半径边紧贴（重合）右母线，向右张开 θ = clamp(2πr/l)。
        var cone = MakeRevolution(StrokeKind.Cone);
        var (coneCx, _, coneBot, coneR, _) = cone.SolidEllipsesLocal();
        var coneApex = cone.ConeApexLocal();
        float coneH = coneBot - coneApex.Y;
        float coneL = MathF.Sqrt(coneR * coneR + coneH * coneH);
        float coneTheta = Math.Clamp(2f * MathF.PI * coneR / coneL, 0.35f, 2f * MathF.PI - 0.15f);
        float coneSeam = MathF.Atan2(coneBot - coneApex.Y, coneCx + coneR - coneApex.X);
        var cnet = cone.SolidLateralNetLocal();
        Check.True(cnet.Visible && cnet.Kind == StrokeKind.Cone, "圆锥应有扇形侧面展开模型", file: "Solid2");
        Check.True(Vector2.Distance(cnet.Apex, coneApex) < 0.01f,
            "圆锥展开扇形顶点应与圆锥顶点对齐", file: "Solid2");
        Check.True(Near(cnet.OuterRadius, coneL, 0.01f) && Near(cnet.Slant, coneL, 0.01f)
                   && cnet.InnerRadius == 0f,
            "圆锥扇形半径 = 真实母线 l = √(r²+h²)", file: "Solid2");
        Check.True(Near(cnet.Theta, coneTheta, 1e-4f),
            $"圆锥扇形圆心角 θ = 2πr / l = {coneTheta:F4} rad", file: "Solid2");
        Check.True(Near(cnet.StartAngle, coneSeam, 1e-4f) && Near(cnet.EndAngle, coneSeam - cnet.Theta, 1e-4f),
            "圆锥展开扇形起始半径边紧贴右母线、向右张开圆心角 θ", file: "Solid2");
        var coneSeamEnd = cnet.Apex + new Vector2(MathF.Cos(cnet.StartAngle), MathF.Sin(cnet.StartAngle)) * cnet.OuterRadius;
        Check.True(Vector2.Distance(coneSeamEnd, new Vector2(coneCx + coneR, coneBot)) < 0.05f,
            "展开扇形起始半径外端点与圆锥下底右端（右母线下端）重合", file: "Solid2");
        Check.True(Near(cnet.BaseArcLength, 2f * MathF.PI * coneR, 0.01f), "圆锥弧长标注 2πr", file: "Solid2");
        Check.True(cnet.Bounds.Inflate(0.1f).Contains(cnet.Apex.X, cnet.Apex.Y)
                   && cnet.Bounds.Inflate(0.1f).Contains(coneSeamEnd.X, coneSeamEnd.Y),
            "扇形包围盒覆盖顶点与起始母线段", file: "Solid2");

        // 变高变瘦：扇形张角随立体尺寸实时联动。
        var slim = new Stroke
        {
            Tool = Tool.Cone, Kind = StrokeKind.Cone,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        slim.AddPoint(120f, 90f, 1f, 0);
        slim.SetSolidBox(120f, 90f, 240f, 470f);
        slim.SetSolidHeight(false);
        var (_, _, slimBot, slimR, _) = slim.SolidEllipsesLocal();
        float slimH = slimBot - slim.ConeApexLocal().Y;
        float slimL = MathF.Sqrt(slimR * slimR + slimH * slimH);
        float slimTheta = Math.Clamp(2f * MathF.PI * slimR / slimL, 0.35f, 2f * MathF.PI - 0.15f);
        var slimNet = slim.SolidLateralNetLocal();
        Check.True(Near(slimNet.OuterRadius, slimL, 0.01f) && Near(slimNet.Theta, slimTheta, 1e-4f)
                   && MathF.Abs(slimNet.Theta - cnet.Theta) > 0.05f,
            "圆锥变高变瘦：母线 l 与张角 θ = 2πr/l 随尺寸实时更新", file: "Solid2");

        // 圆台：扇环圆心 = 右母线向上延长线与轴线交点（还原圆锥顶点）；
        // 外弧起点贴下底右端、内弧起点贴上底右端，内外半径严格按 L₂/L₁（不缩放）。
        var fr = MakeRevolution(StrokeKind.ConeFrustum);
        var (frCx, _, frBot, frR, _) = fr.SolidEllipsesLocal();
        var (frTop, frTopR, _) = fr.ConeFrustumTopLocal();
        float frH = frBot - frTop.Y;
        float frR2 = frR;
        float frR1 = frTopR;
        float frL = MathF.Sqrt((frR2 - frR1) * (frR2 - frR1) + frH * frH);
        float rawL2 = frL * frR2 / (frR2 - frR1);
        float rawL1 = frL * frR1 / (frR2 - frR1);
        float frTheta = Math.Clamp(2f * MathF.PI * frR2 / rawL2, 0.35f, 2f * MathF.PI - 0.15f);
        float wantApexY = frBot - frH * frR2 / (frR2 - frR1);
        float frSeam = MathF.Atan2(frH * frR2 / (frR2 - frR1), frR2);
        var fnet = fr.SolidLateralNetLocal();
        Check.True(fnet.Visible && fnet.Kind == StrokeKind.ConeFrustum, "圆台应有扇环侧面展开模型", file: "Solid2");
        Check.True(Near(fnet.Theta, frTheta, 1e-4f),
            $"圆台扇环张角 θ = clamp(2πR / L₂) = {frTheta:F4} rad", file: "Solid2");
        Check.True(Near(fnet.OuterRadius, rawL2, 0.02f)
                   && Near(fnet.InnerRadius, rawL1, 0.02f)
                   && Near(fnet.OuterRadius / fnet.InnerRadius, frR2 / frR1, 0.01f),
            "圆台扇环内外半径严格 = 还原圆锥 L₂ / L₁ 且保持 R/r 比", file: "Solid2");
        Check.True(Near(fnet.Apex.X, frCx, 0.01f) && Near(fnet.Apex.Y, wantApexY, 0.05f),
            "圆台扇环圆心落在右母线向上延长线与轴线交点的还原圆锥顶点", file: "Solid2");
        Check.True(Near(fnet.StartAngle, frSeam, 1e-4f) && Near(fnet.EndAngle, frSeam - fnet.Theta, 1e-4f),
            "圆台扇环起始母线边紧贴右母线、向右张开 θ", file: "Solid2");
        var frOuterStart = fnet.Apex + new Vector2(MathF.Cos(fnet.StartAngle), MathF.Sin(fnet.StartAngle)) * fnet.OuterRadius;
        var frInnerStart = fnet.Apex + new Vector2(MathF.Cos(fnet.StartAngle), MathF.Sin(fnet.StartAngle)) * fnet.InnerRadius;
        Check.True(Vector2.Distance(frOuterStart, new Vector2(frCx + frR2, frBot)) < 0.05f
                   && Vector2.Distance(frInnerStart, new Vector2(frTop.X + frR1, frTop.Y)) < 0.05f,
            "圆台扇环外弧起点贴下底右端、内弧起点贴上底右端（起始边与右母线重合）", file: "Solid2");
        Check.True(Near(fnet.Slant, frL, 0.01f)
                   && Near(fnet.BaseArcLength, 2f * MathF.PI * frR2, 0.01f)
                   && Near(fnet.TopArcLength, 2f * MathF.PI * frR1, 0.01f),
            "圆台标注：母线 l、下弧 2πr、上弧 2πr'", file: "Solid2");
        Check.True(fnet.Bounds.Inflate(0.1f).Contains(frOuterStart.X, frOuterStart.Y)
                   && fnet.Bounds.Inflate(0.1f).Contains(frInnerStart.X, frInnerStart.Y),
            "圆台扇环包围盒覆盖内外弧起点", file: "Solid2");

        // 展开图纳入辅助外接 / PaddedBounds / 面板让位，右侧不被裁剪。
        fr.SetSolidLateralNet(true);
        var frAux = fr.Solid2AuxBoundsLocal();
        Check.True(!frAux.IsEmpty && frAux.Contains(fnet.Bounds.MaxX, fnet.Bounds.MinY)
                   && frAux.Contains(fnet.Bounds.MaxX, fnet.Bounds.MaxY),
            "侧面展开图纳入辅助外接（重绘 / 导出不裁剪右侧扇环）", file: "Solid2");
        Check.True(fr.PaddedBounds.Contains(fnet.Bounds.MaxX, fnet.Bounds.MinY),
            "PaddedBounds 覆盖圆台展开图右边界", file: "Solid2");
        var keepFrame = new RectF { MinX = 120f, MinY = 90f, MaxX = 360f, MaxY = 330f };
        var frKeep = InkEngine.InkEngine.UnifiedPanelKeepOut(fr, keepFrame);
        Check.True(frKeep.Contains(fnet.Bounds.MaxX, fnet.Bounds.MinY),
            "UnifiedPanelKeepOut 覆盖侧面展开图（面板不遮展开图）", file: "Solid2");

        // 开关：默认关 → 开（复用 FuncShowInverse）→ 一步撤销 / 重做 → v47 存档往返。
        var doc = new InkDocument();
        var fresh = MakeRevolution(StrokeKind.Cone);
        doc.AddStroke(fresh);
        doc.ClearHistory();
        Check.True(!fresh.SolidLateralNetOn && !fresh.FuncShowInverse
                   && !UnifiedShapePanel.IsToggleOn(fresh, ContextItemId.SolidLateralNet)
                   && fresh.Solid2AuxBoundsLocal().IsEmpty,
            "旋转体默认不画侧面展开图，复用位为关且辅助外接为空", file: "Solid2");
        var actNet = new SetConicPropAction(fresh, SetConicPropAction.Prop.FuncShowInverse, true);
        Check.True(actNet.HasChange, "侧面展开图 关→开 应有变更", file: "EditAction");
        actNet.Redo(doc);
        doc.CommitInteractive(actNet);
        Check.True(fresh.SolidLateralNetOn && fresh.FuncShowInverse
                   && UnifiedShapePanel.IsToggleOn(fresh, ContextItemId.SolidLateralNet)
                   && doc.UndoDepth == 1 && !fresh.Solid2AuxBoundsLocal().IsEmpty,
            "侧面展开图开关一步撤销入栈并写入复用位", file: "Solid2");
        Check.True(doc.Undo() && !fresh.SolidLateralNetOn && !fresh.FuncShowInverse
                   && !UnifiedShapePanel.IsToggleOn(fresh, ContextItemId.SolidLateralNet),
            "撤销侧面展开图回关", file: "EditAction");
        Check.True(doc.Redo() && fresh.SolidLateralNetOn, "重做侧面展开图回开", file: "EditAction");

        var cloneNet = fresh.Clone();
        Check.True(cloneNet.SolidLateralNetOn, "Clone 应复制侧面展开图复用位", file: "Solid2");
        byte[] blob = InkSerializer.SaveStrokes(new[] { fresh });
        Check.True(BitConverter.ToInt32(blob, 4) == InkSerializer.FormatVersion, "侧面展开图沿用 v47 字节布局，不升版本", file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Solid2Schema && back.SolidLateralNetOn && back.FuncShowInverse
                   && UnifiedShapePanel.IsToggleOn(back, ContextItemId.SolidLateralNet)
                   && back.SolidLateralNetLocal().Visible,
            "侧面展开图开关随既有 FuncShowInverse 位完整往返", file: "InkSerializer");
    }

    [UnitTest]
    internal static void Solid2_Cuboid_BaseThenHeight_TwoStepAndPreview()
    {
        var s = new Stroke
        {
            Tool = Tool.Cuboid, Kind = StrokeKind.Cuboid,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(100f, 400f, 1f, 0);
        s.SetCuboidBase(100f, 400f, 400f, 200f);   // 第 1 笔：向上拖出底面

        Check.Equal(3, s.Points.Count, file: "Solid2");
        var (x0, y0, x1, y1) = s.CuboidFrontLocal();
        Check.True(Near(x0, 100f, 0.01f) && Near(x1, 400f, 0.01f)
                   && Near(y0, 400f, 0.01f) && Near(y1, 400f, 0.01f),
            $"第 1 笔三点：正面顶/底都落在 bottomY=400（实际 {y0:F1}/{y1:F1}）", file: "Solid2");
        Check.True(Near(s.CuboidDepthLocal(), 200f, 0.01f)
                   && Near(s.CurvePointLocal(2).X, 600f, 0.01f)
                   && Near(s.CurvePointLocal(2).Y, 200f, 0.01f)
                   && Near(s.CuboidHeightLocal(), 0f, 0.01f),
            "底面阶段：w=300、d=200、高度 0、背面右下角 (600,200)", file: "Solid2");

        var b = s.Bounds;
        Check.True(Near(b.MinX, 100f, 0.01f) && Near(b.MaxX, 600f, 0.01f)
                   && Near(b.MinY, 200f, 0.01f) && Near(b.MaxY, 400f, 0.01f),
            $"第 1 笔包围盒包住底面平行四边形 ({b.MinX:F0},{b.MinY:F0})..({b.MaxX:F0},{b.MaxY:F0})",
            file: "Solid2");
        Check.True(!s.InkBounds.IsEmpty && !s.PaddedBounds.IsEmpty,
            "第 1 笔 InkBounds / PaddedBounds 有效", file: "Solid2");

        var preview = s.InkPieces();
        Check.Equal(4, preview.Count, file: "Solid2");
        foreach (var pc in preview)
        {
            Check.True(!pc.Aux && pc.Pts.Count == 2 && Vector2.Distance(pc.Pts[0], pc.Pts[1]) > 1f,
                "第 1 笔底面预览只有 4 条实线（无零高竖棱 / 无重叠虚线）", file: "Solid2");
        }

        // 第 2 笔向上拉高 180。
        s.SetCuboidHeight(220f, 4f);
        Check.True(Near(s.CuboidHeightLocal(), 180f, 0.01f)
                   && Near(s.CurvePointLocal(0).Y, 220f, 0.01f)
                   && Near(s.CurvePointLocal(1).Y, 400f, 0.01f)
                   && Near(s.CuboidDepthLocal(), 200f, 0.01f),
            "第 2 笔向上：高 180、底边 400 不动、深度 200 不变", file: "Solid2");

        // 最小高度夹到 12。
        s.SetCuboidHeight(400f, 4f);
        Check.Near(12f, s.CuboidHeightLocal(), 0.01f, file: "Solid2");

        // 等高吸附（高 297 → 宽 300）。
        s.SetCuboidHeight(400f - 297f, 4f);
        Check.True(Near(s.CuboidHeightLocal(), 297f, 0.01f), "等高吸附前高=297", file: "Solid2");
        s.SnapCuboidHeightToWidth(300f);
        Check.True(Near(s.CuboidHeightLocal(), 300f, 0.01f)
                   && Near(s.CurvePointLocal(0).Y, 100f, 0.01f)
                   && Near(s.CurvePointLocal(1).Y, 400f, 0.01f),
            "等高吸附：高吸成正面宽 300，底边与深度不变", file: "Solid2");
        Check.Equal("等高", SelectionHandles.ShapeSnapLabel(ShapeSnapKind.EqualHeight),
            file: "Solid2");

        // 向下拖：原底边延伸为底，原底面成为顶面（仍合法长方体，深度 200 不变）。
        s.SetCuboidHeight(470f, 4f);
        Check.True(Near(s.CuboidHeightLocal(), 70f, 0.01f)
                   && Near(s.CurvePointLocal(0).Y, 400f, 0.01f)
                   && Near(s.CurvePointLocal(1).Y, 470f, 0.01f)
                   && Near(s.CurvePointLocal(2).Y, 270f, 0.01f)
                   && Near(s.CuboidDepthLocal(), 200f, 0.01f),
            "第 2 笔向下：bottomY 向下延伸、高 70、深度仍 200", file: "Solid2");

        // 小拖动底面尺寸下限：w/d 至少 12。
        var tiny = new Stroke { Tool = Tool.Cuboid, Kind = StrokeKind.Cuboid, Width = 4f };
        tiny.AddPoint(50f, 50f, 1f, 0);
        tiny.SetCuboidBase(50f, 50f, 53f, 52f);
        Check.True(Near(tiny.CurvePointLocal(1).X - tiny.CurvePointLocal(0).X, Stroke.CuboidMinDepth, 0.01f)
                   && Near(tiny.CuboidDepthLocal(), Stroke.CuboidMinDepth, 0.01f),
            "底面最小宽 / 纵深夹到 CuboidMinDepth=12", file: "Solid2");
    }

    [UnitTest]
    internal static void Solid2_SolidHandles_HideEdgesKeepCorners()
    {
        var solids = new[]
        {
            MakeCuboid(260f, 160f, 90f),
            MakeRevolution(StrokeKind.Cylinder),
            MakeRevolution(StrokeKind.Cone),
            MakeRevolution(StrokeKind.ConeFrustum),
            MakeSphere(),
            MakePrism(StrokeKind.Prism, 4),
            MakePrism(StrokeKind.Pyramid, 4),
            MakePrism(StrokeKind.Frustum, 4),
        };
        solids[4].SetSolidSectionCircle(true);   // 球开启截面圆 → 1 颗截面高度手柄

        // 球关闭截面圆时 0 颗几何手柄，但仍保留四角等比缩放。
        var sphereOff = MakeSphere();
        var sphereOffSel = new[] { sphereOff };
        var sphereOffFrame = SelectionHandles.FrameOf(sphereOffSel);
        Span<ShapeHandle> probe = stackalloc ShapeHandle[12];
        Check.Equal(0, SelectionHandles.ShapeHandlesOf(sphereOff, probe), file: "Solid2");
        foreach (var corner in new[] { SelHandle.TopLeft, SelHandle.TopRight,
                                       SelHandle.BottomLeft, SelHandle.BottomRight })
        {
            var cp = SelectionHandles.CanvasPosition(corner, sphereOffFrame, 1f);
            Check.True(SelectionHandles.HitTest(cp.X, cp.Y, sphereOffSel, sphereOffFrame, 1f) == corner,
                $"球(无截面)：四角 {corner} 命中保持", file: "Solid2");
        }

        var expectedHandles = new Dictionary<StrokeKind, ShapeHandle[]>
        {
            [StrokeKind.Cuboid] = new[] { ShapeHandle.SolidWidth, ShapeHandle.SolidHeight, ShapeHandle.SolidDepth },
            [StrokeKind.Cylinder] = new[] { ShapeHandle.SolidRadius, ShapeHandle.SolidHeight },
            [StrokeKind.Cone] = new[] { ShapeHandle.SolidRadius, ShapeHandle.SolidHeight },
            [StrokeKind.ConeFrustum] = new[] { ShapeHandle.SolidRadius, ShapeHandle.SolidHeight, ShapeHandle.SolidTopRadius },
            [StrokeKind.Sphere] = new[] { ShapeHandle.SolidSectionD },
            [StrokeKind.Prism] = new[] { ShapeHandle.SolidBaseCorner0, ShapeHandle.SolidBaseCorner1, ShapeHandle.SolidApex },
            [StrokeKind.Pyramid] = new[] { ShapeHandle.SolidBaseCorner0, ShapeHandle.SolidBaseCorner1, ShapeHandle.SolidApex },
            [StrokeKind.Frustum] = new[] { ShapeHandle.SolidBaseCorner0, ShapeHandle.SolidBaseCorner1, ShapeHandle.SolidApex },
        };

        var corners = new[] { SelHandle.TopLeft, SelHandle.TopRight,
                              SelHandle.BottomLeft, SelHandle.BottomRight };
        var edges = new[] { SelHandle.Top, SelHandle.Bottom, SelHandle.Left, SelHandle.Right };
        var hs = new ShapeHandle[12];
        foreach (var s in solids)
        {
            var sel = new[] { s };
            var frame = SelectionHandles.FrameOf(sel);
            const float dpi = 1f;
            float rad = SelectionHandles.HitRadiusLogical * dpi;
            int hn = SelectionHandles.ShapeHandlesOf(s, hs);
            var want = expectedHandles[s.Kind];
            Check.Equal(want.Length, hn, file: "Solid2");
            for (int i = 0; i < want.Length && i < hn; i++)
                Check.True(hs[i] == want[i], $"{s.Kind} 第 {i} 颗几何手柄应为 {want[i]}（实际 {hs[i]}）",
                    file: "Solid2");

            // 四角等比缩放保留：点中外扩后的角柄 → 返回角柄；沿对角线拖动 → M11≈M22 且第一帧不跳。
            foreach (var corner in corners)
            {
                var cp = SelectionHandles.SolidCornerGripPosition(s, corner, frame, dpi);
                var hit = SelectionHandles.HitTest(cp.X, cp.Y, sel, frame, dpi);
                Check.True(hit == corner, $"{s.Kind} 四角 {corner} 命中（实际 {hit}）", file: "Solid2");
                // 角柄外扩后与全部可见几何控制点保持安全距离（热区绝不重叠）。
                for (int i = 0; i < hn; i++)
                {
                    var ghp = SelectionHandles.ShapeHandleCanvasPosition(s, hs[i]);
                    float gd = Vector2.Distance(cp, ghp);
                    Check.True(gd >= SelectionHandles.SolidCornerGripSeparationLogical * dpi - 1e-3f,
                        $"{s.Kind} {corner} 角柄与几何手柄 {hs[i]} 热区不重叠（距 {gd:F1}）", file: "Solid2");
                }
                SelHandle opp = corner switch
                {
                    SelHandle.TopLeft => SelHandle.BottomRight,
                    SelHandle.TopRight => SelHandle.BottomLeft,
                    SelHandle.BottomLeft => SelHandle.TopRight,
                    _ => SelHandle.TopLeft,
                };
                var ap = SelectionHandles.CanvasPosition(opp, frame, dpi);
                var m0 = SelectionHandles.DragMatrix(corner, frame, cp, cp, dpi, false, false, false, s);
                Check.True(MathF.Abs(m0.M11 - 1f) < 1e-3f && MathF.Abs(m0.M22 - 1f) < 1e-3f,
                    $"{s.Kind} {corner} 按角柄第一帧不跳（M11={m0.M11:F3} M22={m0.M22:F3}）", file: "Solid2");
                var target = ap + (cp - ap) * 1.15f;
                var m = SelectionHandles.DragMatrix(corner, frame, cp, target, dpi, false, false, false, s);
                Check.True(MathF.Abs(m.M11 - m.M22) < 1e-3f && m.M11 > 1.05f,
                    $"{s.Kind} {corner} 四角等比缩放 M11={m.M11:F3} M22={m.M22:F3}", file: "Solid2");
            }

            // 四边拉伸隐藏：边中点若不在任何几何手柄命中圈内则应返回 None；
            // 若正好靠近几何手柄（如圆锥顶点与顶边中点），也只能命中几何手柄，不能是四边拉伸。
            foreach (var edge in edges)
            {
                var ep = SelectionHandles.CanvasPosition(edge, frame, dpi);
                bool nearShape = false;
                for (int i = 0; i < hn; i++)
                {
                    var hp = SelectionHandles.ShapeHandleCanvasPosition(s, hs[i]);
                    if (Vector2.DistanceSquared(ep, hp) <= rad * rad) { nearShape = true; break; }
                }
                var hit = SelectionHandles.HitTest(ep.X, ep.Y, sel, frame, dpi);
                if (!nearShape)
                    Check.True(hit == SelHandle.None,
                        $"{s.Kind} 四边中点 {edge} 已隐藏（实际命中 {hit}）", file: "Solid2");
                else
                    Check.True(hit != SelHandle.None && SelectionHandles.HandleOf(s, hit) != ShapeHandle.None,
                        $"{s.Kind} 四边中点 {edge} 只允许命中几何手柄（实际 {hit} → "
                        + $"{SelectionHandles.HandleOf(s, hit)}）", file: "Solid2");
            }
        }
    }

    [UnitTest]
    internal static void Solid2_SolidCornerGrips_AvoidGeometryHandles_NoOverlap()
    {
        // 自由四顶点三棱锥：右下角顶点正好落在选区框右下角（用户真机截图反馈的 P1 重合场景）。
        var s = new Stroke
        {
            Tool = Tool.Pyramid, Kind = StrokeKind.Pyramid,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.AddPoint(280f, 140f, 1f, 0);
        s.AddPoint(420f, 400f, 1f, 0);
        s.AddPoint(220f, 60f, 1f, 0);
        s.SetPrismSides(3);
        Check.True(s.IsFreeTriPyramid, "测试对象应为自由四顶点三棱锥", file: "Solid2");

        var sel = new[] { s };
        var frame = SelectionHandles.FrameOf(sel);
        const float dpi = 1f;
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check.Equal(4, hn, file: "Solid2");

        var corner = SelHandle.BottomRight;
        var basePos = SelectionHandles.CanvasPosition(corner, frame, dpi);
        float nearest = float.MaxValue;
        int nearestIdx = -1;
        for (int i = 0; i < hn; i++)
        {
            var hp = SelectionHandles.ShapeHandleCanvasPosition(s, hs[i]);
            float d = Vector2.Distance(basePos, hp);
            if (d < nearest) { nearest = d; nearestIdx = i; }
        }
        Check.True(nearestIdx >= 0 && nearest < SelectionHandles.SolidCornerGripAvoidLogical * dpi,
            $"选区框右下角与几何顶点距离 {nearest:F1} 应小于错开阈值 24", file: "Solid2");

        var grip = SelectionHandles.SolidCornerGripPosition(s, corner, frame, dpi);
        Check.True(Vector2.Distance(grip, basePos) > 1f, "重合角柄应沿外框对角向外移开", file: "Solid2");
        bool disjoint = true;
        string disjointDetail = "";
        for (int i = 0; i < hn; i++)
        {
            var hp = SelectionHandles.ShapeHandleCanvasPosition(s, hs[i]);
            float d = Vector2.Distance(grip, hp);
            if (d < SelectionHandles.SolidCornerGripSeparationLogical * dpi - 1e-3f)
            {
                disjoint = false;
                disjointDetail = $"{hs[i]} 距角柄 {d:F2}";
                break;
            }
        }
        Check.True(disjoint,
            $"外扩后角柄与全部几何控制点热区互不重叠（≥2×命中半径+2）{disjointDetail}", file: "Solid2");

        // 命中：几何控制点中心 → 几何手柄；外扩角柄中心 → 角柄（互不抢）。
        var geoPos = SelectionHandles.ShapeHandleCanvasPosition(s, hs[nearestIdx]);
        var hitGeo = SelectionHandles.HitTest(geoPos.X, geoPos.Y, sel, frame, dpi);
        Check.True(hitGeo == SelectionHandles.SelHandleOf(hs[nearestIdx])
                   && SelectionHandles.HandleOf(s, hitGeo) != ShapeHandle.None,
            $"点几何顶点中心命中几何手柄（实际 {hitGeo} → {SelectionHandles.HandleOf(s, hitGeo)}）", file: "Solid2");
        var hitGrip = SelectionHandles.HitTest(grip.X, grip.Y, sel, frame, dpi);
        Check.True(hitGrip == corner, $"点外扩角柄中心命中角柄 {corner}（实际 {hitGrip}）", file: "Solid2");

        // 靠近几何顶点一侧仍命中几何（几何优先），靠近外扩角柄一侧命中角柄。
        var towardGrip = geoPos + (grip - geoPos) * (5f / MathF.Max(1f, Vector2.Distance(geoPos, grip)));
        var hitNearGeo = SelectionHandles.HitTest(towardGrip.X, towardGrip.Y, sel, frame, dpi);
        Check.True(hitNearGeo == SelectionHandles.SelHandleOf(hs[nearestIdx]),
            $"几何顶点外侧 5px 仍命中几何手柄（实际 {hitNearGeo}）", file: "Solid2");
        var towardGeo = grip + (geoPos - grip) * (5f / MathF.Max(1f, Vector2.Distance(geoPos, grip)));
        var hitNearGrip = SelectionHandles.HitTest(towardGeo.X, towardGeo.Y, sel, frame, dpi);
        Check.True(hitNearGrip == corner,
            $"外扩角柄内侧 5px 命中角柄 {corner}（实际 {hitNearGrip}）", file: "Solid2");

        // 拖动换算：按在外扩角柄上第一帧不跳（M≈I），向外拖 15% → 等比放大。
        var m0 = SelectionHandles.DragMatrix(corner, frame, grip, grip, dpi, false, false, false, s);
        Check.True(MathF.Abs(m0.M11 - 1f) < 1e-3f && MathF.Abs(m0.M22 - 1f) < 1e-3f,
            $"按外扩角柄第一帧不跳（M11={m0.M11:F3} M22={m0.M22:F3}）", file: "Solid2");
        var opp = SelectionHandles.CanvasPosition(SelHandle.TopLeft, frame, dpi);
        var target = opp + (grip - opp) * 1.15f;
        var m = SelectionHandles.DragMatrix(corner, frame, grip, target, dpi, false, false, false, s);
        Check.True(MathF.Abs(m.M11 - m.M22) < 1e-3f && m.M11 > 1.05f,
            $"外扩角柄等比缩放 M11={m.M11:F3} M22={m.M22:F3}", file: "Solid2");

        // 长方体浅深度：深手柄贴近选区框右下角时同样错开。
        var shallow = MakeCuboid(180f, 120f, 12f);
        var shallowSel = new[] { shallow };
        var shallowFrame = SelectionHandles.FrameOf(shallowSel);
        var brBase = SelectionHandles.CanvasPosition(SelHandle.BottomRight, shallowFrame, dpi);
        var brGrip = SelectionHandles.SolidCornerGripPosition(shallow, SelHandle.BottomRight, shallowFrame, dpi);
        Check.True(Vector2.Distance(brGrip, brBase) > 1f, "长方体深手柄贴近右下角时角柄外移", file: "Solid2");
    }

    [UnitTest]
    internal static void Solid2_CuboidHandles_WidthHeightDepth_Keep45Deg()
    {
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(MakeCuboid(), hs);
        Check.True(hn == 3 && hs[0] == ShapeHandle.SolidWidth && hs[1] == ShapeHandle.SolidHeight
                   && hs[2] == ShapeHandle.SolidDepth, "长方体 3 颗几何手柄顺序", file: "Solid2");

        // 手柄位置。
        var pos = MakeCuboid(260f, 160f, 90f);
        var (x0, y0, x1, y1) = pos.CuboidFrontLocal();
        float d0 = pos.CuboidDepthLocal();
        var hw = SelectionHandles.ShapeHandleLocal(pos, ShapeHandle.SolidWidth);
        var hh = SelectionHandles.ShapeHandleLocal(pos, ShapeHandle.SolidHeight);
        var hd = SelectionHandles.ShapeHandleLocal(pos, ShapeHandle.SolidDepth);
        Check.True(Near(hw.X, x1, 0.01f) && Near(hw.Y, (y0 + y1) * 0.5f, 0.01f),
            "宽手柄在正面右边中点", file: "Solid2");
        Check.True(Near(hh.X, (x0 + x1) * 0.5f, 0.01f) && Near(hh.Y, y0, 0.01f),
            "高手柄在正面顶边中点", file: "Solid2");
        Check.True(Near(hd.X, x1 + d0, 0.01f) && Near(hd.Y, y1 - d0, 0.01f),
            "深手柄在背面右下角", file: "Solid2");

        // 宽手柄：只改宽，深度 45° 不变。
        {
            var s = MakeCuboid(260f, 160f, 90f);
            var (sx0, sy0, sx1, sy1) = s.CuboidFrontLocal();
            float sd = s.CuboidDepthLocal();
            var arr = new Vector2[3];
            s.FillCuboidWidthHandlePoints(sx1 + 120f, Stroke.CuboidMinDepth, arr);
            s.SetPoints(arr);
            var (nx0, ny0, nx1, ny1) = s.CuboidFrontLocal();
            var p2 = s.CurvePointLocal(2);
            Check.True(Near(nx0, sx0, 0.01f) && Near(ny0, sy0, 0.01f) && Near(ny1, sy1, 0.01f)
                       && Near(nx1, sx1 + 120f, 0.01f) && Near(nx1 - nx0, 380f, 0.01f)
                       && Near(ny1 - ny0, 160f, 0.01f),
                "宽手柄：水平只改正面宽、左边与高不动", file: "Solid2");
            Check.True(Near(p2.X - nx1, sd, 0.01f) && Near(ny1 - p2.Y, sd, 0.01f)
                       && Near(p2.X - nx1, ny1 - p2.Y, 0.01f)
                       && Near(s.CuboidDepthLocal(), sd, 0.01f),
                "宽手柄拖动不破坏 45° 深度（dx = dy = d）", file: "Solid2");
        }

        // 高手柄：只改高，底边与深度不变。
        {
            var s = MakeCuboid(260f, 160f, 90f);
            var (sx0, sy0, sx1, sy1) = s.CuboidFrontLocal();
            float sd = s.CuboidDepthLocal();
            var p2Before = s.CurvePointLocal(2);
            var arr = new Vector2[3];
            s.FillCuboidHeightHandlePoints(sy0 - 80f, Stroke.CuboidMinDepth, arr);
            s.SetPoints(arr);
            var (nx0, ny0, nx1, ny1) = s.CuboidFrontLocal();
            var p2 = s.CurvePointLocal(2);
            Check.True(Near(nx0, sx0, 0.01f) && Near(nx1, sx1, 0.01f) && Near(ny1, sy1, 0.01f)
                       && Near(ny0, sy0 - 80f, 0.01f) && Near(ny1 - ny0, 240f, 0.01f),
                "高手柄：竖直只改正面高、底边与宽度不动", file: "Solid2");
            Check.True(Near(p2.X, p2Before.X, 0.01f) && Near(p2.Y, p2Before.Y, 0.01f)
                       && Near(p2.X - nx1, ny1 - p2.Y, 0.01f)
                       && Near(nx1 - nx0, 260f, 0.01f) && Near(s.CuboidDepthLocal(), sd, 0.01f),
                "高手柄拖动不破坏 45° 深度与正面宽度", file: "Solid2");
        }

        // 深手柄：沿 45° 投影，只改深，前矩形不动。
        {
            var s = MakeCuboid(260f, 160f, 90f);
            var (sx0, sy0, sx1, sy1) = s.CuboidFrontLocal();
            float sd = s.CuboidDepthLocal();
            var pointer = new Vector2(sx1 + sd + 60f, sy1 - sd - 40f);   // 偏离轴线，投影 d+50
            var arr = new Vector2[3];
            s.FillCuboidDepthHandlePoints(pointer, Stroke.CuboidMinDepth, arr);
            s.SetPoints(arr);
            var (nx0, ny0, nx1, ny1) = s.CuboidFrontLocal();
            var p2 = s.CurvePointLocal(2);
            float wantD = sd + 50f;
            Check.True(Near(nx0, sx0, 0.01f) && Near(ny0, sy0, 0.01f)
                       && Near(nx1, sx1, 0.01f) && Near(ny1, sy1, 0.01f),
                "深手柄：前面矩形完全不动", file: "Solid2");
            Check.True(Near(p2.X - nx1, wantD, 0.01f) && Near(ny1 - p2.Y, wantD, 0.01f)
                       && Near(p2.X - nx1, ny1 - p2.Y, 0.01f)
                       && Near(s.CuboidDepthLocal(), wantD, 0.01f),
                $"深手柄：指针投影到 45° 线 → d={wantD:F1}（dx=dy 恒定）", file: "Solid2");
            // 往回拖过头：深度夹最小 12，仍保持 45°。
            s.FillCuboidDepthHandlePoints(new Vector2(nx1 - 200f, ny1 + 200f),
                                          Stroke.CuboidMinDepth, arr);
            s.SetPoints(arr);
            var p2m = s.CurvePointLocal(2);
            Check.True(Near(p2m.X - nx1, Stroke.CuboidMinDepth, 0.01f)
                       && Near(ny1 - p2m.Y, Stroke.CuboidMinDepth, 0.01f)
                       && Near(p2m.X - nx1, ny1 - p2m.Y, 0.01f)
                       && Near(s.CuboidDepthLocal(), Stroke.CuboidMinDepth, 0.01f),
                "深手柄拖回中心：d 夹到 12 且仍保持 45°", file: "Solid2");
        }
    }

    [UnitTest]
    internal static void Solid2_RevolutionHandles_RadiusHeightTopScale_KeepEllipseRatio()
    {
        var arr = new Vector2[2];
        foreach (var kind in new[] { StrokeKind.Cylinder, StrokeKind.Cone, StrokeKind.ConeFrustum })
        {
            // 手柄位置。
            var sp = MakeRevolution(kind);
            var (bc, rim) = sp.SolidBaseRadiusLocal();
            var (topAxis, bottomAxis) = sp.SolidHeightAxisLocal();
            Check.True(Vector2.Distance(SelectionHandles.ShapeHandleLocal(sp, ShapeHandle.SolidRadius), rim) < 0.01f,
                $"{kind} 半径手柄在下底椭圆右端点", file: "Solid2");
            Check.True(Vector2.Distance(SelectionHandles.ShapeHandleLocal(sp, ShapeHandle.SolidHeight), topAxis) < 0.01f,
                $"{kind} 高手柄在顶心/顶点/上底中心", file: "Solid2");
            if (kind == StrokeKind.ConeFrustum)
            {
                var (tc, trx, _) = sp.ConeFrustumTopLocal();
                var th = SelectionHandles.ShapeHandleLocal(sp, ShapeHandle.SolidTopRadius);
                Check.True(Near(th.X, tc.X + trx, 0.01f) && Near(th.Y, tc.Y, 0.01f),
                    "圆台上底半径手柄在上底椭圆右端点", file: "Solid2");
            }

            // 半径手柄：对称改 rx，ry = rx × SolidEllipseRatio 不变形，高度/顶点/底心不变。
            var sr = MakeRevolution(kind);
            var before = sr.SolidEllipsesLocal();
            var (topB, botB) = sr.SolidHeightAxisLocal();
            float kBefore = sr.SolidFrustumTopScale;
            float wantRx = before.Rx * 1.35f;
            sr.FillRevolutionRadiusHandlePoints(before.Cx + wantRx, 4f, arr);
            sr.SetPoints(arr);
            var after = sr.SolidEllipsesLocal();
            var (topA, botA) = sr.SolidHeightAxisLocal();
            Check.True(Near(after.Rx, wantRx, 0.01f) && Near(after.Cx, before.Cx, 0.01f)
                       && Near((after.Cx - after.Rx), before.Cx - wantRx, 0.01f)
                       && Near((after.Cx + after.Rx), before.Cx + wantRx, 0.01f),
                $"{kind} 半径手柄：以 cx 对称改 rx（{before.Rx:F1}→{after.Rx:F1}）", file: "Solid2");
            Check.True(Near(after.Ry, MathF.Max(0.5f, after.Rx * Stroke.SolidEllipseRatio), 0.01f)
                       && Near(after.Ry / after.Rx, Stroke.SolidEllipseRatio, 1e-3f),
                $"{kind} 半径手柄：ry = rx×SolidEllipseRatio 保持俯角", file: "Solid2");
            Check.True(Near(topA.Y, topB.Y, 0.01f) && Near(botA.Y, botB.Y, 0.01f)
                       && Near(sr.SolidFrustumTopScale, kBefore, 1e-4f),
                $"{kind} 半径手柄：不改高度/顶点/底心/上底比", file: "Solid2");

            // 高手柄：只改高（不改 rx / ry / 底面）。
            var sh = MakeRevolution(kind);
            var e0 = sh.SolidEllipsesLocal();
            var (topH0, botH0) = sh.SolidHeightAxisLocal();
            float h0 = botH0.Y - topH0.Y;
            float k0 = sh.SolidFrustumTopScale;
            float newTopY = topH0.Y - 70f;
            sh.FillRevolutionHeightHandlePoints(newTopY, 4f, arr);
            sh.SetPoints(arr);
            var e1 = sh.SolidEllipsesLocal();
            var (topH1, botH1) = sh.SolidHeightAxisLocal();
            Check.True(Near(e1.Rx, e0.Rx, 0.01f) && Near(e1.Ry, e0.Ry, 0.01f)
                       && Near(e1.Ry / e1.Rx, Stroke.SolidEllipseRatio, 1e-3f),
                $"{kind} 高手柄：底面半径与椭圆扁率不变形", file: "Solid2");
            Check.True(Near(topH1.Y, newTopY, 0.01f)
                       && Near(botH1.Y, botH0.Y, 0.01f)
                       && Near(botH1.Y - topH1.Y, h0 + 70f, 0.02f)
                       && Near(sh.SolidFrustumTopScale, k0, 1e-4f),
                $"{kind} 高手柄：顶心跟指针、底心钉住、高 +70、上底比不变", file: "Solid2");
        }

        // 圆台上底比手柄：k = (x − cx)/rx，夹 [0.18, 0.92]，实时缩上底且保持椭圆俯角。
        {
            var fr = MakeRevolution(StrokeKind.ConeFrustum);
            var e = fr.SolidEllipsesLocal();
            var (rx0, ry0, rx1, ry1) = fr.SolidRectLocal();
            float kWant = 0.34f;
            float k = fr.ConeFrustumTopScaleFromPointerX(e.Cx + e.Rx * kWant);
            Check.True(Near(k, kWant, 1e-3f), $"圆台上底手柄反算 k={kWant:F2}（实际 {k:F3}）", file: "Solid2");
            fr.SetSolidFrustumTopScale(k);
            Check.True(Near(fr.SolidFrustumTopScale, kWant, 1e-4f), file: "Solid2");
            var (tc, trx, try_) = fr.ConeFrustumTopLocal();
            Check.True(Near(tc.X, e.Cx, 0.01f) && Near(trx, e.Rx * kWant, 0.01f)
                       && Near(try_, e.Ry * kWant, 0.01f)
                       && Near(trx / try_, e.Rx / e.Ry, 1e-3f),
                "圆台上底按 k 缩小，长/短轴同比例（俯角不变形）", file: "Solid2");
            fr.SetSolidFrustumTopScale(0.01f);
            Check.Near(Stroke.SolidFrustumMinTopScale, fr.SolidFrustumTopScale, 1e-4f, file: "Solid2");
            fr.SetSolidFrustumTopScale(2f);
            Check.Near(Stroke.SolidFrustumMaxTopScale, fr.SolidFrustumTopScale, 1e-4f, file: "Solid2");

            // 圆台 k 存档往返 + 旧存档 FuncParam=0 回退到 ShapeSpec.FrustumTopScale。
            var saved = MakeRevolution(StrokeKind.ConeFrustum);
            saved.SetSolidFrustumTopScale(0.36f);
            byte[] frBlob = InkSerializer.SaveStrokes(new[] { saved });
            var back = InkSerializer.LoadStrokes(frBlob, out _)[0];
            Check.True(back.Solid2Schema && Near(back.FuncParam, 0.36f, 1e-4f)
                       && Near(back.SolidFrustumTopScale, 0.36f, 1e-4f)
                       && Near(back.ConeFrustumTopLocal().Rx,
                           back.SolidEllipsesLocal().Rx * 0.36f, 0.01f)
                       && Near(saved.Clone().SolidFrustumTopScale, 0.36f, 1e-4f),
                "圆台上底比随 FuncParam 存档往返 / Clone 保留", file: "InkSerializer");
            var legacy = MakeRevolution(StrokeKind.ConeFrustum);
            legacy.FuncParam = 0f;   // 旧值 / 未写
            byte[] legBlob = InkSerializer.SaveStrokes(new[] { legacy });
            var legBack = InkSerializer.LoadStrokes(legBlob, out _)[0];
            Check.True(Near(legBack.SolidFrustumTopScale, ShapeSpec.FrustumTopScale, 1e-4f)
                       && Near(legBack.ConeFrustumTopLocal().Rx,
                           legBack.SolidEllipsesLocal().Rx * ShapeSpec.FrustumTopScale, 0.01f),
                "旧存档圆台 FuncParam=0/NaN 回退默认 ShapeSpec.FrustumTopScale", file: "InkSerializer");
        }
    }

    [UnitTest]
    internal static void Solid2_SphereSectionHandle_DragLinkageAndPersistence()
    {
        var s = MakeSphere();
        Check.True(float.IsNaN(s.FuncParam), "球新对象 FuncParam=NaN（默认档）", file: "Solid2");
        s.SetSolidSectionCircle(true);
        var (o, R) = s.SphereLocal();
        var (so, o1, sR, d0, r0) = s.SphereSectionLocal();
        Check.True(Vector2.Distance(so, o) < 0.01f && Near(sR, R, 0.001f)
                   && Near(d0, R * Stroke.SolidSphereSectionDefaultRatio, 0.01f)
                   && Near(d0 / R, Stroke.SolidSphereSectionDefaultRatio, 1e-3f),
            "球截面默认沿用旧 0.45R 比例（NaN 回退）", file: "Solid2");

        var hs = new ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check.True(hn == 1 && hs[0] == ShapeHandle.SolidSectionD,
            "球开截面圆 → 1 颗截面高度 d 手柄", file: "Solid2");
        var hp = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.SolidSectionD);
        Check.True(Near(hp.X, o1.X + r0, 0.01f) && Near(hp.Y, o1.Y, 0.01f),
            "球截面高度手柄挂在截面圆右端点", file: "Solid2");

        // d = 0.60R：r = √(R²−d²) 联动。
        float ratioA = s.SphereSectionRatioFromPointerY(o.Y - 0.60f * R);
        Check.Near(0.60f, ratioA, 1e-3f, file: "Solid2");
        s.SetSolidSphereSectionRatio(ratioA);
        var (_, o1a, Ra, da, ra) = s.SphereSectionLocal();
        Check.True(Near(da, 0.60f * R, 0.01f) && Near(ra, MathF.Sqrt(R * R - da * da), 0.01f)
                   && Near(ra * ra + da * da, R * R, 0.01f)
                   && Near(o1a.Y, o.Y - da, 0.01f) && Near(Ra, R, 0.001f),
            "截面高度 d 拖动后 r=√(R²−d²) 与 O₁ 实时联动", file: "Solid2");
        Check.True(Near(Vector2.Distance(o, new Vector2(o1a.X + ra, o1a.Y)), R, 0.01f),
            "截面右端点仍落在球轮廓圆上（OP=R）", file: "Solid2");

        // d < 0：截面在球心下方，公式同样成立。
        float ratioB = s.SphereSectionRatioFromPointerY(o.Y + 0.70f * R);
        Check.Near(-0.70f, ratioB, 1e-3f, file: "Solid2");
        s.SetSolidSphereSectionRatio(ratioB);
        var (_, o1b, Rb, db, rb) = s.SphereSectionLocal();
        Check.True(db < 0f && Near(db, -0.70f * R, 0.01f) && o1b.Y > o.Y
                   && Near(rb, MathF.Sqrt(R * R - db * db), 0.01f) && Near(Rb, R, 0.001f),
            "d<0 时截面在球心下方，r 联动仍成立", file: "Solid2");

        // d/R 夹在 ±0.85。
        Check.Near(Stroke.SolidSphereSectionMaxRatio, s.SphereSectionRatioFromPointerY(o.Y - 2f * R), 1e-3f,
            file: "Solid2");
        Check.Near(Stroke.SolidSphereSectionMinRatio, s.SphereSectionRatioFromPointerY(o.Y + 2f * R), 1e-3f,
            file: "Solid2");

        // 存档往返（v47 布局，不改版本）：FuncParam 存 d/R，读回一致。
        s.SetSolidSphereSectionRatio(0.62f);
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.True(BitConverter.ToInt32(blob, 4) == InkSerializer.FormatVersion, "球截面高度复用 FuncParam，沿用 v47 布局", file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.Solid2Schema && back.SolidSectionCircleOn
                   && Near(back.FuncParam, 0.62f, 1e-4f)
                   && Near(back.SolidSphereSectionRatio, 0.62f, 1e-4f),
            "球截面高度随 FuncParam 存档往返", file: "InkSerializer");
        var (_, bo1, bR, bd, br) = back.SphereSectionLocal();
        Check.True(Near(bd, 0.62f * bR, 0.01f)
                   && Near(br, MathF.Sqrt(bR * bR - bd * bd), 0.01f)
                   && Near(bo1.Y, back.SphereLocal().Center.Y - bd, 0.01f),
            "读回后截面几何与 d/r 联动一致", file: "InkSerializer");
        var backClone = back.Clone();
        Check.True(Near(backClone.SolidSphereSectionRatio, 0.62f, 1e-4f), "Clone 复制球截面高度 FuncParam", file: "Solid2");

        // 旧存档（FuncParam=NaN）回退默认 0.45R。
        var legacy = MakeSphere();
        legacy.SetSolidSectionCircle(true);
        legacy.FuncParam = float.NaN;
        byte[] legBlob = InkSerializer.SaveStrokes(new[] { legacy });
        var legBack = InkSerializer.LoadStrokes(legBlob, out _)[0];
        Check.True(Near(legBack.SolidSphereSectionRatio, Stroke.SolidSphereSectionDefaultRatio, 1e-4f)
                   && Near(legBack.SphereSectionLocal().d,
                       legBack.SphereLocal().R * Stroke.SolidSphereSectionDefaultRatio, 0.01f),
            "旧存档球截面 FuncParam=NaN 回退默认 0.45R", file: "InkSerializer");

        // 拖动提交（ApplyGeometry newFuncParam）→ 一步撤销 / 重做。
        var doc = new InkDocument();
        var s2 = MakeSphere();
        s2.SetSolidSectionCircle(true);
        doc.AddStroke(s2);
        doc.ClearHistory();
        var pts = new[]
        {
            new Vector2(s2.Points[0].X, s2.Points[0].Y),
            new Vector2(s2.Points[1].X, s2.Points[1].Y),
        };
        bool applied = doc.ApplyGeometry(s2, pts, null, null, null, 0.55f);
        Check.True(applied && Near(s2.SolidSphereSectionRatio, 0.55f, 1e-4f) && doc.UndoDepth == 1,
            "球截面 d 拖动提交一步撤销", file: "EditAction");
        Check.True(doc.Undo() && Near(s2.SolidSphereSectionRatio, Stroke.SolidSphereSectionDefaultRatio, 1e-4f)
                   && float.IsNaN(s2.FuncParam),
            "撤销回到默认（FuncParam=NaN）", file: "EditAction");
        Check.True(doc.Redo() && Near(s2.SolidSphereSectionRatio, 0.55f, 1e-4f),
            "重做回到 0.55R", file: "EditAction");
    }

    [UnitTest]
    internal static void Solid2_LateralNet_ThetaHandle_Snap_Undo_Persistence()
    {
        const float pi = MathF.PI;
        float ToRad(float deg) => deg * pi / 180f;
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];

        foreach (var kind in new[] { StrokeKind.Cone, StrokeKind.ConeFrustum })
        {
            var s = MakeRevolution(kind);
            s.SetSolidLateralNet(true);
            int hn = SelectionHandles.ShapeHandlesOf(s, hs);
            int wantHandles = kind == StrokeKind.Cone ? 3 : 4;
            Check.True(hn == wantHandles && hs[hn - 1] == ShapeHandle.SolidNetTheta,
                $"{kind}：开启侧面展开图 → 外弧端点挂出圆心角手柄（{hn} 颗）", file: "Solid2");
            var net0 = s.SolidLateralNetLocal();
            var handle = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.SolidNetTheta);
            var wantHandle = net0.Apex + new Vector2(MathF.Cos(net0.EndAngle), MathF.Sin(net0.EndAngle)) * net0.OuterRadius;
            Check.True(Vector2.Distance(handle, wantHandle) < 0.01f,
                $"{kind}：圆心角手柄位于展开外弧终止端点", file: "Solid2");
            Check.True(float.IsNaN(s.SolidLateralNetCustomTheta) && float.IsNaN(s.FuncParamB),
                $"{kind}：默认自动圆心角（FuncParamB = NaN，旧存档兼容）", file: "Solid2");

            // 拖到特殊角附近（±2°）应吸附到 60/90/120/150/180/240/270°。
            var apex = net0.Apex;
            float seam = net0.StartAngle;
            foreach (float deg in Stroke.SolidLateralNetSnapDegrees)
            {
                float probe = seam - ToRad(deg + 2f);
                var ptr = apex + new Vector2(MathF.Cos(probe), MathF.Sin(probe)) * (net0.OuterRadius * 0.85f);
                float theta = s.SolidLateralNetThetaFromPointer(ptr, snap: true);
                Check.True(Near(theta, ToRad(deg), 1e-3f),
                    $"{kind}：拖动圆心角在 {deg:F0}°±4° 内自动吸附（实际 {theta * 180f / pi:F1}°）", file: "Solid2");
            }
            // 夹在 [30°,330°]；Alt/不吸附时保持自由角。
            float probeMin = seam - ToRad(10f);
            var ptrMin = apex + new Vector2(MathF.Cos(probeMin), MathF.Sin(probeMin)) * net0.OuterRadius;
            Check.True(Near(s.SolidLateralNetThetaFromPointer(ptrMin, true), Stroke.SolidLateralNetMinTheta, 1e-3f),
                $"{kind}：圆心角下限 30°", file: "Solid2");
            float probeMax = seam - ToRad(350f);
            var ptrMax = apex + new Vector2(MathF.Cos(probeMax), MathF.Sin(probeMax)) * net0.OuterRadius;
            Check.True(Near(s.SolidLateralNetThetaFromPointer(ptrMax, true), Stroke.SolidLateralNetMaxTheta, 1e-3f),
                $"{kind}：圆心角上限 330°", file: "Solid2");

            // 手动 120°：顶点与起始边不动，外弧端点 / 包围盒实时跟随，辅助外接覆盖完整扇形/扇环。
            float theta120 = ToRad(120f);
            s.SetSolidLateralNetTheta(theta120);
            var net120 = s.SolidLateralNetLocal();
            Check.True(Near(net120.Theta, theta120, 1e-4f) && Near(s.FuncParamB, theta120, 1e-4f)
                       && Vector2.Distance(net120.Apex, net0.Apex) < 0.01f
                       && Near(net120.StartAngle, net0.StartAngle, 1e-4f)
                       && Near(net120.EndAngle, net0.StartAngle - theta120, 1e-4f)
                       && Vector2.Distance(SelectionHandles.ShapeHandleLocal(s, ShapeHandle.SolidNetTheta),
                           net120.Apex + new Vector2(MathF.Cos(net120.EndAngle), MathF.Sin(net120.EndAngle)) * net120.OuterRadius) < 0.01f,
                $"{kind}：手动 120° 只改圆心角，顶点 / 起始右母线边不动", file: "Solid2");
            var aux = s.Solid2AuxBoundsLocal();
            var handle120 = SelectionHandles.ShapeHandleLocal(s, ShapeHandle.SolidNetTheta);
            Check.True(!aux.IsEmpty && aux.Contains(handle120.X, handle120.Y)
                       && aux.Contains(net120.Bounds.MinX, net120.Bounds.MinY)
                       && aux.Contains(net120.Bounds.MaxX, net120.Bounds.MaxY),
                $"{kind}：调整圆心角后 Solid2AuxBoundsLocal 覆盖完整扇形/扇环与新端点", file: "Solid2");
            var keepFrame = new RectF { MinX = 120f, MinY = 90f, MaxX = 360f, MaxY = 330f };
            var keep = InkEngine.InkEngine.UnifiedPanelKeepOut(s, keepFrame);
            Check.True(keep.Contains(net120.Bounds.MaxX, net120.Bounds.MinY)
                       && keep.Contains(net120.Bounds.MinX, net120.Bounds.MaxY),
                $"{kind}：UnifiedPanelKeepOut 随圆心角实时覆盖新展开范围", file: "Solid2");

            // 存档往返 + Clone + 旧值负数/零/NaN 自动公式回退。
            byte[] blob = InkSerializer.SaveStrokes(new[] { s });
            Check.True(BitConverter.ToInt32(blob, 4) == InkSerializer.FormatVersion, $"{kind}：圆心角复用 FuncParamB，不升存档版本", file: "InkSerializer");
            var back = InkSerializer.LoadStrokes(blob, out _)[0];
            Check.True(back.Solid2Schema && back.SolidLateralNetOn
                       && Near(back.FuncParamB, theta120, 1e-4f)
                       && Near(back.SolidLateralNetLocal().Theta, theta120, 1e-4f)
                       && SelectionHandles.ShapeHandlesOf(back, hs) == wantHandles
                       && hs[wantHandles - 1] == ShapeHandle.SolidNetTheta,
                $"{kind}：手动圆心角随 FuncParamB 存档往返完整保留", file: "InkSerializer");
            Check.True(Near(s.Clone().SolidLateralNetLocal().Theta, theta120, 1e-4f),
                $"{kind}：Clone 复制手动圆心角", file: "Solid2");

            var legacy = MakeRevolution(kind);
            legacy.SetSolidLateralNet(true);
            float autoTheta = legacy.SolidLateralNetLocal().Theta;
            foreach (float bad in new[] { float.NaN, 0f, -0.5f })
            {
                legacy.FuncParamB = bad;
                Check.True(Near(legacy.SolidLateralNetLocal().Theta, autoTheta, 1e-4f),
                    $"{kind}：FuncParamB={bad} 时回退自动公式 θ = 2πr/l", file: "Solid2");
            }

            // 拖动提交（ApplyGeometry 写 FuncParamB）→ 一步撤销 / 重做。
            var doc = new InkDocument();
            var fresh = MakeRevolution(kind);
            fresh.SetSolidLateralNet(true);
            doc.AddStroke(fresh);
            doc.ClearHistory();
            float freshAuto = fresh.SolidLateralNetLocal().Theta;
            var pts = new[]
            {
                new Vector2(fresh.Points[0].X, fresh.Points[0].Y),
                new Vector2(fresh.Points[1].X, fresh.Points[1].Y),
            };
            bool applied = doc.ApplyGeometry(fresh, pts, null, null, null, null, null, null, theta120);
            Check.True(applied && Near(fresh.FuncParamB, theta120, 1e-4f) && doc.UndoDepth == 1
                       && Near(fresh.SolidLateralNetLocal().Theta, theta120, 1e-4f),
                $"{kind}：圆心角拖动提交一步撤销", file: "EditAction");
            Check.True(doc.Undo() && float.IsNaN(fresh.FuncParamB)
                       && Near(fresh.SolidLateralNetLocal().Theta, freshAuto, 1e-4f),
                $"{kind}：撤销回到自动圆心角（FuncParamB = NaN）", file: "EditAction");
            Check.True(doc.Redo() && Near(fresh.FuncParamB, theta120, 1e-4f),
                $"{kind}：重做回到手动 120°", file: "EditAction");
        }
    }

    [UnitTest]
    internal static void Solid2_TriPyramid_Presets_HullVisibility_And_Fallback()
    {
        var s = MakePrism(StrokeKind.Pyramid, 3);
        Check.True(!s.IsFreeTriPyramid && s.Points.Count == 3, "标准 3 点三棱锥保持旧格式", file: "Solid2");
        Span<ShapeHandle> hs = stackalloc ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(s, hs);
        Check.True(hn == 4 && hs[0] == ShapeHandle.SolidTriA && hs[1] == ShapeHandle.SolidTriB
                   && hs[2] == ShapeHandle.SolidTriC && hs[3] == ShapeHandle.SolidTriP,
            "三棱锥 4 颗顶点手柄 A/B/C/P", file: "Solid2");
        var tv0 = s.TriPyramidVerticesLocal();
        Check.True(tv0.Length == 4
                   && Vector2.Distance(tv0[0], s.PrismBaseLocal()[0]) < 0.01f
                   && Vector2.Distance(tv0[3], s.PrismApexLocal()) < 0.01f,
            "标准三棱锥四顶点由底面三角形与顶点派生", file: "Solid2");

        // 1) 侧棱垂底 (PA⊥面)：A 左后、B 前右、C 右后，P 在 A 正上方；高线垂足 = A。
        var pts2 = s.TriPyramidPresetPointsLocal(Stroke.TriPyramidPreset.LateralPerpendicular);
        Check.Equal(4, pts2.Length, file: "Solid2");
        s.SetPoints(pts2);
        Check.True(s.IsFreeTriPyramid, "预设切换后进入自由四顶点模式", file: "Solid2");
        var a = pts2[0]; var b = pts2[1]; var c = pts2[2]; var p = pts2[3];
        Check.True(a.X < c.X && a.Y < b.Y && c.Y < b.Y
                   && Near(p.X, a.X, 0.01f) && p.Y < a.Y,
            "侧棱垂底：A 左后 / B 前右 / C 右后，P 严格落在 A 正上方", file: "Solid2");
        Check.True(Vector2.Distance(s.PrismHeightFootLocal(), a) < 0.01f,
            "侧棱垂底：开启高线时垂足就在 A 点", file: "Solid2");
        Check.True(Vector2.Distance(s.PrismBaseLocal()[0], a) < 0.01f
                   && Vector2.Distance(s.PrismBaseLocal()[1], b) < 0.01f
                   && Vector2.Distance(s.PrismBaseLocal()[2], c) < 0.01f
                   && Vector2.Distance(s.PrismApexLocal(), p) < 0.01f,
            "自由模式：PrismBaseLocal / PrismApexLocal 直接读 A/B/C/P", file: "Solid2");
        Check.Equal(6, s.PrismEdgeMidpointsLocal().Length, file: "Solid2");
        var anchors = new List<(Vector2 Pos, ShapeAnchorKind Kind)>();
        ShapeAnchorSnap.CollectAnchors(s, anchors);
        Check.True(anchors.FindAll(x => x.Kind == ShapeAnchorKind.Vertex).Count == 4
                   && anchors.FindAll(x => x.Kind == ShapeAnchorKind.Midpoint).Count == 6
                   && anchors.FindAll(x => x.Kind == ShapeAnchorKind.Center).Count == 1,
            "自由四顶点三棱锥：4 顶点 + 6 棱中点 + 1 底心接入 ShapeAnchorSnap", file: "ShapeAnchorSnap");
        int vis2 = s.PrismFamilyEdges(false).Count, hid2 = s.PrismFamilyEdges(true).Count;
        Check.True(vis2 + hid2 == 6 && vis2 == 5 && hid2 == 1,
            $"凸包四边形：5 实 1 虚（底边对角线虚线、侧棱实线）实际 {vis2}/{hid2}", file: "Solid2");

        // 2) 墙角三棱锥：O 为墙角，三条棱两两垂直按斜二测张开，内部 3 条棱自动虚线。
        var sWall = MakePrism(StrokeKind.Pyramid, 3);
        var wall = sWall.TriPyramidPresetPointsLocal(Stroke.TriPyramidPreset.WallCorner);
        sWall.SetPoints(wall);
        var o = wall[0]; var ax = wall[1]; var by = wall[2]; var cz = wall[3];
        var vx = ax - o; var vy = by - o; var vz = cz - o;
        Check.True(vx.X < 0f && vx.Y > 0f && MathF.Abs(vy.Y) < 0.01f && vy.X > 0f
                   && MathF.Abs(vz.X) < 0.01f && vz.Y < 0f,
            "墙角构型：OA 斜向左前 / OB 水平向右 / OC 竖直向上", file: "Solid2");
        Check.True(Near(vx.Length() / vy.Length(), Stroke.SpaceCoordStandard135XScale, 0.01f)
                   && Near(vz.Length(), vy.Length(), 0.01f),
            "墙角构型：三棱按斜二测标准比例（0.65× / 1× / 1×）张开", file: "Solid2");
        Check.Equal(3, sWall.PrismFamilyEdges(true).Count, file: "Solid2");
        Check.Equal(3, sWall.PrismFamilyEdges(false).Count, file: "Solid2");
        Check.True(Vector2.Distance(sWall.PrismHeightFootLocal(), o) < 0.01f,
            "墙角构型：高线垂足在墙角 O", file: "Solid2");
        var (wc, wr) = sWall.PrismCircumsphereLocal();
        var wantWc = (ax + by + cz - o) * 0.5f;
        float maxD = 0f;
        foreach (var vv in wall) maxD = MathF.Max(maxD, Vector2.Distance(wc, vv));
        Check.True(Vector2.Distance(wc, wantWc) < 0.01f && Near(wr, maxD, 0.01f) && wr > 1f,
            "墙角构型：外接球心按墙角长方体体对角线中点、半径覆盖四顶点", file: "Solid2");

        // 3) 侧面垂底：P 严格落在底面后边（BC）中点正上方。
        var sSide = MakePrism(StrokeKind.Pyramid, 3);
        var side = sSide.TriPyramidPresetPointsLocal(Stroke.TriPyramidPreset.SideFacePerpendicular);
        sSide.SetPoints(side);
        var bcMid = (side[1] + side[2]) * 0.5f;
        Check.True(Near(side[3].X, bcMid.X, 0.01f) && side[3].Y < bcMid.Y,
            "侧面垂底：顶点 P 在后边 BC 中点正上方", file: "Solid2");
        Check.True(Vector2.Distance(sSide.PrismHeightFootLocal(), bcMid) < 0.01f,
            "侧面垂底：高线垂足在后边中点", file: "Solid2");
        var hidSide = sSide.PrismFamilyEdges(true);
        Check.True(sSide.PrismFamilyEdges(false).Count == 5 && hidSide.Count == 1
                   && hidSide[0].Pts.Count == 2
                   && Vector2.Distance(hidSide[0].Pts[0], side[1]) < 0.01f
                   && Vector2.Distance(hidSide[0].Pts[1], side[2]) < 0.01f,
            "侧面垂底：后边 BC 作为凸包内底边画虚线", file: "Solid2");

        // 4) 正三棱锥：还原标准 3 点模式，顶点在底心正上方。
        var regular = sSide.TriPyramidPresetPointsLocal(Stroke.TriPyramidPreset.Regular);
        Check.Equal(3, regular.Length, file: "Solid2");
        sSide.SetPoints(regular);
        Check.True(!sSide.IsFreeTriPyramid && sSide.PrismSidesClamped == 3
                   && Near(sSide.PrismApexLocal().X, sSide.PrismBaseCenterLocal().X, 0.01f)
                   && sSide.PrismApexLocal().Y < sSide.PrismBaseCenterLocal().Y,
            "正三棱锥：回到 3 点标准模式且顶点在底心正上方", file: "Solid2");

        // 凸包为三角形且内部点是顶点 P：3 条侧棱全实线（俯视顶视）。
        var apexIn = new[]
        {
            new Vector2(0f, 0f), new Vector2(240f, 0f),
            new Vector2(120f, 220f), new Vector2(120f, 80f),
        };
        Span<bool> hidden6 = stackalloc bool[6];
        Stroke.FillFreeTriPyramidEdgeHidden(apexIn, hidden6);
        int hiddenApexIn = 0;
        foreach (bool hb in hidden6) if (hb) hiddenApexIn++;
        Check.Equal(0, hiddenApexIn, file: "Solid2");

        // 切换 4/5/6 棱：自动折回标准 3 点，一步撤销无损恢复自由 4 点。
        var doc = new InkDocument();
        var free = MakePrism(StrokeKind.Pyramid, 3);
        var freePts = free.TriPyramidPresetPointsLocal(Stroke.TriPyramidPreset.WallCorner);
        free.SetPoints(freePts);
        var collapsed = free.CollapseFreeTriPyramidPointsLocal();
        doc.AddStroke(free);
        doc.ClearHistory();
        string wallVisibleSig = EdgeSignature(free.PrismFamilyEdges(false));
        string wallHiddenSig = EdgeSignature(free.PrismFamilyEdges(true));
        var act = new SetConicPropAction(free, SetConicPropAction.Prop.PrismSides, 5);
        Check.True(act.HasChange, "三棱锥 3→5 棱应有变更", file: "EditAction");
        act.Redo(doc);
        doc.CommitInteractive(act);
        Check.True(free.PrismSidesClamped == 5 && free.Points.Count == 3 && !free.IsFreeTriPyramid
                   && free.PrismBaseLocal().Length == 5 && doc.UndoDepth == 1,
            "自由四顶点切到 5 棱：自动折回标准底面框 3 点", file: "Solid2");
        for (int i = 0; i < 3; i++)
            Check.True(Vector2.Distance(new Vector2(free.Points[i].X, free.Points[i].Y), collapsed[i]) < 0.01f,
                $"折回后第 {i} 个控制点等于折叠结果", file: "Solid2");
        Check.True(doc.Undo() && free.PrismSidesClamped == 3 && free.Points.Count == 4
                   && free.IsFreeTriPyramid
                   && Vector2.Distance(free.PrismBaseLocal()[0], wall[0]) < 0.01f
                   && Vector2.Distance(free.PrismApexLocal(), wall[3]) < 0.01f
                   && EdgeSignature(free.PrismFamilyEdges(false)) == wallVisibleSig
                   && EdgeSignature(free.PrismFamilyEdges(true)) == wallHiddenSig,
            "撤销 3→5 棱：无损恢复自由四顶点与原实虚棱", file: "EditAction");
        Check.True(doc.Redo() && free.PrismSidesClamped == 5 && free.Points.Count == 3,
            "重做 3→5 棱：再次折回 3 点", file: "EditAction");
        Check.True(doc.Undo() && free.IsFreeTriPyramid, "撤销回自由四顶点", file: "EditAction");

        // 存档往返 / Clone：4 点 + 消隐一致。
        byte[] blob = InkSerializer.SaveStrokes(new[] { free });
        Check.True(BitConverter.ToInt32(blob, 4) == InkSerializer.FormatVersion, "自由四顶点沿用 v47 布局，不升版本", file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.IsFreeTriPyramid && back.Points.Count == 4
                   && Vector2.Distance(back.PrismApexLocal(), wall[3]) < 0.01f
                   && EdgeSignature(back.PrismFamilyEdges(false)) == wallVisibleSig
                   && EdgeSignature(back.PrismFamilyEdges(true)) == wallHiddenSig,
            "自由四顶点三棱锥存档往返保留 4 顶点与实虚棱消隐", file: "InkSerializer");
        var clone = free.Clone();
        Check.True(clone.IsFreeTriPyramid && clone.Points.Count == 4
                   && Vector2.Distance(clone.PrismBaseLocal()[1], wall[1]) < 0.01f,
            "Clone 复制自由四顶点三棱锥", file: "Solid2");

        // 统一面板：三棱锥（3 棱）在「更多」追加 4 个高考构型动作，非三棱锥保持原 5 行。
        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1100f, MaxY = 800f };
        var frame = new RectF { MinX = 300f, MinY = 300f, MaxX = 500f, MaxY = 420f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SolidPrism, frame, 1f, vp, 0, false,
            true, true, default, free);
        Check.True(L.MoreCount == 10
                   && L.MoreIds[5] == ContextItemId.SolidTriPresetRegular
                   && L.MoreIds[6] == ContextItemId.SolidTriPresetLateralPerp
                   && L.MoreIds[7] == ContextItemId.SolidTriPresetWallCorner
                   && L.MoreIds[8] == ContextItemId.SolidTriPresetSidePerp
                   && L.MoreIds[9] == ContextItemId.VertexLabels
                   && UnifiedShapePanel.KindOf(ContextItemId.SolidTriPresetRegular) == ContextItemKind.Action
                   && UnifiedShapePanel.KindOf(ContextItemId.SolidTriPresetWallCorner) == ContextItemKind.Action,
            "统一面板：三棱锥溢出弹层 5 原有 + 4 高考构型动作 + 顶点字母", file: "Solid2");
        foreach (var id in new[]
        {
            ContextItemId.SolidTriPresetRegular, ContextItemId.SolidTriPresetLateralPerp,
            ContextItemId.SolidTriPresetWallCorner, ContextItemId.SolidTriPresetSidePerp,
        })
            Check.True(UnifiedShapePanel.TooltipTitle(id).Length > 0
                       && UnifiedShapePanel.TooltipNote(id).Length > 0
                       && UnifiedShapePanel.ToggleLabel(id).Length > 0,
                $"三棱锥构型动作 {id} 应有标题 / 说明 / 标签", file: "Tooltip");
        var prism = MakePrism(StrokeKind.Prism, 4);
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SolidPrism, frame, 1f, vp, 0, false,
            true, true, default, prism);
        Check.Equal(6, L.MoreCount, file: "Solid2");
    }
}
