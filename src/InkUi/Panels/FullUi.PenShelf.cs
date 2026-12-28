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
    private const string PenFineOpenPref = "penFineOpen";

    private struct PenPreset
    {
        public Color4 Color;
        public float Width;
        public StrokeDash Dash;
        public float Opacity;
    }

    /// <summary>画笔属性卡精调区的 UI 状态（展开偏好 + 当前滑条拖动）；不放进engine每帧路径。</summary>
    private sealed class PenFineState
    {
        public bool Open;
        public int Drag;        // 0 = 未拖，1 = 粗细，2 = 不透明度
    }

    private readonly PenPreset[] _penShelf = new PenPreset[PenShelfCount];
    private readonly PenFineState _penFine = new();
    private int _penShelfActive;
    private bool _penShelfLoaded;
    private bool _penShelfApplying;
    private bool _penShelfDirty;
    private double _penShelfSaveAtMs;
    private double _penShelfApplyUntilMs;

    // ---- 画笔精调区（2026-12-28：线条粗细 1~40 / 不透明度 10%~100%）----------
    private const float PenFineRowH = 40f;
    private const float PenFinePadTop = 2f;
    private const float PenFinePadBottom = 6f;
    /// <summary>两行滑条 + 上下留白 = 88；展开后画笔卡片总高 = 294 + 88 = 382（不越屏）。</summary>
    private const float PenFineH = PenFinePadTop + PenFineRowH * 2f + PenFinePadBottom;
    private const float PenFineToggleHitW = 28f;
    private const float PenFineToggleHitH = 32f;
    private const float PenFineLabelW = 52f;
    private const float PenFineCapW = 44f;
    private const float PenFineCapH = 24f;
    private const float PenFineOpacityWheelStep = 0.05f;
    private const int CardZonePenFineBase = 510; // 510 展开/收起，511/512 粗细轨道/读数，513/514 不透明度轨道/读数
    private const int CardZonePenFineToggle = CardZonePenFineBase;
    private const int CardZonePenFineWidthTrack = CardZonePenFineBase + 1;
    private const int CardZonePenFineWidthCapsule = CardZonePenFineBase + 2;
    private const int CardZonePenFineOpacityTrack = CardZonePenFineBase + 3;
    private const int CardZonePenFineOpacityCapsule = CardZonePenFineBase + 4;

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

    internal void LoadPenFinePref()
    {
        _penFine.Open = _host?.GetPref(PenFineOpenPref) == "1";
        _penFine.Drag = 0;
    }

    private void EnsurePenShelf(in UiState st)
    {
        if (_penShelfLoaded || _host == null) return;
        _penShelfLoaded = true;
        float stOpacity = st.PenOpacity > 0f ? st.PenOpacity : 1f;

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
                        && p.Dash == st.Dash
                        && MathF.Abs(p.Opacity - stOpacity) < 0.01f) { match = i; break; }
                }
                if (match >= 0)
                {
                    _penShelfActive = match;
                }
                else
                {
                    _penShelfActive = 0;
                    _penShelf[0] = new PenPreset
                    {
                        Color = st.PaletteBase, Width = st.Width, Dash = st.Dash,
                        Opacity = ClampPenOpacityUi(stOpacity),
                    };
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
            Opacity = st.Tool == Tool.Pen ? ClampPenOpacityUi(stOpacity) : 1f,
        };
        _penShelf[1] = new PenPreset
        {
            Color = SameColor(_penShelf[0].Color, ShelfColor(sw, 0, Tokens.Palette[0].Color))
                ? ShelfColor(sw, 1, Tokens.Palette[1].Color)
                : ShelfColor(sw, 0, Tokens.Palette[0].Color),
            Width = 6f,
            Dash = StrokeDash.Solid,
            Opacity = 1f,
        };
        _penShelf[2] = new PenPreset
        {
            Color = ShelfColor(sw, 2, Tokens.Palette[2].Color), Width = 10f,
            Dash = StrokeDash.Solid, Opacity = 1f,
        };
        _penShelf[3] = new PenPreset
        {
            Color = ShelfColor(sw, 3, Tokens.Palette[3].Color), Width = 15f,
            Dash = StrokeDash.Solid, Opacity = 1f,
        };
        _penShelfActive = 0;
        MarkPenShelfDirty();
    }

    private static float ClampPenOpacityUi(float opacity)
        => float.IsFinite(opacity) ? Math.Clamp(opacity, 0.1f, 1f) : 1f;

    private static Color4 ShelfColor(Color4[] sw, int slot, Color4 fallback)
        => sw != null && slot >= 0 && slot < sw.Length ? sw[slot] : fallback;

    private bool TryParsePenShelf(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var parts = raw.Split(';');
        if (parts.Length != PenShelfCount) return false;

        // 老格式 5 字段 r,g,b,w,d → Opacity = 1f；新格式 6 字段 r,g,b,w,d,a。
        var parsed = new PenPreset[PenShelfCount];
        for (int i = 0; i < PenShelfCount; i++)
        {
            var f = parts[i].Split(',');
            if (f.Length != 5 && f.Length != 6) return false;
            if (!int.TryParse(f[0], NumberStyles.Integer, Inv, out int r)
                || !int.TryParse(f[1], NumberStyles.Integer, Inv, out int g)
                || !int.TryParse(f[2], NumberStyles.Integer, Inv, out int b)
                || !float.TryParse(f[3], NumberStyles.Float, Inv, out float w)
                || !int.TryParse(f[4], NumberStyles.Integer, Inv, out int d))
                return false;
            float a = 1f;
            if (f.Length == 6)
            {
                if (!float.TryParse(f[5], NumberStyles.Float, Inv, out a)) return false;
                a = ClampPenOpacityUi(a);
            }
            if (w <= 0f || !float.IsFinite(w)) return false;
            parsed[i] = new PenPreset
            {
                Color = new Color4(Math.Clamp(r, 0, 255) / 255f, Math.Clamp(g, 0, 255) / 255f,
                                   Math.Clamp(b, 0, 255) / 255f, 1f),
                Width = w,
                Dash = (StrokeDash)Math.Clamp(d, 0, 2),
                Opacity = a,
            };
        }
        for (int i = 0; i < PenShelfCount; i++) _penShelf[i] = parsed[i];
        return true;
    }

    private string FormatPenShelf()
    {
        var sb = new StringBuilder(PenShelfCount * 32);
        for (int i = 0; i < PenShelfCount; i++)
        {
            if (i > 0) sb.Append(';');
            var p = _penShelf[i];
            sb.Append((int)MathF.Round(p.Color.R * 255f)).Append(',')
              .Append((int)MathF.Round(p.Color.G * 255f)).Append(',')
              .Append((int)MathF.Round(p.Color.B * 255f)).Append(',')
              .Append(p.Width.ToString("F2", Inv)).Append(',')
              .Append((int)p.Dash).Append(',')
              .Append(ClampPenOpacityUi(p.Opacity).ToString("0.###", Inv));
        }
        return sb.ToString();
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
        _host.SetPref(PenShelfPref, FormatPenShelf());
        _host.SetPref(PenShelfActivePref, _penShelfActive.ToString(Inv));
    }

    // ---- 应用 / 同步 ---------------------------------------------------------

    /// <summary>点笔槽：一次性把这一支的颜色 / 粗细 / 线型 / 不透明度套到当前笔上。</summary>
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
            _host.Commands.SetPenWidthFine(p.Width);
            _host.Commands.SetDash(p.Dash);
            _host.Commands.SetPenOpacity(p.Opacity);
        }
        finally
        {
            _penShelfApplying = false;
        }

        MarkPenShelfDirty();
        Invalidate();
    }

    /// <summary>
    /// 当前笔被别处改了（卡片色片 / 粗细 / 线型 / 不透明度 / 热键 / 取色板）→ 写回当前笔槽。
    /// 只在 Tool=Pen 时同步，避免把荧光笔的颜色/粗细写进钢笔槽。
    /// </summary>
    private void SyncPenShelf(in UiState st, bool force = false)
    {
        if (!_penShelfLoaded || _penShelfApplying || _host == null || st.Tool != Tool.Pen) return;
        if (!force && _host.NowMs < _penShelfApplyUntilMs) return;

        var p = _penShelf[_penShelfActive];
        float opacity = ClampPenOpacityUi(st.PenOpacity);
        if (SameColor(p.Color, st.PaletteBase)
            && MathF.Abs(p.Width - st.Width) < 0.01f
            && p.Dash == st.Dash
            && MathF.Abs(p.Opacity - opacity) < 0.005f)
            return;

        p.Color = st.PaletteBase;
        p.Width = st.Width;
        p.Dash = st.Dash;
        p.Opacity = opacity;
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

    /// <summary>笔槽里的笔迹：实线用带笔锋的填充曲线；虚线 / 点线用描边曲线（叠笔槽自己的不透明度）。</summary>
    private void DrawPenSample(ID2D1DeviceContext ctx, in RectF r, in PenPreset p)
    {
        float vw = VisualPenWidth(p.Width);
        var brush = Brush(ctx, new Color4(p.Color.R, p.Color.G, p.Color.B, ClampPenOpacityUi(p.Opacity)));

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

    /// <summary>笔宽 1..40 → 槽里可见的 2..7 像素（不是 1:1，28 格放不下 40px）。</summary>
    private static float VisualPenWidth(float width)
    {
        const float min = 1f, max = 40f;
        float t = Math.Clamp((width - min) / (max - min), 0f, 1f);
        return 2f + 5f * t;
    }

    // ---- 画笔属性卡精调区（展开/收起 + 两行滑条 + 实时笔槽预览）---------------

    /// <summary>粗细行最右侧的 ▾/▴ 按钮（紧凑命中区，悬停有轻底色）。</summary>
    private RectF CardPenFineToggleRect()
    {
        var row = CardWidthRowRect();
        float cy = (row.MinY + row.MaxY) * 0.5f;
        return new RectF
        {
            MinX = row.MaxX - PenFineToggleHitW,
            MinY = cy - PenFineToggleHitH * 0.5f,
            MaxX = row.MaxX,
            MaxY = cy + PenFineToggleHitH * 0.5f,
        };
    }

    /// <summary>精调区整体矩形：紧贴粗细行下方；收起时为空。</summary>
    private RectF CardPenFineAreaRect()
    {
        if (CardCell != 3 || !_penFine.Open) return RectF.Empty;
        var c = CardRect();
        var row = CardWidthRowRect();
        float y = row.MaxY;
        return new RectF
        {
            MinX = c.MinX + Tokens.CardPadX, MinY = y,
            MaxX = c.MaxX - Tokens.CardPadX, MaxY = y + PenFineH,
        };
    }

    /// <summary>第 i 行精调行（0 = 线条粗细，1 = 不透明度）。</summary>
    private RectF CardPenFineRowRect(int i)
    {
        var a = CardPenFineAreaRect();
        if (a.IsEmpty || i < 0 || i > 1) return RectF.Empty;
        float y = a.MinY + PenFinePadTop + i * PenFineRowH;
        return new RectF { MinX = a.MinX, MinY = y, MaxX = a.MaxX, MaxY = y + PenFineRowH };
    }

    private RectF CardPenFineCapsuleRect(int i)
    {
        var r = CardPenFineRowRect(i);
        if (r.IsEmpty) return RectF.Empty;
        float cy = (r.MinY + r.MaxY) * 0.5f;
        return new RectF
        {
            MinX = r.MaxX - PenFineCapW, MinY = cy - PenFineCapH * 0.5f,
            MaxX = r.MaxX, MaxY = cy + PenFineCapH * 0.5f,
        };
    }

    private RectF CardPenFineTrackRect(int i)
    {
        var r = CardPenFineRowRect(i);
        if (r.IsEmpty) return RectF.Empty;
        var cap = CardPenFineCapsuleRect(i);
        float cy = (r.MinY + r.MaxY) * 0.5f;
        return new RectF
        {
            MinX = r.MinX + PenFineLabelW + 6f, MinY = cy - 14f,
            MaxX = cap.MinX - 8f, MaxY = cy + 14f,
        };
    }

    private int CardPenFineHitAt(float x, float y)
    {
        if (CardCell != 3) return -1;
        if (CardPenFineToggleRect().Contains(x, y)) return CardZonePenFineToggle;
        if (!_penFine.Open) return -1;
        if (CardPenFineCapsuleRect(0).Contains(x, y)) return CardZonePenFineWidthCapsule;
        if (CardPenFineTrackRect(0).Contains(x, y)) return CardZonePenFineWidthTrack;
        if (CardPenFineCapsuleRect(1).Contains(x, y)) return CardZonePenFineOpacityCapsule;
        if (CardPenFineTrackRect(1).Contains(x, y)) return CardZonePenFineOpacityTrack;
        return -1;
    }

    private float PenFineCurrentOpacity(in UiState st) => ClampPenOpacityUi(st.PenOpacity);

    private float PenFineCurrentWidth(in UiState st)
        => Math.Clamp(MathF.Round(st.PenWidth), 1f, 40f);

    private static float PenFineTFromX(in RectF track, float x)
    {
        float left = track.MinX + Tokens.SliderKnob * 0.5f;
        float right = track.MaxX - Tokens.SliderKnob * 0.5f;
        float t = right > left ? (x - left) / (right - left) : 0f;
        return Math.Clamp(t, 0f, 1f);
    }

    private void PenFineToggle()
    {
        _penFine.Open = !_penFine.Open;
        _penFine.Drag = 0;
        _host?.SetPref(PenFineOpenPref, _penFine.Open ? "1" : null);
        Invalidate();
    }

    private bool CardPenFineDown(int hit, float x)
    {
        if (hit == CardZonePenFineToggle) { PenFineToggle(); return true; }
        if (hit == CardZonePenFineWidthTrack) { PenFineBeginDrag(1, x); return true; }
        if (hit == CardZonePenFineOpacityTrack) { PenFineBeginDrag(2, x); return true; }
        if (hit is CardZonePenFineWidthCapsule or CardZonePenFineOpacityCapsule)
        {
            Invalidate();       // 读数胶囊：只悬停/滚轮微调，不弹系统文本输入框
            return true;
        }
        return false;
    }

    private bool CardPenFineMove(float x)
    {
        if (_penFine.Drag == 0 || CardState(3)?.Open != true) return false;
        PenFineDragTo(x);
        return true;
    }

    private void PenFineBeginDrag(int which, float x)
    {
        if (CardCell != 3 || !_penFine.Open || _host == null) return;
        _penFine.Drag = which;
        PenFineDragTo(x);
    }

    private void PenFineDragTo(float x)
    {
        if (_host == null || _penFine.Drag == 0) return;
        if (_penFine.Drag == 1)
        {
            var track = CardPenFineTrackRect(0);
            if (track.IsEmpty) return;
            float t = PenFineTFromX(track, x);
            _host.Commands.SetPenWidthFine(1f + (40f - 1f) * t);
        }
        else if (_penFine.Drag == 2)
        {
            var track = CardPenFineTrackRect(1);
            if (track.IsEmpty) return;
            float t = PenFineTFromX(track, x);
            _host.Commands.SetPenOpacity(0.1f + (1f - 0.1f) * t);
        }
        SyncPenShelf(_host.State, force: true);
        Invalidate();
    }

    private bool PenFineWheelAt(float x, float y, int delta)
    {
        if (CardCell != 3 || !_penFine.Open || _host == null || delta == 0) return false;
        int dir = delta > 0 ? 1 : -1;
        if (CardPenFineCapsuleRect(0).Contains(x, y) || CardPenFineTrackRect(0).Contains(x, y))
        {
            var st = _host.State;
            _host.Commands.SetPenWidthFine(PenFineCurrentWidth(st) + dir);
            SyncPenShelf(_host.State, force: true);
            Invalidate();
            return true;
        }
        if (CardPenFineCapsuleRect(1).Contains(x, y) || CardPenFineTrackRect(1).Contains(x, y))
        {
            var st = _host.State;
            _host.Commands.SetPenOpacity(PenFineCurrentOpacity(st) + dir * PenFineOpacityWheelStep);
            SyncPenShelf(_host.State, force: true);
            Invalidate();
            return true;
        }
        return false;
    }

    private void DrawPenFineToggle(ID2D1DeviceContext ctx, in Color4 ink)
    {
        if (_widgets == null || CardCell != 3) return;
        var r = CardPenFineToggleRect();
        var inner = new RectF
        {
            MinX = r.MinX + 2f, MinY = r.MinY + 4f, MaxX = r.MaxX - 2f, MaxY = r.MaxY - 4f,
        };
        bool hover = CardHovered(CardZonePenFineToggle);
        if (hover)
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(inner.MinX, inner.MinY, inner.MaxX, inner.MaxY), 6f, 6f),
                Brush(ctx, HoverCol));
        Color4 col = hover ? Tokens.Accent : new Color4(ink.R, ink.G, ink.B, 0.72f);
        _widgets.Text(ctx, _penFine.Open ? "▴" : "▾", inner, 12f, Brush(ctx, col));
    }

    private void DrawPenFineArea(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        if (_widgets == null || CardCell != 3 || !_penFine.Open) return;
        float widthVal = PenFineCurrentWidth(st);
        float opacityVal = PenFineCurrentOpacity(st);
        DrawPenFineRow(ctx, 0, "线条粗细",
            (widthVal - 1f) / (40f - 1f),
            ((int)MathF.Round(widthVal)).ToString(Inv),
            CardZonePenFineWidthTrack, CardZonePenFineWidthCapsule, _penFine.Drag == 1, ink);
        DrawPenFineRow(ctx, 1, "不透明度",
            (opacityVal - 0.1f) / (1f - 0.1f),
            ((int)MathF.Round(opacityVal * 100f)).ToString(Inv) + "%",
            CardZonePenFineOpacityTrack, CardZonePenFineOpacityCapsule, _penFine.Drag == 2, ink);
    }

    private void DrawPenFineRow(ID2D1DeviceContext ctx, int row, string label, float t01, string value,
                                int trackZone, int capsuleZone, bool dragging, in Color4 ink)
    {
        var rowR = CardPenFineRowRect(row);
        if (rowR.IsEmpty) return;
        var labelR = new RectF
        {
            MinX = rowR.MinX, MinY = rowR.MinY,
            MaxX = rowR.MinX + PenFineLabelW, MaxY = rowR.MaxY,
        };
        _widgets.TextLeftMiddle(ctx, label, labelR, 11.5f,
            Brush(ctx, new Color4(ink.R, ink.G, ink.B, 0.78f)));

        var trackR = CardPenFineTrackRect(row);
        var capR = CardPenFineCapsuleRect(row);
        bool trackHot = CardHovered(trackZone) || dragging;
        _widgets.Slider(ctx, trackR, t01,
            Brush(ctx, trackHot ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.24f)
                                : (_dark ? Tokens.TrackDark : Tokens.TrackLight)),
            Brush(ctx, Tokens.Accent),
            Brush(ctx, _dark ? new Color4(1f, 1f, 1f, 0.94f) : new Color4(0.98f, 0.99f, 1f, 1f)));

        bool capHot = CardHovered(capsuleZone) || dragging;
        var rr = new RoundedRectangle(
            new Vortice.RawRectF(capR.MinX, capR.MinY, capR.MaxX, capR.MaxY), 8f, 8f);
        ctx.FillRoundedRectangle(rr, Brush(ctx, capHot
            ? HoverCol : new Color4(BorderCol.R, BorderCol.G, BorderCol.B, 0.08f)));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, capHot ? Tokens.Accent : BorderCol), capHot ? 1.4f : 1f);
        _widgets.Text(ctx, value, capR, 11.5f, Brush(ctx, capHot ? Tokens.Accent : ink));
    }


    // ---- 自检钩子 -----------------------------------------------------------

    internal RectF PenSlotRectForTest(int i) => PenSlotRect(i);
    internal int PenShelfActiveForTest => _penShelfActive;
    internal Color4 PenShelfColorForTest(int i) => _penShelf[i].Color;
    internal float PenShelfWidthForTest(int i) => _penShelf[i].Width;
    internal StrokeDash PenShelfDashForTest(int i) => _penShelf[i].Dash;
    internal float PenShelfOpacityForTest(int i) => _penShelf[i].Opacity;
    internal void SavePenShelfForTest() => SavePenShelfNow();
    internal bool TryParsePenShelfForTest(string raw) => TryParsePenShelf(raw);
    internal string FormatPenShelfForTest() => FormatPenShelf();
    internal bool PenFineOpenForTest => _penFine.Open;
    internal bool PenFineDraggingForTest => _penFine.Drag != 0;
    internal static float PenFineHeightForTest => PenFineH;
    internal static float PenCardBaseHeightForTest => CardHForPen;
    internal static float PenCardHeightForTest(bool fineOpen)
        => CardHForPen + (fineOpen ? PenFineH : 0f);
    internal static float PenFineRowHeightForTest => PenFineRowH;
    internal static float PenFinePadTopForTest => PenFinePadTop;
    internal static float PenFinePadBottomForTest => PenFinePadBottom;
}
