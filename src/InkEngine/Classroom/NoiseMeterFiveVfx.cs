// [职责] 课堂自习系统 2.0 史诗级「五气朝元」Direct2D 特效渲染器：五行双环星轨阵、木火土金水灵印、20 段霓虹彗星螺旋与太极冲击波。
// [测试] --noisetest / --noiseshow

using System;
using System.Numerics;
using InkLocalization;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>独立内部类（非 partial）：挂载于 NoiseMeterEffects 的共享资源之上，负责五气朝元史诗特效。</summary>
internal sealed class NoiseMeterFiveVfx
{
    private static readonly Color4 White = new(1f, 1f, 1f, 1f);
    private static readonly Color4 Gold = new(0.9608f, 0.7608f, 0.2196f, 1f);
    private static readonly Color4 DeepGold = new(0.58f, 0.38f, 0.08f, 1f);
    private static readonly Color4 Silver = new(0.886f, 0.910f, 0.941f, 1f);
    private static readonly Color4[] FiveColors =
    {
        new(0.133f, 0.773f, 0.369f, 1f), new(0.937f, 0.267f, 0.267f, 1f),
        new(0.918f, 0.702f, 0.031f, 1f), new(0.886f, 0.910f, 0.941f, 1f),
        new(0.220f, 0.741f, 0.973f, 1f),
    };
    private static readonly string[] SealKeys = { "木", "火", "土", "金", "水" };

    internal void Render(ID2D1DeviceContext ctx, NoiseMeterSession session, in RectF screen, float uiUnit,
        NoiseMeterEffects fx)
    {
        float t = session.Logic.FinaleTimeSec;
        if (t < 0f || t > NoiseMeterEffects.FinaleSec) return;
        float fade = t <= 5.6f ? 1f : Math.Clamp(1f - (t - 5.6f) / 1.9f, 0f, 1f);
        if (fade <= 0.002f) return;
        int stages = Math.Clamp(session.Logic.FinaleStageCount, 0, 5);
        float w = screen.MaxX - screen.MinX;
        float h = screen.MaxY - screen.MinY;
        float u = MathF.Max(uiUnit, 0.01f);
        float cx = (screen.MinX + screen.MaxX) * 0.5f;
        float cy = screen.MinY + h * 0.40f;
        float radius = MathF.Min(w, h) * 0.20f;
        float phase = Math.Clamp((t - 2.0f) / 3.6f, 0f, 1f);
        float arrayAlpha = (t <= 2.0f ? 1f : 0.78f) * fade;
        fx.DrawCinematicVeil(ctx, screen, fade * Math.Clamp(t / 0.5f, 0f, 1f));
        DrawArray(ctx, fx, cx, cy, radius, stages, arrayAlpha, u, t);
        if (t >= 2.0f && stages > 0)
            DrawSpiralOrbs(ctx, fx, cx, cy, radius, stages, phase, t, fade, u);
        if (stages >= 1)
            DrawCore(ctx, fx, cx, cy, radius, stages, t, phase, fade, u);
        if (stages == 5 && t >= 2.2f)
            DrawStarBurst(ctx, fx, screen, cx, cy, t, fade, u);
        float bannerAlpha = Math.Clamp((t - 1.8f) / 0.5f, 0f, 1f) * fade;
        if (bannerAlpha > 0.002f)
            fx.DrawFinaleBanner(ctx, screen, NoiseEffectStyle.FiveElements, stages, bannerAlpha, uiUnit, true);
        if (session.Logic.LastBreakthroughRealm >= 0)
            fx.DrawBreakthroughBanner(ctx, screen, session.Logic.LastBreakthroughRealm, bannerAlpha, uiUnit);
    }

    private static Vector2 FiveVertex(float cx, float cy, float radius, int index)
    {
        float ang = -MathF.PI * 0.5f + index * MathF.PI * 2f / 5f;
        return new Vector2(cx + MathF.Cos(ang) * radius, cy + MathF.Sin(ang) * radius);
    }

    // =====================================================================
    //  五行双层反旋星轨法阵
    // =====================================================================

