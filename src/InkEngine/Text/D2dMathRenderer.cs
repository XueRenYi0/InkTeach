// [职责] 纯 Direct2D / DirectWrite 矢量数学公式排版与渲染器（配合 D2dMathEngine.cs，零 SkiaSharp / 零 CSharpMath / 零子进程 IPC）。
// [测试] --unittest Ai

using System;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace InkEngine;

internal static partial class D2dMathEngine
{
    // =========================================================================
    //  2. 递归基线排版测量（纯数值，零 GDI+，零进程）
    // =========================================================================

    private static float MeasureGlyphWidth(string text, float fontSize, bool italic)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        float w = 0f;
        foreach (char ch in text)
        {
            if (ch == ' ') { w += fontSize * 0.28f; continue; }
            if (ch >= 0x2E80 && ch <= 0x9FFF || ch >= 0xF900 && ch <= 0xFAFF || ch >= 0xFF00 && ch <= 0xFFEF)
            { w += fontSize * 1.0f; continue; }
            if (ch is 'i' or 'l' or 'I' or '1' or '.' or ',' or '\'' or '′' or '|' or '!')
            { w += fontSize * 0.36f; continue; }
            if (ch is 'm' or 'w' or 'M' or 'W' or '∑' or '∏' or '⋃' or '⋂' or '∞' or '±' or '×' or '÷' or '≤' or '≥' or '≠' or '≈' or '→' or '⇒' or '⇔')
            { w += fontSize * 0.82f; continue; }
            if (ch is '(' or ')' or '[' or ']' or '{' or '}')
            { w += fontSize * 0.42f; continue; }
            w += fontSize * (italic ? 0.58f : 0.56f);
        }
        return w;
    }

    private static void Layout(D2dMathBox n)
    {
        if (n == null) return;
        float fs = MathF.Max(8f, n.FontSize);
        float axis = fs * 0.28f;

        switch (n.Kind)
        {
            case D2dMathKind.Text:
                n.Width = MeasureGlyphWidth(n.Text, fs, n.Italic);
                n.Ascent = fs * (n.IsBigOp ? 0.92f : 0.82f);
                n.Descent = fs * (n.IsBigOp ? 0.36f : 0.26f);
                break;
            case D2dMathKind.Row: LayoutRow(n, fs); break;
            case D2dMathKind.Frac: LayoutFrac(n, fs, axis); break;
            case D2dMathKind.Sqrt: LayoutSqrt(n, fs); break;
            case D2dMathKind.Script: LayoutScript(n, fs); break;
            case D2dMathKind.Accent: LayoutAccent(n, fs); break;
            case D2dMathKind.Delim: LayoutDelim(n, fs); break;
            case D2dMathKind.Table: LayoutTable(n, fs, axis); break;
        }
    }

    private static void LayoutRow(D2dMathBox n, float fs)
    {
        float w = 0f, asc = fs * 0.72f, desc = fs * 0.22f;
        if (n.Children != null)
        {
            foreach (var c in n.Children)
            {
                Layout(c);
                w += c.Width;
                if (c.Ascent > asc) asc = c.Ascent;
                if (c.Descent > desc) desc = c.Descent;
            }
        }
        n.Width = w; n.Ascent = asc; n.Descent = desc;
    }

    private static void LayoutFrac(D2dMathBox n, float fs, float axis)
    {
        Layout(n.A); Layout(n.B);
        float padX = fs * 0.16f, gap = fs * 0.15f, bar = MathF.Max(1.1f, fs * 0.065f);
        n.Width = MathF.Max(n.A?.Width ?? 0f, n.B?.Width ?? 0f) + padX * 2f;
        n.Ascent = axis + bar * 0.5f + gap + (n.A?.Height ?? fs * 0.7f);
        n.Descent = MathF.Max(fs * 0.26f, (n.B?.Height ?? fs * 0.7f) + gap + bar * 0.5f - axis);
    }

    private static void LayoutSqrt(D2dMathBox n, float fs)
    {
        Layout(n.A);
        if (n.B != null) Layout(n.B);
        float hookW = MathF.Max(fs * 0.58f, (n.B?.Width ?? 0f) + fs * 0.24f);
        n.Width = hookW + (n.A?.Width ?? fs * 0.6f) + fs * 0.14f;
        n.Ascent = (n.A?.Ascent ?? fs * 0.8f) + fs * 0.22f;
        n.Descent = (n.A?.Descent ?? fs * 0.24f) + fs * 0.04f;
    }

    private static void LayoutScript(D2dMathBox n, float fs)
    {
        Layout(n.A);
        if (n.B != null) Layout(n.B);
        if (n.C != null) Layout(n.C);
        float bw = n.A?.Width ?? 0f, ba = n.A?.Ascent ?? fs * 0.8f, bd = n.A?.Descent ?? fs * 0.24f;
        if (n.A != null && n.A.IsBigOp && n.A.Text != "∫")
        {
            float gap = fs * 0.08f;
            n.Width = MathF.Max(bw, MathF.Max(n.B?.Width ?? 0f, n.C?.Width ?? 0f)) + fs * 0.16f;
            n.Ascent = ba + (n.B != null ? n.B.Height + gap : 0f);
            n.Descent = bd + (n.C != null ? n.C.Height + gap : 0f);
            return;
        }
        float supShift = MathF.Max(fs * 0.36f, ba * 0.54f);
        float subShift = MathF.Max(fs * 0.22f, bd * 0.85f);
        n.Width = bw + fs * 0.06f + MathF.Max(n.B?.Width ?? 0f, n.C?.Width ?? 0f);
        n.Ascent = MathF.Max(ba, n.B != null ? supShift + n.B.Ascent : ba);
        n.Descent = MathF.Max(bd, n.C != null ? subShift + n.C.Descent : bd);
    }

    private static void LayoutAccent(D2dMathBox n, float fs)
    {
        Layout(n.A);
        n.Width = (n.A?.Width ?? fs * 0.5f) + fs * 0.08f;
        float ba = n.A?.Ascent ?? fs * 0.8f, bd = n.A?.Descent ?? fs * 0.24f;
        if (n.AccentKind == "underline") { n.Ascent = ba; n.Descent = bd + fs * 0.22f; }
        else { n.Ascent = ba + fs * (n.AccentKind == "vec" ? 0.32f : 0.24f); n.Descent = bd; }
    }

    private static void LayoutDelim(D2dMathBox n, float fs)
    {
        Layout(n.A);
        n.Width = DelimWidth(n.LeftDelim, fs) + (n.A?.Width ?? 0f) + DelimWidth(n.RightDelim, fs);
        n.Ascent = (n.A?.Ascent ?? fs * 0.82f) + fs * 0.06f;
        n.Descent = (n.A?.Descent ?? fs * 0.26f) + fs * 0.06f;
    }

    private static void LayoutTable(D2dMathBox n, float fs, float axis)
    {
        int rowCount = n.Rows?.Count ?? 0;
        int cols = 0;
        for (int r = 0; r < rowCount; r++) cols = Math.Max(cols, n.Rows[r].Count);
        n.ColWidths = new float[cols];
        n.RowAscents = new float[rowCount];
        n.RowDescents = new float[rowCount];
        for (int r = 0; r < rowCount; r++)
        {
            float ra = fs * 0.72f, rd = fs * 0.24f;
            for (int c = 0; c < n.Rows[r].Count; c++)
            {
                var cell = n.Rows[r][c];
                Layout(cell);
                if (cell.Width > n.ColWidths[c]) n.ColWidths[c] = cell.Width;
                if (cell.Ascent > ra) ra = cell.Ascent;
                if (cell.Descent > rd) rd = cell.Descent;
            }
            n.RowAscents[r] = ra; n.RowDescents[r] = rd;
        }
        float totalW = 0f, totalH = 0f;
        for (int c = 0; c < cols; c++) totalW += n.ColWidths[c] + (c > 0 ? fs * 0.55f : 0f);
        for (int r = 0; r < rowCount; r++) totalH += n.RowAscents[r] + n.RowDescents[r] + (r > 0 ? fs * 0.28f : 0f);
        n.Width = totalW + fs * 0.24f;
        n.Ascent = totalH * 0.5f + axis;
        n.Descent = MathF.Max(fs * 0.24f, totalH * 0.5f - axis);
    }

    private static float DelimWidth(string d, float fs)
        => string.IsNullOrEmpty(d) || d == "." ? 0f
         : d is "{" or "}" ? fs * 0.58f
         : d is "|" or "‖" ? fs * 0.36f
         : fs * 0.46f;

    // =========================================================================
    //  3. 纯 Direct2D / DirectWrite 矢量渲染（无限缩放不发糊）
    // =========================================================================

    internal static void Draw(
        ID2D1DeviceContext ctx, D2dMathBox box, float x, float y, Color4 color,
        ID2D1SolidColorBrush brush, Func<float, bool, bool, IDWriteTextFormat> getFormat, float scale = 1f)
    {
        if (ctx == null || box == null || brush == null || getFormat == null) return;
        brush.Color = color;
        if (MathF.Abs(scale - 1f) > 0.002f)
        {
            var saved = ctx.Transform;
            ctx.Transform = Matrix3x2.CreateTranslation(-x, -y) * Matrix3x2.CreateScale(scale)
                            * Matrix3x2.CreateTranslation(x, y) * saved;
            DrawNode(ctx, box, x, y + box.Ascent, brush, getFormat);
            ctx.Transform = saved;
            return;
        }
        DrawNode(ctx, box, x, y + box.Ascent, brush, getFormat);
    }

    private static void DrawNode(ID2D1DeviceContext ctx, D2dMathBox n, float x, float baselineY,
                                 ID2D1SolidColorBrush brush, Func<float, bool, bool, IDWriteTextFormat> getFormat)
    {
        if (n == null) return;
        float fs = MathF.Max(8f, n.FontSize);
        float axisY = baselineY - fs * 0.28f;
        float sw = MathF.Max(1.05f, fs * 0.065f);

        switch (n.Kind)
        {
            case D2dMathKind.Text:
                if (!string.IsNullOrEmpty(n.Text))
                    ctx.DrawText(n.Text, getFormat(fs, n.Bold, n.Italic),
                        new Rect(x, baselineY - n.Ascent, MathF.Max(n.Width + fs * 0.6f, fs), n.Height + fs * 0.35f),
                        brush);
                break;
            case D2dMathKind.Row:
                if (n.Children == null) break;
                float cx = x;
                foreach (var c in n.Children) { DrawNode(ctx, c, cx, baselineY, brush, getFormat); cx += c.Width; }
                break;
            case D2dMathKind.Frac: DrawFrac(ctx, n, x, axisY, fs, sw, brush, getFormat); break;
            case D2dMathKind.Sqrt: DrawSqrt(ctx, n, x, baselineY, fs, sw, brush, getFormat); break;
            case D2dMathKind.Script: DrawScript(ctx, n, x, baselineY, fs, brush, getFormat); break;
            case D2dMathKind.Accent: DrawAccent(ctx, n, x, baselineY, fs, sw, brush, getFormat); break;
            case D2dMathKind.Delim: DrawDelimNode(ctx, n, x, baselineY, fs, sw, brush, getFormat); break;
            case D2dMathKind.Table: DrawTable(ctx, n, x, baselineY, fs, brush, getFormat); break;
        }
    }

    private static void DrawFrac(ID2D1DeviceContext ctx, D2dMathBox n, float x, float axisY,
                                 float fs, float sw, ID2D1SolidColorBrush brush,
                                 Func<float, bool, bool, IDWriteTextFormat> getFormat)
    {
        float padX = fs * 0.16f, gap = fs * 0.15f;
        if (n.A != null)
            DrawNode(ctx, n.A, x + (n.Width - n.A.Width) * 0.5f, axisY - sw * 0.5f - gap - n.A.Descent, brush, getFormat);
        ctx.DrawLine(new Vector2(x + padX * 0.4f, axisY), new Vector2(x + n.Width - padX * 0.4f, axisY), brush, sw);
        if (n.B != null)
            DrawNode(ctx, n.B, x + (n.Width - n.B.Width) * 0.5f, axisY + sw * 0.5f + gap + n.B.Ascent, brush, getFormat);
    }

    private static void DrawSqrt(ID2D1DeviceContext ctx, D2dMathBox n, float x, float baselineY,
                                 float fs, float sw, ID2D1SolidColorBrush brush,
                                 Func<float, bool, bool, IDWriteTextFormat> getFormat)
    {
        float hookW = MathF.Max(fs * 0.58f, (n.B?.Width ?? 0f) + fs * 0.24f);
        float topY = baselineY - n.Ascent + sw * 0.7f;
        float botY = baselineY + (n.A?.Descent ?? fs * 0.2f);
        float midY = topY + (botY - topY) * 0.56f;
        float x0 = x + MathF.Max(0f, hookW - fs * 0.55f);
        float x1 = x0 + fs * 0.14f, x2 = x + hookW * 0.62f, x3 = x + hookW, x4 = x + n.Width - fs * 0.04f;
        ctx.DrawLine(new Vector2(x0, midY), new Vector2(x1, midY - fs * 0.06f), brush, sw);
        ctx.DrawLine(new Vector2(x1, midY - fs * 0.06f), new Vector2(x2, botY), brush, sw * 1.15f);
        ctx.DrawLine(new Vector2(x2, botY), new Vector2(x3, topY), brush, sw);
        ctx.DrawLine(new Vector2(x3, topY), new Vector2(x4, topY), brush, sw);
        if (n.B != null)
            DrawNode(ctx, n.B, x + MathF.Max(0f, x2 - n.B.Width - fs * 0.08f), midY - fs * 0.12f - n.B.Descent, brush, getFormat);
        if (n.A != null)
            DrawNode(ctx, n.A, x3 + fs * 0.06f, baselineY, brush, getFormat);
    }

    private static void DrawScript(ID2D1DeviceContext ctx, D2dMathBox n, float x, float baselineY,
                                   float fs, ID2D1SolidColorBrush brush,
                                   Func<float, bool, bool, IDWriteTextFormat> getFormat)
    {
        if (n.A != null && n.A.IsBigOp && n.A.Text != "∫")
        {
            float gap = fs * 0.08f;
            DrawNode(ctx, n.A, x + (n.Width - n.A.Width) * 0.5f, baselineY, brush, getFormat);
            if (n.B != null)
                DrawNode(ctx, n.B, x + (n.Width - n.B.Width) * 0.5f, baselineY - n.A.Ascent - gap - n.B.Descent, brush, getFormat);
            if (n.C != null)
                DrawNode(ctx, n.C, x + (n.Width - n.C.Width) * 0.5f, baselineY + n.A.Descent + gap + n.C.Ascent, brush, getFormat);
            return;
        }
        DrawNode(ctx, n.A, x, baselineY, brush, getFormat);
        float sx = x + (n.A?.Width ?? 0f) + fs * 0.06f;
        float ba = n.A?.Ascent ?? fs * 0.8f, bd = n.A?.Descent ?? fs * 0.24f;
        if (n.B != null) DrawNode(ctx, n.B, sx, baselineY - MathF.Max(fs * 0.36f, ba * 0.54f), brush, getFormat);
        if (n.C != null) DrawNode(ctx, n.C, sx, baselineY + MathF.Max(fs * 0.22f, bd * 0.85f), brush, getFormat);
    }

    private static void DrawAccent(ID2D1DeviceContext ctx, D2dMathBox n, float x, float baselineY,
                                   float fs, float sw, ID2D1SolidColorBrush brush,
                                   Func<float, bool, bool, IDWriteTextFormat> getFormat)
    {
        float bx = x + fs * 0.04f, bw = n.A?.Width ?? fs * 0.5f;
        DrawNode(ctx, n.A, bx, baselineY, brush, getFormat);
        if (n.AccentKind == "underline")
        {
            float uy = baselineY + (n.A?.Descent ?? fs * 0.22f) + fs * 0.08f;
            ctx.DrawLine(new Vector2(bx, uy), new Vector2(bx + bw, uy), brush, sw);
            return;
        }
        float ay = baselineY - (n.A?.Ascent ?? fs * 0.8f) - fs * 0.08f;
        if (n.AccentKind == "vec")
        {
            float ya = ay - fs * 0.04f, tip = MathF.Max(3f, fs * 0.20f);
            ctx.DrawLine(new Vector2(bx, ya), new Vector2(bx + bw, ya), brush, sw);
            ctx.DrawLine(new Vector2(bx + bw - tip, ya - tip * 0.55f), new Vector2(bx + bw, ya), brush, sw);
            ctx.DrawLine(new Vector2(bx + bw - tip, ya + tip * 0.55f), new Vector2(bx + bw, ya), brush, sw);
        }
        else if (n.AccentKind == "hat")
        {
            float mx = bx + bw * 0.5f, hw = MathF.Min(bw * 0.45f, fs * 0.35f);
            ctx.DrawLine(new Vector2(mx - hw, ay + fs * 0.04f), new Vector2(mx, ay - fs * 0.12f), brush, sw);
            ctx.DrawLine(new Vector2(mx, ay - fs * 0.12f), new Vector2(mx + hw, ay + fs * 0.04f), brush, sw);
        }
        else
            ctx.DrawLine(new Vector2(bx, ay), new Vector2(bx + bw, ay), brush, sw);
    }

    private static void DrawDelimNode(ID2D1DeviceContext ctx, D2dMathBox n, float x, float baselineY,
                                      float fs, float sw, ID2D1SolidColorBrush brush,
                                      Func<float, bool, bool, IDWriteTextFormat> getFormat)
    {
        float lw = DelimWidth(n.LeftDelim, fs), rw = DelimWidth(n.RightDelim, fs);
        float top = baselineY - n.Ascent + fs * 0.04f, bot = baselineY + n.Descent - fs * 0.04f;
        if (lw > 0f) DrawDelim(ctx, n.LeftDelim, x, top, lw, bot - top, sw, brush);
        if (n.A != null) DrawNode(ctx, n.A, x + lw, baselineY, brush, getFormat);
        if (rw > 0f) DrawDelim(ctx, n.RightDelim, x + n.Width - rw, top, rw, bot - top, sw, brush);
    }

    private static void DrawTable(ID2D1DeviceContext ctx, D2dMathBox n, float x, float baselineY,
                                  float fs, ID2D1SolidColorBrush brush,
                                  Func<float, bool, bool, IDWriteTextFormat> getFormat)
    {
        if (n.Rows == null || n.ColWidths == null) return;
        float colGap = fs * 0.55f, rowGap = fs * 0.28f;
        float curY = baselineY - n.Ascent + fs * 0.04f;
        for (int r = 0; r < n.Rows.Count; r++)
        {
            float rBase = curY + n.RowAscents[r];
            float curX = x + fs * 0.12f;
            for (int c = 0; c < n.Rows[r].Count; c++)
            {
                DrawNode(ctx, n.Rows[r][c], curX, rBase, brush, getFormat);
                curX += n.ColWidths[c] + colGap;
            }
            curY += n.RowAscents[r] + n.RowDescents[r] + rowGap;
        }
    }

    private static void DrawDelim(ID2D1DeviceContext ctx, string d, float x, float y,
                                  float w, float h, float sw, ID2D1SolidColorBrush brush)
    {
        if (string.IsNullOrEmpty(d) || d == ".") return;
        float x0 = x + w * 0.20f, x1 = x + w * 0.80f, xm = x + w * 0.50f, ym = y + h * 0.50f;
        if (d == "|") { ctx.DrawLine(new Vector2(xm, y), new Vector2(xm, y + h), brush, sw); return; }
        if (d == "‖")
        {
            ctx.DrawLine(new Vector2(xm - sw * 1.4f, y), new Vector2(xm - sw * 1.4f, y + h), brush, sw);
            ctx.DrawLine(new Vector2(xm + sw * 1.4f, y), new Vector2(xm + sw * 1.4f, y + h), brush, sw);
            return;
        }
        if (d is "[" or "]")
        {
            float edge = d == "[" ? x0 + sw : x1 - sw, tip = d == "[" ? x1 : x0;
            ctx.DrawLine(new Vector2(tip, y), new Vector2(edge, y), brush, sw);
            ctx.DrawLine(new Vector2(edge, y), new Vector2(edge, y + h), brush, sw);
            ctx.DrawLine(new Vector2(edge, y + h), new Vector2(tip, y + h), brush, sw);
            return;
        }
        if (d is "(" or ")")
        {
            float baseX = d == "(" ? x1 : x0, dir = d == "(" ? -1f : 1f;
            float curve = MathF.Min(w * 0.42f, h * 0.18f);
            Vector2 prev = new(baseX, y);
            for (int i = 1; i <= 12; i++)
            {
                float t = i / 12f;
                var cur = new Vector2(baseX + dir * curve * MathF.Sin(MathF.PI * t), y + h * t);
                ctx.DrawLine(prev, cur, brush, sw);
                prev = cur;
            }
            return;
        }
        if (d is "{" or "}")
        {
            float bend = MathF.Min(w * 0.34f, h * 0.12f);
            float outer = d == "{" ? x1 : x0, tip = d == "{" ? x0 : x1;
            float stem = d == "{" ? x0 + bend : x1 - bend;
            ctx.DrawLine(new Vector2(outer, y), new Vector2(stem, y + bend), brush, sw);
            ctx.DrawLine(new Vector2(stem, y + bend), new Vector2(stem, ym - bend), brush, sw);
            ctx.DrawLine(new Vector2(stem, ym - bend), new Vector2(tip, ym), brush, sw);
            ctx.DrawLine(new Vector2(tip, ym), new Vector2(stem, ym + bend), brush, sw);
            ctx.DrawLine(new Vector2(stem, ym + bend), new Vector2(stem, y + h - bend), brush, sw);
            ctx.DrawLine(new Vector2(stem, y + h - bend), new Vector2(outer, y + h), brush, sw);
            return;
        }
        ctx.DrawLine(new Vector2(xm, y), new Vector2(xm, y + h), brush, sw);
    }
}
