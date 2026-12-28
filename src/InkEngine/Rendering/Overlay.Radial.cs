// [职责] 呼出盘绘制。
// [测试] --radialtest

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using InkLocalization;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>Process memory sampling, used to attribute the footprint to each
/// stage of start-up rather than quoting a single number.</summary>
internal sealed partial class OverlayWindow
{
    // =====================================================================
    //  呼出盘（Ctrl+Q）：按住 → 划向扇区 → 松手
    // =====================================================================
    //
    // 和落点反馈一样画在**浮动层**、坐标和指针同源（画布坐标 + CanvasToWindow），
    // 所以相机一滚它不会漂。配色**用界面推上来的 FloatingTheme**：浅色/深色主题
    // 各一套，和面板/操作条同一个观感（"界面逻辑跟主程序走"那条要求的落点）。
    //
    // 视觉规格（R9-B 现代浮雕双环）：盘 108 / 外扇环 46→108 / 图标环 76 / 中央徽章 40；
    // 判位仍是死区 24 / 锁定 36 不动；默认纯图标，设置项可开启短文字。
    internal const float RadialPlateRadiusLogical = 108f; // 与 InkEngine.RadialRadiusLogical 一致
    internal const float RadialInnerRadiusLogical = 46f;  // 外扇环内沿（中央徽章 40 + 6dp 呼吸缝）
    internal const float RadialIconRingLogical = 76f;     // 76-12=64 > 46 > 36, 76+12=88 < 108
    internal const float RadialCenterLogical = 40f;       // 中央悬浮圆徽章半径
    internal const float RadialSeamDeg = 3.2f;            // 选中弧面留缝，更轻盈现代

    // "0 号扇格"的几何缓存（以盘心为原点、北朝上）；dpi 变了才重建。
    private ID2D1PathGeometry _radialWedgeGeo;
    private float _radialWedgeDpi = -1f;

    /// <summary>极简纯色半透明小白圆点（无同心多环，靠柔和投影与细微边界保证白底/深底均清晰）。</summary>
    private void DrawAssistiveDot(InkEngine app)
    {
        if (!app.AssistiveDotVisible || app.RadialPaletteActive) return;
        var screen = app.AssistiveDotScreenRect();
        var cs = app.AssistiveDot.Center(screen, app.UiUnit);
        float dpi = app.UiUnit / app.ViewScaleSafe;
        var c = new Vector2(app.ScreenToCanvasX(cs.X), app.ScreenToCanvasY(cs.Y));
        var theme = app.FloatingTheme;
        bool active = app.AssistiveDot.Hovering || app.AssistiveDot.Pressed
                      || app.AssistiveDot.Dragging || app.RadialPaletteActive;
        float a = active ? AssistiveDotBar.ActiveAlpha : AssistiveDotBar.IdleAlpha;
        float r = 19f * dpi;
        // 柔和环境投影：确保在纯白 PPT / 白板上也有清晰立体悬浮感
        _ctx.FillEllipse(new Ellipse(new Vector2(c.X, c.Y + 2f * dpi), r + 2.2f * dpi, r + 2.2f * dpi),
            Brush(new Color4(0f, 0f, 0f, 0.08f * a)));
        _ctx.FillEllipse(new Ellipse(new Vector2(c.X, c.Y + 1f * dpi), r + 0.8f * dpi, r + 0.8f * dpi),
            Brush(new Color4(0f, 0f, 0f, 0.11f * a)));
        // 单层纯净半透明实心白圆点（待机更通透，悬停/拖动立刻清晰实白）
        float fillAlpha = active ? 0.92f : 0.42f;
        _ctx.FillEllipse(new Ellipse(c, r, r), Brush(new Color4(1f, 1f, 1f, fillAlpha)));
        // 极克制的中性细描边：白底不融背景、深底无突兀白环；悬停/拖动切换品牌色高亮
        if (active)
        {
            _scratch.Color = new Color4(theme.ActiveBg.R, theme.ActiveBg.G, theme.ActiveBg.B, 0.72f);
            _ctx.DrawEllipse(new Ellipse(c, r - 0.8f * dpi, r - 0.8f * dpi), _scratch, 1.8f * dpi);
        }
        else
        {
            _scratch.Color = new Color4(0.12f, 0.15f, 0.20f, 0.16f);
            _ctx.DrawEllipse(new Ellipse(c, r - 0.5f * dpi, r - 0.5f * dpi), _scratch, 1.0f * dpi);
        }
    }
    private void DrawRadialPalette(InkEngine app)
    {
        if (!app.RadialPaletteActive || !app.RadialPaletteVisible) return;
        DrawRadialDiscCore(app, new Vector2(app.RadialCenterX, app.RadialCenterY),
            app.RadialPaletteSector, drawPointerLine: true);
    }
    // 真实呼出盘与设置→快捷呼出实时预览 100% 共用同一套盘体绘制。
    private void DrawRadialDiscCore(InkEngine app, Vector2 c, int sel, bool drawPointerLine)
    {
        float dpi = Dpi / 96f, R = RadialPlateRadiusLogical * dpi;
        float r0 = RadialInnerRadiusLogical * dpi, ring = RadialIconRingLogical * dpi;
        var theme = app.FloatingTheme;
        bool dark = (0.299f * theme.Panel.R + 0.587f * theme.Panel.G + 0.114f * theme.Panel.B) < 0.5f;
        DrawDiscShadow(app, c, R);
        if (drawPointerLine)
        {
            var ptr = new Vector2(app.PointerX, app.PointerY);
            if (Vector2.Distance(c, ptr) > 20f * dpi)
            {
                _scratch.Color = new Color4(theme.TextMuted.R, theme.TextMuted.G, theme.TextMuted.B, 0.28f);
                _ctx.DrawLine(c, ptr, _scratch, 1.6f * dpi, Gfx.Dotted);
            }
        }
        _scratch.Color = dark ? new Color4(0.145f, 0.157f, 0.184f, 0.96f)
                             : new Color4(0.985f, 0.990f, 0.998f, 0.96f);
        _ctx.FillEllipse(new Ellipse(c, R, R), _scratch);
        DrawRadialWedges(app, c, dpi, r0, R, theme, sel, dark);
        _scratch.Color = dark ? new Color4(1f, 1f, 1f, 0.06f) : new Color4(1f, 1f, 1f, 0.75f);
        _ctx.DrawEllipse(new Ellipse(c, R - 1.2f * dpi, R - 1.2f * dpi), _scratch, 1f * dpi);
        _scratch.Color = dark ? new Color4(1f, 1f, 1f, 0.13f)
                              : new Color4(15f / 255f, 23f / 255f, 42f / 255f, 0.12f);
        _ctx.DrawEllipse(new Ellipse(c, R, R), _scratch, 1f * dpi);
        EnsureRadialTextFormats(dpi);
        DrawRadialSectors(app, c, dpi, ring, theme, sel, dark);
        DrawRadialHub(app, c, dpi, theme, sel, dark);
    }
    private void DrawRadialPreview(InkEngine app)
    {
        if (!app.RadialPreviewActive) return;
        float dpi = Dpi / 96f;
        float R = RadialPlateRadiusLogical * dpi;
        var screen = app.AssistiveDotScreenRect();
        float panelRight = (screen.MinX + screen.MaxX) * 0.5f + 320f * dpi;
        float maxX = screen.MaxX - R - 20f * dpi;
        float px = MathF.Min(maxX, MathF.Max(panelRight + R * 0.4f,
            (panelRight + screen.MaxX) * 0.5f));
        float py = (screen.MinY + screen.MaxY) * 0.5f;
        DrawRadialDiscCore(app, new Vector2(app.ScreenToCanvasX(px), app.ScreenToCanvasY(py)),
            app.RadialPreviewSector, drawPointerLine: false);
    }

