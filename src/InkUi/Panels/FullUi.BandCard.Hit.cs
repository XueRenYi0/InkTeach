// [职责] 属性卡片的命中分区 + 每张卡独立状态（开/锁/位置/Z）+ 画笔三态/ⓘ 帮助/主条 ✦ 角标。
// [测试] --cardtest / --cardstacktest

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using InkEngine;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkUi;

public sealed partial class FullUi
{
    private int CardHit(float x, float y)
    {
        if (!CardOpenNow) return -1;

        if (CardHasTitle)
        {
            for (int i = 0; i < (CardHasPin ? 2 : 1); i++)
                if (CardBtnRect(i).Contains(x, y)) return CardZoneClose + i;
        }

        if (CardCell == 8)
        {
            for (int i = 0; i < 2; i++)
                if (CardSelectModeRect(i).Contains(x, y)) return CardZoneSelectModeBase + i;
            for (int i = 0; i < 3; i++)
                if (CardSelectActionRect(i).Contains(x, y)) return CardZoneSelectActionBase + i;
            if (CardTitleRect().Contains(x, y)) return CardZoneTitle;
            return -1;
        }
        if (CardCell == 9)
        {
            for (int i = 0; i < 3; i++)
                if (CardCaptureSegRect(i).Contains(x, y)) return CardZoneCaptureSegBase + i;
            if (CardTitleRect().Contains(x, y)) return CardZoneTitle;
            return -1;
        }

        int pen = CardCell == 3 ? PenSlotHit(x, y) : -1;
        if (pen >= 0) return CardZonePenBase + pen;

        int fine = CardPenFineHitAt(x, y);
        if (fine >= 0) return fine;

        for (int i = 0; i < Tokens.CardWidthCount; i++)
            if (CardSizePresetRect(i).Contains(x, y)) return CardZoneWidthBase + i;

        if (CardCell == 6)
        {
            for (int i = 0; i < 2; i++)
                if (CardEraserSegRect(i).Contains(x, y)) return CardZoneEraserSegBase + i;
        }

        for (int i = 0; i < CardSwatchCount; i++)
            if (CardSwatchRect(i).Contains(x, y)) return CardZoneSwatchBase + i;

        if (CardCell == 4)
        {
            for (int i = 0; i < 5; i++)
                if (CardOpacityRect(i).Contains(x, y)) return CardZoneOpacityBase + i;
        }
        else if (CardCell == 3)
        {
            for (int i = 0; i < 3; i++)
                if (CardDashRect(i).Contains(x, y)) return CardZoneDashBase + i;
            for (int i = 0; i < 3; i++)
                if (CardPenAssistSegRect(i).Contains(x, y)) return CardZonePenAssistBase + i;
            if (CardPenAssistHelpRect().Contains(x, y)) return CardZonePenAssistHelp;
        }

        if (CardTitleRect().Contains(x, y)) return CardZoneTitle;
        return -1;
    }

    // ---- 开关 ---------------------------------------------------------------

    internal void ToggleBandCard() => ToggleBandCard(ActiveBandCell);

    internal void ToggleBandCard(int cell)
    {
        var s = CardState(cell);
        if (s != null && s.Open)
        {
            // 锁定卡点自己的工具格：保持不动（用户 2026-12-11 定）。
            if (s.Pinned) { BringToFront(s); return; }
            CloseCardState(s);
        }
        else OpenBandCard(cell);
    }

    internal void OpenBandCard() => OpenBandCard(ActiveBandCell);

    internal void OpenBandCard(int cell)
    {
        if (!UsesCard(cell)) return;
        var s = EnsureCard(cell);
        if (s.Open) { BringToFront(s); Invalidate(); return; }
        CloseUnpinnedCards(except: cell);
        s.Open = true;
        BringToFront(s);
        _cardHover = -1;
        _cardHoverCell = -1;
        _cardDragging = false;
        _cardDragCell = -1;
        Invalidate();
    }

    internal void CloseBandCard() => CloseBandCard(ActiveBandCell);

    internal void CloseBandCard(int cell)
    {
        var s = CardState(cell);
        if (s == null) return;
        CloseCardState(s);
    }

    // ---- 每张卡自己的状态 / 开关辅助（从主文件拆出来，保持 <800 行）----------

