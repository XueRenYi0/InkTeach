// [职责] 属性卡片的命中分区 + 每张卡独立状态（开/锁/位置/Z）。
// [测试] --cardtest / --cardstacktest

using System.Collections.Generic;
using System.Numerics;
using InkEngine;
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
        _cardsHiddenLast = false;
        ClosePenColorPicker();
        CloseTextFontMenu();
        BandCardSession.Clear();
    }
}