    /// <summary>八格图标 + 可选短文字 + 深/浅色彩笔高对比托底（热点 0 分配）。</summary>
    private void DrawRadialSectors(InkEngine app, Vector2 c, float dpi, float ring,
        UiTheme theme, int sel, bool dark)
    {
        bool showLabels = app.RadialLabelsOn;
        float sz = (showLabels ? 18f : 22f) * dpi;

        for (int i = 0; i < 8; i++)
        {
            var bp = OnCircle(c, ring, -90f + 45f * i);
            bool on = i == sel;
            string aid = app.RadialActionAt(i);
            var ic = showLabels ? new Vector2(bp.X, bp.Y - 6f * dpi) : bp;
            bool isColor = RadialCatalog.IsColorAction(aid);
            if (isColor)
            {
                Color4 penCol = aid switch
                {
                    "color.common" => app.RadialCommonPenColor,  // 北：常用色（活色带第 2 格）
                    "color.next" => app.RadialNextPenColor,      // 下一色
                    _ => app.RadialPrevPenColor,                 // 上一色
                };
                float lum = 0.299f * penCol.R + 0.587f * penCol.G + 0.114f * penCol.B;
                bool hasBackingPill = (dark && lum < 0.24f) || (!dark && lum > 0.84f);
                if (dark && lum < 0.24f)
                {
                    _scratch.Color = new Color4(1f, 1f, 1f, 0.88f);
                    float br = sz * 0.56f;
                    _ctx.FillEllipse(new Ellipse(ic, br, br), _scratch);
                }
                else if (!dark && lum > 0.84f)
                {
                    _scratch.Color = new Color4(15f / 255f, 23f / 255f, 42f / 255f, 0.16f);
                    float br = sz * 0.56f;
                    _ctx.FillEllipse(new Ellipse(ic, br, br), _scratch);
                }
                _scratch.Color = penCol;
                DrawIcon(IconPaths.penFilled, ic.X - sz * 0.5f, ic.Y - sz * 0.5f, sz, _scratch);
                if (aid == "color.next" || aid == "color.prev")
                    DrawCycleArrow(ic, aid == "color.next" ? +1 : -1, dpi, theme, hasBackingPill);
            }
            else
            {
                _scratch.Color = on ? theme.ActiveText : theme.Text;
                DrawRadialActionIcon(aid, on, ic.X - sz * 0.5f, ic.Y - sz * 0.5f, sz, _scratch);
            }

            if (showLabels)
            {
                string label = RadialCatalog.ShortLabelOf(aid);
                _scratch.Color = on && !isColor
                    ? theme.ActiveText
                    : new Color4(theme.Text.R, theme.Text.G, theme.Text.B, 0.78f);
                float lw = 46f * dpi, lh = 14f * dpi;
                _ctx.DrawText(label, _radialSectorFmt,
                    new Rect(bp.X - lw * 0.5f, bp.Y + 10.5f * dpi - lh * 0.5f, lw, lh), _scratch);
            }
        }
    }

