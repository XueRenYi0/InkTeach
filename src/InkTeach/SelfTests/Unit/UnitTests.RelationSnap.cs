// [职责] L1 纯逻辑测试：几何关系吸附 2.0（垂直 / 相切 / 平行 / 共线 / 优先级）。
// [测试] --unittest ShapeRelationSnap

using System.Numerics;
using InkEngine;

namespace InkTeach;

/// <summary>
/// 几何关系吸附的解析几何判据（数字靠肉眼验不出来，全部收成纯逻辑）：
///   · 垂直垂足 / 过线上一点法线；
///   · 圆外一点双切线 / 圆上一点切线；
///   · 平行（直线 / 矩形 / 平行四边形边）；
///   · 共线延长线；
///   · 优先级（点锚点 > 几何关系；Alt 全关；Shift 让位角度锁；自检默认关）。
/// </summary>
internal static class UnitTestsRelationSnap
{
    [UnitTest]
    internal static void ShapeRelationSnap_Perpendicular_FootAndNormal()
    {
        // ---- ① 垂足模式：三角形高线（顶点 A 到底边作高，指针靠近垂足 H） ----
        var doc = new InkDocument();
        var tri = new Stroke { Tool = Tool.Triangle, Kind = StrokeKind.Triangle, Width = 3f };
        tri.SetPoints(new[]
        {
            new Vector2(150f, 100f), new Vector2(100f, 300f), new Vector2(300f, 300f),
        });
        doc.AppendStroke(tri);

        var a = new Vector2(150f, 100f);
        var raw = new Vector2(154f, 306f);
        Check.True(ShapeRelationSnap.TrySnap(doc, null, a, raw, 12f, out var snapped, out var kind),
                   "三角形高线：指针靠近底边垂足应吸住");
        Check.Equal(ShapeRelationKind.PerpendicularFoot, kind);
        Check.True(Vector2.Distance(snapped, new Vector2(150f, 300f)) < 0.01f,
                   $"垂足应为 (150,300)，实际 {snapped}");
        Check.True(ShapeRelationSnap.Active, "吸住之后 Active 必须为真");
        Check.True(ShapeRelationSnap.HasRightAngle, "垂足模式必须记录直角标记");
        Check.True(Vector2.Distance(ShapeRelationSnap.Marker, new Vector2(150f, 300f)) < 0.01f,
                   "直角角点应在垂足 H");
        Check.Near(0f, Vector2.Dot(ShapeRelationSnap.MarkerDir1, ShapeRelationSnap.MarkerDir2), 0.001f,
                   "直角两条方向必须正交");
        Check.Near(1f, ShapeRelationSnap.MarkerDir1.Length(), 0.001f);
        Check.Near(1f, ShapeRelationSnap.MarkerDir2.Length(), 0.001f);

        // 垂足落在延长段外（超过小范围）不能吸。
        Check.True(!ShapeRelationSnap.TrySnap(doc, null, new Vector2(310f, 100f),
                          new Vector2(310f, 300f), 12f, out _, out _),
                   "垂足落在线段外太远不该吸");
        Check.True(!ShapeRelationSnap.Active && ShapeRelationSnap.Kind == ShapeRelationKind.None,
                   "没吸住时状态必须清干净");

        // ---- ② 法线模式：起点在参考线段上，方向接近法线 90°±3.5° → 投影到精确法线 ----
        var doc2 = new InkDocument();
        var line = new Stroke { Tool = Tool.Line, Kind = StrokeKind.Line, Width = 3f };
        line.SetPoints(new[] { new Vector2(100f, 500f), new Vector2(400f, 500f) });
        doc2.AppendStroke(line);

        var startOn = new Vector2(200f, 500f);
        var normalRaw = new Vector2(205f, 380f);          // 与法线偏差约 2.4°
        Check.True(ShapeRelationSnap.TrySnap(doc2, null, startOn, normalRaw, 12f, out snapped, out kind),
                   "过线上一点作垂线应吸住法线");
        Check.Equal(ShapeRelationKind.PerpendicularNormal, kind);
        Check.True(MathF.Abs(snapped.X - 200f) < 0.01f && MathF.Abs(snapped.Y - 380f) < 0.01f,
                   $"应吸到法线上的 (200,380)，实际 {snapped}");
        Check.True(ShapeRelationSnap.HasRightAngle, "法线模式必须记录直角标记");
        Check.True(Vector2.Distance(ShapeRelationSnap.Marker, startOn) < 0.01f,
                   "法线模式的直角角点应在起点 A");

        Check.True(!ShapeRelationSnap.TrySnap(doc2, null, startOn, new Vector2(235f, 380f), 12f,
                          out _, out _),
                   "方向偏离法线超过 3.5° 不该吸");
        Check.True(!ShapeRelationSnap.Active && ShapeRelationSnap.Kind == ShapeRelationKind.None);

        ShapeRelationSnap.Clear();
        ShapeAnchorSnap.Clear();
        Check.True(!ShapeRelationSnap.Active && ShapeRelationSnap.Kind == ShapeRelationKind.None,
                   "Clear 之后必须完全归零");
    }

