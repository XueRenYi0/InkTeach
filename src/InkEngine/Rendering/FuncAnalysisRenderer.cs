// [职责] M4 自定义函数教学装饰层（Direct2D 独立渲染器，非 partial）：导函数 y=f'(x) 虚线叠加 / 零点极值点标注 / 水平穿线 y=m、交点红点与计数胶囊。
// [测试] --unittest CustomFuncAndTemplates / --conicpaneltest

using System;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace InkEngine;

internal static class FuncAnalysisRenderer
{
    private static readonly Color4 FuncDerivativeStroke = new(0.024f, 0.714f, 0.831f, 0.95f); // #06B6D4
    private static readonly Color4 FuncDerivativeText = new(0.016f, 0.49f, 0.58f, 1f);
    private static readonly Color4 FuncScanStroke = new(0.925f, 0.282f, 0.600f, 0.95f);     // #EC4899
    private static readonly Color4 FuncScanText = new(0.745f, 0.14f, 0.44f, 1f);
    private static readonly Color4 FuncScanDot = new(0.937f, 0.267f, 0.267f, 1f);           // #EF4444
    private static readonly Color4 FuncCriticalProjection = new(0.58f, 0.64f, 0.72f, 0.55f);

    private static readonly Color4 FuncMaxDot = new(0.937f, 0.267f, 0.267f, 1f);            // #EF4444
    private static readonly Color4 FuncMaxText = new(0.78f, 0.12f, 0.12f, 1f);
    private static readonly Color4 FuncMinDot = new(0.063f, 0.725f, 0.506f, 1f);            // #10B981
    private static readonly Color4 FuncMinText = new(0.02f, 0.52f, 0.35f, 1f);
    private static readonly Color4 FuncZeroDot = new(0.145f, 0.388f, 0.922f, 1f);           // #2563EB
    private static readonly Color4 FuncZeroText = new(0.10f, 0.28f, 0.78f, 1f);
    private static readonly Color4 FuncInterceptDot = new(0.392f, 0.455f, 0.545f, 1f);       // #64748B
    private static readonly Color4 FuncInterceptText = new(0.29f, 0.35f, 0.44f, 1f);

    /// <summary>OverlayWindow 渲染辅助委托集合（画刷缓存 / 文本格式 / 量宽 / 电平标签）。</summary>
    private readonly struct Env
    {
        public readonly ID2D1DeviceContext Ctx;
        public readonly Func<Color4, ID2D1SolidColorBrush> Brush;
        public readonly Func<int, IDWriteTextFormat> FormulaFormat;
        public readonly Func<string, IDWriteTextFormat, float> MeasureText;
        public readonly Action<string, Vector2, Color4, IDWriteTextFormat, float, float> DrawTag;

        public Env(ID2D1DeviceContext ctx, Func<Color4, ID2D1SolidColorBrush> brush,
            Func<int, IDWriteTextFormat> formulaFormat,
            Func<string, IDWriteTextFormat, float> measureText,
            Action<string, Vector2, Color4, IDWriteTextFormat, float, float> drawTag)
        {
            Ctx = ctx; Brush = brush; FormulaFormat = formulaFormat;
            MeasureText = measureText; DrawTag = drawTag;
        }
    }

    private static Color4 CriticalDotColor(CriticalKind kind) => kind switch
    {
        CriticalKind.LocalMax => FuncMaxDot,
        CriticalKind.LocalMin => FuncMinDot,
        CriticalKind.Zero => FuncZeroDot,
        _ => FuncInterceptDot,
    };

    private static Color4 CriticalTextColor(CriticalKind kind) => kind switch
    {
        CriticalKind.LocalMax => FuncMaxText,
        CriticalKind.LocalMin => FuncMinText,
        CriticalKind.Zero => FuncZeroText,
        _ => FuncInterceptText,
    };

    private static bool RectsOverlap(in RectF a, in RectF b)
        => a.MinX <= b.MaxX && a.MaxX >= b.MinX && a.MinY <= b.MaxY && a.MaxY >= b.MinY;