    private bool ActiveCardOpen => CardState(ActiveBandCell)?.Open == true;

    private BandCardState CardState(int cell)
        => _cards.TryGetValue(cell, out var s) ? s : null;

    private BandCardState EnsureCard(int cell)
    {
        if (!_cards.TryGetValue(cell, out var s))
        {
            s = new BandCardState { Cell = cell };
            if (BandCardSession.TryGetPos(cell, out var p))
            {
                s.HasCustomPos = true;
                s.Pos = p;
            }
            _cards[cell] = s;
        }
        return s;
    }

    private bool CardAnyOpen
    {
        get
        {
            foreach (var s in _cards.Values) if (s.Open) return true;
            return false;
        }
    }

    /// <summary>是否有未锁定（临时浮层态）的卡片正开着：UpdatePeek 用来锁住主栏贴边隐藏。</summary>
    private bool HasUnpinnedOpenCard
    {
        get
        {
            foreach (var s in _cards.Values) if (s.Open && !s.Pinned) return true;
            return false;
        }
    }

    private List<BandCardState> OpenCardsByZ(bool desc)
    {
        var list = new List<BandCardState>();
        foreach (var s in _cards.Values) if (s.Open) list.Add(s);
        list.Sort((a, b) => desc ? b.Z.CompareTo(a.Z) : a.Z.CompareTo(b.Z));
        return list;
    }

    private void BringToFront(BandCardState s)
    {
        if (s != null) s.Z = ++_cardZ;
    }

    private void CloseCardState(BandCardState s, bool unpin = true)
    {
        if (s == null || !s.Open) return;
        s.Open = false;
        if (unpin) s.Pinned = false;
        if (_cardDragCell == s.Cell) { _cardDragging = false; _cardDragCell = -1; }
        if (_cardCtx == s.Cell) _cardCtx = -1;
        _cardHover = -1;
        _cardHoverCell = -1;
        _cardToolChangeFromCard = false;
        _penAssistHelpTapped = false;
        if (s.Cell == 3) _penFine.Drag = 0;
        ClosePenColorPicker();
        CloseTextFontMenu();
        Invalidate();
    }

    private void CloseUnpinnedCards(int except = -1)
    {
        foreach (var s in _cards.Values)
            if (s.Open && !s.Pinned && s.Cell != except) CloseCardState(s);
    }

    private void CloseAllBandCards(bool keepPinned = false)
    {
        foreach (var s in _cards.Values)
            if (s.Open && (!keepPinned || !s.Pinned)) CloseCardState(s);
    }

    /// <summary>进入穿透 / 工具栏隐藏 / 贴边隐藏：临时卡关掉，锁定卡留着但暂不画。</summary>
    private void HideCardsForChrome()
    {
        CloseUnpinnedCards();
        _cardHover = -1;
        _cardHoverCell = -1;
        _cardDragging = false;
        _cardDragCell = -1;
        _penAssistHelpTapped = false;
        _penFine.Drag = 0;
        ClosePenColorPicker();
        CloseTextFontMenu();
        Invalidate();
    }

    /// <summary>这一刻卡片是不是应该整体隐藏（锁定的也藏，状态保留）。</summary>
    private bool CardsHidden
        => ToolbarHidden || BandSuppressed || IsDocCamMode || _moreOpen || _aiOpen
           || (_host != null && (_host.State.PassThrough || _host.State.TextBoxEditing))
           || (EffectiveAutoHide && DockNearAnyEdge && PeekTabShown);

    /// <summary>点锁定卡里的内容控件：先切回这张卡的工具（拖动 / 图钉 / 关闭不切）。</summary>
    private void ActivateCardTool()
    {
        if (CardCell is not (3 or 4 or 5 or 7)) return;
        var target = CardCell switch
        {
            3 => Tool.Pen,
            4 => Tool.Highlighter,
            5 => Tool.Laser,
            7 => Tool.Text,
            _ => Tool.Pen,
        };
        if (_host.State.Tool == target) return;
        _cardToolChangeFromCard = true;
        _host.Commands.SetTool(target);
    }