    /// <summary>中央悬浮圆心徽章 + 细色环 + 内置实时功能名（取消盘外底部大黑条）。</summary>
    private void DrawRadialHub(InkEngine app, Vector2 c, float dpi, UiTheme theme, int sel, bool dark)
    {
        float rCenter = RadialCenterLogical * dpi;
        float grooveR = rCenter + 4f * dpi;
        _scratch.Color = dark
            ? new Color4(0f, 0f, 0f, 0.24f)
            : new Color4(15f / 255f, 23f / 255f, 42f / 255f, 0.05f);
        _ctx.DrawEllipse(new Ellipse(c, grooveR, grooveR), _scratch, 2f * dpi);

        _scratch.Color = new Color4(0f, 0f, 0f, dark ? 0.28f : 0.08f);
        _ctx.FillEllipse(new Ellipse(new Vector2(c.X, c.Y + 1.5f * dpi),
            rCenter + 1.5f * dpi, rCenter + 1.5f * dpi), _scratch);
        _scratch.Color = dark
            ? new Color4(0.185f, 0.200f, 0.235f, 1f)
            : new Color4(1f, 1f, 1f, 1f);
        _ctx.FillEllipse(new Ellipse(c, rCenter, rCenter), _scratch);

        string selAid = sel >= 0 ? app.RadialActionAt(sel) : "";
        string centerAid = sel >= 0 ? selAid : InkEngine.RadialToolActionId(app.Tool, app.BoardOn);
        Color4 ringCol;
        if (selAid == "color.next") ringCol = app.RadialNextPenColor;
        else if (selAid == "color.prev") ringCol = app.RadialPrevPenColor;
        else if (selAid == "color.common") ringCol = app.RadialCommonPenColor;
        else if (selAid == "tool.highlighter")
            ringCol = new Color4(app.HighlighterCurrent.R, app.HighlighterCurrent.G,
                                 app.HighlighterCurrent.B, 1f);
        else
        {
            ringCol = app.Tool == Tool.Highlighter
                ? new Color4(app.HighlighterCurrent.R, app.HighlighterCurrent.G,
                             app.HighlighterCurrent.B, 1f)
                : app.CurrentColor;
            // 橡皮/框选：显示“上次笔色”，压暗，提示“回去还是这个色”。
            if (app.Tool == Tool.Eraser || app.Tool == Tool.PixelEraser || app.Tool == Tool.Marquee)
                ringCol = new Color4(ringCol.R, ringCol.G, ringCol.B, 0.45f);
        }

        // 精致 2.2px 细色环；仅当对比度过低时在外缘补 0.8px 中性细描边。
        float ringMid = rCenter - 1.5f * dpi;
        _scratch.Color = ringCol;
        _ctx.DrawEllipse(new Ellipse(c, ringMid, ringMid), _scratch, 2.2f * dpi);
        float ringLum = 0.299f * ringCol.R + 0.587f * ringCol.G + 0.114f * ringCol.B;
        if ((dark && ringLum < 0.22f) || (!dark && ringLum > 0.84f))
        {
            _scratch.Color = dark
                ? new Color4(1f, 1f, 1f, 0.28f)
                : new Color4(15f / 255f, 23f / 255f, 42f / 255f, 0.28f);
            float edgeR = ringMid + 1.4f * dpi;
            _ctx.DrawEllipse(new Ellipse(c, edgeR, edgeR), _scratch, 0.8f * dpi);
        }

        // 中央图标 + 实时功能名。
        float iconSz = 22f * dpi;
        var hubIcon = new Vector2(c.X, c.Y - 7f * dpi);
        _scratch.Color = theme.Text;
        DrawRadialActionIcon(centerAid, false, hubIcon.X - iconSz * 0.5f, hubIcon.Y - iconSz * 0.5f, iconSz, _scratch);

        string hubLabel = sel >= 0
            ? RadialCatalog.ShortLabelOf(selAid)
            : RadialToolName(app.Tool);
        _scratch.Color = theme.Text;
        float hw = 68f * dpi, hh = 16f * dpi;
        _ctx.DrawText(hubLabel, _radialHubFmt,
            new Rect(c.X - hw * 0.5f, c.Y + 12f * dpi - hh * 0.5f, hw, hh), _scratch);
    }

    /// <summary>圆盘投影：照面板的"层叠胀法"（主题推上来几层就画几层，由大到小）。</summary>
    private void DrawDiscShadow(InkEngine app, Vector2 c, float R)
    {
        var th = app.FloatingTheme;
        float dpi = Dpi / 96f;
        for (int i = th.Shadow.Length - 1; i >= 0; i--)
        {
            var layer = th.Shadow[i];
            _scratch.Color = layer.Color;
            float r2 = R + layer.Inflate * dpi;
            _ctx.FillEllipse(new Ellipse(new Vector2(c.X, c.Y + layer.Dy * dpi), r2, r2), _scratch);
        }
    }

    /// <summary>悬停那一行字：一句人话（"已经是笔：换下一色"这种）。</summary>
    private static string RadialHintFor(InkEngine app, int i)
    {
        string aid = app.RadialActionAt(i);
        bool already = aid switch
        {
            "color.common" or "tool.pen" => app.Tool == Tool.Pen,
            "tool.highlighter" => app.Tool == Tool.Highlighter,
            "tool.marquee" => app.Tool == Tool.Marquee,
            "tool.eraser" => app.Tool == Tool.Eraser || app.Tool == Tool.PixelEraser,
            _ => false,
        };
        return aid switch
        {
            "color.common" => already ? "已经是常用色" : $"常用色：{app.RadialCommonPenName}",
            "color.next" => $"下一色：{app.RadialNextPenName}",
            "color.prev" => $"上一色：{app.RadialPrevPenName}",
            "tool.pen" => already ? "已经是画笔" : "切到画笔",
            "tool.highlighter" => already ? "已经是荧光笔：换下一个色" : "切到荧光笔",
            "tool.laser" => app.Tool == Tool.Laser ? "已经是激光笔" : "切到激光笔",
            "tool.eraser" => already ? "整笔擦 ⇄ 面积擦" : "切到橡皮",
            "tool.marquee" => already ? "矩形 ⇄ 套索" : "切到框选",
            "tool.shapes" => "打开图形面板",
            "tool.text" => "文本：在点击处输入",
            "tool.capture" => "截屏：拖一个框抓成图片",
            "mode.board" => app.BoardOn ? "退出白板" : "切到白板",
            "mode.freeze" => app.FreezeOn ? "解锁笔迹" : "定格：锁住笔迹（底下可翻页）",
            "mode.passthrough" => app.PassThrough ? "退出鼠标穿透" : "开启鼠标穿透",
            "edit.undo" => "撤销一步",
            "edit.redo" => "重做一步",
            "edit.clear" => "清屏：单击清空本页（可撤销）",
            "page.prev" => "上一页",
            "page.next" => "下一页",
            _ => "呼出盘动作",
        };
    }