    private void DrawArray(ID2D1DeviceContext ctx, NoiseMeterEffects fx, float cx, float cy, float radius,
        int stages, float alpha, float u, float t)
    {
        DrawOrbitRings(ctx, fx, cx, cy, radius, alpha, u, t);
        DrawWuXingLines(ctx, fx, cx, cy, radius, alpha, u, t);
        DrawElementVertices(ctx, fx, cx, cy, radius, stages, alpha, u, t);
    }

    private void DrawOrbitRings(ID2D1DeviceContext ctx, NoiseMeterEffects fx, float cx, float cy,
        float radius, float alpha, float u, float t)
    {
        var c = new Vector2(cx, cy);
        float pulse = 0.82f + 0.18f * MathF.Sin(t * 1.8f);
        float rOuter = radius * 1.22f;
        float rInner = radius * 0.90f;
        ctx.DrawEllipse(new Ellipse(c, rOuter, rOuter),
            fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(Gold, White, 0.25f), alpha * 0.24f * pulse)),
            MathF.Max(1f, 1.6f * u));
        ctx.DrawEllipse(new Ellipse(c, radius * 1.36f, radius * 1.36f),
            fx.Set(NoiseMeterEffects.Alpha(Gold, alpha * 0.12f * pulse)), MathF.Max(1f, 1.1f * u));
        ctx.DrawEllipse(new Ellipse(c, rInner, rInner),
            fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(Gold, White, 0.15f), alpha * 0.18f * pulse)),
            MathF.Max(1f, 1.3f * u));
        float rotOuter = t * 0.22f;
        for (int k = 0; k < 20; k++)
        {
            float ang = rotOuter + k * MathF.PI * 2f / 20f;
            bool longTick = (k & 1) == 0;
            float r1 = radius * (longTick ? 1.32f : 1.28f);
            var a = new Vector2(cx + MathF.Cos(ang) * rOuter, cy + MathF.Sin(ang) * rOuter);
            var b = new Vector2(cx + MathF.Cos(ang) * r1, cy + MathF.Sin(ang) * r1);
            ctx.DrawLine(a, b, fx.Set(NoiseMeterEffects.Alpha(Gold, alpha * (longTick ? 0.34f : 0.20f) * pulse)),
                MathF.Max(1f, (longTick ? 1.7f : 1f) * u));
        }
        float rotInner = -t * 0.36f;
        for (int k = 0; k < 12; k++)
        {
            float ang = rotInner + k * MathF.PI * 2f / 12f;
            var a = new Vector2(cx + MathF.Cos(ang) * rInner, cy + MathF.Sin(ang) * rInner);
            var b = new Vector2(cx + MathF.Cos(ang) * rInner * 0.88f, cy + MathF.Sin(ang) * rInner * 0.88f);
            ctx.DrawLine(a, b, fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(Gold, White, 0.3f), alpha * 0.22f * pulse)),
                MathF.Max(1f, 1.2f * u));
        }
    }

    private void DrawWuXingLines(ID2D1DeviceContext ctx, NoiseMeterEffects fx, float cx, float cy,
        float radius, float alpha, float u, float t)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector2 a = FiveVertex(cx, cy, radius, i);
            Vector2 b = FiveVertex(cx, cy, radius, (i + 1) % 5);
            ctx.DrawLine(a, b, fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(Gold, White, 0.3f), alpha * 0.10f)),
                MathF.Max(2f, 3.4f * u));
            ctx.DrawLine(a, b, fx.Set(NoiseMeterEffects.Alpha(Gold, alpha * 0.36f)), MathF.Max(1f, 1.4f * u));
        }
        for (int i = 0; i < 5; i++)
        {
            Vector2 a = FiveVertex(cx, cy, radius, i);
            Vector2 b = FiveVertex(cx, cy, radius, (i + 2) % 5);
            ctx.DrawLine(a, b, fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(Gold, White, 0.4f), alpha * 0.16f)),
                MathF.Max(1f, 1.2f * u));
            float flow = (t * 0.36f + i * 0.21f) % 1f;
            Vector2 fp = Vector2.Lerp(a, b, flow);
            float dotR = MathF.Max(2.2f * u, radius * 0.028f);
            ctx.FillEllipse(new Ellipse(fp, dotR * 2.4f, dotR * 2.4f),
                fx.Set(NoiseMeterEffects.Alpha(Gold, alpha * 0.18f)));
            ctx.FillEllipse(new Ellipse(fp, dotR, dotR),
                fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(Gold, White, 0.75f), alpha * 0.90f)));
        }
        for (int i = 0; i < 5; i++)
        {
            Vector2 a = FiveVertex(cx, cy, radius, i);
            Color4 col = FiveColors[i];
            ctx.DrawLine(new Vector2(cx, cy), a,
                fx.Set(NoiseMeterEffects.Alpha(col, alpha * 0.07f)), MathF.Max(1f, 2.4f * u));
        }
    }

    private void DrawElementVertices(ID2D1DeviceContext ctx, NoiseMeterEffects fx, float cx, float cy,
        float radius, int stages, float alpha, float u, float t)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector2 pos = FiveVertex(cx, cy, radius, i);
            Color4 col = FiveColors[i];
            if (i < stages)
            {
                float p2 = 0.82f + 0.18f * MathF.Sin(t * 3.4f + i * 1.2f);
                ctx.FillEllipse(new Ellipse(pos, radius * 0.34f, radius * 0.34f),
                    fx.Set(NoiseMeterEffects.Alpha(col, alpha * 0.06f * p2)));
                ctx.FillEllipse(new Ellipse(pos, radius * 0.23f, radius * 0.23f),
                    fx.Set(NoiseMeterEffects.Alpha(col, alpha * 0.14f * p2)));
                ctx.DrawEllipse(new Ellipse(pos, radius * 0.155f, radius * 0.155f),
                    fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(col, White, 0.35f), alpha * 0.55f * p2)),
                    MathF.Max(1f, 1.6f * u));
                if (t < 2f)
                    DrawNeonOrb(ctx, fx, pos, radius * 0.075f, col, alpha);
            }
            else DrawRingDots(ctx, fx, pos, radius * 0.115f, NoiseMeterEffects.Alpha(Silver, alpha * 0.42f), u, t, i);
            DrawSealImprint(ctx, fx, pos, radius, col, i, i < stages, alpha, u);
        }
    }

    private void DrawSealImprint(ID2D1DeviceContext ctx, NoiseMeterEffects fx, Vector2 pos, float radius,
        Color4 col, int index, bool lit, float alpha, float u)
    {
        float seed = index * 0.9f + 0.25f;
        float r = radius * (lit ? 0.115f : 0.085f);
        Color4 ghost = NoiseMeterEffects.Lerp(col, White, 0.45f);
        int spokes = lit ? 8 : 6;
        for (int k = 0; k < spokes; k++)
        {
            float ang = seed + k * MathF.PI * 2f / spokes;
            var a = new Vector2(pos.X + MathF.Cos(ang) * r * 0.72f, pos.Y + MathF.Sin(ang) * r * 0.72f);
            var b = new Vector2(pos.X + MathF.Cos(ang) * r * 1.18f, pos.Y + MathF.Sin(ang) * r * 1.18f);
            ctx.DrawLine(a, b, fx.Set(NoiseMeterEffects.Alpha(ghost, alpha * (lit ? 0.22f : 0.10f))),
                MathF.Max(1f, 1.1f * u));
        }
        fx.DrawGlyph(ctx, Loc.Tr(SealKeys[index]), pos,
            NoiseMeterEffects.Alpha(ghost, alpha * (lit ? 0.36f : 0.14f)));
    }

    private void DrawRingDots(ID2D1DeviceContext ctx, NoiseMeterEffects fx, Vector2 center, float r,
        Color4 col, float u, float t, int seed)
    {
        float rot = t * 0.5f + seed * 0.37f;
        for (int k = 0; k < 10; k++)
        {
            float ang = rot + k * MathF.PI * 0.2f;
            var p = new Vector2(center.X + MathF.Cos(ang) * r, center.Y + MathF.Sin(ang) * r);
            float d = MathF.Max(1.1f * u, r * 0.10f);
            ctx.FillEllipse(new Ellipse(p, d, d), fx.Set(col));
        }
    }

    private void DrawNeonOrb(ID2D1DeviceContext ctx, NoiseMeterEffects fx, Vector2 c, float r, Color4 col, float alpha)
    {
        if (r <= 0.01f) return;
        ctx.FillEllipse(new Ellipse(c, r * 2.8f, r * 2.8f),
            fx.Set(NoiseMeterEffects.Alpha(col, alpha * 0.12f)));
        ctx.FillEllipse(new Ellipse(c, r * 1.85f, r * 1.85f),
            fx.Set(NoiseMeterEffects.Alpha(col, alpha * 0.30f)));
        ctx.FillEllipse(new Ellipse(c, r * 1.10f, r * 1.10f),
            fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(col, White, 0.24f), alpha * 0.95f)));
        ctx.FillEllipse(new Ellipse(c, r * 0.50f, r * 0.50f),
            fx.Set(NoiseMeterEffects.Alpha(White, alpha * 0.95f)));
        var glint = new Vector2(c.X - r * 0.36f, c.Y - r * 0.36f);
        ctx.FillEllipse(new Ellipse(glint, r * 0.20f, r * 0.20f),
            fx.Set(NoiseMeterEffects.Alpha(White, alpha * 0.90f)));
    }

    // =====================================================================
    //  20 段渐变霓虹彗星拖尾螺旋归宗
    // =====================================================================

    private static Vector2 SpiralPoint(float cx, float cy, float radius, float baseAng, float phase)
    {
        float ang = baseAng + phase * MathF.PI * 2f * 1.35f;
        float rad = radius * (1f - 0.84f * phase * phase);
        return new Vector2(cx + MathF.Cos(ang) * rad, cy + MathF.Sin(ang) * rad);
    }

    private void DrawSpiralOrbs(ID2D1DeviceContext ctx, NoiseMeterEffects fx, float cx, float cy, float radius,
        int stages, float phase, float t, float fade, float u)
    {
        float trail = MathF.Sin(phase * MathF.PI);
        const int segments = 20;
        for (int i = 0; i < stages; i++)
        {
            Color4 col = FiveColors[i];
            float baseAng = -MathF.PI * 0.5f + i * MathF.PI * 2f / 5f;
            Vector2 head = SpiralPoint(cx, cy, radius, baseAng, phase);
            if (trail > 0.001f)
            {
                Vector2 prev = head;
                for (int k = 1; k <= segments; k++)
                {
                    float pk = Math.Clamp(phase - k * 0.015f * trail, 0f, 1f);
                    Vector2 p = SpiralPoint(cx, cy, radius, baseAng, pk);
                    float frac = 1f - (k - 1) / (float)segments;
                    float a = fade * frac * 0.72f * trail;
                    ctx.DrawLine(prev, p, fx.Set(NoiseMeterEffects.Alpha(col, a * 0.48f)),
                        MathF.Max(1f, (0.6f + 3.2f * frac) * u));
                    ctx.DrawLine(prev, p, fx.Set(NoiseMeterEffects.Alpha(
                        NoiseMeterEffects.Lerp(col, White, 0.65f), a)),
                        MathF.Max(0.8f, (0.4f + 1.6f * frac) * u));
                    prev = p;
                }
            }
            float orbGlow = 0.82f + 0.18f * MathF.Sin(t * 5.2f + i * 1.4f);
            DrawNeonOrb(ctx, fx, head, radius * 0.095f * (1f - 0.25f * phase), col, fade * orbGlow);
        }
    }

    // =====================================================================
    //  阴阳太极鎏金元气核 + 三重扩散冲击波
    // =====================================================================

    private void DrawCore(ID2D1DeviceContext ctx, NoiseMeterEffects fx, float cx, float cy, float radius,
        int stages, float t, float phase, float fade, float u)
    {
        var c = new Vector2(cx, cy);
        float pulse = 0.78f + 0.22f * MathF.Sin(t * 3.4f);
        if (stages == 5) DrawShockwaves(ctx, fx, c, radius, t, fade, u);
        float coreR = radius * (0.12f + 0.10f * phase) * pulse;
        DrawTaijiCore(ctx, fx, c, coreR, t, fade, u);
        DrawGlowArc(ctx, fx, c, coreR * 2.15f, t * 2.1f, MathF.PI * 1.10f, 2.6f, Gold, fade * 0.52f, u);
        DrawGlowArc(ctx, fx, c, coreR * 2.15f, -t * 1.9f + MathF.PI, MathF.PI * 1.10f, 2.6f,
            NoiseMeterEffects.Lerp(Gold, White, 0.45f), fade * 0.45f, u);
        for (int dir = 0; dir < 2; dir++)
        {
            float ang = dir == 0 ? t * 2.1f + MathF.PI * 0.55f : -t * 1.9f + MathF.PI * 1.55f;
            var ep = new Vector2(cx + MathF.Cos(ang) * coreR * 2.15f, cy + MathF.Sin(ang) * coreR * 2.15f);
            ctx.FillEllipse(new Ellipse(ep, coreR * 0.36f, coreR * 0.36f),
                fx.Set(NoiseMeterEffects.Alpha(Gold, fade * 0.30f)));
            ctx.FillEllipse(new Ellipse(ep, coreR * 0.15f, coreR * 0.15f),
                fx.Set(NoiseMeterEffects.Alpha(White, fade * 0.92f)));
        }
    }

    private void DrawShockwaves(ID2D1DeviceContext ctx, NoiseMeterEffects fx, Vector2 c, float radius,
        float t, float fade, float u)
    {
        for (int wv = 0; wv < 3; wv++)
        {
            float p = Math.Clamp((t - 2.2f - wv * 0.55f) / 3.1f, 0f, 1f);
            if (p <= 0f || p >= 1f) continue;
            float rr = radius * (0.30f + p * 2.35f);
            Color4 col = FiveColors[(wv * 2) % 5];
            float a = fade * (1f - p);
            ctx.DrawEllipse(new Ellipse(c, rr, rr), fx.Set(NoiseMeterEffects.Alpha(col, a * 0.14f)),
                MathF.Max(4f, 7f * u));
            ctx.DrawEllipse(new Ellipse(c, rr, rr),
                fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(col, White, 0.35f), a * 0.62f)),
                MathF.Max(1.6f, 3.4f * u));
            ctx.DrawEllipse(new Ellipse(c, rr * 0.93f, rr * 0.93f),
                fx.Set(NoiseMeterEffects.Alpha(Gold, a * 0.34f)), MathF.Max(1f, 1.6f * u));
        }
    }

    private void DrawTaijiCore(ID2D1DeviceContext ctx, NoiseMeterEffects fx, Vector2 c, float coreR,
        float t, float fade, float u)
    {
        ctx.FillEllipse(new Ellipse(c, coreR * 3.4f, coreR * 3.4f), fx.Set(NoiseMeterEffects.Alpha(Gold, fade * 0.10f)));
        ctx.FillEllipse(new Ellipse(c, coreR * 2.3f, coreR * 2.3f), fx.Set(NoiseMeterEffects.Alpha(Gold, fade * 0.22f)));
        ctx.FillEllipse(new Ellipse(c, coreR * 1.5f, coreR * 1.5f),
            fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(Gold, White, 0.3f), fade * 0.45f)));
        ctx.FillEllipse(new Ellipse(c, coreR, coreR),
            fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(Gold, White, 0.32f), fade * 0.96f)));
        ctx.FillEllipse(new Ellipse(c, coreR * 0.46f, coreR * 0.46f),
            fx.Set(NoiseMeterEffects.Alpha(White, fade * 0.95f)));
        float rot = t * 1.2f;
        var up = new Vector2(c.X + MathF.Cos(rot) * coreR * 0.38f, c.Y + MathF.Sin(rot) * coreR * 0.38f);
        var down = new Vector2(c.X - MathF.Cos(rot) * coreR * 0.38f, c.Y - MathF.Sin(rot) * coreR * 0.38f);
        ctx.FillEllipse(new Ellipse(up, coreR * 0.30f, coreR * 0.30f),
            fx.Set(NoiseMeterEffects.Alpha(DeepGold, fade * 0.62f)));
        ctx.FillEllipse(new Ellipse(up, coreR * 0.12f, coreR * 0.12f),
            fx.Set(NoiseMeterEffects.Alpha(White, fade * 0.90f)));
        ctx.FillEllipse(new Ellipse(down, coreR * 0.30f, coreR * 0.30f),
            fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(Gold, White, 0.65f), fade * 0.72f)));
        ctx.FillEllipse(new Ellipse(down, coreR * 0.12f, coreR * 0.12f),
            fx.Set(NoiseMeterEffects.Alpha(DeepGold, fade * 0.85f)));
        float ring = coreR * 0.96f;
        ctx.DrawEllipse(new Ellipse(c, ring, ring),
            fx.Set(NoiseMeterEffects.Alpha(White, fade * 0.55f)), MathF.Max(1f, 1.4f * u));
    }

    private void DrawGlowArc(ID2D1DeviceContext ctx, NoiseMeterEffects fx, Vector2 center, float radius,
        float start, float sweep, float width, Color4 color, float alpha, float u)
    {
        const int segs = 24;
        Vector2 prev = new(center.X + MathF.Cos(start) * radius, center.Y + MathF.Sin(start) * radius);
        for (int k = 1; k <= segs; k++)
        {
            float ang = start + sweep * k / segs;
            Vector2 cur = new(center.X + MathF.Cos(ang) * radius, center.Y + MathF.Sin(ang) * radius);
            ctx.DrawLine(prev, cur, fx.Set(NoiseMeterEffects.Alpha(color, alpha * 0.28f)),
                MathF.Max(2f, width * 3.2f * u));
            ctx.DrawLine(prev, cur,
                fx.Set(NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(color, White, 0.55f), alpha * 0.92f)),
                MathF.Max(1.2f, width * u));
            prev = cur;
        }
    }

    // =====================================================================
    //  108 枚五色星芒全屏绽放
    // =====================================================================

    private void DrawStarBurst(ID2D1DeviceContext ctx, NoiseMeterEffects fx, in RectF screen, float cx, float cy,
        float t, float fade, float u)
    {
        float w = screen.MaxX - screen.MinX;
        float h = screen.MaxY - screen.MinY;
        for (int i = 0; i < NoiseMeterEffects.ParticleCount; i++)
        {
            var p = fx.ParticleAt(i);
            Color4 col = FiveColors[i % 5];
            float cycle = (p.A + t * 0.19f * p.C) % 1f;
            float edge = MathF.Sin(cycle * MathF.PI);
            float a = fade * (0.12f + 0.72f * edge);
            if (a <= 0.01f) continue;
            float ang = p.B * MathF.PI * 2f + t * (0.10f + 0.12f * p.D) * ((i & 1) == 0 ? 1f : -1f);
            float px = cx + MathF.Cos(ang) * cycle * w * 0.49f;
            float py = cy + MathF.Sin(ang) * cycle * h * 0.45f;
            float size = MathF.Max(1.4f * u, (2.0f + p.D * 4.2f) * u * (0.35f + 0.65f * edge));
            var pos = new Vector2(px, py);
            ctx.FillEllipse(new Ellipse(pos, size * 2.4f, size * 2.4f),
                fx.Set(NoiseMeterEffects.Alpha(col, a * 0.14f)));
            fx.DrawSpark(ctx, pos, size,
                NoiseMeterEffects.Alpha(NoiseMeterEffects.Lerp(col, White, 0.35f), a), false, t + i);
        }
    }
}