    /// <summary>出图用：锁一张笔卡在左边，再开一张橡皮卡在右边，看多卡同时画的效果。</summary>
    internal void SetupCardStackForTest()
    {
        CardResetForTest();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        PrepareFrame();
        OpenBandCardForCellForTest(3);
        EnsureCard(3).Pinned = true;

        _host.Commands.SetTool(Tool.PixelEraser);
        SelectBandCellForTest(6);
        PrepareFrame();
        OpenBandCardForCellForTest(6);

        var pen = EnsureCard(3);
        pen.HasCustomPos = true;
        pen.Pos = new Vector2(80f, 80f);
        BandCardSession.SetPos(3, pen.Pos);
        var er = EnsureCard(6);
        er.HasCustomPos = true;
        er.Pos = new Vector2(480f, 80f);
        BandCardSession.SetPos(6, er.Pos);
        PrepareFrame();
    }

    // ---- 自检 / 出图出口 -----------------------------------------------------

    internal void OpenBandCardForTest() => OpenBandCard();
    internal void OpenCardPickerForTest(int slot) { OpenBandCard(); OpenPenColorPicker(slot); }
    internal void CloseCardOverlaysForTest()
    {
        ClosePenColorPicker();
        CloseTextFontMenu();
        CloseAllBandCards();
    }
    internal bool CardOpenForTest => CardState(ActiveBandCell)?.Open == true;
    internal bool CardOpenForCellForTest(int cell) => CardState(cell)?.Open == true;
    internal bool CardPinnedForCellForTest(int cell) => CardState(cell)?.Pinned == true;
    internal bool AnyCardOpenForTest => CardAnyOpen;
    internal bool CardsHiddenForTest => CardsHidden;
    internal RectF CardRectForCellForTest(int cell)
    {
        int saved = _cardCtx;
        _cardCtx = cell;
        var r = CardRect();
        _cardCtx = saved;
        return r;
    }
    internal void OpenBandCardForCellForTest(int cell) => OpenBandCard(cell);
    internal void ClearCardSessionForTest() => BandCardSession.Clear();
    internal bool CardPinnedForTest => CardState(ActiveBandCell)?.Pinned == true;
    internal RectF CardRectForTest => CardRect();
    internal int CardHitForTest(float x, float y) => CardHit(x, y);
    internal RectF CardSwatchRectForTest(int i) => CardSwatchRect(i);
    internal int CardSwatchCountForTest => CardSwatchCount;
    internal RectF CardBtnRectForTest(int which) => CardBtnRect(which);
    internal RectF CardDashRectForTest(int i) => CardDashRect(i);
    internal RectF CardEraserSegRectForTest(int i) => CardEraserSegRect(i);
    internal RectF CardEraserSizeRectForTest(int i) => CardEraserSizeRect(i);
    internal RectF CardSelectModeRectForTest(int i) => CardSelectModeRect(i);
    internal RectF CardSelectActionRectForTest(int i) => CardSelectActionRect(i);
    internal RectF CardCaptureSegRectForTest(int i) => CardCaptureSegRect(i);
    internal RectF CardWidthRowRectForTest => CardWidthRowRect();
    internal RectF CardWidthPresetRectForTest(int i) => CardWidthPresetRect(i);
    internal RectF CardPenFineToggleRectForTest => CardPenFineToggleRect();
    internal RectF CardPenFineRowRectForTest(int i) => CardPenFineRowRect(i);
    internal RectF CardPenFineTrackRectForTest(int i) => CardPenFineTrackRect(i);
    internal RectF CardPenFineCapsuleRectForTest(int i) => CardPenFineCapsuleRect(i);
    internal float CardWidthPresetValueForTest(int i) => CardWidthPresetValue(i);
    internal int CardWidthPresetActiveForTest => CardWidthPresetActive(_host.State);
    internal RectF CardTitleRectForTest => CardTitleRect();
    internal void CardResetForTest()
    {
        _cards.Clear();
        _cardZ = 0;
        _cardCtx = -1;
        _cardDragCell = -1;
        _cardHover = -1;
        _cardHoverCell = -1;
        _cardDragging = false;
        _cardToolChangeFromCard = false;
        _penAssistHelpTapped = false;
        _penFine.Open = false;
        _penFine.Drag = 0;
        _cardsHiddenLast = false;
        ClosePenColorPicker();
        CloseTextFontMenu();
        BandCardSession.Clear();
    }

    // ---- 画笔属性卡三态（自由/停顿成型/智能笔）＋ ⓘ 帮助气泡 ＋ 主条 ✦ 角标 ---------------