    /// <summary>
    /// 八个扇格：0 号在北（-90°），一格 45°，格与格之间留 <see cref="RadialSeamDeg"/> 的缝。
    /// 先铺未选中的格、再描格缝、最后把选中格盖上去。
    /// </summary>
    private void DrawRadialWedges(InkEngine app, Vector2 c, float dpi, float r0, float r1,
        UiTheme theme, int sel, bool dark)
    {
        float wedgeIn = r0 + 2.5f * dpi;
        float wedgeOut = r1 - 4.5f * dpi;
        EnsureRadialWedgeGeo(dpi, wedgeIn, wedgeOut);

        // 未选中扇区不再铺灰底：保留通透干净的一体外盘底；8 条分隔改为两端留白的极淡短刻度线。
        _scratch.Color = dark
            ? new Color4(1f, 1f, 1f, 0.10f)
            : new Color4(15f / 255f, 23f / 255f, 42f / 255f, 0.10f);
        float tickIn = r0 + 10f * dpi;
        float tickOut = r1 - 12f * dpi;
        for (int i = 0; i < 8; i++)
        {
            float a = -90f + 45f * i - 22.5f;
            _ctx.DrawLine(OnCircle(c, tickIn, a), OnCircle(c, tickOut, a), _scratch, 1f * dpi);
        }

        if (sel < 0) return;

        bool isColor = RadialCatalog.IsColorAction(app.RadialActionAt(sel));
        if (isColor)
        {
            // 颜色扇区选中：极柔和的品牌浅蓝底 + 精致外弧强调线，彩笔本色 100% 鲜明。
            _scratch.Color = new Color4(theme.ActiveBg.R, theme.ActiveBg.G,
                theme.ActiveBg.B, dark ? 0.24f : 0.14f);
            FillRotatedWedge(c, sel, _scratch);
            StrokeSelectedWedge(c, sel, dpi, wedgeIn, wedgeOut, theme.ActiveBg);
        }
        else
        {
            // 工具扇区选中：品牌强调色填充 + 纯白 filled 图标。
            _scratch.Color = theme.ActiveBg;
            FillRotatedWedge(c, sel, _scratch);
        }
    }

    /// <summary>
    /// 缓存"0 号扇格"的几何（以盘心为原点、北朝上）：弧用折线逼近
    /// （每 45° 分 12 段，R96 下最大矢高 ≈0.1px，肉眼看不出是折线）。
    /// 绘制时按格号旋转 / 平移（见 <see cref="FillRotatedWedge"/>），不必每帧重建。
    /// </summary>
    private void EnsureRadialWedgeGeo(float dpi, float r0, float r1)
    {
        if (_radialWedgeGeo != null && Math.Abs(_radialWedgeDpi - dpi) < 0.001f) return;
        _radialWedgeGeo?.Dispose();
        _radialWedgeDpi = dpi;

        float half = 22.5f - RadialSeamDeg * 0.5f;
        const int seg = 12;
        var pts = new List<Vector2>(seg * 2 + 2);
        for (int t = 0; t <= seg; t++) pts.Add(WedgePt(r0, -half + 2f * half * t / seg));
        for (int t = seg; t >= 0; t--) pts.Add(WedgePt(r1, -half + 2f * half * t / seg));

        var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(pts[0], FigureBegin.Filled);
            for (int k = 1; k < pts.Count; k++) sink.AddLine(pts[k]);
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        _radialWedgeGeo = geo;
    }

    /// <summary>扇格坐标：角度从北起顺时针（和引擎的扇区定义同一套）。</summary>
    private static Vector2 WedgePt(float r, float deg)
    {
        float a = (deg - 90f) * MathF.PI / 180f;
        return new Vector2(r * MathF.Cos(a), r * MathF.Sin(a));
    }

    /// <summary>把缓存的那一格转到第 i 个位置再填（正数角度 = 屏幕上顺时针）。</summary>
    private void FillRotatedWedge(Vector2 c, int i, ID2D1SolidColorBrush brush)
    {
        var saved = _ctx.Transform;
        _ctx.Transform = Matrix3x2.CreateRotation(i * MathF.PI / 4f)
                       * Matrix3x2.CreateTranslation(c) * saved;
        _ctx.FillGeometry(_radialWedgeGeo, brush);
        _ctx.Transform = saved;
    }

    /// <summary>颜色格选中的强调描边：仅精致外弧强调线。</summary>
    private void StrokeSelectedWedge(Vector2 c, int i, float dpi, float r0, float r1, Color4 color)
    {
        float half = 22.5f - RadialSeamDeg * 0.5f;
        float mid = -90f + 45f * i;
        _scratch.Color = color;
        float w = 1.5f * dpi;
        for (int t = 0; t < 12; t++)
        {
            float a0 = mid - half + 2f * half * t / 12f;
            float a1 = mid - half + 2f * half * (t + 1) / 12f;
            _ctx.DrawLine(OnCircle(c, r1 - 1f * dpi, a0), OnCircle(c, r1 - 1f * dpi, a1), _scratch, w);
        }
    }

    private void DrawRadialActionIcon(string actionId, bool selected, float x, float y, float size,
                                      ID2D1SolidColorBrush brush)
    {
        if (RadialIconHook.Painter?.Invoke(_ctx, actionId, selected, x, y, size, brush) == true) return;
        DrawIcon(RadialIconFor(actionId, selected), x, y, size, brush);
    }

