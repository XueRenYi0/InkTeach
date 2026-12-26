// [职责] 概率统计「正态分布曲线」装饰层（Direct2D 原生）：3σ 三层递进阴影与轴下三层水平跨度指示线（68.3% / 95.4% / 99.7%，带端点短竖小箭头与白底标签）、虚线对称轴 x=μ、区间概率半透明阴影与精确误差函数概率标签。
// [测试] --conicpaneltest / --shapetest / --unittest UnitCircleAndNormal

using System;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed partial class OverlayWindow
{
    private static readonly Color4 NormalBand1 = new(0.145f, 0.420f, 0.922f, 0.26f);
    private static readonly Color4 NormalBand2 = new(0.231f, 0.510f, 0.965f, 0.16f);
    private static readonly Color4 NormalBand3 = new(0.376f, 0.647f, 0.980f, 0.09f);
    private static readonly Color4 NormalBandLabel = new(0.110f, 0.239f, 0.659f, 0.96f);
    private static readonly Color4 NormalAxisCol = new(0.32f, 0.35f, 0.42f, 0.82f);
    private static readonly Color4 NormalIntervalFill = new(0.490f, 0.231f, 0.930f, 0.24f);
    private static readonly Color4 NormalIntervalEdge = new(0.420f, 0.180f, 0.860f, 0.96f);
    // 3σ 三层水平跨度指示线（极淡轻巧，不抢钟形曲线）：线身更淡、端点短竖/小箭头略提一点对比。
    private static readonly Color4 NormalSigmaSpan = new(0.259f, 0.392f, 0.639f, 0.38f);
    private static readonly Color4 NormalSigmaCap = new(0.259f, 0.392f, 0.639f, 0.56f);

    // 3σ 跨度标注版面（逻辑像素）：默认下视野 0.9 格时三层自上而下清晰错开，底部避开 -y 拉轴手柄。
    private const float NormalSpanMinBelowLogical = 61f;    // 轴下空间不足则回退竖排（旧存档 / 视野被拉贴轴）
    private const float NormalSpanTopPadLogical = 5f;
    private const float NormalSpanBottomPadLogical = 11f;
    private const float NormalSpanFontLogical = 10.5f;
    private const float NormalSpanMinFontLogical = 8f;
    private const float NormalSpanMaxSpacingLogical = 23f;

    /// <summary>画在曲线主体之前：3σ 三层递进阴影 + 任意区间概率阴影（不压暗曲线本体）。</summary>
    private void DrawNormalDistFills(Stroke s, Matrix3x2? extra)
    {
        if (s == null || s.Kind != StrokeKind.NormalDist || s.Points.Count < 2) return;
        if (s.PreviewNoAux || s.PreviewSmooth) return;
        var box = ElemFuncGeometry.BoxLocal(s);
        if (box.IsEmpty) return;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float sigma = ElemFuncNormal.EffectiveSigma(s), mu = ElemFuncNormal.EffectiveMu(s);
        if (s.FocusTriangle)
        {
            Color4[] cols = { NormalBand3, NormalBand2, NormalBand1 };
            for (int k = 3; k >= 1; k--)
                FillUnderNormalCurve(m, o, unit, minU, maxU, minV, maxV, mu, sigma,
                    mu - k * sigma, mu + k * sigma, cols[k - 1]);
        }
        if (s.FuncShowInterval)
        {
            ElemFuncInterval.EffectiveInterval(s, out float x1, out float x2);
            FillUnderNormalCurve(m, o, unit, minU, maxU, minV, maxV, mu, sigma,
                x1, x2, NormalIntervalFill);
        }
    }

    /// <summary>画在曲线主体之后：3σ 教材数值标注 / 对称轴虚线 / 区间边界与概率标签。</summary>
    private void DrawNormalDistOverlays(Stroke s, Matrix3x2? extra)
    {
        if (s == null || s.Kind != StrokeKind.NormalDist || s.Points.Count < 2) return;
        if (s.PreviewNoAux || s.PreviewSmooth) return;
        var box = ElemFuncGeometry.BoxLocal(s);
        if (box.IsEmpty) return;
        ElemFuncGeometry.LocalFrame4(s, out var o, out float unit, out float minU, out float maxU,
            out float minV, out float maxV);
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float ui = Dpi / 96f;
        float sigma = ElemFuncNormal.EffectiveSigma(s), mu = ElemFuncNormal.EffectiveMu(s);
        if (s.FocusTriangle)
            DrawNormal3SigmaLabels(box, m, o, unit, minU, maxU, minV, maxV, mu, sigma, ui);
        if (s.FuncShowAreaRect)
            DrawNormalAxisLine(s, box, m, o, unit, minU, maxU, mu, ui);
        if (s.FuncShowInterval)
            DrawNormalIntervalOverlay(s, box, m, o, unit, minU, maxU, minV, maxV, mu, sigma, ui);
    }

    private void FillUnderNormalCurve(Matrix3x2 m, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV,
        float mu, float sigma, float xa, float xb, Color4 fill)
    {
        xa = Math.Clamp(xa, minU, maxU);
        xb = Math.Clamp(xb, minU, maxU);
        if (!(xb > xa + 1e-4f)) return;
        int n = Math.Clamp((int)MathF.Ceiling((xb - xa) * unit / 2.5f), 24, 160);
        float baseV = Math.Clamp(0f, minV, maxV);
        float baseY = o.Y - baseV * unit;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            Vector2 Top(float t)
            {
                float x = xa + (xb - xa) * t;
                float v = Math.Clamp(ElemFuncNormal.VisualValue(sigma, mu, x), minV, maxV);
                return Vector2.Transform(new Vector2(o.X + x * unit, o.Y - v * unit), m);
            }
            sink.BeginFigure(Top(0f), FigureBegin.Filled);
            for (int i = 1; i <= n; i++) sink.AddLine(Top(i / (float)n));
            sink.AddLine(Vector2.Transform(new Vector2(o.X + xb * unit, baseY), m));
            sink.AddLine(Vector2.Transform(new Vector2(o.X + xa * unit, baseY), m));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        _ctx.FillGeometry(geo, Brush(fill));
    }

    /// <summary>
    /// 3σ 教材百分比标尺（2026-12-26 精修）：x 轴下方三层嵌套水平双向跨度指示线——
    /// 68.3% 跨 [μ−σ, μ+σ]（最上最短）、95.4% 跨 [μ−2σ, μ+2σ]（居中）、99.7% 跨 [μ−3σ, μ+3σ]（最下最长），
    /// 每层「左端小短竖 + 外指小箭头 — 百分比白底标签 — 右端小短竖 + 外指小箭头」，贴合人教版选择性必修三插图风格。
    /// 默认下视野 0.9 格（CreationBottomUnits）留足轴下空间，三层与底部 -y 拉轴手柄互不拥挤；
    /// 旧存档 / 下视野被拉得贴近 x 轴时回退为曲线中央竖排，保持可读。
    /// </summary>
    private void DrawNormal3SigmaLabels(in RectF box, Matrix3x2 m, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float mu, float sigma, float ui)
    {
        float scale = MathF.Sqrt(MathF.Abs(m.M11 * m.M22 - m.M12 * m.M21));
        if (!(scale > 1e-3f) || !float.IsFinite(scale)) scale = 1f;
        float belowPx = MathF.Max(0f, -minV * unit * scale);
        if (belowPx >= NormalSpanMinBelowLogical * ui)
            DrawNormalSigmaSpans(box, m, o, unit, minU, maxU, mu, sigma, ui, belowPx, scale);
        else
            DrawNormal3SigmaStack(box, m, o, unit, minU, maxU, minV, maxV, mu, sigma, ui);
    }

    /// <summary>轴下三层嵌套水平跨度指示线：每层一条淡线 + 两端小短竖/外指小箭头 + 居中白底百分比标签。</summary>
    private void DrawNormalSigmaSpans(in RectF box, Matrix3x2 m, Vector2 o, float unit,
        float minU, float maxU, float mu, float sigma, float ui, float belowPx, float scale)
    {
        float topPad = NormalSpanTopPadLogical * ui;
        float botPad = NormalSpanBottomPadLogical * ui;
        float gap = 1.5f * ui;
        float maxCapH = (belowPx - topPad - botPad - 2f * gap) / 3f;
        float fontPx = Math.Clamp((maxCapH - 3f) / 1.35f,
            NormalSpanMinFontLogical * ui, NormalSpanFontLogical * ui);
        float capH = fontPx * 1.35f + 3f;       // DecorLabelCanvas 白底高 = 文字行高 + 上下各 1.5
        float spacing = (belowPx - topPad - botPad - capH) * 0.5f;
        spacing = MathF.Min(spacing, NormalSpanMaxSpacingLogical * ui);
        float firstCenter = topPad + capH * 0.5f;
        float pxToLocal = 1f / MathF.Max(scale, 1e-3f);   // 画布物理像素 → 局部坐标（局部 1 单位 = 1 像素）
        float lineW = MathF.Max(1f, 1.1f * ui);
        float tickLocal = 4.2f * ui * pxToLocal;
        float headLocal = 4.2f * ui * pxToLocal;
        float spreadLocal = 3.0f * ui * pxToLocal;
        float labelHalfLocal = 24f * ui * pxToLocal;

        for (int k = 1; k <= 3; k++)
        {
            float xa = MathF.Max(minU, mu - k * sigma);
            float xb = MathF.Min(maxU, mu + k * sigma);
            if (!(xb > xa + 0.05f)) continue;
            float yLocal = o.Y + (firstCenter + (k - 1) * spacing) * pxToLocal;
            float lx = o.X + xa * unit, rx = o.X + xb * unit;
            var pL = new Vector2(lx, yLocal);
            var pR = new Vector2(rx, yLocal);
            // 水平跨度线（中段被百分比白底标签自然压住）。
            SolidSegment(pL, pR, m, NormalSigmaSpan, lineW, false, 0f, 0f);
            // 左端：小短竖 + 外指小箭头；右端对称。
            DrawNormalSigmaCap(pL, +1f, tickLocal, headLocal, spreadLocal, m, lineW);
            DrawNormalSigmaCap(pR, -1f, tickLocal, headLocal, spreadLocal, m, lineW);
            float midX = Math.Clamp(o.X + (xa + xb) * 0.5f * unit,
                box.MinX + labelHalfLocal, MathF.Max(box.MinX + labelHalfLocal, box.MaxX - labelHalfLocal));
            DecorLabelCanvas(Vector2.Transform(new Vector2(midX, yLocal), m),
                ElemFuncNormal.FormatSigmaPercent(k), NormalBandLabel, fontPx, backing: true, backingAlpha: 0.88f);
        }
    }

    /// <summary>跨度线一端的端点记号：小短竖 + 由线内指向端点的外指小箭头（dirSign = +1 左端 / −1 右端）。</summary>
    private void DrawNormalSigmaCap(Vector2 tipLocal, float dirSign, float tickLocal, float headLocal,
        float spreadLocal, in Matrix3x2 m, float width)
    {
        var tickTop = new Vector2(tipLocal.X, tipLocal.Y - tickLocal);
        var tickBottom = new Vector2(tipLocal.X, tipLocal.Y + tickLocal);
        SolidSegment(tickTop, tickBottom, m, NormalSigmaCap, width, false, 0f, 0f);
        var wingA = new Vector2(tipLocal.X + dirSign * headLocal, tipLocal.Y - spreadLocal);
        var wingB = new Vector2(tipLocal.X + dirSign * headLocal, tipLocal.Y + spreadLocal);
        SolidSegment(wingA, tipLocal, m, NormalSigmaCap, width, false, 0f, 0f);
        SolidSegment(wingB, tipLocal, m, NormalSigmaCap, width, false, 0f, 0f);
    }

    /// <summary>回退竖排：轴下没有足够空间时（旧存档 / 下视野被拉贴轴）在曲线中央竖直叠标，不压轴。</summary>
    private void DrawNormal3SigmaStack(in RectF box, Matrix3x2 m, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float mu, float sigma, float ui)
    {
        float peakVis = ElemFuncNormal.VisualValue(sigma, mu, mu);
        float effectivePeak = MathF.Max(0.05f, MathF.Min(peakVis, maxV));
        float[] frac = { 0.70f, 0.43f, 0.16f };
        float xLocal = Math.Clamp(o.X + Math.Clamp(mu, minU, maxU) * unit, box.MinX + 14f, box.MaxX - 14f);
        for (int k = 1; k <= 3; k++)
        {
            float v = Math.Clamp(effectivePeak * frac[k - 1], minV, maxV);
            var local = new Vector2(xLocal, o.Y - v * unit);
            local.Y = Math.Clamp(local.Y, box.MinY + 12f, box.MaxY - 12f);
            DecorLabelCanvas(Vector2.Transform(local, m), ElemFuncNormal.FormatSigmaPercent(k),
                NormalBandLabel, 11f * ui, backing: true);
        }
    }

    private void DrawNormalAxisLine(Stroke s, in RectF box, Matrix3x2 m, Vector2 o, float unit,
        float minU, float maxU, float mu, float ui)
    {
        float u = Math.Clamp(mu, minU, maxU);
        float lx = o.X + u * unit;
        SolidSegment(new Vector2(lx, box.MinY), new Vector2(lx, box.MaxY), m, NormalAxisCol,
            MathF.Max(1.2f, s.Width * 0.55f), dashed: true, 6f * ui, 4.5f * ui);
        var local = new Vector2(lx, box.MinY);
        DecorLabelCanvas(Vector2.Transform(local, m) + new Vector2(0f, 12f * ui),
            ElemFuncNormal.FormatMuAxisLabel(mu), NormalAxisCol, 10f * ui, backing: true);
    }

    private void DrawNormalIntervalOverlay(Stroke s, in RectF box, Matrix3x2 m, Vector2 o, float unit,
        float minU, float maxU, float minV, float maxV, float mu, float sigma, float ui)
    {
        ElemFuncInterval.EffectiveInterval(s, out float x1, out float x2);
        float xa = Math.Clamp(x1, minU, maxU), xb = Math.Clamp(x2, minU, maxU);
        float baseV = Math.Clamp(0f, minV, maxV);
        float baseY = o.Y - baseV * unit;
        float edgeW = MathF.Max(1.4f, s.Width * 0.55f);
        void Edge(float x)
        {
            float v = Math.Clamp(ElemFuncNormal.VisualValue(sigma, mu, x), minV, maxV);
            var top = new Vector2(o.X + x * unit, o.Y - v * unit);
            var bottom = new Vector2(o.X + x * unit, baseY);
            SolidSegment(top, bottom, m, NormalIntervalEdge, edgeW, dashed: true, 5.5f * ui, 4f * ui);
        }
        if (xb > xa + 1e-4f)
        {
            Edge(xa);
            Edge(xb);
        }
        string text = ElemFuncNormal.FormatIntervalProbability(x1, x2, mu, sigma);
        var topLeft = Vector2.Transform(new Vector2(box.MinX, box.MinY), m)
                      + new Vector2(12f * ui, 12f * ui);
        DecorLabelCanvas(topLeft, text, NormalIntervalEdge, 11f * ui, backing: true, align: 3);
    }
}