    [UnitTest]
    internal static void ShapeRelationSnap_Tangent_OutsideAndOnCircle()
    {
        var doc = new InkDocument();
        var circle = new Stroke { Tool = Tool.Circle, Kind = StrokeKind.Circle, Width = 3f };
        circle.SetPoints(new[] { new Vector2(500f, 500f), new Vector2(550f, 500f) });
        doc.AppendStroke(circle);

        var c = new Vector2(500f, 500f);
        const float r = 50f;
        var a = new Vector2(600f, 500f);                   // |AC| = 100 > R + 2
        float off = r * MathF.Sqrt(100f * 100f - r * r) / 100f;
        var t1 = new Vector2(525f, 500f + off);            // (525, 543.301)
        var t2 = new Vector2(525f, 500f - off);            // (525, 456.699)

        // ---- ① 圆外一点作切线：指针靠近切点 T1 ----
        Check.True(ShapeRelationSnap.TrySnap(doc, null, a, new Vector2(527f, 541f), 12f,
                          out var snapped, out var kind),
                   "圆外一点作切线：靠近切点应吸住");
        Check.Equal(ShapeRelationKind.TangentExternal, kind);
        Check.True(Vector2.Distance(snapped, t1) < 0.01f, $"应吸到切点 T1，实际 {snapped}");
        Check.True(Vector2.Distance(ShapeRelationSnap.TangentPoint, t1) < 0.01f, "记录的切点应是 T1");
        Check.True(Vector2.Distance(ShapeRelationSnap.CircleCenter, c) < 0.01f, "记录的圆心应是 C");
        Check.Near(r, ShapeRelationSnap.CircleRadius, 0.01f);
        // 几何性质：半径 ⟂ 切线 AT。
        Check.Near(0f, Vector2.Dot(Vector2.Normalize(t1 - c), Vector2.Normalize(t1 - a)), 0.001f,
                   "切点处半径必须垂直于切线");

        // ---- ② 方向吸附：沿 A→T2 射线且靠近圆周（离 T2 超过 12，点距离不命中） ----
        var u2 = Vector2.Normalize(t2 - a);
        var onRay = t2 + u2 * 15f;
        Check.True(ShapeRelationSnap.TrySnap(doc, null, a, onRay, 12f, out snapped, out kind),
                   "沿切线射线靠近圆周应按方向吸附");
        Check.Equal(ShapeRelationKind.TangentExternal, kind);
        Check.True(Vector2.Distance(snapped, onRay) < 0.01f, $"方向吸附应落在射线 AT2 上，实际 {snapped}");
        Check.True(Vector2.Distance(ShapeRelationSnap.TangentPoint, t2) < 0.01f, "记录的切点应是 T2");

        // 同一方向但远离圆周：不按方向硬吸。
        Check.True(!ShapeRelationSnap.TrySnap(doc, null, a, a + u2 * 20f, 12f, out _, out _),
                   "远离圆周不应按切线方向硬吸");

        // ---- ③ 圆上一点作切线：起点在圆周上，方向垂直半径 ±3.5° ----
        var onCircle = new Vector2(550f, 500f);
        Check.True(ShapeRelationSnap.TrySnap(doc, null, onCircle, new Vector2(552f, 400f), 12f,
                          out snapped, out kind),
                   "圆上一点作切线应吸住");
        Check.Equal(ShapeRelationKind.TangentOnCircle, kind);
        Check.True(MathF.Abs(snapped.X - 550f) < 0.01f && MathF.Abs(snapped.Y - 400f) < 0.01f,
                   $"应吸到精确切线上的 (550,400)，实际 {snapped}");
        Check.True(ShapeRelationSnap.HasRightAngle, "圆上切线应显示直角标记");

        Check.True(!ShapeRelationSnap.TrySnap(doc, null, onCircle, new Vector2(565f, 400f), 12f,
                          out _, out _),
                   "方向偏离切线超过 3.5° 不该吸");

        // ---- ④ 变换后的圆：等比缩放 + 旋转仍是正圆，照样可作切线 ----
        var doc2 = new InkDocument();
        var moved = new Stroke { Tool = Tool.Circle, Kind = StrokeKind.Circle, Width = 3f };
        moved.SetPoints(new[] { new Vector2(0f, 0f), new Vector2(30f, 0f) });
        moved.Transform = Matrix3x2.CreateScale(2f)
                          * Matrix3x2.CreateRotation(MathF.PI / 2f)
                          * Matrix3x2.CreateTranslation(900f, 600f);
        doc2.AppendStroke(moved);
        // 圆心 (900,600)、半径 60；外部点 A=(900,480)，切点 (900 ± 51.96, 570)。
        var ma = new Vector2(900f, 480f);
        float mOff = 60f * MathF.Sqrt(120f * 120f - 60f * 60f) / 120f;
        var mt = new Vector2(900f + mOff, 570f);
        Check.True(ShapeRelationSnap.TrySnap(doc2, null, ma, new Vector2(mt.X + 2f, mt.Y + 1f), 12f,
                          out snapped, out kind),
                   "变换后的正圆也应能作切线");
        Check.Equal(ShapeRelationKind.TangentExternal, kind);
        Check.True(Vector2.Distance(snapped, mt) < 0.05f, $"应吸到变换后的切点，实际 {snapped}");

        ShapeRelationSnap.Clear();
        ShapeAnchorSnap.Clear();
    }