    /// <summary>M4 自定义函数教学装饰统一入口（画在不选中也可见的内容层，并随幽灵预览 extra 联动）。</summary>
    internal static void DrawElemFuncAnalysis(ID2D1DeviceContext ctx, uint dpi, Stroke s, Matrix3x2? extra,
        Func<Color4, ID2D1SolidColorBrush> brush, Func<int, IDWriteTextFormat> formulaFormat,
        Func<string, IDWriteTextFormat, float> measureText,
        Action<string, Vector2, Color4, IDWriteTextFormat, float, float> drawTag)
    {
        if (s == null || s.Kind != StrokeKind.CustomFunc || s.PreviewNoAux
            || s.ConicDemoOn || s.Points.Count < 2) return;
        if (!s.CustomFuncShowDerivative && !s.CustomFuncShowCriticalPoints && !s.CustomFuncShowScanLine)
            return;
        var box = ElemFuncGeometry.BoxLocal(s);
        if (box.IsEmpty) return;
        float halfShort = MathF.Min(box.MaxX - box.MinX, box.MaxY - box.MinY) * 0.5f;
        if (!(halfShort > 0.5f)) return;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        if (!(maxU > minU) || !(maxV > minV) || !(unit > 1e-4f)) return;

        var env = new Env(ctx, brush, formulaFormat, measureText, drawTag);
        var mat = s.Transform * (extra ?? Matrix3x2.Identity);
        float unitPx = MathF.Max(0.75f, dpi / 96f);
        if (s.CustomFuncShowDerivative)
            DrawFuncDerivative(in env, s, mat, unitPx, box, halfShort);
        if (s.CustomFuncShowScanLine)
            DrawFuncScanLine(in env, s, mat, unitPx, o, unit, minU, maxU, minV, maxV, box, halfShort);
        if (s.CustomFuncShowCriticalPoints)
            DrawFuncCriticalPoints(in env, s, mat, unitPx, o, unit, minU, maxU, minV, maxV, box, halfShort);
    }

    private static void DrawFuncDerivative(in Env env, Stroke s, in Matrix3x2 mat, float unitPx,
        in RectF box, float halfShort)
    {
        var ctx = env.Ctx;
        var lines = ElemFuncAnalysis.DerivativePolylines(s);
        if (lines.Count > 0)
        {
            bool any = false;
            using (var geo = Gfx.D2DFactory.CreatePathGeometry())
            {
                using (var sink = geo.Open())
                {
                    for (int i = 0; i < lines.Count; i++)
                    {
                        var line = lines[i];
                        if (line.Count < 2) continue;
                        sink.BeginFigure(Vector2.Transform(line[0], mat), FigureBegin.Hollow);
                        for (int k = 1; k < line.Count; k++)
                            sink.AddLine(Vector2.Transform(line[k], mat));
                        sink.EndFigure(FigureEnd.Open);
                        any = true;
                    }
                    sink.Close();
                }
                if (any)
                {
                    ctx.DrawGeometry(geo, env.Brush(FuncDerivativeStroke),
                        MathF.Max(1.6f * unitPx, s.Width * 0.72f),
                        Gfx.StyleFor(StrokeDash.Dashed));
                }
            }
        }

        if (!ElemFuncAnalysis.TryDerivativeLabelAnchor(s, out var anchor)) return;
        var saved = ctx.Transform;
        ctx.Transform = mat * saved;
        try
        {
            float pxF = Math.Clamp(halfShort * 0.16f, 9f, 16f);
            int px = Math.Max(8, (int)MathF.Round(pxF));
            var fmt = env.FormulaFormat(px);
            float textH = px * 1.45f;
            const string text = "f'(x)";
            float w = MathF.Max(env.MeasureText(text, fmt), px * 1.6f);
            var center = new Vector2((box.MinX + box.MaxX) * 0.5f, (box.MinY + box.MaxY) * 0.5f);
            var dir = center - anchor;
            float len = dir.Length();
            dir = len > 1e-4f ? dir / len : new Vector2(0f, 1f);
            var at = anchor + dir * (textH * 0.9f + 4f);
            float halfW = w * 0.5f + 4f;
            float minX = box.MinX + halfW + 2f;
            float maxX = MathF.Max(minX, box.MaxX - halfW - 2f);
            at.X = Math.Clamp(at.X, minX, maxX);
            float minY = box.MinY + textH * 0.5f + 2f;
            float maxY = MathF.Max(minY, box.MaxY - textH * 0.5f - 2f);
            at.Y = Math.Clamp(at.Y, minY, maxY);
            env.DrawTag(text, at, FuncDerivativeText, fmt, w, textH);
        }
        finally { ctx.Transform = saved; }
    }

