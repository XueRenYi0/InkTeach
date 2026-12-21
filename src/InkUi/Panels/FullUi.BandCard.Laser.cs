// [职责] 激光属性卡片：标题栏的实时激光线样本（颜色 / 粗细）。
// [测试] --cardtest / --panelshow --lasercard

using System;
using System.Numerics;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkUi;

public sealed partial class FullUi
{
    /// <summary>激光标题栏：一条带外发光/白芯的激光线，宽度跟着激光粗细。</summary>
    private void DrawLaserTitleSample(ID2D1DeviceContext ctx, in UiState st)
    {
        var t = CardTitleRect();
        var col = st.LaserColor;
        var (min, max) = WidthRange(Tool.Laser);
        float k = max > min ? Math.Clamp((st.LaserWidth - min) / (max - min), 0f, 1f) : 0f;
        float h = 2.5f + 7f * k;
        float cy = (t.MinY + t.MaxY) * 0.5f;
        var a = new Vector2(t.MinX + 30f, cy);
        var b = new Vector2(t.MinX + 150f, cy);

        // 外发光 → 中间光 → 彩色主线 → 白芯；看起来很"激光"，同时颜色/粗细都能读出来。
        ctx.DrawLine(a, b, Brush(ctx, new Color4(col.R, col.G, col.B, 0.12f)), h + 6f);
        ctx.DrawLine(a, b, Brush(ctx, new Color4(col.R, col.G, col.B, 0.28f)), h + 3f);
        ctx.DrawLine(a, b, Brush(ctx, col), h);
        ctx.DrawLine(a, b, Brush(ctx, new Color4(1f, 1f, 1f, 0.72f)), MathF.Max(1f, h * 0.34f));

        // 笔尖亮点
        var tip = new Ellipse(new Vector2(t.MinX + 150f, cy), h * 0.65f, h * 0.65f);
        ctx.FillEllipse(tip, Brush(ctx, new Color4(1f, 1f, 1f, 0.80f)));
    }
}
