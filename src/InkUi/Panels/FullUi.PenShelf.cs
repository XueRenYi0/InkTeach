// [职责] 属性卡片的 4 支"笔槽"（UI 侧预设）：每支笔独立记颜色 / 粗细 / 线型，
//        点笔槽 = 用现有命令把这组值套到引擎的当前笔上；不新增引擎多笔模型。
// [测试] --cardtest（笔槽命中 / 应用 / 落盘）

using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using InkEngine;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkUi;

public sealed partial class FullUi
{
    private const int PenShelfCount = 4;
    private const string PenShelfPref = "penShelf";
    private const string PenShelfActivePref = "penShelfActive";

    private struct PenPreset
    {
        public Color4 Color;
        public float Width;
        public StrokeDash Dash;
    }

    private readonly PenPreset[] _penShelf = new PenPreset[PenShelfCount];
    private int _penShelfActive;
    private bool _penShelfLoaded;
    private bool _penShelfApplying;
    private bool _penShelfDirty;
    private double _penShelfSaveAtMs;
    private double _penShelfApplyUntilMs;

    // 28 格内的 S 形脊线（和软件图标里那条红笔迹同一个走向，按比例缩到槽里）。
    private static readonly Vector2 PenP0 = new(5.33f, 20.67f);
    private static readonly Vector2 PenP1 = new(5.33f, 10.67f);
    private static readonly Vector2 PenP2 = new(20.00f, 19.33f);
    private static readonly Vector2 PenP3 = new(22.67f, 7.33f);
    private const int PenSpineN = 12;
    private static readonly Vector2[] PenSpine = BuildPenSpine();

    private static Vector2[] BuildPenSpine()
    {
        var a = new Vector2[PenSpineN + 1];
        for (int k = 0; k <= PenSpineN; k++)
        {
            float t = k / (float)PenSpineN, mt = 1f - t;
            a[k] = mt * mt * mt * PenP0
                   + 3f * mt * mt * t * PenP1
                   + 3f * mt * t * t * PenP2
                   + t * t * t * PenP3;
        }
        return a;
    }

    private static CultureInfo Inv => CultureInfo.InvariantCulture;

    // ---- 载入 / 落盘 ---------------------------------------------------------

    private void EnsurePenShelf(in UiState st)
    {
        if (_penShelfLoaded || _host == null) return;
        _penShelfLoaded = true;

        if (TryParsePenShelf(_host.GetPref(PenShelfPref)))
        {
            if (int.TryParse(_host.GetPref(PenShelfActivePref), NumberStyles.Integer, Inv,
                             out int a))
                _penShelfActive = Math.Clamp(a, 0, PenShelfCount - 1);
            // 启动时引擎里的笔状态和 UI 预设可能对不上（上次没来得及落盘 / 热键改过）：
            // 找得到完全一致的一支就跟着它；找不到就把"当前这支"落到第 1 槽，
            // 不覆盖另外 3 个收藏。
            if (st.Tool == Tool.Pen)
            {
                int match = -1;
                for (int i = 0; i < PenShelfCount; i++)
                {
                    var p = _penShelf[i];
                    if (SameColor(p.Color, st.PaletteBase)
                        && MathF.Abs(p.Width - st.Width) < 0.01f
                        && p.Dash == st.Dash) { match = i; break; }
                }
                if (match >= 0)
                {
                    _penShelfActive = match;
                }
                else
                {
                    _penShelfActive = 0;
                    _penShelf[0] = new PenPreset { Color = st.PaletteBase, Width = st.Width, Dash = st.Dash };
                    MarkPenShelfDirty();
                }
            }
            return;
        }

        // 默认：当前笔 = 第 1 支；其余三支用常用色/粗细。
        var sw = st.PenSwatchColors;
        _penShelf[0] = new PenPreset
        {
            Color = st.Tool == Tool.Pen ? st.PaletteBase : ShelfColor(sw, 1, Tokens.Palette[1].Color),
            Width = st.Tool == Tool.Pen ? st.Width : 3f,
            Dash = st.Tool == Tool.Pen ? st.Dash : StrokeDash.Solid,
        };
        _penShelf[1] = new PenPreset
        {
            Color = SameColor(_penShelf[0].Color, ShelfColor(sw, 0, Tokens.Palette[0].Color))
                ? ShelfColor(sw, 1, Tokens.Palette[1].Color)
                : ShelfColor(sw, 0, Tokens.Palette[0].Color),
            Width = 6f,
            Dash = StrokeDash.Solid,
        };
        _penShelf[2] = new PenPreset { Color = ShelfColor(sw, 2, Tokens.Palette[2].Color), Width = 10f, Dash = StrokeDash.Solid };
        _penShelf[3] = new PenPreset { Color = ShelfColor(sw, 3, Tokens.Palette[3].Color), Width = 15f, Dash = StrokeDash.Solid };
        _penShelfActive = 0;
        MarkPenShelfDirty();
    }

