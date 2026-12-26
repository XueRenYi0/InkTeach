// [职责] P1 阶段 2 空间直角坐标系纯逻辑回归：建系吸附 / 立体锚点 / 装饰开关 / 标准斜二测 135° / 撤销与存档往返。
// [测试] --unittest SpaceCoord2

using System;
using System.Collections.Generic;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsSpaceCoord2
{
    private static bool Near(float a, float b, float tol = 0.01f) => MathF.Abs(a - b) <= tol;

    private static bool Near2(Vector2 a, Vector2 b, float tol = 0.05f)
        => Near(a.X, b.X, tol) && Near(a.Y, b.Y, tol);

    private static Stroke MakeCuboid(float w = 260f, float h = 180f, float depth = 100f)
    {
        var s = new Stroke
        {
            Tool = Tool.Cuboid, Kind = StrokeKind.Cuboid,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.SetCuboidFront(100f, 100f, 100f + w, 100f + h);
        s.SetCuboidDepth(100f + w, 100f - depth);
        return s;
    }

    private static Stroke MakePrism(StrokeKind kind = StrokeKind.Prism, int sides = 4)
    {
        var s = new Stroke
        {
            Tool = kind == StrokeKind.Pyramid ? Tool.Pyramid
                 : kind == StrokeKind.Frustum ? Tool.Frustum : Tool.Prism,
            Kind = kind,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(100f, 320f, 1f, 0);
        s.SetPrismBase(100f, 300f, 420f, 430f);
        s.SetPrismApex(260f, 120f);
        s.SetPrismSides(sides);
        return s;
    }

    private static Stroke MakeRevolution(StrokeKind kind)
    {
        var s = new Stroke
        {
            Tool = kind == StrokeKind.Cylinder ? Tool.Cylinder : Tool.Cone,
            Kind = kind,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(120f, 80f, 1f, 0);
        s.SetSolidBox(120f, 80f, 380f, 340f);
        return s;
    }

    private static Stroke MakeSpaceCoord()
    {
        var s = new Stroke
        {
            Tool = Tool.SpaceCoordinate, Kind = StrokeKind.SpaceCoordinate,
            Color = new Color4(0.1f, 0.2f, 0.5f, 1f), Width = 4f,
        };
        s.AddPoint(200f, 420f, 1f, 0);
        s.SetSpaceAxisBox(200f, 420f, 460f, 200f);
        s.PrepareSpaceCoordEdit();      // 与 Engine.BeginShapeAt 新对象同口径：schema + 轴标默认开
        return s;
    }

    private static bool HasAnchor(List<(Vector2 Pos, ShapeAnchorKind Kind)> list,
                                  Vector2 pos, ShapeAnchorKind kind)
        => list.Exists(a => a.Kind == kind && Vector2.Distance(a.Pos, pos) < 0.05f);

    [UnitTest]
    internal static void SpaceCoord2_Snap_Cuboid_Prism_Pyramid_Revolution()
    {
        // ---- 长方体：底面角点（经典背面左下 D）→ 吸原点 + 三条自然棱方向 ----
        var cuboid = MakeCuboid();
        var cub = cuboid.CuboidVerticesLocal();
        var vD = cub[7];                // 背面左下底角 D
        var vFrontLeft = cub[3];
        var vBackRight = cub[6];
        var cuboidDoc = new InkDocument();
        cuboidDoc.AddStroke(cuboid);
        Check.True(ShapeAnchorSnap.TrySnapSpaceCoordOrigin(cuboidDoc, null, vD + new Vector2(3f, -2f), 12f,
            out var origin, out var dx, out var dy, out var dz, out bool hasAxes),
            "长方体 D 角附近应吸附原点", file: "SpaceCoord2");
        Check.True(Near2(origin, vD) && hasAxes, "长方体底面角点应吸到精确顶点并提取三轴方向", file: "SpaceCoord2");
        Check.True(Near(dx.X, -MathF.Sqrt(0.5f), 0.01f) && Near(dx.Y, MathF.Sqrt(0.5f), 0.01f)
                   && Near2(dy, new Vector2(1f, 0f)) && Near2(dz, new Vector2(0f, -1f)),
            "长方体底面角点三轴：x 左下 135° / y 右 / z 上", file: "SpaceCoord2");
        Check.True(dx.X < 0f && dx.Y > 0f && dy.X > 0f && dz.Y < 0f,
            "三轴构成右手系斜二测视角", file: "SpaceCoord2");

        // 底面中心：只吸原点，不强行给三轴方向。
        var baseCenter = (vFrontLeft + vBackRight) * 0.5f;
        Check.True(ShapeAnchorSnap.TrySnapSpaceCoordOrigin(cuboidDoc, null, baseCenter + new Vector2(2f, 2f), 12f,
            out var centerO, out _, out _, out _, out bool centerAxes), "长方体底面中心应吸附", file: "SpaceCoord2");
        Check.True(Near2(centerO, baseCenter) && !centerAxes, "底面中心只吸原点、不提取棱方向", file: "SpaceCoord2");
        Check.True(!ShapeAnchorSnap.TrySnapSpaceCoordOrigin(cuboidDoc, null, vD + new Vector2(40f, 40f), 12f,
            out _, out _, out _, out _, out _), "超出吸附半径不吸附", file: "SpaceCoord2");
        Check.True(!ShapeAnchorSnap.TrySnapSpaceCoordOrigin(cuboidDoc, cuboid, vD, 12f,
            out _, out _, out _, out _, out _), "exclude 自己的对象不吸附", file: "SpaceCoord2");

        // ---- 直棱柱：四个底面顶点都吸原点并沿自然棱方向提取 ----
        var prism = MakePrism(StrokeKind.Prism, 4);
        var pb = prism.PrismBaseLocal();
        var prismDoc = new InkDocument();
        prismDoc.AddStroke(prism);
        for (int k = 0; k < pb.Length; k++)
        {
            int prev = (k + pb.Length - 1) % pb.Length;
            int next = (k + 1) % pb.Length;
            var e1 = pb[next] - pb[k];
            var e2 = pb[prev] - pb[k];
            // 水平边为 y（右），斜边为 x（朝左下 / 前）。
            bool e1Horizontal = MathF.Abs(e1.Y) <= MathF.Abs(e2.Y);
            var yEdge = e1Horizontal ? e1 : e2;
            var xEdge = e1Horizontal ? e2 : e1;
            if (yEdge.X < 0f) yEdge = -yEdge;
            if (xEdge.Y < xEdge.X) xEdge = -xEdge;     // (-1,+1) 方向点积为正 = 朝左下
            var wantX = Vector2.Normalize(xEdge);
            var wantY = Vector2.Normalize(yEdge);
            bool hit = ShapeAnchorSnap.TrySnapSpaceCoordOrigin(prismDoc, null, pb[k] + new Vector2(2f, 1f), 12f,
                out var po, out var pdx, out var pdy, out var pdz, out bool pAxes);
            Check.True(hit && Near2(po, pb[k]) && pAxes, $"直四棱柱底面顶点 {k} 吸附原点并提取三轴", file: "SpaceCoord2");
            Check.True(Vector2.Dot(pdx, wantX) > 0.99f && Vector2.Dot(pdy, wantY) > 0.99f
                       && Near2(pdz, new Vector2(0f, -1f)),
                $"直四棱柱底面顶点 {k} 三轴沿自然棱方向 {k}", file: "SpaceCoord2");
        }
        var pCenter = prism.PrismBaseCenterLocal();
        Check.True(ShapeAnchorSnap.TrySnapSpaceCoordOrigin(prismDoc, null, pCenter, 12f,
            out var pc, out _, out _, out _, out bool pcAxes) && Near2(pc, pCenter) && !pcAxes,
            "棱柱底面中心只吸原点", file: "SpaceCoord2");

        // 斜棱柱不强行提取自然棱方向
        var skew = MakePrism(StrokeKind.Prism, 4);
        skew.SetPrismApex(320f, 120f);
        var skewDoc = new InkDocument();
        skewDoc.AddStroke(skew);
        var skewBase = skew.PrismBaseLocal();
        Check.True(ShapeAnchorSnap.TrySnapSpaceCoordOrigin(skewDoc, null, skewBase[0], 12f,
            out var skO, out _, out _, out _, out bool skAxes) && Near2(skO, skewBase[0]) && !skAxes,
            "斜棱柱底面顶点只吸原点、不锁自然棱方向", file: "SpaceCoord2");

        // ---- 棱锥 / 棱台：底面中心 / 顶点吸附，暂不提取三轴 ----
        foreach (var kind in new[] { StrokeKind.Pyramid, StrokeKind.Frustum })
        {
            var solid = MakePrism(kind, 4);
            var doc = new InkDocument();
            doc.AddStroke(solid);
            var b = solid.PrismBaseLocal();
            Check.True(ShapeAnchorSnap.TrySnapSpaceCoordOrigin(doc, null, b[2] + new Vector2(1f, 1f), 12f,
                out var vo, out _, out _, out _, out bool vAxes) && Near2(vo, b[2]) && !vAxes,
                $"{kind} 底面顶点吸附原点", file: "SpaceCoord2");
            Check.True(ShapeAnchorSnap.TrySnapSpaceCoordOrigin(doc, null, solid.PrismBaseCenterLocal(), 12f,
                out var co, out _, out _, out _, out bool cAxes) && Near2(co, solid.PrismBaseCenterLocal()) && !cAxes,
                $"{kind} 底面中心吸附原点", file: "SpaceCoord2");
        }

        // ---- 圆柱 / 圆锥：底面圆心吸附原点 ----
        foreach (var kind in new[] { StrokeKind.Cylinder, StrokeKind.Cone })
        {
            var solid = MakeRevolution(kind);
            var (cx, _, bottomCy, _, _) = solid.SolidEllipsesLocal();
            var want = new Vector2(cx, bottomCy);
            var doc = new InkDocument();
            doc.AddStroke(solid);
            Check.True(ShapeAnchorSnap.TrySnapSpaceCoordOrigin(doc, null, want + new Vector2(2f, -1f), 12f,
                out var o2, out _, out _, out _, out bool axes2) && Near2(o2, want) && !axes2,
                $"{kind} 底面中心吸附原点", file: "SpaceCoord2");
        }
    }

    [UnitTest]
    internal static void SpaceCoord2_PrismFamily_Anchors_VerticesMidpoints()
    {
        foreach (var kind in new[] { StrokeKind.Prism, StrokeKind.Pyramid, StrokeKind.Frustum })
        {
            var s = MakePrism(kind, 4);
            var anchors = new List<(Vector2 Pos, ShapeAnchorKind Kind)>();
            ShapeAnchorSnap.CollectAnchors(s, anchors);
            var b = s.PrismBaseLocal();
            int sides = b.Length;
            for (int i = 0; i < sides; i++)
            {
                Check.True(HasAnchor(anchors, b[i], ShapeAnchorKind.Vertex),
                    $"{kind} 底面顶点 {i} 应为 Vertex 锚点", file: "Anchor");
                var baseMid = (b[i] + b[(i + 1) % sides]) * 0.5f;
                Check.True(HasAnchor(anchors, baseMid, ShapeAnchorKind.Midpoint),
                    $"{kind} 底棱中点 {i} 应为 Midpoint 锚点", file: "Anchor");
            }
            Check.True(HasAnchor(anchors, s.PrismBaseCenterLocal(), ShapeAnchorKind.Center),
                $"{kind} 底面中心应为 Center 锚点", file: "Anchor");
            if (kind == StrokeKind.Pyramid)
            {
                var apex = s.PrismApexLocal();
                Check.True(HasAnchor(anchors, apex, ShapeAnchorKind.Vertex),
                    "棱锥顶点应为 Vertex 锚点", file: "Anchor");
                for (int i = 0; i < sides; i++)
                    Check.True(HasAnchor(anchors, (b[i] + apex) * 0.5f, ShapeAnchorKind.Midpoint),
                        $"棱锥侧棱中点 {i} 应为 Midpoint 锚点", file: "Anchor");
            }
            else
            {
                var top = s.PrismTopLocal();
                for (int i = 0; i < sides; i++)
                {
                    Check.True(HasAnchor(anchors, top[i], ShapeAnchorKind.Vertex),
                        $"{kind} 顶面顶点 {i} 应为 Vertex 锚点", file: "Anchor");
                    Check.True(HasAnchor(anchors, (b[i] + top[i]) * 0.5f, ShapeAnchorKind.Midpoint),
                        $"{kind} 侧棱中点 {i} 应为 Midpoint 锚点", file: "Anchor");
                }
            }
            // 通用点吸附也能吸到棱中点（Midpoint 优先级最低但仍有命中）。
            var doc = new InkDocument();
            doc.AddStroke(s);
            var mid = (b[0] + b[1]) * 0.5f;
            Check.True(ShapeAnchorSnap.TrySnap(doc, null, mid, 8f, out var snapped, out var snapKind)
                       && Near2(snapped, mid) && snapKind == ShapeAnchorKind.Midpoint,
                $"{kind} 公共吸附命中底棱中点", file: "Anchor");
        }
        var pv = ShapePreview.Create(Array.Find(ShapeCatalog.All, p => p.Tool == Tool.SpaceCoordinate));
        Check.True(pv.Kind == StrokeKind.SpaceCoordinate && pv.Points.Count == 4 && pv.PreviewNoAux,
            "空间坐标系缩略图保持极简 4 点并跳过轴标/刻度/坐标面", file: "ShapePreview");
    }

    [UnitTest]
    internal static void SpaceCoord2_Toggles_Standard135_UndoRedo_AndPanel()
    {
        var s = MakeSpaceCoord();
        Check.True(s.SpaceCoordSchema && s.SpaceCoordShowLabels
                   && !s.SpaceCoordShowXoyPlane && !s.SpaceCoordShowNegAxes && !s.SpaceCoordShowUnitTicks,
            "空间坐标系默认干净：只开轴标，坐标面/负半轴/刻度全关", file: "SpaceCoord2");
        Check.True(UnifiedShapePanel.KindOf(s) == PilotKind.SpaceCoordinate, "空间坐标系 → PilotKind.SpaceCoordinate", file: "Panel");

        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1200f, MaxY = 800f };
        var frame = new RectF { MinX = 500f, MinY = 300f, MaxX = 760f, MaxY = 560f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SpaceCoordinate, frame, 1f, vp, 0, false, true, moreOpen: true);
        Check.True(L.ItemCount == 9 && L.Ids[0] == ContextItemId.Collapse
                   && L.Ids[1] == ContextItemId.SpaceLabels && L.Ids[2] == ContextItemId.SpaceXoyPlane
                   && L.Ids[3] == ContextItemId.MoreMath && L.Ids[4] == ContextItemId.Separator
                   && L.Ids[5] == ContextItemId.GenericColor && L.Ids[8] == ContextItemId.GenericMore,
            "主行 [收起][轴标 x/y/z][xOy 坐标面][更多] + 通用区", file: "Panel");
        Check.True(L.MoreCount == 3 && L.MoreIds[0] == ContextItemId.SpaceNegAxes
                   && L.MoreIds[1] == ContextItemId.SpaceUnitTicks
                   && L.MoreIds[2] == ContextItemId.SpaceStandard135,
            "溢出弹层 3 行：负半轴虚线 / 单位刻度 / 标准斜二测 135°", file: "Panel");
        Check.True(UnifiedShapePanel.KindOf(ContextItemId.SpaceLabels) == ContextItemKind.Toggle
                   && UnifiedShapePanel.KindOf(ContextItemId.SpaceXoyPlane) == ContextItemKind.Toggle
                   && UnifiedShapePanel.KindOf(ContextItemId.SpaceNegAxes) == ContextItemKind.Toggle
                   && UnifiedShapePanel.KindOf(ContextItemId.SpaceUnitTicks) == ContextItemKind.Toggle
                   && UnifiedShapePanel.KindOf(ContextItemId.SpaceStandard135) == ContextItemKind.Action,
            "面板条目类型：四开关 + 一动作", file: "Panel");
        Check.True(UnifiedShapePanel.ToggleLabel(s, ContextItemId.SpaceLabels) == "轴标 x/y/z"
                   && UnifiedShapePanel.ToggleLabel(s, ContextItemId.SpaceXoyPlane) == "xOy 坐标面"
                   && UnifiedShapePanel.ToggleLabel(s, ContextItemId.SpaceNegAxes) == "负半轴虚线"
                   && UnifiedShapePanel.ToggleLabel(s, ContextItemId.SpaceUnitTicks) == "单位刻度"
                   && UnifiedShapePanel.ToggleLabel(s, ContextItemId.SpaceStandard135) == "标准斜二测 135°",
            "空间坐标系条目标签规范", file: "Panel");
        Check.True(UnifiedShapePanel.IsToggleOn(s, ContextItemId.SpaceLabels)
                   && !UnifiedShapePanel.IsToggleOn(s, ContextItemId.SpaceXoyPlane)
                   && !UnifiedShapePanel.IsToggleOn(s, ContextItemId.SpaceNegAxes)
                   && !UnifiedShapePanel.IsToggleOn(s, ContextItemId.SpaceUnitTicks),
            "面板开关读数与对象字段同源", file: "Panel");
        foreach (var id in new[]
        {
            ContextItemId.SpaceLabels, ContextItemId.SpaceXoyPlane, ContextItemId.SpaceNegAxes,
            ContextItemId.SpaceUnitTicks, ContextItemId.SpaceStandard135,
        })
            Check.True(UnifiedShapePanel.TooltipTitle(id).Length > 0 && UnifiedShapePanel.TooltipNote(id).Length > 0,
                $"空间坐标系条目 {id} 应有悬停提示标题与说明", file: "Tooltip");

        // 四个开关各自一步撤销 / 重做。
        var doc = new InkDocument();
        doc.AddStroke(s);
        doc.ClearHistory();
        void Toggle(SetConicPropAction.Prop prop, bool want, string name)
        {
            var act = new SetConicPropAction(s, prop, want);
            Check.True(act.HasChange, $"{name}应有变更", file: "EditAction");
            act.Redo(doc);
            doc.CommitInteractive(act);
            Check.True(doc.Undo() && s.SpaceCoordSchema && s.SpaceCoordShowLabels,
                $"{name}撤销一步", file: "EditAction");
            Check.True(doc.Redo(), $"{name}重做", file: "EditAction");
        }
        Toggle(SetConicPropAction.Prop.SpaceXoyPlane, true, "xOy 坐标面");
        Check.True(s.SpaceCoordShowXoyPlane && s.FuncShowFormula, "xOy 坐标面映射到 FuncShowFormula", file: "SpaceCoord2");
        Toggle(SetConicPropAction.Prop.SpaceNegAxes, true, "负半轴虚线");
        Check.True(s.SpaceCoordShowNegAxes && s.FuncShowInverse, "负半轴映射到 FuncShowInverse", file: "SpaceCoord2");
        Toggle(SetConicPropAction.Prop.SpaceUnitTicks, true, "单位刻度");
        Check.True(s.SpaceCoordShowUnitTicks && s.FuncShowInterval, "单位刻度映射到 FuncShowInterval", file: "SpaceCoord2");
        Toggle(SetConicPropAction.Prop.SpaceLabels, false, "轴标 x/y/z");
        Check.True(!s.SpaceCoordShowLabels && !s.ShowAxes, "轴标映射到 ShowAxes", file: "SpaceCoord2");
        // 恢复轴标开：直接走属性 setter 后确认显示位。
        s.SetSpaceCoordShowLabels(true);

        // 标准斜二测 135° 动作：原点不动，y 右 / z 上 / x 左下 135°，x ≈ 0.65 × y/z。
        var oldPts = s.SpaceAxisPointsLocal();
        var a0 = oldPts[0];
        var act135 = new SetSpaceCoordStandard135Action(s);
        Check.True(act135.HasChange, "非标准姿态应产生规整变更", file: "EditAction");
        act135.Redo(doc);
        doc.CommitInteractive(act135);
        var p = s.SpaceAxisPointsLocal();
        var o = new Vector2(s.Points[0].X, s.Points[0].Y);
        var xEnd = new Vector2(s.Points[1].X, s.Points[1].Y) - o;
        var yEnd = new Vector2(s.Points[2].X, s.Points[2].Y) - o;
        var zEnd = new Vector2(s.Points[3].X, s.Points[3].Y) - o;
        Check.True(Near2(o, a0) && Near2(yEnd, new Vector2(yEnd.Length(), 0f))
                   && Near2(zEnd, new Vector2(0f, -zEnd.Length())),
            "标准斜二测：原点不动、y 水平向右、z 竖直向上", file: "SpaceCoord2");
        var xDir = Vector2.Normalize(xEnd);
        Check.True(Near(xDir.X, -MathF.Sqrt(0.5f), 0.001f) && Near(xDir.Y, MathF.Sqrt(0.5f), 0.001f),
            "标准斜二测：x 轴朝左下方 135°", file: "SpaceCoord2");
        Check.True(Near(xEnd.Length(), 0.65f * yEnd.Length(), 0.05f)
                   && Near(xEnd.Length(), 0.65f * zEnd.Length(), 0.05f),
            "标准斜二测：x 长度约为 y/z 轴的 0.65×", file: "SpaceCoord2");
        Check.True(!new SetSpaceCoordStandard135Action(s).HasChange, "已是标准斜二测再规整无变更", file: "EditAction");
        var hits = new List<Stroke>();
        Check.True(doc.QueryGrid(s.PaddedBounds, hits) > 0 && hits.Contains(s),
            "规整后空间索引跟随新几何 / 新包围盒", file: "SpatialGrid");
        Check.True(doc.Undo(), "撤销标准斜二测规整", file: "EditAction");
        Check.True(Near2(new Vector2(s.Points[1].X, s.Points[1].Y), oldPts[1])
                   && Near2(new Vector2(s.Points[2].X, s.Points[2].Y), oldPts[2])
                   && Near2(new Vector2(s.Points[3].X, s.Points[3].Y), oldPts[3]),
            "撤销后恢复规整前四点", file: "SpaceCoord2");
        Check.True(doc.Redo() && Near(xEnd.Length(), 0.65f * yEnd.Length(), 0.05f),
            "重做标准斜二测规整", file: "EditAction");
        Check.True(s.PaddedBounds.Contains(o.X, o.Y) && !s.SpaceCoordDecorLocalBounds().IsEmpty,
            "装饰包围盒进入脏区 / 导出范围", file: "SpaceCoord2");
    }

    [UnitTest]
    internal static void SpaceCoord2_Persistence_RoundTrip_LegacyNormalization_Clone()
    {
        var s = MakeSpaceCoord();
        s.SetSpaceCoordShowLabels(false);
        s.SetSpaceCoordShowXoyPlane(true);
        s.SetSpaceCoordShowNegAxes(true);
        s.SetSpaceCoordShowUnitTicks(true);

        var clone = s.Clone();
        Check.True(clone.SpaceCoordSchema && !clone.SpaceCoordShowLabels
                   && clone.SpaceCoordShowXoyPlane && clone.SpaceCoordShowNegAxes
                   && clone.SpaceCoordShowUnitTicks,
            "Clone 应复制空间坐标系全部复用位", file: "SpaceCoord2");

        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4), file: "InkSerializer");
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.SpaceCoordSchema && !back.SpaceCoordShowLabels
                   && back.SpaceCoordShowXoyPlane && back.SpaceCoordShowNegAxes
                   && back.SpaceCoordShowUnitTicks,
            "空间坐标系开关应随既有字段完整往返（v47 字节布局不变）", file: "InkSerializer");

        // 旧 .inkb：schema=false，历史噪音位原样可读，但新语义默认标签开、其余关。
        var legacy = MakeSpaceCoord();
        legacy.FuncShowAreaRect = false;
        legacy.ShowAsymptotes = true;
        legacy.ShowAxes = false;
        legacy.FuncShowFormula = true;
        legacy.FuncShowInverse = true;
        legacy.FuncShowInterval = true;
        legacy.ParabolaShowDefinition = true;
        byte[] oldBlob = InkSerializer.SaveStrokes(new[] { legacy });
        var oldBack = InkSerializer.LoadStrokes(oldBlob, out _)[0];
        Check.True(!oldBack.SpaceCoordSchema && oldBack.ShowAsymptotes && !oldBack.ShowAxes
                   && oldBack.FuncShowFormula && oldBack.FuncShowInverse && oldBack.FuncShowInterval
                   && oldBack.ParabolaShowDefinition,
            "旧 .inkb 空间坐标系 raw 历史字段原样可读", file: "InkSerializer");
        Check.True(oldBack.SpaceCoordShowLabels && !oldBack.SpaceCoordShowXoyPlane
                   && !oldBack.SpaceCoordShowNegAxes && !oldBack.SpaceCoordShowUnitTicks,
            "旧 .inkb 空间坐标系无 schema 标记 → 默认只显示轴标、辅助全关", file: "SpaceCoord2");

        var legacyDoc = new InkDocument();
        legacyDoc.AddStroke(oldBack);
        legacyDoc.ClearHistory();
        var cleanAct = new SetConicPropAction(oldBack, SetConicPropAction.Prop.SpaceNegAxes, true);
        Check.True(cleanAct.HasChange, "旧空间坐标系首次点开负半轴应为关→开的有效变更", file: "EditAction");
        cleanAct.Redo(legacyDoc);
        legacyDoc.CommitInteractive(cleanAct);
        Check.True(oldBack.SpaceCoordSchema && oldBack.ShowAxes && !oldBack.ShowAsymptotes
                   && !oldBack.FuncShowFormula && oldBack.FuncShowInverse && !oldBack.FuncShowInterval
                   && !oldBack.ParabolaShowDefinition && oldBack.SpaceCoordShowNegAxes,
            "旧空间坐标系首次编辑：噪音位归零 + schema 标记 + 只保留本次打开项", file: "SpaceCoord2");
        Check.True(legacyDoc.Undo() && !oldBack.SpaceCoordShowNegAxes && oldBack.SpaceCoordShowLabels,
            "旧空间坐标系首次编辑可一步撤销，轴标保持默认显示", file: "EditAction");
    }
}