    /// <summary>
    /// 呼出盘动作图标（主条同款 Fluent 路径）：常态 regular、选中 filled。
    /// 彩笔格（常用色 / 下一色 / 上一色）另有实时颜色，走 `RadialCatalog.IsColorAction` 分支。
    /// </summary>
    private static string RadialIconFor(string aid, bool selected) => aid switch
    {
        "tool.highlighter" => selected ? IconPaths.highlighterFilled : IconPaths.highlighter,
        "tool.marquee" => selected ? IconPaths.selectFilled : IconPaths.select,
        "tool.eraser" => selected ? IconPaths.eraserFilled : IconPaths.eraser,
        "edit.clear" => IconPaths.delete,
        "edit.undo" => IconPaths.undo,
        "tool.laser" => selected ? IconPaths.laserFilled : IconPaths.laser,
        "tool.pen" => selected ? IconPaths.penFilled : IconPaths.pen,
        "tool.shapes" => IconPaths.shapes,
        "tool.text" => IconPaths.textBox,
        "tool.capture" => IconPaths.capture,
        "mode.board" => IconPaths.board,
        "mode.freeze" => IconPaths.freeze,
        "mode.passthrough" => IconPaths.mousePointer,
        "edit.redo" => IconPaths.redo,
        "page.prev" => IconPaths.chevronUp,
        "page.next" => IconPaths.chevronDown,
        "color.common" or "color.next" or "color.prev" => selected ? IconPaths.penFilled : IconPaths.pen,
        _ => selected ? IconPaths.penFilled : IconPaths.pen,
    };

    /// <summary>中央预览用的扇区图标（regular 20px）。</summary>
    private static string RadialSectorIcon(string aid) => aid switch
    {
        "tool.highlighter" => IconPaths.highlighter,
        "tool.marquee" => IconPaths.select,
        "tool.eraser" => IconPaths.eraser,
        "tool.laser" => IconPaths.laser,
        "edit.clear" => IconPaths.delete,
        "edit.undo" => IconPaths.undo,
        "tool.shapes" => IconPaths.shapes,
        "tool.text" => IconPaths.textBox,
        "tool.capture" => IconPaths.capture,
        "mode.board" => IconPaths.board,
        "mode.freeze" => IconPaths.freeze,
        "mode.passthrough" => IconPaths.mousePointer,
        "edit.redo" => IconPaths.redo,
        "page.prev" => IconPaths.chevronUp,
        "page.next" => IconPaths.chevronDown,
        _ => IconPaths.pen,
    };

    /// <summary>
    /// 自检/摆样：默认第 i 格的（扇格图标, 中央预览图标）路径。
    /// 单独开一个口子是给 `--radialtest` 钉"清屏格 = 垃圾桶"用的（绘制本体不对外）。
    /// </summary>
    internal static (string Wedge, string Center) RadialIconPathsForTest(int i)
    {
        string aid = i >= 0 && i < RadialCatalog.SectorCount
            ? RadialCatalog.DefaultSectorIds[i] : "tool.pen";
        return (RadialIconFor(aid, false), RadialSectorIcon(aid));
    }

    /// <summary>没划到扇区时，中央显示“当前实际工具”。</summary>
    private static string RadialToolIcon(Tool t) => t switch
    {
        Tool.Highlighter => IconPaths.highlighter,
        Tool.Eraser or Tool.PixelEraser => IconPaths.eraser,
        Tool.Marquee => IconPaths.select,
        Tool.Laser => IconPaths.laser,
        _ => IconPaths.pen,
    };

    /// <summary>没划到扇区时，中央徽章里的当前工具短名（≤3 字，绝不换行溢出）。</summary>
    private static string RadialToolName(Tool t) => t switch
    {
        Tool.Highlighter => "荧光笔",
        Tool.Eraser or Tool.PixelEraser => "橡皮",
        Tool.Marquee => "框选",
        Tool.Laser => "激光笔",
        Tool.Capture => "截屏",
        Tool.Text => "文本",
        Tool.Line => "直线",
        Tool.Rectangle => "矩形",
        Tool.Ellipse => "椭圆",
        Tool.Circle => "圆",
        Tool.Triangle => "三角",
        Tool.Arrow => "箭头",
        _ => "画笔",
    };

    /// <summary>
    /// 东/西格的小箭头：告诉用户“往这个方向是下一色 / 上一色”。
    /// 画在彩笔图标下方 16 逻辑像素处，只占 8×8，不抢图标、也不加文字。
    /// </summary>
    private void DrawCycleArrow(Vector2 iconCenter, int dir, float dpi, UiTheme theme, bool hasBackingPill = false)
    {
        // 放到彩笔的“外侧”（东格在右、西格在左），不压笔杆；箭头本身朝外，
        // “› = 下一色 / ‹ = 上一色”比夹在图标下面更好读。
        float s = (hasBackingPill ? 4.5f : 5f) * dpi;
        float x = iconCenter.X + dir * (hasBackingPill ? 17.5f : 14f) * dpi;
        float y = iconCenter.Y;
        float w = 2.2f * dpi;
        _scratch.Color = new Color4(theme.Text.R, theme.Text.G, theme.Text.B, 0.85f);
        if (dir > 0)
        {
            _ctx.DrawLine(new Vector2(x - s * 0.55f, y - s), new Vector2(x + s * 0.55f, y), _scratch, w);
            _ctx.DrawLine(new Vector2(x + s * 0.55f, y), new Vector2(x - s * 0.55f, y + s), _scratch, w);
        }
        else
        {
            _ctx.DrawLine(new Vector2(x + s * 0.55f, y - s), new Vector2(x - s * 0.55f, y), _scratch, w);
            _ctx.DrawLine(new Vector2(x - s * 0.55f, y), new Vector2(x + s * 0.55f, y + s), _scratch, w);
        }
    }

