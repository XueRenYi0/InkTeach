// [职责] 属性卡片（2026-12-09）：从主条工具格第二次点击弹出的独立浮层，
//        替代"贴着主条的上带"。已接入：笔 / 荧光笔 / 激光 / 橡皮 / 文本。
// [测试] --cardtest / --cardstacktest（零输入）、--panelshow --card/--stack（出图）

using System;
using System.Collections.Generic;
using System.Numerics;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkUi;

public sealed partial class FullUi
{
    // 属性卡片（2026-12-09）：从主条工具格第二次点击弹出的独立浮层，替代"贴着主条的上带"。
    // 已接入：笔 / 荧光笔 / 激光 / 橡皮 / 文本 / 选择 / 截屏；白板属性在 PptBar ☰ 里。
    // 布局（宽 240）：标题栏 44 ＋ 内容行（48/96/104）＋ 上下内边距 16。
    //
    // 主题复用 Tokens：底 PopoverPanel*、边 Border*、投影 Shadow*、强调 Accent、圆角 CardRadius(12)。

    // ---- 状态 ---------------------------------------------------------------
    //
    // 2026-12-11：从"全界面一张卡"改成"每张卡自己一套状态"。
    // 参考 Ink Canvas Ultra：图钉只锁自己那张面板，不被换工具/点画布自动收起；
    // 但用户要求位置只记本次运行，重启复位，所以这里不写 settings.json。

    private readonly Dictionary<int, BandCardState> _cards = new();
    /// <summary>当前正在绘制/命中的卡片格；-1 = 用 CardCell（单卡兼容路径）。</summary>
    private int _cardCtx = -1;
    /// <summary>拖动中的卡片格；-1 = 没在拖。</summary>
    private int _cardDragCell = -1;
    private Vector2 _cardDragPointerFrom;
    private Vector2 _cardDragPosFrom;
    private bool _cardDragging;
    private int _cardHover = -1;
    private int _cardHoverCell = -1;
    /// <summary>这一下工具变化是卡片内部控件触发的（如橡皮的像素/整笔段）：不要因为"换了工具"把卡片关掉。</summary>
    private bool _cardToolChangeFromCard;
    /// <summary>叠放序号；点谁谁最大。</summary>
    private long _cardZ;
    /// <summary>上一帧"卡片应该隐藏"的状态，用来在进入隐藏时清掉临时卡。</summary>
    private bool _cardsHiddenLast;
    /// <summary>
    /// 触发卡片的那一格左边缘相对 `Anchor().X` 的偏移（缓存）。`CardRect()` 一帧要问十几次，
    /// 每次 `VisibleCells()` 都会新建数组；档位 / 钉住 / 展台模式 / 当前格变了才重算。
    /// </summary>
    private int _cardCellKey = int.MinValue;
    private float _cardCellOffXFromAnchor = float.NaN;   // NaN = 那一格不在当前档位

    /// <summary>这一格用属性卡片吗。**笔 / 荧光笔 / 激光 / 橡皮 / 文本 / 选择 / 截屏**。
    /// 文本编辑时也保持卡片格（旧色带不再张开；输入态只留光标）。</summary>
    private bool UsesCard(int cell) => cell is 3 or 4 or 5 or 6 or 7 or 8 or 9;

    /// <summary>这张卡片带图钉吗：持续属性工具（笔/荧光笔/激光/文本）可锁；橡皮/选择/截屏不锁。</summary>
    private bool CardHasPin => CardCell is 3 or 4 or 5 or 7;

    /// <summary>这张卡片有标题栏吗（拖动把手 + 按钮）；橡皮 / 选择 / 截屏是**无标题的紧凑浮层**。</summary>
    private bool CardHasTitle => CardCell is 3 or 4 or 5 or 7;

    // 每张卡自己的状态 / 开关辅助方法在 FullUi.BandCard.Hit.cs
    //（主文件保持 <800 行，结构门禁要求）。

    /// <summary>内容起点：有标题栏时在标题下面，无标题时从卡片上内边距开始。</summary>
    private float CardContentTop => CardHasTitle
        ? CardTitleRect().MaxY
        : CardRect().MinY + Tokens.CardPadY;

    // ---- 命中码（避开 _hover 已有的 100+/200+/300+ 段）------------------------

    private const int CardZoneTitle   = 400;   // 标题栏空白：拖动
    // 两个按钮**从右往左**编号：0 = 最右。Windows 惯例是"关闭永远在最右"。
    private const int CardZoneClose   = 401;
    private const int CardZonePin     = 402;
    private const int CardZoneWidthBase = 404;    // 404 .. 408（5 个粗细档）
    private const int CardZonePenBase   = 410;    // 410 .. 413（4 支笔槽）
    private const int CardZoneSwatchBase = 420;   // 420 .. 427（8 个色位）
    private const int CardZoneDashBase   = 440;   // 440 .. 442（实/虚/点）
    private const int CardZoneEraserSegBase = 460; // 460 .. 461（像素 / 整笔）
    private const int CardZoneSelectModeBase = 470; // 470 .. 471（矩形 / 套索）
    private const int CardZoneSelectActionBase = 480; // 480 .. 482（全选 / 复制 / 粘贴）
    private const int CardZoneCaptureSegBase = 490; // 490 .. 492（截图 / 隐窗截图 / 全屏截图）
    private const int CardZonePenAssistBase = 500; // 500 .. 502（自由 / 停顿成型 / 智能笔）
    private const int CardZonePenAssistHelp = 503; // ⓘ 帮助图标

    // ---- 尺寸 ---------------------------------------------------------------