    private const float PenAssistRowH = 34f;
    private const float PenAssistSegGap = 3f;
    private const float PenAssistHelpHit = 28f;
    private const float PenAssistHelpGap = 5f;
    private const float PenAssistHelpDia = 20f;
    private const float PenAssistShapeSize = 11.5f;
    private const float PenAssistNoteSize = 10.5f;
    private const float PenAssistBubblePadX = 12f;
    private const float PenAssistBubblePadY = 9f;
    private const float PenAssistLineH = 16f;
    private const float PenAssistNoteH = 14f;
    private const float PenAssistBubbleMaxTextW = 320f;
    private const float PenAssistBubbleMinW = 180f;

    private static readonly string[] PenAssistLabels = { "自由", "停顿成型", "智能笔" };
    private const string PenAssistGeometryLine =
        "几何：直线 · 箭头 · 折线(直角) · 圆 · 椭圆 · 扇形 · 三角形 · 矩形 · 梯形 · 菱形 · 平行四边形";
    private const string PenAssistCurveLine =
        "曲线：抛物线 · 双曲线(双笔) · 正弦 · 余弦 · 正弦波";
    private const string PenAssistNoteLine = "停顿成型：画完停 0.4 秒成型；智能笔：抬笔即成型";

    private float _penAssistWrapMaxW = -1f;
    private string[] _penAssistShapeWrap = Array.Empty<string>();
    private string[] _penAssistNoteWrap = Array.Empty<string>();

    /// <summary>触屏/鼠标轻点 ⓘ 后气泡保持显示（点其他位置 / 关闭卡片即清）。</summary>
    private bool _penAssistHelpTapped;

    private RectF CardPenAssistRowRect()
    {
        var c = CardRect();
        float y = CardDashRect(0).MaxY + 4f;
        return new RectF
        {
            MinX = c.MinX + Tokens.CardPadX, MinY = y,
            MaxX = c.MaxX - Tokens.CardPadX, MaxY = y + PenAssistRowH,
        };
    }

    private RectF CardPenAssistHelpRect()
    {
        var row = CardPenAssistRowRect();
        float cy = (row.MinY + row.MaxY) * 0.5f;
        return new RectF
        {
            MinX = row.MaxX - PenAssistHelpHit, MinY = cy - PenAssistHelpHit * 0.5f,
            MaxX = row.MaxX, MaxY = cy + PenAssistHelpHit * 0.5f,
        };
    }

    private RectF CardPenAssistSegRect(int i)
    {
        var row = CardPenAssistRowRect();
        var help = CardPenAssistHelpRect();
        float barRight = help.MinX - PenAssistHelpGap;
        float w = (barRight - row.MinX - PenAssistSegGap * 2f) / 3f;
        float x = row.MinX + i * (w + PenAssistSegGap);
        return new RectF
        {
            MinX = x, MinY = row.MinY + 2f,
            MaxX = x + w, MaxY = row.MaxY - 2f,
        };
    }

    private bool PenAssistHelpVisible()
        => CardCell == 3 && CardState(3)?.Open == true && !CardsHidden
           && (_penAssistHelpTapped || (_cardHoverCell == 3 && _cardHover == CardZonePenAssistHelp));

    private RectF PenAssistWorkRect()
    {
        var card = CardRect();
        // 单屏 / 工作区内的卡：气泡夹进主屏工作区（不压任务栏）；多屏在副屏上的卡：
        // 退回整块逻辑屏幕夹取，避免被拉回主屏。
        bool hasWork = _work.MaxX > _work.MinX && _work.MaxY > _work.MinY
                       && card.MaxX > _work.MinX && card.MinX < _work.MaxX
                       && card.MaxY > _work.MinY && card.MinY < _work.MaxY;
        return hasWork ? _work : _screen;
    }

    private float PenAssistMaxTextWidth()
    {
        var work = PenAssistWorkRect();
        const float margin = 6f;
        float maxW = MathF.Max(PenAssistBubbleMinW, work.MaxX - work.MinX - margin * 2f);
        return MathF.Max(40f, MathF.Min(PenAssistBubbleMaxTextW, maxW - PenAssistBubblePadX * 2f));
    }

