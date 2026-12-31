// [职责] 面积擦全量 StrokeKind 审计辅助：保护 / 熔墨 / 轮廓断点 / 扇形精确采样。
// [测试] --unittest AreaEraser
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// 2026-12-31：面积擦（像素橡皮）对全部 48 种 StrokeKind 的保护与轮廓问题审计。
/// 测试入口仍注册在 <see cref="UnitTestsCore"/>（文件 ≤800 行结构基线），辅助逻辑收在这里。
/// </summary>
internal static class AreaEraserAuditSupport
{
    internal static void AuditAllKinds()
    {
        var kinds = Enum.GetValues<StrokeKind>();
        Check.Equal(48, kinds.Length, file: "AreaEraser-枚举总数");
        int shapes = 0, protectedProbes = 0, freehands = 0, covered = 0;
        foreach (var kind in kinds)
        {
            if (Stroke.IsAnyShapeKind(kind))
            {
                AuditShape(kind);
                shapes++;
                covered++;
            }
            else if (kind is StrokeKind.Image or StrokeKind.TextBox
                          or StrokeKind.Figure or StrokeKind.Glyph)
            {
                AuditProtectedProbe(kind);
                protectedProbes++;
                covered++;
            }
            else if (kind == StrokeKind.Freehand)
            {
                AuditFreehand();
                freehands++;
                covered++;
            }
        }
        // 43 = 42 种 IsShapeKind 图形 + Rectangle；其余 5 种 = 4 不可擦对象 + Freehand。
        Check.Equal(kinds.Length - 5, shapes, file: "AreaEraser-图形种数");
        Check.Equal(4, protectedProbes, file: "AreaEraser-不可擦对象种数");
        Check.Equal(1, freehands, file: "AreaEraser-自由笔迹种数");
        Check.Equal(kinds.Length, covered, file: "AreaEraser-全部种类归类覆盖");
        Check.True(!Stroke.IsAnyShapeKind(StrokeKind.Freehand)
                   && !Stroke.IsAnyShapeKind(StrokeKind.Image)
                   && !Stroke.IsAnyShapeKind(StrokeKind.TextBox)
                   && !Stroke.IsAnyShapeKind(StrokeKind.Figure)
                   && !Stroke.IsAnyShapeKind(StrokeKind.Glyph),
                   "IsAnyShapeKind 不应包含非图形对象", file: "AreaEraser");
    }

    internal static void AuditCoordinateAndSector()
    {
        var coord = NewAuditStroke(Tool.Coordinate, StrokeKind.Coordinate);
        coord.AddPoint(300f, 300f, 1f, 0);
        coord.SetAxisBox(300f, 300f, 500f, 500f);
        var outline = coord.ShapeOutline();
        bool hasBreak = false;
        foreach (var q in outline)
            if (Stroke.IsOutlineBreak(q)) { hasBreak = true; break; }
        Check.True(hasBreak, "坐标系轮廓必须在 x / y 轴之间抬笔（OutlineBreak）",
                   file: "AreaEraser-Coordinate");
        Check.Equal(2, CountValidOutlineSegments(outline), file: "AreaEraser-Coordinate-两轴段数");

        var doc = new InkDocument();
        doc.AddStroke(coord);
        // 第一象限空白：x 轴右端 (500,300) 与 y 轴顶端 (300,100) 的连线中点 (400,200)，
        // 远离两条轴；以前缺 OutlineBreak 时这条假斜线会让这里熔掉整个坐标系。
        int blankHit = doc.EraseRectAt(400f, 200f, 30f, 30f, allowShapes: true);
        Check.Equal(0, blankHit, file: "AreaEraser-Coordinate-空白区不熔墨");
        Check.Equal(1, doc.Strokes.Count, file: "AreaEraser-Coordinate-空白区对象保留");
        Check.True(ReferenceEquals(doc.Strokes[0], coord), "坐标系空白区不得被替换",
                   file: "AreaEraser-Coordinate");

        // 半径 450 / 90° 时粗采样已封顶 160 段、自适应只需约 27 段，exact 与 coarse 相同，
        // 验证不出是否透传；这里用半径 1200、359° 的大扇形，自适应约 173 段 > 粗采样 160 段。
        var sector = NewAuditStroke(Tool.Sector, StrokeKind.Sector);
        sector.SetSectorFromCenter(200f, 300f, 1400f, 300f, 359f);
        var exactPts = sector.SectorOutlinePoints(exact: true);
        var coarsePts = sector.SectorOutlinePoints(exact: false);
        Check.True(exactPts.Count > coarsePts.Count,
                   $"大扇形精确采样应多于粗采样：exact={exactPts.Count}, coarse={coarsePts.Count}",
                   file: "AreaEraser-Sector");
        var pieces = sector.InkPieces();
        bool exactUsed = false;
        foreach (var piece in pieces)
            if (piece.Pts.Count == exactPts.Count) { exactUsed = true; break; }
        string counts = "";
        foreach (var piece in pieces) counts += (counts.Length > 0 ? "/" : "") + piece.Pts.Count;
        Check.True(pieces.Count > 0 && exactUsed,
                   $"扇形熔墨轮廓应使用 exact 点数 {exactPts.Count}，实得 {counts}",
                   file: "AreaEraser-Sector");
    }

