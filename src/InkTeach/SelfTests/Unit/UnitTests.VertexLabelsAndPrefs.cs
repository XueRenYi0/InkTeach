// [职责] 收官增强 1 回归：一键顶点字母（各图形字母序 / 内容 / 外扩偏移 / 内部点 / PaddedBounds / 面板）与 ShapeDefaultPrefs（按 StrokeKind 保存 / 应用 / 清除 / 磁盘往返）。
// [测试] --unittest VertexLabels

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsVertexLabelsAndPrefs
{
    private static Stroke MakeTriangle()
    {
        var s = new Stroke
        {
            Tool = Tool.Triangle, Kind = StrokeKind.Triangle,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(0f, -100f, 1f, 0);
        s.AddPoint(-100f, 0f, 1f, 0);
        s.AddPoint(100f, 0f, 1f, 0);
        s.PreparePlaneGeom2Edit();
        return s;
    }

    private static Stroke MakeCircle()
    {
        var s = new Stroke
        {
            Tool = Tool.Circle, Kind = StrokeKind.Circle,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(200f, 200f, 1f, 0);
        s.AddPoint(300f, 200f, 1f, 0);
        s.PreparePlaneGeom2Edit();
        return s;
    }

    private static Stroke MakeCuboidRaw(bool withSchema = true)
    {
        var s = new Stroke
        {
            Tool = Tool.Cuboid, Kind = StrokeKind.Cuboid,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.SetCuboidFront(100f, 100f, 360f, 260f);
        s.SetCuboidDepth(360f, 10f);
        if (withSchema) s.SetSolidBodyDiagonal(false);
        return s;
    }

    private static Stroke MakePrismRaw(StrokeKind kind, int sides, bool withSchema = true)
    {
        var s = new Stroke
        {
            Tool = kind == StrokeKind.Pyramid ? Tool.Pyramid : kind == StrokeKind.Frustum ? Tool.Frustum : Tool.Prism,
            Kind = kind,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(100f, 300f, 1f, 0);
        s.SetPrismBase(100f, 300f, 400f, 420f);
        s.SetPrismApex(250f, 130f);
        s.PrismSides = sides;
        if (withSchema) s.SetPrismSides(sides);
        return s;
    }

    private static Stroke MakeSphereRaw(bool withSchema = true)
    {
        var s = new Stroke
        {
            Tool = Tool.Sphere, Kind = StrokeKind.Sphere,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        s.AddPoint(100f, 100f, 1f, 0);
        s.SetSolidBox(100f, 100f, 320f, 320f);
        if (withSchema) s.SetSolidSectionCircle(false);
        return s;
    }

    private static void CheckOutward(Stroke s, in VertexLabelLabelList labels, in Vector2 center, float ui, string name)
    {
        for (int i = 0; i < labels.Count; i++)
        {
            var lbl = labels[i];
            var pos = VertexLabels.CanvasPosition(lbl.Anchor, center, lbl.LeftDown, ui);
            Check.Near(VertexLabels.OffsetLogical * ui, Vector2.Distance(lbl.Anchor, pos), 0.01f);
            if (lbl.LeftDown)
            {
                var d = pos - lbl.Anchor;
                Check.True(d.X < 0f && d.Y > 0f, $"{name} 内部点字母应向左下方轻偏", file: "VertexLabels");
            }
            else
            {
                var outward = pos - lbl.Anchor;
                var radial = lbl.Anchor - center;
                Check.True(Vector2.Dot(outward, radial) > 0f, $"{name} 字母应沿几何中心→顶点方向外扩", file: "VertexLabels");
            }
        }
    }

    /// <summary>测试里把 stackalloc span 装进一个轻量结构，避免重复写 Span 参数。</summary>
    private ref struct VertexLabelLabelList
    {
        private Span<VertexLabel> _span;
        public int Count;
        public VertexLabelLabelList(Span<VertexLabel> span, int count) { _span = span; Count = count; }
        public VertexLabel this[int i] => _span[i];
    }

    [UnitTest]
    internal static void VertexLabels_AllShapes_ContentOrderAndOutwardOffset()
    {
        Span<VertexLabel> labels = stackalloc VertexLabel[VertexLabels.MaxLabels];

        // ---- 三角形：A 顶角(第 0 点) / B 左下 / C 右下 ----
        var tri = MakeTriangle();
        Check.True(VertexLabels.TryBuild(tri, labels, out int n, out var center), "三角形应生成顶点字母", file: "VertexLabels");
        Check.Equal(3, n);
        Check.Equal("A", VertexLabels.TextOf(labels[0].Id));
        Check.Equal("B", VertexLabels.TextOf(labels[1].Id));
        Check.Equal("C", VertexLabels.TextOf(labels[2].Id));
        Check.True(Vector2.Distance(labels[0].Anchor, new Vector2(0f, -100f)) < 1e-3f
                   && Vector2.Distance(labels[1].Anchor, new Vector2(-100f, 0f)) < 1e-3f
                   && Vector2.Distance(labels[2].Anchor, new Vector2(100f, 0f)) < 1e-3f,
            "三角形 A/B/C 锚点对应第 0/1/2 点", file: "VertexLabels");
        CheckOutward(tri, new VertexLabelLabelList(labels, n), center, 1f, "三角形");
        var posAt13 = VertexLabels.CanvasPosition(labels[0].Anchor, center, labels[0].LeftDown, 1.3f);
        Check.Near(VertexLabels.OffsetLogical * 1.3f, Vector2.Distance(labels[0].Anchor, posAt13), 0.01f);

        // ---- 长方体：底面逆时针 A(前左下) B(前右下) C(后右下) D(后左下)，顶面对应 A₁~D₁ ----
        var cub = MakeCuboidRaw();
        var cv = cub.CuboidVerticesLocal();
        Check.True(VertexLabels.TryBuild(cub, labels, out n, out center), "长方体应生成 8 个顶点字母", file: "VertexLabels");
        Check.Equal(8, n);
        var cubIds = new[]
        {
            VertexLabelId.A, VertexLabelId.B, VertexLabelId.C, VertexLabelId.D,
            VertexLabelId.A1, VertexLabelId.B1, VertexLabelId.C1, VertexLabelId.D1,
        };
        var cubAnchors = new[] { cv[3], cv[2], cv[6], cv[7], cv[0], cv[1], cv[5], cv[4] };
        for (int i = 0; i < 8; i++)
        {
            Check.Equal(cubIds[i], labels[i].Id);
            Check.True(Vector2.Distance(labels[i].Anchor, cubAnchors[i]) < 1e-3f,
                $"长方体第 {i} 个字母锚点对应人教版位置", file: "VertexLabels");
        }
        Check.Equal("A₁", VertexLabels.TextOf(VertexLabelId.A1));
        Check.Equal("D₁", VertexLabels.TextOf(VertexLabelId.D1));
        CheckOutward(cub, new VertexLabelLabelList(labels, n), center, 1f, "长方体");

        // ---- 三棱锥（标准 3 点）：锥顶 P + 底面 A/B/C ----
        var pyr = MakePrismRaw(StrokeKind.Pyramid, 3);
        Check.True(VertexLabels.TryBuild(pyr, labels, out n, out center), "三棱锥应生成 4 个顶点字母", file: "VertexLabels");
        Check.Equal(4, n);
        var pb = pyr.PrismBaseLocal();
        for (int i = 0; i < 3; i++)
        {
            Check.Equal((VertexLabelId)i, labels[i].Id);
            Check.True(Vector2.Distance(labels[i].Anchor, pb[i]) < 1e-3f, "三棱锥底面字母对应底面顶点", file: "VertexLabels");
        }
        Check.Equal(VertexLabelId.P, labels[3].Id);
        Check.True(Vector2.Distance(labels[3].Anchor, pyr.PrismApexLocal()) < 1e-3f, "三棱锥锥顶标 P", file: "VertexLabels");

        // ---- 自由四顶点三棱锥（墙角构型）：4 个字母 A/B/C/P，内部墙角点左下方轻偏 ----
        var free = new Stroke
        {
            Tool = Tool.Pyramid, Kind = StrokeKind.Pyramid,
            Color = new Color4(0.1f, 0.12f, 0.16f, 1f), Width = 4f,
        };
        free.AddPoint(-100f, 100f, 1f, 0);
        free.AddPoint(100f, 100f, 1f, 0);
        free.AddPoint(0f, -100f, 1f, 0);
        free.AddPoint(0f, 100f, 1f, 0);
        free.PrismSides = 3;
        var wallPts = free.TriPyramidPresetPointsLocal(Stroke.TriPyramidPreset.WallCorner);
        free.SetPoints(wallPts);
        free.PrepareSolid2Edit();   // 打 Solid2 schema（4 点自由模式不变）
        Check.True(free.IsFreeTriPyramid && free.Points.Count == 4, "墙角构型为自由四顶点三棱锥", file: "VertexLabels");
        Check.True(VertexLabels.TryBuild(free, labels, out n, out center), "自由三棱锥应生成 4 个字母", file: "VertexLabels");
        Check.Equal(4, n);
        Check.Equal("A", VertexLabels.TextOf(labels[0].Id));
        Check.Equal("B", VertexLabels.TextOf(labels[1].Id));
        Check.Equal("C", VertexLabels.TextOf(labels[2].Id));
        Check.Equal("P", VertexLabels.TextOf(labels[3].Id));
        bool anyLeftDown = false;
        for (int i = 0; i < 4; i++) anyLeftDown |= labels[i].LeftDown;
        Check.True(anyLeftDown, "墙角三棱锥内部墙角顶点应标记左下方轻偏", file: "VertexLabels");
        var wv = free.TriPyramidVerticesLocal();
        Check.True(Vector2.Distance(labels[3].Anchor, wv[3]) < 1e-3f, "自由三棱锥 P 锚点 = Points[3]", file: "VertexLabels");
        CheckOutward(free, new VertexLabelLabelList(labels, n), center, 1f, "自由三棱锥");

        // ---- 棱柱 / 棱台：底面 A..，顶面对应 A₁.. ----
        foreach (var (kind, sides) in new[]
        {
            (StrokeKind.Prism, 3), (StrokeKind.Prism, 4), (StrokeKind.Prism, 6), (StrokeKind.Frustum, 5),
        })
        {
            var pr = MakePrismRaw(kind, sides);
            Check.True(VertexLabels.TryBuild(pr, labels, out n, out center), $"{kind}{sides} 应生成顶点字母", file: "VertexLabels");
            Check.Equal(sides * 2, n);
            var bs = pr.PrismBaseLocal();
            var ts = pr.PrismTopLocal();
            for (int i = 0; i < sides; i++)
            {
                Check.Equal((VertexLabelId)i, labels[i].Id);
                Check.True(Vector2.Distance(labels[i].Anchor, bs[i]) < 1e-3f, "棱柱/棱台底面字母锚点", file: "VertexLabels");
                Check.Equal((VertexLabelId)((int)VertexLabelId.A1 + i), labels[sides + i].Id);
                Check.True(Vector2.Distance(labels[sides + i].Anchor, ts[i]) < 1e-3f, "棱柱/棱台顶面字母锚点", file: "VertexLabels");
            }
            CheckOutward(pr, new VertexLabelLabelList(labels, n), center, 1f, $"{kind}{sides}");
        }
        Check.Equal("F₁", VertexLabels.TextOf(VertexLabelId.F1));

        AssertVertexLabelsCircleSphereAndPreview();
    }

    private static void AssertVertexLabelsCircleSphereAndPreview()
    {
        Span<VertexLabel> labels = stackalloc VertexLabel[VertexLabels.MaxLabels];
        // ---- 圆 / 球：圆心/球心标 O；已有 O 时不重复叠画 ----
        var cir = MakeCircle();
        Check.True(VertexLabels.TryBuild(cir, labels, out int n, out var center), "圆应生成 O", file: "VertexLabels");
        Check.Equal(1, n);
        Check.Equal("O", VertexLabels.TextOf(labels[0].Id));
        Check.True(Vector2.Distance(labels[0].Anchor, new Vector2(200f, 200f)) < 1e-3f && labels[0].LeftDown,
            "圆心 O 锚在圆心并左下方轻偏", file: "VertexLabels");
        var oPos = VertexLabels.CanvasPosition(labels[0].Anchor, center, labels[0].LeftDown, 1f);
        Check.Near(14f, Vector2.Distance(labels[0].Anchor, oPos), 0.01f);
        cir.SetCircleCenterDiameter(true);
        Check.True(VertexLabels.TryBuild(cir, labels, out n, out _) && n == 0, "圆已有 O 时不重复叠画", file: "VertexLabels");

        var sph = MakeSphereRaw();
        Check.True(VertexLabels.TryBuild(sph, labels, out n, out center), "球应生成 O", file: "VertexLabels");
        Check.Equal(1, n);
        Check.Equal("O", VertexLabels.TextOf(labels[0].Id));
        Check.True(Vector2.Distance(labels[0].Anchor, new Vector2(210f, 210f)) < 1e-3f && labels[0].LeftDown,
            "球心 O 锚在球心并左下方轻偏", file: "VertexLabels");
        sph.SetSolidSectionCircle(true);
        Check.True(VertexLabels.TryBuild(sph, labels, out n, out _) && n == 0, "球已有截面圆 O 时不重复叠画", file: "VertexLabels");

        // 缩略图 / 不支持图形：不生成字母。
        var preview = new Stroke { Kind = StrokeKind.Triangle, PreviewSmooth = true };
        preview.AddPoint(0f, 0f, 1f, 0); preview.AddPoint(10f, 10f, 1f, 0); preview.AddPoint(20f, 0f, 1f, 0);
        Check.True(!VertexLabels.SupportsKind(StrokeKind.Rectangle), "矩形不支持顶点字母", file: "VertexLabels");
    }

    [UnitTest]
    internal static void VertexLabels_ToggleUndoRedoBoundsAndSerializerRoundTrip()
    {
        var doc = new InkDocument();
        var tri = MakeTriangle();
        doc.AddStroke(tri);
        doc.ClearHistory();
        var before = tri.PaddedBounds;
        Span<VertexLabel> labels = stackalloc VertexLabel[VertexLabels.MaxLabels];
        Check.True(VertexLabels.TryBuild(tri, labels, out int n, out var center) && n == 3, "三角形 3 字母", file: "VertexLabels");
        var labelB = VertexLabels.CanvasPosition(labels[1].Anchor, center, labels[1].LeftDown, 1f);
        Check.True(!tri.PaddedBounds.Contains(labelB.X, labelB.Y), "默认不开顶点字母时脏区不包含字母位置", file: "VertexLabels");

        var act = new SetConicPropAction(tri, SetConicPropAction.Prop.ShowVertexLabels, true);
        Check.True(act.HasChange, "顶点字母默认关 → 开应有变更", file: "EditAction");
        act.Redo(doc);
        doc.CommitInteractive(act);
        Check.True(tri.ShowVertexLabels && doc.UndoDepth == 1, "顶点字母开关一步撤销入栈", file: "VertexLabels");
        Check.True(UnifiedShapePanel.IsToggleOn(tri, ContextItemId.VertexLabels), "面板开关态同步", file: "VertexLabels");
        var after = tri.PaddedBounds;
        Check.True(after.Contains(labelB.X, labelB.Y), "开启顶点字母后 PaddedBounds 覆盖字母标签", file: "VertexLabels");
        Check.True(after.MaxX > before.MaxX + 1f || after.MinX < before.MinX - 1f
                   || after.MaxY > before.MaxY + 1f || after.MinY < before.MinY - 1f,
            "开启顶点字母后脏区向外扩", file: "VertexLabels");
        var keep = InkEngine.InkEngine.UnifiedPanelKeepOut(tri, new RectF { MinX = -100f, MinY = -100f, MaxX = 100f, MaxY = 0f });
        Check.True(keep.Contains(labelB.X, labelB.Y), "UnifiedPanelKeepOut 覆盖顶点字母标签", file: "VertexLabels");
        var hits = new List<Stroke>();
        Check.True(doc.QueryGrid(tri.PaddedBounds, hits) > 0 && hits.Contains(tri), "开关后空间索引仍有效", file: "SpatialGrid");

        Check.True(doc.Undo() && !tri.ShowVertexLabels, "撤销顶点字母回关", file: "EditAction");
        Check.True(!tri.PaddedBounds.Contains(labelB.X, labelB.Y), "撤销后脏区回原范围（不含字母）", file: "VertexLabels");
        Check.Near(before.MaxX, tri.PaddedBounds.MaxX, 0.01f);
        Check.True(doc.Redo() && tri.ShowVertexLabels, "重做顶点字母回开", file: "EditAction");

        // ---- 存档往返：不升版本（v47 字节布局复用 FuncShowFourCompare 位）----
        byte[] blob = InkSerializer.SaveStrokes(new[] { tri });
        Check.Equal(InkSerializer.FormatVersion, BitConverter.ToInt32(blob, 4));
        var back = InkSerializer.LoadStrokes(blob, out _)[0];
        Check.True(back.ShowVertexLabels, "ShowVertexLabels=true 存档往返保留", file: "InkSerializer");
        var clone = tri.Clone();
        Check.True(clone.ShowVertexLabels, "Clone 带走 ShowVertexLabels", file: "VertexLabels");

        var plain = MakeTriangle();
        byte[] plainBlob = InkSerializer.SaveStrokes(new[] { plain });
        var plainBack = InkSerializer.LoadStrokes(plainBlob, out _)[0];
        Check.True(!plainBack.ShowVertexLabels, "默认 false 存档往返保持 false", file: "InkSerializer");

        // ---- 面板条目与提示 ----
        Check.Equal(ContextItemKind.Toggle, UnifiedShapePanel.KindOf(ContextItemId.VertexLabels));
        Check.Equal(ContextItemKind.Action, UnifiedShapePanel.KindOf(ContextItemId.SaveAsDefault));
        Check.Equal("顶点字母", UnifiedShapePanel.ToggleLabel(tri, ContextItemId.VertexLabels));
        Check.Equal("设为默认样式", UnifiedShapePanel.ToggleLabel(tri, ContextItemId.SaveAsDefault));
        Check.Equal("顶点字母", UnifiedShapePanel.TooltipTitle(ContextItemId.VertexLabels));
        Check.True(UnifiedShapePanel.TooltipNote(ContextItemId.VertexLabels).Length > 0
                   && UnifiedShapePanel.TooltipTitle(ContextItemId.SaveAsDefault) == "设为默认样式"
                   && UnifiedShapePanel.TooltipNote(ContextItemId.SaveAsDefault).Length > 0,
            "顶点字母 / 设为默认样式悬停提示齐全", file: "Tooltip");
    }

    [UnitTest]
    internal static void VertexLabels_PanelOverflowAndFooterLayout()
    {
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1200f, MaxY = 800f };
        var frame = new RectF { MinX = 300f, MinY = 300f, MaxX = 500f, MaxY = 440f };
        var L = new ContextPanelLayout();

        var tri = MakeTriangle();
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Triangle, frame, 1f, vp, 0, false, true, true, default, tri);
        Check.True(L.MoreCount == 8 && L.MoreIds[7] == ContextItemId.VertexLabels,
            "三角形更多弹层含顶点字母", file: "VertexLabels");
        Check.True(L.MoreFooterId == ContextItemId.SaveAsDefault && !L.MoreFooterRect.IsEmpty,
            "更多弹层最底部有设为默认样式行", file: "VertexLabels");
        Check.True(L.MorePopup.Contains(L.MoreFooterRect.MinX, L.MoreFooterRect.MinY)
                   && L.MoreFooterRect.MaxY <= L.MorePopup.MaxY && L.MoreFooterRect.MinY >= L.MoreRows[L.MoreCount - 1].MaxY,
            "设为默认样式位于弹层最底部", file: "VertexLabels");
        float fx = (L.MoreFooterRect.MinX + L.MoreFooterRect.MaxX) * 0.5f;
        float fy = (L.MoreFooterRect.MinY + L.MoreFooterRect.MaxY) * 0.5f;
        Check.True(UnifiedShapePanel.MoreFooterAt(L, fx, fy) && UnifiedShapePanel.MoreRowAt(L, fx, fy) < 0,
            "底部动作行命中", file: "VertexLabels");
        Check.True(UnifiedShapePanel.KindOf(ContextItemId.VertexLabels) == ContextItemKind.Toggle
                   && UnifiedShapePanel.IsToggleOn(tri, ContextItemId.VertexLabels) == false,
            "顶点字母开关默认关", file: "VertexLabels");

        var circle = MakeCircle();
        UnifiedShapePanel.ComputeLayout(L, PilotKind.Circle, frame, 1f, vp, 0, false, true, true, default, circle);
        Check.True(L.MoreCount == 3 && Array.IndexOf(L.MoreIds, ContextItemId.VertexLabels) >= 0,
            "圆更多弹层含顶点字母", file: "VertexLabels");

        var pyr = MakePrismRaw(StrokeKind.Pyramid, 3);
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SolidPrism, frame, 1f, vp, 0, false, true, true, default, pyr);
        Check.True(L.MoreCount == 10 && L.MoreIds[9] == ContextItemId.VertexLabels,
            "棱锥更多弹层含顶点字母", file: "VertexLabels");

        var sphere = MakeSphereRaw();
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SolidSphere, frame, 1f, vp, 0, false, true, true, default, sphere);
        Check.True(L.MoreCount == 1 && L.MoreIds[0] == ContextItemId.VertexLabels
                   && L.MoreFooterId == ContextItemId.SaveAsDefault,
            "球更多弹层含顶点字母与设为默认样式", file: "VertexLabels");

        // 非顶点字母图形（旋转体）不新增顶点字母项，但仍有底部偏好动作行。
        var cyl = new Stroke { Tool = Tool.Cylinder, Kind = StrokeKind.Cylinder, Width = 4f };
        cyl.AddPoint(100f, 100f, 1f, 0); cyl.SetSolidBox(100f, 100f, 300f, 300f); cyl.SetSolidHeight(false);
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SolidRevolution, frame, 1f, vp, 0, false, true, true, default, cyl);
        bool hasLabelItem = false;
        for (int i = 0; i < L.MoreCount; i++) hasLabelItem |= L.MoreIds[i] == ContextItemId.VertexLabels;
        Check.True(L.MoreCount == 2 && !hasLabelItem
                   && L.MoreFooterId == ContextItemId.SaveAsDefault,
            "旋转体无顶点字母但有设为默认样式", file: "VertexLabels");
    }

    [UnitTest]
    internal static void ShapeDefaultPrefs_SaveApplyClearAndDiskRoundTrip()
    {
        string dir = Path.Combine(SelfTestTemp.Root, "vertex-prefs");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "shape-defaults.json");
        string oldOverride = ShapeDefaultPrefs.PathOverride;
        try { if (File.Exists(path)) File.Delete(path); } catch { /* 清理失败不影响主流程 */ }
        ShapeDefaultPrefs.PathOverride = path;
        ShapeDefaultPrefs.ReloadForTests();
        try
        {
            // ---- 保存三角形当前开关组合 ----
            var tri = MakeTriangle();
            tri.SetTriangleAltitude(true);
            tri.SetTriangleCircumcircle(true);
            tri.SetShowVertexLabels(true);
            Check.True(ShapeDefaultPrefs.SaveFrom(tri), "三角形有开关组合应记住", file: "ShapeDefaultPrefs");
            Check.True(File.Exists(path), "偏好已落盘 shape-defaults.json", file: "ShapeDefaultPrefs");
            string json = File.ReadAllText(path);
            Check.True(json.Contains("\"defaults\"") && json.Contains(((int)StrokeKind.Triangle).ToString()),
                "落盘文件按 StrokeKind 记录", file: "ShapeDefaultPrefs");
            Check.True(json.Contains($"\"{(int)StrokeKind.Triangle}\""), "shape-defaults 为可读 JSON 文本", file: "ShapeDefaultPrefs");

            // ---- 应用到同种新图形（同时打 schema 标记），不同种类不受影响 ----
            var freshTri = new Stroke { Tool = Tool.Triangle, Kind = StrokeKind.Triangle, Width = 4f };
            freshTri.AddPoint(0f, -100f, 1f, 0);
            freshTri.AddPoint(-100f, 0f, 1f, 0);
            freshTri.AddPoint(100f, 0f, 1f, 0);
            ShapeDefaultPrefs.ApplyIfSaved(freshTri);
            Check.True(freshTri.PlaneGeom2Schema && freshTri.TriangleAltitudeOn && freshTri.TriangleCircumcircleOn
                       && freshTri.ShowVertexLabels && !freshTri.TriangleMedianOn && !freshTri.TriangleBisectorOn
                       && !freshTri.TriangleIncircleOn && !freshTri.TriangleAnnotateOn,
                "三角形偏好应用到新图形并打 PlaneGeom2Schema", file: "ShapeDefaultPrefs");

            var freshCircle = new Stroke { Tool = Tool.Circle, Kind = StrokeKind.Circle, Width = 4f };
            freshCircle.AddPoint(200f, 200f, 1f, 0);
            freshCircle.AddPoint(300f, 200f, 1f, 0);
            ShapeDefaultPrefs.ApplyIfSaved(freshCircle);
            Check.True(!freshCircle.ShowVertexLabels && !freshCircle.CircleCenterDiameterOn,
                "三角形偏好不污染圆", file: "ShapeDefaultPrefs");

            // ---- 长方体：立体 schema + 体对角线 / 面对角线 / 顶点字母 ----
            var cub = MakeCuboidRaw();
            cub.SetSolidBodyDiagonal(true);
            cub.SetSolidFaceDiagonal(true);
            cub.SetShowVertexLabels(true);
            Check.True(ShapeDefaultPrefs.SaveFrom(cub), "长方体偏好保存", file: "ShapeDefaultPrefs");

            // ---- 磁盘往返：清内存缓存后重新加载，两种图形都保留 ----
            ShapeDefaultPrefs.ReloadForTests();
            Check.True(ShapeDefaultPrefs.TryGet(StrokeKind.Cuboid, out uint cubMask) && (cubMask & (1u << 14)) != 0,
                "重新加载后长方体偏好仍在（含顶点字母位）", file: "ShapeDefaultPrefs");
            var freshCub = MakeCuboidRaw(withSchema: false);
            ShapeDefaultPrefs.ApplyIfSaved(freshCub);
            Check.True(freshCub.Solid2Schema && freshCub.SolidBodyDiagonalOn && freshCub.SolidFaceDiagonalOn
                       && freshCub.ShowVertexLabels && !freshCub.SolidCircumsphereOn && !freshCub.SolidEdgeMidpointsOn,
                "长方体偏好应用到新图形并打 Solid2Schema", file: "ShapeDefaultPrefs");

            var freshTri2 = new Stroke { Tool = Tool.Triangle, Kind = StrokeKind.Triangle, Width = 4f };
            freshTri2.AddPoint(0f, -100f, 1f, 0); freshTri2.AddPoint(-100f, 0f, 1f, 0); freshTri2.AddPoint(100f, 0f, 1f, 0);
            ShapeDefaultPrefs.ApplyIfSaved(freshTri2);
            Check.True(freshTri2.TriangleAltitudeOn && freshTri2.TriangleCircumcircleOn && freshTri2.ShowVertexLabels,
                "重新加载后三角形偏好仍能应用", file: "ShapeDefaultPrefs");

            // ---- 全关再点「设为默认样式」= 清除并恢复极简默认 ----
            var minimal = MakeTriangle();   // 新对象：schema=true，六开关全关
            Check.True(!ShapeDefaultPrefs.SaveFrom(minimal), "全关保存应返回恢复极简默认", file: "ShapeDefaultPrefs");
            Check.True(!ShapeDefaultPrefs.TryGet(StrokeKind.Triangle, out _), "三角形偏好已清除", file: "ShapeDefaultPrefs");
            ShapeDefaultPrefs.ReloadForTests();
            Check.True(!ShapeDefaultPrefs.TryGet(StrokeKind.Triangle, out _), "清除已落盘", file: "ShapeDefaultPrefs");
            Check.True(ShapeDefaultPrefs.TryGet(StrokeKind.Cuboid, out _), "只清除三角形，长方体仍在", file: "ShapeDefaultPrefs");
            var minimalNew = new Stroke { Tool = Tool.Triangle, Kind = StrokeKind.Triangle, Width = 4f };
            minimalNew.AddPoint(0f, -100f, 1f, 0); minimalNew.AddPoint(-100f, 0f, 1f, 0); minimalNew.AddPoint(100f, 0f, 1f, 0);
            ShapeDefaultPrefs.ApplyIfSaved(minimalNew);
            Check.True(!minimalNew.ShowVertexLabels && !minimalNew.TriangleAltitudeOn && !minimalNew.TriangleCircumcircleOn,
                "清除后新三角形恢复极简默认", file: "ShapeDefaultPrefs");

            // ---- 失败静默降级：损坏文件不崩 ----
            File.WriteAllText(path, "corrupted {{{ not json");
            ShapeDefaultPrefs.ReloadForTests();
            Check.True(!ShapeDefaultPrefs.TryGet(StrokeKind.Cuboid, out _), "损坏文件静默降级为空偏好", file: "ShapeDefaultPrefs");

            // ---- 名称与面板 API ----
            Check.Equal("三角形", ShapeDefaultPrefs.NameOf(StrokeKind.Triangle));
            Check.Equal("长方体", ShapeDefaultPrefs.NameOf(StrokeKind.Cuboid));
            Check.Equal("球", ShapeDefaultPrefs.NameOf(StrokeKind.Sphere));
        }
        finally
        {
            ShapeDefaultPrefs.PathOverride = oldOverride;
            ShapeDefaultPrefs.ReloadForTests();
            try { if (File.Exists(path)) File.Delete(path); } catch { /* 清理失败不影响主流程 */ }
        }
    }
}