    private void EnsurePenAssistWrap(float maxTextW)
    {
        if (_penAssistWrapMaxW >= 0f && MathF.Abs(_penAssistWrapMaxW - maxTextW) < 0.5f) return;
        _penAssistWrapMaxW = maxTextW;
        var shape = new List<string>();
        WrapPenAssistTokens(PenAssistGeometryLine, " · ", maxTextW, PenAssistShapeSize, shape);
        WrapPenAssistTokens(PenAssistCurveLine, " · ", maxTextW, PenAssistShapeSize, shape);
        var note = new List<string>();
        WrapPenAssistTokens(PenAssistNoteLine, "；", maxTextW, PenAssistNoteSize, note);
        _penAssistShapeWrap = shape.ToArray();
        _penAssistNoteWrap = note.ToArray();
    }

    /// <summary>按分隔符贪心折行；单段仍超宽时按字符再折，保证气泡不截断、不溢出。</summary>
    private void WrapPenAssistTokens(string text, string delimiter, float maxW, float size, List<string> dst)
    {
        if (string.IsNullOrEmpty(text)) return;
        var tokens = text.Split(delimiter);
        string current = string.Empty;
        for (int i = 0; i < tokens.Length; i++)
        {
            string piece = i < tokens.Length - 1 ? tokens[i] + delimiter : tokens[i];
            if (current.Length == 0)
            {
                current = piece;
                continue;
            }
            string candidate = current + piece;
            if (_widgets != null && _widgets.Measure(candidate.TrimEnd(), size) <= maxW)
            {
                current = candidate;
                continue;
            }
            AddPenAssistLine(dst, current, maxW, size);
            current = piece;
        }
        if (current.Length > 0) AddPenAssistLine(dst, current, maxW, size);
    }

    private void AddPenAssistLine(List<string> dst, string line, float maxW, float size)
    {
        line = line.TrimEnd();
        if (line.Length == 0) return;
        if (_widgets == null || _widgets.Measure(line, size) <= maxW)
        {
            dst.Add(line);
            return;
        }
        var sb = new StringBuilder();
        for (int i = 0; i < line.Length; i++)
        {
            string candidate = sb.ToString() + line[i];
            if (sb.Length > 0 && _widgets.Measure(candidate, size) > maxW)
            {
                dst.Add(sb.ToString().TrimEnd());
                sb.Clear();
                if (char.IsWhiteSpace(line[i])) continue;
            }
            sb.Append(line[i]);
        }
        if (sb.Length > 0)
        {
            string tail = sb.ToString().TrimEnd();
            if (tail.Length > 0) dst.Add(tail);
        }
    }