    private static Vector2 OnCircle(Vector2 c, float r, float deg)
    {
        float a = deg * MathF.PI / 180f;
        return new Vector2(c.X + r * MathF.Cos(a), c.Y + r * MathF.Sin(a));
    }

    private IDWriteTextFormat _radialHubFmt;
    private IDWriteTextFormat _radialSectorFmt;
    private float _radialFmtDpi = -1f;

    /// <summary>按 DPI 缓存的中央功能名 / 扇区短标签格式（每帧 0 分配）。</summary>
    private void EnsureRadialTextFormats(float dpi)
    {
        if (_radialHubFmt != null && _radialSectorFmt != null
            && MathF.Abs(_radialFmtDpi - dpi) < 0.001f) return;
        _radialHubFmt?.Dispose();
        _radialSectorFmt?.Dispose();
        _radialFmtDpi = dpi;
        _radialHubFmt = Gfx.WriteFactory.CreateTextFormat(Loc.FontFamily, null,
            FontWeight.SemiBold, FontStyle.Normal, FontStretch.Normal,
            MathF.Max(10f, 10.5f * dpi), Loc.LocaleName);
        _radialHubFmt.TextAlignment = TextAlignment.Center;
        _radialHubFmt.ParagraphAlignment = ParagraphAlignment.Center;
        _radialSectorFmt = Gfx.WriteFactory.CreateTextFormat(Loc.FontFamily, null,
            FontWeight.SemiBold, FontStyle.Normal, FontStretch.Normal,
            MathF.Max(9f, 9.5f * dpi), Loc.LocaleName);
        _radialSectorFmt.TextAlignment = TextAlignment.Center;
        _radialSectorFmt.ParagraphAlignment = ParagraphAlignment.Center;
    }

    /// <summary>
    /// 落点反馈：自己画在浮动层上的"指针"。
    ///
    /// 为什么不直接用系统光标：圆环/圆盘要跟着**笔宽**变，还要在深色 PPT 和
    /// 白色白板上都看得见——系统光标做不到这两点。代价是真光标必须同时藏起来，
    /// 那份逻辑在引擎里（InkEngine.DrawnCursor / CursorKind.Hidden）。
    ///
    /// 画在浮动层还有个好处：它的坐标和笔迹同源，不存在"光标热点偏了一两个
    /// 像素"的问题——写字时那一两个像素是能感觉出来的。
    /// </summary>
    private void DrawToolCursor(InkEngine app)
    {
        var shape = app.DrawnCursor;
        if (shape == InkEngine.ToolCursorShape.None) return;

        var c = new Vector2(app.PointerX, app.PointerY);
        if (shape == InkEngine.ToolCursorShape.Disc)
        {
            DrawHighlighterDisc(app, c);
            return;
        }
        if (shape == InkEngine.ToolCursorShape.Dot)
        {
            DrawLaserDot(app, c);
            return;
        }
        if (shape == InkEngine.ToolCursorShape.Rect)
        {
            DrawEraserRectCursor(app, c);
            return;
        }

        // 问 EffectiveTool（不是 Tool）：**笔倒过来拿（笔尾橡皮）时，这一圈就是橡皮的圈**
        // ——半径按橡皮、颜色按橡皮。引擎那边（DrawnCursor / CursorOuterRadius）也是问它，
        // 两处同一个判据，不然会出现"半径是橡皮的、颜色是笔的"这种半吊子。
        bool erasing = app.EffectiveTool == Tool.Eraser;

        float outer = app.CursorOuterRadius;
        float truth = erasing
            ? app.EraserRadius
            : app.CursorRingTrueRadius;
        var fill = erasing
            ? new Color4(0.35f, 0.55f, 0.95f, 0.10f)      // 橡皮：淡蓝，"要擦掉这一块"
            : new Color4(0.35f, 0.55f, 0.95f, 0.06f);     // 笔尖：更淡，不挡视线
        DrawRingCursor(c, truth, outer, fill);
    }

    /// <summary>
    /// 圆环：橡皮的"要擦掉多大一块"、笔的"这一笔多粗"。
    ///
    /// 双色描边和四向刻度都是被场景逼出来的：单色圆在白板（浅）和深色 PPT（深）
    /// 上总有一种看不清；刻度标出圆心，投影上写字手是抖的，得知道落点在哪。
    ///
    /// **两个圈**：内圈是**真实笔宽**（"我写出来就这么粗"），外圈是固定尺寸的
    /// 最小可见范围。只有一个圈时无解：按真实宽度画，细笔看不见；按下限画，
    /// 细笔的圈比笔迹粗一倍，反而误判。Photoshop 的笔刷光标就是这个做法。
    /// </summary>
    /// <summary>
    /// 像素橡皮的落点：**竖着的黄金比例矩形**（高 : 宽 = 1.618）。
    ///
    /// 为什么是矩形而不是圆环：它就是"一块橡皮"。从上往下抹一列板书时，用户要知道
    /// 这一抹有多宽、多高；圆环表达不了这个。
    ///
    /// 三层（和圆环同一套色彩逻辑）：
    ///   · **半透明填充**——看得见"这一块会被擦掉"，同时底下的字还看得见（用户要的
    ///     "有点透明度"）。太实会挡住要擦的东西，太淡又看不出边界；
    ///   · 白色外圈 + 深色内圈的双色描边：深色 PPT 和白色白板上都得看得见；
    ///   · 中心一个小十字：投影上写字手会抖，得知道精确落点在哪。
    /// </summary>
    private void DrawEraserRectCursor(InkEngine app, Vector2 c)
    {
        // 框 = **真正会被擦掉的那一块**：和 EraseRectAlongPath 读同一份尺寸。
        // 拖动中跟着移动速度变大（8.3.4 动态橡皮），悬停时是基准（= 按下去第一下的大小）。
        DrawEraserBoxAt(c, MathF.Max(1f, app.PixelEraserCursorHalfWidthPx),
                           MathF.Max(1f, app.PixelEraserCursorHalfHeightPx));
    }