    [UnitTest]
    internal static void ShapeRelationSnap_Parallel_LineRectParallelogram()
    {
        // ---- ① 直线：方向与参考线相差约 0.6° 且长度 ≥16 逻辑像素 ----
        var d1 = new InkDocument();
        var refLine = new Stroke { Tool = Tool.Line, Kind = StrokeKind.Line, Width = 3f };
        refLine.SetPoints(new[] { new Vector2(100f, 800f), new Vector2(300f, 800f) });
        d1.AppendStroke(refLine);

        var a = new Vector2(300f, 815f);                   // 距参考线 15 > 3（非共线）
        var raw = new Vector2(600f, 818f);                 // 300 长、约 0.57° 偏差
        Check.True(ShapeRelationSnap.TrySnap(d1, null, a, raw, 12f, out var snapped, out var kind),
                   "直线：方向平行的长线段应吸住");
        Check.Equal(ShapeRelationKind.Parallel, kind);
        Check.True(MathF.Abs(snapped.X - 600f) < 0.01f && MathF.Abs(snapped.Y - 815f) < 0.01f,
                   $"应投影到过起点的平行线 (600,815)，实际 {snapped}");
        Check.True(Vector2.Distance(ShapeRelationSnap.RefMid, new Vector2(200f, 800f)) < 0.01f,
                   $"应记录参考线段中点 (200,800)，实际 {ShapeRelationSnap.RefMid}");

        // 长度不足 16 逻辑像素：不吸（共线 / 垂足也都不命中）。
        Check.True(!ShapeRelationSnap.TrySnap(d1, null, a, new Vector2(a.X + 10f, a.Y + 0.1f), 12f,
                          out _, out _),
                   "长度 <16 逻辑像素不应平行吸附");
        // 角度超出 3.5°：不吸。
        Check.True(!ShapeRelationSnap.TrySnap(d1, null, a, new Vector2(a.X + 300f, a.Y + 21f), 12f,
                          out _, out _),
                   "角度 >3.5° 不应平行吸附");

        // ---- ② 矩形边 ----
        var d2 = new InkDocument();
        var rect = new Stroke { Tool = Tool.Rectangle, Kind = StrokeKind.Rectangle, Width = 3f };
        rect.SetPoints(new[] { new Vector2(600f, 800f), new Vector2(800f, 900f) });
        d2.AppendStroke(rect);

        var ra = new Vector2(590f, 910f);                  // 距左竖边 10 > 3，且不在角点上
        Check.True(ShapeRelationSnap.TrySnap(d2, null, ra, new Vector2(592f, 660f), 12f,
                          out snapped, out kind),
                   "矩形边：画竖线应平行吸附");
        Check.Equal(ShapeRelationKind.Parallel, kind);
        Check.True(MathF.Abs(snapped.X - 590f) < 0.01f && MathF.Abs(snapped.Y - 660f) < 0.01f,
                   $"应投影到过起点的竖线 (590,660)，实际 {snapped}");

        // ---- ③ 平行四边形的斜边 ----
        var d3 = new InkDocument();
        var para = new Stroke { Tool = Tool.Parallelogram, Kind = StrokeKind.Parallelogram, Width = 3f };
        para.SetShapeBox(1000f, 800f, 1200f, 900f);
        d3.AppendStroke(para);

        var pa = new Vector2(990f, 890f);                  // 距左斜边约 13.4 > 3
        var slopeDir = Vector2.Normalize(new Vector2(50f, -100f));
        var praw = pa + slopeDir * 200f;                   // 长度 200、与斜边严格平行
        Check.True(ShapeRelationSnap.TrySnap(d3, null, pa, praw, 12f, out snapped, out kind),
                   "平行四边形边：画斜线应平行吸附");
        Check.Equal(ShapeRelationKind.Parallel, kind);
        Check.True(Vector2.Distance(snapped, praw) < 0.01f,
                   $"应投影到与斜边平行的过 A 直线上，实际 {snapped}");
        Check.Near(850f, ShapeRelationSnap.RefMid.Y, 0.01f, "参考中点应落在斜边中点高度 850");
        Check.True(MathF.Abs(ShapeRelationSnap.RefMid.X - 1025f) < 0.01f
                   || MathF.Abs(ShapeRelationSnap.RefMid.X - 1175f) < 0.01f,
                   $"参考中点应是某条斜边中点，实际 {ShapeRelationSnap.RefMid}");

        ShapeRelationSnap.Clear();
        ShapeAnchorSnap.Clear();
    }