    private static Color4 ShelfColor(Color4[] sw, int slot, Color4 fallback)
        => sw != null && slot >= 0 && slot < sw.Length ? sw[slot] : fallback;

    private bool TryParsePenShelf(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var parts = raw.Split(';');
        if (parts.Length != PenShelfCount) return false;

        for (int i = 0; i < PenShelfCount; i++)
        {
            var f = parts[i].Split(',');
            if (f.Length != 5) return false;
            if (!int.TryParse(f[0], NumberStyles.Integer, Inv, out int r)
                || !int.TryParse(f[1], NumberStyles.Integer, Inv, out int g)
                || !int.TryParse(f[2], NumberStyles.Integer, Inv, out int b)
                || !float.TryParse(f[3], NumberStyles.Float, Inv, out float w)
                || !int.TryParse(f[4], NumberStyles.Integer, Inv, out int d))
                return false;
            if (w <= 0f) return false;
            _penShelf[i] = new PenPreset
            {
                Color = new Color4(Math.Clamp(r, 0, 255) / 255f, Math.Clamp(g, 0, 255) / 255f,
                                   Math.Clamp(b, 0, 255) / 255f, 1f),
                Width = w,
                Dash = (StrokeDash)Math.Clamp(d, 0, 2),
            };
        }
        return true;
    }

    private void MarkPenShelfDirty()
    {
        _penShelfDirty = true;
        _penShelfSaveAtMs = _host?.NowMs + 400 ?? 0;
    }

    /// <summary>每帧调（PrepareFrame）：停手 400ms 后落盘；卡片关着时立刻落。</summary>
    internal void StepPenShelfSave()
    {
        if (!_penShelfDirty || _host == null) return;
        if (CardOpenNow && _host.NowMs < _penShelfSaveAtMs) return;
        SavePenShelfNow();
    }

    private void SavePenShelfNow()
    {
        if (!_penShelfLoaded || _host == null) return;
        _penShelfDirty = false;

        var sb = new StringBuilder(4 * 24);
        for (int i = 0; i < PenShelfCount; i++)
        {
            if (i > 0) sb.Append(';');
            var p = _penShelf[i];
            sb.Append((int)MathF.Round(p.Color.R * 255f)).Append(',')
              .Append((int)MathF.Round(p.Color.G * 255f)).Append(',')
              .Append((int)MathF.Round(p.Color.B * 255f)).Append(',')
              .Append(p.Width.ToString("F2", Inv)).Append(',')
              .Append((int)p.Dash);
        }
        _host.SetPref(PenShelfPref, sb.ToString());
        _host.SetPref(PenShelfActivePref, _penShelfActive.ToString(Inv));
    }

    // ---- 应用 / 同步 ---------------------------------------------------------