    /// <summary>画一块"面积橡皮"的落点框（鼠标/笔的光标与触摸反馈共用同一份画法）。</summary>
    private void DrawEraserBoxAt(Vector2 c, float hw, float hh)
    {
        _ctx.FillRectangle(
            new Vortice.RawRectF(c.X - hw, c.Y - hh, c.X + hw, c.Y + hh),
            // 填充色：**0.12 → 0.22**（用户 2026-09-17："面积橡皮擦太透明了"）。
            // 参考点：笔尖那个圆环填充是 0.06，整笔橡皮的圆是 0.10——面积橡皮是
            // 唯一"要看清边界的一块面"，它最实才对；0.22 之后底下的字仍然透得出来。
            Brush(new Color4(0.35f, 0.55f, 0.95f, 0.22f)));

        // 两层描边都比原来略实一档，且线宽 1.5 → 1.8：面积橡皮的边界是"会不会擦掉"
        // 的判据，投影上要一眼看清。
        _scratch.Color = new Color4(1f, 1f, 1f, 0.85f);
        _ctx.DrawRectangle(new Vortice.RawRectF(
            c.X - hw - 0.9f, c.Y - hh - 0.9f, c.X + hw + 0.9f, c.Y + hh + 0.9f), _scratch, 1.8f);
        _scratch.Color = new Color4(0.22f, 0.28f, 0.38f, 0.9f);
        _ctx.DrawRectangle(new Vortice.RawRectF(
            c.X - hw + 0.9f, c.Y - hh + 0.9f, c.X + hw - 0.9f, c.Y + hh - 0.9f), _scratch, 1.8f);

        float tick = MathF.Max(5f, MathF.Min(hw, hh) * 0.25f);
        _scratch.Color = new Color4(0.22f, 0.28f, 0.38f, 0.85f);
        _ctx.DrawLine(new Vector2(c.X - tick, c.Y), new Vector2(c.X + tick, c.Y), _scratch, 1.8f);
        _ctx.DrawLine(new Vector2(c.X, c.Y - tick), new Vector2(c.X, c.Y + tick), _scratch, 1.8f);
    }

    /// <summary>
    /// **多指擦会话的落点反馈**（三指 / 手掌；2026-10-05 实测："能擦，但看不见橡皮"）：
    /// 落点 = **所有触点的中心**（一只手 = 一个橡皮，和鼠标同源；不再每个触点画一个，
    /// 真机反馈"三个指头出来三个橡皮擦"）；形状、尺寸、颜色全走鼠标那份
    /// （整笔擦 = 圆环、面积擦 = 矩形），真正擦的尺寸和它同一份，所以"看见的 = 擦掉的"。
    /// 单指按着橡皮工具走 `DrawToolCursor`（引擎把 DrawnCursor 打开了），不在这一条里。
    /// 数据现取现画、模式一落就不画——没有缓存，不会"出现不消失"。
    /// </summary>
    private void DrawTouchEraseFeedback(InkEngine app)
    {
        if (!app.TouchEraseSessionActive || !app.TouchEraseCenter(out var c)) return;
        if (app.TouchEraseSessionPixel)
            DrawEraserBoxAt(c, MathF.Max(1f, app.PixelEraserCursorHalfWidthPx),
                               MathF.Max(1f, app.PixelEraserCursorHalfHeightPx));
        else
        {
            float r = MathF.Max(1f, app.EraserRadius);
            DrawRingCursor(c, r, r, new Color4(0.35f, 0.55f, 0.95f, 0.10f));
        }
    }

    private void DrawRingCursor(Vector2 c, float truthR, float outerR, Color4 fill)
    {
        float r = MathF.Max(outerR, 1f);
        bool doubleRing = r - truthR > 1.5f;         // 两个圈差得太近就只画外圈

        // 中间一层很淡的填充，让"范围"一眼可见。
        _ctx.FillEllipse(new Ellipse(c, r, r), Brush(fill));

        // 内圈：真实笔宽。它才是"这一笔有多粗"的答案。
        if (doubleRing)
        {
            _ctx.FillEllipse(new Ellipse(c, truthR, truthR),
                             Brush(new Color4(0.35f, 0.55f, 0.95f, 0.16f)));
            _scratch.Color = new Color4(0.22f, 0.28f, 0.38f, 0.55f);
            _ctx.DrawEllipse(new Ellipse(c, truthR, truthR), _scratch, 1f);
        }

        // 双色描边：外圈浅、内圈深。单色圆在深色桌面和白色白板上总有一种看不清，
        // 双层描边两种背景上都成立。
        _ctx.DrawEllipse(new Ellipse(c, r + 0.75f, r + 0.75f),
            Brush(new Color4(1f, 1f, 1f, 0.75f)), 1.5f);
        _scratch.Color = new Color4(0.22f, 0.28f, 0.38f, 0.85f);
        _ctx.DrawEllipse(new Ellipse(c, r - 0.75f, r - 0.75f), _scratch, 1.5f);

        // 四个方向的小刻度标出圆心，落点更准。
        float tick = MathF.Max(4f, r * 0.22f);
        _scratch.Color = new Color4(0.22f, 0.28f, 0.38f, 0.7f);
        _ctx.DrawLine(new Vector2(c.X - r - tick, c.Y), new Vector2(c.X - r + tick * 0.2f, c.Y), _scratch, 1.5f);
        _ctx.DrawLine(new Vector2(c.X + r - tick * 0.2f, c.Y), new Vector2(c.X + r + tick, c.Y), _scratch, 1.5f);
        _ctx.DrawLine(new Vector2(c.X, c.Y - r - tick), new Vector2(c.X, c.Y - r + tick * 0.2f), _scratch, 1.5f);
        _ctx.DrawLine(new Vector2(c.X, c.Y + r - tick * 0.2f), new Vector2(c.X, c.Y + r + tick), _scratch, 1.5f);
    }