    private static float CardW => Tokens.CardW;
    /// <summary>笔的卡片总高：标题 44 ＋ 两行色片 104 ＋ 粗细 48 ＋ 线型 48 ＋ 画笔模式 34 ＋ 上下内边距 16。</summary>
    private static float CardHForPen =>
        Tokens.CardTitleH + Tokens.CardPadY * 2f
        + Tokens.CardSwatch * 2f + Tokens.CardSwatchGap
        + Tokens.CardRowH * 2f + PenAssistRowH;

    private float CardH() => CardCell switch
    {
        // 画笔：基础高 294；展开精调区时在内部粗细行下方多 88（旧用户默认收起外观 100% 不变）
        3 => CardHForPen + (_penFine.Open ? PenFineH : 0f),
        // 橡皮：无标题栏，只有一行
        6 => Tokens.CardPadY * 2f + Tokens.CardRowH,
        // 截屏：无标题栏，一行（截图 / 隐窗截图 / 全屏截图）
        9 => Tokens.CardPadY * 2f + Tokens.CardRowH,
        // 选择：无标题栏，模式一行 + 动作一行（中间 4 的缝）
        8 => Tokens.CardPadY * 2f + Tokens.CardRowH * 2f + 4f,
        // 激光：8 色两行 + 一行粗细，没有第三行
        5 => Tokens.CardTitleH + Tokens.CardPadY * 2f
             + Tokens.CardSwatch * 2f + Tokens.CardSwatchGap
             + Tokens.CardRowH,
        // 文本：8 色两行 + 一行字号（和激光同高）
        7 => Tokens.CardTitleH + Tokens.CardPadY * 2f
             + Tokens.CardSwatch * 2f + Tokens.CardSwatchGap
             + Tokens.CardRowH,
        // 荧光笔：8 色两行 + 粗细 + 浓度（没有底部画笔模式行）
        4 => Tokens.CardTitleH + Tokens.CardPadY * 2f
             + Tokens.CardSwatch * 2f + Tokens.CardSwatchGap
             + Tokens.CardRowH * 2f,
        _ => CardHForPen,
    };

    // ---- 布局 ---------------------------------------------------------------