    /// <summary>点笔槽：一次性把这一支的颜色 / 粗细 / 线型套到当前笔上。</summary>
    internal void ApplyPenPreset(int i)
    {
        if (i < 0 || i >= PenShelfCount || _host == null) return;
        EnsurePenShelf(_host.State);

        _penShelfActive = i;
        var p = _penShelf[i];
        _penShelfApplying = true;
        _penShelfApplyUntilMs = _host.NowMs + 150;   // 命令回传期间别让旧快照把预设冲掉
        try
        {
            _host.Commands.SetTool(Tool.Pen);
            _host.Commands.SetColor(p.Color);
            _host.Commands.SetWidth(p.Width);
            _host.Commands.SetDash(p.Dash);
        }
        finally
        {
            _penShelfApplying = false;
        }

        MarkPenShelfDirty();
        Invalidate();
    }

    /// <summary>
    /// 当前笔被别处改了（卡片色片 / 粗细 / 线型 / 热键 / 取色板）→ 写回当前笔槽。
    /// 只在 Tool=Pen 时同步，避免把荧光笔的颜色/粗细写进钢笔槽。
    /// </summary>
    private void SyncPenShelf(in UiState st)
    {
        if (!_penShelfLoaded || _penShelfApplying || _host == null || st.Tool != Tool.Pen) return;
        if (_host.NowMs < _penShelfApplyUntilMs) return;

        var p = _penShelf[_penShelfActive];
        if (SameColor(p.Color, st.PaletteBase)
            && MathF.Abs(p.Width - st.Width) < 0.01f
            && p.Dash == st.Dash)
            return;

        p.Color = st.PaletteBase;
        p.Width = st.Width;
        p.Dash = st.Dash;
        _penShelf[_penShelfActive] = p;
        MarkPenShelfDirty();
    }

    // ---- 布局 / 命中 ---------------------------------------------------------

    /// <summary>标题栏第 i 个笔槽（28 见方）。左边 12 是拖动把手，缝 6。</summary>
    private RectF PenSlotRect(int i)
    {
        var t = CardTitleRect();
        float x = t.MinX + Tokens.CardPadX + 12f + 6f
                  + i * (Tokens.CardPenSlot + Tokens.CardPenSlotGap);
        float cy = (t.MinY + t.MaxY) * 0.5f;
        return new RectF
        {
            MinX = x, MinY = cy - Tokens.CardPenSlot * 0.5f,
            MaxX = x + Tokens.CardPenSlot, MaxY = cy + Tokens.CardPenSlot * 0.5f,
        };
    }

    private int PenSlotHit(float x, float y)
    {
        for (int i = 0; i < PenShelfCount; i++)
            if (PenSlotRect(i).Contains(x, y)) return i;
        return -1;
    }

    // ---- 绘制 ---------------------------------------------------------------

    private void DrawPenShelf(ID2D1DeviceContext ctx, in Color4 ink)
    {
        if (_host == null) return;
        EnsurePenShelf(_host.State);

        for (int i = 0; i < PenShelfCount; i++)
        {
            var r = PenSlotRect(i);
            // 白砖（浅色主题）/ 淡亮砖（深色主题）：延续软件图标的"白砖 + 笔迹"。
            var tile = new RoundedRectangle(
                new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f);
            ctx.FillRoundedRectangle(tile, Brush(ctx, _dark
                ? new Color4(1f, 1f, 1f, 0.06f)
                : new Color4(1f, 1f, 1f, 1f)));
            ctx.DrawRoundedRectangle(tile, Brush(ctx, BorderCol), 1f);

            bool active = i == _penShelfActive;
            bool hover = _cardHover == CardZonePenBase + i;
            if (active)
            {
                var ring = new RoundedRectangle(
                    new Vortice.RawRectF(r.MinX - 2f, r.MinY - 2f, r.MaxX + 2f, r.MaxY + 2f), 10f, 10f);
                ctx.DrawRoundedRectangle(ring, Brush(ctx, Tokens.Accent), 2f);
            }
            else if (hover)
            {
                var ring = new RoundedRectangle(
                    new Vortice.RawRectF(r.MinX - 2f, r.MinY - 2f, r.MaxX + 2f, r.MaxY + 2f), 10f, 10f);
                ctx.DrawRoundedRectangle(ring,
                    Brush(ctx, new Color4(ink.R, ink.G, ink.B, 0.28f)), 1.5f);
            }

            DrawPenSample(ctx, r, _penShelf[i]);
        }
    }