    [UnitTest]
    internal static void ShapeRelationSnap_CollinearExtension()
    {
        var doc = new InkDocument();
        var line = new Stroke { Tool = Tool.Line, Kind = StrokeKind.Line, Width = 3f };
        line.SetPoints(new[] { new Vector2(100f, 1500f), new Vector2(300f, 1500f) });
        doc.AppendStroke(line);

        // 从 Q 端同向延长：方向偏差约 2°。
        Check.True(ShapeRelationSnap.TrySnap(doc, null, new Vector2(300f, 1500f),
                          new Vector2(500f, 1507f), 12f, out var snapped, out var kind),
                   "从端点 Q 同向延长应共线吸附");
        Check.Equal(ShapeRelationKind.Collinear, kind);
        Check.True(Vector2.Distance(snapped, new Vector2(500f, 1500f)) < 0.01f,
                   $"延长线应吸到 (500,1500)，实际 {snapped}");
        Check.True(Vector2.Distance(ShapeRelationSnap.RefA, new Vector2(100f, 1500f)) < 0.01f);
        Check.True(Vector2.Distance(ShapeRelationSnap.RefB, new Vector2(300f, 1500f)) < 0.01f);

        // 从 P 端反向延长。
        Check.True(ShapeRelationSnap.TrySnap(doc, null, new Vector2(100f, 1500f),
                          new Vector2(-60f, 1503f), 12f, out snapped, out kind),
                   "从端点 P 反向延长也应共线吸附");
        Check.Equal(ShapeRelationKind.Collinear, kind);
        Check.True(Vector2.Distance(snapped, new Vector2(-60f, 1500f)) < 0.01f,
                   $"反向延长线应吸到 (-60,1500)，实际 {snapped}");

        // 角度偏离超过 3.5°：不吸。
        Check.True(!ShapeRelationSnap.TrySnap(doc, null, new Vector2(300f, 1500f),
                          new Vector2(500f, 1520f), 12f, out _, out _),
                   "偏离共线方向 >3.5° 不该吸");
        Check.True(!ShapeRelationSnap.Active && ShapeRelationSnap.Kind == ShapeRelationKind.None);

        // 起点在线段内部（不与端点重合）：不是共线延长情形，不吸。
        Check.True(!ShapeRelationSnap.TrySnap(doc, null, new Vector2(200f, 1500f),
                          new Vector2(400f, 1502f), 12f, out _, out _),
                   "起点不在端点不该触发共线延长");

        ShapeRelationSnap.Clear();
        ShapeAnchorSnap.Clear();
    }