    private static Stroke NewAuditStroke(Tool tool, StrokeKind kind)
        => new()
        {
            Tool = tool, Kind = kind,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 4f,
        };

    private static Stroke MakeAuditShape(StrokeKind kind)
    {
        if (kind == StrokeKind.Tetrahedron)
        {
            var te = NewAuditStroke(Tool.Tetrahedron, kind);
            te.SetTetraBase(100f, 400f, 500f, 600f);
            te.SetTetraApex(300f, 120f);
            return te;
        }
        ShapePreset preset = null;
        foreach (var p in ShapeCatalog.All)
            if (p.Tool != Tool.Polyline
                && global::InkEngine.InkEngine.KindOfShapeTool(p.Tool) == kind)
            {
                preset = p;
                break;
            }
        Check.True(preset != null, $"图形目录里找不到 {kind} 的小样", file: "AreaEraser");
        var s = ShapePreview.Create(preset);
        // 卡片小样是 100×100 的，放大 4 倍再擦，避免 60×60 擦框一口吞掉整张图。
        s.Transform = Matrix3x2.CreateScale(4f);
        return s;
    }

    private static bool TryFirstOutlineMid(List<Vector2> outline, out Vector2 mid)
    {
        for (int i = 1; i < outline.Count; i++)
        {
            var a = outline[i - 1];
            var b = outline[i];
            if (Stroke.IsOutlineBreak(a) || Stroke.IsOutlineBreak(b)) continue;
            if (!float.IsFinite(a.X) || !float.IsFinite(a.Y)
                || !float.IsFinite(b.X) || !float.IsFinite(b.Y)) continue;
            if (Vector2.DistanceSquared(a, b) < 1e-4f) continue;
            mid = (a + b) * 0.5f;
            return true;
        }
        mid = default;
        return false;
    }

    private static int CountValidOutlineSegments(List<Vector2> outline)
    {
        int n = 0;
        for (int i = 1; i < outline.Count; i++)
        {
            var a = outline[i - 1];
            var b = outline[i];
            if (Stroke.IsOutlineBreak(a) || Stroke.IsOutlineBreak(b)) continue;
            if (float.IsFinite(a.X) && float.IsFinite(a.Y)
                && float.IsFinite(b.X) && float.IsFinite(b.Y))
                n++;
        }
        return n;
    }

    private static void AuditShape(StrokeKind kind)
    {
        Check.True(Stroke.IsAnyShapeKind(kind), $"{kind} 应算图形", file: "AreaEraser");
        if (kind == StrokeKind.Rectangle)
            Check.True(!Stroke.IsShapeKind(kind), "IsShapeKind 不应包含 Rectangle", file: "AreaEraser");

        var s = MakeAuditShape(kind);
        var outline = s.ShapeOutline();
        Check.True(TryFirstOutlineMid(outline, out var localMid),
                   $"{kind} 轮廓没有有效线段（{outline.Count} 点）", file: "AreaEraser");
        var pt = Vector2.Transform(localMid, s.Transform);

        var doc = new InkDocument();
        doc.AddStroke(s);
        int protectHit = doc.EraseRectAt(pt.X, pt.Y, 30f, 30f, allowShapes: false);
        Check.Equal(0, protectHit, file: $"AreaEraser-{kind}-默认保护");
        Check.Equal(1, doc.Strokes.Count, file: $"AreaEraser-{kind}-默认保留");
        Check.True(ReferenceEquals(doc.Strokes[0], s) && doc.Strokes[0].Kind == kind,
                   $"{kind} 默认保护后原对象被换掉了", file: "AreaEraser");

        int meltHit = doc.EraseRectAt(pt.X, pt.Y, 30f, 30f, allowShapes: true);
        Check.True(meltHit > 0, $"{kind} 允许图形后应命中熔墨", file: "AreaEraser");
        Check.True(doc.Strokes.Count > 0, $"{kind} 熔墨后不应一条都没有", file: "AreaEraser");
        foreach (var p in doc.Strokes)
            Check.True(p.Kind == StrokeKind.Freehand && p.ExactPolyline,
                       $"{kind} 熔墨片应 Freehand+ExactPolyline，实得 {p.Kind}/{p.ExactPolyline}",
                       file: "AreaEraser");
        Check.True(doc.Undo(), $"{kind} 熔墨应可撤销", file: "AreaEraser");
        Check.Equal(1, doc.Strokes.Count, file: $"AreaEraser-{kind}-撤销对象数");
        Check.True(ReferenceEquals(doc.Strokes[0], s) && doc.Strokes[0].Kind == kind,
                   $"{kind} 撤销未恢复原对象", file: "AreaEraser");
    }