    /// <summary>笔槽里的笔迹：实线用带笔锋的填充曲线；虚线 / 点线用描边曲线。</summary>
    private void DrawPenSample(ID2D1DeviceContext ctx, in RectF r, in PenPreset p)
    {
        float vw = VisualPenWidth(p.Width);
        var brush = Brush(ctx, p.Color);

        bool nearWhite = p.Color.R > 0.9f && p.Color.G > 0.9f && p.Color.B > 0.9f;
        float luma = 0.299f * p.Color.R + 0.587f * p.Color.G + 0.114f * p.Color.B;
        bool nearBlackOnDark = _dark && luma < 0.22f;
        bool needEdge = nearWhite || nearBlackOnDark;

        // 分两遍：先画一圈边，再画颜色。否则后一段的边会把前一段的颜色盖掉，接缝发黑。
        if (needEdge)
        {
            var edge = Brush(ctx, nearWhite
                ? new Color4(0f, 0f, 0f, _dark ? 0.45f : 0.30f)
                : new Color4(1f, 1f, 1f, 0.50f));
            DrawPenSamplePass(ctx, r, p, vw, edge, grow: nearBlackOnDark ? 1.8f : 1.4f);
        }
        DrawPenSamplePass(ctx, r, p, vw, brush, grow: 0f);
    }

    /// <summary>
    /// 笔迹样本的绘制。不用 PathGeometry——在 D2D 的 BeginDraw 里建几何会踩
    /// "对象未处于正确的状态"；这里用"短线段 + 圆头"沿脊线铺，效果一样且稳。
    /// </summary>
    private void DrawPenSamplePass(ID2D1DeviceContext ctx, in RectF r, in PenPreset p,
                                   float vw, ID2D1Brush brush, float grow)
    {
        for (int k = 0; k < PenSpineN; k++)
        {
            // 线型：实线全画；虚线 2 段亮 2 段暗；点线每 3 个采样点一个圆点。
            if (p.Dash == StrokeDash.Dashed && k % 4 >= 2) continue;
            if (p.Dash == StrokeDash.Dotted && k % 3 != 0) continue;

            float t0 = k / (float)PenSpineN, t1 = (k + 1) / (float)PenSpineN;
            float h0 = vw * 0.5f * (0.30f + 0.70f * MathF.Sin(MathF.PI * t0));
            float h1 = vw * 0.5f * (0.30f + 0.70f * MathF.Sin(MathF.PI * t1));
            var a = new Vector2(r.MinX + PenSpine[k].X, r.MinY + PenSpine[k].Y);
            var b = new Vector2(r.MinX + PenSpine[k + 1].X, r.MinY + PenSpine[k + 1].Y);

            if (p.Dash != StrokeDash.Dotted)
                ctx.DrawLine(a, b, brush, h0 + h1 + grow);
            ctx.FillEllipse(new Ellipse(a, h0 + grow * 0.5f, h0 + grow * 0.5f), brush);
            if (p.Dash != StrokeDash.Dotted)
                ctx.FillEllipse(new Ellipse(b, h1 + grow * 0.5f, h1 + grow * 0.5f), brush);
        }
    }

    /// <summary>笔宽 1..20 → 槽里可见的 2..7 像素（不是 1:1，28 格放不下 20px）。</summary>
    private static float VisualPenWidth(float width)
    {
        const float min = 1f, max = 20f;
        float t = Math.Clamp((width - min) / (max - min), 0f, 1f);
        return 2f + 5f * t;
    }


    // ---- 自检钩子 -----------------------------------------------------------

    internal RectF PenSlotRectForTest(int i) => PenSlotRect(i);
    internal int PenShelfActiveForTest => _penShelfActive;
    internal Color4 PenShelfColorForTest(int i) => _penShelf[i].Color;
    internal float PenShelfWidthForTest(int i) => _penShelf[i].Width;
    internal StrokeDash PenShelfDashForTest(int i) => _penShelf[i].Dash;
    internal void SavePenShelfForTest() => SavePenShelfNow();
}