    /// <summary>
    /// 卡片矩形。
    ///
    /// 默认位置 = **贴主条外侧**（和上带同一侧：主条在屏幕下半就往上长），
    /// 横向**和触发卡片的那一格的左边缘对齐**（下拉菜单的惯例：菜单从按钮左边长出来），
    /// 不再居中于整条主条——长条时居中会让卡片离工具很远，看起来像两块不相干的东西。
    /// 那一格不在当前档位（自定义把它取掉了）时退回主条居中。
    /// 右侧放不下就翻到"和格右边缘对齐"向左铺（菜单的标准翻转规则）。
    /// 拖动过就按偏移固定；最后一律**夹进屏幕**——主条贴边时卡片不能跑到屏幕外。
    /// </summary>
    private RectF CardRect()
    {
        var bar = BarRect();
        float w = CardW, h = CardH();
        var state = CardState(CardCell);

        float x, y;
        if (state != null && state.HasCustomPos)
        {
            // 拖过的卡：**绝对屏幕坐标**。工具栏被拖走也不跟随（用户 2026-12-11 定）。
            x = state.Pos.X;
            y = state.Pos.Y;
        }
        else
        {
            EnsureBarPlan();
            if (_barPlan.IsVertical)
            {
                int cpos = PosOf(CardCell);
                float triggerY = cpos >= 0 ? CellRect(cpos).MinY : bar.MinY;
                bool leftHalf = (bar.MinX + bar.MaxX) * 0.5f < (_screen.MinX + _screen.MaxX) * 0.5f;
                x = leftHalf ? bar.MaxX + Tokens.CardGap : bar.MinX - Tokens.CardGap - w;
                y = triggerY;
            }
            else
            {
                // 没拖过：锚到触发格。偏移按"当前显示顺序"算，只在档位 / 钉住 / 展台模式 / 当前格变化时重算；
                // 面板拖动、贴边、展开动画只改 Anchor，不动这个相对偏移。
                float cellOff = CardCellOffXFromAnchor();
                if (!float.IsNaN(cellOff))
                {
                    float left = Anchor().X + cellOff;
                    x = left;
                    // 右边放不下：翻成"右边缘对齐"向左铺（和 Windows 下拉菜单同一条规则）
                    if (x + w > _screen.MaxX - 4f) x = left + Tokens.Button - w;
                }
                else
                {
                    x = (bar.MinX + bar.MaxX) * 0.5f - w * 0.5f;
                }
                // 贴**主条外沿**：普通工具没有上带，卡片落在 56px 药丸上方（留 8px 缝）。
                var band = BandRect();
                y = BandAbove() ? band.MinY - Tokens.CardGap - h
                                : band.MaxY + Tokens.CardGap;
            }

            if (SecondaryPanelVisible())
            {
                var sec = SecondaryPanelRect();
                if (!sec.IsEmpty)
                {
                    bool fromSec = TrySecondaryTileRectForCell(CardCell, out var secTile);
                    bool overlaps = x < sec.MaxX && sec.MinX < x + w && y < sec.MaxY && sec.MinY < y + h;
                    if (fromSec || overlaps)
                    {
                        switch (SecondaryExpandSideCode())
                        {
                            case 0:
                                y = sec.MinY - Tokens.CardGap - h;
                                if (fromSec) x = secTile.MinX;
                                break;
                            case 1:
                                y = sec.MaxY + Tokens.CardGap;
                                if (fromSec) x = secTile.MinX;
                                break;
                            case 2:
                                x = sec.MinX - Tokens.CardGap - w;
                                if (fromSec) y = secTile.MinY;
                                break;
                            default:
                                x = sec.MaxX + Tokens.CardGap;
                                if (fromSec) y = secTile.MinY;
                                break;
                        }
                    }
                }
            }
        }

        // 夹进屏幕（真是屏幕、不是工作区：卡片可以盖任务栏，但绝不能出屏）
        float lo = _screen.MinX + 4f, hi = _screen.MaxX - w - 4f;
        if (hi < lo) hi = lo;
        x = Math.Clamp(x, lo, hi);
        lo = _screen.MinY + 4f; hi = _screen.MaxY - h - 4f;
        if (hi < lo) hi = lo;
        y = Math.Clamp(y, lo, hi);

        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    /// <summary>触发格左边缘相对 `Anchor().X` 的偏移；那一格不在当前档位 = NaN。缓存见字段注释。</summary>
    private float CardCellOffXFromAnchor()
    {
        int key = (int)_profile + 1;
        key = key * 397 ^ (IsDocCamMode ? 0x5BD1E995 : 0x1F123BB5);
        for (int i = 0; i < _pinned.Length; i++) key = key * 31 + (_pinned[i] ? 1 : 0);
        key = key * 397 ^ (CardCell * 7919 + 17);
        if (key == _cardCellKey) return _cardCellOffXFromAnchor;

        _cardCellKey = key;
        int pos = PosOf(CardCell);
        _cardCellOffXFromAnchor = pos >= 0 ? CellRect(pos).MinX - Anchor().X : float.NaN;
        return _cardCellOffXFromAnchor;
    }

    private RectF CardTitleRect()
    {
        var c = CardRect();
        return new RectF { MinX = c.MinX, MinY = c.MinY, MaxX = c.MaxX, MaxY = c.MinY + Tokens.CardTitleH };
    }

    /// <summary>标题栏右侧的按钮（0 = 关闭、1 = 图钉），从右往左排。</summary>
    private RectF CardBtnRect(int which)
    {
        var t = CardTitleRect();
        float cy = (t.MinY + t.MaxY) * 0.5f;
        float bx = t.MaxX - Tokens.CardPadX - Tokens.CardBtn;
        for (int i = 0; i < which; i++) bx -= Tokens.CardBtn + Tokens.CardBtnGap;
        return new RectF
        {
            MinX = bx, MinY = cy - Tokens.CardBtn * 0.5f,
            MaxX = bx + Tokens.CardBtn, MaxY = cy + Tokens.CardBtn * 0.5f,
        };
    }

    /// <summary>色片格：4 列 × 2 行。</summary>
    private RectF CardSwatchRect(int i)
    {
        var c = CardRect();
        const int cols = 4;
        int col = i % cols, row = i / cols;
        float x = c.MinX + Tokens.CardPadX + col * (Tokens.CardSwatch + Tokens.CardSwatchGap);
        float y = c.MinY + Tokens.CardTitleH + Tokens.CardPadY
                  + row * (Tokens.CardSwatch + Tokens.CardSwatchGap);
        return new RectF
        {
            MinX = x, MinY = y,
            MaxX = x + Tokens.CardSwatch, MaxY = y + Tokens.CardSwatch,
        };
    }

    /// <summary>粗细行：5 个由细到粗的圆点（点选，不是拖动）。</summary>
    private RectF CardWidthRowRect()
    {
        var c = CardRect();
        float y = c.MinY + Tokens.CardTitleH + Tokens.CardPadY
                  + Tokens.CardSwatch * 2f + Tokens.CardSwatchGap;
        return new RectF
        {
            MinX = c.MinX + Tokens.CardPadX,
            MinY = y,
            MaxX = c.MaxX - Tokens.CardPadX,
            MaxY = y + Tokens.CardRowH,
        };
    }

    /// <summary>第 i 个粗细档的命中格（5 等分，缝 4）。橡皮卡片用自己的一行（见 Eraser 分部）。</summary>
    private RectF CardSizePresetRect(int i) => CardCell == 6
        ? CardEraserSizeRect(i)
        : CardWidthPresetRect(i);

    /// <summary>第 i 个粗细档的命中格（5 等分，缝 4）。</summary>
    private RectF CardWidthPresetRect(int i)
    {
        var row = CardWidthRowRect();
        const int n = Tokens.CardWidthCount;
        const float gap = 4f;
        // 画笔卡片：粗细行最右留一颗 ▾/▴ 展开收起按钮，5 个圆点仍保留（只让出右侧按钮位）。
        float right = CardCell == 3 ? CardPenFineToggleRect().MinX - 4f : row.MaxX;
        float w = (right - row.MinX - gap * (n - 1)) / n;
        float x = row.MinX + i * (w + gap);
        return new RectF { MinX = x, MinY = row.MinY, MaxX = x + w, MaxY = row.MaxY };
    }

    /// <summary>
    /// 第 i 个粗细档的实际值。取引擎全档表上的 5 个代表值（10% / 25% / 50% / 75% / 100%）：
    /// 笔 = 3/6/11/15/20，荧光笔 = 16/28/48/68/88，默认值都在里面。
    /// 热键仍可到全档；卡片只给最常用的 5 档。
    /// </summary>
    private float CardWidthPresetValue(int i) => CardWidthPresetValue(i, _host.State);

    /// <summary>这张卡片对应的工具（锁定卡片在其他工具下也要按自己的工具取档表/状态）。</summary>
    private Tool CardTool(in UiState st) => CardCell switch
    {
        3 => Tool.Pen,
        4 => Tool.Highlighter,
        5 => Tool.Laser,
        6 => st.Tool is Tool.Eraser or Tool.PixelEraser ? st.Tool : Tool.Eraser,
        7 => Tool.Text,
        _ => st.Tool,
    };

    /// <summary>这张卡片自己的当前粗细/字号（不读当前工具的 st.Width）。</summary>
    private float CardCurrentWidth(in UiState st) => CardCell switch
    {
        3 => st.PenWidth,
        4 => st.HighlighterWidth,
        5 => st.LaserWidth,
        7 => st.TextFontSize,
        _ => st.Width,
    };

    /// <summary>这张卡片自己的底色（不读当前工具的 st.PaletteBase）。</summary>
    private Color4 CardBaseColor(in UiState st) => CardCell switch
    {
        3 => st.PenColor.A > 0f ? st.PenColor : st.PaletteBase,
        4 => new Color4(st.HighlighterColor.R, st.HighlighterColor.G, st.HighlighterColor.B, 1f),
        5 => st.LaserColor,
        7 => st.TextColor,
        _ => st.PaletteBase,
    };

    private float CardWidthPresetValue(int i, in UiState st)
    {
        if (CardCell == 7) return CardTextFontSizes[i];
        var all = WidthGrades(CardTool(st));
        int idx = (int)MathF.Round((all.Length - 1) * CardWidthFractions[i]);
        return all[Math.Clamp(idx, 0, all.Length - 1)];
    }

    /// <summary>
    /// 文本卡片的 5 档字号。引擎给的是 10/14/18/24/48/64 六档：
    /// 卡片取前 5 档（默认 18 正好在中间），64 仍可在编辑框打开后的旧字号菜单里选。
    /// </summary>
    private static readonly float[] CardTextFontSizes = { 10f, 14f, 18f, 24f, 48f };

    private static readonly float[] CardWidthFractions = { 0.10f, 0.25f, 0.50f, 0.75f, 1.00f };

    /// <summary>当前宽度离哪一档最近（热键设了 7px 时，高亮就落在 6 或 11 上，读数仍显示真实的 7）。</summary>
    private int CardWidthPresetActive(in UiState st)
    {
        int best = 0;
        float bestD = float.MaxValue;
        float cur = CardCurrentWidth(st);
        for (int i = 0; i < Tokens.CardWidthCount; i++)
        {
            float d = MathF.Abs(cur - CardWidthPresetValue(i, st));
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    /// <summary>线型三格（实/虚/点）。</summary>
    private RectF CardDashRect(int i)
    {
        var c = CardRect();
        var s = CardWidthRowRect();
        // 画笔精调区展开时，线型行与底部画笔模式行整体下移（不重叠）。
        float y = s.MaxY + (CardCell == 3 && _penFine.Open ? PenFineH : 0f);
        float inner = c.MaxX - c.MinX - Tokens.CardPadX * 2f;
        float gap = 6f;
        float w = (inner - gap * 2f) / 3f;
        float x = c.MinX + Tokens.CardPadX + i * (w + gap);
        return new RectF { MinX = x, MinY = y + 4f, MaxX = x + w, MaxY = y + Tokens.CardRowH - 4f };
    }

    // ---- 命中（实现在 FullUi.BandCard.Hit.cs）--------------------------------

    /// <summary>卡片色片命中：返回 0..7，-1 = 不在色片格上。取色板打开时要认它。</summary>
    private int CardSwatchHit(float x, float y)
    {
        if (CardState(CardCell)?.Open != true) return -1;
        for (int i = 0; i < CardSwatchCount; i++)
            if (CardSwatchRect(i).Contains(x, y)) return i;
        return -1;
    }

    /// <summary>笔有 8 个色位（引擎 <c>PenSwatchColors</c> 的长度；写死 8 会在改色位数量时静默错位）。</summary>
    private int PenSwatchCountForCard => _host?.State.PenSwatchColors?.Length ?? 8;

    /// <summary>当前卡片显示几个色片：笔 8、荧光笔 8、文本 8；橡皮 / 选择 / 截屏 0。</summary>
    private int CardSwatchCount => CardCell switch
    {
        4 => _host?.State.HighlighterSwatchColors?.Length ?? 8,
        5 => _host?.State.LaserSwatchColors?.Length ?? 8,
        6 or 8 or 9 => 0,
        7 => _host?.State.TextSwatchColors?.Length ?? 8,
        _ => PenSwatchCountForCard,
    };

    // 开关 / 测试出口在 FullUi.BandCard.Hit.cs / FullUi.BandCard.Test.cs。

    /// <summary>当前工具格（分部文件用它，避免 `_bandCell` 被多个文件直接读）。</summary>
    private int ActiveBandCell => _bandCell;

    /// <summary>当前卡片对应哪一格（分部文件用它，避免 `CardCell` 被多个文件直接读）。</summary>
    private int CardCell => _cardCtx >= 0 ? _cardCtx : _bandCell;
    private bool CardOpenNow => CardState(CardCell)?.Open == true;

    /// <summary>悬停是不是某一段/某一格（分部文件用它，避免 `_cardHover` 被多个文件直接读）。</summary>
    private bool CardHovered(int zone) => _cardHoverCell == CardCell && _cardHover == zone;

    // ---- 输入 ---------------------------------------------------------------

    /// <summary>
    /// 卡片的按下。返回 true = 这一下被卡片吃掉。
    ///
    /// **必须排在色带/工具格之前**：卡片是浮层，压在画布和主条上方。
    /// </summary>
    private bool CardPointerDown(float x, float y, bool touchLike)
    {
        if (CardsHidden || !CardAnyOpen) return false;

        // 从最上面那张开始找：叠着的卡只有最上面那张先接。
        foreach (var s in OpenCardsByZ(desc: true))
        {
            _cardCtx = s.Cell;
            int hit = CardHit(x, y);
            bool inside = hit >= 0 || CardRect().Contains(x, y);
            if (!inside) continue;

            if (hit != CardZonePenAssistHelp && _penAssistHelpTapped)
            {
                _penAssistHelpTapped = false;
                Invalidate();
            }
            BringToFront(s);
            if (hit < 0 || hit == CardZoneTitle) StartCardDrag(s, x, y);
            else CardDownControl(hit, x);
            return true;
        }

        _cardCtx = -1;
        // 触屏轻点卡片外（或点画布）→ 帮助气泡立刻消失；点卡片外**没锁定就关**，并**把这一下还给调用方**。
        if (_penAssistHelpTapped)
        {
            _penAssistHelpTapped = false;
            Invalidate();
        }
        // 点卡片外：**没锁定就关**，并**把这一下还给调用方**（不要吞）——
        // 老师点画布就是要画，不能因为"顺便关了个卡片"就丢掉一笔。
        //
        // ⚠ 点在**面板自己身上**（主条 / 色线）不算"外面"：那里是工具格，
        //   交给下面的逻辑处理（点同一个笔格 = 关卡片，由 Activate 的 toggle 做）。
        bool onToolbar = UnionRect().Contains(x, y)
                         || (SecondaryPanelVisible() && SecondaryPanelRect().Contains(x, y));
        if (!onToolbar) CloseUnpinnedCards();
        return false;
    }

    private void StartCardDrag(BandCardState s, float x, float y)
    {
        _cardCtx = s.Cell;
        var r = CardRect();
        _cardDragging = true;
        _cardDragCell = s.Cell;
        _cardDragPointerFrom = new Vector2(x, y);
        _cardDragPosFrom = new Vector2(r.MinX, r.MinY);
    }

    /// <summary>卡片内控件的按下分派（标题栏拖动由 <see cref="CardPointerDown"/> 自己处理）。</summary>
    private void CardDownControl(int hit, float x)
    {
        // 点锁定卡里的内容控件：先切回这张卡的工具；图钉 / 关闭不切。
        if (hit != CardZonePin && hit != CardZoneClose && CardCell is 3 or 4 or 5 or 7)
            ActivateCardTool();
        if (CardPenFineDown(hit, x)) return;

        if (hit >= CardZoneSwatchBase && hit < CardZoneSwatchBase + CardSwatchCount)
        {
            // 色片：按下即选（和旧上带同一个手感——点一下就该看见结果）
            int slot = hit - CardZoneSwatchBase;
            var st = _host.State;
            if (CardCell == 4)
            {
                if (st.HighlighterSwatchSelected == slot) OpenHighlighterColorPicker(slot);
                else _host.Commands.SelectHighlighterSwatch(slot);
            }
            else if (CardCell == 7)
            {
                // 文本色：已经是这一格 → 再点打开取色板改这一格；否则只选色。
                var texts = st.TextSwatchColors;
                if (texts != null && slot < texts.Length && SameColor(st.TextColor, texts[slot]))
                {
                    _host.Commands.BeginTextColorPick(slot);
                    OpenTextColorPicker(slot);
                }
                else _host.Commands.SelectTextSwatch(slot);
            }
            else if (CardCell == 5)
            {
                // 激光自己的色位（2026-12-11）：再点已选中 = 打开激光取色板。
                if (st.LaserSwatchSelected == slot) OpenLaserColorPicker(slot);
                else _host.Commands.SelectLaserSwatch(slot);
            }
            else if (st.PenSwatchSelected == slot) OpenPenColorPicker(slot);   // 再点已选中 = 取色板
            else _host.Commands.SelectPenSwatch(slot);
            Invalidate();
        }
        else if (hit >= CardZoneSelectModeBase && hit < CardZoneSelectModeBase + 2)
        {
            _host.Commands.SetSelectMode(hit == CardZoneSelectModeBase
                ? SelectMode.Rect : SelectMode.Lasso);
            Invalidate();
        }
        else if (hit >= CardZoneSelectActionBase && hit < CardZoneSelectActionBase + 3)
        {
            int which = hit - CardZoneSelectActionBase;
            if (which == 0) _host.Commands.SelectAll();
            else if (which == 1) _host.Commands.Copy();
            else _host.Commands.Paste();
            Invalidate();
        }
        else if (hit >= CardZoneCaptureSegBase && hit < CardZoneCaptureSegBase + 3)
        {
            int idx = hit - CardZoneCaptureSegBase;
            CloseCardState(CardState(CardCell));
            // 第二段 = 隐窗截图；第三段 = 全屏截图（**连墨迹一起**，不含界面）。
            _host.Commands.SetCaptureHideInk(idx == 1);
            _host.Commands.SetCaptureFullScreen(idx == 2);
            _host.Commands.EnterCapture();
        }
        else if (hit >= CardZoneDashBase && hit < CardZoneDashBase + 3)
        {
            _host.Commands.SetDash((StrokeDash)(hit - CardZoneDashBase));
            Invalidate();
        }
        else if (hit >= CardZonePenAssistBase && hit < CardZonePenAssistBase + 3)
        {
            _host.Commands.SetPenAssistMode((PenAssistMode)(hit - CardZonePenAssistBase));
            SavePrefs();
            Invalidate();
        }
        else if (hit == CardZonePenAssistHelp)
        {
            _penAssistHelpTapped = !_penAssistHelpTapped;
            Invalidate();
        }
        else if (hit >= CardZoneEraserSegBase && hit < CardZoneEraserSegBase + 2)
        {
            var target = hit == CardZoneEraserSegBase ? Tool.PixelEraser : Tool.Eraser;
            // 卡片内部的换工具：状态更新时不要把它当成"用户切走了工具"而关卡片。
            if (_host.State.Tool != target) _cardToolChangeFromCard = true;
            _host.Commands.SetTool(target);
            Invalidate();
        }
        else if (hit >= CardZoneWidthBase && hit < CardZoneWidthBase + Tokens.CardWidthCount)
        {
            // 5 档粗细 / 字号：点一下就换（大屏手指不用瞄滑条）
            if (CardCell == 7) _host.Commands.SetTextFont(CardWidthPresetValue(hit - CardZoneWidthBase));
            else _host.Commands.SetWidth(CardWidthPresetValue(hit - CardZoneWidthBase));
            Invalidate();
        }
        else if (hit >= CardZoneOpacityBase && hit < CardZoneOpacityBase + 5)
        {
            // 荧光笔 5 档浓度：改当前色位的 alpha
            var st = _host.State;
            int slot = st.HighlighterSwatchSelected >= 0 ? st.HighlighterSwatchSelected : 0;
            _host.Commands.SetHighlighterOpacity(slot, hit - CardZoneOpacityBase);
            Invalidate();
        }
        else if (hit >= CardZonePenBase && hit < CardZonePenBase + PenShelfCount)
        {
            ApplyPenPreset(hit - CardZonePenBase);
        }
        else if (hit == CardZonePin)
        {
            var s = EnsureCard(CardCell);
            s.Pinned = !s.Pinned;
            if (s.Pinned) BringToFront(s);
            Invalidate();
        }
        else if (hit == CardZoneClose)
        {
            CloseCardState(CardState(CardCell));
        }
    }

    /// <summary>卡片的移动：拖动标题栏 / 更新悬停。返回 true = 吃掉。</summary>
    private bool CardPointerMove(float x, float y)
    {
        if (CardsHidden || !CardAnyOpen) return false;

        if (CardPenFineMove(x)) return true;

        if (_cardDragging && _cardDragCell >= 0)
        {
            var s = CardState(_cardDragCell);
            if (s == null || !s.Open) { _cardDragging = false; _cardDragCell = -1; return false; }
            _cardCtx = s.Cell;
            float nx = _cardDragPosFrom.X + (x - _cardDragPointerFrom.X);
            float ny = _cardDragPosFrom.Y + (y - _cardDragPointerFrom.Y);
            float w = CardW, h = CardH();
            float minX = _screen.MinX + 4f, maxX = _screen.MaxX - w - 4f;
            float minY = _screen.MinY + 4f, maxY = _screen.MaxY - h - 4f;
            if (maxX < minX) maxX = minX;
            if (maxY < minY) maxY = minY;
            nx = Math.Clamp(nx, minX, maxX);
            ny = Math.Clamp(ny, minY, maxY);
            s.HasCustomPos = true;
            s.Pos = new Vector2(nx, ny);
            BandCardSession.SetPos(s.Cell, s.Pos);
            Invalidate();
            return true;
        }

        foreach (var s in OpenCardsByZ(desc: true))
        {
            _cardCtx = s.Cell;
            int hit = CardHit(x, y);
            if (hit < 0 && !CardRect().Contains(x, y)) continue;
            if (hit != _cardHover || _cardHoverCell != s.Cell)
            {
                _cardHover = hit;
                _cardHoverCell = hit >= 0 ? s.Cell : -1;
                // 卡片上不摆旧色带的悬停提示（提示只会出现在主条/色带上）；
                // 进卡片先把可能还亮着的旧提示收掉。
                if (hit >= 0) HideTip();
                Invalidate();
            }
            // 卡片空白也要吃掉：不然移动经过行距时，下面的主条会以为自己被悬停。
            return true;
        }

        if (_cardHover != -1 || _cardHoverCell != -1)
        {
            _cardHover = -1;
            _cardHoverCell = -1;
            Invalidate();
        }
        return false;
    }

    /// <summary>滚轮落在打开的属性卡片上：精调滑条/读数胶囊上滚 ±1 步，其它卡片内吞掉不漏给画布。</summary>
    private bool CardWheel(float x, float y, int delta)
    {
        if (CardsHidden || !CardAnyOpen || delta == 0) return false;
        int savedCtx = _cardCtx;
        try
        {
            foreach (var s in OpenCardsByZ(desc: true))
            {
                _cardCtx = s.Cell;
                int hit = CardHit(x, y);
                if (hit < 0 && !CardRect().Contains(x, y)) continue;
                PenFineWheelAt(x, y, delta);
                return true;
            }
        }
        finally { _cardCtx = savedCtx; }
        return false;
    }

    private bool CardPointerUp()
    {
        bool wasDragging = _cardDragging;
        _cardDragging = false;
        _cardDragCell = -1;
        bool wasFineDrag = _penFine.Drag != 0;
        _penFine.Drag = 0;
        if (wasDragging || wasFineDrag) Invalidate();
        return false;   // 抬起不吃：让调用方照常收尾
    }

    // ---- 绘制 ---------------------------------------------------------------

    /// <summary>画所有开着的卡片（锁定的即使当前工具不是它也画）。</summary>
    private void DrawBandCards(ID2D1DeviceContext ctx, in UiState st)
    {
        if (CardsHidden) return;
        var cards = OpenCardsByZ(desc: false);
        if (cards.Count == 0) return;

        int savedCtx = _cardCtx;
        int savedHover = _cardHover;
        int savedHoverCell = _cardHoverCell;
        foreach (var s in cards)
        {
            _cardCtx = s.Cell;
            // 只有指针真正停在这张卡上时才亮它的悬停态。
            if (_cardHoverCell != s.Cell) _cardHover = -1;
            DrawBandCard(ctx, st);
        }
        _cardCtx = savedCtx;
        _cardHover = savedHover;
        _cardHoverCell = savedHoverCell;
    }

    /// <summary>画一张卡片（由 <see cref="DrawBandCards"/> 设好 _cardCtx 后调用）。</summary>
    private void DrawBandCard(ID2D1DeviceContext ctx, in UiState st)
    {
        if (CardState(CardCell)?.Open != true) return;

        var c = CardRect();
        // 底比主条更实心：卡片浮在板书上，透出笔迹就糊了（见 Tokens.PopoverPanel* 的注释）
        DrawCard(ctx, c, Tokens.CardRadius, _dark ? Tokens.PopoverPanelDark : Tokens.PopoverPanelLight);

        var ink = InkCol;
        if (CardHasTitle) DrawBandCardHeader(ctx, st, ink);
        if (CardCell == 6)
        {
            DrawEraserRow(ctx, st, ink);
            return;
        }
        if (CardCell == 8)
        {
            DrawSelectRows(ctx, st, ink);
            return;
        }
        if (CardCell == 9)
        {
            DrawCaptureRow(ctx, st, ink);
            return;
        }
        DrawBandCardSwatches(ctx, st, ink);
        if (CardCell == 7)
        {
            DrawTextFontRow(ctx, st, ink);
        }
        else
        {
            DrawBandCardWidth(ctx, st, ink);
            if (CardCell == 3)
            {
                DrawPenFineToggle(ctx, ink);
                DrawPenFineArea(ctx, st, ink);
                DrawBandCardDash(ctx, st, ink);
                DrawPenAssistRow(ctx, st, ink);
                DrawPenAssistHelpBubble(ctx, ink);
            }
            else if (CardCell == 4) DrawBandCardOpacity(ctx, st, ink);
        }
    }

    /// <summary>标题栏：拖动把手 + 4 个笔槽 + 图钉 / 关闭。</summary>
    private void DrawBandCardHeader(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        var title = CardTitleRect();

        // 左上角的拖动把手：两列三点。没有文字标题时，这块不至于看起来像"空白"，
        // 也明确告诉老师"这里可以拖"。
        {
            float cx = title.MinX + Tokens.CardPadX + 6f;
            float cy = (title.MinY + title.MaxY) * 0.5f;
            var dot = new Color4(ink.R, ink.G, ink.B, 0.35f);
            for (int row = -1; row <= 1; row++)
                for (int col = 0; col <= 1; col++)
                    ctx.FillEllipse(new Ellipse(new Vector2(cx + col * 6f, cy + row * 6f), 1.4f, 1.4f),
                                    Brush(ctx, dot));
        }

        if (CardCell == 3)
        {
            // 4 个笔槽：颜色 / 粗细 / 线型各自独立（UI 侧预设，见 FullUi.PenShelf.cs）
            DrawPenShelf(ctx, ink);
        }
        else if (CardCell == 4)
        {
            DrawHighlighterTitleSample(ctx, st);
        }
        else if (CardCell == 5)
        {
            DrawLaserTitleSample(ctx, st);
        }
        else if (CardCell == 7)
        {
            DrawTextTitleSample(ctx, st);
        }
        // 图钉（持续属性工具才有）：锁定时常亮强调色；未锁只有悬停才亮
        if (CardHasPin)
        {
            var r = CardBtnRect(1);
            bool on = CardState(CardCell)?.Pinned == true;
            if (on || _cardHover == CardZonePin)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 6f, 6f),
                    Brush(ctx, on ? Tokens.Accent : HoverCol));
            IconAtlas.DrawCentered(ctx, "pin", r, 16f,
                Brush(ctx, on ? Tokens.AccentInk : ink));
        }
        // 关闭（最右，Windows 惯例）
        {
            var r = CardBtnRect(0);
            if (_cardHover == CardZoneClose)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 6f, 6f),
                    Brush(ctx, HoverCol));
            IconAtlas.DrawCentered(ctx, "dismiss", r, 16f, Brush(ctx, ink));
        }