    private RectF PenAssistHelpBubbleRect()
    {
        if (!PenAssistHelpVisible() || _widgets == null) return RectF.Empty;
        EnsurePenAssistWrap(PenAssistMaxTextWidth());

        float maxLine = 0f;
        for (int i = 0; i < _penAssistShapeWrap.Length; i++)
            maxLine = MathF.Max(maxLine, _widgets.Measure(_penAssistShapeWrap[i], PenAssistShapeSize));
        for (int i = 0; i < _penAssistNoteWrap.Length; i++)
            maxLine = MathF.Max(maxLine, _widgets.Measure(_penAssistNoteWrap[i], PenAssistNoteSize));

        var card = CardRect();
        var help = CardPenAssistHelpRect();
        var work = PenAssistWorkRect();
        float workMinX = work.MinX;
        float workMinY = work.MinY;
        float workMaxX = work.MaxX;
        float workMaxY = work.MaxY;
        const float margin = 6f;
        float maxW = MathF.Max(PenAssistBubbleMinW, workMaxX - workMinX - margin * 2f);
        float w = MathF.Min(MathF.Max(PenAssistBubbleMinW, maxLine + PenAssistBubblePadX * 2f), maxW);
        float h = PenAssistBubblePadY * 2f
                  + PenAssistLineH * _penAssistShapeWrap.Length
                  + 5f + PenAssistNoteH * _penAssistNoteWrap.Length;

        float x = card.MaxX + 8f;
        if (x + w > workMaxX - margin) x = card.MinX - 8f - w;
        float xLo = workMinX + margin;
        float xHi = MathF.Max(xLo, workMaxX - margin - w);
        x = Math.Clamp(x, xLo, xHi);

        float y = (help.MinY + help.MaxY) * 0.5f - h * 0.5f;
        float yLo = workMinY + margin;
        float yHi = MathF.Max(yLo, workMaxY - margin - h);
        y = Math.Clamp(y, yLo, yHi);

        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    private void DrawPenAssistRow(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        if (_widgets == null) return;
        for (int i = 0; i < 3; i++)
        {
            var r = CardPenAssistSegRect(i);
            bool active = (int)st.PenAssistMode == i;
            if (active)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f),
                    Brush(ctx, new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B,
                                          _dark ? 0.28f : 0.14f)));
            else if (CardHovered(CardZonePenAssistBase + i))
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f),
                    Brush(ctx, HoverCol));

            var fg = active ? Tokens.Accent : ink;
            _widgets.Text(ctx, PenAssistLabels[i], r, 12f, Brush(ctx, fg));
        }

        var hr = CardPenAssistHelpRect();
        var c = new Vector2((hr.MinX + hr.MaxX) * 0.5f, (hr.MinY + hr.MaxY) * 0.5f);
        float rad = PenAssistHelpDia * 0.5f;
        bool hot = CardHovered(CardZonePenAssistHelp) || _penAssistHelpTapped;
        if (hot)
            ctx.FillEllipse(new Ellipse(c, rad + 3f, rad + 3f),
                            Brush(ctx, new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B,
                                                  _dark ? 0.24f : 0.12f)));

        var fgHelp = hot ? Tokens.Accent : new Color4(ink.R, ink.G, ink.B, 0.62f);
        var br = Brush(ctx, fgHelp);
        ctx.DrawEllipse(new Ellipse(c, rad, rad), br, 1.4f);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X, c.Y - 4.2f), 1.15f, 1.15f), br);
        ctx.DrawLine(new Vector2(c.X, c.Y - 1.2f), new Vector2(c.X, c.Y + 4.2f), br, 1.6f);
    }

    private void DrawPenAssistHelpBubble(ID2D1DeviceContext ctx, in Color4 ink)
    {
        if (!PenAssistHelpVisible() || _widgets == null) return;
        var box = PenAssistHelpBubbleRect();
        if (box.IsEmpty) return;
        EnsurePenAssistWrap(PenAssistMaxTextWidth());
        DrawCard(ctx, box, 10f);
        float y = box.MinY + PenAssistBubblePadY;
        for (int i = 0; i < _penAssistShapeWrap.Length; i++)
        {
            var r = new RectF
            {
                MinX = box.MinX + PenAssistBubblePadX, MinY = y,
                MaxX = box.MaxX - PenAssistBubblePadX, MaxY = y + PenAssistLineH,
            };
            _widgets.TextLeftMiddle(ctx, _penAssistShapeWrap[i], r, PenAssistShapeSize, Brush(ctx, ink));
            y += PenAssistLineH;
        }
        y += 5f;
        for (int i = 0; i < _penAssistNoteWrap.Length; i++)
        {
            var r = new RectF
            {
                MinX = box.MinX + PenAssistBubblePadX, MinY = y,
                MaxX = box.MaxX - PenAssistBubblePadX, MaxY = y + PenAssistNoteH,
            };
            _widgets.TextLeftMiddle(ctx, _penAssistNoteWrap[i], r, PenAssistNoteSize, Brush(ctx, MutedCol));
            y += PenAssistNoteH;
        }
    }

    /// <summary>主条画笔格左上角 ✦ 角标：纯矢量路径、任意 DPI 锐利（约 8.8dp）。</summary>
    private void DrawPenSmartStar(ID2D1DeviceContext ctx, RectF r, float size, bool active)
    {
        float ix = (r.MinX + r.MaxX) * 0.5f - size * 0.5f;
        float iy = (r.MinY + r.MaxY) * 0.5f - size * 0.5f;
        // 画笔从左下斜向右上，右上角是笔尾；角标放到左上空白角，与笔杆保持清晰留白。
        var c = new Vector2(ix + 4.4f / 24f * size, iy + 4.4f / 24f * size);
        // 选中态格子底是主题蓝，用反白强调色保证星标清晰；未选中态用亮蓝强调色。
        IconAtlas.DrawSmartStar(ctx, c, 4.4f, Brush(ctx, active ? Tokens.AccentInk : Tokens.Accent));
    }
}