    /// <summary>
    /// 激光笔的落点：一个实心小圆点 + 白色外圈。
    ///
    /// 为什么不是圆环：激光是"我说的是这里"，不需要表达范围（它连墨都不留）。
    /// 白圈是为了在深色背景上也能看见，并且和激光轨迹的红是同一个色系。
    /// </summary>
    private void DrawLaserDot(InkEngine app, Vector2 c)
    {
        float r = MathF.Max(app.CursorDotRadius, 2f);
        _ctx.FillEllipse(new Ellipse(c, r + 1f, r + 1f), Brush(new Color4(1f, 1f, 1f, 0.85f)));
        // 和激光轨迹同色（激光有自己的颜色，见 Engine.LaserColor）
        var col = app.LaserColor;
        _ctx.FillEllipse(new Ellipse(c, r, r), Brush(new Color4(col.R, col.G, col.B, 0.95f)));
    }

    /// <summary>
    /// 荧光笔的落点：**一个直径 = 笔宽的实心圆盘**。
    ///
    /// 为什么是圆，而不是旧版那根横条（胶囊）：荧光笔画出来的墨迹就是"中心线
    /// 两侧各半个笔宽 + 两端圆帽"，落笔处本身是一个直径 = 笔宽的圆；单击一下
    /// 留下的也正是这个圆。横条只在水平方向变宽，竖着画的那一刻和实际墨迹
    /// 对不上，拖动时看上去像拖着一根尺子。
    ///
    /// 填充用荧光笔当前的颜色，落笔前就能看到会画出什么色；描边用和笔/橡皮
    /// 圆环同一套的双色（浅底、深底上都看得见）。
    /// </summary>
    private void DrawHighlighterDisc(InkEngine app, Vector2 c)
    {
        // 半径就是半个笔宽——和真正落到屏幕上的墨迹同一个尺寸，不放大也不缩小。
        float r = MathF.Max(app.HighlighterWidthLogical * app.DpiScale * 0.5f, 2f);
        var hl = app.HighlighterCurrent;

        _ctx.FillEllipse(new Ellipse(c, r, r), Brush(new Color4(hl.R, hl.G, hl.B, 0.22f)));

        _scratch.Color = new Color4(1f, 1f, 1f, 0.75f);
        _ctx.DrawEllipse(new Ellipse(c, r + 0.75f, r + 0.75f), _scratch, 1.5f);

        _scratch.Color = new Color4(0.22f, 0.28f, 0.38f, 0.55f);
        _ctx.DrawEllipse(new Ellipse(c, r - 0.75f, r - 0.75f), _scratch, 1.5f);
    }

    private void DrawMarquee(InkEngine app)
    {
        if (!app.MarqueeActive) return;

        // 套索：画**自由曲线**，不是矩形。手势是什么样，屏幕上就得是什么样——
        // 用户要能看见自己"圈"到哪儿了，否则 80% 这条判据完全不可预期。
        // 收口那条边画淡一点：它提示"松手会自动闭合"，但还不是现在的边界。
        //
        // 线头必须画到**指针此刻的位置**（LassoLive），不能只画抽稀过的路径点：
        // 路径点之间隔着 3 逻辑像素，只画路径的话线头会慢半拍（200% 缩放 = 6 个物理像素，
        // 看得出来）。抽稀是为了判据便宜，不是为了少画这一截。
        if (app.SelMode == SelectMode.Lasso && app.LassoPath.Count >= 1
            && (app.LassoPath.Count >= 2
                || Vector2.Distance(app.LassoPath[0], app.LassoLive) > 0.5f))
        {
            _scratch.Color = new Color4(0.35f, 0.75f, 1f, 0.95f);
            using (var geo = BuildFreePolyline(app.LassoPath, app.LassoLive))
                _ctx.DrawGeometry(geo, _scratch, 1.6f, Gfx.Round);

            _scratch.Color = new Color4(0.35f, 0.75f, 1f, 0.30f);
            var p0 = app.LassoPath[0];
            _ctx.DrawLine(p0, app.LassoLive, _scratch, 1.2f);
            return;
        }

        var r = new Vortice.RawRectF(app.MqMinX, app.MqMinY, app.MqMaxX, app.MqMaxY);
        _ctx.FillRectangle(r, Brush(new Color4(0.25f, 0.6f, 1f, 0.12f)));
        _scratch.Color = new Color4(0.35f, 0.75f, 1f, 0.95f);
        _ctx.DrawRectangle(r, _scratch, 1.2f);
    }

    /// <summary>
    /// 把一串画布坐标的点连成一条**开放折线**（套索预览用）。
    ///
    /// 为什么不复用手写笔迹那套：那是"中心线 + 原生描边"的墨，要按笔宽、颜色、
    /// 分块缓存走；套索只是一根临时的引导线，每帧现建现扔就够（几十个顶点）。
    /// </summary>
    private static ID2D1PathGeometry BuildFreePolyline(IReadOnlyList<Vector2> pts, Vector2 tail)
    {
        var geo = Gfx.D2DFactory.CreatePathGeometry();
        using var sink = geo.Open();
        sink.BeginFigure(pts[0], FigureBegin.Hollow);
        for (int i = 1; i < pts.Count; i++) sink.AddLine(pts[i]);
        if (Vector2.Distance(tail, pts[pts.Count - 1]) > 0.5f) sink.AddLine(tail);
        sink.EndFigure(FigureEnd.Open);
        sink.Close();
        return geo;
    }

}