        // 标题和内容之间一条 1px 内分隔线（左右缩进 CardPadX）。
        // 卡片是浮层，没有这条线时标题和第一行色片会"粘"在一起，像没做完的草稿。
        {
            var c = CardRect();
            float y = title.MaxY - 0.5f;
            ctx.DrawLine(new Vector2(c.MinX + Tokens.CardPadX, y),
                         new Vector2(c.MaxX - Tokens.CardPadX, y),
                         Brush(ctx, BorderCol), 1f);
        }
    }

    /// <summary>
    /// 色片 4×2：**圆点 + 外环**，不是 8 个实心方块。
    ///
    /// 48 的命中格保持不变（大屏好点），可见部分缩成 36 的圆点；选中 / 悬停时在 44 处
    /// 画一圈（和圆点之间留 4 的空隙）。这是调色盘的通用形态（ICU 的板色、OneNote /
    /// Whiteboard 的笔色都是圆）——颜色是"点"，不是"按钮"，圆点比方块更像在选颜色。
    /// </summary>
    private void DrawBandCardSwatches(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        var sws = CardCell switch
        {
            4 => st.HighlighterSwatchColors,
            5 => st.LaserSwatchColors,
            7 => st.TextSwatchColors,
            _ => st.PenSwatchColors,
        };
        if (sws == null) return;
        int selected = CardCell switch
        {
            4 => st.HighlighterSwatchSelected,
            5 => st.LaserSwatchSelected,
            7 => -1,   // 文本没有“选中色位”：按当前色值反亮
            _ => st.PenSwatchSelected,
        };
        var activeColor = CardBaseColor(st);

        const float dotR = Tokens.CardSwatchDot * 0.5f;   // 18
        const float ringR = Tokens.CardSwatchRing * 0.5f; // 22

        for (int i = 0; i < Math.Min(sws.Length, 8); i++)
        {
            var r = CardSwatchRect(i);
            var col = sws[i];
            var c = new Vector2((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);

            // "当前色"两路都认：① 选中了这个色位；② 颜色值本身对得上
            // （默认笔色是红，`PenSwatchSelected` 是 -1——旧上带在这种情况下
            //   一个都不亮，老师看不出"现在用的是哪个红"）。
            bool active = selected == i || (selected < 0 && SameColor(activeColor, col));
            bool hover = _cardHover == CardZoneSwatchBase + i;

            // 选中 / 悬停的外环：先画环、再画圆点，圆点压住环的内边，看起来是"环"不是"描边"。
            if (active)
                ctx.DrawEllipse(new Ellipse(c, ringR, ringR), Brush(ctx, Tokens.Accent), 2f);
            else if (hover)
                ctx.DrawEllipse(new Ellipse(c, ringR, ringR),
                                Brush(ctx, new Color4(ink.R, ink.G, ink.B, 0.28f)), 1.5f);

            // 白/近白圆点要描边，否则在白卡片上看不见（旧上带同一条规矩）；
            // 深色主题里的近黑圆点同理——黑点落在深灰卡片上会"消失"。
            bool nearWhite = col.R > 0.9f && col.G > 0.9f && col.B > 0.9f;
            float luma = 0.299f * col.R + 0.587f * col.G + 0.114f * col.B;
            bool nearBlackOnDark = _dark && luma < 0.22f;

            ctx.FillEllipse(new Ellipse(c, dotR, dotR),
                            Brush(ctx, new Color4(col.R, col.G, col.B, 1f)));
            if (nearWhite || nearBlackOnDark)
                ctx.DrawEllipse(new Ellipse(c, dotR, dotR),
                                Brush(ctx, nearWhite
                                    ? new Color4(0f, 0f, 0f, _dark ? 0.45f : 0.28f)
                                    : new Color4(1f, 1f, 1f, 0.18f)), 1f);
        }
    }

    /// <summary>粗细行：轨道 + 已走过的一段（当前笔色）+ 滑钮 + 读数。</summary>
    /// <summary>
    /// 粗细 5 档：由细到粗的 5 个圆点（用当前笔色预览）；选中的外圈强调色环。
    /// **点选，不拖动**——大屏上手指能直接点中；细调（7px 这种）仍走 Ctrl+Alt 热键，
    /// 标题栏的读数如实显示当前值，圆点只标"离哪一档最近"。
    /// </summary>
    private void DrawBandCardWidth(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        int active = CardWidthPresetActive(st);

        for (int i = 0; i < Tokens.CardWidthCount; i++)
        {
            var r = CardWidthPresetRect(i);
            var c = new Vector2((r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f);
            float dotR = 5f + i * 2.5f;                 // 直径 10 → 30
            bool hover = _cardHover == CardZoneWidthBase + i;

            // 选中 / 悬停的外环（和色片同一套语言）
            if (i == active)
                ctx.DrawEllipse(new Ellipse(c, 18f, 18f), Brush(ctx, Tokens.Accent), 2f);
            else if (hover)
                ctx.DrawEllipse(new Ellipse(c, 18f, 18f),
                                Brush(ctx, new Color4(ink.R, ink.G, ink.B, 0.28f)), 1.5f);

            var col = CardBaseColor(st);
            bool nearWhite = col.R > 0.9f && col.G > 0.9f && col.B > 0.9f;
            float luma = 0.299f * col.R + 0.587f * col.G + 0.114f * col.B;
            bool nearBlackOnDark = _dark && luma < 0.22f;

            ctx.FillEllipse(new Ellipse(c, dotR, dotR), Brush(ctx, col));
            if (nearWhite || nearBlackOnDark)
                ctx.DrawEllipse(new Ellipse(c, dotR, dotR),
                                Brush(ctx, nearWhite
                                    ? new Color4(0f, 0f, 0f, _dark ? 0.45f : 0.28f)
                                    : new Color4(1f, 1f, 1f, 0.18f)), 1f);
        }
    }

    /// <summary>线型 3 格（实 / 虚 / 点）。</summary>
    private void DrawBandCardDash(ID2D1DeviceContext ctx, in UiState st, in Color4 ink)
    {
        for (int i = 0; i < 3; i++)
        {
            var r = CardDashRect(i);
            bool active = (int)st.Dash == i;
            if (active)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f),
                    // 选中的线型用"淡强调色"而不是实心蓝：卡片里已经有一个蓝色选中环，
                    // 再来一大块实心蓝会抢走视线；淡底 + 蓝色线样既清楚又安静。
                    Brush(ctx, new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B,
                                          _dark ? 0.28f : 0.14f)));
            else if (_cardHover == CardZoneDashBase + i)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f),
                    Brush(ctx, HoverCol));

            var fg = active ? Tokens.Accent : ink;
            DrawDashSample(ctx, (StrokeDash)i, r.MinX + 12f, r.MaxX - 12f,
                           (r.MinY + r.MaxY) * 0.5f, fg, 1f);
        }
    }
}