    private static void DrawFuncScanLine(in Env env, Stroke s, in Matrix3x2 mat, float unitPx, Vector2 o,
        float unit, float minU, float maxU, float minV, float maxV, in RectF box, float halfShort)
    {
        var ctx = env.Ctx;
        float m = ElemFuncAnalysis.EffectiveScanY(s);
        var la = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, minU, m);
        var lb = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV, maxU, m);
        ctx.DrawLine(Vector2.Transform(la, mat), Vector2.Transform(lb, mat),
            env.Brush(FuncScanStroke), MathF.Max(1.6f * unitPx, s.Width * 0.75f),
            Gfx.StyleFor(StrokeDash.Dashed));

        var hits = ElemFuncAnalysis.SolveHorizontalIntersections(s, m);
        float dotR = MathF.Max(3.8f * unitPx, s.Width * 0.9f + 1.2f * unitPx);
        var white = env.Brush(new Color4(1f, 1f, 1f, 0.96f));
        var red = env.Brush(FuncScanDot);
        for (int i = 0; i < hits.Count; i++)
        {
            var hit = hits[i];
            var c = Vector2.Transform(hit.LocalPos, mat);
            ctx.FillEllipse(new Ellipse(c, dotR + 1.6f * unitPx, dotR + 1.6f * unitPx), white);
            if (hit.IsTangent)
            {
                float ring = dotR + 3.1f * unitPx;
                ctx.DrawEllipse(new Ellipse(c, ring, ring), red,
                    MathF.Max(1.5f * unitPx, s.Width * 0.45f));
            }
            ctx.FillEllipse(new Ellipse(c, dotR, dotR), red);
        }

        bool snapped = ElemFuncAnalysis.SnapHintOfValue(s, m, out string hint);
        string text = ElemFuncAnalysis.FormatScanReadout(m, hits.Count, snapped, hint);
        var saved = ctx.Transform;
        ctx.Transform = mat * saved;
        try
        {
            float pxF = Math.Clamp(halfShort * 0.15f, 8f, 15f);
            int px = Math.Max(8, (int)MathF.Round(pxF));
            var fmt = env.FormulaFormat(px);
            float textH = px * 1.45f;
            float w = MathF.Max(env.MeasureText(text, fmt), px * 3f);
            float halfW = w * 0.5f + 4f;
            float minX = box.MinX + halfW + 2f;
            float maxX = MathF.Max(minX, box.MaxX - halfW - 2f);
            float minY = box.MinY + textH * 0.5f + 2f;
            float maxY = MathF.Max(minY, box.MaxY - textH * 0.5f - 2f);
            float inset = 18f * unitPx;
            float gap = 4f * unitPx;
            float aboveY = la.Y - gap - (textH * 0.5f + 2f);
            float belowY = la.Y + gap + textH * 0.5f + 2f;
            float y = aboveY < minY ? belowY : aboveY;
            var center = new Vector2(Math.Clamp(box.MinX + inset + halfW, minX, maxX),
                Math.Clamp(y, minY, maxY));
            env.DrawTag(text, center, FuncScanText, fmt, w, textH);
        }
        finally { ctx.Transform = saved; }
    }

    private static void DrawFuncCriticalPoints(in Env env, Stroke s, in Matrix3x2 mat, float unitPx,
        Vector2 o, float unit, float minU, float maxU, float minV, float maxV, in RectF box, float halfShort)
    {
        var cps = ElemFuncAnalysis.AnalyzeCriticalPoints(s);
        if (cps.Count == 0) return;
        float dotR = MathF.Max(3.3f * unitPx, s.Width * 0.85f + 1.0f * unitPx);
        DrawCriticalProjections(in env, cps, mat, unitPx, s.Width, o, unit, minU, maxU, minV, maxV);
        DrawCriticalDots(in env, cps, mat, dotR, unitPx);
        DrawCriticalLabels(in env, cps, mat, dotR, unitPx, box, halfShort);
    }

    private static void DrawCriticalProjections(in Env env, System.Collections.Generic.List<CriticalPoint> cps,
        in Matrix3x2 mat, float unitPx, float strokeWidth, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV)
    {
        var ctx = env.Ctx;
        // 极值点到 x 轴的垂直淡虚线投影（直观呼应导函数零点）。
        bool anyProjection = false;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            for (int i = 0; i < cps.Count; i++)
            {
                var cp = cps[i];
                if (cp.Kind is not (CriticalKind.LocalMax or CriticalKind.LocalMin)) continue;
                var top = Vector2.Transform(cp.LocalPos, mat);
                var axisLocal = ElemFuncGeometry.ToLocal(o, unit, minU, maxU, minV, maxV,
                    cp.MathX, 0f);
                var bottom = Vector2.Transform(axisLocal, mat);
                if (Vector2.DistanceSquared(top, bottom) < 1e-4f) continue;
                sink.BeginFigure(top, FigureBegin.Hollow);
                sink.AddLine(bottom);
                sink.EndFigure(FigureEnd.Open);
                anyProjection = true;
            }
            sink.Close();
        }
        if (anyProjection)
        {
            ctx.DrawGeometry(geo, env.Brush(FuncCriticalProjection),
                MathF.Max(1.0f * unitPx, strokeWidth * 0.40f),
                Gfx.StyleFor(StrokeDash.Dashed));
        }
    }

    private static void DrawCriticalDots(in Env env, System.Collections.Generic.List<CriticalPoint> cps,
        in Matrix3x2 mat, float dotR, float unitPx)
    {
        var ctx = env.Ctx;
        var white = env.Brush(new Color4(1f, 1f, 1f, 0.96f));
        for (int i = 0; i < cps.Count; i++)
        {
            var cp = cps[i];
            var c = Vector2.Transform(cp.LocalPos, mat);
            ctx.FillEllipse(new Ellipse(c, dotR + 1.6f * unitPx, dotR + 1.6f * unitPx), white);
            ctx.FillEllipse(new Ellipse(c, dotR, dotR), env.Brush(CriticalDotColor(cp.Kind)));
        }
    }

    private static void DrawCriticalLabels(in Env env, System.Collections.Generic.List<CriticalPoint> cps,
        in Matrix3x2 mat, float dotR, float unitPx, in RectF box, float halfShort)
    {
        var ctx = env.Ctx;
        var saved = ctx.Transform;
        ctx.Transform = mat * saved;
        try
        {
            float pxF = Math.Clamp(halfShort * 0.15f, 8f, 15f);
            int px = Math.Max(8, (int)MathF.Round(pxF));
            var fmt = env.FormulaFormat(px);
            float textH = px * 1.45f;
            var placed = new RectF[ElemFuncAnalysis.MaxCriticalPoints];
            int placedCount = 0;
            float minY = box.MinY + textH * 0.5f + 2f;
            float maxY = box.MaxY - textH * 0.5f - 2f;
            if (!(maxY >= minY)) { maxY = minY; }
            for (int i = 0; i < cps.Count; i++)
            {
                var cp = cps[i];
                string text = cp.Label;
                float w = MathF.Max(env.MeasureText(text, fmt), px * 1.4f);
                float halfW = w * 0.5f + 4f;
                var best = PickCriticalLabel(in cp, i, halfW, textH, dotR, px, box, minY, maxY,
                    placed, placedCount, out var bestRect);
                env.DrawTag(text, best, CriticalTextColor(cp.Kind), fmt, w, textH);
                if (placedCount < placed.Length) placed[placedCount++] = bestRect;
            }
        }
        finally { ctx.Transform = saved; }
    }

    private static Vector2 PickCriticalLabel(in CriticalPoint cp, int index, float halfW, float textH,
        float dotR, int px, in RectF box, float minY, float maxY, RectF[] placed, int placedCount,
        out RectF bestRect)
    {
        float minX = box.MinX + halfW + 2f;
        float maxX = MathF.Max(minX, box.MaxX - halfW - 2f);
        float cx = Math.Clamp(cp.LocalPos.X, minX, maxX);
        float gap = dotR + textH * 0.5f + 4f;
        float prefer = cp.Kind == CriticalKind.LocalMin ? 1f : -1f;
        float baseY = cp.LocalPos.Y + prefer * gap;
        var best = new Vector2(cx, Math.Clamp(baseY, minY, maxY));
        bestRect = MakeLabelRect(best, halfW, textH);
        // 候选：偏好侧 ±1.0 / 对侧 1.0 / 偏好侧 1.9 / 对侧 1.9 / 偏好侧 2.8 / 对侧 2.8。
        for (int c = 0; c < 6; c++)
        {
            float dir = ((c & 1) == 0) ? prefer : -prefer;
            float mul = 1f + (c >> 1) * 0.9f;
            float cy = Math.Clamp(cp.LocalPos.Y + dir * gap * mul, minY, maxY);
            var cand = new Vector2(cx, cy);
            var rect = MakeLabelRect(cand, halfW, textH);
            if (OverlapsPlaced(in rect, placed, placedCount)) continue;
            return cand;
        }
        // 全部候选都重叠：交替上下再多让一格（尽量别压住已画标签）。
        float fallbackDir = ((index & 1) == 0) ? prefer : -prefer;
        best = new Vector2(cx, Math.Clamp(cp.LocalPos.Y + fallbackDir * gap * 1.5f, minY, maxY));
        bestRect = MakeLabelRect(best, halfW, textH);
        return best;
    }

    private static RectF MakeLabelRect(Vector2 center, float halfW, float textH)
        => new()
        {
            MinX = center.X - halfW, MinY = center.Y - textH * 0.5f - 2f,
            MaxX = center.X + halfW, MaxY = center.Y + textH * 0.5f + 2f,
        };

    private static bool OverlapsPlaced(in RectF rect, RectF[] placed, int placedCount)
    {
        for (int k = 0; k < placedCount; k++)
        {
            var padded = new RectF
            {
                MinX = placed[k].MinX - 1.5f, MinY = placed[k].MinY - 1.5f,
                MaxX = placed[k].MaxX + 1.5f, MaxY = placed[k].MaxY + 1.5f,
            };
            if (RectsOverlap(in rect, in padded)) return true;
        }
        return false;
    }
}