    [UnitTest]
    internal static void ShapeRelationSnap_Priority_AnchorAltShift()
    {
        // 构造：参考线 (100,300)-(300,300)；第二线段端点 V=(256,300)；起点 A=(250,100)。
        // 指针 raw=(253,303)：离垂足 H=(250,300) 约 4.24，离 V 约 4.24 —— 两边都够得着。
        var doc = new InkDocument();
        var refLine = new Stroke { Tool = Tool.Line, Kind = StrokeKind.Line, Width = 3f };
        refLine.SetPoints(new[] { new Vector2(100f, 300f), new Vector2(300f, 300f) });
        doc.AppendStroke(refLine);
        var second = new Stroke { Tool = Tool.Line, Kind = StrokeKind.Line, Width = 3f };
        second.SetPoints(new[] { new Vector2(256f, 300f), new Vector2(456f, 300f) });
        doc.AppendStroke(second);

        var start = new Vector2(250f, 100f);
        var raw = new Vector2(253f, 303f);

        // 单独走关系吸附：确实会吸到垂足 H=(250,300)。
        Check.True(ShapeRelationSnap.TrySnap(doc, null, start, raw, 12f, out var relSnap, out var relKind),
                   "这一组几何对几何关系吸附应命中垂足");
        Check.Equal(ShapeRelationKind.PerpendicularFoot, relKind);
        Check.True(Vector2.Distance(relSnap, new Vector2(250f, 300f)) < 0.01f);

        // 统一入口：点锚点（V）优先于几何关系（H）。
        Check.True(ShapeRelationSnap.TrySnapLineEnd(doc, null, start, raw, 12f,
                          alt: false, shift: false, selfCheckMode: false, allowInSelfCheck: false,
                          out var chosen, out bool anchorHit, out bool relationHit),
                   "统一入口应命中");
        Check.True(anchorHit && !relationHit, "点锚点必须优先于几何关系吸附");
        Check.True(Vector2.Distance(chosen, new Vector2(256f, 300f)) < 0.01f,
                   $"应吸到第二线段端点 (256,300)，实际 {chosen}");
        Check.True(ShapeAnchorSnap.Active && !ShapeRelationSnap.Active,
                   "命中点锚点时状态应是锚点、关系吸附不激活");

        // ---- Alt 全关 ----
        var doc2 = new InkDocument();
        var line2 = new Stroke { Tool = Tool.Line, Kind = StrokeKind.Line, Width = 3f };
        line2.SetPoints(new[] { new Vector2(100f, 300f), new Vector2(300f, 300f) });
        doc2.AppendStroke(line2);
        var s2 = new Vector2(250f, 100f);                  // 垂足 H=(250,300)，不是线锚点（中点 200,300 远）
        var r2 = new Vector2(253f, 303f);

        Check.True(!ShapeRelationSnap.TrySnapLineEnd(doc2, null, s2, r2, 12f,
                          alt: true, shift: false, selfCheckMode: false, allowInSelfCheck: false,
                          out var altSnap, out bool altAnchor, out bool altRelation),
                   "Alt 按住时吸附必须全关");
        Check.True(!altAnchor && !altRelation && altSnap == r2,
                   "Alt 时点锚点与关系吸附都不命中、坐标原样");
        Check.True(!ShapeRelationSnap.Active && !ShapeAnchorSnap.Active,
                   "Alt 时不能残留任何吸附状态");

        // 同一个位置不按 Alt：关系吸附应当命中（证明 Alt 确实是唯一差别）。
        Check.True(ShapeRelationSnap.TrySnapLineEnd(doc2, null, s2, r2, 12f,
                          alt: false, shift: false, selfCheckMode: false, allowInSelfCheck: false,
                          out var relSnap2, out anchorHit, out relationHit),
                   "不按 Alt 时这一组几何应命中关系吸附");
        Check.True(!anchorHit && relationHit && ShapeRelationSnap.Kind == ShapeRelationKind.PerpendicularFoot);
        Check.True(Vector2.Distance(relSnap2, new Vector2(250f, 300f)) < 0.01f);

        // ---- Shift 让位角度锁（未命中点锚点时不再走关系吸附） ----
        Check.True(!ShapeRelationSnap.TrySnapLineEnd(doc2, null, s2, r2, 12f,
                          alt: false, shift: true, selfCheckMode: false, allowInSelfCheck: false,
                          out var shiftSnap, out bool shiftAnchor, out bool shiftRelation),
                   "未命中点锚点时 Shift 必须关掉几何关系吸附");
        Check.True(!shiftAnchor && !shiftRelation && shiftSnap == r2);
        Check.True(!ShapeRelationSnap.Active, "Shift 帧不能残留关系吸附状态");
        var locked = SelectionHandles.SnapEndPoint(s2, r2, gridSnap: true, noSnap: false,
                                                   out bool angleSnapped);
        Check.True(angleSnapped, "Shift 应走角度锁（正交 / 15° 网格）");
        Check.True(MathF.Abs(SelectionHandles.InclinationDegrees(s2, locked) - 90f) < 0.01f,
                   $"接近竖直的线在 Shift 下应锁到 90° 网格，实际 {SelectionHandles.InclinationDegrees(s2, locked)}°");

        // 但点锚点仍然最高：即使按着 Shift，命中锚点时锚点照样赢。
        Check.True(ShapeRelationSnap.TrySnapLineEnd(doc, null, start, raw, 12f,
                          alt: false, shift: true, selfCheckMode: false, allowInSelfCheck: false,
                          out chosen, out anchorHit, out relationHit),
                   "Shift 下命中点锚点仍应走锚点（点锚点最高优先级）");
        Check.True(anchorHit && !relationHit, "Shift 不应把点锚点让给几何关系");
        Check.True(Vector2.Distance(chosen, new Vector2(256f, 300f)) < 0.01f);

        // ---- 自检默认关（AllowInSelfCheck = false） ----
        Check.True(!ShapeRelationSnap.TrySnapLineEnd(doc, null, start, raw, 12f,
                          alt: false, shift: false, selfCheckMode: true, allowInSelfCheck: false,
                          out _, out _, out _),
                   "自检模式默认不允许吸附（保护旧 --shapetest / --handletest）");
        Check.True(ShapeRelationSnap.TrySnapLineEnd(doc, null, start, raw, 12f,
                          alt: false, shift: false, selfCheckMode: true, allowInSelfCheck: true,
                          out _, out _, out _),
                   "专项自检打开 AllowInSelfCheck 后应恢复吸附");

        ShapeRelationSnap.Clear();
        ShapeAnchorSnap.Clear();
    }
}