    private static void AuditProtectedProbe(StrokeKind kind)
    {
        var s = NewAuditStroke(Tool.Pen, kind);
        if (kind == StrokeKind.Glyph)
        {
            s.AddPoint(200f, 200f, -1f, 0);
            s.AddPoint(400f, 200f, 1f, 0);
            s.AddPoint(400f, 400f, 1f, 0);
            s.AddPoint(200f, 400f, 1f, 0);
        }
        else
        {
            // Image / TextBox / Figure 均以两个对角点 [0],[1] 定义外框；
            // 擦框压在左边中点 (200,300) 上，若未显式跳过会真正命中 default 轮廓并熔墨。
            s.AddPoint(200f, 200f, 1f, 0);
            s.AddPoint(400f, 400f, 1f, 0);
        }
        var doc = new InkDocument();
        doc.AddStroke(s);
        foreach (bool allow in new[] { false, true })
        {
            int hit = doc.EraseRectAt(200f, 300f, 60f, 60f, allowShapes: allow);
            Check.Equal(0, hit, file: $"AreaEraser-{kind}-allow={allow}-不擦");
            Check.Equal(1, doc.Strokes.Count, file: $"AreaEraser-{kind}-allow={allow}-保留");
            Check.True(ReferenceEquals(doc.Strokes[0], s) && doc.Strokes[0].Kind == kind,
                       $"{kind} allow={allow} 不得被替换", file: "AreaEraser");
        }
    }

    private static void AuditFreehand()
    {
        // 普通手写笔迹（ExactPolyline == false）：不受图形保护，默认 allowShapes:false 正常命中擦除。
        var plain = NewAuditStroke(Tool.Pen, StrokeKind.Freehand);
        plain.ExactPolyline = false;
        plain.AddPoint(100f, 300f, 1f, 0);
        plain.AddPoint(250f, 300f, 1f, 8);
        plain.AddPoint(400f, 300f, 1f, 16);
        var plainDoc = new InkDocument();
        plainDoc.AddStroke(plain);
        int plainHit = plainDoc.EraseRectAt(250f, 300f, 30f, 30f, allowShapes: false);
        Check.True(plainHit > 0, "普通手写笔迹（ExactPolyline=false）应能擦除", file: "AreaEraser");
        Check.True(plainDoc.Strokes.Count >= 2,
                   $"普通手写笔迹擦中段后应切成两段，实得 {plainDoc.Strokes.Count}",
                   file: "AreaEraser");
        foreach (var p in plainDoc.Strokes)
            Check.Equal(StrokeKind.Freehand, p.Kind, file: "AreaEraser-Freehand-碎片种类");

        // 精确折线（Freehand + ExactPolyline，含折线工具产出）：默认受保护；allowShapes:true 才允许局部擦断。
        var line = NewAuditStroke(Tool.Polyline, StrokeKind.Freehand);
        line.ExactPolyline = true;
        line.AddPoint(100f, 300f, 1f, 0);
        line.AddPoint(250f, 300f, 1f, 8);
        line.AddPoint(400f, 300f, 1f, 16);
        var lineDoc = new InkDocument();
        lineDoc.AddStroke(line);
        int protectedHit = lineDoc.EraseRectAt(250f, 300f, 30f, 30f, allowShapes: false);
        Check.Equal(0, protectedHit, file: "AreaEraser-ExactPolyline-默认保护");
        Check.Equal(1, lineDoc.Strokes.Count, file: "AreaEraser-ExactPolyline-默认保留");
        Check.True(ReferenceEquals(lineDoc.Strokes[0], line) && lineDoc.Strokes[0].ExactPolyline,
                   "精确折线默认保护后原对象应完好保留", file: "AreaEraser");
        int cutHit = lineDoc.EraseRectAt(250f, 300f, 30f, 30f, allowShapes: true);
        Check.True(cutHit > 0, "精确折线 allowShapes:true（按住 Alt）应命中", file: "AreaEraser");
        Check.True(lineDoc.Strokes.Count >= 2,
                   $"精确折线 allowShapes:true 应切成 ≥2 段，实得 {lineDoc.Strokes.Count}",
                   file: "AreaEraser");
        foreach (var p in lineDoc.Strokes)
            Check.True(p.Kind == StrokeKind.Freehand && p.ExactPolyline,
                       $"精确折线切片应保留 Freehand+ExactPolyline，实得 {p.Kind}/{p.ExactPolyline}",
                       file: "AreaEraser");
        Check.True(lineDoc.Undo(), "精确折线熔墨应可撤销", file: "AreaEraser");
        Check.Equal(1, lineDoc.Strokes.Count, file: "AreaEraser-ExactPolyline-撤销对象数");
        Check.True(ReferenceEquals(lineDoc.Strokes[0], line) && lineDoc.Strokes[0].ExactPolyline,
                   "精确折线撤销一步应恢复原对象", file: "AreaEraser");
    }
}
